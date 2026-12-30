using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring the off-MC rules cannot run (the cost floor, StartCalc order, the input header,
// typed APIs, the intra-bar order, the entry path, the GX wiring and the logging). Paths are relative to tests/A213Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "A213.cs"));
		string code = Regex.Replace(src, @"//[^\n]*", "");

		// File layout: the pure rules outside #if !A213_OFFMC, the strategy class inside it; class and file name kept (section 14 item 9).
		int iIf = code.IndexOf("#if !A213_OFFMC", StringComparison.Ordinal), iRules = code.IndexOf("internal static class _A213Rules", StringComparison.Ordinal), iDay = code.IndexOf("internal sealed class _A213Day", StringComparison.Ordinal), iCls = code.IndexOf("public class _A2_13_GapAvwapOpen : _VolumeProfileFuturesBase", StringComparison.Ordinal);
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iDay > 0 && iDay < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _A213Rules / _A213Day outside #if !A213_OFFMC, _A2_13_GapAvwapOpen inside it");
		Check(src.Contains("// Rules version: specs/strategies/23-a2-13-gap-avwap-from-open.md Rev 1.2") && code.Contains("private const string RulesVersion = \"spec23-rev1.2\";"), "header and CFG name spec 23 Rev 1.2");
		Check(!src.Contains("GX exitPlan is not called") && !src.Contains("built from Data1 bar-end times") && !src.Contains("ATR(14) on Data1"), "header: no stale port lines (5-minute bars from Data1, 1-minute ATR, no GX)");

		// Cost floor (Ettienne 2026-12-20, N6): one optionalCostFloor(1) call site behind m_floorResolved, resolved after the run reset in StartCalc.
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }"), "cost floor: optionalCostFloor(1) resolved once per run (one call site)");
		Check(!code.Contains("requireCostFloor(") && !code.Contains("costFloorTicks("), "cost floor: no hard requireCostFloor / costFloorTicks for a missing cost row");
		Check(Between(code, "private void resetRun()", "private void resetTrade()").Contains("m_floorResolved = false;"), "cost floor: m_floorResolved reset in resetRun");
		Check(Regex.IsMatch(code, @"m_floorTicks \* orderTick\(\)") && !Regex.IsMatch(Between(code, "private void marketEntry(", "private void configureGx("), @"optionalCostFloor"), "cost floor: the widening uses the stored m_floorTicks, never a per-widen optionalCostFloor call (N6)");
		string start = Between(code, "protected override void StartCalc()", "private void resetRun()");
		int iNeeds = start.IndexOf("sizerNeeds(", StringComparison.Ordinal), iHh = start.IndexOf("throw new ArgumentException(\"_A2_13_GapAvwapOpen: \" + hhmm);", StringComparison.Ordinal), iHtf = start.IndexOf("HtfStreams = new[] { 2 };", StringComparison.Ordinal);
		int iDaily = start.IndexOf("NeedsDaily = true; DailyConfig.dataStream = 3;", StringComparison.Ordinal), iOwn = start.IndexOf("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;", StringComparison.Ordinal);
		int iBase = start.IndexOf("base.StartCalc();", StringComparison.Ordinal), iReset = start.IndexOf("resetRun();", StringComparison.Ordinal), iFloor = start.IndexOf("ensureFloor();", StringComparison.Ordinal);
		Check(iNeeds >= 0 && start.Substring(start.IndexOf('{') + 1).TrimStart().StartsWith("sizerNeeds(", StringComparison.Ordinal), "StartCalc: sizerNeeds is the first statement");
		Check(iHh > iNeeds && iHh < iBase, "StartCalc: invalid HoldCheckHHMM / FailDeadlineHHMM throw ArgumentException before base.StartCalc (N4)");
		Check(iHtf > 0 && iHtf < iBase && iDaily > 0 && iDaily < iBase && iOwn > 0 && iOwn < iBase, "StartCalc: HtfStreams Data2, NeedsDaily / DailyConfig.dataStream = 3 and Own RTH re-applied before base.StartCalc");
		Check(Regex.IsMatch(start, @"DevelopingSource = EDevelopingSource\.Own; OwnProfileWindow = EOwnProfileWindow\.Rth;\s*/\*[\s\S]*?\*/\s*DvpConfig\.journalFits = DvpConfig\.journalRails = traceOn\(ETraceLevel\.Verbose\);\s*(/\*[\s\S]*?\*/)?\s*base\.StartCalc\(\);"), "StartCalc: Own RTH and the Verbose DVP journals right before base.StartCalc (SandboxCompile :854)");
		Check(iReset > iBase && iFloor > iReset, "StartCalc: base.StartCalc, then resetRun, then ensureFloor (the startup Warning)");
		string create = Between(code, "protected override void Create()", "protected override void StartCalc()");
		Check(create.Contains("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;") && create.Contains("NeedsDaily = true; DailyConfig.dataStream = 3; DailyConfig.atrLength = 20; DailyConfig.atrRestartOnRoll = false;")
			&& create.Contains("EventConfig.enabled = true;") && create.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;"), "Create: Own RTH, M-DAILY on Data3 (ATR20, no restart on roll), the event calendar, Table rolls");

		// Every [Input] has a header block with the seven fields and an explicit Range (no dash placeholder).
		var inputs = Regex.Matches(code, @"\[Input\]\s*public\s+[\w\.]+\s+(\w+)");
		Check(inputs.Count == 19, "inputs: " + inputs.Count + " [Input] properties (13 strategy + 6 sizer)");
		foreach (Match m in inputs)
		{
			string name = m.Groups[1].Value;
			var hm = Regex.Match(src, @"// Input: [^\n]*\b" + name + @"\b[^\n]*\n((?://[^\n]*\n){7})");
			bool ok = hm.Success;
			if (ok) foreach (string f in new[] { "// Purpose:", "// Default:", "// Units:", "// Range:", "// Effect:", "// Interactions:", "// Fixed or research-tuned:" }) ok &= hm.Groups[1].Value.Contains(f);
			if (ok) ok &= !Regex.IsMatch(hm.Groups[1].Value, @"// Range:\s*(—|-)?\s*\n");
			Check(ok, "input header: " + name + " has the 7-field // Input: block with an explicit Range");
		}
		foreach (string pair in new[] { "GapMinAtr", "PullbackAtr", "StopAtr" })
			Check(Regex.IsMatch(code, @"\[Input\]\s*public\s+double\s+" + pair + @"Long\b") && Regex.IsMatch(code, @"\[Input\]\s*public\s+double\s+" + pair + @"Short\b") && Regex.IsMatch(code, pair + @"Long = ([\d.]+); " + pair + @"Short = \1;"), "inputs: " + pair + "Long / " + pair + "Short pair with equal defaults");
		Check(code.Contains("public enum EBranch { Hold, Fail }") && code.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && code.Contains("public enum EA213HoldExit { OneR, AvwapTrail }")
			&& Regex.IsMatch(code, @"\[Input\]\s*public\s+EBranch\s+Branch\b") && Regex.IsMatch(code, @"\[Input\]\s*public\s+ESide\s+Side\b") && Regex.IsMatch(code, @"\[Input\]\s*public\s+EA213HoldExit\s+HoldExit\b") && !code.Contains("ETradeSide"), "inputs: typed nested EBranch / ESide / EA213HoldExit (no ETradeSide)");
		Check(code.Contains("Branch = EBranch.Hold; Side = ESide.Both; HoldExit = EA213HoldExit.OneR;") && code.Contains("GapMinAtrLong = 0.50;") && code.Contains("PullbackAtrLong = 0.10;") && code.Contains("StopAtrLong = 0.30;")
			&& code.Contains("HoldCheckHHMM = 1015; FailDeadlineHHMM = 1030;") && code.Contains("NewsExitMinutes = 0;") && code.Contains("NoEntryMinutesBeforeFlat = 25;") && code.Contains("RiskPct = _PortSize.RiskPctDefault;"), "inputs: the locked defaults (Hold, Both, OneR, 0.50, 0.10, 0.30, 10:15, 10:30, news off, cut-off 25, RiskPct 0.01)");
		Check(!Regex.IsMatch(code, @"(Pct|Fraction\w*)\s*/\s*100\b") && !code.Contains("Cfg.") && !Regex.IsMatch(code, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bentryGateNeeds\(|\bsandboxBook\(") && !code.Contains("[Obsolete"), "no port leftovers: no Cfg, Gate, sandboxBook, [Obsolete]; fractions 0..1 (no /100)");

		// Typed MC APIs only, IOG disabled, C# 7.3, colon-escaped TimeSpan formats.
		Check(!Regex.IsMatch(code, @"Enum\.Parse|Enum\.TryParse|GetProperty\(|GetField\(|GetMethod\("), "typed MC APIs only (no Enum.Parse / reflection by name)");
		Check(code.Contains("[IOGMode(IOGMode.Disabled)]"), "IOG disabled");
		Check(!Regex.IsMatch(code, @"\$""|\bswitch\s*\{|\?\?=|\binit;|\bnew\(\)|\bis not null\b|\busing var\b"), "C# 7.3: no interpolated strings, switch expressions, ??=, init, target-typed new, 'is not null' or using declarations");
		Check(Regex.IsMatch(code, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(code, @"\.ToString\(\s*""[hH]{2}:mm") && !Regex.IsMatch(code, @"ToString\(\s*@?""hh:mm"), "TimeSpan formats escape the colon");

		// Intra-bar order (section 4, B2).
		string calc = Between(code, "protected override void CalcBar()", "private bool readData2()");
		int cAv = calc.IndexOf("m_day.AddBar(", StringComparison.Ordinal), cInv = calc.IndexOf("else if (GxInvalidate) GxInvalidate = false;", StringComparison.Ordinal), cNews = calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal),
			cExit = calc.IndexOf("exitBar();", StringComparison.Ordinal), cGuard = calc.IndexOf("if (!IsExist(2)) { logMissingData(\"Data2\"); return; }", StringComparison.Ordinal), cNew5 = calc.IndexOf("bool new5 = readData2();", StringComparison.Ordinal),
			cTrail = calc.IndexOf("trailCheck();", StringComparison.Ordinal), cSetup = calc.IndexOf("setupBar(day, et, closeEt, new5);", StringComparison.Ordinal), cRoll = calc.IndexOf("if (rollOn(1)) m_day.MarkRoll();", StringComparison.Ordinal);
		Check(cAv > 0 && cInv > cAv && cNews > cInv && cExit > cNews && cGuard > cExit && cNew5 > cGuard && cTrail > cNew5 && cSetup > cTrail, "intra-bar order: AVWAP_open, GxInvalidate cleared when flat, GxMinutesToNews, exitBar, Data2 guard, 5-minute flag, AvwapTrail, setup (B2)");
		Check(Regex.IsMatch(calc, @"GxMinutesToNews = minutesToNews\(\);\s*exitBar\(\);") && code.Contains("if (NewsExitMinutes <= 0) return double.NaN;") && !code.Contains("GxMinutesToNews = double.NaN"), "GxMinutesToNews = minutesToNews() right before exitBar");
		Check(cRoll > 0 && cRoll < cGuard && code.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1) || m_day.RollSeen; }"), "roll gate: IsRollWindow(day) || rollOn(1), with rollOn(1) latched on every closed Data1 bar before any return");
		Check(Count(code, "HtfClosedBar(2,") == 3 && code.IndexOf("HtfClosedBar(2,", StringComparison.Ordinal) > code.IndexOf("private bool readData2()", StringComparison.Ordinal), "Data2: closed 5-minute bars only through HtfClosedBar(2, ...) (readData2 and atr5)");
		string atr = Between(code, "private double atr5()", "private EA213BranchRule branchRule()");
		Check(atr.Contains("if (BarsOfData(2).CurrentBar < n + 2) return double.NaN;") && atr.Contains("HtfClosedBar(2, k + 1,") && !code.Contains("averageTrueRange("), "ATR5: the closed-bar atr5() loop, NaN in warm-up, never averageTrueRange (B1)");

		// Day open, gap, branches (sections 4 steps 1-6).
		string open = Between(code, "private void openDay(", "private static string dayText(");
		Check(open.Contains("Session.rthOpen") && open.Contains("Session.priorRthClose") && open.Contains("prior = PriorRthProfile();") && open.Contains("prior.crossesRoll || profileCrossesRoll(prior)") && open.Contains("DailyContext.Atr20d")
			&& open.Contains("_A213Rules.GapKey(prior != null, crosses, atr, o, pc, vah, val, GapMinAtrLong, GapMinAtrShort, out gapSide, out gap)"), "day open: Session RTH open / prior close, PriorRthProfile VA (splice test also asks profileCrossesRoll), ATR20d, the gap filter");
		string setup = Between(code, "private void setupBar(", "private void openDay(");
		Check(setup.Contains("_A213Rules.OpenBar(IsRthValueBarEt(et), closeEt, Session != null ? Session.rthOpen : 0)") && setup.Contains("tradingDayKey(m_t5) == day"), "setup: the open bar after 09:30 with rthOpen > 0; only today's 5-minute bars");
		Check(setup.IndexOf("m_day.FiveMinute(", StringComparison.Ordinal) < setup.IndexOf("if (!entryOpen())", StringComparison.Ordinal) && setup.IndexOf("if (!entryOpen())", StringComparison.Ordinal) < setup.IndexOf("m_day.Data1(", StringComparison.Ordinal), "setup: 5-minute checks, then the cut-off, then the Data1 pullback / trigger");
		Check(setup.Contains("gs > 0 ? PullbackAtrLong : PullbackAtrShort"), "pair keying: the pullback reads the gap-direction pair (I7)");
		string sig = Between(code, "private void signalBar(", "private void marketEntry(");
		int sUsed = sig.IndexOf("if (m_day.Used)", StringComparison.Ordinal), sSpend = sig.IndexOf("m_day.Spend();", StringComparison.Ordinal), sSide = sig.IndexOf("\"side-off\"", StringComparison.Ordinal), sGate = sig.IndexOf("gateKey(day)", StringComparison.Ordinal),
			sBeyond = sig.IndexOf("\"stop-beyond-entry\"", StringComparison.Ordinal), sTarget = sig.IndexOf("\"no-target\"", StringComparison.Ordinal);
		Check(sUsed > 0 && sSpend > sUsed && sSide > sSpend && sGate > sSide && sBeyond > sGate && sTarget > sGate, "signal: attempt-used, then the day is spent before Side, the gates, stop-beyond-entry and no-target (section 4 step 6)");
		Check(sig.Contains("gs > 0 ? StopAtrLong : StopAtrShort") && sig.Contains("_A213Rules.FailStop(gs, m_day.FailExtreme, tick)") && sig.Contains("_A213Rules.FailTarget(side, entry, m_day.Vah, m_day.Val, m_day.PriorClose, tick, out tsrc)"), "signal: Hold stop from the gap-direction pair, Fail stop from the extreme, Fail target VAH / VAL then prior close");

		// Orders and the entry path (sections 4 step 7, 5 Orders, 7).
		Check(code.Contains("\"A213LE\", EOrderAction.Buy") && code.Contains("\"A213SE\", EOrderAction.SellShort") && Count(code, "OrderCreator.") == 2 && !Regex.IsMatch(code, @"EOrderAction\.(Sell|BuyToCover)\b") && code.Contains("GxOrderPrefix = \"A213\"; createGxOrders();"), "orders: A213LE / A213SE market only; exits are GX's (A213LS / LT / LX / LF), no host exit orders");
		Check(!code.Contains("sendExits") && !code.Contains("mustFlatten()") && !code.Contains("flatByEarlyCloseDue") && !Regex.IsMatch(code, @"\bFlatBy\s*=") && !code.Contains("m_lxStp") && !code.Contains("m_sxLmt"), "orders: the port's m_lx / m_sx / stops / limits, sendExits, mustFlatten, flatByEarlyCloseDue and FlatBy are gone");
		Check(code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }") && code.Contains("(entryOpen() ? m_le : null)?.Send(q);") && code.Contains("(entryOpen() ? m_se : null)?.Send(q);") && !Regex.IsMatch(code, @"(?<![\w.?])m_(le|se)\.Send\("), "entry: own-entry entryOpen() pattern, every Send through it");
		string entry = Between(code, "private void marketEntry(", "private void configureGx(");
		int iProp = entry.IndexOf("proposeSize(side, entry, structural, widened)", StringComparison.Ordinal), iPlan = entry.IndexOf("exitPlan(side > 0, entry, structural, q, market(structural), name)", StringComparison.Ordinal), iSend = entry.IndexOf("?.Send(q);", StringComparison.Ordinal);
		Check(iProp > 0 && iPlan > iProp && iSend > iPlan && sig.Contains("double entry = Bars.Close[0]"), "entry: planned entry = the signal close; proposeSize, then exitPlan, then Send in the same CalcBar");
		Check(!Regex.IsMatch(code, @"Math\.Min\(\s*q\s*,|maxContracts|MaxContracts") && code.Contains("sizeZero(side, entry, widened)"), "sizing: the #159 sizer only, no position-size cap; size-0 logs risk$");
		Check(code.Contains("if (m_sent) { m_sent = false; if (GxArmed) { exitDisarm();") && Between(code, "private void newDay()", "private double atr5()").Contains("if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();"), "GX arm: an unfilled market entry (and a new day) drops a flat GX arm");

		// GX wiring (section 5).
		string gx = Between(code, "private void configureGx(", "private ExitMarket market(");
		foreach (string s in new[] { "GxConfig.InitialStop = EInitialStop.EntryProvided;", "GxConfig.TargetMode = ETargetMode.SingleTarget;", "GxConfig.FinalTargetUnit = ETriggerUnit.Points;", "GxConfig.FinalTargetValue = Math.Abs(target - entry);",
			"GxConfig.TargetMode = ETargetMode.None;", "GxConfig.FinalTargetUnit = ETriggerUnit.RMultiple;", "GxConfig.FinalTargetValue = 1.0;", "GxConfig.BreakEven = EBreakEven.Off;", "GxConfig.TrailMode = ETrailMode.None;",
			"GxConfig.SessionExit = ESessionExit.FlatBy;", "GxConfig.FlatByHHMM = -1;", "GxConfig.MaxHoldDays = 0;", "GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;", "GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;", "GxConfig.NewsExitMinutes = NewsExitMinutes;" })
			Check(gx.Contains(s), "GX: " + s);
		Check(code.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);") && code.Contains("private int barMinutes(int ds)"), "GX: Data1 bar minutes through the private barMinutes helper");
		string trail = Between(code, "private void trailCheck()", "private void afterExitBar()");
		Check(trail.Contains("_A213Rules.OneRReached(m_side, m_fill, m_frozenStop, m_best)") && trail.Contains("_A213Rules.TrailExit(m_side, Bars.Close[0], av)") && trail.Contains("GxInvalidate = true;") && code.Contains("m_fill = StrategyInfo.AvgEntryPrice;") && code.Contains("m_frozenStop = m_planStop;")
			&& code.Contains("m_planTrail = br == EA213BranchRule.Hold && HoldExit == EA213HoldExit.AvwapTrail;"), "AvwapTrail: Hold only, 1 R from StrategyInfo.AvgEntryPrice to the frozen GX stop, then a close through AVWAP_open sets GxInvalidate (I8)");
		Check(code.Contains("protected override string PortfolioFamily { get { return \"AV\"; } }") && !code.Contains("portfolioArm("), "M-PORT: PortfolioFamily = AV (locked item 8), no separate portfolioArm");
		Check(code.Contains("EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"), "M-EVENT: tier-1 blackout -2/+10 blocks entries (no flatten)");

		// Logging (section 9).
		Check(Count(code, "logSkip(") >= 15 && !code.Contains("noteSkip(") && !Regex.IsMatch(code, @"trace\(ETraceLevel\.Journal, [^;]*skip:") && !code.Contains("File.WriteAllText"), "skips: rate-limited logSkip Info lines (no Journal skip strings)");
		foreach (string key in new[] { "warmup", "prior-crosses-roll", "no-gap", "open-inside-value", "gap-against-value", "hold-lost", "fail-deadline", "stop-beyond-entry", "no-target", "roll-window", "news", "event-blackout", "side-off", "size-0", "attempt-used", "entry-cutoff" })
			Check(code.Contains("\"" + key + "\""), "skip key " + key + " is logged (section 9)");
		Check(code.Contains("no confirmation by FailDeadlineHHMM") && code.Contains("no trigger by cut-off") && code.Contains("logSkip(\"fail-deadline\", \"no confirmation by FailDeadlineHHMM("), "fail-deadline details tell the two cases apart (R2)");
		Check(code.Contains("ID + \" CFG v(\"") && code.Contains("branch(\" + Branch") && code.Contains("holdExit(\" + HoldExit") && code.Contains("floorTicks(\" + m_floorTicks") && code.Contains("roll(\" + RollDetection")
			&& code.Contains("ID + \" GAP day(\"") && code.Contains("tradable(\"") && code.Contains("ID + \" SIGNAL branch(\"") && code.Contains("ID + \" EXIT side(\"") && code.Contains("logSignal(ID, side,") && code.Contains("journalArm(name, entry, widened, shown, ctx);"),
			"logging: CFG (Branch, Side, HoldExit, floorTicks, roll), GAP (once per session), SIGNAL, EXIT, logSignal and journalArm lines");
		Check(code.Contains("private const string ID = \"A2-13\";"), "logging: prefix A2-13");
	}
}
