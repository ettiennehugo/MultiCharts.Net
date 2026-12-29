using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// _Ps14Setup checks (spec 50 sections 3 and 4): slot pools, RTH 5-minute bars built from Data1, RTH-only ATR5, ledge candidate, departure,
// revisit window, run-through, speed filter, rejection, candidate-ignored, blackout, warmup and the long mirror.
static partial class Program
{
	const int RS = 570, VE = 960;

	sealed class P
	{
		public double LedgeZ = 2.0, CloseFrac = 0.3, DepartureAtr = 1.0, SlowRangeFrac = 1.2, Delta = 0.5;
		public int DepartureBars = 3, RevisitBars = 12;
		public bool SpeedOn = true;
	}

	sealed class Run
	{
		public readonly List<string> Keys = new List<string>();
		public readonly List<int> KeyBars = new List<int>();
		public readonly List<_Ps14Signal> Signals = new List<_Ps14Signal>();
		public readonly List<int> SignalBars = new List<int>();
		public readonly Dictionary<int, int> Stage = new Dictionary<int, int>();
		public readonly Dictionary<int, double> Atr = new Dictionary<int, double>();
		public bool Has(string k) { return Keys.Contains(k); }
		public int BarOf(string k) { int i = Keys.IndexOf(k); return i < 0 ? -1 : KeyBars[i]; }
	}

	static double Mir(double x, bool m) { return m ? 10000 - x : x; }

	// five(j) = { high, low, close, volume } of RTH 5-minute bar j (close 09:35 + 5j ET), short-side prices; mirror flips them around 5000 for the long side.
	// pre = { high, low, close } of the 09:25 ET Globex bar (09:26-09:30), or null when missing. Every 5-minute bar is fed as five equal Data1 bars.
	static Run FeedDay(_Ps14Setup st, DateTime day, Func<int, double[]> five, P p, bool mirror = false, Func<int, bool> blackout = null, double[] pre = null, Action<_Ps14Setup, int> onSignal = null, int bars = 78)
	{
		var r = new Run();
		st.BeginDay(day, false);
		if (pre != null)
			for (int m = RS - 4; m <= RS; m++) st.OnBar(day.AddMinutes(m), Mir(mirror ? pre[1] : pre[0], mirror), Mir(mirror ? pre[0] : pre[1], mirror), Mir(pre[2], mirror), 10, false, RS, VE, true);
		for (int j = 0; j < bars; j++)
		{
			double[] b = five(j);
			double h = Mir(mirror ? b[1] : b[0], mirror), l = Mir(mirror ? b[0] : b[1], mirror), c = Mir(b[2], mirror);
			for (int i = 1; i <= 5; i++)
			{
				int m = RS + 5 * j + i;
				st.OnBar(day.AddMinutes(m), h, l, c, b[3] / 5.0, blackout != null && blackout(j), RS, VE, true);
				if (!st.FiveDone) continue;
				r.Atr[j] = st.Atr5;
				st.EvaluateFive(p.LedgeZ, p.CloseFrac, p.DepartureBars, p.DepartureAtr, p.RevisitBars, p.SpeedOn, p.SlowRangeFrac, p.Delta);
				foreach (var e in st.Events) { r.Keys.Add(e.Key); r.KeyBars.Add(j); }
				if (st.Signal != null) { r.Signals.Add(st.Signal); r.SignalBars.Add(j); if (onSignal != null) onSignal(st, j); }
				r.Stage[j] = st.Stage;
			}
		}
		return r;
	}

	static double[] FlatB(int j) { return new double[] { 5001, 4999, 5000, 100 }; }

	// 10 warm sessions: flat 5-minute bars (range 2, true range 2), slot volume 90 / 110 alternating (mean 100, sigma 10).
	static _Ps14Setup Warm(DateTime d0)
	{
		var st = new _Ps14Setup();
		for (int s = 0; s < 10; s++) { int ss = s; FeedDay(st, d0.AddDays(s), j => new double[] { 5001, 4999, 5000, ss % 2 == 0 ? 90 : 110 }, new P()); }
		return st;
	}

	// The base short scenario: ledge at bar 10 (10:25 ET, high 5004, close 5000.5, z = 2), departure on bar 11, flat bars, then bar 22 (k = 12) revisits and rejects.
	static Func<int, double[]> Scenario(Func<int, double[]> overrides)
	{
		return j =>
		{
			double[] o = overrides != null ? overrides(j) : null;
			if (o != null) return o;
			if (j == 10) return new double[] { 5004, 5000, 5000.5, 120 };
			if (j == 22) return new double[] { 5004, 5001, 5001.5, 100 };
			return FlatB(j);
		};
	}

	static void Setup()
	{
		DateTime d0 = new DateTime(2024, 6, 3);
		DateTime test = d0.AddDays(10);

		var st = Warm(d0);
		Check(st.SessionsCommitted == 9 && st.PoolCount(935) == 9, "pools: the current session never enters its own pool (" + st.PoolCount(935) + ")");

		// Base scenario, both sides.
		foreach (bool mir in new[] { false, true })
		{
			int side = mir ? +1 : -1;
			string sd = S(side);
			st = Warm(d0);
			var r = FeedDay(st, test, Scenario(null), new P(), mir);
			Check(st.PoolCount(935) == 10, sd + " pools: 10 sessions committed at the day reset");
			Check(r.BarOf("ledge") == 10 && r.BarOf("confirm") == 11, sd + " ledge at bar 10 (z == 2 qualifies), confirmed on bar 11");
			Check(r.Signals.Count == 1 && r.SignalBars[0] == 22, sd + " the revisit at bar 22 (k = 12) rejects -> signal");
			if (r.Signals.Count == 1)
			{
				var s = r.Signals[0];
				Check(s.Side == side && Near(s.Level, Mir(5004, mir)) && Near(s.Entry, Mir(5001.5, mir)) && s.BarsSince == 12 && s.CloseEt == new TimeSpan(11, 25, 0), sd + " signal: side, level, entry = rejection close, k = 12, 11:25 ET");
			}
			Check(r.Stage[21] == _Ps14Setup.StageConfirmed, sd + " the confirmed ledge stays live through the window");
			Check(st.DayCandidates == 1 && st.DayConfirmed == 1 && st.DayRevisits == 1 && st.DayRejections == 1, sd + " day tallies");

			// size-0 (or any spend) clears the ledge: a later revisit bar gives no second signal.
			st = Warm(d0);
			r = FeedDay(st, test, Scenario(j => j == 23 ? new double[] { 5004, 5001, 5001.5, 100 } : null), new P(), mir, null, null, (x, j) => x.Spend());
			Check(r.Signals.Count == 1 && st.Stage == _Ps14Setup.StageNone, sd + " size-0 spends the ledge: no retry on the next revisit bar");
			// a kept gate leaves the ledge live: the next rejecting revisit bar signals again.
			st = Warm(d0);
			r = FeedDay(st, test, Scenario(j => j == 23 ? new double[] { 5004, 5001, 5001.5, 100 } : null), new P(), mir);
			Check(r.Signals.Count == 2 && r.SignalBars[1] == 23, sd + " a kept gate leaves the ledge live for the next revisit bar");

			// Revisit at bar 21 (k = 11) is not eligible; bar 22 is.
			st = Warm(d0);
			r = FeedDay(st, test, Scenario(j => j == 21 ? new double[] { 5004, 5001, 5001.5, 100 } : null), new P(), mir);
			Check(r.Signals.Count == 1 && r.SignalBars[0] == 22, sd + " revisit at bar 11 not eligible, bar 12 eligible");

			// Run-through before the revisit window (bar 15, k = 5) spends the ledge.
			st = Warm(d0);
			r = FeedDay(st, test, Scenario(j => j == 15 ? new double[] { 5005.5, 5003, 5005, 100 } : null), new P(), mir);
			Check(r.BarOf("run-through") == 15 && r.Signals.Count == 0 && r.Stage[15] == _Ps14Setup.StageNone, sd + " run-through on a bar before the revisit window spends the ledge");
			// Run-through on a revisit bar (k = 12).
			st = Warm(d0);
			r = FeedDay(st, test, Scenario(j => j == 22 ? new double[] { 5005.5, 5003, 5004.75, 100 } : null), new P(), mir);
			Check(r.BarOf("run-through") == 22 && r.Signals.Count == 0, sd + " run-through on a revisit bar (close beyond level + delta)");
			// A close exactly at level + delta is not a run-through.
			st = Warm(d0);
			r = FeedDay(st, test, Scenario(j => j == 15 ? new double[] { 5004.5, 5003, 5004.5, 100 } : null), new P(), mir);
			Check(!r.Has("run-through") && r.Signals.Count == 1, sd + " close equal to level + delta is not a run-through");

			// Speed filter on the 3 bars before the revisit bar: wide bars 19-21 -> not-slow (ledge kept); SpeedFilter Off -> signal.
			Func<int, double[]> wide = j => j >= 19 && j <= 21 ? new double[] { 5002, 4996, 5000, 100 } : null;
			st = Warm(d0);
			r = FeedDay(st, test, Scenario(wide), new P(), mir);
			Check(r.BarOf("not-slow") == 22 && r.Signals.Count == 0 && r.Stage[22] == _Ps14Setup.StageConfirmed, sd + " not-slow: the 3 bars before the revisit bar are too wide; ledge kept");
			st = Warm(d0);
			r = FeedDay(st, test, Scenario(wide), new P { SpeedOn = false }, mir);
			Check(r.Signals.Count == 1 && !r.Has("not-slow"), sd + " SpeedFilter Off skips the speed test");
			// The revisit bar's own range does not enter the speed filter: a wide rejection bar still trades.
			st = Warm(d0);
			r = FeedDay(st, test, Scenario(j => j == 22 ? new double[] { 5004, 4994, 4996, 100 } : null), new P(), mir);
			Check(r.Signals.Count == 1, sd + " the speed filter uses the 3 bars before the revisit bar, not the revisit bar itself");

			// Rejection needs the lower half: a revisit that closes high in its range is not a rejection (ledge kept, no signal).
			st = Warm(d0);
			r = FeedDay(st, test, Scenario(j => j == 22 ? new double[] { 5004, 5001, 5003, 100 } : null), new P(), mir);
			Check(r.Signals.Count == 0 && r.Stage[22] == _Ps14Setup.StageConfirmed && st.DayRevisits == 1, sd + " a revisit that closes in the upper half is not a rejection");

			// Departure: equal to 1 x ATR5 (ATR5 = 2 at the candidate) qualifies; 1 tick short -> no-departure after 3 bars.
			st = Warm(d0);
			r = FeedDay(st, test, Scenario(j => j == 11 ? new double[] { 5003, 5002, 5002.5, 100 } : null), new P(), mir);
			Check(r.Atr[10] == 2 && r.BarOf("confirm") == 11, sd + " departure equal to 1 x ATR5 confirms");
			st = Warm(d0);
			r = FeedDay(st, test, Scenario(j => j >= 11 && j <= 13 ? new double[] { 5003, 5002.25, 5002.5, 100 } : null), new P(), mir);
			Check(r.BarOf("no-departure") == 13 && !r.Has("confirm") && r.Signals.Count == 0, sd + " departure not reached within 3 bars -> no-departure");
			// Departure-window break drops the candidate.
			st = Warm(d0);
			r = FeedDay(st, test, Scenario(j => j == 11 ? new double[] { 5004.25, 5000, 5000.5, 100 } : null), new P(), mir);
			Check(r.BarOf("ledge-broken") == 11 && r.Signals.Count == 0, sd + " a departure-window bar beyond the level drops the candidate (ledge-broken)");

			// ATR5 frozen at the candidate bar: wide later bars change ATR5 but not the ledge's departure ATR.
			st = Warm(d0);
			double frozen = double.NaN;
			r = FeedDay(st, test, Scenario(j => j == 11 ? new double[] { 5003, 5002.5, 5002.5, 100 } : j == 12 ? new double[] { 5003.5, 4990, 4995, 100 } : null), new P(), mir, null, null, null, 13);
			frozen = st.LedgeAtr;
			Check(Near(frozen, 2) && r.Atr[12] > 2 && r.BarOf("confirm") == 12, sd + " ATR5 frozen at the candidate bar (" + frozen + ")");

			// z just below 2 -> no ledge.
			st = Warm(d0);
			r = FeedDay(st, test, Scenario(j => j == 10 ? new double[] { 5004, 5000, 5000.5, 119 } : null), new P(), mir);
			Check(!r.Has("ledge") && r.Signals.Count == 0, sd + " z below LedgeZ -> no ledge");
			// A ledge bar inside a tier-1 blackout is not recorded.
			st = Warm(d0);
			r = FeedDay(st, test, Scenario(null), new P(), mir, j => j == 10);
			Check(r.BarOf("event-blackout") == 10 && !r.Has("ledge") && r.Signals.Count == 0, sd + " a ledge bar inside a tier-1 blackout is not recorded");

			// New candidate (opposite side) ignored while a confirmed ledge is live.
			st = Warm(d0);
			r = FeedDay(st, test, Scenario(j => j == 13 ? new double[] { 5000, 4995, 4999, 120 } : null), new P(), mir);
			Check(r.BarOf("candidate-ignored") == 13 && Near(st.Level, double.NaN) == false && r.Signals.Count == 1 && Near(r.Signals[0].Level, Mir(5004, mir)), sd + " new candidate ignored while a confirmed ledge is live; the confirmed level is kept");
			// A newer candidate replaces an unconfirmed one (DepartureAtr 5 keeps the first unconfirmed).
			st = Warm(d0);
			r = FeedDay(st, test, Scenario(j => j == 11 ? new double[] { 5000, 4995, 4999.5, 120 } : null), new P { DepartureAtr = 5 }, mir, null, null, null, 12);
			Check(r.Has("candidate-replaced") && st.Stage == _Ps14Setup.StageCandidate && st.Side == -side && Near(st.Level, Mir(4995, mir)), sd + " a newer candidate replaces an unconfirmed one");

			// Late ledge (after 14:30 ET) is counted.
			st = Warm(d0);
			r = FeedDay(st, test, j => j == 62 ? new double[] { 5004, 5000, 5000.5, 120 } : FlatB(j), new P(), mir);
			Check(r.BarOf("ledge") == 62 && st.DayLate == 1, sd + " a ledge formed after 14:30 ET is counted late");
		}

		// Warmup: fewer than 10 sessions in the pool.
		st = new _Ps14Setup();
		for (int s = 0; s < 5; s++) { int ss = s; FeedDay(st, d0.AddDays(s), j => new double[] { 5001, 4999, 5000, ss % 2 == 0 ? 90 : 110 }, new P()); }
		var w = FeedDay(st, d0.AddDays(5), Scenario(null), new P());
		Check(w.Has("warmup") && !w.Has("ledge"), "warmup: slot pool below 10 sessions -> no ledge");

		// ATR5 from RTH 5-minute bars only: overnight Globex bars with a huge range never enter it.
		st = Warm(d0);
		st.BeginDay(test, false);
		for (int m = 1; m <= 120; m++) st.OnBar(test.AddMinutes(m), 5100, 4900, 5000, 10, false, RS, VE, true);   // 00:01-02:00 ET Globex bars
		Check(Near(st.Atr5, 2), "ATR5 ignores overnight bars (" + st.Atr5 + ")");
		// First RTH bar's true range uses the 09:25 ET bar's close (4990 -> TR 11); missing -> high - low.
		st = Warm(d0);
		var a = FeedDay(st, test, j => FlatB(j), new P(), false, null, new double[] { 4991, 4989, 4990 }, null, 2);
		Check(Near(a.Atr[1], (11 + 13 * 2) / 14.0), "first RTH bar TR from the 09:25 ET bar's close (" + a.Atr[1] + ")");
		st = Warm(d0);
		a = FeedDay(st, test, j => FlatB(j), new P(), false, null, null, null, 2);
		Check(Near(a.Atr[1], 2), "first RTH bar TR = high - low when the 09:25 ET bar is missing");

		// Day reset clears the ledge (same session only) and the day's entry flag.
		st = Warm(d0);
		FeedDay(st, test, j => j == 10 ? new double[] { 5004, 5000, 5000.5, 120 } : j == 11 ? new double[] { 5001, 4999, 5000, 100 } : FlatB(j), new P(), false, null, null, null, 20);
		st.DayUsed = true;
		Check(st.Stage == _Ps14Setup.StageConfirmed, "ledge live before the day reset");
		st.BeginDay(test.AddDays(1), false);
		Check(st.Stage == _Ps14Setup.StageNone && !st.DayUsed && st.RthBars == 0, "day reset clears the ledge and the day's entry");
		// rollResetOn(1): ClearLedge reports whether a ledge was live.
		st = Warm(d0);
		FeedDay(st, test, j => j == 10 ? new double[] { 5004, 5000, 5000.5, 120 } : FlatB(j), new P(), false, null, null, null, 11);
		Check(st.ClearLedge() && !st.ClearLedge() && st.Stage == _Ps14Setup.StageNone, "ClearLedge (rollResetOn(1)) clears a live candidate once");
	}
}
