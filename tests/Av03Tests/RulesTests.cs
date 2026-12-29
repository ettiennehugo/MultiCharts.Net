using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// The pure _Av03Rules (spec 46 sections 3-5, 5a, 7, 8.1) from the real sandbox file, plus the entry window on the real _CmeSessionClock
// (IsRthValueBarEt: evening Globex, after the RTH value end and early closes). Long and short separately.
static partial class Program
{
	static void Rules()
	{
		// delta60 = max(2 ticks, 0.10 x ATR14(60m)); NaN in warm-up
		Check(Near(_Av03Rules.Delta(2, Tick, 0.10, 10), 1.0), "delta60: 0.10 x ATR 10 = 1.0 beats 2 ticks");
		Check(Near(_Av03Rules.Delta(2, Tick, 0.10, 4), 0.5), "delta60: 2 ticks (0.5) beats 0.10 x ATR 4 = 0.4");
		Check(double.IsNaN(_Av03Rules.Delta(2, Tick, 0.10, double.NaN)) && double.IsNaN(_Av03Rules.Delta(2, Tick, 0.10, 0)), "delta60: NaN while ATR14(60m) warms up (warmup)");

		// pinch bar (Ettienne 2026-12-28, option A): spread <= PinchAtr x ATR (equality qualifies) and the bar's range overlaps the band: low <= upper && high >= lower
		Check(_Av03Rules.IsPinchBar(5010, 5005, 5008, 5007, 10, 0.5), "pinch: spread 5 equal to 0.5 x ATR14 10 qualifies (range inside the band)");
		Check(!_Av03Rules.IsPinchBar(5010.25, 5005, 5008, 5007, 10, 0.5), "pinch: spread 5.25 > 5 does not qualify");
		Check(_Av03Rules.IsPinchBar(5010, 5005, 5015, 5010, 10, 0.5), "pinch overlap boundary: low equal to the upper AVWAP (5010) overlaps");
		Check(!_Av03Rules.IsPinchBar(5010, 5005, 5015, 5010.25, 10, 0.5), "pinch overlap boundary: low one tick above the upper AVWAP (5010.25) does not overlap");
		Check(_Av03Rules.IsPinchBar(5010, 5005, 5005, 5000, 10, 0.5), "pinch overlap boundary: high equal to the lower AVWAP (5005) overlaps");
		Check(!_Av03Rules.IsPinchBar(5010, 5005, 5004.75, 5000, 10, 0.5), "pinch overlap boundary: high one tick below the lower AVWAP (5004.75) does not overlap");
		Check(_Av03Rules.IsPinchBar(5010, 5005, 5020, 4995, 10, 0.5), "pinch: a bar spanning the whole band overlaps (close anywhere)");
		Check(_Av03Rules.IsPinchBar(5010, 5010, 5010, 5010, 10, 0.5), "pinch: zero spread with high = low = both AVWAPs overlaps (equality on both sides)");
		Check(!_Av03Rules.IsPinchBar(5010, 5005, 5008, 5007, double.NaN, 0.5) && !_Av03Rules.IsPinchBar(double.NaN, 5005, 5008, 5007, 10, 0.5) && !_Av03Rules.IsPinchBar(5010, 5005, double.NaN, 5007, 10, 0.5) && !_Av03Rules.IsPinchBar(5010, 5005, 5008, double.NaN, 10, 0.5), "pinch: NaN ATR, AVWAP, high or low is not a pinch bar");
		Check(_Av03Rules.IsPinchBar(5010, 5000, 5008, 5007, 10, 1.0) && !_Av03Rules.IsPinchBar(5010, 5000, 5008, 5007, 10, 0.5), "pinch: the PinchAtr sweep axis {0.5, 1.0} widens the band");
		Check(_Av03Rules.Overlaps(5010, 5005, 5010, 5010) && _Av03Rules.Overlaps(5010, 5005, 5005, 5005) && !_Av03Rules.Overlaps(5010, 5005, 5011, 5010.25) && !_Av03Rules.Overlaps(5010, 5005, 5004.75, 5004), "overlap: equality on either side overlaps; a range wholly above or below does not");

		// break: strictly beyond the outer AVWAP + delta60
		Check(_Av03Rules.Break(1, 5011.25, 5010, 5005, 1.0) && !_Av03Rules.Break(1, 5011, 5010, 5005, 1.0), "L break: close 5011.25 > 5010 + 1 breaks; close equal to upper + delta60 (5011) is not a break");
		Check(_Av03Rules.Break(-1, 5003.75, 5010, 5005, 1.0) && !_Av03Rules.Break(-1, 5004, 5010, 5005, 1.0), "S break: close 5003.75 < 5005 - 1 breaks; close equal to lower - delta60 (5004) is not a break");
		Check(!_Av03Rules.Break(1, 5020, 5010, 5005, double.NaN), "break: NaN delta60 is no break");

		// trend: prior daily close vs SMA20; WithTrend / Both
		Check(_Av03Rules.Trend(5100, 5000) == 1 && _Av03Rules.Trend(4900, 5000) == -1 && _Av03Rules.Trend(5000, 5000) == 0, "trend: up, down, none when PrevClose == Sma200 (SMA20)");
		Check(_Av03Rules.Trend(double.NaN, 5000) == _Av03Rules.TrendNotReady && _Av03Rules.Trend(5000, double.NaN) == _Av03Rules.TrendNotReady, "trend: NaN SMA20 or prior close is not ready (warmup)");
		Check(_Av03Rules.TrendAllows(true, 1, 1) && !_Av03Rules.TrendAllows(true, 1, -1) && !_Av03Rules.TrendAllows(true, 1, 0), "L WithTrend: up allows; down and PrevClose == Sma200 skip against-trend");
		Check(_Av03Rules.TrendAllows(true, -1, -1) && !_Av03Rules.TrendAllows(true, -1, 1) && !_Av03Rules.TrendAllows(true, -1, 0), "S WithTrend: down allows; up and equal skip against-trend");
		Check(_Av03Rules.TrendAllows(false, 1, -1) && _Av03Rules.TrendAllows(false, -1, 1) && _Av03Rules.TrendAllows(false, 1, 0), "Direction Both ignores the trend");

		// entry window on the real session clock (break 2 ET close; entryOpen from the host)
		var clk = new _CmeSessionClock();
		Func<DateTime, bool, bool> win = (et, open) => _Av03Rules.InEntryWindow(clk.IsRthValueBarEt(et), (int)et.TimeOfDay.TotalMinutes, open);
		DateTime tue = new DateTime(2024, 6, 4);
		Check(!win(tue.AddHours(9), true), "window: break 2 at 09:00 ET -> outside-window");
		Check(!win(tue.AddHours(9).AddMinutes(59), true), "window: break 2 at 09:59 ET (RTH value bar, before 10:00) -> outside-window");
		Check(win(tue.AddHours(10), true), "window: break 2 at 10:00 ET -> trades");
		Check(win(tue.AddHours(15), true), "window: break 2 at 15:00 ET (the last tradeable close with the 25-minute cut-off) -> trades");
		Check(!win(tue.AddHours(15).AddMinutes(30), false), "window: entryOpen() false after the cut-off -> outside-window");
		Check(_Av03Rules.InEntryWindow(true, 16 * 60, true) && !_Av03Rules.InEntryWindow(true, 16 * 60 + 1, true) && !_Av03Rules.InEntryWindow(true, 9 * 60 + 59, true), "window: closed interval [10:00, 16:00]");
		Check(!clk.IsRthValueBarEt(tue.AddHours(19)) && !win(tue.AddHours(19), true), "window: break 2 at 19:00 ET (evening Globex, entryOpen() true) -> outside-window");
		Check(!clk.IsRthValueBarEt(tue.AddHours(20)) && !win(tue.AddHours(20), true), "window: break 2 at 20:00 ET (evening Globex, entryOpen() true) -> outside-window");
		Check(!win(tue.AddHours(17), true), "window: break 2 at 17:00 ET (after the RTH value end) -> outside-window");
		Check(!win(tue.AddHours(2), true), "window: break 2 at 02:00 ET (overnight Globex) -> outside-window");
		DateTime blackFriday = new DateTime(2024, 11, 29);
		TimeSpan early = clk.RthValueEndEt(blackFriday);
		Check(early < new TimeSpan(16, 0, 0) && win(blackFriday.AddHours(11), true) && !win(blackFriday.AddHours(14), true), "window: early close 2024-11-29 (value end " + _Av03Rules.Clock(early) + " ET): 11:00 trades, 14:00 after the RTH value end -> outside-window");
		Check(_Av03Rules.Clock(new TimeSpan(9, 5, 0)) == "09:05", "time formatting: invariant HH:mm");

		// stop, floor widening from the stored m_floorTicks, stop-beyond-entry, target, no-target
		double upper = 5010, lower = 5007.5, d = 1.0;
		double sL = _Av03Rules.StructuralStop(1, upper, lower, d), sS = _Av03Rules.StructuralStop(-1, upper, lower, d);
		Check(Near(sL, 5006.5) && Near(sS, 5011), "stop: L lower - delta60 (5006.5); S upper + delta60 (5011)");
		Check(Near(_Av03Rules.Widen(1, 5012, sL, 14 * Tick), 5006.5) && Near(_Av03Rules.Widen(-1, 5006, sS, 14 * Tick), 5011), "floor: a structural stop already beyond m_floorTicks (14) from the planned entry is kept (L 5006.5, S 5011)");
		Check(Near(_Av03Rules.Widen(1, 5012, 5011, 14 * Tick), 5008.5) && Near(_Av03Rules.Widen(-1, 5006, 5007, 14 * Tick), 5009.5), "floor: a stop closer than m_floorTicks (14) is widened to 14 ticks from the planned entry (L 5008.5, S 5009.5)");
		Check(Near(_Av03Rules.Widen(1, 5012, 5011, 0), 5011), "floor: m_floorTicks 0 (no cost row) leaves the stop unchanged");
		Check(_Av03Rules.StopBeyond(1, 5012, 5011.75, Tick) && !_Av03Rules.StopBeyond(1, 5012, 5012, Tick) && !_Av03Rules.StopBeyond(1, 5012, 5012.25, Tick), "L stop-beyond-entry: the widened stop must be >= 1 tick below the planned entry");
		Check(_Av03Rules.StopBeyond(-1, 5006, 5006.25, Tick) && !_Av03Rules.StopBeyond(-1, 5006, 5006, Tick) && !_Av03Rules.StopBeyond(-1, 5006, 5005.75, Tick), "S stop-beyond-entry: the widened stop must be >= 1 tick above the planned entry");
		Check(Near(_Av03Rules.Target(1, 5012, 11, 2.0), 5034) && Near(_Av03Rules.Target(-1, 5006, 11, 2.0), 4984), "target: planned entry +/- 2 x pinch-period range (L 5034, S 4984)");
		Check(_Av03Rules.TargetOk(Tick, Tick) && !_Av03Rules.TargetOk(0.2, Tick) && !_Av03Rules.TargetOk(0, Tick) && !_Av03Rules.TargetOk(double.NaN, Tick), "no-target: a pinch-period range below 1 tick");
		// structural stop at or beyond the planned entry while the cost-floor widening is valid: both must be tested, else proposeSize reaches _PortMM (Error SKIP size 0 (Invalid))
		foreach (int sd in new[] { 1, -1 })
		{
			string S = sd > 0 ? "L" : "S";
			double pe = sd > 0 ? 5006.5 : 5011;
			foreach (double off in new[] { 0.0, Tick, 4 * Tick })
			{
				double badStruct = pe + sd * off;   // at the entry, or past it
				double floorWide = _Av03Rules.Widen(sd, pe, badStruct, 14 * Tick);
				Check(Near(floorWide, pe - sd * 14 * Tick) && !_Av03Rules.StopBeyond(sd, pe, badStruct, Tick) && _Av03Rules.StopBeyond(sd, pe, floorWide, Tick),
					S + " stop-beyond-entry: structural stop " + _Av03Rules.Num(badStruct) + " at/beyond planned entry " + _Av03Rules.Num(pe) + " fails even though the 14-tick widened stop " + _Av03Rules.Num(floorWide) + " passes");
			}
			double goodStruct = pe - sd * 2 * Tick;
			Check(_Av03Rules.StopBeyond(sd, pe, goodStruct, Tick) && _Av03Rules.StopBeyond(sd, pe, _Av03Rules.Widen(sd, pe, goodStruct, 14 * Tick), Tick), S + " a structural stop 2 ticks beyond the planned entry passes both checks");
		}

		// rolls: SessionsToRoll / RollLead / RollFlattenDue at the 15:45 ET bar of the last session before the roll date
		var rolls = new List<DateTime> { new DateTime(2024, 6, 13) };   // Thursday roll date
		Check(_Av03Rules.SessionsToRoll(new DateTime(2024, 6, 12), rolls) == 1 && _Av03Rules.SessionsToRoll(new DateTime(2024, 6, 13), rolls) == 0
			&& _Av03Rules.SessionsToRoll(new DateTime(2024, 6, 10), rolls) == 3 && _Av03Rules.SessionsToRoll(new DateTime(2024, 6, 14), rolls) == int.MaxValue, "SessionsToRoll: 1 on the last session before the roll date, 0 on it, MaxValue after");
		Check(_Av03Rules.SessionsToRoll(new DateTime(2024, 6, 7), new List<DateTime> { new DateTime(2024, 6, 10) }) == 1, "SessionsToRoll: weekends skipped (Friday before a Monday roll = 1)");
		Check(_Av03Rules.RollLead(1, 1) && _Av03Rules.RollLead(0, 1) && !_Av03Rules.RollLead(2, 1), "roll-lead: no entry from the last session before the roll date through the roll date");
		Check(!_Av03Rules.RollFlattenDue(1, 1, 15 * 60 + 44, 1545) && _Av03Rules.RollFlattenDue(1, 1, 15 * 60 + 45, 1545) && _Av03Rules.RollFlattenDue(0, 1, 60, 1545) && !_Av03Rules.RollFlattenDue(2, 1, 16 * 60, 1545),
			"roll-flatten: due from the 15:45 ET bar of the last session before the roll date (not 15:44, not two sessions out)");

		// market entry: unfilled vs filled-and-closed on the fill bar
		Check(_Av03Rules.SentOutcome(true, 0, true) == 1, "market entry: flat with GxArmed on the next bar = unfilled (exitDisarm + unfilled)");
		Check(_Av03Rules.SentOutcome(true, 0, false) == 2, "market entry: flat with !GxArmed = filled and stopped on the fill bar (a completed trade, not unfilled)");
		Check(_Av03Rules.SentOutcome(true, 1, true) == 0 && _Av03Rules.SentOutcome(true, -1, false) == 0 && _Av03Rules.SentOutcome(false, 0, true) == 0, "market entry: in a position, or nothing sent: no check");

		// inputs
		Func<List<string>> defaults = () => _Av03Rules.InputProblems(3.0, 0.5, 5, 2, 2, 0.10, 0.10, 2.0, 2.0, 9, 0, 25);
		Check(defaults().Count == 0, "inputs: the locked defaults are valid");
		Check(_Av03Rules.InputProblems(0, 0.5, 5, 2, 2, 0.10, 0.10, 2.0, 2.0, 9, 0, 25)[0].StartsWith("AnchorK"), "inputs: AnchorK 0 rejected");
		Check(_Av03Rules.InputProblems(3, 0, 5, 2, 2, 0.10, 0.10, 2.0, 2.0, 9, 0, 25)[0].StartsWith("PinchAtr"), "inputs: PinchAtr 0 rejected");
		Check(_Av03Rules.InputProblems(3, 0.5, 0, 2, 2, 0.10, 0.10, 2.0, 2.0, 9, 0, 25)[0].StartsWith("PinchBars"), "inputs: PinchBars 0 rejected");
		Check(_Av03Rules.InputProblems(3, 0.5, 5, -1, 2, 0.10, 0.10, 2.0, 2.0, 9, 0, 25)[0].StartsWith("DeltaMinTicksLong") && _Av03Rules.InputProblems(3, 0.5, 5, 2, -1, 0.10, 0.10, 2.0, 2.0, 9, 0, 25)[0].StartsWith("DeltaMinTicksShort"), "inputs: negative DeltaMinTicks rejected per side");
		Check(_Av03Rules.InputProblems(3, 0.5, 5, 2, 2, -0.1, 0.10, 2.0, 2.0, 9, 0, 25)[0].StartsWith("DeltaAtrLong") && _Av03Rules.InputProblems(3, 0.5, 5, 2, 2, 0.10, double.NaN, 2.0, 2.0, 9, 0, 25)[0].StartsWith("DeltaAtrShort"), "inputs: negative / NaN DeltaAtr rejected per side");
		Check(_Av03Rules.InputProblems(3, 0.5, 5, 2, 2, 0.10, 0.10, 0, 2.0, 9, 0, 25)[0].StartsWith("TargetRangeMultLong") && _Av03Rules.InputProblems(3, 0.5, 5, 2, 2, 0.10, 0.10, 2.0, -1, 9, 0, 25)[0].StartsWith("TargetRangeMultShort"), "inputs: TargetRangeMult <= 0 rejected per side");
		Check(_Av03Rules.InputProblems(3, 0.5, 5, 2, 2, 0.10, 0.10, 2.0, 2.0, 0, 0, 25)[0].StartsWith("MaxHoldSessions") && _Av03Rules.InputProblems(3, 0.5, 5, 2, 2, 0.10, 0.10, 2.0, 2.0, 21, 0, 25)[0].StartsWith("MaxHoldSessions")
			&& _Av03Rules.InputProblems(3, 0.5, 5, 2, 2, 0.10, 0.10, 2.0, 2.0, 20, 0, 25).Count == 0 && _Av03Rules.InputProblems(3, 0.5, 5, 2, 2, 0.10, 0.10, 2.0, 2.0, 1, 0, 25).Count == 0, "inputs: MaxHoldSessions 1 to 20");
		Check(_Av03Rules.InputProblems(3, 0.5, 5, 2, 2, 0.10, 0.10, 2.0, 2.0, 9, 121, 25)[0].StartsWith("NewsExitMinutes") && _Av03Rules.InputProblems(3, 0.5, 5, 2, 2, 0.10, 0.10, 2.0, 2.0, 9, -1, 25)[0].StartsWith("NewsExitMinutes"), "inputs: NewsExitMinutes 0 to 120");
		Check(_Av03Rules.InputProblems(3, 0.5, 5, 2, 2, 0.10, 0.10, 2.0, 2.0, 9, 0, -1)[0].StartsWith("NoEntryMinutesBeforeFlat"), "inputs: NoEntryMinutesBeforeFlat < 0 rejected");
		Check(_Av03Rules.InputProblems(double.NaN, double.NaN, 0, -1, -1, -1, -1, 0, 0, 0, -1, -1).Count == 12, "inputs: every invalid input is named (12)");

		// AVWAP accumulator and Wilder ATR (copied from AV-01)
		var av = new _Av03Avwap();
		av.Add(5015, 5005, 5010, 100); av.Add(5010, 5000, 5005, 0);
		Check(Near(av.Value, 5010) && av.Bars == 2, "AVWAP: a bar with v = 0 adds nothing (5010 after a zero-volume bar)");
		av.Add(5010, 5000, 5005, 100);
		Check(Near(av.Value, 5007.5), "AVWAP: typical price weighted by volume ((5010 x 100 + 5005 x 100) / 200)");
		var empty = new _Av03Avwap(); empty.Add(1, 1, 1, 0);
		Check(double.IsNaN(empty.Value), "AVWAP: no volume yet is NaN (not usable)");
		var atr = new _Av03Atr(3);
		atr.Add(10, 0, 5); atr.Add(12, 2, 7);
		Check(double.IsNaN(atr.Value), "ATR: NaN before n true ranges");
		atr.Add(20, 10, 15);   // TR max(10, |20-7|, |10-7|) = 13
		Check(Near(atr.Value, 11), "ATR: seed = SMA of the first n true ranges ((10 + 10 + 13) / 3)");
		atr.Add(16, 14, 15);   // TR 2 -> (11 x 2 + 2) / 3 = 8
		Check(Near(atr.Value, 8), "ATR: Wilder smoothing after the seed");
	}
}
