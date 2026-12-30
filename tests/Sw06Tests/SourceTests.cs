using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring the off-MC rules cannot run (the cost floor, Create / StartCalc order, M-DAILY on Data2,
// the input header, typed APIs, the intra-bar order, the pending-stop lifecycle, the entry path, the GX wiring, the logging). Paths are relative to tests/Sw06Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "Sw06.cs")).Replace("\r\n", "\n");
		string code = Regex.Replace(src, @"//[^\n]*", "");

		// Layout and identity (sections 10, 14 item 10).
		int iIf = code.IndexOf("#if !SW06_OFFMC", StringComparison.Ordinal), iRules = code.IndexOf("internal static class _Sw06Rules", StringComparison.Ordinal),
			iWeek = code.IndexOf("internal sealed class _Sw06Week", StringComparison.Ordinal), iCls = code.IndexOf("public class _SW_06_WeeklyIBMon : _VolumeProfileFuturesBase", StringComparison.Ordinal);
		Check(iIf > 0 && iRules > 0 && iRules < iIf && iWeek > 0 && iWeek < iIf && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: _Sw06Rules / _Sw06Week outside #if !SW06_OFFMC, _SW_06_WeeklyIBMon inside it");
		Check(src.Contains("// Rules version: specs/strategies/33-sw-06-weekly-ib-breakout-acceptance.md Rev 1.3") && code.Contains("private const string RulesVersion = \"spec33-rev1.3\";"), "header and CFG name spec 33 Rev 1.3");
		Check(code.Contains("public _SW_06_WeeklyIBMon(object _ctx) : base(_ctx)") && code.Contains("[IOGMode(IOGMode.Disabled)]"), "class kept, IOG disabled");
		Check(code.Contains("protected override string PortfolioFamily { get { return \"SW\"; } }"), "M-PORT: PortfolioFamily = SW (section 6)");
		Check(!Regex.IsMatch(code, @"\bEEntryGate\b|\bEGxPreset\b|\bhostGate\(|\bentryCutoff\(|\bentryGateNeeds\(|\bsandboxBook\(|\bRestingEntry\b|\bm_resting\b|\bhonorExit\(|\blbBar\(|\brequireRing\(|\bringAgo\(|\bwiden\("),
			"rebuild: the port's Gate, ExitMode EGxPreset, honorExit, hostGate / entryCutoff, sandboxBook / RestingEntry, widen() and the Data1 ring are gone (section 12)");
		Check(!code.Contains("[Obsolete") && !Regex.IsMatch(code, @"\bESandbox\w*|\bScaleQty\b"), "clean API: no [Obsolete] members, no sandbox-era sizing enums");
		Check(!Regex.IsMatch(code, @"Enum\.Parse|Enum\.TryParse|GetProperty\(|GetField\(|GetMethod\(|InvokeMember\("), "typed MultiCharts APIs only: no Enum.Parse by name, no reflection by member name");
		Check(src.Contains("// Chart: Data1 = 1-minute.\n") && src.Contains("// Data2 = 1-day (daily ATR20d and ADV20)") && !src.Contains("Data2 = 60-minute"), "header section 8: Data1 = 1-minute, Data2 = 1-day (was 60-minute)");
		Check(src.Contains("// Exit orders: GX. Stop at the midpoint, widened to the cost floor. Target is one weekly-IB range. MaxHoldDays is 2 (Wednesday entry) or 1 (Thursday entry)."), "header exit line (G8) matches the hold regex with 2");

		// Create / StartCalc (sections 3, 6, 12).
		string create = Between(code, "protected override void Create()", "protected override void StartCalc()");
		string start = Between(code, "protected override void StartCalc()", "private void resetRun()");
		Check(create.Contains("NeedsDaily = true; DailyConfig.dataStream = 2; DailyConfig.atrLength = 20; DailyConfig.atrRestartOnRoll = false;") && create.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;"), "Create: M-DAILY on Data2, roll table from the profile");
		Check(create.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"), "Create: the event calendar on (T1 -2/+10, no flatten)");
		Check(create.Contains("GxOrderPrefix = \"SW06\"; createGxOrders();") && create.Contains("\"SW06LE\", EOrderAction.Buy") && create.Contains("\"SW06SE\", EOrderAction.SellShort") && Count(code, "OrderCreator.") == 2 && Count(create, "OrderCreator.Stop(") == 2,
			"orders: SW06LE / SW06SE stops; GX owns SW06LS / LT / LX / LF (no host exit orders)");
		Check(Regex.IsMatch(start, @"StartCalc\(\)\s*\{\s*sizerNeeds\(SizerInputs\.Of\(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream\)\);"), "StartCalc: sizerNeeds is the first statement");
		int iNeeds = start.IndexOf("NeedsDaily = true; DailyConfig.dataStream = 2;", StringComparison.Ordinal), iBase = start.IndexOf("base.StartCalc();", StringComparison.Ordinal);
		Check(iNeeds > 0 && iBase > iNeeds && start.Contains("DailyConfig.atrLength = 20;"), "StartCalc: NeedsDaily / DailyConfig.dataStream = 2 re-applied before base.StartCalc");
		Check(Regex.IsMatch(start, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);") && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && Count(code, "optionalCostFloor(") == 1 && !code.Contains("requireCostFloor(")
			&& Between(code, "private void resetRun()", "private void resetTrade()").Contains("m_floorResolved = false;"),
			"cost floor: optionalCostFloor(1) resolved once per run behind m_floorResolved (reset in resetRun); no-cost row = one startup Warning, no throw");
		Check(start.Contains("_Sw06Rules.InputProblems(") && start.Contains("m_invalid = true;") && start.Contains("trace(ETraceLevel.Error,"), "StartCalc: invalid inputs log an Error and stop trading this run");
		string reset = Between(code, "private void resetRun()", "private void resetTrade()");
		Check(reset.Contains("m_week.Reset(); m_hours.Reset(); m_atr.Reset(); m_ibHistory.Clear();") && reset.Contains("m_armed = false;"), "resetRun clears the week, the 60-minute builder, ATR14(60m), the narrow-IB history and the pending state (recalc starts clean)");

		// Inputs (section 8).
		var inputs = Regex.Matches(code, @"\[Input\]\s*public\s+[\w\.]+\s+(\w+)");
		Check(inputs.Count == 17, "inputs: " + inputs.Count + " [Input] properties (11 strategy + 6 sizer)");
		Check(code.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && Regex.IsMatch(code, @"\[Input\]\s*public\s+ESide\s+Side\b") && Regex.IsMatch(code, @"\[Input\]\s*public\s+bool\s+NarrowIbFilter\b") && Regex.IsMatch(code, @"\[Input\]\s*public\s+int\s+NarrowLookbackWeeks\b"),
			"typed nested ESide; NarrowIbFilter bool; NarrowLookbackWeeks int (section 8.1)");
		foreach (string pair in new[] { "Delta60Atr", "EntryValidBars", "TargetRange" })
			Check(Regex.IsMatch(code, @"\[Input\]\s*public\s+(double|int)\s+" + pair + @"Long\b") && Regex.IsMatch(code, @"\[Input\]\s*public\s+(double|int)\s+" + pair + @"Short\b"), "Long / Short pair: " + pair + " (section 8.2)");
		Check(code.Contains("NoEntryMinutesBeforeFlat = 25;") && code.Contains("Side = ESide.Both;") && code.Contains("NarrowIbFilter = false; NarrowLookbackWeeks = 20;") && code.Contains("Delta60AtrLong = 0.10; Delta60AtrShort = 0.10;")
			&& code.Contains("EntryValidBarsLong = 2; EntryValidBarsShort = 2;") && code.Contains("TargetRangeLong = 1.0; TargetRangeShort = 1.0;") && code.Contains("NewsExitMinutes = 0;")
			&& code.Contains("SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault;"), "constructor defaults are the locked section 8.1 / 14 values; RiskPct 0.01 fraction default");
		foreach (string inp in new[] { "Side", "NarrowIbFilter", "NarrowLookbackWeeks", "Delta60AtrLong", "Delta60AtrShort", "EntryValidBarsLong", "EntryValidBarsShort", "TargetRangeLong", "TargetRangeShort", "NewsExitMinutes", "NoEntryMinutesBeforeFlat", "SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream" })
		{
			int i = src.IndexOf("// Input: " + inp + "\n", StringComparison.Ordinal);
			string blk = i < 0 ? "" : src.Substring(i, Math.Max(0, (src.IndexOf("\n//\n", i, StringComparison.Ordinal) < 0 ? src.Length : src.IndexOf("\n//\n", i, StringComparison.Ordinal)) - i));
			Check(i >= 0 && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—") && !blk.Contains("// Range: Not applicable"),
				"header section 17: " + inp + " has all seven fields with an explicit Range");
		}
		Check(!Regex.IsMatch(code, @"/\s*100\b") && !src.Contains("0 to 100"), "fraction inputs: no 0-100 values and no /100");

		// The intra-bar order (section 4) and RTH by ET close time.
		string calc = Between(code, "protected override void CalcBar()", "private void newWeek(");
		int iWk = calc.IndexOf("newWeek(wk);", StringComparison.Ordinal), iBar = calc.IndexOf("weekBar(day, closeEt, rth);", StringComparison.Ordinal), iFill = calc.IndexOf("onFill(pos, day);", StringComparison.Ordinal),
			iNews = calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), iExit = calc.IndexOf("exitBar();", StringComparison.Ordinal), iGuard = calc.IndexOf("if (m_armed && !GxArmed) { m_armed = false; m_restQty = 0; m_week.Cancel(); return; }", StringComparison.Ordinal),
			iInv = calc.IndexOf("if (m_invalid) return;", StringComparison.Ordinal), iPend = calc.IndexOf("pendingBar(day, closeEt, rth);", StringComparison.Ordinal), iSetup = calc.IndexOf("setupBar(day, closeEt);", StringComparison.Ordinal);
		Check(calc.Contains("if (Bars.Status != EBarState.Close) return;") && iWk > 0 && iBar > iWk && iFill > iBar && iNews > iFill && iExit > iNews && iGuard > iExit && iInv > iGuard && iPend > iInv && iSetup > iPend,
			"intra-bar order: week reset, IB / 60-minute / ATR update, fill (hold re-set) and GxMinutesToNews before exitBar, then the same-bar fill+exit guard, the pending lifecycle, the setup");
		Check(calc.Contains("else if (GxInvalidate) GxInvalidate = false;"), "GxInvalidate cleared whenever flat");
		Check(code.Contains("bool rth = IsRthValueBarEt(et);") && !Regex.IsMatch(code, @"\bIsRth\(\)") && !code.Contains("IsExist(2)") && !code.Contains("logMissingData("), "RTH by ET close time (IsRthValueBarEt, never IsRth()); no Data2 per-bar guard");
		Check(code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }") && code.Contains("(entryOpen() ? m_leStp : null)?.Send(trigger, q);") && code.Contains("(entryOpen() ? m_seStp : null)?.Send(trigger, q);")
			&& !Regex.IsMatch(code, @"(?<![\w.?])m_(le|se)Stp\.Send\("), "entries only through (entryOpen() ? m_x : null)?.Send(");

		// The pending lifecycle (section 5) and cancel paths.
		string pend = Between(code, "private void pendingBar(", "private bool sendStop(");
		Check(pend.Contains("cancelPending(\"break-roll\"") && pend.Contains("cancelPending(\"expired\"") && pend.Contains("m_week.Pause(); return;") && pend.Contains("m_week.Resume() && _Sw06Rules.TriggerPassed(side, Bars.Close[0], trig)") && pend.Contains("cancelPending(\"size-0\""),
			"pending: break-roll, expiry, the cut-off pause (not cancelled), NB2 trigger-passed on the first resend after a pause, size-0, then the resend");
		Check(pend.IndexOf("m_week.Pause();", StringComparison.Ordinal) < pend.IndexOf("gateKey(day)", StringComparison.Ordinal), "paused bars do not evaluate the news / blackout gates (they block a resend only)");
		Check(Between(code, "private void cancelPending(", "private bool rollDay(").Contains("if (GxArmed) exitDisarm();") && Between(code, "private void newWeek(", "private void weekBar(").Contains("if (GxArmed) exitDisarm();"),
			"GX disarmed on every cancel path while flat (cancelPending and the week-end cancel)");
		Check(code.Contains("if (q != m_restQty || !GxArmed)") && code.Contains("double gxStop = exitPlan(side > 0, trigger, m_week.Stop, q, market(m_week.Stop), name);"), "exitPlan with the first Send and again whenever q != m_restQty || !GxArmed");

		// The arm (section 4 steps 5-7).
		string arm = Between(code, "private void armStop(", "private void spend(");
		int aCut = arm.IndexOf("if (!entryOpen())", StringComparison.Ordinal), aTp = arm.IndexOf("_Sw06Rules.TriggerPassed(side, Bars.Close[0], trigger)", StringComparison.Ordinal), aSize = arm.IndexOf("proposeSize(side, trigger, structural, widened)", StringComparison.Ordinal);
		Check(aCut > 0 && aTp > aCut && aSize > aTp && arm.Contains("the week's attempt is kept\"); return; }") && !Between(arm, "if (!entryOpen())", "\n").Contains("Spend"), "arm: the entry-cutoff skip comes first and does not use the attempt (G5)");
		Check(arm.Contains("spend(side, trigger, ctx, \"side-off\"") && arm.Contains("spend(side, trigger, ctx, \"stop-beyond-entry\"") && arm.Contains("spend(side, trigger, ctx, \"no-target\"") && arm.Contains("spend(side, trigger, ctx, \"trigger-passed\"") && arm.Contains("sizeZero(side, trigger, widened);"),
			"arm: trigger-passed, side-off, gates, stop-beyond-entry, no-target and size-0 use the attempt");
		Check(arm.Contains("double structural = roundPx(EPriceRole.Stop, side > 0, m_week.Mid);") && arm.Contains("_Sw06Rules.Widen(side, trigger, structural, m_floorTicks * tick)") && arm.Contains("int hold = holdSessions(day);"), "arm: stop at the IB midpoint, widened by the stored floor ticks; the hold for the entry day");

		// GX and the hold (section 5).
		string hold = Between(code, "private void applyHold()", "private void configureGx(");
		Check(hold.Contains("GxConfig.SessionExit = ESessionExit.HoldOvernight;") && hold.Contains("GxConfig.MaxHoldDays = m_hold;") && hold.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && hold.Contains("GxConfig.MaxHoldDays = 0;") && hold.Contains("GxConfig.FlatByHHMM = -1;"),
			"hold: HoldOvernight as its own statement with MaxHoldDays = remaining, FlatBy when none remain (B1)");
		Check(code.Contains("try { return InstrumentFlatCalendar.Of(p.calendar, d).Closed; } catch (Exception) { return false; }") && code.Contains("if (p == null) return false;") && code.Contains("InstrumentProfileOf(1)"), "closed days from InstrumentFlatCalendar of the Data1 profile; no profile = every weekday open (O2)");
		string fill = Between(code, "private void onFill(", "private void track()");
		Check(fill.Contains("if (wasPending && day != armDay)") && fill.Contains("m_hold = holdSessions(day);") && fill.Contains("applyHold();"), "a later-day fill re-sets MaxHoldDays / SessionExit for the fill date (O6), before exitBar");
		string gx = Between(code, "private void configureGx(", "private ExitMarket market(");
		Check(gx.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && gx.Contains("GxConfig.BreakEven = EBreakEven.Off;") && gx.Contains("GxConfig.TargetMode = ETargetMode.SingleTarget;") && gx.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;")
			&& gx.Contains("GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);") && gx.Contains("GxConfig.TrailMode = ETrailMode.None;") && gx.Contains("GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;") && gx.Contains("GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;")
			&& gx.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;") && gx.Contains("applyHold();"), "GX fields set explicitly (section 5 GX configuration)");
		Check(code.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);"), "GX steps on Data1 minutes (barMinutes(1))");

		// Rolls and gates (section 7).
		Check(code.Contains("_Sw06Rules.SpansRoll(ResetBars, m_week.FirstBar, cur)") && code.Contains("_Sw06Rules.SpansRoll(ResetBars, h.StartBar, h.EndBar)") && code.Contains("int cur = Bars.FullSymbolData.Current;"),
			"week-crosses-roll and roll-spanning ATR bars through ResetBars (Bars.FullSymbolData numbering, G6 / O3)");
		Check(code.Contains("private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }") && code.Contains("if (EventBlackout) return \"event-blackout\";") && code.Contains("if (newsWindow()) return \"news\";"), "gates: roll window, EventBlackout, NewsExitMinutes window");

		// Logging (section 9).
		foreach (string k in new[] { "warmup", "no-weekly-ib", "ib-not-narrow", "week-crosses-roll", "trigger-passed", "stop-beyond-entry", "no-target", "break-roll", "side-off", "attempt-used", "position-open", "expired", "entry-cutoff" })
			Check(code.Contains("\"" + k + "\""), "skip reason logged: " + k);
		Check(code.Contains("return \"roll-window\"") && code.Contains("return \"news\"") && code.Contains("return \"event-blackout\"") && code.Contains("logSkip(\"size-0\""), "skip reasons: roll-window, news, event-blackout, size-0");
		Check(code.Contains("ID + \" CFG v(\"") && code.Contains("ID + \" IB week(\"") && code.Contains("ID + \" ACCEPT side(\"") && code.Contains("ID + \" SIGNAL side(\"") && code.Contains("ID + \" EXIT side(\"") && code.Contains("sessionsHeld(") && code.Contains("logSignal(ID, side,") && code.Contains("journalArm(name,"),
			"log lines: CFG, IB, ACCEPT, SIGNAL (+ journalArm / logSignal), EXIT with sessionsHeld");
		Check(Regex.IsMatch(code, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(code, @"\.ToString\(\s*""[hH]{2}:mm") && !code.Contains("$\""), "invariant HH:mm with an escaped colon; no interpolated strings");
		Check(!code.Contains("File.WriteAllText") && !code.Contains("StreamWriter"), "logging through the base trace (per-line File.AppendAllText)");
	}
}
