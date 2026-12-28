using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Spec 17 sections 3, 4, 5, 5a, 8 (pure rules): the ETH bar selection (09:30 included), typical price and weight, the day's filters long and short
// (warmup, prior-crosses-roll, open-outside-value, no-inventory, the inventory threshold and its sweep), the window edges 09:35 / 09:45, the lower high /
// higher low, the trigger, both stop modes, bad-stop (OvernightExtreme only), the cost floor, target-passed, expiry, the 10:15 time stop and its TIME label,
// Side and the input validation.
static partial class Program
{
	static void Rules()
	{
		TimeSpan rth = Et(9, 30);
		// ETH bar selection (section 3 / Rev 1.1 I7): evening bars of the prior calendar day and the morning bars up to and including 09:30.
		Check(_Ts06Rules.EthBar(false, false, Et(18, 1), rth), "ETH: the 18:01 evening bar (prior calendar day) is overnight");
		Check(_Ts06Rules.EthBar(false, false, Et(23, 59), rth), "ETH: the 23:59 evening bar is overnight");
		Check(_Ts06Rules.EthBar(false, true, Et(0, 0), rth) && _Ts06Rules.EthBar(false, true, Et(4, 0), rth), "ETH: the 00:00 and 04:00 bars of the trading day are overnight");
		Check(_Ts06Rules.EthBar(false, true, Et(9, 29), rth), "ETH: the 09:29 bar is overnight");
		Check(_Ts06Rules.EthBar(false, true, Et(9, 30), rth), "ETH: the 09:30 bar (09:29-09:30) is included (<= the RTH open, as Session.ethHigh / ethLow)");
		Check(!_Ts06Rules.EthBar(true, true, Et(9, 31), rth), "ETH: the 09:31 RTH value bar is not overnight");
		Check(!_Ts06Rules.EthBar(false, true, Et(16, 5), rth) && !_Ts06Rules.EthBar(false, true, Et(16, 59), rth), "ETH: the 16:05 / 16:59 post-RTH bars of the same day are not overnight");
		Check(!_Ts06Rules.EthBar(true, false, Et(10, 0), rth), "ETH: an RTH value bar is never overnight");

		// Typical price and weight (section 3).
		Check(Near(_Ts06Rules.Typical(10, 4, 7), 7), "typical (H + L + C) / 3");
		Check(Near(_Ts06Rules.Weight(0), 1) && Near(_Ts06Rules.Weight(double.NaN), 1) && Near(_Ts06Rules.Weight(-5), 1) && Near(_Ts06Rules.Weight(250), 250), "weight max(1, volume); zero / NaN volume counts once");
		Check(Near(_Ts06Rules.TrueRange(10, 8, 7), 3) && Near(_Ts06Rules.TrueRange(10, 8, 11), 3) && Near(_Ts06Rules.TrueRange(10, 8, 9), 2), "true range uses the prior close");

		// Context (section 4 step 2 / 5a). Prior VA 4990-5010, ATR20d 40 -> 0.3 x 40 = 12 points.
		int side;
		Check(_Ts06Rules.Context(true, false, 40, 4985, 5000, 5010, 4990, 0.3, 0.3, out side) == null && side == -1, "context short: rthOpen 5000 - V 4985 = 15 >= 12 (inventory long) -> short");
		Check(_Ts06Rules.Context(true, false, 40, 5015, 5000, 5010, 4990, 0.3, 0.3, out side) == null && side == +1, "context long mirror: V 5015 - rthOpen 5000 = 15 >= 12 (inventory short) -> long");
		Check(_Ts06Rules.Context(true, false, 40, 4988, 5000, 5010, 4990, 0.3, 0.3, out side) == null && side == -1, "context short: exactly 12 = 0.3 x ATR20d qualifies (>=)");
		Check(_Ts06Rules.Context(true, false, 40, 5012, 5000, 5010, 4990, 0.3, 0.3, out side) == null && side == +1, "context long: exactly 12 qualifies (>=)");
		Check(_Ts06Rules.Context(true, false, 40, 4988.25, 5000, 5010, 4990, 0.3, 0.3, out side) == "no-inventory" && side == 0, "context: 11.75 < 12 -> no-inventory");
		Check(_Ts06Rules.Context(true, false, 40, 5000, 5000, 5010, 4990, 0.3, 0.3, out side) == "no-inventory", "context: open at V -> no-inventory");
		// Sweep {0.3, 0.5}: 15 points qualifies at 0.3 (12) but not at 0.5 (20).
		Check(_Ts06Rules.Context(true, false, 40, 4985, 5000, 5010, 4990, 0.5, 0.5, out side) == "no-inventory", "context sweep: 15 points fails InventoryAtrShort 0.5 (20)");
		Check(_Ts06Rules.Context(true, false, 40, 4979, 5000, 5010, 4990, 0.5, 0.5, out side) == null && side == -1, "context sweep: 21 points passes InventoryAtrShort 0.5");
		// The pairs are independent per side.
		Check(_Ts06Rules.Context(true, false, 40, 4985, 5000, 5010, 4990, 0.5, 0.3, out side) == null && side == -1, "context pairs: InventoryAtrShort 0.3 decides the short side, InventoryAtrLong 0.5 ignored");
		Check(_Ts06Rules.Context(true, false, 40, 5015, 5000, 5010, 4990, 0.3, 0.5, out side) == null && side == +1, "context pairs: InventoryAtrLong 0.3 decides the long side, InventoryAtrShort 0.5 ignored");
		Check(_Ts06Rules.Context(true, false, 40, 5015, 5000, 5010, 4990, 0.5, 0.3, out side) == "no-inventory", "context pairs: InventoryAtrLong 0.5 (20) blocks a 15-point long");
		// Open location: inclusive edges.
		Check(_Ts06Rules.Context(true, false, 40, 4975, 4990, 5010, 4990, 0.3, 0.3, out side) == null && side == -1, "context: open exactly at prior VAL is inside");
		Check(_Ts06Rules.Context(true, false, 40, 5025, 5010, 5010, 4990, 0.3, 0.3, out side) == null && side == +1, "context: open exactly at prior VAH is inside");
		Check(_Ts06Rules.Context(true, false, 40, 4995, 5010.25, 5010, 4990, 0.3, 0.3, out side) == "open-outside-value" && side == 0, "context: open above VAH -> open-outside-value");
		Check(_Ts06Rules.Context(true, false, 40, 5005, 4989.75, 5010, 4990, 0.3, 0.3, out side) == "open-outside-value", "context: open below VAL -> open-outside-value");
		// Warm-up and roll.
		Check(_Ts06Rules.Context(false, false, 40, 4985, 5000, double.NaN, double.NaN, 0.3, 0.3, out side) == "warmup", "context: no prior RTH profile -> warmup");
		Check(_Ts06Rules.Context(true, false, double.NaN, 4985, 5000, 5010, 4990, 0.3, 0.3, out side) == "warmup", "context: ATR20d NaN (not warm) -> warmup");
		Check(_Ts06Rules.Context(true, false, 0, 4985, 5000, 5010, 4990, 0.3, 0.3, out side) == "warmup", "context: ATR20d 0 -> warmup");
		Check(_Ts06Rules.Context(true, false, 40, double.NaN, 5000, 5010, 4990, 0.3, 0.3, out side) == "warmup", "context: no ETH bars (V NaN) -> warmup");
		Check(_Ts06Rules.Context(true, false, 40, 4985, 0, 5010, 4990, 0.3, 0.3, out side) == "warmup", "context: RTH open unknown -> warmup");
		Check(_Ts06Rules.Context(true, true, 40, 4985, 5000, 5010, 4990, 0.3, 0.3, out side) == "prior-crosses-roll" && side == 0, "context: a prior profile across a splice -> prior-crosses-roll (no setup)");
		Check(_Ts06Rules.Context(true, true, 40, 4985, 5020, 5010, 4990, 0.3, 0.3, out side) == "prior-crosses-roll", "context: the roll test precedes the value test");

		// Window (section 4 step 3): [09:35, 09:45] inclusive.
		Check(!_Ts06Rules.InWindow(Et(9, 34), 935, 945), "window: 09:34 is before");
		Check(_Ts06Rules.InWindow(Et(9, 35), 935, 945), "window: 09:35 edge is in");
		Check(_Ts06Rules.InWindow(Et(9, 40), 935, 945), "window: 09:40 is in");
		Check(_Ts06Rules.InWindow(Et(9, 45), 935, 945), "window: 09:45 edge is in");
		Check(!_Ts06Rules.InWindow(Et(9, 46), 935, 945), "window: 09:46 is after");

		// Signal (section 4 step 4 / 5a).
		Check(_Ts06Rules.Signal(-1, 5001, 5002, 4998, 4999), "signal short: lower high High[0] 5001 < High[1] 5002");
		Check(!_Ts06Rules.Signal(-1, 5002, 5002, 4998, 4999) && !_Ts06Rules.Signal(-1, 5003, 5002, 4990, 4999), "signal short: an equal or higher high is not a lower high (the low is ignored)");
		Check(_Ts06Rules.Signal(+1, 5003, 5002, 5000, 4999), "signal long: higher low Low[0] 5000 > Low[1] 4999");
		Check(!_Ts06Rules.Signal(+1, 5003, 5002, 4999, 4999) && !_Ts06Rules.Signal(+1, 4990, 5002, 4998, 4999), "signal long: an equal or lower low is not a higher low (the high is ignored)");
		Check(!_Ts06Rules.Signal(0, 1, 2, 2, 1), "signal: no side, no signal");

		// Trigger (section 4 step 5 / 5a).
		Check(Near(_Ts06Rules.Trigger(-1, 5001, 4998, Tick), 4997.75), "trigger short: sell-stop 1 tick below the signal low");
		Check(Near(_Ts06Rules.Trigger(+1, 5003, 5000, Tick), 5003.25), "trigger long: buy-stop 1 tick above the signal high");

		// Stops (section 5 / 5a).
		Check(Near(_Ts06Rules.Stop(-1, false, 4997.75, 5012, 4970, 6, 0.5), 5012), "stop short OvernightExtreme: the ON high");
		Check(Near(_Ts06Rules.Stop(+1, false, 5003.25, 5040, 4990, 6, 0.5), 4990), "stop long OvernightExtreme: the ON low");
		Check(Near(_Ts06Rules.Stop(-1, true, 4997.75, 5012, 4970, 6, 0.5), 5000.75), "stop short Atr5: entry + 0.5 x ATR5 6 = 5000.75");
		Check(Near(_Ts06Rules.Stop(+1, true, 5003.25, 5040, 4990, 6, 0.5), 5000.25), "stop long Atr5: entry - 0.5 x ATR5 6 = 5000.25");
		Check(Near(_Ts06Rules.Stop(-1, true, 5000, 5012, 4970, 6, 1.0), 5006) && Near(_Ts06Rules.Stop(+1, true, 5000, 5012, 4970, 6, 1.0), 4994), "stop Atr5 scales with StopAtrShort / StopAtrLong");

		// bad-stop (section 5 R1): OvernightExtreme only.
		Check(!_Ts06Rules.BadStop(-1, false, 4997.75, 5012), "bad-stop short: ON high above the entry is fine");
		Check(_Ts06Rules.BadStop(-1, false, 4997.75, 4997.75) && _Ts06Rules.BadStop(-1, false, 4997.75, 4995), "bad-stop short: ON high at or below the planned entry -> bad-stop");
		Check(!_Ts06Rules.BadStop(+1, false, 5003.25, 4990), "bad-stop long: ON low below the entry is fine");
		Check(_Ts06Rules.BadStop(+1, false, 5003.25, 5003.25) && _Ts06Rules.BadStop(+1, false, 5003.25, 5010), "bad-stop long: ON low at or above the planned entry -> bad-stop");
		Check(_Ts06Rules.BadStop(-1, false, 4997.75, 0) && _Ts06Rules.BadStop(+1, false, 5003.25, double.NaN), "bad-stop: an unknown overnight extreme (0 / NaN) is bad-stop");
		Check(!_Ts06Rules.BadStop(-1, true, 4997.75, 4995) && !_Ts06Rules.BadStop(+1, true, 5003.25, 5010), "bad-stop never applies to StopMode Atr5 (measured from the entry)");

		// Cost floor (section 5): widened, never shrunk; 0 leaves the stop unchanged (no cost row).
		Check(Near(_Ts06Rules.Widen(-1, 4997.75, 4999, 14 * Tick), 5001.25), "floor short: a 1.25-point ON high stop widens to 14 ticks (5001.25)");
		Check(Near(_Ts06Rules.Widen(-1, 4997.75, 5012, 14 * Tick), 5012), "floor short: a wider ON high stop is kept");
		Check(Near(_Ts06Rules.Widen(+1, 5003.25, 5002, 14 * Tick), 4999.75), "floor long: a 1.25-point ON low stop widens to 14 ticks (4999.75)");
		Check(Near(_Ts06Rules.Widen(+1, 5003.25, 4990, 14 * Tick), 4990), "floor long: a wider ON low stop is kept");
		Check(Near(_Ts06Rules.Widen(-1, 4997.75, 4999, 0), 4999) && Near(_Ts06Rules.Widen(+1, 5003.25, 5002, 0), 5002), "floor 0 (no cost row): the stop is unchanged");
		Check(Near(_Ts06Rules.Widen(-1, 4997.75, 4998, 14 * Tick), 5001.25), "floor short Atr5: a small ATR5 stop is widened too");
		Check(_Ts06Rules.StopValid(-1, 4997.75, 5001.25) && !_Ts06Rules.StopValid(-1, 4997.75, 4997.75) && _Ts06Rules.StopValid(+1, 5003.25, 4990) && !_Ts06Rules.StopValid(+1, 5003.25, 5004) && !_Ts06Rules.StopValid(+1, double.NaN, 1), "stop valid: protective side only");

		// target-passed (section 4 step 5 / 5a).
		Check(_Ts06Rules.TargetOk(-1, 4985, 4997.75), "target short: V 4985 below the planned entry");
		Check(!_Ts06Rules.TargetOk(-1, 4997.75, 4997.75) && !_Ts06Rules.TargetOk(-1, 4999, 4997.75), "target short: V at or above the planned entry -> target-passed");
		Check(_Ts06Rules.TargetOk(+1, 5015, 5003.25), "target long: V 5015 above the planned entry");
		Check(!_Ts06Rules.TargetOk(+1, 5003.25, 5003.25) && !_Ts06Rules.TargetOk(+1, 5000, 5003.25) && !_Ts06Rules.TargetOk(+1, double.NaN, 5003.25), "target long: V at or below the entry (or unknown) -> target-passed");

		// Expiry (section 5 pending lifecycle): no send after the 09:45 bar.
		Check(!_Ts06Rules.Expired(Et(9, 45), 945), "expiry: the 09:45 bar may still send / re-send");
		Check(_Ts06Rules.Expired(Et(9, 46), 945), "expiry: the 09:46 bar cancels an unfilled stop");

		// Time stop (section 5; locked item 7).
		Check(!_Ts06Rules.TimeStopDue(Et(10, 14), 1015) && _Ts06Rules.TimeStopDue(Et(10, 15), 1015) && _Ts06Rules.TimeStopDue(Et(10, 16), 1015), "time stop: due on the first bar at or after 10:15 ET");
		Check(_Ts06Rules.ExitLabel("INVALIDATE", Et(10, 16), 1015) == "TIME", "exit label: an INVALIDATE close at or after 10:15 is TIME");
		Check(_Ts06Rules.ExitLabel("INVALIDATE", Et(10, 5), 1015) == "INVALIDATE", "exit label: an INVALIDATE before 10:15 passes through");
		Check(_Ts06Rules.ExitLabel("TARGET", Et(10, 0), 1015) == "TARGET" && _Ts06Rules.ExitLabel("STOP", Et(10, 20), 1015) == "STOP" && _Ts06Rules.ExitLabel("FLATBY", Et(15, 55), 1015) == "FLATBY", "exit label: other GX reasons pass through");

		// Side (section 4 step 8; locked item 3).
		Check(!_Ts06Rules.SideOff(+1, true, true) && !_Ts06Rules.SideOff(-1, true, true), "Side Both: both sides allowed");
		Check(!_Ts06Rules.SideOff(+1, true, false) && _Ts06Rules.SideOff(-1, true, false), "Side LongOnly: the short side is off");
		Check(_Ts06Rules.SideOff(+1, false, true) && !_Ts06Rules.SideOff(-1, false, true), "Side ShortOnly: the long side is off");

		// Input validation (section 8.1).
		Check(_Ts06Rules.InputProblems(0.3, 0.3, 0.5, 0.5, 935, 945, 1015, 0, 25).Count == 0, "inputs: the locked defaults are valid");
		Check(_Ts06Rules.InputProblems(0.5, 0.5, 0.5, 0.5, 935, 945, 1015, 120, 0).Count == 0, "inputs: sweep 0.5, NewsExitMinutes 120, cut-off 0 valid");
		Check(Has(_Ts06Rules.InputProblems(0, 0.3, 0.5, 0.5, 935, 945, 1015, 0, 25), "InventoryAtrLong"), "inputs: InventoryAtrLong 0 invalid");
		Check(Has(_Ts06Rules.InputProblems(0.3, -1, 0.5, 0.5, 935, 945, 1015, 0, 25), "InventoryAtrShort"), "inputs: InventoryAtrShort < 0 invalid");
		Check(Has(_Ts06Rules.InputProblems(0.3, 0.3, 0, 0.5, 935, 945, 1015, 0, 25), "StopAtrLong") && Has(_Ts06Rules.InputProblems(0.3, 0.3, 0.5, double.NaN, 935, 945, 1015, 0, 25), "StopAtrShort"), "inputs: StopAtrLong 0 / StopAtrShort NaN invalid");
		Check(Has(_Ts06Rules.InputProblems(0.3, 0.3, 0.5, 0.5, 930, 945, 1015, 0, 25), "EntryStartHHMM") && Has(_Ts06Rules.InputProblems(0.3, 0.3, 0.5, 0.5, 945, 950, 1015, 0, 25), "EntryStartHHMM")
			&& Has(_Ts06Rules.InputProblems(0.3, 0.3, 0.5, 0.5, 961, 945, 1015, 0, 25), "EntryStartHHMM"), "inputs: EntryStartHHMM 0930, 0945 or an invalid HHMM rejected");
		Check(_Ts06Rules.InputProblems(0.3, 0.3, 0.5, 0.5, 931, 945, 1015, 0, 25).Count == 0 && _Ts06Rules.InputProblems(0.3, 0.3, 0.5, 0.5, 944, 945, 1015, 0, 25).Count == 0, "inputs: EntryStartHHMM 0931 and 0944 accepted");
		Check(Has(_Ts06Rules.InputProblems(0.3, 0.3, 0.5, 0.5, 931, 935, 1015, 0, 25), "EntryEndHHMM") && Has(_Ts06Rules.InputProblems(0.3, 0.3, 0.5, 0.5, 935, 970, 1015, 0, 25), "EntryEndHHMM"), "inputs: EntryEndHHMM 0935 or an invalid HHMM rejected");
		Check(Has(_Ts06Rules.InputProblems(0.3, 0.3, 0.5, 0.5, 940, 938, 1015, 0, 25), "must be before EntryEndHHMM"), "inputs: EntryStartHHMM after EntryEndHHMM rejected");
		Check(Has(_Ts06Rules.InputProblems(0.3, 0.3, 0.5, 0.5, 935, 1015, 1015, 0, 25), "must be before TimeStopHHMM") && Has(_Ts06Rules.InputProblems(0.3, 0.3, 0.5, 0.5, 935, 1030, 1015, 0, 25), "must be before TimeStopHHMM"),
			"inputs: EntryEndHHMM < TimeStopHHMM is enforced (Rev 1.1 nit)");
		Check(_Ts06Rules.InputProblems(0.3, 0.3, 0.5, 0.5, 935, 1000, 1015, 0, 25).Count == 0, "inputs: EntryEndHHMM 1000 before TimeStopHHMM 1015 accepted");
		Check(Has(_Ts06Rules.InputProblems(0.3, 0.3, 0.5, 0.5, 935, 940, 945, 0, 25), "TimeStopHHMM") && Has(_Ts06Rules.InputProblems(0.3, 0.3, 0.5, 0.5, 935, 945, 1530, 0, 25), "TimeStopHHMM")
			&& Has(_Ts06Rules.InputProblems(0.3, 0.3, 0.5, 0.5, 935, 945, 1075, 0, 25), "TimeStopHHMM"), "inputs: TimeStopHHMM 0945, 1530 or an invalid HHMM rejected");
		Check(_Ts06Rules.InputProblems(0.3, 0.3, 0.5, 0.5, 935, 945, 1529, 0, 25).Count == 0 && _Ts06Rules.InputProblems(0.3, 0.3, 0.5, 0.5, 935, 945, 946, 0, 25).Count == 0, "inputs: TimeStopHHMM 0946 and 1529 accepted");
		Check(Has(_Ts06Rules.InputProblems(0.3, 0.3, 0.5, 0.5, 935, 945, 1015, -1, 25), "NewsExitMinutes") && Has(_Ts06Rules.InputProblems(0.3, 0.3, 0.5, 0.5, 935, 945, 1015, 121, 25), "NewsExitMinutes"), "inputs: NewsExitMinutes outside 0-120 rejected");
		Check(Has(_Ts06Rules.InputProblems(0.3, 0.3, 0.5, 0.5, 935, 945, 1015, 0, -1), "NoEntryMinutesBeforeFlat"), "inputs: NoEntryMinutesBeforeFlat < 0 rejected");
		Check(_Ts06Rules.InputProblems(0, 0, 0, 0, 0, 0, 0, -1, -1).Count == 9, "inputs: every bad input is listed (9)");

		Check(_Ts06Rules.Num(double.NaN) == "NaN" && _Ts06Rules.Num(1.25) == "1.25" && _Ts06Rules.Num(double.PositiveInfinity) == "+inf", "Num formats NaN / numbers / infinity");
		Check(_Ts06Rules.Hhmm(1015) == Et(10, 15) && _Ts06Rules.ValidHhmm(959) && !_Ts06Rules.ValidHhmm(960) && !_Ts06Rules.ValidHhmm(2400), "HHMM helpers");
	}

	static bool Has(List<string> bad, string what) { foreach (string s in bad) if (s.Contains(what)) return true; return false; }
}
