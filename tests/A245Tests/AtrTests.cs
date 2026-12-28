using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Spec 24 section 3 (B2, I14): ATR15 and ATR30 from closed 15-minute bars, NaN in warm-up, (HH:15, HH:30) / (HH:45, HH+1:00) pairs, missing-bar and halt guards; the closed-bar ring.
static partial class Program
{
	/// <summary>n contiguous 15-minute bars ending at lastEnd, newest first, each with range 'range' and a close stepping by 'step'.</summary>
	static List<A245Bar> Run15(DateTime lastEnd, int n, double range, double step)
	{
		var res = new List<A245Bar>();
		for (int k = 0; k < n; k++)
		{
			double c = 5000 + (n - k) * step;
			res.Add(new A245Bar(lastEnd.AddMinutes(-15 * k), c + range / 2, c - range / 2, c));
		}
		return res;
	}

	static void Atr()
	{
		DateTime end = new DateTime(2024, 6, 3, 14, 0, 0);
		// ATR15: 14 true ranges need 15 bars.
		Check(double.IsNaN(_A245Rules.Atr15(Run15(end, 14, 2, 0))) && Near(_A245Rules.Atr15(Run15(end, 15, 2, 0)), 2), "ATR15: NaN with 14 bars (warm-up), the mean of 14 TRs with 15");
		// Gaps: a close step of 3 with range 2 gives TR = 2/2 + 3 + ... = max(h, pc) - min(l, pc) = 4.
		Check(Near(_A245Rules.Atr15(Run15(end, 20, 2, 3)), 4), "ATR15: the previous close widens the true range (simple mean, not Wilder)");
		// Contiguity: a missing 15-minute bar makes that TR high - low.
		List<A245Bar> gap = Run15(end, 20, 2, 3);
		gap.RemoveAt(5);
		double expected = (13 * 4 + 2) / 14.0;
		Check(Near(_A245Rules.Atr15(gap), expected), "ATR15: across a missing bar the TR is high - low (" + _A245Rules.Atr15(gap) + ")");
		Check(Near(_A245Rules.TrueRange(new A245Bar(end, 10, 8, 9), new A245Bar(end.AddMinutes(-15), 7, 5, 6), 15), 4) && Near(_A245Rules.TrueRange(new A245Bar(end, 10, 8, 9), new A245Bar(end.AddMinutes(-30), 7, 5, 6), 15), 2), "TR: previous close only when the previous bar ends exactly 15 minutes earlier");

		// ATR30 pairs: bars ending 14:00 and 13:45 form the 13:30-14:00 bar; 13:30 and 13:15 the 13:00-13:30 bar; a bar ending :15 or :45 never closes a pair.
		List<A245Bar> b = Run15(end, 6, 2, 1);   // 14:00, 13:45, 13:30, 13:15, 13:00, 12:45
		List<A245Bar> t = _A245Rules.ThirtyMinuteBars(b, 10);
		Check(t.Count == 3 && t[0].End == end && t[1].End == end.AddMinutes(-30) && t[2].End == end.AddMinutes(-60), "ATR30: (HH:45, HH+1:00) and (HH:15, HH:30) pairs, clock-aligned");
		Check(Near(t[0].High, Math.Max(b[0].High, b[1].High)) && Near(t[0].Low, Math.Min(b[0].Low, b[1].Low)) && Near(t[0].Close, b[0].Close), "ATR30: the 30-minute bar is the max high / min low of the pair, the close of the later bar");
		// Misaligned start (newest bar ends 13:45): the walk skips it and starts at 13:30.
		List<A245Bar> mis = Run15(end.AddMinutes(-15), 5, 2, 1);
		List<A245Bar> tm = _A245Rules.ThirtyMinuteBars(mis, 10);
		Check(tm.Count == 2 && tm[0].End == end.AddMinutes(-30), "ATR30: a newest bar ending :45 does not close a pair (the walk continues to 13:30)");
		// A pair with a missing bar is skipped (13:45 missing: 14:00 has no partner; 13:30 / 13:15 still pair).
		List<A245Bar> miss = Run15(end, 6, 2, 1); miss.RemoveAt(1);
		List<A245Bar> tx = _A245Rules.ThirtyMinuteBars(miss, 10);
		Check(tx.Count == 2 && tx[0].End == end.AddMinutes(-30), "ATR30: a pair with a missing bar is skipped and the walk continues");
		// Warm-up: 15 thirty-minute bars (30 contiguous 15-minute bars) needed.
		Check(double.IsNaN(_A245Rules.Atr30(Run15(end, 29, 2, 0))) && Near(_A245Rules.Atr30(Run15(end, 30, 2, 0)), 2), "ATR30: NaN until 15 thirty-minute bars exist, then the simple mean");
		Check(Near(_A245Rules.Atr30(Run15(end, 40, 2, 1)), 3), "ATR30: each 30-minute TR spans two 1-point steps plus the 2-point range (3)");
		// Halt (17:00-18:00 ET): the bar ending 18:30 follows the bar ending 17:00, so its TR is high - low of the bar itself.
		DateTime e1830 = new DateTime(2024, 6, 3, 18, 30, 0);
		var halt = new List<A245Bar>();
		halt.AddRange(Run15(e1830, 2, 2, 0));                       // 18:30, 18:15 (around 5000)
		foreach (A245Bar x in Run15(new DateTime(2024, 6, 3, 17, 0, 0), 30, 2, 0)) halt.Add(new A245Bar(x.End, x.High + 20, x.Low + 20, x.Close + 20));   // 17:00 back, 20 points higher
		List<A245Bar> th = _A245Rules.ThirtyMinuteBars(halt, 15);
		Check(th[0].End == e1830 && th[1].End == new DateTime(2024, 6, 3, 17, 0, 0) && Near(_A245Rules.TrueRange(th[0], th[1], 30), th[0].High - th[0].Low), "ATR30 halt: the 18:30 bar after the 17:00 bar uses high - low, not the 20-point gap");
		Check(Near(_A245Rules.Atr30(halt), 2), "ATR30 halt: the overnight gap across the halt does not enter ATR30 (" + _A245Rules.Atr30(halt) + ")");

		// The closed-bar ring: newest first, newer bars only, bounded.
		var ring = new A245BarRing();
		Check(ring.Push(new A245Bar(end.AddMinutes(-15), 1, 0, 0.5)) && ring.Push(new A245Bar(end, 1, 0, 0.5)) && !ring.Push(new A245Bar(end, 1, 0, 0.5)) && !ring.Push(new A245Bar(end.AddMinutes(-30), 1, 0, 0.5)), "ring: only bars newer than the newest are added");
		Check(ring.Items.Count == 2 && ring.Items[0].End == end, "ring: newest first");
		for (int k = 1; k <= 100; k++) ring.Push(new A245Bar(end.AddMinutes(15 * k), 1, 0, 0.5));
		Check(ring.Items.Count == A245BarRing.Capacity && ring.Items[0].End == end.AddMinutes(1500), "ring: bounded at " + A245BarRing.Capacity + " bars (enough for 15 thirty-minute bars)");
	}
}
