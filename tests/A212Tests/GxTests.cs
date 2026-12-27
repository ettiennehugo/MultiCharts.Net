using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way A2-12's configureGx does: EntryProvided stop, no target, BreakEven Off, no trail,
// flat by 15:55 ET, and the VWAP-cross exit as Invalidate.
static partial class Program
{
	static ExitSession Gx12()
	{
		var e = new ExitSession();
		ExitConfig c = e.Config;
		c.Embedded = true;
		c.InitialStop = EInitialStop.EntryProvided;
		c.TargetMode = ETargetMode.None; c.T1Value = 0; c.FinalTargetValue = 0;
		c.FinalTargetUnit = ETriggerUnit.RMultiple;
		c.BreakEven = EBreakEven.Off;
		c.TrailMode = ETrailMode.None;
		c.SessionExit = ESessionExit.FlatBy; c.FlatByHHMM = 1555; c.MaxHoldDays = 0;
		c.TimeStopBars = 0; c.TimeStopMinutes = 0; c.NewsExitMinutes = 0;
		e.Start(new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 14, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
		return e;
	}

	static ExitBar Bar12(double high, double low, double close, int hh = 12, int mm = 0, bool invalidate = false)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = new DateTime(2024, 6, 3, hh, mm, 0), MinutesToNews = double.NaN, TrailLow = double.NaN, TrailHigh = double.NaN, Invalidate = invalidate };
	}

	static ExitPosition Open12(ExitSession e, int side, int q, double entry, double stop)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, side > 0 ? "A212LE" : "A212SE", new DateTime(2024, 6, 3, 11, 1, 0), 0);
		return p;
	}

	static void Gx()
	{
		foreach (int side in new[] { +1, -1 })
		{
			double entry = 5000, atr = 4, stop = _A212Rules.AtrStop(side, entry, atr, 1.0);   // R = 1 x ATR30 = 4 points (beyond the 14-tick floor)
			var e = Gx12();
			var p = Open12(e, side, 2, entry, stop);
			Check(Near(p.Stop, stop), S(side) + " GX: the EntryProvided stop 1 x ATR30 (" + p.Stop + ")");
			Check(double.IsNaN(p.FinalLevel) || p.FinalLevel == 0 || !e.FinalOn, S(side) + " GX: no target (TargetMode None)");
			Check(p.T1Qty == 0 && double.IsNaN(p.T1Level), S(side) + " GX: no T1 / partial (whole position)");
			// A 2 R run in favour: no target fill, no break-even, no trail.
			string none = e.Manage(p, Bar12(side > 0 ? 5008.5 : 5000.5, side > 0 ? 4999.5 : 4991.5, side > 0 ? 5008 : 4992)).Reason;
			Check(none == null && Near(p.Stop, stop) && p.Open, S(side) + " GX: a 2 R run leaves the stop (BreakEven Off, no trail) and no target fills (stop " + p.Stop + ")");
			// VWAP-cross through Invalidate: GX exits INVALIDATE, logged VWAP-CROSS.
			string why = e.Manage(p, Bar12(entry + 0.5, entry - 0.5, entry, 12, 30, true)).Reason;
			Check(why == "INVALIDATE" && _A212Rules.ExitLabel(why) == "VWAP-CROSS", S(side) + " GX: the VWAP-cross exit through Invalidate (" + why + " -> VWAP-CROSS)");
			// Without Invalidate the same bar stays open.
			var e2 = Gx12();
			var p2 = Open12(e2, side, 1, entry, stop);
			Check(e2.Manage(p2, Bar12(entry + 0.5, entry - 0.5, entry, 12, 30)).Reason == null, S(side) + " GX: open without Invalidate");
			// Same-bar precedence: a stop hit on the crossing bar is a STOP.
			var sb = Gx12();
			var psb = Open12(sb, side, 2, entry, stop);
			string sw = sb.Manage(psb, Bar12(side > 0 ? entry : stop + 0.5, side > 0 ? stop - 0.5 : entry, entry, 12, 30, true)).Reason;
			Check(sw == "STOP", S(side) + " GX: stop before invalidate on the same bar (" + sw + ")");
			// Flat by 15:55 ET.
			var fb = Gx12();
			var pf = Open12(fb, side, 2, entry, stop);
			Check(fb.Manage(pf, Bar12(entry + 0.5, entry - 0.5, entry, 15, 54)).Reason == null, S(side) + " GX: still open at 15:54 ET");
			string fw = fb.Manage(pf, Bar12(entry + 0.5, entry - 0.5, entry, 15, 55)).Reason;
			Check(fw == "FLATBY", S(side) + " GX: flat by 15:55 ET (" + fw + ")");
			// exitPlan hands GX the cost-floor-widened stop.
			double widened = _A212Rules.Widen(side, entry, _A212Rules.AtrStop(side, entry, 2, 1.0), 14 * Tick);
			var w = Gx12();
			var pw = Open12(w, side, 1, entry, widened);
			Check(Near(pw.Stop, entry - side * 3.5), S(side) + " GX floor: a 2-point ATR30 stop widened to 14 ticks (" + pw.Stop + ")");
		}
	}
}
