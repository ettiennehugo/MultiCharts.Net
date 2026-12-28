using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way PS-16's configureGx does: EntryProvided, SingleTarget, FinalTargetUnit Points = |POC - entry|,
// no BE, no trail, flat by 15:55 ET. The stop is the LVN's far edge +/- 1 tick, widened to the cost floor.
static partial class Program
{
	static ExitSession Gx16(double points)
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

	static ExitBar Bar16(double high, double low, double close, int hh = 10, int mm = 30)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = new DateTime(2024, 6, 3, hh, mm, 0), MinutesToNews = double.NaN, TrailLow = double.NaN, TrailHigh = double.NaN };
	}

	static ExitPosition Open16(ExitSession e, int side, int q, double entry, double stop)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, side > 0 ? "PS16LE" : "PS16SE", new DateTime(2024, 6, 3, 10, 6, 0), 0);
		return p;
	}

	static void Gx()
	{
		foreach (int side in new[] { +1, -1 })
		{
			// LVN [4996, 5004]: long entry 5005 (c0), stop 4995.75 (z.low - 1 tick, 9.25 points, wider than the 14-tick floor); short entry 4995, stop 5004.25.
			double zl = 4996, zh = 5004, entry = side > 0 ? 5005 : 4995, poc = side > 0 ? 5011 : 4989;
			double stop = _Ps16Rules.Widen(side, entry, _Ps16Rules.FarStop(side, zl, zh, 1, Tick), 14 * Tick);
			Check(Near(stop, side > 0 ? 4995.75 : 5004.25), S(side) + " stop: beyond the LVN's far edge +/- 1 tick, not widened (" + stop + ")");
			Check(_Ps16Rules.TargetOk(side, entry, poc, Tick), S(side) + " target: the developing POC 6 points beyond the entry");
			var e = Gx16(Math.Abs(poc - entry));
			var p = Open16(e, side, 2, entry, stop);
			Check(Near(p.FinalLevel, poc), S(side) + " GX target: SingleTarget in Points lands on the POC (" + p.FinalLevel + ")");
			Check(p.T1Qty == 0 && double.IsNaN(p.T1Level), S(side) + " GX target: no T1 / partial (whole position)");
			Check(Near(p.Stop, stop), S(side) + " GX stop: the EntryProvided stop " + stop);
			// A narrow LVN [5003, 5004]: the far-edge stop 2.25 points away arrives widened to the 14-tick floor (3.5).
			double nz = side > 0 ? 5003 : 4996, nzh = side > 0 ? 5004 : 4997, ne = side > 0 ? 5005.25 : 4994.75;
			double tight = _Ps16Rules.FarStop(side, nz, nzh, 1, Tick), widened = _Ps16Rules.Widen(side, ne, tight, 14 * Tick);
			var w = Gx16(4);
			var pw = Open16(w, side, 1, ne, widened);
			Check(Near(Math.Abs(ne - tight), 2.5) && Near(pw.Stop, ne - side * 3.5), S(side) + " GX floor: the 2.5-point far-edge stop arrives widened to 14 ticks (" + pw.Stop + ")");
			// No break-even / trail: a run most of the way to the target leaves the stop.
			var n = Gx16(Math.Abs(poc - entry));
			var pn = Open16(n, side, 2, entry, stop);
			n.Manage(pn, Bar16(side > 0 ? entry + 5.5 : entry + 0.5, side > 0 ? entry - 0.5 : entry - 5.5, side > 0 ? entry + 5 : entry - 5));
			Check(Near(pn.Stop, stop) && pn.Open, S(side) + " GX: no break-even or trail after a 5.5-point run (stop " + pn.Stop + ")");
			// The target fills at the POC.
			var t = Gx16(Math.Abs(poc - entry));
			var pt = Open16(t, side, 2, entry, stop);
			string tw = t.Manage(pt, Bar16(side > 0 ? poc + 0.25 : entry + 0.5, side > 0 ? entry - 0.5 : poc - 0.25, poc)).Reason;
			Check(tw == "TARGET", S(side) + " GX: the POC target closes the whole position (" + tw + ")");
			// The stop.
			var st = Gx16(Math.Abs(poc - entry));
			var ps = Open16(st, side, 2, entry, stop);
			string sw = st.Manage(ps, Bar16(side > 0 ? entry + 0.5 : stop + 0.5, side > 0 ? stop - 0.5 : entry - 0.5, side > 0 ? stop - 0.25 : stop + 0.25)).Reason;
			Check(sw != null && sw.Contains("STOP") && !ps.Open, S(side) + " GX: a run through the far-edge stop closes the position (" + sw + ")");
			// Flat by 15:55 ET.
			var fb = Gx16(Math.Abs(poc - entry));
			var pf = Open16(fb, side, 2, entry, stop);
			Check(fb.Manage(pf, Bar16(entry + 0.5, entry - 0.5, entry, 15, 30)).Reason == null, S(side) + " GX: still open at 15:30 ET");
			string why = fb.Manage(pf, Bar16(entry + 0.5, entry - 0.5, entry, 15, 55)).Reason;
			Check(why == "FLATBY", S(side) + " GX: flat by 15:55 ET (" + why + ")");
		}
	}
}
