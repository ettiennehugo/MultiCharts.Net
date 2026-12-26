using System;
using System.Collections.Generic;
using System.Drawing;
using PowerLanguage;
using PowerLanguage.Function;
using PowerLanguage.Indicator;

namespace IndicatorDrawTests
{
	static partial class Program
	{
		static void FT1_Opacity()
		{
			Check(CustomDrawPixels.OpacityAlpha(0) == 0, "F-T1 0 -> 0");
			Check(CustomDrawPixels.OpacityAlpha(1) == 255, "F-T1 1 -> 255");
			Check(CustomDrawPixels.OpacityAlpha(0.25) == 64, "F-T1 0.25 -> 64");
			Check(CustomDrawPixels.OpacityAlpha(0.18) == 46, "F-T1 0.18 -> 46");
			Check(!CustomDrawPixels.IsFraction(1.5) && !CustomDrawPixels.IsFraction(-0.1) && CustomDrawPixels.IsFraction(0.5), "F-T1 IsFraction");
			var h = new Harness(); h.SetupEs(); h.FillOpacity = 1.5;
			Check(Throws(h.Start), "F-T1 FillOpacity 1.5 rejected by input validation");
			h = new Harness(); h.SetupEs(); h.ValueAreaPct = 70;
			Check(Throws(h.Start), "F-T1 ValueAreaPct 70 (0..100 style) rejected");
		}

		static void FT2_Viewport()
		{
			var c = new LinCoords();
			var v = CustomDrawView.From(c, new RectangleF(100, 0, 600, 400));
			Check(v.HasTime && v.LeftTime == c.T0.AddMinutes(50) && v.RightTime == c.T0.AddMinutes(350), "F-T2 left/right times");
			Check(v.HasPrice && Near(v.PriceTop, 6010) && Near(v.PriceBottom, 5990), "F-T2 top/bottom prices");
			c.Inv = true;
			var vi = CustomDrawView.From(c, new RectangleF(100, 0, 600, 400));
			Check(Near(vi.PriceTop, 5990) && Near(vi.PriceBottom, 6010) && Near(vi.PriceHigh, 6010) && Near(vi.PriceLow, 5990), "F-T2 inverted axis");
			Check(v.Clamp(c.T0.AddMinutes(100), c.T0.AddMinutes(200)) && v.LeftTime == c.T0.AddMinutes(100) && v.RightTime == c.T0.AddMinutes(200), "F-T2 clamp to [first, last]");
			var w = CustomDrawView.From(c, new RectangleF(100, 0, 600, 400));
			Check(!w.Clamp(c.T0.AddMinutes(400), c.T0.AddMinutes(500)), "F-T2 clamp: nothing visible");
		}

		static void FT3_Culling()
		{
			DateTime t0 = new DateTime(2024, 1, 1);
			var starts = new List<DateTime>(); var ends = new List<DateTime>();
			for (int i = 0; i < 10; i++) { starts.Add(t0.AddHours(i * 10)); ends.Add(t0.AddHours(i * 10 + 5)); }
			ends[2] = t0.AddHours(200);   // record 2 extended (naked POC)
			DateTime[] pm = CustomDrawPixels.PrefixMax(ends);
			DateTime left = t0.AddHours(43), right = t0.AddHours(72);
			int lo, hi;
			CustomDrawPixels.CullRange(starts, pm, 10, left, right, out lo, out hi);
			var got = new List<int>();
			for (int i = lo; i < hi; i++) if (CustomDrawPixels.Overlaps(starts[i], ends[i], left, right)) got.Add(i);
			var want = new List<int>();
			for (int i = 0; i < 10; i++) if (starts[i] <= right && ends[i] >= left) want.Add(i);
			Check(string.Join(",", got) == string.Join(",", want) && want.Contains(2) && want.Contains(4) && want.Contains(7), "F-T3 culling = brute force incl. starts-before-ends-inside and extended " + string.Join(",", got));
			Check(CustomDrawPixels.PriceOverlaps(10, 20, 15, 30, 0) && !CustomDrawPixels.PriceOverlaps(10, 20, 21, 30, 0.5) && CustomDrawPixels.PriceOverlaps(10, 20, 0, 0, 0), "F-T3 price overlap");
		}

		static void FT4_MergeRows()
		{
			// 40 rows over 10 px: 0.25 px per row -> merged into groups ≤ 1 px
			int n = 40; double tick = 0.25;
			var prices = new double[n]; var vols = new double[n];
			for (int i = 0; i < n; i++) { prices[i] = 100 + i * tick; vols[i] = 1; }
			vols[17] = 50;
			Func<double, float> y = p => (float)((110 - p) / 10.0 * 10.0);   // 1 price unit = 1 px -> tick = 0.25 px
			var rows = CustomDrawPixels.MergeRows(prices, vols, tick, y, 17, 10, 25);
			double sum = 0; int pocRows = 0;
			foreach (var r in rows) { sum += r.Value; if (r.Poc) pocRows++; Check(r.Height >= 1f - 1e-4, "F-T4 row ≥ 1 px"); }
			Check(rows.Count < n && Near(sum, 89), "F-T4 sub-pixel rows merged with summed values (" + rows.Count + ")");
			Check(pocRows == 1, "F-T4 POC flag kept");
			double max = CustomDrawPixels.PostMergeMax(rows);
			bool capped = true; foreach (var r in rows) if (CustomDrawPixels.Width(r.Value, max, 0.35, 200) > 0.35f * 200 + 1e-3) capped = false;
			Check(capped && Near(CustomDrawPixels.Width(max, max, 0.35, 200), 70, 1e-5), "F-T4 widths scaled by post-merge max, never above MaxWidthPct");
			Func<double, float> big = p => (float)((110 - p) * 20.0);   // tick = 5 px
			var unmerged = CustomDrawPixels.MergeRows(prices, vols, tick, big, 17, -1, -1);
			Check(unmerged.Count == n && Near(unmerged[17].Value, 50), "F-T4 rows > 1 px unchanged");
			Func<double, float> semi = p => (float)(-Math.Log(p) * 4000.0);   // log spacing
			var sr = CustomDrawPixels.MergeRows(prices, vols, tick, semi, 17, -1, -1);
			double ss = 0; foreach (var r in sr) { ss += r.Value; Check(r.Top <= r.Bottom, "F-T4 semilog top<=bottom"); }
			Check(Near(ss, 89), "F-T4 semilog totals kept");
		}

		static void FT5_BandY()
		{
			var c = new LinCoords();
			var v = CustomDrawView.From(c, new RectangleF(0, 0, 600, 400));
			float t, b; v.BandY(5995, 6005, out t, out b);
			Check(t < b && Near(t, c.PriceToY(6005), 1e-4) && Near(b, c.PriceToY(5995), 1e-4), "F-T5 normal axis");
			c.Inv = true;
			var vi = CustomDrawView.From(c, new RectangleF(0, 0, 600, 400));
			vi.BandY(5995, 6005, out t, out b);
			Check(t < b && Near(t, c.PriceToY(5995), 1e-4) && Near(b, c.PriceToY(6005), 1e-4), "F-T5 inverted axis");
		}

		struct Rec { public int I; public DateTime T; }

		static void FT6_ChunkStore()
		{
			var s = new CustomDrawChunkStore<Rec>(4);
			DateTime t0 = new DateTime(2024, 1, 1);
			for (int i = 0; i < 10; i++) s.Append(new Rec { I = i, T = t0.AddMinutes(i) });
			s.Publish();
			var v = s.Snapshot();
			Check(v.Count == 10 && v[0].I == 0 && v[9].I == 9, "F-T6 published prefix");
			var firstChunk = v.Chunks[0];
			for (int i = 10; i < 15; i++) s.Append(new Rec { I = i, T = t0.AddMinutes(i) });
			Check(v.Count == 10 && v[9].I == 9, "F-T6 append after read does not change the reader's view");
			s.Publish();
			var v2 = s.Snapshot();
			Check(v2.Count == 15 && ReferenceEquals(v2.Chunks[0], firstChunk) && v2[14].I == 14, "F-T6 new chunk keeps earlier chunks (no copy)");
			s.DropFront(3); s.Publish();
			var v3 = s.Snapshot();
			Check(v3.Count == 12 && v3[0].I == 3 && v.Count == 10 && v[0].I == 0, "F-T6 front drop; old view intact");
			Check(v3.LowerBound(r => r.T, t0.AddMinutes(5)) == 2 && v3.UpperBound(r => r.T, t0.AddMinutes(5)) == 3, "F-T6 time bounds");
			Check(s.Last.I == 14 && s.ChunkSize == 4, "F-T6 last");
		}

		static void FT7_Labels()
		{
			var ys = new List<float> { 100, 102, 104, 300 };
			float[] p = CustomDrawLabels.Decollide(ys, 12, 0, 400);
			Check(p[1] - p[0] >= 12 - 1e-3 && p[2] - p[1] >= 12 - 1e-3 && p[3] == 300, "F-T7 pushed apart by line height, order kept");
			float[] q = CustomDrawLabels.Decollide(new List<float> { 395, 396 }, 12, 0, 400);
			Check(q[0] >= 0 && q[1] <= 400 - 12 + 1e-3 && q[1] - q[0] >= 12 - 1e-3, "F-T7 kept inside the view");
			float[] r = CustomDrawLabels.Decollide(new List<float> { 50, 51 }, new List<string> { "a", "b" }, s => 20f, 0, 400);
			Check(r[1] - r[0] >= 20 - 1e-3, "F-T7 text-height delegate");
		}

		static void FT8_Parser()
		{
			List<Ind01Slice> s; string bad;
			Check(Ind01Windows.TryParse(Ind01Windows.FuturesGlobexRth, out s, out bad) && s.Count == 4 && s[0].Wraps && !s[1].Wraps, "F-T8 default 4 slices, overnight wraps");
			Check(Ind01Windows.TryParse("09:30-10:30@Open,15:00-16:00@Close", out s, out bad) && s[0].Label == "Open" && s[1].Text == "Close", "F-T8 labels");
			Check(!Ind01Windows.TryParse("09:30-09:30", out s, out bad) && bad == "09:30-09:30", "F-T8 start == end rejected");
			Check(!Ind01Windows.TryParse("9:30-10:30", out s, out bad) && !Ind01Windows.TryParse("24:00-01:00", out s, out bad) && !Ind01Windows.TryParse("09:30-10:30,", out s, out bad) && !Ind01Windows.TryParse("abc", out s, out bad), "F-T8 invalid tokens");
			Check(!Ind01Windows.TryParse("", out s, out bad), "F-T8 empty");
			string nine = "00:00-01:00,01:00-02:00,02:00-03:00,03:00-04:00,04:00-05:00,05:00-06:00,06:00-07:00,07:00-08:00,08:00-09:00";
			Check(!Ind01Windows.TryParse(nine, out s, out bad) && Ind01Windows.TryParse(nine.Substring(0, nine.LastIndexOf(',')), out s, out bad) && s.Count == 8, "F-T8 9 windows rejected, 8 accepted");
			var h = new Harness(); h.SetupEs(); h.ProfileWindow = _IND_01_VolumeProfile.EProfileWindow.CustomWindows; h.CustomWindowsPreset = _IND_01_VolumeProfile.ECustomWindowsPreset.Custom; h.CustomWindowsSpec = "09:30-xx";
			Check(Throws(h.Start), "VP-T7 invalid Custom spec throws at StartCalc");
		}

		static void VPT9_SliceWidth()
		{
			Check(Near(Ind01Geometry.SliceWidth(30, 0.35, 24, true, float.NaN), 24), "VP-T9 narrow slice gets MinProfileWidthPx");
			Check(Near(Ind01Geometry.SliceWidth(400, 0.35, 24, true, float.NaN), 140, 1e-5), "VP-T9 wide slice gets MaxWidthPct of its width");
			Check(Ind01Geometry.SliceWidth(10, 0.35, 24, true, 30) <= 30 - 24 + 1e-3 || Near(Ind01Geometry.SliceWidth(10, 0.35, 24, true, 30), 10), "VP-T9 kept out of the next slice's first MinProfileWidthPx");
			Check(Near(Ind01Geometry.SliceWidth(10, 0.35, 24, false, float.NaN), 10), "VP-T9 KeepSlicesSeparate off caps at slice width");
		}
	}
}
