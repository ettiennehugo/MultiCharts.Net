using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring the off-MC rules cannot run (the cost floor, StartCalc order, the input header,
// typed APIs, the intra-bar order, the attempt rule at the trigger, the entry path, the GX wiring and the logging). Paths are relative to tests/A232Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }
	static int At(string s, string what) { return s.IndexOf(what, StringComparison.Ordinal); }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "A232.cs"));
		string code = Regex.Replace(src, @"//[^\n]*", "");

		// Layout and identity (section 14 item 9).
		int iIf = At(code, "#if !A232_OFFMC"), iRules = At(code, "internal static class _A232Rules"), iLevel = At(code, "internal sealed class _A232Levels"), iDay = At(code, "internal sealed class _A232Day"), iCls = At(code, "public class _A2_32_SigmaMixture : _VolumeProfileFuturesBase");
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iLevel > 0 && iLevel < iIf && iDay > 0 && iDay < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _A232Rules / _A232Levels / _A232Day outside #if !A232_OFFMC, _A2_32_SigmaMixture inside it");
		Check(code.Contains("[IOGMode(IOGMode.Disabled)]") && code.Contains("protected override string PortfolioFamily { get { return \"A2\"; } }"), "IOG disabled, PortfolioFamily A2");
		Check(src.Contains("// Rules version: specs/strategies/37-a2-32-sigma-mixture-composite-levels.md Rev 1.2") && code.Contains("private const string RulesVersion = \"spec37-rev1.2\";"), "header and CFG name spec 37 Rev 1.2");
		Check(src.Contains("// Further series: Data2 = 1-day (AdvDataStream).") && !src.Contains("// Further series: Not applicable"), "header section 8: Data2 = 1-day (AdvDataStream)");

		// Header section 17: seven fields per input, explicit ranges.
		string p17 = Between(src, "// ## 17. Parameters", "// ## 18.");
		foreach (string inp in new[] { "Side", "StopAtrLong / StopAtrShort", "MinTargetRLong / MinTargetRShort", "NewsExitMinutes", "NoEntryMinutesBeforeFlat", "SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream" })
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
		Check(At(sc, "NeedsDaily = true; DailyConfig.dataStream = 2;") >= 0 && At(sc, "NeedsDaily = true; DailyConfig.dataStream = 2;") < iBase && At(sc, "ProfileStats.enabled = true;") >= 0 && At(sc, "ProfileStats.enabled = true;") < iBase,
			"StartCalc: NeedsDaily = true, DailyConfig.dataStream = 2 and ProfileStats on before base.StartCalc (G11)");
		string rr = Between(code, "private void resetRun()", "private void resetTrade()");
		Check(rr.Contains("m_rollLatch.Clear();") && rr.Contains("m_day.Reset();") && rr.Contains("m_atr.Clear();") && rr.Contains("m_levels.Clear();") && rr.Contains("m_gmm = new _GmmProfileTracker(tickSize());"), "run reset clears the roll latch, the day, the ATR and the levels, and recreates the tracker");
		Check(sc.Contains("Enum.IsDefined(typeof(ESide), Side)") && sc.Contains("m_invalid = true;"), "StartCalc validates the Side input (no trades when invalid)");

		// Create.
		string cr = Between(code, "protected override void Create()", "protected override void StartCalc()");
		Check(cr.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;") && cr.Contains("NeedsDaily = true; DailyConfig.dataStream = 2;") && cr.Contains("ProfileStats.enabled = true;") && cr.Contains("GxOrderPrefix = \"A232\"; createGxOrders();")
			&& cr.Contains("EventConfig.enabled = true;") && cr.Contains("EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"), "Create: roll table, ProfileStats, daily series Data2, GX prefix A232, the tier-1 event calendar");
		Check(Count(code, "OrderCreator.") == 2 && cr.Contains("Contracts.UserSpecified, \"A232LE\", EOrderAction.Buy") && cr.Contains("Contracts.UserSpecified, \"A232SE\", EOrderAction.SellShort")
			&& !code.Contains("hostGate(") && !code.Contains("entryCutoff(") && !code.Contains("sandboxBook(") && !code.Contains("RestingEntry") && !code.Contains("sized(") && !code.Contains("A232FLX") && !code.Contains("ScaleOutThenRunner"), "orders: A232LE / A232SE market only, no host exit orders; port machinery dropped");

		// Intra-bar order (section 4).
		string cb = Between(code, "protected override void CalcBar()", "private void feedTracker(");
		int o0 = At(cb, "if (m_day.Roll(day))"), oRoll = At(cb, "m_rollLatch.Observe(rollResetOn(1));"), oFeed = At(cb, "feedTracker(day);"),
			oInv = At(cb, "else if (GxInvalidate) GxInvalidate = false;"), oNews = At(cb, "GxMinutesToNews = minutesToNews();"), oExit = At(cb, "exitBar();"), oUnf = At(cb, "if (m_sent) { m_sent = false; if (GxArmed) { exitDisarm();"),
			oEarly = At(cb, "if (!counted15 || m_invalid) return;"), oSetup = At(cb, "fifteenClose(day, closeEt, Bars.Close[0], pos);");
		Check(o0 > 0 && oRoll > o0 && oFeed > oRoll && oInv > oFeed && oNews > oInv && oExit > oNews && oUnf > oExit && oEarly > oUnf && oSetup > oEarly,
			"intra-bar order: day reset, roll latch (0a) before the feed, GxInvalidate cleared when flat, GxMinutesToNews, exitBar, unfilled disarm, early return, 15-minute setup");
		Check(cb.Substring(0, oEarly).Split(new[] { "return;" }, StringSplitOptions.None).Length == 2, "no early return between the bar-status check and the 15-minute check (the roll latch and the unfilled disarm always run)");
		Check(cb.Contains("bool rthBar = IsRthValueBarEt(et);") && cb.Contains("DateTime day = GlobexDate(Bars.Time[0]);") && cb.Contains("et.Minute % 15 != 0"), "RTH by ET close time; the day is the Globex date; 15-minute closes from Data1");
		Check(code.Contains("_A232Rules.RthBar(rthBar, closeEt, m_rthStart, _A232Rules.FifteenMinutes)"), "a 15-minute bar counts only when its start is at or after the RTH start");
		// Trigger: the attempt rule and the gate order.
		string sb = Between(code, "private void signalBar(", "private void marketEntry(");
		int gUsed = At(sb, "if (m_day.Used)"), gPos = At(sb, "position-open"), gKeep = At(sb, "if (g != null && !_A232Rules.ConsumesAttempt(g))"), gAtr = At(sb, "if (double.IsNaN(atr))"), gSpend = At(sb, "m_day.Spend();");
		Check(gUsed > 0 && gPos > gUsed && gKeep > gPos && gAtr > gKeep && gSpend > gAtr, "signal: attempt-used, position-open, the keeping gates and ATR warmup before the attempt is spent");
		Check(At(sb, "_A232Rules.StopBeyondEntry(side, entry, widened, tick)") > gSpend && At(sb, "_A232Rules.FarEnough(side, entry, widened, target, minR)") > gSpend, "stop-beyond-entry and no-target (against the widened stop) after the attempt is spent");
		Check(sb.Contains("double minR = side > 0 ? MinTargetRLong : MinTargetRShort;") && sb.Contains("side > 0 ? StopAtrLong : StopAtrShort") && sb.Contains("_A232Rules.Widen(side, entry, structural, m_floorTicks * tick)"), "Long / Short pairs keyed by side; the floor from the stored m_floorTicks");
		string gk = Between(code, "private string gateKey(int side, DateTime day)", "private string gateDetail(");
		Check(gk.Contains("\"side-off\"") && gk.Contains("if (rollDay(day)) return \"roll-window\";") && gk.Contains("if (EventBlackout) return \"event-blackout\";") && gk.Contains("if (newsWindow()) return \"news\";") && gk.Contains("if (!entryOpen()) return \"entry-cutoff\";"), "gates: side-off, roll-window, event-blackout, news, entry-cutoff");
		Check(code.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }"), "roll gate IsRollWindow(day) || rollOn(1)");
		string fc = Between(code, "private void fifteenClose(", "private bool rollDay(");
		Check(fc.Contains("if (up == EA232Step.Signal) { signalBar(+1,") && fc.Contains("if (dn == EA232Step.Signal) signalBar(-1,"), "long and short signals on the 15-minute close");
		Check(fc.Contains("logSkip(m_levels.Key,"), "no levels today: the mapped skip key (warmup / insufficient-window / fit-failed)");
		string fd = Between(code, "private void feedTracker(DateTime day)", "private void newDay()");
		Check(fd.Contains("!s.rthComplete || m_day.Fed") && fd.Contains("bool roll = m_rollLatch.TakeForFeed();") && fd.Contains("m_gmm.OnSessionClose(day, bars, roll);") && fd.Contains("m_gmm.Levels();") && fd.Contains("SessionBars(day, true)"),
			"tracker fed once at the RTH value end with the latched roll flag, then Levels()");
		Check(!Between(code, "private void newDay()", "private EA232SideRule").Contains("m_rollLatch"), "the day reset does not clear the roll latch");
		Check(code.Contains("priorVwap + (mu[i] + sd[i]) * sigmaHat") && code.Contains("priorVwap + (mu[i] - sd[i]) * sigmaHat") && code.Contains("r.mix.sd"), "component edges from mix.sd (section 3)");
		// Entry path.
		string me = Between(code, "private void marketEntry(", "private void configureGx(");
		int mq = At(me, "m_q = proposeSize(side, entry, structural, widened);"), mcfg = At(me, "configureGx(entry, target);"), mplan = At(me, "exitPlan(side > 0, entry, structural, m_q, mkt, name);"), msend = At(me, "(entryOpen() ? m_le : null)?.Send(m_q);");
		Check(mq > 0 && mcfg > mq && mplan > mcfg && msend > mplan && me.Contains("else (entryOpen() ? m_se : null)?.Send(m_q);") && me.Contains("m_sent = true;") && me.Contains("GxInvalidate = false;"), "entry: proposeSize, configureGx, exitPlan, then the market Send through entryOpen() (q sent)");
		Check(code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }") && !code.Contains("hostGate(") && !code.Contains("entryCutoff(") && !code.Contains("EEntryGate"), "own-entry entryOpen(); no Gate / hostGate / entryCutoff");

		// GX.
		string gx = Between(code, "private void configureGx(", "private ExitMarket market(");
		foreach (string s in new[] { "GxConfig.InitialStop = EInitialStop.EntryProvided;", "GxConfig.TargetMode = ETargetMode.SingleTarget;", "GxConfig.FinalTargetUnit = ETriggerUnit.Points;", "GxConfig.FinalTargetValue = Math.Abs(target - entry);",
			"GxConfig.BreakEven = EBreakEven.Off;", "GxConfig.TrailMode = ETrailMode.None;", "GxConfig.SessionExit = ESessionExit.FlatBy;", "GxConfig.FlatByHHMM = -1;", "GxConfig.MaxHoldDays = 0;",
			"GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;", "GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;", "GxConfig.NewsExitMinutes = NewsExitMinutes;" })
			Check(gx.Contains(s), "GX explicit: " + s);
		Check(code.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);") && !Regex.IsMatch(code, @"\bFlatBy\s*=\s*new\s+TimeSpan"), "GX Data1 bar minutes; the port's FlatBy field dropped (N4)");

		// Logging.
		foreach (string key in new[] { "warmup", "insufficient-window", "fit-failed", "no-target", "stop-beyond-entry", "roll-window", "news", "event-blackout", "side-off", "size-0", "attempt-used", "position-open", "unfilled", "entry-cutoff" })
			Check(code.Contains("\"" + key + "\""), "skip key " + key + " (section 9)");
		foreach (string line in new[] { "ID + \" CFG v(\"", "ID + \" LEVELS day(\"", "ID + \" SIGNAL side(\"", "ID + \" EXIT side(\"", "logSignal(ID, side,", "journalArm(name," })
			Check(code.Contains(line), "log line " + line);
		Check(code.Contains("floorTicks(\" + m_floorTicks") && code.Contains("roll(\" + RollDetection") && code.Contains("side(\" + Side"), "CFG reports floorTicks, roll, Side");
		Check(Regex.Matches(code, @"File\.AppendAllText").Count == 0, "logging goes through the base trace (per-line File.AppendAllText there)");
	}
}
