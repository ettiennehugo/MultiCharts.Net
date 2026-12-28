using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way A2-11's configureGx does (spec 35 section 5): EntryProvided stop, SingleTarget in Points
// (|target - planned entry|), BreakEven Off, no trail, flat by 15:55 ET, time stops 0, SingleLotMode ExitAtT1.
static partial class Program
{
	static ExitSession Gx11(double points)
	{
		var e = new ExitSession();
		ExitConfig c = e.Config;
		c.Embedded = true;
		c.InitialStop = EInitialStop.EntryProvided;
		c.T1Value = 0;
		c.TargetMode = ETargetMode.SingleTarget; c.FinalTargetUnit = ETriggerUnit.Points; c.FinalTargetValue = points;
		c.BreakEven = EBreakEven.Off; c.TrailMode = ETrailMode.None;
		c.SessionExit = ESessionExit.FlatBy; c.FlatByHHMM = 1555; c.MaxHoldDays = 0;
		c.TimeStopBars = 0; c.TimeStopMinutes = 0; c.NewsExitMinutes = 0;
		c.SingleLotMode = ESingleLotMode.ExitAtT1;
		e.Start(new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 14, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
		return e;
	}

	static ExitBar Bar11(double high, double low, double close, int hh = 11, int mm = 0)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = new DateTime(2024, 6, 4, hh, mm, 0), MinutesToNews = double.NaN, TrailLow = double.NaN, TrailHigh = double.NaN };
	}

	static ExitPosition Open11(ExitSession e, int side, int q, double entry, double stop)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, side > 0 ? "A211LE" : "A211SE", new DateTime(2024, 6, 4, 10, 31, 0), 0);
		return p;
	}

	static void Gx()
	{
		foreach (int side in new[] { +1, -1 })
		{
			string n = S(side);
			// HL low 5002, trigger close 5006.25 (short mirror 4993.75 under LH high 4998): stop HL low - 1 tick = 5001.75 (4998.25), R = 4.5 (beyond the 14-tick floor).
			double entry = side > 0 ? 5006.25 : 4993.75, stop = _A211Rules.StructuralStop(side, 5002, 4998, Tick);
			string src;
			double target = _A211Rules.Target(side, entry, 5014, 4986, 5012, 4988, true, out src), pts = Math.Abs(target - entry);
			Check(Near(target, side > 0 ? 5012 : 4988) && _A211Rules.FarEnough(side, entry, stop, target, 1.0), n + " plan: target the nearer prior level " + src + " (" + target + "), at least 1 R");
			var e = Gx11(pts);
			var p = Open11(e, side, 2, entry, stop);
			Check(Near(p.Stop, stop) && Near(p.FinalLevel, target) && p.T1Qty == 0, n + " GX: the entry-provided stop " + p.Stop + " and the whole position targets the prior level (" + p.FinalLevel + ")");
			string why = e.Manage(p, Bar11(side > 0 ? target + 0.25 : entry + 0.5, side > 0 ? entry - 0.5 : target - 0.25, target)).Reason;
			Check(why == "TARGET", n + " GX: the target closes the whole position (" + why + ")");

			var b = Gx11(pts);
			var pb = Open11(b, side, 1, entry, stop);
			b.Manage(pb, Bar11(side > 0 ? entry + 5.5 : entry + 0.5, side > 0 ? entry - 0.5 : entry - 5.5, entry + side * 5));
			Check(Near(pb.Stop, stop) && pb.Open, n + " GX: no break-even or trail after a 1.2 R run (stop " + pb.Stop + ")");

			var s = Gx11(pts);
			var ps = Open11(s, side, 1, entry, stop);
			why = s.Manage(ps, Bar11(side > 0 ? entry + 0.5 : stop + 0.5, side > 0 ? stop - 0.5 : entry - 0.5, entry)).Reason;
			Check(why == "STOP", n + " GX: the HL stop fills (" + why + ")");

			var fb = Gx11(pts);
			var pfb = Open11(fb, side, 2, entry, stop);
			Check(fb.Manage(pfb, Bar11(entry + 0.5, entry - 0.5, entry, 15, 54)).Reason == null, n + " GX: still open at 15:54 ET");
			why = fb.Manage(pfb, Bar11(entry + 0.5, entry - 0.5, entry, 15, 55)).Reason;
			Check(why == "FLATBY", n + " GX: flat by 15:55 ET (" + why + ")");

			// The cost floor: a 1-point structural stop arrives widened to 14 ticks; the points target is unchanged.
			double widened = _A211Rules.Widen(side, entry, entry - side * 1, 14 * Tick);
			var w = Gx11(pts);
			var pw = Open11(w, side, 1, entry, widened);
			Check(Near(pw.Stop, entry - side * 3.5) && Near(pw.FinalLevel, target), n + " GX floor: the widened 14-tick stop, the points target stays on the prior level (" + pw.Stop + " / " + pw.FinalLevel + ")");
		}
	}
}
