using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring (cost floor, StartCalc order, header, typed APIs, intra-bar order,
// entry path, GX wiring). Paths are relative to tests/Ps14Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Ps14.cs"));
		string code = Regex.Replace(src, @"//[^\n]*", "");
		int iIf = code.IndexOf("#if !PS14_OFFMC", StringComparison.Ordinal), iRules = code.IndexOf("internal static class _Ps14Rules", StringComparison.Ordinal),
			iSet = code.IndexOf("internal sealed class _Ps14Setup", StringComparison.Ordinal), iCls = code.IndexOf("public class _PS_14_RejectionLedgeRevisit : _VolumeProfileFuturesBase", StringComparison.Ordinal);
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iSet > 0 && iSet < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _Ps14Rules / _Ps14Setup outside #if !PS14_OFFMC, the strategy inside it");
		Check(src.Contains("// Rules version: specs/strategies/50-ps-14-rejection-ledge-revisit-fade.md Rev 1.2") && code.Contains("private const string RulesVersion = \"spec50-rev1.2\";"), "header names spec 50 Rev 1.2");
		Check(code.Contains("[IOGMode(IOGMode.Disabled)]") && code.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "IOG disabled; PortfolioFamily = PS");
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Between(code, "private void resetRun()", "private void resetTrade()").Contains("m_floorResolved = false;")
			&& Regex.IsMatch(code, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "cost floor once per run (startup Warning on no cost row), reset in resetRun");
		string start = Between(code, "protected override void StartCalc()", "private void resetRun()");
		string startBody = start.Substring(start.IndexOf("{", StringComparison.Ordinal) + 1).TrimStart();
		Check(startBody.StartsWith("sizerNeeds(SizerInputs.Of(", StringComparison.Ordinal) && start.IndexOf("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));", StringComparison.Ordinal) < start.IndexOf("base.StartCalc();", StringComparison.Ordinal)
			&& start.IndexOf("sizerNeeds(", StringComparison.Ordinal) < start.IndexOf("RollDetection", StringComparison.Ordinal), "sizerNeeds is the first StartCalc statement");
		Check(code.Contains("throw new ArgumentException(\"_PS_14_RejectionLedgeRevisit: invalid inputs") && start.Contains("trace(ETraceLevel.Error,") && start.Contains("Enum.IsDefined(typeof(ESpeedFilter), SpeedFilter)"), "invalid inputs log Error and throw");
		Check(code.Contains("OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, \"PS14LE\", EOrderAction.Buy))") && code.Contains("OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, \"PS14SE\", EOrderAction.SellShort))")
			&& !code.Contains("OrderCreator.Stop(") && !code.Contains("OrderCreator.Limit("), "market next-bar entries PS14LE / PS14SE, Contracts.UserSpecified");
		Check(code.Contains("(entryOpen() ? m_le : null)?.Send(m_q);") && code.Contains("(entryOpen() ? m_se : null)?.Send(m_q);") && code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }")
			&& !Regex.IsMatch(code, @"(?<![\w.?])m_(le|se)\.Send\("), "entries only through entryOpen()");
		Check(!Regex.IsMatch(code, @"\bsandboxBook\(|\bRestingEntry\b|m_resting|hostGate|entryCutoff\(\)|honorExit|entryGateNeeds|\bsized\(|\bwiden\(|\bvolZ\(|\bblockVolume\(|\blbBar\b|requireRing|\bGate\b|ExitMode") && !code.Contains("IsRth()") && !code.Contains("Enum.Parse")
			&& !code.Contains("[Obsolete") && !code.Contains("logMissingData(") && !code.Contains("IsExist(2)") && !code.Contains("averageTrueRange("), "port gate / book / helpers dropped; no IsRth(), Enum.Parse, Obsolete, Data2 guard");
		Check(code.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;") && code.Contains("if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;")
			&& code.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1;"), "roll table (Off on a non-futures symbol) and event calendar in Create()");
		Check(Count(code, "DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;") == 2 && Between(code, "protected override void Create()", "protected override void StartCalc()").Contains("DevelopingSource = EDevelopingSource.Own;")
			&& start.Contains("DevelopingSource = EDevelopingSource.Own;") && code.Contains("dev = RthProfile();"), "developing Own RTH profile in Create() and StartCalc(); RthProfile() for the target");
		Check(code.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && code.Contains("GxConfig.FlatByHHMM = -1;") && code.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && code.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;")
			&& code.Contains("GxConfig.BreakEven = EBreakEven.Off;") && code.Contains("GxConfig.TrailMode = ETrailMode.None;") && code.Contains("GxConfig.MaxHoldDays = 0;") && code.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;")
			&& code.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);") && code.Contains("GxOrderPrefix = \"PS14\"; createGxOrders();") && !code.Contains("sendExits"), "GX configuration (section 5)");
		string cb = Between(code, "protected override void CalcBar()", "private void logEvents()");
		int status = cb.IndexOf("if (Bars.Status != EBarState.Close) return;", StringComparison.Ordinal), roll = cb.IndexOf("rollResetOn(1)", StringComparison.Ordinal), day = cb.IndexOf("m_st.BeginDay(", StringComparison.Ordinal);
		int news = cb.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), xb = cb.IndexOf("exitBar();", StringComparison.Ordinal), sent = cb.IndexOf("_Ps14Rules.SentOutcome(m_sent, pos, GxArmed)", StringComparison.Ordinal);
		int bar = cb.IndexOf("m_st.OnBar(", StringComparison.Ordinal), eval = cb.IndexOf("m_st.EvaluateFive(", StringComparison.Ordinal), sig = cb.IndexOf("onSignal(s, day, et);", StringComparison.Ordinal);
		int firstReturn = status < 0 ? -1 : cb.IndexOf("return;", status + "if (Bars.Status != EBarState.Close) return;".Length, StringComparison.Ordinal);
		Check(status >= 0 && roll > status && (firstReturn < 0 || roll < firstReturn), "rollResetOn(1) on every closed Data1 bar before any early return");
		Check(day > roll && news > day && xb > news && sent > xb && bar > sent && eval > bar && sig > eval, "intra-bar order: roll reset, day reset, GxMinutesToNews, exitBar, market-entry check, 5-minute bar, setup, entry");
		Check(cb.Contains("if (outcome == 1) { exitDisarm(); logSkip(\"unfilled\"") && cb.Contains("else if (GxInvalidate) GxInvalidate = false;"), "unfilled market entry disarms GX after exitBar(); GxInvalidate cleared when flat");
		Check(cb.Contains("IsRthValueBarEt") == false && code.Contains("RthValueEndEt(GlobexDate(Bars.Time[0]))") && code.Contains("(int)DefaultRthStart.TotalMinutes"), "RTH 5-minute bars by ET clock bucket against the RTH value end (RthFiveBar), not IsRth()");
		string os = Between(code, "private void onSignal(", "private void configureGx(");
		int pre = os.IndexOf("_Ps14Rules.PreSizeCheck(", StringComparison.Ordinal), stopSkip = os.IndexOf("logSkip(\"stop-beyond-entry\"", StringComparison.Ordinal), prop = os.IndexOf("proposeSize(side, entry, structural, widened)", StringComparison.Ordinal);
		int plan = os.IndexOf("exitPlan(side > 0, entry, widened, q, market(widened, s), name)", StringComparison.Ordinal), send = os.IndexOf("(entryOpen() ? m_le : null)?.Send(m_q);", StringComparison.Ordinal);
		Check(pre >= 0 && stopSkip > pre && prop > stopSkip && plan > prop && send > plan, "StopOk on the structural and the widened stop (PreSizeCheck) before proposeSize; exitPlan in the same CalcBar as the market Send");
		Check(os.Contains("if (q < 1) { m_st.Spend(); logSkip(\"size-0\"") && os.Contains("if (sideOff(side)) { m_st.Spend(); logSkip(\"side-off\"") && os.Contains("if (m_st.DayUsed) { m_st.Spend(); logSkip(\"attempt-used\""), "size-0, side-off and attempt-used spend the ledge");
		foreach (string kept in new[] { "position-open", "before-0945", "roll-window", "event-blackout", "news", "entry-cutoff" })
		{
			Match m = Regex.Match(os, @"\{ logSkip\(""" + kept + @""", at \+ [^;]*ledge kept""\); return; \}");
			Check(m.Success, "kept gate " + kept + " leaves the ledge live");
		}
		Check(os.Contains("risk$/ct(") && os.IndexOf("string at = ", StringComparison.Ordinal) < os.IndexOf("logSkip(", StringComparison.Ordinal), "every signal skip line carries risk$/ct (the stop exists)");
		Check(os.Contains("IsRollWindow") == false && code.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }") && os.Contains("if (rollDay(day))"), "roll gate IsRollWindow(day) || rollOn(1)");
		Check(code.Contains(@"hh\:mm") && code.Contains("CultureInfo.InvariantCulture") && code.IndexOf("$" + (char)34) < 0, "escaped colon in TimeSpan format; no interpolated strings");
		Check(src.Contains("// Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, AdvDataStream)."), "header section 8 chart line");
		for (int i = 1; i <= 22; i++) Check(src.Contains("// ## " + i + ". "), "header section " + i);
		Check(!src.Contains("// Range: \u2014") && !src.Contains("Range: -\n"), "header ranges are explicit");
		foreach (string inp in new[] { "Side", "SpeedFilter", "TargetMode", "LedgeZ", "CloseFrac", "DepartureBars", "DepartureAtr", "RevisitBars", "SlowRangeFrac", "LevelTolTicks", "NewsExitMinutes", "NoEntryMinutesBeforeFlat", "SizingMode, AllocationPct" })
		{
			Match m = Regex.Match(src, @"// Input: " + inp + @"[^\n]*\n((?://[^\n]*\n){7})");
			string b = m.Success ? m.Groups[1].Value : "";
			Check(b.Contains("// Purpose: ") && b.Contains("// Default: ") && b.Contains("// Units: ") && b.Contains("// Range: ") && b.Contains("// Effect: ") && b.Contains("// Interactions: ") && b.Contains("// Fixed or research-tuned: ") && !b.Contains("\u2014"), "header section 17 documents " + inp + " with all seven fields");
		}
		foreach (string key in new[] { "warmup", "ledge-broken", "no-departure", "not-slow", "run-through", "candidate-ignored", "stop-beyond-entry", "no-target", "size-0", "side-off", "roll-window", "event-blackout", "news", "entry-cutoff", "position-open", "attempt-used" })
			Check(src.Contains("\"" + key + "\""), "skip key " + key);
		Check(code.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && code.Contains("public enum ESpeedFilter { On, Off }") && code.Contains("public enum EPs14Target { PocElseR, OneR }"), "nested ESide / ESpeedFilter / EPs14Target");
		Check(code.Contains("Side = ESide.Both; SpeedFilter = ESpeedFilter.On; TargetMode = EPs14Target.PocElseR;") && code.Contains("LedgeZ = 2.0; CloseFrac = 0.3; DepartureBars = 3; DepartureAtr = 1.0; RevisitBars = 12; SlowRangeFrac = 1.2; LevelTolTicks = 2;")
			&& code.Contains("NewsExitMinutes = 0; NoEntryMinutesBeforeFlat = 25;") && code.Contains("RiskPct = _PortSize.RiskPctDefault;"), "section 8.1 defaults (SlowRangeFrac 1.2, Ettienne 2026-12-29)");
		Check(!code.Contains("NeedsDaily") && !code.Contains("PriceActionConfig") && !code.Contains("AvwapEvents"), "no M-DAILY / PRICEACTION / M-AVWAP");
	}
}
