using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Spec 13 sections 3, 4, 5, 5a (pure rules): level selection per LevelMode and the splice skip, delta, the qualifying close, the window on the
// 5-minute close time (09:45 and 14:30 both inclusive), the stop, the cost floor, the target, and the StartCalc input validation.
static partial class Program
{
	static void Rules()
	{
		// Level selection (section 4 step 1, I6): PoorOnly / NonPoorOnly / AnyPriorExtreme, splice skip, no prior profile.
		foreach (int side in new[] { +1, -1 })
		{
			double ext = side > 0 ? 5010 : 4980;
			string noPoor = side > 0 ? "no-poor-high" : "no-poor-low", poorKey = side > 0 ? "poor-high" : "poor-low";
			Check(Near(_Ps19Rules.Level(side, EPs19LevelRule.PoorOnly, true, false, true, ext), ext) && _Ps19Rules.LevelSkip(side, EPs19LevelRule.PoorOnly, true, false, true) == null, S(side) + " PoorOnly: a poor extreme is the level");
			Check(double.IsNaN(_Ps19Rules.Level(side, EPs19LevelRule.PoorOnly, true, false, false, ext)) && _Ps19Rules.LevelSkip(side, EPs19LevelRule.PoorOnly, true, false, false) == noPoor, S(side) + " PoorOnly: a normal extreme gives no level (" + noPoor + ")");
			Check(Near(_Ps19Rules.Level(side, EPs19LevelRule.NonPoorOnly, true, false, false, ext), ext), S(side) + " NonPoorOnly (K-FL control): a normal extreme is the level");
			Check(double.IsNaN(_Ps19Rules.Level(side, EPs19LevelRule.NonPoorOnly, true, false, true, ext)) && _Ps19Rules.LevelSkip(side, EPs19LevelRule.NonPoorOnly, true, false, true) == poorKey, S(side) + " NonPoorOnly: a poor extreme gives no level (" + poorKey + ")");
			Check(Near(_Ps19Rules.Level(side, EPs19LevelRule.AnyPriorExtreme, true, false, true, ext), ext) && Near(_Ps19Rules.Level(side, EPs19LevelRule.AnyPriorExtreme, true, false, false, ext), ext), S(side) + " AnyPriorExtreme: poor and normal extremes are both levels");
			foreach (EPs19LevelRule m in new[] { EPs19LevelRule.PoorOnly, EPs19LevelRule.NonPoorOnly, EPs19LevelRule.AnyPriorExtreme })
			{
				Check(double.IsNaN(_Ps19Rules.Level(side, m, true, true, true, ext)) && double.IsNaN(_Ps19Rules.Level(side, m, true, true, false, ext)) && _Ps19Rules.LevelSkip(side, m, true, true, true) == "prior-crosses-roll", S(side) + " " + m + ": a prior profile across a roll splice gives no level (prior-crosses-roll)");
				Check(double.IsNaN(_Ps19Rules.Level(side, m, false, false, true, ext)) && _Ps19Rules.LevelSkip(side, m, false, false, false) == "warmup", S(side) + " " + m + ": no prior RTH profile gives no level (warmup)");
				Check(double.IsNaN(_Ps19Rules.Level(side, m, true, false, true, 0)) && double.IsNaN(_Ps19Rules.Level(side, m, true, false, false, 0)), S(side) + " " + m + ": a non-positive extreme is never a level");
			}
		}

		// Delta (locked, section 14 item 1): max(2 ticks, 0.10 x ATR5).
		Check(Near(_Ps19Rules.Delta(2, 0.10, 4.0, Tick), 0.5), "delta: 2 ticks (0.5) beats 0.10 x ATR5 4.0 (0.4)");
		Check(Near(_Ps19Rules.Delta(2, 0.10, 8.0, Tick), 0.8), "delta: 0.10 x ATR5 8.0 (0.8) beats 2 ticks");
		Check(Near(_Ps19Rules.Delta(2, 0, 8.0, Tick), 0.5), "delta: DeltaAtr 0 gives the port's fixed 2 ticks");
		Check(Near(_Ps19Rules.Delta(-3, 0, 8.0, Tick), 0), "delta: a negative tick floor acts as 0");

		// The qualifying close (section 4 step 3; section 5a): long close >= L + delta, short close <= L - delta.
		Check(_Ps19Rules.Qualifies(+1, 5010.5, 5010, 0.5) && !_Ps19Rules.Qualifies(+1, 5010.25, 5010, 0.5), "L signal: close at L + delta qualifies (>=), one tick short does not");
		Check(_Ps19Rules.Qualifies(-1, 4979.5, 4980, 0.5) && !_Ps19Rules.Qualifies(-1, 4979.75, 4980, 0.5), "S signal: close at L - delta qualifies (<=), one tick short does not");
		Check(!_Ps19Rules.Qualifies(+1, 6000, double.NaN, 0.5) && !_Ps19Rules.Qualifies(-1, 1000, double.NaN, 0.5), "signal: no level (NaN) never qualifies");
		Check(_Ps19Rules.Signal(5011, 5010, 4980, 0.5, 0.5) == +1 && _Ps19Rules.Signal(4979, 5010, 4980, 0.5, 0.5) == -1 && _Ps19Rules.Signal(5000, 5010, 4980, 0.5, 0.5) == 0, "signal: +1 above the high, -1 below the low, 0 inside");
		Check(_Ps19Rules.Signal(5011, double.NaN, 4980, 0.5, 0.5) == 0 && _Ps19Rules.Signal(4979, 5010, double.NaN, 0.5, 0.5) == 0, "signal: a side without a level never signals");

		// Window (locked, section 14 item 4): the 5-minute close time in [09:45, 14:30] ET, both inclusive.
		Check(!_Ps19Rules.InWindow(new TimeSpan(9, 40, 0), 945, 1430) && _Ps19Rules.InWindow(new TimeSpan(9, 45, 0), 945, 1430), "window: the 09:40 close is out, the 09:45 close is in");
		Check(_Ps19Rules.InWindow(new TimeSpan(14, 30, 0), 945, 1430) && !_Ps19Rules.InWindow(new TimeSpan(14, 35, 0), 945, 1430), "window: the 14:30 close is in (inclusive), the 14:35 close is out");
		Check(_Ps19Rules.InWindow(new TimeSpan(12, 0, 0), 945, 1430) && !_Ps19Rules.InWindow(new TimeSpan(18, 5, 0), 945, 1430), "window: midday in, evening session out");
		Check(_Ps19Rules.ValidHhmm(945) && _Ps19Rules.ValidHhmm(2359) && !_Ps19Rules.ValidHhmm(960) && !_Ps19Rules.ValidHhmm(2400) && !_Ps19Rules.ValidHhmm(-1), "HHMM validation");

		// Stop, floor and target (section 5; section 5a).
		foreach (int side in new[] { +1, -1 })
		{
			double L = side > 0 ? 5010 : 4980, atr = 6, entry = L + side * 1.0;
			double stop = _Ps19Rules.LevelStop(side, L, 0.5, atr);
			Check(Near(stop, L - side * 3), S(side) + " stop: L -/+ 0.5 x ATR5 back inside the level (" + stop + ")");
			Check(_Ps19Rules.StopValid(side, entry, stop) && !_Ps19Rules.StopValid(side, entry, entry + side * 1), S(side) + " stop validity: loss side only");
			Check(Near(_Ps19Rules.Widen(side, entry, stop, 14 * Tick), stop), S(side) + " floor: a 4-point stop is wider than 14 ticks (unchanged)");
			double tight = entry - side * 1.0, wide = _Ps19Rules.Widen(side, entry, tight, 14 * Tick);
			Check(Near(wide, entry - side * 3.5), S(side) + " floor: a 1-point stop widens to 14 ticks (" + wide + ")");
			Check(Near(_Ps19Rules.Widen(side, entry, tight, 0), tight), S(side) + " floor: no cost row (0) leaves the stop unchanged");
			foreach (double tr in new[] { 0.75, 1.0, 1.5 })
				Check(Near(_Ps19Rules.Target(side, entry, stop, tr), entry + side * tr * 4), S(side) + " target: entry +/- " + tr + " x R (R 4)");
		}
		Check(Near(_Ps19Rules.TrueRange(10, 8, 7), 3) && Near(_Ps19Rules.TrueRange(10, 8, 11), 3) && Near(_Ps19Rules.TrueRange(10, 8, 9), 2), "true range uses the previous close");
		Check(_Ps19Rules.AtrLength == 14, "ATR5 is the simple mean of 14 closed 5-minute true ranges (locked)");

		// Input validation (StartCalc).
		Func<double, double, int, int, int, int, double, double, double, double, double, double, int, int, int, int> n =
			(fl, fs, rl, rs, ml, ms, al, as_, sl, ss, tl, ts, w0, w1, ne) => _Ps19Rules.InputProblems(fl, fs, rl, rs, ml, ms, al, as_, sl, ss, tl, ts, w0, w1, ne).Count;
		Check(n(0.5, 0.5, 2, 2, 2, 2, 0.1, 0.1, 0.5, 0.5, 1.0, 1.0, 945, 1430, 0) == 0, "inputs: the spec defaults are valid");
		Check(n(0, 0.5, 2, 2, 2, 2, 0.1, 0.1, 0.5, 0.5, 1.0, 1.0, 945, 1430, 0) == 1 && n(0.5, 1.0, 2, 2, 2, 2, 0.1, 0.1, 0.5, 0.5, 1.0, 1.0, 945, 1430, 0) == 0, "inputs: PoorFraction range (0, 1]: 0 invalid, 1 valid");
		Check(n(0.5, 50, 2, 2, 2, 2, 0.1, 0.1, 0.5, 0.5, 1.0, 1.0, 945, 1430, 0) == 1, "inputs: PoorFractionShort 50 is invalid (0..1, not 0..100)");
		Check(n(0.5, 0.5, 0, 2, 2, 2, 0.1, 0.1, 0.5, 0.5, 1.0, 1.0, 945, 1430, 0) == 1, "inputs: PoorMinRowsLong 0 is invalid (>= 1)");
		Check(n(0.5, 0.5, 2, 2, -1, 2, -0.1, 0.1, 0.5, 0.5, 1.0, 1.0, 945, 1430, 0) == 2, "inputs: negative DeltaMinTicks / DeltaAtr are invalid");
		Check(n(0.5, 0.5, 2, 2, 2, 2, 0.1, 0.1, 0.5, 0, 1.0, 1.0, 945, 1430, 0) == 1 && n(0.5, 0.5, 2, 2, 2, 2, 0.1, 0.1, 0.5, 0.5, 0, 1.0, 945, 1430, 0) == 1, "inputs: StopAtr and TargetR must be > 0");
		Check(n(0.5, 0.5, 2, 2, 2, 2, 0.1, 0.1, 0.5, 0.5, 1.0, 1.0, 929, 1430, 0) == 1 && n(0.5, 0.5, 2, 2, 2, 2, 0.1, 0.1, 0.5, 0.5, 1.0, 1.0, 1430, 1500, 0) == 1 && n(0.5, 0.5, 2, 2, 2, 2, 0.1, 0.1, 0.5, 0.5, 1.0, 1.0, 975, 1430, 0) == 1, "inputs: WindowStartHHMM in [0930, 1430) and a valid clock");
		Check(n(0.5, 0.5, 2, 2, 2, 2, 0.1, 0.1, 0.5, 0.5, 1.0, 1.0, 945, 945, 0) == 1 && n(0.5, 0.5, 2, 2, 2, 2, 0.1, 0.1, 0.5, 0.5, 1.0, 1.0, 945, 1531, 0) == 1 && n(0.5, 0.5, 2, 2, 2, 2, 0.1, 0.1, 0.5, 0.5, 1.0, 1.0, 945, 1530, 0) == 0, "inputs: WindowEndHHMM in (0945, 1530]");
		Check(n(0.5, 0.5, 2, 2, 2, 2, 0.1, 0.1, 0.5, 0.5, 1.0, 1.0, 1400, 1000, 0) == 1, "inputs: the window start must be before its end");
		Check(n(0.5, 0.5, 2, 2, 2, 2, 0.1, 0.1, 0.5, 0.5, 1.0, 1.0, 945, 1430, 121) == 1 && n(0.5, 0.5, 2, 2, 2, 2, 0.1, 0.1, 0.5, 0.5, 1.0, 1.0, 945, 1430, 120) == 0, "inputs: NewsExitMinutes 0..120");
	}
}
