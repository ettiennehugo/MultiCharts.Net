using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// The pure rules (spec 12 sections 2-5a, 8): the RTH window, the decision bar, the 30-minute bucket edges, true range and Wilder ATR30, D, the
// long / short rules at the threshold, the stop and cost floor, the VWAP-cross exit and the input checks.
static partial class Program
{
	static void Rules()
	{
		// RTH window (I2): ET close time in (09:30, 16:00]; the bar stamped 09:30 (09:29-09:30) is outside.
		Check(!_A212Rules.InRth(Et(9, 30)) && _A212Rules.InRth(Et(9, 31)) && _A212Rules.InRth(Et(16, 0)) && !_A212Rules.InRth(Et(16, 1)) && !_A212Rules.InRth(Et(3, 0)), "RTH window (09:30, 16:00] ET excludes the bar stamped 09:30");
		Check(_A212Rules.InTwap(Et(11, 0), false) && !_A212Rules.InTwap(Et(11, 1), true) && !_A212Rules.InTwap(Et(9, 30), false), "sTWAP window: RTH and not yet decided");

		// Decision bar (N5): first closed bar at or after DecisionHHMM, not after 16:00 ET.
		Check(!_A212Rules.DecideNow(Et(10, 59), 1100) && _A212Rules.DecideNow(Et(11, 0), 1100) && _A212Rules.DecideNow(Et(11, 3), 1100) && !_A212Rules.DecideNow(Et(16, 1), 1100) && !_A212Rules.DecideNow(Et(18, 30), 1100), "decision: at or after 11:00 ET, not after 16:00 ET");

		// Bucket edges (I1): keyed on ET close time - 1 minute; the bar stamped 11:00 closes the 10:30 bucket, 11:01 opens the 11:00 bucket.
		Check(_A212Rules.BucketKey(At(3, 11, 0)) == At(3, 10, 30) && _A212Rules.BucketKey(At(3, 10, 31)) == At(3, 10, 30) && _A212Rules.BucketKey(At(3, 11, 1)) == At(3, 11, 0) && _A212Rules.BucketKey(At(3, 9, 31)) == At(3, 9, 30), "bucket key: close time - 1 minute floored to 30 minutes ((10:30, 11:00] -> 10:30)");
		Check(_A212Rules.BucketEnd(At(3, 11, 0)) && _A212Rules.BucketEnd(At(3, 10, 30)) && !_A212Rules.BucketEnd(At(3, 10, 59)) && !_A212Rules.BucketEnd(At(3, 11, 1)) && !_A212Rules.BucketEnd(new DateTime(2024, 6, 3, 11, 0, 30)), "bucket end: ET close time on :00 / :30 exactly");

		// True range and Wilder ATR30 (locked item 3).
		Check(Near(_A212Rules.TrueRange(10, 8, double.NaN), 2) && Near(_A212Rules.TrueRange(10, 8, 6), 4) && Near(_A212Rules.TrueRange(10, 8, 13), 5) && Near(_A212Rules.TrueRange(10, 8, 9), 2), "true range uses the previous bucket close");
		Check(Near(_A212Rules.Wilder(double.NaN, 1, 3, 14), 3) && Near(_A212Rules.Wilder(3, 2, 17, 14), (3 * 13 + 17) / 14.0) && Near(_A212Rules.Wilder(4, 5, 8, 1), 8), "Wilder: first bucket seeds with its TR, then (ATR x (n - 1) + TR) / n");

		// D formula.
		Check(Near(_A212Rules.Divergence(5010, 5008, 4), 0.5) && Near(_A212Rules.Divergence(5006, 5008, 4), -0.5) && double.IsNaN(_A212Rules.Divergence(5010, 5008, 0)) && double.IsNaN(_A212Rules.Divergence(double.NaN, 5008, 4)) && double.IsNaN(_A212Rules.Divergence(5010, double.NaN, 4)), "D = (sVWAP - sTWAP) / ATR30; NaN on a missing input or ATR30 <= 0");

		// Long and short rules at the threshold (strict > / <) and the close-vs-sVWAP rule.
		Check(_A212Rules.SideOf(0.26, 5011, 5010, 0.25, 0.25) == 1 && _A212Rules.SideOf(0.25, 5011, 5010, 0.25, 0.25) == 0 && _A212Rules.SideOf(0.26, 5010, 5010, 0.25, 0.25) == 0 && _A212Rules.SideOf(0.6, 5009, 5010, 0.25, 0.25) == 0, "L rule: D > DeltaMinLong (strict) and close > sVWAP (strict)");
		Check(_A212Rules.SideOf(-0.26, 5009, 5010, 0.25, 0.25) == -1 && _A212Rules.SideOf(-0.25, 5009, 5010, 0.25, 0.25) == 0 && _A212Rules.SideOf(-0.26, 5010, 5010, 0.25, 0.25) == 0 && _A212Rules.SideOf(-0.6, 5011, 5010, 0.25, 0.25) == 0, "S rule: D < -DeltaMinShort (strict) and close < sVWAP (strict)");
		Check(_A212Rules.SideOf(0.4, 5011, 5010, 0.5, 0.25) == 0 && _A212Rules.SideOf(-0.4, 5009, 5010, 0.25, 0.5) == 0 && _A212Rules.SideOf(0.51, 5011, 5010, 0.5, 0.5) == 1 && _A212Rules.SideOf(double.NaN, 5011, 5010, 0.25, 0.25) == 0, "sweep 0.5: the Long / Short thresholds are read separately; NaN D never trades");

		// Stop 1 x ATR30 and the cost floor.
		foreach (int side in new[] { +1, -1 })
		{
			double close = 5000, atr = 4;
			double st = _A212Rules.AtrStop(side, close, atr, 1.0);
			Check(Near(st, close - side * 4) && _A212Rules.StopValid(side, close, st), S(side) + " stop = close -/+ 1 x ATR30 (" + st + ")");
			Check(Near(_A212Rules.Widen(side, close, st, 14 * Tick), close - side * 4), S(side) + " cost floor 3.5 points leaves a 4-point stop");
			double tight = _A212Rules.AtrStop(side, close, 2, 1.0);
			Check(Near(_A212Rules.Widen(side, close, tight, 14 * Tick), close - side * 3.5), S(side) + " cost floor widens a 2-point stop to 14 ticks (3.5)");
			Check(Near(_A212Rules.Widen(side, close, tight, 0), tight), S(side) + " no cost row (floor 0) leaves the stop unchanged");
			Check(!_A212Rules.StopValid(side, close, close) && !_A212Rules.StopValid(side, close, close + side), S(side) + " a stop on the wrong side is rejected");
			Check(Near(_A212Rules.AtrStop(side, close, atr, 1.5), close - side * 6), S(side) + " StopAtr multiple scales the distance");
		}

		// VWAP-cross exit both sides, only on bucket-ending bars.
		Check(_A212Rules.VwapCrossDue(1, 4999, 5000, true) && !_A212Rules.VwapCrossDue(1, 4999, 5000, false) && !_A212Rules.VwapCrossDue(1, 5000, 5000, true) && !_A212Rules.VwapCrossDue(1, 5001, 5000, true), "L VWAP-cross: bucket-ending close < sVWAP (strict) only");
		Check(_A212Rules.VwapCrossDue(-1, 5001, 5000, true) && !_A212Rules.VwapCrossDue(-1, 5001, 5000, false) && !_A212Rules.VwapCrossDue(-1, 5000, 5000, true) && !_A212Rules.VwapCrossDue(-1, 4999, 5000, true), "S VWAP-cross: bucket-ending close > sVWAP (strict) only");
		Check(!_A212Rules.VwapCrossDue(1, 4999, double.NaN, true) && !_A212Rules.VwapCrossDue(0, 4999, 5000, true), "VWAP-cross: no exit on an unknown sVWAP or when flat");
		Check(_A212Rules.ExitLabel("INVALIDATE") == "VWAP-CROSS" && _A212Rules.ExitLabel("STOP") == "STOP" && _A212Rules.ExitLabel("FLATBY") == "FLATBY", "EXIT label: INVALIDATE -> VWAP-CROSS, others kept");

		// Warm-up (N5).
		string wd;
		Check(_A212Rules.Warm(14, 14, 3, 90, 5000, out wd) && wd == null, "warm: 14 buckets, ATR30 > 0, window bars, sVWAP known");
		Check(!_A212Rules.Warm(13, 14, 3, 90, 5000, out wd) && wd.Contains("atrCount(13)"), "warmup: 13 of 14 buckets (" + wd + ")");
		Check(!_A212Rules.Warm(14, 14, 0, 90, 5000, out wd) && !_A212Rules.Warm(14, 14, 3, 0, 5000, out wd) && !_A212Rules.Warm(14, 14, 3, 90, double.NaN, out wd) && !_A212Rules.Warm(14, 14, double.NaN, 90, 5000, out wd), "warmup: ATR30 0 / NaN, no window bars or sVWAP NaN");

		// Inputs.
		Check(_A212Rules.InputProblems(1100, 0.25, 0.25, 1.0, 1.0, 14, 0, 25).Count == 0, "inputs: the spec defaults are valid");
		Check(_A212Rules.InputProblems(930, 0.25, 0.25, 1.0, 1.0, 14, 0, 25).Count == 1 && _A212Rules.InputProblems(1530, 0.25, 0.25, 1.0, 1.0, 14, 0, 25).Count == 1 && _A212Rules.InputProblems(1061, 0.25, 0.25, 1.0, 1.0, 14, 0, 25).Count == 1 && _A212Rules.InputProblems(931, 0.25, 0.25, 1.0, 1.0, 14, 0, 25).Count == 0 && _A212Rules.InputProblems(1529, 0.25, 0.25, 1.0, 1.0, 14, 0, 25).Count == 0, "inputs: DecisionHHMM valid HHMM in (0930, 1530)");
		Check(_A212Rules.InputProblems(1100, 0, 0.25, 1.0, 1.0, 14, 0, 25).Count == 1 && _A212Rules.InputProblems(1100, 0.25, -1, 1.0, 1.0, 14, 0, 25).Count == 1 && _A212Rules.InputProblems(1100, 0.25, 0.25, 0, 1.0, 14, 0, 25).Count == 1 && _A212Rules.InputProblems(1100, 0.25, 0.25, 1.0, double.NaN, 14, 0, 25).Count == 1, "inputs: DeltaMin / StopAtr pairs must be > 0");
		Check(_A212Rules.InputProblems(1100, 0.25, 0.25, 1.0, 1.0, 0, 0, 25).Count == 1 && _A212Rules.InputProblems(1100, 0.25, 0.25, 1.0, 1.0, 14, 121, 25).Count == 1 && _A212Rules.InputProblems(1100, 0.25, 0.25, 1.0, 1.0, 14, -1, 25).Count == 1 && _A212Rules.InputProblems(1100, 0.25, 0.25, 1.0, 1.0, 14, 120, -1).Count == 1, "inputs: AtrLength >= 1, NewsExitMinutes 0..120, NoEntryMinutesBeforeFlat >= 0");
	}
}
