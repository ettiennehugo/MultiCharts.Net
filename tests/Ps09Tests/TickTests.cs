using System;
using System.IO;
using PowerLanguage.Function;

// GX spec rev 1.3 §4.14.4 / §4.14.8 (tick rounding Phase 2): the PS-09 host rounds every order price before it is checked or sized
// (entries the harder way, stops and targets away from the entry, the widened stop re-rounded) with the MinMove / PriceScale tick (orderTick()).
// The source checks fail if the host rounding is removed.
static partial class Program
{
	static void Ticks()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Ps09.cs")).Replace("\r\n", "\n");
		foreach (string r in new[] {
			"TickGrid.Round(EPriceRole.StopEntry, side > 0, _Ps09Rules.Trigger",
			"TickGrid.Round(EPriceRole.Stop, side > 0, _Ps09Rules.StructuralStop",
			"TickGrid.Round(EPriceRole.Target, side > 0, _Ps09Rules.Target",
			"roundPx(EPriceRole.Stop, side > 0, _Ps09Rules.Widen",
		})
			Check(src.Contains(r), "rev 1.3 §4.14.4: the host rounds " + r + "(...)");
		Check(src.Contains("tickCfgFields()") && src.Contains("orderTick()") && !src.Contains("mkt.Tick = tickSize()"), "rev 1.3 §4.14.2 item 1 / §4.14.7: order prices and GX use orderTick() (MinMove / PriceScale); the CFG line carries tick(t) tickDp(d)");
		// The C-bar evaluation (a testable _Ps09Day step) builds every price on the grid: off-grid IB and C bar, tick 0.25.
		var ds = new _Ps09Day();
		Check(ds.Evaluate(5010.1, 5000, 5010.6, 5006.1, 5008, 0.5, 0.5, false, 0.25) == null && ds.Side == -1, "short failure with off-grid IB / C bar evaluates");
		Check(ds.Trigger == 5005.75 && ds.Stop == 5011.0 && ds.Target == 5005.0, "short: sell stop C low - 1 tick (5005.85) rounds down, stop C high + 1 tick (5010.85) rounds up, IB-mid target (5005.05) rounds down (" + ds.Trigger + " / " + ds.Stop + " / " + ds.Target + ")");
		var dl = new _Ps09Day();
		Check(dl.Evaluate(5010, 4999.9, 5003.9, 4999.4, 5002, 0.5, 0.5, false, 0.25) == null && dl.Side == +1, "long failure with off-grid IB / C bar evaluates");
		Check(dl.Trigger == 5004.25 && dl.Stop == 4999.0 && dl.Target == 5005.0, "long: buy stop C high + 1 tick (5004.15) rounds up, stop C low - 1 tick (4999.15) rounds down, IB-mid target (5004.95) rounds up (" + dl.Trigger + " / " + dl.Stop + " / " + dl.Target + ")");
		var d6 = new _Ps09Day();
		Check(d6.Evaluate(1.08440, 1.08300, 1.084431, 1.083802, 1.0839, 0.00003, 0.00003, true, 0.00005) == null && d6.Side == -1 && d6.Trigger == 1.08375 && d6.Stop == 1.0845 && d6.Target == 1.083,
			"6E (tick 0.00005, MinMove 5): the sell stop, the stop and the opposite-edge target are on the 0.00005 grid (" + d6.Trigger + " / " + d6.Stop + " / " + d6.Target + ")");
	}
}
