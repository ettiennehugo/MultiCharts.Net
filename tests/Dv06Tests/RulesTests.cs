using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// The pure _Dv06Rules (spec 48 sections 4, 5, 5a, 8.1) from the real sandbox file, plus the RTH value-bar resend gate on the real _CmeSessionClock
// (IsRthValueBarEt: evening Globex, after the RTH value end). Long and short separately.
static partial class Program
{
	static void Rules()
	{
		// Trend day (section 4 step 2; section 10 "move equal to 0.7 x span qualifies, just below fails").
		Check(_Dv06Rules.TrendDir(5007, 5000, 5010, 5000, 0.7) == +1, "trend-up: move 7 = 0.7 x span 10 qualifies (equality)");
		Check(_Dv06Rules.TrendDir(5006.75, 5000, 5010, 5000, 0.7) == 0, "trend-up: move 6.75 just below 0.7 x span fails (no-trend)");
		Check(_Dv06Rules.TrendDir(4993, 5000, 5000, 4990, 0.7) == -1, "trend-down mirror: move -7 = -0.7 x span 10 qualifies (equality)");
		Check(_Dv06Rules.TrendDir(4993.25, 5000, 5000, 4990, 0.7) == 0, "trend-down mirror: move -6.75 just above -0.7 x span fails");
		Check(_Dv06Rules.TrendDir(5035, 5000, 5040, 4995, 0.7) == +1 && _Dv06Rules.TrendDir(5010, 5000, 5040, 4995, 0.7) == 0, "trend: 35 / 45 up, 10 / 45 none");
		Check(_Dv06Rules.TrendDir(5000, 5000, 5000, 5000, 0.7) == 0, "trend: span 0 is never a trend day");
		Check(_Dv06Rules.TrendDir(5045, 5000, 5050, 5000, 1.0) == 0 && _Dv06Rules.TrendDir(5050, 5000, 5050, 5000, 1.0) == +1, "trend: TrendDayFrac 1 needs the full span (equality)");

		// Window-start bar (section 4 step 2; Rev 1.1: the first RTH bar at or after the start when none closes exactly then).
		TimeSpan ws = new TimeSpan(14, 0, 0);
		Check(_Dv06Rules.IsWindowStartBar(true, ws, ws, false), "window start: the bar closing exactly at 14:00 ET");
		Check(!_Dv06Rules.IsWindowStartBar(true, new TimeSpan(13, 59, 0), ws, false), "window start: 13:59 is before it");
		Check(_Dv06Rules.IsWindowStartBar(true, new TimeSpan(14, 2, 0), ws, false), "window start: no 14:00 bar -> the first bar after it (14:02)");
		Check(!_Dv06Rules.IsWindowStartBar(true, new TimeSpan(14, 1, 0), ws, true), "window start: evaluated once per day (later bars do not re-evaluate)");
		Check(!_Dv06Rules.IsWindowStartBar(false, new TimeSpan(19, 0, 0), ws, false), "window start: never an evening (non-RTH) bar");
		Check(_Dv06Rules.HhmmToTime(1430) == new TimeSpan(14, 30, 0) && _Dv06Rules.HhmmToTime(1330) == new TimeSpan(13, 30, 0), "WindowStartHHMM sweep values 1330 / 1430");

		// Level profile window (section 4 step 2; Rev 1.1 clamp).
		TimeSpan rth = new TimeSpan(9, 30, 0);
		Check(_Dv06Rules.LevelStartEt(ws, rth, 180) == new TimeSpan(11, 0, 0), "level profile covers (11:00, 14:00] at the default 180 minutes");
		Check(_Dv06Rules.LevelStartEt(new TimeSpan(14, 2, 0), rth, 180) == new TimeSpan(11, 2, 0), "level profile from a 14:02 window-start bar covers (11:02, 14:02]");
		Check(_Dv06Rules.LevelStartEt(new TimeSpan(12, 0, 0), rth, 180) == rth, "level-profile start clamped to the RTH open (12:00 - 180 min -> 09:30)");
		Check(_Dv06Rules.LevelStartEt(ws, rth, 390) == rth, "LevelLookbackMinutes 390 at 14:00 is clamped to 09:30 (no Globex bars)");

		// HVN pick (section 4 step 2 / 5a; Rev 1.1 short tie-break).
		Check(_Dv06Rules.PickHvn(+1, new[] { 5010.0, 5030.0, 5020.0 }, 5040, 4995) == 1, "HVN pick: up day -> the peak nearest the RTH high");
		Check(_Dv06Rules.PickHvn(-1, new[] { 5010.0, 5030.0, 5020.0 }, 5040, 4995) == 0, "HVN pick: down day -> the peak nearest the RTH low");
		Check(_Dv06Rules.PickHvn(+1, new[] { 5030.0, 5050.0 }, 5040, 4995) == 1, "HVN tie on an up day -> the higher peak");
		Check(_Dv06Rules.PickHvn(+1, new[] { 5050.0, 5030.0 }, 5040, 4995) == 0, "HVN tie on an up day -> the higher peak (order independent)");
		Check(_Dv06Rules.PickHvn(-1, new[] { 5010.0, 4990.0 }, 5040, 5000) == 1, "HVN tie on a down day -> the lower peak");
		Check(_Dv06Rules.PickHvn(-1, new[] { 4990.0, 5010.0 }, 5040, 5000) == 0, "HVN tie on a down day -> the lower peak (order independent)");
		Check(_Dv06Rules.PickHvn(+1, new double[0], 5040, 4995) == -1 && _Dv06Rules.PickHvn(+1, null, 5040, 4995) == -1 && _Dv06Rules.PickHvn(0, new[] { 5000.0 }, 5040, 4995) == -1, "HVN pick: none -> -1");

		// Near edge and its side (section 4 step 2 / 5a).
		Check(_Dv06Rules.NearEdge(+1, 5028, 5032) == 5032 && _Dv06Rules.NearEdge(-1, 5028, 5032) == 5028, "near edge: HVN high (long) / low (short)");
		Check(_Dv06Rules.EdgeSideOk(+1, 5032, 5035) && !_Dv06Rules.EdgeSideOk(+1, 5035, 5035) && !_Dv06Rules.EdgeSideOk(+1, 5036, 5035), "long edge strictly below the close (equal -> edge-not-below)");
		Check(_Dv06Rules.EdgeSideOk(-1, 5038, 5035) && !_Dv06Rules.EdgeSideOk(-1, 5035, 5035) && !_Dv06Rules.EdgeSideOk(-1, 5034, 5035), "short edge strictly above the close (equal -> edge-not-above)");
		Check(_Dv06Rules.Touched(+1, 5040, 5032, 5032) && !_Dv06Rules.Touched(+1, 5040, 5032.25, 5032), "long touch: Low <= edge (equality touches)");
		Check(_Dv06Rules.Touched(-1, 5028, 5020, 5028) && !_Dv06Rules.Touched(-1, 5027.75, 5020, 5028), "short touch: High >= edge (equality touches)");

		// Stop, floor, target (section 5; section 4 step 3).
		foreach (int side in new[] { +1, -1 })
		{
			double edge = 5032;
			double st = _Dv06Rules.StructuralStop(side, edge, 40, 0.15);
			Check(Near(st, edge - side * 6), S(side) + " structural stop = edge -/+ 0.15 x ATR20d (" + st + ")");
			Check(Near(_Dv06Rules.Widen(side, edge, st, 14 * Tick), st), S(side) + " floor: a stop farther than 14 ticks is unchanged");
			double near = _Dv06Rules.StructuralStop(side, edge, 10, 0.15);
			Check(Near(_Dv06Rules.Widen(side, edge, near, 14 * Tick), edge - side * 3.5), S(side) + " floor: a 1.5-point stop is widened to 14 ticks (3.5)");
			Check(Near(_Dv06Rules.Widen(side, edge, near, 0), near), S(side) + " floor 0 (no cost row): the stop is unchanged");
			Check(Near(_Dv06Rules.Target(side, edge, 40, 0.15), edge + side * 6), S(side) + " target = edge +/- 0.15 x ATR20d");
			Check(_Dv06Rules.StopOk(side, edge, edge - side * Tick, Tick) && !_Dv06Rules.StopOk(side, edge, edge, Tick) && !_Dv06Rules.StopOk(side, edge, edge - side * 0.1, Tick) && !_Dv06Rules.StopOk(side, edge, double.NaN, Tick),
				S(side) + " StopOk: >= 1 tick beyond the edge (on the edge or inside a tick fails)");
			Check(_Dv06Rules.TargetOk(side, edge + side * Tick, edge, Tick) && !_Dv06Rules.TargetOk(side, edge + side * 0.1, edge, Tick) && !_Dv06Rules.TargetOk(side, double.NaN, edge, Tick), S(side) + " TargetOk: >= 1 tick beyond the edge");
		}
		Check(Near(_Dv06Rules.RiskPerContract(5032, 5026, 50), 300) && double.IsNaN(_Dv06Rules.RiskPerContract(5032, double.NaN, 50)), "risk$/ct = |edge - stop| x bpv");

		// RTH resend gate on the real session clock (section 5 (f), section 7).
		var clk = new _CmeSessionClock();
		DateTime tue = new DateTime(2024, 6, 4);
		Check(clk.IsRthValueBarEt(tue.AddHours(14)) && _Dv06Rules.SendWindow(clk.IsRthValueBarEt(tue.AddHours(14)), true), "resend: 14:00 ET RTH value bar inside the window");
		Check(!clk.IsRthValueBarEt(tue.AddHours(19)) && !_Dv06Rules.SendWindow(clk.IsRthValueBarEt(tue.AddHours(19)), true), "resend: never in the evening Globex session (19:00 ET, entryOpen() true)");
		Check(!clk.IsRthValueBarEt(tue.AddHours(16).AddMinutes(5)) && !_Dv06Rules.SendWindow(false, true), "resend: never after the RTH value end (16:05 ET)");
		Check(!_Dv06Rules.SendWindow(true, false), "resend: never after the entry cut-off (entryOpen() false)");
		Check(!clk.IsRthValueBarEt(tue.AddHours(9).AddMinutes(30)) && clk.IsRthValueBarEt(tue.AddHours(9).AddMinutes(31)), "RTH value bars start after 09:30 ET (IsRthValueBarEt, not IsRth())");

		// Input validation (section 8.1).
		Check(_Dv06Rules.InputProblems(1400, 0.7, 180, 0.15, 0.15, 0.15, 0.15, 0, 25).Count == 0, "inputs: the section 14 defaults are valid");
		Check(_Dv06Rules.InputProblems(1200, 1.0, 30, 1.0, 1.0, 1.0, 1.0, 120, 0).Count == 0 && _Dv06Rules.InputProblems(1500, 0.01, 390, 0.1, 0.1, 0.1, 0.1, 0, 0).Count == 0, "inputs: the range limits are valid");
		Func<List<string>, string, bool> has = (l, k) => l.Exists(x => x.StartsWith(k, StringComparison.Ordinal));
		Check(has(_Dv06Rules.InputProblems(1159, 0.7, 180, 0.15, 0.15, 0.15, 0.15, 0, 25), "WindowStartHHMM") && has(_Dv06Rules.InputProblems(1501, 0.7, 180, 0.15, 0.15, 0.15, 0.15, 0, 25), "WindowStartHHMM")
			&& has(_Dv06Rules.InputProblems(1360, 0.7, 180, 0.15, 0.15, 0.15, 0.15, 0, 25), "WindowStartHHMM"), "inputs: WindowStartHHMM outside 1200-1500 or not a valid HHMM (1360)");
		Check(has(_Dv06Rules.InputProblems(1400, 0, 180, 0.15, 0.15, 0.15, 0.15, 0, 25), "TrendDayFrac") && has(_Dv06Rules.InputProblems(1400, 1.01, 180, 0.15, 0.15, 0.15, 0.15, 0, 25), "TrendDayFrac")
			&& has(_Dv06Rules.InputProblems(1400, double.NaN, 180, 0.15, 0.15, 0.15, 0.15, 0, 25), "TrendDayFrac"), "inputs: TrendDayFrac in (0, 1]");
		Check(has(_Dv06Rules.InputProblems(1400, 0.7, 29, 0.15, 0.15, 0.15, 0.15, 0, 25), "LevelLookbackMinutes") && has(_Dv06Rules.InputProblems(1400, 0.7, 391, 0.15, 0.15, 0.15, 0.15, 0, 25), "LevelLookbackMinutes"), "inputs: LevelLookbackMinutes 30-390");
		Check(has(_Dv06Rules.InputProblems(1400, 0.7, 180, 0, 0.15, 0.15, 0.15, 0, 25), "StopAtrFracLong") && has(_Dv06Rules.InputProblems(1400, 0.7, 180, 0.15, 1.5, 0.15, 0.15, 0, 25), "StopAtrFracShort")
			&& has(_Dv06Rules.InputProblems(1400, 0.7, 180, 0.15, 0.15, -0.1, 0.15, 0, 25), "TargetAtrFracLong") && has(_Dv06Rules.InputProblems(1400, 0.7, 180, 0.15, 0.15, 0.15, 1.01, 0, 25), "TargetAtrFracShort"), "inputs: stop / target fractions in (0, 1], per side");
		Check(has(_Dv06Rules.InputProblems(1400, 0.7, 180, 0.15, 0.15, 0.15, 0.15, 121, 25), "NewsExitMinutes") && has(_Dv06Rules.InputProblems(1400, 0.7, 180, 0.15, 0.15, 0.15, 0.15, -1, 25), "NewsExitMinutes")
			&& has(_Dv06Rules.InputProblems(1400, 0.7, 180, 0.15, 0.15, 0.15, 0.15, 0, -1), "NoEntryMinutesBeforeFlat"), "inputs: NewsExitMinutes 0-120, NoEntryMinutesBeforeFlat >= 0");
		Check(_Dv06Rules.Clock(new TimeSpan(14, 5, 0)) == "14:05" && _Dv06Rules.Num(5032.5) == "5032.50" && _Dv06Rules.Num(double.NaN) == "NaN", "invariant HH:mm and number formatting");
	}
}
