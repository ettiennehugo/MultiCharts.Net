using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// The accumulators (spec 12 sections 3, 4 step 1; I1-I4, R1, R2, B2, locked item 8): the RTH sVWAP (Ticks fallback), sTWAP through the decision
// bar, the daily reset of sVWAP / sTWAP only, the RTH-only ATR30 buckets carried across sessions, and one decision per session.
static partial class Program
{
	/// <summary>Feeds one minute bar through the strategy's real accumulate path.</summary>
	static void Feed(_A212Day d, A212Atr30 a, DateTime closeEt, double h, double l, double c, double v = 100, double t = 10)
	{
		_A212Rules.Accumulate(d, a, closeEt, h, l, c, v, t);
	}

	/// <summary>Feeds the RTH minutes (hh:mm close times) from..to with a flat bar (range 1 around mid), deciding at the first bar at or after decisionHhmm.</summary>
	static void FeedSession(_A212Day d, A212Atr30 a, int day, int fromMin, int toMin, double mid, int decisionHhmm = 1100)
	{
		for (int m = fromMin; m <= toMin; m++)
		{
			DateTime t = new DateTime(2024, 6, day, 0, 0, 0).AddMinutes(m);
			Feed(d, a, t, mid + 0.5, mid - 0.5, mid);
			if (!d.Decided && _A212Rules.DecideNow(t.TimeOfDay, decisionHhmm)) d.Decide();
		}
	}

	static void Days()
	{
		// Typical-price VWAP and the Ticks fallback (I3).
		var acc = new A212RthVwapAccumulator();
		acc.Add(11, 9, 10, 100, 5);   // tp 10, w 100
		acc.Add(14, 10, 12, 300, 5);  // tp 12, w 300
		Check(Near(acc.Vwap, (10 * 100 + 12 * 300) / 400.0) && acc.Count == 2, "sVWAP = sum(typical x volume) / sum(volume) (" + acc.Vwap + ")");
		var z = new A212RthVwapAccumulator();
		z.Add(11, 9, 10, 0, 4); z.Add(14, 10, 12, -1, 12);
		Check(Near(z.Vwap, (10 * 4 + 12 * 12) / 16.0), "Volume <= 0 weighs by Ticks (F-VWAP fallback), so sVWAP is not NaN on a zero-volume feed (" + z.Vwap + ")");
		var e = new A212RthVwapAccumulator();
		e.Add(11, 9, 10, 0, 0);
		Check(double.IsNaN(e.Vwap) && e.Count == 1, "no volume and no ticks: sVWAP NaN (no weight)");
		acc.Reset();
		Check(double.IsNaN(acc.Vwap) && acc.Count == 0, "accumulator reset");

		// Window excludes the bar stamped 09:30 (I2) and overnight bars; sTWAP mean.
		var d = new _A212Day(); var a = new A212Atr30(14);
		d.Roll(At(3, 0, 0));
		Feed(d, a, At(3, 9, 30), 101, 99, 100);   // 09:29-09:30: outside
		Feed(d, a, At(3, 3, 0), 201, 199, 200);   // overnight: outside
		Check(d.TwapN == 0 && d.Vwap.Count == 0 && a.Count == 0, "the bar stamped 09:30 and overnight bars feed neither sVWAP, sTWAP nor ATR30");
		Feed(d, a, At(3, 9, 31), 5001, 4999, 5000);
		Feed(d, a, At(3, 9, 32), 5003, 5001, 5002);
		Feed(d, a, At(3, 9, 33), 5005, 5003, 5004);
		Check(d.TwapN == 3 && Near(d.Twap, 5002), "sTWAP = equal-weight mean of the 1-minute closes (" + d.Twap + ")");

		// sTWAP stops at the decision bar while sVWAP keeps updating through 16:00 ET (R1).
		var d2 = new _A212Day(); var a2 = new A212Atr30(14);
		d2.Roll(At(4, 0, 0));
		FeedSession(d2, a2, 4, 9 * 60 + 31, 11 * 60, 5000);
		double twAt = d2.Twap, vwAt = d2.Vwap.Vwap; int nAt = d2.TwapN;
		Check(d2.Decided && nAt == 90, "decision at 11:00: sTWAP holds the 90 bars 09:31-11:00 (" + nAt + ")");
		for (int m = 11 * 60 + 1; m <= 16 * 60 + 5; m++) Feed(d2, a2, new DateTime(2024, 6, 4, 0, 0, 0).AddMinutes(m), 5021, 5019, 5020, 400);
		Check(d2.TwapN == nAt && Near(d2.Twap, twAt), "sTWAP stops at the decision bar (" + d2.Twap + ")");
		Check(d2.Vwap.Vwap > vwAt + 1 && d2.Vwap.Count == 390, "sVWAP keeps accumulating through 16:00 ET, so the VWAP-cross exit sees a changed sVWAP after 11:00 (" + d2.Vwap.Vwap + ", bars " + d2.Vwap.Count + ")");

		// Missing 11:00 bar (R2): the decision bar is 11:02, and sTWAP / the decision sVWAP run through 11:02.
		var d3 = new _A212Day(); var a3 = new A212Atr30(14);
		d3.Roll(At(5, 0, 0));
		for (int m = 9 * 60 + 31; m <= 10 * 60 + 59; m++) Feed(d3, a3, new DateTime(2024, 6, 5, 0, 0, 0).AddMinutes(m), 5001, 4999, 5000);
		Check(!_A212Rules.DecideNow(Et(10, 59), 1100), "no decision at 10:59");
		Feed(d3, a3, At(5, 11, 2), 5013, 5011, 5012, 100);
		Check(_A212Rules.DecideNow(Et(11, 2), 1100) && !d3.Decided, "missing 11:00 / 11:01 bars: 11:02 is the decision bar");
		d3.Decide();
		Check(d3.TwapN == 90 && Near(d3.Twap, (89 * 5000 + 5012) / 90.0) && d3.Vwap.Count == 90, "R2: sTWAP and the decision sVWAP include the 11:02 decision bar (" + d3.Twap + ")");

		// Daily reset of sVWAP / sTWAP only; ATR30 carried across sessions (B2) -> warm by 11:00 on the second session, not the first.
		var day = new _A212Day(); var atr = new A212Atr30(14);
		day.Roll(At(3, 0, 0));
		FeedSession(day, atr, 3, 9 * 60 + 31, 11 * 60, 5000);
		string wd;
		Check(atr.Count == 3 && !_A212Rules.Warm(atr.Count, 14, atr.Atr, day.TwapN, day.Vwap.Vwap, out wd), "first session at 11:00: 3 RTH buckets, warmup (a daily ATR reset could never warm by 11:00)");
		FeedSession(day, atr, 3, 11 * 60 + 1, 16 * 60, 5000);
		Check(atr.Count == 13, "a full RTH session completes 13 buckets (" + atr.Count + ")");
		for (int m = 16 * 60 + 1; m < 24 * 60; m++) Feed(day, atr, new DateTime(2024, 6, 3, 0, 0, 0).AddMinutes(m), 5101, 5099, 5100);
		Check(atr.Count == 13, "RTH-only (locked item 8): evening Globex bars add no bucket (" + atr.Count + ")");
		Check(day.Roll(At(4, 0, 0)) && day.TwapN == 0 && day.Vwap.Count == 0 && !day.Decided && double.IsNaN(day.Twap), "new trading day: sVWAP, sTWAP and the decision reset");
		Check(!day.Roll(At(4, 0, 0)), "same trading day: no reset");
		Check(atr.Count == 13 && atr.Atr > 0, "ATR30 buckets are carried across the day change (B2)");
		FeedSession(day, atr, 4, 9 * 60 + 31, 11 * 60, 5000);
		Check(atr.Count == 16 && _A212Rules.Warm(atr.Count, 14, atr.Atr, day.TwapN, day.Vwap.Vwap, out wd), "second session at 11:00: 16 buckets, warm (" + atr.Count + ")");

		// Bucket edges and Wilder ATR30 with known ranges: (09:30, 10:00] range 4, (10:00, 10:30] range 2 with a gap.
		var b = new A212Atr30(14);
		bool done = false;
		for (int m = 9 * 60 + 31; m <= 10 * 60; m++) done |= b.Add(new DateTime(2024, 6, 3, 0, 0, 0).AddMinutes(m), m == 9 * 60 + 40 ? 5004 : 5001, m == 9 * 60 + 50 ? 5000 : 5001, 5002);
		Check(done && b.Count == 1 && Near(b.Atr, 4) && Near(b.PrevClose, 5002), "bucket (09:30, 10:00] completes on the bar stamped 10:00; first ATR30 = its TR 4 (" + b.Atr + ")");
		done = false;
		for (int m = 10 * 60 + 1; m <= 10 * 60 + 29; m++) done |= b.Add(new DateTime(2024, 6, 3, 0, 0, 0).AddMinutes(m), 5009, 5007, 5008);
		Check(!done && b.Count == 1, "the bucket is still open on 10:29");
		done = b.Add(At(3, 10, 30), 5009, 5007, 5008);
		Check(done && b.Count == 2 && Near(b.LastTr, 7) && Near(b.Atr, (4 * 13 + 7) / 14.0), "bucket (10:00, 10:30]: TR = max(2, |5009 - 5002|) = 7; Wilder (4 x 13 + 7) / 14 (" + b.Atr + ")");
		// A missing bucket-ending bar: the open bucket completes when the next bucket's first bar arrives.
		b.Add(At(3, 10, 45), 5010, 5008, 5009);
		done = b.Add(At(3, 11, 5), 5012, 5010, 5011);
		Check(done && b.Count == 3, "a bucket without its :00 / :30 bar completes when the next bucket's first bar arrives");
		var l1 = new A212Atr30(1);
		l1.Add(At(3, 10, 0), 10, 8, 9); l1.Add(At(3, 10, 30), 13, 12, 12.5);
		Check(Near(l1.Atr, 4) && l1.Length == 1, "AtrLength 1: ATR30 = the last TR (" + l1.Atr + ")");
		b.Clear(14);
		Check(b.Count == 0 && double.IsNaN(b.Atr) && double.IsNaN(b.PrevClose), "Clear (StartCalc only) resets the buckets");

		// One decision per session.
		var one = new _A212Day();
		one.Roll(At(3, 0, 0));
		one.Decide();
		Check(one.Decided, "the day is decided on the decision bar (traded or not)");
		Feed(one, new A212Atr30(14), At(3, 11, 10), 5001, 4999, 5000);
		Check(one.Decided && one.TwapN == 0 && one.Vwap.Count == 1, "after the decision: sVWAP still updates, sTWAP does not");
		one.Roll(At(4, 0, 0));
		Check(!one.Decided, "the next session gets its own decision");
	}
}
