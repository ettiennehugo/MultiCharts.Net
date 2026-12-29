using System;
using System.Collections.Generic;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way SW-04's configureGx does: EntryProvided at POC -/+ 0.25 x ATR20d (cost-floored), TargetMode None, no BE,
// no trail, SessionExit HoldOvernight with MaxHoldDays = HoldSessions - 1 (3 -> 2, sweep 2 -> 1), the POC exit through Invalidate (INVALIDATE -> POC-EXIT), the
// roll flatten before a splice. FlatByHHMM is the resolved 15:55 ET (the host passes -1).
static partial class Program
{
	static ExitSession Gx04(int holdSessions)
	{
		var e = new ExitSession();
		ExitConfig c = e.Config;
		c.Embedded = true;
		c.InitialStop = EInitialStop.EntryProvided;
		c.TargetMode = ETargetMode.None; c.T1Value = 0;
		c.FinalTargetUnit = ETriggerUnit.Points; c.FinalTargetValue = 0;
		c.BreakEven = EBreakEven.Off; c.TrailMode = ETrailMode.None;
		c.SessionExit = ESessionExit.HoldOvernight; c.FlatByHHMM = 1555; c.MaxHoldDays = _Sw04Rules.MaxHoldDays(holdSessions);
		c.TimeStopBars = 0; c.TimeStopMinutes = 0; c.NewsExitMinutes = 0;
		c.SingleLotMode = ESingleLotMode.ExitAtT1; c.RollExit = ERollExit.FlattenBeforeSplice;
		e.Start(new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 14, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
		return e;
	}

	static ExitBar Bar04(double high, double low, double close, DateTime t, bool invalidate = false)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = t, MinutesToNews = double.NaN, TrailLow = double.NaN, TrailHigh = double.NaN, Invalidate = invalidate };
	}

	static ExitPosition Open04(ExitSession e, int side, int q, double entry, double stop, DateTime fill)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, side > 0 ? "SW04LE" : "SW04SE", fill, 0);
		return p;
	}

	static void Gx()
	{
		DateTime mon0932 = new DateTime(2024, 6, 3, 9, 32, 0);   // the fill bar after the 09:31 ET decision
		foreach (int side in new[] { +1, -1 })
		{
			double poc = side > 0 ? 5004 : 4986, entry = side > 0 ? 5009 : 4981;
			double stop = _Sw04Rules.Widen(side, entry, _Sw04Rules.StructuralStop(side, poc, 40, 0.25), 14 * Tick);
			var e = Gx04(3);
			var p = Open04(e, side, 2, entry, stop, mon0932);
			Check(Near(p.Stop, poc - side * 10), S(side) + " GX stop: EntryProvided at POC -/+ 0.25 x ATR20d (" + p.Stop + ")");
			Check(p.T1Qty == 0 && double.IsNaN(p.T1Level) && (p.FinalLevel == 0 || double.IsNaN(p.FinalLevel)), S(side) + " GX: no target (TargetMode None)");
			string far = e.Manage(p, Bar04(side > 0 ? entry + 80 : entry + 0.5, side > 0 ? entry - 0.5 : entry - 80, side > 0 ? entry + 79 : entry - 79, new DateTime(2024, 6, 3, 11, 0, 0))).Reason;
			Check(far == null && p.Open && Near(p.Stop, poc - side * 10), S(side) + " GX: a far run toward profit neither exits nor moves the stop (no BE / trail)");
			// HoldSessions 3 (MaxHoldDays 2): holds Monday and Tuesday at 15:55 and overnight, TIME at Wednesday 15:55 ET.
			Check(e.Manage(p, Bar04(entry + 0.5, entry - 0.5, entry, new DateTime(2024, 6, 3, 15, 55, 0))).Reason == null, S(side) + " GX hold 3: no flatten at the entry day's 15:55 (HoldOvernight)");
			Check(e.Manage(p, Bar04(entry + 0.5, entry - 0.5, entry, new DateTime(2024, 6, 3, 20, 0, 0))).Reason == null && e.Manage(p, Bar04(entry + 0.5, entry - 0.5, entry, new DateTime(2024, 6, 4, 2, 0, 0))).Reason == null, S(side) + " GX hold 3: overnight bars hold");
			Check(e.Manage(p, Bar04(entry + 0.5, entry - 0.5, entry, new DateTime(2024, 6, 4, 15, 55, 0))).Reason == null, S(side) + " GX hold 3: Tuesday 15:55 holds (session 2)");
			Check(e.Manage(p, Bar04(entry + 0.5, entry - 0.5, entry, new DateTime(2024, 6, 5, 15, 54, 0))).Reason == null, S(side) + " GX hold 3: Wednesday 15:54 holds");
			string h3 = e.Manage(p, Bar04(entry + 0.5, entry - 0.5, entry, new DateTime(2024, 6, 5, 15, 55, 0))).Reason;
			Check(h3 == "TIME" && !p.Open && _Sw04Rules.ExitLabel(h3) == "HOLD", S(side) + " GX hold 3: exits at the flat-by of the 2nd session after the entry session (Wednesday 15:55 ET, " + h3 + ")");
			// HoldSessions 2 (sweep, MaxHoldDays 1): Tuesday 15:55.
			var e2 = Gx04(2);
			var p2 = Open04(e2, side, 2, entry, stop, mon0932);
			Check(e2.Manage(p2, Bar04(entry + 0.5, entry - 0.5, entry, new DateTime(2024, 6, 3, 15, 55, 0))).Reason == null, S(side) + " GX hold 2: Monday 15:55 holds");
			string h2 = e2.Manage(p2, Bar04(entry + 0.5, entry - 0.5, entry, new DateTime(2024, 6, 4, 15, 55, 0))).Reason;
			Check(h2 == "TIME" && !p2.Open, S(side) + " GX hold 2: exits at the next session's flat-by (Tuesday 15:55 ET, " + h2 + ")");
			// The stop.
			var st = Gx04(3);
			var ps = Open04(st, side, 2, entry, stop, mon0932);
			string sw = st.Manage(ps, Bar04(side > 0 ? entry + 0.5 : stop + 0.5, side > 0 ? stop - 0.5 : entry - 0.5, side > 0 ? stop - 0.25 : stop + 0.25, new DateTime(2024, 6, 3, 11, 0, 0))).Reason;
			Check(sw != null && sw.Contains("STOP") && !ps.Open, S(side) + " GX: a run through the stop closes the position (" + sw + ")");
			// The POC exit: the host sets Invalidate on the 16:00 RTH close beyond the POC; GX exits INVALIDATE, logged POC-EXIT.
			var iv = Gx04(3);
			var pi = Open04(iv, side, 2, entry, stop, mon0932);
			Check(iv.Manage(pi, Bar04(entry + 0.5, entry - 0.5, poc - side * 1, new DateTime(2024, 6, 3, 15, 0, 0), false)).Reason == null && pi.Open, S(side) + " GX: still open without Invalidate (an intraday close beyond the POC)");
			string ir = iv.Manage(pi, Bar04(entry + 0.5, entry - 0.5, poc - side * 1, new DateTime(2024, 6, 3, 16, 0, 0), true)).Reason;
			Check(ir == "INVALIDATE" && _Sw04Rules.ExitLabel(ir) == "POC-EXIT", S(side) + " GX: the entry session's RTH close beyond the POC sets Invalidate -> INVALIDATE -> POC-EXIT (" + ir + ")");
			// Same-bar precedence: the stop before INVALIDATE.
			var pr = Gx04(3);
			var pp = Open04(pr, side, 2, entry, stop, mon0932);
			string prr = pr.Manage(pp, Bar04(side > 0 ? entry : stop + 1, side > 0 ? stop - 1 : entry, side > 0 ? stop - 0.5 : stop + 0.5, new DateTime(2024, 6, 3, 16, 0, 0), true)).Reason;
			Check(prr != null && prr.Contains("STOP"), S(side) + " GX precedence: the stop before INVALIDATE on the same bar (" + prr + ")");
			// Final hold session: the flat-by (15:55) comes before the 16:00 POC-exit bar.
			var fl = Gx04(3);
			var pf = Open04(fl, side, 1, entry, stop, mon0932);
			Check(fl.Manage(pf, Bar04(entry + 0.5, entry - 0.5, entry, new DateTime(2024, 6, 5, 15, 55, 0))).Reason == "TIME" && !pf.Open, S(side) + " GX: on the final hold session the flat-by closes first (no 16:00 POC exit is reached)");
			// Roll while held: GX flattens before the splice.
			var rl = Gx04(3);
			var prl = Open04(rl, side, 1, entry, stop, mon0932);
			var rb = Bar04(entry + 0.5, entry - 0.5, entry, new DateTime(2024, 6, 3, 16, 0, 0)); rb.RollFlattenBar = true;
			Check(rl.Manage(prl, rb).Reason == "ROLL", S(side) + " GX: a held position is flattened before a splice (RollExit FlattenBeforeSplice)");
			// The cost floor: a stop closer than 14 ticks arrives widened.
			double nearEntry = poc + side * 1;
			double widened = _Sw04Rules.Widen(side, nearEntry, _Sw04Rules.StructuralStop(side, poc, 2, 0.25), 14 * Tick);
			var wv = Gx04(3);
			var pw = Open04(wv, side, 1, nearEntry, widened, mon0932);
			Check(Near(pw.Stop, nearEntry - side * 3.5), S(side) + " GX floor: a 1.5-point stop arrives widened to 14 ticks (" + pw.Stop + ")");
		}
		// Hold deadlines in trading sessions (GX HoldDeadline): the entry session counts, weekends are skipped.
		var f3 = ExitSession.HoldDeadline(new DateTime(2024, 6, 7, 9, 32, 0), _Sw04Rules.MaxHoldDays(3), 1555, null, null);
		var f2 = ExitSession.HoldDeadline(new DateTime(2024, 6, 7, 9, 32, 0), _Sw04Rules.MaxHoldDays(2), 1555, null, null);
		Check(f3.At == new DateTime(2024, 6, 11, 15, 55, 0) && f2.At == new DateTime(2024, 6, 10, 15, 55, 0), "GX HoldDeadline: a Friday 09:32 entry with HoldSessions 3 / 2 exits Tuesday / Monday 15:55 ET");
		// Analyst ruling 2026-12-29: HoldSessions is 2 to 5. 1 (MaxHoldDays 0, which GX treats as no time exit under HoldOvernight) is refused at startup:
		// one Error line, then ArgumentException, and the deadline is never reached.
		foreach (int hold in new[] { 1, 0, 6 })
		{
			var errors = new List<string>();
			string thrown = null;
			try { _Sw04Rules.Refuse(_Sw04Rules.InputProblems(hold, 0.25, 0, 25), line => errors.Add(line)); }
			catch (ArgumentException e) { thrown = e.Message; }
			string want = "HoldSessions " + hold + " must be 2 to 5";
			Check(errors.Count == 1 && errors[0] == "Error: invalid inputs: " + want && thrown == "_SW_04_MultiDayP: invalid inputs: " + want,
				"HoldSessions " + hold + " refused at startup: one Error line then ArgumentException (" + (thrown ?? "no throw") + ")");
		}
		var none = new List<string>();
		bool threw = false;
		try { _Sw04Rules.Refuse(_Sw04Rules.InputProblems(2, 0.25, 0, 25), line => none.Add(line)); _Sw04Rules.Refuse(_Sw04Rules.InputProblems(5, 0.25, 0, 25), line => none.Add(line)); }
		catch (ArgumentException) { threw = true; }
		Check(!threw && none.Count == 0, "HoldSessions 2 and 5 (range edges) start: no Error, no throw");
	}
}
