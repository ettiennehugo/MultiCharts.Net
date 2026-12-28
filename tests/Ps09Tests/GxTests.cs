using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way PS-09's configureGx does: EntryProvided, SingleTarget, FinalTargetUnit Points = |target - planned entry|,
// no BE, no trail, FlatBy -1 (15:55 ET), TimeStopBars / TimeStopMinutes / MaxHoldDays 0, ExitAtT1, and the 13:30 ET clock exit through Invalidate (INVALIDATE -> TIME).
static partial class Program
{
	static ExitSession Gx09(double targetPoints, int timeStopMinutes = 0)
	{
		var e = new ExitSession();
		ExitConfig c = e.Config;
		c.Embedded = true;
		c.InitialStop = EInitialStop.EntryProvided;
		c.TargetMode = ETargetMode.SingleTarget; c.T1Value = 0;
		c.FinalTargetUnit = ETriggerUnit.Points; c.FinalTargetValue = targetPoints;
		c.BreakEven = EBreakEven.Off; c.TrailMode = ETrailMode.None;
		c.SessionExit = ESessionExit.FlatBy; c.FlatByHHMM = 1555; c.MaxHoldDays = 0;
		c.TimeStopBars = 0; c.TimeStopMinutes = timeStopMinutes; c.NewsExitMinutes = 0;
		c.SingleLotMode = ESingleLotMode.ExitAtT1;
		e.Start(new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 14, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
		return e;
	}

	static ExitBar Bar09(double high, double low, double close, int hh = 11, int mm = 30, bool invalidate = false)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = new DateTime(2024, 6, 4, hh, mm, 0), MinutesToNews = double.NaN, TrailLow = double.NaN, TrailHigh = double.NaN, Invalidate = invalidate };
	}

	static ExitPosition Open09(ExitSession e, int side, int q, double entry, double stop)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, side > 0 ? "PS09LE" : "PS09SE", new DateTime(2024, 6, 4, 11, 20, 0), 0);
		return p;
	}

	static void Gx()
	{
		foreach (int side in new[] { +1, -1 })
		{
			// IB [5000, 5010]. Short: C bar [5006, 5010.5] -> entry 5005.75, stop 5010.75, IbMid 5005 / OppositeEdge 5000. Long: C bar [4999.5, 5004] -> entry 5004.25, stop 4999.25, IbMid 5005 / OppositeEdge 5010.
			double cH = side > 0 ? 5004 : 5010.5, cL = side > 0 ? 4999.5 : 5006;
			double entry = _Ps09Rules.Trigger(side, cH, cL, Tick), structural = _Ps09Rules.StructuralStop(side, cH, cL, Tick);
			double stop = _Ps09Rules.Widen(side, entry, structural, 14 * Tick), mid = _Ps09Rules.Target(side, false, 5010, 5000), opp = _Ps09Rules.Target(side, true, 5010, 5000);
			double pts = Math.Abs(mid - entry), ptsOpp = Math.Abs(opp - entry);
			Check(Near(entry, side > 0 ? 5004.25 : 5005.75) && Near(stop, side > 0 ? 4999.25 : 5010.75) && Near(pts, 0.75) && Near(ptsOpp, side > 0 ? 5.75 : 5.75), S(side) + " plan: entry " + entry + ", stop " + stop + ", target points " + pts + " / " + ptsOpp);
			var e = Gx09(pts);
			var p = Open09(e, side, 2, entry, stop);
			Check(Near(p.FinalLevel, mid), S(side) + " GX target: SingleTarget at the planned entry -/+ |mid - entry| = the IB midpoint (" + p.FinalLevel + ")");
			Check(p.T1Qty == 0 && double.IsNaN(p.T1Level), S(side) + " GX target: no T1 / partial (LT1 / ST1 unused with SingleTarget)");
			Check(Near(p.Stop, stop), S(side) + " GX stop: the EntryProvided C-bar stop " + stop);
			var eo = Gx09(ptsOpp);
			var po = Open09(eo, side, 1, entry, stop);
			Check(Near(po.FinalLevel, opp), S(side) + " GX OppositeEdge target at the far IB edge (" + po.FinalLevel + ")");
			// Cost floor: a stop 1 point away arrives widened to 14 ticks.
			double close = side > 0 ? entry - 1 : entry + 1;
			double widened = _Ps09Rules.Widen(side, entry, close, 14 * Tick);
			var pw = Open09(Gx09(pts), side, 1, entry, widened);
			Check(Near(pw.Stop, entry - side * 3.5), S(side) + " GX floor: a 1-point stop is widened to 14 ticks (" + pw.Stop + ")");
			// No break-even / trail after a run toward the opposite edge.
			var n = Gx09(ptsOpp);
			var pn = Open09(n, side, 2, entry, stop);
			n.Manage(pn, Bar09(side > 0 ? entry + 4 : entry + 0.25, side > 0 ? entry - 0.25 : entry - 4, side > 0 ? entry + 3.5 : entry - 3.5));
			Check(Near(pn.Stop, stop) && pn.Open, S(side) + " GX: no break-even or trail (stop " + pn.Stop + ")");
			// The target fills the whole position.
			var t = Gx09(pts);
			var pt = Open09(t, side, 2, entry, stop);
			string tw = t.Manage(pt, Bar09(side > 0 ? mid + 0.5 : entry + 0.25, side > 0 ? entry - 0.25 : mid - 0.5, mid)).Reason;
			Check(tw == "TARGET" && !pt.Open, S(side) + " GX: the IB-mid target closes the whole position (" + tw + ")");
			// The stop.
			var st = Gx09(pts);
			var ps = Open09(st, side, 2, entry, stop);
			string sw = st.Manage(ps, Bar09(side > 0 ? entry + 0.25 : stop + 0.5, side > 0 ? stop - 0.5 : entry - 0.25, side > 0 ? stop - 0.25 : stop + 0.25)).Reason;
			Check(sw != null && sw.Contains("STOP") && !ps.Open, S(side) + " GX: a run through the C-bar stop closes the position (" + sw + ")");
			// The 13:30 clock exit: TimeStopMinutes 0 never exits on minutes from the 11:20 fill; Invalidate on the 13:30 bar exits (INVALIDATE -> TIME).
			var ck = Gx09(ptsOpp);
			var pc = Open09(ck, side, 2, entry, stop);
			bool open = true;
			for (int m = 21; m <= 149 && open; m++) open = ck.Manage(pc, Bar09(entry + 0.25, entry - 0.25, entry, 11 + m / 60, m % 60, _Ps09Rules.TimeStopDue(new TimeSpan(11 + m / 60, m % 60, 0), 1330))).Reason == null && pc.Open;
			Check(open, S(side) + " GX: TimeStopMinutes 0 keeps the position open through 13:29 (no 150-minute port time stop, no early Invalidate)");
			string ir = ck.Manage(pc, Bar09(entry + 0.25, entry - 0.25, entry, 13, 30, _Ps09Rules.TimeStopDue(Et(13, 30), 1330))).Reason;
			Check(ir == "INVALIDATE" && _Ps09Rules.ExitLabel(ir, Et(13, 31), 1330) == "TIME", S(side) + " GX: GxInvalidate on the 13:30 bar -> INVALIDATE, logged TIME (" + ir + ")");
			// The port's TimeStopMinutes 150 from an 11:20 fill would exit at 13:50, not 13:30 (documented difference, locked item 5).
			var port = Gx09(ptsOpp, 150);
			var pp = Open09(port, side, 2, entry, stop);
			string pr = null; int at = -1;
			for (int m = 21; m <= 200 && pr == null; m++) { pr = port.Manage(pp, Bar09(entry + 0.25, entry - 0.25, entry, 11 + m / 60, m % 60)).Reason; if (pr != null) at = (11 + m / 60) * 100 + m % 60; }
			Check(pr != null && pr != "INVALIDATE" && at > 1330, S(side) + " GX: the port's 150-minute TimeStopMinutes is fill-relative (" + pr + " at " + at + "), after the 13:30 clock exit");
			// Same-bar precedence: a stop hit beats Invalidate on the same bar.
			var pr2 = Gx09(ptsOpp);
			var pq = Open09(pr2, side, 2, entry, stop);
			string prr = pr2.Manage(pq, Bar09(side > 0 ? entry : stop + 1, side > 0 ? stop - 1 : entry, side > 0 ? stop - 0.5 : stop + 0.5, 13, 30, true)).Reason;
			Check(prr != null && prr.Contains("STOP"), S(side) + " GX precedence: the stop before INVALIDATE on the same bar (" + prr + ")");
			// Flat by 15:55 ET safety net (TimeStopHHMM may be moved up to 15:29).
			var fb = Gx09(ptsOpp);
			var pf = Open09(fb, side, 2, entry, stop);
			Check(fb.Manage(pf, Bar09(entry + 0.25, entry - 0.25, entry, 15, 30)).Reason == null, S(side) + " GX: still open at 15:30 ET without Invalidate");
			string why = fb.Manage(pf, Bar09(entry + 0.25, entry - 0.25, entry, 15, 55)).Reason;
			Check(why == "FLATBY", S(side) + " GX: flat by 15:55 ET (" + why + ")");
		}
	}
}
