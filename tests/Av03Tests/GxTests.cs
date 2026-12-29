using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way AV-03's configureGx does: EntryProvided at the widened stop, SingleTarget Points =
// TargetRangeMult x the pinch-period range, no BE, no trail, HoldOvernight with MaxHoldDays = MaxHoldSessions (9), the roll flatten through
// Invalidate (INVALIDATE). FlatByHHMM is the resolved 15:55 ET (the host passes -1). Long and short.
static partial class Program
{
	static ExitSession Gx03(int holdSessions, double targetPoints)
	{
		var e = new ExitSession();
		ExitConfig c = e.Config;
		c.Embedded = true;
		c.InitialStop = EInitialStop.EntryProvided;
		c.TargetMode = ETargetMode.SingleTarget;
		c.FinalTargetUnit = ETriggerUnit.Points; c.FinalTargetValue = targetPoints;
		c.BreakEven = EBreakEven.Off; c.TrailMode = ETrailMode.None;
		c.SessionExit = ESessionExit.HoldOvernight; c.FlatByHHMM = 1555; c.MaxHoldDays = holdSessions;
		c.TimeStopBars = 0; c.TimeStopMinutes = 0; c.NewsExitMinutes = 0;
		c.SingleLotMode = ESingleLotMode.ExitAtT1;
		e.Start(new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 14, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
		return e;
	}

	static ExitBar Bar03(double high, double low, double close, DateTime t, bool invalidate = false)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = t, MinutesToNews = double.NaN, TrailLow = double.NaN, TrailHigh = double.NaN, Invalidate = invalidate };
	}

	static ExitPosition Open03(ExitSession e, bool longSide, int q, double entry, double stop, DateTime fill)
	{
		var p = new ExitPosition();
		e.Open(p, longSide, entry, stop, entry, stop, q, Tick, Bpv, 100000, longSide ? "AV03LE" : "AV03SE", fill, 0);
		return p;
	}

	static void Gx()
	{
		DateTime fill = new DateTime(2024, 6, 3, 10, 1, 0);   // break 2 at the 10:00 ET close; the market entry fills on the next bar
		double upper = 5010, lower = 5007.5, delta = 1.0, range = 10;

		// long plan: stop lower - delta60, floor 14 ticks from the planned entry, target + 2 x range
		double pL = 5012, structL = _Av03Rules.StructuralStop(1, upper, lower, delta);
		double widL = _Av03Rules.Widen(1, pL, structL, 14 * Tick), tgtL = _Av03Rules.Target(1, pL, range, 2.0);
		Check(Near(widL, 5006.5) && Near(tgtL, 5032), "L plan: stop 5006.5 (lower 5007.5 - delta60 1.0, beyond the 14-tick floor), target 5032 (+ 2 x range 10)");
		var e = Gx03(9, Math.Abs(tgtL - pL));
		var p = Open03(e, true, 2, pL, widL, fill);
		Check(Near(p.Stop, 5006.5) && Near(p.FinalLevel, 5032), "GX L: EntryProvided stop " + p.Stop + ", SingleTarget Points = target - planned entry (" + p.FinalLevel + ")");

		// floor widening from the stored m_floorTicks reaches GX
		double tight = _Av03Rules.Widen(1, pL, 5011, 14 * Tick);
		var ef = Gx03(9, 20);
		var pf = Open03(ef, true, 1, pL, tight, fill);
		Check(Near(pf.Stop, 5008.5), "GX L floor: a stop closer than 14 ticks arrives widened to the planned entry - 3.5 (" + pf.Stop + ")");

		// HoldOvernight and MaxHoldDays 9 = 10 sessions counting the entry session
		Check(e.Manage(p, Bar03(pL + 2, pL - 2, pL, new DateTime(2024, 6, 3, 15, 55, 0))).Reason == null, "GX hold: no flatten at the entry day's 15:55 (HoldOvernight)");
		Check(e.Manage(p, Bar03(pL + 2, pL - 2, pL, new DateTime(2024, 6, 3, 20, 0, 0))).Reason == null, "GX hold: evening bars hold");
		foreach (int d in new[] { 4, 5, 6, 7, 10, 11, 12, 13 })
			Check(e.Manage(p, Bar03(pL + 2, pL - 2, pL, new DateTime(2024, 6, d, 15, 55, 0))).Reason == null && p.Open, "GX hold 9: 2024-06-" + d.ToString("00") + " 15:55 holds");
		Check(e.Manage(p, Bar03(pL + 2, pL - 2, pL, new DateTime(2024, 6, 14, 15, 54, 0))).Reason == null, "GX hold 9: Friday 2024-06-14 15:54 holds");
		string t9 = e.Manage(p, Bar03(pL + 2, pL - 2, pL, new DateTime(2024, 6, 14, 15, 55, 0))).Reason;
		Check(t9 == "TIME" && !p.Open, "GX hold 9: MaxHoldDays 9 exits at the flat-by of the 10th session counting the entry session (Friday 2024-06-14 15:55 ET, " + t9 + ")");
		var h9 = ExitSession.HoldDeadline(fill, 9, 1555, null, null);
		Check(h9.At == new DateTime(2024, 6, 14, 15, 55, 0), "GX HoldDeadline: Monday entry, MaxHoldDays 9 -> Friday 2024-06-14 15:55 ET (" + h9.At + ")");

		// long target and stop
		var et = Gx03(9, Math.Abs(tgtL - pL));
		var pt = Open03(et, true, 2, pL, widL, fill);
		string tr = et.Manage(pt, Bar03(5033, pL, 5032.5, new DateTime(2024, 6, 4, 11, 0, 0))).Reason;
		Check(tr != null && !pt.Open, "GX L target: a run to 5032 closes the trade (" + tr + ")");
		var es = Gx03(9, Math.Abs(tgtL - pL));
		var ps = Open03(es, true, 2, pL, widL, fill);
		string sr = es.Manage(ps, Bar03(pL, 5006, 5006.25, new DateTime(2024, 6, 4, 11, 0, 0))).Reason;
		Check(sr != null && sr.Contains("STOP") && !ps.Open, "GX L stop: a run through 5006.5 closes the trade (" + sr + ")");

		// short mirror: stop upper + delta60, target - 2 x range
		double pS = 5006, structS = _Av03Rules.StructuralStop(-1, upper, lower, delta);
		double widS = _Av03Rules.Widen(-1, pS, structS, 14 * Tick), tgtS = _Av03Rules.Target(-1, pS, range, 2.0);
		Check(Near(widS, 5011) && Near(tgtS, 4986), "S plan: stop 5011 (upper 5010 + delta60 1.0), target 4986 (- 2 x range 10)");
		var eS = Gx03(9, Math.Abs(tgtS - pS));
		var pS1 = Open03(eS, false, 2, pS, widS, fill);
		Check(Near(pS1.Stop, 5011) && Near(pS1.FinalLevel, 4986), "GX S: stop " + pS1.Stop + ", target " + pS1.FinalLevel);
		string trS = eS.Manage(pS1, Bar03(pS, 4985, 4985.5, new DateTime(2024, 6, 4, 11, 0, 0))).Reason;
		Check(trS != null && !pS1.Open, "GX S target: a run to 4986 closes the trade (" + trS + ")");
		var eS2 = Gx03(9, Math.Abs(tgtS - pS));
		var pS2 = Open03(eS2, false, 2, pS, widS, fill);
		string srS = eS2.Manage(pS2, Bar03(5011.25, pS, 5011, new DateTime(2024, 6, 4, 11, 0, 0))).Reason;
		Check(srS != null && srS.Contains("STOP") && !pS2.Open, "GX S stop: a run through 5011 closes the trade (" + srS + ")");

		// roll flatten through Invalidate from the 15:45 ET bar of the last session before the roll date
		var er = Gx03(9, Math.Abs(tgtL - pL));
		var pr = Open03(er, true, 2, pL, widL, fill);
		string rr = er.Manage(pr, Bar03(pL + 2, pL - 2, pL, new DateTime(2024, 6, 12, 15, 46, 0), true)).Reason;
		Check(rr == "INVALIDATE" && !pr.Open, "GX roll flatten: Invalidate from the 15:45 ET bar exits before the splice (" + rr + ")");
	}
}
