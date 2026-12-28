using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Pure PS-11 rules (spec 43 sections 2, 3, 4, 5, 5a, 8).
static partial class Program
{
	static TimeSpan T(int h, int m) { return new TimeSpan(h, m, 0); }

	static void Rules()
	{
		Check(!_Ps11Rules.AfterExtremeStart(T(11, 0)) && _Ps11Rules.AfterExtremeStart(T(11, 5)) && !_Ps11Rules.AfterExtremeStart(T(10, 55)), "extreme start: the 11:00 bar is excluded, 11:05 included");
		Check(!_Ps11Rules.NewExtreme(-1, true, 5000, 4990, 5000, 4980) && _Ps11Rules.NewExtreme(-1, true, 5000.25, 4990, 5000, 4980), "short: h == m_hi5 is not a new high; strictly above is");
		Check(!_Ps11Rules.NewExtreme(+1, true, 5000, 4980, 5010, 4980) && _Ps11Rules.NewExtreme(+1, true, 5000, 4979.75, 5010, 4980), "long: l == m_lo5 is not a new low; strictly below is");
		Check(!_Ps11Rules.NewExtreme(-1, false, 9999, 0, double.NaN, double.NaN), "the first complete RTH 5-minute bar is not a new extreme");

		Check(_Ps11Rules.Extended(3.0, 1.5, 2.0) && !_Ps11Rules.Extended(2.99, 1.5, 2.0) && !_Ps11Rules.Extended(3.0, 1.5, double.NaN), "extension equal to 1.5 x ATR5 passes; below fails; NaN ATR5 fails");
		Check(Near(_Ps11Rules.Extension(-1, 5006, 5000), 6) && Near(_Ps11Rules.Extension(+1, 4994, 5000), 6), "extension: short h - poc, long poc - l");
		Check(_Ps11Rules.ProfileUsable(true, 5000, 5002, 4998) && !_Ps11Rules.ProfileUsable(true, 0, 5002, 4998) && !_Ps11Rules.ProfileUsable(true, 5000, 4998, 4998) && !_Ps11Rules.ProfileUsable(false, 5000, 5002, 4998), "profile usable: poc > 0 and vah > val");

		// ATR5 with the I14 gap rule.
		var tt = new List<DateTime>(); var hh = new List<double>(); var ll = new List<double>(); var cc = new List<double>();
		DateTime t0 = new DateTime(2024, 6, 3, 10, 0, 0);
		for (int i = 0; i < 15; i++) { tt.Add(t0.AddMinutes(-5 * i)); hh.Add(5002); ll.Add(5000); cc.Add(5001); }
		Check(Near(_Ps11Rules.MeanTrueRange(tt, hh, ll, cc, 14), 2.0), "ATR5: 14 contiguous ranges of 2");
		tt[3] = tt[4].AddMinutes(-65);   // gap before bar 3: its TR is high - low
		cc[4] = 5010;
		Check(Near(_Ps11Rules.MeanTrueRange(tt, hh, ll, cc, 14), 2.0), "ATR5: a gap uses high - low of the bar (I14)");
		tt[3] = tt[4].AddMinutes(5);
		Check(Near(_Ps11Rules.MeanTrueRange(tt, hh, ll, cc, 14), (13 * 2.0 + 10.0) / 14.0), "ATR5: contiguous bar uses the previous close");
		tt.RemoveAt(14);
		Check(double.IsNaN(_Ps11Rules.MeanTrueRange(tt, hh, ll, cc, 14)), "ATR5: NaN in warm-up");

		// Buckets and RTH.
		Check(_Ps11Rules.BucketEnd(new DateTime(2024, 6, 3, 11, 5, 0)) == new DateTime(2024, 6, 3, 11, 5, 0) && _Ps11Rules.BucketEnd(new DateTime(2024, 6, 3, 11, 1, 0)) == new DateTime(2024, 6, 3, 11, 5, 0), "bucket end of a close-stamped bar");
		Check(_Ps11Rules.RthFive(new DateTime(2024, 6, 3, 9, 35, 0), T(16, 0), false) && !_Ps11Rules.RthFive(new DateTime(2024, 6, 3, 9, 30, 0), T(16, 0), false)
			&& !_Ps11Rules.RthFive(new DateTime(2024, 6, 3, 16, 5, 0), T(16, 0), false) && !_Ps11Rules.RthFive(new DateTime(2024, 6, 3, 13, 5, 0), T(13, 0), false) && !_Ps11Rules.RthFive(new DateTime(2024, 6, 3, 11, 5, 0), T(16, 0), true),
			"RTH 5-minute bar: start >= 09:30, close <= RTH value end, none on a no-RTH day, early close cuts the bar");
		var bk = new _Ps11Buckets(); DateTime end = DateTime.MinValue; double h = 0, l = 0, c = 0;
		bool done = false;
		for (int m = 1; m <= 5; m++) done = bk.Add(new DateTime(2024, 6, 3, 11, m, 0), 5000 + m, 4999 - m, 5000, out end, out h, out l, out c);
		Check(done && end == new DateTime(2024, 6, 3, 11, 5, 0) && Near(h, 5005) && Near(l, 4994), "bucket completes on the bar that ends it");
		Check(!bk.Add(new DateTime(2024, 6, 3, 11, 12, 0), 1, 1, 1, out end, out h, out l, out c) && !bk.Add(new DateTime(2024, 6, 3, 11, 13, 0), 1, 1, 1, out end, out h, out l, out c)
			&& !bk.Add(new DateTime(2024, 6, 3, 11, 14, 0), 1, 1, 1, out end, out h, out l, out c), "a bucket whose ending bar is missing never completes");

		// Stall.
		double p0, worst;
		var st = new List<TimeSpan>(); var sp = new List<double>();
		for (int m = 9 * 60 + 35; m <= 11 * 60 + 5; m += 5) { st.Add(TimeSpan.FromMinutes(m)); sp.Add(5000); }
		Check(_Ps11Rules.Stall(-1, st, sp, T(11, 5), 60, out p0, out worst) == _Ps11Rules.StallPass && Near(p0, 5000), "stall: flat POC passes");
		sp[sp.Count - 3] = 5001;
		Check(_Ps11Rules.Stall(-1, st, sp, T(11, 5), 60, out p0, out worst) == _Ps11Rules.StallFail, "stall: a POC that rose and fell back inside the window fails");
		Check(_Ps11Rules.Stall(-1, st, sp, T(11, 5), 30, out p0, out worst) == _Ps11Rules.StallFail, "stall: 30-minute window sees the rise too");
		sp[sp.Count - 3] = 5000;
		sp[sp.Count - 2] = 4999;
		Check(_Ps11Rules.Stall(-1, st, sp, T(11, 5), 60, out p0, out worst) == _Ps11Rules.StallPass, "stall: a POC that fell passes (short)");
		Check(_Ps11Rules.Stall(+1, st, sp, T(11, 5), 60, out p0, out worst) == _Ps11Rules.StallFail, "stall long: a POC that fell fails");
		sp[sp.Count - 2] = 5001;
		Check(_Ps11Rules.Stall(+1, st, sp, T(11, 5), 60, out p0, out worst) == _Ps11Rules.StallPass, "stall long: a POC that rose passes");
		sp[sp.Count - 2] = 5000;
		int idx = st.IndexOf(T(10, 5));
		st.RemoveAt(idx); sp.RemoveAt(idx);
		sp[st.IndexOf(T(10, 0))] = 4999.5;
		Check(_Ps11Rules.Stall(-1, st, sp, T(11, 5), 60, out p0, out worst) == _Ps11Rules.StallFail && Near(p0, 4999.5), "stall: missing t - W bar uses the latest earlier sample");
		Check(_Ps11Rules.Stall(-1, st, sp, T(10, 0), 60, out p0, out worst) == _Ps11Rules.StallWarmup, "stall: no sample at or before t - W is warmup");
		Check(_Ps11Rules.StallMinutes(true) == 30 && _Ps11Rules.StallMinutes(false) == 60, "StallWindow Thirty / Sixty");

		// LH / HL.
		Check(_Ps11Rules.LhBar(-1, true, 5005, 5000, 5001, 5006, 5001, 5002, 4998), "LH: lower high and close below VAH");
		Check(!_Ps11Rules.LhBar(-1, true, 5006, 5000, 5001, 5006, 5001, 5002, 4998), "LH: high equal to the previous high is not lower");
		Check(!_Ps11Rules.LhBar(-1, true, 5005, 5000, 5002, 5006, 5001, 5002, 4998), "LH: close equal to VAH is not below");
		Check(!_Ps11Rules.LhBar(-1, false, 5005, 5000, 5001, 5006, 5001, 5002, 4998), "LH: needs a previous RTH 5-minute bar");
		Check(_Ps11Rules.LhBar(+1, true, 5000, 4995, 4999, 5001, 4994, 5002, 4998) && !_Ps11Rules.LhBar(+1, true, 5000, 4995, 4998, 5001, 4994, 5002, 4998), "HL: higher low and close strictly above VAL");
		Check(_Ps11Rules.LhBroken(-1, 5005.25, 5000, 5005, 5000) && !_Ps11Rules.LhBroken(-1, 5005, 5000, 5005, 5000), "lh-broken: strictly above the LH high");
		Check(_Ps11Rules.LhBroken(+1, 5005, 4994.75, 5005, 4995) && !_Ps11Rules.LhBroken(+1, 5005, 4995, 5005, 4995), "hl-broken: strictly below the HL low");
		Check(_Ps11Rules.BeyondRef(-1, 5006.25, 5000, 5006) && !_Ps11Rules.BeyondRef(-1, 5006, 5000, 5006) && _Ps11Rules.BeyondRef(+1, 5006, 4993.75, 4994), "new-extreme: a trade strictly beyond hiRef / loRef");

		Check(Near(_Ps11Rules.Trigger(-1, 5005, 5000, Tick), 4999.75) && Near(_Ps11Rules.Trigger(+1, 5005, 5000, Tick), 5005.25), "trigger: LH low - 1 tick, HL high + 1 tick");
		Check(_Ps11Rules.TriggerPassed(-1, 4999.75, 4999.75) && !_Ps11Rules.TriggerPassed(-1, 5000, 4999.75) && _Ps11Rules.TriggerPassed(+1, 5005.25, 5005.25), "trigger-passed at or beyond the trigger");
		Check(Near(_Ps11Rules.StructuralStop(-1, 5006, Tick), 5006.25) && Near(_Ps11Rules.StructuralStop(+1, 4994, Tick), 4993.75), "stop: hiRef + 1 tick, loRef - 1 tick");
		Check(Near(_Ps11Rules.Widen(-1, 4999.75, 5000, 14 * Tick), 5003.25) && Near(_Ps11Rules.Widen(-1, 4999.75, 5006.25, 14 * Tick), 5006.25), "floor widening from the stored floor ticks");
		Check(Near(_Ps11Rules.Widen(+1, 5005.25, 5005, 14 * Tick), 5001.75), "floor widening long");
		Check(!_Ps11Rules.StopOk(-1, 5000, 5000, Tick) && _Ps11Rules.StopOk(-1, 5000, 5000.25, Tick), "stop-beyond-entry");
		Check(_Ps11Rules.TargetOk(-1, 5000, 4999.75, Tick) && !_Ps11Rules.TargetOk(-1, 5000, 4999.9, Tick) && !_Ps11Rules.TargetOk(-1, 5000, double.NaN, Tick), "no-target when the POC is not 1 tick beyond the trigger");
		Check(_Ps11Rules.TargetOk(+1, 5000, 5000.25, Tick) && !_Ps11Rules.TargetOk(+1, 5000, 5000, Tick), "no-target long");
		Check(_Ps11Rules.SameBarFillExit(true, false, 0) && !_Ps11Rules.SameBarFillExit(true, true, 0) && !_Ps11Rules.SameBarFillExit(true, false, -1) && !_Ps11Rules.SameBarFillExit(false, false, 0), "same-bar fill and exit: flat, armed, GX not armed");
		Check(_Ps11Rules.ResendWindow(true, T(9, 45)) && !_Ps11Rules.ResendWindow(true, T(9, 44)) && !_Ps11Rules.ResendWindow(false, T(18, 5)), "resend only on RTH bars at or after 09:45 ET");
		Check(_Ps11Rules.SideOff(-1, true, false) && !_Ps11Rules.SideOff(-1, false, true) && _Ps11Rules.SideOff(+1, false, true), "Side filter");
		Check(_Ps11Rules.InputProblems(1.5, 1.5, 0, 25).Count == 0 && _Ps11Rules.InputProblems(0, 1.5, 0, 25).Count == 1 && _Ps11Rules.InputProblems(1.5, double.NaN, 121, -1).Count == 3, "invalid inputs are named");
		Check(_Ps11Rules.Clock(T(11, 5)) == "11:05", "time() prints HH:mm");
	}
}
