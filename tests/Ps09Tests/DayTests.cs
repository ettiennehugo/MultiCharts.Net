using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// _Ps09Day with the host's steps (cBar / evaluate / armStop / pendingBar / attemptUsed in the strategy) reduced to the rules (spec 19 sections 3, 4, 5, 5a):
// the one C-bar evaluation per session, ib-not-ready and no-c-bar, the failure test, side-off / gate / no-target / size-0 skips that use the attempt, the
// pending stop re-sent every Data1 bar through 12:00 (a 12:00 resend may fill at 12:01) and cancelled at 12:01 or on a Data1 close beyond the C extreme,
// the fill and the fill-bar stop-out, attempt-used, the long mirror, the day roll, and the M-MTF closed-bar rule on the 11:00 ET Data2 C bar.
static partial class Program
{
	sealed class Sim
	{
		public readonly _Ps09Day D = new _Ps09Day();
		public readonly List<string> Log = new List<string>();
		public int EntryEnd = 1200, Q = 1, QResend = 1;
		public bool Opposite, SideBlocked, GateBlocked;
		public double FloorTicks = 14;
		public bool Armed, GxArmed;
		public int RestQty, Sends, Plans;
		public double Widened = double.NaN;
		public string LastSkip;
		public DateTime Day = new DateTime(2024, 6, 4);

		void skip(string k) { LastSkip = k; Log.Add(k); }

		/// <summary>The C-bar evaluation (evaluate + armStop in the strategy) on the Data1 bar closing at closeEt.</summary>
		public void Evaluate(bool ibReady, double ibH, double ibL, double cH, double cL, double cC, double penS, double penL, TimeSpan closeEt)
		{
			D.Roll(Day);
			if (D.Done || D.Evaluated) return;
			if (!ibReady) { D.Skip(); skip("ib-not-ready"); return; }
			string key = D.Evaluate(ibH, ibL, cH, cL, cC, penS, penL, Opposite, Tick);
			if (key != null) { skip(key); return; }
			int side = D.Side;
			if (SideBlocked) { D.Spend(); skip("side-off"); return; }
			if (GateBlocked) { D.Spend(); skip("roll-window"); return; }
			if (_Ps09Rules.Expired(closeEt, EntryEnd)) { D.Spend(); skip("expired"); return; }
			if (!_Ps09Rules.TargetOk(side, D.Target, D.Trigger, Tick)) { D.Spend(); skip("no-target"); return; }
			if (!_Ps09Rules.StopValid(side, D.Trigger, D.Stop)) { D.Spend(); skip("plan-rejected"); return; }
			double w = _Ps09Rules.Widen(side, D.Trigger, D.Stop, FloorTicks * Tick);
			D.Arm();
			if (Q < 1) { D.Cancel(); skip("size-0"); return; }
			Widened = w; RestQty = 0;
			send(Q);
		}

		/// <summary>No C bar by 11:05 (cBar in the strategy).</summary>
		public void NoCBar() { D.Roll(Day); if (D.Done || D.Evaluated) return; D.Skip(); skip("no-c-bar"); }

		/// <summary>A closed Data1 bar while flat after the evaluation: the fill-bar stop-out check, then pendingBar or attemptUsed.</summary>
		public void Bar(TimeSpan closeEt, double close)
		{
			if (Armed && !GxArmed) { Armed = false; RestQty = 0; D.Filled(); }
			if (D.Pending)
			{
				int side = D.Side;
				if (_Ps09Rules.Expired(closeEt, EntryEnd)) { cancel("expired"); return; }
				if (_Ps09Rules.Invalidated(side, close, D.CHigh, D.CLow)) { cancel("invalidated"); return; }
				if (SideBlocked) { cancel("side-off"); return; }
				if (GateBlocked) { cancel("event-blackout"); return; }
				if (QResend < 1) { cancel("size-0"); return; }
				send(QResend);
				return;
			}
			if (D.Done && D.Traded && !D.UsedLogged && !_Ps09Rules.Expired(closeEt, EntryEnd)) { D.MarkUsedLogged(); skip("attempt-used"); }
		}

		public void Fill() { if (D.Pending) D.Filled(); Armed = false; RestQty = 0; }

		void send(int q)
		{
			if (q != RestQty || !GxArmed) { Plans++; RestQty = q; GxArmed = true; }
			Armed = true; Sends++;
		}

		void cancel(string k) { D.Cancel(); Armed = false; RestQty = 0; GxArmed = false; skip(k); }
	}

	static void Day()
	{
		const double ibH = 5010, ibL = 5000, pen = 0.5;

		// Short base day: IB [5000, 5010], C bar [5006, 5010.5] close 5008 -> sell-stop 5005.75, stop 5010.75, target 5005 (IbMid).
		var a = new Sim();
		a.Evaluate(true, ibH, ibL, 5010.5, 5006, 5008, pen, pen, Et(11, 0));
		Check(a.D.Evaluated && a.D.Side == -1 && Near(a.D.Trigger, 5005.75) && Near(a.D.Stop, 5010.75) && Near(a.D.Target, 5005), "short: trigger C low - 1 tick, stop C high + 1 tick, target IB mid");
		Check(a.D.Pending && a.D.Used && a.Sends == 1 && a.Plans == 1 && Near(a.Widened, 5010.75), "short: armed on the 11:00 evaluation bar (attempt used, exitPlan with the first Send); the 5-point stop needs no floor");
		for (int m = 1; m <= 60; m++) a.Bar(Et(11 + m / 60, m % 60), 5006);
		Check(a.D.Pending && a.Sends == 61 && a.Plans == 1, "short: re-sent on every Data1 bar through 12:00 (exitPlan only once while q and GX are unchanged)");
		a.Bar(Et(12, 1), 5006);
		Check(!a.D.Pending && a.D.Done && a.LastSkip == "expired" && a.Sends == 61 && !a.Armed, "short: cancelled (expired) on the 12:01 bar unfilled; the 12:00 resend was the last");
		a.Bar(Et(12, 2), 5005);
		Check(a.Sends == 61 && a.Log.Count == 1, "short: one attempt per session: nothing re-arms after the expiry");
		a.Evaluate(true, ibH, ibL, 5010.5, 5006, 5008, pen, pen, Et(11, 0));
		Check(a.Sends == 61, "short: a second C-bar evaluation the same session is ignored");

		// A 12:00 resend may fill on 12:01.
		var f = new Sim();
		f.Evaluate(true, ibH, ibL, 5010.5, 5006, 5008, pen, pen, Et(11, 0));
		for (int m = 1; m <= 60; m++) f.Bar(Et(11 + m / 60, m % 60), 5006);
		f.Fill();
		Check(f.D.Traded && !f.D.Pending && f.D.Done && f.D.Used, "a stop re-sent on the 12:00 bar that fills on 12:01 is a trade (not expired)");

		// C-extreme cancel.
		var c = new Sim();
		c.Evaluate(true, ibH, ibL, 5010.5, 5006, 5008, pen, pen, Et(11, 0));
		c.Bar(Et(11, 10), 5010.5);
		Check(c.D.Pending, "short: a Data1 close at the C high does not cancel");
		c.Bar(Et(11, 11), 5010.75);
		Check(!c.D.Pending && c.LastSkip == "invalidated" && !c.GxArmed, "short: a Data1 close above the C high cancels (invalidated, GX disarmed)");

		// Long mirror: C bar [4999.5, 5006] close 5002 -> buy-stop 5006.25 above the IB mid 5005: no-target; C bar [4999.5, 5003] -> buy-stop 5003.25, stop 4999.25, target 5005.
		var l = new Sim();
		l.Evaluate(true, ibH, ibL, 5006, 4999.5, 5002, pen, pen, Et(11, 0));
		Check(l.D.Side == +1 && Near(l.D.Trigger, 5006.25) && Near(l.D.Stop, 4999.25) && l.LastSkip == "no-target" && l.D.Used && l.D.Done && l.Sends == 0, "long: entry 5006.25 above the IB mid 5005: no-target, attempt used, no send");
		var l2 = new Sim();
		l2.Evaluate(true, ibH, ibL, 5003, 4999.5, 5002, pen, pen, Et(11, 0));
		Check(l2.D.Side == +1 && Near(l2.D.Trigger, 5003.25) && Near(l2.D.Target, 5005) && l2.D.Pending && l2.Sends == 1, "long: buy-stop 1 tick above the C high, target the IB mid, armed");
		l2.Bar(Et(11, 5), 4999.25);
		Check(!l2.D.Pending && l2.LastSkip == "invalidated", "long: a Data1 close below the C low cancels (invalidated)");
		var lo = new Sim { Opposite = true };
		lo.Evaluate(true, ibH, ibL, 5006, 4999.5, 5002, pen, pen, Et(11, 0));
		Check(lo.D.Pending && Near(lo.D.Target, 5010), "long OppositeEdge: target IBH, armed");
		var so = new Sim { Opposite = true };
		so.Evaluate(true, ibH, ibL, 5010.5, 5006, 5008, pen, pen, Et(11, 0));
		Check(so.D.Pending && Near(so.D.Target, 5000), "short OppositeEdge: target IBL");

		// no-target boundary on the short side: C low 5005.25 -> entry 5005 = mid (skip); C low 5005.5 -> entry 5005.25 (exactly 1 tick: armed).
		var nt = new Sim();
		nt.Evaluate(true, ibH, ibL, 5010.5, 5005.25, 5008, pen, pen, Et(11, 0));
		Check(nt.LastSkip == "no-target" && nt.D.Used && nt.Sends == 0, "short: the C low at the IB mid + 1 tick -> no-target, attempt used");
		var nt2 = new Sim();
		nt2.Evaluate(true, ibH, ibL, 5010.5, 5005.5, 5008, pen, pen, Et(11, 0));
		Check(nt2.D.Pending, "short: a target exactly 1 tick below the entry is armed");

		// Skips: no-failure, both-sides, ib-not-ready, no-c-bar; side-off / gate / size-0 use the attempt.
		var nf = new Sim(); nf.Evaluate(true, ibH, ibL, 5010.25, 5004, 5008, pen, pen, Et(11, 0));
		Check(nf.LastSkip == "no-failure" && nf.D.Done && !nf.D.Used && nf.D.Side == 0 && nf.Sends == 0, "no-failure: the day ends, no order");
		var bs = new Sim(); bs.Evaluate(true, ibH, ibL, 5011, 4999, 5005, pen, pen, Et(11, 0));
		Check(bs.LastSkip == "both-sides" && bs.D.Done && bs.Sends == 0, "both-sides: the day ends, no order");
		var ib = new Sim(); ib.Evaluate(false, ibH, ibL, 5010.5, 5006, 5008, pen, pen, Et(11, 0));
		Check(ib.LastSkip == "ib-not-ready" && ib.D.Done && ib.D.Evaluated && ib.Sends == 0, "ib-not-ready: the day ends");
		var nc = new Sim(); nc.NoCBar();
		Check(nc.LastSkip == "no-c-bar" && nc.D.Done && nc.D.Evaluated, "no-c-bar (missing 11:00 Data2 bar by 11:05): the day ends");
		nc.Evaluate(true, ibH, ibL, 5010.5, 5006, 5008, pen, pen, Et(11, 10));
		Check(nc.Sends == 0, "after no-c-bar a late C bar is not evaluated");
		var so2 = new Sim { SideBlocked = true }; so2.Evaluate(true, ibH, ibL, 5010.5, 5006, 5008, pen, pen, Et(11, 0));
		Check(so2.LastSkip == "side-off" && so2.D.Used && so2.D.Done && so2.Sends == 0, "side-off at the arm uses the attempt");
		var g = new Sim { GateBlocked = true }; g.Evaluate(true, ibH, ibL, 5010.5, 5006, 5008, pen, pen, Et(11, 0));
		Check(g.LastSkip == "roll-window" && g.D.Used && g.Sends == 0, "a gate skip (roll window) at the arm uses the attempt");
		var z = new Sim { Q = 0 }; z.Evaluate(true, ibH, ibL, 5010.5, 5006, 5008, pen, pen, Et(11, 0));
		Check(z.LastSkip == "size-0" && z.D.Used && !z.D.Pending && z.Sends == 0, "size-0 at the arm uses the attempt (never a forced 1)");
		var late = new Sim(); late.Evaluate(true, ibH, ibL, 5010.5, 5006, 5008, pen, pen, Et(12, 5));
		Check(late.LastSkip == "expired" && late.D.Used && late.Sends == 0, "a C bar first seen after EntryEndHHMM is not armed (expired)");

		// Pending: a gate or size-0 on the resend cancels; q changes re-plan.
		var pg = new Sim(); pg.Evaluate(true, ibH, ibL, 5010.5, 5006, 5008, pen, pen, Et(11, 0));
		pg.GateBlocked = true; pg.Bar(Et(11, 30), 5006);
		Check(!pg.D.Pending && pg.LastSkip == "event-blackout" && pg.D.Used, "pending: a gate on the resend cancels, attempt used");
		var pq = new Sim(); pq.Evaluate(true, ibH, ibL, 5010.5, 5006, 5008, pen, pen, Et(11, 0));
		pq.QResend = 2; pq.Bar(Et(11, 1), 5006);
		Check(pq.Plans == 2 && pq.RestQty == 2 && pq.Sends == 2, "pending: exitPlan again when q changes (q != m_restQty)");
		pq.QResend = 0; pq.Bar(Et(11, 2), 5006);
		Check(!pq.D.Pending && pq.LastSkip == "size-0", "pending: size-0 on the resend cancels");

		// Fill-bar stop-out (armed && !GxArmed while flat) and attempt-used.
		var so3 = new Sim(); so3.Evaluate(true, ibH, ibL, 5010.5, 5006, 5008, pen, pen, Et(11, 0));
		so3.GxArmed = false; so3.Bar(Et(11, 3), 5006);
		Check(so3.D.Traded && so3.D.Done && !so3.D.Pending && so3.LastSkip == "attempt-used" && so3.Sends == 1, "fill stopped out on its own bar: the attempt is used, attempt-used logged, nothing re-armed");
		so3.Bar(Et(11, 4), 5006);
		Check(so3.Log.Count == 1, "attempt-used is logged once per session");
		var tr = new Sim(); tr.Evaluate(true, ibH, ibL, 5010.5, 5006, 5008, pen, pen, Et(11, 0));
		tr.Fill(); tr.Bar(Et(12, 30), 5006);
		Check(tr.D.Traded && tr.Log.Count == 0, "after the pending window (12:00) no attempt-used line");

		// Day roll.
		var r = new Sim(); r.Evaluate(true, ibH, ibL, 5010.5, 5006, 5008, pen, pen, Et(11, 0));
		Check(r.D.Roll(new DateTime(2024, 6, 5)) && !r.D.Evaluated && !r.D.Used && !r.D.Pending && !r.D.Traded && r.D.Side == 0 && double.IsNaN(r.D.Trigger), "a new trading day resets the session state");
		Check(!r.D.Roll(new DateTime(2024, 6, 5)), "the same day does not roll twice");

		// Section 3: the M-MTF closed-bar rule on the 11:00 Data2 bar (HtfClosedBar reads _MtfMath.ClosedIndex).
		DateTime d1 = new DateTime(2024, 6, 4, 11, 0, 0), c11 = new DateTime(2024, 6, 4, 11, 0, 0);
		Check(_MtfMath.BarZeroClosed(true, false, c11, d1) && _MtfMath.ClosedIndex(true, false, c11, d1, 0) == 0, "Status Close: the 11:00 Data2 bar is bar 0 (closed) on the 11:00 Data1 bar");
		Check(_MtfMath.BarZeroClosed(false, true, c11, d1), "Status None with time 11:00 not after the Data1 11:00 time: closed");
		Check(!_MtfMath.BarZeroClosed(false, true, c11, d1.AddMinutes(-1)) && _MtfMath.ClosedIndex(false, true, c11, d1.AddMinutes(-1), 0) == 1, "Status None but stamped after the Data1 time (10:59): forming, bar 1 (the 10:30 bar) is read");
		Check(!_MtfMath.BarZeroClosed(false, false, c11, d1.AddMinutes(-1)) && !_Ps09Rules.IsCBar(new TimeSpan(10, 30, 0), RthStart), "Status Inside (forming): bar 1 is the 10:30 IB bar, which is not the C bar");
	}
}
