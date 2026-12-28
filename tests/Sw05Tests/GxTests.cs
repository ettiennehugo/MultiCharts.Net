using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way SW-05's configureGx does: EntryProvided at the composite edge (cost-floored), TargetMode None,
// no BE, no trail, SessionExit HoldOvernight with MaxHoldDays = HoldSessions (1 and 2), the AVWAP trail exit through Invalidate (INVALIDATE ->
// AVWAP-TRAIL), the roll flatten before a splice. FlatByHHMM is the resolved 15:55 ET (the host passes -1).
static partial class Program
{
	static ExitSession Gx05(int holdSessions)
	{
		var e = new ExitSession();
		ExitConfig c = e.Config;
		c.Embedded = true;
		c.InitialStop = EInitialStop.EntryProvided;
		c.TargetMode = ETargetMode.None; c.T1Value = 0;
		c.FinalTargetUnit = ETriggerUnit.Points; c.FinalTargetValue = 0;
		c.BreakEven = EBreakEven.Off; c.TrailMode = ETrailMode.None;
		c.SessionExit = ESessionExit.HoldOvernight; c.FlatByHHMM = 1555; c.MaxHoldDays = holdSessions;
		c.TimeStopBars = 0; c.TimeStopMinutes = 0; c.NewsExitMinutes = 0;
		c.SingleLotMode = ESingleLotMode.ExitAtT1; c.RollExit = ERollExit.FlattenBeforeSplice;
		e.Start(new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 14, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
		return e;
	}

	static ExitBar Bar05(double high, double low, double close, DateTime t, bool invalidate = false)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = t, MinutesToNews = double.NaN, TrailLow = double.NaN, TrailHigh = double.NaN, Invalidate = invalidate };
	}

	static ExitPosition Open05(ExitSession e, int side, int q, double entry, double stop, DateTime fill)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, side > 0 ? "SW05LE" : "SW05SE", fill, 0);
		return p;
	}

	static void Gx()
	{
		DateTime mon1031 = new DateTime(2024, 6, 3, 10, 31, 0);
		foreach (int side in new[] { +1, -1 })
		{
			// Composite VAH 5000 / VAL 4980, decision close 5012 (short 4968): the stop at the edge, 12 points away (wider than 14 ticks).
			double vah = 5000, val = 4980, entry = side > 0 ? 5012 : 4968;
			double stop = _Sw05Rules.Widen(side, entry, _Sw05Rules.Stop(side, vah, val), 14 * Tick);
			Check(Near(stop, side > 0 ? 5000 : 4980), S(side) + " plan: the stop at the composite edge " + stop);
			var e = Gx05(1);
			var p = Open05(e, side, 2, entry, stop, mon1031);
			Check(Near(p.Stop, stop), S(side) + " GX stop: the EntryProvided stop at the edge (" + p.Stop + ")");
			Check(p.T1Qty == 0 && double.IsNaN(p.T1Level), S(side) + " GX: no T1 / partial (TargetMode None)");
			Check(p.FinalLevel == 0 || double.IsNaN(p.FinalLevel), S(side) + " GX: no final target (TargetMode None, " + p.FinalLevel + ")");
			// A far move toward profit: no target fill, no break-even, no trail.
			string far = e.Manage(p, Bar05(side > 0 ? entry + 80 : entry + 0.5, side > 0 ? entry - 0.5 : entry - 80, side > 0 ? entry + 79 : entry - 79, new DateTime(2024, 6, 3, 11, 0, 0))).Reason;
			Check(far == null && p.Open && Near(p.Stop, stop), S(side) + " GX: a far run toward profit neither exits (no target) nor moves the stop (no BE / trail)");
			// HoldSessions 1: holds at the entry day's 15:55 and overnight; TIME at Tuesday 15:55 ET.
			Check(e.Manage(p, Bar05(entry + 0.5, entry - 0.5, entry, new DateTime(2024, 6, 3, 15, 55, 0))).Reason == null, S(side) + " GX hold 1: no flatten at the entry day's 15:55 (HoldOvernight)");
			Check(e.Manage(p, Bar05(entry + 0.5, entry - 0.5, entry, new DateTime(2024, 6, 3, 20, 0, 0))).Reason == null && e.Manage(p, Bar05(entry + 0.5, entry - 0.5, entry, new DateTime(2024, 6, 4, 2, 0, 0))).Reason == null, S(side) + " GX hold 1: overnight bars hold");
			Check(e.Manage(p, Bar05(entry + 0.5, entry - 0.5, entry, new DateTime(2024, 6, 4, 15, 54, 0))).Reason == null, S(side) + " GX hold 1: Tuesday 15:54 holds");
			string h1 = e.Manage(p, Bar05(entry + 0.5, entry - 0.5, entry, new DateTime(2024, 6, 4, 15, 55, 0))).Reason;
			Check(h1 == "TIME" && !p.Open && _Sw05Rules.ExitLabel(h1) == "HOLD", S(side) + " GX hold 1: exits at the next session's flat-by (Tuesday 15:55 ET, " + h1 + ")");
			// HoldSessions 2: one session later.
			var e2 = Gx05(2);
			var p2 = Open05(e2, side, 2, entry, stop, mon1031);
			Check(e2.Manage(p2, Bar05(entry + 0.5, entry - 0.5, entry, new DateTime(2024, 6, 4, 15, 55, 0))).Reason == null, S(side) + " GX hold 2: Tuesday 15:55 holds");
			string h2 = e2.Manage(p2, Bar05(entry + 0.5, entry - 0.5, entry, new DateTime(2024, 6, 5, 15, 55, 0))).Reason;
			Check(h2 == "TIME" && !p2.Open, S(side) + " GX hold 2: exits at Wednesday 15:55 ET (" + h2 + ")");
			// The stop.
			var st = Gx05(1);
			var ps = Open05(st, side, 2, entry, stop, mon1031);
			string sw = st.Manage(ps, Bar05(side > 0 ? entry + 0.5 : stop + 0.5, side > 0 ? stop - 0.5 : entry - 0.5, side > 0 ? stop - 0.25 : stop + 0.25, new DateTime(2024, 6, 3, 11, 0, 0))).Reason;
			Check(sw != null && sw.Contains("STOP") && !ps.Open, S(side) + " GX: a run through the composite edge closes the position (" + sw + ")");
			// The AVWAP trail: the host sets Invalidate on a close strictly through the trade AVWAP; GX exits INVALIDATE, logged AVWAP-TRAIL.
			var iv = Gx05(1);
			var pi = Open05(iv, side, 2, entry, stop, mon1031);
			Check(iv.Manage(pi, Bar05(entry + 0.5, entry - 0.5, entry, new DateTime(2024, 6, 3, 11, 0, 0), false)).Reason == null && pi.Open, S(side) + " GX: still open without Invalidate");
			string ir = iv.Manage(pi, Bar05(entry + 0.5, entry - 0.5, entry, new DateTime(2024, 6, 4, 9, 45, 0), true)).Reason;
			Check(ir == "INVALIDATE" && _Sw05Rules.ExitLabel(ir) == "AVWAP-TRAIL", S(side) + " GX: the trail close (next session) sets Invalidate -> INVALIDATE -> AVWAP-TRAIL (" + ir + ")");
			// Same-bar precedence: the stop before INVALIDATE.
			var pr = Gx05(1);
			var pp = Open05(pr, side, 2, entry, stop, mon1031);
			string prr = pr.Manage(pp, Bar05(side > 0 ? entry : stop + 1, side > 0 ? stop - 1 : entry, side > 0 ? stop - 0.5 : stop + 0.5, new DateTime(2024, 6, 3, 11, 0, 0), true)).Reason;
			Check(prr != null && prr.Contains("STOP"), S(side) + " GX precedence: the stop before INVALIDATE on the same bar (" + prr + ")");
			// Roll while held: GX flattens before the splice.
			var rl = Gx05(2);
			var prl = Open05(rl, side, 1, entry, stop, mon1031);
			var rb = Bar05(entry + 0.5, entry - 0.5, entry, new DateTime(2024, 6, 3, 16, 0, 0)); rb.RollFlattenBar = true;
			Check(rl.Manage(prl, rb).Reason == "ROLL", S(side) + " GX: a held position is flattened before a splice (RollExit FlattenBeforeSplice)");
			// The cost floor: a stop closer than 14 ticks arrives widened.
			double nearEntry = side > 0 ? 5001 : 4979;
			double widened = _Sw05Rules.Widen(side, nearEntry, _Sw05Rules.Stop(side, vah, val), 14 * Tick);
			var wv = Gx05(1);
			var pw = Open05(wv, side, 1, nearEntry, widened, mon1031);
			Check(Near(pw.Stop, nearEntry - side * 3.5), S(side) + " GX floor: a 1-point composite-edge stop arrives widened to 14 ticks (" + pw.Stop + ")");
		}
		// Hold deadlines in trading sessions (GX HoldDeadline, the calendar-free arithmetic): Friday entries close Monday / Tuesday.
		var f1 = ExitSession.HoldDeadline(new DateTime(2024, 6, 7, 10, 31, 0), 1, 1555, null, null);
		var f2 = ExitSession.HoldDeadline(new DateTime(2024, 6, 7, 10, 31, 0), 2, 1555, null, null);
		Check(f1.At == new DateTime(2024, 6, 10, 15, 55, 0) && f2.At == new DateTime(2024, 6, 11, 15, 55, 0), "GX HoldDeadline: a Friday 10:31 entry with HoldSessions 1 / 2 exits Monday / Tuesday 15:55 ET");
		var m1 = ExitSession.HoldDeadline(mon1031, 1, 1555, null, null);
		Check(m1.At == new DateTime(2024, 6, 4, 15, 55, 0), "GX HoldDeadline: a Monday 10:31 entry with HoldSessions 1 exits Tuesday 15:55 ET");
	}
}
