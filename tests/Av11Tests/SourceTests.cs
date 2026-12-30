using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring the off-MC rules cannot run (the cost floor, StartCalc order, the input header,
// typed APIs, the context, the intra-bar order, the pending-stop lifecycle, the entry path and the GX wiring). Paths are relative to tests/Av11Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Av11.cs"));
		string code = Regex.Replace(src, @"//[^\n]*", "");

		// File layout: the pure rules outside #if !AV11_OFFMC, the strategy class inside it; class and file name kept (section 14 item 8).
		int iIf = code.IndexOf("#if !AV11_OFFMC", StringComparison.Ordinal), iRules = code.IndexOf("internal static class _Av11Rules", StringComparison.Ordinal), iAv = code.IndexOf("internal sealed class _Av11Avwap", StringComparison.Ordinal),
			iSet = code.IndexOf("internal sealed class _Av11Setup", StringComparison.Ordinal), iCls = code.IndexOf("public class _AV_11_BreakAvwapPullback : _VolumeProfileFuturesBase", StringComparison.Ordinal);
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iAv > 0 && iAv < iIf && iSet > 0 && iSet < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _Av11Rules / _Av11Avwap / _Av11Setup outside #if !AV11_OFFMC, _AV_11_BreakAvwapPullback inside it");
		Check(src.Contains("// Rules version: specs/strategies/16-av-11-breakout-bar-avwap-pullback.md Rev 1.2") && code.Contains("private const string RulesVersion = \"spec16-rev1.2\";"), "header and CFG name spec 16 Rev 1.2");
		Check(!src.Contains("Ported 2026-11-15. The ten sandbox files") && !src.Contains("class Cfg") && !code.Contains("Cfg."), "header: no stale port lines; the port's Cfg class is gone (section 12)");
		Check(code.Contains("public _AV_11_BreakAvwapPullback(object _ctx) : base(_ctx)") && code.Contains("[IOGMode(IOGMode.Disabled)]"), "class kept, IOG disabled");
		Check(code.Contains("protected override string PortfolioFamily { get { return \"AV\"; } }"), "M-PORT: PortfolioFamily = AV (section 6)");

		// optionalCostFloor: one call site (ensureFloor, guarded by m_floorResolved), resolved in StartCalc after the run reset -> one startup Warning.
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }"), "cost floor: optionalCostFloor(1) resolved once per run (one call site)");
		Check(!code.Contains("requireCostFloor(") && !code.Contains("costFloorTicks("), "cost floor: no hard requireCostFloor / costFloorTicks for a missing cost row");
		Check(Between(code, "private void resetRun()", "private void resetTrade()").Contains("m_floorResolved = false;"), "cost floor: m_floorResolved reset in resetRun");
		string start = Between(code, "protected override void StartCalc()", "private void resetRun()");
		int iNeeds = start.IndexOf("sizerNeeds(", StringComparison.Ordinal), iHtf = start.IndexOf("HtfStreams = new[] { 2 };", StringComparison.Ordinal), iPa = start.IndexOf("PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;", StringComparison.Ordinal);
		int iBase = start.IndexOf("base.StartCalc();", StringComparison.Ordinal), iReset = start.IndexOf("resetRun();", StringComparison.Ordinal), iFloor = start.IndexOf("ensureFloor();", StringComparison.Ordinal);
		Check(iNeeds >= 0 && start.Substring(start.IndexOf('{') + 1).TrimStart().StartsWith("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));", StringComparison.Ordinal), "StartCalc: sizerNeeds is the first statement");
		Check(iHtf > iNeeds && iPa > iNeeds && iBase > iHtf && iBase > iPa, "StartCalc: HtfStreams = Data2 and PRICEACTION on Data2 after sizerNeeds, before base.StartCalc");
		Check(Regex.IsMatch(start, @"DevelopingSource = EDevelopingSource\.Own; OwnProfileWindow = EOwnProfileWindow\.Rth;\s*/\*[\s\S]*?\*/\s*DvpConfig\.journalFits = DvpConfig\.journalRails = traceOn\(ETraceLevel\.Verbose\);\s*(/\*[\s\S]*?\*/)?\s*base\.StartCalc\(\);"), "StartCalc: Own RTH profiles re-applied and the DVP journals Verbose before base.StartCalc");
		Check(iReset > iBase && iFloor > iReset, "StartCalc: base.StartCalc, then resetRun, then ensureFloor (the startup Warning)");
		Check(start.Contains("m_invalid = true;") && start.Contains("trace(ETraceLevel.Error, ID + \" Error: invalid inputs, no trades this run: \"") && start.Contains("_Av11Rules.InputProblems("), "StartCalc: invalid inputs log an Error and stop trading");
		string create = Between(code, "protected override void Create()", "protected override void StartCalc()");
		Check(create.Contains("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;") && create.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;") && create.Contains("PriceActionConfig.dataStream = 2;"), "Create: Own RTH profiles (the composite), Table roll detection, Data2 pivots");
		Check(create.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"), "Create: the event calendar is enabled (I1: EventBlackout is false while EventConfig.enabled is false)");

		// Every [Input] has a header block with the seven fields and an explicit Range (no dash placeholder).
		var inputs = Regex.Matches(code, @"\[Input\]\s*public\s+[\w\.]+\s+(\w+)");
		Check(inputs.Count == 31, "inputs: " + inputs.Count + " [Input] properties (25 strategy + 6 sizer)");
		foreach (Match m in inputs)
		{
			string name = m.Groups[1].Value;
			var hm = Regex.Match(src, @"// Input: [^\n]*\b" + name + @"\b[^\n]*\n((?://[^\n]*\n){7})");
			bool ok = hm.Success;
			if (ok) foreach (string f in new[] { "// Purpose:", "// Default:", "// Units:", "// Range:", "// Effect:", "// Interactions:", "// Fixed or research-tuned:" }) ok &= hm.Groups[1].Value.Contains(f);
			if (ok) ok &= !Regex.IsMatch(hm.Groups[1].Value, @"// Range:\s*(—|-)?\s*\n") && !hm.Groups[1].Value.Contains("—");
			Check(ok, "input header: " + name + " has the 7-field // Input: block with an explicit Range");
		}
		foreach (string pair in new[] { "MinVScore", "AcceptCloses", "DeltaMinTicks", "DeltaAtr", "ZoneSigma", "StopSigma", "StopVahFrac", "TargetW" })
			Check(Regex.IsMatch(code, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Long\b") && Regex.IsMatch(code, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Short\b") && Regex.IsMatch(code, pair + @"Long = ([\d.]+); " + pair + @"Short = \1;"), "inputs: " + pair + "Long / " + pair + "Short pair with equal defaults (section 8.2)");
		Check(code.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && Regex.IsMatch(code, @"\[Input\]\s*public\s+ESide\s+Side\b") && !Regex.IsMatch(code, @"\bETradeSide\b") && !code.Contains("sideAllows("), "inputs: typed nested ESide (no ETradeSide / sideAllows, spec 16 Rev 1.1 B1)");
		Check(code.Contains("public enum EAv11Stop { AvwapSigma, VahMinusW }") && Regex.IsMatch(code, @"\[Input\]\s*public\s+EAv11Stop\s+StopMode\b"), "inputs: typed nested EAv11Stop StopMode");
		Check(code.Contains("Side = ESide.Both; StopMode = EAv11Stop.AvwapSigma; CompositeSessions = 3; BalanceOverlap = 0.6;") && code.Contains("MinVScoreLong = 1;") && code.Contains("AcceptClosesLong = 2;") && code.Contains("DeltaMinTicksLong = 2;")
			&& code.Contains("DeltaAtrLong = 0.10;") && code.Contains("ZoneSigmaLong = 0.25;") && code.Contains("StopSigmaLong = 1.0;") && code.Contains("StopVahFracLong = 0.25;") && code.Contains("TargetWLong = 1.0;")
			&& code.Contains("EntryValidUntilHHMM = 1430; WindowStartHHMM = 945; WindowEndHHMM = 1430;") && code.Contains("NewsExitMinutes = 0;") && code.Contains("NoEntryMinutesBeforeFlat = 25;"), "inputs: the locked defaults (section 8.1, section 14)");
		Check(code.Contains("SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;"), "inputs: the six #159 sizer inputs with the _PortSize defaults (RiskPct 0.01)");
		Check(!Regex.IsMatch(code, @"(Pct|Overlap|Frac\w*)\s*/\s*100\b") && !code.Contains("sandboxBook(") && !code.Contains("RestingEntry") && !code.Contains("m_resting") && !Regex.IsMatch(code, @"\bFlatBy\s*=") && !code.Contains("mustFlatten(") && !code.Contains("sendExits"), "port leftovers dropped: no sandboxBook / RestingEntry, local FlatBy, mustFlatten or sendExits; fractions 0..1 (no /100)");
		Check(!code.Contains("[Obsolete") && !Regex.IsMatch(code, @"Math\.Min\(\s*q\s*,|maxContracts|MaxContracts") && !code.Contains("portfolioArm("), "no [Obsolete], no position-size cap, no portfolioArm");

		// Typed MC APIs only, IOG disabled, C# 7.3, colon-escaped TimeSpan formats.
		Check(!Regex.IsMatch(code, @"Enum\.Parse|Enum\.TryParse|GetProperty\(|GetField\(|GetMethod\("), "typed MC APIs only (no Enum.Parse / reflection by name)");
		Check(code.Contains("pv.label == EPivotLabel.HL ? EAv11PivotLabel.HL : pv.label == EPivotLabel.LH ? EAv11PivotLabel.LH : EAv11PivotLabel.Other"), "typed EPivotLabel mapped to the rules' label");
		Check(!Regex.IsMatch(code, @"\$""|\bswitch\s*\{|\?\?=|\binit;|\bnew\(\)"), "C# 7.3: no interpolated strings, switch expressions, ??=, init or target-typed new");
		Check(Regex.IsMatch(code, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(code, @"\.ToString\(\s*""[hH]{2}:mm") && !Regex.IsMatch(code, @"\.ToString\(\s*@""hh:mm"), "TimeSpan formats escape the colon");

		// The context (section 4 step 1, I2).
		string nd = Between(code, "private void newDay(DateTime day)", "private bool newSignalBar()");
		Check(nd.Contains("comp = Composite(1, CompositeSessions);") && nd.Contains("crossesRoll = hasComp && comp.crossesRoll") && nd.Contains("balanced = IsBalanced(1, CompositeSessions, BalanceOverlap);") && nd.Contains("vs = ValueMigrationScore(1, CompositeSessions, 0.10, 20, false);")
			&& nd.Contains("_Av11Rules.Context(hasComp, crossesRoll, m_w, balanced, v, MinVScoreLong, MinVScoreShort, out m_ctxLong, out m_ctxShort)"), "context: Composite, the splice, IsBalanced and the V-score once per trading day");
		Check(nd.Contains("ID + \" CTX day(\"") && nd.Contains("balanced(\"") && nd.Contains("crossesRoll(\""), "context: the CTX line once per session");
		Check(nd.Contains("if (m_armed && GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();"), "new day: a flat GX arm is dropped");

		// Intra-bar order (section 4): detect once, read the 5-minute bar (GxInvalidate) before exitBar, then the fill check and pending / entry logic with the same flag.
		string calc = Between(code, "protected override void CalcBar()", "private void newDay(DateTime day)");
		int cFresh = calc.IndexOf("bool fresh = !m_invalid && IsExist(2) && newSignalBar();", StringComparison.Ordinal), cFive = calc.IndexOf("if (fresh) fiveMinuteBar(pos);", StringComparison.Ordinal),
			cNews = calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), cExit = calc.IndexOf("exitBar();", StringComparison.Ordinal), cFill = calc.IndexOf("if (m_armed && !GxArmed) { m_armed = false; m_restQty = 0; m_st.Cancel(); return; }", StringComparison.Ordinal),
			cPend = calc.IndexOf("if (m_st.Pending) { pendingBar(day, fresh); return; }", StringComparison.Ordinal), cTrig = calc.IndexOf("triggerBar(day);", StringComparison.Ordinal);
		Check(cFresh > 0 && cFive > cFresh && cNews > cFive && cExit > cNews && Regex.IsMatch(calc, @"GxMinutesToNews = minutesToNews\(\);\s*exitBar\(\);"), "intra-bar: new-bar flag, the 5-minute read, GxMinutesToNews, then exitBar");
		Check(cFill > cExit && cPend > cFill && cTrig > cPend && Count(calc, "newSignalBar()") == 1, "intra-bar: the fill check, then the pending stop / trigger with the same flag (one detection)");
		Check(calc.Contains("else if (GxInvalidate) GxInvalidate = false;") && calc.Contains("if (!IsExist(2)) { logMissingData(\"Data2\"); return; }"), "GxInvalidate cleared when flat; Data2 required (logMissingData)");
		string five = Between(code, "private void fiveMinuteBar(int pos)", "private void logStep(EAv11Step s)");
		Check(five.Contains("m_atr5 = atr5();") && five.Contains("m_dL = _Av11Rules.Delta(tick, m_atr5, DeltaMinTicksLong, DeltaAtrLong);") && five.Contains("m_dS = _Av11Rules.Delta(tick, m_atr5, DeltaMinTicksShort, DeltaAtrShort);"), "delta recomputed from ATR5 on each 5-minute close (PS-01:1339)");
		Check(five.IndexOf("GxInvalidate = true;", StringComparison.Ordinal) > 0 && five.IndexOf("GxInvalidate = true;", StringComparison.Ordinal) < five.IndexOf("m_st.Step(", StringComparison.Ordinal) && five.Contains("_Av11Rules.Failed(m_side, m_c5, m_vah, m_val, m_side > 0 ? m_dL : m_dS)"), "after the fill: the failed-break close sets GxInvalidate (no host exit order)");
		Check(five.Contains("Side != ESide.ShortOnly, Side != ESide.LongOnly") && five.Contains("m_st.End();") && five.Contains("logSkip(\"expired\""), "setup: Side passed as allowed sides (blocked break ignored), the window end ends a live setup (expired)");
		string atr = Between(code, "private double atr5()", "private void fiveMinuteBar(int pos)");
		Check(atr.Contains("HtfClosedIndex(2, 0)") && atr.Contains("i + 14") && atr.Contains("/ 14.0"), "ATR5: the 14 closed 5-minute true ranges (as averageTrueRange(BarsOfData(2), 14) on the closed bar)");
		string nsb = Between(code, "private bool newSignalBar()", "private double atr5()");
		Check(nsb.Contains("HtfClosedBar(2, 0, out t5, out o5, out h5, out l5, out c5, out v5);") && nsb.Contains("if (t5 == m_last5) return false;"), "5-minute bar: closed bars only (HtfClosedBar), once per bar");

		// The trigger and arm (section 4 steps 6, 8, 9).
		string trig = Between(code, "private void triggerBar(DateTime day)", "private static EAv11PivotLabel labelOf(");
		Check(trig.Contains("if (pa.LastBarTime == m_paSeen || pa.LastBarTime != m_last5) return;") && trig.Contains("pa.NewPivotLow ? pa.LastLow(0) : null") && trig.Contains("pa.NewPivotHigh ? pa.LastHigh(0) : null") && trig.Contains("_Av11Rules.PivotMatches(side, pv.isHigh, labelOf(pv))"), "trigger: the first layer-0 HL / LH PRICEACTION confirms on the last closed 5-minute bar");
		Check(trig.Contains("logSkip(\"warmup\"") && trig.Contains("logSkip(\"attempt-used\"") && trig.Contains("m_et5 > _Av11Rules.Hhmm(WindowEndHHMM)") && trig.Contains("_Av11Rules.Trigger(side, m_sigHigh, m_sigLow, tick)") && trig.Contains("m_st.Lock(trigger, structural, target, av, sg);") && trig.Contains("ID + \" SIGNAL side(\""), "trigger: warmup, attempt-used, the window end, the 1-tick trigger, the lock and the SIGNAL line");
		Check(trig.Contains("_Av11Rules.Stop(side, StopMode == EAv11Stop.VahMinusW, av, sg, side > 0 ? StopSigmaLong : StopSigmaShort, m_vah, m_val, m_w, side > 0 ? StopVahFracLong : StopVahFracShort)") && trig.Contains("_Av11Rules.Target(side, m_vah, m_val, m_w, side > 0 ? TargetWLong : TargetWShort)"), "trigger: StopMode selects the stop; target VAH + W x TargetW (Long / Short pairs)");
		string arm = Between(code, "private void armStop(DateTime day, int side)", "private void pendingBar(DateTime day, bool fresh)");
		int aSide = arm.IndexOf("if (sideOff(side))", StringComparison.Ordinal), aGate = arm.IndexOf("string g = gateKey(day);", StringComparison.Ordinal), aTgt = arm.IndexOf("_Av11Rules.TargetOk(side, target, trigger)", StringComparison.Ordinal), aWid = arm.IndexOf("_Av11Rules.Widen(side, trigger, structural, m_floorTicks * orderTick())", StringComparison.Ordinal),
			aProp = arm.IndexOf("int q = proposeSize(side, trigger, structural, widened);", StringComparison.Ordinal), aArm = arm.IndexOf("m_st.Arm();", StringComparison.Ordinal), aQ0 = arm.IndexOf("if (q < 1) { m_st.Cancel(); sizeZero(", StringComparison.Ordinal), aSend = arm.IndexOf("if (!sendStop(q)) return;", StringComparison.Ordinal);
		Check(aSide >= 0 && aGate > aSide && aTgt > aGate && aWid > aTgt && aProp > aWid && aArm > aProp && aQ0 > aArm && aSend > aQ0 && arm.Contains("logSkip(\"no-target\"") && arm.Contains("logSkip(\"side-off\""), "arm: side-off, gates, no-target, cost floor, proposeSize, the attempt used, size-0, then the first Send");
		Check(Regex.Matches(arm, @"signal\(side, trigger, [^;]*false\);").Count >= 4 && code.Contains("logSignal(ID, side, price, double.IsNaN(stop) ? price : stop, ctx, taken);") && code.Contains("journalArm(name, entry, widened, m_st.Target, ctx);"), "arm: every armed trigger is a logSignal event, traded or skipped, and journalArm on the arm");

		// Pending lifecycle (section 5).
		string pend = Between(code, "private void pendingBar(DateTime day, bool fresh)", "private bool sendStop(int q)");
		int pFail = pend.IndexOf("cancelPending(\"setup-failed\"", StringComparison.Ordinal), pExp = pend.IndexOf("cancelPending(\"expired\"", StringComparison.Ordinal), pGate = pend.IndexOf("string g = gateKey(day);", StringComparison.Ordinal),
			pProp = pend.IndexOf("int q = proposeSize(side, m_st.Trigger, m_st.Stop, m_pWidened);", StringComparison.Ordinal), pQ0 = pend.IndexOf("cancelPending(\"size-0\"", StringComparison.Ordinal), pSend = pend.IndexOf("sendStop(q);", StringComparison.Ordinal);
		Check(pend.Contains("if (fresh)") && pFail > 0 && pExp > pFail && pGate > pExp && pProp > pGate && pQ0 > pProp && pSend > pQ0 && pend.Contains("_Av11Rules.Expired(m_et5, EntryValidUntilHHMM)"), "pending: on a new 5-minute close setup-failed then expiry; then gates, proposeSize, size-0, resend");
		string send = Between(code, "private bool sendStop(int q)", "private void cancelPending(string key, string detail)");
		Check(send.Contains("if (q != m_restQty || !GxArmed)") && send.Contains("double gxStop = exitPlan(side > 0, trigger, m_st.Stop, q, market(m_st.Stop), name);") && send.Contains("m_pWidened = gxStop; m_restQty = q;")
			&& send.Contains("(entryOpen() ? m_leStp : null)?.Send(trigger, q);") && send.Contains("(entryOpen() ? m_seStp : null)?.Send(trigger, q);") && send.IndexOf("exitPlan(", StringComparison.Ordinal) < send.IndexOf("?.Send(trigger, q);", StringComparison.Ordinal), "pending: exitPlan in the same CalcBar as the first Send and again when q != m_restQty || !GxArmed (R1); both stops through entryOpen()");
		string cancel = Between(code, "private void cancelPending(string key, string detail)", "private void configureGx(");
		Check(cancel.Contains("m_st.Cancel();") && cancel.Contains("if (GxArmed) exitDisarm();") && cancel.Contains("logSkip(key, detail);"), "pending: a cancel disarms GX and logs the reason, the attempt stays used");

		// Orders and GX (section 5).
		Check(code.Contains("\"AV11LE\", EOrderAction.Buy") && code.Contains("\"AV11SE\", EOrderAction.SellShort") && Count(code, "OrderCreator.") == 2 && Count(code, "OrderCreator.Stop(") == 2 && !Regex.IsMatch(code, @"EOrderAction\.(Sell|BuyToCover)\b") && code.Contains("GxOrderPrefix = \"AV11\"; createGxOrders();") && Count(code, "Contracts.UserSpecified") == 2
			&& !Regex.IsMatch(code, @"""AV11(LX|SX|LS|SS|LT|ST)"""), "orders: AV11LE / AV11SE stops (UserSpecified) only; exits are GX's (AV11LS / LT / LX), no host exit orders");
		Check(code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }") && !Regex.IsMatch(code, @"(?<![\w.?])m_(le|se)Stp\.Send\("), "orders: every entry Send goes through entryOpen()");
		string gx = Between(code, "private void configureGx(", "private ExitMarket market(");
		Check(gx.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && gx.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && gx.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && gx.Contains("GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);")
			&& gx.Contains("GxConfig.BreakEven = EBreakEven.Off;") && gx.Contains("GxConfig.TrailMode = ETrailMode.None;") && gx.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && gx.Contains("GxConfig.FlatByHHMM = -1;")
			&& gx.Contains("GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;") && gx.Contains("GxConfig.MaxHoldDays = 0;") && gx.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;"), "GX: EntryProvided, SingleTarget, Points = |target - planned entry|, no BE / trail, flat by -1 (15:55 ET), time stops 0, news exit");
		Check(code.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);") && code.Contains("mkt.SignalLow = m_sigLow; mkt.SignalHigh = m_sigHigh;"), "GX market: Data1 bar minutes, the confirming 5-minute bar");
		Check(Regex.IsMatch(code, @"GxMinutesToNews = minutesToNews\(\);\s*exitBar\(\);") && code.Contains("if (NewsExitMinutes <= 0) return double.NaN;") && code.Contains("return !double.IsNaN(m) && m > 0 && m < NewsExitMinutes + barMinutes(1);"), "news: GxMinutesToNews = minutesToNews() before exitBar; newsWindow() as PS-25:1069-1074");
		Check(code.Contains("return IsRollWindow(day) || rollOn(1);") && code.Contains("if (rollDay(day)) return \"roll-window\";") && code.Contains("if (EventBlackout) return \"event-blackout\";") && code.Contains("if (newsWindow()) return \"news\";") && code.Contains("if (!entryOpen()) return \"cutoff\";"), "gates: roll window, blackout, news window, cut-off");
		Check(code.Contains("r = _Av11Rules.ExitLabel(r);") && code.Contains("ID + \" EXIT side(\"") && code.Contains("reason(\"") && code.Contains("mfe(\"") && code.Contains("mae(\""), "EXIT line with reason (INVALIDATE -> FAILED-BREAK), R, mfe, mae");
		foreach (string key in new[] { "no-composite", "composite-crosses-roll", "not-balanced", "v-score", "setup-failed", "no-target", "expired", "roll-window", "news", "event-blackout", "cutoff", "side-off", "size-0", "attempt-used", "warmup" })
			Check(code.Contains("\"" + key + "\""), "skip key " + key + " (section 9)");
		Check(code.Contains("ID + \" CFG v(\"") && code.Contains("floorTicks(\" + m_floorTicks") && code.Contains("roll(\" + RollDetection") && code.Contains("stopMode(\" + StopMode") && code.Contains("side(\" + Side")
			&& code.Contains("ID + \" ANCHOR side(\"") && code.Contains("ID + \" ACCEPT side(\"") && code.Contains("ID + \" TOUCH side(\""), "logging: CFG (floorTicks, roll, StopMode, Side), ANCHOR, ACCEPT, TOUCH");
		Check(!code.Contains("File.") || code.Contains("trace("), "logging: through the base trace (per-line append)");
	}
}
