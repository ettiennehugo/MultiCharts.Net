using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way DV-06's configureGx does: EntryProvided, SingleTarget, FinalTargetUnit Points = |target - edge|
// (0.15 x ATR20d), no BE, no trail, flat by 15:55 ET, the stop widened to the 14-tick floor by ExitMarket.FloorTicks.
static partial class Program
{
	static ExitSession Gx06(double points)
	{
		var e = new ExitSession();
		ExitConfig c = e.Config;
		c.Embedded = true;
		c.InitialStop = EInitialStop.EntryProvided;
		c.TargetMode = ETargetMode.SingleTarget;
		c.FinalTargetUnit = ETriggerUnit.Points; c.FinalTargetValue = points;
		c.BreakEven = EBreakEven.Off; c.TrailMode = ETrailMode.None;
		c.SessionExit = ESessionExit.FlatBy; c.FlatByHHMM = 1555; c.MaxHoldDays = 0;
		c.TimeStopBars = 0; c.TimeStopMinutes = 0; c.NewsExitMinutes = 0;
		c.SingleLotMode = ESingleLotMode.ExitAtT1;
		e.Start(new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 14, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
		return e;
	}

	static ExitBar Bar06(double high, double low, double close, int hh = 14, int mm = 30)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = new DateTime(2024, 6, 4, hh, mm, 0), MinutesToNews = double.NaN, TrailLow = double.NaN, TrailHigh = double.NaN };
	}

	static ExitPosition Open06(ExitSession e, int side, int q, double entry, double stop, string name)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, name, new DateTime(2024, 6, 4, 14, 6, 0), 0);
		return p;
	}

	static void Gx()
	{
		foreach (int side in new[] { +1, -1 })
		{
			double edge = Edge(side), atr = 40;
			double structural = _Dv06Rules.StructuralStop(side, edge, atr, 0.15);
			double target = _Dv06Rules.Target(side, edge, atr, 0.15);
			string name = side > 0 ? "DV06LE" : "DV06SE";
			var e = Gx06(Math.Abs(target - edge));
			var p = Open06(e, side, 2, edge, structural, name);
			Check(Near(p.FinalLevel, target), S(side) + " GX target: SingleTarget in Points at edge +/- 0.15 x ATR20d (" + p.FinalLevel + ")");
			Check(p.T1Qty == 0 && double.IsNaN(p.T1Level), S(side) + " GX target: no T1 / partial");
			Check(Near(p.Stop, structural), S(side) + " GX stop: EntryProvided stop beyond the floor unchanged (" + p.Stop + ")");
			// Narrow ATR: the 1.5-point structural stop widened to the 14-tick floor (the stored m_floorTicks) is the stop GX holds.
			double nar = _Dv06Rules.StructuralStop(side, edge, 10, 0.15);
			double wid = _Dv06Rules.Widen(side, edge, nar, 14 * Tick);
			var w = Gx06(1.5);
			var pw = Open06(w, side, 1, edge, wid, name);
			Check(Near(pw.Stop, edge - side * 3.5) && Near(pw.FinalLevel, edge + side * 1.5), S(side) + " GX stop: a 1.5-point stop widened to the 14-tick floor (" + pw.Stop + "), target 0.15 x 10 (" + pw.FinalLevel + ")");
			var n = Gx06(Math.Abs(target - edge));
			var pn = Open06(n, side, 2, edge, structural, name);
			n.Manage(pn, Bar06(side > 0 ? edge + 5 : edge + 1, side > 0 ? edge - 1 : edge - 5, edge + side * 4));
			Check(Near(pn.Stop, structural) && pn.Open, S(side) + " GX: no break-even or trail");
			var t = Gx06(Math.Abs(target - edge));
			var pt = Open06(t, side, 2, edge, structural, name);
			string tw = t.Manage(pt, Bar06(side > 0 ? target + 0.25 : edge + 1, side > 0 ? edge - 1 : target - 0.25, target)).Reason;
			Check(tw == "TARGET", S(side) + " GX: the target closes the position (" + tw + ")");
			var fb = Gx06(Math.Abs(target - edge));
			var pf = Open06(fb, side, 2, edge, structural, name);
			string why = fb.Manage(pf, Bar06(edge + 1, edge - 1, edge, 15, 55)).Reason;
			Check(why == "FLATBY", S(side) + " GX: flat by 15:55 ET (" + why + ")");
		}
	}
}
