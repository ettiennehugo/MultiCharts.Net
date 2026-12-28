using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way PS-21's configureGx does: EntryProvided, SingleTarget, FinalTargetUnit Points = TargetR x R,
// no BE, no trail, flat by 15:55 ET. The stop is the level -/+ 1 tick, widened to the cost floor.
static partial class Program
{
	static ExitSession Gx21(double points)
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

	static ExitBar Bar21(double high, double low, double close, int hh = 10, int mm = 30)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = new DateTime(2024, 6, 3, hh, mm, 0), MinutesToNews = double.NaN, TrailLow = double.NaN, TrailHigh = double.NaN };
	}

	static ExitPosition Open21(ExitSession e, int side, int q, double entry, double stop)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, side > 0 ? "PS21LE" : "PS21SE", new DateTime(2024, 6, 3, 10, 6, 0), 0);
		return p;
	}

	static void Gx()
	{
		foreach (int side in new[] { +1, -1 })
		{
			// Level 5000: long entry 5005 (rejection close), stop 4999.75 (5.25 points, beyond the 14-tick floor); short entry 4995, stop 5000.25.
			double lv = 5000, entry = side > 0 ? 5005 : 4995;
			double structural = _Ps21Rules.StopLevel(side, lv, 1, Tick), stop = _Ps21Rules.Widen(side, entry, structural, 14 * Tick);
			Check(Near(stop, side > 0 ? 4999.75 : 5000.25), S(side) + " stop: the level -/+ 1 tick, not widened (" + stop + ")");
			double pts = _Ps21Rules.TargetDistance(entry, stop, 1.0), target = _Ps21Rules.Target(side, entry, stop, 1.0);
			Check(Near(pts, 5.25) && Near(target, side > 0 ? 5010.25 : 4989.75), S(side) + " target: 1 R = 5.25 points from the entry");
			var e = Gx21(pts);
			var p = Open21(e, side, 2, entry, stop);
			Check(Near(p.FinalLevel, target), S(side) + " GX target: SingleTarget in Points lands at 1 R (" + p.FinalLevel + ")");
			Check(p.T1Qty == 0 && double.IsNaN(p.T1Level), S(side) + " GX target: no T1 / partial (whole position)");
			Check(Near(p.Stop, stop), S(side) + " GX stop: the EntryProvided stop " + stop);
			// A rejection close 1.25 points beyond the level: the 1.5-point stop arrives widened to the 14-tick floor (3.5), so 1 R = 3.5.
			double ne = side > 0 ? 5001.25 : 4998.75, tight = _Ps21Rules.StopLevel(side, lv, 1, Tick), widened = _Ps21Rules.Widen(side, ne, tight, 14 * Tick);
			var w = Gx21(_Ps21Rules.TargetDistance(ne, widened, 1.0));
			var pw = Open21(w, side, 1, ne, widened);
			Check(Near(Math.Abs(ne - tight), 1.5) && Near(pw.Stop, ne - side * 3.5) && Near(pw.FinalLevel, ne + side * 3.5), S(side) + " GX floor: the 1.5-point stop arrives widened to 14 ticks; the 1 R target follows the widened stop (" + pw.Stop + " / " + pw.FinalLevel + ")");
			// No break-even / trail: a run most of the way to the target leaves the stop.
			var n = Gx21(pts);
			var pn = Open21(n, side, 2, entry, stop);
			n.Manage(pn, Bar21(side > 0 ? entry + 4.5 : entry + 0.5, side > 0 ? entry - 0.5 : entry - 4.5, side > 0 ? entry + 4 : entry - 4));
			Check(Near(pn.Stop, stop) && pn.Open, S(side) + " GX: no break-even or trail after a 4.5-point run (stop " + pn.Stop + ")");
			// The target fills at 1 R.
			var t = Gx21(pts);
			var pt = Open21(t, side, 2, entry, stop);
			string tw = t.Manage(pt, Bar21(side > 0 ? target + 0.25 : entry + 0.5, side > 0 ? entry - 0.5 : target - 0.25, target)).Reason;
			Check(tw == "TARGET", S(side) + " GX: the 1 R target closes the whole position (" + tw + ")");
			// The stop.
			var st = Gx21(pts);
			var ps = Open21(st, side, 2, entry, stop);
			string sw = st.Manage(ps, Bar21(side > 0 ? entry + 0.5 : stop + 0.5, side > 0 ? stop - 0.5 : entry - 0.5, side > 0 ? stop - 0.25 : stop + 0.25)).Reason;
			Check(sw != null && sw.Contains("STOP") && !ps.Open, S(side) + " GX: a run through the level stop closes the position (" + sw + ")");
			// Flat by 15:55 ET.
			var fb = Gx21(pts);
			var pf = Open21(fb, side, 2, entry, stop);
			Check(fb.Manage(pf, Bar21(entry + 0.5, entry - 0.5, entry, 15, 30)).Reason == null, S(side) + " GX: still open at 15:30 ET");
			string why = fb.Manage(pf, Bar21(entry + 0.5, entry - 0.5, entry, 15, 55)).Reason;
			Check(why == "FLATBY", S(side) + " GX: flat by 15:55 ET (" + why + ")");
		}
	}
}
