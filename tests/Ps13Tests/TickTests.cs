using System;
using System.IO;
using PowerLanguage.Function;

// GX spec rev 1.3 §4.14.4 / §4.14.8 (tick rounding Phase 2): the PS-13 host rounds every order price before it is checked or sized
// (entries the harder way, stops and targets away from the entry, the widened stop re-rounded) with the MinMove / PriceScale tick (orderTick()).
// The source checks fail if the host rounding is removed.
static partial class Program
{
	static void Ticks()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Ps13.cs")).Replace("\r\n", "\n");
		foreach (string r in new[] {
			"TickGrid.Round(EPriceRole.StopEntry, Side > 0, _Ps13Rules.HlStopPrice",
			"roundPx(EPriceRole.LimitEntry, side > 0, level",
			"roundPx(EPriceRole.Stop, lng, _Ps13Rules.StructuralStop",
			"roundPx(EPriceRole.Stop, lng, _Ps13Rules.Widen",
			"roundPx(EPriceRole.Target, lng, _Ps13Rules.Target",
		})
			Check(src.Contains(r), "rev 1.3 §4.14.4: the host rounds " + r + "(...)");
		Check(src.Contains("tickCfgFields()") && src.Contains("orderTick()") && !src.Contains("mkt.Tick = tickSize()"), "rev 1.3 §4.14.2 item 1 / §4.14.7: order prices and GX use orderTick() (MinMove / PriceScale); the CFG line carries tick(t) tickDp(d)");
		Check(_Ps13Rules.StopOk(+1, 5000, 4999.75, 0.25) && !_Ps13Rules.StopOk(+1, 5000, 4999.76, 0.25) && _Ps13Rules.StopOk(-1, 5000, 5000.25, 0.25) && !_Ps13Rules.StopOk(-1, 5000, 5000.24, 0.25), "StopOk passes and fails exactly at 1 tick");
		Check(_Ps13Rules.StopOk(+1, 0.00002137, 0.00002136, 1e-8) && !_Ps13Rules.StopOk(+1, 0.00002137, 0.0000213605, 1e-8) && !_Ps13Rules.StopOk(-1, 0.00002137, 0.0000213795, 1e-8), "StopOk on a 1e-8 tick: 1 tick passes, 0.95 tick fails (the absolute 1e-9 accepted it)");
	}
}
