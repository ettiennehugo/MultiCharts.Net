using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way SW-06's configureGx / applyHold do: SingleTarget in Points (|planned entry +/- TargetRange x W - planned
// entry|), BreakEven Off, no trail, EntryProvided stop, HoldOvernight with MaxHoldDays = open sessions left in the week, or FlatBy when none remain (B1).
static partial class Program
{
	static ExitSession Gx06(double targetPoints, int hold)
	{
		var e = new ExitSession();
		ExitConfig c = e.Config;
		c.Embedded = true;
		c.InitialStop = EInitialStop.EntryProvided;
		c.BreakEven = EBreakEven.Off;
		c.TargetMode = ETargetMode.SingleTarget; c.T1Value = 0;
		c.FinalTargetUnit = ETriggerUnit.Points; c.FinalTargetValue = targetPoints;
		c.TrailMode = ETrailMode.None;
		if (hold >= 1) { c.SessionExit = ESessionExit.HoldOvernight; c.MaxHoldDays = hold; }
		else { c.SessionExit = ESessionExit.FlatBy; c.MaxHoldDays = 0; }
		c.FlatByHHMM = 1555;
		c.TimeStopBars = 0; c.TimeStopMinutes = 0; c.NewsExitMinutes = 0; c.SingleLotMode = ESingleLotMode.ExitAtT1;
		e.Start(new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 14, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
		return e;
	}

	static ExitBar Bar06(double high, double low, double close, DateTime et)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = et, MinutesToNews = double.NaN, TrailLow = double.NegativeInfinity, TrailHigh = double.PositiveInfinity, Invalidate = false };
	}

	static ExitPosition Open06(ExitSession e, int side, int q, double entry, double stop, DateTime fill)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, side > 0 ? "SW06LE" : "SW06SE", fill, 0);
		return p;
	}

	static void Gx()
	{
		// Hold deadlines (section 5 Time exit, B1): HoldDeadline counts open sessions after the entry session, skipping weekends and closed dates.
		Func<DateTime, ExitSession.FlatDay> regular = d => ExitSession.FlatDay.Regular;
		DateTime wedEntry = new DateTime(2024, 6, 5, 11, 31, 0), thuEntry = new DateTime(2024, 6, 6, 11, 31, 0);
		var wkKey = new DateTime(2024, 6, 3);
		int holdWed = _Sw06Rules.RemainingSessions(wedEntry.Date, wkKey, d => false), holdThu = _Sw06Rules.RemainingSessions(thuEntry.Date, wkKey, d => false);
		Check(ExitSession.HoldDeadline(wedEntry, holdWed, 1555, regular, null).At == new DateTime(2024, 6, 7, 15, 55, 0), "Wednesday entry: MaxHoldDays " + holdWed + " exits Friday 15:55");
		Check(ExitSession.HoldDeadline(thuEntry, holdThu, 1555, regular, null).At == new DateTime(2024, 6, 7, 15, 55, 0), "Thursday entry: MaxHoldDays " + holdThu + " exits Friday 15:55");
		DateTime goodFriday = new DateTime(2024, 3, 29);
		Func<DateTime, ExitSession.FlatDay> gfCal = d => d.Date == goodFriday ? new ExitSession.FlatDay { Closed = true, EndHhmm = -1 } : ExitSession.FlatDay.Regular;
		int holdGf = _Sw06Rules.RemainingSessions(new DateTime(2024, 3, 27), new DateTime(2024, 3, 25), d => d == goodFriday);
		Check(holdGf == 1 && ExitSession.HoldDeadline(new DateTime(2024, 3, 27, 11, 31, 0), holdGf, 1555, gfCal, null).At == new DateTime(2024, 3, 28, 15, 55, 0), "Good Friday week: Wednesday entry MaxHoldDays 1 exits Thursday 15:55, never over the weekend");
		Check(ExitSession.HoldDeadline(new DateTime(2024, 3, 27, 11, 31, 0), 2, 1555, gfCal, null).At == new DateTime(2024, 4, 1, 15, 55, 0), "(why B1 matters) a hard-coded MaxHoldDays 2 would hold a Good-Friday-week Wednesday entry into Monday");
		Check(ExitSession.HoldDeadline(thuEntry, 0, 1555, regular, null).At == DateTime.MaxValue, "(why remaining 0 uses FlatBy) MaxHoldDays 0 under HoldOvernight never fires");

		foreach (int side in new[] { +1, -1 })
		{
			// Long: IB 5260-5300 (mid 5280, W 40), HL bar high 5310 -> entry 5310.25, target 5350.25. Short: LH bar low 5250 -> entry 5249.75, target 5209.75.
			double entry = _Sw06Rules.Trigger(side, 5310, 5250, Tick), stop = _Sw06Rules.Widen(side, entry, 5280, 14 * Tick);
			double target = _Sw06Rules.Target(side, entry, 40, 1.0), pts = Math.Abs(target - entry);
			Check(Near(pts, 40) && Near(stop, 5280), S(side) + " plan: entry " + entry + ", stop at the IB midpoint " + stop + " (beyond the floor), target points " + pts);
			var e = Gx06(pts, 2);
			var p = Open06(e, side, 2, entry, stop, wedEntry);
			Check(Near(p.FinalLevel, target) && p.T1Qty == 0 && Near(p.Stop, stop), S(side) + " GX SingleTarget at the planned entry +/- W, no T1, EntryProvided stop (" + p.FinalLevel + ", " + p.Stop + ")");
			// HoldOvernight: still open after Wednesday's flat-by, no break-even on a run toward the target.
			e.Manage(p, Bar06(side > 0 ? entry + 20 : entry + 0.5, side > 0 ? entry - 0.5 : entry - 20, side > 0 ? entry + 19 : entry - 19, new DateTime(2024, 6, 5, 15, 56, 0)));
			Check(p.Open && Near(p.Stop, stop), S(side) + " HoldOvernight: open after Wednesday 15:55, stop unchanged (no break-even, no trail)");
			e.Manage(p, Bar06(entry + 1, entry - 1, entry, new DateTime(2024, 6, 6, 15, 56, 0)));
			Check(p.Open, S(side) + " MaxHoldDays 2: still open after Thursday 15:55");
			// The target fills the whole position.
			var t = Gx06(pts, 1);
			var pt = Open06(t, side, 2, entry, stop, thuEntry);
			t.Manage(pt, Bar06(side > 0 ? target + 1 : entry + 0.5, side > 0 ? entry - 0.5 : target - 1, side > 0 ? target : target, new DateTime(2024, 6, 6, 12, 0, 0)));
			Check(!pt.Open, S(side) + " the target closes the whole position");
			// FlatBy (remaining 0): the trade exits at that day's flat-by.
			var fb = Gx06(pts, 0);
			var pf = Open06(fb, side, 2, entry, stop, new DateTime(2024, 6, 7, 10, 31, 0));
			fb.Manage(pf, Bar06(entry + 1, entry - 1, entry, new DateTime(2024, 6, 7, 15, 54, 0)));
			bool openBefore = pf.Open;
			fb.Manage(pf, Bar06(entry + 1, entry - 1, entry, new DateTime(2024, 6, 7, 15, 55, 0)));
			Check(openBefore && !pf.Open, S(side) + " remaining 0 -> FlatBy: open at 15:54, flat at the 15:55 flat-by");
			// The stop.
			var st = Gx06(pts, 2);
			var ps = Open06(st, side, 2, entry, stop, wedEntry);
			st.Manage(ps, Bar06(side > 0 ? entry : stop + 1, side > 0 ? stop - 1 : entry, side > 0 ? stop - 0.5 : stop + 0.5, new DateTime(2024, 6, 5, 12, 0, 0)));
			Check(!ps.Open, S(side) + " the IB-midpoint stop closes the trade");
		}
	}
}
