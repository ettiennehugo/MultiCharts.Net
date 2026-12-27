using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Spec 07 sections 4, 5, 5a, 7: entry price, farther stop, cost floor, targets strictly beyond the entry, invalidation, the session block,
// the time stop on the signal stream and the EX-05 pivot rule. Long and short mirrors.
static partial class Program
{
	static void Rules()
	{
		// AcceptN validation (section 4 step 5): 1..6, >= 2 on an HTF stream.
		Check(_Ps25Rules.AcceptNProblem(2, 1) == null && _Ps25Rules.AcceptNProblem(1, 1) == null && _Ps25Rules.AcceptNProblem(6, 1) == null, "AcceptN 1, 2, 6 valid on Data1");
		Check(_Ps25Rules.AcceptNProblem(0, 1) != null && _Ps25Rules.AcceptNProblem(7, 1) != null, "AcceptN 0 and 7 invalid (dvpAccepted throws outside 1..6)");
		Check(_Ps25Rules.AcceptNProblem(1, 2) != null && _Ps25Rules.AcceptNProblem(2, 2) == null, "AcceptN 1 invalid on an HTF signal stream (ds > 1), 2 valid");
		foreach (int n in new[] { 2, 3, 5 }) Check(_Ps25Rules.AcceptNProblem(n, 1) == null && _Ps25Rules.AcceptNProblem(n, 2) == null, "AcceptN sweep value " + n + " valid on Data1 and Data2");

		foreach (int side in new[] { +1, -1 })
		{
			// Entry 1 tick beyond the N-th acceptance bar.
			Check(Near(_Ps25Rules.EntryPrice(side, 5020, 5010, Tick), side > 0 ? 5020.25 : 5009.75), S(side) + " entry: 1 tick beyond the acceptance bar's " + (side > 0 ? "high" : "low"));

			// Farther stop (locked): long min(lowestAcceptLow - 1 tick, rail - 0.5 ATR); short max(highestAcceptHigh + 1 tick, rail + 0.5 ATR).
			double atr = 8, rail = side > 0 ? 5010 : 5000;
			// Case A: the acceptance extreme is farther than the rail stop.
			double extA = side > 0 ? 5004 : 5006;   // long 5004 - 0.25 = 5003.75 < 5010 - 4 = 5006; short 5006.25 > 5000 + 4 = 5004
			double sa = _Ps25Rules.FartherStop(side, extA, rail, 0.5, atr, Tick);
			Check(Near(sa, side > 0 ? 5003.75 : 5006.25), S(side) + " farther stop: the acceptance extreme -/+ 1 tick binds when it is farther (" + sa + ")");
			// Case B: the rail stop is farther.
			double extB = side > 0 ? 5009 : 5001;   // long 5008.75 vs 5006 -> 5006; short 5000.75 vs 5004 -> 5004
			double sb = _Ps25Rules.FartherStop(side, extB, rail, 0.5, atr, Tick);
			Check(Near(sb, side > 0 ? 5006 : 5004), S(side) + " farther stop: rail -/+ StopRailAtr x ATR binds when it is farther (" + sb + ")");
			Check(side > 0 ? sb <= extB - Tick && sb <= rail - 0.5 * atr : sb >= extB + Tick && sb >= rail + 0.5 * atr, S(side) + " farther stop is never tighter than either candidate (not the catalogue's tighter 'max' reading)");
			double sc = _Ps25Rules.FartherStop(side, extB, rail, 1.0, atr, Tick);
			Check(Near(sc, side > 0 ? 5002 : 5008), S(side) + " farther stop: StopRailAtr is applied per side (1.0 x ATR)");

			// Cost floor widening (ES 14 ticks = 3.5 pts): a stop inside the floor moves out; a stop beyond it is unchanged; floor 0 (no cost row) unchanged.
			double entry = side > 0 ? 5011 : 5009;
			double near = side > 0 ? 5009 : 5011, far = side > 0 ? 5000 : 5020;
			Check(Near(_Ps25Rules.Widen(entry, near, 14 * Tick), side > 0 ? 5007.5 : 5012.5), S(side) + " widen: a 2-point stop is widened to the 14-tick floor");
			Check(Near(_Ps25Rules.Widen(entry, far, 14 * Tick), far), S(side) + " widen: a stop beyond the floor is unchanged");
			Check(Near(_Ps25Rules.Widen(entry, near, 0), near), S(side) + " widen: floor 0 (no cost row: one startup Warning) leaves the stop unchanged");

			// Targets strictly beyond the entry by at least 1 tick (B6).
			Check(!_Ps25Rules.TargetBeyondEntry(side, entry, entry, Tick), S(side) + " target at the entry is not usable");
			Check(!_Ps25Rules.TargetBeyondEntry(side, entry, entry - side * 2, Tick), S(side) + " target behind the entry is not usable (|target - entry| alone is not enough)");
			Check(!_Ps25Rules.TargetBeyondEntry(side, entry, entry + side * 0.1, Tick), S(side) + " target less than 1 tick beyond the entry is not usable");
			Check(_Ps25Rules.TargetBeyondEntry(side, entry, entry + side * Tick, Tick), S(side) + " target exactly 1 tick beyond the entry is usable");
			Check(!_Ps25Rules.TargetBeyondEntry(side, entry, double.NaN, Tick), S(side) + " a NaN target (no -/+2 sigma rail) is not usable");

			// NextRail: the nearest rail strictly beyond the entry; rails at / behind / within a tick are ignored; none -> NaN (no-target).
			var rails = new List<double> { entry - side * 5, entry, entry + side * 0.1, entry + side * 9, entry + side * 4, entry + side * 20, double.NaN };
			double nr = _Ps25Rules.NextRailTarget(side, entry, rails, Tick);
			Check(Near(nr, entry + side * 4), S(side) + " NextRail: the nearest rail strictly beyond the entry (" + nr + ")");
			Check(double.IsNaN(_Ps25Rules.NextRailTarget(side, entry, new List<double> { entry - side * 1, entry, entry + side * 0.2 }, Tick)), S(side) + " NextRail: no rail beyond the entry -> NaN (skip no-target)");
			Check(double.IsNaN(_Ps25Rules.NextRailTarget(side, entry, null, Tick)), S(side) + " NextRail: no rails -> NaN");

			// Invalidation: long close < rail - delta, short close > rail + delta; a NaN rail (no fit / skipped roll window) holds.
			double d = 0.10 * atr;
			Check(_Ps25Rules.Invalidated(side, rail - side * (d + 0.25), rail, d), S(side) + " invalidation: a close back through rail -/+ delta invalidates");
			Check(!_Ps25Rules.Invalidated(side, rail - side * d, rail, d), S(side) + " invalidation: a close exactly at rail -/+ delta does not (strict)");
			Check(!_Ps25Rules.Invalidated(side, rail - side * 0.5 * d, rail, d), S(side) + " invalidation: a close inside the delta buffer does not");
			Check(!_Ps25Rules.Invalidated(side, rail - side * 50, double.NaN, d), S(side) + " invalidation: a NaN rail holds the position (stop, trail and time stop still apply)");
			Check(!_Ps25Rules.Invalidated(side, rail - side * 50, rail, double.NaN), S(side) + " invalidation: no snapshot (NaN delta) holds the position");

			// EX-05 (PS-02 wiring): HL (long) / LH (short) after the fill bar; raw pivot price to GX.
			var fillBar = new DateTime(2024, 6, 3, 10, 0, 0);
			var lb = side > 0 ? EPs25PivotLabel.HL : EPs25PivotLabel.LH;
			Check(_Ps25Rules.Ex05Pivot(side, side > 0, lb, fillBar.AddMinutes(15), fillBar), S(side) + " EX-05: a confirmed " + lb + " after the fill bar moves the trail");
			Check(!_Ps25Rules.Ex05Pivot(side, side > 0, lb, fillBar, fillBar), S(side) + " EX-05: a pivot whose extreme is the fill bar does not");
			Check(!_Ps25Rules.Ex05Pivot(side, side > 0, EPs25PivotLabel.Other, fillBar.AddMinutes(15), fillBar), S(side) + " EX-05: an unlabelled (LL / HH) pivot does not");
			Check(!_Ps25Rules.Ex05Pivot(side, side < 0, side > 0 ? EPs25PivotLabel.LH : EPs25PivotLabel.HL, fillBar.AddMinutes(15), fillBar), S(side) + " EX-05: the opposite pivot kind does not");
			double lo, hi; _Ps25Rules.Ex05Level(side, 5005, out lo, out hi);
			Check(side > 0 ? Near(lo, 5005) && double.IsPositiveInfinity(hi) : Near(hi, 5005) && double.IsNegativeInfinity(lo), S(side) + " EX-05 level: the raw pivot price (no - / + 1 tick here), the other side +/-Infinity");
		}

		// Session (locked 2026-12-26): the 09:30-09:45 ET block.
		Check(!_Ps25Rules.InOpeningBlock(new TimeSpan(9, 29, 0)), "block: 09:29 ET is outside (and not RTH anyway)");
		Check(_Ps25Rules.InOpeningBlock(new TimeSpan(9, 30, 0)) && _Ps25Rules.InOpeningBlock(new TimeSpan(9, 44, 0)), "block: 09:30 and 09:44 ET closes arm nothing");
		Check(!_Ps25Rules.InOpeningBlock(new TimeSpan(9, 45, 0)) && !_Ps25Rules.InOpeningBlock(new TimeSpan(15, 15, 0)), "block: the 09:45 ET close may arm (the stop rests from 09:45); 15:15 ET is outside");

		// Time stop on the signal stream (B1): 41 Data1 bars for PS-25; 41 x 15 = 615 minutes for MT-07 / KD-05 (ds = 2).
		int gb, gm;
		_Ps25Rules.TimeStop(1, 41, 1, out gb, out gm); Check(gb == 41 && gm == 0, "time stop ds=1: 41 GX bars, 0 minutes");
		_Ps25Rules.TimeStop(2, 41, 15, out gb, out gm); Check(gb == 0 && gm == 615, "time stop ds=2: 0 GX bars, 615 minutes (41 x 15)");
		_Ps25Rules.TimeStop(2, 0, 15, out gb, out gm); Check(gb == 0 && gm == 0, "time stop 0 = off");

		// NextRail partial (locked: only this cell) - GX T1 quantity.
		Check(_Ps25Rules.T1Quantity(1, true) == 1 && _Ps25Rules.T1Quantity(1, false) == 0 && _Ps25Rules.T1Quantity(2, true) == 1 && _Ps25Rules.T1Quantity(3, true) == 1 && _Ps25Rules.T1Quantity(4, false) == 2, "NextRail T1 qty: floor(q / 2); q = 1 ExitAtT1 1, RunnerOnly 0");
		Check(_Ps25Rules.Num(double.NaN) == "NaN" && _Ps25Rules.Num(1.5) == "1.5" && _Ps25Rules.Num(double.PositiveInfinity) == "+inf", "Num formats NaN / numbers / infinity invariantly");
	}
}
