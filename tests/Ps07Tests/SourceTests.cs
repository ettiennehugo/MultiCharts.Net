using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring the off-MC rules cannot run (the cost floor, StartCalc order, the input
// header, typed APIs, the pending-stop lifecycle, the 11:30 time stop and the GX / EX-05 wiring). Paths are relative to tests/Ps07Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Ps07.cs"));
		string code = Regex.Replace(src, @"//[^\n]*", "");

		// optionalCostFloor: one call site (ensureFloor, guarded by m_floorResolved), resolved in StartCalc after the run reset -> one startup Warning.
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }"), "cost floor: optionalCostFloor(1) resolved once per run (one call site)");
		Check(!code.Contains("requireCostFloor(") && !code.Contains("costFloorTicks("), "cost floor: no hard requireCostFloor / costFloorTicks for a missing cost row");
		string start = Between(code, "protected override void StartCalc()", "private void resetRun()");
		int iNeeds = start.IndexOf("sizerNeeds(", StringComparison.Ordinal), iBase = start.IndexOf("base.StartCalc();", StringComparison.Ordinal), iReset = start.IndexOf("resetRun();", StringComparison.Ordinal), iFloor = start.IndexOf("ensureFloor();", StringComparison.Ordinal);
		Check(iNeeds >= 0 && start.Substring(start.IndexOf('{') + 1).TrimStart().StartsWith("sizerNeeds(", StringComparison.Ordinal), "StartCalc: sizerNeeds is the first statement");
		Check(iReset > iBase && iFloor > iReset, "StartCalc: base.StartCalc, then resetRun, then ensureFloor (the startup Warning)");
		Check(code.Contains("PriceActionConfig.enabled = true;") && code.Contains("PriceActionConfig.dataStream = 2;") && !code.Contains("TodMetrics") && !code.Contains("TodNormaliser"), "PRICEACTION on the 5-minute Data2 stream (locked item 3); M-TOD not used (locked item 4)");

		// Every [Input] has a header block with the seven fields and an explicit Range (no dash placeholder).
		var inputs = Regex.Matches(code, @"\[Input\]\s*public\s+[\w\.]+\s+(\w+)");
		Check(inputs.Count == 18, "inputs: " + inputs.Count + " [Input] properties (12 strategy + 6 sizer)");
		foreach (Match m in inputs)
		{
			string name = m.Groups[1].Value;
			var hm = Regex.Match(src, @"// Input: [^\n]*\b" + name + @"\b[^\n]*\n((?://[^\n]*\n){7})");
			bool ok = hm.Success;
			if (ok) foreach (string f in new[] { "// Purpose:", "// Default:", "// Units:", "// Range:", "// Effect:", "// Interactions:", "// Fixed or research-tuned:" }) ok &= hm.Groups[1].Value.Contains(f);
			if (ok) ok &= !Regex.IsMatch(hm.Groups[1].Value, @"// Range:\s*(—|-)?\s*\n");
			Check(ok, "input header: " + name + " has the 7-field // Input: block with an explicit Range");
		}
		foreach (string pair in new[] { "DriveMult", "OpenExtremePct", "PullbackPct" })
			Check(Regex.IsMatch(code, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Long\b") && Regex.IsMatch(code, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Short\b") && Regex.IsMatch(code, pair + @"Long = ([\d.]+); " + pair + @"Short = \1;"), "inputs: " + pair + "Long / " + pair + "Short pair with equal defaults (XLong / XShort)");
		Check(code.Contains("OpenExtremePctLong = 0.10;") && code.Contains("PullbackPctLong = 0.30;") && code.Contains("DriveMultLong = 0.6;") && !Regex.IsMatch(code, @"(Pct|Fraction|Mult)\w*\s*/\s*100\b") && Count(code, "/ 100") == 1 && code.Contains("hhmm / 100"), "fractions are 0..1 (no 0..100 inputs, no /100)");
		Check(code.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && code.Contains("public enum EPs07Exit { R1, R15, Trail }") && code.Contains("ExitMode = EPs07Exit.R15;") && !Regex.IsMatch(code, @"\bTargetMode\s*\{\s*get"), "typed nested enums; ExitMode default R15 (rev 1.2 rename from TargetMode)");

		// Typed MC APIs only, IOG disabled, C# 7.3, colon-escaped TimeSpan formats.
		Check(!Regex.IsMatch(code, @"Enum\.Parse|Enum\.TryParse|GetProperty\(|GetField\(|GetMethod\("), "typed MC APIs only (no Enum.Parse / reflection by name)");
		Check(code.Contains("[IOGMode(IOGMode.Disabled)]"), "IOG disabled");
		Check(!Regex.IsMatch(code, @"\$""|\bswitch\s*\{|\?\?=|\binit;|\bnew\(\)"), "C# 7.3: no interpolated strings, switch expressions, ??=, init or target-typed new in the rebuilt file");
		Check(Regex.IsMatch(code, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(code, @"\.ToString\(\s*""[hH]{2}:mm"), "TimeSpan formats escape the colon");
		Check(!code.Contains("Bars.Close[") || !Regex.IsMatch(code, @"Bars\.(Close|High|Low|Open)\[[1-9]"), "no deep Data1 Bars[k] reads (member state; MaxBarsBack 49)");

		// Pending stop lifecycle (section 5, I4 / R1) and GX wiring (R2).
		string calc = Between(code, "protected override void CalcBar()", "private void newDay()");
		Check(Regex.IsMatch(calc, @"GxMinutesToNews = minutesToNews\(\);\s*exitBar\(\);"), "R2: GxMinutesToNews = minutesToNews() right before exitBar");
		Check(calc.IndexOf("driveBar(day, et);", StringComparison.Ordinal) < calc.IndexOf("exitBar();", StringComparison.Ordinal), "the opening range / ring runs on every closed bar, before the position branch returns");
		Check(calc.IndexOf("if (m_armed && !GxArmed)", StringComparison.Ordinal) > calc.IndexOf("exitBar();", StringComparison.Ordinal) && calc.IndexOf("if (m_armed && !GxArmed)", StringComparison.Ordinal) < calc.IndexOf("pendingBar(day, et);", StringComparison.Ordinal), "I4: the armed && !GxArmed fill check runs first on every pending bar");
		Check(code.Contains("if (q != m_restQty || !GxArmed)") && code.Contains("m_pWidened = gxStop; m_restQty = q;"), "R1: exitPlan again on a resend whenever q != m_restQty || !GxArmed");
		string pend = Between(code, "private void pendingBar(", "private bool sendStop(");
		int iExp = pend.IndexOf("EntryValidUntilHHMM", StringComparison.Ordinal), iGate = pend.IndexOf("gateKey(day)", StringComparison.Ordinal), iSize = pend.IndexOf("proposeSize(", StringComparison.Ordinal), iSend = pend.IndexOf("sendStop(q);", StringComparison.Ordinal);
		Check(iExp >= 0 && iGate > iExp && iSize > iGate && iSend > iSize, "I4: pending bar order EntryValidUntilHHMM, gates, then proposeSize and the resend");
		Check(Between(code, "private void cancelPending(", "// ---- GX").Contains("if (GxArmed) exitDisarm();"), "I4: every cancel calls exitDisarm when GX is armed");
		Check(code.Contains("(entryOpen() ? m_leStp : null)?.Send(trigger, q);") && code.Contains("(entryOpen() ? m_seStp : null)?.Send(trigger, q);") && code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "own-entry cutoff pattern (cutOwn): entryOpen() exactly, every stop Send through it");
		Check(code.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }"), "roll gate: IsRollWindow(day) || rollOn(1)");
		Check(!code.Contains("sandboxBook(") && !code.Contains("RestingEntry") && !code.Contains("sendExits"), "no sandboxBook / RestingEntry / local sendExits");

		// GX configuration (B1-B3, I5).
		string cfg = Between(code, "private void configureGx(", "private ExitMarket market(");
		Check(cfg.Contains("GxConfig.BreakEven = EBreakEven.Off;") && cfg.IndexOf("GxConfig.BreakEven = EBreakEven.Off;", StringComparison.Ordinal) < cfg.IndexOf("if (ExitMode == EPs07Exit.Trail)", StringComparison.Ordinal), "B3: BreakEven Off in every cell (set before the cell branch)");
		Check(cfg.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.RMultiple;") && cfg.Contains("GxConfig.FinalTargetValue = targetR();") && cfg.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;"), "B2: R1 / R15 SingleTarget with FinalTargetUnit RMultiple and the multiple itself");
		Check(cfg.Contains("GxConfig.TargetMode = ETargetMode.None;") && cfg.Contains("GxConfig.TrailMode = ETrailMode.BarExtreme; GxConfig.TrailStart = ETrailStart.Immediately;"), "Trail cell: no target, BarExtreme from Immediately");
		Check(cfg.Contains("GxConfig.FlatByHHMM = flatByExchangeHhmm(-1);") && !Regex.IsMatch(code, @"FlatByHHMM\s*=\s*1130") && cfg.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;"), "B1: FlatByHHMM never 1130; R2: GxConfig.NewsExitMinutes = NewsExitMinutes");
		Check(code.Contains("mkt.BarMinutes = barMinutes(1);") && code.Contains("private int barMinutes(int ds)"), "GX: Data1 bar minutes through the private barMinutes helper");
		string mg = Between(code, "private void manage(TimeSpan et)", "private void ex05()");
		Check(mg.Contains("GxInvalidate = true;") && mg.Contains("_Ps07Rules.TimeStopDue(et, TimeStopHHMM)") && calc.Contains("else if (GxInvalidate) GxInvalidate = false;"), "B1: 11:30 time stop = GxInvalidate on the first closed bar at or after TimeStopHHMM, cleared when flat");
		Check(!code.Contains("\"PS07LX\"") && !code.Contains("\"PS07SX\"") && !Regex.IsMatch(code, @"EOrderAction\.(Sell|BuyToCover)\b") && code.Contains("GxOrderPrefix = \"PS07\"; createGxOrders();"), "B1 / I8: the host creates no exit orders (no PS07LX / PS07SX of its own); GX prefix PS07");
		Check(code.Contains("\"PS07LE\", EOrderAction.Buy") && code.Contains("\"PS07SE\", EOrderAction.SellShort") && Count(code, "Contracts.UserSpecified") == 2, "I8: distinct Contracts.UserSpecified stop entry names PS07LE / PS07SE");
		Check(Between(code, "private bool sendStop(", "private void cancelPending(").Contains("GxTrailLow = double.NegativeInfinity; GxTrailHigh = double.PositiveInfinity;") && mg.Contains("if (double.IsNaN(GxTrailLow))") && code.Contains("_Ps07Rules.Ex05Pivot(m_side, !pv.isHigh, labelOf(pv), pv.extremeTime, m_fillTime)"), "I5: EX-05 +/- infinity at exitPlan, NaN guard in position, pivots after the fill only");
		Check(code.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "M-PORT: PortfolioFamily = PS");
		Check(Regex.IsMatch(code, @"_Ps07Rules\.Classify\([^;]*\);\s*m_ring\.Add\(range\);"), "ring: today's range is stored after today's test (prior sessions only)");
		Check(Count(code, "logSkip(") >= 10 && !code.Contains("noteSkip(") && !Regex.IsMatch(code, @"trace\(ETraceLevel\.Journal, [^;]*skip:"), "skips: rate-limited logSkip Info lines (no Journal skip strings)");
		foreach (string key in new[] { "no-drive", "tod-warmup", "shallow-pullback", "roll-window", "news", "event-blackout", "cutoff", "side-off", "size-0", "attempt-used", "expired" })
			Check(code.Contains("\"" + key + "\""), "skip key " + key + " is logged");
		foreach (string line in new[] { " CFG v(", " DRIVE day(", " PULLBACK side(", " ARM ", " EXIT side(", " TIME-STOP side(" })
			Check(code.Contains(line), "log line PS-07" + line.TrimEnd('(') + " exists");
	}
}
