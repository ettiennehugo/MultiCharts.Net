using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// _A232Rules and _A232Levels (spec 37 sections 2, 3, 4, 5, 5a): component edges and centres, the reference edge, the RTH / 10:00 tests, the stop and
// its floor widening, the target and the MinTargetR test against the floor-widened stop, the tracker reason mapping, Side and the attempt rule.
static partial class Program
{
	static _A232Levels Levels(double[] mu, double[] sd, double vwap, double sigma)
	{
		var l = new _A232Levels();
		l.Build(true, true, null, mu, sd, vwap, sigma, Tick);
		return l;
	}

	static void Rules()
	{
		// ---- section 3: component edges and centres ----
		var lv = Levels(new[] { -1.0, 1.0 }, new[] { 0.5, 0.4 }, 5000, 10);
		Check(lv.Ok && lv.K == 2, "levels: two components built from an ok result");
		Check(Near(lv.Centres[0], 4990) && Near(lv.Centres[1], 5010), "centre_k = priorVwap + mu_k x sigmaHat (" + lv.Centres[0] + ", " + lv.Centres[1] + ")");
		Check(Near(lv.Upper[0], 4995) && Near(lv.Lower[0], 4985) && Near(lv.Upper[1], 5014) && Near(lv.Lower[1], 5006), "edge_k+/- = priorVwap + (mu_k +/- sd_k) x sigmaHat");
		var lr = Levels(new[] { 0.0 }, new[] { 0.333 }, 5000, 10);   // 5003.33 / 4996.67
		Check(Near(lr.Upper[0], 5003.5) && Near(lr.Lower[0], 4996.5), "edges rounded to the tick away from the centre (" + lr.Upper[0] + ", " + lr.Lower[0] + ")");
		var lt = Levels(new[] { 0.0 }, new[] { 0.5 }, 5000, 10);
		Check(Near(lt.Upper[0], 5005) && Near(lt.Lower[0], 4995), "an edge already on a tick stays");
		Check(Near(_A232Rules.RoundAway(5000.1, Tick, true), 5000.25) && Near(_A232Rules.RoundAway(5000.1, Tick, false), 5000.0), "RoundAway up / down");

		// ---- section 4 step 2 (G10): tracker reasons ----
		var l0 = new _A232Levels();
		l0.Build(false, false, null, null, null, double.NaN, double.NaN, Tick);
		Check(!l0.Ok && l0.Key == "warmup", "LastSigma == null -> warmup");
		l0.Build(true, false, "no sessions", null, null, double.NaN, double.NaN, Tick);
		Check(!l0.Ok && l0.Key == "warmup", "\"no sessions\" -> warmup");
		l0.Build(true, false, "insufficient window", null, null, 5000, double.NaN, Tick);
		Check(!l0.Ok && l0.Key == "insufficient-window", "\"insufficient window\" -> insufficient-window (no levels)");
		l0.Build(true, false, "fit failed", null, null, 5000, double.NaN, Tick);
		Check(!l0.Ok && l0.Key == "fit-failed", "\"fit failed\" -> fit-failed");
		l0.Build(true, true, null, null, null, 5000, 10, Tick);
		Check(!l0.Ok && l0.Key == "fit-failed", "ok without a mixture -> fit-failed");

		// ---- section 4 step 3: the reference edge ----
		double[] up = { 4995, 5014 }, lo = { 4985, 5006 };
		Check(Near(_A232Rules.ReferenceEdge(+1, 5000, up, lo), 5014), "long reference edge = the lowest upper edge strictly above the previous close");
		Check(Near(_A232Rules.ReferenceEdge(+1, 4990, up, lo), 4995), "long reference edge below the lower component's upper edge");
		Check(double.IsNaN(_A232Rules.ReferenceEdge(+1, 5020, up, lo)), "no upper edge above the previous close: no reference");
		Check(Near(_A232Rules.ReferenceEdge(+1, 4995, up, lo), 5014), "an upper edge equal to the previous close is not strictly above");
		Check(Near(_A232Rules.ReferenceEdge(-1, 5000, up, lo), 4985), "short reference edge = the highest lower edge strictly below the previous close");
		Check(Near(_A232Rules.ReferenceEdge(-1, 5010, up, lo), 5006), "short reference edge above the lower component");
		Check(double.IsNaN(_A232Rules.ReferenceEdge(-1, 4980, up, lo)), "no lower edge below the previous close: no reference");
		Check(_A232Rules.Beyond(+1, 5014.25, 5014) && !_A232Rules.Beyond(+1, 5014, 5014) && !_A232Rules.Beyond(+1, 5013, 5014), "long: strictly above the edge; on the edge does not count");
		Check(_A232Rules.Beyond(-1, 4984.75, 4985) && !_A232Rules.Beyond(-1, 4985, 4985) && !_A232Rules.Beyond(-1, 4986, 4985), "short: strictly below the edge; on the edge does not count");
		Check(!_A232Rules.Beyond(+1, 6000, double.NaN), "no reference edge: never beyond");

		// ---- section 2 / 4: RTH and 10:00 ----
		TimeSpan rth = T(9, 30);
		Check(!_A232Rules.RthBar(false, T(9, 30), rth, 15), "the 09:30 close is not an RTH value bar");
		Check(_A232Rules.RthBar(true, T(9, 45), rth, 15), "the 09:45 15-minute bar (start 09:30) counts");
		Check(!_A232Rules.RthBar(true, T(9, 40), rth, 15), "a 15-minute bar spanning 09:30 (start 09:25) is not counted");
		Check(!_A232Rules.RthBar(false, T(16, 15), rth, 15), "after the RTH value end: not counted");
		Check(_A232Rules.Is15Close(T(10, 0)) && _A232Rules.Is15Close(T(10, 15)) && !_A232Rules.Is15Close(T(10, 1)), "15-minute closes: ET close minute divisible by 15");
		Check(_A232Rules.Is30Close(T(10, 30)) && !_A232Rules.Is30Close(T(10, 15)), "30-minute closes: ET close minute divisible by 30");
		Check(_A232Rules.AfterEntryStart(T(10, 0)) && !_A232Rules.AfterEntryStart(T(9, 45)) && _A232Rules.AfterEntryStart(T(10, 15)), "the 15-minute close at exactly 10:00 ET counts (G10)");

		// ---- section 5: stop, floor, target ----
		foreach (int side in new[] { +1, -1 })
		{
			string n = S(side);
			double edge = side > 0 ? 5014 : 4985;
			double stop = _A232Rules.StructuralStop(side, edge, 0.3, 10);
			Check(Near(stop, edge - side * 3), n + " stop = broken edge back inside by 0.3 x ATR(14, 30m) (" + stop + ")");
			Check(double.IsNaN(_A232Rules.StructuralStop(side, edge, 0.3, double.NaN)), n + " ATR NaN: stop NaN (warmup)");
			double entry = side > 0 ? 5016 : 4983;
			Check(Near(_A232Rules.Widen(side, entry, stop, 6), entry - side * 6), n + " a stop closer than the floor is widened to the floor from the entry");
			Check(Near(_A232Rules.Widen(side, entry, stop, 1), stop), n + " a stop beyond the floor is unchanged");
			Check(Near(_A232Rules.Widen(side, entry, stop, 0), stop), n + " no cost row (floor 0): the stop is unchanged");
			Check(!_A232Rules.StopBeyondEntry(side, entry, stop, Tick) && _A232Rules.StopBeyondEntry(side, entry, entry, Tick) && _A232Rules.StopBeyondEntry(side, entry, entry + side * 1, Tick), n + " stop-beyond-entry: the stop must be at least 1 tick beyond the entry");
			double[] centres = { 4990, 5010, 5030 };
			Check(Near(_A232Rules.Target(+1, 5016, centres), 5030) && Near(_A232Rules.Target(-1, 4994, centres), 4990) && Near(_A232Rules.Target(-1, 5012, centres), 5010), n + " target = the next component centre in the trade direction");
			Check(double.IsNaN(_A232Rules.Target(side, side > 0 ? 5031 : 4989, centres)), n + " no centre beyond the entry -> no-target");
			// MinTargetR against the floor-widened stop (G11): entry 5016, structural stop 5014.5 (risk 1.5), widened to 5012.5 (risk 3.5).
			double e2 = side > 0 ? 5016 : 4984, st = e2 - side * 1.5, wd = _A232Rules.Widen(side, e2, st, 3.5), tg = e2 + side * 3.6;
			Check(_A232Rules.FarEnough(side, e2, st, tg, 1.2) && !_A232Rules.FarEnough(side, e2, wd, tg, 1.2), n + " MinTargetR is measured against the floor-widened stop (3.6 >= 1.2 x 1.5 but < 1.2 x 3.5)");
			Check(_A232Rules.FarEnough(side, e2, wd, e2 + side * 4.2, 1.2) && !_A232Rules.FarEnough(side, e2, wd, e2 + side * 4.0, 1.2), n + " target exactly 1.2 R accepted; just under skipped");
		}

		// ---- section 4 steps 6-7 ----
		Check(_A232Rules.SideAllows(EA232SideRule.Both, 1) && _A232Rules.SideAllows(EA232SideRule.Both, -1) && !_A232Rules.SideAllows(EA232SideRule.LongOnly, -1)
			&& _A232Rules.SideAllows(EA232SideRule.LongOnly, 1) && !_A232Rules.SideAllows(EA232SideRule.ShortOnly, 1) && _A232Rules.SideAllows(EA232SideRule.ShortOnly, -1), "Side filters the trade direction");
		Check(_A232Rules.ConsumesAttempt(null) && _A232Rules.ConsumesAttempt("size-0") && _A232Rules.ConsumesAttempt("no-target") && _A232Rules.ConsumesAttempt("stop-beyond-entry") && _A232Rules.ConsumesAttempt("side-off"),
			"attempt: the sent entry and size-0 / no-target / stop-beyond-entry / side-off use the day's attempt");
		Check(!_A232Rules.ConsumesAttempt("event-blackout") && !_A232Rules.ConsumesAttempt("news") && !_A232Rules.ConsumesAttempt("entry-cutoff") && !_A232Rules.ConsumesAttempt("roll-window"),
			"attempt: event-blackout / news / entry-cutoff (and roll-window) keep the day's attempt");

		// ---- inputs ----
		Check(_A232Rules.InputProblems(0.3, 0.3, 1.2, 1.2, 0).Count == 0, "default inputs valid");
		Check(_A232Rules.InputProblems(0, 0.3, 1.2, 1.2, 0).Count == 1 && _A232Rules.InputProblems(0.3, 0.3, -1, 1.2, 0).Count == 1 && _A232Rules.InputProblems(0.3, 0.3, 1.2, 1.2, 121).Count == 1, "invalid StopAtr / MinTargetR / NewsExitMinutes reported");
		Check(_A232Rules.Hhmm(T(10, 0)) == "10:00", "time() prints ET HH:mm");
	}
}
