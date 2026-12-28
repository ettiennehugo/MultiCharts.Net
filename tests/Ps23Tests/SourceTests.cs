using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring the off-MC rules cannot run (pending-stop lifecycle, same-bar fill and exit,
// cancel paths, cost floor, StartCalc validation, GX, daily stream, rolls, news, logging). Paths are relative to tests/Ps23Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Ps23.cs"));
		string code = Regex.Replace(src, @"//[^\n]*", "");

		int iIf = code.IndexOf("#if !PS23_OFFMC", StringComparison.Ordinal), iRules = code.IndexOf("internal static class _Ps23Rules", StringComparison.Ordinal), iCls = code.IndexOf("public class _PS_23_ProfileShapeAt : _VolumeProfileFuturesBase", StringComparison.Ordinal);
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _Ps23Rules outside #if !PS23_OFFMC, the strategy class inside it");
		Check(code.Contains("[IOGMode(IOGMode.Disabled)]") && code.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "IOG disabled; PortfolioFamily = PS");
		Check(!Regex.IsMatch(code, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bsandboxBook\(|\bRestingEntry\b|\bhonorExit\(|\bsized\(|\bIsRth\(|\brequireRing\("), "port paths dropped; no IsRth()");
		Check(!code.Contains("[Obsolete") && !code.Contains("Enum.Parse") && !code.Contains("GetMethod(") && !code.Contains("GetProperty(") && !Regex.IsMatch(code, @"\$"""), "no Obsolete members, no Enum.Parse / reflection, no interpolated strings");
		Check(code.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && !code.Contains("ETradeSide"), "nested ESide replaces ETradeSide");

		// cost floor
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && !code.Contains("requireCostFloor("), "cost floor: optionalCostFloor(1) once per run");
		string reset = Between(code, "private void resetRun()", "private void clearPending()");
		Check(reset.Contains("m_floorResolved = false;") && reset.Contains("m_day.Clear();") && reset.Contains("m_b30.Reset(); m_b5.Reset();"), "resetRun resets the floor flag, the day state and the built bars");

		string start = Between(code, "protected override void StartCalc()", "private void resetRun()");
		Check(start.Substring(start.IndexOf('{') + 1).TrimStart().StartsWith("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));", StringComparison.Ordinal), "StartCalc: sizerNeeds first");
		Check(start.Contains("NeedsDaily = true; DailyConfig.dataStream = 2;") && start.IndexOf("DailyConfig.dataStream = 2;", StringComparison.Ordinal) < start.IndexOf("base.StartCalc();", StringComparison.Ordinal), "StartCalc: DailyConfig.dataStream = 2 before base.StartCalc");
		Check(start.Contains("throw new ArgumentException(\"_PS_23_ProfileShapeAt: \" + msg);") && start.Contains("trace(ETraceLevel.Error, msg);"), "StartCalc: invalid inputs Error + throw");
		string create = Between(code, "protected override void Create()", "protected override void StartCalc()");
		Check(create.Contains("NeedsDaily = true; DailyConfig.dataStream = 2; DailyConfig.atrLength = 20; DailyConfig.atrRestartOnRoll = false;"), "Create: daily stream 2, ATR 20");
		Check(create.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;") && create.Contains("EventConfig.enabled = true;"), "Create: roll table and event calendar");
		Check(create.Contains("\"PS23LE\", EOrderAction.Buy") && create.Contains("\"PS23SE\", EOrderAction.SellShort") && create.Contains("Contracts.UserSpecified"), "Create: PS23LE / PS23SE stop orders");

		// intra-bar order: day reset before exitBar; same-bar check after exitBar; built bars; pending; arm
		string calc = Between(code, "protected override void CalcBar()", "private void newDay()");
		int iDay = calc.IndexOf("newDay();", StringComparison.Ordinal), iPrior = calc.IndexOf("readPrior(day);", StringComparison.Ordinal), iEx = calc.IndexOf("exitBar();", StringComparison.Ordinal);
		int iSame = calc.IndexOf("if (m_armed && !GxArmed)", StringComparison.Ordinal), iBuild = calc.IndexOf("m_b30.Add(", StringComparison.Ordinal), iPend = calc.IndexOf("pendingBar(day", StringComparison.Ordinal), iArm = calc.IndexOf("tryArm(day", StringComparison.Ordinal);
		Check(iDay > 0 && iPrior > iDay && iEx > iPrior && iSame > iEx && iBuild > iSame && iPend > iBuild && iArm > iPend, "intra-bar order: day reset and prior read, exitBar, same-bar fill-and-exit, built bars, pending lifecycle, arm");
		Check(calc.Contains("GxMinutesToNews = minutesToNews();"), "GxMinutesToNews before exitBar");
		Check(calc.Contains("Bars.Status != EBarState.Close"), "closed bars only");

		// pending lifecycle
		string pend = Between(code, "private void pendingBar(", "private bool sendStop(");
		Check(pend.Contains("cancelPending(\"roll-window\"") && pend.Contains("rollResetOn(1)") && pend.Contains("cancelPending(\"entry-expired\"") && pend.Contains("m_paused = true; return;") && pend.Contains("cancelPending(\"trigger-passed\""),
			"pending stop: roll-window / roll reset, entry cut-off (entry-expired, never carried to 18:00), blackout / news pause, trigger-passed on the first resend after a pause");
		Check(pend.IndexOf("cancelPending(\"entry-expired\"", StringComparison.Ordinal) < pend.IndexOf("m_paused = true", StringComparison.Ordinal), "cut-off checked before the pause");
		string send = Between(code, "private bool sendStop(", "private void cancelPending(");
		Check(send.Contains("if (q != m_restQty)") && !send.Contains("!GxArmed") && send.Contains("(entryOpen() ? m_le : null)?.Send(m_trigger, q);") && send.Contains("(entryOpen() ? m_se : null)?.Send(m_trigger, q);"), "re-exitPlan only when q changed; sends through entryOpen()");
		Check(code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "entryOpen exact");
		string cancel = Between(code, "private void cancelPending(", "private bool rollDay(");
		Check(cancel.Contains("clearPending();") && cancel.Contains("if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();"), "every cancel path disarms GX while flat");
		Check(code.Contains("cancelPending(\"acceptance-lost\"") && code.Contains("cancelPending(\"hl-broken\""), "acceptance-lost and hl-broken cancel the pending stop");
		string nd = Between(code, "private void newDay()", "private void readPrior(");
		Check(nd.Contains("if (m_armed && GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();"), "day reset disarms a leftover pending stop");

		// arm
		string arm = Between(code, "private void tryArm(", "private void pendingBar(");
		int iSide = arm.IndexOf("side-off", StringComparison.Ordinal), iTp = arm.IndexOf("trigger-passed", StringComparison.Ordinal), iGate = arm.IndexOf("gateKey(", StringComparison.Ordinal), iStop = arm.IndexOf("stop-beyond-entry", StringComparison.Ordinal), iTgt = arm.IndexOf("no-target", StringComparison.Ordinal), iQ = arm.IndexOf("proposeSize(", StringComparison.Ordinal), iPlan = arm.IndexOf("sendStop(q)", StringComparison.Ordinal);
		Check(iSide > 0 && iTp > iSide && iGate > iTp && iStop > iGate && iTgt > iStop && iQ > iTgt && iPlan > iQ, "arm order: side-off, trigger-passed, gates, stop-beyond-entry, no-target, sizer, exitPlan + Send");
		Check(arm.Contains("m_day.BlockHl();"), "a gate block keeps the attempt and the HL");
		Check(code.Contains("IsRollWindow(day) || rollOn(1)"), "roll gate");

		// GX
		foreach (string f in new[] { "GxConfig.InitialStop = EInitialStop.EntryProvided;", "GxConfig.TargetMode = ETargetMode.SingleTarget;", "GxConfig.FinalTargetUnit = ETriggerUnit.Points;", "GxConfig.BreakEven = EBreakEven.Off;", "GxConfig.TrailMode = ETrailMode.None;", "GxConfig.SessionExit = ESessionExit.FlatBy;", "GxConfig.FlatByHHMM = -1;", "GxConfig.MaxHoldDays = 0;", "GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;", "GxConfig.NewsExitMinutes = NewsExitMinutes;" })
			Check(code.Contains(f), "GX field: " + f);
		Check(!code.Contains("MaxContracts") && !code.Contains("MaxPosition"), "no arbitrary position-size caps");

		// defaults and inputs
		string ctor = Between(code, "public _PS_23_ProfileShapeAt(object _ctx)", "protected override string PortfolioFamily");
		Check(ctor.Contains("Side = ESide.Both;") && ctor.Contains("AcceptPeriods = 2;") && ctor.Contains("TargetAtrLong = 0.5; TargetAtrShort = 0.5;") && ctor.Contains("NewsExitMinutes = 0;") && ctor.Contains("NoEntryMinutesBeforeFlat = 25;") && ctor.Contains("RiskPct = _PortSize.RiskPctDefault;"), "defaults");
		Check(Count(code, "[Input] public ") == 12, "inputs: 6 strategy + 6 sizer (" + Count(code, "[Input] public ") + ")");

		// header section 17
		foreach (string inp in new[] { "Side", "AcceptPeriods", "TargetAtrLong", "TargetAtrShort", "NewsExitMinutes", "NoEntryMinutesBeforeFlat", "SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream" })
		{
			Match hm = Regex.Match(src, @"// Input: " + Regex.Escape(inp) + @"\r?\n");
			int hi = hm.Success ? hm.Index : -1;
			string blk = hi < 0 ? "" : src.Substring(hi, Math.Min(1600, src.Length - hi));
			Match nx = Regex.Match(blk, @"\n//\r?\n"); if (nx.Success) blk = blk.Substring(0, nx.Index);
			Check(hi >= 0 && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"), "header section 17: " + inp);
		}
		Check(src.Contains("// Chart: Data1 = 1-minute. Data2 = 1-day (daily ATR20 and ADV20, AdvDataStream)."), "header section 8 chart line");
		Check(Regex.IsMatch(code, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)"), "escaped colon in time format");
	}
}
