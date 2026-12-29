using System;
using PowerLanguage.Function;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring (cost floor, StartCalc, header, typed APIs, intra-bar order, the market-entry check,
// the runner / roll flatten flags, the trigger gates, GX wiring). Paths are relative to tests/Av04Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Av04.cs"));
		string code = Regex.Replace(src, @"//[^\n]*", "");
		int iIf = code.IndexOf("#if !AV04_OFFMC", StringComparison.Ordinal), iRules = code.IndexOf("internal static class _Av04Rules", StringComparison.Ordinal),
			iCls = code.IndexOf("public class _AV_04_AVWAPHandoffContinuation : _VolumeProfileFuturesBase", StringComparison.Ordinal);
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _Av04Rules and the pure classes outside #if !AV04_OFFMC, the strategy inside it");
		Check(src.Contains("// Rules version: specs/strategies/47-av-04-avwap-handoff-continuation.md Rev 1.2"), "header names spec 47 Rev 1.2");
		Check(code.Contains("[IOGMode(IOGMode.Disabled)]") && code.Contains("protected override string PortfolioFamily { get { return \"AV\"; } }"), "IOG disabled; PortfolioFamily = AV");
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Between(code, "private void resetRun()", "private void resetTrade()").Contains("m_floorResolved = false;")
			&& Regex.IsMatch(code, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "cost floor once per run (startup Warning on a no-cost row), reset in resetRun");
		Check(code.Contains("throw new ArgumentException(\"_AV_04_AVWAPHandoffContinuation: invalid inputs") && code.Contains("trace(ETraceLevel.Error, ID + \" Error: invalid inputs: \""), "invalid inputs log an Error and throw");
		Check(code.Contains("OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, \"AV04LE\", EOrderAction.Buy))") && code.Contains("OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, \"AV04SE\", EOrderAction.SellShort))")
			&& Count(code, "OrderCreator.") == 2, "market entries AV04LE / AV04SE only; no host exit orders");
		Check(code.Contains("(entryOpen() ? m_le : null)?.Send(m_q);") && code.Contains("(entryOpen() ? m_se : null)?.Send(m_q);") && Count(code, ".Send(") == 2 && code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "entries only through entryOpen()");
		Check(!Regex.IsMatch(code, @"\bsandboxBook\(|\bRestingEntry\b|hostGate|entryGateNeeds|honorExit|entryCutoff\(\)|\bsized\(|\bwiden\(|\blbBar\b|requireRing|\bGate\b|ExitMode|AvwapEvents|AvwapManager|m_lx|m_ls") && !code.Contains("IsRth()") && !code.Contains("Enum.Parse") && !code.Contains("[Obsolete"), "port gate / exit helpers / M-AVWAP dropped; no IsRth(), Enum.Parse, Obsolete");
		Check(!code.Contains("NeedsDaily") && !code.Contains("TodMetrics"), "NeedsDaily / TodMetrics not set");
		Check(code.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;") && code.Contains("if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;") && code.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1;"), "roll table (Off on non-futures) and event calendar in Create()");
		Check(code.Contains("PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2; PriceActionConfig.pivotMode = EPivotMode.Fractal; PriceActionConfig.strength = PivotN;") && code.IndexOf("PriceActionConfig.enabled", StringComparison.Ordinal) < code.IndexOf("base.StartCalc();", StringComparison.Ordinal), "PRICEACTION Fractal on Data2 with strength PivotN, set before base.StartCalc");
		Check(code.Contains("HtfClosedBar(2, 0, out t, out o, out h, out l, out c, out v);") && code.Contains("if (!IsExist(2)) { logMissingData(\"Data2\"); return false; }") && code.Contains("isMinutes(d2, 60)"), "closed 60-minute bars through HtfClosedBar(2; Data2 guard; Data2 must be 60-minute (Warning, no trades)");
		Check(code.Contains("GxConfig.SessionExit = ESessionExit.HoldOvernight;") && !code.Contains("ESessionExit.FlatBy") && !code.Contains("mustFlatten") && code.Contains("GxConfig.MaxHoldDays = MaxHoldSessions;") && code.Contains("GxConfig.FlatByHHMM = -1;") && code.Contains("MaxHoldSessions = 4;"), "swing hold: HoldOvernight only, MaxHoldDays = MaxHoldSessions (4)");
		Check(code.Contains("GxConfig.TargetMode = PowerLanguage.Function.ETargetMode.ScaleOutThenRunner;") && code.Contains("GxConfig.T1Mode = ET1Mode.Trigger;") && code.Contains("GxConfig.T1Unit = ETriggerUnit.Points;") && code.Contains("GxConfig.T1ScalePct = 0.5;")
			&& code.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && code.Contains("GxConfig.FinalTargetValue = 0;") && code.Contains("GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;") && code.Contains("GxConfig.BreakEven = EBreakEven.Off;")
			&& code.Contains("GxConfig.TrailMode = ETrailMode.None;") && code.Contains("GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;") && code.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;") && code.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;")
			&& code.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);") && code.Contains("GxOrderPrefix = \"AV04\"; createGxOrders();"), "GX configuration, all fields explicit");
		string cb = Between(code, "protected override void CalcBar()", "private void rollReset(");
		int ret1 = cb.IndexOf("return;", StringComparison.Ordinal), ret2 = cb.IndexOf("return;", ret1 + 1, StringComparison.Ordinal);
		int roll = cb.IndexOf("if (rollResetOn(1)) rollReset(pos);", StringComparison.Ordinal), day = cb.IndexOf("m_s.DayReset();", StringComparison.Ordinal), flat = cb.IndexOf("rollFlatten(et);", StringComparison.Ordinal),
			h60 = cb.IndexOf("bool h60 = takeH60();", StringComparison.Ordinal), run = cb.IndexOf("if (h60 && pos != 0) runnerExit();", StringComparison.Ordinal), clear = cb.IndexOf("if (pos == 0 && GxInvalidate) GxInvalidate = false;", StringComparison.Ordinal),
			news = cb.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), xb = cb.IndexOf("exitBar();", StringComparison.Ordinal), sent = cb.IndexOf("if (m_sent) sentCheck(pos);", StringComparison.Ordinal),
			swings = cb.IndexOf("pollSwings();", StringComparison.Ordinal), step = cb.IndexOf("if (h60) m_s.Step();", StringComparison.Ordinal), five = cb.IndexOf("m_s.OnFive(", StringComparison.Ordinal), exp = cb.IndexOf("expirePullbacks();", StringComparison.Ordinal), trig = cb.IndexOf("tryTrigger(day, et, pos);", StringComparison.Ordinal);
		Check(roll > ret1 && (ret2 < 0 || roll < ret2), "rollResetOn(1) on every closed Data1 bar, before any early return");
		Check(roll >= 0 && day > roll && flat > day && h60 > flat && run > h60 && clear > run && news > clear && xb > news && sent > xb && swings > sent && step > swings && five > step && exp > five && trig > exp,
			"intra-bar order: roll reset, day reset, roll flatten, new 60-minute bar + runner flag (before exitBar, no 1-bar delay), GxInvalidate cleared when flat, GxMinutesToNews, exitBar, unfilled check, swings, 60-minute step, 5-minute pullback, expiry, trigger");
		string sc = Between(code, "private void sentCheck(int pos)", "private void pollSwings()");
		Check(sc.Contains("_Av04Rules.SentOutcome(m_sent, pos, GxArmed)") && Regex.IsMatch(sc, @"if \(outcome == 1\)\s*\{\s*exitDisarm\(\);") && sc.Contains("logSkip(\"unfilled\""), "market entry unfilled (GxArmed while flat) -> exitDisarm() + unfilled; filled and closed on the fill bar -> completed trade");
		string rx = Between(code, "private void runnerExit()", "private void sentCheck(");
		Check(rx.Contains("_Av04Rules.RunnerExit(m_side, b.C, av2)") && rx.Contains("double av2 = m_tradeAv.Value;") && rx.Contains("GxInvalidate = true;"), "runner exit: a 60-minute close beyond the trade's AV2 (the copy taken at the entry), through GxInvalidate");
		Check(Between(code, "private bool takeH60()", "private void runnerExit()").Contains("if (m_tradeAvHas) m_tradeAv.Add(h, l, c, v);") && code.Contains("m_tradeAv.CopyFrom(s.Av2); m_tradeAvHas = true;"), "the trade's AV2 is copied at the entry and folded with every new 60-minute bar before the runner check");
		string rf = Between(code, "private void rollFlatten(DateTime et)", "private bool takeH60()");
		Check(rf.Contains("_Av04Rules.SessionsToRoll(tradingDayKey(Bars.Time[0]), RollDates)") && rf.Contains("_Av04Rules.RollFlattenDue(sessionsToRoll, _Av04Rules.RollFlattenSessions, etMinutes, _Av04Rules.RollFlattenEtHHMM)") && rf.Contains("GxInvalidate = true;"), "pre-splice roll flatten through SessionsToRoll / RollFlattenDue and GxInvalidate");
		Check(_Av04Rules.RollFlattenSessions == 1 && _Av04Rules.RollFlattenEtHHMM == 1545, "roll lead 1 session, flatten at 15:45 ET");
		string rr = Between(code, "private void rollReset(int pos)", "private void rollFlatten(");
		Check(rr.Contains("m_s.Roll(Bars.Time[0]);") && rr.Contains("logSkip(\"roll-window\"") && rr.Contains("GxInvalidate = true;"), "rollResetOn(1) drops the structure (roll-window) and flattens a held position as the fallback");
		string tt = Between(code, "private void tryTrigger(", "private void arm(");
		int pBefore = tt.IndexOf("\"before-0945\"", StringComparison.Ordinal), pPos = tt.IndexOf("\"position-open\"", StringComparison.Ordinal), pRoll = tt.IndexOf("\"roll-window\"", StringComparison.Ordinal), pLead = tt.IndexOf("\"roll-lead\"", StringComparison.Ordinal),
			pEv = tt.IndexOf("\"event-blackout\"", StringComparison.Ordinal), pNews = tt.IndexOf("\"news\"", StringComparison.Ordinal), pSide = tt.IndexOf("\"side-off\"", StringComparison.Ordinal);
		Check(pBefore > 0 && pPos > pBefore && pRoll > pPos && pLead > pRoll && pEv > pLead && pNews > pEv && pSide > pNews && tt.Contains("IsRollWindow(day) || rollOn(1)") || code.Contains("IsRollWindow(day) || rollOn(1)"), "trigger gates in order; roll gate IsRollWindow(day) || rollOn(1)");
		foreach (string kept in new[] { "before-0945", "position-open", "roll-window", "roll-lead", "event-blackout", "news" })
		{
			int at = tt.IndexOf("logSkip(\"" + kept + "\"", StringComparison.Ordinal);
			string line = at < 0 ? "" : tt.Substring(at, tt.IndexOf('\n', at) - at);
			Check(at > 0 && !line.Contains("UseSetup") && Regex.IsMatch(tt.Substring(0, at), @"\{\s*$"), "trigger block " + kept + " keeps the attempt (pullback stays live)");
		}
		Check(Regex.IsMatch(tt, @"if \(sideOff\(side\)\) \{ s\.UseSetup\(\); logSkip\(""side-off""") && Regex.IsMatch(tt, @"if \(!entryOpen\(\)\) \{ s\.UseSetup\(\); logSkip\(""entry-expired"""), "side-off and the entry cut-off use the attempt");
		Check(tt.Contains("if (et.TimeOfDay < _Av04Rules.TriggerFrom)") && tt.Contains("if (!IsRthValueBarEt(et)) continue;"), "trigger only on RTH value bars at or after 09:45 ET (a trigger before waits)");
		string arm = Between(code, "private void arm(", "private static double av2Slope(");
		Check(arm.Contains("StopBeyond(side, entry, structural, tick)") && arm.Contains("StopBeyond(side, entry, widened, tick)") && arm.IndexOf("StopBeyond", StringComparison.Ordinal) < arm.IndexOf("proposeSize(side, entry, structural, widened)", StringComparison.Ordinal)
			&& arm.Contains("double widened = _Av04Rules.Widen(side, entry, structural, m_floorTicks * tick);") && arm.Contains("ensureFloor();"), "stop-beyond-entry on the structural and widened stops before the 4-argument proposeSize; floor from the stored m_floorTicks");
		int stAt = arm.IndexOf("!_Av04Rules.StopBeyond(side, entry, structural, tick)", StringComparison.Ordinal), wdAt = arm.IndexOf("!_Av04Rules.StopBeyond(side, entry, widened, tick)", StringComparison.Ordinal), psAt = arm.IndexOf("proposeSize(side, entry, structural, widened)", StringComparison.Ordinal);
		Check(stAt >= 0 && wdAt > stAt && psAt > wdAt && arm.Substring(stAt, psAt - stAt).Contains("logSkip(\"stop-beyond-entry\"") && arm.Substring(stAt, psAt - stAt).Contains("return;"),
			"regression: arm tests the structural stop (then the widened stop) and returns stop-beyond-entry before proposeSize");
		Check(Regex.Matches(arm, @"s\.UseSetup\(\);").Count >= 3 && arm.Contains("m_sent = true;") && arm.Contains("entry = Bars.Close[0]"), "stop-beyond-entry, size-0 and the entry use the attempt; planned entry = Bars.Close[0]; m_sent set");
		Check(Between(code, "private void expirePullbacks()", "private void logEvents()").Contains("logSkip(\"entry-expired\""), "a live pullback expires at the entry cut-off (entry-expired)");
		Check(code.Contains(@"hh\:mm") && code.Contains("CultureInfo.InvariantCulture") && code.IndexOf("$" + (char)34) < 0, "escaped colon in TimeSpan format; no interpolated strings");
		Check(src.Contains("// Chart: Data1 = 1-minute. Data2 = 60-minute (swings, AV1 / AV2, ATR60). Data3 = 1-day (ADV20, AdvDataStream)."), "header section 8 chart line");
		Check(src.Contains("Hold up to 5 sessions (MaxHoldDays is 4 sessions after the entry session)") && Regex.IsMatch(src, @"// Exit orders:[^\n]*Hold up to 5 sessions"), "header // Exit orders: line names the 5-session hold");
		Check(src.Contains("// Input: NoEntryMinutesBeforeFlat") && src.Contains("// Default: 25 minutes"), "header NoEntryMinutesBeforeFlat block");
		Check(src.Contains("// Engine settings enabled: RollDetection = Table (the CME roll-date table"), "header engine settings line");
		for (int i = 1; i <= 22; i++) Check(src.Contains("// ## " + i + ". "), "header section " + i);
		Check(!src.Contains("// Range: —") && !src.Contains("—"), "header ranges are explicit; no em dash");
		foreach (string input in new[] { "Side", "PivotN", "TestAtrLong / TestAtrShort", "AccelBars", "PullbackAtrLong / PullbackAtrShort", "FailAtrLong / FailAtrShort", "StopAtrLong / StopAtrShort", "T1RLong / T1RShort", "MaxHoldSessions", "NewsExitMinutes", "NoEntryMinutesBeforeFlat" })
		{
			string blk = Between(src, "// Input: " + input + "\n", "\n//\n");
			Check(blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: "), "header section 17: 7 fields for " + input);
		}
		foreach (string key in new[] { "warmup", "sequence-broken", "av2-young", "filter-failed", "pullback-failed", "entry-expired", "stop-beyond-entry", "size-0", "side-off", "roll-window", "roll-lead", "event-blackout", "news", "before-0945", "position-open", "unfilled", "no-acceleration" })
			Check(src.Contains("\"" + key + "\""), "skip key " + key);
		Check(code.Contains("proposeSize(side, entry, structural, widened)") && code.Contains("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));") && Regex.IsMatch(code, @"protected override void StartCalc\(\)\s*\{\s*sizerNeeds\("), "sizerNeeds first in StartCalc; 4-argument proposeSize");
		Check(code.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && code.Contains("Side = ESide.Both; PivotN = 3; AccelBars = 10;"), "nested ESide default Both; PivotN 3; AccelBars 10");
		Check(code.Contains("TestAtrLong = 0.25; TestAtrShort = 0.25;") && code.Contains("PullbackAtrLong = 0.15; PullbackAtrShort = 0.15;") && code.Contains("FailAtrLong = 0.10; FailAtrShort = 0.10;") && code.Contains("StopAtrLong = 0.25; StopAtrShort = 0.25;") && code.Contains("T1RLong = 1.0; T1RShort = 1.0;")
			&& code.Contains("NewsExitMinutes = 0; NoEntryMinutesBeforeFlat = 25;"), "Long / Short pair defaults per section 8.1");
		Check(code.Contains("DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);"), "DVP journals at Verbose");
		// risk$ on every skip line logged after the stop exists (spec 47 section 9: reason, risk$ when a stop exists, and the cap or rule).
		string armR = Between(code, "private void arm(", "private static double av2Slope(");
		int riskAt = armR.IndexOf("string risk = \" risk$/ct(\" + _Av04Rules.Num(Math.Abs(entry - widened) * bpv()) + \")\";", StringComparison.Ordinal);
		Check(riskAt >= 0 && riskAt > armR.IndexOf("double widened = _Av04Rules.Widen(", StringComparison.Ordinal) && riskAt < armR.IndexOf("StopBeyond(", StringComparison.Ordinal), "arm computes risk$/ct from the planned entry and the widened stop once the stop exists");
		foreach (string key in new[] { "stop-beyond-entry", "size-0", "plan-rejected" })
		{
			int at = armR.IndexOf("logSkip(\"" + key + "\"", StringComparison.Ordinal);
			string line = at < 0 ? "" : armR.Substring(at, armR.IndexOf('\n', at) - at);
			Check(at > riskAt && (line.Contains("risk$/ct(") || line.Contains(" + risk +")), "post-stop skip " + key + " carries risk$/ct");
		}
		string sentR = Between(code, "private void sentCheck(", "private void pollSwings(");
		Check(armR.Contains("m_sent = true; m_sentRisk = Math.Abs(entry - widened) * bpv();") && sentR.Contains("logSkip(\"unfilled\"") && sentR.Contains("risk$/ct(\" + _Av04Rules.Num(m_sentRisk)"), "unfilled (after the sent entry's stop exists) carries risk$/ct from the arm");
		string ttR = Between(code, "private void tryTrigger(", "private void arm(");
		foreach (string key in new[] { "before-0945", "position-open", "roll-window", "roll-lead", "event-blackout", "news", "entry-expired", "side-off" })
		{
			int at = ttR.IndexOf("logSkip(\"" + key + "\"", StringComparison.Ordinal);
			Check(at > 0 && !ttR.Substring(at, ttR.IndexOf('\n', at) - at).Contains("risk$"), "trigger gate " + key + " runs before the stop exists (no risk$ required)");
		}
	}
}
