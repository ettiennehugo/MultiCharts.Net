using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring the off-MC rules cannot run (the cost floor, StartCalc order, the input header,
// typed APIs, the composite, the intra-bar order, the unfilled-entry disarm, the entry path and the GX wiring). Paths are relative to tests/Sw05Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }
	static int At(string s, string what) { return s.IndexOf(what, StringComparison.Ordinal); }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Sw05.cs"));
		string code = Regex.Replace(src, @"//[^\n]*", "");

		// File layout: the pure rules outside #if !SW05_OFFMC, the strategy class inside it; class and file name kept (section 14 item 9).
		int iIf = At(code, "#if !SW05_OFFMC"), iRules = At(code, "internal static class _Sw05Rules"), iAv = At(code, "internal sealed class _Sw05Avwap"), iDay = At(code, "internal sealed class _Sw05Day"),
			iCls = At(code, "public class _SW_05_CompositeGapAnd : _VolumeProfileFuturesBase");
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iAv > 0 && iAv < iIf && iDay > 0 && iDay < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _Sw05Rules / _Sw05Avwap / _Sw05Day outside #if !SW05_OFFMC, _SW_05_CompositeGapAnd inside it");
		Check(src.Contains("// Rules version: specs/strategies/30-sw-05-composite-gap-and-go.md Rev 1.2") && code.Contains("private const string RulesVersion = \"spec30-rev1.2\";"), "header and CFG name spec 30 Rev 1.2");
		Check(code.Contains("public _SW_05_CompositeGapAnd(object _ctx) : base(_ctx)") && code.Contains("[IOGMode(IOGMode.Disabled)]") && Regex.Matches(code, @"\bpublic\s+class\s+").Count == 1, "class kept, IOG disabled, one public class");
		Check(code.Contains("protected override string PortfolioFamily { get { return \"SW\"; } }"), "M-PORT: PortfolioFamily = SW (section 6)");
		Check(!code.Contains("[Obsolete") && !code.Contains("Enum.Parse") && !code.Contains("GetProperty(") && !code.Contains("GetMethod(") && !code.Contains("GetField(") && !Regex.IsMatch(code, @"\$"""), "clean, typed APIs: no [Obsolete], no Enum.Parse, no reflection by name, no interpolated strings (C# 7.3)");
		Check(!code.Contains("hostGate(") && !code.Contains("entryCutoff(") && !code.Contains("sandboxBook(") && !code.Contains("RestingEntry") && !code.Contains("EEntryGate") && !code.Contains("EGxPreset") && !code.Contains("honorExit(") && !code.Contains("rollSkip(") && !code.Contains("widen(bool"),
			"port dropped: hostGate / entryCutoff / sandboxBook / RestingEntry / Gate / EGxPreset ExitMode / honorExit / rollSkip / per-call widen (section 12)");

		// optionalCostFloor: one call site (ensureFloor, guarded by m_floorResolved), resolved in StartCalc after the run reset -> one startup Warning.
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }"), "cost floor: optionalCostFloor(1) resolved once per run (one call site)");
		Check(!code.Contains("requireCostFloor(") && !code.Contains("costFloorTicks("), "cost floor: no hard requireCostFloor / costFloorTicks for a missing cost row");
		Check(Between(code, "private void resetRun()", "private void resetTrade()").Contains("m_floorResolved = false;"), "cost floor: m_floorResolved reset in resetRun");
		Check(code.Contains("double widened = _Sw05Rules.Widen(side, c, structural, m_floorTicks * tick);"), "cost floor: the widening uses the stored m_floorTicks (never optionalCostFloor per widen)");
		string start = Between(code, "protected override void StartCalc()", "private void resetRun()");
		int iNeeds = At(start, "sizerNeeds("), iDaily = At(start, "NeedsDaily = true; DailyConfig.dataStream = 2; DailyConfig.atrRestartOnRoll = false;"), iAtr = At(start, "DailyConfig.atrLength = 20;"),
			iOwn = At(start, "DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;"), iBase = At(start, "base.StartCalc();"), iReset = At(start, "resetRun();"), iFloor = At(start, "ensureFloor();");
		Check(iNeeds >= 0 && start.Substring(start.IndexOf('{') + 1).TrimStart().StartsWith("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));", StringComparison.Ordinal), "StartCalc: sizerNeeds is the first statement");
		Check(iDaily > iNeeds && iAtr > iDaily && iOwn > iNeeds && iBase > iDaily && iBase > iAtr && iBase > iOwn, "StartCalc: NeedsDaily / DailyConfig.dataStream = 2 / atrLength 20 / atrRestartOnRoll false and the Own RTH profiles re-applied before base.StartCalc");
		Check(Regex.IsMatch(start, @"DevelopingSource = EDevelopingSource\.Own; OwnProfileWindow = EOwnProfileWindow\.Rth;\s*/\*[\s\S]*?\*/\s*DvpConfig\.journalFits = DvpConfig\.journalRails = traceOn\(ETraceLevel\.Verbose\);\s*(/\*[\s\S]*?\*/)?\s*base\.StartCalc\(\);"), "StartCalc: the DVP journals Verbose before base.StartCalc");
		Check(iReset > iBase && iFloor > iReset, "StartCalc: base.StartCalc, then resetRun, then ensureFloor (the startup Warning)");
		Check(start.Contains("m_invalid = true;") && start.Contains("trace(ETraceLevel.Error, ID + \" Error: invalid inputs, no trades this run: \"") && start.Contains("_Sw05Rules.InputProblems("), "StartCalc: invalid inputs log an Error and stop trading");
		Check(start.Contains("if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;"), "StartCalc: roll detection Off on a non-futures symbol");
		string create = Between(code, "protected override void Create()", "protected override void StartCalc()");
		Check(create.Contains("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;") && create.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;")
			&& create.Contains("NeedsDaily = true; DailyConfig.dataStream = 2; DailyConfig.atrLength = 20; DailyConfig.atrRestartOnRoll = false;"), "Create: Own RTH profiles (the composite), Table roll detection, M-DAILY on the Data2 daily series");
		Check(create.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"), "Create: the event calendar is enabled (EventBlackout is false while EventConfig.enabled is false)");
		Check(!code.Contains("IsExist(2)") && !code.Contains("logMissingData(") && !code.Contains("HtfStreams") && !code.Contains("BarsOfData(2)") && !Regex.IsMatch(code, @"\bIsRth\(\)"), "Data: no 60-minute Data2, no IsExist(2) / logMissingData guard, no IsRth() (Rev 1.1 G5, Batch 6 B1)");

		// Every [Input] has a header block with the seven fields and an explicit Range (no dash placeholder).
		var inputs = Regex.Matches(code, @"\[Input\]\s*public\s+[\w\.]+\s+(\w+)");
		Check(inputs.Count == 15, "inputs: " + inputs.Count + " [Input] properties (9 strategy + 6 sizer)");
		foreach (Match m in inputs)
		{
			string name = m.Groups[1].Value;
			var hm = Regex.Match(src, @"// Input: [^\n]*\b" + name + @"\b[^\n]*\n((?://[^\n]*\n){7})");
			bool ok = hm.Success;
			if (ok) foreach (string f in new[] { "// Purpose:", "// Default:", "// Units:", "// Range:", "// Effect:", "// Interactions:", "// Fixed or research-tuned:" }) ok &= hm.Groups[1].Value.Contains(f);
			if (ok) ok &= !Regex.IsMatch(hm.Groups[1].Value, @"// Range:\s*(—|-)?\s*\n") && !hm.Groups[1].Value.Contains("—");
			Check(ok, "input header: " + name + " has the 7-field // Input: block with an explicit Range");
		}
		Check(Regex.IsMatch(code, @"\[Input\]\s*public\s+double\s+GapAtrLong\b") && Regex.IsMatch(code, @"\[Input\]\s*public\s+double\s+GapAtrShort\b") && code.Contains("GapAtrLong = 0.25; GapAtrShort = 0.25;"), "inputs: GapAtrLong / GapAtrShort pair with equal defaults (section 8.2)");
		Check(code.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && Regex.IsMatch(code, @"\[Input\]\s*public\s+ESide\s+Side\b") && !Regex.IsMatch(code, @"\bETradeSide\b") && !code.Contains("sideAllows("), "inputs: typed nested ESide (no ETradeSide / sideAllows)");
		Check(code.Contains("public enum ESw05ExitMode { Time, AvwapTrail }") && Regex.IsMatch(code, @"\[Input\]\s*public\s+ESw05ExitMode\s+ExitMode\b"), "inputs: typed nested ESw05ExitMode ExitMode");
		Check(code.Contains("Side = ESide.Both; ExitMode = ESw05ExitMode.Time; CompositeSessions = 20; FirstHourMinutes = 60;") && code.Contains("HoldSessions = 1; NewsExitMinutes = 0;") && code.Contains("NoEntryMinutesBeforeFlat = 25;"), "inputs: the locked defaults (section 8.1, section 14)");
		Check(code.Contains("SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;"), "inputs: the #159 sizer defaults (fractions 0..1)");
		Check(src.Contains("// Default: 25 minutes") && src.Contains("// Chart: Data1 = 1-minute. Data2 = 1-day (daily ATR20d and ADV20).") && !src.Contains("Data2 = 60-minute"), "header: NoEntryMinutesBeforeFlat 25 minutes; the Data lines name Data2 = 1-day (Rev 1.1 G5)");
		Check(src.Contains("MaxHoldDays 1 closes it at the next trading session's flat-by cutoff (session end minus 5 minutes, early-close aware; an evening entry belongs to the next trading date)") && src.Contains("owner decision 2026-11-22: keep holding overnight")
			&& src.Contains("HoldSessions = 2 exits one session later") && !src.Contains("Flat at the session value end") && !src.Contains("first bar dated the next calendar day"), "header: the overnight hold sentence and the owner's ruling kept, HoldSessions 2 added (spec 30 section 2 rebuild notes)");

		// The decision (section 4): composite count, crossesRoll, ATR, decision bar by ET close, RTH by IsRthValueBarEt.
		string dec = Between(code, "private void decisionBar(DateTime day, DateTime et)", "private bool rollDay(");
		Check(dec.Contains("own = OwnCompletedProfiles(n);") && dec.Contains("if (own != null) foreach (VpExtra e in own) if (e != null && !e.isPartial) nonPartial++;") && dec.Contains("if (nonPartial >= n) { try { comp = Composite(1, n); }")
			&& dec.Contains("bool crosses = comp != null && comp.crossesRoll;") && dec.Contains("_Sw05Rules.ContextKey(nonPartial, n, comp != null, crosses, atr)"), "decision: the completed non-partial count before Composite(1, n), the crossesRoll and ATR20d checks (section 3, section 4 step 2)");
		Check(dec.Contains("atr = DailyContext != null ? DailyContext.Atr20d : double.NaN;") && dec.Contains("double rthOpen = Session != null ? Session.rthOpen : 0, c = Bars.Close[0];") && dec.Contains("_Sw05Rules.SetupKey(rthOpen, vah, val, atr, GapAtrLong, GapAtrShort, c, out side)"), "decision: Session.rthOpen, the decision close and DailyContext.Atr20d feed the gap / acceptance rules");
		Check(dec.Contains("\" LEVEL day(\"") && dec.Contains("compVah(") && dec.Contains("compVal(") && dec.Contains("compPoc(") && dec.Contains("sessions(") && dec.Contains("crossesRoll(") && dec.Contains("atr20d(") && dec.Contains("rthOpen("), "decision: the LEVEL line once per session on the decision bar (section 9)");
		Check(dec.IndexOf("m_day.Decide();", StringComparison.Ordinal) >= 0 && dec.IndexOf("m_day.Decide();", StringComparison.Ordinal) < dec.IndexOf("ContextKey(", StringComparison.Ordinal), "decision: decided once per day before any skip");

		// CalcBar intra-bar order (section 4): (0) day reset, (1) AVWAP / fill / trail, (2) GxInvalidate cleared when flat, GxMinutesToNews, exitBar, (3) unfilled disarm, (4) decision.
		string calc = Between(code, "protected override void CalcBar()", "private TimeSpan decisionTime()");
		int cClose = At(calc, "if (Bars.Status != EBarState.Close) return;"), cRoll = At(calc, "m_day.Roll(day);"), cFill = At(calc, "if (pos != 0 && !m_inTrade) onFill(pos);"), cRth = At(calc, "bool rthValue = IsRthValueBarEt(et);"),
			cBar = At(calc, "m_day.Bar(day, rthValue,"), cTrail = At(calc, "if (pos != 0) { track(); trailBar(et); }"), cInv = At(calc, "else if (GxInvalidate) GxInvalidate = false;"), cNews = At(calc, "GxMinutesToNews = minutesToNews();"),
			cEx = At(calc, "exitBar();"), cHeld = At(calc, "if (pos != 0) { afterExitBar(); if (step != ESw05Decision.None) heldDecision(day, et); return; }"), cFlat = At(calc, "if (m_inTrade) onFlat();"),
			cUnf = At(calc, "if (m_sent) { m_sent = false; if (GxArmed) { exitDisarm(); logSkip(\"unfilled\","), cInval = At(calc, "if (m_invalid) return;"), cMiss = At(calc, "if (step == ESw05Decision.Missed)"), cDec = At(calc, "if (step == ESw05Decision.Decide) decisionBar(day, et);");
		Check(cClose >= 0 && cRoll > cClose && cFill > cRoll && cRth > cFill && cBar > cRth && cTrail > cBar && cInv > cTrail && cNews > cInv && cEx > cNews, "CalcBar: closed bars, day reset, fill, AVWAP accumulators, trail (GxInvalidate), GxInvalidate cleared when flat, GxMinutesToNews, exitBar (section 4 steps 0-2)");
		Check(cHeld > cEx && cFlat > cHeld && cUnf > cFlat && cInval > cUnf && cMiss > cInval && cDec > cMiss, "CalcBar: held position -> position-open on the decision bar; then onFlat, the unfilled-entry disarm before any early return, then the decision (section 4 steps 3-4, Rev 1.1 G5)");
		Check(Regex.Matches(calc, @"\breturn;").Count >= 1 && calc.Substring(0, cUnf).Replace("if (Bars.Status != EBarState.Close) return;", "").Replace("heldDecision(day, et); return; }", "").IndexOf("return;", StringComparison.Ordinal) < 0, "CalcBar: no early return between the bar close test and the unfilled-entry disarm except the in-position branch (GX never left armed while flat)");
		Check(code.Contains("private void heldDecision(DateTime day, DateTime et)") && code.Contains("logSkip(\"position-open\""), "position-open: no entry while a position is held from an earlier day (section 4 step 6)");
		Check(Between(code, "private void onFlat()", "private double lastExitPrice()").Contains("GxInvalidate = false;"), "GxInvalidate cleared on the flat transition too");
		string trail = Between(code, "private void trailBar(DateTime et)", "private void track()");
		Check(trail.Contains("if (ExitMode != ESw05ExitMode.AvwapTrail || GxInvalidate || m_side == 0) return;") && trail.Contains("if (!m_day.TrailHit(m_side, c)) return;") && trail.Contains("GxInvalidate = true;"), "trail: AvwapTrail only, a close strictly through the trade-owned AVWAP sets GxInvalidate before exitBar (section 5)");
		Check(code.Contains("private void onFill(int pos)") && Between(code, "private void onFill(int pos)", "private void trailBar(").Contains("m_sent = false;"), "fill: the sent flag clears on the fill");

		// The entry path (section 4 steps 5-7): skips use the attempt, gates, sizer, exitPlan, the Send through entryOpen().
		string ent = Between(code, "private void entry(DateTime day, DateTime et, int side,", "private void configureGx()");
		int eUsed = At(ent, "if (m_day.AttemptUsed)"), eSide = At(ent, "_Sw05Rules.SideAllowed(Side == ESide.LongOnly, Side == ESide.ShortOnly, side)"), eWrong = At(ent, "_Sw05Rules.AvwapWrongSide(side, c, avwap)"), eBeyond = At(ent, "_Sw05Rules.StopBeyondEntryOk(side, c, widened, tick)"),
			eGate = At(ent, "string g = gateKey(day);"), eSize = At(ent, "int q = proposeSize(side, c, structural, widened);"), eSpend = ent.IndexOf("m_day.Spend();", Math.Max(0, At(ent, "int q = proposeSize(")), StringComparison.Ordinal), eGx = At(ent, "configureGx();"),
			ePlan = At(ent, "double gxStop = exitPlan(side > 0, c, structural, q, market(structural), name);"), eSend = At(ent, "if (side > 0) (entryOpen() ? m_le : null)?.Send(q);"), eSent = At(ent, "m_sent = true;");
		Check(eUsed >= 0 && eSide > eUsed && eWrong > eSide && eBeyond > eWrong && eGate > eBeyond && eSize > eGate && eSpend > eSize && eGx > eSpend && ePlan > eGx && eSend > ePlan && eSent > eSend,
			"entry: attempt, side-off, avwap-wrong-side, stop-beyond-entry, gates, proposeSize, attempt used, configureGx, exitPlan, then the market Send through entryOpen() (section 4 steps 5-7)");
		Check(ent.Contains("else (entryOpen() ? m_se : null)?.Send(q);") && !Regex.IsMatch(code, @"(?<![\w.?])m_(le|se)\.Send\("), "entry: SW05LE / SW05SE are sent only through entryOpen()");
		Check(Count(ent, "m_day.Spend();") == 5 && ent.Contains("logSkip(\"side-off\"") && ent.Contains("logSkip(\"avwap-wrong-side\"") && ent.Contains("logSkip(\"stop-beyond-entry\"") && ent.Contains("logSkip(g,") && ent.Contains("logSkip(\"size-0\""),
			"entry: side-off, avwap-wrong-side, stop-beyond-entry, a gate skip and size-0 each use the day's attempt (section 4 step 7)");
		Check(ent.Contains("risk$/ct(") && ent.Contains("see the SIZE line for the binding cap"), "entry: the size-0 skip names risk$ and the binding cap");
		Check(ent.Contains("if (ExitMode == ESw05ExitMode.AvwapTrail && _Sw05Rules.AvwapWrongSide(side, c, avwap))") && ent.Contains("double tick = tickSize(), avwap = m_day.Daily.Value;"), "entry: avwap-wrong-side reads the daily RTH-open AVWAP, AvwapTrail only (Rev 1.1 G4b)");
		string gate = Between(code, "private string gateKey(DateTime day)", "private string gateDetail(");
		Check(gate.Contains("if (rollDay(day)) return \"roll-window\";") && gate.Contains("if (EventBlackout) return \"event-blackout\";") && gate.Contains("if (newsWindow()) return \"news\";") && gate.Contains("if (!entryOpen()) return \"entry-cutoff\";"), "gates: roll-window, event-blackout, news, entry-cutoff (section 4 step 6)");
		Check(code.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }") && code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "gates: the roll gate IsRollWindow(day) || rollOn(1) and the exact entryOpen() cut-off");
		Check(!code.Contains("portfolioArm(") && !Regex.IsMatch(code, @"Math\.Min\(\s*q\s*,|maxContracts|MaxContracts"), "sizing: no portfolioArm, no position-size cap (#159 sizer only)");

		// Orders and GX (section 5).
		Check(code.Contains("m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, \"SW05LE\", EOrderAction.Buy));") && code.Contains("m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, \"SW05SE\", EOrderAction.SellShort));")
			&& Count(code, "OrderCreator.") == 2 && code.Contains("GxOrderPrefix = \"SW05\"; createGxOrders();"), "orders: SW05LE / SW05SE market next bar (UserSpecified), GX prefix SW05; the host creates no exit order");
		string gx = Between(code, "private void configureGx()", "private ExitMarket market(");
		foreach (string line in new[] { "GxConfig.InitialStop = EInitialStop.EntryProvided;", "GxConfig.TargetMode = ETargetMode.None;", "GxConfig.FinalTargetUnit = ETriggerUnit.Points;", "GxConfig.BreakEven = EBreakEven.Off;", "GxConfig.TrailMode = ETrailMode.None;",
			"GxConfig.SessionExit = ESessionExit.HoldOvernight;", "GxConfig.FlatByHHMM = -1;", "GxConfig.MaxHoldDays = HoldSessions;", "GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;", "GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;",
			"GxConfig.NewsExitMinutes = NewsExitMinutes;", "GxConfig.RollExit = ERollExit.FlattenBeforeSplice;" })
			Check(gx.Contains(line), "GX: " + line);
		Check(!code.Contains("ESessionExit.FlatBy"), "GX: HoldOvernight only (no ESessionExit.FlatBy, SandboxCompile flatBy / gx 137)");
		Check(code.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);") && code.Contains("mkt.FloorTicks = m_floorTicks;"), "GX market: Data1 bar minutes, the stored floor");
		Check(Regex.IsMatch(calc, @"GxMinutesToNews = minutesToNews\(\);\s*exitBar\(\);") && code.Contains("if (NewsExitMinutes <= 0) return double.NaN;") && code.Contains("return !double.IsNaN(m) && m > 0 && m < NewsExitMinutes + barMinutes(1);"), "news: GxMinutesToNews = minutesToNews() before exitBar; the NewsExitMinutes entry window");

		// Logging (section 9).
		foreach (string key in new[] { "warmup", "no-composite", "composite-crosses-roll", "no-decision-bar", "no-gap", "not-accepted", "avwap-wrong-side", "stop-beyond-entry", "roll-window", "news", "event-blackout", "side-off", "size-0", "attempt-used", "position-open", "unfilled", "entry-cutoff" })
			Check(code.Contains("\"" + key + "\""), "logging: the " + key + " skip key (section 9)");
		string cfg = Between(code, "private void logCfg()", "private double minutesToNews()");
		Check(cfg.Contains("floorTicks(") && cfg.Contains("roll(") && cfg.Contains("compositeSessions(") && cfg.Contains("gapAtr(") && cfg.Contains("holdSessions(") && cfg.Contains("exitMode(") && cfg.Contains("side("), "logging: CFG names floorTicks, roll, CompositeSessions, GapAtr, HoldSessions, ExitMode, Side");
		Check(code.Contains("\" SIGNAL side(\"") && code.Contains("\") time(\"") && code.Contains("\") hold(\"") && code.Contains("logSignal(ID, side,") && code.Contains("journalArm(name, entry, widened, double.NaN, ctx);"), "logging: SIGNAL side / time / entry / stop / hold / exitMode, logSignal and journalArm");
		Check(code.Contains("\" EXIT side(\"") && code.Contains("reason(") && code.Contains("\") sessionsHeld(\""), "logging: EXIT reason / px / R / mfe / mae / sessionsHeld");
		Check(Regex.IsMatch(code, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(code, @"\.ToString\(\s*@?""[hH]{2}:mm"), "logging: TimeSpan formats escape the colon with the invariant culture");
		Check(!code.Contains("File.") || code.Contains("File.AppendAllText"), "logging: through the base trace (per-line File.AppendAllText)");
	}
}
