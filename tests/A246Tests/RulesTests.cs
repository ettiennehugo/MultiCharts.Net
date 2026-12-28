using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Spec 25 sections 4, 5, 5a, 8: the composite gate, the gap (row test strictly inside the edges on the smoothed scale, width >= GapMinAtr x ATR30,
// widest, per side), the commitment, the window, the stop, the cost floor, T1 and the input checks.
static partial class Program
{
	// Three composite HVNs (low, high, peak, smoothed peakVol): A 4990-5000 (4995, 100), B 5010-5020 (5015, 80), C 5040-5050 (5045, 120).
	// Gap AB = [5000, 5010] (|G| 10), gap BC = [5020, 5040] (|G| 20). Rows every tick from 4990 to 5050: nodes 90, gaps 10 (smoothed scale).
	static double[] NLow = { 5040, 4990, 5010 }, NHigh = { 5050, 5000, 5020 }, NPeak = { 5045, 4995, 5015 }, NPeakVol = { 120, 100, 80 };   // deliberately not in peak order

	static void Rows(out double[] price, out double[] vol, Func<double, double> gapVol = null, double nodeVol = 90)
	{
		int n = (int)Math.Round((5050 - 4990) / Tick) + 1;
		price = new double[n]; vol = new double[n];
		for (int i = 0; i < n; i++)
		{
			double p = 4990 + i * Tick; price[i] = p;
			bool inNode = p <= 5000 || (p >= 5010 && p <= 5020) || p >= 5040;
			vol[i] = inNode ? nodeVol : (gapVol != null ? gapVol(p) : 10);
		}
	}

	/// <summary>The 3-tick centred mean of _VpHistogram.smooth (DEFAULT_SMOOTH_TICKS = 3), mirrored here only to build smoothed test rows; the strategy
	/// calls the real _VpHistogram.smooth (pinned in SourceTests).</summary>
	static double[] Smooth3(double[] src)
	{
		var dst = new double[src.Length];
		for (int i = 0; i < src.Length; i++)
		{
			int a = Math.Max(0, i - 1), b = Math.Min(src.Length - 1, i + 1); double sum = 0;
			for (int k = a; k <= b; k++) sum += src[k];
			dst[i] = sum / (b - a + 1);
		}
		return dst;
	}

	static _A246Gap Gap(double[] price, double[] vol, double atr30, double minAtr, double floorFrac, out int q)
	{
		return _A246Rules.SelectGap(NLow, NHigh, NPeak, NPeakVol, price, vol, atr30, minAtr, floorFrac, out q);
	}

	static void Rules()
	{
		// ---- composite gate (section 4 step 2; locked item 1) ----
		Check(_A246Rules.CompositeSkip(9, 10, true, false) == "warmup", "composite: 9 of 10 completed sessions -> warmup (Composite() would merge fewer)");
		Check(_A246Rules.CompositeSkip(10, 10, false, false) == "no-composite", "composite: 10 sessions but no composite -> no-composite");
		Check(_A246Rules.CompositeSkip(10, 10, true, true) == "composite-crosses-roll", "composite: a composite across a roll splice -> composite-crosses-roll");
		Check(_A246Rules.CompositeSkip(10, 10, true, false) == null && _A246Rules.CompositeSkip(12, 10, true, false) == null, "composite: 10 completed sessions, no splice -> usable");

		// ---- gap selection (section 4 step 2; locked item 2) ----
		double[] price, vol; int q;
		Rows(out price, out vol);
		_A246Gap g = Gap(price, vol, 10, 1.0, 0.35, out q);
		Check(g != null && Near(g.Lo, 5020) && Near(g.Hi, 5040) && Near(g.PLo, 5015) && Near(g.PHi, 5045) && Near(g.LowerLow, 5010) && Near(g.UpperHigh, 5050) && q == 2,
			"gap: nodes sorted by peak, both gaps qualify, the widest (BC, 20) wins: lo = B.high, hi = C.low, P_lo / P_hi = the peaks (" + (g == null ? "null" : g.Lo + "-" + g.Hi) + ", q " + q + ")");
		g = Gap(price, vol, 20, 1.0, 0.35, out q);
		Check(g != null && Near(g.Width, 20) && q == 1, "gap: width exactly 1.0 x ATR30 (20 = 20) is accepted (inclusive)");
		g = Gap(price, vol, 20.25, 1.0, 0.35, out q);
		Check(g == null && q == 0, "gap: width below 1.0 x ATR30 -> no gap");
		Check(Gap(price, vol, double.NaN, 1.0, 0.35, out q) == null && Gap(price, vol, 0, 1.0, 0.35, out q) == null, "gap: ATR30 NaN (warm-up) or 0 -> no gap");
		Check(_A246Rules.SelectGap(new[] { 4990.0 }, new[] { 5000.0 }, new[] { 4995.0 }, new[] { 100.0 }, price, vol, 10, 1.0, 0.35, out q) == null, "gap: fewer than 2 HVNs -> no gap");
		Check(_A246Rules.SelectGap(new[] { 4990.0, 4998.0 }, new[] { 5000.0, 5008.0 }, new[] { 4995.0, 5003.0 }, new[] { 100.0, 90.0 }, price, vol, 0.01, 1.0, 0.35, out q) == null, "gap: overlapping nodes (upper low <= lower high) -> no gap");

		// Row test at exactly 0.35 x the smaller peak (80 x 0.35) is rejected (strict); just below passes.
		Rows(out price, out vol, p => Near(p, 5030) ? 0.35 * 80 : 10);
		g = Gap(price, vol, 10, 1.0, 0.35, out q);
		Check(g != null && Near(g.Lo, 5000) && Near(g.Hi, 5010) && q == 1, "row test: a BC row at exactly 0.35 x min(peakVol) fails (strict <), so AB is the gap");
		Rows(out price, out vol, p => Near(p, 5030) ? 0.35 * 80 - 1e-6 : 10);
		g = Gap(price, vol, 10, 1.0, 0.35, out q);
		Check(g != null && Near(g.Lo, 5020) && q == 2, "row test: a row just below 0.35 x min(peakVol) passes");
		Check(!_A246Rules.RowTestPasses(new[] { 5030.0 }, new[] { 30.0 }, 5020, 5040, 0.35, 120, 80) && _A246Rules.RowTestPasses(new[] { 5030.0 }, new[] { 30.0 }, 5020, 5040, 0.35, 120, 100),
			"row test: the floor uses the SMALLER peak (0.35 x 80 = 28 rejects 30; 0.35 x 100 = 35 accepts it)");

		// Shoulder rows: the node-edge rows at lo / hi and rows outside the gap are not read, however large.
		Check(_A246Rules.RowTestPasses(new[] { 5019.75, 5020, 5020.25, 5039.75, 5040, 5040.25 }, new[] { 500.0, 500, 10, 10, 500, 500 }, 5020, 5040, 0.35, 120, 80),
			"row test: HVN shoulder rows at and beyond the gap edges (lo, hi) are ignored; only lo < price < hi is read");
		Check(!_A246Rules.RowTestPasses(new[] { 5020.25 }, new[] { 500.0 }, 5020, 5040, 0.35, 120, 80), "row test: the first row strictly inside the gap is read");
		Check(_A246Rules.RowTestPasses(new double[0], new double[0], 5020, 5040, 0.35, 120, 80) && !_A246Rules.RowTestPasses(new double[0], new double[0], 5020, 5040, 0.35, 0, 80),
			"row test: no interior rows (sparse fallback, untraded gap) passes; a zero peak never passes");

		// Smoothed scale: a raw one-row spike of 50 inside BC fails on the raw scale (50 >= 28) but its 3-tick smoothed value (16.7) passes,
		// the same scale peakVol is on (makeNode stores the smoothed peak). Node rows of 60 keep the smoothed first interior row (20) below 28.
		Rows(out price, out vol, p => Near(p, 5030) ? 50 : 0, 60);
		Check(Gap(price, vol, 10, 1.0, 0.35, out q) != null && q == 1 && Near(Gap(price, vol, 10, 1.0, 0.35, out q).Lo, 5000), "smoothed scale: on raw volumes the 50-lot spike row rejects BC");
		g = Gap(price, Smooth3(vol), 10, 1.0, 0.35, out q);
		Check(g != null && Near(g.Lo, 5020) && q == 2, "smoothed scale: on the 3-tick smoothed rows the spike (16.7 < 28) passes and BC is the gap");

		// Per-side gap (I1): a BC row at 20 passes GapFloorFrac 0.35 (28) but not 0.25 (20, strict); AB rows (10) pass both.
		Rows(out price, out vol, p => Near(p, 5030) ? 20 : 10);
		int qL, qS;
		_A246Gap gl = Gap(price, vol, 10, 1.0, 0.35, out qL), gs = Gap(price, vol, 10, 1.0, 0.25, out qS);
		Check(gl != null && gs != null && Near(gl.Lo, 5020) && Near(gs.Lo, 5000) && qL == 2 && qS == 1, "per side: GapFloorFracLong 0.35 selects BC, GapFloorFracShort 0.25 selects AB (each side's widest qualifying gap)");
		Rows(out price, out vol);
		gl = Gap(price, vol, 8, 1.0, 0.35, out qL); gs = Gap(price, vol, 8, 2.6, 0.35, out qS);
		Check(gl != null && gs == null && Near(gl.Lo, 5020), "per side: GapMinAtrShort 2.6 x 8 = 20.8 leaves no short gap while GapMinAtrLong 1.0 keeps BC");
		Check(_A246Rules.SelectGap(new[] { 4990.0, 5010.0, 5030.0 }, new[] { 5000.0, 5020.0, 5040.0 }, new[] { 4995.0, 5015.0, 5035.0 }, new[] { 100.0, 100, 100 }, new double[0], new double[0], 5, 1.0, 0.35, out q).Lo == 5000 && q == 2,
			"gap: an exact width tie keeps the lower gap");

		// ---- commitment (section 4 step 3, section 5a; locked item 3) ----
		Rows(out price, out vol);
		g = Gap(price, vol, 10, 1.0, 0.35, out q);   // BC: lo 5020, hi 5040, |G| 20, B.low 5010, C.high 5050
		double lvlL = _A246Rules.CommitLevel(+1, g, 0.15), lvlS = _A246Rules.CommitLevel(-1, g, 0.15);
		Check(Near(lvlL, 5023) && Near(lvlS, 5037), "commit level: lo + 0.15 x 20 = 5023, hi - 0.15 x 20 = 5037");
		Check(_A246Rules.CommitsLong(lvlL, 5019, g, 0.15), "L commit: a close at exactly lo + 0.15 x |G| is accepted (inclusive)");
		Check(!_A246Rules.CommitsLong(lvlL - Tick, 5019, g, 0.15), "L commit: a close one tick short of the level is not a commitment");
		Check(!_A246Rules.CommitsLong(5025, lvlL, g, 0.15) && !_A246Rules.CommitsLong(5025, 5024, g, 0.15), "L commit: a previous close already at or past the level is rejected (first commitment only)");
		Check(!_A246Rules.CommitsLong(5040, 5019, g, 0.15) && !_A246Rules.CommitsLong(5041, 5019, g, 0.15) && _A246Rules.CommitsLong(5039.75, 5019, g, 0.15), "L commit: a close at or beyond the far edge (hi) is rejected; just inside it is accepted");
		Check(!_A246Rules.CommitsLong(5025, 5009.75, g, 0.15) && _A246Rules.CommitsLong(5025, 5010, g, 0.15), "L commit: a previous close below the lower node's low is rejected; at it, accepted (price comes from the lower node)");
		Check(!_A246Rules.CommitsLong(5025, double.NaN, g, 0.15) && !_A246Rules.CommitsLong(double.NaN, 5019, g, 0.15) && !_A246Rules.CommitsLong(5025, 5019, null, 0.15), "L commit: NaN closes or no gap never commit");
		Check(_A246Rules.CommitsShort(lvlS, 5041, g, 0.15) && !_A246Rules.CommitsShort(lvlS + Tick, 5041, g, 0.15), "S commit: a close at exactly hi - 0.15 x |G| is accepted, one tick short is not");
		Check(!_A246Rules.CommitsShort(5035, lvlS, g, 0.15) && !_A246Rules.CommitsShort(5020, 5041, g, 0.15) && !_A246Rules.CommitsShort(5019, 5041, g, 0.15) && _A246Rules.CommitsShort(5020.25, 5041, g, 0.15),
			"S commit: previous close already committed rejected; a close at or below lo rejected; just inside accepted");
		Check(!_A246Rules.CommitsShort(5035, 5050.25, g, 0.15) && _A246Rules.CommitsShort(5035, 5050, g, 0.15), "S commit: a previous close above the upper node's high is rejected; at it, accepted");
		Check(_A246Rules.CommitsLong(5022, 5019, g, 0.10) && !_A246Rules.CommitsLong(5022, 5019, g, 0.15) && !_A246Rules.CommitsLong(5024, 5019, g, 0.25), "commit depth sweep: 0.10 / 0.15 / 0.25 x |G| move the level (5022 / 5023 / 5025)");

		// ---- window (section 4 step 4; locked item 4) ----
		Check(_A246Rules.InWindow(new TimeSpan(9, 45, 0), 945, 1430) && _A246Rules.InWindow(new TimeSpan(14, 30, 0), 945, 1430), "window: 09:45 and 14:30 ET closes are inside (both inclusive)");
		Check(!_A246Rules.InWindow(new TimeSpan(9, 40, 0), 945, 1430) && !_A246Rules.InWindow(new TimeSpan(14, 35, 0), 945, 1430), "window: 09:40 and 14:35 ET closes are outside");

		foreach (int side in new[] { +1, -1 })
		{
			// ---- stop, cost floor, T1 (section 5 / 5a) ----
			double entry = side > 0 ? 5023 : 5037;
			double st = _A246Rules.StructuralStop(side, g, 4, 0.25);
			Check(Near(st, side > 0 ? 5019 : 5041), S(side) + " stop: near gap edge -/+ 0.25 x ATR5 (4) = " + st);
			Check(Near(_A246Rules.Widen(side, entry, st, 14 * Tick), st), S(side) + " floor: a 16-tick stop is wider than the 14-tick floor and stays");
			Check(Near(_A246Rules.Widen(side, entry, st, 20 * Tick), entry - side * 5), S(side) + " floor: a 20-tick floor widens the stop to 5 points from the planned entry");
			Check(Near(_A246Rules.Widen(side, entry, st, 0), st), S(side) + " floor: no cost row (floor 0) leaves the stop unchanged");
			Check(_A246Rules.StopValid(side, entry, entry - side * Tick, Tick) && !_A246Rules.StopValid(side, entry, entry, Tick) && !_A246Rules.StopValid(side, entry, entry + side * Tick, Tick),
				S(side) + " stop-beyond-entry: 1 tick on the loss side is valid; at or beyond the entry is not");
			double t1 = _A246Rules.T1(side, g, 1, Tick);
			Check(Near(t1, side > 0 ? 5039.75 : 5020.25) && Near(_A246Rules.T1(side, g, 0, Tick), side > 0 ? 5040 : 5020), S(side) + " T1: far gap edge -/+ 1 tick (" + t1 + "); offset 0 = the edge");
			Check(_A246Rules.TargetValid(side, t1 - side * Tick, t1, Tick) && !_A246Rules.TargetValid(side, t1, t1, Tick) && !_A246Rules.TargetValid(side, t1 + side * Tick, t1, Tick),
				S(side) + " no-target: T1 at least 1 tick beyond the planned entry is valid; at or behind it is not");
		}

		// ---- inputs (section 8) ----
		Check(_A246Rules.InputProblems(10, 0.15, 0.15, 0.35, 0.35, 1.0, 1.0, 0.25, 0.25, 1, 1, 0.5, 0).Count == 0, "inputs: the locked defaults are valid");
		Check(_A246Rules.InputProblems(1, 0.15, 0.15, 0.35, 0.35, 1.0, 1.0, 0.25, 0.25, 1, 1, 0.5, 0).Count == 1 && _A246Rules.InputProblems(61, 0.15, 0.15, 0.35, 0.35, 1.0, 1.0, 0.25, 0.25, 1, 1, 0.5, 0).Count == 1
			&& _A246Rules.InputProblems(2, 0.15, 0.15, 0.35, 0.35, 1.0, 1.0, 0.25, 0.25, 1, 1, 0.5, 0).Count == 0 && _A246Rules.InputProblems(60, 0.15, 0.15, 0.35, 0.35, 1.0, 1.0, 0.25, 0.25, 1, 1, 0.5, 0).Count == 0, "inputs: CompositeSessions 2..60");
		Check(_A246Rules.InputProblems(10, 0, 0.15, 0.35, 0.35, 1.0, 1.0, 0.25, 0.25, 1, 1, 0.5, 0).Count == 1 && _A246Rules.InputProblems(10, 0.15, 1.0, 0.35, 0.35, 1.0, 1.0, 0.25, 0.25, 1, 1, 0.5, 0).Count == 1
			&& _A246Rules.InputProblems(10, 0.15, 15, 0.35, 0.35, 1.0, 1.0, 0.25, 0.25, 1, 1, 0.5, 0).Count == 1, "inputs: CommitDepth in (0, 1) (a 0..100 value such as 15 is rejected)");
		Check(_A246Rules.InputProblems(10, 0.15, 0.15, 0, 0.35, 1.0, 1.0, 0.25, 0.25, 1, 1, 0.5, 0).Count == 1 && _A246Rules.InputProblems(10, 0.15, 0.15, 0.35, 35, 1.0, 1.0, 0.25, 0.25, 1, 1, 0.5, 0).Count == 1, "inputs: GapFloorFrac in (0, 1)");
		Check(_A246Rules.InputProblems(10, 0.15, 0.15, 0.35, 0.35, 0, 1.0, 0.25, 0.25, 1, 1, 0.5, 0).Count == 1 && _A246Rules.InputProblems(10, 0.15, 0.15, 0.35, 0.35, 1.0, -1, 0.25, 0.25, 1, 1, 0.5, 0).Count == 1, "inputs: GapMinAtr > 0");
		Check(_A246Rules.InputProblems(10, 0.15, 0.15, 0.35, 0.35, 1.0, 1.0, -0.1, 0.25, 1, 1, 0.5, 0).Count == 1 && _A246Rules.InputProblems(10, 0.15, 0.15, 0.35, 0.35, 1.0, 1.0, 0, 0, 1, 1, 0.5, 0).Count == 0, "inputs: StopAtr >= 0");
		Check(_A246Rules.InputProblems(10, 0.15, 0.15, 0.35, 0.35, 1.0, 1.0, 0.25, 0.25, -1, 1, 0.5, 0).Count == 1 && _A246Rules.InputProblems(10, 0.15, 0.15, 0.35, 0.35, 1.0, 1.0, 0.25, 0.25, 0, 0, 0.5, 0).Count == 0, "inputs: TargetOffsetTicks >= 0");
		Check(_A246Rules.InputProblems(10, 0.15, 0.15, 0.35, 0.35, 1.0, 1.0, 0.25, 0.25, 1, 1, 0, 0).Count == 1 && _A246Rules.InputProblems(10, 0.15, 0.15, 0.35, 0.35, 1.0, 1.0, 0.25, 0.25, 1, 1, 50, 0).Count == 1
			&& _A246Rules.InputProblems(10, 0.15, 0.15, 0.35, 0.35, 1.0, 1.0, 0.25, 0.25, 1, 1, 1.0, 0).Count == 0, "inputs: T1ScalePct in (0, 1] (50 rejected, 1 accepted)");
		Check(_A246Rules.InputProblems(10, 0.15, 0.15, 0.35, 0.35, 1.0, 1.0, 0.25, 0.25, 1, 1, 0.5, 121).Count == 1 && _A246Rules.InputProblems(10, 0.15, 0.15, 0.35, 0.35, 1.0, 1.0, 0.25, 0.25, 1, 1, 0.5, 120).Count == 0, "inputs: NewsExitMinutes 0..120");
		Check(_A246Rules.WindowProblem(945, 1430) == null, "window inputs: 945 / 1430 valid");
		Check(_A246Rules.WindowProblem(960, 1430) != null && _A246Rules.WindowProblem(945, 2400) != null && _A246Rules.WindowProblem(-5, 1430) != null, "window inputs: an invalid HHMM is a problem (StartCalc throws ArgumentException)");
		Check(_A246Rules.WindowProblem(1430, 945) != null && _A246Rules.WindowProblem(945, 945) != null, "window inputs: WindowStartHHMM must be before WindowEndHHMM");
		Check(_A246Rules.Hm(new TimeSpan(9, 5, 0)) == "09:05" && _A246Rules.Num(double.NaN) == "NaN" && _A246Rules.Num(5023.25) == "5023.25", "formatting: invariant HH:mm and numbers");
		Check(_A246Rules.MaxHoldDays == 1 && _A246Rules.AtrLength == 14, "constants: MaxHoldDays 1 (fixed, I12), ATR length 14");
	}
}
