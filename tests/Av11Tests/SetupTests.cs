using System;
using PowerLanguage.Function;

// Spec 16 section 4 steps 2-7, section 5 attempts, section 5a (the day's setup, long and short mirrored): the break in the window, the anchor bar in the
// AVWAP, acceptance after 2 closes, a close inside +/- delta resetting the count but keeping the anchor, setup-failed before acceptance and after it, a break on
// a blocked side ignored without using the day, a break on a side the V-score rejects ignored, the touch from the acceptance bar on, the AVWAP / sigma
// values, the window end, the lock and the one attempt per day (arm, size-0, cancel, fill-and-stop).
static partial class Program
{
	const double Vah = 5000, Val = 4990, Dl = 0.5;
	static readonly DateTime Day0 = new DateTime(2024, 6, 3);

	/// <summary>Mirror a long price about the composite (VAH 5000 <-> VAL 4990) for the short side.</summary>
	static double M(int side, double longPx) { return side > 0 ? longPx : Vah + Val - longPx; }

	/// <summary>One closed 5-minute bar given in long terms (high, low, close), mirrored for the short side.</summary>
	static EAv11Step Bar5(_Av11Setup st, int side, int hh, int mm, double hi, double lo, double c, double vol = 100, bool ctxL = true, bool ctxS = true, bool allowL = true, bool allowS = true,
		int accept = 2, double zone = 0.25, double delta = Dl)
	{
		double h = side > 0 ? hi : M(side, lo), l = side > 0 ? lo : M(side, hi), cl = M(side, c);
		return st.Step(Day0.AddHours(hh).AddMinutes(mm), Et(hh, mm), h, l, cl, vol, Vah, Val, delta, delta, ctxL, ctxS, allowL, allowS, 945, 1430, accept, accept, zone, zone);
	}

	static void Setup()
	{
		// AVWAP and sigma (section 3 / 4 step 4), the anchor bar included, v = max(1, volume).
		var a = new _Av11Avwap();
		Check(double.IsNaN(a.Value) && double.IsNaN(a.Sigma) && a.Bars == 0, "AVWAP: empty -> NaN");
		a.Add(12, 6, 9, 100);    // tp 9
		a.Add(15, 9, 12, 300);   // tp 12
		Check(Near(a.Value, (9 * 100 + 12 * 300) / 400.0) && a.Bars == 2, "AVWAP = sum(tp v) / sum(v) = 11.25");
		double ex2 = (81 * 100 + 144 * 300) / 400.0, av = a.Value;
		Check(Near(a.Sigma, Math.Sqrt(ex2 - av * av)), "sigma = sqrt(sum(tp^2 v) / sum(v) - AVWAP^2) (" + a.Sigma + ")");
		var z = new _Av11Avwap(); z.Add(10, 10, 10, 0); z.Add(13, 13, 13, 0);
		Check(Near(z.Value, 11.5) && Near(z.Sigma, 1.5), "AVWAP: zero-volume bars count with weight 1 (the port used raw volume)");
		var one = new _Av11Avwap(); one.Add(10, 10, 10, 50);
		Check(Near(one.Sigma, 0), "sigma: one bar (or equal prices) is 0, never NaN from a negative variance");
		a.Reset();
		Check(a.Bars == 0 && double.IsNaN(a.Value), "AVWAP reset");

		foreach (int side in new[] { +1, -1 })
		{
			string L = S(side);
			// Roll and reset.
			var st = new _Av11Setup();
			Check(st.Roll(Day0) && !st.Roll(Day0) && st.Live && st.Side == 0, L + " setup: a new day rolls once, fresh setup live");

			// Before the window: a close beyond the edge + delta at 09:40 does not anchor.
			Check(Bar5(st, side, 9, 40, 5003, 5001, 5002) == EAv11Step.None && !st.Anchored, L + " break: 09:40 is before WindowStartHHMM (no anchor)");
			// A close inside +/- delta does not anchor.
			Check(Bar5(st, side, 9, 45, 5001, 4999, 5000.5) == EAv11Step.None && !st.Anchored, L + " break: close exactly at edge + delta (5000.5) is not beyond");
			// The break bar at 09:50 anchors; it is in the AVWAP and counts as the first acceptance close.
			EAv11Step s = Bar5(st, side, 9, 50, 5003, 5000, 5002, 200);
			Check(s == EAv11Step.Anchor && st.Anchored && st.Side == side && st.AcceptCount == 1 && !st.Accepted && st.Avwap.Bars == 1, L + " break: first close beyond the edge + delta in the window anchors (count 1, anchor bar in the AVWAP)");
			Check(Near(st.Avwap.Value, M(side, (5003 + 5000 + 5002) / 3.0)) && st.AnchorTime == Day0.AddHours(9).AddMinutes(50), L + " anchor: AVWAP starts on the break bar itself");
			// A close inside +/- delta before acceptance: count resets, anchor and AVWAP kept (I4).
			s = Bar5(st, side, 9, 55, 5001.5, 4999.75, 5000.25, 100);
			Check(s == EAv11Step.Reset && st.AcceptCount == 0 && st.Anchored && st.Avwap.Bars == 2 && st.Live, L + " acceptance: a close inside +/- delta resets the count, keeps the anchor and the AVWAP keeps accumulating (I4)");
			// Two new consecutive closes beyond: accepted on the second.
			s = Bar5(st, side, 10, 0, 5004, 5001.5, 5003.5, 100);
			Check(s == EAv11Step.None && st.AcceptCount == 1 && !st.Accepted, L + " acceptance: one new close beyond (count 1)");
			s = Bar5(st, side, 10, 5, 5007, 5004, 5006.5, 100);
			Check((s & EAv11Step.Accept) != 0 && st.Accepted && st.AcceptCount == 2 && (s & EAv11Step.Touch) == 0, L + " acceptance: the second consecutive close beyond accepts (locked item 1); a bar far above the AVWAP is no touch");
			// The touch from the acceptance bar on: a bar into AVWAP +/- 0.25 sigma.
			double avNow = side > 0 ? st.Avwap.Value : M(side, st.Avwap.Value), sgNow = st.Avwap.Sigma;
			s = Bar5(st, side, 10, 10, 5006, avNow + 0.1, 5005, 100);
			Check((s & EAv11Step.Touch) != 0 && st.Touched && st.Live, L + " touch: low into AVWAP + 0.25 sigma marks the touch (sigma " + sgNow + ")");
			// After the touch, more bars just accumulate; the host runs the pivot trigger.
			s = Bar5(st, side, 10, 15, 5006, 5003, 5005.5, 100);
			Check(s == EAv11Step.None && st.Touched && !st.Locked, L + " after touch: bars accumulate, the trigger is the host's pivot");
			// Lock and arm: the attempt is used, later bars do nothing.
			st.Lock(M(side, 5006.25), M(side, 5001), M(side, 5010), st.Avwap.Value, st.Avwap.Sigma);
			Check(st.Locked && !st.Live && !st.Used && Near(st.Trigger, M(side, 5006.25)) && Near(st.Target, M(side, 5010)), L + " lock: the first qualifying pivot locks trigger, stop and target");
			st.Arm();
			Check(st.Used && st.Pending, L + " arm: the attempt is used when the stop is first armed");
			Check(Bar5(st, side, 10, 20, 5003, 4990, 4995) == EAv11Step.None, L + " locked: Step ignores later bars (the host tests pending invalidation)");
			st.Filled();
			Check(st.Used && !st.Pending, L + " fill: the attempt stays used (one attempt per anchor per day)");

			// Setup-failed before acceptance (section 4 step 3).
			var f = new _Av11Setup(); f.Roll(Day0);
			Bar5(f, side, 10, 0, 5003, 5000, 5002);
			s = Bar5(f, side, 10, 5, 5001, 4998, 4999.25);
			Check((s & EAv11Step.Failed) != 0 && f.IsFailed && !f.Live, L + " setup-failed: a close < VAH - delta before acceptance ends the day");
			Check(Bar5(f, side, 10, 10, 5005, 5003, 5004) == EAv11Step.None && f.Side == side, L + " setup-failed: no new anchor the same day");
			// Setup-failed after acceptance / before the touch (section 4 step 7).
			var f2 = new _Av11Setup(); f2.Roll(Day0);
			Bar5(f2, side, 10, 0, 5003, 5000.75, 5002); Bar5(f2, side, 10, 5, 5004, 5002, 5003.5);
			Check(f2.Accepted, L + " accepted");
			s = Bar5(f2, side, 10, 10, 5003, 4998, 4999);
			Check((s & EAv11Step.Failed) != 0 && f2.IsFailed && (s & EAv11Step.Touch) == 0, L + " setup-failed after acceptance: the failure wins over a touch on the same bar");
			// Exactly at edge - delta is not a failure (inside +/- delta resets).
			var f3 = new _Av11Setup(); f3.Roll(Day0);
			Bar5(f3, side, 10, 0, 5003, 5000.75, 5002);
			s = Bar5(f3, side, 10, 5, 5001, 4999.5, 4999.5);
			Check(s == EAv11Step.Reset && !f3.IsFailed, L + " acceptance: a close exactly at VAH - delta is inside +/- delta (reset, not failed)");

			// Blocked side (I5): ignored, does not anchor, does not consume the day; a later break on the allowed side still anchors.
			var b = new _Av11Setup(); b.Roll(Day0);
			bool allowThis = false;
			s = Bar5(b, side, 10, 0, 5003, 5000.75, 5002, 100, true, true, side > 0 ? allowThis : true, side < 0 ? allowThis : true);
			Check(s == EAv11Step.BlockedSide && !b.Anchored && b.Live && !b.Used, L + " blocked side: the break is ignored (no anchor, the day not used)");
			s = Bar5(b, -side, 10, 30, 5003, 5000.75, 5002, 100, true, true, side > 0 ? allowThis : true, side < 0 ? allowThis : true);
			Check(s == EAv11Step.Anchor && b.Side == -side, L + " blocked side: a later break on the allowed side anchors the same day");

			// V-score rejects the side: ignored, a later break on the candidate side anchors.
			var v = new _Av11Setup(); v.Roll(Day0);
			s = Bar5(v, side, 10, 0, 5003, 5000.75, 5002, 100, side < 0, side > 0);
			Check(s == EAv11Step.VScore && !v.Anchored && v.Live, L + " v-score: a break on a side the context rejects does not anchor");
			s = Bar5(v, -side, 10, 5, 5003, 5000.75, 5002, 100, side < 0, side > 0);
			Check(s == EAv11Step.Anchor && v.Side == -side, L + " v-score: the candidate side still anchors later");

			// AcceptCloses 1: the break bar accepts at once, and the acceptance bar may already be the touch bar.
			var one1 = new _Av11Setup(); one1.Roll(Day0);
			s = Bar5(one1, side, 10, 0, 5002, 5000.6, 5001, 100, true, true, true, true, 1, 0.5);
			Check((s & EAv11Step.Anchor) != 0 && (s & EAv11Step.Accept) != 0 && one1.Accepted, L + " AcceptCloses 1: the break bar accepts");
			Check((s & EAv11Step.Touch) != 0 && one1.Touched, L + " touch: the pullback search starts on the acceptance bar (a one-bar AVWAP has sigma 0 and the bar spans it)");

			// Window end: the setup does not anchor after 14:30.
			var late = new _Av11Setup(); late.Roll(Day0);
			Check(Bar5(late, side, 14, 35, 5003, 5000.75, 5002) == EAv11Step.None && !late.Anchored, L + " window: a break close at 14:35 does not anchor");
			Check(Bar5(late, side, 14, 30, 5003, 5000.75, 5002) == EAv11Step.Anchor, L + " window: a break close at 14:30 anchors (inclusive)");
			late.End();
			Check(!late.Live && late.Ended && Bar5(late, side, 14, 40, 5003, 5000.75, 5002) == EAv11Step.None, L + " window end: End() stops the setup for the day");

			// Delta recomputed per bar: a wider delta on the next bar turns a 'beyond' close into an inside close.
			var dr = new _Av11Setup(); dr.Roll(Day0);
			Bar5(dr, side, 10, 0, 5003, 5000.75, 5002, 100, true, true, true, true, 2, 0.25, 0.5);
			s = Bar5(dr, side, 10, 5, 5003, 5001, 5001.5, 100, true, true, true, true, 2, 0.25, 2.0);
			Check(s == EAv11Step.Reset && !dr.Accepted, L + " delta: recomputed each 5-minute close (5001.5 is beyond 5000.5 but inside 5002 on the next bar)");

			// Attempts (section 5): size-0 at the arm and a cancelled / fill-and-stop pending stop keep the attempt used; a new day restores it.
			var at = new _Av11Setup(); at.Roll(Day0);
			at.Lock(1, 0, 2, 1, 0); at.Arm(); at.Cancel();
			Check(at.Used && !at.Pending, L + " attempt: size-0 at the arm (Arm then Cancel) uses the attempt");
			var at2 = new _Av11Setup(); at2.Roll(Day0); at2.Lock(1, 0, 2, 1, 0); at2.Arm();
			at2.Cancel();
			Check(at2.Used && !at2.Pending, L + " attempt: an expired / invalidated / fill-and-stop pending stop does not give the attempt back");
			var at3 = new _Av11Setup(); at3.Roll(Day0); at3.Lock(1, 0, 2, 1, 0); at3.Spend();
			Check(at3.Used && !at3.Pending, L + " attempt: a gate, no-target or a rejected plan at the arm (Spend) uses the attempt");
			var at4 = new _Av11Setup(); at4.Roll(Day0); at4.Lock(1, 0, 2, 1, 0); at4.Arm(); at4.Fail();
			Check(at4.Used && at4.IsFailed && !at4.Pending, L + " attempt: Fail() cancels a pending stop for the day");
			Check(at4.Roll(Day0.AddDays(1)) && !at4.Used && at4.Live && !at4.IsFailed && at4.Avwap.Bars == 0 && double.IsNaN(at4.Trigger), L + " new day: a fresh setup and attempt");
		}
	}
}
