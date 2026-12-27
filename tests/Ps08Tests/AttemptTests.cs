using System;
using PowerLanguage.Function;

// Spec 11 sections 4 steps 3-6 and 5 (attempts, I2 / I4): consecutive closes and the reset, one attempt per session for both sides together,
// the HL acceptance that a back-inside close cancels before the arm (new acceptance allowed), the armed stop's back-inside cancel, expiry in new
// 5-minute bars, and no re-acceptance once the attempt is used.
static partial class Program
{
	static void Attempts()
	{
		DateTime d1 = new DateTime(2024, 6, 3), d2 = new DateTime(2024, 6, 4);
		const double H = 5000, Lo = 4990, dL = 0.25, dS = 0.25;

		var a = new _Ps08Attempt();
		Check(a.Roll(d1) && !a.Roll(d1), "roll: the first bar of a day resets, the same day does not");
		Check(a.Count(5000.5, H, Lo, dL, dS, 2, 2) == 0 && a.RunUp == 1, "count: the first long close beyond IBH + delta is run 1");
		Check(a.Count(5000.25, H, Lo, dL, dS, 2, 2) == 0 && a.RunUp == 0, "count: a close at IBH + delta resets the long run");
		Check(a.Count(5000.5, H, Lo, dL, dS, 2, 2) == 0 && a.Count(5001, H, Lo, dL, dS, 2, 2) == +1, "count: two consecutive closes accept the long side");
		var s = new _Ps08Attempt(); s.Roll(d1);
		Check(s.Count(4989.5, H, Lo, dL, dS, 2, 2) == 0 && s.Count(4989, H, Lo, dL, dS, 2, 2) == -1, "count: two consecutive closes below IBL - delta accept the short side");
		var s3 = new _Ps08Attempt(); s3.Roll(d1);
		Check(s3.Count(4989, H, Lo, dL, dS, 2, 3) == 0 && s3.Count(4989, H, Lo, dL, dS, 2, 3) == 0 && s3.Count(4989, H, Lo, dL, dS, 2, 3) == -1, "count: ClosesNeededShort 3 needs three closes (per-side count)");
		var r = new _Ps08Attempt(); r.Roll(d1);
		r.Count(5001, H, Lo, dL, dS, 2, 2); r.ResetRuns();
		Check(r.RunUp == 0 && r.Count(5001, H, Lo, dL, dS, 2, 2) == 0, "count: ResetRuns (gate, side-off) restarts the count");

		// Close variant: the market Send (or a size-0 / no-target / gate skip there) uses the attempt; later acceptances stay attempt-used.
		var m = new _Ps08Attempt(); m.Roll(d1);
		m.Spend();
		Check(m.Used && !m.Pending && !m.Accepted, "attempt: the market Send (or a size-0 / no-target / gate skip) uses the session's attempt");
		Check(m.Count(4989, H, Lo, dL, dS, 2, 2) == 0 && m.Count(4989, H, Lo, dL, dS, 2, 2) == -1 && m.Used, "attempt: the opposite side can still accept, but the attempt stays used (both sides together)");
		Check(m.Roll(d2) && !m.Used, "attempt: a new session gives a new attempt");

		foreach (int side in new[] { +1, -1 })
		{
			DateTime acc = new DateTime(2024, 6, 3, 11, 0, 0);
			// HL acceptance waits for the pivot without using the attempt; a back-inside close before the arm cancels it and allows a new one.
			var v = new _Ps08Attempt(); v.Roll(d1);
			v.Accept(side, acc);
			Check(v.Accepted && !v.Used && !v.Pending && v.Side == side && v.AcceptTime == acc && v.RunUp == 0 && v.RunDn == 0, S(side) + " HL: the acceptance waits for its pivot, attempt unused, runs reset");
			v.ResetRuns();
			Check(!v.Accepted && !v.Used && v.Side == 0, S(side) + " HL: a back-inside close before the arm cancels the acceptance; the attempt is still free");
			v.Accept(side, acc.AddMinutes(30));
			Check(v.Accepted && !v.Used, S(side) + " HL: a new acceptance is allowed later in the session");
			// Arm: the attempt is used here; the stop is pending.
			v.Arm(side, 5003.25, 4997.5, 2);
			Check(v.Used && v.Pending && !v.Accepted && v.ValidLeft == 2 && Near(v.Trigger, 5003.25) && Near(v.Stop, 4997.5) && v.Side == side, S(side) + " HL: arming the stop uses the attempt (EntryValidBars 2)");
			// Expiry after EntryValidBars new closed 5-minute bars.
			Check(!v.ElapseSignalBar() && v.ElapseSignalBar(), S(side) + " expiry: the stop expires on the 2nd new closed 5-minute bar");
			v.Cancel();
			Check(!v.Pending && v.Used, S(side) + " expiry: cancelled, the attempt stays used");
			v.Count(5001, H, Lo, dL, dS, 2, 2);
			Check(v.Used && !v.Pending && !v.Accepted, S(side) + " no re-acceptance once the attempt is used (cancel / expiry do not give it back)");
			// Back-inside cancel of an armed stop.
			var b = new _Ps08Attempt(); b.Roll(d1);
			b.Accept(side, acc); b.Arm(side, 5003.25, 4997.5, 3);
			b.Cancel();
			Check(!b.Pending && b.Used && !b.ElapseSignalBar(), S(side) + " back-inside: the armed stop is cancelled, attempt used, nothing elapses afterwards");
			// Fill.
			var f = new _Ps08Attempt(); f.Roll(d1);
			f.Accept(side, acc); f.Arm(side, 5003.25, 4997.5, 2); f.Filled();
			Check(!f.Pending && f.Used && !f.Accepted, S(side) + " fill: the pending stop is done, attempt used");
			// EntryValidBars <= 0 acts as 1 (validated as invalid in StartCalc anyway).
			var z = new _Ps08Attempt(); z.Roll(d1); z.Arm(side, 1, 0, 0);
			Check(z.ValidLeft == 1 && z.ElapseSignalBar(), S(side) + " expiry: a non-positive valid-bar count acts as 1");
			// A new day clears a pending stop record.
			Check(f.Roll(d2) && !f.Used && !f.Pending && f.Side == 0, S(side) + " roll: a new session clears the record");
		}
	}
}
