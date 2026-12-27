using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// _Ps07Rules (spec 10 sections 4, 5, 5a, 8; section 14 items 1, 2, 4, 5).
static partial class Program
{
	static _Ps07RangeRing Ring(int n, double each)
	{
		var r = new _Ps07RangeRing();
		for (int i = 0; i < n; i++) r.Add(each);
		return r;
	}

	static void Rules()
	{
		// Section 4 step 1: the drive window (09:30, 09:45] on the Data1 ET close time; classification on the first bar at or after 09:45 before 18:00.
		Check(!_Ps07Rules.InDriveWindow(Et(9, 30)) && _Ps07Rules.InDriveWindow(Et(9, 31)) && _Ps07Rules.InDriveWindow(Et(9, 45)) && !_Ps07Rules.InDriveWindow(Et(9, 46)), "drive window (09:30, 09:45] ET");
		Check(!_Ps07Rules.ClassifyNow(Et(9, 44)) && _Ps07Rules.ClassifyNow(Et(9, 45)) && _Ps07Rules.ClassifyNow(Et(9, 47)) && !_Ps07Rules.ClassifyNow(Et(18, 0)) && !_Ps07Rules.ClassifyNow(Et(3, 0)), "classify on the first bar at or after 09:45 ET, never in the evening or overnight session");

		// Section 14 item 4 (locked): 20-session ring of 09:30-09:45 high-low ranges; median of prior sessions; tod-warmup until 20.
		Check(Near(_Ps07Rules.Median(new List<double> { 3, 1, 2 }), 2) && Near(_Ps07Rules.Median(new List<double> { 4, 1, 3, 2 }), 2.5) && double.IsNaN(_Ps07Rules.Median(new List<double>())), "median: middle value (odd), mean of the two middle values (even), NaN when empty");
		var ring = new _Ps07RangeRing();
		for (int i = 1; i <= 25; i++) ring.Add(i);
		Check(ring.Count == 20 && Near(ring.Median, 15.5), "ring keeps the last 20 ranges (6..25, median 15.5): " + ring.Count + " / " + ring.Median);
		ring.Add(0); ring.Add(double.NaN); ring.Add(-1);
		Check(ring.Count == 20 && Near(ring.Median, 15.5), "ring ignores empty / NaN / negative ranges");
		string key, detail;
		int s19 = _Ps07Rules.Classify(5000, 5010, 4999, 5008, 19, 10, 0.6, 0.6, 0.10, 0.10, out key, out detail);
		Check(s19 == 0 && key == "tod-warmup" && detail.Contains("19 of 20"), "tod-warmup with 19 stored ranges (" + key + ": " + detail + ")");
		var r20 = Ring(19, 10);
		Check(r20.Count == 19, "19 ranges: not warm");
		r20.Add(10);
		Check(r20.Count == _Ps07Rules.RingSessions && Near(r20.Median, 10), "20 ranges: warm, median 10");

		// Section 4 steps 2-3 (long): range >= DriveMultLong x median, side from close0945 vs open, open within 10% of the low, close in the upper half.
		Check(_Ps07Rules.Classify(5000, 5010, 4999, 5008, 20, 10, 0.6, 0.6, 0.10, 0.10, out key, out detail) == +1 && key == null, "L drive: range 11 >= 6, openFrac 0.0909, close 5008 >= mid 5004.5");
		Check(_Ps07Rules.Classify(5000, 5010, 4999, 5008, 20, 20, 0.6, 0.6, 0.10, 0.10, out key, out detail) == 0 && key == "no-drive" && detail.Contains("DriveMult"), "L range test: 11 < 0.6 x 20 -> no-drive (" + detail + ")");
		Check(_Ps07Rules.Classify(5000, 5010, 4999, 5008, 20, 11, 1.0, 1.0, 0.10, 0.10, out key, out detail) == +1, "L range test inclusive: 11 >= 1.0 x 11 (sweep cell DriveMult 1.0)");
		Check(_Ps07Rules.Classify(5002, 5010, 4999, 5008, 20, 10, 0.6, 0.6, 0.10, 0.10, out key, out detail) == 0 && key == "no-drive" && detail.Contains("openFrac"), "L open-extreme test: (5002 - 4999) / 11 = 0.27 > 0.10 -> no-drive");
		Check(_Ps07Rules.Classify(5001, 5010, 5000, 5009, 20, 5, 0.6, 0.6, 0.10, 0.10, out key, out detail) == +1, "L open-extreme inclusive: (5001 - 5000) / 10 = 0.10 <= 0.10");
		Check(_Ps07Rules.Classify(5000, 5010, 4999, 5004, 20, 10, 0.6, 0.6, 0.10, 0.10, out key, out detail) == 0 && key == "no-drive" && detail.Contains("drive half"), "L drive-half test (Rev 1.3): close 5004 above the open but below mid 5004.5 -> no-drive");
		Check(_Ps07Rules.Classify(5000, 5010, 4999, 5004.5, 20, 10, 0.6, 0.6, 0.10, 0.10, out key, out detail) == +1, "L drive-half inclusive: close at mid 5004.5");
		Check(_Ps07Rules.Classify(5000, 5010, 4999, 5000, 20, 10, 0.6, 0.6, 0.10, 0.10, out key, out detail) == 0 && key == "no-drive" && detail.Contains("equals the open"), "side tie: close0945 = open -> no-drive");
		Check(_Ps07Rules.Classify(double.NaN, 5010, 4999, 5008, 20, 10, 0.6, 0.6, 0.10, 0.10, out key, out detail) == 0 && key == "no-drive", "unknown RTH open -> no-drive");
		Check(_Ps07Rules.Classify(5000, 5000, 5000, 5000, 20, 10, 0.6, 0.6, 0.10, 0.10, out key, out detail) == 0 && key == "no-drive", "empty range -> no-drive");
		// Section 5a (short mirror): open within 10% of the high, close in the lower half; only the candidate side's inputs apply (I9).
		Check(_Ps07Rules.Classify(5010, 5011, 5000, 5002, 20, 10, 0.6, 0.6, 0.10, 0.10, out key, out detail) == -1, "S drive: openFrac (5011 - 5010) / 11 = 0.09, close 5002 <= mid 5005.5");
		Check(_Ps07Rules.Classify(5008, 5011, 5000, 5002, 20, 10, 0.6, 0.6, 0.10, 0.10, out key, out detail) == 0 && detail.Contains("openFrac"), "S open-extreme test: (5011 - 5008) / 11 = 0.27 -> no-drive");
		Check(_Ps07Rules.Classify(5010, 5011, 5000, 5006, 20, 10, 0.6, 0.6, 0.10, 0.10, out key, out detail) == 0 && detail.Contains("drive half"), "S drive-half test: close 5006 below the open but above mid 5005.5 -> no-drive");
		Check(_Ps07Rules.Classify(5010, 5011, 5000, 5002, 20, 10, 100, 0.6, 0.0, 0.10, out key, out detail) == -1, "S uses DriveMultShort / OpenExtremePctShort only (the long inputs cannot block a short)");
		Check(_Ps07Rules.Classify(5000, 5010, 4999, 5008, 20, 10, 0.6, 100, 0.10, 0.0, out key, out detail) == +1, "L uses DriveMultLong / OpenExtremePctLong only");
		Check(_Ps07Rules.SideOf(5001, 5000) == 1 && _Ps07Rules.SideOf(4999, 5000) == -1 && _Ps07Rules.SideOf(5000, 5000) == 0, "side first from close0945 vs the open");
		Check(Near(_Ps07Rules.OpenFrac(+1, 5001, 5010, 5000), 0.1) && Near(_Ps07Rules.OpenFrac(-1, 5009, 5010, 5000), 0.1) && double.IsNaN(_Ps07Rules.OpenFrac(1, 5000, 5000, 5000)), "openFrac long from the low, short from the high");

		// Section 4 step 4 / 5a (locked section 14 item 2): depth = (D - p) / (D - O) long, (p - D) / (O - D) short, qualifying at >= 0.30.
		Check(Near(_Ps07Rules.Depth(+1, 5010, 5000, 5007), 0.3) && _Ps07Rules.DeepEnough(+1, 5010, 5000, 5007, 0.30), "L depth (5010 - 5007) / 10 = 0.30 qualifies (inclusive)");
		Check(!_Ps07Rules.DeepEnough(+1, 5010, 5000, 5007.25, 0.30) && Near(_Ps07Rules.Depth(+1, 5010, 5000, 5007.25), 0.275), "L depth 0.275 is shallow");
		Check(double.IsNaN(_Ps07Rules.Depth(+1, 5000, 5000, 4999)) && !_Ps07Rules.DeepEnough(+1, 4999, 5000, 4990, 0.30), "L needs D > O");
		Check(Near(_Ps07Rules.Depth(-1, 4990, 5000, 4993), 0.3) && _Ps07Rules.DeepEnough(-1, 4990, 5000, 4993, 0.30) && !_Ps07Rules.DeepEnough(-1, 4990, 5000, 4992.75, 0.30), "S depth (4993 - 4990) / 10 = 0.30 qualifies; 0.275 shallow");
		Check(!_Ps07Rules.DeepEnough(-1, 5001, 5000, 5005, 0.30), "S needs O > D");

		// HL / LH labels (section 4 step 4, 5a): long a pivot low labelled HL, short a pivot high labelled LH.
		Check(_Ps07Rules.PivotMatches(+1, false, EPs07PivotLabel.HL) && !_Ps07Rules.PivotMatches(+1, true, EPs07PivotLabel.HL) && !_Ps07Rules.PivotMatches(+1, false, EPs07PivotLabel.Other) && !_Ps07Rules.PivotMatches(+1, false, EPs07PivotLabel.LH), "L trigger pivot: a low labelled HL only");
		Check(_Ps07Rules.PivotMatches(-1, true, EPs07PivotLabel.LH) && !_Ps07Rules.PivotMatches(-1, false, EPs07PivotLabel.LH) && !_Ps07Rules.PivotMatches(-1, true, EPs07PivotLabel.HL), "S trigger pivot: a high labelled LH only");
		Check(!_Ps07Rules.PivotInWindow(Et(9, 45), 1130) && _Ps07Rules.PivotInWindow(Et(9, 50), 1130) && _Ps07Rules.PivotInWindow(Et(11, 29), 1130) && !_Ps07Rules.PivotInWindow(Et(11, 30), 1130), "pivot confirmed after 09:45 and before EntryValidUntilHHMM 11:30");
		Check(!_Ps07Rules.ExtremeAfterOpen(Et(9, 30)) && _Ps07Rules.ExtremeAfterOpen(Et(9, 35)) && !_Ps07Rules.ExtremeAfterOpen(Et(19, 0)) && !_Ps07Rules.ExtremeAfterOpen(Et(4, 0)), "pivot extreme inside today's RTH (after 09:30, before 18:00)");

		// Section 4 step 5 / section 5: buy-stop 1 tick above the confirming 5m bar, stop HL - 1 tick, floored; short mirrored.
		Check(Near(_Ps07Rules.StopTrigger(+1, 5008, 5005, Tick), 5008.25) && Near(_Ps07Rules.StopTrigger(-1, 5008, 5005, Tick), 5004.75), "stop trigger 1 tick beyond the confirming bar");
		Check(Near(_Ps07Rules.PivotStop(+1, 5006, Tick), 5005.75) && Near(_Ps07Rules.PivotStop(-1, 5006, Tick), 5006.25), "structural stop HL - 1 tick / LH + 1 tick");
		Check(Near(_Ps07Rules.Widen(+1, 5008.25, 5007.75, 14 * Tick), 5004.75) && Near(_Ps07Rules.Widen(-1, 5004.75, 5005.25, 14 * Tick), 5008.25), "cost floor widens a short stop (14 ticks) both sides");
		Check(Near(_Ps07Rules.Widen(+1, 5008.25, 5000, 14 * Tick), 5000) && Near(_Ps07Rules.Widen(+1, 5008.25, 5007.75, 0), 5007.75), "cost floor: a wide stop is kept; floor 0 (no cost row) leaves the stop unchanged");
		Check(_Ps07Rules.StopValid(+1, 5008, 5005) && !_Ps07Rules.StopValid(+1, 5005, 5008) && _Ps07Rules.StopValid(-1, 5005, 5008) && !_Ps07Rules.StopValid(1, double.NaN, 5000), "stop must sit on the loss side");
		Check(Near(_Ps07Rules.Target(+1, 5010, 5006, _Ps07Rules.TargetR15), 5016) && Near(_Ps07Rules.Target(-1, 5010, 5014, _Ps07Rules.TargetR1), 5006) && double.IsNaN(_Ps07Rules.Target(1, 5010, 5006, double.NaN)), "journal target: R15 1.5 R / R1 1.0 R; Trail none");
		Check(Near(_Ps07Rules.TargetR1, 1.0) && Near(_Ps07Rules.TargetR15, 1.5), "exit cells R1 = 1.0 R, R15 = 1.5 R (primary, locked)");

		// Section 5: 11:30 ET time stop (GxInvalidate) and its TIME label.
		Check(!_Ps07Rules.TimeStopDue(Et(11, 29), 1130) && _Ps07Rules.TimeStopDue(Et(11, 30), 1130) && _Ps07Rules.TimeStopDue(Et(12, 0), 1130) && !_Ps07Rules.TimeStopDue(Et(18, 5), 1130), "time stop due on the first closed bar at or after 11:30 ET");
		Check(_Ps07Rules.ExitLabel("INVALIDATE", Et(11, 31), 1130) == "TIME" && _Ps07Rules.ExitLabel("STOP", Et(11, 31), 1130) == "STOP" && _Ps07Rules.ExitLabel("INVALIDATE", Et(10, 0), 1130) == "INVALIDATE", "EXIT label: INVALIDATE at or after TimeStopHHMM is TIME");

		// EX-05 (PS-25 wiring, I5).
		var fill = new DateTime(2024, 6, 3, 10, 5, 0);
		Check(_Ps07Rules.Ex05Pivot(+1, true, EPs07PivotLabel.HL, fill.AddMinutes(10), fill) && !_Ps07Rules.Ex05Pivot(+1, true, EPs07PivotLabel.HL, fill, fill) && !_Ps07Rules.Ex05Pivot(+1, false, EPs07PivotLabel.HL, fill.AddMinutes(10), fill), "L EX-05: an HL low with its extreme after the fill bar");
		Check(_Ps07Rules.Ex05Pivot(-1, false, EPs07PivotLabel.LH, fill.AddMinutes(10), fill) && !_Ps07Rules.Ex05Pivot(-1, false, EPs07PivotLabel.HL, fill.AddMinutes(10), fill), "S EX-05: an LH high with its extreme after the fill bar");
		double tl, th;
		_Ps07Rules.Ex05Level(+1, 5007, out tl, out th);
		Check(Near(tl, 5007) && double.IsPositiveInfinity(th), "L EX-05 level: raw pivot price (no extra tick), the other side +inf");
		_Ps07Rules.Ex05Level(-1, 5007, out tl, out th);
		Check(double.IsNegativeInfinity(tl) && Near(th, 5007), "S EX-05 level: raw pivot price, the other side -inf");

		// Section 8.1 ranges (StartCalc Error + no trades).
		Check(_Ps07Rules.InputProblems(0.6, 0.6, 0.10, 0.10, 0.30, 0.30, 1130, 1130, 0, 25).Count == 0, "defaults are valid");
		Check(_Ps07Rules.InputProblems(0, 0.6, 0.10, 0.10, 0.30, 0.30, 1130, 1130, 0, 25).Count == 1, "DriveMult must be > 0");
		Check(_Ps07Rules.InputProblems(0.6, 0.6, 10, 0.10, 0.30, 0.30, 1130, 1130, 0, 25).Count == 1 && _Ps07Rules.InputProblems(0.6, 0.6, 0.10, 0.10, 30, 0.30, 1130, 1130, 0, 25).Count == 1, "fractions are 0..1 (10 / 30 rejected, never 0..100)");
		Check(_Ps07Rules.InputProblems(0.6, 0.6, 0.10, 0.10, 0.30, 0.30, 1200, 1130, 0, 25).Count == 1, "EntryValidUntilHHMM <= TimeStopHHMM");
		Check(_Ps07Rules.InputProblems(0.6, 0.6, 0.10, 0.10, 0.30, 0.30, 945, 1130, 0, 25).Count == 1 && _Ps07Rules.InputProblems(0.6, 0.6, 0.10, 0.10, 0.30, 0.30, 1061, 1130, 0, 25).Count == 1, "EntryValidUntilHHMM must be a valid HHMM after 09:45");
		Check(_Ps07Rules.InputProblems(0.6, 0.6, 0.10, 0.10, 0.30, 0.30, 1130, 1555, 0, 25).Count == 1, "TimeStopHHMM must be before 15:55");
		Check(_Ps07Rules.InputProblems(0.6, 0.6, 0.10, 0.10, 0.30, 0.30, 1130, 1130, 121, 25).Count == 1 && _Ps07Rules.InputProblems(0.6, 0.6, 0.10, 0.10, 0.30, 0.30, 1130, 1130, 0, -1).Count == 1, "NewsExitMinutes 0..120, NoEntryMinutesBeforeFlat >= 0");
	}
}
