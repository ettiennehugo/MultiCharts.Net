using System;
using PowerLanguage.Function;

// The SW-01 break state (spec 22 section 4 steps 2-6, section 5 pending life, section 5a): first acceptance and the freeze, consecutive acceptance and
// reset, confirmation and the next-day entry rule, break-failed / break-expired, the fill (one trade per break), dropped HLs keeping the break, and the
// RTH-only 60-minute entry life (R1) replayed the way the strategy's setupBar applies EntryEligible / SixtyMinuteClose / Expired.
static partial class Program
{
	static void Break()
	{
		foreach (int side in new[] { +1, -1 })
		{
			double vah = 5010, val = 5000, atr = 20;
			double beyond = side > 0 ? 5013 : 4997, inside = side > 0 ? 5010 : 5000, between = side > 0 ? 5011 : 4999;
			// AcceptDays 2: accept 1, accept 2 = confirmed; edges frozen at the first close.
			var b = new _Sw01Break();
			Check(!b.Active && b.Phase == ESw01Phase.Idle, S(side) + " a fresh break is idle");
			Check(b.Start(side, Day(6, 3), vah, val, 2) == "accept" && b.Accepted == 1 && b.Phase == ESw01Phase.Accepting && Near(b.EVah, vah) && Near(b.EVal, val) && Near(b.W, 10) && b.FirstAcceptDay == Day(6, 3),
				S(side) + " the first acceptance close freezes eVah / eVal / W and counts 1");
			Check(b.DailyClose(Day(6, 4), beyond, atr, 0.1, 0.1, 2, 10) == "confirmed" && b.Confirmed && b.ConfirmDay == Day(6, 4) && b.Accepted == 2, S(side) + " the second consecutive accepted close confirms the break on that day");
			Check(Near(b.EVah, vah) && Near(b.EVal, val), S(side) + " the edges stay frozen after confirmation (a later composite is never re-read)");
			Check(!b.EntryDay(Day(6, 4)) && b.EntryDay(Day(6, 5)), S(side) + " entries only from the trading day after confirmation");
			// Acceptance reset: a non-accepting close between the frozen edge and edge + 0.1 x ATR fails the chain.
			var r = new _Sw01Break();
			r.Start(side, Day(6, 3), vah, val, 2);
			Check(r.DailyClose(Day(6, 4), between, atr, 0.1, 0.1, 2, 10) == "accept-failed" && !r.Active, S(side) + " a close not beyond edge + 0.1 x ATR resets the chain (accept-failed)");
			// AcceptDays 1 (sweep) confirms on the first close; AcceptDays 3 needs three.
			var one = new _Sw01Break();
			Check(one.Start(side, Day(6, 3), vah, val, 1) == "confirmed" && one.ConfirmDay == Day(6, 3), S(side) + " AcceptDays 1 confirms on the first acceptance close");
			var three = new _Sw01Break();
			three.Start(side, Day(6, 3), vah, val, 3);
			Check(three.DailyClose(Day(6, 4), beyond, atr, 0.1, 0.1, 3, 10) == "accept" && three.DailyClose(Day(6, 5), beyond, atr, 0.1, 0.1, 3, 10) == "confirmed" && three.ConfirmDay == Day(6, 5), S(side) + " AcceptDays 3 confirms on the third close");
			// A warmup close (ATR not warm) is not counted and does not reset.
			var w = new _Sw01Break();
			w.Start(side, Day(6, 3), vah, val, 2);
			Check(w.DailyClose(Day(6, 4), beyond, double.NaN, 0.1, 0.1, 2, 10) == "warmup" && w.Accepted == 1 && w.Phase == ESw01Phase.Accepting, S(side) + " a close without ATR20d is not counted and keeps the chain");
			// Break end (b): a counted close back inside before the fill (at the edge counts as inside).
			var f = new _Sw01Break();
			f.Start(side, Day(6, 3), vah, val, 1);
			Check(f.DailyClose(Day(6, 4), between, atr, 0.1, 0.1, 1, 10) == "holding" && f.Confirmed, S(side) + " after confirmation a close beyond the edge but within 0.1 x ATR keeps the break");
			Check(f.DailyClose(Day(6, 5), inside, atr, 0.1, 0.1, 1, 10) == "break-failed" && !f.Active, S(side) + " a close at the frozen edge ends the break (break-failed)");
			// Break end (c): BreakValidDays counted days after confirmation.
			var x = new _Sw01Break();
			x.Start(side, Day(6, 3), vah, val, 1);
			string last = null; int days = 0;
			for (int d = 4; d <= 30 && x.Active; d++) { last = x.DailyClose(Day(6, d), beyond, atr, 0.1, 0.1, 1, 10); days++; }
			Check(last == "break-expired" && days == 10, S(side) + " the break expires on the 10th counted close after confirmation (" + days + ")");
			// Signal lifecycle: a dropped HL keeps the break; the fill (Reset) ends it.
			var s = new _Sw01Break();
			s.Start(side, Day(6, 3), vah, val, 1);
			s.Lock(side > 0 ? 5011 : 4999, Day(6, 4).AddHours(11), Day(6, 4).AddHours(13), 5020, 5012, side > 0 ? 5020.25 : 5011.75, side > 0 ? 5007.5 : 5002.5, side > 0 ? 5020 : 4990);
			Check(s.Locked && !s.Pending, S(side) + " a qualifying pivot locks the trigger (the send waits for an entry-eligible bar)");
			s.SixtyMinuteClose();
			Check(s.BarsSinceSend == 0, S(side) + " 60-minute closes before the first send do not count (the life starts at the send)");
			s.DropSignal();
			Check(s.Confirmed && !s.Locked && !s.Pending && double.IsNaN(s.Trigger), S(side) + " trigger-passed / expired / size-0 / gate drop the HL only: the break stays armed");
			s.Lock(side > 0 ? 5011 : 4999, Day(6, 4).AddHours(11), Day(6, 4).AddHours(13), 5020, 5012, side > 0 ? 5020.25 : 5011.75, side > 0 ? 5007.5 : 5002.5, side > 0 ? 5020 : 4990);
			s.Arm();
			Check(s.Pending && s.BarsSinceSend == 0, S(side) + " the first send starts the entry life");
			s.Reset();
			Check(!s.Active && !s.Pending && !s.Locked, S(side) + " the fill (or break-roll) ends the break: one trade per break");
			// Count while in position: the host arms no new break (the state stays idle until a fresh first acceptance).
			var p = new _Sw01Break();
			Check(p.DailyClose(Day(6, 4), beyond, atr, 0.1, 0.1, 2, 10) == "idle" && !p.Active, S(side) + " an idle break ignores closes (the host's first-acceptance path is skipped while in position)");
		}

		// R1 / I6: the entry life counts only 60-minute closes detected on entry-eligible Data1 bars. ES on-the-hour closes: first send at 09:45,
		// 10:00 uses 1 of 2, 11:00 expires. Globex closes and closes after entryOpen() turns false do not count.
		{
			var b = new _Sw01Break();
			b.Start(1, Day(6, 3), 5010, 5000, 1);
			b.Lock(5011, Day(6, 4).AddHours(9), Day(6, 4).AddHours(9), 5020, 5012, 5020.25, 5007.5, 5020);
			Check(_Sw01Rules.EntryEligible(true, Et(9, 45), true) && !_Sw01Rules.OpeningBlock(Et(9, 45)), "R1: the 09:45 bar is the first eligible send bar");
			b.Arm();
			Step60(b, true, Et(10, 0), true);
			Check(b.BarsSinceSend == 1 && !_Sw01Rules.Expired(b.BarsSinceSend, 2), "R1: the 10:00 close uses 1 of the 2 bars");
			Step60(b, true, Et(11, 0), true);
			Check(_Sw01Rules.Expired(b.BarsSinceSend, 2), "R1: the 11:00 close expires the unfilled stop");

			var g = new _Sw01Break();
			g.Start(-1, Day(6, 3), 5010, 5000, 1);
			g.Lock(4999, Day(6, 4).AddHours(14), Day(6, 4).AddHours(15), 5000, 4995, 4994.75, 5002.5, 4990);
			g.Arm();                                  // sent at 15:05
			Step60(g, true, Et(15, 29), false);       // a 60-minute close detected after entryOpen() turned false: not counted
			Step60(g, false, Et(17, 0), true);        // Globex: entryOpen() reopens at 18:00 but the bar is not RTH
			Step60(g, false, Et(23, 0), true);
			Step60(g, false, Et(4, 0), true);
			Check(g.BarsSinceSend == 0 && g.Pending, "I6: Globex and post-cut-off 60-minute closes do not decrement the life; the pending state survives overnight");
			Step60(g, true, Et(10, 0), true);
			Check(g.BarsSinceSend == 1 && !_Sw01Rules.Expired(g.BarsSinceSend, 2), "I6: the life resumes on the next eligible RTH bar");
			Step60(g, true, Et(9, 30), true);
			Check(g.BarsSinceSend == 1, "the 09:30 bar is not eligible, so a close detected there does not count");
		}
	}

	/// <summary>The strategy's setupBar step for a new 60-minute close: counted only on an entry-eligible Data1 bar (EntryEligible(rthValueBar, closeEt, entryOpen)).</summary>
	static void Step60(_Sw01Break b, bool rthValueBar, TimeSpan closeEt, bool entryOpen)
	{
		if (_Sw01Rules.EntryEligible(rthValueBar, closeEt, entryOpen)) b.SixtyMinuteClose();
	}
}
