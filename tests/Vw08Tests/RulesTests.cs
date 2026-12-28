using System;
using PowerLanguage.Function;

// The pure VW-08 rules (spec 34 sections 3 to 7): the RTH VWAP, the desired side, the gate, the decision, the size handling, the reference stop and the day state.
static partial class Program
{
	static void Rules()
	{
		Vwap();
		Desired();
		Gate();
		Decide();
		Sizing();
		Day();
		Words();
	}

	static void Vwap()
	{
		var v = new _Vw08Vwap();
		Check(double.IsNaN(v.Value) && v.Bars == 0, "VWAP: NaN before any bar (warmup)");
		Check(Near(_Vw08Rules.Typical(102, 98, 101), 301.0 / 3.0), "VWAP: typical price (H + L + C) / 3");
		Check(v.Add(102, 98, 101, 10) && Near(v.Value, 301.0 / 3.0) && v.Bars == 1, "VWAP: the first bar sets the VWAP to its typical price");
		Check(v.Add(106, 102, 104, 30), "VWAP: a second bar with volume is added");
		double exp = (301.0 / 3.0 * 10 + 104.0 * 30) / 40.0;
		Check(Near(v.Value, exp) && v.Bars == 2, "VWAP: sum(p x v) / sum(v) over two bars = " + exp);
		Check(!v.Add(200, 190, 195, 0) && Near(v.Value, exp) && v.Bars == 2, "VWAP: a Volume == 0 bar is not added (G2a, Gate0Vwap.Add)");
		Check(!v.Add(200, 190, 195, -5) && Near(v.Value, exp), "VWAP: a negative-volume bar is not added");
		Check(!v.Add(200, 190, 195, double.NaN) && Near(v.Value, exp), "VWAP: a NaN-volume bar is not added");
		Check(!v.Add(double.NaN, 190, 195, 5) && Near(v.Value, exp), "VWAP: a NaN-price bar is not added");
		Check(!v.Add(200, 190, 195, double.PositiveInfinity) && Near(v.Value, exp), "VWAP: an infinite-volume bar is not added");
		v.Reset();
		Check(double.IsNaN(v.Value) && v.Bars == 0, "VWAP: Reset clears the sums (new trading day)");
		Check(!v.Add(10, 9, 9.5, 0) && double.IsNaN(v.Value), "VWAP: only zero-volume bars keep the VWAP NaN");
		// Large and fractional weights.
		v.Reset(); v.Add(5000, 4990, 4995, 1e6); v.Add(5010, 5000, 5005, 0.5);
		Check(Near(v.Value, (4995.0 * 1e6 + 5005.0 * 0.5) / (1e6 + 0.5), 1e-7), "VWAP: weighted by volume (a 0.5-lot bar barely moves it)");
	}

	static void Desired()
	{
		Check(_Vw08Rules.DesiredSide(101, 100, 0) == 1 && _Vw08Rules.DesiredSide(101, 100, -1) == 1, "signal: close > VWAP -> long");
		Check(_Vw08Rules.DesiredSide(99, 100, 0) == -1 && _Vw08Rules.DesiredSide(99, 100, 1) == -1, "signal: close < VWAP -> short");
		Check(_Vw08Rules.DesiredSide(100, 100, 1) == 1 && _Vw08Rules.DesiredSide(100, 100, -1) == -1 && _Vw08Rules.DesiredSide(100, 100, 0) == 0, "signal: close == VWAP keeps the desired side (exact equality)");
		Check(_Vw08Rules.DesiredSide(100.25, 100, -1) == 1 && _Vw08Rules.DesiredSide(99.75, 100, 1) == -1, "signal: one tick either side flips the side");
		Check(_Vw08Rules.DesiredSide(double.NaN, 100, 1) == 1 && _Vw08Rules.DesiredSide(100, double.NaN, -1) == -1, "signal: a NaN close or VWAP keeps the side");
	}

	static void Gate()
	{
		Check(_Vw08Rules.GateKey(false, true) == null, "gate: open when no roll and the cut-off is open");
		Check(_Vw08Rules.GateKey(true, true) == "roll-window", "gate: roll session / session after a roll -> roll-window");
		Check(_Vw08Rules.GateKey(false, false) == "entry-cutoff", "gate: entryOpen() false -> entry-cutoff");
		Check(_Vw08Rules.GateKey(true, false) == "roll-window", "gate: the roll gate is named first");
	}

	static void Decide()
	{
		foreach (int side in new[] { 1, -1 })
		{
			Vw08Decision d = _Vw08Rules.Decide(0, side, null);
			Check(d.Action == EVw08Action.Enter && d.EntrySide == side && d.ExitSide == 0 && d.Skip == null && d.Desired == side, S(side) + " decide: flat -> Enter the desired side");
			d = _Vw08Rules.Decide(side, side, null);
			Check(d.Action == EVw08Action.Hold && d.EntrySide == 0 && d.ExitSide == 0, S(side) + " decide: already on the desired side -> Hold");
			d = _Vw08Rules.Decide(side, side, "entry-cutoff");
			Check(d.Action == EVw08Action.Hold && d.Skip == null, S(side) + " decide: a gate does not touch a position on the desired side");
			d = _Vw08Rules.Decide(-side, side, null);
			Check(d.Action == EVw08Action.Reverse && d.ExitSide == -side && d.EntrySide == side && d.Skip == null, S(side) + " decide: other side -> Reverse = host exit of the open side + the opposite entry on the same bar (B2)");
			d = _Vw08Rules.Decide(-side, side, "entry-cutoff");
			Check(d.Action == EVw08Action.ExitOnly && d.ExitSide == -side && d.EntrySide == 0 && d.Skip == "entry-cutoff", S(side) + " decide: reversal on a blocked bar -> host exit still fires, opposite entry skipped (O4)");
			d = _Vw08Rules.Decide(-side, side, "roll-window");
			Check(d.Action == EVw08Action.ExitOnly && d.ExitSide == -side && d.EntrySide == 0 && d.Skip == "roll-window", S(side) + " decide: reversal blocked by the roll gate -> exit only (O4)");
			d = _Vw08Rules.Decide(0, side, "roll-window");
			Check(d.Action == EVw08Action.None && d.EntrySide == 0 && d.ExitSide == 0 && d.Skip == "roll-window", S(side) + " decide: flat and gated -> nothing sent, skip named");
			d = _Vw08Rules.Decide(0, side, "entry-cutoff");
			Check(d.Action == EVw08Action.None && d.Skip == "entry-cutoff", S(side) + " decide: flat at the cut-off -> entry-cutoff skip");
			d = _Vw08Rules.Decide(3 * side, side, null);
			Check(d.Action == EVw08Action.Hold, S(side) + " decide: the position sign, not the quantity, decides");
			d = _Vw08Rules.Decide(-2 * side, side, null);
			Check(d.Action == EVw08Action.Reverse && d.ExitSide == -side, S(side) + " decide: a 2-lot position on the other side reverses");
		}
		Vw08Decision n = _Vw08Rules.Decide(0, 0, null);
		Check(n.Action == EVw08Action.None && n.Skip == null && n.EntrySide == 0, "decide: no desired side yet -> nothing");
		n = _Vw08Rules.Decide(1, 0, null);
		Check(n.Action == EVw08Action.None && n.ExitSide == 0, "decide: no desired side never exits a position");
	}

	static void Sizing()
	{
		foreach (int side in new[] { 1, -1 })
		{
			double entry = 5000.25;
			double rs = _Vw08Rules.ReferenceStop(side, entry, Tick);
			Check(side > 0 ? Near(rs, entry - Tick) : Near(rs, entry + Tick), S(side) + " NB1: the reference stop is one tick on the protective side (" + rs + ")");
			// The host's proposeSize(side, entry, entry - side * tickSize()) under FixedContracts 1: q = 1, no invalid (no Error line).
			SizeProposal p = _PortSize.Propose(ESizingMode.FixedContracts, 1, 100000, 0.5, 0.01, 0.2, side, entry, rs, double.NaN, Bpv, double.NaN, double.NaN);
			Check(p.q == 1 && p.bind == ESizeBind.Fixed && string.IsNullOrEmpty(p.invalid), S(side) + " NB1: FixedContracts 1 with the reference stop -> q 1, bind Fixed, no Error");
			p = _PortSize.Propose(ESizingMode.FixedContracts, 1, 100000, 0.5, 0.01, 0.2, side, entry, double.NaN, double.NaN, Bpv, double.NaN, double.NaN);
			Check(p.q == 0 && !string.IsNullOrEmpty(p.invalid), S(side) + " NB1: without a stop _PortSize.Propose rejects before the FixedContracts branch (why the reference stop exists)");
			p = _PortSize.Propose(ESizingMode.FixedContracts, 1, 100000, 0.5, 0.01, 0.2, side, entry, _Vw08Rules.ReferenceStop(-side, entry, Tick), double.NaN, Bpv, double.NaN, double.NaN);
			Check(p.q == 0 && !string.IsNullOrEmpty(p.invalid), S(side) + " NB1: a reference stop on the wrong side would be rejected");
			p = _PortSize.Propose(ESizingMode.FixedContracts, 1, 1000, 0.5, 0.01, 0.2, side, entry, rs, double.NaN, Bpv, double.NaN, double.NaN);
			Check(p.q == 1, S(side) + " NB1: FixedContracts ignores equity and the stop distance (1 contract on a 1,000 USD account)");
			p = _PortSize.Propose(ESizingMode.ThreeCap, 1, 100000, 0.5, 0.01, 0.2, side, entry, rs, double.NaN, Bpv, 1500, 1e6);
			Check(p.q > 1 && Near(p.riskPerContract, Tick * Bpv), S(side) + " ThreeCap with the reference stop sizes on a 1-tick risk (q " + p.q + "): why the research chart uses FixedContracts (section 6)");
		}
		var d = _Vw08Rules.Decide(-1, 1, null);
		Check(_Vw08Rules.ApplySize(ref d, 1) && d.Action == EVw08Action.Reverse && d.EntrySide == 1, "size: q 1 keeps the reversal");
		d = _Vw08Rules.Decide(-1, 1, null);
		Check(!_Vw08Rules.ApplySize(ref d, 0) && d.Action == EVw08Action.ExitOnly && d.ExitSide == -1 && d.EntrySide == 0, "size-0 on a reversal: the host exit still fires, the entry is dropped");
		d = _Vw08Rules.Decide(0, -1, null);
		Check(!_Vw08Rules.ApplySize(ref d, 0) && d.Action == EVw08Action.None && d.EntrySide == 0 && d.ExitSide == 0, "size-0 when flat: nothing is sent");
		d = _Vw08Rules.Decide(1, 1, null);
		Check(_Vw08Rules.ApplySize(ref d, 0) && d.Action == EVw08Action.Hold, "size: a Hold has no entry to drop");
	}

	static void Day()
	{
		var day = new _Vw08Day();
		var d1 = new DateTime(2024, 3, 11, 0, 0, 0);
		Check(day.Roll(d1) && day.Day == d1 && !day.RollBlocked && day.LastDay == DateTime.MinValue, "day: the first bar opens a day (no previous day)");
		Check(!day.Roll(d1.AddHours(13)), "day: the same trading day is not a new day (the date part is the key)");
		day.Vwap.Add(10, 9, 9.5, 100); day.Desired = 1; day.Entries = 2; day.Reversals = 7;
		Check(day.Roll(d1.AddDays(1)) && double.IsNaN(day.Vwap.Value) && day.Desired == 0 && day.Entries == 0 && day.Reversals == 0, "day: a new day resets the VWAP, the desired side and the counters");
		Check(day.LastDay == d1 && day.LastEntries == 2 && day.LastReversals == 7, "day: the previous day's counters are kept for the DAY line");
		// Roll latch: roll session and the session after are blocked; the session before is not (G2b).
		Check(!day.RollBlocked, "roll: the session before a roll is not blocked");
		day.MarkRoll();
		Check(day.RollBlocked && day.RollToday && !day.RollPrev, "roll: rollResetOn(1) latches the session (roll session blocked)");
		day.MarkRoll();
		Check(day.RollBlocked, "roll: a second latch is idempotent");
		day.Roll(d1.AddDays(2));
		Check(day.RollBlocked && !day.RollToday && day.RollPrev, "roll: the session after a roll is blocked");
		day.Roll(d1.AddDays(3));
		Check(!day.RollBlocked, "roll: two sessions after the roll trade again");
		// Unfilled record.
		int exp;
		Check(!day.Unfilled(0, out exp), "unfilled: nothing sent -> no unfilled line");
		day.Sent(1);
		Check(day.Pending && !day.Unfilled(1, out exp) && exp == 1 && !day.Pending, "unfilled: the entry filled -> no line, record cleared");
		day.Sent(-1);
		Check(day.Unfilled(1, out exp) && exp == -1, "unfilled: a reversal to short with the position still long -> unfilled");
		Check(!day.Unfilled(1, out exp), "unfilled: the record is cleared after one check");
		day.Sent(0);
		Check(day.Unfilled(-1, out exp) && exp == 0, "unfilled: an exit that left the position open -> unfilled");
		day.Sent(0);
		Check(!day.Unfilled(0, out exp), "unfilled: an exit that went flat -> no line");
		day.Sent(5);
		Check(!day.Unfilled(1, out exp) && exp == 1, "unfilled: the intended side is a sign");
		day.Sent(1);
		day.Reset();
		Check(day.Day == DateTime.MinValue && !day.Pending && !day.RollBlocked && double.IsNaN(day.Vwap.Value) && day.LastDay == DateTime.MinValue, "day: Reset clears the run (StartCalc)");
		// A roll on the run's first day: the first day has no previous session.
		day.Roll(d1); day.MarkRoll(); day.Roll(d1.AddDays(1));
		Check(day.RollPrev, "roll: a roll on the first day still blocks the next session");
	}

	static void Words()
	{
		Check(_Vw08Rules.ActionWord(EVw08Action.Enter) == "enter" && _Vw08Rules.ActionWord(EVw08Action.Reverse) == "reverse" && _Vw08Rules.ActionWord(EVw08Action.Hold) == "hold"
			&& _Vw08Rules.ActionWord(EVw08Action.ExitOnly) == "exit-only" && _Vw08Rules.ActionWord(EVw08Action.None) == "blocked", "log: SIGNAL action words (enter / reverse / hold / exit-only / blocked)");
		Check(_Vw08Rules.EntryName(1) == "VW08LE" && _Vw08Rules.EntryName(-1) == "VW08SE" && _Vw08Rules.ExitName(1) == "VW08LX" && _Vw08Rules.ExitName(-1) == "VW08SX", "orders: VW08LE / VW08SE entries, VW08LX / VW08SX exits");
		Check(_Vw08Rules.SideText(1) == "+1" && _Vw08Rules.SideText(-1) == "-1" && _Vw08Rules.SideText(0) == "0", "log: side text");
		Check(_Vw08Rules.Num(double.NaN) == "NaN" && _Vw08Rules.Num(5000.25) == "5000.25", "log: invariant numbers");
	}
}
