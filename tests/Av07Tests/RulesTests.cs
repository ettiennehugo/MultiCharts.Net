using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Pure _Av07Rules checks (spec 44 sections 3, 4, 5, 5a, 8).
static partial class Program
{
	static void Rules()
	{
		const double tick = 0.25;
		// Slot key and buckets (section 3): bars ending 09:31-09:35 form the bucket that closes 09:35.
		Check(_Av07Rules.BucketEndMinute(9 * 60 + 31) == 9 * 60 + 35 && _Av07Rules.BucketEndMinute(9 * 60 + 35) == 9 * 60 + 35 && _Av07Rules.BucketEndMinute(9 * 60 + 36) == 9 * 60 + 40, "bucket: 09:31-09:35 -> 09:35, 09:36 -> 09:40");
		Check(_Av07Rules.BucketEndMinute(9 * 60 + 30) == 9 * 60 + 30, "bucket: the 09:30 bar ends the 09:30 bucket (not an RTH value bar)");
		Check(_Av07Rules.SlotKey(9 * 60 + 35) == 935 && _Av07Rules.SlotKey(16 * 60) == 1600, "slot key: ET close HHmm (09:35 ... 16:00)");
		// M-TOD bucket offset documented: M-TOD buckets hold bars ending :x0-:x4 (09:30-09:34), one minute off the clock bar ending :x5 (09:31-09:35).
		int todBucket0934 = (18 * 60 + 9 * 60 + 34) / 5, todBucket0935 = (18 * 60 + 9 * 60 + 35) / 5;
		Check(todBucket0934 != todBucket0935 && _Av07Rules.BucketEndMinute(9 * 60 + 34) == _Av07Rules.BucketEndMinute(9 * 60 + 35), "M-TOD offset: 09:34 and 09:35 share the clock bucket 09:35 but not the M-TOD bucket");

		// RTH 5-minute bar: start >= 09:30 and close <= value end.
		Check(_Av07Rules.RthFiveBar(9 * 60 + 35, 570, 960) && !_Av07Rules.RthFiveBar(9 * 60 + 30, 570, 960), "RTH 5-minute bar: 09:35 counts, 09:30 does not");
		Check(_Av07Rules.RthFiveBar(960, 570, 960) && !_Av07Rules.RthFiveBar(965, 570, 960), "RTH 5-minute bar: 16:00 counts, 16:05 does not");
		Check(_Av07Rules.RthFiveBar(13 * 60, 570, 13 * 60) && !_Av07Rules.RthFiveBar(13 * 60 + 5, 570, 13 * 60 + 0), "early close 13:00: the 13:00 bar counts, 13:05 does not");

		// Population sigma z.
		var pool = new List<double> { 90, 110, 90, 110, 90, 110, 90, 110, 90, 110 };
		Check(Near(_Av07Rules.Z(130, pool), 3.0), "z: population sigma (sd 10) gives z 3 for 130");
		Check(double.IsNaN(_Av07Rules.Z(130, pool.GetRange(0, 9))), "z: fewer than 10 pool values -> NaN (warmup)");
		Check(double.IsNaN(_Av07Rules.Z(130, new List<double> { 100, 100, 100, 100, 100, 100, 100, 100, 100, 100 })), "z: sigma = 0 -> NaN (no climax)");
		Check(_Av07Rules.ClimaxZ(3.0, 3.0) && !_Av07Rules.ClimaxZ(2.999, 3.0) && !_Av07Rules.ClimaxZ(double.NaN, 3.0), "climax: z == ClimaxZ qualifies; NaN never");

		// delta and ATR5.
		Check(Near(_Av07Rules.Delta(2, tick, 0.10, 4.0), 0.5) && Near(_Av07Rules.Delta(2, tick, 0.10, 10.0), 1.0), "delta = max(2 ticks, 0.10 x ATR5)");
		Check(double.IsNaN(_Av07Rules.Delta(2, tick, 0.10, double.NaN)), "delta: ATR5 NaN -> NaN (warmup)");
		var t = new List<DateTime>(); var h = new List<double>(); var l = new List<double>(); var c = new List<double>();
		DateTime t0 = new DateTime(2024, 6, 3, 10, 0, 0);
		for (int k = 0; k < 15; k++) { t.Add(t0.AddMinutes(-5 * k)); h.Add(101); l.Add(100); c.Add(100.5); }
		Check(Near(_Av07Rules.MeanTrueRange(t, h, l, c, 14), 1.0), "ATR5: 14 contiguous ranges of 1");
		t[5] = t[5].AddMinutes(-60);   // a gap before bar 4: bar 4's true range is high - low
		c[5] = 90;
		Check(Near(_Av07Rules.MeanTrueRange(t, h, l, c, 14), 1.0), "ATR5: I14 gap rule uses high - low when the previous bar is not 5 minutes earlier");
		Check(double.IsNaN(_Av07Rules.MeanTrueRange(t.GetRange(0, 14), h, l, c, 14)), "ATR5: fewer than 15 bars -> NaN");

		foreach (int side in new[] { +1, -1 })
		{
			double av = 5000;
			Check(_Av07Rules.Cross(side, av + side * 1.0, av, 0.5) && !_Av07Rules.Cross(side, av + side * 0.5, av, 0.5), S(side) + " cross: strictly beyond AVWAP +/- delta");
			Check(_Av07Rules.BackThrough(side, av, av) && _Av07Rules.BackThrough(side, av - side * 1, av) && !_Av07Rules.BackThrough(side, av + side * 0.25, av), S(side) + " back through: a close at the AVWAP loses the cross");
			if (side > 0)
			{
				Check(_Av07Rules.Pivot(1, 0, 5001, 0, 5000.5, 5000) && !_Av07Rules.Pivot(1, 0, 5000.5, 0, 5000.5, 5000) && !_Av07Rules.Pivot(1, 0, 5000, 0, 4999, 5000), "L HL: low strictly above the previous low and strictly above the AVWAP");
				Check(_Av07Rules.PivotBroken(1, 0, 5000.75, 0, 5001) && !_Av07Rules.PivotBroken(1, 0, 5001, 0, 5001), "L hl-broken: low strictly below the HL low");
			}
			else
			{
				Check(_Av07Rules.Pivot(-1, 4999, 0, 4999.5, 0, 5000) && !_Av07Rules.Pivot(-1, 4999.5, 0, 4999.5, 0, 5000) && !_Av07Rules.Pivot(-1, 5000, 0, 5001, 0, 5000), "S LH: high strictly below the previous high and strictly below the AVWAP");
				Check(_Av07Rules.PivotBroken(-1, 4999.25, 0, 4999, 0) && !_Av07Rules.PivotBroken(-1, 4999, 0, 4999, 0), "S lh-broken: high strictly above the LH high");
			}
			double trig = _Av07Rules.Trigger(side, 5002, 4998, tick);
			Check(Near(trig, side > 0 ? 5002.25 : 4997.75), S(side) + " trigger 1 tick beyond the HL / LH bar");
			Check(_Av07Rules.TriggerPassed(side, trig, trig) && !_Av07Rules.TriggerPassed(side, trig - side * tick, trig), S(side) + " trigger-passed: close at or through the trigger");
			double stop = _Av07Rules.Stop(side, 5010, 4990, tick);
			Check(Near(stop, side > 0 ? 4989.75 : 5010.25), S(side) + " stop: climax low - 1 tick (short: high + 1 tick)");
			Check(Near(_Av07Rules.Widen(side, trig, stop, 0), stop), S(side) + " floor 0 (no cost row): stop unchanged");
			double w = _Av07Rules.Widen(side, trig, side > 0 ? trig - 1 : trig + 1, 14 * tick);
			Check(Near(w, trig - side * 3.5), S(side) + " floor widening from the stored floor ticks");
			Check(_Av07Rules.StopBeyond(side, trig, trig - side * tick, tick) && !_Av07Rules.StopBeyond(side, trig, trig - side * 0.0, tick), S(side) + " stop-beyond-entry: at least 1 tick beyond the trigger");
			double wrongStruct = trig + side * tick; double floorWide = _Av07Rules.Widen(side, trig, wrongStruct, 14 * tick);
			Check(!_Av07Rules.StopBeyond(side, trig, wrongStruct, tick) && _Av07Rules.StopBeyond(side, trig, floorWide, tick), S(side) + " wrong-side structural fails StopBeyond even when cost-floor widening passes");
			double target = _Av07Rules.Target(side, trig, trig - side * 4, 1.5);
			Check(Near(target, trig + side * 6) && _Av07Rules.TargetOk(side, target, trig), S(side) + " target trigger +/- 1.5 R");
		}
		Check(_Av07Rules.ResendBar(true, new TimeSpan(9, 45, 0)) && !_Av07Rules.ResendBar(true, new TimeSpan(9, 44, 0)) && !_Av07Rules.ResendBar(false, new TimeSpan(18, 0, 0)), "resend only on an RTH bar at or after 09:45 ET, never overnight");
		Check(_Av07Rules.Clock(new TimeSpan(9, 5, 0)) == "09:05", "time(): ET HH:mm");

		// Input validation.
		Check(_Av07Rules.InputProblems(3.0, 2, 2, 0.10, 0.10, 1.5, 1.5, 0, 25).Count == 0, "inputs: defaults valid");
		Check(_Av07Rules.InputProblems(0, 2, 2, 0.1, 0.1, 1.5, 1.5, 0, 25).Count == 1, "inputs: ClimaxZ 0 invalid");
		Check(_Av07Rules.InputProblems(3, -1, 2, 0.1, 0.1, 1.5, 1.5, 0, 25).Count == 1 && _Av07Rules.InputProblems(3, 2, 2, -0.1, 0.1, 1.5, 1.5, 0, 25).Count == 1, "inputs: negative delta invalid");
		Check(_Av07Rules.InputProblems(3, 2, 2, 0.1, 0.1, 0, 1.5, 0, 25).Count == 1, "inputs: TargetRLong 0 invalid");
		Check(_Av07Rules.InputProblems(3, 2, 2, 0.1, 0.1, 1.5, 1.5, 121, 25).Count == 1 && _Av07Rules.InputProblems(3, 2, 2, 0.1, 0.1, 1.5, 1.5, 0, -1).Count == 1, "inputs: NewsExitMinutes > 120 and negative NoEntryMinutesBeforeFlat invalid");
	}
}
