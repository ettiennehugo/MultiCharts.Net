using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Spec 16 sections 4, 5, 5a, 8 (pure rules): delta, the context filter long and short, the window, break / acceptance / failure levels, the AVWAP inputs,
// the touch zone, the HL / LH trigger, both stop modes and the cost floor, the target and no-target, expiry, the FAILED-BREAK label and the input validation.
static partial class Program
{
	static void Rules()
	{
		// Delta (section 4 step 2; locked section 14 item 3): max(2 ticks, 0.10 x ATR5).
		Check(Near(_Av11Rules.Delta(Tick, 4.0, 2, 0.10), 0.5), "delta: 2 ticks (0.5) beats 0.10 x ATR5 4.0 (0.4)");
		Check(Near(_Av11Rules.Delta(Tick, 8.0, 2, 0.10), 0.8), "delta: 0.10 x ATR5 8.0 (0.8) beats 2 ticks");
		Check(Near(_Av11Rules.Delta(Tick, 0, 2, 0.10), 0.5) && Near(_Av11Rules.Delta(Tick, double.NaN, 2, 0.10), 0.5), "delta: ATR5 not ready (0 / NaN) leaves the tick floor");
		Check(Near(_Av11Rules.Delta(Tick, 8.0, 0, 0.10), 0.8) && Near(_Av11Rules.Delta(Tick, 8.0, 2, 0), 0.5) && Near(_Av11Rules.Delta(Tick, 8.0, 0, 0), 0), "delta: DeltaMinTicks 0 or DeltaAtr 0 drop that term");
		Check(Near(_Av11Rules.TrueRange(10, 8, 9), 2) && Near(_Av11Rules.TrueRange(10, 8, 12), 4) && Near(_Av11Rules.TrueRange(10, 8, 5), 5), "ATR5 true range: max(H - L, |H - Cp|, |L - Cp|)");

		// Context (section 4 step 1; locked section 14 item 2).
		bool lo, so;
		Check(_Av11Rules.Context(true, false, 10, true, 1, 1, 1, out lo, out so) == null && lo && !so, "context: balanced, V +1 -> long candidate only");
		Check(_Av11Rules.Context(true, false, 10, true, -2, 1, 1, out lo, out so) == null && !lo && so, "context: balanced, V -2 -> short candidate only");
		Check(_Av11Rules.Context(true, false, 10, true, 0, 1, 1, out lo, out so) == "v-score" && !lo && !so, "context: V 0 with MinVScore 1 / 1 -> v-score (no candidate)");
		Check(_Av11Rules.Context(true, false, 10, true, 0, 0, 0, out lo, out so) == null && lo && so, "context: MinVScore 0 / 0 lets V 0 be both sides");
		Check(_Av11Rules.Context(true, false, 10, true, 2, 3, 1, out lo, out so) == "v-score" && !lo, "context: V +2 below MinVScoreLong 3 -> v-score");
		Check(_Av11Rules.Context(false, false, double.NaN, false, 0, 1, 1, out lo, out so) == "no-composite" && !lo && !so, "context: no composite -> no-composite");
		Check(_Av11Rules.Context(true, true, 10, true, 1, 1, 1, out lo, out so) == "composite-crosses-roll" && !lo, "context: a composite across a splice -> composite-crosses-roll");
		Check(_Av11Rules.Context(true, false, 10, false, 1, 1, 1, out lo, out so) == "not-balanced" && !lo, "context: IsBalanced false -> not-balanced");
		Check(_Av11Rules.Context(true, false, 0, true, 1, 1, 1, out lo, out so) == "not-balanced" && _Av11Rules.Context(true, false, -1, true, 1, 1, 1, out lo, out so) == "not-balanced", "context: W <= 0 -> not-balanced");

		// Window (section 4 steps 2 and 6): the 5-minute close time in [09:45, 14:30], both inclusive.
		Check(_Av11Rules.InWindow(Et(9, 45), 945, 1430) && _Av11Rules.InWindow(Et(14, 30), 945, 1430) && _Av11Rules.InWindow(Et(12, 0), 945, 1430), "window: 09:45 and 14:30 inclusive");
		Check(!_Av11Rules.InWindow(Et(9, 40), 945, 1430) && !_Av11Rules.InWindow(Et(14, 35), 945, 1430) && !_Av11Rules.InWindow(Et(3, 0), 945, 1430), "window: 09:40, 14:35 and overnight outside");

		// Break / acceptance / failure levels. VAH 5000, VAL 4990, delta 0.5.
		const double vah = 5000, val = 4990, d = 0.5;
		Check(_Av11Rules.Beyond(+1, 5000.75, vah, val, d) && !_Av11Rules.Beyond(+1, 5000.5, vah, val, d), "L beyond: close > VAH + delta strictly (5000.75 yes, 5000.5 no)");
		Check(_Av11Rules.Beyond(-1, 4989.25, vah, val, d) && !_Av11Rules.Beyond(-1, 4989.5, vah, val, d), "S beyond: close < VAL - delta strictly (4989.25 yes, 4989.5 no)");
		Check(_Av11Rules.Failed(+1, 4999.25, vah, val, d) && !_Av11Rules.Failed(+1, 4999.5, vah, val, d) && !_Av11Rules.Failed(+1, 5000, vah, val, d), "L failed: close < VAH - delta strictly (inside +/- delta is not a failure)");
		Check(_Av11Rules.Failed(-1, 4990.75, vah, val, d) && !_Av11Rules.Failed(-1, 4990.5, vah, val, d), "S failed: close > VAL + delta strictly");
		Check(!_Av11Rules.Beyond(+1, double.NaN, vah, val, d) && !_Av11Rules.Failed(+1, double.NaN, vah, val, d) && !_Av11Rules.Beyond(0, 6000, vah, val, d), "levels: NaN close or side 0 never qualify");
		Check(_Av11Rules.AcceptStep(1, +1, 5001, vah, val, d) == 2 && _Av11Rules.AcceptStep(1, +1, 5000.25, vah, val, d) == 0 && _Av11Rules.AcceptStep(3, -1, 4989, vah, val, d) == 4 && _Av11Rules.AcceptStep(3, -1, 4990, vah, val, d) == 0, "AcceptStep: beyond adds one, any other close resets (PS-01)");

		// AVWAP inputs (section 4 step 4).
		Check(Near(_Av11Rules.Typical(12, 6, 9), 9), "typical price (H + L + C) / 3");
		Check(Near(_Av11Rules.Weight(0), 1) && Near(_Av11Rules.Weight(-5), 1) && Near(_Av11Rules.Weight(double.NaN), 1) && Near(_Av11Rules.Weight(250), 250), "volume weight max(1, v): a zero-volume bar counts once");

		// Touch (section 4 step 5): low <= AVWAP + z sigma and high >= AVWAP - z sigma.
		Check(_Av11Rules.Touches(5004, 5001, 5000, 4, 0.25), "touch: low 5001 <= AVWAP + 0.25 x 4 (5001)");
		Check(!_Av11Rules.Touches(5004, 5001.25, 5000, 4, 0.25) && _Av11Rules.Touches(5004, 5001.25, 5000, 4, 0.5), "touch: low 5001.25 misses the 0.25 sigma zone, inside the 0.5 sigma sweep cell");
		Check(_Av11Rules.Touches(4999, 4995, 5000, 4, 0.25) && !_Av11Rules.Touches(4998.75, 4995, 5000, 4, 0.25), "touch: a bar below needs high >= AVWAP - z sigma (4999 yes, 4998.75 no)");
		Check(_Av11Rules.Touches(5000, 5000, 5000, 0, 0.25) && !_Av11Rules.Touches(5004, 5001, double.NaN, 4, 0.25), "touch: sigma 0 needs the AVWAP itself; NaN AVWAP never touches");

		// Pivot trigger (section 4 step 6, 5a).
		Check(_Av11Rules.PivotMatches(+1, false, EAv11PivotLabel.HL) && !_Av11Rules.PivotMatches(+1, false, EAv11PivotLabel.LH) && !_Av11Rules.PivotMatches(+1, true, EAv11PivotLabel.HL) && !_Av11Rules.PivotMatches(+1, false, EAv11PivotLabel.Other), "L trigger: only a pivot low labelled HL");
		Check(_Av11Rules.PivotMatches(-1, true, EAv11PivotLabel.LH) && !_Av11Rules.PivotMatches(-1, true, EAv11PivotLabel.HL) && !_Av11Rules.PivotMatches(-1, false, EAv11PivotLabel.LH), "S trigger: only a pivot high labelled LH");
		Check(Near(_Av11Rules.Trigger(+1, 5006, 5002, Tick), 5006.25) && Near(_Av11Rules.Trigger(-1, 5006, 5002, Tick), 5001.75), "entry: buy-stop 1 tick above the confirming high, sell-stop 1 tick below its low (locked item 6)");

		// Stops (section 5; locked item 4) and the cost floor.
		Check(Near(_Av11Rules.Stop(+1, false, 5002, 3, 1.0, vah, val, 10, 0.25), 4999) && Near(_Av11Rules.Stop(-1, false, 4988, 3, 1.0, vah, val, 10, 0.25), 4991), "AvwapSigma: AVWAP -/+ 1.0 sigma");
		Check(Near(_Av11Rules.Stop(+1, false, 5002, 3, 1.5, vah, val, 10, 0.25), 4997.5), "AvwapSigma: StopSigma 1.5");
		Check(Near(_Av11Rules.Stop(+1, true, 5002, 3, 1.0, vah, val, 10, 0.25), 4997.5) && Near(_Av11Rules.Stop(-1, true, 4988, 3, 1.0, vah, val, 10, 0.25), 4992.5), "VahMinusW: VAH - 0.25 W (short: VAL + 0.25 W)");
		Check(Near(_Av11Rules.Stop(+1, true, 5002, 3, 1.0, vah, val, 10, 0), vah), "VahMinusW: StopVahFrac 0 = the VAH itself");
		Check(Near(_Av11Rules.Widen(+1, 5006.25, 5004, 14 * Tick), 5002.75) && Near(_Av11Rules.Widen(+1, 5006.25, 4999, 14 * Tick), 4999), "L floor: a stop closer than 14 ticks widens to entry - 3.5; a wider stop is kept");
		Check(Near(_Av11Rules.Widen(-1, 4988.75, 4990, 14 * Tick), 4992.25) && Near(_Av11Rules.Widen(-1, 4988.75, 4995, 14 * Tick), 4995), "S floor: a stop closer than 14 ticks widens to entry + 3.5; a wider stop is kept");
		Check(Near(_Av11Rules.Widen(+1, 5006.25, 5006, 0), 5006) && Near(_Av11Rules.Widen(-1, 4988.75, 4989, 0), 4989), "no cost row (floor 0): the stop is unchanged (Ettienne 2026-12-20)");
		Check(_Av11Rules.StopValid(+1, 5006.25, 5003) && !_Av11Rules.StopValid(+1, 5006.25, 5006.25) && !_Av11Rules.StopValid(+1, 5006.25, 5007) && _Av11Rules.StopValid(-1, 4988, 4990) && !_Av11Rules.StopValid(-1, 4988, 4987) && !_Av11Rules.StopValid(+1, double.NaN, 5000), "stop validity: protective side only");

		// Target (section 5; locked item 5) and no-target.
		Check(Near(_Av11Rules.Target(+1, vah, val, 10, 1.0), 5010) && Near(_Av11Rules.Target(-1, vah, val, 10, 1.0), 4980) && Near(_Av11Rules.Target(+1, vah, val, 10, 0.5), 5005), "target: VAH + TargetW x W (short: VAL - TargetW x W)");
		Check(_Av11Rules.TargetOk(+1, 5010, 5006.25) && !_Av11Rules.TargetOk(+1, 5010, 5010) && !_Av11Rules.TargetOk(+1, 5010, 5011), "L no-target: the target must be above the planned entry");
		Check(_Av11Rules.TargetOk(-1, 4980, 4988.75) && !_Av11Rules.TargetOk(-1, 4980, 4980) && !_Av11Rules.TargetOk(-1, 4980, 4979) && !_Av11Rules.TargetOk(+1, double.NaN, 5000), "S no-target: the target must be below the planned entry");

		// Pending stop expiry (section 5; locked item 7): the 5-minute close time passes 14:30.
		Check(!_Av11Rules.Expired(Et(14, 30), 1430) && _Av11Rules.Expired(Et(14, 35), 1430) && !_Av11Rules.Expired(Et(11, 0), 1430) && _Av11Rules.Expired(Et(13, 5), 1300), "expiry: a 5-minute close after EntryValidUntilHHMM (14:30 rests, 14:35 cancels)");
		Check(_Av11Rules.ExitLabel("INVALIDATE") == "FAILED-BREAK" && _Av11Rules.ExitLabel("TARGET") == "TARGET" && _Av11Rules.ExitLabel("FLATBY") == "FLATBY", "exit label: INVALIDATE -> FAILED-BREAK (section 9)");
		Check(_Av11Rules.Hhmm(945) == Et(9, 45) && _Av11Rules.ValidHhmm(1430) && !_Av11Rules.ValidHhmm(1460) && !_Av11Rules.ValidHhmm(2400) && !_Av11Rules.ValidHhmm(-1), "HHMM helpers");
		Check(_Av11Rules.Num(1.5) == "1.5" && _Av11Rules.Num(double.NaN) == "NaN" && _Av11Rules.Num(double.PositiveInfinity) == "+inf", "Num formats invariantly");

		// Input validation (section 8.1 ranges).
		Func<List<string>> ok = () => Problems();
		Check(ok().Count == 0, "inputs: the locked defaults are valid (" + string.Join("; ", ok().ToArray()) + ")");
		Check(Problems(compositeSessions: 5).Count == 0 && Problems(compositeSessions: 4).Count == 1 && Problems(compositeSessions: 2).Count > 0, "inputs: CompositeSessions 3 or 5 only");
		Check(Problems(balanceOverlap: 1.0).Count == 0 && Problems(balanceOverlap: 0).Count == 1 && Problems(balanceOverlap: 60).Count == 1 && Problems(balanceOverlap: double.NaN).Count == 1, "inputs: BalanceOverlap in (0, 1] (fractions, never 0-100)");
		Check(Problems(minVLong: 0, minVShort: 3).Count == 0 && Problems(minVLong: 4).Count == 1 && Problems(minVShort: -1).Count == 1 && Problems(compositeSessions: 5, minVLong: 5).Count == 0, "inputs: MinVScoreLong / MinVScoreShort 0 to CompositeSessions");
		Check(Problems(acceptLong: 1).Count == 0 && Problems(acceptLong: 0).Count == 1 && Problems(acceptShort: 0).Count == 1, "inputs: AcceptCloses >= 1");
		Check(Problems(deltaTicksLong: 0).Count == 0 && Problems(deltaTicksLong: -1).Count == 1 && Problems(deltaTicksShort: -1).Count == 1 && Problems(deltaAtrLong: 0).Count == 0 && Problems(deltaAtrLong: -0.1).Count == 1 && Problems(deltaAtrShort: -0.1).Count == 1, "inputs: delta terms >= 0");
		Check(Problems(zoneLong: 0.5, zoneShort: 0.5).Count == 0 && Problems(zoneLong: 0).Count == 1 && Problems(zoneShort: -1).Count == 1, "inputs: ZoneSigma > 0 (sweep {0.25, 0.5})");
		Check(Problems(stopSigmaLong: 0).Count == 1 && Problems(stopSigmaShort: 0).Count == 1 && Problems(stopFracLong: 0).Count == 0 && Problems(stopFracLong: -0.1).Count == 1 && Problems(stopFracShort: -0.1).Count == 1, "inputs: StopSigma > 0, StopVahFrac >= 0");
		Check(Problems(targetWLong: 0).Count == 1 && Problems(targetWShort: -1).Count == 1 && Problems(targetWLong: 2).Count == 0, "inputs: TargetW > 0");
		Check(Problems(validUntil: 1530).Count == 0 && Problems(validUntil: 945).Count == 1 && Problems(validUntil: 1531).Count == 1 && Problems(validUntil: 1275).Count == 1, "inputs: EntryValidUntilHHMM valid HHMM in (0945, 1530]");
		Check(Problems(windowStart: 930).Count == 0 && Problems(windowStart: 929).Count == 1 && Problems(windowStart: 1430).Count >= 1 && Problems(windowStart: 1159).Count == 0 && Problems(windowStart: 1170).Count == 1, "inputs: WindowStartHHMM valid HHMM in [0930, 1430)");
		Check(Problems(windowEnd: 1530).Count == 0 && Problems(windowEnd: 945).Count == 1 && Problems(windowEnd: 1600).Count == 1 && Problems(windowStart: 1200, windowEnd: 1100).Count == 1, "inputs: WindowEndHHMM valid HHMM in (0945, 1530] and after the start");
		Check(Problems(newsExit: 120).Count == 0 && Problems(newsExit: 121).Count == 1 && Problems(newsExit: -1).Count == 1 && Problems(noEntry: 0).Count == 0 && Problems(noEntry: -1).Count == 1, "inputs: NewsExitMinutes 0-120, NoEntryMinutesBeforeFlat >= 0");
	}

	static List<string> Problems(int compositeSessions = 3, double balanceOverlap = 0.6, int minVLong = 1, int minVShort = 1, int acceptLong = 2, int acceptShort = 2,
		int deltaTicksLong = 2, int deltaTicksShort = 2, double deltaAtrLong = 0.10, double deltaAtrShort = 0.10, double zoneLong = 0.25, double zoneShort = 0.25,
		double stopSigmaLong = 1.0, double stopSigmaShort = 1.0, double stopFracLong = 0.25, double stopFracShort = 0.25, double targetWLong = 1.0, double targetWShort = 1.0,
		int validUntil = 1430, int windowStart = 945, int windowEnd = 1430, int newsExit = 0, int noEntry = 25)
	{
		return _Av11Rules.InputProblems(compositeSessions, balanceOverlap, minVLong, minVShort, acceptLong, acceptShort, deltaTicksLong, deltaTicksShort, deltaAtrLong, deltaAtrShort,
			zoneLong, zoneShort, stopSigmaLong, stopSigmaShort, stopFracLong, stopFracShort, targetWLong, targetWShort, validUntil, windowStart, windowEnd, newsExit, noEntry);
	}
}
