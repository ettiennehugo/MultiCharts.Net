using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// _Av04Rules boundaries (spec 47 sections 3-5, 5a, 8, 10), long and short.
static partial class Program
{
	static void Rules()
	{
		const double tick = 0.25;

		// State: UP needs both rising highs and rising lows; equal is not rising.
		Check(_Av04Rules.State(100, 101, 90, 91) == 1, "state UP: highs and lows both rising");
		Check(_Av04Rules.State(100, 100, 90, 91) == 0 && _Av04Rules.State(100, 101, 90, 90) == 0, "state: an equal high or an equal low is not rising (none)");
		Check(_Av04Rules.State(100, 101, 90, 89) == 0, "state: rising highs with a falling low is none");
		Check(_Av04Rules.State(101, 100, 91, 90) == -1 && _Av04Rules.State(101, 101, 91, 90) == 0, "state DOWN: both falling; equal is not falling");
		Check(_Av04Rules.State(double.NaN, 101, 90, 91) == 0, "state: NaN -> none");

		// Sequence and the first HH / LL.
		Check(_Av04Rules.SequenceBroken(1, 95, 95) && _Av04Rules.SequenceBroken(1, 95, 94) && !_Av04Rules.SequenceBroken(1, 95, 95.25), "L sequence: a swing low at or below the previous low breaks it; strictly above continues");
		Check(_Av04Rules.SequenceBroken(-1, 105, 105) && _Av04Rules.SequenceBroken(-1, 105, 106) && !_Av04Rules.SequenceBroken(-1, 105, 104.75), "S sequence: a swing high at or above the previous high breaks it");
		Check(_Av04Rules.FirstExtreme(1, 110.25, 110) && !_Av04Rules.FirstExtreme(1, 110, 110) && !_Av04Rules.FirstExtreme(1, 111, double.NaN), "L first HH: strictly above the swing high before the origin; none without a reference");
		Check(_Av04Rules.FirstExtreme(-1, 89.75, 90) && !_Av04Rules.FirstExtreme(-1, 90, 90), "S first LL: strictly below");

		// Handoff test: low equal to AV1 + 0.25 x ATR60 qualifies; a low below AV1 counts.
		Check(_Av04Rules.TestHit(1, 101, 110, 100, 4, 0.25) && !_Av04Rules.TestHit(1, 101.25, 110, 100, 4, 0.25) && _Av04Rules.TestHit(1, 95, 110, 100, 4, 0.25), "L test: low == AV1 + 0.25 x ATR60 qualifies, above does not, penetration counts");
		Check(_Av04Rules.TestHit(-1, 90, 99, 100, 4, 0.25) && !_Av04Rules.TestHit(-1, 90, 98.75, 100, 4, 0.25) && _Av04Rules.TestHit(-1, 90, 105, 100, 4, 0.25), "S test: high == AV1 - 0.25 x ATR60 qualifies");
		Check(!_Av04Rules.TestHit(1, 90, 110, 100, double.NaN, 0.25), "test: ATR60 NaN never tests (warmup)");

		// Chain precedence: with AV2 > AV1, a bar meeting the AV1 test is an AV1 test; between the zones it is an AV2 test.
		Check(_Av04Rules.Classify(1, 100.5, 110, 100, 103, true, 4, 0.25) == 1, "L overlap: low <= AV1 + 0.25 x ATR60 (also <= AV2 + 0.25 x ATR60) is an AV1 test");
		Check(_Av04Rules.Classify(1, 102, 110, 100, 103, true, 4, 0.25) == 2, "L AV1 + 0.25 x ATR60 < low <= AV2 + 0.25 x ATR60 is an AV2 test");
		Check(_Av04Rules.Classify(1, 104.25, 110, 100, 103, true, 4, 0.25) == 0 && _Av04Rules.Classify(1, 102, 110, 100, double.NaN, false, 4, 0.25) == 0, "L no test above both zones; no AV2 test without AV2");
		Check(_Av04Rules.Classify(-1, 90, 99.5, 100, 97, true, 4, 0.25) == 1, "S overlap: high >= AV1 - 0.25 x ATR60 is an AV1 test (checked first)");
		Check(_Av04Rules.Classify(-1, 90, 98, 100, 97, true, 4, 0.25) == 2, "S AV2 - 0.25 x ATR60 <= high < AV1 - 0.25 x ATR60 is an AV2 test");

		// Confirmation: a close equal to the prior swing high does not confirm.
		Check(!_Av04Rules.Confirms(1, 110, 110) && _Av04Rules.Confirms(1, 110.25, 110), "L confirm: close strictly above the prior swing high");
		Check(!_Av04Rules.Confirms(-1, 90, 90) && _Av04Rules.Confirms(-1, 89.75, 90), "S confirm: close strictly below the prior swing low");
		// AccelBars counting: the test bar is bar 1; bar 10 is inside, bar 11 outside.
		Check(!_Av04Rules.Lapsed(9, 10) && _Av04Rules.Lapsed(10, 10), "AccelBars 10: no lapse after bar 9; unconfirmed after bar 10 lapses (bar 11 is outside)");
		Check(_Av04Rules.NewExtremeBar(1, 97, 0, 97) && !_Av04Rules.NewExtremeBar(1, 97.25, 0, 97) && _Av04Rules.NewExtremeBar(-1, 0, 103, 103), "lowest low / highest high: ties take the later bar");

		// Filter.
		string det;
		var up = new List<double> { 100, 100.5, 101, 101.5, 102, 102.5, 103 };
		Check(_Av04Rules.FilterCheck(1, 99, 103, up, 1, 104, out det) == null, "L filter holds: AV2 > AV1, 6-bar slope > 0, state UP, close above both");
		Check(_Av04Rules.FilterCheck(1, 103, 103, up, 1, 104, out det) == "filter-failed", "L filter: AV2 == AV1 fails (strictly)");
		Check(_Av04Rules.FilterCheck(1, 99, 103, up.GetRange(0, 6), 1, 104, out det) == "av2-young", "L filter: fewer than 7 AV2 values -> av2-young (wait)");
		var flat = new List<double> { 103, 100.5, 101, 101.5, 102, 102.5, 103 };
		Check(_Av04Rules.FilterCheck(1, 99, 103, flat, 1, 104, out det) == "filter-failed", "L filter: AV2 equal to AV2 six bars earlier fails (strictly positive slope)");
		Check(_Av04Rules.FilterCheck(1, 99, 103, up, 0, 104, out det) == "filter-failed", "L filter: state not UP fails");
		Check(_Av04Rules.FilterCheck(1, 99, 103, up, 1, 103, out det) == "filter-failed" && _Av04Rules.FilterCheck(1, 99, 103, up, 1, 103.25, out det) == null, "L filter: close equal to AV2 fails, strictly above holds");
		var down = new List<double> { 100, 99.5, 99, 98.5, 98, 97.5, 97 };
		Check(_Av04Rules.FilterCheck(-1, 101, 97, down, -1, 96, out det) == null && _Av04Rules.FilterCheck(-1, 101, 97, down, -1, 97, out det) == "filter-failed"
			&& _Av04Rules.FilterCheck(-1, 101, 97, down, 1, 96, out det) == "filter-failed" && _Av04Rules.FilterCheck(-1, 97, 97, down, -1, 96, out det) == "filter-failed", "S filter mirror: AV2 < AV1, slope < 0, state DOWN, close below both");

		// Pullback start / fail, trigger.
		double av2 = 100, atr = 4;
		Check(_Av04Rules.PullbackStart(1, av2 + 0.15 * atr, 110, av2, atr, 0.15) && !_Av04Rules.PullbackStart(1, av2 + 0.15 * atr + tick, 110, av2, atr, 0.15), "L pullback: low equal to AV2 + 0.15 x ATR60 starts it");
		Check(_Av04Rules.PullbackStart(-1, 90, av2 - 0.15 * atr, av2, atr, 0.15) && !_Av04Rules.PullbackStart(-1, 90, av2 - 0.15 * atr - tick, av2, atr, 0.15), "S pullback: high equal to AV2 - 0.15 x ATR60 starts it");
		Check(!_Av04Rules.PullbackFail(1, av2 - 0.1 * atr, av2, atr, 0.1) && _Av04Rules.PullbackFail(1, av2 - 0.1 * atr - tick, av2, atr, 0.1), "L pullback: a 5-minute close equal to AV2 - 0.1 x ATR60 does not fail it, below does");
		Check(!_Av04Rules.PullbackFail(-1, av2 + 0.1 * atr, av2, atr, 0.1) && _Av04Rules.PullbackFail(-1, av2 + 0.1 * atr + tick, av2, atr, 0.1), "S pullback: equal does not fail, above does");
		Check(!_Av04Rules.Trigger(1, 101, 101, double.NaN) && _Av04Rules.Trigger(1, 101.25, 101, double.NaN), "L trigger: a 1-minute close equal to the reference high does not trigger");
		Check(!_Av04Rules.Trigger(-1, 99, double.NaN, 99) && _Av04Rules.Trigger(-1, 98.75, double.NaN, 99), "S trigger: equal to the reference low does not trigger");
		Check(_Av04Rules.TriggerFrom == new TimeSpan(9, 45, 0), "trigger from 09:45 ET");

		// Stop, floor, stop-beyond-entry, T1.
		Check(Near(_Av04Rules.StructuralStop(1, 99.5, 100, 4, 0.25, tick), 98.75) && Near(_Av04Rules.StructuralStop(1, 98, 100, 4, 0.25, tick), 97.75), "L stop: min(pullback low, AV2 - 0.25 x ATR60) - 1 tick");
		Check(Near(_Av04Rules.StructuralStop(-1, 100.5, 100, 4, 0.25, tick), 101.25) && Near(_Av04Rules.StructuralStop(-1, 102, 100, 4, 0.25, tick), 102.25), "S stop: max(rally high, AV2 + 0.25 x ATR60) + 1 tick");
		Check(Near(_Av04Rules.Widen(1, 101, 100, 14 * tick), 97.5) && Near(_Av04Rules.Widen(1, 101, 96, 14 * tick), 96) && Near(_Av04Rules.Widen(1, 101, 100, 0), 100), "L floor: widened to m_floorTicks from the planned entry when closer; 0 floor (no cost row) leaves the stop unchanged");
		Check(Near(_Av04Rules.Widen(-1, 99, 100, 14 * tick), 102.5) && Near(_Av04Rules.Widen(-1, 99, 104, 14 * tick), 104), "S floor mirror");
		Check(_Av04Rules.StopBeyond(1, 101, 100.75, tick) && !_Av04Rules.StopBeyond(1, 101, 101, tick) && _Av04Rules.StopBeyond(-1, 99, 99.25, tick) && !_Av04Rules.StopBeyond(-1, 99, 99.1, tick), "stop-beyond-entry: at least 1 tick beyond the planned entry");
		// Regression (AV-07 / VW-04 bug class): the structural stop at or beyond the planned entry while the cost-floor-widened stop is valid must skip stop-beyond-entry.
		foreach (int side in new[] { 1, -1 })
		{
			string sd = side > 0 ? "L" : "S";
			double entry = 5000.75;
			foreach (double off in new[] { 0.0, tick, 4 * tick })   // structural at the entry, 1 tick beyond it, 4 ticks beyond it
			{
				double pb = entry + side * off + side * tick;   // long: pb low - 1 tick = structural; short mirror
				double structural = _Av04Rules.StructuralStop(side, pb, entry + side * 20, 4, 0.25, tick);
				double widened = _Av04Rules.Widen(side, entry, structural, 14 * tick);
				bool armOk = _Av04Rules.StopBeyond(side, entry, structural, tick) && _Av04Rules.StopBeyond(side, entry, widened, tick);
				Check(Near(structural, entry + side * off) && _Av04Rules.StopBeyond(side, entry, widened, tick) && !armOk,
					sd + " structural stop(" + structural + ") " + (off == 0 ? "at" : "beyond") + " the planned entry(" + entry + ") with a valid widened stop(" + widened + "): stop-beyond-entry");
			}
			double goodStruct = _Av04Rules.StructuralStop(side, entry - side * 4, entry - side * 2, 4, 0.25, tick);
			Check(_Av04Rules.StopBeyond(side, entry, goodStruct, tick) && _Av04Rules.StopBeyond(side, entry, _Av04Rules.Widen(side, entry, goodStruct, 14 * tick), tick), sd + " control: structural and widened stops beyond the planned entry arm");
		}

		Check(Near(_Av04Rules.T1Points(101, 97.5, 1.0), 3.5) && Near(_Av04Rules.T1Points(99, 102.5, 1.0), 3.5), "T1: +1 R on the widened stop");

		// Runner exit: strictly beyond the trade's AV2.
		Check(!_Av04Rules.RunnerExit(1, 100, 100) && _Av04Rules.RunnerExit(1, 99.75, 100) && !_Av04Rules.RunnerExit(-1, 100, 100) && _Av04Rules.RunnerExit(-1, 100.25, 100), "runner exit: a 60-minute close strictly beyond the trade's AV2");

		// Market-entry check after exitBar.
		Check(_Av04Rules.SentOutcome(true, 0, true) == 1 && _Av04Rules.SentOutcome(true, 0, false) == 2 && _Av04Rules.SentOutcome(true, 1, true) == 0 && _Av04Rules.SentOutcome(false, 0, true) == 0, "sent entry: GxArmed while flat = unfilled; !GxArmed = filled and closed on the fill bar (completed); in a position = filled");

		// Rolls: pre-splice flatten at 15:45 ET of the last session before the roll date; roll lead.
		var rolls = new List<DateTime> { new DateTime(2024, 6, 13) };   // Thursday
		Check(_Av04Rules.SessionsToRoll(new DateTime(2024, 6, 12), rolls) == 1 && _Av04Rules.SessionsToRoll(new DateTime(2024, 6, 13), rolls) == 0 && _Av04Rules.SessionsToRoll(new DateTime(2024, 6, 7), rolls) == 4, "SessionsToRoll: 1 on the last session before the roll date, weekends skipped");
		Check(_Av04Rules.SessionsToRoll(new DateTime(2024, 6, 14), rolls) == int.MaxValue, "SessionsToRoll: no roll ahead");
		Check(!_Av04Rules.RollFlattenDue(1, 1, 15 * 60 + 44, 1545) && _Av04Rules.RollFlattenDue(1, 1, 15 * 60 + 45, 1545) && _Av04Rules.RollFlattenDue(0, 1, 0, 1545) && !_Av04Rules.RollFlattenDue(2, 1, 16 * 60, 1545), "pre-splice flatten: from the 15:45 ET bar of the last session before the roll date");
		Check(_Av04Rules.RollLead(1, 1) && _Av04Rules.RollLead(0, 1) && !_Av04Rules.RollLead(2, 1), "roll lead: no entry on the last session before the roll date or on it");

		// 5-minute buckets.
		Check(_Av04Rules.BucketEndMinute(9 * 60 + 31) == 9 * 60 + 35 && _Av04Rules.BucketEndMinute(9 * 60 + 35) == 9 * 60 + 35, "5-minute bucket: 09:31-09:35 -> 09:35");
		Check(_Av04Rules.RthFiveBar(9 * 60 + 35, 570, 960) && !_Av04Rules.RthFiveBar(9 * 60 + 30, 570, 960) && !_Av04Rules.RthFiveBar(965, 570, 960), "RTH 5-minute bar: ET start >= 09:30 and close <= RTH value end");

		// Input validation.
		Check(_Av04Rules.InputProblems(3, 10, 0.25, 0.25, 0.15, 0.15, 0.1, 0.1, 0.25, 0.25, 1, 1, 4, 0, 25).Count == 0, "defaults are valid");
		Check(_Av04Rules.InputProblems(0, 10, 0.25, 0.25, 0.15, 0.15, 0.1, 0.1, 0.25, 0.25, 1, 1, 4, 0, 25).Count == 1 && _Av04Rules.InputProblems(11, 10, 0.25, 0.25, 0.15, 0.15, 0.1, 0.1, 0.25, 0.25, 1, 1, 4, 0, 25).Count == 1, "PivotN 1 to 10");
		Check(_Av04Rules.InputProblems(3, 0, 0.25, 0.25, 0.15, 0.15, 0.1, 0.1, 0.25, 0.25, 1, 1, 4, 0, 25).Count == 1 && _Av04Rules.InputProblems(3, 51, 0.25, 0.25, 0.15, 0.15, 0.1, 0.1, 0.25, 0.25, 1, 1, 4, 0, 25).Count == 1, "AccelBars 1 to 50");
		Check(_Av04Rules.InputProblems(3, 10, -0.01, 0.25, 0.15, double.NaN, 0.1, 0.1, 0.25, -1, 1, 1, 4, 0, 25).Count == 3, "ATR multiples >= 0 (NaN invalid)");
		Check(_Av04Rules.InputProblems(3, 10, 0.25, 0.25, 0.15, 0.15, 0.1, 0.1, 0.25, 0.25, 0, 1, 4, 0, 25).Count == 1 && _Av04Rules.InputProblems(3, 10, 0.25, 0.25, 0.15, 0.15, 0.1, 0.1, 0.25, 0.25, 1, -1, 4, 0, 25).Count == 1, "T1R > 0");
		Check(_Av04Rules.InputProblems(3, 10, 0.25, 0.25, 0.15, 0.15, 0.1, 0.1, 0.25, 0.25, 1, 1, 0, 121, -1).Count == 3 && _Av04Rules.InputProblems(3, 10, 0.25, 0.25, 0.15, 0.15, 0.1, 0.1, 0.25, 0.25, 1, 1, 21, 0, 0).Count == 1, "MaxHoldSessions 1 to 20, NewsExitMinutes 0 to 120, NoEntryMinutesBeforeFlat >= 0");

		// AVWAP and ATR.
		var a = new _Av04Avwap();
		a.Add(102, 98, 100, 100); a.Add(106, 102, 104, 300); a.Add(200, 100, 150, 0);
		Check(Near(a.Value, 103) && a.Bars == 3 && Near(a.Sma, (100 + 104 + 150) / 3.0), "AVWAP: typical price x volume, a v = 0 bar adds nothing; Sma (P1) is unweighted over the bars since the anchor");
		var atr14 = new _Av04Atr(14);
		for (int i = 0; i < 13; i++) atr14.Add(102, 98, 100);
		Check(double.IsNaN(atr14.Value), "ATR60: NaN before 14 bars (warmup)");
		atr14.Add(102, 98, 100);
		Check(Near(atr14.Value, 4), "ATR60: seed = SMA of the first 14 true ranges");
		atr14.Add(110, 100, 105);
		Check(Near(atr14.Value, (4 * 13 + 10) / 14.0), "ATR60: Wilder smoothing");
	}
}
