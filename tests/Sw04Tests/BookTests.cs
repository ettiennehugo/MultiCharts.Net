using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// The _Sw04Book decision book (spec 52 sections 4, 5, 5a, 9) from the real sandbox file: the once-per-day first send on the 09:31 ET decision bar, every skip
// reason and its day bookkeeping, the gates after the stop check (StopOk on both stops before proposeSize), the unfilled / same-bar fill-and-exit step after
// exitBar, position open, the roll reset, the RTH-close POC exit on the frozen POC and the sessions-held count. Long and short separately.
static partial class Program
{
	static int s_sizeCalls;
	static double[] s_sizeArgs = new double[4];
	static Func<int, double, double, double, int> SizeQ(int q)
	{
		return (s, e, st, w) => { s_sizeCalls++; s_sizeArgs[0] = s; s_sizeArgs[1] = e; s_sizeArgs[2] = st; s_sizeArgs[3] = w; return q; };
	}

	static _Sw04Book Bk()
	{
		var b = new _Sw04Book();
		b.Tick = Tick; b.Bpv = Bpv; b.FloorTicks = 14; b.StopFrac = 0.25; b.RthStart = new TimeSpan(9, 30, 0);
		return b;
	}

	// A valid decision bar (09:31 ET) for a P long (composite 4980-5010, POC 5004, prior close 5006, open 5008, close 5009) or a b short (POC 4986, prior close
	// 4988, open 4984, close 4981); ATR20d 40.
	static _Sw04Bar Dec(int side, DateTime day)
	{
		var b = new _Sw04Bar();
		b.Day = day; b.CloseEt = new TimeSpan(9, 31, 0); b.Rth = true; b.EntryOpen = true;
		b.NonPartial = 3; b.HasComposite = true; b.Atr = 40; b.CompLow = 4980; b.CompHigh = 5010;
		b.ShapeSide = side; b.ShapeName = side > 0 ? "P" : "b";
		b.CompPoc = side > 0 ? 5004 : 4986; b.PriorClose = side > 0 ? 5006 : 4988; b.RthOpen = side > 0 ? 5008 : 4984; b.Close = side > 0 ? 5009 : 4981;
		return b;
	}

	static _Sw04Bar At(DateTime day, int hh, int mm, double close, bool rth = true)
	{
		var b = new _Sw04Bar();
		b.Day = day; b.CloseEt = new TimeSpan(hh, mm, 0); b.Rth = rth; b.EntryOpen = true; b.Close = close;
		return b;
	}

	static bool Has(_Sw04Book bk, string key) { foreach (string e in bk.Events) if (e.StartsWith(key + "|", StringComparison.Ordinal)) return true; return false; }
	static string Ev(_Sw04Book bk, string key) { foreach (string e in bk.Events) if (e.StartsWith(key + "|", StringComparison.Ordinal)) return e; return ""; }

	/// <summary>One flat decision-bar step as the host runs it: Begin, Step, Evaluate.</summary>
	static ESw04Decision Decide(_Sw04Book bk, _Sw04Bar b, int q)
	{
		bk.Begin(b.Day, false, true, true);
		ESw04Decision st = bk.Step(b);
		if (st == ESw04Decision.Decide) bk.Evaluate(b, SizeQ(q));
		else if (st == ESw04Decision.Missed) bk.Missed(b);
		return st;
	}

	static void Book()
	{
		DateTime mon = new DateTime(2024, 6, 3), tue = mon.AddDays(1), wed = mon.AddDays(2);
		foreach (int side in new[] { +1, -1 })
		{
			// Valid setup: one send on the decision bar, sized with the planned entry, the structural and the widened stop.
			var bk = Bk(); s_sizeCalls = 0;
			var d = Dec(side, mon);
			Check(Decide(bk, d, 2) == ESw04Decision.Decide && (bk.Act & _Sw04Act.Send) != 0 && bk.Q == 2 && bk.Side == side && bk.Events.Count == 0, S(side) + " setup: decision bar -> Send q 2, no skip");
			Check(s_sizeCalls == 1 && (int)s_sizeArgs[0] == side && Near(s_sizeArgs[1], d.Close) && Near(s_sizeArgs[2], d.CompPoc - side * 10) && Near(s_sizeArgs[3], d.CompPoc - side * 10), S(side) + " proposeSize(side, decision close, structural, widened) (4 arguments)");
			Check(bk.Decided && bk.AttemptUsed && bk.EvalNow, S(side) + " the day is decided and used; the DAY line is due");
			bk.Sending();
			Check(bk.Sent && bk.TradeSide == side && Near(bk.TradePoc, d.CompPoc), S(side) + " Sending freezes the side and the POC for the POC exit");
			// First send only: the rest of the day never decides or resends.
			bk.Begin(mon, false, true, true); bk.AfterExitFlat(true);
			bool none = true;
			for (int m = 32; m < 60; m++) if (bk.Step(At(mon, 9, m, d.Close)) != ESw04Decision.None) none = false;
			Check(none && bk.Step(Dec(side, mon)) == ESw04Decision.None && (bk.Act & _Sw04Act.Send) == 0, S(side) + " first send only: no later bar of the day decides or resends (market entry, never resent)");

			// Unfilled vs same-bar fill and exit, judged after exitBar.
			var u = Bk(); Decide(u, Dec(side, mon), 1); u.Sending();
			u.Begin(mon, false, true, true); u.AfterExitFlat(true);
			Check((u.Act & _Sw04Act.Disarm) != 0 && Has(u, "unfilled") && !u.Sent && u.TradeSide == 0 && u.AttemptUsed && !u.FillExitNow, S(side) + " unfilled: flat with GX armed after the bar following the send -> Disarm, unfilled, the day stays used");
			var fx = Bk(); Decide(fx, Dec(side, mon), 1); fx.Sending();
			fx.Begin(mon, false, true, true); fx.AfterExitFlat(false);
			Check(fx.FillExitNow && fx.Events.Count == 0 && (fx.Act & _Sw04Act.Disarm) == 0 && !fx.Sent && fx.AttemptUsed && fx.Step(Dec(side, mon)) == ESw04Decision.None, S(side) + " same-bar fill and exit (GX disarmed after exitBar): FILL-EXIT, no disarm, the day stays used, no resend");
			var ns = Bk(); ns.AfterExitFlat(true);
			Check(ns.Events.Count == 0 && ns.Act == _Sw04Act.None, S(side) + " no send pending: the unfilled check does nothing");

			// The trade: sessions held, the POC exit on the RTH close only, the next decision bar while held.
			var t = Bk(); Decide(t, Dec(side, mon), 1); t.Sending();
			t.Begin(mon, false, false, true); t.Filled(side);
			double poc = Dec(side, mon).CompPoc;
			var early = At(mon, 11, 0, poc - side * 5); early.PocExitBar = false;
			Check(t.InTrade && t.SessionsHeld == 1 && !t.PocExitDue(early), S(side) + " a 1-minute close beyond the POC earlier in the session does not exit (RTH close only)");
			var close16 = At(mon, 16, 0, poc - side * Tick); close16.PocExitBar = true;
			Check(t.PocExitDue(close16), S(side) + " POC exit on the entry session's 16:00 ET close strictly beyond the POC");
			var eq16 = At(mon, 16, 0, poc); eq16.PocExitBar = true;
			Check(!t.PocExitDue(eq16), S(side) + " a 16:00 close at the POC holds");
			t.PocExitOn = false;
			Check(!t.PocExitDue(close16), S(side) + " PocExit Off: no POC exit");
			t.PocExitOn = true;
			t.Begin(tue, false, false, true);
			Check(t.SessionsHeld == 2 && !t.Decided && !t.AttemptUsed, S(side) + " next trading day: sessions held 2, a fresh day");
			var dTue = Dec(side, tue);
			Check(t.Step(dTue) == ESw04Decision.Decide, S(side) + " the decision bar arrives while held");
			t.Held(dTue);
			Check(t.Decided && !t.AttemptUsed && Has(t, "position-open") && (t.Act & _Sw04Act.Send) == 0 && t.Step(dTue) == ESw04Decision.None, S(side) + " held: position-open, no decision, no entry, the attempt not used");
			var tue16 = At(tue, 16, 0, poc - side * 2); tue16.PocExitBar = true;
			Check(t.PocExitDue(tue16), S(side) + " POC exit on a later held session's RTH close (the frozen decision POC)");
			t.Begin(new DateTime(2024, 7, 4), false, false, false);
			Check(t.SessionsHeld == 2, S(side) + " a no-RTH date (2024-07-04) is not a session held");
			t.Begin(wed, false, false, true);
			Check(t.SessionsHeld == 3, S(side) + " sessions held 3");
			t.Exited();
			Check(!t.InTrade && t.TradeSide == 0 && double.IsNaN(t.TradePoc) && !t.PocExitDue(tue16), S(side) + " exit clears the trade");

			// Evaluate with a position open (defensive: the host returns earlier).
			var po = Bk(); var dp = Dec(side, mon); dp.PositionOpen = true; s_sizeCalls = 0;
			Decide(po, dp, 2);
			Check(Has(po, "position-open") && !po.AttemptUsed && s_sizeCalls == 0 && (po.Act & _Sw04Act.Send) == 0, S(side) + " no decision while a position is held (position-open, attempt not used)");

			// Skip reasons, each using the day, none calling the sizer.
			Action<string, Action<_Sw04Bar>, string> skip = (what, edit, key) =>
			{
				var k = Bk(); var b = Dec(side, mon); edit(b); s_sizeCalls = 0;
				Decide(k, b, 2);
				Check(Has(k, key) && k.AttemptUsed && k.Decided && (k.Act & _Sw04Act.Send) == 0 && s_sizeCalls == 0 && k.Events.Count == 1, S(side) + " " + what + " -> " + key + " (the day is used, no proposeSize)");
			};
			skip("2 non-partial profiles", b => b.NonPartial = 2, "warmup");
			skip("ATR20d NaN", b => b.Atr = double.NaN, "warmup");
			skip("no composite", b => b.HasComposite = false, "no-composite");
			skip("composite across a roll", b => b.CrossesRoll = true, "composite-crosses-roll");
			skip("Double composite", b => { b.ShapeSide = 0; b.ShapeName = "Double"; }, "no-shape");
			skip("prior close outside the zone", b => b.PriorClose = side > 0 ? 4999.75 : 4990.25, side > 0 ? "close-not-top-third" : "close-not-bottom-third");
			skip("open at the POC", b => b.RthOpen = b.CompPoc, side > 0 ? "open-below-poc" : "open-above-poc");
			skip("decision close beyond the structural stop", b => b.Close = b.CompPoc - side * 11, "stop-beyond-entry");
			skip("roll-window day", b => b.RollWindow = true, "roll-window");
			skip("tier-1 blackout at the decision bar", b => b.Blackout = true, "event-blackout");
			skip("news window at the decision bar", b => b.News = true, "news");
			skip("entryOpen() false", b => b.EntryOpen = false, "entry-cutoff");
			// Gate order: the stop check comes before the gates (all spend the day), the gates in the spec order.
			skip("stop beyond the entry inside a blackout", b => { b.Close = b.CompPoc - side * 11; b.Blackout = true; }, "stop-beyond-entry");
			skip("roll-window day inside a blackout", b => { b.RollWindow = true; b.Blackout = true; }, "roll-window");
			skip("blackout after the cut-off", b => { b.Blackout = true; b.EntryOpen = false; }, "event-blackout");
			var se = Bk(); var be = Dec(side, mon); be.Close = be.CompPoc - side * 11; Decide(se, be, 2);
			Check(Ev(se, "stop-beyond-entry").Contains("risk$/ct("), S(side) + " stop-beyond-entry line carries risk$/ct (a stop exists)");
			var sz = Bk(); Decide(sz, Dec(side, mon), 0);
			Check(Has(sz, "size-0") && sz.AttemptUsed && (sz.Act & _Sw04Act.Send) == 0 && Ev(sz, "size-0").Contains("risk$/ct("), S(side) + " sizer q 0 -> size-0 with risk$/ct (the day is used)");
			var sf = Bk(); if (side > 0) sf.LongAllowed = false; else sf.ShortAllowed = false; s_sizeCalls = 0;
			Decide(sf, Dec(side, mon), 2);
			Check(Has(sf, "side-off") && sf.AttemptUsed && s_sizeCalls == 0 && (sf.Act & _Sw04Act.Send) == 0, S(side) + " Side blocks the side -> side-off (the day is used)");
			var so = Bk(); if (side > 0) so.ShortAllowed = false; else so.LongAllowed = false;
			Decide(so, Dec(side, mon), 2);
			Check((so.Act & _Sw04Act.Send) != 0, S(side) + " the other Side filter leaves this side open");
			var pr = Bk(); Decide(pr, Dec(side, mon), 2); pr.Events.Clear(); pr.PlanRejected();
			Check(Has(pr, "plan-rejected") && pr.AttemptUsed, S(side) + " GX exitPlan rejected -> plan-rejected (the day is used)");
		}

		// Decision-bar semantics: outside RTH, a missing 09:31 bar, the roll reset (on the day's first bar too), the day reset.
		{
			var bk = Bk();
			bk.Begin(mon, false, true, true);
			Check(bk.Step(At(mon, 9, 30, 5000, false)) == ESw04Decision.None && bk.Step(At(mon, 4, 0, 5000, false)) == ESw04Decision.None && bk.Step(At(mon, 9, 31, 5000, false)) == ESw04Decision.None, "no decision outside RTH value bars (overnight, the 09:30 bar)");
			var miss = Bk();
			Check(Decide(miss, At(mon, 9, 33, 5000), 2) == ESw04Decision.Missed && Has(miss, "no-decision-bar") && miss.Decided && miss.AttemptUsed && miss.Step(Dec(+1, mon)) == ESw04Decision.None, "a missing 09:31 bar: no-decision-bar, no late decision that day");
			var rr = Bk();
			rr.Begin(mon, false, true, true); rr.Begin(mon, true, true, true);
			Check(Has(rr, "roll-window") && rr.Decided && rr.AttemptUsed && rr.Step(Dec(+1, mon)) == ESw04Decision.None, "rollResetOn(1) while flat drops today's decision (roll-window)");
			var rf = Bk();
			rf.Begin(mon, false, true, true); rf.Begin(tue, true, true, true);
			Check(Has(rf, "roll-window") && rf.Step(Dec(+1, tue)) == ESw04Decision.None, "rollResetOn(1) on the day's first bar: the day reset runs first, the decision stays dropped");
			var rh = Bk();
			rh.Begin(mon, false, false, true); rh.Begin(mon, true, false, true);
			Check(!Has(rh, "roll-window") && !rh.Decided, "rollResetOn(1) while held: no skip line (GX flattens before the splice)");
			var dr = Bk(); Decide(dr, Dec(+1, mon), 2);
			dr.Begin(tue, false, true, true);
			Check(!dr.Decided && !dr.AttemptUsed && dr.Events.Count == 0 && double.IsNaN(dr.Entry) && dr.Step(Dec(+1, tue)) == ESw04Decision.Decide, "day reset: a new trading day decides again");
			var rs = Bk(); Decide(rs, Dec(+1, mon), 2); rs.Sending(); rs.Filled(+1); rs.ResetRun();
			Check(!rs.InTrade && !rs.Sent && !rs.Decided && rs.Day == DateTime.MinValue && rs.SessionsHeld == 0 && double.IsNaN(rs.TradePoc), "ResetRun clears all state");
		}
	}
}
