using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way A2-30's configureGx does: EntryProvided, ScaleOutThenRunner with T1 (50%) and the final
// target in Points, the SingleTarget fallback (G8), no BE, no trail, flat by 15:55 ET, and the back-inside exit through Invalidate.
static partial class Program
{
	static ExitSession Gx30(bool scale, double t1Points, double finalPoints, int floorTicks = 0)
	{
		var e = new ExitSession();
		ExitConfig c = e.Config;
		c.Embedded = true;
		c.InitialStop = EInitialStop.EntryProvided;
		c.TargetMode = scale ? ETargetMode.ScaleOutThenRunner : ETargetMode.SingleTarget;
		c.T1Unit = ETriggerUnit.Points; c.T1Value = scale ? t1Points : 0; c.T1ScalePct = _A230Rules.T1Scale;
		c.FinalTargetUnit = ETriggerUnit.Points; c.FinalTargetValue = finalPoints;
		c.BreakEven = EBreakEven.Off; c.TrailMode = ETrailMode.None;
		c.SessionExit = ESessionExit.FlatBy; c.FlatByHHMM = 1555;   // the host sets -1; GX resolves it to 15:55 ET on the chart c.MaxHoldDays = 0;
		c.TimeStopBars = 0; c.TimeStopMinutes = 0; c.NewsExitMinutes = 0;
		c.SingleLotMode = ESingleLotMode.ExitAtT1;
		e.Start(new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = floorTicks, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
		return e;
	}

	static ExitBar Bar30(double high, double low, double close, int hh = 11, int mm = 0, bool invalidate = false)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = new DateTime(2024, 6, 3, hh, mm, 0), MinutesToNews = double.NaN, TrailLow = double.NaN, TrailHigh = double.NaN, Invalidate = invalidate };
	}

	static ExitPosition Open30(ExitSession e, int side, int q, double entry, double stop)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, side > 0 ? "A230LE" : "A230SE", new DateTime(2024, 6, 3, 10, 51, 0), 0);
		return p;
	}

	static void Gx()
	{
		foreach (int side in new[] { +1, -1 })
		{
			// Balance lo 5000, hi 5020, W 20. Long entry 5022, stop 5015, T1 5030, target 5040. Short mirror: entry 4998, stop 5005, T1 4990, target 4980.
			double lo = 5000, hi = 5020, w = 20;
			double entry = side > 0 ? 5022 : 4998;
			double stop = _A230Rules.StructuralStop(side, entry, lo, hi, w, 0.25, 1.0, 10);
			double t1 = _A230Rules.T1(side, lo, hi, w, 0.5), tg = _A230Rules.FinalTarget(side, lo, hi, w, 1.0);
			var e = Gx30(true, Math.Abs(t1 - entry), Math.Abs(tg - entry));
			var p = Open30(e, side, 2, entry, stop);
			Check(Near(p.Stop, stop), S(side) + " GX stop: the EntryProvided stop " + stop + " (" + p.Stop + ")");
			Check(Near(p.T1Level, t1), S(side) + " GX T1 in Points lands at 0.5 x range from the broken edge (" + p.T1Level + ")");
			Check(p.T1Qty == 1, S(side) + " GX T1 closes 50% of a 2-lot position (" + p.T1Qty + ")");
			Check(Near(p.FinalLevel, tg), S(side) + " GX final target in Points lands at 1.0 x range (" + p.FinalLevel + ")");
			// T1 fill.
			bool r1 = e.Manage(p, Bar30(side > 0 ? t1 + 0.25 : entry + 0.5, side > 0 ? entry - 0.5 : t1 - 0.25, t1)).SendT1;
			Check(r1 && p.T1Filled && p.Open, S(side) + " GX: T1 fills and the runner stays open (" + r1 + ")");
			string r2 = e.Manage(p, Bar30(side > 0 ? tg + 0.25 : entry + 0.5, side > 0 ? entry - 0.5 : tg - 0.25, tg)).Reason;
			Check(r2 == "TARGET" && !p.Open, S(side) + " GX: the final target closes the runner (" + r2 + ")");
			// Stop.
			var es = Gx30(true, Math.Abs(t1 - entry), Math.Abs(tg - entry));
			var ps = Open30(es, side, 2, entry, stop);
			string rs = es.Manage(ps, Bar30(side > 0 ? entry + 0.5 : stop + 0.5, side > 0 ? stop - 0.5 : entry - 0.5, stop)).Reason;
			Check(rs != null && rs.Contains("STOP") && !ps.Open, S(side) + " GX: the stop closes the position (" + rs + ")");
			// Back-inside exit through Invalidate.
			var ei = Gx30(true, Math.Abs(t1 - entry), Math.Abs(tg - entry));
			var pi = Open30(ei, side, 2, entry, stop);
			Check(ei.Manage(pi, Bar30(entry + 1, entry - 1, entry + side * 0.5)).Reason == null && pi.Open, S(side) + " GX: no exit without Invalidate");
			string ri = ei.Manage(pi, Bar30(entry + 1, entry - 1, entry, 11, 5, _A230Rules.BackInside(5010, lo, hi))).Reason;
			Check(ri == "INVALIDATE" && !pi.Open, S(side) + " GX: a 5-minute close back inside exits at market (INVALIDATE) (" + ri + ")");
			// Flat by 15:55 ET.
			var ef = Gx30(true, Math.Abs(t1 - entry), Math.Abs(tg - entry));
			var pf = Open30(ef, side, 2, entry, stop);
			Check(ef.Manage(pf, Bar30(entry + 0.5, entry - 0.5, entry, 15, 54)).Reason == null, S(side) + " GX: still open at 15:54 ET");
			string rf = ef.Manage(pf, Bar30(entry + 0.5, entry - 0.5, entry, 15, 55)).Reason;
			Check(rf == "FLATBY", S(side) + " GX: flat by 15:55 ET (" + rf + ")");
			// Single-target fallback when T1 is not beyond the entry (G8).
			double late = side > 0 ? 5031 : 4989;
			var eg = Gx30(false, 0, Math.Abs(tg - late));
			var pg = Open30(eg, side, 2, late, _A230Rules.StructuralStop(side, late, lo, hi, w, 0.25, 1.0, 20));
			Check(pg.T1Qty == 0 && Near(pg.FinalLevel, tg), S(side) + " GX fallback: SingleTarget at the final target, no T1 (" + pg.FinalLevel + ")");
			// 1-lot: ExitAtT1.
			var e1 = Gx30(true, Math.Abs(t1 - entry), Math.Abs(tg - entry));
			var p1 = Open30(e1, side, 1, entry, stop);
			string r3 = e1.Manage(p1, Bar30(side > 0 ? t1 + 0.25 : entry + 0.5, side > 0 ? entry - 0.5 : t1 - 0.25, t1)).Reason;
			Check(!p1.Open, S(side) + " GX: a 1-lot position exits at T1 (" + r3 + ")");
			// Floor widening through GX.
			double tightStop = entry - side * 1;
			var ew = Gx30(true, Math.Abs(t1 - entry), Math.Abs(tg - entry), 14);
			var pw = Open30(ew, side, 2, entry, _A230Rules.Widen(side, entry, tightStop, 14 * Tick));   // exitPlan widens the structural stop to the floor
			Check(Near(pw.Stop, entry - side * 3.5), S(side) + " GX floor: a 1-point stop arrives widened to 14 ticks (" + pw.Stop + ")");
		}
	}
}
