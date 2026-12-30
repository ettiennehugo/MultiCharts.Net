using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring the off-MC rules cannot run (the cost floor, Create / StartCalc order, the range
// profile and single prints, PRICEACTION on Data2, the input header, typed APIs, the intra-bar order, m_open, the scan window, the zone failure, the
// pending-stop lifecycle, the entry path, the GX and EX-05 wiring, the logging). Paths are relative to tests/Ps20Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Ps20.cs")).Replace("\r\n", "\n");
		string code = Regex.Replace(src, @"//[^\n]*", "");

		// File layout (section 10): the pure rules outside #if !PS20_OFFMC, the strategy class inside it; class and file name kept (section 14 item 8).
		int iIf = code.IndexOf("#if !PS20_OFFMC", StringComparison.Ordinal), iRules = code.IndexOf("internal static class _Ps20Rules", StringComparison.Ordinal),
			iDay = code.IndexOf("internal sealed class _Ps20Day", StringComparison.Ordinal), iCls = code.IndexOf("public class _PS_20_SinglePrintInitiative : _VolumeProfileFuturesBase", StringComparison.Ordinal);
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iDay > 0 && iDay < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _Ps20Rules / _Ps20Day outside #if !PS20_OFFMC, _PS_20_SinglePrintInitiative inside it");
		Check(src.Contains("// Rules version: specs/strategies/20-ps-20-single-print-pullback-continuation.md Rev 1.2") && code.Contains("private const string RulesVersion = \"spec20-rev1.2\";"), "header and CFG name spec 20 Rev 1.2");
		Check(code.Contains("public _PS_20_SinglePrintInitiative(object _ctx) : base(_ctx)") && code.Contains("[IOGMode(IOGMode.Disabled)]"), "class kept, IOG disabled");
		Check(code.Contains("protected override string PortfolioFamily { get { return \"PS\"; } }"), "M-PORT: PortfolioFamily = PS (section 6)");
		Check(!Regex.IsMatch(code, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bentryGateNeeds\(|\bsandboxBook\(|\bRestingEntry\b|\bm_resting\b|\bhonorExit\(|\blbBar\(|\brequireRing\(|\bringAgo\(|\bm_chk\b|\bchkDay\("),
			"rebuild: the port's Gate, ExitMode EGxPreset, honorExit, hostGate / entryCutoff, sandboxBook / RestingEntry, the Data1 ring and m_chk / chkDay are gone (section 12)");
		Check(!code.Contains("[Obsolete") && !Regex.IsMatch(code, @"\bESandbox\w*|\bScaleQty\b"), "clean API: no [Obsolete] members, no sandbox-era sizing enums");
		Check(!Regex.IsMatch(code, @"Enum\.Parse|Enum\.TryParse|GetProperty\(|GetField\(|GetMethod\(|InvokeMember\("), "typed MultiCharts APIs only: no Enum.Parse by name, no reflection by member name");
		Check(src.Contains("// Chart: Data1 = 1-minute. Data2 = 5-minute. Data3 = 1-day (AdvDataStream)."), "header section 8: Data2 = 5-minute, Data3 = 1-day");

		// Create (sections 3, 5, 7).
		string create = Between(code, "protected override void Create()", "protected override void StartCalc()");
		Check(create.Contains("RangeProfiles.enabled = true;") && create.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;"), "Create: RangeProfiles on (I7 :158) and the roll table");
		Check(create.Contains("PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;"), "Create: PRICEACTION on Data2 (locked item 3)");
		Check(create.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"), "Create: the event calendar is enabled (PS-24:650)");
		Check(create.Contains("GxOrderPrefix = \"PS20\"; createGxOrders();") && create.Contains("OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, \"PS20LE\", EOrderAction.Buy))") && create.Contains("OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, \"PS20SE\", EOrderAction.SellShort))")
			&& Count(code, "OrderCreator.") == 2, "Create: GX orders with prefix PS20 and only the two stop entries PS20LE / PS20SE (Contracts.UserSpecified); no host exit orders");
		Check(!code.Contains("DevelopingSource =") && !code.Contains("NeedsDaily"), "no DevelopingSource / NeedsDaily: the zone uses RangeProfile only (spec 20 section 12, :854 not applicable)");

		// StartCalc order.
		string start = Between(code, "protected override void StartCalc()", "private void resetRun()");
		string first = start.Substring(start.IndexOf('{') + 1).TrimStart();
		Check(first.StartsWith("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));", StringComparison.Ordinal), "StartCalc: sizerNeeds is the first statement (#159)");
		int iBase = start.IndexOf("base.StartCalc();", StringComparison.Ordinal), ipa = start.IndexOf("PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;", StringComparison.Ordinal);
		Check(ipa > 0 && ipa < iBase, "StartCalc: PRICEACTION on Data2 re-applied before base.StartCalc");
		Check(Regex.IsMatch(start, @"DvpConfig\.journalFits = DvpConfig\.journalRails = traceOn\(ETraceLevel\.Verbose\);[^;]*base\.StartCalc\(\);"), "StartCalc: DVP journals Verbose before base.StartCalc");
		Check(Regex.IsMatch(start, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "StartCalc: resetRun then ensureFloor right after base.StartCalc (the no-cost-row Warning at startup)");
		Check(code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Count(code, "optionalCostFloor(") == 1 && !code.Contains("requireCostFloor(") && Between(code, "private void resetRun()", "private void resetTrade()").Contains("m_floorResolved = false;"),
			"cost floor: optionalCostFloor(1) resolved once per run behind m_floorResolved (reset in resetRun); no requireCostFloor in the host");
		Check(start.Contains("_Ps20Rules.InputProblems(") && start.Contains("trace(ETraceLevel.Error,") && start.Contains("throw new ArgumentException(msg);") && !start.Contains("\"SIZE"), "StartCalc: invalid inputs log an Error and throw ArgumentException (section 8.1); no SIZE exception from the host");

		// Inputs: 15 strategy + 6 sizer.
		var inputs = Regex.Matches(code, @"\[Input\]\s*public\s+[\w\.]+\s+(\w+)");
		Check(inputs.Count == 21, "inputs: " + inputs.Count + " [Input] properties (15 strategy + 6 sizer)");
		Check(code.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && code.Contains("public enum EPs20Depth { UpperHalf, TopOfZone }") && code.Contains("public enum EPs20Exit { ZoneTarget, Trail }")
			&& Regex.IsMatch(code, @"\[Input\]\s*public\s+ESide\s+Side\b") && Regex.IsMatch(code, @"\[Input\]\s*public\s+EPs20Depth\s+EntryDepth\b") && Regex.IsMatch(code, @"\[Input\]\s*public\s+EPs20Exit\s+ExitMode\b"), "typed nested ESide / EPs20Depth / EPs20Exit inputs (section 8.1)");
		foreach (string pair in new[] { "ZoneMinTicks", "TopTicks", "TargetZone", "EntryValidBars" })
			Check(Regex.IsMatch(code, @"\[Input\]\s*public\s+(double|int)\s+" + pair + @"Long\b") && Regex.IsMatch(code, @"\[Input\]\s*public\s+(double|int)\s+" + pair + @"Short\b"), "Long / Short pair: " + pair + " (section 8.2)");
		string ctor = Between(code, "public _PS_20_SinglePrintInitiative(object _ctx) : base(_ctx)", "protected override string PortfolioFamily");
		Check(ctor.Contains("NoEntryMinutesBeforeFlat = 25;") && ctor.Contains("Side = ESide.Both; EntryDepth = EPs20Depth.UpperHalf; ExitMode = EPs20Exit.ZoneTarget;") && ctor.Contains("ZoneMinTicksLong = 4; ZoneMinTicksShort = 4;") && ctor.Contains("TopTicksLong = 2; TopTicksShort = 2;")
			&& ctor.Contains("TargetZoneLong = 0.5; TargetZoneShort = 0.5;") && ctor.Contains("EntryValidBarsLong = 2; EntryValidBarsShort = 2;") && ctor.Contains("ZoneStartHHMM = 1000; ZoneEndHHMM = 1200;") && ctor.Contains("NewsExitMinutes = 0;"),
			"constructor: the locked defaults (Both, UpperHalf, ZoneTarget, 4 / 2 ticks, 0.5 x height, 2 bars, 10:00-12:00 ET, news off, cut-off 25)");
		Check(ctor.Contains("RiskPct = _PortSize.RiskPctDefault;") && ctor.Contains("AdvDataStream = _PortSize.AdvDataStreamDefault;") && ctor.Contains("SizingMode = ESizingMode.ThreeCap;") && ctor.Contains("AllocationPct = _PortSize.AllocationPctClassDefault;") && ctor.Contains("MaxAdvPct = _PortSize.MaxAdvPctDefault;") && ctor.Contains("FixedContracts = _PortSize.FixedContractsDefault;"),
			"sizer inputs use the _PortSize defaults (RiskPct 0.01, AdvDataStream 0 = unset)");
		foreach (Match m in inputs)
		{
			string name = m.Groups[1].Value;
			var hm = Regex.Match(src, @"// Input: [^\n]*\b" + name + @"\b[^\n]*\n((?://(?! Input:)[^\n]*\n)+)");
			bool ok = hm.Success;
			if (ok) foreach (string f in new[] { "// Purpose:", "// Default:", "// Units:", "// Range:", "// Effect:", "// Interactions:", "// Fixed or research-tuned:" }) ok &= hm.Groups[1].Value.Contains(f);
			if (ok) ok = !Regex.IsMatch(hm.Groups[1].Value, @"// Range:\s*(—|-|Not applicable)?\s*\n") && !hm.Groups[1].Value.Contains("—");
			Check(ok, "header section 17: " + name + " has Purpose / Default / Units / Range / Effect / Interactions / Fixed or research-tuned with an explicit Range");
		}
		Check(src.Contains("// Input: ZoneStartHHMM") && src.Contains("// Default: 1000 (10:00 ET)") && src.Contains("// Units: multiple of the zone height (not a percentage)") && !Regex.IsMatch(code, @"Pct\w*\s*/\s*100\b"), "header: ZoneStartHHMM documented (B3); TargetZone is a multiple, no Pct / 100");

		// Intra-bar order (section 4).
		string calc = Between(code, "protected override void CalcBar()", "private bool readData2()");
		int c1 = calc.IndexOf("bool new5 = readData2();", StringComparison.Ordinal), c2 = calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), c3 = calc.IndexOf("exitBar();", StringComparison.Ordinal),
			c4 = calc.IndexOf("if (m_armed && !GxArmed)", StringComparison.Ordinal), c5 = calc.IndexOf("if (!IsExist(2)) { logMissingData(\"Data2\"); return; }", StringComparison.Ordinal), c6 = calc.IndexOf("setupBar(day, et, closeEt, new5);", StringComparison.Ordinal);
		Check(c1 > 0 && c2 > c1 && c3 > c2 && c4 > c3 && c5 > c4 && c6 > c5, "intra-bar order: new 5-minute flag, GxMinutesToNews, exitBar, fill check, Data2 guard, setup");
		Check(calc.Contains("if (Bars.Status != EBarState.Close) return;") && calc.Contains("else if (GxInvalidate) GxInvalidate = false;") && !code.Contains("GxInvalidate = true"), "closed Data1 bars only; GxInvalidate never set and cleared when flat");
		Check(calc.Contains("if (m_armed && !GxArmed) { m_armed = false; m_restQty = 0; m_day.Cancel(\"filled-stopped\"); return; }"), "fill-and-stop on one bar: armed && !GxArmed while flat uses the attempt (PS-07:638)");
		Check(code.Contains("HtfClosedBar(SignalDs, 0, out t, out o, out h, out l, out c, out v);") && code.Contains("if (t == m_t5) return false;"), "Data2: one closed 5-minute bar read per Data1 bar through HtfClosedBar");

		// The setup (section 4).
		string setup = Between(code, "private void setupBar(", "private void scanZone(");
		Check(setup.Contains("_Ps20Rules.OpenBar(IsRthValueBarEt(et), closeEt, Session != null ? Session.rthOpen : 0)") && setup.Contains("m_open = Bars.Time[0]; m_day.Open(m_open);") && !Regex.IsMatch(code, @"IsRth\(\)\s*&&\s*m_open"), "B1: m_open on the first RTH value bar after 09:30, never from IsRth() on the 09:30 bar");
		int s1 = setup.IndexOf("_Ps20Rules.InScanWindow(et5, ZoneStartHHMM, ZoneEndHHMM)", StringComparison.Ordinal), s2 = setup.IndexOf("_Ps20Rules.PastZoneEnd(closeEt, ZoneEndHHMM)", StringComparison.Ordinal), s3 = setup.IndexOf("m_day.FiveMinuteClose();", StringComparison.Ordinal),
			s4 = setup.IndexOf("_Ps20Rules.BeyondFarEdge(side, m_c5,", StringComparison.Ordinal), s5 = setup.IndexOf("if (k == EPs20Pivot.ZoneFilled)", StringComparison.Ordinal), s6 = setup.IndexOf("if (m_day.Pending) { pendingBar(day, closeEt); return; }", StringComparison.Ordinal),
			s7 = setup.IndexOf("if (m_day.Locked && !_Ps20Rules.OpeningBlock(closeEt)) armStop(day, closeEt);", StringComparison.Ordinal);
		Check(s1 > 0 && s2 > s1 && s3 > s2 && s4 > s3 && s5 > s4 && s6 > s5 && s7 > s6, "setup order: scan window, no-zone deadline, 5-minute close count, zone failure by close, by pivot, pending stop, 09:45 arm");
		Check(setup.Contains("logSkip(\"no-zone\"") && setup.Contains("if (m_day.Searching)") && setup.Contains("if (k == EPs20Pivot.OutsideBand) m_day.OutsideBand();") && setup.Contains("else if (k == EPs20Pivot.Signal) signalNow = lockSignal(pv);"), "no-zone; the signal only while searching; outside the band keeps scanning (I4)");
		string scan = Between(code, "private void scanZone(", "private _Pivot newPivot()");
		Check(scan.Contains("Bars.Time[1] < m_open) return;") && scan.Contains("dev = RangeProfile(1, m_open, Bars.Time[1]);") && scan.Contains("SinglePrints(dev, ZoneMinTicksLong)") && scan.Contains("SinglePrints(dev, ZoneMinTicksShort)")
			&& scan.Contains("_Ps20Rules.PickZone(longRuns, shortRuns, dev.val, dev.vah, Bars.Close[0], out side, out lo, out hi)") && scan.Contains("m_day.Latch(side, lo, hi, dev.val, dev.vah, Bars.Time[1], m_t5);") && scan.Contains("if (dev == null || dev.crossesRoll) return;"),
			"scan: RangeProfile(1, m_open, Bars.Time[1]) through the previous bar, SinglePrints per side, nearest zone to the Data1 close, latch time = the 5-minute close; null across a splice gives no zone");
		Check(code.Contains("if (pa == null || !pa.IsWarm || pa.LastBarTime == m_paSeen) return null;") && code.Contains("pv.label == EPivotLabel.HL ? EPs20PivotLabel.HL : pv.label == EPivotLabel.LH ? EPs20PivotLabel.LH : EPs20PivotLabel.Other"),
			"PRICEACTION commits consumed once; the typed EPivotLabel mapped to the rules' label");
		Check(code.Contains("tradingDayKey(pv.confirmTime) == day") && code.Contains("m_day.LatchTime, pv.price, m_day.ZoneLow, m_day.ZoneHigh, EntryDepth == EPs20Depth.TopOfZone, side > 0 ? TopTicksLong : TopTicksShort, orderTick())"), "pivot classification against the latch time, the zone and the band (I1, I4)");
		string lockS = Between(code, "private bool lockSignal(", "private bool confirmingBar(");
		Check(lockS.Contains("Session.rthHigh : Session.rthLow") && lockS.Contains("_Ps20Rules.ZoneStop(side, m_day.ZoneLow, m_day.ZoneHigh, tick)") && lockS.Contains("_Ps20Rules.Trigger(side, h, l, tick)"), "signal: trigger beyond the confirming bar, zone stop, ZoneTarget from the session extreme on the signal bar (frozen)");

		// Arm / pending (sections 4 steps 6-8, 5).
		string arm = Between(code, "private void armStop(", "private void pendingBar(");
		int a1 = arm.IndexOf("sideOff(side)", StringComparison.Ordinal), a2 = arm.IndexOf("gateKey(day)", StringComparison.Ordinal), a3 = arm.IndexOf("_Ps20Rules.TriggerPassed(", StringComparison.Ordinal),
			a4 = arm.IndexOf("_Ps20Rules.TargetOk(", StringComparison.Ordinal), a5 = arm.IndexOf("proposeSize(side, trigger, structural, widened)", StringComparison.Ordinal), a6 = arm.IndexOf("m_day.Arm();", StringComparison.Ordinal), a7 = arm.IndexOf("sendStop(q)", StringComparison.Ordinal);
		Check(a1 > 0 && a2 > a1 && a3 > a2 && a4 > a3 && a5 > a4 && a6 > a5 && a7 > a6, "arm: side, gates, trigger-passed (I3), no-target, sizer, attempt used, first send");
		Check(arm.Contains("ExitMode == EPs20Exit.ZoneTarget && !_Ps20Rules.TargetOk(side, target, trigger, orderTick())"), "no-target only with ZoneTarget");
		string pend = Between(code, "private void pendingBar(", "private bool sendStop(");
		int p1 = pend.IndexOf("_Ps20Rules.Expired(m_day.BarsSinceSend, valid)", StringComparison.Ordinal), p2 = pend.IndexOf("_Ps20Rules.TriggerPassed(", StringComparison.Ordinal), p3 = pend.IndexOf("gateKey(day)", StringComparison.Ordinal), p4 = pend.IndexOf("proposeSize(", StringComparison.Ordinal), p5 = pend.IndexOf("sendStop(q);", StringComparison.Ordinal);
		Check(p1 > 0 && p2 > p1 && p3 > p2 && p4 > p3 && p5 > p4, "pending: expiry, trigger-passed on resend (I3), gates, sizer, resend");
		string send = Between(code, "private bool sendStop(", "private void cancelPending(");
		Check(send.Contains("if (q != m_restQty || !GxArmed)") && send.Contains("exitPlan(side > 0, trigger, m_day.Stop, q, market(m_day.Stop), name)") && send.Contains("GxTrailLow = double.NegativeInfinity; GxTrailHigh = double.PositiveInfinity;")
			&& send.Contains("(entryOpen() ? m_leStp : null)?.Send(trigger, q);") && send.Contains("(entryOpen() ? m_seStp : null)?.Send(trigger, q);"), "send: exitPlan again when q != m_restQty || !GxArmed, stop entries through entryOpen()");
		Check(Between(code, "private void cancelPending(", "private bool rollDay(").Contains("if (GxArmed) exitDisarm();") && Between(code, "private void zoneFilled(", "private void armStop(").Contains("if (GxArmed) exitDisarm();") && code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"),
			"cancel and zone failure disarm GX; the entry cut-off is the own-entry entryOpen()");
		Check(code.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }") && code.Contains("if (EventBlackout) return \"event-blackout\";") && code.Contains("if (newsWindow()) return \"news\";") && code.Contains("if (!entryOpen()) return \"cutoff\";"), "gates: roll window, EventBlackout, news window, cut-off");
		Check(!Regex.IsMatch(code, @"(?<![\w.?])m_(le|se)Stp\.Send\("), "entries are sent only through entryOpen()");

		// GX (section 5).
		string gx = Between(code, "private void configureGx(", "private ExitMarket market(");
		Check(gx.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && gx.Contains("GxConfig.BreakEven = EBreakEven.Off;") && gx.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && gx.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;")
			&& gx.Contains("GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);") && gx.Contains("GxConfig.TargetMode = ETargetMode.None;") && gx.Contains("GxConfig.TrailMode = ETrailMode.BarExtreme; GxConfig.TrailStart = ETrailStart.Immediately;")
			&& gx.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && gx.Contains("GxConfig.FlatByHHMM = -1;") && gx.Contains("GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;") && gx.Contains("GxConfig.MaxHoldDays = 0;")
			&& gx.Contains("GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;") && gx.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;"), "GX: every field set explicitly (section 5)");
		Check(code.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);") && code.Contains("mkt.FloorTicks = m_floorTicks;"), "GX market: Data1 bar minutes, the floor ticks");
		Check(Between(code, "private void manage()", "private void ex05()").Contains("if (ExitMode == EPs20Exit.Trail) ex05();") && code.Contains("GxTrailLow = lo; GxTrailHigh = hi;"), "EX-05 only in the Trail cell, the raw pivot price");

		// Logging (section 9).
		foreach (string key in new[] { "no-zone", "zone-filled", "no-target", "trigger-passed", "expired", "roll-window", "news", "event-blackout", "side-off", "size-0", "attempt-used" })
			Check(code.Contains("\"" + key + "\""), "skip reason present: " + key);
		foreach (string line in new[] { "ID + \" CFG v(", "ID + \" ZONE side(", "ID + \" SIGNAL side(", "ID + \" DAY day(", "ID + \" ARM \"", "ID + \" EXIT side(", "ID + \" TRAIL side(" })
			Check(code.Contains(line), "log line: " + line);
		Check(code.Contains(") profileThrough(") && code.Contains(") latchTime(") && code.Contains(") devVal(") && code.Contains(") devVah(") && code.Contains(") checks5m(") && code.Contains(") hlOutsideBand(") && code.Contains(") result(") && code.Contains(") rthExtreme(") && code.Contains(") pivotTime("),
			"ZONE / DAY / SIGNAL fields (section 9)");
		Check(code.Contains("zoneStart(") && code.Contains("zoneEnd(") && code.Contains("floorTicks(") && code.Contains("entryDepth(") && code.Contains("zoneMinTicks("), "CFG prints ZoneStartHHMM / ZoneEndHHMM, the floor, EntryDepth and ZoneMinTicks");
		Check(code.Contains("logSignal(ID, side, price,") && code.Contains("journalArm(name, entry, widened,"), "logSignal / journalArm for every armed signal, traded or skipped");
		Check(Regex.IsMatch(code, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(code, @"\.ToString\(\s*""[hH]{2}:mm") && !code.Contains("$\"") && !Regex.IsMatch(code, @":HH:mm\}"), "I8: invariant HH:mm with the escaped colon; no interpolated strings (C# 7.3 style)");
		Check(Regex.Matches(code, @"logSkip\(").Count >= 10 && !code.Contains("trace(ETraceLevel.Info, ID + \" SKIP"), "skips go through the rate-limited logSkip");
		Check(code.Contains("if (m_day.Day == DateTime.MinValue || !m_day.Opened || !traceOn(ETraceLevel.Info)) return;") && Between(code, "private void newDay(", "private void setupBar(").Contains("dayLine();"), "DAY: one line per trading day with an RTH open, written at the day roll");
	}
}
