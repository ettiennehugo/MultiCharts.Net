using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way PS-25's configureGx does for each ExitMode cell.
static partial class Program
{
	static ExitSession GxFor(string mode, double targetDist, int q, ESingleLotMode single, int timeStopBars = 41)
	{
		var e = new ExitSession();
		ExitConfig c = e.Config;
		c.Embedded = true;
		c.InitialStop = EInitialStop.EntryProvided;
		c.BreakEven = EBreakEven.Off; c.BreakEvenOffsetTicks = 0;
		c.T1Mode = ET1Mode.Trigger; c.T1Unit = ETriggerUnit.Points; c.FinalTargetUnit = ETriggerUnit.Points;
		c.SingleLotMode = single;
		if (mode == "NextRail")
		{
			c.TargetMode = ETargetMode.ScaleOutThenRunner; c.T1ScalePct = 0.5; c.T1Value = targetDist; c.FinalTargetValue = 0;
			c.TrailMode = ETrailMode.BarExtreme;
			c.TrailStart = q == 1 && single == ESingleLotMode.RunnerOnly ? ETrailStart.Immediately : ETrailStart.AfterT1;
		}
		else if (mode == "Sigma2Rail")
		{
			c.TargetMode = ETargetMode.SingleTarget; c.T1Value = 0; c.FinalTargetValue = targetDist;
			c.TrailMode = ETrailMode.None; c.TrailStart = ETrailStart.Immediately;
		}
		else
		{
			c.TargetMode = ETargetMode.None; c.T1Value = 0; c.FinalTargetValue = 0;
			c.TrailMode = ETrailMode.BarExtreme; c.TrailStart = ETrailStart.Immediately;
		}
		c.SessionExit = ESessionExit.FlatBy; c.FlatByHHMM = 1555; c.MaxHoldDays = 0;
		c.TimeStopBars = timeStopBars; c.TimeStopMinutes = 0;
		e.Start(new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 14, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
		return e;
	}

	static ExitBar GBar(double high, double low, double close, double trailLow, double trailHigh, int barMinutes = 1, int hh = 10, int mm = 30)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = barMinutes, TimeEt = new DateTime(2024, 6, 3, hh, mm, 0), MinutesToNews = double.NaN, TrailLow = trailLow, TrailHigh = trailHigh };
	}

	static ExitPosition GOpen(ExitSession e, int side, int q, double entry, double stop)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, side > 0 ? "PS25LE" : "PS25SE", new DateTime(2024, 6, 3, 10, 1, 0), 0);
		return p;
	}

	static void Gx()
	{
		foreach (int side in new[] { +1, -1 })
		{
			double entry = 5011, stop = side > 0 ? 5000 : 5022;
			// TrailEx05: -/+Infinity at the fill is a no-op; the raw pivot lands one tick beyond it (GX subtracts / adds the tick once).
			var e = GxFor("TrailEx05", 0, 2, ESingleLotMode.ExitAtT1);
			var p = GOpen(e, side, 2, entry, stop);
			Check(p.T1Qty == 0 && double.IsNaN(p.T1Level) && double.IsNaN(p.FinalLevel), S(side) + " TrailEx05: no target (TargetMode None)");
			e.Manage(p, GBar(side > 0 ? 5013 : 5012, side > 0 ? 5010 : 5009, side > 0 ? 5012 : 5010, double.NegativeInfinity, double.PositiveInfinity));
			Check(Near(p.Stop, stop), S(side) + " TrailEx05: -inf / +inf at arm leaves the initial stop (" + p.Stop + ")");
			double pivot = side > 0 ? 5006 : 5016, lo, hi;
			_Ps25Rules.Ex05Level(side, pivot, out lo, out hi);
			e.Manage(p, GBar(side > 0 ? 5015 : 5011, side > 0 ? 5011 : 5007, side > 0 ? 5014 : 5008, lo, hi));
			Check(Near(p.Stop, pivot - side * Tick), S(side) + " TrailEx05: raw pivot " + pivot + " -> GX stop " + p.Stop + " (pivot -/+ 1 tick, not 2)");
			_Ps25Rules.Ex05Level(side, side > 0 ? 5003 : 5019, out lo, out hi);
			e.Manage(p, GBar(side > 0 ? 5015 : 5011, side > 0 ? 5011 : 5007, side > 0 ? 5014 : 5008, lo, hi));
			Check(Near(p.Stop, pivot - side * Tick), S(side) + " TrailEx05: a looser pivot never loosens the stop");

			// NextRail: 50% at the next rail, runner trails EX-05 after T1 (q = 1 RunnerOnly trails at once).
			double dist = 9;
			foreach (int q in new[] { 1, 2, 3, 4 })
				foreach (ESingleLotMode sl in new[] { ESingleLotMode.ExitAtT1, ESingleLotMode.RunnerOnly })
				{
					var en = GxFor("NextRail", dist, q, sl);
					var pn = GOpen(en, side, q, entry, stop);
					int want = _Ps25Rules.T1Quantity(q, sl == ESingleLotMode.ExitAtT1);
					Check(pn.T1Qty == want, S(side) + " NextRail q=" + q + " " + sl + ": GX T1 qty " + pn.T1Qty + " = " + want);
					if (want > 0) Check(Near(pn.T1Level, entry + side * dist), S(side) + " NextRail q=" + q + ": T1 at the next rail (" + pn.T1Level + ")");
				}

			// Sigma2Rail: one target at the -/+2 sigma rail, no trail.
			var es = GxFor("Sigma2Rail", 12, 2, ESingleLotMode.ExitAtT1);
			var ps = GOpen(es, side, 2, entry, stop);
			Check(Near(ps.FinalLevel, entry + side * 12) && ps.T1Qty == 0, S(side) + " Sigma2Rail: single target at the rail (" + ps.FinalLevel + ")");
			_Ps25Rules.Ex05Level(side, side > 0 ? 5008 : 5014, out lo, out hi);
			es.Manage(ps, GBar(side > 0 ? 5015 : 5011, side > 0 ? 5011 : 5007, side > 0 ? 5014 : 5008, lo, hi));
			Check(Near(ps.Stop, stop), S(side) + " Sigma2Rail: no trail (MT-07 behaviour)");
		}

		// Why gxBarMinutes stays the Data1 length: GX's flat-by next-bar test adds bar.BarMinutes to the bar time. With the Data2 length (15)
		// a 15:41 Data1 bar on MT-07 / KD-05 would already flatten; with Data1 minutes (1) the flatten lands at 15:55 as the spec intends.
		var cutoff = new DateTime(2024, 6, 3, 15, 55, 0);
		Check(ExitSession.NextBarEndsAfter(GBar(1, 1, 1, double.NegativeInfinity, double.PositiveInfinity, 15, 15, 41), cutoff), "GX BarMinutes 15 on a 15:41 bar would flatten 14 minutes early (deviation note)");
		Check(!ExitSession.NextBarEndsAfter(GBar(1, 1, 1, double.NegativeInfinity, double.PositiveInfinity, 1, 15, 41), cutoff) && !ExitSession.NextBarEndsAfter(GBar(1, 1, 1, double.NegativeInfinity, double.PositiveInfinity, 1, 15, 54), cutoff), "GX BarMinutes 1 (Data1): no early flatten at 15:41 or 15:54 (the 15:55 bar flattens on time)");
	}
}
