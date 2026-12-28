using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way A2-46's configureGx does: EntryProvided, ScaleOutThenRunner with T1 in points at the far gap edge
// and T1ScalePct 0.5, no final target (FinalTargetValue 0), SingleLotMode ExitAtT1, no BE, no trail, HoldOvernight with MaxHoldDays 1 (the next
// trading session's flat-by cutoff; FlatByHHMM 1555 here, -1 resolves to it on a chart), and the runner exit through bar.Invalidate (GxInvalidate).
static partial class Program
{
	static ExitSession Gx46(double t1Dist, double t1Scale = 0.5)
	{
		var e = new ExitSession();
		ExitConfig c = e.Config;
		c.Embedded = true;
		c.InitialStop = EInitialStop.EntryProvided;
		c.TargetMode = ETargetMode.ScaleOutThenRunner; c.T1Mode = ET1Mode.Trigger;
		c.T1Unit = ETriggerUnit.Points; c.T1Value = t1Dist; c.T1ScalePct = t1Scale;
		c.FinalTargetUnit = ETriggerUnit.Points; c.FinalTargetValue = 0;
		c.SingleLotMode = ESingleLotMode.ExitAtT1;
		c.BreakEven = EBreakEven.Off; c.TrailMode = ETrailMode.None;
		c.SessionExit = ESessionExit.HoldOvernight; c.FlatByHHMM = 1555; c.MaxHoldDays = _A246Rules.MaxHoldDays;
		c.TimeStopBars = 0; c.TimeStopMinutes = 0; c.NewsExitMinutes = 0;
		e.Start(new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 14, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
		return e;
	}

	static ExitBar Bar46(double high, double low, double close, DateTime et, bool invalidate = false)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = et, MinutesToNews = double.NaN, TrailLow = double.NaN, TrailHigh = double.NaN, Invalidate = invalidate };
	}

	static ExitPosition Open46(ExitSession e, int side, int q, double entry, double stop, DateTime fill)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, side > 0 ? "A246LE" : "A246SE", fill, 0);
		return p;
	}

	static void Gx()
	{
		var mon = new DateTime(2024, 6, 3, 10, 1, 0);   // a Monday entry (the committing 5-minute close was 10:00 ET)
		foreach (int side in new[] { +1, -1 })
		{
			// Gap BC (lo 5020, hi 5040): long entry 5023, stop 5019, T1 5039.75 (16.75 points); short entry 5037, stop 5041, T1 5020.25.
			double entry = side > 0 ? 5023 : 5037, stop = side > 0 ? 5019 : 5041, t1 = side > 0 ? 5039.75 : 5020.25, dist = Math.Abs(t1 - entry);
			var e = Gx46(dist);
			var p = Open46(e, side, 2, entry, stop, mon);
			Check(p.T1Qty == 1 && Near(p.T1Level, t1) && double.IsNaN(p.FinalLevel), S(side) + " GX: q 2 -> T1 1 lot (T1ScalePct 0.5) at the far gap edge -/+ 1 tick (" + p.T1Level + "), no final target (" + p.FinalLevel + ")");
			var e1 = Gx46(dist);
			var p1 = Open46(e1, side, 1, entry, stop, mon);
			Check(p1.T1Qty == 1 && Near(p1.T1Level, t1), S(side) + " GX: a 1-lot q exits whole at T1 (SingleLotMode ExitAtT1)");
			var e4 = Gx46(dist);
			var p4 = Open46(e4, side, 4, entry, stop, mon);
			Check(p4.T1Qty == 2, S(side) + " GX: q 4 -> T1 2 lots, runner 2 lots");

			// The T1 fill leaves the runner at the initial stop (no break-even, no trail).
			string r1 = e.Manage(p, Bar46(side > 0 ? 5040 : 5030, side > 0 ? 5030 : 5020, side > 0 ? 5039.75 : 5020.5, mon.AddMinutes(30))).Reason;
			Check(p.T1Filled && p.Open && p.OpenQty == 1 && Near(p.Stop, stop), S(side) + " GX: T1 fills, the runner stays open at the initial stop (no BE / trail) (" + r1 + ", stop " + p.Stop + ")");
			Check(e.Manage(p, Bar46(side > 0 ? 5046 : 5030, side > 0 ? 5038 : 5014, side > 0 ? 5045 : 5015, mon.AddMinutes(60))).Reason == null && p.Open, S(side) + " GX: no runner target: trading through the far peak does not close the runner");
			// GxInvalidate (the host's back-in-gap exit) closes the runner at market.
			string inv = e.Manage(p, Bar46(side > 0 ? 5040 : 5021, side > 0 ? 5038 : 5019, side > 0 ? 5039 : 5021, mon.AddMinutes(90), true)).Reason;
			Check(inv == "INVALIDATE" && !p.Open, S(side) + " GX: GxInvalidate closes the runner (" + inv + ")");

			// MaxHoldDays 1: held through the entry session's 15:55 ET cutoff and the Globex night, closed at the next session's cutoff.
			var h = Gx46(dist);
			var ph = Open46(h, side, 2, entry, stop, mon);
			double mid = side > 0 ? 5025 : 5035;
			Check(h.Manage(ph, Bar46(mid + 0.5, mid - 0.5, mid, new DateTime(2024, 6, 3, 15, 55, 0))).Reason == null, S(side) + " GX hold: still open at the entry session's 15:55 ET (HoldOvernight)");
			Check(h.Manage(ph, Bar46(mid + 0.5, mid - 0.5, mid, new DateTime(2024, 6, 3, 20, 0, 0))).Reason == null, S(side) + " GX hold: still open overnight (20:00 ET Globex)");
			Check(h.Manage(ph, Bar46(mid + 0.5, mid - 0.5, mid, new DateTime(2024, 6, 4, 15, 50, 0))).Reason == null, S(side) + " GX hold: still open before the next session's cutoff");
			string tm = h.Manage(ph, Bar46(mid + 0.5, mid - 0.5, mid, new DateTime(2024, 6, 4, 15, 55, 0))).Reason;
			Check(tm == "TIME" && !ph.Open, S(side) + " GX hold: MaxHoldDays 1 closes at the next trading session's 15:55 ET cutoff (" + tm + ")");
			var fri = Gx46(dist);
			var pf = Open46(fri, side, 2, entry, stop, new DateTime(2024, 6, 7, 10, 1, 0));
			Check(fri.Manage(pf, Bar46(mid + 0.5, mid - 0.5, mid, new DateTime(2024, 6, 7, 15, 55, 0))).Reason == null && fri.Manage(pf, Bar46(mid + 0.5, mid - 0.5, mid, new DateTime(2024, 6, 10, 15, 55, 0))).Reason == "TIME",
				S(side) + " GX hold: a Friday entry is closed at Monday's cutoff (weekends are not sessions)");

			// The stop.
			var st = Gx46(dist);
			var ps = Open46(st, side, 2, entry, stop, mon);
			string sw = st.Manage(ps, Bar46(side > 0 ? 5024 : 5042, side > 0 ? 5018 : 5036, side > 0 ? 5018.5 : 5041.5, mon.AddMinutes(5))).Reason;
			Check(sw != null && sw.Contains("STOP") && !ps.Open, S(side) + " GX: a run through the near-edge stop closes the position (" + sw + ")");

			// The cost floor: a 2.5-point structural stop arrives at GX widened to 14 ticks (3.5 points) by the host (Widen).
			double tight = entry - side * 2.5, widened = _A246Rules.Widen(side, entry, tight, 14 * Tick);
			var w = Gx46(dist);
			var pw = Open46(w, side, 1, entry, widened, mon);
			Check(Near(pw.Stop, entry - side * 3.5), S(side) + " GX floor: the 2.5-point stop arrives widened to 14 ticks (" + pw.Stop + ")");
		}
	}
}
