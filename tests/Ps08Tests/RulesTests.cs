using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Spec 11 sections 4, 5, 5a: the percentile rank and narrow tier (warm-up < IbLookback), the IB history store-after-test, the acceptance
// closes, the HL pivot, the stop / target / no-target geometry, the back-inside cancel, the cost floor, EX-05 and the input validation.
static partial class Program
{
	static void Rules()
	{
		// Percentile rank: the fraction of stored widths <= w (port); 1 when empty.
		var hist = new List<double>();
		for (int i = 1; i <= 20; i++) hist.Add(i);   // widths 1..20
		Check(Near(_Ps08Rules.PercentileRank(hist, 6), 0.30), "rank: 6 of 20 widths <= 6 -> 0.30");
		Check(Near(_Ps08Rules.PercentileRank(hist, 6.6), 0.30) && Near(_Ps08Rules.PercentileRank(hist, 7), 0.35), "rank: ties count as <= (7 -> 0.35)");
		Check(Near(_Ps08Rules.PercentileRank(hist, 0.5), 0) && Near(_Ps08Rules.PercentileRank(hist, 25), 1), "rank: below all 0, above all 1");
		Check(Near(_Ps08Rules.PercentileRank(new List<double>(), 3), 1), "rank: no stored widths -> 1 (never narrow)");
		Check(_Ps08Rules.Narrow(hist, 6, 20, 0.33) && !_Ps08Rules.Narrow(hist, 7, 20, 0.33), "narrow: rank 0.30 <= 0.33 is narrow, 0.35 is not");
		Check(_Ps08Rules.Narrow(hist, 10, 20, 0.50) && !_Ps08Rules.Narrow(hist, 11, 20, 0.50), "narrow: the 0.50 sweep cell (10 -> 0.50 narrow, 11 -> 0.55 not)");
		var short19 = hist.GetRange(0, 19);
		Check(!_Ps08Rules.Narrow(short19, 1, 20, 0.33), "narrow: warm-up, 19 < IbLookback 20 stored widths never narrow");

		// IB history: test first, then store; keep the last lookback widths.
		var h = new _Ps08IbHistory();
		double rank; int stored;
		bool any = false;
		for (int i = 1; i <= 20; i++) any |= h.Evaluate(i, 20, 0.33, out rank, out stored);
		Check(!any && h.Count == 20, "history: the first 20 sessions are warm-up (no narrow), then 20 widths are stored");
		Check(h.Evaluate(2, 20, 0.33, out rank, out stored) && stored == 20 && Near(rank, 0.10) && h.Count == 20, "history: width 2 tested against 1..20 (rank 0.10, narrow) before it is stored; still 20 kept");
		Check(!h.Evaluate(19, 20, 0.33, out rank, out stored) && Near(rank, (double)19 / 20), "history: the oldest width (1) dropped out after the store (19 ranks 0.95 among 2..20, 2)");
		var h3 = new _Ps08IbHistory();
		h3.Evaluate(5, 3, 0.33, out rank, out stored); h3.Evaluate(6, 3, 0.33, out rank, out stored); h3.Evaluate(7, 3, 0.33, out rank, out stored);
		Check(h3.Evaluate(4, 3, 0.33, out rank, out stored) && stored == 3 && Near(rank, 0) && h3.Count == 3, "history: IbLookback 3 keeps 3 widths; 4 below 5,6,7 is narrow");
		h3.Clear();
		Check(h3.Count == 0, "history: Clear empties it (StartCalc)");

		// Acceptance: strictly beyond the IB edge +/- delta (1 tick).
		double dl = _Ps08Rules.Delta(1, Tick);
		Check(Near(dl, 0.25) && Near(_Ps08Rules.Delta(-3, Tick), 0), "delta: DeltaTicks x tick (negative acts as 0)");
		Check(_Ps08Rules.Beyond(+1, 5000.5, 5000, 4990, dl) && !_Ps08Rules.Beyond(+1, 5000.25, 5000, 4990, dl), "L beyond: close > IBH + 1 tick (IBH + 1 tick itself does not count)");
		Check(_Ps08Rules.Beyond(-1, 4989.5, 5000, 4990, dl) && !_Ps08Rules.Beyond(-1, 4989.75, 5000, 4990, dl), "S beyond: close < IBL - 1 tick");
		Check(_Ps08Rules.NextRun(1, true) == 2 && _Ps08Rules.NextRun(3, false) == 0, "runs: extend on a qualifying close, reset otherwise");

		foreach (int side in new[] { +1, -1 })
		{
			const double IBH = 5000, IBL = 4990, IB = 10;
			double edge = side > 0 ? IBH : IBL;
			// Stop 0.25 x IB back inside; target 1.0 x IB beyond.
			double stop = _Ps08Rules.InsideStop(side, IBH, IBL, 0.25, IB), tgt = _Ps08Rules.IbTarget(side, IBH, IBL, 1.0, IB);
			Check(Near(stop, edge - side * 2.5), S(side) + " stop: edge -/+ 0.25 x IB (" + stop + ")");
			Check(Near(tgt, edge + side * 10), S(side) + " target: edge +/- 1.0 x IB (" + tgt + ")");
			double entry = edge + side * 1.0;
			Check(_Ps08Rules.TargetAhead(side, entry, tgt, Tick), S(side) + " target ahead of a normal entry");
			Check(_Ps08Rules.TargetAhead(side, tgt - side * Tick, tgt, Tick) && !_Ps08Rules.TargetAhead(side, tgt - side * Tick / 2, tgt, Tick) && !_Ps08Rules.TargetAhead(side, tgt, tgt, Tick) && !_Ps08Rules.TargetAhead(side, tgt + side, tgt, Tick),
				S(side) + " no-target: the target must be at least 1 tick beyond the planned entry (exactly 1 tick passes; at or behind skips)");
			Check(!_Ps08Rules.TargetAhead(side, entry, double.NaN, Tick), S(side) + " no-target: a NaN target never passes");
			// Cost floor (14 ticks = 3.5 points) widens a short stop; a wide stop is unchanged; 0 floor (no cost row) leaves it unchanged.
			double close = edge + side * 0.5;   // stop 3.0 points away
			Check(Near(_Ps08Rules.Widen(side, close, stop, 14 * Tick), close - side * 3.5), S(side) + " floor: a 3-point stop widens to 14 ticks");
			Check(Near(_Ps08Rules.Widen(side, entry + side * 5, stop, 14 * Tick), stop), S(side) + " floor: a wider stop is unchanged");
			Check(Near(_Ps08Rules.Widen(side, close, stop, 0), stop), S(side) + " floor: no cost row (0) leaves the stop unchanged");
			Check(_Ps08Rules.StopValid(side, entry, stop) && !_Ps08Rules.StopValid(side, stop, entry) && !_Ps08Rules.StopValid(side, entry, double.NaN), S(side) + " stop on the loss side only");
			// Back-inside cancel: long close <= IBH, short close >= IBL.
			Check(_Ps08Rules.BackInside(side, edge, IBH, IBL) && _Ps08Rules.BackInside(side, edge - side * Tick, IBH, IBL) && !_Ps08Rules.BackInside(side, edge + side * Tick, IBH, IBL), S(side) + " back-inside: a 5m close at or inside the edge (<= / >=) cancels");
			// HL pivot: label HL low strictly above IBH (short: LH high strictly below IBL), confirmed after the acceptance.
			DateTime acc = new DateTime(2024, 6, 3, 11, 0, 0), after = acc.AddMinutes(10);
			EPs08PivotLabel want = side > 0 ? EPs08PivotLabel.HL : EPs08PivotLabel.LH, other = side > 0 ? EPs08PivotLabel.LH : EPs08PivotLabel.HL;
			bool isHigh = side < 0;
			Check(_Ps08Rules.HlPivot(side, isHigh, want, edge + side * 1, IBH, IBL, after, acc), S(side) + " HL entry: the first " + want + " beyond the IB after the acceptance qualifies");
			Check(!_Ps08Rules.HlPivot(side, isHigh, want, edge, IBH, IBL, after, acc) && !_Ps08Rules.HlPivot(side, isHigh, want, edge - side * 1, IBH, IBL, after, acc), S(side) + " HL entry: a pivot at or inside the IB edge does not qualify");
			Check(!_Ps08Rules.HlPivot(side, isHigh, other, edge + side * 1, IBH, IBL, after, acc) && !_Ps08Rules.HlPivot(side, isHigh, EPs08PivotLabel.Other, edge + side * 1, IBH, IBL, after, acc), S(side) + " HL entry: the wrong label does not qualify");
			Check(!_Ps08Rules.HlPivot(side, !isHigh, want, edge + side * 1, IBH, IBL, after, acc), S(side) + " HL entry: the wrong pivot kind (high vs low) does not qualify");
			Check(!_Ps08Rules.HlPivot(side, isHigh, want, edge + side * 1, IBH, IBL, acc, acc) && !_Ps08Rules.HlPivot(side, isHigh, want, edge + side * 1, IBH, IBL, acc.AddMinutes(-5), acc), S(side) + " HL entry: a pivot confirmed on or before the acceptance bar does not qualify");
			Check(Near(_Ps08Rules.StopTrigger(side, 5003, 5001, Tick), side > 0 ? 5003.25 : 5000.75), S(side) + " HL trigger: 1 tick beyond the confirming 5-minute bar");
			// EX-05.
			DateTime fill = new DateTime(2024, 6, 3, 11, 5, 0);
			Check(_Ps08Rules.Ex05Pivot(side, side > 0, want, fill.AddMinutes(5), fill) && !_Ps08Rules.Ex05Pivot(side, side > 0, want, fill, fill) && !_Ps08Rules.Ex05Pivot(side, side < 0, want, fill.AddMinutes(5), fill) && !_Ps08Rules.Ex05Pivot(side, side > 0, other, fill.AddMinutes(5), fill),
				S(side) + " EX-05: only an HL low (short: LH high) whose extreme is after the fill bar moves the trail");
			double lo, hi; _Ps08Rules.Ex05Level(side, 5004, out lo, out hi);
			Check(side > 0 ? Near(lo, 5004) && double.IsPositiveInfinity(hi) : Near(hi, 5004) && double.IsNegativeInfinity(lo), S(side) + " EX-05: the raw pivot price (no extra tick), the other side at infinity");
		}

		// Input validation (StartCalc Error + no trades).
		Check(_Ps08Rules.InputProblems(0.33, 20, 2, 2, 1, 1, 0.25, 0.25, 1.0, 1.0, 2, 2, 0).Count == 0, "inputs: the defaults are valid");
		Check(_Ps08Rules.InputProblems(0, 1, 1, 1, 0, 0, 0, 0, 0.01, 0.01, 1, 1, 120).Count == 0 && _Ps08Rules.InputProblems(1, 1, 1, 1, 0, 0, 0, 0, 0.01, 0.01, 1, 1, 0).Count == 0, "inputs: the range edges are valid (IbTierPct 0 and 1, NewsExitMinutes 120)");
		Check(_Ps08Rules.InputProblems(33, 20, 2, 2, 1, 1, 0.25, 0.25, 1.0, 1.0, 2, 2, 0).Count == 1 && _Ps08Rules.InputProblems(-0.1, 20, 2, 2, 1, 1, 0.25, 0.25, 1.0, 1.0, 2, 2, 0).Count == 1, "inputs: IbTierPct outside 0..1 (e.g. 33 as a percent) is invalid");
		Check(_Ps08Rules.InputProblems(0.33, 0, 0, 2, -1, 1, -0.1, 0.25, 0, 1.0, 0, 2, 121).Count == 7, "inputs: IbLookback, closes, delta, stop, target, valid bars and NewsExitMinutes each report");
		Check(_Ps08Rules.InputProblems(double.NaN, 20, 2, 2, 1, 1, double.NaN, 0.25, double.NaN, 1.0, 2, 2, 0).Count == 3, "inputs: NaN values are invalid");
	}
}
