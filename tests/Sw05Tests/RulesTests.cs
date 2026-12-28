using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// _Sw05Rules (spec 30 sections 4, 5, 5a, 8): the decision bar, the composite context, the gap and acceptance, the stop and the cost floor,
// stop-beyond-entry, Side, the AVWAP wrong-side skip and the trail test, the input ranges. Long and short separately.
static partial class Program
{
	static void Rules()
	{
		TimeSpan rth = Et(9, 30);
		// Section 4 step 3: the decision bar is the RTH value bar whose ET close equals the RTH start + FirstHourMinutes (10:30 on ES / NQ).
		Check(_Sw05Rules.Decision(true, Et(10, 30), rth, 60, false) == ESw05Decision.Decide, "decision: the 10:30 ET close (RTH start + 60) is the decision bar");
		Check(_Sw05Rules.Decision(true, Et(10, 29), rth, 60, false) == ESw05Decision.None, "decision: 10:29 ET is before the decision bar");
		Check(_Sw05Rules.Decision(true, Et(9, 31), rth, 60, false) == ESw05Decision.None, "decision: the first RTH bar is not the decision bar");
		Check(_Sw05Rules.Decision(true, Et(10, 31), rth, 60, false) == ESw05Decision.Missed, "decision: a 10:31 ET RTH bar with no decision yet = no-decision-bar (missing data)");
		Check(_Sw05Rules.Decision(true, Et(10, 30), rth, 60, true) == ESw05Decision.None && _Sw05Rules.Decision(true, Et(10, 31), rth, 60, true) == ESw05Decision.None, "decision: once per day (decided days do nothing)");
		Check(_Sw05Rules.Decision(false, Et(10, 30), rth, 60, false) == ESw05Decision.None && _Sw05Rules.Decision(false, Et(20, 0), rth, 60, false) == ESw05Decision.None, "decision: non-RTH bars never decide or miss (RTH by ET close, not IsRth())");
		Check(_Sw05Rules.Decision(true, Et(10, 0), rth, 30, false) == ESw05Decision.Decide && _Sw05Rules.Decision(true, Et(11, 30), rth, 120, false) == ESw05Decision.Decide, "decision: FirstHourMinutes 30 -> 10:00, 120 -> 11:30");
		Check(_Sw05Rules.Decision(true, Et(9, 30), Et(9, 0), 30, false) == ESw05Decision.Decide, "decision: an instrument RTH start (09:00) + 30 = 09:30");

		// Section 3 / section 4 step 2 (locked item 1): 20 completed non-partial profiles, a composite, no splice, ATR20d > 0.
		Check(_Sw05Rules.ContextKey(19, 20, true, false, 40) == "warmup", "context: a composite of 19 sessions is warmup");
		Check(_Sw05Rules.ContextKey(20, 20, true, false, 40) == null && _Sw05Rules.ContextKey(25, 20, true, false, 40) == null, "context: 20 completed non-partial sessions are ready");
		Check(_Sw05Rules.ContextKey(20, 20, false, false, 40) == "no-composite", "context: no composite = no-composite");
		Check(_Sw05Rules.ContextKey(20, 20, true, true, 40) == "composite-crosses-roll", "context: a composite across a splice = composite-crosses-roll");
		Check(_Sw05Rules.ContextKey(20, 20, true, false, double.NaN) == "warmup" && _Sw05Rules.ContextKey(20, 20, true, false, 0) == "warmup", "context: ATR20d NaN or 0 = warmup");
		Check(_Sw05Rules.ContextKey(9, 10, true, false, 40) == "warmup" && _Sw05Rules.ContextKey(10, 10, true, false, 40) == null, "context: the K-FL 10-session composite");

		// Section 4 step 4 / 5a (locked item 2): inclusive gap, strict acceptance.
		double vah = 5000, val = 4980, atr = 40;   // 0.25 x ATR20d = 10
		Check(_Sw05Rules.GapSide(5010, vah, val, atr, 0.25, 0.25) == +1, "L gap: open exactly VAH + 0.25 x ATR20d is a gap (inclusive)");
		Check(_Sw05Rules.GapSide(5009.75, vah, val, atr, 0.25, 0.25) == 0, "L gap: one tick short of VAH + 0.25 x ATR20d is no gap");
		Check(_Sw05Rules.GapSide(4970, vah, val, atr, 0.25, 0.25) == -1, "S gap: open exactly VAL - 0.25 x ATR20d is a gap (inclusive)");
		Check(_Sw05Rules.GapSide(4970.25, vah, val, atr, 0.25, 0.25) == 0, "S gap: one tick short of VAL - 0.25 x ATR20d is no gap");
		Check(_Sw05Rules.GapSide(4990, vah, val, atr, 0.25, 0.25) == 0 && _Sw05Rules.GapSide(0, vah, val, atr, 0.25, 0.25) == 0 && _Sw05Rules.GapSide(double.NaN, vah, val, atr, 0.25, 0.25) == 0, "gap: an open inside value, or no RTH open, is no gap");
		Check(_Sw05Rules.GapSide(5020, vah, val, atr, 0.5, 0.25) == +1 && _Sw05Rules.GapSide(5019.75, vah, val, atr, 0.5, 0.25) == 0 && _Sw05Rules.GapSide(4960, vah, val, atr, 0.25, 0.5) == -1, "gap: GapAtrLong / GapAtrShort apply per side");
		Check(_Sw05Rules.GapSide(5000, vah, val, atr, 0, 0) == +1, "gap: GapAtr 0 = an open at the edge");
		Check(_Sw05Rules.Accepted(+1, 5000.25, vah, val) && !_Sw05Rules.Accepted(+1, 5000, vah, val), "L acceptance: a close strictly above VAH; a close equal to VAH is not accepted");
		Check(_Sw05Rules.Accepted(-1, 4979.75, vah, val) && !_Sw05Rules.Accepted(-1, 4980, vah, val), "S acceptance: a close strictly below VAL; a close equal to VAL is not accepted");
		Check(!_Sw05Rules.Accepted(0, 6000, vah, val) && !_Sw05Rules.Accepted(+1, double.NaN, vah, val), "acceptance: no side or NaN close is never accepted");
		int side;
		Check(_Sw05Rules.SetupKey(5010, vah, val, atr, 0.25, 0.25, 5012, out side) == null && side == +1, "L setup: gap and acceptance");
		Check(_Sw05Rules.SetupKey(4970, vah, val, atr, 0.25, 0.25, 4975, out side) == null && side == -1, "S setup: gap and acceptance (mirror)");
		Check(_Sw05Rules.SetupKey(5005, vah, val, atr, 0.25, 0.25, 5012, out side) == "no-gap" && side == 0, "setup: no-gap");
		Check(_Sw05Rules.SetupKey(5010, vah, val, atr, 0.25, 0.25, 5000, out side) == "not-accepted" && side == +1, "L setup: gap but the 10:30 close back at VAH = not-accepted");
		Check(_Sw05Rules.SetupKey(4970, vah, val, atr, 0.25, 0.25, 4980, out side) == "not-accepted" && side == -1, "S setup: gap but the 10:30 close back at VAL = not-accepted");

		// Section 5 (locked item 6): the stop is the composite edge, widened to the cost floor; stop-beyond-entry.
		foreach (int sd in new[] { +1, -1 })
		{
			double edge = _Sw05Rules.Stop(sd, vah, val);
			Check(Near(edge, sd > 0 ? vah : val), S(sd) + " stop: the composite edge (" + edge + ")");
			double entry = sd > 0 ? 5012 : 4968;   // 12 points beyond the edge
			Check(Near(_Sw05Rules.Widen(sd, entry, edge, 14 * Tick), edge), S(sd) + " floor: a 12-point stop is wider than 14 ticks, unchanged");
			double near = sd > 0 ? 5001 : 4979;     // 1 point beyond the edge
			double w = _Sw05Rules.Widen(sd, near, edge, 14 * Tick);
			Check(Near(w, near - sd * 3.5), S(sd) + " floor: a 1-point stop widens to 14 ticks (" + w + ")");
			Check(Near(_Sw05Rules.Widen(sd, near, edge, 0), edge), S(sd) + " floor: no cost row (floor 0) leaves the stop unchanged");
			Check(_Sw05Rules.StopBeyondEntryOk(sd, near, edge, Tick), S(sd) + " stop-beyond-entry: a 1-point stop passes");
			Check(_Sw05Rules.StopBeyondEntryOk(sd, sd > 0 ? 5000.25 : 4979.75, edge, Tick), S(sd) + " stop-beyond-entry: exactly 1 tick passes");
			Check(!_Sw05Rules.StopBeyondEntryOk(sd, sd > 0 ? 5000.1 : 4979.9, edge, Tick), S(sd) + " stop-beyond-entry: less than 1 tick (off-grid composite edge) is skipped");
			Check(!_Sw05Rules.StopBeyondEntryOk(sd, edge, edge, Tick) && !_Sw05Rules.StopBeyondEntryOk(sd, sd > 0 ? 4999 : 4981, edge, Tick), S(sd) + " stop-beyond-entry: a stop at or past the entry is skipped");
			Check(!_Sw05Rules.StopBeyondEntryOk(sd, double.NaN, edge, Tick) && !_Sw05Rules.StopBeyondEntryOk(sd, near, edge, 0), S(sd) + " stop-beyond-entry: NaN entry or no tick is skipped");
		}

		// Section 4 step 8: Side.
		Check(_Sw05Rules.SideAllowed(false, false, +1) && _Sw05Rules.SideAllowed(false, false, -1), "side: Both allows both");
		Check(_Sw05Rules.SideAllowed(true, false, +1) && !_Sw05Rules.SideAllowed(true, false, -1), "side: LongOnly blocks the short (side-off)");
		Check(!_Sw05Rules.SideAllowed(false, true, +1) && _Sw05Rules.SideAllowed(false, true, -1), "side: ShortOnly blocks the long (side-off)");
		Check(!_Sw05Rules.SideAllowed(false, false, 0), "side: no side is never allowed");

		// Section 4 step 5 (Rev 1.1 G4b) and section 5 trail (locked item 5): strict, equality allowed.
		Check(_Sw05Rules.AvwapWrongSide(+1, 5004.75, 5005) && !_Sw05Rules.AvwapWrongSide(+1, 5005, 5005) && !_Sw05Rules.AvwapWrongSide(+1, 5006, 5005), "L avwap-wrong-side: a 10:30 close strictly below the AVWAP; equality allowed");
		Check(_Sw05Rules.AvwapWrongSide(-1, 4975.25, 4975) && !_Sw05Rules.AvwapWrongSide(-1, 4975, 4975) && !_Sw05Rules.AvwapWrongSide(-1, 4974, 4975), "S avwap-wrong-side: a 10:30 close strictly above the AVWAP; equality allowed");
		Check(!_Sw05Rules.AvwapWrongSide(+1, 5000, double.NaN) && !_Sw05Rules.AvwapWrongSide(-1, 5000, double.NaN), "avwap-wrong-side: no AVWAP never blocks");
		Check(_Sw05Rules.TrailExit(+1, 5004.75, 5005) && !_Sw05Rules.TrailExit(+1, 5005, 5005), "L trail: a close strictly below the AVWAP exits; equality does not");
		Check(_Sw05Rules.TrailExit(-1, 4975.25, 4975) && !_Sw05Rules.TrailExit(-1, 4975, 4975), "S trail: a close strictly above the AVWAP exits; equality does not");
		Check(Near(_Sw05Rules.Typical(12, 6, 9), 9) && _Sw05Rules.Weight(0) == 1 && _Sw05Rules.Weight(double.NaN) == 1 && _Sw05Rules.Weight(250) == 250, "AVWAP inputs: p = (H + L + C) / 3, v = max(1, volume)");
		Check(_Sw05Rules.ExitLabel("INVALIDATE") == "AVWAP-TRAIL" && _Sw05Rules.ExitLabel("TIME") == "HOLD" && _Sw05Rules.ExitLabel("STOP") == "STOP", "exit labels: INVALIDATE -> AVWAP-TRAIL, TIME -> HOLD");

		// Section 8.1 input ranges.
		Check(_Sw05Rules.InputProblems(20, 60, 0.25, 0.25, 1, 0, 25).Count == 0, "inputs: the locked defaults are valid");
		Check(_Sw05Rules.InputProblems(2, 30, 0, 0, 5, 120, 0).Count == 0 && _Sw05Rules.InputProblems(60, 120, 3, 3, 2, 0, 0).Count == 0, "inputs: the range ends are valid");
		Check(_Sw05Rules.InputProblems(1, 60, 0.25, 0.25, 1, 0, 25).Count == 1 && _Sw05Rules.InputProblems(61, 60, 0.25, 0.25, 1, 0, 25).Count == 1, "inputs: CompositeSessions outside 2 to 60");
		Check(_Sw05Rules.InputProblems(20, 29, 0.25, 0.25, 1, 0, 25).Count == 1 && _Sw05Rules.InputProblems(20, 121, 0.25, 0.25, 1, 0, 25).Count == 1, "inputs: FirstHourMinutes outside 30 to 120");
		Check(_Sw05Rules.InputProblems(20, 60, -0.01, 0.25, 1, 0, 25).Count == 1 && _Sw05Rules.InputProblems(20, 60, 0.25, double.NaN, 1, 0, 25).Count == 1, "inputs: GapAtrLong / GapAtrShort negative or NaN");
		Check(_Sw05Rules.InputProblems(20, 60, 0.25, 0.25, 0, 0, 25).Count == 1 && _Sw05Rules.InputProblems(20, 60, 0.25, 0.25, 6, 0, 25).Count == 1, "inputs: HoldSessions outside 1 to 5");
		Check(_Sw05Rules.InputProblems(20, 60, 0.25, 0.25, 1, -1, 25).Count == 1 && _Sw05Rules.InputProblems(20, 60, 0.25, 0.25, 1, 121, 25).Count == 1, "inputs: NewsExitMinutes outside 0 to 120");
		Check(_Sw05Rules.InputProblems(20, 60, 0.25, 0.25, 1, 0, -1).Count == 1, "inputs: NoEntryMinutesBeforeFlat negative");
		Check(_Sw05Rules.Num(double.NaN) == "NaN" && _Sw05Rules.Num(1.5) == "1.5" && _Sw05Rules.Num(double.PositiveInfinity) == "+inf", "Num: invariant formatting");
	}
}
