using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way AV-11's configureGx does: EntryProvided, SingleTarget, FinalTargetUnit Points = |target - planned entry|
// (target VAH + 1.0 W, short VAL - 1.0 W), no BE, no trail, flat by 15:55 ET, and the failed-break exit through Invalidate (INVALIDATE -> FAILED-BREAK).
static partial class Program
{
	static ExitSession Gx11(double targetPoints)
	{
		var e = new ExitSession();
		ExitConfig c = e.Config;
		c.Embedded = true;
		c.InitialStop = EInitialStop.EntryProvided;
		c.TargetMode = ETargetMode.SingleTarget; c.T1Value = 0;
		c.FinalTargetUnit = ETriggerUnit.Points; c.FinalTargetValue = targetPoints;
		c.BreakEven = EBreakEven.Off; c.TrailMode = ETrailMode.None;
		c.SessionExit = ESessionExit.FlatBy; c.FlatByHHMM = 1555; c.MaxHoldDays = 0;
		c.TimeStopBars = 0; c.TimeStopMinutes = 0; c.NewsExitMinutes = 0;
		e.Start(new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 14, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
		return e;
	}

	static ExitBar Bar11(double high, double low, double close, int hh = 10, int mm = 30, bool invalidate = false)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = new DateTime(2024, 6, 3, hh, mm, 0), MinutesToNews = double.NaN, TrailLow = double.NaN, TrailHigh = double.NaN, Invalidate = invalidate };
	}

	static ExitPosition Open11(ExitSession e, int side, int q, double entry, double stop)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, side > 0 ? "AV11LE" : "AV11SE", new DateTime(2024, 6, 3, 10, 21, 0), 0);
		return p;
	}

	static void Gx()
	{
		foreach (int side in new[] { +1, -1 })
		{
			// Composite VAH 5000 / VAL 4990 (W 10); planned entry 1 tick beyond the HL bar; AvwapSigma stop AVWAP -/+ 1 sigma = 4999 / 4991 (7.25 points, wider than the floor).
			double vah = 5000, val = 4990, w = 10;
			double entry = _Av11Rules.Trigger(side, 5006, 4983.75, Tick);
			double structural = _Av11Rules.Stop(side, false, side > 0 ? 5002 : 4988, 3, 1.0, vah, val, w, 0.25);
			double stop = _Av11Rules.Widen(side, entry, structural, 14 * Tick);
			double target = _Av11Rules.Target(side, vah, val, w, 1.0), pts = Math.Abs(target - entry);
			Check(Near(entry, side > 0 ? 5006.25 : 4983.5) && Near(stop, side > 0 ? 4999 : 4991) && Near(target, side > 0 ? 5010 : 4980), S(side) + " plan: entry " + entry + ", stop " + stop + ", target " + target);
			var e = Gx11(pts);
			var p = Open11(e, side, 2, entry, stop);
			Check(Near(p.FinalLevel, target), S(side) + " GX target: SingleTarget at the planned entry -/+ |target - entry| = VAH + 1.0 W (short VAL - 1.0 W) (" + p.FinalLevel + ")");
			Check(p.T1Qty == 0 && double.IsNaN(p.T1Level), S(side) + " GX target: no T1 / partial (whole position, locked item 5)");
			Check(Near(p.Stop, stop), S(side) + " GX stop: the EntryProvided stop " + stop);
			// The cost floor: a VahMinusW stop closer than 14 ticks arrives widened.
			double vahStop = _Av11Rules.Stop(side, true, 0, 0, 1.0, side > 0 ? 5006 : vah, side > 0 ? val : 4983, w, 0.25);
			double widened = _Av11Rules.Widen(side, entry, vahStop, 14 * Tick);
			var wv = Gx11(pts);
			var pw = Open11(wv, side, 1, entry, widened);
			Check(Near(vahStop, side > 0 ? 5003.5 : 4985.5) && Near(pw.Stop, entry - side * 3.5), S(side) + " GX floor: the VahMinusW stop " + vahStop + " widens to 14 ticks (" + pw.Stop + ")");
			// No break-even / trail.
			var n = Gx11(pts);
			var pn = Open11(n, side, 2, entry, stop);
			n.Manage(pn, Bar11(side > 0 ? entry + 3 : entry + 0.5, side > 0 ? entry - 0.5 : entry - 3, side > 0 ? entry + 2.5 : entry - 2.5));
			Check(Near(pn.Stop, stop) && pn.Open, S(side) + " GX: no break-even or trail after a run toward the target (stop " + pn.Stop + ")");
			// The target fills.
			var t = Gx11(pts);
			var pt = Open11(t, side, 2, entry, stop);
			string tw = t.Manage(pt, Bar11(side > 0 ? target + 0.5 : entry + 0.5, side > 0 ? entry - 0.5 : target - 0.5, target)).Reason;
			Check(tw == "TARGET" && !pt.Open, S(side) + " GX: the target closes the whole position (" + tw + ")");
			// The stop.
			var st = Gx11(pts);
			var ps = Open11(st, side, 2, entry, stop);
			string sw = st.Manage(ps, Bar11(side > 0 ? entry + 0.5 : stop + 0.5, side > 0 ? stop - 0.5 : entry - 0.5, side > 0 ? stop - 0.25 : stop + 0.25)).Reason;
			Check(sw != null && sw.Contains("STOP") && !ps.Open, S(side) + " GX: a run through the stop closes the position (" + sw + ")");
			// The failed-break exit: the host sets Invalidate on a 5-minute close back inside VAH - delta; GX exits INVALIDATE, logged FAILED-BREAK.
			var iv = Gx11(pts);
			var pi = Open11(iv, side, 2, entry, stop);
			Check(iv.Manage(pi, Bar11(entry + 0.5, entry - 0.5, entry, 10, 30, false)).Reason == null && pi.Open, S(side) + " GX: still open without Invalidate");
			string ir = iv.Manage(pi, Bar11(side > 0 ? 5000 : 4990.5, side > 0 ? 4999.5 : 4990, side > 0 ? 4999.25 : 4990.75, 10, 35, true)).Reason;
			Check(ir == "INVALIDATE" && _Av11Rules.ExitLabel(ir) == "FAILED-BREAK" && _Av11Rules.Failed(side, side > 0 ? 4999.25 : 4990.75, vah, val, 0.5), S(side) + " GX: the failed-break close sets Invalidate -> INVALIDATE -> FAILED-BREAK (" + ir + ")");
			// Same-bar precedence: a stop hit beats Invalidate on the same bar.
			var pr = Gx11(pts);
			var pp = Open11(pr, side, 2, entry, stop);
			string prr = pr.Manage(pp, Bar11(side > 0 ? entry : stop + 1, side > 0 ? stop - 1 : entry, side > 0 ? stop - 0.5 : stop + 0.5, 10, 35, true)).Reason;
			Check(prr != null && prr.Contains("STOP"), S(side) + " GX precedence: the stop before INVALIDATE on the same bar (" + prr + ")");
			// Flat by 15:55 ET.
			var fb = Gx11(pts);
			var pf = Open11(fb, side, 2, entry, stop);
			Check(fb.Manage(pf, Bar11(entry + 0.5, entry - 0.5, entry, 15, 30)).Reason == null, S(side) + " GX: still open at 15:30 ET");
			string why = fb.Manage(pf, Bar11(entry + 0.5, entry - 0.5, entry, 15, 55)).Reason;
			Check(why == "FLATBY", S(side) + " GX: flat by 15:55 ET (" + why + ")");
		}
	}
}
