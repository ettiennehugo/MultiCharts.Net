using System;
using System.IO;
using PowerLanguage.Function;

// GX spec rev 1.3 §4.14.4 / §4.14.8 (tick rounding Phase 2): the PS-24 host rounds every order price before it is checked or sized
// (entries the harder way, stops and targets away from the entry, the widened stop re-rounded) with the MinMove / PriceScale tick (orderTick()).
// The source checks fail if the host rounding is removed.
static partial class Program
{
	static void Ticks()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Ps24.cs")).Replace("\r\n", "\n");
		foreach (string r in new[] {
			"roundPx(EPriceRole.Stop, side > 0, _Ps24Rules.LevelStop",
			"roundPx(EPriceRole.Stop, side > 0, _Ps24Rules.Widen",
			"roundPx(EPriceRole.StopEntry, side > 0, trigger",
			"roundPx(EPriceRole.Stop, side > 0, structural",
			"roundPx(EPriceRole.Target, side > 0, _Ps24Rules.Target",
		})
			Check(src.Contains(r), "rev 1.3 §4.14.4: the host rounds " + r + "(...)");
		Check(src.Contains("tickCfgFields()") && src.Contains("orderTick()") && !src.Contains("mkt.Tick = tickSize()"), "rev 1.3 §4.14.2 item 1 / §4.14.7: order prices and GX use orderTick() (MinMove / PriceScale); the CFG line carries tick(t) tickDp(d)");
		// GX spec rev 1.3 §4.14.4 step 4: the structural-stop check is the tick-relative StopOk (1 tick beyond), no longer the sign-only StopValid
		Check(src.Contains("_Ps24Rules.StopOk(side, entry, structural, tick)") && !src.Contains("!_Ps24Rules.StopValid("), "rev 1.3 §4.14.4 step 4: PS-24 checks the structural stop with the tick-relative StopOk: _Ps24Rules.StopOk(side, entry, structural, tick)");
		Check(src.Contains("_Ps24Rules.StopOk(side, trigger, structural, orderTick())") && !src.Contains("!_Ps24Rules.StopValid("), "rev 1.3 §4.14.4 step 4: PS-24 checks the structural stop with the tick-relative StopOk: _Ps24Rules.StopOk(side, trigger, structural, orderTick())");
		Check(_Ps24Rules.StopOk(+1, 5000, 4999.75, 0.25) && !_Ps24Rules.StopOk(+1, 5000, 5000, 0.25) && !_Ps24Rules.StopOk(+1, 5000, 5000.25, 0.25) && _Ps24Rules.StopOk(-1, 5000, 5000.25, 0.25) && !_Ps24Rules.StopOk(-1, 5000, 5000, 0.25) && !_Ps24Rules.StopOk(-1, 5000, 4999.75, 0.25) && !_Ps24Rules.StopOk(+1, 5000, double.NaN, 0.25), "StopOk: a structural stop on or across the entry fails, 1 tick beyond passes");
		Check(_Ps24Rules.StopOk(+1, 0.00002137, 0.00002136, 1e-8) && !_Ps24Rules.StopOk(+1, 0.00002137, 0.000021365, 1e-8), "StopOk on a 1e-8 tick: 1 tick passes, 0.5 tick fails");
	}
}
