using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Pure _PS12Rules checks (spec 38 sections 2, 3, 4, 5, 5a), long and short.
static partial class Program
{
	static TimeSpan T(int h, int m) { return new TimeSpan(h, m, 0); }

	static void Rules()
	{
		// Median over traded rows only; even count = upper middle.
		Check(Near(_PS12Rules.MedianTraded(new double[] { 5, 0, 10, 20 }), 10), "median: odd traded-row count (zero rows ignored)");
		Check(Near(_PS12Rules.MedianTraded(new double[] { 4, 1, 3, 2 }), 3), "median: even traded-row count takes the upper middle (index count / 2)");
		Check(Near(_PS12Rules.MedianTraded(new double[] { 0, 7, 0, 3, 0, 9, 1 }), 7), "median: zeros ignored, sorted 1,3,7,9 -> upper middle 7");
		Check(double.IsNaN(_PS12Rules.MedianTraded(new double[] { 0, 0 })), "median: no traded rows -> NaN");
		Check(_PS12Rules.BestRow(new double[] { 1, 9, 3 }) == 1 && _PS12Rules.BestRow(new double[0]) == -1, "best row: largest total");

		// Cluster row exactly 2 x median accepted; pause range exactly 0.7 x ATR accepted.
		Check(_PS12Rules.ClusterRowOk(20, 10, 2.0) && !_PS12Rules.ClusterRowOk(19.75, 10, 2.0) && !_PS12Rules.ClusterRowOk(20, 0, 2.0), "cluster row exactly 2 x median accepted; below rejected; median 0 rejected");
		Check(_PS12Rules.ClusterRowOk(30, 10, 3.0) && !_PS12Rules.ClusterRowOk(29, 10, 3.0), "cluster multiple Three");
		Check(_PS12Rules.ClusterMult(false) == 2.0 && _PS12Rules.ClusterMult(true) == 3.0, "EClusterMult maps to 2 / 3");
		Check(_PS12Rules.PauseOk(0.7 * 4, 4, 0.7) && !_PS12Rules.PauseOk(0.7 * 4 + 0.01, 4, 0.7) && !_PS12Rules.PauseOk(1, 0, 0.7), "pause range exactly 0.7 x ATR accepted; ATR 0 rejected");

		foreach (int side in new[] { +1, -1 })
		{
			Check(_PS12Rules.ClusterSideOk(side, 100 - side * 1, 100) && !_PS12Rules.ClusterSideOk(side, 100, 100) && !_PS12Rules.ClusterSideOk(side, 100 + side * 1, 100), S(side) + " cluster not beyond the close on the pullback side rejected (equality rejected)");
			Check(_PS12Rules.ValidityClose(side, 100 + side * 0.75, 100, 0.5) && !_PS12Rules.ValidityClose(side, 100 + side * 0.5, 100, 0.5), S(side) + " validity close strictly beyond cluster +/- delta; equal resets");
			Check(_PS12Rules.Touched(side, side > 0 ? 101 : 100, side > 0 ? 100 : 99, 100), S(side) + " touch at the cluster (equality)");
			Check(!_PS12Rules.Touched(side, side > 0 ? 101 : 99.75, side > 0 ? 100.25 : 99, 100), S(side) + " no touch one tick away");
			Check(_PS12Rules.TriggerPassed(side, 100, 100) && !_PS12Rules.TriggerPassed(side, 100 + side * 0.25, 100), S(side) + " trigger-passed at or through the cluster");

			// Stop at LVN low - 1 tick (short: LVN high + 1 tick).
			double[] lo = side > 0 ? new double[] { 95, 97, 101 } : new double[] { 103, 105, 99 };
			double[] hi = side > 0 ? new double[] { 96, 98, 102 } : new double[] { 104, 106, 100 };
			double st = _PS12Rules.StructuralStop(side, 100, Tick, lo, hi, true, false, 14);
			Check(Near(st, side > 0 ? 96.75 : 104.25), S(side) + " stop at the next LVN beyond the cluster, 1 tick beyond it (" + st + ")");
			double none = _PS12Rules.StructuralStop(side, 100, Tick, new double[0], new double[0], true, false, 14);
			Check(Near(none, 100 - side * 14 * Tick), S(side) + " no LVN -> floor stop (" + none + ")");
			double roll = _PS12Rules.StructuralStop(side, 100, Tick, lo, hi, true, true, 14);
			Check(Near(roll, 100 - side * 14 * Tick), S(side) + " composite across roll -> floor stop (" + roll + ")");
			double noCost = _PS12Rules.StructuralStop(side, 100, Tick, new double[0], new double[0], false, false, 0);
			Check(Near(noCost, 100) && !_PS12Rules.StopBeyondEntry(side, noCost, 100, Tick), S(side) + " no LVN and no cost row: stop at the cluster -> stop-beyond-entry");
			Check(Near(_PS12Rules.Widen(side, 100, 100 - side * 1, 14 * Tick), 100 - side * 3.5), S(side) + " short stop widened to the cost floor");
			Check(Near(_PS12Rules.Widen(side, 100, 100 - side * 5, 14 * Tick), 100 - side * 5), S(side) + " far stop not widened");
			Check(_PS12Rules.StopBeyondEntry(side, 100 - side * 0.25, 100, Tick) && !_PS12Rules.StopBeyondEntry(side, 100, 100, Tick), S(side) + " stop-beyond-entry boundary");
			Check(_PS12Rules.TargetOk(side, 100 + side * 1, 100) && !_PS12Rules.TargetOk(side, 100, 100) && !_PS12Rules.TargetOk(side, double.NaN, 100), S(side) + " target strictly beyond the planned entry");

			// HL / LH (delta 0).
			if (side > 0)
			{
				Check(_PS12Rules.HlConfirm(1, 101, 99.75, 100.5, 100.5, 99.5, 100), "L HL: low strictly above the touch bar low and close above the cluster");
				Check(!_PS12Rules.HlConfirm(1, 101, 99.5, 100.5, 100.5, 99.5, 100) && !_PS12Rules.HlConfirm(1, 101, 99.75, 100, 100.5, 99.5, 100), "L HL: equal low or close at the cluster is not an HL");
				Check(_PS12Rules.HlBroken(1, 100, 99.25, 100.5, 99.5) && !_PS12Rules.HlBroken(1, 100, 99.5, 100.5, 99.5), "L hl-lower-low strictly below");
			}
			else
			{
				Check(_PS12Rules.HlConfirm(-1, 100.25, 99, 99.5, 100.5, 99.5, 100), "S LH: high strictly below the touch bar high and close below the cluster");
				Check(!_PS12Rules.HlConfirm(-1, 100.5, 99, 99.5, 100.5, 99.5, 100) && !_PS12Rules.HlConfirm(-1, 100.25, 99, 100, 100.5, 99.5, 100), "S LH: equal high or close at the cluster is not an LH");
				Check(_PS12Rules.HlBroken(-1, 100.75, 100, 100.5, 99.5) && !_PS12Rules.HlBroken(-1, 100.5, 100, 100.5, 99.5), "S lh-higher-high strictly above");
			}
		}
		Check(_PS12Rules.HlTouchTicks == 0, "HL variant touch tolerance delta = 0 ticks");

		// RTH 30-minute bar test.
		TimeSpan rs = T(9, 30);
		Check(_PS12Rules.RthThirtyBar(true, T(10, 0), rs, TimeSpan.FromMinutes(30)), "30m bar closing 10:00 ET is an RTH cluster bar");
		Check(!_PS12Rules.RthThirtyBar(true, T(9, 30), rs, TimeSpan.FromMinutes(30)), "30m bar closing 09:30 ET starts before the RTH start");
		Check(!_PS12Rules.RthThirtyBar(false, T(8, 0), rs, TimeSpan.FromMinutes(30)), "overnight 30m bar is not a cluster bar");
		Check(!_PS12Rules.RthThirtyBar(true, T(12, 45), rs, TimeSpan.FromMinutes(15)), "30m bar cut short by an early close is not a cluster bar");

		// Send window (Rev 1.1 G1).
		Check(_PS12Rules.SendWindow(true, T(9, 45), true) && !_PS12Rules.SendWindow(true, T(9, 44), true) && !_PS12Rules.SendWindow(false, T(19, 0), true) && !_PS12Rules.SendWindow(true, T(15, 31), false), "send window: RTH bar, ET close >= 09:45, entryOpen");

		Check(_PS12Rules.TrueRange(10, 8, 9) == 2 && _PS12Rules.TrueRange(10, 8, 12) == 4, "true range");
		Check(_PS12Rules.InputProblems(0.7, 0.7, 2, 2, 2, 20, 0, 25).Count == 0 && _PS12Rules.InputProblems(0, 0.7, -1, 2, 0, 0, 121, -1).Count == 6, "input ranges");
		Check(_PS12Rules.Clock(T(9, 5)) == "09:05", "clock format");
	}
}
