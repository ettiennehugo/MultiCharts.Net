using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring the off-MC rules cannot run (the cost floor, Create / StartCalc order, the ChartSession
// cell, Data2 / ATR5 reads, the input header, typed APIs, the intra-bar order, the entry path and skip order, the GX and Trail wiring, the logging).
// Paths are relative to tests/Vw03Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }
	static int At(string s, string what) { return s.IndexOf(what, StringComparison.Ordinal); }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Vw03.cs")).Replace("\r\n", "\n");
		string code = Regex.Replace(src, @"//[^\n]*", "");

		// File layout (section 10): the pure rules outside #if !VW03_OFFMC, the strategy class inside it; class and file name kept (section 14 item 8).
		int iIf = At(code, "#if !VW03_OFFMC"), iRules = At(code, "internal static class _Vw03Rules"), iDay = At(code, "internal sealed class _Vw03Day"), iCls = At(code, "public class _VW_03_BandExpansionContinuation : _VolumeProfileFuturesBase");
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iDay > 0 && iDay < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _Vw03Rules / _Vw03Day outside #if !VW03_OFFMC, _VW_03_BandExpansionContinuation inside it");
		Check(src.Contains("// Rules version: specs/strategies/21-vw-03-sigma-band-expansion-continuation.md Rev 1.2") && code.Contains("private const string RulesVersion = \"spec21-rev1.2\";"), "header and CFG name spec 21 Rev 1.2");
		Check(code.Contains("public _VW_03_BandExpansionContinuation(object _ctx) : base(_ctx)") && code.Contains("[IOGMode(IOGMode.Disabled)]"), "class kept, IOG disabled");
		Check(code.Contains("protected override string PortfolioFamily { get { return \"VW\"; } }"), "M-PORT: PortfolioFamily = VW (section 6)");
		Check(!Regex.IsMatch(code, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bentryGateNeeds\(|\bsandboxBook\(|\bRestingEntry\b|\bm_resting\b|\bhonorExit\(|\bm_sigHist\b|\bm_vwHist\b|\bwiden\(|\bsized\("),
			"rebuild: the port's Gate, ExitMode EGxPreset, honorExit, hostGate / entryCutoff, sandboxBook / RestingEntry, the Data1 sample lists and the per-call widen() are gone (section 12)");
		Check(!code.Contains("[Obsolete") && !Regex.IsMatch(code, @"\bESandbox\w*|\bScaleQty\b"), "clean API: no [Obsolete] members, no sandbox-era sizing enums");
		Check(!Regex.IsMatch(code, @"Enum\.Parse|Enum\.TryParse|GetProperty\(|GetField\(|GetMethod\(|InvokeMember\("), "typed MultiCharts APIs only: no Enum.Parse by name, no reflection by member name");
		Check(src.Contains("// Chart: Data1 = 1-minute. Data2 = 5-minute. Data3 = 1-day (AdvDataStream)."), "header section 8: Data2 = 5-minute, Data3 = 1-day (AdvDataStream)");

		// Inputs (section 8): typed nested enums, Long / Short pairs, locked defaults, header section 17 with seven fields.
		foreach (string decl in new[] { "public enum ESide { Both, LongOnly, ShortOnly }", "public enum EVw03VwapAnchor { RthLocal, ChartSession }", "public enum EVw03Exit { BandTarget, Trail }",
			"[Input] public ESide Side { get; set; }", "[Input] public EVw03VwapAnchor VwapAnchor { get; set; }", "[Input] public EVw03Exit ExitMode { get; set; }", "[Input] public int SlopeBars { get; set; }",
			"[Input] public int NewsExitMinutes { get; set; }", "[Input] public int NoEntryMinutesBeforeFlat { get; set; }" })
			Check(code.Contains(decl), "input: " + decl);
		foreach (string pair in new[] { "BandSigma", "SlopeAtrPerBar", "SigmaExpandPct", "StopSigma", "TargetSigma" })
			Check(code.Contains("[Input] public double " + pair + "Long { get; set; }") && code.Contains("[Input] public double " + pair + "Short { get; set; }"), "Long / Short pair: " + pair + " (section 8.2)");
		string ctor = Between(code, "public _VW_03_BandExpansionContinuation(object _ctx) : base(_ctx)", "protected override string PortfolioFamily");
		foreach (string def in new[] { "NoEntryMinutesBeforeFlat = 25;", "Side = ESide.Both;", "VwapAnchor = EVw03VwapAnchor.RthLocal;", "ExitMode = EVw03Exit.BandTarget;", "BandSigmaLong = 2.0; BandSigmaShort = 2.0;",
			"SlopeAtrPerBarLong = 0.15; SlopeAtrPerBarShort = 0.15;", "SlopeBars = 6;", "SigmaExpandPctLong = 0.1; SigmaExpandPctShort = 0.1;", "StopSigmaLong = 1.0; StopSigmaShort = 1.0;", "TargetSigmaLong = 3.0; TargetSigmaShort = 3.0;", "NewsExitMinutes = 0;",
			"SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;" })
			Check(ctor.Contains(def), "constructor default: " + def);
		foreach (string inp in new[] { "Side", "VwapAnchor", "ExitMode", "BandSigmaLong", "BandSigmaShort", "SlopeAtrPerBarLong", "SlopeAtrPerBarShort", "SlopeBars", "SigmaExpandPctLong", "SigmaExpandPctShort",
			"StopSigmaLong", "StopSigmaShort", "TargetSigmaLong", "TargetSigmaShort", "NewsExitMinutes", "NoEntryMinutesBeforeFlat", "SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream" })
		{
			int hi = src.IndexOf("// Input: " + inp + "\n", StringComparison.Ordinal);
			string blk = hi < 0 ? "" : src.Substring(hi, Math.Min(1800, src.Length - hi));
			int nx = blk.IndexOf("\n//\n", StringComparison.Ordinal); if (nx > 0) blk = blk.Substring(0, nx);
			Check(hi >= 0 && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"),
				"header section 17: " + inp + " has all seven fields and an explicit Range");
		}
		Check(src.Contains("// Units: fraction, 0 to 1 with 1 = 100%") && !Regex.IsMatch(code, @"/\s*100(\.0)?\b"), "percent inputs are fractions 0-1 (no /100)");

		// Create (sections 3, 5, 7).
		string create = Between(code, "protected override void Create()", "protected override void StartCalc()");
		Check(create.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;") && !create.Contains("Vwap1Type"), "Create: the roll table; no Vwap1Type assignment (I2)");
		Check(create.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"), "Create: the event calendar is enabled (EventBlackout is false while EventConfig.enabled is false)");
		Check(create.Contains("GxOrderPrefix = \"VW03\"; createGxOrders();") && create.Contains("OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, \"VW03LE\", EOrderAction.Buy))") && create.Contains("OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, \"VW03SE\", EOrderAction.SellShort))")
			&& Count(code, "OrderCreator.") == 2, "Create: GX orders with prefix VW03 and only the two market entries VW03LE / VW03SE (Contracts.UserSpecified); no host exit orders");

		// StartCalc order (sections 3, 6, I2, N6): sizerNeeds first; the ChartSession Vwap1Type / Vwap1DataStream before base.StartCalc; then resetRun and the floor.
		string start = Between(code, "protected override void StartCalc()", "private void resetRun()");
		int sSizer = At(start, "sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));"), sVt = At(start, "if (VwapAnchor == EVw03VwapAnchor.ChartSession) { Vwap1Type = EVwapType.Session; Vwap1DataStream = 1; }"),
			sBase = At(start, "base.StartCalc();"), sReset = At(start, "resetRun();"), sFloor = At(start, "ensureFloor();"), sInputs = At(start, "_Vw03Rules.InputProblems(");
		Check(sSizer > 0 && sSizer < sVt && sVt < sBase && sBase < sReset && sReset < sFloor && sFloor < sInputs, "StartCalc: sizerNeeds first, the ChartSession cell before base.StartCalc (I2), then resetRun, ensureFloor and the input check");
		Check(Count(code, "Vwap1Type =") == 1 && !code.Contains("NeedsDaily") && !code.Contains("DailyConfig.") && !code.Contains("PriceActionConfig.") && !code.Contains("DevelopingSource"), "M-DAILY / PRICEACTION / profiles not used: no NeedsDaily or DailyConfig.dataStream (section 3); Vwap1Type only in the ChartSession cell");
		Check(start.Contains("m_invalid = true;") && start.Contains("trace(ETraceLevel.Error, ID + \" Error: invalid inputs, no trades this run: \""), "invalid inputs: an Error line and no trades this run");

		// Cost floor (section 5, Ettienne 2026-12-20, N6).
		Check(code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Count(code, "optionalCostFloor(") == 1 && !code.Contains("requireCostFloor(") && Between(code, "private void resetRun()", "private void resetTrade()").Contains("m_floorResolved = false;"),
			"cost floor: optionalCostFloor(1) once per run (no-cost row = one startup Warning, stop unchanged), reset in resetRun");
		Check(code.Contains("_Vw03Rules.Widen(side, entry, stop, m_floorTicks * orderTick())") && code.Contains("mkt.FloorTicks = m_floorTicks;"), "cost floor: the stored floor widens the stop and goes to GX (never optionalCostFloor per widen)");

		// Intra-bar order (section 4, B2).
		string calc = Between(code, "protected override void CalcBar()", "private void accumulate(DateTime et)");
		int cStatus = At(calc, "if (Bars.Status != EBarState.Close) return;"), cRoll = At(calc, "m_day.Roll(day);"), cAcc = At(calc, "accumulate(et);"), cInv = At(calc, "else if (GxInvalidate) GxInvalidate = false;"), cNews = At(calc, "GxMinutesToNews = minutesToNews();"),
			cExit = At(calc, "exitBar();"), cD2 = At(calc, "if (!IsExist(2)) { logMissingData(\"Data2\"); return; }"), cNew = At(calc, "Vw03Sample s = readData2(day);"), cTrail = At(calc, "trail(s);"), cSetup = At(calc, "setup(day, closeEt, s);");
		Check(cStatus > 0 && cRoll > cStatus && cAcc > cRoll && cInv > cAcc && cNews > cInv && cExit > cNews && cD2 > cExit && cNew > cD2 && cTrail > cNew && cSetup > cTrail,
			"intra-bar order: closed bar, day reset, accumulator snapshot, GxInvalidate cleared when flat, GxMinutesToNews, exitBar, the Data2 guard, the new 5-minute bar, the Trail check, the setup");
		Check(!calc.Contains("HtfClosedBar(") && Count(calc, "logMissingData(") == 1 && calc.Contains("if (m_invalid || m_entrySent) return;"), "no HtfClosedBar before the Data2 guard; one missing-data line; no setup while invalid or while an entry waits for its fill");
		string acc = Between(code, "private void accumulate(DateTime et)", "private Vw03Sample readData2(DateTime day)");
		Check(acc.Contains("if (!IsRthValueBarEt(et)) return;") && acc.Contains("m_day.Vwap.Add(Bars.High[0], Bars.Low[0], Bars.Close[0], Bars.Volume[0]);") && acc.Contains("vw = CurrentVwap1; sg = CurrentVwapSigma1;") && acc.Contains("m_day.Snapshot(Bars.Time[0], vw, sg);")
			&& !Regex.IsMatch(code, @"\bIsRth\(\)"), "accumulator: RTH value bars by ET close (IsRthValueBarEt, never IsRth()), RthLocal adds the bar, ChartSession reads CurrentVwap1, the snapshot keeps this bar's time (I3)");
		string rd = Between(code, "private Vw03Sample readData2(DateTime day)", "private double atr5()");
		Check(rd.Contains("HtfClosedBar(SignalDs, 0, out t, out o, out h, out l, out c, out v);") && rd.Contains("if (t == m_t5) return null;") && rd.Contains("if (tradingDayKey(t) != day || !IsRthValueBarEt(et5)) return null;") && rd.Contains("m_day.AddSample(t, et5.TimeOfDay, c)"),
			"Data2: a new closed 5-minute bar once (HtfClosedBar(2, 0)), RTH value bars of today only, the sample at its close time (I3)");
		string atr = Between(code, "private double atr5()", "private void setup(");
		Check(atr.Contains("if (BarsOfData(SignalDs).CurrentBar < n + 2) return double.NaN;") && atr.Contains("HtfClosedBar(SignalDs, k, out t, out o, out h, out l, out c, out v);") && atr.Contains("for (int k = 0; k <= n; k++)") && !code.Contains("averageTrueRange("),
			"ATR5 (B1): closed Data2 bars k = 0..14 through HtfClosedBar, NaN in warm-up (CurrentBar < 16), never averageTrueRange");

		// Entry path and skip order (sections 4 steps 6-8, 5, 6).
		string setup = Between(code, "private void setup(", "private string filterDetail(");
		int eTrig = At(setup, "_Vw03Rules.Trigger(hist, BandSigmaLong, BandSigmaShort)"), eFilt = At(setup, "_Vw03Rules.Filters(hist, side, SlopeBars, atr,"), eUsed = At(setup, "if (m_day.Used) { logSkip(\"attempt-used\""), eSide = At(setup, "if (sideOff(side)) { m_day.Spend(); logSkip(\"side-off\""),
			eGate = At(setup, "string g = gateKey(day);"), eBlock = At(setup, "if (_Vw03Rules.OpeningBlock(closeEt))"), eStop = At(setup, "if (_Vw03Rules.StopBeyondEntry(side, entry, stop, orderTick())) { m_day.Spend(); logSkip(\"stop-beyond-entry\""),
			eTgt = At(setup, "if (ExitMode == EVw03Exit.BandTarget && !_Vw03Rules.TargetOk(side, target, entry, orderTick())) { m_day.Spend(); logSkip(\"no-target\""), eSize = At(setup, "int q = proposeSize(side, entry, stop, widened);"),
			eSpend = At(setup, "m_day.Spend();   "), eZero = At(setup, "if (q < 1) { sizeZero("), ePlan = At(setup, "double gxStop = exitPlan(side > 0, entry, stop, q, market(stop), name);"), eSendL = At(setup, "if (side > 0) (entryOpen() ? m_le : null)?.Send(q);"),
			eSendS = At(setup, "else (entryOpen() ? m_se : null)?.Send(q);");
		Check(eTrig > 0 && eFilt > eTrig && eUsed > eFilt && eSide > eUsed && eGate > eSide && eBlock > eGate && eStop > eBlock && eTgt > eStop && eSize > eTgt && eSpend > eSize && eZero > eSpend && ePlan > eZero && eSendL > ePlan && eSendS > eSendL,
			"entry path: trigger, filters, attempt-used, side-off, gates, opening block, stop-beyond-entry, no-target, proposeSize, attempt spent, size-0, exitPlan, then the market Send through entryOpen()");
		Check(setup.Contains("double entry = Bars.Close[0];") && setup.Contains("_Vw03Rules.BandLevel(side, s.Vwap, s.Sigma, side > 0 ? StopSigmaLong : StopSigmaShort)") && setup.Contains("_Vw03Rules.BandLevel(side, s.Vwap, s.Sigma, side > 0 ? TargetSigmaLong : TargetSigmaShort)"),
			"entry: the planned entry is the signal bar's close; stop and target from the signal sample's VWAP / sigma (frozen)");
		Check(!Between(setup, "if (_Vw03Rules.OpeningBlock(closeEt))", "if (_Vw03Rules.StopBeyondEntry").Contains("m_day.Spend()") && !Between(setup, "string f = _Vw03Rules.Filters(", "double entry").Contains("m_day.Spend()"),
			"attempts: filter skips and the opening block do not use the attempt; the side-off, gate, stop-beyond-entry, no-target and size-0 skips do");
		Check(code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }") && Count(code, "?.Send(") == 2, "entry cut-off: exactly entryOpen() = !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); both entries sent through it");
		string gates = Between(code, "private string gateKey(DateTime day)", "private string gateDetail(");
		int gRoll = At(gates, "if (rollDay(day)) return \"roll-window\";"), gEv = At(gates, "if (EventBlackout) return \"event-blackout\";"), gNews = At(gates, "if (newsWindow()) return \"news\";"), gCut = At(gates, "if (!entryOpen()) return \"entry-cutoff\";");
		Check(gRoll > 0 && gEv > gRoll && gNews > gEv && gCut > gNews && code.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }"), "gates: roll window (IsRollWindow(day) || rollOn(1)), EventBlackout, news window, entry cut-off");
		Check(code.Contains("return !double.IsNaN(m) && m > 0 && m < NewsExitMinutes + barMinutes(1);") && code.Contains("try { var e = EventCalendar; return e != null ? e.MinutesTo(EEventTier.T1) : double.NaN; }"), "news window and minutesToNews as PS-25");
		Check(code.Contains("private bool sideOff(int side) { return _Vw03Rules.SideOff(side, Side != ESide.ShortOnly, Side != ESide.LongOnly); }"), "Side honoured through sideOff");
		string nf = Between(code, "private void entryNotFilled()", "private bool rollDay(");
		Check(nf.Contains("m_entrySent = false;") && nf.Contains("if (!GxArmed) return;") && nf.Contains("exitDisarm();"), "an entry that did not fill on the next bar disarms GX (the attempt stays used)");

		// GX (section 5).
		string gx = Between(code, "private void configureGx(", "private ExitMarket market(");
		foreach (string must in new[] { "GxConfig.InitialStop = EInitialStop.EntryProvided;", "GxConfig.BreakEven = EBreakEven.Off;", "GxConfig.FinalTargetUnit = ETriggerUnit.Points;", "GxConfig.TrailMode = ETrailMode.None;", "GxConfig.TargetMode = ETargetMode.None;",
			"GxConfig.TargetMode = ETargetMode.SingleTarget;", "GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);", "GxConfig.SessionExit = ESessionExit.FlatBy;", "GxConfig.FlatByHHMM = -1;", "GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;",
			"GxConfig.MaxHoldDays = 0;", "GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;", "GxConfig.NewsExitMinutes = NewsExitMinutes;" })
			Check(gx.Contains(must), "GX config: " + must);
		Check(code.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);") && code.Contains("mkt.EntryStop = structural;"), "GX market: Data1 bar minutes, the structural stop");
		string tr = Between(code, "private void trail(Vw03Sample s)", "private void afterExitBar()");
		Check(tr.Contains("if (ExitMode != EVw03Exit.Trail || m_trailSet) return;") && tr.Contains("_Vw03Rules.TrailExit(m_side, s, k)") && tr.Contains("GxInvalidate = true; m_trailSet = true;") && tr.Contains("ID + \" TRAIL-1S side(\""),
			"Trail (N3): only in the Trail cell, a new 5-minute close back inside the live band sets GxInvalidate once and logs TRAIL-1S");
		Check(code.Contains("if (m_trailSet && r == \"INVALIDATE\") r = \"TRAIL-1S\";") && Between(code, "private void onFlat()", "private double lastExitPrice()").Contains("GxInvalidate = false;"), "EXIT: the GX INVALIDATE close is reported as TRAIL-1S; GxInvalidate cleared on flat");

		// Logging (section 9).
		foreach (string key in new[] { "warmup", "no-slope", "no-expansion", "no-target", "stop-beyond-entry", "roll-window", "news", "event-blackout", "side-off", "size-0", "attempt-used", "entry-cutoff", "opening-block", "plan-rejected" })
			Check(code.Contains("\"" + key + "\""), "skip reason present: " + key);
		foreach (string line in new[] { "ID + \" CFG v(", "ID + \" SAMPLE time(", "ID + \" SIGNAL side(", "ID + \" ARM \"", "ID + \" EXIT side(", "ID + \" TRAIL-1S side(" })
			Check(code.Contains(line), "log line: " + line);
		string cfg = Between(code, "private void logCfg()", "private double minutesToNews()");
		Check(cfg.Contains("floorTicks(") && cfg.Contains("roll(") && cfg.Contains("anchor(") && cfg.Contains("exitMode(") && cfg.Contains("side(") && cfg.Contains("bandSigma("), "CFG names floorTicks, roll, VwapAnchor, ExitMode, Side and BandSigma");
		Check(code.Contains("trace(ETraceLevel.Verbose, ID + \" SAMPLE time(") && code.Contains("if (traceOn(ETraceLevel.Verbose)) logSample(s);") && code.Contains(") atr5(") && code.Contains(") slopePerBar(") && code.Contains(") sigmaRatio("), "SAMPLE at Verbose with atr5, slopePerBar and sigmaRatio");
		Check(code.Contains("logSignal(ID, side, price,") && code.Contains("journalArm(name, entry, widened,"), "logSignal / journalArm for every signal, traded or skipped");
		Check(Regex.IsMatch(code, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(code, @"\.ToString\(\s*""[hH]{2}:mm") && !code.Contains("$\""), "invariant HH:mm with the escaped colon; no interpolated strings (C# 7.3 style)");
		Check(Regex.Matches(code, @"logSkip\(").Count >= 9 && !code.Contains("trace(ETraceLevel.Info, ID + \" SKIP"), "skips go through the rate-limited logSkip");
		Check(Between(code, "private void sizeZero(", "private void signal(").Contains("risk$/ct(") && setup.Contains("logSkip(f, "), "size-0 names risk$ and points to the SIZE line for the binding cap; filter skips name the condition");
	}
}
