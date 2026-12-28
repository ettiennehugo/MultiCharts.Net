using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// _A211Level and _A211Day (spec 35 sections 3, 4, 5a): the RTH VWAP accumulator and its latch, the 5-minute builder, the day open, acceptance,
// the HL and its invalidation, the trigger, the attempt, the day reset and the run reset. A small driver plays one RTH day of 1-minute bars.
static partial class Program
{
	/// <summary>Feeds one RTH value Data1 bar the way the host does (accumulator, then the 5-minute builder); returns Add5.</summary>
	static bool Feed(_A211Day d, int hh, int mm, double h, double l, double c, double v, int bar)
	{
		d.AddVwapBar(h, l, c, v, bar);
		return d.Add5(T(hh, mm), h, l, c);
	}

	/// <summary>Feed with the long-side (high, low) pair mirrored for the short: the bar's high / low are the max / min of the two prices.</summary>
	static bool FeedM(_A211Day d, int sd, int hh, int mm, double a, double b, double c, double v, int bar) { return Feed(d, hh, mm, Math.Max(a, b), Math.Min(a, b), c, v, bar); }

	static void Days()
	{
		// ---- section 3: the VWAP from RTH bars only and its latch at the RTH value end ----
		var day = new _A211Day();
		var d1 = new DateTime(2024, 6, 3);
		Check(day.Roll(d1) && !day.Roll(d1), "day roll: true on the change only");
		Check(double.IsNaN(day.Vwap) && day.FirstBar == -1, "empty accumulator: VWAP NaN, no first bar");
		Feed(day, 9, 31, 12, 9, 9, 100, 1000);      // typical 10, v 100
		Feed(day, 9, 32, 22, 19, 19, 300, 1001);    // typical 20, v 300
		Check(Near(day.Vwap, (10 * 100 + 20 * 300) / 400.0) && day.FirstBar == 1000, "VWAP = sum(p x v) / sum(v) over the RTH bars fed; first bar recorded (" + day.Vwap + ")");
		day.AddVwapBar(30, 30, 30, 0, 1002);
		Check(Near(day.SumV, 401) && day.FirstBar == 1000, "a zero-volume bar weighs 1; the first bar stays");
		var lv = new _A211Level();
		Check(!lv.Has && !lv.UsableOn(d1), "level empty at the start");
		Check(!lv.Latch(d1, double.NaN, 1000) && !lv.Has, "a day without RTH volume (NaN VWAP) does not latch");
		Check(lv.Latch(d1, 5000.5, 1000) && lv.Has && Near(lv.Pd, 5000.5) && lv.FirstBar == 1000 && lv.Day == d1, "latch stores pdVWAP, day and first bar");
		Check(!lv.UsableOn(d1) && lv.UsableOn(d1.AddDays(1)), "pdVWAP is usable from the next trading day, never on its own day");
		Check(lv.UsableOn(d1.AddDays(3)), "a holiday (no RTH day) keeps the last RTH day's pdVWAP");
		lv.Latch(d1.AddDays(1), 5010, 2000);
		Check(Near(lv.Pd, 5010) && lv.FirstBar == 2000, "the next RTH day's latch replaces it");
		lv.Clear();
		Check(!lv.Has && double.IsNaN(lv.Pd) && lv.FirstBar == -1, "StartCalc clear (run reset) empties the latch");

		// ---- the 5-minute builder ----
		var b = new _A211Day(); b.Roll(d1);
		Check(!Feed(b, 9, 31, 10, 9, 9.5, 1, 1) && !Feed(b, 9, 32, 11, 9.5, 10.5, 1, 2) && !Feed(b, 9, 33, 10.75, 8.5, 9, 1, 3) && !Feed(b, 9, 34, 10, 9, 9.75, 1, 4), "09:31-09:34: no 5-minute bar yet");
		Check(Feed(b, 9, 35, 10.5, 9.25, 10.25, 1, 5) && b.Has5 && Near(b.High5, 11) && Near(b.Low5, 8.5) && Near(b.Close5, 10.25) && double.IsNaN(b.PrevLow5), "09:35 completes the first 5-minute bar (H 11, L 8.5, C 10.25), no previous bar");
		for (int m = 36; m < 40; m++) Feed(b, 9, m, 12, 10, 11, 1, m);
		Check(Feed(b, 9, 40, 12.5, 10, 12, 1, 40) && Near(b.High5, 12.5) && Near(b.Low5, 10) && Near(b.PrevLow5, 8.5) && Near(b.PrevHigh5, 11), "09:40 completes the next bar; the previous bar is kept");

		foreach (int sd in new[] { +1, -1 }) DaySide(sd);

		// ---- day reset and run reset ----
		var r = new _A211Day(); r.Roll(d1);
		r.OpenSetup(+1, 5000, 4990, 5010, 4980, 5006, 4994, true);
		r.FifteenMinute(5001, 2); r.FifteenMinute(5002, 2);
		Feed(r, 10, 5, 5003, 5001, 5002, 1, 1);
		r.MarkRoll(); r.Spend(); r.UsedLogged = true;
		Check(r.Accepted && r.Used && r.RollSeen && r.Has5, "state set before the reset");
		Check(r.Roll(d1.AddDays(1)) && !r.Opened && r.Side == 0 && r.AcceptCount == 0 && !r.Accepted && !r.HlSet && !r.Used && !r.UsedLogged && !r.RollSeen && !r.Has5 && double.IsNaN(r.PrevLow5)
			&& r.SumV == 0 && r.FirstBar == -1 && double.IsNaN(r.Pd), "day reset clears acceptance, HL, the 5-minute builder, the attempt, the roll latch and the accumulator");
		r.OpenSetup(-1, 5000, 5010, 5020, 4990, 5006, 4994, true); r.Reset();
		Check(r.Day == DateTime.MinValue && !r.Opened && !r.Live, "StartCalc reset clears the day record");

		// ---- a day without a setup ----
		var none = new _A211Day(); none.Roll(d1);
		none.OpenNone(5000, 5000);
		Check(none.Opened && !none.Live && none.FifteenMinute(5001, 2) == EA211Step.None && none.Data1(6000) == EA211Step.None, "open-not-below day: nothing runs");
	}

	/// <summary>One RTH day for the long setup (+1) or the short mirror (-1): acceptance (non-consecutive reset, equality reset), HL, HL cancel, new HL, trigger, attempt.</summary>
	static void DaySide(int sd)
	{
		string n = S(sd);
		double pd = 5000;
		Func<double, double> P = x => pd + sd * x;   // a price x points beyond pdVWAP on the setup side
		var d = new _A211Day(); d.Roll(new DateTime(2024, 6, 4));
		d.OpenSetup(sd, pd, P(-10), 5030, 4970, 5020, 4980, true);
		Check(d.Live && d.Side == sd && Near(d.Open, P(-10)), n + " open on the far side: live setup");

		// Acceptance: beyond, at pdVWAP (reset), beyond, through (reset), beyond, beyond -> accepted at 2.
		Check(d.FifteenMinute(P(1), 2) == EA211Step.None && d.AcceptCount == 1, n + " first close beyond: count 1");
		Check(d.FifteenMinute(pd, 2) == EA211Step.None && d.AcceptCount == 0, n + " close equal to pdVWAP resets the count");
		Check(d.FifteenMinute(P(1), 2) == EA211Step.None && d.FifteenMinute(P(-1), 2) == EA211Step.None && d.AcceptCount == 0, n + " a non-consecutive close resets the count");
		// HL is not looked for before acceptance.
		FeedM(d, sd, 10, 1, P(3), P(1), P(2), 1, 1); FeedM(d, sd, 10, 5, P(3), P(1), P(2), 1, 2);
		FeedM(d, sd, 10, 6, P(4), P(2), P(3), 1, 3);
		Check(FeedM(d, sd, 10, 10, P(4), P(2), P(3), 1, 4) && d.FiveMinute() == EA211Step.None && !d.HlSet, n + " a higher low before acceptance is not an HL");
		Check(d.Data1(P(10)) == EA211Step.None, n + " no trigger without an HL");
		Check(d.FifteenMinute(P(1), 2) == EA211Step.None && d.FifteenMinute(P(2), 2) == EA211Step.Accepted && d.Accepted, n + " two consecutive closes beyond pdVWAP latch acceptance");
		Check(d.FifteenMinute(P(-5), 2) == EA211Step.None && d.Accepted, n + " acceptance stays latched for the day");

		// 5-minute bars after acceptance: the first bar is not an HL when its extreme is not beyond the previous one.
		FeedM(d, sd, 10, 11, P(5), P(1), P(3), 1, 5);
		Check(FeedM(d, sd, 10, 15, P(5), P(1.5), P(4), 1, 6) && d.FiveMinute() == EA211Step.None && !d.HlSet, n + " 5-minute bar not beyond the previous extreme: no HL");
		// sd>0: previous low = 5001 (P(1)); this bar low P(2.5) > P(1) and > pd -> HL.
		FeedM(d, sd, 10, 16, P(6), P(2.5), P(5), 1, 7);
		Check(FeedM(d, sd, 10, 20, P(6), P(2.5), P(5.5), 1, 8) && d.FiveMinute() == EA211Step.HlSet && d.HlSet, n + " the first higher low beyond pdVWAP after acceptance is the HL");
		double hlHigh = sd > 0 ? d.HlHigh : d.HlLow, hlLow = sd > 0 ? d.HlLow : d.HlHigh;
		Check(Near(hlHigh, P(6)) && Near(hlLow, P(2.5)), n + " HL bar extremes stored (" + d.HlLow + " / " + d.HlHigh + ")");
		Check(d.Data1(P(6)) == EA211Step.None, n + " close equal to the HL bar extreme: no trigger (strict)");
		// HL invalidation: a completed 5-minute close back through pdVWAP.
		FeedM(d, sd, 10, 21, P(5), P(-1), P(0), 1, 9);
		Check(FeedM(d, sd, 10, 25, P(5), P(-1), P(-0.5), 1, 10) && d.FiveMinute() == EA211Step.HlCancelled && !d.HlSet && d.Accepted, n + " a 5-minute close back through pdVWAP cancels the HL; acceptance stays");
		Check(d.Data1(P(10)) == EA211Step.None, n + " no trigger after the HL is cancelled");
		// A new HL may form: previous low P(-1) -> bar low P(1) > P(-1) and > pd.
		FeedM(d, sd, 10, 26, P(4), P(1), P(3), 1, 11);
		Check(FeedM(d, sd, 10, 30, P(4), P(1), P(3.5), 1, 12) && d.FiveMinute() == EA211Step.HlSet && Near(sd > 0 ? d.HlHigh : d.HlLow, P(4)), n + " a new HL forms while acceptance stays latched");
		Check(d.Data1(P(4.25)) == EA211Step.Trigger, n + " trigger: a 1-minute close beyond the HL bar extreme");
		Check(!d.Used, n + " the trigger itself does not use the attempt (the host decides: G11)");
		d.Spend();
		Check(d.Used && d.Data1(P(5)) == EA211Step.Trigger, n + " after the attempt is used the trigger is still reported (the host logs attempt-used once)");
		Check(d.FifteenMinute(P(3), 2) == EA211Step.None && d.FiveMinute() == EA211Step.None, n + " nothing else runs once the attempt is used");

		// AcceptBars Three.
		var t3 = new _A211Day(); t3.Roll(new DateTime(2024, 6, 5));
		t3.OpenSetup(sd, pd, P(-3), 5030, 4970, 5020, 4980, true);
		Check(t3.FifteenMinute(P(1), 3) == EA211Step.None && t3.FifteenMinute(P(1), 3) == EA211Step.None && t3.FifteenMinute(P(1), 3) == EA211Step.Accepted, n + " AcceptBars Three: accepted on the third consecutive close");
	}
}
