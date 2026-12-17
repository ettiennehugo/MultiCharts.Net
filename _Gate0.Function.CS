using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace PowerLanguage.Function
{
	// ============================================================================================
	// Gate 0 (G0-b + level baseline) engine for _TestGate0. Pure C# (no MultiCharts types) so tests/Gate0Tests runs it
	// off-platform. It consumes CLOSED Data1 bars (tick or minute) already converted to Eastern time and stamped with the
	// Globex trading day, aggregates them to 1m / 5m / 30m buckets itself, and
	//   - builds the Gate-0 level families each RTH session and feeds them to a hosted _LevelStudy (A2-33) that sees 5-minute RTH
	//     bars only: 20 matched controls per level at 0.9-1.1x the level's distance from the RTH OPEN (either side), reaction
	//     R = max_{k=1..12} |P(t+k) - level| / sigma after the first touch, sigma = ATR14(5m) frozen at registration (RTH open);
	//   - or runs one G0-b canary and publishes the order it wants (Gate0Intent) for the strategy to translate.
	// A2-39 roll honesty (review: Reset only): every multi-session source (prior profiles, naked POCs, weekly, composite,
	// week/month AVWAP) restarts at the roll; analysis drops events on a roll session +-1 (review M2).
	// G0-c (Ettienne 2026-11-23 16:36 CT, REPORT-ONLY TEST, not a policy): with rollArm = BackAdjusted a shadow engine keeps those
	// sources across the roll and shifts them by the splice offset at the splice bar; every level whose source holds pre-splice
	// bars is registered once more as type "<T>~BA" (after the Reset levels, so the Reset rows, their controls, Holm and verdicts
	// stay byte-identical) and scored in G0C lines only (outside the Holm family). No cash-terms arm (no SPX cash data).
	// Development window only: nothing is registered or traded on a trading day >= DevEnd (2025-01-01).
	// ============================================================================================

	public enum EGate0Mode { Strategy = 0, EventStudy = 1, ControlRT = 2, ControlFL = 3, Canary = 4 }

	/// <summary>Variant in the level-study modes. 0 = all families 1..13 (G0-F: Variant 0 never includes 14/15, P-8). 14/15 = G0-F (spec g0-fib-mtf).</summary>
	public enum EGate0Family { All = 0, PriorProfile = 1, NakedPoc = 2, IbEdge = 3, Overnight = 4, Avwap = 5, Vwap = 6, Weekly = 7, CompositeVa = 8, SinglePrint = 9, DvSource = 10, HvnLvn = 11, Mixture = 12, SigmaMixture = 13, Fib = 14, MtfConfluence = 15 }

	/// <summary>Variant in Canary mode (A2-53 sweep cells are Variant 100..123, see Gate0Engine.DecodeA253; KD-02 sweep cells are
	/// Variant 130..133, see Gate0Engine.DecodeKd02). KD02 is APPENDED (M-DVP PR-D8, DV-R4): Gate0 calls the MC-free // <dvp-core>.</summary>
	public enum EGate0Canary { VW08 = 0, A2_24_i = 1, A2_24_ii = 2, A2_24_iii = 3, DV10 = 4, A2_53 = 5, DV01 = 6, PS03 = 7, KD02 = 8 }

	public enum EGate0Entry { None = 0, Market = 1, Limit = 2 }

	/// <summary>A2-39 roll arm of the level study. Reset = the pre-registered policy (multi-session sources restart at the roll).
	/// BackAdjusted = G0-c report-only arm (Ettienne 2026-11-23 16:36 CT): adds a "~BA" cohort of back-adjusted roll-spanning
	/// levels next to the unchanged Reset rows. EventStudy mode only. Cash-terms is not built (no SPX cash data).</summary>
	public enum EGate0RollArm { Reset = 0, BackAdjusted = 1 }

	/// <summary>Educator review G2: the Data1 bar units Gate 0 accepts; every other EResolution member maps to Other.</summary>
	public enum EGate0BarUnit { Other = 0, Tick = 1, Second = 2, Minute = 3 }

	/// <summary>Educator review G2: Data1 resolution guard for _TestGate0. The engine re-aggregates Data1 into 1m/5m/15m/30m
	/// buckets by bar close time, so a Data1 bar must never span more than one minute or straddle a minute boundary.
	/// Accepted: Tick size 1 (each bar is one trade); Second with a size that divides 60 (1,2,3,4,5,6,10,12,15,20,30,60);
	/// Minute size 1; all only with ChartType Regular. Rejected: Minute > 1, Hour/Day/Week/Month/Quarter/Year, multi-tick
	/// bars (Tick > 1), Contract (= volume bars), Point / PointOriginal (= range bars), Change, and any non-Regular chart
	/// type (Renko, Kagi, point-and-figure, ...): their duration is data-dependent and one bar can span several minutes in
	/// quiet markets, so the guard cannot prove they stay within one minute. Arguments (typed, no enum names as strings):
	/// regular = Resolution.ChartType == ChartType.Regular, unit = Resolution.Type mapped by the caller's typed switch
	/// (_TestGate0.gate0Unit), Resolution.Size, and a display label ("{Type} {ChartType}"). Returns null if accepted, else the reason.</summary>
	public static class Gate0Data1
	{
		public static string Check(bool regular, EGate0BarUnit unit, long size, string label)
		{
			if (unit == EGate0BarUnit.Second && size <= 0)   // explicit: never reaches 60 % size
				return "Data1 is " + size + " " + label + " bars; the bar size must be a positive number of seconds that divides 60 (1, 2, 3, 4, 5, 6, 10, 12, 15, 20, 30, 60)";
			bool ok = regular && ((unit == EGate0BarUnit.Tick && size == 1) || (unit == EGate0BarUnit.Minute && size == 1) || (unit == EGate0BarUnit.Second && size <= 60 && 60 % size == 0));
			return ok ? null : "Data1 is " + size + " " + label + " bars; Gate 0 needs 1-tick, 1-minute or N-second bars (N divides 60). " +
				"Bars longer than 1 minute (or of variable duration: multi-tick, volume/Contract, range/Point, Renko, ...) silently corrupt the 1m buckets and canaries";
		}
	}

	/// <summary>KD-02 diagnostics (kd02-zero-entries): why Kd02Signal returned no signal on a DVP bar that passed the session gates.</summary>
	public enum EKd02Skip { None = 0, NoSnap = 1, NoRails = 2, AtrBad = 3, InsideBand = 4, RailNaN = 5, PocNaN = 6, GeomFail = 7 }

	/// <summary>KD-02 diagnostics: the inputs of one signal decision (filled by Kd02Signal when passed; reused, never per bar).</summary>
	public sealed class Kd02Decision
	{
		public EKd02Skip reason;
		public double up = double.NaN, dn = double.NaN, poc = double.NaN, rail = double.NaN, atr = double.NaN;
		public bool fitValid, manValid; public int rowsEff;
		public void Clear() { reason = EKd02Skip.None; up = dn = poc = rail = atr = double.NaN; fitValid = manValid = false; rowsEff = 0; }
	}

	/// <summary>Canary diagnostics (kd02-zero-entries). Allocated by Configure in Canary mode only. Report-only: nothing here
	/// changes a decision. Day counters apply to every canary; the KD-02 counters are incremented exactly where kd02Close /
	/// Kd02Signal return, so for KD-02: dvpBars == Kd02ReasonSum() + signals (a DVP bar ends in exactly one bucket).</summary>
	public sealed class Gate0CanaryDiag
	{
		// every canary (RTH opens seen in Canary mode)
		public int rthDays, liveDays, skipRoll, skipNoPrior, skipNoAtr, skipDevEnd, signals;
		// KD-02 per DVP bar
		public int dvpBars, outsideRth, after1555, notLive, notTradeable, inPosition, noSnap, noRails, atrBad, insideBand, railNaN, pocNaN, geomFail, tgtOnClose;
		public int signalExpired;              // an unfilled KD-02 signal cancelled at the next DVP bar (a later event, not in the sum)
		public long data1Bars, data1ZeroVol;   // Data1 bars fed to the DVP stream / of those with volume <= 0
		public int Kd02ReasonSum() { return outsideRth + after1555 + notLive + notTradeable + inPosition + noSnap + noRails + atrBad + insideBand + railNaN + pocNaN + geomFail + tgtOnClose; }
		internal void Count(EKd02Skip r)
		{
			switch (r)
			{
				case EKd02Skip.NoSnap: noSnap++; break;
				case EKd02Skip.NoRails: noRails++; break;
				case EKd02Skip.AtrBad: atrBad++; break;
				case EKd02Skip.InsideBand: insideBand++; break;
				case EKd02Skip.RailNaN: railNaN++; break;
				case EKd02Skip.PocNaN: pocNaN++; break;
				case EKd02Skip.GeomFail: geomFail++; break;
			}
		}
	}

	public struct Gate0Bar
	{
		public DateTime et;    // bar close time, Eastern
		public DateTime day;   // Globex trading day (date part used)
		public double o, h, l, c, v;
		public bool roll;      // first bar of a new contract (rollOn(1))
		/// <summary>G0-c only (read when Gate0Engine.spliceFromHost): this bar is the host's roll splice bar (rollSpliceOn()) and
		/// spliceOffset its price offset (RollSpliceOffset; NaN = this bar's open - the previous Data1 close).</summary>
		public bool splice; public double spliceOffset;
		public Gate0Bar(DateTime et, DateTime day, double o, double h, double l, double c, double v, bool roll = false)
		{ this.et = et; this.day = day.Date; this.o = o; this.h = h; this.l = l; this.c = c; this.v = v; this.roll = roll; splice = false; spliceOffset = double.NaN; }
	}

	/// <summary>What the canary wants on the next bar. Re-read after every Bar() call.</summary>
	public sealed class Gate0Intent
	{
		public int side;                       // wanted position sign: +1 / -1 / 0 (0 = flat or no opinion when entry None)
		public EGate0Entry entry;              // how to enter `side` while flat (or reverse, Market only)
		public double entryPrice = double.NaN; // limit price for EGate0Entry.Limit
		public double stop = double.NaN, target = double.NaN;   // protective exits while in a position
		public double reverseStop = double.NaN;// stop ENTRY in the opposite direction while in a position (A2-53 SAR)
		public bool flatten;                   // exit at market now
		public string tag = "";
		public void Clear() { side = 0; entry = EGate0Entry.None; entryPrice = stop = target = reverseStop = double.NaN; flatten = false; tag = ""; }
	}

	/// <summary>Volume-at-price on a tick grid; volume of a bar spread uniformly over its range.</summary>
	public sealed class Gate0Profile
	{
		public readonly SortedDictionary<long, double> rows = new SortedDictionary<long, double>();
		public double tick;
		public double total;
		public Gate0Profile(double tick) { this.tick = tick; }
		public void Add(double h, double l, double v)
		{
			if (!(v > 0)) return;
			long lo = (long)Math.Round(l / tick), hi = (long)Math.Round(h / tick);
			if (hi < lo) { long t = hi; hi = lo; lo = t; }
			double per = v / (hi - lo + 1);
			for (long r = lo; r <= hi; r++) { double x; rows.TryGetValue(r, out x); rows[r] = x + per; }
			total += v;
		}
		public void Merge(Gate0Profile p) { foreach (var kv in p.rows) { double x; rows.TryGetValue(kv.Key, out x); rows[kv.Key] = x + kv.Value; } total += p.total; }
		public bool Empty { get { return rows.Count == 0 || !(total > 0); } }
		/// <summary>G0-c back-adjust: move every row by k ticks (volumes unchanged).</summary>
		public void Shift(long k)
		{
			if (k == 0 || rows.Count == 0) return;
			var old = new List<KeyValuePair<long, double>>(rows); rows.Clear();
			foreach (var kv in old) rows[kv.Key + k] = kv.Value;
		}

		/// <summary>POC (highest row, the one nearest the profile midpoint on ties) and the value area by two-sided expansion.</summary>
		public bool ValueArea(double pct, out double poc, out double vah, out double val)
		{
			poc = vah = val = double.NaN;
			if (Empty) return false;
			var keys = new List<long>(rows.Keys); var vol = new double[keys.Count];
			for (int i = 0; i < keys.Count; i++) vol[i] = rows[keys[i]];
			int p = 0; double mid = (keys.Count - 1) / 2.0;
			for (int i = 1; i < vol.Length; i++) if (vol[i] > vol[p] || (vol[i] == vol[p] && Math.Abs(i - mid) < Math.Abs(p - mid))) p = i;
			int a = p, b = p; double acc = vol[p], need = pct * total;
			while (acc < need && (a > 0 || b < vol.Length - 1))
			{
				double up = b < vol.Length - 1 ? vol[b + 1] : -1, dn = a > 0 ? vol[a - 1] : -1;
				if (up >= dn) { b++; acc += vol[b]; } else { a--; acc += vol[a]; }
			}
			poc = keys[p] * tick; vah = keys[b] * tick; val = keys[a] * tick;
			return true;
		}

		public long FirstRow { get { foreach (var k in rows.Keys) return k; return 0; } }
		public long LastRow { get { long l = 0; foreach (var k in rows.Keys) l = k; return l; } }

		/// <summary>Interior runs: >= minRows contiguous thin rows with a NON-thin row on both sides (tails at either end of the
		/// range are never runs). Each run is {upper edge price, lower edge price}.</summary>
		public static List<double[]> InteriorRuns(long first, long last, Func<long, bool> thin, int minRows, double tick)
		{
			var res = new List<double[]>(); bool solidBelow = false; long runStart = long.MinValue;
			for (long r = first; r <= last; r++)
			{
				if (thin(r)) { if (solidBelow && runStart == long.MinValue) runStart = r; continue; }
				if (runStart != long.MinValue && r - runStart >= minRows) res.Add(new[] { (r - 1) * tick, runStart * tick });
				runStart = long.MinValue; solidBelow = true;
			}
			return res;   // a run still open at `last` is a top tail: dropped
		}

		/// <summary>Volume sensitivity arm: interior runs of >= minRows rows with volume <= frac x POC row volume.</summary>
		public List<double[]> SinglePrintRuns(double frac, int minRows)
		{
			if (Empty) return new List<double[]>();
			double max = 0; foreach (var x in rows.Values) if (x > max) max = x;
			return InteriorRuns(FirstRow, LastRow, r => { double x; return !rows.TryGetValue(r, out x) || x <= frac * max; }, minRows, tick);
		}

		/// <summary>Primary single-print rule: interior runs of >= minRows rows touched by exactly one 30m period (TPO count 1,
		/// built from 1m bars). A row inside the range with count 0 (a 1m gap) counts as thin as well.</summary>
		public static List<double[]> TpoSinglePrints(IDictionary<long, int> tpo, int minRows, double tick)
		{
			if (tpo == null || tpo.Count == 0) return new List<double[]>();
			long first = long.MaxValue, last = long.MinValue; foreach (var k in tpo.Keys) { if (k < first) first = k; if (k > last) last = k; }
			return InteriorRuns(first, last, r => { int n; return !tpo.TryGetValue(r, out n) || n <= 1; }, minRows, tick);
		}

		/// <summary>Gaussian KDE on the tick grid (bandwidth in ticks). Returns HVNs {price, prominence} and LVNs {price, prominence}:
		/// HVN = local density maximum with topographic prominence >= prom x max density; LVN = the density minimum between two
		/// adjacent HVNs, prominence = (lower of the two peaks - trough) / max density, kept if >= prom.</summary>
		public void Nodes(double bwTicks, double prom, out List<double[]> hvn, out List<double[]> lvn)
		{
			hvn = new List<double[]>(); lvn = new List<double[]>(); if (Empty || !(bwTicks > 0)) return;
			long first = FirstRow, last = LastRow; int pad = (int)Math.Ceiling(3 * bwTicks); long lo = first - pad; int n = (int)(last + pad - lo + 1);
			var d = new double[n];
			foreach (var kv in rows)
				for (int j = Math.Max(0, (int)(kv.Key - lo) - pad); j <= Math.Min(n - 1, (int)(kv.Key - lo) + pad); j++)
				{ double z = (j + lo - kv.Key) / bwTicks; d[j] += kv.Value * Math.Exp(-0.5 * z * z); }
			// M-DVP PR-D0b (DV-4.6): the peak/trough prominence loop lives in _ProfileMath.Prominence (behaviour-preserving:
			// same comparisons, same order). It returns {row index, prominence}; map the index back to a price here.
			_ProfileMath.Prominence(d, prom, hvn, lvn);
			for (int i = 0; i < hvn.Count; i++) hvn[i][0] = ((long)hvn[i][0] + lo) * tick;
			for (int i = 0; i < lvn.Count; i++) lvn[i][0] = ((long)lvn[i][0] + lo) * tick;
		}
	}

	/// <summary>Running VWAP with volume-weighted sigma.</summary>
	public sealed class Gate0Vwap
	{
		public double pv, p2v, v;
		/// <summary>G0-c: true while the sums hold back-adjusted pre-splice volume (cleared by Reset).</summary>
		public bool pre;
		public void Reset() { pv = p2v = v = 0; pre = false; }
		/// <summary>G0-c back-adjust: the sums of (p + o) exactly: p2v += 2 o pv + o^2 v, then pv += o v.</summary>
		public void Shift(double o) { if (!(v > 0)) return; p2v += 2 * o * pv + o * o * v; pv += o * v; pre = true; }
		public void Add(double price, double vol) { if (!(vol > 0)) return; pv += price * vol; p2v += price * price * vol; v += vol; }
		public bool Ready { get { return v > 0; } }
		public double Value { get { return v > 0 ? pv / v : double.NaN; } }
		public double Sigma { get { if (!(v > 0)) return double.NaN; double m = pv / v, s = p2v / v - m * m; return s > 0 ? Math.Sqrt(s) : 0; } }
	}

	/// <summary>Wilder ATR over completed bars.</summary>
	public sealed class Gate0Atr
	{
		private readonly int m_len; private int m_n; private double m_prevC = double.NaN, m_sum;
		public double Value = double.NaN;
		public Gate0Atr(int len) { m_len = len; }
		/// <summary>Forget the prior close (roll splice: the next true range is the bar's own range).</summary>
		public void ResetPrev() { m_prevC = double.NaN; }
		public void Add(double h, double l, double c)
		{
			double tr = double.IsNaN(m_prevC) ? h - l : Math.Max(h, m_prevC) - Math.Min(l, m_prevC);
			m_prevC = c; m_n++;
			if (m_n <= m_len) { m_sum += tr; if (m_n == m_len) Value = m_sum / m_len; }
			else Value = (Value * (m_len - 1) + tr) / m_len;
		}
	}

	/// <summary>Time-bucket aggregator: a bar belongs to the bucket that ends at its close time rounded up to `minutes`.
	/// A bucket closes on the bar stamped exactly at its end (minute data) or when a bar of a later bucket arrives (tick data).</summary>
	public sealed class Gate0Bucket
	{
		public readonly int minutes;
		public bool open; public DateTime end; public double o, h, l, c, v;
		public Gate0Bucket(int minutes) { this.minutes = minutes; }
		public static DateTime EndOf(DateTime t, int minutes)
		{
			long span = TimeSpan.FromMinutes(minutes).Ticks; long k = (t.Ticks + span - 1) / span; return new DateTime(k * span);
		}
		/// <summary>Returns true (with the closed bucket in the out params) when a bucket completed BEFORE this bar was added.</summary>
		public bool PreBar(DateTime t, out DateTime endOut, out double oo, out double hh, out double ll, out double cc, out double vv)
		{
			endOut = end; oo = o; hh = h; ll = l; cc = c; vv = v;
			if (open && EndOf(t, minutes) != end) { open = false; return true; }
			return false;
		}
		public void Add(DateTime t, double bo, double bh, double bl, double bc, double bv)
		{
			if (!open) { open = true; end = EndOf(t, minutes); o = bo; h = bh; l = bl; v = 0; }
			if (bh > h) h = bh; if (bl < l) l = bl; c = bc; v += bv;
		}
		/// <summary>True when the bar just added closes the bucket exactly (bar stamped at the bucket end).</summary>
		public bool PostBar(DateTime t) { if (open && t == end) { open = false; return true; } return false; }
	}

	/// <summary>One RTH session's facts (09:30-16:00 ET value window) plus the overnight before it.</summary>
	public sealed class Gate0Session
	{
		public DateTime day; public bool roll;
		public double rthO = double.NaN, rthH = double.MinValue, rthL = double.MaxValue, rthC = double.NaN;
		public double ibH = double.MinValue, ibL = double.MaxValue, onH = double.MinValue, onL = double.MaxValue;
		public Gate0Profile profile;                         // RTH volume profile
		public readonly Dictionary<long, int> tpo = new Dictionary<long, int>();       // row -> number of 30m periods that touched it (1m bars)
		internal readonly Dictionary<long, int> tpoLast = new Dictionary<long, int>();
		public Gate0Vwap vwap = new Gate0Vwap(), avHi = new Gate0Vwap(), avLo = new Gate0Vwap();
		public double poc = double.NaN, vah = double.NaN, val = double.NaN;
		public List<double> closes1m = new List<double>();   // RTH 1m closes (ControlRT draws)
		public int bars1m;                                    // RTH 1m bars (GMM BIC N)
		public List<RingBar> rth1m;                           // RTH 1m bars, kept only when the HVN/LVN h_cv arm is enabled
		public double hCv = double.NaN;                       // this session's KDE h_cv (price units, _ProfileStats.KdeSweep, contiguous 5-fold CV)
		public double pkSum; public int pkN;                  // Parkinson sum (ln H/L)^2 and count over RTH 5m bars (A2-32)
		public bool pocNaked = true;                          // POC not traded since this session ended
		public bool baPre;                                    // G0-c: holds back-adjusted pre-splice bars (shadow engine only)
		public bool HasRth { get { return !double.IsNaN(rthO); } }
		/// <summary>A2-32 session sigma in price: sVWAP x sigma_bar x sqrt(n), NaN with fewer than 60 5m bars.</summary>
		public double SigmaPrice { get { if (pkN < Gate0Engine.ParkinsonMinBars || !vwap.Ready) return double.NaN; return vwap.Value * Math.Sqrt(pkSum / (4.0 * pkN * Math.Log(2))) * Math.Sqrt(pkN); } }
		public Gate0Session(DateTime day, double tick) { this.day = day; profile = new Gate0Profile(tick); }
	}

	/// <summary>A DV level source (DV_ROT_POC / DV_TREND_HVN) once it is valid (rotation follow-through done / trend HVN armed).</summary>
	public sealed class Gate0DvLevel
	{
		public string type = ""; public double price; public int dir; public DateTime validFrom; public int expirySessions; public bool touched;
		public bool baPre;   // G0-c: built from back-adjusted pre-splice bars (shadow engine only)
	}

	/// <summary>Per-type Gate-0 result (A2-33 matched-control reaction edge; no binary hold / random placebo in the verdict path).</summary>
	public sealed class Gate0Result
	{
		public string type = ""; public int levels, touches, sessions;
		public int pairs; public double edge = double.NaN, t = double.NaN, p = double.NaN, pHolm = double.NaN, ciLo = double.NaN, ciHi = double.NaN;
		public double halfLife = double.NaN; public double[] tByAge = new double[0]; public int[] nByAge = new int[0]; public double[] tByTercile = new double[3];
		public string a2Verdict = "";
		public string verdict = "";
		public bool verdictRun = true;
		public string AgeList()
		{
			var sb = new StringBuilder();
			for (int a = 0; a < tByAge.Length; a++) if (nByAge[a] > 0) sb.AppendFormat(CultureInfo.InvariantCulture, "{0}{1}:{2:0.0}/{3}{4}", sb.Length > 0 ? " " : "", a + 1, tByAge[a], nByAge[a], double.IsNaN(tByAge[a]) || Math.Abs(tByAge[a]) < 2 ? "x" : "");
			return sb.ToString();
		}
		public string Line()
		{
			return string.Format(CultureInfo.InvariantCulture,
				"G0 type({0}) levels({1}) touched({2}) pairs({3}) edgeR({4:+0.000;-0.000;0.000}) t({5:0.00}) p({6:0.0000}) holm({7:0.0000}) ci95[{8:0.000},{9:0.000}] sessions({10}) halfLife({11:0.0}) tTercile({12:0.00}/{13:0.00}/{14:0.00}) tByAge[{15}] A2-33({16}) => {17}",
				type, levels, touches, pairs, edge, t, p, pHolm, ciLo, ciHi, sessions, halfLife, tByTercile[0], tByTercile[1], tByTercile[2], AgeList(), a2Verdict, verdict);
		}
	}

	/// <summary>G0-c (A2-39 x A2-33) report row: one back-adjusted roll-spanning cohort "&lt;T&gt;~BA" in one window vs the Reset type T.</summary>
	public sealed class G0cResult
	{
		public string type = "", baseType = "", window = ""; public int levels, pairs, basePairs; public bool verdictRun = true;
		public double edge = double.NaN, t = double.NaN, sd = double.NaN, baseEdge = double.NaN, baseT = double.NaN, baseSd = double.NaN;
		public double diff = double.NaN, tDiff = double.NaN;
		public string verdict = "";
		/// <summary>PASS = t &gt; 2 AND edge &gt;= baseEdge (Ettienne 2026-11-23 16:36 CT); n &lt; 30 pairs on either side = INCONCLUSIVE.
		/// diff / tDiff (Welch) are reported for information only.</summary>
		public void Decide()
		{
			diff = edge - baseEdge;
			double se = Math.Sqrt(sd * sd / Math.Max(1, pairs) + baseSd * baseSd / Math.Max(1, basePairs));
			tDiff = se > 0 ? diff / se : double.NaN;
			if (pairs < 30 || basePairs < 30) verdict = "INCONCLUSIVE (n<30)";
			else if (!(t > 2)) verdict = "FAIL (t <= 2)";
			else if (!(edge >= baseEdge)) verdict = "FAIL (edge below the Reset type)";
			else verdict = "PASS (t > 2, edge >= Reset type)";
			if (!verdictRun) verdict = "NOT A VERDICT RUN (Variant 0) - " + verdict;
		}
		public string Line()
		{
			return string.Format(CultureInfo.InvariantCulture,
				"G0C type({0}) window({1}) levels({2}) pairs({3}) edgeR({4:+0.000;-0.000;0.000}) t({5:0.00}) | base({6}) pairs({7}) edgeR({8:+0.000;-0.000;0.000}) t({9:0.00}) | diff({10:+0.000;-0.000;0.000}) tDiff({11:0.00}) => {12}",
				type, window == "dev" ? "dev 2016-2022" : "val 2023-2024", levels, pairs, edge, t, baseType, basePairs, baseEdge, baseT, diff, tDiff, verdict);
		}
	}

	public sealed class Gate0Engine
	{
		public static readonly DateTime DevEnd = new DateTime(2025, 1, 1);
		public static readonly DateTime CanaryA224From = new DateTime(2019, 1, 1);   // A2-24's own window 2019-2024 (reported next to the full window)
		public const int BootstrapDraws = 500, BootstrapBlock = 5;   // review M6
		public const int Controls = 20, ReactionBars5m = 12, MaxAge = 15;           // A2-33 verbatim
		public const int PriorProfileMaxAge = 15, NakedPocMaxAge = 15;
		/// <summary>Pre-registered composite length for CVAH/CVAL (sessions, current contract only). Not swept.</summary>
		public const int CompositeSessions = 5;
		public const int SigmaCompositeSessions = 20, SigmaEwmaSpan = 10, ParkinsonMinBars = 60, GmmMaxK = 4;   // A2-32
		public const int HistoryCap = 26;                                            // sessions kept (A2-32 needs 20 valid ones)
		public const double KdeBandwidthTicks = 6, KdeProminence = 0.10;            // §2.1 HVN/LVN (ES bandwidth) = PRIMARY arm
		// HVN/LVN sensitivity arm (types HVN_HCV / LVN_HCV): bandwidth = the prior session's h_cv from _ProfileStats.KdeSweep (PR #18,
		// uniform rows, contiguous 5-fold CV by 1m bar), computed when that session closes - no lookahead into the session traded.
		public const int HcvDistribution = 2;

		/// <summary>Pre-registered arms, journaled at Configure before any result.</summary>
		public static string PreRegistration()
		{
			return string.Format(CultureInfo.InvariantCulture,
				"G0 PRE-REGISTERED: DV rotation types DV_ROT_POC_R6 (6-bar box) and DV_ROT_POC_R12 (12-bar box), w={0} x ATR30, breakout {1} x ATR30, expiry {2} sessions; " +
				"HVN/LVN bandwidth arms PRIMARY [HVN, LVN] = {3} ticks fixed, SENSITIVITY [HVN_HCV, LVN_HCV] = prior session h_cv (_ProfileStats.KdeSweep); prominence >= {4:0%}; " +
				"composite {5} sessions; controls {6}; reaction {7} x 5m; ages 1..{8}; Holm m = {9}",
				DvRotW, DvBreakAtr, DvRotExpirySessions, KdeBandwidthTicks, KdeProminence, CompositeSessions, Controls, ReactionBars5m, MaxAge, AllTypes.Length);
		}
		public const int SinglePrintMinRows = 4; public const double SinglePrintVolFrac = 0.05;
		public const double DvRotW = 1.5, DvBreakAtr = 1.5, DvTrendLegAtr = 3.0, DvHvnMedianX = 2.0;
		public const int DvRotExpirySessions = 5, DvTrendExpirySessions = 10, DvTrendArmBars = 2, DvTrendLookback = 20, DvPendingBars = 26;
		public static readonly int[] DvRotBars = { 6, 12 };
		/// <summary>Every level type a verdict run can produce; Holm is applied per run with m = this count (conservative: valid
		/// across the per-family runs, which never see the other families' p-values). NEW PRE-REGISTRATION (educator review G4):
		/// AV_OPEN (prior-RTH-open AVWAP = the prior session VWAP, a duplicate of type VWAP) is RETIRED, not renumbered: m 37 -> 36.
		/// Do not reuse the name AV_OPEN for a different level.</summary>
		public static readonly string[] AllTypes = { "POC", "VAH", "VAL", "NPOC", "IBH", "IBL", "ONH", "ONL", "AV_PH", "AV_PL", "AV_WK", "AV_MO", "AV_PC",
			"VWAP", "VWAP+1", "VWAP-1", "WPOC", "WVAH", "WVAL", "CVAH", "CVAL", "SP_HI", "SP_LO", "SPV_HI", "SPV_LO", "DV_ROT_POC_R6", "DV_ROT_POC_R12", "DV_TREND_HVN",
			"HVN", "LVN", "HVN_HCV", "LVN_HCV", "GMM_MU", "GMM_EDGE", "SIG_MU", "SIG_EDGE" };

		// ---- configuration (set before the first Bar) ----
		public EGate0Mode mode = EGate0Mode.EventStudy;
		public int variant;
		/// <summary>M6a: no implicit 0.25. The host sets this from the profile tick (tickSize()) before Configure. 0 / unset is an Error line, then a throw.</summary>
		public double tick;
		/// <summary>M6a: KD-02 DVP root. The host sets the Data1 profile root (p.root). Not an [Input].</summary>
		public string root;
		public long seed = 33;
		public double vaPct = 0.70;
		public Action<string> journal;
		/// <summary>Error sink. The host writes it at Error (one line) before a throw. Null only skips the write.</summary>
		public Action<string> error;
		/// <summary>Warning / Debug sinks (kd02-zero-entries diagnostics; null = off, nothing is formatted). _TestGate0 passes
		/// engineSink(Warning) / engineSink(Debug).</summary>
		public Action<string> warn, debug;
		// canary parameters (catalogue values where it gives one; see the _TestGate0 header for the rest)
		public double a253Gap = 0.005; public int a253Bar = 1, a253Minutes = 30; public bool a253Filter = true;
		public double dv01F = 0.15, dv01K = 1.0;
		public double dv10S = 0.5, dv10F = 0.20;
		// KD-02 (catalogue keller-b5 KD-02, DV-R4): DVP stream bar size in minutes (a canary parameter, not an engine constant; the
		// catalogue's 15m), time stop in DVP bars, stop rail k (sigma), stop pad in ATR (the DVP snapshot's ATR as of t-1)
		public int kd02Minutes = 15, kd02TimeStop = 19; public double kd02StopK = 3.0, kd02StopPadAtr = 0.1;
		/// <summary>A2-39 roll arm (G0-c). Reset = pre-registered behaviour, byte-identical output. BackAdjusted = report-only "~BA"
		/// cohort next to the Reset rows (EventStudy mode only). Set before Configure.</summary>
		public EGate0RollArm rollArm = EGate0RollArm.Reset;
		/// <summary>G0-c: true when the host fills Gate0Bar.splice / spliceOffset (_TestGate0: rollSpliceOn() / RollSpliceOffset);
		/// false = the roll bar is the splice and the offset is its open - the previous bar's close.</summary>
		public bool spliceFromHost;
		/// <summary>G0-c windows (Ettienne 2026-11-23 16:36 CT): decide on dev (trading days before 2023-01-01, data from Jul 2016),
		/// confirm on validation (2023-01-01 .. 2024-12-31). Nothing on or after DevEnd (2025-01-01) is registered.</summary>
		public static readonly DateTime G0cValFrom = new DateTime(2023, 1, 1);
		public const string BaSuffix = "~BA";
		public static bool IsBaType(string t) { return t != null && t.EndsWith(BaSuffix, StringComparison.Ordinal); }

		internal readonly _LevelStudy study = new _LevelStudy();
		/// <summary>G0-c: the ~BA cohort's own study (same config, session reference and 5m bars as `study`), so the Reset study,
		/// its level numbers and controls are untouched. Null in the Reset arm.</summary>
		internal _LevelStudy baStudy;
		public readonly Gate0Intent intent = new Gate0Intent();
		public readonly List<DateTime> rollDays = new List<DateTime>();
		public readonly List<DateTime> sessionDays = new List<DateTime>();
		public int Trades { get; private set; }
		/// <summary>Canary: sessions skipped live because they are a roll day or the session right after a roll splice (the session
		/// BEFORE a roll is only known afterwards: the strategy drops its trades from the reported totals via InRollWindow).</summary>
		public int RollSkips { get; private set; }
		/// <summary>Canary diagnostics (null outside Canary mode).</summary>
		public Gate0CanaryDiag Diag { get { return m_diag; } }
		private Gate0CanaryDiag m_diag;
		private HashSet<string> m_warned;
		private void warnOnce(string key, string msg)
		{
			var w = warn ?? journal; if (w == null) return;
			if (m_warned == null) m_warned = new HashSet<string>();
			if (m_warned.Add(key)) w(msg);
		}
		/// <summary>True when this is a verdict run (single family, 20 controls). Variant 0 is an overview only.</summary>
		public bool VerdictRun { get { return mode == EGate0Mode.Canary || variant != 0; } }

		// ---- state ----
		private readonly List<Gate0Session> m_hist = new List<Gate0Session>();   // completed sessions since the last roll, oldest first
		private Gate0Session m_cur;
		private DateTime m_day = DateTime.MinValue; private bool m_rthOn, m_studyOn;
		private readonly Gate0Bucket m_b1 = new Gate0Bucket(1), m_b5 = new Gate0Bucket(5), m_b15 = new Gate0Bucket(15), m_b30 = new Gate0Bucket(30);
		private readonly Gate0Atr m_atr5 = new Gate0Atr(14), m_atr30 = new Gate0Atr(14), m_atrD = new Gate0Atr(20);
		private readonly List<double> m_dailyRets = new List<double>(); private double m_prevDailyClose = double.NaN; private bool m_rollSplice;
		private readonly Gate0Vwap m_avWeek = new Gate0Vwap(), m_avMonth = new Gate0Vwap(), m_wkVwap = new Gate0Vwap(), m_avPc = new Gate0Vwap();
		private bool m_prevRth;   // AVWAP anchored at the prior RTH close: reset on the first bar after the RTH close
		private double m_lastC = double.NaN;
		private List<Gate0Profile> m_weekProfiles = new List<Gate0Profile>(), m_lastWeek; private int m_lastWeekAge; private DateTime m_weekKey;
		// DV sources: closed RTH 30m bars across sessions (reset at the roll) with their own profiles
		private sealed class Bar30 { public double h, l, c; public Gate0Profile prof; public bool pre; }
		private Gate0Profile m_block; private double m_blockH, m_blockL, m_blockC;
		private readonly List<Bar30> m_bars30 = new List<Bar30>();
		private sealed class DvPending { public string type; public int dir, bars, armCount; public double boxH, boxL, level; public bool rot, pre; }
		private readonly List<DvPending> m_dvPending = new List<DvPending>();
		private readonly List<Gate0DvLevel> m_dv = new List<Gate0DvLevel>();
		private readonly Dictionary<int, int> m_rotCool = new Dictionary<int, int>(); private int m_trendCool;
		private int m_mp; private bool m_inited;
		// G0-c: the parent owns a shadow engine (rollArm BackAdjusted, m_shadow) fed the same bars; the shadow keeps the multi-session
		// sources across the roll, shifts them at the splice and, at each RTH open, captures its candidates whose source holds
		// pre-splice bars. The parent registers those as "<T>~BA" after its own (Reset) levels.
		private Gate0Engine m_ba; private bool m_shadow;
		private readonly List<KeyValuePair<string, double[]>> m_baCands = new List<KeyValuePair<string, double[]>>(); private DateTime m_baCandDay;
		private readonly HashSet<Gate0Profile> m_baPreProfiles = new HashSet<Gate0Profile>();
		private bool m_blockPre;
		/// <summary>G0-c read-outs: splices applied by the shadow, ~BA levels registered by the parent.</summary>
		public int BaSplices { get { return m_ba != null ? m_ba.m_splices : m_splices; } }
		public int BaLevels { get; private set; }
		private int m_splices;
		/// <summary>G0-c (tests): the shadow engine (null in the Reset arm).</summary>
		public Gate0Engine BaShadow { get { return m_ba; } }

		// ---- public read-outs (tests) ----
		public IList<Gate0Session> History { get { return m_hist; } }
		public Gate0Session Current { get { return m_cur; } }
		public IList<Gate0DvLevel> DvLevels { get { return m_dv; } }
		public double SessionVwap { get { return m_cur != null ? m_cur.vwap.Value : double.NaN; } }
		public double Atr20d { get { return m_atrD.Value; } }
		public double Atr5 { get { return m_atr5.Value; } }
		public double Atr30 { get { return m_atr30.Value; } }


		// ================================ G0-F: families 14 Fib / 15 MtfConfluence (spec g0-fib-mtf, prereg gate0-prereg-fib-mtf) ================================
		// Pre-registered constants (prereg §2); never inputs, never optimized. Allocated only when !m_shadow and Variant is 14 or 15 (§7.1).
		public const int FibPivot = 20, FibRangeCount = 3, FibLookMult = 8, FibLegCalibN = 50, FibConfMinScore = 2;
		public const double FibMinLegAtr = 1.5, FibMinLegPctl = 0, FibConfTolAtr = 0.30;
		public const EFibRatioSet FibRatioSetG0 = EFibRatioSet.StandardExt;
		public const EFibConfMode FibConfModeG0 = EFibConfMode.Any;
		/// <summary>Slot labels (output only): FibTf1 = 15m, FibTf2 = 30m, FibTf3 = 60m (RTH-anchored), FibTf4 = daily.</summary>
		public static readonly string[] FibTfLabels = { "15m", "30m", "60m", "D" };
		public const int FibSlot15 = 0, FibSlot30 = 1, FibSlot60 = 2, FibSlotD = 3;
		/// <summary>§5.6: the G0-F Holm family (7 FIB + 3 CONF). AllTypes is unchanged.</summary>
		public static readonly string[] G0fTypes = { "FIB_236", "FIB_382", "FIB_500", "FIB_618", "FIB_786", "FIB_X1272", "FIB_X1618", "CONF_MTF", "CONF_FIBFAM", "CONF_MTF_FAM" };
		public const string ConfNoFib = "CONF_NOFIB";

		/// <summary>§6: tie rule from the host (FibInstrumentRules.TieRule of the Data1 asset class). Required on Variant 14/15; null = not set.</summary>
		public EPivotTieRule? fibTie;
		/// <summary>Output only (FIB CONFIG class=...): the host's asset class name.</summary>
		public string fibClass = "";
		/// <summary>Info sink (FIB CONFIG / FIB WARMUP / FIB CALIB). Null = not written.</summary>
		public Action<string> info;
		/// <summary>§5.6: report-only study (Variant 14/15, EventStudy only); null otherwise.</summary>
		internal _LevelStudy fibAux;

		private FibCore m_fib; private FibRthBucket m_fib60; private readonly int[] m_fibN = new int[FibConst.MaxSlots];
		private DateTime m_fibLastRth;   // close time of the last RTH Data1 bar of m_cur (the daily bar's time, §3.1 N1)
		private bool m_fibMidRoll;       // the current session had a roll after its first RTH bar: its daily τ-bar is not fed
		private readonly long[,] m_fibId = new long[FibConst.MaxSlots, 4]; private readonly DateTime[,] m_fibDay = new DateTime[FibConst.MaxSlots, 4];
		private FibClusterer m_fibCl, m_fibClW; private EFibConfSkip m_fibSkip;
		private DateTime m_fibOpenEt = DateTime.MaxValue; private double m_fibOpenPx = double.NaN;
		private readonly List<KeyValuePair<string, double[]>> m_fibAuxCands = new List<KeyValuePair<string, double[]>>();
		private List<KeyValuePair<string, double[]>> m_fibWitness = new List<KeyValuePair<string, double[]>>();

		/// <summary>True on Variant 14/15 in a level-study mode (the families that host the Fib core).</summary>
		public bool FibVariant { get { return mode != EGate0Mode.Canary && (variant == (int)EGate0Family.Fib || variant == (int)EGate0Family.MtfConfluence); } }
		/// <summary>Tests: the Fib core (null unless Variant 14/15 and not the shadow), the aux study, the last witness list and the
		/// last clusterers (Fib + witnesses; witnesses only), and the G0F REPORT rows of the last Finish.</summary>
		public FibCore Fib { get { return m_fib; } }
		internal _LevelStudy FibAux { get { return fibAux; } }
		public IList<KeyValuePair<string, double[]>> FibWitnesses { get { return m_fibWitness; } }
		public FibClusterer FibClusters { get { return m_fibCl; } }
		public FibClusterer FibClustersNoFib { get { return m_fibClW; } }
		public List<Gate0Result> FibReport { get; private set; } = new List<Gate0Result>();
		public int FibBars(int slot) { return m_fibN[slot]; }
		/// <summary>Tests: time stamp of the last daily τ-bar fed (§3.1 N1) and the Fib levels seen at the last registration.</summary>
		public DateTime FibLastDailyStamp { get; private set; }
		internal List<FibCand> FibLastLevels { get; private set; } = new List<FibCand>();

		/// <summary>§4.2 type of a Gate-0 ratio (StandardExt): FIB_236 ... FIB_786, FIB_X1272, FIB_X1618; null for ratios outside the set.</summary>
		public static string FibType(EFibRatio r)
		{
			switch (r)
			{
				case EFibRatio.R236: return "FIB_236";
				case EFibRatio.R382: return "FIB_382";
				case EFibRatio.R500: return "FIB_500";
				case EFibRatio.R618: return "FIB_618";
				case EFibRatio.R786: return "FIB_786";
				case EFibRatio.X1272: return "FIB_X1272";
				case EFibRatio.X1618: return "FIB_X1618";
				default: return null;
			}
		}
		/// <summary>§5.5 Gate-0 CONF type name; null for EFibConfType.None.</summary>
		public static string ConfTypeName(EFibConfType t)
		{
			switch (t)
			{
				case EFibConfType.Mtf: return "CONF_MTF";
				case EFibConfType.FibFam: return "CONF_FIBFAM";
				case EFibConfType.MtfFam: return "CONF_MTF_FAM";
				default: return null;
			}
		}
		/// <summary>§5.1.1 witness group of a candidate type (witness path); null = not a witness (SP*, DV*, GMM*, SIG*, the HCV arms).</summary>
		public static EFibWitness? WitnessGroup(string type)
		{
			switch (type)
			{
				case "POC": case "VAH": case "VAL": case "NPOC": case "WPOC": case "WVAH": case "WVAL": case "CVAH": case "CVAL": case "HVN": case "LVN":
					return EFibWitness.VolumeProfile;
				case "VWAP": case "VWAP+1": case "VWAP-1": case "AV_PH": case "AV_PL": case "AV_WK": case "AV_MO": case "AV_PC":
					return EFibWitness.Vwap;
				case "IBH": case "IBL": case "ONH": case "ONL": case "PDH": case "PDL": case "PDC":
					return EFibWitness.PriorDay;
				default: return null;
			}
		}
		/// <summary>§5.1.1 witness-path family predicate: families 1..8 and 11 (HvnLvn, base types) regardless of Variant.</summary>
		public static bool WitnessFamily(EGate0Family f)
		{
			switch (f)
			{
				case EGate0Family.PriorProfile: case EGate0Family.NakedPoc: case EGate0Family.IbEdge: case EGate0Family.Overnight:
				case EGate0Family.Avwap: case EGate0Family.Vwap: case EGate0Family.Weekly: case EGate0Family.CompositeVa: case EGate0Family.HvnLvn:
					return true;
				default: return false;
			}
		}

		/// <summary>The G0F pre-registration line (Variant 14/15 only, after the shared PreRegistration line).</summary>
		public string G0fPreRegistration()
		{
			string ratios = FibRatios.MaskText(FibRatios.Mask(FibRatioSetG0, 0));
			string report = variant == (int)EGate0Family.Fib
				? "FIB_<ratio>@15m/@30m/@60m/@D (per tau) and FIB_<ratio>@S" + FibPivot + "/@S" + (FibPivot << 1) + "/@S" + (FibPivot << 2) + " (per range, pooled across tau)"
				: ConfNoFib;
			return string.Format(CultureInfo.InvariantCulture,
				"G0F PRE-REGISTERED (spec g0-fib-mtf rev 1.5, prereg gate0-prereg-fib-mtf rev 1.5): variant({0} {1}) " +
				"tf(15m = RTH 15m buckets, 30m = RTH 30m buckets, 60m = RTH-anchored 09:30 FibRthBucket, D = RTH session bar stamped with its last RTH bar's close time) " +
				"engine(Fractal, layers 1, ATR/volume {2}, history {3}, tie {4}) ranges({5} doubling, strengths {6}/{7}/{8}) lookback({9} x s_j) minLeg({10} x ATR_tau, percentile off) ratios({11}) " +
				"asOf(levels from the first RTH open strictly after createdTime; a daily range confirmed at session D's close is first registered at the open of D+1) " +
				"age(sessions from the confirming session, 1..{12}) quality(FIB |D|/ATR_tau; CONF score) duplicates(same tick price and type once: higher tau, then larger strength) " +
				"conf(mode {13}, minScore {14}, no near filter, tol {15} x m_atr5 at the RTH open, ref RTH open price, witnesses VolumeProfile/Vwap/PriorDay) roll(Reset) " +
				"g0c(BackAdjusted refused on 14/15; the shadow never allocates the core) devEnd({16:yyyy-MM-dd}); " +
				"Holm G0-F m = {17} over {18} (replaces the shared line's m = {19} for this run); report-only {20} outside Holm",
				variant, (EGate0Family)variant, FibConst.AtrLength, FibConst.History, fibTie.HasValue ? fibTie.Value.ToString() : "?", FibRangeCount,
				FibPivot, FibPivot << 1, FibPivot << 2, FibLookMult, FibConst.Num(FibMinLegAtr), ratios, MaxAge,
				FibConfModeG0, FibConfMinScore, FibConst.Num(FibConfTolAtr), DevEnd, G0fTypes.Length, string.Join(",", G0fTypes), AllTypes.Length, report);
		}

		/// <summary>§8 FIB CONFIG (Info, once at Configure on Variant 14/15).</summary>
		public string FibConfigLine()
		{
			return string.Format(CultureInfo.InvariantCulture,
				"FIB CONFIG class={0} root={1} tick={2} tie={3} tfs={4} pivot={5} ranges={6} strengths={7}/{8}/{9} look={10} minLegAtr={11} legPctl={12} legCalibN={13} ratios={14} " +
				"mode={15} tolAtr={16} atr5=Gate0 m_atr5 (Wilder 14, RTH 5m) minScore={17} nearAtr=off witnesses=VolumeProfile,Vwap,PriorDay dailySession=RTH h60Align=09:30",
				fibClass, root, FibConst.Num(tick), fibTie.HasValue ? fibTie.Value.ToString() : "?", string.Join(",", FibTfLabels), FibPivot, FibRangeCount,
				FibPivot, FibPivot << 1, FibPivot << 2, FibLookMult, FibConst.Num(FibMinLegAtr), FibConst.Num(FibMinLegPctl), FibLegCalibN,
				FibRatios.MaskText(FibRatios.Mask(FibRatioSetG0, 0)), FibConfModeG0, FibConst.Num(FibConfTolAtr), FibConfMinScore);
		}

		/// <summary>§7.1: allocate the Fib core, the 60m bucket, the clusterers and fibAux (Variant 14/15, !m_shadow only).</summary>
		private string fibConfigure()
		{
			if (!fibTie.HasValue) return "FIB: tie rule not set (the host sets fibTie from FibInstrumentRules.TieRule of the Data1 asset class)";
			var st = new FibCoreSettings
			{
				slotLabels = (string[])FibTfLabels.Clone(), pivot = FibPivot, ranges = FibRangeCount, lookMult = FibLookMult,
				minLegAtr = FibMinLegAtr, minLegPctl = FibMinLegPctl, legCalibN = FibLegCalibN, ratioMask = FibRatios.Mask(FibRatioSetG0, 0),
				tick = tick, tieRule = fibTie.Value
			};
			m_fib = new FibCore(st) { journal = journal, info = info, debug = debug };
			m_fib60 = new FibRthBucket();
			m_fib60.closed = x => fibFeed(FibSlot60, x.time, x.time.Date, x.o, x.h, x.l, x.c, x.v);
			if (variant == (int)EGate0Family.MtfConfluence) { m_fibCl = new FibClusterer(); m_fibClW = new FibClusterer(); }
			if (mode == EGate0Mode.EventStudy) fibAux = new _LevelStudy { config = study.config, tickSize = tick };
			if (info != null) info(FibConfigLine());
			return null;
		}

		/// <summary>One closed τ-bar into a slot; records the trading day of every new set (the age key, §4.2).</summary>
		private void fibFeed(int slot, DateTime time, DateTime day, double o, double h, double l, double c, double v)
		{
			if (m_fib == null) return;
			if (!m_fib.Add(slot, ++m_fibN[slot], time, o, h, l, c, v)) return;
			for (int j = 1; j <= FibRangeCount; j++)
			{
				FibSwingInfo s;
				if (m_fib.Range(slot, j, out s) && s.rangeId != m_fibId[slot, j - 1]) { m_fibId[slot, j - 1] = s.rangeId; m_fibDay[slot, j - 1] = day.Date; }
			}
		}

		/// <summary>§3.1 daily τ-bar: the RTH session bar, stamped with the close time of its last RTH bar (fed when closeRth closes it).</summary>
		private void fibDaily(Gate0Session s)
		{
			if (m_fib == null || s == null || !s.HasRth) return;
			if (m_fibMidRoll)
			{
				// Analyst N-F check on #222 (reading #4): a mid-session roll reset the daily slot after this session's RTH began,
				// so the session bar would mix pre-roll prices into the new contract. It is not fed.
				m_fibMidRoll = false;
				if (info != null) info("FIB DAILY skip day=" + s.day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " reason=mid-session roll (daily bar not fed)");
				return;
			}
			FibLastDailyStamp = m_fibLastRth;
			fibFeed(FibSlotD, m_fibLastRth, s.day, s.rthO, s.rthH, s.rthL, s.rthC, s.profile.total);
		}

		/// <summary>§4.2 age: sessions from the set's creation session to the registering session (prior session or overnight = 1).</summary>
		private int fibAge(DateTime created, DateTime reg)
		{
			int a = sessionDays.BinarySearch(created.Date); if (a < 0) a = ~a;
			int b = sessionDays.BinarySearch(reg.Date); if (b < 0) b = ~b;
			return Math.Max(1, b - a);
		}

		internal struct FibCand { public string type; public double price; public int slot, strength, age; public long rangeId; public double quality; }

		/// <summary>Every current Fib level (FibCore.CollectLevels) of a set created before the RTH open bar, all slots and ranges, with
		/// age and quality. Order: slots high to low, then strengths high to low, then ratio order, so the §4.2 duplicate winner comes first.</summary>
		private List<FibCand> fibLevels(DateTime openEt, DateTime regDay)
		{
			var res = new List<FibCand>(); var buf = new List<FibLevel>();
			for (int sl = FibConst.MaxSlots - 1; sl >= 0; sl--)
			{
				buf.Clear(); m_fib.CollectLevels(sl, buf);
				for (int j = FibRangeCount; j >= 1; j--)
				{
					FibSwingInfo s;
					if (!m_fib.Range(sl, j, out s) || !(s.createdTime < openEt)) continue;
					DateTime cd = s.rangeId == m_fibId[sl, j - 1] ? m_fibDay[sl, j - 1] : s.createdTime.Date;
					int age = fibAge(cd, regDay);
					foreach (var lv in buf)
					{
						if (lv.range != j || lv.rangeId != s.rangeId) continue;
						string ty = FibType(lv.ratio); if (ty == null) continue;
						res.Add(new FibCand { type = ty, price = lv.price, slot = sl, strength = lv.strength, rangeId = lv.rangeId, age = age, quality = s.legAtr });
					}
				}
			}
			return res;
		}

		/// <summary>§5.1.1 witness list (never registered): families 1..8 and 11 regardless of Variant, witness types only, plus PDH/PDL/PDC.</summary>
		private List<KeyValuePair<string, double[]>> fibWitnesses()
		{
			var w = new List<KeyValuePair<string, double[]>>();
			foreach (var kv in candidates(null, WitnessFamily, false))
				if (WitnessGroup(kv.Key).HasValue) w.Add(new KeyValuePair<string, double[]>(kv.Key, new[] { Math.Round(kv.Value[0] / tick) * tick, kv.Value[1], kv.Value[2] }));
			Gate0Session p1 = m_hist.Count > 0 ? m_hist[m_hist.Count - 1] : null;
			if (p1 != null && p1.HasRth)
			{
				w.Add(new KeyValuePair<string, double[]>("PDH", new[] { Math.Round(p1.rthH / tick) * tick, 1, double.NaN }));
				w.Add(new KeyValuePair<string, double[]>("PDL", new[] { Math.Round(p1.rthL / tick) * tick, 1, double.NaN }));
				w.Add(new KeyValuePair<string, double[]>("PDC", new[] { Math.Round(p1.rthC / tick) * tick, 1, double.NaN }));
			}
			return w;
		}

		private static string fibTfText(int mask)
		{
			var sb = new StringBuilder();
			for (int i = 0; i < FibTfLabels.Length; i++) if ((mask & (1 << i)) != 0) { if (sb.Length > 0) sb.Append('|'); sb.Append(FibTfLabels[i]); }
			return sb.Length > 0 ? sb.ToString() : "-";
		}
		private static string fibFamText(int mask)
		{
			var sb = new StringBuilder();
			for (int g = (int)EFibWitness.VolumeProfile; g <= (int)EFibWitness.Dvp; g++) if ((mask & (1 << g)) != 0) { if (sb.Length > 0) sb.Append('|'); sb.Append(((EFibWitness)g).ToString()); }
			return sb.Length > 0 ? sb.ToString() : "-";
		}
		private void fibConfLine(FibClusterer cl)
		{
			if (debug == null) return;
			if (cl.ClusterCount == 0) { debug("FIB CONF n=0"); return; }
			var t = cl.At(0);
			debug(string.Format(CultureInfo.InvariantCulture, "FIB CONF n={0} top: score={1} tf={2} fam={3} price={4}", cl.ClusterCount, t.score, fibTfText(t.tfMask), fibFamText(t.famMask), FibConst.Num(t.price)));
		}

		/// <summary>Family 14/15 candidates for the session that opens now (registration path only). Variant 14: the 7 FIB types,
		/// duplicates merged (§4.2), and the aux per-τ / per-range splits (not merged). Variant 15: the CONF types (§5.5) and the
		/// aux CONF_NOFIB rows. addQ applies the 1..MaxAge filter.</summary>
		private void fibCandidates(Action<string, double, int, double> addQ)
		{
			m_fibAuxCands.Clear();
			DateTime openEt = m_fibOpenEt, regDay = m_cur != null ? m_cur.day : m_day;
			Action<string, double, int, double> aux = (ty, px, age, q) => { if (fibAux != null && px > 0 && age >= 1 && age <= MaxAge) m_fibAuxCands.Add(new KeyValuePair<string, double[]>(ty, new[] { px, age, q })); };
			if (variant == (int)EGate0Family.Fib)
			{
				var lv = fibLevels(openEt, regDay); FibLastLevels = lv;
				var seen = new HashSet<string>(StringComparer.Ordinal);
				foreach (var c in lv)
					if (seen.Add(c.type + "@" + ((long)Math.Round(c.price / tick)).ToString(CultureInfo.InvariantCulture))) addQ(c.type, c.price, c.age, c.quality);
				foreach (var c in lv) aux(c.type + "@" + FibTfLabels[c.slot], c.price, c.age, c.quality);
				foreach (var c in lv) aux(c.type + "@S" + c.strength.ToString(CultureInfo.InvariantCulture), c.price, c.age, c.quality);
				return;
			}
			// Variant 15 (§5.1–§5.5)
			m_fibCl.Clear(); m_fibClW.Clear();
			EFibConfSkip skip; double atr5 = m_atr5.Value, tol = FibConfluence.Tolerance(FibConfTolAtr, atr5, out skip);
			string sk = FibConfluence.SkipTransition(ref m_fibSkip, skip, atr5);
			if (sk != null && debug != null) debug(sk);
			if (skip != EFibConfSkip.None) return;
			m_fibWitness = fibWitnesses();
			FibLastLevels = fibLevels(openEt, regDay);
			foreach (var c in FibLastLevels) m_fibCl.Add(c.price, (EFibWitness)c.slot, c.rangeId);
			foreach (var w in m_fibWitness) { var g = WitnessGroup(w.Key).Value; m_fibCl.Add(w.Value[0], g, -1); m_fibClW.Add(w.Value[0], g, -1); }
			m_fibCl.Cluster(tol, m_fibOpenPx); fibConfLine(m_fibCl);
			for (int i = 0; i < m_fibCl.ClusterCount; i++)
			{
				var c = m_fibCl.At(i);
				if (!FibConfluence.Qualifies(c, FibConfModeG0, FibConfMinScore)) continue;
				string ty = ConfTypeName(FibConfluence.ConfType(c.tfCount, c.famCount)); if (ty == null) continue;
				addQ(ty, c.price, 1, c.score);
			}
			m_fibClW.Cluster(tol, m_fibOpenPx); fibConfLine(m_fibClW);
			for (int i = 0; i < m_fibClW.ClusterCount; i++) { var c = m_fibClW.At(i); if (FibConfluence.QualifiesNoFib(c)) aux(ConfNoFib, c.price, 1, c.score); }
		}

		/// <summary>§5.6 report-only rows: fibAux analysed and scored like the main rows, pHolm / verdict cleared, G0F REPORT lines only.</summary>
		private void fibReport()
		{
			FibReport = new List<Gate0Result>();
			if (fibAux == null) return;
			fibAux.Finish();
			var kept = new List<LevelEvent>();
			foreach (var e in fibAux.Events) if (e.day < DevEnd && !InRollWindow(e.day)) kept.Add(e);
			var a2l = _LevelStudy.Analyse(kept, fibAux.config);
			var a2 = new Dictionary<string, LevelTypeResult>(StringComparer.Ordinal);
			foreach (var r in a2l) { r.pHolm = double.NaN; r.verdict = ""; a2[r.type] = r; }
			foreach (var kv in pairDiffs(kept))
			{
				var r = new Gate0Result { type = kv.Key, verdictRun = VerdictRun };
				LevelTypeResult lr; a2.TryGetValue(kv.Key, out lr);
				ScoreEdge(r, kv.Value, lr, seed);
				r.pHolm = double.NaN; r.verdict = ""; r.a2Verdict = "";
				FibReport.Add(r);
				if (journal != null) journal(G0fReportLine(r));
			}
		}

		/// <summary>§8 G0F REPORT line: type, levels, touches, pairs, edge, t, p, CI; no Holm and no verdict.</summary>
		public static string G0fReportLine(Gate0Result r)
		{
			return string.Format(CultureInfo.InvariantCulture,
				"G0F REPORT type({0}) levels({1}) touched({2}) pairs({3}) edgeR({4:+0.000;-0.000;0.000}) t({5:0.00}) p({6:0.0000}) ci95[{7:0.000},{8:0.000}] report-only (outside Holm, no verdict)",
				r.type, r.levels, r.touches, r.pairs, r.edge, r.t, r.p, r.ciLo, r.ciHi);
		}

		/// <summary>Paired A2-33 differences per type for the session block bootstrap (main rows and the G0-F aux rows).</summary>
		private static SortedDictionary<string, List<KeyValuePair<DateTime, double>>> pairDiffs(List<LevelEvent> kept)
		{
			var ctlBy = new Dictionary<string, List<LevelEvent>>();
			foreach (var e in kept)
			{
				if (!e.control) continue;
				string k = e.type + "|" + e.day.Ticks + "|" + e.levelNo; List<LevelEvent> c;
				if (!ctlBy.TryGetValue(k, out c)) ctlBy[k] = c = new List<LevelEvent>(); c.Add(e);
			}
			var diffs = new SortedDictionary<string, List<KeyValuePair<DateTime, double>>>(StringComparer.Ordinal);
			foreach (var e in kept)
			{
				if (e.control) continue;
				List<KeyValuePair<DateTime, double>> dl;
				if (!diffs.TryGetValue(e.type, out dl)) diffs[e.type] = dl = new List<KeyValuePair<DateTime, double>>();
				List<LevelEvent> ctl; ctlBy.TryGetValue(e.type + "|" + e.day.Ticks + "|" + e.levelNo, out ctl);
				double d = PairedReaction(e, ctl);
				if (!double.IsNaN(d)) dl.Add(new KeyValuePair<DateTime, double>(e.day, d));
			}
			return diffs;
		}

		/// <summary>A2-53 sweep cell: Variant 100..123 -> idx = Variant-100; gap g = {0.3,0.5,0.8}%[idx/8]; j = 1 + (idx/4)%2;
		/// bar = (idx/2)%2 == 0 ? 30m : 15m; vol filter = idx%2 == 0 (on). Variant 5 = the default cell 108 (0.5%, j=1, 30m, filter on).</summary>
		public static bool DecodeA253(int v, out double gap, out int j, out int minutes, out bool filter)
		{
			gap = 0.005; j = 1; minutes = 30; filter = true;
			if (v == (int)EGate0Canary.A2_53) return true;
			if (v < 100 || v > 123) return false;
			int i = v - 100; double[] g = { 0.003, 0.005, 0.008 };
			gap = g[i / 8]; j = 1 + (i / 4) % 2; minutes = (i / 2) % 2 == 0 ? 30 : 15; filter = i % 2 == 0;
			return true;
		}
		/// <summary>KD-02 sweep cell (catalogue: <= 4 cells): Variant 130..133 -> idx = Variant-130; time stop = {19, 40}[idx % 2] DVP bars,
		/// stop rail k = {3.0, 2.5}[idx / 2] sigma. Variant 8 = the default cell 130 (19 bars, 3 sigma).</summary>
		public static bool DecodeKd02(int v, out int timeStop, out double stopK)
		{
			timeStop = 19; stopK = 3.0;
			if (v == (int)EGate0Canary.KD02) return true;
			if (v < 130 || v > 133) return false;
			int i = v - 130; timeStop = i % 2 == 0 ? 19 : 40; stopK = i / 2 == 0 ? 3.0 : 2.5;
			return true;
		}
		private EGate0Canary Cv { get { return variant >= 130 ? EGate0Canary.KD02 : variant >= 100 ? EGate0Canary.A2_53 : (EGate0Canary)variant; } }
		public string CanaryName { get {
			if (Cv == EGate0Canary.KD02) return string.Format(CultureInfo.InvariantCulture, "KD02[{0}m stop={1:0.0}s time={2}]", kd02Minutes, kd02StopK, kd02TimeStop);
			if (Cv != EGate0Canary.A2_53) return Cv.ToString(); return string.Format(CultureInfo.InvariantCulture, "A2_53[g={0:0.0}% j={1} {2}m filter={3}]", a253Gap * 100, a253Bar, a253Minutes, a253Filter ? "on" : "off"); } }

		public string Configure()
		{
			if (!(tick > 0) || double.IsInfinity(tick))
			{
				var ex = new InvalidOperationException("G0: tick must be > 0");
				if (error != null) error(ex.Message);
				throw ex;
			}
			if (mode == EGate0Mode.Canary && !((variant >= 0 && variant <= 8) || (variant >= 100 && variant <= 123) || (variant >= 130 && variant <= 133))) return "Canary Variant must be 0..8, 100..123 (A2-53 sweep) or 130..133 (KD-02 sweep)";
			if (mode != EGate0Mode.Canary && (variant < 0 || variant > 15)) return "level-study Variant must be 0..15";
			if (rollArm == EGate0RollArm.BackAdjusted && FibVariant) return "G0-c RollArm BackAdjusted is not available for Variant 14/15 (G0-F v1)";
			if (rollArm == EGate0RollArm.BackAdjusted && mode != EGate0Mode.EventStudy) return "G0-c RollArm BackAdjusted runs in EventStudy mode only";
			if (mode == EGate0Mode.Canary && Cv == EGate0Canary.A2_53) DecodeA253(variant, out a253Gap, out a253Bar, out a253Minutes, out a253Filter);
			if (mode == EGate0Mode.Canary && m_diag == null) m_diag = new Gate0CanaryDiag();
			if (mode == EGate0Mode.Canary && Cv == EGate0Canary.KD02)
			{
				DecodeKd02(variant, out kd02TimeStop, out kd02StopK);
				string ke = kd02Init(); if (ke != null) return ke;
			}
			study.tickSize = tick;
			study.config.enabled = true; study.config.to = DevEnd.AddDays(-1); study.config.maxAge = MaxAge;
			study.config.controls = Controls; study.config.reactionBars = ReactionBars5m;
			study.config.controlsEitherSide = true; study.config.reactionAfterTouch = true;
			if (mode != EGate0Mode.Canary && variant == 0) study.config.controls = 5;   // memory: overview only, NOT a verdict run
			m_inited = true;
			string err = study.Configure();
			if (err == null && journal != null && StudyMode && !m_shadow) journal(PreRegistration());
			if (err == null && FibVariant && StudyMode && !m_shadow)
			{
				// G0-F §7.1: the core, the 60m bucket, the clusterers and fibAux exist only here (never in the G0-c shadow)
				if (!fibTie.HasValue) err = "FIB: tie rule not set (the host sets fibTie from FibInstrumentRules.TieRule of the Data1 asset class)";
				else { if (journal != null) journal(G0fPreRegistration()); err = fibConfigure(); }
			}
			if (err == null && rollArm == EGate0RollArm.BackAdjusted && !m_shadow)
			{
				baStudy = new _LevelStudy { config = study.config, tickSize = tick };
				m_ba = new Gate0Engine { mode = mode, variant = variant, tick = tick, root = root, seed = seed, vaPct = vaPct, rollArm = EGate0RollArm.BackAdjusted, spliceFromHost = spliceFromHost, m_shadow = true, journal = journal };
				err = m_ba.Configure();
				if (err == null && journal != null) journal(G0cPreRegistration());
			}
			return err;
		}

		/// <summary>G0-c pre-registration line (BackAdjusted arm only).</summary>
		public static string G0cPreRegistration()
		{
			return "G0C PRE-REGISTERED (Ettienne 2026-11-23 16:36 CT, report-only test, not a policy): arm(BackAdjusted) = multi-session sources kept across the roll and shifted by the splice offset (ticks) at the splice bar; " +
				"cohort <T>" + BaSuffix + " = levels whose source holds pre-splice bars, registered after the Reset levels, scored outside the Holm family; Reset rows unchanged; roll session +-1 dropped; " +
				"PASS = dev (Jul 2016 - 2022) t > 2 AND edgeR >= the Reset type's edgeR (same window); validation 2023-2024 reported to confirm; n < 30 pairs = INCONCLUSIVE; no cash-terms arm (no SPX cash data)";
		}

		private bool StudyMode { get { return mode != EGate0Mode.Canary; } }
		private bool Fam(EGate0Family f) { return variant == 0 || variant == (int)f; }
		private static bool IsRthTime(TimeSpan t) { return t > new TimeSpan(9, 30, 0) && t <= new TimeSpan(16, 0, 0); }

		/// <summary>Feed one CLOSED Data1 bar. mp = current market position sign (0 in study modes).</summary>
		public void Bar(Gate0Bar b, int mp = 0)
		{
			if (!m_inited) Configure();
			if (m_ba != null) m_ba.Bar(b);   // G0-c shadow first: it captures its candidates at its own RTH open on this same bar
			m_mp = mp;
			if (b.day != m_day) newDay(b);
			if (b.roll) onRoll(b.day);
			if (m_shadow && (spliceFromHost ? b.splice : b.roll)) baSplice(b);
			if (m_kd != null) kd02Feed(b);
			TimeSpan t = b.et.TimeOfDay;
			bool rth = IsRthTime(t);
			DateTime e; double o, h, l, c, v;
			if (m_b1.PreBar(b.et, out e, out o, out h, out l, out c, out v)) on1m(e, o, h, l, c, v);
			if (m_b5.PreBar(b.et, out e, out o, out h, out l, out c, out v)) on5m(e, o, h, l, c, v);
			if (m_b15.PreBar(b.et, out e, out o, out h, out l, out c, out v)) on15m(e, o, h, l, c, v);
			if (m_b30.PreBar(b.et, out e, out o, out h, out l, out c, out v)) on30m(e, o, h, l, c, v);
			// Educator review G1 (both analysts), NEW PRE-REGISTRATION: the intraday ATRs restart at the splice like the daily one,
			// so the first 5m/30m TR on the new contract is that bucket's own range, not the cross-contract gap. Done AFTER the
			// PreBar flush: on tick data a bucket still open from the old contract closes here and keeps its legitimate TR.
			if (b.roll) { m_atr5.ResetPrev(); m_atr30.ResetPrev(); }
			if (m_fib != null)
			{
				// G0-F §3.1: on a roll the open 60m bucket closes first (as the PreBar flush above), then the engines reset (§2.5)
				if (b.roll) { m_fib60.Flush(); m_fib.OnRoll(b.et); if (m_rthOn) m_fibMidRoll = true; }   // roll after the session's first RTH bar
				m_fib60.Add(b.et, b.day, b.o, b.h, b.l, b.c, b.v);
				if (rth) m_fibLastRth = b.et;
			}
			double tp = (b.h + b.l + b.c) / 3;
			if (!rth && m_prevRth) m_avPc.Reset();
			m_prevRth = rth;
			if (rth && !m_rthOn) rthOpen(b);   // levels are registered from data that closed BEFORE this bar
			m_wkVwap.Add(tp, b.v); m_avWeek.Add(tp, b.v); m_avMonth.Add(tp, b.v); m_avPc.Add(tp, b.v);
			if (rth)
			{
				var s = m_cur;
				if (b.h > s.rthH) { s.rthH = b.h; s.avHi.Reset(); }
				if (b.l < s.rthL) { s.rthL = b.l; s.avLo.Reset(); }
				s.avHi.Add(tp, b.v); s.avLo.Add(tp, b.v);
				s.rthC = b.c; s.vwap.Add(tp, b.v); s.profile.Add(b.h, b.l, b.v);
				if (t <= new TimeSpan(10, 30, 0)) { if (b.h > s.ibH) s.ibH = b.h; if (b.l < s.ibL) s.ibL = b.l; }
				if (m_block == null) { m_block = new Gate0Profile(tick); m_blockH = double.MinValue; m_blockL = double.MaxValue; m_blockPre = false; }
				m_block.Add(b.h, b.l, b.v); if (b.h > m_blockH) m_blockH = b.h; if (b.l < m_blockL) m_blockL = b.l; m_blockC = b.c;
				foreach (var old in m_hist) if (old.pocNaked && b.l <= old.poc && old.poc <= b.h) old.pocNaked = false;
				foreach (var dv in m_dv) if (!dv.touched && b.day >= dv.validFrom && b.l <= dv.price && dv.price <= b.h) dv.touched = true;
				m_b1.Add(b.et, b.o, b.h, b.l, b.c, b.v); m_b5.Add(b.et, b.o, b.h, b.l, b.c, b.v); m_b15.Add(b.et, b.o, b.h, b.l, b.c, b.v); m_b30.Add(b.et, b.o, b.h, b.l, b.c, b.v);
			}
			else if (m_cur != null && !m_rthOn)
			{
				if (b.h > m_cur.onH) m_cur.onH = b.h; if (b.l < m_cur.onL) m_cur.onL = b.l;
			}
			if (rth)
			{
				if (m_b1.PostBar(b.et)) on1m(m_b1.end, m_b1.o, m_b1.h, m_b1.l, m_b1.c, m_b1.v);
				if (m_b5.PostBar(b.et)) on5m(m_b5.end, m_b5.o, m_b5.h, m_b5.l, m_b5.c, m_b5.v);
				if (m_b15.PostBar(b.et)) on15m(m_b15.end, m_b15.o, m_b15.h, m_b15.l, m_b15.c, m_b15.v);
				if (m_b30.PostBar(b.et)) on30m(m_b30.end, m_b30.o, m_b30.h, m_b30.l, m_b30.c, m_b30.v);
			}
			if (mode == EGate0Mode.Canary) canaryBar(b, rth);
			m_lastC = b.c;
		}

		// ================================ sessions =================================
		private void newDay(Gate0Bar b)
		{
			closeRth();
			if (m_cur != null && m_cur.HasRth)
			{
				m_hist.Add(m_cur); if (m_hist.Count > HistoryCap) m_hist.RemoveAt(0);
				m_weekProfiles.Add(m_cur.profile);
			}
			DateTime wk = b.day.AddDays(-(((int)b.day.DayOfWeek + 6) % 7));
			if (wk != m_weekKey)
			{
				m_avWeek.Reset(); m_wkVwap.Reset();
				if (m_weekProfiles.Count > 0) { m_lastWeek = m_weekProfiles; m_lastWeekAge = 1; }
				m_weekProfiles = new List<Gate0Profile>(); m_weekKey = wk;
			}
			else if (m_lastWeek != null) m_lastWeekAge++;
			m_cur = new Gate0Session(b.day, tick);
			m_day = b.day; m_rthOn = false; sessionDays.Add(b.day);
			if (sessionDays.Count < 2 || sessionDays[sessionDays.Count - 2].Month != b.day.Month) m_avMonth.Reset();
			canaryNewDay();
		}

		private void onRoll(DateTime day)
		{
			if (rollDays.Count == 0 || rollDays[rollDays.Count - 1] != day) rollDays.Add(day);
			if (m_cur != null) m_cur.roll = true;
			// A2-39 Reset: forget every multi-session source built on the old contract (the G0-c shadow keeps them; see baSplice)
			if (!m_shadow)
			{
				m_hist.Clear(); m_weekProfiles.Clear(); m_lastWeek = null; m_avWeek.Reset(); m_avMonth.Reset(); m_wkVwap.Reset(); m_avPc.Reset();
				m_bars30.Clear(); m_dvPending.Clear(); m_dv.Clear(); m_rotCool.Clear(); m_trendCool = 0;
			}
			// ATR5/ATR30 restart in Bar(), after the PreBar flush of buckets still open from the old contract (see there).
			m_atrD.ResetPrev(); m_rollSplice = true;
		}

		/// <summary>G0-c shadow only: back-adjust every multi-session source (and the open buckets / session) built before this splice
		/// bar by the splice offset rounded to ticks, and mark it pre-splice. Called before the bar's own data is added.</summary>
		private void baSplice(Gate0Bar b)
		{
			double off = spliceFromHost && !double.IsNaN(b.spliceOffset) ? b.spliceOffset : (double.IsNaN(m_lastC) ? 0 : b.o - m_lastC);
			long k = (long)Math.Round(off / tick); double o = k * tick;
			var done = new HashSet<Gate0Profile>();
			Action<Gate0Profile> shiftProf = pr => { if (pr != null && done.Add(pr)) pr.Shift(k); };
			foreach (var s in m_hist) baShiftSession(s, o, k, shiftProf);
			if (m_cur != null) baShiftSession(m_cur, o, k, shiftProf);
			foreach (var pr in m_weekProfiles) { shiftProf(pr); m_baPreProfiles.Add(pr); }
			if (m_lastWeek != null) foreach (var pr in m_lastWeek) { shiftProf(pr); m_baPreProfiles.Add(pr); }
			m_avWeek.Shift(o); m_avMonth.Shift(o); m_wkVwap.Shift(o); m_avPc.Shift(o);
			foreach (var x in m_bars30) { x.h += o; x.l += o; x.c += o; shiftProf(x.prof); x.pre = true; }
			if (m_block != null) { shiftProf(m_block); m_blockH += o; m_blockL += o; m_blockC += o; m_blockPre = true; }
			foreach (var p in m_dvPending) { p.boxH += o; p.boxL += o; p.level += o; p.pre = true; }
			foreach (var d in m_dv) { d.price += o; d.baPre = true; }
			foreach (var bk in new[] { m_b1, m_b5, m_b15, m_b30 }) if (bk.open) { bk.o += o; bk.h += o; bk.l += o; bk.c += o; }
			if (!double.IsNaN(m_lastC)) m_lastC += o;
			m_splices++;
			if (journal != null)
				journal(string.Format(CultureInfo.InvariantCulture, "G0C SPLICE day({0:yyyy-MM-dd}) bar({1:yyyy-MM-dd HH:mm} ET) offset({2:0.00}) offTicks({3}) source({4}) sessions({5}) weekProfiles({6}) dvLevels({7}) dvPending({8}) bars30({9})",
					b.day, b.et, o, k, spliceFromHost && !double.IsNaN(b.spliceOffset) ? "host" : "open-prevClose", m_hist.Count, m_weekProfiles.Count + (m_lastWeek != null ? m_lastWeek.Count : 0), m_dv.Count, m_dvPending.Count, m_bars30.Count));
		}

		private static bool finite(double x) { return !double.IsNaN(x) && x > double.MinValue && x < double.MaxValue; }
		private static void baShiftSession(Gate0Session s, double o, long k, Action<Gate0Profile> shiftProf)
		{
			if (finite(s.rthO)) s.rthO += o; if (finite(s.rthH)) s.rthH += o; if (finite(s.rthL)) s.rthL += o; if (finite(s.rthC)) s.rthC += o;
			if (finite(s.ibH)) s.ibH += o; if (finite(s.ibL)) s.ibL += o; if (finite(s.onH)) s.onH += o; if (finite(s.onL)) s.onL += o;
			shiftProf(s.profile);
			shiftKeys(s.tpo, k); shiftKeys(s.tpoLast, k);
			s.vwap.Shift(o); s.avHi.Shift(o); s.avLo.Shift(o);
			if (finite(s.poc)) s.poc += o; if (finite(s.vah)) s.vah += o; if (finite(s.val)) s.val += o;
			for (int i = 0; i < s.closes1m.Count; i++) s.closes1m[i] += o;
			if (s.rth1m != null) for (int i = 0; i < s.rth1m.Count; i++) { var r = s.rth1m[i]; r.o += o; r.h += o; r.l += o; r.c += o; s.rth1m[i] = r; }
			// pkSum (ln H/L of 5m bars) and hCv (a bandwidth) are not shifted: ratio / width terms, documented approximation for A2-32
			s.baPre = true;
		}
		private static void shiftKeys(Dictionary<long, int> d, long k)
		{
			if (k == 0 || d.Count == 0) return;
			var old = new List<KeyValuePair<long, int>>(d); d.Clear();
			foreach (var kv in old) d[kv.Key + k] = kv.Value;
		}

		private void rthOpen(Gate0Bar b)
		{
			m_rthOn = true;
			var s = m_cur; s.rthO = b.o;
			m_fibOpenEt = b.et; m_fibOpenPx = b.o;   // G0-F: the as-of bar and the clustering reference
			m_block = null; m_blockPre = false;
			if (StudyMode)
			{
				study.BeginSession(b.day); if (baStudy != null) baStudy.BeginSession(b.day); if (fibAux != null) fibAux.BeginSession(b.day);
				m_studyOn = b.day < DevEnd && !m_shadow;
				if (m_shadow) { if (b.day < DevEnd) baCapture(b); }
				else if (m_studyOn) registerLevels(b);
			}
			canaryRthOpen(b);
		}

		private void closeRth()
		{
			if (m_cur == null || !m_cur.HasRth) return;
			var s = m_cur;
			if (m_fib != null) fibDaily(s);   // G0-F §3.1: the daily τ-bar, stamped with the last RTH bar's close time
			double poc, vah, val;
			if (s.profile.ValueArea(vaPct, out poc, out vah, out val)) { s.poc = poc; s.vah = vah; s.val = val; }
			closeBlock();
			if (s.rth1m != null && s.rth1m.Count > 0) { s.hCv = _ProfileStats.KdeSweep(s.rth1m, tick, HcvDistribution).hCv; s.rth1m = null; }
			m_atrD.Add(s.rthH, s.rthL, s.rthC);
			if (!double.IsNaN(m_prevDailyClose) && !m_rollSplice) { m_dailyRets.Add(Math.Log(s.rthC / m_prevDailyClose)); if (m_dailyRets.Count > 300) m_dailyRets.RemoveAt(0); }
			m_prevDailyClose = s.rthC; m_rollSplice = false;
			// expire DV levels (sessions counted from validFrom, this one included)
			for (int i = m_dv.Count - 1; i >= 0; i--) if (m_dv[i].touched || SessionsSince(m_dv[i].validFrom) >= m_dv[i].expirySessions) m_dv.RemoveAt(i);
		}

		private int SessionsSince(DateTime d)
		{
			int i = sessionDays.BinarySearch(d.Date); if (i < 0) i = ~i;
			return sessionDays.Count - 1 - i + (sessionDays.Count > 0 && sessionDays[sessionDays.Count - 1] >= d.Date ? 1 : 0);
		}

		private Bar30 closeBlock()
		{
			if (m_block == null || m_block.Empty) { m_block = null; return null; }
			var bar = new Bar30 { h = m_blockH, l = m_blockL, c = m_blockC, prof = m_block, pre = m_blockPre };
			m_bars30.Add(bar); if (m_bars30.Count > 40) m_bars30.RemoveAt(0);
			m_block = null; m_blockPre = false;
			return bar;
		}

		private void on1m(DateTime end, double o, double h, double l, double c, double v)
		{
			if (!IsRthTime(end.TimeOfDay)) return;
			if (m_cur != null)
			{
				var s = m_cur; s.closes1m.Add(c); s.bars1m++;
				if (StudyMode && Fam(EGate0Family.HvnLvn)) { if (s.rth1m == null) s.rth1m = new List<RingBar>(); s.rth1m.Add(new RingBar { time = end, tradingDay = s.day, o = o, h = h, l = l, c = c, v = v, rth = true }); }
				int period = (int)Math.Ceiling((end.TimeOfDay - new TimeSpan(9, 30, 0)).TotalMinutes / 30.0);
				long lo = (long)Math.Round(l / tick), hi = (long)Math.Round(h / tick);
				for (long r = lo; r <= hi; r++)
				{
					int last; if (s.tpoLast.TryGetValue(r, out last) && last == period) continue;
					s.tpoLast[r] = period; int n; s.tpo.TryGetValue(r, out n); s.tpo[r] = n + 1;
				}
			}
			if (mode == EGate0Mode.Canary) canary1m(end, o, h, l, c);
		}
		private void on5m(DateTime end, double o, double h, double l, double c, double v)
		{
			m_atr5.Add(h, l, c);
			if (!IsRthTime(end.TimeOfDay)) return;
			if (m_cur != null && l > 0 && h >= l) { double x = Math.Log(h / l); m_cur.pkSum += x * x; m_cur.pkN++; }
			if (StudyMode && m_studyOn) { study.Bar(o, h, l, c, v); if (baStudy != null) baStudy.Bar(o, h, l, c, v); if (fibAux != null) fibAux.Bar(o, h, l, c, v); }
		}
		private void on15m(DateTime end, double o, double h, double l, double c, double v)
		{
			if (m_fib != null) fibFeed(FibSlot15, end, end.Date, o, h, l, c, v);
			if (mode == EGate0Mode.Canary && a253Minutes == 15) canaryGapBar(end);
		}
		private void on30m(DateTime end, double o, double h, double l, double c, double v)
		{
			if (m_fib != null) fibFeed(FibSlot30, end, end.Date, o, h, l, c, v);
			double atrPrev = m_atr30.Value;
			m_atr30.Add(h, l, c);
			var bar = closeBlock();
			if (bar != null) dvBar(bar, atrPrev);
			if (mode == EGate0Mode.Canary) canary30m(end, o, h, l, c);
		}

		// ================================ DV level sources =================================
		/// <summary>One closed RTH 30m bar: DV_ROT_POC (DV-03/PS-13 rotation -> breakout -> follow-through) and DV_TREND_HVN (PS-12 trend
		/// leg HVN, armed after 2 closed 30m bars fully beyond it). Levels become valid for the NEXT session's registration.</summary>
		private void dvBar(Bar30 bar, double a)
		{
			int n = m_bars30.Count;
			// pending follow-through / arming
			for (int i = m_dvPending.Count - 1; i >= 0; i--)
			{
				var p = m_dvPending[i]; p.bars++;
				bool done = false, drop = p.bars > DvPendingBars;
				if (p.rot)
				{
					double w = p.boxH - p.boxL;
					if (p.bars > 1 && (p.dir > 0 ? bar.l <= p.level : bar.h >= p.level)) drop = true;   // retest before follow-through
					else if (p.dir > 0 ? bar.h >= p.boxH + w : bar.l <= p.boxL - w) done = true;
				}
				else
				{
					if (p.dir > 0 ? bar.l <= p.level : bar.h >= p.level) drop = true;                   // tested before armed
					else if (++p.armCount >= DvTrendArmBars) done = true;
				}
				if (done)
				{
					m_dv.Add(new Gate0DvLevel { type = p.type, price = p.level, dir = p.dir, validFrom = m_day.AddDays(1), expirySessions = p.rot ? DvRotExpirySessions : DvTrendExpirySessions, baPre = p.pre || bar.pre });
					m_dvPending.RemoveAt(i);
				}
				else if (drop) m_dvPending.RemoveAt(i);
			}
			if (!(a > 0)) return;
			// rotation boxes
			foreach (int R in DvRotBars)
			{
				int cool; m_rotCool.TryGetValue(R, out cool); if (cool > 0) { m_rotCool[R] = cool - 1; continue; }
				if (n < R + 1) continue;
				double bh = double.MinValue, bl = double.MaxValue; var prof = new Gate0Profile(tick); bool pre = bar.pre;
				for (int k = n - 1 - R; k < n - 1; k++) { var x = m_bars30[k]; if (x.h > bh) bh = x.h; if (x.l < bl) bl = x.l; prof.Merge(x.prof); pre |= x.pre; }
				if (bh - bl > DvRotW * a || bar.h - bar.l < DvBreakAtr * a) continue;
				int dir = bar.c > bh ? 1 : bar.c < bl ? -1 : 0; if (dir == 0) continue;
				double poc, vh, vl; if (!prof.ValueArea(vaPct, out poc, out vh, out vl)) continue;
				var pend = new DvPending { type = "DV_ROT_POC_R" + R, dir = dir, boxH = bh, boxL = bl, level = poc, rot = true, bars = 1, pre = pre };
				double w = bh - bl;
				if (dir > 0 ? bar.h >= bh + w : bar.l <= bl - w)
					m_dv.Add(new Gate0DvLevel { type = pend.type, price = poc, dir = dir, validFrom = m_day.AddDays(1), expirySessions = DvRotExpirySessions, baPre = pre });
				else m_dvPending.Add(pend);
				m_rotCool[R] = R;
			}
			// trend-leg HVN
			if (m_trendCool > 0) { m_trendCool--; return; }
			if (n < DvTrendLookback + 1) return;
			double prevHi = double.MinValue, prevLo = double.MaxValue;
			for (int k = n - 1 - DvTrendLookback; k < n - 1; k++) { if (m_bars30[k].h > prevHi) prevHi = m_bars30[k].h; if (m_bars30[k].l < prevLo) prevLo = m_bars30[k].l; }
			int td = bar.c > prevHi ? 1 : bar.c < prevLo ? -1 : 0; if (td == 0) return;
			int s0 = n - 1 - DvTrendLookback; double ext = td > 0 ? double.MaxValue : double.MinValue;
			for (int k = n - 1 - DvTrendLookback; k < n; k++) { double x = td > 0 ? m_bars30[k].l : m_bars30[k].h; if (td > 0 ? x < ext : x > ext) { ext = x; s0 = k; } }
			double legHi = double.MinValue, legLo = double.MaxValue; var leg = new Gate0Profile(tick); bool legPre = false;
			for (int k = n - 1 - DvTrendLookback; k < n; k++) legPre |= m_bars30[k].pre;
			for (int k = s0; k < n; k++) { var x = m_bars30[k]; if (x.h > legHi) legHi = x.h; if (x.l < legLo) legLo = x.l; leg.Merge(x.prof); }
			if (legHi - legLo < DvTrendLegAtr * a) return;
			m_trendCool = DvTrendLookback / 2;
			var vols = new List<double>(leg.rows.Values); vols.Sort(); double med = vols[vols.Count / 2];
			List<double[]> hv, lv; leg.Nodes(KdeBandwidthTicks, KdeProminence, out hv, out lv);
			foreach (var node in hv)
			{
				double pr = Math.Round(node[0] / tick) * tick, rv; leg.rows.TryGetValue((long)Math.Round(pr / tick), out rv);
				if (rv < DvHvnMedianX * med) continue;
				if (td > 0 ? bar.l <= pr : bar.h >= pr) continue;   // the breakout bar itself is not beyond the level
				m_dvPending.Add(new DvPending { type = "DV_TREND_HVN", dir = td, level = pr, rot = false, bars = 0, pre = legPre });
			}
		}

		// ================================ levels =================================
		/// <summary>Raw (type, {price, age, quality}) candidates of the enabled families for the session that opens now.</summary>
		public List<KeyValuePair<string, double[]>> Candidates() { return candidates(null, Fam, true); }

		/// <summary>Candidates; when pre != null it receives, per candidate, whether its source holds back-adjusted pre-splice bars (G0-c shadow).
		/// fam = the family predicate (registration path: Fam; G0-F witness path: WitnessFamily). withFib adds the family 14/15 blocks
		/// (registration path only; gated by Variant 14/15 and m_fib, never by fam, so Variant 0 keeps families 1..13).</summary>
		private List<KeyValuePair<string, double[]>> candidates(List<bool> pre, Func<EGate0Family, bool> fam, bool withFib)
		{
			var r = new List<KeyValuePair<string, double[]>>();
			bool cpre = false;   // G0-c: source flag of the candidates added next
			Action<string, double, int, double> addQ = (ty, px, age, q) => { if (px > 0 && !double.IsNaN(px) && px < 1e12 && age >= 1 && age <= MaxAge) { r.Add(new KeyValuePair<string, double[]>(ty, new[] { px, age, q })); if (pre != null) pre.Add(cpre); } };
			Action<string, double, int> add = (ty, px, age) => addQ(ty, px, age, double.NaN);
			int n = m_hist.Count;
			Gate0Session p1 = n > 0 ? m_hist[n - 1] : null;
			if (fam(EGate0Family.PriorProfile))
				for (int a = 1; a <= Math.Min(PriorProfileMaxAge, n); a++) { var s = m_hist[n - a]; cpre = s.baPre; add("POC", s.poc, a); add("VAH", s.vah, a); add("VAL", s.val, a); }
			if (fam(EGate0Family.NakedPoc))
				for (int a = 2; a <= Math.Min(NakedPocMaxAge, n); a++) { var s = m_hist[n - a]; cpre = s.baPre; if (s.pocNaked) add("NPOC", s.poc, a); }
			cpre = p1 != null && p1.baPre;
			if (p1 != null && fam(EGate0Family.IbEdge)) { add("IBH", p1.ibH, 1); add("IBL", p1.ibL, 1); }
			if (m_cur != null && fam(EGate0Family.Overnight) && m_cur.onH > double.MinValue) { cpre = m_cur.baPre; add("ONH", m_cur.onH, 1); add("ONL", m_cur.onL, 1); }
			if (p1 != null && fam(EGate0Family.Avwap))
			{
				cpre = p1.baPre; add("AV_PH", p1.avHi.Value, 1); add("AV_PL", p1.avLo.Value, 1);
				cpre = m_avWeek.pre; if (m_avWeek.Ready) add("AV_WK", m_avWeek.Value, 1);
				cpre = m_avMonth.pre; if (m_avMonth.Ready) add("AV_MO", m_avMonth.Value, 1);
				cpre = m_avPc.pre; if (m_avPc.Ready) add("AV_PC", m_avPc.Value, 1);
			}
			cpre = p1 != null && p1.baPre;
			if (p1 != null && fam(EGate0Family.Vwap) && p1.vwap.Ready)
			{ double vw = p1.vwap.Value, sd = p1.vwap.Sigma; add("VWAP", vw, 1); if (sd > 0) { add("VWAP+1", vw + sd, 1); add("VWAP-1", vw - sd, 1); } }
			if (fam(EGate0Family.Weekly) && m_lastWeek != null && m_lastWeekAge >= 1 && m_lastWeekAge <= 5)
			{
				double pc, ph, pl; var w = new Gate0Profile(tick); cpre = false; foreach (var p in m_lastWeek) { w.Merge(p); cpre |= m_baPreProfiles.Contains(p); }
				if (w.ValueArea(vaPct, out pc, out ph, out pl)) { add("WPOC", pc, m_lastWeekAge); add("WVAH", ph, m_lastWeekAge); add("WVAL", pl, m_lastWeekAge); }
			}
			if (fam(EGate0Family.CompositeVa) && n >= CompositeSessions)
			{
				var cp = new Gate0Profile(tick); cpre = false; for (int i = n - CompositeSessions; i < n; i++) { cp.Merge(m_hist[i].profile); cpre |= m_hist[i].baPre; }
				double pc, ph, pl; if (cp.ValueArea(vaPct, out pc, out ph, out pl)) { add("CVAH", ph, 1); add("CVAL", pl, 1); }
			}
			cpre = p1 != null && p1.baPre;
			if (p1 != null && fam(EGate0Family.SinglePrint))
			{
				foreach (var run in Gate0Profile.TpoSinglePrints(p1.tpo, SinglePrintMinRows, tick)) { add("SP_HI", run[0], 1); add("SP_LO", run[1], 1); }
				foreach (var run in p1.profile.SinglePrintRuns(SinglePrintVolFrac, SinglePrintMinRows)) { add("SPV_HI", run[0], 1); add("SPV_LO", run[1], 1); }   // sensitivity arm
			}
			if (fam(EGate0Family.DvSource) && m_cur != null)
				foreach (var dv in m_dv) if (!dv.touched && dv.validFrom <= m_cur.day) { cpre = dv.baPre; add(dv.type, dv.price, Math.Max(1, SessionsSince(dv.validFrom) - 1 + 1)); }
			cpre = p1 != null && p1.baPre;
			if (p1 != null && fam(EGate0Family.HvnLvn))
			{
				List<double[]> hv, lv; p1.profile.Nodes(KdeBandwidthTicks, KdeProminence, out hv, out lv);
				foreach (var x in hv) addQ("HVN", Math.Round(x[0] / tick) * tick, 1, x[1]);
				foreach (var x in lv) addQ("LVN", Math.Round(x[0] / tick) * tick, 1, x[1]);
				if (p1.hCv > 0)
				{
					p1.profile.Nodes(p1.hCv / tick, KdeProminence, out hv, out lv);   // sensitivity arm: h = prior session h_cv
					foreach (var x in hv) addQ("HVN_HCV", Math.Round(x[0] / tick) * tick, 1, x[1]);
					foreach (var x in lv) addQ("LVN_HCV", Math.Round(x[0] / tick) * tick, 1, x[1]);
				}
			}
			if (p1 != null && fam(EGate0Family.Mixture) && p1.bars1m > 1)
			{
				var xs = new List<double>(); var ws = new List<double>(); foreach (var kv in p1.profile.rows) { xs.Add(kv.Key * tick); ws.Add(kv.Value); }
				// shared _Gmm core (Phase 3 §3.1): 10 restarts, k-means++ init, step K up only when BIC improves by > 10, seed _Rng.Seed(27, day)
				var g = _ProfileStats.ProfileMixture(xs.ToArray(), ws.ToArray(), GmmMaxK, _ProfileStats.MixtureSeed(p1.day), EGmmNeff.Bars, p1.bars1m, tick);
				if (g.model != null) for (int k = 0; k < g.K; k++) { addQ("GMM_MU", g.mu[k], 1, g.pi[k]); addQ("GMM_EDGE", g.mu[k] - g.sd[k], 1, g.pi[k]); addQ("GMM_EDGE", g.mu[k] + g.sd[k], 1, g.pi[k]); }
			}
			if (p1 != null && fam(EGate0Family.SigmaMixture))
			{
				// G0-c: pre-splice when any of the newest SigmaCompositeSessions sessions with a finite sigma (the pool) is pre-splice
				cpre = false; int got = 0;
				for (int i = n - 1; i >= 0 && got < SigmaCompositeSessions; i--) { var s = m_hist[i]; if (double.IsNaN(s.SigmaPrice)) continue; got++; cpre |= s.baPre; }
				sigmaComposite(addQ);
			}
			if (withFib && m_fib != null && FibVariant) fibCandidates(addQ);   // G0-F §4.1 / §4.2 / §5.5
			return r;
		}

		/// <summary>A2-32 input row set of one Gate-0 session for the shared _ProfileStats.SigmaMixture path: rows = the RTH profile
		/// (raw volume), sVWAP = the session VWAP, sigma = SigmaPrice, N = RTH 1m bars. m_hist restarts at a roll, so one contract.</summary>
		public static GmmSession ToGmmSession(Gate0Session s, double tick)
		{
			var g = new GmmSession { day = s.day, contract = "gate0", roll = false, bars = s.bars1m, sVwap = s.vwap.Ready ? s.vwap.Value : double.NaN, sigma = s.SigmaPrice };
			var p = new List<double>(); var v = new List<double>();
			foreach (var kv in s.profile.rows) if (kv.Value > 0) { p.Add(kv.Key * tick); v.Add(kv.Value); }
			g.prices = p.ToArray(); g.vols = v.ToArray(); g.totalVol = s.profile.total;
			return g;
		}

		/// <summary>A2-32 on the SAME helper path as G-P (_ProfileStats.SigmaMixture: raw pooled volume, z rounded AwayFromZero,
		/// sigma-hat = EwmaForecast(span 10), K &lt;= 4, seed = MixtureSeed(newest day)). hist = completed sessions since the roll, oldest first.</summary>
		public static SigmaMixtureResult SigmaCompositeFit(IList<Gate0Session> hist, double tick)
		{
			var ses = new List<GmmSession>(hist.Count);
			foreach (var s in hist) ses.Add(ToGmmSession(s, tick));
			if (ses.Count == 0) return new SigmaMixtureResult { reason = "no sessions" };
			return _ProfileStats.SigmaMixture(ses, _ProfileStats.MixtureSeed(ses[ses.Count - 1].day), SigmaCompositeSessions, SigmaEwmaSpan, _ProfileStats.A232_BIN, GmmMaxK);
		}

		/// <summary>A2-32: pool the last 20 valid sessions (current contract) in z = (p - sVWAP)/sigma_session, fit the GMM (K <= 4, BIC),
		/// translate to price with the prior VWAP and sigma-hat = EWMA(10) of the session sigmas (shared helper, see SigmaCompositeFit).</summary>
		private void sigmaComposite(Action<string, double, int, double> addQ)
		{
			var r = SigmaCompositeFit(m_hist, tick);
			if (!r.ok) return;
			double vp = r.priorVwap, sh = r.sigmaHat; var g = r.mix;
			for (int k = 0; k < g.K; k++)
			{
				addQ("SIG_MU", r.levels[k], 1, g.pi[k]);
				addQ("SIG_EDGE", vp + (g.mu[k] - g.sd[k]) * sh, 1, g.pi[k]); addQ("SIG_EDGE", vp + (g.mu[k] + g.sd[k]) * sh, 1, g.pi[k]);
			}
		}

		private void registerLevels(Gate0Bar b)
		{
			double refPx = b.o, sigma = m_atr5.Value;   // A2-33: distance from the price AT REGISTRATION (RTH open); sigma frozen = ATR14(5m)
			if (!(sigma > 0) || !(refPx > 0)) return;
			study.SetSessionReference(refPx, sigma);
			Gate0Session p1 = m_hist.Count > 0 ? m_hist[m_hist.Count - 1] : null;
			int no = 0;
			foreach (var kv in Candidates())
			{
				no++;
				string type = kv.Key; double px = kv.Value[0]; int age = (int)kv.Value[1]; double q = kv.Value[2];
				var rng = new _Rng(_Rng.Seed(seed, _Rng.Hash(type), b.day.Ticks, no));
				if (mode == EGate0Mode.ControlFL)
				{
					double[] k = { 0.5, 1, 2 }; px += (rng.NextInt(2) == 0 ? -1 : 1) * k[rng.NextInt(3)] * sigma; type = "FL:" + type;
				}
				else if (mode == EGate0Mode.ControlRT)
				{
					if (p1 == null || p1.closes1m.Count == 0) continue;
					px = p1.closes1m[rng.NextInt(p1.closes1m.Count)]; type = "RT:" + type;
				}
				px = Math.Round(px / tick) * tick;
				string key = type + "@" + px.ToString("R", CultureInfo.InvariantCulture) + "#" + no;
				study.AddLevel(type, px, age, q, key);
			}
			// G0-c: the shadow's pre-splice candidates go to baStudy (the Reset study is untouched)
			if (baStudy != null && m_ba.m_baCandDay == b.day)
			{
				baStudy.SetSessionReference(refPx, sigma);
				foreach (var kv in m_ba.m_baCands)
				{
					no++;
					string type = kv.Key; double px = Math.Round(kv.Value[0] / tick) * tick; int age = (int)kv.Value[1]; double q = kv.Value[2];
					string key = type + "@" + px.ToString("R", CultureInfo.InvariantCulture) + "#" + no;
					if (baStudy.AddLevel(type, px, age, q, key)) BaLevels++;
				}
			}
			// G0-F §5.6: report-only splits / CONF_NOFIB go to fibAux only, numbered after the main candidates
			if (fibAux != null && m_fibAuxCands.Count > 0)
			{
				fibAux.SetSessionReference(refPx, sigma);
				foreach (var kv in m_fibAuxCands)
				{
					no++;
					string type = kv.Key; double px = Math.Round(kv.Value[0] / tick) * tick; int age = (int)kv.Value[1]; double q = kv.Value[2];
					string key = type + "@" + px.ToString("R", CultureInfo.InvariantCulture) + "#" + no;
					fibAux.AddLevel(type, px, age, q, key);
				}
			}
		}

		/// <summary>G0-c shadow: keep this session's candidates whose source holds pre-splice bars, typed "&lt;T&gt;~BA".</summary>
		private void baCapture(Gate0Bar b)
		{
			m_baCands.Clear(); m_baCandDay = b.day;
			var pre = new List<bool>(); var c = candidates(pre, Fam, true);
			for (int i = 0; i < c.Count; i++) if (pre[i]) m_baCands.Add(new KeyValuePair<string, double[]>(c[i].Key + BaSuffix, c[i].Value));
		}

		/// <summary>True when day is a roll session or the session before / after one (review M2).</summary>
		public bool InRollWindow(DateTime day)
		{
			int i = sessionDays.BinarySearch(day.Date); if (i < 0) return false;
			for (int k = Math.Max(0, i - 1); k <= Math.Min(sessionDays.Count - 1, i + 1); k++) if (rollDays.Contains(sessionDays[k])) return true;
			return false;
		}

		/// <summary>Holm step-down with a fixed family size m (>= the number of p-values present): conservative when some members
		/// of the family were tested in another run.</summary>
		public static void HolmFixed(List<LevelTypeResult> r, int m)
		{
			var v = r.Where(x => !double.IsNaN(x.p)).OrderBy(x => x.p).ToList(); m = Math.Max(m, v.Count); double run = 0;
			for (int i = 0; i < v.Count; i++) { run = Math.Max(run, Math.Min(1, (m - i) * v[i].p)); v[i].pHolm = run; }
		}

		/// <summary>Finish the study and score every level type with A2-33's reaction edge vs its 20 matched controls (t per type and
		/// per age, Holm across ALL Gate-0 types, quality terciles, half-life from _LevelStudy.Analyse) plus a session block-bootstrap CI.</summary>
		public List<Gate0Result> Finish()
		{
			FinishCanary();
			var res = new List<Gate0Result>();
			if (!StudyMode) return res;
			study.Finish();
			var kept = new List<LevelEvent>();
			foreach (var e in study.Events) if (e.day < DevEnd && !InRollWindow(e.day)) kept.Add(e);
			var a2l = _LevelStudy.Analyse(kept, study.config);
			HolmFixed(a2l, FibVariant ? G0fTypes.Length : AllTypes.Length);   // G0-F §5.6: m = 10 on Variants 14/15
			var a2 = new Dictionary<string, LevelTypeResult>(StringComparer.Ordinal);
			foreach (var r in a2l) { r.verdict = _LevelStudy.Verdict(r); a2[r.type] = r; if (journal != null) journal(_LevelStudy.Summary(r)); }
			var diffs = pairDiffs(kept);
			foreach (var kv in diffs)
			{
				var r = new Gate0Result { type = kv.Key, verdictRun = VerdictRun };
				LevelTypeResult lr; a2.TryGetValue(kv.Key, out lr);
				ScoreEdge(r, kv.Value, lr, seed);
				if (!VerdictRun) r.verdict = "NOT A VERDICT RUN (Variant 0: all families, 5 controls) - " + r.verdict;
				res.Add(r);
				if (journal != null) journal(r.Line());
			}
			if (journal != null && !VerdictRun) journal("G0 Variant 0 is an overview only: not a verdict run. Re-run each family (Variant 1..13) with 20 controls for G0-d.");
			if (baStudy != null)
			{
				baStudy.Finish();
				var baKept = new List<LevelEvent>();
				foreach (var e in baStudy.Events) if (e.day < DevEnd && !InRollWindow(e.day)) baKept.Add(e);   // G0-c: outside the Reset rows and Holm
				BaResults = G0cScore(kept, baKept, VerdictRun); if (journal != null) { foreach (var g in BaResults) journal(g.Line()); journal(G0cDoneLine()); } }
			if (fibAux != null) fibReport();   // G0-F §5.6: report-only, after every main row
			return res;
		}

		/// <summary>G0-c results of the last Finish (BackAdjusted arm only; empty otherwise).</summary>
		public List<G0cResult> BaResults { get; private set; } = new List<G0cResult>();

		/// <summary>Paired A2-33 reaction differences (level R minus the mean R of its touched controls) per type, NaN pairs dropped.</summary>
		public static Dictionary<string, List<double>> PairDiffsByType(IEnumerable<LevelEvent> ev)
		{
			var ctlBy = new Dictionary<string, List<LevelEvent>>(StringComparer.Ordinal); var lv = new List<LevelEvent>();
			foreach (var e in ev)
			{
				if (!e.control) { lv.Add(e); continue; }
				string k = e.type + "|" + e.day.Ticks + "|" + e.levelNo; List<LevelEvent> c;
				if (!ctlBy.TryGetValue(k, out c)) ctlBy[k] = c = new List<LevelEvent>(); c.Add(e);
			}
			var res = new Dictionary<string, List<double>>(StringComparer.Ordinal);
			foreach (var e in lv)
			{
				List<double> dl; if (!res.TryGetValue(e.type, out dl)) res[e.type] = dl = new List<double>();
				List<LevelEvent> ctl; ctlBy.TryGetValue(e.type + "|" + e.day.Ticks + "|" + e.levelNo, out ctl);
				double d = PairedReaction(e, ctl); if (!double.IsNaN(d)) dl.Add(d);
			}
			return res;
		}

		/// <summary>G0-c scoring (Ettienne 2026-11-23 16:36 CT): per ~BA type and window (dev = before 2023-01-01, val = 2023-2024; roll
		/// session +-1 already dropped), the cohort's paired edge and t vs the SAME window's Reset type ("base"). Decision on dev:
		/// PASS = t &gt; 2 AND edge &gt;= base edge; n &lt; 30 pairs = INCONCLUSIVE. Validation confirms (same rule). Report only.</summary>
		public static List<G0cResult> G0cScore(IList<LevelEvent> reset, IList<LevelEvent> ba, bool verdictRun)
		{
			var res = new List<G0cResult>();
			string[] wn = { "dev", "val" }; DateTime[] lo = { DateTime.MinValue, G0cValFrom }, hi = { G0cValFrom, DevEnd };
			for (int w = 0; w < 2; w++)
			{
				var bd = PairDiffsByType(ba.Where(e => e.day >= lo[w] && e.day < hi[w]));
				var rd = PairDiffsByType(reset.Where(e => e.day >= lo[w] && e.day < hi[w]));
				var baLevels = ba.Where(e => !e.control && e.day >= lo[w] && e.day < hi[w]).GroupBy(e => e.type).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
				foreach (var kv in baLevels.OrderBy(x => x.Key, StringComparer.Ordinal))
				{
					var g = new G0cResult { type = kv.Key, baseType = kv.Key.Substring(0, kv.Key.Length - BaSuffix.Length), window = wn[w], levels = kv.Value, verdictRun = verdictRun };
					List<double> d; if (bd.TryGetValue(kv.Key, out d)) { g.pairs = d.Count; _LevelStudy.meanT(d, out g.edge, out g.t); g.sd = Sd(d); }
					List<double> b; if (rd.TryGetValue(g.baseType, out b)) { g.basePairs = b.Count; _LevelStudy.meanT(b, out g.baseEdge, out g.baseT); g.baseSd = Sd(b); }
					g.Decide(); res.Add(g);
				}
			}
			return res;
		}
		private static double Sd(IList<double> x) { int n = x.Count; if (n < 2) return double.NaN; double m = x.Average(); return Math.Sqrt(x.Sum(v => (v - m) * (v - m)) / (n - 1)); }

		private string G0cDoneLine()
		{
			int devPass = BaResults.Count(r => r.window == "dev" && r.verdict.StartsWith("PASS")), dev = BaResults.Count(r => r.window == "dev");
			int valPass = BaResults.Count(r => r.window == "val" && r.verdict.StartsWith("PASS")), val = BaResults.Count(r => r.window == "val");
			return string.Format(CultureInfo.InvariantCulture, "G0C done arm(BackAdjusted) family({0}) splices({1}) baLevels({2}) devPass({3}/{4}) valPass({5}/{6}) holm(excluded) policy(Reset unchanged){7}",
				(EGate0Family)variant, BaSplices, BaLevels, devPass, dev, valPass, val, VerdictRun ? "" : " NOT A VERDICT RUN (Variant 0)");
		}

		/// <summary>A2-33 paired difference: level reaction R minus the mean R of its touched matched controls (NaN if either is missing).</summary>
		public static double PairedReaction(LevelEvent lv, IList<LevelEvent> ctl)
		{
			if (lv == null || !lv.touched || double.IsNaN(lv.reaction) || ctl == null) return double.NaN;
			double s = 0; int n = 0;
			foreach (var c in ctl) if (c.touched && !double.IsNaN(c.reaction)) { s += c.reaction; n++; }
			return n == 0 ? double.NaN : lv.reaction - s / n;
		}

		/// <summary>G0-d decision: the A2-33 reaction edge (paired vs matched controls) with a 95% percentile CI from a moving block
		/// bootstrap over sessions (500 draws, blocks of 5 consecutive sessions, _Rng seeded), then the verdict.</summary>
		public static void ScoreEdge(Gate0Result r, IList<KeyValuePair<DateTime, double>> diffs, LevelTypeResult a2, long seed)
		{
			r.pairs = diffs.Count;
			var days = new SortedDictionary<DateTime, double[]>();   // per session {sum d, n}
			foreach (var kv in diffs) { double[] a; if (!days.TryGetValue(kv.Key, out a)) days[kv.Key] = a = new double[2]; a[0] += kv.Value; a[1]++; }
			var s = new List<double[]>(days.Values); r.sessions = s.Count;
			double sum = 0; foreach (var kv in diffs) sum += kv.Value;
			r.edge = diffs.Count > 0 ? sum / diffs.Count : double.NaN;
			if (a2 != null)
			{
				r.levels = a2.levels; r.touches = a2.touchedLevels; r.t = a2.t; r.p = a2.p; r.pHolm = a2.pHolm; r.a2Verdict = a2.verdict; r.halfLife = a2.halfLife;
				r.tByAge = a2.tByAge ?? new double[0]; r.nByAge = a2.nByAge ?? new int[0]; r.tByTercile = a2.tByTercile;
			}
			if (s.Count > 0)
			{
				var rng = new _Rng(_Rng.Seed(seed, _Rng.Hash("Gate0"), _Rng.Hash(r.type)));
				var draws = new List<double>(BootstrapDraws);
				int nb = (s.Count + BootstrapBlock - 1) / BootstrapBlock, starts = Math.Max(1, s.Count - BootstrapBlock + 1);
				for (int d = 0; d < BootstrapDraws; d++)
				{
					double t = 0, n = 0;
					for (int k = 0; k < nb; k++)
					{
						int st = rng.NextInt(starts);
						for (int j = st; j < Math.Min(s.Count, st + BootstrapBlock); j++) { t += s[j][0]; n += s[j][1]; }
					}
					if (n > 0) draws.Add(t / n);
				}
				draws.Sort();
				if (draws.Count >= 20) { r.ciLo = draws[(int)Math.Floor(0.025 * (draws.Count - 1))]; r.ciHi = draws[(int)Math.Ceiling(0.975 * (draws.Count - 1))]; }
			}
			r.verdict = Verdict(r.pairs, r.t, r.a2Verdict);
		}

		/// <summary>G0-d verdict. §2.3 sample-size gates on the paired n, then A2-33's decision rule as computed by _LevelStudy.Verdict
		/// (Holm across all Gate-0 types): top-quality-tercile restriction passes even when the pooled |t| &lt; 2; otherwise |t| &lt; 2 ->
		/// not traded; "keep up to age h" = t &gt; 3 with decay (half-life).</summary>
		public static string Verdict(int n, double t, string a2)
		{
			if (n < 30) return "PARK (no evaluation: n<30)";
			if (n < 150) return "PARK (inconclusive: 30<=n<150)";
			if (a2 != null && a2.StartsWith("trade top")) return "PASS (" + a2 + ")";
			if (double.IsNaN(t) || Math.Abs(t) < 2) return "PARK (kill: edge ~ 0, |t| < 2 - level type not traded)";
			if (a2 != null && a2.StartsWith("keep")) return "PASS (" + a2 + ")";
			return "PARK (kill: " + (string.IsNullOrEmpty(a2) ? "A2-33 drop" : a2) + ")";
		}

		// ================================ canaries =================================
		private double m_vwPrev = double.NaN; private bool m_touched1, m_longDone, m_shortDone, m_dayDone, m_rthLive;
		private double m_priorClose = double.NaN, m_gap, m_sessHi, m_sessLo; private bool m_a253Ok, m_reversed; private int m_bar30, m_barG;
		private double m_dvPoc = double.NaN, m_dvSl; private int m_dvState;   // 0 wait move-away, 1 armed, 2 done
		private Gate0Session m_prior; private bool m_psOutside; private int m_psSide;
		private readonly List<double> m_wkUpper = new List<double>(), m_wkLower = new List<double>();
		private int m_prevMp; private bool m_skipDay;

		private Gate0Session PriorSession { get { return m_hist.Count > 0 ? m_hist[m_hist.Count - 1] : null; } }

		private void canaryNewDay()
		{
			m_touched1 = m_longDone = m_shortDone = m_dayDone = m_rthLive = m_reversed = false;
			m_vwPrev = double.NaN; m_bar30 = 0; m_barG = 0; m_dvState = 0; m_psOutside = false; m_psSide = 0;
			if (mode == EGate0Mode.Canary) intent.Clear();
		}

		private void canaryRthOpen(Gate0Bar b)
		{
			if (mode != EGate0Mode.Canary) return;
			m_prior = PriorSession;
			bool rollDay = m_cur.roll, afterRoll = sessionDays.Count >= 2 && rollDays.Contains(sessionDays[sessionDays.Count - 2]);
			m_skipDay = b.day >= DevEnd || rollDay || afterRoll || m_prior == null || !(m_atrD.Value > 0);
			m_rthLive = !m_skipDay;
			if (m_diag != null)
			{
				// one reason per RTH open, in this precedence (diagnostics only; the skip itself is unchanged)
				m_diag.rthDays++;
				if (b.day >= DevEnd) m_diag.skipDevEnd++;
				else if (rollDay || afterRoll) m_diag.skipRoll++;
				else if (m_prior == null) m_diag.skipNoPrior++;
				else if (!(m_atrD.Value > 0)) m_diag.skipNoAtr++;
				else m_diag.liveDays++;
			}
			if (rollDay || afterRoll) { RollSkips++; if (journal != null) journal(string.Format(CultureInfo.InvariantCulture, "G0-b roll-skip {0:yyyy-MM-dd} total({1})", b.day, RollSkips)); }
			m_sessHi = b.h; m_sessLo = b.l;
			m_priorClose = m_prior != null ? m_prior.rthC : double.NaN;
			m_gap = m_prior != null ? (b.o - m_priorClose) / m_priorClose : 0;
			if (m_prior != null && Cv == EGate0Canary.A2_53)
			{
				m_a253Ok = Math.Abs(m_gap) >= a253Gap && (!a253Filter || VolFilter());
			}
			if (m_prior != null) { m_dvPoc = m_prior.poc; m_dvSl = dv01F * m_atrD.Value; m_psOutside = b.o > m_prior.vah || b.o < m_prior.val; m_psSide = b.o > m_prior.vah ? -1 : 1; }
		}


		/// <summary>A2-53 inside day, INCLUSIVE: H &lt;= H[-1] and L &gt;= L[-1].</summary>
		public static bool InsideDay(double h, double l, double h1, double l1) { return h <= h1 && l >= l1; }
		private bool VolFilter()
		{
			bool inside = m_hist.Count >= 2 && InsideDay(m_prior.rthH, m_prior.rthL, m_hist[m_hist.Count - 2].rthH, m_hist[m_hist.Count - 2].rthL);
			return inside || Hv(6) < Hv(100);
		}

		/// <summary>Sample stdev of the last n RTH close-to-close log returns (the return across a roll splice is skipped); NaN when short.</summary>
		public double Hv(int n)
		{
			int c = m_dailyRets.Count; if (c < n || n < 2) return double.NaN;
			double m = 0; var r = new double[n];
			for (int i = 0; i < n; i++) { r[i] = m_dailyRets[c - n + i]; m += r[i]; }
			m /= n; double ss = 0; foreach (var x in r) ss += (x - m) * (x - m);
			return Math.Sqrt(ss / (n - 1));
		}

		private void enter(int side, EGate0Entry kind, double px, double stop, double target, string tag)
		{
			if (m_diag != null) m_diag.signals++;
			intent.side = side; intent.entry = kind; intent.entryPrice = px; intent.stop = stop; intent.target = target; intent.tag = tag; intent.flatten = false;
		}

		/// <summary>Raw bar step: position bookkeeping and the 15:55 flat.</summary>
		private void canaryBar(Gate0Bar b, bool rth)
		{
			if (m_mp != 0 && m_prevMp == 0) { Trades++; intent.entry = EGate0Entry.None; if (journal != null) journal(string.Format(CultureInfo.InvariantCulture, "G0-b {0} fill side({1}) {2:yyyy-MM-dd HH:mm}", Cv, m_mp, b.et)); }
			if (m_mp != 0 && m_prevMp != 0 && m_mp != m_prevMp) { Trades++; onReversed(); }
			if (m_mp == 0 && m_prevMp != 0) { intent.stop = intent.target = intent.reverseStop = double.NaN; if (Cv != EGate0Canary.VW08) intent.side = 0; }
			m_prevMp = m_mp;
			if (rth) { if (b.h > m_sessHi) m_sessHi = b.h; if (b.l < m_sessLo) m_sessLo = b.l; }
			TimeSpan t = b.et.TimeOfDay;
			if (t >= new TimeSpan(15, 55, 0) || !rth)
			{
				m_rthLive = false;
				if (m_mp != 0 || intent.entry != EGate0Entry.None) { intent.Clear(); intent.flatten = m_mp != 0; }
				else intent.flatten = false;
			}
		}

		private void onReversed()
		{
			if (Cv == EGate0Canary.A2_53)
			{
				m_reversed = true; intent.reverseStop = double.NaN;
				intent.stop = m_mp > 0 ? m_sessLo - tick : m_sessHi + tick;
			}
		}

		private void canary1m(DateTime end, double o, double h, double l, double c)
		{
			var cv = Cv;
			double vw = m_cur.vwap.Value, sd = m_cur.vwap.Sigma, vwBefore = m_vwPrev;
			m_vwPrev = vw;
			if (!m_rthLive || end.TimeOfDay >= new TimeSpan(15, 55, 0)) return;
			switch (cv)
			{
				case EGate0Canary.VW08:
					if (c > vw) enter(1, EGate0Entry.Market, double.NaN, double.NaN, double.NaN, "VW08L");
					else if (c < vw) enter(-1, EGate0Entry.Market, double.NaN, double.NaN, double.NaN, "VW08S");
					break;
				// A2-24 (catalogue VW-08 entry, verbatim): (i) fade the first sVWAP touch 1R/1R - R = ATR14 on 5m is Coder-defined (spec silent);
				// (ii) fade a 2-sigma band close, target = sVWAP FROZEN AT ENTRY (intent.target is set once in enter() and never moved);
				// stop = mirror distance (Coder-defined); (iii) 2xATR-from-VWAP fade, ATR = ATR14 on 5m, stop mirror distance (Coder-defined).
				case EGate0Canary.A2_24_i:
					if (m_touched1 || double.IsNaN(vwBefore) || end.TimeOfDay < new TimeSpan(9, 35, 0)) break;
					if (l <= vwBefore && vwBefore <= h)
					{
						m_touched1 = true; double R = m_atr5.Value; if (!(R > 0) || m_mp != 0) break;
						int side = o >= vwBefore ? 1 : -1;   // approached from above -> VWAP as support -> long
						enter(side, EGate0Entry.Market, double.NaN, c - side * R, c + side * R, "A224i");
					}
					break;
				case EGate0Canary.A2_24_ii:
					if (m_mp != 0 || !(sd > 0)) break;
					if (c > vw + 2 * sd && !m_shortDone) { m_shortDone = true; enter(-1, EGate0Entry.Market, double.NaN, c + (c - vw), vw, "A224ii"); }
					else if (c < vw - 2 * sd && !m_longDone) { m_longDone = true; enter(1, EGate0Entry.Market, double.NaN, c - (vw - c), vw, "A224ii"); }
					break;
				case EGate0Canary.A2_24_iii:
					{
						double a = m_atr5.Value; if (m_mp != 0 || !(a > 0)) break;
						if (c - vw >= 2 * a && !m_shortDone) { m_shortDone = true; enter(-1, EGate0Entry.Market, double.NaN, c + (c - vw), vw, "A224iii"); }
						else if (vw - c >= 2 * a && !m_longDone) { m_longDone = true; enter(1, EGate0Entry.Market, double.NaN, c - (vw - c), vw, "A224iii"); }
					}
					break;
				case EGate0Canary.DV01:
					if (double.IsNaN(m_dvPoc) || m_dvState == 2) break;
					if (m_dvState == 0)
					{
						bool touch = l <= m_dvPoc && m_dvPoc <= h;
						double away = Math.Max(Math.Abs(h - m_dvPoc), Math.Abs(l - m_dvPoc)), need = dv01K * m_atr5.Value;
						if (touch && !(Math.Abs(o - m_dvPoc) >= need)) { m_dvState = 2; break; }   // first touch came before the move-away
						if (need > 0 && (Math.Abs(c - m_dvPoc) >= need || away >= need) && !touch)
						{
							m_dvState = 1; int side = c > m_dvPoc ? 1 : -1;
							enter(side, EGate0Entry.Limit, m_dvPoc, m_dvPoc - side * m_dvSl, m_dvPoc + side * m_dvSl, "DV01");
						}
					}
					else if (m_dvState == 1 && l <= m_dvPoc && m_dvPoc <= h)
					{
						m_dvState = 2; if (m_mp == 0) intent.entry = EGate0Entry.None;   // first touch only: unfilled -> cancel
					}
					break;
			}
		}

		/// <summary>A2-53 entry check on the close of the j-th RTH bar of the swept size (30m or 15m).</summary>
		private void canaryGapBar(DateTime end)
		{
			if (Cv != EGate0Canary.A2_53 || !IsRthTime(end.TimeOfDay)) return;
			m_barG++;
			if (!m_rthLive || end.TimeOfDay >= new TimeSpan(15, 55, 0)) return;
			if (m_barG != a253Bar || !m_a253Ok || m_mp != 0) return;
			if (m_gap > 0 && m_sessLo > m_priorClose) { enter(-1, EGate0Entry.Market, double.NaN, double.NaN, double.NaN, "A253S"); intent.reverseStop = m_sessHi + tick; }
			else if (m_gap < 0 && m_sessHi < m_priorClose) { enter(1, EGate0Entry.Market, double.NaN, double.NaN, double.NaN, "A253L"); intent.reverseStop = m_sessLo - tick; }
		}

		private void canary30m(DateTime end, double o, double h, double l, double c)
		{
			if (a253Minutes == 30) canaryGapBar(end);
			var cv = Cv;
			if (!IsRthTime(end.TimeOfDay)) { if (cv == EGate0Canary.DV10) wkBand(); return; }
			m_bar30++;
			if (cv == EGate0Canary.DV10) wkBand();
			if (!m_rthLive || end.TimeOfDay >= new TimeSpan(15, 55, 0)) return;
			switch (cv)
			{
				case EGate0Canary.PS03:
					if (!m_psOutside || m_dayDone || m_mp != 0 || m_prior == null) break;
					if (c < m_prior.vah && c > m_prior.val)
					{
						m_dayDone = true; double W = m_prior.vah - m_prior.val;
						if (m_psSide < 0) enter(-1, EGate0Entry.Market, double.NaN, m_prior.vah + 0.25 * W, m_prior.poc, "PS03S");
						else enter(1, EGate0Entry.Market, double.NaN, m_prior.val - 0.25 * W, m_prior.poc, "PS03L");
					}
					break;
				case EGate0Canary.DV10:
					{
						// educator review G8 (Ettienne Hugo, 2026-10-29): no once-per-day limit for DV-10, it re-arms after an exit.
						// m_dayDone is set only by PS03, so for this canary the guard is just "flat".
						if (m_dayDone || m_mp != 0) break;
						double vw = m_wkVwap.Value, sd = m_wkVwap.Sigma, a = m_atr30.Value; int n = m_wkUpper.Count;
						if (!(sd > 0) || !(a > 0) || n < 9) break;
						bool flat = Math.Abs(m_wkUpper[n - 1] - m_wkUpper[n - 9]) < dv10S * a && Math.Abs(m_wkLower[n - 1] - m_wkLower[n - 9]) < dv10S * a;
						if (!flat) { if (intent.entry == EGate0Entry.Limit) intent.entry = EGate0Entry.None; break; }
						double sl = dv10F * m_atrD.Value;
						if (c > vw && c < vw + sd) enter(-1, EGate0Entry.Limit, Math.Round((vw + sd) / tick) * tick, vw + sd + sl, vw, "DV10S");
						else if (c < vw && c > vw - sd) enter(1, EGate0Entry.Limit, Math.Round((vw - sd) / tick) * tick, vw - sd - sl, vw, "DV10L");
					}
					break;
			}
		}

		// ---------------- KD-02 (M-DVP PR-D8): fade the +-2 sigma DVP rail to the POC rail ----------------
		// Allocated only when the KD02 canary is configured. The DVP stream is fed EVERY Data1 bar (Globex included: DVP windows span
		// sessions, DV-7.7) aggregated to kd02Minutes buckets; entries obey the common G0-b rules (RTH only, flat by 15:55, roll
		// session and the session after skipped, nothing on/after DevEnd).
		private _DvpEngine m_kd; private _BarRing m_kdRing; private Gate0Bucket m_kdB;
		private int m_kdBar; private bool m_kdRollCur; private DateTime m_kdDay;
		private int m_kdHeld, m_kdPrevMp; private bool m_kdReachedThis;
		/// <summary>KD-02: entries filled, and of those how many touched the POC rail target in effect (POC-reach rate, report-only).</summary>
		public int Kd02Fills { get; private set; }
		public int Kd02PocReached { get; private set; }
		public int Kd02TimeStops { get; private set; }
		/// <summary>KD-02: re-read POC targets not applied because they were not strictly beyond the entry (signal close).</summary>
		public int Kd02TargetHeld { get; private set; }
		private double m_kdEntry = double.NaN;
		public double Kd02PocReachRate { get { return Kd02Fills > 0 ? (double)Kd02PocReached / Kd02Fills : double.NaN; } }
		internal _DvpEngine Kd02Engine { get { return m_kd; } }
		internal _BarRing Kd02Ring { get { return m_kdRing; } }

		/// <summary>The DVP config the KD-02 canary runs on: the DV-1 defaults with the stop rail k added to sigmaList when it is not
		/// already there. degMode inherits the default SelfCalibrate (spec rev 6, DV-3.10): the degree is calibrated online per stream
		/// from closed bars only; while the stream is warming (d = 1 until the first monthly recheck with calibMinScored scored windows)
		/// Tradeable(1) is false, so those bars count as notTradeable and no KD-02 signal is taken; one "DVP DEGREE warming" Warning is
		/// written on the stream's first bar. A bar whose snapshot degree differs from the t-1 snapshot's suppresses rail triggers
		/// (DV-8.2). journalFits is on (§16 item 10); with a journal sink the DVP DEGREE sel lines and the DVP CAL coverage lines (for
		/// KD-08) are written, the latter by FinishCanary after DVP RUN. halfDay = false here is an accepted limitation (no calendar;
		/// IsRthTime is a fixed 09:30-16:00 ET window, so a half day ends early only because the data stops at 13:00 ET).
		/// The KD-02 stop rounding away from the close and the skip when the target rounds onto the close apply ONLY to this Gate0
		/// canary (fixed 1 contract); live strategies use the cost floor (stop = max(structural, 14 ticks), costFloorTicks) and the
		/// 1% per-trade risk budget (skip if q x widened stop x $50 > 0.01 x equity, never shrink q): engines-manual "Cost floor
		/// (catalogue §2.1)".</summary>
		public DvpConfig Kd02Config()
		{
			var c = new DvpConfig(); c.enabled = true; c.journalFits = true; c.journalRails = false;   // rails journal (DV-11.2) is not needed by the canary
			if (Array.IndexOf(c.sigmaList, kd02StopK) < 0)
			{
				var l = new List<double>(c.sigmaList); l.Add(kd02StopK); l.Sort(); c.sigmaList = l.ToArray();
			}
			return c;
		}

		private string kd02Init()
		{
			if (kd02Minutes < 1 || kd02TimeStop < 1 || !(kd02StopK > 2) || kd02StopPadAtr < 0) return "KD-02 parameters out of range";
			DvpConfig c = Kd02Config();
			List<string> errs = c.Validate(); if (errs != null && errs.Count > 0) return "KD-02 DVP config: " + string.Join("; ", errs);
			Action<string> j = journal;
			m_kd = new _DvpEngine(c, "G0KD02", root, tick, true, true, j, j == null ? (Action<string>)null : (x => j("G0-b KD02 warning: " + x)));
			m_kdRing = new _BarRing(DvpStream.RingNeed(c));
			m_kdB = new Gate0Bucket(kd02Minutes);
			return null;
		}

		private void kd02Feed(Gate0Bar b)
		{
			if (b.day >= DevEnd) return;   // the holdout is never fed
			DateTime e; double o, h, l, c, v;
			if (m_kdB.PreBar(b.et, out e, out o, out h, out l, out c, out v)) kd02Close(e, o, h, l, c, v);
			if (b.roll) m_kdRollCur = true;
			if (m_diag != null) { m_diag.data1Bars++; if (!(b.v > 0)) m_diag.data1ZeroVol++; }
			m_kdB.Add(b.et, b.o, b.h, b.l, b.c, b.v); m_kdDay = b.day;
			if (m_kdB.PostBar(b.et)) kd02Close(m_kdB.end, m_kdB.o, m_kdB.h, m_kdB.l, m_kdB.c, m_kdB.v);
			kd02Track(b);
		}

		private bool m_canaryFinished;
		/// <summary>End of run for the canaries (idempotent; _TestGate0 calls it on the last bar, Finish calls it too). KD-02 journals
		/// its summary "G0-b KD02 fills() pocReached() rate() timeStops() targetHeld()" and finishes its DVP engine, which writes the
		/// DVP RUN line and then the DVP CAL coverage lines (DV-11.3, DV-3.6). Other canaries: nothing (their totals are host-side).</summary>
		public void FinishCanary(bool partial = false)
		{
			if (m_canaryFinished) return;
			m_canaryFinished = true;
			if (m_kd == null) return;
			if (journal != null)
				journal(string.Format(CultureInfo.InvariantCulture, "G0-b KD02 {0} fills({1}) pocReached({2}) rate({3}) timeStops({4}) targetHeld({5}){6}",
					CanaryName, Kd02Fills, Kd02PocReached, Kd02Fills > 0 ? Kd02PocReachRate.ToString("0.000", CultureInfo.InvariantCulture) : "n/a", Kd02TimeStops, Kd02TargetHeld, partial ? " partial" : ""));
			m_kd.Finish();
		}

		/// <summary>Per Data1 bar: fill bookkeeping and the POC-reach count (a touch of the target in effect on this bar).</summary>
		private void kd02Track(Gate0Bar b)
		{
			if (m_mp != 0 && m_kdPrevMp == 0) { Kd02Fills++; m_kdHeld = 0; m_kdReachedThis = false; }
			if (m_mp == 0 && m_kdPrevMp != 0) intent.flatten = false;
			m_kdPrevMp = m_mp;
			if (m_mp == 0 || m_kdReachedThis || double.IsNaN(intent.target)) return;
			if (m_mp < 0 ? b.l <= intent.target : b.h >= intent.target) { m_kdReachedThis = true; Kd02PocReached++; }
		}

		private int m_kdZeroRun;          // consecutive DVP bars with volume <= 0 (zero-window-volume warning)
		private Kd02Decision m_kdDec;      // reused decision record (allocated on the first signal decision)

		private void kd02Close(DateTime end, double o, double h, double l, double c, double v)
		{
			var rb = new RingBar { bar = m_kdBar++, time = end, tradingDay = m_kdDay, o = o, h = h, l = l, c = c, v = v, rth = IsRthTime(end.TimeOfDay), rollBar = m_kdRollCur };
			m_kdRollCur = false;
			m_kdRing.Add(rb);
			m_kd.OnBar(1, m_kdRing, false);   // halfDay unknown in Gate0 (no calendar): false
			var dg = m_diag; dg.dvpBars++;
			// diagnostics only (Ettienne decides the behaviour): a DVP window whose total volume is 0 has no volume-weighted manifold
			if (v > 0) m_kdZeroRun = 0;
			else if (++m_kdZeroRun == m_kd.Config.winLen)
				warnOnce("kd02zerovol", string.Format(CultureInfo.InvariantCulture,
					"G0-b KD02 warning: DVP window volume is 0 ({0} consecutive {1}m bars with volume 0, ending {2:yyyy-MM-dd HH:mm} ET); Data1 volume is 0 on {3:0.0}% of {4} bars so far. "
					+ "The volume-weighted POC/value area cannot form, so KD-02 produces no signal (check the chart's volume field / Trade Volume vs Tick Count)",
					m_kdZeroRun, kd02Minutes, end, dg.data1Bars > 0 ? 100.0 * dg.data1ZeroVol / dg.data1Bars : 0.0, dg.data1Bars));
			// same gates and order of effect as before; split only so each return is counted once
			TimeSpan tod = end.TimeOfDay;
			if (!IsRthTime(tod)) { dg.outsideRth++; return; }
			if (tod >= new TimeSpan(15, 55, 0)) { dg.after1555++; return; }
			if (!m_rthLive) { dg.notLive++; return; }
			if (!m_kd.Tradeable(1)) { dg.notTradeable++; return; }
			if (m_mp != 0)
			{
				dg.inPosition++;
				m_kdHeld++;
				if (m_kdHeld >= kd02TimeStop) { Kd02TimeStops++; intent.flatten = true; intent.entry = EGate0Entry.None; return; }
				DvpRails nr = m_kd.RailsOf(1, m_kdRing, 0);   // target re-read each bar: for bar t+1 the "t-1 fit" ends at t
				double poc = nr != null ? nr.RailPrice(ELevelKind.DvpPoc, 0) : double.NaN;
				// checked against the SIGNAL CLOSE (m_kdEntry), not the market fill at the next bar's open, consistent with the entry
				// rule: a target that is not strictly beyond the signal close is not applied; the previous
				// target stays (counted in Kd02TargetHeld)
				if (!double.IsNaN(poc))
				{
					double tg2 = Math.Round(poc / tick) * tick;
					if (double.IsNaN(m_kdEntry) || (m_mp > 0 ? tg2 > m_kdEntry : tg2 < m_kdEntry)) intent.target = tg2; else Kd02TargetHeld++;
				}
				return;
			}
			if (intent.entry != EGate0Entry.None) { intent.entry = EGate0Entry.None; dg.signalExpired++; }   // an unfilled signal lives one bar only
			int side; double stop, target;
			if (m_kdDec == null) m_kdDec = new Kd02Decision();
			var dec = m_kdDec;
			if (!Kd02Signal(m_kd, m_kdRing, c, kd02StopK, kd02StopPadAtr, out side, out stop, out target, dec))
			{
				dg.Count(dec.reason);
				if ((dec.reason == EKd02Skip.PocNaN || dec.reason == EKd02Skip.RailNaN) && dec.fitValid)
					warnOnce("kd02railnan", string.Format(CultureInfo.InvariantCulture,
						"G0-b KD02 warning: valid DVP fit but {0} rail is NaN at {1:yyyy-MM-dd HH:mm} ET (manifold valid({2}) rowsEff({3}) up({4}) dn({5}) poc({6})); KD-02 skips such bars (counted as {7})",
						dec.reason == EKd02Skip.PocNaN ? "the POC" : "a sigma", end, dec.manValid, dec.rowsEff, F2(dec.up), F2(dec.dn), F2(dec.poc), dec.reason == EKd02Skip.PocNaN ? "pocNaN" : "railNaN"));
				kd02Trace(end, c, dec, double.NaN, double.NaN, dec.reason.ToString());
				return;
			}
			// tick grid: the stop rounds away from the close (a stop just inside a tick must not round onto the entry), the target to nearest
			double st = (side > 0 ? Math.Floor(stop / tick + 1e-9) : Math.Ceiling(stop / tick - 1e-9)) * tick, tg = Math.Round(target / tick) * tick;
			if (side > 0 ? !(tg > c) : !(tg < c)) { dg.tgtOnClose++; kd02Trace(end, c, dec, st, tg, "TgtOnClose"); return; }   // target rounded onto the close: no edge left
			m_kdEntry = c;
			kd02Trace(end, c, dec, st, tg, side < 0 ? "SignalShort" : "SignalLong");
			enter(side, EGate0Entry.Market, double.NaN, st, tg, side < 0 ? "KD02S" : "KD02L");
		}

		private static string F2(double x) { return double.IsNaN(x) ? "NaN" : x.ToString("0.00", CultureInfo.InvariantCulture); }

		/// <summary>Debug trace of one KD-02 signal decision (only when a Debug sink is set: nothing is formatted otherwise).</summary>
		private void kd02Trace(DateTime end, double c, Kd02Decision d, double stop, double tgt, string reason)
		{
			if (debug == null) return;
			debug(string.Format(CultureInfo.InvariantCulture, "G0-b KD02 decision {0:yyyy-MM-dd HH:mm} c({1}) +2s({2}) -2s({3}) poc({4}) stop({5}) tgt({6}) reason({7})",
				end, F2(c), F2(d.up), F2(d.dn), F2(d.poc), F2(stop), F2(tgt), reason));
		}

		/// <summary>Canary diagnostics fragment for the G0-b totals line: "signals() rollSkips() rollDays() sessions() liveDays() skips{...}"
		/// (the KD-02 per-bar reasons are present only for KD-02).</summary>
		public string CanaryDiagLine()
		{
			var d = m_diag ?? new Gate0CanaryDiag();
			var sb = new StringBuilder();
			sb.AppendFormat(CultureInfo.InvariantCulture, "signals({0}) rollSkips({1}) rollDays({2}) sessions({3}) rthDays({4}) liveDays({5}) skips{{noPrior={6},noAtr={7},devEnd={8},roll={9}",
				d.signals, RollSkips, rollDays.Count, sessionDays.Count, d.rthDays, d.liveDays, d.skipNoPrior, d.skipNoAtr, d.skipDevEnd, d.skipRoll);
			if (m_kd != null)
				sb.AppendFormat(CultureInfo.InvariantCulture, ",dvpBars={0},notLive={1},outsideRth={2},after1555={3},notTradeable={4},inPosition={5},noSnap={6},noRails={7},atrBad={8},insideBand={9},pocNaN={10},railNaN={11},geomFail={12},tgtOnClose={13},expired={14},zeroVol1={15}/{16}",
					d.dvpBars, d.notLive, d.outsideRth, d.after1555, d.notTradeable, d.inPosition, d.noSnap, d.noRails, d.atrBad, d.insideBand, d.pocNaN, d.railNaN, d.geomFail, d.tgtOnClose, d.signalExpired, d.data1ZeroVol, d.data1Bars);
			sb.Append('}');
			return sb.ToString();
		}

		/// <summary>
		/// KD-02 rule on the close c of DVP bar t (ring[0]): short when c &gt; RailPrice(Sigma, +2) of the fit ending at t-1 (endAgo 1),
		/// long when c &lt; RailPrice(Sigma, -2) (mirror). Stop = RailPrice(Sigma, +-stopK) of that same fit +- stopPad x ATR(t-1), frozen
		/// at the signal. Target = RailPrice(Poc) of the fit ending at t (endAgo 0, i.e. the t-1 fit of the entry bar t+1), re-read each
		/// DVP bar while in the trade. False (no signal) when either snapshot is missing/skipped or a rail is absent.
		/// </summary>
		internal static bool Kd02Signal(_DvpEngine e, _BarRing ring, double c, double stopK, double stopPadAtr, out int side, out double stop, out double target)
		{
			return Kd02Signal(e, ring, c, stopK, stopPadAtr, out side, out stop, out target, null);
		}

		/// <summary>Same rule; when dec is given it receives the skip reason and the rails used (diagnostics, no behaviour change:
		/// a NaN +-2 sigma rail returned false before too, it is now reported as RailNaN instead of falling into InsideBand).</summary>
		internal static bool Kd02Signal(_DvpEngine e, _BarRing ring, double c, double stopK, double stopPadAtr, out int side, out double stop, out double target, Kd02Decision dec)
		{
			side = 0; stop = target = double.NaN;
			if (dec != null) dec.Clear();
			DvpSnapshot s = e.Snapshot(1, ring, 1);
			if (dec != null && s != null) { dec.fitValid = s.valid; dec.manValid = s.manValid; dec.rowsEff = s.manRowsEff; dec.atr = s.atr; }
			if (s == null) { if (dec != null) dec.reason = EKd02Skip.NoSnap; return false; }
			DvpRails r = e.RailsOf(1, ring, 1);
			if (r == null) { if (dec != null) dec.reason = EKd02Skip.NoRails; return false; }
			if (!(s.atr > 0)) { if (dec != null) dec.reason = EKd02Skip.AtrBad; return false; }
			double up = r.RailPrice(ELevelKind.DvpSigma, 2), dn = r.RailPrice(ELevelKind.DvpSigma, -2), poc = double.NaN;
			if (dec != null) { dec.up = up; dec.dn = dn; }
			if (c > up) side = -1; else if (c < dn) side = 1;
			else
			{
				if (dec != null)
				{
					if (double.IsNaN(up) || double.IsNaN(dn))
					{
						// diagnostics only (dec given): label a NaN band; when the POC is NaN too it is pocNaN, the root cause (zero window volume)
						DvpRails pr = e.RailsOf(1, ring, 0);
						dec.poc = pr != null ? pr.RailPrice(ELevelKind.DvpPoc, 0) : double.NaN;
						dec.reason = double.IsNaN(dec.poc) ? EKd02Skip.PocNaN : EKd02Skip.RailNaN;
					}
					else dec.reason = EKd02Skip.InsideBand;
				}
				return false;
			}
			// the POC (target) fit ends at t: computed only once a side is chosen, as before the diagnostics
			DvpRails nr = e.RailsOf(1, ring, 0);
			poc = nr != null ? nr.RailPrice(ELevelKind.DvpPoc, 0) : double.NaN;
			if (dec != null) dec.poc = poc;
			double rail = r.RailPrice(ELevelKind.DvpSigma, -side * stopK);
			if (dec != null) dec.rail = rail;
			if (double.IsNaN(rail) || double.IsNaN(poc)) { side = 0; if (dec != null) dec.reason = double.IsNaN(poc) ? EKd02Skip.PocNaN : EKd02Skip.RailNaN; return false; }
			stop = rail - side * stopPadAtr * s.atr; target = poc;
			if (side < 0 ? !(target < c && stop > c) : !(target > c && stop < c)) { side = 0; stop = target = double.NaN; if (dec != null) dec.reason = EKd02Skip.GeomFail; return false; }   // geometry sanity
			return true;
		}

		private void wkBand()
		{
			double vw = m_wkVwap.Value, sd = m_wkVwap.Sigma; if (double.IsNaN(vw)) return;
			m_wkUpper.Add(vw + sd); m_wkLower.Add(vw - sd);
			if (m_wkUpper.Count > 64) { m_wkUpper.RemoveAt(0); m_wkLower.RemoveAt(0); }
		}
	}
}
