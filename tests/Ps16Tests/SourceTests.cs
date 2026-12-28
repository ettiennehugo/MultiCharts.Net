using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring the off-MC rules cannot run (the cost floor, StartCalc order, the intra-bar
// order, the Data2 reads, ATR5 as of b1, M-TOD, the m_sent guard, the entry path, the GX wiring and the input header). Paths are relative to tests/Ps16Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Ps16.cs"));
		string code = Regex.Replace(src, @"//[^\n]*", "");

		// Layout and identity (section 14 item 8).
		int iIf = code.IndexOf("#if !PS16_OFFMC", StringComparison.Ordinal), iRules = code.IndexOf("internal static class _Ps16Rules", StringComparison.Ordinal), iRing = code.IndexOf("internal sealed class _Ps16ZRing", StringComparison.Ordinal), iDay = code.IndexOf("internal sealed class _Ps16Day", StringComparison.Ordinal), iCls = code.IndexOf("public class _PS_16_LVNSlowApproach : _VolumeProfileFuturesBase", StringComparison.Ordinal);
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iRing > 0 && iRing < iIf && iDay > 0 && iDay < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _Ps16Rules / _Ps16ZRing / _Ps16Day outside #if !PS16_OFFMC, _PS_16_LVNSlowApproach inside it");
		Check(code.Contains("[IOGMode(IOGMode.Disabled)]") && code.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "IOG disabled; PortfolioFamily = PS");
		Check(src.Contains("// Rules version: specs/strategies/28-ps-16-lvn-slow-approach-bounce.md Rev 1.2") && code.Contains("private const string RulesVersion = \"spec28-rev1.2\";"), "header and CFG name spec 28 Rev 1.2");
		Check(!Regex.IsMatch(code, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bentryGateNeeds\(|\bhonorExit\(|\bsandboxBook\(|\bRestingEntry\b|\brequireRing\(|\blbBar\(|RangeProfiles\.enabled|\bRangeProfileAfter\(|\baverageTrueRange\(|\bIsRth\("),
			"the port's Gate, ExitMode, hostGate / entryCutoff, sandboxBook, RangeProfiles, requireRing / lbBar, averageTrueRange and IsRth() are gone");
		Check(!code.Contains("[Obsolete") && !code.Contains("Enum.Parse") && !code.Contains("GetMethod(") && !code.Contains("GetProperty("), "typed APIs only: no Obsolete members, no Enum.Parse or reflection by name");

		// Cost floor: one call site, resolved in StartCalc after the run reset (one startup Warning on a no-cost row).
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }"), "cost floor: optionalCostFloor(1) resolved once per run (one call site)");
		Check(!code.Contains("requireCostFloor(") && !code.Contains("costFloorTicks("), "cost floor: no hard requireCostFloor / costFloorTicks for a missing cost row");
		Check(Between(code, "private void resetRun()", "private void resetTrade()").Contains("m_floorResolved = false;"), "cost floor: m_floorResolved reset in resetRun");
		string start = Between(code, "protected override void StartCalc()", "private void resetRun()");
		Check(start.Substring(start.IndexOf('{') + 1).TrimStart().StartsWith("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));", StringComparison.Ordinal), "StartCalc: sizerNeeds is the first statement");
		int iHtf = start.IndexOf("HtfStreams = new[] { 2 };", StringComparison.Ordinal), iBase = start.IndexOf("base.StartCalc();", StringComparison.Ordinal);
		Check(iHtf > 0 && iBase > iHtf, "StartCalc: HtfStreams = Data2 before base.StartCalc");
		Check(Regex.IsMatch(start, @"DevelopingSource = EDevelopingSource\.Own; OwnProfileWindow = EOwnProfileWindow\.Rth;\s*/\*[\s\S]*?\*/\s*DvpConfig\.journalFits = DvpConfig\.journalRails = traceOn\(ETraceLevel\.Verbose\);\s*(/\*[\s\S]*?\*/)?\s*base\.StartCalc\(\);"), "StartCalc: Own RTH profiles re-applied before base.StartCalc");
		Check(Regex.IsMatch(start, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);") && start.Contains("_Ps16Rules.InputProblems(") && start.Contains("m_invalid = true;"), "StartCalc: resetRun, ensureFloor, then the input check (Error, no trades)");
		Check(!code.Contains("NeedsDaily") && !code.Contains("DailyConfig.dataStream") && !code.Contains("PriceActionConfig"), "M-DAILY / PriceAction not used (Data3 serves only ThreeCap)");
		string create = Between(code, "protected override void Create()", "protected override void StartCalc()");
		Check(create.Contains("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;") && create.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;")
			&& create.Contains("TodMetrics = ETodMetric.Volume; TodBucketMinutes = 0; TodSessions = 20; TodMinSessions = 10;") && create.Contains("EventConfig.enabled = true;") && create.Contains("GxOrderPrefix = \"PS16\"; createGxOrders();"),
			"Create: Own RTH profiles, the roll table, M-TOD Volume (1-minute buckets, 20 / 10), the event calendar and the GX orders");
		Check(start.Contains("if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;"), "rolls: Off on a non-futures symbol");

		// Defaults (section 8.1).
		string ctor = Between(code, "public _PS_16_LVNSlowApproach(object _ctx) : base(_ctx)", "protected override string PortfolioFamily");
		Check(ctor.Contains("NoEntryMinutesBeforeFlat = 25;") && ctor.Contains("Side = ESide.Both; CompositeSessions = 5;") && ctor.Contains("LvnWidthAtrLong = 0; LvnWidthAtrShort = 0;") && ctor.Contains("ApproachBars = 6;")
			&& ctor.Contains("SlowRangeAtrLong = 0.7; SlowRangeAtrShort = 0.7;") && ctor.Contains("VolZMaxLong = 0; VolZMaxShort = 0;") && ctor.Contains("StopBufferTicksLong = 1; StopBufferTicksShort = 1;") && ctor.Contains("NewsExitMinutes = 0;")
			&& ctor.Contains("SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;"),
			"defaults: Both, 5 sessions, width 0, 6 approach bars, 0.7 x ATR5, z 0, buffer 1, news off, cut-off 25, the #159 sizer defaults");
		foreach (string inp in new[] { "NoEntryMinutesBeforeFlat", "Side", "CompositeSessions", "LvnWidthAtrLong", "LvnWidthAtrShort", "ApproachBars", "SlowRangeAtrLong", "SlowRangeAtrShort", "VolZMaxLong", "VolZMaxShort", "StopBufferTicksLong", "StopBufferTicksShort", "NewsExitMinutes", "SizingMode", "AllocationPct", "RiskPct", "MaxAdvPct", "FixedContracts", "AdvDataStream" })
			Check(Regex.IsMatch(code, @"\[Input\]\s*public\s+\w+\s+" + inp + @"\s*\{ get; set; \}"), "input: " + inp + " is a native [Input] property");
		Check(Count(code, "[Input] public ") == 19, "inputs: exactly the 19 spec inputs (" + Count(code, "[Input] public ") + ")");

		// Intra-bar order (section 4): exitBar -> IsExist(2) -> z push / new-bar flag -> levels -> setup.
		string calc = Between(code, "protected override void CalcBar()", "private void dropUnfilled()");
		int iEx = calc.IndexOf("exitBar();", StringComparison.Ordinal), iNews = calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), iDrop = calc.IndexOf("dropUnfilled();", StringComparison.Ordinal), iG = calc.IndexOf("if (!IsExist(2)) { logMissingData(\"Data2\"); return; }", StringComparison.Ordinal);
		int iPush = calc.IndexOf("pushZ();", StringComparison.Ordinal), iNew = calc.IndexOf("newSignalBar()", StringComparison.Ordinal), iSample = calc.IndexOf("sampleLevels(day);", StringComparison.Ordinal), iPos = calc.IndexOf("if (pos != 0) return;", StringComparison.Ordinal), iSig = calc.IndexOf("signalBar(day)", StringComparison.Ordinal);
		Check(iNews > 0 && iEx > iNews && iDrop > iEx && iG > iDrop && iPush > iG && iNew > iPush && iSample > iNew && iPos > iSample && iSig > iPos, "intra-bar order: GxMinutesToNews, exitBar, the unfilled guard, the Data2 guard, the z push, the new-bar flag, the 09:31 levels, the flat check, the setup");
		Check(code.IndexOf("HtfClosedBar(2,", StringComparison.Ordinal) > code.IndexOf("protected override void CalcBar()", StringComparison.Ordinal), "Data2: every HtfClosedBar(2, ...) call sits in the helpers CalcBar reaches after the IsExist(2) guard");
		Check(Regex.IsMatch(calc, @"if \(Bars\.Status != EBarState\.Close\) return;"), "closed Data1 bars only (typed EBarState)");
		// m_sent next-bar guard (I1, PS-19:514).
		string drop = Between(code, "private void dropUnfilled()", "private void newDay()");
		Check(drop.Contains("if (!m_sent) return;") && drop.Contains("m_sent = false;") && drop.Contains("if (GxArmed) { exitDisarm(); logSkip(\"unfilled\""), "m_sent guard: an unfilled market entry drops the GX arm on the next bar while flat");
		string nd = Between(code, "private void newDay()", "private void sampleLevels(");
		Check(nd.Contains("m_sent = false;") && nd.Contains("if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();"), "day reset: m_sent cleared; a stale flat arm dropped");
		// Levels at 09:31 (step 1).
		string sl = Between(code, "private void sampleLevels(", "private void pushZ()");
		Check(sl.Contains("if (m_st.Sampled) return;") && sl.Contains("_Ps16Rules.IsSampleBar(ToEastern(Bars.Time[0]).TimeOfDay)") && sl.Contains("m_completed = migrationProfiles(1, CompositeSessions).Count;")
			&& sl.Contains("if (m_completed >= CompositeSessions) { try { comp = Composite(1, CompositeSessions); }") && sl.Contains("comp.crossesRoll") && sl.Contains("atr = atr5(0);") && sl.Contains("m_st.SetLevels(lo, hi, LvnWidthAtrLong, LvnWidthAtrShort, atr);"),
			"levels: sampled once at 09:31 ET, Composite() only after 5 completed sessions, crossesRoll, ATR5 for a width filter");
		// ATR5 (section 3) and as of b1 (step 4).
		string atr = Between(code, "private double atr5(int start)", "private _Ps16Bar readBar(");
		Check(atr.Contains("HtfClosedBar(2, start + k, out t") && atr.Contains("HtfClosedBar(2, start + k + 1, out t1") && atr.Contains("_Ps16Rules.TrueRange5(h, l, pc, _Ps16Rules.Contiguous(t, t1))") && atr.Contains("return double.NaN;"),
			"ATR5: the closed Data2 loop with the gap / halt rule, NaN in warm-up");
		string rb = Between(code, "private _Ps16Bar readBar(", "private bool rollDay(");
		Check(rb.Contains("b.Atr5 = atr5(1);") && rb.Contains("HtfClosedBar(2, k + 1, out t") && rb.Contains("m_ring.Window(tLast - _Ps16Rules.FiveMinutes, tFirst, out bars, out valid)") && rb.Contains("ZNeed = _Ps16Rules.ZWindowBars(n)"),
			"approach: b1..bN from HtfClosedBar(2, 1..N), ATR5 as of b1, the volume-z window (close(bN) - 5 min, close(b1)] of exactly ApproachBars x 5 values");
		Check(code.Contains("m_ring.Push(Bars.Time[0], tod != null ? tod.Z(ETodMetric.Volume) : double.NaN);") && code.Contains("m_ring = new _Ps16ZRing(_Ps16Rules.RingCapacity("), "M-TOD: every closed Data1 bar's Volume z into the ring sized ApproachBars x 5 + 6");

		// Signal and entry (steps 6-10, section 5).
		string sig = Between(code, "private void signalBar(DateTime day)", "private void marketEntry(");
		int sUsed = sig.IndexOf("if (m_st.Used) { logSkip(\"attempt-used\"", StringComparison.Ordinal), sSpend = sig.IndexOf("m_st.Spend();", StringComparison.Ordinal), sSide = sig.IndexOf("logSkip(\"side-off\"", StringComparison.Ordinal), sGate = sig.IndexOf("gateKey(day)", StringComparison.Ordinal);
		int sTgt = sig.IndexOf("logSkip(\"no-target\"", StringComparison.Ordinal), sStop = sig.IndexOf("logSkip(\"stop-beyond-entry\"", StringComparison.Ordinal), sMkt = sig.IndexOf("marketEntry(side, entry, structural, widened, poc, ctx);", StringComparison.Ordinal);
		Check(sUsed > 0 && sSpend > sUsed && sSide > sSpend && sGate > sSide && sTgt > sGate && sStop > sTgt && sMkt > sStop, "entry path: attempt-used, Spend (the qualifying signal uses the day), side-off (I6), the gates, no-target, stop-beyond-entry, then marketEntry");
		Check(sig.Contains("_Ps16Rules.IsRthClose(et5)") && sig.Contains("m_st.Evaluate(b, SlowRangeAtrLong, SlowRangeAtrShort, VolZMaxLong, VolZMaxShort, m_touches)") && sig.Contains("double entry = m_c5;") && sig.Contains("dev.poc")
			&& sig.Contains("_Ps16Rules.FarStop(side, zLow, zHigh, side > 0 ? StopBufferTicksLong : StopBufferTicksShort, tick)") && sig.Contains("_Ps16Rules.Widen(side, entry, structural, m_floorTicks * tick)"),
			"signal: b0 an RTH 5-minute bar, per-side thresholds, the planned entry c0, the far-edge stop widened by the stored floor, the developing RTH POC target");
		string gk = Between(code, "private string gateKey(DateTime day)", "private string gateDetail(");
		Check(gk.Contains("\"roll-window\"") && gk.Contains("\"event-blackout\"") && gk.Contains("\"news\"") && gk.Contains("\"entry-cutoff\"") && code.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }"), "gates: roll window (IsRollWindow(day) || rollOn(1)), EventBlackout, newsWindow(), entryOpen()");
		string me = Between(code, "private void marketEntry(", "private void configureGx(");
		int mProp = me.IndexOf("proposeSize(side, entry, structural, widened)", StringComparison.Ordinal), mOpen = me.IndexOf("!entryOpen()", StringComparison.Ordinal), mPlan = me.IndexOf("exitPlan(side > 0, entry, structural, q, mkt, name)", StringComparison.Ordinal), mSend = me.IndexOf("(entryOpen() ? m_le : null)?.Send(q);", StringComparison.Ordinal), mSent = me.IndexOf("m_sent = true;", StringComparison.Ordinal);
		Check(mProp > 0 && mOpen > mProp && mPlan > mOpen && mSend > mPlan && mSent > mSend && me.Contains("(entryOpen() ? m_se : null)?.Send(q);") && Count(me, "exitDisarm();") >= 2 && me.Contains("logSkip(\"size-0\"") == false && me.Contains("sizeZero("),
			"entry: the sizer and entryOpen() before exitPlan, the Send in the same CalcBar, exitDisarm when not sent, m_sent on send");
		Check(code.Contains("\"PS16LE\", EOrderAction.Buy") && code.Contains("\"PS16SE\", EOrderAction.SellShort") && Count(code, "OrderCreator.") == 2 && !Regex.IsMatch(code, @"EOrderAction\.(Sell|BuyToCover)\b") && !Regex.IsMatch(code, @"""PS16(LX|SX|LS|SS|LT|ST|LT1|ST1|LF|SF)"""),
			"orders: PS16LE / PS16SE market only; the exits are GX's");
		Check(code.Contains("Contracts.UserSpecified, \"PS16LE\"") && code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }") && !Regex.IsMatch(code, @"Math\.Min\(\s*q\s*,|maxContracts|MaxContracts"), "orders: Contracts.UserSpecified; the own-entry entryOpen(); no position-size cap");
		Check(code.Contains("risk$/ct(") && code.Contains("RiskPct(") && code.Contains("SIZE line for the binding cap"), "size-0: the skip names risk$ per contract, RiskPct and the binding cap line");

		// GX (section 5).
		string gx = Between(code, "private void configureGx(", "private ExitMarket market(");
		Check(gx.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && gx.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && gx.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && gx.Contains("GxConfig.FinalTargetValue = Math.Abs(target - entry);")
			&& gx.Contains("GxConfig.BreakEven = EBreakEven.Off;") && gx.Contains("GxConfig.TrailMode = ETrailMode.None;") && gx.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && gx.Contains("GxConfig.FlatByHHMM = -1;")
			&& gx.Contains("GxConfig.MaxHoldDays = 0;") && gx.Contains("GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;") && gx.Contains("GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;") && gx.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;"),
			"GX: EntryProvided, SingleTarget in Points to the POC, BreakEven Off, no trail, FlatBy -1, no time stops, ExitAtT1, NewsExitMinutes");
		Check(code.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);") && code.Contains("mkt.FloorTicks = m_floorTicks;"), "GX market: Data1 bar minutes and the stored floor");
		Check(Regex.IsMatch(code, @"GxMinutesToNews = minutesToNews\(\);\s*exitBar\(\);") && code.Contains("return !double.IsNaN(m) && m > 0 && m < NewsExitMinutes + barMinutes(1);"), "news: GxMinutesToNews before exitBar; newsWindow()");

		// Logging (section 9).
		foreach (string key in new[] { "warmup", "no-composite", "composite-crosses-roll", "approach-short", "approach-not-outside", "fast-approach", "lvn-retired", "unfilled", "high-volume", "tod-warmup", "no-target", "stop-beyond-entry", "roll-window", "news", "event-blackout", "side-off", "size-0", "attempt-used", "entry-cutoff" })
			Check(code.Contains("\"" + key + "\""), "logging: the " + key + " skip key");
		Check(code.Contains("ID + \" CFG v(\"") && code.Contains("floorTicks(\" + m_floorTicks") && code.Contains("roll(\" + RollDetection") && code.Contains("tod(Volume, sessions \" + TodSessions + \", min \" + TodMinSessions + \", bucket 1)")
			&& code.Contains("ID + \" LEVEL day(\"") && code.Contains("candidatesLong(") && code.Contains("candidatesShort(") && code.Contains("ID + \" TOUCH \"") && code.Contains("ETraceLevel.Verbose, ID + \" TOUCH \"")
			&& code.Contains("ID + \" SIGNAL side(\"") && code.Contains("ID + \" EXIT side(\"") && code.Contains("logSignal(ID, side,") && code.Contains("journalArm(name,"), "logging: CFG, LEVEL (candidates per side), TOUCH (Verbose), SIGNAL, ARM / journalArm, EXIT, logSignal");
		Check(!Regex.IsMatch(code, @"\$""") && !Regex.IsMatch(code, @"\.ToString\(\s*""[hH]{2}:mm") && code.Contains("t.ToString(@\"hh\\:mm\", CultureInfo.InvariantCulture)"), "formatting: invariant hh\\:mm, no interpolated strings");

		// Header section 17: seven fields per input, explicit Range values.
		foreach (string inp in new[] { "Side", "CompositeSessions", "LvnWidthAtrLong / LvnWidthAtrShort", "ApproachBars", "SlowRangeAtrLong / SlowRangeAtrShort", "VolZMaxLong / VolZMaxShort", "StopBufferTicksLong / StopBufferTicksShort", "NewsExitMinutes", "NoEntryMinutesBeforeFlat", "SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream" })
		{
			Match hm = Regex.Match(src, @"// Input: " + Regex.Escape(inp) + @"\r?\n");
			string blk = hm.Success ? src.Substring(hm.Index, Math.Min(2000, src.Length - hm.Index)) : "";
			Match nx = Regex.Match(blk, @"\n//\r?\n"); if (nx.Success) blk = blk.Substring(0, nx.Index);
			Check(hm.Success && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"),
				"header 17: " + inp + " has all seven fields and an explicit Range");
		}
		Check(src.Contains("Data3 = 1-day (AdvDataStream = 3)"), "header 8: the chart layout names Data3 = 1-day with AdvDataStream = 3");
	}
}
