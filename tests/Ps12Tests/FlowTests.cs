using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// Simulation of the PS-12 setup state machine (_PS12Book) bar by bar (spec 38 sections 4, 5, 5a, 10), long and mirrored short.
// Prices are written as distances d from the cluster on the trend side (positive = above the cluster for a long, below it for a short).
static partial class Program
{
	sealed class Sim
	{
		public _PS12Book Bk = new _PS12Book();
		public int Side;
		public int Q = 2;
		public double Structural, Widened, Target;
		public DateTime Day = new DateTime(2024, 6, 3);
		public List<string> Keys = new List<string>();
		public _PS12Act Last;
		public const double C = 5000;

		public Sim(int side, bool hl = false)
		{
			Side = side; Bk.HlMode = hl; Bk.Tick = Tick;
			Bk.DeltaLong = Bk.DeltaShort = 2 * Tick;
			Structural = P(-3); Widened = Structural; Target = P(10);
		}

		public double P(double d) { return C + Side * d; }

		/// <summary>A Data1 bar; hi / lo / cl are distances from the cluster on the trend side.</summary>
		public _PS12Bar Bar(int h, int m, double hi, double lo, double cl)
		{
			var b = new _PS12Bar();
			b.Day = Day; b.CloseEt = new TimeSpan(h, m, 0);
			b.High = Side > 0 ? P(hi) : P(lo); b.Low = Side > 0 ? P(lo) : P(hi); b.Close = P(cl);
			b.Rth = b.CloseEt > new TimeSpan(9, 30, 0) && b.CloseEt <= new TimeSpan(16, 0, 0);
			b.EntryOpen = b.CloseEt < new TimeSpan(15, 31, 0) || b.CloseEt >= new TimeSpan(18, 0, 0);
			b.TrendWarm = true; b.Trend = Side;
			return b;
		}

		public _PS12Bar Five(_PS12Bar b) { b.FiveDone = true; b.FiveHigh = b.High; b.FiveLow = b.Low; b.FiveClose = b.Close; return b; }

		public void Run(_PS12Bar b)
		{
			Bk.Begin(b.Day, false);
			Bk.Step(b, (s, e, st) => Q, Plan);
			Last = Bk.Act;
			foreach (string e in Bk.Events) Keys.Add(e.Substring(0, e.IndexOf('|')));
		}

		public void Plan(int s, double c, out double a, out double w, out double t) { a = Structural; w = Widened; t = Target; }

		public bool Has(string k) { return Keys.Contains(k); }
		public bool Sent { get { return (Last & _PS12Act.SendLimit) != 0; } }
		public bool Market { get { return (Last & _PS12Act.SendMarket) != 0; } }

		public _PS12Bar ClusterBar(bool ladderOk = true)
		{
			var c = Bar(10, 0, 6, 1, 4);
			c.New30 = true; c.Rth30 = true; c.LadderOk = ladderOk; c.Total = new double[] { 10, 20, 10 }; c.RowPrice = new double[] { P(2), C, P(3) };
			c.Range30 = 2; c.Atr30 = 4; c.Close30 = P(4);
			return c;
		}

		public _PS12Bar VBar(int h, int m, double closeDist)
		{
			var v = Bar(h, m, 6, 2, 4);
			v.New30 = true; v.Rth30 = true; v.Close30 = P(closeDist);
			return v;
		}

		/// <summary>Cluster bar at 10:00 and two validity closes at 10:30 and 11:00; the arm bar is 11:00.</summary>
		public void ToArmed()
		{
			Run(ClusterBar());
			Run(VBar(10, 30, 1));
			Run(VBar(11, 0, 1));
		}
	}

	static void Flow()
	{
		foreach (int side in new[] { +1, -1 })
		{
			var s = new Sim(side);
			s.ToArmed();
			Check(s.Bk.State == _PS12Book.Pending && s.Sent && Near(s.Bk.Cluster, 5000), S(side) + " cluster -> two validity closes -> limit armed and sent (" + s.Bk.State + ")");
			Check((s.Last & _PS12Act.Plan) != 0, S(side) + " exitPlan in the same bar as the first Send");
			s.Run(s.Bar(11, 1, 6, 2, 4));
			Check(s.Sent && (s.Last & _PS12Act.Plan) == 0, S(side) + " limit re-sent on the next bar");

			// Ladder across roll / without rows rejected.
			var lr = new Sim(side); lr.Run(lr.ClusterBar(false));
			Check(lr.Bk.State == _PS12Book.None, S(side) + " ladder across roll (or without rows) rejected");

			// Cluster row below 2 x median rejected; exactly 2 x accepted (above).
			var cm = new Sim(side); var cb = cm.ClusterBar(); cb.Total = new double[] { 10, 19, 10 }; cm.Run(cb);
			Check(cm.Bk.State == _PS12Book.None, S(side) + " cluster row below 2 x median rejected");
			var pr = new Sim(side); cb = pr.ClusterBar(); pr.Run(cb);
			var pz = new Sim(side); cb = pz.ClusterBar(); cb.Range30 = 0.7 * 4 + 0.01; pz.Run(cb);
			Check(pr.Bk.State == _PS12Book.Tracking && pz.Bk.State == _PS12Book.None, S(side) + " pause range above 0.7 x ATR rejected, at 0.5 accepted");
			var wu = new Sim(side); cb = wu.ClusterBar(); cb.Atr30 = 0; wu.Run(cb);
			Check(wu.Bk.State == _PS12Book.None && wu.Has("warmup"), S(side) + " ATR not available -> warmup, no cluster");
			var cs = new Sim(side); cb = cs.ClusterBar(); cb.Close30 = 5000; cs.Run(cb);
			Check(cs.Bk.State == _PS12Book.None, S(side) + " cluster not beyond the close on the pullback side rejected");

			// Touch before validation clears.
			var e = new Sim(side);
			e.Run(e.ClusterBar());
			Check(e.Bk.State == _PS12Book.Tracking && e.Bk.ClusterFound, S(side) + " cluster found on the closed RTH 30m bar");
			e.Run(e.Bar(10, 5, 3, 0, 2));
			Check(e.Bk.State == _PS12Book.None && e.Has("touched-early"), S(side) + " touch before validation clears (touched-early)");

			// Close equal to cluster + delta resets the count.
			var r = new Sim(side);
			r.Run(r.ClusterBar());
			r.Run(r.VBar(10, 30, 1));
			Check(r.Bk.Count == 1, S(side) + " first validity close counted");
			r.Run(r.VBar(11, 0, 0.5));
			Check(r.Bk.Count == 0 && r.Bk.State == _PS12Book.Tracking, S(side) + " close equal to cluster + delta resets the count");
			r.Run(r.VBar(11, 30, 1));
			r.Run(r.VBar(12, 0, 1));
			Check(r.Bk.State == _PS12Book.Pending, S(side) + " two validity closes after the reset validate");

			var nr = new Sim(side);
			nr.Run(nr.ClusterBar());
			var on = nr.VBar(20, 0, 3); on.Rth30 = false; nr.Run(on);
			Check(nr.Bk.Count == 0, S(side) + " an overnight 30m close is not a validity close");

			// Trend lost cancels pending limit.
			var tl = new Sim(side); tl.ToArmed();
			var tb = tl.Bar(11, 5, 6, 2, 4); tb.Trend = -side; tl.Run(tb);
			Check(tl.Bk.State == _PS12Book.None && tl.Has("trend-lost") && (tl.Last & _PS12Act.Disarm) != 0 && !tl.Bk.AttemptUsed, S(side) + " trend lost cancels the pending limit (no attempt)");

			// Fill and exit clear the cluster.
			var f = new Sim(side); f.ToArmed();
			f.Bk.Filled();
			Check(f.Bk.State == _PS12Book.InTrade && f.Bk.AttemptUsed && double.IsNaN(f.Bk.Cluster), S(side) + " limit first touch filled: attempt used, cluster cleared");
			f.Bk.Exited();
			Check(f.Bk.State == _PS12Book.None, S(side) + " cluster cleared after the exit");

			var tu = new Sim(side); tu.ToArmed();
			tu.Run(tu.Bar(11, 5, 3, 0, 1));
			Check(tu.Bk.State == _PS12Book.None && tu.Has("touch-unfilled"), S(side) + " touch unfilled cancels (touch-unfilled)");

			var nt = new Sim(side); nt.Target = 5000; nt.ToArmed();
			Check(nt.Bk.State == _PS12Book.None && nt.Has("no-target") && nt.Bk.AttemptUsed, S(side) + " no swing beyond the cluster -> no-target, attempt used");

			var sb = new Sim(side); sb.Widened = 5000; sb.ToArmed();
			Check(sb.Bk.State == _PS12Book.None && sb.Has("stop-beyond-entry") && sb.Bk.AttemptUsed, S(side) + " stop not 1 tick beyond -> stop-beyond-entry");

			// GX spec rev 1.4 §4.14.4 step 4: the structural stop is checked too, even when the cost floor widened the stop clear of the entry.
			var ss = new Sim(side); ss.Structural = Sim.C; ss.Widened = ss.P(-8); ss.ToArmed();
			Check(ss.Bk.State == _PS12Book.None && ss.Has("stop-beyond-entry") && ss.Bk.AttemptUsed, S(side) + " structural stop on the cluster with the widened stop clear -> stop-beyond-entry");
			var sx = new Sim(side); sx.Structural = sx.P(2); sx.Widened = sx.P(-8); sx.ToArmed();
			Check(sx.Bk.State == _PS12Book.None && sx.Has("stop-beyond-entry") && sx.Bk.AttemptUsed, S(side) + " structural stop across the cluster with the widened stop clear -> stop-beyond-entry");
			var hs = new Sim(side, true); hs.ToArmed();
			hs.Run(hs.Bar(11, 2, 3, -0.25, 0.5));
			hs.Bk.Structural = hs.P(1); hs.Bk.Stop = hs.P(-8);
			hs.Run(hs.Five(hs.Bar(11, 10, 3, 0, 1)));
			Check(!hs.Market && hs.Has("stop-beyond-entry") && hs.Bk.AttemptUsed, S(side) + " HL structural stop on the HL close with the widened stop clear -> stop-beyond-entry");

			var so = new Sim(side); if (side > 0) so.Bk.LongAllowed = false; else so.Bk.ShortAllowed = false; so.ToArmed();
			Check(so.Has("side-off") && so.Bk.AttemptUsed, S(side) + " side-off at the arm uses the attempt");

			var z = new Sim(side); z.Q = 0; z.ToArmed();
			Check(z.Has("size-0") && z.Bk.AttemptUsed && z.Bk.State == _PS12Book.None, S(side) + " size-0 at the arm uses the attempt");

			// One attempt per day: a later validation is attempt-used.
			var au = new Sim(side); au.ToArmed(); au.Bk.Filled(); au.Bk.Exited();
			au.Run(au.ClusterBar()); au.Run(au.VBar(10, 30, 1)); au.Run(au.VBar(11, 0, 1));
			Check(au.Has("attempt-used") && au.Bk.State == _PS12Book.None, S(side) + " second setup on the same day -> attempt-used");

			// Pause at cut-off and resume next RTH open.
			var p = new Sim(side); p.ToArmed();
			p.Run(p.Bar(15, 31, 6, 2, 4));
			Check(p.Bk.State == _PS12Book.Pending && p.Bk.Paused && !p.Sent && p.Has("entry-cutoff"), S(side) + " pause at the cut-off");
			p.Run(p.Bar(19, 0, 6, 2, 4));
			Check(p.Bk.Paused && !p.Sent, S(side) + " paused limit not re-sent in the evening session");
			p.Day = p.Day.AddDays(1);
			p.Run(p.Bar(9, 31, 6, 2, 4));
			Check(p.Bk.State == _PS12Book.Pending && p.Bk.Paused && !p.Sent, S(side) + " day reset keeps a paused limit");
			p.Run(p.Bar(9, 44, 6, 2, 4));
			Check(p.Bk.Paused && !p.Sent, S(side) + " paused limit not re-sent before 09:45 ET");
			double stop0 = p.Bk.Stop, tgt0 = p.Bk.Target;
			p.Structural = 1; p.Target = 2;
			p.Run(p.Bar(9, 45, 6, 2, 4));
			Check(p.Sent && !p.Bk.Paused && Near(p.Bk.Stop, stop0) && Near(p.Bk.Target, tgt0), S(side) + " resume at the next RTH open (09:45) keeps the frozen stop and target");

			// Touch while paused consumes the cluster.
			var tp = new Sim(side); tp.ToArmed();
			tp.Run(tp.Bar(15, 31, 6, 2, 4));
			tp.Run(tp.Bar(15, 40, 6, 0, 0));
			Check(tp.Bk.State == _PS12Book.None && tp.Has("touch-while-paused") && !tp.Bk.AttemptUsed, S(side) + " touch while paused consumes the cluster (touch-while-paused)");
			var tg = new Sim(side); tg.ToArmed();
			tg.Run(tg.Bar(15, 31, 6, 2, 4));
			tg.Day = tg.Day.AddDays(1);
			tg.Run(tg.Bar(9, 45, 6, 0, 0));
			Check(tg.Bk.State == _PS12Book.None && tg.Has("trigger-passed") && (tg.Last & _PS12Act.Disarm) != 0, S(side) + " first resend after a pause with the close at or through the cluster -> trigger-passed");

			// Resume with the close at the cluster but no touch on the resume bar: trigger-passed. A paused limit whose resume bar closes at the
			// cluster necessarily traded there, so drive the rule through a resume bar with Low above the cluster? Impossible for a long. Instead
			// check the first-resend branch with a short-lived pause where the resume bar closes at the cluster and the touch is the close.
			var bo = new Sim(side); bo.ToArmed();
			var bb = bo.Bar(11, 10, 6, 2, 4); bb.Blackout = true; bo.Run(bb);
			Check(bo.Bk.Paused && bo.Has("event-blackout") && !bo.Bk.AttemptUsed, S(side) + " event blackout pauses the limit without using the attempt");
			var bn = bo.Bar(11, 11, 3, 0, 1); bn.Blackout = true; bo.Run(bn);
			Check(bo.Bk.State == _PS12Book.None && bo.Has("touch-while-paused"), S(side) + " touch while paused by blackout consumes the cluster");
			var br = new Sim(side); br.ToArmed();
			bb = br.Bar(11, 10, 6, 2, 4); bb.Blackout = true; br.Run(bb);
			br.Run(br.Bar(11, 20, 6, 2, 4));
			Check(br.Sent && !br.Bk.Paused, S(side) + " limit resumes when the blackout ends");

			var nw = new Sim(side); nw.ToArmed();
			var nb = nw.Bar(11, 10, 6, 2, 4); nb.News = true; nw.Run(nb);
			Check(nw.Bk.Paused && nw.Has("news"), S(side) + " news window pauses the limit");

			var rr = new Sim(side); rr.ToArmed();
			rr.Bk.Begin(rr.Day, true);
			Check(rr.Bk.State == _PS12Book.None && (rr.Bk.Act & _PS12Act.Disarm) != 0, S(side) + " roll reset clears the cluster and the pending limit");

			var rw = new Sim(side); rw.ToArmed();
			var rb = rw.Bar(11, 5, 6, 2, 4); rb.RollWindow = true; rw.Run(rb);
			Check(rw.Bk.State == _PS12Book.None && rw.Has("roll-window") && (rw.Last & _PS12Act.Disarm) != 0, S(side) + " roll-window day cancels a pending limit");

			var q0 = new Sim(side); q0.ToArmed();
			q0.Q = 0;
			q0.Run(q0.Bar(11, 5, 6, 2, 4));
			Check(q0.Bk.State == _PS12Book.Pending && q0.Has("size-0") && !q0.Sent && !q0.Bk.AttemptUsed, S(side) + " recomputed q 0: limit not sent, stays pending");
			q0.Run(q0.Bar(11, 6, 3, 0, 1));
			Check(q0.Bk.State == _PS12Book.None && q0.Has("touch-while-size-0"), S(side) + " touch on a bar where q == 0 left the limit unsent -> touch-while-size-0, cluster cleared");

			// Same-bar fill and stop-out (Analyst audit of #295): the book consumes the attempt and clears the setup; a later validation the same day is attempt-used.
			var rt = new Sim(side); rt.ToArmed();
			Check(rt.Bk.Working, S(side) + " limit working after the arm");
			rt.Bk.Filled(); rt.Bk.Exited();   // filled and stopped out on the fill bar
			Check(rt.Bk.AttemptUsed && rt.Bk.State == _PS12Book.None && !rt.Bk.Working, S(side) + " limit same-bar fill and stop-out: attempt used, cluster cleared");
			rt.Run(rt.ClusterBar()); rt.Run(rt.VBar(10, 30, 1)); rt.Run(rt.VBar(11, 0, 1));
			Check(rt.Has("attempt-used") && rt.Bk.State == _PS12Book.None && !rt.Sent, S(side) + " no second entry after a same-bar fill and stop-out");
			var mr = new Sim(side, true); mr.ToArmed();
			mr.Run(mr.Bar(11, 2, 3, -0.25, 0.5));
			mr.Run(mr.Five(mr.Bar(11, 10, 3, 0, 1)));
			Check(mr.Market && mr.Bk.MarketSent, S(side) + " HL / LH market entry sent");
			mr.Bk.AttemptUsed = true; mr.Bk.MarketSent = false; mr.Bk.ClearCluster();   // strategy: MarketSent && flat && !GxArmed after exitBar()
			mr.Run(mr.ClusterBar()); mr.Run(mr.VBar(10, 30, 1)); mr.Run(mr.VBar(11, 0, 1));
			Check(mr.Has("attempt-used") && !mr.Market && mr.Bk.State == _PS12Book.None, S(side) + " no second entry after an HL / LH same-bar fill and stop-out");

			var sr = new Sim(side); sr.ToArmed(); sr.Bk.AttemptUsed = true;
			sr.Bk.ResetRun();
			Check(sr.Bk.State == _PS12Book.None && !sr.Bk.AttemptUsed && double.IsNaN(sr.Bk.Cluster), S(side) + " StartCalc reset clears all cluster state");

			// HL variant.
			var h = new Sim(side, true); h.ToArmed();
			Check(h.Bk.State == _PS12Book.WaitTouch && !h.Sent, S(side) + " HL variant: no resting limit after validation");
			h.Run(h.Bar(11, 2, 3, -0.25, 0.5));
			Check(h.Bk.State == _PS12Book.HlWait, S(side) + " HL variant: first touch (delta 0) starts the HL wait");
			h.Run(h.Five(h.Bar(11, 5, 3, -0.25, 1)));
			Check(h.Bk.State == _PS12Book.HlWait && !h.Market, S(side) + " HL variant: a 5-minute low equal to the touch bar low is not an HL");
			h.Run(h.Five(h.Bar(11, 10, 3, 0, 1)));
			Check(h.Market && Near(h.Bk.PlannedEntry, h.P(1)) && h.Bk.OrderSide == side, S(side) + " HL variant: HL confirmed, market sent, planned entry = HL close (" + h.Bk.PlannedEntry + ")");

			var hn = new Sim(side, true); hn.ToArmed();
			hn.Run(hn.Bar(11, 2, 3, 0.25, 0.5));
			Check(hn.Bk.State == _PS12Book.WaitTouch, S(side) + " HL variant: a low one tick short of the cluster is not a touch (delta 0)");

			var hl = new Sim(side, true); hl.ToArmed();
			hl.Run(hl.Bar(11, 2, 3, -0.25, 0.5));
			hl.Run(hl.Five(hl.Bar(11, 5, 3, -0.5, 1)));
			Check(hl.Bk.State == _PS12Book.None && hl.Has(side > 0 ? "hl-lower-low" : "lh-higher-high"), S(side) + " HL lower low -> hl-lower-low (short lh-higher-high)");

			var hx = new Sim(side, true); hx.ToArmed();
			hx.Run(hx.Bar(15, 20, 3, -0.25, 0.5));
			hx.Run(hx.Bar(15, 31, 3, 1, 2));
			Check(hx.Bk.State == _PS12Book.None && hx.Has("hl-expired"), S(side) + " HL not completed by the cut-off -> hl-expired");

			var ho = new Sim(side, true); ho.ToArmed();
			ho.Run(ho.Bar(15, 20, 3, -0.25, 0.5));
			ho.Day = ho.Day.AddDays(1);
			ho.Run(ho.Bar(9, 31, 3, 1, 2));
			Check(ho.Bk.State == _PS12Book.None && ho.Has("hl-expired"), S(side) + " HL never carries overnight");

			// HL target / stop checked against the HL close.
			var ht = new Sim(side, true); ht.Target = ht.P(0.5); ht.ToArmed();
			ht.Run(ht.Bar(11, 2, 3, -0.25, 0.5));
			ht.Run(ht.Five(ht.Bar(11, 10, 3, 0, 1)));
			Check(!ht.Market && ht.Has("no-target"), S(side) + " HL target not beyond the HL close -> no-target");
		}
	}
}
