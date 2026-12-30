using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring the off-MC rules cannot run (intra-bar order, RTH-open entry, back-below exit,
// roll flatten, cost floor, StartCalc reset, GX, daily stream, week VWAP roll reset, news, logging). Paths are relative to tests/A214Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "A214.cs"));
		string code = Regex.Replace(src, @"//[^\n]*", "");

		int iIf = code.IndexOf("#if !A214_OFFMC", StringComparison.Ordinal), iRules = code.IndexOf("internal static class _A214Rules", StringComparison.Ordinal), iSetup = code.IndexOf("internal sealed class _A214Setup", StringComparison.Ordinal), iCls = code.IndexOf("public class _A2_14_WeeklyAvwapReclaim : _VolumeProfileFuturesBase", StringComparison.Ordinal);
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iSetup > 0 && iSetup < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _A214Rules / _A214Setup outside #if !A214_OFFMC, the strategy class inside it");
		Check(code.Contains("[IOGMode(IOGMode.Disabled)]") && code.Contains("protected override string PortfolioFamily { get { return \"AV\"; } }"), "IOG disabled; PortfolioFamily = AV");
		Check(!code.Contains("[Obsolete") && !code.Contains("Enum.Parse") && !code.Contains("GetMethod(") && !code.Contains("GetProperty(") && !Regex.IsMatch(code, @"\$\"""), "no Obsolete members, no Enum.Parse / reflection, no interpolated strings");
		Check(!Regex.IsMatch(code, @"\bhostGate\(|\bentryCutoff\(|\bsandboxBook\(|\brequireCostFloor\(") && !code.Contains("NoEntryMinutesBeforeFlat"), "no hostGate / entryCutoff / sandboxBook / requireCostFloor; no NoEntryMinutesBeforeFlat (overnightOwn)");

		// cost floor
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }"), "cost floor: optionalCostFloor(1) once per run");
		string reset = Between(code, "private void resetRun()", "private void resetTrade()");
		Check(reset.Contains("m_floorResolved = false;") && reset.Contains("m_setup.Reset();"), "resetRun resets the floor flag and the setup");

		// StartCalc
		string start = Between(code, "protected override void StartCalc()", "private void resetRun()");
		Check(start.Substring(start.IndexOf('{') + 1).TrimStart().StartsWith("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));", StringComparison.Ordinal), "StartCalc: sizerNeeds first");
		Check(start.Contains("m_closes.Clear();"), "StartCalc clears m_closes (recalc reuse)");
		int ds = start.IndexOf("DailyConfig.dataStream = 2;", StringComparison.Ordinal), vr = start.IndexOf("VwapConfig.resetPeriodSlotsOnRoll = true;", StringComparison.Ordinal), bs = start.IndexOf("base.StartCalc();", StringComparison.Ordinal);
		Check(ds > 0 && vr > 0 && bs > ds && bs > vr && start.Contains("NeedsDaily = true;") && start.Contains("DailyConfig.atrLength = 20;") && start.Contains("DailyConfig.atrRestartOnRoll = false;"),
			"StartCalc: NeedsDaily, DailyConfig.dataStream = 2, atrLength 20, atrRestartOnRoll false and the week VWAP roll reset re-applied before base.StartCalc");
		Check(start.Contains("if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;"), "StartCalc: roll detection Off on a non-futures symbol");
		Check(start.Contains("DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);"), "StartCalc: DVP journals Verbose before base.StartCalc");

		// Create
		string create = Between(code, "protected override void Create()", "protected override void StartCalc()");
		Check(create.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;"), "Create: Table roll detection from the profile");
		Check(create.Contains("Vwap1Type = EVwapType.Week; Vwap1DataStream = 1;") && create.Contains("VwapConfig.resetPeriodSlotsOnRoll = true;"), "Create: week VWAP on Data1, reset at a roll");
		Check(create.Contains("DailyConfig.dataStream = 2;"), "Create: DailyConfig.dataStream = 2");
		Check(create.Contains("GxOrderPrefix = \"A214\"; createGxOrders();"), "Create: GX orders with prefix A214");
		Check(create.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"), "Create: tier-1 event calendar enabled");
		Check(Count(code, "OrderCreator.") == 1 && create.Contains("\"A214LE\", EOrderAction.Buy") && !Regex.IsMatch(code, @"""A214(LS|LT|LX|LF)"""), "orders: only A214LE; no host exit orders");

		// inputs
		Check(code.Contains("public enum EDaysBelow { Two, Three }") && code.Contains("DaysBelow = EDaysBelow.Two; StopAtrBuffer = 0.1; TargetR = 2.0; MaxHoldSessions = 6;"), "inputs: DaysBelow Two, StopAtrBuffer 0.1, TargetR 2.0, MaxHoldSessions 6");
		Check(code.Contains("RiskPct = _PortSize.RiskPctDefault;") && code.Contains("AdvDataStream = _PortSize.AdvDataStreamDefault;"), "sizer defaults from _PortSize");
		foreach (string inp in new[] { "DaysBelow", "StopAtrBuffer", "TargetR", "MaxHoldSessions", "SizingMode", "AllocationPct", "RiskPct", "MaxAdvPct", "FixedContracts", "AdvDataStream" })
		{
			Match blk = Regex.Match(src, @"// Input: [^\n]*\b" + inp + @"\b[^\n]*\r?\n((?://.*\r?\n){7})");
			bool ok = blk.Success;
			if (ok) foreach (string f in new[] { "Purpose:", "Default:", "Units:", "Range:", "Effect:", "Interactions:", "Fixed or research-tuned:" }) ok &= blk.Groups[1].Value.Contains("// " + f);
			Check(ok && blk.Success && !blk.Groups[1].Value.Contains("\u2014"), "header section 17: " + inp + " has the 7 fields with no em dash");
		}

		// CalcBar intra-bar order
		string calc = Between(code, "protected override void CalcBar()", "private static string dayText");
		Check(calc.Contains("if (Bars.Status != EBarState.Close) return;"), "CalcBar: closed bars only");
		Check(calc.Contains("DateTime day = GlobexDate(Bars.Time[0]);") && calc.Contains("if (m_hasDay) dailyClose(pos);"), "CalcBar: dailyClose on the first bar of the next trading date");
		Check(calc.Contains("if (rollResetOn(1)) m_dRoll = true;"), "CalcBar: rollResetOn(1) latched for the day");
		int iDaily = calc.IndexOf("dailyClose(pos)", StringComparison.Ordinal), iRoll = calc.IndexOf("rollFlatten(day, et, pos)", StringComparison.Ordinal), iNews = calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal),
			iExit = calc.IndexOf("exitBar();", StringComparison.Ordinal), iUnf = calc.IndexOf("exitDisarm()", StringComparison.Ordinal), iOpen = calc.IndexOf("openEntry(day)", StringComparison.Ordinal);
		Check(iDaily > 0 && iRoll > iDaily && iNews > iRoll && iExit > iNews && iUnf > iExit && iOpen > iUnf, "CalcBar intra-bar order: dailyClose, roll flatten, GxMinutesToNews, exitBar, unfilled disarm, openEntry");
		Check(calc.Contains("else if (GxInvalidate) GxInvalidate = false;") && calc.Contains("else if (m_backBelow) GxInvalidate = true;"), "CalcBar: GxInvalidate cleared when flat, set for the back-below exit before exitBar");
		Check(calc.Contains("if (m_sent) { m_sent = false; if (GxArmed) { exitDisarm(); logSkip(\"unfilled\""), "unfilled market entry disarms GX");

		// dailyClose
		string daily = Between(code, "private void dailyClose(int pos)", "private void openEntry");
		Check(daily.IndexOf("IsNoRthDay(m_day)", StringComparison.Ordinal) >= 0 && daily.IndexOf("IsNoRthDay(m_day)", StringComparison.Ordinal) < daily.IndexOf("m_closes.Insert(0", StringComparison.Ordinal), "dailyClose: a holiday session is not a daily close");
		Check(daily.Contains("m_held++;") && daily.Contains("m_backBelow = true;") && daily.Contains("close < vwap"), "dailyClose: held session counted; a daily close strictly below the weekly AVWAP sets the back-below exit");
		Check(!daily.Contains("m_le.Send(") && !daily.Contains("optionalCostFloor("), "dailyClose: no entry and no floor widening at the signal close (G8)");
		Check(daily.Contains("if (m_dRoll) { m_setup.Reset(); return; }"), "dailyClose: a completed date with a roll gives no signal");
		Check(daily.Contains("if (!(close > vwap) || !m_setup.Ready(daysBelow())) { m_setup.Reset(); return; }"), "dailyClose: a close equal to the AVWAP resets; the reclaim must be strictly above");
		Check(daily.Contains("logSkip(\"warmup\"") && daily.Contains("logSkip(\"trend-down\"") && daily.Contains("logSkip(\"setup-crosses-roll\""), "dailyClose: warmup, trend-down and setup-crosses-roll skips");
		Check(daily.Contains("_A214Rules.CrossesRoll(m_setup.FirstBelowBar, Bars.FullSymbolData.Current, ResetBars)"), "dailyClose: splice test through ResetBars from the first below day's first bar");
		Check(daily.Contains("m_structural = roundPx(EPriceRole.Stop, true, _A214Rules.StructuralStop(m_setup.LowBelow, StopAtrBuffer, atr));"), "dailyClose: structural stop = lowest low of the below days - StopAtrBuffer x ATR20d");

		// openEntry
		string open = Between(code, "private void openEntry(DateTime day)", "// ---- GX");
		Check(open.Contains("if (day != m_pendingDay || IsNoRthDay(day))") && open.Contains("logSkip(\"no-rth-open\""), "openEntry: a no-RTH or passed entry date drops the pending entry (no-rth-open)");
		Check(open.Contains("if (et.Date != day.Date || et.TimeOfDay < m_rthStart) return;"), "openEntry: waits for the bar stamped 09:30 ET");
		Check(open.Contains("double px = Bars.Close[0], tick = orderTick();") && open.Contains("double widened = roundPx(EPriceRole.Stop, true, _A214Rules.Widen(px, m_structural, m_floorTicks * tick));"), "openEntry: planned entry = the pre-open close; stop widened from it");
		Check(open.Contains("if (!_A214Rules.StopOk(1, px, m_structural, tick) || !_A214Rules.StopOk(1, px, widened, tick))") && open.Contains("logSkip(\"stop-beyond-entry\""), "openEntry: stop-beyond-entry re-checked at the open");
		Check(open.Contains("IsRollWindow(day) || rollOn(1)") && open.Contains("_A214Rules.RollLead(sessionsToRoll, _A214Rules.RollFlattenSessions)") && open.Contains("logSkip(\"roll-window\""), "openEntry: roll-window day or roll lead skips");
		Check(open.Contains("if (EventBlackout)") && open.Contains("logSkip(\"event-blackout\""), "openEntry: tier-1 event blackout skips");
		int q = open.IndexOf("int q = proposeSize(1, px, m_structural, widened);", StringComparison.Ordinal), plan = open.IndexOf("exitPlan(true, px, widened, q, market(widened), \"A214LE\")", StringComparison.Ordinal), send = open.IndexOf("m_le.Send(q);", StringComparison.Ordinal);
		Check(q > 0 && plan > q && send > plan && open.Contains("logSkip(\"size-0\""), "openEntry: proposeSize, exitPlan with the widened stop, then A214LE with q");
		Check(open.Contains("double target = roundPx(EPriceRole.Target, true, _A214Rules.Target(px, widened, TargetR));") && open.Contains("configureGx(target - px);"), "openEntry: target 2 R from the planned entry, GX Points = target - planned entry");

		// GX config
		string gx = Between(code, "private void configureGx(double targetPoints)", "private ExitMarket market");
		foreach (string s in new[] { "GxConfig.InitialStop = EInitialStop.EntryProvided;", "GxConfig.TargetMode = ETargetMode.SingleTarget;", "GxConfig.FinalTargetUnit = ETriggerUnit.Points; GxConfig.FinalTargetValue = targetPoints;",
			"GxConfig.BreakEven = EBreakEven.Off;", "GxConfig.TrailMode = ETrailMode.None;", "GxConfig.SessionExit = ESessionExit.HoldOvernight;", "GxConfig.FlatByHHMM = -1;", "GxConfig.MaxHoldDays = MaxHoldSessions;",
			"GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;", "GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;", "GxConfig.NewsExitMinutes = NewsExitMinutes;" })
			Check(gx.Contains(s), "GX config: " + s);
		Check(code.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);") && code.Contains("mkt.FloorTicks = m_floorTicks;"), "GX market: Data1 bar minutes, stored floor ticks");

		// roll flatten
		string rf = Between(code, "private void rollFlatten(", "// ---- position");
		Check(rf.Contains("_A214Rules.SessionsToRoll(tradingDayKey(Bars.Time[0]), RollDates)") && rf.Contains("_A214Rules.RollFlattenDue(sessionsToRoll, _A214Rules.RollFlattenSessions, etMin, _A214Rules.RollFlattenEtHHMM)")
			&& code.Contains("public const int RollFlattenEtHHMM = 1545;") && code.Contains("public const int RollFlattenSessions = 1;"), "roll flatten: AV-01 SessionsToRoll / RollFlattenDue at 15:45 ET of the last session before the roll date");
		Check(rf.Contains("bool fallback = rollResetOn(1);") && rf.Contains("GxInvalidate = true;") && rf.Contains("logSkip(\"roll-flatten\""), "roll flatten: GxInvalidate before exitBar, rollResetOn(1) fallback, logged roll-flatten");

		// logging
		Check(code.Contains("ID + \" CFG rules(\"") && code.Contains("floorTicks(") && code.Contains("MaxHoldSessions(") && code.Contains("DaysBelow("), "CFG line includes floorTicks, DaysBelow and MaxHoldSessions");
		Check(code.Contains("ID + \" DAILY date(\"") && code.Contains("wvwap(") && code.Contains("smaSlope("), "DAILY line");
		Check(code.Contains("ID + \" SIGNAL date(\"") && code.Contains("pendingNextOpen") && code.Contains("ID + \" ENTRY time(\""), "SIGNAL and ENTRY lines");
		Check(code.Contains("ID + \" EXIT reason(\""), "EXIT line");
		Check(Regex.IsMatch(code, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(code, @"\.ToString\(\s*""[hH]{2}:mm"), "time() escapes the colon (hh\\:mm, invariant)");
		Check(src.Contains("// Exit orders: GX only (prefix A214)") && src.Contains("Hold up to 7 sessions (MaxHoldDays is 6"), "header: hold approval on the Exit orders line");
		Check(src.Contains("// Chart: Data1 = 1-minute (owner rule). The daily swing builds its daily bars") && src.Contains("Data2 = 1-day."), "header: chart line kept, Data2 = 1-day added");
	}
}
