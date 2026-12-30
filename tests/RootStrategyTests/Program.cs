using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Ep = Extracted.EpBase;
using EpLX = Extracted.EpLX;
using Sesx = Extracted.BreakoutSESX;
using Ddr = Extracted.DdrLELX2;
using Tr = Extracted.TimeRange;
using Cs = Extracted.CustomSignal;
using AssCross = Extracted.AssCross;
using AssLE = Extracted.AssLE;
using AssSE = Extracted.AssSE;
using SsCross = Extracted.SsCross;
using AdaptiveSS = Extracted.AdaptiveSS;
using EffRatio = Extracted.EffRatio;
using SS = Extracted.SuperSmoother;
using Bb = Extracted.BreakoutBase;
using AutoBb = Extracted.BreakoutAutoBase;
using AutoLx = Extracted.AutoLELX;
using LelxSess = Extracted.LelxSession;
using SineW = Extracted.SineWave;
using ExitSt = Extracted.ExitStatic;
using KamaWin = Extracted.KamaWin;
using EhlersWin = Extracted.EhlersWin;
using PapbWin = Extracted.PapbWin;
using TlBe = Extracted.TrendLineBe;
using Ppb = Extracted.PpbRules;
using DdrSe = Extracted.DdrSeRules;
using AbsR = Extracted.AbsRules;
using SicR = Extracted.SicRules;
using PowerLanguage.Function;

// Batch 1 (RB-01..RB-18), batch 2 (RB-19..RB-46) and batch 3 (RB-47..RB-62) of specs/root-strategy-bugfix-spec.md: the <rb-pure> helpers kept in the strategy files, plus source
// assertions on the .Strategy.CS text where the fix is MC-bound (orders, base calls, indexing). Native behaviour is checked on the MiniPC.
static class Program
{
	static int s_fail, s_pass;
	static void Check(bool ok, string what) { if (ok) s_pass++; else { s_fail++; Console.WriteLine("FAIL " + what); } }
	static bool Near(double a, double b) { return Math.Abs(a - b) < 1e-9; }
	static string s_root;
	/// <summary>Source of a root study file with // comments removed (so commented-out code never satisfies or breaks an assertion).</summary>
	static string Src(string file)
	{
		string text = File.ReadAllText(Path.Combine(s_root, file));
		return string.Join("\n", text.Split('\n').Select(l => { int i = l.IndexOf("//"); return i >= 0 ? l.Substring(0, i) : l; }));
	}
	/// <summary>The {...} body of the first member whose declaration contains sig; null when absent.</summary>
	static string Body(string src, string sig)
	{
		int i = src.IndexOf(sig); if (i < 0) return null;
		int b = src.IndexOf('{', i), d = 0;
		for (int k = b; k < src.Length; k++) { if (src[k] == '{') d++; else if (src[k] == '}' && --d == 0) return src.Substring(b, k - b + 1); }
		return null;
	}
	delegate void WindowFn(int startHhmm, int windowMinutes, out TimeSpan start, out TimeSpan end);
	static bool AlwaysOpen(TimeSpan start, TimeSpan end)
	{
		// the strategies' own test: same-day window start < end and start <= tod <= end
		foreach (TimeSpan tod in new[] { TimeSpan.Zero, new TimeSpan(9, 30, 0), new TimeSpan(12, 0, 0), new TimeSpan(23, 59, 0) })
			if (!(start < end && start <= tod && tod <= end)) return false;
		return true;
	}
	static string FirstStatement(string body) { return body == null ? "" : body.TrimStart('{').Trim().Split(';')[0].Trim(); }
	static bool Throws<T>(Action a) where T : Exception { try { a(); return false; } catch (T) { return true; } }
	static string Message(Action a) { try { a(); return ""; } catch (Exception ex) { return ex.Message; } }

	static int Main()
	{
		string here = AppContext.BaseDirectory;
		DirectoryInfo dir = new DirectoryInfo(here);
		while (dir != null && !File.Exists(Path.Combine(dir.FullName, "_CustomSignal.Strategy.CS"))) dir = dir.Parent;
		if (dir == null) { Console.WriteLine("FAIL cannot find the repo root"); return 1; }
		s_root = dir.FullName;

		// RB-01: _BreakoutSESX bearish range expansion
		Check(Sesx.bearishExpansion(10, 9, 0.05), "RB-01 open 10 close 9 avg 0.05 -> true");
		Check(!Sesx.bearishExpansion(9, 10, 0.05), "RB-01 open 9 close 10 (bullish) -> false");
		Check(!Sesx.bearishExpansion(10, 9.6, 0.05), "RB-01 4% drop under a 5% average -> false");
		Check(!Sesx.bearishExpansion(0, -1, 0), "RB-01 open 0 -> range pct 0, no expansion");
		Check(Near(Sesx.bearishRangePct(10, 9), 0.1), "RB-01 range pct relative to the open");
		string sesx = Src("_BreakoutSESX.Strategy.CS");
		Check(!sesx.Contains("range < 0.0"), "RB-01 the impossible range < 0.0 test is gone");
		Check(sesx.Contains("bearishExpansion(IntradayOpen, IntradayClose, m_averageRange.Value)"), "RB-01 sendEntry uses bearishExpansion");

		// RB-02: _EpisodicPivotLX entry order names
		Check(EpLX.splitEntryOrderNames("Le").SequenceEqual(new[] { "Le", "Le" }), "RB-02 one name -> both");
		Check(EpLX.splitEntryOrderNames("EPStpLE, EPLmtLE").SequenceEqual(new[] { "EPStpLE", "EPLmtLE" }), "RB-02 two names -> stop, limit");
		Check(EpLX.splitEntryOrderNames("").SequenceEqual(new[] { "Le", "Le" }) && EpLX.splitEntryOrderNames(null)[0] == "Le", "RB-02 blank -> default Le");
		string lx = Src("_EpisodicPivotLX.Strategy.CS");
		Check(Regex.IsMatch(lx, @"\[Input\]\s*public\s+string\s+EntryOrderNames"), "RB-02 LX has [Input] string EntryOrderNames");
		string lxStart = Body(lx, "override void StartCalc()");
		Check(lxStart != null && lxStart.Contains("m_stpEntryOrderName =") && lxStart.Contains("m_lmtEntryOrderName ="), "RB-02 LX StartCalc assigns both base entry names");
		Check(FirstStatement(lxStart) == "base.StartCalc()" && FirstStatement(Body(lx, "override void Create()")) == "base.Create()", "RB-02 LX calls the base first");
		Check(EpLX.DEFAULT_ENTRY_ORDER_NAMES == "Le", "RB-02 default Le (the _EpisodicPivotLE / HV-LE entry name)");
		string epBase = Src("_EpisodicPivotBase.Strategy.CS");
		Check(Regex.IsMatch(epBase, @"if \(!m_noEntryLogged\)[\s\S]{0,200}ETraceLevel\.Error, \$""CalcBar - no entry order found"), "RB-02 base traces Error once when no entry is found");

		// RB-03: open R
		Check(Near(Ep.openR(13, 10, 1), 3), "RB-03 entry 10 risk 1 close 13 -> 3R");
		Check(double.IsNaN(Ep.openR(13, 10, 0)) && !Ep.tightStopFires(Ep.openR(13, 10, 0), 2), "RB-03 risk 0 -> no fire");
		Check(Ep.tightStopFires(3, 2) && !Ep.tightStopFires(2, 2), "RB-03 fires above the threshold only");
		Check(epBase.Contains("openR(Bars.Close[0], StrategyInfo.AvgEntryPrice, entryRisk)") && !epBase.Contains("Close[0] / entryRisk"), "RB-03 base uses openR");

		// RB-04 / RB-05: pre-market risk is the buffer
		Check(Near(Ep.preMarketEntryRisk(0.25), 0.25), "RB-04/05 preMarketRisk(entry, buffer) == buffer");
		Check(epBase.Contains("entryRisk = preMarketEntryRisk(StopLossBuffer)"), "RB-04 base pre-market entryRisk = StopLossBuffer");
		foreach (string f in new[] { "_EpisodicPivotLELX.Strategy.CS", "_EpisodicPivotHighVolumeLELX.Strategy.CS" })
		{
			string s = Src(f);
			Check(s.Contains("risk = preMarketEntryRisk(StopLossBuffer)") && !s.Contains("risk = entryPrice - StopLossBuffer"), "RB-05 " + f + " pre-market risk = buffer");
			Check(s.Contains("size = proposeSize(+1, entryPrice, entryPrice - risk);") && !s.Contains("riskBasedPositionSize("), "RB-05 / pr191-sizing-followup §4.4: " + f + " sizes the buffer risk through the #159 proposeSize (stop = entry - risk)");
		}

		// RB-06: DeltaDiv LELX2 stop through the close -> market exit
		Check(Ddr.stopAction(9, 10) == Ddr.EStopAction.Market && Ddr.stopAction(10, 10) == Ddr.EStopAction.Market, "RB-06 at or below the stop -> market");
		Check(Ddr.stopAction(10.5, 10) == Ddr.EStopAction.Stop, "RB-06 above the stop -> stop order");
		string ddr2 = Src("_DeltaDivRevFuturesLELX2.Strategy.CS");
		Check(Regex.IsMatch(ddr2, @"OrderCreator\.MarketNextBar\(new SOrderParameters\(Contracts\.UserSpecified, ""DdrStpMkt"", EOrderAction\.Sell, OrderExit\.FromAll\)\)"), "RB-06 DdrStpMkt market exit FromAll");
		string exit2 = Body(ddr2, "void calcBarExit()");
		Check(exit2 != null && exit2.Contains("stopAction(m_price.Close[0], m_stopLoss)") && exit2.Contains("m_lxStopMarket.Send(") && !exit2.Contains("if (m_stopLoss < m_price.Close[0])"), "RB-06 calcBarExit sends market or stop, never nothing");

		// #164 regression (Analyst, LELX2 @ES 5m, LEDDR 2024-09-11 09:55 never exited): the position rallies through its target on
		// the fill bar and never trades back to the stop. The old exit rule only sent the target while close < target, so no exit
		// was ever live again; the fixed rule (sendTarget + stopAction) keeps a target limit out on every bar.
		{
			double entry = 5413.5, stop = 5403.5, target = 5423.5;
			// bars after the fill bar: open, high, low, close - a straight rally, every low above the stop
			double[][] bars = new double[40][];
			bars[0] = new[] { 5414.0, 5430.0, 5412.0, 5428.0 };   // fill bar: closes above the target
			for (int k = 1; k < bars.Length; k++) { double o = 5428.0 + 5 * k; bars[k] = new[] { o, o + 4, o - 2, o + 3 }; }
			Func<bool, int> exitBar = fixedRule =>
			{
				bool tgtLive = false, stpLive = false, mktLive = false;
				for (int k = 0; k < bars.Length; k++)
				{
					double o = bars[k][0], h = bars[k][1], l = bars[k][2], c = bars[k][3];
					if (k > 0 && (mktLive || (tgtLive && h >= target) || (stpLive && l <= stop))) return k;   // orders from the previous close fill here
					// orders sent at this bar's close for the next bar
					if (fixedRule)
					{
						tgtLive = Ddr.sendTarget(target);
						Ddr.EStopAction a = Ddr.stopAction(c, stop);
						mktLive = a == Ddr.EStopAction.Market; stpLive = a == Ddr.EStopAction.Stop;
					}
					else { tgtLive = target > c; stpLive = stop < c; mktLive = false; }   // the shipped 873fe9a rule
				}
				return -1;
			};
			Check(exitBar(false) == -1, "#164 old rule: position that closes above its target is never exited (reproduces the stuck LEDDR)");
			Check(exitBar(true) == 1, "#164 fixed rule: the target limit is live on the next bar and fills");
			Check(Ddr.sendTarget(target) && !Ddr.sendTarget(0) && !Ddr.sendTarget(double.NaN), "#164 sendTarget: any real target, not 0/NaN");
			Check(entry < target, "#164 scenario sanity");
		}
		Check(!exit2.Contains("m_targetPrice > m_price.Close[0]") && exit2.Contains("if (sendTarget(m_targetPrice))") && exit2.Contains("m_lxTgt.Send(m_targetPrice, qty)"), "#164 calcBarExit sends the target on every bar");

		// RB-07: _FlattenPosition sends positive quantities
		string flat = Src("_FlattenPosition.Strategy.CS");
		Check(flat.Contains("m_sx.Send(Math.Abs(brokerPosition))") && flat.Contains("m_lx.Send(Math.Abs(brokerPosition))"), "RB-07 Math.Abs on both sides");

		// RB-08: _TimeRangeSignal time parsing
		DateTime t; string err;
		foreach (string v in new[] { "9:30:00", "09:30:00", "9:30", "09:30" })
			Check(Tr.tryParseTime(v, out t, out err) && t.TimeOfDay == new TimeSpan(9, 30, 0), "RB-08 '" + v + "' -> 09:30");
		Check(Tr.parseTimeOrThrow("13:45:00", "_EndTime").TimeOfDay == new TimeSpan(13, 45, 0), "RB-08 13:45:00");
		Check(Throws<ArgumentException>(() => Tr.parseTimeOrThrow("x", "_StartTime")), "RB-08 'x' throws ArgumentException");
		Check(Message(() => Tr.parseTimeOrThrow("x", "_StartTime")).StartsWith("_StartTime: cannot parse time 'x'"), "RB-08 the message names the input and value");
		Check(!Tr.tryParseTime("25:00", out t, out err) && !Tr.tryParseTime(null, out t, out err), "RB-08 25:00 / null rejected");
		string tr = Src("_TimeRangeSignal.Strategy.CS");
		Check(tr.Contains("DEFAULT_START_TIME = \"09:30:00\""), "RB-08 default start 09:30:00");
		Check(!tr.Contains("ParseExact(_StartTime") && !tr.Contains("ParseExact(_EndTime") && tr.Contains("parseTimeInput(_StartTime"), "RB-08 StartCalc uses the tolerant parser");
		Check(Regex.IsMatch(tr, @"ETraceLevel\.Error, \$""\{inputName\}: \{error\}"""), "RB-08 traces Error before throwing");

		// RB-09: bearish close percentile on the entry feed
		Check(Tr.bearishClose(10, 8, 8.2, 0.8), "RB-09 high 10 low 8 close 8.2 pct 0.8 -> true");
		Check(!Tr.bearishClose(10, 8, 9.9, 0.8) && !Tr.bearishClose(10, 10, 10, 0.8), "RB-09 close near the high / zero range -> false");
		Check(!tr.Contains("Bars.Low[0] - Bars.Close[0]") && tr.Contains("bearishClose(m_entryInstrument.High[0], m_entryInstrument.Low[0], m_entryInstrument.Close[0], _ClosePercentile)"), "RB-09 short test uses (high - close)/range on the entry feed");

		// RB-10: _ParabolicShortSESX entry-day high
		string ps = Src("_ParabolicShortSESX.Strategy.CS");
		Check(!ps.Contains("High[daysCount]"), "RB-10 High[daysCount] is gone");
		Check(ps.Contains("double entryDayHigh = entryDayHighToDate();") && ps.Contains("private double m_entryDayHigh;"), "RB-10 m_entryDayHigh tracked");
		Check(Regex.Matches(ps, @"m_entryDayHigh = -1;").Count == 2, "RB-10 reset in StartCalc and when flat");

		// RB-11: regular-hours risk
		Check(Near(Ep.rthRisk(10, 9, 0.1), 1.1), "RB-11 rthRisk(10, 9, 0.1) == 1.1");
		Check(Ep.rthRisk(9, 9.5, 0.1) <= 0, "RB-11 close below the stop -> risk <= 0");
		foreach (string f in new[] { "_EpisodicPivotLE.Strategy.CS", "_EpisodicPivotHighVolumeLE.Strategy.CS", "_EpisodicPivotLELX.Strategy.CS", "_EpisodicPivotHighVolumeLELX.Strategy.CS" })
		{
			string s = Src(f);
			Check(Regex.IsMatch(s, @"rthRisk\((m_minuteTimeFrame\.Close\[0\]|entryPrice), IntradayLow, StopLossBuffer\)"), "RB-11 " + f + " uses rthRisk");
			Check(Regex.IsMatch(s, @"if \(risk <= 0\)\s*\{\s*trace\(ETraceLevel\.Debug, \$""[^""]*entry skipped", RegexOptions.IgnoreCase), "RB-11 " + f + " skips and traces risk <= 0");
			Check(!s.Contains("- IntradayLow - StopLossBuffer"), "RB-11 " + f + " old risk formula gone");
		}

		// RB-12: stop from the entry-day low by date
		Check(epBase.Contains("dayLow = entryWindowLow(") && epBase.Contains("private double entryWindowLow(DateTime entryDate)"), "RB-12 base stop uses the entry-window low");
		Check(Regex.IsMatch(Body(epBase, "private double entryWindowLow(DateTime entryDate)") ?? "", @"Math\.Min\(m_entryDayLow, m_laterDaysLow\)"), "RB-12 min(entry day low, later days low)");

		// RB-03 follow-up (Analyst #164, _EpisodicPivotLELX on AMD, 11/6 15:15 entry): entryRisk used Lowest(daysCount, 0).
		// On every mid-session bar that was 3.52; on the 16:00 bar, Data2[0] becomes today and the window drops the entry day
		// (11/7 and 11/8: risk -0.62, openR NaN; 11/11: risk 0.13, openR 17.9, false EPLXTSL on 11/12). The tight-stop check
		// is gated on Status==Close, so it only ever ran on the wrong bar.
		{
			// newest first: Mon 11/11, Fri 11/8, Thu 11/7, Wed 11/6 (entry), Tue 11/5
			DateTime[] d2t = { new DateTime(2024, 11, 11, 16, 0, 0), new DateTime(2024, 11, 8, 16, 0, 0), new DateTime(2024, 11, 7, 16, 0, 0), new DateTime(2024, 11, 6, 16, 0, 0), new DateTime(2024, 11, 5, 16, 0, 0) };
			double[] d2l = { 99.87, 100.62, 100.62, 96.48, 95.00 };
			Func<int, DateTime> tAt = i => d2t[i];
			Func<int, double> lAt = i => d2l[i];
			DateTime entry = new DateTime(2024, 11, 6);
			const double avg = 100.0, close = 102.327;   // +2.327: true openR = 2.327/3.52 ≈ 0.66; old 16:00 openR = 2.327/0.13 = 17.9
			DateTime mid7 = new DateTime(2024, 11, 7, 15, 15, 0), end7 = new DateTime(2024, 11, 7, 16, 0, 0);
			DateTime mid11 = new DateTime(2024, 11, 11, 15, 15, 0), end11 = new DateTime(2024, 11, 11, 16, 0, 0);
			Func<DateTime, double> datedRisk = now => Ep.rthEntryRisk(avg, Ep.entryWindowLowFromDaily(tAt, lAt, d2t.Length, now, entry));
			Check(Near(datedRisk(mid7), 3.52) && Near(datedRisk(end7), 3.52) && Near(datedRisk(mid11), 3.52) && Near(datedRisk(end11), 3.52),
				"RB-03 follow-up: date-keyed entryRisk stays 3.52 mid-session and on 16:00 bars");
			Check(datedRisk(end7) > 0 && datedRisk(end11) > 0, "RB-03 follow-up: risk stays positive on the session-last bar");
			double oldEnd7 = Ep.rthEntryRisk(avg, Ep.lowestDaysCountWindow(tAt, lAt, d2t.Length, end7, 1));
			double oldMid7 = Ep.rthEntryRisk(avg, Ep.lowestDaysCountWindow(tAt, lAt, d2t.Length, mid7, 1));
			double oldEnd11 = Ep.rthEntryRisk(avg, Ep.lowestDaysCountWindow(tAt, lAt, d2t.Length, end11, 3));
			double oldMid11 = Ep.rthEntryRisk(avg, Ep.lowestDaysCountWindow(tAt, lAt, d2t.Length, mid11, 3));
			Check(Near(oldMid7, 3.52) && Near(oldMid11, 3.52) && oldEnd7 < 0 && Near(oldEnd11, 0.13),
				"RB-03 follow-up: the old Lowest(daysCount,0) window is 3.52 mid-session, negative on 11/7 16:00, 0.13 on 11/11 16:00");
			Check(double.IsNaN(Ep.openR(close, avg, oldEnd7)), "RB-03 follow-up: old 11/7 16:00 risk is negative, openR is NaN");
			Check(Ep.tightStopFires(Ep.openR(close, avg, oldEnd11), 10) && Near(Ep.openR(close, avg, oldEnd11), 17.9),
				"RB-03 follow-up: old 11/11 16:00 risk 0.13 arms the tight stop at openR 17.9");
			Check(!Ep.tightStopFires(Ep.openR(close, avg, datedRisk(end11)), 10) && Near(Ep.openR(close, avg, datedRisk(end11)), 2.327 / 3.52),
				"RB-03 follow-up: date-keyed risk leaves the real openR (~0.66) under the threshold");
		}
		Check(!epBase.Contains("Low.Lowest(daysCount") && epBase.Contains("entryRisk = rthEntryRisk(StrategyInfo.AvgEntryPrice, windowLow)") && epBase.Contains("windowLow = entryWindowLow(entryDate)"),
			"RB-03 follow-up: RTH entryRisk uses entryWindowLow on every bar");
		Check(!epBase.Contains("High[daysCount]") && (Body(epBase, "protected override void CalcBar()") ?? "").Contains("dailyBarForDate(m_dailyTimeFrame, entryDate, out entryDayAgo)"),
			"RB-03 follow-up: the no-break-high exit uses the entry-day high by date");

		// RB-13: half exit only when up and a whole half exists
		Check(Ep.halfExitSize(1) == 0 && Ep.halfExitSize(3) == 1 && Ep.halfExitSize(4) == 2 && Ep.halfExitSize(-3) == 1, "RB-13 position 1 -> 0, 3 -> 1, 4 -> 2, -3 -> 1");
		Check(epBase.Contains("CurrentPosition.OpenProfit > 0") && Regex.IsMatch(epBase, @"if \(up && size >= 1\)"), "RB-13 gated on OpenProfit > 0 and size >= 1");

		// RB-14: every DeltaDiv order is UserSpecified
		string ddr1 = Src("_DeltaDivRevFuturesLELX.Strategy.CS");
		Check(!ddr1.Contains("Contracts.Default") && !ddr2.Contains("Contracts.Default"), "RB-14 no Contracts.Default in either DeltaDiv file");
		Check(Regex.Matches(ddr1, @"Contracts\.UserSpecified").Count == 1 && Regex.Matches(ddr2, @"Contracts\.UserSpecified").Count == 5, "RB-14 / D10-4 LELX has 1 UserSpecified order (the DDRLE entry; GX owns the exits) and LELX2 keeps its 5 (RB-40 added DdrFlat)");
		Check(!Regex.IsMatch(ddr1, @"m_lx(Stop|Tgt|Flat)\b") && !ddr1.Contains("OrderCreator.Stop") && !ddr1.Contains("OrderCreator.Limit"), "RB-14 / D10-4 LELX has no m_lxStop / m_lxTgt / m_lxFlat and no OrderCreator.Stop / Limit");
		Check(!Regex.IsMatch(ddr2, @"m_lx(Stop|Tgt)\.Send\([^,()]+\);"), "RB-14 every DeltaDiv LELX2 exit Send passes a qty");

		// RB-15: daily bar by date, no lookahead (synthetic Data2, newest first: Mon 01-08 forming (16:00 stamp), Fri, Thu, Wed, Tue,
		// [Mon 01-01 holiday], Fri 12-29, Thu 12-28)
		DateTime[] d2 = { new DateTime(2024, 1, 8, 16, 0, 0), new DateTime(2024, 1, 5, 16, 0, 0), new DateTime(2024, 1, 4, 16, 0, 0), new DateTime(2024, 1, 3, 16, 0, 0),
			new DateTime(2024, 1, 2, 16, 0, 0), new DateTime(2023, 12, 29, 16, 0, 0), new DateTime(2023, 12, 28, 16, 0, 0) };
		Func<int, DateTime> at = i => d2[i];
		DateTime midSession = new DateTime(2024, 1, 8, 10, 0, 0), sessionEnd = new DateTime(2024, 1, 8, 16, 0, 0);
		Check(Cs.findDailyBarAgo(at, d2.Length, midSession, new DateTime(2024, 1, 5)) == 1, "RB-15 Fri from Mon 10:00 -> ago 1 (skips the future-stamped bar)");
		Check(Cs.findDailyBarAgo(at, d2.Length, midSession, new DateTime(2024, 1, 8)) == -1, "RB-15 today's bar not visible mid-session (no lookahead)");
		Check(Cs.findDailyBarAgo(at, d2.Length, sessionEnd, new DateTime(2024, 1, 8)) == 0, "RB-15 today's bar visible on the session's last bar");
		Check(Cs.findDailyBarAgo(at, d2.Length, midSession, new DateTime(2024, 1, 1)) == -1, "RB-15 holiday -> not found");
		Check(Cs.findDailyBarAgo(at, d2.Length, midSession, new DateTime(2024, 1, 6)) == -1, "RB-15 weekend -> not found");
		Check(Cs.findDailyBarAgo(at, d2.Length, midSession, new DateTime(2023, 12, 29)) == 5, "RB-15 across the holiday gap -> ago 5");
		Check(Cs.findDailyBarAgo(at, 5, midSession, new DateTime(2023, 12, 29)) == -1, "RB-15 outside the lookback -> not found");
		Check(Cs.findPreviousDailyBarAgo(at, d2.Length, midSession, new DateTime(2024, 1, 8)) == 1, "RB-15/16 previous trading day of Mon -> Fri (ago 1)");
		Check(Cs.findPreviousDailyBarAgo(at, d2.Length, sessionEnd, new DateTime(2024, 1, 8)) == 1, "RB-15/16 previous trading day of Mon at the close -> still Fri");
		Check(Cs.findPreviousDailyBarAgo(at, d2.Length, new DateTime(2024, 1, 2, 10, 0, 0), new DateTime(2024, 1, 2)) == 5, "RB-15/16 previous of Tue 01-02 -> Fri 12-29 (holiday skipped)");
		for (int k = 0; k < d2.Length; k++)
		{
			int ago = Cs.findDailyBarAgo(at, d2.Length, midSession, d2[k].Date);
			Check(ago < 0 || d2[ago] <= midSession, "RB-15 never a future bar (" + d2[k].ToString("yyyy-MM-dd") + ")");
		}
		string cs = Src("_CustomSignal.Strategy.CS");
		Check(cs.Contains("protected bool dailyBarForDate(IInstrument daily, DateTime date, out int ago)"), "RB-15 _CustomSignal.dailyBarForDate");
		Check(File.ReadAllText(Path.Combine(s_root, "_CustomSignal.Strategy.CS")).Contains("RB-15 daily-bar rule"), "RB-15 rule written in the _CustomSignal header");
		string bb = Src("_BreakoutBase.Strategy.CS");
		string extreme = Body(bb, "private void processEntryDayExtremeExit()");
		Check(extreme != null && extreme.Contains("dailyBarForDate(m_dailyTimeframe, entryDate, out entryDayAgo)") && !extreme.Contains("[daysCount]"), "RB-15 _BreakoutBase entry-day extreme by date");

		// RB-16: _BreakoutAutoLELX momentum filter on the previous trading day's bar
		string auto = Body(Src("_BreakoutAutoLELX.Strategy.CS"), "override void sendEntry()");
		Check(auto != null && auto.Contains("previousTradingDate(m_dailyTimeframe,") && auto.Contains("dailyBarForDate(m_dailyTimeframe, yesterday, out y)"), "RB-16 filter uses dailyBarForDate");
		Check(auto != null && !auto.Contains("Close[1]") && !auto.Contains(", 1)"), "RB-16 no fixed [1] / offset-1 reads");

		// RB-17: templates send nothing
		foreach (string f in new[] { "_ReversalLELX.Strategy.CS", "_AutocorrelationReversals.Strategy.CS", "_Simple.Strategy.CS" })
		{
			string s = Src(f);
			string calc = Body(s, "override void CalcBar()");
			Check(calc != null && !calc.Contains(".Send("), "RB-17 " + f + " CalcBar has no .Send(");
			Check(File.ReadAllText(Path.Combine(s_root, f)).Contains("// Entry: none (template)"), "RB-17 " + f + " template comment");
			Check((Body(s, "override void StartCalc()") ?? "").Contains("Output.WriteLine("), "RB-17 " + f + " StartCalc notes it is a template");
			Check(Regex.IsMatch(s, @"public class \w+ : SignalObject"), "RB-17 " + f + " stays concrete");
		}

		// RB-47: _AdaptiveSuperSmootherCross short orders have their own names (MC refused to load duplicate names)
		{
			string asc = Src("_AdaptiveSuperSmootherCross.Strategy.CS");
			var names = Regex.Matches(asc, @"new SOrderParameters\([^,]+, ""(\w+)""").Cast<Match>().Select(m => m.Groups[1].Value).ToList();
			Check(names.Count == 4 && names.Distinct().Count() == 4, "RB-47 four distinct order names (" + string.Join(",", names) + ")");
			Check(asc.Contains("\"AssSE\", EOrderAction.SellShort") && asc.Contains("\"AssSX\", EOrderAction.BuyToCover"), "RB-47 AssSE / AssSX");
		}

		// Stop-and-reverse for _AdaptiveSuperSmootherCross: the short entry used to require PositionSide==0, but AssLX
		// exits the long on the same CrossesUnder bar, so the strategy was never flat when the short trigger came (Analyst:
		// 393 trades, all long, PT @ES 5m). A reversal is the opposite entry only — one fill, no extra AssLX/AssSX.
		{
			const bool L = true, S = true, X = true;
			int side = 0, fills = 0;
			AssCross.ECrossAction a = AssCross.crossAction(side, true, false, L, S, X);
			Check(a == AssCross.ECrossAction.EnterLong, "SAR flat + CrossesOver -> AssLE");
			side = AssCross.applyFill(side, a); fills++;
			Check(side == 1, "SAR now long");
			Check(AssCross.crossAction(side, false, false, L, S, X) == AssCross.ECrossAction.None, "SAR no cross -> no order");
			a = AssCross.crossAction(side, false, true, L, S, X);
			Check(a == AssCross.ECrossAction.EnterShort, "SAR long + CrossesUnder -> AssSE (reverse, not AssLX)");
			Check(a != AssCross.ECrossAction.ExitLong, "SAR reversal does not also flatten");
			side = AssCross.applyFill(side, a); fills++;
			Check(side == -1, "SAR one fill flips long to short, no flat gap");
			a = AssCross.crossAction(side, true, false, L, S, X);
			Check(a == AssCross.ECrossAction.EnterLong, "SAR short + CrossesOver -> AssLE (reverse, not AssSX)");
			Check(a != AssCross.ECrossAction.ExitShort, "SAR reversal does not also flatten");
			side = AssCross.applyFill(side, a); fills++;
			Check(side == 1 && fills == 3, "SAR flat->long->reverse short->reverse long is exactly 3 fills");
			// the old PositionSide==0 gate would have returned no short entry (or only a flatten) while long
			Check(AssCross.crossAction(1, false, true, L, S, X) == AssCross.ECrossAction.EnterShort, "SAR while long, short side enabled: reverse, not wait for flat");
			Check(AssCross.crossAction(1, false, true, L, false, X) == AssCross.ECrossAction.ExitLong, "SAR short disabled: AssLX flatten only");
			Check(AssCross.crossAction(-1, true, false, false, S, X) == AssCross.ECrossAction.ExitShort, "SAR long disabled: AssSX flatten only");
			Check(AssCross.crossAction(1, false, true, L, false, false) == AssCross.ECrossAction.None, "SAR exit and short both disabled: hold the long");
			Check(AssCross.crossAction(1, false, true, L, S, false) == AssCross.ECrossAction.EnterShort, "SAR EnableExit false still reverses when the other side is on");
			string calc = Body(Src("_AdaptiveSuperSmootherCross.Strategy.CS"), "protected override void CalcBar()");
			Check(calc != null && calc.Contains("crossAction(PositionSide, crossOver, crossUnder, EnableLong, EnableShort, EnableExit)"), "SAR CalcBar uses crossAction for Default");
			Check(calc != null && !calc.Contains("PositionSide == 0"), "SAR entries are no longer gated on PositionSide == 0");
			Check(calc != null && calc.Contains("m_le.Send(size)") && calc.Contains("m_se.Send(size)") && calc.Contains("m_lx.Send()") && calc.Contains("m_sx.Send()"), "SAR still has AssLE/AssSE entries and AssLX/AssSX flatten exits");
			// OrderFilled must not place an entry (that would be a second fill on the new side)
			int of = calc.IndexOf("CalculationReason.OrderFilled");
			string ofBody = of < 0 ? "" : calc.Substring(of);
			Check(ofBody.Contains("crossAction(PositionSide, filledOver, filledUnder, false, false, EnableExit)") && !ofBody.Contains("m_le.Send") && !ofBody.Contains("m_se.Send"),
				"SAR OrderFilled only considers standalone exits, never a second entry");
		}

		// RB-18: SuperSmoother family calls the base first
		foreach (string n in new[] { "_AdaptiveSuperSmootherLE", "_AdaptiveSuperSmootherSE", "_AdaptiveSuperSmootherCross", "_SuperSmoother", "_SuperSmootherCross" })
		{
			string s = Src(n + ".Strategy.CS");
			foreach (string m in new[] { "Create", "CalcBar" })
				Check(FirstStatement(Body(s, "protected override void " + m + "()")) == "base." + m + "()", "RB-18 " + n + "." + m + " calls base." + m + "() first");
			// #159 / pr191-sizing-followup T2: sizerNeeds must precede base.StartCalc (startSizer runs there), so base.StartCalc is the second statement
			string[] sc = (Body(s, "protected override void StartCalc()") ?? "").TrimStart('{').Split(';');
			Check(sc.Length > 2 && sc[0].Trim().StartsWith("sizerNeeds(SizerInputs.Of(") && sc[1].Trim() == "base.StartCalc()", "RB-18 " + n + ".StartCalc calls base.StartCalc() right after sizerNeeds");
		}


		// -------- batch 2 (RB-19..RB-46, D-4..D-9; D-10 placeholders) --------

		// RB-21: dollar risk per unit is price distance * BigPointValue
		Check(Near(Bb.dollarRiskPerUnit(2, 50), 100), "RB-21 BPV 50 distance 2 -> 100");
		Check(Near(Bb.dollarRiskPerUnit(2, 1), 2), "RB-21 BPV 1 (stock) distance 2 -> 2");
		Check(Near(Bb.dollarRiskPerUnit(2, 50), 100), "RB-21 AutoBase inherits the helper from BreakoutBase (RB-44)");

		// RB-19/20: target qty is a percent of the original size, capped by the current open (not a sum of EntryOrder.Contracts)
		Check(Bb.targetExitQty(100, 0.5, 100) == 50, "RB-20 first target 50% of 100");
		Check(Bb.targetExitQty(100, 0.5, 50) == 50, "RB-20 second target still 50% of original, not 25");
		Check(Bb.targetExitQty(100, 0.5, 40) == 40, "RB-20 never exits more than the open size");
		Check(Bb.targetExitQty(0, 0.5, 10) == 0, "RB-20 original 0 -> no exit qty");
		Check(Bb.targetExitQty(100, 0.5, 50) == 50, "RB-20 AutoBase inherits the helper from BreakoutBase (RB-44)");

		string bb2 = Src("_BreakoutBase.Strategy.CS");
		string autoBase = Src("_BreakoutAutoBase.Strategy.CS");
		{
			string name = "_BreakoutBase"; string src = bb2;
			string proc = Body(src, "private void processExit(");
			Check(proc != null && proc.Contains("targetExitQty(") && proc.Contains("order.Send(targetPrice, qtyToExit)") && !proc.Contains("Close[0] >=") && !proc.Contains("Close[0] <="),
				"RB-19 " + name + " sends the target every bar while in the position");
			Check(src.Contains("m_originalSize = Math.Abs(CurrentPosition.OpenLots)"), "RB-20 " + name + " stores original size when the position opens");
			Check(src.Contains("proposeSize(m_longPosition ? +1 : -1, IntradayClose, m_projectedStopLossPrice)") && !src.Contains("riskBasedPositionSize("), "RB-21 / pr191-sizing-followup §4.3: " + name + " sizes through the #159 proposeSize (its risk cap applies BigPointValue)");
			string be = Body(src, "private void sendBreakEvenStop()");
			Check(be != null && be.Contains("BreakEvenProfit * Bars.Info.BigPointValue") && be.Contains("GenerateBreakEven("),
				"RB-22 " + name + " GenerateBreakEven amount is currency (price * BPV)");
			string sl = Body(src, "private void sendStopLoss()");
			Check(sl != null && sl.Contains("m_stopLossPrice > 0"), "RB-23 " + name + " arms the stop only when m_stopLossPrice > 0");
		}
		Check(autoBase.Contains(": _BreakoutBase") && !autoBase.Contains("private void processExit(") && !autoBase.Contains("private void sendStopLoss(") && !autoBase.Contains("private void sendBreakEvenStop(") && !autoBase.Contains("m_originalSize ="),
			"RB-44 AutoBase inherits trade/exit logic from BreakoutBase and does not reimplement it");

		// entry-day extreme (same dailyBarForDate fix / RB-15) lives on BreakoutBase; AutoBase inherits it
		string autoExtreme = Body(bb2, "private void processEntryDayExtremeExit()");
		Check(autoExtreme != null && autoExtreme.Contains("dailyBarForDate(m_dailyTimeframe, entryDate, out entryDayAgo)") && !autoExtreme.Contains("[daysCount]") && !autoBase.Contains("processEntryDayExtremeExit"),
			"RB-15 entry-day extreme uses dailyBarForDate on BreakoutBase; AutoBase inherits it (RB-44)");

		// RB-43: the market MA previous/current values are kept per Data3 bar by hand (see the 2026-12-02 follow-up: a VariableSeries bound to stream 3 makes MC require Data3)
		string autoCreate = Body(autoBase, "override void Create()");
		Check(autoCreate != null && !autoCreate.Contains(", 0, 2)") && !autoCreate.Contains(", 0, 3)"), "RB-43 AutoBase Create binds no market series to data stream 2 or 3");
		Check(Body(autoBase, "void updateMarketIndicators()") != null && Body(autoBase, "void updateMarketIndicators()").Contains("m_marketDailyTimeframe.CurrentBar"), "RB-43 AutoBase tracks the market MA per Data3 bar");

		// RB-24: Exchange time zone — trace(Error) and a flag; no throw; entries gated
		foreach (string f in new[] { "_BreakoutBase.Strategy.CS", "_EpisodicPivotBase.Strategy.CS", "_ParabolicShortSESX.Strategy.CS" })
		{
			string s = Src(f);
			string start = Body(s, "override void StartCalc()");
			Check(start != null && start.Contains("m_exchangeTimeZone") && start.Contains("RequestTimeZone.Exchange") && start.Contains("ETraceLevel.Error"),
				"RB-24 " + f + " StartCalc sets the Exchange flag and traces Error");
			// EP used to throw; confirm the timezone check no longer throws
			if (f.Contains("EpisodicPivotBase"))
				Check(start != null && !start.Contains("Minute time zone is not in Exchange") && !start.Contains("Daily time zone is not in Exchange"),
					"RB-24 EP no longer throws on a non-Exchange time zone");
		}
		foreach (string f in new[] { "_EpisodicPivotLE.Strategy.CS", "_EpisodicPivotHighVolumeLE.Strategy.CS", "_EpisodicPivotLELX.Strategy.CS", "_EpisodicPivotHighVolumeLELX.Strategy.CS" })
			Check(Body(Src(f), "override void CalcBar()").Contains("if (!m_exchangeTimeZone) return;"), "RB-24 " + f + " CalcBar returns before entries when the flag is off");
		// LE and HV-LE derive from _CustomSignal, not _EpisodicPivotBase, so they must own the RB-24 flag
		foreach (string f in new[] { "_EpisodicPivotLE.Strategy.CS", "_EpisodicPivotHighVolumeLE.Strategy.CS" })
		{
			string s = Src(f);
			Check(s.Contains(": _CustomSignal") && s.Contains("private bool m_exchangeTimeZone"),
				"RB-24 " + f + " derives from _CustomSignal and declares its own m_exchangeTimeZone");
			string start = Body(s, "override void StartCalc()");
			Check(start != null && start.Contains("m_exchangeTimeZone") && start.Contains("RequestTimeZone.Exchange") && start.Contains("ETraceLevel.Error"),
				"RB-24 " + f + " StartCalc sets the Exchange flag and traces Error");
		}

		// The #168 root-study compile list must include every file this PR touched, including both LE files
		{
			string stage = File.ReadAllText(Path.Combine(s_root, "tests", "GxMcCompile", "stage-root.py"));
			string[] mustCompile = new[] {
				"_AbsorptionRevFuturesLELX.Strategy.CS", "_AbsorptionRevFuturesSESX.Strategy.CS",
				"_BreakoutAutoBase.Strategy.CS", "_BreakoutAutoLELX.Strategy.CS", "_BreakoutBase.Strategy.CS",
				"_BreakoutLELX.Strategy.CS", "_BreakoutSESX.Strategy.CS",
				"_DeltaDivRevFuturesLELX.Strategy.CS", "_DeltaDivRevFuturesLELX2.Strategy.CS", "_DeltaDivRevFuturesSESX.Strategy.CS",
				"_EpisodicPivotBase.Strategy.CS", "_EpisodicPivotHighVolumeLE.Strategy.CS", "_EpisodicPivotHighVolumeLELX.Strategy.CS",
				"_EpisodicPivotLE.Strategy.CS", "_EpisodicPivotLELX.Strategy.CS",
				"_POCPullbackLELX.Strategy.CS", "_POCPullbackSESX.Strategy.CS",
				"_ParabolicShortSESX.Strategy.CS", "_QullamaggieBase.Strategy.CS",
				"_StackedImblContLELX.Strategy.CS", "_StackedImblContSESX.Strategy.CS",
				"_TimeRangeSignal.Strategy.CS" };
			foreach (string f in mustCompile)
				Check(stage.Contains("\"" + f + "\""), "GxMcCompile stage-root.py compiles " + f);
		}


		// RB-25 (D-4): StopLossBuffer stays an absolute price — docs only, the value is still subtracted as a price
		string epBase2 = File.ReadAllText(Path.Combine(s_root, "_EpisodicPivotBase.Strategy.CS"));
		Check(epBase2.Contains("absolute price below the stop reference, e.g. 0.01 = $0.01") && epBase2.Contains("absolute price, D-4 / RB-25") && !epBase2.Contains("1% below the entry price"),
			"RB-25 StopLossBuffer docs are absolute price, exception no longer says 1%");

		// RB-26: RiskBasedEntryPercent 0 leaves risk size out of the min
		Check(Ep.pickSize(100, 0, 80, false) == 80, "RB-26 risk percent 0, risk size 0: min(100, 80) = 80 (risk omitted)");
		Check(Ep.pickSize(100, 0, 80, true) == 80, "RB-26 risk enabled but size 0 is omitted (would have forced 0)");
		Check(Ep.pickSize(100, 20, 80, true) == 20, "RB-26 risk enabled: min(100, 20, 80) = 20");
		Check(Ep.pickSize(100, 20, 80, false) == 80, "RB-26 risk disabled: min(100, 80) = 80");
		foreach (string f in new[] { "_EpisodicPivotLE.Strategy.CS", "_EpisodicPivotHighVolumeLE.Strategy.CS", "_EpisodicPivotLELX.Strategy.CS", "_EpisodicPivotHighVolumeLELX.Strategy.CS" })
			Check(!Src(f).Contains("pickSize(") && !Src(f).Contains("RiskBasedEntryPercent") && Src(f).Contains("proposeSize(+1, "), "RB-26 / pr191-sizing-followup T3: " + f + " sizes through the #159 proposeSize, not pickSize (RiskBasedEntryPercent removed, §3.5)");

		// RB-27/28: HV-LELX move from the prior close, volume on the same EP day
		Check(Near(Ep.moveFromPriorClose(110, 100), 0.10), "RB-27 Close[ep]/Close[prior] - 1 = 10%");
		Check(double.IsNaN(Ep.moveFromPriorClose(110, 0)), "RB-27 prior close 0 -> NaN");
		string hvLx = Src("_EpisodicPivotHighVolumeLELX.Strategy.CS");
		Check(hvLx.Contains("moveFromPriorClose(") && hvLx.Contains("previousTradingDate(") && hvLx.Contains("dailyBarForDate("),
			"RB-27 HV-LELX uses moveFromPriorClose on the date-keyed EP day");
		Check(hvLx.Contains("m_dailyVolumePercentile[ep]") && hvLx.Contains("Volume.Average(VolumeLength, ep + 1)"),
			"RB-28 HV-LELX percentile and volume both on the EP day; average excludes the bar under test");

		// RB-29: last-bar exit uses Bars.LastBarOnChart and a MarketThisBar order (fills at this bar's close)
		string epSrc = Src("_EpisodicPivotBase.Strategy.CS");
		string epCreate = Body(epSrc, "override void Create()");
		string epLast = Body(epSrc, "override void onLastHistoricalClose()");
		Check(epCreate != null && epCreate.Contains("m_lxLastBar = OrderCreator.MarketThisBar(") && epCreate.Contains("\"EPLXLB\""),
			"RB-29 last-bar exit is a MarketThisBar order (EPLXLB), not MarketNextBar");
		Check(epCreate != null && epCreate.Contains("m_lxAll = OrderCreator.MarketNextBar("),
			"RB-29 m_lxAll remains MarketNextBar for the other full exits");
		Check(epLast != null && epLast.Contains("m_lxLastBar.Send") && epLast.Contains("journalLastBarExit") && !epLast.Contains("m_lxAll.Send"),
			"RB-29 last-bar send is in onLastHistoricalClose via m_lxLastBar (and journaled), not m_lxAll");
		string csRb29 = Src("_CustomSignal.Strategy.CS");
		int hookCall = csRb29.IndexOf("\tonLastHistoricalClose();");
		Check(hookCall > 0 && csRb29.IndexOf("Bars.LastBarOnChart", hookCall - 200) > 0 && hookCall < csRb29.IndexOf("journalScan();", hookCall) && hookCall < csRb29.IndexOf("RUN-END id(", hookCall),
			"RB-29 onLastHistoricalClose runs on Bars.LastBarOnChart, before journalScan and RUN-END");

		// RB-30: DEFAULT_… are const
		foreach (string f in new[] { "_EpisodicPivotLE.Strategy.CS", "_EpisodicPivotHighVolumeLE.Strategy.CS", "_EpisodicPivotLELX.Strategy.CS", "_EpisodicPivotHighVolumeLELX.Strategy.CS" })
			Check(Src(f).Contains("public const int DEFAULT_ENTRIES_PER_TIME_FILTER"), "RB-30 " + f + " DEFAULT_ENTRIES_PER_TIME_FILTER is const");
		Check(Src("_ParabolicShortSESX.Strategy.CS").Contains("public const int DEFAULT_FRACTAL_LAYERS"), "RB-30 Parabolic DEFAULT_FRACTAL_LAYERS is const");

		// RB-31: SxP filled flag is set when |position| drops after the send
		string para = Src("_ParabolicShortSESX.Strategy.CS");
		Check(para.Contains("m_retracementExitSent") && para.Contains("m_sizeAtRetracementSend") && para.Contains("openSize < m_sizeAtRetracementSend"),
			"RB-31 Parabolic sets the filled flag once |MarketPosition| drops after SxP");

		// RB-32: no Friday entries at or after the Friday exit time, in both entry paths
		Check(para.Contains("ExitFriday && m_primaryTimeFrame.Time[0].DayOfWeek == DayOfWeek.Friday") &&
			para.Contains("TimeOfDay >= m_exitTime.TimeOfDay"), "RB-32 Friday entry blocked at/after ExitTime");
		int fridayGates = 0;
		foreach (string m in new[] { "entryFirstBearishBar", "entryFirstLowerHigh" })
		{
			string b = Body(para, m + "()");
			if (b != null && b.Contains("ExitFriday") && b.Contains("DayOfWeek.Friday")) fridayGates++;
		}
		Check(fridayGates == 2, "RB-32 both entryFirstBearishBar and entryFirstLowerHigh gate Friday");

		// RB-33 / RB-34 (D-6)
		string trSrc = Src("_TimeRangeSignal.Strategy.CS");
		Check(FirstStatement(Body(trSrc, "override void CalcBar()")) == "base.CalcBar()", "RB-33 _TimeRangeSignal.CalcBar calls base.CalcBar() first");
		Check(trSrc.Contains("public abstract class _TimeRangeSignal"), "RB-34 _TimeRangeSignal is abstract");
		Check(!Regex.IsMatch(trSrc, @"\[Input\]"), "RB-34 no new [Input] on _TimeRangeSignal");
		Check(Src("_QullamaggieBase.Strategy.CS").Contains("abstract class _QullamaggieBase : _TimeRangeSignal"), "RB-34 only _QullamaggieBase derives from TimeRange (still abstract)");

		// RB-35..38 (D-7)
		string q = Src("_QullamaggieBase.Strategy.CS");
		string qExit = Body(q, "protected void calcExit()");
		Check(qExit != null && qExit.Contains("m_entrySize = currentPositionSize") && qExit.Contains("m_entryDateTime == DateTime.MinValue"),
			"RB-35 m_entrySize is |MarketPosition| on the first bar in the position");
		Check(qExit != null && qExit.Contains("GenerateBreakEven(0)") && qExit.Contains("GenerateStopLoss(m_riskAmountPerContract)"),
			"RB-36 risk stop before the first exit, GenerateBreakEven(0) after");
		Check(qExit != null && qExit.Contains("inSessionWindow") && qExit.Contains("m_exitSecondTimeSpan"),
			"RB-37 MA exits are gated on the session-window flag");
		string qStart = Body(q, "override void StartCalc()");
		Check(qStart != null && qStart.Contains("m_exitSecondTimeSpan = TimeSpan.FromMinutes(ExitSecondMinutesBeforeSessionEnd)"),
			"RB-37 StartCalc assigns m_exitSecondTimeSpan from ExitSecondMinutesBeforeSessionEnd");
		Check(q.Contains("public const double DEFAULT_EXIT_FIRST_EXIT_PERCENT") && q.Contains("ExitFirstExitPercent = DEFAULT_EXIT_FIRST_EXIT_PERCENT"),
			"RB-38 ExitFirstExitPercent default is DEFAULT_EXIT_FIRST_EXIT_PERCENT, not the days constant");

		// RB-39 / 40 / 41 helpers
		Check(LelxSess.sessionEntryAllowed(0, 0), "RB-39 cap 0 is unlimited");
		Check(LelxSess.sessionEntryAllowed(5, 0), "RB-39 cap 0 still allows after 5 entries");
		Check(LelxSess.sessionEntryAllowed(0, 1), "RB-39 cap 1 allows the first");
		Check(!LelxSess.sessionEntryAllowed(1, 1), "RB-39 cap 1 blocks the second");
		Check(LelxSess.resetSessionEntries(3, true) == 0, "RB-39 new Globex day resets the counter");
		Check(LelxSess.resetSessionEntries(3, false) == 3, "RB-39 mid-session keeps the counter");

		Check(LelxSess.sameGlobexSession(new DateTime(2024, 9, 11), new DateTime(2024, 9, 11)), "RB-41 same Globex date");
		Check(!LelxSess.sameGlobexSession(new DateTime(2024, 9, 11), new DateTime(2024, 9, 12)), "RB-41 different Globex date");

		TimeSpan rthStart = new TimeSpan(9, 30, 0), rthValueEnd = new TimeSpan(16, 0, 0);
		Check(LelxSess.minutesUntilRthValueEndEt(new TimeSpan(15, 55, 0), rthStart, rthValueEnd) == 5, "RB-40 15:55 ET -> 5 minutes to 16:00");
		Check(LelxSess.minutesUntilRthValueEndEt(new TimeSpan(16, 0, 0), rthStart, rthValueEnd) == 0, "RB-40 16:00 ET -> 0 minutes to the value close");
		Check(LelxSess.minutesUntilRthValueEndEt(new TimeSpan(16, 05, 0), rthStart, rthValueEnd) == -1, "RB-40 16:05 ET is past the 16:00 value close");
		Check(LelxSess.minutesUntilRthValueEndEt(new TimeSpan(16, 15, 0), rthStart, rthValueEnd) == -1, "RB-40 16:15 ET (RthEnd) is past the value close");
		Check(LelxSess.minutesUntilRthValueEndEt(new TimeSpan(9, 30, 0), rthStart, rthValueEnd) == -1, "RB-40 9:30 ET is not inside (RthStart, RthValueEnd]");
		Check(LelxSess.minutesUntilRthValueEndEt(new TimeSpan(9, 31, 0), rthStart, rthValueEnd) == 6 * 60 + 29, "RB-40 9:31 ET is in the value window");

		// !AllowOutsideRth: flatten FlatMinutesBeforeClose minutes before 16:00, or at once if already outside RTH
		Check(LelxSess.shouldFlatBeforeClose(5, false, true, 5), "RB-40 RTH value window, 5 minutes to 16:00, flatMinutes 5");
		Check(!LelxSess.shouldFlatBeforeClose(5, false, true, 6), "RB-40 RTH value window, 6 minutes to 16:00, still in session");
		Check(LelxSess.shouldFlatBeforeClose(5, false, true, 0), "RB-40 RTH value window, at the 16:00 close");
		Check(LelxSess.shouldFlatBeforeClose(5, false, false, -1), "RB-40 already outside RTH with a position -> flatten at once");
		// AllowOutsideRth: never flatten here; positions may be held overnight (including through 17:00)
		Check(!LelxSess.shouldFlatBeforeClose(5, true, true, 5), "RB-40 AllowOutsideRth, 5 minutes to 16:00, do not flatten");
		Check(!LelxSess.shouldFlatBeforeClose(5, true, false, -1), "RB-40 AllowOutsideRth, already outside RTH, do not flatten");
		Check(!LelxSess.shouldFlatBeforeClose(-1, false, false, -1), "RB-40 flatMinutes < 0 disables the flatten");

		string lelx = Src("_DeltaDivRevFuturesLELX.Strategy.CS");
		string lelx2 = Src("_DeltaDivRevFuturesLELX2.Strategy.CS");
		Check(!lelx.Contains("inFlatWindow()") && !lelx.Contains("m_lxFlat") && !lelx.Contains("\"DdrFlat\"") && !lelx.Contains("FlatMinutesBeforeClose"), "RB-40 / D10-4 LELX has no DdrFlat flat window of its own any more (GX flat-by)");
		string armLx = Body(lelx, "private void armExit(") ?? "";
		Check(armLx.Contains("GxConfig.SessionExit = ESessionExit.FlatBy;") && armLx.Contains("GxConfig.FlatByHHMM = flatByExchangeHhmm(-1);") && (Body(lelx, "private bool entryCutoff()") ?? "").Contains("gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat)"),
			"RB-40 / D10-4 LELX flattens through GX FlatBy at the exchange-zone flat-by (flatByExchangeHhmm(-1)) and blocks entries NoEntryMinutesBeforeFlat before the cutoff");
		Check(lelx2.Contains("inFlatWindow()") && lelx2.Contains("m_lxFlat") && lelx2.Contains("\"DdrFlat\""), "RB-40 LELX2 has DdrFlat and uses the flat window");
		Check(lelx2.Contains("minutesUntilRthValueEndEt(") && lelx2.Contains("RthValueEndEt(") && !lelx2.Contains("MinutesUntilClose(MarketSession.Rth)") && !lelx2.Contains("minutesUntilGlobexCloseEt("),
			"RB-40 LELX2 measures the flat window from RthValueEnd, not RthEnd or the Globex close");
		Check(lelx2.Contains("resetSessionEntries(") && lelx2.Contains("sessionEntryAllowed(") && lelx2.Contains("m_entriesThisSession++"),
			"RB-39 LELX2 increments the per-session counter on Send and resets on a new Globex day");
		Check(lelx.Contains("_DeltaDivRevFuturesSESX.samePeriod(fpS == null, fpP == null, fpS != null ? fpS.ResetKey : DateTime.MinValue, fpP != null ? fpP.ResetKey : DateTime.MinValue)") && !lelx.Contains("LelxRules.sameGlobexSession(") && !lelx.Contains("GlobexDate(Bars.Time[swingAgo])"),
			"RB-41 / D10-4 LELX compares two swings only inside one CVD period (samePeriod over the Footprint ResetKey), not by Globex date");
		Check(lelx2.Contains("sameGlobexSession(GlobexDate(m_price.Time[0]), GlobexDate(m_price.Time[1]))"),
			"RB-41 LELX2 does not difference cumulative delta across a Globex reset");

		// RB-42: unused MAs removed; public length inputs kept
		Check(!lelx2.Contains("m_priceMA") && !lelx2.Contains("m_cumulativeDeltaMA") && !lelx2.Contains("new Function._SuperSmoother(this)"),
			"RB-42 LELX2 SuperSmoother MAs are gone");
		Check(lelx2.Contains("public int PriceMomentumLength") && lelx2.Contains("public int VolumeMomentumLength"),
			"RB-42 LELX2 keeps the public length inputs");

		// RB-45: short stubs use short stop wording
		Check(File.ReadAllText(Path.Combine(s_root, "_AbsorptionRevFuturesSESX.Strategy.CS")).Contains("above the absorption high"),
			"RB-45 Absorption SESX stop is above the absorption high");
		Check(File.ReadAllText(Path.Combine(s_root, "_StackedImblContSESX.Strategy.CS")).Contains("above the zone high of the stacked imbalance high"),
			"RB-45 Stacked SESX stop is above the zone high");

		// RB-46 (D-10): all seven stubs are implemented now (D10-1 POC, D10-2 DeltaDiv SESX, D10-3 Absorption and StackedImbl); the D-10 blocks below check them
		string[] d10All = { "_AbsorptionRevFuturesLELX.Strategy.CS", "_AbsorptionRevFuturesSESX.Strategy.CS", "_StackedImblContLELX.Strategy.CS", "_StackedImblContSESX.Strategy.CS",
			"_POCPullbackLELX.Strategy.CS", "_POCPullbackSESX.Strategy.CS", "_DeltaDivRevFuturesSESX.Strategy.CS" };

		// RB-43/MBB: "Tried to reference back more bars (MaxBarsBack+1) than allowed by MaxBarsBack" (AMD 5m + AMD Daily + SPY Daily, MBB 49 -> 50,
		// MBB 100 -> 101). Cause: _BreakoutAutoLELX evaluated Close.Lowest(63/126, y) on every bar and only tested CurrentBar on the result.
		// A reader that behaves like MC (throws on an index > MaxBarsBack or >= CurrentBar) reproduces the old unguarded read.
		Func<int, int, Func<int, double>> mcReader = (mbb, currentBar) => i =>
		{
			if (i > mbb) throw new InvalidOperationException($"Tried to reference back more bars ({i}) than allowed by MaxBarsBack");
			if (i >= currentBar) throw new InvalidOperationException($"Tried to reference before the first bar ({i})");
			return 100.0 + i;
		};
		Func<Func<int, double>, int, int, double> unguardedLowest = (rd, len, off) => { double lo = double.MaxValue; for (int i = off; i < off + len; ++i) lo = Math.Min(lo, rd(i)); return lo; };
		foreach (int mbb in new[] { 49, 100 })
		{
			string msg = null;
			try { unguardedLowest(mcReader(mbb, 400), 126, 1); } catch (InvalidOperationException e) { msg = e.Message; }
			Check(msg != null && msg.Contains("(" + (mbb + 1) + ")"), $"RB-43/MBB the old unguarded Lowest(126, y) throws at index MBB+1 ({mbb} -> {mbb + 1}) - the reported blocker");
			Check(Cs.lowestWithin(mcReader(mbb, 400), 400, mbb, 126, 1) == 0.0, $"RB-43/MBB guarded lowestWithin(126, 1) is 'not available' (0.0) and does not throw at MBB {mbb}");
			Check(Cs.lowestWithin(mcReader(mbb, 400), 400, mbb, 21, 1) == 101.0, $"RB-43/MBB a 21-bar lookback still works at MBB {mbb}");
		}
		Check(Cs.lowestWithin(mcReader(200, 400), 400, 200, 126, 1) == 101.0, "RB-43/MBB 126 deep at offset 1 is readable once MBB >= 126 (deepest index 126)");
		Check(Cs.canReadBack(400, 126, 126, 1) && !Cs.canReadBack(400, 125, 126, 1), "RB-43/MBB MBB boundary: deepest index offset+length-1 must be <= MBB");
		Check(Cs.canReadBack(21, 100, 21, 0) && !Cs.canReadBack(20, 100, 21, 0) && Cs.canReadBack(22, 100, 21, 1) && !Cs.canReadBack(21, 100, 21, 1), "RB-43/MBB CurrentBar boundary: deepest index must be <= CurrentBar-1");
		Check(Cs.maxReadLength(5, 49, 0) == 5 && Cs.maxReadLength(400, 49, 0) == 50 && Cs.maxReadLength(400, 49, 1) == 49 && Cs.maxReadLength(3, 49, 7) == 0 && Cs.maxReadLength(400, 3, 7) == 0,
			"RB-43/MBB maxReadLength clamps to the first bar and to MaxBarsBack");
		Check(!Cs.canReadBack(400, 49, 0, 0) && Cs.lowestWithin(mcReader(49, 400), 400, 49, 0, 0) == 0.0, "RB-43/MBB a zero-length read is never 'readable'");

		// every deep multi-bar read in the Breakout / EP-HV / TimeRange family goes through hasBarsBack / clampedBarsBack
		foreach (string f in new[] { "_BreakoutBase.Strategy.CS", "_BreakoutAutoBase.Strategy.CS", "_BreakoutAutoLELX.Strategy.CS", "_BreakoutLELX.Strategy.CS", "_BreakoutSESX.Strategy.CS",
			"_EpisodicPivotHighVolumeLE.Strategy.CS", "_EpisodicPivotHighVolumeLELX.Strategy.CS", "_TimeRangeSignal.Strategy.CS", "_ParabolicShortSESX.Strategy.CS" })
		{
			foreach (string line in Src(f).Split('\n'))
			{
				if (!Regex.IsMatch(line, @"\.(Lowest|Highest|Average|AverageCustom)\(")) continue;
				Check(line.Contains("hasBarsBack(") || line.Contains("clampedBarsBack(") || line.Contains("if (n > 0)") || line.Contains("double avgVolume"), "RB-43/MBB " + f + " guards: " + line.Trim());
			}
		}
		string autoLelxSend = Body(Src("_BreakoutAutoLELX.Strategy.CS"), "override void sendEntry()") ?? "";
		Check(Regex.Matches(autoLelxSend, @"hasBarsBack\(m_dailyTimeframe, (21|63|126), y,").Count == 3 && autoLelxSend.Contains("hasBarsBack(m_dailyTimeframe, 3, y,"), "RB-43/MBB AutoLELX guards the 3/21/63/126 daily lookbacks");
		{
			string raw = Src("_BreakoutBase.Strategy.CS");
			Check(raw.Contains("hasBarsBack(m_dailyTimeframe, LookBack, 0,") && Regex.Matches(raw, @"clampedBarsBack\(m_dailyTimeframe, LookBack, 0,").Count == 2, "RB-43/MBB _BreakoutBase guards updatePercentChange and the XDay stops (AutoBase inherits, RB-44)");
		}
		string parab = Src("_ParabolicShortSESX.Strategy.CS");
		Check(Regex.Matches(parab, @"hasBarsBack\(m_dailyTimeFrame, 1, ParabolicGrowthLength,").Count == 2, "RB-43/MBB Parabolic guards Close[ParabolicGrowthLength] in both entries");

		// ---- RB-43 follow-up (2026-12-02): AutoLELX 0-trade diagnosis, optional Data3, silent skips ----
		// momentumClauses: yesterday's close must be > 1.3x the 21/63/126-day closing low; an unreadable lookback (low 0.0) is a false clause
		int un;
		Check(AutoLx.momentumClauses(130.1, 100, 100, 100, AutoLx.MOMENTUM_RATIO, out un) == 7 && un == 0, "RB-43 momentum: all three clauses pass above 1.3x");
		Check(AutoLx.momentumClauses(130.0, 100, 100, 100, AutoLx.MOMENTUM_RATIO, out un) == 0 && un == 0, "RB-43 momentum: exactly 1.3x does not pass (strict >)");
		Check(AutoLx.momentumClauses(150, 100, 0.0, 0.0, AutoLx.MOMENTUM_RATIO, out un) == 1 && un == 6, "RB-43 momentum: unreadable 63/126 lookbacks only drop their own clauses");
		Check(AutoLx.momentumNames(6) == "63,126-day" && AutoLx.momentumNames(1) == "21-day", "RB-43 momentum names");

		// synthetic AMD-like dailies, newest first (index = bars ago), read through the MC-like throwing reader with the strategy's own guards
		Func<double, Func<int, double>> rally = slope => i => 100.0 + (299 - i) * slope;   // steady climb, 300 bars
		Func<int, int, int, int, int> maskFor = (mbb, y, bars, dummy) =>
		{
			Func<int, double> close = rally(0.5);
			Func<int, double> rd = k => { if (k > mbb) throw new InvalidOperationException("MBB " + k); if (k >= bars) throw new InvalidOperationException("history " + k); return close(k); };
			int unavail;
			return AutoLx.momentumClauses(rd(y), Cs.lowestWithin(rd, bars, mbb, 21, y), Cs.lowestWithin(rd, bars, mbb, 63, y), Cs.lowestWithin(rd, bars, mbb, 126, y), AutoLx.MOMENTUM_RATIO, out unavail);
		};
		// 0.5/bar: only the 126-day clause (249 / 186.5 = 1.335) clears 1.3x; 63-day is 1.14, 21-day is 1.04
		Check(maskFor(200, 1, 300, 0) == 4, "RB-43 synthetic climb, MBB 200: only the 126-day clause passes (entries possible)");
		Check(maskFor(100, 1, 300, 0) == 0 && maskFor(49, 1, 300, 0) == 0, "RB-43 same climb at MBB 100/49: the 126-day clause is not readable, so NO clause passes -> 0 entries is expected there");
		// a sharp last-month rally: the 21-day clause passes at every MBB (guards must not change a clause that fits)
		Func<int, double> spike = i => i < 15 ? 160.0 - i : 100.0;
		foreach (int mbb in new[] { 49, 100, 200 })
		{
			Func<int, double> rd2 = k => { if (k > mbb) throw new InvalidOperationException("MBB " + k); return spike(k); };
			int ua;
			int m = AutoLx.momentumClauses(rd2(1), Cs.lowestWithin(rd2, 300, mbb, 21, 1), Cs.lowestWithin(rd2, 300, mbb, 63, 1), Cs.lowestWithin(rd2, 300, mbb, 126, 1), AutoLx.MOMENTUM_RATIO, out ua);
			Check((m & 1) == 1, "RB-43 21-day clause passes at MBB " + mbb + " (guards do not touch a lookback that fits)");
			Check(mbb >= 130 ? (m == 7 && ua == 0) : (mbb >= 64 ? ua == 4 : ua == 6), "RB-43 unavailable-lookback bits at MBB " + mbb);
		}

		// optional market data: marketTrend mirrors the old series test, now over hand-tracked current/previous Data3 values
		Check(AutoBb.marketTrend(11, 10, 9, 8) == 1 && AutoBb.marketTrend(9, 10, 11, 12) == -1 && AutoBb.marketTrend(11, 10, 9, 9) == 0 && AutoBb.marketTrend(11, 11, 9, 8) == 0 && AutoBb.marketTrend(10, 9, 10, 9) == 0,
			"RB-43 marketTrend bullish / bearish / consolidating");
		string autoBaseSrc = Src("_BreakoutAutoBase.Strategy.CS");
		Check(!Regex.IsMatch(autoBaseSrc, @"VariableSeries<double>\s*\([^)]*,\s*3\s*\)") && !autoBaseSrc.Contains("m_marketFastMASeries") && !autoBaseSrc.Contains("m_marketSlowMASeries"),
			"RB-43 no VariableSeries bound to data stream 3 (MC then demands Data3: 'Study is missing Data 3')");
		Check(Regex.Matches(autoBaseSrc, @"BarsOfData\(3\)").Count == 1 && Regex.Matches(autoBaseSrc, @"IsExist\(3\)").Count == 1 && (Body(autoBaseSrc, "override void StartCalc()") ?? "").Contains("IsExist(3)"),
			"RB-43 Data3 is only touched in StartCalc, behind IsExist(3)");
		Check((Body(autoBaseSrc, "override void StartCalc()") ?? "").Contains("market filter OFF"), "RB-43 StartCalc traces an Info line when Data3 is absent");
		foreach (string f in new[] { "_BreakoutAutoLELX.Strategy.CS", "_BreakoutLELX.Strategy.CS", "_BreakoutSESX.Strategy.CS" })
		{
			string se = Body(Src(f), "override void sendEntry()") ?? "";
			Check(se.Contains("filterTally(\"ENTRY\")") && se.Contains("filterTally(\"positionSize=0\"") && se.Contains("averageRangeUnavailable"), "RB-43 " + f + " tallies entries and the silent skips");
		}
		string autoSe = Body(Src("_BreakoutAutoLELX.Strategy.CS"), "override void sendEntry()") ?? "";
		foreach (string key in new[] { "\"marketMode=\"", "noPreviousDailyBar", "avgVolume<=AvgVolumeFilter", "momentumRejectKey(unavailable)", "dayNotBullish", "noRangeExpansion" })
			Check(autoSe.Contains(key), "RB-43 AutoLELX tallies " + key);
		Check(autoSe.IndexOf("TimeOfDay < m_startTime") < autoSe.IndexOf("filterTally(\"marketMode="), "RB-43 AutoLELX: the entry window is tested before any filter is counted");

		// RejectTally: one summary per day, run totals, nothing per bar
		var tally = new Cs.RejectTally();
		DateTime d1 = new DateTime(2024, 3, 4), d2x = new DateTime(2024, 3, 5);
		Check(tally.Add(d1, "momentum") == null && tally.Add(d1, "momentum") == null && tally.Add(d1, "ENTRY") == null, "RB-43 tally: no line while the day is open");
		string prevLine = tally.Add(d2x, "marketMode=Consolidating");
		Check(prevLine == "filter summary 2024-03-04: ENTRY=1, momentum=2", "RB-43 tally: previous day's summary on day change: " + prevLine);
		Check(tally.FlushDay() == "filter summary 2024-03-05: marketMode=Consolidating=1", "RB-43 tally: FlushDay writes the open day");
		Check(tally.RunLine() == "filter summary (run): ENTRY=1, marketMode=Consolidating=1, momentum=2", "RB-43 tally: run totals");
		Check(tally.FlushDay() == null, "RB-43 tally: an empty day writes nothing");
		tally.Reset();
		Check(tally.RunLine() == null, "RB-43 tally: Reset clears the run");
		string csSrc = Src("_CustomSignal.Strategy.CS");
		Check((Body(csSrc, "override void StopCalc()") ?? "").Contains("flushFilterTally();") && csSrc.Contains("m_filterTally.Reset();"), "RB-43 tally flushed at StopCalc and reset in StartCalc");

		// ---- RB-43 follow-up 2 (2026-12-02): secondary-stream bar counts, RUN-END tally ----
		// MC: CurrentBar is relative to the first calculated bar of each stream; FullSymbolData.Current = CurrentBar + MaxBarsBack. A 5m chart with a
		// daily Data2 (from 1/2/2024, MBB 200) starts at Data2 bar ~201, where Data2.CurrentBar is 1, 2, 3 ... but 200 daily bars can be read.
		Check(Cs.availableBars(1, 201, 200) == 201 && Cs.availableBars(3, 0, 200) == 203 && Cs.availableBars(150, 350, 200) == 350, "RB-43 availableBars = max(FullSymbolData.Current, CurrentBar + MaxBarsBack)");
		Func<int, int, int, Func<int, double>> dailyReader = (mbb, absBars, cur) => i => { if (i > mbb) throw new InvalidOperationException("MBB " + i); if (i >= absBars) throw new InvalidOperationException("before first bar " + i); return 100.0 + i; };
		int wrongReadable = 0, rightReadable = 0;
		for (int cur = 1; cur <= 400; ++cur)   // Data2.CurrentBar after the study started; Data2 had 200 bars before the first calculated bar
		{
			int full = cur + 200;   // FullSymbolData.Current
			bool old126 = Cs.canReadBack(cur, 200, 126, 1);                    // the ee75723..dd81e45 rule: CurrentBar as the bar count
			bool now126 = Cs.canReadBack(Cs.availableBars(cur, full, 200), 200, 126, 1);
			if (old126) wrongReadable++;
			if (now126) rightReadable++;
			Check(now126 && Cs.canReadBack(Cs.availableBars(cur, full, 200), 200, 21, 1) && Cs.canReadBack(Cs.availableBars(cur, full, 200), 200, 63, 1) && Cs.canReadBack(Cs.availableBars(cur, full, 200), 200, 3, 1),
				"RB-43 secondary daily stream, MBB 200, Data2.CurrentBar " + cur + ": 3/21/63/126-day reads are readable");
			if (cur == 1 || cur == 20) Check(!old126, "RB-43 (regression model) the CurrentBar-based rule wrongly said 'not readable' at Data2.CurrentBar " + cur);
			Func<int, double> rd = dailyReader(200, full, cur);
			Check(Cs.lowestWithin(rd, Cs.availableBars(cur, full, 200), 200, 126, 1) == 101.0, "RB-43 lowestWithin(126, 1) reads at Data2.CurrentBar " + cur + " without a toast");
		}
		Check(wrongReadable == 400 - 126 && rightReadable == 400, "RB-43 the old rule blocked the 126-day read for the first 126 daily bars (" + wrongReadable + " readable of 400); the new rule never");
		// the toast stays prevented: never deeper than MaxBarsBack, whatever the bar count
		Check(!Cs.canReadBack(Cs.availableBars(300, 500, 200), 200, 202, 0) && Cs.canReadBack(Cs.availableBars(300, 500, 200), 200, 201, 0) && !Cs.canReadBack(Cs.availableBars(300, 500, 200), 200, 126, 76) && Cs.canReadBack(Cs.availableBars(300, 500, 200), 200, 126, 75),
			"RB-43 deepest index stays <= MaxBarsBack on a long stream (202 deep / 126 at offset 76 refused; 201 deep, 126 at offset 75 ok)");
		Check(!Cs.canReadBack(Cs.availableBars(1, 40, 49), 49, 63, 1) && Cs.canReadBack(Cs.availableBars(1, 40, 49), 49, 21, 1) && !Cs.canReadBack(Cs.availableBars(1, 10, 0), 0, 21, 1),
			"RB-43 MBB 49: 21-day readable, 63-day not; a stream with fewer bars than asked is still refused");
		// the strategy files use barsAvailable, not CurrentBar, for 'do enough daily bars exist'
		foreach (string f in new[] { "_BreakoutBase.Strategy.CS", "_BreakoutAutoBase.Strategy.CS", "_EpisodicPivotLE.Strategy.CS", "_EpisodicPivotLELX.Strategy.CS", "_EpisodicPivotHighVolumeLE.Strategy.CS",
			"_EpisodicPivotHighVolumeLELX.Strategy.CS", "_ParabolicShortSESX.Strategy.CS", "_QullamaggieBase.Strategy.CS", "_BreakoutAutoLELX.Strategy.CS" })
		{
			string src = Src(f);
			Check(!Regex.IsMatch(src, @"m_dailyTime[fF]rame\.CurrentBar") && !src.Contains("bars.CurrentBar"), "RB-43 " + f + " has no stream-relative CurrentBar test on the daily stream");
		}
		string cs2 = Src("_CustomSignal.Strategy.CS");
		Check(Body(cs2, "bool hasBarsBack(") != null && Body(cs2, "bool hasBarsBack(").Contains("barsAvailable(bars)") && Body(cs2, "int clampedBarsBack(").Contains("barsAvailable(bars)") && Body(cs2, "int dailyLookback(").Contains("barsAvailable(daily)"),
			"RB-43 hasBarsBack / clampedBarsBack / dailyLookback use barsAvailable");
		// RUN-END: the run total is written with RUN-END (StopCalc is not reached at the end of a backtest) and not twice
		int runEnd = cs2.IndexOf("if (!m_runEndLogged && Bars.LastBarOnChart");
		Check(runEnd > 0 && cs2.IndexOf("flushFilterTally();", runEnd) > runEnd && cs2.IndexOf("flushFilterTally();", runEnd) < cs2.IndexOf("RUN-END id(", runEnd), "RB-43 filter summary is flushed just before the RUN-END line");
		var t2 = new Cs.RejectTally();
		t2.Add(new DateTime(2024, 3, 4), "momentum");
		Check(t2.FlushDay() == "filter summary 2024-03-04: momentum=1" && t2.RunLine() == "filter summary (run): momentum=1" && t2.RunLine() == null, "RB-43 tally: run total printed once (RUN-END then StopCalc)");
		t2.Add(new DateTime(2024, 3, 5), "ENTRY");
		Check(t2.RunLine() == "filter summary (run): ENTRY=1, momentum=1", "RB-43 tally: counts after RUN-END are reported again at StopCalc");
		// header note (comment only)
		string rawAuto = File.ReadAllText(Path.Combine(s_root, "_BreakoutAutoLELX.Strategy.CS"));
		Check(rawAuto.Contains("Optional market daily series") && rawAuto.Contains("SPY cannot be added to an @ES Exchange-time chart"), "RB-43 AutoLELX header documents optional Data3 and the futures time-zone rule");

		// ---- skip-logging-2: filter detail, ENTRY line, processExit, market-filter stamp, #168 skip sites ----
		string autoSe2 = Body(Src("_BreakoutAutoLELX.Strategy.CS"), "override void sendEntry()") ?? "";
		int sizeGuard = autoSe2.IndexOf("if (size > 0)");
		Check(sizeGuard >= 0 && autoSe2.IndexOf("bullish range expansion detected", sizeGuard) > sizeGuard && autoSe2.IndexOf("bullish range expansion detected") == autoSe2.IndexOf("bullish range expansion detected", sizeGuard),
			"skip-log-2 AutoLELX sendEntry Info line is only written when size > 0 (ENTRY tally matches the entry line)");
		foreach (string f in new[] { "_BreakoutLELX.Strategy.CS", "_BreakoutSESX.Strategy.CS" })
		{
			string se = Body(Src(f), "override void sendEntry()") ?? "";
			int g = se.IndexOf("if (size > 0)");
			Check(g >= 0 && se.IndexOf("range expansion detected", g) > g, "skip-log-2 " + f + " entry Info line is only written when size > 0");
		}
		string autoBase2 = Src("_BreakoutAutoBase.Strategy.CS");
		string bbProcExit = Body(Src("_BreakoutBase.Strategy.CS"), "void processExit(") ?? "";
		Check(bbProcExit.Contains("m_processExitLogKeys") && bbProcExit.Contains("ETraceLevel.Debug") && Src("_BreakoutBase.Strategy.CS").Contains("m_processExitLogKeys.Clear()"),
			"skip-log-2 processExit Info is state-change-only (repeat sends are Debug); keys clear when flat");
		Check(!autoBase2.Contains("void processExit(") && autoBase2.Contains(": _BreakoutBase"),
			"skip-log-2 AutoBase inherits processExit from BreakoutBase (RB-44)");
		Check((Body(autoBase2, "override void StartCalc()") ?? "").Contains("m_marketFilterLogPending = true") && (Body(autoBase2, "void onCalcBarReady()") ?? "").Contains("if (m_marketFilterLogPending)") && ! (Body(autoBase2, "override void StartCalc()") ?? "").Contains("trace(ETraceLevel.Info, m_marketFilterLog)") && !autoBase2.Contains("override void CalcBar("),
			"skip-log-2 market filter ON/OFF is deferred from StartCalc to onCalcBarReady (first stamped CalcBar; AutoBase does not override CalcBar, RB-44)");

		// RB-44: _BreakoutAutoBase : _BreakoutBase, keep only MarketMode
		Check(autoBase2.Contains("class _BreakoutAutoBase : _BreakoutBase") && !autoBase2.Contains(": _CustomSignal"),
			"RB-44 AutoBase extends _BreakoutBase, not _CustomSignal");
		Check(autoBase2.Contains("enum EMarketMode") && autoBase2.Contains("public EMarketMode MarketMode") && autoBase2.Contains("void updateMarketIndicators()") && autoBase2.Contains("DEFAULT_MARKET_MA_FAST") && autoBase2.Contains("DEFAULT_MARKET_MA_SLOW"),
			"RB-44 AutoBase keeps MarketMode, EMarketMode, and the Data3 SuperSmoothers");
		Check(!autoBase2.Contains("enum EStopLossPlacement") && !autoBase2.Contains("void updatePercentChange(") && !autoBase2.Contains("void sendStopLoss(") && !autoBase2.Contains("void flattenIfMaxPeriodReached("),
			"RB-44 AutoBase no longer duplicates BreakoutBase trade/exit members");
		Check(FirstStatement(Body(autoBase2, "protected override void Create()")) == "base.Create()" && FirstStatement(Body(autoBase2, "protected override void StartCalc()")) == "base.StartCalc()",
			"RB-44 AutoBase Create/StartCalc call the BreakoutBase method first");
		string bbCalc = Body(Src("_BreakoutBase.Strategy.CS"), "override void CalcBar()") ?? "";
		int iBase = bbCalc.IndexOf("base.CalcBar();");
		int iReady = bbCalc.IndexOf("onCalcBarReady();");
		int iPct = bbCalc.IndexOf("updatePercentChange();");
		int iExtra = bbCalc.IndexOf("updateExtraIndicators();");
		Check(iBase >= 0 && iReady > iBase && iPct > iReady && iExtra > iPct,
			"RB-44 BreakoutBase CalcBar order: CustomSignal.CalcBar, onCalcBarReady, updatePercentChange, updateExtraIndicators");
		Check((Body(autoBase2, "void onCalcBarReady()") ?? "").Contains("m_marketFilterLogPending") && (Body(autoBase2, "void updateExtraIndicators()") ?? "").Contains("updateMarketIndicators()"),
			"RB-44 AutoBase hooks flush the market-filter log then refresh MarketMode before sendEntry");
		Check(Src("_BreakoutAutoLELX.Strategy.CS").Contains("MarketMode") && Src("_BreakoutAutoLELX.Strategy.CS").Contains("EMarketMode"),
			"RB-44 AutoLELX still reads MarketMode from AutoBase");
		Check((Body(Src("_BreakoutAutoBase.Strategy.CS"), "override void StartCalc()") ?? "").Contains("base.StartCalc()"),
			"RB-24 AutoBase StartCalc calls base.StartCalc() so the Exchange flag is still set");
		var tOn = new Cs.RejectTally();
		DateTime dOn = new DateTime(2024, 3, 4);
		Check(tOn.Add(dOn, "momentum") == null && tOn.LastWasFirst, "skip-log-2 RejectTally.LastWasFirst is true on the first count of a key that day");
		Check(tOn.Add(dOn, "momentum") == null && !tOn.LastWasFirst, "skip-log-2 RejectTally.LastWasFirst is false on a repeat of that key the same day");
		Check(tOn.OnDay(dOn) == null && tOn.OnDay(dOn.AddDays(1)) == "filter summary 2024-03-04: momentum=2", "skip-log-2 RejectTally.OnDay flushes the finished day");
		string cs3 = Src("_CustomSignal.Strategy.CS");
		Check(cs3.Contains("flushFilterDay()") && cs3.Contains("filterTally(string key, string detail)") && cs3.Contains("journalLastBarExit("),
			"skip-log-2 filter day flush, filterTally detail, and journalLastBarExit are in _CustomSignal");
		foreach (string f in new[] { "_EpisodicPivotLE.Strategy.CS", "_EpisodicPivotLELX.Strategy.CS", "_EpisodicPivotHighVolumeLE.Strategy.CS", "_EpisodicPivotHighVolumeLELX.Strategy.CS",
			"_ParabolicShortSESX.Strategy.CS", "_QullamaggieBase.Strategy.CS", "_TimeRangeSignal.Strategy.CS", "_DeltaDivRevFuturesLELX2.Strategy.CS" })
			Check(Src(f).Contains("logSkip(") || Src(f).Contains("noteSkip(") || Src(f).Contains("logMissingData("), "skip-log-2 " + f + " wires logSkip/noteSkip/logMissingData");
		{ string lxD = Src("_DeltaDivRevFuturesLELX.Strategy.CS"); Check(!lxD.Contains("BarsOfData(2)") && !lxD.Contains("DeltaType") && !File.ReadAllText(Path.Combine(s_root, "_DeltaDivRevFuturesLELX.Strategy.CS")).Contains("Data2 cumulative delta") && lxD.Contains("logMissingData(\"Data2 daily\")"), "skip-log-2 / D10-4 DeltaDiv LELX has no Data2 delta chart (no BarsOfData(2), no DeltaType) and a missing Data2 daily goes through logMissingData"); }

		// ================= Batch 3 (RB-47..RB-62) =================
		// RB-48 (Ettienne 2026-12-03): min stop is max(|close-MA|, MinStopAtrMult×ATR); risk-only sizing, no equity cap
		Check(Near(AssLE.minStopDistance(100, 99.9, 2.0, 1.0), 2.0), "RB-48 floor wins when |close-MA| is below ATR");
		Check(Near(AssLE.minStopDistance(100, 90, 2.0, 1.0), 10.0), "RB-48 |close-MA| wins when it is already above the ATR floor");
		Check(Near(AssLE.minStopDistance(100, 99.9, 2.0, 1.5), 3.0) && Near(AssLE.minStopDistance(100, 99.9, 2.0, 0), 0.1), "RB-48 multiplier scales the floor; 0 leaves the raw distance");
		Check(AssLE.minStopDistance(100, 99.9, 0, 1.0) == 0 && AssLE.minStopDistance(100, 99.9, double.NaN, 1.0) == 0 && AssLE.minStopDistance(100, 99.9, 2.0, -1) == 0, "RB-48 a missing ATR or a negative multiplier returns 0 (do not size off a near-zero raw distance)");
		// pr191-sizing-followup T8: the RB-48 min stop is now the #159 sizer's sizing distance; the stop sits on the losing side so proposeSize is not Invalid
		Check(Near(AssLE.sizingStop(100, 10, +1), 90) && Near(AssLE.sizingStop(100, 10, -1), 110), "T8 sizingStop: long stop = close - dist, short stop = close + dist");
		Check(AssLE.sizingStop(100, AssLE.minStopDistance(100, 99.9, 2.0, 1.0), +1) < 100 && AssSE.sizingStop(100, AssSE.minStopDistance(100, 100.1, 2.0, 1.0), -1) > 100, "T8 the RB-48 min stop is below the close for a long and above it for a short");
		Check(Near(SS.minStopDistance(50, 50, 1.25, 1.0), 1.25) && Near(AssCross.minStopDistance(50, 50, 1.25, 1.0), 1.25) && Near(SS.sizingStop(50, 1.25, +1), 48.75) && Near(AssCross.sizingStop(50, 1.25, -1), 51.25) && Near(SsCross.sizingStop(20000, 20, +1), 19980), "T8 the same helpers live on _SuperSmoother, _AdaptiveSuperSmootherCross and _SuperSmootherCross");
		// RB-48 on _AdaptiveSuperSmootherSE (Ettienne 2026-12-08: "Yes, apply the RB-48 ATR minimum stop to _AdaptiveSuperSmootherSE and skip zero-size entries")
		Check(Near(AssSE.minStopDistance(100, 100.1, 2.0, 1.0), 2.0) && Near(AssSE.minStopDistance(100, 110, 2.0, 1.0), 10.0), "RB-48 SE short side: dist = max(|close-MA|, mult×ATR)");
		Check(AssSE.minStopDistance(100, 100.1, 0, 1.0) == 0 && AssSE.minStopDistance(100, 100.1, double.NaN, 1.0) == 0 && AssSE.minStopDistance(100, 100.1, 2.0, -1) == 0, "RB-48 SE a missing ATR or a negative multiplier returns 0");
		foreach (string f in new[] { "_AdaptiveSuperSmootherLE.Strategy.CS", "_SuperSmoother.Strategy.CS", "_AdaptiveSuperSmootherCross.Strategy.CS", "_AdaptiveSuperSmootherSE.Strategy.CS" })
		{
			string src = Src(f);
			Check(src.Contains("DEFAULT_MIN_STOP_ATR_MULT = 1.0") && src.Contains("MIN_STOP_ATR_LENGTH = 14") && src.Contains("[Input] public double MinStopAtrMult") && src.Contains("MinStopAtrMult = DEFAULT_MIN_STOP_ATR_MULT"), "RB-48 " + f + " MinStopAtrMult defaults to 1.0 × ATR(14)");
			Check(src.Contains("sizeFromMinStop(") && src.Contains("logSkip(\"min stop ATR not ready\"") && !src.Contains("size 0 (risk too small for min stop)"), "RB-48 " + f + " floors and logSkip when the min stop is not ready; the size-0 skip is the sizer's own line");
			Check(!src.Contains("stopLossBasedPositionSize(Bars, m_"), "RB-48 " + f + " no longer sizes risk off the MA alone");
			string body = Body(src, "private int sizeFromMinStop(double ma, int side)") ?? "";
			Check(body.Contains("return proposeSize(side, close, sizingStop(close, dist, side));") && !body.Contains("stopLossBasedPositionSize(") && !body.Contains("equityBasedPositionSize(") && !body.Contains("capRiskSize("), "RB-48 / T3 " + f + " sizes through the #159 proposeSize on the min-stop distance only");
			var reasons = Regex.Matches(body, "logSkip\\(\"([^\"]+)\"").Cast<Match>().Select(m => m.Groups[1].Value).Distinct().OrderBy(x => x).ToList();
			Check(reasons.Count == 1 && reasons[0] == "min stop ATR not ready", "RB-48 " + f + " records one host skip reason (got: " + string.Join(", ", reasons) + ")");
			Check(body.Contains("if (!(dist > 0) || double.IsInfinity(dist))"), "RB-48 " + f + " NaN-safe distance guard before the sizer");
		}
		{
			string se = Src("_AdaptiveSuperSmootherSE.Strategy.CS");
			string le = Src("_AdaptiveSuperSmootherLE.Strategy.CS");
			Check(se.Contains("private PowerLanguage.Function._ATR m_minStopAtr;") && se.Contains("m_minStopAtr = new PowerLanguage.Function._ATR(this);") && se.Contains("m_minStopAtr.Instrument = Bars;") && se.Contains("m_minStopAtr.Length = MIN_STOP_ATR_LENGTH;"), "RB-48 SE creates and starts the ATR(14) floor like _AdaptiveSuperSmootherLE");
			Check(se.Contains("int size = sizeFromMinStop(m_adaptiveSuperSmoother[0], -1);"), "RB-48 SE sizing goes through sizeFromMinStop on the short side (side -1)");
			string seBody = Body(se, "private int sizeFromMinStop(double ma, int side)") ?? "";
			Check(seBody.Contains("double dist = atrWarm(Bars.CurrentBar, MIN_STOP_ATR_LENGTH) ? minStopDistance(close, ma, atr, MinStopAtrMult) : 0;"), "RB-48 SE dist = max(|close-MA|, mult×ATR) once ATR(14) is warm");
			Check(se.Contains("if (size > 0) m_se.Send(size);") && Regex.Matches(se, @"m_se\.Send\(").Count == 1, "RB-48 SE sends the short entry only when size > 0 (no zero-size order)");
			Check(Regex.IsMatch(le, @"if \(size > 0\) m_le\.Send\(size\);"), "RB-48 LE sends the long entry only when size > 0 (same guard as SE)");
		}
		{
			string cs48 = Src("_CustomSignal.Strategy.CS");
			string eqBars = Body(cs48, "protected int equityBasedPositionSize(IInstrument bars,") ?? "";
			string riskSz = Body(cs48, "protected int riskBasedPositionSize(double risk,") ?? "";
			Check(cs48.Contains("protected int equityBasedPositionSize(IInstrument bars, double maxEquityPerPosPercent = 0.0d, bool useRoundLots = false, bool log = true)") && cs48.Contains("protected int riskBasedPositionSize(double risk, double maxRiskEquityPerPosPercent, bool useRoundLots = false, bool log = true)"), "RB-48 sizing helpers take log (default true) so a host can stay quiet");
			Check(eqBars.Contains("if (log && result <= 0 && sizeProblem == null) logSizeZero(\"equityBasedPositionSize\"") && eqBars.Contains("if (sizeProblem != null && log) logSizeZero(\"equityBasedPositionSize\"") && riskSz.Contains("if (log && result <= 0) logSizeZero(\"riskBasedPositionSize\""), "RB-48 sizing helpers only logSizeZero when log is true");
			Check(eqBars.Contains("if (log && traceOn(ETraceLevel.Debug))") && riskSz.Contains("if (log && traceOn(ETraceLevel.Debug))"), "RB-48 sizing helpers only Debug-trace when log is true");
		}

		// RB-49: _SineWave leaves its inputs alone (the derived 1 + percent values live in private fields)
		string sw = Src("_SineWave.Strategy.CS");
		Check(!Regex.IsMatch(sw, @"LowStartPercent\s*\+=") && !Regex.IsMatch(sw, @"LowEndPercent\s*\+="), "RB-49 no in-place LowStartPercent/LowEndPercent += 1");
		Check(sw.Contains("m_lowStart = 1 + LowStartPercent") && sw.Contains("m_lowEnd = 1 + LowEndPercent"), "RB-49 StartCalc derives m_lowStart / m_lowEnd from the unchanged inputs");
		Check(!Regex.IsMatch(sw, @"Lowest\(LowLookback\)\s*\*\s*Low(Start|End)Percent"), "RB-49 the entry prices use the derived fields, not the inputs");
		// RB-50: seeded generators (D-3), created once per run in StartCalc
		Check(sw.Contains("[Input] public int RandomSeed") && sw.Contains("DEFAULT_RANDOM_SEED = 1") && sw.Contains("RandomSeed = DEFAULT_RANDOM_SEED"), "RB-50 _SineWave RandomSeed input, default 1");
		Check(!Regex.IsMatch(sw, @"new Random\(\s*\)") && Body(sw, "protected override void StartCalc()").Contains("m_random = new Random(RandomSeed)"), "RB-50 _SineWave: no unseeded Random; created once in StartCalc");
		string es = Src("_ExitStatic.Strategy.CS");
		Check(es.Contains("[Input] public int RandomSeed") && es.Contains("DEFAULT_RANDOM_SEED = 1") && es.Contains("RandomSeed = DEFAULT_RANDOM_SEED"), "RB-50 _ExitStatic RandomSeed input, default 1");
		Check(!Regex.IsMatch(es, @"new Random\(\s*\)") && Body(es, "protected override void StartCalc()").Contains("RandomGenerator = new Random(RandomSeed)") && !Body(es, "protected override void Create()").Contains("new Random"), "RB-50 _ExitStatic: no unseeded Random; created once in StartCalc");
		{
			var a = SineW.entryPrices(10.0, 9.0, new Random(1)); var b = SineW.entryPrices(10.0, 9.0, new Random(1)); var c = SineW.entryPrices(10.0, 9.0, new Random(2));
			Check(a.Count > 5 && a.SequenceEqual(b), "RB-50 same seed gives the same entry-price ladder");
			Check(!a.SequenceEqual(c), "RB-50 another seed gives another ladder");
			Check(a[0] == 10.0 && a.All(x => x > 9.0) && a.Zip(a.Skip(1), (x, y) => x - y).All(d => d >= 0.0199 && d <= 0.0901), "RB-50 ladder runs down from the start in 0.02-0.09 steps and stays above the end");
			var narrow = SineW.entryPrices(10.0, 9.95, new Random(1));
			Check(narrow.Count == 3 && Near(narrow[1], 9.98) && Near(narrow[2], 9.96), "RB-50 a spread of 0.1 or less uses the constant 0.02 step (the generator is not consulted)");
			var r1 = new Random(1); var r2 = new Random(1);
			Check(Enumerable.Range(0, 20).All(i => ExitSt.randomExitBars(r1, 10) == ExitSt.randomExitBars(r2, 10)), "RB-50 _ExitStatic: the same seed gives the same RandomExit bar counts");
			Check(ExitSt.randomExitBars(new Random(1), 0) == 0 && Enumerable.Range(0, 50).All(i => { int n = ExitSt.randomExitBars(new Random(i), 10); return n >= 0 && n <= 10; }), "RB-50 _ExitStatic: bars stay within 0..MaxRandomBars");
		}
		// RB-51: the header no longer claims a daily timeframe is monitored
		Check(!File.ReadAllText(Path.Combine(s_root, "_SineWave.Strategy.CS")).Contains("daily timeframe is monitored"), "RB-51 _SineWave header: no daily-timeframe claim");

		// RB-52: FixedRatioSizing starts from the net profit, not the position size (_EhlersFilter in batch 3; _EconomicCalendar leftover)
		foreach (string f52 in new[] { "_EhlersFilter.Strategy.CS", "_EconomicCalendar.Strategy.CS" })
		{
			string eh = Src(f52);
			Check(eh.Contains("[Input] public int MMStartNetProfit") && eh.Contains("fixedRatioSizing.StartNetProfit = MMStartNetProfit;") && !eh.Contains("StartNetProfit = MMStartPosSize"), "RB-52 " + f52 + " StartNetProfit = MMStartNetProfit (both int; the input type matches the field)");
		}

		// RB-53 (D-1): _PriceActionPullback follows the documented rules, with the outside-bar filter
		string pa = Src("_PriceActionPullback.Strategy.CS");
		Check(pa.Contains("openLongTrade = (m_FastMA.Value > m_SlowMA.Value) && pivotBar.state.lowerLow && !pivotBar.state.outside;"), "RB-53 long: fast > slow, lower-low, not an outside bar");
		Check(pa.Contains("openShortTrade = (m_FastMA.Value < m_SlowMA.Value) && pivotBar.state.higherHigh && !pivotBar.state.outside;"), "RB-53 short: fast < slow, higher-high, not an outside bar");
		Check(!pa.Contains("m_FastMA.Value < m_SlowMA.Value) && pivotBar.state.higherHigh;") && !pa.Contains("pivotBar.state.lowerLow;"), "RB-53 the inverted expressions are gone");
		// RB-54: the four order names differ
		{
			var names = Regex.Matches(pa, "new SOrderParameters\\([^\"]*\"(PAPB[A-Z]+)\"").Cast<Match>().Select(m => m.Groups[1].Value).ToList();
			Check(names.Count == 6 && names.Distinct().Count() == 6, "RB-54 _PriceActionPullback has six distinct order names (" + string.Join(",", names) + ")");
		}
		// RB-55: a window of 1440 minutes or more is always open, in all three studies; shorter windows behave as before
		{
			var fns = new[] { new WindowFn(KamaWin.windowBounds), new WindowFn(EhlersWin.windowBounds), new WindowFn(PapbWin.windowBounds) };
			for (int i = 0; i < fns.Length; i++)
			{
				TimeSpan s, e;
				foreach (int[] w in new[] { new[] { 0, 1440 }, new[] { 0, 1500 }, new[] { 930, 1440 } })
				{
					fns[i](w[0], w[1], out s, out e);
					Check(AlwaysOpen(s, e), "RB-55 window #" + i + " " + w[0] + "+" + w[1] + " is always open");
				}
				fns[i](930, 390, out s, out e);   // 09:30 + 6.5 h = 16:00, same day
				Check(s == new TimeSpan(9, 30, 0) && e == new TimeSpan(16, 0, 0), "RB-55 window #" + i + " 0930+390 = 09:30-16:00 (unchanged)");
				fns[i](2200, 480, out s, out e);  // 22:00 + 8 h = 06:00 next day: the day part is dropped, start > end (wraps)
				Check(s == new TimeSpan(22, 0, 0) && e == new TimeSpan(6, 0, 0) && s > e, "RB-55 window #" + i + " 2200+480 wraps past midnight (unchanged)");
				fns[i](0, 1439, out s, out e);
				Check(s == TimeSpan.Zero && e == new TimeSpan(23, 59, 0), "RB-55 window #" + i + " 0000+1439 = 00:00-23:59 (unchanged)");
			}
			foreach (string f in new[] { "_KAMA.Strategy.CS", "_EhlersFilter.Strategy.CS", "_PriceActionPullback.Strategy.CS" })
				Check(Src(f).Contains("windowBounds("), "RB-55 " + f + " computes its window with windowBounds");
		}
		Check(Src("_PriceActionPullback.Strategy.CS").Contains("DEFAULT_WINDOW_LENGTH = 1440") && Src("_PriceActionPullback.Strategy.CS").Contains("WindowLength = DEFAULT_WINDOW_LENGTH"), "PAPB WindowLength defaults to 1440 (all-day window)");
		// RB-56: MarketThisBar fills at the signal bar's close (header note only)
		foreach (string f in new[] { "_KAMA.Strategy.CS", "_EhlersFilter.Strategy.CS", "_PriceActionPullback.Strategy.CS", "_PriceActionPivots.Strategy.CS" })
			Check(File.ReadAllText(Path.Combine(s_root, f)).Contains("MarketThisBar (RB-56)"), "RB-56 " + f + " header notes the optimistic fill");

		// RB-57: the breakeven stop is re-sent on every calculation while in the position
		string tl = Src("_TrendLine.Strategy.CS");
		string beBody = Body(tl, "internal class ExitBreakeven") ?? "";
		string beCalc = Body(beBody, "public override void CalcBar()") ?? "";
		Check(beCalc.Length > 100 && !beCalc.Contains("CalcReason"), "RB-57 ExitBreakeven.CalcBar has no CalcReason gate");
		Check(beCalc.Contains("m_orderLxStp.Send(") && beCalc.Contains("m_orderSxStp.Send("), "RB-57 ExitBreakeven.CalcBar still sends both stop orders");
		Check(TlBe.missingTrendLineMessage("EntryLine", "el2", 9999) == "EntryLine id(el2): trendline with id 9999 not found" && TlBe.missingTrendLineMessage("ExitLine", "sl1", 4) == "ExitLine id(sl1): trendline with id 4 not found",
			"#176 missing-line exception names the instruction and the LineId");
		try { TlBe.throwIfLineMissing(true, "EntryLine", "el1", 1); Check(true, "#176 a present line does not throw"); }
		catch (Exception ex) { Check(false, "#176 a present line must not throw: " + ex.Message); }
		try
		{
			TlBe.throwIfLineMissing(false, "EntryLine", "el2", 9999);
			Check(false, "#176 a missing line at start must throw");
		}
		catch (ArgumentException ex)
		{
			Check(ex.Message == "EntryLine id(el2): trendline with id 9999 not found", "#176 missing line at start throws a clear message (" + ex.Message + ")");
		}
		try { TlBe.throwIfLineMissing(true, "EntryLine", "el1", 1); }
		catch (Exception ex) { Check(false, "#176 mid-run setup must not throw: " + ex.Message); }
		try
		{
			TlBe.throwIfLineMissing(false, "EntryLine", "el1", 1);
			Check(false, "#176 a line deleted mid-run must throw");
		}
		catch (ArgumentException ex)
		{
			Check(ex.Message == "EntryLine id(el1): trendline with id 1 not found", "#176 a line deleted mid-run throws a clear message (" + ex.Message + ")");
		}
		string tlSrc = Src("_TrendLine.Strategy.CS");
		Check(tlSrc.Contains("requireTrendLine(LineId)") && tlSrc.Contains("requireTrendLine(LimitOrderLineId)") && tlSrc.Contains("missingTrendLineMessage(InstructionTypeName, Id,") && !tlSrc.Contains("getTrendLine(LineId)") && !tlSrc.Contains("getTrendLine(LimitOrderLineId)"),
			"#176 EntryLine/ExitLine StartCalc require the LineId trendline (clear exception, not a silent skip)");
		Check(tlSrc.Contains("requireLinePrice(") && !tlSrc.Contains("tryLinePrice(") && !tlSrc.Contains("warnMissingTrendLine(") && !tlSrc.Contains("m_inert") && !tlSrc.Contains("instruction.Inert"),
			"#176 CalcBar uses requireLinePrice; the inert/warn-and-continue path is gone");
		string reqPrice = Body(tlSrc, "protected double requireLinePrice(") ?? "";
		Check(reqPrice.Contains("getTrendLine(lineId)") && reqPrice.Contains("throw new ArgumentException(missingTrendLineMessage(") && reqPrice.Contains("catch (NullReferenceException)"),
			"#176 requireLinePrice re-resolves a LineId > 0 each bar and throws if the line was deleted mid-run");
		string elValid = Body(Body(tlSrc, "internal class EntryLine") ?? "", "public override Tuple<bool, string> IsValid()") ?? "";
		string xlValid = Body(Body(tlSrc, "internal class ExitLine") ?? "", "public override Tuple<bool, string> IsValid()") ?? "";
		Check(elValid.Contains("missingTrendLineMessage(InstructionTypeName, Id, LineId)") && xlValid.Contains("missingTrendLineMessage(InstructionTypeName, Id, LineId)"),
			"#176 EntryLine/ExitLine IsValid still fails StartCalc validation when the trendline is missing");
		Check((Body(tlSrc, "protected override void CalcBar()") ?? "").Contains("foreach (var instruction in Instructions) instruction.CalcBar();"),
			"#176 valid instructions still run CalcBar as before");

		// RB-58: the percent trigger is in currency (point value applied)
		Check(Near(TlBe.breakEvenTrigger(2, 5000, 0.01, 0, 50), 2 * 5000 * 0.01 * 50), "RB-58 futures: qty x price x percent x BigPointValue");
		Check(Near(TlBe.breakEvenTrigger(100, 20, 0.05, 0, 1), 100.0), "RB-58 stocks (BigPointValue 1): unchanged");
		Check(Near(TlBe.breakEvenTrigger(3, 5000, 0, 250, 50), 750) && Near(TlBe.breakEvenTrigger(3, 5000, 0, 250, 1), 750), "RB-58 ProfitAmount is dollars per contract: qty × 250 = 750, BigPointValue is not applied");
		Check(Near(TlBe.breakEvenTrigger(3, 5000, 0.01, 250, 50), 3 * 5000 * 0.01 * 50), "RB-58 the percent wins when both are set");
		Check(beCalc.Contains("breakEvenTrigger(") && beCalc.Contains("BigPointValue"), "RB-58 CalcBar passes the point value");
		Check(File.ReadAllText(Path.Combine(s_root, "_TrendLine.Strategy.CS")).Contains("ProfitAmount is dollars per contract") && File.ReadAllText(Path.Combine(s_root, "_TrendLine.Strategy.CS")).Contains("profit in dollars per contract"), "RB-58 header and helper say ProfitAmount is dollars per contract");

		// RB-59: futures warning in the headers
		foreach (string f in new[] { "_StopsAndTargets.Strategy.CS", "_BuyAndHold.Strategy.CS" })
			Check(File.ReadAllText(Path.Combine(s_root, f)).Contains("STOCKS ONLY (RB-59)"), "RB-59 " + f + " header says stocks only");

		// RB-60: _TradeManagerTest inputs
		string tm = Src("_TradeManagerTest.Strategy.CS");
		Check(tm.Contains("[Input] public string OrderSymbol") && tm.Contains("[Input] public int DaysBack") && tm.Contains("[Input] public string EndDate"), "RB-60 symbol, days back and end date are inputs");
		Check(tm.Contains("DEFAULT_SYMBOL = \"SXC\"") && tm.Contains("DEFAULT_DAYS_BACK = 21") && tm.Contains("EndDate = \"\""), "RB-60 defaults reproduce the old hardcoded values (SXC, 21 days, now)");
		Check(!tm.Contains("CurrentValue = \"SXC\"") && !tm.Contains("AddDays(-21)") && tm.Contains("SymbolFltr.CurrentValue = OrderSymbol"), "RB-60 no hardcoded symbol or window in StartCalc");

		// RB-61 (D-12): the five empty strategy files and exactly their five csproj entries are gone
		string[] empties = { "_OpeningRangeBarSignal", "_ParabolicShortSE", "_ParabolicShortSX", "_VCP", "_VCPScanner" };
		string csproj = File.ReadAllText(Path.Combine(s_root, "PLStudies.csproj"));
		foreach (string n in empties)
		{
			Check(!File.Exists(Path.Combine(s_root, n + ".Strategy.CS")), "RB-61 " + n + ".Strategy.CS is deleted");
			Check(!csproj.Contains("Include=\"" + n + ".Strategy.CS\""), "RB-61 PLStudies.csproj no longer includes " + n + ".Strategy.CS");
		}
		Check(csproj.Contains("Include=\"_ParabolicShortSESX.Strategy.CS\"") && csproj.Contains("Include=\"_VCP.Function.CS\"") && csproj.Contains("Include=\"_VCP.Indicator.CS\""), "RB-61 the neighbouring entries are untouched");

		// RB-62 (D-13): the stale loaded slots are the inert placeholder (the _Test11 content, class and constructor renamed)
		string inert = File.ReadAllText(Path.Combine(s_root, "_Test11.Strategy.CS"));
		foreach (int n in new[] { 2, 3, 4, 5, 7, 8, 9, 10 })
			Check(File.ReadAllText(Path.Combine(s_root, "_Test" + n + ".Strategy.CS")) == Regex.Replace(inert, @"_Test11\b", "_Test" + n), "RB-62 _Test" + n + " is the inert placeholder");
		string proto = File.ReadAllText(Path.Combine(s_root, "specs", "sandbox-test-protocol.md"));
		foreach (int n in new[] { 2, 3, 4, 5, 7, 8, 9, 10 })
			Check(Regex.IsMatch(proto, @"\| `_Test" + n + @"` \| \| \| \| \| \| \| inert \(RB-62"), "RB-62 the slot register lists _Test" + n + " as inert");
		Check(!proto.Contains("loaded (pre-standardization), not run"), "RB-62 no register row still says loaded (pre-standardization)");

		// Log fixes from the #170 native check
		// (a) the run skip summary prints once: StopCalc flushes only when RUN-END was not reached
		string csSrcB3 = Src("_CustomSignal.Strategy.CS");
		Check(Body(csSrcB3, "protected override void StopCalc()").Contains("if (!m_runEndLogged && traceStampReady()) flushSkipLog();"), "#170-a StopCalc flushes the skip log only when RUN-END was not logged and a stamped bar exists (#176)");
		// (b) the VP hook lines wait for the first CalcBar
		string vp = Src("_VolumeProfileBase.Strategy.CS");
		string hook = Body(vp, "private void hookStreams()") ?? "";
		Check(hook.Contains("hookLog(") && !hook.Contains("trace("), "#170-b hookStreams writes only through hookLog (held until the first bar)");
		string vpDiag = Body(vp, "private void vpConnectionDiagnostics()") ?? "";
		int iStamp = vpDiag.IndexOf("if (!traceStampReady()) return");
		int iFlush = vpDiag.IndexOf("if (!m_hookBarSeen) flushHookLines();");
		int iRetry = vpDiag.IndexOf("if (!m_hookRetried)");
		Check(iStamp >= 0 && iFlush > iStamp && iRetry > iFlush, "#170-b/#176 the first stamped CalcBar flushes the held hook lines before the retry");
		Check((Body(vp, "private void flushHookLines()") ?? "").Contains("if (!traceStampReady()) return") && (Body(vp, "private void flushHookLines()") ?? "").Contains("m_hookBarSeen = true"), "#176 flushHookLines does not emit until a stamped bar exists");
		Check((Body(vp, "protected override void StopCalc()") ?? "").Contains("flushHookLines()") && (Body(vp, "private void emitVpRunSummary(") ?? "").Contains("if (!traceStampReady()) return"), "#176 StopCalc still calls flushHookLines/emitVpRunSummary, which stay silent without a stamp");
		Check((Body(vp, "private void vpConnectionDiagnostics()") ?? "").Contains("if (!traceStampReady()) return"), "#176 VP diagnostics wait for a stamped bar before hook retry or run summary");
		Check(Body(vp, "protected override void StartCalc()").Contains("m_hookBarSeen = false; m_hookLines.Clear();"), "#170-b StartCalc resets the held lines");

		// VP retry follow-up (#210 native check): the one-shot first-calc-bar retry also re-reads a Data1 stream that is connected but has 0 items
		{
			string d = Body(vp, "private void vpConnectionDiagnostics()") ?? "";
			Check(d.Contains("if (!connected || items == 0)") && d.Contains("int items = connected ? profileStreamItemCount(1) : 0;"),
				"VP retry re-reads Data1 when it is disconnected or connected with 0 items");
			Check(d.Split(new[] { "m_hookRetried = true;" }, StringSplitOptions.None).Length == 2 && d.IndexOf("m_hookRetried = true;") < d.IndexOf("if (!connected || items == 0)"),
				"VP retry stays one-shot (m_hookRetried set before the retry condition)");
			Check(d.Contains("unhookStreams();") && d.Contains("hookStreams();") && d.Contains(@"connected ? ""connected-but-empty"" : ""disconnected"""),
				"VP retry unhooks/rehooks and names the reason (disconnected vs connected-but-empty)");
			Check(d.Contains("trace(connectedAfter && itemsAfter > 0 ? ETraceLevel.Info : ETraceLevel.Warning,") && d.Contains("items({itemsAfter})"),
				"VP retry outcome line logs the item count after retry: Info when connected with items, Warning otherwise");
			string c = Body(vp, "private int profileStreamItemCount(int datastream)") ?? "";
			Check(c.Contains("sp.pack.Items.Count") && !c.Contains("Enum.Parse") && !c.Contains("GetType"),
				"VP retry counts items with the typed pack.Items.Count");
		}

		// #176 / #170-b recheck: stub or design-time instances must not emit VP hook, run summary, or StartCalc-deferred Info at 0001-01-01
		Check(!Cs.isTraceStampTime(DateTime.MinValue) && !Cs.isTraceStampTime(default(DateTime)) && !Cs.isTraceStampTime(new DateTime(1, 1, 1)) && Cs.isTraceStampTime(new DateTime(2024, 11, 3)),
			"#176 default / year-1 times are not a chart stamp; 2024-11-03 is");
		Check(!Cs.isTraceStampReady(DateTime.MinValue, "@ES") && !Cs.isTraceStampReady(new DateTime(2024, 11, 3), "") && !Cs.isTraceStampReady(new DateTime(2024, 11, 3), null) && Cs.isTraceStampReady(new DateTime(2024, 11, 3), "@ES"),
			"#176 stamp is ready only with a real time and a non-empty symbol");
		Check(!Cs.isTraceStampReadyForWrite(false, new DateTime(2024, 11, 3), "@ES", DateTime.MinValue, null) && Cs.isTraceStampReadyForWrite(true, new DateTime(2024, 11, 3), "@ES", new DateTime(2024, 11, 3), "@ES"),
			"#176 StartCalc is not stamp-ready even when Bars.Time[0] and Name are set; first CalcBar after noteCalcThread is");
		Check((Body(csSrcB3, "protected bool traceStampReady()") ?? "").Contains("isTraceStampReadyForWrite(") && (Body(csSrcB3, "protected override void StopCalc()") ?? "").Contains("if (traceStampReady()) flushFilterTally()"),
			"#176 CustomSignal.traceStampReady uses isTraceStampReadyForWrite and backs the StopCalc skip/filter flushes");
		Check((Body(csSrcB3, "protected void gxResolveFlatBy(") ?? "").Contains("if (traceStampReady()) trace(ETraceLevel.Error, \"EXIT Error: GX flat-by has no regular session")
			&& (Body(csSrcB3, "protected void gxAttachFlatCalendar(") ?? "").Contains("if (traceStampReady() && traceOn(ETraceLevel.Info))"),
			"#176 GX FLATBY no-regular-session Error and calendar Info require a stamped bar");
		string autoHook = Body(Src("_BreakoutAutoBase.Strategy.CS"), "void onCalcBarReady()") ?? "";
		Check(autoHook.Contains("if (!traceStampReady()) return") && autoHook.Contains("m_marketFilterLogPending"),
			"#176 market-filter Info stays pending until a stamped bar exists");
		// (c) lookbacks that cannot be read are their own filter key, not momentum
		Check(AutoLx.momentumRejectKey(0).StartsWith("momentum: no 21/63/126-day low is 1.3x below yesterday's close"), "#170-c all lookbacks readable: a reject is momentum");
		Check(AutoLx.momentumRejectKey(6) == "lookbacksUnreadable: 63,126-day (history/MaxBarsBack)" && AutoLx.momentumRejectKey(4) == "lookbacksUnreadable: 126-day (history/MaxBarsBack)", "#170-c unreadable 63/126-day lookbacks are tallied as lookbacksUnreadable");
		Check(!AutoLx.momentumRejectKey(6).StartsWith("momentum"), "#170-c the key no longer starts with momentum");

		// ================= Batch 4 leftovers / log fixes =================
		// recentLow / recentHigh MaxBarsBack Warning is once per run (was once per bar once the lookback hit the wall)
		{
			string cs4 = Src("_CustomSignal.Strategy.CS");
			Check(cs4.Contains("protected bool warnMbbOnce(string tag)") && (Body(cs4, "protected override void StartCalc()") ?? "").Contains("m_mbbWarnedTags.Clear()"), "recentLow spam: warnMbbOnce is cleared in StartCalc");
			string low = Body(cs4, "protected Tuple<DateTime, double> recentLow(") ?? "";
			string high = Body(cs4, "protected Tuple<DateTime, double> recentHigh(") ?? "";
			Check(low.Contains("warnMbbOnce(\"recentLow\")") && high.Contains("warnMbbOnce(\"recentHigh\")"), "recentLow spam: CustomSignal recentLow/recentHigh warn once per run");
			string tl4 = Src("_TrendLine.Strategy.CS");
			Check(tl4.Contains("m_studyControl.warnMbbOnce(\"recentLow\")") && tl4.Contains("m_studyControl.warnMbbOnce(\"recentHigh\")"), "recentLow spam: _TrendLine copies use the same once-per-run gate");
		}
		// Portfolio skip logs: the super smoothers' bespoke equity skip fields went with their bespoke sizing (pr191-sizing-followup §4.2);
		// the #159 sizer's SIZE / SKIP lines name the binding cap and pm.book.
		foreach (string fEq in new[] { "_AdaptiveSuperSmootherLE.Strategy.CS", "_SuperSmoother.Strategy.CS", "_AdaptiveSuperSmootherCross.Strategy.CS" })
			Check(!Src(fEq).Contains("skipEquityFields(") && !Src(fEq).Contains("portfolioScaledEquity(") && !Src(fEq).Contains("equityAvailable()"), "equity skip log " + fEq + ": no bespoke equity skip fields, no equityAvailable()");
		Check(Src("_CustomSignal.Strategy.CS").Contains("protected double equityBase()"), "equityBase is on _CustomSignal and is not used for sizing");

		// #159 shared sizer: only the pr191-sizing-followup root hosts call it (T-SR2 migrates the sandbox hosts by batch; SandboxCompile pins the batch list)
		{
			// D-10 (specs/d10-orderflow-strategies-spec.md §2.6, §8): the seven D-10 root studies size through the shared sizer by design
			var d10Sized = new[] { "_AbsorptionRevFuturesLELX.Strategy.CS", "_AbsorptionRevFuturesSESX.Strategy.CS", "_StackedImblContLELX.Strategy.CS", "_StackedImblContSESX.Strategy.CS",
				"_POCPullbackLELX.Strategy.CS", "_POCPullbackSESX.Strategy.CS", "_DeltaDivRevFuturesSESX.Strategy.CS" };
			var callers = Directory.GetFiles(s_root, "*.CS").Select(Path.GetFileName)
				.Where(f => f != "_CustomSignal.Strategy.CS" && !d10Sized.Contains(f) && (Src(f).Contains("proposeSize(") || Src(f).Contains("sizerNeeds("))).OrderBy(f => f, StringComparer.Ordinal).ToList();
			var moved = new[] { "_AdaptiveSuperSmootherCross", "_AdaptiveSuperSmootherLE", "_AdaptiveSuperSmootherSE", "_BreakoutBase", "_DeltaDivRevFuturesLELX", "_DeltaDivRevFuturesLELX2",
				"_EpisodicPivotHighVolumeLE", "_EpisodicPivotHighVolumeLELX", "_EpisodicPivotLE", "_EpisodicPivotLELX", "_ParabolicShortSESX", "_SuperSmoother", "_SuperSmootherCross" }
				.Select(x => x + ".Strategy.CS").OrderBy(f => f, StringComparer.Ordinal).ToList();
			Check(callers.SequenceEqual(moved), "#159 outside the D-10 studies only the pr191-sizing-followup root hosts call proposeSize / sizerNeeds: " + string.Join(", ", callers));
			string szCs = Src("_CustomSignal.Strategy.CS");
			string start = Body(szCs, "private void startSizer()") ?? "";
			Check(start.StartsWith("{") && start.Contains("if (!m_sizerOn) return;") && start.IndexOf("if (!m_sizerOn) return;") < start.IndexOf("_PortSize.Validate("), "#159 startSizer is a no-op unless sizerNeeds was called");
			Check(start.Contains("InstrumentError.Fail(") && start.Contains("InstrumentReason.UnknownField(\"margin\")") && start.Contains("maintenanceMarginLongCents") && start.Contains("maintenanceMarginShortCents"), "#159 ThreeCap future with no margin row: Error, then unknown-field:margin");
			Check(start.Contains("r.Type != EResolution.Day") && start.Contains("IsExist(ds)") && start.Contains("ds == 1"), "#159 ADV series: missing / not daily / Data1 fail loudly (typed EResolution)");
			Check(start.Contains("ESizingMode.ThreeCap") && start.IndexOf("InstrumentError.Fail(") > start.IndexOf("if (s.mode == ESizingMode.ThreeCap)"), "#159 FixedContracts reads neither margin nor ADV");
			string fail = Body(szCs, "private void sizerFail(string detail)") ?? "";
			Check(fail.IndexOf("traceAlways(ETraceLevel.Error") >= 0 && fail.IndexOf("throw new ArgumentException") > fail.IndexOf("traceAlways(ETraceLevel.Error"), "#159 sizerFail: Error line, then throw");
			string szPs = Body(szCs, "protected int proposeSize(int side, double entry, double structuralStop, double widenedStop = double.NaN)") ?? "";
			Check(szPs.Contains("throw new InvalidOperationException") && szPs.Contains("logSkip(") && szPs.Contains("_PortSize.SkipReason(pr.bind)") && szPs.Contains("_PortSize.Line(") && szPs.Contains("portfolioArm(side, entry, structuralStop, pr.q, widenedStop, unit, m_sizerAllocPct)"),
				"#159 proposeSize: rate-limited skip naming the cap, SIZE line, arms MinOfProposed with unit cost and AllocationPct");
			string eq = Body(szCs, "private double sizerEquity(out string source)") ?? "";
			Check(eq.Contains("_PortKeys.Book") && eq.Contains("equityBase()"), "#159 equity: pm.book in Portfolio Trader, equityBase on a chart");
			Check(Src("_PortfolioRiskManager.Strategy.CS").Contains("CommonPortfolioData[_PortKeys.Book] = m_mm.Book;"), "#159 _PortfolioRiskManager publishes pm.book");
			Check((Body(szCs, "private void stepSizerAdv()") ?? "").Contains("HtfClosedIndex("), "#159 ADV reads closed daily bars only");
			string sc = Body(szCs, "protected override void StartCalc()") ?? "";
			Check(sc.IndexOf("startSizer();") > sc.IndexOf("buildProfiles();") && sc.IndexOf("buildProfiles();") > 0, "#159 startSizer runs after buildProfiles (margin row from the profile)");
			// Ettienne 2026-12-07 P5: AdvDataStream unset refuses to run, naming strategy and instrument
			Check(start.Contains("ds == _PortSize.AdvDataStreamDefault") && start.Contains("AdvDataStream is not set (0)") && start.IndexOf("ds == _PortSize.AdvDataStreamDefault") < start.IndexOf("IsExist(ds)")
				&& (Body(szCs, "private string sizerId()") ?? "").Contains("Name + \"@\" + Bars.Info.Name") && start.Split(new[] { "sizerFail(sizerId()" }, StringSplitOptions.None).Length - 1 >= 5 && !start.Contains("sizerFail(\""),
				"#159 P5: unset AdvDataStream throws at StartCalc; every sizer failure names strategy@instrument");
			Check(!szCs.Contains("last data stream") && !szCs.Contains("MaxDataStream; ds >= 1; ds--"), "#159 P5: no fallback to another series");
			// P10: spot FX / crypto accepted with a margin row, refused without
			Check(start.Contains("InstrumentConfig.MarginClass(cls)") && start.Contains("!m_sizerMarginBased && !m_sizerIsStock") && start.Contains("m_sizerMarginLongCents <= 0 || m_sizerMarginShortCents <= 0"), "#159 P10: margin classes need rows, others refused");
			Check(!start.Contains("isFuturesCategory"), "#159 P10: the class gate is the typed asset class, not futures only");
			Check(start.Contains("cls == EAssetClass.SpotFx, cls == EAssetClass.Crypto") && !start.Contains("has no default for"), "#159 P16: AllocationPct 0 on spot FX / crypto uses the 30 class default, no loud failure");
			// P2: the row for the trade direction
			Check(szPs.Contains("side > 0 ? m_sizerMarginLongCents : m_sizerMarginShortCents"), "#159 P2: proposeSize uses the long or short row by direction");
			// P6: one warning per run
			Check(eq.Contains("_PortSize.BookEquity(") && eq.Contains("if (!m_sizerBookWarned)") && eq.Contains("m_sizerBookWarned = true;") && eq.Contains("InitialCapital + Portfolio.NetProfit")
				&& szCs.Split(new[] { "m_sizerBookWarned = false;" }, StringSplitOptions.None).Length - 1 == 1 && start.Contains("m_sizerBookWarned = false;"), "#159 P6: single warning per run before pm.book exists, reset only at StartCalc");
			// P9 / P13: no fixed-mode risk check; stock sized on price regardless of side
			Check(!Src("_PortMM.Function.CS").Contains("FixedRisk") && !Src("_PortMM.Function.CS").Contains("FixedModeRiskSkipFraction"), "#159 P9: the FixedContracts risk check is gone");
			string szAll = start + fail + szPs + eq + (Body(szCs, "private void stepSizerAdv()") ?? "") + Src("_PortMM.Function.CS");
			Check(!szAll.Contains("Enum.Parse") && !szAll.Contains("Enum.GetName") && !szAll.Contains("Reflection"), "#159 sizer code: no enum parsing or reflection");
		}


		// ---- SS-OVF: numeric overflow / NaN in the super smoother studies and strategies (Ettienne 2026-12-08: "numeric overflow/underflow errors in the _AdaptiveSuperSmoother... and other super smoother strategies") ----
		{
			// 1. Adaptive SuperSmoother: flat closes made the efficiency ratio 0/0 = NaN, and the recursion then kept NaN on every later bar
			double legacyEr = 0.0 / (0.0 * 1.0 + 0.0);   // |Close[0]-Close[n-1]| / sum|dClose| with 10 flat closes
			Check(double.IsNaN(legacyEr), "SS-OVF legacy: a flat window gives 0/0 = NaN");
			Check(AdaptiveSS.efficiencyRatio(0, 0) == 0 && AdaptiveSS.efficiencyRatio(double.NaN, 5) == 0 && AdaptiveSS.efficiencyRatio(5, double.PositiveInfinity) == 0, "SS-OVF ER: flat / NaN / Infinity -> 0, not NaN");
			Check(Near(AdaptiveSS.efficiencyRatio(5, 10), 0.5) && AdaptiveSS.efficiencyRatio(12, 10) == 1 && AdaptiveSS.efficiencyRatio(-1, 10) == 0, "SS-OVF ER stays in [0, 1]");
			foreach (double er in new[] { double.NaN, -3.0, 0.0, 0.25, 1.0, 7.0 })
			{
				double p = AdaptiveSS.smoothingPeriod(er, 20, 50);
				Check(p >= 20 && p <= 50, "SS-OVF smoothing period inside [fast, slow] for ER " + er);
			}
			double a1, b1, c1, c2, c3;
			foreach (double bad in new[] { 0.0, -5.0, double.NaN, double.PositiveInfinity, double.NegativeInfinity })
				Check(!AdaptiveSS.coefficients(bad, out a1, out b1, out c1, out c2, out c3) && a1 == 0 && c1 == 0 && c3 == 0, "SS-OVF coefficients refuse period " + bad);
			// legacy: a period of 0 gives exp(-Infinity)... and a NaN period gives NaN coefficients with no guard
			Check(double.IsNaN(Math.Exp(-1.414213562373095 * Math.PI / double.NaN)), "SS-OVF legacy: NaN period -> NaN coefficients");
			// the recursion over a long MNQ-like history with flat stretches stays finite and tracks the price (legacy: NaN from the first flat window on)
			{
				var rnd = new Random(7); const int n = 5000; var close = new double[n]; close[0] = 20000;
				for (int i = 1; i < n; i++) close[i] = (i / 300) % 2 == 1 ? close[i - 1] : Math.Round((close[i - 1] + (rnd.NextDouble() - 0.5) * 8) * 4) / 4;   // every other 300 bars flat (illiquid overnight)
				const int fast = 20, slow = 50, erp = 10;
				var f = new double[n]; var legacy = new double[n]; bool poisoned = false; int flatWindows = 0, coefBad = 0;
				for (int i = 0; i < n; i++)
				{
					if (i < slow || i <= erp || i < 4) { f[i] = close[i]; legacy[i] = close[i]; continue; }
					double path = 0; for (int k = 0; k < erp; k++) path += Math.Abs(close[i - k] - close[i - k - 1]);
					double net = Math.Abs(close[i] - close[i - erp]);   //aligned window (legacy in this loop = only the 0/0 guard is missing)
					if (path == 0) flatWindows++;
					double er = AdaptiveSS.efficiencyRatio(net, path);
					if (!AdaptiveSS.coefficients(AdaptiveSS.smoothingPeriod(er, fast, slow), out a1, out b1, out c1, out c2, out c3)) coefBad++;
					f[i] = AdaptiveSS.filterStep(c1, c2, c3, close[i], close[i - 1], AdaptiveSS.seedIfInvalid(f[i - 1], close[i]), AdaptiveSS.seedIfInvalid(f[i - 2], close[i]));
					double lerEr = net / path;   // legacy
					double lp = lerEr * (slow - fast) + fast, la = Math.Exp(-1.414213562373095 * Math.PI / lp), lb = 2 * la * Math.Cos(1.414213562373095 * Math.PI / lp);
					legacy[i] = (1 - lb + la * la) * (close[i] + close[i - 1]) / 2 + lb * legacy[i - 1] - la * la * legacy[i - 2];
					if (double.IsNaN(legacy[i])) poisoned = true;
				}
				Check(coefBad == 0, "SS-OVF coefficients valid on every bar of the 5000-bar run");
				Check(flatWindows > 100, "SS-OVF test data has flat windows (" + flatWindows + ")");
				Check(poisoned && double.IsNaN(legacy[n - 1]), "SS-OVF legacy recursion is NaN for the rest of the run once a flat window occurs");
				Check(f.All(v => !double.IsNaN(v) && !double.IsInfinity(v)) && Math.Abs(f[n - 1] - close[n - 1]) < 100, "SS-OVF fixed recursion stays finite and tracks the close over 5000 bars");
			}
			// a poisoned previous value is reseeded instead of carried
			Check(AdaptiveSS.seedIfInvalid(double.NaN, 123.5) == 123.5 && AdaptiveSS.seedIfInvalid(double.PositiveInfinity, 9) == 9 && AdaptiveSS.seedIfInvalid(77.25, 9) == 77.25, "SS-OVF seedIfInvalid");
			// extreme periods stay finite (no Exp/Cos blow-up) over the whole valid range
			foreach (double per in new[] { 1.0, 1.5, 20.0, 50.0, 500.0, 1e6, 1e12 })
			{
				Check(AdaptiveSS.coefficients(per, out a1, out b1, out c1, out c2, out c3) && !double.IsNaN(c1 + c2 + c3) && !double.IsInfinity(c1 + c2 + c3) && Math.Abs(c3) <= 1, "SS-OVF coefficients finite for period " + per);
			}
			string fn = Src("_AdaptiveSuperSmoother.Function.CS");
			string fnCalc = Body(fn, "protected override double CalcBar()") ?? "";
			Check(fnCalc.Contains("Instrument.CurrentBar <= EfficiencyRatioPeriod") && fnCalc.Contains("efficiencyRatioWindow(i => Instrument.Close[i], EfficiencyRatioPeriod)") && fnCalc.Contains("seedIfInvalid(this[1]") && fnCalc.Contains("seedIfInvalid(this[2]") && fnCalc.Contains("coefficients(SmoothingPeriod")
				&& !fnCalc.Contains("Math.Exp(") && !fnCalc.Contains("EfficiencyRatio /="), "SS-OVF function CalcBar: warm-up reads Close[ERP] safely, guarded ratio, guarded coefficients, reseeded recursion");
			Check(fnCalc.Contains("throw new InvalidOperationException(\"AdaptiveSuperSmoother smoothing period("), "SS-OVF an unusable period throws a message naming the values (no silent NaN)");

			// 5. Window alignment (Ettienne 2026-12-08: "Yes, align both windows in #191"): path sums |ago(i)-ago(i+1)| for i in 0..ERP-1 and covers ago(0)..ago(ERP), so net = |ago(0)-ago(ERP)|
			{
				// newest first: ago[0] = 110, ago[1] = 108, ago[2] = 109, ago[3] = 104, ago[4] = 100
				double[] seq = { 110, 108, 109, 104, 100 };
				Func<int, double> ago = k => seq[k];
				// ERP 3: path = |110-108| + |108-109| + |109-104| = 2 + 1 + 5 = 8; net = |110-104| = 6 -> 0.75. Legacy net |110-109| = 1 -> 0.125
				Check(Near(AdaptiveSS.efficiencyRatioWindow(ago, 3), 6.0 / 8.0), "SS-OVF window: ERP 3 known sequence gives ER 6/8 = 0.75");
				double legacyNet = Math.Abs(seq[0] - seq[3 - 1]), legacyPathW = 8;
				Check(Near(legacyNet / legacyPathW, 0.125) && !Near(legacyNet / legacyPathW, 6.0 / 8.0), "SS-OVF window legacy: net over ERP-1 bars gave 1/8 = 0.125");
				// ERP 4: path = 8 + |104-100| = 12; net = |110-100| = 10 -> 5/6
				Check(Near(AdaptiveSS.efficiencyRatioWindow(ago, 4), 10.0 / 12.0), "SS-OVF window: ERP 4 known sequence gives ER 10/12");
				// monotone runs: net equals path, ER = 1 (legacy was short by the oldest step)
				double[] up = { 105, 104, 103, 102, 101, 100 }, down = { 100, 101, 102, 103, 104, 105 };
				foreach (int per in new[] { 1, 2, 3, 4, 5 })
				{
					Check(AdaptiveSS.efficiencyRatioWindow(k => up[k], per) == 1, "SS-OVF window: monotone up, ERP " + per + " -> ER 1");
					Check(AdaptiveSS.efficiencyRatioWindow(k => down[k], per) == 1, "SS-OVF window: monotone down, ERP " + per + " -> ER 1");
				}
				Check(AdaptiveSS.efficiencyRatioWindow(k => 100.0, 3) == 0, "SS-OVF window: flat window -> ER 0, not NaN");
				// a round trip: up then back to the start -> net 0
				double[] rt = { 100, 102, 104, 102, 100 };
				Check(AdaptiveSS.efficiencyRatioWindow(k => rt[k], 4) == 0, "SS-OVF window: round trip -> ER 0");
				Check(Throws<ArgumentException>(() => AdaptiveSS.efficiencyRatioWindow(null, 3)) && Throws<ArgumentException>(() => AdaptiveSS.efficiencyRatioWindow(k => 1.0, 0)), "SS-OVF window: bad arguments throw");
				string fnW = Src("_AdaptiveSuperSmoother.Function.CS");
				string fnWCalc = Body(fnW, "protected override double CalcBar()") ?? "";
				Check(fnWCalc.Contains("EfficiencyRatio = efficiencyRatioWindow(i => Instrument.Close[i], EfficiencyRatioPeriod);") && !fnWCalc.Contains("EfficiencyRatioPeriod - 1")
					&& fnWCalc.Contains("Instrument.CurrentBar <= EfficiencyRatioPeriod"), "SS-OVF window: CalcBar uses the aligned window helper and the warm-up stays CurrentBar > ERP");
			}
			// 2. _EfficiencyRatio: the path started at -1.0 price unit
			double legacyPath = -1.0 + 0.75, netMove = 0.5;   // MNQ: 3 ticks of path, 2 ticks net
			Check(netMove / legacyPath < 0, "SS-OVF legacy: the -1.0 start made the ratio negative on a small-range symbol");
			Check(Near(EffRatio.efficiencyRatio(0.5, 0.75), 0.5 / 0.75) && EffRatio.efficiencyRatio(0.5, 0) == 0 && EffRatio.efficiencyRatio(2, 1) == 1 && EffRatio.efficiencyRatio(double.NaN, 1) == 0, "SS-OVF _EfficiencyRatio in [0, 1], 0 on no path");
			string er0 = Src("_EfficiencyRatio.Function.CS");
			Check(!er0.Contains("totalPriceMove = -1.0") && er0.Contains("_AdaptiveSuperSmoother.efficiencyRatioWindow(i => Instrument.Close[i], Length)"), "SS-OVF _EfficiencyRatio path starts at 0 (ER-ALIGN: the tuple path is gone, the shared window helper is used)");

			// 3. shared sizing: (int) of a quotient is a checked cast in MultiCharts
			string prob;
			Check(Throws<OverflowException>(() => { checked { int x = (int)Math.Truncate(1000.0 / 1e-9); } }), "SS-OVF legacy: (int) of cash / tiny price throws OverflowException");
			Check(Throws<OverflowException>(() => { checked { int x = (int)Math.Truncate(double.NaN); } }), "SS-OVF legacy: (int) of NaN throws OverflowException");
			Check(Cs.unitsFromCash(1000.0, 1e-9, out prob) == 0 && prob != null && prob.Contains("beyond the int range"), "SS-OVF unitsFromCash: huge quotient -> 0 + reason");
			Check(Cs.unitsFromCash(double.NaN, 5, out prob) == 0 && prob.Contains("not a finite number") && Cs.unitsFromCash(5, double.NaN, out prob) == 0 && Cs.unitsFromCash(5, double.PositiveInfinity, out prob) == 0, "SS-OVF unitsFromCash: NaN / Infinity -> 0");
			Check(Cs.unitsFromCash(1000.0, -3, out prob) == 0 && prob.Contains("price") && Cs.unitsFromCash(-1000.0, 3, out prob) == 0 && prob.Contains("cash") && Cs.unitsFromCash(1000, 0, out prob) == 0, "SS-OVF unitsFromCash: non-positive price or cash -> 0");
			Check(Cs.unitsFromCash(1000.0, 20000.0, out prob) == 0 && prob == null, "SS-OVF unitsFromCash: MNQ 1% of 100k at 20000 = 0 units, no error");
			Check(Cs.unitsFromCash(500000.0, 25.0, out prob) == 20000 && prob == null && Cs.unitsFromCash(2147483647.0, 1.0, out prob) == int.MaxValue && Cs.unitsFromCash(2147483648.0, 1.0, out prob) == 0, "SS-OVF unitsFromCash: exact int boundary, nothing capped below it");
			string csOvf = Src("_CustomSignal.Strategy.CS");
			Check(!csOvf.Contains("(int)Math.Truncate(positionCash") && csOvf.Split(new[] { "unitsFromCash(positionCash," }, StringSplitOptions.None).Length - 1 == 2, "SS-OVF both equityBasedPositionSize overloads use unitsFromCash");
			Check(Cs.atrWarm(14, 14) && !Cs.atrWarm(13, 14) && !Cs.atrWarm(1, 14) && !Cs.atrWarm(20, 0), "SS-OVF atrWarm: ATR(14) valid from bar 14");

			// 4. _SuperSmootherCross: the fast-slow delta stop sized HUGE positions, and a zero size was sent as an order
			Check(Math.Floor(100000 * 0.01 / (0.0001 * 2.0)) == 5000000, "SS-OVF legacy: MNQ stop = fast-slow delta 0.0001 sized 5,000,000 contracts");
			Check(Near(SsCross.minStopDistance(20000.0, 20000.0001, 20.0, 1.0), 20.0) && Near(SsCross.sizingStop(20000.0, SsCross.minStopDistance(20000.0, 20000.0001, 20.0, 1.0), +1), 19980.0), "SS-OVF min stop: the sizer's risk distance on MNQ is ATR 20, not the 0.0001 delta");
			Check(SsCross.minStopDistance(20000.0, 20000.0, double.NaN, 1.0) == 0 && SsCross.minStopDistance(20000.0, 20000.0, 0.0, 1.0) == 0 && SsCross.minStopDistance(20000.0, 20000.0, 20.0, -1.0) == 0, "SS-OVF min stop: ATR not ready / bad multiplier -> 0 (skip)");
			string sc2 = Src("_SuperSmootherCross.Strategy.CS");
			Check(!sc2.Contains("ssDelta") && sc2.Contains("sizeFromMinStop(m_fastSuperSmoother[0], +1)") && sc2.Contains("sizeFromMinStop(m_fastSuperSmoother[0], -1)") && sc2.Contains("[Input] public double MinStopAtrMult") && sc2.Contains("MinStopAtrMult = DEFAULT_MIN_STOP_ATR_MULT;") && sc2.Contains("m_minStopAtr.Length = MIN_STOP_ATR_LENGTH;"),
				"SS-OVF _SuperSmootherCross: RB-48 min stop replaces the fast-slow delta stop");
			// every entry in the super smoother strategies is skipped, not sent, when the size is 0
			foreach (string f in new[] { "_SuperSmootherCross", "_SuperSmoother", "_AdaptiveSuperSmootherLE", "_AdaptiveSuperSmootherSE", "_AdaptiveSuperSmootherCross" })
			{
				string s = Src(f + ".Strategy.CS");
				var sends = Regex.Matches(s, @"\bm_(le|se)\.Send\(size\)");
				Check(sends.Count >= 1, "SS-OVF " + f + " sends sized entries");
				foreach (Match m in sends)
					Check(s.Substring(Math.Max(0, m.Index - 200), Math.Min(200, m.Index)).Contains("if (size > 0)"), "SS-OVF " + f + " only sends a positive size (" + m.Value + " at " + m.Index + ")");
			}
			foreach (string f in new[] { "_SuperSmootherCross", "_SuperSmoother", "_AdaptiveSuperSmootherLE", "_AdaptiveSuperSmootherSE", "_AdaptiveSuperSmootherCross" })
			{
				string s = Body(Src(f + ".Strategy.CS"), "private int sizeFromMinStop(double ma, int side)") ?? "";
				Check(s.Contains("atrWarm(Bars.CurrentBar, MIN_STOP_ATR_LENGTH) ? minStopDistance(") && s.Contains("logSkip(\"min stop ATR not ready\""), "SS-OVF " + f + " waits for ATR(14) to be warm and logs the skip");
			}
		}

		// ---- pr191-sizing-followup rev 2.1 (Ettienne 2026-12-08 Q1-Q3): the remaining 17 signals default to the #159 ThreeCap sizer (T1-T11) ----
		{
			var ss = new[] { "_AdaptiveSuperSmootherLE", "_AdaptiveSuperSmootherSE", "_AdaptiveSuperSmootherCross", "_SuperSmootherCross", "_SuperSmoother" };
			var ep = new[] { "_EpisodicPivotLE", "_EpisodicPivotHighVolumeLE", "_EpisodicPivotLELX", "_EpisodicPivotHighVolumeLELX" };
			var oldSs = new[] { "RiskBasedPositionSizing", "MaxRiskEquityPerPosPercent" };
			var oldBo = new[] { "MaxEquityPercent", "MaxRiskBasedPercent", "MaxVolumePercent", "UseRoundLots" };
			var oldEp = new[] { "MaximumEquityPerPosPercent", "RiskBasedEntryPercent", "MaximumVolumeBasedPercent", "UseRoundLots" };
			// host file -> (AdvDataStream default, old sizing-only inputs it must no longer declare)
			var hosts = new List<Tuple<string, int, string[]>>();
			foreach (string f in ss) hosts.Add(Tuple.Create(f + ".Strategy.CS", 2, oldSs));
			hosts.Add(Tuple.Create("_BreakoutBase.Strategy.CS", 2, oldBo));
			foreach (string f in ep) hosts.Add(Tuple.Create(f + ".Strategy.CS", 2, oldEp));
			hosts.Add(Tuple.Create("_ParabolicShortSESX.Strategy.CS", 3, oldEp));
			hosts.Add(Tuple.Create("_DeltaDivRevFuturesLELX.Strategy.CS", 2, new[] { "RiskPercent", "MaximumEquityPerPosPercent" }));
			hosts.Add(Tuple.Create("_DeltaDivRevFuturesLELX2.Strategy.CS", 3, new[] { "MaximumEquityPerPosPercent", "RiskBasedEntryPercent" }));
			hosts.Add(Tuple.Create("sandbox/_A2_09_NoiseBandLong.Strategy.CS", 3, new string[0]));
			hosts.Add(Tuple.Create("sandbox/_A2_54_UpGapPullback.Strategy.CS", 2, new string[0]));
			var oldHelpers = new[] { "equityBasedPositionSize(", "riskBasedPositionSize(", "stopLossBasedPositionSize(", "volumeBasedPositionSize(", "capByNotional(", "pickSize(" };
			foreach (var h in hosts)
			{
				string f = h.Item1, s = Src(f), raw = File.ReadAllText(Path.Combine(s_root, f));
				Check(s.Contains("[Input] public ESizingMode SizingMode") && s.Contains("[Input] public double AllocationPct") && s.Contains("[Input] public double RiskPct") && s.Contains("[Input] public double MaxAdvPct") && s.Contains("[Input] public int FixedContracts") && s.Contains("[Input] public int AdvDataStream"), "T1 " + f + " declares the six #159 inputs");
				Check(s.Contains("SizingMode = ESizingMode.ThreeCap;") && s.Contains("AllocationPct = _PortSize.AllocationPctClassDefault;") && s.Contains("RiskPct = _PortSize.RiskPctDefault;") && s.Contains("MaxAdvPct = _PortSize.MaxAdvPctDefault;") && s.Contains("FixedContracts = _PortSize.FixedContractsDefault;"), "T1 " + f + " defaults to ThreeCap with the _PortSize defaults");
				string sc = Body(s, "void StartCalc()") ?? "";
				int needs = sc.IndexOf("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));", StringComparison.Ordinal), bsc = sc.IndexOf("base.StartCalc()", StringComparison.Ordinal);
				Check(needs >= 0 && bsc > needs, "T2 " + f + " calls sizerNeeds before base.StartCalc()");
				Check(s.Contains("proposeSize(") && oldHelpers.All(x => !s.Contains(x)), "T3 " + f + " sizes through proposeSize, not the old helpers");
				Check(s.Contains("DEFAULT_ADV_DATA_STREAM = " + h.Item2 + ";") && s.Contains("AdvDataStream = DEFAULT_ADV_DATA_STREAM;") && !s.Contains("AdvDataStream = _PortSize.AdvDataStreamDefault"), "T9 " + f + " AdvDataStream defaults to Data" + h.Item2);
				Check(raw.Contains("FixedContracts 2; AdvDataStream " + h.Item2) && raw.Contains("// Required chart data: a separate DAILY series (1-day bars) of the traded instrument at Data" + h.Item2 + "."), "T10 " + f + " header 17 names AdvDataStream " + h.Item2 + " and the Required chart data line");
				foreach (string old in h.Item3)
					Check(!Regex.IsMatch(s, @"\b" + old + @"\b"), "T11 " + f + " no longer declares or uses " + old);
			}
			foreach (string f in new[] { "_BreakoutLELX.Strategy.CS", "_BreakoutSESX.Strategy.CS", "_BreakoutAutoLELX.Strategy.CS" })
			{
				string s = Src(f);
				Check(!s.Contains("AdvDataStream =") && !s.Contains("sizerNeeds(") && oldHelpers.All(x => !s.Contains(x)) && oldBo.All(x => !Regex.IsMatch(s, @"\b" + x + @"\b")), "T9/T11 " + f + " inherits the _BreakoutBase sizer inputs (AdvDataStream 2) and has no old sizing");
				Check(Regex.IsMatch(Body(s, "void StartCalc()") ?? "", @"base\.StartCalc\(\)"), "T2 " + f + " reaches _BreakoutBase.StartCalc (sizerNeeds)");
			}
			Check(Src("_PortMM.Function.CS").Contains("public const int AdvDataStreamDefault = 0;"), "T9 _PortSize.AdvDataStreamDefault stays 0 (unset)");
			foreach (string f in ss)
			{
				string s = Src(f + ".Strategy.CS");
				Check(!s.Contains("RiskBasedPositionSizing") && s.Contains("minStopDistance(close, ma, atr, MinStopAtrMult)") && s.Contains("proposeSize(side, close, sizingStop(close, dist, side))"), "T4 " + f + " no RiskBasedPositionSizing; the RB-48 min stop is the sizing distance");
			}
			Func<string, string, string, bool> before = (s, a, z) => { int i = s.IndexOf(a, StringComparison.Ordinal), j = s.IndexOf("proposeSize(", StringComparison.Ordinal); return i >= 0 && j > i && s.Substring(i, j - i).Contains(z); };
			Check(before(Body(Src("_BreakoutBase.Strategy.CS"), "protected int positionSize()") ?? "", "if (AbsoluteSize > 0)", "return AbsoluteSize;"), "T5 _BreakoutBase AbsoluteSize > 0 returns AbsoluteSize before proposeSize (rev 2.3: after the wrong-side-stop check, T12)");
			Check(before(Body(Src("_ParabolicShortSESX.Strategy.CS"), "protected int entryPositionSize()") ?? "", "if (AbsoluteSize > 0)", "return AbsoluteSize;"), "T5 _ParabolicShortSESX AbsoluteSize > 0 returns AbsoluteSize before proposeSize");
			foreach (string f in new[] { "_EpisodicPivotLELX.Strategy.CS", "_EpisodicPivotHighVolumeLELX.Strategy.CS" })
				Check(before(Src(f), "int size = AbsoluteSize;", "if (size <= 0)"), "T5 " + f + " AbsoluteSize > 0 is used before proposeSize");
			Check(before(Src("_DeltaDivRevFuturesLELX2.Strategy.CS"), "if (AbsoluteSize > 0)", "size = AbsoluteSize"), "T5 _DeltaDivRevFuturesLELX2 AbsoluteSize > 0 is used before proposeSize");
			// T6 (source half; the PR diff shows the rest unchanged versus 98b4944): out-of-scope signals do not take the sizer
			foreach (string f in new[] { "_TrendLine", "_PriceActionPivots", "_PriceActionPullback", "_StructuralTargetPatterns", "_KAMA", "_EhlersFilter", "_EconomicCalendar", "_SineWave", "_BuyAndHold", "_PriceAction", "_ChartTrading_Advanced" })
				if (File.Exists(Path.Combine(s_root, f + ".Strategy.CS")))
					Check(!Src(f + ".Strategy.CS").Contains("proposeSize(") && !Src(f + ".Strategy.CS").Contains("sizerNeeds("), "T6 " + f + " is out of scope and unchanged (no #159 sizer)");
			// pr191-sizing-followup §4.7: the sandbox fixed-1 hosts send the sizer's q on UserSpecified orders (Default ignores Send(n))
			string a209 = Src("sandbox/_A2_09_NoiseBandLong.Strategy.CS"), a254 = Src("sandbox/_A2_54_UpGapPullback.Strategy.CS");
			Check(a209.Contains("Contracts.UserSpecified, \"A209LE\"") && a209.Contains("(entryOpen() ? m_le : null)?.Send(m_q);") && a209.Contains("m_q = proposeSize(1, Bars.Close[0], Bars.Close[0] - atr20);") && a209.Contains("logSkip(\"size 0 (no ATR20)\"") && Regex.IsMatch(a209, @"\n\s*NeedsDaily = true;"), "A2_09 sizes on 1 x the daily ATR20 and sends q (UserSpecified)");
			Check(a254.Contains("Contracts.UserSpecified, \"A254LE\"") && a254.Contains("Contracts.UserSpecified, \"A254SE\"") && a254.Contains("m_restQty = proposeSize(m_side, m_restPx, m_stop);") && !a254.Contains("m_restQty = 1"), "A2_54 sizes the resting entry on its protective stop (was 1) and sends q (UserSpecified)");
		}

		// ---- #199 Analyst rulings (spec rev 2.2, 2026-12-08): T12 breakout wrong-side stop, note 12 skip levels, note 4 Debug host traces ----
		{
			Check(Bb.stopOnWrongSide(true, 100, 100) && Bb.stopOnWrongSide(true, 100, 101) && !Bb.stopOnWrongSide(true, 100, 99), "T12 long: stop at or above the entry is on the wrong side; below it is fine");
			Check(Bb.stopOnWrongSide(false, 100, 100) && Bb.stopOnWrongSide(false, 100, 99) && !Bb.stopOnWrongSide(false, 100, 101), "T12 short: stop at or below the entry is on the wrong side; above it is fine");
			Check(!Bb.stopOnWrongSide(true, double.NaN, 100) && !Bb.stopOnWrongSide(false, 100, double.NaN), "T12 a NaN entry or stop is left to the sizer");
			Check(Bb.STOP_WRONG_SIDE_SKIP_REASON == "stop on wrong side of entry", "T12 skip reason text");
			string bbSize = Body(Src("_BreakoutBase.Strategy.CS"), "protected int positionSize()") ?? "";
			int guard = bbSize.IndexOf("if (stopOnWrongSide(m_longPosition, IntradayClose, m_projectedStopLossPrice))", StringComparison.Ordinal);
			int skip = bbSize.IndexOf("logSkip(STOP_WRONG_SIDE_SKIP_REASON, m_longPosition ? \"+1: stop >= entry\" : \"-1: stop <= entry\");", StringComparison.Ordinal);
			int prop = bbSize.IndexOf("proposeSize(", StringComparison.Ordinal), abs = bbSize.IndexOf("if (AbsoluteSize > 0)", StringComparison.Ordinal);
			Check(guard >= 0 && skip > guard && bbSize.IndexOf("return 0;", skip, StringComparison.Ordinal) > skip && abs > bbSize.IndexOf("return 0;", skip, StringComparison.Ordinal) && prop > abs,
				"T12 _BreakoutBase checks the wrong-side stop before AbsoluteSize and before proposeSize and returns 0 (sizer not called)");
			// rev 2.3 (owner decision 2026-12-13): the wrong-side check is on EVERY sizing path, including AbsoluteSize > 0, which returns 0 instead of AbsoluteSize
			string absBranch = abs >= 0 ? bbSize.Substring(abs, prop - abs) : "";
			Check(guard >= 0 && guard < abs && skip < abs && bbSize.IndexOf("return AbsoluteSize;", StringComparison.Ordinal) > abs && !absBranch.Contains("stopOnWrongSide(") && bbSize.IndexOf("return 0;", skip, StringComparison.Ordinal) < bbSize.IndexOf("return AbsoluteSize;", StringComparison.Ordinal),
				"T12 rev 2.3 AbsoluteSize > 0 with the stop on the wrong side returns 0 (the same Info logSkip), not AbsoluteSize; with the stop on the loss side it returns AbsoluteSize");
			Check(Regex.Matches(bbSize, "logSkip\\(").Count == 1 && Regex.Matches(bbSize, "stopOnWrongSide\\(").Count == 1, "T12 rev 2.3 one guard and one Info logSkip cover every sizing path (no per-path copy, so one reason and one detail text)");
			Check(!bbSize.Contains("logSkip(ETraceLevel.Error, STOP_WRONG_SIDE") && !bbSize.Contains("logSkip(ETraceLevel.Warning, STOP_WRONG_SIDE") && !bbSize.Contains("Math.Abs(IntradayClose - m_projectedStopLossPrice)"),
				"T12 the wrong-side skip is the Info logSkip, and sizing does not use the absolute distance");
			foreach (string f in new[] { "_EpisodicPivotLELX.Strategy.CS", "_EpisodicPivotHighVolumeLELX.Strategy.CS", "_DeltaDivRevFuturesLELX2.Strategy.CS" })
			{
				string s = Src(f);
				Check(s.Contains("logSkip(\"risk not positive\"") && !s.Contains("logSkip(ETraceLevel.Error, \"risk not positive\"") && !s.Contains("logSkip(ETraceLevel.Warning, \"risk not positive\""), "note 12 " + f + " logs 'risk not positive' at Info (logSkip default)");
			}
			string a209 = Src("sandbox/_A2_09_NoiseBandLong.Strategy.CS");
			Check(a209.Contains("logSkip(\"size 0 (no ATR20)\"") && !a209.Contains("logSkip(ETraceLevel.Error, \"size 0 (no ATR20)\"") && !a209.Contains("logSkip(ETraceLevel.Warning, \"size 0 (no ATR20)\""), "note 12 A2_09 logs 'size 0 (no ATR20)' at Info (logSkip default)");
			string csLvl = Src("_CustomSignal.Strategy.CS");
			Check(csLvl.Contains("protected void logSkip(string reason, string detail) { logSkip(ETraceLevel.Info, reason, detail); }"), "note 12 the default logSkip level is Info");
			foreach (string f in new[] { "_ParabolicShortSESX.Strategy.CS", "_DeltaDivRevFuturesLELX2.Strategy.CS" })
				Check(!Regex.IsMatch(Src(f), @"trace\(ETraceLevel\.(Error|Warning),[^\n]*size 0"), "note 4 " + f + ": host zero-size traces are Debug (the sizer's SKIP Info line records the skip)");
		}

		// -------- D-10 (specs/d10-orderflow-strategies-spec.md rev 1.5): D10-1 POC pair, headers, shared pure rules --------
		{
			// §2.3b prior-profile usability (null, incomplete, partial, roll after startBar via profileCrossesRoll)
			Check(Ppb.priorProfileProblem(true, false, false, false) == "null" && Ppb.priorProfileProblem(false, false, false, false) == "incomplete"
				&& Ppb.priorProfileProblem(false, true, true, false) == "partial" && Ppb.priorProfileProblem(false, true, false, true) == "roll"
				&& Ppb.priorProfileProblem(false, true, false, false) == null, "D10 2.3b priorProfileProblem: null / incomplete / partial / roll / usable");
			Check(Ppb.priorProfileProblem(true, true, true, true) == "null" && Ppb.priorProfileProblem(false, false, true, true) == "incomplete", "D10 2.3b the first failing check names the reason");
			// §2.6 floor widening, both sides (ES tick 0.25, floor 14 ticks = 3.5 points)
			Check(Near(Ppb.widenStop(true, 5000, 4999, 14, 0.25), 4996.5) && Near(Ppb.widenStop(true, 5000, 4990, 14, 0.25), 4990), "D10 2.6 long: min(structural, entry - floor)");
			Check(Near(Ppb.widenStop(false, 5000, 5001, 14, 0.25), 5003.5) && Near(Ppb.widenStop(false, 5000, 5010, 14, 0.25), 5010), "D10 2.6 short: max(structural, entry + floor)");
			Check(Near(Ppb.widenStop(true, 100, 99.75, 35, 0.25), 91.25) && Near(Ppb.widenStop(false, 100, 100.25, 20, 0.25), 105), "D10 2.6 MNQ 35 / MES 20 tick floors");
			Check(Ppb.stopOk(true, 10, 9, 0.25) && !Ppb.stopOk(true, 10, 10, 0.25) && Ppb.stopOk(false, 10, 11, 0.25) && !Ppb.stopOk(false, 10, 9, 0.25), "D10 2.9 stop wrong side test, both sides");
			// GX spec rev 1.4 §4.14.4 step 4 (Phase 3): StopOk needs at least 1 tick beyond the planned entry, with a tick-relative tolerance (1e-6 x tick), for any tick size
			Check(Ppb.stopOk(true, 5000, 4999.75, 0.25) && !Ppb.stopOk(true, 5000, 4999.8, 0.25) && Ppb.stopOk(false, 5000, 5000.25, 0.25) && !Ppb.stopOk(false, 5000, 5000.2, 0.25)
				&& Ppb.stopOk(true, 5000, 4999.75 + 1e-9, 0.25) && Ppb.stopOk(true, 0.00002138, 0.00002137, 1e-8) && !Ppb.stopOk(true, 0.00002138, 0.000021375, 1e-8)
				&& !Ppb.stopOk(true, 5000, double.NaN, 0.25) && !Ppb.stopOk(true, double.NaN, 4999, 0.25), "D10 2.9 / GX 4.14.4 StopOk: exactly 1 tick passes, less fails, tick-relative tolerance (ES, a 1e-8 crypto tick), NaN fails");
			Check(Ppb.riskCtText(true, 5000, 4996.5, 50) == "175.00" && Ppb.riskCtText(false, 5000, 5003.5, 5) == "17.50" && Ppb.riskCtText(true, 5000, 5000, 50) == "n/a: stop on or across the entry"
				&& Ppb.riskCtText(false, 5000, 4999.75, 50) == "n/a: stop on or across the entry" && Ppb.riskCtText(true, 5000, double.NaN, 50) == "n/a: no stop" && Ppb.riskCtText(true, double.NaN, 4999, 50) == "n/a: no entry price"
				&& Ppb.riskCtText(true, 5000, 4999, 0) == "n/a: no big point value", "D10 / skip-log rule: risk$/ct at the rounded stop, or n/a with the reason");
			Check(Ppb.skipDetail(true, 5000, 5000, "structural", 50, "StopBufferTicks=1") == "entry(5000) structural(5000) not 1 tick below the entry risk$/ct(n/a: stop on or across the entry) rule(StopBufferTicks=1)"
				&& Ppb.skipDetail(false, 5000, 4999.75, "widened", 50, "CostFloorTicks=0") == "entry(5000) widened(4999.75) not 1 tick above the entry risk$/ct(n/a: stop on or across the entry) rule(CostFloorTicks=0)",
				"D10 2.9 'stop wrong side' detail: entry, the failing rounded stop, risk$/ct(..) rule(..)");
			Check(Near(Ppb.riskPerContract(5000, 4996.5, 50), 175) && Near(Ppb.riskPerContract(5000, 5003.5, 5), 17.5), "D10 2.6 risk$/ct = |entry - widened| x bpv");
			// §2.9 detail suffix
			Check(Ppb.skipDetail("a(1)", double.NaN, "X=1") == "a(1) risk$/ct(NA) rule(X=1)" && Ppb.skipDetail("", 175, "R") == "risk$/ct(175.00) rule(R)", "D10 2.9 every detail ends with risk$/ct(<x|NA>) rule(<rule>)");
			Check(Ppb.sessionEntryAllowed(0, 1) && !Ppb.sessionEntryAllowed(1, 1) && Ppb.sessionEntryAllowed(9, 0) && Ppb.sessionEntryAllowed(1, 2) && !Ppb.sessionEntryAllowed(2, 2), "D10 2.8 MaxEntriesPerSession, 0 = unlimited");
			// §2.8 item 9 POC anchor: yyyymmdd of tradingDayKey(Bars.Time[0]) (= GlobexDate: an 18:00-23:59 ET bar belongs to the next date; the clock rule itself is
			// covered by tests/SessionClockTests). A 16:50 ET bar of 2024-03-12 has Globex date 03-12; the 18:00 ET bar and the next morning have 03-13.
			Check(Ppb.pocAnchor(new DateTime(2024, 3, 12)) == 20240312 && Ppb.pocAnchor(new DateTime(2024, 3, 13)) == 20240313 && Ppb.pocAnchor(new DateTime(2024, 12, 31)) == 20241231
				&& Ppb.pocAnchor(new DateTime(9999, 12, 31)) == 99991231, "D10 2.8 POC anchor = yyyymmdd of the Globex date (one anchor per Globex day, fits an int)");
			foreach (string f in new[] { "_POCPullbackLELX.Strategy.CS", "_POCPullbackSESX.Strategy.CS" })
			{
				string s9 = Src(f), calc9 = Body(s9, "override void CalcBar()") ?? "", dec9 = Body(s9, "private void decide()") ?? "";
				Check(calc9.Contains("DateTime day = tradingDayKey(Bars.Time[0]);") && calc9.Contains("m_resting.Filled = false; m_resting.SeenEntries = 0; m_resting.On = false;")
					&& dec9.Contains("pocAnchor(m_day)"), "D10 2.8 items 6 / 9 " + f + ": anchor from tradingDayKey(Bars.Time[0]); Filled / SeenEntries / On reset at the Globex day change");
			}
			// §5.3 structural stop (unrounded; GX spec rev 1.4 Phase 3: the host rounds it away from the entry with TickGrid, see the host source check below); §5.2 limit, touch, untouched, away; §5.3 band
			Check(Near(Ppb.pocStructuralStop(true, 5000, 0.15, 40), 4994) && Near(Ppb.pocStructuralStop(true, 5000, 0.15, 41), 4993.85)
				&& Near(Ppb.pocStructuralStop(false, 5000, 0.15, 41), 5006.15) && Near(Ppb.pocStructuralStop(false, 5000, 0.15, 40), 5006), "D10 5.3 POC stop = P -/+ StopAdrFrac x Atr20d (raw; TickGrid rounds it in the host)");
			Check(Near(Ppb.pocLimitPrice(true, 5000, 0, 0.25), 5000) && Near(Ppb.pocLimitPrice(true, 5000, 2, 0.25), 5000.5) && Near(Ppb.pocLimitPrice(false, 5000, 2, 0.25), 4999.5), "D10 5.2 limit at P, FrontRunTicks above (LE) / below (SE)");
			Check(Ppb.pocTouched(true, 5000, 5010, 5000) && !Ppb.pocTouched(true, 5000.25, 5010, 5000) && Ppb.pocTouched(false, 4990, 5000, 5000) && !Ppb.pocTouched(false, 4990, 4999.75, 5000), "D10 5.2 touch: LE Low <= P, SE High >= P");
			Check(Ppb.pocUntouchedToday(true, 5001, 5020, 5000) && !Ppb.pocUntouchedToday(true, 5000, 5020, 5000) && !Ppb.pocUntouchedToday(true, 0, 0, 5000)
				&& Ppb.pocUntouchedToday(false, 4980, 4999, 5000) && !Ppb.pocUntouchedToday(false, 4980, 5000, 5000) && !Ppb.pocUntouchedToday(false, 0, 0, 5000), "D10 5.2 first test not yet used: LE rthLow > P, SE rthHigh < P; an unset extreme is not untouched");
			Check(Ppb.pocAwayBuilt(true, 5000, 5006, 0.15, 40) && !Ppb.pocAwayBuilt(true, 5000, 5005.75, 0.15, 40) && Ppb.pocAwayBuilt(false, 5000, 4994, 0.15, 40) && !Ppb.pocAwayBuilt(false, 5000, 4994.25, 0.15, 40),
				"D10 5.2 away proxy: LE D >= P + 0.15 A, SE D <= P - 0.15 A (boundary inclusive)");
			Check(Ppb.pocBandOk(8, 0.20, 40) && !Ppb.pocBandOk(8.25, 0.20, 40) && Ppb.pocBandOk(-8, 0.20, 40), "D10 5.3 band: widened distance <= MaxStopAdrFrac x Atr20d");
			// ES with Atr20d 40: stop 6 points structural (24 ticks) > floor 14 -> no widening; MNQ quiet day: floor 35 ticks = 8.75 > 0.20 x 40 = 8 -> stop too wide
			Check(Near(Ppb.widenStop(true, 5000, Ppb.pocStructuralStop(true, 5000, 0.15, 40), 14, 0.25), 4994) && !Ppb.pocBandOk(5000 - Ppb.widenStop(true, 5000, 4994, 35, 0.25), 0.20, 40),
				"D10 5.3 floor widening then band: ES no widening; a 35-tick floor beyond 0.20 Atr20d skips (never shrunk)");
			Check(Ppb.pocRestEndKey(true, true) == "entry window (flat-by)" && Ppb.pocRestEndKey(false, true) == "first test used" && Ppb.pocRestEndKey(false, false) == null, "D10 2.8 item 7 resting POC limit end keys");
			Check(Ppb.pocInputProblem(0.15, 0.15, 0.20, 0, 1.0, 1) == null, "D10 5.5 the decided defaults are in range");
			Check(Ppb.pocInputProblem(0, 0.15, 0.20, 0, 1, 1) != null && Ppb.pocInputProblem(0.15, 0.25, 0.30, 0, 1, 1) != null && Ppb.pocInputProblem(0.15, 0.09, 0.20, 0, 1, 1) != null
				&& Ppb.pocInputProblem(0.15, 0.15, 0.14, 0, 1, 1) != null && Ppb.pocInputProblem(0.15, 0.15, 0.20, -1, 1, 1) != null && Ppb.pocInputProblem(0.15, 0.15, 0.20, 0, 0, 1) != null
				&& Ppb.pocInputProblem(0.15, 0.15, 0.20, 0, 1, 2) != null && Ppb.pocInputProblem(0.15, 0.15, 0.20, 0, 1, 0) == null && Ppb.pocInputProblem(0.15, 0.15, 0.20, 0, 1, 1) == null,
				"D10 5.5 out-of-range inputs are named (the host writes an Error and stops at StartCalc)");

			// §2.8 RestingEntry sequencing on the real RestingEntryState (the wrapper passes MarketPosition and TradesToday)
			var re = new RestingEntryState();
			Check(re.Step(0, 0, 20240312, true) == ERestStep.Look, "D10 2.8 nothing resting: Look");
			re.On = true;   // host: send + On = true + exitPlan on the qualifying bar
			Check(re.Step(0, 0, 20240312, true) == ERestStep.Resend && re.On, "D10 2.8 next bar: Resend (the host sends the same order again)");
			Check(re.Step(0, 0, 20240312, true) == ERestStep.Resend && re.On, "D10 2.8 a RecalcPending bar still steps with the normal window: Resend, On kept (the host pauses the send)");
			Check(re.Step(0, 1, 20240312, true) == ERestStep.Done && !re.On && re.Filled && re.FillAnchor == 20240312, "D10 2.8 a rise in TradesToday is a fill (opened and closed inside one bar): Done, never resent");
			Check(re.Step(0, 1, 20240312, true) == ERestStep.Done, "D10 2.8 a stale setup on the filled anchor returns Done");
			re.Filled = false; re.SeenEntries = 0; re.On = false;   // Globex day change reset (§2.8 item 6)
			Check(re.Step(0, 0, 20240313, true) == ERestStep.Look, "D10 2.8 next Globex day (new anchor, reset): Look");
			re.On = true;
			Check(re.Step(0, 0, 20240313, false) == ERestStep.Done && !re.On && !re.Filled, "D10 2.8 window closed (cutoff / first touch without fill): Done, On cleared, not a fill");
			Check(re.Step(0, 0, 20240313, true) == ERestStep.Look, "D10 2.8 after an unfilled Done the next setup may Look again (the POC host's own day-done state blocks it)");
			re.On = true;
			Check(re.Step(1, 1, 20240313, true) == ERestStep.InPosition && !re.On && re.Filled, "D10 2.8 position open: InPosition, fill on this anchor");

			// source rules on the seven files (§7.1 item 3) and the POC hosts
			string[] d10 = { "_AbsorptionRevFuturesLELX.Strategy.CS", "_AbsorptionRevFuturesSESX.Strategy.CS", "_StackedImblContLELX.Strategy.CS", "_StackedImblContSESX.Strategy.CS",
				"_POCPullbackLELX.Strategy.CS", "_POCPullbackSESX.Strategy.CS", "_DeltaDivRevFuturesSESX.Strategy.CS" };
			string[] titles = { "Identity", "Provenance", "Hypothesis", "Trade walkthrough", "Timing", "Position and re-entry", "Instruments", "Data", "Entry and filters",
				"Position sizing and risk", "Orders, execution, and costs", "Trade management", "Exits", "Regimes", "Dependencies", "Pitfalls", "Parameters", "Acceptance policy",
				"Validation", "Edge monitoring", "Log diagnostics", "Notes" };
			foreach (string f in d10)
			{
				string raw = File.ReadAllText(Path.Combine(s_root, f));
				int hAt = -1; bool ordered = true;
				for (int i = 0; i < titles.Length; i++) { int k = raw.IndexOf("// ## " + (i + 1) + ". " + titles[i] + "\n", hAt + 1, StringComparison.Ordinal); if (k < 0) { ordered = false; break; } hAt = k; }
				Check(ordered, "D10 2.1 " + f + " has the 22 header sections in order");
				Check(raw.Contains("// Catalogue ID: none (owner variant of ") && raw.Contains("// ID mapping: not applicable, root owner study (D-10 spec §2.1)") && raw.Contains("// Stage: root")
					&& raw.Contains("superseded by D-10 spec rev 1.0") && !raw.Contains("/// <summary>\n\t/// "), "D10 2.1 " + f + " header identity lines and the stub's Planned text kept under Notes");
				string s = Src(f);
				Check(!s.Contains("Enum.Parse") && !s.Contains("GetProperty(\"") && !s.Contains("GetType()") && !s.Contains("System.Reflection"), "D10 7.1 " + f + ": no Enum.Parse, no reflection by name");
				Check(!Regex.IsMatch(s, @"\bstatic\s+(?!readonly\b)(?!class\b)[\w<>\[\],\.]+\s+\w+\s*(=|;)"), "D10 2.2 " + f + ": no static mutable field");
				foreach (Match m in Regex.Matches(s, @"(?:logSkip\((?:ETraceLevel\.\w+|[^,""]*\?[^,]*:[^,]*),\s*|logSkip\(|noteSkip\()""([^""]*)"""))
					Check(!Regex.IsMatch(m.Groups[1].Value, @"\d") || m.Groups[1].Value == "profile stream not data1", "D10 2.9 " + f + " skip key '" + m.Groups[1].Value + "' has no digit (the spec's own key 'profile stream not data1' is the one exception, §2.2 step 3 / §2.9)");
			}
			Check(!File.ReadAllText(Path.Combine(s_root, "_StackedImblContSESX.Strategy.CS")).Contains("without breaking the extreme low"), "D10 2.1 RB-45 leftover fixed in _StackedImblContSESX (extreme high)");
			Check(!File.ReadAllText(Path.Combine(s_root, "_DeltaDivRevFuturesSESX.Strategy.CS")).Contains("goes below the local high")
				&& File.ReadAllText(Path.Combine(s_root, "_DeltaDivRevFuturesSESX.Strategy.CS")).Contains("Stop loss goes above the local high"), "D10 2.1 DeltaDiv SESX stop text is above the local high");

			foreach (string f in new[] { "_POCPullbackLELX.Strategy.CS", "_POCPullbackSESX.Strategy.CS" })
			{
				bool le = f.Contains("LELX");
				string raw = File.ReadAllText(Path.Combine(s_root, f));
				string s = Src(f);
				Check(Regex.IsMatch(s, @"\[IOGMode\(IOGMode\.Disabled\)\]\s*public class _POCPullback(LELX|SESX) : _VolumeProfileFuturesBase"), "D10 2.2 " + f + " IOG disabled, base kept");
				Check(!raw.Contains("Entry: none (placeholder)"), "D10 5 " + f + " is no longer a placeholder");
				string start = Body(s, "override void StartCalc()") ?? "";
				int iSizer = start.IndexOf("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream))"), iSBase = start.IndexOf("base.StartCalc();"),
					iOwn = start.IndexOf("DevelopingSource = EDevelopingSource.Own;"), iWin = start.IndexOf("OwnProfileWindow = EOwnProfileWindow.Rth;"),
					iDaily = start.IndexOf("NeedsDaily = true;"), iDs = start.IndexOf("DailyConfig.dataStream = 2;"), iRoll = start.IndexOf("if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;");
				Check(iSizer >= 0 && iOwn > iSizer && iWin > iOwn && iDaily > iWin && iDs > iDaily && iRoll > iDs && iSBase > iRoll, "D10 2.2 " + f + " StartCalc order: sizer, Own RTH profile, M-DAILY Data2, roll, base.StartCalc");
				Check(start.Contains("m_lastBar = -1;") && start.Contains("m_resting.On = false; m_resting.Filled = false; m_resting.FillAnchor = 0; m_resting.SeenEntries = 0; m_resting.PrevPosition = 0;"), "D10 2.2 step 7 " + f + " per-run state and the five RestingEntry fields reset in StartCalc");
				Check(!s.Contains("applyCostFloor") && !s.Contains(".crossesRoll") && s.Contains("profileCrossesRoll(prior)"), "D10 2.6 / 2.3b " + f + ": applyCostFloor untouched, profileCrossesRoll(prior), never prior.crossesRoll");
				Check(s.Contains("proposeSize(BUY ? 1 : -1, entry, structural, widened)") && s.Contains("if (q < 1) return;") && !Regex.IsMatch(s, @"q\s*=\s*1;|Math\.Max\(1,|MaxContracts|capByNotional|MaximumEquityPerPosPercent"), "D10 2.6 " + f + ": the #159 sizer with the widened stop, no forced 1, no cap");
				string calc = Body(s, "override void CalcBar()") ?? "";
				Check(FirstStatement(calc) == "base.CalcBar()" && calc.IndexOf("if (Bars.Status != EBarState.Close) return;") < calc.IndexOf("m_lastBar = Bars.CurrentBar;") && calc.IndexOf("m_lastBar = Bars.CurrentBar;") < calc.IndexOf("exitBar();")
					&& calc.IndexOf("exitBar();") < calc.IndexOf("writeCfg();"), "D10 2.2 " + f + " CalcBar: base, closed bar, once per bar, exitBar, CFG");
				Check(s.Contains("OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, ID, EOrderAction." + (le ? "Buy" : "SellShort") + "))") && s.Contains("private const bool BUY = " + (le ? "true" : "false") + ";")
					&& s.Contains("private const string ID = \"PPB" + (le ? "LE" : "SE") + "\";"), "D10 5 " + f + " side, order and ID");
				Check(s.Contains("AdvDataStream = 2;") && s.Contains("MaxEntriesPerSession = 1;") && s.Contains("TargetR = 1.0;") && s.Contains("AwayAdrFrac = 0.15; StopAdrFrac = 0.15; MaxStopAdrFrac = 0.20; FrontRunTicks = 0;")
					&& s.Contains("NoEntryMinutesBeforeFlat = 25;") && s.Contains("SizingMode = ESizingMode.ThreeCap;") && s.Contains("RiskPct = _PortSize.RiskPctDefault;"), "D10 5.5 / 2.11 " + f + " decided defaults (D5, D6, D9, D11)");
				Check(!s.Contains("OrderFlowEnabled = true"), "D10 5 " + f + ": no order flow");
				string arm = Body(s, "private void armExit(") ?? "";
				Check(arm.Contains("EInitialStop.EntryProvided") && arm.Contains("ETargetMode.SingleTarget") && arm.Contains("ETriggerUnit.RMultiple") && arm.Contains("FinalTargetValue = TargetR") && arm.Contains("EBreakEven.Off")
					&& arm.Contains("ETrailMode.None") && arm.Contains("ESessionExit.FlatBy") && arm.Contains("flatByExchangeHhmm(-1)") && arm.Contains("ERollExit.FlattenBeforeSplice") && arm.Contains("GxConfig.ExitControl = ExitControl;")
					&& arm.Contains("exitPlan(BUY, entry, structural, q, market(structural), ID)"), "D10 2.7 " + f + " GX: EntryProvided stop, single R target, no BE / trail, flat-by, roll flatten, control arm");
				string dec = Body(s, "private void decide()") ?? "";
				Check(dec.Contains("m_resting.Step(anchor, !cutoff && !touched)") && dec.Contains("if (RecalcPending) { noteSkip(\"flow recalc pending\"); return; }") && dec.Contains("exitDisarm();"), "D10 2.8 " + f + " RestingEntry step, RecalcPending pause, exitDisarm on an unfilled end");
				string look = Body(s, "private void lookForSetup()") ?? "";
				Check(look.IndexOf("m_resting.On = true;") > look.IndexOf("m_entry.Send(entry, q);") && look.IndexOf("armExit(entry, structural, q);") > look.IndexOf("m_resting.On = true;")
					&& look.IndexOf("entryCutoff()") < look.IndexOf("proposeSize("), "D10 2.8 item 4 " + f + ": send, On = true, exitPlan; the cutoff before sizing");
				// header §17: one Input block per declared [Input]
				foreach (Match m in Regex.Matches(s, @"\[Input\] public \w+ (\w+) \{"))
					Check(Regex.IsMatch(raw, @"// Input: [^\n]*\b" + m.Groups[1].Value + @"\b"), "D10 2.1 " + f + " header §17 documents " + m.Groups[1].Value);
				Check(!Regex.IsMatch(s, @"\[Input\] public (?!int |double |bool |ESizingMode |EExitControl )"), "D10 2.11 " + f + ": every input is a native type or a typed enum (no input classes)");
			}
			string se = Src("_POCPullbackSESX.Strategy.CS");
			Check(se.Contains("_POCPullbackLELX.pocTouched(BUY,") && se.Contains("_POCPullbackLELX.widenStop(BUY,") && !se.Contains("// <rb-pure>"), "D10 7.1 POC SE reuses the LE pure rules with its side flag");
			string leRaw = File.ReadAllText(Path.Combine(s_root, "_POCPullbackLELX.Strategy.CS")), seBody = se;
			Func<string, string> strip = text => string.Join("\n", text.Split('\n').Select(l => { int i = l.IndexOf("//"); return i >= 0 ? l.Substring(0, i) : l; }));
			string norm = Regex.Replace(seBody, @"_POCPullbackLELX\.", "").Replace("_POCPullbackSESX", "_POCPullbackXX").Replace("PPBSE", "PPBXX").Replace("SellShort", "ACT").Replace("BUY = false", "BUY = X");
			int pps = leRaw.IndexOf("// <rb-pure>"), pe = leRaw.IndexOf("// </rb-pure>");
			string leNoPure = strip(pps >= 0 && pe > pps ? leRaw.Remove(pps, pe - pps + "// </rb-pure>".Length) : leRaw);
			string normLe = leNoPure.Replace("_POCPullbackLELX", "_POCPullbackXX").Replace("PPBLE", "PPBXX").Replace("EOrderAction.Buy", "EOrderAction.ACT").Replace("BUY = true", "BUY = X");
			Func<string, string> code = tx => Regex.Replace(tx.Substring(Math.Max(0, tx.IndexOf("[IOGMode("))), @"\s+", " ");
			Check(code(normLe).Replace("public class _POCPullbackXX : _VolumeProfileFuturesBase { ", "public class _POCPullbackXX : _VolumeProfileFuturesBase {") == code(norm).Replace("public class _POCPullbackXX : _VolumeProfileFuturesBase { ", "public class _POCPullbackXX : _VolumeProfileFuturesBase {"),
				"D10 2.7 POC SE code is the exact mirror of LE (only the side flag, order action, ID and class differ)");
		}

		// -------- D-10 follow-up: embedded GX closes (Analyst native check, POC pullback) --------
		{
			string csGx = Src("_CustomSignal.Strategy.CS"), geGx = Src("_GenericExit.Strategy.CS");
			string flatClose = Body(csGx, "private void gxLogFlatClose()") ?? "";
			Check(flatClose.Contains("ExitSession.ReconcileFillReason(m_gxExitReason, name)") && !flatClose.Contains("string reason = m_gxExitReason;"), "D10 fix: EXIT CLOSE takes the reason from the closing order's name when it contradicts the stale decision");
			Check(geGx.Contains("bool hit = bar.TimeEt >= deadline || NextBarEndsAfter(bar, deadline);"), "D10 fix: the flat-by exit goes on the last bar that closes at or before the cutoff (next-bar look-ahead)");
		}

		// ---- ER-ALIGN: one efficiency-ratio definition for EfficiencyRatio, _EfficiencyRatio, _RelativeEfficiency and _KAMA (Ettienne 2026-12-08: "Yes, fix all of them in a separate PR") ----
		{
			// newest first: ago[0] = 110, ago[1] = 108, ago[2] = 109, ago[3] = 104, ago[4] = 100
			double[] seq = { 110, 108, 109, 104, 100 };
			Func<int, double> ago = k => seq[k];
			// Length 3: path = |110-108| + |108-109| + |109-104| = 8; net = |110-104| = 6 -> 0.75
			Check(Near(AdaptiveSS.efficiencyRatioWindow(ago, 3), 6.0 / 8.0), "ER-ALIGN known sequence, Length 3 -> ER 6/8 = 0.75");
			// Length 4: path = 8 + |104-100| = 12; net = |110-100| = 10 -> 5/6
			Check(Near(AdaptiveSS.efficiencyRatioWindow(ago, 4), 10.0 / 12.0), "ER-ALIGN known sequence, Length 4 -> ER 10/12");

			// legacy tuple window (EfficiencyRatio / _EfficiencyRatio / _RelativeEfficiency), simulated bar by bar over the same closes
			double[] closes = { 100, 104, 109, 108, 110, 111, 107, 112 };
			double[] opens = { 99, 101, 105, 110, 107, 110.5, 111, 108 };
			int L = 3;
			System.Collections.Generic.List<double[]> tuples = new System.Collections.Generic.List<double[]>(); bool init = true;
			double legacyLast = 0, alignedLast = 0; bool legacyOutOfRange = false;
			for (int b = 1; b <= closes.Length; b++)
			{
				Func<int, double> C = k => closes[b - 1 - k];
				Func<int, double> O = k => opens[b - 1 - k];
				double legacy = 0.0;
				if (b > L)
				{
					if (init)
					{
						for (int i = L - 1; i > 0; i--) tuples.Add(new[] { O(i), C(i), Math.Abs(C(i) - C(i - 1)) });
						init = false;
					}
					else { tuples.RemoveAt(0); tuples.Add(new[] { O(0), C(0), Math.Abs(C(0) - C(1)) }); }
					double start = tuples[0][0], end = -1.0, total = -1.0;
					foreach (double[] tup in tuples) { end = tup[1]; total += tup[2]; }
					if (total != 0.0) legacy = Math.Abs(end - start) / total;
				}
				if (legacy < 0 || legacy > 1) legacyOutOfRange = true;
				legacyLast = legacy;
				alignedLast = b > L ? AdaptiveSS.efficiencyRatioWindow(C, L) : 0.0;
			}
			// Length 3 over closes 111, 107, 112 and the close before them (110): path = |112-107| + |107-111| + |111-110| = 10, net = |112-110| = 2
			Check(Near(alignedLast, 2.0 / 10.0), "ER-ALIGN aligned ER on the last bar = 2/10 = 0.2 (got " + alignedLast + ")");
			Check(legacyOutOfRange || !Near(legacyLast, alignedLast), "ER-ALIGN legacy tuple ER differs from the aligned ER (legacy " + legacyLast + ", aligned " + alignedLast + ")");

			// monotone runs: ER = 1; flat windows: ER = 0, finite
			double[] up = { 105, 104, 103, 102, 101, 100 }, down = { 100, 101, 102, 103, 104, 105 };
			foreach (int per in new[] { 1, 2, 3, 4, 5 })
			{
				Check(AdaptiveSS.efficiencyRatioWindow(k => up[k], per) == 1, "ER-ALIGN monotone up, Length " + per + " -> ER 1");
				Check(AdaptiveSS.efficiencyRatioWindow(k => down[k], per) == 1, "ER-ALIGN monotone down, Length " + per + " -> ER 1");
				Check(AdaptiveSS.efficiencyRatioWindow(k => 20123.25, per) == 0, "ER-ALIGN flat window (MNQ-like price), Length " + per + " -> ER 0");
			}

			// long run with flat stretches, tiny and large moves: every ER finite and in [0, 1]
			Random rnd = new Random(20261208);
			double[] run = new double[3000];
			double px = 20000;
			for (int i = 0; i < run.Length; i++)
			{
				if (i % 97 >= 80) { /* flat stretch */ }
				else px += (rnd.NextDouble() - 0.5) * (i % 211 == 0 ? 400 : 2);
				run[i] = px;
			}
			int bad = 0, flatSeen = 0;
			foreach (int per in new[] { 1, 5, 10, 20 })
				for (int b = per + 1; b <= run.Length; b++)
				{
					int erBar = b;
					double er = AdaptiveSS.efficiencyRatioWindow(k => run[erBar - 1 - k], per);
					if (double.IsNaN(er) || double.IsInfinity(er) || er < 0 || er > 1) bad++;
					if (er == 0) flatSeen++;
				}
			Check(bad == 0, "ER-ALIGN ER finite and in [0, 1] on every bar of a 3000-bar run with flat stretches (bad " + bad + ")");
			Check(flatSeen > 0, "ER-ALIGN the long run contains flat windows (" + flatSeen + ")");

			// KAMA recursion with the aligned ER: finite on flat data, on a flat-then-trend series and on the long run
			foreach (double[] series in new[] { Enumerable.Repeat(20000.0, 300).ToArray(), run })
			{
				foreach (int erLen in new[] { 1, 10 })
				{
					double[] kama = new double[series.Length];
					double fast = 2.0 / 3.0, slow = 2.0 / 31.0;
					for (int b = 1; b <= series.Length; b++)
					{
						int erBar = b;
						if (b <= erLen) { kama[b - 1] = series[b - 1]; continue; }
						double er = AdaptiveSS.efficiencyRatioWindow(k => series[erBar - 1 - k], erLen);
						double sc = er * (fast - slow) + slow; sc = sc * sc;
						double prev = kama[b - 2];
						kama[b - 1] = prev + sc * (series[b - 1] - prev);
					}
					bool finite = true;
					foreach (double v in kama) if (double.IsNaN(v) || double.IsInfinity(v)) finite = false;
					Check(finite, "ER-ALIGN KAMA finite, ERLength " + erLen + ", series length " + series.Length + (series[0] == series[series.Length - 1] && series.Length == 300 ? " (flat)" : ""));
				}
			}
			// flat data: KAMA stays at the price (ER 0 -> slowest smoothing, but no move to smooth)
			{
				double[] flatKama = Enumerable.Repeat(20000.0, 50).ToArray();
				double k = flatKama[0];
				for (int b = 11; b <= flatKama.Length; b++) { double er = AdaptiveSS.efficiencyRatioWindow(j => flatKama[b - 1 - j], 10); double sc = er * (2.0 / 3.0 - 2.0 / 31.0) + 2.0 / 31.0; sc *= sc; k = k + sc * (flatKama[b - 1] - k); }
				Check(k == 20000.0, "ER-ALIGN KAMA on flat data equals the price");
			}

			// source: each function uses the shared window helper, the tuple list and the -1.0 seeds are gone, KAMA warm-up matches
			foreach (string f in new[] { "EfficiencyRatio.Function.CS", "_EfficiencyRatio.Function.CS", "_RelativeEfficiency.Function.CS" })
			{
				string s = Src(f);
				Check(s.Contains("_AdaptiveSuperSmoother.efficiencyRatioWindow(") && !s.Contains("m_ratioTuples") && !s.Contains("= -1.0;") && !s.Contains("Tuple<"), "ER-ALIGN " + f + " uses the shared window helper; tuple list and -1.0 seeds removed");
			}
			string kamaSrc = Src("_KAMA.Function.CS");
			string kamaCalc = Body(kamaSrc, "protected override System.Double CalcBar()") ?? "";
			Check(kamaCalc.Contains("EfficiencyRatio = _AdaptiveSuperSmoother.efficiencyRatioWindow(i => Price[i], EfficiencyRatioLength);") && kamaCalc.Contains("if (Bars.CurrentBar <= EfficiencyRatioLength)")
				&& !kamaCalc.Contains("EfficiencyRatioLength - 1") && !kamaCalc.Contains("1e-10"), "ER-ALIGN _KAMA uses the shared window helper, warm-up CurrentBar > ERLength, no ERLength-1 net, no 1e-10 path substitute");
			string relSrc = Src("_RelativeEfficiency.Function.CS");
			Check(relSrc.Contains("Instrument1.CurrentBar > Length && Instrument2.CurrentBar > Length") && relSrc.Contains("m_relativeEfficiency.Value = efficiencyRatio1 / efficiencyRatio2;"), "ER-ALIGN _RelativeEfficiency warm-up on both streams; still ER1 / ER2");
			string assSrc = Src("_AdaptiveSuperSmoother.Function.CS");
			Check(assSrc.Contains("public static double efficiencyRatioWindow(Func<int, double> ago, int period)"), "ER-ALIGN shared efficiencyRatioWindow helper present in _AdaptiveSuperSmoother (rb-pure region extracted by gen.sh)");
		}

		// -------- D-10 D10-2 (specs/d10-orderflow-strategies-spec.md §6): _DeltaDivRevFuturesSESX, DdrSeRules --------
		{
			double tk = 0.25;
			// §6.2 item 1: swing high at ago = k over 0..2k (mirror of LELX L452-467)
			Check(DdrSe.swingHighAt(new[] { 10.0, 10.5, 11.0, 12.0, 11.5, 11.0, 10.0 }, 3), "D10 6.2 swing high: High[k] >= every High[0..2k]");
			Check(DdrSe.swingHighAt(new[] { 12.0, 10.5, 11.0, 12.0, 11.5, 11.0, 10.0 }, 3), "D10 6.2 swing high: an equal high in the window still confirms (>=, mirror of LELX's strict undercut)");
			Check(!DdrSe.swingHighAt(new[] { 12.25, 10.5, 11.0, 12.0, 11.5, 11.0, 10.0 }, 3) && !DdrSe.swingHighAt(new[] { 10.0, 10.5, 11.0, 12.0, 11.5, 11.0, 12.5 }, 3),
				"D10 6.2 swing high: a higher high on either side rejects");
			Check(!DdrSe.swingHighAt(new[] { 1.0, 2.0, 3.0 }, 3) && !DdrSe.swingHighAt(new[] { 0.0, 0.0, 0.0 }, 1) && !DdrSe.swingHighAt(new[] { 1.0, double.NaN, 1.0 }, 1) && !DdrSe.swingHighAt(null, 1) && !DdrSe.swingHighAt(new[] { 1.0, 2.0, 1.0 }, 0),
				"D10 6.2 swing high: short window, non-positive / NaN high, k < 1 reject");
			// item 3: stall or higher high
			Check(DdrSe.stallOrHigherHigh(5000.25, 5000.0, 1, tk) && DdrSe.stallOrHigherHigh(5000.0, 5000.0, 1, tk) && DdrSe.stallOrHigherHigh(4999.75, 5000.0, 1, tk) && !DdrSe.stallOrHigherHigh(4999.5, 5000.0, 1, tk)
				&& !DdrSe.stallOrHigherHigh(4999.75, 5000.0, 0, tk), "D10 6.2 stall: higher, equal or within EqualHighTicks of the previous high; a clearly lower high is no setup");
			// item 4: same CVD period (Footprint(ago).ResetKey equality; null footprint is flow quality, not a reset)
			DateTime gx = new DateTime(2024, 3, 12), gxEth = gx.AddTicks(1);
			Check(DdrSe.samePeriod(false, false, gx, gx) == 0, "D10 6.2 same period: equal keys");
			Check(DdrSe.samePeriod(false, false, gx, gx.AddDays(-1)) == 3 && DdrSe.samePeriod(false, false, gx, gxEth) == 3, "D10 6.2 same period: unequal keys (earlier Globex date; CvdReset = Rth RTH vs ETH +1 tick) -> cvd across reset");
			Check(DdrSe.samePeriod(true, false, DateTime.MinValue, gx) == 1 && DdrSe.samePeriod(false, true, gx, DateTime.MinValue) == 2 && DdrSe.samePeriod(true, true, DateTime.MinValue, DateTime.MinValue) == 1,
				"D10 6.2 same period: a null footprint (swing or previous) is flow quality, checked before the key");
			// item 5: CVD usability (FlowQuality ints: Exact 0, High 1, Medium 2, Low 3, Unknown 4)
			Check(DdrSe.cvdUsable(true, false, false, 2, 2) && DdrSe.cvdUsable(true, false, false, 0, 2) && !DdrSe.cvdUsable(true, false, false, 3, 2) && !DdrSe.cvdUsable(false, false, false, 0, 2)
				&& !DdrSe.cvdUsable(true, true, false, 0, 2) && !DdrSe.cvdUsable(true, false, true, 0, 2), "D10 6.2 CVD usable: available, not truncated, final, quality <= MinFlowQuality (Low / BarUpDown rejected at Medium)");
			Check(Src("_OrderFlow.Function.CS").Contains("public enum FlowQuality { Exact = 0, High = 1, Medium = 2, Low = 3, Unknown = 4 }"), "D10 6.2 FlowQuality ints the SE host passes to cvdUsable");
			Check(Near(DdrSe.minDeltaFall(1.0, 120), 120) && Near(DdrSe.minDeltaFall(1.5, 120), 180) && double.IsNaN(DdrSe.minDeltaFall(1.0, double.NaN)), "D10 6.2 MinDeltaFall = DeltaFallMult x median |bar delta| (NaN before warm-up)");
			Check(DdrSe.bearishDivergence(380, 500, 120) && !DdrSe.bearishDivergence(381, 500, 120) && DdrSe.bearishDivergence(-620, -500, 120) && !DdrSe.bearishDivergence(500, 500, 0.0001),
				"D10 6.2 bearish divergence: c_s <= c_p - MinDeltaFall");
			Check(DdrSe.cvdFalling(370, 380) && !DdrSe.cvdFalling(380, 380) && !DdrSe.cvdFalling(390, 380), "D10 6.2 momentum: c_0 < c_s");
			// items 6-7
			Check(DdrSe.noChase(5000.0, 5000.0, 8, tk) && DdrSe.noChase(4998.0, 5000.0, 8, tk) && !DdrSe.noChase(4997.75, 5000.0, 8, tk) && !DdrSe.noChase(5000.25, 5000.0, 8, tk),
				"D10 6.2 no chase: close at or below the swing high, at most MaxEntryDistanceTicks below it");
			Check(DdrSe.bearishClose(4999.0, 4999.5) && !DdrSe.bearishClose(4999.5, 4999.5) && !DdrSe.bearishClose(5000.0, 4999.5), "D10 6.2 bearish close: Close < Open");
			// §6.3 stop and structural target
			Check(Near(DdrSe.ddrStructuralStop(5000.0, 1, tk), 5000.25) && Near(DdrSe.ddrStructuralStop(5000.0, 0, tk), 5000.0), "D10 6.3 structural stop: High[k] + StopBufferTicks x tick (above)");
			Check(Ppb.widenStop(false, 4999.0, 4999.5, 14, tk) == 5002.5 && Ppb.widenStop(false, 4999.0, 5004.0, 14, tk) == 5004.0, "D10 2.6 SE floor widening on the DDR stop (max of structural, entry + floor)");
			var lv = new[] { 4990.0, 4995.0, 4993.0, 5001.0, 0.0, double.NaN };
			Check(Near(DdrSe.structuralTarget(5000.0, 2.5, 2.0, lv), 4995.0), "D10 6.3 Structural: the nearest level below the entry that is >= TargetR x R away");
			Check(Near(DdrSe.structuralTarget(5000.0, 3.0, 2.0, lv), 4993.0) && double.IsNaN(DdrSe.structuralTarget(5000.0, 6.0, 2.0, lv)) && double.IsNaN(DdrSe.structuralTarget(5000.0, 2.5, 2.0, new double[0]))
				&& double.IsNaN(DdrSe.structuralTarget(5000.0, 0, 2.0, lv)), "D10 6.3 Structural: a closer level fails the hurdle; none qualifies -> NaN (no target clears hurdle); levels above, 0 and NaN ignored");
			// §6.5 inputs
			Check(DdrSe.ddrInputProblem(3, 1, 1.0, 8, 1, 2.0, 0, 20) == null && DdrSe.ddrInputProblem(1, 0, 0, 1, 0, 0.1, 5, 5) == null, "D10 6.5 the decided defaults and the range edges are in range");
			Check(DdrSe.ddrInputProblem(0, 1, 1.0, 8, 1, 2.0, 0, 20) != null && DdrSe.ddrInputProblem(3, -1, 1.0, 8, 1, 2.0, 0, 20) != null && DdrSe.ddrInputProblem(3, 1, -0.1, 8, 1, 2.0, 0, 20) != null
				&& DdrSe.ddrInputProblem(3, 1, 1.0, 0, 1, 2.0, 0, 20) != null && DdrSe.ddrInputProblem(3, 1, 1.0, 8, -1, 2.0, 0, 20) != null && DdrSe.ddrInputProblem(3, 1, 1.0, 8, 1, 0, 0, 20) != null
				&& DdrSe.ddrInputProblem(3, 1, 1.0, 8, 1, 2.0, -1, 20) != null && DdrSe.ddrInputProblem(3, 1, 1.0, 8, 1, 2.0, 0, 4) != null && DdrSe.ddrInputProblem(3, 1, double.NaN, 8, 1, 2.0, 0, 20) != null,
				"D10 6.5 each out-of-range input is reported (CalibSessions >= 5)");

			// host source rules
			const string fD = "_DeltaDivRevFuturesSESX.Strategy.CS";
			string rawD = File.ReadAllText(Path.Combine(s_root, fD)), sD = Src(fD);
			Check(Regex.IsMatch(sD, @"\[IOGMode\(IOGMode\.Disabled\)\]\s*public class _DeltaDivRevFuturesSESX : _VolumeProfileFuturesBase"), "D10 2.2 DDR SE IOG disabled, base kept");
			Check(!rawD.Contains("Entry: none (placeholder)") && rawD.Contains("// Implementation: D10-2; this file trades"), "D10 6 DDR SE is no longer a placeholder");
			Check(sD.Contains("public enum EDdrTarget { RMultiple = 0, Structural = 1 }"), "D10 6.3 EDdrTarget with explicit member values");
			string createD = Body(sD, "override void Create()") ?? "";
			Check(createD.Contains("OrderFlowEnabled = true;") && createD.Contains("OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, ID, EOrderAction.SellShort))")
				&& createD.Contains("RollDetection = ERollDetection.Table;") && createD.Contains("RollTableFromProfile = true;") && createD.Contains("createGxOrders();"), "D10 2.2 / 6.3 DDR SE Create: order flow on, sell short market next bar, roll table, GX orders");
			Check(sD.Contains("private const string ID = \"DDRSE\";") && sD.Contains("private const bool BUY = false;"), "D10 6 DDR SE side and ID");
			string startD = Body(sD, "override void StartCalc()") ?? "";
			int dIn = startD.IndexOf("ddrInputProblem("), dSz = startD.IndexOf("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream))"),
				dTs = startD.IndexOf("FlowTickSource = FlowSource;"), dRm = startD.IndexOf("FlowCfg.ResetMode = CvdReset;"), dOwn = startD.IndexOf("if (TargetMode == EDdrTarget.Structural)"),
				dRoll = startD.IndexOf("if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;"), dBase = startD.IndexOf("base.StartCalc();");
			Check(dIn >= 0 && dSz > dIn && dTs > dSz && dRm > dTs && dOwn > dRm && dRoll > dOwn && dBase > dRoll, "D10 2.2 DDR SE StartCalc order: inputs, sizer, flow source, CVD reset, Structural-only Own RTH profile, roll, base.StartCalc");
			string ownBlk = Body(startD, "if (TargetMode == EDdrTarget.Structural)") ?? "";
			Check(ownBlk.Contains("DevelopingSource = EDevelopingSource.Own;") && ownBlk.Contains("OwnProfileWindow = EOwnProfileWindow.Rth;") && !startD.Contains("NeedsDaily"), "D10 2.2 step 3-4 DDR SE: Own RTH profile only for Structural; no M-DAILY");
			Check(startD.Substring(Math.Max(0, dBase)).Contains("m_lastBar = -1;") && startD.Contains("m_absDelta = new _OrderFlow.SessionPercentile(CalibSessions);") && startD.Contains("m_hasPrevSwing = false;") && startD.Contains("m_candBar = -1;")
				&& startD.Contains("m_armed = false;"), "D10 2.2 step 7 DDR SE: calibrator, swing chain, candidate and arm reset after base.StartCalc");
			Check(sD.Contains("MaxEntriesPerSession = 0;") && sD.Contains("TargetR = 2.0;") && sD.Contains("AdvDataStream = 2;") && sD.Contains("NoEntryMinutesBeforeFlat = 25;") && sD.Contains("MinFlowQuality = _OrderFlow.FlowQuality.Medium;")
				&& sD.Contains("CvdReset = _OrderFlow.ResetMode.Session;") && sD.Contains("CalibSessions = 20;") && sD.Contains("FlowSource = EFlowTickSource.DataLoader;")
				&& sD.Contains("PivotStrength = 3; EqualHighTicks = 1; DeltaFallMult = 1.0; MaxEntryDistanceTicks = 8; StopBufferTicks = 1;") && sD.Contains("RequireBearishClose = true;") && sD.Contains("TargetMode = EDdrTarget.RMultiple;")
				&& sD.Contains("SizingMode = ESizingMode.ThreeCap;"), "D10 6.5 / 2.11 DDR SE decided defaults (D3, D5, D7, D8, D9, D11)");
			string calcD = Body(sD, "override void CalcBar()") ?? "";
			int cSt = calcD.IndexOf("if (Bars.Status != EBarState.Close) return;"), cLb = calcD.IndexOf("m_lastBar = Bars.CurrentBar;"), cEx = calcD.IndexOf("exitBar();"), cCfg = calcD.IndexOf("writeCfg();"),
				cSw = calcD.IndexOf("advanceSwing();"), cDe = calcD.IndexOf("decide();"), cFe = calcD.IndexOf("feedCalibrator();");
			Check(FirstStatement(calcD) == "base.CalcBar()" && cSt > 0 && cLb > cSt && cEx > cLb && cCfg > cEx && cSw > cCfg && cDe > cSw && cFe > cDe && calcD.Contains("if (pos == 0 && m_candBar == Bars.CurrentBar) decide();"),
				"D10 2.2 DDR SE CalcBar: base, closed bar, once per bar, exitBar, CFG, swing state, decision only when flat, calibrator fed after the signal");
			string swD = Body(sD, "private void advanceSwing()") ?? "";
			Check(swD.Contains("swingBar == m_lastSwingBar") && swD.Contains("swingBar <= m_prevSwingBar") && swD.Contains("if (!m_hasPrevSwing)") && swD.LastIndexOf("rememberSwing(swingBar, swingHigh);") > swD.IndexOf("m_candBar = Bars.CurrentBar;")
				&& !swD.Contains(".Send("), "D10 6.2 items 1-2 DDR SE swing state: duplicate / out-of-order ignored, first swing arms the chain, every swing remembered, no order");
			string feD = Body(sD, "private void feedCalibrator()") ?? "";
			Check(feD.Contains("if (!IsRth() || rollOn(1)) return;") && feD.Contains("BarDelta(0)") && feD.Contains("d.Quality > MinFlowQuality") && feD.Contains("m_absDelta.Add(tradingDayKey(Bars.Time[0]), Math.Abs(d.Value));"),
				"D10 2.5 / 6.2 DDR SE absDelta: |BarDelta(0)| of closed RTH bars at or better than MinFlowQuality, keyed by tradingDayKey, never on a roll bar");
			string decD = Body(sD, "private void decide()") ?? "";
			string[] order = { "stallOrHigherHigh(", "samePeriod(", "cvdOk(cS, \"swing\")", "m_absDelta.Ready", "bearishDivergence(", "cvdFalling(", "noChase(", "bearishClose(", "IsRth()", "IsExist(2)", "ensureFloor()",
				"sessionEntryAllowed(", "rollOn(1)", "entryCutoff()", "ddrStructuralStop(", "widenStop(BUY, entry, structural, m_floorTicks, tick)", "RecalcPending", "proposeSize(BUY ? 1 : -1, entry, structural, widened)", "m_entry.Send(q);", "armExit(entry, structural, q, targetPts);" };
			int atD = -1; bool inOrder = true; string miss = "";
			foreach (string o in order) { int i2 = decD.IndexOf(o, atD + 1, StringComparison.Ordinal); if (i2 < 0) { inOrder = false; miss = o; break; } atD = i2; }
			foreach (string rf in new string[] { "_DeltaDivRevFuturesSESX.Strategy.CS" })
			{
				string rs = Src(rf);
				Check(rs.Contains("if (rollOn(1)) { logSkip(\"roll day\", _POCPullbackLELX.skipDetail(\"Data1 is on a roll: no entry\", double.NaN, \"RollDetection=\" + RollDetectionText(RollDetection))); return; }") && !rs.Contains("rollSkip()"),
					"A-8 " + rf + " roll day skip detail ends with risk$/ct(NA) rule(RollDetection=<mode>)");
			}
			Check(inOrder, "D10 6.2 / 6.3 DDR SE decision order: stall, period, CVD, warm-up, divergence, momentum, chase, close, RTH, Data2, floor, entries, roll, cutoff, stop, widen, recalc, size, send, GX " + miss);
			Check(decD.Contains("Footprint(k), fpP = Footprint(prevAgo)") && decD.Contains("CumDelta(k), cP = CumDelta(prevAgo), c0 = CumDelta(0)") && decD.Contains("minDeltaFall(DeltaFallMult, m_absDelta.Percentile(0.5))")
				&& decD.Contains("if (q < 1) return;") && !Regex.IsMatch(sD, @"q\s*=\s*1;|Math\.Max\(1,|MaxContracts|capByNotional|MaximumEquityPerPosPercent|riskBasedPositionSize"), "D10 6.2 / 2.6 DDR SE host CVD reads, median threshold, #159 sizer only, no cap, no forced 1");
			Check(sD.Contains("if (RecalcPending) { noteSkip(\"flow recalc pending\"); return; }") && !sD.Contains("applyCostFloor") && !sD.Contains(".crossesRoll") && sD.Contains("profileCrossesRoll(prior)"),
				"D10 2.2 / 2.6 / 2.3b DDR SE: RecalcPending drops the setup, applyCostFloor untouched, profileCrossesRoll(prior)");
			string armD = Body(sD, "private void armExit(") ?? "";
			Check(armD.Contains("EInitialStop.EntryProvided") && armD.Contains("ETargetMode.SingleTarget") && armD.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.Points; GxConfig.FinalTargetValue = targetPts;")
				&& armD.Contains("GxConfig.FinalTargetUnit = ETriggerUnit.RMultiple; GxConfig.FinalTargetValue = TargetR;") && armD.Contains("EBreakEven.Off") && armD.Contains("ETrailMode.None") && armD.Contains("ESessionExit.FlatBy")
				&& armD.Contains("flatByExchangeHhmm(-1)") && armD.Contains("ERollExit.FlattenBeforeSplice") && armD.Contains("GxConfig.ExitControl = ExitControl;") && armD.Contains("exitPlan(BUY, entry, structural, q, market(structural), ID)"),
				"D10 2.7 / 6.3 DDR SE GX: EntryProvided stop, single target (R, or Points for Structural), no BE / trail, flat-by, roll flatten, control arm");
			Check(calcD.Contains("if (m_armed && pos == 0 && m_prevPosition == 0) { exitDisarm(); m_armed = false; }"), "D10 2.2 DDR SE drops a still-flat GX arm when the market entry did not fill");
			string slD = Body(sD, "private bool structuralLevel(") ?? "";
			Check(slD.Contains("PriorRthProfile()") && slD.Contains("priorProfileProblem(") && slD.Contains("prior.poc") && slD.Contains("prior.val") && slD.Contains("prior.hvns") && slD.Contains("RthProfile()") && slD.Contains("dev.poc") && slD.Contains("dev.val")
				&& slD.Contains("\"no target clears hurdle\"") && slD.Contains("\"profile stream not data1\""), "D10 6.3 DDR SE Structural sources: usable prior POC / VAL / HVN peaks and today's RTH POC / VAL");
			foreach (string key in new[] { "lower high not stall", "cvd across reset", "no divergence", "cvd not falling", "chase", "close not bearish", "no target clears hurdle", "flow quality", "warm-up", "not RTH", "session entry limit", "stop wrong side" })
				Check(sD.Contains("logSkip(\"" + key + "\"") || sD.Contains("\"" + key + "\","), "D10 6.4 / 2.9 DDR SE skip key '" + key + "'");
			Check(Regex.Matches(sD, @"_POCPullbackLELX\.skipDetail\(").Count >= 13, "D10 2.9 DDR SE details end with risk$/ct and rule (the shared skipDetail)");
			foreach (Match m in Regex.Matches(sD, @"\[Input\] public [\w\.]+ (\w+) \{"))
				Check(Regex.IsMatch(rawD, @"// Input: [^\n]*\b" + m.Groups[1].Value + @"\b"), "D10 2.1 DDR SE header §17 documents " + m.Groups[1].Value);
			Check(!Regex.IsMatch(sD, @"\[Input\] public (?!int |double |bool |ESizingMode |EExitControl |EFlowTickSource |_OrderFlow\.FlowQuality |_OrderFlow\.ResetMode |EDdrTarget )"), "D10 2.11 DDR SE: every input is a native type or a typed enum");
			Check(Regex.Matches(sD, @"\[Input\]").Count == 26, "D10 2.11 / 6.5 DDR SE declares the 15 shared, 4 order-flow and 7 own inputs");
		}

		// -------- D4 follow-up (D-10 spec §8 (a), §10 D4): _DeltaDivRevFuturesLELX on the cost floor and the shared skip logging --------
		{
			const string fL = "_DeltaDivRevFuturesLELX.Strategy.CS";
			string sL = Src(fL), rawL = File.ReadAllText(Path.Combine(s_root, fL));
			string enL = Body(sL, "private void decide()") ?? "";
			string axL = Body(sL, "private void armExit(") ?? "";
			// D10-4 (D-10 §12.8 item 2; the spec's L1694-1698 are tests/RootStrategyTests/Program.cs lines at 19a9970): enterLong became decide(); the hurdle and m_stopPrice are gone (P-1)
			int lWrong = enL.IndexOf("stopOk(BUY, entry, structural, tick)"), lFloor = lWrong < 0 ? -1 : enL.IndexOf("ensureFloor();", lWrong), lWiden = enL.IndexOf("widenStop(BUY, entry, structural, m_floorTicks, tick)"),
				lSize = enL.IndexOf("proposeSize(+1, entry, structural, widened)"), lSend = enL.IndexOf("m_le.Send(q);"), lArmX = enL.IndexOf("armExit(");
			int xPlan = axL.IndexOf("exitPlan(BUY,"), xJournal = axL.IndexOf("journalArm(");
			Check(lWrong >= 0 && lFloor > lWrong && lWiden > lFloor && lSize > lWiden && lSend > lSize && lArmX > lSend && xPlan >= 0 && xJournal > xPlan,
				"D4 / D10-4 LELX decide order: wrong-side stop, cost floor, widened stop, proposeSize on (structural, widened), entry send, armExit -> exitPlan(BUY, ..) -> journalArm");
			Check(enL.Contains("logSkip(\"stop wrong side\"") && enL.IndexOf("logSkip(\"stop wrong side\"") < lFloor && !enL.Contains("close <= stopPrice"), "D4 LELX wrong-side stop is a rate-limited Info skip before the floor and the sizer (as #208), not an unthrottled trace");
			Check(!Regex.IsMatch(sL, @"proposeSize\(\+1, (close|entry), (stopPrice|structural)\)") && !enL.Contains("double stopPrice = swingLow - StopBufferTicks * tick;"), "D4 LELX no longer sizes or sends the unwidened structural stop");
			// D10-4 (tests/RootStrategyTests L1702 at 19a9970, per D-10 §12.8 item 2): no stop / target / flat sends of its own; GX takes the structural stop (EntryProvided) and widens it to the same floor
			Check(!Regex.IsMatch(enL, @"m_lx(Stop|Tgt|Flat)") && !sL.Contains("OrderCreator.Stop") && !sL.Contains("OrderCreator.Limit") && axL.Contains("GxConfig.InitialStop = EInitialStop.EntryProvided;") && axL.Contains("exitPlan(BUY, entry, structural, q,"),
				"D10-4 LELX sends no stop or target of its own: armExit sets GxConfig.InitialStop = EntryProvided and calls exitPlan(BUY, entry, structural, q, ..)");
			string flL = Body(sL, "private void ensureFloor()") ?? "";
			Check(flL.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && !sL.Contains("\"no-cost-floor\"") && !sL.Contains("m_floorBad") && Regex.Matches(sL, @"ensureFloor\(\);").Count == 3, "D4 / D10-4 LELX ensureFloor: the non-throwing optionalCostFloor(1) (Ettienne 2026-12-16), resolved at startup and read again at both call sites (gates and after the point-value check)");
			Check(Body(sL, "override void StartCalc()") != null && (Body(sL, "override void StartCalc()") ?? "").Contains("m_floorTicks = 0;"), "D4 LELX StartCalc resets the floor state (m_floorBad removed by #216)");
			Check(!sL.Contains("trace(ETraceLevel.Info, $\"skip size") && !sL.Contains("trace(ETraceLevel.Info, $\"skip target"), "D4 LELX skip lines go through logSkip (rate-limited), not per-bar Info traces");
			// D10-4 (tests/RootStrategyTests L1707-1708 at 19a9970, per D-10 §12.8 item 2): delta unavailable, position open and order pending are removed (§12.5); the noteSkip keys are counted, not logged
			foreach (string key in new[] { "stop wrong side", "point value missing", "no target clears hurdle", "higher low not stall", "cvd across reset", "no divergence", "cvd not rising", "close below swing", "chase", "close not bullish", "not RTH", "session entry limit", "flow quality", "warm-up", "roll day" })
				Check(sL.Contains("logSkip(\"" + key + "\""), "D4 / D10-4 LELX skip key '" + key + "'");
			Check(sL.Contains("\"profile stream not data1\", _POCPullbackLELX.skipDetail("), "D10-4 LELX skip key 'profile stream not data1' (Error once, then Info)");
			foreach (string key in new[] { "flow recalc pending", "entry window (flat-by)" })
				Check(sL.Contains("noteSkip(\"" + key + "\")") && !sL.Contains("logSkip(\"" + key + "\""), "D10-4 LELX '" + key + "' is a noteSkip count (no line, §12.5 / K-L10)");
			Check(sL.Contains("logMissingData(\"Data2 daily\")"), "D10-4 LELX missing Data2 daily goes through logMissingData ('data series missing')");
			foreach (string key in new[] { "delta unavailable", "position open", "order pending" })
				Check(!sL.Contains("\"" + key + "\""), "D10-4 LELX key removed: '" + key + "'");
			string badSkip = sL.Split('\n').FirstOrDefault(l => l.Contains("logSkip(\"") && !l.Contains("skip(") && !l.Contains("skipDetail("));
			Check(badSkip == null, "D4 LELX every host skip detail ends with risk$/ct(..) rule(..): " + badSkip);
			Check(new[] { "capByNotional(", "riskBasedPositionSize(", "equityBasedPositionSize(", "MaximumEquityPerPosPercent", "MaxContracts", "Math.Max(1,", "RiskPercent" }.All(x => !sL.Contains(x)) && !Regex.IsMatch(sL, @"qty\s*=\s*1;"), "D4 LELX has no notional cap or percent-of-equity sizing helpers and no sizing cap of its own");
			Check(rawL.Contains("// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream") && sL.Contains("RiskPct = _PortSize.RiskPctDefault;"), "D4 LELX keeps the #159 inputs, RiskPct default from _PortSize");
			// the long's numbers: ES, swing low 4999.75 + 1 tick buffer = structural 4999.50 below a 5003.00 close; the 14-tick floor is 3.50
			Check(Ppb.widenStop(true, 5003.0, 4999.5, 14, 0.25) == 4999.5 && Ppb.widenStop(true, 5003.0, 4999.75, 14, 0.25) == 4999.5 && Ppb.widenStop(true, 5003.0, 4990.0, 14, 0.25) == 4990.0,
				"D4 LELX long: the stop is the lower of the structural stop and entry - floor (a wider structural stop is kept)");
			Check(Math.Abs(Ppb.riskPerContract(5003.0, Ppb.widenStop(true, 5003.0, 4999.75, 14, 0.25), 50.0) - 175.0) < 1e-9 && Ppb.stopOk(true, 5000.0, 4999.75, 0.25) && !Ppb.stopOk(true, 5000.0, 5000.0, 0.25) && !Ppb.stopOk(true, 5000.0, 5000.25, 0.25),
				"D4 LELX long: risk per contract on the widened stop (ES 3.50 x 50 = 175.00); a stop at or above the entry is the wrong side");
			// K7 / D10-4 (tests/RootStrategyTests L1719-1723 at 19a9970, per D-10 §12.8 item 2): the entry send comes first, then armExit -> exitPlan(.., DDRLE), then exactly one journalArm for the entry
			// name with the widened stop and the planned target (exitPlan arms it with no target; a later journalArm for the same name replaces it)
			int iSend = enL.IndexOf("m_le.Send(q);", StringComparison.Ordinal), iArmX = enL.IndexOf("armExit(entry, structural, widened, q, targetPts);", StringComparison.Ordinal);
			Check(iSend >= 0 && iArmX > iSend && axL.Contains("exitPlan(BUY, entry, structural, q, market(structural), ID);") && axL.Contains("if (journalOn()) journalArm(ID, entry, widened, plannedTarget);")
				&& axL.IndexOf("journalArm(ID, entry, widened,") > axL.IndexOf("exitPlan(BUY,") && Regex.Matches(sL, @"journalArm\(").Count == 1 && !sL.Contains("journalArm(\"LEDDR\"") && sL.Contains("private const string ID = \"DDRLE\";"),
				"K7 / D10-4 LELX: m_le.Send(q) first, then armExit -> exitPlan(BUY, .., DDRLE) -> exactly one journalArm(DDRLE, entry, widened, plannedTarget); no journalArm(\"LEDDR\"");
			Check(axL.Contains("roundPx(EPriceRole.Target, BUY, entry + TargetR * (entry - widened))") && axL.Contains("TargetMode == EDdrTarget.Structural ? entry + targetPts") && !sL.Contains("RoundAway("),
				"K7 / D10-4 LELX journal target: RMultiple = entry + TargetR x (entry - widened) rounded away from the entry on the absolute tick grid (GX §4.2, rev 1.4 §4.14 Phase 3: TickGrid via roundPx, no RoundAway); Structural = the rounded level");
			Check(enL.Contains("double widened = roundPx(EPriceRole.Stop, BUY, _POCPullbackLELX.widenStop(BUY, entry, structural, m_floorTicks, tick));") && enL.IndexOf("double widened = roundPx(EPriceRole.Stop", StringComparison.Ordinal) < iArmX,
				"K7 LELX journal initialStop is the widened stop (widened), not the structural stop");
			Check(Src("_CustomSignal.Strategy.CS").Contains("m_journalArms[entryOrderName] = new JournalArm { tag = entryOrderName, plannedEntry = plannedEntry, initialStop = initialStop, target = target, context = ctx };")
				&& Src("_CustomSignal.Strategy.CS").Contains("double riskPerUnit = armed ? Math.Abs(entryPrice - arm.initialStop) : double.NaN;"),
				"K7 the journal keeps plannedEntry / initialStop / target from journalArm and measures riskTicks from the armed initialStop");
			// armed fields, floor-widened case: ES, close 5003.00, structural 4999.75 (0.25 above entry - 3.25 = 13 ticks), 14-tick floor -> widened 4999.50
			double jEntry = 5003.0, jStruct = 4999.75, jStop = Ppb.widenStop(true, jEntry, jStruct, 14, 0.25), jTarget = 5010.0;
			Check(jStop == 4999.5 && Math.Abs((jEntry - jStop) / 0.25 - 14) < 1e-9 && Math.Abs((jEntry - jStruct) / 0.25 - 13) < 1e-9 && jTarget > jEntry,
				"K7 LELX floor-widened journal: plannedEntry 5003.00, initialStop 4999.50 (widened), riskTicks 14 (the structural stop alone would give 13), target above the entry");
			// armed fields, structural stop already wider than the floor: initialStop stays the structural stop
			double wStop = Ppb.widenStop(true, jEntry, 4990.0, 14, 0.25);
			Check(wStop == 4990.0 && Math.Abs((jEntry - wStop) / 0.25 - 52) < 1e-9, "K7 LELX journal: a structural stop wider than the floor is the initialStop (riskTicks 52)");
		}

		// -------- D-10 D10-4 (specs/d10-orderflow-strategies-spec.md §12): _DeltaDivRevFuturesLELX on GX exits and the host CVD --------
		{
			double tk = 0.25;
			// §12.8 item 1: LE rule helpers in LELX's <rb-pure> region (LelxSession)
			Check(LelxSess.swingLowAt(new[] { 12.0, 11.5, 11.0, 10.0, 10.5, 11.0, 12.0 }, 3), "D10-4 swing low: Low[k] <= every Low[0..2k]");
			Check(LelxSess.swingLowAt(new[] { 10.0, 11.5, 11.0, 10.0, 10.5, 11.0, 12.0 }, 3), "D10-4 swing low: an equal low in the window still confirms (only a strict undercut rejects, as before)");
			Check(!LelxSess.swingLowAt(new[] { 9.75, 11.5, 11.0, 10.0, 10.5, 11.0, 12.0 }, 3) && !LelxSess.swingLowAt(new[] { 12.0, 11.5, 11.0, 10.0, 10.5, 11.0, 9.5 }, 3), "D10-4 swing low: a lower low on either side rejects");
			Check(!LelxSess.swingLowAt(new[] { 1.0, 2.0, 3.0 }, 3) && !LelxSess.swingLowAt(new[] { 0.0, 0.0, 0.0 }, 1) && !LelxSess.swingLowAt(new[] { 1.0, double.NaN, 1.0 }, 1) && !LelxSess.swingLowAt(null, 1) && !LelxSess.swingLowAt(new[] { 2.0, 1.0, 2.0 }, 0),
				"D10-4 swing low: short window, non-positive / NaN low, k < 1 reject");
			Check(LelxSess.stallOrLowerLow(4999.75, 5000.0, 1, tk) && LelxSess.stallOrLowerLow(5000.0, 5000.0, 1, tk) && LelxSess.stallOrLowerLow(5000.25, 5000.0, 1, tk) && !LelxSess.stallOrLowerLow(5000.5, 5000.0, 1, tk)
				&& !LelxSess.stallOrLowerLow(5000.25, 5000.0, 0, tk), "D10-4 step 1 stall: lower, equal or within EqualLowTicks above the previous low (boundary inclusive); a clearly higher low is no setup");
			Check(LelxSess.bullishDivergence(620, 500, 120) && !LelxSess.bullishDivergence(619.5, 500, 120) && LelxSess.bullishDivergence(500, 500, 0) && !LelxSess.bullishDivergence(499, 500, 0) && LelxSess.bullishDivergence(-380, -500, 120),
				"D10-4 step 5 bullish divergence: cS >= cP + minRise (cS = cP + minRise passes; DeltaRiseMult 0 gives cS >= cP)");
			Check(LelxSess.cvdRising(390, 380) && !LelxSess.cvdRising(380, 380) && !LelxSess.cvdRising(370, 380), "D10-4 step 6 momentum: c0 > cS (c0 = cS fails)");
			Check(LelxSess.noChaseLong(5002.0, 5000.0, 8, tk) == 0 && LelxSess.noChaseLong(5000.0, 5000.0, 8, tk) == 0 && LelxSess.noChaseLong(5002.25, 5000.0, 8, tk) == 2 && LelxSess.noChaseLong(4999.75, 5000.0, 8, tk) == 1,
				"D10-4 step 7 no chase: close - low = MaxEntryDistanceTicks x tick passes; above it is 'chase' (2); below the low is 'close below swing' (1)");
			Check(LelxSess.bullishClose(5001.0, 5000.0) && !LelxSess.bullishClose(5000.0, 5000.0) && !LelxSess.bullishClose(4999.75, 5000.0), "D10-4 step 8 bullish close: close > open");
			Check(Near(LelxSess.ddrLeStructuralStop(4999.75, 1, tk), 4999.5) && Near(LelxSess.ddrLeStructuralStop(4999.75, 0, tk), 4999.75), "D10-4 12.3 structural stop = swing low - StopBufferTicks x tick");
			// mirror checks against DdrSeRules
			Random mr = new Random(20261215);
			bool mirror = true; string mirrorBad = null;
			for (int n = 0; n < 4000 && mirror; n++)
			{
				double a = Math.Round(mr.NextDouble() * 2000 - 1000), b = Math.Round(mr.NextDouble() * 2000 - 1000), m = Math.Round(mr.NextDouble() * 200);
				double l = 5000 + mr.Next(-8, 9) * tk, p = 5000 + mr.Next(-8, 9) * tk, c = 5000 + mr.Next(-12, 13) * tk, o = 5000 + mr.Next(-4, 5) * tk;
				int e = mr.Next(0, 4), mx = mr.Next(1, 10), bf = mr.Next(0, 4);
				if (LelxSess.bullishDivergence(a, b, m) != DdrSe.bearishDivergence(-a, -b, m)) { mirror = false; mirrorBad = "divergence " + a + "/" + b + "/" + m; }
				else if (LelxSess.stallOrLowerLow(l, p, e, tk) != DdrSe.stallOrHigherHigh(-l, -p, e, tk)) { mirror = false; mirrorBad = "stall " + l + "/" + p + "/" + e; }
				else if (LelxSess.cvdRising(a, b) != DdrSe.cvdFalling(-a, -b)) { mirror = false; mirrorBad = "momentum " + a + "/" + b; }
				else if ((LelxSess.noChaseLong(c, l, mx, tk) == 0) != DdrSe.noChase(-c, -l, mx, tk)) { mirror = false; mirrorBad = "chase " + c + "/" + l + "/" + mx; }
				else if (LelxSess.bullishClose(c, o) != DdrSe.bearishClose(-c, -o)) { mirror = false; mirrorBad = "close " + c + "/" + o; }
				else if (!Near(LelxSess.ddrLeStructuralStop(l, bf, tk), -DdrSe.ddrStructuralStop(-l, bf, tk))) { mirror = false; mirrorBad = "stop " + l + "/" + bf; }
				double[] lows = new double[7], highs = new double[7];
				for (int i = 0; i < 7; i++) { lows[i] = 10 + mr.Next(0, 6) * tk; highs[i] = 100 - lows[i]; }
				if (mirror && LelxSess.swingLowAt(lows, 3) != DdrSe.swingHighAt(highs, 3)) { mirror = false; mirrorBad = "swing " + string.Join(",", lows); }
			}
			Check(mirror, "D10-4 mirror: bullishDivergence(a, b, m) == bearishDivergence(-a, -b, m), stallOrLowerLow(l, p) == stallOrHigherHigh(-l, -p), cvdRising == cvdFalling(-), noChaseLong == noChase(-), bullishClose == bearishClose(-), stop, swing (100 - low) " + mirrorBad);
			// §12.3.1 structuralTargetLong: nearest level above the entry at least TargetR x R away
			var lv = new List<double> { 4990.0, 5003.0, 5006.0, 5004.0, 5010.0, double.NaN, -1.0, double.PositiveInfinity, 0.0 };
			Check(Near(LelxSess.structuralTargetLong(5000.0, 2.0, 2.0, lv), 5004.0), "D10-4 12.3.1 Structural: the nearest qualifying level above the entry (5004 at exactly 2 R; 5003 is inside the hurdle, 4990 below the entry)");
			Check(Near(LelxSess.structuralTargetLong(5000.0, 2.0, 1.0, lv), 5003.0) && double.IsNaN(LelxSess.structuralTargetLong(5000.0, 2.0, 6.0, lv)) && double.IsNaN(LelxSess.structuralTargetLong(5000.0, 0.0, 2.0, lv)) && double.IsNaN(LelxSess.structuralTargetLong(5000.0, 2.0, 2.0, null))
				&& double.IsNaN(LelxSess.structuralTargetLong(5000.0, 2.0, 2.0, new List<double> { 4995.0, 4999.0 })), "D10-4 12.3.1 Structural: a lower hurdle takes the nearer level; none qualifies / no risk / no levels / only levels below -> NaN ('no target clears hurdle')");
			// mirror of SESX structuralTarget by reflection about 6000 (distances kept, side swapped)
			var lvS = lv.Where(x => x > 0 && !double.IsInfinity(x)).Select(x => 12000.0 - x).ToList();
			Check(Near(12000.0 - DdrSe.structuralTarget(7000.0, 2.0, 2.0, lvS), LelxSess.structuralTargetLong(5000.0, 2.0, 2.0, lv)), "D10-4 12.3.1 structuralTargetLong mirrors SESX structuralTarget");
			// §12.6 out-of-range inputs name the input; the defaults pass
			Check(LelxSess.ddrLeInputProblem(3, 1, 1.0, 8, 1, 2.0, 0, 20) == null && LelxSess.ddrLeInputProblem(1, 0, 0.0, 1, 0, 0.01, 0, 5) == null, "D10-4 12.6 the defaults and the range minimums pass");
			var bads = new[] {
				Tuple.Create(LelxSess.ddrLeInputProblem(0, 1, 1.0, 8, 1, 2.0, 0, 20), "PivotStrength(0)"),
				Tuple.Create(LelxSess.ddrLeInputProblem(3, -1, 1.0, 8, 1, 2.0, 0, 20), "EqualLowTicks(-1)"),
				Tuple.Create(LelxSess.ddrLeInputProblem(3, 1, -0.5, 8, 1, 2.0, 0, 20), "DeltaRiseMult(-0.5)"),
				Tuple.Create(LelxSess.ddrLeInputProblem(3, 1, double.NaN, 8, 1, 2.0, 0, 20), "DeltaRiseMult("),
				Tuple.Create(LelxSess.ddrLeInputProblem(3, 1, 1.0, 0, 1, 2.0, 0, 20), "MaxEntryDistanceTicks(0)"),
				Tuple.Create(LelxSess.ddrLeInputProblem(3, 1, 1.0, 8, -1, 2.0, 0, 20), "StopBufferTicks(-1)"),
				Tuple.Create(LelxSess.ddrLeInputProblem(3, 1, 1.0, 8, 1, 0.0, 0, 20), "TargetR(0)"),
				Tuple.Create(LelxSess.ddrLeInputProblem(3, 1, 1.0, 8, 1, 2.0, -1, 20), "MaxEntriesPerSession(-1)"),
				Tuple.Create(LelxSess.ddrLeInputProblem(3, 1, 1.0, 8, 1, 2.0, 0, 4), "CalibSessions(4)") };
			foreach (var bd in bads) Check(bd.Item1 != null && bd.Item1.StartsWith(bd.Item2, StringComparison.Ordinal) && bd.Item1.Contains(" must be "), "D10-4 12.6 out of range names the input: " + bd.Item2 + " -> " + bd.Item1);

			// §12.8 item 3: new source pins
			const string fX = "_DeltaDivRevFuturesLELX.Strategy.CS";
			string sX = Src(fX), rawX = File.ReadAllText(Path.Combine(s_root, fX));
			Check(Regex.IsMatch(sX, @"\[IOGMode\(IOGMode\.Disabled\)\]\s*public class _DeltaDivRevFuturesLELX : _VolumeProfileFuturesBase"), "D10-4 12.2 LELX: [IOGMode(IOGMode.Disabled)] on _VolumeProfileFuturesBase");
			string crX = Body(sX, "override void Create()") ?? "";
			Check(crX.Contains("OrderFlowEnabled = true;") && crX.Contains("RollDetection = ERollDetection.Table;") && crX.Contains("RollTableFromProfile = true;") && crX.IndexOf("createGxOrders();") > crX.IndexOf("GxOrderPrefix = ID;")
				&& crX.Contains("m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, ID, EOrderAction.Buy));") && !sX.Contains("UsesConfluenceZones"),
				"D10-4 12.2 LELX Create: RollDetection Table (P-11), GX orders with prefix DDRLE, the DDRLE Buy entry (P-7), OrderFlowEnabled; no confluence zones (P-1)");
			string scX = Body(sX, "override void StartCalc()") ?? "";
			int bX = scX.IndexOf("base.StartCalc()");
			Func<string, bool> beforeBase = x => { int i = scX.IndexOf(x); return i >= 0 && i < bX; };
			Check(bX > 0 && beforeBase("LelxRules.ddrLeInputProblem(") && scX.Contains("throw new ArgumentException(msg);") && scX.Contains("traceAlways(ETraceLevel.Error, null, msg);") && beforeBase("sizerNeeds(") && beforeBase("FlowTickSource = FlowSource;") && beforeBase("FlowCfg.ResetMode = CvdReset;")
				&& beforeBase("if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;") && beforeBase("DevelopingSource = EDevelopingSource.Own;") && scX.IndexOf("m_absDelta = new _OrderFlow.SessionPercentile(CalibSessions);") > bX && !sX.Contains("validateInputs"),
				"D10-4 12.2 LELX StartCalc: input check (Error + throw), sizerNeeds, FlowTickSource and FlowCfg.ResetMode, Own RTH for Structural, roll Off off futures, all before base.StartCalc; state reset after");
			string cbX = Body(sX, "override void CalcBar()") ?? "";
			int cClose = cbX.IndexOf("if (Bars.Status != EBarState.Close) return;"), cGuard = cbX.IndexOf("if (Bars.CurrentBar == m_lastBar) return;"), cExit = cbX.IndexOf("exitBar();"), cSwing = cbX.IndexOf("advanceSwing();"), cDecide = cbX.IndexOf("if (pos == 0 && m_candBar == Bars.CurrentBar) decide();"), cFeed = cbX.IndexOf("feedCalibrator();");
			Check(cClose >= 0 && cGuard > cClose && cExit > cGuard && cSwing > cExit && cDecide > cSwing && cFeed > cDecide && cbX.Contains("if (m_armed && pos == 0 && m_prevPosition == 0) { exitDisarm(); m_armed = false; }"),
				"D10-4 12.2 LELX CalcBar: closed bars, bar guard, exitBar, safety net, swing state, decide when flat, calibrator last");
			string axX = Body(sX, "private void armExit(") ?? "";
			foreach (string g in new[] { "GxConfig.InitialStop = EInitialStop.EntryProvided;", "GxConfig.TargetMode = ETargetMode.SingleTarget;", "GxConfig.FinalTargetUnit = ETriggerUnit.RMultiple; GxConfig.FinalTargetValue = TargetR;",
				"GxConfig.FinalTargetUnit = ETriggerUnit.Points; GxConfig.FinalTargetValue = targetPts;", "GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;", "GxConfig.BreakEven = EBreakEven.Off;", "GxConfig.TrailMode = ETrailMode.None;",
				"GxConfig.SessionExit = ESessionExit.FlatBy;", "GxConfig.FlatByHHMM = flatByExchangeHhmm(-1);", "GxConfig.MaxHoldDays = 0;", "GxConfig.RollExit = ERollExit.FlattenBeforeSplice;", "GxConfig.ExitControl = ExitControl;",
				"GxConfig.ControlExitBarsM1 = ControlExitBarsM1; GxConfig.ControlExitBarsM5 = ControlExitBarsM5; GxConfig.ControlExitBarsM15 = ControlExitBarsM15;", "GxConfig.ControlExitBarsH1 = ControlExitBarsH1; GxConfig.ControlExitBarsD1 = ControlExitBarsD1;" })
				Check(axX.Contains(g), "D10-4 12.3 LELX GX config: " + g);
			Check(Regex.Matches(sX, @"EOrderAction\.").Count == 1 && sX.Contains("EOrderAction.Buy") && !sX.Contains("EOrderAction.SellShort") && !Regex.IsMatch(sX, @"EOrderAction\.Sell\b") && sX.Contains("private const bool BUY = true;"), "D10-4 12.0 LELX is long only: one Buy entry, no Sell or SellShort order of its own");
			Check(!sX.Contains("Enum.Parse") && !sX.Contains("GetProperty(\"") && !sX.Contains("GetField(\"") && !sX.Contains("StreamWriter") && !sX.Contains("ATCenterProxy"), "D10-4 LELX typed API only (no Enum.Parse, no reflection by name), per-line logs (no StreamWriter)");
			Check(!Regex.IsMatch(sX, @"^\s*(public |private |protected |internal )?static (?!readonly\b|class\b)[\w<>\[\],\.]+ \w+\s*(=[^>=]|;)", RegexOptions.Multiline), "D10-4 LELX has no static mutable field");
			string badX = sX.Split('\n').FirstOrDefault(l => l.Contains("logSkip(") && !l.Contains("skipDetail(") && !l.Contains("skip("));
			Check(badX == null, "D10-4 12.5 every LELX logSkip line ends with risk$/ct(..) rule(..) (skipDetail): " + badX);
			var keysX = Regex.Matches(sX, @"(?:logSkip\((?:[^""\n]*?, )?|noteSkip\()""([^""]+)""").Cast<Match>().Select(m => m.Groups[1].Value).Distinct().ToList();
			Check(keysX.Count >= 18 && keysX.All(k => !Regex.IsMatch(k, @"\d") || k == "profile stream not data1"), "D10-4 2.9 LELX skip keys have no digit except 'profile stream not data1' (" + string.Join(" | ", keysX) + ")");
			// §12.6 inputs: 15 shared + 4 order-flow + 7 own, each documented in header §17, native or typed
			Check(Regex.Matches(sX, @"\[Input\]").Count == 26, "D10-4 12.6 LELX declares the 15 shared, 4 order-flow and 7 own inputs");
			foreach (Match m in Regex.Matches(sX, @"\[Input\] public [\w\.]+ (\w+) \{"))
				Check(Regex.IsMatch(rawX, @"// Input: [^\n]*\b" + m.Groups[1].Value + @"\b"), "D10-4 12.6 LELX header §17 documents " + m.Groups[1].Value);
			Check(!Regex.IsMatch(sX, @"\[Input\] public (?!int |double |bool |ESizingMode |EExitControl |EFlowTickSource |_OrderFlow\.FlowQuality |_OrderFlow\.ResetMode |EDdrTarget )"), "D10-4 12.6 LELX: every input is a native type or a typed enum");
			foreach (string gone in new[] { "ProfitFactor", "MinDeltaRise", "AllowOutsideRth", "AllowAsia", "OneTradePerGlobexDay", "FlatMinutesBeforeClose", "TargetScanCount", "ProfileLookback", "HvnStrengthFloor", "TargetAtTouch" })
				Check(!Regex.IsMatch(sX, @"\b" + gone + @"\b"), "D10-4 12.6 LELX input removed: " + gone);
			string ctX = Body(sX, "public _DeltaDivRevFuturesLELX(object _ctx)") ?? "";
			Check(ctX.Contains("NoEntryMinutesBeforeFlat = 25;") && ctX.Contains("MaxEntriesPerSession = 0;") && ctX.Contains("TargetR = 2.0;") && ctX.Contains("ExitControl = EExitControl.None;")
				&& ctX.Contains("ControlExitBarsM1 = 30; ControlExitBarsM5 = 12; ControlExitBarsM15 = 8; ControlExitBarsH1 = 6; ControlExitBarsD1 = 5;") && ctX.Contains("FlowSource = EFlowTickSource.DataLoader;")
				&& ctX.Contains("MinFlowQuality = _OrderFlow.FlowQuality.Medium;") && ctX.Contains("CvdReset = _OrderFlow.ResetMode.Session;") && ctX.Contains("CalibSessions = 20;")
				&& ctX.Contains("PivotStrength = 3; EqualLowTicks = 1; DeltaRiseMult = 1.0; MaxEntryDistanceTicks = 8; StopBufferTicks = 1;") && ctX.Contains("RequireBullishClose = true;") && ctX.Contains("TargetMode = EDdrTarget.RMultiple;")
				&& ctX.Contains("AdvDataStream = DEFAULT_ADV_DATA_STREAM;") && sX.Contains("public const int DEFAULT_ADV_DATA_STREAM = 2;") && !crX.Contains("TargetR =") && !crX.Contains("PivotStrength ="),
				"D10-4 12.2 / 12.6 LELX defaults set in the constructor (not Create): 25 / 0 / 2.0 R / None / 30-12-8-6-5 / DataLoader / Medium / Session / 20 / 3-1-1.0-8-1 / true / RMultiple / Data2");
			// GX spec rev 1.4 §4.14.8 item 3 (tick-rounding Phase 3): the 8 root D-10 hosts round on TickGrid in the §4.14.4 order with the MinMove / PriceScale tick
			foreach (string h3 in new[] { "_AbsorptionRevFuturesLELX", "_AbsorptionRevFuturesSESX", "_DeltaDivRevFuturesLELX", "_DeltaDivRevFuturesSESX", "_POCPullbackLELX", "_POCPullbackSESX", "_StackedImblContLELX", "_StackedImblContSESX" })
			{
				string s3 = Src(h3 + ".Strategy.CS");
				bool ddr3 = h3.StartsWith("_DeltaDiv"), sic3 = h3.StartsWith("_StackedImbl");
				string pre3 = h3 == "_POCPullbackLELX" ? "" : "_POCPullbackLELX.";
				Check(!s3.Contains("tickSize()") && s3.Contains("double tick = orderTick();") && s3.Contains("mkt.Tick = orderTick();"), "TR3 " + h3 + ": every price and the GX market tick use orderTick() (MinMove / PriceScale), never tickSize()");
				Check(!s3.Contains("stopBeyondEntry(") && !s3.Contains("RoundAway(") && !Regex.IsMatch(s3, @"Math\.(Floor|Ceiling)\([^)]*\b1e-9\)\s*\*\s*tick"), "TR3 " + h3 + ": no local floor / ceiling stop rounding, no RoundAway, no sign-only stop check");
				int i3Entry = s3.IndexOf("double entry = ", StringComparison.Ordinal), i3Struct = s3.IndexOf("double structural = roundPx(EPriceRole.Stop, BUY, ", StringComparison.Ordinal),
					i3Ok1 = s3.IndexOf(pre3 + "stopOk(BUY, entry, structural, tick)", StringComparison.Ordinal), i3Wid = s3.IndexOf("double widened = roundPx(EPriceRole.Stop, BUY, " + pre3 + "widenStop(BUY, entry, structural, m_floorTicks, tick));", StringComparison.Ordinal),
					i3Ok2 = s3.IndexOf(pre3 + "stopOk(BUY, entry, widened, tick)", StringComparison.Ordinal), i3Size = s3.IndexOf("proposeSize(", i3Ok2 < 0 ? 0 : i3Ok2, StringComparison.Ordinal);
				Check(i3Entry >= 0 && i3Struct > i3Entry && i3Ok1 > i3Struct && i3Wid > i3Ok1 && i3Ok2 > i3Wid && i3Size > i3Ok2, "TR3 " + h3 + ": entry, rounded structural, StopOk, rounded widened, StopOk, then proposeSize (§4.14.4 steps 1-4, 6)");
				string entry3 = ddr3 ? "double entry = close;" : sic3 ? "double entry = arm == 1 ? roundPx(EPriceRole.StopEntry, BUY, Bars.Close[0]) : roundPx(EPriceRole.LimitEntry, BUY, " : "double entry = roundPx(EPriceRole.LimitEntry, BUY, ";
				Check(s3.Contains(entry3), "TR3 " + h3 + ": entry role (" + (ddr3 ? "market: no order price, the bar close" : sic3 ? "Arm A StopEntry, Arm B LimitEntry" : "LimitEntry") + ")");
				Check(Regex.Matches(s3, @"logSkip\(""stop wrong side"", " + Regex.Escape(pre3) + @"skipDetail\(BUY, entry, (structural|widened), ""(structural|widened)"", ").Count == 2, "TR3 " + h3 + ": both StopOk skips log the rounded stop with risk$/ct(..) rule(..)");
				Check(Regex.IsMatch(s3, @"""CFG "" \+ ID \+ "" " + h3 + @" side\([^\n]*\+ tickCfgFields\(\)"), "TR3 " + h3 + ": the CFG line carries tick(..) tickDp(..) (§4.14.7)");
				if (ddr3) Check(s3.Contains("level = roundPx(EPriceRole.Target, BUY, level);"), "TR3 " + h3 + ": the Structural target level rounds with the Target role (§4.14.4 step 5)");
				else Check(s3.Contains("riskPerContract(entry, roundPx(EPriceRole.Stop, BUY, " + pre3 + "widenStop(BUY, entry, structural, m_floorTicks, orderTick())), Bars.Info.BigPointValue);"), "TR3 " + h3 + ": riskNow is risk$/ct at the rounded widened stop");
			}
			// §12.4.3 decide steps 1-10 in order
			string dX = Body(sX, "private void decide()") ?? "";
			string[] orderX = { "LelxRules.stallOrLowerLow(", "_DeltaDivRevFuturesSESX.samePeriod(", "CumDelta(k)", "m_absDelta.Ready", "LelxRules.bullishDivergence(", "LelxRules.cvdRising(", "LelxRules.noChaseLong(", "LelxRules.bullishClose(",
				"if (!IsRth())", "if (!IsExist(2)) { logMissingData(\"Data2 daily\"); return; }", "ensureFloor();", "sessionEntryAllowed(entries, MaxEntriesPerSession)", "if (rollOn(1))", "if (entryCutoff()) return;",
				"LelxRules.ddrLeStructuralStop(", "stopOk(BUY, entry, structural, tick)", "\"point value missing\"", "ensureFloor();", "widenStop(BUY, entry, structural, m_floorTicks, tick)", "stopOk(BUY, entry, widened, tick)", "riskPerContract(entry, widened, pointValue)",
				"structuralLevel(entry, entry - widened, risk, out level)", "level = roundPx(EPriceRole.Target, BUY, level);", "targetPts = level - entry;", "if (RecalcPending) { noteSkip(\"flow recalc pending\"); return; }", "proposeSize(+1, entry, structural, widened)", "if (q < 1) return;", "m_le.Send(q);", "armExit(entry, structural, widened, q, targetPts);", "m_armed = true;" };
			int prevX = -1; string brokeX = null;
			foreach (string o in orderX) { int i = dX.IndexOf(o, prevX + 1, StringComparison.Ordinal); if (i < 0) { brokeX = o; break; } prevX = i; }
			Check(brokeX == null, "D10-4 12.4.3 LELX decide runs steps 1-10 in the spec order (first missing or out of order: " + brokeX + ")");
			Check(dX.Contains("_DeltaDivRevFuturesSESX.minDeltaFall(DeltaRiseMult, m_absDelta.Percentile(0.5))") && dX.Contains("CumDelta(prevAgo)") && dX.Contains("CumDelta(0)") && dX.Contains("Footprint(k), fpP = Footprint(prevAgo)"),
				"D10-4 12.4 LELX reads the host CVD from Data1 (Footprint / CumDelta) with the self-calibrated threshold (P-2)");
			Check(!sX.Contains("BarsOfData(2)") && !sX.Contains("DeltaType") && !rawX.Contains("Data2 cumulative delta") && !rawX.Contains("Data2 is not setup as a cumulative delta chart"), "D10-4 12.4.5 LELX has no Data2 delta chart read and no Data2-delta Error (P-5)");
			string fcX = Body(sX, "private void feedCalibrator()") ?? "";
			Check(fcX.Contains("if (!IsRth() || rollOn(1)) return;") && fcX.Contains("BarDelta(0)") && fcX.Contains("d.Quality > MinFlowQuality") && fcX.Contains("m_absDelta.Add(tradingDayKey(Bars.Time[0]), Math.Abs(d.Value));"), "D10-4 12.4.3 calibrator: |BarDelta(0)| of closed RTH non-roll bars at or better than MinFlowQuality");
			string slX = Body(sX, "private bool structuralLevel(") ?? "";
			Check(slX.Contains("if (m_streamBad)") && slX.Contains("PriorRthProfile()") && slX.Contains("priorProfileProblem(") && slX.Contains("levels.Add(prior.poc); levels.Add(prior.vah);") && slX.Contains("prior.hvns") && slX.Contains("levels.Add(dev.poc); levels.Add(dev.vah);") && !slX.Contains(".val")
				&& slX.Contains("LelxRules.structuralTargetLong(entry, riskDistance, TargetR, levels)") && slX.Contains("\"no target clears hurdle\""), "D10-4 12.3.1 Structural levels: usable prior POC / VAH / HVN peaks and today's RTH POC / VAH, above the entry");
			Check(!Regex.IsMatch(dX, "\"no target clears hurdle\"") && !sX.Contains("GetConfluenceTargets(") && !sX.Contains("trySelectTarget") && !sX.Contains("ExitCandidate") && !sX.Contains("LelxRules.MinProfit("),
				"D10-4 12.3.1 / P-10 the confluence scanner and the ProfitFactor hurdle are gone; 'no target clears hurdle' fires only in the Structural choice");
			foreach (string gone in new[] { "maintainProtection", "resendProtection", "clearTicket", "inFlatWindow", "sessionAllowsEntry", "blockedByDayLimit", "deltaStreamReady", "m_stopPrice", "m_targetPrice", "m_armBar", "m_seenLong", "m_data2Missing", "m_entryGlobexDate", "m_unconnectedWarned" })
				Check(!sX.Contains(gone), "D10-4 12.2 LELX member removed: " + gone);
			string ecX = Body(sX, "private bool entryCutoff()") ?? "";
			Check(ecX.Contains("if (!gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat)) return false;") && ecX.Contains("\"entry blocked: \" + gxEntryCutoffNote(-1, NoEntryMinutesBeforeFlat)") && ecX.Contains("noteSkip(\"entry window (flat-by)\");"),
				"D10-4 12.3 entry cutoff: gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat), a once-a-day Journal note, and noteSkip('entry window (flat-by)')");
			string cfX = Body(sX, "private void writeCfg()") ?? "";
			Check(cfX.Contains("\"CFG \" + ID + \" _DeltaDivRevFuturesLELX side(\"") && cfX.Contains("flow(on src=\" + FlowSource.ToString()") && cfX.Contains("\" gx(target=\"") && cfX.Contains("DeltaRiseMult=") && cfX.Contains("RequireBullishClose=") && cfX.Contains("EqualLowTicks="),
				"D10-4 12.5 one CFG DDRLE line with flow(..), gx(..) and every input");
			Check(rawX.Contains("// Rules version: D-10 spec rev 1.7 §12") && rawX.Contains("superseded by D-10 spec rev 1.7 §12") && Regex.Matches(rawX, @"// ## \d+\. ").Count == 22 && rawX.Contains("// Long only:")
				&& rawX.Contains("// Catalogue ID: none (owner variant of OF-05)") && rawX.Contains("Data2: daily, same symbol") && !sX.Contains("/// <summary>\n\t/// Delta divergence reversal long"),
				"D10-4 12.6 LELX 22-section research header (rules version rev 1.7 §12, long-only statement, Data2 daily, old design marked superseded)");
			Check(rawX.Contains("// <lelx-rules>") && rawX.Contains("// </lelx-rules>") && rawX.Contains("public static class LelxRules") && Regex.Matches(rawX, @"// <rb-pure>").Count == 1, "D10-4 12.0 LelxRules stays (LELX2 and VpHelperTests use it); the LE helpers sit in its one <rb-pure> region");
		}


		// -------- D-10 D10-3 (specs/d10-orderflow-strategies-spec.md §3, §4): Absorption and StackedImbl pairs, AbsRules, SicRules --------
		{
			double tk = 0.25;
			// §3.3 item 2: absorption gate (FlowQuality ints: Exact 0, High 1, Medium 2, Low 3, Unknown 4)
			Check(AbsR.absorptionCheck(true, false, 1, 1, 1) == 0 && AbsR.absorptionCheck(true, false, 1, 0, 1) == 0, "D10 3.3 absorption usable: available, final, value 1, quality <= High");
			Check(AbsR.absorptionCheck(false, false, double.NaN, 4, 1) == 1 && AbsR.absorptionCheck(true, true, 1, 1, 1) == 1 && AbsR.absorptionCheck(true, false, 1, 2, 1) == 1 && AbsR.absorptionCheck(true, false, 0, 2, 1) == 1,
				"D10 3.3 / 2.4 flow quality: Unavailable, Developing or worse than MinFlowQuality (checked before the value)");
			Check(AbsR.absorptionCheck(true, false, 0, 1, 1) == 2, "D10 3.3 / 3.5 value 0 is 'no absorption' (counted only)");
			Check(AbsR.volumeHigh(900, 850) && AbsR.volumeHigh(850, 850) && !AbsR.volumeHigh(849, 850) && !AbsR.volumeHigh(900, double.NaN), "D10 3.3 item 3 bar volume >= the VolPctl percentile; not ready -> false");
			// items 4-5: zone distance and entering side, both sides
			var lvA = new[] { 4990.0, 5003.0, 4998.5, 0.0, double.NaN };
			Check(AbsR.nearestLevel(4999.0, lvA) == 4998.5 && AbsR.nearestLevel(5004.0, lvA) == 5003.0 && double.IsNaN(AbsR.nearestLevel(5000, new double[0])) && double.IsNaN(AbsR.nearestLevel(5000, new[] { 0.0, double.NaN })),
				"D10 3.3 item 4 the nearest level to the absorption extreme (0 / NaN levels left out)");
			Check(AbsR.atZone(4999.0, 4998.0, 4, tk) && AbsR.atZone(4997.0, 4998.0, 4, tk) && !AbsR.atZone(4999.25, 4998.0, 4, tk) && !AbsR.atZone(4997.0, double.NaN, 4, tk) && AbsR.atZone(4998.0, 4998.0, 0, tk),
				"D10 3.3 item 4 |extreme - level| <= ZoneTicks x tick (either side of the level, both sides of the trade)");
			Check(AbsR.enteringZone(true, 5000.0, 4997.0, 4998.0) && !AbsR.enteringZone(true, 4998.0, 4997.0, 4998.0) && AbsR.enteringZone(false, 5000.0, 4997.0, 4998.0) && !AbsR.enteringZone(false, 5000.0, 4998.0, 4998.0),
				"D10 3.3 item 5 entering the zone: LE High[2] > level (from above); SE mirror Low[2] < level (from below)");
			Check(AbsR.absEntryPrice(true, 4998.0, 2, tk) == 4998.75 && AbsR.absEntryPrice(false, 5002.0, 2, tk) == 5001.25, "D10 3.4 limit at the band edge +/- 1 tick (LE above, SE below)");
			Check(AbsR.absStructuralStop(true, 4998.0, 1, tk) == 4997.75 && AbsR.absStructuralStop(false, 5002.0, 1, tk) == 5002.25, "D10 3.4 structural stop beyond the absorption extreme (LE below, SE above)");
			Check(Ppb.widenStop(true, 4998.75, 4997.75, 14, tk) == 4995.25 && Ppb.widenStop(false, 5001.25, 5002.25, 14, tk) == 5004.75, "D10 2.6 Absorption stops widened to the floor on both sides");
			Check(AbsR.absZoneBroken(true, 4997.75, 5000, 4998.0) && !AbsR.absZoneBroken(true, 4998.0, 5000, 4998.0) && AbsR.absZoneBroken(false, 4990, 5002.25, 5002.0) && !AbsR.absZoneBroken(false, 4990, 5002.0, 5002.0),
				"D10 3.4 zone broken: a trade beyond the absorption extreme (LE below the low, SE above the high)");
			Check(AbsR.restWindowOpen(1, 3, false, false) && AbsR.restWindowOpen(2, 3, false, false) && !AbsR.restWindowOpen(3, 3, false, false) && !AbsR.restWindowOpen(1, 3, true, false) && !AbsR.restWindowOpen(1, 3, false, true),
				"D10 2.8 item 3 window open: sent bars < validity, setup valid, before the cutoff");
			Check(AbsR.absInputProblem(2, 2.0, 1, 0.9, 4, 3, 1, 2.0, 2, 20) == null && AbsR.absInputProblem(1, 1, 0, 0.5, 0, 1, 0, 0.5, 0, 5) == null && AbsR.absInputProblem(1, 1, 0, 0.999, 0, 1, 0, 0.5, 0, 5) == null,
				"D10 3.6 decided defaults and range edges are in range");
			Check(AbsR.absInputProblem(0, 2, 1, 0.9, 4, 3, 1, 2, 2, 20) != null && AbsR.absInputProblem(2, 0.9, 1, 0.9, 4, 3, 1, 2, 2, 20) != null && AbsR.absInputProblem(2, 2, -1, 0.9, 4, 3, 1, 2, 2, 20) != null
				&& AbsR.absInputProblem(2, 2, 1, 0.49, 4, 3, 1, 2, 2, 20) != null && AbsR.absInputProblem(2, 2, 1, 1.0, 4, 3, 1, 2, 2, 20) != null && AbsR.absInputProblem(2, 2, 1, 0.9, -1, 3, 1, 2, 2, 20) != null
				&& AbsR.absInputProblem(2, 2, 1, 0.9, 4, 0, 1, 2, 2, 20) != null && AbsR.absInputProblem(2, 2, 1, 0.9, 4, 3, -1, 2, 2, 20) != null && AbsR.absInputProblem(2, 2, 1, 0.9, 4, 3, 1, 0, 2, 20) != null
				&& AbsR.absInputProblem(2, 2, 1, 0.9, 4, 3, 1, 2, -1, 20) != null && AbsR.absInputProblem(2, 2, 1, 0.9, 4, 3, 1, 2, 2, 4) != null, "D10 3.6 each out-of-range input is reported");
			Check(AbsR.absInputProblem(2, 2, 1, 90, 4, 3, 1, 2, 2, 20) != null && AbsR.absInputProblem(2, 2, 1, 99.9, 4, 3, 1, 2, 2, 20) != null, "D10 3.6 VolPctl is a 0 to 1 fraction: the old 90 / 99.9 percent values are refused");

			// §4.2: stack zone selection (LE needs a buy run: the lowest; SE the highest sell run)
			var runs = new System.Collections.Generic.List<double[]> { new[] { 5001.0, 5001.5, 3, 1 }, new[] { 4999.0, 4999.75, 4, 1 }, new[] { 5003.0, 5003.5, 3, -1 }, new[] { 5004.0, 5004.75, 3, -1 } };
			double zl, zh;
			Check(SicR.stackZone(true, runs, out zl, out zh) && zl == 4999.0 && zh == 4999.75, "D10 4.2 LE zone: the lowest buy run");
			Check(SicR.stackZone(false, runs, out zl, out zh) && zl == 5004.0 && zh == 5004.75, "D10 4.2 SE zone: the highest sell run");
			Check(!SicR.stackZone(true, new System.Collections.Generic.List<double[]> { new[] { 5003.0, 5003.5, 3, -1 } }, out zl, out zh) && !SicR.stackZone(false, new System.Collections.Generic.List<double[]> { new[] { 5001.0, 5001.5, 3, 1 } }, out zl, out zh)
				&& !SicR.stackZone(true, null, out zl, out zh), "D10 4.2 a bar with only sell runs creates nothing for LE (and only buy runs nothing for SE)");
			// Fresh / Active replacement
			Check(SicR.zoneFresh(false, false, 0, false) && !SicR.zoneFresh(true, false, 0, false) && !SicR.zoneFresh(false, true, 0, false) && !SicR.zoneFresh(false, false, 1, false) && !SicR.zoneFresh(false, false, 0, true),
				"D10 4.2 item 4 only an untouched, not-away, no-inside, no-order zone is Fresh (replaceable)");
			Check(SicR.zoneTouched(true, 5000.0, 5003, 4999.0, 5000.0) && !SicR.zoneTouched(true, 5000.25, 5003, 4999.0, 5000.0) && SicR.zoneTouched(false, 4990, 4999.0, 4999.0, 5000.0) && !SicR.zoneTouched(false, 4990, 4998.75, 4999.0, 5000.0),
				"D10 4.2 touch: LE Low <= zHi; SE High >= zLo");
			Check(SicR.zoneBroken(true, 4998.75, 5001, 4999.0, 5000.0) && !SicR.zoneBroken(true, 4999.0, 5001, 4999.0, 5000.0) && SicR.zoneBroken(false, 4990, 5000.25, 4999.0, 5000.0) && !SicR.zoneBroken(false, 4990, 5000.0, 4999.0, 5000.0),
				"D10 4.2 item 5 broken: LE below zLo, SE above zHi");
			Check(SicR.insideBar(4999.5, 5003, 4999.0, 5000.0) && SicR.insideBar(4995, 4999.0, 4999.0, 5000.0) && !SicR.insideBar(5000.25, 5003, 4999.0, 5000.0) && !SicR.insideBar(4990, 4998.75, 4999.0, 5000.0),
				"D10 4.3 inside bar = overlap with the zone (a wick into the zone counts; §10 D8)");
			Check(SicR.testGeometry(true, 4999.5, 5003, 4999.0, 5000.0) && !SicR.testGeometry(true, 4998.75, 5003, 4999.0, 5000.0) && !SicR.testGeometry(true, 5000.25, 5003, 4999.0, 5000.0)
				&& SicR.testGeometry(false, 4990, 4999.5, 4999.0, 5000.0) && !SicR.testGeometry(false, 4990, 5000.25, 4999.0, 5000.0), "D10 4.3 Arm A test bar: LE zLo <= Low <= zHi; SE zLo <= High <= zHi");
			Check(SicR.closeWithSide(true, 5000, 5000.25) && !SicR.closeWithSide(true, 5000, 5000) && SicR.closeWithSide(false, 5000, 4999.75) && !SicR.closeWithSide(false, 5000, 5000), "D10 4.3 bullish (LE) / bearish (SE) close");
			// away flag with a per-bar ATR (ATR 0 never latches)
			Check(SicR.awayHit(true, 5002.0, 4999, 4999.0, 5000.0, 1.0, 2.0) && !SicR.awayHit(true, 5001.75, 4999, 4999.0, 5000.0, 1.0, 2.0) && !SicR.awayHit(true, 5010.0, 4999, 4999.0, 5000.0, 1.0, 0)
				&& SicR.awayHit(false, 5001, 4997.0, 4999.0, 5000.0, 1.0, 2.0) && !SicR.awayHit(false, 5001, 4997.25, 4999.0, 5000.0, 1.0, 2.0), "D10 4.3 away flag: AwayAtr x ATR of the excursion bar beyond the zone; skipped while ATR == 0");
			// zone life, validity, mid, stop, anchor, arm switch
			Check(!SicR.zoneExpired(36, 36) && SicR.zoneExpired(37, 36), "D10 4.2 item 3 zone expires when bars since c > ZoneMaxBars");
			Check(SicR.orderValidity(3, 36, 1) == 3 && SicR.orderValidity(3, 36, 35) == 2 && SicR.orderValidity(3, 36, 36) == 1 && SicR.orderValidity(3, 36, 37) == 0, "D10 4.3 validity = min(EntryValidBars, remaining zone life)");
			Check(SicR.midZone(true, 4999.0, 5000.0, tk) == 4999.5 && SicR.midZone(false, 4999.0, 5000.0, tk) == 4999.5
				&& SicR.midZone(true, 4999.0, 4999.5, tk) == 4999.25 && SicR.midZone(false, 4999.0, 4999.5, tk) == 4999.25, "D10 4.3 Arm B mid-zone on a tick (even-tick zone): both sides the same");
			Check(SicR.midZone(true, 4999.0, 5000.25, tk) == 4999.75 && SicR.midZone(false, 4999.0, 5000.25, tk) == 4999.5, "D10 4.3 rev 1.6 Arm B mid-zone, 5-tick zone: LE 4999.75, SE 4999.5");
			// rev 1.6 §4.3: odd-tick zone -> half-tick middle; LE rounds up (toward zHi), SE rounds down (toward zLo)
			Check(SicR.midZone(true, 4999.0, 4999.75, tk) == 4999.5 && SicR.midZone(true, 4999.0, 4999.25, tk) == 4999.25, "D10 4.3 rev 1.6 Arm B mid-zone, odd-tick zone, LE: half tick rounds up");
			Check(SicR.midZone(false, 4999.0, 4999.75, tk) == 4999.25 && SicR.midZone(false, 4999.0, 4999.25, tk) == 4999.0, "D10 4.3 rev 1.6 Arm B mid-zone, odd-tick zone, SE: half tick rounds down (mirror of LE)");
			Check(SicR.midZone(true, -5.0, -4.75, tk) == -4.75 && SicR.midZone(false, -5.0, -4.75, tk) == -5.0, "D10 4.3 rev 1.6 Arm B mid-zone: up / down hold for negative prices");
			Check(SicR.sicStructuralStop(true, 4999.0, 5000.0, 2, tk) == 4998.5 && SicR.sicStructuralStop(false, 4999.0, 5000.0, 2, tk) == 5000.5, "D10 4.4 structural stop: LE zLo - buffer, SE zHi + buffer");
			Check(SicR.sicAnchor(100, 0) == 200 && SicR.sicAnchor(100, 1) == 201 && SicR.sicAnchor(101, 0) == 202, "D10 2.8 item 1 SIC anchor = c x 2 + arm id");
			Check(SicR.armAllowed(0, 1) && SicR.armAllowed(0, 2) && SicR.armAllowed(1, 1) && !SicR.armAllowed(1, 2) && SicR.armAllowed(2, 2) && !SicR.armAllowed(2, 1), "D10 4.6 EntryArm Both / ReturnTest / InsideTest");
			// stackStep sequencing (LE zone 4999-5000; SE mirror zone 5000-5001)
			{
				bool away = false; int ins = 0; bool nws, nab;
				// Arm B: consecutive inside count, reset by a non-inside bar
				Check(SicR.stackStep(true, 0, false, false, 5001, 5002, 4999.5, 5001.5, 4999, 5000, 5.0, 1.0, 2, ref away, ref ins, out nws, out nab) == 0 && ins == 1 && nab, "D10 4.3 Arm B: first inside bar counts 1 (test geometry without away)");
				Check(SicR.stackStep(true, 0, false, false, 5001, 5001.5, 5000.25, 5001, 4999, 5000, 5.0, 1.0, 2, ref away, ref ins, out nws, out nab) == 0 && ins == 0, "D10 4.3 Arm B: a bar not inside resets the count");
				SicR.stackStep(true, 0, false, false, 5001, 5001.5, 4999.75, 5001, 4999, 5000, 5.0, 1.0, 2, ref away, ref ins, out nws, out nab);
				Check(SicR.stackStep(true, 0, false, false, 5001, 5001.5, 4999.5, 5001, 4999, 5000, 5.0, 1.0, 2, ref away, ref ins, out nws, out nab) == 2 && ins == 2, "D10 4.3 Arm B places on the TestBarIndex-th consecutive inside bar");
				Check(SicR.stackStep(true, 0, false, true, 5001, 5001.5, 4999.5, 5001, 4999, 5000, 5.0, 1.0, 3, ref away, ref ins, out nws, out nab) == 0 && ins == 3, "D10 4.3 Arm B fires at most once per zone (count only equals the index once; armBUsed)");
				Check(SicR.stackStep(true, 2, false, false, 5001, 5001.5, 4999.5, 5001, 4999, 5000, 5.0, 1.0, 4, ref away, ref ins, out nws, out nab) == 2, "D10 4.3 InsideTest arm places Arm B");
				// away: latched by the excursion bar; the same bar cannot be its own test; count frozen after away
				away = false; ins = 1;
				Check(SicR.stackStep(true, 0, false, false, 5000, 5002.5, 4999.5, 5002, 4999, 5000, 2.0, 1.0, 3, ref away, ref ins, out nws, out nab) == 0 && away && ins == 2, "D10 4.3 the away flag is set after Arm A / B on its own bar (Arm A uses the flag as it stood before)");
				Check(SicR.stackStep(true, 0, false, false, 5001, 5001.5, 4999.5, 5001.25, 4999, 5000, 2.0, 1.0, 3, ref away, ref ins, out nws, out nab) == 1 && ins == 2, "D10 4.3 Arm A: away set, test bar, bullish close -> Arm A; the inside count is frozen");
				Check(SicR.stackStep(true, 0, false, false, 5001, 5001.5, 4999.5, 5000.75, 4999, 5000, 2.0, 1.0, 3, ref away, ref ins, out nws, out nab) == 0 && nws, "D10 4.3 Arm A: a test bar that is not bullish waits (test bar not bullish)");
				Check(SicR.stackStep(true, 0, true, false, 5001, 5001.5, 4999.5, 5001.25, 4999, 5000, 2.0, 1.0, 3, ref away, ref ins, out nws, out nab) == 0 && SicR.stackStep(true, 2, false, false, 5001, 5001.5, 4999.5, 5001.25, 4999, 5000, 2.0, 1.0, 3, ref away, ref ins, out nws, out nab) == 0,
					"D10 4.3 Arm A at most one order per zone, and not under InsideTest");
				Check(SicR.stackStep(true, 0, false, false, 5001, 5001.5, 4998.75, 5001.25, 4999, 5000, 2.0, 1.0, 3, ref away, ref ins, out nws, out nab) == -1, "D10 4.3 step 1: a break stops the evaluation");
				away = false; ins = 0;
				SicR.stackStep(true, 0, false, false, 5000, 5100, 5000.5, 5050, 4999, 5000, 0, 1.0, 3, ref away, ref ins, out nws, out nab);
				Check(!away, "D10 4.3 ATR 0: the away test is skipped (no latch)");
				// SE mirror
				away = false; ins = 0;
				SicR.stackStep(false, 0, false, false, 5000, 5000.5, 4999, 4999.5, 5000, 5001, 2.0, 1.0, 2, ref away, ref ins, out nws, out nab);
				Check(SicR.stackStep(false, 0, false, false, 5000, 5000.75, 4999, 4999.5, 5000, 5001, 2.0, 1.0, 2, ref away, ref ins, out nws, out nab) == 2, "D10 4.3 SE Arm B mirror");
				away = false; ins = 0;
				SicR.stackStep(false, 0, false, false, 5000, 5000.5, 4997.5, 4998, 5000, 5001, 2.0, 1.0, 3, ref away, ref ins, out nws, out nab);
				Check(away && SicR.stackStep(false, 0, false, false, 5000, 5000.5, 4998, 4999.5, 5000, 5001, 2.0, 1.0, 3, ref away, ref ins, out nws, out nab) == 1, "D10 4.3 SE Arm A mirror (away below zLo, bearish test at the zone)");
				Check(SicR.stackStep(false, 0, false, false, 5000, 5001.25, 4998, 4999.5, 5000, 5001, 2.0, 1.0, 3, ref away, ref ins, out nws, out nab) == -1, "D10 4.3 SE break above zHi");
			}
			Check(SicR.sicInputProblem(3.0, 3, 0.7, 1.0, 2, 36, 3, 2, 2.0, 2, 20) == null && SicR.sicInputProblem(3.0, 3, 0.0, 0.1, 3, 1, 1, 0, 0.5, 0, 5) == null && SicR.sicInputProblem(3.0, 3, 0.99, 0.1, 3, 1, 1, 0, 0.5, 0, 5) == null,
				"D10 4.6 decided defaults and range edges are in range");
			Check(SicR.sicInputProblem(2.9, 3, 0.7, 1, 2, 36, 3, 2, 2, 2, 20) != null && SicR.sicInputProblem(3, 2, 0.7, 1, 2, 36, 3, 2, 2, 2, 20) != null && SicR.sicInputProblem(3, 3, 0.995, 1, 2, 36, 3, 2, 2, 2, 20) != null
				&& SicR.sicInputProblem(3, 3, 0.7, 0, 2, 36, 3, 2, 2, 2, 20) != null && SicR.sicInputProblem(3, 3, 0.7, 1, 1, 36, 3, 2, 2, 2, 20) != null && SicR.sicInputProblem(3, 3, 0.7, 1, 4, 36, 3, 2, 2, 2, 20) != null
				&& SicR.sicInputProblem(3, 3, 0.7, 1, 2, 0, 3, 2, 2, 2, 20) != null && SicR.sicInputProblem(3, 3, 0.7, 1, 2, 36, 0, 2, 2, 2, 20) != null && SicR.sicInputProblem(3, 3, 0.7, 1, 2, 36, 3, -1, 2, 2, 20) != null
				&& SicR.sicInputProblem(3, 3, 0.7, 1, 2, 36, 3, 2, 0, 2, 20) != null && SicR.sicInputProblem(3, 3, 0.7, 1, 2, 36, 3, 2, 2, -1, 20) != null && SicR.sicInputProblem(3, 3, 0.7, 1, 2, 36, 3, 2, 2, 2, 4) != null,
				"D10 4.6 each out-of-range input is reported");

			// host source rules, both pairs
			foreach (string f in new[] { "_AbsorptionRevFuturesLELX.Strategy.CS", "_AbsorptionRevFuturesSESX.Strategy.CS", "_StackedImblContLELX.Strategy.CS", "_StackedImblContSESX.Strategy.CS" })
			{
				bool le = f.Contains("LELX"), ab = f.StartsWith("_Absorption");
				string id = (ab ? "ABS" : "SIC") + (le ? "LE" : "SE");
				string raw = File.ReadAllText(Path.Combine(s_root, f)), s = Src(f);
				Check(Regex.IsMatch(s, @"\[IOGMode\(IOGMode\.Disabled\)\]\s*public class _(AbsorptionRevFutures|StackedImblCont)(LELX|SESX) : _VolumeProfileFuturesBase"), "D10 2.2 " + f + " IOG disabled, base kept");
				Check(!raw.Contains("Entry: none (placeholder)") && raw.Contains("// Implementation: D10-3; this file trades"), "D10 3 / 4 " + f + " is no longer a placeholder");
				Check(s.Contains("private const string ID = \"" + id + "\";") && s.Contains("private const bool BUY = " + (le ? "true" : "false") + ";"), "D10 " + f + " side and ID");
				string create = Body(s, "override void Create()") ?? "";
				string act = "EOrderAction." + (le ? "Buy" : "SellShort");
				Check(create.Contains("OrderFlowEnabled = true;") && create.Contains("createGxOrders();") && create.Contains("RollDetection = ERollDetection.Table;")
					&& (ab ? create.Contains("OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, ID, " + act + "))")
						: create.Contains("OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, ID + \"A\", " + act + "))") && create.Contains("OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, ID + \"B\", " + act + "))")),
					"D10 2.2 / 3.4 / 4.3 " + f + " Create: order flow on, entry orders (limit; SIC: Arm A stop, Arm B limit)");
				string start = Body(s, "override void StartCalc()") ?? "";
				int iIn = start.IndexOf(ab ? "absInputProblem(" : "sicInputProblem("), iSz = start.IndexOf("sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream))"),
					iTs = start.IndexOf("FlowTickSource = FlowSource;"), iRm = start.IndexOf("FlowCfg.ResetMode = CvdReset;"), iOwn = start.IndexOf("DevelopingSource = EDevelopingSource.Own;"),
					iRoll = start.IndexOf("if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;"), iBs3 = start.IndexOf("base.StartCalc();");
				Check(iIn >= 0 && iSz > iIn && iTs > iSz && iRm > iTs && iRoll > iRm && iBs3 > iRoll && (ab ? iOwn > iRm && iOwn < iRoll && start.Contains("OwnProfileWindow = EOwnProfileWindow.Rth;") : iOwn < 0) && !start.Contains("NeedsDaily"),
					"D10 2.2 " + f + " StartCalc order: inputs, sizer, flow source, CVD reset, Own RTH profile (Absorption only), roll, base.StartCalc; no M-DAILY");
				Check(start.Contains("m_lastBar = -1;") && start.Contains("m_resting.On = false; m_resting.Filled = false; m_resting.FillAnchor = 0; m_resting.SeenEntries = 0; m_resting.PrevPosition = 0;")
					&& start.Contains(ab ? "m_absVol = new _OrderFlow.SessionPercentile(CalibSessions);" : "m_levelVol = new _OrderFlow.SessionPercentile(CalibSessions);") && (ab || start.Contains("m_zLive = false;")), "D10 2.2 step 7 " + f + " calibrator, zone and the five RestingEntry fields reset");
				Check(s.Contains("MaxEntriesPerSession = 2;") && s.Contains("TargetR = 2.0;") && s.Contains("AdvDataStream = 2;") && s.Contains("MinFlowQuality = _OrderFlow.FlowQuality.High;") && s.Contains("CalibSessions = 20;") && s.Contains("NoEntryMinutesBeforeFlat = 25;")
					&& (ab ? s.Contains("EdgeTicks = 2; AbsorbVolMult = 2.0; HoldTicks = 1;") && s.Contains("VolPctl = 0.9; ZoneTicks = 4; EntryValidBars = 3;") && s.Contains("StopBufferTicks = 1;")
						: s.Contains("Ratio = 3.0; MinStack = 3; LevelVolPctl = 0.7;") && s.Contains("EntryArm = _StackedImblContLELX.EStackArm.Both;") && s.Contains("AwayAtr = 1.0; TestBarIndex = 2;") && s.Contains("ZoneMaxBars = 36; EntryValidBars = 3; StopBufferTicks = 2;")),
					"D10 3.6 / 4.6 / 2.11 " + f + " decided defaults (D3, D5, D7, D8, D9, D11)");
				string calc = Body(s, "override void CalcBar()") ?? "";
				Check(FirstStatement(calc) == "base.CalcBar()" && calc.IndexOf("if (Bars.Status != EBarState.Close) return;") < calc.IndexOf("m_lastBar = Bars.CurrentBar;") && calc.IndexOf("m_lastBar = Bars.CurrentBar;") < calc.IndexOf("exitBar();")
					&& calc.IndexOf("exitBar();") < calc.IndexOf("writeCfg();") && calc.IndexOf("decide();") > calc.IndexOf("writeCfg();") && calc.IndexOf("feedCalibrator();") > calc.IndexOf("decide();")
					&& (ab || (calc.IndexOf("advanceZone();") > calc.IndexOf("writeCfg();") && calc.IndexOf("createZone();") > calc.IndexOf("advanceZone();") && calc.IndexOf("decide();") > calc.IndexOf("createZone();"))),
					"D10 2.2 " + f + " CalcBar: base, closed bar, once per bar, exitBar, CFG, state, decision (flat), calibrator fed after evaluation");
				string feed = Body(s, "private void feedCalibrator()") ?? "";
				Check(feed.Contains("if (!IsRth() || rollOn(1)) return;") && feed.Contains("tradingDayKey(Bars.Time[0])") && (ab ? feed.Contains("Bars.Ticks[0]") : feed.Contains("fp.Rows()") && feed.Contains("fp.HasLadder")),
					"D10 2.5 " + f + " calibrator: closed RTH bars only, never on a roll bar, keyed by tradingDayKey");
				string dec = Body(s, "private void decide()") ?? "";
				Check(dec.Contains("m_resting.Step(m_restAnchor,") && dec.Contains("if (RecalcPending) { noteSkip(\"flow recalc pending\"); return; }") && dec.Contains("exitDisarm();") && dec.Contains("noteSkip(\"order pending\")") && dec.Contains("m_restSent++;"),
					"D10 2.8 " + f + " RestingEntry step with the setup anchor, RecalcPending pause (not a sent bar), exitDisarm on an unfilled end, order pending");
				string look = Body(s, "private void lookForSetup()") ?? "";
				Check(look.IndexOf("m_resting.On = true;") > look.IndexOf("proposeSize(BUY ? 1 : -1, entry, structural, widened)") && look.IndexOf("entryCutoff()") < look.IndexOf("proposeSize(") && look.IndexOf("if (RecalcPending)") < look.IndexOf("proposeSize(")
					&& look.Contains("if (q < 1) return;") && look.IndexOf("armExit(entry, structural, q") > look.IndexOf("m_resting.On = true;"), "D10 2.8 item 4 / 2.6 " + f + ": cutoff and recalc before sizing; send, On = true, exitPlan");
				Check(ab ? look.Contains("m_restAnchor = Bars.CurrentBar - 1;") : look.Contains("m_restAnchor = sicAnchor(m_zC, arm == 1 ? 0 : 1);") || look.Contains("_StackedImblContLELX.sicAnchor(m_zC, arm == 1 ? 0 : 1)"), "D10 2.8 item 1 " + f + " anchor");
				Check(!Regex.IsMatch(s, @"q\s*=\s*1;|Math\.Max\(1,|MaxContracts|capByNotional|MaximumEquityPerPosPercent|riskBasedPositionSize") && !s.Contains("applyCostFloor") && !s.Contains(".crossesRoll"), "D10 2.6 " + f + ": #159 sizer only, no cap, applyCostFloor untouched, never prior.crossesRoll");
				string arm = Body(s, "private void armExit(") ?? "";
				Check(arm.Contains("EInitialStop.EntryProvided") && arm.Contains("ETargetMode.SingleTarget") && arm.Contains("ETriggerUnit.RMultiple") && arm.Contains("FinalTargetValue = TargetR") && arm.Contains("EBreakEven.Off") && arm.Contains("ETrailMode.None")
					&& arm.Contains("ESessionExit.FlatBy") && arm.Contains("flatByExchangeHhmm(-1)") && arm.Contains("ERollExit.FlattenBeforeSplice") && arm.Contains("GxConfig.ExitControl = ExitControl;") && arm.Contains("exitPlan(BUY, entry, structural, q, market(structural), "),
					"D10 2.7 " + f + " GX: EntryProvided stop, single R target, no BE / trail, flat-by, roll flatten, control arm");
				string[] keys = ab ? new[] { "volume below percentile", "no zone level", "not entering zone", "zone broken", "limit expired", "prior profile crosses roll", "flow quality", "warm-up", "not RTH", "session entry limit" }
					: new[] { "zone broken", "zone expired", "no away move", "limit expired", "flow quality", "warm-up", "not RTH", "session entry limit" };
				foreach (string key in keys)
					Check(s.Contains("logSkip(\"" + key + "\"") || s.Contains("\"" + key + "\","), "D10 3.5 / 4.5 / 2.9 " + f + " skip key '" + key + "'");
				foreach (string nk in ab ? new[] { "no absorption", "order pending" } : new[] { "no stack", "order pending", "zone replaced", "zone active" })
					Check(s.Contains("noteSkip(\"" + nk + "\")") && !s.Contains("logSkip(\"" + nk + "\""), "D10 3.5 / 4.5 " + f + " '" + nk + "' is counted only (noteSkip)");
				if (!ab) Check(s.Contains(le ? "\"test bar not bullish\"" : "\"test bar not bearish\""), "D10 4.5 " + f + " test bar key for its side");
				foreach (Match m in Regex.Matches(s, @"\[Input\] public [\w\.]+ (\w+) \{"))
					Check(Regex.IsMatch(raw, @"// Input: [^\n]*\b" + m.Groups[1].Value + @"\b"), "D10 2.1 " + f + " header §17 documents " + m.Groups[1].Value);
				Check(!Regex.IsMatch(s, @"\[Input\] public (?!int |double |bool |ESizingMode |EExitControl |EFlowTickSource |_OrderFlow\.FlowQuality |_OrderFlow\.ResetMode |_StackedImblContLELX\.EStackArm )"), "D10 2.11 " + f + ": every input is a native type or a typed enum");
				Check(Regex.Matches(s, @"\[Input\]").Count == (ab ? 26 : 28), "D10 2.11 " + f + " declares the 15 shared, 4 order-flow and the strategy inputs");
			}
			Check(Src("_StackedImblContLELX.Strategy.CS").Contains("public enum EStackArm { Both = 0, ReturnTest = 1, InsideTest = 2 }"), "D10 4.6 EStackArm nested enum with explicit member values");
			string absAll = Src("_AbsorptionRevFuturesLELX.Strategy.CS");
			string zl2 = Body(absAll, "private List<double> zoneLevels(") ?? "";
			Check(zl2.Contains("PriorRthProfile()") && zl2.Contains("profileCrossesRoll(prior)") && zl2.Contains("prior.poc") && zl2.Contains("prior.vah") && zl2.Contains("prior.val") && zl2.Contains("prior.hvns")
				&& zl2.Contains("if (Vwap1Active) levels.Add(CurrentVwap1);") && zl2.Contains("if (Vwap2Active && CurrentVwap2Stream == 3) levels.Add(CurrentVwap2);") && !zl2.Contains("DevelopingExtra"), "D10 3.2 Absorption level set: usable prior POC / VAH / VAL / HVN, VWAP slot 1, slot 2 on Data3 only");
			foreach (string rf in new string[] { "_AbsorptionRevFuturesLELX.Strategy.CS", "_AbsorptionRevFuturesSESX.Strategy.CS", "_StackedImblContLELX.Strategy.CS", "_StackedImblContSESX.Strategy.CS" })
			{
				string rs = Src(rf);
				Check(rs.Contains("if (rollOn(1)) { logSkip(\"roll day\", _POCPullbackLELX.skipDetail(\"Data1 is on a roll: no entry\", double.NaN, \"RollDetection=\" + RollDetectionText(RollDetection))); return; }") && !rs.Contains("rollSkip()"),
					"A-8 " + rf + " roll day skip detail ends with risk$/ct(NA) rule(RollDetection=<mode>)");
			}
			string absLook = Body(absAll, "private void lookForSetup()") ?? "";
			string[] absOrder = { "ensureFloor()", "sessionEntryAllowed(", "rollOn(1)", "Absorption(1, BUY ? _OrderFlow.Side.Sell : _OrderFlow.Side.Buy, EdgeTicks, AbsorbVolMult, HoldTicks)", "m_absVol.Ready", "Bars.Ticks[1]", "zoneLevels(", "atZone(", "enteringZone(BUY, Bars.High[2], Bars.Low[2], level)", "IsRth()", "entryCutoff()", "absEntryPrice(", "absStructuralStop(", "widenStop(", "RecalcPending", "proposeSize(" };
			int atA = -1; bool okA = true; string missA = "";
			foreach (string o in absOrder) { int i3 = absLook.IndexOf(o, atA + 1, StringComparison.Ordinal); if (i3 < 0) { okA = false; missA = o; break; } atA = i3; }
			Check(okA, "D10 3.3 / 3.4 Absorption decision order (floor, entries, roll, absorption at ago 1, warm-up, volume, levels, zone, entering, RTH, cutoff, prices, widen, recalc, size) " + missA);
			// SE == LE mirrors (only side flag, order action, ID, class and the pure-rule owner differ)
			Func<string, string> strip = text => string.Join("\n", text.Split('\n').Select(l => { int i = l.IndexOf("//"); return i >= 0 ? l.Substring(0, i) : l; }));
			Func<string, string> code = tx => Regex.Replace(tx.Substring(Math.Max(0, tx.IndexOf("[IOGMode("))), @"\s+", " ");
			foreach (var pair in new[] { new[] { "_AbsorptionRevFuturesLELX", "_AbsorptionRevFuturesSESX", "ABS" }, new[] { "_StackedImblContLELX", "_StackedImblContSESX", "SIC" } })
			{
				string leRaw = File.ReadAllText(Path.Combine(s_root, pair[0] + ".Strategy.CS")), seRaw = File.ReadAllText(Path.Combine(s_root, pair[1] + ".Strategy.CS"));
				int a0 = leRaw.IndexOf("// <rb-pure>"), a1 = leRaw.IndexOf("// </rb-pure>");
				string leNoPure = strip(a0 >= 0 && a1 > a0 ? leRaw.Remove(a0, a1 - a0 + "// </rb-pure>".Length) : leRaw);
				leNoPure = Regex.Replace(leNoPure, @"public enum EStackArm \{[^}]*\}", "");
				string normLe = leNoPure.Replace(pair[0], "XX").Replace(pair[2] + "LE", pair[2] + "XX").Replace("EOrderAction.Buy", "EOrderAction.ACT").Replace("BUY = true", "BUY = X");
				string normSe = strip(seRaw).Replace(pair[0] + ".", "").Replace(pair[1], "XX").Replace(pair[2] + "SE", pair[2] + "XX").Replace("EOrderAction.SellShort", "EOrderAction.ACT").Replace("BUY = false", "BUY = X")
					.Replace("\"test bar not bullish\" : \"test bar not bearish\"", "TB").Replace("XX.EStackArm", "EStackArm");
				normLe = normLe.Replace("\"test bar not bullish\" : \"test bar not bearish\"", "TB").Replace("XX.EStackArm", "EStackArm");
				Check(code(normLe).Replace("{ { ", "{ ").Replace("{  ", "{ ") == code(normSe).Replace("{ { ", "{ ").Replace("{  ", "{ "), "D10 2.7 " + pair[1] + " code is the exact mirror of " + pair[0]);
			}
			// all seven D-10 files are implemented now
			foreach (string f in d10All)
				Check(!File.ReadAllText(Path.Combine(s_root, f)).Contains("Entry: none (placeholder)") && !Src(f).Contains("StartCalc - Entry: none (placeholder)"), "RB-46 / D-10 " + f + " implemented (no placeholder left)");
		}


		// -------- Ettienne 2026-12-16 (voice call): D-10 roots, a symbol with no cost row logs one startup Warning and no cost floor applies --------
		{
			string ncfCs = Src("_CustomSignal.Strategy.CS");
			string opt = Body(ncfCs, "protected int optionalCostFloor(int ds)") ?? "";
			Check(opt.Contains("if (p != null && p.cost.known && p.costFloorTicks > 0) return p.costFloorTicks;"), "NCF optionalCostFloor: a symbol with a cost row and a known floor returns that floor unchanged");
			Check(opt.Contains("if (p != null && p.floorSource == FloorSource.NoCost)") && opt.Contains("return 0;") && !opt.Contains("costMismatchKey"),
				"NCF optionalCostFloor: only a symbol with no cost row at all (floorSource no-cost) returns 0 = no floor (spec rev 1.10)");
			// a row present but floor unknown must still throw: the Warning path is exactly the no-cost source, so no-preset and cost-class-mismatch
			// (row present) and config-invalid fall through to requireCostFloor
			Check(!opt.Contains("FloorSource.NoPreset") && !opt.Contains("FloorSource.CostClassMismatch") && !opt.Contains("FloorSource.ConfigInvalid")
				&& !opt.Contains("!p.cost.known") && opt.IndexOf("p.floorSource == FloorSource.NoCost", StringComparison.Ordinal) < opt.IndexOf("return requireCostFloor(ds);", StringComparison.Ordinal),
				"NCF optionalCostFloor: a symbol that has a cost row but an unknown floor (no-preset, cost-class-mismatch, config-invalid) still goes to requireCostFloor (Error + throw)");
			Check(opt.Contains("if (!m_noCostRowWarned)") && opt.Contains("m_noCostRowWarned = true;") && opt.Contains("traceAlways(ETraceLevel.Warning, sym,")
				&& opt.Contains("\" Warning: \" + sym + \" has no cost row; no cost floor applies, the stop distance is unchanged\"") && !opt.Contains("ETraceLevel.Error") && !opt.Contains("throw"),
				"NCF optionalCostFloor: one Warning per run naming the symbol, no Error and no throw on the no-cost-row path");
			Check(opt.TrimEnd().TrimEnd('}').TrimEnd().EndsWith("return requireCostFloor(ds);", StringComparison.Ordinal), "NCF optionalCostFloor: every other unknown floor (no profile, invalid config, other-class row, cost row without preset) still goes through requireCostFloor");
			string req = Body(ncfCs, "protected int requireCostFloor(int ds)") ?? "";
			Check(req.Contains("if (p != null) return p.RequireCostFloor(\"COST\", err);") && req.Contains("throw new InvalidOperationException(text);") && !req.Contains("optionalCostFloor") && !req.Contains("Warning"),
				"NCF requireCostFloor itself is unchanged (Error + throw unknown-field:cost)");
			Check(ncfCs.Contains("protected virtual int gxFloorTicks() { return optionalCostFloor(1); }") && !ncfCs.Contains("gxFloorTicks() { return requireCostFloor(1); }"),
				"NCF the default embedded-GX floor is optionalCostFloor for every host (Ettienne 2026-12-20, all signals): no cost row = one Warning, GX floor 0");
			string[] d10 = { "_POCPullbackLELX", "_POCPullbackSESX", "_AbsorptionRevFuturesLELX", "_AbsorptionRevFuturesSESX", "_StackedImblContLELX", "_StackedImblContSESX", "_DeltaDivRevFuturesLELX", "_DeltaDivRevFuturesSESX" };
			foreach (string r in d10)
			{
				string f = r + ".Strategy.CS", s = Src(f), raw = File.ReadAllText(Path.Combine(s_root, f));
				string fl = Body(s, "private void ensureFloor()") ?? "";
				Check(fl.Contains("optionalCostFloor(1)") && !s.Contains("requireCostFloor("), "NCF " + r + " ensureFloor uses the non-throwing optionalCostFloor(1), never requireCostFloor");
				string sc = Body(s, "override void StartCalc()") ?? "";
				int b = sc.IndexOf("base.StartCalc()", StringComparison.Ordinal), e = sc.IndexOf("ensureFloor();", StringComparison.Ordinal);
				Check(b >= 0 && e > b && sc.Contains("m_floorResolved = false;"), "NCF " + r + " resolves the cost floor eagerly at startup (ensureFloor after base.StartCalc), so the Warning is written there once per run");
				Check(s.Contains("protected override int gxFloorTicks() { return optionalCostFloor(1); }"), "NCF " + r + " embedded GX reads the same non-throwing floor");
				Check(!s.Contains("m_floorTicks <= 0) return double.NaN"), "NCF " + r + " riskNow treats floor 0 as no floor, not as unknown");
				Check(raw.Contains("a symbol with no cost row logs one Warning at startup and no cost floor applies, so the stop distance is unchanged (Ettienne 2026-12-16)") && !raw.Contains("an unknown floor logs an Error and throws unknown-field:cost (#216)"),
					"NCF " + r + " header Costs line: Warning, no floor, stop unchanged");
			}
			// floor 0 = no widening: the widened stop is the structural stop on both sides
			Check(Ppb.widenStop(true, 100.0, 99.5, 0, 0.25) == 99.5 && Ppb.widenStop(false, 100.0, 100.5, 0, 0.25) == 100.5, "NCF widenStop with floor 0 leaves the structural stop unchanged (long and short)");
			// Ettienne 2026-12-20 (all signals): the batch-1 files and _GenericExit read the floor through optionalCostFloor too
			foreach (string f in new[] { "sandbox/_PS_02_BalanceBreakClose.Strategy.CS", "sandbox/_PS_01_BalanceBreakPullback.Strategy.CS", "sandbox/_OF_01_StackedImbalanceRetest.Strategy.CS",
				"sandbox/_AV_01_SwingHighAVWAP.Strategy.CS", "sandbox/_AV_02_ImpulseOriginAVWAP.Strategy.CS", "sandbox/_VW_01_TrendDayFirst.Strategy.CS", "_GenericExit.Strategy.CS" })
				Check(File.Exists(Path.Combine(s_root, f)) && Src(f).Contains("optionalCostFloor(1)") && !Src(f).Contains("requireCostFloor("), "NCF " + f + " reads the floor through optionalCostFloor(1), never requireCostFloor (Ettienne 2026-12-20, all signals)");

			// -------- Ettienne 2026-12-20: all signals, a symbol with no cost row logs one startup Warning and keeps running with stops unchanged --------
			{
				var stillRequire = new List<string>(); int optFiles = 0, sbFiles = 0;
				foreach (string path in Directory.GetFiles(Path.Combine(s_root, "sandbox"), "*.CS"))
				{
					sbFiles++;
					string code = Src("sandbox/" + Path.GetFileName(path));
					if (code.Contains("requireCostFloor(")) stillRequire.Add(Path.GetFileName(path));
					if (code.Contains("optionalCostFloor(1)")) optFiles++;
				}
				foreach (string path in Directory.GetFiles(s_root, "*.Strategy.CS"))
					if (Path.GetFileName(path) != "_CustomSignal.Strategy.CS" && Src(Path.GetFileName(path)).Contains("requireCostFloor(")) stillRequire.Add(Path.GetFileName(path));
				Check(stillRequire.Count == 0 && optFiles >= 197 && sbFiles >= 220,
					"NCF20 no strategy (root or sandbox) calls requireCostFloor; " + optFiles + " of " + sbFiles + " sandbox files read the floor through optionalCostFloor(1)" + (stillRequire.Count == 0 ? "" : "; still requireCostFloor: " + string.Join(", ", stillRequire)));
				string gxw20 = Src("_GenericExit.Strategy.CS");
				Check((Body(gxw20, "private int FloorTicks()") ?? "").Contains("return optionalCostFloor(1);") && !gxw20.Contains("requireCostFloor("),
					"NCF20 standalone _GenericExit.FloorTicks reads optionalCostFloor(1)");

				// PS-02: resolved once per run at startup through m_floorResolved (m_floorTicks <= 0 conflated 'not resolved' with 'no floor')
				string ps20 = Src("sandbox/_PS_02_BalanceBreakClose.Strategy.CS");
				string psFl20 = Body(ps20, "private void ensureFloor()") ?? "";
				string psSc20 = Body(ps20, "override void StartCalc()") ?? "";
				Check(psFl20.Contains("if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }") && !ps20.Contains("m_floorTicks <= 0"),
					"NCF20 PS-02 ensureFloor resolves once through m_floorResolved, not m_floorTicks <= 0");
				Check(ps20.Contains("private bool m_floorResolved;") && ps20.Contains("m_floorTicks = 0; m_floorResolved = false;")
					&& psSc20.IndexOf("base.StartCalc()", StringComparison.Ordinal) >= 0 && psSc20.IndexOf("ensureFloor();", StringComparison.Ordinal) > psSc20.IndexOf("base.StartCalc();", StringComparison.Ordinal),
					"NCF20 PS-02 resets m_floorResolved per run and resolves the floor at startup (ensureFloor after base.StartCalc)");
				Check(ps20.Contains("mkt.FloorTicks = m_floorTicks;"), "NCF20 PS-02 hands its resolved floor to embedded GX (0 = no cost row; GX then asks gxFloorTicks, the same optionalCostFloor)");

				// TS-01 read the profile floor itself and threw at startup on any unknown cost, including a symbol with no cost row
				string ts01 = Src("sandbox/_TS_01_EuropeanOpenDrift.Strategy.CS");
				Check(ts01.Contains("m_floorTicks = optionalCostFloor(1);") && !ts01.Contains("Data1 instrument cost is unknown") && !ts01.Contains("requireCostFloor("),
					"NCF20 TS-01 resolves its floor through optionalCostFloor(1) at startup (no startup throw on a symbol with no cost row)");
			}
		}

		// Journal run-id collision: TradeJournal sets an existing MCJournal_/MCEvents_ file aside at construction, so a new run whose
		// 8-hex id repeats an earlier run's starts a fresh file with its own header instead of appending to the old run's rows.
		{
			string jcDir = Path.Combine(Path.GetTempPath(), "journal-collision-" + Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(jcDir);
			DateTime now = new DateTime(2026, 12, 16, 16, 18, 36);
			// the Write rule of TradeJournal: header in front of the first line when the file does not exist, then append
			Action<string, string, string> write = (path, header, line) =>
				File.AppendAllText(path, (File.Exists(path) ? "" : header + "\n") + line + "\n");
			try
			{
				// 1. no existing file: nothing moved, nothing created
				string j = Path.Combine(jcDir, "MCJournal_0e0e556b.csv");
				Check(Cs.setAsideExistingJournal(j, now) == null && !File.Exists(j) && Directory.GetFiles(jcDir).Length == 0,
					"journal collision: no existing file -> nothing moved aside");
				write(j, "H1", "new1");
				Check(File.ReadAllLines(j).SequenceEqual(new[] { "H1", "new1" }), "journal collision: fresh file starts with its header");

				// 2. existing file from an earlier run: moved aside intact, new run gets a fresh header
				string old = Path.Combine(jcDir, "MCJournal_aaaaaaaa.csv");
				File.WriteAllText(old, "OLDH\nold1\nold2\n");
				string aside = Cs.setAsideExistingJournal(old, now);
				string want = Path.Combine(jcDir, "MCJournal_aaaaaaaa.prev-20261216-161836.csv");
				Check(aside == want && !File.Exists(old) && File.ReadAllText(want) == "OLDH\nold1\nold2\n",
					"journal collision: existing file moved aside to <name>.prev-yyyyMMdd-HHmmss.csv with its content intact (" + aside + ")");
				write(old, "NEWH", "n1");
				Check(File.ReadAllLines(old).SequenceEqual(new[] { "NEWH", "n1" }), "journal collision: the new run's file starts with its own header");

				// 3. several writes in one run append, with one header
				write(old, "NEWH", "n2"); write(old, "NEWH", "n3");
				Check(File.ReadAllLines(old).SequenceEqual(new[] { "NEWH", "n1", "n2", "n3" }) && File.ReadAllText(want) == "OLDH\nold1\nold2\n",
					"journal collision: writes within a run append with one header and leave the aside file alone");

				// 4. events file: same rule
				string ev = Path.Combine(jcDir, "MCEvents_aaaaaaaa.csv");
				File.WriteAllText(ev, "EVH\nev1\n");
				string evAside = Cs.setAsideExistingJournal(ev, now);
				write(ev, "EVH2", "e1");
				Check(evAside == Path.Combine(jcDir, "MCEvents_aaaaaaaa.prev-20261216-161836.csv") && File.ReadAllText(evAside) == "EVH\nev1\n"
					&& File.ReadAllLines(ev).SequenceEqual(new[] { "EVH2", "e1" }), "journal collision: MCEvents_ file set aside the same way, fresh header");

				// 5. .prev name clash: -1, -2, ... so no aside file is overwritten
				File.WriteAllText(old, "OLD2\n");
				string a1 = Cs.setAsideExistingJournal(old, now);
				File.WriteAllText(old, "OLD3\n");
				string a2 = Cs.setAsideExistingJournal(old, now);
				Check(a1 == Path.Combine(jcDir, "MCJournal_aaaaaaaa.prev-20261216-161836-1.csv") && File.ReadAllText(a1) == "OLD2\n"
					&& a2 == Path.Combine(jcDir, "MCJournal_aaaaaaaa.prev-20261216-161836-2.csv") && File.ReadAllText(a2) == "OLD3\n"
					&& File.ReadAllText(want) == "OLDH\nold1\nold2\n" && !File.Exists(old),
					"journal collision: a taken .prev name gets -1, -2 and earlier aside files are kept");

				// wiring: the shared TradeJournal constructor (MCJournal_ and MCEvents_) sets the file aside and logs one line
				string jcSrc = Src("_CustomSignal.Strategy.CS");
				int ctor = jcSrc.IndexOf("public TradeJournal(string runId, string prefix, string header, IOutput output)", StringComparison.Ordinal);
				int ctorEnd = jcSrc.IndexOf("public string Path_", StringComparison.Ordinal);
				string body = ctor >= 0 && ctorEnd > ctor ? jcSrc.Substring(ctor, ctorEnd - ctor) : "";
				Check(body.Contains("string aside = setAsideExistingJournal(m_path, DateTime.Now);") && body.Contains("if (aside != null)")
					&& body.Contains("could not be moved aside"), "journal collision: TradeJournal constructor sets an existing file aside and logs it");
				Check(jcSrc.Contains("m_journal = new TradeJournal(RunId, \"MCJournal_\", header, Output);") && jcSrc.Contains("m_eventFile = new TradeJournal(RunId, \"MCEvents_\", hdr.ToString(), Output);"),
					"journal collision: MCJournal_ and MCEvents_ both go through that constructor");
				Check(jcSrc.Contains("if (!m_runIdIssued) m_runId = Guid.NewGuid().ToString(\"N\").Substring(0, 8);"), "journal collision: the 8-hex run id is unchanged");
			}
			finally { try { Directory.Delete(jcDir, true); } catch { } }
		}

		Console.WriteLine($"RootStrategyTests: {s_pass} passed, {s_fail} failed");
		return s_fail == 0 ? 0 : 1;
	}
}
