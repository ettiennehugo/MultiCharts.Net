using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way VW-03's configureGx does: BandTarget = SingleTarget in Points (|VWAP +/- 3 sigma - planned entry|),
// Trail = no target and no GX trail, the 5-minute close exit through Invalidate (GxInvalidate, N3); BreakEven Off, flat by 15:55 ET, TimeStopBars /
// TimeStopMinutes / MaxHoldDays 0, ExitAtT1.
static partial class Program
{
	static ExitSession Gx03(bool trail, double targetPoints, int newsExit = 0)
	{
		var e = new ExitSession();
		ExitConfig c = e.Config;
		c.Embedded = true;
		c.InitialStop = EInitialStop.EntryProvided;
		c.BreakEven = EBreakEven.Off;
		c.FinalTargetUnit = ETriggerUnit.Points;
		c.TrailMode = ETrailMode.None;
		if (trail) { c.TargetMode = ETargetMode.None; c.T1Value = 0; c.FinalTargetValue = 0; }
		else { c.TargetMode = ETargetMode.SingleTarget; c.T1Value = 0; c.FinalTargetValue = targetPoints; }
		c.SessionExit = ESessionExit.FlatBy; c.FlatByHHMM = 1555; c.MaxHoldDays = 0;
		c.TimeStopBars = 0; c.TimeStopMinutes = 0; c.NewsExitMinutes = newsExit; c.SingleLotMode = ESingleLotMode.ExitAtT1;
		e.Start(new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 14, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
		return e;
	}

	static ExitBar Bar03(double high, double low, double close, int hh = 10, int mm = 40, bool invalidate = false, double minutesToNews = double.NaN)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = new DateTime(2024, 6, 4, hh, mm, 0), MinutesToNews = minutesToNews,
			TrailLow = double.NegativeInfinity, TrailHigh = double.PositiveInfinity, Invalidate = invalidate };
	}

	static ExitPosition Open03(ExitSession e, int side, int q, double entry, double stop)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, side > 0 ? "VW03LE" : "VW03SE", new DateTime(2024, 6, 4, 10, 36, 0), 0);
		return p;
	}

	static void Gx()
	{
		foreach (int side in new[] { +1, -1 })
		{
			// Signal sample: VWAP 5000, sigma 2 -> long close 5005 (2.5 sigma), stop 5002 widened to 14 ticks (5001.5), target 5006.
			// Short mirror: close 4995, stop 4998 widened to 4998.5, target 4994.
			double vwap = 5000, sigma = 2, entry = 5000 + side * 5.0;
			double structural = _Vw03Rules.BandLevel(side, vwap, sigma, 1.0);
			double stop = _Vw03Rules.Widen(side, entry, structural, 14 * Tick);
			double target = _Vw03Rules.BandLevel(side, vwap, sigma, 3.0), pts = Math.Abs(target - entry);
			Check(Near(stop, side > 0 ? 5001.5 : 4998.5) && Near(pts, 1.0), S(side) + " plan: entry " + entry + ", widened stop " + stop + ", target points " + pts);
			var e = Gx03(false, pts);
			var p = Open03(e, side, 2, entry, stop);
			Check(Near(p.FinalLevel, target), S(side) + " GX BandTarget: SingleTarget at the planned entry -/+ |target - entry| = VWAP +/- 3 sigma (" + p.FinalLevel + ")");
			Check(p.T1Qty == 0 && double.IsNaN(p.T1Level), S(side) + " GX BandTarget: no T1 / partial (LT1 / ST1 unused)");
			Check(Near(p.Stop, stop), S(side) + " GX stop: the EntryProvided +/- 1 sigma stop widened to the floor (" + p.Stop + ")");
			var t = Gx03(false, pts);
			var pt = Open03(t, side, 2, entry, stop);
			string tw = t.Manage(pt, Bar03(side > 0 ? target + 0.5 : entry + 0.25, side > 0 ? entry - 0.25 : target - 0.5, target)).Reason;
			Check(tw == "TARGET" && !pt.Open, S(side) + " GX BandTarget: the frozen 3-sigma target closes the whole position (" + tw + ")");
			var st = Gx03(false, pts);
			var ps = Open03(st, side, 2, entry, stop);
			string sw = st.Manage(ps, Bar03(side > 0 ? entry + 0.25 : stop + 0.5, side > 0 ? stop - 0.5 : entry - 0.25, side > 0 ? stop - 0.25 : stop + 0.25)).Reason;
			Check(sw != null && sw.Contains("STOP") && !ps.Open, S(side) + " GX: a run through the 1-sigma stop closes the position (" + sw + ")");
			// No break-even after a run toward the target.
			var n = Gx03(false, 8);
			var pn = Open03(n, side, 2, entry, stop);
			n.Manage(pn, Bar03(side > 0 ? entry + 6 : entry + 0.25, side > 0 ? entry - 0.25 : entry - 6, side > 0 ? entry + 5.5 : entry - 5.5));
			Check(Near(pn.Stop, stop) && pn.Open, S(side) + " GX: no break-even and no trail after a 1.5 R run (stop " + pn.Stop + ")");
			// Trail cell: no target; the stop stays; Invalidate (GxInvalidate set by the TRAIL-1S check) exits at market with reason INVALIDATE.
			var tr = Gx03(true, 0);
			var ptr = Open03(tr, side, 2, entry, stop);
			Check(!tr.FinalOn || double.IsNaN(ptr.FinalLevel) || ptr.FinalLevel == 0, S(side) + " GX Trail: no final target");
			string r1 = tr.Manage(ptr, Bar03(side > 0 ? entry + 8 : entry + 0.25, side > 0 ? entry - 0.25 : entry - 8, side > 0 ? entry + 7 : entry - 7)).Reason;
			Check(r1 == null && ptr.Open && Near(ptr.Stop, stop), S(side) + " GX Trail: a run far past VWAP +/- 3 sigma does not exit and does not move the stop");
			string r2 = tr.Manage(ptr, Bar03(side > 0 ? entry + 7 : entry + 1, side > 0 ? entry - 1 : entry - 7, side > 0 ? entry + 1 : entry - 1, 10, 45, true)).Reason;
			Check(r2 == "INVALIDATE" && !ptr.Open, S(side) + " GX Trail: Invalidate (the 5-minute close back inside the live 1-sigma band) exits with GX reason INVALIDATE (" + r2 + ")");
			var tri = Gx03(true, 0);
			var ptri = Open03(tri, side, 1, entry, stop);
			string ri = tri.Manage(ptri, Bar03(side > 0 ? entry + 0.5 : stop + 0.25, side > 0 ? stop - 0.5 : entry - 0.5, side > 0 ? stop - 0.25 : stop + 0.25, 10, 45, false)).Reason;
			Check(ri != null && ri.Contains("STOP") && !ptri.Open, S(side) + " GX Trail: the initial 1-sigma stop stays underneath (" + ri + ")");
			// Flat by 15:55 ET; no time stop before it.
			var fb = Gx03(false, 8);
			var pf = Open03(fb, side, 2, entry, stop);
			Check(fb.Manage(pf, Bar03(entry + 0.25, entry - 0.25, entry, 15, 30)).Reason == null, S(side) + " GX: still open at 15:30 ET (TimeStopBars / TimeStopMinutes 0)");
			string why = fb.Manage(pf, Bar03(entry + 0.25, entry - 0.25, entry, 15, 55)).Reason;
			Check(why == "FLATBY", S(side) + " GX: flat by 15:55 ET (" + why + ")");
			// NewsExitMinutes: GX exits before a tier-1 release when set (GxMinutesToNews = minutesToNews()).
			var nw = Gx03(false, 8, 5);
			var pnw = Open03(nw, side, 1, entry, stop);
			string nr = nw.Manage(pnw, Bar03(entry + 0.25, entry - 0.25, entry, 13, 56, false, 4)).Reason;
			Check(nr != null && !pnw.Open, S(side) + " GX: NewsExitMinutes 5 exits 4 minutes before a tier-1 release (" + nr + ")");
			var nw0 = Gx03(false, 8, 0);
			var pnw0 = Open03(nw0, side, 1, entry, stop);
			Check(nw0.Manage(pnw0, Bar03(entry + 0.25, entry - 0.25, entry, 13, 56, false, double.NaN)).Reason == null && pnw0.Open, S(side) + " GX: NewsExitMinutes 0 (default, minutesToNews NaN) keeps the trade");
		}
	}
}
