using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Pure _Vw04Rules and _Vw04Vwap (spec 45 sections 3, 4, 5, 8).
static partial class Program
{
	static void Rules()
	{
		// Section 3: RTH VWAP / sigma, typical price x volume, a zero-volume bar adds nothing, the engine sigma formula.
		var v = new _Vw04Vwap();
		Check(double.IsNaN(v.Vwap) && double.IsNaN(v.Sigma) && v.Count == 0, "VWAP: NaN before the first RTH value bar with volume");
		v.Add(12, 9, 9, 0);                       // zero volume adds nothing
		Check(double.IsNaN(v.Vwap) && v.Count == 0, "VWAP: a zero-volume bar adds nothing");
		v.Add(11, 9, 10, 100);                    // p = 10
		v.Add(13, 11, 12, 300);                   // p = 12
		v.Add(50, 40, 45, double.NaN);            // NaN volume adds nothing
		v.Add(50, 40, 45, -5);                    // negative volume adds nothing
		double vw = (10 * 100 + 12 * 300) / 400.0;
		double sg = Math.Sqrt((100 * 100 + 144 * 300) / 400.0 - vw * vw);
		Check(Near(v.Vwap, vw) && Near(v.Sigma, sg) && v.Count == 2, "VWAP: typical-price x volume and the engine sigma (" + v.Vwap + ", " + v.Sigma + ")");
		Check(Near(_Vw04Rules.SigmaOf(1, 5, 25), 0) && Near(_Vw04Rules.SigmaOf(2, 10, 49.9999999), 0), "sigma: max(0, ...) never NaN on rounding");
		v.Reset();
		Check(double.IsNaN(v.Vwap) && v.Count == 0, "VWAP: Reset clears the sums (day reset)");

		// Section 2: RTH 5-minute bars by ET start/close; ATR5 bucket end and the I14 gap rule.
		Check(_Vw04Rules.RthFive(new DateTime(2024, 6, 3, 9, 35, 0), new TimeSpan(16, 0, 0), false), "RthFive: the 09:30-09:35 bar is RTH");
		Check(!_Vw04Rules.RthFive(new DateTime(2024, 6, 3, 9, 30, 0), new TimeSpan(16, 0, 0), false), "RthFive: the 09:25-09:30 bar is not RTH");
		Check(!_Vw04Rules.RthFive(new DateTime(2024, 6, 3, 13, 5, 0), new TimeSpan(13, 0, 0), false), "RthFive: a bar after an early-close value end is not RTH");
		Check(!_Vw04Rules.RthFive(new DateTime(2024, 6, 3, 10, 30, 0), new TimeSpan(16, 0, 0), true), "RthFive: no RTH on a no-RTH day");
		Check(_Vw04Rules.BucketEnd(new DateTime(2024, 6, 3, 10, 31, 0)) == new DateTime(2024, 6, 3, 10, 35, 0) && _Vw04Rules.BucketEnd(new DateTime(2024, 6, 3, 10, 35, 0)) == new DateTime(2024, 6, 3, 10, 35, 0), "BucketEnd: close-stamped buckets");
		Check(Near(_Vw04Rules.TrueRange(10, 8, 12, true), 4) && Near(_Vw04Rules.TrueRange(10, 8, 12, false), 2), "TrueRange: previous close when contiguous, high - low across a gap");
		{
			var t = new List<DateTime>(); var h = new List<double>(); var l = new List<double>(); var c = new List<double>();
			for (int i = 0; i < 14; i++) { t.Add(new DateTime(2024, 6, 3, 12, 0, 0).AddMinutes(-5 * i)); h.Add(10); l.Add(8); c.Add(9); }
			Check(double.IsNaN(_Vw04Rules.MeanTrueRange(t, h, l, c, 14)), "ATR5: NaN with 14 bars (15 needed)");
			t.Add(new DateTime(2024, 6, 3, 12, 0, 0).AddMinutes(-70)); h.Add(10); l.Add(8); c.Add(9);
			Check(Near(_Vw04Rules.MeanTrueRange(t, h, l, c, 14), 2), "ATR5: mean of 14 true ranges");
		}
		{
			var bk = new _Vw04Buckets(); bk.Reset();
			DateTime e; double h, l, c; bool done = false;
			for (int m = 31; m <= 35; m++) done = bk.Add(new DateTime(2024, 6, 3, 10, m, 0), 100 + m, 90 + m, 95 + m, out e, out h, out l, out c);
			Check(done, "buckets: the 10:35 Data1 bar completes the 10:30-10:35 bucket");
			Check(!bk.Add(new DateTime(2024, 6, 3, 10, 37, 0), 1, 1, 1, out e, out h, out l, out c) && bk.Add(new DateTime(2024, 6, 3, 10, 40, 0), 2, 0.5, 1.5, out e, out h, out l, out c) && Near(h, 2) && Near(l, 0.5), "buckets: a bucket with a missing bar still completes on its ending bar");
		}

		// Section 4 step 2: the morning trend proxy legs with exact boundaries.
		const double atr = 4.0;
		Check(!_Vw04Rules.SlopeOk(+1, _Vw04Rules.TrendSlopeAtr * atr, atr) && _Vw04Rules.SlopeOk(+1, _Vw04Rules.TrendSlopeAtr * atr + 1e-6, atr), "proxy (b): a slope equal to 0.15 x ATR5 fails (strict)");
		Check(!_Vw04Rules.SlopeOk(-1, -_Vw04Rules.TrendSlopeAtr * atr, atr) && _Vw04Rules.SlopeOk(-1, -_Vw04Rules.TrendSlopeAtr * atr - 1e-6, atr), "proxy (b) trend-down: a slope equal to -0.15 x ATR5 fails");
		Check(_Vw04Rules.PocMigOk(+1, _Vw04Rules.PocMigAtr * atr, atr) && !_Vw04Rules.PocMigOk(+1, _Vw04Rules.PocMigAtr * atr - 1e-6, atr), "proxy (c): a migration equal to 0.5 x ATR5 passes (inclusive)");
		Check(_Vw04Rules.PocMigOk(-1, -_Vw04Rules.PocMigAtr * atr, atr) && !_Vw04Rules.PocMigOk(-1, -_Vw04Rules.PocMigAtr * atr + 1e-6, atr), "proxy (c) trend-down: a migration equal to -0.5 x ATR5 passes");
		Check(Near(_Vw04Rules.SlopePerBar(5000, 5004.5), 0.75), "proxy (b): slope per bar = (VWAP 10:30 - VWAP 10:00) / 6");
		Check(_Vw04Rules.InOneSideWindow(new TimeSpan(9, 50, 0)) && _Vw04Rules.InOneSideWindow(new TimeSpan(10, 30, 0)) && !_Vw04Rules.InOneSideWindow(new TimeSpan(9, 45, 0)) && !_Vw04Rules.InOneSideWindow(new TimeSpan(10, 35, 0)), "proxy (a): closes 09:50 ... 10:30 inclusive");
		{
			var cl = new List<double> { 5001, 5002, 5003, 5004, 5005, 5006, 5007, 5008, 5009 };
			var vwp = new List<double> { 5000, 5000.5, 5001, 5001.5, 5002, 5002.5, 5003, 5003.5, 5004.5 };
			Check(_Vw04Rules.MorningDir(cl, vwp, 5000, 5004.5, 4999, 5001, atr) == +1, "proxy: all closes above the VWAP, slope 0.75 > 0.6, migration 2 = 2 -> trend-up");
			var one = new List<double>(cl); one[3] = 5001;   // one close strictly below
			Check(_Vw04Rules.MorningDir(one, vwp, 5000, 5004.5, 4999, 5001, atr) == +1, "proxy (a): one close through the VWAP is allowed");
			var two = new List<double>(one); two[5] = 5002;   // two closes strictly below
			Check(_Vw04Rules.MorningDir(two, vwp, 5000, 5004.5, 4999, 5001, atr) == 0, "proxy (a): two closes through the VWAP fail");
			var eq = new List<double>(cl); eq[2] = 5001; eq[4] = 5002;   // closes equal to the VWAP are not through
			Check(_Vw04Rules.MorningDir(eq, vwp, 5000, 5004.5, 4999, 5001, atr) == +1, "proxy (a): a close equal to the VWAP is not strictly through");
			Check(_Vw04Rules.MorningDir(cl, vwp, 5000, 5003.5, 4999, 5001, atr) == 0, "proxy (b): slope 0.583 below 0.15 x ATR5 fails");
			Check(_Vw04Rules.MorningDir(cl, vwp, 5000, 5004.5, 4999, 5000.75, atr) == 0, "proxy (c): migration 1.75 < 2 fails");
			// Trend-down mirror.
			var mc = new List<double>(); var mv = new List<double>();
			for (int i = 0; i < cl.Count; i++) { mc.Add(10000 - cl[i]); mv.Add(10000 - vwp[i]); }
			Check(_Vw04Rules.MorningDir(mc, mv, 5000, 4995.5, 5001, 4999, atr) == -1, "proxy mirror: trend-down");
			var m2 = new List<double>(mc); m2[3] = 4999; m2[5] = 4998;
			Check(_Vw04Rules.MorningDir(m2, mv, 5000, 4995.5, 5001, 4999, atr) == 0, "proxy mirror: two closes above the VWAP fail");
		}
		Check(_Vw04Rules.TradeSide(+1) == -1 && _Vw04Rules.TradeSide(-1) == +1 && _Vw04Rules.TradeSide(0) == 0, "trend-up -> short, trend-down -> long");

		// Section 4 steps 3-5.
		Check(!_Vw04Rules.SignalCounted(new TimeSpan(11, 30, 0)) && _Vw04Rules.SignalCounted(new TimeSpan(11, 35, 0)), "signal window: the 11:30 bar (starts 11:25) is not counted, the 11:35 bar is");
		Check(_Vw04Rules.BeyondBand(-1, 5002.99, 5004, 4, 0.25) && !_Vw04Rules.BeyondBand(-1, 5003, 5004, 4, 0.25), "acceptance: strictly below VWAP - 0.25 sigma; equality does not count");
		Check(_Vw04Rules.BeyondBand(+1, 4997.01, 4996, 4, 0.25) && !_Vw04Rules.BeyondBand(+1, 4997, 4996, 4, 0.25), "acceptance mirror: strictly above VWAP + 0.25 sigma");
		Check(!_Vw04Rules.BeyondBand(-1, 4000, 5004, 0, 0.25) && !_Vw04Rules.BeyondBand(-1, 4000, 5004, double.NaN, 0.25), "acceptance: sigma 0 never counts");
		Check(_Vw04Rules.LosesAcceptance(-1, 5004, 5004) && !_Vw04Rules.LosesAcceptance(-1, 5003.99, 5004) && _Vw04Rules.LosesAcceptance(+1, 4996, 4996) && !_Vw04Rules.LosesAcceptance(+1, 4996.01, 4996), "a close equal to the VWAP loses acceptance");
		Check(_Vw04Rules.LhBar(-1, true, 5003, 5000, 5003.5, 4999, 5004) && !_Vw04Rules.LhBar(-1, true, 5003.5, 5000, 5003.5, 4999, 5004) && !_Vw04Rules.LhBar(-1, true, 5004, 5000, 5006, 4999, 5004) && !_Vw04Rules.LhBar(-1, false, 5003, 5000, 5003.5, 4999, 5004),
			"LH: high strictly below the previous high and strictly below the VWAP");
		Check(_Vw04Rules.LhBar(+1, true, 5000, 4997, 5001, 4996.5, 4996) && !_Vw04Rules.LhBar(+1, true, 5000, 4996.5, 5001, 4996.5, 4996) && !_Vw04Rules.LhBar(+1, true, 5000, 4996, 5001, 4994, 4996), "HL mirror");
		Check(Near(_Vw04Rules.Trigger(-1, 5003, 5001, Tick), 5000.75) && Near(_Vw04Rules.Trigger(+1, 4999, 4997, Tick), 4999.25), "trigger 1 tick beyond the 5-minute LH low / HL high");
		Check(_Vw04Rules.TriggerPassed(-1, 5000.75, 5000.75) && !_Vw04Rules.TriggerPassed(-1, 5001, 5000.75) && _Vw04Rules.TriggerPassed(+1, 4999.25, 4999.25), "trigger-passed at or beyond the trigger");

		// Section 5.
		Check(Near(_Vw04Rules.SigmaStop(-1, 5004, 4, 0.5), 5006) && Near(_Vw04Rules.SigmaStop(+1, 4996, 4, 0.5), 4994), "stop VWAP +/- 0.5 sigma");
		Check(Near(_Vw04Rules.Widen(-1, 5000.75, 5006, 10), 5010.75) && Near(_Vw04Rules.Widen(-1, 5000.75, 5006, 2), 5006) && Near(_Vw04Rules.Widen(+1, 4999.25, 4994, 10), 4989.25), "floor widening from the trigger");
		Check(_Vw04Rules.StopOk(-1, 5000.75, 5001, Tick) && !_Vw04Rules.StopOk(-1, 5000.75, 5000.9, Tick) && !_Vw04Rules.StopOk(+1, 4999.25, double.NaN, Tick), "stop-beyond-entry: at least 1 tick beyond the trigger");
		Check(Near(_Vw04Rules.Target(-1, false, 5010, 4995, 5004, 4), 4995) && Near(_Vw04Rules.Target(+1, false, 5005, 4990, 4996, 4), 5005), "IbExtreme target: IB low (short) / IB high (long)");
		Check(Near(_Vw04Rules.Target(-1, true, 5010, 4995, 5004, 4), 5000) && Near(_Vw04Rules.Target(+1, true, 5005, 4990, 4996, 4), 5000), "OneSigma target: VWAP -/+ 1 sigma");
		Check(_Vw04Rules.TargetOk(-1, 5000.75, 5000.5, Tick) && !_Vw04Rules.TargetOk(-1, 5000.75, 5000.6, Tick) && !_Vw04Rules.TargetOk(+1, 4999.25, double.NaN, Tick) && !_Vw04Rules.TargetOk(-1, 5000.75, 0, Tick), "no-target: not at least 1 tick beyond the trigger");
		Check(_Vw04Rules.SameBarFillExit(true, false, 0) && !_Vw04Rules.SameBarFillExit(true, true, 0) && !_Vw04Rules.SameBarFillExit(true, false, 1), "same-bar fill and exit: flat, armed, GX no longer armed");
		Check(_Vw04Rules.SideOff(+1, false, true) && _Vw04Rules.SideOff(-1, true, false) && !_Vw04Rules.SideOff(-1, true, true), "Side blocks the side");

		// Section 8.1: input validation.
		Check(_Vw04Rules.InputProblems(2, 2, 0.25, 0.25, 0.5, 0.5, 0, 25).Count == 0, "inputs: defaults valid");
		Check(_Vw04Rules.InputProblems(1, 6, 0, 0, 0.01, 0.01, 120, 0).Count == 0, "inputs: range ends valid");
		var bad = _Vw04Rules.InputProblems(0, 7, -0.1, double.NaN, 0, -1, 121, -1);
		Check(bad.Count == 8, "inputs: each invalid input is named (" + string.Join("; ", bad.ToArray()) + ")");
		Check(string.Join(";", bad.ToArray()).Contains("AcceptClosesLong(0)") && string.Join(";", bad.ToArray()).Contains("StopSigmaShort(-1)"), "inputs: the message names the input and value");
		Check(_Vw04Rules.Clock(new TimeSpan(9, 5, 0)) == "09:05", "Clock: HH:mm invariant");
	}
}
