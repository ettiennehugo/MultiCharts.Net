using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// _A211Rules (spec 35 sections 3, 4, 5, 5a, 7, 8): pure rules, long and short.
static partial class Program
{
	static void Rules()
	{
		// Section 3: typical price and weight.
		Check(Near(_A211Rules.Typical(12, 9, 9), 10), "typical price (H + L + C) / 3");
		Check(Near(_A211Rules.Weight(0), 1) && Near(_A211Rules.Weight(250), 250), "weight max(1, Volume)");
		Check(_A211Rules.AcceptNeed(false) == 2 && _A211Rules.AcceptNeed(true) == 3, "AcceptBars Two / Three = 2 / 3 bars (sweep {2, 3})");
		Check(_A211Rules.Data2Minutes == 15, "Data2 = 15-minute (section 2, locked item 3)");

		// Section 2 (G10b): the 15-minute start test from the end time - 15 min.
		TimeSpan rs = T(9, 30);
		Check(!_A211Rules.Rth15(true, T(9, 35), rs, 15), "15-minute bar ending 09:35 spans the 09:30 open: not counted");
		Check(!_A211Rules.Rth15(true, T(9, 44), rs, 15), "15-minute bar ending 09:44 (start 09:29): not counted");
		Check(_A211Rules.Rth15(true, T(9, 45), rs, 15), "15-minute bar ending 09:45 (start 09:30): counted (boundary)");
		Check(_A211Rules.Rth15(true, T(16, 0), rs, 15), "15-minute bar ending 16:00: counted");
		Check(!_A211Rules.Rth15(false, T(16, 15), rs, 15), "15-minute bar outside the RTH value window: not counted");
		Check(!_A211Rules.Rth15(false, T(9, 30), rs, 15), "15-minute bar ending 09:30: not an RTH value bar");

		// Section 7 (G10a, O3): pd-crosses-roll through ResetBars.
		var resets = new List<int> { 100, 5000 };
		Check(!_A211Rules.PdCrossesRoll(resets, 200, 4999), "no reset bar in (firstBar, current]: pdVWAP usable");
		Check(_A211Rules.PdCrossesRoll(resets, 200, 5000), "reset bar == current: pd-crosses-roll");
		Check(_A211Rules.PdCrossesRoll(resets, 200, 6000), "reset bar inside (firstBar, current]: pd-crosses-roll");
		Check(!_A211Rules.PdCrossesRoll(resets, 5000, 6000), "reset bar == firstBar (the profile starts on the roll bar): not crossing");
		Check(!_A211Rules.PdCrossesRoll(new List<int>(), 200, 6000) && !_A211Rules.PdCrossesRoll(null, 200, 6000) && !_A211Rules.PdCrossesRoll(resets, -1, 6000), "no resets, null list or no first bar: not crossing");

		// Section 4 step 2 / 5a: the open filter.
		int side;
		Check(_A211Rules.OpenKey(false, double.NaN, 5000, false, out side) == "warmup" && side == 0, "no pdVWAP: warmup");
		Check(_A211Rules.OpenKey(true, 5000, 0, false, out side) == "warmup", "no RTH open: warmup");
		Check(_A211Rules.OpenKey(true, 5000, 4990, true, out side) == "pd-crosses-roll" && side == 0, "pdVWAP across a roll: pd-crosses-roll");
		Check(_A211Rules.OpenKey(true, 5000, 4990, false, out side) == null && side == +1, "open strictly below pdVWAP: long setup");
		Check(_A211Rules.OpenKey(true, 5000, 5010, false, out side) == null && side == -1, "open strictly above pdVWAP: short mirror setup");
		Check(_A211Rules.OpenKey(true, 5000, 5000, false, out side) == "open-not-below" && side == 0, "open equal to pdVWAP: no setup (strict)");

		foreach (int sd in new[] { +1, -1 })
		{
			string n = S(sd);
			double pd = 5000;
			// Acceptance closes (strict).
			Check(_A211Rules.Beyond(sd, pd + sd * 0.25, pd) && !_A211Rules.Beyond(sd, pd, pd) && !_A211Rules.Beyond(sd, pd - sd * 0.25, pd), n + " acceptance close strictly beyond pdVWAP; equality is not");
			// HL / LH.
			double l5 = sd > 0 ? 5002 : 4996, h5 = sd > 0 ? 5004 : 4998, pl = sd > 0 ? 5001 : 4995, ph = sd > 0 ? 5003 : 4999;
			Check(_A211Rules.IsHl(sd, l5, h5, pl, ph, pd), n + " HL: beyond pdVWAP and beyond the previous 5-minute extreme");
			Check(!_A211Rules.IsHl(sd, l5, h5, double.NaN, double.NaN, pd), n + " HL: no previous 5-minute bar, no HL");
			Check(sd > 0 ? !_A211Rules.IsHl(sd, 5000, 5004, 4999, 0, pd) : !_A211Rules.IsHl(sd, 4996, 5000, 0, 5001, pd), n + " HL: extreme equal to pdVWAP is not beyond (strict)");
			Check(sd > 0 ? !_A211Rules.IsHl(sd, 5002, 5004, 5002, 0, pd) : !_A211Rules.IsHl(sd, 4996, 4998, 0, 4998, pd), n + " HL: equal to the previous 5-minute extreme is not a higher low (strict)");
			Check(sd > 0 ? !_A211Rules.IsHl(sd, 5002, 5004, 5003, 0, pd) : !_A211Rules.IsHl(sd, 4996, 4998, 0, 4997, pd), n + " HL: below the previous low (long) / above the previous high (short) is not an HL");
			// HL cancel.
			Check(_A211Rules.HlCancel(sd, pd - sd * 0.25, pd) && !_A211Rules.HlCancel(sd, pd, pd) && !_A211Rules.HlCancel(sd, pd + sd * 1, pd), n + " HL cancelled by a 5-minute close back through pdVWAP (equality does not cancel)");
			// Trigger.
			Check(sd > 0 ? _A211Rules.Trigger(sd, 5004.25, 5004, 5002) && !_A211Rules.Trigger(sd, 5004, 5004, 5002) : _A211Rules.Trigger(sd, 4995.75, 4998, 4996) && !_A211Rules.Trigger(sd, 4996, 4998, 4996), n + " trigger close strictly beyond the HL bar (long above its high, short below its low)");
			// Stop.
			double st = _A211Rules.StructuralStop(sd, 5002, 5004, Tick);
			Check(Near(st, sd > 0 ? 5001.75 : 5004.25), n + " stop: HL low - 1 tick / LH high + 1 tick (" + st + ")");
			Check(!_A211Rules.StopBeyondEntry(sd, sd > 0 ? 5002 : 5004, st, Tick), n + " stop exactly 1 tick beyond the entry is valid");
			Check(_A211Rules.StopBeyondEntry(sd, sd > 0 ? 5001.9 : 5004.1, st, Tick) && _A211Rules.StopBeyondEntry(sd, 5003, double.NaN, Tick), n + " stop under 1 tick beyond the entry (or NaN): stop-beyond-entry");
			// Floor widening.
			double e = 5010;
			double w = _A211Rules.Widen(sd, e, e - sd * 1.0, 14 * Tick);
			Check(Near(w, e - sd * 3.5), n + " cost floor widens a 1-point stop to 14 ticks (" + w + ")");
			Check(Near(_A211Rules.Widen(sd, e, e - sd * 5.0, 14 * Tick), e - sd * 5.0), n + " cost floor leaves a wider stop unchanged");
			Check(Near(_A211Rules.Widen(sd, e, e - sd * 1.0, 0), e - sd * 1.0), n + " no cost row (floor 0): the stop is unchanged");
			Check(_A211Rules.StopValid(sd, e, e - sd) && !_A211Rules.StopValid(sd, e, e + sd) && !_A211Rules.StopValid(sd, e, double.NaN), n + " StopValid: the loss side only");
			Check(!_A211Rules.OpeningBlock(T(9, 45)) && _A211Rules.OpeningBlock(T(9, 44)), "entries from 09:45 ET (Prog 7.6a)");
		}

		// Section 5: target (long).
		string src;
		double t = _A211Rules.Target(+1, 5000, 5010, 4980, 5006, 4990, true, out src);
		Check(Near(t, 5006) && src == "priorVah", "long target: the nearer of priorHigh 5010 and VAH 5006 = VAH");
		t = _A211Rules.Target(+1, 5000, 5004, 4980, 5006, 4990, true, out src);
		Check(Near(t, 5004) && src == "priorHigh", "long target: the nearer = priorHigh 5004");
		t = _A211Rules.Target(+1, 5000, 4999, 4980, 5006, 4990, true, out src);
		Check(Near(t, 5006) && src == "priorVah", "long target: priorHigh below the entry, VAH above = VAH");
		t = _A211Rules.Target(+1, 5000, 5010, 4980, 5006, 4990, false, out src);
		Check(Near(t, 5010) && src == "priorHigh", "long target: prior profile across a roll -> VAH unusable, priorHigh still usable");
		t = _A211Rules.Target(+1, 5000, 4999, 4980, 5000, 4990, true, out src);
		Check(double.IsNaN(t) && src == null, "long target: nothing strictly above the entry -> no-target");
		t = _A211Rules.Target(+1, 5000, 0, 0, double.NaN, double.NaN, true, out src);
		Check(double.IsNaN(t), "long target: no prior levels -> no-target");
		// Short mirror.
		t = _A211Rules.Target(-1, 5000, 5020, 4990, 5010, 4994, true, out src);
		Check(Near(t, 4994) && src == "priorVal", "short target: the nearer of priorLow 4990 and VAL 4994 = VAL");
		t = _A211Rules.Target(-1, 5000, 5020, 4996, 5010, 4994, true, out src);
		Check(Near(t, 4996) && src == "priorLow", "short target: the nearer = priorLow 4996");
		t = _A211Rules.Target(-1, 5000, 5020, 4990, 5010, 4994, false, out src);
		Check(Near(t, 4990) && src == "priorLow", "short target: VAL unusable across a roll, priorLow used");
		t = _A211Rules.Target(-1, 5000, 5020, 5001, 5010, 5000, true, out src);
		Check(double.IsNaN(t), "short target: nothing strictly below the entry -> no-target");

		// Minimum R.
		foreach (int sd in new[] { +1, -1 })
		{
			string n = S(sd);
			double e = 5000, stop = e - sd * 4;
			Check(_A211Rules.FarEnough(sd, e, stop, e + sd * 4, 1.0), n + " target exactly 1 R accepted");
			Check(!_A211Rules.FarEnough(sd, e, stop, e + sd * 3.75, 1.0), n + " target 1 tick short of 1 R: no-target");
			Check(_A211Rules.FarEnough(sd, e, stop, e + sd * 8, 2.0) && !_A211Rules.FarEnough(sd, e, stop, e + sd * 7.75, 2.0), n + " MinTargetR 2.0: 2 R accepted, less skipped");
			Check(!_A211Rules.FarEnough(sd, e, double.NaN, e + sd * 8, 1.0) && !_A211Rules.FarEnough(sd, e, stop, double.NaN, 1.0), n + " NaN stop / target: not far enough");
			// The floor raises the risk: a 2-point structural stop widened to 3.5 points needs a 3.5-point target.
			double w = _A211Rules.Widen(sd, e, e - sd * 2, 14 * Tick);
			Check(!_A211Rules.FarEnough(sd, e, w, e + sd * 3, 1.0) && _A211Rules.FarEnough(sd, e, w, e + sd * 3.5, 1.0), n + " the widened stop sets 1 R (3.5 points)");
		}

		// Side and attempts.
		Check(_A211Rules.SideAllows(EA211SideRule.Both, +1) && _A211Rules.SideAllows(EA211SideRule.Both, -1), "Side Both allows both");
		Check(_A211Rules.SideAllows(EA211SideRule.LongOnly, +1) && !_A211Rules.SideAllows(EA211SideRule.LongOnly, -1), "Side LongOnly blocks the short");
		Check(!_A211Rules.SideAllows(EA211SideRule.ShortOnly, +1) && _A211Rules.SideAllows(EA211SideRule.ShortOnly, -1), "Side ShortOnly blocks the long");
		Check(!_A211Rules.ConsumesAttempt("event-blackout") && !_A211Rules.ConsumesAttempt("news"), "G11: an event-blackout or news skip keeps the day's attempt");
		Check(!_A211Rules.ConsumesAttempt("opening-block"), "a trigger before 09:45 is ignored and keeps the attempt");
		foreach (string k in new[] { "side-off", "roll-window", "entry-cutoff", "stop-beyond-entry", "no-target", "size-0" })
			Check(_A211Rules.ConsumesAttempt(k), "the " + k + " skip uses the day's attempt (section 4 step 7)");

		// Inputs.
		Check(_A211Rules.InputProblems(1.0, 1.0, 0).Count == 0, "defaults are valid");
		Check(_A211Rules.InputProblems(0, 1.0, 0).Count == 1 && _A211Rules.InputProblems(1.0, -1, 0).Count == 1 && _A211Rules.InputProblems(double.NaN, 1.0, 0).Count == 1 && _A211Rules.InputProblems(double.PositiveInfinity, 1.0, 0).Count == 1, "MinTargetR must be > 0 and finite");
		Check(_A211Rules.InputProblems(1.0, 1.0, 120).Count == 0 && _A211Rules.InputProblems(1.0, 1.0, 121).Count == 1 && _A211Rules.InputProblems(1.0, 1.0, -1).Count == 1, "NewsExitMinutes 0..120");
		Check(_A211Rules.Hhmm(T(9, 5)) == "09:05" && _A211Rules.Num(double.NaN) == "NaN" && _A211Rules.Num(5000.25) == "5000.25", "formatting: hh:mm and numbers (invariant)");
	}
}
