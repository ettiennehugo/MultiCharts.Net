using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Spec 23 sections 3, 4 steps 1-8, 5, 5a, 8: the pure _A213Rules (AVWAP window, open bar, gap filter, Hold / Fail predicates, stops, targets,
// the cost floor, the AvwapTrail 1 R from the fill, Side, pair keying, input validation). Gap up and gap down separately.
static partial class Program
{
	static void Rules()
	{
		// AVWAP window (section 3, Batch 6 B1): ET close in (09:30, 16:00]; the 09:30 bar never counts.
		Check(!_A213Rules.AvwapBar(T(9, 30)) && _A213Rules.AvwapBar(T(9, 31)) && _A213Rules.AvwapBar(T(16, 0)) && !_A213Rules.AvwapBar(T(16, 1)) && !_A213Rules.AvwapBar(T(4, 0)), "AVWAP window: (09:30, 16:00], the 09:30 bar excluded, 16:00 included");
		// Day open (section 4 step 1): first RTH value bar with ET close strictly after 09:30 and rthOpen > 0.
		Check(!_A213Rules.OpenBar(true, T(9, 30), 5000) && _A213Rules.OpenBar(true, T(9, 31), 5000) && !_A213Rules.OpenBar(true, T(9, 31), 0) && !_A213Rules.OpenBar(false, T(9, 31), 5000), "open bar: the 09:31 bar with rthOpen > 0; never the 09:30 bar, never rthOpen 0, never a non-RTH bar");
		Check(Near(_A213Rules.Typical(12, 6, 9), 9) && Near(_A213Rules.Weight(0), 1) && Near(_A213Rules.Weight(250), 250), "AVWAP: typical (H+L+C)/3, v = max(1, Volume)");
		Check(_A213Rules.OpeningBlock(T(9, 44)) && !_A213Rules.OpeningBlock(T(9, 45)), "opening block: before 09:45 blocked, 09:45 itself open (B4)");

		// Gap filter (section 4 step 2 / 5a, locked item 1). Prior VA [4980, 5000], ATR20d 40 -> 0.5 x ATR20d = 20.
		int gs; double gap;
		Check(_A213Rules.GapKey(true, false, 40, 5025, 5000, 5000, 4980, 0.5, 0.5, out gs, out gap) == null && gs == +1 && Near(gap, 25), "gap up: open 5025 > VAH 5000, gap +25 >= 20: tradable gapSide +1");
		Check(_A213Rules.GapKey(true, false, 40, 5020, 5000, 5000, 4980, 0.5, 0.5, out gs, out gap) == null && gs == +1, "gap up: |gap| exactly 0.5 x ATR20d (20) is tradable (>=)");
		Check(_A213Rules.GapKey(true, false, 40, 5019.75, 5000, 5000, 4980, 0.5, 0.5, out gs, out gap) == "no-gap" && gs == 0, "gap up: |gap| 19.75 < 20: no-gap");
		Check(_A213Rules.GapKey(true, false, 40, 5000, 4970, 5000, 4980, 0.5, 0.5, out gs, out gap) == "open-inside-value", "open exactly at VAH is not strictly outside: open-inside-value");
		Check(_A213Rules.GapKey(true, false, 40, 4990, 4950, 5000, 4980, 0.5, 0.5, out gs, out gap) == "open-inside-value", "open inside the prior VA: open-inside-value");
		Check(_A213Rules.GapKey(true, false, 40, 5010, 5040, 5000, 4980, 0.5, 0.5, out gs, out gap) == "gap-against-value", "open above VAH with a negative gap: gap-against-value");
		Check(_A213Rules.GapKey(true, false, 40, 5010, 5010, 5000, 4980, 0.5, 0.5, out gs, out gap) == "gap-against-value", "open above VAH with a zero gap: gap-against-value");
		Check(_A213Rules.GapKey(true, false, 40, 4970, 4940, 5000, 4980, 0.5, 0.5, out gs, out gap) == "gap-against-value", "gap-down mirror: open below VAL with a positive gap: gap-against-value");
		Check(_A213Rules.GapKey(true, false, 40, 4955, 4980, 5000, 4980, 0.5, 0.5, out gs, out gap) == null && gs == -1 && Near(gap, -25), "gap down: open 4955 < VAL 4980, gap -25: tradable gapSide -1");
		Check(_A213Rules.GapKey(true, false, 40, 4975, 4990, 5000, 4980, 0.5, 0.5, out gs, out gap) == "no-gap", "gap down: |gap| 15 < 20: no-gap");
		// Pair keying (I7): a gap up reads GapMinAtrLong, a gap down GapMinAtrShort.
		Check(_A213Rules.GapKey(true, false, 40, 5025, 5000, 5000, 4980, 0.5, 5.0, out gs, out gap) == null && _A213Rules.GapKey(true, false, 40, 5025, 5000, 5000, 4980, 5.0, 0.5, out gs, out gap) == "no-gap", "pair keying: a gap up reads GapMinAtrLong only");
		Check(_A213Rules.GapKey(true, false, 40, 4955, 4980, 5000, 4980, 5.0, 0.5, out gs, out gap) == null && _A213Rules.GapKey(true, false, 40, 4955, 4980, 5000, 4980, 0.5, 5.0, out gs, out gap) == "no-gap", "pair keying: a gap down reads GapMinAtrShort only (Fail on a gap down is long but still reads the Short pair)");
		// warmup / roll.
		Check(_A213Rules.GapKey(false, false, 40, 5025, 5000, 5000, 4980, 0.5, 0.5, out gs, out gap) == "warmup", "warmup: no prior RTH profile");
		Check(_A213Rules.GapKey(true, false, double.NaN, 5025, 5000, 5000, 4980, 0.5, 0.5, out gs, out gap) == "warmup" && _A213Rules.GapKey(true, false, 0, 5025, 5000, 5000, 4980, 0.5, 0.5, out gs, out gap) == "warmup", "warmup: ATR20d NaN or 0");
		Check(_A213Rules.GapKey(true, false, 40, 0, 5000, 5000, 4980, 0.5, 0.5, out gs, out gap) == "warmup" && _A213Rules.GapKey(true, false, 40, 5025, 0, 5000, 4980, 0.5, 0.5, out gs, out gap) == "warmup", "warmup: rthOpen or prior close not > 0");
		Check(_A213Rules.GapKey(true, true, 40, 5025, 5000, 5000, 4980, 0.5, 0.5, out gs, out gap) == "prior-crosses-roll", "prior-crosses-roll: the prior profile spans a splice");
		// Post-holiday (section 7): the carried-forward prior close is just an input; the rule is unchanged.
		Check(_A213Rules.GapKey(true, false, 40, 5030, 5005, 5000, 4980, 0.5, 0.5, out gs, out gap) == null && Near(gap, 25), "post-holiday: the carried-forward prior close gives the gap (25)");

		// Through AVWAP_open (strict; equality is not through).
		Check(_A213Rules.Through(+1, 4999.75, 5000) && !_A213Rules.Through(+1, 5000, 5000) && !_A213Rules.Through(+1, 5001, 5000), "gap up: a close below AVWAP_open is through; equality is not");
		Check(_A213Rules.Through(-1, 5000.25, 5000) && !_A213Rules.Through(-1, 5000, 5000) && !_A213Rules.Through(+1, 4000, double.NaN), "gap down: a close above AVWAP_open is through; equality is not; NaN AVWAP never");
		// Pullback (locked item 3): within PullbackAtr x ATR5, may dip through.
		Check(_A213Rules.Pullback(+1, 5010, 5001, 5000, 0.10, 10) && !_A213Rules.Pullback(+1, 5010, 5001.25, 5000, 0.10, 10) && _A213Rules.Pullback(+1, 5010, 4995, 5000, 0.10, 10), "gap up pullback: Low <= AVWAP + 1.0 arms (5001 yes, 5001.25 no, below AVWAP yes)");
		Check(_A213Rules.Pullback(-1, 4999, 4990, 5000, 0.10, 10) && !_A213Rules.Pullback(-1, 4998.75, 4990, 5000, 0.10, 10) && !_A213Rules.Pullback(+1, 5010, 4990, 5000, 0.10, double.NaN), "gap down pullback: High >= AVWAP - 1.0 arms; NaN ATR5 never arms");
		Check(_A213Rules.HoldTrigger(+1, 5003.25, 5003, 4998) && !_A213Rules.HoldTrigger(+1, 5003, 5003, 4998) && _A213Rules.HoldTrigger(-1, 4997.75, 5003, 4998) && !_A213Rules.HoldTrigger(-1, 4998, 5003, 4998), "Hold trigger: Close > High[1] (gap up), Close < Low[1] (gap down), strict");
		Check(Near(_A213Rules.HoldStop(+1, 5000, 0.30, 10), 4997) && Near(_A213Rules.HoldStop(-1, 5000, 0.30, 10), 5003), "Hold stop: AVWAP -/+ 0.30 x ATR5");
		Check(_A213Rules.StopBeyondEntry(+1, 4996, 4997) && _A213Rules.StopBeyondEntry(+1, 4997, 4997) && !_A213Rules.StopBeyondEntry(+1, 4998, 4997), "Hold long: stop at or above the signal close is stop-beyond-entry (I8)");
		Check(_A213Rules.StopBeyondEntry(-1, 5003, 5003) && !_A213Rules.StopBeyondEntry(-1, 5002, 5003) && _A213Rules.StopBeyondEntry(+1, 5000, double.NaN), "Hold short: stop at or below the close is stop-beyond-entry; NaN stop too");
		Check(_A213Rules.FailTrigger(+1, 4994.75, 4995) && !_A213Rules.FailTrigger(+1, 4995, 4995) && _A213Rules.FailTrigger(-1, 5005.25, 5005) && !_A213Rules.FailTrigger(-1, 5005, 5005), "Fail trigger: strict close beyond the second bar's low (gap up) / high (gap down)");
		Check(Near(_A213Rules.FailStop(+1, 5008, Tick), 5008.25) && Near(_A213Rules.FailStop(-1, 4992, Tick), 4991.75), "Fail stop: extreme + 1 tick (gap up), - 1 tick (gap down)");
		// Fail target (locked item 6).
		string src;
		Check(Near(_A213Rules.FailTarget(-1, 4995, 4990, 4970, 4985, Tick, out src), 4990) && src == "priorVah", "Fail gap up (short): prior VAH 4990 below the 4995 entry is the target");
		Check(Near(_A213Rules.FailTarget(-1, 4995, 4994.75, 4970, 4985, Tick, out src), 4994.75) && src == "priorVah", "Fail target: VAH exactly 1 tick ahead counts");
		Check(Near(_A213Rules.FailTarget(-1, 4995, 4996, 4970, 4985, Tick, out src), 4985) && src == "priorClose", "Fail target: VAH not ahead -> the prior RTH close");
		Check(double.IsNaN(_A213Rules.FailTarget(-1, 4995, 4996, 4970, 4995, Tick, out src)) && src == null, "Fail target: neither ahead -> NaN (no-target)");
		Check(Near(_A213Rules.FailTarget(+1, 5005, 5030, 5010, 5020, Tick, out src), 5010) && src == "priorVal", "Fail gap down (long): prior VAL above the entry is the target");
		Check(Near(_A213Rules.FailTarget(+1, 5005, 5030, 5004, 5020, Tick, out src), 5020) && src == "priorClose" && double.IsNaN(_A213Rules.FailTarget(+1, 5005, 5030, 5004, 5005.0, Tick, out src)), "Fail gap down: VAL behind -> prior close; neither -> no-target");
		// Cost floor (no-cost row = 0: unchanged).
		Check(Near(_A213Rules.Widen(+1, 5000, 4999, 14 * Tick), 4996.5) && Near(_A213Rules.Widen(-1, 5000, 5001, 14 * Tick), 5003.5) && Near(_A213Rules.Widen(+1, 5000, 4990, 14 * Tick), 4990) && Near(_A213Rules.Widen(+1, 5000, 4999, 0), 4999), "cost floor: a short stop widens to 14 ticks; a wide stop and the no-cost-row floor 0 leave it");
		Check(_A213Rules.StopValid(+1, 5000, 4999) && !_A213Rules.StopValid(+1, 5000, 5000) && _A213Rules.StopValid(-1, 5000, 5001) && !_A213Rules.StopValid(-1, 5000, double.NaN), "stop validity on the loss side");
		Check(Near(_A213Rules.TrueRange(10, 8, 7), 3) && Near(_A213Rules.TrueRange(10, 8, 11), 3) && Near(_A213Rules.TrueRange(10, 8, 9), 2), "true range uses the prior close");
		// AvwapTrail 1 R from the FILL (I8): planned entry 5000, frozen stop 4996, fill 5001 -> 1 R = 5, reached at 5006, not at 5004 (the planned-entry R).
		Check(Near(_A213Rules.OneR(5001, 4996), 5) && !_A213Rules.OneRReached(+1, 5001, 4996, 5005.75) && _A213Rules.OneRReached(+1, 5001, 4996, 5006), "AvwapTrail long: 1 R measured from the fill (5001) to the frozen stop: +1 R at 5006, not at 5004/5005.75");
		Check(_A213Rules.OneRReached(-1, 4999, 5004, 4994) && !_A213Rules.OneRReached(-1, 4999, 5004, 4994.25) && !_A213Rules.OneRReached(+1, 5000, 5000, 6000), "AvwapTrail short: +1 R from the fill at 4994; a zero R never reaches");
		Check(_A213Rules.TrailExit(+1, 4999.75, 5000) && !_A213Rules.TrailExit(+1, 5000, 5000) && _A213Rules.TrailExit(-1, 5000.25, 5000) && !_A213Rules.TrailExit(-1, 4999, 5000), "AvwapTrail close through AVWAP_open against the trade (strict)");
		// Side filters the trade direction; branch trade sides.
		Check(_A213Rules.SideAllows(EA213SideRule.Both, +1) && _A213Rules.SideAllows(EA213SideRule.Both, -1) && _A213Rules.SideAllows(EA213SideRule.LongOnly, +1) && !_A213Rules.SideAllows(EA213SideRule.LongOnly, -1) && _A213Rules.SideAllows(EA213SideRule.ShortOnly, -1) && !_A213Rules.SideAllows(EA213SideRule.ShortOnly, +1), "Side: Both / LongOnly / ShortOnly on the trade direction");
		Check(_A213Rules.TradeSide(EA213BranchRule.Hold, +1) == +1 && _A213Rules.TradeSide(EA213BranchRule.Fail, +1) == -1 && _A213Rules.TradeSide(EA213BranchRule.Hold, -1) == -1 && _A213Rules.TradeSide(EA213BranchRule.Fail, -1) == +1, "trade side: Hold with the gap, Fail against it");
		// Inputs (section 8.1, N4).
		Check(_A213Rules.HhmmProblem(1015, 1030) == null && _A213Rules.HhmmProblem(931, 1554) == null, "HHMM: defaults and the range edges 09:31 / 15:54 are valid");
		Check(_A213Rules.HhmmProblem(930, 1030) != null && _A213Rules.HhmmProblem(1060, 1030) != null && _A213Rules.HhmmProblem(1015, 1555) != null && _A213Rules.HhmmProblem(1015, -5) != null && _A213Rules.HhmmProblem(2400, 1030) != null, "HHMM: 09:30, minute 60, 15:55, negative and 24:00 are rejected (StartCalc ArgumentException)");
		Check(_A213Rules.HhmmProblem(1015, 1030) == null && _A213Rules.HhmmProblem(1015, 1061).StartsWith("FailDeadlineHHMM", StringComparison.Ordinal) && _A213Rules.HhmmProblem(900, 1030).StartsWith("HoldCheckHHMM", StringComparison.Ordinal), "HHMM: the message names the bad input");
		Check(_A213Rules.InputProblems(0.5, 0.5, 0.1, 0.1, 0.3, 0.3, 0).Count == 0 && _A213Rules.InputProblems(0, 0, 0, 0, 0.3, 0.3, 120).Count == 0, "inputs: defaults and the 0 / 120 edges are valid");
		Check(_A213Rules.InputProblems(-0.1, 0.5, 0.1, 0.1, 0.3, 0.3, 0).Count == 1 && _A213Rules.InputProblems(0.5, 0.5, 0.1, -1, 0.3, 0.3, 0).Count == 1 && _A213Rules.InputProblems(0.5, 0.5, 0.1, 0.1, 0, 0.3, 0).Count == 1
			&& _A213Rules.InputProblems(0.5, 0.5, 0.1, 0.1, 0.3, 0.3, 121).Count == 1 && _A213Rules.InputProblems(double.NaN, 0.5, 0.1, 0.1, 0.3, double.NaN, -1).Count == 3, "inputs: negative gap / pullback, non-positive stop, news outside 0..120, NaN are each an Error");
		Check(_A213Rules.Num(double.NaN) == "NaN" && _A213Rules.Num(1.25) == "1.25" && _A213Rules.Hhmm(T(9, 45)) == "09:45", "formatting: Num and the colon-escaped HH:mm");
	}
}
