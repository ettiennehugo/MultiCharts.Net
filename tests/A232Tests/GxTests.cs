using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way A2-32's configureGx does (spec 37 section 5): EntryProvided stop, SingleTarget in Points
// (|target - planned entry|), BreakEven Off, no trail, flat by 15:55 ET, time stops 0, SingleLotMode ExitAtT1.
static partial class Program
{
	static ExitSession Gx32(double points)
	{
		var e = new ExitSession();
		ExitConfig c = e.Config;
		c.Embedded = true;
		c.InitialStop = EInitialStop.EntryProvided;
		c.TargetMode = ETargetMode.SingleTarget; c.FinalTargetUnit = ETriggerUnit.Points; c.FinalTargetValue = points;
		c.BreakEven = EBreakEven.Off; c.TrailMode = ETrailMode.None;
		c.SessionExit = ESessionExit.FlatBy; c.FlatByHHMM = 1555; c.MaxHoldDays = 0;
		c.TimeStopBars = 0; c.TimeStopMinutes = 0; c.NewsExitMinutes = 0;
		c.SingleLotMode = ESingleLotMode.ExitAtT1;
		e.Start(new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 14, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
		return e;
	}

	static ExitBar Bar32(double high, double low, double close, int hh = 11, int mm = 0)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = new DateTime(2024, 6, 4, hh, mm, 0), MinutesToNews = double.NaN, TrailLow = double.NaN, TrailHigh = double.NaN };
	}

	static ExitPosition Open32(ExitSession e, int side, int q, double entry, double stop)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, side > 0 ? "A232LE" : "A232SE", new DateTime(2024, 6, 4, 10, 31, 0), 0);
		return p;
	}

	static void Gx()
	{
		foreach (int side in new[] { +1, -1 })
		{
			string n = S(side);
			// broken edge 5014 (short 4986), ATR 10: stop 5011 (4989); entry 5016 (4984); target next centre 5030 (4970).
			double edge = side > 0 ? 5014 : 4986, entry = side > 0 ? 5016 : 4984;
			double stop = _A232Rules.StructuralStop(side, edge, 0.3, 10);
			double target = entry + side * 14, pts = Math.Abs(target - entry);
			Check(Near(stop, side > 0 ? 5011 : 4989) && _A232Rules.FarEnough(side, entry, stop, target, 1.2), n + " plan: stop " + stop + ", target " + target + " at least 1.2 R");
			var e = Gx32(pts);
			var p = Open32(e, side, 2, entry, stop);
			Check(Near(p.Stop, stop) && Near(p.FinalLevel, target) && p.T1Qty == 0, n + " GX: the entry-provided stop " + p.Stop + " and the whole position targets the next centre (" + p.FinalLevel + ")");
			string why = e.Manage(p, Bar32(side > 0 ? target + 0.25 : entry + 0.5, side > 0 ? entry - 0.5 : target - 0.25, target)).Reason;
			Check(why == "TARGET", n + " GX: the single target closes the whole position (" + why + ")");

			var b = Gx32(pts);
			var pb = Open32(b, side, 1, entry, stop);
			b.Manage(pb, Bar32(side > 0 ? entry + 5.5 : entry + 0.5, side > 0 ? entry - 0.5 : entry - 5.5, entry + side * 5));
			Check(Near(pb.Stop, stop) && pb.Open, n + " GX: no break-even or trail after a run toward the target (stop " + pb.Stop + ")");

			var s = Gx32(pts);
			var ps = Open32(s, side, 1, entry, stop);
			why = s.Manage(ps, Bar32(side > 0 ? entry + 0.5 : stop + 0.5, side > 0 ? stop - 0.5 : entry - 0.5, entry)).Reason;
			Check(why == "STOP", n + " GX: the edge stop fills (" + why + ")");

			var fb = Gx32(pts);
			var pfb = Open32(fb, side, 2, entry, stop);
			Check(fb.Manage(pfb, Bar32(entry + 0.5, entry - 0.5, entry, 15, 54)).Reason == null, n + " GX: still open at 15:54 ET");
			why = fb.Manage(pfb, Bar32(entry + 0.5, entry - 0.5, entry, 15, 55)).Reason;
			Check(why == "FLATBY", n + " GX: flat by 15:55 ET (" + why + ")");

			// The cost floor: a 1-point structural stop arrives widened to 14 ticks; the points target is unchanged.
			double widened = _A232Rules.Widen(side, entry, entry - side * 1, 14 * Tick);
			var w = Gx32(pts);
			var pw = Open32(w, side, 1, entry, widened);
			Check(Near(pw.Stop, entry - side * 3.5) && Near(pw.FinalLevel, target), n + " GX floor: the widened 14-tick stop, the points target stays on the centre (" + pw.Stop + " / " + pw.FinalLevel + ")");
		}
	}
}
