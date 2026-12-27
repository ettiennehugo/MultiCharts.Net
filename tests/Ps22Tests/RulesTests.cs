using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Spec 15 sections 4, 5, 5a (pure rules): the composite warm-up and splice skip, the long and short rejection close (approach side, delta, outer-part
// close), the nearest LVN edge, the window on the 5-minute close time (09:45 and 15:00 both inclusive), the bar-extreme stop, the cost floor, the
// target, the HVN-ceiling veto long and short, and the StartCalc input validation.
static partial class Program
{
	static void Rules()
	{
		// Composite levels (section 4 step 1, I2): fewer than CompositeSessions completed profiles = warmup before Composite() is trusted.
		Check(_Ps22Rules.LevelSkip(20, 20, true, false) == null, "levels: 20 completed profiles, a composite, no splice -> levels today");
		Check(_Ps22Rules.LevelSkip(19, 20, true, false) == "warmup" && _Ps22Rules.LevelSkip(0, 20, false, false) == "warmup" && _Ps22Rules.LevelSkip(2, 20, true, false) == "warmup", "levels: 0-19 completed of 20 -> warmup (Composite() would merge fewer sessions)");
		Check(_Ps22Rules.LevelSkip(9, 10, true, true) == "warmup" && _Ps22Rules.LevelSkip(10, 10, true, false) == null, "levels: sweep cell 10 sessions needs 10 completed profiles");
		Check(_Ps22Rules.LevelSkip(19, 20, true, true) == "warmup", "levels: warmup is reported before the splice");
		Check(_Ps22Rules.LevelSkip(20, 20, false, false) == "no-composite", "levels: Composite() null -> no-composite");
		Check(_Ps22Rules.LevelSkip(20, 20, true, true) == "composite-crosses-roll", "levels: a composite across a roll splice gives no level (composite-crosses-roll)");

		// Long rejection (section 4 step 3; locked, section 14 item 1). LVN z = [5000, 5004]; delta 1 tick; upper half.
		const double zl = 5000, zh = 5004, d1 = Tick;
		Check(_Ps22Rules.RejectsLong(5007, 5003.5, 5006, 5006, zh, d1, 0.5), "L rejection: wick into the LVN from above, close back above edge + 1 tick in the upper half");
		Check(_Ps22Rules.RejectsLong(5007, 5004, 5006, 5006, zh, d1, 0.5), "L rejection: low exactly at the edge counts as trading into the LVN (<=)");
		Check(!_Ps22Rules.RejectsLong(5007, 5004.25, 5006, 5006, zh, d1, 0.5), "L rejection: low above the edge never touched the LVN");
		Check(!_Ps22Rules.RejectsLong(5007, 5003.5, 5006, 5004, zh, d1, 0.5) && !_Ps22Rules.RejectsLong(5007, 5003.5, 5006, 5002, zh, d1, 0.5), "L rejection: previous close at or below the edge is not an approach from above");
		Check(!_Ps22Rules.RejectsLong(5005, 5003.5, 5004.25, 5006, zh, d1, 0.5) && _Ps22Rules.RejectsLong(5005, 5003.5, 5004.5, 5006, zh, d1, 0.5), "L rejection: close must be strictly beyond edge + delta (5004.25 no, 5004.5 yes)");
		Check(_Ps22Rules.RejectsLong(5005, 5003.5, 5004.25, 5006, zh, 0, 0.5), "L rejection: DeltaTicks 0 accepts any close above the edge");
		Check(!_Ps22Rules.RejectsLong(5008, 5003.5, 5005.5, 5006, zh, d1, 0.5) && _Ps22Rules.RejectsLong(5008, 5003.5, 5005.75, 5006, zh, d1, 0.5), "L rejection: close in the upper half (>= high - 0.5 x range: 5005.75)");
		Check(_Ps22Rules.RejectsLong(5008, 5003.5, 5005, 5006, zh, d1, 1.0) && !_Ps22Rules.RejectsLong(5008, 5003.5, 5006.5, 5006, zh, d1, 0.25), "L rejection: CloseHalfFrac 1 accepts any close, 0.25 needs the top quarter");
		Check(!_Ps22Rules.RejectsLong(5007, 5003.5, double.NaN, 5006, zh, d1, 0.5) && !_Ps22Rules.RejectsLong(5007, 5003.5, 5006, double.NaN, zh, d1, 0.5), "L rejection: NaN close or previous close never qualifies");

		// Short rejection (section 5a): the edge is z.low = 5000.
		Check(_Ps22Rules.RejectsShort(5000.5, 4997, 4998, 4998, zl, d1, 0.5), "S rejection: wick into the LVN from below, close back below edge - 1 tick in the lower half");
		Check(_Ps22Rules.RejectsShort(5000, 4997, 4998, 4998, zl, d1, 0.5) && !_Ps22Rules.RejectsShort(4999.75, 4997, 4998, 4998, zl, d1, 0.5), "S rejection: high at the edge counts (>=), below it does not");
		Check(!_Ps22Rules.RejectsShort(5000.5, 4997, 4998, 5000, zl, d1, 0.5) && !_Ps22Rules.RejectsShort(5000.5, 4997, 4998, 5002, zl, d1, 0.5), "S rejection: previous close at or above the edge is not an approach from below");
		Check(!_Ps22Rules.RejectsShort(5001, 4998, 4999.75, 4998, zl, d1, 1.0) && _Ps22Rules.RejectsShort(5001, 4998, 4999.5, 4998, zl, d1, 1.0), "S rejection: close strictly beyond edge - delta (4999.75 no, 4999.5 yes)");
		Check(!_Ps22Rules.RejectsShort(5000.5, 4996, 4998.5, 4998, zl, d1, 0.5) && _Ps22Rules.RejectsShort(5000.5, 4996, 4998.25, 4998, zl, d1, 0.5), "S rejection: close in the lower half (<= low + 0.5 x range: 4998.25)");
		Check(!_Ps22Rules.RejectsLong(5000.5, 4997, 4998, 4998, zh, d1, 0.5), "S bar is not a long rejection");

		// Nearest LVN (locked, section 14 item 5): several qualifying LVNs on one bar -> the edge nearest the close, not list order (the port).
		double[] lo = { 5000, 5005 }, hi = { 5004, 5005.5 };
		Check(_Ps22Rules.RejectsLong(5009, 5003, 5008, 5008, 5004, d1, 0.5) && _Ps22Rules.RejectsLong(5009, 5003, 5008, 5008, 5005.5, d1, 0.5), "nearest L: both LVN edges qualify on the bar");
		Check(_Ps22Rules.Nearest(+1, lo, hi, 5009, 5003, 5008, 5008, d1, 0.5) == 1, "nearest L: z.high 5005.5 (2.5 from the close) beats 5004 (first in list order)");
		double[] tlo = { 4999, 5000 }, thi = { 5004, 5004 };
		Check(_Ps22Rules.Nearest(+1, tlo, thi, 5007, 5003.5, 5006, 5006, d1, 0.5) == 0, "nearest L tie: equal edges keep the earlier node");
		double[] slo = { 5000, 4998.5 }, shi = { 5004, 4999 };
		Check(_Ps22Rules.Nearest(-1, slo, shi, 5001, 4995, 4996, 4996, d1, 0.5) == 1, "nearest S: z.low 4998.5 (2.5 from the close) beats 5000");
		Check(_Ps22Rules.Nearest(+1, lo, hi, 5001, 4990, 4995, 4996, d1, 0.5) == -1 && _Ps22Rules.Nearest(+1, null, null, 5009, 5003, 5008, 5008, d1, 0.5) == -1 && _Ps22Rules.Nearest(-1, new double[0], new double[0], 5001, 4995, 4996, 4996, d1, 0.5) == -1, "nearest: no qualifying LVN (or no LVNs) -> -1");

		// Window (locked, section 14 item 4): the 5-minute close time in [09:45, 15:00] ET, both inclusive.
		Check(!_Ps22Rules.InWindow(new TimeSpan(9, 40, 0), 945, 1500) && _Ps22Rules.InWindow(new TimeSpan(9, 45, 0), 945, 1500), "window: the 09:40 close is out, the 09:45 close is in");
		Check(_Ps22Rules.InWindow(new TimeSpan(15, 0, 0), 945, 1500) && !_Ps22Rules.InWindow(new TimeSpan(15, 5, 0), 945, 1500), "window: the 15:00 close is in (inclusive), the 15:05 close is out");
		Check(_Ps22Rules.InWindow(new TimeSpan(12, 0, 0), 945, 1500) && !_Ps22Rules.InWindow(new TimeSpan(18, 5, 0), 945, 1500) && !_Ps22Rules.InWindow(new TimeSpan(3, 0, 0), 945, 1500), "window: midday in, evening and overnight out");
		Check(_Ps22Rules.ValidHhmm(945) && _Ps22Rules.ValidHhmm(2359) && !_Ps22Rules.ValidHhmm(960) && !_Ps22Rules.ValidHhmm(2400) && !_Ps22Rules.ValidHhmm(-1), "HHMM validation");

		// Stop, cost floor and target (section 5; section 5a).
		Check(Near(_Ps22Rules.BarStop(+1, 5007, 5003.5, 1, Tick), 5003.25) && Near(_Ps22Rules.BarStop(-1, 5000.5, 4997, 1, Tick), 5000.75), "stop: rejection-bar low - 1 tick (long), high + 1 tick (short)");
		Check(Near(_Ps22Rules.BarStop(+1, 5007, 5003.5, 0, Tick), 5003.5) && Near(_Ps22Rules.BarStop(-1, 5000.5, 4997, 3, Tick), 5001.25) && Near(_Ps22Rules.BarStop(+1, 5007, 5003.5, -2, Tick), 5003.5), "stop: StopBufferTicks 0 / 3; a negative buffer acts as 0");
		foreach (int side in new[] { +1, -1 })
		{
			double entry = side > 0 ? 5006 : 4998, h = side > 0 ? 5007 : 5000.5, l = side > 0 ? 5003.5 : 4997;
			double stop = _Ps22Rules.BarStop(side, h, l, 1, Tick);
			Check(_Ps22Rules.StopValid(side, entry, stop) && !_Ps22Rules.StopValid(side, entry, entry + side) && !_Ps22Rules.StopValid(side, entry, double.NaN), S(side) + " stop validity: loss side only");
			double wide = _Ps22Rules.Widen(side, entry, stop, 14 * Tick);
			Check(Near(wide, entry - side * 3.5), S(side) + " floor: the " + Math.Abs(entry - stop) + "-point bar stop widens to 14 ticks (" + wide + ")");
			double port = side > 0 ? Math.Min(l - Tick, entry - 14 * Tick) : Math.Max(h + Tick, entry + 14 * Tick);
			Check(Near(wide, port), S(side) + " floor: equals the port's Math.Min / Math.Max(bar extreme -/+ 1 tick, entry -/+ floor)");
			Check(Near(_Ps22Rules.Widen(side, entry, stop, 0), stop), S(side) + " floor: no cost row (0) leaves the stop unchanged");
			double far = entry - side * 6;
			Check(Near(_Ps22Rules.Widen(side, entry, far, 14 * Tick), far), S(side) + " floor: a 6-point stop is wider than 14 ticks (unchanged)");
			Check(Near(_Ps22Rules.Target(side, entry, wide, 1.0), entry + side * 3.5) && Near(_Ps22Rules.Target(side, entry, wide, 2.0), entry + side * 7), S(side) + " target: entry +/- TargetR x R from the widened stop (1 R and 2 R)");
		}

		// HVN-ceiling veto (section 4 step 6, section 5a; locked mirror, section 14 item 3).
		double[] hl = { 5008, 5012, 4990 }, hh = { 5009, 5013, 4995 };
		Check(Near(_Ps22Rules.Ceiling(+1, 5006, hl, hh), 5008) && _Ps22Rules.Vetoed(+1, 5006, 5010, hl, hh), "veto L: the nearest HVN above (low 5008) is below the 1 R target 5010 -> vetoed");
		Check(!_Ps22Rules.Vetoed(+1, 5006, 5007.5, hl, hh), "veto L: target 5007.5 below the ceiling -> not vetoed");
		Check(!_Ps22Rules.Vetoed(+1, 5006, 5008, hl, hh), "veto L: ceiling exactly at the target is not beyond it (best < target)");
		Check(double.IsNaN(_Ps22Rules.Ceiling(+1, 5020, hl, hh)) && !_Ps22Rules.Vetoed(+1, 5020, 5030, hl, hh), "veto L: no HVN above the entry -> no ceiling, no veto (an HVN below is ignored)");
		Check(Near(_Ps22Rules.Ceiling(-1, 5000, hl, hh), 4995) && _Ps22Rules.Vetoed(-1, 5000, 4993, hl, hh), "veto S: the nearest HVN below (high 4995) is above the target 4993 -> vetoed (mirror)");
		Check(!_Ps22Rules.Vetoed(-1, 5000, 4996, hl, hh) && !_Ps22Rules.Vetoed(-1, 5000, 4995, hl, hh), "veto S: target above or exactly at the floor -> not vetoed");
		Check(double.IsNaN(_Ps22Rules.Ceiling(-1, 4980, hl, hh)) && !_Ps22Rules.Vetoed(-1, 4980, 4970, hl, hh) && !_Ps22Rules.Vetoed(+1, 5006, 5010, null, null), "veto S: no HVN below -> no veto; no HVNs at all -> no veto");

		// Input validation (StartCalc).
		Func<int, int, int, double, double, int, int, double, double, int, int, int, int> n =
			(cs, dl, ds, fl, fs, bl, bs, tl, ts, w0, w1, ne) => _Ps22Rules.InputProblems(cs, dl, ds, fl, fs, bl, bs, tl, ts, w0, w1, ne).Count;
		Check(n(20, 1, 1, 0.5, 0.5, 1, 1, 1.0, 1.0, 945, 1500, 0) == 0, "inputs: the spec defaults are valid");
		Check(n(10, 1, 1, 0.5, 0.5, 1, 1, 1.0, 1.0, 945, 1500, 0) == 0 && n(2, 1, 1, 0.5, 0.5, 1, 1, 1.0, 1.0, 945, 1500, 0) == 0 && n(60, 1, 1, 0.5, 0.5, 1, 1, 1.0, 1.0, 945, 1500, 0) == 0, "inputs: CompositeSessions 2, 10 and 60 are valid");
		Check(n(1, 1, 1, 0.5, 0.5, 1, 1, 1.0, 1.0, 945, 1500, 0) == 1 && n(61, 1, 1, 0.5, 0.5, 1, 1, 1.0, 1.0, 945, 1500, 0) == 1, "inputs: CompositeSessions 1 and 61 are invalid (2..60)");
		Check(n(20, -1, 1, 0.5, 0.5, 1, 1, 1.0, 1.0, 945, 1500, 0) == 1 && n(20, 0, 0, 0.5, 0.5, 1, 1, 1.0, 1.0, 945, 1500, 0) == 0, "inputs: DeltaTicks >= 0");
		Check(n(20, 1, 1, 0, 0.5, 1, 1, 1.0, 1.0, 945, 1500, 0) == 1 && n(20, 1, 1, 0.5, 1.0, 1, 1, 1.0, 1.0, 945, 1500, 0) == 0 && n(20, 1, 1, 0.5, 50, 1, 1, 1.0, 1.0, 945, 1500, 0) == 1, "inputs: CloseHalfFrac in (0, 1] (0 invalid, 1 valid, 50 invalid: fractions, not 0..100)");
		Check(n(20, 1, 1, 0.5, 0.5, -1, 1, 1.0, 1.0, 945, 1500, 0) == 1 && n(20, 1, 1, 0.5, 0.5, 0, 0, 1.0, 1.0, 945, 1500, 0) == 0, "inputs: StopBufferTicks >= 0");
		Check(n(20, 1, 1, 0.5, 0.5, 1, 1, 0, 1.0, 945, 1500, 0) == 1 && n(20, 1, 1, 0.5, 0.5, 1, 1, 1.0, -1, 945, 1500, 0) == 1, "inputs: TargetR must be > 0");
		Check(n(20, 1, 1, 0.5, 0.5, 1, 1, 1.0, 1.0, 929, 1500, 0) == 1 && n(20, 1, 1, 0.5, 0.5, 1, 1, 1.0, 1.0, 1500, 1530, 0) == 1 && n(20, 1, 1, 0.5, 0.5, 1, 1, 1.0, 1.0, 975, 1500, 0) == 1 && n(20, 1, 1, 0.5, 0.5, 1, 1, 1.0, 1.0, 930, 1500, 0) == 0, "inputs: WindowStartHHMM in [0930, 1500) and a valid clock");
		Check(n(20, 1, 1, 0.5, 0.5, 1, 1, 1.0, 1.0, 930, 945, 0) == 1 && n(20, 1, 1, 0.5, 0.5, 1, 1, 1.0, 1.0, 945, 1531, 0) == 1 && n(20, 1, 1, 0.5, 0.5, 1, 1, 1.0, 1.0, 945, 1530, 0) == 0, "inputs: WindowEndHHMM in (0945, 1530]");
		Check(n(20, 1, 1, 0.5, 0.5, 1, 1, 1.0, 1.0, 1400, 1000, 0) == 1, "inputs: the window start must be before its end");
		Check(n(20, 1, 1, 0.5, 0.5, 1, 1, 1.0, 1.0, 945, 1500, 121) == 1 && n(20, 1, 1, 0.5, 0.5, 1, 1, 1.0, 1.0, 945, 1500, 120) == 0 && n(20, 1, 1, 0.5, 0.5, 1, 1, 1.0, 1.0, 945, 1500, -1) == 1, "inputs: NewsExitMinutes 0..120");
	}
}
