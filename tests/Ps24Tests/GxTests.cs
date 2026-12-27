using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way PS-24's configureGx does: SingleTarget, FinalTargetUnit RMultiple = TargetR, no BE,
// no trail, flat by 15:55 ET. R is measured from the planned entry to the widened stop.
static partial class Program
{
	static ExitSession Gx24(double targetR)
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

	static ExitBar Bar24(double high, double low, double close, int hh = 10, int mm = 30)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = new DateTime(2024, 6, 3, hh, mm, 0), MinutesToNews = double.NaN, TrailLow = double.NaN, TrailHigh = double.NaN };
	}

	static ExitPosition Open24(ExitSession e, int side, int q, double entry, double stop)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, side > 0 ? "PS24LE" : "PS24SE", new DateTime(2024, 6, 3, 10, 1, 0), 0);
		return p;
	}

	static void Gx()
	{
		foreach (int side in new[] { +1, -1 })
		{
			double entry = 5011, stop = side > 0 ? 5006 : 5016;   // R = 5 points (beyond the 14-tick floor)
			foreach (double tr in new[] { 1.5, 0.75 })
			{
				var e = Gx24(tr);
				var p = Open24(e, side, 2, entry, stop);
				Check(Near(p.FinalLevel, entry + side * tr * 5), S(side) + " GX target: SingleTarget at entry +/- " + tr + " x R (" + p.FinalLevel + ")");
				Check(p.T1Qty == 0 && double.IsNaN(p.T1Level), S(side) + " GX target " + tr + ": no T1 / partial (whole position)");
				Check(Near(p.Stop, stop), S(side) + " GX stop: the EntryProvided stop " + stop);
			}
			// exitPlan hands GX the cost-floor-widened stop (_Ps24Rules.Widen, 14 ticks); R and the target follow that widened stop.
			double widened = _Ps24Rules.Widen(side, entry, entry - side * 2, 14 * Tick);
			var w = Gx24(1.5);
			var pw = Open24(w, side, 1, entry, widened);
			Check(Near(pw.Stop, entry - side * 3.5), S(side) + " GX floor: the 2-point stop arrives widened to 14 ticks (" + pw.Stop + ")");
			Check(Near(pw.FinalLevel, entry + side * 5.25) && Near(pw.FinalLevel, _Ps24Rules.Target(side, entry, widened, 1.5)), S(side) + " GX target: 1.5 x the widened R (3.5) = 5.25, the same as the journal target (" + pw.FinalLevel + ")");
			// No break-even / trail: a bar that runs 1 R in favour leaves the stop where it was.
			var n = Gx24(1.5);
			var pn = Open24(n, side, 2, entry, stop);
			n.Manage(pn, Bar24(side > 0 ? 5016.5 : 5011.5, side > 0 ? 5010.5 : 5005.5, side > 0 ? 5016 : 5006));
			Check(Near(pn.Stop, stop) && pn.Open, S(side) + " GX: no break-even or trail after a 1 R run (stop " + pn.Stop + ")");
			// Flat by 15:55 ET.
			var fb = Gx24(1.5);
			var pf = Open24(fb, side, 2, entry, stop);
			Check(fb.Manage(pf, Bar24(entry + 0.5, entry - 0.5, entry, 15, 30)).Reason == null, S(side) + " GX: still open at 15:30 ET");
			string why = fb.Manage(pf, Bar24(entry + 0.5, entry - 0.5, entry, 15, 55)).Reason;
			Check(why == "FLATBY", S(side) + " GX: flat by 15:55 ET (" + why + ")");
		}
	}
}
