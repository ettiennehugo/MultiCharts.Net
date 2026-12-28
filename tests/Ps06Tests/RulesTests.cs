using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// _Ps06Rules (spec 18 sections 4, 5, 5a, 8.1): the open bar (B1), the gap filter with the gap-against-value delta (I5), the adjustment level and window,
// inclusive value re-entry, touchBarEnd (R1), the HL / LH filters (I1), trigger / stop / cost floor / target, trigger-passed (I3), the opening block,
// the entry life (I2), the EX-05 level, the DIAG distance and the input ranges. Long and short are checked separately.
static partial class Program
{
	// Base day (long): prior VAL 4990, VAH 5000, prior close 4998, ATR20d 40 -> min distance 10, max gap 60.
	const double Val = 4990, Vah = 5000, Atr = 40;

	static string Ctx(double open, double pc, out int side, out double gap, bool hasPrior = true, bool crosses = false, double atr = Atr)
	{
		return _Ps06Rules.Context(hasPrior, crosses, atr, open, pc, Vah, Val, 0.25, 1.5, 0.25, 1.5, out side, out gap);
	}

	static void Rules()
	{
		int side; double gap;

		// Section 4 step 1 (B1): the 09:30 bar (rthOpen still 0) never opens the day; the 09:31 bar with rthOpen > 0 does; a no-RTH day never does.
		Check(!_Ps06Rules.OpenBar(true, Et(9, 30), 0), "B1: the 09:30 bar with rthOpen 0 is not the open bar");
		Check(!_Ps06Rules.OpenBar(true, Et(9, 30), 5012), "B1: the 09:30 bar is never the open bar even with rthOpen set");
		Check(_Ps06Rules.OpenBar(true, Et(9, 31), 5012), "B1: the 09:31 bar with rthOpen > 0 is the open bar");
		Check(!_Ps06Rules.OpenBar(true, Et(9, 31), 0), "B1: rthOpen 0 on the 09:31 bar waits (no warmup)");
		Check(!_Ps06Rules.OpenBar(false, Et(9, 31), 5012), "a non-RTH-value bar (no-RTH holiday) is never the open bar (I5)");

		// Section 4 steps 1-2: warmup and roll.
		Check(Ctx(5012, 4998, out side, out gap, hasPrior: false) == "warmup" && side == 0, "warmup: no prior RTH profile");
		Check(Ctx(5012, 4998, out side, out gap, atr: double.NaN) == "warmup", "warmup: ATR20d NaN (not warm)");
		Check(Ctx(5012, 4998, out side, out gap, atr: 0) == "warmup", "warmup: ATR20d 0");
		Check(Ctx(5012, 0, out side, out gap) == "warmup", "warmup: prior RTH close 0 (start of history)");
		Check(Ctx(0, 4998, out side, out gap) == "warmup", "warmup: RTH open 0");
		Check(Ctx(5012, 4998, out side, out gap, crosses: true) == "prior-crosses-roll", "prior-crosses-roll: the prior profile spans a splice");

		// Long gap filter (locked item 1): open >= VAH + 0.25 x ATR (5010), gap <= 1.5 x ATR (60).
		Check(Ctx(5012, 4998, out side, out gap) == null && side == 1 && Near(gap, 14), "L gap up 14 opening 12 above VAH qualifies (gap " + gap + ")");
		Check(Ctx(5010, 4998, out side, out gap) == null && side == 1, "L open exactly VAH + 0.25 x ATR20d qualifies (inclusive)");
		Check(Ctx(5009.75, 4998, out side, out gap) == "open-inside-value" && side == 0, "L open 1 tick short of VAH + 0.25 x ATR20d: open-inside-value");
		Check(Ctx(4995, 4985, out side, out gap) == "open-inside-value", "L gap up opening inside value: open-inside-value");
		Check(Ctx(5058, 4998, out side, out gap) == null && Near(gap, 60), "L gap exactly 1.5 x ATR20d qualifies (inclusive)");
		Check(Ctx(5058.25, 4998, out side, out gap) == "gap-too-large", "L gap 1 tick over 1.5 x ATR20d: gap-too-large");
		Check(Ctx(5012, 5012, out side, out gap) == "no-gap", "no-gap: open == prior close");
		// I5: the gap-against-value delta from PS-05: open above VAH but gap down (prior close far above VAH), and the mirror.
		Check(Ctx(5020, 5030, out side, out gap) == "gap-against-value" && side == 0, "I5: open above VAH with a gap down is gap-against-value (never a long)");
		Check(Ctx(4970, 4960, out side, out gap) == "gap-against-value" && side == 0, "I5: open below VAL with a gap up is gap-against-value (never a short)");
		// Short mirror: open <= VAL - 10 (4980), gap <= 60.
		Check(Ctx(4978, 4992, out side, out gap) == null && side == -1 && Near(gap, 14), "S gap down 14 opening 12 below VAL qualifies");
		Check(Ctx(4980, 4992, out side, out gap) == null && side == -1, "S open exactly VAL - 0.25 x ATR20d qualifies (inclusive)");
		Check(Ctx(4980.25, 4992, out side, out gap) == "open-inside-value", "S open 1 tick inside VAL - 0.25 x ATR20d: open-inside-value");
		Check(Ctx(4932, 4992, out side, out gap) == null && Near(gap, 60), "S gap exactly 1.5 x ATR20d qualifies");
		Check(Ctx(4931.75, 4992, out side, out gap) == "gap-too-large", "S gap over 1.5 x ATR20d: gap-too-large");
		// Separate Long / Short thresholds.
		Check(_Ps06Rules.Context(true, false, Atr, 5012, 4998, Vah, Val, 0.5, 1.5, 0.25, 1.5, out side, out gap) == "open-inside-value", "GapMinAtrLong 0.5 (needs 5020) applies to the long side only");
		Check(_Ps06Rules.Context(true, false, Atr, 4978, 4992, Vah, Val, 0.5, 1.5, 0.25, 0.3, out side, out gap) == "gap-too-large", "GapMaxAtrShort 0.3 (12) applies to the short side only");
		// Post-holiday (I5): the carried-forward prior close is just another prior close: the gap is measured against the last completed RTH session.
		Check(Ctx(5012, 4996, out side, out gap) == null && Near(gap, 16), "I5: the carried-forward prior close (4996) measures the gap after a no-RTH day");

		// Section 4 step 3: the retrace level for 0.50 and 0.38 (sweep), long and short.
		Check(Near(_Ps06Rules.RetraceLevel(+1, 5012, 14, 0.50), 5005), "L retrace 0.50 of a 14-point gap from 5012 = 5005");
		Check(Near(_Ps06Rules.RetraceLevel(+1, 5012, 14, 0.38), 5012 - 5.32), "L retrace 0.38 of a 14-point gap = 5006.68");
		Check(Near(_Ps06Rules.RetraceLevel(-1, 4978, 14, 0.50), 4985), "S retrace 0.50 of a 14-point gap from 4978 = 4985");
		Check(Near(_Ps06Rules.RetraceLevel(-1, 4978, 14, 0.38), 4978 + 5.32), "S retrace 0.38 = 4983.32");
		Check(_Ps06Rules.Touched(+1, 5010, 5005, 5005) && !_Ps06Rules.Touched(+1, 5010, 5005.25, 5005), "L touch: Data1 low <= level (inclusive), 1 tick above is no touch");
		Check(_Ps06Rules.Touched(-1, 4985, 4980, 4985) && !_Ps06Rules.Touched(-1, 4984.75, 4980, 4985), "S touch: Data1 high >= level (inclusive)");

		// Section 4 step 3 / 5: the 10:30 deadline edges (a touch on the 10:30 bar counts, 10:31 does not; the 09:30 bar is outside).
		Check(_Ps06Rules.InTouchWindow(Et(10, 30), 1030) && !_Ps06Rules.InTouchWindow(Et(10, 31), 1030), "10:30 touch counts, 10:31 does not");
		Check(!_Ps06Rules.InTouchWindow(Et(9, 30), 1030) && _Ps06Rules.InTouchWindow(Et(9, 31), 1030), "the window opens after 09:30 (09:31 in, 09:30 out)");
		Check(!_Ps06Rules.PastDeadline(Et(10, 30), 1030) && _Ps06Rules.PastDeadline(Et(10, 31), 1030) && _Ps06Rules.PastDeadline(Et(10, 35), 1030), "deadline: 10:30 not past, 10:31 / 10:35 past");
		Check(_Ps06Rules.InTouchWindow(Et(11, 0), 1100) && !_Ps06Rules.InTouchWindow(Et(11, 0), 1030), "SignalEndHHMM moves the window end");

		// Section 4 step 4 (locked item 5): inclusive value re-entry at VAH / VAL; the check starts at the 09:35 close.
		Check(_Ps06Rules.InsideValue(5000, Val, Vah) && _Ps06Rules.InsideValue(4990, Val, Vah) && _Ps06Rules.InsideValue(4995, Val, Vah), "a 5-minute close at VAH, at VAL or inside is inside value (inclusive)");
		Check(!_Ps06Rules.InsideValue(5000.25, Val, Vah) && !_Ps06Rules.InsideValue(4989.75, Val, Vah), "1 tick outside either edge is not inside value");
		Check(!_Ps06Rules.DefeatBar(Et(9, 30)) && _Ps06Rules.DefeatBar(Et(9, 35)) && _Ps06Rules.DefeatBar(Et(10, 45)), "the defeat check runs from the 09:35 5-minute close");

		// Section 4 step 5 (R1): touchBarEnd = the 5-minute ceiling of the touch's Data1 close.
		var d0 = new DateTime(2024, 6, 4);
		Check(_Ps06Rules.TouchBarEnd(d0.Add(Et(9, 55))) == d0.Add(Et(9, 55)), "R1: a touch on the 09:55 bar gives touchBarEnd 09:55");
		Check(_Ps06Rules.TouchBarEnd(d0.Add(Et(9, 53))) == d0.Add(Et(9, 55)), "R1: a touch on the 09:53 bar gives touchBarEnd 09:55");
		Check(_Ps06Rules.TouchBarEnd(d0.Add(Et(9, 51))) == d0.Add(Et(9, 55)) && _Ps06Rules.TouchBarEnd(d0.Add(Et(9, 56))) == d0.Add(Et(10, 0)), "R1: 09:51 -> 09:55, 09:56 -> 10:00");
		Check(_Ps06Rules.TouchBarEnd(d0.Add(Et(23, 58))) == d0.AddDays(1), "R1: the ceiling rolls over midnight");

		// Section 4 step 5 / 5a (I1): HL / LH filters.
		DateTime tbe = d0.Add(Et(9, 55));
		Check(_Ps06Rules.PivotMatches(+1, false, EPs06PivotLabel.HL) && !_Ps06Rules.PivotMatches(+1, false, EPs06PivotLabel.Other) && !_Ps06Rules.PivotMatches(+1, true, EPs06PivotLabel.HL), "L needs a pivot low labelled HL (an LL or a pivot high does not match)");
		Check(_Ps06Rules.PivotMatches(-1, true, EPs06PivotLabel.LH) && !_Ps06Rules.PivotMatches(-1, true, EPs06PivotLabel.HL) && !_Ps06Rules.PivotMatches(-1, false, EPs06PivotLabel.LH), "S needs a pivot high labelled LH");
		Check(_Ps06Rules.PivotQualifies(+1, d0.Add(Et(10, 0)), tbe, 5006, 5004.5, Et(10, 10), 1030) == null, "I1 L: HL extreme 10:00 > touchBarEnd 09:55, price 5006 > adjLow 5004.5, confirmed 10:10: qualifies");
		Check(_Ps06Rules.PivotQualifies(+1, tbe, tbe, 5006, 5004.5, Et(10, 10), 1030) == "before-touch-bar", "I1 L: the 5-minute bar containing the touch (extreme at touchBarEnd) is rejected");
		Check(_Ps06Rules.PivotQualifies(+1, d0.AddDays(-1).Add(Et(22, 0)), tbe, 5006, 5004.5, Et(10, 10), 1030) == "before-touch-bar", "I1 L: an overnight pivot is rejected");
		Check(_Ps06Rules.PivotQualifies(+1, d0.Add(Et(10, 0)), tbe, 5004.5, 5004.5, Et(10, 10), 1030) == "not-beyond-adjustment", "I1 L: a pivot at the adjustment low is rejected (not a higher low)");
		Check(_Ps06Rules.PivotQualifies(+1, d0.Add(Et(10, 0)), tbe, 5004, 5004.5, Et(10, 10), 1030) == "not-beyond-adjustment", "I1 L: a pivot below the adjustment low is rejected");
		Check(_Ps06Rules.PivotQualifies(+1, d0.Add(Et(10, 20)), tbe, 5006, 5004.5, Et(10, 30), 1030) == null, "L HL confirmed at 10:30 qualifies");
		Check(_Ps06Rules.PivotQualifies(+1, d0.Add(Et(10, 25)), tbe, 5006, 5004.5, Et(10, 35), 1030) == "after-deadline", "L HL confirmed at 10:35 is after the deadline");
		Check(_Ps06Rules.PivotQualifies(-1, d0.Add(Et(10, 0)), tbe, 4984, 4985.5, Et(10, 10), 1030) == null, "I1 S: LH below the adjustment high qualifies");
		Check(_Ps06Rules.PivotQualifies(-1, d0.Add(Et(10, 0)), tbe, 4985.5, 4985.5, Et(10, 10), 1030) == "not-beyond-adjustment", "I1 S: LH at the adjustment high is rejected");
		Check(_Ps06Rules.PivotQualifies(-1, tbe, tbe, 4984, 4985.5, Et(10, 10), 1030) == "before-touch-bar", "I1 S: the touch's own 5-minute bar is rejected");
		Check(_Ps06Rules.PivotQualifies(+1, d0.Add(Et(10, 0)), tbe, 5006, double.NaN, Et(10, 10), 1030) == "not-beyond-adjustment", "no adjustment low yet: no pivot qualifies");
		Check(Near(_Ps06Rules.Deeper(+1, double.NaN, 5010, 5004), 5004) && Near(_Ps06Rules.Deeper(+1, 5004, 5010, 5005), 5004) && Near(_Ps06Rules.Deeper(-1, 4986, 4987, 4980), 4987), "Deeper: lowest low (L) / highest high (S)");

		// Section 4 step 7 / section 5: trigger, stop, cost floor.
		Check(Near(_Ps06Rules.Trigger(+1, 5008, 5005, Tick), 5008.25) && Near(_Ps06Rules.Trigger(-1, 4985, 4982, Tick), 4981.75), "trigger 1 tick beyond the confirming 5-minute bar (L above its high, S below its low)");
		Check(Near(_Ps06Rules.PivotStop(+1, 5006, Tick), 5005.75) && Near(_Ps06Rules.PivotStop(-1, 4984, Tick), 4984.25), "stop: HL - 1 tick, LH + 1 tick");
		Check(Near(_Ps06Rules.Widen(+1, 5008.25, 5005.75, 14 * Tick), 5004.75) && Near(_Ps06Rules.Widen(-1, 4981.75, 4984.25, 14 * Tick), 4985.25), "cost floor widens a 2.5-point stop to 14 ticks (3.5 points)");
		Check(Near(_Ps06Rules.Widen(+1, 5008.25, 5000, 14 * Tick), 5000) && Near(_Ps06Rules.Widen(-1, 4981.75, 4990, 14 * Tick), 4990), "a stop already wider than the floor is unchanged");
		Check(Near(_Ps06Rules.Widen(+1, 5008.25, 5005.75, 0), 5005.75) && Near(_Ps06Rules.Widen(-1, 4981.75, 4984.25, 0), 4984.25), "no cost row (floor 0, the startup Warning): the stop is unchanged");
		Check(_Ps06Rules.StopValid(+1, 5008.25, 5005.75) && !_Ps06Rules.StopValid(+1, 5008.25, 5008.25) && _Ps06Rules.StopValid(-1, 4981.75, 4984.25) && !_Ps06Rules.StopValid(-1, 4981.75, double.NaN), "StopValid: protective side only");

		// Section 5: GapTarget and no-target.
		Check(Near(_Ps06Rules.Target(+1, 5012, 14, 1.0), 5026) && Near(_Ps06Rules.Target(-1, 4978, 14, 1.0), 4964), "GapTarget: open +/- 1.0 x gap (5026 / 4964)");
		Check(_Ps06Rules.TargetOk(+1, 5026, 5008.25, Tick) && _Ps06Rules.TargetOk(+1, 5008.5, 5008.25, Tick) && !_Ps06Rules.TargetOk(+1, 5008.25, 5008.25, Tick) && !_Ps06Rules.TargetOk(+1, 5007, 5008.25, Tick), "L no-target unless the target is at least 1 tick above the planned entry");
		Check(_Ps06Rules.TargetOk(-1, 4964, 4981.75, Tick) && _Ps06Rules.TargetOk(-1, 4981.5, 4981.75, Tick) && !_Ps06Rules.TargetOk(-1, 4981.75, 4981.75, Tick), "S no-target unless the target is at least 1 tick below the planned entry");

		// Section 4 step 7 (I3): trigger-passed.
		Check(_Ps06Rules.TriggerPassed(+1, 5008.25, 5008.25) && _Ps06Rules.TriggerPassed(+1, 5009, 5008.25) && !_Ps06Rules.TriggerPassed(+1, 5008, 5008.25), "I3 L: a Data1 close at or above the buy-stop trigger is trigger-passed");
		Check(_Ps06Rules.TriggerPassed(-1, 4981.75, 4981.75) && _Ps06Rules.TriggerPassed(-1, 4981, 4981.75) && !_Ps06Rules.TriggerPassed(-1, 4982, 4981.75), "I3 S: a close at or below the sell-stop trigger is trigger-passed");

		// Section 4 step 6 (locked item 4): the opening block; section 4 step 7 (I2): the entry life.
		Check(_Ps06Rules.OpeningBlock(Et(9, 44)) && !_Ps06Rules.OpeningBlock(Et(9, 45)) && !_Ps06Rules.OpeningBlock(Et(10, 0)), "opening block: no stop before the 09:45 bar; 09:45 sends");
		Check(!_Ps06Rules.Expired(0, 2) && !_Ps06Rules.Expired(1, 2) && _Ps06Rules.Expired(2, 2) && _Ps06Rules.Expired(1, 1), "I2: expired after EntryValidBars new 5-minute closes from the first send");

		// Side.
		Check(_Ps06Rules.SideOff(+1, false, true) && !_Ps06Rules.SideOff(-1, false, true) && _Ps06Rules.SideOff(-1, true, false) && !_Ps06Rules.SideOff(+1, true, false) && !_Ps06Rules.SideOff(+1, true, true), "SideOff: LongOnly blocks short, ShortOnly blocks long, Both blocks none");

		// EX-05 (section 5): only a matching pivot whose extreme is after the fill; the raw price on the protective side.
		DateTime fill = d0.Add(Et(10, 1));
		Check(_Ps06Rules.Ex05Pivot(+1, false, EPs06PivotLabel.HL, d0.Add(Et(10, 5)), fill) && !_Ps06Rules.Ex05Pivot(+1, false, EPs06PivotLabel.HL, d0.Add(Et(10, 0)), fill), "EX-05 L: an HL whose extreme is after the fill moves the trail, one before it does not");
		Check(!_Ps06Rules.Ex05Pivot(+1, false, EPs06PivotLabel.Other, d0.Add(Et(10, 5)), fill) && _Ps06Rules.Ex05Pivot(-1, true, EPs06PivotLabel.LH, d0.Add(Et(10, 5)), fill), "EX-05: an LL never trails a long; an LH trails a short");
		double tl, th;
		_Ps06Rules.Ex05Level(+1, 5010, out tl, out th);
		Check(Near(tl, 5010) && double.IsPositiveInfinity(th), "EX-05 L: GxTrailLow = the raw HL price, GxTrailHigh +inf (GX adds the tick)");
		_Ps06Rules.Ex05Level(-1, 4980, out tl, out th);
		Check(double.IsNegativeInfinity(tl) && Near(th, 4980), "EX-05 S: GxTrailHigh = the raw LH price, GxTrailLow -inf");

		// Section 9 (I9): the DIAG distance of the deepest adjustment to the near value edge.
		Check(Near(_Ps06Rules.ExtremeVsValueTicks(+1, 5001, Vah, Val, Tick), 4) && Near(_Ps06Rules.ExtremeVsValueTicks(+1, 4999, Vah, Val, Tick), -4), "DIAG L: extreme - VAH in ticks (+4 above, -4 inside)");
		Check(Near(_Ps06Rules.ExtremeVsValueTicks(-1, 4989, Vah, Val, Tick), 4) && double.IsNaN(_Ps06Rules.ExtremeVsValueTicks(-1, double.NaN, Vah, Val, Tick)), "DIAG S: VAL - extreme in ticks; NaN extreme -> NaN");
		Check(_Ps06Rules.Clock(Et(9, 5)) == "09:05" && _Ps06Rules.Clock(Et(10, 30)) == "10:30", "I8: invariant HH:mm formatting");

		// Section 8.1 input ranges.
		Check(_Ps06Rules.InputProblems(0.5, 0.5, 0.25, 0.25, 1.5, 1.5, 1.0, 1.0, 2, 2, 1030, 0, 25).Count == 0, "the locked defaults are valid");
		Check(_Ps06Rules.InputProblems(0.38, 0.38, 0, 0, 0.1, 0.1, 0.5, 0.5, 1, 12, 945, 120, 0).Count == 0, "edge values valid: retrace 0.38, GapMin 0, valid 1 / 12, SignalEnd 0945, news 120, cut-off 0");
		Check(_Ps06Rules.InputProblems(1.0, 1.0, 0.25, 0.25, 1.5, 1.5, 1.0, 1.0, 2, 2, 1200, 0, 25).Count == 0, "RetracePct 1 (= 100%) and SignalEnd 1200 are valid");
		var cases = new List<KeyValuePair<string, List<string>>> {
			new KeyValuePair<string, List<string>>("RetracePctLong 0", _Ps06Rules.InputProblems(0, 0.5, 0.25, 0.25, 1.5, 1.5, 1, 1, 2, 2, 1030, 0, 25)),
			new KeyValuePair<string, List<string>>("RetracePctShort 50 (0-100 scale)", _Ps06Rules.InputProblems(0.5, 50, 0.25, 0.25, 1.5, 1.5, 1, 1, 2, 2, 1030, 0, 25)),
			new KeyValuePair<string, List<string>>("GapMinAtrLong -0.1", _Ps06Rules.InputProblems(0.5, 0.5, -0.1, 0.25, 1.5, 1.5, 1, 1, 2, 2, 1030, 0, 25)),
			new KeyValuePair<string, List<string>>("GapMaxAtrShort <= GapMinAtrShort", _Ps06Rules.InputProblems(0.5, 0.5, 0.25, 0.25, 1.5, 0.25, 1, 1, 2, 2, 1030, 0, 25)),
			new KeyValuePair<string, List<string>>("TargetGapLong 0", _Ps06Rules.InputProblems(0.5, 0.5, 0.25, 0.25, 1.5, 1.5, 0, 1, 2, 2, 1030, 0, 25)),
			new KeyValuePair<string, List<string>>("EntryValidBarsLong 0", _Ps06Rules.InputProblems(0.5, 0.5, 0.25, 0.25, 1.5, 1.5, 1, 1, 0, 2, 1030, 0, 25)),
			new KeyValuePair<string, List<string>>("EntryValidBarsShort 13", _Ps06Rules.InputProblems(0.5, 0.5, 0.25, 0.25, 1.5, 1.5, 1, 1, 2, 13, 1030, 0, 25)),
			new KeyValuePair<string, List<string>>("SignalEndHHMM 0944", _Ps06Rules.InputProblems(0.5, 0.5, 0.25, 0.25, 1.5, 1.5, 1, 1, 2, 2, 944, 0, 25)),
			new KeyValuePair<string, List<string>>("SignalEndHHMM 1201", _Ps06Rules.InputProblems(0.5, 0.5, 0.25, 0.25, 1.5, 1.5, 1, 1, 2, 2, 1201, 0, 25)),
			new KeyValuePair<string, List<string>>("SignalEndHHMM 1065 (bad minutes)", _Ps06Rules.InputProblems(0.5, 0.5, 0.25, 0.25, 1.5, 1.5, 1, 1, 2, 2, 1065, 0, 25)),
			new KeyValuePair<string, List<string>>("NewsExitMinutes 121", _Ps06Rules.InputProblems(0.5, 0.5, 0.25, 0.25, 1.5, 1.5, 1, 1, 2, 2, 1030, 121, 25)),
			new KeyValuePair<string, List<string>>("NoEntryMinutesBeforeFlat -1", _Ps06Rules.InputProblems(0.5, 0.5, 0.25, 0.25, 1.5, 1.5, 1, 1, 2, 2, 1030, 0, -1)),
			new KeyValuePair<string, List<string>>("RetracePctLong NaN", _Ps06Rules.InputProblems(double.NaN, 0.5, 0.25, 0.25, 1.5, 1.5, 1, 1, 2, 2, 1030, 0, 25)) };
		foreach (var c in cases) Check(c.Value.Count == 1, "input range: " + c.Key + " is one problem (" + string.Join("; ", c.Value.ToArray()) + ")");
		Check(_Ps06Rules.Num(1.5) == "1.5" && _Ps06Rules.Num(double.NaN) == "NaN" && _Ps06Rules.Num(double.PositiveInfinity) == "+inf", "Num: invariant formatting");
	}
}
