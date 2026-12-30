using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// The pure SW-01 rules (spec 22 sections 4, 5, 5a, 8): balance overlap, acceptance, the HL / LH filters, the 60-minute RTH extreme, the pivot dedupe,
// the trigger, stop, target and cost floor, trigger-passed, the RTH-only entry gate, the opening block, the entry life, Side and the input ranges.
static partial class Program
{
	static void Rules()
	{
		// Balance (locked section 14 item 1): overlap >= 0.60 x the narrower VA, inclusive at equality; both widths positive.
		Check(_Sw01Rules.PairOverlaps(5010, 5000, 5016, 5004, 0.6), "overlap exactly 0.60 of the narrower (6 of 10) is inclusive");
		Check(!_Sw01Rules.PairOverlaps(5010, 5000, 5016.25, 5004.25, 0.6), "overlap 5.75 of 10 (< 0.60) fails");
		Check(_Sw01Rules.PairOverlaps(5010, 5000, 5030, 5004, 0.6), "the narrower width decides (6 of min(10, 26))");
		Check(!_Sw01Rules.PairOverlaps(5010, 5010, 5016, 5004, 0.6) && !_Sw01Rules.PairOverlaps(5010, 5000, 5016, double.NaN, 0.6), "a zero-width or unknown value area never overlaps");
		Check(_Sw01Rules.PairOverlaps(4003, 4000, 4004.2, 4001.2, 0.6), "inclusive equality survives floating point (1.8 of 3.0 = 0.60)");
		var vah3 = new List<double> { 5010, 5012, 5011 }; var val3 = new List<double> { 5000, 5002, 5001 };
		Check(_Sw01Rules.BalanceFails(vah3, val3, 0.6) == -1, "3 weeks: every consecutive pair overlaps -> balance");
		var vah6 = new List<double> { 5010, 5012, 5011, 5013, 5010, 5040 }; var val6 = new List<double> { 5000, 5002, 5001, 5003, 5000, 5030 };
		Check(_Sw01Rules.BalanceFails(vah6, val6, 0.6) == 5, "6 weeks: the pair (Week(5), Week(6)) fails -> index 5");
		vah6[5] = 5012; val6[5] = 5002;
		Check(_Sw01Rules.BalanceFails(vah6, val6, 0.6) == -1, "6 weeks: all five consecutive pairs overlap -> balance");
		var vahNa = new List<double> { 5010, 5030, 5011 }; var valNa = new List<double> { 5000, 5020, 5001 };
		Check(_Sw01Rules.BalanceFails(vahNa, valNa, 0.6) == 1, "only consecutive pairs are tested (Week(1) / Week(3) overlap does not rescue Week(2))");
		Check(_Sw01Rules.BalanceFails(new List<double> { 1 }, new List<double> { 0 }, 0.6) == 0, "fewer than two weeks is not a balance");

		// First acceptance (section 4 step 2 / 5a): strict beyond the edge + accept x ATR20d.
		Check(_Sw01Rules.FirstAcceptSide(5012.01, 20, 5010, 5000, 0.1, 0.1) == 1 && _Sw01Rules.FirstAcceptSide(5012, 20, 5010, 5000, 0.1, 0.1) == 0, "long acceptance is strict: close > VAH + 0.1 x ATR (5012 is not)");
		Check(_Sw01Rules.FirstAcceptSide(4997.99, 20, 5010, 5000, 0.1, 0.1) == -1 && _Sw01Rules.FirstAcceptSide(4998, 20, 5010, 5000, 0.1, 0.1) == 0, "short acceptance is strict: close < VAL - 0.1 x ATR");
		Check(_Sw01Rules.FirstAcceptSide(5100, double.NaN, 5010, 5000, 0.1, 0.1) == 0 && _Sw01Rules.FirstAcceptSide(5100, 0, 5010, 5000, 0.1, 0.1) == 0, "no acceptance without a warm ATR20d");
		Check(_Sw01Rules.FirstAcceptSide(5010.25, 20, 5010, 5000, 0.0, 0.1) == 1, "AcceptAtrLong 0: any close above VAH accepts");
		Check(_Sw01Rules.Accepts(1, 5012.25, 20, 5010, 5000, 0.1) && !_Sw01Rules.Accepts(1, 5012, 20, 5010, 5000, 0.1) && _Sw01Rules.Accepts(-1, 4997.75, 20, 5010, 5000, 0.1) && !_Sw01Rules.Accepts(-1, 4998, 20, 5010, 5000, 0.1), "further acceptance uses the frozen edge, strict");
		Check(_Sw01Rules.BackInside(1, 5010, 5010, 5000) && !_Sw01Rules.BackInside(1, 5010.25, 5010, 5000) && _Sw01Rules.BackInside(-1, 5000, 5010, 5000) && !_Sw01Rules.BackInside(-1, 4999.75, 5010, 5000), "break-failed: a close at or back inside the frozen edge (long <= eVah, short >= eVal)");

		// Signal (section 4 step 4 / 5a, I5).
		Check(_Sw01Rules.PivotMatches(1, false, ESw01PivotLabel.HL) && !_Sw01Rules.PivotMatches(1, true, ESw01PivotLabel.HL) && !_Sw01Rules.PivotMatches(1, false, ESw01PivotLabel.Other), "long signal: a pivot low labelled HL only");
		Check(_Sw01Rules.PivotMatches(-1, true, ESw01PivotLabel.LH) && !_Sw01Rules.PivotMatches(-1, false, ESw01PivotLabel.LH) && !_Sw01Rules.PivotMatches(0, false, ESw01PivotLabel.HL), "short signal: a pivot high labelled LH only");
		TimeSpan end = Et(16, 0);
		Check(!_Sw01Rules.ExtremeInRth(Et(10, 0), end, 60), "the 10:00-stamped 60-minute bar (09:00-10:00) is not RTH");
		Check(_Sw01Rules.ExtremeInRth(Et(10, 30), end, 60) && _Sw01Rules.ExtremeInRth(Et(11, 0), end, 60), "the 10:30-stamped (09:30-10:30) and 11:00-stamped (10:00-11:00) bars are RTH");
		Check(_Sw01Rules.ExtremeInRth(Et(16, 0), end, 60) && !_Sw01Rules.ExtremeInRth(Et(17, 0), end, 60) && !_Sw01Rules.ExtremeInRth(Et(3, 0), end, 60), "the 16:00-stamped bar counts; 17:00 and overnight bars do not");
		Check(_Sw01Rules.ExtremeInRth(Et(13, 0), Et(13, 0), 60) && !_Sw01Rules.ExtremeInRth(Et(14, 0), Et(13, 0), 60), "early close: the bar must end at or before that day's RTH end");
		DateTime cd = Day(6, 5);
		Check(_Sw01Rules.PivotQualifies(1, Day(6, 6), cd, Et(11, 0), end, 60, 5011, 5010, 5000) == null, "long HL on a later trading day, inside RTH, above eVah qualifies");
		Check(_Sw01Rules.PivotQualifies(1, cd, cd, Et(11, 0), end, 60, 5011, 5010, 5000) == "before-entry-day" && _Sw01Rules.PivotQualifies(1, Day(6, 4), cd, Et(11, 0), end, 60, 5011, 5010, 5000) == "before-entry-day", "a pivot on or before the confirmation day is rejected (pre-confirmation pivots)");
		Check(_Sw01Rules.PivotQualifies(1, Day(6, 6), cd, Et(3, 0), end, 60, 5011, 5010, 5000) == "extreme-outside-rth" && _Sw01Rules.PivotQualifies(1, Day(6, 6), cd, Et(10, 0), end, 60, 5011, 5010, 5000) == "extreme-outside-rth", "an overnight extreme or the 10:00-stamped bar is rejected");
		Check(_Sw01Rules.PivotQualifies(1, Day(6, 6), cd, Et(11, 0), end, 60, 5010, 5010, 5000) == "not-beyond-edge", "long HL exactly at eVah is not above it (strict)");
		Check(_Sw01Rules.PivotQualifies(-1, Day(6, 6), cd, Et(14, 0), end, 60, 4999.75, 5010, 5000) == null && _Sw01Rules.PivotQualifies(-1, Day(6, 6), cd, Et(14, 0), end, 60, 5000, 5010, 5000) == "not-beyond-edge", "short LH must be below eVal (strict)");
		// Dedupe on seq (I5): the engine flag stays true for about 60 Data1 bars.
		long last = -1; int handled = 0;
		foreach (var ev in new[] { new { f = true, s = 7L }, new { f = true, s = 7L }, new { f = true, s = 7L }, new { f = false, s = 7L }, new { f = true, s = 8L }, new { f = true, s = 8L } })
			if (_Sw01Rules.IsNewPivot(ev.f, ev.s, last)) { handled++; last = ev.s; }
		Check(handled == 2 && last == 8, "a pivot is handled once per seq although NewPivotLow repeats (" + handled + ")");

		// Trigger, stop, target, cost floor (sections 4 step 5, 5, 5a).
		Check(Near(_Sw01Rules.Trigger(1, 5020, 5012, Tick), 5020.25) && Near(_Sw01Rules.Trigger(-1, 5020, 5012, Tick), 5011.75), "trigger: 1 tick beyond the confirming 60-minute bar");
		Check(Near(_Sw01Rules.StructuralStop(1, 5010, 5000, 10, 0.25, Tick), 5007.5) && Near(_Sw01Rules.StructuralStop(-1, 5010, 5000, 10, 0.25, Tick), 5002.5), "stop: eVah - 0.25 W (short: eVal + 0.25 W) from the frozen edges");
		Check(Near(_Sw01Rules.StructuralStop(1, 5010, 4998.5, 11.5, 0.25, Tick), 5007) && Near(_Sw01Rules.StructuralStop(-1, 5010, 4998.5, 11.5, 0.25, Tick), 5001.5), "stop off the tick grid rounds away from the entry (0.25 x 11.5: 5007.125 -> 5007 long, 5001.375 -> 5001.5 short)");
		Check(Near(_Sw01Rules.TargetPrice(1, 5010, 5000, 10, 1.0, Tick), 5020) && Near(_Sw01Rules.TargetPrice(-1, 5010, 5000, 10, 1.0, Tick), 4990), "target: eVah + 1.0 W (short: eVal - 1.0 W)");
		Check(Near(_Sw01Rules.TargetPrice(1, 5010, 5000, 10, 0.33, Tick), 5013.5) && Near(_Sw01Rules.TargetPrice(-1, 5010, 5000, 10, 0.33, Tick), 4996.5), "target off the grid rounds away from the entry (GX spec rev 1.3 §4.14.1 Target role; was 5013.25 / 4996.75, toward the entry)");
		Check(Near(_Sw01Rules.Widen(1, 5012, 5010, 14 * Tick), 5008.5) && Near(_Sw01Rules.Widen(1, 5012, 5007.5, 14 * Tick), 5007.5) && Near(_Sw01Rules.Widen(-1, 4998, 5000, 14 * Tick), 5001.5) && Near(_Sw01Rules.Widen(1, 5012, 5010, 0), 5010),
			"cost floor widens a stop closer than floor ticks (long min, short max); 0 (no cost row) leaves it unchanged");
		Check(_Sw01Rules.StopValid(1, 5012, 5007.5) && !_Sw01Rules.StopValid(1, 5012, 5012) && _Sw01Rules.StopValid(-1, 4998, 5002.5) && !_Sw01Rules.StopValid(-1, 4998, double.NaN), "the stop sits on the protective side");
		Check(_Sw01Rules.TargetOk(1, 5020.25, 5020, Tick) && !_Sw01Rules.TargetOk(1, 5020, 5020, Tick) && _Sw01Rules.TargetOk(-1, 4989.75, 4990, Tick) && !_Sw01Rules.TargetOk(-1, 4990, 4990, Tick), "no-target unless at least 1 tick beyond the planned entry");
		Check(_Sw01Rules.TriggerPassed(1, 5020.25, 5020.25) && !_Sw01Rules.TriggerPassed(1, 5020, 5020.25) && _Sw01Rules.TriggerPassed(-1, 5011.75, 5011.75) && !_Sw01Rules.TriggerPassed(-1, 5012, 5011.75), "trigger-passed: the Data1 close at or beyond the trigger");

		// RTH-only entries (locked section 14 item 10, I6, R2) and the opening block.
		Check(!_Sw01Rules.EntryEligible(true, Et(9, 30), true) && _Sw01Rules.EntryEligible(true, Et(9, 31), true), "the 09:30 bar is not entry-eligible; 09:31 is");
		Check(!_Sw01Rules.EntryEligible(false, Et(19, 0), true) && !_Sw01Rules.EntryEligible(false, Et(3, 0), true), "Globex bars (entryOpen true after 18:00) are not entry-eligible");
		Check(!_Sw01Rules.EntryEligible(true, Et(15, 29), false) && _Sw01Rules.EntryEligible(true, Et(15, 28), true), "entryOpen() false (from 15:29) blocks; earlier RTH bars are eligible");
		Check(_Sw01Rules.OpeningBlock(Et(9, 44)) && !_Sw01Rules.OpeningBlock(Et(9, 45)), "the shared 09:30-09:45 block: no first send before the 09:45 bar");
		Check(!_Sw01Rules.Expired(1, 2) && _Sw01Rules.Expired(2, 2) && _Sw01Rules.Expired(3, 2), "the stop expires once EntryValidBars counted 60-minute closes arrive");
		Check(_Sw01Rules.SideOff(1, false, true) && !_Sw01Rules.SideOff(1, true, false) && _Sw01Rules.SideOff(-1, true, false) && !_Sw01Rules.SideOff(-1, false, true), "Side: LongOnly blocks shorts, ShortOnly blocks longs");

		// Logging helpers: invariant HH:mm and dates.
		Check(_Sw01Rules.Clock(Et(9, 5)) == "09:05" && _Sw01Rules.Date(new DateTime(2024, 3, 7)) == "2024-03-07" && _Sw01Rules.Num(0.1) == "0.1" && _Sw01Rules.Num(double.NaN) == "NaN", "culture-invariant HH:mm, yyyy-MM-dd and numbers");

		// Input ranges (section 8.1): defaults valid; each out-of-range value reported.
		Check(_Sw01Rules.InputProblems(3, 0.6, 2, 0.1, 0.1, 0.25, 0.25, 1.0, 1.0, 2, 2, 10, 15, 0, 25).Count == 0, "the locked defaults are valid");
		Check(_Sw01Rules.InputProblems(6, 1.0, 1, 0, 0, 0.01, 0.01, 0.01, 0.01, 12, 1, 30, 30, 120, 0).Count == 0 && _Sw01Rules.InputProblems(3, 0.01, 3, 0.1, 0.1, 0.25, 0.25, 1.0, 1.0, 1, 12, 1, 1, 0, 0).Count == 0, "range edges are valid (sweep Weeks 6 / AcceptDays 1)");
		Check(_Sw01Rules.InputProblems(2, 0.6, 2, 0.1, 0.1, 0.25, 0.25, 1.0, 1.0, 2, 2, 10, 15, 0, 25).Count == 1 && _Sw01Rules.InputProblems(7, 0.6, 2, 0.1, 0.1, 0.25, 0.25, 1.0, 1.0, 2, 2, 10, 15, 0, 25).Count == 1, "Weeks outside 3-6");
		Check(_Sw01Rules.InputProblems(3, 60, 2, 0.1, 0.1, 0.25, 0.25, 1.0, 1.0, 2, 2, 10, 15, 0, 25).Count == 1 && _Sw01Rules.InputProblems(3, 0, 2, 0.1, 0.1, 0.25, 0.25, 1.0, 1.0, 2, 2, 10, 15, 0, 25).Count == 1, "OverlapMinPct is a fraction in (0, 1] (60 is rejected, not read as 60%)");
		Check(_Sw01Rules.InputProblems(3, 0.6, 0, -0.1, 0.1, 0, 0.25, 1.0, -1, 0, 13, 0, 31, 121, -1).Count == 10, "AcceptDays, AcceptAtrLong, StopWidthLong, TargetWidthShort, EntryValidBars, BreakValidDays, MaxHoldSessions, NewsExitMinutes, NoEntryMinutesBeforeFlat out of range");
	}
}
