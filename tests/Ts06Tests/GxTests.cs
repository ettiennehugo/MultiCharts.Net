using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way TS-06's configureGx does: EntryProvided, SingleTarget, FinalTargetUnit Points = |V - planned entry|,
// no BE, no trail, FlatBy -1 (15:55 ET), TimeStopBars / TimeStopMinutes / MaxHoldDays 0, and the 10:15 ET clock exit through Invalidate (INVALIDATE -> TIME).
static partial class Program
{
	static ExitSession Gx06(double targetPoints, int timeStopMinutes = 0)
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
		e.Start(new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 14, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
		return e;
	}

	static ExitBar Bar06(double high, double low, double close, int hh = 9, int mm = 50, bool invalidate = false)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = new DateTime(2024, 6, 4, hh, mm, 0), MinutesToNews = double.NaN, TrailLow = double.NaN, TrailHigh = double.NaN, Invalidate = invalidate };
	}

	static ExitPosition Open06(ExitSession e, int side, int q, double entry, double stop)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, side > 0 ? "TS06LE" : "TS06SE", new DateTime(2024, 6, 4, 9, 36, 0), 0);
		return p;
	}

	static void Gx()
	{
		foreach (int side in new[] { +1, -1 })
		{
			// Short base day: entry 4997.75, ON high 5005, V 4987.25; long mirror: entry 5002.25, ON low 4995, V 5012.75.
			double entry = side > 0 ? 5002.25 : 4997.75, v = side > 0 ? 5012.75 : 4987.25;
			double structural = _Ts06Rules.Stop(side, false, entry, 5005, 4995, 6, 0.5);
			double stop = _Ts06Rules.Widen(side, entry, structural, 14 * Tick), pts = Math.Abs(v - entry);
			Check(Near(stop, side > 0 ? 4995 : 5005) && Near(pts, 10.5), S(side) + " plan: entry " + entry + ", stop " + stop + ", target points " + pts);
			var e = Gx06(pts);
			var p = Open06(e, side, 2, entry, stop);
			Check(Near(p.FinalLevel, v), S(side) + " GX target: SingleTarget at the planned entry -/+ |V - entry| = the frozen ETH VWAP (" + p.FinalLevel + ")");
			Check(p.T1Qty == 0 && double.IsNaN(p.T1Level), S(side) + " GX target: no T1 / partial (LT1 / ST1 unused with SingleTarget)");
			Check(Near(p.Stop, stop), S(side) + " GX stop: the EntryProvided overnight-extreme stop " + stop);
			// Cost floor: a close ON extreme arrives widened to 14 ticks.
			double close = side > 0 ? entry - 1 : entry + 1;
			double widened = _Ts06Rules.Widen(side, entry, close, 14 * Tick);
			var pw = Open06(Gx06(pts), side, 1, entry, widened);
			Check(Near(pw.Stop, entry - side * 3.5), S(side) + " GX floor: a 1-point ON extreme stop is widened to 14 ticks (" + pw.Stop + ")");
			// No break-even / trail after a run toward the target.
			var n = Gx06(pts);
			var pn = Open06(n, side, 2, entry, stop);
			n.Manage(pn, Bar06(side > 0 ? entry + 8 : entry + 0.5, side > 0 ? entry - 0.5 : entry - 8, side > 0 ? entry + 7 : entry - 7));
			Check(Near(pn.Stop, stop) && pn.Open, S(side) + " GX: no break-even or trail (stop " + pn.Stop + ")");
			// The target fills.
			var t = Gx06(pts);
			var pt = Open06(t, side, 2, entry, stop);
			string tw = t.Manage(pt, Bar06(side > 0 ? v + 0.5 : entry + 0.5, side > 0 ? entry - 0.5 : v - 0.5, v)).Reason;
			Check(tw == "TARGET" && !pt.Open, S(side) + " GX: the ETH VWAP target closes the whole position (" + tw + ")");
			// The stop.
			var st = Gx06(pts);
			var ps = Open06(st, side, 2, entry, stop);
			string sw = st.Manage(ps, Bar06(side > 0 ? entry + 0.5 : stop + 0.5, side > 0 ? stop - 0.5 : entry - 0.5, side > 0 ? stop - 0.25 : stop + 0.25)).Reason;
			Check(sw != null && sw.Contains("STOP") && !ps.Open, S(side) + " GX: a run through the overnight extreme closes the position (" + sw + ")");
			// The 10:15 clock exit: TimeStopMinutes 0 never exits on minutes from the fill; the host's Invalidate on the 10:15 bar exits (INVALIDATE -> TIME).
			var ck = Gx06(pts);
			var pc = Open06(ck, side, 2, entry, stop);
			bool open = true;
			for (int m = 37; m <= 74 && open; m++) open = ck.Manage(pc, Bar06(entry + 0.5, entry - 0.5, entry, 9 + m / 60, m % 60)).Reason == null && pc.Open;
			Check(open, S(side) + " GX: TimeStopMinutes 0 keeps the position open through 10:14 (no 40-minute port time stop)");
			string ir = ck.Manage(pc, Bar06(entry + 0.5, entry - 0.5, entry, 10, 15, _Ts06Rules.TimeStopDue(Et(10, 15), 1015))).Reason;
			Check(ir == "INVALIDATE" && _Ts06Rules.ExitLabel(ir, Et(10, 16), 1015) == "TIME", S(side) + " GX: GxInvalidate on the 10:15 bar -> INVALIDATE, logged TIME (" + ir + ")");
			// The port's 40-minute TimeStopMinutes would have exited at 10:16 from a 09:36 fill (documented difference, locked item 7).
			var port = Gx06(pts, 40);
			var pp40 = Open06(port, side, 2, entry, stop);
			string pr40 = null;
			for (int m = 37; m <= 80 && pr40 == null; m++) pr40 = port.Manage(pp40, Bar06(entry + 0.5, entry - 0.5, entry, 9 + m / 60, m % 60)).Reason;
			Check(pr40 != null && pr40 != "INVALIDATE", S(side) + " GX: the port's 40-minute TimeStopMinutes is a fill-relative exit (" + pr40 + "), not the 10:15 clock exit");
			// Same-bar precedence: a stop hit beats Invalidate on the same bar.
			var pr = Gx06(pts);
			var pq = Open06(pr, side, 2, entry, stop);
			string prr = pr.Manage(pq, Bar06(side > 0 ? entry : stop + 1, side > 0 ? stop - 1 : entry, side > 0 ? stop - 0.5 : stop + 0.5, 10, 15, true)).Reason;
			Check(prr != null && prr.Contains("STOP"), S(side) + " GX precedence: the stop before INVALIDATE on the same bar (" + prr + ")");
			// Flat by 15:55 ET safety net when the time stop is moved later (TimeStopHHMM up to 15:29).
			var fb = Gx06(pts);
			var pf = Open06(fb, side, 2, entry, stop);
			Check(fb.Manage(pf, Bar06(entry + 0.5, entry - 0.5, entry, 15, 30)).Reason == null, S(side) + " GX: still open at 15:30 ET without Invalidate");
			string why = fb.Manage(pf, Bar06(entry + 0.5, entry - 0.5, entry, 15, 55)).Reason;
			Check(why == "FLATBY", S(side) + " GX: flat by 15:55 ET (" + why + ")");
		}
	}
}
