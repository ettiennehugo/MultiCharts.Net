using System;
using System.Collections.Generic;
using System.IO;
using PowerLanguage.Function;

// GX spec rev 1.3 §4.14.4 / §4.14.8 (tick rounding Phase 2): the host rounds every order price before it is checked or sized (entries the harder way,
// stops and targets away from the entry, the widened stop re-rounded) with the MinMove / PriceScale tick (orderTick()). The source checks fail if the host
// rounding is removed; the behaviour checks below run the testable rule and book code.
partial class Program
{
	static int TkCount(string s, string p) { int n = 0, i = 0; while ((i = s.IndexOf(p, i, StringComparison.Ordinal)) >= 0) { n++; i += p.Length; } return n; }

	static void Ticks()
	{
		string src = File.ReadAllText(Path.GetFullPath(Path.Combine("..", "..", "sandbox", "_VW_01_TrendDayFirst.Strategy.CS"))).Replace("\r\n", "\n");
		foreach (KeyValuePair<string, int> r in new[] {
			new KeyValuePair<string, int>("roundPx(EPriceRole.StopEntry, m_side > 0, trigger", 1),
			new KeyValuePair<string, int>("roundPx(EPriceRole.Stop, m_side > 0, _Vw01Rules.StructuralStop(", 1),
			new KeyValuePair<string, int>("roundPx(EPriceRole.Stop, m_side > 0, _Vw01Rules.Widen(", 1),
			new KeyValuePair<string, int>("roundPx(EPriceRole.Target, m_side > 0, m_side > 0 ? rthHighNow(", 1),
			new KeyValuePair<string, int>("roundPx(EPriceRole.StopEntry, m_side > 0, _Vw01Rules.TriggerPrice(", 1),
			new KeyValuePair<string, int>("roundPx(EPriceRole.Stop, m_side > 0, _Vw01Rules.AddStopCandidate(", 1),
		})
			Check(TkCount(src, r.Key) >= r.Value, "rev 1.3 §4.14.4: the host rounds " + r.Key + "...)" + (r.Value > 1 ? " x" + r.Value : ""));
		Check(src.Contains("tickCfgFields()") && src.Contains("orderTick()") && !src.Contains("mkt.Tick = tickSize()"), "rev 1.3 §4.14.2 item 1 / §4.14.7: order prices and GX use orderTick() (MinMove / PriceScale); the CFG line carries tick(t) tickDp(d)");
	}
}
