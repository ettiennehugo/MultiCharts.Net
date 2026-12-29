using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// _Dv07Rules (spec 53 sections 3, 4, 5, 5a, 8.1): the context skips, the HVN pair, the valley and waist, the balance gate, the first-send pieces, the one-order
// choice with its equal-distance tie-break, the stops and target, and input validation.
static partial class Program
{
	static void Rules()
	{
		// Section 4 step 2: context skips
		Check(_Dv07Rules.ContextKey(4, 5, true, false, 40) == "warmup", "fewer than 5 non-partial completed profiles -> warmup");
		Check(_Dv07Rules.ContextKey(5, 5, false, false, 40) == "no-composite", "composite null -> no-composite");
		Check(_Dv07Rules.ContextKey(5, 5, true, true, 40) == "composite-crosses-roll", "composite across a roll splice -> composite-crosses-roll");
		Check(_Dv07Rules.ContextKey(5, 5, true, false, double.NaN) == "warmup", "ATR20d NaN -> warmup");
		Check(_Dv07Rules.ContextKey(5, 5, true, false, 40) == null && _Dv07Rules.ContextKey(3, 3, true, false, 40) == null, "5 (or 3) non-partial sessions, roll-free composite, warm ATR20d -> levels");

		// HVN pair = the two largest peakVol nodes, not the outermost peaks
		int lo, up;
		double[] pk = { 4980, 4990, 5010, 5020 }, pv = { 50, 100, 90, 40 }, nl = { 4979, 4988, 5008, 5019 }, nh = { 4981, 4992, 5012, 5021 };
		Check(_Dv07Rules.PickPair(pk, pv, nl, nh, out lo, out up) && pk[lo] == 4990 && pk[up] == 5010, "HVN pair: the two largest peakVol nodes (4990 / 5010), not the outermost peaks (4980 / 5020)");
		double[] pk2 = { 4990, 5000, 5010 }, pv2 = { 100, 80, 80 }, nl2 = { 4989, 4999, 5008 }, nh2 = { 4991, 5001, 5012 };
		Check(_Dv07Rules.PickPair(pk2, pv2, nl2, nh2, out lo, out up) && pk2[lo] == 4990 && pk2[up] == 5010, "HVN pair tie on peakVol: the wider node wins");
		double[] nh3 = { 4991, 5001, 5011 }, nl3 = { 4989, 4999, 5009 };
		Check(_Dv07Rules.PickPair(pk2, pv2, nl3, nh3, out lo, out up) && pk2[lo] == 4990 && pk2[up] == 5000, "HVN pair tie on peakVol and width: the lower peak wins");
		Check(!_Dv07Rules.PickPair(new double[] { 5000 }, new double[] { 1 }, new double[] { 4999 }, new double[] { 5001 }, out lo, out up), "fewer than 2 HVNs -> no pair");

		// valley / waist
		double[] sm = _Dv07Rules.Smooth(new double[] { 3, 6, 9, 0 });
		Check(Near(sm[0], 4.5) && Near(sm[1], 6) && Near(sm[2], 5) && Near(sm[3], 4.5), "3-row centred mean, edges average the rows that exist (engine smoothing)");
		double[] px = { 4990, 4995, 5000, 5005, 5010 };
		double valley, waist;
		Check(_Dv07Rules.Valley(px, new double[] { 100, 40, 20, 40, 90 }, 4990, 5010, out valley, out waist) && valley == 20 && waist == 5000, "valley = the minimum smoothed row strictly between the peaks; waist = its price");
		Check(_Dv07Rules.Valley(px, new double[] { 100, 20, 50, 20, 90 }, 4990, 5010, out valley, out waist) && waist == 4995, "waist tie (two equal minima equidistant from the midpoint): the lower row");
		double[] px6 = { 4990, 4994, 4999, 5003, 5010 };
		Check(_Dv07Rules.Valley(px6, new double[] { 100, 20, 50, 20, 90 }, 4990, 5010, out valley, out waist) && waist == 5003, "waist tie: the row nearest the peaks' midpoint");
		Check(!_Dv07Rules.Valley(new double[] { 4990, 5010 }, new double[] { 1, 1 }, 4990, 5010, out valley, out waist), "no row strictly between the peaks -> no valley");
		Check(_Dv07Rules.ValleyOk(27, 100, 90, 0.30), "valley exactly 0.30 x the smaller peak qualifies (equality)");
		Check(!_Dv07Rules.ValleyOk(27.01, 100, 90, 0.30), "valley above 0.30 x the smaller peak -> no-double");
		_Dv07Double dd; string why;
		double[] dpx = { 4990, 4992.5, 4995, 5000, 5005, 5007.5, 5010 }, dvo = { 120, 90, 40, 10, 40, 90, 110 };
		Check(_Dv07Rules.FindDouble(new double[] { 4990, 5010 }, new double[] { 100, 100.5 }, new double[] { 4988, 5008 }, new double[] { 4992, 5012 }, dpx, dvo, 0.30, out dd, out why)
			&& dd.Lower == 4990 && dd.Upper == 5010 && dd.Waist == 5000 && why == null, "FindDouble: pair, smoothed valley (" + dd.Valley + ") and waist from the dense rows");
		Check(!_Dv07Rules.FindDouble(new double[] { 4990, 5010 }, new double[] { 30, 30 }, new double[] { 4988, 5008 }, new double[] { 4992, 5012 }, dpx, dvo, 0.30, out dd, out why) && why.Contains("valley("), "FindDouble: a shallow valley -> no-double with the detail");

		// balance gate
		Check(_Dv07Rules.OpenInside(4990, 5010, 5000) && !_Dv07Rules.OpenInside(4990, 5010, 4990) && !_Dv07Rules.OpenInside(4990, 5010, 5010) && !_Dv07Rules.OpenInside(4990, 5010, 5011), "OpenInside is strict: an open equal to a peak fails");
		Check(_Dv07Rules.OpenBeyond(+1, 4990, 4990) && !_Dv07Rules.OpenBeyond(+1, 4990, 4990.25) && _Dv07Rules.OpenBeyond(-1, 5010, 5010) && !_Dv07Rules.OpenBeyond(-1, 5010, 5009.75), "Off: a side whose open is at or beyond its level");

		// first-send pieces
		foreach (int s in new[] { +1, -1 })
		{
			double lv = s > 0 ? 4990 : 5010;
			Check(_Dv07Rules.Touched(s, lv + (s > 0 ? 5 : 0), lv - (s > 0 ? 0 : 5), lv) && !_Dv07Rules.Through(s, lv + (s > 0 ? 5 : 0), lv - (s > 0 ? 0 : 5), lv), S(s) + " an exact touch is a touch, not a crossing");
			Check(_Dv07Rules.Through(s, s > 0 ? lv + 5 : lv + 0.25, s > 0 ? lv - 0.25 : lv - 5, lv), S(s) + " one tick through is a crossing");
			Check(!_Dv07Rules.ApproachOk(s, lv, lv) && _Dv07Rules.ApproachOk(s, lv + s * 0.25, lv), S(s) + " approach side: a close at the level fails, a close 1 tick inside passes");
			Check(!_Dv07Rules.FirstSendOk(s, true, lv + s * 3, lv + s * 1, lv + s * 2, lv), S(s) + " a remembered crossing fails the first-send check");
			// stops and target
			double st = _Dv07Rules.StructuralStop(s, lv, 0.15, 50);
			Check(Near(st, lv - s * 7.5), S(s) + " structural stop = level -/+ 0.15 x ATR20d");
			Check(Near(_Dv07Rules.Widen(s, lv, _Dv07Rules.StructuralStop(s, lv, 0.15, 10), 14 * Tick), lv - s * 3.5), S(s) + " a 1.5-point stop is widened to the 14-tick floor");
			Check(_Dv07Rules.StopOk(s, lv, lv - s * Tick, Tick) && !_Dv07Rules.StopOk(s, lv, lv, Tick) && !_Dv07Rules.StopOk(s, lv, lv + s * Tick, Tick) && !_Dv07Rules.StopOk(s, lv, double.NaN, Tick), S(s) + " StopOk: at least 1 tick beyond the planned entry");
			Check(_Dv07Rules.TargetOk(s, lv + s * Tick, lv, Tick) && !_Dv07Rules.TargetOk(s, lv + s * 0.125, lv, Tick) && !_Dv07Rules.TargetOk(s, lv, lv, Tick), S(s) + " no-target when the waist is within 1 tick of the level");
		}

		// one order per bar: nearer level; equal distance -> the RTH open's side
		bool tie;
		Check(_Dv07Rules.PickSend(true, true, 4990, 5010, 4995, 5002, out tie) == +1 && !tie, "both live: the level nearer the close (lower)");
		Check(_Dv07Rules.PickSend(true, true, 4990, 5010, 5004, 4995, out tie) == -1 && !tie, "both live: the level nearer the close (upper)");
		Check(_Dv07Rules.PickSend(true, true, 4990, 5010, 5000, 5002, out tie) == -1 && tie, "equal distance, open above the midpoint -> upper (short)");
		Check(_Dv07Rules.PickSend(true, true, 4990, 5010, 5000, 4998, out tie) == +1 && tie, "equal distance, open below the midpoint -> lower (long)");
		Check(_Dv07Rules.PickSend(true, true, 4990, 5010, 5000, 5000, out tie) == +1 && tie, "equal distance, open exactly at the midpoint -> lower (long)");
		Check(_Dv07Rules.PickSend(false, true, 4990, 5010, 4991, 5000, out tie) == -1 && _Dv07Rules.PickSend(true, false, 4990, 5010, 5009, 5000, out tie) == +1 && _Dv07Rules.PickSend(false, false, 4990, 5010, 5000, 5000, out tie) == 0, "one live level is sent whatever the distance; none -> nothing");

		// section 8.1 input validation
		Check(_Dv07Rules.InputProblems(5, 0.30, 0.5, 0.15, 0, 25).Count == 0, "defaults are valid");
		Check(_Dv07Rules.InputProblems(2, 0.30, 0.5, 0.15, 0, 25).Count == 1 && _Dv07Rules.InputProblems(11, 0.30, 0.5, 0.15, 0, 25).Count == 1, "CompositeSessions outside 3-10 is invalid");
		Check(_Dv07Rules.InputProblems(5, 0, 0.5, 0.15, 0, 25).Count == 1 && _Dv07Rules.InputProblems(5, 1.01, 0.5, 0.15, 0, 25).Count == 1 && _Dv07Rules.InputProblems(5, 1, 0.5, 0.15, 0, 25).Count == 0, "ValleyFrac must be in (0, 1]");
		Check(_Dv07Rules.InputProblems(5, 0.3, -0.01, 0.15, 0, 25).Count == 1 && _Dv07Rules.InputProblems(5, 0.3, 1.01, 0.15, 0, 25).Count == 1 && _Dv07Rules.InputProblems(5, 0.3, 0, 0.15, 0, 25).Count == 0, "BalanceOverlap must be in [0, 1]");
		Check(_Dv07Rules.InputProblems(5, 0.3, 0.5, 0, 0, 25).Count == 1 && _Dv07Rules.InputProblems(5, 0.3, 0.5, 1.5, 0, 25).Count == 1, "StopAtrFrac must be in (0, 1]");
		Check(_Dv07Rules.InputProblems(5, 0.3, 0.5, 0.15, 121, 25).Count == 1 && _Dv07Rules.InputProblems(5, 0.3, 0.5, 0.15, -1, 25).Count == 1 && _Dv07Rules.InputProblems(5, 0.3, 0.5, 0.15, 0, -1).Count == 1, "NewsExitMinutes 0-120; NoEntryMinutesBeforeFlat >= 0");
		Check(_Dv07Rules.Clock(new TimeSpan(9, 45, 0)) == "09:45" && _Dv07Rules.Num(1234.5) == "1234.50", "InvariantCulture formatting with the escaped-colon clock");
	}
}
