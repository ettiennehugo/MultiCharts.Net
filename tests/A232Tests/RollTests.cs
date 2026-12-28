using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// The roll latch (spec 37 section 3, Rev 1.1 B3, Rev 1.2 R1) against the real _GmmProfileTracker: an 18:00 ET Globex-open splice latched on its bar and
// passed to the next RTH-complete feed advances the auto contract id; a roll on the RTH-complete bar itself is latched before that bar's feed.
static partial class Program
{
	static double Gauss32(_Rng r) { double u = Math.Max(r.NextDouble(), 1e-300), v = r.NextDouble(); return Math.Sqrt(-2 * Math.Log(u)) * Math.Cos(2 * Math.PI * v); }

	static List<RingBar> Session32(DateTime day, double center, double spread, ulong seed)
	{
		var r = new _Rng(seed); var bars = new List<RingBar>(); DateTime t = day.Date.AddHours(9.5);
		for (int i = 0; i < 390; i++)
		{
			double m = (i / 65) % 2 == 0 ? center - 2 * spread : center + 2 * spread;
			double c = Math.Round((m + spread * 0.25 * Gauss32(r)) * 4) / 4, rng = 0.25 * (1 + r.NextInt(3));
			bars.Add(new RingBar { bar = i, time = t.AddMinutes(i + 1), tradingDay = day.Date, o = c, c = c, h = c + rng, l = c - rng, v = 100 + r.NextInt(400), rth = true });
		}
		return bars;
	}

	/// <summary>The host feed: OnSessionClose with the latch taken (cleared), then Levels().</summary>
	static void Feed32(_GmmProfileTracker tr, _A232RollLatch latch, DateTime day, int i)
	{
		bool roll = latch.TakeForFeed();
		tr.OnSessionClose(day, Session32(day, 4800 + i, 4, (ulong)(100 + i)), roll);
		tr.Levels();
	}

	static void Rolls()
	{
		var d0 = new DateTime(2024, 3, 1);
		// Baseline: no latch, the splice at 18:00 ET is not seen by a feed that reads rollOn(1) on the RTH-complete bar.
		var t0 = new _GmmProfileTracker(0.25);
		var l0 = new _A232RollLatch();
		for (int i = 0; i < 22; i++) Feed32(t0, l0, d0.AddDays(i), i);
		string c0 = t0.LastSigma.contract;
		Check(t0.LastSigma.ok, "baseline: 22 sessions fit (" + c0 + ")");

		// Latched: 18:00 ET Globex-open splice on the evening before session 22.
		var tr = new _GmmProfileTracker(0.25);
		var latch = new _A232RollLatch();
		for (int i = 0; i < 22; i++)
		{
			latch.Observe(false);   // closed Data1 bars of the session
			Feed32(tr, latch, d0.AddDays(i), i);
		}
		string before = tr.LastSigma.contract;
		Check(tr.LastSigma.ok && before == c0, "before the roll: contract " + before);
		// evening: the 18:00 ET bar is the roll bar (rollResetOn(1) true), later evening bars false; the day reset at 18:00 does not clear the latch
		latch.Observe(true);
		Check(latch.Latched, "roll latch set by rollResetOn(1) on the 18:00 ET Globex-open splice");
		for (int k = 0; k < 100; k++) latch.Observe(false);
		Check(latch.Latched, "the latch survives the overnight bars and the day reset");
		Feed32(tr, latch, d0.AddDays(22), 22);
		string after = tr.LastSigma.contract;
		Check(after != before, "the latched roll passed to OnSessionClose advances the auto contract id (" + before + " -> " + after + ")");
		Check(!latch.Latched, "the latch is cleared after the feed");
		Check(!tr.LastSigma.ok && tr.LastSigma.reason == "insufficient window", "the roll session is excluded: insufficient window (" + tr.LastSigma.reason + ")");
		var lv = new _A232Levels();
		lv.Build(true, tr.LastSigma.ok, tr.LastSigma.reason, null, null, tr.LastSigma.priorVwap, tr.LastSigma.sigmaHat, Tick);
		Check(lv.Key == "insufficient-window", "insufficient window -> skip insufficient-window");
		for (int i = 23; i < 42; i++) Feed32(tr, latch, d0.AddDays(i), i);
		Check(!tr.LastSigma.ok, "fewer than 20 sessions of the new contract: still insufficient window");
		Feed32(tr, latch, d0.AddDays(42), 42);
		Check(tr.LastSigma.ok && tr.LastSigma.contract == after, "20 sessions of the new contract: levels again on contract " + tr.LastSigma.contract);

		// R1: a roll landing on the RTH-complete bar itself is latched before that bar's feed.
		var t2 = new _GmmProfileTracker(0.25);
		var l2 = new _A232RollLatch();
		for (int i = 0; i < 22; i++) Feed32(t2, l2, d0.AddDays(i), i);
		string b2 = t2.LastSigma.contract;
		l2.Observe(true);   // step 0a on the RTH-complete bar
		Feed32(t2, l2, d0.AddDays(22), 22);   // step 1 on the same bar
		Check(t2.LastSigma.contract != b2 && !l2.Latched, "R1: a roll on the RTH-complete bar itself is latched before that bar's feed (" + b2 + " -> " + t2.LastSigma.contract + ")");

		// A roll on a no-RTH Globex date stays latched until the next fed RTH session.
		var l3 = new _A232RollLatch();
		l3.Observe(true);
		l3.Observe(false);   // the no-RTH date is not fed
		Check(l3.Latched && l3.TakeForFeed() && !l3.Latched, "a roll on a no-RTH date stays latched until the next fed RTH session, then clears");
		l3.Observe(true); l3.Clear();
		Check(!l3.Latched, "StartCalc clears the latch");
	}
}
