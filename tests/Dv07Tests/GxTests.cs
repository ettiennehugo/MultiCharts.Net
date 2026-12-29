using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way DV-07's configureGx does: EntryProvided, SingleTarget, FinalTargetUnit Points = |level - waist|,
// no BE, no trail, flat by 15:55 ET.
static partial class Program
{
	static ExitSession Gx07(double points)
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

	static ExitBar Bar07(double high, double low, double close, int hh = 11, int mm = 30)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = new DateTime(2024, 6, 3, hh, mm, 0), MinutesToNews = double.NaN, TrailLow = double.NaN, TrailHigh = double.NaN };
	}

	static ExitPosition Open07(ExitSession e, int side, int q, double entry, double stop, string name)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, name, new DateTime(2024, 6, 3, 11, 6, 0), 0);
		return p;
	}

	static void Gx()
	{
		foreach (int side in new[] { +1, -1 })
		{
			double level = side > 0 ? Lo : Up, waist = Wa;
			double structural = _Dv07Rules.StructuralStop(side, level, 0.15, 50);
			double stop = _Dv07Rules.Widen(side, level, structural, 14 * Tick);
			string name = side > 0 ? "DV07LE" : "DV07SE";
			var e = Gx07(Math.Abs(level - waist));
			var p = Open07(e, side, 2, level, structural, name);
			Check(Near(p.FinalLevel, waist), S(side) + " GX target: SingleTarget in Points lands at the waist (" + p.FinalLevel + ")");
			Check(p.T1Qty == 0 && double.IsNaN(p.T1Level), S(side) + " GX target: no T1 / partial");
			Check(Near(p.Stop, stop) && Near(stop, level - side * 7.5), S(side) + " GX stop: EntryProvided level -/+ 0.15 x ATR20d (beyond the 14-tick floor) (" + p.Stop + ")");
			var n = Gx07(Math.Abs(level - waist));
			var pn = Open07(n, side, 2, level, structural, name);
			n.Manage(pn, Bar07(side > 0 ? level + 8 : level + 1, side > 0 ? level - 1 : level - 8, level + side * 7));
			Check(Near(pn.Stop, stop) && pn.Open, S(side) + " GX: no break-even or trail");
			var t = Gx07(Math.Abs(level - waist));
			var pt = Open07(t, side, 2, level, structural, name);
			string tw = t.Manage(pt, Bar07(side > 0 ? waist + 0.25 : level + 1, side > 0 ? level - 1 : waist - 0.25, waist)).Reason;
			Check(tw == "TARGET", S(side) + " GX: the waist target closes the position (" + tw + ")");
			var fb = Gx07(Math.Abs(level - waist));
			var pf = Open07(fb, side, 2, level, structural, name);
			string why = fb.Manage(pf, Bar07(level + 1, level - 1, level, 15, 55)).Reason;
			Check(why == "FLATBY", S(side) + " GX: flat by 15:55 ET (" + why + ")");
			double tight = _Dv07Rules.StructuralStop(side, level, 0.15, 10);
			var w = Gx07(Math.Abs(level - waist));
			double gxs = w.InitialStop(side > 0, level, new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 14, EntryStop = tight, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
			Check(Near(gxs, level - side * 3.5) && Near(_Dv07Rules.Widen(side, level, tight, 14 * Tick), gxs), S(side) + " GX InitialStop and _Dv07Rules.Widen agree: a 1.5-point stop widened to the 14-tick floor (" + gxs + ")");
		}
	}
}
