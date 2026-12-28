using System;
using PowerLanguage.Function;

// Spec 23 section 4 steps 1-8 / 5a and section 10 (off-MC list): the _A213Day record driven bar by bar. AVWAP_open excludes the 09:30 bar; Hold killed by a
// 5-minute close through AVWAP_open at or before 10:15 (equality not through) and after 10:15 before a fill; pullback arming and the later (or same-bar)
// trigger; Fail two consecutive closes with the 10:30 deadline inclusive; the extreme from the FIRST close; the trigger before 09:45 ignored without using
// the attempt; fail-deadline for no confirmation and for no trigger by the cut-off; the gap-down mirror; one attempt per day; the roll latch.
static partial class Program
{
	const double Av = 5025;   // the AVWAP_open the helper day settles at (flat bars at 5025)

	/// <summary>A tradable day (gap up +1 or gap down -1) with AVWAP_open = 5025 from flat 09:31-09:35 bars (the 09:30 bar is offered too and must not count).</summary>
	static _A213Day Day(int gapSide)
	{
		var d = new _A213Day();
		d.Roll(new DateTime(2024, 6, 3));
		Check(!d.AddBar(T(9, 30), 4000, 4000, 4000, 1000), G(gapSide) + " helper: the 09:30 bar is not added to AVWAP_open");
		for (int m = 31; m <= 35; m++) d.AddBar(T(9, m), Av, Av, Av, 100);
		d.OpenSetup(gapSide, gapSide > 0 ? 5025 : 4955, gapSide > 0 ? 5000 : 4980, 5000, 4980, 40);
		return d;
	}

	static EA213Step Five(_A213Day d, EA213BranchRule br, int hh, int mm, double h, double l, double c) { return d.FiveMinute(br, T(hh, mm), h, l, c, 1030); }
	static EA213Step One(_A213Day d, EA213BranchRule br, int hh, int mm, double h, double l, double c, double ph, double pl, double atr5 = 10) { return d.Data1(br, T(hh, mm), h, l, c, ph, pl, atr5, 0.10, 1015); }

	static void Days()
	{
		// AVWAP_open accumulation (section 3): sum(p x v) / sum(v), typical price, v = max(1, Volume), the 09:30 bar excluded, after 16:00 excluded.
		var a = new _A213Day(); a.Roll(new DateTime(2024, 6, 3));
		a.AddBar(T(9, 30), 9999, 9999, 9999, 5000);
		a.AddBar(T(9, 31), 12, 6, 9, 100);     // p 9
		a.AddBar(T(9, 32), 15, 9, 12, 0);      // p 12, v -> 1
		a.AddBar(T(16, 1), 1, 1, 1, 100000);
		Check(Near(a.Avwap, (9 * 100 + 12 * 1) / 101.0) && Near(a.SumV, 101), "AVWAP_open: typical price x max(1, v) over (09:30, 16:00] only (" + a.Avwap + ")");
		Check(double.IsNaN(new _A213Day().Avwap), "AVWAP_open: NaN before the first bar");
		Check(a.Roll(new DateTime(2024, 6, 4)) && double.IsNaN(a.Avwap) && !a.Opened, "a new trading day resets AVWAP_open and the open");

		foreach (int g in new[] { +1, -1 })
		{
			string n = G(g);
			double thru = Av - g * 1, notThru = Av, with = Av + g * 5;   // a 5-minute close through AVWAP_open, at it, and with the gap
			// ---- Hold ----
			var h = Day(g);
			Check(h.Live && Near(h.Avwap, Av), n + " Hold: live day, AVWAP_open 5025 without the 09:30 bar");
			Check(Five(h, EA213BranchRule.Hold, 9, 40, Av + 3, Av - 3, notThru) == EA213Step.None && !h.HoldLost, n + " Hold: a 5-minute close exactly at AVWAP_open is not through (strict)");
			Check(One(h, EA213BranchRule.Hold, 10, 14, Av + 1, Av - 1, Av, Av + 2, Av - 2) == EA213Step.None && !h.Armed, n + " Hold: no pullback before the 10:15 close");
			Check(Five(h, EA213BranchRule.Hold, 10, 15, Av + 6, Av - 6, thru) == EA213Step.HoldLost && h.HoldLost && !h.Live, n + " Hold: a 5-minute close through AVWAP_open at 10:15 (inclusive) kills Hold");
			string dk; Check(h.CutoffKey(EA213BranchRule.Hold, out dk) == null, n + " Hold: a lost day has nothing waiting at the cut-off");

			var h2 = Day(g);
			Check(Five(h2, EA213BranchRule.Hold, 10, 15, Av + 6, Av - 6, with) == EA213Step.None, n + " Hold: a 10:15 close with the gap keeps Hold");
			// pullback: within 0.10 x ATR5 (1.0) of AVWAP_open. A bar 2 points away does not arm; one within 1.0 arms; the trigger later.
			double far = g > 0 ? Av + 2 : Av - 2, near = g > 0 ? Av + 1 : Av - 1;
			Check(One(h2, EA213BranchRule.Hold, 10, 16, g > 0 ? Av + 6 : far, g > 0 ? far : Av - 6, Av + g * 4, Av + 7, Av - 7) == EA213Step.None && !h2.Armed, n + " Hold: a bar 2 points (> 0.10 x ATR5) from AVWAP_open does not arm");
			Check(One(h2, EA213BranchRule.Hold, 10, 17, g > 0 ? Av + 4 : near, g > 0 ? near : Av - 4, Av + g * 2, Av + 6, Av - 6) == EA213Step.PullbackArmed && h2.Armed, n + " Hold: the first bar within 1.0 of AVWAP_open arms (no same-bar trigger)");
			Check(One(h2, EA213BranchRule.Hold, 10, 18, Av + 4, Av - 4, g > 0 ? Av + 4 : Av - 4, Av + 4, Av - 4) == EA213Step.None, n + " Hold: a close equal to the prior extreme is not a trigger (strict)");
			Check(One(h2, EA213BranchRule.Hold, 10, 19, Av + 5, Av - 5, g > 0 ? Av + 4.25 : Av - 4.25, Av + 4, Av - 4) == EA213Step.HoldSignal, n + " Hold: a later 1-minute close beyond the prior bar's extreme is the signal");
			h2.Spend();
			Check(h2.Used && Five(h2, EA213BranchRule.Hold, 10, 25, Av + 6, Av - 6, thru) == EA213Step.None && h2.Live, n + " Hold: after the signal a close through AVWAP_open no longer reports hold-lost");
			Check(One(h2, EA213BranchRule.Hold, 10, 30, Av + 9, Av - 9, g > 0 ? Av + 8 : Av - 8, Av + 5, Av - 5) == EA213Step.HoldSignal && h2.Used, n + " Hold: a later trigger finds the attempt used (host logs attempt-used once)");
			Check(h2.CutoffKey(EA213BranchRule.Hold, out dk) == null, n + " Hold: nothing waits at the cut-off once the attempt is used");

			var h3 = Day(g);
			Check(One(h3, EA213BranchRule.Hold, 10, 15, g > 0 ? Av + 6 : Av + 0.5, g > 0 ? Av - 0.5 : Av - 6, g > 0 ? Av + 5 : Av - 5, Av + 3, Av - 3) == EA213Step.HoldSignal && h3.Armed, n + " Hold: arm and trigger on the same 10:15 bar (locked item 3: same or later bar; the pullback may trade through AVWAP_open)");
			var h4 = Day(g);
			One(h4, EA213BranchRule.Hold, 10, 20, Av + 1, Av - 1, Av, Av + 2, Av - 2);
			Check(h4.Armed && Five(h4, EA213BranchRule.Hold, 10, 40, Av + 2, Av - 2, thru) == EA213Step.HoldLost && !h4.Live, n + " Hold: after 10:15 a 5-minute close through AVWAP_open before a fill kills Hold (locked item 2)");
			var h5 = Day(g);
			Check(One(h5, EA213BranchRule.Hold, 10, 15, Av + 1, Av - 1, Av, Av + 2, Av - 2, double.NaN) == EA213Step.Warmup && !h5.Live, n + " Hold: ATR5 NaN at the Hold check is warmup and ends the day");
			var h6 = Day(g);
			Check(h6.CutoffKey(EA213BranchRule.Hold, out dk) == "entry-cutoff" && dk.Contains("Hold"), n + " Hold: still waiting at the entry cut-off -> entry-cutoff");

			// ---- Fail ----
			var f = Day(g);
			double ext1 = Av + g * 3, ext2 = Av + g * 2;                              // extremes (high on a gap up, low on a gap down) of the two 5-minute bars
			double hi1 = g > 0 ? ext1 : Av + 1, lo1 = g > 0 ? Av - 4 : ext1, hi2 = g > 0 ? ext2 : Av + 5, lo2 = g > 0 ? Av - 5 : ext2;
			Check(Five(f, EA213BranchRule.Fail, 9, 35, hi1, lo1, thru) == EA213Step.None && f.FailRun == 1 && Near(f.FailExtreme, ext1), n + " Fail: the first close through AVWAP_open starts the run and the extreme");
			Check(Five(f, EA213BranchRule.Fail, 9, 40, hi2, lo2, thru) == EA213Step.FailConfirmed && f.FailConfirmed, n + " Fail: two consecutive closes through confirm on the 09:40 Data2 close (B4)");
			Check(Near(f.FailExtreme, ext1), n + " Fail: the extreme is the one since the FIRST close (" + f.FailExtreme + ", locked item 5)");
			Check(Near(f.FailTrigger, g > 0 ? lo2 : hi2), n + " Fail: the trigger is the second bar's low (gap up) / high (gap down)");
			double trg = f.FailTrigger, beyond = trg - g * 0.25;
			Check(One(f, EA213BranchRule.Fail, 9, 40, Av, Av, beyond, Av, Av) == EA213Step.None, n + " Fail: the confirming Data1 bar is inside the second 5-minute bar, not a later bar");
			Check(One(f, EA213BranchRule.Fail, 9, 41, g > 0 ? Av + 4 : trg, g > 0 ? trg : Av - 4, beyond, Av, Av) == EA213Step.FailBlocked && !f.Used && f.Live, n + " Fail: a qualifying close at 09:41 (before 09:45) is ignored and does not use the attempt (B4)");
			Check(Near(f.FailExtreme, Av + g * 4), n + " Fail: a later Data1 bar beyond the extreme extends it (" + f.FailExtreme + ")");
			Check(One(f, EA213BranchRule.Fail, 9, 44, Av, Av, Av, Av, Av) == EA213Step.None, n + " Fail: a non-qualifying bar before 09:45 does nothing");
			Check(One(f, EA213BranchRule.Fail, 9, 45, Av, Av, trg, Av, Av) == EA213Step.None, n + " Fail: a close exactly at the trigger is not a signal (strict)");
			Check(One(f, EA213BranchRule.Fail, 9, 46, Av, Av, beyond, Av, Av) == EA213Step.FailSignal, n + " Fail: the first qualifying close at or after 09:45 is the signal");
			f.Spend();
			Check(One(f, EA213BranchRule.Fail, 10, 0, Av, Av, beyond, Av, Av) == EA213Step.FailSignal && f.Used && f.CutoffKey(EA213BranchRule.Fail, out dk) == null, n + " Fail: a later qualifying close finds the attempt used");

			var f9 = Day(g);
			Five(f9, EA213BranchRule.Fail, 9, 35, hi1, lo1, thru); Five(f9, EA213BranchRule.Fail, 9, 40, hi2, lo2, thru);
			Check(One(f9, EA213BranchRule.Fail, 9, 40, Av, Av, Av, Av, Av) == EA213Step.None && One(f9, EA213BranchRule.Fail, 9, 45, Av, Av, f9.FailTrigger - g * 0.25, Av, Av) == EA213Step.FailSignal, n + " Fail: a trigger exactly at 09:45 is taken");

			var f2 = Day(g);
			Five(f2, EA213BranchRule.Fail, 9, 35, hi1, lo1, thru);
			Check(Five(f2, EA213BranchRule.Fail, 9, 40, hi2, lo2, notThru) == EA213Step.None && f2.FailRun == 0 && double.IsNaN(f2.FailExtreme), n + " Fail: a close at AVWAP_open breaks the run (consecutive, strict)");
			Check(Five(f2, EA213BranchRule.Fail, 10, 25, hi1, lo1, thru) == EA213Step.None && Five(f2, EA213BranchRule.Fail, 10, 30, hi2, lo2, thru) == EA213Step.FailConfirmed, n + " Fail: the second close at exactly 10:30 confirms (deadline inclusive)");
			var f3 = Day(g);
			Five(f3, EA213BranchRule.Fail, 10, 30, hi1, lo1, thru);
			Check(Five(f3, EA213BranchRule.Fail, 10, 35, hi2, lo2, thru) == EA213Step.FailNoConfirmation && !f3.Live && !f3.Used, n + " Fail: the second close at 10:35 is past FailDeadlineHHMM: fail-deadline (no confirmation)");
			var f4 = Day(g);
			Check(f4.CutoffKey(EA213BranchRule.Fail, out dk) == "fail-deadline" && dk == "no confirmation by FailDeadlineHHMM", n + " Fail: unconfirmed at the cut-off -> fail-deadline, detail no confirmation by FailDeadlineHHMM (R2)");
			Five(f4, EA213BranchRule.Fail, 9, 50, hi1, lo1, thru); Five(f4, EA213BranchRule.Fail, 9, 55, hi2, lo2, thru);
			Check(f4.CutoffKey(EA213BranchRule.Fail, out dk) == "fail-deadline" && dk == "no trigger by cut-off", n + " Fail: confirmed but no trigger by the cut-off -> fail-deadline, detail no trigger by cut-off (R2)");
			var f5 = Day(g);
			Check(Five(f5, EA213BranchRule.Fail, 9, 30, hi1, lo1, thru) == EA213Step.None && f5.FailRun == 0, n + " Fail: the 09:30 Data2 bar is not an RTH 5-minute close");
			var f6 = Day(g);
			Check(Five(f6, EA213BranchRule.Fail, 9, 35, hi1, lo1, with) == EA213Step.None && One(f6, EA213BranchRule.Fail, 9, 50, Av, Av, Av - g * 50, Av, Av) == EA213Step.None, n + " Fail: no Data1 trigger before confirmation");
			// Branch isolation: a Fail-style run on a Hold day kills Hold; Hold checks never touch the Fail state.
			var hb = Day(g);
			Check(Five(hb, EA213BranchRule.Hold, 9, 35, hi1, lo1, thru) == EA213Step.HoldLost && hb.FailRun == 0, n + " branch: on a Hold run the first close through ends the day as hold-lost, the Fail run is untouched");
		}

		// Not tradable / not opened: nothing runs.
		var none = new _A213Day(); none.Roll(new DateTime(2024, 6, 3));
		none.OpenNone(5010, 5000, 5020, 4990, 40);
		string d0;
		Check(none.Opened && !none.Tradable && !none.Live && none.FiveMinute(EA213BranchRule.Fail, T(9, 35), 1, 1, 1, 1030) == EA213Step.None && none.CutoffKey(EA213BranchRule.Hold, out d0) == null, "a skipped day (open-inside-value etc.) runs no branch and logs no cut-off");
		// Roll latch: rollOn(1) on any closed Data1 bar of the trading day blocks the day; a new day clears it.
		var r = new _A213Day(); r.Roll(new DateTime(2024, 3, 11));
		Check(!r.RollSeen, "roll latch: clear at the start of a day");
		r.MarkRoll();
		Check(r.RollSeen && !r.Roll(new DateTime(2024, 3, 11)) && r.RollSeen, "roll latch: stays set for the rest of the trading day");
		Check(r.Roll(new DateTime(2024, 3, 12)) && !r.RollSeen, "roll latch: a new trading day clears it");
		// One attempt per day for both branches (Side block consumes it, section 4 step 6): the host spends before the Side check.
		var s = Day(+1);
		One(s, EA213BranchRule.Hold, 10, 15, Av + 6, Av + 0.5, Av + 5, Av + 3, Av - 3);
		s.Spend();   // Side = ShortOnly blocks the long Hold signal (side-off): the day is used
		Check(s.Used && One(s, EA213BranchRule.Hold, 10, 20, Av + 9, Av + 1, Av + 8, Av + 6, Av) == EA213Step.HoldSignal && s.Used, "Side block consumes the day's attempt: a later signal is attempt-used (LongOnly trades the exact long subset)");
	}
}
