using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way A2-27's configureGx does: EntryProvided, ScaleOutThenRunner with T1 (50%) at the far edge and
// the final target at the far mu in Points, the SingleTarget fallback (G8), no BE, no trail, the 90-minute time stop, flat by 15:55 ET, ExitAtT1.
static partial class Program
{
	static ExitSession Gx27(bool scale, double t1Points, double finalPoints, int timeStop = 90)
	{
		var e = new ExitSession();
		ExitConfig c = e.Config;
		c.Embedded = true;
		c.InitialStop = EInitialStop.EntryProvided;
		c.TargetMode = scale ? ETargetMode.ScaleOutThenRunner : ETargetMode.SingleTarget;
		c.T1Unit = ETriggerUnit.Points; c.T1Value = scale ? t1Points : 0; c.T1ScalePct = _A227Rules.T1Scale;
		c.FinalTargetUnit = ETriggerUnit.Points; c.FinalTargetValue = finalPoints;
		c.BreakEven = EBreakEven.Off; c.TrailMode = ETrailMode.None;
		c.SessionExit = ESessionExit.FlatBy; c.FlatByHHMM = 1555;   // the host sets -1; GX resolves it to 15:55 ET on the chart
		c.MaxHoldDays = 0;
		c.TimeStopBars = 0; c.TimeStopMinutes = timeStop; c.NewsExitMinutes = 0;
		c.SingleLotMode = ESingleLotMode.ExitAtT1;
		e.Start(new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 0, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
		return e;
	}

	static ExitBar Bar27(double high, double low, double close, int hh = 11, int mm = 0)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = new DateTime(2024, 6, 3, hh, mm, 0), MinutesToNews = double.NaN, TrailLow = double.NaN, TrailHigh = double.NaN };
	}

	static ExitPosition Open27(ExitSession e, int side, int q, double entry, double stop, int hh = 10, int mm = 0)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, side > 0 ? "A227LE" : "A227SE", new DateTime(2024, 6, 3, hh, mm, 0), 0);
		return p;
	}

	static void Gx()
	{
		foreach (int side in new[] { +1, -1 })
		{
			// Long: mu1 5000, E1 5002, E2 5009, mu2 5012; entry 5004, stop 5002. Short mirror: entry 5008, stop 5010, T1 E1 5002, target mu1 5000.
			double entry = side > 0 ? 5004 : 5008;
			double stop = _A227Rules.StructuralStop(side, entry, side > 0 ? 5000 : 5012, Tick, 1.0, 2);
			double t1 = side > 0 ? 5009 : 5002, tg = side > 0 ? 5012 : 5000;
			var e = Gx27(true, Math.Abs(t1 - entry), Math.Abs(tg - entry));
			var p = Open27(e, side, 2, entry, stop);
			Check(Near(p.Stop, stop), S(side) + " GX stop: the EntryProvided stop " + stop + " (" + p.Stop + ")");
			Check(Near(p.T1Level, t1), S(side) + " GX T1 in Points lands at the far edge (" + p.T1Level + ")");
			Check(p.T1Qty == 1, S(side) + " GX T1 closes 50% of a 2-lot position (" + p.T1Qty + ")");
			Check(Near(p.FinalLevel, tg), S(side) + " GX final target in Points lands at the far mu (" + p.FinalLevel + ")");
			bool r1 = e.Manage(p, Bar27(side > 0 ? t1 + 0.25 : entry + 0.5, side > 0 ? entry - 0.5 : t1 - 0.25, t1)).SendT1;
			Check(r1 && p.T1Filled && p.Open, S(side) + " GX: T1 fills and the runner stays open (" + r1 + ")");
			Check(Near(p.Stop, stop), S(side) + " GX: no break-even after T1 (" + p.Stop + ")");
			string r2 = e.Manage(p, Bar27(side > 0 ? tg + 0.25 : entry + 0.5, side > 0 ? entry - 0.5 : tg - 0.25, tg)).Reason;
			Check(r2 == "TARGET" && !p.Open, S(side) + " GX: the final target closes the runner (" + r2 + ")");

			// Stop.
			var es = Gx27(true, Math.Abs(t1 - entry), Math.Abs(tg - entry));
			var ps = Open27(es, side, 2, entry, stop);
			string rs = es.Manage(ps, Bar27(side > 0 ? entry + 0.5 : stop + 0.5, side > 0 ? stop - 0.5 : entry - 0.5, stop)).Reason;
			Check(rs != null && rs.Contains("STOP") && !ps.Open, S(side) + " GX: the stop closes the position (" + rs + ")");

			// Time stop 90 minutes after the 10:00 fill.
			var et = Gx27(true, Math.Abs(t1 - entry), Math.Abs(tg - entry));
			var pt = Open27(et, side, 2, entry, stop);
			Check(et.Manage(pt, Bar27(entry + 0.5, entry - 0.5, entry, 11, 29)).Reason == null && pt.Open, S(side) + " GX: still open 89 minutes after the fill");
			string rt = et.Manage(pt, Bar27(entry + 0.5, entry - 0.5, entry, 11, 30)).Reason;
			Check(rt != null && !pt.Open, S(side) + " GX: the 90-minute time stop exits (" + rt + ")");

			// Flat by 15:55 ET (time stop off).
			var ef = Gx27(true, Math.Abs(t1 - entry), Math.Abs(tg - entry), 0);
			var pf = Open27(ef, side, 2, entry, stop);
			Check(ef.Manage(pf, Bar27(entry + 0.5, entry - 0.5, entry, 15, 54)).Reason == null, S(side) + " GX: still open at 15:54 ET");
			string rf = ef.Manage(pf, Bar27(entry + 0.5, entry - 0.5, entry, 15, 55)).Reason;
			Check(rf == "FLATBY", S(side) + " GX: flat by 15:55 ET (" + rf + ")");

			// Single-target fallback when the far edge is not beyond the entry (G8).
			double late = side > 0 ? 5009.5 : 5001.5;
			var eg = Gx27(false, 0, Math.Abs(tg - late));
			var pg = Open27(eg, side, 2, late, _A227Rules.StructuralStop(side, late, side > 0 ? 5000 : 5012, Tick, 1.0, 20));
			Check(pg.T1Qty == 0 && Near(pg.FinalLevel, tg), S(side) + " GX fallback: SingleTarget at the far mu, no T1 (" + pg.FinalLevel + ")");

			// 1-lot: ExitAtT1 exits at the far edge, not the far mu.
			var e1 = Gx27(true, Math.Abs(t1 - entry), Math.Abs(tg - entry));
			var p1 = Open27(e1, side, 1, entry, stop);
			string r3 = e1.Manage(p1, Bar27(side > 0 ? t1 + 0.25 : entry + 0.5, side > 0 ? entry - 0.5 : t1 - 0.25, t1)).Reason;
			Check(!p1.Open, S(side) + " GX: a 1-lot position exits at T1, the far edge (" + r3 + ")");
		}
	}
}
