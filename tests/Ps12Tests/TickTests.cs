using System;
using System.IO;
using PowerLanguage.Function;

// GX spec rev 1.3 §4.14.4 / §4.14.8 (tick rounding Phase 2): the PS-12 host rounds every order price before it is checked or sized
// (entries the harder way, stops and targets away from the entry, the widened stop re-rounded) with the MinMove / PriceScale tick (orderTick()).
// The source checks fail if the host rounding is removed.
static partial class Program
{
	static void Ticks()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Ps12.cs")).Replace("\r\n", "\n");
		foreach (string r in new[] {
			"TickGrid.Round(EPriceRole.LimitEntry, side > 0, b.RowPrice",
			"roundPx(EPriceRole.Stop, lng, _PS12Rules.StructuralStop",
			"roundPx(EPriceRole.Stop, lng, _PS12Rules.Widen",
			"roundPx(EPriceRole.Target, lng, p.price",
		})
			Check(src.Contains(r), "rev 1.3 §4.14.4: the host rounds " + r + "(...)");
		Check(src.Contains("tickCfgFields()") && src.Contains("orderTick()") && !src.Contains("mkt.Tick = tickSize()"), "rev 1.3 §4.14.2 item 1 / §4.14.7: order prices and GX use orderTick() (MinMove / PriceScale); the CFG line carries tick(t) tickDp(d)");
		Check(_PS12Rules.StopBeyondEntry(+1, 4999.75, 5000, 0.25) && !_PS12Rules.StopBeyondEntry(+1, 4999.76, 5000, 0.25) && _PS12Rules.StopBeyondEntry(-1, 5000.25, 5000, 0.25) && !_PS12Rules.StopBeyondEntry(-1, 5000.24, 5000, 0.25), "StopBeyondEntry passes and fails exactly at 1 tick");
		Check(_PS12Rules.StopBeyondEntry(+1, 0.00002136, 0.00002137, 1e-8) && !_PS12Rules.StopBeyondEntry(+1, 0.0000213605, 0.00002137, 1e-8) && !_PS12Rules.StopBeyondEntry(-1, 0.0000213795, 0.00002137, 1e-8), "StopBeyondEntry on a 1e-8 tick: 1 tick passes, 0.95 tick fails (the absolute 1e-9 accepted it)");
	}
}
