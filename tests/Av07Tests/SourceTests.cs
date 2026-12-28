using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring (cost floor, StartCalc order, header, typed APIs, intra-bar order,
// pending-stop lifecycle, entry path, GX wiring). Paths are relative to tests/Av07Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Av07.cs"));
		string code = Regex.Replace(src, @"//[^\n]*", "");
		int iIf = code.IndexOf("#if !AV07_OFFMC", StringComparison.Ordinal), iRules = code.IndexOf("internal static class _Av07Rules", StringComparison.Ordinal),
			iSet = code.IndexOf("internal sealed class _Av07Setup", StringComparison.Ordinal), iCls = code.IndexOf("public class _AV_07_ClimaxVolumeBar : _VolumeProfileFuturesBase", StringComparison.Ordinal);
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iSet > 0 && iSet < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _Av07Rules / _Av07Setup outside #if !AV07_OFFMC, the strategy inside it");
		Check(src.Contains("// Rules version: specs/strategies/44-av-07-climax-volume-bar-avwap.md Rev 1.2"), "header names spec 44 Rev 1.2");
		Check(code.Contains("[IOGMode(IOGMode.Disabled)]") && code.Contains("protected override string PortfolioFamily { get { return \"AV\"; } }"), "IOG disabled; PortfolioFamily = AV");
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Between(code, "private void resetRun()", "private void resetTrade()").Contains("m_floorResolved = false;"), "cost floor once per run, reset in resetRun");
		Check(code.Contains("throw new ArgumentException(\"_AV_07_ClimaxVolumeBar: invalid inputs"), "invalid inputs log Error and throw");
		Check(code.Contains("\"AV07LE\", EOrderAction.Buy") && code.Contains("\"AV07SE\", EOrderAction.SellShort") && code.Contains("OrderCreator.Stop(") && !code.Contains("OrderCreator.MarketNextBar("), "stop entries AV07LE / AV07SE");
		Check(code.Contains("(entryOpen() ? m_le : null)?.Send(m_pTrigger, q);") && code.Contains("(entryOpen() ? m_se : null)?.Send(m_pTrigger, q);") && code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "entries only through entryOpen()");
		Check(!Regex.IsMatch(code, @"\bsandboxBook\(|\bRestingEntry\b|hostGate|entryCutoff\(\)|\bsized\(|\bwiden\(|\blbBar\b|requireRing|\bGate\b|ExitMode") && !code.Contains("IsRth()") && !code.Contains("Enum.Parse") && !code.Contains("[Obsolete") && !code.Contains("logMissingData("), "port gate / book / helpers dropped; no IsRth(), Enum.Parse, Obsolete, Data2 guard");
		Check(!code.Contains("NeedsDaily") && !code.Contains("TodMetrics") && !code.Contains("AvwapEvents"), "NeedsDaily / TodMetrics / AvwapEvents not set");
		Check(code.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;") && code.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1;"), "roll table and event calendar");
		Check(code.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && code.Contains("GxConfig.FlatByHHMM = -1;") && code.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && code.Contains("GxConfig.BreakEven = EBreakEven.Off;") && code.Contains("mkt.BarMinutes = barMinutes(1);"), "GX configuration");
		string cb = Between(code, "protected override void CalcBar()", "private void buildBars()");
		int roll = cb.IndexOf("rollResetOn(1)", StringComparison.Ordinal), day = cb.IndexOf("m_st.BeginDay(", StringComparison.Ordinal), xb = cb.IndexOf("exitBar();", StringComparison.Ordinal), same = cb.IndexOf("if (m_armed && !GxArmed)", StringComparison.Ordinal), news = cb.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal);
		Check(roll >= 0 && day > roll && xb > day && news >= 0 && news < xb && same > xb, "intra-bar order: roll reset, day reset, exitBar, same-bar fill-and-exit check after exitBar");
		string cancel = Between(code, "private void cancelPending(", "private void configureGx(");
		Check(cancel.Contains("exitDisarm()"), "every cancel path disarms GX while flat");
		Check(code.Contains("cancelPending(\"entry-expired\""), "pending stop cancelled at the cut-off");
		Check(code.Contains("IsRollWindow(day) || rollOn(1)"), "roll gate");
		Check(code.Contains(@"hh\:mm") && code.Contains("CultureInfo.InvariantCulture") && code.IndexOf("$" + (char)34) < 0, "escaped colon in TimeSpan format; no interpolated strings");
		Check(src.Contains("// Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, AdvDataStream)."), "header section 8 chart line");
		for (int i = 1; i <= 22; i++) Check(src.Contains("// ## " + i + ". "), "header section " + i);
		Check(!src.Contains("// Range: —"), "header ranges are explicit");
		Check(code.Contains("StopBeyond(side, trigger, structural, tick)") && code.Contains("StopBeyond(side, trigger, widened, tick)"), "tryArm checks StopBeyond on both structural and widened stops before proposeSize");
		foreach (string key in new[] { "warmup", "ambiguous-climax", "news-climax", "climax-ignored", "back-through-avwap", "hl-broken", "lh-broken", "trigger-passed", "stop-beyond-entry", "no-target", "size-0", "side-off", "entry-expired", "roll-window", "event-blackout", "news", "before-0945", "entry-cutoff", "position-open", "attempt-used" })
			Check(src.Contains("\"" + key + "\""), "skip key " + key);
		Check(code.Contains("proposeSize(side, trigger, structural, widened)") && code.Contains("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));"), "4-argument proposeSize and sizerNeeds");
		Check(code.Contains("public enum ESide { Both, LongOnly, ShortOnly }"), "nested ESide");
	}
}
