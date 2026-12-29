using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring (spec 51 sections 3, 5, 7, 8, 9, 12). Paths are relative to tests/Ps17Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Ps17.cs"));
		string code = Regex.Replace(src, @"//[^\n]*", "");
		int iIf = code.IndexOf("#if !PS17_OFFMC", StringComparison.Ordinal), iRules = code.IndexOf("internal static class _Ps17Rules", StringComparison.Ordinal), iBk = code.IndexOf("internal sealed class _Ps17Book", StringComparison.Ordinal), iCls = code.IndexOf("public class _PS_17_DoubleDistributionWaist", StringComparison.Ordinal);
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iBk > 0 && iBk < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _Ps17Rules / _Ps17Book outside #if !PS17_OFFMC, the strategy inside it");
		Check(code.Contains("[IOGMode(IOGMode.Disabled)]") && code.Contains("public class _PS_17_DoubleDistributionWaist : _VolumeProfileFuturesBase") && code.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "rebuilt in place on _VolumeProfileFuturesBase; IOG disabled; PortfolioFamily = PS");
		Check(!Regex.IsMatch(code, @"\bEEntryGate\b|\bExitMode\b|entryGateNeeds|hostGate|entryCutoff\(\)|honorExit|sandboxBook\(|m_resting|RestingEntry|m_restPx|m_restBuy|\bsized\(|\bwiden\(|\blbBar\b|ringAgo|requireRing|logMissingData\(|IsExist\(2\)"),
			"port's Gate / ExitMode / entryGateNeeds / hostGate / entryCutoff / honorExit / sandboxBook / m_resting / sized / widen / lbBar / ring and the unread Data2 guard dropped");
		Check(!code.Contains("IsRth()") && code.Contains("b.Rth = IsRthValueBarEt(et);") && !code.Contains("[Obsolete") && !code.Contains("$\""), "RTH by ET close time (no IsRth()); no Obsolete members; no string interpolation");
		Check(!Regex.IsMatch(code, @"(?<![\w.])ProfileShape\(\s*(dev|e|prof)\s*\)") && code.Contains("_ProfileMath.ProfileShape(vols, vaPercent) != _ProfileMath.Shape.Double") && code.Contains("ProfileMath.ToDense(prices, vols, tickSize(), out p, out v)")
			&& code.Contains("_Ps17Rules.Evaluate(p, v, ValueAreaPercent, b.RthOpen, b.Close)"), "shape: ProfileMath.ProfileShape on the dense rows of the range profile, never ProfileShape(VpExtra) on a developing profile");
		Check(code.Contains("try { e = RangeProfileAfter(1, t0, t1); }") && code.Contains("DateTime t0 = t1 - (b.CloseEt - SessionClock.RthStart);") && code.Contains("st.coverage >= _Ps17Rules.CoverageMin"), "developing RTH range profile from the 09:30 ET stamp (exclusive), coverage >= 0.95");
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && !code.Contains("requireCostFloor("), "cost floor resolved once per run through optionalCostFloor(1) (no cost row: one startup Warning, stop unchanged)");
		Check(Between(code, "private void resetRun()", "private void resetTrade()").Contains("m_floorResolved = false;") && Regex.IsMatch(code, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "m_floorResolved reset in resetRun; the floor resolved at startup");
		string start = Between(code, "protected override void StartCalc()", "private void resetRun()");
		int sz = start.IndexOf("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));", StringComparison.Ordinal), bs = start.IndexOf("base.StartCalc();", StringComparison.Ordinal), dvp = start.IndexOf("DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);", StringComparison.Ordinal);
		Check(sz == start.IndexOf("sizerNeeds", StringComparison.Ordinal) && sz >= 0 && dvp > sz && bs > dvp, "StartCalc: sizerNeeds first; DVP journals Verbose before base.StartCalc");
		Check(start.Contains("trace(ETraceLevel.Error, ID + \" Error: invalid inputs: \"") && start.Contains("throw new ArgumentException(\"_PS_17_DoubleDistributionWaist: invalid inputs: \"") && start.Contains("Enum.IsDefined(typeof(EPs17Variant), Variant)")
			&& start.Contains("Enum.IsDefined(typeof(EPs17Target), TargetMode)") && start.Contains("Enum.IsDefined(typeof(ESide), Side)"), "invalid inputs log an Error and throw ArgumentException");
		Check(start.Contains("if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;"), "rolls Off on a non-futures symbol");
		string create = Between(code, "protected override void Create()", "protected override void StartCalc()");
		Check(create.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;") && create.Contains("RangeProfiles.enabled = true;") && create.Contains("GxOrderPrefix = \"PS17\"; createGxOrders();")
			&& create.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1;"), "Create: Table rolls, range profiles, GX prefix PS17, tier-1 event calendar");
		Check(create.Contains("OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, \"PS17LE\", EOrderAction.Buy))") && create.Contains("OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, \"PS17SE\", EOrderAction.SellShort))")
			&& Count(code, "OrderCreator.") == 2 && !code.Contains("sendExits"), "orders: PS17LE buy stop / PS17SE sell stop only; exits are GX's");
		// constructor defaults = section 14
		string ctor = Between(code, "public _PS_17_DoubleDistributionWaist(object _ctx) : base(_ctx)", "protected override string PortfolioFamily");
		Check(ctor.Contains("Side = ESide.Both; Variant = EPs17Variant.Intraday; TargetMode = EPs17Target.DistExtreme;") && ctor.Contains("WaistTolFrac = 0.10; HlBars = 6; StopFrac = 0.25;")
			&& ctor.Contains("NewsExitMinutes = 0; NoEntryMinutesBeforeFlat = 25;") && ctor.Contains("RiskPct = _PortSize.RiskPctDefault;") && ctor.Contains("SizingMode = ESizingMode.ThreeCap;"), "constructor defaults are the section 14 defaults");
		Check(code.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && code.Contains("public enum EPs17Variant { Intraday, NextDay }") && code.Contains("public enum EPs17Target { DistExtreme, DevVah }") && !code.Contains("Enum.Parse"), "nested typed enums; no Enum.Parse");
		// intra-bar order
		string cb = Between(code, "protected override void CalcBar()", "private void syncBook()");
		int st = cb.IndexOf("if (Bars.Status != EBarState.Close) return;", StringComparison.Ordinal), roll = cb.IndexOf("bool rollReset = rollResetOn(1);", StringComparison.Ordinal);
		int ret = st < 0 ? -1 : cb.IndexOf("return;", st + "if (Bars.Status != EBarState.Close) return;".Length, StringComparison.Ordinal);
		Check(st >= 0 && roll > st && (ret < 0 || roll < ret), "rollResetOn(1) on every closed Data1 bar, before any early return");
		int rr = cb.IndexOf("if (rollReset) m_bk.RollReset();", StringComparison.Ordinal), ds = cb.IndexOf("m_bk.DayStart(b);", StringComparison.Ordinal), life = cb.IndexOf("if (!defer) m_bk.Lifecycle(b, sizeFor);", StringComparison.Ordinal);
		int news = cb.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), xb = cb.IndexOf("exitBar();", StringComparison.Ordinal), fx = cb.IndexOf("m_bk.FillAndExit();", StringComparison.Ordinal);
		int five = cb.IndexOf("m_bk.Five(b, scanProfile, sizeFor);", StringComparison.Ordinal), send = cb.IndexOf("sendEntry();", StringComparison.Ordinal);
		Check(rr > roll && ds > rr && life > ds && news > life && xb > news && fx > xb && five > fx && send > five, "intra-bar order: roll reset, day reset, working-stop lifecycle, GxMinutesToNews, exitBar, same-bar fill and exit, 5-minute setup step, entry send");
		Check(cb.Contains("bool defer = pos == 0 && m_bk.WorkingReached(b);") && cb.Contains("if (!GxArmed)") && Between(cb, "if (defer)", "b.Flat = pos == 0;").Contains("else m_bk.Lifecycle(b, sizeFor);"), "same-bar fill and exit judged after exitBar(): !GxArmed -> spent, never re-sent");
		// sends, plan, cancels
		string se = Between(code, "private void sendEntry()", "private void configureGx(");
		Check(se.Contains("if (plan || m_q != m_restQty || !GxArmed)") && se.Contains("exitPlan(side > 0, entry, m_bk.Structural, m_q, market_(m_bk.Structural), name)") && se.Contains("(entryOpen() ? m_le : null)?.Send(entry, m_q);")
			&& se.Contains("(entryOpen() ? m_se : null)?.Send(entry, m_q);") && Count(code, ".Send(") == 2 && code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "entry: exitPlan on the first send and when q changed or GX is not armed; stops sent only through entryOpen()");
		Check(Regex.IsMatch(Between(code, "private void cancelEntry()", "private void sendEntry()"), @"if \(GxArmed && StrategyInfo\.MarketPosition == 0\) exitDisarm\(\);\s*m_restQty = 0;") && Count(code, "exitDisarm()") == 1
			&& Between(code, "private void flushEvents(", "private void logRthShape(").Contains("cancelEntry();"), "every cancel goes through cancelEntry(): exitDisarm() while GX is armed and flat");
		Check(code.Contains("private int sizeFor(int side, double entry, double structural, double widened) { return proposeSize(side, entry, structural, widened); }"), "4-argument proposeSize (structural and widened stop)");
		string hl = Between(code, "private void hl(_Ps17Bar b", "private void scanIntraday(");
		int so = hl.IndexOf("!_Ps17Rules.StopOk(Side, entry, structural, Tick) || !_Ps17Rules.StopOk(Side, entry, widened, Tick)", StringComparison.Ordinal), sk = hl.IndexOf("spend(\"stop-beyond-entry\"", StringComparison.Ordinal), szc = hl.IndexOf("size(Side, entry, structural, widened)", StringComparison.Ordinal);
		Check(so >= 0 && sk > so && szc > sk, "regression (AV-07 / VW-04 bug class): StopOk on the structural and the widened stop against the planned entry before the sizer call");
		string hw = Between(code, "private void hlWait(", "private void hl(_Ps17Bar b");
		Check(hw.IndexOf("kept = \"event-blackout\"", StringComparison.Ordinal) >= 0 && hw.IndexOf("kept = \"event-blackout\"", StringComparison.Ordinal) < hw.IndexOf("hl(b, size);", StringComparison.Ordinal), "keep-level gates (before-0945 / blackout / news) run before the spend-level checks");
		Check(code.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && code.Contains("GxConfig.FlatByHHMM = -1;") && code.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && code.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;")
			&& code.Contains("GxConfig.BreakEven = EBreakEven.Off;") && code.Contains("GxConfig.TrailMode = ETrailMode.None;") && code.Contains("GxConfig.MaxHoldDays = 0;") && code.Contains("mkt.BarMinutes = barMinutes(1);") && code.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;"),
			"GX: FlatBy -1, SingleTarget in Points, BreakEven Off, no trail, MaxHoldDays 0, Data1 bar minutes, NewsExitMinutes");
		Check(code.Contains("b.RollWindow = IsRollWindow(day) || rollOn(1);") && code.Contains("b.Blackout = EventBlackout;") && code.Contains("b.News = newsWindow();") && code.Contains("b.HalfDay = RthEarlyCloseEt(gx).HasValue;"), "gates: roll window, blackout, news, half day");
		Check(code.Contains("DateTime day = tradingDayKey(Bars.Time[0]);") && code.Contains("t.ToString(@\"hh\\:mm\", CultureInfo.InvariantCulture)"), "trading day key; InvariantCulture time format with escaped colon");
		// header
		Check(src.Contains("// Rules version: specs/strategies/51-ps-17-double-distribution-waist.md Rev 1.2") && code.Contains("private const string RulesVersion = \"spec51-rev1.2\";") && src.Contains("// Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, AdvDataStream).")
			&& src.Contains("// Engine settings enabled: RollDetection = Table (the CME roll-date table"), "header names spec 51 Rev 1.2; header section 8 chart line; header roll line");
		foreach (string inp in new[] { "Side", "Variant", "TargetMode", "WaistTolFrac", "HlBars", "StopFrac", "NewsExitMinutes", "NoEntryMinutesBeforeFlat", "SizingMode", "AllocationPct", "RiskPct", "MaxAdvPct", "FixedContracts", "AdvDataStream" })
		{
			string blk = "";
			foreach (Match m in Regex.Matches(src, @"// Input: [^\n]*\n((?://[^\n]*\n){7})"))
				if (Regex.IsMatch(m.Value.Substring(0, m.Value.IndexOf('\n')), @"\b" + inp + @"\b")) { blk = m.Groups[1].Value; break; }
			Check(blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("\u2014"),
				"header section 17 documents " + inp + " with all seven fields and an explicit Range");
		}
	}
}
