using System;
using System.Collections.Generic;
using System.IO;
using PowerLanguage.Function;

// GX spec rev 1.3 §4.14.4 / §4.14.8 (tick rounding Phase 2): the host rounds every order price before it is checked or sized (entries the harder way,
// stops and targets away from the entry, the widened stop re-rounded) with the MinMove / PriceScale tick (orderTick()). The source checks fail if the host
// rounding is removed; the behaviour checks below run the testable rule and book code.
static partial class Program
{
	static int TkCount(string s, string p) { int n = 0, i = 0; while ((i = s.IndexOf(p, i, StringComparison.Ordinal)) >= 0) { n++; i += p.Length; } return n; }

	static void Ticks()
	{
		string src = File.ReadAllText(Path.GetFullPath(Path.Combine("..", "..", "sandbox", "_A2_13_GapAvwapOpen.Strategy.CS"))).Replace("\r\n", "\n");
		// GX spec rev 1.3 §4.14.4 step 4 (audit pattern): StopOk on the rounded structural stop AND the rounded widened stop, tick-relative, before proposeSize.
		{ int si = src.IndexOf("!_A213Rules.StopOk(side, entry, structural, tick)", StringComparison.Ordinal); int wi = si < 0 ? -1 : src.IndexOf("_A213Rules.StopOk(side, entry, widened, orderTick())", si, StringComparison.Ordinal); int pi = wi < 0 ? -1 : src.IndexOf("proposeSize(", wi, StringComparison.Ordinal);
		  Check(si >= 0, "rev 1.3 §4.14.4 step 4: the host checks the rounded structural stop (!_A213Rules.StopOk(side, entry, structural, tick)) #1");
		  Check(wi > si && pi > wi, "rev 1.3 §4.14.4 step 4: the structural check comes before the widened-stop check, and both before proposeSize #1"); }
		{ int si = src.IndexOf("_A213Rules.StopOk(side, entry, structural, orderTick())", StringComparison.Ordinal); int wi = si < 0 ? -1 : src.IndexOf("_A213Rules.StopOk(side, entry, widened, orderTick())", si, StringComparison.Ordinal); int pi = wi < 0 ? -1 : src.IndexOf("proposeSize(", wi, StringComparison.Ordinal);
		  Check(si >= 0, "rev 1.3 §4.14.4 step 4: the host checks the rounded structural stop (_A213Rules.StopOk(side, entry, structural, orderTick())) #2");
		  Check(wi > si && pi > wi, "rev 1.3 §4.14.4 step 4: the structural check comes before the widened-stop check, and both before proposeSize #2"); }
		Check(_A213Rules.StopOk(1, 5000.0, 4999.75, 0.25) && !_A213Rules.StopOk(1, 5000.0, 5000.0, 0.25) && !_A213Rules.StopOk(1, 5000.0, 5000.25, 0.25) && !_A213Rules.StopOk(1, 5000.0, double.NaN, 0.25), "rev 1.3 §4.14.4 step 4: StopOk ES long: 1 tick below passes; at or above the entry (a wrong-side structural stop) or NaN fails");
		Check(_A213Rules.StopOk(-1, 5000.0, 5000.25, 0.25) && !_A213Rules.StopOk(-1, 5000.0, 5000.0, 0.25) && !_A213Rules.StopOk(-1, 5000.0, 4999.75, 0.25), "rev 1.3 §4.14.4 step 4: StopOk ES short: 1 tick above passes; at or below the entry fails");
		Check(_A213Rules.StopOk(1, 100.0, 99.99, 0.01) && !_A213Rules.StopOk(1, 100.0, 99.995, 0.01) && _A213Rules.StopOk(1, 0.3, 0.2, 0.1), "rev 1.3 §4.14.4 step 4: StopOk stock tick 0.01 and off-binary grid: exactly 1 tick passes (1e-6 x tick tolerance), half a tick fails");
		foreach (KeyValuePair<string, int> r in new[] {
			new KeyValuePair<string, int>("roundPx(EPriceRole.Stop, side > 0, _A213Rules.HoldStop(", 1),
			new KeyValuePair<string, int>("roundPx(EPriceRole.Stop, side > 0, _A213Rules.FailStop(", 1),
			new KeyValuePair<string, int>("roundPx(EPriceRole.Target, side > 0, _A213Rules.FailTarget(", 1),
			new KeyValuePair<string, int>("roundPx(EPriceRole.Stop, side > 0, _A213Rules.Widen(", 1),
		})
			Check(TkCount(src, r.Key) >= r.Value, "rev 1.3 §4.14.4: the host rounds " + r.Key + "...)" + (r.Value > 1 ? " x" + r.Value : ""));
		Check(src.Contains("tickCfgFields()") && src.Contains("orderTick()") && !src.Contains("mkt.Tick = tickSize()"), "rev 1.3 §4.14.2 item 1 / §4.14.7: order prices and GX use orderTick() (MinMove / PriceScale); the CFG line carries tick(t) tickDp(d)");
	}
}
