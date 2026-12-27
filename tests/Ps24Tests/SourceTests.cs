using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring the off-MC rules cannot run (the cost floor, StartCalc order, the input
// header, typed APIs, the pending-stop lifecycle and the GX wiring). Paths are relative to tests/Ps24Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Ps24.cs"));
		string code = Regex.Replace(src, @"//[^\n]*", "");

		// optionalCostFloor: one call site (ensureFloor, guarded by m_floorResolved), resolved in StartCalc after the run reset -> one startup Warning.
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }"), "cost floor: optionalCostFloor(1) resolved once per run (one call site)");
		Check(!code.Contains("requireCostFloor(") && !code.Contains("costFloorTicks("), "cost floor: no hard requireCostFloor / costFloorTicks for a missing cost row");
		string start = Between(code, "protected override void StartCalc()", "private void resetRun()");
		int iNeeds = start.IndexOf("sizerNeeds(", StringComparison.Ordinal), iPa = start.IndexOf("PriceActionConfig.enabled = EntryMode == EPs24Entry.HigherLow;", StringComparison.Ordinal);
		int iBase = start.IndexOf("base.StartCalc();", StringComparison.Ordinal), iReset = start.IndexOf("resetRun();", StringComparison.Ordinal), iFloor = start.IndexOf("ensureFloor();", StringComparison.Ordinal);
		Check(iNeeds >= 0 && start.Substring(start.IndexOf('{') + 1).TrimStart().StartsWith("sizerNeeds(", StringComparison.Ordinal), "StartCalc: sizerNeeds is the first statement");
		Check(iPa > iNeeds && iBase > iPa, "StartCalc: PriceActionConfig.enabled from EntryMode after sizerNeeds and before base.StartCalc (I7)");
		Check(iReset > iBase && iFloor > iReset, "StartCalc: base.StartCalc, then resetRun, then ensureFloor (the startup Warning)");
		Check(code.Contains("PriceActionConfig.dataStream = 1;") && !Regex.IsMatch(Between(code, "protected override void Create()", "protected override void StartCalc()"), @"PriceActionConfig\.enabled\s*=\s*true"), "PRICEACTION: Data1 pivots, not forced on in Create (HigherLow only)");

		// Every [Input] has a header block with the seven fields and an explicit Range (no dash placeholder).
		var inputs = Regex.Matches(code, @"\[Input\]\s*public\s+[\w\.]+\s+(\w+)");
		Check(inputs.Count == 31, "inputs: " + inputs.Count + " [Input] properties (25 strategy + 6 sizer)");
		foreach (Match m in inputs)
		{
			string name = m.Groups[1].Value;
			var hm = Regex.Match(src, @"// Input: [^\n]*\b" + name + @"\b[^\n]*\n((?://[^\n]*\n){7})");
			bool ok = hm.Success;
			if (ok) foreach (string f in new[] { "// Purpose:", "// Default:", "// Units:", "// Range:", "// Effect:", "// Interactions:", "// Fixed or research-tuned:" }) ok &= hm.Groups[1].Value.Contains(f);
			if (ok) ok &= !Regex.IsMatch(hm.Groups[1].Value, @"// Range:\s*(—|-)?\s*\n");
			Check(ok, "input header: " + name + " has the 7-field // Input: block with an explicit Range");
		}
		foreach (string pair in new[] { "ClosesNeeded", "DeltaMinTicks", "DeltaAtr", "MinOutsideAtr", "StopAtr", "TargetR", "EntryValidBars", "WickRetestTolAtr", "WickFraction", "WickRetestCloseLoc" })
			Check(Regex.IsMatch(code, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Long\b") && Regex.IsMatch(code, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Short\b") && Regex.IsMatch(code, pair + @"Long = ([\d.]+); " + pair + @"Short = \1;"), "inputs: " + pair + "Long / " + pair + "Short pair with equal defaults");
		Check(code.Contains("WickRetestCloseLocLong = 0.25;") && code.Contains("WickFractionLong = 0.5;") && !Regex.IsMatch(code, @"/\s*100\b"), "fractions are 0..1 (no 0..100 inputs, no /100)");

		// Typed MC APIs only, IOG disabled, C# 7.3, colon-escaped TimeSpan formats.
		Check(!Regex.IsMatch(code, @"Enum\.Parse|Enum\.TryParse|GetProperty\(|GetField\(|GetMethod\("), "typed MC APIs only (no Enum.Parse / reflection by name)");
		Check(code.Contains("[IOGMode(IOGMode.Disabled)]"), "IOG disabled");
		Check(!Regex.IsMatch(code, @"\$""|\bswitch\s*\{|\?\?=|\binit;|\bnew\(\)"), "C# 7.3: no interpolated strings, switch expressions, ??=, init or target-typed new in the rebuilt file");
		Check(Regex.IsMatch(code, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(code, @"\.ToString\(\s*""[hH]{2}:mm"), "TimeSpan formats escape the colon");

		// Pending stop lifecycle (section 5, I4 / R1) and GX wiring (R2).
		string calc = Between(code, "protected override void CalcBar()", "private void newDay()");
		Check(Regex.IsMatch(calc, @"GxMinutesToNews = minutesToNews\(\);\s*exitBar\(\);"), "R2: GxMinutesToNews = minutesToNews() right before exitBar");
		Check(calc.IndexOf("if (m_armed && !GxArmed)", StringComparison.Ordinal) > calc.IndexOf("exitBar();", StringComparison.Ordinal) && calc.IndexOf("if (m_armed && !GxArmed)", StringComparison.Ordinal) < calc.IndexOf("pendingBar(day, fresh);", StringComparison.Ordinal), "I4: the armed && !GxArmed fill check runs first on every pending bar");
		Check(code.Contains("if (q != m_restQty || !GxArmed)") && code.Contains("m_pWidened = gxStop; m_restQty = q;"), "R1: exitPlan again on a resend whenever q != m_restQty || !GxArmed");
		string pend = Between(code, "private void pendingBar(", "private bool sendStop(");
		int iBack = pend.IndexOf("BackInside", StringComparison.Ordinal), iExp = pend.IndexOf("ElapseSignalBar()", StringComparison.Ordinal), iPast = pend.IndexOf("PastWindow", StringComparison.Ordinal), iGate = pend.IndexOf("gateKey(day)", StringComparison.Ordinal), iSize = pend.IndexOf("proposeSize(", StringComparison.Ordinal);
		Check(iBack >= 0 && iExp > iBack && iPast > iExp && iGate > iPast && iSize > iGate, "I4: pending bar order back-inside, expiry, 11:30, gates, then proposeSize and the resend");
		Check(Between(code, "private void cancelPending(", "// ---- GX").Contains("if (GxArmed) exitDisarm();"), "I4: every cancel calls exitDisarm when GX is armed");
		Check(code.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }"), "roll gate: IsRollWindow(day) || rollOn(1)");
		Check(code.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.RMultiple;") && code.Contains("GxConfig.FinalTargetValue = side > 0 ? TargetRLong : TargetRShort;") && code.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;"), "GX: SingleTarget, RMultiple, TargetRLong / TargetRShort");
		Check(code.Contains("mkt.BarMinutes = barMinutes(1);") && code.Contains("private int barMinutes(int ds)"), "GX: Data1 bar minutes through the private barMinutes helper");
		Check(code.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "M-PORT: PortfolioFamily = PS");
		Check(Count(code, "logSkip(") >= 13 && !code.Contains("noteSkip(") && !Regex.IsMatch(code, @"trace\(ETraceLevel\.Journal, [^;]*skip:"), "skips: rate-limited logSkip Info lines (no Journal skip strings)");
		foreach (string key in new[] { "level-too-close", "roll-window", "news", "event-blackout", "cutoff", "side-off", "size-0", "attempt-used", "expired", "back-inside", "warmup" })
			Check(code.Contains("\"" + key + "\""), "skip key " + key + " is logged");
		Check(code.Contains("_Ps24Rules.VScoreBlock(side, vs)"), "skip keys vscore / vscore-unknown come from _Ps24Rules.VScoreBlock");
	}
}
