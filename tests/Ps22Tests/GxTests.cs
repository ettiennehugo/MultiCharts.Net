using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way PS-22's configureGx does: EntryProvided, SingleTarget, FinalTargetUnit RMultiple = TargetR,
// no BE, no trail, flat by 15:55 ET. R is measured from the planned entry (the qualifying 5-minute close) to the cost-floor-widened bar stop.
static partial class Program
{
	static ExitSession Gx22(double targetR)
	{
		var e = new ExitSession();
		ExitConfig c = e.Config;
		c.Embedded = true;
		c.InitialStop = EInitialStop.EntryProvided;
		c.TargetMode = ETargetMode.SingleTarget; c.T1Value = 0;
		c.FinalTargetUnit = ETriggerUnit.RMultiple; c.FinalTargetValue = targetR;
		c.BreakEven = EBreakEven.Off; c.TrailMode = ETrailMode.None;
		c.SessionExit = ESessionExit.FlatBy; c.FlatByHHMM = 1555; c.MaxHoldDays = 0;
		c.TimeStopBars = 0; c.TimeStopMinutes = 0; c.NewsExitMinutes = 0;
		e.Start(new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 14, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
		return e;
	}

	static ExitBar Bar22(double high, double low, double close, int hh = 10, int mm = 30)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = new DateTime(2024, 6, 3, hh, mm, 0), MinutesToNews = double.NaN, TrailLow = double.NaN, TrailHigh = double.NaN };
	}

	static ExitPosition Open22(ExitSession e, int side, int q, double entry, double stop)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, side > 0 ? "PS22LE" : "PS22SE", new DateTime(2024, 6, 3, 10, 1, 0), 0);
		return p;
	}

	static void Gx()
	{
		foreach (int side in new[] { +1, -1 })
		{
			// A wide rejection bar: long low 5000 (short high 5012), close 5006 -> stop 1 tick beyond the extreme, R = 6.25 (wider than the 14-tick floor).
			double entry = 5006, ext = side > 0 ? 5000 : 5012;
			double stop = _Ps22Rules.Widen(side, entry, _Ps22Rules.BarStop(side, ext, ext, 1, Tick), 14 * Tick);
			Check(Near(stop, entry - side * 6.25), S(side) + " stop: bar extreme -/+ 1 tick, not widened (" + stop + ")");
			foreach (double tr in new[] { 1.0, 1.5 })
			{
				var e = Gx22(tr);
				var p = Open22(e, side, 2, entry, stop);
				double jt = _Ps22Rules.Target(side, entry, stop, tr), onTick = side > 0 ? Math.Ceiling(jt / Tick - 1e-9) * Tick : Math.Floor(jt / Tick + 1e-9) * Tick;
				Check(Near(jt, entry + side * tr * 6.25) && Near(p.FinalLevel, onTick), S(side) + " GX target: SingleTarget at entry +/- " + tr + " x R (journal " + jt + "), on the tick grid away from the entry (" + p.FinalLevel + ")");
				Check(p.T1Qty == 0 && double.IsNaN(p.T1Level), S(side) + " GX target " + tr + ": no T1 / partial (whole position)");
				Check(Near(p.Stop, stop), S(side) + " GX stop: the EntryProvided stop " + stop);
			}
			// A narrow rejection bar: the bar stop is 2.75 points away; exitPlan hands GX the cost-floor-widened stop (14 ticks = 3.5) and R follows it.
			double tight = _Ps22Rules.BarStop(side, side > 0 ? 5003.5 : 5008.5, side > 0 ? 5003.5 : 5008.5, 1, Tick);
			double widened = _Ps22Rules.Widen(side, entry, tight, 14 * Tick);
			var w = Gx22(1.0);
			var pw = Open22(w, side, 1, entry, widened);
			Check(Near(Math.Abs(entry - tight), 2.75) && Near(pw.Stop, entry - side * 3.5), S(side) + " GX floor: the 2.75-point bar stop arrives widened to 14 ticks (" + pw.Stop + ")");
			Check(Near(pw.FinalLevel, entry + side * 3.5) && Near(pw.FinalLevel, _Ps22Rules.Target(side, entry, widened, 1.0)), S(side) + " GX target: 1.0 x the widened R (3.5), the same as the journal target (" + pw.FinalLevel + ")");
			// No break-even / trail: a bar that runs 0.9 R in favour leaves the stop where it was.
			var n = Gx22(1.0);
			var pn = Open22(n, side, 2, entry, stop);
			n.Manage(pn, Bar22(side > 0 ? entry + 5.75 : entry + 0.5, side > 0 ? entry - 0.5 : entry - 5.75, side > 0 ? entry + 5 : entry - 5));
			Check(Near(pn.Stop, stop) && pn.Open, S(side) + " GX: no break-even or trail after a 0.9 R run (stop " + pn.Stop + ")");
			// The target fills at 1 R.
			var t = Gx22(1.0);
			var pt = Open22(t, side, 2, entry, stop);
			string tw = t.Manage(pt, Bar22(side > 0 ? entry + 6.5 : entry + 0.5, side > 0 ? entry - 0.5 : entry - 6.5, side > 0 ? entry + 6.25 : entry - 6.25)).Reason;
			Check(tw == "TARGET", S(side) + " GX: the 1 R target closes the whole position (" + tw + ")");
			// The stop.
			var st = Gx22(1.0);
			var ps = Open22(st, side, 2, entry, stop);
			string sw = st.Manage(ps, Bar22(side > 0 ? entry + 0.5 : entry + 6.5, side > 0 ? entry - 6.5 : entry - 0.5, side > 0 ? entry - 6.25 : entry + 6.25)).Reason;
			Check(sw != null && sw.Contains("STOP") && !ps.Open, S(side) + " GX: a run through the bar stop closes the position (" + sw + ")");
			// Flat by 15:55 ET.
			var fb = Gx22(1.0);
			var pf = Open22(fb, side, 2, entry, stop);
			Check(fb.Manage(pf, Bar22(entry + 0.5, entry - 0.5, entry, 15, 30)).Reason == null, S(side) + " GX: still open at 15:30 ET");
			string why = fb.Manage(pf, Bar22(entry + 0.5, entry - 0.5, entry, 15, 55)).Reason;
			Check(why == "FLATBY", S(side) + " GX: flat by 15:55 ET (" + why + ")");
		}
	}
}
