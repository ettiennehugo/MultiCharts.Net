using System;
using PowerLanguage.Function;

// Spec 25 section 4 steps 1 and 7, section 5 (B4, I3, R3): one attempt per trading day, the day's sample, and the runner frozen at entry, the far-peak
// touch from the fill bar, the back-in-gap test after the touch, levels unchanged across the 18:00 ET day reset. Long and short.
static partial class Program
{
	static _A246Gap G(double lo, double hi, double pLo, double pHi) { return new _A246Gap { Lo = lo, Hi = hi, PLo = pLo, PHi = pHi, LowerLow = pLo - 5, UpperHigh = pHi + 5 }; }

	static void State()
	{
		// ---- the day record ----
		var d = new _A246Day();
		var mon = new DateTime(2024, 6, 3); var tue = mon.AddDays(1);
		Check(d.Roll(mon) && !d.Used && !d.Sampled && d.GapLong == null && d.GapShort == null, "day: a new trading day starts unused and not yet sampled");
		d.SetSample(G(5020, 5040, 5015, 5045), null);
		Check(d.Sampled && d.GapLong != null && d.GapShort == null, "day: the sample stores each side's gap (either may be null)");
		d.Spend();
		Check(!d.Roll(mon) && d.Used && d.Sampled, "day: the same trading day keeps the used attempt (one attempt per day, both sides together)");
		Check(d.Roll(tue) && !d.Used && !d.Sampled && d.GapLong == null, "day: the next trading day (18:00 ET GlobexDate) clears the attempt and the sample");
		d.Reset();
		Check(d.Day == DateTime.MinValue && !d.Used, "day: Reset (resetRun) clears everything");

		foreach (int side in new[] { +1, -1 })
		{
			_A246Gap g = G(5020, 5040, 5015, 5045);
			var r = new _A246Runner();
			r.Freeze(side, g);
			Check(r.Frozen && !r.Active && r.Side == side && Near(r.Lo, 5020) && Near(r.Hi, 5040) && Near(r.PLo, 5015) && Near(r.PHi, 5045), S(side) + " runner: lo, hi, P_lo, P_hi and side frozen when the entry is sent");
			var t0 = new DateTime(2024, 6, 3, 10, 20, 0);
			double far = side > 0 ? 5045 : 5015, inside = side > 0 ? 5039.75 : 5020.25, outside = side > 0 ? 5040 : 5020;
			Check(!r.Touch(side > 0 ? 5046 : 5030, side > 0 ? 5030 : 5014, t0), S(side) + " runner: no touch before the fill (not active)");
			r.Activate();
			Check(r.Active && !r.BackInGap(inside, t0, t0), S(side) + " runner exit only after the far peak traded: a close back inside the gap before the touch does nothing");
			Check(!r.Touch(side > 0 ? 5044.75 : 5030, side > 0 ? 5030 : 5015.25, t0) && !r.Touched, S(side) + " runner: a bar one tick short of the far peak is not a touch");
			Check(r.Touch(side > 0 ? far : 5030, side > 0 ? 5030 : far, t0) && r.Touched && r.TouchTime == t0, S(side) + " runner: a closed Data1 bar at the far peak (" + far + ") is the touch (inclusive)");
			Check(!r.Touch(side > 0 ? 5050 : 5030, side > 0 ? 5030 : 5010, t0.AddMinutes(1)) && r.TouchTime == t0, S(side) + " runner: the first touch time is kept");
			// R3: on the touch bar itself only a 5-minute close time at or after the touch counts.
			Check(r.BackInGap(inside, t0, t0) && !r.BackInGap(inside, t0.AddMinutes(-5), t0), S(side) + " runner R3: same Data1 bar -> a 5-minute close at the touch time counts, an earlier one does not");
			Check(r.BackInGap(inside, t0.AddMinutes(5), t0.AddMinutes(5)) && r.BackInGap(inside, t0, t0.AddMinutes(1)), S(side) + " runner R3: a touch on an earlier Data1 bar -> the later 5-minute close back inside counts");
			Check(!r.BackInGap(outside, t0.AddMinutes(5), t0.AddMinutes(5)) && !r.BackInGap(double.NaN, t0.AddMinutes(5), t0.AddMinutes(5)), S(side) + " runner: a close at the far edge (not inside the gap) or NaN does not exit");
			// Frozen across the 18:00 ET reset: a new day and a new day's gap never move the runner's levels; Globex 5-minute closes count.
			var day = new _A246Day(); day.Roll(new DateTime(2024, 6, 3)); day.Roll(new DateTime(2024, 6, 4)); day.SetSample(G(5100, 5120, 5095, 5125), G(5100, 5120, 5095, 5125));
			var globex = new DateTime(2024, 6, 3, 19, 5, 0);
			Check(Near(r.Lo, 5020) && Near(r.Hi, 5040) && Near(r.PHi, 5045) && r.BackInGap(inside, globex, globex), S(side) + " runner: levels frozen across the 18:00 ET day reset; a Globex 5-minute close back inside the gap counts");
			r.Clear();
			Check(!r.Frozen && !r.Active && !r.Touched && double.IsNaN(r.Lo), S(side) + " runner: Clear when flat / unfilled");
			r.Activate();
			Check(!r.Active, S(side) + " runner: Activate without a frozen entry does nothing");
		}
	}
}
