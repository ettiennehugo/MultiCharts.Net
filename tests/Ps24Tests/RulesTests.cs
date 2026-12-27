using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Spec 09 sections 4, 5, 5a, 7: the window on the 5-minute close time, delta, closes beyond the level, the distance filter on both levels,
// the V-score filter, the level stop and cost floor, the target, back-inside, the HigherLow pivot and the WickRetest candle. Long and short mirrors.
static partial class Program
{
	static void Rules()
	{
		// Window [09:45, 11:30) on the 5-minute close time (section 4 step 2).
		Check(_Ps24Rules.InWindow(new TimeSpan(9, 45, 0)), "window: the 09:45 ET 5m close is inside (inclusive start)");
		Check(!_Ps24Rules.InWindow(new TimeSpan(9, 40, 0)), "window: the 09:40 ET 5m close is outside");
		Check(_Ps24Rules.InWindow(new TimeSpan(11, 25, 0)), "window: the 11:25 ET 5m close is inside");
		Check(!_Ps24Rules.InWindow(new TimeSpan(11, 30, 0)), "window: the 11:30 ET 5m close is outside (exclusive end)");
		Check(!_Ps24Rules.InWindow(new TimeSpan(20, 0, 0)) && !_Ps24Rules.InWindow(new TimeSpan(3, 0, 0)), "window: overnight bars are outside");
		Check(!_Ps24Rules.PastWindow(new TimeSpan(11, 29, 0)) && _Ps24Rules.PastWindow(new TimeSpan(11, 30, 0)) && _Ps24Rules.PastWindow(new TimeSpan(11, 31, 0)), "11:30 ET end: no variant stop at or after 11:30");

		// delta = max(2 ticks, 0.10 x ATR5) (locked, section 14 item 2).
		Check(Near(_Ps24Rules.Delta(2, 0.10, 4, Tick), 0.5), "delta: ATR5 4 -> max(0.5, 0.4) = 0.5 (the 2-tick floor binds)");
		Check(Near(_Ps24Rules.Delta(2, 0.10, 8, Tick), 0.8), "delta: ATR5 8 -> max(0.5, 0.8) = 0.8 (the ATR term binds)");
		Check(Near(_Ps24Rules.Delta(2, 0.10, 5, Tick), 0.5), "delta: ATR5 5 -> both terms 0.5");
		Check(Near(_Ps24Rules.Delta(0, 0, 8, Tick), 0) && Near(_Ps24Rules.Delta(-3, 0, 8, Tick), 0), "delta: 0 ticks and 0 ATR -> 0 (a negative tick count acts as 0)");

		foreach (int side in new[] { +1, -1 })
		{
			double L = side > 0 ? 5000 : 4980, d = 0.5;
			// Closes beyond level +/- delta (strict).
			Check(_Ps24Rules.Beyond(side, L + side * 0.75, L, d), S(side) + " beyond: a close 0.75 past L with delta 0.5 qualifies");
			Check(!_Ps24Rules.Beyond(side, L + side * 0.5, L, d), S(side) + " beyond: a close exactly at L +/- delta does not qualify (strict)");
			Check(!_Ps24Rules.Beyond(side, L - side * 1, L, d), S(side) + " beyond: a close back inside does not qualify");
			Check(_Ps24Rules.NextRun(1, true) == 2 && _Ps24Rules.NextRun(1, false) == 0 && _Ps24Rules.NextRun(0, true) == 1, S(side) + " run: +1 on a qualifying close, reset on a non-qualifying close");

			// Distance filter (section 4 step 5): level vs the RTH open, >= MinOutsideAtr x ATR5; the same rule for both levels (L is the caller's level).
			double atr = 8, open = side > 0 ? 4996 : 4984;   // |L - open| = 4 = 0.5 x 8
			Check(_Ps24Rules.FarEnough(side, L, open, 0.5, atr), S(side) + " distance: exactly 0.5 x ATR5 outside the RTH open passes (>=)");
			Check(!_Ps24Rules.FarEnough(side, L, open + side * 0.25, 0.5, atr), S(side) + " distance: 1 tick short of 0.5 x ATR5 fails (level-too-close)");
			Check(!_Ps24Rules.FarEnough(side, L, L + side * 2, 0.5, atr), S(side) + " distance: a level on the wrong side of the open fails");
			double pdh = side > 0 ? 5010 : 4970;   // PriorRthExtreme: the same filter with the prior RTH high / low
			Check(_Ps24Rules.FarEnough(side, pdh, open, 0.5, atr) && !_Ps24Rules.FarEnough(side, pdh, pdh - side * 3.75, 0.5, atr), S(side) + " distance: the filter applies to the prior-RTH level too");

			// V-score (section 4 step 6 / 5a): long vs >= 0, short vs <= 0; unknown or opposed skip.
			Check(_Ps24Rules.VScoreBlock(side, 0) == null && _Ps24Rules.VScoreBlock(side, side * 2) == null, S(side) + " vscore: 0 and the same-side score are allowed (not opposed)");
			Check(_Ps24Rules.VScoreBlock(side, -side) == "vscore", S(side) + " vscore: an opposed score skips (vscore)");
			Check(_Ps24Rules.VScoreBlock(side, null) == "vscore-unknown", S(side) + " vscore: unknown skips (vscore-unknown)");

			// Stop 0.5 x ATR5 back inside the level, cost floor, target 1.5 R from the widened stop.
			double stop = _Ps24Rules.LevelStop(side, L, 0.5, atr);
			Check(Near(stop, L - side * 4), S(side) + " stop: L -/+ 0.5 x ATR5 (" + stop + ")");
			double entry = L + side * 1.0;   // 5 points of structural risk
			Check(Near(_Ps24Rules.Widen(side, entry, stop, 14 * Tick), stop), S(side) + " floor: a 5-point stop is beyond the 14-tick floor (unchanged)");
			double tight = L - side * 1.0;   // 2 points < 3.5
			Check(Near(_Ps24Rules.Widen(side, entry, tight, 14 * Tick), entry - side * 3.5), S(side) + " floor: a 2-point stop widens to the 14-tick floor");
			Check(Near(_Ps24Rules.Widen(side, entry, tight, 0), tight), S(side) + " floor: 0 (no cost row) leaves the stop unchanged");
			Check(_Ps24Rules.StopValid(side, entry, stop) && !_Ps24Rules.StopValid(side, entry, entry + side * 1) && !_Ps24Rules.StopValid(side, entry, entry), S(side) + " stop validity: the stop must be on the loss side of the entry");
			Check(Near(_Ps24Rules.Target(side, entry, stop, 1.5), entry + side * 7.5), S(side) + " target: entry +/- 1.5 x R (R 5 -> 7.5)");
			Check(Near(_Ps24Rules.Target(side, entry, stop, 0.75), entry + side * 3.75), S(side) + " target: the 0.75 sweep cell");
			Check(Near(_Ps24Rules.Target(side, entry, _Ps24Rules.Widen(side, entry, tight, 14 * Tick), 1.5), entry + side * 5.25), S(side) + " target: R is measured to the widened stop (3.5 x 1.5)");

			// Back-inside cancel (<= / >=).
			Check(_Ps24Rules.BackInside(side, L, L) && _Ps24Rules.BackInside(side, L - side * 0.25, L) && !_Ps24Rules.BackInside(side, L + side * 0.25, L), S(side) + " back-inside: a close at or inside L cancels (" + (side > 0 ? "<=" : ">=") + ")");

			// HigherLow pivot: HL above L for long, LH below L for short, confirmed after the acceptance.
			DateTime acc = new DateTime(2024, 6, 3, 10, 0, 0), after = acc.AddMinutes(3);
			bool isHigh = side < 0;
			EPs24PivotLabel good = side > 0 ? EPs24PivotLabel.HL : EPs24PivotLabel.LH, bad = side > 0 ? EPs24PivotLabel.LH : EPs24PivotLabel.HL;
			Check(_Ps24Rules.HlPivot(side, isHigh, good, L + side * 1, L, after, acc), S(side) + " HL pivot: " + good + " beyond L, confirmed after the acceptance, arms");
			Check(!_Ps24Rules.HlPivot(side, isHigh, good, L, L, after, acc), S(side) + " HL pivot: a pivot at L does not hold beyond it");
			Check(!_Ps24Rules.HlPivot(side, isHigh, EPs24PivotLabel.Other, L + side * 1, L, after, acc) && !_Ps24Rules.HlPivot(side, isHigh, bad, L + side * 1, L, after, acc), S(side) + " HL pivot: other labels do not arm");
			Check(!_Ps24Rules.HlPivot(side, !isHigh, good, L + side * 1, L, after, acc), S(side) + " HL pivot: the opposite pivot kind does not arm");
			Check(!_Ps24Rules.HlPivot(side, isHigh, good, L + side * 1, L, acc, acc), S(side) + " HL pivot: a pivot confirmed at or before the acceptance does not arm");
			Check(Near(_Ps24Rules.StopTrigger(side, 5012, 5008, Tick), side > 0 ? 5012.25 : 5007.75), S(side) + " stop trigger: 1 tick beyond the confirming bar");

			// WickRetest: touch within level +/- 0.10 x ATR5, wick >= 0.5 x range, close in the outer 0.25.
			double tol = 0.10 * atr;   // 0.8
			double wh, wl, wo, wc;
			if (side > 0) { wl = L + 0.5; wh = L + 4.5; wo = L + 3.0; wc = L + 4.0; }   // range 4, lower wick 2.5 (0.625), close at 0.875 of the range
			else { wh = L - 0.5; wl = L - 4.5; wo = L - 3.0; wc = L - 4.0; }
			Check(_Ps24Rules.WickTouch(side, wh, wl, L, tol), S(side) + " wick: the wick extreme within L +/- 0.8 touches");
			Check(!_Ps24Rules.WickTouch(side, side > 0 ? wh : L - 1.0, side > 0 ? L + 1.0 : wl, L, tol), S(side) + " wick: an extreme 1.0 away from L (> 0.8) does not touch");
			Check(!_Ps24Rules.WickTouch(side, side > 0 ? wh : L + 1.0, side > 0 ? L - 1.0 : wl, L, tol), S(side) + " wick: an extreme 1.0 through L (> 0.8) does not touch");
			Check(_Ps24Rules.WickCandle(side, wo, wh, wl, wc, 0.5, 0.25), S(side) + " wick candle: wick 0.625 x range, close in the outer quarter");
			Check(!_Ps24Rules.WickCandle(side, side > 0 ? L + 1.0 : L - 1.0, wh, wl, wc, 0.5, 0.25), S(side) + " wick candle: a short wick (body to 0.5 from the extreme) fails");
			Check(!_Ps24Rules.WickCandle(side, wo, wh, wl, side > 0 ? L + 2.5 : L - 2.5, 0.5, 0.25), S(side) + " wick candle: a close in the middle of the range fails the close location");
			Check(!_Ps24Rules.WickCandle(side, L, L, L, L, 0.5, 0.25), S(side) + " wick candle: a zero-range bar fails");
			Check(Near(_Ps24Rules.WickStop(side, wh, wl, Tick), side > 0 ? wl - Tick : wh + Tick), S(side) + " wick stop: the wick extreme -/+ 1 tick");
		}

		Check(Near(_Ps24Rules.TrueRange(10, 8, 9), 2) && Near(_Ps24Rules.TrueRange(10, 8, 7), 3) && Near(_Ps24Rules.TrueRange(10, 8, 11), 3), "true range: max(high, prevClose) - min(low, prevClose)");
		Check(_Ps24Rules.AtrLength == 14, "ATR5 is the simple mean of 14 closed 5-minute true ranges (locked)");

		// Input validation (StartCalc): defaults are valid; each bad pair or range is reported.
		Func<List<string>> ok = () => _Ps24Rules.InputProblems(2, 2, 2, 2, 0.1, 0.1, 0.5, 0.5, 0.5, 0.5, 1.5, 1.5, 2, 2, 0.1, 0.1, 0.5, 0.5, 0.25, 0.25, 0);
		Check(ok().Count == 0, "inputs: the spec defaults are valid");
		Check(_Ps24Rules.InputProblems(0, 2, 2, 2, 0.1, 0.1, 0.5, 0.5, 0.5, 0.5, 1.5, 1.5, 2, 2, 0.1, 0.1, 0.5, 0.5, 0.25, 0.25, 0).Count == 1, "inputs: ClosesNeededLong 0 is invalid");
		Check(_Ps24Rules.InputProblems(2, 2, 2, 2, 0.1, 0.1, 0.5, 0.5, 0.5, 0, 1.5, 1.5, 2, 2, 0.1, 0.1, 0.5, 0.5, 0.25, 0.25, 0).Count == 1, "inputs: StopAtrShort 0 is invalid (> 0)");
		Check(_Ps24Rules.InputProblems(2, 2, 2, 2, 0.1, 0.1, 0.5, 0.5, 0.5, 0.5, 0, 1.5, 2, 2, 0.1, 0.1, 0.5, 0.5, 0.25, 0.25, 0).Count == 1, "inputs: TargetRLong 0 is invalid (> 0)");
		Check(_Ps24Rules.InputProblems(2, 2, 2, 2, 0.1, 0.1, 0.5, 0.5, 0.5, 0.5, 1.5, 1.5, 2, 0, 0.1, 0.1, 0.5, 0.5, 0.25, 0.25, 0).Count == 1, "inputs: EntryValidBarsShort 0 is invalid");
		Check(_Ps24Rules.InputProblems(2, 2, 2, 2, 0.1, 0.1, 0.5, 0.5, 0.5, 0.5, 1.5, 1.5, 2, 2, 0.1, 0.1, 1.5, 0.5, 0.25, 25, 0).Count == 2, "inputs: fractions above 1 (WickFraction 1.5, CloseLoc 25) are invalid (0..1, not 0..100)");
		Check(_Ps24Rules.InputProblems(2, 2, 2, 2, 0.1, 0.1, 0.5, 0.5, 0.5, 0.5, 1.5, 1.5, 2, 2, 0.1, 0.1, 0.5, 0.5, 0.25, 0.25, 121).Count == 1
			&& _Ps24Rules.InputProblems(2, 2, 2, 2, 0.1, 0.1, 0.5, 0.5, 0.5, 0.5, 1.5, 1.5, 2, 2, 0.1, 0.1, 0.5, 0.5, 0.25, 0.25, 120).Count == 0, "inputs: NewsExitMinutes 0..120");
		Check(_Ps24Rules.InputProblems(2, 2, -1, 2, -0.1, 0.1, -0.5, 0.5, 0.5, 0.5, 1.5, 1.5, 2, 2, -0.1, 0.1, 0.5, 0.5, 0.25, 0.25, 0).Count == 4, "inputs: negative DeltaMinTicks / DeltaAtr / MinOutsideAtr / WickRetestTolAtr are invalid");
	}
}
