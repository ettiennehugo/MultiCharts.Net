using System;
using PowerLanguage.Function;

// Spec 15 section 4 steps 1, 3, 5-8 and section 5 (attempts): the day's composite nodes, the first qualifying rejection only, one trade per day for
// both sides together, and the vetoed or gate-blocked first signal that still uses the day (locked, section 14 item 6).
static partial class Program
{
	static void Attempts()
	{
		DateTime d1 = new DateTime(2024, 6, 3), d2 = new DateTime(2024, 6, 4);
		double dL = Tick, dS = Tick;
		double[] lvnLow = { 5000, 4990 }, lvnHigh = { 5004, 4992 }, hvnLow = { 5008 }, hvnHigh = { 5009 };

		var a = new _Ps22Attempt();
		int z;
		Check(!a.HasLevels && !a.Used && a.LvnLow.Length == 0 && a.HvnHigh.Length == 0, "new record: no levels, day unused");
		Check(a.Check(5007, 5003.5, 5006, 5006, dL, dS, 0.5, 0.5, out z) == 0 && z == -1, "no levels (warmup / no-composite / splice day): nothing qualifies");
		Check(a.Roll(d1) && !a.Roll(d1), "roll: the first bar of a day resets, the same day does not");
		a.SetLevels(lvnLow, lvnHigh, hvnLow, hvnHigh);
		Check(a.HasLevels && a.LvnLow.Length == 2 && a.HvnLow.Length == 1, "levels: the day's composite LVN and HVN nodes are kept");
		Check(a.Check(5007, 5004.25, 5006, 5006, dL, dS, 0.5, 0.5, out z) == 0, "first bar: a 5-minute bar that never trades into the LVN is not a signal");
		Check(a.Check(5007, 5003.5, 5006, 5006, dL, dS, 0.5, 0.5, out z) == +1 && z == 0 && !a.Used, "first rejection: the long rejection of LVN 0's upper edge qualifies; Check alone does not use the day");
		a.Spend();
		Check(a.Used && a.Check(5007, 5003.5, 5006, 5006, dL, dS, 0.5, 0.5, out z) == +1 && a.Used, "one trade per day: later rejections still qualify but the day stays used (attempt-used)");
		Check(a.Check(5000.5, 4997, 4998, 4998, dL, dS, 0.5, 0.5, out z) == -1 && z == 0 && a.Used, "both sides together: a later short rejection at z.low finds the day used");
		Check(a.Roll(d2) && !a.Used && !a.HasLevels && a.LvnLow.Length == 0, "a new day gives a new attempt and clears yesterday's levels");

		// Vetoed or gate-blocked first signal (locked, section 14 item 6): the caller spends on the first qualifying rejection before the veto, Side and
		// the gates, so a blocked first signal leaves no second chance that day.
		var g = new _Ps22Attempt(); g.Roll(d1); g.SetLevels(lvnLow, lvnHigh, hvnLow, hvnHigh);
		int first = g.Check(5007, 5003.5, 5006, 5006, dL, dS, 0.5, 0.5, out z);
		if (first != 0) g.Spend();   // the gate (roll window, blackout, news, cut-off, side-off, size-0) then blocks the entry
		Check(first == +1 && g.Used && g.Check(5007, 5003.5, 5006, 5006, dL, dS, 0.5, 0.5, out z) == +1 && g.Used, "gate-blocked first signal: the day is used, a later rejection is attempt-used");
		var v = new _Ps22Attempt(); v.Roll(d1); v.SetLevels(lvnLow, lvnHigh, hvnLow, hvnHigh);
		int vs = v.Check(5007, 5003.5, 5006, 5006, dL, dS, 0.5, 0.5, out z);
		double stop = _Ps22Rules.Widen(vs, 5006, _Ps22Rules.BarStop(vs, 5007, 5003.5, 1, Tick), 14 * Tick), tgt = _Ps22Rules.Target(vs, 5006, stop, 1.0);
		bool vetoed = _Ps22Rules.Vetoed(vs, 5006, tgt, v.HvnLow, v.HvnHigh);
		v.Spend();
		Check(vs == +1 && Near(tgt, 5009.5) && vetoed && v.Used, "HVN-vetoed first signal: the 1 R target 5009.5 lies beyond the HVN ceiling 5008, the signal is vetoed and uses the day");

		// Nearest LVN through the record, short mirror and a bar that rejects both sides.
		var n = new _Ps22Attempt(); n.Roll(d1); n.SetLevels(new double[] { 5000, 5005 }, new double[] { 5004, 5005.5 }, new double[0], new double[0]);
		Check(n.Check(5009, 5003, 5008, 5008, dL, dS, 0.5, 0.5, out z) == +1 && z == 1, "nearest: the record picks the LVN edge nearest the close (index 1), not list order");
		var s = new _Ps22Attempt(); s.Roll(d1); s.SetLevels(new double[] { 5000 }, new double[] { 5004 }, null, null);
		Check(s.Check(5000.5, 4997, 4998, 4998, dL, dS, 0.5, 0.5, out z) == -1 && z == 0 && s.HvnLow.Length == 0, "S: the short rejection of z.low; null HVN lists are empty");
		var b = new _Ps22Attempt(); b.Roll(d1); b.SetLevels(new double[] { 4990, 5010 }, new double[] { 4995, 5012 }, null, null);
		// prev close 5000 sits between LVN A's high 4995 and LVN B's low 5010; the bar (h 5011, l 4994, c 5002.5 = mid) wicks into both and closes between them.
		Check(_Ps22Rules.RejectsLong(5011, 4994, 5002.5, 5000, 4995, dL, 0.5) && _Ps22Rules.RejectsShort(5011, 4994, 5002.5, 5000, 5010, dS, 0.5) && b.Check(5011, 4994, 5002.5, 5000, dL, dS, 0.5, 0.5, out z) == +1 && z == 0,
			"both sides on one bar (close exactly at the mid): long first, as the port");
	}
}
