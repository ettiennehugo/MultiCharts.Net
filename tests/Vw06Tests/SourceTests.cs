using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring the off-MC rules cannot run (the cost floor, Create / StartCalc order, PRICEACTION on
// Data2, the Own RTH developing profile, the RTH VWAP accumulator vs the ChartSession cell, the input header, typed APIs, the intra-bar order, the pending-stop
// lifecycle, the entry path, the GX wiring, the logging). Paths are relative to tests/Vw06Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Vw06.cs")).Replace("\r\n", "\n");
		string code = Regex.Replace(src, @"//[^\n]*", "");

		// File layout (section 10): the pure rules outside #if !VW06_OFFMC, the strategy class inside it; class and file name kept (section 14 item 8).
		int iIf = code.IndexOf("#if !VW06_OFFMC", StringComparison.Ordinal), iRules = code.IndexOf("internal static class _Vw06Rules", StringComparison.Ordinal),
			iDay = code.IndexOf("internal sealed class _Vw06Day", StringComparison.Ordinal), iAcc = code.IndexOf("internal sealed class _Vw06RthVwap", StringComparison.Ordinal),
			iCls = code.IndexOf("public class _VW_06_POCVWAPSkew : _VolumeProfileFuturesBase", StringComparison.Ordinal);
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iDay > 0 && iDay < iIf && iAcc > 0 && iAcc < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _Vw06Rules / _Vw06RthVwap / _Vw06Day outside #if !VW06_OFFMC, _VW_06_POCVWAPSkew inside it");
		Check(src.Contains("// Rules version: specs/strategies/31-vw-06-poc-vwap-skew-pullback.md Rev 1.3") && code.Contains("private const string RulesVersion = \"spec31-rev1.3\";"), "header and CFG name spec 31 Rev 1.3");
		Check(code.Contains("public _VW_06_POCVWAPSkew(object _ctx) : base(_ctx)") && code.Contains("[IOGMode(IOGMode.Disabled)]"), "class kept, IOG disabled");
		Check(code.Contains("protected override string PortfolioFamily { get { return \"VW\"; } }"), "M-PORT: PortfolioFamily = VW (section 6)");
		Check(!Regex.IsMatch(code, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bentryGateNeeds\(|\bsandboxBook\(|\bRestingEntry\b|\bm_resting\b|\bhonorExit\(|\blbBar\(|\brequireRing\(|RangeProfiles\.|RangeProfileAfter\(|\bIsRth\(\)|\bm_done\b"),
			"rebuild: the port's Gate, ExitMode EGxPreset, honorExit, hostGate / entryCutoff, sandboxBook / RestingEntry, RangeProfiles, IsRth() and the Data1 ring are gone (section 12)");
		Check(!code.Contains("[Obsolete") && !Regex.IsMatch(code, @"\bESandbox\w*|\bScaleQty\b"), "clean API: no [Obsolete] members, no sandbox-era sizing enums");
		Check(!Regex.IsMatch(code, @"Enum\.Parse|Enum\.TryParse|GetProperty\(|GetField\(|GetMethod\(|InvokeMember\("), "typed MultiCharts APIs only: no Enum.Parse by name, no reflection by member name");
		Check(src.Contains("// Chart: Data1 = 1-minute. Data2 = 5-minute. Data3 = 1-day (AdvDataStream)."), "header section 8: Data2 = 5-minute, Data3 = 1-day");
		Check(!Regex.IsMatch(code, @"\$""") && !Regex.IsMatch(code, @"\?\?=|\bswitch\s*\([^)]*\)\s*=>|\binit;|\brecord\s+\w+"), "C# 7.3: no interpolated strings, ??=, switch expressions, init or records");

		// Create (sections 3, 5, 7).
		string create = Between(code, "protected override void Create()", "protected override void StartCalc()");
		Check(create.Contains("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;") && create.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;"), "Create: Own RTH developing profile and the roll table");
		Check(create.Contains("PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;") && create.Contains("NeedsDaily = false;"), "Create: PRICEACTION on Data2 (5-minute pivots); M-DAILY off");
		Check(create.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"), "Create: the event calendar is enabled (EventBlackout is false while EventConfig.enabled is false)");
		Check(create.Contains("GxOrderPrefix = \"VW06\"; createGxOrders();") && create.Contains("OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, \"VW06LE\", EOrderAction.Buy))") && create.Contains("OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, \"VW06SE\", EOrderAction.SellShort))")
			&& Count(code, "OrderCreator.") == 2 && !create.Contains("Vwap1Type"), "Create: GX orders with prefix VW06 and only the two stop entries VW06LE / VW06SE (Contracts.UserSpecified); no host exit orders; no chart-session VWAP slot");

		// StartCalc order (sections 3, 6).
		string start = Between(code, "protected override void StartCalc()", "private void resetRun()");
		string first = start.Substring(start.IndexOf('{') + 1).TrimStart();
		Check(first.StartsWith("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));", StringComparison.Ordinal), "StartCalc: sizerNeeds is the first statement (#159)");
		int iBase = start.IndexOf("base.StartCalc();", StringComparison.Ordinal);
		int ipa = start.IndexOf("PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;", StringComparison.Ordinal), ids = start.IndexOf("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;", StringComparison.Ordinal);
		Check(ipa > 0 && ipa < iBase, "StartCalc: PRICEACTION on Data2 re-applied before base.StartCalc (requireDataStream throws without Data2)");
		Check(ids > 0 && ids < iBase, "StartCalc: DevelopingSource = Own / OwnProfileWindow = Rth re-applied before base.StartCalc ([Input]s on the base)");
		int ivw = start.IndexOf("if (VwapAnchor == EVw06VwapAnchor.ChartSession) { Vwap1Type = EVwapType.Session; Vwap1DataStream = 1; }", StringComparison.Ordinal);
		Check(ivw > 0 && ivw < iBase && start.Contains("else Vwap1Type = EVwapType.Disabled;"), "StartCalc: Vwap1Type Session on Data1 only in the ChartSession cell, Disabled otherwise, before base.StartCalc");
		Check(Regex.IsMatch(start, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "StartCalc: resetRun then ensureFloor right after base.StartCalc (the no-cost-row Warning at startup)");
		Check(code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Count(code, "optionalCostFloor(") == 1 && !code.Contains("requireCostFloor(") && Between(code, "private void resetRun()", "private void resetTrade()").Contains("m_floorResolved = false;"),
			"cost floor: optionalCostFloor(1) resolved once per run behind m_floorResolved (reset in resetRun); no requireCostFloor in the host");
		Check(start.Contains("_Vw06Rules.InputProblems(") && start.Contains("trace(ETraceLevel.Error, msg);") && start.Contains("throw new ArgumentException(msg);"), "StartCalc: invalid inputs (an invalid SkewStartHHMM included) log an Error and throw ArgumentException (section 8.1)");

		// Inputs: 13 strategy + 6 sizer, typed nested enums, Long / Short pairs, header section 17 with seven fields and an explicit Range.
		var inputs = Regex.Matches(code, @"\[Input\]\s*public\s+[\w\.]+\s+(\w+)");
		Check(inputs.Count == 19, "inputs: " + inputs.Count + " [Input] properties (13 strategy + 6 sizer)");
		Check(code.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && code.Contains("public enum EVw06VwapAnchor { RthLocal, ChartSession }") && Regex.IsMatch(code, @"\[Input\]\s*public\s+ESide\s+Side\b") && Regex.IsMatch(code, @"\[Input\]\s*public\s+EVw06VwapAnchor\s+VwapAnchor\b"), "typed nested ESide / EVw06VwapAnchor inputs (section 8.1)");
		foreach (string pair in new[] { "SkewSigma", "PullbackSigma", "StopSigma", "EntryValidBars" })
			Check(Regex.IsMatch(code, @"\[Input\]\s*public\s+(double|int)\s+" + pair + @"Long\b") && Regex.IsMatch(code, @"\[Input\]\s*public\s+(double|int)\s+" + pair + @"Short\b"), "Long / Short pair: " + pair + " (section 8.2)");
		string ctor = Between(code, "public _VW_06_POCVWAPSkew(object _ctx) : base(_ctx)", "protected override string PortfolioFamily");
		Check(ctor.Contains("NoEntryMinutesBeforeFlat = 25;") && ctor.Contains("Side = ESide.Both; VwapAnchor = EVw06VwapAnchor.RthLocal;") && ctor.Contains("SkewStartHHMM = 1100;") && ctor.Contains("SkewSigmaLong = 0.5; SkewSigmaShort = 0.5;")
			&& ctor.Contains("PullbackSigmaLong = 0.25; PullbackSigmaShort = 0.25;") && ctor.Contains("StopSigmaLong = 1.5; StopSigmaShort = 1.5;") && ctor.Contains("EntryValidBarsLong = 2; EntryValidBarsShort = 2;") && ctor.Contains("NewsExitMinutes = 0;"),
			"constructor: the locked defaults (Both, RthLocal, 1100, skew 0.5, pullback 0.25, stop 1.5, valid 2, news 0, cut-off 25)");
		Check(ctor.Contains("SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;"),
			"constructor: the #159 sizer defaults (ThreeCap, class allocation, RiskPct 0.01, MaxAdvPct 0.2, FixedContracts 2, AdvDataStream 0)");
		foreach (string inp in new[] { "Side", "VwapAnchor", "SkewStartHHMM", "SkewSigmaLong", "SkewSigmaShort", "PullbackSigmaLong", "PullbackSigmaShort", "StopSigmaLong", "StopSigmaShort", "EntryValidBarsLong", "EntryValidBarsShort", "NewsExitMinutes", "NoEntryMinutesBeforeFlat", "SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream" })
		{
			int hi = src.IndexOf("// Input: " + inp + "\n", StringComparison.Ordinal);
			string blk = hi < 0 ? "" : src.Substring(hi, Math.Min(1600, src.Length - hi));
			int nx = blk.IndexOf("\n//\n", StringComparison.Ordinal); if (nx > 0) blk = blk.Substring(0, nx);
			Check(hi >= 0 && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—") && !Regex.IsMatch(blk, @"// Range: (Not applicable|-|n/a)\s*\n"),
				"header section 17 documents " + inp + " with all seven fields and an explicit Range");
		}
		Check(!Regex.IsMatch(code, @"(Pct|Sigma)\w*\s*/\s*100") && !src.Contains("0 to 100"), "percent inputs are fractions 0..1 (no /100, no 0 to 100)");

		// The intra-bar order (section 4).
		string calc = Between(code, "protected override void CalcBar()", "private void newDay(DateTime day)");
		int iClose = calc.IndexOf("if (Bars.Status != EBarState.Close) return;", StringComparison.Ordinal), iReset = calc.IndexOf("if (m_day.Day != day) newDay(day);", StringComparison.Ordinal),
			iAccum = calc.IndexOf("if (_Vw06Rules.RthValueBar(closeEt, rthEnd)) accumulate(closeEt);", StringComparison.Ordinal), iNews = calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal),
			iExit = calc.IndexOf("exitBar();", StringComparison.Ordinal), iGuard = calc.IndexOf("if (!IsExist(2)) { logMissingData(\"Data2\"); return; }", StringComparison.Ordinal),
			iFill = calc.IndexOf("if (m_armed && !GxArmed) { m_armed = false; m_restQty = 0; m_day.Cancel(); fillBarStop(); }", StringComparison.Ordinal),
			iNew5 = calc.IndexOf("bool new5 = readData2();", StringComparison.Ordinal), iPend = calc.IndexOf("if (m_day.Pending) pendingBar(day, closeEt, new5);", StringComparison.Ordinal), iSetup = calc.IndexOf("setupBar(day, rthEnd);", StringComparison.Ordinal);
		Check(iClose > 0 && iReset > iClose && iAccum > iReset && iNews > iAccum && iExit > iNews && iGuard > iExit && iFill > iGuard && iNew5 > iFill && iPend > iNew5 && iSetup > iPend,
			"CalcBar order: closed bar, (0) day reset, (1) accumulator, (2) GxMinutesToNews / exitBar, (3) Data2 guard, (4) fill check, new 5-minute flag, pending resend, (5) setup");
		Check(Count(calc, "readData2()") == 1 && Count(calc, "exitBar()") == 1, "one new-5-minute-bar read and one exitBar per Data1 bar");
		Check(!calc.Contains("IsRth(") && code.Contains("TimeSpan rthEnd = RthValueEndEt(day);"), "RTH bars by ET close time against RthValueEndEt (early close aware), never IsRth()");
		string newDay = Between(code, "private void newDay(DateTime day)", "private void accumulate(");
		Check(newDay.Contains("if (m_armed && GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();") && newDay.Contains("m_day.Roll(day);") && newDay.Contains("m_vwap.Reset();"), "day reset: exitDisarm a pending stop while flat, clear the day state and the accumulator");

		// The accumulator and the anchor (section 3).
		string acc = Between(code, "private void accumulate(", "private bool readData2()");
		Check(acc.Contains("m_vwap.Add(Bars.High[0], Bars.Low[0], Bars.Close[0], Bars.Volume[0]);") && acc.Contains("if (closeEt <= _Vw06Rules.Hhmm(SkewStartHHMM)) return;") && acc.Contains("dev = RthProfile();")
			&& acc.Contains("m_day.Snap(Bars.Time[0], new _Vw06Snap(vwap, sigma, dev != null && dev.poc > 0 ? dev.poc : double.NaN));"), "accumulate: RTH bar into the accumulator; the snapshot (VWAP, sigma, developing POC) stored under the Data1 bar time");
		Check(Count(code, "CurrentVwap1") == 1 && acc.Contains("if (VwapAnchor == EVw06VwapAnchor.ChartSession) { vwap = CurrentVwap1; sigma = CurrentVwapSigma1; }") && acc.Contains("else { vwap = m_vwap.Vwap; sigma = m_vwap.Sigma; }"),
			"the default path uses the local RTH VWAP; CurrentVwap1 / CurrentVwapSigma1 only in the ChartSession cell");

		// Data2 reads (section 3 M-MTF / M-PA).
		Check(code.Contains("HtfClosedBar(SignalDs, 0, out t, out o, out h, out l, out c, out v);") && code.Contains("private const int SignalDs = 2;"), "the new 5-minute bar through HtfClosedBar(2, 0, ...)");
		Check(code.Contains("HtfClosedBar(SignalDs, i, out bt, out o, out bh, out bl, out c, out v);") && code.Contains("_Vw06Rules.FindConfirmBar(") && code.Contains("public const int MinValidBars = 1, MaxValidBars = 12, MinSkewStart = 931, MaxSkewStart = 1530, ConfirmSearchBars = 12;"),
			"the confirming bar found by p.confirmTime through HtfClosedBar(2, k) for k <= 12 (section 4 step 4)");
		string setup = Between(code, "private void setupBar(", "private static EVw06PivotLabel labelOf(");
		Check(setup.Contains("if (pa == null || !pa.IsWarm || pa.LastBarTime == m_paSeen) return;") && setup.Contains("m_paSeen = pa.LastBarTime;") && setup.Contains("if (pa.NewPivotLow) offerPivot(pa.LastLow(0), day, rthEnd);") && setup.Contains("if (pa.NewPivotHigh) offerPivot(pa.LastHigh(0), day, rthEnd);"),
			"PRICEACTION read once per engine commit; layer-0 NewPivotLow / NewPivotHigh with LastLow(0) / LastHigh(0)");
		Check(code.Contains("return pv.label == EPivotLabel.HL ? EVw06PivotLabel.HL : pv.label == EPivotLabel.LH ? EVw06PivotLabel.LH : EVw06PivotLabel.Other;"), "typed EPivotLabel compares (no label strings)");

		// The offer (section 4 steps 2-4).
		string offer = Between(code, "private void offerPivot(", "private bool confirmingBar(");
		int oWin = offer.IndexOf("_Vw06Rules.InWindow(confirmEt, SkewStartHHMM, rthEnd)", StringComparison.Ordinal), oUsed = offer.IndexOf("if (m_day.Used) { logSkip(\"attempt-used\"", StringComparison.Ordinal),
			oRth = offer.IndexOf("logSkip(\"hl-outside-rth\"", StringComparison.Ordinal), oWarm = offer.IndexOf("logSkip(\"warmup\"", StringComparison.Ordinal), oProf = offer.IndexOf("logSkip(\"no-profile\"", StringComparison.Ordinal),
			oSkew = offer.IndexOf("logSkip(\"no-skew\"", StringComparison.Ordinal), oPull = offer.IndexOf("logSkip(\"no-pullback\"", StringComparison.Ordinal), oBar = offer.IndexOf("logSkip(\"no-confirm-bar\"", StringComparison.Ordinal), oArm = offer.IndexOf("armStop(", StringComparison.Ordinal);
		Check(oWin > 0 && oUsed > oWin && oRth > oUsed && oWarm > oRth && oProf > oWarm && oSkew > oProf && oPull > oSkew && oBar > oPull && oArm > oBar, "offer order: window, attempt-used, hl-outside-rth, warmup, no-profile, no-skew, no-pullback, no-confirm-bar, then the arm");
		Check(offer.Contains("if (!m_day.TryGetSnap(pv.confirmTime, out snap)") && offer.Contains("_Vw06Rules.ExtremeInRth(tradingDayKey(pv.extremeTime) == day, extremeEt, rthEnd)") && offer.Contains("tradingDayKey(pv.confirmTime) != day"),
			"the snapshot of the confirmation bar (not the extreme bar) and the HL extreme in the current RTH session (G8)");
		Check(!Regex.IsMatch(offer, @"m_day\.(Spend|Arm|Cancel)\("), "failures before the arm (warmup, no-profile, no-skew, no-pullback, no-confirm-bar, hl-outside-rth) do not use the attempt");

		// The arm (section 4 steps 4-6, section 5).
		string arm = Between(code, "private void armStop(", "private bool rollDay(");
		int aTp = arm.IndexOf("logSkip(\"trigger-passed\"", StringComparison.Ordinal), aSide = arm.IndexOf("logSkip(\"side-off\"", StringComparison.Ordinal), aGate = arm.IndexOf("string g = gateKey(day);", StringComparison.Ordinal),
			aTgt = arm.IndexOf("logSkip(\"no-target\"", StringComparison.Ordinal), aStop = arm.IndexOf("logSkip(\"stop-beyond-entry\"", StringComparison.Ordinal), aSize = arm.IndexOf("int q = proposeSize(side, trigger, structural, widened);", StringComparison.Ordinal),
			aArm = arm.IndexOf("m_day.Arm();", StringComparison.Ordinal), aSend = arm.IndexOf("sendStop(q)", StringComparison.Ordinal);
		Check(aTp > 0 && aSide > aTp && aGate > aSide && aTgt > aGate && aStop > aTgt && aSize > aStop && aArm > aSize && aSend > aArm, "arm order: trigger-passed, side-off, gates, no-target, stop-beyond-entry, the sizer, Arm, then exitPlan + the first Send");
		Check(arm.Contains("_Vw06Rules.TriggerPassed(side, Bars.Close[0], trigger)") && arm.Contains("double target = roundPx(EPriceRole.Target, side > 0, snap.DevPoc);") && arm.Contains("_Vw06Rules.SigmaStop(side, snap.Vwap, snap.Sigma, side > 0 ? StopSigmaLong : StopSigmaShort)")
			&& arm.Contains("_Vw06Rules.Widen(side, trigger, structural, m_floorTicks * tick)"), "trigger-passed on the current Data1 close; stop VWAP -/+ StopSigma x sigma widened to the floor; target the developing POC");
		Check(Count(arm, "m_day.Spend();") == 5 && arm.Contains("if (q < 1) { m_day.Cancel(); sizeZero(side, trigger, widened);"), "trigger-passed / side-off / gate / no-target / stop-beyond-entry / size-0 at the arm use the attempt");
		Check(Count(arm, "signal(side, trigger,") == 7 && code.Contains("logSignal(ID, side, price, double.IsNaN(stop) ? price : stop, ctx, taken);") && code.Contains("journalArm(name, entry, widened, m_day.Target, ctx);"), "logSignal for every arm, traded or skipped; journalArm on the armed path");

		// The pending stop (section 5).
		string pend = Between(code, "private void pendingBar(", "private bool sendStop(");
		int pBroken = pend.IndexOf("cancelPending(\"hl-broken\"", StringComparison.Ordinal), pExp = pend.IndexOf("cancelPending(\"expired\"", StringComparison.Ordinal), pSide = pend.IndexOf("cancelPending(\"side-off\"", StringComparison.Ordinal),
			pGate = pend.IndexOf("cancelPending(g,", StringComparison.Ordinal), pSize = pend.IndexOf("cancelPending(\"size-0\"", StringComparison.Ordinal), pSend = pend.IndexOf("sendStop(q);", StringComparison.Ordinal);
		Check(pBroken > 0 && pExp > pBroken && pSide > pExp && pGate > pSide && pSize > pGate && pSend > pSize && pend.Contains("m_day.FiveMinuteClose();") && pend.Contains("tradingDayKey(m_t5) == day"),
			"pending: hl-broken on a new 5-minute close, expiry, side, gates, size-0, then the resend");
		string send = Between(code, "private bool sendStop(", "private void cancelPending(");
		Check(send.Contains("if (q != m_restQty || !GxArmed)") && send.Contains("configureGx(trigger, m_day.Target);") && send.Contains("exitPlan(side > 0, trigger, m_day.Stop, q, market(m_day.Stop), name)") && send.Contains("(entryOpen() ? m_leStp : null)?.Send(trigger, q);") && send.Contains("(entryOpen() ? m_seStp : null)?.Send(trigger, q);"),
			"sendStop: exitPlan again whenever q != m_restQty || !GxArmed, every entry Send through entryOpen()");
		Check(Between(code, "private void cancelPending(", "private void setupBar(").Contains("if (GxArmed) exitDisarm();"), "every cancel disarms GX (exitDisarm when GxArmed)");
		Check(!Regex.IsMatch(code, @"(?<![\w.?])m_(le|se)Stp\.Send\("), "no entry Send outside entryOpen()");
		Check(code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "entryOpen(): the date-aware cut-off with NoEntryMinutesBeforeFlat");

		// Gates (section 4 step 5, section 7).
		string gate = Between(code, "private string gateKey(", "private string gateDetail(");
		Check(code.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }") && gate.Contains("if (rollDay(day)) return \"roll-window\";") && gate.Contains("if (EventBlackout) return \"event-blackout\";") && gate.Contains("if (newsWindow()) return \"news\";") && gate.Contains("if (!entryOpen()) return \"entry-cutoff\";"),
			"gates: roll window (IsRollWindow(day) || rollOn(1)), event-blackout, news, entry-cutoff");
		Check(code.Contains("return !double.IsNaN(m) && m > 0 && m < NewsExitMinutes + barMinutes(1);") && code.Contains("var e = EventCalendar; return e != null ? e.MinutesTo(EEventTier.T1) : double.NaN;"), "newsWindow / minutesToNews as PS-25 / PS-19");
		Check(code.Contains("private bool sideOff(int side) { return _Vw06Rules.SideOff(side, Side != ESide.ShortOnly, Side != ESide.LongOnly); }"), "Side input: LongOnly blocks the short side, ShortOnly the long side");

		// GX (section 5).
		string gx = Between(code, "private void configureGx(", "private ExitMarket market(");
		foreach (string f in new[] { "GxConfig.InitialStop = EInitialStop.EntryProvided;", "GxConfig.BreakEven = EBreakEven.Off;", "GxConfig.TargetMode = ETargetMode.SingleTarget;", "GxConfig.FinalTargetUnit = ETriggerUnit.Points;",
			"GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);", "GxConfig.TrailMode = ETrailMode.None;", "GxConfig.SessionExit = ESessionExit.FlatBy;", "GxConfig.FlatByHHMM = -1;", "GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;",
			"GxConfig.MaxHoldDays = 0;", "GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;", "GxConfig.NewsExitMinutes = NewsExitMinutes;" })
			Check(gx.Contains(f), "GX explicit field: " + f);
		Check(code.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);") && code.Contains("mkt.EntryStop = structural; mkt.SignalLow = m_sigLow; mkt.SignalHigh = m_sigHigh;"), "ExitMarket: Data1 minutes, the structural stop and the confirming 5-minute bar");

		// Logging (section 9).
		foreach (string k in new[] { "warmup", "no-profile", "no-skew", "no-pullback", "no-confirm-bar", "hl-outside-rth", "trigger-passed", "no-target", "stop-beyond-entry", "hl-broken", "expired", "roll-window", "news", "event-blackout", "side-off", "size-0", "attempt-used", "entry-cutoff" })
			Check(code.Contains("\"" + k + "\""), "skip reason " + k + " is logged (section 9)");
		Check(code.Contains("trace(ETraceLevel.Verbose, ID + \" PIVOT side(\"") && code.Contains("ID + \" SIGNAL side(\"") && code.Contains("ID + \" EXIT side(\"") && code.Contains("ID + \" CFG v(\""), "VW-06 PIVOT (Verbose), SIGNAL, EXIT and CFG lines");
		string cfg = Between(code, "private void logCfg()", "private double minutesToNews()");
		Check(cfg.Contains("floorTicks(") && cfg.Contains("roll(") && cfg.Contains("skewSigma(") && cfg.Contains("vwapAnchor(") && cfg.Contains("side("), "CFG names floorTicks, roll, skewSigma, vwapAnchor and side");
		Check(code.Contains("risk$/ct("), "size-0 skips name the risk$ per contract (the SIZE line names the binding cap)");
		Check(Regex.IsMatch(code, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(code, @"\.ToString\(\s*""[hH]{2}:mm"""), "TimeSpan formats escape the colon, invariant culture");
		Check(!calc.Contains("ETraceLevel.Journal"), "CalcBar writes no Journal line itself (journal lines are in helpers, once per event)");
		Check(!code.Contains("File.WriteAllText") && !code.Contains("StreamWriter"), "logging goes through the base trace (per-line File.AppendAllText)");
	}
}
