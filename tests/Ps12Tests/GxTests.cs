using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way PS-12's configureGx does: EntryProvided, SingleTarget, FinalTargetUnit Points = |target - planned entry|,
// no BE, no trail, flat by 15:55 ET.
static partial class Program
{
	static ExitSession Gx12(double points)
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

	static ExitBar Bar12(double high, double low, double close, int hh = 11, int mm = 30)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = new DateTime(2024, 6, 3, hh, mm, 0), MinutesToNews = double.NaN, TrailLow = double.NaN, TrailHigh = double.NaN };
	}

	static ExitPosition Open12(ExitSession e, int side, int q, double entry, double stop, string name)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, name, new DateTime(2024, 6, 3, 11, 6, 0), 0);
		return p;
	}

	static void Gx()
	{
		foreach (int side in new[] { +1, -1 })
		{
			double cluster = 5000;
			double[] lo = side > 0 ? new double[] { 4994 } : new double[] { 5005 };
			double[] hi = side > 0 ? new double[] { 4995 } : new double[] { 5006 };
			double structural = _PS12Rules.StructuralStop(side, cluster, Tick, lo, hi, true, false, 14);
			double stop = _PS12Rules.Widen(side, cluster, structural, 14 * Tick);
			double target = cluster + side * 10;
			Check(Near(stop, cluster - side * 6.25), S(side) + " stop: LVN beyond -/+ 1 tick, widened to the 14-tick floor (" + stop + ")");
			var e = Gx12(Math.Abs(target - cluster));
			var p = Open12(e, side, 2, cluster, structural, side > 0 ? "PS12LE" : "PS12SE");
			Check(Near(p.FinalLevel, target), S(side) + " GX target: SingleTarget in Points lands at the 60-minute swing (" + p.FinalLevel + ")");
			Check(p.T1Qty == 0 && double.IsNaN(p.T1Level), S(side) + " GX target: no T1 / partial");
			Check(Near(p.Stop, stop), S(side) + " GX stop: EntryProvided stop widened to the floor (" + p.Stop + ")");
			var n = Gx12(Math.Abs(target - cluster));
			var pn = Open12(n, side, 2, cluster, structural, side > 0 ? "PS12LE" : "PS12SE");
			n.Manage(pn, Bar12(side > 0 ? cluster + 8 : cluster + 1, side > 0 ? cluster - 1 : cluster - 8, cluster + side * 7));
			Check(Near(pn.Stop, stop) && pn.Open, S(side) + " GX: no break-even or trail");
			var t = Gx12(Math.Abs(target - cluster));
			var pt = Open12(t, side, 2, cluster, structural, side > 0 ? "PS12LE" : "PS12SE");
			string tw = t.Manage(pt, Bar12(side > 0 ? target + 0.25 : cluster + 1, side > 0 ? cluster - 1 : target - 0.25, target)).Reason;
			Check(tw == "TARGET", S(side) + " GX: the swing target closes the position (" + tw + ")");
			var fb = Gx12(Math.Abs(target - cluster));
			var pf = Open12(fb, side, 2, cluster, structural, side > 0 ? "PS12LE" : "PS12SE");
			string why = fb.Manage(pf, Bar12(cluster + 1, cluster - 1, cluster, 15, 55)).Reason;
			Check(why == "FLATBY", S(side) + " GX: flat by 15:55 ET (" + why + ")");

			// HL variant: planned entry = HL close, target distance = |target - hlClose|.
			double hl = cluster + side * 1;
			var hh = Gx12(Math.Abs(target - hl));
			var ph = Open12(hh, side, 1, hl, structural, side > 0 ? "PS12HLE" : "PS12HSE");
			Check(Near(ph.FinalLevel, target), S(side) + " GX HL variant: target distance from the HL close lands at the swing (" + ph.FinalLevel + ")");
		}
	}
}
