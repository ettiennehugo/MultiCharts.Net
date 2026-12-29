using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way PS-17's configureGx does: EntryProvided, SingleTarget, FinalTargetUnit Points = |target - planned entry|,
// no BE, no trail, flat by 15:55 ET.
static partial class Program
{
	static ExitSession Gx17(double points)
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

	static ExitBar Bar17(double high, double low, double close, int hh = 12, int mm = 30)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = new DateTime(2024, 6, 3, hh, mm, 0), MinutesToNews = double.NaN, TrailLow = double.NaN, TrailHigh = double.NaN };
	}

	static ExitPosition Open17(ExitSession e, int side, int q, double entry, double stop, string name)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, name, new DateTime(2024, 6, 3, 12, 11, 0), 0);
		return p;
	}

	static void Gx()
	{
		foreach (int side in new[] { +1, -1 })
		{
			double waist = 5000, entry = waist + side * 4.25;
			double structural = _Ps17Rules.StructuralStop(side, waist, waist - side * 8, 0.25);   // waist -/+ 2: 6.25 points from the entry, beyond the 14-tick floor
			double target = waist + side * 20;
			string name = side > 0 ? "PS17LE" : "PS17SE";
			var e = Gx17(Math.Abs(target - entry));
			var p = Open17(e, side, 2, entry, structural, name);
			Check(Near(p.FinalLevel, target), S(side) + " GX target: SingleTarget in Points lands at the session extreme (" + p.FinalLevel + ")");
			Check(p.T1Qty == 0 && double.IsNaN(p.T1Level), S(side) + " GX target: no T1 / partial");
			Check(Near(p.Stop, structural), S(side) + " GX stop: EntryProvided structural stop (" + p.Stop + ")");
			var n = Gx17(Math.Abs(target - entry));
			var pn = Open17(n, side, 2, entry, structural, name);
			n.Manage(pn, Bar17(side > 0 ? entry + 8 : entry + 1, side > 0 ? entry - 1 : entry - 8, entry + side * 7));
			Check(Near(pn.Stop, structural) && pn.Open, S(side) + " GX: no break-even or trail");
			var t = Gx17(Math.Abs(target - entry));
			var pt = Open17(t, side, 2, entry, structural, name);
			string tw = t.Manage(pt, Bar17(side > 0 ? target + 0.25 : entry + 1, side > 0 ? entry - 1 : target - 0.25, target)).Reason;
			Check(tw == "TARGET", S(side) + " GX: the target closes the position (" + tw + ")");
			var fb = Gx17(Math.Abs(target - entry));
			var pf = Open17(fb, side, 2, entry, structural, name);
			string why = fb.Manage(pf, Bar17(entry + 1, entry - 1, entry, 15, 55)).Reason;
			Check(why == "FLATBY", S(side) + " GX: flat by 15:55 ET (" + why + ")");
			var st = Gx17(Math.Abs(target - entry));
			var ps = Open17(st, side, 2, entry, structural, name);
			string sw = st.Manage(ps, Bar17(side > 0 ? entry + 1 : structural + 0.25, side > 0 ? structural - 0.25 : entry - 1, structural)).Reason;
			Check(sw == "STOP", S(side) + " GX: the structural stop closes the position (" + sw + ")");
			// a close structural stop is widened by GX to the 14-tick floor from the entry, as _Ps17Rules.Widen
			double tight = entry - side * 1;
			var w = Gx17(Math.Abs(target - entry));
			double gxs = w.InitialStop(side > 0, entry, new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 14, EntryStop = tight, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
			Check(Near(gxs, entry - side * 3.5) && Near(_Ps17Rules.Widen(side, entry, tight, 14 * Tick), gxs), S(side) + " GX InitialStop and _Ps17Rules.Widen agree: a 1-point stop widened to the 14-tick floor (" + gxs + ")");
		}
	}
}
