using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way PS-13's configureGx does: EntryProvided, SingleTarget, FinalTargetUnit Points = |target - planned entry|,
// no BE, no trail, flat by 15:55 ET.
static partial class Program
{
	static ExitSession Gx13(double points)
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

	static ExitBar Bar13(double high, double low, double close, int hh = 11, int mm = 30)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = new DateTime(2024, 6, 3, hh, mm, 0), MinutesToNews = double.NaN, TrailLow = double.NaN, TrailHigh = double.NaN };
	}

	static ExitPosition Open13(ExitSession e, int side, int q, double entry, double stop, string name)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, name, new DateTime(2024, 6, 3, 11, 6, 0), 0);
		return p;
	}

	static void Gx()
	{
		foreach (int side in new[] { +1, -1 })
		{
			double level = 5000, atr200 = 50;
			double structural = _Ps13Rules.StructuralStop(side, level, 0.10, atr200);
			double stop = _Ps13Rules.Widen(side, level, structural, 14 * Tick);
			double target = _Ps13Rules.Target(side, level, structural, 2.0);
			string name = side > 0 ? "PS13LE" : "PS13SE";
			var e = Gx13(Math.Abs(target - level));
			var p = Open13(e, side, 2, level, structural, name);
			Check(Near(p.FinalLevel, level + side * 10), S(side) + " GX target: SingleTarget in Points lands at level +/- 2R (" + p.FinalLevel + ")");
			Check(p.T1Qty == 0 && double.IsNaN(p.T1Level), S(side) + " GX target: no T1 / partial");
			Check(Near(p.Stop, stop) && Near(stop, level - side * 5), S(side) + " GX stop: EntryProvided level -/+ 0.10 x ATR200d (beyond the 14-tick floor) (" + p.Stop + ")");
			var n = Gx13(Math.Abs(target - level));
			var pn = Open13(n, side, 2, level, structural, name);
			n.Manage(pn, Bar13(side > 0 ? level + 8 : level + 1, side > 0 ? level - 1 : level - 8, level + side * 7));
			Check(Near(pn.Stop, stop) && pn.Open, S(side) + " GX: no break-even or trail");
			var t = Gx13(Math.Abs(target - level));
			var pt = Open13(t, side, 2, level, structural, name);
			string tw = t.Manage(pt, Bar13(side > 0 ? target + 0.25 : level + 1, side > 0 ? level - 1 : target - 0.25, target)).Reason;
			Check(tw == "TARGET", S(side) + " GX: the 2R target closes the position (" + tw + ")");
			var fb = Gx13(Math.Abs(target - level));
			var pf = Open13(fb, side, 2, level, structural, name);
			string why = fb.Manage(pf, Bar13(level + 1, level - 1, level, 15, 55)).Reason;
			Check(why == "FLATBY", S(side) + " GX: flat by 15:55 ET (" + why + ")");
			// a small ATR200d: the structural stop inside the floor is widened by GX to the 14-tick floor
			double tight = _Ps13Rules.StructuralStop(side, level, 0.10, 20);
			var w = Gx13(Math.Abs(_Ps13Rules.Target(side, level, tight, 2.0) - level));
			double gxs = w.InitialStop(side > 0, level, new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 14, EntryStop = tight, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
			Check(Near(gxs, level - side * 3.5) && Near(_Ps13Rules.Widen(side, level, tight, 14 * Tick), gxs), S(side) + " GX InitialStop and _Ps13Rules.Widen agree: a 2-point stop widened to the 14-tick floor (" + gxs + ")");
			// Hl variant: planned entry = the stop-entry price; target distance from it lands at the frozen target
			double hlEntry = level + side * 1.25;
			var h = Gx13(Math.Abs(target - hlEntry));
			var ph = Open13(h, side, 1, hlEntry, structural, name);
			Check(Near(ph.FinalLevel, target), S(side) + " GX Hl variant: the target distance from the stop entry lands at the frozen target (" + ph.FinalLevel + ")");
		}
	}
}
