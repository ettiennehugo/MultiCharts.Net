using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way A2-14's configureGx does: EntryProvided at the widened stop, SingleTarget Points = 2 R, no BE,
// no trail, HoldOvernight with MaxHoldDays = MaxHoldSessions (6), the back-below / roll-flatten exit through Invalidate (INVALIDATE).
// FlatByHHMM is the resolved 15:55 ET (the host passes -1).
static partial class Program
{
	static ExitSession Gx14(int holdSessions, double targetPoints)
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

	static ExitBar Bar14(double high, double low, double close, DateTime t, bool invalidate = false)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = t, MinutesToNews = double.NaN, TrailLow = double.NaN, TrailHigh = double.NaN, Invalidate = invalidate };
	}

	static ExitPosition Open14(ExitSession e, int q, double entry, double stop, DateTime fill)
	{
		var p = new ExitPosition();
		e.Open(p, true, entry, stop, entry, stop, q, Tick, Bpv, 100000, "A214LE", fill, 0);
		return p;
	}

	static void Gx()
	{
		DateTime monFill = new DateTime(2024, 6, 3, 9, 31, 0);   // the first RTH bar after the 09:30 order bar
		double planned = 5010, structural = _A214Rules.StructuralStop(4990, 0.1, 40);   // 4986
		double widened = _A214Rules.Widen(planned, structural, 14 * Tick);
		double target = _A214Rules.Target(planned, widened, 2.0);
		Check(Near(widened, 4986) && Near(target, 5058), "plan: stop 4986, target 2 R = 5058");

		var e = Gx14(6, target - planned);
		var p = Open14(e, 2, planned, widened, monFill);
		Check(Near(p.Stop, 4986), "GX stop: the EntryProvided widened stop (" + p.Stop + ")");
		Check(Near(p.FinalLevel, 5058), "GX target: SingleTarget Points = target - planned entry (" + p.FinalLevel + ")");

		// floor widening reaches GX
		double tight = _A214Rules.Widen(planned, 5009, 14 * Tick);
		var ef = Gx14(6, _A214Rules.Target(planned, tight, 2.0) - planned);
		var pf = Open14(ef, 1, planned, tight, monFill);
		Check(Near(pf.Stop, 5006.5) && Near(pf.FinalLevel, planned + 7), "GX floor: a short stop arrives widened to 14 ticks from the planned entry, target 2 R of the widened risk");

		// overnight hold on the entry day
		Check(e.Manage(p, Bar14(planned + 2, planned - 2, planned, new DateTime(2024, 6, 3, 15, 55, 0))).Reason == null, "GX hold: no flatten at the entry day's 15:55 (HoldOvernight)");
		Check(e.Manage(p, Bar14(planned + 2, planned - 2, planned, new DateTime(2024, 6, 3, 20, 0, 0))).Reason == null, "GX hold: overnight bars hold");
		// sessions after entry: Tue 4, Wed 5, Thu 6, Fri 7, Mon 10, Tue 11 = the 6th; the 7th session counting the entry day
		foreach (int d in new[] { 4, 5, 6, 7, 10 })
			Check(e.Manage(p, Bar14(planned + 2, planned - 2, planned, new DateTime(2024, 6, d, 15, 55, 0))).Reason == null && p.Open, "GX hold 6: 2024-06-" + d.ToString("00") + " 15:55 holds");
		Check(e.Manage(p, Bar14(planned + 2, planned - 2, planned, new DateTime(2024, 6, 11, 15, 54, 0))).Reason == null, "GX hold 6: Tuesday 2024-06-11 15:54 holds");
		string t6 = e.Manage(p, Bar14(planned + 2, planned - 2, planned, new DateTime(2024, 6, 11, 15, 55, 0))).Reason;
		Check(t6 == "TIME" && !p.Open, "GX hold 6: MaxHoldDays 6 exits at the flat-by of the 7th session counting the entry day (Tuesday 2024-06-11 15:55 ET, " + t6 + ")");

		// target
		var et = Gx14(6, target - planned);
		var pt = Open14(et, 2, planned, widened, monFill);
		string tr = et.Manage(pt, Bar14(5059, planned, 5057, new DateTime(2024, 6, 4, 11, 0, 0))).Reason;
		Check(tr != null && !pt.Open, "GX target: a run to 2 R closes the trade (" + tr + ")");

		// stop
		var es = Gx14(6, target - planned);
		var ps = Open14(es, 2, planned, widened, monFill);
		string sr = es.Manage(ps, Bar14(planned, 4985, 4986, new DateTime(2024, 6, 4, 11, 0, 0))).Reason;
		Check(sr != null && sr.Contains("STOP") && !ps.Open, "GX stop: a run through the widened stop closes the trade (" + sr + ")");

		// back-below exit: the host sets Invalidate on the first bar of the next trading date (18:00 ET reopen)
		var ei = Gx14(6, target - planned);
		var pi = Open14(ei, 2, planned, widened, monFill);
		Check(ei.Manage(pi, Bar14(planned + 2, planned - 2, planned, new DateTime(2024, 6, 3, 16, 59, 0))).Reason == null, "GX back-below: open through the daily close");
		string ir = ei.Manage(pi, Bar14(planned + 2, planned - 2, planned, new DateTime(2024, 6, 3, 18, 0, 0), true)).Reason;
		Check(ir == "INVALIDATE" && !pi.Open, "GX back-below: Invalidate at the 18:00 ET reopen exits at market (INVALIDATE, " + ir + ")");

		// roll flatten through Invalidate at the next bar after 15:45
		var er = Gx14(6, target - planned);
		var pr = Open14(er, 2, planned, widened, monFill);
		string rr = er.Manage(pr, Bar14(planned + 2, planned - 2, planned, new DateTime(2024, 6, 4, 15, 46, 0), true)).Reason;
		Check(rr == "INVALIDATE" && !pr.Open, "GX roll flatten: Invalidate from the 15:45 ET bar exits on the next bar, before the splice (" + rr + ")");

		// stop before INVALIDATE
		var ep = Gx14(6, target - planned);
		var pp = Open14(ep, 2, planned, widened, monFill);
		string prr = ep.Manage(pp, Bar14(planned, 4985, 4986, new DateTime(2024, 6, 4, 11, 0, 0), true)).Reason;
		Check(prr != null && prr.Contains("STOP"), "GX precedence: the stop before INVALIDATE on the same bar (" + prr + ")");

		// HoldDeadline arithmetic
		var h6 = ExitSession.HoldDeadline(monFill, 6, 1555, null, null);
		Check(h6.At == new DateTime(2024, 6, 11, 15, 55, 0), "GX HoldDeadline: Monday entry, MaxHoldDays 6 -> Tuesday 2024-06-11 15:55 ET (" + h6.At + ")");
		var fri = ExitSession.HoldDeadline(new DateTime(2024, 6, 7, 9, 31, 0), 6, 1555, null, null);
		Check(fri.At == new DateTime(2024, 6, 17, 15, 55, 0), "GX HoldDeadline: Friday entry, MaxHoldDays 6 -> Monday 2024-06-17 15:55 ET, weekends skipped (" + fri.At + ")");
		// a closed date is skipped; a holiday-halt date (early end, not Closed) is counted (Rev 1.1 G6)
		Func<DateTime, ExitSession.FlatDay> closedWed = d => d == new DateTime(2024, 6, 5) ? new ExitSession.FlatDay { Closed = true, EndHhmm = -1 } : ExitSession.FlatDay.Regular;
		var hc = ExitSession.HoldDeadline(monFill, 6, 1555, closedWed, null);
		Check(hc.At == new DateTime(2024, 6, 12, 15, 55, 0), "GX HoldDeadline: a calendar-closed date is not a held session (" + hc.At + ")");
		Func<DateTime, ExitSession.FlatDay> haltWed = d => d == new DateTime(2024, 6, 5) ? new ExitSession.FlatDay { Closed = false, EndHhmm = 1300 } : ExitSession.FlatDay.Regular;
		var hh = ExitSession.HoldDeadline(monFill, 6, 1555, haltWed, null);
		Check(hh.At == new DateTime(2024, 6, 11, 15, 55, 0), "GX HoldDeadline: a CME holiday-halt session (early end, not Closed) counts as a held session (G6) (" + hh.At + ")");
		Func<DateTime, ExitSession.FlatDay> haltLast = d => d == new DateTime(2024, 6, 11) ? new ExitSession.FlatDay { Closed = false, EndHhmm = 1300 } : ExitSession.FlatDay.Regular;
		var hl = ExitSession.HoldDeadline(monFill, 6, 1555, haltLast, null);
		Check(hl.At < new DateTime(2024, 6, 11, 15, 55, 0) && hl.At.Date == new DateTime(2024, 6, 11), "GX HoldDeadline: a holiday halt on the deadline session moves the cutoff earlier (" + hl.At + ")");
	}
}
