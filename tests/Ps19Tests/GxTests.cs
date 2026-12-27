using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way PS-19's configureGx does: SingleTarget, FinalTargetUnit RMultiple = TargetR, no BE,
// no trail, flat by 15:55 ET. R is measured from the planned entry (the qualifying 5-minute close) to the widened stop.
static partial class Program
{
	static ExitSession Gx19(double targetR)
	{
		var e = new ExitSession();
		ExitConfig c = e.Config;
		c.Embedded = true;
		c.InitialStop = EInitialStop.EntryProvided;
		c.TargetMode = ETargetMode.SingleTarget; c.T1Value = 0;
		c.FinalTargetUnit = ETriggerUnit.RMultiple; c.FinalTargetValue = targetR;
		c.BreakEven = EBreakEven.Off; c.TrailMode = ETrailMode.None;
		c.SessionExit = ESessionExit.FlatBy; c.FlatByHHMM = 1555; c.MaxHoldDays = 0;
		c.TimeStopBars = 0; c.TimeStopMinutes = 0; c.NewsExitMinutes = 0;
		e.Start(new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 14, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
		return e;
	}

	static ExitBar Bar19(double high, double low, double close, int hh = 10, int mm = 30)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = new DateTime(2024, 6, 3, hh, mm, 0), MinutesToNews = double.NaN, TrailLow = double.NaN, TrailHigh = double.NaN };
	}

	static ExitPosition Open19(ExitSession e, int side, int q, double entry, double stop)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, side > 0 ? "PS19LE" : "PS19SE", new DateTime(2024, 6, 3, 10, 1, 0), 0);
		return p;
	}

	static void Gx()
	{
		foreach (int side in new[] { +1, -1 })
		{
			// L = 5010 (short 4980), ATR5 = 8: delta 0.8, the qualifying close 1 point beyond, stop 0.5 x ATR5 = 4 back inside -> R = 5.
			double L = side > 0 ? 5010 : 4980, entry = L + side * 1.0, stop = _Ps19Rules.LevelStop(side, L, 0.5, 8);
			foreach (double tr in new[] { 0.75, 1.0, 1.5 })
			{
				var e = Gx19(tr);
				var p = Open19(e, side, 2, entry, stop);
				Check(Near(p.FinalLevel, entry + side * tr * 5) && Near(p.FinalLevel, _Ps19Rules.Target(side, entry, stop, tr)), S(side) + " GX target: SingleTarget at entry +/- " + tr + " x R, the same as the journal target (" + p.FinalLevel + ")");
				Check(p.T1Qty == 0 && double.IsNaN(p.T1Level), S(side) + " GX target " + tr + ": no T1 / partial (whole position)");
				Check(Near(p.Stop, stop), S(side) + " GX stop: the EntryProvided stop " + stop);
			}
			// exitPlan hands GX the cost-floor-widened stop (14 ticks); R and the target follow that widened stop.
			double widened = _Ps19Rules.Widen(side, entry, entry - side * 1, 14 * Tick);
			var w = Gx19(1.0);
			var pw = Open19(w, side, 1, entry, widened);
			Check(Near(pw.Stop, entry - side * 3.5), S(side) + " GX floor: the 1-point stop arrives widened to 14 ticks (" + pw.Stop + ")");
			Check(Near(pw.FinalLevel, entry + side * 3.5) && Near(pw.FinalLevel, _Ps19Rules.Target(side, entry, widened, 1.0)), S(side) + " GX target: 1.0 x the widened R (3.5), the same as the journal target (" + pw.FinalLevel + ")");
			// No break-even / trail: a bar that runs 0.9 R in favour leaves the stop where it was.
			var n = Gx19(1.0);
			var pn = Open19(n, side, 2, entry, stop);
			n.Manage(pn, Bar19(side > 0 ? entry + 4.5 : entry + 0.5, side > 0 ? entry - 0.5 : entry - 4.5, side > 0 ? entry + 4 : entry - 4));
			Check(Near(pn.Stop, stop) && pn.Open, S(side) + " GX: no break-even or trail after a 0.9 R run (stop " + pn.Stop + ")");
			// The target fills at 1 R.
			var t = Gx19(1.0);
			var pt = Open19(t, side, 2, entry, stop);
			string tw = t.Manage(pt, Bar19(side > 0 ? entry + 5.5 : entry + 0.5, side > 0 ? entry - 0.5 : entry - 5.5, side > 0 ? entry + 5 : entry - 5)).Reason;
			Check(tw == "TARGET", S(side) + " GX: the 1 R target closes the whole position (" + tw + ")");
			// Flat by 15:55 ET.
			var fb = Gx19(1.0);
			var pf = Open19(fb, side, 2, entry, stop);
			Check(fb.Manage(pf, Bar19(entry + 0.5, entry - 0.5, entry, 15, 30)).Reason == null, S(side) + " GX: still open at 15:30 ET");
			string why = fb.Manage(pf, Bar19(entry + 0.5, entry - 0.5, entry, 15, 55)).Reason;
			Check(why == "FLATBY", S(side) + " GX: flat by 15:55 ET (" + why + ")");
		}
	}
}
