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
		string src = File.ReadAllText(Path.GetFullPath(Path.Combine("..", "..", "sandbox", "_SW_01_WeeklyBalanceBreak.Strategy.CS"))).Replace("\r\n", "\n");
		foreach (KeyValuePair<string, int> r in new[] {
			new KeyValuePair<string, int>("roundPx(EPriceRole.StopEntry, side > 0, _Sw01Rules.Trigger(", 1),
			new KeyValuePair<string, int>("roundPx(EPriceRole.Stop, side > 0, _Sw01Rules.Widen(", 1),
		})
			Check(TkCount(src, r.Key) >= r.Value, "rev 1.3 §4.14.4: the host rounds " + r.Key + "...)" + (r.Value > 1 ? " x" + r.Value : ""));
		Check(src.Contains("tickCfgFields()") && src.Contains("orderTick()") && !src.Contains("mkt.Tick = tickSize()"), "rev 1.3 §4.14.2 item 1 / §4.14.7: order prices and GX use orderTick() (MinMove / PriceScale); the CFG line carries tick(t) tickDp(d)");

		// TargetPrice rounds away from the entry (the Target role), ES 0.25 and a stock tick 0.01; the structural stop stays away from the entry.
		Check(Math.Abs(_Sw01Rules.TargetPrice(1, 5010, 5000, 10, 0.33, 0.25) - 5013.5) < 1e-9 && Math.Abs(_Sw01Rules.TargetPrice(-1, 5010, 5000, 10, 0.33, 0.25) - 4996.5) < 1e-9, "SW-01 ES: target 5013.3 rounds up to 5013.5 (long), 4996.7 down to 4996.5 (short)");
		Check(Math.Abs(_Sw01Rules.TargetPrice(1, 100, 99, 1.0, 0.333, 0.01) - 100.34) < 1e-9 && Math.Abs(_Sw01Rules.TargetPrice(-1, 100, 99, 1.0, 0.333, 0.01) - 98.66) < 1e-9, "SW-01 stock (tick 0.01): target 100.333 rounds up to 100.34 (long), 98.667 down to 98.66 (short)");
		Check(Math.Abs(_Sw01Rules.StructuralStop(1, 100, 99, 1.0, 0.333, 0.01) - 99.66) < 1e-9 && Math.Abs(_Sw01Rules.StructuralStop(-1, 100, 99, 1.0, 0.333, 0.01) - 99.34) < 1e-9, "SW-01 stock (tick 0.01): stop 99.667 rounds down to 99.66 (long), 99.333 up to 99.34 (short)");
	}
}
