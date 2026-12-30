using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring the off-MC rules cannot run (the cost floor, the StartCalc order, the input header, typed
// APIs, the intra-bar order, the order objects, the entry path, the host-managed exits and the logging). Paths are relative to tests/Vw08Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Vw08.cs"));
		string code = Regex.Replace(src, @"//[^\n]*", "");

		// Layout and identity (section 14 item 1).
		int iIf = code.IndexOf("#if !VW08_OFFMC", StringComparison.Ordinal), iRules = code.IndexOf("internal static class _Vw08Rules", StringComparison.Ordinal), iVw = code.IndexOf("internal sealed class _Vw08Vwap", StringComparison.Ordinal),
			iDay = code.IndexOf("internal sealed class _Vw08Day", StringComparison.Ordinal), iCls = code.IndexOf("public class _VW_08_VwapCrossCanary : _VolumeProfileFuturesBase", StringComparison.Ordinal);
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iVw > 0 && iVw < iIf && iDay > 0 && iDay < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _Vw08Rules / _Vw08Vwap / _Vw08Day outside #if !VW08_OFFMC, _VW_08_VwapCrossCanary inside it");
		Check(src.Contains("// Rules version: specs/strategies/34-vw-08-vwap-cross-holy-grail-canary.md Rev 1.3") && code.Contains("private const string RulesVersion = \"spec34-rev1.3\";") && code.Contains("private const string ID = \"VW-08\";"), "header and CFG name spec 34 Rev 1.3; log prefix VW-08");
		Check(code.Contains("public _VW_08_VwapCrossCanary(object _ctx) : base(_ctx)") && code.Contains("[IOGMode(IOGMode.Disabled)]") && Count(code, "public class ") == 1, "one public class, IOG disabled");
		Check(code.Contains("protected override string PortfolioFamily { get { return \"VW\"; } }"), "M-PORT: PortfolioFamily = VW (section 6)");
		Check(!src.Contains("[Obsolete") && !code.Contains("Enum.Parse") && !code.Contains("GetMethod(") && !code.Contains("GetProperty(") && !code.Contains("InvokeMember"), "typed APIs: no [Obsolete], Enum.Parse or reflection by name");
		Check(!code.Contains("_Gate0") && !code.Contains("EGate0Canary"), "the Gate 0 canary is not referenced or changed (section 14 item 1)");

		// Cost floor (Ettienne 2026-12-20): one call site, guarded, reset per run, resolved at startup.
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }"), "cost floor: optionalCostFloor(1) resolved once per run (one call site)");
		Check(!code.Contains("requireCostFloor(") && !code.Contains("costFloorTicks("), "cost floor: no hard requireCostFloor / costFloorTicks for a missing cost row");
		Check(Between(code, "private void resetRun()", "private bool entryOpen()").Contains("m_floorResolved = false;"), "cost floor: m_floorResolved reset in resetRun");

		// StartCalc order.
		string start = Between(code, "protected override void StartCalc()", "private void resetRun()");
		int iNeeds = start.IndexOf("sizerNeeds(", StringComparison.Ordinal), iRollOff = start.IndexOf("if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;", StringComparison.Ordinal),
			iNd = start.IndexOf("NeedsDaily = false;", StringComparison.Ordinal), iDvp = start.IndexOf("DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);", StringComparison.Ordinal),
			iBase = start.IndexOf("base.StartCalc();", StringComparison.Ordinal), iReset = start.IndexOf("resetRun();", StringComparison.Ordinal), iFloor = start.IndexOf("ensureFloor();", StringComparison.Ordinal);
		Check(iNeeds >= 0 && start.Substring(start.IndexOf('{') + 1).TrimStart().StartsWith("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));", StringComparison.Ordinal), "StartCalc: sizerNeeds is the first statement");
		Check(iRollOff > iNeeds && iNd > iNeeds && iDvp > iNd && iBase > iDvp, "StartCalc: RollDetection Off on a non-future, NeedsDaily = false (G1) and the DVP journals Verbose (O1) before base.StartCalc");
		Check(Regex.IsMatch(start, @"DvpConfig\.journalFits\s*=\s*DvpConfig\.journalRails\s*=\s*traceOn\(ETraceLevel\.Verbose\);[^;]*?base\.StartCalc\(\);"), "StartCalc: the SandboxCompile DVP pattern (no statement between the journals and base.StartCalc)");
		Check(iReset > iBase && iFloor > iReset, "StartCalc: base.StartCalc, then resetRun, then ensureFloor (the startup Warning)");
		Check(start.Contains("if (SizingMode == ESizingMode.ThreeCap && traceOn(ETraceLevel.Warning))") && start.Contains("ETraceLevel.Warning, ID + \" Warning: SizingMode ThreeCap"), "StartCalc: a Warning when ThreeCap would size the no-stop canary on the 1-tick reference stop");
		Check(!code.Contains("NeedsDaily = true") && !code.Contains("DailyConfig.") && !code.Contains("PriceActionConfig.") && !code.Contains("EventConfig.") && !code.Contains("HtfStreams") && !code.Contains("DevelopingSource")
			&& !code.Contains("Vwap1Type"), "no daily series, PRICEACTION, M-EVENT, HTF streams, DVP source or base Session VWAP slot (sections 2, 3, 7)");

		// Create: orders and roll detection.
		string create = Between(code, "protected override void Create()", "protected override void StartCalc()");
		Check(create.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;"), "Create: RollDetection = Table from the profile (section 7)");
		Check(create.Contains("m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, \"VW08LE\", EOrderAction.Buy));")
			&& create.Contains("m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, \"VW08SE\", EOrderAction.SellShort));")
			&& create.Contains("m_lx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, \"VW08LX\", EOrderAction.Sell));")
			&& create.Contains("m_sx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, \"VW08SX\", EOrderAction.BuyToCover));") && Count(code, "OrderCreator.") == 4,
			"Create: four market orders VW08LE / VW08SE / VW08LX / VW08SX, Contracts.UserSpecified (section 5 Orders)");
		Check(!code.Contains("createGxOrders(") && !code.Contains("GxOrderPrefix") && !code.Contains("exitBar(") && !code.Contains("exitPlan(") && !code.Contains("exitDisarm(") && !code.Contains("GxInvalidate") && !code.Contains("GxConfig.")
			&& !code.Contains("ESessionExit.") && !code.Contains("GxMinutesToNews"), "host-managed: no GX orders, exitBar, exitPlan, GxInvalidate, GxConfig or ESessionExit literal (B2; flatBy / gx counts unchanged)");

		// Inputs: the six sizer inputs only, the _PortSize constructor defaults (B4), no NoEntryMinutesBeforeFlat (B3), no DisasterStopAtr (not built).
		var inputs = Regex.Matches(code, @"\[Input\]\s*public\s+[\w\.]+\s+(\w+)");
		Check(inputs.Count == 6, "inputs: " + inputs.Count + " [Input] properties (the 6 sizer inputs)");
		Check(code.Contains("SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;"),
			"inputs: the six #159 sizer inputs with the _PortSize defaults (ThreeCap, FixedContractsDefault, RiskPct 0.01; B4)");
		Check(!code.Contains("NoEntryMinutesBeforeFlat") && !code.Contains("DisasterStopAtr ") && !Regex.IsMatch(code, @"\[Input\][^\n]*DisasterStopAtr"), "inputs: no NoEntryMinutesBeforeFlat (B3) and no DisasterStopAtr input (the disaster-stop alternative is not built)");
		Check(!Regex.IsMatch(code, @"(Pct)\s*/\s*100\b") && !code.Contains("* 100"), "fractions: no /100 or *100 on a percentage input");
		foreach (Match m in inputs)
		{
			string name = m.Groups[1].Value;
			var hm = Regex.Match(src, @"// Input: [^\n]*\b" + name + @"\b[^\n]*\n((?://[^\n]*\n){7})");
			bool ok = hm.Success;
			if (ok) foreach (string f in new[] { "// Purpose:", "// Default:", "// Units:", "// Range:", "// Effect:", "// Interactions:", "// Fixed or research-tuned:" }) ok &= hm.Groups[1].Value.Contains(f);
			if (ok) ok &= !Regex.IsMatch(hm.Groups[1].Value, @"// Range:\s*(—|-)?\s*\n") && !hm.Groups[1].Value.Contains("—");
			Check(ok, "input header: " + name + " has the 7-field // Input: block with an explicit Range");
		}
		Check(src.Contains("Research chart: SizingMode = FixedContracts, FixedContracts = 1."), "header: the research chart's 1-contract sizing is documented (section 6)");
		Check(!src.Contains("—"), "header: no dash placeholders");

		// Entry cut-off and entries (B3).
		Check(code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1); }") && !code.Contains("gxPastFlatCutoff(-1,"), "entry cut-off: exactly entryOpen() = !gxPastFlatCutoff(-1) (B3)");
		Check(code.Contains("if (d.EntrySide > 0) (entryOpen() ? m_le : null)?.Send(q);") && code.Contains("else (entryOpen() ? m_se : null)?.Send(q);") && !Regex.IsMatch(code, @"(?<![\w.?])m_(le|se)\.Send\("), "entries: VW08LE / VW08SE only through entryOpen() with the sized q");
		Check(code.Contains("if (posSide > 0) m_lx.Send(qty); else m_sx.Send(qty);") && Count(code, "m_lx.Send(") == 1 && Count(code, "m_sx.Send(") == 1, "exits: one host exit path, VW08LX / VW08SX with the open quantity");
		Check(code.Contains("if (d.ExitSide != 0) sendExit(d.ExitSide, Math.Abs(pos),") && code.IndexOf("if (d.ExitSide != 0) sendExit(", StringComparison.Ordinal) < code.IndexOf("if (d.EntrySide > 0) (entryOpen() ? m_le : null)?.Send(q);", StringComparison.Ordinal),
			"reversal: the host exit and the opposite entry are sent on the same closed bar, exit first (B2)");

		// Sizing (NB1).
		Check(code.Contains("double stop = roundPx(EPriceRole.Stop, side > 0, entry - side * orderTick());") && code.Contains("return proposeSize(side, entry, stop, stop);") && Count(code, "proposeSize(") == 1, "sizing: proposeSize(side, entry, stop, stop) on the rounded 1-tick reference stop with the sizing-only reference stop (NB1)");
		Check(code.Contains("if (!_Vw08Rules.ApplySize(ref d, q))") && code.Contains("logSkip(\"size-0\""), "sizing: q < 1 drops the entry (size-0), keeps a reversal's exit");

		// CalcBar intra-bar order (section 4).
		string calc = Between(code, "protected override void CalcBar()", "private void newDay()");
		int cStatus = calc.IndexOf("if (Bars.Status != EBarState.Close) return;", StringComparison.Ordinal), cRoll = calc.IndexOf("if (m_day.Roll(day)) newDay();", StringComparison.Ordinal),
			cLatch = calc.IndexOf("if (rollResetOn(1)) m_day.MarkRoll();", StringComparison.Ordinal), cRth = calc.IndexOf("bool rth = IsRthValueBarEt(et);", StringComparison.Ordinal),
			cAdd = calc.IndexOf("if (rth) m_day.Vwap.Add(Bars.High[0], Bars.Low[0], Bars.Close[0], Bars.Volume[0]);", StringComparison.Ordinal), cPos = calc.IndexOf("positionChanged(pos);", StringComparison.Ordinal),
			cFlat = calc.IndexOf("bool flatDue = flatByDue(-1, out flatWhy);", StringComparison.Ordinal), cUnf = calc.IndexOf("if (m_day.Unfilled(posSide, out expected)) unfilled(posSide, expected);", StringComparison.Ordinal),
			cFl = calc.IndexOf("if (flatDue) { if (pos != 0) flatten(pos, flatWhy); return; }", StringComparison.Ordinal), cWin = calc.IndexOf("if (!rth) return;", StringComparison.Ordinal), cSig = calc.IndexOf("signalBar(et, pos);", StringComparison.Ordinal);
		Check(cStatus > 0 && cRoll > cStatus && cLatch > cRoll && cRth > cLatch && cAdd > cRth && cPos > cAdd && cFlat > cPos && cUnf > cFlat && cFl > cUnf && cWin > cFl && cSig > cWin,
			"CalcBar: closed bars only; day reset, roll latch, RTH VWAP, position tracking, flatByDue, unfilled, the host flat-by exit, the RTH window, then the signal (section 4 order)");
		int cAfter = cStatus + "if (Bars.Status != EBarState.Close) return;".Length;
		Check(Count(calc.Substring(cAfter, cUnf - cAfter), "return") == 0, "CalcBar: no early return between the closed-bar test and the unfilled check (the roll latch and unfilled run on every closed bar)");
		Check(!Regex.IsMatch(code, @"\bIsRth\(\)") && !code.Contains("IsRollWindow(") && !code.Contains("rollOn(1)") && Count(code, "rollResetOn(1)") == 1, "RTH by IsRthValueBarEt (never IsRth()); the roll gate from the rollResetOn(1) latch, not IsRollWindow (G2b, O4)");
		Check(code.Contains("private void flatten(int pos, string flatWhy)") && code.Contains("sendExit(Math.Sign(pos), Math.Abs(pos), \"flat-by: \" + flatWhy);"), "flat-by: the host exit with the flatByDue reason (section 5 Session flatten)");
		Check(code.Contains("string gate = _Vw08Rules.GateKey(m_day.RollBlocked, entryOpen());") && code.Contains("Vw08Decision d = _Vw08Rules.Decide(posSide, desired, gate);"), "signal: the pure Decide with the roll gate and the entry cut-off");
		Check(code.Contains("if (double.IsNaN(vw)) { logSkip(\"warmup\""), "signal: warmup skip while the VWAP is NaN");

		// Logging (section 9).
		Check(code.Contains("ID + \" CFG v(\"") && code.Contains("roll(\" + RollDetection") && code.Contains("disasterStopAtr(off)") && code.Contains("sizing(\" + SizingMode"), "log: VW-08 CFG with sizing, roll and DisasterStopAtr");
		Check(code.Contains("ID + \" SIGNAL side(\"") && code.Contains("\") time(\"") && code.Contains("\") close(\"") && code.Contains("\") vwap(\"") && code.Contains("\") action(\"") && code.Contains("logSignal(ID, d.Desired, c, c, ctx, taken);")
			&& code.Contains("if (changed) logChange(d, et, c, vw, q);"), "log: VW-08 SIGNAL side / time / close / vwap / action and logSignal on every side change, traded or skipped");
		Check(code.Contains("ID + \" EXIT side(\"") && code.Contains("\") reason(\"") && code.Contains("\") px(\"") && code.Contains("\") pnl(\""), "log: VW-08 EXIT reason / px / pnl");
		Check(code.Contains("ID + \" DAY day(\"") && code.Contains("\") reversals(\"") && code.Contains("\") pnl(\""), "log: VW-08 DAY day / reversals / pnl summary");
		foreach (string k in new[] { "\"warmup\"", "\"roll-window\"", "\"entry-cutoff\"", "\"size-0\"", "\"unfilled\"" }) Check(code.Contains(k), "log: skip reason " + k);
		Check(Regex.Matches(code, @"risk\$ n/a").Count >= 3, "log: skip details name risk$ n/a for the no-stop canary (N3)");
		Check(Regex.IsMatch(code, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(code, @"\.ToString\(\s*""[hH]{2}:mm") && !Regex.IsMatch(code, @"\$"""), "log: TimeSpan formats escape the colon with the invariant culture; no interpolated strings (C# 7.3)");
		Check(!Regex.IsMatch(Between(code, "protected override void CalcBar()", "private void newDay()"), @"ETraceLevel\.Journal"), "log: CalcBar itself writes no Journal line (journals live in on-change helpers)");
		Check(!code.Contains("File.") && !code.Contains("Console."), "log: through the base trace (per-line File.AppendAllText), no own file or console writes");

		// C# 7.3: no newer syntax.
		Check(!Regex.IsMatch(code, @"\bswitch\s*\{|\binit;|\brecord\s|\?\?=|\bis not\b|\busing var\b|\bnew\(\)") && !Regex.IsMatch(code, @"=>\s*\w+\s+switch"), "C# 7.3: no switch expressions, records, init, ??=, 'is not', using var or target-typed new");
	}
}
