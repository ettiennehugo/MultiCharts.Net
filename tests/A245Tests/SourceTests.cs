using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring the off-MC rules cannot run (the cost floor, StartCalc order, the input header,
// typed APIs, the intra-bar order, the entry path and the GX wiring). Paths are relative to tests/A245Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "A245.cs"));
		string code = Regex.Replace(src, @"//[^\n]*", "");

		// File layout: the pure rules outside #if !A245_OFFMC, the strategy class inside it; class and file name kept (section 14 item 9).
		int iIf = code.IndexOf("#if !A245_OFFMC", StringComparison.Ordinal), iRules = code.IndexOf("internal static class _A245Rules", StringComparison.Ordinal), iCls = code.IndexOf("public class _A2_45_SinglePrintShelf : _VolumeProfileFuturesBase", StringComparison.Ordinal);
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _A245Rules and the A245* helpers outside #if !A245_OFFMC, _A2_45_SinglePrintShelf inside it");
		Check(src.Contains("// Rules version: specs/strategies/24-a2-45-single-print-shelf-destination.md Rev 1.2") && code.Contains("private const string RulesVersion = \"spec24-rev1.2\";"), "header and CFG name spec 24 Rev 1.2");
		Check(src.Contains("// Data2: @ES 15-minute") && src.Contains("Data3 = @ES 1-day for ThreeCap (set AdvDataStream = 3"), "header section 8: Data2 = 15-minute, Data3 = 1-day (AdvDataStream = 3)");

		// optionalCostFloor: one call site (ensureFloor, guarded by m_floorResolved), resolved in StartCalc after the run reset -> one startup Warning.
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }"), "cost floor: optionalCostFloor(1) resolved once per run (one call site)");
		Check(!code.Contains("requireCostFloor(") && !code.Contains("costFloorTicks("), "cost floor: no hard requireCostFloor / costFloorTicks for a missing cost row");
		Check(code.Contains("_A245Rules.Widen(side, c, structural, m_floorTicks * otick)") && code.Contains("mkt.FloorTicks = m_floorTicks;"), "cost floor: the stored m_floorTicks widens the stop (never optionalCostFloor per widen)");
		string start = Between(code, "protected override void StartCalc()", "private void resetRun()");
		int iNeeds = start.IndexOf("sizerNeeds(", StringComparison.Ordinal), iWin = start.IndexOf("_A245Rules.DecisionWindowProblem(DecisionStartHHMM, DecisionEndHHMM)", StringComparison.Ordinal), iHtf = start.IndexOf("HtfStreams = new[] { 2 };", StringComparison.Ordinal);
		int iVw = start.IndexOf("if (VwapAnchor == EA245VwapAnchor.ChartSession) { Vwap1Type = EVwapType.Session; Vwap1DataStream = 1; }", StringComparison.Ordinal);
		int iBase = start.IndexOf("base.StartCalc();", StringComparison.Ordinal), iReset = start.IndexOf("resetRun();", StringComparison.Ordinal), iFloor = start.IndexOf("ensureFloor();", StringComparison.Ordinal);
		Check(iNeeds >= 0 && start.Substring(start.IndexOf('{') + 1).TrimStart().StartsWith("sizerNeeds(", StringComparison.Ordinal), "StartCalc: sizerNeeds is the first statement");
		Check(iWin > iNeeds && start.Contains("throw new ArgumentException(\"_A2_45_SinglePrintShelf: \" + window);"), "StartCalc: an invalid DecisionStartHHMM / DecisionEndHHMM throws ArgumentException (section 8.1)");
		Check(iHtf > iNeeds && iBase > iHtf && iVw > 0 && iBase > iVw && Count(code, "Vwap1Type =") == 1, "StartCalc: HtfStreams = Data2 and the ChartSession Vwap1Type (only there) before base.StartCalc");
		Check(Regex.IsMatch(start, @"DevelopingSource = EDevelopingSource\.Own; OwnProfileWindow = EOwnProfileWindow\.Rth;\s*/\*[\s\S]*?\*/\s*DvpConfig\.journalFits = DvpConfig\.journalRails = traceOn\(ETraceLevel\.Verbose\);\s*(/\*[\s\S]*?\*/)?\s*base\.StartCalc\(\);"), "StartCalc: Own RTH profiles re-applied right before base.StartCalc");
		Check(iReset > iBase && iFloor > iReset, "StartCalc: base.StartCalc, then resetRun, then ensureFloor (the startup Warning)");
		string create = Between(code, "protected override void Create()", "protected override void StartCalc()");
		Check(create.Contains("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;") && !create.Contains("Vwap1Type"), "Create: DevelopingSource Own, OwnProfileWindow Rth; no unconditional Vwap1Type (section 3)");
		Check(!code.Contains("NeedsDaily") && !code.Contains("DailyConfig.") && !code.Contains("PriceActionConfig."), "M-DAILY / PRICEACTION not used: NeedsDaily stays false, Data3 serves ThreeCap only (section 3)");
		Check(!code.Contains("requireRing(") && !code.Contains("lbBar(") && !Regex.IsMatch(code, @"\bBars\.(Time|Close|Open|High|Low)\[\s*[^0\]]"), "look-back: no Data1 ring; Data1 read at bar 0 only (section 3 deep look-back)");

		// Every [Input] has a header block with the seven fields and an explicit Range (no dash placeholder).
		var inputs = Regex.Matches(code, @"\[Input\]\s*public\s+[\w\.]+\s+(\w+)");
		Check(inputs.Count == 29, "inputs: " + inputs.Count + " [Input] properties (23 strategy + 6 sizer)");
		foreach (Match m in inputs)
		{
			string name = m.Groups[1].Value;
			var hm = Regex.Match(src, @"// Input: [^\n]*\b" + name + @"\b[^\n]*\n((?://[^\n]*\n){7})");
			bool ok = hm.Success;
			if (ok) foreach (string f in new[] { "// Purpose:", "// Default:", "// Units:", "// Range:", "// Effect:", "// Interactions:", "// Fixed or research-tuned:" }) ok &= hm.Groups[1].Value.Contains(f);
			if (ok) ok &= !Regex.IsMatch(hm.Groups[1].Value, @"// Range:\s*(—|-)?\s*\n") && !hm.Groups[1].Value.Contains("—");
			Check(ok, "input header: " + name + " has the 7-field // Input: block with an explicit Range");
		}
		foreach (string pair in new[] { "ShelfMinRows", "MinDistAtr", "MaxDistAtr", "StopAtr", "StopBufferTicks", "TargetOffsetTicks", "MinT1R" })
			Check(Regex.IsMatch(code, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Long\b") && Regex.IsMatch(code, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Short\b") && Regex.IsMatch(code, pair + @"Long = ([\d.]+); " + pair + @"Short = \1;"), "inputs: " + pair + "Long / " + pair + "Short pair with equal defaults (section 8.2)");
		Check(code.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && code.Contains("public enum EA245VwapAnchor { RthLocal, ChartSession }") && Regex.IsMatch(code, @"\[Input\]\s*public\s+ESide\s+Side\b") && Regex.IsMatch(code, @"\[Input\]\s*public\s+EA245VwapAnchor\s+VwapAnchor\b"), "inputs: typed nested ESide / EA245VwapAnchor");
		Check(code.Contains("Side = ESide.Both; VwapAnchor = EA245VwapAnchor.RthLocal;") && code.Contains("ShelfAgeSessions = 5;") && code.Contains("ShelfMinRowsLong = 4;") && code.Contains("MinDistAtrLong = 0.5;") && code.Contains("MaxDistAtrLong = 2.5;")
			&& code.Contains("StopAtrLong = 1.0;") && code.Contains("StopBufferTicksLong = 1;") && code.Contains("TargetOffsetTicksLong = 1;") && code.Contains("T1ScalePct = 0.60;") && code.Contains("MinT1RLong = 1.0;") && code.Contains("HvnBlockCount = 2;")
			&& code.Contains("DecisionStartHHMM = 1000; DecisionEndHHMM = 1430;") && code.Contains("NewsExitMinutes = 0;") && code.Contains("NoEntryMinutesBeforeFlat = 25;"), "inputs: the locked defaults (Both, RthLocal, 5 sessions, 4 rows, 0.5-2.5 x ATR30, 1.0 x ATR15, 1 tick, 0.60, 1.0 R, 2 HVNs, 10:00-14:30, news off, cut-off 25)");
		Check(code.Contains("SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;"), "inputs: the six #159 sizer inputs with the _PortSize defaults");
		Check(!Regex.IsMatch(code, @"(Pct|Fraction\w*)\s*/\s*100\b") && !code.Contains("Cfg.") && !Regex.IsMatch(code, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bentryGateNeeds\(|\bhonorExit\(|\bsandboxBook\(|\bRestingEntry\b|\bm_resting\b|\brollSkip\(|\bnoteSkip\("), "port leftovers dropped: no Cfg, Gate, ExitMode, hostGate / entryCutoff, sandboxBook / RestingEntry; fractions 0..1 (no /100)");
		Check(!code.Contains("[Obsolete") && !Regex.IsMatch(code, @"Math\.Min\(\s*q\s*,|maxContracts|MaxContracts"), "no [Obsolete] members and no position-size cap beyond the #159 sizer");

		// Typed MC APIs only, IOG disabled, C# 7.3, colon-escaped TimeSpan formats.
		Check(!Regex.IsMatch(code, @"Enum\.Parse|Enum\.TryParse|GetProperty\(|GetField\(|GetMethod\("), "typed MC APIs only (no Enum.Parse / reflection by name)");
		Check(code.Contains("[IOGMode(IOGMode.Disabled)]"), "IOG disabled");
		Check(!Regex.IsMatch(code, @"\$""|\bswitch\s*\{|\?\?=|\binit;|\bnew\(\)"), "C# 7.3: no interpolated strings, switch expressions, ??=, init or target-typed new");
		Check(Regex.IsMatch(code, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(code, @"TimeOfDay\.ToString\(\s*""") && !Regex.IsMatch(code, @"\bet\.ToString\(\s*""[hH]{2}:mm"), "TimeSpan formats escape the colon; the DateTime HH:mm format is invariant");

		// The intra-bar order (section 4): accumulate, GxMinutesToNews / exitBar, the Data2 guard, new-bar detection, the decision.
		string calc = Between(code, "protected override void CalcBar()", "private void newDay(");
		int cAcc = calc.IndexOf("accumulate();", StringComparison.Ordinal), cNews = calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), cExit = calc.IndexOf("exitBar();", StringComparison.Ordinal);
		int cD2 = calc.IndexOf("if (!IsExist(2)) { logMissingData(\"Data2\"); return; }", StringComparison.Ordinal), cNew = calc.IndexOf("bool fresh = newSignalBar();", StringComparison.Ordinal), cDec = calc.IndexOf("decide(day);", StringComparison.Ordinal);
		Check(calc.Contains("if (Bars.Status != EBarState.Close) return;") && cAcc > 0 && cNews > cAcc && cExit > cNews && cD2 > cExit && cNew > cD2 && cDec > cNew, "intra-bar order: accumulate, GxMinutesToNews, exitBar, the Data2 guard, the new-bar flag, the decision");
		Check(Regex.IsMatch(calc, @"GxMinutesToNews = minutesToNews\(\);\s*exitBar\(\);") && code.Contains("if (NewsExitMinutes <= 0) return double.NaN;") && !code.Contains("GxMinutesToNews = double.NaN"), "GxMinutesToNews = minutesToNews() right before exitBar");
		Check(!calc.Contains("HtfClosedBar(") && code.IndexOf("HtfClosedBar(2,", StringComparison.Ordinal) > code.IndexOf("private bool newSignalBar()", StringComparison.Ordinal) && Count(code, "HtfClosedBar(") == 2 && !code.Contains("averageTrueRange(") && !code.Contains("HtfForming("),
			"Data2: read only through HtfClosedBar(2, 0 / 1) in newSignalBar (after the guard); no averageTrueRange, no forming bar");
		Check(code.Contains("if (IsRthValueBarEt(etClose)) m_vwap.Add(Bars.High[0], Bars.Low[0], Bars.Close[0], Bars.VolumeValue);") && !Regex.IsMatch(code, @"\bIsRth\(\)"), "sVWAP: RTH value bars by ET close time (never IsRth()), Data1 only");
		Check(code.Contains("A245Snap snap = m_snaps.Find(m_last15);") && code.Contains("double rthHigh = snap != null ? snap.RthHigh : 0, rthLow = snap != null ? snap.RthLow : 0;") && code.Contains("m_snaps.Add(new A245Snap(Bars.Time[0], m_vwap.Vwap, s != null ? s.rthHigh : 0, s != null ? s.rthLow : 0));"),
			"sample alignment (I5): sVWAP and today's RTH range read from the Data1 snapshot at the 15-minute close time");
		Check(code.Contains("if (!IsRthValueBarEt(et15) || !_A245Rules.InDecisionWindow(et15.TimeOfDay, DecisionStartHHMM, DecisionEndHHMM)) return;"), "decision bars: RTH 15-minute closes in [DecisionStartHHMM, DecisionEndHHMM] ET");
		Check(code.Contains("CrossesRoll = profileCrossesRoll(e)") && !Regex.IsMatch(code, @"\be\.crossesRoll\b") && code.Contains("migrationProfiles(1, _A245Rules.MaxSessions)") && code.Contains("SinglePrints(e, minRows)") && code.Contains("int minRows = Math.Min(ShelfMinRowsLong, ShelfMinRowsShort);"),
			"shelves: migrationProfiles(1, 5), SinglePrints at the smaller side minimum (I1), roll exclusion through profileCrossesRoll(e) (B1)");
		Check(code.Contains("comp = Composite(1, _A245Rules.MaxSessions);") && code.Contains("if (comp == null || comp.crossesRoll)") && code.Contains("if (profiles >= _A245Rules.MaxSessions)"), "HVN filter: the 5-session composite only with 5 profiles and no roll splice");
		Check(code.Contains("m_used.Prune(live);") && code.Contains("bool olderRoll = profs.Count > 1 && profs[1].CrossesRoll;"), "used set pruned to the age window; migration undefined across a roll (I7)");

		// Orders and the entry path (sections 4 step 8, 5 Orders, 7).
		Check(code.Contains("\"A245LE\", EOrderAction.Buy") && code.Contains("\"A245SE\", EOrderAction.SellShort") && Count(code, "OrderCreator.") == 2 && !Regex.IsMatch(code, @"EOrderAction\.(Sell|BuyToCover)\b") && code.Contains("GxOrderPrefix = \"A245\"; createGxOrders();"), "orders: A245LE / A245SE market only; exits are GX's (A245LS / LT1 / LT / LX / LF), no host exit orders");
		Check(code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }") && code.Contains("(entryOpen() ? m_le : null)?.Send(q);") && code.Contains("(entryOpen() ? m_se : null)?.Send(q);") && !Regex.IsMatch(code, @"(?<![\w.?])m_(le|se)\.Send\("), "entry: own-entry entryOpen() pattern, every Send through it");
		string entry = Between(code, "private void marketEntry(", "// ---- GX");
		int iProp = entry.IndexOf("proposeSize(side, entry, structural, widened)", StringComparison.Ordinal), iPlan = entry.IndexOf("exitPlan(side > 0, entry, structural, q, mkt, name)", StringComparison.Ordinal), iSend = entry.IndexOf("?.Send(q);", StringComparison.Ordinal), iUse = entry.IndexOf("m_used.Use(shelf);", StringComparison.Ordinal);
		Check(iProp > 0 && iPlan > iProp && iSend > iPlan && iUse > iSend, "entry: proposeSize, then exitPlan, then Send in the same CalcBar; the shelf is used only after the Send (section 14 item 6)");
		Check(Count(code, "m_used.Use(") == 1, "used set: one call site (a skipped signal never uses the shelf)");
		string dec = Between(code, "private void decide(", "private int hvnCount(");
		int dSide = dec.IndexOf("\"side-off\"", StringComparison.Ordinal), dGate = dec.IndexOf("gateKey(day)", StringComparison.Ordinal), dStop = dec.IndexOf("\"stop-beyond-entry\"", StringComparison.Ordinal), dT1 = dec.IndexOf("\"t1-under-r\"", StringComparison.Ordinal), dEnt = dec.IndexOf("marketEntry(", StringComparison.Ordinal);
		Check(dSide > 0 && dGate > dSide && dStop > dGate && dT1 > dStop && dEnt > dT1, "decision: Side, gates, stop-beyond-entry, t1-under-r, then the entry (sizing inside)");
		Check(dec.Contains("double entry") == false && dec.Contains("double c = m_c15, tick = tickSize();") && code.Contains("double ext2 = side > 0 ? Math.Min(m_l15, m_pl15) : Math.Max(m_h15, m_ph15);"), "planned entry = the 15-minute decision close; stop extreme = the last 2 closed 15-minute bars");
		Check(code.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }") && code.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;") && code.Contains("if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;"), "roll gate: IsRollWindow(day) || rollOn(1), Table roll detection (Off on a non-futures symbol)");
		Check(code.Contains("if (m_sent) { m_sent = false; if (GxArmed) { exitDisarm();") && Between(code, "private void newDay(", "private void accumulate()").Contains("if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();"), "GX arm: an unfilled market entry (and a new day) drops a flat GX arm");

		// GX wiring (section 5).
		string gx = Between(code, "private void configureGx(", "private ExitMarket market(");
		foreach (string s in new[] { "GxConfig.InitialStop = EInitialStop.EntryProvided;", "GxConfig.TargetMode = ETargetMode.ScaleOutThenRunner;", "GxConfig.T1Unit = ETriggerUnit.Points; GxConfig.T1Value = t1Points;", "GxConfig.T1ScalePct = T1ScalePct;",
			"GxConfig.FinalTargetUnit = ETriggerUnit.Points; GxConfig.FinalTargetValue = runnerPoints;", "GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;", "GxConfig.BreakEven = EBreakEven.AfterT1; GxConfig.BreakEvenOffsetTicks = 0;", "GxConfig.TrailMode = ETrailMode.None;",
			"GxConfig.SessionExit = ESessionExit.FlatBy;", "GxConfig.FlatByHHMM = -1;", "GxConfig.MaxHoldDays = 0;", "GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;", "GxConfig.NewsExitMinutes = NewsExitMinutes;" })
			Check(gx.Contains(s), "GX: " + s);
		Check(code.Contains("configureGx(Math.Abs(t1 - entry), Math.Abs(runner - entry));") && code.Contains("runner = roundPx(EPriceRole.Target, side > 0, _A245Rules.Target(side, far, off, otick))"), "GX: T1 / runner distances in points from the planned entry; the runner targets the far edge");
		Check(code.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);") && code.Contains("private int barMinutes(int ds)"), "GX: Data1 bar minutes through the private barMinutes helper");
		Check(code.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }") && !code.Contains("portfolioArm("), "M-PORT: PortfolioFamily = PS, no separate portfolioArm");
		Check(create.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"), "M-EVENT: the calendar on in Create, tier-1 blackout -2/+10 blocks entries (no flatten)");

		// Logging (section 9).
		Check(Count(code, "logSkip(") >= 14 && !Regex.IsMatch(code, @"trace\(ETraceLevel\.Journal, [^;]*skip:"), "skips: rate-limited logSkip Info lines (no Journal skip strings)");
		foreach (string key in new[] { "warmup", "no-shelf", "inside-shelf", "migration-against", "hvn-between", "no-trigger", "t1-under-r", "stop-beyond-entry", "roll-window", "news", "event-blackout", "side-off", "size-0", "entry-cutoff" })
			Check(code.Contains("\"" + key + "\""), "skip key " + key + " is logged");
		Check(!code.Contains("\"shelf-used\""), "skip key shelf-used is not logged (unreachable, I8)");
		Check(code.Contains("ID + \" CFG v(\"") && code.Contains("floorTicks(\" + m_floorTicks") && code.Contains("roll(\" + RollDetection") && code.Contains("vwapAnchor(\" + VwapAnchor") && code.Contains("shelfAgeSessions(\" + ShelfAgeSessions") && code.Contains("t1ScalePct(\""),
			"logging: CFG with floorTicks, roll, VwapAnchor, ShelfAgeSessions, Side, T1ScalePct");
		Check(code.Contains("ID + \" SHELVES day(\"") && code.Contains("\") count(\"") && code.Contains("\") filled(\"") && code.Contains("\") crossesRoll(\"") && code.Contains("\") used(\"") && code.Contains("if (m_shelvesLogged) return;"), "logging: SHELVES day / count / filled / crossesRoll / used once per trading day");
		foreach (string f in new[] { " SIGNAL side(", ") time(", ") close(", ") shelfLo(", ") shelfHi(", ") near(", ") far(", ") age(", ") svwap(", ") atr15(", ") atr30(", ") stop(", ") t1(", ") runner(" })
			Check(code.Contains(f), "logging: SIGNAL field " + f.Trim());
		Check(code.Contains("logSignal(ID, side,") && code.Contains("journalArm(name, entry, widened, t1, ctx);") && code.Contains("ID + \" EXIT side(\"") && code.Contains(") reason(\"") && code.Contains(") mfe(\"") && code.Contains(") mae(\""), "logging: logSignal for every signal, journalArm, EXIT reason / px / R / mfe / mae");
		Check(code.Contains("logSkip(\"size-0\", \"side(\" + side + \") entry(\"") && code.Contains("risk$/ct("), "size-0 skip names risk$ and points to the SIZE line for the binding cap");
	}
}
