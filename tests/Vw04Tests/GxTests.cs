using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way VW-04's configureGx does: EntryProvided, SingleTarget, FinalTargetUnit Points = |target - trigger|,
// no BE, no trail, flat by 15:55 ET.
static partial class Program
{
	static ExitSession Gx04(double points, int floorTicks = 14)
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
		e.Start(new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = floorTicks, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
		return e;
	}

	static ExitBar Bar04(double high, double low, double close, int hh = 12, int mm = 0)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = new DateTime(2024, 6, 3, hh, mm, 0), MinutesToNews = double.NaN, TrailLow = double.NaN, TrailHigh = double.NaN };
	}

	static ExitPosition Open04(ExitSession e, int side, int q, double entry, double stop, string name)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, name, new DateTime(2024, 6, 3, 11, 46, 0), 0);
		return p;
	}

	static void Gx()
	{
		foreach (int side in new[] { -1, +1 })
		{
			// short: trigger 5000.75, stop VWAP 5004 + 0.5 x 4 = 5006, target IB low 4995. long mirror around 5000.
			double trigger = side < 0 ? 5000.75 : 4999.25;
			double structural = _Vw04Rules.SigmaStop(side, side < 0 ? 5004 : 4996, 4, 0.5);
			double target = _Vw04Rules.Target(side, false, 5005, 4995, side < 0 ? 5004 : 4996, 4);
			string name = side > 0 ? "VW04LE" : "VW04SE";
			var e = Gx04(Math.Abs(target - trigger));
			var p = Open04(e, side, 2, trigger, structural, name);
			Check(Near(p.FinalLevel, target), S(side) + " GX target: SingleTarget in Points lands at the IB extreme (" + p.FinalLevel + ")");
			Check(p.T1Qty == 0 && double.IsNaN(p.T1Level), S(side) + " GX target: no T1 / partial");
			Check(Near(p.Stop, structural), S(side) + " GX stop: EntryProvided at VWAP +/- 0.5 sigma (" + p.Stop + ")");
			var n = Gx04(Math.Abs(target - trigger));
			var pn = Open04(n, side, 2, trigger, structural, name);
			n.Manage(pn, Bar04(trigger + 1, trigger - 1, trigger + side * 0.5));
			Check(Near(pn.Stop, structural) && pn.Open, S(side) + " GX: no break-even or trail");
			var t = Gx04(Math.Abs(target - trigger));
			var pt = Open04(t, side, 2, trigger, structural, name);
			string tw = t.Manage(pt, Bar04(side > 0 ? target + 0.25 : trigger + 0.5, side > 0 ? trigger - 0.5 : target - 0.25, target)).Reason;
			Check(tw == "TARGET", S(side) + " GX: the target closes the position (" + tw + ")");
			var st = Gx04(Math.Abs(target - trigger));
			var ps = Open04(st, side, 2, trigger, structural, name);
			string sw = st.Manage(ps, Bar04(side < 0 ? structural + 0.25 : trigger + 0.5, side < 0 ? trigger - 0.5 : structural - 0.25, structural)).Reason;
			Check(sw == "STOP", S(side) + " GX: the VWAP-sigma stop closes the position (" + sw + ")");
			var fb = Gx04(Math.Abs(target - trigger));
			var pf = Open04(fb, side, 2, trigger, structural, name);
			string why = fb.Manage(pf, Bar04(trigger + 0.5, trigger - 0.5, trigger, 15, 55)).Reason;
			Check(why == "FLATBY", S(side) + " GX: flat by 15:55 ET (" + why + ")");

			// Floor widening: GX widens the EntryProvided stop to the floor from the entry when shorter (the host passes the same floor in ExitMarket).
			var fl = Gx04(Math.Abs(target - trigger), 40);
			double gxStop = fl.InitialStop(side > 0, trigger, new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 40, EntryStop = structural, BarMinutes = 1, BarKind = EGxBarKind.Minute });
			Check(Near(gxStop, _Vw04Rules.Widen(side, trigger, structural, 40 * Tick)) && Near(gxStop, side < 0 ? trigger + 10 : trigger - 10), S(side) + " GX stop: GX widens the EntryProvided stop to the 40-tick floor exactly as the host's Widen (" + gxStop + ")");
			double gxKeep = fl.InitialStop(side > 0, trigger, new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 8, EntryStop = structural, BarMinutes = 1, BarKind = EGxBarKind.Minute });
			Check(Near(gxKeep, structural), S(side) + " GX stop: a stop beyond the floor is kept (" + gxKeep + ")");
		}
	}
}
