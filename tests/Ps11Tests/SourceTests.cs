using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring (spec 43 section 12). Paths are relative to tests/Ps11Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Ps11.cs"));
		string code = Regex.Replace(src, @"//[^\n]*", "");
		int iIf = code.IndexOf("#if !PS11_OFFMC", StringComparison.Ordinal), iRules = code.IndexOf("internal static class _Ps11Rules", StringComparison.Ordinal), iBk = code.IndexOf("internal sealed class _Ps11Book", StringComparison.Ordinal), iCls = code.IndexOf("public class _PS_11_UnratifiedNewExtreme", StringComparison.Ordinal);
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iBk > 0 && iBk < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _Ps11Rules / _Ps11Book outside #if !PS11_OFFMC, the strategy inside it");
		Check(code.Contains("[IOGMode(IOGMode.Disabled)]") && code.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "IOG disabled; PortfolioFamily = PS");
		Check(!Regex.IsMatch(code, @"\bsandboxBook\(|\bRestingEntry\b|\bhostGate\(|\bhonorExit\(|RangeProfileAfter\(|averageTrueRange\(|logMissingData\(|\bm_poc60\b") && !code.Contains("EEntryGate Gate") && !code.Contains("ExitMode"),
			"port's Gate / ExitMode / hostGate / honorExit / sandboxBook / RestingEntry / RangeProfileAfter / 1-minute ATR / Data2 guard / m_poc60 dropped");
		Check(!code.Contains("IsRth()") && !code.Contains("NeedsDaily") && code.Contains("RthProfile()"), "RTH by ET close time (no IsRth()); developing Own RTH profile; NeedsDaily not set");
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && !code.Contains("requireCostFloor("), "cost floor resolved once per run through optionalCostFloor(1)");
		Check(Between(code, "private void resetRun()", "private void resetTrade()").Contains("m_floorResolved = false;"), "m_floorResolved reset in resetRun");
		Check(Regex.IsMatch(code, @"sizerNeeds\(SizerInputs\.Of\(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream\)\);"), "sizerNeeds in StartCalc");
		Check(code.Contains("proposeSize(side, trigger, structural, widened)") && code.Contains("proposeSize(m_book.PSide, m_book.Trigger, m_book.Structural, m_book.Widened)"), "4-argument proposeSize at the arm and while pending");
		string cb = Between(code, "protected override void CalcBar()", "private bool m_rthFive;");
		int roll = cb.IndexOf("if (rollResetOn(1)) m_book.RollReset();", StringComparison.Ordinal), nd = cb.IndexOf("m_book.NewDay(day);", StringComparison.Ordinal);
		int xb = cb.IndexOf("exitBar();", StringComparison.Ordinal), pend = cb.IndexOf("m_book.Pending(b);", StringComparison.Ordinal), five = cb.IndexOf("bool five = stepBuckets(et);", StringComparison.Ordinal), setup = cb.IndexOf("m_book.SetupWithSize(b, sizeFor);", StringComparison.Ordinal);
		Check(roll >= 0 && nd > roll && xb > nd && pend > xb && five > xb && setup > pend, "intra-bar order: rollResetOn(1), day reset, exitBar(), pending-stop lifecycle, setup");
		Check(cb.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal) < xb && cb.Contains("else if (GxInvalidate) GxInvalidate = false;"), "GxMinutesToNews and GxInvalidate cleared when flat before exitBar()");
		string pendBody = Between(code, "public void Pending(_Ps11Bar b)", "public bool PendingSize(int q)");
		Check(pendBody.Contains("if (_Ps11Rules.SameBarFillExit(Armed, b.GxArmed, b.Position))") && pendBody.IndexOf("SameBarFillExit", StringComparison.Ordinal) < pendBody.IndexOf("Act |= _Ps11Act.Send;", StringComparison.Ordinal),
			"same-bar fill and stop-out checked first in the pending lifecycle, which runs after exitBar()");
		Check(pendBody.Contains("AttemptUsed = true; ClearPending(); ClearSetups();"), "same-bar fill and stop-out consumes the attempt and clears the setup");
		Check(Between(code, "private void applyDisarm()", "private void flush()").Contains("if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();"), "cancel paths disarm GX while flat");
		Check(code.Contains("Act |= _Ps11Act.Disarm;"), "cancel paths request the disarm");
		Check(code.Contains("rollResetOn(1)") && code.Contains("IsRollWindow(day) || rollOn(1)"), "rollResetOn(1) and the roll-window gate");
		Check(code.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1;"), "event calendar enabled in Create()");
		Check(code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "entryOpen() exact form");
		Check(code.Contains("(entryOpen() ? m_le : null)?.Send(m_book.Trigger, q);") && code.Contains("(entryOpen() ? m_se : null)?.Send(m_book.Trigger, q);"), "entries sent only through entryOpen()");
		foreach (string o in new[] { "PS11SE\", EOrderAction.SellShort", "PS11LE\", EOrderAction.Buy" }) Check(code.Contains("Contracts.UserSpecified, \"" + o + ")"), "order " + o + " Contracts.UserSpecified");
		Check(Count(code, "OrderCreator.") == 2 && code.Contains("GxOrderPrefix = \"PS11\"; createGxOrders();"), "two entry stops; GX creates the exits");
		Check(code.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && code.Contains("GxConfig.BreakEven = EBreakEven.Off;") && code.Contains("GxConfig.FlatByHHMM = -1;") && code.Contains("mkt.BarMinutes = barMinutes(1);"), "GX SingleTarget Points, BreakEven Off, FlatBy -1, Data1 minutes");
		Check(!code.Contains("[Obsolete") && !code.Contains("Enum.Parse") && !code.Contains("GetMethod(") && !Regex.IsMatch(code, @"\$\"""), "no Obsolete, no Enum.Parse / reflection, no interpolated strings");
		Check(code.Contains("Side = ESide.Both; StallWindow = EStallWindow.Sixty; ControlArm = EControlArm.Off;") && code.Contains("ExtensionAtrLong = 1.5; ExtensionAtrShort = 1.5;") && code.Contains("RiskPct = _PortSize.RiskPctDefault;"), "defaults: Side Both, StallWindow Sixty, ControlArm Off, extension 1.5");
		foreach (string k in new[] { "warmup", "no-profile", "not-extended", "poc-following", "trigger-passed", "stop-beyond-entry", "no-target", "size-0", "side-off", "lh-broken", "hl-broken", "new-extreme", "ambiguous-signal", "entry-expired", "roll-window", "event-blackout", "news", "entry-cutoff", "position-open", "attempt-used", "same-bar-exit" })
			Check(code.Contains("\"" + k + "\"") || code.Contains("\"" + k + "|"), "skip reason " + k + " present");
		Check(src.Contains("// Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, AdvDataStream)."), "header section 8 chart line");
		foreach (string inp in new[] { "Side", "StallWindow", "ControlArm", "ExtensionAtrLong / ExtensionAtrShort", "NewsExitMinutes", "NoEntryMinutesBeforeFlat", "SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream" })
		{
			int hi = src.IndexOf("// Input: " + inp + "\n", StringComparison.Ordinal);
			string blk = hi < 0 ? "" : src.Substring(hi, Math.Min(1600, src.Length - hi));
			int nx = blk.IndexOf("\n//\n", StringComparison.Ordinal); if (nx > 0) blk = blk.Substring(0, nx);
			Check(hi >= 0 && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"), "header section 17 documents " + inp);
		}
	}
}
