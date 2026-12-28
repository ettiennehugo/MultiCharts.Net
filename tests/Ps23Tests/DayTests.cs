using System;
using PowerLanguage.Function;

// Day-state simulation (spec 39 section 4 steps 1-4, 7): acceptance, HL / LH, hl-broken, acceptance-lost, day reset.
static partial class Program
{
	static TimeSpan M(int h, int m) { return new TimeSpan(h, m, 0); }

	static _Ps23Day NewDay(int side)
	{
		var d = new _Ps23Day();
		d.Roll(new DateTime(2024, 3, 5));
		d.SetPrior(side, 100, 110, 95, 20);
		return d;
	}

	static void Accept2(_Ps23Day d, int side)
	{
		double c = side > 0 ? 101 : 99;
		d.Thirty(c, M(10, 0)); d.Latch(2, M(10, 0));
		d.Thirty(c, M(10, 30)); d.Latch(2, M(10, 30));
	}

	static void Day()
	{
		// two consecutive 30-minute closes above POC
		var d = NewDay(1);
		Check(d.Thirty(101, M(10, 0)) == EPs23Acc.Counted && !d.Latch(2, M(10, 0)) && d.AcceptCount == 1, "first 30-minute close above POC counts 1");
		Check(d.Thirty(102, M(10, 30)) == EPs23Acc.Counted && d.Latch(2, M(10, 30)) && d.Accepted && d.AcceptEnd == M(10, 30), "two consecutive 30-minute closes above POC -> acceptance latched");
		// AcceptPeriods 1
		var d1 = NewDay(1);
		d1.Thirty(101, M(10, 0));
		Check(d1.Latch(1, M(10, 0)) && d1.Accepted, "AcceptPeriods 1 latches on the first close beyond");

		// non-consecutive reset; close equal to POC resets
		d = NewDay(1);
		d.Thirty(101, M(10, 0));
		Check(d.Thirty(99, M(10, 30)) == EPs23Acc.Reset && d.AcceptCount == 0, "non-consecutive: a close below POC resets the count");
		d.Thirty(101, M(11, 0)); d.Latch(2, M(11, 0));
		Check(!d.Accepted, "count restarts after a reset");
		d.Thirty(101, M(11, 30));
		Check(d.Latch(2, M(11, 30)), "two consecutive again latch");
		d = NewDay(1);
		d.Thirty(101, M(10, 0));
		Check(d.Thirty(100, M(10, 30)) == EPs23Acc.Reset && d.AcceptCount == 0, "close equal to POC resets");

		// HL after acceptance only; the 5-minute bar ending with the acceptance bar is not after it
		d = NewDay(1);
		d.Five(104, 101, M(9, 35));
		Check(d.Five(105, 102, M(9, 40)) == EPs23Hl.None && !d.HlFound, "no HL before acceptance");
		d.Thirty(101, M(10, 0)); d.Latch(2, M(10, 0));
		d.Five(105, 102, M(10, 0));
		d.Thirty(101, M(10, 30)); d.Latch(2, M(10, 30));
		Check(!d.Accepted == false, "accepted");
		// acceptance bar ends 10:30; a 5-minute bar ending 10:30 is not after it
		var e = NewDay(1);
		e.Five(104, 101, M(10, 25));
		Accept2(e, 1);
		Check(e.Five(105, 102, M(10, 30)) == EPs23Hl.None, "5-minute bar closing at the acceptance bar's close is not after it");
		Check(e.Five(105, 102.5, M(10, 35)) == EPs23Hl.Found && e.HlFound && Near(e.HlLow, 102.5) && Near(e.HlHigh, 105), "first later 5-minute HL found");

		// first RTH 5-minute bar cannot be an HL (no previous in the session)
		var f = NewDay(1);
		f.Thirty(101, M(10, 0));   // not accepted yet
		var g = new _Ps23Day(); g.Roll(new DateTime(2024, 3, 6)); g.SetPrior(1, 100, 110, 95, 20);
		// simulate acceptance before the open is impossible; instead check HasPrev5 gating directly
		Check(!g.HasPrev5, "no previous RTH 5-minute bar at the session start");

		// HL low equal to prior low -> not HL; HL low at POC -> not HL
		e = NewDay(1); e.Five(104, 102, M(10, 25)); Accept2(e, 1);
		Check(e.Five(105, 102, M(10, 35)) == EPs23Hl.None, "HL low equal to previous low -> not HL");
		e = NewDay(1); e.Five(104, 99, M(10, 25)); Accept2(e, 1);
		Check(e.Five(105, 100, M(10, 35)) == EPs23Hl.None, "HL low at POC -> not HL");

		// acceptance lost on a later 30-minute close below POC
		e = NewDay(1); Accept2(e, 1);
		Check(e.Thirty(100, M(11, 0)) == EPs23Acc.None && e.Accepted, "close equal to POC after acceptance keeps it");
		Check(e.Thirty(99.75, M(11, 30)) == EPs23Acc.Lost && e.AcceptanceLost && !e.Accepted && !e.AttemptUsed, "acceptance lost on a later 30-minute close below POC; attempt not used");
		e.Five(104, 101, M(11, 30));
		Check(e.Five(105, 102, M(11, 35)) == EPs23Hl.None, "no HL after acceptance lost");

		// HL broken while armed: attempt stays used, no new HL
		e = NewDay(1); e.Five(104, 101, M(10, 25)); Accept2(e, 1);
		e.Five(105, 102, M(10, 35)); e.Arm();
		Check(e.Pending && e.AttemptUsed, "armed: pending, attempt used");
		Check(e.Five(104, 101.5, M(10, 40)) == EPs23Hl.BrokenArmed && !e.Pending && e.NoNewHl, "HL broken cancels the armed stop");
		Check(e.Five(106, 103, M(10, 45)) == EPs23Hl.None && e.AttemptUsed, "no new HL after an armed stop was broken");

		// new HL after a blocked arm followed by hl-broken
		e = NewDay(1); e.Five(104, 101, M(10, 25)); Accept2(e, 1);
		e.Five(105, 102, M(10, 35)); e.BlockHl();
		Check(!e.AttemptUsed, "event-blackout / news / entry-cutoff block keeps the attempt");
		Check(e.Five(104, 101.5, M(10, 40)) == EPs23Hl.BrokenUnarmed && !e.HlFound, "unarmed HL broken -> discarded");
		Check(e.Five(104, 101, M(10, 45)) == EPs23Hl.None, "the breaking bar itself is not a new HL");
		Check(e.Five(105, 101.5, M(10, 50)) == EPs23Hl.Found, "a new HL may be sought on later bars");

		// unarmed HL not blocked (e.g. trigger-passed used the attempt): broken -> no new HL
		e = NewDay(1); e.Five(104, 101, M(10, 25)); Accept2(e, 1);
		e.Five(105, 102, M(10, 35)); e.Spend();   // trigger-passed at the arm: attempt used, never armed
		e.Five(104, 101.5, M(10, 40));
		Check(e.Five(106, 103, M(10, 45)) == EPs23Hl.None && e.AttemptUsed, "HL broken after the attempt was used: no new HL");

		// short mirror
		e = NewDay(-1);
		Check(e.Thirty(99, M(10, 0)) == EPs23Acc.Counted && e.Thirty(100, M(10, 30)) == EPs23Acc.Reset, "short: close equal to POC resets");
		Accept2(e, -1);
		Check(e.Accepted, "short: two consecutive 30-minute closes below POC");
		e.Five(99, 96, M(10, 25));
		Check(e.Five(98.5, 95, M(10, 30)) == EPs23Hl.None, "short: LH at the acceptance close not after it");
		Check(e.Five(98, 95, M(10, 35)) == EPs23Hl.Found && Near(e.HlHigh, 98), "short: LH found");
		e.Arm();
		Check(e.Five(98, 95, M(10, 40)) == EPs23Hl.None, "short: equal high does not break the LH");
		Check(e.Five(98.25, 95, M(10, 45)) == EPs23Hl.BrokenArmed, "short: lh-broken");
		e = NewDay(-1); Accept2(e, -1);
		Check(e.Thirty(100, M(11, 0)) == EPs23Acc.None && e.Thirty(100.25, M(11, 30)) == EPs23Acc.Lost, "short: acceptance lost on a close strictly above POC");

		// day reset and StartCalc reset
		e = NewDay(1); Accept2(e, 1); e.Five(104, 101, M(10, 25)); e.Arm();
		Check(!e.Roll(new DateTime(2024, 3, 5)), "same day: no reset");
		Check(e.Roll(new DateTime(2024, 3, 6)) && !e.Accepted && !e.AttemptUsed && !e.PriorRead && !e.HlFound && e.AcceptCount == 0 && !e.HasPrev5, "day reset clears acceptance, HL, attempt and prior read");
		e.Clear();
		Check(e.Day == DateTime.MinValue && !e.PriorRead, "StartCalc reset (Clear)");
	}
}
