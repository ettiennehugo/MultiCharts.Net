using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way DV-23's configureGx does: EntryProvided stop, SingleTarget with FinalTargetUnit Points =
// |target - planned entry|, BreakEven Off, no trail, flat by 15:55 ET.
static partial class Program
{
	static ExitSession Gx23(double targetPoints)
	{
		var e = new ExitSession();
		ExitConfig c = e.Config;
		c.Embedded = true;
		c.InitialStop = EInitialStop.EntryProvided;
		c.TargetMode = ETargetMode.SingleTarget; c.T1Value = 0;
		c.FinalTargetUnit = ETriggerUnit.Points; c.FinalTargetValue = targetPoints;
		c.BreakEven = EBreakEven.Off;
		c.TrailMode = ETrailMode.None;
		c.SessionExit = ESessionExit.FlatBy; c.FlatByHHMM = 1555; c.MaxHoldDays = 0;
		c.TimeStopBars = 0; c.TimeStopMinutes = 0; c.NewsExitMinutes = 0;
		e.Start(new ExitMarket { Tick = Tick, Bpv = Bpv, FloorTicks = 14, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
		return e;
	}

	static ExitBar Bar23(double high, double low, double close, int hh = 11, int mm = 0)
	{
		return new ExitBar { High = high, Low = low, Close = close, Tick = Tick, Bpv = Bpv, BarMinutes = 1, TimeEt = new DateTime(2024, 6, 3, hh, mm, 0), MinutesToNews = double.NaN, TrailLow = double.NaN, TrailHigh = double.NaN };
	}

	static ExitPosition Open23(ExitSession e, int side, int q, double entry, double stop)
	{
		var p = new ExitPosition();
		e.Open(p, side > 0, entry, stop, entry, stop, q, Tick, Bpv, 100000, side > 0 ? "DV23LE" : "DV23SE", new DateTime(2024, 6, 3, 10, 36, 0), 0);
		return p;
	}

	static void Gx()
	{
		const double H = 5020, L = 5000, W = 20, M = 5010;
		foreach (int side in new[] { +1, -1 })
		{
			double entry = side > 0 ? 5013 : 5007;
			int sd; double target;
			Check(_Dv23Rules.Decide(true, false, entry, H, L, Tick, 1, 1, out sd, out target) == null && sd == side, S(side) + " GX setup decides");
			foreach (double k in new[] { 0.25, 0.4 })
			{
				double stop = _Dv23Rules.Stop(side, M, W, k);   // 0.25: 5 points beyond mid; 0.4: 8 points (both beyond the 14-tick floor)
				var e = Gx23(Math.Abs(target - entry));
				var p = Open23(e, side, 2, entry, stop);
				Check(Near(p.FinalLevel, target), S(side) + " StopIb " + k + ": Points |target - entry| puts the limit at the IB extreme -/+ 1 tick (" + p.FinalLevel + ")");
				Check(Near(p.Stop, stop) && p.T1Qty == 0 && double.IsNaN(p.T1Level), S(side) + " StopIb " + k + ": EntryProvided stop " + stop + ", no T1");
				// No break-even / trail after a run that stops 1 tick short of the target.
				double run = target - side * Tick;
				Check(e.Manage(p, Bar23(side > 0 ? run : entry, side > 0 ? entry : run, run)).Reason == null && Near(p.Stop, stop) && p.Open, S(side) + " StopIb " + k + ": open 1 tick short of the target, stop unchanged (BreakEven Off)");
				string hit = e.Manage(p, Bar23(side > 0 ? target : entry, side > 0 ? entry : target, target, 11, 1)).Reason;
				Check(hit == "TARGET" && !p.Open, S(side) + " StopIb " + k + ": a touch of the target fills (" + hit + ")");
				// Stop.
				var es = Gx23(Math.Abs(target - entry));
				var ps = Open23(es, side, 1, entry, stop);
				string sr = es.Manage(ps, Bar23(side > 0 ? entry : stop + 0.5, side > 0 ? stop - 0.5 : entry, stop)).Reason;
				Check(sr == "STOP" && !ps.Open, S(side) + " StopIb " + k + ": the stop fills (" + sr + ")");
			}
			// Flat by 15:55 ET.
			double st2 = _Dv23Rules.Stop(side, M, W, 0.25);
			var fb = Gx23(Math.Abs(target - entry));
			var pf = Open23(fb, side, 2, entry, st2);
			Check(fb.Manage(pf, Bar23(entry + 0.5, entry - 0.5, entry, 15, 54)).Reason == null, S(side) + " still open at 15:54 ET");
			string fw = fb.Manage(pf, Bar23(entry + 0.5, entry - 0.5, entry, 15, 55)).Reason;
			Check(fw == "FLATBY", S(side) + " flat by 15:55 ET (" + fw + ")");
			// Cost floor: a narrow IB (2 points) puts the 0.25 stop 0.5 points from mid; the 14-tick floor widens it.
			double nEntry = side > 0 ? 5001.25 : 5000.75, nStop = _Dv23Rules.Stop(side, 5001, 2, 0.25);
			double widened = _Dv23Rules.Widen(side, nEntry, nStop, 14 * Tick);
			var w = Gx23(0.5);
			var pw = Open23(w, side, 1, nEntry, widened);
			Check(Near(pw.Stop, nEntry - side * 3.5), S(side) + " floor: a narrow-IB stop widened to 14 ticks (" + pw.Stop + ")");
		}
	}
}
