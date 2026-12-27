using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// _Dv23Day driven the way CalcBar drives it: the IB on the 10:30 bar, the untouched test on bars after 10:30, one decision on the decision bar,
// the later hits for the TOUCH line. Bars are (ET close, high, low, close).
static partial class Program
{
	struct B { public TimeSpan T; public double H, L, C; public B(int hh, int mm, double h, double l, double c) { T = new TimeSpan(hh, mm, 0); H = h; L = l; C = c; } }

	/// <summary>Replays one day; returns the decision key ("none" when no decision bar was reached) and the side / target.</summary>
	static string RunDay(_Dv23Day st, List<B> bars, int decisionHhmm, bool inclusive, out int side, out double target, out int decisions)
	{
		side = 0; target = double.NaN; decisions = 0;
		string key = "none";
		st.Roll(new DateTime(2024, 6, 3));
		foreach (B b in bars)
		{
			if (b.T >= _Dv23Rules.IbEnd) st.SetIb(5010, 5000);   // Session.ibComplete is true from the 10:30 bar (N7)
			if (_Dv23Rules.InTouchWindow(b.T, _Dv23Rules.IbEnd)) st.Bar(b.H, b.L, inclusive);
			if (st.Decided || !_Dv23Rules.IsDecisionBar(b.T, decisionHhmm)) continue;
			int s; double t;
			key = _Dv23Rules.Decide(st.IbReady, st.Touched, b.C, st.IbHigh, st.IbLow, Tick, 1, 1, out s, out t) ?? "trade";
			st.Decide(s); side = s; target = t; decisions++;
		}
		return key;
	}

	static List<B> Quiet(int fromH, int fromM, int toH, int toM, double h, double l, double c)
	{
		var list = new List<B>();
		for (var t = new TimeSpan(fromH, fromM, 0); t <= new TimeSpan(toH, toM, 0); t = t.Add(TimeSpan.FromMinutes(1))) list.Add(new B(t.Hours, t.Minutes, h, l, c));
		return list;
	}

	static void Days()
	{
		int side, n; double target;

		// IB completion: no IB before the 10:30 bar, the IB set once.
		var st = new _Dv23Day();
		st.Roll(new DateTime(2024, 6, 3));
		Check(!st.IbReady && double.IsNaN(st.Mid), "IB: not ready before completion");
		Check(st.SetIb(5010, 5000) && !st.SetIb(5020, 4990) && Near(st.IbHigh, 5010) && Near(st.Width, 10) && Near(st.Mid, 5005), "IB: set once on completion (later calls ignored)");
		var z = new _Dv23Day(); z.Roll(new DateTime(2024, 6, 3));
		Check(!z.SetIb(5000, 5000) && !z.IbReady, "IB: a zero range is not ready");
		Check(st.Roll(new DateTime(2024, 6, 4)) && !st.IbReady && !st.Decided && !st.Touched && !st.Roll(new DateTime(2024, 6, 4)), "Roll: a new day resets the record once");

		foreach (int sd in new[] { +1, -1 })
		{
			double c = sd > 0 ? 5007 : 5003;
			// 1030 cell: untouched, 10:35 decides.
			var bars = Quiet(10, 25, 15, 59, 5008, 5002, c);
			var d1 = new _Dv23Day();
			string k = RunDay(d1, bars, 1030, true, out side, out target, out n);
			Check(k == "trade" && side == sd && n == 1 && Near(target, sd > 0 ? 5009.75 : 5000.25), S(sd) + " 1030: untouched, decision at 10:35 trades toward the near extreme (" + k + ")");
			Check(d1.Sampled && d1.Side == sd && !d1.HitHigh && !d1.HitLow, S(sd) + " 1030: a touch-rate sample with no later hit");

			// 1100 cell (locked item 5): the untouched test runs from 10:30; a touch at 10:45 blocks the 11:05 decision.
			var b2 = Quiet(10, 25, 15, 59, 5008, 5002, c);
			b2[b2.FindIndex(x => x.T == Et(10, 45))] = new B(10, 45, sd > 0 ? 5010 : 5008, sd > 0 ? 5002 : 5000, c);
			var d2 = new _Dv23Day();
			Check(RunDay(d2, b2, 1100, true, out side, out target, out n) == "ib-touched" && n == 1 && !d2.Sampled, S(sd) + " 1100: a touch at 10:45 (before the 11:05 decision) -> ib-touched, not a sample");
			// Same bars in the 1030 cell: 10:35 decided before the 10:45 touch, and the touch is a later hit.
			var d3 = new _Dv23Day();
			Check(RunDay(d3, b2, 1030, true, out side, out target, out n) == "trade" && (sd > 0 ? d3.HitHigh && !d3.HitLow : d3.HitLow && !d3.HitHigh), S(sd) + " 1030: the 10:45 touch after the 10:35 decision is a later hit (TOUCH)");

			// Inclusive vs strict: a bar exactly at the extreme.
			var b4 = Quiet(10, 25, 15, 59, 5008, 5002, c);
			b4[b4.FindIndex(x => x.T == Et(10, 33))] = new B(10, 33, sd > 0 ? 5010 : 5008, sd > 0 ? 5002 : 5000, c);
			Check(RunDay(new _Dv23Day(), b4, 1030, true, out side, out target, out n) == "ib-touched", S(sd) + " inclusive: a bar at the extreme at 10:33 -> ib-touched");
			Check(RunDay(new _Dv23Day(), b4, 1030, false, out side, out target, out n) == "trade", S(sd) + " strict: a bar at the extreme is not a touch");

			// The decision bar itself counts for the untouched test.
			var b5 = Quiet(10, 25, 15, 59, 5008, 5002, c);
			b5[b5.FindIndex(x => x.T == Et(10, 35))] = new B(10, 35, sd > 0 ? 5010.5 : 5008, sd > 0 ? 5002 : 4999.5, c);
			Check(RunDay(new _Dv23Day(), b5, 1030, true, out side, out target, out n) == "ib-touched", S(sd) + " the decision bar's own touch -> ib-touched");

			// The 10:30 IB bar's own high / low at the extreme (it made the IB) is not a touch.
			var b6 = Quiet(10, 25, 15, 59, 5008, 5002, c);
			b6[b6.FindIndex(x => x.T == Et(10, 30))] = new B(10, 30, 5010, 5000, c);
			Check(RunDay(new _Dv23Day(), b6, 1030, true, out side, out target, out n) == "trade", S(sd) + " the 10:30 IB bar at the extremes is not in the touch window");
		}

		// at-mid / no-target end the session (locked item 8): one decision, later closes are not checked.
		var mid = Quiet(10, 25, 15, 59, 5008, 5002, 5006);
		mid[mid.FindIndex(x => x.T == Et(10, 35))] = new B(10, 35, 5008, 5002, 5005);
		var dm = new _Dv23Day();
		Check(RunDay(dm, mid, 1030, true, out side, out target, out n) == "at-mid" && n == 1 && side == 0 && dm.Decided && dm.Sampled, "at-mid at 10:35 ends the session: one decision, the later 10:40 close above mid is not checked (locked item 8)");
		var nt = Quiet(10, 25, 15, 59, 5009.75, 5002, 5006);
		nt[nt.FindIndex(x => x.T == Et(10, 35))] = new B(10, 35, 5009.75, 5002, 5009.75);
		Check(RunDay(new _Dv23Day(), nt, 1030, true, out side, out target, out n) == "no-target" && n == 1 && side == 1, "no-target at 10:35 ends the session (one decision)");

		// One decision per session; the touch-rate flags.
		var one = new _Dv23Day();
		RunDay(one, Quiet(10, 25, 15, 59, 5008, 5002, 5007), 1030, true, out side, out target, out n);
		Check(n == 1, "one decision per session across every later 5-minute close");
		one.MarkTraded(); one.MarkTouchLogged();
		Check(one.Traded && !one.TouchPending, "TOUCH owed once");
		one.Bar(5011, 4990, true);
		Check(!one.HitHigh && !one.HitLow, "no hits recorded after the TOUCH line");

		// No IB: the decision bar decides with no-ib, not a sample.
		var noib = new _Dv23Day(); noib.Roll(new DateTime(2024, 6, 3));
		noib.Bar(5011, 4990, true);
		Check(!noib.Touched, "no IB: bars do not touch");
		int s0; double t0;
		Check(_Dv23Rules.Decide(noib.IbReady, noib.Touched, 5006, noib.IbHigh, noib.IbLow, Tick, 1, 1, out s0, out t0) == "no-ib", "no IB -> no-ib");
		noib.Decide(s0);
		Check(noib.Decided && !noib.Sampled, "no-ib decides the day and is not a touch-rate sample");
	}
}
