using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way A2-13's configureGx does (spec 23 section 5): EntryProvided stop, BreakEven Off, no trail, flat by
// 15:55 ET, SingleLotMode ExitAtT1; Hold OneR = SingleTarget 1 R, Hold AvwapTrail = TargetMode None with the trail as Invalidate, Fail = SingleTarget in Points.
static partial class Program
{
	enum GxKind { OneR, AvwapTrail, FailPoints }

	static ExitSession Gx13(GxKind kind, double points = 0)
	{
		var e = new ExitSession();
		ExitConfig c = e.Config;
		c.Embedded = true;
		c.InitialStop = EInitialStop.EntryProvided;
		c.T1Value = 0;
		if (kind == GxKind.FailPoints) { c.TargetMode = ETargetMode.SingleTarget; c.FinalTargetUnit = ETriggerUnit.Points; c.FinalTargetValue = points; }
		else if (kind == GxKind.AvwapTrail) { c.TargetMode = ETargetMode.None; c.FinalTargetUnit = ETriggerUnit.RMultiple; c.FinalTargetValue = 0; }
		else { c.TargetMode = ETargetMode.SingleTarget; c.FinalTargetUnit = ETriggerUnit.RMultiple; c.FinalTargetValue = 1.0; }
		c.BreakEven = EBreakEven.Off; c.TrailMode = ETrailMode.None;
		c.SessionExit = ESessionExit.FlatBy; c.FlatByHHMM = 1555; c.MaxHoldDays = 0;
		c.TimeStopBars = 0; c.TimeStopMinutes = 0; c.NewsExitMinutes = 0;
		c.SingleLotMode = ESingleLotMode.ExitAtT1;
		e.Start(new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 14, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
		return e;
	}

	static ExitBar Bar13(double high, double low, double close, int hh = 11, int mm = 0, bool invalidate = false)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = new DateTime(2024, 6, 3, hh, mm, 0), MinutesToNews = double.NaN, TrailLow = double.NaN, TrailHigh = double.NaN, Invalidate = invalidate };
	}

	static ExitPosition Open13(ExitSession e, int side, int q, double entry, double stop)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, side > 0 ? "A213LE" : "A213SE", new DateTime(2024, 6, 3, 10, 20, 0), 0);
		return p;
	}

	static void Gx()
	{
		foreach (int side in new[] { +1, -1 })
		{
			string n = side > 0 ? "L" : "S";
			// Hold: AVWAP 5000, ATR5 10 -> stop 0.30 x 10 = 3 beyond AVWAP; signal close 5002 (short 4998) -> R = 5 (beyond the 14-tick floor).
			double entry = 5000 + side * 2, stop = _A213Rules.HoldStop(side, 5000, 0.30, 10);
			var e = Gx13(GxKind.OneR);
			var p = Open13(e, side, 2, entry, stop);
			Check(Near(p.Stop, stop) && Near(p.FinalLevel, entry + side * 5) && p.T1Qty == 0, n + " GX OneR: stop " + stop + ", the whole position targets entry +/- 1 R (" + p.FinalLevel + ")");
			string why = e.Manage(p, Bar13(side > 0 ? entry + 5.25 : entry + 0.5, side > 0 ? entry - 0.5 : entry - 5.25, entry + side * 5)).Reason;
			Check(why == "TARGET", n + " GX OneR: 1 R closes the whole position (" + why + ")");
			var b = Gx13(GxKind.OneR);
			var pb = Open13(b, side, 1, entry, stop);
			b.Manage(pb, Bar13(side > 0 ? entry + 4.5 : entry + 0.5, side > 0 ? entry - 0.5 : entry - 4.5, entry + side * 4));
			Check(Near(pb.Stop, stop) && pb.Open, n + " GX: no break-even or trail after a 0.9 R run (stop " + pb.Stop + ")");
			var s = Gx13(GxKind.OneR);
			var ps = Open13(s, side, 1, entry, stop);
			why = s.Manage(ps, Bar13(side > 0 ? entry + 0.5 : stop + 0.5, side > 0 ? stop - 0.5 : entry - 0.5, entry)).Reason;
			Check(why == "STOP", n + " GX: the frozen Hold stop fills (" + why + ")");

			// AvwapTrail: no target; the trail exits through Invalidate (reason INVALIDATE) and only then.
			var t = Gx13(GxKind.AvwapTrail);
			var pt = Open13(t, side, 2, entry, stop);
			Check(double.IsNaN(pt.FinalLevel) || !t.FinalOn, n + " GX AvwapTrail: TargetMode None, no target level");
			Check(t.Manage(pt, Bar13(side > 0 ? entry + 8 : entry + 0.5, side > 0 ? entry - 0.5 : entry - 8, entry + side * 7)).Reason == null && pt.Open, n + " GX AvwapTrail: a +1.6 R bar does not exit without a target");
			why = t.Manage(pt, Bar13(entry + 1, entry - 1, entry, 11, 5, true)).Reason;
			Check(why == "INVALIDATE", n + " GX AvwapTrail: GxInvalidate exits at market (" + why + ")");

			// Fail: the short trade on a gap up (side -1 here mirrors a gap down long). Points target = |target - entry|.
			double fe = 4995, fstop = side > 0 ? 4990 : 5000, target = side > 0 ? 5007 : 4983, pts = Math.Abs(target - fe);
			var f = Gx13(GxKind.FailPoints, pts);
			var pf = Open13(f, side, 1, fe, fstop);
			Check(Near(pf.FinalLevel, target), n + " GX Fail: SingleTarget in Points lands on the prior value edge / prior close (" + pf.FinalLevel + ")");
			why = f.Manage(pf, Bar13(side > 0 ? target + 0.25 : fe + 0.5, side > 0 ? fe - 0.5 : target - 0.25, target)).Reason;
			Check(why == "TARGET", n + " GX Fail: the target fills (" + why + ")");

			// Flat by 15:55 ET.
			var fb = Gx13(GxKind.OneR);
			var pfb = Open13(fb, side, 2, entry, stop);
			Check(fb.Manage(pfb, Bar13(entry + 0.5, entry - 0.5, entry, 15, 54)).Reason == null, n + " GX: still open at 15:54 ET");
			why = fb.Manage(pfb, Bar13(entry + 0.5, entry - 0.5, entry, 15, 55)).Reason;
			Check(why == "FLATBY", n + " GX: flat by 15:55 ET (" + why + ")");

			// The cost floor: a 1-point Hold stop arrives widened to 14 ticks.
			double widened = _A213Rules.Widen(side, entry, entry - side * 1, 14 * Tick);
			var w = Gx13(GxKind.OneR);
			var pw = Open13(w, side, 1, entry, widened);
			Check(Near(pw.Stop, entry - side * 3.5) && Near(pw.FinalLevel, entry + side * 3.5), n + " GX floor: the widened 14-tick stop, 1 R target follows it (" + pw.Stop + " / " + pw.FinalLevel + ")");
		}
	}
}
