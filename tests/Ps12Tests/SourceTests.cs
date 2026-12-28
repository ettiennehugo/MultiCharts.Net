using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring (spec 38 section 12). Paths are relative to tests/Ps12Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Ps12.cs"));
		string code = Regex.Replace(src, @"//[^\n]*", "");
		int iIf = code.IndexOf("#if !PS12_OFFMC", StringComparison.Ordinal), iRules = code.IndexOf("internal static class _PS12Rules", StringComparison.Ordinal), iBk = code.IndexOf("internal sealed class _PS12Book", StringComparison.Ordinal), iCls = code.IndexOf("public class _PS_12_TrendClusterPullback", StringComparison.Ordinal);
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iBk > 0 && iBk < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _PS12Rules / _PS12Book outside #if !PS12_OFFMC, the strategy inside it");
		Check(code.Contains("[IOGMode(IOGMode.Disabled)]") && code.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "IOG disabled; PortfolioFamily = PS");
		Check(!code.Contains("Ps12Config") && !code.Contains("sandboxBook(") && !code.Contains("RestingEntry") && !code.Contains("m_lxStp") && !code.Contains("m_lxLmt") && !code.Contains("sendExits"), "port's Ps12Config, sandboxBook / RestingEntry and host exit orders dropped");
		Check(!code.Contains("HasBidAsk") && !code.Contains("IsRth()") && !code.Contains("averageTrueRange("), "cluster on total row volume (no HasBidAsk); no IsRth(); closed-bar ATR loop");
		Check(!Regex.IsMatch(code, @"PriceActionConfig\.enabled\s*=\s*true") && code.Contains("role = \"trend60\"") && code.Contains("PriceActionFor(Ds60, \"trend60\")"), "only the 60-minute trend60 engine on Data3 (G6)");
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && !code.Contains("requireCostFloor("), "cost floor resolved once per run through optionalCostFloor(1)");
		Check(Between(code, "private void resetRun()", "private void resetTrade()").Contains("m_floorResolved = false;"), "m_floorResolved reset in resetRun");
		Check(Regex.IsMatch(code, @"sizerNeeds\(SizerInputs\.Of\(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream\)\);[^;]*?(\n|.)*base\.StartCalc"), "sizerNeeds first in StartCalc");
		Check(code.StartsWith("// ## 1. Identity", StringComparison.Ordinal) || src.StartsWith("// ## 1. Identity", StringComparison.Ordinal), "header starts with section 1");
		string cb = Between(code, "protected override void CalcBar()", "private void syncBook()");
		int life = cb.IndexOf("m_bk.Step(b, sizeFor, planFor);", StringComparison.Ordinal), xb = cb.IndexOf("exitBar();", StringComparison.Ordinal), guard = cb.IndexOf("logMissingData(\"Data2 or Data3\")", StringComparison.Ordinal);
		Check(life >= 0 && xb > life && guard > xb, "pending-limit lifecycle before exitBar(); Data2 or Data3 guard after exitBar()");
		// Analyst audit of #295: same-bar fill and stop-out, judged after exitBar() where GX drops the arm.
		int xbAll = cb.IndexOf("exitBar();", StringComparison.Ordinal);
		int defer = cb.IndexOf("m_deferTouch = m_bk.State == _PS12Book.Pending && m_bk.Working && _PS12Rules.Touched(m_bk.Side, b.High, b.Low, m_bk.Cluster);", StringComparison.Ordinal);
		int skipPend = cb.IndexOf("if (pend && !m_deferTouch) { m_bk.Step(b, sizeFor, planFor); act(b); }", StringComparison.Ordinal);
		int limRt = cb.IndexOf("limitRoundTrip = true;", StringComparison.Ordinal);
		int limFill = cb.IndexOf("m_bk.Filled(); m_bk.Exited();", StringComparison.Ordinal);
		int mkt = cb.IndexOf("if (m_bk.MarketSent && pos == 0)", StringComparison.Ordinal);
		int mktRt = cb.IndexOf("m_bk.AttemptUsed = true; m_bk.ClearCluster();", StringComparison.Ordinal);
		Check(defer >= 0 && defer < xbAll && skipPend > defer && skipPend < xbAll, "a working limit's touch is deferred past exitBar() (not judged as touch-unfilled before it)");
		Check(limRt > xbAll && limFill > limRt && limFill > xbAll, "primary limit same-bar fill and stop-out (!GxArmed) is handled after exitBar() and consumes the attempt");
		Check(cb.Contains("if (limitRoundTrip) return;"), "primary limit same-bar fill and stop-out returns before the setup (no resend, no new setup)");
		Check(mkt > xbAll && mktRt > mkt && cb.IndexOf("if (!GxArmed)", mkt, StringComparison.Ordinal) < mktRt, "HL / LH market same-bar fill and stop-out (!GxArmed) consumes the attempt after exitBar()");
		Check(!cb.Contains("sameBarRoundTrip = pos == 0"), "the old pre-exitBar same-bar check is gone");
		Check(cb.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal) < xb && cb.Contains("else if (GxInvalidate) GxInvalidate = false;"), "GxMinutesToNews and GxInvalidate cleared when flat before exitBar()");
		Check(cb.Contains("rollResetOn(1)") && code.Contains("IsRollWindow(day) || rollOn(1)"), "rollResetOn(1) and the roll-window gate");
		Check(code.Contains("HtfClosedIndex(Ds30, 0)") && code.Contains("i0 + _PS12Rules.AtrLength"), "closed Data2 bar reads through HtfClosedIndex (G3 / R4)");
		Check(code.Contains("lb.High - lb.Low"), "pause range from the closed ladder bar (G3)");
		Check(code.Contains("BarLadders.htfStreams = new[] { Ds30 }") && code.Contains("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;"), "BarLadders on Data2; Own RTH profiles");
		Check(code.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1;"), "event calendar enabled in Create()");
		Check(code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "entryOpen() exact form");
		foreach (string o in new[] { "PS12LE", "PS12SE", "PS12HLE", "PS12HSE" }) Check(code.Contains("Contracts.UserSpecified, \"" + o + "\""), "order " + o + " Contracts.UserSpecified");
		Check(Count(code, "OrderCreator.") == 4 && code.Contains("GxOrderPrefix = \"PS12\"; createGxOrders();"), "four entry orders; GX creates the exits");
		Check(!code.Contains("[Obsolete") && !code.Contains("Enum.Parse") && !code.Contains("GetMethod(") && !Regex.IsMatch(code, @"\$\"""), "no Obsolete, no Enum.Parse / reflection, no interpolated strings");
		Check(code.Contains("Side = ESide.Both; EntryMode = EEntryMode.Limit;") && code.Contains("RiskPct = _PortSize.RiskPctDefault;"), "defaults: Side Both, EntryMode Limit, RiskPct default");
		foreach (string k in new[] { "warmup", "touched-early", "touch-unfilled", "touch-while-paused", "trigger-passed", "trend-lost", "hl-lower-low", "lh-higher-high", "hl-expired", "touch-while-size-0", "no-target", "stop-beyond-entry", "roll-window", "news", "event-blackout", "side-off", "size-0", "attempt-used", "entry-cutoff" })
			Check(code.Contains("\"" + k + "\"") || code.Contains("\"" + k + "|") || src.Contains(k), "skip reason " + k + " present");
		Check(src.Contains("// Chart: Data1 = 1-minute. Data2 = 30-minute. Data3 = 60-minute. Data4 = 1-day."), "header section 8 chart line");
		foreach (string inp in new[] { "Side", "EntryMode", "ClusterMultLong / ClusterMultShort", "PauseAtrLong / PauseAtrShort", "DeltaTicksLong / DeltaTicksShort", "ValidCloses", "CompositeSessions", "NewsExitMinutes", "NoEntryMinutesBeforeFlat", "SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream" })
		{
			int hi = src.IndexOf("// Input: " + inp + "\n", StringComparison.Ordinal);
			string blk = hi < 0 ? "" : src.Substring(hi, Math.Min(1600, src.Length - hi));
			int nx = blk.IndexOf("\n//\n", StringComparison.Ordinal); if (nx > 0) blk = blk.Substring(0, nx);
			Check(hi >= 0 && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"), "header section 17 documents " + inp);
		}
	}
}
