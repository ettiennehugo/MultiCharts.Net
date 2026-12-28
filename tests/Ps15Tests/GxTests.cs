using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way PS-15's configureGx does: EntryProvided, SingleTarget in Points (|far edge -/+ 2 ticks - planned entry|),
// BreakEven Off, no trail, flat by 15:55 ET, TimeStopBars / TimeStopMinutes / MaxHoldDays 0, ExitAtT1 (a no-op under SingleTarget).
static partial class Program
{
	static ExitSession Gx15(double targetPoints)
	{
		var e = new ExitSession();
		ExitConfig c = e.Config;
		c.Embedded = true;
		c.InitialStop = EInitialStop.EntryProvided;
		c.TargetMode = ETargetMode.SingleTarget; c.T1Value = 0;
		c.FinalTargetUnit = ETriggerUnit.Points; c.FinalTargetValue = targetPoints;
		c.BreakEven = EBreakEven.Off; c.TrailMode = ETrailMode.None;
		c.SessionExit = ESessionExit.FlatBy; c.FlatByHHMM = 1555; c.MaxHoldDays = 0;
		c.TimeStopBars = 0; c.TimeStopMinutes = 0; c.NewsExitMinutes = 0; c.SingleLotMode = ESingleLotMode.ExitAtT1;
		e.Start(new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 14, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
		return e;
	}

	static ExitBar Bar15(double high, double low, double close, int hh = 10, int mm = 30)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = new DateTime(2024, 6, 4, hh, mm, 0), MinutesToNews = double.NaN, TrailLow = double.NaN, TrailHigh = double.NaN };
	}

	static ExitPosition Open15(ExitSession e, int side, int q, double entry, double stop)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, side > 0 ? "PS15LE" : "PS15SE", new DateTime(2024, 6, 4, 10, 1, 0), 0);
		return p;
	}

	static void Gx()
	{
		foreach (int side in new[] { +1, -1 })
		{
			// LVN 5000-5010; long signal close 5006 (short mirror 5004): stop 4999.75 / 5010.25 (7.25 / 6.25 points, wider than the 14-tick floor),
			// target 5009.5 / 5000.5 -> FinalTargetValue = |target - entry| = 3.5 points.
			double entry = side > 0 ? 5006 : 5004;
			double stop = _Ps15Rules.Widen(side, entry, _Ps15Rules.EdgeStop(side, 5000, 5010, 1, Tick), 14 * Tick);
			double target = _Ps15Rules.FarTarget(side, 5000, 5010, 2, Tick), pts = Math.Abs(target - entry);
			Check(Near(stop, side > 0 ? 4999.75 : 5010.25) && Near(pts, 3.5), S(side) + " plan: stop " + stop + ", target " + target + " (" + pts + " points)");
			var e = Gx15(pts);
			var p = Open15(e, side, 2, entry, stop);
			Check(Near(p.FinalLevel, target), S(side) + " GX target: SingleTarget in Points lands on the far edge -/+ 2 ticks (" + p.FinalLevel + ")");
			Check(p.T1Qty == 0 && double.IsNaN(p.T1Level), S(side) + " GX target: no T1 / partial (whole position; ExitAtT1 is a no-op)");
			Check(Near(p.Stop, stop), S(side) + " GX stop: the EntryProvided stop " + stop);
			// A narrow LVN (5004-5007, signal close 5006 long / 5005 short): the edge stop 2.25 / 2.25 points is widened to the 14-tick floor (3.5).
			double nEntry = side > 0 ? 5006 : 5005;
			double nStop = _Ps15Rules.Widen(side, nEntry, _Ps15Rules.EdgeStop(side, 5004, 5007, 1, Tick), 14 * Tick);
			var w = Gx15(Math.Abs(_Ps15Rules.FarTarget(side, 5004, 5007, 2, Tick) - nEntry));
			var pw = Open15(w, side, 1, nEntry, nStop);
			Check(Near(pw.Stop, nEntry - side * 3.5), S(side) + " GX floor: the narrow-LVN edge stop arrives widened to 14 ticks (" + pw.Stop + ")");
			Check(Near(pw.FinalLevel, _Ps15Rules.FarTarget(side, 5004, 5007, 2, Tick)), S(side) + " GX target: the far edge -/+ 2 ticks regardless of the widened stop (" + pw.FinalLevel + ")");
			// No break-even / trail: a run most of the way to the target leaves the stop where it was.
			var n = Gx15(pts);
			var pn = Open15(n, side, 2, entry, stop);
			n.Manage(pn, Bar15(side > 0 ? entry + 3.25 : entry + 0.25, side > 0 ? entry - 0.25 : entry - 3.25, side > 0 ? entry + 3 : entry - 3));
			Check(Near(pn.Stop, stop) && pn.Open, S(side) + " GX: no break-even or trail after a run short of the target (stop " + pn.Stop + ")");
			// The target fills.
			var t = Gx15(pts);
			var pt = Open15(t, side, 2, entry, stop);
			string tw = t.Manage(pt, Bar15(side > 0 ? 5009.75 : entry + 0.25, side > 0 ? entry - 0.25 : 5000.25, side > 0 ? 5009.5 : 5000.5)).Reason;
			Check(tw == "TARGET" && !pt.Open, S(side) + " GX: the far-edge target closes the whole position (" + tw + ")");
			// The stop.
			var st = Gx15(pts);
			var ps = Open15(st, side, 2, entry, stop);
			string sw = st.Manage(ps, Bar15(side > 0 ? entry + 0.25 : 5011, side > 0 ? 4999 : entry - 0.25, side > 0 ? 4999.5 : 5010.5)).Reason;
			Check(sw != null && sw.Contains("STOP") && !ps.Open, S(side) + " GX: a close back across the near edge stop closes the position (" + sw + ")");
			// Flat by 15:55 ET.
			var fb = Gx15(pts);
			var pf = Open15(fb, side, 2, entry, stop);
			Check(fb.Manage(pf, Bar15(entry + 0.5, entry - 0.5, entry, 15, 30)).Reason == null, S(side) + " GX: still open at 15:30 ET (no time stop)");
			string why = fb.Manage(pf, Bar15(entry + 0.5, entry - 0.5, entry, 15, 55)).Reason;
			Check(why == "FLATBY", S(side) + " GX: flat by 15:55 ET (" + why + ")");
		}
	}
}
