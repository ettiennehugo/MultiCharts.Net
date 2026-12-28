using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way PS-20's configureGx does: ZoneTarget = SingleTarget in Points (|rthHigh + TargetZone x zone height -
// planned entry|), Trail = no target + BarExtreme from Immediately on the EX-05 level, BreakEven Off, flat by 15:55 ET, TimeStopBars / TimeStopMinutes /
// MaxHoldDays 0, ExitAtT1.
static partial class Program
{
	static ExitSession Gx20(bool trail, double targetPoints)
	{
		var e = new ExitSession();
		ExitConfig c = e.Config;
		c.Embedded = true;
		c.InitialStop = EInitialStop.EntryProvided;
		c.BreakEven = EBreakEven.Off;
		c.FinalTargetUnit = ETriggerUnit.Points;
		if (trail) { c.TargetMode = ETargetMode.None; c.T1Value = 0; c.FinalTargetValue = 0; c.TrailMode = ETrailMode.BarExtreme; c.TrailStart = ETrailStart.Immediately; }
		else { c.TargetMode = ETargetMode.SingleTarget; c.T1Value = 0; c.FinalTargetValue = targetPoints; c.TrailMode = ETrailMode.None; }
		c.SessionExit = ESessionExit.FlatBy; c.FlatByHHMM = 1555; c.MaxHoldDays = 0;
		c.TimeStopBars = 0; c.TimeStopMinutes = 0; c.NewsExitMinutes = 0; c.SingleLotMode = ESingleLotMode.ExitAtT1;
		e.Start(new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 14, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
		return e;
	}

	static ExitBar Bar20(double high, double low, double close, int hh = 10, int mm = 30, double trailLow = double.NegativeInfinity, double trailHigh = double.PositiveInfinity)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = new DateTime(2024, 6, 4, hh, mm, 0), MinutesToNews = double.NaN, TrailLow = trailLow, TrailHigh = trailHigh, Invalidate = false };
	}

	static ExitPosition Open20(ExitSession e, int side, int q, double entry, double stop)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, side > 0 ? "PS20LE" : "PS20SE", new DateTime(2024, 6, 4, 10, 21, 0), 0);
		return p;
	}

	static void Gx()
	{
		foreach (int side in new[] { +1, -1 })
		{
			// Long: zone 5000-5002, HL bar 5001.5-5003.5 -> entry 5003.75, zone stop 4999.75 (deeper than the 14-tick floor 5000.25), rthHigh 5015 -> target 5016.
			// Short: zone 5018-5020, LH bar 5016.5-5018.5 -> entry 5016.25, zone stop 5020.25, rthLow 5003 -> target 5002.
			double entry = _Ps20Rules.Trigger(side, 5003.5, 5016.5, Tick);
			double structural = _Ps20Rules.ZoneStop(side, side > 0 ? 5000 : 5018, side > 0 ? 5002 : 5020, Tick);
			double stop = _Ps20Rules.Widen(side, entry, structural, 14 * Tick);
			double target = _Ps20Rules.Target(side, side > 0 ? 5015 : 5003, 2, 0.5), pts = Math.Abs(target - entry);
			Check(Near(entry, side > 0 ? 5003.75 : 5016.25) && Near(stop, side > 0 ? 4999.75 : 5020.25) && Near(pts, side > 0 ? 12.25 : 14.25), S(side) + " plan: entry " + entry + ", stop " + stop + ", target points " + pts);
			var e = Gx20(false, pts);
			var p = Open20(e, side, 2, entry, stop);
			Check(Near(p.FinalLevel, target), S(side) + " GX ZoneTarget: SingleTarget at the planned entry -/+ |target - entry| = session extreme -/+ 0.5 x zone height (" + p.FinalLevel + ")");
			Check(p.T1Qty == 0 && double.IsNaN(p.T1Level), S(side) + " GX ZoneTarget: no T1 / partial (LT1 / ST1 unused)");
			Check(Near(p.Stop, stop), S(side) + " GX stop: the EntryProvided zone stop (" + p.Stop + ")");
			var n = Gx20(false, pts);
			var pn = Open20(n, side, 2, entry, stop);
			n.Manage(pn, Bar20(side > 0 ? entry + 10 : entry + 0.5, side > 0 ? entry - 0.5 : entry - 10, side > 0 ? entry + 9 : entry - 9, 10, 30, side > 0 ? entry + 5 : double.NegativeInfinity, side < 0 ? entry - 5 : double.PositiveInfinity));
			Check(Near(pn.Stop, stop) && pn.Open, S(side) + " GX ZoneTarget: no break-even and no trail (stop " + pn.Stop + ")");
			var t = Gx20(false, pts);
			var pt = Open20(t, side, 2, entry, stop);
			string tw = t.Manage(pt, Bar20(side > 0 ? target + 0.5 : entry + 0.5, side > 0 ? entry - 0.5 : target - 0.5, target)).Reason;
			Check(tw == "TARGET" && !pt.Open, S(side) + " GX ZoneTarget: the target closes the whole position (" + tw + ")");
			var st = Gx20(false, pts);
			var ps = Open20(st, side, 2, entry, stop);
			string sw = st.Manage(ps, Bar20(side > 0 ? entry + 0.5 : stop + 0.5, side > 0 ? stop - 0.5 : entry - 0.5, side > 0 ? stop - 0.25 : stop + 0.25)).Reason;
			Check(sw != null && sw.Contains("STOP") && !ps.Open, S(side) + " GX: a run through the zone stop closes the position (" + sw + ")");
			var fs = Gx20(false, pts);
			var pfs = Open20(fs, side, 1, entry, stop);
			string fsr = fs.Manage(pfs, Bar20(side > 0 ? entry + 0.25 : stop + 1, side > 0 ? stop - 1 : entry - 0.25, side > 0 ? stop - 0.5 : stop + 0.5, 10, 21)).Reason;
			Check(fsr != null && fsr.Contains("STOP") && !pfs.Open, S(side) + " GX: a fill bar that runs through the stop exits on that bar (the host sees armed && !GxArmed) (" + fsr + ")");
			// Trail (EX-05).
			var tr = Gx20(true, 0);
			var ptr = Open20(tr, side, 2, entry, stop);
			Check(!tr.FinalOn || double.IsNaN(ptr.FinalLevel) || ptr.FinalLevel == 0, S(side) + " GX Trail: no final target");
			tr.Manage(ptr, Bar20(side > 0 ? entry + 6 : entry + 0.5, side > 0 ? entry - 0.5 : entry - 6, side > 0 ? entry + 5 : entry - 5, 10, 25));
			Check(Near(ptr.Stop, stop) && ptr.Open, S(side) + " GX Trail: -/+ infinity keeps the stop; no break-even after a 1 R run (" + ptr.Stop + ")");
			double piv = side > 0 ? entry + 2 : entry - 2, tl, th;
			_Ps20Rules.Ex05Level(side, piv, out tl, out th);
			tr.Manage(ptr, Bar20(side > 0 ? entry + 7 : entry - 1, side > 0 ? entry + 1 : entry - 7, side > 0 ? entry + 6 : entry - 6, 10, 30, tl, th));
			Check(Near(ptr.Stop, piv - side * Tick) && ptr.Open, S(side) + " GX Trail: EX-05 stop one tick past the raw pivot (" + ptr.Stop + ")");
			string trx = tr.Manage(ptr, Bar20(side > 0 ? entry + 3 : piv + 1, side > 0 ? piv - 1 : entry - 3, side > 0 ? piv - 0.5 : piv + 0.5, 10, 35, tl, th)).Reason;
			Check(trx != null && !ptr.Open, S(side) + " GX Trail: a run through the trailed stop exits (" + trx + ")");
			// Flat by 15:55 ET; no time stop before it.
			var fb = Gx20(false, pts);
			var pf = Open20(fb, side, 2, entry, stop);
			Check(fb.Manage(pf, Bar20(entry + 0.5, entry - 0.5, entry, 15, 30)).Reason == null, S(side) + " GX: still open at 15:30 ET (TimeStopBars / TimeStopMinutes 0)");
			string why = fb.Manage(pf, Bar20(entry + 0.5, entry - 0.5, entry, 15, 55)).Reason;
			Check(why == "FLATBY", S(side) + " GX: flat by 15:55 ET (" + why + ")");
		}
	}
}
