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
		string src = File.ReadAllText(Path.GetFullPath(Path.Combine("..", "..", "sandbox", "_A2_27_BimodalVoidTraverse.Strategy.CS"))).Replace("\r\n", "\n");
		foreach (KeyValuePair<string, int> r in new[] {
			new KeyValuePair<string, int>("roundPx(EPriceRole.Stop, side > 0, _A227Rules.StructuralStop(", 1),
			new KeyValuePair<string, int>("roundPx(EPriceRole.Stop, side > 0, _A227Rules.Widen(", 1),
			new KeyValuePair<string, int>("roundPx(EPriceRole.Target, side > 0, side > 0 ? m_st.E2 : m_st.E1", 1),
			new KeyValuePair<string, int>("roundPx(EPriceRole.Target, side > 0, side > 0 ? m_st.Mu2 : m_st.Mu1", 1),
		})
			Check(TkCount(src, r.Key) >= r.Value, "rev 1.3 §4.14.4: the host rounds " + r.Key + "...)" + (r.Value > 1 ? " x" + r.Value : ""));
		Check(src.Contains("tickCfgFields()") && src.Contains("orderTick()") && !src.Contains("mkt.Tick = tickSize()"), "rev 1.3 §4.14.2 item 1 / §4.14.7: order prices and GX use orderTick() (MinMove / PriceScale); the CFG line carries tick(t) tickDp(d)");

		// rev 1.3 §4.14.4 item 4: the stop check uses a tick-relative tolerance (1e-6 x tick), exact on grid prices for any tick size.
		Func<int, double, double, double, bool> ok = (s, e, st, t) => _A227Rules.StopOk(s, e, st, t);
		Check(ok(+1, 5000, 4999.75, 0.25) && ok(-1, 5000, 5000.25, 0.25) && !ok(+1, 5000, 4999.8, 0.25) && !ok(-1, 5000, 5000.2, 0.25), "stop check, ES: exactly 1 tick beyond the entry passes, less fails (both sides)");
		Check(ok(+1, 1.0, 1.0 - 1e-8, 1e-8) && ok(-1, 1.0, 1.0 + 1e-8, 1e-8), "stop check, tick 1e-8: exactly 1 tick beyond the entry passes (both sides)");
		Check(!ok(+1, 1.0, 1.0 - 0.95e-8, 1e-8) && !ok(-1, 1.0, 1.0 + 0.95e-8, 1e-8), "stop check, tick 1e-8: 0.95 tick fails (the old absolute 1e-9 tolerance passed it)");
	}
}
