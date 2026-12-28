using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Spec 28 section 4 steps 1-6, 3a and 10: the day's levels and per-side candidates, the first touch per LVN (a fast, loud or unjudgeable first touch
// retires the LVN; step 2 failures are not touches), the nearest-edge pick, one attempt per day for both sides, the day reset, and the short side.
static partial class Program
{
	/// <summary>A long candidate bar on LVN [5000, 5004]: six approach closes above 5004, b0 wicks to 5002 and closes 5005.</summary>
	static _Ps16Bar LongBar(double meanRange = 1.0, double atr = 2.0, int zValid = 30, double zApp = -0.3, bool full = true, double[] closes = null)
	{
		return new _Ps16Bar { C1 = 5005.5, L0 = 5002, H0 = 5006, C0 = 5005, N = 6, Closes = closes ?? new double[] { 5005.5, 5006, 5006.5, 5007, 5007.5, 5008 }, ApproachFull = full,
			MeanRange = meanRange, Atr5 = atr, ZApp = zApp, ZValid = zValid, ZNeed = 30 };
	}
	/// <summary>A short candidate bar on LVN [5000, 5004]: six approach closes below 5000, b0 wicks to 5002 and closes 4999.</summary>
	static _Ps16Bar ShortBar(double meanRange = 1.0, double atr = 2.0, int zValid = 30, double zApp = -0.3)
	{
		return new _Ps16Bar { C1 = 4998.5, L0 = 4998, H0 = 5002, C0 = 4999, N = 6, Closes = new double[] { 4998.5, 4998, 4997.5, 4997, 4996.5, 4996 }, ApproachFull = true,
			MeanRange = meanRange, Atr5 = atr, ZApp = zApp, ZValid = zValid, ZNeed = 30 };
	}

	static _Ps16Day Day1(double widthL = 0, double widthS = 0, double atr = 4)
	{
		var d = new _Ps16Day(); d.Roll(new DateTime(2024, 6, 3));
		d.SetLevels(new double[] { 5000 }, new double[] { 5004 }, widthL, widthS, atr);
		return d;
	}

	static void Days()
	{
		var touches = new List<_Ps16Touch>();
		var a = new _Ps16Day();
		Check(!a.HasLevels && !a.Sampled && !a.Used && a.LvnLow.Length == 0, "new record: no levels, not sampled, the day unused");
		Check(a.Evaluate(LongBar(), 0.7, 0.7, 0, 0, touches) == -1 && touches.Count == 0, "no levels (warmup / no-composite / splice day): nothing is evaluated");
		Check(a.Roll(new DateTime(2024, 6, 3)) && !a.Roll(new DateTime(2024, 6, 3)), "roll: the first bar of a day resets, the same day does not");
		a.NoLevels();
		Check(a.Sampled && !a.HasLevels, "NoLevels: the sampling ran without a level");

		// Width filter per side (step 1; spec 26 I1).
		var w = new _Ps16Day(); w.Roll(new DateTime(2024, 6, 3));
		w.SetLevels(new double[] { 5000, 4990 }, new double[] { 5004, 4991 }, 0.5, 0, 4);
		Check(w.CandLong[0] && !w.CandLong[1] && w.CandShort[0] && w.CandShort[1] && w.Count(w.CandLong) == 1 && w.Count(w.CandShort) == 2, "width: LvnWidthAtrLong 0.5 x ATR5 (2) keeps the 4-point LVN for longs, LvnWidthAtrShort 0 keeps both for shorts");

		// A clean slow, quiet first touch is the signal.
		var d = Day1();
		int p = d.Evaluate(LongBar(), 0.7, 0.7, 0, 0, touches);
		Check(p == 0 && touches.Count == 1 && touches[0].Side == +1 && touches[0].Outcome == null && touches[0].First && d.Touched[0] && !d.Retired[0] && !d.Used, "L first touch: slow and quiet is the signal; Evaluate does not use the day");
		// A second touch of the same LVN is not evaluated (first touch only).
		p = d.Evaluate(LongBar(), 0.7, 0.7, 0, 0, touches);
		Check(p == -1 && touches.Count == 1 && touches[0].Outcome == "lvn-retired" && !touches[0].First, "L second touch: not the LVN's first touch today (lvn-retired)");

		// A fast first touch retires the LVN; a later slow rejection of it is lvn-retired (locked, section 14 item 9).
		var f = Day1();
		p = f.Evaluate(LongBar(meanRange: 1.4), 0.7, 0.7, 0, 0, touches);
		Check(p == -1 && touches[0].Outcome == "fast-approach" && f.Retired[0], "fast first touch (mean range exactly 0.7 x ATR5): fast-approach retires the LVN");
		p = f.Evaluate(LongBar(), 0.7, 0.7, 0, 0, touches);
		Check(p == -1 && touches[0].Outcome == "lvn-retired", "after a fast first touch, a later slow rejection of the same LVN is lvn-retired");
		// A loud first touch retires it too.
		var l = Day1();
		p = l.Evaluate(LongBar(zApp: 0), 0.7, 0.7, 0, 0, touches);
		Check(p == -1 && touches[0].Outcome == "high-volume" && l.Retired[0] && l.Evaluate(LongBar(), 0.7, 0.7, 0, 0, touches) == -1 && touches[0].Outcome == "lvn-retired", "loud first touch (zApp exactly 0): high-volume retires the LVN");
		// An unjudgeable first touch (tod-warmup) retires it.
		var u = Day1();
		p = u.Evaluate(LongBar(zValid: 29), 0.7, 0.7, 0, 0, touches);
		Check(p == -1 && touches[0].Outcome == "tod-warmup" && u.Retired[0], "unjudgeable first touch (29 valid z values): tod-warmup retires the LVN");
		var aw = Day1();
		p = aw.Evaluate(LongBar(atr: double.NaN), 0.7, 0.7, 0, 0, touches);
		Check(p == -1 && touches[0].Outcome == "warmup" && aw.Retired[0], "unjudgeable first touch (ATR5 not valid): warmup retires the LVN");

		// Step 2 failures are not touches and do not retire the LVN (R4).
		var s2 = Day1();
		p = s2.Evaluate(LongBar(full: false), 0.7, 0.7, 0, 0, touches);
		Check(p == -1 && touches.Count == 1 && touches[0].Outcome == "approach-short" && !s2.Touched[0] && !s2.Retired[0], "approach-short (b0 before 10:05): not a touch, the LVN stays eligible");
		p = s2.Evaluate(LongBar(closes: new double[] { 5005.5, 5006, 5003, 5007, 5007.5, 5008 }), 0.7, 0.7, 0, 0, touches);
		Check(p == -1 && touches[0].Outcome == "approach-not-outside" && !s2.Touched[0] && !s2.Retired[0], "an approach close inside the LVN: approach-not-outside, not a touch");
		p = s2.Evaluate(LongBar(), 0.7, 0.7, 0, 0, touches);
		Check(p == 0 && touches[0].Outcome == null && touches[0].First, "after step 2 failures, the later valid rejection is the LVN's first touch and signals");

		// Geometry not met: no touch at all.
		var ng = Day1();
		_Ps16Bar through = LongBar(); through.L0 = 4999.75;
		Check(ng.Evaluate(through, 0.7, 0.7, 0, 0, touches) == -1 && touches.Count == 0 && !ng.Touched[0], "a wick through the far edge is not a rejection-geometry bar: no touch");
		_Ps16Bar atEdge = LongBar(); atEdge.C0 = 5004;
		Check(ng.Evaluate(atEdge, 0.7, 0.7, 0, 0, touches) == -1 && touches.Count == 0, "a close exactly at the edge is not a rejection-geometry bar");

		// Width filter excludes a side: the narrow LVN is not a long candidate (no touch), but is a short candidate.
		var nw = Day1(widthL: 1.5, widthS: 0, atr: 4);
		Check(!nw.CandLong[0] && nw.Evaluate(LongBar(), 0.7, 0.7, 0, 0, touches) == -1 && touches.Count == 0, "width 1.5 x ATR5 (6 > 4-point LVN): not a long candidate, no touch");
		Check(nw.Evaluate(ShortBar(), 0.7, 0.7, 0, 0, touches) == 0 && touches[0].Side == -1, "width 0 on the short side: the same LVN is a short candidate");

		// The short side (section 5a) and per-side thresholds.
		var sh = Day1();
		Check(sh.Evaluate(ShortBar(), 0.7, 0.7, 0, 0, touches) == 0 && touches[0].Side == -1 && touches[0].Outcome == null, "S first touch: slow rise into the LVN, rejection back below z.low is the signal");
		var sx = Day1();
		Check(sx.Evaluate(ShortBar(meanRange: 1.3), 0.7, 0.6, 0, 0, touches) == -1 && touches[0].Outcome == "fast-approach", "S: SlowRangeAtrShort 0.6 is used for the short (1.3 >= 1.2)");
		var sz = Day1();
		Check(sz.Evaluate(ShortBar(zApp: -0.3), 0.7, 0.7, 0, -0.5, touches) == -1 && touches[0].Outcome == "high-volume", "S: VolZMaxShort -0.5 is used for the short");

		// Several LVNs on one bar (step 6): nearest rejected edge to c0, then the wider.
		var m = new _Ps16Day(); m.Roll(new DateTime(2024, 6, 3));
		m.SetLevels(new double[] { 5000, 5003 }, new double[] { 5004, 5004.5 }, 0, 0, 4);
		_Ps16Bar both = LongBar(); both.C0 = 5005; both.L0 = 5003.5;   // wicks into both; edges 5004 and 5004.5
		p = m.Evaluate(both, 0.7, 0.7, 0, 0, touches);
		Check(p >= 0 && touches.Count == 2 && touches[p].Lvn == 1 && m.Touched[0] && m.Touched[1], "nearest: the edge 5004.5 (0.5 from c0) beats 5004; both LVNs' first touches are used");
		var tie = new _Ps16Day(); tie.Roll(new DateTime(2024, 6, 3));
		tie.SetLevels(new double[] { 5003, 5000 }, new double[] { 5004, 5004 }, 0, 0, 4);
		_Ps16Bar tb = LongBar(); tb.L0 = 5003.5;
		p = tie.Evaluate(tb, 0.7, 0.7, 0, 0, touches);
		Check(p >= 0 && touches[p].Lvn == 1, "nearest tie: the same edge, the wider LVN [5000, 5004] wins");

		// One attempt per day, both sides together; a new day resets everything (step 10, step 1).
		var o = Day1();
		Check(o.Evaluate(LongBar(), 0.7, 0.7, 0, 0, touches) == 0, "attempt: the first qualifying signal");
		o.Spend();
		Check(o.Used, "attempt: the day is used (traded, gate-blocked, side-off, no-target, stop-beyond-entry or size-0)");
		var o2 = new _Ps16Day(); o2.Roll(new DateTime(2024, 6, 3)); o2.SetLevels(new double[] { 5000, 4980 }, new double[] { 5004, 4984 }, 0, 0, 4); o2.Spend();
		_Ps16Bar sb = ShortBar(); sb.C1 = 4978.5; sb.H0 = 4982; sb.C0 = 4979; sb.Closes = new double[] { 4978.5, 4978, 4977.5, 4977, 4976.5, 4976 };
		Check(o2.Evaluate(sb, 0.7, 0.7, 0, 0, touches) == 0 && touches[0].Lvn == 1 && o2.Used, "attempt: a later short signal on another LVN still qualifies but the day stays used (attempt-used)");
		Check(o.Roll(new DateTime(2024, 6, 4)) && !o.Used && !o.HasLevels && !o.Sampled && o.Touched.Length == 0 && o.Retired.Length == 0, "day reset: a new trading day clears the attempt, the levels and the touched / retired marks");
		o.SetLevels(new double[] { 5000 }, new double[] { 5004 }, 0, 0, 4);
		Check(o.Evaluate(LongBar(), 0.7, 0.7, 0, 0, touches) == 0 && touches[0].First, "day reset: yesterday's touched LVN gets a new first touch today");
		// side-off consumes the attempt (I6): the caller spends before Side, so LongOnly trades exactly the long subset of Both.
		var so = Day1();
		int sp = so.Evaluate(ShortBar(), 0.7, 0.7, 0, 0, touches);
		if (sp >= 0) so.Spend();   // the strategy spends, then Side = LongOnly blocks the short (side-off)
		Check(sp == 0 && so.Used && _Ps16Rules.SideBlocked(true, false, touches[sp].Side), "side-off: a short signal under LongOnly uses the day");
	}
}
