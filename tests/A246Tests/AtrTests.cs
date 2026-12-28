using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Spec 25 section 3: ATR5 (14 closed 5-minute true ranges, NaN in warm-up, I14 halt / missing-bar guard) and ATR30 (clock-aligned 30-minute bars from
// six contiguous closed 5-minute bars, previous 30-minute close only when it ends 30 minutes earlier, NaN until 15 such bars), and the 5-minute buffer.
static partial class Program
{
	sealed class B5 { public DateTime T; public double H, L, C; }

	/// <summary>5-minute bars oldest first from start (bar end times) every 5 minutes for n bars, close c, high c + 1, low c - 1.</summary>
	static List<B5> Seq(DateTime firstEnd, int n, double c)
	{
		var l = new List<B5>();
		for (int i = 0; i < n; i++) l.Add(new B5 { T = firstEnd.AddMinutes(5 * i), H = c + 1, L = c - 1, C = c });
		return l;
	}

	static int NewestFirst(List<B5> bars, out DateTime[] t, out double[] h, out double[] l, out double[] c)
	{
		int n = bars.Count; t = new DateTime[n]; h = new double[n]; l = new double[n]; c = new double[n];
		for (int k = 0; k < n; k++) { B5 b = bars[n - 1 - k]; t[k] = b.T; h[k] = b.H; l[k] = b.L; c[k] = b.C; }
		return n;
	}

	static double A5(List<B5> bars) { DateTime[] t; double[] h, l, c; int n = NewestFirst(bars, out t, out h, out l, out c); return _A246Rules.Atr5(t, h, l, c, n); }
	static double A30(List<B5> bars) { DateTime[] t; double[] h, l, c; int n = NewestFirst(bars, out t, out h, out l, out c); return _A246Rules.Atr30(t, h, l, c, n); }

	static void Atr()
	{
		var d0 = new DateTime(2024, 6, 3, 0, 0, 0);
		// ---- ATR5 ----
		Check(double.IsNaN(A5(Seq(d0.AddHours(9).AddMinutes(5), 14, 5000))), "ATR5: NaN with 14 closed bars (15 needed for 14 true ranges)");
		Check(Near(A5(Seq(d0.AddHours(9).AddMinutes(5), 15, 5000)), 2), "ATR5: 14 contiguous bars of range 2 -> 2 (simple mean)");
		var tr = Seq(d0.AddHours(9).AddMinutes(5), 15, 5000);
		tr[13].C = 4995;   // the bar before the newest closes 4995 -> newest TR = 5001 - 4995 = 6
		Check(Near(A5(tr), (6 + 13 * 2) / 14.0), "ATR5: a contiguous bar uses the previous close (TR 6 for the newest bar, previous close 4995)");
		// Halt: 16:20..17:00 at 5000, then 18:05..18:50 at 5010 (the 18:05 bar's previous bar ends 17:00, 65 minutes earlier).
		var halt = Seq(d0.AddHours(16).AddMinutes(20), 9, 5000); halt.AddRange(Seq(d0.AddHours(18).AddMinutes(5), 10, 5010));
		Check(Near(A5(halt), 2), "ATR5 halt guard (I14): the 18:05 ET bar after the 17:00-18:00 halt uses high - low, not the 5000 close (no 11-point TR)");
		var miss = Seq(d0.AddHours(9).AddMinutes(5), 20, 5000);
		for (int i = 10; i < 20; i++) { miss[i].C = 5010; miss[i].H = 5011; miss[i].L = 5009; }
		miss.RemoveAt(10);   // one missing 5-minute bar where the price jumps
		Check(Near(A5(miss), 2), "ATR5 missing-bar guard (I14): a bar whose previous bar is 10 minutes earlier uses high - low");

		// ---- ATR30 ----
		// 5-minute bars from 01:05 to 08:30 ET: 90 bars, 15 aligned 30-minute bars (01:30 .. 08:30).
		var s = Seq(d0.AddHours(1).AddMinutes(5), 90, 5000);
		Check(Near(A30(s), 2), "ATR30: 15 clock-aligned 30-minute bars of range 2 -> 2");
		Check(double.IsNaN(A30(Seq(d0.AddHours(1).AddMinutes(5), 89, 5000))), "ATR30: NaN with 14 complete aligned 30-minute bars (the oldest block is short a bar)");
		Check(double.IsNaN(A30(Seq(d0.AddHours(1).AddMinutes(5), 30, 5000))), "ATR30: NaN in warm-up (5 aligned bars)");
		var pc = Seq(d0.AddHours(1).AddMinutes(5), 90, 5000);
		for (int i = 84; i < 90; i++) { pc[i].C = 5010; pc[i].H = 5011; pc[i].L = 5009; }   // the newest 30-minute bar (08:05-08:30) trades 5009-5011
		Check(Near(A30(pc), (11 + 13 * 2) / 14.0), "ATR30: the previous 30-minute close (5000, ending 30 minutes earlier) is used: TR = 5011 - 5000 = 11");
		var hb = Seq(d0.AddHours(10).AddMinutes(5), 84, 5000); hb.AddRange(Seq(d0.AddHours(18).AddMinutes(5), 12, 5010));   // 10:05..17:00, then 18:05..19:00
		Check(Near(A30(hb), 2), "ATR30 halt guard (I14): the 18:30 ET bar after the halt has no 30-minute predecessor (17:00 ends 90 minutes earlier), so TR = high - low");
		var gapBlock = Seq(d0.AddHours(1).AddMinutes(5), 96, 5000);
		for (int i = 84; i < 90; i++) gapBlock[i].H = 5100;   // the 08:05-08:30 block would have a 101-point range ...
		gapBlock.RemoveAt(86);                                // ... but one of its six 5-minute bars is missing, so it is not a 30-minute bar
		Check(Near(A30(gapBlock), 2), "ATR30 missing-bar guard (I14): a 30-minute block with a missing 5-minute bar is not formed; the next bar's predecessor ends 60 minutes earlier (high - low)");
		var off = Seq(d0.AddHours(1).AddMinutes(7), 120, 5000);   // bars ending at :07, :12, ... never end at HH:00 / HH:30
		Check(double.IsNaN(A30(off)), "ATR30: only blocks ending at HH:00 or HH:30 count (clock-aligned)");

		// ---- the closed 5-minute buffer (ATR30 needs ~90 bars, deeper than MaxBarsBack 49) ----
		var buf = new _A246Bars5(4);
		Check(buf.Add(d0.AddMinutes(5), 2, 1, 1.5) && buf.Add(d0.AddMinutes(10), 3, 2, 2.5) && !buf.Add(d0.AddMinutes(10), 9, 9, 9) && !buf.Add(d0.AddMinutes(5), 9, 9, 9), "buffer: a bar not after the newest is ignored (recalc / catch-up idempotence)");
		buf.Add(d0.AddMinutes(15), 4, 3, 3.5); buf.Add(d0.AddMinutes(20), 5, 4, 4.5); buf.Add(d0.AddMinutes(25), 6, 5, 5.5);
		DateTime[] bt; double[] bh, bl, bc;
		int bn = buf.Read(out bt, out bh, out bl, out bc);
		Check(bn == 4 && bt[0] == d0.AddMinutes(25) && bt[3] == d0.AddMinutes(10) && Near(bc[0], 5.5) && Near(bh[3], 3) && buf.Newest == d0.AddMinutes(25), "buffer: capacity 4 keeps the newest 4, read newest first");
		buf.Clear();
		Check(buf.Count == 0 && buf.Newest == DateTime.MinValue && double.IsNaN(buf.Atr30()), "buffer: Clear empties it (resetRun) and ATR30 is NaN");
		var big = new _A246Bars5(600);
		foreach (B5 b in s) big.Add(b.T, b.H, b.L, b.C);
		Check(Near(big.Atr30(), 2), "buffer: ATR30 from the buffered 90 bars equals the direct computation");
	}
}
