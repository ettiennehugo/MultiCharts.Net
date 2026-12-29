using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// The pure _Sw04Rules (spec 52 sections 4, 5, 5a, 8.1) from the real sandbox file, plus the decision bar and the POC-exit bar on the real _CmeSessionClock
// (IsRthValueBarEt, RthValueEndEt with early closes). Long and short separately.
static partial class Program
{
	static void Rules()
	{
		TimeSpan rth = new TimeSpan(9, 30, 0);
		// Decision bar (section 4 / 7, locked item 4): the first RTH value bar, ET close 09:31.
		Check(_Sw04Rules.DecisionTime(rth) == new TimeSpan(9, 31, 0), "decision time = RTH start + 1 minute (09:31 ET)");
		Check(_Sw04Rules.Decision(true, new TimeSpan(9, 31, 0), rth, false) == ESw04Decision.Decide, "decision on the 09:31 ET RTH value bar");
		Check(_Sw04Rules.Decision(false, new TimeSpan(9, 30, 0), rth, false) == ESw04Decision.None && _Sw04Rules.Decision(false, new TimeSpan(9, 31, 0), rth, false) == ESw04Decision.None, "no decision on a non-RTH-value bar (the 09:30 bar, the evening session)");
		Check(_Sw04Rules.Decision(true, new TimeSpan(9, 31, 0), rth, true) == ESw04Decision.None, "no second decision on a decided day");
		Check(_Sw04Rules.Decision(true, new TimeSpan(9, 32, 0), rth, false) == ESw04Decision.Missed && _Sw04Rules.Decision(true, new TimeSpan(9, 45, 0), rth, false) == ESw04Decision.Missed, "a first RTH bar after 09:31 with no decision = Missed (no-decision-bar), never a late decision");
		Check(_Sw04Rules.Decision(true, new TimeSpan(9, 1, 0), new TimeSpan(9, 0, 0), false) == ESw04Decision.Decide, "the decision follows the instrument's RTH start (a 09:00 RTH start decides at 09:01)");

		// The session clock: RTH value bars start after 09:30 ET; the POC-exit bar is the last RTH value bar (16:00, or the early-close RTH end).
		var clk = new _CmeSessionClock();
		DateTime tue = new DateTime(2024, 6, 4);
		Check(!clk.IsRthValueBarEt(tue.AddHours(9).AddMinutes(30)) && clk.IsRthValueBarEt(tue.AddHours(9).AddMinutes(31)), "RTH value bars start after 09:30 ET (IsRthValueBarEt, not IsRth()): the 09:31 bar is the first");
		TimeSpan ve = clk.RthValueEndEt(tue);
		Check(ve == new TimeSpan(16, 0, 0), "regular RTH value end 16:00 ET (" + ve + ")");
		Check(_Sw04Rules.IsPocExitBar(clk.IsRthValueBarEt(tue.AddHours(16)), new TimeSpan(16, 0, 0), ve), "POC-exit bar: the 16:00 ET RTH value bar");
		Check(!_Sw04Rules.IsPocExitBar(clk.IsRthValueBarEt(tue.AddHours(15).AddMinutes(59)), new TimeSpan(15, 59, 0), ve) && !_Sw04Rules.IsPocExitBar(clk.IsRthValueBarEt(tue.AddHours(16).AddMinutes(1)), new TimeSpan(16, 1, 0), ve),
			"not a POC-exit bar: 15:59 (an earlier 1-minute close) or 16:01 (after the RTH value end)");
		DateTime bf = new DateTime(2024, 11, 29);   // the day after Thanksgiving: early RTH close
		TimeSpan veBf = clk.RthValueEndEt(bf);
		Check(veBf < new TimeSpan(16, 0, 0) && clk.IsRthValueBarEt(bf + veBf) && _Sw04Rules.IsPocExitBar(true, veBf, veBf) && !clk.IsRthValueBarEt(bf.AddHours(16)), "early close 2024-11-29: the POC-exit bar moves to the early RTH end (" + veBf + ")");

		// Composite context (section 4 step 2).
		Check(_Sw04Rules.ContextKey(2, true, false, 40) == "warmup" && _Sw04Rules.ContextKey(0, false, false, 40) == "warmup", "fewer than 3 non-partial completed profiles -> warmup");
		Check(_Sw04Rules.ContextKey(3, false, false, 40) == "no-composite", "Composite(1, 3) null -> no-composite");
		Check(_Sw04Rules.ContextKey(3, true, true, 40) == "composite-crosses-roll", "comp.crossesRoll -> composite-crosses-roll");
		Check(_Sw04Rules.ContextKey(3, true, false, double.NaN) == "warmup" && _Sw04Rules.ContextKey(3, true, false, 0) == "warmup", "ATR20d NaN / 0 -> warmup");
		Check(_Sw04Rules.ContextKey(3, true, false, 40) == null && _Sw04Rules.ContextKey(5, true, false, 40) == null, "3 profiles, no roll, ATR warm -> usable");

		// Shape, close zone (inclusive) and open (strict), long and short (sections 4 steps 3-4, 5a; items 2-4).
		double lo = 4980, hi = 5010;   // range 30: top third 5000, bottom third 4990
		int side;
		Check(Near(_Sw04Rules.TopThird(lo, hi), 5000) && Near(_Sw04Rules.BottomThird(lo, hi), 4990), "zones: top third low + 2/3 range, bottom third low + 1/3 range (not the port's 0.67)");
		Check(_Sw04Rules.SetupKey(+1, 5000, lo, hi, 5008, 5004, out side) == null && side == +1, "long: prior close exactly at low + 2/3 x range qualifies");
		Check(_Sw04Rules.SetupKey(+1, 4999.75, lo, hi, 5008, 5004, out side) == "close-not-top-third" && side == 0, "long: prior close 1 tick below the top third -> close-not-top-third");
		Check(_Sw04Rules.SetupKey(+1, 5006, lo, hi, 5004, 5004, out side) == "open-below-poc", "long: open equal to the POC rejected (strict)");
		Check(_Sw04Rules.SetupKey(+1, 5006, lo, hi, 5004.25, 5004, out side) == null && side == +1, "long: open 1 tick above the POC qualifies");
		Check(_Sw04Rules.SetupKey(-1, 4990, lo, hi, 4984, 4986, out side) == null && side == -1, "short: prior close exactly at low + 1/3 x range qualifies");
		Check(_Sw04Rules.SetupKey(-1, 4990.25, lo, hi, 4984, 4986, out side) == "close-not-bottom-third", "short: prior close 1 tick above the bottom third -> close-not-bottom-third");
		Check(_Sw04Rules.SetupKey(-1, 4988, lo, hi, 4986, 4986, out side) == "open-above-poc", "short: open equal to the POC rejected (strict)");
		// A missing session value (0) never qualifies, on either side (degenerate zone / POC so only the > 0 guard can reject).
		Check(_Sw04Rules.SetupKey(+1, 0, 0, 0, 0.25, 0, out side) == "close-not-top-third" && side == 0, "long: priorClose 0 rejected (> 0 guard, as the short side)");
		Check(_Sw04Rules.SetupKey(+1, 5006, lo, hi, 0, -0.25, out side) == "open-below-poc" && side == 0, "long: rthOpen 0 rejected (> 0 guard, as the short side)");
		Check(_Sw04Rules.SetupKey(-1, 0, 0, 0, -0.25, 0, out side) == "close-not-bottom-third" && _Sw04Rules.SetupKey(-1, 4988, lo, hi, 0, 4986, out side) == "open-above-poc" && side == 0, "short: priorClose 0 / rthOpen 0 rejected");
		// Data1 resolution (startup Warning): only 1-minute is silent.
		Check(_Sw04Rules.Data1ResolutionWarning(true, 1, "Minute 1") == null, "Data1 1-minute: no Warning");
		foreach (var bad1 in new[] { Tuple.Create(true, 5L, "Minute 5"), Tuple.Create(false, 1L, "Day 1"), Tuple.Create(false, 1L, "Tick 1") })
		{
			string w = _Sw04Rules.Data1ResolutionWarning(bad1.Item1, bad1.Item2, bad1.Item3);
			Check(w != null && w.StartsWith("Warning: Data1 is " + bad1.Item3 + ", not 1-minute", StringComparison.Ordinal) && w.Contains("no-decision-bar would fire every day"), "Data1 " + bad1.Item3 + ": startup Warning names no-decision-bar");
		}
		Check(_Sw04Rules.SetupKey(0, 5006, lo, hi, 5008, 5004, out side) == "no-shape" && side == 0, "no P / b (Double, D, Thin, Unknown) -> no-shape");
		double odd = 4980.13, oddHi = 5010.37, z = _Sw04Rules.TopThird(odd, oddHi);
		Check(_Sw04Rules.SetupKey(+1, z, odd, oddHi, 5011, 5004, out side) == null, "long: equality at a non-round top third still qualifies (floating tolerance)");

		// Stops (section 5, item 7) and StopOk (AV-07 / VW-04 bug class).
		foreach (int sd in new[] { +1, -1 })
		{
			double poc = sd > 0 ? 5004 : 4986, entry = sd > 0 ? 5009 : 4981;
			double st = _Sw04Rules.StructuralStop(sd, poc, 40, 0.25);
			Check(Near(st, poc - sd * 10), S(sd) + " structural stop = POC -/+ 0.25 x ATR20d (" + st + ")");
			Check(Near(_Sw04Rules.Widen(sd, entry, st, 14 * Tick), st), S(sd) + " a stop beyond the floor is not widened");
			double nearEntry = poc + sd * 1, near = _Sw04Rules.StructuralStop(sd, poc, 2, 0.25);
			Check(Near(_Sw04Rules.Widen(sd, nearEntry, near, 14 * Tick), nearEntry - sd * 3.5), S(sd) + " a stop closer than 14 ticks is widened to the floor from the entry");
			Check(_Sw04Rules.StopOk(sd, entry, entry - sd * Tick, Tick) && !_Sw04Rules.StopOk(sd, entry, entry, Tick) && !_Sw04Rules.StopOk(sd, entry, entry + sd * Tick, Tick) && !_Sw04Rules.StopOk(sd, entry, double.NaN, Tick),
				S(sd) + " StopOk: exactly 1 tick beyond the entry qualifies; at or through the entry, or NaN, fails");
			Check(_Sw04Rules.PocExitHit(sd, poc - sd * Tick, poc) && !_Sw04Rules.PocExitHit(sd, poc, poc) && !_Sw04Rules.PocExitHit(sd, poc + sd * Tick, poc), S(sd) + " POC exit: the RTH close strictly beyond the POC (equal holds)");
		}
		Check(_Sw04Rules.MaxHoldDays(3) == 2 && _Sw04Rules.MaxHoldDays(2) == 1, "MaxHoldDays = HoldSessions - 1 (3 -> 2, sweep 2 -> 1)");
		Check(_Sw04Rules.ExitLabel("INVALIDATE") == "POC-EXIT" && _Sw04Rules.ExitLabel("TIME") == "HOLD" && _Sw04Rules.ExitLabel("STOP") == "STOP", "EXIT labels: INVALIDATE -> POC-EXIT, TIME -> HOLD");
		Check(Near(_Sw04Rules.RiskPerContract(5009, 4994, Bpv), 750) && double.IsNaN(_Sw04Rules.RiskPerContract(5009, double.NaN, Bpv)), "risk$/ct = |entry - stop| x BPV");

		// Input validation (section 8.1): Error + throw on any value outside its range.
		Check(_Sw04Rules.InputProblems(3, 0.25, 0, 25).Count == 0 && _Sw04Rules.InputProblems(2, 2, 120, 0).Count == 0 && _Sw04Rules.InputProblems(5, 0.01, 0, 0).Count == 0, "valid inputs, range edges included");
		List<string> bad = _Sw04Rules.InputProblems(0, 0, -1, -1);
		Check(bad.Count == 4 && bad[0].StartsWith("HoldSessions", StringComparison.Ordinal) && bad[1].StartsWith("StopAtrFrac", StringComparison.Ordinal) && bad[2].StartsWith("NewsExitMinutes", StringComparison.Ordinal) && bad[3].StartsWith("NoEntryMinutesBeforeFlat", StringComparison.Ordinal), "invalid inputs are each named");
		Check(_Sw04Rules.InputProblems(1, 0.25, 0, 25).Count == 1 && _Sw04Rules.InputProblems(1, 0.25, 0, 25)[0] == "HoldSessions 1 must be 2 to 5", "HoldSessions 1 rejected (2 to 5, Analyst ruling 2026-12-29)");
		Check(_Sw04Rules.InputProblems(6, 0.25, 0, 25).Count == 1 && _Sw04Rules.InputProblems(3, 2.01, 0, 25).Count == 1 && _Sw04Rules.InputProblems(3, double.NaN, 0, 25).Count == 1 && _Sw04Rules.InputProblems(3, 0.25, 121, 25).Count == 1, "HoldSessions 6, StopAtrFrac 2.01 / NaN, NewsExitMinutes 121 rejected");
	}
}
