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
		// GX spec rev 1.3 §4.14.4 step 4: StopOk on the rounded structural and widened stops before proposeSize (fails if either is removed)
		int sIdx = src.IndexOf("!_Ps02Rules.StopOk(side, c, structural, tick) || !_Ps02Rules.StopOk(side, c, widened, tick)", StringComparison.Ordinal), qIdx = src.IndexOf("int q = proposeSize(side, c, structural, widened);", StringComparison.Ordinal);
		Check(sIdx > 0 && qIdx > sIdx && src.IndexOf("skip(\"stop-beyond-entry\"", sIdx, StringComparison.Ordinal) < qIdx, "rev 1.3 §4.14.4 step 4: PS-02 checks StopOk on the structural and the widened stop before proposeSize, skip stop-beyond-entry");
		Check(_Ps02Rules.StopOk(+1, 5000, 4999.75, 0.25) && !_Ps02Rules.StopOk(+1, 5000, 5000, 0.25) && !_Ps02Rules.StopOk(+1, 5000, 5000.25, 0.25) && _Ps02Rules.StopOk(-1, 5000, 5000.25, 0.25) && !_Ps02Rules.StopOk(-1, 5000, 5000, 0.25) && !_Ps02Rules.StopOk(-1, 5000, 4999.75, 0.25) && !_Ps02Rules.StopOk(+1, 5000, double.NaN, 0.25), "StopOk: a structural stop on or across the entry fails, 1 tick beyond passes");
		Check(_Ps02Rules.StopOk(+1, 0.00002137, 0.00002136, 1e-8) && !_Ps02Rules.StopOk(+1, 0.00002137, 0.000021365, 1e-8), "StopOk on a 1e-8 tick: 1 tick passes, 0.5 tick fails");
	}
}
