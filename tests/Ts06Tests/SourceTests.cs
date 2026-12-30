using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring the off-MC rules cannot run (the cost floor, StartCalc order, the input header,
// typed APIs, the ETH VWAP and opening filters, the intra-bar order, the pending-stop lifecycle, the entry path and the GX wiring). Paths are relative to tests/Ts06Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Ts06.cs")).Replace("\r\n", "\n");
		string code = Regex.Replace(src, @"//[^\n]*", "");

		// File layout (section 10): the pure rules outside #if !TS06_OFFMC, the strategy class inside it; class and file name kept (section 14 item 8).
		int iIf = code.IndexOf("#if !TS06_OFFMC", StringComparison.Ordinal), iRules = code.IndexOf("internal static class _Ts06Rules", StringComparison.Ordinal), iVw = code.IndexOf("internal sealed class _Ts06EthVwap", StringComparison.Ordinal),
			iDay = code.IndexOf("internal sealed class _Ts06Day", StringComparison.Ordinal), iCls = code.IndexOf("public class _TS_06_OvernightInventoryCorrection : _VolumeProfileFuturesBase", StringComparison.Ordinal);
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iVw > 0 && iVw < iIf && iDay > 0 && iDay < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _Ts06Rules / _Ts06EthVwap / _Ts06Day outside #if !TS06_OFFMC, _TS_06_OvernightInventoryCorrection inside it");
		Check(src.Contains("// Rules version: specs/strategies/17-ts-06-overnight-inventory-correction.md Rev 1.3") && code.Contains("private const string RulesVersion = \"spec17-rev1.3\";"), "header and CFG name spec 17 Rev 1.3");
		Check(code.Contains("public _TS_06_OvernightInventoryCorrection(object _ctx) : base(_ctx)") && code.Contains("[IOGMode(IOGMode.Disabled)]"), "class kept, IOG disabled");
		Check(code.Contains("protected override string PortfolioFamily { get { return \"TS\"; } }"), "M-PORT: PortfolioFamily = TS (section 6)");
		Check(!Regex.IsMatch(code, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bentryGateNeeds\(|\bsandboxBook\(|\bRestingEntry\b|\bm_resting\b|\bm_onHigh\b|\bm_timeStop\b|\bApplyPreset\("),
			"rebuild: the port's Gate, ExitMode, hostGate / entryCutoff, sandboxBook / RestingEntry, host m_onHigh and 40-minute time stop are gone (section 12)");
		Check(!Regex.IsMatch(code, @"\[Obsolete") && !Regex.IsMatch(code, @"Enum\.Parse|GetProperty\(|GetMethod\(|GetField\(|InvokeMember") && !Regex.IsMatch(code, @"\$"""), "typed APIs only: no [Obsolete], no Enum.Parse / reflection by name, no interpolated strings (C# 7.3)");
		Check(Regex.IsMatch(code, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(code, @"\.ToString\(\s*""[hH]{2}:mm") && Count(code, "ToString(@\"hh\\:mm\")") == 0, "logging: every TimeSpan hh:mm format escapes the colon with the invariant culture");

		// Cost floor (Ettienne 2026-12-20): optionalCostFloor(1) resolved once per run, in StartCalc after the run reset -> one startup Warning.
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }"), "cost floor: optionalCostFloor(1) resolved once per run (one call site)");
		Check(!code.Contains("requireCostFloor(") && !code.Contains("costFloorTicks("), "cost floor: no hard requireCostFloor / costFloorTicks for a missing cost row");
		Check(Between(code, "private void resetRun()", "private void resetTrade()").Contains("m_floorResolved = false;"), "cost floor: m_floorResolved reset in resetRun");
		string start = Between(code, "protected override void StartCalc()", "private void resetRun()");
		int iNeeds = start.IndexOf("sizerNeeds(", StringComparison.Ordinal), iDaily = start.IndexOf("NeedsDaily = true; DailyConfig.atrRestartOnRoll = false;", StringComparison.Ordinal), iLen = start.IndexOf("DailyConfig.atrLength = 20;", StringComparison.Ordinal);
		int iBase = start.IndexOf("base.StartCalc();", StringComparison.Ordinal), iReset = start.IndexOf("resetRun();", StringComparison.Ordinal), iFloor = start.IndexOf("ensureFloor();", StringComparison.Ordinal);
		Check(iNeeds >= 0 && start.Substring(start.IndexOf('{') + 1).TrimStart().StartsWith("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));", StringComparison.Ordinal), "StartCalc: sizerNeeds is the first statement");
		Check(iDaily > iNeeds && iLen > iDaily && iBase > iLen, "StartCalc: M-DAILY on (ATR20d, atrLength 20, atrRestartOnRoll false) before base.StartCalc (section 3)");
		Check(start.Contains("if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;"), "StartCalc: roll detection Off on a non-futures symbol");
		Check(Regex.IsMatch(start, @"DevelopingSource = EDevelopingSource\.Own; OwnProfileWindow = EOwnProfileWindow\.Rth;\s*/\*[\s\S]*?\*/\s*DvpConfig\.journalFits = DvpConfig\.journalRails = traceOn\(ETraceLevel\.Verbose\);\s*(/\*[\s\S]*?\*/)?\s*base\.StartCalc\(\);"), "StartCalc: Own RTH profiles re-applied and the DVP journals Verbose before base.StartCalc");
		Check(iReset > iBase && iFloor > iReset, "StartCalc: base.StartCalc, then resetRun, then ensureFloor (the startup Warning)");
		Check(start.Contains("m_invalid = true;") && start.Contains("trace(ETraceLevel.Error, ID + \" Error: invalid inputs, no trades this run: \"") && start.Contains("_Ts06Rules.InputProblems("), "StartCalc: invalid inputs log an Error and stop trading");
		Check(!start.Contains("HtfStreams"), "StartCalc: no HtfStreams registration (a missing Data2 must reach the logMissingData guard, not throw in StartCalc)");
		string create = Between(code, "protected override void Create()", "protected override void StartCalc()");
		Check(create.Contains("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;") && create.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;"), "Create: Own RTH profiles (PriorRthProfile), Table roll detection from the profile");
		Check(create.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"), "Create: the event calendar is enabled (I1: EventBlackout is false while EventConfig.enabled is false)");
		Check(create.Contains("GxOrderPrefix = \"TS06\"; createGxOrders();") && create.Contains("OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, \"TS06LE\", EOrderAction.Buy))") && create.Contains("OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, \"TS06SE\", EOrderAction.SellShort))")
			&& Count(code, "OrderCreator.") == 2, "Create: GX orders with prefix TS06 and only the two stop entries TS06LE / TS06SE (Contracts.UserSpecified); no host exit orders");

		// Inputs: every [Input] has a header block with the seven fields and an explicit Range (no dash placeholder).
		var inputs = Regex.Matches(code, @"\[Input\]\s*public\s+[\w\.]+\s+(\w+)");
		Check(inputs.Count == 17, "inputs: " + inputs.Count + " [Input] properties (11 strategy + 6 sizer)");
		foreach (Match m in inputs)
		{
			string name = m.Groups[1].Value;
			var hm = Regex.Match(src, @"// Input: [^\n]*\b" + name + @"\b[^\n]*\n((?://[^\n]*\n){7})");
			bool ok = hm.Success;
			if (ok) foreach (string f in new[] { "// Purpose:", "// Default:", "// Units:", "// Range:", "// Effect:", "// Interactions:", "// Fixed or research-tuned:" }) ok &= hm.Groups[1].Value.Contains(f);
			if (ok) ok = !Regex.IsMatch(hm.Groups[1].Value, @"// Range:\s*(—|-|Not applicable)?\s*\n");
			Check(ok, "header section 17: " + name + " has Purpose / Default / Units / Range / Effect / Interactions / Fixed or research-tuned with an explicit Range");
		}
		Check(!Regex.IsMatch(src, @"// Range: [^\n]*—"), "header section 17: no em-dash Range placeholder");
		Check(code.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && code.Contains("public enum ETs06Stop { OvernightExtreme, Atr5 }") && Regex.IsMatch(code, @"\[Input\] public ESide Side \{ get; set; \}") && Regex.IsMatch(code, @"\[Input\] public ETs06Stop StopMode \{ get; set; \}"),
			"inputs: typed nested ESide / ETs06Stop (section 8.1)");
		Check(code.Contains("Side = ESide.Both; StopMode = ETs06Stop.OvernightExtreme;") && code.Contains("InventoryAtrLong = 0.3; InventoryAtrShort = 0.3;") && code.Contains("StopAtrLong = 0.5; StopAtrShort = 0.5;")
			&& code.Contains("EntryStartHHMM = 935; EntryEndHHMM = 945; TimeStopHHMM = 1015;") && code.Contains("NewsExitMinutes = 0;") && code.Contains("NoEntryMinutesBeforeFlat = 25;"), "inputs: the locked defaults (section 8.1 / 14)");
		Check(code.Contains("SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;"),
			"inputs: the #159 shared sizer defaults (RiskPct 0.01, AdvDataStream 0 = not set; no extra position caps)");
		Check(!Regex.IsMatch(code, @"MaxContracts|MaxQty|MaxPosition|Math\.Min\(\s*q\s*,"), "sizing: no arbitrary position-size cap beyond the three-cap sizer");

		// Intra-bar order (section 4): VWAP / open first, then (2) GxInvalidate, (3) exitBar, then the Data2 guard after exitBar and the entry logic.
		string calc = Between(code, "protected override void CalcBar()", "private void newDay()");
		int cRoll = calc.IndexOf("if (m_day.Roll(day)) newDay();", StringComparison.Ordinal), cAcc = calc.IndexOf("accumulate(et, day);", StringComparison.Ordinal), cOpen = calc.IndexOf("openDay(day);", StringComparison.Ordinal),
			cAtr = calc.IndexOf("m_atr5 = atr5();", StringComparison.Ordinal), cFill = calc.IndexOf("onFill(pos);", StringComparison.Ordinal), cInv = calc.IndexOf("GxInvalidate = true;", StringComparison.Ordinal),
			cClr = calc.IndexOf("else if (GxInvalidate) GxInvalidate = false;", StringComparison.Ordinal), cNews = calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), cExit = calc.IndexOf("exitBar();", StringComparison.Ordinal),
			cPosRet = calc.IndexOf("if (pos != 0) { afterExitBar(); return; }", StringComparison.Ordinal), cArmed = calc.IndexOf("if (m_armed && !GxArmed) { m_armed = false; m_restQty = 0; m_day.Cancel(); return; }", StringComparison.Ordinal),
			cD2 = calc.IndexOf("if (!IsExist(2)) { logMissingData(\"Data2\"); return; }", StringComparison.Ordinal), cPend = calc.IndexOf("if (m_day.Pending) { pendingBar(day, closeEt); return; }", StringComparison.Ordinal), cSig = calc.IndexOf("signalBar(day, closeEt);", StringComparison.Ordinal);
		Check(calc.Contains("if (Bars.Status != EBarState.Close) return;") && cRoll > 0 && cAcc > cRoll && cOpen > cAcc && cFill > cOpen, "CalcBar: closed bars only; day roll, the ETH VWAP and the opening filters run before any position return");
		Check(cAtr > 0 && cAtr < cInv && calc.Contains("if (StopMode == ETs06Stop.Atr5 && IsExist(2)) m_atr5 = atr5();"), "CalcBar step (1): ATR5 read for StopMode Atr5 before the time stop");
		Check(cInv > cFill && calc.Contains("_Ts06Rules.TimeStopDue(closeEt, TimeStopHHMM)") && cNews > cInv && cExit > cNews && cClr > cInv && cClr < cExit, "CalcBar steps (2)-(3): GxInvalidate at or after TimeStopHHMM in position, cleared whenever flat, GxMinutesToNews, then exitBar (time stop never one bar late)");
		Check(cPosRet > cExit && cArmed > cPosRet && cD2 > cArmed && cPend > cD2 && cSig > cPend && Count(calc, "logMissingData(") == 1, "CalcBar step (4): fill check (armed && !GxArmed), the Data2 guard after exitBar (Rev 1.2 R2), the pending stop, then the signal");
		Check(!code.Contains("GxConfig.FlatByHHMM = 1015") && code.Contains("GxConfig.FlatByHHMM = -1;") && code.Contains("GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;"), "time stop: 10:15 via GxInvalidate only; FlatByHHMM -1, TimeStopMinutes 0 (locked item 7)");

		// ETH VWAP (section 3) and the opening filters (section 4 step 2 / 5a).
		string acc = Between(code, "private void accumulate(DateTime et, DateTime day)", "private void openDay(DateTime day)");
		Check(acc.Contains("if (m_day.Vwap.Frozen) return;") && acc.Contains("_Ts06Rules.EthBar(IsRthValueBarEt(et), et.Date == day.Date, et.TimeOfDay, m_rthStart)") && acc.Contains("m_day.Vwap.Add(Bars.High[0], Bars.Low[0], Bars.Close[0], Bars.Volume[0]);"),
			"ETH VWAP: Data1 typical price x max(1, volume) on the ETH bars (09:30 included, as Session.ethHigh / ethLow), stopped once frozen");
		Check(calc.Contains("if (!m_day.Opened && IsRthValueBarEt(et) && Session != null && Session.rthOpen > 0) openDay(day);"), "open: the filters run once at the first RTH value bar (Session.rthOpen known), freezing V");
		string open = Between(code, "private void openDay(DateTime day)", "private void signalBar(DateTime day, TimeSpan closeEt)");
		Check(open.Contains("Session.rthOpen") && open.Contains("Session.ethHigh") && open.Contains("Session.ethLow") && open.Contains("PriorRthProfile()") && open.Contains("DailyContext.Atr20d"), "open: Session.rthOpen / ethHigh / ethLow (locked item 6), PriorRthProfile, DailyContext.Atr20d");
		Check(open.Contains("bool crosses = prior != null && (prior.crossesRoll || profileCrossesRoll(prior));"), "open: the prior profile splice test asks profileCrossesRoll (PriorRthProfile does not stamp crossesRoll)");
		Check(open.Contains("_Ts06Rules.Context(prior != null, crosses, atr, v, open,") && open.Contains("InventoryAtrLong, InventoryAtrShort, out side)"), "open: the pure context with the Long / Short inventory pair");
		Check(open.Contains("trace(ETraceLevel.Info, ID + \" OPEN day(\"") && open.Contains(") ethVwap(") && open.Contains(") rthOpen(") && open.Contains(") onHigh(") && open.Contains(") onLow(") && open.Contains(") priorVal(") && open.Contains(") priorVah(") && open.Contains(") atr20d("),
			"logging: TS-06 OPEN day() ethVwap() rthOpen() onHigh() onLow() priorVal() priorVah() atr20d() once per session (section 9)");
		foreach (string k in new[] { "warmup", "prior-crosses-roll", "open-outside-value" })
			Check(open.Contains("key == \"" + k + "\""), "open: skip " + k + " logged with its values");
		Check(open.Contains("logSkip(\"side-off\"") && open.Contains("logSkip(\"roll-window\""), "open: side-off and roll-window logged once at the open");

		// Signal and arm (section 4 steps 3-7, section 5).
		string sig = Between(code, "private void signalBar(DateTime day, TimeSpan closeEt)", "private void armStop(DateTime day, int side, string bar)");
		Check(sig.Contains("_Ts06Rules.InWindow(closeEt, EntryStartHHMM, EntryEndHHMM)") && sig.Contains("_Ts06Rules.Signal(side, Bars.High[0], Bars.High[1], Bars.Low[0], Bars.Low[1])") && sig.Contains("logSkip(\"attempt-used\""), "signal: window, the 1-minute lower high / higher low on Data1, attempt-used after the day's attempt");
		Check(sig.Contains("_Ts06Rules.Trigger(side, m_sigHigh, m_sigLow, tick)") && sig.Contains("_Ts06Rules.Stop(side, atrMode, trigger, m_day.OnHigh, m_day.OnLow, m_atr5, side > 0 ? StopAtrLong : StopAtrShort)") && sig.Contains("double target = roundPx(EPriceRole.Target, side > 0, m_day.V);"),
			"signal: trigger 1 tick beyond the signal bar, stop per StopMode, target the frozen V");
		Check(sig.Contains("ID + \" SIGNAL side(\"") && sig.Contains(") barTime(") && sig.Contains(") trigger(") && sig.Contains(") stop(") && sig.Contains(") target("), "logging: TS-06 SIGNAL side() barTime() trigger() stop() target()");
		string arm = Between(code, "private void armStop(DateTime day, int side, string bar)", "private void pendingBar(DateTime day, TimeSpan closeEt)");
		int aSide = arm.IndexOf("if (sideOff(side))", StringComparison.Ordinal), aGate = arm.IndexOf("string g = gateKey(day);", StringComparison.Ordinal), aTgt = arm.IndexOf("_Ts06Rules.TargetOk(side, target, trigger)", StringComparison.Ordinal),
			aBad = arm.IndexOf("_Ts06Rules.BadStop(side, atrMode, trigger, structural)", StringComparison.Ordinal), aWarm = arm.IndexOf("if (atrMode && !(m_atr5 > 0))", StringComparison.Ordinal), aWid = arm.IndexOf("_Ts06Rules.Widen(side, trigger, structural, m_floorTicks * orderTick())", StringComparison.Ordinal),
			aProp = arm.IndexOf("int q = proposeSize(side, trigger, structural, widened);", StringComparison.Ordinal), aArm = arm.IndexOf("m_day.Arm();", StringComparison.Ordinal), aQ0 = arm.IndexOf("if (q < 1) { m_day.Cancel(); sizeZero(", StringComparison.Ordinal), aSend = arm.IndexOf("if (!sendStop(q)) return;", StringComparison.Ordinal);
		Check(aSide >= 0 && aGate > aSide && aTgt > aGate && aBad > aTgt && aWarm > aBad && aWid > aWarm && aProp > aWid && aArm > aProp && aQ0 > aArm && aSend > aQ0, "arm: side-off, gates, target-passed, bad-stop, ATR5 warm-up, cost floor, proposeSize, the attempt used, size-0, then the first Send");
		Check(arm.Contains("logSkip(\"target-passed\"") && arm.Contains("logSkip(\"bad-stop\"") && arm.Contains("logSkip(\"side-off\"") && arm.Contains("logSkip(\"warmup\"") && arm.Contains("m_day.Spend();"), "arm: target-passed / bad-stop / side-off / warmup skips use the day (first signal locks the trigger)");
		Check(Regex.Matches(arm, @"signal\(side, trigger, [^;]*false\);").Count >= 6 && code.Contains("logSignal(ID, side, price, double.IsNaN(stop) ? price : stop, ctx, taken);") && code.Contains("journalArm(name, entry, widened, m_day.Target, ctx);"), "arm: every locked signal is a logSignal event, traded or skipped, and journalArm on the arm");
		Check(code.Contains("risk$/ct(") && code.Contains("see the SIZE line for the binding cap"), "size-0 skips name the risk$ per contract and point at the binding cap");

		// Pending lifecycle (section 5).
		string pend = Between(code, "private void pendingBar(DateTime day, TimeSpan closeEt)", "private bool sendStop(int q)");
		int pExp = pend.IndexOf("cancelPending(\"expired\"", StringComparison.Ordinal), pSide = pend.IndexOf("cancelPending(\"side-off\"", StringComparison.Ordinal), pGate = pend.IndexOf("string g = gateKey(day);", StringComparison.Ordinal),
			pProp = pend.IndexOf("int q = proposeSize(side, m_day.Trigger, m_day.Stop, m_pWidened);", StringComparison.Ordinal), pQ0 = pend.IndexOf("cancelPending(\"size-0\"", StringComparison.Ordinal), pSend = pend.IndexOf("sendStop(q);", StringComparison.Ordinal);
		Check(pExp >= 0 && pend.Contains("_Ts06Rules.Expired(closeEt, EntryEndHHMM)") && pSide > pExp && pGate > pSide && pProp > pGate && pQ0 > pProp && pSend > pQ0, "pending: expired after EntryEndHHMM, side-off, gates, proposeSize every pending bar, size-0, then the resend");
		string send = Between(code, "private bool sendStop(int q)", "private void cancelPending(string key, string detail)");
		Check(send.Contains("if (q != m_restQty || !GxArmed)") && send.Contains("double gxStop = exitPlan(side > 0, trigger, m_day.Stop, q, market(m_day.Stop), name);") && send.Contains("(entryOpen() ? m_leStp : null)?.Send(trigger, q);") && send.Contains("(entryOpen() ? m_seStp : null)?.Send(trigger, q);")
			&& send.IndexOf("exitPlan(", StringComparison.Ordinal) < send.IndexOf("?.Send(", StringComparison.Ordinal), "sendStop: exitPlan in the same CalcBar before the first Send and again when q != m_restQty || !GxArmed (PS-01:1075), sends through entryOpen()");
		Check(Between(code, "private void cancelPending(string key, string detail)", "private bool rollDay(DateTime day)").Contains("if (GxArmed) exitDisarm();"), "cancelPending: exitDisarm when GxArmed, then the skip line");
		Check(code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }") && Count(code, ".Send(") == 2, "entry cut-off: own-entry entryOpen() pattern; the only Sends are the two stop entries");

		// Gates (section 4 step 6 / section 7).
		string gate = Between(code, "private string gateKey(DateTime day)", "private string gateDetail(string key, DateTime day)");
		int gRoll = gate.IndexOf("return \"roll-window\";", StringComparison.Ordinal), gEv = gate.IndexOf("return \"event-blackout\";", StringComparison.Ordinal), gNews = gate.IndexOf("return \"news\";", StringComparison.Ordinal), gCut = gate.IndexOf("return \"cutoff\";", StringComparison.Ordinal);
		Check(gRoll >= 0 && gEv > gRoll && gNews > gEv && gCut > gNews && code.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }"), "gates: roll window (IsRollWindow(day) || rollOn(1)), EventBlackout, news window, cut-off");
		Check(code.Contains("if (NewsExitMinutes <= 0) return false;") && code.Contains("return !double.IsNaN(m) && m > 0 && m < NewsExitMinutes + barMinutes(1);"), "news: newsWindow() as PS-25:1069-1074");
		Check(code.Contains("if (NewsExitMinutes <= 0) return double.NaN;") && code.Contains("e.MinutesTo(EEventTier.T1)"), "news: minutesToNews() reads the tier-1 calendar (NaN when off)");

		// ATR5 (section 3) and GX (section 5).
		string atr = Between(code, "private double atr5()", "private void configureGx(");
		Check(atr.Contains("int i = HtfClosedIndex(2, 0);") && atr.Contains("if (i == 0) return averageTrueRange(BarsOfData(2), 14);") && atr.Contains("_Ts06Rules.TrueRange(b.High[k], b.Low[k], b.Close[k + 1])") && !code.Contains("averageTrueRange(Bars, 14)"),
			"ATR5 = averageTrueRange(BarsOfData(2), 14) on the closed 5-minute Data2 bars (not the 1-minute ATR)");
		string cfg = Between(code, "private void configureGx(double plannedEntry, double target)", "private ExitMarket market(double structural)");
		foreach (string s in new[] { "GxConfig.InitialStop = EInitialStop.EntryProvided;", "GxConfig.TargetMode = ETargetMode.SingleTarget;", "GxConfig.FinalTargetUnit = ETriggerUnit.Points;", "GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);",
			"GxConfig.BreakEven = EBreakEven.Off;", "GxConfig.TrailMode = ETrailMode.None;", "GxConfig.SessionExit = ESessionExit.FlatBy;", "GxConfig.FlatByHHMM = -1;", "GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;", "GxConfig.MaxHoldDays = 0;", "GxConfig.NewsExitMinutes = NewsExitMinutes;" })
			Check(cfg.Contains(s), "GX configuration: " + s);
		Check(code.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);") && code.Contains("mkt.FloorTicks = m_floorTicks;"), "GX market: Data1 bar minutes, the cost floor");

		// Exit logging (section 9).
		string flat = Between(code, "private void onFlat(TimeSpan closeEt)", "private double lastExitPrice()");
		Check(flat.Contains("r = _Ts06Rules.ExitLabel(r, closeEt, TimeStopHHMM);") && flat.Contains("ID + \" EXIT side(\"") && flat.Contains(") reason(") && flat.Contains(") px(") && flat.Contains(") R(") && flat.Contains(") mfe(") && flat.Contains(") mae(") && flat.Contains("GxInvalidate = false;"),
			"logging: TS-06 EXIT reason() px() R() mfe() mae(), INVALIDATE at or after TimeStopHHMM labelled TIME");
		string cfgLine = Between(code, "private void logCfg()", "private double minutesToNews()");
		Check(cfgLine.Contains("ID + \" CFG v(\"") && cfgLine.Contains(") floorTicks(") && cfgLine.Contains(") roll(") && cfgLine.Contains(") stopMode(") && cfgLine.Contains(" side(") && cfgLine.Contains("longSide(unconfirmed)"), "logging: TS-06 CFG with floorTicks, roll, StopMode, Side and the long-side-unconfirmed flag");
		Check(code.Contains("File.AppendAllText") == false, "logging: per-line append goes through the base trace (no private file writer)");
	}
}
