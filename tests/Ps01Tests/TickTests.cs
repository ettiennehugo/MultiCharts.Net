using System;
using System.IO;
using PowerLanguage.Function;

// GX spec rev 1.3 §4.14.4 / §4.14.8 (tick rounding Phase 2): the PS-01 host rounds every order price before it is checked or sized
// (entries the harder way, stops and targets away from the entry, the widened stop re-rounded) with the MinMove / PriceScale tick (orderTick()).
// The source checks fail if the host rounding is removed.
static partial class Program
{
	static void Ticks()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "_PS_01_BalanceBreakPullback.cs")).Replace("\r\n", "\n");
		foreach (string r in new[] {
			"roundPx(EPriceRole.StopEntry, lng, _Ps01Rules.TriggerPrice",
			"roundPx(EPriceRole.Stop, lng, _Ps01Rules.StructuralStop",
			"roundPx(EPriceRole.Stop, lng, _Ps01Rules.Widen",
			"roundPx(EPriceRole.Target, lng, _Ps01Rules.T1Level",
			"roundPx(EPriceRole.Target, lng, _Ps01Rules.NearestDestination",
			"roundPx(EPriceRole.Target, lng, _Ps01Rules.NextHvnTarget",
		})
			Check(src.Contains(r), "rev 1.3 §4.14.4: the host rounds " + r + "(...)");
		Check(src.Contains("tickCfgFields()") && src.Contains("orderTick()") && !src.Contains("mkt.Tick = tickSize()"), "rev 1.3 §4.14.2 item 1 / §4.14.7: order prices and GX use orderTick() (MinMove / PriceScale); the CFG line carries tick(t) tickDp(d)");
		// GX spec rev 1.3 §4.14.4 step 4: StopOk on the rounded structural stop, before the widened-stop check (fails if the structural check is removed)
		int sIdx = src.IndexOf("!_Ps01Rules.StopOk(m_side, trigger, structural, tick)", StringComparison.Ordinal), wIdx = src.IndexOf("!(m_side * (trigger - widened) > 0)", StringComparison.Ordinal);
		Check(sIdx > 0 && wIdx > sIdx, "rev 1.3 §4.14.4 step 4: PS-01 checks StopOk on the rounded structural stop before the widened-stop check");
		Check(src.Contains("skip(\"stop-beyond-entry\", \"side(\" + m_side"), "PS-01 structural stop on or across the trigger skips as stop-beyond-entry");
		Check(_Ps01Rules.StopOk(+1, 5000, 4999.75, 0.25) && !_Ps01Rules.StopOk(+1, 5000, 5000, 0.25) && !_Ps01Rules.StopOk(+1, 5000, 5000.25, 0.25) && _Ps01Rules.StopOk(-1, 5000, 5000.25, 0.25) && !_Ps01Rules.StopOk(-1, 5000, 5000, 0.25) && !_Ps01Rules.StopOk(-1, 5000, 4999.75, 0.25) && !_Ps01Rules.StopOk(+1, 5000, double.NaN, 0.25), "StopOk: a structural stop on or across the entry fails, 1 tick beyond passes");
		Check(_Ps01Rules.StopOk(+1, 0.00002137, 0.00002136, 1e-8) && !_Ps01Rules.StopOk(+1, 0.00002137, 0.000021365, 1e-8), "StopOk on a 1e-8 tick: 1 tick passes, 0.5 tick fails");
	}
}
