using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Pure rule checks (spec 39 sections 2, 4, 5, 5a, 8).
static partial class Program
{
	static TimeSpan T(int h, int m) { return new TimeSpan(h, m, 0); }

	static void Rules()
	{
		// Section 4 step 2: shape and open.
		Check(_Ps23Rules.SetupSide(EPs23Shape.P, 101, 100) == 1, "P with open above POC -> long");
		Check(_Ps23Rules.SetupSide(EPs23Shape.P, 100, 100) == 0, "open equal to POC -> no setup");
		Check(_Ps23Rules.SetupSide(EPs23Shape.P, 99, 100) == 0, "P with open below POC -> no setup");
		Check(_Ps23Rules.SetupSide(EPs23Shape.B, 99, 100) == -1, "b with open below POC -> short");
		Check(_Ps23Rules.SetupSide(EPs23Shape.B, 100, 100) == 0, "b with open equal to POC -> no setup");
		Check(_Ps23Rules.SetupSide(EPs23Shape.B, 101, 100) == 0, "b with open above POC -> no setup");
		foreach (EPs23Shape s in new[] { EPs23Shape.Double, EPs23Shape.D, EPs23Shape.Thin, EPs23Shape.Unknown })
			Check(_Ps23Rules.SetupSide(s, 101, 100) == 0 && _Ps23Rules.SetupSide(s, 99, 100) == 0, s + " shape -> no setup");
		Check(_Ps23Rules.SetupSide(EPs23Shape.P, 0, -1) == 0, "no RTH open yet -> no setup");

		// Section 4 step 1: prior profile checks (G14).
		Check(_Ps23Rules.PriorCheck(true, false, 100, 20, false) == null, "usable prior profile");
		Check(_Ps23Rules.PriorCheck(false, false, 100, 20, false) == "warmup", "missing prior -> warmup");
		Check(_Ps23Rules.PriorCheck(true, true, 100, 20, false) == "warmup", "prior profile isPartial -> warmup");
		Check(_Ps23Rules.PriorCheck(true, false, 0, 20, false) == "warmup", "POC not positive -> warmup");
		Check(_Ps23Rules.PriorCheck(true, false, 100, double.NaN, false) == "warmup", "ATR20d NaN -> warmup");
		Check(_Ps23Rules.PriorCheck(true, false, 100, 20, true) == "prior-crosses-roll", "prior profile across a roll -> prior-crosses-roll");
		Check(_Ps23Rules.LevelBar(true, T(9, 31)) && !_Ps23Rules.LevelBar(true, T(9, 30)) && !_Ps23Rules.LevelBar(false, T(9, 31)), "level bar: RTH value bar with ET close strictly after 09:30");

		// Section 2: built bars.
		Check(_Ps23Rules.BucketEnd(T(9, 31), 30) == T(10, 0) && _Ps23Rules.BucketEnd(T(10, 0), 30) == T(10, 0) && _Ps23Rules.BucketEnd(T(10, 1), 30) == T(10, 30), "30-minute buckets end 10:00, 10:30, ...");
		Check(_Ps23Rules.BucketEnd(T(9, 31), 5) == T(9, 35) && _Ps23Rules.BucketEnd(T(9, 35), 5) == T(9, 35), "5-minute buckets");
		Check(!_Ps23Rules.CompleteRthBar(T(9, 30), 5, T(16, 0)), "5-minute bar spanning 09:30 not counted");
		Check(_Ps23Rules.CompleteRthBar(T(9, 35), 5, T(16, 0)) && _Ps23Rules.CompleteRthBar(T(10, 0), 30, T(16, 0)), "first RTH 5-minute (09:35) and 30-minute (10:00) bars counted");
		Check(_Ps23Rules.CompleteRthBar(T(16, 0), 30, T(16, 0)) && !_Ps23Rules.CompleteRthBar(T(16, 30), 30, T(16, 0)), "last RTH bar ends at the value end");
		Check(!_Ps23Rules.CompleteRthBar(T(13, 30), 30, T(13, 15)) && _Ps23Rules.CompleteRthBar(T(13, 0), 30, T(13, 15)), "early-close truncated bar not counted");

		var b30 = new _Ps23Bucket(30);
		double h, l, c; TimeSpan end = TimeSpan.Zero;
		int done = 0; double lastC = 0;
		for (int m = 9 * 60 + 31; m <= 10 * 60; m++)
		{
			bool rth = m > 9 * 60 + 30;
			if (b30.Add(rth, TimeSpan.FromMinutes(m), 100 + m % 7, 90 - m % 5, m == 9 * 60 + 30 ? 1 : m, T(16, 0), out h, out l, out c, out end)) { done++; lastC = c; }
			if (m == 9 * 60 + 45) Check(true, "");
		}
		Check(done == 1 && lastC == 600 && end == T(10, 0), "30-minute bar completes on the 10:00 close with the 10:00 close price (1-minute closes at :30 are not 30-minute closes)");
		var b5 = new _Ps23Bucket(5);
		done = 0;
		for (int m = 9 * 60 + 26; m <= 9 * 60 + 40; m++)
			if (b5.Add(m > 9 * 60 + 30 && m <= 16 * 60, TimeSpan.FromMinutes(m), 10, 5, m, T(16, 0), out h, out l, out c, out end)) { done++; }
		Check(done == 2, "5-minute buckets: 09:30 not counted, 09:35 and 09:40 counted (" + done + ")");
		// early close at 13:15: the 13:00-13:30 bucket never completes
		var be = new _Ps23Bucket(30);
		done = 0;
		for (int m = 12 * 60 + 31; m <= 13 * 60 + 15; m++)
			if (be.Add(true, TimeSpan.FromMinutes(m), 10, 5, m, T(13, 15), out h, out l, out c, out end)) done++;
		Check(done == 1, "early close 13:15: only the 13:00 30-minute bar completes (" + done + ")");

		// Section 4 step 3.
		Check(_Ps23Rules.Beyond(1, 100.25, 100) && !_Ps23Rules.Beyond(1, 100, 100), "long: close strictly above POC; equal resets");
		Check(_Ps23Rules.Beyond(-1, 99.75, 100) && !_Ps23Rules.Beyond(-1, 100, 100), "short: close strictly below POC; equal resets");
		Check(_Ps23Rules.BackThrough(1, 99.75, 100) && !_Ps23Rules.BackThrough(1, 100, 100), "long: acceptance lost only strictly below POC");
		Check(_Ps23Rules.BackThrough(-1, 100.25, 100) && !_Ps23Rules.BackThrough(-1, 100, 100), "short: acceptance lost only strictly above POC");

		// Section 4 step 4.
		Check(_Ps23Rules.IsHl(1, 105, 102, 104, 101, 100), "HL: low above previous low and above POC");
		Check(!_Ps23Rules.IsHl(1, 105, 101, 104, 101, 100), "HL low equal to prior low -> not HL");
		Check(!_Ps23Rules.IsHl(1, 105, 100, 104, 99, 100), "HL low at POC -> not HL");
		Check(!_Ps23Rules.IsHl(1, 105, 99.5, 104, 99, 100), "HL low below POC -> not HL");
		Check(_Ps23Rules.IsHl(-1, 98, 95, 99, 94, 100), "LH: high below previous high and below POC");
		Check(!_Ps23Rules.IsHl(-1, 99, 95, 99, 94, 100), "LH high equal to previous high -> not LH");
		Check(!_Ps23Rules.IsHl(-1, 100, 95, 101, 94, 100), "LH high at POC -> not LH");
		Check(_Ps23Rules.HlBroken(1, 105, 101.75, 105, 102) && !_Ps23Rules.HlBroken(1, 105, 102, 105, 102), "HL broken only by a strictly lower low");
		Check(_Ps23Rules.HlBroken(-1, 98.25, 95, 98, 95) && !_Ps23Rules.HlBroken(-1, 98, 95, 98, 95), "LH broken only by a strictly higher high");

		// Section 4 step 5 / section 5.
		Check(Near(_Ps23Rules.Trigger(1, 105, 102, Tick), 105.25), "buy-stop 1 tick above HL high");
		Check(Near(_Ps23Rules.Trigger(-1, 98, 95, Tick), 94.75), "sell-stop 1 tick below LH low");
		Check(_Ps23Rules.TriggerPassed(1, 105.25, 105.25) && !_Ps23Rules.TriggerPassed(1, 105, 105.25), "long close already at trigger -> trigger-passed");
		Check(_Ps23Rules.TriggerPassed(-1, 94.75, 94.75) && !_Ps23Rules.TriggerPassed(-1, 95, 94.75), "short close already at trigger -> trigger-passed");
		Check(Near(_Ps23Rules.StructuralStop(1, 100, Tick), 99.75), "stop POC - 1 tick");
		Check(Near(_Ps23Rules.StructuralStop(-1, 100, Tick), 100.25), "short stop POC + 1 tick");
		Check(Near(_Ps23Rules.Widen(1, 105.25, 99.75, 2), 99.75), "floor shorter than the stop: unchanged");
		Check(Near(_Ps23Rules.Widen(1, 101, 99.75, 3), 98), "floor widening long: trigger - floor");
		Check(Near(_Ps23Rules.Widen(-1, 99, 100.25, 3), 102), "floor widening short: trigger + floor");
		Check(Near(_Ps23Rules.Widen(1, 101, 99.75, 0), 99.75), "no cost row (floor 0): stop unchanged");
		Check(_Ps23Rules.StopOk(1, 105.25, 99.75, Tick) && !_Ps23Rules.StopOk(1, 99.75, 99.75, Tick) && !_Ps23Rules.StopOk(1, 99.5, 99.75, Tick), "stop-beyond-entry long");
		Check(_Ps23Rules.StopOk(-1, 94.75, 100.25, Tick) && !_Ps23Rules.StopOk(-1, 100.25, 100.25, Tick), "stop-beyond-entry short");
		Check(Near(_Ps23Rules.Target(1, 110, 95, 0.5, 20), 120), "target prior high + 0.5 ATR20d");
		Check(Near(_Ps23Rules.Target(-1, 110, 95, 0.5, 20), 85), "short target prior low - 0.5 ATR20d");
		Check(!_Ps23Rules.TargetOk(1, 105.25, 105.25) && _Ps23Rules.TargetOk(1, 105.5, 105.25), "target not above trigger -> no-target");
		Check(!_Ps23Rules.TargetOk(-1, 94.75, 94.75) && _Ps23Rules.TargetOk(-1, 94.5, 94.75), "short target not below trigger -> no-target");
		Check(_Ps23Rules.OpeningBlock(T(9, 44)) && !_Ps23Rules.OpeningBlock(T(9, 45)), "opening block before 09:45 ET");
		Check(_Ps23Rules.SideOff(1, false, true) && !_Ps23Rules.SideOff(1, true, false) && _Ps23Rules.SideOff(-1, true, false) && !_Ps23Rules.SideOff(-1, false, true), "side-off");
		Check(_Ps23Rules.Clock(T(9, 5)) == "09:05" && _Ps23Rules.Clock(T(15, 30)) == "15:30", "time() HH:mm invariant");

		// Section 8.1 validation (G13).
		Check(_Ps23Rules.InputProblems(2, 0.5, 0.5, 25).Count == 0 && _Ps23Rules.InputProblems(1, 0.5, 0.5, 0).Count == 0, "valid inputs");
		Check(_Ps23Rules.InputProblems(0, 0.5, 0.5, 25).Count == 1 && _Ps23Rules.InputProblems(3, 0.5, 0.5, 25)[0].Contains("AcceptPeriods"), "invalid AcceptPeriods");
		Check(_Ps23Rules.InputProblems(2, 0, 0.5, 25)[0].Contains("TargetAtrLong") && _Ps23Rules.InputProblems(2, 0.5, -1, 25)[0].Contains("TargetAtrShort"), "invalid TargetAtr*");
		Check(_Ps23Rules.InputProblems(2, double.NaN, 0.5, 25).Count == 1, "NaN TargetAtrLong invalid");
		Check(_Ps23Rules.InputProblems(2, 0.5, 0.5, -1)[0].Contains("NoEntryMinutesBeforeFlat"), "negative NoEntryMinutesBeforeFlat");
	}
}
