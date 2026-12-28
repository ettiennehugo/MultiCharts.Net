using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// The pure _Ps15Rules (spec 26 sections 3, 4, 5, 5a, 8): the level skip keys, ATR5 with the halt / missing-bar guards, the per-side width test,
// the opening block, the stop / target / cost floor, the no-target and stop-beyond-entry checks and the input validation.
static partial class Program
{
	static void Rules()
	{
		// Section 4 step 1 (I2): the composite needs CompositeSessions completed profiles, must exist and must not cross a roll splice; ATR5 > 0.
		Check(_Ps15Rules.LevelSkip(4, 5, true, false, 3.0) == "warmup", "level: 4 of 5 completed profiles is warmup (Composite() is not read)");
		Check(_Ps15Rules.LevelSkip(5, 5, true, false, 3.0) == null, "level: exactly 5 completed profiles gives a level");
		Check(_Ps15Rules.LevelSkip(6, 5, true, false, 3.0) == null, "level: more than 5 completed profiles gives a level");
		Check(_Ps15Rules.LevelSkip(5, 5, false, false, 3.0) == "no-composite", "level: a null composite is no-composite");
		Check(_Ps15Rules.LevelSkip(5, 5, true, true, 3.0) == "composite-crosses-roll", "level: a composite across a roll splice gives no level (composite-crosses-roll)");
		Check(_Ps15Rules.LevelSkip(5, 5, true, false, double.NaN) == "warmup", "level: ATR5 NaN (warm-up) is warmup");
		Check(_Ps15Rules.LevelSkip(5, 5, true, false, 0) == "warmup", "level: ATR5 0 is warmup");
		Check(_Ps15Rules.LevelSkip(4, 5, false, true, double.NaN) == "warmup", "level: the completed-profile count is tested first");

		// Section 3: ATR5 = simple mean of 14 closed 5-minute true ranges; NaN with fewer than 15 bars.
		int n = _Ps15Rules.AtrLength;
		Check(n == 14 && _Ps15Rules.SignalMinutes == 5, "ATR5: 14 true ranges of 5-minute bars");
		var t0 = new DateTime(2024, 6, 4, 9, 30, 0);
		DateTime[] tm; double[] hi, lo, cl;
		Series(n + 1, t0, out tm, out hi, out lo, out cl);
		// Every bar: high = c + 1, low = c - 1, closes rise by 0.5: TR = max(h, pc) - min(l, pc) = 2 (pc inside the bar).
		Check(Near(_Ps15Rules.Atr(tm, hi, lo, cl, n, 5), 2.0), "ATR5: the simple mean of 14 true ranges (" + _Ps15Rules.Atr(tm, hi, lo, cl, n, 5) + ")");
		DateTime[] tm2 = new DateTime[n]; Array.Copy(tm, tm2, n);
		Check(double.IsNaN(_Ps15Rules.Atr(tm2, hi, lo, cl, n, 5)), "ATR5: fewer than 15 closed bars is NaN (warm-up)");
		Check(double.IsNaN(_Ps15Rules.Atr(null, hi, lo, cl, n, 5)), "ATR5: no data is NaN");
		// A gap: bar k = 3's previous close is 10 points away. With a 5-minute spacing the gap counts; with a missing bar (10 minutes) it does not.
		Series(n + 1, t0, out tm, out hi, out lo, out cl);
		cl[4] = cl[3] - 10;   // bar 4 is the previous bar of bar 3 (index = bars ago)
		double withGap = _Ps15Rules.Atr(tm, hi, lo, cl, n, 5);
		Check(Near(withGap, (13 * 2.0 + 11.0) / n), "ATR5: a 10-point gap across exactly 5 minutes uses the previous close (TR 11; ATR " + withGap + ")");
		Check(Near(_Ps15Rules.TrueRange(hi[3], lo[3], cl[4], tm[3], tm[4], 5), hi[3] - cl[4]), "ATR5: TR = max(high, prev close) - min(low, prev close)");
		tm[4] = tm[3].AddMinutes(-10);   // a missing bar between bar 4 and bar 3
		Check(Near(_Ps15Rules.TrueRange(hi[3], lo[3], cl[4], tm[3], tm[4], 5), 2.0), "ATR5 (I14): a missing bar (10 minutes apart) uses high - low of bar k");
		// The 17:00-18:00 ET halt: the 18:05 ET bar after the 17:00 ET bar uses its high - low.
		Check(Near(_Ps15Rules.TrueRange(5010, 5008, 5000, new DateTime(2024, 6, 4, 18, 5, 0), new DateTime(2024, 6, 4, 17, 0, 0), 5), 2.0), "ATR5 (I14): the bar after the 17:00-18:00 ET halt uses high - low");
		Check(Near(_Ps15Rules.TrueRange(5010, 5008, 5000, new DateTime(2024, 6, 4, 18, 5, 0), new DateTime(2024, 6, 4, 18, 0, 0), 5), 10.0), "ATR5: consecutive bars use the previous close (gap of 10)");
		Check(Near(_Ps15Rules.TrueRange(5010, 5008, double.NaN, new DateTime(2024, 6, 4, 18, 5, 0), new DateTime(2024, 6, 4, 18, 0, 0), 5), 2.0), "ATR5: no previous close uses high - low");

		// Section 4 step 1 (I1): width >= mult x ATR5, exact equality accepted.
		Check(_Ps15Rules.Wide(5000, 5002, 0.5, 4.0), "width: exactly 0.5 x ATR5 is accepted");
		Check(!_Ps15Rules.Wide(5000, 5001.75, 0.5, 4.0), "width: 1 tick under 0.5 x ATR5 is rejected");
		Check(_Ps15Rules.Wide(5000, 5004, 1.0, 4.0) && !_Ps15Rules.Wide(5000, 5003.75, 1.0, 4.0), "width: the 1.0 sweep cell (exact accepted, narrower rejected)");
		Check(!_Ps15Rules.Wide(5000, 5010, 0.5, double.NaN) && !_Ps15Rules.Wide(5000, 5010, 0.5, 0), "width: no ATR5 gives no candidate");
		Check(Near(_Ps15Rules.Mid(5000, 5004), 5002), "midpoint = (low + high) / 2");

		// Section 4 step 4: the 09:30-09:45 opening block on the Data1 bar's ET close.
		Check(_Ps15Rules.OpeningBlocked(new TimeSpan(9, 44, 0)) && _Ps15Rules.OpeningBlocked(new TimeSpan(9, 35, 0)), "opening block: a Data1 bar before 09:45 ET is blocked");
		Check(!_Ps15Rules.OpeningBlocked(new TimeSpan(9, 45, 0)) && !_Ps15Rules.OpeningBlocked(new TimeSpan(10, 0, 0)), "opening block: the 09:45 ET bar and later are open (exact boundary)");

		foreach (int side in new[] { +1, -1 })
		{
			// LVN 5000-5010: long stop 4999.75 (near edge 5000 - 1 tick), target 5009.5 (far edge 5010 - 2 ticks); short stop 5010.25, target 5000.5.
			double stop = _Ps15Rules.EdgeStop(side, 5000, 5010, 1, Tick), tgt = _Ps15Rules.FarTarget(side, 5000, 5010, 2, Tick);
			Check(Near(stop, side > 0 ? 4999.75 : 5010.25), S(side) + " stop: back across the near edge -/+ 1 tick (" + stop + ")");
			Check(Near(tgt, side > 0 ? 5009.5 : 5000.5), S(side) + " target: the far edge -/+ 2 ticks (" + tgt + ")");
			Check(Near(_Ps15Rules.EdgeStop(side, 5000, 5010, 0, Tick), side > 0 ? 5000 : 5010) && Near(_Ps15Rules.FarTarget(side, 5000, 5010, 0, Tick), side > 0 ? 5010 : 5000), S(side) + " buffer / offset 0: stop at the near edge, target at the far edge");
			Check(Near(_Ps15Rules.EdgeStop(side, 5000, 5010, -3, Tick), side > 0 ? 5000 : 5010), S(side) + " a negative buffer acts as 0");
			// Entry at the midpoint side: long 5006 (stop distance 6.25 > 14-tick floor 3.5) is not widened; a narrow LVN is widened to the floor.
			double entry = side > 0 ? 5006 : 5004;
			Check(Near(_Ps15Rules.Widen(side, entry, stop, 14 * Tick), stop), S(side) + " cost floor: a stop wider than the floor is unchanged");
			double near = side > 0 ? 5004.5 : 5005.5;   // 1.5 points from the entry
			Check(Near(_Ps15Rules.Widen(side, entry, near, 14 * Tick), entry - side * 3.5), S(side) + " cost floor: a 1.5-point stop is widened to 14 ticks");
			Check(Near(_Ps15Rules.Widen(side, entry, near, 0), near), S(side) + " no cost row (floor 0): the stop is unchanged");
			Check(Near(_Ps15Rules.Widen(side, entry, entry - side * 3.5, 14 * Tick), entry - side * 3.5), S(side) + " cost floor: a stop exactly at the floor is unchanged");
			// no-target: the target must be at least 1 tick beyond the planned entry.
			Check(_Ps15Rules.TargetOk(side, entry, tgt, Tick), S(side) + " target well beyond the entry is ok");
			Check(_Ps15Rules.TargetOk(side, side > 0 ? 5009.25 : 5000.75, tgt, Tick), S(side) + " target exactly 1 tick beyond the entry is ok");
			Check(!_Ps15Rules.TargetOk(side, side > 0 ? 5009.5 : 5000.5, tgt, Tick), S(side) + " target at the entry is no-target");
			Check(!_Ps15Rules.TargetOk(side, side > 0 ? 5009.75 : 5000.25, tgt, Tick), S(side) + " target behind the entry is no-target");
			Check(!_Ps15Rules.TargetOk(side, entry, double.NaN, Tick), S(side) + " no target is no-target");
			// stop-beyond-entry: the stop must be at least 1 tick behind the planned entry.
			Check(_Ps15Rules.StopOk(side, entry, stop, Tick) && _Ps15Rules.StopOk(side, entry, entry - side * Tick, Tick), S(side) + " stop 1 tick or more behind the entry is ok");
			Check(!_Ps15Rules.StopOk(side, entry, entry, Tick) && !_Ps15Rules.StopOk(side, entry, entry + side * Tick, Tick) && !_Ps15Rules.StopOk(side, entry, double.NaN, Tick), S(side) + " stop at or beyond the entry is stop-beyond-entry");
		}

		// Input validation (section 8.1).
		Check(_Ps15Rules.InputProblems(5, 0.5, 0.5, 3, 3, 1, 1, 2, 2, 0).Count == 0, "inputs: the locked defaults are valid");
		Check(_Ps15Rules.InputProblems(2, 0.5, 0.5, 1, 1, 0, 0, 0, 0, 120).Count == 0 && _Ps15Rules.InputProblems(60, 1.0, 1.0, 12, 12, 5, 5, 8, 8, 0).Count == 0, "inputs: the range ends are valid");
		Check(_Ps15Rules.InputProblems(1, 0.5, 0.5, 3, 3, 1, 1, 2, 2, 0).Count == 1 && _Ps15Rules.InputProblems(61, 0.5, 0.5, 3, 3, 1, 1, 2, 2, 0).Count == 1, "inputs: CompositeSessions outside 2..60 is invalid");
		Check(_Ps15Rules.InputProblems(5, 0, 0.5, 3, 3, 1, 1, 2, 2, 0).Count == 1 && _Ps15Rules.InputProblems(5, 0.5, -1, 3, 3, 1, 1, 2, 2, 0).Count == 1 && _Ps15Rules.InputProblems(5, double.NaN, 0.5, 3, 3, 1, 1, 2, 2, 0).Count == 1, "inputs: LvnWidthAtr <= 0 or NaN is invalid");
		Check(_Ps15Rules.InputProblems(5, 0.5, 0.5, 0, 3, 1, 1, 2, 2, 0).Count == 1 && _Ps15Rules.InputProblems(5, 0.5, 0.5, 3, 13, 1, 1, 2, 2, 0).Count == 1, "inputs: MidBars outside 1..12 is invalid");
		Check(_Ps15Rules.InputProblems(5, 0.5, 0.5, 3, 3, -1, 1, 2, 2, 0).Count == 1 && _Ps15Rules.InputProblems(5, 0.5, 0.5, 3, 3, 1, 1, 2, -1, 0).Count == 1, "inputs: a negative stop buffer or target offset is invalid");
		Check(_Ps15Rules.InputProblems(5, 0.5, 0.5, 3, 3, 1, 1, 2, 2, -1).Count == 1 && _Ps15Rules.InputProblems(5, 0.5, 0.5, 3, 3, 1, 1, 2, 2, 121).Count == 1, "inputs: NewsExitMinutes outside 0..120 is invalid");
		Check(_Ps15Rules.Num(double.NaN) == "NaN" && _Ps15Rules.Num(5000.25) == "5000.25", "Num: invariant formatting");
	}

	/// <summary>n closed 5-minute bars, index = bars ago (0 newest): close 5000 + 0.5 x (n - 1 - k), high = close + 1, low = close - 1.</summary>
	static void Series(int count, DateTime newest, out DateTime[] t, out double[] h, out double[] l, out double[] c)
	{
		t = new DateTime[count]; h = new double[count]; l = new double[count]; c = new double[count];
		for (int k = 0; k < count; k++) { t[k] = newest.AddMinutes(-5 * k); c[k] = 5000 + 0.5 * (count - 1 - k); h[k] = c[k] + 1; l[k] = c[k] - 1; }
	}
}
