using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way VW-06's configureGx does: SingleTarget in Points (|developing POC - planned entry|), no trail,
// BreakEven Off, flat by 15:55 ET, TimeStopBars / TimeStopMinutes / MaxHoldDays 0, ExitAtT1, EntryProvided stop (VWAP -/+ 1.5 sigma, floored).
static partial class Program
{
	static ExitSession Gx06(double targetPoints)
	{
		var e = new ExitSession();
		ExitConfig c = e.Config;
		c.Embedded = true;
		c.InitialStop = EInitialStop.EntryProvided;
		c.BreakEven = EBreakEven.Off;
		c.TargetMode = ETargetMode.SingleTarget; c.T1Value = 0;
		c.FinalTargetUnit = ETriggerUnit.Points; c.FinalTargetValue = targetPoints;
		c.TrailMode = ETrailMode.None;
		c.SessionExit = ESessionExit.FlatBy; c.FlatByHHMM = 1555; c.MaxHoldDays = 0;
		c.TimeStopBars = 0; c.TimeStopMinutes = 0; c.NewsExitMinutes = 0; c.SingleLotMode = ESingleLotMode.ExitAtT1;
		e.Start(new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 14, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
		return e;
	}

	static ExitBar Bar06(double high, double low, double close, int hh = 11, int mm = 20)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = new DateTime(2024, 6, 4, hh, mm, 0), MinutesToNews = double.NaN, TrailLow = double.NegativeInfinity, TrailHigh = double.PositiveInfinity, Invalidate = false };
	}

	static ExitPosition Open06(ExitSession e, int side, int q, double entry, double stop)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, side > 0 ? "VW06LE" : "VW06SE", new DateTime(2024, 6, 4, 11, 6, 0), 0);
		return p;
	}

	static void Gx()
	{
		foreach (int side in new[] { +1, -1 })
		{
			// Long: VWAP 5000, sigma 4, dev POC 5004, confirming bar 4998-4999.5 -> entry 4999.75, stop 4994, target 5004 (4.25 points).
			// Short: dev POC 4996, confirming bar 5000.5-5002 -> entry 5000.25, stop 5006, target 4996 (4.25 points).
			double entry = _Vw06Rules.Trigger(side, 4999.5, 5000.5, Tick);
			double structural = _Vw06Rules.SigmaStop(side, 5000, 4, 1.5);
			double stop = _Vw06Rules.Widen(side, entry, structural, 14 * Tick);
			double target = side > 0 ? 5004 : 4996, pts = Math.Abs(target - entry);
			Check(Near(entry, side > 0 ? 4999.75 : 5000.25) && Near(stop, side > 0 ? 4994 : 5006) && Near(pts, 4.25), S(side) + " plan: entry " + entry + ", stop " + stop + ", target points " + pts);
			var e = Gx06(pts);
			var p = Open06(e, side, 2, entry, stop);
			Check(Near(p.FinalLevel, target), S(side) + " GX SingleTarget at the planned entry -/+ |dev POC - entry| = the developing POC (" + p.FinalLevel + ")");
			Check(p.T1Qty == 0 && double.IsNaN(p.T1Level), S(side) + " GX: no T1 / partial (LT1 / ST1 unused)");
			Check(Near(p.Stop, stop), S(side) + " GX stop: the EntryProvided sigma stop (" + p.Stop + ")");
			// No break-even and no trail after a run toward the target.
			var n = Gx06(pts);
			var pn = Open06(n, side, 2, entry, stop);
			n.Manage(pn, Bar06(side > 0 ? entry + 3.5 : entry + 0.5, side > 0 ? entry - 0.5 : entry - 3.5, side > 0 ? entry + 3 : entry - 3));
			Check(Near(pn.Stop, stop) && pn.Open, S(side) + " GX: no break-even and no trail (stop " + pn.Stop + ")");
			// The target fills the whole position.
			var t = Gx06(pts);
			var pt = Open06(t, side, 2, entry, stop);
			string tw = t.Manage(pt, Bar06(side > 0 ? target + 0.5 : entry + 0.5, side > 0 ? entry - 0.5 : target - 0.5, target)).Reason;
			Check(tw == "TARGET" && !pt.Open, S(side) + " GX: the developing POC target closes the whole position (" + tw + ")");
			// The stop.
			var st = Gx06(pts);
			var ps = Open06(st, side, 2, entry, stop);
			string sw = st.Manage(ps, Bar06(side > 0 ? entry + 0.5 : stop + 0.5, side > 0 ? stop - 0.5 : entry - 0.5, side > 0 ? stop - 0.25 : stop + 0.25)).Reason;
			Check(sw != null && sw.Contains("STOP") && !ps.Open, S(side) + " GX: a run through the sigma stop closes the position (" + sw + ")");
			// Fill-and-stop on the fill bar (the host sees armed && !GxArmed while flat).
			var fs = Gx06(pts);
			var pfs = Open06(fs, side, 1, entry, stop);
			string fsr = fs.Manage(pfs, Bar06(side > 0 ? entry + 0.25 : stop + 1, side > 0 ? stop - 1 : entry - 0.25, side > 0 ? stop - 0.5 : stop + 0.5, 11, 6)).Reason;
			Check(fsr != null && fsr.Contains("STOP") && !pfs.Open, S(side) + " GX: a fill bar that runs through the stop exits on that bar (" + fsr + ")");
			// A floor-widened stop (a tight structural stop) is honoured by GX.
			double tight = _Vw06Rules.Widen(side, entry, entry - side * 1.0, 14 * Tick);
			var fw = Gx06(pts);
			var pfw = Open06(fw, side, 1, entry, tight);
			Check(Near(tight, entry - side * 3.5) && Near(pfw.Stop, tight), S(side) + " GX: the cost-floor widened stop (" + pfw.Stop + ")");
			// Flat by 15:55 ET; no time stop before it.
			var fb = Gx06(pts);
			var pf = Open06(fb, side, 2, entry, stop);
			Check(fb.Manage(pf, Bar06(entry + 0.5, entry - 0.5, entry, 15, 30)).Reason == null, S(side) + " GX: still open at 15:30 ET (TimeStopBars / TimeStopMinutes 0)");
			string why = fb.Manage(pf, Bar06(entry + 0.5, entry - 0.5, entry, 15, 55)).Reason;
			Check(why == "FLATBY", S(side) + " GX: flat by 15:55 ET (" + why + ")");
		}
	}
}
