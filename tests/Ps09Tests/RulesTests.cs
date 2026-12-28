using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// _Ps09Rules (spec 19 sections 3, 4, 5, 5a, 8, 9): the C-bar clock, the penetration in both cells (I6), the failure test (close strictly back inside,
// both-sides), the trigger / stop / target, the cost floor, no-target, the 12:00 expiry, the C-extreme cancel, the 13:30 time stop and TIME label,
// the Side filter, the input validation (EntryEndHHMM < TimeStopHHMM) and the invariant HH:mm format.
static partial class Program
{
	static void Rules()
	{
		// Section 3: the C bar is the closed Data2 bar stamped RthStart + 90 min (11:00 ET); no-c-bar from the 11:05 ET RTH Data1 bar.
		Check(_Ps09Rules.CBarEnd(RthStart) == Et(11, 0), "C bar ends RthStart + 90 min = 11:00 ET");
		Check(_Ps09Rules.IsCBar(Et(11, 0), RthStart) && !_Ps09Rules.IsCBar(Et(10, 30), RthStart) && !_Ps09Rules.IsCBar(Et(11, 30), RthStart) && !_Ps09Rules.IsCBar(Et(10, 59), RthStart),
			"only the Data2 bar stamped 11:00 is the C bar (not the 10:30 IB bar or the 11:30 bar)");
		Check(_Ps09Rules.IsCBar(Et(10, 0), new TimeSpan(8, 30, 0)), "a later-moved RthStart moves the C bar with it (RthStart + 90)");
		Check(!_Ps09Rules.CBarOverdue(true, Et(11, 4), RthStart) && _Ps09Rules.CBarOverdue(true, Et(11, 5), RthStart) && _Ps09Rules.CBarOverdue(true, Et(12, 0), RthStart),
			"no-c-bar is declared on the first RTH Data1 bar at or after 11:05 ET");
		Check(!_Ps09Rules.CBarOverdue(false, Et(18, 5), RthStart), "no-c-bar is never declared on an evening (non-RTH) bar");

		// Section 4 step 3 (I6): pen in both cells.
		Check(Near(_Ps09Rules.Penetration(false, 2, 0.25, 9.75, Tick), 0.5), "Delta cell: 2 ticks = 0.50 on ES");
		Check(Near(_Ps09Rules.Penetration(false, 3, 0.25, 9.75, Tick), 0.75), "Delta cell: DeltaTicks scales the pen");
		Check(Near(_Ps09Rules.Penetration(true, 2, 0.25, 9.75, Tick), 2.5), "IbFraction cell (I6 example): 0.25 x 9.75 = 2.4375 -> 10 ticks = 2.50");
		Check(Near(_Ps09Rules.Penetration(true, 2, 0.25, 10.0, Tick), 2.5), "IbFraction cell: an exact whole-tick 2.50 stays 10 ticks");
		Check(Near(_Ps09Rules.Penetration(true, 2, 0.25, 10.25, Tick), 2.75), "IbFraction cell: 2.5625 -> 11 ticks = 2.75 (rounded up)");
		Check(Near(_Ps09Rules.Penetration(true, 2, 0.25, 0.5, Tick), 0.25), "IbFraction cell: at least 1 tick (0.125 -> 1 tick)");
		Check(Near(_Ps09Rules.Penetration(true, 2, 0.1, 7.5, Tick), 0.75), "IbFraction cell: 0.1 x 7.5 / 0.25 = 3 (binary 3.0000000000000004) stays 3 ticks, no extra tick from rounding");
		Check(Near(_Ps09Rules.Penetration(true, 2, 0.25, 0.97, 0.01), 0.25), "IbFraction cell on a 0.01 tick: 0.2425 -> 25 ticks = 0.25");
		Check(Near(_Ps09Rules.Penetration(true, 2, 1.0, 9.75, Tick), 9.75), "IbFraction cell: PenIb 1 = the whole IB");

		// Section 4 step 4 / 5a: the failure test. IB [5000, 5010], pen 0.50 each side.
		double ibH = 5010, ibL = 5000, pen = 0.5;
		int side;
		Check(_Ps09Rules.Failure(5010.5, 5004, 5008, ibH, ibL, pen, pen, Tick, out side) == null && side == -1, "upside failure: cHigh = IBH + pen exactly qualifies (short)");
		Check(_Ps09Rules.Failure(5010.25, 5004, 5008, ibH, ibL, pen, pen, Tick, out side) == "no-failure" && side == 0, "upside: one tick less than IBH + pen does not qualify");
		Check(_Ps09Rules.Failure(5012, 5004, 5010, ibH, ibL, pen, pen, Tick, out side) == "no-failure", "upside: a close at IBH is not back inside");
		Check(_Ps09Rules.Failure(5012, 5004, 5011, ibH, ibL, pen, pen, Tick, out side) == "no-failure", "upside: a close above IBH is not back inside");
		Check(_Ps09Rules.Failure(5012, 4999.75, 5000, ibH, ibL, pen, pen, Tick, out side) == "no-failure", "upside: a close at the far edge IBL is not back inside");
		Check(_Ps09Rules.Failure(5012, 4998, 4999, ibH, ibL, pen, pen, Tick, out side) == "no-failure", "a close beyond the far IB edge is not back inside");
		Check(_Ps09Rules.Failure(5012, 5006, 5009.75, ibH, ibL, pen, pen, Tick, out side) == null && side == -1, "upside: a close one tick inside IBH is back inside");
		Check(_Ps09Rules.Failure(5006, 4999.5, 5002, ibH, ibL, pen, pen, Tick, out side) == null && side == +1, "downside failure: cLow = IBL - pen exactly qualifies (long)");
		Check(_Ps09Rules.Failure(5006, 4999.75, 5002, ibH, ibL, pen, pen, Tick, out side) == "no-failure", "downside: one tick less deep does not qualify");
		Check(_Ps09Rules.Failure(5006, 4998, 5000.25, ibH, ibL, pen, pen, Tick, out side) == null && side == +1, "downside: a close one tick inside IBL is back inside");
		Check(_Ps09Rules.Failure(5011, 4999, 5005, ibH, ibL, pen, pen, Tick, out side) == "both-sides" && side == 0, "both edges failed on one bar: both-sides (locked item 3)");
		Check(_Ps09Rules.Failure(5011, 4999.75, 5005, ibH, ibL, pen, 0.5, Tick, out side) == null && side == -1, "only the upside reached its pen: short, not both-sides");
		Check(_Ps09Rules.Failure(5010.5, 5004, 5008, ibH, ibL, 0.75, pen, Tick, out side) == "no-failure", "the short pen (DeltaTicksShort / PenIbShort) applies to the upside edge");
		Check(_Ps09Rules.Failure(5006, 4999.5, 5002, ibH, ibL, pen, 0.75, Tick, out side) == "no-failure", "the long pen (DeltaTicksLong / PenIbLong) applies to the downside edge");
		Check(_Ps09Rules.Failure(5008, 5002, 5005, ibH, ibL, pen, pen, Tick, out side) == "no-failure", "a C bar inside the IB: no-failure");
		Check(_Ps09Rules.Failure(70.14, 70.01, 70.05, 70.12, 70.0, 0.02, 0.02, 0.01, out side) == null && side == -1, "0.01 tick: cHigh exactly IBH + pen qualifies despite binary sums");
		Check(_Ps09Rules.Failure(70.13, 70.01, 70.05, 70.12, 70.0, 0.02, 0.02, 0.01, out side) == "no-failure", "0.01 tick: one tick short does not");

		// Section 4 step 5 / 5 / 5a: trigger, structural stop, target.
		Check(Near(_Ps09Rules.Trigger(-1, 5010.5, 5004, Tick), 5003.75) && Near(_Ps09Rules.Trigger(+1, 5006, 4999.5, Tick), 5006.25), "trigger: sell-stop 1 tick under the C low; buy-stop 1 tick above the C high (locked item 2)");
		Check(Near(_Ps09Rules.StructuralStop(-1, 5010.5, 5004, Tick), 5010.75) && Near(_Ps09Rules.StructuralStop(+1, 5006, 4999.5, Tick), 4999.25), "stop: C high + 1 tick (short); C low - 1 tick (long)");
		Check(Near(_Ps09Rules.Target(-1, false, ibH, ibL), 5005) && Near(_Ps09Rules.Target(+1, false, ibH, ibL), 5005), "IbMid target: (IBH + IBL) / 2 both sides");
		Check(Near(_Ps09Rules.Target(-1, true, ibH, ibL), 5000) && Near(_Ps09Rules.Target(+1, true, ibH, ibL), 5010), "OppositeEdge target: IBL for a short, IBH for a long");
		Check(_Ps09Rules.TargetOk(-1, 5005, 5005.25, Tick) && !_Ps09Rules.TargetOk(-1, 5005, 5005, Tick) && !_Ps09Rules.TargetOk(-1, 5005, 5004, Tick), "short no-target: the target must be at least 1 tick below the planned entry");
		Check(_Ps09Rules.TargetOk(+1, 5005, 5004.75, Tick) && !_Ps09Rules.TargetOk(+1, 5005, 5005, Tick) && !_Ps09Rules.TargetOk(+1, 5005, 5006.25, Tick), "long no-target: the target must be at least 1 tick above the planned entry");
		Check(!_Ps09Rules.TargetOk(-1, double.NaN, 5004, Tick), "no-target on a NaN target");

		// Section 5: cost floor (14 ticks on ES) and stop side.
		Check(Near(_Ps09Rules.Widen(-1, 5003.75, 5005, 14 * Tick), 5007.25) && Near(_Ps09Rules.Widen(-1, 5003.75, 5010.75, 14 * Tick), 5010.75), "short floor: widened to 14 ticks above the entry only when shorter");
		Check(Near(_Ps09Rules.Widen(+1, 5006.25, 5005, 14 * Tick), 5002.75) && Near(_Ps09Rules.Widen(+1, 5006.25, 4999.25, 14 * Tick), 4999.25), "long floor: widened to 14 ticks below the entry only when shorter");
		Check(Near(_Ps09Rules.Widen(-1, 5003.75, 5005, 0), 5005), "no cost row (floor 0): the stop is unchanged (Ettienne 2026-12-20)");
		Check(_Ps09Rules.StopValid(-1, 5003.75, 5010.75) && !_Ps09Rules.StopValid(-1, 5003.75, 5003.5) && _Ps09Rules.StopValid(+1, 5006.25, 4999.25) && !_Ps09Rules.StopValid(+1, 5006.25, double.NaN), "stop on the protective side");

		// Section 5 pending lifecycle: 12:00 expiry (resend on 12:00, cancel from 12:01) and the C-extreme cancel.
		Check(!_Ps09Rules.Expired(Et(11, 0), 1200) && !_Ps09Rules.Expired(Et(12, 0), 1200) && _Ps09Rules.Expired(Et(12, 1), 1200), "expiry: the 12:00 bar still re-sends, 12:01 cancels");
		Check(_Ps09Rules.Invalidated(-1, 5010.75, 5010.5, 5004) && !_Ps09Rules.Invalidated(-1, 5010.5, 5010.5, 5004) && !_Ps09Rules.Invalidated(-1, 5003, 5010.5, 5004), "short invalidated only on a Data1 close above the C high");
		Check(_Ps09Rules.Invalidated(+1, 4999.25, 5006, 4999.5) && !_Ps09Rules.Invalidated(+1, 4999.5, 5006, 4999.5) && !_Ps09Rules.Invalidated(+1, 5007, 5006, 4999.5), "long invalidated only on a Data1 close below the C low");

		// Section 5: the 13:30 time stop and the TIME label.
		Check(!_Ps09Rules.TimeStopDue(Et(13, 29), 1330) && _Ps09Rules.TimeStopDue(Et(13, 30), 1330) && _Ps09Rules.TimeStopDue(Et(14, 0), 1330), "time stop due at or after 13:30 ET");
		Check(_Ps09Rules.ExitLabel("INVALIDATE", Et(13, 31), 1330) == "TIME" && _Ps09Rules.ExitLabel("INVALIDATE", Et(12, 10), 1330) == "INVALIDATE" && _Ps09Rules.ExitLabel("STOP", Et(13, 31), 1330) == "STOP"
			&& _Ps09Rules.ExitLabel("FLATBY", Et(15, 56), 1330) == "FLATBY", "EXIT label: INVALIDATE at or after TimeStopHHMM is TIME; other reasons pass through");

		// Side.
		Check(!_Ps09Rules.SideOff(+1, true, true) && !_Ps09Rules.SideOff(-1, true, true), "Both: neither side off");
		Check(_Ps09Rules.SideOff(-1, true, false) && !_Ps09Rules.SideOff(+1, true, false), "LongOnly: the short (upside failure) is off");
		Check(_Ps09Rules.SideOff(+1, false, true) && !_Ps09Rules.SideOff(-1, false, true), "ShortOnly: the long (downside failure) is off");

		// Section 8.1 validation.
		Check(_Ps09Rules.InputProblems(2, 2, 0.25, 0.25, 1200, 1330, 0, 25).Count == 0, "defaults validate");
		Check(_Ps09Rules.InputProblems(0, 2, 0.25, 0.25, 1200, 1330, 0, 25).Count == 1 && _Ps09Rules.InputProblems(2, 0, 0.25, 0.25, 1200, 1330, 0, 25).Count == 1, "DeltaTicksLong / DeltaTicksShort >= 1");
		Check(_Ps09Rules.InputProblems(2, 2, 0, 0.25, 1200, 1330, 0, 25).Count == 1 && _Ps09Rules.InputProblems(2, 2, 0.25, 1.01, 1200, 1330, 0, 25).Count == 1 && _Ps09Rules.InputProblems(2, 2, 1, 1, 1200, 1330, 0, 25).Count == 0
			&& _Ps09Rules.InputProblems(2, 2, double.NaN, 0.25, 1200, 1330, 0, 25).Count == 1 && _Ps09Rules.InputProblems(2, 2, 25, 0.25, 1200, 1330, 0, 25).Count == 1, "PenIbLong / PenIbShort in (0, 1] (fractions, never 0-100)");
		Check(_Ps09Rules.InputProblems(2, 2, 0.25, 0.25, 1100, 1330, 0, 25).Count == 1 && _Ps09Rules.InputProblems(2, 2, 0.25, 0.25, 1101, 1330, 0, 25).Count == 0 && _Ps09Rules.InputProblems(2, 2, 0.25, 0.25, 1160, 1330, 0, 25).Count == 1, "EntryEndHHMM a valid HHMM after 1100");
		Check(_Ps09Rules.InputProblems(2, 2, 0.25, 0.25, 1200, 1530, 0, 25).Count == 1 && _Ps09Rules.InputProblems(2, 2, 0.25, 0.25, 1200, 1529, 0, 25).Count == 0 && _Ps09Rules.InputProblems(2, 2, 0.25, 0.25, 1059, 1100, 0, 25).Count == 2, "TimeStopHHMM a valid HHMM in (1100, 1530)");
		List<string> order = _Ps09Rules.InputProblems(2, 2, 0.25, 0.25, 1330, 1330, 0, 25);
		Check(order.Count == 1 && order[0].Contains("EntryEndHHMM(1330) must be before TimeStopHHMM(1330)") && _Ps09Rules.InputProblems(2, 2, 0.25, 0.25, 1400, 1330, 0, 25).Count == 1, "EntryEndHHMM < TimeStopHHMM validation (spec 19 section 8.1)");
		Check(_Ps09Rules.InputProblems(2, 2, 0.25, 0.25, 1200, 1330, -1, 25).Count == 1 && _Ps09Rules.InputProblems(2, 2, 0.25, 0.25, 1200, 1330, 121, 25).Count == 1 && _Ps09Rules.InputProblems(2, 2, 0.25, 0.25, 1200, 1330, 120, 25).Count == 0, "NewsExitMinutes 0 to 120");
		Check(_Ps09Rules.InputProblems(2, 2, 0.25, 0.25, 1200, 1330, 0, -1).Count == 1 && _Ps09Rules.InputProblems(2, 2, 0.25, 0.25, 1200, 1330, 0, 0).Count == 0, "NoEntryMinutesBeforeFlat >= 0");

		// Section 9 (I8): invariant HH:mm; Num.
		Check(_Ps09Rules.Clock(Et(11, 0)) == "11:00" && _Ps09Rules.Clock(Et(9, 5)) == "09:05", "Clock prints ET HH:mm with the invariant culture");
		Check(_Ps09Rules.Num(double.NaN) == "NaN" && _Ps09Rules.Num(5003.75) == "5003.75" && _Ps09Rules.Num(double.PositiveInfinity) == "+inf", "Num formats invariant numbers");
		Check(_Ps09Rules.ValidHhmm(1200) && !_Ps09Rules.ValidHhmm(1260) && !_Ps09Rules.ValidHhmm(2400) && _Ps09Rules.Hhmm(1330) == Et(13, 30), "HHMM helpers");
	}
}
