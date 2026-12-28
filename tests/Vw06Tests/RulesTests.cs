using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// _Vw06Rules and _Vw06RthVwap (spec 31 sections 2, 3, 4, 5, 5a, 8.1): RTH bars by ET close time, the 11:00 window, the HL / LH label, the inclusive skew and
// pullback boundaries, the confirming-bar search, the trigger, trigger-passed, the sigma stop and the floor, the target and stop sides, hl-broken, expiry,
// the side filter, the input ranges and the invariant formatting. Long and short are checked separately.
static partial class Program
{
	static void Rules()
	{
		TimeSpan end = Et(16, 0), early = Et(13, 0);
		// RTH value bars: ET close in (09:30, RTH value end]; the 09:30 bar is excluded (Batch 6 B1), the 16:00 bar included, an early close honoured.
		Check(!_Vw06Rules.RthValueBar(Et(9, 30), end), "the 09:30 bar is not an RTH value bar (accumulator excludes it)");
		Check(_Vw06Rules.RthValueBar(Et(9, 31), end) && _Vw06Rules.RthValueBar(Et(16, 0), end) && !_Vw06Rules.RthValueBar(Et(16, 1), end), "09:31 and 16:00 are RTH value bars, 16:01 is not");
		Check(_Vw06Rules.RthValueBar(Et(13, 0), early) && !_Vw06Rules.RthValueBar(Et(13, 1), early), "an early close (13:00) ends the RTH value bars");

		// Window (section 4 step 2, locked item 4): strictly after SkewStartHHMM and inside RTH.
		Check(!_Vw06Rules.InWindow(Et(11, 0), 1100, end), "a pivot confirmed at 11:00 is rejected (strictly after)");
		Check(_Vw06Rules.InWindow(Et(11, 5), 1100, end), "a pivot confirmed at 11:05 is accepted");
		Check(!_Vw06Rules.InWindow(Et(16, 5), 1100, end) && _Vw06Rules.InWindow(Et(16, 0), 1100, end), "the window ends at the RTH value end (16:00 in, 16:05 out)");
		Check(_Vw06Rules.InWindow(Et(10, 35), 1030, end) && !_Vw06Rules.InWindow(Et(10, 30), 1030, end), "SkewStartHHMM 1030 moves the window");

		// Labels (section 4 step 3): HL lows are long, LH highs are short; anything else is ignored.
		Check(_Vw06Rules.PivotSide(false, EVw06PivotLabel.HL) == 1 && _Vw06Rules.PivotSide(true, EVw06PivotLabel.LH) == -1, "HL low = long, LH high = short");
		Check(_Vw06Rules.PivotSide(false, EVw06PivotLabel.Other) == 0 && _Vw06Rules.PivotSide(true, EVw06PivotLabel.Other) == 0 && _Vw06Rules.PivotSide(true, EVw06PivotLabel.HL) == 0 && _Vw06Rules.PivotSide(false, EVw06PivotLabel.LH) == 0,
			"the HL / LH label is required (an LL / HH / None pivot, or a label on the wrong side, is ignored)");

		foreach (int side in new[] { +1, -1 })
		{
			// Skew (locked item 3): dev POC - VWAP >= 0.5 sigma (short: VWAP - dev POC); exactly 0.5 sigma accepted.
			double vwap = 5000, sigma = 4;
			Check(_Vw06Rules.SkewOk(side, vwap + side * 2.0, vwap, sigma, 0.5), S(side) + " skew exactly 0.5 sigma is accepted (inclusive)");
			Check(!_Vw06Rules.SkewOk(side, vwap + side * 1.75, vwap, sigma, 0.5), S(side) + " skew below 0.5 sigma is rejected");
			Check(!_Vw06Rules.SkewOk(side, vwap - side * 2.0, vwap, sigma, 0.5), S(side) + " a skew on the wrong side of VWAP is rejected");
			Check(_Vw06Rules.SkewOk(side, vwap + side * 4.0, vwap, sigma, 1.0) && !_Vw06Rules.SkewOk(side, vwap + side * 3.75, vwap, sigma, 1.0), S(side) + " sweep cell 1 sigma: 1 sigma accepted, less rejected");
			Check(!_Vw06Rules.SkewOk(side, vwap + side * 2.0, vwap, 0, 0.5) && !_Vw06Rules.SkewOk(side, double.NaN, vwap, sigma, 0.5), S(side) + " sigma 0 or a NaN POC never passes the skew");
			Check(Near(_Vw06Rules.SkewSigmas(side, vwap + side * 3.0, vwap, sigma), 0.75) && double.IsNaN(_Vw06Rules.SkewSigmas(side, 5001, vwap, 0)), S(side) + " skew in sigma = 0.75; NaN when sigma is 0");

			// Pullback (locked item 5): price <= VWAP - 0.25 sigma (short: >= VWAP + 0.25 sigma); exactly at the level accepted.
			Check(_Vw06Rules.PullbackOk(side, vwap - side * 1.0, vwap, sigma, 0.25), S(side) + " pullback exactly VWAP -/+ 0.25 sigma is accepted (inclusive)");
			Check(!_Vw06Rules.PullbackOk(side, vwap - side * 0.75, vwap, sigma, 0.25), S(side) + " a pivot not far enough through VWAP is rejected");
			Check(_Vw06Rules.PullbackOk(side, vwap, vwap, sigma, 0) && !_Vw06Rules.PullbackOk(side, vwap + side * 0.25, vwap, sigma, 0), S(side) + " PullbackSigma 0: at VWAP accepted, the other side rejected");

			// Trigger (section 4 step 4): 1 tick beyond the confirming bar.
			double trig = _Vw06Rules.Trigger(side, 4999.5, 4998, Tick);
			Check(Near(trig, side > 0 ? 4999.75 : 4997.75), S(side) + " trigger = confirming " + (side > 0 ? "high + 1 tick" : "low - 1 tick") + " (" + trig + ")");
			// trigger-passed on the current Data1 close (at or beyond).
			Check(_Vw06Rules.TriggerPassed(side, trig, trig) && _Vw06Rules.TriggerPassed(side, trig + side * Tick, trig) && !_Vw06Rules.TriggerPassed(side, trig - side * Tick, trig), S(side) + " trigger-passed when the close is at or beyond the trigger");

			// Stop (section 5): VWAP -/+ 1.5 sigma; the floor widens a short stop only.
			double stop = _Vw06Rules.SigmaStop(side, vwap, sigma, 1.5);
			Check(Near(stop, side > 0 ? 4994 : 5006), S(side) + " stop = VWAP -/+ 1.5 sigma (" + stop + ")");
			double entry = side > 0 ? 4999.75 : 5000.25;
			Check(Near(_Vw06Rules.Widen(side, entry, stop, 14 * Tick), stop), S(side) + " a stop already beyond the floor is unchanged");
			double near = side > 0 ? 4998 : 5002;
			Check(Near(_Vw06Rules.Widen(side, entry, near, 14 * Tick), side > 0 ? 4996.25 : 5003.75), S(side) + " a stop inside the floor is widened to floorTicks from the entry");
			Check(Near(_Vw06Rules.Widen(side, entry, near, 0), near), S(side) + " floor 0 (no cost row) leaves the stop unchanged");
			// stop-beyond-entry: at least 1 tick on the protective side.
			Check(_Vw06Rules.StopOk(side, entry, entry - side * Tick, Tick) && !_Vw06Rules.StopOk(side, entry, entry, Tick) && !_Vw06Rules.StopOk(side, entry, entry + side * Tick, Tick), S(side) + " stop-beyond-entry unless the stop is at least 1 tick on the protective side");
			// no-target: the developing POC at least 1 tick beyond the planned entry.
			Check(_Vw06Rules.TargetOk(side, entry + side * Tick, entry, Tick) && !_Vw06Rules.TargetOk(side, entry, entry, Tick) && !_Vw06Rules.TargetOk(side, entry - side * Tick, entry, Tick) && !_Vw06Rules.TargetOk(side, double.NaN, entry, Tick),
				S(side) + " no-target unless the developing POC is at least 1 tick beyond the planned entry");
			// hl-broken: a 5-minute close beyond the pivot.
			double piv = side > 0 ? 4998 : 5002;
			Check(_Vw06Rules.HlBroken(side, piv - side * Tick, piv) && !_Vw06Rules.HlBroken(side, piv, piv) && !_Vw06Rules.HlBroken(side, piv + side * Tick, piv), S(side) + " hl-broken on a 5-minute close strictly beyond the pivot (a close at the pivot keeps it)");
			// Side input.
			Check(_Vw06Rules.SideOff(side, side < 0, side > 0) && !_Vw06Rules.SideOff(side, true, true), S(side) + " the Side input blocks only its side");
		}

		// Expiry (locked item 6): EntryValidBars new 5-minute closes after the first send.
		Check(!_Vw06Rules.Expired(0, 2) && !_Vw06Rules.Expired(1, 2) && _Vw06Rules.Expired(2, 2), "expiry after 2 new 5-minute closes");

		// Confirming bar by p.confirmTime (section 4 step 4): k <= 12, else -1; the search stops at an older bar or an unreadable one.
		DateTime c = new DateTime(2024, 6, 4, 11, 5, 0);
		Func<int, DateTime?> bars = k => c.AddMinutes(15 - 5 * k);   // k 0 = 11:20, 1 = 11:15, 2 = 11:10, 3 = 11:05
		Check(_Vw06Rules.FindConfirmBar(bars, c, 12) == 3, "the confirming bar is found by its time (k = 3), not assumed to be bar 0");
		Check(_Vw06Rules.FindConfirmBar(k => c.AddMinutes(-5 * k), c, 12) == 0, "a pivot committed on its own bar is k = 0");
		Check(_Vw06Rules.FindConfirmBar(k => c.AddMinutes(100 - 5 * k), c, 12) == -1, "more than 12 bars back: no-confirm-bar");
		Check(_Vw06Rules.FindConfirmBar(k => c.AddMinutes(12 - 5 * k), c, 12) == -1, "no bar with exactly that time (a gap): no-confirm-bar");
		Check(_Vw06Rules.FindConfirmBar(k => k < 2 ? (DateTime?)c.AddMinutes(30 - 5 * k) : null, c, 12) == -1, "an unreadable bar ends the search");

		// The RTH VWAP accumulator (section 3 F-VWAP): p = (H + L + C) / 3, v = max(1, Volume), engine sigma.
		var a = new _Vw06RthVwap();
		Check(double.IsNaN(a.Vwap) && double.IsNaN(a.Sigma) && a.Count == 0, "an empty accumulator has no VWAP / sigma (warmup)");
		a.Add(102, 98, 100, 100);    // p 100
		Check(Near(a.Vwap, 100) && Near(a.Sigma, 0), "one bar: VWAP = typical price, sigma 0 (warmup until sigma > 0)");
		a.Add(106, 102, 104, 300);   // p 104
		Check(Near(a.Vwap, (100 * 100 + 104 * 300) / 400.0), "volume-weighted VWAP: " + a.Vwap);
		double m = (100 * 100 + 104 * 300) / 400.0, var = (100.0 * 100 * 100 + 104.0 * 104 * 300) / 400.0 - m * m;
		Check(Near(a.Sigma, Math.Sqrt(var), 1e-9), "sigma = sqrt(sum p^2 v / sum v - VWAP^2): " + a.Sigma);
		var z = new _Vw06RthVwap();
		z.Add(101, 99, 100, 0); z.Add(105, 103, 104, double.NaN);
		Check(Near(z.Vwap, 102) && z.Count == 2, "a zero or NaN volume counts as 1 (max(1, Volume))");
		a.Reset();
		Check(a.Count == 0 && double.IsNaN(a.Vwap), "Reset clears the accumulator (the day reset)");

		// Input ranges (section 8.1).
		Check(_Vw06Rules.InputProblems(1100, 0.5, 0.5, 0.25, 0.25, 1.5, 1.5, 2, 2, 0, 25).Count == 0, "the locked defaults are valid");
		Check(_Vw06Rules.InputProblems(931, 1, 1, 0, 0, 0.1, 0.1, 1, 12, 120, 0).Count == 0 && _Vw06Rules.InputProblems(1530, 1, 1, 0, 0, 0.1, 0.1, 12, 1, 0, 0).Count == 0, "the range edges are valid (0931, 1530, pullback 0, valid 1 / 12, news 120, cut-off 0)");
		foreach (int bad in new[] { 930, 1531, 1060, 2400, -1 })
			Check(_Vw06Rules.InputProblems(bad, 0.5, 0.5, 0.25, 0.25, 1.5, 1.5, 2, 2, 0, 25).Count == 1, "SkewStartHHMM " + bad + " is invalid");
		Check(_Vw06Rules.InputProblems(1100, 0, 0.5, 0.25, 0.25, 1.5, 1.5, 2, 2, 0, 25).Count == 1 && _Vw06Rules.InputProblems(1100, 0.5, -1, 0.25, 0.25, 1.5, 1.5, 2, 2, 0, 25).Count == 1, "SkewSigma must be > 0");
		Check(_Vw06Rules.InputProblems(1100, 0.5, 0.5, -0.01, 0.25, 1.5, 1.5, 2, 2, 0, 25).Count == 1 && _Vw06Rules.InputProblems(1100, 0.5, 0.5, 0.25, double.NaN, 1.5, 1.5, 2, 2, 0, 25).Count == 1, "PullbackSigma must be >= 0");
		Check(_Vw06Rules.InputProblems(1100, 0.5, 0.5, 0.25, 0.25, 0, 1.5, 2, 2, 0, 25).Count == 1 && _Vw06Rules.InputProblems(1100, 0.5, 0.5, 0.25, 0.25, 1.5, -1, 2, 2, 0, 25).Count == 1, "StopSigma must be > 0");
		Check(_Vw06Rules.InputProblems(1100, 0.5, 0.5, 0.25, 0.25, 1.5, 1.5, 0, 13, 0, 25).Count == 2, "EntryValidBars must be 1 to 12");
		Check(_Vw06Rules.InputProblems(1100, 0.5, 0.5, 0.25, 0.25, 1.5, 1.5, 2, 2, 121, -1).Count == 2, "NewsExitMinutes 0 to 120, NoEntryMinutesBeforeFlat >= 0");

		// Formatting (section 9): invariant ET HH:mm and numbers.
		Check(_Vw06Rules.Clock(Et(9, 5)) == "09:05" && _Vw06Rules.Clock(Et(16, 0)) == "16:00", "Clock prints invariant HH:mm");
		Check(_Vw06Rules.Num(4999.75) == "4999.75" && _Vw06Rules.Num(double.NaN) == "NaN" && _Vw06Rules.Num(double.PositiveInfinity) == "+inf", "Num prints invariant numbers");
		Check(_Vw06Rules.ValidHhmm(1100) && !_Vw06Rules.ValidHhmm(1160) && _Vw06Rules.Hhmm(1105) == Et(11, 5), "HHMM helpers");
	}
}
