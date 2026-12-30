using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring the off-MC rules cannot run (the cost floor, StartCalc order, the input
// header, typed APIs, the market-entry lifecycle, the VWAP-cross exit and the GX wiring). Paths are relative to tests/A212Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "A212.cs"));
		string code = Regex.Replace(src, @"//[^\n]*", "");

		// optionalCostFloor: one call site (ensureFloor, guarded by m_floorResolved), resolved in StartCalc after the run reset -> one startup Warning.
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }"), "cost floor: optionalCostFloor(1) resolved once per run (one call site)");
		Check(!code.Contains("requireCostFloor(") && !code.Contains("costFloorTicks("), "cost floor: no hard requireCostFloor / costFloorTicks for a missing cost row");
		string start = Between(code, "protected override void StartCalc()", "private void resetRun()");
		int iBase = start.IndexOf("base.StartCalc();", StringComparison.Ordinal), iReset = start.IndexOf("resetRun();", StringComparison.Ordinal), iFloor = start.IndexOf("ensureFloor();", StringComparison.Ordinal);
		Check(start.Substring(start.IndexOf('{') + 1).TrimStart().StartsWith("sizerNeeds(", StringComparison.Ordinal), "StartCalc: sizerNeeds is the first statement");
		Check(iReset > iBase && iFloor > iReset, "StartCalc: base.StartCalc, then resetRun, then ensureFloor (the startup Warning)");
		Check(start.Contains("if (VwapAnchor == EA212VwapAnchor.ChartSession) { Vwap1Type = EVwapType.Session; Vwap1DataStream = 1; }") && start.IndexOf("Vwap1Type", StringComparison.Ordinal) < iBase, "F-VWAP Session slot only for the ChartSession comparison cell, set before base.StartCalc");

		// Every [Input] has a header block with the seven fields and an explicit Range (no dash placeholder).
		var inputs = Regex.Matches(code, @"\[Input\]\s*public\s+[\w\.]+\s+(\w+)");
		Check(inputs.Count == 17, "inputs: " + inputs.Count + " [Input] properties (11 strategy + 6 sizer)");
		foreach (Match m in inputs)
		{
			string name = m.Groups[1].Value;
			var hm = Regex.Match(src, @"// Input: [^\n]*\b" + name + @"\b[^\n]*\n((?://[^\n]*\n){7})");
			bool ok = hm.Success;
			if (ok) foreach (string f in new[] { "// Purpose:", "// Default:", "// Units:", "// Range:", "// Effect:", "// Interactions:", "// Fixed or research-tuned:" }) ok &= hm.Groups[1].Value.Contains(f);
			if (ok) ok &= !Regex.IsMatch(hm.Groups[1].Value, @"// Range:\s*(—|-)?\s*\n");
			Check(ok, "input header: " + name + " has the 7-field // Input: block with an explicit Range");
		}
		foreach (string pair in new[] { "DeltaMin", "StopAtr" })
			Check(Regex.IsMatch(code, @"\[Input\]\s*public\s+double\s+" + pair + @"Long\b") && Regex.IsMatch(code, @"\[Input\]\s*public\s+double\s+" + pair + @"Short\b") && Regex.IsMatch(code, pair + @"Long = ([\d.]+); " + pair + @"Short = \1;"), "inputs: " + pair + "Long / " + pair + "Short pair with equal defaults (XLong / XShort)");
		Check(code.Contains("DeltaMinLong = 0.25;") && code.Contains("StopAtrLong = 1.0;") && code.Contains("DecisionHHMM = 1100; AtrLength = 14;") && !Regex.IsMatch(code, @"(Pct|Fraction|Mult)\w*\s*/\s*100\b") && Count(code, "/ 100") == 1 && code.Contains("hhmm / 100"), "defaults 0.25 / 1.0 / 11:00 / 14; no 0..100 inputs, no /100");
		Check(code.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && code.Contains("public enum EA212VwapAnchor { RthLocal, ChartSession }") && code.Contains("Side = ESide.Both; VwapAnchor = EA212VwapAnchor.RthLocal; VwapCrossExit = true;") && !code.Contains("EDeltaMin"), "typed nested enums; defaults Both / RthLocal / VWAP-cross on (the port's EDeltaMin is gone)");

		// Typed MC APIs only, IOG disabled, C# 7.3, colon-escaped TimeSpan formats, no deep Bars[k].
		Check(!Regex.IsMatch(code, @"Enum\.Parse|Enum\.TryParse|GetProperty\(|GetField\(|GetMethod\("), "typed MC APIs only (no Enum.Parse / reflection by name)");
		Check(code.Contains("[IOGMode(IOGMode.Disabled)]"), "IOG disabled");
		Check(!Regex.IsMatch(code, @"\$""|\bswitch\s*\{|\?\?=|\binit;|\bnew\(\)"), "C# 7.3: no interpolated strings, switch expressions, ??=, init or target-typed new");
		Check(Regex.IsMatch(code, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(code, @"\.ToString\(\s*""[hH]{2}:mm"), "TimeSpan formats escape the colon");
		Check(!Regex.IsMatch(code, @"Bars\.(Close|High|Low|Open|Volume|Ticks)\[[1-9]"), "no deep Data1 Bars[k] reads (member state; MaxBarsBack 49)");
		Check(!code.Contains("IsExist(2)") && !code.Contains("logMissingData(") && !code.Contains("BarsOfData(2)") && !code.Contains("IsRth()"), "no Data2 requirement (locked item 6); explicit ET window, not IsRth() (I2)");
		Check(!code.Contains("Vw01RthVwapAccumulator") && code.Contains("internal sealed class A212RthVwapAccumulator"), "own A212RthVwapAccumulator, no VW-01 reference (I4)");

		// CalcBar order and the GX wiring.
		string calc = Between(code, "protected override void CalcBar()", "private void accumulate(");
		int iAcc = calc.IndexOf("accumulate(etClose);", StringComparison.Ordinal), iExit = calc.IndexOf("exitBar();", StringComparison.Ordinal), iDecide = calc.IndexOf("decide(day);", StringComparison.Ordinal);
		Check(iAcc >= 0 && iAcc < calc.IndexOf("int pos = StrategyInfo.MarketPosition;", StringComparison.Ordinal), "accumulators run on every closed bar before the position branch (sVWAP live for the exit)");
		Check(Regex.IsMatch(calc, @"GxMinutesToNews = minutesToNews\(\);\s*exitBar\(\);") && iExit < iDecide, "R2: GxMinutesToNews = minutesToNews() right before exitBar; exitBar before any entry decision");
		Check(calc.Contains("else if (GxInvalidate) GxInvalidate = false;") && calc.Contains("if (m_mktSent) { m_mktSent = false; if (GxArmed) notFilled(); }") && Between(code, "private void notFilled()", "// ---- GX").Contains("exitDisarm();"), "GxInvalidate cleared when flat; an unfilled market entry drops the GX arm (exitDisarm)");
		Check(calc.Contains("if (m_invalid || m_st.Decided || !_A212Rules.DecideNow(et, DecisionHHMM)) return;"), "one decision per session at the first bar at or after DecisionHHMM; invalid inputs never trade");
		string dec = Between(code, "private void decide(DateTime day)", "private bool rollDay(");
		int dDecide = dec.IndexOf("m_st.Decide();", StringComparison.Ordinal), dWarm = dec.IndexOf("\"warmup\"", StringComparison.Ordinal), dSetup = dec.IndexOf("\"setup-not-met\"", StringComparison.Ordinal), dSide = dec.IndexOf("\"side-off\"", StringComparison.Ordinal), dGate = dec.IndexOf("gateKey(day)", StringComparison.Ordinal), dSize = dec.IndexOf("proposeSize(", StringComparison.Ordinal), dPlan = dec.IndexOf("exitPlan(", StringComparison.Ordinal), dSend = dec.IndexOf("?.Send(q);", StringComparison.Ordinal);
		Check(dDecide >= 0 && dDecide < dWarm && dWarm < dSetup && dSetup < dSide && dSide < dGate && dGate < dSize && dSize < dPlan && dPlan < dSend, "decision order: decided first, warmup, setup, side, gates, sizer, exitPlan, Send (same CalcBar)");
		Check(dec.Contains("logDecide(day, vw, tw, atr, d, close, side);") && dec.IndexOf("logDecide(", StringComparison.Ordinal) < dWarm, "the DECIDE line is written once per session before any skip (event-study record)");
		Check(dec.Contains("int q = proposeSize(side, close, structural, widened);") && dec.Contains("_A212Rules.Widen(side, close, structural, m_floorTicks * orderTick())"), "sizer: proposeSize(side, entry, structural, widened) with the cost-floor-widened stop");
		Check(code.Contains("(entryOpen() ? m_le : null)?.Send(q);") && code.Contains("(entryOpen() ? m_se : null)?.Send(q);") && code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "own-entry cutoff pattern (cutOwn): entryOpen() exactly, every market Send through it");
		Check(code.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }"), "roll gate: IsRollWindow(day) || rollOn(1)");
		Check(!code.Contains("sandboxBook(") && !code.Contains("RestingEntry") && !code.Contains("sendExits") && !code.Contains("mustFlatten()") && !code.Contains("portfolioArm("), "no sandboxBook / RestingEntry / local sendExits / mustFlatten / portfolioArm");
		Check(!Regex.IsMatch(code, @"Math\.Min\(\s*q\s*,|maxContracts|MaxContracts|q\s*=\s*Math\.Min"), "no arbitrary position-size cap (owner rule)");

		string cfg = Between(code, "private void configureGx()", "private ExitMarket market(");
		Check(cfg.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && cfg.Contains("GxConfig.TargetMode = ETargetMode.None;") && cfg.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.RMultiple;"), "GX: EntryProvided stop, TargetMode None, FinalTargetUnit RMultiple set explicitly");
		Check(cfg.Contains("GxConfig.BreakEven = EBreakEven.Off;") && cfg.Contains("GxConfig.TrailMode = ETrailMode.None;") && cfg.Contains("GxConfig.TimeStopBars = 0;"), "GX: BreakEven Off (B3), no trail, no time stop");
		Check(cfg.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && !Regex.IsMatch(code, @"GxConfig\.FlatByHHMM\s*=") && cfg.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;"), "GX: flat by 15:55 ET (FlatByHHMM at its default), NewsExitMinutes wired");
		Check(code.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);") && code.Contains("private int barMinutes(int ds)"), "GX: Data1 bar minutes through the private barMinutes helper");
		string mg = Between(code, "private void manage(DateTime etClose, DateTime day)", "private void afterExitBar()");
		Check(mg.Contains("if (!VwapCrossExit || GxInvalidate) return;") && mg.Contains("GxInvalidate = true; m_crossed = true;") && mg.Contains("_A212Rules.InRth(et) && _A212Rules.BucketEnd(etClose)"), "VWAP-cross exit: GxInvalidate on a bucket-ending RTH bar while in position (VwapCrossExit)");
		Check(!code.Contains("\"A212LX\"") && !code.Contains("\"A212SX\"") && !code.Contains("\"A212LS\"") && !code.Contains("\"A212SS\"") && !Regex.IsMatch(code, @"EOrderAction\.(Sell|BuyToCover)\b") && code.Contains("GxOrderPrefix = \"A212\"; createGxOrders();"), "the host creates no exit orders (no A212LX / SX / LS / SS of its own); GX prefix A212");
		Check(code.Contains("\"A212LE\", EOrderAction.Buy") && code.Contains("\"A212SE\", EOrderAction.SellShort") && Count(code, "Contracts.UserSpecified") == 2 && Count(code, "OrderCreator.MarketNextBar(") == 2, "distinct Contracts.UserSpecified market entries A212LE / A212SE");
		Check(code.Contains("protected override string PortfolioFamily { get { return \"VW\"; } }"), "M-PORT: PortfolioFamily = VW");
		Check(code.Contains("EventConfig.enabled = true;") && code.Contains("EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"), "M-EVENT: T1 blackout -2/+10, no flatten");
		Check(code.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;"), "rolls: RollDetection Table from the profile");

		// Skips and log lines.
		Check(Count(code, "logSkip(") >= 9 && !code.Contains("noteSkip(") && !Regex.IsMatch(code, @"trace\(ETraceLevel\.Journal, [^;]*skip:"), "skips: rate-limited logSkip Info lines (no Journal skip strings)");
		foreach (string key in new[] { "setup-not-met", "warmup", "roll-window", "news", "event-blackout", "cutoff", "side-off", "size-0", "plan-rejected", "position-open", "not-filled" })
			Check(code.Contains("\"" + key + "\""), "skip key " + key + " is logged");
		foreach (string line in new[] { " CFG v(", " DECIDE day(", " ARM ", " VWAP-CROSS side(", " EXIT side(" })
			Check(code.Contains(line), "log line A2-12" + line.TrimEnd('(') + " exists");
		Check(code.Contains("floorTicks(") && code.Contains("roll(\" + RollDetection") && code.Contains("VwapAnchor(\" + VwapAnchor") && code.Contains("side(\" + Side"), "CFG line carries floorTicks, roll, VwapAnchor and Side");
		Check(src.Contains("SHORT SIDE UNCONFIRMED"), "header flags the short side unconfirmed (locked item 4)");

		// Layout: the pure rules outside #if !A212_OFFMC, the strategy inside.
		int at = code.IndexOf("#if !A212_OFFMC", StringComparison.Ordinal);
		Check(at > 0 && code.IndexOf("internal static class _A212Rules", StringComparison.Ordinal) < at && code.IndexOf("internal sealed class A212Atr30", StringComparison.Ordinal) < at && code.IndexOf("internal sealed class _A212Day", StringComparison.Ordinal) < at && code.IndexOf("public class _A2_12_VwapTwapDivergence", StringComparison.Ordinal) > at && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: pure rules outside #if !A212_OFFMC, strategy inside");
		Check(src.Contains("// Chart: Data1 = 1-minute.") && src.Contains("// Data2: Not applicable. 30-minute buckets are built from Data1.") && !src.Contains("Data2 = 30-minute"), "header section 8: no Data2 (the port's contradictory Data2 lines are rewritten)");
	}
}
