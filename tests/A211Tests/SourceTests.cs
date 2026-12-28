using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring the off-MC rules cannot run (the cost floor, StartCalc order, the input header,
// typed APIs, the intra-bar order, the attempt rule at the trigger, the entry path, the GX wiring and the logging). Paths are relative to tests/A211Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }
	static int At(string s, string what) { return s.IndexOf(what, StringComparison.Ordinal); }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "A211.cs"));
		string code = Regex.Replace(src, @"//[^\n]*", "");

		// Layout and identity (section 14 item 9).
		int iIf = At(code, "#if !A211_OFFMC"), iRules = At(code, "internal static class _A211Rules"), iLevel = At(code, "internal sealed class _A211Level"), iDay = At(code, "internal sealed class _A211Day"), iCls = At(code, "public class _A2_11_PriorDayVwap : _VolumeProfileFuturesBase");
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iLevel > 0 && iLevel < iIf && iDay > 0 && iDay < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _A211Rules / _A211Level / _A211Day outside #if !A211_OFFMC, _A2_11_PriorDayVwap inside it");
		Check(code.Contains("[IOGMode(IOGMode.Disabled)]") && code.Contains("protected override string PortfolioFamily { get { return \"A2\"; } }"), "IOG disabled, PortfolioFamily A2");
		Check(src.Contains("// Rules version: specs/strategies/35-a2-11-prior-day-vwap-static-acceptance.md Rev 1.3") && code.Contains("private const string RulesVersion = \"spec35-rev1.3\";"), "header and CFG name spec 35 Rev 1.3");
		Check(src.Contains("// Chart: Data1 = 1-minute. Data2 = 15-minute. Data3 = 1-day (AdvDataStream).") && !src.Contains("// Further series: Not applicable") && !src.Contains("CurrentVwap1 (Vwap1Type Session)"), "header section 8: Data3 = 1-day (AdvDataStream); no stale port lines (G9)");

		// Header section 17: seven fields per input, explicit ranges.
		string p17 = Between(src, "// ## 17. Parameters", "// ## 18.");
		foreach (string inp in new[] { "Side", "AcceptBars", "MinTargetRLong / MinTargetRShort", "NewsExitMinutes", "NoEntryMinutesBeforeFlat", "SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream" })
		{
			string blk = Between(p17, "// Input: " + inp + "\n", "// Input: ");
			bool all = blk.Length > 0;
			foreach (string f in new[] { "// Purpose: ", "// Default: ", "// Units: ", "// Range: ", "// Effect: ", "// Interactions: ", "// Fixed or research-tuned: " }) all &= blk.Contains(f);
			string range = Between(blk, "// Range: ", "\n");
			Check(all && range.Length > "// Range: ".Length + 2 && !range.Contains("\u2014"), "header section 17: " + inp + " has the 7 fields and an explicit Range");
		}
		foreach (Match m in Regex.Matches(code, @"\[Input\]\s*public\s+\w+\s+(\w+)\s*\{"))
			Check(p17.Contains(m.Groups[1].Value), "header section 17 documents the input " + m.Groups[1].Value);

		// Typed APIs and clean code.
		Check(!code.Contains("Enum.Parse") && !code.Contains("GetProperty(") && !code.Contains("GetMethod(") && !code.Contains("GetField(") && !code.Contains("[Obsolete"), "typed MultiCharts APIs only (no Enum.Parse / reflection), no Obsolete members");
		Check(!Regex.IsMatch(code, @"Math\.Min\(\s*q\s*,") && !code.Contains("MaxContracts") && !code.Contains("Cfg.contracts"), "no arbitrary position-size cap (the #159 sizer only)");
		Check(Regex.IsMatch(code, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(code, @"\.ToString\(\s*""[hH]{2}:mm") && !Regex.IsMatch(code, @"\$"""), "colon escaped in TimeSpan hh:mm, no interpolation (C# 7.3)");
		Check(!code.Contains("IsRth()"), "RTH by ET close time, never IsRth() (Batch 6 B1)");

		// Cost floor (Ettienne 2026-12-20): one optionalCostFloor(1) call site behind m_floorResolved, resolved after the run reset in StartCalc.
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && !code.Contains("requireCostFloor("), "cost floor: optionalCostFloor(1) resolved once per run (one call site)");
		Check(Regex.IsMatch(code, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);") && Between(code, "private void resetRun()", "}").Contains("m_floorResolved = false;"), "cost floor: reset in resetRun, resolved at startup (one no-cost-row Warning)");

		// StartCalc order.
		string sc = Between(code, "protected override void StartCalc()", "private void resetRun()");
		int iSizer = At(sc, "sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));"), iBase = At(sc, "base.StartCalc();");
		Check(iSizer >= 0 && iSizer < At(sc, "if (!isFuturesCategory") && iBase > 0, "StartCalc: sizerNeeds is the first statement");
		Check(At(sc, "NeedsDaily = false;") < iBase && At(sc, "DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;") < iBase && At(sc, "HtfStreams = new[] { 2 };") < iBase && At(sc, "m_wasComplete = false;") < iBase,
			"StartCalc: NeedsDaily = false, Own RTH, HtfStreams Data2 and m_wasComplete = false before base.StartCalc");
		Check(Between(code, "private void resetRun()", "private void resetTrade()").Contains("m_wasComplete = false; m_level.Clear(); m_day.Reset();"), "run reset clears the pdVWAP latch, m_wasComplete and the day (5-minute / 15-minute) state");
		Check(sc.Contains("Enum.IsDefined(typeof(ESide), Side)") && sc.Contains("Enum.IsDefined(typeof(EAcceptBars), AcceptBars)") && sc.Contains("m_invalid = true;"), "StartCalc validates the enum inputs (no trades when invalid)");

		// Create.
		string cr = Between(code, "protected override void Create()", "protected override void StartCalc()");
		Check(cr.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;") && cr.Contains("NeedsDaily = false;") && cr.Contains("GxOrderPrefix = \"A211\"; createGxOrders();")
			&& cr.Contains("EventConfig.enabled = true;") && cr.Contains("EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"), "Create: roll table, no M-DAILY, GX prefix A211, the tier-1 event calendar");
		Check(Count(code, "OrderCreator.") == 2 && cr.Contains("Contracts.UserSpecified, \"A211LE\", EOrderAction.Buy") && cr.Contains("Contracts.UserSpecified, \"A211SE\", EOrderAction.SellShort"), "orders: A211LE / A211SE market only, no host exit orders");

		// Intra-bar order (section 4).
		string cb = Between(code, "protected override void CalcBar()", "private void latchPd(");
		int o0 = At(cb, "if (m_day.Roll(day)) newDay();"), oRoll = At(cb, "if (rollOn(1) || rollResetOn(1)) m_day.MarkRoll();"), o1 = At(cb, "m_day.AddVwapBar("), o1b = At(cb, "m_day.Add5("), oLatch = At(cb, "latchPd(day);"),
			oInv = At(cb, "else if (GxInvalidate) GxInvalidate = false;"), oNews = At(cb, "GxMinutesToNews = minutesToNews();"), oExit = At(cb, "exitBar();"), oUnf = At(cb, "if (m_sent) { m_sent = false; if (GxArmed) { exitDisarm();"),
			oD2 = At(cb, "if (!IsExist(2)) { logMissingData(\"Data2\"); return; }"), o15 = At(cb, "bool new15 = readData2();"), oSetup = At(cb, "setupBar(day, closeEt, rthBar, new5, new15);");
		Check(o0 > 0 && oRoll > o0 && o1 > oRoll && o1b > o1 && oLatch > o1b && oInv > oLatch && oNews > oInv && oExit == oNews + "GxMinutesToNews = minutesToNews();".Length + 4 && oUnf > oExit && oD2 > oUnf && o15 > oD2 && oSetup > o15,
			"intra-bar order: day reset, roll latch, VWAP / 5-minute builder, pdVWAP latch, GxInvalidate cleared, GxMinutesToNews, exitBar, unfilled disarm, Data2 guard, 15-minute flag, setup");
		Check(cb.Substring(0, oD2).Split(new[] { "return;" }, StringSplitOptions.None).Length == 2, "no early return between the bar-status check and the Data2 guard (the roll latch and the unfilled disarm always run)");
		Check(cb.Contains("bool rthBar = IsRthValueBarEt(et);") && cb.Contains("m_day.AddVwapBar(Bars.High[0], Bars.Low[0], Bars.Close[0], Bars.Volume[0], Bars.FullSymbolData.Current);"), "the VWAP accumulator takes RTH value bars only and records the FullSymbolData bar number (O3)");
		string lp = Between(code, "private void latchPd(DateTime day)", "private bool readData2()");
		Check(lp.Contains("bool complete = s != null && s.rthComplete;") && lp.Contains("if (complete && !m_wasComplete && m_day.SumV > 0 && m_level.Latch(day, m_day.Vwap, m_day.FirstBar)") && lp.Contains("m_wasComplete = complete;"), "pdVWAP latched on the rthComplete edge (the RTH value end)");
		Check(code.Contains("HtfClosedBar(2, 0, out t, out o, out h, out l, out c, out v);") && code.Contains("_A211Rules.Rth15(IsRthValueBarEt(et15), et15.TimeOfDay, m_rthStart, _A211Rules.Data2Minutes)") && code.Contains("tradingDayKey(m_t15) == day"), "15-minute closes through HtfClosedBar(2, ...), today's RTH bars with start >= the RTH start");
		Check(code.Contains("bool hasPd = m_level.UsableOn(day);") && code.Contains("_A211Rules.PdCrossesRoll(ResetBars, m_level.FirstBar, Bars.FullSymbolData.Current)") && code.Contains("bool priorCrosses = prior != null && (prior.crossesRoll || profileCrossesRoll(prior));"),
			"day open: pdVWAP from an earlier day, pd-crosses-roll via ResetBars, prior VAH unusable across a roll (PriorRthProfile() does not stamp crossesRoll)");

		// Trigger: the attempt rule (G11) and the gate order.
		string sb = Between(code, "private void signalBar(DateTime day, TimeSpan closeEt)", "private void marketEntry(");
		int gKeep = At(sb, "if (g != null && !_A211Rules.ConsumesAttempt(g))"), gSpend = At(sb, "m_day.Spend();"), gUsed = At(sb, "if (m_day.Used)"), gOpen = At(sb, "_A211Rules.OpeningBlock(closeEt)");
		Check(gOpen > 0 && gUsed > gOpen && gKeep > gUsed && gSpend > gKeep, "trigger: opening block and attempt-used first, then event-blackout / news keep the attempt, then the attempt is spent (G11)");
		string gk = Between(code, "private string gateKey(int side, DateTime day)", "private string gateDetail(");
		Check(gk.Contains("\"side-off\"") && gk.Contains("if (rollDay(day)) return \"roll-window\";") && gk.Contains("if (EventBlackout) return \"event-blackout\";") && gk.Contains("if (newsWindow()) return \"news\";") && gk.Contains("if (!entryOpen()) return \"entry-cutoff\";"), "gates: side-off, roll-window, event-blackout, news, entry-cutoff");
		Check(code.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1) || m_day.RollSeen; }"), "roll gate IsRollWindow(day) || rollOn(1), latched per trading day");
		Check(At(sb, "StopBeyondEntry(side, entry, structural, tick)") > gSpend && At(sb, "double.IsNaN(target)") > gSpend && At(sb, "_A211Rules.FarEnough(side, entry, widened, target, minR)") > gSpend, "stop-beyond-entry and no-target are checked after the attempt is spent");
		Check(sb.Contains("double minR = side > 0 ? MinTargetRLong : MinTargetRShort;") && sb.Contains("_A211Rules.Widen(side, entry, structural, m_floorTicks * tick)"), "MinTargetR pair keyed by side; the floor from the stored m_floorTicks");

		// Entry path.
		string me = Between(code, "private void marketEntry(", "private void configureGx(");
		int mq = At(me, "int q = proposeSize(side, entry, structural, widened);"), mcfg = At(me, "configureGx(entry, target);"), mplan = At(me, "exitPlan(side > 0, entry, structural, q, market(structural), name);"), msend = At(me, "(entryOpen() ? m_le : null)?.Send(q);");
		Check(mq > 0 && mcfg > mq && mplan > mcfg && msend > mplan && me.Contains("else (entryOpen() ? m_se : null)?.Send(q);") && me.Contains("m_sent = true;") && me.Contains("GxInvalidate = false;"), "entry: proposeSize, configureGx, exitPlan, then the market Send through entryOpen() (q sent)");
		Check(code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }") && !code.Contains("hostGate(") && !code.Contains("entryCutoff(") && !code.Contains("EEntryGate"), "own-entry entryOpen(); no Gate / hostGate / entryCutoff");

		// GX.
		string gx = Between(code, "private void configureGx(", "private ExitMarket market(");
		foreach (string s in new[] { "GxConfig.InitialStop = EInitialStop.EntryProvided;", "GxConfig.TargetMode = ETargetMode.SingleTarget;", "GxConfig.FinalTargetUnit = ETriggerUnit.Points;", "GxConfig.FinalTargetValue = Math.Abs(target - entry);",
			"GxConfig.BreakEven = EBreakEven.Off;", "GxConfig.TrailMode = ETrailMode.None;", "GxConfig.SessionExit = ESessionExit.FlatBy;", "GxConfig.FlatByHHMM = -1;", "GxConfig.MaxHoldDays = 0;",
			"GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;", "GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;", "GxConfig.NewsExitMinutes = NewsExitMinutes;" })
			Check(gx.Contains(s), "GX explicit: " + s);
		Check(code.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);") && !Regex.IsMatch(code, @"\bFlatBy\s*=\s*new\s+TimeSpan"), "GX Data1 bar minutes; the port's FlatBy field dropped (N4)");

		// Logging.
		foreach (string key in new[] { "warmup", "open-not-below", "pd-crosses-roll", "no-target", "stop-beyond-entry", "roll-window", "news", "event-blackout", "side-off", "size-0", "attempt-used", "position-open", "unfilled", "entry-cutoff" })
			Check(code.Contains("\"" + key + "\""), "skip key " + key + " (section 9)");
		foreach (string line in new[] { "ID + \" CFG v(\"", "ID + \" LEVEL day(\"", "ID + \" ACCEPT side(\"", "ID + \" HL side(\"", "ID + \" SIGNAL side(\"", "ID + \" EXIT side(\"", "logSignal(ID, side,", "journalArm(name," })
			Check(code.Contains(line), "log line " + line);
		Check(code.Contains("floorTicks(\" + m_floorTicks") && code.Contains("roll(\" + RollDetection") && code.Contains("acceptBars(\" + AcceptBars") && code.Contains("side(\" + Side"), "CFG reports floorTicks, roll, AcceptBars and Side");
		Check(Regex.Matches(code, @"File\.AppendAllText").Count == 0, "logging goes through the base trace (per-line File.AppendAllText there)");
	}
}
