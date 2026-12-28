using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way PS-06's configureGx does: GapTarget = SingleTarget in Points (|open + TargetGap x gap - planned entry|),
// Trail = no target + BarExtreme from Immediately on the EX-05 level, BreakEven Off, flat by 15:55 ET, TimeStopBars / TimeStopMinutes / MaxHoldDays 0, ExitAtT1.
static partial class Program
{
	static ExitSession Gx06(bool trail, double targetPoints)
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

	static ExitBar Bar06(double high, double low, double close, int hh = 10, int mm = 20, double trailLow = double.NegativeInfinity, double trailHigh = double.PositiveInfinity)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = new DateTime(2024, 6, 4, hh, mm, 0), MinutesToNews = double.NaN, TrailLow = trailLow, TrailHigh = trailHigh, Invalidate = false };
	}

	static ExitPosition Open06(ExitSession e, int side, int q, double entry, double stop)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, side > 0 ? "PS06LE" : "PS06SE", new DateTime(2024, 6, 4, 10, 11, 0), 0);
		return p;
	}

	static void Gx()
	{
		foreach (int side in new[] { +1, -1 })
		{
			// Long base day: open 5012, gap 14, HL 5006, confirming bar 5006.5-5008 -> entry 5008.25, stop 5005.75 widened to 5004.75, target 5026.
			// Short mirror: open 4978, LH 4984, confirming bar 4982-4984 -> entry 4981.75, stop 4984.25 widened to 4985.25, target 4964.
			double open = side > 0 ? 5012 : 4978, gap = 14, pivot = side > 0 ? 5006 : 4984;
			double entry = _Ps06Rules.Trigger(side, 5008, 4982, Tick);
			double structural = _Ps06Rules.PivotStop(side, pivot, Tick);
			double stop = _Ps06Rules.Widen(side, entry, structural, 14 * Tick);
			double target = _Ps06Rules.Target(side, open, gap, 1.0), pts = Math.Abs(target - entry);
			Check(Near(entry, side > 0 ? 5008.25 : 4981.75) && Near(stop, side > 0 ? 5004.75 : 4985.25) && Near(pts, 17.75), S(side) + " plan: entry " + entry + ", widened stop " + stop + ", target points " + pts);
			var e = Gx06(false, pts);
			var p = Open06(e, side, 2, entry, stop);
			Check(Near(p.FinalLevel, target), S(side) + " GX GapTarget: SingleTarget at the planned entry -/+ |target - entry| = open +/- 1.0 x gap (" + p.FinalLevel + ")");
			Check(p.T1Qty == 0 && double.IsNaN(p.T1Level), S(side) + " GX GapTarget: no T1 / partial (LT1 / ST1 unused)");
			Check(Near(p.Stop, stop), S(side) + " GX stop: the EntryProvided HL / LH stop widened to the floor (" + p.Stop + ")");
			// No break-even after a run toward the target; no trail in GapTarget.
			var n = Gx06(false, pts);
			var pn = Open06(n, side, 2, entry, stop);
			n.Manage(pn, Bar06(side > 0 ? entry + 12 : entry + 0.5, side > 0 ? entry - 0.5 : entry - 12, side > 0 ? entry + 11 : entry - 11, 10, 20, side > 0 ? entry + 5 : double.NegativeInfinity, side < 0 ? entry - 5 : double.PositiveInfinity));
			Check(Near(pn.Stop, stop) && pn.Open, S(side) + " GX GapTarget: no break-even and no trail (stop " + pn.Stop + ")");
			// The target fills the whole position.
			var t = Gx06(false, pts);
			var pt = Open06(t, side, 2, entry, stop);
			string tw = t.Manage(pt, Bar06(side > 0 ? target + 0.5 : entry + 0.5, side > 0 ? entry - 0.5 : target - 0.5, target)).Reason;
			Check(tw == "TARGET" && !pt.Open, S(side) + " GX GapTarget: the open +/- gap target closes the whole position (" + tw + ")");
			// The stop.
			var st = Gx06(false, pts);
			var ps = Open06(st, side, 2, entry, stop);
			string sw = st.Manage(ps, Bar06(side > 0 ? entry + 0.5 : stop + 0.5, side > 0 ? stop - 0.5 : entry - 0.5, side > 0 ? stop - 0.25 : stop + 0.25)).Reason;
			Check(sw != null && sw.Contains("STOP") && !ps.Open, S(side) + " GX: a run through the HL / LH stop closes the position (" + sw + ")");
			// Fill-and-stop on the fill bar (the host sees armed && !GxArmed while flat).
			var fs = Gx06(false, pts);
			var pfs = Open06(fs, side, 1, entry, stop);
			string fsr = fs.Manage(pfs, Bar06(side > 0 ? entry + 0.25 : stop + 1, side > 0 ? stop - 1 : entry - 0.25, side > 0 ? stop - 0.5 : stop + 0.5, 10, 11)).Reason;
			Check(fsr != null && fsr.Contains("STOP") && !pfs.Open, S(side) + " GX: a fill bar that runs through the stop exits on that bar (" + fsr + ")");
			// Trail cell (EX-05): no target; -/+ infinity keeps the stop; a pivot level moves it one tick past the raw pivot price; BE off.
			var tr = Gx06(true, 0);
			var ptr = Open06(tr, side, 2, entry, stop);
			Check(!tr.FinalOn || double.IsNaN(ptr.FinalLevel) || ptr.FinalLevel == 0, S(side) + " GX Trail: no final target");
			tr.Manage(ptr, Bar06(side > 0 ? entry + 6 : entry + 0.5, side > 0 ? entry - 0.5 : entry - 6, side > 0 ? entry + 5 : entry - 5, 10, 15));
			Check(Near(ptr.Stop, stop) && ptr.Open, S(side) + " GX Trail: -/+ infinity (no pivot after the fill yet) keeps the stop; no break-even after a 1 R run (" + ptr.Stop + ")");
			double piv = side > 0 ? entry + 2 : entry - 2, tl, th;
			_Ps06Rules.Ex05Level(side, piv, out tl, out th);
			tr.Manage(ptr, Bar06(side > 0 ? entry + 7 : entry - 1, side > 0 ? entry + 1 : entry - 7, side > 0 ? entry + 6 : entry - 6, 10, 20, tl, th));
			Check(Near(ptr.Stop, piv - side * Tick) && ptr.Open, S(side) + " GX Trail: EX-05 stop one tick past the raw pivot (" + ptr.Stop + ")");
			string trx = tr.Manage(ptr, Bar06(side > 0 ? entry + 3 : piv + 1, side > 0 ? piv - 1 : entry - 3, side > 0 ? piv - 0.5 : piv + 0.5, 10, 25, tl, th)).Reason;
			Check(trx != null && !ptr.Open, S(side) + " GX Trail: a run through the trailed stop exits (" + trx + ")");
			// Flat by 15:55 ET; no time stop before it.
			var fb = Gx06(false, pts);
			var pf = Open06(fb, side, 2, entry, stop);
			Check(fb.Manage(pf, Bar06(entry + 0.5, entry - 0.5, entry, 15, 30)).Reason == null, S(side) + " GX: still open at 15:30 ET (TimeStopBars / TimeStopMinutes 0)");
			string why = fb.Manage(pf, Bar06(entry + 0.5, entry - 0.5, entry, 15, 55)).Reason;
			Check(why == "FLATBY", S(side) + " GX: flat by 15:55 ET (" + why + ")");
		}
	}
}
