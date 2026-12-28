using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// _A214Rules (spec 41 sections 3-5, 7, 8): DaysBelow, the SMA slope, the structural stop, the floor widening from the planned entry, stop-beyond-entry,
// the 2 R target, the RTH-open wait, the splice test, the AV-01 roll helpers and the input validation.
static partial class Program
{
	static List<double> Rising(int n, double start, double step)
	{
		var l = new List<double>();
		for (int i = 0; i < n; i++) l.Add(start + (n - 1 - i) * step);   // newest first
		return l;
	}

	static void Rules()
	{
		Check(_A214Rules.DaysBelowCount(false) == 2 && _A214Rules.DaysBelowCount(true) == 3, "DaysBelow: Two = 2, Three = 3");

		// SMA slope
		Check(_A214Rules.Slope(Rising(20, 100, 1)) == -1 && _A214Rules.Slope(null) == -1, "slope: fewer than 21 closes is warmup");
		Check(_A214Rules.Slope(Rising(21, 100, 1)) == 0, "slope: rising closes, the latest SMA strictly above the previous day's SMA");
		Check(_A214Rules.Slope(Rising(21, 100, -1)) == 1, "slope: falling closes, trend-down");
		var flat = new List<double>(); for (int i = 0; i < 21; i++) flat.Add(100);
		Check(_A214Rules.Slope(flat) == 1, "slope: equal SMAs are not strictly above (trend-down)");
		// latest 20 equal, the oldest close lower: SMA latest = 100, previous = (19 x 100 + 90) / 20 < 100 -> up
		var edge = new List<double>(); for (int i = 0; i < 20; i++) edge.Add(100); edge.Add(90);
		Check(_A214Rules.Slope(edge) == 0, "slope: the previous SMA includes the close 21 days back");

		// structural stop
		Check(Near(_A214Rules.StructuralStop(5000, 0.1, 40), 4996), "structural stop: lowest low of the below days - 0.1 x ATR20d");
		Check(Near(_A214Rules.StructuralStop(5000, 0, 40), 5000), "structural stop: buffer 0 leaves the lowest low");

		// floor widening from the planned entry (Rev 1.1 G8)
		Check(Near(_A214Rules.Widen(5010, 4996, 14 * Tick), 4996), "widen: a structural stop wider than the floor is unchanged");
		Check(Near(_A214Rules.Widen(5010, 5009, 14 * Tick), 5006.5), "widen: a short stop is widened to 14 ticks below the planned entry");
		Check(Near(_A214Rules.Widen(5010, 5009, 0), 5009), "widen: no cost row (floor 0) leaves the stop unchanged");
		Check(Near(_A214Rules.Widen(5000, 5009, 14 * Tick), 4996.5), "widen: measured from the planned entry at the open, not the signal close");

		// stop-beyond-entry
		Check(_A214Rules.StopBeyondEntryOk(5010, 4996) && !_A214Rules.StopBeyondEntryOk(4996, 4996) && !_A214Rules.StopBeyondEntryOk(4990, 4996), "stop-beyond-entry: the planned entry must be strictly above the widened stop");

		// target
		Check(Near(_A214Rules.Target(5010, 4996, 2.0), 5038), "target: planned entry + 2 R, R = planned entry - widened stop");
		Check(Near(_A214Rules.Target(5010, 5006.5, 2.0) - 5010, 7), "target: 2 R from the widened stop");

		// RTH-open wait
		DateTime day = new DateTime(2024, 6, 4);
		TimeSpan rth = new TimeSpan(9, 30, 0);
		Check(_A214Rules.BeforeRthOpen(new DateTime(2024, 6, 3, 18, 0, 0), day, rth), "RTH open: the 18:00 ET Globex reopen (previous ET date) waits");
		Check(_A214Rules.BeforeRthOpen(new DateTime(2024, 6, 4, 3, 0, 0), day, rth) && _A214Rules.BeforeRthOpen(new DateTime(2024, 6, 4, 9, 29, 0), day, rth), "RTH open: overnight and 09:29 ET bars wait");
		Check(!_A214Rules.BeforeRthOpen(new DateTime(2024, 6, 4, 9, 30, 0), day, rth), "RTH open: the bar stamped 09:30 ET is the entry bar");

		// splice test
		Check(_A214Rules.CrossesRoll(100, 500, new List<int> { 300 }), "setup-crosses-roll: a ResetBars entry between the first below bar and the current bar");
		Check(!_A214Rules.CrossesRoll(100, 500, new List<int> { 100, 501 }), "setup-crosses-roll: a splice on the first below bar or after the current bar does not span");
		Check(_A214Rules.CrossesRoll(100, 500, new List<int> { 500 }), "setup-crosses-roll: a splice on the current bar spans (r <= current)");
		Check(!_A214Rules.CrossesRoll(-1, 500, new List<int> { 300 }) && !_A214Rules.CrossesRoll(100, 500, null), "setup-crosses-roll: no below day or no ResetBars");

		// AV-01 roll helpers
		var rolls = new List<DateTime> { new DateTime(2024, 6, 13), new DateTime(2024, 9, 12) };   // Thursday
		Check(_A214Rules.SessionsToRoll(new DateTime(2024, 6, 13), rolls) == 0, "SessionsToRoll: 0 on the roll date");
		Check(_A214Rules.SessionsToRoll(new DateTime(2024, 6, 12), rolls) == 1, "SessionsToRoll: 1 on the last session before the roll date");
		Check(_A214Rules.SessionsToRoll(new DateTime(2024, 6, 7), rolls) == 4, "SessionsToRoll: weekends skipped (Friday -> Thursday)");
		Check(_A214Rules.SessionsToRoll(new DateTime(2024, 6, 14), rolls) == 64, "SessionsToRoll: the next roll date after the roll");
		Check(_A214Rules.SessionsToRoll(new DateTime(2024, 6, 14), null) == int.MaxValue, "SessionsToRoll: no roll table, int.MaxValue");
		Check(_A214Rules.RollLead(1, 1) && _A214Rules.RollLead(0, 1) && !_A214Rules.RollLead(2, 1), "RollLead: no entry from the last session before the roll date through the roll date");
		Check(!_A214Rules.RollFlattenDue(1, 1, 15 * 60 + 44, 1545), "RollFlattenDue: 15:44 ET of the last session before the roll holds");
		Check(_A214Rules.RollFlattenDue(1, 1, 15 * 60 + 45, 1545), "RollFlattenDue: the 15:45 ET bar of the last session before the roll date flattens");
		Check(_A214Rules.RollFlattenDue(0, 1, 9 * 60, 1545) && !_A214Rules.RollFlattenDue(2, 1, 15 * 60 + 50, 1545), "RollFlattenDue: due on the roll date, not two sessions before");
		Check(_A214Rules.Minutes(1545) == 945, "Minutes: 1545 = 945 minutes");

		// inputs
		Check(_A214Rules.InputProblems(true, 0.1, 2.0, 6).Count == 0, "inputs: the locked defaults are valid");
		Check(_A214Rules.InputProblems(true, 0, 2.0, 1).Count == 0, "inputs: StopAtrBuffer 0 and MaxHoldSessions 1 are valid");
		Check(_A214Rules.InputProblems(false, 0.1, 2.0, 6).Count == 1, "inputs: undefined DaysBelow");
		Check(_A214Rules.InputProblems(true, -0.1, 2.0, 6).Count == 1 && _A214Rules.InputProblems(true, double.NaN, 2.0, 6).Count == 1, "inputs: StopAtrBuffer < 0 or NaN");
		Check(_A214Rules.InputProblems(true, 0.1, 0, 6).Count == 1 && _A214Rules.InputProblems(true, 0.1, -1, 6).Count == 1, "inputs: TargetR <= 0");
		Check(_A214Rules.InputProblems(true, 0.1, 2.0, 0).Count == 1, "inputs: MaxHoldSessions < 1");
		Check(_A214Rules.Num(double.NaN) == "NaN" && _A214Rules.Num(1.5) == "1.5", "Num: invariant formatting");
	}
}
