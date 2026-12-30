using System;
using System.Collections.Generic;
using System.IO;
using PowerLanguage.Function;

// GX spec rev 1.4 §4.14.4 / §4.14.8 (tick rounding Phase 2): the host rounds every order price before it is checked or sized (entries the harder way,
// stops and targets away from the entry, the widened stop re-rounded) with the MinMove / PriceScale tick (orderTick()). The source checks fail if the host
// rounding is removed; the behaviour checks below run the testable rule and book code.
static partial class Program
{
	static int TkCount(string s, string p) { int n = 0, i = 0; while ((i = s.IndexOf(p, i, StringComparison.Ordinal)) >= 0) { n++; i += p.Length; } return n; }

	static void Ticks()
	{
		string src = File.ReadAllText(Path.GetFullPath(Path.Combine("..", "..", "sandbox", "_DV_23_InitialBalanceDraw.Strategy.CS"))).Replace("\r\n", "\n");
		// GX spec rev 1.4 §4.14.4 step 4 (audit pattern): StopOk on the rounded structural stop AND the rounded widened stop, tick-relative, before proposeSize.
		{ int si = src.IndexOf("_Dv23Rules.StopOk(side, close, structural, tick)", StringComparison.Ordinal); int wi = si < 0 ? -1 : src.IndexOf("_Dv23Rules.StopOk(side, close, widened, tick)", si, StringComparison.Ordinal); int pi = wi < 0 ? -1 : src.IndexOf("proposeSize(", wi, StringComparison.Ordinal);
		  Check(si >= 0, "rev 1.4 §4.14.4 step 4: the host checks the rounded structural stop (_Dv23Rules.StopOk(side, close, structural, tick))");
		  Check(wi > si && pi > wi, "rev 1.4 §4.14.4 step 4: the structural check comes before the widened-stop check, and both before proposeSize"); }
		Check(_Dv23Rules.StopOk(1, 5000.0, 4999.75, 0.25) && !_Dv23Rules.StopOk(1, 5000.0, 5000.0, 0.25) && !_Dv23Rules.StopOk(1, 5000.0, 5000.25, 0.25) && !_Dv23Rules.StopOk(1, 5000.0, double.NaN, 0.25), "rev 1.4 §4.14.4 step 4: StopOk ES long: 1 tick below passes; at or above the entry (a wrong-side structural stop) or NaN fails");
		Check(_Dv23Rules.StopOk(-1, 5000.0, 5000.25, 0.25) && !_Dv23Rules.StopOk(-1, 5000.0, 5000.0, 0.25) && !_Dv23Rules.StopOk(-1, 5000.0, 4999.75, 0.25), "rev 1.4 §4.14.4 step 4: StopOk ES short: 1 tick above passes; at or below the entry fails");
		Check(_Dv23Rules.StopOk(1, 100.0, 99.99, 0.01) && !_Dv23Rules.StopOk(1, 100.0, 99.995, 0.01) && _Dv23Rules.StopOk(1, 0.3, 0.2, 0.1), "rev 1.4 §4.14.4 step 4: StopOk stock tick 0.01 and off-binary grid: exactly 1 tick passes (1e-6 x tick tolerance), half a tick fails");
		foreach (KeyValuePair<string, int> r in new[] {
			new KeyValuePair<string, int>("roundPx(EPriceRole.Stop, side > 0, _Dv23Rules.Stop(", 1),
			new KeyValuePair<string, int>("roundPx(EPriceRole.Stop, side > 0, _Dv23Rules.Widen(", 1),
			new KeyValuePair<string, int>("TickGrid.Round(EPriceRole.Target, side > 0, Target(", 1),
		})
			Check(TkCount(src, r.Key) >= r.Value, "rev 1.4 §4.14.4: the host rounds " + r.Key + "...)" + (r.Value > 1 ? " x" + r.Value : ""));
		Check(src.Contains("tickCfgFields()") && src.Contains("orderTick()") && !src.Contains("mkt.Tick = tickSize()"), "rev 1.4 §4.14.2 item 1 / §4.14.7: order prices and GX use orderTick() (MinMove / PriceScale); the CFG line carries tick(t) tickDp(d)");

		// The decision (a testable _Dv23Rules step) rounds the IB-extreme target away from the entry before the room check: off-grid IB, ES tick 0.25 and a stock tick 0.01.
		int sd; double tg;
		Check(_Dv23Rules.Decide(true, false, 5006, 5010.1, 5000, 0.25, 1, 1, out sd, out tg) == null && sd == +1 && Math.Abs(tg - 5010.0) < 1e-9, "DV-23 long: IBH 5010.1 - 1 tick = 5009.85 rounds up to 5010 (" + tg + ")");
		Check(_Dv23Rules.Decide(true, false, 5003, 5010, 4999.9, 0.25, 1, 1, out sd, out tg) == null && sd == -1 && Math.Abs(tg - 5000.0) < 1e-9, "DV-23 short: IBL 4999.9 + 1 tick = 5000.15 rounds down to 5000 (" + tg + ")");
		Check(_Dv23Rules.Decide(true, false, 101, 101.237, 100.5, 0.01, 2, 2, out sd, out tg) == null && sd == +1 && Math.Abs(tg - 101.22) < 1e-9, "DV-23 stock (tick 0.01): 101.237 - 2 ticks = 101.217 rounds up to 101.22 (" + tg + ")");
		Check(_Dv23Rules.Decide(true, false, 100.6, 101.2, 100.503, 0.01, 2, 2, out sd, out tg) == null && sd == -1 && Math.Abs(tg - 100.52) < 1e-9, "DV-23 stock (tick 0.01) short: 100.503 + 2 ticks = 100.523 rounds down to 100.52 (" + tg + ")");
		// Ettienne's skip-log rule: every stop skip line (stop-beyond-entry, a plan-rejected / invalid-stop / bad-stop stop check) carries risk$/ct,
		// computed at the rounded stops, or risk$/ct(n/a: reason) when it cannot be computed (no stop, or the stop on the wrong side of the entry).
		{
			string[] rkLines = src.Split('\n');
			int rkFound = 0; var rkMissing = new System.Collections.Generic.List<string>();
			for (int i = 0; i < rkLines.Length; i++)
			{
				string ln = rkLines[i];
				if (ln.TrimStart().StartsWith("//", StringComparison.Ordinal)) continue;
				bool call = false;
				foreach (string c in new[] { "logSkip(", "skip(", "log(", "clear(", "spend(", "dropSignal(", "cancelPending(" })
					foreach (string k in new[] { "stop-beyond-entry", "plan-rejected", "invalid-stop", "bad-stop" })
						{ int ci = ln.IndexOf(c, StringComparison.Ordinal); if (ci >= 0 && ln.IndexOf("\"" + k + "\"", ci, StringComparison.Ordinal) > ci) call = true; }
				if (!call) continue;
				string stmt = ln; int j = i;
				while (j + 1 < rkLines.Length && !stmt.TrimEnd().EndsWith(";", StringComparison.Ordinal) && j < i + 6) { j++; stmt += "\n" + rkLines[j]; }
				if (stmt.Contains("GX exitPlan rejected") || !(stmt.Contains("stop") || stmt.Contains("Stop"))) continue;
				rkFound++;
				bool rkOk = stmt.Contains("risk$/ct");
				if (!rkOk && stmt.Contains(" + risk")) rkOk = src.Contains("string risk = \" risk$/ct(");
				if (!rkOk && stmt.Contains("at + ")) { int ai = src.IndexOf("string at = ", StringComparison.Ordinal); rkOk = ai >= 0 && src.Substring(ai, Math.Min(600, src.Length - ai)).Contains("risk$/ct("); }
				if (!rkOk) rkMissing.Add((i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
			}
			Check(rkFound > 0 && rkMissing.Count == 0, "skip-log rule: every stop skip line carries risk$/ct (lines found " + rkFound + ", missing at " + string.Join(",", rkMissing.ToArray()) + ")");
		}
	}
}
