using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring the off-MC rules cannot run (the cost floor, StartCalc order, the input
// header, typed APIs, the market-entry lifecycle and the GX wiring). Paths are relative to tests/Dv23Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Dv23.cs"));
		string code = Regex.Replace(src, @"//[^\n]*", "");

		// optionalCostFloor: one call site (ensureFloor, guarded by m_floorResolved), resolved in StartCalc after the run reset -> one startup Warning.
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }"), "cost floor: optionalCostFloor(1) resolved once per run (one call site)");
		Check(!code.Contains("requireCostFloor(") && !code.Contains("costFloorTicks("), "cost floor: no hard requireCostFloor / costFloorTicks for a missing cost row");
		string start = Between(code, "protected override void StartCalc()", "private void resetRun()");
		int iBase = start.IndexOf("base.StartCalc();", StringComparison.Ordinal), iReset = start.IndexOf("resetRun();", StringComparison.Ordinal), iFloor = start.IndexOf("ensureFloor();", StringComparison.Ordinal);
		Check(start.Substring(start.IndexOf('{') + 1).TrimStart().StartsWith("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));", StringComparison.Ordinal), "StartCalc: sizerNeeds is the first statement");
		Check(iReset > iBase && iFloor > iReset, "StartCalc: base.StartCalc, then resetRun, then ensureFloor (the startup Warning)");
		Check(Regex.IsMatch(start, @"DvpConfig\.journalFits = DvpConfig\.journalRails = traceOn\(ETraceLevel\.Verbose\);[^;]*?base\.StartCalc\(\);"), "StartCalc: the DVP Verbose line before base.StartCalc");
		Check(start.Contains("m_invalid = true;") && start.Contains("ETraceLevel.Error") && start.Contains("_Dv23Rules.InputProblems("), "StartCalc: invalid inputs log an Error and never trade");

		// Every [Input] has a header block with the seven fields and an explicit Range (no dash placeholder).
		var inputs = Regex.Matches(code, @"\[Input\]\s*public\s+[\w\.]+\s+(\w+)");
		Check(inputs.Count == 15, "inputs: " + inputs.Count + " [Input] properties (9 strategy + 6 sizer)");
		foreach (Match m in inputs)
		{
			string name = m.Groups[1].Value;
			var hm = Regex.Match(src, @"// Input: [^\n]*\b" + name + @"\b[^\n]*\n((?://[^\n]*\n){7})");
			bool ok = hm.Success;
			if (ok) foreach (string f in new[] { "// Purpose:", "// Default:", "// Units:", "// Range:", "// Effect:", "// Interactions:", "// Fixed or research-tuned:" }) ok &= hm.Groups[1].Value.Contains(f);
			if (ok) ok &= !Regex.IsMatch(hm.Groups[1].Value, @"// Range:\s*(—|-)?\s*\n");
			Check(ok, "input header: " + name + " has the 7-field // Input: block with an explicit Range");
		}
		Check(code.Contains("StopIbLong = 0.25; StopIbShort = 0.25;") && code.Contains("TargetOffsetTicksLong = 1; TargetOffsetTicksShort = 1;") && code.Contains("DecisionHHMM = 1030;") && code.Contains("Side = ESide.Both; TouchInclusive = true;")
			&& code.Contains("NoEntryMinutesBeforeFlat = 25;") && code.Contains("NewsExitMinutes = 0;"), "defaults: StopIb 0.25 / 0.25, offsets 1 / 1, 10:30, Both, inclusive, cut-off 25, news off");
		Check(code.Contains("SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;"), "sizer defaults are the _PortSize defaults");
		Check(!Regex.IsMatch(code, @"(Pct|Fraction|Mult)\w*\s*/\s*100\b") && Count(code, "/ 100") == 1 && code.Contains("hhmm / 100"), "no 0..100 percentage inputs, no /100 (only the HHMM split)");
		Check(code.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && !Regex.IsMatch(code, @"\bEEntryGate\b|\bEGxPreset\b"), "typed nested ESide; no Gate / ExitMode preset inputs");

		// Typed MC APIs only, IOG disabled, C# 7.3, colon-escaped TimeSpan formats, no deep Bars[k], no Data2.
		Check(!Regex.IsMatch(code, @"Enum\.Parse|Enum\.TryParse|GetProperty\(|GetField\(|GetMethod\("), "typed MC APIs only (no Enum.Parse / reflection by name)");
		Check(code.Contains("[IOGMode(IOGMode.Disabled)]"), "IOG disabled");
		Check(!Regex.IsMatch(code, @"\$""|\bswitch\s*\{|\?\?=|\binit;|\bnew\(\)"), "C# 7.3: no interpolated strings, switch expressions, ??=, init or target-typed new");
		Check(Regex.IsMatch(code, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(code, @"\.ToString\(\s*""[hH]{2}:mm"), "TimeSpan formats escape the colon");
		Check(!Regex.IsMatch(code, @"Bars\.(Close|High|Low|Open|Volume|Ticks)\[[1-9]"), "no deep Data1 Bars[k] reads");
		Check(!code.Contains("IsExist(2)") && !code.Contains("logMissingData(") && !code.Contains("BarsOfData(2)") && !code.Contains("HtfClosedBar("), "no Data2 requirement (locked item 6)");
		Check(!code.Contains("sandboxBook(") && !code.Contains("RestingEntry") && !code.Contains("hostGate(") && !code.Contains("entryCutoff(") && !code.Contains("portfolioArm(") && !code.Contains("noteSkip("), "the port's sandboxBook / RestingEntry / hostGate / entryCutoff are gone");

		// CalcBar order and the GX wiring.
		string calc = Between(code, "protected override void CalcBar()", "private void newDay(");
		int iObs = calc.IndexOf("observe(et, day);", StringComparison.Ordinal), iPos = calc.IndexOf("int pos = StrategyInfo.MarketPosition;", StringComparison.Ordinal), iExit = calc.IndexOf("exitBar();", StringComparison.Ordinal), iDecide = calc.IndexOf("decide(day, et);", StringComparison.Ordinal);
		Check(iObs >= 0 && iObs < iPos, "the IB / untouched test / later hits run on every closed bar before the position branch");
		Check(Regex.IsMatch(calc, @"GxMinutesToNews = minutesToNews\(\);\s*exitBar\(\);") && iExit > 0 && iExit < iDecide, "R2: GxMinutesToNews = minutesToNews() right before exitBar; exitBar before any entry decision");
		Check(calc.Contains("if (m_mktSent) { m_mktSent = false; if (GxArmed) notFilled(); }") && Between(code, "private void notFilled()", "// ---- GX").Contains("exitDisarm();"), "an unfilled market entry drops the GX arm (exitDisarm)");
		Check(calc.Contains("if (m_st.Decided) { attemptUsed(et); return; }") && calc.Contains("if (!_Dv23Rules.IsDecisionBar(et, DecisionHHMM)) return;") && calc.Contains("if (m_invalid) return;"), "one decision per session on the decision bar; invalid inputs never trade");
		Check(calc.Contains("if (m_st.TouchPending && gxPastFlatCutoff(-1)) logTouch(\"flat-by\");") && Between(code, "private void newDay(", "private TimeSpan ibEnd()").Contains("if (m_st.TouchPending) logTouch(\"day-end\");"), "TOUCH line at the flat-by (or the day end)");
		string dec = Between(code, "private void decide(DateTime day, TimeSpan et)", "private string decideDetail(");
		int dDecide = dec.IndexOf("m_st.Decide(side);", StringComparison.Ordinal), dSkip = dec.IndexOf("if (key != null)", StringComparison.Ordinal), dSide = dec.IndexOf("ESide.LongOnly", StringComparison.Ordinal), dGate = dec.IndexOf("gateKey(day)", StringComparison.Ordinal),
			dSize = dec.IndexOf("proposeSize(side, close, structural, widened)", StringComparison.Ordinal), dPlan = dec.IndexOf("exitPlan(side > 0, close, structural, q, market(structural), name)", StringComparison.Ordinal), dSend = dec.IndexOf("(entryOpen() ? m_le : null)?.Send(q);", StringComparison.Ordinal);
		Check(dDecide >= 0 && dDecide < dSkip && dSkip < dSide && dSide < dGate && dGate < dSize && dSize < dPlan && dPlan < dSend, "decide: the day is decided first (locked items 4, 8), then skips, Side, gates, size, exitPlan, Send");
		Check(dec.Contains("(entryOpen() ? m_se : null)?.Send(q);") && dec.Contains("m_st.MarkTraded();") && dec.Contains("m_mktSent = true;"), "both sides send through entryOpen() with q");
		Check(code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }") && code.Contains("return IsRollWindow(day) || rollOn(1);"), "entryOpen() own-entry cut-off; roll gate");
		Check(code.Contains("\"DV23LE\", EOrderAction.Buy") && code.Contains("\"DV23SE\", EOrderAction.SellShort") && Count(code, "OrderCreator.") == 2 && Count(code, "Contracts.UserSpecified") == 2 && code.Contains("GxOrderPrefix = \"DV23\"; createGxOrders();"), "orders: DV23LE / DV23SE market, GX prefix DV23");
		string gx = Between(code, "private void configureGx(double target, double entry)", "private ExitMarket market(");
		Check(gx.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && gx.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && gx.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && gx.Contains("GxConfig.FinalTargetValue = Math.Abs(target - entry);")
			&& gx.Contains("GxConfig.BreakEven = EBreakEven.Off;") && gx.Contains("GxConfig.TrailMode = ETrailMode.None;") && gx.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && gx.Contains("GxConfig.FlatByHHMM = -1;")
			&& gx.Contains("GxConfig.MaxHoldDays = 0;") && gx.Contains("GxConfig.TimeStopMinutes = 0;") && gx.Contains("GxConfig.TimeStopBars = 0;") && gx.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;"), "GX config as spec 14 section 5 (N6)");
		Check(code.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);") && code.Contains("mkt.FloorTicks = m_floorTicks;"), "GX market: Data1 bar minutes, the cost floor");
		Check(code.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "PortfolioFamily = PS");
		Check(code.Contains("EventConfig.enabled = true;") && code.Contains("EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;") && code.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;"), "M-EVENT T1 -2/+10 (no flatten); RollDetection Table");

		// Skips and log lines.
		foreach (string key in new[] { "no-ib", "ib-touched", "at-mid", "no-target", "roll-window", "news", "event-blackout", "cutoff", "side-off", "size-0", "attempt-used", "position-open", "plan-rejected", "not-filled" })
			Check(code.Contains("\"" + key + "\""), "skip key " + key + " is logged");
		foreach (string line in new[] { " CFG v(", " IB day(", " DECIDE day(", " TOUCH day(", " ARM ", " EXIT side(" })
			Check(code.Contains(line), "log line DV-23" + line.TrimEnd('(') + " exists");
		Check(code.Contains("floorTicks(") && code.Contains("roll(\" + RollDetection") && code.Contains("DecisionHHMM(\" + DecisionHHMM") && code.Contains("side(\" + Side"), "CFG line carries floorTicks, roll, DecisionHHMM and Side");

		// Layout: the pure rules outside #if !DV23_OFFMC, the strategy inside; the header rewritten.
		int at = code.IndexOf("#if !DV23_OFFMC", StringComparison.Ordinal);
		Check(at > 0 && code.IndexOf("internal static class _Dv23Rules", StringComparison.Ordinal) < at && code.IndexOf("internal sealed class _Dv23Day", StringComparison.Ordinal) < at && code.IndexOf("public class _DV_23_InitialBalanceDraw", StringComparison.Ordinal) > at && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: pure rules outside #if !DV23_OFFMC, strategy inside");
		Check(src.Contains("// Chart: Data1 = 1-minute.") && !src.Contains("Data2 = 60-minute") && src.Contains("Rev 1.3") && !src.Contains("ASSUMPTION: ASSUMPTION"), "header: Data1 only, Rev 1.3, the port's ASSUMPTION text is gone");
	}
}
