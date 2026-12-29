using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring (spec 53 sections 8, 9, 12). Paths are relative to tests/Dv07Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Dv07.cs"));
		string code = Regex.Replace(src, @"//[^\n]*", "");
		int iIf = code.IndexOf("#if !DV07_OFFMC", StringComparison.Ordinal), iRules = code.IndexOf("internal static class _Dv07Rules", StringComparison.Ordinal), iBk = code.IndexOf("internal sealed class _Dv07Book", StringComparison.Ordinal), iCls = code.IndexOf("public class _DV_07_RotationDoubleDistribution", StringComparison.Ordinal);
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iBk > 0 && iBk < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _Dv07Rules / _Dv07Book outside #if !DV07_OFFMC, the strategy inside it");
		Check(code.Contains("[IOGMode(IOGMode.Disabled)]") && code.Contains("protected override string PortfolioFamily { get { return \"DV\"; } }"), "IOG disabled; PortfolioFamily = DV");
		Check(!Regex.IsMatch(code, @"\bGate\b|ExitMode|entryGateNeeds|hostGate|entryCutoff|honorExit|sandboxBook|RestingEntry|m_resting|m_restPx|m_restBuy|\bsized\(|\bwiden\(|rollSkip"), "port's Gate / ExitMode / gate host / sandboxBook / m_resting / sized / widen / rollSkip dropped");
		Check(!code.Contains("IsRth()") && code.Contains("IsRthValueBarEt(et)") && !code.Contains("[Obsolete") && !code.Contains("$\"") && !code.Contains("HoldOvernight"), "RTH by ET close time (no IsRth()); no Obsolete members; no string interpolation; no hold branch");
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && !code.Contains("requireCostFloor("), "cost floor resolved once per run through optionalCostFloor(1) (no cost row: one startup Warning, stop unchanged)");
		Check(Between(code, "private void resetRun()", "private void resetTrade()").Contains("m_floorResolved = false;") && Regex.IsMatch(code, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "m_floorResolved reset in resetRun; the floor resolved at startup");
		string start = Between(code, "protected override void StartCalc()", "private void resetRun()");
		int sz = start.IndexOf("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));", StringComparison.Ordinal), daily = start.IndexOf("NeedsDaily = true; DailyConfig.dataStream = 2; DailyConfig.atrLength = 20; DailyConfig.atrRestartOnRoll = false;", StringComparison.Ordinal), own = start.IndexOf("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;", StringComparison.Ordinal), bs = start.IndexOf("base.StartCalc();", StringComparison.Ordinal);
		Check(sz == start.IndexOf("sizerNeeds", StringComparison.Ordinal) && sz >= 0 && daily > sz && own > sz && bs > daily && bs > own, "StartCalc: sizerNeeds first; M-DAILY Data2 ATR20d and Own RTH profiles re-applied before base.StartCalc");
		Check(start.Contains("trace(ETraceLevel.Error, ID + \" Error: invalid inputs: \"") && start.Contains("throw new ArgumentException(\"_DV_07_RotationDoubleDistribution: invalid inputs: \"") && start.Contains("Enum.IsDefined(typeof(EDv07Balance), BalanceMode)"), "invalid inputs log an Error and throw ArgumentException");
		string create = Between(code, "protected override void Create()", "protected override void StartCalc()");
		Check(create.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;") && create.Contains("DailyConfig.dataStream = 2;") && create.Contains("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;")
			&& create.Contains("EventConfig.enabled = true;") && create.Contains("GxOrderPrefix = \"DV07\"; createGxOrders();") && Count(create, "OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, ") == 2, "Create: roll Table, M-DAILY Data2, Own RTH, event calendar, GX orders, two Contracts.UserSpecified limits");
		Check(start.Contains("if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;"), "non-futures symbol: RollDetection Off");
		string cb = Between(code, "protected override void CalcBar()", "private void syncBook()");
		int iStatus = cb.IndexOf("if (Bars.Status != EBarState.Close) return;", StringComparison.Ordinal), iRoll = cb.IndexOf("rollResetOn(1)", StringComparison.Ordinal), iRet = cb.IndexOf("return", iStatus + 45, StringComparison.Ordinal);
		Check(iStatus >= 0 && iRoll > iStatus && (iRet < 0 || iRoll < iRet), "rollResetOn(1) on every closed Data1 bar before any early return");
		int iStep = cb.IndexOf("m_bk.Step(b, sizeFor);", StringComparison.Ordinal), iExit = cb.IndexOf("exitBar();", StringComparison.Ordinal), iForm = cb.IndexOf("formLevels(b);", StringComparison.Ordinal), iSend = cb.IndexOf("sendEntry(b);", StringComparison.Ordinal);
		Check(iStep > 0 && iStep < iExit && iForm > iExit && iSend > iForm && cb.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal) < iExit, "intra-bar order: lifecycle, GxMinutesToNews, exitBar, levels, one send");
		Check(cb.Contains("if (!GxArmed)") && cb.Contains("m_bk.FillAndExit();") && cb.Contains("bool defer = pos == 0 && m_bk.WorkingReached(b);"), "same-bar fill and exit judged after exitBar (GX dropped its arm)");
		string send = Between(code, "private void sendEntry(_Dv07Bar b)", "private void configureGx(");
		Check(Count(code, ".Send(") == 2 && send.Contains("(entryOpen() ? m_le : null)?.Send(lower, m_q);") && send.Contains("(entryOpen() ? m_se : null)?.Send(upper, m_q);") && Count(code, "exitPlan(") == 1 && send.Contains("if (plan || m_q != m_restQty || !GxArmed)"),
			"entries only in sendEntry, through entryOpen(), exitPlan only on a plan / q change / GX not armed");
		Check(code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }") && code.Contains("proposeSize(side, entry, m_bk.StructOf(side), m_bk.WideOf(side))") && Count(code, "proposeSize(") == 1, "entryOpen() exactly; the 4-argument proposeSize only");
		Check(Between(code, "private void cancelEntry()", "private void sendEntry(").Contains("if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();"), "the one cancel helper disarms GX while flat");
		string gx = Between(code, "private void configureGx(", "private ExitMarket market_(");
		Check(gx.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && gx.Contains("GxConfig.FlatByHHMM = -1;") && gx.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && gx.Contains("GxConfig.FinalTargetValue = Math.Abs(plannedEntry - target);")
			&& gx.Contains("GxConfig.BreakEven = EBreakEven.Off;") && gx.Contains("GxConfig.TrailMode = ETrailMode.None;") && gx.Contains("GxConfig.MaxHoldDays = 0;") && gx.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;")
			&& code.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);"), "GX: FlatBy -1, SingleTarget at |level - waist|, no BE / trail / hold, news exit, Data1 bar minutes");
		Check(code.Contains("IsRollWindow(day) || rollOn(1)") && code.Contains("b.Blackout = EventBlackout; b.News = newsWindow();") && !code.Contains("logMissingData("), "roll gate, blackout and news on the bar; no Data2 guard (spec 53 section 12)");
		Check(code.Contains("t.ToString(@\"hh\\:mm\", CultureInfo.InvariantCulture)") && !Regex.IsMatch(code, @"ToString\(""[^""]*""\)"), "time printed with the escaped colon and InvariantCulture; no culture-dependent ToString(format)");
		string lv = Between(code, "private void formLevels(_Dv07Bar b)", "private int sizeFor(");
		Check(lv.Contains("OwnCompletedProfiles(n)") && lv.Contains("Composite(1, n)") && lv.Contains("ProfileMath.ToDense(") && lv.Contains("if (BalanceMode == EDv07Balance.VaOverlap)") && lv.Contains("Session.rthOpen"), "levels: composite count, Composite, dense rows, VaOverlap only when selected, the RTH open");
		Check(code.Contains("DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);"), "DVP journals at Verbose");

		// header section 17: every input has the 7 fields with explicit ranges
		string[] inputs = { "Side", "BalanceMode", "CompositeSessions", "ValleyFrac", "BalanceOverlap", "StopAtrFrac", "NewsExitMinutes", "NoEntryMinutesBeforeFlat", "SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream" };
		foreach (string n in inputs)
		{
			string blk = Between(src, "// Input: " + n + "\n", "// Fixed or research-tuned:");
			bool ok = blk.Length > 0;
			foreach (string f in new[] { "// Purpose: ", "// Default: ", "// Units: ", "// Range: ", "// Effect: ", "// Interactions: " }) ok &= blk.Contains(f);
			Check(ok && !blk.Contains("\u2014"), "header section 17: " + n + " has Purpose, Default, Units, Range, Effect, Interactions and Fixed or research-tuned (no dash ranges)");
		}
		Check(Regex.Matches(code, @"\[Input\]").Count == 14, "14 inputs (8 strategy + 6 sizer)");
		Check(src.Contains("// Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, ATR20d, AdvDataStream).") && code.Contains("private const string RulesVersion = \"spec53-rev1.2\";"), "header section 8 chart line; rules version spec 53 Rev 1.2");
	}
}
