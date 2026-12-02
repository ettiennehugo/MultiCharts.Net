using System;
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

// Batch 1 (RB-01..RB-18) of specs/root-strategy-bugfix-spec.md: the <rb-pure> helpers kept in the strategy files, plus source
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
			Check(s.Contains("riskBasedPositionSize(risk,"), "RB-05 " + f + " keeps riskBasedPositionSize");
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
		Check(Regex.Matches(ddr1, @"Contracts\.UserSpecified").Count == 3 && Regex.Matches(ddr2, @"Contracts\.UserSpecified").Count == 4, "RB-14 3 + 4 UserSpecified orders");
		Check(!Regex.IsMatch(ddr1 + ddr2, @"m_lx(Stop|Tgt)\.Send\([^,()]+\);"), "RB-14 every DeltaDiv exit Send passes a qty");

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
			foreach (string m in new[] { "Create", "StartCalc", "CalcBar" })
				Check(FirstStatement(Body(s, "protected override void " + m + "()")) == "base." + m + "()", "RB-18 " + n + "." + m + " calls base." + m + "() first");
		}

		Console.WriteLine($"RootStrategyTests: {s_pass} passed, {s_fail} failed");
		return s_fail == 0 ? 0 : 1;
	}
}
