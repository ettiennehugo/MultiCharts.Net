using System;
using PowerLanguage.Function;

// Spec 28 sections 3 and 4 step 5: the TOD Volume z ring (capacity >= ApproachBars x 5 + 6, I3) and the volume-z window of the Data1 bars with
// close time in (close(bN) - 5 minutes, close(b1)].
static partial class Program
{
	static void Ring()
	{
		DateTime open = new DateTime(2024, 6, 3, 9, 30, 0);
		// ApproachBars 6: b0 closes 10:05, b1 10:00, b6 09:35; the window (09:30, 10:00] holds the 30 Data1 bars 09:31-10:00.
		var r = new _Ps16ZRing(_Ps16Rules.RingCapacity(6));
		for (int m = 1; m <= 36; m++) r.Push(open.AddMinutes(m), -0.1);   // through 10:06 (b0 adds 5, detection may lag 1)
		int bars, valid;
		double z = r.Window(open.AddMinutes(5) - _Ps16Rules.FiveMinutes, open.AddMinutes(30), out bars, out valid);   // bN = b6 closes 09:35, b1 10:00
		Check(r.Capacity == 36 && bars == 30 && valid == 30 && Near(z, -0.1), "ring 6: the window of 30 Data1 bars covered by b1..b6 (" + bars + "/" + valid + ")");
		Check(_Ps16Rules.Judge(1.0, 2.0, 0.7, valid, _Ps16Rules.ZWindowBars(6), z, 0) == null, "ring 6: 30 valid negative z values pass the volume filter");
		// The first Data1 bar of b6 (09:31) and the last of b1 (10:00) are in; 09:30 (the bar before b6) and 10:01 (b0's) are out.
		var e = new _Ps16ZRing(36);
		e.Push(open, 5); for (int m = 1; m <= 30; m++) e.Push(open.AddMinutes(m), -1); e.Push(open.AddMinutes(31), 5);
		z = e.Window(open, open.AddMinutes(30), out bars, out valid);
		Check(bars == 30 && valid == 30 && Near(z, -1), "ring: the window is (close(bN) - 5 min, close(b1)]: the bar before b6 and b0's bars are excluded");
		// One NaN in the 30 -> tod-warmup.
		var n = new _Ps16ZRing(36);
		for (int m = 1; m <= 36; m++) n.Push(open.AddMinutes(m), m == 12 ? double.NaN : -0.5);
		z = n.Window(open, open.AddMinutes(30), out bars, out valid);
		Check(bars == 30 && valid == 29 && _Ps16Rules.Judge(1.0, 2.0, 0.7, valid, 30, z, 0) == "tod-warmup", "ring: one NaN among the 30 values is tod-warmup (" + valid + " valid)");
		// A missing Data1 bar (29 bars) -> tod-warmup.
		var g = new _Ps16ZRing(36);
		for (int m = 1; m <= 36; m++) if (m != 20) g.Push(open.AddMinutes(m), -0.5);
		z = g.Window(open, open.AddMinutes(30), out bars, out valid);
		Check(bars == 29 && valid == 29 && _Ps16Rules.Judge(1.0, 2.0, 0.7, valid, 30, z, 0) == "tod-warmup", "ring: a missing Data1 bar leaves 29 values: tod-warmup");
		// zApp exactly 0 -> high-volume (strict).
		var q = new _Ps16ZRing(36);
		for (int m = 1; m <= 36; m++) q.Push(open.AddMinutes(m), m % 2 == 0 ? 1 : -1);
		z = q.Window(open, open.AddMinutes(30), out bars, out valid);
		Check(valid == 30 && Near(z, 0) && _Ps16Rules.Judge(1.0, 2.0, 0.7, valid, 30, z, 0) == "high-volume", "ring: a mean z of exactly 0 is high-volume (strict)");

		// ApproachBars 12 (I3): b0 closes at T, the window (T - 65, T - 5] holds 60 bars, and the ring has seen b0's 5 bars plus 1 lag bar since b1.
		DateTime t = new DateTime(2024, 6, 3, 11, 0, 0);
		var big = new _Ps16ZRing(_Ps16Rules.RingCapacity(12));
		for (int m = -100; m <= 1; m++) big.Push(t.AddMinutes(m), -0.2);
		z = big.Window(t.AddMinutes(-60) - _Ps16Rules.FiveMinutes, t.AddMinutes(-5), out bars, out valid);
		Check(big.Capacity == 66 && valid == 60 && big.Oldest == t.AddMinutes(-64), "ring 12: capacity 66 keeps the oldest approach value (" + valid + " valid, oldest " + big.Oldest.ToString("HH:mm") + ")");
		var small = new _Ps16ZRing(60);
		for (int m = -100; m <= 1; m++) small.Push(t.AddMinutes(m), -0.2);
		small.Window(t.AddMinutes(-65), t.AddMinutes(-5), out bars, out valid);
		Check(valid < 60, "ring 12: a 60-entry ring would already have overwritten the oldest approach values (" + valid + " valid)");
		r.Clear();
		Check(r.Count == 0 && r.Oldest == DateTime.MinValue && double.IsNaN(r.Window(open, open.AddMinutes(30), out bars, out valid)) && bars == 0, "ring: Clear empties the ring");
	}
}
