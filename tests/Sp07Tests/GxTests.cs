using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way SP-07's configureGx does: EntryProvided, SingleTarget, FinalTargetUnit Points = |target - trigger|,
// no break-even, no trail, flat by 15:55 ET. Long stop = failure low - 1 tick, short stop = failure high + 1 tick, widened to the cost floor.
static partial class Program
{
	static ExitSession Gx07(double points)
	{
		var e = new ExitSession();
		ExitConfig c = e.Config;
		c.Embedded = true;
		c.InitialStop = EInitialStop.EntryProvided;
		c.TargetMode = ETargetMode.SingleTarget; c.T1Value = 0;
		c.FinalTargetUnit = ETriggerUnit.Points; c.FinalTargetValue = points;
		c.BreakEven = EBreakEven.Off; c.TrailMode = ETrailMode.None;
		c.SessionExit = ESessionExit.FlatBy; c.FlatByHHMM = 1555; c.MaxHoldDays = 0;
		c.TimeStopBars = 0; c.TimeStopMinutes = 0; c.NewsExitMinutes = 0;
		c.SingleLotMode = ESingleLotMode.ExitAtT1;
		e.Start(new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 14, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
		return e;
	}

	static ExitBar Bar07(double high, double low, double close, int hh = 11, int mm = 0)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = new DateTime(2024, 6, 3, hh, mm, 0), MinutesToNews = double.NaN, TrailLow = double.NaN, TrailHigh = double.NaN };
	}

	static ExitPosition Open07(ExitSession e, int side, int q, double entry, double stop)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, side > 0 ? "SP07LE" : "SP07SE", new DateTime(2024, 6, 3, 10, 30, 0), 0);
		return p;
	}

	static void Gx()
	{
		foreach (int side in new[] { +1, -1 })
		{
			// Long: failure low 5005.5, HL high 5013 -> trigger 5013.25, stop 5005.25, W 10 -> target 5023.25.
			double trigger = side > 0 ? 5013.25 : 4996.75;
			double failExt = side > 0 ? 5005.5 : 5004.5;
			double structural = _Sp07Rules.StructuralStop(side, failExt, Tick);
			double stop = _Sp07Rules.Widen(side, trigger, structural, 14 * Tick);
			double target = _Sp07Rules.Target(side, trigger, 1.0, 10);
			Check(Near(stop, side > 0 ? 5005.25 : 5004.75), S(side) + " stop: failure extreme -/+ 1 tick, wider than the 14-tick floor");
			var e = Gx07(Math.Abs(target - trigger));
			var p = Open07(e, side, 2, trigger, stop);
			Check(Near(p.FinalLevel, target), S(side) + " GX target: SingleTarget in Points lands at trigger +/- 1.0 W (" + p.FinalLevel + ")");
			Check(p.T1Qty == 0 && double.IsNaN(p.T1Level), S(side) + " GX: no T1 / partial");
			Check(Near(p.Stop, stop), S(side) + " GX stop: EntryProvided stop " + stop);
			// A tight structural stop is widened to the 14-tick floor.
			double tightExt = trigger - side * 1.5 + side * Tick;
			double tight = _Sp07Rules.StructuralStop(side, tightExt, Tick), widened = _Sp07Rules.Widen(side, trigger, tight, 14 * Tick);
			Check(Near(widened, trigger - side * 3.5), S(side) + " floor: a 1.5-point stop widens to 14 ticks (" + widened + ")");
			// No break-even / trail.
			var n = Gx07(Math.Abs(target - trigger));
			var pn = Open07(n, side, 2, trigger, stop);
			n.Manage(pn, Bar07(side > 0 ? trigger + 8 : trigger + 0.5, side > 0 ? trigger - 0.5 : trigger - 8, trigger + side * 7));
			Check(Near(pn.Stop, stop) && pn.Open, S(side) + " GX: no break-even or trail (stop " + pn.Stop + ")");
			var t = Gx07(Math.Abs(target - trigger));
			var pt = Open07(t, side, 2, trigger, stop);
			string tw = t.Manage(pt, Bar07(side > 0 ? target + 0.25 : trigger + 0.5, side > 0 ? trigger - 0.5 : target - 0.25, target)).Reason;
			Check(tw == "TARGET", S(side) + " GX: the 1.0 W target closes the position (" + tw + ")");
			var st = Gx07(Math.Abs(target - trigger));
			var ps = Open07(st, side, 2, trigger, stop);
			string sw = st.Manage(ps, Bar07(side > 0 ? trigger + 0.5 : stop + 0.5, side > 0 ? stop - 0.5 : trigger - 0.5, side > 0 ? stop - 0.25 : stop + 0.25)).Reason;
			Check(sw != null && sw.Contains("STOP") && !ps.Open, S(side) + " GX: the stop closes the position (" + sw + ")");
			var fb = Gx07(Math.Abs(target - trigger));
			var pf = Open07(fb, side, 2, trigger, stop);
			Check(fb.Manage(pf, Bar07(trigger + 0.5, trigger - 0.5, trigger, 15, 30)).Reason == null, S(side) + " GX: still open at 15:30 ET");
			string why = fb.Manage(pf, Bar07(trigger + 0.5, trigger - 0.5, trigger, 15, 55)).Reason;
			Check(why == "FLATBY", S(side) + " GX: flat by 15:55 ET (" + why + ")");
		}
	}
}
