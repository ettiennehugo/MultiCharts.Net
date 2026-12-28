using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring the off-MC rules cannot run. Paths are relative to tests/Sp07Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Sp07.cs"));
		string code = Regex.Replace(src, @"//[^\n]*", "");

		int iIf = code.IndexOf("#if !SP07_OFFMC", StringComparison.Ordinal), iRules = code.IndexOf("internal static class _Sp07Rules", StringComparison.Ordinal), iCls = code.IndexOf("public class _SP_07_FailedFailureRe : _VolumeProfileFuturesBase", StringComparison.Ordinal);
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: rules outside #if !SP07_OFFMC, strategy class inside");
		Check(code.Contains("[IOGMode(IOGMode.Disabled)]") && code.Contains("protected override string PortfolioFamily { get { return \"SP\"; } }"), "IOG disabled; PortfolioFamily = SP");
		Check(!Regex.IsMatch(code, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bsandboxBook\(|\bRestingEntry\b|\bhonorExit\(|\bsized\(|\blogMissingData\(|\bIsRth\("), "port paths dropped: Gate, ExitMode, hostGate, entryCutoff, sandboxBook, sized, Data2 guard, IsRth()");
		Check(!code.Contains("[Obsolete") && !code.Contains("Enum.Parse") && !code.Contains("GetMethod(") && !Regex.IsMatch(code, @"\$"""), "no Obsolete members, no Enum.Parse / reflection, no interpolated strings");
		Check(!code.Contains("NeedsDaily") && !code.Contains("DailyConfig"), "N3: NeedsDaily / DailyConfig not set");
		Check(code.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;") && code.Contains("if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;"), "roll table statement and non-futures Off line kept");
		Check(src.Contains("RollDetection = Table (the CME roll-date table"), "header Engine settings line kept");
		Check(src.Contains("// Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, AdvDataStream)."), "header chart layout: Data2 = 1-day");
		Check(code.Contains("EventConfig.enabled = true;") && code.Contains("EventConfig.blackoutTier = EEventTier.T1;"), "event calendar enabled in Create");

		// Inputs.
		Check(code.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && code.Contains("public enum ERebreakWindow { SameSession, TwoSessions }"), "nested ESide and ERebreakWindow");
		Check(code.Contains("Side = ESide.Both; RebreakWindow = ERebreakWindow.TwoSessions;") && code.Contains("NoEntryMinutesBeforeFlat = 25;"), "defaults: Side Both, RebreakWindow TwoSessions, cut-off 25");
		Check(code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "entryOpen() exact form");
		Check(code.Contains("(entryOpen() ? m_le : null)?.Send(m_trigger, q);") && code.Contains("(entryOpen() ? m_se : null)?.Send(m_trigger, q);"), "entries sent through entryOpen()");
		Check(code.Contains("\"SP07LE\", EOrderAction.Buy") && code.Contains("\"SP07SE\", EOrderAction.SellShort") && code.Contains("GxOrderPrefix = \"SP07\"; createGxOrders();"), "orders SP07LE / SP07SE and GX prefix");
		Check(code.Contains("proposeSize(side, trigger, structural, widened)") && code.Contains("proposeSize(side, m_trigger, m_structural, m_widened)"), "four-argument proposeSize at the arm and on pending bars");

		// Cost floor.
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && !code.Contains("requireCostFloor("), "cost floor resolved once through optionalCostFloor(1)");
		string reset = Between(code, "private void resetRun()", "private void resetTrade()");
		Check(reset.Contains("m_floorResolved = false;") && reset.Contains("m_book.Clear();"), "resetRun resets m_floorResolved and clears carried failures");
		string start = Between(code, "protected override void StartCalc()", "private void resetRun()");
		Check(start.Substring(start.IndexOf('{') + 1).TrimStart().StartsWith("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));", StringComparison.Ordinal), "StartCalc: sizerNeeds first");
		Check(start.Contains("throw new ArgumentException(") && start.Contains("_Sp07Rules.InputProblems("), "StartCalc: invalid inputs Error + throw");

		// Intra-bar order: roll reset first, day reset before exitBar, lifecycle after exitBar.
		string calc = Between(code, "protected override void CalcBar()", "private bool m_five");
		int iRoll = calc.IndexOf("rollResetOn(1)", StringComparison.Ordinal), iDay = calc.IndexOf("m_book.Roll(day)", StringComparison.Ordinal), iExit = calc.IndexOf("exitBar();", StringComparison.Ordinal), iLife = calc.IndexOf("pendingLifecycle(", StringComparison.Ordinal), iFive = calc.IndexOf("fiveMinuteBar(", StringComparison.Ordinal);
		Check(iRoll > 0 && iDay > iRoll && iExit > iDay && iLife > iExit && iFive > iLife, "intra-bar order: rollResetOn(1), day reset, exitBar, pending lifecycle, setup");
		Check(calc.Contains("GxMinutesToNews = minutesToNews();"), "GxMinutesToNews set before exitBar");
		string life = Between(code, "private void pendingLifecycle(", "private bool m_rthNow");
		Check(life.Contains("_Sp07Rules.SameBarFillExit(m_armed, GxArmed, StrategyInfo.MarketPosition)") && life.Contains("\"entry-expired\"") && life.Contains("\"hl-broken\"") && life.Contains("\"back-inside\"") && life.Contains("m_paused = true;"), "pending lifecycle: same-bar fill and exit, hl-broken, back-inside, entry-expired, pause");
		Check(code.Contains("if (q != m_restQty)") && !Regex.IsMatch(code, @"q != m_restQty \|\| !GxArmed"), "B2: re-exitPlan only when q changed");
		string cancel = Between(code, "private void cancelPending(", "private bool rollDay");
		Check(cancel.Contains("if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();") && cancel.Contains("clearPending();"), "G1: cancel paths disarm GX while flat");
		Check(code.Contains("IsRollWindow(day) || rollOn(1)"), "roll gate");
		Check(code.Contains("profileCrossesRoll(prior)"), "prior-crosses-roll via profileCrossesRoll");

		// GX configuration.
		foreach (string g in new[] { "GxConfig.InitialStop = EInitialStop.EntryProvided;", "GxConfig.TargetMode = ETargetMode.SingleTarget;", "GxConfig.FinalTargetUnit = ETriggerUnit.Points;", "GxConfig.BreakEven = EBreakEven.Off;", "GxConfig.TrailMode = ETrailMode.None;", "GxConfig.SessionExit = ESessionExit.FlatBy;", "GxConfig.FlatByHHMM = -1;", "GxConfig.MaxHoldDays = 0;", "GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;", "GxConfig.NewsExitMinutes = NewsExitMinutes;", "mkt.BarMinutes = barMinutes(1);" })
			Check(code.Contains(g), "GX: " + g);

		// Logging.
		Check(code.Contains("ID + \" CFG v(\"") && code.Contains("ID + \" FAIL side(\"") && code.Contains("ID + \" REBREAK side(\"") && code.Contains("ID + \" HL time(\"") && code.Contains("ID + \" EXIT reason(\""), "logging: CFG, FAIL, REBREAK, HL, EXIT");
		foreach (string r in new[] { "warmup", "prior-crosses-roll", "window-expired", "hl-broken", "back-inside", "trigger-passed", "stop-beyond-entry", "no-target", "roll-window", "news", "event-blackout", "side-off", "size-0", "attempt-used", "position-open", "entry-cutoff", "entry-expired" })
			Check(code.Contains("\"" + r + "\""), "skip reason " + r);
		Check(Regex.IsMatch(code, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)"), "time(): escaped colon, invariant");

		// Header section 17.
		foreach (string inp in new[] { "Side", "RebreakWindow", "DeltaMinTicksLong / DeltaMinTicksShort", "DeltaAtrLong / DeltaAtrShort", "TargetWidthLong / TargetWidthShort", "NewsExitMinutes", "NoEntryMinutesBeforeFlat", "SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream" })
		{
			Match hm = Regex.Match(src, @"// Input: " + Regex.Escape(inp) + @"\r?\n");
			int hi = hm.Success ? hm.Index : -1;
			string blk = hi < 0 ? "" : src.Substring(hi, Math.Min(2000, src.Length - hi));
			Match nx = Regex.Match(blk, @"\n//\r?\n"); if (nx.Success) blk = blk.Substring(0, nx.Index);
			Check(hi >= 0 && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"),
				"header section 17: " + inp + " has all seven fields and an explicit Range");
		}
	}
}
