using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring the off-MC rules cannot run (the cost floor, StartCalc order, the intra-bar
// order, Own RTH profiles and the naked tracking feed, the roll exclusion, the Data2 reads, ATR5, the m_sent guard, the entry path, the GX wiring and
// the input header). Paths are relative to tests/Ps21Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Ps21.cs"));
		string code = Regex.Replace(src, @"//[^\n]*", "");

		// Layout and identity (section 14 item 9).
		int iIf = code.IndexOf("#if !PS21_OFFMC", StringComparison.Ordinal), iRules = code.IndexOf("internal static class _Ps21Rules", StringComparison.Ordinal), iTr = code.IndexOf("internal sealed class _Ps21Tracker", StringComparison.Ordinal), iCls = code.IndexOf("public class _PS_21_NakedLevelReaction : _VolumeProfileFuturesBase", StringComparison.Ordinal);
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iTr > 0 && iTr < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _Ps21Rules / _Ps21Tracker outside #if !PS21_OFFMC, _PS_21_NakedLevelReaction inside it");
		Check(code.Contains("[IOGMode(IOGMode.Disabled)]") && code.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "IOG disabled; PortfolioFamily = PS");
		Check(src.Contains("// Rules version: specs/strategies/32-ps-21-naked-level-first-touch.md Rev 1.3") && code.Contains("private const string RulesVersion = \"spec32-rev1.3\";"), "header and CFG name spec 32 Rev 1.3");
		Check(!code.Contains("Ps21Config") && !code.Contains("HtfStreams") && !code.Contains("m_lxStp") && !code.Contains("m_lxLmt") && !code.Contains("m_lx ") && !code.Contains("flatAt"), "the port's Ps21Config, HtfStreams = { 2 } and host exit orders are gone (section 2)");
		Check(!Regex.IsMatch(code, @"\bIsLevelNaked\(|\bIsNakedPoc\(|\bIsNakedVah\(|\bIsNakedVal\(|\bRecentCompletedProfiles\(|\bstampNakedPocs\(|\bTrackNakedPoc\b|\bIsRth\(|\baverageTrueRange\("),
			"naked levels: no IsLevelNaked / IsNakedPoc / IsNakedVah / IsNakedVal, no MC session profiles, no IsRth(), no averageTrueRange (section 3, Rev 1.1 B1)");
		Check(!Regex.IsMatch(code, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bsandboxBook\(|\bRestingEntry\b") && !code.Contains("[Obsolete") && !code.Contains("Enum.Parse") && !code.Contains("GetMethod(") && !code.Contains("GetProperty("),
			"typed APIs only: no Gate / hostGate / sandboxBook, no Obsolete members, no Enum.Parse or reflection by name");
		Check(!code.Contains("HashSet<double>") && code.Contains("internal enum EPs21Kind { Poc = 0, Vah = 1, Val = 2 }"), "keys: no raw-price HashSet<double>; levels keyed by (sessionKey, EPs21Kind) (G10b)");

		// Cost floor: one call site, resolved in StartCalc after the run reset (one startup Warning on a no-cost row).
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }"), "cost floor: optionalCostFloor(1) resolved once per run (one call site)");
		Check(!code.Contains("requireCostFloor(") && !code.Contains("costFloorTicks("), "cost floor: no hard requireCostFloor / costFloorTicks for a missing cost row");
		string reset = Between(code, "private void resetRun()", "private void resetTrade()");
		Check(reset.Contains("m_floorResolved = false;"), "cost floor: m_floorResolved reset in resetRun");
		Check(reset.Contains("m_tr.Clear();") && reset.Contains("m_vp.Clear();") && reset.Contains("m_lastSeenEnd = 0;") && reset.Contains("m_pending = null;") && reset.Contains("m_sent = false;"), "reset (R2): resetRun clears the tracked levels, used keys and buffer (m_tr.Clear), the profile map, the marker and the pending touch");
		string start = Between(code, "protected override void StartCalc()", "private void resetRun()");
		Check(start.Substring(start.IndexOf('{') + 1).TrimStart().StartsWith("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));", StringComparison.Ordinal), "StartCalc: sizerNeeds is the first statement");
		Check(Regex.IsMatch(start, @"DevelopingSource = EDevelopingSource\.Own; OwnProfileWindow = EOwnProfileWindow\.Rth;\s*/\*[\s\S]*?\*/\s*DvpConfig\.journalFits = DvpConfig\.journalRails = traceOn\(ETraceLevel\.Verbose\);\s*(/\*[\s\S]*?\*/)?\s*base\.StartCalc\(\);"), "StartCalc: Own RTH profiles re-applied before base.StartCalc");
		Check(Regex.IsMatch(start, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);") && start.Contains("_Ps21Rules.InputProblems(") && start.Contains("m_invalid = true;"), "StartCalc: resetRun, ensureFloor, then the input check (Error, no trades)");
		Check(start.Contains("if (!_Ps21Rules.TouchStartValid(TouchStartHHMM))") && start.Contains("throw new ArgumentException(\"_PS_21_NakedLevelReaction: TouchStartHHMM("), "StartCalc: an invalid TouchStartHHMM throws an ArgumentException (section 8.1)");
		Check(!code.Contains("NeedsDaily") && !code.Contains("DailyConfig.dataStream") && !code.Contains("PriceActionConfig"), "M-DAILY / PriceAction not used (Data3 serves only ThreeCap)");
		string create = Between(code, "protected override void Create()", "protected override void StartCalc()");
		Check(create.Contains("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;") && create.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;")
			&& create.Contains("EventConfig.enabled = true;") && create.Contains("GxOrderPrefix = \"PS21\"; createGxOrders();"), "Create: Own RTH profiles, the roll table, the event calendar and the GX orders");
		Check(start.Contains("if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;"), "rolls: Off on a non-futures symbol");

		// Defaults (section 8.1).
		string ctor = Between(code, "public _PS_21_NakedLevelReaction(object _ctx) : base(_ctx)", "protected override string PortfolioFamily");
		Check(ctor.Contains("NoEntryMinutesBeforeFlat = 25;") && ctor.Contains("Side = ESide.Both; LevelSet = EPs21LevelSet.Poc; MaxAgeSessions = 20; TouchStartHHMM = 945;") && ctor.Contains("DeltaAtrLong = 0.10; DeltaAtrShort = 0.10;")
			&& ctor.Contains("DeltaMinTicksLong = 2; DeltaMinTicksShort = 2;") && ctor.Contains("StopBufferTicksLong = 1; StopBufferTicksShort = 1;") && ctor.Contains("TargetRLong = 1.0; TargetRShort = 1.0;") && ctor.Contains("NewsExitMinutes = 0;")
			&& ctor.Contains("SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;"),
			"defaults: Both, Poc, 20 sessions, 09:45, delta 0.10 x ATR5 / 2 ticks, buffer 1, 1 R, news off, cut-off 25, the #159 sizer defaults");
		foreach (string inp in new[] { "NoEntryMinutesBeforeFlat", "Side", "LevelSet", "MaxAgeSessions", "TouchStartHHMM", "DeltaAtrLong", "DeltaAtrShort", "DeltaMinTicksLong", "DeltaMinTicksShort", "StopBufferTicksLong", "StopBufferTicksShort", "TargetRLong", "TargetRShort", "NewsExitMinutes", "SizingMode", "AllocationPct", "RiskPct", "MaxAdvPct", "FixedContracts", "AdvDataStream" })
			Check(Regex.IsMatch(code, @"\[Input\]\s*public\s+\w+\s+" + inp + @"\s*\{ get; set; \}"), "input: " + inp + " is a native [Input] property");
		Check(Count(code, "[Input] public ") == 20, "inputs: exactly the 20 spec inputs (" + Count(code, "[Input] public ") + ")");
		Check(code.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && code.Contains("public enum EPs21LevelSet { Poc, ValueEdges }") && Regex.IsMatch(code, @"\[Input\] public ESide Side\b") && Regex.IsMatch(code, @"\[Input\] public EPs21LevelSet LevelSet\b"), "inputs: typed nested ESide and EPs21LevelSet");

		// Intra-bar order (section 4): day reset -> exitBar -> unfilled -> IsExist(2) -> levels -> new 5-minute bar -> passive use -> rejection -> touch.
		string calc = Between(code, "protected override void CalcBar()", "private void dropUnfilled()");
		int iDay = calc.IndexOf("newDay();", StringComparison.Ordinal), iNews = calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), iEx = calc.IndexOf("exitBar();", StringComparison.Ordinal), iDrop = calc.IndexOf("dropUnfilled();", StringComparison.Ordinal);
		int iG = calc.IndexOf("if (!IsExist(2)) { logMissingData(\"Data2\"); return; }", StringComparison.Ordinal), iLv = calc.IndexOf("stepLevels();", StringComparison.Ordinal), iNew = calc.IndexOf("newSignalBar()", StringComparison.Ordinal);
		int iPas = calc.IndexOf("if (busy && window) passiveUse();", StringComparison.Ordinal), iRej = calc.IndexOf("if (fresh && m_pending != null) rejection(day);", StringComparison.Ordinal), iTch = calc.IndexOf("if (pos == 0 && !m_sent && m_pending == null && window) touch(day);", StringComparison.Ordinal);
		Check(iDay > 0 && iNews > iDay && iEx > iNews && iDrop > iEx && iG > iDrop && iLv > iG && iNew > iLv && iPas > iNew && iRej > iPas && iTch > iRej,
			"intra-bar order: day reset, GxMinutesToNews, exitBar, the unfilled guard, the Data2 guard, the level step, the new-bar flag, the passive use, the rejection, the touch");
		Check(calc.Contains("bool busy = pos != 0 || m_sent || m_pending != null;") && calc.Contains("bool window = _Ps21Rules.InTouchWindow(ToEastern(Bars.Time[0]).TimeOfDay, m_touchStart, entryOpen());"), "busy (position, pending entry or pending touch) and the touch window by ET close time with entryOpen()");
		Check(code.IndexOf("HtfClosedBar(2,", StringComparison.Ordinal) > code.IndexOf("protected override void CalcBar()", StringComparison.Ordinal), "Data2: every HtfClosedBar(2, ...) call sits in the helpers CalcBar reaches after the IsExist(2) guard");
		Check(Regex.IsMatch(calc, @"if \(Bars\.Status != EBarState\.Close\) return;"), "closed Data1 bars only (typed EBarState)");
		Check(Between(code, "private void newDay()", "private void stepLevels()").Contains("m_pending = null;"), "day reset (section 4 step 1): the pending touch is cleared");

		// Levels (section 3).
		string lv = Between(code, "private void stepLevels()", "private void passiveUse()");
		Check(lv.Contains("int barNo = Bars.FullSymbolData.Current;") && !lv.Contains("Bars.CurrentBar"), "levels: barNo is the 1-based Status Bar # (the unit of e.endBar), not Bars.CurrentBar");
		int pPush = lv.IndexOf("m_tr.PushBar(barNo, Bars.High[0], Bars.Low[0]);", StringComparison.Ordinal), pReg = lv.IndexOf("m_tr.Register(e.endBar, e.startBar, e.poc, e.vah, e.val, eps)", StringComparison.Ordinal), pPrune = lv.IndexOf("m_tr.Prune(MaxAgeSessions)", StringComparison.Ordinal), pRoll = lv.IndexOf("(e.crossesRoll || profileCrossesRoll(e))", StringComparison.Ordinal), pUpd = lv.IndexOf("m_tr.UpdateNaked(Bars.High[0], Bars.Low[0], eps);", StringComparison.Ordinal);
		Check(pPush > 0 && pReg > pPush && pPrune > pReg && pRoll > pPrune && pUpd > pRoll, "levels: buffer, register (replay), prune, roll exclusion, naked update in that order");
		Check(lv.Contains("OwnCompletedProfiles(1)") && lv.Contains("OwnCompletedProfiles(MaxAgeSessions + 1)") && lv.Contains("!e.isPartial &&") && lv.Contains("for (int i = done.Count - 1; i >= 0; i--)"), "levels: completed Own RTH profiles (OwnCompletedProfiles), oldest first, isPartial skipped");
		Check(lv.Contains("double eps = _Ps21Rules.Eps(orderTick());"), "levels: eps = tick x 1e-6 (R1)");

		// ATR5 (section 3, G9).
		string atr = Between(code, "private double atr5()", "private void touch(");
		Check(Regex.IsMatch(atr, @"HtfClosedBar\(2, k, out t") && Regex.IsMatch(atr, @"HtfClosedBar\(2, k \+ 1, out t1") && atr.Contains("_Ps21Rules.Contiguous(t, t1)") && atr.Contains("_Ps21Rules.MeanAtr(tr)"), "ATR5: the closed Data2 loop with the gap / halt rule, simple mean");

		// Touch, rejection, entry.
		string touch = Between(code, "private void touch(DateTime day)", "private void rejection(DateTime day)");
		int tWarm = touch.IndexOf("\"warmup\"", StringComparison.Ordinal), tTouch = touch.IndexOf("_Ps21Rules.Touched(", StringComparison.Ordinal), tUsed = touch.IndexOf("lv.Used = true;", StringComparison.Ordinal), tNow = touch.IndexOf("if (m_last5 >= m_pending.Time) rejection(day);", StringComparison.Ordinal);
		Check(touch.Contains("_Ps21Tracker.Nearest(m_tr.Candidates(LevelSet == EPs21LevelSet.ValueEdges), c1)") && touch.Contains("double c1 = Bars.Close[1];") && tWarm > 0 && tTouch > tWarm && tUsed > tTouch && tNow > tUsed,
			"touch: the nearest candidate to Bars.Close[1]; warmup before the touch (level not used); the touch uses the level, then a same-bar 5-minute close is judged at once");
		string rej = Between(code, "private void rejection(DateTime day)", "private bool rollDay(");
		Check(rej.Contains("if (t == null || m_last5 < t.Time) return;") && rej.Contains("_Ps21Rules.Rejected(t.Side, m_c5, t.Level)") && rej.Contains("\"no-rejection\"") && rej.Contains("\"entry-cutoff\""), "rejection: the first closed 5-minute bar at or after the touch, strict close, discarded at the cut-off");
		string sig = Between(code, "private void signalBar(", "private void marketEntry(");
		int sSide = sig.IndexOf("\"side-off\"", StringComparison.Ordinal), sGate = sig.IndexOf("gateKey(day)", StringComparison.Ordinal), sStop = sig.IndexOf("\"stop-beyond-entry\"", StringComparison.Ordinal), sMkt = sig.IndexOf("marketEntry(", StringComparison.Ordinal);
		Check(sig.Contains("double entry = Bars.Close[0];") && sig.Contains("_Ps21Rules.StopLevel(side, t.Level, side > 0 ? StopBufferTicksLong : StopBufferTicksShort, tick)") && sig.Contains("_Ps21Rules.Widen(side, entry, structural, m_floorTicks * tick)")
			&& sSide > 0 && sGate > sSide && sStop > sGate && sMkt > sStop, "signal: planned entry Bars.Close[0], the level stop widened to the floor, then side-off, the gates and stop-beyond-entry before marketEntry");
		string gate = Between(code, "private string gateKey(DateTime day)", "private string gateDetail(");
		Check(code.Contains("return IsRollWindow(day) || rollOn(1);") && gate.Contains("\"roll-window\"") && gate.Contains("EventBlackout") && gate.Contains("newsWindow()") && gate.Contains("!entryOpen()"), "gates: roll window (IsRollWindow(day) || rollOn(1)), EventBlackout, the news window, the cut-off");
		string mk = Between(code, "private void marketEntry(", "private void configureGx(");
		int mP = mk.IndexOf("proposeSize(side, entry, structural, widened)", StringComparison.Ordinal), mO = mk.IndexOf("!entryOpen()", StringComparison.Ordinal), mPl = mk.IndexOf("exitPlan(side > 0, entry, structural, q, mkt, name)", StringComparison.Ordinal), mS = mk.IndexOf("?.Send(q);", StringComparison.Ordinal);
		Check(mP > 0 && mO > mP && mPl > mO && mS > mPl && mk.Contains("m_sent = true;") && Count(mk, "exitDisarm();") >= 2 && mk.Contains("(entryOpen() ? m_le : null)?.Send(q);") && mk.Contains("(entryOpen() ? m_se : null)?.Send(q);"),
			"entry: sizer, cut-off, exitPlan, then the market Send in the same CalcBar; an entry not sent drops the GX arm; m_sent on send");
		Check(mk.Contains("if (q < 1) { sizeZero(side, entry, widened);") && code.Contains("logSkip(\"size-0\"") && code.Contains("risk$/ct("), "sizer: q < 1 skips with a size-0 line naming risk$ per contract");
		Check(!Regex.IsMatch(code, @"Math\.Min\(\s*q\s*,|maxContracts|MaxContracts|q\s*=\s*Math\.Min") && !code.Contains("portfolioArm("), "sizer: no position-size cap, no portfolioArm");
		string drop = Between(code, "private void dropUnfilled()", "private void newDay()");
		Check(drop.Contains("if (!m_sent) return;") && drop.Contains("if (GxArmed) { exitDisarm(); logSkip(\"unfilled\""), "unfilled: the next-bar m_sent guard drops the GX arm while flat (PS-19:514)");
		Check(Between(code, "private void newDay()", "private void stepLevels()").Contains("if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();"), "day reset: a stale GX arm is dropped while flat");

		// GX (section 5).
		string g = Between(code, "private void configureGx(", "private ExitMarket market(");
		Check(g.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && g.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && g.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && g.Contains("GxConfig.FinalTargetValue = _Ps21Rules.TargetDistance(entry, widened, targetR);")
			&& g.Contains("GxConfig.BreakEven = EBreakEven.Off;") && g.Contains("GxConfig.TrailMode = ETrailMode.None;") && g.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && g.Contains("GxConfig.FlatByHHMM = -1;") && g.Contains("GxConfig.MaxHoldDays = 0;")
			&& g.Contains("GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;") && g.Contains("GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;") && g.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;"), "GX: every field explicit (EntryProvided, SingleTarget Points = TargetR x R, BE off, no trail, FlatBy -1, no time stop)");
		Check(code.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);") && code.Contains("mkt.FloorTicks = m_floorTicks;"), "GX: Data1 bar minutes and the cost floor ticks");
		Check(Count(code, "OrderCreator.") == 2 && code.Contains("\"PS21LE\", EOrderAction.Buy") && code.Contains("\"PS21SE\", EOrderAction.SellShort") && !Regex.IsMatch(code, @"EOrderAction\.(Sell|BuyToCover)\b"), "orders: PS21LE / PS21SE market only; exits are GX's");
		Check(code.Contains("EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;") && code.Contains("return !double.IsNaN(m) && m > 0 && m < NewsExitMinutes + barMinutes(1);"), "news: tier-1 -2/+10 blackout and the NewsExitMinutes window");

		// Logging (section 9).
		foreach (string key in new[] { "warmup", "no-level", "no-rejection", "stop-beyond-entry", "roll-window", "news", "event-blackout", "side-off", "size-0", "unfilled", "entry-cutoff", "touch-while-busy" })
			Check(code.Contains("\"" + key + "\""), "logging: the " + key + " skip key");
		Check(code.Contains("ID + \" CFG v(\"") && code.Contains("ID + \" TOUCH time(\"") && code.Contains("ID + \" SIGNAL side(\"") && code.Contains("ID + \" EXIT side(\"") && code.Contains("logSignal(ID, side,") && code.Contains("journalArm(name, entry, widened, target, ctx);"), "logging: CFG, TOUCH, SIGNAL, EXIT, logSignal and journalArm lines");
		Check(Regex.IsMatch(code, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(code, @"\.ToString\(\s*""[hH]{2}:mm") && !code.Contains("$\""), "logging: invariant HH:mm with the colon escaped; no interpolated strings");

		// Header section 17 (seven fields per input, explicit Range).
		foreach (string inp in new[] { "Side", "LevelSet", "MaxAgeSessions", "TouchStartHHMM", "DeltaAtrLong / DeltaAtrShort", "DeltaMinTicksLong / DeltaMinTicksShort", "StopBufferTicksLong / StopBufferTicksShort", "TargetRLong / TargetRShort", "NewsExitMinutes", "NoEntryMinutesBeforeFlat", "SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream" })
		{
			Match hm = Regex.Match(src, @"// Input: " + Regex.Escape(inp) + @"\r?\n");
			int hi = hm.Success ? hm.Index : -1;
			string blk = hi < 0 ? "" : src.Substring(hi, Math.Min(2000, src.Length - hi));
			Match nx = Regex.Match(blk, @"\n//\r?\n"); if (nx.Success) blk = blk.Substring(0, nx.Index);
			Check(hi >= 0 && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"),
				"header section 17: " + inp + " has all seven fields and an explicit Range");
		}
		Check(src.Contains("// Data2: @ES 5-minute") && src.Contains("AdvDataStream = 3") && src.Contains("RollDetection = Table (the CME roll-date table"), "header: chart layout (Data2 5-minute, Data3 daily AdvDataStream = 3) and the roll table");
	}
}
