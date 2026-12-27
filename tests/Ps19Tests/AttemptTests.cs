using System;
using PowerLanguage.Function;

// Spec 13 section 4 steps 1, 3, 5 and section 5 (attempts): the day's levels, the first qualifying close only, one trade per day for both sides
// together, and the gate-blocked first signal that still uses the day (locked, section 14 item 5).
static partial class Program
{
	static void Attempts()
	{
		DateTime d1 = new DateTime(2024, 6, 3), d2 = new DateTime(2024, 6, 4);
		const double H = 5010, Lo = 4980, dL = 0.5, dS = 0.5;

		var a = new _Ps19Attempt();
		Check(double.IsNaN(a.LevelHigh) && double.IsNaN(a.LevelLow) && !a.Used, "new record: no levels, day unused");
		Check(a.Roll(d1) && !a.Roll(d1), "roll: the first bar of a day resets, the same day does not");
		a.SetLevels(H, Lo);
		Check(a.Check(5005, dL, dS) == 0 && a.Check(5010.25, dL, dS) == 0, "first close: inside or short of L + delta is not a signal");
		Check(a.Check(5010.5, dL, dS) == +1 && !a.Used, "first close: the long close at L + delta qualifies; Check alone does not use the day");
		a.Spend();
		Check(a.Used && a.Check(5012, dL, dS) == +1 && a.Used, "one trade per day: later qualifying closes still qualify but the day stays used (attempt-used)");
		Check(a.Check(4979, dL, dS) == -1 && a.Used, "both sides together: a later short qualifying close finds the day used");
		Check(a.Roll(d2) && !a.Used && double.IsNaN(a.LevelHigh), "a new day gives a new attempt and clears yesterday's levels");

		// Gate-blocked first signal (locked, section 14 item 5): the caller spends on the first qualifying close before the gates, so a blocked
		// first signal leaves no second chance that day.
		var g = new _Ps19Attempt(); g.Roll(d1); g.SetLevels(H, Lo);
		int first = g.Check(5011, dL, dS);
		if (first != 0) g.Spend();   // the gate (roll window, blackout, news, cut-off, side-off, size-0) then blocks the entry
		Check(first == +1 && g.Used && g.Check(5013, dL, dS) == +1 && g.Used, "gate-blocked first signal: the day is used, a later qualifying close is attempt-used");

		// Short mirror and one-sided days.
		var s = new _Ps19Attempt(); s.Roll(d1); s.SetLevels(double.NaN, Lo);
		Check(s.Check(5050, dL, dS) == 0 && s.Check(4979.5, dL, dS) == -1, "S: only the short level today; close at L - delta qualifies");
		var l = new _Ps19Attempt(); l.Roll(d1); l.SetLevels(H, double.NaN);
		Check(l.Check(4900, dL, dS) == 0 && l.Check(5010.5, dL, dS) == +1, "L: only the long level today; far below the prior low is not a short signal");
		var none = new _Ps19Attempt(); none.Roll(d1); none.SetLevels(double.NaN, double.NaN);
		Check(none.Check(6000, dL, dS) == 0 && none.Check(4000, dL, dS) == 0, "no level today: nothing qualifies");
	}
}
