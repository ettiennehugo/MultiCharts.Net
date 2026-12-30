using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring the off-MC rules cannot run (the cost floor, Create / StartCalc order, M-DAILY on Data3,
// PRICEACTION on Data2, weekly profiles, the input header, typed APIs, the intra-bar order, the daily count, the break-roll latch, the RTH-only pending
// stop, the GX wiring, the logging). Paths are relative to tests/Sw01Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }
	static string Method(string code, string sig) { return Between(code, sig, "\n\t\t}\n"); }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Sw01.cs")).Replace("\r\n", "\n");
		string code = Regex.Replace(src, @"//[^\n]*", "");

		// File layout (section 10): the pure rules outside #if !SW01_OFFMC, the strategy class inside it; class and file name kept (section 14 item 9).
		int iIf = code.IndexOf("#if !SW01_OFFMC", StringComparison.Ordinal), iRules = code.IndexOf("internal static class _Sw01Rules", StringComparison.Ordinal),
			iBrk = code.IndexOf("internal sealed class _Sw01Break", StringComparison.Ordinal), iCls = code.IndexOf("public class _SW_01_WeeklyBalanceBreak : _VolumeProfileFuturesBase", StringComparison.Ordinal);
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iBrk > 0 && iBrk < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _Sw01Rules / _Sw01Break outside #if !SW01_OFFMC, _SW_01_WeeklyBalanceBreak inside it");
		Check(src.Contains("// Rules version: specs/strategies/22-sw-01-weekly-balance-break.md Rev 1.2") && code.Contains("private const string RulesVersion = \"spec22-rev1.2\";"), "header and CFG name spec 22 Rev 1.2");
		Check(code.Contains("public _SW_01_WeeklyBalanceBreak(object _ctx) : base(_ctx)") && code.Contains("[IOGMode(IOGMode.Disabled)]"), "class kept, IOG disabled");
		Check(code.Contains("protected override string PortfolioFamily { get { return \"SW\"; } }"), "M-PORT: PortfolioFamily = SW (section 6)");
		Check(!Regex.IsMatch(code, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bentryGateNeeds\(|\bsandboxBook\(|\bRestingEntry\b|\bm_resting\b|\bhonorExit\(|\blbBar\(|\brequireRing\(|\bringAgo\(|\bflatByDue\(|\bm_chk\b"),
			"rebuild: the port's Gate, ExitMode EGxPreset, honorExit, hostGate / entryCutoff, sandboxBook / RestingEntry, the Data1 ring and the flat-window count are gone (section 12)");
		Check(!code.Contains("[Obsolete") && !Regex.IsMatch(code, @"\bESandbox\w*|\bScaleQty\b"), "clean API: no [Obsolete] members, no sandbox-era sizing enums");
		Check(!Regex.IsMatch(code, @"Enum\.Parse|Enum\.TryParse|GetProperty\(|GetField\(|GetMethod\(|InvokeMember\("), "typed MultiCharts APIs only: no Enum.Parse by name, no reflection by member name");
		Check(!Regex.IsMatch(code, @"\$""") && Regex.IsMatch(code, @"\.ToString\(@""hh\\:mm"", CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(code, @"\.ToString\(""[hH]{2}:mm"""), "C# 7.3 style: no interpolated strings; HH:mm with the escaped colon, invariant culture");
		Check(src.Contains("// Chart: Data1 = 1-minute. Data2 = 60-minute. Data3 = 1-day (AdvDataStream).") && !src.Contains("Data2: Not applicable"), "header section 8: Data2 = 60-minute (read), Data3 = 1-day");
		Check(Regex.IsMatch(src, @"^// Exit orders: GX\. Stop and target as above\. MaxHoldDays is 15\.$", RegexOptions.Multiline), "header section 13 keeps the hold line (SandboxCompile HoldChecks byHeader)");

		// Create (sections 3, 5, 7).
		string create = Between(code, "protected override void Create()", "protected override void StartCalc()");
		Check(create.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;") && create.Contains("WeeklyProfiles.enabled = true;"), "Create: the roll table and VP-2 weekly profiles");
		Check(create.Contains("NeedsDaily = true; DailyConfig.dataStream = 3; DailyConfig.atrLength = 20; DailyConfig.atrRestartOnRoll = false;"), "Create: M-DAILY on Data3, ATR 20, no restart on roll");
		Check(create.Contains("PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;"), "Create: PRICEACTION on Data2 (60-minute pivots)");
		Check(create.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"), "Create: the event calendar is enabled (T1 -2/+10, no flatten)");
		Check(create.Contains("GxOrderPrefix = \"SW01\"; createGxOrders();") && create.Contains("OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, \"SW01LE\", EOrderAction.Buy))") && create.Contains("OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, \"SW01SE\", EOrderAction.SellShort))")
			&& Count(code, "OrderCreator.") == 2, "Create: GX orders with prefix SW01 and only the two stop entries SW01LE / SW01SE (Contracts.UserSpecified); no host exit orders");

		// StartCalc order (sections 3, 6): sizerNeeds first; NeedsDaily / DailyConfig.dataStream = 3, weekly profiles and PRICEACTION before base.StartCalc; then resetRun and the floor.
		string start = Between(code, "protected override void StartCalc()", "private void resetRun()");
		string first = start.Substring(start.IndexOf('{') + 1).TrimStart();
		int iBase = start.IndexOf("base.StartCalc();", StringComparison.Ordinal);
		Check(first.StartsWith("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));", StringComparison.Ordinal), "StartCalc: sizerNeeds is the first statement (#159)");
		foreach (string must in new[] { "NeedsDaily = true;", "DailyConfig.dataStream = 3;", "WeeklyProfiles.enabled = true;", "PriceActionConfig.enabled = true;", "PriceActionConfig.dataStream = 2;", "DailyConfig.atrRestartOnRoll = false;" })
			Check(start.IndexOf(must, StringComparison.Ordinal) > 0 && start.IndexOf(must, StringComparison.Ordinal) < iBase, "StartCalc re-applies '" + must + "' before base.StartCalc (the chart's saved settings and _CustomSignal read them there)");
		Check(Regex.IsMatch(start, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);") && start.Contains("_Sw01Rules.InputProblems(") && start.Contains("m_invalid = true;"), "StartCalc: resetRun, the once-per-run cost floor, then the input validation (Error line, no trades)");

		// Cost floor (Ettienne 2026-12-20): optionalCostFloor(1) once per run, reset in resetRun; the stop widening uses the stored ticks.
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Method(code, "private void resetRun()").Contains("m_floorResolved = false;")
			&& code.Contains("_Sw01Rules.Widen(side, trigger, structural, m_floorTicks * orderTick())") && !code.Contains("requireCostFloor("), "cost floor: optionalCostFloor(1) resolved once per run (no-cost row = one startup Warning, stop unchanged), m_floorResolved reset in resetRun");

		// Intra-bar order (section 4, B2).
		string calc = Method(code, "protected override void CalcBar()");
		int iClose = calc.IndexOf("if (Bars.Status != EBarState.Close) return;", StringComparison.Ordinal), iLatch = calc.IndexOf("if (rollOn(1) || rollResetOn(1)) m_rollSeen = true;", StringComparison.Ordinal),
			iNews = calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), iExit = calc.IndexOf("exitBar();", StringComparison.Ordinal), iFs = calc.IndexOf("if (pos == 0 && m_armed && !GxArmed)", StringComparison.Ordinal),
			iGuard = calc.IndexOf("if (!IsExist(2)) { logMissingData(\"Data2\"); return; }", StringComparison.Ordinal), iNew = calc.IndexOf("bool new60 = readData2();", StringComparison.Ordinal), iPv = calc.IndexOf("_Pivot pv = newPivot();", StringComparison.Ordinal),
			iRoll = calc.IndexOf("rollCheck(day);", StringComparison.Ordinal), iCount = calc.IndexOf("dailyCount(pos);", StringComparison.Ordinal), iPos = calc.IndexOf("if (pos != 0) return;", StringComparison.Ordinal), iSetup = calc.IndexOf("setupBar(day, et, closeEt, new60, pv);", StringComparison.Ordinal);
		Check(iClose > 0 && iLatch > iClose && iNews > iLatch && iExit > iNews && iFs > iExit && iGuard > iFs && iNew > iGuard && iPv > iNew && iRoll > iPv && iCount > iRoll && iPos > iCount && iSetup > iPos,
			"CalcBar order: closed bar, roll latch, GxMinutesToNews, exitBar, the fill-and-stop check, the Data2 guard, the new 60-minute flag and pivot, break-roll, the daily count (also in position), then flat-only setup");
		Check(Count(calc, "IsExist(2)") == 1 && !Method(code, "private bool readData2()").Contains("IsExist(") && Method(code, "private bool readData2()").Contains("HtfClosedBar(SignalDs, 0, out t, out o, out h, out l, out c, out v);"), "one Data2 guard, before any HtfClosedBar / PRICEACTION read");

		// Daily count (section 4 steps 1-3): once per Globex date on rthComplete, Session.rthClose, ATR20d; first acceptance needs flat and a non-roll day.
		string dc = Method(code, "private void dailyCount(int pos)");
		Check(dc.Contains("if (s == null || !s.rthComplete || s.globexDate == m_countDay) return;") && dc.Contains("double dc = s.rthClose") && dc.Contains("DailyContext.Atr20d") && dc.Contains("ID + \" DAY day(\""), "daily close: Session.rthClose once per trading day at the RTH value end (rthComplete), ATR20d, the DAY line");
		string fa = Method(code, "private string firstAcceptance(");
		int fPos = fa.IndexOf("if (pos != 0) return \"in-position\";", StringComparison.Ordinal), fWk = fa.IndexOf("CompletedWeeks", StringComparison.Ordinal), fComp = fa.IndexOf("WeeklyComposite(Weeks)", StringComparison.Ordinal),
			fBal = fa.IndexOf("_Sw01Rules.BalanceFails(vah, val, OverlapMinPct)", StringComparison.Ordinal), fSide = fa.IndexOf("_Sw01Rules.FirstAcceptSide(", StringComparison.Ordinal), fRoll = fa.IndexOf("if (rollDay(day))", StringComparison.Ordinal), fStart = fa.IndexOf("m_brk.Start(side, day, comp.vah, comp.val, AcceptDays)", StringComparison.Ordinal);
		Check(fPos >= 0 && fWk > fPos && fComp > fWk && fBal > fComp && fSide > fBal && fRoll > fSide && fStart > fRoll, "first acceptance: not in position, CompletedWeeks >= Weeks, the composite (null across a roll), the consecutive-pair balance, the close, no roll-window day, then the freeze");
		Check(fa.Contains("for (int k = 1; k <= Weeks; k++)") && fa.Contains("VpExtra wk = Week(k);"), "the balance reads Week(1) ... Week(Weeks)");

		// Break-roll (B3) and the roll latch.
		string rc = Method(code, "private void rollCheck(DateTime day)");
		Check(rc.Contains("m_rollSeen = false;") && rc.Contains("if (!m_brk.Active) return;") && rc.Contains("if (roll || IsRollWindow(day))") && rc.Contains("endBreak(\"break-roll\""), "break-roll: the latched roll bar or a roll-window day ends an active break and cancels its stop");
		Check(Method(code, "private void endBreak(").Contains("cancelResting();") && Method(code, "private void cancelResting()").Contains("exitDisarm();"), "a break end cancels the resting stop (exitDisarm when GxArmed while flat)");

		// Pivots (section 3, I5).
		string np = Method(code, "private _Pivot newPivot()");
		Check(np.Contains("_Sw01Rules.IsNewPivot(true, p.seq, m_lowSeq)") && np.Contains("_Sw01Rules.IsNewPivot(true, p.seq, m_highSeq)") && np.Contains("pa.LastLow(0)") && np.Contains("pa.LastHigh(0)"), "pivots deduped on LastLow(0).seq / LastHigh(0).seq, consumed every bar");
		string op = Method(code, "private bool offerPivot(_Pivot pv)");
		Check(op.Contains("RthValueEndEt(xDay)") && op.Contains("barMinutes(SignalDs)") && op.Contains("m_brk.ConfirmDay") && op.Contains("tradingDayKey(pv.extremeTime)") && op.Contains("ToEastern(pv.extremeTime)"), "the HL filter uses the extreme's ET close, its trading day, the day's RTH value end and the Data2 bar minutes");

		// RTH-only pending stop (section 4 step 5, section 5, R1 / R2 / I6).
		string sb = Method(code, "private void setupBar(");
		int sEl = sb.IndexOf("bool eligible = _Sw01Rules.EntryEligible(rthBar, closeEt, open);", StringComparison.Ordinal), s60 = sb.IndexOf("if (new60 && eligible) m_brk.SixtyMinuteClose();", StringComparison.Ordinal), sPend = sb.IndexOf("if (m_brk.Pending)", StringComparison.Ordinal),
			sBlock = sb.IndexOf("if (_Sw01Rules.OpeningBlock(closeEt)) return;", StringComparison.Ordinal), sArm = sb.IndexOf("armStop(day, closeEt);", StringComparison.Ordinal);
		Check(sb.Contains("if (!m_brk.Confirmed) return;") && sEl > 0 && s60 > sEl && sPend > s60 && sBlock > sPend && sArm > sBlock && sb.Contains("m_brk.EntryDay(day)"), "setupBar: confirmed break, eligibility, counted 60-minute closes, the pending stop, the lock from the next trading day, the 09:45 block, then the first send");
		string pb = Method(code, "private void pendingBar(");
		int pExp = pb.IndexOf("_Sw01Rules.Expired(m_brk.BarsSinceSend, valid)", StringComparison.Ordinal), pEl = pb.IndexOf("if (!eligible)", StringComparison.Ordinal), pTp = pb.IndexOf("cancelPending(\"trigger-passed\"", StringComparison.Ordinal),
			pSide = pb.IndexOf("cancelPending(\"side-off\"", StringComparison.Ordinal), pGate = pb.IndexOf("gateKey(day)", StringComparison.Ordinal), pSize = pb.IndexOf("proposeSize(", StringComparison.Ordinal), pSend = pb.IndexOf("sendStop(q);", StringComparison.Ordinal);
		Check(pExp > 0 && pEl > pExp && pTp > pEl && pSide > pTp && pGate > pSide && pSize > pGate && pSend > pSize && pb.Contains("cancelResting();"), "pendingBar: expiry, not re-sent outside the window (disarm, state kept), trigger-passed, side, gates, the sizer, the resend");
		string ss = Method(code, "private bool sendStop(int q)");
		Check(ss.Contains("if (q != m_restQty || !GxArmed)") && ss.Contains("exitPlan(side > 0, trigger, m_brk.Stop, q, market(m_brk.Stop), name)") && ss.Contains("(entryOpen() ? m_leStp : null)?.Send(trigger, q);") && ss.Contains("(entryOpen() ? m_seStp : null)?.Send(trigger, q);"),
			"sendStop: exitPlan with the first Send and again when q changes or GX is not armed; every Send through entryOpen()");
		Check(!Regex.IsMatch(code, @"(?<![\w.?])m_(le|se)Stp\.Send\("), "no entry Send outside the entryOpen() pattern");
		string asp = Method(code, "private void armStop(");
		int aSide = asp.IndexOf("sideOff(side)", StringComparison.Ordinal), aGate = asp.IndexOf("gateKey(day)", StringComparison.Ordinal), aTp = asp.IndexOf("dropSignal(\"trigger-passed\"", StringComparison.Ordinal), aNt = asp.IndexOf("dropSignal(\"no-target\"", StringComparison.Ordinal),
			aFloor = asp.IndexOf("ensureFloor();", StringComparison.Ordinal), aSize = asp.IndexOf("int q = proposeSize(side, trigger, structural, widened);", StringComparison.Ordinal), aZero = asp.IndexOf("dropSignal(\"size-0\"", StringComparison.Ordinal), aArm = asp.IndexOf("m_brk.Arm();", StringComparison.Ordinal);
		Check(aSide > 0 && aGate > aSide && aTp > aGate && aNt > aTp && aFloor > aNt && aSize > aFloor && aZero > aSize && aArm > aZero, "armStop: side-off, gates, trigger-passed, no-target, the floor, proposeSize, size-0 (never a forced 1), then the first send");
		Check(code.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }") && Method(code, "private string gateKey(DateTime day)").Contains("if (EventBlackout) return \"event-blackout\";") && code.Contains("if (newsWindow()) return \"news\";") && code.Contains("if (!entryOpen()) return \"entry-cutoff\";"),
			"gates: roll window, tier-1 blackout, the news window, the entry cut-off");
		Check(code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "the own-entry cut-off pattern (date-aware, NoEntryMinutesBeforeFlat)");

		// GX (section 5).
		string gx = Method(code, "private void configureGx(");
		foreach (string must in new[] { "GxConfig.InitialStop = EInitialStop.EntryProvided;", "GxConfig.TargetMode = ETargetMode.SingleTarget;", "GxConfig.FinalTargetUnit = ETriggerUnit.Points;", "GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);",
			"GxConfig.BreakEven = EBreakEven.Off;", "GxConfig.TrailMode = ETrailMode.None;", "GxConfig.SessionExit = ESessionExit.HoldOvernight;", "GxConfig.MaxHoldDays = MaxHoldSessions;", "GxConfig.FlatByHHMM = -1;",
			"GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;", "GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;", "GxConfig.NewsExitMinutes = NewsExitMinutes;" })
			Check(gx.Contains(must), "configureGx sets " + must);
		Check(!code.Contains("ESessionExit.FlatBy") && code.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);") && code.Contains("mkt.SignalLow = m_brk.SigLow; mkt.SignalHigh = m_brk.SigHigh;"), "GX: always HoldOvernight, Data1 bar minutes, the confirming 60-minute bar as the signal bar");
		Check(Method(code, "private void onFill(").Contains("m_brk.Reset();"), "the fill ends the break (one trade per break)");

		// Logging (section 9).
		foreach (string key in new[] { "warmup", "weeks-lt-n", "composite-crosses-roll", "no-overlap", "balance-no-close", "accept-failed", "break-failed", "break-expired", "break-roll", "trigger-passed", "expired", "no-target", "roll-window", "news", "event-blackout", "side-off", "size-0", "entry-cutoff" })
			Check(code.Contains("\"" + key + "\""), "skip key " + key + " is logged");
		Check(code.Contains("ID + \" CFG v(\"") && code.Contains("floorTicks(") && code.Contains("roll(\" + RollDetection") && code.Contains("Weeks(\" + Weeks") && code.Contains("AcceptDays(\" + AcceptDays") && code.Contains("side(\" + Side"), "CFG line: floorTicks, roll, Weeks, AcceptDays, Side");
		Check(code.Contains("ID + \" SIGNAL side(\"") && code.Contains(") pivotTime(\"") && code.Contains(") confirmTime(\"") && code.Contains(") trigger(\"") && code.Contains(") stop(\"") && code.Contains(") target(\""), "SIGNAL line: side, pivotTime, confirmTime, trigger, stop, target");
		Check(code.Contains("ID + \" EXIT side(\"") && code.Contains(") sessionsHeld(\"") && code.Contains(") mfe(\"") && code.Contains(") mae(\""), "EXIT line: reason, px, R, mfe, mae, sessionsHeld");
		Check(code.Contains("journalArm(name, entry, widened, m_brk.Target, ctx);") && code.Contains("logSignal(ID, side, price,"), "journalArm and logSignal(\"SW-01\") for every armed or skipped signal");
		Check(Count(code, "logSkip(\"size-0\"") == 0 && code.Contains("dropSignal(\"size-0\"") && code.Contains("cancelPending(\"size-0\"") && code.Contains("risk$/ct("), "size-0 skips go through logSkip with risk$ and the SIZE line's binding cap (never Error level)");

		// Header section 17 (seven fields, explicit Range, no em dash) for every strategy input.
		foreach (string inp in new[] { "Side", "Weeks", "OverlapMinPct", "AcceptDays", "AcceptAtrLong", "AcceptAtrShort", "StopWidthLong", "StopWidthShort", "TargetWidthLong", "TargetWidthShort", "EntryValidBarsLong", "EntryValidBarsShort", "BreakValidDays", "MaxHoldSessions", "NewsExitMinutes", "NoEntryMinutesBeforeFlat" })
		{
			Check(Regex.IsMatch(code, @"\[Input\] public \w+ " + inp + @" \{ get; set; \}"), inp + " is a native [Input] property");
			Match hm = Regex.Match(src, @"// Input: " + inp + @"\n");
			string blk = hm.Success ? src.Substring(hm.Index, Math.Min(1600, src.Length - hm.Index)) : "";
			Match nx = Regex.Match(blk, @"\n//\n"); if (nx.Success) blk = blk.Substring(0, nx.Index);
			Check(blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("\u2014"),
				"header section 17 documents " + inp + " with all seven fields and an explicit Range");
		}
		Check(src.Contains("// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream") && code.Contains("AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault;"), "the six #159 sizer inputs with the _PortSize defaults and their header block");
	}
}
