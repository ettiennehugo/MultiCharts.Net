using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// _Ps03Rules: level bar, RTH 5-minute test, level check, delta, ATR5, poke, closes, pivot qualification, trigger / trigger-passed, stop, floor, targets,
// opening block, pending cancels, expiry, side, clock and the input ranges (spec 29 sections 3, 4, 5, 5a, 8.1).
static partial class Program
{
	static void Rules()
	{
		// Level bar (section 4 step 1): the first RTH value bar with ET close strictly after 09:30; the 09:30 bar never reads the level.
		Check(!_Ps03Rules.LevelBar(true, Et(9, 30)) && _Ps03Rules.LevelBar(true, Et(9, 31)) && !_Ps03Rules.LevelBar(false, Et(9, 31)), "level bar: 09:31 RTH value bar yes, 09:30 no, non-RTH no");
		// RTH 5-minute bars by ET close in (09:30, 16:00] (B1 lesson, never IsRth()).
		Check(!_Ps03Rules.Rth5(Et(9, 30)) && _Ps03Rules.Rth5(Et(9, 35)) && _Ps03Rules.Rth5(Et(16, 0)) && !_Ps03Rules.Rth5(Et(16, 5)) && !_Ps03Rules.Rth5(Et(3, 0)), "RTH 5-minute bar: (09:30, 16:00] ET close");
		// Level check: warm-up and the prior-profile roll skip.
		Check(_Ps03Rules.LevelCheck(false, Vah, Val, Poc, false) == "warmup", "level: no prior RTH profile -> warmup");
		Check(_Ps03Rules.LevelCheck(true, 5000, 5000, Poc, false) == "warmup" && _Ps03Rules.LevelCheck(true, 4990, 5010, Poc, false) == "warmup", "level: VAH not above VAL -> warmup");
		Check(_Ps03Rules.LevelCheck(true, Vah, Val, 0, false) == "warmup" && _Ps03Rules.LevelCheck(true, Vah, Val, double.NaN, false) == "warmup", "level: POC not positive / NaN -> warmup");
		Check(_Ps03Rules.LevelCheck(true, Vah, Val, Poc, true) == "prior-crosses-roll", "level: prior profile across a roll splice -> prior-crosses-roll");
		Check(_Ps03Rules.LevelCheck(true, Vah, Val, Poc, false) == null, "level: a usable prior value area");
		// delta = max(2 ticks, 0.10 x ATR5) (catalogue 2.1); NaN in the ATR5 warm-up.
		Check(Near(_Ps03Rules.Delta(2, Tick, 0.10, 3.0), 0.5) && Near(_Ps03Rules.Delta(2, Tick, 0.10, 10.0), 1.0) && Near(_Ps03Rules.Delta(2, Tick, 0.10, 5.0), 0.5), "delta: max(2 ticks, 0.10 x ATR5)");
		Check(double.IsNaN(_Ps03Rules.Delta(2, Tick, 0.10, double.NaN)), "delta: NaN while ATR5 is NaN (warm-up)");
		Check(Near(_Ps03Rules.Delta(3, Tick, 0, 50), 0.75), "delta: DeltaAtr 0 leaves the tick minimum");
		// True range and the contiguity rule (spec 26 I14).
		Check(Near(_Ps03Rules.TrueRange(10, 8, 7, true), 3) && Near(_Ps03Rules.TrueRange(10, 8, 11, true), 3) && Near(_Ps03Rules.TrueRange(10, 8, 9, true), 2), "true range with the previous close");
		Check(Near(_Ps03Rules.TrueRange(10, 8, 2, false), 2) && Near(_Ps03Rules.TrueRange(10, 8, double.NaN, true), 2), "true range: high - low across a gap in time or an unknown close");
		Check(_Ps03Rules.Contiguous(T(10, 5), T(10, 0)) && !_Ps03Rules.Contiguous(T(10, 10), T(10, 0)), "contiguity: exactly 5 minutes apart");
		// ATR5: simple mean of 14 closed true ranges; NaN with fewer than 15 bars.
		var t = new List<DateTime>(); var h = new List<double>(); var l = new List<double>(); var c = new List<double>();
		for (int k = 0; k < 15; k++) { t.Add(T(12, 0).AddMinutes(-5 * k)); h.Add(5002); l.Add(5000); c.Add(5001); }
		Check(Near(_Ps03Rules.MeanTrueRange(t, h, l, c, 14), 2), "ATR5: 14 equal 2-point bars -> 2");
		Check(double.IsNaN(_Ps03Rules.MeanTrueRange(t.GetRange(0, 14), h.GetRange(0, 14), l.GetRange(0, 14), c.GetRange(0, 14), 14)), "ATR5: NaN in warm-up (14 bars, 15 needed)");
		c[3] = 4990;   // the close before bar 2 far away: bar 2's true range becomes 5002 - 4990 = 12
		Check(Near(_Ps03Rules.MeanTrueRange(t, h, l, c, 14), (13 * 2 + 12) / 14.0), "ATR5: a contiguous gap from the previous close widens the true range");
		t[3] = t[3].AddMinutes(-60);  // the halt: bar 2's predecessor is not 5 minutes earlier -> high - low
		for (int k = 4; k < 15; k++) t[k] = t[k].AddMinutes(-60);
		Check(Near(_Ps03Rules.MeanTrueRange(t, h, l, c, 14), 2), "ATR5: across the halt / a missing bar the true range is high - low (spec 26 I14)");
		// Poke at exactly VAH + delta counts; a tick less does not; long mirror at VAL - delta.
		Check(_Ps03Rules.PokeHit(-1, 5010.5, 5005, Vah, Val, 0.5) && !_Ps03Rules.PokeHit(-1, 5010.25, 5005, Vah, Val, 0.5), "S poke: high >= VAH + delta (exact equality counts)");
		Check(_Ps03Rules.PokeHit(+1, 4995, 4989.5, Vah, Val, 0.5) && !_Ps03Rules.PokeHit(+1, 4995, 4989.75, Vah, Val, 0.5), "L poke: low <= VAL - delta (exact equality counts)");
		Check(!_Ps03Rules.PokeHit(-1, 6000, 5005, Vah, Val, double.NaN), "poke: no poke while delta is NaN");
		// Closes: beyond / inside; exact equality is neither.
		Check(_Ps03Rules.BeyondClose(-1, 5010.25, Vah, Val) && !_Ps03Rules.BeyondClose(-1, 5010, Vah, Val) && _Ps03Rules.InsideClose(-1, 5009.75, Vah, Val) && !_Ps03Rules.InsideClose(-1, 5010, Vah, Val), "S closes: > VAH beyond, < VAH inside, == VAH neither");
		Check(_Ps03Rules.BeyondClose(+1, 4989.75, Vah, Val) && !_Ps03Rules.BeyondClose(+1, 4990, Vah, Val) && _Ps03Rules.InsideClose(+1, 4990.25, Vah, Val) && !_Ps03Rules.InsideClose(+1, 4990, Vah, Val), "L closes: < VAL beyond, > VAL inside, == VAL neither");
		Check(_Ps03Rules.StrictlyInside(5000, Val, Vah) && !_Ps03Rules.StrictlyInside(5010, Val, Vah) && !_Ps03Rules.StrictlyInside(4990, Val, Vah) && !_Ps03Rules.StrictlyInside(5011, Val, Vah), "strictly inside value: VAL < c < VAH (R3: an edge close is not inside)");
		// Pivot qualification (section 4 step 5 / 5a).
		DateTime poke = T(10, 0), done = T(10, 15);
		Check(_Ps03Rules.PivotQualifies(-1, EPs03PivotLabel.LH, 5009, 5012, T(10, 15), poke, T(10, 20), done) == null, "S pivot: LH below the poke high, extreme after the poke, confirmed after the inside count -> signal");
		Check(_Ps03Rules.PivotQualifies(-1, EPs03PivotLabel.LH, 5009, 5012, T(10, 10), poke, done, done) == null, "S pivot: confirmed on the bar that completed the inside count qualifies (at or after)");
		Check(_Ps03Rules.PivotQualifies(-1, EPs03PivotLabel.Other, 5009, 5012, T(10, 15), poke, T(10, 20), done) == "not-lh" && _Ps03Rules.PivotQualifies(-1, EPs03PivotLabel.HL, 5009, 5012, T(10, 15), poke, T(10, 20), done) == "not-lh", "S pivot: a high labelled otherwise -> not-lh");
		Check(_Ps03Rules.PivotQualifies(-1, EPs03PivotLabel.LH, 5012, 5012, T(10, 15), poke, T(10, 20), done) == "beyond-poke", "S pivot: LH at the poke high is not below it");
		Check(_Ps03Rules.PivotQualifies(-1, EPs03PivotLabel.LH, 5009, 5012, poke, poke, T(10, 20), done) == "before-poke", "S pivot: extreme not after the poke bar");
		Check(_Ps03Rules.PivotQualifies(-1, EPs03PivotLabel.LH, 5009, 5012, T(10, 5), poke, T(10, 10), done) == "before-inside", "S pivot: confirmed before the inside count completed");
		Check(_Ps03Rules.PivotQualifies(+1, EPs03PivotLabel.HL, 4991, 4988, T(10, 15), poke, T(10, 20), done) == null && _Ps03Rules.PivotQualifies(+1, EPs03PivotLabel.LH, 4991, 4988, T(10, 15), poke, T(10, 20), done) == "not-hl"
			&& _Ps03Rules.PivotQualifies(+1, EPs03PivotLabel.HL, 4987, 4988, T(10, 15), poke, T(10, 20), done) == "beyond-poke", "L pivot: HL above the poke low; LH -> not-hl; below the poke low -> beyond-poke");
		// Trigger 1 tick beyond the confirming bar (locked item 12) and trigger-passed on the current Data1 close (R1).
		Check(Near(_Ps03Rules.Trigger(-1, 5009, 5005, Tick), 5004.75) && Near(_Ps03Rules.Trigger(+1, 4995, 4991, Tick), 4995.25), "trigger: S confirming low - 1 tick, L confirming high + 1 tick");
		Check(_Ps03Rules.TriggerPassed(-1, 5004.75, 5004.75) && _Ps03Rules.TriggerPassed(-1, 5004.5, 5004.75) && !_Ps03Rules.TriggerPassed(-1, 5005, 5004.75), "S trigger-passed: Data1 close at or below the trigger");
		Check(_Ps03Rules.TriggerPassed(+1, 4995.25, 4995.25) && !_Ps03Rules.TriggerPassed(+1, 4995, 4995.25), "L trigger-passed: Data1 close at or above the trigger");
		// The confirming bar's own close can never pass its trigger; the k >= 1 case (confirm one bar late) can, through the later Data1 close.
		double cbLow = 5005, cbClose = 5005.5, trg = _Ps03Rules.Trigger(-1, 5009, cbLow, Tick);
		Check(!_Ps03Rules.TriggerPassed(-1, cbClose, trg) && _Ps03Rules.TriggerPassed(-1, 5004.5, trg), "trigger-passed R1: never on the confirming bar's own close, yes on a later Data1 close at or below (k >= 1)");
		// Stop: poke high + 1 tick; floor widening; stop-beyond-entry.
		Check(Near(_Ps03Rules.StructuralStop(-1, 5012, 1, Tick), 5012.25) && Near(_Ps03Rules.StructuralStop(+1, 4988, 1, Tick), 4987.75) && Near(_Ps03Rules.StructuralStop(-1, 5012, 0, Tick), 5012), "stop: poke high + buffer ticks / poke low - buffer ticks");
		Check(Near(_Ps03Rules.Widen(-1, 5004.75, 5006, 14 * Tick), 5008.25) && Near(_Ps03Rules.Widen(-1, 5004.75, 5012.25, 14 * Tick), 5012.25) && Near(_Ps03Rules.Widen(+1, 4995.25, 4994, 14 * Tick), 4991.75), "floor: a short stop widened to the floor, a wide one kept; long mirror");
		Check(Near(_Ps03Rules.Widen(-1, 5004.75, 5005.5, 0), 5005.5), "floor: 0 ticks (no cost row) leaves the stop unchanged");
		Check(_Ps03Rules.StopOk(-1, 5004.75, 5005, Tick) && !_Ps03Rules.StopOk(-1, 5004.75, 5004.75, Tick) && !_Ps03Rules.StopOk(-1, 5004.75, 5004.9, Tick), "S stop-beyond-entry: the stop must be at least 1 tick above the planned entry");
		Check(_Ps03Rules.StopOk(+1, 4995.25, 4995, Tick) && !_Ps03Rules.StopOk(+1, 4995.25, 4995.25, Tick), "L stop-beyond-entry: the stop must be at least 1 tick below the planned entry");
		// Targets (locked item 6).
		double t1, fin;
		_Ps03Rules.Targets(EPs03Target.PocThenEdge, -1, Poc, Vah, Val, 1, Tick, out t1, out fin);
		Check(Near(t1, 5000) && Near(fin, 4990.25), "S PocThenEdge: T1 at the prior POC, runner at VAL + 1 tick");
		_Ps03Rules.Targets(EPs03Target.PocThenEdge, +1, Poc, Vah, Val, 1, Tick, out t1, out fin);
		Check(Near(t1, 5000) && Near(fin, 5009.75), "L PocThenEdge: T1 at the prior POC, runner at VAH - 1 tick");
		_Ps03Rules.Targets(EPs03Target.Poc, -1, Poc, Vah, Val, 1, Tick, out t1, out fin);
		Check(double.IsNaN(t1) && Near(fin, 5000), "Poc cell: single target at the prior POC");
		_Ps03Rules.Targets(EPs03Target.OppositeEdge, +1, Poc, Vah, Val, 2, Tick, out t1, out fin);
		Check(double.IsNaN(t1) && Near(fin, 5009.5), "OppositeEdge cell: single target at the opposite edge inside by TargetOffsetTicks");
		Check(_Ps03Rules.TargetOk(-1, 5004.5, 5004.75, Tick) && !_Ps03Rules.TargetOk(-1, 5004.6, 5004.75, Tick) && !_Ps03Rules.TargetOk(-1, 5005, 5004.75, Tick), "S target: at least 1 tick below the planned entry");
		Check(_Ps03Rules.TargetOk(+1, 4995.5, 4995.25, Tick) && !_Ps03Rules.TargetOk(+1, 4995.25, 4995.25, Tick), "L target: at least 1 tick above the planned entry");
		Check(!_Ps03Rules.TargetsOk(EPs03Target.PocThenEdge, -1, 5000, 4990.25, 4999.9, Tick) && _Ps03Rules.TargetsOk(EPs03Target.PocThenEdge, -1, 5000, 4990.25, 5004.75, Tick), "no-target: PocThenEdge needs T1 at least 1 tick below the planned entry");
		Check(!_Ps03Rules.TargetsOk(EPs03Target.PocThenEdge, -1, 5000, 5005, 5004.75, Tick), "no-target: PocThenEdge with the runner behind the entry is skipped");
		Check(!_Ps03Rules.TargetsOk(EPs03Target.Poc, +1, double.NaN, 5000, 5000, Tick) && _Ps03Rules.TargetsOk(EPs03Target.Poc, +1, double.NaN, 5000, 4995.25, Tick), "no-target: the single Poc target must be beyond the entry");
		// Opening block (Prog 7.6a).
		Check(_Ps03Rules.OpeningBlock(Et(9, 44)) && !_Ps03Rules.OpeningBlock(Et(9, 45)) && !_Ps03Rules.OpeningBlock(Et(11, 0)), "opening block: no arm on a Data1 bar closing before 09:45 ET");
		// Pending cancels (section 5): back-beyond, new-extreme; equality keeps the stop.
		Check(_Ps03Rules.PendingCancel(-1, 5010.25, 5011, 5008, Vah, Val, 5012) == "back-beyond" && _Ps03Rules.PendingCancel(-1, 5010, 5011, 5008, Vah, Val, 5012) == null, "S pending: a 5-minute close above VAH cancels (back-beyond); a close at VAH does not");
		Check(_Ps03Rules.PendingCancel(-1, 5009, 5012.25, 5008, Vah, Val, 5012) == "new-extreme" && _Ps03Rules.PendingCancel(-1, 5009, 5012, 5008, Vah, Val, 5012) == null, "S pending: a 5-minute high above the poke high cancels (new-extreme); equal does not");
		Check(_Ps03Rules.PendingCancel(+1, 4989.75, 4992, 4989, Vah, Val, 4988) == "back-beyond" && _Ps03Rules.PendingCancel(+1, 4991, 4992, 4987.75, Vah, Val, 4988) == "new-extreme" && _Ps03Rules.PendingCancel(+1, 4990, 4992, 4988, Vah, Val, 4988) == null, "L pending: close < VAL back-beyond, low < poke low new-extreme");
		Check(!_Ps03Rules.Expired(1, 2) && _Ps03Rules.Expired(2, 2) && _Ps03Rules.Expired(3, 2), "expired: after EntryValidBars new 5-minute closes");
		Check(_Ps03Rules.SideOff(+1, false, true) && !_Ps03Rules.SideOff(-1, false, true) && _Ps03Rules.SideOff(-1, true, false) && !_Ps03Rules.SideOff(+1, true, true), "side: LongOnly blocks shorts, ShortOnly blocks longs");
		Check(_Ps03Rules.Clock(Et(9, 35)) == "09:35" && _Ps03Rules.Clock(Et(15, 5)) == "15:05", "clock: invariant HH:mm");
		// Input ranges (section 8.1).
		Check(_Ps03Rules.InputProblems(0.5, 0.1, 0.1, 2, 2, 1, 1, 2, 2, 2, 2, 1, 1, 1, 1, 0, 25).Count == 0, "inputs: the defaults are valid");
		Check(_Ps03Rules.InputProblems(1.0, 0.1, 0.1, 2, 2, 1, 1, 2, 2, 2, 2, 1, 1, 1, 1, 0, 25).Count == 1 && _Ps03Rules.InputProblems(0, 0.1, 0.1, 2, 2, 1, 1, 2, 2, 2, 2, 1, 1, 1, 1, 0, 25).Count == 1, "inputs: T1ScalePct must be in (0, 1) (a fraction, not 0-100)");
		Check(_Ps03Rules.InputProblems(50, 0.1, 0.1, 2, 2, 1, 1, 2, 2, 2, 2, 1, 1, 1, 1, 0, 25).Count == 1, "inputs: T1ScalePct 50 (a 0-100 value) is invalid");
		Check(_Ps03Rules.InputProblems(0.5, -0.1, -0.1, 0, 0, 4, -1, 0, 5, 0, 13, -1, -1, -1, -1, 121, -1).Count == 16, "inputs: every out-of-range value is reported");
		Check(_Ps03Rules.InputProblems(0.5, 0, 0, 1, 1, 0, 3, 1, 4, 1, 12, 0, 0, 0, 0, 120, 0).Count == 0, "inputs: the range edges are valid");
		Check(_Ps03Rules.Num(double.NaN) == "NaN" && _Ps03Rules.Num(5004.75) == "5004.75", "number formatting");
	}
}
