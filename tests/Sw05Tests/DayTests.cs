using System;
using PowerLanguage.Function;

// _Sw05Avwap and _Sw05Day (spec 30 section 3 AVWAP, section 4 steps 1 and 7, Rev 1.1 G4a): the trading-day reset, one attempt per day, the daily
// RTH-open AVWAP and the trade-owned AVWAP copied on the fill (not reset at the next RTH open or at 18:00 ET), discarded when flat.
static partial class Program
{
	static void Day()
	{
		// The accumulator.
		var a = new _Sw05Avwap();
		Check(double.IsNaN(a.Value) && a.Bars == 0, "AVWAP: empty is NaN");
		a.Add(12, 6, 9, 100); a.Add(15, 9, 12, 300);   // p 9 x 100 + 12 x 300 = 4500 / 400
		Check(Near(a.Value, 11.25) && a.Bars == 2, "AVWAP: sum(p v) / sum(v) = 11.25 (" + a.Value + ")");
		a.Add(30, 30, 30, 0);   // zero volume counts once: (4500 + 30) / 401
		Check(Near(a.Value, 4530.0 / 401.0), "AVWAP: a zero-volume bar counts with volume 1");
		var b = new _Sw05Avwap(); b.CopyFrom(a);
		Check(Near(b.Value, a.Value) && b.Bars == a.Bars && Near(b.Spv, a.Spv) && Near(b.Sv, a.Sv), "AVWAP: CopyFrom copies the sums");
		a.Reset();
		Check(double.IsNaN(a.Value) && !double.IsNaN(b.Value), "AVWAP: Reset clears only that accumulator");

		DateTime mon = new DateTime(2024, 6, 3), tue = new DateTime(2024, 6, 4), wed = new DateTime(2024, 6, 5);
		// Day reset and one attempt per day (section 4 steps 1 and 7).
		var d = new _Sw05Day(); d.Reset();
		Check(d.Roll(mon) && !d.Roll(mon), "day: Roll is true once per trading day");
		Check(!d.Decided && !d.AttemptUsed, "day: a new day is undecided with its attempt unused");
		d.Decide(); d.Spend();
		Check(d.Decided && d.AttemptUsed, "day: decided and the attempt used (one attempt per day, both sides together)");
		Check(!d.Roll(mon) && d.AttemptUsed, "day: the same trading day keeps the attempt used");
		Check(d.Roll(tue) && !d.Decided && !d.AttemptUsed, "day: the 18:00 ET trading-day change clears the decision and the attempt");

		// The daily accumulator starts at the first RTH value bar, runs through the overnight bars, resets at the next session's first RTH value bar.
		var s = new _Sw05Day(); s.Reset(); s.Roll(mon);
		s.Bar(mon, false, 5000, 4990, 4995, 100, false);   // a Globex bar before any RTH bar: no accumulator yet
		Check(double.IsNaN(s.Daily.Value) && s.DailyDay == DateTime.MinValue, "daily AVWAP: Globex bars before the first RTH value bar are not accumulated");
		s.Bar(mon, true, 5012, 5006, 5009, 100, false);    // 09:31: p 5009
		s.Bar(mon, true, 5015, 5009, 5012, 300, false);    // p 5012
		Check(Near(s.Daily.Value, (5009 * 100.0 + 5012 * 300.0) / 400.0) && s.DailyDay == mon, "daily AVWAP: starts at the first RTH value bar (" + s.Daily.Value + ")");
		s.Bar(mon, false, 5020, 5014, 5017, 100, false);   // 16:30 ET: post-RTH bar, still Monday's accumulator
		Check(s.Daily.Bars == 3, "daily AVWAP: continues through the post-RTH bars");
		s.Roll(tue);
		s.Bar(tue, false, 5021, 5015, 5018, 100, false);   // 18:01 ET Tuesday's Globex: continues until Tuesday's RTH starts
		Check(s.Daily.Bars == 4 && s.DailyDay == mon, "daily AVWAP: not reset at 18:00 ET; continues through the overnight bars");
		s.Bar(tue, true, 5030, 5024, 5027, 100, false);    // Tuesday 09:31: reset, then this bar
		Check(s.Daily.Bars == 1 && Near(s.Daily.Value, 5027) && s.DailyDay == tue, "daily AVWAP: reset at the next session's first RTH value bar");

		foreach (int side in new[] { +1, -1 })
		{
			// Trade-owned AVWAP (Rev 1.1 G4a): copied from the daily sums on the fill bar (that bar included), then every later bar; never reset at the next
			// RTH open or 18:00; the trail is not tested on the fill bar; discarded when flat.
			double sg = side;
			var t = new _Sw05Day(); t.Reset(); t.Roll(mon);
			for (int i = 0; i < 60; i++) t.Bar(mon, true, 5010 + sg * 2, 5008 + sg * 2, 5009 + sg * 2, 100, false);   // 09:31-10:30, p 5009 +/- 2
			double dailyAt1030 = t.Daily.Value;
			Check(!t.TradeOpen && double.IsNaN(t.Trade.Value), S(side) + " trade AVWAP: none while flat");
			t.Bar(mon, true, 5012 + sg * 3, 5010 + sg * 3, 5011 + sg * 3, 100, true);   // 10:31 fill bar
			Check(t.TradeOpen && t.FillBar && t.Trade.Bars == 61 && Near(t.Trade.Spv, t.Daily.Spv) && Near(t.Trade.Sv, t.Daily.Sv), S(side) + " trade AVWAP: the daily sums (fill bar included) are copied on the fill");
			double av = t.Trade.Value;
			Check(!t.TrailHit(side, side > 0 ? av - 100 : av + 100), S(side) + " trail: not tested on the fill bar");
			t.Bar(mon, true, 5012 + sg * 3, 5010 + sg * 3, 5011 + sg * 3, 100, true);   // 10:32
			Check(!t.FillBar && t.Trade.Bars == 62, S(side) + " trade AVWAP: later bars are added");
			av = t.Trade.Value;
			Check(t.TrailHit(side, side > 0 ? av - 0.25 : av + 0.25) && !t.TrailHit(side, av) && !t.TrailHit(side, side > 0 ? av + 0.25 : av - 0.25), S(side) + " trail: a close strictly through the trade AVWAP exits; equality does not");
			Check(!t.TrailHit(-side, side > 0 ? av - 0.25 : av + 0.25), S(side) + " trail: the opposite side does not apply");
			for (int i = 0; i < 300; i++) t.Bar(mon, i < 328 - 62 ? true : false, 5013, 5011, 5012, 100, true);   // the rest of Monday
			t.Roll(tue);
			Check(t.SessionsHeld == 1, S(side) + " trade: the 18:00 ET change counts one session held");
			int before = t.Trade.Bars;
			double spvBefore = t.Trade.Spv;
			t.Bar(tue, false, 5013, 5011, 5012, 100, true);    // 18:01 Tuesday's Globex
			Check(t.Trade.Bars == before + 1 && t.Trade.Spv > spvBefore, S(side) + " trade AVWAP: not reset at 18:00 ET (overnight bars added)");
			t.Bar(tue, true, 5040, 5030, 5035, 100, true);     // Tuesday 09:31: the daily accumulator resets, the trade-owned does not
			Check(t.Daily.Bars == 1 && t.Trade.Bars == before + 2 && !Near(t.Trade.Value, t.Daily.Value), S(side) + " trade AVWAP: not reset at the next RTH open (the daily one is)");
			Check(Near(dailyAt1030, 5009 + sg * 2), S(side) + " daily AVWAP at 10:30 = the first-hour typical price");
			// A held position from the prior day: the decision state is per day, the trade state is untouched by Roll.
			Check(!t.Decided && !t.AttemptUsed && t.TradeOpen, S(side) + " held from the prior day: the new day is undecided, the trade stays open (the host logs position-open)");
			t.Bar(tue, true, 5040, 5030, 5035, 100, false);    // flat: discarded
			Check(!t.TradeOpen && double.IsNaN(t.Trade.Value) && t.Daily.Bars == 2, S(side) + " trade AVWAP: discarded when flat; the daily one continues");
			t.Bar(tue, true, 5040, 5030, 5035, 100, true);     // a new trade later seeds from the daily again
			Check(t.TradeOpen && t.FillBar && t.Trade.Bars == 3 && t.SessionsHeld == 0, S(side) + " trade AVWAP: a new fill seeds from the daily sums again; sessionsHeld restarts");
		}
		var r = new _Sw05Day(); r.Roll(wed); r.Decide(); r.Spend(); r.Bar(wed, true, 1, 1, 1, 1, true); r.Reset();
		Check(!r.Decided && !r.AttemptUsed && !r.TradeOpen && r.Day == DateTime.MinValue && double.IsNaN(r.Daily.Value) && double.IsNaN(r.Trade.Value), "day: Reset clears the run state");
	}
}
