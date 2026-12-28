using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way AV-07's configureGx does: EntryProvided, SingleTarget, FinalTargetUnit Points = 1.5 R,
// no BE, no trail, flat by 15:55 ET.
static partial class Program
{
	static ExitSession Gx07(double targetPoints)
	{
		var e = new ExitSession();
		ExitConfig c = e.Config;
		c.Embedded = true;
		c.InitialStop = EInitialStop.EntryProvided;
		c.TargetMode = ETargetMode.SingleTarget; c.T1Value = 0;
		c.FinalTargetUnit = ETriggerUnit.Points; c.FinalTargetValue = targetPoints;
		c.BreakEven = EBreakEven.Off; c.TrailMode = ETrailMode.None;
		c.SessionExit = ESessionExit.FlatBy; c.FlatByHHMM = 1555; c.MaxHoldDays = 0;
		c.TimeStopBars = 0; c.TimeStopMinutes = 0; c.NewsExitMinutes = 0;
		e.Start(new ExitMarket { Tick = 0.25, Bpv = 50, FloorTicks = 14, BarMinutes = 1, BarKind = EGxBarKind.Minute, ResolutionLabel = "1 min" });
		return e;
	}

	static void Gx()
	{
		const double tick = 0.25;
		foreach (int side in new[] { +1, -1 })
		{
			double trig = _Av07Rules.Trigger(side, 5002, 4998, tick);
			double structural = _Av07Rules.Stop(side, 5005, 4990, tick);
			double widened = _Av07Rules.Widen(side, trig, structural, 0);
			double target = _Av07Rules.Target(side, trig, widened, 1.5);
			var e = Gx07(Math.Abs(target - trig));
			var p = new ExitPosition();
			e.Open(p, side > 0, trig, widened, trig, structural, 2, tick, 50, 100000, side > 0 ? "AV07LE" : "AV07SE", new DateTime(2024, 6, 3, 10, 21, 0), 0);
			Check(Near(p.FinalLevel, target), S(side) + " GX target: trigger +/- 1.5 R (" + p.FinalLevel + " vs " + target + ")");
			Check(Near(p.Stop, widened), S(side) + " GX stop: the EntryProvided stop (" + p.Stop + " vs " + widened + ")");
			Check(p.T1Qty == 0, S(side) + " GX: no partial");
		}
	}
}
