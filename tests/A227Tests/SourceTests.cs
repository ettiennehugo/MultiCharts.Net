using System;
using System.IO;
using System.Text.RegularExpressions;

// Source-level checks on the real sandbox file for the MC-only wiring the off-MC rules cannot run (the cost floor, StartCalc order, the intra-bar
// order, the sent-entry check after exitBar, the entry path, the GX wiring and the input header). Paths are relative to tests/A227Tests.
static partial class Program
{
	static string Between(string s, string from, string to) { int i = s.IndexOf(from, StringComparison.Ordinal); if (i < 0) return ""; int j = s.IndexOf(to, i + from.Length, StringComparison.Ordinal); return j < 0 ? s.Substring(i) : s.Substring(i, j - i); }
	static int Count(string s, string what) { int n = 0, i = 0; while ((i = s.IndexOf(what, i, StringComparison.Ordinal)) >= 0) { n++; i += what.Length; } return n; }

	static void Source()
	{
		string src = File.ReadAllText(Path.Combine("Generated", "A227.cs"));
		string code = Regex.Replace(src, @"//[^\n]*", "");

		int iIf = code.IndexOf("#if !A227_OFFMC", StringComparison.Ordinal), iCls = code.IndexOf("public class _A2_27_BimodalVoidTraverse : _VolumeProfileFuturesBase", StringComparison.Ordinal);
		bool pure = true;
		foreach (string pc in new[] { "internal static class _A227Rules", "internal sealed class _A227Five", "internal sealed class _A227Atr5", "internal sealed class _A227Atr30", "internal sealed class _A227Day" })
		{ int at = code.IndexOf(pc, StringComparison.Ordinal); if (at < 0 || at > iIf) pure = false; }
		Check(iIf > 0 && pure && iCls > iIf && code.TrimEnd().EndsWith("#endif", StringComparison.Ordinal), "layout: the pure _A227 classes outside #if !A227_OFFMC, _A2_27_BimodalVoidTraverse inside it");
		Check(code.Contains("[IOGMode(IOGMode.Disabled)]") && code.Contains("protected override string PortfolioFamily { get { return \"A2\"; } }"), "IOG disabled; PortfolioFamily = A2");
		Check(src.Contains("// Rules version: specs/strategies/42-a2-27-bimodal-void-traverse.md Rev 1.2") && code.Contains("private const string RulesVersion = \"spec42-rev1.2\";"), "header and CFG name spec 42 Rev 1.2");
		Check(src.Contains("// Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, AdvDataStream)."), "header section 8: Data1 1-minute, Data2 1-day");
		Check(!code.Contains("[Obsolete") && !code.Contains("Enum.Parse") && !code.Contains("GetMethod(") && !code.Contains("GetProperty(") && !Regex.IsMatch(code, @"\$\"""), "typed APIs only: no Obsolete members, no Enum.Parse or reflection by name, no interpolated strings");
		Check(!Regex.IsMatch(code, @"\bIsRth\(") && !code.Contains("sendExits") && !code.Contains("mustFlatten()") && !code.Contains("flatByEarlyCloseDue") && !Regex.IsMatch(code, @"\bFlatBy\s*=")
			&& !code.Contains("A227Config") && !code.Contains("takeNative") && !code.Contains("logMissingData") && !Regex.IsMatch(code, @"\bm_rest") && !code.Contains("ETradeSide") && !code.Contains("NeedsDaily"),
			"port pieces dropped: A227Config, own exits, sendExits, mustFlatten, FlatBy, takeNative / Data2 guard, m_rest*, ETradeSide; no IsRth(); NeedsDaily not set");
		Check(!Regex.IsMatch(code, @"OrderCreator\.(Stop|Limit)\(") && Regex.Matches(code, @"OrderCreator\.").Count == 2, "the host creates only the two market entries");

		// Cost floor.
		Check(Count(code, "optionalCostFloor(") == 1 && code.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }"), "cost floor: optionalCostFloor(1) resolved once per run (one call site)");
		Check(!code.Contains("requireCostFloor("), "cost floor: no requireCostFloor");
		Check(Between(code, "private void resetRun()", "private void resetTrade()").Contains("m_floorResolved = false;"), "cost floor: m_floorResolved reset in resetRun");
		string start = Between(code, "protected override void StartCalc()", "private void resetRun()");
		Check(start.Substring(start.IndexOf('{') + 1).TrimStart().StartsWith("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));", StringComparison.Ordinal), "StartCalc: sizerNeeds is the first statement");
		int iOwn = start.IndexOf("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;", StringComparison.Ordinal), iBase = start.IndexOf("base.StartCalc();", StringComparison.Ordinal);
		Check(iOwn > 0 && iBase > iOwn, "StartCalc: DevelopingSource Own / OwnProfileWindow Rth re-applied before base.StartCalc");
		Check(Regex.IsMatch(start, @"base\.StartCalc\(\);\s*resetRun\(\);\s*ensureFloor\(\);"), "StartCalc: resetRun then ensureFloor");
		Check(start.Contains("throw new ArgumentException(") && start.Contains("ETraceLevel.Error"), "StartCalc: invalid inputs log an Error and throw ArgumentException");

		string create = Between(code, "protected override void Create()", "protected override void StartCalc()");
		Check(create.Contains("DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;"), "Create: DevelopingSource Own / OwnProfileWindow Rth");
		Check(create.Contains("RollDetection = ERollDetection.Table; RollTableFromProfile = true;") && create.Contains("ProfileStats.enabled = true;"), "Create: roll table and ProfileStats");
		Check(src.Contains("// Engine settings enabled: RollDetection = Table (the CME roll-date table"), "header keeps the RollDetection = Table line");
		Check(create.Contains("EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;"), "Create: event calendar enabled, tier-1 -2/+10");
		Check(create.Contains("GxOrderPrefix = \"A227\"; createGxOrders();") && create.Contains("\"A227LE\"") && create.Contains("\"A227SE\"") && create.Contains("Contracts.UserSpecified"), "Create: GX orders and A227LE / A227SE market entries, Contracts.UserSpecified");

		Check(code.Contains("public enum ESide { Both, LongOnly, ShortOnly }") && code.Contains("public enum EAcceptCloses { One, Two }") && code.Contains("Side = ESide.Both; AcceptCloses = EAcceptCloses.Two;"), "nested ESide (Both) and EAcceptCloses (Two)");
		foreach (string pair in new[] { "EdgeSigma", "StopCapAtr", "MinTargetR" })
			Check(Regex.IsMatch(code, @"\[Input\]\s*public\s+double\s+" + pair + @"Long\b") && Regex.IsMatch(code, @"\[Input\]\s*public\s+double\s+" + pair + @"Short\b"), pair + " is a Long / Short input pair");
		Check(code.Contains("MinComponentPi = 0.30; MinVoidDepth = 0.5; MinSepAtr30 = 1.0;") && code.Contains("EdgeSigmaLong = 1.0; EdgeSigmaShort = 1.0;") && code.Contains("StopCapAtrLong = 1.0; StopCapAtrShort = 1.0;")
			&& code.Contains("MinTargetRLong = 1.2; MinTargetRShort = 1.2;") && code.Contains("TimeStopMinutes = 90; NewsExitMinutes = 0;") && code.Contains("NoEntryMinutesBeforeFlat = 25;"), "locked input defaults");
		Check(code.Contains("private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }"), "entryOpen() exactly as specified");
		Check(code.Contains("(entryOpen() ? m_le : null)?.Send(q)") && code.Contains("(entryOpen() ? m_se : null)?.Send(q)"), "entries sent through (entryOpen() ? m_x : null)?.Send(");
		Check(code.Contains("proposeSize(side, entry, structural, widened)"), "proposeSize(side, entry, structuralStop, widenedStop) on the entry path");

		// Intra-bar order.
		string calc = Between(code, "protected override void CalcBar()", "private void fitSetup(");
		int iRoll = calc.IndexOf("bool rollReset = rollResetOn(1);", StringComparison.Ordinal), iDay = calc.IndexOf("if (m_st.Roll(day))", StringComparison.Ordinal),
			iNews = calc.IndexOf("GxMinutesToNews = minutesToNews();", StringComparison.Ordinal), iExit = calc.IndexOf("exitBar();", StringComparison.Ordinal),
			iSent = calc.IndexOf("int outcome = _A227Rules.SentOutcome(m_sent, pos, GxArmed);", StringComparison.Ordinal), iBars = calc.IndexOf("m_atr5.Add(", StringComparison.Ordinal), iSig = calc.IndexOf("signalBar(day, m_five.End.TimeOfDay, m_five.Close)", StringComparison.Ordinal);
		Check(iRoll >= 0 && iRoll < iDay && iDay < iNews && iNews < iExit && iExit < iSent && iSent < iBars && iBars < iSig,
			"intra-bar order: rollResetOn(1) first, day reset and setup, news minutes, exitBar, sent-entry check, built bars, signal");
		int iClosed = calc.IndexOf("if (Bars.Status != EBarState.Close) return;", StringComparison.Ordinal);
		Check(iClosed >= 0 && iRoll > iClosed && !calc.Substring(iClosed + 44, iRoll - iClosed - 44).Contains("return;"), "rollResetOn(1) is checked on every closed Data1 bar before any early return");
		string sent = calc.Substring(Math.Max(0, iSent), Math.Max(0, iBars - iSent));
		Check(sent.Contains("if (outcome == 1) { exitDisarm(); logSkip(\"unfilled\"") && !sent.Contains("outcome == 2) { exitDisarm"), "sent-entry check: GxArmed = unfilled (disarm, unfilled); !GxArmed = completed same-bar fill and stop-out, no unfilled");
		Check(Between(code, "private void onFill(int pos)", "private void track()").Contains("m_sent = false;"), "a position open on the fill bar clears m_sent");

		string fit = Between(code, "private void fitSetup(", "private DateTime priorTradingDay(");
		Check(fit.Contains("SessionBars(prev, true)") && fit.Contains("_ProfileStats.Histogram(bars, null, tick, _A227Rules.HistogramMode, out px, out vol)")
			&& fit.Contains("_ProfileStats.ProfileMixture(px, vol, _A227Rules.KMax, _ProfileStats.MixtureSeed(prev), EGmmNeff.Bars, bars.Count, tick)"), "setup: prior RTH ring, Histogram mode 2, ProfileMixture kMax 3, MixtureSeed(prev), EGmmNeff.Bars");
		Check(fit.Contains("prior.crossesRoll || profileCrossesRoll(prior) || ringRoll") && fit.Contains("bars[i].rollBar || bars[i].rollMixed"), "setup: prior-crosses-roll through the prior profile and the ring roll bars");
		Check(fit.Contains("double atr30 = m_atr30.AtrAtPriorEnd;"), "setup: ATR(14, 30m) as of the prior session's last complete RTH 30-minute bar");
		Check(fit.Contains("m.Journal(prev)"), "setup: m.Journal(prev) at Journal");
		Check(Between(code, "private DateTime priorTradingDay(", "private bool rollDay(").Contains("SessionBars(seen, true).Count > 0"), "prev skips a no-RTH date");
		Check(code.Contains("IsRollWindow(day) || rollOn(1)"), "roll gate IsRollWindow(day) || rollOn(1)");

		string gx = Between(code, "private void configureGx(", "private ExitMarket market(");
		Check(gx.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && gx.Contains("GxConfig.TargetMode = scale ? ETargetMode.ScaleOutThenRunner : ETargetMode.SingleTarget;")
			&& gx.Contains("GxConfig.T1Unit = ETriggerUnit.Points;") && gx.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points;") && gx.Contains("GxConfig.T1ScalePct = _A227Rules.T1Scale;")
			&& gx.Contains("GxConfig.BreakEven = EBreakEven.Off;") && gx.Contains("GxConfig.TrailMode = ETrailMode.None;") && gx.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && gx.Contains("GxConfig.FlatByHHMM = -1;")
			&& gx.Contains("GxConfig.MaxHoldDays = 0;") && gx.Contains("GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = TimeStopMinutes;")
			&& gx.Contains("GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;") && gx.Contains("GxConfig.NewsExitMinutes = NewsExitMinutes;"), "GX configuration as spec 42 section 5");
		Check(code.Contains("mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);"), "GX market: Data1 bar minutes");

		string sg = Between(code, "private void signalBar(", "private void configureGx(");
		int iPos = sg.IndexOf("\"position-open\"", StringComparison.Ordinal), iUsed = sg.IndexOf("\"attempt-used\"", StringComparison.Ordinal), iRw = sg.IndexOf("\"roll-window\"", StringComparison.Ordinal),
			iEv = sg.IndexOf("\"event-blackout\"", StringComparison.Ordinal), iNews2 = sg.IndexOf("\"news\"", StringComparison.Ordinal), iCut = sg.IndexOf("\"entry-cutoff\"", StringComparison.Ordinal),
			iSide = sg.IndexOf("\"side-off\"", StringComparison.Ordinal), iPlan = sg.IndexOf("exitPlan(", StringComparison.Ordinal), iSend = sg.IndexOf("?.Send(q)", StringComparison.Ordinal);
		Check(iPos >= 0 && iPos < iUsed && iUsed < iRw && iRw < iEv && iEv < iNews2 && iNews2 < iCut && iCut < iSide && iSide < iPlan && iPlan < iSend, "signal gates in order: position-open, attempt-used, roll-window, event-blackout, news, entry-cutoff, side-off, exitPlan, send");
		int iSideLine = sg.LastIndexOf('\n', iSide) + 1, iSideEnd = sg.IndexOf('\n', iSide);
		Check(!sg.Substring(iEv, iSideLine - iEv).Contains("m_st.Spend()") && sg.Substring(iSideLine, iSideEnd - iSideLine).Contains("m_st.Spend();"), "event-blackout / news / entry-cutoff skips keep the attempt; side-off uses it");
		Check(sg.Contains("\"stop-beyond-entry\"") && sg.Contains("\"no-target\"") && sg.Contains("\"size-0\""), "stop-beyond-entry, no-target and size-0 skips on the entry path");

		Check(code.Contains("ID + \" CFG") && code.Contains("ID + \" SETUP") && code.Contains("ID + \" SIGNAL") && code.Contains("ID + \" ARM") && code.Contains("ID + \" EXIT"), "CFG, SETUP, SIGNAL, ARM and EXIT lines");
		Check(code.Contains("floorTicks(") && code.Contains("roll(") && code.Contains("AcceptCloses(") && code.Contains("MinComponentPi(") && code.Contains("EdgeSigma(") && code.Contains("family("), "CFG includes floorTicks, roll, AcceptCloses, MinComponentPi, EdgeSigma, family");
		foreach (string key in new[] { "warmup", "prior-crosses-roll", "not-bimodal", "pi-low", "void-shallow", "too-close", "no-void-gap", "opened-in-void", "outside-window", "roll-window", "event-blackout", "news", "entry-cutoff", "position-open", "attempt-used", "side-off", "stop-beyond-entry", "no-target", "size-0", "unfilled" })
			Check(code.Contains("\"" + key + "\""), "skip key " + key);
		Check(code.Contains("logSkip(ETraceLevel.Verbose, \"outside-window\""), "outside-window is logged at Verbose");
		Check(Regex.IsMatch(code, @"\.ToString\(\s*@""hh\\:mm""\s*,\s*CultureInfo\.InvariantCulture\)") && !Regex.IsMatch(code, @"\.ToString\(\s*""[hH]{2}:mm"), "hh:mm escaped");

		foreach (string inp in new[] { "Side", "AcceptCloses", "MinComponentPi", "MinVoidDepth", "MinSepAtr30", "EdgeSigmaLong / EdgeSigmaShort", "StopCapAtrLong / StopCapAtrShort", "MinTargetRLong / MinTargetRShort", "TimeStopMinutes", "NewsExitMinutes", "NoEntryMinutesBeforeFlat", "SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream" })
		{
			Match hm = Regex.Match(src, @"// Input: " + Regex.Escape(inp) + @"\r?\n");
			int hi = hm.Success ? hm.Index : -1;
			string blk = hi < 0 ? "" : src.Substring(hi, Math.Min(1600, src.Length - hi));
			Match nx = Regex.Match(blk, @"\n//\r?\n"); if (nx.Success) blk = blk.Substring(0, nx.Index);
			Check(hi >= 0 && blk.Contains("// Purpose: ") && blk.Contains("// Default: ") && blk.Contains("// Units: ") && blk.Contains("// Range: ") && blk.Contains("// Effect: ") && blk.Contains("// Interactions: ") && blk.Contains("// Fixed or research-tuned: ") && !blk.Contains("—"),
				"header section 17 documents " + inp + " with all seven fields and an explicit Range");
		}
	}
}
