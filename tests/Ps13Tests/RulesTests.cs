using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// _Ps13Rules (spec 49 sections 3, 4, 5, 5a, 8.1): the section 10 rule vectors, long and short.
static partial class Program
{
	static void Rules()
	{
		// rotation: box range equal to 1.5 x ATR15m qualifies; above does not; ATR 0 never
		Check(_Ps13Rules.Rotation(5006, 5000, 4, 1.5), "rotation: box range 6 = 1.5 x ATR15m 4 qualifies (equality)");
		Check(!_Ps13Rules.Rotation(5006.25, 5000, 4, 1.5), "rotation: box range 6.25 > 1.5 x 4 does not qualify");
		Check(!_Ps13Rules.Rotation(5001, 5000, 0, 1.5) && !_Ps13Rules.Rotation(5001, 5000, double.NaN, 1.5), "rotation: ATR15m 0 / NaN never qualifies");
		// breakout: close equal to the box high does not qualify; range equal to 1.5 x ATR qualifies
		Check(_Ps13Rules.BreakoutSide(5006, 5006, 5000, 5006, 5000, 4, 1.5) == 0, "breakout: close equal to the box high does not qualify");
		Check(_Ps13Rules.BreakoutSide(5000, 5006, 5000, 5006, 5000, 4, 1.5) == 0, "breakout: close equal to the box low does not qualify (short)");
		Check(_Ps13Rules.BreakoutSide(5006.25, 5006.25, 5000.25, 5006, 5000, 4, 1.5) == +1, "breakout: close above the box high with range 6 = 1.5 x ATR15m qualifies (equality, long)");
		Check(_Ps13Rules.BreakoutSide(4999.75, 5005.75, 4999.75, 5006, 5000, 4, 1.5) == -1, "breakout: close below the box low with range 6 = 1.5 x ATR15m qualifies (equality, short)");
		Check(_Ps13Rules.BreakoutSide(5006.25, 5006.25, 5000.5, 5006, 5000, 4, 1.5) == 0, "breakout: range 5.75 < 1.5 x ATR15m does not qualify");
		// ATR15m: mean true range of the bars before the breakout bar
		Check(Near(_Ps13Rules.MeanTrueRange(new[] { 10.0, 12 }, new[] { 8.0, 9 }, new[] { 9.0, 13 }), (2 + 4) / 2.0), "ATR15m: simple mean of true ranges (a gap from the prior close counts)");
		double bh, bl; _Ps13Rules.Box(new[] { 5004.0, 5006, 5003 }, new[] { 5001.0, 5000, 5002 }, out bh, out bl);
		Check(bh == 5006 && bl == 5000, "box: highest high / lowest low of the rotation bars");
		// level: POC; HVN near edge variant
		double[] hl = { 4990, 4998 }, hh = { 4994, 5004 };
		Check(_Ps13Rules.HvnNearEdge(+1, 5001, hl, hh) == 5004 && _Ps13Rules.HvnNearEdge(-1, 5001, hl, hh) == 4998, "level variant B: the near edge of the HVN containing the POC (long its high, short its low)");
		Check(_Ps13Rules.HvnNearEdge(+1, 4996, hl, hh) == 4996 && _Ps13Rules.HvnNearEdge(+1, 5001, null, null) == 5001, "level variant B: the POC when no HVN contains it");
		foreach (int s in new[] { +1, -1 })
		{
			double L = 5000;
			// touch / through / approach
			Check(_Ps13Rules.Touched(s, s > 0 ? L + 3 : L, s > 0 ? L : L - 3, L) && !_Ps13Rules.Through(s, s > 0 ? L + 3 : L, s > 0 ? L : L - 3, L), S(s) + " a bar that only reaches the level is a touch, not a crossing");
			Check(_Ps13Rules.Through(s, s > 0 ? L + 3 : L + 0.25, s > 0 ? L - 0.25 : L - 3, L), S(s) + " a bar through the level is a crossing");
			Check(_Ps13Rules.ApproachOk(s, L + s * 0.25, L) && !_Ps13Rules.ApproachOk(s, L, L) && !_Ps13Rules.ApproachOk(s, L - s * 1, L), S(s) + " approach side: strictly beyond the level on the breakout side");
			Check(!_Ps13Rules.FirstSendOk(s, true, L + 5, L - 5, L + s * 2, L), S(s) + " first-send check: an earlier crossing fails it");
			Check(!_Ps13Rules.FirstSendOk(s, false, s > 0 ? L + 3 : L, s > 0 ? L : L - 3, L, L) && _Ps13Rules.FirstSendOk(s, false, s > 0 ? L + 3 : L, s > 0 ? L : L - 3, L + s * 1, L), S(s) + " first-send check: a close at the level is not on the approach side; a bar reaching the level with the close beyond passes");
			// stop, widen, StopOk, target
			double st = _Ps13Rules.StructuralStop(s, L, 0.10, 50);
			Check(Near(st, L - s * 5), S(s) + " structural stop = level -/+ 0.10 x ATR200d");
			Check(Near(_Ps13Rules.Widen(s, L, L - s * 2, 14 * Tick), L - s * 3.5) && Near(_Ps13Rules.Widen(s, L, st, 14 * Tick), st), S(s) + " widened from the stored floor (14 ticks) only when closer");
			Check(Near(_Ps13Rules.Widen(s, L, L - s * 2, 0), L - s * 2), S(s) + " floor 0 (no cost row): stop unchanged");
			Check(_Ps13Rules.StopOk(s, L, L - s * Tick, Tick) && !_Ps13Rules.StopOk(s, L, L, Tick) && !_Ps13Rules.StopOk(s, L, L + s * Tick, Tick), S(s) + " StopOk: at least 1 tick beyond the planned entry");
			Check(Near(_Ps13Rules.Target(s, L, st, 2.0), L + s * 10), S(s) + " target = level +/- 2 x risk");
			Check(_Ps13Rules.TargetOk(s, L + s * Tick, L, Tick) && !_Ps13Rules.TargetOk(s, L, L, Tick) && !_Ps13Rules.TargetOk(s, double.NaN, L, Tick), S(s) + " no-target: target at least 1 tick beyond the planned entry");
			// follow-through
			Check(_Ps13Rules.FollowThrough(s, s > 0 ? 5012 : 4999, s > 0 ? 5001 : 4994, 5006, 5000, 1.0) && !_Ps13Rules.FollowThrough(s, s > 0 ? 5011.75 : 4999, s > 0 ? 5001 : 4994.25, 5006, 5000, 1.0), S(s) + " follow-through: 1 x box width beyond the box (equality met)");
			// HL / LH
			Check(_Ps13Rules.HlOk(s, s > 0 ? 5004 : 4999, s > 0 ? 5001 : 4996, L + s * 1, s > 0 ? 5003 : 5000.5, s > 0 ? 5000.5 : 4999.5, L), S(s) + " HL: low above the previous 5-minute low, close beyond the level");
			Check(!_Ps13Rules.HlOk(s, s > 0 ? 5004 : 4999, s > 0 ? 5001 : 4996, L + s * 1, double.NaN, double.NaN, L), S(s) + " HL: no previous 5-minute bar in the session, no HL");
			Check(_Ps13Rules.HlFailed(s, L - s * 0.25, L) && !_Ps13Rules.HlFailed(s, L, L), S(s) + " hl-failed: a 5-minute close strictly back through the level");
			Check(Near(_Ps13Rules.HlStopPrice(s, 5004, 4996, Tick), s > 0 ? 5004.25 : 4995.75), S(s) + " Hl stop entry 1 tick beyond the HL bar");
		}
		// entry window: RTH value bar, ET close >= 09:45, entryOpen()
		Check(!_Ps13Rules.EntryWindow(true, new TimeSpan(9, 44, 0), true) && _Ps13Rules.EntryWindow(true, new TimeSpan(9, 45, 0), true), "entry window starts at the 09:45 ET close");
		Check(!_Ps13Rules.EntryWindow(true, new TimeSpan(15, 31, 0), false) && !_Ps13Rules.EntryWindow(false, new TimeSpan(19, 0, 0), true), "entry window: not after the cut-off, never on an evening (non-RTH) bar even when gxPastFlatCutoff is false");
		Check(_Ps13Rules.Clock(new TimeSpan(9, 5, 0)) == "09:05" && _Ps13Rules.Num(5000.5) == "5000.50", "invariant HH:mm and number formatting");
		// invalid inputs
		Check(_Ps13Rules.InputProblems(6, 1.5, 1.5, 0, 6, 5, 0.10, 0.10, 2.0, 0, 25).Count == 0, "inputs: the section 14 defaults are valid");
		Check(_Ps13Rules.InputProblems(2, 0, 5.01, 3.01, 0, 21, 0, 1.01, 10.01, 121, -1).Count == 11, "inputs: every out-of-range input is named (11 problems)");
		Check(_Ps13Rules.InputProblems(24, 5, 5, 3, 24, 20, 1, 1, 10, 120, 0).Count == 0 && _Ps13Rules.InputProblems(3, 1e-9, 1e-9, 0, 1, 1, 1e-9, 1e-9, 1e-9, 0, 0).Count == 0, "inputs: range edges accepted");
		Check(_Ps13Rules.InputProblems(6, double.NaN, 1.5, 0, 6, 5, 0.10, double.NaN, 2.0, 0, 25).Count == 2, "inputs: NaN fractions are rejected");
	}
}
