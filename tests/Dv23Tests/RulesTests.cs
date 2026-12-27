using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// _Dv23Rules: the touch window, the decision bar (10:30 and 11:00 cells), inclusive / strict touch, side from the mid, stops, targets, no-target, inputs.
static partial class Program
{
	static void Rules()
	{
		// Touch window: strictly after 10:30 ET, through 16:00 ET.
		TimeSpan ib = _Dv23Rules.IbEnd;
		Check(ib == Et(10, 30), "IB end is 10:30 ET");
		Check(!_Dv23Rules.InTouchWindow(Et(10, 30), ib) && _Dv23Rules.InTouchWindow(Et(10, 31), ib) && _Dv23Rules.InTouchWindow(Et(16, 0), ib) && !_Dv23Rules.InTouchWindow(Et(16, 1), ib), "touch window (10:30, 16:00] ET: the 10:30 IB bar is excluded (N7)");

		// Decision bar (locked item 1): first 5-minute close strictly after DecisionHHMM.
		Check(!_Dv23Rules.IsDecisionBar(Et(10, 30), 1030), "1030: the 10:30 bar (last IB bar) is not the decision bar (the port allowed it)");
		for (int m = 31; m <= 34; m++) Check(!_Dv23Rules.IsDecisionBar(Et(10, m), 1030), "1030: 10:" + m + " is not a 5-minute close");
		Check(_Dv23Rules.IsDecisionBar(Et(10, 35), 1030), "1030: 10:35 is the decision bar");
		Check(!_Dv23Rules.IsDecisionBar(Et(11, 0), 1100) && !_Dv23Rules.IsDecisionBar(Et(11, 4), 1100) && _Dv23Rules.IsDecisionBar(Et(11, 5), 1100), "1100 sweep: 11:05 is the decision bar (not 11:00)");
		Check(!_Dv23Rules.IsDecisionBar(Et(10, 35), 1100), "1100 sweep: 10:35 is before the decision time");
		Check(!_Dv23Rules.IsDecisionBar(Et(16, 5), 1400) && _Dv23Rules.IsDecisionBar(Et(14, 5), 1400), "1400: 14:05 decides; nothing after 16:00 ET");
		Check(!_Dv23Rules.IsDecisionBar(new TimeSpan(10, 35, 30), 1030), "a bar stamped off the whole minute is not a 5-minute close");
		Check(_Dv23Rules.FiveMinuteClose(Et(10, 40)) && !_Dv23Rules.FiveMinuteClose(Et(10, 41)), "5-minute close by the ET minute modulo 5 (locked item 6)");

		// Touch (locked item 2): inclusive by default, strict as the port.
		const double H = 5010, L = 5000;
		Check(_Dv23Rules.Touches(5010, 5005, H, L, true) && !_Dv23Rules.Touches(5010, 5005, H, L, false), "a high exactly at IBH touches (inclusive), not strict");
		Check(_Dv23Rules.Touches(5005, 5000, H, L, true) && !_Dv23Rules.Touches(5005, 5000, H, L, false), "a low exactly at IBL touches (inclusive), not strict");
		Check(_Dv23Rules.Touches(5010.25, 5005, H, L, false) && _Dv23Rules.Touches(5005, 4999.75, H, L, false), "strict: beyond the extreme touches");
		Check(!_Dv23Rules.Touches(5009.75, 5000.25, H, L, true), "inside the IB: no touch");

		// Side from the mid (locked item 3).
		double mid = _Dv23Rules.Mid(H, L);
		Check(Near(mid, 5005), "mid = (IBH + IBL) / 2");
		Check(_Dv23Rules.SideOf(5005.25, mid, Tick) == 1 && _Dv23Rules.SideOf(5004.75, mid, Tick) == -1 && _Dv23Rules.SideOf(5005, mid, Tick) == 0, "side: above mid long, below short, at mid none");
		double mid2 = _Dv23Rules.Mid(5010.25, 5000);   // 5005.125: a half-tick mid never equals a tick price
		Check(_Dv23Rules.SideOf(5005.25, mid2, Tick) == 1 && _Dv23Rules.SideOf(5005, mid2, Tick) == -1, "half-tick mid: no at-mid on a tick price");

		// Targets and stops, both sides, both sweep values.
		foreach (int side in new[] { +1, -1 })
		{
			double t1 = _Dv23Rules.Target(side, H, L, 1, Tick);
			Check(Near(t1, side > 0 ? 5009.75 : 5000.25), S(side) + " target 1 tick inside the IB extreme (" + t1 + ")");
			Check(Near(_Dv23Rules.Target(side, H, L, 0, Tick), side > 0 ? H : L) && Near(_Dv23Rules.Target(side, H, L, 3, Tick), side > 0 ? 5009.25 : 5000.75), S(side) + " target offsets 0 and 3 ticks");
			foreach (double k in new[] { 0.25, 0.4 })
			{
				double st = _Dv23Rules.Stop(side, mid, H - L, k);
				Check(Near(st, 5005 - side * k * 10), S(side) + " stop mid -/+ " + k + " x IB (" + st + ")");
			}
			double entry = side > 0 ? 5006 : 5004;
			Check(_Dv23Rules.TargetRoom(side, entry, t1, Tick), S(side) + " target room: 3.75 points");
			Check(_Dv23Rules.TargetRoom(side, t1 - side * Tick, t1, Tick) && !_Dv23Rules.TargetRoom(side, t1 - side * 0.5 * Tick, t1, Tick) && !_Dv23Rules.TargetRoom(side, t1, t1, Tick) && !_Dv23Rules.TargetRoom(side, t1 + side * Tick, t1, Tick),
				S(side) + " target room needs at least 1 tick beyond the close");
			// Widening to the cost floor: 14 ticks = 3.5 points.
			double near = entry - side * 1.0;
			Check(Near(_Dv23Rules.Widen(side, entry, near, 14 * Tick), entry - side * 3.5) && Near(_Dv23Rules.Widen(side, entry, near, 0), near) && Near(_Dv23Rules.Widen(side, entry, entry - side * 5, 14 * Tick), entry - side * 5),
				S(side) + " cost floor widens a short stop to 14 ticks; 0 (no cost row) leaves it; a wider stop is kept");
			Check(_Dv23Rules.StopValid(side, entry, entry - side) && !_Dv23Rules.StopValid(side, entry, entry + side) && !_Dv23Rules.StopValid(side, entry, double.NaN), S(side) + " stop validity");
		}

		// Decide: the skip keys in order.
		int sd; double tg;
		Check(_Dv23Rules.Decide(false, false, 5006, H, L, Tick, 1, 1, out sd, out tg) == "no-ib" && sd == 0, "Decide: IB not ready -> no-ib");
		Check(_Dv23Rules.Decide(true, false, 5006, 5000, 5000, Tick, 1, 1, out sd, out tg) == "no-ib", "Decide: zero IB range -> no-ib");
		Check(_Dv23Rules.Decide(true, true, 5006, H, L, Tick, 1, 1, out sd, out tg) == "ib-touched" && sd == 0, "Decide: touched -> ib-touched");
		Check(_Dv23Rules.Decide(true, false, 5005, H, L, Tick, 1, 1, out sd, out tg) == "at-mid" && sd == 0, "Decide: close at mid -> at-mid (locked item 3)");
		Check(_Dv23Rules.Decide(true, false, 5006, H, L, Tick, 1, 1, out sd, out tg) == null && sd == 1 && Near(tg, 5009.75), "Decide: long above mid, target IBH - 1 tick");
		Check(_Dv23Rules.Decide(true, false, 5004, H, L, Tick, 1, 1, out sd, out tg) == null && sd == -1 && Near(tg, 5000.25), "Decide: short below mid, target IBL + 1 tick (short mirror)");
		Check(_Dv23Rules.Decide(true, false, 5009.75, H, L, Tick, 1, 1, out sd, out tg) == "no-target" && sd == 1, "Decide: long close at the target -> no-target");
		Check(_Dv23Rules.Decide(true, false, 5000.5, H, L, Tick, 1, 1, out sd, out tg) == null && sd == -1, "Decide: short close 1 tick above the target trades");
		Check(_Dv23Rules.Decide(true, false, 5000.25, H, L, Tick, 1, 1, out sd, out tg) == "no-target" && sd == -1, "Decide: short close at the target -> no-target");
		Check(_Dv23Rules.Decide(true, false, 5001.25, 5002, 5000, Tick, 1, 1, out sd, out tg) == null && sd == 1 && Near(tg, 5001.75), "Decide: narrow IB, long 2 ticks of room");
		Check(_Dv23Rules.Decide(true, false, 5001.5, 5002, 5000, Tick, 1, 1, out sd, out tg) == null && sd == 1, "Decide: narrow IB, long exactly 1 tick of room trades");
		Check(_Dv23Rules.Decide(true, false, 5001.75, 5002, 5000, Tick, 1, 1, out sd, out tg) == "no-target", "Decide: narrow IB, long close at the target -> no-target");
		Check(_Dv23Rules.Decide(true, false, 5001, 5002, 5000, Tick, 1, 1, out sd, out tg) == "at-mid", "Decide: narrow IB, close at mid -> at-mid");
		Check(_Dv23Rules.Decide(true, false, 5001.5, 5002, 5000, Tick, 0, 1, out sd, out tg) == null && Near(tg, 5002), "Decide: TargetOffsetTicksLong 0 -> target at IBH");

		// Inputs.
		Check(_Dv23Rules.InputProblems(1030, 0.25, 0.25, 1, 1, 0, 25).Count == 0 && _Dv23Rules.InputProblems(1400, 0.4, 0.4, 0, 0, 120, 0).Count == 0, "inputs: the defaults and the range edges are valid");
		foreach (int bad in new[] { 1029, 1401, 1060, 930, -1, 2400 })
			Check(_Dv23Rules.InputProblems(bad, 0.25, 0.25, 1, 1, 0, 25).Count == 1, "inputs: DecisionHHMM " + bad + " is invalid");
		Check(_Dv23Rules.InputProblems(1030, 0, 0.25, 1, 1, 0, 25).Count == 1 && _Dv23Rules.InputProblems(1030, 0.25, -0.1, 1, 1, 0, 25).Count == 1 && _Dv23Rules.InputProblems(1030, double.NaN, 0.25, 1, 1, 0, 25).Count == 1, "inputs: StopIb must be > 0");
		Check(_Dv23Rules.InputProblems(1030, 0.25, 0.25, -1, 1, 0, 25).Count == 1 && _Dv23Rules.InputProblems(1030, 0.25, 0.25, 1, -1, 0, 25).Count == 1, "inputs: TargetOffsetTicks must be >= 0");
		Check(_Dv23Rules.InputProblems(1030, 0.25, 0.25, 1, 1, 121, 25).Count == 1 && _Dv23Rules.InputProblems(1030, 0.25, 0.25, 1, 1, -1, 25).Count == 1 && _Dv23Rules.InputProblems(1030, 0.25, 0.25, 1, 1, 0, -1).Count == 1, "inputs: NewsExitMinutes 0..120, NoEntryMinutesBeforeFlat >= 0");
		Check(_Dv23Rules.Num(double.NaN) == "NaN" && _Dv23Rules.Num(5005.125) == "5005.125", "Num: invariant, NaN");
	}
}
