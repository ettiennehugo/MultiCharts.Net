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
		// GX spec rev 1.3 §4.14.4 step 4: StopOk on the rounded structural stop, before the widened-stop check (fails if the structural check is removed)
		int sIdx = src.IndexOf("!_PS12Rules.StopBeyondEntry(side, Structural, Cluster, Tick)", StringComparison.Ordinal), wIdx = src.IndexOf("!_PS12Rules.StopBeyondEntry(side, Stop, Cluster, Tick)", StringComparison.Ordinal);
		Check(sIdx > 0 && wIdx > sIdx, "rev 1.3 §4.14.4 step 4: PS-12 checks the rounded structural stop before the widened stop at the arm");
		// GX spec rev 1.3 §4.14.4 step 4: StopOk on the rounded structural stop, before the widened-stop check (fails if the structural check is removed)
		int sIdx2 = src.IndexOf("!_PS12Rules.StopBeyondEntry(side, Structural, entry, Tick)", StringComparison.Ordinal), wIdx2 = src.IndexOf("!_PS12Rules.StopBeyondEntry(side, Stop, entry, Tick)", StringComparison.Ordinal);
		Check(sIdx2 > 0 && wIdx2 > sIdx2, "rev 1.3 §4.14.4 step 4: PS-12 checks the rounded structural stop before the widened stop at the HL / LH send");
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
