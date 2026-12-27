using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way PS-07's configureGx does: R1 / R15 SingleTarget in R multiples, Trail = no target +
// BarExtreme from Immediately, BreakEven Off in every cell, flat by 15:55 ET, and the 11:30 time stop as Invalidate.
static partial class Program
{
	enum Cell { R1, R15, Trail }

	static ExitSession Gx07(Cell cell)
	{
		var e = new ExitSession();
		ExitConfig c = e.Config;
		c.Embedded = true;
		c.InitialStop = EInitialStop.EntryProvided;
		c.BreakEven = EBreakEven.Off;
		c.FinalTargetUnit = ETriggerUnit.RMultiple;
		if (cell == Cell.Trail) { c.TargetMode = ETargetMode.None; c.T1Value = 0; c.FinalTargetValue = 0; c.TrailMode = ETrailMode.BarExtreme; c.TrailStart = ETrailStart.Immediately; }
		else { c.TargetMode = ETargetMode.SingleTarget; c.T1Value = 0; c.FinalTargetValue = cell == Cell.R1 ? _Ps07Rules.TargetR1 : _Ps07Rules.TargetR15; c.TrailMode = ETrailMode.None; }
		c.SessionExit = ESessionExit.FlatBy; c.FlatByHHMM = 1555; c.MaxHoldDays = 0;
		c.TimeStopBars = 0; c.TimeStopMinutes = 0; c.NewsExitMinutes = 0;
		e.Start(new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 14, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
		return e;
	}

	static ExitBar Bar07(double high, double low, double close, int hh = 10, int mm = 30, bool invalidate = false, double trailLow = double.NegativeInfinity, double trailHigh = double.PositiveInfinity)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = new DateTime(2024, 6, 3, hh, mm, 0), MinutesToNews = double.NaN, TrailLow = trailLow, TrailHigh = trailHigh, Invalidate = invalidate };
	}

	static ExitPosition Open07(ExitSession e, int side, int q, double entry, double stop)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, side > 0 ? "PS07LE" : "PS07SE", new DateTime(2024, 6, 3, 10, 1, 0), 0);
		return p;
	}

	static void Gx()
	{
		foreach (int side in new[] { +1, -1 })
		{
			double entry = 5011, stop = side > 0 ? 5006 : 5016;   // R = 5 points (beyond the 14-tick floor)
			foreach (Cell cell in new[] { Cell.R1, Cell.R15 })
			{
				double tr = cell == Cell.R1 ? 1.0 : 1.5;
				var e = Gx07(cell);
				var p = Open07(e, side, 2, entry, stop);
				Check(Near(p.FinalLevel, entry + side * tr * 5) && Near(p.FinalLevel, _Ps07Rules.Target(side, entry, stop, tr)), S(side) + " GX " + cell + ": SingleTarget at entry +/- " + tr + " x R (" + p.FinalLevel + ")");
				Check(p.T1Qty == 0 && double.IsNaN(p.T1Level), S(side) + " GX " + cell + ": no T1 / partial (whole position)");
				Check(Near(p.Stop, stop), S(side) + " GX " + cell + ": the EntryProvided stop " + stop);
				if (cell == Cell.R1)
				{
					string hit = e.Manage(p, Bar07(side > 0 ? 5016.25 : 5011.5, side > 0 ? 5010.5 : 5005.75, side > 0 ? 5016 : 5006)).Reason;
					Check(hit == "TARGET", S(side) + " GX R1: a 1 R run fills the 1.0 R target (" + hit + ")");
				}
				else
				{
					// BreakEven Off (B3): a bar that runs 1.2 R in favour (short of the 1.5 R target) leaves the stop where it was.
					string none = e.Manage(p, Bar07(side > 0 ? 5017 : 5011.5, side > 0 ? 5010.5 : 5005, side > 0 ? 5016.75 : 5005.25)).Reason;
					Check(none == null && Near(p.Stop, stop) && p.Open, S(side) + " GX R15: no break-even after a 1.2 R run (stop " + p.Stop + ")");
				}
			}
			// exitPlan hands GX the cost-floor-widened stop; R and the 1.5 R target follow it.
			double widened = _Ps07Rules.Widen(side, entry, entry - side * 2, 14 * Tick);
			var w = Gx07(Cell.R15);
			var pw = Open07(w, side, 1, entry, widened);
			Check(Near(pw.Stop, entry - side * 3.5) && Near(pw.FinalLevel, entry + side * 5.25), S(side) + " GX floor: widened 14-tick stop, target 1.5 x 3.5 = 5.25 (" + pw.FinalLevel + ")");

			// Trail cell (EX-05): no target; +/- infinity leaves the stop; a pivot level moves it one tick past the raw pivot price; BE off.
			var t = Gx07(Cell.Trail);
			var pt = Open07(t, side, 2, entry, stop);
			Check(double.IsNaN(pt.FinalLevel) || pt.FinalLevel == 0 || !t.FinalOn, S(side) + " GX Trail: no final target");
			t.Manage(pt, Bar07(side > 0 ? 5017 : 5011.5, side > 0 ? 5010.5 : 5005, side > 0 ? 5016.5 : 5005.5));
			Check(Near(pt.Stop, stop) && pt.Open, S(side) + " GX Trail: +/- infinity (no pivot after the fill yet) keeps the stop and no break-even after a 1 R run (" + pt.Stop + ")");
			double pivot = side > 0 ? 5009 : 5013, tl, th;
			_Ps07Rules.Ex05Level(side, pivot, out tl, out th);
			t.Manage(pt, Bar07(side > 0 ? 5017 : 5012, side > 0 ? 5011 : 5005, side > 0 ? 5016 : 5006, 10, 40, false, tl, th));
			Check(Near(pt.Stop, pivot - side * Tick), S(side) + " GX Trail: EX-05 stop one tick past the raw pivot (" + pt.Stop + ")");

			// 11:30 time stop: the host sets GxInvalidate (bar.Invalidate) and GX exits INVALIDATE; still open at 11:29 without it.
			foreach (Cell cell in new[] { Cell.R1, Cell.R15, Cell.Trail })
			{
				var ts = Gx07(cell);
				var pts = Open07(ts, side, 2, entry, stop);
				Check(ts.Manage(pts, Bar07(entry + 0.5, entry - 0.5, entry, 11, 29)).Reason == null, S(side) + " GX " + cell + ": still open at 11:29 ET");
				string why = ts.Manage(pts, Bar07(entry + 0.5, entry - 0.5, entry, 11, 30, true)).Reason;
				Check(why == "INVALIDATE" && _Ps07Rules.ExitLabel(why, Et(11, 31), 1130) == "TIME", S(side) + " GX " + cell + ": 11:30 time stop through Invalidate (" + why + " -> TIME)");
			}
			// Same-bar precedence: a stop hit on the 11:30 bar is a STOP, not the time stop.
			var sb = Gx07(Cell.R15);
			var psb = Open07(sb, side, 2, entry, stop);
			string sw = sb.Manage(psb, Bar07(side > 0 ? entry : stop + 0.5, side > 0 ? stop - 0.5 : entry, entry, 11, 30, true)).Reason;
			Check(sw == "STOP", S(side) + " GX: stop before invalidate on the same bar (" + sw + ")");
			// Flat by 15:55 ET (the safety net).
			var fb = Gx07(Cell.R15);
			var pf = Open07(fb, side, 2, entry, stop);
			string fw = fb.Manage(pf, Bar07(entry + 0.5, entry - 0.5, entry, 15, 55)).Reason;
			Check(fw == "FLATBY", S(side) + " GX: flat by 15:55 ET (" + fw + ")");
		}
	}
}
