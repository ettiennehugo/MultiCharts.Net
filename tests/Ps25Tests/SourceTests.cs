using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox files for the MC-only wiring the off-MC rules cannot run (the cost floor, StartCalc order,
// the input header, the KD-09 default and the MT-07 / PS-01 / PS-02 overrides). Paths are relative to tests/Ps25Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Ps25.cs"));
		string root = Path.Combine("..", "..");
		string mt07 = File.ReadAllText(Path.Combine(root, "sandbox", "_MT_07_HtfDetrendedRail.Strategy.CS"));
		string ps01 = File.ReadAllText(Path.Combine(root, "sandbox", "_PS_01_BalanceBreakPullback.Strategy.CS"));
		string ps02 = File.ReadAllText(Path.Combine(root, "sandbox", "_PS_02_BalanceBreakClose.Strategy.CS"));

		// optionalCostFloor: called once (ensureFloor, guarded by m_floorResolved), resolved in StartCalc after the run reset -> one startup Warning.
		Check(Count(src, "= optionalCostFloor(") == 1 && Regex.IsMatch(src, @"if \(!m_floorResolved\) \{ m_floorTicks = optionalCostFloor\(1\); m_floorResolved = true; \}"), "cost floor: optionalCostFloor(1) resolved once per run (one call site)");
		Check(!src.Contains("costFloorTicks(") && !src.Contains("throw new InvalidOperationException(\"no cost"), "cost floor: no hard costFloorTicks / Error-and-throw for a missing cost row");
		string start = Between(src, "protected override void StartCalc()", "protected override void CalcBar()");
		int iBase = start.IndexOf("base.StartCalc();", StringComparison.Ordinal), iReset = start.IndexOf("resetRun();", StringComparison.Ordinal), iFloor = start.IndexOf("ensureFloor();", StringComparison.Ordinal);
		Check(iBase > 0 && iReset > iBase && iFloor > iReset, "StartCalc: base.StartCalc, then resetRun, then ensureFloor (the startup Warning)");
		Check(start.IndexOf("sizerNeeds(", StringComparison.Ordinal) >= 0 && start.IndexOf("sizerNeeds(", StringComparison.Ordinal) < iBase, "StartCalc: sizerNeeds before base.StartCalc");

		// Every [Input] has a header block with the seven fields.
		var inputs = Regex.Matches(src, @"\[Input\]\s*public\s+[\w\.]+\s+(\w+)");
		Check(inputs.Count >= 25, "inputs: " + inputs.Count + " [Input] properties");
		foreach (Match m in inputs)
		{
			string name = m.Groups[1].Value;
			var hm = Regex.Match(src, @"// Input: [^\n]*\b" + name + @"\b[^\n]*\n((?://[^\n]*\n){7})");
			bool ok = hm.Success;
			if (ok) foreach (string f in new[] { "Purpose", "Default", "Units", "Range", "Effect", "Interactions", "Fixed" }) ok &= hm.Groups[1].Value.Contains(f);
			Check(ok, "input header: " + name + " has the 7-field // Input: block");
		}
		Check(Regex.IsMatch(src, @"public EKd09Arm Kd09Arm\b") && Regex.IsMatch(src, @"Kd09Arm\s*=\s*EKd09Arm\.Off\s*;"), "KD-09: the Kd09Arm input defaults Off (PS-25 baseline unchanged)");
		Check(!src.Contains("StopMode"), "no StopMode input (the farther stop is locked)");
		Check(!Regex.IsMatch(src, @"Enum\.Parse|Enum\.TryParse|GetProperty\(|GetField\(|GetMethod\("), "typed MC APIs only (no Enum.Parse / reflection by name)");
		Check(!Regex.IsMatch(src, @"/\s*100(\.0)?\b"), "percent inputs are 0..1 fractions (no / 100)");
		Check(!Regex.IsMatch(src, "\"hh:mm\"") && !Regex.IsMatch(src, "\"HH:mm\""), "time formats escape the colon (hh\\:mm)");
		Check(Regex.IsMatch(src, @"\[IOGMode\(IOGMode\.Disabled\)\]"), "IOGMode Disabled");
		Check(Regex.IsMatch(src, @"protected override string PortfolioFamily \{ get \{ return ""PS""; \} \}"), "PS-25 PortfolioFamily = PS");
		Check(!Regex.IsMatch(src, @"MaxContracts|MaxQty|Math\.Min\(\s*q\s*,"), "sizing: no position-size cap beyond the prescribed parameters");
		Check(Regex.IsMatch(src, @"#if !PS25_OFFMC") && src.IndexOf("internal static class _Kd09Gate", StringComparison.Ordinal) < src.IndexOf("\n#if !PS25_OFFMC", StringComparison.Ordinal), "_Kd09Gate sits outside #if !PS25_OFFMC");
		Check(Count(src, "logSkip(") >= 10 && src.Contains("\"kd09-not-evaluable\"") && src.Contains("\"attempt-used\"") && src.Contains("\"no-target\"") && src.Contains("\"side-off\""), "skipped entries are logged by reason (logSkip is rate-limited per day)");

		// MT-07: long-only via the virtual, Sigma2Rail pinned in code, the new targetBlock signature; PortfolioFamily inherited.
		Check(Regex.IsMatch(mt07, @"protected override bool allowShort\(\)\s*\{\s*return false;\s*\}"), "MT-07: allowShort() returns false (long-only)");
		Check(Regex.IsMatch(mt07, @"protected override EPs25Exit exitMode\(\)\s*\{\s*return EPs25Exit\.Sigma2Rail;\s*\}"), "MT-07: exitMode() pins Sigma2Rail");
		Check(Regex.IsMatch(mt07, @"protected override string targetBlock\(int dir, double target\)") && Regex.IsMatch(mt07, @"protected override bool htfAccepted\(int dir\)"), "MT-07: new hook signatures");
		Check(!Regex.IsMatch(mt07, @"override string PortfolioFamily"), "MT-07 has no PortfolioFamily override of its own (inherits PS from PS-25)");
		foreach (var kv in new[] { Tuple.Create("PS-01", ps01), Tuple.Create("PS-02", ps02) })
			Check(Regex.IsMatch(kv.Item2, @"protected override string PortfolioFamily \{ get \{ return ""PS""; \} \}"), kv.Item1 + ": PortfolioFamily = PS");
	}
}
