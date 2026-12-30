using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring the off-MC rules cannot run (intra-bar order, roll reset before any
// early return, the market-entry check after exitBar, the entry window gates, the roll flatten, the cost floor, StartCalc reset and
// validation, GX, PRICEACTION / M-DAILY streams, news, logging). Paths are relative to tests/Av03Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Av03.cs"));
		string code = Regex.Replace(src, @"//[^\n]*", "");

		int iIf = code.IndexOf("#if !AV03_OFFMC", StringComparison.Ordinal), iRules = code.IndexOf("internal static class _Av03Rules", StringComparison.Ordinal), iSetup = code.IndexOf("internal sealed class _Av03Setup", StringComparison.Ordinal), iCls = code.IndexOf("public class _AV_03_AVWAPPinchBreakout : _VolumeProfileFuturesBase", StringComparison.Ordinal);
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iSetup > 0 && iSetup < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _Av03Rules / _Av03Setup outside #if !AV03_OFFMC, the strategy class inside it");
		Check(code.Contains("[IOGMode(IOGMode.Disabled)]") && code.Contains("protected override string PortfolioFamily { get { return \"AV\"; } }"), "IOG disabled; PortfolioFamily = AV");
		Check(!code.Contains("[Obsolete") && !code.Contains("Enum.Parse") && !code.Contains("GetMethod(") && !code.Contains("GetProperty(") && !Regex.IsMatch(code, @"\$"""), "no Obsolete members, no Enum.Parse / reflection, no interpolated strings");
		Check(!Regex.IsMatch(code, @"\bhostGate\(|\bentryCutoff\(|\bsandboxBook\(|\brequireCostFloor\(|m_resting|\bsized\(|\bwiden\(|\blbBar\b|requireRing|AvwapEvents|\bGate\b|\bExitMode\b"), "port members dropped: Gate, ExitMode, hostGate, entryCutoff, sandboxBook, m_resting, sized, widen, lbBar / requireRing, AvwapEvents");

		// cost floor
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }"), "cost floor: optionalCostFloor(1) once per run (no cost row = one startup Warning, stop unchanged)");
		string reset = Between(code, "private void resetRun()", "private void resetTrade()");
		Check(reset.Contains("m_floorResolved = false;") && reset.Contains("m_st.ResetRun();") && reset.Contains("m_sent = false;") && reset.Contains("m_h60Seen = DateTime.MinValue;") && reset.Contains("m_lastHighKey = 0; m_lastLowKey = 0;"), "resetRun clears the floor, the 60m state, the anchor keys and m_sent");
		string start = Between(code, "protected override void StartCalc()", "private void resetRun()");
		Check(Regex.IsMatch(start, @"^protected override void StartCalc\(\)\s*\{\s*sizerNeeds\(SizerInputs\.Of\(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream\)\);"), "StartCalc: sizerNeeds first");
		Check(Regex.IsMatch(start, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "StartCalc: base.StartCalc, resetRun, ensureFloor");
		int sPa = start.IndexOf("PriceActionConfig.pivotMode = EPivotMode.AtrZigZag;", StringComparison.Ordinal), sDaily = start.IndexOf("DailyConfig.dataStream = 3;", StringComparison.Ordinal), sBase = start.IndexOf("base.StartCalc();", StringComparison.Ordinal);
		Check(sPa > 0 && sDaily > 0 && sPa < sBase && sDaily < sBase && start.Contains("PriceActionConfig.dataStream = 2;") && start.Contains("PriceActionConfig.atrLength = _Av03Rules.ZigZagAtrLength;"), "StartCalc: PRICEACTION AtrZigZag on Data2 (ATR 20) and M-DAILY on Data3 applied before base.StartCalc");
		Check(start.Contains("trace(ETraceLevel.Error, ID + \" Error: invalid inputs: \"") && start.Contains("throw new ArgumentException(\"_AV_03_AVWAPPinchBreakout: invalid inputs: \""), "StartCalc: invalid inputs log an Error and throw ArgumentException");
		Check(start.Contains("!isMinutes(d2, 60)") && start.Contains("m_noSeries = true;") && start.Contains("Warning: needs Data2 = 60-minute"), "StartCalc: Data2 not 60-minute logs one Warning and takes no trades");
		Check(start.Contains("if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;") && start.Contains("DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);"), "StartCalc: rolls Off on a non-futures symbol; DVP journals Verbose");

		// Create
		string create = Between(code, "protected override void Create()", "protected override void StartCalc()");
		Check(create.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;") && create.Contains("NeedsDaily = true; DailyConfig.dataStream = 3; DailyConfig.smaLength = _Av03Rules.SmaLength;"), "Create: Table rolls; M-DAILY Data3 SMA20");
		Check(create.Contains("GxOrderPrefix = \"AV03\"; createGxOrders();") && create.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"), "Create: GX prefix AV03; tier-1 event calendar enabled");
		Check(Count(code, "OrderCreator.") == 2 && create.Contains("m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, \"AV03LE\", EOrderAction.Buy));") && create.Contains("m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, \"AV03SE\", EOrderAction.SellShort));")
			&& !Regex.IsMatch(code, @"""AV03(LS|SS|LT|ST|LX|SX|LF|SF)"""), "orders: market AV03LE / AV03SE only; no host exit orders");

		// inputs and defaults
		Check(code.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && code.Contains("public enum EDirection { WithTrend, Both }"), "nested ESide / EDirection");
		Check(code.Contains("Side = ESide.Both; Direction = EDirection.WithTrend;") && code.Contains("AnchorK = 3.0; PinchAtr = 0.5; PinchBars = 5;") && code.Contains("DeltaMinTicksLong = 2; DeltaMinTicksShort = 2;") && code.Contains("DeltaAtrLong = 0.10; DeltaAtrShort = 0.10;")
			&& code.Contains("TargetRangeMultLong = 2.0; TargetRangeMultShort = 2.0;") && code.Contains("MaxHoldSessions = 9; NewsExitMinutes = 0; NoEntryMinutesBeforeFlat = 25;"), "defaults: the locked section 8.1 values");
		Check(code.Contains("RiskPct = _PortSize.RiskPctDefault;") && code.Contains("AdvDataStream = _PortSize.AdvDataStreamDefault;") && code.Contains("AllocationPct = _PortSize.AllocationPctClassDefault;"), "sizer defaults from _PortSize");
		Check(code.Contains("public const int EntryStartHHMM = 1000;") && code.Contains("public const int EntryEndHHMM = 1600;") && code.Contains("public const int AtrLength = 14;") && code.Contains("public const int ZigZagAtrLength = 20;") && code.Contains("public const int SmaLength = 20;") && code.Contains("public const int RollFlattenEtHHMM = 1545;"), "constants: 10:00-16:00 ET window, ATR14, zigzag ATR 20, SMA20, 15:45 ET roll flatten");
		foreach (string inp in new[] { "Side", "Direction", "AnchorK", "PinchAtr", "PinchBars", "DeltaMinTicksLong", "DeltaMinTicksShort", "DeltaAtrLong", "DeltaAtrShort", "TargetRangeMultLong", "TargetRangeMultShort", "MaxHoldSessions", "NewsExitMinutes", "NoEntryMinutesBeforeFlat", "SizingMode", "AllocationPct", "RiskPct", "MaxAdvPct", "FixedContracts", "AdvDataStream" })
		{
			Check(Regex.IsMatch(code, @"\[Input\] public \w+ " + inp + @" \{ get; set; \}"), "input declared: " + inp);
			Match blk = Regex.Match(src, @"// Input: [^\n]*\b" + inp + @"\b[^\n]*\r?\n((?://.*\r?\n){7})");
			bool ok = blk.Success;
			if (ok) foreach (string f in new[] { "Purpose:", "Default:", "Units:", "Range:", "Effect:", "Interactions:", "Fixed or research-tuned:" }) ok &= blk.Groups[1].Value.Contains("// " + f);
			Check(ok && !blk.Groups[1].Value.Contains("\u2014"), "header section 17: " + inp + " has the 7 fields with no em dash");
		}
		Check(src.Contains("// Input: NoEntryMinutesBeforeFlat") && src.Contains("// Default: 25 minutes"), "header documents NoEntryMinutesBeforeFlat (Default: 25 minutes)");
		Check(src.Contains("// Chart: Data1 = 1-minute. Data2 = 60-minute (anchors, AVWAPs, pinch). Data3 = 1-day (SMA20, ADV20, AdvDataStream)."), "header section 8 chart line");
		Check(Regex.IsMatch(src, @"(?m)^// Exit orders:[^\n]*Hold up to 10 sessions \(MaxHoldDays is 9 sessions after the entry session\)") && Count(src, "\n// Exit orders:") == 1, "header: the one Exit orders line says Hold up to 10 sessions (MaxHoldDays is 9)");

		// CalcBar intra-bar order
		string calc = Between(code, "protected override void CalcBar()", "private bool takeH60()");
		int st = calc.IndexOf("if (Bars.Status != EBarState.Close) return;", StringComparison.Ordinal), rr = calc.IndexOf("bool rollReset = rollResetOn(1);", StringComparison.Ordinal);
		int firstRet = calc.IndexOf("return;", st + "if (Bars.Status != EBarState.Close) return;".Length, StringComparison.Ordinal);
		int fl = calc.IndexOf("rollFlatten(day, et, pos, rollReset);", StringComparison.Ordinal), inv = calc.IndexOf("else if (GxInvalidate) GxInvalidate = false;", StringComparison.Ordinal);
		int news = calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), xb = calc.IndexOf("exitBar();", StringComparison.Ordinal), sent = calc.IndexOf("_Av03Rules.SentOutcome(m_sent, pos, GxArmed)", StringComparison.Ordinal);
		int d2 = calc.IndexOf("if (!IsExist(2)) { logMissingData(\"Data2\"); return; }", StringComparison.Ordinal), h60 = calc.IndexOf("bool h60 = takeH60();", StringComparison.Ordinal), anc = calc.IndexOf("updateAnchors();", StringComparison.Ordinal), on = calc.IndexOf("onH60(day, et);", StringComparison.Ordinal);
		Check(st >= 0 && rr > st && rr < firstRet, "CalcBar (00): rollResetOn(1) on every closed Data1 bar before any early return");
		Check(calc.Contains("if (rollReset && m_st.DropAll(Bars.Time[0]))") && calc.Contains("logSkip(\"roll-window\""), "CalcBar (00): a roll reset drops the anchors, AVWAPs, run and break (roll-window)");
		Check(fl > rr && inv > fl && news > inv && xb > news, "CalcBar (1)-(2): roll flatten flag, GxInvalidate cleared when flat, GxMinutesToNews, exitBar");
		Check(sent > xb && calc.Contains("if (outcome == 1) { exitDisarm(); logSkip(\"unfilled\""), "CalcBar (3): the market-entry check after exitBar: unfilled -> exitDisarm + unfilled");
		Check(d2 > sent && h60 > d2 && anc > h60 && on > anc, "CalcBar (4): the Data2 guard, the new 60m bar, the anchors and AVWAPs, then the pinch / break / entry");
		string take = Between(code, "private bool takeH60()", "private void updateAnchors()");
		Check(take.Contains("HtfClosedBar(2, 0, out t, out o, out h, out l, out c, out v);") && take.Contains("m_st.AddBar(t, h, l, c, v);"), "closed 60-minute bars only (M-MTF HtfClosedBar)");
		string upd = Between(code, "private void updateAnchors()", "private void newAnchor(");
		Check(upd.Contains("zz.LastHigh(0)") && upd.Contains("zz.LastLow(0)") && upd.Contains("ph.extremeTime.Ticks != m_lastHighKey") && upd.Contains("m_st.Fold();"), "anchors: the newest confirmed zigzag swing high / low, new by extremeTime");
		string na = Between(code, "private void newAnchor(", "private void onH60(");
		Check(na.Contains("m_st.NewAnchor(high, p.extremeTime, p.confirmTime, Bars.Time[0])") && na.Contains("Warning: anchor extreme bar") && na.Contains(" ANCHOR type("), "anchors: extreme bar not in the ring -> Warning, else ANCHOR journal (usable from confirmTime)");

		// signal gates
		string sig = Between(code, "private void onSignal(", "private void configureGx(");
		foreach (string reason in new[] { "position-open", "side-off", "warmup", "against-trend", "outside-window", "roll-window", "roll-lead", "event-blackout", "news", "no-target", "stop-beyond-entry", "size-0" })
			Check(sig.Contains("logSkip(\"" + reason + "\""), "signal skip reason logged: " + reason);
		Check(sig.Contains("bool rthBar = IsRthValueBarEt(et), open = entryOpen();") && sig.Contains("_Av03Rules.InEntryWindow(rthBar, (int)et.TimeOfDay.TotalMinutes, open)"), "entry window: IsRthValueBarEt + [10:00, 16:00] + entryOpen() (the evening session is not RTH)");
		Check(sig.Contains("IsRollWindow(day) || rollOn(1)") && sig.Contains("_Av03Rules.RollLead(sessionsToRoll, _Av03Rules.RollFlattenSessions)") && sig.Contains("if (EventBlackout)") && sig.Contains("if (newsWindow())"), "gates: roll-window day, roll lead, tier-1 blackout, news window");
		Check(sig.Contains("double tick = orderTick(), planned = Bars.Close[0];") && sig.Contains("_Av03Rules.Widen(side, planned, structural, m_floorTicks * tick)") && sig.Contains("int q = proposeSize(side, planned, structural, widened);"), "plan: planned entry Bars.Close[0], the stored m_floorTicks widening, the 4-argument proposeSize");
		int stChk = sig.IndexOf("!_Av03Rules.StopBeyond(side, planned, structural, tick)", StringComparison.Ordinal), wdChk = sig.IndexOf("!_Av03Rules.StopBeyond(side, planned, widened, tick)", StringComparison.Ordinal), prop = sig.IndexOf("int q = proposeSize(side, planned, structural, widened);", StringComparison.Ordinal);
		Check(stChk >= 0 && wdChk >= 0 && prop > stChk && prop > wdChk && Count(code, "proposeSize(") == 1, "stop-beyond-entry: StopBeyond tested on both the structural stop and the widened stop before the only proposeSize (AV-07 bug class)");
		Check(sig.Contains("double gxStop = exitPlan(side > 0, planned, widened, q, market(widened), name);") && sig.Contains("if (side > 0) (entryOpen() ? m_le : null)?.Send(m_q);") && sig.Contains("else (entryOpen() ? m_se : null)?.Send(m_q);") && sig.Contains("m_sent = true;"), "entry: exitPlan, then market AV03LE / AV03SE through entryOpen(), m_sent set");
		Check(sig.Contains(" ARM side(") && sig.Contains("journalArm(name, planned, gxStop, target, null);"), "ARM line (Info) and journalArm");
		Check(code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }") && !Regex.IsMatch(code, @"(?<![\w.?])m_(le|se)\.Send\("), "entryOpen() exactly; entries sent only through entryOpen()");
		string logEv = Between(code, "private void logEvents()", "private bool sideAllowed(");
		Check(logEv.Contains(" PINCH ") && logEv.Contains(" BREAK n(") && logEv.Contains("logSkip(ETraceLevel.Verbose, \"no-break\""), "logging: PINCH / BREAK at Info, no-break at Verbose, the other events through logSkip");

		// GX configuration
		string cfg = Between(code, "private void configureGx(", "private ExitMarket market(");
		foreach (string line in new[] { "GxConfig.InitialStop = EInitialStop.EntryProvided;", "GxConfig.TargetMode = ETargetMode.SingleTarget;", "GxConfig.FinalTargetUnit = ETriggerUnit.Points; GxConfig.FinalTargetValue = targetPoints;", "GxConfig.BreakEven = EBreakEven.Off;", "GxConfig.TrailMode = ETrailMode.None;", "GxConfig.SessionExit = ESessionExit.HoldOvernight;", "GxConfig.FlatByHHMM = -1;", "GxConfig.MaxHoldDays = MaxHoldSessions;", "GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;", "GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;", "GxConfig.NewsExitMinutes = NewsExitMinutes;" })
			Check(cfg.Contains(line), "GX: " + line);
		Check(!code.Contains("ESessionExit.FlatBy"), "GX: no ESessionExit.FlatBy literal (swing hold)");
		Check(code.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);") && code.Contains("mkt.FloorTicks = m_floorTicks;"), "GX market: Data1 bar minutes, the stored floor");
		string rf = Between(code, "private void rollFlatten(", "private void onFill(");
		Check(rf.Contains("if (GxInvalidate || pos == 0 || RollDetection == ERollDetection.Off) return;") && rf.Contains("_Av03Rules.RollFlattenDue(sessionsToRoll, _Av03Rules.RollFlattenSessions, etMin, _Av03Rules.RollFlattenEtHHMM)") && rf.Contains("if (!due && !rollReset) return;") && rf.Contains("GxInvalidate = true;") && rf.Contains(" roll-flatten "),
			"roll flatten: AV-01 pre-splice flatten via GxInvalidate, rollResetOn(1) fallback, logged roll-flatten");
		Check(code.Contains("private double minutesToNews()") && code.Contains("m < NewsExitMinutes + barMinutes(1)") && code.Contains("ToString(@\"hh\\:mm\", CultureInfo.InvariantCulture)"), "news helpers; invariant HH:mm time formatting");
		string flat = Between(code, "private void onFlat()", "private double lastExitPrice()");
		Check(flat.Contains(" EXIT side(") && flat.Contains(") held(") && flat.Contains("GxInvalidate = false;"), "EXIT line with held sessions; GxInvalidate cleared");
	}
}
