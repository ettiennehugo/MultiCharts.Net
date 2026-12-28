using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way PS-11's configureGx does: EntryProvided, SingleTarget, FinalTargetUnit Points = |target - trigger|,
// no BE, no trail, flat by 15:55 ET.
static partial class Program
{
	static ExitSession Gx11(double points)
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

	static ExitBar Bar11(double high, double low, double close, int hh = 11, int mm = 30)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = new DateTime(2024, 6, 3, hh, mm, 0), MinutesToNews = double.NaN, TrailLow = double.NaN, TrailHigh = double.NaN };
	}

	static ExitPosition Open11(ExitSession e, int side, int q, double entry, double stop, string name)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, name, new DateTime(2024, 6, 3, 11, 11, 0), 0);
		return p;
	}

	static void Gx()
	{
		foreach (int side in new[] { -1, +1 })
		{
			// short: trigger 5003.75, hiRef 5010 -> stop 5010.25; target POC 5000. long mirror around 5000.
			double trigger = side < 0 ? 5003.75 : 4996.25;
			double refPx = side < 0 ? 5010 : 4990;
			double structural = _Ps11Rules.StructuralStop(side, refPx, Tick);
			double target = 5000;
			var e = Gx11(Math.Abs(target - trigger));
			var p = Open11(e, side, 2, trigger, structural, side > 0 ? "PS11LE" : "PS11SE");
			Check(Near(p.FinalLevel, target), S(side) + " GX target: SingleTarget in Points lands at the developing POC (" + p.FinalLevel + ")");
			Check(p.T1Qty == 0 && double.IsNaN(p.T1Level), S(side) + " GX target: no T1 / partial");
			Check(Near(p.Stop, structural), S(side) + " GX stop: EntryProvided at the setup extreme +/- 1 tick (" + p.Stop + ")");
			var n = Gx11(Math.Abs(target - trigger));
			var pn = Open11(n, side, 2, trigger, structural, side > 0 ? "PS11LE" : "PS11SE");
			n.Manage(pn, Bar11(trigger + 1, trigger - 1, trigger + side * 0.5));
			Check(Near(pn.Stop, structural) && pn.Open, S(side) + " GX: no break-even or trail");
			var t = Gx11(Math.Abs(target - trigger));
			var pt = Open11(t, side, 2, trigger, structural, side > 0 ? "PS11LE" : "PS11SE");
			string tw = t.Manage(pt, Bar11(side > 0 ? target + 0.25 : trigger + 0.5, side > 0 ? trigger - 0.5 : target - 0.25, target)).Reason;
			Check(tw == "TARGET", S(side) + " GX: the POC target closes the position (" + tw + ")");
			var st = Gx11(Math.Abs(target - trigger));
			var ps = Open11(st, side, 2, trigger, structural, side > 0 ? "PS11LE" : "PS11SE");
			string sw = st.Manage(ps, Bar11(side < 0 ? structural + 0.25 : trigger + 0.5, side < 0 ? trigger - 0.5 : structural - 0.25, structural)).Reason;
			Check(sw == "STOP", S(side) + " GX: the structural stop closes the position (" + sw + ")");
			var fb = Gx11(Math.Abs(target - trigger));
			var pf = Open11(fb, side, 2, trigger, structural, side > 0 ? "PS11LE" : "PS11SE");
			string why = fb.Manage(pf, Bar11(trigger + 0.5, trigger - 0.5, trigger, 15, 55)).Reason;
			Check(why == "FLATBY", S(side) + " GX: flat by 15:55 ET (" + why + ")");

			// Floor widening: GX widens the EntryProvided stop to the floor from the entry when shorter.
			double tight = trigger - side * 0.5;
			var fl = Gx11(Math.Abs(target - trigger));
			var pfl = Open11(fl, side, 2, trigger, tight, side > 0 ? "PS11LE" : "PS11SE");
			Check(side < 0 ? pfl.Stop > trigger : pfl.Stop < trigger, S(side) + " GX stop: a stop inside the floor is moved beyond the entry (" + pfl.Stop + ")");
		}
	}
}
