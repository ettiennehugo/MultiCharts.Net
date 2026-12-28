using System;
using PowerLanguage.Function;

// Built bars (spec 42 sections 2, 3): complete RTH 5-minute bars, ATR5 from 24-hour 5-minute bars with the I14 gap rule, ATR(14, 30m) from RTH
// 30-minute bars with the overnight-gap first bar and early-close exclusion.
static partial class Program
{
	static void Feed5(_A227Five f, int day, int h, int m, double c, TimeSpan end, ref int done)
	{
		if (f.Add(D(day, h, m), c, end)) done++;
	}

	static void Bars()
	{
		// RTH 5-minute bars: complete when the end bar closes.
		var f = new _A227Five();
		int done = 0;
		for (int m = 31; m <= 35; m++) Feed5(f, 4, 9, m, 5000 + m, End16, ref done);
		Check(done == 1 && Near(f.Close, 5035), "5m: the 09:35 bar completes the first RTH 5-minute bar (" + done + ")");
		Check(!f.Add(D(4, 9, 30), 5000, End16), "5m: a bar stamped 09:30 is not an end bar of an RTH bucket");
		// Missing end bar: bucket not emitted.
		f = new _A227Five(); done = 0;
		f.Add(D(4, 9, 36), 1, End16);   // bucket ending 09:40
		bool r = f.Add(D(4, 9, 41), 2, End16);   // next bucket, previous never ended
		Check(!r && done == 0, "5m: a bucket whose end bar is missing is not emitted");
		// Early close 13:00: a bucket ending after the RTH value end is not counted.
		f = new _A227Five(); done = 0;
		TimeSpan early = T(13, 0);
		for (int m = 56; m <= 59; m++) if (f.Add(D(4, 12, m), 1, early)) done++;
		if (f.Add(D(4, 13, 0), 1, early)) done++;
		Check(done == 1, "5m: the bucket ending 13:00 on an early close is complete (" + done + ")");
		done = 0;
		for (int m = 1; m <= 5; m++) if (f.Add(D(4, 13, m), 1, early)) done++;
		Check(done == 0, "5m: a bucket ending after the early-close RTH end is not counted");

		// ATR5: 24-hour bars, contiguous TR uses previous close.
		var a = new _A227Atr5();
		Check(double.IsNaN(a.Atr), "ATR5: NaN in warm-up");
		// 15 completed 5-minute bars overnight starting 18:00.
		DateTime t = new DateTime(2024, 6, 3, 18, 1, 0);
		double px = 5000;
		for (int b = 0; b < 15; b++)
		{
			for (int k = 0; k < 5; k++)
			{
				a.Add(t, px + 1, px - 1, px);
				t = t.AddMinutes(1);
			}
			px += 3;
		}
		Check(a.Count == 14 && !double.IsNaN(a.Atr), "ATR5: 14 closed 24-hour 5-minute bars (overnight included) give a value (" + a.Count + ")");
		// Expected: first TR = high-low = 2; later TR = max(h, prevC) - min(l, prevC). prev close is previous bar close = px_prev.
		// Each bar: h = px+1, l = px-1, c = px, px increases 0.5. TR = (px+1) - (px_prev - 1) = px - px_prev + 2 = 2.5, except first 2.
		// Last 14 of 15: one first? first is index 0 TR 2, then 14 bars of 2.5 if 15 bars. Count keeps last 14, so all 2.5.
		Check(Near(a.Atr, 4), "ATR5: contiguous true ranges use the previous close (" + a.Atr + ")");

		// I14: a gap. After a completed bar ending 19:15, skip to 19:21 (bucket 19:25), so previous completed end is not 5 minutes earlier.
		var g = new _A227Atr5();
		t = new DateTime(2024, 6, 3, 18, 1, 0);
		for (int b = 0; b < 14; b++) for (int k = 0; k < 5; k++) { g.Add(t, 5001, 4999, 5000); t = t.AddMinutes(1); }
		Check(Near(g.Atr, 2), "ATR5: flat bars give ATR 2 (" + g.Atr + ")");
		// gap: jump 20 minutes
		t = t.AddMinutes(20);
		for (int k = 0; k < 5; k++) { g.Add(t, 5010, 5000, 5005); t = t.AddMinutes(1); }
		// new TR = high-low = 10 (gap rule), replaces oldest 2. Mean = (13*2 + 10)/14
		Check(Near(g.Atr, (13 * 2 + 10) / 14.0), "ATR5: I14 gap uses high - low of the bar (" + g.Atr + ")");

		// ATR(14, 30m).
		var m30 = new _A227Atr30();
		Check(double.IsNaN(m30.Atr) && double.IsNaN(m30.AtrAtPriorEnd), "ATR30: NaN in warm-up");
		// Two sessions of 13 RTH 30-minute bars = 26 bars. Session: 09:31..16:00.
		for (int s = 0; s < 2; s++)
		{
			int day = 3 + s;
			m30.EndSession();
			DateTime x = new DateTime(2024, 6, day, 9, 31, 0);
			DateTime end = new DateTime(2024, 6, day, 16, 0, 0);
			double basePx = 5000 + s * 20;   // overnight gap of 20 on session 2 if previous close 5000
			while (x <= end)
			{
				m30.Add(x, basePx + 1, basePx - 1, basePx, End16);
				x = x.AddMinutes(1);
			}
		}
		Check(m30.Count == 14 && !double.IsNaN(m30.Atr), "ATR30: 14 complete RTH 30-minute bars (" + m30.Count + ")");
		m30.EndSession();
		Check(Near(m30.AtrAtPriorEnd, m30.Atr), "ATR30: the snapshot at the new day is the value as of the prior session's last complete bar");

		// Early close excludes a bar cut short: RTH end 13:00, bucket ending 13:00 ok; nothing after.
		var e30 = new _A227Atr30();
		DateTime y = new DateTime(2024, 6, 3, 9, 31, 0);
		while (y <= new DateTime(2024, 6, 3, 13, 0, 0)) { e30.Add(y, 5001, 4999, 5000, T(13, 0)); y = y.AddMinutes(1); }
		Check(e30.Count == 7, "ATR30: early close 13:00 keeps the 7 buckets ending 10:00..13:00 (" + e30.Count + ")");
		// cut short: end 12:45, bucket ending 13:00 not complete
		var c30 = new _A227Atr30();
		y = new DateTime(2024, 6, 3, 9, 31, 0);
		while (y <= new DateTime(2024, 6, 3, 12, 45, 0)) { c30.Add(y, 5001, 4999, 5000, T(12, 45)); y = y.AddMinutes(1); }
		Check(c30.Count == 6, "ATR30: a 30-minute bar cut short by an early close is excluded (" + c30.Count + ")");

		// RTH test.
		Check(!_A227Rules.IsRthClose(T(9, 30), End16) && _A227Rules.IsRthClose(T(9, 31), End16) && _A227Rules.IsRthClose(T(16, 0), End16) && !_A227Rules.IsRthClose(T(16, 1), End16), "RTH: ET close strictly after 09:30 and at or before the RTH value end");
	}
}
