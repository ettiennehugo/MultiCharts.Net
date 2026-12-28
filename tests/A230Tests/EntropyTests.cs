using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Entropy samples, the 15-minute slope, the same-slot 90th percentile of earlier sessions, and ATR(14, 30m) (spec 36 sections 3, 4 step 3, G7).
static partial class Program
{
	static void Entropy()
	{
		// 30-minute window: bars with close time in (sample - 30, sample].
		DateTime s = D(3, 10, 30);
		Check(_A230Rules.InEntropyWindow(D(3, 10, 1), s) && _A230Rules.InEntropyWindow(D(3, 10, 30), s) && !_A230Rules.InEntropyWindow(D(3, 10, 0), s) && !_A230Rules.InEntropyWindow(D(3, 10, 31), s), "30-minute window holds the last 30 minutes of bars");

		var e = new _A230Entropy();
		double slope;
		Check(!e.Sample(575, 0.80, out slope), "first sample of the day at 09:35: no sample 15 minutes earlier, no slope");
		Check(!e.Sample(580, 0.82, out slope) && !e.Sample(585, 0.83, out slope), "09:40 / 09:45: no slope yet");
		Check(e.Sample(590, 0.90, out slope) && Near(slope, 0.10), "slope against the sample 15 minutes earlier (09:50 vs 09:35): " + slope);
		Check(e.Sample(595, 0.80, out slope) && Near(slope, -0.02), "09:55 vs 09:40 slope " + slope);

		// Same-slot history: 60 earlier sessions.
		int slot = 630;
		Check(double.IsNaN(e.P90(slot)), "no stored slopes: p90 NaN (warmup)");
		for (int i = 0; i < 59; i++) e.Store(slot, i * 0.001);
		Check(double.IsNaN(e.P90(slot)) && e.SlotCount(slot) == 59, "59 stored slopes: warmup for that slot");
		e.Store(slot, 59 * 0.001);
		// sorted 0..0.059, index (int)(0.9 x 59) = 53 -> 0.053
		Check(Near(e.P90(slot), 0.053), "p90 index (int)(0.9 x (count - 1)) of the sorted copy: " + e.P90(slot));
		double p90 = e.P90(slot);
		Check(_A230Entropy.Alert(0.054, p90, T(10, 30)), "slope above p90 at 10:30: alert");
		Check(!_A230Entropy.Alert(p90, p90, T(10, 30)), "slope equal to p90: no alert");
		Check(!_A230Entropy.Alert(0.054, p90, T(10, 25)), "alert before 10:30 ignored");
		Check(!_A230Entropy.Alert(0.054, double.NaN, T(11, 0)), "no alert in warmup");
		// Adding today's slope keeps the last 60 and the comparison used only earlier sessions.
		e.Store(slot, 1.0);
		Check(e.SlotCount(slot) == 60 && Near(e.P90(slot), 0.054), "history keeps the last 60 sessions; today's slope enters after the comparison: " + e.P90(slot));
		// Other slots are independent.
		Check(double.IsNaN(e.P90(635)), "same-slot percentile uses only that slot's history");
		e.ClearDay();
		Check(!e.TodayHas(590) && e.SlotCount(slot) == 60, "day reset clears today's samples, keeps the slot history");
		e.ClearAll();
		Check(e.SlotCount(slot) == 60 - 60, "StartCalc reset clears the slot history");

		// ATR(14, 30m).
		var a = new _A230Atr30();
		Check(double.IsNaN(a.Atr), "ATR30 warmup at start");
		Check(_A230Atr30.BucketEnd(D(3, 9, 31)) == D(3, 10, 0) && _A230Atr30.BucketEnd(D(3, 10, 0)) == D(3, 10, 0) && _A230Atr30.BucketEnd(D(3, 10, 1)) == D(3, 10, 30), "30-minute buckets 09:30-10:00, 10:00-10:30");
		// Session 1: 13 complete bars, ranges 2, close 100 each; session 2 first bar gaps up.
		int day = 3;
		for (int k = 0; k < 13; k++) Feed30(a, day, k, 101, 99, 100, End16);
		Check(a.Count == 13 && double.IsNaN(a.Atr), "ATR(14, 30m) warmup below 14 bars");
		a.EndSession();
		// First RTH 30-minute bar of the next session: high 106, low 104, prior close 100 -> TR 6 (overnight gap included).
		Feed30(a, day + 1, 0, 106, 104, 105, End16);
		Check(a.Count == 14 && Near(a.Atr, (13 * 2 + 6) / 14.0), "first RTH 30-minute true range uses the prior session's last RTH 30-minute close: " + a.Atr);

		// Early close 13:15: the 13:00-13:30 bucket is cut short and excluded.
		var b = new _A230Atr30();
		TimeSpan early = T(13, 15);
		for (int k = 0; k < 7; k++) Feed30(b, day, k, 101, 99, 100, early);   // 09:30 .. 13:00 = 7 bars
		Check(b.Count == 7, "early-close day: 7 complete 30-minute bars to 13:00 (" + b.Count + ")");
		for (int m = 1; m <= 15; m++) b.Add(D(day, 13, 0).AddMinutes(m), 110, 90, 100, early);
		b.EndSession();
		Check(b.Count == 7, "early-close truncated 30-minute bar excluded from ATR (" + b.Count + ")");

		// Roll splice: bars before the splice are dropped, the bar spanning it excluded.
		var c = new _A230Atr30();
		for (int k = 0; k < 5; k++) Feed30(c, day, k, 101, 99, 100, End16);
		c.OnSplice();
		Check(c.Count == 0, "roll splice drops earlier 30-minute bars");
		Feed30(c, day, 5, 101, 99, 100, End16);
		Check(c.Count == 0, "the 30-minute bar spanning the splice is excluded");
		Feed30(c, day, 6, 103, 101, 102, End16);
		Check(c.Count == 1, "bars after the splice bar count again (" + c.Count + ")");
	}

	/// <summary>Feeds the 30 one-minute RTH bars of bucket k (k = 0 is 09:30-10:00).</summary>
	static void Feed30(_A230Atr30 a, int day, int k, double high, double low, double close, TimeSpan end)
	{
		DateTime start = D(day, 9, 30).AddMinutes(30 * k);
		for (int m = 1; m <= 30; m++) a.Add(start.AddMinutes(m), high, low, close, end);
	}
}
