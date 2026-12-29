using System;
using PowerLanguage.Function;

// The handoff's first RTH 5-minute pullback (spec 47 section 4 steps 5-8, 5a), the filter interplay, the day reset and the Data1-built 5-minute bars.
static partial class Program
{
	/// <summary>Handoff + bars 24-27 (H 115, L 111, C 114): 7 AV2 values, AV2 rising, close above both, state UP: the filter holds.</summary>
	static _Av04Structure Ready(int side)
	{
		var st = Handoff(side);
		for (int i = 24; i <= 27; i++) Step(st, B(side, i, 115, 111, 114));
		return st;
	}

	/// <summary>A 5-minute bar given as long-space offsets from AV2 (the short side mirrors: high = AV2 - lowOffset, low = AV2 - highOffset).</summary>
	static void Five(_Av04Structure st, int side, double hiOff, double loOff, double cOff)
	{
		double av2 = st.For(side).Av2.Value;
		st.Events.Clear();
		if (side > 0) st.OnFive(av2 + hiOff, av2 + loOff, av2 + cOff);
		else st.OnFive(av2 - loOff, av2 - hiOff, av2 - cOff);
	}

	static void Pullback()
	{
		const double tick = 0.25;
		foreach (int side in new[] { 1, -1 })
		{
			string s = S(side) + " ";
			var st = Ready(side);
			_Av04Side d = st.For(side);
			double atr = st.Atr.Value, av2 = d.Av2.Value;
			Check(d.FilterOk && d.SetupLive && d.Av2Values.Count == 7 && !d.Testing, s + "filter holds with 7 AV2 values (slope over 6 x 60m), no new test");

			// Start: equality qualifies, one tick outside does not.
			Five(st, side, 0.15 * atr + 3, 0.15 * atr + tick, 0.15 * atr + 1);
			Check(!d.PbStarted, s + "a 5-minute bar one tick outside AV2 + 0.15 x ATR60 does not start the pullback");
			Five(st, side, 0.15 * atr + 3, 0.15 * atr, 0.15 * atr + 1);
			Check(d.PbStarted && Near(d.PbExtreme, side > 0 ? av2 + 0.15 * atr : av2 - 0.15 * atr) && Near(side > 0 ? d.RefHigh : d.RefLow, side > 0 ? av2 + 0.15 * atr + 3 : av2 - 0.15 * atr - 3) && Has(st, "pullback", side),
				s + "the first RTH 5-minute bar with " + (side > 0 ? "low == AV2 + 0.15" : "high == AV2 - 0.15") + " x ATR60 starts the pullback; it is the reference bar");
			// The reference bar moves on a new extreme; a tie takes the later bar; a higher low leaves it.
			Five(st, side, 2, 0, 1);
			Check(Near(side > 0 ? d.RefHigh : d.RefLow, side > 0 ? av2 + 2 : av2 - 2) && Near(d.PbExtreme, av2), s + "a new lower 5-minute low moves the reference bar");
			Five(st, side, 1.5, 0, 1);
			Check(Near(side > 0 ? d.RefHigh : d.RefLow, side > 0 ? av2 + 1.5 : av2 - 1.5), s + "a tie on the lowest 5-minute low takes the later bar");
			Five(st, side, 5, 0.5, 4);
			Check(Near(side > 0 ? d.RefHigh : d.RefLow, side > 0 ? av2 + 1.5 : av2 - 1.5), s + "a higher low does not move the reference bar");
			Check(_Av04Rules.Trigger(side, side > 0 ? av2 + 1.5 + tick : av2 - 1.5 - tick, d.RefHigh, d.RefLow) && !_Av04Rules.Trigger(side, side > 0 ? av2 + 1.5 : av2 - 1.5, d.RefHigh, d.RefLow), s + "trigger: the 1-minute close strictly beyond the reference bar");
			double stop = _Av04Rules.StructuralStop(side, d.PbExtreme, av2, atr, 0.25, tick);
			Check(Near(stop, side > 0 ? Math.Min(av2, av2 - 0.25 * atr) - tick : Math.Max(av2, av2 + 0.25 * atr) + tick), s + "stop: min(pullback low, AV2 - 0.25 x ATR60) - 1 tick from the live pullback");
			// Fail: a close equal to AV2 - 0.1 x ATR60 does not fail it; below does (attempt used).
			Five(st, side, 1, -0.5, -0.1 * atr);
			Check(d.PbStarted && d.SetupLive, s + "a 5-minute close equal to AV2 - 0.1 x ATR60 does not fail the pullback");
			Five(st, side, 1, -0.5, -0.1 * atr - tick);
			Check(!d.PbStarted && !d.SetupLive && Has(st, "pullback-failed", side), s + "a 5-minute close strictly below AV2 - 0.1 x ATR60 fails the pullback: attempt used");
			Five(st, side, 3, 0, 1);
			Check(!d.PbStarted, s + "one attempt per handoff: no second pullback after a failure");

			// The filter failing mid-pullback ends it (attempt used); before the pullback it keeps the setup.
			var mid = Ready(side);
			Five(mid, side, 3, 0, 1);
			Check(mid.For(side).PbStarted, s + "pullback started");
			Step(mid, B(side, 28, 112, 104, 105));
			Check(!mid.For(side).SetupLive && Has(mid, "filter-failed", side), s + "the filter failing mid-pullback ends it: filter-failed, attempt used");
			var pre = Ready(side);
			Step(pre, B(side, 28, 112, 104, 105));
			Check(pre.For(side).SetupLive && !pre.For(side).FilterOk && Has(pre, "filter-failed", side), s + "the filter failing before the pullback keeps the setup");
			Five(pre, side, 3, 0, 1);
			Check(!pre.For(side).PbStarted, s + "no pullback starts while the filter fails");

			// Day reset: a live pullback does not carry overnight (attempt used); a setup with no pullback is kept.
			var day = Ready(side);
			day.DayReset();
			Check(day.For(side).SetupLive, s + "day reset keeps a handoff whose pullback has not started");
			Five(day, side, 3, 0, 1);
			day.DayReset();
			Check(!day.For(side).SetupLive && !day.For(side).PbStarted, s + "day reset clears a live pullback (attempt used)");

			// A new AV2 opens a fresh attempt.
			var fresh = Ready(side);
			Five(fresh, side, 1, 0, -0.1 * fresh.Atr.Value - tick);
			Check(!fresh.For(side).SetupLive, s + "attempt used by a failed pullback");
			Step(fresh, B(side, 28, 115, 105, 112));
			Check(fresh.For(side).SetupLive && fresh.For(side).Av2Anchor == T(28), s + "a new handoff (AV2) opens a fresh attempt");
		}

		// Data1-built RTH 5-minute bars.
		var f = new _Av04Five();
		f.OnBar(9 * 60 + 26, 10, 9, 9.5, 570, 960);
		for (int m = 9 * 60 + 27; m <= 9 * 60 + 30; m++) f.OnBar(m, 10, 9, 9.5, 570, 960);
		Check(!f.Done, "5-minute: the 09:26-09:30 bucket is not an RTH bar (ET start before 09:30)");
		f.OnBar(9 * 60 + 31, 11, 10, 10.5, 570, 960);
		f.OnBar(9 * 60 + 32, 12, 9.5, 11, 570, 960);
		f.OnBar(9 * 60 + 33, 11, 10, 10.5, 570, 960);
		f.OnBar(9 * 60 + 34, 11, 10, 10.5, 570, 960);
		Check(!f.Done, "5-minute: not complete before the bucket's last Data1 bar");
		f.OnBar(9 * 60 + 35, 11.5, 10, 11.25, 570, 960);
		Check(f.Done && Near(f.High, 12) && Near(f.Low, 9.5) && Near(f.Close, 11.25) && f.EndMinute == 9 * 60 + 35, "5-minute: 09:31-09:35 completes on the 09:35 Data1 bar (OHLC from its Data1 bars)");
		f.OnBar(9 * 60 + 36, 11, 10, 10.5, 570, 960);
		f.OnBar(9 * 60 + 41, 11, 10, 10.5, 570, 960);
		Check(!f.Done, "5-minute: a bucket that never saw its end bar is not a bar");
		f.Reset();
		for (int m = 15 * 60 + 56; m <= 16 * 60 + 5; m++) f.OnBar(m, 11, 10, 10.5, 570, 960);
		Check(!f.Done, "5-minute: the 16:05 bucket is past the RTH value end");
	}
}
