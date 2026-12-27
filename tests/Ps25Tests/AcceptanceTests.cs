using System;
using PowerLanguage.Function;

// Spec 07 section 10 acceptance cases through the engine's own DvpAccept (the primitives dvpAccepted wraps; PS-25 passes
// countTrigger = true and its per-side DeltaAtr). Arrays are newest first; every bar has its OWN rail price.
static partial class Program
{
	const int Len = 8;
	static double[] Closes(int side, params double[] offsets)   // offsets in points beyond the rail (side-signed), newest first
	{
		var c = new double[Len];
		for (int k = 0; k < Len; k++) c[k] = k < offsets.Length ? 5000 + side * offsets[k] : 5000 - side * 3;
		return c;
	}
	static double[] Rails(double p) { var r = new double[Len]; for (int k = 0; k < Len; k++) r[k] = p; return r; }
	static double[] Atrs() { var a = new double[Len]; for (int k = 0; k < Len; k++) a[k] = 10; return a; }

	static void Acceptance()
	{
		double[] p = Rails(5000), a = Atrs();
		foreach (int side in new[] { +1, -1 })
		{
			const double dl = 0.10;
			// Trigger at k = 2 (beyond by 2 > 0.10 x 10, the bar before it inside), then two further closes beyond: AcceptN 2 accepted.
			var acc = Closes(side, 2, 2, 2, -1);
			Check(DvpAccept.Accepted(acc, p, a, Len, side, 2, true, dl), S(side) + " acceptance: the trigger plus 2 further closes accepts at AcceptN 2");
			// Trigger plus 1 further close: not yet at AcceptN 2 (accepted at AcceptN 1).
			var one = Closes(side, 2, 2, -1);
			Check(!DvpAccept.Accepted(one, p, a, Len, side, 2, true, dl) && DvpAccept.Accepted(one, p, a, Len, side, 1, true, dl), S(side) + " acceptance: trigger + 1 is not accepted at AcceptN 2 (it is at AcceptN 1)");
			// The acceptance fires once: one bar later the trigger is at k = 3 and AcceptN 2 no longer matches.
			var later = Closes(side, 2, 2, 2, 2, -1);
			Check(!DvpAccept.Accepted(later, p, a, Len, side, 2, true, dl), S(side) + " acceptance: fires on the completing bar only (no re-acceptance of the same trigger)");
			// A close back inside (by more than delta) breaks the run.
			var back = Closes(side, 2, -0.5, 2, -1);
			Check(!DvpAccept.Accepted(back, p, a, Len, side, 2, true, dl), S(side) + " acceptance: a close back inside blocks it");
			// A close beyond the rail but not beyond rail + DeltaAtr x ATR does not count.
			var thin = Closes(side, 2, 0.5, 2, -1);
			Check(!DvpAccept.Accepted(thin, p, a, Len, side, 2, true, dl), S(side) + " acceptance: a close within the 0.10 ATR buffer does not count");
			Check(DvpAccept.Accepted(thin, p, a, Len, side, 2, true, 0.0), S(side) + " acceptance: DeltaAtr is per side (0 accepts the thin close)");
			// Each bar against its own rail: the rail moved with price, so the newest close is inside ITS rail.
			var moving = Rails(5000); moving[0] = 5000 + side * 3;
			Check(!DvpAccept.Accepted(acc, moving, a, Len, side, 2, true, dl), S(side) + " acceptance: each bar is tested against its own rail");
			// A NaN rail (no fit / roll window) on any bar breaks the run.
			var gap = Rails(5000); gap[1] = double.NaN;
			Check(!DvpAccept.Accepted(acc, gap, a, Len, side, 2, true, dl), S(side) + " acceptance: a NaN rail in the run breaks it");
			// Degree change on the trigger bar suppresses the trigger (DV-8.2 rev 6).
			var g = new bool[Len]; g[2] = true;
			Check(!DvpAccept.Accepted(acc, p, a, g, Len, side, 2, true, dl), S(side) + " acceptance: a degree change on the trigger bar suppresses it");
			var g1 = new bool[Len]; g1[1] = true;
			Check(DvpAccept.Accepted(acc, p, a, g1, Len, side, 2, true, dl), S(side) + " acceptance: a degree change after the trigger does not stop a run in progress");
			// The other side never accepts this run.
			Check(!DvpAccept.Accepted(acc, p, a, Len, -side, 2, true, dl), S(side) + " acceptance: the opposite side does not accept");
			// The trigger itself.
			Check(DvpAccept.Triggered(acc, p, a, Len, 2, side) && !DvpAccept.Triggered(acc, p, a, Len, 1, side), S(side) + " trigger: only the first close beyond rail + 0.10 ATR after a close at / inside the rail");
		}
		bool threw0 = false, threw7 = false;
		try { DvpAccept.Accepted(Closes(1, 2, 2, -1), p, a, Len, 1, 0, true, 0.1); } catch (ArgumentOutOfRangeException) { threw0 = true; }
		try { DvpAccept.Accepted(Closes(1, 2, 2, -1), p, a, Len, 1, 7, true, 0.1); } catch (ArgumentOutOfRangeException) { threw7 = true; }
		Check(threw0 && threw7 && DvpAccept.MaxN == _Ps25Rules.MaxAcceptN, "dvpAccepted throws for N 0 and 7; PS-25 validates AcceptN against the same 1..6 (MaxAcceptN == DvpAccept.MaxN)");
		Check(Near(DvpAccept.Delta, 0.10), "DvpAccept.Delta is 0.10 ATR (the trigger buffer the spec quotes)");
	}
}
