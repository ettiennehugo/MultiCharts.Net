using System;
using PowerLanguage.Function;

// Spec 09 sections 4 steps 3, 8-10 and 5 (attempts, I4): consecutive closes and the reset, one attempt per session for both sides together,
// the variant acceptance that a back-inside close cancels before the arm (new acceptance allowed), and the armed stop's back-inside cancel,
// expiry in new 5-minute bars and the 11:30 disarm (no re-acceptance once the attempt is used).
static partial class Program
{
	static void Attempts()
	{
		DateTime d1 = new DateTime(2024, 6, 3), d2 = new DateTime(2024, 6, 4);
		const double H = 5000, Lo = 4980, dL = 0.5, dS = 0.5;

		// Two consecutive closes; a non-qualifying close resets the count.
		var a = new _Ps24Attempt();
		Check(a.Roll(d1) && !a.Roll(d1), "roll: the first bar of a day resets, the same day does not");
		Check(a.Count(5001, H, Lo, dL, dS, 2, 2) == 0 && a.RunUp == 1, "count: the first long close beyond H + delta is run 1");
		Check(a.Count(5000.25, H, Lo, dL, dS, 2, 2) == 0 && a.RunUp == 0, "count: a close not beyond H + delta resets the long run");
		Check(a.Count(5001, H, Lo, dL, dS, 2, 2) == 0 && a.Count(5002, H, Lo, dL, dS, 2, 2) == +1, "count: two consecutive closes accept the long side");
		var s = new _Ps24Attempt(); s.Roll(d1);
		Check(s.Count(4979, H, Lo, dL, dS, 2, 2) == 0 && s.Count(4978, H, Lo, dL, dS, 2, 2) == -1, "count: two consecutive closes below Lo - delta accept the short side");
		var s3 = new _Ps24Attempt(); s3.Roll(d1);
		Check(s3.Count(5001, H, Lo, dL, dS, 3, 2) == 0 && s3.Count(5001, H, Lo, dL, dS, 3, 2) == 0 && s3.Count(5001, H, Lo, dL, dS, 3, 2) == +1, "count: ClosesNeededLong 3 needs three closes (per-side count)");
		var r = new _Ps24Attempt(); r.Roll(d1);
		r.Count(5001, H, Lo, dL, dS, 2, 2); r.ResetRuns();
		Check(r.RunUp == 0 && r.Count(5001, H, Lo, dL, dS, 2, 2) == 0, "count: ResetRuns (window edge, gate) restarts the count");

		// Primary CloseBeyond: the market Send uses the attempt; a later acceptance on either side is attempt-used.
		var m = new _Ps24Attempt(); m.Roll(d1);
		m.Spend();
		Check(m.Used && !m.Pending && !m.Accepted, "attempt: the market Send (or a size-0 skip there) uses the session's attempt");
		Check(m.Count(4979, H, Lo, dL, dS, 2, 2) == 0 && m.Count(4978, H, Lo, dL, dS, 2, 2) == -1 && m.Used, "attempt: the opposite side can still accept, but the attempt stays used (both sides together)");
		Check(m.Roll(d2) && !m.Used, "attempt: a new session gives a new attempt");

		foreach (int side in new[] { +1, -1 })
		{
			double L = side > 0 ? H : Lo;
			DateTime acc = new DateTime(2024, 6, 3, 10, 0, 0);
			// Variant acceptance: waits for the trigger without using the attempt; a back-inside close before the arm cancels it and allows a new one.
			var v = new _Ps24Attempt(); v.Roll(d1);
			v.Accept(side, L, acc);
			Check(v.Accepted && !v.Used && v.Side == side && Near(v.Level, L) && v.AcceptTime == acc, S(side) + " variant: the acceptance waits for its trigger; the attempt is not used yet");
			v.ResetRuns();
			Check(!v.Accepted && !v.Used && v.Side == 0, S(side) + " variant: back-inside before the arm cancels the acceptance; the attempt is still free");
			v.Accept(side, L, acc.AddMinutes(30));
			Check(v.Accepted && !v.Used, S(side) + " variant: a new acceptance later in the window is allowed");

			// Arm: the attempt is used; valid EntryValidBars = 2 new closed 5-minute bars.
			double trig = L + side * 1.25, stop = L - side * 4;
			v.Arm(trig, stop, 2);
			Check(v.Pending && v.Used && !v.Accepted && Near(v.Trigger, trig) && Near(v.Stop, stop) && v.ValidLeft == 2 && v.Side == side, S(side) + " arm: the stop is pending and the attempt is used");
			Check(!v.ElapseSignalBar() && v.ValidLeft == 1, S(side) + " expiry: still pending after the first new 5m bar");
			Check(v.ElapseSignalBar(), S(side) + " expiry: expired at the second new 5m bar (EntryValidBars 2)");
			v.Cancel();
			Check(!v.Pending && v.Used && !v.Accepted, S(side) + " expiry: cancelled, the attempt stays used (no re-acceptance)");

			// Back-inside after the arm (and the 11:30 disarm / a gate): cancel, attempt used, no new acceptance today.
			var b = new _Ps24Attempt(); b.Roll(d1);
			b.Accept(side, L, acc); b.Arm(trig, stop, 2);
			b.Cancel();
			Check(!b.Pending && b.Used, S(side) + " back-inside / 11:30 / gate after the arm: the stop is cancelled and the attempt stays used");
			Check(b.Roll(d2) && !b.Used && !b.Pending, S(side) + " the next session starts clean");

			// Fill: pending clears, the attempt stays used.
			var f = new _Ps24Attempt(); f.Roll(d1);
			f.Accept(side, L, acc); f.Arm(trig, stop, 1);
			f.Filled();
			Check(!f.Pending && f.Used, S(side) + " fill: the pending stop clears and the attempt stays used");
			Check(!f.ElapseSignalBar(), S(side) + " fill: no expiry once filled");

			// EntryValidBars 1: expires at the first new 5m bar; a 0 value acts as 1.
			var e1 = new _Ps24Attempt(); e1.Roll(d1); e1.Accept(side, L, acc); e1.Arm(trig, stop, 0);
			Check(e1.ValidLeft == 1 && e1.ElapseSignalBar(), S(side) + " expiry: EntryValidBars below 1 acts as 1 (StartCalc rejects 0 anyway)");
		}
	}
}
