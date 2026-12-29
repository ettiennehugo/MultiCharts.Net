using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring (spec 48 section 12). Paths are relative to tests/Dv06Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Dv06.cs"));
		string code = Regex.Replace(src, @"//[^\n]*", "");
		int iIf = code.IndexOf("#if !DV06_OFFMC", StringComparison.Ordinal), iRules = code.IndexOf("internal static class _Dv06Rules", StringComparison.Ordinal), iBk = code.IndexOf("internal sealed class _Dv06Book", StringComparison.Ordinal), iCls = code.IndexOf("public class _DV_06_EndOfTrend : _VolumeProfileFuturesBase", StringComparison.Ordinal);
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iBk > 0 && iBk < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _Dv06Rules / _Dv06Book outside #if !DV06_OFFMC, the strategy inside it");
		Check(code.Contains("[IOGMode(IOGMode.Disabled)]") && code.Contains("protected override string PortfolioFamily { get { return \"DV\"; } }"), "IOG disabled; PortfolioFamily = DV");
		Check(!Regex.IsMatch(code, @"\bGate\b|ExitMode|entryGateNeeds|hostGate|entryCutoff|honorExit|sandboxBook|RestingEntry|m_resting|\bsized\(|\bwiden\(") && !code.Contains("IsRth()") && code.Contains("IsRthValueBarEt(et)"),
			"port's Gate / ExitMode / hostGate / entryCutoff / honorExit / sandboxBook / m_resting / sized / widen dropped; RTH by IsRthValueBarEt, never IsRth()");
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && !code.Contains("requireCostFloor("), "cost floor resolved once per run through optionalCostFloor(1)");
		Check(Between(code, "private void resetRun()", "private void resetTrade()").Contains("m_floorResolved = false;") && Regex.IsMatch(code, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "m_floorResolved reset in resetRun; floor resolved at StartCalc (one startup Warning on a no-cost row)");
		string sc = Between(code, "protected override void StartCalc()", "private void resetRun()");
		Check(sc.Substring(sc.IndexOf('{') + 1).TrimStart('\r', '\n', '\t', ' ').StartsWith("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));", StringComparison.Ordinal), "sizerNeeds is the first statement in StartCalc");
		Check(sc.Contains("NeedsDaily = true; DailyConfig.dataStream = 2; DailyConfig.atrLength = _Dv06Rules.AtrLength; DailyConfig.atrRestartOnRoll = false;") && sc.IndexOf("DailyConfig.dataStream = 2", StringComparison.Ordinal) < sc.IndexOf("base.StartCalc();", StringComparison.Ordinal)
			&& sc.Contains("DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);"), "M-DAILY ATR20d on Data2 before base.StartCalc; DVP journals Verbose");
		Check(sc.Contains("trace(ETraceLevel.Error, ID + \" Error: invalid inputs: \"") && sc.Contains("throw new ArgumentException(\"_DV_06_EndOfTrend: invalid inputs: \"") && sc.Contains("Enum.IsDefined(typeof(ESide), Side)"), "invalid inputs: Error + throw ArgumentException");
		Check(src.StartsWith("// ## 1. Identity", StringComparison.Ordinal), "header starts with section 1");

		string cb = Between(code, "protected override void CalcBar()", "private void syncBook()");
		int roll = cb.IndexOf("bool rollReset = rollResetOn(1);", StringComparison.Ordinal), begin = cb.IndexOf("m_bk.Begin(day, rollReset);", StringComparison.Ordinal), cfg = cb.IndexOf("if (!m_cfgLogged) logCfg();", StringComparison.Ordinal);
		int firstReturn = cb.IndexOf("return;", cb.IndexOf("if (Bars.Status != EBarState.Close) return;", StringComparison.Ordinal) + 45, StringComparison.Ordinal);
		Check(roll >= 0 && begin > roll && cfg > begin && (firstReturn < 0 || roll < firstReturn), "rollResetOn(1) on every closed bar before any early return, then the day reset");
		int defer = cb.IndexOf("m_deferTouch = m_bk.Working && _Dv06Rules.Touched(m_bk.Side, b.High, b.Low, m_bk.Edge);", StringComparison.Ordinal);
		int life = cb.IndexOf("if (!m_deferTouch) { m_bk.Lifecycle(b, sizeFor); act(b); }", StringComparison.Ordinal);
		int news = cb.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), xb = cb.IndexOf("exitBar();", StringComparison.Ordinal);
		int rt = cb.IndexOf("if (!GxArmed) { m_bk.Filled(); m_bk.Exited(); logFillExit(b); return; }", StringComparison.Ordinal);
		int setup = cb.IndexOf("m_bk.SetupStep(b, sizeFor);", StringComparison.Ordinal);
		Check(defer >= 0 && life > defer && news > life && xb > news, "the pending-limit lifecycle runs before exitBar(); a working limit's touch is deferred past exitBar(); GxMinutesToNews before exitBar()");
		Check(rt > xb && setup > rt, "same-bar fill and exit (!GxArmed while flat) judged after exitBar(): the attempt stays used, no resend, return before the setup");
		Check(cb.Contains("else if (GxInvalidate) GxInvalidate = false;") && cb.Contains("if (pos != 0) { afterExitBar(); return; }"), "GxInvalidate cleared when flat; no setup while a position is open after exitBar()");
		Check(cb.IndexOf("if (m_bk.NeedsEvaluation(b)) readWindowStart(b);", StringComparison.Ordinal) > xb, "window-start evaluation after exitBar() (step 3), first send in the same CalcBar (step 4)");
		string rb = Between(code, "private _Dv06Bar readBar(", "private void readWindowStart(");
		Check(rb.Contains("b.RollWindow = IsRollWindow(day) || rollOn(1);") && rb.Contains("b.Blackout = EventBlackout; b.News = newsWindow();") && rb.Contains("b.EntryOpen = entryOpen();"), "bar gates: roll window, EventBlackout, newsWindow(), entryOpen()");
		string ws = Between(code, "private void readWindowStart(", "private int sizeFor(");
		Check(ws.Contains("_Dv06Rules.LevelStartEt(b.CloseEt, SessionClock.RthStart, LevelLookbackMinutes)") && ws.Contains("RangeProfileAfter(1, t0, t1)") && ws.Contains("st.coverage >= _Dv06Rules.MinCoverage") && ws.Contains("DailyContext.Atr20d"),
			"level profile: RangeProfileAfter(1, max(t1 - lookback, RTH open), t1) with coverage >= 0.95; ATR20d from M-DAILY");
		Check(ws.Contains("b.RthOpen = s.rthOpen; b.RthHigh = s.rthHigh; b.RthLow = s.rthLow;"), "trend test on Session rthOpen / rthHigh / rthLow");
		Check(code.Contains("private int sizeFor(int side, double entry, double structural, double widened) { return proposeSize(side, entry, structural, widened); }"), "the direct 4-argument proposeSize");

		string act = Between(code, "private void act(_Dv06Bar b)", "private void logDay(");
		Check(act.Contains("if ((m_bk.Act & _Dv06Act.Disarm) != 0 && GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();") && act.IndexOf("exitDisarm();", StringComparison.Ordinal) < act.IndexOf("?.Send(", StringComparison.Ordinal), "every cancel path disarms GX while flat (exitDisarm)");
		Check(act.Contains("if (plan || m_bk.Q != m_plannedQty || !GxArmed)") && act.Contains("exitPlan(side > 0, m_bk.Edge, m_bk.Structural, m_bk.Q, market_(m_bk.Structural), name)"), "exitPlan again only when q changes or GX is not armed");
		Check(act.Contains("(entryOpen() ? m_le : null)?.Send(m_bk.Edge, m_bk.Q);") && act.Contains("(entryOpen() ? m_se : null)?.Send(m_bk.Edge, m_bk.Q);") && Count(code, ".Send(") == 2, "the limit is sent only through entryOpen(), at the edge with q");
		Check(code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "entryOpen() exact form");
		foreach (string o in new[] { "DV06LE", "DV06SE" }) Check(code.Contains("OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, \"" + o + "\""), "order " + o + ": OrderCreator.Limit, Contracts.UserSpecified");
		Check(Count(code, "OrderCreator.") == 2 && code.Contains("GxOrderPrefix = \"DV06\"; createGxOrders();") && !code.Contains("sendExits"), "two entry orders; GX creates the exits");
		string gx = Between(code, "private void configureGx(", "private ExitMarket market_(");
		foreach (string g in new[] { "GxConfig.InitialStop = EInitialStop.EntryProvided;", "GxConfig.TargetMode = ETargetMode.SingleTarget;", "GxConfig.FinalTargetUnit = ETriggerUnit.Points;", "GxConfig.BreakEven = EBreakEven.Off;", "GxConfig.TrailMode = ETrailMode.None;",
			"GxConfig.SessionExit = ESessionExit.FlatBy;", "GxConfig.FlatByHHMM = -1;", "GxConfig.MaxHoldDays = 0;", "GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;", "GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;", "GxConfig.NewsExitMinutes = NewsExitMinutes;" })
			Check(gx.Contains(g), "GX explicit: " + g);
		Check(code.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);") && code.Contains("mkt.FloorTicks = m_floorTicks;"), "GX market: minute bars from barMinutes(1), the stored floor");
		Check(code.Contains("RangeProfiles.enabled = true;") && code.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;") && code.Contains("if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;"), "range profiles on; Table roll detection (Off on non-futures)");
		Check(code.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"), "event calendar enabled in Create()");
		Check(!code.Contains("[Obsolete") && !code.Contains("Enum.Parse") && !code.Contains("GetMethod(") && !Regex.IsMatch(code, @"\$\""") && !code.Contains("GetProperty("), "no Obsolete, no Enum.Parse / reflection, no interpolated strings");
		Check(code.Contains("t.ToString(@\"hh\\:mm\", CultureInfo.InvariantCulture)") && !Regex.IsMatch(code, @"ToString\(""[^""]*HH:mm"), "times formatted with @\"hh\\:mm\" and InvariantCulture");
		Check(code.Contains("Side = ESide.Both;") && code.Contains("WindowStartHHMM = 1400; TrendDayFrac = 0.7; LevelLookbackMinutes = 180;") && code.Contains("StopAtrFracLong = 0.15; StopAtrFracShort = 0.15;") && code.Contains("TargetAtrFracLong = 0.15; TargetAtrFracShort = 0.15;")
			&& code.Contains("NewsExitMinutes = 0; NoEntryMinutesBeforeFlat = 25;") && code.Contains("RiskPct = _PortSize.RiskPctDefault;") && code.Contains("AdvDataStream = _PortSize.AdvDataStreamDefault;"), "section 14 defaults in the constructor");
		Check(code.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && Regex.IsMatch(code, @"\[Input\] public ESide Side \{ get; set; \}"), "nested ESide input");
		foreach (string k in new[] { "warmup", "no-trend", "no-profile", "edge-not-below", "edge-not-above", "edge-touched", "stop-beyond-entry", "no-target", "size-0", "side-off", "touch-unfilled", "touch-while-paused", "touch-while-blocked",
			"entry-expired", "roll-window", "event-blackout", "news", "entry-cutoff", "position-open", "attempt-used" })
			Check(code.Contains("\"" + k + "\""), "skip reason " + k + " present");
		Check(code.Contains("logSkip(e.Substring(0, k), e.Substring(k + 1) + at);"), "book events logged through logSkip (Info, rate-limited per reason per day)");
		foreach (string l in new[] { " CFG v(", " DAY time(", " LEVEL hvns(", " ARM ", " EXIT side(" }) Check(code.Contains("ID + \"" + l), "log line DV-06" + l);
		Check(src.Contains("// Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, AdvDataStream).") && src.Contains("// Rules version: specs/strategies/48-dv-06-end-of-trend-day-cluster-pullback.md Rev 1.2") && code.Contains("private const string RulesVersion = \"spec48-rev1.2\";"), "header section 8 chart line; spec 48 Rev 1.2");
		foreach (string inp in new[] { "Side", "WindowStartHHMM", "TrendDayFrac", "LevelLookbackMinutes", "StopAtrFracLong / StopAtrFracShort", "TargetAtrFracLong / TargetAtrFracShort", "NewsExitMinutes", "NoEntryMinutesBeforeFlat", "SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream" })
		{
			int hi = src.IndexOf("// Input: " + inp + "\n", StringComparison.Ordinal);
			string blk = hi < 0 ? "" : src.Substring(hi, Math.Min(1600, src.Length - hi));
			int nx = blk.IndexOf("\n//\n", StringComparison.Ordinal); if (nx > 0) blk = blk.Substring(0, nx);
			Check(hi >= 0 && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("\u2014") && !blk.Contains("// Range: \n"),
				"header section 17 documents " + inp + " with all seven fields and an explicit Range");
		}
	}
}
