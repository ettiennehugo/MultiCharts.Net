using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Spec 28 sections 3, 4, 5, 5a and 8: levels, RTH approach bars, near side, rejection geometry, slowness, volume z, the first-touch judgement,
// the nearest-edge pick, the far-edge stop, the cost floor, the developing-POC target and the input checks. Long and short are checked separately.
static partial class Program
{
	static TimeSpan T(int hh, int mm) { return new TimeSpan(hh, mm, 0); }

	static void Rules()
	{
		// Levels (section 4 step 1; locked, section 14 item 1): 5 completed sessions, a composite, no roll splice.
		Check(_Ps16Rules.LevelSkip(4, 5, true, false) == "warmup", "levels: 4 completed sessions of 5 is warmup (Composite() is not read)");
		Check(_Ps16Rules.LevelSkip(4, 5, false, true) == "warmup", "levels: warmup wins over the composite facts before 5 sessions exist");
		Check(_Ps16Rules.LevelSkip(5, 5, false, false) == "no-composite", "levels: 5 sessions but no composite is no-composite");
		Check(_Ps16Rules.LevelSkip(5, 5, true, true) == "composite-crosses-roll", "levels: a composite across a roll splice gives no level (composite-crosses-roll)");
		Check(_Ps16Rules.LevelSkip(5, 5, true, false) == null && _Ps16Rules.LevelSkip(6, 5, true, false) == null, "levels: 5 (or more) completed sessions and a clean composite give levels");
		// Sampled at 09:31 ET (spec 26 I2): the first closed Data1 bar with ET close strictly after 09:30.
		Check(!_Ps16Rules.IsSampleBar(T(9, 30)) && _Ps16Rules.IsSampleBar(T(9, 31)) && !_Ps16Rules.IsSampleBar(T(9, 29)), "levels: sampled on the 09:31 bar, not on the 09:30 bar");
		// Width filter (section 4 step 1): 0 = every LVN; 0.5 x ATR5 = the PS-15 pairing arm; above 0 needs a valid ATR5.
		Check(_Ps16Rules.WidthOk(5000, 5000.25, 0, double.NaN) && _Ps16Rules.WidthOk(5000, 5000.25, 0, 4), "width 0: every LVN is a candidate, even a 1-tick LVN and without ATR5");
		Check(_Ps16Rules.WidthOk(5000, 5002, 0.5, 4) && !_Ps16Rules.WidthOk(5000, 5001.75, 0.5, 4), "width 0.5: z.high - z.low >= 0.5 x ATR5 (2.0 yes, 1.75 no)");
		Check(!_Ps16Rules.WidthOk(5000, 5010, 0.5, double.NaN) && !_Ps16Rules.WidthOk(5000, 5010, 0.5, 0), "width 0.5: an invalid ATR5 fails the width filter (the strategy logs warmup)");
		Check(_Ps16Rules.WidthNeedsAtr(0.5, 0) && _Ps16Rules.WidthNeedsAtr(0, 0.5) && !_Ps16Rules.WidthNeedsAtr(0, 0), "width: ATR5 is needed at sampling only when a width input is above 0");

		// RTH by ET close time (section 2, Batch 6 B1): (09:30, 16:00].
		Check(!_Ps16Rules.IsRthClose(T(9, 30)) && _Ps16Rules.IsRthClose(T(9, 35)) && _Ps16Rules.IsRthClose(T(16, 0)) && !_Ps16Rules.IsRthClose(T(16, 5)), "RTH: a 5-minute bar is RTH when its ET close is in (09:30, 16:00]");
		// Six RTH approach bars (section 4 step 2; locked, section 14 item 2): b0 at 10:00 has b6 at 09:30 (not RTH) -> rejected; b0 at 10:05 -> accepted.
		DateTime day = new DateTime(2024, 6, 3);
		Check(!_Ps16Rules.ApproachFull(Approach(10, 0, 6), Days(day, 6), day, 6), "approach: b0 at 10:00 ET has its 6th approach bar at 09:30 (not RTH): approach-short");
		Check(_Ps16Rules.ApproachFull(Approach(10, 5, 6), Days(day, 6), day, 6), "approach: b0 at 10:05 ET has 6 RTH approach bars 09:35-10:00: the first possible signal bar");
		Check(_Ps16Rules.ApproachFull(Approach(9, 45, 2), Days(day, 2), day, 2) && !_Ps16Rules.ApproachFull(Approach(9, 40, 2), Days(day, 2), day, 2), "approach: ApproachBars 2 moves the first signal bar to 09:45");
		DateTime[] mixed = Days(day, 6); mixed[5] = day.AddDays(-1);
		Check(!_Ps16Rules.ApproachFull(Approach(10, 5, 6), mixed, day, 6), "approach: an approach bar of another trading day is approach-short");
		Check(!_Ps16Rules.ApproachFull(Approach(10, 5, 5), Days(day, 5), day, 6), "approach: fewer approach bars than ApproachBars is approach-short");
		// Near side (locked, section 14 item 10): every approach close strictly beyond the near edge.
		double zl = 5000, zh = 5004;
		Check(_Ps16Rules.NearSide(+1, new double[] { 5005, 5006, 5007, 5008, 5009, 5010 }, 6, zl, zh), "L near side: all six closes above z.high");
		Check(!_Ps16Rules.NearSide(+1, new double[] { 5005, 5006, 5003, 5008, 5009, 5010 }, 6, zl, zh), "L near side: an earlier close inside the LVN is approach-not-outside");
		Check(!_Ps16Rules.NearSide(+1, new double[] { 5005, 5006, 5007, 5008, 5009, 4999 }, 6, zl, zh), "L near side: an earlier close beyond the far edge is approach-not-outside");
		Check(!_Ps16Rules.NearSide(+1, new double[] { 5005, 5004, 5007, 5008, 5009, 5010 }, 6, zl, zh), "L near side: a close exactly at z.high is not strictly outside");
		Check(_Ps16Rules.NearSide(-1, new double[] { 4999, 4998, 4997, 4996, 4995, 4994 }, 6, zl, zh) && !_Ps16Rules.NearSide(-1, new double[] { 4999, 5000, 4997, 4996, 4995, 4994 }, 6, zl, zh), "S near side: all closes strictly below z.low (5000 exactly fails)");

		// Rejection geometry (section 4 step 3; locked, section 14 item 4).
		Check(_Ps16Rules.GeometryLong(5005, 5002, 5005, zl, zh), "L geometry: c1 above z.high, the wick into the LVN, the close back above z.high");
		Check(!_Ps16Rules.GeometryLong(5005, 5000, 5005, zl, zh) && !_Ps16Rules.GeometryLong(5005, 4999.75, 5005, zl, zh), "L geometry: a wick reaching (or through) the far edge z.low is rejected");
		Check(!_Ps16Rules.GeometryLong(5005, 5004, 5005, zl, zh), "L geometry: a low exactly at z.high does not enter the LVN (strict)");
		Check(!_Ps16Rules.GeometryLong(5005, 5002, 5004, zl, zh), "L geometry: a close exactly at the edge z.high is rejected (strict)");
		Check(!_Ps16Rules.GeometryLong(5004, 5002, 5005, zl, zh), "L geometry: c1 exactly at the edge is not an approach from above");
		Check(!_Ps16Rules.GeometryLong(double.NaN, 5002, 5005, zl, zh), "L geometry: NaN never qualifies");
		Check(_Ps16Rules.GeometryShort(4999, 5002, 4999, zl, zh), "S geometry: c1 below z.low, the wick into the LVN, the close back below z.low");
		Check(!_Ps16Rules.GeometryShort(4999, 5004, 4999, zl, zh) && !_Ps16Rules.GeometryShort(4999, 5000, 4999, zl, zh) && !_Ps16Rules.GeometryShort(4999, 5002, 5000, zl, zh), "S geometry: a wick to z.high, a high exactly at z.low, or a close at z.low is rejected");

		// Slowness (section 4 step 4): mean range < 0.7 x ATR5 as of b1 (strict).
		double mr = _Ps16Rules.MeanRange(new double[] { 5006, 5007, 5008, 5009, 5010, 5011 }, new double[] { 5004.5, 5005.5, 5006.5, 5007.5, 5008.5, 5009.5 }, 6);
		Check(Near(mr, 1.5), "slowness: the mean high - low of the six approach bars (1.5)");
		Check(!_Ps16Rules.Slow(1.4, 2.0, 0.7) && _Ps16Rules.Slow(1.39, 2.0, 0.7), "slowness: exactly 0.7 x ATR5 is rejected (strict); just below passes");
		Check(!_Ps16Rules.Slow(1.0, double.NaN, 0.7) && double.IsNaN(_Ps16Rules.MeanRange(new double[] { 1 }, new double[] { 0 }, 6)), "slowness: a NaN ATR5 or too few approach bars never passes");
		Check(_Ps16Rules.Slow(1.15, 2.0, 0.6) == true && !_Ps16Rules.Slow(1.2, 2.0, 0.6) && _Ps16Rules.Slow(1.55, 2.0, 0.8), "slowness sweep: 0.6 and 0.8");
		// Volume z (section 4 step 5): zApp < 0 (strict).
		Check(!_Ps16Rules.Quiet(0, 0) && _Ps16Rules.Quiet(-0.01, 0) && !_Ps16Rules.Quiet(double.NaN, 0), "volume z: exactly 0 is rejected (strict); NaN never passes");
		Check(_Ps16Rules.RingCapacity(6) == 36 && _Ps16Rules.RingCapacity(12) == 66 && _Ps16Rules.ZWindowBars(6) == 30 && _Ps16Rules.ZWindowBars(12) == 60, "ring: capacity ApproachBars x 5 + 6 (36 / 66), window ApproachBars x 5 (30 / 60)");
		// The first-touch judgement (steps 3a-5): warmup / fast-approach / tod-warmup / high-volume, null passes.
		Check(_Ps16Rules.Judge(1.0, 2.0, 0.7, 30, 30, -0.2, 0) == null, "judge: slow and quiet passes");
		Check(_Ps16Rules.Judge(1.4, 2.0, 0.7, 30, 30, -0.2, 0) == "fast-approach", "judge: fast-approach (slowness first)");
		Check(_Ps16Rules.Judge(1.4, 2.0, 0.7, 29, 30, 0.5, 0) == "fast-approach", "judge: slowness is tested before the volume z");
		Check(_Ps16Rules.Judge(1.0, 2.0, 0.7, 29, 30, -0.2, 0) == "tod-warmup", "judge: one NaN in the 30 values is tod-warmup");
		Check(_Ps16Rules.Judge(1.0, 2.0, 0.7, 31, 30, -0.2, 0) == "tod-warmup", "judge: not exactly 30 valid values is tod-warmup");
		Check(_Ps16Rules.Judge(1.0, 2.0, 0.7, 30, 30, 0, 0) == "high-volume" && _Ps16Rules.Judge(1.0, 2.0, 0.7, 30, 30, 0.4, 0) == "high-volume", "judge: zApp at or above VolZMax is high-volume");
		Check(_Ps16Rules.Judge(1.0, double.NaN, 0.7, 30, 30, -0.2, 0) == "warmup", "judge: ATR5 not valid cannot be judged (warmup)");

		// ATR5 (section 3): 14 closed true ranges, the gap / halt rule, NaN in warm-up.
		Check(Near(_Ps16Rules.TrueRange5(5005, 5003, 5000, true), 5) && Near(_Ps16Rules.TrueRange5(5005, 5003, 5000, false), 2), "ATR5: contiguous bars use the true range; across a gap or the halt high - low of bar k");
		Check(Near(_Ps16Rules.TrueRange5(5005, 5003, double.NaN, true), 2), "ATR5: no previous close uses high - low");
		DateTime t0 = new DateTime(2024, 6, 3, 10, 0, 0);
		Check(_Ps16Rules.Contiguous(t0, t0.AddMinutes(-5)) && !_Ps16Rules.Contiguous(t0, t0.AddMinutes(-10)) && !_Ps16Rules.Contiguous(t0, t0.AddMinutes(-65)), "ATR5: bars exactly 5 minutes apart are contiguous; a missing bar or the 17:00 halt is not");
		double[] trs = new double[14]; for (int i = 0; i < 14; i++) trs[i] = 1 + i;
		Check(Near(_Ps16Rules.MeanAtr(trs), 7.5) && double.IsNaN(_Ps16Rules.MeanAtr(new double[13])), "ATR5: simple mean of 14 (7.5); fewer than 14 is NaN (warm-up)");
		trs[3] = double.NaN;
		Check(double.IsNaN(_Ps16Rules.MeanAtr(trs)), "ATR5: a NaN true range is NaN (warm-up)");

		// Nearest-edge pick (section 4 step 6): nearest rejected edge to c0, then the wider LVN, then list order.
		Check(_Ps16Rules.Pick(new double[] { 5004, 5006 }, new double[] { 4, 1 }, 5006.5) == 1, "pick: the rejected edge nearest c0");
		Check(_Ps16Rules.Pick(new double[] { 5004, 5009 }, new double[] { 1, 3 }, 5006.5) == 1, "pick: an exact distance tie takes the wider LVN");
		Check(_Ps16Rules.Pick(new double[] { 5004, 5009 }, new double[] { 2, 2 }, 5006.5) == 0, "pick: a full tie keeps the earlier one");
		Check(_Ps16Rules.Pick(new double[0], new double[0], 5006.5) == -1, "pick: none");

		// Stop (section 5): beyond the far edge +/- 1 tick, then the cost floor.
		Check(Near(_Ps16Rules.FarStop(+1, zl, zh, 1, Tick), 4999.75) && Near(_Ps16Rules.FarStop(-1, zl, zh, 1, Tick), 5004.25), "stop: long z.low - 1 tick, short z.high + 1 tick");
		Check(Near(_Ps16Rules.FarStop(+1, zl, zh, 0, Tick), 5000) && Near(_Ps16Rules.FarStop(+1, zl, zh, -3, Tick), 5000), "stop: buffer 0 sits on the far edge; a negative buffer acts as 0");
		Check(Near(_Ps16Rules.Widen(+1, 5004.5, 5003.75, 14 * Tick), 5001) && Near(_Ps16Rules.Widen(-1, 4999.5, 5000.25, 14 * Tick), 5003), "floor: a stop nearer than 14 ticks widens to the floor (long / short)");
		Check(Near(_Ps16Rules.Widen(+1, 5006, 4999.75, 14 * Tick), 4999.75) && Near(_Ps16Rules.Widen(+1, 5004.5, 5003.75, 0), 5003.75), "floor: a wider stop is kept; floor 0 (no cost row) leaves the stop unchanged");
		Check(_Ps16Rules.StopOk(+1, 5005, 5004.75, Tick) && !_Ps16Rules.StopOk(+1, 5005, 5004.9, Tick) && !_Ps16Rules.StopOk(+1, 5005, 5005.25, Tick) && _Ps16Rules.StopOk(-1, 4999, 4999.25, Tick), "stop-beyond-entry: the stop at least 1 tick beyond the entry");
		// Target (section 5; locked, section 14 item 5): the developing POC at least 1 tick beyond the entry.
		Check(_Ps16Rules.TargetOk(+1, 5005, 5010, Tick) && _Ps16Rules.TargetOk(+1, 5005, 5005.25, Tick) && !_Ps16Rules.TargetOk(+1, 5005, 5005, Tick) && !_Ps16Rules.TargetOk(+1, 5005, 5001, Tick), "L no-target: the POC must be at least 1 tick above the entry");
		Check(_Ps16Rules.TargetOk(-1, 4999, 4990, Tick) && !_Ps16Rules.TargetOk(-1, 4999, 5003, Tick) && !_Ps16Rules.TargetOk(-1, 4999, 0, Tick) && !_Ps16Rules.TargetOk(-1, 4999, double.NaN, Tick), "S no-target: the POC below the entry; a POC behind, 0 or NaN is no-target");
		// Side (section 4 step 11).
		Check(_Ps16Rules.SideBlocked(true, false, -1) && !_Ps16Rules.SideBlocked(true, false, +1) && _Ps16Rules.SideBlocked(false, true, +1) && !_Ps16Rules.SideBlocked(false, false, -1), "side: LongOnly blocks a short, ShortOnly a long, Both neither");
		// Inputs (section 8.1).
		Check(_Ps16Rules.InputProblems(5, 6, 0, 0, 0.7, 0.7, 0, 0, 1, 1, 0).Count == 0, "inputs: the locked defaults are valid");
		Check(_Ps16Rules.InputProblems(1, 6, 0, 0, 0.7, 0.7, 0, 0, 1, 1, 0).Count == 1 && _Ps16Rules.InputProblems(61, 6, 0, 0, 0.7, 0.7, 0, 0, 1, 1, 0).Count == 1, "inputs: CompositeSessions 2..60");
		Check(_Ps16Rules.InputProblems(5, 1, 0, 0, 0.7, 0.7, 0, 0, 1, 1, 0).Count == 1 && _Ps16Rules.InputProblems(5, 13, 0, 0, 0.7, 0.7, 0, 0, 1, 1, 0).Count == 1 && _Ps16Rules.InputProblems(5, 12, 0, 0, 0.7, 0.7, 0, 0, 1, 1, 0).Count == 0, "inputs: ApproachBars 2..12");
		Check(_Ps16Rules.InputProblems(5, 6, -0.1, 0, 0.7, 0.7, 0, 0, 1, 1, 0).Count == 1 && _Ps16Rules.InputProblems(5, 6, 0.5, 0.5, 0.7, 0.7, 0, 0, 1, 1, 0).Count == 0, "inputs: LvnWidthAtr >= 0 (0.5 pairing arm valid)");
		Check(_Ps16Rules.InputProblems(5, 6, 0, 0, 0, 0.7, 0, 0, 1, 1, 0).Count == 1 && _Ps16Rules.InputProblems(5, 6, 0, 0, 0.6, 0.8, 0, 0, 1, 1, 0).Count == 0, "inputs: SlowRangeAtr > 0 (the 0.6 / 0.8 sweep valid)");
		Check(_Ps16Rules.InputProblems(5, 6, 0, 0, 0.7, 0.7, double.NaN, 0, 1, 1, 0).Count == 1 && _Ps16Rules.InputProblems(5, 6, 0, 0, 0.7, 0.7, -0.5, 0.5, 1, 1, 0).Count == 0, "inputs: VolZMax any finite value");
		Check(_Ps16Rules.InputProblems(5, 6, 0, 0, 0.7, 0.7, 0, 0, -1, 1, 0).Count == 1 && _Ps16Rules.InputProblems(5, 6, 0, 0, 0.7, 0.7, 0, 0, 1, 1, 121).Count == 1 && _Ps16Rules.InputProblems(5, 6, 0, 0, 0.7, 0.7, 0, 0, 0, 0, 120).Count == 0, "inputs: StopBufferTicks >= 0, NewsExitMinutes 0..120");
		Check(_Ps16Rules.Hhmm(T(10, 5)) == "10:05" && _Ps16Rules.Num(double.NaN) == "NaN" && _Ps16Rules.Num(5004.25) == "5004.25", "formatting: invariant HH:mm and numbers");
		Check(_Ps16Rules.PastOpeningBlock(T(9, 45)) && !_Ps16Rules.PastOpeningBlock(T(9, 40)), "opening block: no entry before 09:45 ET");
	}

	/// <summary>ET close times of b1..bN for a rejection bar b0 closing at hh:mm.</summary>
	static TimeSpan[] Approach(int hh, int mm, int n)
	{
		var r = new TimeSpan[n];
		for (int k = 0; k < n; k++) r[k] = T(hh, mm) - TimeSpan.FromMinutes(5 * (k + 1));
		return r;
	}
	static DateTime[] Days(DateTime day, int n) { var r = new DateTime[n]; for (int k = 0; k < n; k++) r[k] = day; return r; }
}
