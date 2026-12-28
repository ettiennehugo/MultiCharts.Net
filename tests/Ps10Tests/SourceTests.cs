using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring the off-MC rules cannot run (the cost floor, Create / StartCalc order, the developing
// Own RTH profile, PRICEACTION on Data2, ATR5 from closed Data2 bars, the input header, typed APIs, the intra-bar order, the IB POC, the confirming bar,
// the pending-stop lifecycle, the entry path, the GX and EX-05 wiring, the logging). Paths are relative to tests/Ps10Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Ps10.cs")).Replace("\r\n", "\n");
		string code = Regex.Replace(src, @"//[^\n]*", "");

		// Layout (section 10) and identity (section 14 item 8).
		int iIf = code.IndexOf("#if !PS10_OFFMC", StringComparison.Ordinal), iRules = code.IndexOf("internal static class _Ps10Rules", StringComparison.Ordinal),
			iDay = code.IndexOf("internal sealed class _Ps10Day", StringComparison.Ordinal), iCls = code.IndexOf("public class _PS_10_DevelopingPOCMigration : _VolumeProfileFuturesBase", StringComparison.Ordinal);
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iDay > 0 && iDay < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _Ps10Rules / _Ps10Day outside #if !PS10_OFFMC, _PS_10_DevelopingPOCMigration inside it");
		Check(src.Contains("// Rules version: specs/strategies/27-ps-10-developing-poc-migration-join.md Rev 1.2") && code.Contains("private const string RulesVersion = \"spec27-rev1.2\";"), "header and CFG name spec 27 Rev 1.2");
		Check(code.Contains("public _PS_10_DevelopingPOCMigration(object _ctx) : base(_ctx)") && code.Contains("[IOGMode(IOGMode.Disabled)]"), "class kept, IOG disabled");
		Check(code.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "M-PORT: PortfolioFamily = PS (section 6)");
		Check(!Regex.IsMatch(code, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bentryGateNeeds\(|\bsandboxBook\(|\bRestingEntry\b|\bm_resting\b|\bhonorExit\(|\blbBar\(|\brequireRing\(|\bRangeProfileAfter\(|RangeProfiles\.enabled|\brollSkip\(|\baverageTrueRange\(|\bIsRth\(\)"),
			"rebuild: the port's Gate, ExitMode EGxPreset, honorExit, hostGate / entryCutoff, sandboxBook / RestingEntry, RangeProfiles, the Data1 ring, the 1-minute ATR and IsRth() are gone (section 12)");
		Check(!code.Contains("[Obsolete") && !Regex.IsMatch(code, @"\bESandbox\w*|\bScaleQty\b"), "clean API: no [Obsolete] members, no sandbox-era sizing enums");
		Check(!Regex.IsMatch(code, @"Enum\.Parse|Enum\.TryParse|GetProperty\(|GetField\(|GetMethod\(|InvokeMember\("), "typed MultiCharts APIs only: no Enum.Parse by name, no reflection by member name");
		Check(!Regex.IsMatch(code, @"\$""") && !code.Contains("??=") && !Regex.IsMatch(code, @"\bswitch\s*\{|\bvar\s*\(\w+\s*,|\busing\s+var\b"), "C# 7.3: no interpolated strings, no ??= / switch expressions / tuple deconstruction / using declarations (SandboxCompile compiles the class at LangVersion 7.3)");
		Check(src.Contains("// Chart: Data1 = 1-minute. Data2 = 5-minute. Data3 = 1-day (AdvDataStream)."), "header section 8: Data2 = 5-minute, Data3 = 1-day (AdvDataStream)");
		Check(!code.Contains("<Compile Include") && !code.Contains("Contracts.Default"), "no csproj entries in the file; quantity in Send (Contracts.UserSpecified)");

		// Create (sections 3, 5, 7).
		string create = Between(code, "protected override void Create()", "protected override void StartCalc()");
		Check(create.Contains("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;") && create.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;"), "Create: the developing Own RTH profile and the roll table");
		Check(create.Contains("PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;"), "Create: PRICEACTION on Data2 (5-minute pivots)");
		Check(create.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"), "Create: the event calendar is enabled (tier-1 -2/+10, no flatten)");
		Check(create.Contains("GxOrderPrefix = \"PS10\"; createGxOrders();") && create.Contains("OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, \"PS10LE\", EOrderAction.Buy))") && create.Contains("OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, \"PS10SE\", EOrderAction.SellShort))")
			&& Count(code, "OrderCreator.") == 2, "Create: GX orders with prefix PS10 and only the two stop entries PS10LE / PS10SE (Contracts.UserSpecified); no host exit orders");
		Check(!create.Contains("NeedsDaily") && !code.Contains("DailyConfig.dataStream") && !code.Contains("DailyContext"), "M-DAILY is not used (NeedsDaily false, DailyConfig left at its default; Data3 serves ThreeCap only)");

		// StartCalc (sections 3, 6): sizerNeeds first; the start-time ArgumentException; PRICEACTION and DevelopingSource re-applied before base.StartCalc; then resetRun and the floor.
		string start = Between(code, "protected override void StartCalc()", "private void resetRun()");
		int iSizer = start.IndexOf("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));", StringComparison.Ordinal);
		int iThrow = start.IndexOf("throw new ArgumentException(startBad", StringComparison.Ordinal), iPa = start.IndexOf("PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;", StringComparison.Ordinal);
		int iDev = start.IndexOf("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;", StringComparison.Ordinal), iHtf = start.IndexOf("HtfStreams = new[] { 2 };", StringComparison.Ordinal);
		int iBase = start.IndexOf("base.StartCalc();", StringComparison.Ordinal), iReset = start.IndexOf("resetRun();", StringComparison.Ordinal), iFloor = start.IndexOf("ensureFloor();", StringComparison.Ordinal);
		Check(iSizer >= 0 && start.Substring(start.IndexOf('{') + 1).TrimStart('\n', '\t', ' ').StartsWith("sizerNeeds(", StringComparison.Ordinal), "StartCalc: sizerNeeds is the first statement (#159)");
		Check(iThrow > iSizer && iThrow < iBase, "StartCalc: an invalid MigrationStartHHMM throws ArgumentException before base.StartCalc");
		Check(iPa > iSizer && iPa < iBase && iDev > 0 && iDev < iBase && iHtf > 0 && iHtf < iBase, "StartCalc: PRICEACTION (after sizerNeeds), HtfStreams and DevelopingSource / OwnProfileWindow re-applied before base.StartCalc");
		Check(iReset > iBase && iFloor > iReset && Regex.IsMatch(start, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "StartCalc: resetRun then ensureFloor right after base.StartCalc (one startup Warning on a no-cost row)");
		Check(start.Contains("m_invalid = true;") && start.Contains("trace(ETraceLevel.Error, ID + \" Error: invalid inputs, no trades this run: \""), "StartCalc: an invalid numeric input logs an Error and trades nothing this run");

		// Cost floor (Ettienne 2026-12-20).
		Check(code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Count(code, "optionalCostFloor(") == 1 && !code.Contains("requireCostFloor(")
			&& Between(code, "private void resetRun()", "private void resetTrade()").Contains("m_floorResolved = false;"), "cost floor: optionalCostFloor(1) once per run behind m_floorResolved (reset in resetRun); requireCostFloor stays inside the base");
		Check(Regex.IsMatch(code, @"_Ps10Rules\.Widen\(side, trigger, structural, m_floorTicks \* tick\)"), "cost floor: the widening uses the stored m_floorTicks");

		// Inputs (section 8).
		foreach (string inp in new[] { "Side", "EntryLevel", "ExitMode", "MigrationStartHHMM", "MigrationAtrLong", "MigrationAtrShort", "DeltaAtrLong", "DeltaAtrShort", "DeltaMinTicksLong", "DeltaMinTicksShort",
			"EntryValidBarsLong", "EntryValidBarsShort", "StopBufferTicksLong", "StopBufferTicksShort", "TargetIbLong", "TargetIbShort", "NewsExitMinutes", "NoEntryMinutesBeforeFlat" })
		{
			Check(Regex.IsMatch(code, @"\[Input\] public \w+ " + inp + @" \{ get; set; \}"), "input: " + inp + " is a native [Input] property");
			Match hm = Regex.Match(src, @"// Input: " + inp + @"\n");
			string blk = hm.Success ? src.Substring(hm.Index, Math.Min(1600, src.Length - hm.Index)) : "";
			Match nx = Regex.Match(blk, @"\n//\n"); if (nx.Success) blk = blk.Substring(0, nx.Index);
			Check(blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"),
				"header section 17: " + inp + " has all seven fields with an explicit Range");
		}
		foreach (string s in new[] { "SizingMode", "AllocationPct", "RiskPct", "MaxAdvPct", "FixedContracts", "AdvDataStream" })
			Check(Regex.IsMatch(code, @"\[Input\] public \w+ " + s + @" \{ get; set; \}"), "sizer input: " + s);
		Check(src.Contains("// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream") && src.Contains("RiskPct 0.01") && src.Contains("0 < RiskPct <= 1"), "header section 17: the sizer block with RiskPct as a 0-1 fraction (default 0.01)");
		Check(code.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && code.Contains("public enum EEntryLevel { Vah, Poc }") && code.Contains("public enum EExitMode { Target, Trail }") && !code.Contains("ETradeSide"), "inputs: typed nested enums ESide / EEntryLevel / EExitMode");
		string ctor = Between(code, "public _PS_10_DevelopingPOCMigration(object _ctx) : base(_ctx)", "protected override string PortfolioFamily");
		Check(ctor.Contains("NoEntryMinutesBeforeFlat = 25;") && ctor.Contains("Side = ESide.Both; EntryLevel = EEntryLevel.Vah; ExitMode = EExitMode.Target;") && ctor.Contains("MigrationStartHHMM = 1100;") && ctor.Contains("MigrationAtrLong = 3.0; MigrationAtrShort = 3.0;")
			&& ctor.Contains("DeltaAtrLong = 0.10; DeltaAtrShort = 0.10;") && ctor.Contains("DeltaMinTicksLong = 2; DeltaMinTicksShort = 2;") && ctor.Contains("EntryValidBarsLong = 2; EntryValidBarsShort = 2;") && ctor.Contains("StopBufferTicksLong = 1; StopBufferTicksShort = 1;")
			&& ctor.Contains("TargetIbLong = 0.5; TargetIbShort = 0.5;") && ctor.Contains("NewsExitMinutes = 0;") && ctor.Contains("RiskPct = _PortSize.RiskPctDefault;") && ctor.Contains("AdvDataStream = _PortSize.AdvDataStreamDefault;"),
			"constructor: the locked defaults (section 8.1)");

		// Intra-bar order (section 4, I7).
		string calc = Between(code, "protected override void CalcBar()", "private bool readData2()");
		int cClose = calc.IndexOf("if (Bars.Status != EBarState.Close) return;", StringComparison.Ordinal), cRoll = calc.IndexOf("if (m_day.Roll(day)) newDay();", StringComparison.Ordinal), cIb = calc.IndexOf("ibBar(day);", StringComparison.Ordinal);
		int cNews = calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), cExit = calc.IndexOf("exitBar();", StringComparison.Ordinal), cPos = calc.IndexOf("if (pos != 0) { afterExitBar(); return; }", StringComparison.Ordinal);
		int cGuard = calc.IndexOf("if (!IsExist(2)) { logMissingData(\"Data2\"); return; }", StringComparison.Ordinal), cFill = calc.IndexOf("if (m_armed && !GxArmed) { m_armed = false; m_restQty = 0; m_day.Cancel(); return; }", StringComparison.Ordinal);
		int cNew5 = calc.IndexOf("bool new5 = readData2();", StringComparison.Ordinal), cPiv = calc.IndexOf("takePivots(out lowPv, out highPv);", StringComparison.Ordinal), cPend = calc.IndexOf("if (m_day.Pending) { pendingBar(day, new5); return; }", StringComparison.Ordinal), cSetup = calc.IndexOf("setupBar(day, lowPv, highPv);", StringComparison.Ordinal);
		Check(cClose >= 0 && cRoll > cClose && cNews > cRoll && cExit > cNews, "intra-bar (0)-(1): closed bars only; the day reset before GxMinutesToNews / exitBar (I7)");
		Check(cIb > cRoll && cIb < cExit, "intra-bar: the IB-end POC is read on the first bar with Session.ibComplete, in or out of a position");
		Check(cPos > cExit && cGuard > cPos && cFill > cGuard && cNew5 > cFill && cPiv > cNew5 && cPend > cPiv && cSetup > cPend, "intra-bar (2)-(4): the Data2 guard, the fill check, the one new 5-minute flag, the PRICEACTION commit, the pending stop, then the setup");
		Check(!calc.Contains("HtfClosedBar(") && Count(code, "if (!IsExist(2))") == 1, "intra-bar: no HtfClosedBar read before the Data2 guard; one guard");
		string nd = Between(code, "private void newDay()", "private void ibBar(");
		Check(nd.Contains("if (m_armed && GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();") && nd.Contains("m_armed = false; m_restQty = 0;"), "day reset: a stop pending from the prior day is disarmed (exitDisarm while flat) and never resent");

		// IB-end POC (section 4 step 2), the developing profile (section 3), ATR5.
		string ib = Between(code, "private void ibBar(DateTime day)", "private void takePivots(");
		Check(ib.Contains("if (m_day.IbRead) return;") && ib.Contains("if (s == null || !s.ibComplete) return;") && ib.Contains("dev = RthProfile();") && ib.Contains("m_day.SetIb(ok ? dev.poc : double.NaN);") && ib.Contains("logSkip(\"no-ib-poc\"") && ib.Contains("ID + \" IB day(\""),
			"IB: the developing RTH POC on the first bar with Session.ibComplete, once per day; an unusable profile logs no-ib-poc");
		string atr = Between(code, "private double atr5()", "private bool confirmingBar(");
		Check(atr.Contains("BarsOfData(SignalDs).CurrentBar < n + 2) return double.NaN;") && atr.Contains("HtfClosedBar(SignalDs, k, out t, out o, out h, out l, out c, out v);") && atr.Contains("HtfClosedBar(SignalDs, k + 1, out t1, out o1, out h1, out l1, out pc, out v1);")
			&& atr.Contains("_Ps10Rules.TrueRange(h, l, pc, t, t1, mins)") && atr.Contains("int mins = barMinutes(SignalDs);") && atr.Contains("return _Ps10Rules.Mean(tr, n);"), "ATR5: 14 closed Data2 true ranges through HtfClosedBar with the halt / missing-bar guard, NaN in warm-up");

		// The setup (section 4 steps 3-7).
		string offer = Between(code, "private bool offerPivot(DateTime day, int side, _Pivot pv)", "private string levelName(");
		int oMatch = offer.IndexOf("_Ps10Rules.PivotMatches(side, pv.isHigh, labelOf(pv))", StringComparison.Ordinal), oWin = offer.IndexOf("_Ps10Rules.InWindow(IsRthValueBarEt(confirmEtFull), confirmEt, MigrationStartHHMM)", StringComparison.Ordinal);
		int oIb = offer.IndexOf("if (!m_day.HasIb) return false;", StringComparison.Ordinal), oUsed = offer.IndexOf("logSkip(\"attempt-used\"", StringComparison.Ordinal), oProf = offer.IndexOf("logSkip(\"no-profile\"", StringComparison.Ordinal);
		int oAtr = offer.IndexOf("logSkip(\"warmup\"", StringComparison.Ordinal), oMig = offer.IndexOf("logSkip(\"no-migration\"", StringComparison.Ordinal), oLvl = offer.IndexOf("logSkip(\"not-at-level\"", StringComparison.Ordinal);
		int oConf = offer.IndexOf("logSkip(\"no-confirm-bar\"", StringComparison.Ordinal), oArm = offer.IndexOf("armStop(day, side, pv, confirmEt, dev, atr, migration, h, l, k);", StringComparison.Ordinal);
		Check(oMatch >= 0 && oWin > oMatch && oIb > oWin && oUsed > oIb && oProf > oUsed && oAtr > oProf && oMig > oAtr && oLvl > oMig && oConf > oLvl && oArm > oConf,
			"setup order: HL / LH label, the 11:00 RTH window, the IB POC, attempt-used, no-profile, warmup, no-migration, not-at-level, no-confirm-bar, then the arm");
		Check(offer.Contains("tradingDayKey(pv.confirmTime) != day") && offer.Contains("trace(ETraceLevel.Verbose, ID + \" PIVOT side(\""), "setup: only today's pivots; a Verbose PIVOT line per evaluated pivot");
		Check(!Regex.IsMatch(Between(offer, "logSkip(\"no-migration\"", "armStop("), @"m_day\.(Spend|Arm|Cancel)\("), "setup: no-migration / not-at-level / no-confirm-bar do not use the attempt");
		string sb = Between(code, "private void setupBar(", "private bool offerPivot(");
		Check(sb.Contains("if (lowPv != null && offerPivot(day, +1, lowPv)) return;") && sb.Contains("if (highPv != null) offerPivot(day, -1, highPv);"), "setup: a long HL and a short LH from one commit; the first that uses the attempt ends the day");
		string cb = Between(code, "private bool confirmingBar(", "private void setupBar(");
		Check(cb.Contains("k = _Ps10Rules.ConfirmIndex(timeAt, available, confirmTime, _Ps10Rules.MaxConfirmK);") && cb.Contains("HtfClosedBar(SignalDs, j, out t, out o, out h, out l, out c, out v)"), "confirming bar: found by p.confirmTime at HtfClosedBar(2, k <= 12) (I8)");
		string arm = Between(code, "private void armStop(", "private void pendingBar(");
		int aSide = arm.IndexOf("if (sideOff(side)) { m_day.Spend(side); logSkip(\"side-off\"", StringComparison.Ordinal), aGate = arm.IndexOf("string g = gateKey(day);", StringComparison.Ordinal);
		int aTp = arm.IndexOf("if (_Ps10Rules.TriggerPassed(side, Bars.Close[0], trigger)) { m_day.Spend(side); logSkip(\"trigger-passed\"", StringComparison.Ordinal), aNt = arm.IndexOf("logSkip(\"no-target\"", StringComparison.Ordinal);
		int aSb = arm.IndexOf("logSkip(\"stop-beyond-entry\"", StringComparison.Ordinal), aFloor = arm.IndexOf("ensureFloor();", StringComparison.Ordinal), aSize = arm.IndexOf("int q = proposeSize(side, trigger, structural, widened);", StringComparison.Ordinal);
		int aArm = arm.IndexOf("m_day.Arm(side, pv.price, trigger, structural, target,", StringComparison.Ordinal), aZero = arm.IndexOf("if (q < 1) { m_day.Cancel(); sizeZero(", StringComparison.Ordinal), aSend = arm.IndexOf("if (!sendStop(q)) return;", StringComparison.Ordinal);
		Check(aSide >= 0 && aGate > aSide && aTp > aGate && aNt > aTp && aSb > aNt && aFloor > aSb && aSize > aFloor && aArm > aSize && aZero > aArm && aSend > aZero,
			"arm order: side-off, gates, trigger-passed (current Data1 close), no-target, stop-beyond-entry, the floor, proposeSize, the attempt, size-0, then exitPlan + the first Send");
		Check(Count(arm, "m_day.Spend(side);") == 5 && arm.Contains("_Ps10Rules.StructuralStop(side, dev.val, dev.vah, pv.price, side > 0 ? StopBufferTicksLong : StopBufferTicksShort, tick)")
			&& arm.Contains("_Ps10Rules.Target(side, s.rthHigh, s.rthLow, s.IbRange, side > 0 ? TargetIbLong : TargetIbShort)") && arm.Contains("_Ps10Rules.Trigger(side, high, low, tick)"),
			"arm: every arm skip uses the attempt; the nearer-of stop from dev VAL / VAH at the arm bar; the target from Session.rthHigh / rthLow + TargetIb x IbRange, frozen");

		// Pending lifecycle (section 5).
		string pend = Between(code, "private void pendingBar(DateTime day, bool new5)", "private bool sendStop(int q)");
		int pFive = pend.IndexOf("m_day.FiveMinuteClose();", StringComparison.Ordinal), pHl = pend.IndexOf("cancelPending(\"hl-broken\"", StringComparison.Ordinal), pEx = pend.IndexOf("cancelPending(\"expired\"", StringComparison.Ordinal);
		int pGate = pend.IndexOf("cancelPending(g,", StringComparison.Ordinal), pSize = pend.IndexOf("cancelPending(\"size-0\"", StringComparison.Ordinal), pSend = pend.IndexOf("sendStop(q);", StringComparison.Ordinal);
		Check(pend.Contains("if (new5 && tradingDayKey(m_t5) == day)") && pFive >= 0 && pHl > pFive && pEx > pHl && pGate > pEx && pSize > pGate && pSend > pSize, "pending: on a new 5-minute close hl-broken then expiry; then the gates, size-0 and the resend");
		string send = Between(code, "private bool sendStop(int q)", "private void cancelPending(");
		Check(send.Contains("if (q != m_restQty || !GxArmed)") && send.Contains("double gxStop = exitPlan(side > 0, trigger, m_day.Stop, q, market(m_day.Stop), name);") && send.Contains("(entryOpen() ? m_leStp : null)?.Send(trigger, q);") && send.Contains("(entryOpen() ? m_seStp : null)?.Send(trigger, q);")
			&& send.Contains("GxTrailLow = double.NegativeInfinity; GxTrailHigh = double.PositiveInfinity;"), "sendStop: exitPlan again when q != m_restQty || !GxArmed, every Send through entryOpen(), EX-05 trail levels -/+ infinity at exitPlan");
		string cancel = Between(code, "private void cancelPending(", "private bool rollDay(");
		Check(cancel.Contains("m_day.Cancel();") && cancel.Contains("m_armed = false; m_restQty = 0;") && cancel.Contains("if (GxArmed) exitDisarm();") && cancel.Contains("logSkip(key, detail);"), "cancel: exitDisarm when GxArmed on every cancel path while flat, the reason logged, the attempt kept used");
		Check(Regex.Matches(code, @"\.Send\(").Count == 2, "entries: exactly two Send calls (the two stops), both through entryOpen()");
		Check(code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "entry cut-off: entryOpen() through gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat)");

		// Gates (section 4 step 6, section 7).
		string gate = Between(code, "private string gateKey(DateTime day)", "private string gateDetail(");
		Check(code.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }") && gate.Contains("if (rollDay(day)) return \"roll-window\";") && gate.Contains("if (EventBlackout) return \"event-blackout\";") && gate.Contains("if (newsWindow()) return \"news\";") && gate.Contains("if (!entryOpen()) return \"entry-cutoff\";"),
			"gates: roll window, EventBlackout, the NewsExitMinutes window and the entry cut-off");
		Check(code.Contains("private bool sideOff(int side) { return _Ps10Rules.SideOff(side, Side != ESide.ShortOnly, Side != ESide.LongOnly); }"), "Side: LongOnly blocks shorts, ShortOnly blocks longs");

		// GX (section 5).
		string gx = Between(code, "private void configureGx(", "private ExitMarket market(");
		Check(gx.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && gx.Contains("GxConfig.BreakEven = EBreakEven.Off;") && gx.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && gx.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;")
			&& gx.Contains("GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);") && gx.Contains("GxConfig.TrailMode = ETrailMode.None;"), "GX Target: EntryProvided, BE off, SingleTarget in Points = |target - planned entry|, no trail");
		Check(gx.Contains("GxConfig.TargetMode = ETargetMode.None;") && gx.Contains("GxConfig.TrailMode = ETrailMode.BarExtreme; GxConfig.TrailStart = ETrailStart.Immediately;"), "GX Trail: no target, BarExtreme from Immediately (EX-05)");
		Check(gx.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && gx.Contains("GxConfig.FlatByHHMM = -1;") && gx.Contains("GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;") && gx.Contains("GxConfig.MaxHoldDays = 0;")
			&& gx.Contains("GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;") && gx.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;"), "GX: flat by 15:55 ET (FlatByHHMM -1), no time stop, ExitAtT1, NewsExitMinutes");
		string mk = Between(code, "private ExitMarket market(", "private void onFill(");
		Check(mk.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);") && mk.Contains("mkt.FloorTicks = m_floorTicks;"), "GX market: Data1 bar minutes, the stored floor");
		string ex = Between(code, "private void ex05()", "private void afterExitBar()");
		Check(ex.Contains("_Ps10Rules.Ex05Pivot(m_side, pv.isHigh, labelOf(pv), pv.extremeTime, m_fillTime)") && ex.Contains("GxTrailLow = lo; GxTrailHigh = hi;") && code.Contains("if (ExitMode == EExitMode.Trail) ex05();")
			&& Between(code, "private void manage()", "private void ex05()").Contains("if (double.IsNaN(GxTrailLow)) { GxTrailLow = double.NegativeInfinity; GxTrailHigh = double.PositiveInfinity; }"), "EX-05: the raw pivot after the fill in the Trail variant; NaN reset to -/+ infinity in position");

		// Logging (section 9).
		Check(code.Contains("ID + \" CFG v(\"") && Between(code, "private void logCfg()", "private double minutesToNews()").Contains("floorTicks(") && Between(code, "private void logCfg()", "private double minutesToNews()").Contains("roll(")
			&& Between(code, "private void logCfg()", "private double minutesToNews()").Contains("migrationAtr(") && Between(code, "private void logCfg()", "private double minutesToNews()").Contains("entryLevel("), "logging: CFG with floorTicks, roll, MigrationAtr, EntryLevel, ExitMode, Side");
		Check(code.Contains("ID + \" SIGNAL side(\"") && code.Contains(") trigger(\"") && code.Contains(") migration(\"") && code.Contains("ID + \" EXIT side(\"") && code.Contains("logSignal(ID, side,") && code.Contains("journalArm(name, entry, widened,"), "logging: SIGNAL, EXIT, logSignal and journalArm");
		Check(Regex.IsMatch(code, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(code, @"\.ToString\(\s*""[hH]{2}:mm"), "logging: TimeSpan formats escape the colon (hh\\:mm, invariant)");
		Check(Regex.Matches(code, @"File\.AppendAllText").Count == 0 && !code.Contains("Console.Write"), "logging: through the base trace (per-line File.AppendAllText inside the base), no own writer");
		Check(!Regex.IsMatch(code, @"\bMath\.Min\(\s*q\b|\bmaxContracts\b|\bMaxContracts\b|\bqCap\b"), "sizing: no arbitrary position-size cap (the #159 three-cap sizer only)");
	}
}
