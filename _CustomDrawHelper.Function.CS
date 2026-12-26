// _CustomDrawHelper — shared custom-draw layer of the chart indicators IND-01 .. IND-03 (specs/indicators/00-custom-draw-foundation.md, IND-00).
// MC-free and GDI-free on purpose (spec §10.1): coordinates come through IChartCoords (the indicator adapts IDrawDataEnviroment), text heights
// through a delegate, so viewport, culling, pixel-row merging, label de-collision, the snapshot hand-off, the chunked append-only store and
// the paint-thread log queue are unit-tested off MultiCharts (tests/IndicatorDrawTests). Only System.Drawing primitives (Color, PointF,
// RectangleF) are used. Class names share the file stem prefix (CustomDraw*). Read-only toward every engine: nothing here trades.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;

namespace PowerLanguage.Function
{
	/// <summary>IND-00 §10.1: coordinate seam. The indicator implements it over DrawContext.Environment (IDrawDataEnviroment) with
	/// Point2ChartPoint / ChartPoint2Point / Price2Y / IsAxisSemilog / IsAxisInvert / ChartBarCloseDistance only (spec §2 required contract).</summary>
	public interface IChartCoords
	{
		/// <summary>Point2ChartPoint: false when MultiCharts returns no usable time or price (spec §2 item 3).</summary>
		bool TryChartPoint(PointF point, out DateTime time, out double price);
		/// <summary>ChartPoint2Point(new ChartPoint(time, price)): false when the point is not finite.</summary>
		bool TryPoint(DateTime time, double price, out PointF point);
		/// <summary>Price2Y: the only price-to-Y conversion (linear, semilog and inverted axes, spec §5.4).</summary>
		float PriceToY(double price);
		bool Semilog { get; }
		bool Inverted { get; }
		/// <summary>ChartBarCloseDistance: pixels per bar slot.</summary>
		float BarPitchPx { get; }
	}

	/// <summary>IND-00 §6.1: the viewport of one paint, built once from the draw rectangle. The visible range is by TIME (Rev 1.2, B4):
	/// LeftTime / RightTime from Point2ChartPoint at DrawRect.Left / Right; PointX2BarIndex / BarIndex2PointX are never used.</summary>
	public sealed class CustomDrawView
	{
		public RectangleF View;
		public DateTime LeftTime, RightTime;
		public bool HasTime;
		/// <summary>Price at the top and at the bottom edge (on an inverted axis the top price is the lower one).</summary>
		public double PriceTop, PriceBottom;
		public bool HasPrice;
		public bool Semilog, Inverted;
		public float BarPitchPx;
		public IChartCoords Coords;

		public double PriceHigh { get { return Math.Max(PriceTop, PriceBottom); } }
		public double PriceLow { get { return Math.Min(PriceTop, PriceBottom); } }

		public static CustomDrawView From(IChartCoords coords, RectangleF view)
		{
			var v = new CustomDrawView { View = view, Coords = coords };
			if (coords == null) return v;
			v.Semilog = coords.Semilog; v.Inverted = coords.Inverted; v.BarPitchPx = Math.Max(0f, coords.BarPitchPx);
			float midY = view.Top + view.Height * 0.5f, midX = view.Left + view.Width * 0.5f;
			DateTime tl, tr, tt, tb; double pl, pr, pt, pb;
			bool l = coords.TryChartPoint(new PointF(view.Left, midY), out tl, out pl);
			bool r = coords.TryChartPoint(new PointF(view.Right, midY), out tr, out pr);
			if (l && r && tl != DateTime.MinValue && tr != DateTime.MinValue)
			{
				v.LeftTime = tl <= tr ? tl : tr; v.RightTime = tl <= tr ? tr : tl; v.HasTime = true;
			}
			bool t = coords.TryChartPoint(new PointF(midX, view.Top), out tt, out pt);
			bool b = coords.TryChartPoint(new PointF(midX, view.Bottom), out tb, out pb);
			if (t && b && IsPrice(pt) && IsPrice(pb)) { v.PriceTop = pt; v.PriceBottom = pb; v.HasPrice = true; }
			return v;
		}

		/// <summary>§6.1: clamp the visible time range to the published records [first, last]. A view that extends before the first bar or
		/// into the right margin maps to real records. False when nothing of [first, last] is visible.</summary>
		public bool Clamp(DateTime first, DateTime last)
		{
			if (!HasTime) { LeftTime = first; RightTime = last; HasTime = true; return first <= last; }
			if (LeftTime < first) LeftTime = first;
			if (RightTime > last) RightTime = last;
			return LeftTime <= RightTime;
		}

		/// <summary>§6.2: X of a bar time (ChartPoint2Point); NaN when it cannot be converted.</summary>
		public float XOf(DateTime time, double price)
		{
			PointF p;
			if (Coords == null || !Coords.TryPoint(time, price, out p) || !Finite(p.X)) return float.NaN;
			return p.X;
		}

		/// <summary>§6.2: X of a time that may lie right of the last bar: View.Right when it is beyond the view or not convertible.</summary>
		public float XOrRight(DateTime time, double price)
		{
			float x = XOf(time, price);
			return float.IsNaN(x) || x > View.Right ? View.Right : x;
		}

		public float YOf(double price) { return Coords == null ? float.NaN : Coords.PriceToY(price); }

		/// <summary>§5.4: Y span of a price band; top / bottom ordered with Min / Max so an inverted axis swaps correctly.</summary>
		public void BandY(double low, double high, out float top, out float bottom)
		{
			float a = YOf(high), b = YOf(low);
			top = Math.Min(a, b); bottom = Math.Max(a, b);
		}

		public static bool IsPrice(double p) { return !double.IsNaN(p) && !double.IsInfinity(p); }
		public static bool Finite(float f) { return !float.IsNaN(f) && !float.IsInfinity(f); }
	}

	/// <summary>One drawn histogram row after §6.5 merging: summed value, POC flag kept, value-area flag when any merged row is inside VA.</summary>
	public struct CustomDrawRow
	{
		public float Top, Bottom;
		public double Value;
		public bool Poc, InValueArea;
		public int FirstRow, LastRow;
		public float Height { get { return Bottom - Top; } }
	}

	/// <summary>IND-00 §5.4, §6.4 - §6.6: opacity, culling and pixel-row merging.</summary>
	public static class CustomDrawPixels
	{
		public const double WidthEpsilon = 1e-12;

		public static double Clamp01(double f) { return double.IsNaN(f) ? 0 : f < 0 ? 0 : f > 1 ? 1 : f; }

		/// <summary>§6.6: alpha = round(Clamp01(fraction) × 255) (as _VolumeProfileBaseLog.OpacityAlpha). Inputs outside [0, 1] are rejected
		/// by the indicator's StartCalc validation; the clamp only guards the paint.</summary>
		public static int OpacityAlpha(double fraction) { return (int)Math.Round(Clamp01(fraction) * 255.0); }

		/// <summary>True when a fraction input is a 0..1 value (the 0-1 fraction rule).</summary>
		public static bool IsFraction(double f) { return f >= 0 && f <= 1; }

		/// <summary>§6.5: merges consecutive rows whose union spans ≤ 1 px into one row holding the SUM of their values (never the max); the POC
		/// row is never merged away (a group with the POC keeps the flag). Rows taller than 1 px are kept, each at least 1 px high.
		/// prices ascending, one tick apart; vaLo..vaHi is the value-area row range (-1 = none).</summary>
		public static List<CustomDrawRow> MergeRows(double[] prices, double[] vols, double tick, Func<double, float> priceToY, int poc, int vaLo, int vaHi)
		{
			var outRows = new List<CustomDrawRow>();
			int n = prices == null || vols == null ? 0 : Math.Min(prices.Length, vols.Length);
			if (n == 0 || priceToY == null) return outRows;
			double half = tick > 0 ? tick * 0.5 : 0;
			bool open = false;
			CustomDrawRow g = new CustomDrawRow();
			for (int i = 0; i < n; i++)
			{
				float ya = priceToY(prices[i] + half), yb = priceToY(prices[i] - half);
				if (!CustomDrawView.Finite(ya) || !CustomDrawView.Finite(yb)) continue;
				float top = Math.Min(ya, yb), bot = Math.Max(ya, yb);
				bool inVa = vaLo >= 0 && i >= vaLo && i <= vaHi;
				if (open)
				{
					float uTop = Math.Min(g.Top, top), uBot = Math.Max(g.Bottom, bot);
					if (uBot - uTop <= 1f)
					{
						g.Top = uTop; g.Bottom = uBot; g.Value += vols[i]; g.LastRow = i;
						g.Poc |= i == poc; g.InValueArea |= inVa;
						continue;
					}
					outRows.Add(Finish(g));
				}
				g = new CustomDrawRow { Top = top, Bottom = bot, Value = vols[i], Poc = i == poc, InValueArea = inVa, FirstRow = i, LastRow = i };
				open = true;
			}
			if (open) outRows.Add(Finish(g));
			return outRows;
		}

		static CustomDrawRow Finish(CustomDrawRow g)
		{
			if (g.Bottom - g.Top < 1f) { float mid = (g.Top + g.Bottom) * 0.5f; g.Top = mid - 0.5f; g.Bottom = mid + 0.5f; }
			return g;
		}

		/// <summary>§6.5 post-merge normalisation: the width scale uses the largest MERGED value.</summary>
		public static double PostMergeMax(List<CustomDrawRow> rows)
		{
			double m = 0;
			if (rows != null) for (int i = 0; i < rows.Count; i++) if (rows[i].Value > m) m = rows[i].Value;
			return m;
		}

		/// <summary>§6.5: width = value / max(postMergeMax, ε) × MaxWidthPct × windowPixelWidth, never wider than the MaxWidthPct width.</summary>
		public static float Width(double value, double postMergeMax, double maxWidthPct, float windowPx)
		{
			if (!(value > 0) || !(windowPx > 0)) return 0f;
			double full = Clamp01(maxWidthPct) * windowPx;
			double w = value / Math.Max(postMergeMax, WidthEpsilon) * full;
			return (float)Math.Min(w, full);
		}

		/// <summary>§6.4: index range of records that can overlap [left, right]. starts ascending; prefixMaxEnd[i] = max end of records 0..i
		/// (non-decreasing, so a record whose own end (including an extension such as a naked POC) reaches left is never skipped).
		/// Returns [lo, hi): lo = first i with prefixMaxEnd[i] ≥ left; hi = first i with starts[i] &gt; right. Callers still test each record's own end.</summary>
		public static void CullRange(IList<DateTime> starts, IList<DateTime> prefixMaxEnd, int count, DateTime left, DateTime right, out int lo, out int hi)
		{
			int a = 0, b = count;
			while (a < b) { int m = (a + b) >> 1; if (prefixMaxEnd[m] >= left) b = m; else a = m + 1; }
			lo = a;
			a = lo; b = count;
			while (a < b) { int m = (a + b) >> 1; if (starts[m] > right) b = m; else a = m + 1; }
			hi = a;
		}

		/// <summary>§6.4: record [start, end] overlaps [left, right].</summary>
		public static bool Overlaps(DateTime start, DateTime end, DateTime left, DateTime right) { return start <= right && end >= left; }

		/// <summary>§6.4: price band [low, high] intersects the view [viewLow, viewHigh] with a pad; an unknown view price range passes.</summary>
		public static bool PriceOverlaps(double low, double high, double viewLow, double viewHigh, double pad)
		{
			if (!(viewHigh > viewLow)) return true;
			if (high < low) { double t = low; low = high; high = t; }
			return high + pad >= viewLow && low - pad <= viewHigh;
		}

		/// <summary>Prefix maximum of record end times (input to CullRange).</summary>
		public static DateTime[] PrefixMax(IList<DateTime> ends)
		{
			var r = new DateTime[ends == null ? 0 : ends.Count];
			DateTime m = DateTime.MinValue;
			for (int i = 0; i < r.Length; i++) { if (ends[i] > m) m = ends[i]; r[i] = m; }
			return r;
		}
	}

	/// <summary>IND-00 §6.3 / §10.1 F-T7: label de-collision with an injected text height (no Graphics off MultiCharts).</summary>
	public static class CustomDrawLabels
	{
		/// <summary>Moves labels apart so consecutive labels (sorted by desired Y, stable) are at least lineHeight apart, keeps their order,
		/// and keeps them inside [viewTop, viewBottom - lineHeight] when they fit. Returns the Y of each label in the input order.</summary>
		public static float[] Decollide(IList<float> desiredY, float lineHeight, float viewTop, float viewBottom)
		{
			int n = desiredY == null ? 0 : desiredY.Count;
			var result = new float[n];
			if (n == 0) return result;
			var order = new int[n];
			for (int i = 0; i < n; i++) order[i] = i;
			Array.Sort(order, (x, y) => { int c = desiredY[x].CompareTo(desiredY[y]); return c != 0 ? c : x.CompareTo(y); });
			float h = Math.Max(0f, lineHeight), lo = viewTop, hi = viewBottom - h;
			var y0 = new float[n];
			for (int k = 0; k < n; k++)
			{
				float y = desiredY[order[k]];
				if (y < lo) y = lo;
				if (k > 0 && y < y0[k - 1] + h) y = y0[k - 1] + h;
				y0[k] = y;
			}
			if (y0[n - 1] > hi)
			{
				y0[n - 1] = Math.Max(hi, lo);
				for (int k = n - 2; k >= 0; k--) if (y0[k] > y0[k + 1] - h) y0[k] = y0[k + 1] - h;
				// when they do not all fit, the top one stays inside and the rest keep their order
				if (y0[0] < lo) { y0[0] = lo; for (int k = 1; k < n; k++) if (y0[k] < y0[k - 1]) y0[k] = y0[k - 1]; }
			}
			for (int k = 0; k < n; k++) result[order[k]] = y0[k];
			return result;
		}

		/// <summary>Decollide with a per-label text height delegate (the line height is the tallest label).</summary>
		public static float[] Decollide(IList<float> desiredY, IList<string> texts, Func<string, float> textHeight, float viewTop, float viewBottom)
		{
			float h = 0;
			if (texts != null && textHeight != null) for (int i = 0; i < texts.Count; i++) h = Math.Max(h, textHeight(texts[i] ?? ""));
			return Decollide(desiredY, h, viewTop, viewBottom);
		}
	}

	/// <summary>IND-00 §6.6: colours with a 0..1 fraction opacity.</summary>
	public static class CustomDrawPalette
	{
		public static Color WithAlpha(Color c, double fraction) { return Color.FromArgb(CustomDrawPixels.OpacityAlpha(fraction), c.R, c.G, c.B); }
		public static Color Opaque(Color c) { return Color.FromArgb(255, c.R, c.G, c.B); }
		/// <summary>Per-slice colour: slices 5-8 reuse colours 1-4 (IND-01 §4.7).</summary>
		public static Color ForSlice(int slice, IList<Color> colors)
		{
			if (colors == null || colors.Count == 0) return Color.SteelBlue;
			int i = slice % colors.Count;
			return colors[i < 0 ? i + colors.Count : i];
		}
	}

	/// <summary>IND-00 §4.2: one reference to an immutable snapshot, swapped and read under one lock (as _VolumeProfileBaseLog.Publish / Snapshot).
	/// The calculation side builds a new object and publishes it; Draw takes the reference once per paint.</summary>
	public sealed class CustomDrawSnapshotBox<T> where T : class
	{
		readonly object m_gate = new object();
		T m_value;
		long m_revision;
		public void Publish(T value) { lock (m_gate) { m_value = value; m_revision++; } }
		public T Get() { lock (m_gate) return m_value; }
		public long Revision { get { lock (m_gate) return m_revision; } }
	}

	/// <summary>IND-00 §4.2 (Rev 1.2): chunked append-only record store. Full chunks are never rewritten; a new closed bar appends to the last
	/// chunk and Publish swaps one small view (chunk array reference, first offset, count) with Volatile.Write: O(1) per bar, no record copy.
	/// Draw reads the view with Volatile.Read and walks [0, Count). Dropping old records (MaxHistoryRecords) advances the offset; slots a
	/// published view can see are never cleared or moved.</summary>
	public sealed class CustomDrawChunkStore<T> where T : struct
	{
		public const int DefaultChunkSize = 4096;

		public sealed class View
		{
			public readonly T[][] Chunks;
			public readonly int Offset, Count, ChunkSize;
			public readonly long Revision;
			/// <summary>Records dropped from the front so far (MaxHistoryRecords eviction); part of any cache key over this view (PR #247 note 3).</summary>
			public readonly long Dropped;
			public View(T[][] chunks, int offset, int count, int chunkSize, long revision) : this(chunks, offset, count, chunkSize, revision, 0) { }
			public View(T[][] chunks, int offset, int count, int chunkSize, long revision, long dropped) { Chunks = chunks; Offset = offset; Count = count; ChunkSize = chunkSize; Revision = revision; Dropped = dropped; }
			public T this[int i] { get { int p = Offset + i; return Chunks[p / ChunkSize][p % ChunkSize]; } }
			/// <summary>First index whose key is ≥ t (Count when none); records are appended in time order.</summary>
			public int LowerBound(Func<T, DateTime> key, DateTime t)
			{
				int a = 0, b = Count;
				while (a < b) { int m = (a + b) >> 1; if (key(this[m]) >= t) b = m; else a = m + 1; }
				return a;
			}
			/// <summary>First index whose key is &gt; t (Count when none).</summary>
			public int UpperBound(Func<T, DateTime> key, DateTime t)
			{
				int a = 0, b = Count;
				while (a < b) { int m = (a + b) >> 1; if (key(this[m]) > t) b = m; else a = m + 1; }
				return a;
			}
		}

		static readonly T[][] Empty = new T[0][];
		readonly int m_size;
		T[][] m_chunks = Empty;
		int m_offset, m_count;
		long m_revision, m_dropped;
		View m_view;

		public CustomDrawChunkStore(int chunkSize = DefaultChunkSize)
		{
			m_size = Math.Max(1, chunkSize);
			m_view = new View(Empty, 0, 0, m_size, 0);
		}

		public int ChunkSize { get { return m_size; } }
		/// <summary>Calc side: records appended (published or not).</summary>
		public int Count { get { return m_count; } }
		public int ChunkCount { get { return m_chunks.Length; } }
		public T Last { get { int p = m_offset + m_count - 1; return m_chunks[p / m_size][p % m_size]; } }

		/// <summary>Calc thread: append one record. A full last chunk is never rewritten: a new chunk is added (new chunk array, same chunk objects).</summary>
		public void Append(T rec)
		{
			int p = m_offset + m_count, c = p / m_size;
			if (c >= m_chunks.Length)
			{
				var grown = new T[m_chunks.Length + 1][];
				Array.Copy(m_chunks, grown, m_chunks.Length);
				grown[m_chunks.Length] = new T[m_size];
				m_chunks = grown;
			}
			m_chunks[c][p % m_size] = rec;
			m_count++;
		}

		/// <summary>Calc thread: drop the n oldest records (MaxHistoryRecords); advances the offset; fully dropped chunks leave the NEXT view.</summary>
		public void DropFront(int n)
		{
			if (n <= 0) return;
			if (n > m_count) n = m_count;
			m_offset += n; m_count -= n; m_dropped += n;
			int whole = m_offset / m_size;
			if (whole > 0)
			{
				var kept = new T[m_chunks.Length - whole][];
				Array.Copy(m_chunks, whole, kept, 0, kept.Length);
				m_chunks = kept;
				m_offset -= whole * m_size;
			}
		}

		public void Clear() { m_chunks = Empty; m_offset = 0; m_count = 0; Publish(); }

		/// <summary>Calc thread: publish the current prefix (O(1)).</summary>
		public void Publish() { m_revision++; Volatile.Write(ref m_view, new View(m_chunks, m_offset, m_count, m_size, m_revision, m_dropped)); }

		/// <summary>Calc side: total records dropped from the front (eviction counter).</summary>
		public long Dropped { get { return m_dropped; } }

		/// <summary>Any thread: the last published view.</summary>
		public View Snapshot() { return Volatile.Read(ref m_view); }
	}

	/// <summary>IND-00 §4.5: paint-thread log queue (pattern of OrderFlowHostState.Enqueue / TakeQueue). Draw only enqueues, each distinct
	/// message once; CalcBar / StopCalc drain it and write the lines (Output.WriteLine + per-line File.AppendAllText).</summary>
	public sealed class CustomDrawLogQueue
	{
		readonly object m_lock = new object();
		List<KeyValuePair<int, string>> m_queue = new List<KeyValuePair<int, string>>();
		readonly HashSet<string> m_seen = new HashSet<string>(StringComparer.Ordinal);

		/// <summary>Any thread. False when the same message was queued before (each distinct message is queued once per run).</summary>
		public bool EnqueueOnce(int level, string msg)
		{
			lock (m_lock)
			{
				if (!m_seen.Add(msg ?? "")) return false;
				m_queue.Add(new KeyValuePair<int, string>(level, msg ?? ""));
				return true;
			}
		}

		/// <summary>Calc thread: queued messages in arrival order, or null when none.</summary>
		public List<KeyValuePair<int, string>> Take()
		{
			lock (m_lock)
			{
				if (m_queue.Count == 0) return null;
				var q = m_queue; m_queue = new List<KeyValuePair<int, string>>();
				return q;
			}
		}

		public int Count { get { lock (m_lock) return m_queue.Count; } }
		public void Reset() { lock (m_lock) { m_queue.Clear(); m_seen.Clear(); } }
	}
}
