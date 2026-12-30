using System;
using System.IO;
using System.Collections.Generic;
using PowerLanguage.Function;

// GX spec rev 1.4 §4.14.4 (tick rounding Phase 1): the PS-17 host rounds every order price before it is checked or sized. These checks fail if the
// host rounding is removed (off-grid inputs below give off-grid prices without it).
static partial class Program
{
	static void Ticks()
	{
		foreach (int s in new[] { +1, -1 })
		{
			string p = S(s) + " ";
			var k = NewBook(); k.StopFrac = 0.13;
			var sc = Scans(Cand(s));
			Step(k, F(s, 0, 12, 0, 0, 6, 5), sc);
			Step(k, F(s, 0, 12, 5, 1.6, 4, 3, 0, 6), sc);
			var hl = F(s, 0, 12, 10, 1.7, 4.1, 3, 1.6, 4); hl.SessHigh = W + 20.1; hl.SessLow = W - 20.1;
			Step(k, hl, sc);
			Check(Sent(k), p + "the HL bar with off-grid prices sends");
			Check(k.StopPx == (s > 0 ? 5004.5 : 4995.5), p + "the stop entry HL extreme +/- 1 tick (5004.35 / 4995.65) rounds the harder way (" + k.StopPx + ")");
			Check(k.Structural == (s > 0 ? 4998.75 : 5001.25) && k.Widened == k.Structural, p + "structural waist -/+ 1.04 rounds away from the entry (" + k.Structural + ")");
			Check(k.Target == (s > 0 ? 5020.25 : 4979.75), p + "the session-extreme target 20.1 away rounds away from the entry (" + k.Target + ")");
		}
		Check(_Ps17Rules.StopOk(+1, 5000, 4999.75, 0.25) && !_Ps17Rules.StopOk(+1, 5000, 4999.76, 0.25) && !_Ps17Rules.StopOk(+1, 0.00002137, 0.0000213605, 1e-8) && !_Ps17Rules.StopOk(-1, 0.00002137, 0.0000213795, 1e-8),
			"StopOk: tick-relative tolerance (exact at 1 tick; 0.95 of a 1e-8 tick fails)");
		string src = File.ReadAllText(Path.GetFullPath(Path.Combine("..", "..", "sandbox", "_PS_17_DoubleDistributionWaist.Strategy.CS"))).Replace("\r\n", "\n");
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
