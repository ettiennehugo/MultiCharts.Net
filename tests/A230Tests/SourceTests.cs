using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring the off-MC rules cannot run (the cost floor, StartCalc order, the intra-bar
// order, the Data2 reads, the m_sent guard, the entry path, the GX wiring and the input header). Paths are relative to tests/A230Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "A230.cs"));
		string code = Regex.Replace(src, @"//[^\n]*", "");

		int iIf = code.IndexOf("#if !A230_OFFMC", StringComparison.Ordinal), iRules = code.IndexOf("internal static class _A230Rules", StringComparison.Ordinal), iCls = code.IndexOf("public class _A2_30_RisingEntropy : _VolumeProfileFuturesBase", StringComparison.Ordinal);
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _A230Rules outside #if !A230_OFFMC, _A2_30_RisingEntropy inside it");
		Check(code.Contains("[IOGMode(IOGMode.Disabled)]") && code.Contains("protected override string PortfolioFamily { get { return \"A2\"; } }"), "IOG disabled; PortfolioFamily = A2");
		Check(src.Contains("// Rules version: specs/strategies/36-a2-30-rising-entropy-balance-break.md Rev 1.2") && code.Contains("private const string RulesVersion = \"spec36-rev1.2\";"), "header and CFG name spec 36 Rev 1.2");
		Check(!code.Contains("[Obsolete") && !code.Contains("Enum.Parse") && !code.Contains("GetMethod(") && !code.Contains("GetProperty(") && !Regex.IsMatch(code, @"\$\"""), "typed APIs only: no Obsolete members, no Enum.Parse or reflection by name, no interpolated strings");
		Check(!Regex.IsMatch(code, @"\bIsRth\(") && !code.Contains("sendExits") && !code.Contains("mustFlatten()") && !code.Contains("flatByEarlyCloseDue") && !Regex.IsMatch(code, @"\bFlatBy\s*="), "no IsRth(), no host sendExits / mustFlatten / flatByEarlyCloseDue / FlatBy");

		// Cost floor.
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }"), "cost floor: optionalCostFloor(1) resolved once per run (one call site)");
		Check(!code.Contains("requireCostFloor("), "cost floor: no requireCostFloor");
		Check(Between(code, "private void resetRun()", "private void resetTrade()").Contains("m_floorResolved = false;"), "cost floor: m_floorResolved reset in resetRun");
		string start = Between(code, "protected override void StartCalc()", "private void resetRun()");
		Check(start.Substring(start.IndexOf('{') + 1).TrimStart().StartsWith("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));", StringComparison.Ordinal), "StartCalc: sizerNeeds is the first statement");
		Check(start.Contains("m_slopes.Clear();") && Between(code, "private void resetRun()", "private void resetTrade()").Contains("m_ent.ClearAll();"), "StartCalc clears the per-slot slope history (m_slopes.Clear(); resetRun clears m_ent)");
		int iDaily = start.IndexOf("NeedsDaily = true; DailyConfig.dataStream = 3;", StringComparison.Ordinal), iBase = start.IndexOf("base.StartCalc();", StringComparison.Ordinal);
		Check(iDaily > 0 && iBase > iDaily && start.Contains("DailyConfig.atrLength = 14;"), "StartCalc: M-DAILY Data3 / atrLength 14 re-applied before base.StartCalc");
		Check(start.Contains("DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);"), "StartCalc: DVP journals Verbose");
		Check(Regex.IsMatch(start, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "StartCalc: resetRun then ensureFloor");

		string create = Between(code, "protected override void Create()", "protected override void StartCalc()");
		Check(create.Contains("NeedsDaily = true; DailyConfig.dataStream = 3; DailyConfig.atrLength = 14; DailyConfig.atrRestartOnRoll = false;"), "Create: M-DAILY from Data3, atrLength 14, atrRestartOnRoll false");
		Check(create.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;") && create.Contains("ProfileStats.enabled = true;"), "Create: roll table and ProfileStats");
		Check(create.Contains("EventConfig.enabled = true;") && create.Contains("EventConfig.blackoutTier = EEventTier.T1;") && create.Contains("EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10;"), "Create: event calendar enabled, tier-1 -2/+10");
		Check(create.Contains("GxOrderPrefix = \"A230\"; createGxOrders();") && create.Contains("\"A230LE\"") && create.Contains("\"A230SE\"") && create.Contains("Contracts.UserSpecified"), "Create: GX orders and A230LE / A230SE market entries, Contracts.UserSpecified");
		Check(!Regex.IsMatch(code, @"OrderCreator\.(Stop|Limit)\("), "the host creates no exit orders");

		Check(code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "entryOpen() exactly as specified");
		Check(code.Contains("(entryOpen() ? m_le : null)?.Send(q)") && code.Contains("(entryOpen() ? m_se : null)?.Send(q)"), "entries sent through (entryOpen() ? m_x : null)?.Send(");
		Check(code.Contains("proposeSize(side, entry, structural, widened)"), "proposeSize(side, entry, structuralStop, widenedStop) on the entry path");

		string calc = Between(code, "protected override void CalcBar()", "private void newDay(");
		int smp = calc.IndexOf("sample(day, et)", StringComparison.Ordinal), back = calc.IndexOf("backInside(", StringComparison.Ordinal), clr = calc.IndexOf("if (pos == 0 && GxInvalidate) GxInvalidate = false;", StringComparison.Ordinal),
			news = calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), ex = calc.IndexOf("exitBar();", StringComparison.Ordinal), drop = calc.IndexOf("dropUnfilled();", StringComparison.Ordinal),
			guard = calc.IndexOf("if (!IsExist(2)) { logMissingData(\"Data2\"); return; }", StringComparison.Ordinal), fresh = calc.IndexOf("bool fresh = newSignalBar();", StringComparison.Ordinal), sig = calc.IndexOf("signalBar(day, rthEnd)", StringComparison.Ordinal);
		Check(smp >= 0 && smp < back && back < clr && clr < news && news < ex && ex < drop && drop < guard && guard < fresh && fresh < sig, "intra-bar order: sample, back-inside, clear when flat, news minutes, exitBar, unfilled disarm, Data2 guard, new 5-minute bar, setup");
		Check(code.Contains("if (IsNoRthDay(day)) m_hi = m_lo = double.NaN; else remember();"), "no-RTH keying kept");
		Check(code.Contains("HtfClosedBar(2,"), "Data2 read through HtfClosedBar(2,");
		Check(Between(code, "private void backInside(", "private void dropUnfilled()").Contains("GxInvalidate = true;"), "back-inside 5-minute close sets GxInvalidate");
		Check(code.Contains("if (GxArmed) { exitDisarm(); logSkip(\"unfilled\""), "unfilled market entry disarms GX");
		Check(code.Contains("IsRollWindow(day) || rollOn(1)"), "roll gate");

		string sg = Between(code, "private void signalBar(", "private void configureGx(");
		int iPos = sg.IndexOf("\"position-open\"", StringComparison.Ordinal), iUsed = sg.IndexOf("\"attempt-used\"", StringComparison.Ordinal), iRoll = sg.IndexOf("\"roll-window\"", StringComparison.Ordinal),
			iEv = sg.IndexOf("\"event-blackout\"", StringComparison.Ordinal), iNews = sg.IndexOf("\"news\"", StringComparison.Ordinal), iCut = sg.IndexOf("\"entry-cutoff\"", StringComparison.Ordinal),
			iSide = sg.IndexOf("\"side-off\"", StringComparison.Ordinal), iWarm = sg.IndexOf("\"warmup\"", StringComparison.Ordinal), iPlan = sg.IndexOf("exitPlan(", StringComparison.Ordinal), iSend = sg.IndexOf("?.Send(q)", StringComparison.Ordinal);
		Check(iPos >= 0 && iPos < iUsed && iUsed < iRoll && iRoll < iEv && iEv < iNews && iNews < iCut && iCut < iSide && iSide < iWarm && iWarm < iPlan && iPlan < iSend, "signal gates in order: position-open, attempt-used, roll-window, event-blackout, news, entry-cutoff, side-off, warmup, exitPlan, send");
		Check(!sg.Substring(iEv, iCut + 20 - iEv).Contains("m_st.Spend()") && sg.Substring(iSide - 30, 30).Contains("m_st.Spend()"), "event-blackout / news / entry-cutoff skips do not spend the attempt; side-off does");
		Check(sg.Contains("if (side2 == 2)") == false && code.Contains("OutUp == 2"), "signal only when the count reaches exactly 2");

		string gx = Between(code, "private void configureGx(", "private ExitMarket market(");
		Check(gx.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && gx.Contains("ETargetMode.ScaleOutThenRunner") && gx.Contains("GxConfig.T1Unit = ETriggerUnit.Points;") && gx.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;")
			&& gx.Contains("GxConfig.T1ScalePct = _A230Rules.T1Scale;") && gx.Contains("GxConfig.BreakEven = EBreakEven.Off;") && gx.Contains("GxConfig.TrailMode = ETrailMode.None;")
			&& gx.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && gx.Contains("GxConfig.FlatByHHMM = -1;") && gx.Contains("GxConfig.MaxHoldDays = 0;") && gx.Contains("GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;")
			&& gx.Contains("GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;") && gx.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;"), "GX configuration as spec 36 section 5");

		Check(code.Contains("ID + \" CFG") && code.Contains("ID + \" BALANCE") && code.Contains("ID + \" ALERT") && code.Contains("ID + \" EXIT"), "CFG, BALANCE, ALERT and EXIT lines");
		Check(code.Contains("floorTicks(") && code.Contains("roll(") && code.Contains("BalanceAtrMult(") && code.Contains("side("), "CFG includes floorTicks, roll, BalanceAtrMult, Side");
		foreach (string key in new[] { "warmup", "not-balance", "not-inside-1030", "balance-crosses-roll", "stop-beyond-entry", "target-passed", "no-target", "roll-window", "news", "event-blackout", "side-off", "size-0", "attempt-used", "position-open", "unfilled", "entry-cutoff" })
			Check(code.Contains("\"" + key + "\""), "skip key " + key);
		Check(Regex.IsMatch(code, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)"), "hh:mm escaped");

		foreach (string inp in new[] { "Side", "BalanceAtrMult", "AlertWindowMinutes", "StopInsideFracLong / StopInsideFracShort", "StopCapAtrLong / StopCapAtrShort", "T1RangeFracLong / T1RangeFracShort", "TargetRangeLong / TargetRangeShort", "NewsExitMinutes", "NoEntryMinutesBeforeFlat", "SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream" })
		{
			Match hm = Regex.Match(src, @"// Input: " + Regex.Escape(inp) + @"\r?\n");
			int hi = hm.Success ? hm.Index : -1;
			string blk = hi < 0 ? "" : src.Substring(hi, Math.Min(1600, src.Length - hi));
			Match nx = Regex.Match(blk, @"\n//\r?\n"); if (nx.Success) blk = blk.Substring(0, nx.Index);
			Check(hi >= 0 && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"),
				"header section 17 documents " + inp + " with all seven fields and an explicit Range");
		}
		Check(src.Contains("// Chart: Data1 = 1-minute. Data2 = 5-minute. Data3 = 1-day (daily ATR14 and ADV20, AdvDataStream).") && !src.Contains("// Further series: Not applicable"), "header section 8 Data lines");
	}
}
