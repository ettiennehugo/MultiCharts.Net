using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring the off-MC rules cannot run (the cost floor, StartCalc order, the input header,
// typed APIs, the C-bar read, the intra-bar order, the pending-stop lifecycle, the entry path and the GX wiring). Paths are relative to tests/Ps09Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Ps09.cs")).Replace("\r\n", "\n");
		string code = Regex.Replace(src, @"//[^\n]*", "");

		// File layout (section 10): the pure rules outside #if !PS09_OFFMC, the strategy class inside it; class and file name kept (section 14 item 8).
		int iIf = code.IndexOf("#if !PS09_OFFMC", StringComparison.Ordinal), iRules = code.IndexOf("internal static class _Ps09Rules", StringComparison.Ordinal), iDay = code.IndexOf("internal sealed class _Ps09Day", StringComparison.Ordinal),
			iCls = code.IndexOf("public class _PS_09_IBCPeriod : _VolumeProfileFuturesBase", StringComparison.Ordinal);
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iDay > 0 && iDay < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _Ps09Rules / _Ps09Day outside #if !PS09_OFFMC, _PS_09_IBCPeriod inside it");
		Check(src.Contains("// Rules version: specs/strategies/19-ps-09-ib-c-period-failure.md Rev 1.2") && code.Contains("private const string RulesVersion = \"spec19-rev1.2\";"), "header and CFG name spec 19 Rev 1.2");
		Check(src.Contains("// Chart: Data1 = 1-minute. Data2 = 30-minute. Data3 = 1-day (AdvDataStream)."), "header chart line keeps the exact Data1 / Data2 substring and appends Data3 (N7)");
		Check(code.Contains("public _PS_09_IBCPeriod(object _ctx) : base(_ctx)") && code.Contains("[IOGMode(IOGMode.Disabled)]"), "class kept, IOG disabled");
		Check(code.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "M-PORT: PortfolioFamily = PS (section 6)");
		Check(!Regex.IsMatch(code, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bentryGateNeeds\(|\bsandboxBook\(|\bRestingEntry\b|\bm_resting\b|\bm_restBuy\b|\bnativeAtr\(|\bm_timeStop\b|\bApplyPreset\(|\bhonorExit\("),
			"rebuild: the port's Gate, ExitMode, honorExit, hostGate / entryCutoff, sandboxBook / RestingEntry, nativeAtr and the 150-minute time stop are gone (section 12)");
		Check(!Regex.IsMatch(code, @"\[Obsolete") && !Regex.IsMatch(code, @"Enum\.Parse|GetProperty\(|GetMethod\(|GetField\(|InvokeMember") && !Regex.IsMatch(code, @"\$"""), "typed APIs only: no [Obsolete], no Enum.Parse / reflection by name, no interpolated strings (C# 7.3)");
		Check(Regex.IsMatch(code, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(code, @"\.ToString\(\s*""[hH]{2}:mm""\s*\)") && Count(code, "ToString(@\"hh\\:mm\")") == 0, "logging: every TimeSpan hh:mm format escapes the colon with the invariant culture");
		Check(!Regex.IsMatch(code, @"(PenIb\w*|RiskPct|AllocationPct|MaxAdvPct)\s*/\s*100"), "fractions: no /100 on a percentage / fraction input (0..1, 1 = 100%)");

		// Cost floor (Ettienne 2026-12-20): optionalCostFloor(1) resolved once per run, in StartCalc after the run reset -> one startup Warning.
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }"), "cost floor: optionalCostFloor(1) resolved once per run (one call site)");
		Check(!code.Contains("requireCostFloor(") && !code.Contains("costFloorTicks("), "cost floor: no hard requireCostFloor / costFloorTicks for a missing cost row");
		Check(Between(code, "private void resetRun()", "private void resetTrade()").Contains("m_floorResolved = false;"), "cost floor: m_floorResolved reset in resetRun");
		string start = Between(code, "protected override void StartCalc()", "private void resetRun()");
		int iBase = start.IndexOf("base.StartCalc();", StringComparison.Ordinal), iReset = start.IndexOf("resetRun();", StringComparison.Ordinal), iFloor = start.IndexOf("ensureFloor();", StringComparison.Ordinal), iVal = start.IndexOf("_Ps09Rules.InputProblems(", StringComparison.Ordinal);
		Check(start.Substring(start.IndexOf('{') + 1).TrimStart().StartsWith("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));", StringComparison.Ordinal), "StartCalc: sizerNeeds is the first statement");
		Check(iBase > 0 && iReset > iBase && iFloor > iReset && iVal > iFloor && start.Contains("m_invalid = true;") && start.Contains("ETraceLevel.Error"), "StartCalc: base.StartCalc, resetRun, ensureFloor, then the input validation (Error line, no trades)");
		Check(!code.Contains("DevelopingSource =") && !code.Contains("NeedsDaily =") && !code.Contains("PriceActionConfig.") && !code.Contains("DailyConfig."), "engines: PS-09 reads no profile, M-DAILY or PRICEACTION (section 3), so nothing to re-apply before base.StartCalc");
		Check(start.Contains("if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;") && code.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;"), "rolls: Table (RollTableFromProfile), Off on a non-futures symbol");

		// Inputs and header section 17.
		Check(code.Contains("Side = ESide.Both; Penetration = EPs09Pen.Delta; TargetMode = EPs09Target.IbMid;") && code.Contains("DeltaTicksLong = 2; DeltaTicksShort = 2;") && code.Contains("PenIbLong = 0.25; PenIbShort = 0.25;")
			&& code.Contains("EntryEndHHMM = 1200; TimeStopHHMM = 1330;") && code.Contains("NewsExitMinutes = 0;") && code.Contains("NoEntryMinutesBeforeFlat = 25;") && code.Contains("SizingMode = ESizingMode.ThreeCap;") && code.Contains("RiskPct = _PortSize.RiskPctDefault;"),
			"inputs: locked defaults (Both, Delta 2 ticks, IbFraction 0.25, IbMid, 12:00, 13:30, news off, cut-off 25, ThreeCap, RiskPct 0.01)");
		foreach (string inp in new[] { "Side", "Penetration", "TargetMode", "DeltaTicksLong", "DeltaTicksShort", "PenIbLong", "PenIbShort", "EntryEndHHMM", "TimeStopHHMM", "NewsExitMinutes", "NoEntryMinutesBeforeFlat" })
		{
			Check(Regex.IsMatch(code, @"\[Input\]\s*public\s+\w+\s+" + inp + @"\s*\{\s*get;\s*set;\s*\}"), "input " + inp + " is a native [Input] property");
			string blk = Between(src, "// Input: " + inp + "\n", "\n//\n");
			Check(blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"),
				"header section 17: " + inp + " has all seven fields with an explicit Range");
		}
		Check(src.Contains("// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream") && src.Contains("// Default: 25 minutes"), "header section 17: the sizer block and NoEntryMinutesBeforeFlat Default 25 minutes");

		// The C bar and the intra-bar order (sections 3, 4).
		string calc = Between(code, "protected override void CalcBar()", "private void newDay()");
		int iInv = calc.IndexOf("GxInvalidate = true;", StringComparison.Ordinal), iClr = calc.IndexOf("else if (GxInvalidate) GxInvalidate = false;", StringComparison.Ordinal), iNews = calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal),
			iExit = calc.IndexOf("exitBar();", StringComparison.Ordinal), iFill = calc.IndexOf("if (m_armed && !GxArmed) {", StringComparison.Ordinal), iD2 = calc.IndexOf("if (!IsExist(2)) { logMissingData(\"Data2\"); return; }", StringComparison.Ordinal),
			iPend = calc.IndexOf("if (m_day.Pending) { pendingBar(day, closeEt); return; }", StringComparison.Ordinal), iEval = calc.IndexOf("cBar(day, et, closeEt);", StringComparison.Ordinal);
		Check(calc.Contains("if (Bars.Status != EBarState.Close) return;") && iInv > 0 && iClr > iInv && iNews > iClr && iExit > iNews && iFill > iExit && iD2 > iFill && iPend > iD2 && iEval > iPend,
			"intra-bar order: closed Data1 bar, GxInvalidate at the time stop (cleared flat), GxMinutesToNews, exitBar, the fill check, the Data2 guard, pending, the C bar");
		Check(calc.Contains("if (!GxInvalidate && _Ps09Rules.TimeStopDue(closeEt, TimeStopHHMM))"), "time stop: GxInvalidate set before exitBar on the first bar at or after TimeStopHHMM in position");
		string cb = Between(code, "private void cBar(", "private void evaluate(");
		Check(cb.Contains("HtfClosedBar(2, 0, out t, out o, out h, out l, out c, out v);") && cb.Contains("t != m_t2") && cb.Contains("tradingDayKey(t) == day && _Ps09Rules.IsCBar(sessionClock(t), m_rthStart)") && cb.Contains("if (m_day.Evaluated) return;")
			&& cb.Contains("_Ps09Rules.CBarOverdue(IsRthValueBarEt(et), closeEt, m_rthStart)") && cb.Contains("logSkip(\"no-c-bar\""),
			"C bar: the first closed Data2 bar (HtfClosedBar(2, ...), new-bar check) stamped RthStart + 90 on this trading day, once per session; no-c-bar by 11:05");
		string ev = Between(code, "private void evaluate(", "private void armStop(");
		Check(ev.Contains("!s.ibComplete || !(s.IbRange > 0)") && ev.Contains("logSkip(\"ib-not-ready\"") && ev.Contains("Penetration == EPs09Pen.IbFraction") && ev.Contains("_Ps09Rules.Penetration(frac, DeltaTicksShort, PenIbShort, ib, tick)") && ev.Contains("_Ps09Rules.Penetration(frac, DeltaTicksLong, PenIbLong, ib, tick)")
			&& ev.Contains("cbarLine(") && ev.Contains(" SIGNAL side("), "evaluate: the IB ready check, the per-side pen (Long / Short pairs), the CBAR and SIGNAL lines");
		Check(code.Contains("ID + \" CBAR day(\"") && code.Contains(") ibHigh(\"") && code.Contains(") cClose(\"") && code.Contains(") pen(\"") && code.Contains(") result(\""), "CBAR line: day, ibHigh, ibLow, ib, cHigh, cLow, cClose, pen, result (section 9)");

		// The arm and the pending stop (sections 4, 5).
		string arm = Between(code, "private void armStop(", "private void pendingBar(");
		int aSide = arm.IndexOf("logSkip(\"side-off\"", StringComparison.Ordinal), aGate = arm.IndexOf("gateKey(day)", StringComparison.Ordinal), aExp = arm.IndexOf("logSkip(\"expired\"", StringComparison.Ordinal), aTgt = arm.IndexOf("logSkip(\"no-target\"", StringComparison.Ordinal),
			aFloor = arm.IndexOf("ensureFloor();", StringComparison.Ordinal), aSize = arm.IndexOf("proposeSize(side, trigger, structural, widened)", StringComparison.Ordinal), aArm = arm.IndexOf("m_day.Arm();", StringComparison.Ordinal), aSend = arm.IndexOf("sendStop(q)", StringComparison.Ordinal);
		Check(aSide > 0 && aGate > aSide && aExp > aGate && aTgt > aExp && aFloor > aTgt && aSize > aFloor && aArm > aSize && aSend > aArm && arm.Contains("sizeZero(side, trigger, widened)"),
			"armStop: side-off, gates, expired, no-target, the floor, proposeSize(side, entry, structural, widened), the attempt, size-0, the first Send");
		Check(Count(arm, "m_day.Spend();") == 5 && Count(arm, "signal(side, trigger, double.NaN, ctx, false);") == 5, "armStop: every skip on the evaluation bar uses the attempt and logs a taken=false signal");
		string pend = Between(code, "private void pendingBar(", "private bool sendStop(");
		int pExp = pend.IndexOf("cancelPending(\"expired\"", StringComparison.Ordinal), pInv = pend.IndexOf("cancelPending(\"invalidated\"", StringComparison.Ordinal), pSide = pend.IndexOf("cancelPending(\"side-off\"", StringComparison.Ordinal),
			pGate = pend.IndexOf("gateKey(day)", StringComparison.Ordinal), pSize = pend.IndexOf("cancelPending(\"size-0\"", StringComparison.Ordinal), pSend = pend.IndexOf("sendStop(q);", StringComparison.Ordinal);
		Check(pExp > 0 && pInv > pExp && pSide > pInv && pGate > pSide && pSize > pGate && pSend > pSize && pend.Contains("_Ps09Rules.Invalidated(side, Bars.Close[0], m_day.CHigh, m_day.CLow)"),
			"pendingBar: 12:00 expiry, the C-extreme cancel, side, gates, size-0, then the resend");
		string snd = Between(code, "private bool sendStop(", "private void cancelPending(");
		Check(snd.Contains("if (q != m_restQty || !GxArmed)") && snd.Contains("configureGx(trigger, m_day.Target);") && snd.Contains("exitPlan(side > 0, trigger, m_day.Stop, q, market(m_day.Stop), name)")
			&& snd.Contains("(entryOpen() ? m_leStp : null)?.Send(trigger, q);") && snd.Contains("(entryOpen() ? m_seStp : null)?.Send(trigger, q);"), "sendStop: exitPlan whenever q changes or GX is unarmed, then Send(trigger, q) through entryOpen()");
		Check(Between(code, "private void cancelPending(", "private void attemptUsed(").Contains("if (GxArmed) exitDisarm();") && code.Contains("if (m_armed && GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();"), "cancel: exitDisarm when GxArmed; a stale stop from the prior day is disarmed");
		Check(code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }") && !Regex.IsMatch(code, @"(?<![\w.?])m_(le|se)Stp\.Send\("), "entries only through (entryOpen() ? m_x : null)?.Send");
		Check(code.Contains("\"PS09LE\", EOrderAction.Buy") && code.Contains("\"PS09SE\", EOrderAction.SellShort") && Count(code, "OrderCreator.") == 2 && code.Contains("GxOrderPrefix = \"PS09\"; createGxOrders();") && Count(code, "Contracts.UserSpecified") == 2,
			"orders: PS09LE / PS09SE stops (Contracts.UserSpecified), GX creates PS09LS / LT / LX / LF; no host exit orders");
		Check(code.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }") && code.Contains("if (EventBlackout) return \"event-blackout\";") && code.Contains("if (newsWindow()) return \"news\";") && code.Contains("if (!entryOpen()) return \"cutoff\";")
			&& code.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"),
			"gates: roll window, tier-1 blackout (calendar on in Create), news window, cut-off");

		// GX (section 5).
		string gx = Between(code, "private void configureGx(", "private ExitMarket market(");
		Check(gx.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && gx.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && gx.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && gx.Contains("GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);")
			&& gx.Contains("GxConfig.BreakEven = EBreakEven.Off;") && gx.Contains("GxConfig.TrailMode = ETrailMode.None;") && gx.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && gx.Contains("GxConfig.FlatByHHMM = -1;")
			&& gx.Contains("GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;") && gx.Contains("GxConfig.MaxHoldDays = 0;") && gx.Contains("GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;") && gx.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;"),
			"GX: every field set explicitly (EntryProvided, SingleTarget Points, BE off, no trail, FlatBy -1, no fill-relative time stop, ExitAtT1, NewsExitMinutes)");
		Check(!code.Contains("FlatByHHMM = 1330") && !code.Contains("TimeStopMinutes = 150"), "GX: never FlatByHHMM 1330 (would move the entry cut-off) and not the port's 150 minutes");
		Check(code.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);") && code.Contains("mkt.FloorTicks = m_floorTicks;"), "GX market: Data1 minutes, the floor ticks");
		Check(Between(code, "private void onFlat(", "private double lastExitPrice(").Contains("r = _Ps09Rules.ExitLabel(r, closeEt, TimeStopHHMM);") && code.Contains("ID + \" EXIT side(\""), "EXIT line labels INVALIDATE at the time stop TIME");
		Check(code.Contains("logSkip(\"attempt-used\"") && code.Contains("if (key == \"both-sides\") { logSkip(key,"), "skip keys: attempt-used and both-sides are logged");
	}
}
