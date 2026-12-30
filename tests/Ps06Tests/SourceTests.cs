using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring the off-MC rules cannot run (the cost floor, Create / StartCalc order, M-DAILY on Data3,
// PRICEACTION on Data2, the input header, typed APIs, the intra-bar order, the day open, the pending-stop lifecycle, the entry path, the GX and EX-05 wiring,
// the logging). Paths are relative to tests/Ps06Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Ps06.cs")).Replace("\r\n", "\n");
		string code = Regex.Replace(src, @"//[^\n]*", "");

		// File layout (section 10): the pure rules outside #if !PS06_OFFMC, the strategy class inside it; class and file name kept (section 14 item 8).
		int iIf = code.IndexOf("#if !PS06_OFFMC", StringComparison.Ordinal), iRules = code.IndexOf("internal static class _Ps06Rules", StringComparison.Ordinal),
			iDay = code.IndexOf("internal sealed class _Ps06Day", StringComparison.Ordinal), iCls = code.IndexOf("public class _PS_06_DefeatedAdjustmentContinuation : _VolumeProfileFuturesBase", StringComparison.Ordinal);
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iDay > 0 && iDay < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _Ps06Rules / _Ps06Day outside #if !PS06_OFFMC, _PS_06_DefeatedAdjustmentContinuation inside it");
		Check(src.Contains("// Rules version: specs/strategies/18-ps-06-defeated-adjustment-continuation.md Rev 1.2") && code.Contains("private const string RulesVersion = \"spec18-rev1.2\";"), "header and CFG name spec 18 Rev 1.2");
		Check(code.Contains("public _PS_06_DefeatedAdjustmentContinuation(object _ctx) : base(_ctx)") && code.Contains("[IOGMode(IOGMode.Disabled)]"), "class kept, IOG disabled");
		Check(code.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "M-PORT: PortfolioFamily = PS (section 6)");
		Check(!Regex.IsMatch(code, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bentryGateNeeds\(|\bsandboxBook\(|\bRestingEntry\b|\bm_resting\b|\bhonorExit\(|\blbBar\(|\brequireRing\(|\bringAgo\(|\brollSkip\(|\bm_held\b|\bm_vaClose\b"),
			"rebuild: the port's Gate, ExitMode EGxPreset, honorExit, hostGate / entryCutoff, sandboxBook / RestingEntry, rollSkip, the Data1 ring and m_held / m_vaClose are gone (section 12)");
		Check(!code.Contains("[Obsolete") && !Regex.IsMatch(code, @"\bESandbox\w*|\bScaleQty\b"), "clean API: no [Obsolete] members, no sandbox-era sizing enums");
		Check(!Regex.IsMatch(code, @"Enum\.Parse|Enum\.TryParse|GetProperty\(|GetField\(|GetMethod\(|InvokeMember\("), "typed MultiCharts APIs only: no Enum.Parse by name, no reflection by member name");
		Check(src.Contains("// Chart: Data1 = 1-minute. Data2 = 5-minute. Data3 = 1-day (AdvDataStream).") && !src.Contains("Data2 = 60-minute"), "header section 8: Data2 = 5-minute, Data3 = 1-day (was 60-minute)");

		// Create (sections 3, 5, 7).
		string create = Between(code, "protected override void Create()", "protected override void StartCalc()");
		Check(create.Contains("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;") && create.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;"), "Create: Own RTH profile and the roll table");
		Check(create.Contains("NeedsDaily = true; DailyConfig.dataStream = 3; DailyConfig.atrLength = 20; DailyConfig.atrRestartOnRoll = false;"), "Create: M-DAILY on Data3 (B2), ATR 20, no restart on roll");
		Check(create.Contains("PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;"), "Create: PRICEACTION on Data2 (5-minute pivots)");
		Check(create.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"), "Create: the event calendar is enabled (EventBlackout is false while EventConfig.enabled is false)");
		Check(create.Contains("GxOrderPrefix = \"PS06\"; createGxOrders();") && create.Contains("OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, \"PS06LE\", EOrderAction.Buy))") && create.Contains("OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, \"PS06SE\", EOrderAction.SellShort))")
			&& Count(code, "OrderCreator.") == 2, "Create: GX orders with prefix PS06 and only the two stop entries PS06LE / PS06SE (Contracts.UserSpecified); no host exit orders");

		// StartCalc order (sections 3, 6; R2): sizerNeeds first; NeedsDaily / DailyConfig.dataStream = 3, PRICEACTION and DevelopingSource re-applied before base.StartCalc; then resetRun and the floor.
		string start = Between(code, "protected override void StartCalc()", "private void resetRun()");
		string first = start.Substring(start.IndexOf('{') + 1).TrimStart();
		Check(first.StartsWith("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));", StringComparison.Ordinal), "StartCalc: sizerNeeds is the first statement (#159)");
		int iBase = start.IndexOf("base.StartCalc();", StringComparison.Ordinal);
		Check(start.IndexOf("NeedsDaily = true;", StringComparison.Ordinal) > 0 && start.IndexOf("NeedsDaily = true;", StringComparison.Ordinal) < iBase && start.IndexOf("DailyConfig.dataStream = 3;", StringComparison.Ordinal) > 0 && start.IndexOf("DailyConfig.dataStream = 3;", StringComparison.Ordinal) < iBase,
			"R2: NeedsDaily = true and DailyConfig.dataStream = 3 re-applied in StartCalc before base.StartCalc (it reads them inside)");
		Check(start.IndexOf("PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;", StringComparison.Ordinal) is int ipa && ipa > 0 && ipa < iBase, "StartCalc: PRICEACTION on Data2 re-applied before base.StartCalc");
		Check(start.IndexOf("DevelopingSource = EDevelopingSource.Own;", StringComparison.Ordinal) is int ids && ids > 0 && ids < iBase, "StartCalc: DevelopingSource = Own re-applied before base.StartCalc (an [Input] on the base)");
		Check(start.Contains("DailyConfig.atrRestartOnRoll = false;") && start.Contains("DailyConfig.atrLength = 20;"), "StartCalc: ATR 20, atrRestartOnRoll false (owner 2026-11-16)");
		Check(Regex.IsMatch(start, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "StartCalc: resetRun then ensureFloor right after base.StartCalc (the no-cost-row Warning at startup)");
		Check(code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Count(code, "optionalCostFloor(") == 1 && !code.Contains("requireCostFloor(") && Between(code, "private void resetRun()", "private void resetTrade()").Contains("m_floorResolved = false;"),
			"cost floor: optionalCostFloor(1) resolved once per run behind m_floorResolved (reset in resetRun); no requireCostFloor in the host");
		Check(start.Contains("_Ps06Rules.InputProblems(") && start.Contains("m_invalid = true;") && start.Contains("trace(ETraceLevel.Error,"), "StartCalc: invalid inputs log an Error and stop trading this run");

		// Inputs: 15 strategy + 6 sizer, typed nested enums, Long / Short pairs, the locked defaults, header section 17 with seven fields and an explicit Range.
		var inputs = Regex.Matches(code, @"\[Input\]\s*public\s+[\w\.]+\s+(\w+)");
		Check(inputs.Count == 21, "inputs: " + inputs.Count + " [Input] properties (15 strategy + 6 sizer)");
		Check(code.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && code.Contains("public enum EPs06Exit { GapTarget, Trail }") && Regex.IsMatch(code, @"\[Input\]\s*public\s+ESide\s+Side\b") && Regex.IsMatch(code, @"\[Input\]\s*public\s+EPs06Exit\s+ExitMode\b"), "typed nested ESide / EPs06Exit inputs (section 8.1)");
		foreach (string pair in new[] { "RetracePct", "GapMinAtr", "GapMaxAtr", "TargetGap", "EntryValidBars" })
			Check(Regex.IsMatch(code, @"\[Input\]\s*public\s+(double|int)\s+" + pair + @"Long\b") && Regex.IsMatch(code, @"\[Input\]\s*public\s+(double|int)\s+" + pair + @"Short\b"), "Long / Short pair: " + pair + " (section 8.2)");
		Check(code.Contains("RiskPct = _PortSize.RiskPctDefault;") && code.Contains("AdvDataStream = _PortSize.AdvDataStreamDefault;") && code.Contains("SizingMode = ESizingMode.ThreeCap;"), "sizer inputs use the _PortSize defaults (RiskPct 0.01, AdvDataStream 0 = unset)");
		foreach (Match m in inputs)
		{
			string name = m.Groups[1].Value;
			var hm = Regex.Match(src, @"// Input: [^\n]*\b" + name + @"\b[^\n]*\n((?://(?! Input:)[^\n]*\n)+)");
			bool ok = hm.Success;
			if (ok) foreach (string f in new[] { "// Purpose:", "// Default:", "// Units:", "// Range:", "// Effect:", "// Interactions:", "// Fixed or research-tuned:" }) ok &= hm.Groups[1].Value.Contains(f);
			if (ok) ok = !Regex.IsMatch(hm.Groups[1].Value, @"// Range:\s*(—|-|Not applicable)?\s*\n") && !hm.Groups[1].Value.Contains("—");
			Check(ok, "header section 17: " + name + " has Purpose / Default / Units / Range / Effect / Interactions / Fixed or research-tuned with an explicit Range");
		}
		Check(src.Contains("// Units: fraction of the gap, 0 to 1 with 1 = 100% (not 0 to 100)") && !Regex.IsMatch(code, @"Pct\w*\s*/\s*100\b"), "percent inputs are fractions 0..1 (RetracePct), no Pct / 100");

		// Intra-bar order (section 4): (1) the new 5-minute flag, (2) GxMinutesToNews / exitBar (GxInvalidate only cleared), the fill check, (3) the Data2 guard, (4) the setup.
		string calc = Between(code, "protected override void CalcBar()", "private bool readData2()");
		int c1 = calc.IndexOf("bool new5 = readData2();", StringComparison.Ordinal), c2 = calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), c3 = calc.IndexOf("exitBar();", StringComparison.Ordinal),
			c4 = calc.IndexOf("if (m_armed && !GxArmed)", StringComparison.Ordinal), c5 = calc.IndexOf("if (!IsExist(2)) { logMissingData(\"Data2\"); return; }", StringComparison.Ordinal), c6 = calc.IndexOf("setupBar(day, et, closeEt, new5);", StringComparison.Ordinal);
		Check(c1 > 0 && c2 > c1 && c3 > c2 && c4 > c3 && c5 > c4 && c6 > c5, "intra-bar order: new 5-minute flag, GxMinutesToNews, exitBar, fill check, Data2 guard, setup");
		Check(calc.Contains("if (Bars.Status != EBarState.Close) return;") && calc.Contains("else if (GxInvalidate) GxInvalidate = false;") && !code.Contains("GxInvalidate = true"), "closed Data1 bars only; GxInvalidate is never set (no post-fill invalidation, locked item 5) and cleared when flat");
		Check(code.Contains("HtfClosedBar(SignalDs, 0, out t, out o, out h, out l, out c, out v);") && code.Contains("if (t == m_t5) return false;"), "Data2: one closed 5-minute bar read per Data1 bar through HtfClosedBar (M-MTF closed-bar rule)");

		// The setup (section 4).
		string setup = Between(code, "private void setupBar(", "private _Pivot newPivot()");
		Check(setup.Contains("_Ps06Rules.OpenBar(IsRthValueBarEt(et), closeEt, Session != null ? Session.rthOpen : 0)"), "B1: the open bar is gated on an RTH value bar after 09:30 with Session.rthOpen > 0");
		Check(code.Contains("double o = Session.rthOpen, pc = Session.priorRthClose;") && code.Contains("prior = PriorRthProfile();") && code.Contains("bool crosses = prior != null && (prior.crossesRoll || profileCrossesRoll(prior));") && code.Contains("DailyContext.Atr20d"),
			"open bar: rthOpen / priorRthClose, PriorRthProfile with the splice test through profileCrossesRoll (PriorRthProfile does not stamp crossesRoll), ATR20d");
		int s1 = setup.IndexOf("m_day.Track(", StringComparison.Ordinal), s2 = setup.IndexOf("m_day.FiveMinuteClose();", StringComparison.Ordinal), s3 = setup.IndexOf("valueReentry(et5)", StringComparison.Ordinal),
			s4 = setup.IndexOf("if (m_day.Pending) { pendingBar(day, closeEt); return; }", StringComparison.Ordinal), s5 = setup.IndexOf("if (m_day.Locked) { if (!_Ps06Rules.OpeningBlock(closeEt)) armStop(day, closeEt); return; }", StringComparison.Ordinal),
			s6 = setup.IndexOf("offerPivot(day, pv)", StringComparison.Ordinal);
		Check(s1 > 0 && s2 > s1 && s3 > s2 && s4 > s3 && s5 > s4 && s6 > s5, "setup order: touch / adjustment low, 5-minute close count, defeat check, pending stop, 09:45 wait, pivot");
		Check(setup.Contains("_Ps06Rules.DefeatBar(et5) && _Ps06Rules.InsideValue(m_c5, m_day.Val, m_day.Vah)") && setup.Contains("endSearch(\"no-retrace\", \"no-retrace\"") && setup.Contains("endSearch(\"signal-deadline\", \"no-hl\""),
			"defeat check on the 5-minute closes (inclusive), no-retrace and signal-deadline (DIAG no-hl)");
		Check(code.Contains("if (pa == null || !pa.IsWarm || pa.LastBarTime == m_paSeen) return null;") && code.Contains("pv.label == EPivotLabel.HL ? EPs06PivotLabel.HL : pv.label == EPivotLabel.LH ? EPs06PivotLabel.LH : EPs06PivotLabel.Other"),
			"PRICEACTION commits consumed once; the typed EPivotLabel mapped to the rules' label");
		Check(code.Contains("_Ps06Rules.PivotQualifies(side, pv.extremeTime, m_day.TouchBarEnd, pv.price, m_day.AdjExtreme, confirmEt, SignalEndHHMM)") && code.Contains("tradingDayKey(pv.confirmTime) != day"), "the HL / LH filters (I1, R1) and the same trading day");

		// Arm / pending (sections 4 steps 6-9, 5).
		string arm = Between(code, "private void armStop(", "private void pendingBar(");
		int a0 = arm.IndexOf("diag(\"signal\");", StringComparison.Ordinal), a1 = arm.IndexOf("sideOff(side)", StringComparison.Ordinal), a2 = arm.IndexOf("gateKey(day)", StringComparison.Ordinal), a3 = arm.IndexOf("_Ps06Rules.TriggerPassed(", StringComparison.Ordinal),
			a4 = arm.IndexOf("_Ps06Rules.TargetOk(", StringComparison.Ordinal), a5 = arm.IndexOf("proposeSize(side, trigger, structural, widened)", StringComparison.Ordinal), a6 = arm.IndexOf("m_day.Arm();", StringComparison.Ordinal), a7 = arm.IndexOf("sendStop(q)", StringComparison.Ordinal);
		Check(a0 > 0 && a1 > a0 && a2 > a1 && a3 > a2 && a4 > a3 && a5 > a4 && a6 > a5 && a7 > a6, "arm: DIAG signal, side, gates, trigger-passed (I3), no-target, sizer, attempt used, first send");
		Check(arm.Contains("ExitMode == EPs06Exit.GapTarget && !_Ps06Rules.TargetOk(side, target, trigger, orderTick())"), "no-target only with GapTarget");
		string pend = Between(code, "private void pendingBar(", "private bool sendStop(");
		int p1 = pend.IndexOf("_Ps06Rules.Expired(m_day.BarsSinceSend, valid)", StringComparison.Ordinal), p2 = pend.IndexOf("_Ps06Rules.TriggerPassed(", StringComparison.Ordinal), p3 = pend.IndexOf("gateKey(day)", StringComparison.Ordinal), p4 = pend.IndexOf("proposeSize(", StringComparison.Ordinal), p5 = pend.IndexOf("sendStop(q);", StringComparison.Ordinal);
		Check(p1 > 0 && p2 > p1 && p3 > p2 && p4 > p3 && p5 > p4, "pending: expiry (I2), trigger-passed on resend (I3), gates, sizer, resend");
		string send = Between(code, "private bool sendStop(", "private void cancelPending(");
		Check(send.Contains("if (q != m_restQty || !GxArmed)") && send.Contains("exitPlan(side > 0, trigger, m_day.Stop, q, market(m_day.Stop), name)") && send.Contains("GxTrailLow = double.NegativeInfinity; GxTrailHigh = double.PositiveInfinity;")
			&& send.Contains("(entryOpen() ? m_leStp : null)?.Send(trigger, q);") && send.Contains("(entryOpen() ? m_seStp : null)?.Send(trigger, q);"), "send: exitPlan again when q != m_restQty || !GxArmed (with the EX-05 -/+ inf reset), stop entries through entryOpen()");
		Check(Between(code, "private void cancelPending(", "private bool rollDay(").Contains("if (GxArmed) exitDisarm();") && code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "cancel disarms GX; the entry cut-off is the own-entry entryOpen()");
		Check(code.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }") && code.Contains("if (EventBlackout) return \"event-blackout\";") && code.Contains("if (newsWindow()) return \"news\";") && code.Contains("if (!entryOpen()) return \"cutoff\";"), "gates: roll window, EventBlackout, news window, cut-off");
		Check(code.Contains("if (m_armed && !GxArmed) { m_armed = false; m_restQty = 0; m_day.Cancel(); return; }"), "fill-and-stop on one bar: armed && !GxArmed uses the attempt");

		// GX (section 5).
		string gx = Between(code, "private void configureGx(", "private ExitMarket market(");
		foreach (string must in new[] { "GxConfig.InitialStop = EInitialStop.EntryProvided;", "GxConfig.BreakEven = EBreakEven.Off;", "GxConfig.FinalTargetUnit = ETriggerUnit.Points;", "GxConfig.TargetMode = ETargetMode.None;",
			"GxConfig.TrailMode = ETrailMode.BarExtreme; GxConfig.TrailStart = ETrailStart.Immediately;", "GxConfig.TargetMode = ETargetMode.SingleTarget;", "GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);", "GxConfig.TrailMode = ETrailMode.None;",
			"GxConfig.SessionExit = ESessionExit.FlatBy;", "GxConfig.FlatByHHMM = -1;", "GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;", "GxConfig.MaxHoldDays = 0;", "GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;", "GxConfig.NewsExitMinutes = NewsExitMinutes;" })
			Check(gx.Contains(must), "GX config: " + must);
		Check(code.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);") && code.Contains("mkt.SignalLow = m_sigLow; mkt.SignalHigh = m_sigHigh;"), "GX market: Data1 bar minutes, the confirming 5-minute bar as the signal bar");
		string ex = Between(code, "private void ex05()", "private void afterExitBar()");
		Check(ex.Contains("_Ps06Rules.Ex05Pivot(m_side, pv.isHigh, labelOf(pv), pv.extremeTime, m_fillTime)") && ex.Contains("GxTrailLow = lo; GxTrailHigh = hi;") && Between(code, "private void manage()", "private void ex05()").Contains("if (double.IsNaN(GxTrailLow)) { GxTrailLow = double.NegativeInfinity; GxTrailHigh = double.PositiveInfinity; }")
			&& Between(code, "private void manage()", "private void ex05()").Contains("if (ExitMode == EPs06Exit.Trail) ex05();"), "EX-05 (PS-25 wiring): NaN reset in position, the raw pivot price after the fill, only in the Trail cell");

		// Logging (section 9).
		foreach (string key in new[] { "warmup", "prior-crosses-roll", "no-gap", "open-inside-value", "gap-too-large", "gap-against-value", "no-retrace", "value-reentry", "signal-deadline", "no-target", "trigger-passed", "expired", "roll-window", "news", "event-blackout", "side-off", "size-0", "attempt-used" })
			Check(code.Contains("\"" + key + "\""), "skip reason present: " + key);
		Check(code.Contains("ID + \" DIAG day(") && code.Contains(") outcome(") && code.Contains(") extremeVsValueTicks(") && code.Contains(") touchTime(") && code.Contains(") vaCloseTime(") && code.Contains("if (m_day.DiagLogged) return;"), "PS-06 DIAG: one line per gap day with outcome, extreme vs value, touch and value-close times (I9)");
		foreach (string line in new[] { "ID + \" CFG v(", "ID + \" OPEN day(", "ID + \" ADJUST side(", "ID + \" SIGNAL side(", "ID + \" ARM \"", "ID + \" EXIT side(", "ID + \" TRAIL side(" })
			Check(code.Contains(line), "log line: " + line);
		Check(code.Contains("logSignal(ID, side, price,") && code.Contains("journalArm(name, entry, widened,"), "logSignal / journalArm for every armed signal, traded or skipped");
		Check(Regex.IsMatch(code, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(code, @"\.ToString\(\s*""[hH]{2}:mm") && !code.Contains("$\""), "I8: invariant HH:mm with the escaped colon; no interpolated strings (C# 7.3 style)");
		Check(Regex.Matches(code, @"logSkip\(").Count >= 15 && !code.Contains("trace(ETraceLevel.Info, ID + \" SKIP"), "skips go through the rate-limited logSkip");
	}
}
