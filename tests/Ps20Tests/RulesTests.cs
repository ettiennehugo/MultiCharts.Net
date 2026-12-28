using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using PowerLanguage.Function;

// _Ps20Rules (spec 20 sections 4, 5, 5a, 8): the open bar (B1), the scan window (B3), the zone pick (side from the value area, nearest to the close, ties to
// the larger zone), the entry bands and their edges (I4), the pivot classification (post-latch only, I1), the trigger, stop, floor, target, no-target,
// trigger-passed (I3), the opening block, the expiry, Side, EX-05, HH:mm formatting (I8) and the input validation.
static partial class Program
{
	static readonly DateTime Latch = new DateTime(2024, 6, 4, 10, 0, 0);
	static double[] Run(double lo, double hi) { return new[] { lo, hi }; }

	static void Rules()
	{
		// Section 4 step 1 (B1): m_open is the first RTH value bar with ET close strictly after 09:30 and Session.rthOpen > 0 (the 09:31 bar).
		Check(!_Ps20Rules.OpenBar(true, Et(9, 30), 5006), "B1: the 09:30 bar (09:29-09:30) never sets m_open, even with rthOpen set");
		Check(!_Ps20Rules.OpenBar(true, Et(9, 31), 0), "B1: no open while Session.rthOpen is 0");
		Check(_Ps20Rules.OpenBar(true, Et(9, 31), 5006), "B1: the 09:31 bar sets m_open");
		Check(!_Ps20Rules.OpenBar(false, Et(9, 31), 5006), "B1: not an RTH value bar (holiday) never opens the day");

		// Section 4 step 2 (B3, locked items 2 and 9): the scan window [ZoneStartHHMM, ZoneEndHHMM] on 5-minute closes.
		Check(!_Ps20Rules.InScanWindow(Et(9, 35), 1000, 1200) && !_Ps20Rules.InScanWindow(Et(9, 55), 1000, 1200), "B3: 09:35 and 09:55 5-minute closes are not scanned (opening wicks never latch)");
		Check(_Ps20Rules.InScanWindow(Et(10, 0), 1000, 1200), "B3: the 10:00 close is scanned (inclusive start)");
		Check(_Ps20Rules.InScanWindow(Et(12, 0), 1000, 1200) && !_Ps20Rules.InScanWindow(Et(12, 5), 1000, 1200), "12:00 deadline: the 12:00 close is scanned, 12:05 is not");
		Check(!_Ps20Rules.InScanWindow(Et(10, 25), 1030, 1200) && _Ps20Rules.InScanWindow(Et(10, 30), 1030, 1200), "ZoneStartHHMM 1030 (post-IB sweep note) starts at the 10:30 close");
		Check(!_Ps20Rules.PastZoneEnd(Et(12, 0), 1200) && _Ps20Rules.PastZoneEnd(Et(12, 1), 1200), "no-zone: a Data1 close after 12:00 with no latch");

		// Section 4 step 2 / 5a: the zone side from the value area, nearest to the close, ties to the larger zone.
		const double val = 5004, vah = 5012;
		int side; double lo, hi;
		Check(_Ps20Rules.PickZone(new List<double[]> { Run(5000, 5002) }, null, val, vah, 5006, out side, out lo, out hi) && side == 1 && Near(lo, 5000) && Near(hi, 5002), "zone: a run below VAL with the close above it is a long (low tail) zone");
		Check(_Ps20Rules.PickZone(null, new List<double[]> { Run(5018, 5020) }, val, vah, 5010, out side, out lo, out hi) && side == -1 && Near(lo, 5018) && Near(hi, 5020), "zone: a run above VAH with the close below it is a short (high tail) zone");
		Check(!_Ps20Rules.PickZone(new List<double[]> { Run(5000, 5002) }, null, val, vah, 5001, out side, out lo, out hi) && side == 0, "zone: a low tail with the close inside it (not above the run high) is no candidate");
		Check(!_Ps20Rules.PickZone(new List<double[]> { Run(5000, 5002) }, null, val, vah, 5002, out side, out lo, out hi), "zone: the close exactly at the run high is not above it");
		Check(!_Ps20Rules.PickZone(null, new List<double[]> { Run(5018, 5020) }, val, vah, 5018, out side, out lo, out hi), "zone: the close exactly at the short run low is not below it");
		Check(!_Ps20Rules.PickZone(new List<double[]> { Run(5003, 5004) }, null, val, vah, 5006, out side, out lo, out hi), "zone: a long run must sit strictly below VAL (run high = VAL is not a tail)");
		Check(!_Ps20Rules.PickZone(new List<double[]> { Run(5014, 5016) }, new List<double[]> { Run(4998, 5000) }, val, vah, 5006, out side, out lo, out hi), "zone: a run above VAH is never a long, below VAL never a short");
		Check(_Ps20Rules.PickZone(new List<double[]> { Run(4990, 4993), Run(4998, 5001) }, null, val, vah, 5006, out side, out lo, out hi) && Near(lo, 4998) && Near(hi, 5001), "zone: nearest to the close wins (4998-5001 over the lower 4990-4993, not the port's first run)");
		Check(_Ps20Rules.PickZone(new List<double[]> { Run(4998, 5001) }, new List<double[]> { Run(5014, 5016) }, val, vah, 5008, out side, out lo, out hi) && side == -1, "zone: a short candidate nearer to the close (6 vs 7) beats the long one");
		Check(_Ps20Rules.PickZone(new List<double[]> { Run(4999, 5002) }, new List<double[]> { Run(5014, 5015) }, val, vah, 5008, out side, out lo, out hi) && side == 1 && Near(lo, 4999), "zone: equal distance (6 / 6) goes to the larger zone (3 points vs 1)");
		Check(_Ps20Rules.PickZone(new List<double[]> { Run(5000, 5002) }, new List<double[]> { Run(5014, 5016) }, val, vah, 5008, out side, out lo, out hi) && side == 1, "zone: equal distance and equal height keeps the first found (the long run)");
		Check(!_Ps20Rules.PickZone(new List<double[]>(), new List<double[]>(), val, vah, 5006, out side, out lo, out hi) && !_Ps20Rules.PickZone(null, null, val, vah, 5006, out side, out lo, out hi), "zone: no runs, no candidate");
		Check(!_Ps20Rules.PickZone(new List<double[]> { Run(5000, 5002) }, null, double.NaN, vah, 5006, out side, out lo, out hi), "zone: no value area, no candidate");

		// Section 4 step 4 / 5a (locked item 4, I4): the entry bands and their edges. Zone 5000-5002, mid 5001; short zone 5018-5020, mid 5019.
		Check(_Ps20Rules.InBand(1, false, 5001, 5000, 5002, 2, Tick) && _Ps20Rules.InBand(1, false, 5002, 5000, 5002, 2, Tick), "L UpperHalf: mid and zone high are inside (inclusive)");
		Check(!_Ps20Rules.InBand(1, false, 5000.75, 5000, 5002, 2, Tick) && !_Ps20Rules.InBand(1, false, 5002.25, 5000, 5002, 2, Tick), "L UpperHalf: 1 tick below mid (lower half) and 1 tick above the zone high are outside");
		Check(_Ps20Rules.InBand(1, true, 5001.5, 5000, 5002, 2, Tick) && _Ps20Rules.InBand(1, true, 5002.5, 5000, 5002, 2, Tick), "L TopOfZone: zH - 2 ticks and zH + 2 ticks are inside");
		Check(!_Ps20Rules.InBand(1, true, 5001.25, 5000, 5002, 2, Tick) && !_Ps20Rules.InBand(1, true, 5002.75, 5000, 5002, 2, Tick) && !_Ps20Rules.InBand(1, true, 5001, 5000, 5002, 2, Tick), "L TopOfZone: zH - 3 ticks, zH + 3 ticks and the mid ([mid, zH - 2 ticks)) are outside");
		Check(_Ps20Rules.InBand(1, true, 5002, 5000, 5002, 0, Tick) && !_Ps20Rules.InBand(1, true, 5001.75, 5000, 5002, 0, Tick), "L TopOfZone with TopTicksLong 0: only the zone high itself");
		Check(_Ps20Rules.InBand(-1, false, 5018, 5018, 5020, 2, Tick) && _Ps20Rules.InBand(-1, false, 5019, 5018, 5020, 2, Tick) && !_Ps20Rules.InBand(-1, false, 5019.25, 5018, 5020, 2, Tick) && !_Ps20Rules.InBand(-1, false, 5017.75, 5018, 5020, 2, Tick),
			"S UpperHalf mirror: [zL, mid] inside; (mid, zH] and below zL outside");
		Check(_Ps20Rules.InBand(-1, true, 5017.5, 5018, 5020, 2, Tick) && _Ps20Rules.InBand(-1, true, 5018.5, 5018, 5020, 2, Tick) && !_Ps20Rules.InBand(-1, true, 5018.75, 5018, 5020, 2, Tick) && !_Ps20Rules.InBand(-1, true, 5017.25, 5018, 5020, 2, Tick),
			"S TopOfZone mirror: zL +/- 2 ticks inside, 3 ticks outside");

		// Section 4 step 3 / 5a: beyond the far edge.
		Check(_Ps20Rules.BeyondFarEdge(1, 4999.75, 5000, 5002) && !_Ps20Rules.BeyondFarEdge(1, 5000, 5000, 5002), "L far edge: below zL (strict)");
		Check(_Ps20Rules.BeyondFarEdge(-1, 5020.25, 5018, 5020) && !_Ps20Rules.BeyondFarEdge(-1, 5020, 5018, 5020), "S far edge: above zH (strict)");

		// Pivot classification (I1, I4).
		DateTime after = Latch.AddMinutes(10), on = Latch, before = Latch.AddMinutes(-5), overnight = new DateTime(2024, 6, 4, 2, 0, 0);
		Func<int, bool, EPs20PivotLabel, DateTime, double, bool, EPs20Pivot> cls = (sd, isHigh, lab, t, px, top) => sd > 0
			? _Ps20Rules.Classify(sd, isHigh, lab, t, Latch, px, 5000, 5002, top, 2, Tick) : _Ps20Rules.Classify(sd, isHigh, lab, t, Latch, px, 5018, 5020, top, 2, Tick);
		Check(cls(1, false, EPs20PivotLabel.HL, after, 5001.5, false) == EPs20Pivot.Signal, "L: a post-latch HL in the upper half is the signal");
		Check(cls(1, false, EPs20PivotLabel.HL, on, 5001.5, false) == EPs20Pivot.PreLatch, "I1: an HL whose extreme is on the latch bar (not strictly after) is rejected");
		Check(cls(1, false, EPs20PivotLabel.HL, before, 5001.5, false) == EPs20Pivot.PreLatch && cls(1, false, EPs20PivotLabel.HL, overnight, 5001.5, false) == EPs20Pivot.PreLatch, "I1: pre-latch and overnight HLs are rejected");
		Check(cls(1, false, EPs20PivotLabel.Other, after, 4999.5, false) == EPs20Pivot.ZoneFilled && cls(1, false, EPs20PivotLabel.HL, after, 4999.75, false) == EPs20Pivot.ZoneFilled, "zone failure: a post-latch pivot low below zL (LL or HL) ends the day");
		Check(cls(1, false, EPs20PivotLabel.Other, before, 4999.5, false) == EPs20Pivot.PreLatch && cls(1, false, EPs20PivotLabel.Other, on, 4999.5, false) == EPs20Pivot.PreLatch, "I1: a pre-latch or latch-bar pivot below zL is not a zone failure");
		Check(cls(1, true, EPs20PivotLabel.LH, after, 5001.5, false) == EPs20Pivot.Ignore, "L: a pivot high is ignored by the long zone");
		Check(cls(1, false, EPs20PivotLabel.Other, after, 5001.5, false) == EPs20Pivot.NotLabel, "L: a post-latch LL in the band is not an HL");
		Check(cls(1, false, EPs20PivotLabel.HL, after, 5003, false) == EPs20Pivot.OutsideBand, "I4: an HL above the band keeps scanning");
		Check(cls(1, false, EPs20PivotLabel.HL, after, 5000.5, false) == EPs20Pivot.OutsideBand && cls(1, false, EPs20PivotLabel.HL, after, 5000, false) == EPs20Pivot.OutsideBand, "I4 UpperHalf: an HL in [zL, mid) keeps scanning (never zone-filled)");
		Check(cls(1, false, EPs20PivotLabel.HL, after, 5001, true) == EPs20Pivot.OutsideBand && cls(1, false, EPs20PivotLabel.HL, after, 5001.25, true) == EPs20Pivot.OutsideBand && cls(1, false, EPs20PivotLabel.HL, after, 5001.5, true) == EPs20Pivot.Signal,
			"I4 TopOfZone: [mid, zH - 2 ticks) keeps scanning; zH - 2 ticks qualifies");
		Check(cls(1, false, EPs20PivotLabel.HL, after, 5002.75, true) == EPs20Pivot.OutsideBand, "I4 TopOfZone: above zH + 2 ticks keeps scanning");
		Check(cls(-1, true, EPs20PivotLabel.LH, after, 5018.5, false) == EPs20Pivot.Signal && cls(-1, true, EPs20PivotLabel.LH, on, 5018.5, false) == EPs20Pivot.PreLatch, "S: a post-latch LH in the lower half is the signal; a latch-bar LH is rejected");
		Check(cls(-1, true, EPs20PivotLabel.Other, after, 5020.25, false) == EPs20Pivot.ZoneFilled && cls(-1, true, EPs20PivotLabel.Other, before, 5020.25, false) == EPs20Pivot.PreLatch, "S zone failure: a post-latch pivot high above zH; pre-latch is not");
		Check(cls(-1, true, EPs20PivotLabel.LH, after, 5019.5, false) == EPs20Pivot.OutsideBand && cls(-1, true, EPs20PivotLabel.LH, after, 5017.5, false) == EPs20Pivot.OutsideBand, "S I4: an LH in (mid, zH] or below the band keeps scanning");
		Check(cls(-1, false, EPs20PivotLabel.HL, after, 5018.5, false) == EPs20Pivot.Ignore, "S: a pivot low is ignored by the short zone");

		// Trigger, stop, floor, target.
		Check(Near(_Ps20Rules.Trigger(1, 5003.5, 5001.5, Tick), 5003.75) && Near(_Ps20Rules.Trigger(-1, 5018.5, 5016.5, Tick), 5016.25), "trigger: 1 tick beyond the confirming 5-minute bar");
		Check(Near(_Ps20Rules.ZoneStop(1, 5000, 5002, Tick), 4999.75) && Near(_Ps20Rules.ZoneStop(-1, 5018, 5020, Tick), 5020.25), "stop: zone low - 1 tick (short: zone high + 1 tick)");
		Check(Near(_Ps20Rules.Widen(1, 5003.75, 4999.75, 3.5), 4999.75) && Near(_Ps20Rules.Widen(1, 5003.75, 5001.75, 3.5), 5000.25), "L floor: a deeper zone stop is kept; a short one widens to the floor");
		Check(Near(_Ps20Rules.Widen(-1, 5016.25, 5017.25, 3.5), 5019.75) && Near(_Ps20Rules.Widen(1, 5003.75, 5001.75, 0), 5001.75), "S floor widens; floor 0 (no cost row) leaves the stop unchanged");
		Check(_Ps20Rules.StopValid(1, 5003.75, 4999.75) && !_Ps20Rules.StopValid(1, 5003.75, 5004) && _Ps20Rules.StopValid(-1, 5016.25, 5020.25) && !_Ps20Rules.StopValid(-1, 5016.25, double.NaN), "stop on the protective side");
		Check(Near(_Ps20Rules.Target(1, 5015, 2, 0.5), 5016) && Near(_Ps20Rules.Target(-1, 5003, 2, 0.5), 5002), "ZoneTarget: rthHigh + 0.5 x zone height (short: rthLow - 0.5 x height)");
		Check(_Ps20Rules.TargetOk(1, 5004, 5003.75, Tick) && !_Ps20Rules.TargetOk(1, 5003.875, 5003.75, Tick) && !_Ps20Rules.TargetOk(1, 5003, 5003.75, Tick), "L no-target: at least 1 tick above the planned entry");
		Check(_Ps20Rules.TargetOk(-1, 5016, 5016.25, Tick) && !_Ps20Rules.TargetOk(-1, 5016.25, 5016.25, Tick) && !_Ps20Rules.TargetOk(1, double.NaN, 5003.75, Tick), "S no-target: at least 1 tick below; NaN is no target");
		Check(_Ps20Rules.TriggerPassed(1, 5003.75, 5003.75) && !_Ps20Rules.TriggerPassed(1, 5003.5, 5003.75) && _Ps20Rules.TriggerPassed(-1, 5016.25, 5016.25) && !_Ps20Rules.TriggerPassed(-1, 5016.5, 5016.25), "I3: trigger-passed at or beyond the trigger");
		Check(_Ps20Rules.OpeningBlock(Et(9, 44)) && !_Ps20Rules.OpeningBlock(Et(9, 45)), "opening block: no stop before the 09:45 Data1 bar");
		Check(!_Ps20Rules.Expired(1, 2) && _Ps20Rules.Expired(2, 2), "expiry after EntryValidBars 5-minute closes from the first send");
		Check(!_Ps20Rules.SideOff(1, true, false) && _Ps20Rules.SideOff(-1, true, false) && _Ps20Rules.SideOff(1, false, true) && !_Ps20Rules.SideOff(-1, false, true), "Side: LongOnly blocks shorts, ShortOnly blocks longs");
		Check(_Ps20Rules.Ex05Pivot(1, false, EPs20PivotLabel.HL, Latch.AddMinutes(30), Latch.AddMinutes(25)) && !_Ps20Rules.Ex05Pivot(1, false, EPs20PivotLabel.HL, Latch.AddMinutes(20), Latch.AddMinutes(25)) && !_Ps20Rules.Ex05Pivot(1, true, EPs20PivotLabel.LH, Latch.AddMinutes(30), Latch.AddMinutes(25)),
			"EX-05: only an HL (short: LH) whose extreme is after the fill moves the trail");
		double tl, th; _Ps20Rules.Ex05Level(1, 5006, out tl, out th);
		Check(Near(tl, 5006) && double.IsPositiveInfinity(th), "EX-05 L: GxTrailLow = raw pivot, GxTrailHigh = +inf");
		_Ps20Rules.Ex05Level(-1, 5012, out tl, out th);
		Check(double.IsNegativeInfinity(tl) && Near(th, 5012), "EX-05 S: GxTrailHigh = raw pivot, GxTrailLow = -inf");

		// I8: invariant HH:mm even under a culture with a different time separator.
		CultureInfo prev = Thread.CurrentThread.CurrentCulture;
		try { Thread.CurrentThread.CurrentCulture = new CultureInfo("fi-FI"); Check(_Ps20Rules.Clock(Et(9, 5)) == "09:05" && _Ps20Rules.Num(5001.5) == "5001.5", "I8: Clock and Num are culture-invariant"); }
		finally { Thread.CurrentThread.CurrentCulture = prev; }
		Check(_Ps20Rules.Num(double.NaN) == "NaN" && _Ps20Rules.Num(double.PositiveInfinity) == "+inf", "Num: NaN / inf spelled out");
		Check(_Ps20Rules.ValidHhmm(1000) && !_Ps20Rules.ValidHhmm(1060) && !_Ps20Rules.ValidHhmm(2400) && !_Ps20Rules.ValidHhmm(-1), "ValidHhmm");

		// Section 8.1 input validation (StartCalc throws ArgumentException on any problem).
		Func<int, int, int, int, double, double, int, int, int, int, int, int, int> nBad = (zl, zs, tl2, ts, gl, gs, vl, vs, st, en, nw, ne) => _Ps20Rules.InputProblems(zl, zs, tl2, ts, gl, gs, vl, vs, st, en, nw, ne).Count;
		Check(nBad(4, 4, 2, 2, 0.5, 0.5, 2, 2, 1000, 1200, 0, 25) == 0, "inputs: the locked defaults are valid");
		Check(nBad(8, 8, 2, 2, 0.5, 0.5, 2, 2, 1030, 1200, 0, 25) == 0 && nBad(2, 40, 0, 8, 0.01, 3, 1, 12, 935, 1400, 120, 0) == 0, "inputs: the sweep cells and the range edges are valid");
		Check(nBad(1, 4, 2, 2, 0.5, 0.5, 2, 2, 1000, 1200, 0, 25) == 1 && nBad(4, 41, 2, 2, 0.5, 0.5, 2, 2, 1000, 1200, 0, 25) == 1, "inputs: ZoneMinTicks outside 2-40");
		Check(nBad(4, 4, -1, 2, 0.5, 0.5, 2, 2, 1000, 1200, 0, 25) == 1 && nBad(4, 4, 2, 9, 0.5, 0.5, 2, 2, 1000, 1200, 0, 25) == 1, "inputs: TopTicks outside 0-8");
		Check(nBad(4, 4, 2, 2, 0, 0.5, 2, 2, 1000, 1200, 0, 25) == 1 && nBad(4, 4, 2, 2, 0.5, double.NaN, 2, 2, 1000, 1200, 0, 25) == 1, "inputs: TargetZone must be > 0");
		Check(nBad(4, 4, 2, 2, 0.5, 0.5, 0, 2, 1000, 1200, 0, 25) == 1 && nBad(4, 4, 2, 2, 0.5, 0.5, 2, 13, 1000, 1200, 0, 25) == 1, "inputs: EntryValidBars outside 1-12");
		Check(nBad(4, 4, 2, 2, 0.5, 0.5, 2, 2, 930, 1200, 0, 25) == 1 && nBad(4, 4, 2, 2, 0.5, 0.5, 2, 2, 1200, 1200, 0, 25) == 1 && nBad(4, 4, 2, 2, 0.5, 0.5, 2, 2, 1065, 1200, 0, 25) == 1,
			"B3 inputs: ZoneStartHHMM below 0935, not before ZoneEndHHMM, or not a valid HHMM");
		Check(nBad(4, 4, 2, 2, 0.5, 0.5, 2, 2, 935, 945, 0, 25) >= 1 && nBad(4, 4, 2, 2, 0.5, 0.5, 2, 2, 1000, 1405, 0, 25) == 1 && nBad(4, 4, 2, 2, 0.5, 0.5, 2, 2, 935, 950, 0, 25) == 0, "inputs: ZoneEndHHMM in (0945, 1400]");
		Check(nBad(4, 4, 2, 2, 0.5, 0.5, 2, 2, 1000, 1200, 121, 25) == 1 && nBad(4, 4, 2, 2, 0.5, 0.5, 2, 2, 1000, 1200, 0, -1) == 1, "inputs: NewsExitMinutes 0-120, NoEntryMinutesBeforeFlat >= 0");
	}
}
