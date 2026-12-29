using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// _Ps14Rules checks (spec 50 sections 3-5a, 8.1 and the section 10 vectors). Every boundary is tested at equality.
static partial class Program
{
	static void Rules()
	{
		const double tick = 0.25;
		// Same-slot z: population sigma; z equal to 2 qualifies; fewer than 10 values -> NaN (warmup); sigma 0 -> z 0.
		var pool = new List<double>(); for (int i = 0; i < 10; i++) pool.Add(i % 2 == 0 ? 90 : 110);
		Check(Near(_Ps14Rules.Z(120, pool), 2.0), "z: (120 - 100) / 10 = 2");
		Check(_Ps14Rules.ZOk(_Ps14Rules.Z(120, pool), 2.0), "z equal to LedgeZ 2 qualifies");
		Check(!_Ps14Rules.ZOk(_Ps14Rules.Z(119.9, pool), 2.0), "z just below 2 does not qualify");
		Check(double.IsNaN(_Ps14Rules.Z(120, pool.GetRange(0, 9))) && !_Ps14Rules.ZOk(double.NaN, 0), "z: 9 pool values -> NaN (warmup), never qualifies");
		var flat = new List<double>(); for (int i = 0; i < 12; i++) flat.Add(100);
		Check(_Ps14Rules.Z(150, flat) == 0, "z: sigma 0 -> z = 0");
		Check(_Ps14Rules.SlotKey(575) == 935 && _Ps14Rules.SlotKey(960) == 1600 && _Ps14Rules.BucketEndMinute(571) == 575 && _Ps14Rules.BucketEndMinute(575) == 575, "slot key HHmm and clock buckets");
		Check(_Ps14Rules.RthFiveBar(575, 570, 960) && !_Ps14Rules.RthFiveBar(570, 570, 960) && _Ps14Rules.RthFiveBar(960, 570, 960) && !_Ps14Rules.RthFiveBar(965, 570, 960), "RTH 5-minute bar: start >= 09:30, close <= value end");

		// Ledge shape: close equal to low + 0.3 x range qualifies; the bar must be at the session extreme (equal counts).
		Check(_Ps14Rules.LedgeShape(-1, 5010, 5000, 5003, 5009, 4990, 0.3), "S ledge: close == low + 0.3 x range qualifies");
		Check(!_Ps14Rules.LedgeShape(-1, 5010, 5000, 5003.25, 5009, 4990, 0.3), "S ledge: close above low + 0.3 x range fails");
		Check(_Ps14Rules.LedgeShape(-1, 5010, 5000, 5001, 5010, 4990, 0.3) && !_Ps14Rules.LedgeShape(-1, 5010, 5000, 5001, 5010.25, 4990, 0.3), "S ledge: high equal to the session high qualifies, below it fails");
		Check(_Ps14Rules.LedgeShape(+1, 5010, 5000, 5007, 5020, 5001, 0.3) && !_Ps14Rules.LedgeShape(+1, 5010, 5000, 5006.75, 5020, 5001, 0.3), "L ledge: close == high - 0.3 x range qualifies, below fails");
		Check(!_Ps14Rules.LedgeShape(+1, 5010, 5000, 5009, 5020, 4999.75, 0.3), "L ledge: low above the session low fails");
		Check(!_Ps14Rules.LedgeShape(-1, 5000, 5000, 5000, double.NegativeInfinity, double.PositiveInfinity, 0.3), "ledge: zero range never qualifies");
		Check(_Ps14Rules.LedgeShape(-1, 5001, 4999, 4999.5, double.NegativeInfinity, double.PositiveInfinity, 0.3), "ledge: the session's first RTH bar is at the extreme");

		// Departure: equal to 1 x ATR5 qualifies; a trade beyond the level breaks the candidate (strict).
		Check(_Ps14Rules.Departed(-1, 4995, 5000, 1.0, 5) && !_Ps14Rules.Departed(-1, 4995.25, 5000, 1.0, 5), "S departure: lowest low == level - 1 x ATR5 qualifies");
		Check(_Ps14Rules.Departed(+1, 5005, 5000, 1.0, 5) && !_Ps14Rules.Departed(+1, 5004.75, 5000, 1.0, 5), "L departure: highest high == level + 1 x ATR5 qualifies");
		Check(!_Ps14Rules.Departed(-1, 4900, 5000, 1.0, double.NaN), "departure: NaN ATR5 never confirms");
		Check(_Ps14Rules.Broken(-1, 5000.25, 4990, 5000) && !_Ps14Rules.Broken(-1, 5000, 4990, 5000), "S ledge-broken: high strictly above the level");
		Check(_Ps14Rules.Broken(+1, 5010, 4999.75, 5000) && !_Ps14Rules.Broken(+1, 5010, 5000, 5000), "L ledge-broken: low strictly below the level");

		// Revisit window: bar 11 not eligible, bar 12 eligible.
		Check(!_Ps14Rules.RevisitEligible(11, 12) && _Ps14Rules.RevisitEligible(12, 12) && _Ps14Rules.RevisitEligible(13, 12), "revisit at bar 11 not eligible, bar 12 eligible");
		Check(_Ps14Rules.Revisit(-1, 4999.5, 4990, 5000, 0.5) && !_Ps14Rules.Revisit(-1, 4999.25, 4990, 5000, 0.5), "S revisit: high >= level - delta");
		Check(_Ps14Rules.Revisit(+1, 5010, 5000.5, 5000, 0.5) && !_Ps14Rules.Revisit(+1, 5010, 5000.75, 5000, 0.5), "L revisit: low <= level + delta");
		Check(_Ps14Rules.RunThrough(-1, 5000.75, 5000, 0.5) && !_Ps14Rules.RunThrough(-1, 5000.5, 5000, 0.5), "S run-through: close strictly above level + delta");
		Check(_Ps14Rules.RunThrough(+1, 4999.25, 5000, 0.5) && !_Ps14Rules.RunThrough(+1, 4999.5, 5000, 0.5), "L run-through: close strictly below level - delta");

		// Speed filter: the 3 bars before the revisit bar, average equal to 1.2 x ATR5 fails.
		var ranges = new List<double> { 6, 6, 6, 1 };
		Check(Near(_Ps14Rules.AverageRange(ranges, 3), 6) && double.IsNaN(_Ps14Rules.AverageRange(new List<double> { 1, 2 }, 3)), "speed: average of the 3 newest ranges; NaN with fewer than 3");
		Check(!_Ps14Rules.Slow(6, 1.2, 5), "speed: average equal to 1.2 x ATR5 fails (strict)");
		Check(_Ps14Rules.Slow(5.99, 1.2, 5) && !_Ps14Rules.Slow(6.01, 1.2, 5) && !_Ps14Rules.Slow(double.NaN, 1.2, 5), "speed: below passes, above / NaN fail");

		// Rejection: close below level - delta (strict) and in the lower half (equality qualifies).
		Check(_Ps14Rules.Rejection(-1, 5000, 4998, 4999, 5000, 0.5), "S rejection: close at the mid of the range and below level - delta");
		Check(!_Ps14Rules.Rejection(-1, 5000, 4998, 4999.25, 5000, 0.5), "S rejection: close above the mid fails");
		Check(!_Ps14Rules.Rejection(-1, 5000, 4999.5, 4999.5, 5000, 0.5), "S rejection: close equal to level - delta fails (strict)");
		Check(_Ps14Rules.Rejection(+1, 5002, 5000, 5001, 5000, 0.5) && !_Ps14Rules.Rejection(+1, 5002, 5000, 5000.75, 5000, 0.5), "L rejection: close at the mid and above level + delta; below the mid fails");

		// True range and the first RTH bar's previous close (the 09:25 ET Globex bar), high - low when missing.
		DateTime d = new DateTime(2024, 6, 3);
		Check(Near(_Ps14Rules.TrueRange(5001, 4999, 4990), 11) && Near(_Ps14Rules.TrueRange(5001, 4999, double.NaN), 2), "true range uses the previous close; NaN -> high - low");
		Check(Near(_Ps14Rules.PrevCloseForTr(true, 4000, d.AddMinutes(570), d.AddMinutes(570), 4990), 4990), "first RTH bar: previous close = the 09:25 ET bar's close");
		Check(double.IsNaN(_Ps14Rules.PrevCloseForTr(true, 4000, d.AddMinutes(570), d.AddMinutes(565), 4990)), "first RTH bar: the 09:25 ET bar missing -> NaN (high - low)");
		Check(Near(_Ps14Rules.PrevCloseForTr(false, 4000, d.AddMinutes(600), d.AddMinutes(600), 4990), 4000), "later RTH bars use the previous RTH bar's close");
		var trs = new List<double>(); for (int i = 0; i < 13; i++) trs.Add(2);
		Check(double.IsNaN(_Ps14Rules.MeanTrueRange(trs, 14)), "ATR5 NaN until 14 RTH true ranges");
		trs.Insert(0, 16);
		Check(Near(_Ps14Rules.MeanTrueRange(trs, 14), 3), "ATR5 = mean of the 14 newest RTH true ranges");

		// Stops: structural level +/- 1 tick; widened level +/- max(1 tick, floor); StopOk >= 1 tick beyond the entry.
		Check(Near(_Ps14Rules.StructuralStop(-1, 5000, tick), 5000.25) && Near(_Ps14Rules.StructuralStop(+1, 5000, tick), 4999.75), "structural stop level +/- 1 tick");
		Check(Near(_Ps14Rules.WidenedStop(-1, 5000, tick, 14), 5003.5) && Near(_Ps14Rules.WidenedStop(+1, 5000, tick, 14), 4996.5), "widened stop level +/- 14 ticks (@ES floor)");
		Check(Near(_Ps14Rules.WidenedStop(-1, 5000, tick, 0), 5000.25) && Near(_Ps14Rules.WidenedStop(+1, 5000, tick, 0), 4999.75), "no cost row (floor 0): the stop stays level +/- 1 tick");
		Check(_Ps14Rules.StopOk(-1, 5000, 5000.25, tick) && !_Ps14Rules.StopOk(-1, 5000, 5000.125, tick) && _Ps14Rules.StopOk(+1, 5000, 4999.75, tick) && !_Ps14Rules.StopOk(+1, 5000, 4999.875, tick), "StopOk: at least 1 tick beyond the planned entry");

		// Regression (AV-07 / VW-04 / AV-03 bug class): the structural stop is checked against the planned entry before proposeSize,
		// even when the widened stop passes. Entry 5000.25 at a short level 5000: widened 5003.5 is fine, structural 5000.25 is not.
		double st, wd, tg; bool fp;
		Check(_Ps14Rules.PreSizeCheck(-1, 5000.25, 5000, tick, 14, true, double.NaN, out st, out wd, out tg, out fp) == "stop-beyond-entry" && Near(st, 5000.25) && Near(wd, 5003.5), "S pre-size: structural stop not beyond the entry -> stop-beyond-entry (widened passes)");
		Check(_Ps14Rules.PreSizeCheck(+1, 4999.75, 5000, tick, 14, true, double.NaN, out st, out wd, out tg, out fp) == "stop-beyond-entry", "L pre-size: structural stop not beyond the entry -> stop-beyond-entry");
		Check(_Ps14Rules.PreSizeCheck(-1, 4999, 5000, tick, 0, true, double.NaN, out st, out wd, out tg, out fp) == null && Near(st, 5000.25) && Near(wd, 5000.25) && Near(tg, 4997.75) && !fp, "S pre-size ok with no cost row: 1 R target");

		// Target: developing POC at least 1 tick beyond the entry on the profit side, else 1 R; OneR always 1 R.
		Check(Near(_Ps14Rules.Target(-1, 4999, 5003.5, true, 4990, tick, out fp), 4990) && fp, "S target: POC below the entry");
		Check(Near(_Ps14Rules.Target(-1, 4999, 5003.5, true, 4998.75, tick, out fp), 4998.75) && fp, "S target: POC exactly 1 tick below the entry");
		Check(Near(_Ps14Rules.Target(-1, 4999, 5003.5, true, 4999, tick, out fp), 4994.5) && !fp, "S target: POC not 1 tick below -> 1 R");
		Check(Near(_Ps14Rules.Target(-1, 4999, 5003.5, false, 4990, tick, out fp), 4994.5) && !fp, "S target: OneR ignores the POC");
		Check(Near(_Ps14Rules.Target(+1, 5001, 4996.5, true, 5010, tick, out fp), 5010) && fp && Near(_Ps14Rules.Target(+1, 5001, 4996.5, true, 4990, tick, out fp), 5005.5) && !fp, "L target: POC above the entry, else 1 R");
		Check(Near(_Ps14Rules.Target(+1, 5001, 4996.5, true, double.NaN, tick, out fp), 5005.5) && !fp, "target: no developing profile -> 1 R");
		Check(_Ps14Rules.TargetOk(-1, 4998.75, 4999, tick) && !_Ps14Rules.TargetOk(-1, 4998.875, 4999, tick) && _Ps14Rules.TargetOk(+1, 5001.25, 5001, tick) && !_Ps14Rules.TargetOk(+1, 5001, 5001, tick), "TargetOk: at least 1 tick beyond");

		// Market-entry outcome on the next bar.
		Check(_Ps14Rules.SentOutcome(false, 0, true) == 0 && _Ps14Rules.SentOutcome(true, -1, true) == 0 && _Ps14Rules.SentOutcome(true, 0, true) == 1 && _Ps14Rules.SentOutcome(true, 0, false) == 2, "market entry next bar: filled / unfilled / filled-and-closed");
		Check(_Ps14Rules.Clock(new TimeSpan(9, 45, 0)) == "09:45" && _Ps14Rules.Clock(new TimeSpan(14, 30, 0)) == "14:30", "invariant HH:mm clock");

		// Inputs (section 8.1): the defaults are valid; every bound is checked.
		Check(_Ps14Rules.InputProblems(2.0, 0.3, 3, 1.0, 12, 1.2, 2, 0, 25).Count == 0, "inputs: section 8.1 defaults are valid");
		Check(_Ps14Rules.InputProblems(0, 0.5, 1, 5, 4, 3, 0, 120, 0).Count == 0 && _Ps14Rules.InputProblems(10, 0.5, 10, 5, 60, 3, 20, 0, 0).Count == 0, "inputs: every range end is valid");
		Check(_Ps14Rules.InputProblems(-0.1, 0.3, 3, 1, 12, 1.2, 2, 0, 25).Count == 1 && _Ps14Rules.InputProblems(10.1, 0.3, 3, 1, 12, 1.2, 2, 0, 25).Count == 1, "inputs: LedgeZ outside 0-10");
		Check(_Ps14Rules.InputProblems(2, 0, 3, 1, 12, 1.2, 2, 0, 25).Count == 1 && _Ps14Rules.InputProblems(2, 0.51, 3, 1, 12, 1.2, 2, 0, 25).Count == 1, "inputs: CloseFrac outside (0, 0.5]");
		Check(_Ps14Rules.InputProblems(2, 0.3, 0, 1, 12, 1.2, 2, 0, 25).Count == 1 && _Ps14Rules.InputProblems(2, 0.3, 11, 1, 12, 1.2, 2, 0, 25).Count == 1, "inputs: DepartureBars outside 1-10");
		Check(_Ps14Rules.InputProblems(2, 0.3, 3, 0, 12, 1.2, 2, 0, 25).Count == 1 && _Ps14Rules.InputProblems(2, 0.3, 3, 5.01, 12, 1.2, 2, 0, 25).Count == 1, "inputs: DepartureAtr outside (0, 5]");
		Check(_Ps14Rules.InputProblems(2, 0.3, 3, 1, 3, 1.2, 2, 0, 25).Count == 1 && _Ps14Rules.InputProblems(2, 0.3, 3, 1, 61, 1.2, 2, 0, 25).Count == 1, "inputs: RevisitBars outside 4-60");
		Check(_Ps14Rules.InputProblems(2, 0.3, 3, 1, 12, 0, 2, 0, 25).Count == 1 && _Ps14Rules.InputProblems(2, 0.3, 3, 1, 12, 3.01, 2, 0, 25).Count == 1, "inputs: SlowRangeFrac outside (0, 3]");
		Check(_Ps14Rules.InputProblems(2, 0.3, 3, 1, 12, 1.2, -1, 0, 25).Count == 1 && _Ps14Rules.InputProblems(2, 0.3, 3, 1, 12, 1.2, 21, 0, 25).Count == 1, "inputs: LevelTolTicks outside 0-20");
		Check(_Ps14Rules.InputProblems(2, 0.3, 3, 1, 12, 1.2, 2, -1, 25).Count == 1 && _Ps14Rules.InputProblems(2, 0.3, 3, 1, 12, 1.2, 2, 121, 25).Count == 1 && _Ps14Rules.InputProblems(2, 0.3, 3, 1, 12, 1.2, 2, 0, -1).Count == 1, "inputs: NewsExitMinutes / NoEntryMinutesBeforeFlat");
		Check(_Ps14Rules.InputProblems(double.NaN, double.NaN, 3, double.NaN, 12, double.NaN, 2, 0, 25).Count == 4, "inputs: NaN doubles are invalid");
	}
}
