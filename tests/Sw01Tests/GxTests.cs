using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way SW-01's configureGx does: EntryProvided stop (edge -/+ 0.25 W widened to the floor), SingleTarget in
// Points (|edge +/- 1.0 W - planned entry|), BreakEven Off, no trail, HoldOvernight with MaxHoldDays 15, TimeStopBars / TimeStopMinutes 0, ExitAtT1.
// Off-MC the flat-by clock is 15:55 ET (FlatByHHMM -1 resolves to it on MultiCharts).
static partial class Program
{
	static ExitSession Gx01(double targetPoints, int maxHold = 15)
	{
		var e = new ExitSession();
		ExitConfig c = e.Config;
		c.Embedded = true;
		c.InitialStop = EInitialStop.EntryProvided;
		c.TargetMode = ETargetMode.SingleTarget; c.T1Value = 0;
		c.FinalTargetUnit = ETriggerUnit.Points; c.FinalTargetValue = targetPoints;
		c.BreakEven = EBreakEven.Off;
		c.TrailMode = ETrailMode.None;
		c.SessionExit = ESessionExit.HoldOvernight; c.FlatByHHMM = 1555; c.MaxHoldDays = maxHold;
		c.TimeStopBars = 0; c.TimeStopMinutes = 0; c.NewsExitMinutes = 0; c.SingleLotMode = ESingleLotMode.ExitAtT1;
		e.Start(new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 14, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
		return e;
	}

	static ExitBar Bar01(double high, double low, double close, DateTime et)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = et, MinutesToNews = double.NaN, TrailLow = double.NegativeInfinity, TrailHigh = double.PositiveInfinity, Invalidate = false };
	}

	static ExitPosition Open01(ExitSession e, int side, int q, double entry, double stop, DateTime fill)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, side > 0 ? "SW01LE" : "SW01SE", fill, 0);
		return p;
	}

	static void Gx()
	{
		DateTime fill = new DateTime(2024, 6, 3, 10, 11, 0);   // Monday
		foreach (int side in new[] { +1, -1 })
		{
			// Composite [5000, 5010], W 10. Long: HL bar 5012-5016 -> entry 5016.25, stop 5007.5, target 5020. Short: LH bar 4994-4998 -> entry 4993.75, stop 5002.5, target 4990.
			double eVah = 5010, eVal = 5000, w = 10;
			double entry = _Sw01Rules.Trigger(side, 5016, 4994, Tick);
			double structural = _Sw01Rules.StructuralStop(side, eVah, eVal, w, 0.25, Tick);
			double stop = _Sw01Rules.Widen(side, entry, structural, 14 * Tick);
			double target = _Sw01Rules.TargetPrice(side, eVah, eVal, w, 1.0, Tick), pts = Math.Abs(target - entry);
			Check(Near(entry, side > 0 ? 5016.25 : 4993.75) && Near(stop, side > 0 ? 5007.5 : 5002.5) && Near(pts, 3.75), S(side) + " plan: entry " + entry + ", stop " + stop + " (wider than the 14-tick floor, unchanged), target points " + pts);
			var e = Gx01(pts);
			var p = Open01(e, side, 2, entry, stop, fill);
			Check(Near(p.FinalLevel, target), S(side) + " GX SingleTarget at the planned entry -/+ |target - entry| = edge +/- 1.0 W (" + p.FinalLevel + ")");
			Check(p.T1Qty == 0 && double.IsNaN(p.T1Level), S(side) + " GX: no T1 / partial (LT1 / ST1 unused)");
			Check(Near(p.Stop, stop), S(side) + " GX stop: the EntryProvided edge stop (" + p.Stop + ")");
			// A floor wider than the structural stop widens it (no cost row = 0 leaves it).
			double tight = _Sw01Rules.Widen(side, entry, side > 0 ? entry - 1 : entry + 1, 14 * Tick);
			Check(Near(tight, side > 0 ? entry - 3.5 : entry + 3.5), S(side) + " the cost floor widens a 1-point stop to 14 ticks (" + tight + ")");
			// No break-even, no trail after a run toward the target.
			var n = Gx01(pts + 10);
			var pn = Open01(n, side, 2, entry, stop, fill);
			n.Manage(pn, Bar01(side > 0 ? entry + 8 : entry + 0.5, side > 0 ? entry - 0.5 : entry - 8, side > 0 ? entry + 7 : entry - 7, fill.AddMinutes(10)));
			Check(Near(pn.Stop, stop) && pn.Open, S(side) + " GX: no break-even and no trail (stop " + pn.Stop + ")");
			// Target and stop.
			var t = Gx01(pts);
			var pt = Open01(t, side, 2, entry, stop, fill);
			string tw = t.Manage(pt, Bar01(side > 0 ? target + 0.5 : entry + 0.5, side > 0 ? entry - 0.5 : target - 0.5, target, fill.AddMinutes(5))).Reason;
			Check(tw == "TARGET" && !pt.Open, S(side) + " GX: the 1.0 W target closes the whole position (" + tw + ")");
			var st = Gx01(pts);
			var ps = Open01(st, side, 2, entry, stop, fill);
			string sw = st.Manage(ps, Bar01(side > 0 ? entry + 0.5 : stop + 0.5, side > 0 ? stop - 0.5 : entry - 0.5, side > 0 ? stop - 0.25 : stop + 0.25, fill.AddMinutes(5))).Reason;
			Check(sw != null && sw.Contains("STOP") && !ps.Open, S(side) + " GX: a close back inside through the 0.25 W stop exits (" + sw + ")");
			// Fill-and-stop on the fill bar (the host sees armed && !GxArmed while flat and ends the break).
			var fs = Gx01(pts);
			var pfs = Open01(fs, side, 1, entry, stop, fill);
			string fsr = fs.Manage(pfs, Bar01(side > 0 ? entry + 0.25 : stop + 1, side > 0 ? stop - 1 : entry - 0.25, side > 0 ? stop - 0.5 : stop + 0.5, fill)).Reason;
			Check(fsr != null && fsr.Contains("STOP") && !pfs.Open, S(side) + " GX: a fill bar that runs through the stop exits on that bar (" + fsr + ")");
			// HoldOvernight: no flat-by at 15:55 ET on the entry day; MaxHoldDays 15 exits at the 15th trading session's cutoff (2024-06-24, weekdays only off-MC).
			var h = Gx01(pts + 50);
			var ph = Open01(h, side, 2, entry, stop, fill);
			Check(h.Manage(ph, Bar01(entry + 0.5, entry - 0.5, entry, new DateTime(2024, 6, 3, 15, 55, 0))).Reason == null && ph.Open, S(side) + " GX HoldOvernight: still open at the entry day's 15:55 ET");
			Check(h.Manage(ph, Bar01(entry + 0.5, entry - 0.5, entry, new DateTime(2024, 6, 4, 3, 0, 0))).Reason == null && ph.Open, S(side) + " GX HoldOvernight: held through the Globex night");
			Check(h.Manage(ph, Bar01(entry + 0.5, entry - 0.5, entry, new DateTime(2024, 6, 21, 15, 55, 0))).Reason == null && ph.Open, S(side) + " GX MaxHoldDays 15: still open at session 14's cutoff (2024-06-21)");
			string hr = h.Manage(ph, Bar01(entry + 0.5, entry - 0.5, entry, new DateTime(2024, 6, 24, 15, 55, 0))).Reason;
			Check(hr == "TIME" && !ph.Open, S(side) + " GX MaxHoldDays 15: exits at the 15th trading session's cutoff (" + hr + ")");
		}
	}
}
