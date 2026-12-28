using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Setup filter, edges, opened-in-void, stop cap and floor, targets, attempt rules, the sent-entry outcome and input validation (spec 42 sections 4, 5, 8).
static partial class Program
{
	static void Rules()
	{
		// Setup: K = 2, both pi >= 0.30, depth >= 0.5, mu2 - mu1 >= 1.0 x ATR30. atr30 = 10.
		double[] pi = { 0.45, 0.55 }, mu = { 5000, 5012 }, depth = { 0.7 };
		Check(_A227Rules.SetupSkip(2, pi, mu, depth, 0.30, 0.5, 1.0, 10) == null, "setup: K = 2, pi ok, depth ok, separation ok passes");
		Check(_A227Rules.SetupSkip(2, new[] { 0.30, 0.70 }, mu, depth, 0.30, 0.5, 1.0, 10) == null, "setup: pi equal to MinComponentPi passes");
		Check(_A227Rules.SetupSkip(2, new[] { 0.2999, 0.70 }, mu, depth, 0.30, 0.5, 1.0, 10) == "pi-low", "setup: pi below the floor is pi-low");
		Check(_A227Rules.SetupSkip(1, pi, mu, depth, 0.30, 0.5, 1.0, 10) == "not-bimodal", "setup: K = 1 is not-bimodal");
		Check(_A227Rules.SetupSkip(3, pi, mu, depth, 0.30, 0.5, 1.0, 10) == "not-bimodal", "setup: K = 3 is not-bimodal");
		Check(_A227Rules.SetupSkip(2, pi, mu, new[] { double.NaN }, 0.30, 0.5, 1.0, 10) == "void-shallow", "setup: NaN depth is void-shallow");
		Check(_A227Rules.SetupSkip(2, pi, mu, new double[0], 0.30, 0.5, 1.0, 10) == "void-shallow", "setup: no void is void-shallow");
		Check(_A227Rules.SetupSkip(2, pi, mu, new[] { 0.5 }, 0.30, 0.5, 1.0, 10) == null, "setup: depth equal to MinVoidDepth passes");
		Check(_A227Rules.SetupSkip(2, pi, new[] { 5000.0, 5010.0 }, depth, 0.30, 0.5, 1.0, 10) == null, "setup: separation equal to MinSepAtr30 x ATR passes");
		Check(_A227Rules.SetupSkip(2, pi, new[] { 5000.0, 5009.75 }, depth, 0.30, 0.5, 1.0, 10) == "too-close", "setup: separation below MinSepAtr30 x ATR is too-close");
		Check(_A227Rules.SetupSkip(2, pi, mu, depth, 0.30, 0.5, 1.0, double.NaN) == "warmup", "setup: NaN ATR(14, 30m) is warmup");

		// Edges.
		Check(Near(_A227Rules.Edge1(5000, 2, 1.0), 5002) && Near(_A227Rules.Edge2(5012, 3, 1.0), 5009), "edges: E1 = mu1 + 1 sd1, E2 = mu2 - 1 sd2");
		Check(Near(_A227Rules.Edge1(5000, 2, 0.5), 5001) && Near(_A227Rules.Edge2(5012, 3, 0.5), 5010.5), "edges: EdgeSigma 0.5 halves the offsets");
		Check(!(_A227Rules.Edge1(5000, 2, 1.0) < _A227Rules.Edge1(5000, 2, 1.0)), "edges: E1 >= E2 (equal) fails E1 < E2 (no-void-gap)");

		// Opened in void.
		Check(_A227Rules.OpenedInVoid(5005, 5002, 5009), "opened-in-void: open strictly inside (E1, E2)");
		Check(!_A227Rules.OpenedInVoid(5002, 5002, 5009) && !_A227Rules.OpenedInVoid(5009, 5002, 5009), "opened-in-void: open equal to E1 or E2 is not inside");
		Check(!_A227Rules.OpenedInVoid(0, 5002, 5009), "opened-in-void: unknown open (0) is not inside");

		// Window.
		Check(!_A227Rules.InEntryWindow(T(9, 40)) && _A227Rules.InEntryWindow(T(9, 45)) && _A227Rules.InEntryWindow(T(14, 30)) && !_A227Rules.InEntryWindow(T(14, 35)), "window: [09:45, 14:30] inclusive");

		foreach (int side in new[] { +1, -1 })
		{
			// Long: mu1 5000, entry 5004, tick 0.25, ATR5 2. Short mirror: mu2 5012, entry 5008.
			double muNear = side > 0 ? 5000 : 5012, entry = side > 0 ? 5004 : 5008;
			double st = _A227Rules.StructuralStop(side, entry, muNear, Tick, 1.0, 2);
			Check(Near(st, side > 0 ? 5002 : 5010), S(side) + " stop: cap brings the stop closer to the entry (" + st + ")");
			double st2 = _A227Rules.StructuralStop(side, entry, muNear, Tick, 1.0, 10);
			Check(Near(st2, side > 0 ? 4999.75 : 5012.25), S(side) + " stop: a wide cap leaves the structural stop mu -/+ 1 tick (" + st2 + ")");
			Check(double.IsNaN(_A227Rules.StructuralStop(side, entry, muNear, Tick, 1.0, double.NaN)), S(side) + " stop: NaN ATR5 gives NaN (warmup)");
			// Floor widening once from the stored floor.
			double w = _A227Rules.Widen(side, entry, st, 12 * Tick);
			Check(Near(w, entry - side * 3), S(side) + " floor: a stop closer than the floor moves out to entry -/+ floor (" + w + ")");
			Check(Near(_A227Rules.Widen(side, entry, st, 0), st), S(side) + " floor: no cost row (0) leaves the stop unchanged");
			Check(Near(_A227Rules.Widen(side, entry, st2, 3 * Tick), st2), S(side) + " floor: a stop already beyond the floor stays");
			Check(_A227Rules.StopOk(side, entry, w, Tick) && !_A227Rules.StopOk(side, entry, entry, Tick) && !_A227Rules.StopOk(side, entry, entry + side * Tick, Tick), S(side) + " stop-beyond-entry: at least 1 tick beyond the entry");

			// Targets: long far mu2, short far mu1. Widened stop 0.75 away: R = 0.75, 1.2 R = 0.9.
			double far = entry + side * 3.6;
			Check(_A227Rules.TargetOk(side, entry, far, w, 1.2), S(side) + " no-target: far mu exactly 1.2 R away passes");
			Check(!_A227Rules.TargetOk(side, entry, entry + side * 3.5, w, 1.2), S(side) + " no-target: far mu closer than 1.2 R on the widened stop fails");
			Check(!_A227Rules.TargetOk(side, entry, entry - side * 1, w, 1.2), S(side) + " no-target: far mu behind the entry fails");
			double t1Beyond = entry + side * 1, t1Not = entry - side * 0.25;
			Check(_A227Rules.ScalePlan(side, entry, t1Beyond) && !_A227Rules.ScalePlan(side, entry, t1Not) && !_A227Rules.ScalePlan(side, entry, entry), S(side) + " T1 fallback: scale only when the far edge is strictly beyond the entry");
		}

		Check(_A227Rules.SideBlocked(false, true, +1) && !_A227Rules.SideBlocked(false, true, -1) && _A227Rules.SideBlocked(true, false, -1) && !_A227Rules.SideBlocked(false, false, +1), "side: LongOnly blocks shorts, ShortOnly blocks longs");
		foreach (string k in new[] { "size-0", "stop-beyond-entry", "no-target", "side-off" }) Check(_A227Rules.ConsumesAttempt(k), "attempt: " + k + " uses the day's attempt");
		foreach (string k in new[] { "event-blackout", "news", "roll-window", "entry-cutoff", "position-open", "outside-window", "warmup" }) Check(!_A227Rules.ConsumesAttempt(k), "attempt: " + k + " keeps the day's attempt");

		// Sent-entry check after exitBar().
		Check(_A227Rules.SentOutcome(true, 0, true) == 1, "sent: flat, m_sent, GxArmed = unfilled (disarm, log unfilled)");
		Check(_A227Rules.SentOutcome(true, 0, false) == 2, "sent: flat, m_sent, !GxArmed = filled and closed on the fill bar (completed trade, no unfilled)");
		Check(_A227Rules.SentOutcome(true, 1, true) == 0 && _A227Rules.SentOutcome(false, 0, true) == 0, "sent: an open position or no sent entry is not checked");

		// Inputs.
		Check(_A227Rules.InputProblems(0.30, 0.5, 1.0, 1.0, 1.0, 1.0, 1.0, 1.2, 1.2, 90, 0, 25).Count == 0, "inputs: defaults are valid");
		Check(_A227Rules.InputProblems(0.5, 1, 1.0, 1.0, 1.0, 1.0, 1.0, 1.2, 1.2, 0, 120, 0).Count == 0, "inputs: range ends 0.5, 1, 0, 120, 0 are valid");
		Check(_A227Rules.InputProblems(0.51, 0.5, 1.0, 1.0, 1.0, 1.0, 1.0, 1.2, 1.2, 90, 0, 25).Count == 1, "inputs: MinComponentPi > 0.5 invalid");
		Check(_A227Rules.InputProblems(0, 0.5, 1.0, 1.0, 1.0, 1.0, 1.0, 1.2, 1.2, 90, 0, 25).Count == 1, "inputs: MinComponentPi 0 invalid");
		Check(_A227Rules.InputProblems(0.3, 1.01, 1.0, 1.0, 1.0, 1.0, 1.0, 1.2, 1.2, 90, 0, 25).Count == 1, "inputs: MinVoidDepth > 1 invalid");
		Check(_A227Rules.InputProblems(0.3, 0.5, 0, 1.0, 1.0, 1.0, 1.0, 1.2, 1.2, 90, 0, 25).Count == 1, "inputs: MinSepAtr30 0 invalid");
		Check(_A227Rules.InputProblems(0.3, 0.5, 1, 0, 1.0, 1.0, 1.0, 1.2, 1.2, 90, 0, 25).Count == 1, "inputs: EdgeSigmaLong 0 invalid");
		Check(_A227Rules.InputProblems(0.3, 0.5, 1, 1, 1.0, 1.0, -1, 1.2, 1.2, 90, 0, 25).Count == 1, "inputs: StopCapAtrShort < 0 invalid");
		Check(_A227Rules.InputProblems(0.3, 0.5, 1, 1, 1.0, 1.0, 1, 1.2, double.NaN, 90, 0, 25).Count == 1, "inputs: MinTargetRShort NaN invalid");
		Check(_A227Rules.InputProblems(0.3, 0.5, 1, 1, 1.0, 1.0, 1, 1.2, 1.2, 391, 0, 25).Count == 1, "inputs: TimeStopMinutes 391 invalid");
		Check(_A227Rules.InputProblems(0.3, 0.5, 1, 1, 1.0, 1.0, 1, 1.2, 1.2, 90, 121, 25).Count == 1, "inputs: NewsExitMinutes 121 invalid");
		Check(_A227Rules.InputProblems(0.3, 0.5, 1, 1, 1.0, 1.0, 1, 1.2, 1.2, 90, 0, -1).Count == 1, "inputs: NoEntryMinutesBeforeFlat -1 invalid");
		Check(_A227Rules.Hhmm(T(9, 45)) == "09:45" && _A227Rules.Hhmm(T(14, 30)) == "14:30", "time: invariant HH:mm");
	}
}
