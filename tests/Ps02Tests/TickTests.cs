using System;
using System.IO;
using PowerLanguage.Function;

// GX spec rev 1.3 §4.14.4 / §4.14.8 (tick rounding Phase 2): the PS-02 host rounds every order price before it is checked or sized
// (entries the harder way, stops and targets away from the entry, the widened stop re-rounded) with the MinMove / PriceScale tick (orderTick()).
// The source checks fail if the host rounding is removed.
static partial class Program
{
	static void Ticks()
	{
		string src = File.ReadAllText(Ps02Source()).Replace("\r\n", "\n");
		foreach (string r in new[] {
			"roundPx(EPriceRole.Stop, lng, _Ps02Rules.StructuralStop",
			"roundPx(EPriceRole.Stop, lng, _Ps02Rules.Widen",
			"roundPx(EPriceRole.Target, lng, _Ps02Rules.T1Level",
			"roundPx(EPriceRole.Target, lng, _Ps02Rules.PlanT1",
			"roundPx(EPriceRole.Target, lng, _Ps02Rules.NearestDestination",
		})
			Check(src.Contains(r), "rev 1.3 §4.14.4: the host rounds " + r + "(...)");
		Check(src.Contains("tickCfgFields()") && src.Contains("orderTick()") && !src.Contains("mkt.Tick = tickSize()"), "rev 1.3 §4.14.2 item 1 / §4.14.7: order prices and GX use orderTick() (MinMove / PriceScale); the CFG line carries tick(t) tickDp(d)");
	}
}
