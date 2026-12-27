using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring the off-MC rules cannot run (the cost floor, StartCalc order, the input
// header, typed APIs, the entry path and the GX wiring). Paths are relative to tests/Ps19Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Ps19.cs"));
		string code = Regex.Replace(src, @"//[^\n]*", "");

		// File layout: the pure rules outside #if !PS19_OFFMC, the strategy class inside it; class and file name kept (section 14 item 6).
		int iIf = code.IndexOf("#if !PS19_OFFMC", StringComparison.Ordinal), iRules = code.IndexOf("internal static class _Ps19Rules", StringComparison.Ordinal), iAtt = code.IndexOf("internal sealed class _Ps19Attempt", StringComparison.Ordinal), iCls = code.IndexOf("public class _PS_19_PoorHighRun : _VolumeProfileFuturesBase", StringComparison.Ordinal);
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iAtt > 0 && iAtt < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _Ps19Rules / _Ps19Attempt outside #if !PS19_OFFMC, _PS_19_PoorHighRun inside it");
		Check(src.Contains("// Rules version: specs/strategies/13-ps-19-poor-high-low-run-through.md Rev 1.2") && code.Contains("private const string RulesVersion = \"spec13-rev1.2\";"), "header and CFG name spec 13 Rev 1.2");
		Check(!src.Contains("GX is not built") && !src.Contains("GX is specified and not yet in the build"), "header: no stale 'GX is not built' lines from the port");

		// optionalCostFloor: one call site (ensureFloor, guarded by m_floorResolved), resolved in StartCalc after the run reset -> one startup Warning.
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }"), "cost floor: optionalCostFloor(1) resolved once per run (one call site)");
		Check(!code.Contains("requireCostFloor(") && !code.Contains("costFloorTicks("), "cost floor: no hard requireCostFloor / costFloorTicks for a missing cost row");
		string start = Between(code, "protected override void StartCalc()", "private void resetRun()");
		int iNeeds = start.IndexOf("sizerNeeds(", StringComparison.Ordinal), iHtf = start.IndexOf("HtfStreams = new[] { 2 };", StringComparison.Ordinal);
		int iBase = start.IndexOf("base.StartCalc();", StringComparison.Ordinal), iReset = start.IndexOf("resetRun();", StringComparison.Ordinal), iFloor = start.IndexOf("ensureFloor();", StringComparison.Ordinal);
		Check(iNeeds >= 0 && start.Substring(start.IndexOf('{') + 1).TrimStart().StartsWith("sizerNeeds(", StringComparison.Ordinal), "StartCalc: sizerNeeds is the first statement");
		Check(iHtf > iNeeds && iBase > iHtf, "StartCalc: HtfStreams = Data2 before base.StartCalc");
		Check(Regex.IsMatch(start, @"DevelopingSource = EDevelopingSource\.Own; OwnProfileWindow = EOwnProfileWindow\.Rth;\s*/\*[\s\S]*?\*/\s*DvpConfig\.journalFits = DvpConfig\.journalRails = traceOn\(ETraceLevel\.Verbose\);\s*(/\*[\s\S]*?\*/)?\s*base\.StartCalc\(\);"), "StartCalc: Own RTH profiles re-applied and the DVP journals Verbose before base.StartCalc");
		Check(iReset > iBase && iFloor > iReset, "StartCalc: base.StartCalc, then resetRun, then ensureFloor (the startup Warning)");
		Check(Between(code, "protected override void Create()", "protected override void StartCalc()").Contains("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;"), "Create: DevelopingSource Own, OwnProfileWindow Rth (PriorRthProfile)");

		// Every [Input] has a header block with the seven fields and an explicit Range (no dash placeholder).
		var inputs = Regex.Matches(code, @"\[Input\]\s*public\s+[\w\.]+\s+(\w+)");
		Check(inputs.Count == 24, "inputs: " + inputs.Count + " [Input] properties (18 strategy + 6 sizer)");
		foreach (Match m in inputs)
		{
			string name = m.Groups[1].Value;
			var hm = Regex.Match(src, @"// Input: [^\n]*\b" + name + @"\b[^\n]*\n((?://[^\n]*\n){7})");
			bool ok = hm.Success;
			if (ok) foreach (string f in new[] { "// Purpose:", "// Default:", "// Units:", "// Range:", "// Effect:", "// Interactions:", "// Fixed or research-tuned:" }) ok &= hm.Groups[1].Value.Contains(f);
			if (ok) ok &= !Regex.IsMatch(hm.Groups[1].Value, @"// Range:\s*(—|-)?\s*\n");
			Check(ok, "input header: " + name + " has the 7-field // Input: block with an explicit Range");
		}
		foreach (string pair in new[] { "PoorFraction", "PoorMinRows", "DeltaMinTicks", "DeltaAtr", "StopAtr", "TargetR" })
			Check(Regex.IsMatch(code, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Long\b") && Regex.IsMatch(code, @"\[Input\]\s*public\s+\w+\s+" + pair + @"Short\b") && Regex.IsMatch(code, pair + @"Long = ([\d.]+); " + pair + @"Short = \1;"), "inputs: " + pair + "Long / " + pair + "Short pair with equal defaults");
		Check(code.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && code.Contains("public enum EPs19Level { PoorOnly, AnyPriorExtreme, NonPoorOnly }") && Regex.IsMatch(code, @"\[Input\]\s*public\s+ESide\s+Side\b") && Regex.IsMatch(code, @"\[Input\]\s*public\s+EPs19Level\s+LevelMode\b"), "inputs: typed nested ESide / EPs19Level (with NonPoorOnly, I6)");
		Check(code.Contains("Side = ESide.Both; LevelMode = EPs19Level.PoorOnly;") && code.Contains("PoorFractionLong = 0.5;") && code.Contains("PoorMinRowsLong = 2;") && code.Contains("DeltaMinTicksLong = 2;") && code.Contains("DeltaAtrLong = 0.10;")
			&& code.Contains("StopAtrLong = 0.5;") && code.Contains("TargetRLong = 1.0;") && code.Contains("WindowStartHHMM = 945; WindowEndHHMM = 1430;") && code.Contains("NewsExitMinutes = 0;") && code.Contains("NoEntryMinutesBeforeFlat = 25;"), "inputs: the locked defaults (Both, PoorOnly, 0.5, 2, 2 ticks, 0.10, 0.5, 1.0 R, 09:45-14:30, news off, cut-off 25)");
		Check(!Regex.IsMatch(code, @"(Pct|Fraction\w*)\s*/\s*100\b") && !code.Contains("class Ps19Config") && !code.Contains("Cfg.") && !Regex.IsMatch(code, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bentryGateNeeds\(|\bhonorExit\("), "port leftovers dropped: no Cfg, Gate, ExitMode, hostGate / entryCutoff; fractions 0..1 (no /100)");

		// Typed MC APIs only, IOG disabled, C# 7.3, colon-escaped TimeSpan formats.
		Check(!Regex.IsMatch(code, @"Enum\.Parse|Enum\.TryParse|GetProperty\(|GetField\(|GetMethod\("), "typed MC APIs only (no Enum.Parse / reflection by name)");
		Check(code.Contains("[IOGMode(IOGMode.Disabled)]"), "IOG disabled");
		Check(!Regex.IsMatch(code, @"\$""|\bswitch\s*\{|\?\?=|\binit;|\bnew\(\)"), "C# 7.3: no interpolated strings, switch expressions, ??=, init or target-typed new");
		Check(Regex.IsMatch(code, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(code, @"\.ToString\(\s*""[hH]{2}:mm"), "TimeSpan formats escape the colon");

		// Orders and the entry path (sections 4 step 6, 5 Orders, 7).
		Check(code.Contains("\"PS19LE\", EOrderAction.Buy") && code.Contains("\"PS19SE\", EOrderAction.SellShort") && Count(code, "OrderCreator.") == 2 && !Regex.IsMatch(code, @"EOrderAction\.(Sell|BuyToCover)\b") && code.Contains("GxOrderPrefix = \"PS19\"; createGxOrders();"), "orders: PS19LE / PS19SE market only; exits are GX's (PS19LS / LT / LX), no host exit orders");
		Check(code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }") && code.Contains("(entryOpen() ? m_le : null)?.Send(q);") && code.Contains("(entryOpen() ? m_se : null)?.Send(q);") && !Regex.IsMatch(code, @"(?<![\w.?])m_(le|se)\.Send\("), "entry: own-entry entryOpen() pattern, every Send through it");
		string entry = Between(code, "private void marketEntry(", "// ---- GX");
		int iProp = entry.IndexOf("proposeSize(side, entry, structural, widened)", StringComparison.Ordinal), iPlan = entry.IndexOf("exitPlan(side > 0, entry, structural, q, mkt, name)", StringComparison.Ordinal), iSend = entry.IndexOf("?.Send(q);", StringComparison.Ordinal);
		Check(entry.Contains("entry = m_c5;") && iProp > 0 && iPlan > iProp && iSend > iPlan, "entry: planned entry = the qualifying 5-minute close (N3); proposeSize, then exitPlan, then Send in the same CalcBar");
		string sig = Between(code, "private void signalBar(", "private void marketEntry(");
		int iUsed = sig.IndexOf("if (m_st.Used)", StringComparison.Ordinal), iSpend = sig.IndexOf("m_st.Spend();", StringComparison.Ordinal), iSide = sig.IndexOf("\"side-off\"", StringComparison.Ordinal), iGate = sig.IndexOf("gateKey(day)", StringComparison.Ordinal);
		Check(iUsed > 0 && iSpend > iUsed && iSide > iSpend && iGate > iSpend, "first signal: the day is spent on the first qualifying close before Side and the gates (locked, section 14 item 5)");
		Check(sig.IndexOf("_Ps19Rules.InWindow(et5, WindowStartHHMM, WindowEndHHMM)", StringComparison.Ordinal) >= 0 && sig.Contains("ToEastern(m_last5).TimeOfDay"), "window: tested on the 5-minute close time (section 14 item 4)");
		Check(code.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }") && code.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;"), "roll gate: IsRollWindow(day) || rollOn(1), Table roll detection");
		Check(code.Contains("prior = PriorRthProfile();") && code.Contains("IsPoorHigh(prior, PoorFractionLong, PoorMinRowsLong)") && code.Contains("IsPoorLow(prior, PoorFractionShort, PoorMinRowsShort)") && code.Contains("prior.crossesRoll"), "level: PriorRthProfile with the IsPoorHigh / IsPoorLow inputs and the splice flag");
		Check(code.Contains("if (m_sent) { m_sent = false; if (GxArmed) { exitDisarm();") && Between(code, "private void newDay()", "private EPs19LevelRule levelRule()").Contains("if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();"), "GX arm: an unfilled market entry (and a new day) drops a flat GX arm");

		// GX wiring (section 5, N2, N6, R2).
		string gx = Between(code, "private void configureGx(", "private ExitMarket market(");
		foreach (string s in new[] { "GxConfig.InitialStop = EInitialStop.EntryProvided;", "GxConfig.TargetMode = ETargetMode.SingleTarget;", "GxConfig.FinalTargetUnit = ETriggerUnit.RMultiple;", "GxConfig.FinalTargetValue = side > 0 ? TargetRLong : TargetRShort;",
			"GxConfig.BreakEven = EBreakEven.Off;", "GxConfig.TrailMode = ETrailMode.None;", "GxConfig.SessionExit = ESessionExit.FlatBy;", "GxConfig.FlatByHHMM = -1;", "GxConfig.MaxHoldDays = 0;", "GxConfig.TimeStopMinutes = 0;", "GxConfig.NewsExitMinutes = NewsExitMinutes;" })
			Check(gx.Contains(s), "GX: " + s);
		Check(code.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);") && code.Contains("private int barMinutes(int ds)"), "GX: Data1 bar minutes through the private barMinutes helper");
		Check(Regex.IsMatch(Between(code, "protected override void CalcBar()", "private void newDay()"), @"GxMinutesToNews = minutesToNews\(\);\s*exitBar\(\);") && code.Contains("if (NewsExitMinutes <= 0) return double.NaN;") && !code.Contains("GxMinutesToNews = double.NaN"), "R2: GxMinutesToNews = minutesToNews() right before exitBar");
		Check(code.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }") && !code.Contains("portfolioArm("), "M-PORT: PortfolioFamily = PS, no separate portfolioArm");
		Check(code.Contains("EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"), "M-EVENT: tier-1 blackout -2/+10 blocks entries (no flatten)");

		// Logging (section 9).
		Check(Count(code, "logSkip(") >= 10 && !code.Contains("noteSkip(") && !Regex.IsMatch(code, @"trace\(ETraceLevel\.Journal, [^;]*skip:"), "skips: rate-limited logSkip Info lines (no Journal skip strings)");
		foreach (string key in new[] { "roll-window", "news", "event-blackout", "cutoff", "side-off", "size-0", "attempt-used", "warmup" })
			Check(code.Contains("\"" + key + "\""), "skip key " + key + " is logged");
		foreach (string key in new[] { "no-poor-high", "no-poor-low", "prior-crosses-roll" })
			Check(code.Contains("\"" + key + "\""), "level skip key " + key + " comes from _Ps19Rules.LevelSkip");
		Check(code.Contains("ID + \" CFG v(\"") && code.Contains("floorTicks(\" + m_floorTicks") && code.Contains("roll(\" + RollDetection") && code.Contains("ID + \" LEVEL day(\"") && code.Contains("ID + \" SIGNAL side(\"") && code.Contains("ID + \" EXIT side(\"") && code.Contains("logSignal(ID, side,"), "logging: CFG (floorTicks, roll, LevelMode, Side), LEVEL, SIGNAL, EXIT and logSignal lines");
	}
}
