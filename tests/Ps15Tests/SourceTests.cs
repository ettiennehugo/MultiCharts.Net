using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring the off-MC rules cannot run (the cost floor, StartCalc order, the input
// header, typed APIs, the composite warm-up, the Data2 reads, the intra-bar order, the entry path and the GX wiring). Paths are relative to tests/Ps15Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Ps15.cs"));
		string code = Regex.Replace(src, @"//[^\n]*", "");

		// File layout (section 14 item 8): rebuilt in place, the pure rules outside #if !PS15_OFFMC, the strategy class inside it.
		int iIf = code.IndexOf("#if !PS15_OFFMC", StringComparison.Ordinal);
		Check(iIf > 0 && code.IndexOf("internal static class _Ps15Rules", StringComparison.Ordinal) < iIf && code.IndexOf("internal sealed class _Ps15Day", StringComparison.Ordinal) < iIf
			&& code.IndexOf("public class _PS_15_LVNTraverseAfter : _VolumeProfileFuturesBase", StringComparison.Ordinal) > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: rules outside, class _PS_15_LVNTraverseAfter inside #if !PS15_OFFMC");
		Check(code.Contains("[IOGMode(IOGMode.Disabled)]") && code.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "IOG disabled; PortfolioFamily PS");
		Check(src.Contains("// Rules version: specs/strategies/26-ps-15-lvn-traverse-after-acceptance.md Rev 1.2"), "header names spec 26 Rev 1.2");

		// Typed MultiCharts APIs only; C# 7.3 style.
		Check(!Regex.IsMatch(code, @"Enum\.Parse|GetProperty\(|GetMethod\(|GetField\(|InvokeMember|\$""") && !Regex.IsMatch(code, @"\[Obsolete"), "typed APIs: no Enum.Parse / reflection by name, no interpolated strings, no Obsolete members");
		Check(Regex.IsMatch(code, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(code, @"\.ToString\(\s*""[hH]{2}:mm") && !Regex.IsMatch(code, @"""hh:mm"""), "time format: the colon is escaped, invariant culture");

		// StartCalc order: sizerNeeds first; DevelopingSource / OwnProfileWindow re-applied before base.StartCalc; floor resolved once after resetRun.
		string sc = Between(code, "protected override void StartCalc()", "private void resetRun()");
		int iSizer = sc.IndexOf("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));", StringComparison.Ordinal), iDev = sc.IndexOf("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;", StringComparison.Ordinal), iBase = sc.IndexOf("base.StartCalc();", StringComparison.Ordinal);
		Check(iSizer >= 0 && sc.Substring(0, iSizer).Trim().EndsWith("{", StringComparison.Ordinal) && iDev > iSizer && iBase > iDev && Regex.IsMatch(sc, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"),
			"StartCalc: sizerNeeds first, Own / Rth re-applied before base.StartCalc, then resetRun and ensureFloor");
		Check(code.Contains("HtfStreams = new[] { 2 };") && !code.Contains("NeedsDaily = true") && !code.Contains("DailyConfig.dataStream") && !code.Contains("PriceActionConfig"), "engines: M-MTF on Data2; M-DAILY and PRICEACTION not used");
		Check(Between(code, "protected override void Create()", "protected override void StartCalc()").Contains("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;")
			&& code.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;") && code.Contains("if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;"), "Create: Own RTH profiles, roll table");
		Check(code.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"), "Create: the tier-1 event calendar -2/+10, no flatten");

		// Cost floor (Ettienne 2026-12-20): optionalCostFloor(1) once per run, reset in resetRun, the stored m_floorTicks for widening.
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Between(code, "private void resetRun()", "private void resetTrade()").Contains("m_floorResolved = false;")
			&& !code.Contains("requireCostFloor(") && code.Contains("_Ps15Rules.Widen(side, entry, structural, m_floorTicks * tick)") && code.Contains("mkt.FloorTicks = m_floorTicks;"), "cost floor: optionalCostFloor(1) once per run (no-cost row = one Warning, stop unchanged), m_floorTicks for the widening");

		// Intra-bar order (section 4): GxMinutesToNews, exitBar, the Data2 guard, one new-bar flag, then the sampling and the setup.
		string calc = Between(code, "protected override void CalcBar()", "private void dropUnfilled()");
		int cNews = calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), cExit = calc.IndexOf("exitBar();", StringComparison.Ordinal), cGuard = calc.IndexOf("if (!IsExist(2)) { logMissingData(\"Data2\"); return; }", StringComparison.Ordinal),
			cNew = calc.IndexOf("bool newBar = newSignalBar();", StringComparison.Ordinal), cSample = calc.IndexOf("sampleLevels(day);", StringComparison.Ordinal), cSig = calc.IndexOf("if (newBar) signalBar(day);", StringComparison.Ordinal);
		Check(calc.Contains("if (Bars.Status != EBarState.Close) return;") && cNews > 0 && cExit > cNews && cGuard > cExit && cNew > cGuard && cSample > cNew && cSig > cSample, "CalcBar: closed bars; GxMinutesToNews -> exitBar -> IsExist(2) guard -> new-bar flag -> sampling -> setup");
		Check(calc.IndexOf("m_st.Roll(day)", StringComparison.Ordinal) < cExit && calc.Contains("if (pos != 0 || m_invalid) return;"), "CalcBar: the day reset before exitBar; no setup while in a position or with invalid inputs");
		// Data2 is read only through HtfClosedBar(2, (the new-bar flag and ATR5), never averageTrueRange or BarsOfData(2).Close.
		Check(Count(code, "HtfClosedBar(2, ") == 2 && !code.Contains("averageTrueRange(") && !Regex.IsMatch(code, @"BarsOfData\(2\)\.(Close|High|Low|Open)\["), "Data2: closed bars only through HtfClosedBar(2, ...); no averageTrueRange");
		// RTH by ET close time, not IsRth(); the levels sampled on the first RTH Data1 bar (09:31 ET).
		Check(!code.Contains("IsRth()") && code.Contains("m_rth5 = IsRthValueBarEt(ToEastern(t5));") && code.Contains("if (!m_st.Sampled && IsRthValueBarEt(ToEastern(Bars.Time[0]))) sampleLevels(day);"), "RTH: IsRthValueBarEt on the ET close (not IsRth()); levels sampled at the first RTH Data1 bar");
		Check(code.Contains("if (m_rth5) { m_prevRth = m_lastRth; m_lastRth = c5; m_c5 = c5; }") && !Between(code, "private void newDay()", "private void sampleLevels(").Contains("m_lastRth"), "I11a: the previous RTH 5-minute close is carried across the overnight session (not cleared at the day reset)");
		// Composite warm-up: the completed-profile count before Composite().
		string smp = Between(code, "private void sampleLevels(", "private bool newSignalBar()");
		Check(smp.IndexOf("migrationProfiles(1, CompositeSessions).Count", StringComparison.Ordinal) > 0 && smp.IndexOf("if (m_completed >= CompositeSessions) { try { comp = Composite(1, CompositeSessions); }", StringComparison.Ordinal) > smp.IndexOf("migrationProfiles(", StringComparison.Ordinal)
			&& smp.Contains("comp.crossesRoll") && smp.Contains("double atr = atr5();") && smp.Contains("m_st.Sample(skip, lvnLow, lvnHigh, atr, LvnWidthAtrLong, LvnWidthAtrShort);"), "levels: count completed profiles, then Composite(1, CompositeSessions), crossesRoll, ATR5 and per-side widths");
		Check(code.Contains("if (BarsOfData(2).CurrentBar < n + 2) return double.NaN;") && code.Contains("return _Ps15Rules.Atr(t, h, l, c, n, _Ps15Rules.SignalMinutes);"), "ATR5: closed-bar loop, NaN in warm-up, the 5-minute spacing guard");

		// Entry path: attempt-used -> opening block -> Spend -> no-target -> stop-beyond-entry -> side-off -> gates -> sizer -> exitPlan -> Send.
		string sig = Between(code, "private void signalBar(", "private void marketEntry(");
		int sUsed = sig.IndexOf("if (m_st.Used)", StringComparison.Ordinal), sOpen = sig.IndexOf("_Ps15Rules.OpeningBlocked(d1Et)", StringComparison.Ordinal), sSpend = sig.IndexOf("m_st.Spend();", StringComparison.Ordinal),
			sTgt = sig.IndexOf("\"no-target\"", StringComparison.Ordinal), sStop = sig.IndexOf("\"stop-beyond-entry\"", StringComparison.Ordinal), sSide = sig.IndexOf("\"side-off\"", StringComparison.Ordinal), sGate = sig.IndexOf("gateKey(day)", StringComparison.Ordinal), sMkt = sig.IndexOf("marketEntry(side,", StringComparison.Ordinal);
		Check(sUsed > 0 && sOpen > sUsed && sSpend > sOpen && sTgt > sSpend && sStop > sTgt && sSide > sStop && sGate > sSide && sMkt > sGate, "entry order: attempt-used, opening-block (attempt kept), Spend, no-target, stop-beyond-entry, side-off, gates, then the entry (section 4 steps 4-7)");
		Check(sig.Contains("double entry = m_c5, mid = z.Mid;") && sig.Contains("_Ps15Rules.EdgeStop(side, z.Low, z.High, side > 0 ? StopBufferTicksLong : StopBufferTicksShort, tick)") && sig.Contains("_Ps15Rules.FarTarget(side, z.Low, z.High, side > 0 ? TargetOffsetTicksLong : TargetOffsetTicksShort, tick)"),
			"entry: planned entry = the 5-minute signal close; stop at the near edge -/+ buffer; target at the far edge -/+ offset");
		Check(sig.Contains("if (!m_rth5 || !m_st.HasLevels) return;") && sig.Contains("m_st.Step(m_c5, m_prevRth, MidBarsLong, MidBarsShort, m_events, out lvn)"), "traverse: RTH 5-minute closes only, with the previous RTH close");
		string gate = Between(code, "private string gateKey(", "private string gateDetail(");
		Check(gate.Contains("if (rollDay(day)) return \"roll-window\";") && gate.Contains("if (EventBlackout) return \"event-blackout\";") && gate.Contains("if (newsWindow()) return \"news\";") && gate.Contains("if (!entryOpen()) return \"entry-cutoff\";")
			&& code.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }"), "gates: roll window (IsRollWindow(day) || rollOn(1)), EventBlackout, newsWindow(), the entry cut-off");
		string ent = Between(code, "private void marketEntry(", "private void configureGx(");
		int eProp = ent.IndexOf("proposeSize(side, entry, structural, widened)", StringComparison.Ordinal), eOpen = ent.IndexOf("!entryOpen()", StringComparison.Ordinal), ePlan = ent.IndexOf("exitPlan(side > 0, entry, structural, q, mkt, name)", StringComparison.Ordinal), eSend = ent.IndexOf("?.Send(q);", StringComparison.Ordinal);
		Check(eProp > 0 && eOpen > eProp && ePlan > eOpen && eSend > ePlan && ent.Contains("(entryOpen() ? m_le : null)?.Send(q);") && ent.Contains("(entryOpen() ? m_se : null)?.Send(q);") && ent.Contains("if (q < 1) { sizeZero("), "entry: sizer (size-0 when q < 1), entryOpen, exitPlan, then Send through entryOpen()");
		Check(Regex.IsMatch(ent, @"if \(double\.IsNaN\(gxStop\)\) \{ if \(GxArmed\) exitDisarm\(\);") && Regex.IsMatch(ent, @"if \(!open\) \{ exitDisarm\(\);") && Between(code, "private void dropUnfilled()", "private void newDay()").Contains("if (GxArmed) { exitDisarm(); logSkip(\"unfilled\"")
			&& Between(code, "private void newDay()", "private void sampleLevels(").Contains("if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();"), "GX arm: dropped (exitDisarm) when the plan or the Send fails, when a market entry did not fill, and at the day reset while flat");
		Check(code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }") && !Regex.IsMatch(code, @"\bhostGate\(|\bentryCutoff\(|\bsandboxBook\(|\bRestingEntry\b|\bEGxPreset\b|\bEEntryGate\b|\bhonorExit\("), "own-entry entryOpen(); no Gate / ExitMode / sandboxBook");
		Check(Count(code, "OrderCreator.") == 2 && code.Contains("\"PS15LE\", EOrderAction.Buy") && code.Contains("\"PS15SE\", EOrderAction.SellShort") && code.Contains("GxOrderPrefix = \"PS15\"; createGxOrders();") && !Regex.IsMatch(code, @"EOrderAction\.(Sell|BuyToCover)\b"), "orders: PS15LE / PS15SE only; GX creates the exits");
		Check(!Regex.IsMatch(code, @"Math\.Min\(\s*q\s*,|maxContracts|MaxContracts"), "sizing: no position-size cap beyond the shared sizer");

		// GX configuration (section 5).
		string gx = Between(code, "private void configureGx(", "private ExitMarket market(");
		foreach (string line in new[] { "GxConfig.InitialStop = EInitialStop.EntryProvided;", "GxConfig.TargetMode = ETargetMode.SingleTarget;", "GxConfig.FinalTargetUnit = ETriggerUnit.Points;", "GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);",
			"GxConfig.BreakEven = EBreakEven.Off;", "GxConfig.TrailMode = ETrailMode.None;", "GxConfig.SessionExit = ESessionExit.FlatBy;", "GxConfig.FlatByHHMM = -1;", "GxConfig.MaxHoldDays = 0;", "GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;",
			"GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;", "GxConfig.NewsExitMinutes = NewsExitMinutes;" })
			Check(gx.Contains(line), "GX: " + line);
		Check(code.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);") && !code.Contains("GxInvalidate") && Regex.IsMatch(code, @"GxMinutesToNews = minutesToNews\(\);\s*exitBar\(\);"), "GX: Data1 bar minutes, no GxInvalidate, GxMinutesToNews before exitBar");
		Check(code.Contains("return !double.IsNaN(m) && m > 0 && m < NewsExitMinutes + barMinutes(1);"), "news window: 0 < MinutesTo(T1) < NewsExitMinutes + bar minutes");

		// Inputs: typed nested ESide, Long / Short pairs, the locked defaults.
		Check(code.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && Regex.IsMatch(code, @"\[Input\] public ESide Side \{ get; set; \}") && code.Contains("if (Side == ESide.LongOnly && side < 0 || Side == ESide.ShortOnly && side > 0) { logSkip(\"side-off\""), "Side: nested ESide, side-off skip");
		foreach (string pair in new[] { "LvnWidthAtr", "MidBars", "StopBufferTicks", "TargetOffsetTicks" })
			Check(Regex.IsMatch(code, @"\[Input\] public \w+ " + pair + @"Long \{") && Regex.IsMatch(code, @"\[Input\] public \w+ " + pair + @"Short \{"), "inputs: " + pair + " Long / Short pair");
		string ctor = Between(code, "public _PS_15_LVNTraverseAfter(object _ctx) : base(_ctx)", "protected override string PortfolioFamily");
		foreach (string d in new[] { "NoEntryMinutesBeforeFlat = 25;", "Side = ESide.Both; CompositeSessions = 5;", "LvnWidthAtrLong = 0.5; LvnWidthAtrShort = 0.5;", "MidBarsLong = 3; MidBarsShort = 3;", "StopBufferTicksLong = 1; StopBufferTicksShort = 1;",
			"TargetOffsetTicksLong = 2; TargetOffsetTicksShort = 2;", "NewsExitMinutes = 0;", "SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;" })
			Check(ctor.Contains(d), "defaults: " + d);
		Check(Count(code, "[Input]") == 19, "inputs: 19 native [Input] properties (13 strategy + 6 sizer), found " + Count(code, "[Input]"));
		// Header section 17: every input with the seven fields and an explicit Range (no dash placeholder).
		foreach (string inp in new[] { "Side", "CompositeSessions", "LvnWidthAtrLong / LvnWidthAtrShort", "MidBarsLong / MidBarsShort", "StopBufferTicksLong / StopBufferTicksShort", "TargetOffsetTicksLong / TargetOffsetTicksShort", "NewsExitMinutes", "NoEntryMinutesBeforeFlat",
			"SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream" })
		{
			Match hm = Regex.Match(src, @"// Input: " + Regex.Escape(inp) + @"\r?\n");
			string blk = hm.Success ? src.Substring(hm.Index, Math.Min(1800, src.Length - hm.Index)) : "";
			Match nx = Regex.Match(blk, @"\n//\r?\n"); if (nx.Success) blk = blk.Substring(0, nx.Index);
			Check(hm.Success && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"),
				"header section 17: " + inp + " has all seven fields and an explicit Range");
		}
		Check(src.Contains("RiskPct 0.01") && src.Contains("0 < RiskPct <= 1"), "header: RiskPct is a fraction (0, 1], default 0.01");

		// Logging (section 9).
		foreach (string key in new[] { "warmup", "no-composite", "composite-crosses-roll", "traverse-expired", "traverse-failed", "through-far-edge", "opening-block", "no-target", "stop-beyond-entry", "roll-window", "news", "event-blackout", "side-off", "size-0", "attempt-used", "entry-cutoff" })
			Check(code.Contains("\"" + key + "\""), "skip key " + key);
		Check(code.Contains("ID + \" CFG v(\"") && code.Contains("ID + \" LEVEL day(\"") && code.Contains("candidates(long \"") && code.Contains("atr5(\"") && code.Contains("ID + \" STEP1 side(\"") && code.Contains("trace(ETraceLevel.Verbose, ID + \" STEP1")
			&& code.Contains("ID + \" SIGNAL side(\"") && code.Contains("ID + \" EXIT side(\"") && code.Contains("logSignal(ID, side,") && code.Contains("journalArm(name, entry, widened, target, ctx);"), "logging: CFG, LEVEL (candidates, atr5), STEP1 at Verbose, SIGNAL, EXIT, logSignal, journalArm");
		Check(!code.Contains("File.WriteAllText") && !code.Contains("StreamWriter"), "logging: through the base trace (per-line File.AppendAllText), no own writers");
	}
}
