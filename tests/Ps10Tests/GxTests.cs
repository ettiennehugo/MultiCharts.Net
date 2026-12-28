using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way PS-10's configureGx does: Target = SingleTarget in Points (|rthHigh + TargetIb x IB - planned entry|),
// Trail = no target + BarExtreme from Immediately on the EX-05 level, BreakEven Off, flat by 15:55 ET, TimeStopBars / TimeStopMinutes / MaxHoldDays 0, ExitAtT1.
static partial class Program
{
	static ExitSession Gx10(bool trail, double targetPoints)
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

	static ExitBar Bar10(double high, double low, double close, int hh = 11, int mm = 40, double trailLow = double.NegativeInfinity, double trailHigh = double.PositiveInfinity)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = new DateTime(2024, 6, 4, hh, mm, 0), MinutesToNews = double.NaN, TrailLow = trailLow, TrailHigh = trailHigh, Invalidate = false };
	}

	static ExitPosition Open10(ExitSession e, int side, int q, double entry, double stop)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, side > 0 ? "PS10LE" : "PS10SE", new DateTime(2024, 6, 4, 11, 31, 0), 0);
		return p;
	}

	static void Gx()
	{
		foreach (int side in new[] { +1, -1 })
		{
			// Long: HL 5020 at the developing VAH, confirming bar 5020-5024 -> entry 5024.25, structural stop 5019.75 (4.5 points, wider than the 3.5-point floor: kept).
			// rthHigh 5030, IB 20 -> target 5040. Short mirror: LH 4980, bar 4976-4980 -> entry 4975.75, stop 4980.25, rthLow 4970 -> target 4960.
			double pivot = side > 0 ? 5020 : 4980;
			double entry = _Ps10Rules.Trigger(side, 5024, 4976, Tick);
			double structural = _Ps10Rules.StructuralStop(side, side > 0 ? 5005 : 4980, side > 0 ? 5020 : 4995, pivot, 1, Tick);
			double stop = _Ps10Rules.Widen(side, entry, structural, 14 * Tick);
			double target = _Ps10Rules.Target(side, 5030, 4970, 20, 0.5), pts = Math.Abs(target - entry);
			Check(Near(entry, side > 0 ? 5024.25 : 4975.75) && Near(stop, side > 0 ? 5019.75 : 4980.25) && Near(pts, 15.75), S(side) + " plan: entry " + entry + ", stop " + stop + " (4.5 points, wider than the 3.5-point floor), target points " + pts);
			double tight = _Ps10Rules.Widen(side, entry, entry - side * 1.0, 14 * Tick);
			Check(Near(tight, entry - side * 3.5), S(side) + " plan: a 1-point structural stop is widened to the 14-tick floor (" + tight + ")");
			var e = Gx10(false, pts);
			var p = Open10(e, side, 2, entry, stop);
			Check(Near(p.FinalLevel, target), S(side) + " GX Target: SingleTarget at the planned entry -/+ |target - entry| = session extreme +/- 0.5 x IB (" + p.FinalLevel + ")");
			Check(p.T1Qty == 0 && double.IsNaN(p.T1Level), S(side) + " GX Target: no T1 / partial (LT1 / ST1 unused)");
			Check(Near(p.Stop, stop), S(side) + " GX stop: the EntryProvided structural stop (" + p.Stop + ")");
			var n = Gx10(false, pts);
			var pn = Open10(n, side, 2, entry, stop);
			n.Manage(pn, Bar10(side > 0 ? entry + 12 : entry + 0.5, side > 0 ? entry - 0.5 : entry - 12, side > 0 ? entry + 11 : entry - 11, 11, 40, side > 0 ? entry + 5 : double.NegativeInfinity, side < 0 ? entry - 5 : double.PositiveInfinity));
			Check(Near(pn.Stop, stop) && pn.Open, S(side) + " GX Target: no break-even and no trail (stop " + pn.Stop + ")");
			var t = Gx10(false, pts);
			var pt = Open10(t, side, 2, entry, stop);
			string tw = t.Manage(pt, Bar10(side > 0 ? target + 0.5 : entry + 0.5, side > 0 ? entry - 0.5 : target - 0.5, target)).Reason;
			Check(tw == "TARGET" && !pt.Open, S(side) + " GX Target: the session-extreme + IB target closes the whole position (" + tw + ")");
			var st = Gx10(false, pts);
			var ps = Open10(st, side, 2, entry, stop);
			string sw = st.Manage(ps, Bar10(side > 0 ? entry + 0.5 : stop + 0.5, side > 0 ? stop - 0.5 : entry - 0.5, side > 0 ? stop - 0.25 : stop + 0.25)).Reason;
			Check(sw != null && sw.Contains("STOP") && !ps.Open, S(side) + " GX: a run through the stop closes the position (" + sw + ")");
			var fs = Gx10(false, pts);
			var pfs = Open10(fs, side, 1, entry, stop);
			string fsr = fs.Manage(pfs, Bar10(side > 0 ? entry + 0.25 : stop + 1, side > 0 ? stop - 1 : entry - 0.25, side > 0 ? stop - 0.5 : stop + 0.5, 11, 31)).Reason;
			Check(fsr != null && fsr.Contains("STOP") && !pfs.Open, S(side) + " GX: a fill bar that runs through the stop exits on that bar (the host then sees armed && !GxArmed) (" + fsr + ")");
			// Trail variant (EX-05).
			var tr = Gx10(true, 0);
			var ptr = Open10(tr, side, 2, entry, stop);
			Check(!tr.FinalOn || double.IsNaN(ptr.FinalLevel) || ptr.FinalLevel == 0, S(side) + " GX Trail: no final target");
			tr.Manage(ptr, Bar10(side > 0 ? entry + 6 : entry + 0.5, side > 0 ? entry - 0.5 : entry - 6, side > 0 ? entry + 5 : entry - 5, 11, 35));
			Check(Near(ptr.Stop, stop) && ptr.Open, S(side) + " GX Trail: -/+ infinity (no pivot after the fill yet) keeps the stop; no break-even (" + ptr.Stop + ")");
			double piv = side > 0 ? entry + 2 : entry - 2, tl, th;
			_Ps10Rules.Ex05Level(side, piv, out tl, out th);
			tr.Manage(ptr, Bar10(side > 0 ? entry + 7 : entry - 1, side > 0 ? entry + 1 : entry - 7, side > 0 ? entry + 6 : entry - 6, 11, 45, tl, th));
			Check(Near(ptr.Stop, piv - side * Tick) && ptr.Open, S(side) + " GX Trail: EX-05 stop one tick past the raw pivot (" + ptr.Stop + ")");
			string trx = tr.Manage(ptr, Bar10(side > 0 ? entry + 3 : piv + 1, side > 0 ? piv - 1 : entry - 3, side > 0 ? piv - 0.5 : piv + 0.5, 11, 50, tl, th)).Reason;
			Check(trx != null && !ptr.Open, S(side) + " GX Trail: a run through the trailed stop exits (" + trx + ")");
			var fb = Gx10(false, pts);
			var pf = Open10(fb, side, 2, entry, stop);
			Check(fb.Manage(pf, Bar10(entry + 0.5, entry - 0.5, entry, 15, 30)).Reason == null, S(side) + " GX: still open at 15:30 ET (TimeStopBars / TimeStopMinutes 0)");
			string why = fb.Manage(pf, Bar10(entry + 0.5, entry - 0.5, entry, 15, 55)).Reason;
			Check(why == "FLATBY", S(side) + " GX: flat by 15:55 ET (" + why + ")");
		}
	}
}
