using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Spec 24 sections 3, 4, 5, 5a, 8.1: the decision window, distance band, trigger, filters, stop, cost floor, T1 / runner, the T1 R test, sVWAP and the input checks.
static partial class Program
{
	static void Rules()
	{
		// Section 8.1: DecisionStartHHMM / DecisionEndHHMM (StartCalc throws ArgumentException on a non-null problem).
		Check(_A245Rules.DecisionWindowProblem(1000, 1430) == null, "window: the defaults 1000 / 1430 are valid");
		Check(_A245Rules.DecisionWindowProblem(930, 1430) != null && _A245Rules.DecisionWindowProblem(1060, 1430) != null && _A245Rules.DecisionWindowProblem(-5, 1430) != null, "window: start must be a valid HHMM after 0930");
		Check(_A245Rules.DecisionWindowProblem(1000, 1000) != null && _A245Rules.DecisionWindowProblem(1000, 945) != null && _A245Rules.DecisionWindowProblem(1000, 2460) != null, "window: end must be a valid HHMM after the start");
		// Section 4 step 5: 15-minute ET close times 10:00 and 14:30 are evaluated (inclusive), 09:45 and 14:45 are not.
		Check(!_A245Rules.InDecisionWindow(new TimeSpan(9, 45, 0), 1000, 1430) && _A245Rules.InDecisionWindow(new TimeSpan(10, 0, 0), 1000, 1430), "window: the 10:00 bar is the first decision (09:45 is not)");
		Check(_A245Rules.InDecisionWindow(new TimeSpan(14, 30, 0), 1000, 1430) && !_A245Rules.InDecisionWindow(new TimeSpan(14, 45, 0), 1000, 1430), "window: 14:30 is the last decision, inclusive (14:45 is not)");

		// Section 4 step 3: the distance band is inclusive at 0.5 and 2.5 x ATR30.
		double atr30 = 4.0;
		Check(_A245Rules.DistanceOk(5002, 5000, atr30, 0.5, 2.5) && _A245Rules.DistanceOk(5010, 5000, atr30, 0.5, 2.5), "distance: exactly 0.5 and 2.5 x ATR30 are inside (inclusive)");
		Check(!_A245Rules.DistanceOk(5001.75, 5000, atr30, 0.5, 2.5) && !_A245Rules.DistanceOk(5010.25, 5000, atr30, 0.5, 2.5), "distance: one tick inside 0.5 or beyond 2.5 x ATR30 fails");
		Check(_A245Rules.DistanceOk(4998, 5000, atr30, 0.5, 2.5) && _A245Rules.DistanceOk(4990, 5000, atr30, 0.5, 2.5), "distance: the short side (shelf below) uses the same absolute band");
		Check(!_A245Rules.DistanceOk(5005, 5000, double.NaN, 0.5, 2.5) && !_A245Rules.DistanceOk(5005, 5000, 0, 0.5, 2.5), "distance: ATR30 NaN or 0 never passes");

		// Section 4 step 7 / 5a: strict trigger (equality does not count) for both sides.
		Check(_A245Rules.Trigger(+1, 5005, 5004.75, 4998, 5000) && !_A245Rules.Trigger(+1, 5005, 5005, 4998, 5000) && !_A245Rules.Trigger(+1, 5005, 5004, 4998, 5005), "L trigger: close > prior 15m high and > sVWAP, equality rejected");
		Check(_A245Rules.Trigger(-1, 4995, 5002, 4995.25, 5000) && !_A245Rules.Trigger(-1, 4995, 5002, 4995, 5000) && !_A245Rules.Trigger(-1, 4995, 5002, 4996, 4995), "S trigger: close < prior 15m low and < sVWAP, equality rejected");
		Check(!_A245Rules.Trigger(+1, 5005, 5004, 4998, double.NaN) && !_A245Rules.Trigger(-1, 4995, 5002, double.NaN, 5000), "trigger: NaN sVWAP or prior bar never triggers");

		// Section 4 step 6 (a), I7: migration against; undefined with < 2 profiles or across a roll.
		Check(_A245Rules.MigrationAgainst(+1, 5, false, 4990, 5000) && !_A245Rules.MigrationAgainst(+1, 5, false, 5000, 4990) && !_A245Rules.MigrationAgainst(+1, 5, false, 5000, 5000), "L migration: against when mid0 < mid1 (equal is not against)");
		Check(_A245Rules.MigrationAgainst(-1, 5, false, 5000, 4990) && !_A245Rules.MigrationAgainst(-1, 5, false, 4990, 5000), "S migration: against when mid0 > mid1");
		Check(!_A245Rules.MigrationAgainst(+1, 1, false, 4990, 5000) && !_A245Rules.MigrationAgainst(-1, 1, false, 5000, 4990), "migration: fewer than 2 profiles never blocks (I7)");
		Check(!_A245Rules.MigrationAgainst(+1, 5, true, 4990, 5000) && !_A245Rules.MigrationAgainst(-1, 5, true, 5000, 4990), "migration: the older profile across a roll splice never blocks (I7)");
		Check(Near(_A245Rules.Mid(5010, 4990), 5000) && double.IsNaN(_A245Rules.Mid(0, 4990)), "migration: VA midpoint (vah + val) / 2, NaN without a VA");

		// Section 4 step 6 (b): HVN peaks strictly between the close and E_n; >= HvnBlockCount (2) blocks.
		var peaks = new List<double> { 5001, 5003, 5005, 5008 };
		Check(_A245Rules.HvnBetween(peaks, 5000, 5005) == 2, "HVN: peaks strictly between the close and E_n (the one at E_n does not count): 2");
		Check(_A245Rules.HvnBetween(peaks, 5010, 5005) == 1 && _A245Rules.HvnBetween(peaks, 5000, 5000.5) == 0, "HVN: the short side and an empty gap");

		// Section 5: stop = min(2-bar low, close - 1.0 x ATR15) - 1 tick (short mirror).
		Check(Near(_A245Rules.StructuralStop(+1, 4996, 5000, 1.0, 3.0, 1, Tick), 4995.75), "L stop: the 2-bar low (4996) is below close - ATR15 (4997): 4996 - 1 tick");
		Check(Near(_A245Rules.StructuralStop(+1, 4998, 5000, 1.0, 3.0, 1, Tick), 4996.75), "L stop: close - ATR15 (4997) is below the 2-bar low (4998): 4997 - 1 tick");
		Check(Near(_A245Rules.StructuralStop(-1, 5004, 5000, 1.0, 3.0, 1, Tick), 5004.25) && Near(_A245Rules.StructuralStop(-1, 5002, 5000, 1.0, 3.0, 1, Tick), 5003.25), "S stop: max(2-bar high, close + ATR15) + 1 tick");
		Check(_A245Rules.StopValid(+1, 5000, 4999.75, Tick) && !_A245Rules.StopValid(+1, 5000, 5000, Tick) && _A245Rules.StopValid(-1, 5000, 5000.25, Tick) && !_A245Rules.StopValid(-1, 5000, 4999.75, Tick), "stop-beyond-entry: the stop must be at least 1 tick beyond the entry");
		// Cost floor: a stop closer than the floor moves out; 0 (no cost row) leaves it.
		Check(Near(_A245Rules.Widen(+1, 5000, 4999, 14 * Tick), 4996.5) && Near(_A245Rules.Widen(-1, 5000, 5001, 14 * Tick), 5003.5), "cost floor: a 1-point stop widens to 14 ticks for both sides");
		Check(Near(_A245Rules.Widen(+1, 5000, 4990, 14 * Tick), 4990) && Near(_A245Rules.Widen(+1, 5000, 4999, 0), 4999), "cost floor: a wider stop or no cost row (0) is unchanged");

		// Section 5: T1 = E_n -/+ 1 tick, runner = E_f -/+ 1 tick.
		Check(Near(_A245Rules.Target(+1, 5006, 1, Tick), 5005.75) && Near(_A245Rules.Target(+1, 5008, 1, Tick), 5007.75), "L targets: T1 at E_n - 1 tick, runner at E_f - 1 tick");
		Check(Near(_A245Rules.Target(-1, 4994, 1, Tick), 4994.25) && Near(_A245Rules.Target(-1, 4992, 1, Tick), 4992.25) && Near(_A245Rules.Target(+1, 5006, 0, Tick), 5006), "S targets: E_n / E_f + 1 tick; offset 0 is the edge");
		// T1 < 1.0 R skips; exactly 1.0 R is allowed; R follows the widened stop (I10).
		Check(!_A245Rules.T1UnderR(+1, 5000, 5004, 4996, 1.0) && _A245Rules.T1UnderR(+1, 5000, 5003.75, 4996, 1.0), "L t1-under-r: exactly 1.0 R is allowed, one tick less skips");
		Check(!_A245Rules.T1UnderR(-1, 5000, 4996, 5004, 1.0) && _A245Rules.T1UnderR(-1, 5000, 4996.25, 5004, 1.0), "S t1-under-r: exactly 1.0 R is allowed, one tick less skips");
		double structural = 4999, widened = _A245Rules.Widen(+1, 5000, structural, 14 * Tick);
		Check(!_A245Rules.T1UnderR(+1, 5000, 5002, structural, 1.0) && _A245Rules.T1UnderR(+1, 5000, 5002, widened, 1.0), "t1-under-r (I10): R is measured to the cost-floor-widened stop (2 points < 3.5 R)");
		Check(_A245Rules.T1UnderR(+1, 5000, 4999.75, 4996, 0) && _A245Rules.T1UnderR(-1, 5000, 5000, 5004, 0), "t1-under-r: a T1 not beyond the entry is always under (even with MinT1R 0)");

		// Section 3 F-VWAP: sVWAP = sum(p x v) / sum(v), p = (H + L + C) / 3, v = max(1, Volume).
		var vw = new A245RthVwap();
		Check(double.IsNaN(vw.Vwap), "sVWAP: NaN before the first RTH bar");
		vw.Add(5003, 4997, 5000, 100); vw.Add(5012, 5006, 5009, 300);
		Check(Near(vw.Vwap, (5000 * 100 + 5009 * 300) / 400.0) && vw.Count == 2, "sVWAP: volume-weighted typical price");
		vw.Add(5021, 5015, 5018, 0);
		Check(Near(vw.Vwap, (5000 * 100 + 5009 * 300 + 5018 * 1) / 401.0), "sVWAP: a 0-volume bar weighs 1 (max(1, Volume))");
		vw.Reset();
		Check(double.IsNaN(vw.Vwap) && vw.Count == 0, "sVWAP: the day reset clears the accumulator");

		// Section 3 sample alignment / I5: the snapshot at the Data2 close time (equal time), else the latest before it.
		var ring = new A245SnapRing();
		DateTime d = new DateTime(2024, 6, 3);
		ring.Add(new A245Snap(d.AddHours(9).AddMinutes(14), 5000, 5004, 4996));
		ring.Add(new A245Snap(d.AddHours(9).AddMinutes(15), 5001, 5005, 4996));
		ring.Add(new A245Snap(d.AddHours(9).AddMinutes(16), 5002, 5006, 4996));
		Check(Near(ring.Find(d.AddHours(9).AddMinutes(15)).Vwap, 5001) && Near(ring.Find(d.AddHours(9).AddMinutes(15)).RthHigh, 5005), "snapshot: the Data1 bar whose time equals the 15-minute close (not the later bar where detection runs)");
		Check(ring.Find(d.AddHours(9)) == null, "snapshot: none before the first stored bar");
		ring.Add(new A245Snap(d.AddHours(9).AddMinutes(10), 1, 1, 1));
		Check(ring.Count == 3, "snapshot: an older or repeated time is ignored");

		// Section 8.1: input checks (Error, no trades).
		Check(_A245Rules.InputProblems(5, 4, 4, 0.5, 0.5, 2.5, 2.5, 1.0, 1.0, 1, 1, 1, 1, 0.60, 1.0, 1.0, 2, 0).Count == 0, "inputs: the locked defaults are valid");
		Check(_A245Rules.InputProblems(0, 4, 4, 0.5, 0.5, 2.5, 2.5, 1.0, 1.0, 1, 1, 1, 1, 0.60, 1.0, 1.0, 2, 0).Count == 1 && _A245Rules.InputProblems(6, 4, 4, 0.5, 0.5, 2.5, 2.5, 1.0, 1.0, 1, 1, 1, 1, 0.60, 1.0, 1.0, 2, 0).Count == 1, "inputs: ShelfAgeSessions must be 1..5");
		Check(_A245Rules.InputProblems(5, 1, 4, 0.5, 0.5, 2.5, 2.5, 1.0, 1.0, 1, 1, 1, 1, 0.60, 1.0, 1.0, 2, 0).Count == 1 && _A245Rules.InputProblems(5, 4, 41, 0.5, 0.5, 2.5, 2.5, 1.0, 1.0, 1, 1, 1, 1, 0.60, 1.0, 1.0, 2, 0).Count == 1, "inputs: ShelfMinRows must be 2..40");
		Check(_A245Rules.InputProblems(5, 4, 4, 0.5, 0.5, 0.5, 2.5, 1.0, 1.0, 1, 1, 1, 1, 0.60, 1.0, 1.0, 2, 0).Count == 1 && _A245Rules.InputProblems(5, 4, 4, -0.1, 0.5, 2.5, 2.5, 1.0, 1.0, 1, 1, 1, 1, 0.60, 1.0, 1.0, 2, 0).Count == 1, "inputs: MinDistAtr >= 0 and MaxDistAtr > MinDistAtr");
		Check(_A245Rules.InputProblems(5, 4, 4, 0.5, 0.5, 2.5, 2.5, 0, 1.0, 1, 1, 1, 1, 0.60, 1.0, 1.0, 2, 0).Count == 1 && _A245Rules.InputProblems(5, 4, 4, 0.5, 0.5, 2.5, 2.5, 1.0, 1.0, -1, 1, 1, 1, 0.60, 1.0, 1.0, 2, 0).Count == 1, "inputs: StopAtr > 0, StopBufferTicks >= 0");
		Check(_A245Rules.InputProblems(5, 4, 4, 0.5, 0.5, 2.5, 2.5, 1.0, 1.0, 1, 1, 1, -1, 0.60, 1.0, 1.0, 2, 0).Count == 1, "inputs: TargetOffsetTicks >= 0");
		Check(_A245Rules.InputProblems(5, 4, 4, 0.5, 0.5, 2.5, 2.5, 1.0, 1.0, 1, 1, 1, 1, 0, 1.0, 1.0, 2, 0).Count == 1 && _A245Rules.InputProblems(5, 4, 4, 0.5, 0.5, 2.5, 2.5, 1.0, 1.0, 1, 1, 1, 1, 60, 1.0, 1.0, 2, 0).Count == 1
			&& _A245Rules.InputProblems(5, 4, 4, 0.5, 0.5, 2.5, 2.5, 1.0, 1.0, 1, 1, 1, 1, 1.0, 1.0, 1.0, 2, 0).Count == 0, "inputs: T1ScalePct is a fraction in (0, 1] (60 = 0..100 style is rejected, 1 = 100% allowed)");
		Check(_A245Rules.InputProblems(5, 4, 4, 0.5, 0.5, 2.5, 2.5, 1.0, 1.0, 1, 1, 1, 1, 0.60, -1, 1.0, 2, 0).Count == 1 && _A245Rules.InputProblems(5, 4, 4, 0.5, 0.5, 2.5, 2.5, 1.0, 1.0, 1, 1, 1, 1, 0.60, 1.0, 1.0, 0, 0).Count == 1
			&& _A245Rules.InputProblems(5, 4, 4, 0.5, 0.5, 2.5, 2.5, 1.0, 1.0, 1, 1, 1, 1, 0.60, 1.0, 1.0, 2, 121).Count == 1, "inputs: MinT1R >= 0, HvnBlockCount >= 1, NewsExitMinutes 0..120");
		Check(_A245Rules.Num(double.NaN) == "NaN" && _A245Rules.Num(5000.25) == "5000.25", "Num: invariant formatting, NaN spelled out");
	}
}
