using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Spec 33 sections 2-5a, 8.1: the pure _Sw06Rules (week key, RTH 60-minute buckets, delta60, acceptance, HL / LH, trigger, stop, target, narrow-IB median,
// the open sessions left in the week, input ranges). Long and short separately.
static partial class Program
{
	static void Rules()
	{
		// Week key: the Monday of the Globex date's week (section 3).
		DateTime mon = new DateTime(2024, 6, 3);
		Check(_Sw06Rules.WeekKey(mon) == mon && _Sw06Rules.WeekKey(new DateTime(2024, 6, 5)) == mon && _Sw06Rules.WeekKey(new DateTime(2024, 6, 7, 15, 0, 0)) == mon, "week key = Monday of the week (Mon / Wed / Fri)");
		Check(_Sw06Rules.WeekKey(new DateTime(2024, 6, 10)) == new DateTime(2024, 6, 10), "the next Monday starts a new week");
		Check(_Sw06Rules.IbDay(DayOfWeek.Monday) && _Sw06Rules.IbDay(DayOfWeek.Tuesday) && !_Sw06Rules.IbDay(DayOfWeek.Wednesday), "IB days: Monday and Tuesday only (locked item 1)");
		Check(_Sw06Rules.SignalDay(DayOfWeek.Wednesday) && _Sw06Rules.SignalDay(DayOfWeek.Thursday) && !_Sw06Rules.SignalDay(DayOfWeek.Tuesday) && !_Sw06Rules.SignalDay(DayOfWeek.Friday), "signal days: Wednesday and Thursday only");
		Check(!_Sw06Rules.IbFinalBar(DayOfWeek.Tuesday, true, Et(15, 59), ValueEnd) && _Sw06Rules.IbFinalBar(DayOfWeek.Tuesday, true, Et(16, 0), ValueEnd) && _Sw06Rules.IbFinalBar(DayOfWeek.Wednesday, false, Et(18, 1), ValueEnd)
			&& !_Sw06Rules.IbFinalBar(DayOfWeek.Monday, true, Et(16, 0), ValueEnd) && !_Sw06Rules.IbFinalBar(DayOfWeek.Tuesday, false, Et(16, 5), ValueEnd), "IB final after Tuesday's RTH value end or on the first Wednesday-or-later bar");

		// RTH-aligned 60-minute buckets (section 2, locked item 3; G4b).
		Check(_Sw06Rules.BucketEnd(Et(9, 31), RthStart) == Et(10, 30) && _Sw06Rules.BucketEnd(Et(10, 30), RthStart) == Et(10, 30) && _Sw06Rules.BucketEnd(Et(10, 31), RthStart) == Et(11, 30), "bucket (09:30, 10:30] then (10:30, 11:30]");
		Check(_Sw06Rules.BucketEnd(Et(15, 30), RthStart) == Et(15, 30) && _Sw06Rules.BucketEnd(Et(15, 31), RthStart) == Et(16, 30) && _Sw06Rules.BucketEnd(Et(16, 0), RthStart) == Et(16, 30), "the 15:30-16:00 stub sits in the bucket ending 16:30");
		Check(_Sw06Rules.CompleteBucket(Et(15, 30), ValueEnd) && !_Sw06Rules.CompleteBucket(Et(16, 30), ValueEnd), "the 15:30 bar is the last complete bar; the 15:30-16:00 stub is not complete");
		Check(_Sw06Rules.CompleteBucket(Et(12, 30), Et(13, 15)) && !_Sw06Rules.CompleteBucket(Et(13, 30), Et(13, 15)) && !_Sw06Rules.CompleteBucket(Et(13, 30), Et(13, 0)), "early close 13:15 / 13:00: the 12:30-13:30 bucket is partial, not complete");
		Check(_Sw06Rules.OpeningBlock(Et(9, 44), RthStart) && !_Sw06Rules.OpeningBlock(Et(9, 45), RthStart), "the shared 09:30-09:45 block (Prog 7.6a)");

		// Rolls (G6): (start, end] contains a ResetBars entry.
		var resets = new List<int> { 100, 500 };
		Check(_Sw06Rules.SpansRoll(resets, 99, 100) && !_Sw06Rules.SpansRoll(resets, 100, 120) && _Sw06Rules.SpansRoll(resets, 400, 600) && !_Sw06Rules.SpansRoll(resets, 501, 900) && !_Sw06Rules.SpansRoll(resets, -1, 900) && !_Sw06Rules.SpansRoll(null, 0, 900),
			"SpansRoll: start < r <= end (the profileCrossesRoll test)");

		// ATR pieces and delta60 (locked item 2).
		Check(Near(_Sw06Rules.TrueRange(10, 8, double.NaN), 2) && Near(_Sw06Rules.TrueRange(10, 8, 12), 4) && Near(_Sw06Rules.TrueRange(10, 8, 6), 4) && Near(_Sw06Rules.TrueRange(10, 8, 9), 2), "true range against the previous 60-minute close");
		Check(Near(_Sw06Rules.Delta60(10, 0.10, Tick), 1.0) && Near(_Sw06Rules.Delta60(2, 0.10, Tick), 0.5) && Near(_Sw06Rules.Delta60(10, 0, Tick), 0.5) && double.IsNaN(_Sw06Rules.Delta60(double.NaN, 0.1, Tick)), "delta60 = max(2 ticks, 0.10 x ATR14(60m)); NaN while ATR is NaN");
		double ibH = 5300, ibL = 5260, d60 = 1.0;
		Check(!_Sw06Rules.AcceptClose(+1, ibH + d60, ibH, ibL, d60) && _Sw06Rules.AcceptClose(+1, ibH + d60 + Tick, ibH, ibL, d60), "L acceptance close strictly above ibHigh + delta60 (exactly at it is not accepted)");
		Check(!_Sw06Rules.AcceptClose(-1, ibL - d60, ibH, ibL, d60) && _Sw06Rules.AcceptClose(-1, ibL - d60 - Tick, ibH, ibL, d60), "S acceptance close strictly below ibLow - delta60");
		Check(!_Sw06Rules.AcceptClose(+1, 9999, ibH, ibL, double.NaN), "no acceptance while delta60 is NaN (warmup)");

		// HL / LH (locked item 4).
		Check(_Sw06Rules.HigherLow(+1, 5310, 5303, 5312, 5302, ibH, ibL) && !_Sw06Rules.HigherLow(+1, 5310, 5302, 5312, 5302, ibH, ibL) && !_Sw06Rules.HigherLow(+1, 5310, 5300, 5312, 5299, ibH, ibL),
			"L HL: low strictly above the previous low and strictly above ibHigh (equal low or low at ibHigh rejected)");
		Check(_Sw06Rules.HigherLow(-1, 5257, 5250, 5258, 5248, ibH, ibL) && !_Sw06Rules.HigherLow(-1, 5258, 5250, 5258, 5248, ibH, ibL) && !_Sw06Rules.HigherLow(-1, 5260, 5250, 5261, 5248, ibH, ibL),
			"S LH: high strictly below the previous high and strictly below ibLow");

		// Entry, stop, target (locked items 5-6; section 5).
		Check(Near(_Sw06Rules.Trigger(+1, 5310, 5303, Tick), 5310.25) && Near(_Sw06Rules.Trigger(-1, 5257, 5250, Tick), 5249.75), "buy-stop 1 tick above the HL bar high; sell-stop 1 tick below the LH bar low");
		Check(Near(_Sw06Rules.Mid(ibH, ibL), 5280) && Near(_Sw06Rules.Width(ibH, ibL), 40), "stop = weekly IB midpoint; W = ibHigh - ibLow");
		Check(Near(_Sw06Rules.Target(+1, 5310.25, 40, 1.0), 5350.25) && Near(_Sw06Rules.Target(-1, 5249.75, 40, 1.0), 5209.75), "target = planned entry +/- 1.0 x W");
		Check(Near(_Sw06Rules.Widen(+1, 5310.25, 5280, 14 * Tick), 5280) && Near(_Sw06Rules.Widen(+1, 5282, 5280, 14 * Tick), 5278.5) && Near(_Sw06Rules.Widen(-1, 5278, 5280, 14 * Tick), 5281.5) && Near(_Sw06Rules.Widen(+1, 5282, 5280, 0), 5280),
			"cost floor widening (long min, short max); floor 0 (no cost row) leaves the stop unchanged");
		Check(_Sw06Rules.StopOk(+1, 5280.25, 5280, Tick) && !_Sw06Rules.StopOk(+1, 5280.1, 5280, Tick) && !_Sw06Rules.StopOk(+1, 5279, 5280, Tick) && _Sw06Rules.StopOk(-1, 5279.75, 5280, Tick) && !_Sw06Rules.StopOk(-1, 5281, 5280, Tick),
			"stop-beyond-entry: the stop at least 1 tick on the protective side");
		Check(_Sw06Rules.TargetOk(+1, 5310.5, 5310.25, Tick) && !_Sw06Rules.TargetOk(+1, 5310.25, 5310.25, Tick) && _Sw06Rules.TargetOk(-1, 5249.5, 5249.75, Tick) && !_Sw06Rules.TargetOk(-1, double.NaN, 5249.75, Tick), "no-target: the target at least 1 tick beyond the entry");
		Check(_Sw06Rules.TriggerPassed(+1, 5310.25, 5310.25) && !_Sw06Rules.TriggerPassed(+1, 5310, 5310.25) && _Sw06Rules.TriggerPassed(-1, 5249.75, 5249.75) && !_Sw06Rules.TriggerPassed(-1, 5250, 5249.75), "trigger-passed at or beyond the trigger (long >=, short <=)");
		Check(!_Sw06Rules.Expired(1, 2) && _Sw06Rules.Expired(2, 2), "the stop expires on the EntryValidBars-th complete 60-minute bar after the first send");
		Check(!_Sw06Rules.SideOff(+1, true, false) && _Sw06Rules.SideOff(-1, true, false) && _Sw06Rules.SideOff(+1, false, true) && !_Sw06Rules.SideOff(-1, true, true), "Side: LongOnly blocks the short side, ShortOnly the long side");

		// Narrow-IB filter (locked item 8).
		var hist = new List<double>();
		for (int i = 1; i <= 20; i++) hist.Add(i);   // median of 1..20 = 10.5
		double med;
		Check(Near(_Sw06Rules.Median(hist, 20), 10.5) && Near(_Sw06Rules.Median(new List<double> { 3, 1, 2 }, 3), 2) && double.IsNaN(_Sw06Rules.Median(new List<double> { 1 }, 4)), "median of the last N (even / odd), NaN with fewer than N");
		Check(_Sw06Rules.NarrowCheck(true, 10.5, hist, 20, out med) == null && Near(med, 10.5), "narrow-IB: W equal to the median qualifies (<=)");
		Check(_Sw06Rules.NarrowCheck(true, 10.75, hist, 20, out med) == "ib-not-narrow", "narrow-IB: W above the median skips ib-not-narrow");
		Check(_Sw06Rules.NarrowCheck(true, 1, hist.GetRange(0, 19), 20, out med) == "warmup" && double.IsNaN(med), "narrow-IB: fewer than NarrowLookbackWeeks ranges is warmup");
		Check(_Sw06Rules.NarrowCheck(false, 99, hist, 20, out med) == null && _Sw06Rules.NarrowCheck(false, 99, new List<double>(), 20, out med) == null, "narrow-IB off (default): every week qualifies");
		hist.Add(100);   // the median uses only the last 20
		Check(Near(_Sw06Rules.Median(hist, 20), 11.5), "the median uses the previous NarrowLookbackWeeks ranges only");

		// The open sessions left in the week (section 5 Time exit, B1 / O2).
		Func<DateTime, bool> none = d => false;
		DateTime wk = new DateTime(2024, 6, 3);
		Check(_Sw06Rules.RemainingSessions(new DateTime(2024, 6, 5), wk, none) == 2 && _Sw06Rules.RemainingSessions(new DateTime(2024, 6, 6), wk, none) == 1 && _Sw06Rules.RemainingSessions(new DateTime(2024, 6, 7), wk, none) == 0,
			"normal week: Wednesday entry MaxHoldDays 2, Thursday 1, Friday 0 (FlatBy)");
		DateTime gfWk = new DateTime(2024, 3, 25), goodFriday = new DateTime(2024, 3, 29);
		Func<DateTime, bool> gf = d => d == goodFriday;
		Check(_Sw06Rules.RemainingSessions(new DateTime(2024, 3, 27), gfWk, gf) == 1 && _Sw06Rules.RemainingSessions(new DateTime(2024, 3, 28), gfWk, gf) == 0,
			"Good Friday week (Friday closed): Wednesday entry MaxHoldDays 1 (exit Thursday), Thursday entry 0 -> FlatBy same day");
		Check(_Sw06Rules.RemainingSessions(new DateTime(2024, 3, 27), gfWk, null) == 2, "no profile (null closed lookup, O2): every weekday counts as open");
		Check(_Sw06Rules.RemainingSessions(new DateTime(2024, 6, 6), wk, none) == 1 && _Sw06Rules.RemainingSessions(new DateTime(2024, 6, 7), wk, none) == 0, "later-day fill (O6): a Wednesday stop filled Thursday re-sets MaxHoldDays 1; filled Friday -> 0 (FlatBy)");

		// Inputs (section 8.1).
		Check(_Sw06Rules.InputProblems(20, 0.10, 0.10, 2, 2, 1.0, 1.0, 0, 25).Count == 0, "locked defaults are valid");
		Check(_Sw06Rules.InputProblems(3, 0.10, 0.10, 2, 2, 1.0, 1.0, 0, 25).Count == 1 && _Sw06Rules.InputProblems(53, 0.10, 0.10, 2, 2, 1.0, 1.0, 0, 25).Count == 1 && _Sw06Rules.InputProblems(4, 0, 0, 1, 6, 0.01, 0.01, 120, 0).Count == 0,
			"NarrowLookbackWeeks 4-52; Delta60Atr 0 allowed; EntryValidBars 1-6; NewsExitMinutes 0-120; NoEntryMinutesBeforeFlat 0 allowed");
		Check(_Sw06Rules.InputProblems(20, -0.1, double.NaN, 0, 7, 0, -1, 121, -1).Count == 8, "every out-of-range input is reported");
		Check(_Sw06Rules.Clock(Et(9, 5)) == "09:05" && _Sw06Rules.Num(5300.25) == "5300.25" && _Sw06Rules.Num(double.NaN) == "NaN", "invariant HH:mm and number formatting");
	}
}
