using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// _Ps17Rules and _Ps17Five (spec 51 sections 2, 3, 4, 5, 5a, 8.1): the section 10 rule vectors, long and short.
static partial class Program
{
	static double[] Rows(int lowTick, double[] v, out double[] prices)
	{
		prices = new double[v.Length];
		for (int i = 0; i < v.Length; i++) prices[i] = (lowTick + i) * Tick;
		return v;
	}

	static void Rules()
	{
		// DoublePeaks finds a pair iff ProfileMath.ProfileShape returns Double (random histograms), and the pair is a real Double pair
		var rng = new Random(51017);
		int agree = 0, doubles = 0, trials = 4000; bool pairOk = true;
		for (int t = 0; t < trials; t++)
		{
			int n = 3 + rng.Next(60);
			var v = new double[n];
			int mode = rng.Next(3);
			for (int i = 0; i < n; i++)
			{
				double x = rng.NextDouble();
				if (mode == 0) v[i] = Math.Floor(x * 20);
				else if (mode == 1) v[i] = Math.Floor(100 * (Math.Exp(-Math.Pow((i - n * 0.25) / (n * 0.08 + 1), 2)) + 0.8 * Math.Exp(-Math.Pow((i - n * 0.7) / (n * 0.08 + 1), 2))) + x * 10);
				else v[i] = rng.Next(4) == 0 ? 0 : Math.Floor(x * 50);
			}
			int poc, peak;
			bool dp = _Ps17Rules.DoublePeaks(v, 0.70, out poc, out peak);
			bool sh = _ProfileMath.ProfileShape(v, 0.70) == _ProfileMath.Shape.Double;
			if (dp == sh) agree++;
			if (dp)
			{
				doubles++;
				int lo, hi, p2; _ProfileMath.ValueAreaExpansion(v, 0.70, out lo, out hi, out p2);
				if (poc != p2 || peak == poc || v[peak] < _ProfileMath.SHAPE_DOUBLE_PEAK * v[poc] || Math.Abs(peak - poc) < _ProfileMath.SHAPE_DOUBLE_SEPARATION * (n - 1)) pairOk = false;
			}
		}
		Check(agree == trials && doubles > 100, "DoublePeaks finds a pair iff ProfileMath.ProfileShape is Double (" + agree + "/" + trials + " agree, " + doubles + " Double)");
		Check(pairOk, "DoublePeaks: POC = ValueAreaExpansion's raw argmax row; the second peak passes the 0.60 / 0.25 thresholds");

		// a clean two-bell profile: POC upper bell, second peak lower bell, waist the lowest smoothed row between them
		double[] bell = { 1, 2, 6, 10, 6, 2, 1, 1, 0, 1, 1, 2, 7, 12, 7, 2, 1 };
		double[] px; Rows(20000, bell, out px);   // 5000.00 + i x 0.25
		int pc, pk;
		Check(_Ps17Rules.DoublePeaks(bell, 0.70, out pc, out pk) && pc == 13 && pk == 3, "two bells: POC row 13 (12), second peak row 3 (10)");
		Check(_Ps17Rules.WaistIndex(bell, pc, pk) == 8, "waist = the lowest row of the 3-row centred mean strictly between the peaks (row 8)");
		Check(Near(_Ps17Rules.Smoothed(bell, 8), (1 + 0 + 1) / 3.0) && Near(_Ps17Rules.Smoothed(bell, 0), 1.5), "3-row centred mean; an edge row averages the rows that exist");
		// tie rule: equal smoothed minima -> the row nearest the midpoint of the peaks, then the lower row
		double[] tie = { 9, 0, 0, 0, 0, 0, 0, 0, 9 };
		Check(_Ps17Rules.WaistIndex(tie, 0, 8) == 4, "tie: equal smoothed rows -> the row nearest the midpoint (row 4)");
		double[] tie2 = { 9, 0, 0, 0, 0, 0, 0, 0, 0, 9 };
		Check(_Ps17Rules.WaistIndex(tie2, 0, 9) == 4, "tie: two rows equally near the midpoint (4 and 5) -> the lower row (4)");
		Check(_Ps17Rules.WaistIndex(new double[] { 5, 5 }, 0, 1) == -1, "no row strictly between adjacent peaks -> -1");

		// newer side: open below / close above / POC above the waist = long; open exactly at the waist = no side
		double waist = px[8];   // 5002.00
		Check(_Ps17Rules.NewerSide(waist - 1, waist + 1, waist + 1.25, waist) == +1, "newer side long: open below, close above, POC above the waist");
		Check(_Ps17Rules.NewerSide(waist + 1, waist - 1, waist - 1.25, waist) == -1, "newer side short: open above, close below, POC below the waist");
		Check(_Ps17Rules.NewerSide(waist, waist + 1, waist + 1.25, waist) == 0, "open exactly at the waist is on neither side");
		Check(_Ps17Rules.NewerSide(waist - 1, waist, waist + 1.25, waist) == 0 && _Ps17Rules.NewerSide(waist - 1, waist + 1, waist - 1, waist) == 0, "close at the waist or POC on the old side: no side");
		Check(_Ps17Rules.NewerSide(waist - 1, waist + 1, waist + 1, waist) == +1 && _Ps17Rules.NewerSide(double.NaN, waist + 1, waist + 1, waist) == 0, "a missing RTH open gives no side");
		_Ps17Eval e = _Ps17Rules.Evaluate(px, bell, 0.70, waist - 1, waist + 1);
		Check(e.Code == null && e.Double && e.Side == +1 && Near(e.Waist, waist) && Near(e.NewPeak, px[13]) && Near(e.OldPeak, px[3]) && Near(e.Poc, px[13]) && e.Rows == bell.Length,
			"Evaluate long: Double, waist row 8, new peak = the upper (POC) peak, old peak = the lower");
		_Ps17Eval e2 = _Ps17Rules.Evaluate(px, bell, 0.70, waist + 1, waist - 1);
		Check(e2.Code == "no-newer-side" && e2.Double && e2.Side == 0, "Evaluate: POC upper but open above / close below the waist -> no-newer-side (Double counted)");
		double[] mir = (double[])bell.Clone(); Array.Reverse(mir);
		_Ps17Eval e3 = _Ps17Rules.Evaluate(px, mir, 0.70, px[8] + 1, px[8] - 1);
		Check(e3.Code == null && e3.Side == -1 && Near(e3.NewPeak, px[3]) && Near(e3.OldPeak, px[13]) && Near(e3.Waist, px[8]), "Evaluate short mirror: the lower distribution newer (POC lower), new peak lower, old peak upper");
		double[] one = { 1, 2, 4, 8, 12, 8, 4, 2, 1 };
		double[] p1; Rows(20000, one, out p1);
		Check(_Ps17Rules.Evaluate(p1, one, 0.70, 4999, 5002).Code == "no-double" && !_Ps17Rules.Evaluate(p1, one, 0.70, 4999, 5002).Double, "a single bell -> no-double");
		Check(_Ps17Rules.Evaluate(new double[] { 1, 2 }, new double[] { 1, 1 }, 0.70, 1, 1).Code == "no-profile" && _Ps17Rules.Evaluate(null, null, 0.70, 1, 1).Code == "no-profile", "fewer than 3 rows or no rows -> no-profile");

		// delta at least 1 tick
		Check(Near(_Ps17Rules.Delta(5010, 5000, 0.10, Tick), 1.0) && Near(_Ps17Rules.Delta(5001, 5000, 0.10, Tick), Tick), "delta = max(1 tick, 0.10 x peak distance)");

		foreach (int s in new[] { +1, -1 })
		{
			string p = S(s) + " ";
			double W = 5000, d = 1;
			// touch: equality qualifies; crossing: equality is not one
			Check(s > 0 ? _Ps17Rules.Touched(s, 5004, W + d, W, d) && !_Ps17Rules.Touched(s, 5004, W + d + Tick, W, d) : _Ps17Rules.Touched(s, W - d, 4996, W, d) && !_Ps17Rules.Touched(s, W - d - Tick, 4996, W, d), p + "touch: equality qualifies, one tick short does not");
			Check(!_Ps17Rules.Lost(s, W - s * d, W, d) && _Ps17Rules.Lost(s, W - s * (d + Tick), W, d), p + "crossing: a close equal to waist -/+ delta is not one; one tick beyond is");
			// HL / LH
			Check(_Ps17Rules.HlOk(s, s > 0 ? 5004 : 4999, s > 0 ? 5001 : 4996, W + s * 1, s > 0 ? 5005 : 4999.5, s > 0 ? 5000.5 : 4995, W), p + "HL: higher low (short lower high) and a close beyond the waist on the new side");
			Check(!_Ps17Rules.HlOk(s, s > 0 ? 5004 : 4999, s > 0 ? 5001 : 4996, W, s > 0 ? 5005 : 4999.5, s > 0 ? 5000.5 : 4995, W), p + "HL: a close at the waist is not an HL");
			Check(!_Ps17Rules.HlOk(s, s > 0 ? 5004 : 4999, s > 0 ? 5001 : 4996, W + s * 1, s > 0 ? 5005 : 4999, s > 0 ? 5001 : 4995, W), p + "HL: an equal low (short equal high) is not higher / lower");
			Check(!_Ps17Rules.HlOk(s, 5004, 5001, W + s, double.NaN, double.NaN, W), p + "HL: no previous 5-minute bar -> no HL");
			// entry, stops, target
			double entry = _Ps17Rules.EntryPrice(s, 5004, 4996, Tick);
			Check(Near(entry, s > 0 ? 5004.25 : 4995.75), p + "entry 1 tick beyond the HL bar (" + entry + ")");
			double st = _Ps17Rules.StructuralStop(s, W, W - s * 8, 0.25);
			Check(Near(st, W - s * 2), p + "structural stop = waist -/+ 0.25 x |waist - old peak| (" + st + ")");
			Check(Near(_Ps17Rules.Widen(s, entry, st, 14 * Tick), st) && Near(_Ps17Rules.Widen(s, W + s * 1, st, 14 * Tick), W + s * 1 - s * 3.5), p + "widened = min(structural, entry - floor) (short: max): only when closer");
			Check(_Ps17Rules.StopOk(s, entry, entry - s * Tick, Tick) && !_Ps17Rules.StopOk(s, entry, entry, Tick) && !_Ps17Rules.StopOk(s, entry, double.NaN, Tick), p + "StopOk: at least 1 tick beyond the planned entry; equal or NaN fails");
			Check(_Ps17Rules.TargetOk(s, entry + s * Tick, entry, Tick) && !_Ps17Rules.TargetOk(s, entry + s * Tick * 0.5, entry, Tick) && !_Ps17Rules.TargetOk(s, entry, entry, Tick), p + "no-target when the target is within 1 tick of the entry");
			Check(_Ps17Rules.Target(s, false, 5020, 4980, 5010, 4990) == (s > 0 ? 5020 : 4980) && _Ps17Rules.Target(s, true, 5020, 4980, 5010, 4990) == (s > 0 ? 5010 : 4990), p + "target: DistExtreme = session high (short low); DevVah = developing VAH (short VAL)");
		}
		Check(Near(_Ps17Rules.RiskPerContract(5004.25, 5002, 50), 112.5) && double.IsNaN(_Ps17Rules.RiskPerContract(double.NaN, 1, 50)), "risk$ per contract");

		// input validation (section 8.1)
		Check(_Ps17Rules.InputProblems(0.10, 6, 0.25, 0, 25).Count == 0, "the section 14 defaults are valid");
		Check(_Ps17Rules.InputProblems(0, 6, 0.25, 0, 25).Count == 1 && _Ps17Rules.InputProblems(0.51, 6, 0.25, 0, 25).Count == 1 && _Ps17Rules.InputProblems(0.5, 6, 0.25, 0, 25).Count == 0, "WaistTolFrac (0, 0.5]");
		Check(_Ps17Rules.InputProblems(0.1, 0, 0.25, 0, 25).Count == 1 && _Ps17Rules.InputProblems(0.1, 25, 0.25, 0, 25).Count == 1 && _Ps17Rules.InputProblems(0.1, 24, 0.25, 0, 25).Count == 0, "HlBars 1 to 24");
		Check(_Ps17Rules.InputProblems(0.1, 6, 0, 0, 25).Count == 1 && _Ps17Rules.InputProblems(0.1, 6, 1.01, 0, 25).Count == 1 && _Ps17Rules.InputProblems(0.1, 6, 1, 0, 25).Count == 0, "StopFrac (0, 1]");
		Check(_Ps17Rules.InputProblems(0.1, 6, 0.25, -1, 25).Count == 1 && _Ps17Rules.InputProblems(0.1, 6, 0.25, 121, 25).Count == 1 && _Ps17Rules.InputProblems(0.1, 6, 0.25, 0, -1).Count == 1, "NewsExitMinutes 0 to 120; NoEntryMinutesBeforeFlat >= 0");
		Check(_Ps17Rules.InputProblems(double.NaN, 6, double.NaN, 0, 25).Count == 2, "NaN fractions are invalid");

		// the RTH 5-minute builder: ET clock buckets, start at or after 09:30, close at or before the value end, previous bar per day
		var f = new _Ps17Five();
		DateTime d0 = new DateTime(2024, 6, 3);
		int rs = 9 * 60 + 30, ve = 16 * 60;
		f.OnBar(d0, 9 * 60 + 30, 10, 9, 9.5, rs, ve);
		Check(!f.Done, "five: the 09:30 close bar is not in an RTH 5-minute bar (bucket 09:26-09:30 starts before 09:30)");
		for (int m = 31; m <= 35; m++) f.OnBar(d0, 9 * 60 + m, 10 + (m == 33 ? 2 : 0), 9 - (m == 34 ? 1 : 0), 9.5 + m * 0.01, rs, ve);
		Check(f.Done && f.EndMinute == 9 * 60 + 35 && f.High == 12 && f.Low == 8 && Near(f.Close, 9.85) && double.IsNaN(f.PrevLow), "five: 09:31-09:35 -> the 09:35 bar (high / low / last close), no previous bar at the session's first");
		for (int m = 36; m <= 40; m++) f.OnBar(d0, 9 * 60 + m, 11, 9.5, 10, rs, ve);
		Check(f.Done && f.PrevLow == 8 && f.PrevHigh == 12 && f.Low == 9.5, "five: the previous completed bar's high / low");
		f.OnBar(d0, 9 * 60 + 41, 11, 9, 10, rs, ve); f.OnBar(d0, 9 * 60 + 47, 11, 9, 10, rs, ve);
		Check(!f.Done, "five: a bucket that never sees its end bar is not a bar");
		f.OnBar(d0, 9 * 60 + 50, 13, 10, 12, rs, ve);
		Check(f.Done && f.High == 13 && f.PrevLow == 9.5, "five: the 09:50 bucket holds only its own bars");
		f.OnBar(d0, 16 * 60 + 5, 13, 10, 12, rs, ve);
		Check(!f.Done, "five: a bucket closing after the RTH value end is not an RTH bar");
		f.OnBar(d0.AddDays(1), 9 * 60 + 35, 13, 10, 12, rs, ve);
		Check(f.Done && double.IsNaN(f.PrevLow), "five: the previous bar resets on a new trading day");
		f.OnBar(d0.AddDays(1), 13 * 60, 13, 10, 12, rs, 13 * 60);
		Check(f.Done && f.EndMinute == 13 * 60, "five: an early value end (13:00) still closes its last bucket");
	}
}
