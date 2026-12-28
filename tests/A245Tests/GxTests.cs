using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way A2-45's configureGx does (spec 24 section 5): ScaleOutThenRunner in Points, T1 = T1ScalePct of q at
// E_n -/+ 1 tick, the runner at E_f -/+ 1 tick, ExitAtT1 for a 1-lot q, break-even (offset 0) after T1, no trail, flat by 15:55 ET, no time stop.
static partial class Program
{
	static ExitSession Gx45(double t1Points, double runnerPoints, double scalePct)
	{
		var e = new ExitSession();
		ExitConfig c = e.Config;
		c.Embedded = true;
		c.InitialStop = EInitialStop.EntryProvided;
		c.TargetMode = ETargetMode.ScaleOutThenRunner; c.T1Mode = ET1Mode.Trigger;
		c.T1Unit = ETriggerUnit.Points; c.T1Value = t1Points; c.T1ScalePct = scalePct;
		c.FinalTargetUnit = ETriggerUnit.Points; c.FinalTargetValue = runnerPoints;
		c.SingleLotMode = ESingleLotMode.ExitAtT1;
		c.BreakEven = EBreakEven.AfterT1; c.BreakEvenOffsetTicks = 0;
		c.TrailMode = ETrailMode.None;
		c.SessionExit = ESessionExit.FlatBy; c.FlatByHHMM = 1555; c.MaxHoldDays = 0;
		c.TimeStopBars = 0; c.TimeStopMinutes = 0; c.NewsExitMinutes = 0;
		e.Start(new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 14, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
		return e;
	}

	static ExitBar Bar45(double high, double low, double close, int hh = 10, int mm = 30)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = new DateTime(2024, 6, 3, hh, mm, 0), MinutesToNews = double.NaN, TrailLow = double.NaN, TrailHigh = double.NaN };
	}

	static ExitPosition Open45(ExitSession e, int side, int q, double entry, double stop)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, side > 0 ? "A245LE" : "A245SE", new DateTime(2024, 6, 3, 10, 16, 0), 0);
		return p;
	}

	static void Gx()
	{
		foreach (int side in new[] { +1, -1 })
		{
			// Shelf [5006, 5010] above a 5000 close (short: [4990, 4994] below): T1 at E_n -/+ 1 tick, runner at E_f -/+ 1 tick; stop 4 points + 1 tick away.
			double entry = 5000, near = side > 0 ? 5006 : 4994, far = side > 0 ? 5010 : 4990;
			double t1 = _A245Rules.Target(side, near, 1, Tick), runner = _A245Rules.Target(side, far, 1, Tick), stop = entry - side * 4.25;
			double t1Pts = Math.Abs(t1 - entry), runPts = Math.Abs(runner - entry);
			Check(Near(t1Pts, 5.75) && Near(runPts, 9.75), S(side) + " GX distances: T1 5.75 points, runner 9.75 points");

			var e = Gx45(t1Pts, runPts, 0.60);
			var p = Open45(e, side, 5, entry, stop);
			Check(Near(p.T1Level, t1) && Near(p.FinalLevel, runner), S(side) + " GX levels: T1 at " + p.T1Level + " (E_n -/+ 1 tick), runner at " + p.FinalLevel + " (E_f -/+ 1 tick)");
			Check(p.T1Qty == 3 && Near(p.Stop, stop), S(side) + " GX: T1ScalePct 0.60 of q 5 = 3 lots at T1 (" + p.T1Qty + "), EntryProvided stop " + p.Stop);
			Check(Gx45(t1Pts, runPts, 0.50) != null && Open45(Gx45(t1Pts, runPts, 0.50), side, 5, entry, stop).T1Qty == 2, S(side) + " GX: the 0.50 sweep cell closes 2 of 5 at T1");
			Check(Open45(Gx45(t1Pts, runPts, 0.60), side, 2, entry, stop).T1Qty == 1, S(side) + " GX: q 2 closes 1 lot at T1 and runs 1");
			Check(Open45(Gx45(t1Pts, runPts, 0.60), side, 1, entry, stop).T1Qty == 1, S(side) + " GX: a 1-lot q exits at T1 (SingleLotMode ExitAtT1)");

			// T1 fills, then the stop moves to the entry (break-even after T1, offset 0); the runner keeps going.
			var s1 = e.Manage(p, Bar45(side > 0 ? t1 + 0.25 : entry + 0.5, side > 0 ? entry - 0.5 : t1 - 0.25, side > 0 ? t1 : t1));
			Check(p.T1Filled && p.Open, S(side) + " GX: T1 fills and the runner stays open (" + s1.Reason + ")");
			e.Manage(p, Bar45(side > 0 ? t1 : entry - 1, side > 0 ? entry + 1 : t1, side > 0 ? entry + 3 : entry - 3, 10, 31));
			Check(Near(p.Stop, entry), S(side) + " GX: after T1 the stop is at the entry (" + p.Stop + ")");
			string r = e.Manage(p, Bar45(side > 0 ? runner + 0.25 : entry - 3, side > 0 ? entry + 3 : runner - 0.25, runner, 10, 32)).Reason;
			Check(r == "TARGET" && !p.Open, S(side) + " GX: the runner closes at the far edge - 1 tick (" + r + ")");

			// Before T1: no break-even; flat by 15:55 ET.
			var f = Gx45(t1Pts, runPts, 0.60);
			var pf = Open45(f, side, 2, entry, stop);
			f.Manage(pf, Bar45(side > 0 ? entry + 5 : entry + 0.5, side > 0 ? entry - 0.5 : entry - 5, entry + side * 4));
			Check(Near(pf.Stop, stop) && pf.Open && !pf.T1Filled, S(side) + " GX: no break-even before T1 (stop " + pf.Stop + ")");
			Check(f.Manage(pf, Bar45(entry + 0.5, entry - 0.5, entry, 15, 30)).Reason == null, S(side) + " GX: still open at 15:30 ET (no time stop)");
			string why = f.Manage(pf, Bar45(entry + 0.5, entry - 0.5, entry, 15, 55)).Reason;
			Check(why == "FLATBY", S(side) + " GX: flat by 15:55 ET (" + why + ")");

			// The stop.
			var st = Gx45(t1Pts, runPts, 0.60);
			var ps = Open45(st, side, 2, entry, stop);
			string sr = st.Manage(ps, Bar45(side > 0 ? entry + 0.5 : stop + 0.25, side > 0 ? stop - 0.25 : entry - 0.5, side > 0 ? stop : stop)).Reason;
			Check(!ps.Open && sr != null && sr.Contains("STOP"), S(side) + " GX: the stop closes the whole position (" + sr + ")");
		}
	}
}
