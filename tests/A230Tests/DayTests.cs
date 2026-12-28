using System;
using PowerLanguage.Function;

// The day record: day reset, the 10:30 inside test (including the missing-bar fallback, G9), the alert window, the consecutive outside-close
// counts (exactly 2, G9), the attempt, and the short mirror. Then a bar-by-bar simulation of one session.
static partial class Program
{
	const double Lo = 5000, Hi = 5020;

	static _A230Day BalanceDay(int d = 3)
	{
		var s = new _A230Day(); s.Roll(D(d, 0, 0).Date); s.SetBalance(null); return s;
	}

	static void Days()
	{
		var a = new _A230Day();
		Check(a.Roll(D(3, 0, 0)) && !a.Roll(D(3, 0, 0)) && a.Roll(D(4, 0, 0)), "day reset: the first bar of a new day rolls, the same day does not");
		Check(!a.IsBalanceDay && a.BalanceSkip == "warmup" && a.Inside == 0 && !a.Used, "new day: warmup, inside not tested, attempt unused");

		// 10:30 inside test.
		var b = BalanceDay();
		Check(!b.InsideTest(T(10, 29), 5010, Lo, Hi, true) && b.Inside == 0, "no inside test before 10:30");
		Check(b.InsideTest(T(10, 30), 5010, Lo, Hi, true) && b.Inside == 1 && b.SetupDay, "10:30 close strictly inside: setup day");
		var c = BalanceDay();
		c.InsideTest(T(10, 30), Hi, Lo, Hi, true);
		Check(c.Inside == -1 && !c.SetupDay, "10:30 close equal to hi: not inside");
		// Missing 10:30 bar: the first RTH bar closing at or after 10:30.
		var m = BalanceDay();
		Check(!m.InsideTest(T(10, 29), 5030, Lo, Hi, true), "missing 10:30 bar: 10:29 not used");
		Check(m.InsideTest(T(10, 31), 5010, Lo, Hi, true) && m.Inside == 1, "missing 10:30 bar: first RTH bar closing at or after 10:30 used");
		var m2 = BalanceDay();
		m2.InsideTest(T(15, 40), 5010, Lo, Hi, false);
		Check(m2.Inside == -1, "no bar at or after 10:30 before the entry cut-off: not-inside-1030");
		var m3 = BalanceDay(); m3.InsideMissed();
		Check(m3.Inside == -1, "cut-off reached with no inside test: not-inside-1030");
		var nb = new _A230Day(); nb.Roll(D(3, 0, 0)); nb.SetBalance("not-balance"); nb.InsideTest(T(10, 30), 5010, Lo, Hi, true);
		Check(!nb.SetupDay, "not a balance day: inside at 10:30 gives no setup");

		foreach (int side in new[] { +1, -1 })
		{
			double outside1 = side > 0 ? Hi + 1 : Lo - 1, outside2 = side > 0 ? Hi + 2 : Lo - 2, edge = side > 0 ? Hi : Lo;
			var s = BalanceDay(); s.InsideTest(T(10, 30), 5010, Lo, Hi, true);
			Check(s.FiveMinuteClose(D(3, 10, 35), outside1, Lo, Hi, 60) == 0, S(side) + " no breakout without an alert");
			s.Alert(D(3, 10, 40));
			Check(s.FiveMinuteClose(D(3, 10, 45), outside1, Lo, Hi, 60) == 0, S(side) + " first outside close: no signal");
			Check(s.FiveMinuteClose(D(3, 10, 50), outside2, Lo, Hi, 60) == side, S(side) + " two consecutive 5-minute closes outside: signal on the second");
			Check(s.FiveMinuteClose(D(3, 10, 55), outside2, Lo, Hi, 60) == 0, S(side) + " 3rd consecutive outside close does not re-signal (G9)");
			Check(s.FiveMinuteClose(D(3, 11, 0), edge, Lo, Hi, 60) == 0, S(side) + " close equal to the edge resets the count");
			Check(s.FiveMinuteClose(D(3, 11, 5), outside1, Lo, Hi, 60) == 0 && s.FiveMinuteClose(D(3, 11, 10), outside2, Lo, Hi, 60) == side, S(side) + " fresh break after a close at the edge signals again");
			// Non-consecutive reset.
			var n = BalanceDay(); n.InsideTest(T(10, 30), 5010, Lo, Hi, true); n.Alert(D(3, 10, 40));
			n.FiveMinuteClose(D(3, 10, 45), outside1, Lo, Hi, 60);
			n.FiveMinuteClose(D(3, 10, 50), 5010, Lo, Hi, 60);
			Check(n.FiveMinuteClose(D(3, 10, 55), outside1, Lo, Hi, 60) == 0, S(side) + " non-consecutive outside closes: reset, no signal");
			// Window: alert 10:40, 11:40 within, 11:45 expired.
			var w = BalanceDay(); w.InsideTest(T(10, 30), 5010, Lo, Hi, true); w.Alert(D(3, 10, 40));
			w.FiveMinuteClose(D(3, 11, 35), outside1, Lo, Hi, 60);
			Check(w.FiveMinuteClose(D(3, 11, 40), outside2, Lo, Hi, 60) == side, S(side) + " close exactly 60 minutes after the alert is within the window");
			var x = BalanceDay(); x.InsideTest(T(10, 30), 5010, Lo, Hi, true); x.Alert(D(3, 10, 40));
			x.FiveMinuteClose(D(3, 11, 40), outside1, Lo, Hi, 60);
			Check(x.FiveMinuteClose(D(3, 11, 45), outside2, Lo, Hi, 60) == 0 && !x.AlertActive && x.OutUp == 0 && x.OutDn == 0, S(side) + " alert window expiry: no signal, counts reset");
			// New alert restarts the window.
			var r = BalanceDay(); r.InsideTest(T(10, 30), 5010, Lo, Hi, true); r.Alert(D(3, 10, 40));
			r.Alert(D(3, 11, 30));
			r.FiveMinuteClose(D(3, 12, 25), outside1, Lo, Hi, 60);
			Check(r.FiveMinuteClose(D(3, 12, 30), outside2, Lo, Hi, 60) == side, S(side) + " a new alert restarts the 60-minute window");
			// Attempt.
			var u = BalanceDay(); u.Spend();
			Check(u.Used && u.Roll(D(4, 0, 0)) && !u.Used, S(side) + " day reset clears the attempt");
			u.Spend(); u.Reset();
			Check(!u.Used && u.Day == DateTime.MinValue, S(side) + " StartCalc reset clears the day record");
		}

		// Simulation of a session: alert at 10:40, signal at 10:50 skipped by news (attempt kept), 10:55 third outside close no signal,
		// 11:00 close back at hi, 11:05 and 11:10 fresh break -> entry.
		var sim = BalanceDay();
		sim.SetBalance(_A230Rules.BalanceSkip(true, Hi - Lo, 1.2, 20, false));
		sim.InsideTest(T(10, 30), 5010, Lo, Hi, true);
		Check(sim.SetupDay, "sim: balance day inside at 10:30");
		sim.Alert(D(3, 10, 40));
		Check(sim.FiveMinuteClose(D(3, 10, 45), 5021, Lo, Hi, 60) == 0, "sim: first outside close");
		int sig = sim.FiveMinuteClose(D(3, 10, 50), 5022, Lo, Hi, 60);
		Check(sig == 1 && !sim.Used, "sim: signal at 10:50, skipped by news, attempt kept");
		Check(sim.FiveMinuteClose(D(3, 10, 55), 5023, Lo, Hi, 60) == 0, "sim: 3rd consecutive outside close after the news skip does not re-signal");
		Check(sim.FiveMinuteClose(D(3, 11, 0), 5020, Lo, Hi, 60) == 0, "sim: close back at hi resets");
		Check(sim.FiveMinuteClose(D(3, 11, 5), 5021, Lo, Hi, 60) == 0, "sim: fresh break, first close");
		sig = sim.FiveMinuteClose(D(3, 11, 10), 5022, Lo, Hi, 60);
		Check(sig == 1, "sim: fresh break, second close signals");
		sim.Spend();
		Check(sim.Used, "sim: entry sent uses the day");
		// Back-inside exit while in trade.
		Check(_A230Rules.BackInside(5015, Lo, Hi) && !_A230Rules.BackInside(5021, Lo, Hi), "sim: 5-minute close back inside triggers GxInvalidate");

		// Short simulation mirror.
		var ss = BalanceDay(); ss.InsideTest(T(10, 30), 5010, Lo, Hi, true); ss.Alert(D(3, 10, 40));
		ss.FiveMinuteClose(D(3, 10, 45), 4999, Lo, Hi, 60);
		Check(ss.FiveMinuteClose(D(3, 10, 50), 4998, Lo, Hi, 60) == -1, "short sim: two consecutive closes below lo signal");
		Check(ss.FiveMinuteClose(D(3, 10, 55), 4997, Lo, Hi, 60) == 0, "short sim: 3rd close does not re-signal");
		ss.FiveMinuteClose(D(3, 11, 0), 5000, Lo, Hi, 60);
		ss.FiveMinuteClose(D(3, 11, 5), 4999, Lo, Hi, 60);
		Check(ss.FiveMinuteClose(D(3, 11, 10), 4998, Lo, Hi, 60) == -1, "short sim: fresh break signals again");
	}
}
