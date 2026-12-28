using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// _A232Day and _A232Atr (spec 37 sections 3, 4, 5a): the reference-edge acceptance on RTH 15-minute closes, resets, the 10:00 rule, the day reset,
// the attempt and the short mirror; ATR(14, 30m) from complete RTH 30-minute bars.
static partial class Program
{
	static readonly double[] Up = { 4995, 5014 }, Lo = { 4985, 5006 };

	/// <summary>One counted RTH 15-minute close, both sides, as the host does; returns the step of the given side.</summary>
	static EA232Step C15(_A232Day d, int side, int hh, int mm, double close)
	{
		EA232Step up = d.FifteenMinute(+1, T(hh, mm), close, Up, Lo);
		EA232Step dn = d.FifteenMinute(-1, T(hh, mm), close, Up, Lo);
		d.CloseFifteen(close);
		return side > 0 ? up : dn;
	}

	static _A232Day NewDay()
	{
		var d = new _A232Day();
		d.Roll(new DateTime(2024, 6, 4));
		return d;
	}

	static void Days()
	{
		foreach (int side in new[] { +1, -1 })
		{
			string n = S(side);
			// Mirror prices around 5000 for the short side: long upper edges 4995 / 5014, short lower edges 5005 / 4986 -> use Lo 4985 / 5006 mirrored? Use direct values.
			var d = NewDay();
			Func<double, double> m = x => side > 0 ? x : 10000 - x;
			double[] up = side > 0 ? Up : MirrorUp(), lo = side > 0 ? Lo : MirrorLo();
			// previous close 5000 (09:45), reference edge 5014 (long) / 4986 (short)
			Step(d, side, 9, 45, m(5000), up, lo);
			EA232Step s1 = Step(d, side, 10, 0, m(5015), up, lo);
			Check(s1 == EA232Step.Counting && d.Count(side) == 1 && Near(d.Edge(side), m(5014)), n + " first close beyond the reference edge frozen from the previous close (" + d.Edge(side) + "); the 10:00 ET close counts");
			EA232Step s2 = Step(d, side, 10, 15, m(5016), up, lo);
			Check(s2 == EA232Step.Signal && d.Count(side) == 2, n + " two consecutive closes beyond the edge: the second bar is the signal bar");
			EA232Step s3 = Step(d, side, 10, 30, m(5017), up, lo);
			Check(s3 == EA232Step.Signal && d.Count(side) == 3, n + " the run holding beyond the edge stays a signal while the attempt is kept");

			// close equal to the edge resets
			d = NewDay();
			Step(d, side, 9, 45, m(5000), up, lo);
			Step(d, side, 10, 0, m(5015), up, lo);
			EA232Step eq = Step(d, side, 10, 15, m(5014), up, lo);
			Check(eq == EA232Step.Reset && d.Count(side) == 0 && double.IsNaN(d.Edge(side)), n + " a close equal to the edge ends the run and clears the frozen edge");

			// non-consecutive reset, then a new run freezes a new reference from the previous close
			d = NewDay();
			Step(d, side, 9, 45, m(5000), up, lo);
			Step(d, side, 10, 0, m(5015), up, lo);
			Step(d, side, 10, 15, m(5010), up, lo);
			Check(d.Count(side) == 0, n + " non-consecutive: a close back inside resets the count");
			EA232Step n1 = Step(d, side, 10, 30, m(5015), up, lo);
			Check(n1 == EA232Step.Counting && Near(d.Edge(side), m(5014)), n + " a new run freezes the reference edge from the previous close (5010)");
			Check(Step(d, side, 10, 45, m(5015), up, lo) == EA232Step.Signal, n + " the new run signals on its second close");

			// before 10:00 not counted
			d = NewDay();
			Step(d, side, 9, 45, m(5000), up, lo);
			EA232Step b1 = Step(d, side, 9, 45, m(5012), up, lo);   // beyond the edge, but before 10:00
			Check(b1 == EA232Step.None && d.Count(side) == 0, n + " closes before 10:00 ET are not counted");
			Check(Step(d, side, 10, 0, m(5016), up, lo) == EA232Step.Counting, n + " the first counted close is the 10:00 close");

			// the reference edge follows the previous close: previous close 4996 -> reference 5014 still; previous 4990 -> 4995
			d = NewDay();
			Step(d, side, 9, 45, m(4990), up, lo);
			Step(d, side, 10, 0, m(4996), up, lo);
			Check(d.Count(side) == 1 && Near(d.Edge(side), m(4995)), n + " reference edge = the nearest edge beyond the previous close (4990 -> " + d.Edge(side) + ")");

			// no previous close: no run
			d = NewDay();
			Check(Step(d, side, 10, 0, m(5015), up, lo) == EA232Step.None && d.Count(side) == 0, n + " the first RTH 15-minute close of the day has no previous close: no run");

			// day reset and StartCalc reset
			d.Spend(); d.Fed = true;
			Check(d.Roll(new DateTime(2024, 6, 5)) && d.Count(side) == 0 && !d.HasPrev15 && !d.Used && !d.Fed && double.IsNaN(d.Edge(side)), n + " day reset clears the counts, frozen edges, previous close, attempt and fed flag");
			Check(!d.Roll(new DateTime(2024, 6, 5)), n + " the same day does not reset");
			d.Spend();
			Check(d.Used, n + " the attempt is used");
			d.Reset();
			Check(!d.Used && !d.HasPrev15, n + " StartCalc reset clears the day state");
		}

		// ---- ATR(14, 30m) ----
		var a = new _A232Atr();
		Check(double.IsNaN(a.Atr), "ATR NaN before any bar");
		DateTime t0 = new DateTime(2024, 6, 3, 10, 0, 0);
		// 14 complete 30-minute bars, each with range 4 (TR 4 after the first; first TR = high - low = 4)
		int done = 0;
		for (int bar = 0; bar < 14; bar++)
			for (int k = 1; k <= 30; k++)
			{
				DateTime t = t0.AddMinutes(bar * 30 + k);
				bool c30 = t.Minute % 30 == 0;
				if (a.Add(t.TimeOfDay, c30, 5002, 4998, 5000) && c30) done++;
			}
		Check(done == 14 && a.Bars == 14 && Near(a.Atr, 4), "ATR(14, 30m) = simple mean of the last 14 complete RTH 30-minute true ranges (" + a.Atr + ")");
		// 15th bar: range 18 -> mean of 13 x 4 and 18
		for (int k = 1; k <= 30; k++) { DateTime t = t0.AddMinutes(14 * 30 + k); a.Add(t.TimeOfDay, t.Minute % 30 == 0, 5010, 4992, 5000); }
		Check(Near(a.Atr, (13 * 4 + 18) / 14.0), "the oldest true range drops out (" + a.Atr + ")");
		// a gap: previous close 5000, bar high 5020 low 5016 -> TR 20
		for (int k = 1; k <= 30; k++) { DateTime t = t0.AddMinutes(15 * 30 + k); a.Add(t.TimeOfDay, t.Minute % 30 == 0, 5020, 5016, 5018); }
		Check(Near(a.Atr, (12 * 4 + 18 + 20) / 14.0), "true range uses the previous 30-minute close (" + a.Atr + ")");
		// an uncounted 30-minute boundary (e.g. overnight) is not added
		int before = a.Bars;
		a.Add(T(3, 0), false, 6000, 5000, 5500);
		Check(a.Bars == before, "a 30-minute bar that is not a counted RTH bar is not added");
		a.Clear();
		Check(double.IsNaN(a.Atr) && a.Bars == 0, "StartCalc reset clears the ATR");
		var a2 = new _A232Atr();
		for (int bar = 0; bar < 13; bar++) for (int k = 1; k <= 30; k++) { DateTime t = t0.AddMinutes(bar * 30 + k); a2.Add(t.TimeOfDay, t.Minute % 30 == 0, 5002, 4998, 5000); }
		Check(double.IsNaN(a2.Atr), "ATR NaN until 14 complete bars exist");
	}

	static double[] MirrorUp() { return new[] { 10000.0 - 4985, 10000 - 5006 }; }   // short lower edges mirrored become upper edges 5015 / 4994
	static double[] MirrorLo() { return new[] { 10000.0 - 4995, 10000 - 5014 }; }

	static EA232Step Step(_A232Day d, int side, int hh, int mm, double close, double[] up, double[] lo)
	{
		EA232Step r1 = d.FifteenMinute(+1, T(hh, mm), close, up, lo);
		EA232Step r2 = d.FifteenMinute(-1, T(hh, mm), close, up, lo);
		d.CloseFifteen(close);
		return side > 0 ? r1 : r2;
	}
}
