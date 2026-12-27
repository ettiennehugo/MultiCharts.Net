using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring the off-MC rules cannot run (the cost floor, StartCalc order, the input
// header, typed APIs, the composite warm-up, the entry path and the GX wiring). Paths are relative to tests/Ps22Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Ps22.cs"));
		string code = Regex.Replace(src, @"//[^\n]*", "");

		// File layout: the pure rules outside #if !PS22_OFFMC, the strategy class inside it; class and file name kept (section 14 item 7).
		int iIf = code.IndexOf("#if !PS22_OFFMC", StringComparison.Ordinal), iRules = code.IndexOf("internal static class _Ps22Rules", StringComparison.Ordinal), iAtt = code.IndexOf("internal sealed class _Ps22Attempt", StringComparison.Ordinal), iCls = code.IndexOf("public class _PS_22_LvnEdgeRejection : _VolumeProfileFuturesBase", StringComparison.Ordinal);
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iAtt > 0 && iAtt < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _Ps22Rules / _Ps22Attempt outside #if !PS22_OFFMC, _PS_22_LvnEdgeRejection inside it");
		Check(src.Contains("// Rules version: specs/strategies/15-ps-22-composite-lvn-edge-rejection.md Rev 1.2") && code.Contains("private const string RulesVersion = \"spec15-rev1.2\";"), "header and CFG name spec 15 Rev 1.2");
		Check(!src.Contains("GX is not built") && !src.Contains("GX is specified and not yet in the build") && !src.Contains("_Ex29LvnEdgeRejection : "), "header: no stale port lines");

		// optionalCostFloor: one call site (ensureFloor, guarded by m_floorResolved), resolved in StartCalc after the run reset -> one startup Warning.
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }"), "cost floor: optionalCostFloor(1) resolved once per run (one call site)");
		Check(!code.Contains("requireCostFloor(") && !code.Contains("costFloorTicks("), "cost floor: no hard requireCostFloor / costFloorTicks for a missing cost row");
		Check(Between(code, "private void resetRun()", "private void resetTrade()").Contains("m_floorResolved = false;"), "cost floor: m_floorResolved reset in resetRun");
		string start = Between(code, "protected override void StartCalc()", "private void resetRun()");
		int iNeeds = start.IndexOf("sizerNeeds(", StringComparison.Ordinal), iHtf = start.IndexOf("HtfStreams = new[] { 2 };", StringComparison.Ordinal);
		int iBase = start.IndexOf("base.StartCalc();", StringComparison.Ordinal), iReset = start.IndexOf("resetRun();", StringComparison.Ordinal), iFloor = start.IndexOf("ensureFloor();", StringComparison.Ordinal);
		Check(iNeeds >= 0 && start.Substring(start.IndexOf('{') + 1).TrimStart().StartsWith("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));", StringComparison.Ordinal), "StartCalc: sizerNeeds is the first statement");
		Check(iHtf > iNeeds && iBase > iHtf, "StartCalc: HtfStreams = Data2 before base.StartCalc");
		Check(Regex.IsMatch(start, @"DevelopingSource = EDevelopingSource\.Own; OwnProfileWindow = EOwnProfileWindow\.Rth;\s*/\*[\s\S]*?\*/\s*DvpConfig\.journalFits = DvpConfig\.journalRails = traceOn\(ETraceLevel\.Verbose\);\s*(/\*[\s\S]*?\*/)?\s*base\.StartCalc\(\);"), "StartCalc: Own RTH profiles re-applied and the DVP journals Verbose before base.StartCalc");
		Check(iReset > iBase && iFloor > iReset, "StartCalc: base.StartCalc, then resetRun, then ensureFloor (the startup Warning)");
		Check(start.Contains("m_invalid = true;") && start.Contains("trace(ETraceLevel.Error, ID + \" Error: invalid inputs, no trades this run: \""), "StartCalc: invalid inputs log an Error and stop trading");
		string create = Between(code, "protected override void Create()", "protected override void StartCalc()");
		Check(create.Contains("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;") && create.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;"), "Create: DevelopingSource Own, OwnProfileWindow Rth (the composite), Table roll detection");
		Check(create.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"), "Create: the event calendar is enabled (I1: EventBlackout is false while EventConfig.enabled is false)");

		// Every [Input] has a header block with the seven fields and an explicit Range (no dash placeholder).
		var inputs = Regex.Matches(code, @"\[Input\]\s*public\s+[\w\.]+\s+(\w+)");
		Check(inputs.Count == 21, "inputs: " + inputs.Count + " [Input] properties (15 strategy + 6 sizer)");
		foreach (Match m in inputs)
		{
			string name = m.Groups[1].Value;
			var hm = Regex.Match(src, @"// Input: [^\n]*\b" + name + @"\b[^\n]*\n((?://[^\n]*\n){7})");
			bool ok = hm.Success;
			if (ok) foreach (string f in new[] { "// Purpose:", "// Default:", "// Units:", "// Range:", "// Effect:", "// Interactions:", "// Fixed or research-tuned:" }) ok &= hm.Groups[1].Value.Contains(f);
			if (ok) ok &= !Regex.IsMatch(hm.Groups[1].Value, @"// Range:\s*(—|-)?\s*\n");
			Check(ok, "input header: " + name + " has the 7-field // Input: block with an explicit Range");
		}
		foreach (string pair in new[] { "DeltaTicks", "CloseHalfFrac", "StopBufferTicks", "TargetR" })
			Check(Regex.IsMatch(code, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Long\b") && Regex.IsMatch(code, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Short\b") && Regex.IsMatch(code, pair + @"Long = ([\d.]+); " + pair + @"Short = \1;"), "inputs: " + pair + "Long / " + pair + "Short pair with equal defaults");
		Check(code.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && Regex.IsMatch(code, @"\[Input\]\s*public\s+ESide\s+Side\b") && !Regex.IsMatch(code, @"\bETradeSide\b") && !code.Contains("sideAllows("), "inputs: typed nested ESide (no ETradeSide / sideAllows, spec 15 Rev 1.1 B1)");
		Check(Regex.IsMatch(code, @"\[Input\]\s*public\s+int\s+CompositeSessions\b") && Regex.IsMatch(code, @"\[Input\]\s*public\s+bool\s+HvnVeto\b"), "inputs: CompositeSessions (int) and HvnVeto (bool), the two sweep axes");
		Check(code.Contains("Side = ESide.Both; CompositeSessions = 20; HvnVeto = false;") && code.Contains("DeltaTicksLong = 1;") && code.Contains("CloseHalfFracLong = 0.5;") && code.Contains("StopBufferTicksLong = 1;")
			&& code.Contains("TargetRLong = 1.0;") && code.Contains("WindowStartHHMM = 945; WindowEndHHMM = 1500;") && code.Contains("NewsExitMinutes = 0;") && code.Contains("NoEntryMinutesBeforeFlat = 25;"), "inputs: the locked defaults (Both, 20 sessions, veto off, 1 tick, 0.5, 1 tick, 1.0 R, 09:45-15:00, news off, cut-off 25)");
		Check(code.Contains("SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;"), "inputs: the six #159 sizer inputs with the _PortSize defaults (RiskPct 0.01)");
		Check(!Regex.IsMatch(code, @"(Pct|Frac\w*)\s*/\s*100\b") && !code.Contains("class Ps22Config") && !code.Contains("Cfg.") && !Regex.IsMatch(code, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bentryGateNeeds\(|\bhonorExit\(|\bFlatBy\s*=|\bMaxTradesPerDay\s*="), "port leftovers dropped: no Cfg, Gate, ExitMode, hostGate / entryCutoff, FlatBy / MaxTradesPerDay; fractions 0..1 (no /100)");
		Check(!code.Contains("[Obsolete") && !Regex.IsMatch(code, @"Math\.Min\(\s*q\s*,|maxContracts|MaxContracts") && !code.Contains("portfolioArm(") && !code.Contains("sandboxBook("), "no [Obsolete], no position-size cap, no portfolioArm / sandboxBook");

		// Typed MC APIs only, IOG disabled, C# 7.3, colon-escaped TimeSpan formats.
		Check(!Regex.IsMatch(code, @"Enum\.Parse|Enum\.TryParse|GetProperty\(|GetField\(|GetMethod\("), "typed MC APIs only (no Enum.Parse / reflection by name)");
		Check(code.Contains("[IOGMode(IOGMode.Disabled)]"), "IOG disabled");
		Check(!Regex.IsMatch(code, @"\$""|\bswitch\s*\{|\?\?=|\binit;|\bnew\(\)"), "C# 7.3: no interpolated strings, switch expressions, ??=, init or target-typed new");
		Check(Regex.IsMatch(code, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(code, @"\.ToString\(\s*""[hH]{2}:mm"), "TimeSpan formats escape the colon");

		// The composite (section 4 step 1, I2).
		string nd = Between(code, "private void newDay()", "private bool newSignalBar()");
		int iCount = nd.IndexOf("migrationProfiles(1, CompositeSessions).Count", StringComparison.Ordinal), iComp = nd.IndexOf("Composite(1, CompositeSessions)", StringComparison.Ordinal);
		Check(iCount > 0 && iComp > iCount && nd.Contains("if (m_completed >= CompositeSessions)"), "composite: the completed non-partial profile count is checked before Composite(1, CompositeSessions) is read (I2)");
		Check(nd.Contains("m_crossesRoll = m_hasComp && comp.crossesRoll;") && nd.Contains("_Ps22Rules.LevelSkip(m_completed, CompositeSessions, m_hasComp, m_crossesRoll)") && nd.Contains("comp.lvns") && nd.Contains("comp.hvns"), "composite: the splice skip, then the LVN edges and HVN nodes of the day");
		Check(nd.Contains("if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();"), "new day: a flat GX arm is dropped");

		// Orders and the entry path (sections 4 step 8, 5 Orders, 7).
		Check(code.Contains("\"PS22LE\", EOrderAction.Buy") && code.Contains("\"PS22SE\", EOrderAction.SellShort") && Count(code, "OrderCreator.") == 2 && !Regex.IsMatch(code, @"EOrderAction\.(Sell|BuyToCover)\b") && code.Contains("GxOrderPrefix = \"PS22\"; createGxOrders();") && Count(code, "Contracts.UserSpecified") == 2, "orders: PS22LE / PS22SE market (UserSpecified) only; exits are GX's (PS22LS / LT / LX), no host exit orders");
		Check(code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }") && code.Contains("(entryOpen() ? m_le : null)?.Send(q);") && code.Contains("(entryOpen() ? m_se : null)?.Send(q);") && !Regex.IsMatch(code, @"(?<![\w.?])m_(le|se)\.Send\("), "entry: own-entry entryOpen() pattern, every Send through it");
		string entry = Between(code, "private void marketEntry(", "private void configureGx(");
		int iProp = entry.IndexOf("proposeSize(side, entry, structural, widened)", StringComparison.Ordinal), iQ = entry.IndexOf("if (q < 1)", StringComparison.Ordinal), iOpen = entry.IndexOf("order == null || !entryOpen()", StringComparison.Ordinal);
		int iPlan = entry.IndexOf("exitPlan(side > 0, entry, structural, q, mkt, name)", StringComparison.Ordinal), iSend = entry.IndexOf("?.Send(q);", StringComparison.Ordinal);
		Check(iProp > 0 && iQ > iProp && iOpen > iQ && iPlan > iOpen && iSend > iPlan, "entry (I3): proposeSize, q > 0, the order and entryOpen() are all checked before exitPlan, then Send in the same CalcBar");
		Check(Regex.IsMatch(entry, @"if \(double\.IsNaN\(gxStop\)\) \{ if \(GxArmed\) exitDisarm\(\);") && Regex.IsMatch(entry, @"if \(!open\) \{ exitDisarm\(\);"), "entry (I3): an entry not sent after exitPlan drops the GX arm (exitDisarm)");
		Check(code.Contains("private void dropUnfilled()") && Between(code, "private void dropUnfilled()", "private void newDay()").Contains("if (GxArmed) { exitDisarm(); logSkip(\"unfilled\""), "unfilled: a market entry that did not fill drops the flat GX arm on the next bar");
		string sig = Between(code, "private void signalBar(", "private void marketEntry(");
		Check(sig.Contains("double entry = m_c5;") && sig.Contains("_Ps22Rules.BarStop(side, m_h5, m_l5, side > 0 ? StopBufferTicksLong : StopBufferTicksShort, tick)") && sig.Contains("_Ps22Rules.Widen(side, entry, structural, m_floorTicks * tick)"), "entry: planned entry = the qualifying 5-minute close; stop at the rejection-bar extreme -/+ buffer, cost-floored");
		int iUsed = sig.IndexOf("if (m_st.Used)", StringComparison.Ordinal), iSpend = sig.IndexOf("m_st.Spend();", StringComparison.Ordinal), iVeto = sig.IndexOf("\"hvn-veto\"", StringComparison.Ordinal), iSide = sig.IndexOf("\"side-off\"", StringComparison.Ordinal), iGate = sig.IndexOf("gateKey(day)", StringComparison.Ordinal);
		Check(iUsed > 0 && iSpend > iUsed && iVeto > iSpend && iSide > iSpend && iGate > iSpend, "first signal: the day is spent on the first qualifying rejection before the veto, Side and the gates (locked, section 14 item 6)");
		Check(sig.Contains("if (HvnVeto && _Ps22Rules.Vetoed(side, entry, target, m_st.HvnLow, m_st.HvnHigh))"), "veto: HvnVeto on tests the TargetR x R target against the nearest HVN (long and short)");
		Check(sig.IndexOf("_Ps22Rules.InWindow(et5, WindowStartHHMM, WindowEndHHMM)", StringComparison.Ordinal) >= 0 && sig.Contains("ToEastern(m_last5).TimeOfDay"), "window: tested on the 5-minute close time (section 14 item 4)");
		Check(code.Contains("HtfClosedBar(2, 0, out t5,") && code.Contains("HtfClosedBar(2, 1, out tp,") && code.Contains("m_prev5 = cp;"), "signal bar: the closed 5-minute bar and the previous closed close through HtfClosedBar");
		Check(code.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }"), "roll gate: IsRollWindow(day) || rollOn(1)");
		Check(code.Contains("if (!IsExist(2)) { logMissingData(\"Data2\"); return; }"), "Data2 is required (logMissingData)");
		string gk = Between(code, "private string gateKey(DateTime day)", "private string gateDetail(");
		Check(gk.Contains("rollDay(day)") && gk.Contains("EventBlackout") && gk.Contains("newsWindow()") && gk.Contains("!entryOpen()"), "gates: roll window, EventBlackout, news window, cut-off");

		// GX wiring (section 5).
		string gx = Between(code, "private void configureGx(", "private ExitMarket market(");
		foreach (string s in new[] { "GxConfig.InitialStop = EInitialStop.EntryProvided;", "GxConfig.TargetMode = ETargetMode.SingleTarget;", "GxConfig.FinalTargetUnit = ETriggerUnit.RMultiple;", "GxConfig.FinalTargetValue = side > 0 ? TargetRLong : TargetRShort;",
			"GxConfig.BreakEven = EBreakEven.Off;", "GxConfig.TrailMode = ETrailMode.None;", "GxConfig.SessionExit = ESessionExit.FlatBy;", "GxConfig.FlatByHHMM = -1;", "GxConfig.MaxHoldDays = 0;", "GxConfig.TimeStopBars = 0;", "GxConfig.TimeStopMinutes = 0;", "GxConfig.NewsExitMinutes = NewsExitMinutes;" })
			Check(gx.Contains(s), "GX: " + s);
		Check(!code.Contains("GxInvalidate"), "GX: GxInvalidate unused (stays false)");
		Check(code.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);") && code.Contains("private int barMinutes(int ds)"), "GX: Data1 bar minutes through the private barMinutes helper");
		Check(Regex.IsMatch(Between(code, "protected override void CalcBar()", "private void dropUnfilled()"), @"GxMinutesToNews = minutesToNews\(\);\s*exitBar\(\);") && code.Contains("if (NewsExitMinutes <= 0) return double.NaN;") && !code.Contains("GxMinutesToNews = double.NaN"), "GX: GxMinutesToNews = minutesToNews() right before exitBar");
		Check(code.Contains("return !double.IsNaN(m) && m > 0 && m < NewsExitMinutes + barMinutes(1);"), "news window: 0 < MinutesTo(T1) < NewsExitMinutes + bar minutes (PS-25:1069-1074)");
		Check(code.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }") && !code.Contains("portfolioArm("), "M-PORT: PortfolioFamily = PS, no separate portfolioArm");

		// Logging (section 9).
		Check(Count(code, "logSkip(") >= 10 && !code.Contains("noteSkip(") && !Regex.IsMatch(code, @"trace\(ETraceLevel\.Journal, [^;]*skip:"), "skips: rate-limited logSkip Info lines (no Journal skip strings)");
		foreach (string key in new[] { "no-composite", "composite-crosses-roll", "hvn-veto", "roll-window", "news", "event-blackout", "cutoff", "side-off", "size-0", "attempt-used", "warmup" })
			Check(code.Contains("\"" + key + "\""), "skip key " + key + " is logged");
		Check(code.Contains("risk$/ct(") && code.Contains("SIZE line for the binding cap"), "size-0 skip names risk$ and the binding cap");
		Check(code.Contains("ID + \" CFG v(\"") && code.Contains("floorTicks(\" + m_floorTicks") && code.Contains("roll(\" + RollDetection") && code.Contains("compositeSessions(\" + CompositeSessions") && code.Contains("hvnVeto(\" + HvnVeto") && code.Contains("side(\" + Side"), "logging: CFG with floorTicks, roll, CompositeSessions, HvnVeto, Side");
		Check(code.Contains("ID + \" LEVEL day(\"") && code.Contains(") lvns(\"") && code.Contains(") hvns(\"") && code.Contains("+ \") crossesRoll(\""), "logging: LEVEL day / compositeSessions / lvns / hvns / crossesRoll once per session");
		Check(code.Contains("ID + \" SIGNAL side(\"") && code.Contains("\") lvnLow(\"") && code.Contains("\") lvnHigh(\"") && code.Contains("\") delta(\"") && code.Contains("+ \") stop(\"") && code.Contains("\") target(\""), "logging: SIGNAL side / lvnLow / lvnHigh / close / delta / stop / target");
		Check(code.Contains("ID + \" EXIT side(\"") && code.Contains("\") mfe(\"") && code.Contains("\") mae(\"") && code.Contains("logSignal(ID, side,") && code.Contains("journalArm(name, entry, widened, target, ctx);"), "logging: EXIT, logSignal for every signal and journalArm on the armed entry");
	}
}
