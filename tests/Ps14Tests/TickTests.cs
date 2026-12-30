using System;
using System.IO;
using PowerLanguage.Function;

// GX spec rev 1.3 §4.14.4 / §4.14.8 (tick rounding Phase 2): the PS-14 host rounds every order price before it is checked or sized
// (entries the harder way, stops and targets away from the entry, the widened stop re-rounded) with the MinMove / PriceScale tick (orderTick()).
// The source checks fail if the host rounding is removed.
static partial class Program
{
	static void Ticks()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Ps14.cs")).Replace("\r\n", "\n");
		foreach (string r in new[] {
			"TickGrid.Round(EPriceRole.Stop, side > 0, StructuralStop",
			"TickGrid.Round(EPriceRole.Stop, side > 0, WidenedStop",
			"TickGrid.Round(EPriceRole.Target, side > 0, Target",
		})
			Check(src.Contains(r), "rev 1.3 §4.14.4: the host rounds " + r + "(...)");
		Check(src.Contains("tickCfgFields()") && src.Contains("orderTick()") && !src.Contains("mkt.Tick = tickSize()"), "rev 1.3 §4.14.2 item 1 / §4.14.7: order prices and GX use orderTick() (MinMove / PriceScale); the CFG line carries tick(t) tickDp(d)");
		// PreSizeCheck (pure, runs before proposeSize): an off-grid ledge level gives grid stops and target, away from the entry.
		double st, wd, tg; bool fp;
		Check(_Ps14Rules.PreSizeCheck(+1, 5003, 5000.1, 0.25, 14, true, 5007.3, out st, out wd, out tg, out fp) == null && st == 4999.75 && wd == 4996.5 && tg == 5007.5 && fp,
			"L: structural 4999.85 -> 4999.75, widened 4996.6 -> 4996.5, POC target 5007.3 -> 5007.5 (" + st + " / " + wd + " / " + tg + ")");
		Check(_Ps14Rules.PreSizeCheck(-1, 4997, 4999.9, 0.25, 14, true, 4992.7, out st, out wd, out tg, out fp) == null && st == 5000.25 && wd == 5003.5 && tg == 4992.5 && fp,
			"S: structural 5000.15 -> 5000.25, widened 5003.4 -> 5003.5, POC target 4992.7 -> 4992.5 (" + st + " / " + wd + " / " + tg + ")");
		Check(_Ps14Rules.PreSizeCheck(+1, 101.37, 100.004, 0.01, 0, true, 102.005, out st, out wd, out tg, out fp) == null && st == 99.99 && wd == 99.99 && tg == 102.01,
			"stock (tick 0.01, no cost row): structural / widened 99.994 -> 99.99, target 102.005 -> 102.01 (" + st + " / " + wd + " / " + tg + ")");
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
