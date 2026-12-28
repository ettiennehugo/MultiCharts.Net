using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// _Ps21Rules (spec 32 sections 3, 4, 5, 5a, 8.1): the touch window, delta, the touch, the rejection, the stop, the floor, the 1 R target, ATR5 and the inputs.
static partial class Program
{
	static TimeSpan T(int h, int m) { return new TimeSpan(h, m, 0); }

	static void Rules()
	{
		// TouchStartHHMM (section 8.1): 0930..1530, minutes 0..59; anything else throws at StartCalc.
		Check(_Ps21Rules.TouchStartValid(945) && _Ps21Rules.TouchStartValid(930) && _Ps21Rules.TouchStartValid(1530) && _Ps21Rules.TouchStartValid(1000), "TouchStartHHMM: 0945, 0930, 1530 and 1000 are valid");
		Check(!_Ps21Rules.TouchStartValid(929) && !_Ps21Rules.TouchStartValid(1531) && !_Ps21Rules.TouchStartValid(960) && !_Ps21Rules.TouchStartValid(1075) && !_Ps21Rules.TouchStartValid(0) && !_Ps21Rules.TouchStartValid(-945),
			"TouchStartHHMM: 0929, 1531, 0960, 1075, 0 and negative are invalid");
		Check(_Ps21Rules.HhmmToSpan(945) == T(9, 45) && _Ps21Rules.HhmmToSpan(1530) == T(15, 30), "TouchStartHHMM: HHMM to an ET time of day");

		// Touch window (section 4 step 2, section 14 item 5): ET close in [09:45, 16:00] with the cut-off open; RTH by close time, never IsRth().
		TimeSpan st = T(9, 45);
		Check(!_Ps21Rules.InTouchWindow(T(9, 44), st, true) && _Ps21Rules.InTouchWindow(T(9, 45), st, true), "window: the 09:45 boundary is inside, 09:44 outside (09:30-09:45 block kept)");
		Check(_Ps21Rules.InTouchWindow(T(15, 30), st, true) && !_Ps21Rules.InTouchWindow(T(15, 31), st, false), "window: the entry cut-off (entryOpen false) ends the window");
		Check(!_Ps21Rules.InTouchWindow(T(16, 1), st, true) && !_Ps21Rules.InTouchWindow(T(19, 0), st, true) && !_Ps21Rules.InTouchWindow(T(3, 0), st, true), "window: overnight bars (entryOpen true after 18:00 ET) are outside");
		Check(!_Ps21Rules.InTouchWindow(T(9, 30), T(9, 30), true) && _Ps21Rules.InTouchWindow(T(9, 31), T(9, 30), true), "window: TouchStartHHMM 0930 starts with the 09:31 close (strictly after 09:30)");

		// Delta (section 4 step 4, catalogue 2.1): max(2 ticks, 0.10 x ATR5), NaN in warm-up.
		Check(Near(_Ps21Rules.Delta(2, 0.10, Tick, 4), 0.5), "delta: ATR5 4 -> max(0.5, 0.4) = 0.5 (2 ticks)");
		Check(Near(_Ps21Rules.Delta(2, 0.10, Tick, 10), 1.0), "delta: ATR5 10 -> max(0.5, 1.0) = 1.0 (the ATR part)");
		Check(Near(_Ps21Rules.Delta(2, 0.10, Tick, 5), 0.5), "delta: ATR5 5 -> both parts 0.5 (boundary)");
		Check(double.IsNaN(_Ps21Rules.Delta(2, 0.10, Tick, double.NaN)), "delta: NaN while ATR5 is in warm-up");
		Check(Near(_Ps21Rules.Delta(0, 0, Tick, 7), 0) && Near(_Ps21Rules.Delta(-3, 0, Tick, 7), 0), "delta: 0 ticks and 0 x ATR5 give 0 (a negative tick count acts as 0)");

		// Touch (section 4 step 4 / 5a): long Low <= lv + delta, short High >= lv - delta; exactly lv + delta counts.
		double lv = 5000, eps = _Ps21Rules.Eps(Tick);
		Check(_Ps21Rules.Touched(+1, lv, 0.5, 5003, 5000.5, eps) && !_Ps21Rules.Touched(+1, lv, 0.5, 5003, 5000.75, eps), "L touch: Low exactly lv + delta (5000.5) counts, one tick above does not");
		Check(_Ps21Rules.Touched(-1, lv, 0.5, 4999.5, 4997, eps) && !_Ps21Rules.Touched(-1, lv, 0.5, 4999.25, 4997, eps), "S touch: High exactly lv - delta (4999.5) counts, one tick below does not");
		Check(_Ps21Rules.Touched(+1, lv, 0.5, 5003, 4990, eps) && _Ps21Rules.Touched(-1, lv, 0.5, 5010, 4997, eps), "touch: a bar through the level is a touch");
		Check(!_Ps21Rules.Touched(0, lv, 0.5, 5003, 4990, eps) && !_Ps21Rules.Touched(+1, lv, double.NaN, 5003, 4990, eps), "touch: no side or a NaN delta is never a touch");
		double atrDelta = _Ps21Rules.Delta(2, 0.10, Tick, 7.3);   // 0.73, off the tick grid
		Check(_Ps21Rules.Touched(+1, lv, atrDelta, 5002, lv + atrDelta, eps) && !_Ps21Rules.Touched(+1, lv, atrDelta, 5002, lv + atrDelta + Tick, eps), "L touch: Low at lv + 0.10 x ATR5 (off the tick grid) counts");

		// Traded-through test (section 3, Rev 1.2 R1): Low - eps <= price <= High + eps, eps = tick x 1e-6; exact touches on CL / GC survive rounding.
		double gcTick = 0.1, gcLevel = 20003 * gcTick, clTick = 0.01, clLevel = 7123 * clTick;
		Check(_Ps21Rules.Traded(gcLevel, 2000.3, 2000.3, _Ps21Rules.Eps(gcTick)) && _Ps21Rules.Traded(clLevel, 71.23, 71.2, _Ps21Rules.Eps(clTick)), "traded: a GC / CL level built as k x tick (" + gcLevel.ToString("R") + ", " + clLevel.ToString("R") + ") counts on an exact touch");
		Check(!_Ps21Rules.Traded(gcLevel, 2000.2, 2000.0, _Ps21Rules.Eps(gcTick)) && !_Ps21Rules.Traded(clLevel, 71.30, 71.24, _Ps21Rules.Eps(clTick)), "traded: one tick away is not traded");
		Check(_Ps21Rules.Traded(5000, 5000, 4999, eps) && _Ps21Rules.Traded(5000, 5001, 5000, eps) && !_Ps21Rules.Traded(5000, 4999.75, 4999, eps), "traded: High or Low exactly at the level counts");
		Check(Near(_Ps21Rules.Eps(Tick), 0.25e-6, 1e-15), "eps = tick x 1e-6");

		// Side (section 4 step 3): previous close above = long (support), below = short, equal = skip.
		Check(_Ps21Rules.SideOf(5001, 5000) == 1 && _Ps21Rules.SideOf(4999, 5000) == -1 && _Ps21Rules.SideOf(5000, 5000) == 0 && _Ps21Rules.SideOf(double.NaN, 5000) == 0, "side: above long, below short, equal skip");

		// Rejection (section 4 step 5 / 5a): strictly back on the approach side; a close equal to the level is not a rejection.
		Check(_Ps21Rules.Rejected(+1, 5000.25, 5000) && !_Ps21Rules.Rejected(+1, 5000, 5000) && !_Ps21Rules.Rejected(+1, 4999.75, 5000), "L rejection: c5 > lv only (equal is not a rejection)");
		Check(_Ps21Rules.Rejected(-1, 4999.75, 5000) && !_Ps21Rules.Rejected(-1, 5000, 5000) && !_Ps21Rules.Rejected(-1, 5000.25, 5000), "S rejection: c5 < lv only (equal is not a rejection)");
		Check(!_Ps21Rules.Rejected(0, 5001, 5000), "rejection: no side never confirms");

		// Stop (section 5, section 14 item 4): 1 tick beyond the level, widened to the cost floor (ES 14 ticks = 3.5 points).
		Check(Near(_Ps21Rules.StopLevel(+1, 5000, 1, Tick), 4999.75) && Near(_Ps21Rules.StopLevel(-1, 5000, 1, Tick), 5000.25), "stop: level -/+ 1 tick");
		Check(Near(_Ps21Rules.StopLevel(+1, 5000, 0, Tick), 5000) && Near(_Ps21Rules.StopLevel(+1, 5000, -2, Tick), 5000), "stop: a 0 (or negative) buffer sits on the level");
		Check(Near(_Ps21Rules.Widen(+1, 5002, 4999.75, 14 * Tick), 4998.5) && Near(_Ps21Rules.Widen(-1, 4998, 5000.25, 14 * Tick), 5001.5), "floor: a 2.25-point stop widens to 14 ticks (3.5 points) from the entry");
		Check(Near(_Ps21Rules.Widen(+1, 5005, 4999.75, 14 * Tick), 4999.75) && Near(_Ps21Rules.Widen(-1, 4995, 5000.25, 14 * Tick), 5000.25), "floor: a stop already beyond the floor is unchanged");
		Check(Near(_Ps21Rules.Widen(+1, 5002, 4999.75, 0), 4999.75), "floor: no cost row (floor 0) leaves the stop unchanged");
		Check(_Ps21Rules.StopOk(+1, 5000, 4999.75, Tick) && !_Ps21Rules.StopOk(+1, 5000, 5000, Tick) && !_Ps21Rules.StopOk(+1, 5000, 5000.25, Tick), "L stop-beyond-entry: at least 1 tick below the entry");
		Check(_Ps21Rules.StopOk(-1, 5000, 5000.25, Tick) && !_Ps21Rules.StopOk(-1, 5000, 5000, Tick) && !_Ps21Rules.StopOk(-1, 5000, double.NaN, Tick), "S stop-beyond-entry: at least 1 tick above the entry");

		// Target (section 5): TargetR x R from the planned entry, R = planned entry - widened stop.
		Check(Near(_Ps21Rules.Target(+1, 5002, 4998.5, 1.0), 5005.5) && Near(_Ps21Rules.Target(-1, 4998, 5001.5, 1.0), 4994.5), "target: 1 R from the widened stop (3.5 points)");
		Check(Near(_Ps21Rules.TargetDistance(5002, 4998.5, 2.0), 7.0) && Near(_Ps21Rules.Target(+1, 5002, 4998.5, 0.5), 5003.75), "target: TargetR 2.0 / 0.5 scales R");

		// Side filter (section 4 step 9).
		Check(_Ps21Rules.SideBlocked(true, false, -1) && !_Ps21Rules.SideBlocked(true, false, +1) && _Ps21Rules.SideBlocked(false, true, +1) && !_Ps21Rules.SideBlocked(false, false, -1), "Side: LongOnly blocks a short, ShortOnly a long, Both none");

		// ATR5 (section 3, G9): simple mean of 14 closed 5-minute true ranges; a gap or the halt uses high - low of bar k.
		DateTime t0 = new DateTime(2024, 6, 3, 10, 0, 0);
		Check(_Ps21Rules.Contiguous(t0, t0.AddMinutes(-5)) && !_Ps21Rules.Contiguous(t0, t0.AddMinutes(-10)) && !_Ps21Rules.Contiguous(new DateTime(2024, 6, 3, 18, 5, 0), new DateTime(2024, 6, 3, 17, 0, 0)), "ATR5: bars exactly 5 minutes apart are contiguous; the 17:00-18:00 halt is not");
		Check(Near(_Ps21Rules.TrueRange5(5010, 5000, 4990, true), 20) && Near(_Ps21Rules.TrueRange5(5010, 5000, 4990, false), 10) && Near(_Ps21Rules.TrueRange5(5010, 5000, double.NaN, true), 10), "ATR5: true range with the previous close; across a gap high - low");
		double[] tr = new double[14]; for (int i = 0; i < 14; i++) tr[i] = i + 1;
		Check(Near(_Ps21Rules.MeanAtr(tr), 7.5), "ATR5: simple mean of 14 true ranges");
		tr[5] = double.NaN;
		Check(double.IsNaN(_Ps21Rules.MeanAtr(tr)) && double.IsNaN(_Ps21Rules.MeanAtr(new double[13])) && double.IsNaN(_Ps21Rules.MeanAtr(null)), "ATR5: NaN in warm-up (a NaN value or fewer than 14)");

		// Inputs (section 8.1).
		Check(_Ps21Rules.InputProblems(20, 0.10, 0.10, 2, 2, 1, 1, 1.0, 1.0, 0).Count == 0, "inputs: the defaults are valid");
		Check(_Ps21Rules.InputProblems(1, 0, 0, 0, 0, 0, 0, 0.1, 0.1, 120).Count == 0 && _Ps21Rules.InputProblems(60, 0, 0, 0, 0, 0, 0, 5, 5, 0).Count == 0, "inputs: the range ends (MaxAgeSessions 1 / 60, 0 deltas and buffers, NewsExitMinutes 120) are valid");
		Check(_Ps21Rules.InputProblems(0, 0.10, 0.10, 2, 2, 1, 1, 1, 1, 0).Count == 1 && _Ps21Rules.InputProblems(61, 0.10, 0.10, 2, 2, 1, 1, 1, 1, 0).Count == 1, "inputs: MaxAgeSessions 0 / 61 are invalid");
		Check(_Ps21Rules.InputProblems(20, -0.1, 0.10, 2, 2, 1, 1, 1, 1, 0).Count == 1 && _Ps21Rules.InputProblems(20, 0.1, double.NaN, 2, 2, 1, 1, 1, 1, 0).Count == 1 && _Ps21Rules.InputProblems(20, 0.1, double.PositiveInfinity, 2, 2, 1, 1, 1, 1, 0).Count == 1, "inputs: a negative / NaN / infinite DeltaAtr is invalid");
		Check(_Ps21Rules.InputProblems(20, 0.1, 0.1, -1, 2, 1, 1, 1, 1, 0).Count == 1 && _Ps21Rules.InputProblems(20, 0.1, 0.1, 2, 2, 1, -1, 1, 1, 0).Count == 1, "inputs: a negative DeltaMinTicks / StopBufferTicks is invalid");
		Check(_Ps21Rules.InputProblems(20, 0.1, 0.1, 2, 2, 1, 1, 0, 1, 0).Count == 1 && _Ps21Rules.InputProblems(20, 0.1, 0.1, 2, 2, 1, 1, 1, -1, 0).Count == 1, "inputs: TargetR must be > 0");
		Check(_Ps21Rules.InputProblems(20, 0.1, 0.1, 2, 2, 1, 1, 1, 1, -1).Count == 1 && _Ps21Rules.InputProblems(20, 0.1, 0.1, 2, 2, 1, 1, 1, 1, 121).Count == 1, "inputs: NewsExitMinutes outside 0..120 is invalid");

		// Formatting.
		Check(_Ps21Rules.Hhmm(T(9, 45)) == "09:45" && _Ps21Rules.Num(double.NaN) == "NaN" && _Ps21Rules.Num(5000.25) == "5000.25", "logging: invariant HH:mm and numbers");
	}
}
