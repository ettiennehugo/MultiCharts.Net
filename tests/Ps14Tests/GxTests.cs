using System;
using PowerLanguage.Function;

// The GX engine (GX_OFFMC, linked) configured the way PS-14's configureGx does: EntryProvided, SingleTarget, FinalTargetUnit Points = |entry - target|,
// no BE, no trail, flat by 15:55 ET. The stop is the level-based widened stop (level +/- max(1 tick, floor)).
static partial class Program
{
	static ExitSession Gx14(double targetPoints)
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
			foreach (bool poc in new[] { true, false })
			{
				double level = side > 0 ? 4996 : 5004, entry = side > 0 ? 4998 : 5002;
				double st, wd, tg; bool fp;
				string pre = _Ps14Rules.PreSizeCheck(side, entry, level, tick, 14, poc, side > 0 ? 5006 : 4994, out st, out wd, out tg, out fp);
				Check(pre == null && fp == poc, S(side) + " pre-size ok, target source " + (poc ? "POC" : "1 R"));
				var e = Gx14(Math.Abs(tg - entry));
				var p = new ExitPosition();
				e.Open(p, side > 0, entry, wd, entry, wd, 2, tick, 50, 100000, side > 0 ? "PS14LE" : "PS14SE", new DateTime(2024, 6, 3, 11, 26, 0), 0);
				Check(Near(p.FinalLevel, tg), S(side) + " GX target (" + p.FinalLevel + " vs " + tg + ")");
				Check(Near(p.Stop, wd) && Near(wd, side > 0 ? level - 14 * tick : level + 14 * tick), S(side) + " GX stop: the level-based widened stop is not moved (" + p.Stop + " vs " + wd + ")");
				Check(p.T1Qty == 0, S(side) + " GX: no partial");
			}
		}
	}
}
