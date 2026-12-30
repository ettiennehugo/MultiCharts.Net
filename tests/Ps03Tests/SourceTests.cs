using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring the off-MC rules cannot run (the cost floor, Create / StartCalc order, PRICEACTION on
// Data2, the input header, typed APIs, the intra-bar order, the level bar, the pending-stop lifecycle, the entry path, the GX wiring, the logging).
// Paths are relative to tests/Ps03Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Ps03.cs")).Replace("\r\n", "\n");
		string code = Regex.Replace(src, @"//[^\n]*", "");

		// File layout (section 10): the pure rules outside #if !PS03_OFFMC, the strategy class inside it; class and file name kept (section 14 item 10).
		int iIf = code.IndexOf("#if !PS03_OFFMC", StringComparison.Ordinal), iRules = code.IndexOf("internal static class _Ps03Rules", StringComparison.Ordinal),
			iEp = code.IndexOf("internal sealed class _Ps03Episode", StringComparison.Ordinal), iDay = code.IndexOf("internal sealed class _Ps03Day", StringComparison.Ordinal),
			iCls = code.IndexOf("public class _PS_03_ConfirmedFailedBreak : _VolumeProfileFuturesBase", StringComparison.Ordinal);
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iEp > 0 && iEp < iIf && iDay > 0 && iDay < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _Ps03Rules / _Ps03Episode / _Ps03Day outside #if !PS03_OFFMC, _PS_03_ConfirmedFailedBreak inside it");
		Check(src.Contains("// Rules version: specs/strategies/29-ps-03-confirmed-failed-break-rotation.md Rev 1.2") && code.Contains("private const string RulesVersion = \"spec29-rev1.2\";"), "header and CFG name spec 29 Rev 1.2");
		Check(code.Contains("public _PS_03_ConfirmedFailedBreak(object _ctx) : base(_ctx)") && code.Contains("[IOGMode(IOGMode.Disabled)]"), "class kept, IOG disabled");
		Check(code.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "M-PORT: PortfolioFamily = PS (section 6)");
		Check(!Regex.IsMatch(code, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bentryGateNeeds\(|\bsandboxBook\(|\bRestingEntry\b|\bm_resting\b|\bhonorExit\(|\blbBar\(|\brequireRing\(|\bringAgo\(|\brollSkip\(|\bflatByExchangeHhmm\("),
			"rebuild: the port's Gate, ExitMode EGxPreset, honorExit, hostGate / entryCutoff, sandboxBook / RestingEntry, rollSkip, the Data1 ring and flatByExchangeHhmm are gone (section 12)");
		Check(!code.Contains("[Obsolete") && !Regex.IsMatch(code, @"\bESandbox\w*|\bScaleQty\b"), "clean API: no [Obsolete] members, no sandbox-era sizing enums");
		Check(!Regex.IsMatch(code, @"Enum\.Parse|Enum\.TryParse|GetProperty\(|GetField\(|GetMethod\(|InvokeMember\("), "typed MultiCharts APIs only: no Enum.Parse by name, no reflection by member name");
		Check(!Regex.IsMatch(code, @"\bIsRth\(\)") && !code.Contains("averageTrueRange(") && !code.Contains("% 5"), "RTH by ET close time (no IsRth()); ATR5 from Data2, no averageTrueRange(); no 5-minute aggregation from Data1");
		Check(src.Contains("// Chart: Data1 = 1-minute. Data2 = 5-minute. Data3 = 1-day (AdvDataStream)."), "header section 8: Data2 = 5-minute, Data3 = 1-day");
		Check(!Regex.IsMatch(code, @"\$""") && !Regex.IsMatch(code, @"\?\?=|\bis not null\b|switch\s*\{|\bnew\(\)|\brecord\s+\w+\s*[({]|\binit;"), "C# 7.3: no interpolated strings or later language features");

		// Create (sections 3, 5, 7).
		string create = Between(code, "protected override void Create()", "protected override void StartCalc()");
		Check(create.Contains("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;") && create.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;"), "Create: Own RTH profile and the roll table");
		Check(create.Contains("PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;"), "Create: PRICEACTION on Data2");
		Check(create.Contains("EventConfig.enabled = true;") && create.Contains("EventConfig.blackoutTier = EEventTier.T1;") && create.Contains("EventConfig.blackoutPreMin = 2;") && create.Contains("EventConfig.blackoutPostMin = 10;") && create.Contains("EventConfig.blackoutFlatten = false;"),
			"Create: the event calendar on, tier-1 blackout -2/+10, no flatten (section 7)");
		Check(create.Contains("GxOrderPrefix = \"PS03\"; createGxOrders();") && Count(code, "OrderCreator.") == 2
			&& create.Contains("m_leStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, \"PS03LE\", EOrderAction.Buy));")
			&& create.Contains("m_seStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, \"PS03SE\", EOrderAction.SellShort));"), "Create: PS03LE / PS03SE stop entries only; GX owns every exit order");
		Check(!code.Contains("NeedsDaily = true") && !code.Contains("DailyConfig.dataStream"), "M-DAILY not used (section 3): NeedsDaily stays false, DailyConfig.dataStream left alone");

		// StartCalc: sizerNeeds first; PRICEACTION and the Own RTH source re-applied before base.StartCalc; ensureFloor at startup; input validation.
		string start = Between(code, "protected override void StartCalc()", "private void resetRun()");
		int iSizer = start.IndexOf("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));", StringComparison.Ordinal), iBase = start.IndexOf("base.StartCalc();", StringComparison.Ordinal);
		Check(iSizer > 0 && iSizer < start.IndexOf("PriceActionConfig", StringComparison.Ordinal) && start.IndexOf("PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;", StringComparison.Ordinal) < iBase
			&& start.IndexOf("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;", StringComparison.Ordinal) < iBase, "StartCalc: sizerNeeds first, PRICEACTION Data2 and Own RTH re-applied before base.StartCalc");
		Check(start.IndexOf("resetRun();", StringComparison.Ordinal) > iBase && start.IndexOf("ensureFloor();", StringComparison.Ordinal) > start.IndexOf("resetRun();", StringComparison.Ordinal) && start.Contains("_Ps03Rules.InputProblems(") && start.Contains("m_invalid = true;"),
			"StartCalc: resetRun, ensureFloor at startup (the no-cost-row Warning once), invalid inputs log an Error and trade nothing");
		Check(start.Contains("if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;"), "StartCalc: roll detection off on a non-futures symbol");

		// The cost floor (Ettienne 2026-12-20): optionalCostFloor(1) once per run behind m_floorResolved, reset in resetRun; no requireCostFloor bypass.
		Check(Count(code, "optionalCostFloor(1)") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Between(code, "private void resetRun()", "private void resetTrade()").Contains("m_floorResolved = false;"),
			"cost floor: optionalCostFloor(1) resolved once per run (m_floorResolved, reset in resetRun)");
		Check(code.Contains("_Ps03Rules.Widen(side, trigger, structural, m_floorTicks * tick)") && code.Contains("mkt.FloorTicks = m_floorTicks;"), "cost floor: the widening uses the stored m_floorTicks (never optionalCostFloor on every widen)");

		// Inputs and defaults (section 8.1): Long / Short pairs, nested enums, 0..1 fractions.
		foreach (string inp in new[] { "int NoEntryMinutesBeforeFlat", "ESide Side", "ETarget Target", "double T1ScalePct", "double DeltaAtrLong", "double DeltaAtrShort", "int DeltaMinTicksLong", "int DeltaMinTicksShort",
			"int MaxClosesBeyondLong", "int MaxClosesBeyondShort", "int InsideClosesLong", "int InsideClosesShort", "int EntryValidBarsLong", "int EntryValidBarsShort", "int StopBufferTicksLong", "int StopBufferTicksShort",
			"int TargetOffsetTicksLong", "int TargetOffsetTicksShort", "int NewsExitMinutes", "ESizingMode SizingMode", "double AllocationPct", "double RiskPct", "double MaxAdvPct", "int FixedContracts", "int AdvDataStream" })
			Check(code.Contains("[Input] public " + inp + " { get; set; }"), "input: " + inp);
		Check(Regex.Matches(code, @"\[Input\] public ").Count == 25, "inputs: exactly 25 native [Input] properties (no Gate / ExitMode)");
		Check(code.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && code.Contains("public enum ETarget { PocThenEdge, Poc, OppositeEdge }"), "nested typed enums ESide / ETarget");
		Check(code.Contains("RiskPct = _PortSize.RiskPctDefault;") && code.Contains("T1ScalePct = 0.5;") && !Regex.IsMatch(code, @"/\s*100\b"), "fractions 0..1: RiskPct shared default, T1ScalePct 0.5, no /100 formulas");
		foreach (string inp in new[] { "Side", "Target", "T1ScalePct", "DeltaAtrLong", "DeltaAtrShort", "DeltaMinTicksLong", "DeltaMinTicksShort", "MaxClosesBeyondLong", "MaxClosesBeyondShort", "InsideClosesLong", "InsideClosesShort",
			"EntryValidBarsLong", "EntryValidBarsShort", "StopBufferTicksLong", "StopBufferTicksShort", "TargetOffsetTicksLong", "TargetOffsetTicksShort", "NewsExitMinutes", "NoEntryMinutesBeforeFlat" })
		{
			Match hm = Regex.Match(src, @"// Input: " + inp + @"\n");
			string blk = hm.Success ? src.Substring(hm.Index, Math.Min(1600, src.Length - hm.Index)) : "";
			Match nx = Regex.Match(blk, @"\n//\n"); if (nx.Success) blk = blk.Substring(0, nx.Index);
			Check(hm.Success && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"),
				"header section 17: " + inp + " has all seven fields with an explicit Range");
		}

		// Intra-bar order (section 4): day reset -> GxMinutesToNews -> exitBar -> fill check -> Data2 guard -> new-bar flag -> setup.
		string calc = Between(code, "protected override void CalcBar()", "private bool readData2()");
		int cStatus = calc.IndexOf("if (Bars.Status != EBarState.Close) return;", StringComparison.Ordinal), cRoll = calc.IndexOf("if (m_day.Roll(day)) newDay();", StringComparison.Ordinal),
			cNews = calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), cExit = calc.IndexOf("exitBar();", StringComparison.Ordinal),
			cFill = calc.IndexOf("if (m_armed && !GxArmed) { m_armed = false; m_restQty = 0; m_day.Cancel(); return; }", StringComparison.Ordinal),
			cD2 = calc.IndexOf("if (!IsExist(2)) { logMissingData(\"Data2\"); return; }", StringComparison.Ordinal), cNew = calc.IndexOf("bool new5 = readData2();", StringComparison.Ordinal),
			cSetup = calc.IndexOf("setupBar(day, et, closeEt, new5);", StringComparison.Ordinal);
		Check(cStatus > 0 && cRoll > cStatus && cNews > cRoll && cExit > cNews && cFill > cExit && cD2 > cFill && cNew > cD2 && cSetup > cNew,
			"intra-bar order: closed bar, day reset (I7), GxMinutesToNews, exitBar, same-bar fill-and-stop, Data2 guard, one new-bar flag, setup");
		Check(Regex.Matches(calc, @"HtfClosedBar\(").Count == 0 && code.IndexOf("HtfClosedBar(", StringComparison.Ordinal) > iCls, "no HtfClosedBar(2, ...) read in CalcBar before the Data2 guard");
		Check(Between(code, "private void newDay()", "private void setupBar(").Contains("if (m_armed && GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();"), "day reset: a stop pending from the prior day is disarmed and never resent");

		// The level bar (section 4 step 1, section 3): PriorRthProfile with the direct splice test.
		string level = Between(code, "private void readLevel(DateTime day)", "private void updateEpisodes(");
		Check(level.Contains("prior = PriorRthProfile();") && level.Contains("bool crosses = prior != null && (prior.crossesRoll || profileCrossesRoll(prior));") && level.Contains("_Ps03Rules.LevelCheck(") && level.Contains(" LEVEL day("),
			"level: PriorRthProfile, prior.crossesRoll || profileCrossesRoll(prior) (PriorRthProfile never stamps crossesRoll), one LEVEL line per session");
		Check(code.Contains("if (!_Ps03Rules.LevelBar(IsRthValueBarEt(et), closeEt)) return;"), "level bar: the first RTH value bar after 09:30 by ET close");
		Check(code.Contains("bool rth5 = new5 && tradingDayKey(m_t5) == day && _Ps03Rules.Rth5(et5);"), "5-minute bars: today's RTH bars by ET close only");

		// ATR5 (section 3): 14 closed 5-minute true ranges through HtfClosedBar(2, k), the contiguity rule in _Ps03Rules.MeanTrueRange.
		string atr = Between(code, "private double atr5()", "private void newPivots(");
		Check(atr.Contains("HtfClosedBar(SignalDs, k,") && atr.Contains("_Ps03Rules.MeanTrueRange(t, h, l, c, n)") && atr.Contains("return double.NaN;"), "ATR5: closed Data2 bars, the halt / missing-bar rule, NaN in warm-up");

		// Pivots (section 4 step 5): PRICEACTION commits consumed once; typed EPivotLabel mapping.
		Check(code.Contains("if (pa == null || !pa.IsWarm || pa.LastBarTime == m_paSeen) return;") && code.Contains("if (pa.NewPivotHigh) high = pa.LastHigh(0);") && code.Contains("if (pa.NewPivotLow) low = pa.LastLow(0);")
			&& code.Contains("pv.label == EPivotLabel.HL ? EPs03PivotLabel.HL : pv.label == EPivotLabel.LH ? EPs03PivotLabel.LH : EPs03PivotLabel.Other"), "pivots: one read per PRICEACTION commit, layer 0, typed EPivotLabel");
		string offer = Between(code, "private void offerPivot(", "private bool confirmingBar(");
		int oUsed = offer.IndexOf("if (m_day.Used)", StringComparison.Ordinal), oBlock = offer.IndexOf("_Ps03Rules.OpeningBlock(closeEt)", StringComparison.Ordinal), oConf = offer.IndexOf("confirmingBar(pv.confirmTime,", StringComparison.Ordinal), oArm = offer.IndexOf("armStop(", StringComparison.Ordinal);
		Check(offer.Contains("if (!ep.Active || !ep.Confirmed") && oUsed > 0 && oBlock > oUsed && oConf > oBlock && oArm > oConf && !offer.Contains("m_day.Spend()") && !offer.Contains("m_day.Cancel()"),
			"pivot offer: only while confirmed; attempt-used, then the 09:45 block and no-confirm-bar without using the attempt, then the arm");
		Check(code.Contains("for (int k = 0; k <= _Ps03Rules.ConfirmSearchMax; k++)") && code.Contains("if (tk == t) { high = hk; low = lk; ago = k; return true; }"), "confirming bar: the Data2 bar whose time equals p.confirmTime, k <= 12");

		// The arm (section 4 steps 6-8): side-off uses the attempt (I6), gates, trigger-passed on the current Data1 close (R1), no-target, stop-beyond-entry, sizer.
		string arm = Between(code, "private void armStop(", "private void pendingBar(");
		int aSide = arm.IndexOf("if (sideOff(side)) { m_day.Spend();", StringComparison.Ordinal), aGate = arm.IndexOf("if (g != null) { m_day.Spend();", StringComparison.Ordinal),
			aTrig = arm.IndexOf("if (_Ps03Rules.TriggerPassed(side, Bars.Close[0], trigger)) { m_day.Spend();", StringComparison.Ordinal), aTgt = arm.IndexOf("if (!_Ps03Rules.TargetsOk(mode, side, t1, final, trigger, tick)) { m_day.Spend();", StringComparison.Ordinal),
			aStop = arm.IndexOf("if (!_Ps03Rules.StopOk(side, trigger, structural, tick)) { m_day.Spend();", StringComparison.Ordinal), aSize = arm.IndexOf("int q = proposeSize(side, trigger, structural, widened);", StringComparison.Ordinal),
			aArm = arm.IndexOf("m_day.Arm(side, trigger, structural, extreme, t1, final);", StringComparison.Ordinal), aSend = arm.IndexOf("if (!sendStop(q)) return;", StringComparison.Ordinal);
		Check(aSide > 0 && aGate > aSide && aTrig > aGate && aTgt > aTrig && aStop > aTgt && aSize > aStop && aArm > aSize && aSend > aArm, "arm: side-off, gates, trigger-passed, no-target, stop-beyond-entry (each uses the attempt), sizer, Arm, first Send");
		Check(arm.Contains("if (q < 1) { m_day.Cancel(); sizeZero(side, trigger, widened);") && arm.Contains("signal(side, trigger, double.NaN, ctx, false)") && arm.Contains(" SIGNAL side("), "arm: size-0 skip with risk$; logSignal for every arm, traded or skipped");
		Check(code.Contains("double trigger = roundPx(EPriceRole.StopEntry, lng, _Ps03Rules.Trigger(side, h, l, tick));") && code.Contains("_Ps03Rules.StructuralStop(side, extreme, side > 0 ? StopBufferTicksLong : StopBufferTicksShort, tick)"), "arm: trigger 1 tick beyond the confirming bar; stop beyond the frozen poke extreme");

		// Pending lifecycle (section 5).
		string pend = Between(code, "private void pendingBar(", "private bool sendStop(");
		Check(pend.Contains("_Ps03Rules.PendingCancel(side, m_c5, m_h5, m_l5, m_day.Vah, m_day.Val, m_day.Extreme)") && pend.Contains("cancelPending(\"expired\"") && pend.Contains("_Ps03Rules.Expired(m_day.BarsSinceSend, valid)")
			&& pend.Contains("string g = gateKey(day);") && pend.Contains("int q = proposeSize(side, m_day.Trigger, m_day.Stop, m_pWidened);") && pend.Contains("sendStop(q);"),
			"pending: back-beyond / new-extreme / expired on the new RTH 5-minute bar, the gates and proposeSize on every resend bar");
		string send = Between(code, "private bool sendStop(", "private void cancelPending(");
		Check(send.Contains("if (q != m_restQty || !GxArmed)") && send.Contains("exitPlan(side > 0, trigger, m_day.Stop, q, market(m_day.Stop), name)") && send.Contains("(entryOpen() ? m_leStp : null)?.Send(trigger, q);") && send.Contains("(entryOpen() ? m_seStp : null)?.Send(trigger, q);"),
			"send: exitPlan whenever q changed or GX is not armed, in the same CalcBar as the Send; every entry through entryOpen()");
		Check(Between(code, "private void cancelPending(", "private bool rollDay(").Contains("if (GxArmed) exitDisarm();"), "cancel: exitDisarm when GxArmed on every cancel path");
		Check(Regex.Matches(code, @"(?<![\w.?])m_(le|se)Stp\.Send\(").Count == 0, "every entry Send goes through entryOpen()");
		Check(code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "entry cut-off: the own-entry entryOpen() pattern");

		// Gates (section 4 step 7).
		string gate = Between(code, "private string gateKey(DateTime day)", "private string gateDetail(");
		Check(code.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }") && gate.Contains("if (rollDay(day)) return \"roll-window\";") && gate.Contains("if (EventBlackout) return \"event-blackout\";")
			&& gate.Contains("if (newsWindow()) return \"news\";") && gate.Contains("if (!entryOpen()) return \"entry-cutoff\";"), "gates: roll window, EventBlackout, the news window, the entry cut-off");
		Check(code.Contains("return !double.IsNaN(m) && m > 0 && m < NewsExitMinutes + barMinutes(1);") && code.Contains("e.MinutesTo(EEventTier.T1)"), "news window: 0 < minutesTo(T1) < NewsExitMinutes + bar minutes");

		// GX (section 5).
		string gxc = Between(code, "private void configureGx(", "private ExitMarket market(");
		foreach (string s in new[] { "GxConfig.InitialStop = EInitialStop.EntryProvided;", "GxConfig.BreakEven = EBreakEven.Off;", "GxConfig.TrailMode = ETrailMode.None;", "GxConfig.T1Mode = ET1Mode.Trigger;", "GxConfig.T1Unit = ETriggerUnit.Points;",
			"GxConfig.FinalTargetUnit = ETriggerUnit.Points;", "GxConfig.TargetMode = ETargetMode.ScaleOutThenRunner;", "GxConfig.T1Value = Math.Abs(t1 - plannedEntry);", "GxConfig.T1ScalePct = T1ScalePct;",
			"GxConfig.FinalTargetValue = Math.Abs(final - plannedEntry);", "GxConfig.TargetMode = ETargetMode.SingleTarget; GxConfig.T1Value = 0;", "GxConfig.SessionExit = ESessionExit.FlatBy;", "GxConfig.FlatByHHMM = -1;",
			"GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;", "GxConfig.MaxHoldDays = 0;", "GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;", "GxConfig.NewsExitMinutes = NewsExitMinutes;" })
			Check(gxc.Contains(s), "GX: " + s);
		Check(code.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);") && code.Contains("mkt.SignalLow = m_sigLow; mkt.SignalHigh = m_sigHigh;"), "GX market: Data1 bar minutes, the confirming 5-minute bar as the signal bar");

		// Logging (section 9).
		foreach (string line in new[] { " CFG v(", " LEVEL day(", " POKE side(", " ACCEPTED side(", " CONFIRMED side(", " SIGNAL side(", " ARM ", " EXIT side(" })
			Check(code.Contains(line), "logging: PS-03" + line);
		foreach (string key in new[] { "warmup", "prior-crosses-roll", "accepted", "no-confirm-bar", "trigger-passed", "opening-block", "no-target", "stop-beyond-entry", "back-beyond", "new-extreme", "expired",
			"roll-window", "news", "event-blackout", "side-off", "size-0", "attempt-used", "entry-cutoff" })
			Check(code.Contains("\"" + key + "\""), "skip key: " + key);
		Check(code.Contains("not-lh") && code.Contains("logSkip(ETraceLevel.Verbose, why, what)"), "skip key: not-lh (Verbose)");
		Check(code.Contains("floorTicks(\" + m_floorTicks") && code.Contains("roll(\" + RollDetection") && code.Contains("target(\" + Target") && code.Contains("insideCloses(") && code.Contains("maxClosesBeyond(") && code.Contains("side(\" + Side"),
			"CFG: floorTicks, roll, Target, InsideCloses, MaxClosesBeyond, Side");
		Check(code.Contains("t1Hit(\" + m_t1Hit") && code.Contains("journalArm(name, entry, widened, m_day.Final, ctx);"), "EXIT line with t1Hit; journalArm on every arm");
		Check(Regex.IsMatch(code, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(code, @"\.ToString\(\s*""[hH]{2}:mm"), "time formatting: invariant hh\\:mm with the colon escaped");
		Check(!code.Contains("File.WriteAllText") && !code.Contains("StreamWriter"), "logging goes through the base trace (per-line File.AppendAllText), no private writers");
	}
}
