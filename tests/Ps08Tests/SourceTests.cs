using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox files for the MC-only wiring the off-MC rules cannot run (the cost floor, StartCalc order, the input
// header, typed APIs, MT-03's hook and constructor, the pending-stop lifecycle and the GX wiring). Paths are relative to tests/Ps08Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Ps08.cs"));
		string code = Regex.Replace(src, @"//[^\n]*", "");

		// optionalCostFloor: one call site (ensureFloor, guarded by m_floorResolved), resolved in StartCalc after the run reset -> one startup Warning.
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }"), "cost floor: optionalCostFloor(1) resolved once per run (one call site)");
		Check(!code.Contains("requireCostFloor(") && !code.Contains("costFloorTicks("), "cost floor: no hard requireCostFloor / costFloorTicks for a missing cost row");
		string start = Between(code, "protected override void StartCalc()", "private void resetRun()");
		int iNeeds = start.IndexOf("sizerNeeds(", StringComparison.Ordinal), iPa = start.IndexOf("PriceActionConfig.dataStream = 2;", StringComparison.Ordinal);
		int iBase = start.IndexOf("base.StartCalc();", StringComparison.Ordinal), iReset = start.IndexOf("resetRun();", StringComparison.Ordinal), iFloor = start.IndexOf("ensureFloor();", StringComparison.Ordinal);
		Check(iNeeds >= 0 && start.Substring(start.IndexOf('{') + 1).TrimStart().StartsWith("sizerNeeds(", StringComparison.Ordinal), "StartCalc: sizerNeeds is the first statement");
		Check(iPa > iNeeds && iBase > iPa && start.Contains("PriceActionConfig.enabled = true;"), "StartCalc: PRICEACTION on Data2 (5-minute pivots) after sizerNeeds and before base.StartCalc");
		Check(iReset > iBase && iFloor > iReset, "StartCalc: base.StartCalc, then resetRun, then ensureFloor (the startup Warning)");
		Check(start.Contains("_Ps08Rules.InputProblems(") && start.Contains("m_invalid = true;") && start.Contains("trace(ETraceLevel.Error,"), "StartCalc: invalid inputs log one Error and stop trading this run");

		// Every [Input] has a header block with the seven fields and an explicit Range (no dash placeholder).
		var inputs = Regex.Matches(code, @"\[Input\]\s*public\s+[\w\.]+\s+(\w+)");
		Check(inputs.Count == 23, "inputs: " + inputs.Count + " [Input] properties (17 strategy + 6 sizer)");
		foreach (Match m in inputs)
		{
			string name = m.Groups[1].Value;
			var hm = Regex.Match(src, @"// Input: [^\n]*\b" + name + @"\b[^\n]*\n((?://[^\n]*\n){7})");
			bool ok = hm.Success;
			if (ok) foreach (string f in new[] { "// Purpose:", "// Default:", "// Units:", "// Range:", "// Effect:", "// Interactions:", "// Fixed or research-tuned:" }) ok &= hm.Groups[1].Value.Contains(f);
			if (ok) ok &= !Regex.IsMatch(hm.Groups[1].Value, @"// Range:\s*(—|-)?\s*\n");
			Check(ok, "input header: " + name + " has the 7-field // Input: block with an explicit Range");
		}
		foreach (string pair in new[] { "ClosesNeeded", "DeltaTicks", "StopInsideIb", "TargetIb", "EntryValidBars" })
			Check(Regex.IsMatch(code, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Long\b") && Regex.IsMatch(code, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Short\b") && Regex.IsMatch(code, pair + @"Long = ([\d.]+); " + pair + @"Short = \1;"), "inputs: " + pair + "Long / " + pair + "Short pair with equal defaults");
		Check(code.Contains("IbTierPct = 0.33; IbLookback = 20;") && !Regex.IsMatch(code, @"/\s*100\b"), "fractions are 0..1 (IbTierPct 0.33, no 0..100 inputs, no /100)");
		Check(code.Contains("Side = ETradeSide.Both; EntryMode = EPs08Entry.HigherLow; ExitMode = EPs08Exit.IbTarget;"), "locked defaults: Side Both, EntryMode HigherLow (item 1), ExitMode IbTarget (item 2)");

		// Typed MC APIs only, IOG disabled, C# 7.3, colon-escaped TimeSpan formats.
		Check(!Regex.IsMatch(code, @"Enum\.Parse|Enum\.TryParse|GetProperty\(|GetField\(|GetMethod\("), "typed MC APIs only (no Enum.Parse / reflection by name)");
		Check(code.Contains("[IOGMode(IOGMode.Disabled)]"), "IOG disabled");
		Check(!Regex.IsMatch(code, @"\$""|\bswitch\s*\{|\?\?=|\binit;|\bnew\(\)"), "C# 7.3: no interpolated strings, switch expressions, ??=, init or target-typed new in the rebuilt file");
		Check(Regex.IsMatch(code, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(code, @"\.ToString\(\s*""[hH]{2}:mm"), "TimeSpan formats escape the colon");

		// MT-03 hook (section 14 items 5-7) and the off-MC layout.
		Check(code.Contains("protected virtual bool hostGate(int side, out string why) { why = null; return true; }") && Regex.IsMatch(code, @"\[Input\]\s*public\s+ETradeSide\s+Side\s*\{") && code.Contains("public _PS_08_NarrowIbBreak(object _ctx) : base(_ctx)") && code.Contains("public class _PS_08_NarrowIbBreak : _VolumeProfileFuturesBase"),
			"MT-03 hook: hostGate(int side, out string why), [Input] ETradeSide Side, (object _ctx) constructor, _VolumeProfileFuturesBase base");
		Check(code.Contains("if (!sideAllows(Side, side > 0)) { logSkip(\"side-off\""), "Side honoured via sideAllows with a side-off skip");
		Check(Count(code, "hostGate(side, out why)") == 2 && !Between(code, "private void pendingBar(", "private bool sendStop(").Contains("hostGate(") && !Between(code, "protected override void CalcBar()", "private void newDay()").Contains("hostGate("),
			"I2: hostGate once per attempt (Close acceptance, HL arm), not on resends, not in CalcBar");
		foreach (string body in new[] { Between(code, "private void marketEntry(", "// ---- HigherLow"), Between(code, "private void armStop(", "private void pendingBar(") })
			Check(Regex.IsMatch(body, @"if \(!hostGate\(side, out why\)\) \{ m_st\.Spend\(\); logSkip\(""gate"""), "I2: a hostGate block uses the attempt and logs logSkip(gate, why)");
		int iIf = src.IndexOf("#if !PS08_OFFMC", StringComparison.Ordinal);
		Check(iIf > 0 && src.IndexOf("internal static class _Ps08Rules", StringComparison.Ordinal) < iIf && src.IndexOf("internal sealed class _Ps08Attempt", StringComparison.Ordinal) < iIf && src.IndexOf("public class _PS_08_NarrowIbBreak", StringComparison.Ordinal) > iIf, "layout: rules outside #if !PS08_OFFMC, the strategy inside");

		string mt = File.ReadAllText(Path.Combine("Generated", "Mt03.txt"));
		Check(mt.Contains("public class _MT_03_CompositeValueGate : _PS_08_NarrowIbBreak") && mt.Contains("{ Side = ETradeSide.Both; EntryMode = EPs08Entry.Close; }") && mt.Contains("protected override bool hostGate(int side, out string why)"),
			"MT-03: derives from PS-08, constructor sets EntryMode = EPs08Entry.Close (item 7), overrides hostGate");
		Check(!Regex.IsMatch(Regex.Replace(Regex.Replace(mt, @"/\*[\s\S]*?\*/", ""), @"//[^\n]*", ""), @"\[Input\]|OrderCreator\.") && mt.Contains("// Size: inherited from _PS_08_NarrowIbBreak: the #159 shared sizer") && !mt.Contains("GX is not built") && !mt.Contains("not yet in the build"),
			"MT-03: no [Input] or orders of its own, inherited-sizer header line kept, stale GX lines updated");

		// Pending stop lifecycle (section 5, I4 / R1) and GX wiring (R2).
		string calc = Between(code, "protected override void CalcBar()", "private void newDay()");
		Check(Regex.IsMatch(calc, @"GxMinutesToNews = minutesToNews\(\);\s*exitBar\(\);"), "R2: GxMinutesToNews = minutesToNews() right before exitBar");
		Check(calc.IndexOf("ibBar(day);", StringComparison.Ordinal) < calc.IndexOf("exitBar();", StringComparison.Ordinal) && calc.IndexOf("ibBar(day);", StringComparison.Ordinal) > 0, "I12: the IB width is recorded every session before any gate (roll-window days too)");
		Check(calc.IndexOf("if (m_armed && !GxArmed)", StringComparison.Ordinal) > calc.IndexOf("exitBar();", StringComparison.Ordinal) && calc.IndexOf("if (m_armed && !GxArmed)", StringComparison.Ordinal) < calc.IndexOf("pendingBar(day, fresh);", StringComparison.Ordinal), "I4: the armed && !GxArmed fill check runs first on every pending bar");
		Check(code.Contains("if (q != m_restQty || !GxArmed)") && code.Contains("m_restQty = q;"), "R1: exitPlan again on a resend whenever q != m_restQty || !GxArmed");
		string pend = Between(code, "private void pendingBar(", "private bool sendStop(");
		int iBack = pend.IndexOf("BackInside", StringComparison.Ordinal), iExp = pend.IndexOf("ElapseSignalBar()", StringComparison.Ordinal), iGate = pend.IndexOf("gateKey(day)", StringComparison.Ordinal), iSize = pend.IndexOf("proposeSize(", StringComparison.Ordinal);
		Check(iBack >= 0 && iExp > iBack && iGate > iExp && iSize > iGate, "I4: pending bar order back-inside, expiry, gates, then proposeSize and the resend");
		Check(Between(code, "private void cancelPending(", "// ---- GX").Contains("if (GxArmed) exitDisarm();"), "I4: every cancel calls exitDisarm when GX is armed");
		Check(code.Contains("(entryOpen() ? m_leStp : null)?.Send(trigger, q);") && code.Contains("(entryOpen() ? m_seStp : null)?.Send(trigger, q);") && code.Contains("(entryOpen() ? m_le : null)?.Send(q);") && code.Contains("(entryOpen() ? m_se : null)?.Send(q);")
			&& code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "cut-off: every entry Send goes through entryOpen() (15:30 ET, item 4)");
		Check(code.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }"), "roll gate: IsRollWindow(day) || rollOn(1)");
		Check(code.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && code.Contains("GxConfig.FinalTargetValue = Math.Abs(target - entry);") && code.Contains("GxConfig.BreakEven = EBreakEven.Off;") && !code.Contains("ETriggerUnit.RMultiple"), "GX: Points target |target - entry|, BreakEven Off in every cell");
		Check(Count(code, "GxTrailLow = double.NegativeInfinity; GxTrailHigh = double.PositiveInfinity;") >= 3 && Between(code, "private void onFill(", "private void track()").Contains("if (double.IsNaN(GxTrailLow))"), "EX-05: +/-inf at exitPlan, NaN guard on the fill");
		Check(code.Contains("mkt.BarMinutes = barMinutes(1);") && code.Contains("private int barMinutes(int ds)"), "GX: Data1 bar minutes through the private barMinutes helper");
		Check(code.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "M-PORT: PortfolioFamily = PS");
		Check(Count(code, "logSkip(") >= 13 && !code.Contains("noteSkip(") && !Regex.IsMatch(code, @"trace\(ETraceLevel\.Journal, [^;]*skip:"), "skips: rate-limited logSkip Info lines (no Journal skip strings)");
		foreach (string key in new[] { "not-narrow", "ib-warmup", "gate", "no-target", "roll-window", "news", "event-blackout", "cutoff", "side-off", "size-0", "attempt-used", "expired", "back-inside" })
			Check(code.Contains("\"" + key + "\""), "skip key " + key + " is logged");
		Check(code.Contains("\"PS08LE\"") && code.Contains("\"PS08SE\"") && code.Contains("\"PS08LESTP\"") && code.Contains("\"PS08SESTP\"") && code.Contains("GxOrderPrefix = \"PS08\";") && !Regex.IsMatch(code, @"EOrderAction\.(Sell|BuyToCover)\b"), "orders: distinct PS08 entry names; exits are GX only");
	}
}
