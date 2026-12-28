using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Pure rules: RTH tests by ET close, the balance filter, the roll-splice test, the inside test, the stop with the ATR cap and the cost floor,
// T1 / final target plans (G8), the attempt rule and input validation.
static partial class Program
{
	static void Rules()
	{
		// RTH by ET close (section 2).
		Check(!_A230Rules.IsRthClose(T(9, 30), End16) && _A230Rules.IsRthClose(T(9, 31), End16) && _A230Rules.IsRthClose(T(16, 0), End16) && !_A230Rules.IsRthClose(T(16, 1), End16), "RTH Data1 bar: ET close in (09:30, 16:00]");
		Check(!_A230Rules.IsRthClose(T(13, 1), T(13, 0)) && _A230Rules.IsRthClose(T(13, 0), T(13, 0)), "RTH end moves to an early close");
		Check(!_A230Rules.IsRthFive(T(9, 30), End16) && _A230Rules.IsRthFive(T(9, 35), End16) && !_A230Rules.IsRthFive(T(16, 5), End16), "5-minute bar spanning 09:30 not counted; 09:35 counted");
		Check(_A230Rules.IsSampleBoundary(T(9, 35), End16) && !_A230Rules.IsSampleBoundary(T(9, 30), End16) && !_A230Rules.IsSampleBoundary(T(9, 36), End16) && !_A230Rules.IsSampleBoundary(T(16, 5), End16), "entropy samples on RTH 5-minute boundaries strictly after 09:30");

		// Balance filter (section 4 step 2).
		Check(_A230Rules.BalanceSkip(true, 12, 1.2, 10, false) == null, "two-session balance: W 12 <= 1.2 x ATR 10 accepted");
		Check(_A230Rules.BalanceSkip(true, 12, 1.2, 10, false) == null && _A230Rules.BalanceSkip(true, 1.2 * 10, 1.2, 10, false) == null, "balance exactly 1.2 x ATR accepted");
		Check(_A230Rules.BalanceSkip(true, 12.25, 1.2, 10, false) == "not-balance", "W above 1.2 x ATR: not-balance");
		Check(_A230Rules.BalanceSkip(true, 12, 1.2, double.NaN, false) == "warmup", "ATR(14, daily) NaN: warmup");
		Check(_A230Rules.BalanceSkip(false, double.NaN, 1.2, 10, false) == "warmup", "fewer than two prior RTH sessions: warmup");
		Check(_A230Rules.BalanceSkip(true, 12, 1.2, 10, true) == "balance-crosses-roll", "balance across a roll splice: balance-crosses-roll");

		// Roll splice via ResetBars: m_balFirstBar < r <= current.
		var rb = new List<int> { 500, 900 };
		Check(_A230Rules.CrossesRoll(499, 600, rb) && _A230Rules.CrossesRoll(100, 900, rb), "balance across a roll via ResetBars");
		Check(!_A230Rules.CrossesRoll(500, 600, rb) && !_A230Rules.CrossesRoll(100, 499, rb) && !_A230Rules.CrossesRoll(-1, 900, rb) && !_A230Rules.CrossesRoll(1, 900, null), "splice at or before the older session's first bar, or after current, does not cross");

		// Inside test.
		Check(_A230Rules.StrictlyInside(5005, 5000, 5010) && !_A230Rules.StrictlyInside(5010, 5000, 5010) && !_A230Rules.StrictlyInside(5000, 5000, 5010) && !_A230Rules.StrictlyInside(5011, 5000, 5010), "10:30 close equal to an edge is not inside");

		foreach (int side in new[] { +1, -1 })
		{
			// Balance lo 5000, hi 5020, W 20. Long stop 5020 - 0.25 x 20 = 5015; short stop 5000 + 5 = 5005.
			double lo = 5000, hi = 5020, w = 20;
			double entry = side > 0 ? 5022 : 4998;
			double st = _A230Rules.StructuralStop(side, entry, lo, hi, w, 0.25, 1.0, 10);
			Check(Near(st, side > 0 ? 5015 : 5005), S(side) + " stop 0.25 x range inside the broken edge (" + st + ")");
			// ATR cap: entry 5022 - 5015 = 7 > 1.0 x ATR30 4 -> stop 5018.
			double capped = _A230Rules.StructuralStop(side, entry, lo, hi, w, 0.25, 1.0, 4);
			Check(Near(capped, entry - side * 4), S(side) + " stop capped at 1.0 x ATR(14, 30m) from the planned entry (" + capped + ")");
			double noAtr = _A230Rules.StructuralStop(side, entry, lo, hi, w, 0.25, 1.0, double.NaN);
			Check(Near(noAtr, st), S(side) + " no cap without ATR30");
			// Floor widening: stop 7 points away stays; a stop 1 point away widens to 14 ticks (3.5).
			Check(Near(_A230Rules.Widen(side, entry, st, 14 * Tick), st), S(side) + " floor: a wider stop is unchanged");
			double close = entry - side * 1;
			Check(Near(_A230Rules.Widen(side, entry, close, 14 * Tick), entry - side * 3.5), S(side) + " floor widening to 14 ticks");
			Check(Near(_A230Rules.Widen(side, entry, close, 0), close), S(side) + " no cost row (floor 0): stop unchanged");
			Check(_A230Rules.StopOk(side, entry, st, Tick) && !_A230Rules.StopOk(side, entry, entry, Tick) && !_A230Rules.StopOk(side, entry, entry + side * 1, Tick), S(side) + " stop-beyond-entry when the stop is not at least 1 tick beyond the entry");

			// Targets from the broken edge.
			double t1 = _A230Rules.T1(side, lo, hi, w, 0.5), tg = _A230Rules.FinalTarget(side, lo, hi, w, 1.0);
			Check(Near(t1, side > 0 ? 5030 : 4990) && Near(tg, side > 0 ? 5040 : 4980), S(side) + " T1 at 0.5 x and final target at 1.0 x range from the broken edge");
			Check(_A230Rules.TargetPlan(side, entry, t1, tg) == "scale", S(side) + " T1 beyond the entry: ScaleOutThenRunner");
			double late = side > 0 ? 5030 : 4990;   // entry at T1
			Check(_A230Rules.TargetPlan(side, late, t1, tg) == "single", S(side) + " T1 at the planned entry: single target at the final target (G8)");
			double later = side > 0 ? 5031 : 4989;
			Check(_A230Rules.TargetPlan(side, later, t1, tg) == "single", S(side) + " T1 behind the planned entry, final beyond: single target");
			double past = side > 0 ? 5040 : 4980;
			Check(_A230Rules.TargetPlan(side, past, t1, tg) == "no-target", S(side) + " entry at the final target with T1 behind: no-target (G8)");
			Check(_A230Rules.TargetPlan(side, entry, t1, side > 0 ? 5021 : 4999) == "target-passed", S(side) + " T1 beyond but final target not beyond: target-passed");

			// Back inside.
			Check(_A230Rules.BackInside(5010, lo, hi) && !_A230Rules.BackInside(5020, lo, hi) && !_A230Rules.BackInside(5021, lo, hi) && !_A230Rules.BackInside(5000, lo, hi), S(side) + " 5-minute close strictly inside sets the back-inside exit");
		}

		Check(!_A230Rules.SideBlocked(false, false, 1) && !_A230Rules.SideBlocked(false, false, -1) && _A230Rules.SideBlocked(true, false, -1) && !_A230Rules.SideBlocked(true, false, 1)
			&& _A230Rules.SideBlocked(false, true, 1) && !_A230Rules.SideBlocked(false, true, -1), "Side filter");
		Check(_A230Rules.ConsumesAttempt("size-0") && _A230Rules.ConsumesAttempt("stop-beyond-entry") && _A230Rules.ConsumesAttempt("target-passed") && _A230Rules.ConsumesAttempt("no-target") && _A230Rules.ConsumesAttempt("side-off"), "attempt consumed by size-0 / stop-beyond-entry / target-passed / no-target / side-off");
		Check(!_A230Rules.ConsumesAttempt("event-blackout") && !_A230Rules.ConsumesAttempt("news") && !_A230Rules.ConsumesAttempt("entry-cutoff") && !_A230Rules.ConsumesAttempt("roll-window"), "event-blackout / news / cut-off skip keeps the day's attempt");
		Check(_A230Rules.InputProblems(1.2, 60, 0.25, 0.25, 1, 1, 0.5, 0.5, 1, 1, 0).Count == 0, "locked defaults are valid inputs");
		Check(_A230Rules.InputProblems(0, 60, 0.25, 0.25, 1, 1, 0.5, 0.5, 1, 1, 0).Count == 1 && _A230Rules.InputProblems(1.2, 0, 0.25, 0.25, 1, 1, 0.5, 0.5, 1, 1, 121).Count == 2, "invalid inputs reported");
		Check(_A230Rules.Hhmm(T(9, 5)) == "09:05", "time() prints ET HH:mm");
	}
}
