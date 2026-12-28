using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// The PS-15 day (spec 26 section 4, 5a): the levels sampled once per trading day with per-side candidates, the step 1 / step 2 traverse per LVN,
// expiry, failure, through-far-edge, the same-bar tie-break, the restart rule, the one attempt per day and the day reset.
static partial class Program
{
	static readonly DateTime D1 = new DateTime(2024, 6, 4), D2 = new DateTime(2024, 6, 5);

	/// <summary>A day with one LVN 5000-5010 (width 10; ATR5 4 -> 0.5 x ATR5 = 2) for both sides.</summary>
	static _Ps15Day Day1(double low = 5000, double high = 5010, double atr = 4.0, double wl = 0.5, double ws = 0.5)
	{
		var d = new _Ps15Day();
		d.Roll(D1);
		d.Sample(null, new[] { low }, new[] { high }, atr, wl, ws);
		return d;
	}

	static int Step(_Ps15Day d, double close, double prev, List<_Ps15Event> ev, out int lvn) { return d.Step(close, prev, 3, 3, ev, out lvn); }
	static bool Has(List<_Ps15Event> ev, string kind) { foreach (var e in ev) if (e.Kind == kind) return true; return false; }

	static void Days()
	{
		int lvn;
		var ev = new List<_Ps15Event>();

		// Levels: Step before the 09:31 sampling does nothing; a level skip gives no candidates.
		var d0 = new _Ps15Day(); d0.Roll(D1);
		Check(!d0.Sampled && !d0.HasLevels && Step(d0, 5001, 4999, ev, out lvn) == 0 && lvn == -1, "levels (I2): no traverse before the levels are sampled at 09:31 ET");
		d0.Sample("warmup", new[] { 5000.0 }, new[] { 5010.0 }, 4.0, 0.5, 0.5);
		Check(d0.Sampled && !d0.HasLevels && d0.Lvns.Count == 0 && d0.LevelSkip == "warmup" && Step(d0, 5001, 4999, ev, out lvn) == 0, "levels: a level skip (warmup) gives no candidates for the day");
		var dc = new _Ps15Day(); dc.Roll(D1); dc.Sample("composite-crosses-roll", new[] { 5000.0 }, new[] { 5010.0 }, 4.0, 0.5, 0.5);
		Check(!dc.HasLevels && dc.LevelSkip == "composite-crosses-roll", "levels: a composite across a splice gives no level");
		// Per-side width (I1): LVN 5000-5003 is 3 wide; ATR5 4: long mult 0.5 (2) accepts, short mult 1.0 (4) rejects; 5000-5002 exactly 0.5 x ATR5.
		var dw = new _Ps15Day(); dw.Roll(D1);
		dw.Sample(null, new[] { 5000.0, 5020.0, 5040.0 }, new[] { 5003.0, 5021.75, 5042.0 }, 4.0, 0.5, 1.0);
		Check(dw.Lvns.Count == 2 && dw.Lvns[0].LongOk && !dw.Lvns[0].ShortOk && dw.Lvns[1].Low == 5040 && dw.Lvns[1].LongOk && !dw.Lvns[1].ShortOk && dw.LongCandidates == 2 && dw.ShortCandidates == 0,
			"levels (I1): per-side candidates (long 0.5 x ATR5 incl. exact equality, short 1.0 x ATR5; the 1.75-wide LVN is neither)");
		ev.Clear();
		Check(Step(dw, 5003.5, 5003.25, ev, out lvn) == 0 && !Has(ev, "step1"), "per side: a short-only cross of a long-only LVN does not start step 1");
		Check(Step(dw, 5000.5, 4999.75, ev, out lvn) == 0 && Has(ev, "step1") && dw.Lvns[0].Side == +1, "per side: a long cross of a long candidate starts step 1");

		foreach (int side in new[] { +1, -1 })
		{
			// Long: near edge 5000, mid 5005, far edge 5010. Short mirror: near edge 5010, mid 5005, far edge 5000.
			Func<double, double> px = x => side > 0 ? x : 10010 - x;   // mirror around 5005
			string s = S(side);

			// Step 1 requires the previous close outside the near edge (strict) and this close inside it.
			var a = Day1();
			ev.Clear();
			Check(Step(a, px(5001), px(5000), ev, out lvn) == 0 && a.Lvns[0].Side == 0, s + " step 1: previous close AT the near edge does not start");
			Check(Step(a, px(5000), px(4999), ev, out lvn) == 0 && a.Lvns[0].Side == 0, s + " step 1: this close AT the near edge does not start");
			Check(Step(a, px(5001), double.NaN, ev, out lvn) == 0 && a.Lvns[0].Side == 0, s + " step 1 (I11a): no previous RTH close, no start");
			ev.Clear();
			Check(Step(a, px(5006), px(4999), ev, out lvn) == 0 && a.Lvns[0].Side == side && a.Lvns[0].Count == 0 && Has(ev, "step1"), s + " step 1: previous close outside, this close inside (already beyond the mid) starts the traverse, no signal on the crossing bar");
			// Count 1: a close exactly AT the midpoint continues; count 2: inside below mid continues; count 3: beyond the mid signals.
			Check(Step(a, px(5005), px(5006), ev, out lvn) == 0 && a.Lvns[0].Count == 1, s + " step 2: a close at the midpoint continues (count 1)");
			Check(Step(a, px(5003), px(5005), ev, out lvn) == 0 && a.Lvns[0].Count == 2, s + " step 2: a close inside short of the mid continues (count 2)");
			ev.Clear();
			Check(Step(a, px(5006), px(5003), ev, out lvn) == side && lvn == 0 && Has(ev, "signal") && a.Lvns[0].Side == 0, s + " step 2: a close beyond the mid on the 3rd later bar signals; the traverse ends");

			// Expiry: the 4th later bar ends the traverse even with a mid close.
			var b = Day1();
			Step(b, px(5001), px(4999), ev, out lvn);
			Step(b, px(5002), px(5001), ev, out lvn); Step(b, px(5002), px(5002), ev, out lvn); Step(b, px(5004), px(5002), ev, out lvn);
			ev.Clear();
			Check(Step(b, px(5006), px(5004), ev, out lvn) == 0 && Has(ev, "traverse-expired") && b.Lvns[0].Side == 0, s + " step 2: a mid close on the 4th later bar expires (traverse-expired)");
			Check(Step(b, px(5006), px(5006), ev, out lvn) == 0 && b.Lvns[0].Side == 0, s + " restart: the expired LVN does not restart without a new near-edge cross");

			// MidBars 1: the 1st later bar may signal, the 2nd expires.
			var b1 = Day1();
			b1.Step(px(5001), px(4999), 1, 1, ev, out lvn);
			Check(b1.Step(px(5006), px(5001), 1, 1, ev, out lvn) == side, s + " MidBars 1: the next bar may signal");
			var b2 = Day1();
			b2.Step(px(5001), px(4999), 1, 1, ev, out lvn); b2.Step(px(5002), px(5001), 1, 1, ev, out lvn);
			ev.Clear();
			Check(b2.Step(px(5006), px(5002), 1, 1, ev, out lvn) == 0 && Has(ev, "traverse-expired"), s + " MidBars 1: the 2nd later bar expires");
			// Long / short MidBars are separate: MidBarsLong 1, MidBarsShort 4.
			var bp = Day1();
			bp.Step(px(5001), px(4999), 1, 4, ev, out lvn); bp.Step(px(5002), px(5001), 1, 4, ev, out lvn);
			int bpSig = bp.Step(px(5006), px(5002), 1, 4, ev, out lvn);
			Check(side > 0 ? bpSig == 0 : bpSig == side, s + " MidBarsLong / MidBarsShort apply per side");

			// Failure: a close back outside the near edge ends the traverse; it may restart on a later bar.
			var c = Day1();
			Step(c, px(5001), px(4999), ev, out lvn);
			ev.Clear();
			Check(Step(c, px(4999.75), px(5001), ev, out lvn) == 0 && Has(ev, "traverse-failed") && !Has(ev, "step1") && c.Lvns[0].Side == 0, s + " step 2: a close back outside the near edge ends it (traverse-failed), no restart on the same bar");
			ev.Clear();
			Check(Step(c, px(5000.5), px(4999.75), ev, out lvn) == 0 && Has(ev, "step1") && c.Lvns[0].Side == side, s + " restart (I11c): a failed LVN starts step 1 again on a later near-edge cross");
			Check(Step(c, px(5007), px(5000.5), ev, out lvn) == side, s + " restart: the restarted traverse can signal");
			// A close back AT the near edge is not outside: the traverse continues.
			var c2 = Day1();
			Step(c2, px(5001), px(4999), ev, out lvn);
			Check(Step(c2, px(5000), px(5001), ev, out lvn) == 0 && c2.Lvns[0].Side == side, s + " step 2: a close exactly at the near edge continues");

			// Through the far edge: a close AT or beyond it ends the traverse (the target would be behind the entry).
			var e = Day1();
			Step(e, px(5001), px(4999), ev, out lvn);
			ev.Clear();
			Check(Step(e, px(5010), px(5001), ev, out lvn) == 0 && Has(ev, "through-far-edge") && e.Lvns[0].Side == 0, s + " step 2: a close at the far edge ends it (through-far-edge)");
			var e2 = Day1();
			Step(e2, px(5001), px(4999), ev, out lvn);
			ev.Clear();
			Check(Step(e2, px(5012), px(5001), ev, out lvn) == 0 && Has(ev, "through-far-edge"), s + " step 2: a close beyond the far edge ends it");
			Check(Step(e2, px(5009.75), px(5012), ev, out lvn) == 0 && e2.Lvns[0].Side == -side, s + " a close re-entering from beyond the far edge crosses the other edge from outside: the opposite-side traverse starts (mechanical mirror)");
			Check(!_Ps15Rules.TargetOk(side, px(5009.75), _Ps15Rules.FarTarget(side, 5000, 5010, 2, Tick), Tick), s + " a signal close inside the 2-tick target offset leaves no target (no-target)");

			// One attempt per day: after Spend no new step 1; an active traverse can still signal (attempt-used at the caller).
			var u = Day1(5000, 5010);
			Step(u, px(5001), px(4999), ev, out lvn);
			u.Spend();
			Check(u.Used && Step(u, px(5006), px(5001), ev, out lvn) == side, s + " attempt: an active traverse still completes after the attempt is used (the caller skips attempt-used)");
			ev.Clear();
			Check(Step(u, px(5001), px(4999), ev, out lvn) == 0 && !Has(ev, "step1") && u.Lvns[0].Side == 0, s + " attempt (I11c): no new step 1 once the day's attempt is used");

			// Day reset: a new trading day clears the traverse, the attempt and the levels.
			var r = Day1();
			Step(r, px(5001), px(4999), ev, out lvn); r.Spend();
			Check(r.Roll(D2) && !r.Used && !r.Sampled && r.Lvns.Count == 0 && double.IsNaN(r.Atr5) && r.Day == D2, s + " day reset: the attempt, the traverse and the levels are cleared");
			Check(!r.Roll(D2), s + " day reset: the same day does not reset again");
			r.Sample(null, new[] { 5000.0 }, new[] { 5010.0 }, 4.0, 0.5, 0.5);
			Check(r.Lvns[0].Side == 0 && Step(r, px(5006), px(5001), ev, out lvn) == 0, s + " day reset: yesterday's traverse does not carry (a mid close needs a new step 1)");
			// First RTH bar (I11a): the previous trading day's last RTH close (outside the near edge) starts step 1 on the 09:35 bar.
			ev.Clear();
			Check(Step(r, px(5001), px(4998), ev, out lvn) == 0 && Has(ev, "step1"), s + " first RTH bar (I11a): yesterday's last RTH close outside the near edge + today's first close inside starts step 1");
		}

		// Same-bar tie-break (I11b): two LVNs complete step 2 on the same bar -> the midpoint nearest the signal close wins, then the wider LVN.
		// (The third key, the lower z.low, can only separate LVNs with equal midpoints and equal widths, i.e. the same LVN, so it is not reachable here.)
		{
			var t = new _Ps15Day(); t.Roll(D1);
			t.Sample(null, new[] { 5000.0, 4998.0 }, new[] { 5010.0, 5014.0 }, 4.0, 0.5, 0.5);   // mids 5005 / 5006
			ev.Clear();
			t.Step(5001, 4997, 3, 3, ev, out lvn);   // prev 4997 < both lows; 5001 > both lows -> both start
			Check(t.Lvns[0].Side == 1 && t.Lvns[1].Side == 1, "tie: both LVNs start step 1 on the same bar");
			ev.Clear();
			Check(t.Step(5006.25, 5001, 3, 3, ev, out lvn) == 1 && lvn == 1 && Has(ev, "tie-lost") && t.Lvns[0].Side == 0 && t.Lvns[1].Side == 0, "tie (I11b): the midpoint nearest the signal close wins (5006 vs 5005); the other ends (tie-lost)");
			ev.Clear();
			Check(t.Step(5006, 5006.25, 3, 3, ev, out lvn) == 0 && !Has(ev, "step1"), "tie: no restart without a new near-edge cross from outside");
			Check(t.Step(4999, 5006, 3, 3, ev, out lvn) == 0 && t.Step(5000.5, 4999, 3, 3, ev, out lvn) == 0 && t.Lvns[0].Side == 1, "restart (I11c): the tie loser starts step 1 again on a later cross");

			var w = new _Ps15Day(); w.Roll(D1);
			w.Sample(null, new[] { 5000.0, 4998.0 }, new[] { 5010.0, 5012.0 }, 4.0, 0.5, 0.5);   // both mids 5005; widths 10 / 14
			w.Step(5001, 4997, 3, 3, ev, out lvn);
			Check(w.Step(5006, 5001, 3, 3, ev, out lvn) == 1 && lvn == 1, "tie (I11b): equal midpoint distance -> the wider LVN (index 1)");
			var w2 = new _Ps15Day(); w2.Roll(D1);
			w2.Sample(null, new[] { 4998.0, 5000.0 }, new[] { 5012.0, 5010.0 }, 4.0, 0.5, 0.5);   // the same pair in the other list order
			w2.Step(5001, 4997, 3, 3, ev, out lvn);
			Check(w2.Step(5006, 5001, 3, 3, ev, out lvn) == 1 && lvn == 0, "tie (I11b): the wider LVN wins regardless of list order");

			var f = new _Ps15Day(); f.Roll(D1);
			f.Sample(null, new[] { 5004.0, 5000.0 }, new[] { 5012.0, 5008.0 }, 4.0, 0.5, 0.5);   // mids 5008 / 5004
			f.Step(5005, 4999, 3, 3, ev, out lvn);
			Check(f.Lvns[0].Side == 1 && f.Lvns[1].Side == 1, "same bar: both LVNs start long");
			ev.Clear();
			Check(f.Step(5009, 5005, 3, 3, ev, out lvn) == 1 && lvn == 0 && Has(ev, "through-far-edge") && !Has(ev, "tie-lost"), "same bar: one LVN signals while the other's far edge is crossed (through-far-edge, not a tie)");

			var sh = new _Ps15Day(); sh.Roll(D1);
			sh.Sample(null, new[] { 5002.0, 5000.0 }, new[] { 5010.0, 5008.0 }, 4.0, 0.5, 0.5);   // short: mids 5006 / 5004
			sh.Step(5007.5, 5011, 3, 3, ev, out lvn);   // prev 5011 > both highs; 5007.5 < both highs -> both start short
			Check(sh.Lvns[0].Side == -1 && sh.Lvns[1].Side == -1, "tie setup: both LVNs start short");
			ev.Clear();
			Check(sh.Step(5003.75, 5007.5, 3, 3, ev, out lvn) == -1 && lvn == 1 && Has(ev, "tie-lost"), "tie (I11b) short: the nearer midpoint wins (5004 at 0.25 vs 5006 at 2.25)");
		}

		// Several LVNs, the first to complete step 2 is traded: one LVN completes while another is still counting.
		{
			var m = new _Ps15Day(); m.Roll(D1);
			m.Sample(null, new[] { 5000.0, 5020.0 }, new[] { 5010.0, 5030.0 }, 4.0, 0.5, 0.5);
			m.Step(5001, 4999, 3, 3, ev, out lvn);
			Check(m.Lvns[0].Side == 1 && m.Lvns[1].Side == 0, "several LVNs: each is tracked separately (only the crossed one starts)");
			Check(m.Step(5006, 5001, 3, 3, ev, out lvn) == 1 && lvn == 0, "several LVNs: the first LVN to complete step 2 is the signal");
		}
		// A long and a short signal from different LVNs never share an LVN state; an LVN cannot be long and short at once.
		{
			var x = Day1();
			x.Step(5001, 4999, 3, 3, ev, out lvn);
			Check(x.Lvns[0].Side == 1 && x.Step(5009, 5011, 3, 3, ev, out lvn) == 1, "one state per LVN: an active long traverse ignores a short-style cross (prev above the far edge) and still signals");
		}
	}
}
