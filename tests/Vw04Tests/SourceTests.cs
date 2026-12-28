using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring (spec 45 section 12). Paths are relative to tests/Vw04Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Vw04.cs"));
		string code = Regex.Replace(src, @"//[^\n]*", "");
		int iIf = code.IndexOf("#if !VW04_OFFMC", StringComparison.Ordinal), iRules = code.IndexOf("internal static class _Vw04Rules", StringComparison.Ordinal), iBk = code.IndexOf("internal sealed class _Vw04Book", StringComparison.Ordinal), iCls = code.IndexOf("public class _VW_04_FailedVWAPDefence", StringComparison.Ordinal);
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iBk > 0 && iBk < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _Vw04Rules / _Vw04Book outside #if !VW04_OFFMC, the strategy inside it");
		Check(code.Contains("[IOGMode(IOGMode.Disabled)]") && code.Contains("public class _VW_04_FailedVWAPDefence : _VolumeProfileFuturesBase") && code.Contains("protected override string PortfolioFamily { get { return \"VW\"; } }"), "rebuilt in place on _VolumeProfileFuturesBase; IOG disabled; PortfolioFamily = VW");
		Check(!Regex.IsMatch(code, @"\bsandboxBook\(|\bm_resting\b|\bRestingEntry\b|\bhostGate\(|\bhonorExit\(|\bentryCutoff\(|\bentryGateNeeds\b|\bsized\(|\bwiden\(|\blbBar\(|\brequireRing\(|logMissingData\(|IsExist\(") && !code.Contains("EEntryGate Gate") && !code.Contains("ExitMode"),
			"port's Gate / ExitMode / entryGateNeeds / hostGate / entryCutoff / honorExit / sandboxBook / m_resting / sized / widen / lbBar / requireRing / Data2 guard dropped");
		Check(!code.Contains("CurrentVwap1") && !code.Contains("CurrentVwapSigma1") && !code.Contains("Vwap1Type"), "no CurrentVwap1 / Vwap1Type: the local RTH VWAP (RthLocal)");
		Check(!code.Contains("IsRth()") && !code.Contains("NeedsDaily") && code.Contains("RthProfile()") && code.Contains("if (IsRthValueBarEt(et)) m_vwap.Add(Bars.High[0], Bars.Low[0], Bars.Close[0], Bars.Volume[0]);"), "RTH by ET close time (no IsRth()); VWAP from RTH value bars; developing Own RTH profile; NeedsDaily not set");
		Check(code.Contains("if (m_book.NewDay(day)) m_vwap.Reset();"), "the VWAP sums reset at the day reset");
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && !code.Contains("requireCostFloor("), "cost floor resolved once per run through optionalCostFloor(1)");
		Check(Between(code, "private void resetRun()", "private void resetTrade()").Contains("m_floorResolved = false;") && Regex.IsMatch(code, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "m_floorResolved reset in resetRun; ensureFloor at startup");
		Check(Regex.IsMatch(Between(code, "protected override void StartCalc()", "private void resetRun()"), @"StartCalc\(\)\s*\{\s*sizerNeeds\(SizerInputs\.Of\(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream\)\);"), "sizerNeeds first in StartCalc");
		Check(code.Contains("proposeSize(side, trigger, structural, widened)") && code.Contains("proposeSize(m_book.PSide, m_book.Trigger, m_book.Structural, m_book.Widened)"), "4-argument proposeSize at the arm and while pending");
		string cb = Between(code, "protected override void CalcBar()", "private bool m_rthFive;");
		int st = cb.IndexOf("if (Bars.Status != EBarState.Close) return;", StringComparison.Ordinal), roll = cb.IndexOf("if (rollResetOn(1)) m_book.RollReset();", StringComparison.Ordinal), nd = cb.IndexOf("if (m_book.NewDay(day)) m_vwap.Reset();", StringComparison.Ordinal);
		int xb = cb.IndexOf("exitBar();", StringComparison.Ordinal), five = cb.IndexOf("bool five = stepBars(et);", StringComparison.Ordinal), pend = cb.IndexOf("m_book.Pending(b);", StringComparison.Ordinal), setup = cb.IndexOf("m_book.Setup(b, sizeFor);", StringComparison.Ordinal);
		int firstRet = cb.IndexOf("return;", st + "if (Bars.Status != EBarState.Close) return;".Length, StringComparison.Ordinal);
		Check(st >= 0 && roll > st && roll < firstRet && nd > roll && xb > nd && five > xb && pend > five && setup > pend, "intra-bar order: rollResetOn(1) before any early return, day reset, exitBar(), built bars, pending-stop lifecycle, setup");
		Check(cb.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal) < xb && cb.Contains("else if (GxInvalidate) GxInvalidate = false;"), "GxMinutesToNews and GxInvalidate cleared when flat before exitBar()");
		string pendBody = Between(code, "public void Pending(_Vw04Bar b)", "public bool PendingSize(int q)");
		Check(pendBody.Contains("if (_Vw04Rules.SameBarFillExit(Armed, b.GxArmed, b.Position))") && pendBody.IndexOf("SameBarFillExit", StringComparison.Ordinal) < pendBody.IndexOf("Act |= _Vw04Act.Send;", StringComparison.Ordinal),
			"same-bar fill and stop-out checked first in the pending lifecycle, which runs after exitBar()");
		Check(pendBody.Contains("AttemptUsed = true; ClearPending(); ClearSetup();") && pendBody.Contains("if (!b.EntryOpen) { cancel(\"entry-expired\"") && pendBody.Contains("if (!_Vw04Rules.ResendWindow(b.RthValueBar)) return;"), "same-bar fill uses the attempt; cut-off cancel; RTH resend gate");
		Check(Between(code, "private void cancel(string key, string detail)", "public void Pending(").Contains("Act |= _Vw04Act.Disarm;") && Between(code, "public bool NewDay(DateTime day)", "public void RollReset()").Contains("Act |= _Vw04Act.Disarm;"), "cancel helper and the day reset request the disarm");
		// Logging follow-up: every pending-stop skip / cancel after the stop is frozen at the arm carries risk$ from the frozen trigger and widened stop.
		Check(code.Contains("private string pendingRisk() { return \" risk$(\" + _Vw04Rules.Num(Math.Abs(Trigger - Widened) * PBpv) + \"/contract)\"; }") && code.Contains("PLhLow = lhLow; PBpv = b.Bpv;"), "pendingRisk(): risk$ from the frozen trigger and widened stop, Bpv kept at the arm");
		Check(Between(code, "private void cancel(string key, string detail)", "public void Pending(").Contains("ev(\"I\", key, detail + pendingRisk());"), "cancel helper (lh-broken / hl-broken, back-above / back-below-vwap, roll-window, entry-expired, trigger-passed, size-0, plan-rejected) appends risk$");
		Check(Between(code, "public bool NewDay(DateTime day)", "public void RollReset()").Contains("cancelled at the day reset\" + pendingRisk())"), "day-reset entry-expired cancel appends risk$");
		string rollBody = Between(code, "public void RollReset()", "public void Filled()");
		Check(rollBody.Contains("string risk = Armed ? pendingRisk() : \"\";") && rollBody.IndexOf("pendingRisk()", StringComparison.Ordinal) < rollBody.IndexOf("ClearPending();", StringComparison.Ordinal) && rollBody.Contains("LH / HL cleared\" + risk);"), "roll-reset cancel appends risk$ from the frozen stop, read before ClearPending");
		Check(Between(code, "private void applyDisarm()", "private void flush()").Contains("if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();"), "cancel paths disarm GX while flat");
		Check(code.Contains("rollResetOn(1)") && code.Contains("IsRollWindow(day) || rollOn(1)") && code.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;") && code.Contains("if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;"), "rollResetOn(1), roll-window gate, Table from the profile (Off on non-futures)");
		Check(code.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"), "event calendar enabled in Create()");
		Check(Regex.Matches(code, @"DevelopingSource = EDevelopingSource\.Own; OwnProfileWindow = EOwnProfileWindow\.Rth;").Count == 2 && code.IndexOf("OwnProfileWindow = EOwnProfileWindow.Rth;", code.IndexOf("protected override void StartCalc()", StringComparison.Ordinal), StringComparison.Ordinal) < code.IndexOf("base.StartCalc();", StringComparison.Ordinal), "developing Own RTH profile set in Create() and before base.StartCalc()");
		Check(code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "entryOpen() exact form");
		Check(code.Contains("(entryOpen() ? m_le : null)?.Send(m_book.Trigger, q);") && code.Contains("(entryOpen() ? m_se : null)?.Send(m_book.Trigger, q);") && Count(code, ".Send(") == 2, "entries sent only through entryOpen()");
		foreach (string o in new[] { "VW04SE\", EOrderAction.SellShort", "VW04LE\", EOrderAction.Buy" }) Check(code.Contains("OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, \"" + o + "))"), "stop order " + o + " Contracts.UserSpecified");
		Check(Count(code, "OrderCreator.") == 2 && code.Contains("GxOrderPrefix = \"VW04\"; createGxOrders();") && !code.Contains("sendExits"), "two entry stops; GX creates the exits");
		Check(code.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && code.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && code.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && code.Contains("GxConfig.BreakEven = EBreakEven.Off;")
			&& code.Contains("GxConfig.TrailMode = ETrailMode.None;") && code.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && code.Contains("GxConfig.FlatByHHMM = -1;") && code.Contains("GxConfig.MaxHoldDays = 0;") && code.Contains("GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;")
			&& code.Contains("GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;") && code.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;") && code.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);"), "GX configuration explicit (spec 45 section 5)");
		Check(!code.Contains("[Obsolete") && !code.Contains("Enum.Parse") && !code.Contains("GetMethod(") && !code.Contains("GetProperty(") && !Regex.IsMatch(code, @"\$\""") && !code.Contains("??="), "no Obsolete, no Enum.Parse / reflection, no interpolated strings, no C# 8 syntax");
		Check(code.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && code.Contains("public enum EVw04Target { IbExtreme, OneSigma }") && !Regex.IsMatch(code, @"enum\s+ETargetMode"), "nested ESide and EVw04Target (never named ETargetMode)");
		Check(code.Contains("Side = ESide.Both;") && code.Contains("AcceptClosesLong = 2; AcceptClosesShort = 2;") && code.Contains("AcceptSigmaLong = 0.25; AcceptSigmaShort = 0.25;") && code.Contains("StopSigmaLong = 0.5; StopSigmaShort = 0.5;")
			&& code.Contains("TargetLong = EVw04Target.IbExtreme; TargetShort = EVw04Target.IbExtreme;") && code.Contains("NewsExitMinutes = 0;") && code.Contains("NoEntryMinutesBeforeFlat = 25;") && code.Contains("RiskPct = _PortSize.RiskPctDefault;"), "constructor defaults as spec 45 section 8.1");
		Check(code.Contains("throw new ArgumentException(\"_VW_04_FailedVWAPDefence: invalid inputs") && code.Contains("trace(ETraceLevel.Error, ID + \" Error: invalid inputs"), "invalid inputs log an Error and throw");
		Check(Regex.IsMatch(code, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)"), "TimeSpan formatted hh\\:mm invariant");
		foreach (string k in new[] { "warmup", "no-profile", "no-trend", "back-above-vwap", "back-below-vwap", "lh-broken", "hl-broken", "trigger-passed", "no-ib", "stop-beyond-entry", "no-target", "size-0", "side-off", "entry-expired", "roll-window", "event-blackout", "news", "entry-cutoff", "position-open", "attempt-used" })
			Check(code.Contains("\"" + k + "\""), "skip reason " + k + " present");
		Check(code.Contains("else logSkip(key, detail);"), "skip lines go through logSkip (rate-limited)");
		{
			string arm = Between(code, "private void tryArm(_Vw04Bar b", "private void consume()");
			int armSt = arm.IndexOf("StopOk(side, trigger, structural, tick)", StringComparison.Ordinal), wd = arm.IndexOf("StopOk(side, trigger, widened, tick)", StringComparison.Ordinal), sz = arm.IndexOf("size(side, trigger, structural, widened)", StringComparison.Ordinal);
			Check(armSt >= 0 && wd > armSt && sz > wd, "tryArm checks StopOk on both the structural and the widened stop before proposeSize");
		}
		Check(code.Contains("vwap(RthLocal)") && code.Contains("floorTicks(") && code.Contains("roll(") && code.Contains("AcceptCloses(") && code.Contains("Target(") && code.Contains("family(") && code.Contains("side("), "CFG line fields");
		Check(src.Contains("// Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, AdvDataStream).") && src.Contains("// Rules version: specs/strategies/45-vw-04-failed-vwap-defence-reversal.md Rev 1.2") && code.Contains("private const string RulesVersion = \"spec45-rev1.2\";"), "header section 8 chart line; rules version");
		Check(src.Contains("// Engine settings enabled: RollDetection = Table (the CME roll-date table"), "header engine settings line kept");
		foreach (string inp in new[] { "Side", "AcceptClosesLong / AcceptClosesShort", "AcceptSigmaLong / AcceptSigmaShort", "StopSigmaLong / StopSigmaShort", "TargetLong / TargetShort", "NewsExitMinutes", "NoEntryMinutesBeforeFlat", "SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream" })
		{
			int hi = src.IndexOf("// Input: " + inp + "\n", StringComparison.Ordinal);
			string blk = hi < 0 ? "" : src.Substring(hi, Math.Min(1600, src.Length - hi));
			int nx = blk.IndexOf("\n//\n", StringComparison.Ordinal); if (nx > 0) blk = blk.Substring(0, nx);
			Check(hi >= 0 && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"), "header section 17 documents " + inp);
		}
		foreach (string inp in new[] { "AcceptClosesLong", "AcceptClosesShort", "AcceptSigmaLong", "AcceptSigmaShort", "StopSigmaLong", "StopSigmaShort", "TargetLong", "TargetShort" })
			Check(Regex.IsMatch(code, @"\[Input\]\s*public\s+\w+\s+" + inp + @"\b"), "Long / Short input pair " + inp);
	}
}
