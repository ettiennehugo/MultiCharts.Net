using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring (spec 52 section 12). Paths are relative to tests/Sw04Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Sw04.cs"));
		string code = Regex.Replace(src, @"//[^\n]*", "");
		int iIf = code.IndexOf("#if !SW04_OFFMC", StringComparison.Ordinal), iRules = code.IndexOf("internal static class _Sw04Rules", StringComparison.Ordinal), iBk = code.IndexOf("internal sealed class _Sw04Book", StringComparison.Ordinal), iCls = code.IndexOf("public class _SW_04_MultiDayP : _VolumeProfileFuturesBase", StringComparison.Ordinal);
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iBk > 0 && iBk < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _Sw04Rules / _Sw04Book outside #if !SW04_OFFMC, the strategy inside it");
		Check(code.Contains("[IOGMode(IOGMode.Disabled)]") && code.Contains("protected override string PortfolioFamily { get { return \"SW\"; } }"), "IOG disabled; PortfolioFamily = SW");
		Check(!Regex.IsMatch(code, @"\bGate\b|ExitMode|entryGateNeeds|hostGate|entryCutoff|honorExit|sandboxBook|RestingEntry|m_resting|m_restPx|\bsized\(|\bwiden\(|\bm_held\b|\bm_armed\b|\bm_ls\b|\bm_lx\b|\[Obsolete") && !code.Contains("IsRth()") && code.Contains("IsRthValueBarEt(et)"),
			"port's Gate / ExitMode / hostGate / sized / widen / m_held / host exit orders dropped, no [Obsolete]; RTH by IsRthValueBarEt, never IsRth()");
		Check(!code.Contains("$\"") && !Regex.IsMatch(code, @"Enum\.Parse|GetType\(\)\.GetProperty|GetMethod\(|GetField\("), "C# 7.3 strings (no $\"...\"); no Enum.Parse or reflection by name");
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && !code.Contains("requireCostFloor("), "cost floor resolved once per run through optionalCostFloor(1)");
		Check(Between(code, "private void resetRun()", "private void resetTrade()").Contains("m_floorResolved = false;") && Regex.IsMatch(code, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "m_floorResolved reset in resetRun; floor resolved at StartCalc (one startup Warning on a no-cost row)");
		string sc = Between(code, "protected override void StartCalc()", "private void resetRun()");
		Check(sc.Substring(sc.IndexOf('{') + 1).TrimStart('\r', '\n', '\t', ' ').StartsWith("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));", StringComparison.Ordinal), "sizerNeeds is the first statement in StartCalc");
		Check(sc.Contains("NeedsDaily = true; DailyConfig.dataStream = 2; DailyConfig.atrLength = _Sw04Rules.AtrLength; DailyConfig.atrRestartOnRoll = false;") && sc.IndexOf("DailyConfig.dataStream = 2", StringComparison.Ordinal) < sc.IndexOf("base.StartCalc();", StringComparison.Ordinal)
			&& sc.IndexOf("OwnProfileWindow = EOwnProfileWindow.Rth;", StringComparison.Ordinal) < sc.IndexOf("base.StartCalc();", StringComparison.Ordinal) && sc.Contains("DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);"),
			"M-DAILY ATR20d on Data2 and Own RTH profiles before base.StartCalc; DVP journals Verbose");
		string cr = Between(code, "protected override void Create()", "protected override void StartCalc()");
		Check(cr.Contains("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;") && cr.Contains("DailyConfig.dataStream = 2;") && cr.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;")
			&& cr.Contains("EventConfig.enabled = true;") && cr.Contains("GxOrderPrefix = \"SW04\"; createGxOrders();"), "Create: Own RTH profiles, Data2 daily, Table rolls, the event calendar, GX orders SW04");
		Check(cr.Contains("OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, \"SW04LE\", EOrderAction.Buy))") && cr.Contains("OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, \"SW04SE\", EOrderAction.SellShort))") && Count(code, "OrderCreator.") == 2,
			"orders: market SW04LE / SW04SE only (Contracts.UserSpecified); exits are GX's");
		Check(sc.Contains("_Sw04Rules.Refuse(bad, line => trace(ETraceLevel.Error, ID + \" \" + line));") && code.Contains("throw new ArgumentException(\"_SW_04_MultiDayP: invalid inputs: \" + msg);") && sc.Contains("Enum.IsDefined(typeof(ESide), Side)") && sc.Contains("Enum.IsDefined(typeof(ESw04PocExit), PocExit)"), "invalid inputs: Error + throw ArgumentException");
		Check(!code.Contains("HoldSessions == 1") && sc.Contains("Resolution res1 = Bars.Info.Resolution;") && sc.Contains("_Sw04Rules.Data1ResolutionWarning(res1.Type == EResolution.Minute, (long)res1.Size,") && sc.Contains("if (resWarn != null) trace(ETraceLevel.Warning, ID + \" \" + resWarn);")
			&& sc.IndexOf("_Sw04Rules.Refuse(", StringComparison.Ordinal) < sc.IndexOf("Data1ResolutionWarning", StringComparison.Ordinal),
			"StartCalc: no HoldSessions 1 Warning (refused instead); a typed Data1 resolution Warning (EResolution.Minute, Size) after the input refusal");
		Check(src.Contains("// Range: 2 to 5 (sweep {2, 3}); 1 or any other value logs an Error and throws at startup"), "header section 17: HoldSessions range 2 to 5, refused at startup");
		Check(src.StartsWith("// ## 1. Identity", StringComparison.Ordinal), "header starts with section 1");

		string cb = Between(code, "protected override void CalcBar()", "private void syncBook()");
		int status = cb.IndexOf("if (Bars.Status != EBarState.Close) return;", StringComparison.Ordinal);
		int roll = cb.IndexOf("bool rollReset = rollResetOn(1);", StringComparison.Ordinal), begin = cb.IndexOf("m_bk.Begin(day, rollReset, pos == 0, !IsNoRthDay(day));", StringComparison.Ordinal), cfg = cb.IndexOf("if (!m_cfgLogged) logCfg();", StringComparison.Ordinal);
		int firstReturn = cb.IndexOf("return;", status + 45, StringComparison.Ordinal);
		Check(roll > status && begin > roll && cfg > begin && (firstReturn < 0 || begin < firstReturn), "rollResetOn(1) on every closed bar before any early return, with the day reset");
		int poc = cb.IndexOf("if (!GxInvalidate && m_bk.PocExitDue(b)) { GxInvalidate = true; logPocExit(b); }", StringComparison.Ordinal), clr = cb.IndexOf("else if (GxInvalidate) GxInvalidate = false;", StringComparison.Ordinal);
		int news = cb.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), xb = cb.IndexOf("exitBar();", StringComparison.Ordinal);
		int held = cb.IndexOf("if (pos != 0) { afterExitBar(); if (step != ESw04Decision.None) { m_bk.Held(b); act(b); } return; }", StringComparison.Ordinal);
		int flat = cb.IndexOf("if (m_bk.InTrade) onFlat();", StringComparison.Ordinal), unf = cb.IndexOf("m_bk.AfterExitFlat(GxArmed);", StringComparison.Ordinal);
		int missed = cb.IndexOf("if (step == ESw04Decision.Missed)", StringComparison.Ordinal), eval = cb.IndexOf("m_bk.Evaluate(b, sizeFor);", StringComparison.Ordinal), rd = cb.IndexOf("readDecision(b);", StringComparison.Ordinal);
		Check(poc > begin && clr > poc && news > clr && xb > news, "POC exit sets GxInvalidate before exitBar(); GxInvalidate cleared by the strategy itself when flat before exitBar(); GxMinutesToNews before exitBar()");
		Check(held > xb && flat > held && unf > flat && missed > unf && rd > missed && eval > rd, "after exitBar(): held -> position-open and return; flat -> EXIT, then the unfilled / same-bar fill-and-exit step before any early return, then the decision");
		Check(Between(code, "private void onFlat()", "private double lastExitPrice()").Contains("GxInvalidate = false;"), "GxInvalidate cleared at the exit too (as AV-02)");
		Check(cb.Contains("track();") && cb.IndexOf("if (pos != 0 && !m_bk.InTrade) onFill(pos);", StringComparison.Ordinal) < poc, "fill detected before the POC-exit test (the entry session counts)");
		string rb = Between(code, "private _Sw04Bar readBar(", "private void readDecision(");
		Check(rb.Contains("b.RollWindow = IsRollWindow(day) || rollOn(1);") && rb.Contains("b.Blackout = EventBlackout; b.News = newsWindow();") && rb.Contains("b.EntryOpen = entryOpen();") && rb.Contains("b.PocExitBar = _Sw04Rules.IsPocExitBar(b.Rth, b.CloseEt, RthValueEndEt(day));"),
			"bar gates: roll window, EventBlackout, newsWindow(), entryOpen(); the POC-exit bar from RthValueEndEt (early-close aware)");
		string rdc = Between(code, "private void readDecision(", "private int sizeFor(");
		Check(rdc.Contains("OwnCompletedProfiles(n)") && rdc.Contains("!e.isPartial") && rdc.Contains("if (b.NonPartial >= n) { try { comp = Composite(1, n); }") && rdc.Contains("comp.crossesRoll") && rdc.Contains("DailyContext.Atr20d")
			&& rdc.Contains("b.PriorClose = s.priorRthClose; b.RthOpen = s.rthOpen;") && rdc.Contains("ProfileMath.Shape shape = ProfileShape(comp);") && rdc.Contains("shape == ProfileMath.Shape.P ? +1 : shape == ProfileMath.Shape.b ? -1 : 0"),
			"decision data: non-partial completed Own RTH profiles, Composite(1, 3) only when 3 exist, crossesRoll, ATR20d, Session priorRthClose / rthOpen, typed ProfileShape P / b");
		Check(rdc.IndexOf("ProfileShape(comp)", StringComparison.Ordinal) > rdc.IndexOf("_Sw04Rules.ContextKey(", StringComparison.Ordinal), "engines only when used: the shape is read only for a usable composite");
		Check(code.Contains("private int sizeFor(int side, double entry, double structural, double widened) { return proposeSize(side, entry, structural, widened); }"), "the direct 4-argument proposeSize");

		string act = Between(code, "private void act(_Sw04Bar b)", "private void logDay(");
		Check(act.Contains("if ((m_bk.Act & _Sw04Act.Disarm) != 0 && GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();"), "unfilled: exitDisarm() while flat and GX armed");
		int plan = act.IndexOf("double gxStop = exitPlan(side > 0, m_bk.Entry, m_bk.Structural, m_bk.Q, market_(m_bk.Structural), name);", StringComparison.Ordinal), rej = act.IndexOf("m_bk.PlanRejected();", StringComparison.Ordinal);
		int sl = act.IndexOf("if (side > 0) (entryOpen() ? m_le : null)?.Send(m_bk.Q);", StringComparison.Ordinal), ss = act.IndexOf("else (entryOpen() ? m_se : null)?.Send(m_bk.Q);", StringComparison.Ordinal), snd = act.IndexOf("m_bk.Sending();", StringComparison.Ordinal);
		Check(act.IndexOf("configureGx();", StringComparison.Ordinal) < plan && plan >= 0 && rej > plan && sl > rej && ss > sl && snd > ss && Count(code, ".Send(") == 2, "configureGx, exitPlan (plan-rejected: no send), then the market Send through entryOpen() in the same CalcBar; two Send calls in all");
		Check(code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "entryOpen() = !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat)");

		string ev = Between(code, "public void Evaluate(_Sw04Bar b,", "public void Sending()");
		int ok1 = ev.IndexOf("!_Sw04Rules.StopOk(side, Entry, Structural, Tick)", StringComparison.Ordinal), ok2 = ev.IndexOf("!_Sw04Rules.StopOk(side, Entry, Stop, Tick)", StringComparison.Ordinal);
		int g1 = ev.IndexOf("if (b.RollWindow)", StringComparison.Ordinal), g2 = ev.IndexOf("if (b.Blackout)", StringComparison.Ordinal), g3 = ev.IndexOf("if (b.News)", StringComparison.Ordinal), g4 = ev.IndexOf("if (!b.EntryOpen)", StringComparison.Ordinal), g5 = ev.IndexOf("if (sideOff(side))", StringComparison.Ordinal), sz = ev.IndexOf("int q = size(side, Entry, Structural, Stop);", StringComparison.Ordinal);
		Check(ok1 >= 0 && ok2 > ok1 && g1 > ok2 && g2 > g1 && g3 > g2 && g4 > g3 && g5 > g4 && sz > g5, "Evaluate: StopOk on the structural and the widened stop, then the gates (roll, blackout, news, cut-off, Side), then proposeSize (regression, AV-07 / VW-04 bug class)");

		string gx = Between(code, "private void configureGx()", "private ExitMarket market_(");
		foreach (string s in new[] { "GxConfig.InitialStop = EInitialStop.EntryProvided;", "GxConfig.TargetMode = ETargetMode.None;", "GxConfig.BreakEven = EBreakEven.Off;", "GxConfig.TrailMode = ETrailMode.None;",
			"GxConfig.SessionExit = ESessionExit.HoldOvernight;", "GxConfig.FlatByHHMM = -1;", "GxConfig.MaxHoldDays = HoldSessions - 1;", "GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;", "GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;",
			"GxConfig.NewsExitMinutes = NewsExitMinutes;", "GxConfig.RollExit = ERollExit.FlattenBeforeSplice;" })
			Check(gx.Contains(s), "GX config: " + s);
		Check(!code.Contains("ESessionExit.FlatBy") && Between(code, "private ExitMarket market_(", "private void onFill(").Contains("mkt.BarMinutes = barMinutes(1);"), "GX: HoldOvernight only (no ESessionExit.FlatBy); Data1 bar minutes");

		// Header section 17: a full 7-field block per input, explicit ranges, no em dash placeholders.
		foreach (string input in new[] { "Side", "HoldSessions", "StopAtrFrac", "PocExit", "NewsExitMinutes", "NoEntryMinutesBeforeFlat", "SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream" })
		{
			int at = src.IndexOf("// Input: " + input + "\n", StringComparison.Ordinal);
			string blk = at < 0 ? "" : Between(src.Substring(at), "// Input: ", "//\n");
			bool all = at >= 0;
			foreach (string f in new[] { "// Purpose: ", "// Default: ", "// Units: ", "// Range: ", "// Effect: ", "// Interactions: ", "// Fixed or research-tuned: " }) all &= blk.Contains(f);
			Check(all && !blk.Contains("\u2014"), "header section 17: " + input + " has Purpose, Default, Units, Range, Effect, Interactions, Fixed or research-tuned (no em dash)");
		}
		foreach (Match m in Regex.Matches(code, @"\[Input\] public \w+ (\w+) \{ get; set; \}"))
			Check(src.Contains("// Input: " + m.Groups[1].Value) || Regex.IsMatch(src, @"// Input: [^\n]*\b" + m.Groups[1].Value + @"\b"), "every [Input] has a header section 17 block: " + m.Groups[1].Value);
		Check(src.Contains("// Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, ATR20d, AdvDataStream).") && src.Contains("owner decision 2026-11-22: keep holding overnight")
			&& src.Contains("HoldSessions = 3 closes at the flat-by of the 2nd trading session after the entry session"), "header: section 8 chart line, section 13 overnight ruling and the HoldSessions deadline sentence");
		Check(Regex.IsMatch(code, @"Side = ESide\.Both; HoldSessions = 3; StopAtrFrac = 0\.25; PocExit = ESw04PocExit\.RthClose;") && code.Contains("NewsExitMinutes = 0; NoEntryMinutesBeforeFlat = 25;") && code.Contains("RiskPct = _PortSize.RiskPctDefault;"), "section 14 defaults: Both, 3, 0.25, RthClose, news 0, cut-off 25, RiskPct default (0.01)");
		Check(Count(code, "ToString(@\"hh\\:mm\", CultureInfo.InvariantCulture)") >= 1 && !Regex.IsMatch(code, @"ToString\(""HH:mm""\)"), "time formatting with InvariantCulture and escaped colons");
	}
}
