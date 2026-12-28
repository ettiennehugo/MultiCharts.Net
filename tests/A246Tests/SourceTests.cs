using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring the off-MC rules cannot run (the cost floor, StartCalc order, the input header,
// typed APIs, the intra-bar order, the gap sample, the runner wiring, the entry path and the GX wiring). Paths are relative to tests/A246Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "A246.cs"));
		string code = Regex.Replace(src, @"//[^\n]*", "");

		// File layout: the pure rules outside #if !A246_OFFMC, the strategy class inside it; class and file name kept (section 14 item 9).
		int iIf = code.IndexOf("#if !A246_OFFMC", StringComparison.Ordinal), iRules = code.IndexOf("internal static class _A246Rules", StringComparison.Ordinal), iDay = code.IndexOf("internal sealed class _A246Day", StringComparison.Ordinal),
			iRun = code.IndexOf("internal sealed class _A246Runner", StringComparison.Ordinal), iBuf = code.IndexOf("internal sealed class _A246Bars5", StringComparison.Ordinal), iCls = code.IndexOf("public class _A2_46_VolumeGapCommitment : _VolumeProfileFuturesBase", StringComparison.Ordinal);
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iDay > 0 && iDay < iIf && iRun > 0 && iRun < iIf && iBuf > 0 && iBuf < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: the pure classes outside #if !A246_OFFMC, _A2_46_VolumeGapCommitment inside it");
		Check(src.Contains("// Rules version: specs/strategies/25-a2-46-volume-gap-commitment.md Rev 1.2") && code.Contains("private const string RulesVersion = \"spec25-rev1.2\";"), "header and CFG name spec 25 Rev 1.2");
		Check(!src.Contains("rewritten 2026-11-15") && !src.Contains("ASSUMPTION") && !src.Contains("coding-plan decision 10"), "header: no stale port lines");
		Check(code.Contains("public _A2_46_VolumeGapCommitment(object _ctx) : base(_ctx)") && code.Contains("[IOGMode(IOGMode.Disabled)]"), "class kept, IOG disabled");
		Check(code.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "M-PORT: PortfolioFamily = PS (section 14 item 8)");

		// Cost floor: one call site, resolved once per run in StartCalc after the run reset -> one startup Warning on a no-cost row.
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }"), "cost floor: optionalCostFloor(1) resolved once per run (one call site)");
		Check(!code.Contains("requireCostFloor(") && !code.Contains("costFloorTicks("), "cost floor: no hard requireCostFloor / costFloorTicks for a missing cost row");
		Check(Between(code, "private void resetRun()", "private void resetTrade()").Contains("m_floorResolved = false;"), "cost floor: m_floorResolved reset in resetRun");
		Check(code.Contains("double widened = _A246Rules.Widen(side, entry, structural, m_floorTicks * tick);"), "cost floor: the widening uses the stored m_floorTicks (not optionalCostFloor per widen)");

		// StartCalc order.
		string start = Between(code, "protected override void StartCalc()", "private void resetRun()");
		int sSizer = start.IndexOf("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));", StringComparison.Ordinal), sWin = start.IndexOf("_A246Rules.WindowProblem(WindowStartHHMM, WindowEndHHMM)", StringComparison.Ordinal);
		int sOwn = start.IndexOf("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;", StringComparison.Ordinal), sHtf = start.IndexOf("HtfStreams = new[] { 2 };", StringComparison.Ordinal), sBase = start.IndexOf("base.StartCalc();", StringComparison.Ordinal);
		int sReset = start.IndexOf("resetRun();", StringComparison.Ordinal), sFloor = start.IndexOf("ensureFloor();", StringComparison.Ordinal), sBad = start.IndexOf("_A246Rules.InputProblems(", StringComparison.Ordinal);
		Check(sSizer >= 0 && sSizer < 80 && sWin > sSizer && sHtf > sWin && sOwn > sHtf && sBase > sOwn && sReset > sBase && sFloor > sReset && sBad > sFloor,
			"StartCalc: sizerNeeds first, window ArgumentException, HtfStreams Data2, DevelopingSource / OwnProfileWindow re-applied before base.StartCalc, then resetRun, ensureFloor, input checks");
		Check(start.Contains("throw new ArgumentException(\"_A2_46_VolumeGapCommitment: \" + window);"), "StartCalc: an invalid WindowStartHHMM / WindowEndHHMM throws ArgumentException (section 8.1)");
		Check(Between(code, "protected override void Create()", "protected override void StartCalc()").Contains("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;"), "Create: DevelopingSource Own, OwnProfileWindow Rth");
		Check(!code.Contains("NeedsDaily") && !code.Contains("DailyConfig.dataStream") && !code.Contains("PriceActionConfig") && !code.Contains("requireRing("), "engines: M-DAILY, PriceAction and the Data1 ring are not used (section 3)");

		// Typed MultiCharts APIs only (owner hard rule): no enum or member by name.
		Check(!Regex.IsMatch(code, @"Enum\.(Parse|TryParse)\b") && !Regex.IsMatch(code, @"\.Get(Property|Method|Field)\(") && !code.Contains("System.Reflection"), "typed APIs: no Enum.Parse and no reflection by member name");
		Check(!code.Contains("[Obsolete") && !Regex.IsMatch(code, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bhonorExit\(|\bsandboxBook\(|\bRestingEntry\b|\bMaxHoldSessions\b"), "clean API: no Obsolete members, no port Gate / ExitMode / hostGate / entryCutoff / resting book / MaxHoldSessions");

		// Header section 17: one block per input with the seven fields; every Range has explicit values.
		string[] inputs = { "Side", "CompositeSessions", "CommitDepthLong / CommitDepthShort", "GapFloorFracLong / GapFloorFracShort", "GapMinAtrLong / GapMinAtrShort", "StopAtrLong / StopAtrShort",
			"TargetOffsetTicksLong / TargetOffsetTicksShort", "T1ScalePct", "WindowStartHHMM", "WindowEndHHMM", "NewsExitMinutes", "NoEntryMinutesBeforeFlat", "SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream" };
		foreach (string inp in inputs)
		{
			Match hm = Regex.Match(src, @"// Input: " + Regex.Escape(inp) + @"\r?\n");
			string blk = hm.Success ? src.Substring(hm.Index, Math.Min(2400, src.Length - hm.Index)) : "";
			int next = blk.IndexOf("// Input:", 10, StringComparison.Ordinal); if (next > 0) blk = blk.Substring(0, next);
			int end = blk.IndexOf("//\n", StringComparison.Ordinal); if (end > 0) blk = blk.Substring(0, end);
			bool all = true;
			foreach (string f in new[] { "// Purpose: ", "// Default: ", "// Units: ", "// Range: ", "// Effect: ", "// Interactions: ", "// Fixed or research-tuned: " }) all &= blk.Contains(f);
			Match rg = Regex.Match(blk, @"// Range: ([^\n]*)");
			Check(hm.Success && all && rg.Success && rg.Groups[1].Value.Trim().Length > 3 && !rg.Groups[1].Value.Contains("\u2014") && Regex.IsMatch(rg.Groups[1].Value, @"\d|Both"), "header section 17: " + inp + " has Purpose, Default, Units, Range (explicit values), Effect, Interactions, Fixed or research-tuned");
		}
		foreach (Match im in Regex.Matches(code, @"\[Input\] public \w+ (\w+) \{ get; set; \}"))
			Check(src.Contains("// Input: " + im.Groups[1].Value) || Regex.IsMatch(src, @"// Input: [^\n]*\b" + im.Groups[1].Value + @"\b"), "header section 17 documents the input " + im.Groups[1].Value);
		Check(Regex.Matches(code, @"\[Input\] public ").Count == 23, "inputs: 23 native [Input]s (Side, CompositeSessions, 5 Long / Short pairs, T1ScalePct, window x2, NewsExitMinutes, NoEntryMinutesBeforeFlat, 6 sizer)");
		Check(code.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && code.Contains("[Input] public ESide Side { get; set; }") && !code.Contains("ETradeSide") && !code.Contains("sideAllows("), "Side: nested typed enum ESide, default Both");
		Check(src.Contains("Fractions") || src.Contains("0 to 1 with 1 = 100%"), "header: fraction inputs are 0..1 (1 = 100%)");
		Check(!Regex.IsMatch(code, @"(Pct|Frac|Depth)\w*\s*/\s*100\b") && !Regex.IsMatch(code, @"(Pct|Frac|Depth)\w*\s*\*\s*0\.01\b"), "percent inputs: no /100 formulas on fraction inputs");

		// Intra-bar order (section 4; B2, I3): touch, runner back-in-gap behind its own IsExist(2), GxMinutesToNews, exitBar, Data2 guard, feed, new 5m flag, sample, signal.
		string calc = Between(code, "protected override void CalcBar()", "private void dropUnfilled()");
		string[] order = { "if (m_st.Roll(day)) newDay();", "if (pos != 0 && !m_inTrade) onFill(pos);", "runnerTouch();", "if (IsExist(2)) runnerBackInGap();", "else if (GxInvalidate) GxInvalidate = false;", "GxMinutesToNews = minutesToNews();",
			"exitBar();", "if (pos != 0) { afterExitBar(); return; }", "if (m_inTrade) onFlat();", "dropUnfilled();", "if (m_invalid) return;", "if (!IsExist(2)) { logMissingData(\"Data2\"); return; }", "feed5();", "bool new5 = newSignalBar();", "if (!m_st.Sampled) sample(day);", "if (new5) signalBar(day);" };
		int prev = -1; bool inOrder = true;
		foreach (string o in order) { int at = calc.IndexOf(o, prev + 1, StringComparison.Ordinal); if (at <= prev) { inOrder = false; Console.WriteLine("  order break at: " + o); } prev = Math.Max(prev, at); }
		Check(inOrder, "CalcBar order: touch -> runner back-in-gap (own IsExist(2)) -> GxMinutesToNews -> exitBar -> flat path -> Data2 guard -> feed -> new 5m bar -> sample (flat only) -> signal");
		Check(!calc.Contains("HtfClosedBar(") && Count(calc, "exitBar();") == 1 && !calc.Contains("IsRth()"), "CalcBar: no HtfClosedBar before the guard, exitBar once, no IsRth()");
		string runBody = Between(code, "private void runnerBackInGap()", "private void onFill(int pos)");
		Check(runBody.Contains("feed5();") && runBody.Contains("if (t5 == m_runLast5) return;") && runBody.Contains("GxInvalidate = true;") && runBody.Contains("RUNNER-BACK-IN-GAP") && runBody.Contains("m_run.BackInGap(c5, t5, Bars.Time[0])"),
			"runner: its own new-5m test (m_runLast5), the R3 back-in-gap test against the Data1 bar time, GxInvalidate and the RUNNER-BACK-IN-GAP line");
		Check(Between(code, "private void runnerTouch()", "private void runnerBackInGap()").Contains("m_run.Touch(Bars.High[0], Bars.Low[0], Bars.Time[0])"), "runner: the far-peak touch on every closed Data1 bar (High / Low)");
		Check(Between(code, "private void onFill(int pos)", "private void track()").Contains("m_run.Activate();"), "runner: active from the fill bar (inclusive)");
		Check(Between(code, "private void onFlat()", "private double lastExitPrice()").Contains("m_run.Clear();") && Between(code, "private void dropUnfilled()", "private void newDay()").Contains("m_run.Clear();"), "runner: cleared when flat and on an unfilled entry");
		string nd = Between(code, "private void newDay()", "private void feed5()");
		Check(!nd.Contains("Composite(") && !nd.Contains("Atr30") && !nd.Contains("m_run.Freeze") && nd.Contains("if (!m_inTrade) m_run.Clear();"), "day reset (B4): reads no composite / ATR30 and never touches an open runner's frozen levels");

		// Gap sample (section 4 steps 1-2).
		string smp = Between(code, "private void sample(DateTime day)", "private void compositeRows(");
		Check(smp.Contains("if (!IsRthValueBarEt(et)) return;") && smp.Contains("et.TimeOfDay > _A246Rules.Clock(WindowEndHHMM)") && smp.IndexOf("IsRthValueBarEt", StringComparison.Ordinal) < smp.IndexOf("migrationProfiles(", StringComparison.Ordinal),
			"sample: the first closed RTH value bar (ET close after 09:30) while flat; after the window the day is skipped");
		Check(smp.Contains("completed = migrationProfiles(1, CompositeSessions).Count;") && smp.Contains("if (completed >= CompositeSessions) { try { comp = Composite(1, CompositeSessions); }") && smp.Contains("_A246Rules.CompositeSkip(completed, CompositeSessions, comp != null, crosses)"),
			"sample: Composite(1, CompositeSessions) only after CompositeSessions completed profiles; crossesRoll skip");
		Check(smp.Contains("GapMinAtrLong, GapFloorFracLong, out qL") && smp.Contains("GapMinAtrShort, GapFloorFracShort, out qS") && smp.Contains("m_bars5.Atr30()") && smp.Contains("comp.hvns[i].peakVol"), "sample: per-side gaps (I1) from the composite HVNs (peak, peakVol) and ATR30 at the sampling bar");
		string rows = Between(code, "private void compositeRows(", "private bool rollDay(");
		Check(rows.Contains("_VpHistogram.denseRowsFromLevels(comp.levels, tickSize(), out traded)") && rows.Contains("if (rows.Count == 0) rows = _VpHistogram.rowsFromLevels(comp.levels);") && rows.Contains("_VpHistogram.smooth(vols, DEFAULT_SMOOTH_TICKS)"),
			"row test rows: the shared dense rows, sparse fallback (R4) and 3-tick smoothing of node detection (B3)");

		// Entry path (section 4 steps 5-7, section 5).
		string sig = Between(code, "private void signalBar(DateTime day)", "private void marketEntry(");
		Check(sig.Contains("if (!IsRthValueBarEt(et5full) || !_A246Rules.InWindow(et5, WindowStartHHMM, WindowEndHHMM)) return;"), "signal: RTH value 5-minute bar in [WindowStartHHMM, WindowEndHHMM] ET");
		int gUsed = sig.IndexOf("if (m_st.Used) { logSkip(\"attempt-used\"", StringComparison.Ordinal), gSpend = sig.IndexOf("m_st.Spend();", StringComparison.Ordinal), gStop = sig.IndexOf("logSkip(\"stop-beyond-entry\"", StringComparison.Ordinal),
			gTgt = sig.IndexOf("logSkip(\"no-target\"", StringComparison.Ordinal), gSide = sig.IndexOf("logSkip(\"side-off\"", StringComparison.Ordinal), gGate = sig.IndexOf("string gk = gateKey(day);", StringComparison.Ordinal), gEntry = sig.IndexOf("marketEntry(side, g, entry, structural, widened, t1, ctx);", StringComparison.Ordinal);
		Check(gUsed > 0 && gSpend > gUsed && gStop > gSpend && gTgt > gStop && gSide > gTgt && gGate > gSide && gEntry > gGate, "signal: attempt-used, then the attempt is spent before stop-beyond-entry / no-target / side-off / gate skips and the entry (section 4 step 7)");
		Check(sig.Contains("entry = m_c5;") && sig.Contains("_A246Rules.CommitsLong(m_c5, m_prev5, m_st.GapLong, CommitDepthLong)") && sig.Contains("_A246Rules.CommitsShort(m_c5, m_prev5, m_st.GapShort, CommitDepthShort)"), "signal: planned entry = the committing 5-minute close; each side tests its own gap");
		string me = Between(code, "private void marketEntry(", "private void configureGx(");
		int mProp = me.IndexOf("proposeSize(side, entry, structural, widened)", StringComparison.Ordinal), mOpen = me.IndexOf("!entryOpen()", StringComparison.Ordinal), mPlan = me.IndexOf("exitPlan(side > 0, entry, structural, q, mkt, name)", StringComparison.Ordinal),
			mSend = me.IndexOf("(entryOpen() ? m_le : null)?.Send(q);", StringComparison.Ordinal), mFreeze = me.IndexOf("m_run.Freeze(side, g);", StringComparison.Ordinal);
		Check(mProp > 0 && mOpen > mProp && mPlan > mOpen && mSend > mPlan && mFreeze > mSend && Count(me, "exitDisarm();") >= 2 && me.Contains("logSkip(\"size-0\"") == false && me.Contains("sizeZero(side, entry, widened)"),
			"entry: sizer, entryOpen, exitPlan, Send in the same CalcBar, then the runner levels freeze; an entry not sent drops the GX arm");
		foreach (string gate in new[] { "if (rollDay(day)) return \"roll-window\";", "if (EventBlackout) return \"event-blackout\";", "if (newsWindow()) return \"news\";", "if (!entryOpen()) return \"entry-cutoff\";" })
			Check(code.Contains(gate), "gate: " + gate);
		Check(code.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }"), "roll gate: IsRollWindow(day) || rollOn(1)");
		Check(code.Contains("risk$/ct(") && code.Contains("(see the SIZE line for the binding cap)"), "size-0 skip names risk$ per contract and the binding cap");
		Check(!Regex.IsMatch(code, @"(?<![\w.?])m_(le|se)\.Send\("), "entries are sent only through entryOpen()");

		// GX (section 5).
		string gx = Between(code, "private void configureGx(", "private ExitMarket market(");
		foreach (string line in new[] { "GxConfig.InitialStop = EInitialStop.EntryProvided;", "GxConfig.TargetMode = ETargetMode.ScaleOutThenRunner;", "GxConfig.T1Unit = ETriggerUnit.Points; GxConfig.T1Value = Math.Abs(t1 - entry);", "GxConfig.T1ScalePct = T1ScalePct;",
			"GxConfig.FinalTargetUnit = ETriggerUnit.Points; GxConfig.FinalTargetValue = 0;", "GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;", "GxConfig.BreakEven = EBreakEven.Off;", "GxConfig.TrailMode = ETrailMode.None;",
			"GxConfig.SessionExit = ESessionExit.HoldOvernight;", "GxConfig.FlatByHHMM = -1;", "GxConfig.MaxHoldDays = _A246Rules.MaxHoldDays;", "GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;", "GxConfig.NewsExitMinutes = NewsExitMinutes;" })
			Check(gx.Contains(line), "GX: " + line);
		Check(code.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);") && code.Contains("GxOrderPrefix = \"A246\"; createGxOrders();"), "GX: Data1 bar minutes, prefix A246");
		Check(Regex.IsMatch(src, @"^// Exit orders:[^\n]*MaxHoldDays is 1\.[^\n]*MaxHoldDays 1 closes it at the next trading session's flat-by cutoff \(session end minus 5 minutes, early-close aware; an evening entry belongs to the next trading date\)[^\n]*\(owner decision 2026-11-22: keep holding overnight\)", RegexOptions.Multiline),
			"header: the overnight hold (MaxHoldDays 1, owner 2026-11-22) on the // Exit orders: line (HoldChecks)");
		Check(src.Contains("// Chart: Data1 = 1-minute. Data2 = 5-minute. Data3 = 1-day (AdvDataStream).") && !code.Contains("Data4"), "chart: Data2 = 5-minute, Data3 = 1-day for ADV, no Data4 (section 2)");
		Check(code.Contains("EventConfig.enabled = true;") && code.Contains("EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"), "M-EVENT: tier-1 -2/+10 blackout, no flatten");

		// Logging (section 9).
		foreach (string key in new[] { "warmup", "no-composite", "composite-crosses-roll", "no-gap", "no-target", "stop-beyond-entry", "roll-window", "news", "event-blackout", "side-off", "size-0", "attempt-used", "entry-cutoff" })
			Check(code.Contains("\"" + key + "\""), "skip key: " + key);
		Check(code.Contains("ID + \" CFG v(\"") && code.Contains("ID + \" GAP side(\"") && code.Contains("ID + \" SIGNAL side(\"") && code.Contains("ID + \" EXIT side(\"") && code.Contains("ID + \" RUNNER-BACK-IN-GAP side(\"") && code.Contains("logSignal(ID, side,"),
			"logging: CFG, GAP, SIGNAL, EXIT, RUNNER-BACK-IN-GAP and logSignal");
		Check(!Regex.IsMatch(code, @"\.ToString\(\s*""[hH]{2}:mm") && code.Contains("t.ToString(@\"hh\\:mm\", CultureInfo.InvariantCulture)") && !Regex.IsMatch(code, @"\$"""), "time formatting: escaped colon, invariant culture, no interpolated strings");
		Check(!code.Contains("Math.Min(q") && !code.Contains("MaxContracts") && !Regex.IsMatch(code, @"q\s*=\s*Math\.Min"), "sizing: no arbitrary position-size cap (shared three-cap sizer only)");
	}
}
