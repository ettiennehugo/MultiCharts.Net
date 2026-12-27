using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way PS-08's configureGx does: IbTarget = SingleTarget with FinalTargetUnit Points =
// |target - entry|; Trail = no target, BarExtreme from the first bar fed by EX-05 (+/-inf = no move); BreakEven Off; flat by 15:55 ET.
static partial class Program
{
	static ExitSession Gx08(bool trail, double targetPoints)
	{
		var e = new ExitSession();
		ExitConfig c = e.Config;
		c.Embedded = true;
		c.InitialStop = EInitialStop.EntryProvided;
		c.BreakEven = EBreakEven.Off;
		c.FinalTargetUnit = ETriggerUnit.Points;
		if (!trail) { c.TargetMode = ETargetMode.SingleTarget; c.T1Value = 0; c.FinalTargetValue = targetPoints; c.TrailMode = ETrailMode.None; c.TrailStart = ETrailStart.Immediately; }
		else { c.TargetMode = ETargetMode.None; c.T1Value = 0; c.FinalTargetValue = 0; c.TrailMode = ETrailMode.BarExtreme; c.TrailStart = ETrailStart.Immediately; }
		c.SessionExit = ESessionExit.FlatBy; c.FlatByHHMM = 1555; c.MaxHoldDays = 0;
		c.TimeStopBars = 0; c.TimeStopMinutes = 0; c.NewsExitMinutes = 0;
		e.Start(new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 14, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
		return e;
	}

	static ExitBar Bar08(double high, double low, double close, double trailLow, double trailHigh, int hh = 11, int mm = 30)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = new DateTime(2024, 6, 3, hh, mm, 0), MinutesToNews = double.NaN, TrailLow = trailLow, TrailHigh = trailHigh };
	}

	static ExitPosition Open08(ExitSession e, int side, int q, double entry, double stop)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, side > 0 ? "PS08LESTP" : "PS08SESTP", new DateTime(2024, 6, 3, 11, 1, 0), 0);
		return p;
	}

	static void Gx()
	{
		foreach (int side in new[] { +1, -1 })
		{
			const double IBH = 5000, IBL = 4990, IB = 10;
			double edge = side > 0 ? IBH : IBL;
			double entry = edge + side * 1.25;                                     // an HL trigger 1.25 points beyond the edge
			double stop = _Ps08Rules.InsideStop(side, IBH, IBL, 0.25, IB);           // 2.5 inside -> R = 3.75 (beyond the 14-tick floor)
			double target = _Ps08Rules.IbTarget(side, IBH, IBL, 1.0, IB);
			var e = Gx08(false, Math.Abs(target - entry));
			var p = Open08(e, side, 2, entry, stop);
			Check(Near(p.FinalLevel, target), S(side) + " GX IbTarget: Points |target - entry| puts the limit at the IB edge +/- 1.0 x IB (" + p.FinalLevel + ")");
			Check(p.T1Qty == 0 && double.IsNaN(p.T1Level) && Near(p.Stop, stop), S(side) + " GX IbTarget: no T1 / partial, the EntryProvided stop " + stop);
			// No break-even after a 1 R run (BreakEven Off in every cell).
			double run = entry + side * 4;
			e.Manage(p, Bar08(side > 0 ? run + 0.25 : run, side > 0 ? run : run - 0.25, run, double.NaN, double.NaN));
			Check(Near(p.Stop, stop) && p.Open, S(side) + " GX IbTarget: no break-even or trail after a 1 R run (stop " + p.Stop + ")");
			// The target fills.
			var hit = e.Manage(p, Bar08(side > 0 ? target + 0.5 : target, side > 0 ? target : target - 0.5, target, double.NaN, double.NaN, 11, 31));
			Check(hit.Reason != null && !p.Open, S(side) + " GX IbTarget: the target closes the position (" + hit.Reason + ")");

			// Trail cell: +/-inf (set at exitPlan) does not move the stop; a confirmed pivot after the fill moves it 1 tick past the raw price.
			var t = Gx08(true, 0);
			var pt = Open08(t, side, 2, entry, stop);
			Check(double.IsNaN(pt.FinalLevel), S(side) + " GX Trail: no target");
			t.Manage(pt, Bar08(entry + side * 0.5 + 0.25, entry + side * 0.5 - 0.25, entry + side * 0.5, double.NegativeInfinity, double.PositiveInfinity));
			Check(Near(pt.Stop, stop) && pt.Open, S(side) + " GX Trail: +/-inf (no pivot after the fill yet) leaves the stop (" + pt.Stop + ")");
			double piv = entry + side * 0.5, lo, hi; _Ps08Rules.Ex05Level(side, piv, out lo, out hi);
			t.Manage(pt, Bar08(entry + side * 2 + 0.25, entry + side * 2 - 0.25, entry + side * 2, lo, hi, 11, 35));
			Check(Near(pt.Stop, piv - side * Tick) && pt.Open, S(side) + " GX Trail: the EX-05 pivot " + piv + " moves the stop one tick past it (" + pt.Stop + ")");
			double worse = entry, wl, wh; _Ps08Rules.Ex05Level(side, worse, out wl, out wh);
			t.Manage(pt, Bar08(entry + side * 2 + 0.25, entry + side * 2 - 0.25, entry + side * 2, wl, wh, 11, 40));
			Check(Near(pt.Stop, piv - side * Tick), S(side) + " GX Trail: a less favourable pivot never loosens the stop (" + pt.Stop + ")");

			// Floor: exitPlan hands GX the cost-floor-widened stop (14 ticks).
			double near = edge + side * 0.25, st = _Ps08Rules.InsideStop(side, IBH, IBL, 0.0, IB);   // StopInsideIb 0: 1 tick away
			double widened = _Ps08Rules.Widen(side, near, st, 14 * Tick);
			var w = Gx08(false, Math.Abs(target - near));
			var pw = Open08(w, side, 1, near, widened);
			Check(Near(pw.Stop, near - side * 3.5), S(side) + " GX floor: a 1-tick stop arrives widened to 14 ticks (" + pw.Stop + ")");

			// Flat by 15:55 ET.
			var fb = Gx08(false, Math.Abs(target - entry));
			var pf = Open08(fb, side, 2, entry, stop);
			Check(fb.Manage(pf, Bar08(entry + 0.25, entry - 0.25, entry, double.NaN, double.NaN, 15, 30)).Reason == null, S(side) + " GX: still open at 15:30 ET");
			string why = fb.Manage(pf, Bar08(entry + 0.25, entry - 0.25, entry, double.NaN, double.NaN, 15, 55)).Reason;
			Check(why == "FLATBY", S(side) + " GX: flat by 15:55 ET (" + why + ")");
		}
	}
}
