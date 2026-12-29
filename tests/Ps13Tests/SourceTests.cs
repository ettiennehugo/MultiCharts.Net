using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring (spec 49 sections 9, 12). Paths are relative to tests/Ps13Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Ps13.cs"));
		string code = Regex.Replace(src, @"//[^\n]*", "");
		int iIf = code.IndexOf("#if !PS13_OFFMC", StringComparison.Ordinal), iRules = code.IndexOf("internal static class _Ps13Rules", StringComparison.Ordinal), iBk = code.IndexOf("internal sealed class _Ps13Book", StringComparison.Ordinal), iCls = code.IndexOf("public class _PS_13_RotationVolumeLevel", StringComparison.Ordinal);
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iBk > 0 && iBk < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _Ps13Rules / _Ps13Book outside #if !PS13_OFFMC, the strategy inside it");
		Check(code.Contains("[IOGMode(IOGMode.Disabled)]") && code.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "IOG disabled; PortfolioFamily = PS");
		Check(!code.Contains("Ps13Config") && !code.Contains("sandboxBook(") && !code.Contains("RestingEntry") && !code.Contains("m_lxStp") && !code.Contains("sendExits") && !code.Contains("flatAt(") && !code.Contains("stepDailyAtr") && !code.Contains("sizeEntry("),
			"port's Ps13Config, sandboxBook / RestingEntry, host exit orders, flatAt, own daily ATR and the 3-argument sizeEntry dropped");
		Check(!code.Contains("IsRth()") && code.Contains("IsRthValueBarEt(et)") && !code.Contains("[Obsolete") && !code.Contains("$\""), "RTH by ET close time (no IsRth()); no Obsolete members; no string interpolation");
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && !code.Contains("requireCostFloor("), "cost floor resolved once per run through optionalCostFloor(1) (no cost row: one startup Warning, stop unchanged)");
		Check(Between(code, "private void resetRun()", "private void resetTrade()").Contains("m_floorResolved = false;") && Regex.IsMatch(code, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "m_floorResolved reset in resetRun; the floor resolved at startup");
		string start = Between(code, "protected override void StartCalc()", "private void resetRun()");
		int sz = start.IndexOf("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));", StringComparison.Ordinal), daily = start.IndexOf("NeedsDaily = true; DailyConfig.dataStream = 3; DailyConfig.atrLength = 200; DailyConfig.atrRestartOnRoll = false;", StringComparison.Ordinal), bs = start.IndexOf("base.StartCalc();", StringComparison.Ordinal);
		Check(sz == start.IndexOf("sizerNeeds", StringComparison.Ordinal) && sz >= 0 && daily > sz && bs > daily && start.Contains("HtfStreams = new[] { Ds15 };"), "StartCalc: sizerNeeds first; M-DAILY Data3 ATR200d and HtfStreams { 2 } before base.StartCalc");
		Check(start.Contains("trace(ETraceLevel.Error, ID + \" Error: invalid inputs: \"") && start.Contains("throw new ArgumentException(\"_PS_13_RotationVolumeLevel: invalid inputs: \"") && start.Contains("Enum.IsDefined(typeof(EEntryMode), EntryMode)"), "invalid inputs log an Error and throw ArgumentException");
		string create = Between(code, "protected override void Create()", "protected override void StartCalc()");
		Check(create.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;") && create.Contains("RangeProfiles.enabled = true;") && create.Contains("GxOrderPrefix = \"PS13\"; createGxOrders();")
			&& create.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1;"), "Create: Table rolls, range profiles, GX prefix PS13, tier-1 event calendar");
		Check(start.Contains("if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;"), "rolls Off on a non-futures symbol");
		// constructor defaults = section 14
		string ctor = Between(code, "public _PS_13_RotationVolumeLevel(object _ctx) : base(_ctx)", "protected override string PortfolioFamily");
		Check(ctor.Contains("Side = ESide.Both; EntryMode = EEntryMode.Limit; LevelMode = ELevelMode.Poc;") && ctor.Contains("RotationBars = 6; BoxAtrFrac = 1.5; BreakoutAtrFrac = 1.5; FollowThroughFrac = 0; HlBars = 6; ValidSessions = 5;")
			&& ctor.Contains("StopAtrFracLong = 0.10; StopAtrFracShort = 0.10; TargetR = 2.0;") && ctor.Contains("NewsExitMinutes = 0; NoEntryMinutesBeforeFlat = 25;") && ctor.Contains("RiskPct = _PortSize.RiskPctDefault;"), "constructor defaults are the section 14 defaults");
		// intra-bar order
		string cb = Between(code, "protected override void CalcBar()", "private void syncBook()");
		int st = cb.IndexOf("if (Bars.Status != EBarState.Close) return;", StringComparison.Ordinal), roll = cb.IndexOf("bool rollReset = rollResetOn(1);", StringComparison.Ordinal);
		int ret = st < 0 ? -1 : cb.IndexOf("return;", st + "if (Bars.Status != EBarState.Close) return;".Length, StringComparison.Ordinal);
		Check(st >= 0 && roll > st && (ret < 0 || roll < ret), "rollResetOn(1) on every closed Data1 bar, before any early return");
		int sess = cb.IndexOf("m_bk.Session(b);", StringComparison.Ordinal), life = cb.IndexOf("if (!defer) m_bk.Step(b, sizeFor);", StringComparison.Ordinal), news = cb.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), xb = cb.IndexOf("exitBar();", StringComparison.Ordinal);
		int fx = cb.IndexOf("m_bk.FillAndExit();", StringComparison.Ordinal), guard = cb.IndexOf("if (!IsExist(Ds15)) logMissingData(\"Data2\");", StringComparison.Ordinal), s15 = cb.IndexOf("else step15(b);", StringComparison.Ordinal), send = cb.IndexOf("sendEntry();", StringComparison.Ordinal);
		Check(sess > roll && life > sess && news > life && xb > news && fx > xb && guard > fx && s15 > guard && send > s15, "intra-bar order: roll reset, session count, lifecycle, GxMinutesToNews, exitBar, same-bar fill and exit, Data2 guard, 15-minute step, entry send");
		Check(cb.Contains("if (!GxArmed)") && Between(cb, "if (defer)", "b.Flat = pos == 0;").Contains("else m_bk.Step(b, sizeFor);"), "same-bar fill and exit judged after exitBar(): !GxArmed -> spent, never re-sent; otherwise the touch is judged then");
		// sends, plan, cancels
		string se = Between(code, "private void sendEntry()", "private void configureGx(");
		Check(se.Contains("if (plan || m_q != m_restQty || !GxArmed)") && se.Contains("exitPlan(side > 0, entry, m_bk.Structural, m_q, market_(m_bk.Structural), name)") && se.Contains("(entryOpen() ? m_leLmt : null)?.Send(level, m_q);")
			&& se.Contains("(entryOpen() ? m_seLmt : null)?.Send(level, m_q);") && Count(code, ".Send(") == 4, "entry: exitPlan on the first send and when q changed or GX is not armed; limits sent through entryOpen()");
		Check(Regex.IsMatch(Between(code, "private void cancelEntry()", "private void sendEntry()"), @"if \(GxArmed && StrategyInfo\.MarketPosition == 0\) exitDisarm\(\);\s*m_restQty = 0;") && Count(code, "exitDisarm()") == 1
			&& Between(code, "private void flushEvents(", "private void cancelEntry()").Contains("cancelEntry();"), "every cancel path disarms GX while flat (one helper) and clears m_restQty");
		Check(code.Contains("private int sizeFor(int side, double entry) { return proposeSize(side, entry, m_bk.Structural, m_bk.Widened); }"), "4-argument proposeSize with the structural and the widened stop");
		string s15b = Between(code, "private void step15(", "private int sizeFor(");
		int rep = s15b.IndexOf("m_bk.Replace();", StringComparison.Ordinal), prof = s15b.IndexOf("RangeProfileAfter(1, boxStart, boxEnd)", StringComparison.Ordinal), arm = s15b.IndexOf("m_bk.Arm(b, side, level, boxH, boxL, structural, widened, target, sizeFor);", StringComparison.Ordinal);
		Check(rep >= 0 && prof > rep && arm > prof && s15b.Contains("DailyContext.Atr20d") && s15b.Contains("_Ps13Rules.CoverageMin") && s15b.Contains("logSkip(\"no-profile\"") && s15b.Contains("logSkip(\"warmup\""), "15-minute step: replace, profile (coverage 0.95), ATR200d warm-up, arm");
		Check(!Regex.IsMatch(s15b, @"proposeSize|sizeFor\(") || s15b.IndexOf("sizeFor", StringComparison.Ordinal) == arm + "m_bk.Arm(b, side, level, boxH, boxL, structural, widened, target, ".Length, "no sizing before Arm's stop checks");
		string gx = Between(code, "private void configureGx(", "private ExitMarket market_(");
		Check(gx.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && gx.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && gx.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && gx.Contains("GxConfig.BreakEven = EBreakEven.Off;")
			&& gx.Contains("GxConfig.TrailMode = ETrailMode.None;") && gx.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && gx.Contains("GxConfig.FlatByHHMM = -1;") && gx.Contains("GxConfig.MaxHoldDays = 0;")
			&& gx.Contains("GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;") && gx.Contains("GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;") && gx.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;"), "GX fields set explicitly (section 5)");
		Check(code.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);") && code.Contains("b.RollWindow = IsRollWindow(day) || rollOn(1);") && code.Contains("b.Blackout = EventBlackout; b.News = newsWindow();"), "GX Data1 bar minutes; roll gate; blackout and news per bar");
		Check(code.Contains("t.ToString(@\"hh\\:mm\", CultureInfo.InvariantCulture)") && code.Contains("ID + \" CFG v(\"") && code.Contains("ID + \" BOX time(\"") && code.Contains("ID + \" EXIT side(\"") && code.Contains("ID + \" DIAG15 time(\""), "invariant hh\\:mm; CFG, BOX, EXIT and DIAG15 lines");
		string diag = Between(code, "ID + \" DIAG15 time(\"", ");");
		Check(diag.Contains("boxRatio(") && diag.Contains("brkRatio(") && !diag.Contains("Num(boxH)") && !diag.Contains("Num(cb)"), "DIAG15 prints ATR15m ratios and flags, no prices");
		Check(src.Contains("// Rules version: specs/strategies/49-ps-13-volume-accumulation-breakout-first-touch.md Rev 1.2") && src.Contains("// Chart: Data1 = 1-minute. Data2 = 15-minute. Data3 = 1-day (ADV20, AdvDataStream)."), "header names spec 49 Rev 1.2; section 8 chart line");
		// header section 17: every input has the 7 fields with an explicit Range and no dash placeholders
		string h17 = Between(src, "// ## 17. Parameters", "// ## 18.");
		foreach (string inp in new[] { "Side", "EntryMode", "LevelMode", "RotationBars", "BoxAtrFrac", "BreakoutAtrFrac", "FollowThroughFrac", "HlBars", "ValidSessions", "StopAtrFracLong / StopAtrFracShort", "TargetR", "NewsExitMinutes", "NoEntryMinutesBeforeFlat", "SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream" })
		{
			string blk = Between(h17, "// Input: " + inp + "\n", "// Input: ");
			if (blk.Length == 0) blk = Between(h17, "// Input: " + inp + "\r\n", "// Input: ");
			bool all = blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ");
			Check(all && !blk.Contains("\u2014"), "header section 17: " + inp + " has the 7 fields, no dash placeholders");
			Check(Regex.IsMatch(code, @"\[Input\]\s*public\s+\w+\s+" + inp.Split(' ', ',')[0] + @"\b"), "input " + inp.Split(' ', ',')[0] + " is a native [Input]");
		}
	}
}
