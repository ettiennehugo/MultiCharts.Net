// ## 1. Identity
// Catalogue ID: DV-06
// ID mapping: DV-06 -> _DV_06_EndOfTrend.Strategy.CS (class _DV_06_EndOfTrend).
// Name: DV-06 end-of-trend-day cluster pullback (into the NY close)
// Header version: 2
// Rules version: specs/strategies/48-dv-06-end-of-trend-day-cluster-pullback.md Rev 1.2 (2026-12-29, locked). Full-spec rebuild in place of the 2026-11-15 sandbox port;
// the file and class name are kept (spec 48 section 14 item 11).
// Study class: _DV_06_EndOfTrend
// File: sandbox/_DV_06_EndOfTrend.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/trading-idea-catalogue.md heading for DV-06 (Trader Dale, end-of-trend-day cluster pullback); specs/strategies/48-dv-06-end-of-trend-day-cluster-pullback.md Rev 1.2.
// Taken from the source: the Rules line of the catalogue heading (trend day at 14:00 ET, the HVN nearest the trend extreme formed in the last 3 hours, a limit at its near
// edge in the trend direction, flat by the session end, f x ATR20d bracket) and the locked section 14 decisions of spec 48.
// Research assumption: the catalogue's close-to-open rule replaces RG-04 (item 2); the level profile is the RangeProfileAfter of the last LevelLookbackMinutes (180) of RTH
// before the window start, its start clamped to the RTH open (item 3); the stop and target are 0.15 x ATR20d from the edge (items 6 and 7).
//
// ## 3. Hypothesis
// Mechanism: late in a trend day, after the trend has slowed, the trend cohort defends the last heavy-volume zone it built near the trend extreme; small pullbacks into that
// zone in the trend direction tend to hold into the close.
// Link: specs/trading-idea-catalogue.md, the DV-06 heading. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: once per trading day, on the first closed Data1 RTH value bar whose ET close is at or after WindowStartHHMM (14:00; the next bar when none closes exactly then):
// trend-up when close - RTH open >= TrendDayFrac (0.7) x (RTH high - RTH low so far), trend-down when <= -0.7 x span (equality qualifies). The level profile is
// RangeProfileAfter(1, t0, t1) with t1 = that bar and t0 = max(t1 - 180 min, the 09:30 ET bar), so the bars closing in (11:00, 14:00] ET; the HVN whose peak is nearest
// the trend extreme (up: RTH high, ties take the higher peak; down: RTH low, ties take the lower peak). Near edge: the HVN high for a long, low for a short, strictly on
// the pullback side of the window-start close (else edge-not-below / edge-not-above); a window-start bar already at the edge is edge-touched (no setup).
// Management: a resting limit DV06LE / DV06SE at the edge, first touch only; no break-even, no trail, no adds.
// Exit: GX stop DV06LS / DV06SS at the edge -/+ 0.15 x ATR20d (cost-floored), GX target DV06LT / DV06ST at the edge +/- 0.15 x ATR20d, GX flat-by 15:55 ET.
//
// ## 5. Timing
// Signal evaluated: closed Data1 bars only, after base.CalcBar.
// Intra-bar order (spec 48 section 4): (00) rollResetOn(1) on every closed Data1 bar before any early return (a pending limit is cancelled, the setup cleared); (0) the day
// reset (a pending limit disarmed); (1) the pending-limit lifecycle (a working limit's touch bar is judged after exitBar, see section 12); (2) GxMinutesToNews =
// minutesToNews(), exitBar; (3) the window-start evaluation; (4) the first send of a newly armed limit in the same CalcBar.
// Order sent: the buy / sell limit at the edge, resent on every closed Data1 RTH value bar (IsRthValueBarEt) inside the entry window (entryOpen()), never outside RTH.
// Can fill: the next Data1 bar or later while it is resent. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: one position at most, long or short (Side), the size q from the shared sizer.
// Re-entry: at most one setup per trading day, both sides together (the level is fixed once a day). The attempt is used once the setup is armed or skipped at the arm
// (stop-beyond-entry, no-target, side-off, size-0) and stays used however the limit ends (fill, touch-unfilled, entry-expired, size-0 while pending).
// Same session after a stop: no new entry that day.
//
// ## 7. Instruments
// Market tag: futures
// Typical: ES first; NQ as replication with its own RTH clock from the M-INSTR row (catalogue DV-06).
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, AdvDataStream).
// Data1: @ES 1-minute, 24h Globex template, dxFeed continuous unadjusted (session statistics, the level profile, execution and GX). Tests use data through 2024-12-31 only.
// Data2: @ES 1-day, the same symbol: M-DAILY ATR20d (DailyConfig.dataStream = 2, atrLength 20) and the ThreeCap ADV20 (the research chart sets AdvDataStream = 2).
// Further series: Not applicable
// Warmup: ATR20d needs about 20 daily sessions (else warmup). Every futures series must use Build Volume On = Trade Volume (Tick Count is refused at StartCalc).
//
// ## 9. Entry and filters
// All of these must be true to arm: a trend day at the window start, ATR20d warm, a level profile with coverage >= 0.95 and at least one HVN, the edge strictly on the
// pullback side and untouched, the structural and the widened stop each >= 1 tick beyond the edge, the target >= 1 tick beyond it, not a roll-window day
// (IsRollWindow(day) || rollOn(1)), no tier-1 EventBlackout, not inside the NewsExitMinutes window, entryOpen(), an RTH value bar, flat, the day's attempt unused,
// Side allows the side, and a sizer q >= 1. A blackout or news block at the window start keeps the setup pending until the block clears (a touch meanwhile spends it).
// Skip when (logSkip, Info, rate-limited per reason per trading day): warmup, no-trend, no-profile, edge-not-below, edge-not-above, edge-touched, stop-beyond-entry,
// no-target, size-0, side-off, touch-unfilled, touch-while-paused, touch-while-blocked, entry-expired, roll-window, event-blackout, news, entry-cutoff, position-open,
// attempt-used. Lines written after the stop is known carry risk$/ct (and risk$ for q).
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, edge, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview section 7.8.1), or FixedContracts in the
// mechanics mode (section 17); recomputed on every pending bar. The limit sends q; GX plans q lots. No other size cap.
// Risk: the stop always exists, so the sizer's missing-stop rejection does not arise. M-PORT family DV.
//
// ## 11. Orders, execution, and costs
// Entry order: limit DV06LE / DV06SE (OrderCreator.Limit, Contracts.UserSpecified), sent only through entryOpen().
// Exit orders: GX only (prefix DV06): DV06LS / DV06SS stop, DV06LT / DV06ST target, DV06LX / DV06SX market exits, DV06LF / DV06SF protective stop.
// Fill assumption: a limit needs a trade through the edge; a touch without a fill spends the level (touch-unfilled). IOG is off.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions. This file does not set a fee or a slippage number.
//
// ## 12. Trade management
// While open: GxMinutesToNews = minutesToNews() and exitBar on every closed Data1 bar. GxInvalidate is cleared whenever flat.
// Pending limit: cancelled (exitDisarm while flat) on the first touch, at the entry cut-off (entry-expired), on a roll-window day or rollResetOn(1), at the day reset, and
// on size-0; paused (not resent) during EventBlackout, the news window or outside RTH value bars (a touch while paused spends it). A working limit's touch bar is judged
// after exitBar: flat with GX disarmed means the limit filled and GX closed the trade on the same bar (the attempt stays used, no resend).
//
// ## 13. Exits
// Hard stop: long edge - StopAtrFracLong (0.15) x ATR20d (short edge + StopAtrFracShort x ATR20d), widened once to m_floorTicks ticks from the edge when closer; GX EntryProvided.
// Target: long edge + TargetAtrFracLong (0.15) x ATR20d (short edge - TargetAtrFracShort x ATR20d); SingleTarget, Points.
// Time exit: GX FlatBy, FlatByHHMM -1 (15:55 ET, early-close aware). No time stop, MaxHoldDays 0.
// Invalidation: none after the fill.
// Roll: same-session levels only; no entry on a roll-window day; rollResetOn(1) cancels a pending limit.
//
// ## 14. Regimes
// Suitable: a late-day slowing trend day whose cohort defends its last heavy-volume zone.
// Unsuitable: late trend continuation (MOC flows, TS-03); mean-reverting days without a trend-day close.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "DV").
// Engines enabled: F-PROF range profiles (RangeProfiles.enabled, RangeProfileAfter and its hvns, RangeStatsOf coverage), F-SESS (Session rthOpen / rthHigh / rthLow,
// sessionClock), M-DAILY (NeedsDaily, DailyConfig.dataStream 2, atrLength 20, atrRestartOnRoll false), M-EVENT (T1 -2/+10), M-INSTR (cost floor, margin), embedded GX.
// _DvpEngine, PRICEACTION, RG-04, M-AVWAP and _TodNormaliser are not used.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, contract years 2000-2035, RollTableFromProfile; Off on a non-futures symbol), with the other protected settings set in code. They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed bar for a later bar; the session statistics and the level profile use closed Data1 bars up to the window-start bar.
// Repaint: the level, edge, stop and target are fixed once at the window start and never move.
// Survivorship: Not applicable
// Rolls: RollDetection Table; levels are same-session only; no entry on a roll-window day; rollResetOn(1) clears the setup.
// Data quality: Not yet verified on a chart.
// Other: RTH bars are tested by ET close time (IsRthValueBarEt), never IsRth(), which is already true on the 09:30 bar.
//
// ## 17. Parameters
// Each [Input] below is one of this strategy's own parameters. TraceLevel stays on the base.
//
// Input: Side
// Purpose: the direction filter (spec 48 section 4 step 6; locked section 14 item 10).
// Default: Both
// Units: enum ESide
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly skips a trend-down setup and ShortOnly a trend-up setup at the arm (side-off, the day's attempt is used).
// Interactions: the trend direction at the window start picks the side; Side only filters it.
// Fixed or research-tuned: fixed
//
// Input: WindowStartHHMM
// Purpose: the ET time of the trend test, the level and the first limit send (spec 48 section 4 step 2; locked section 14 items 2 and 5).
// Default: 1400
// Units: ET HHMM (a Data1 bar close time)
// Range: 1200 to 1500, a valid HHMM (minutes 00 to 59)
// Effect: the first closed Data1 RTH value bar with ET close at or after it is the window-start bar; earlier moves the setup earlier and widens the entry window.
// Interactions: LevelLookbackMinutes ends here; the entry window runs from here to the NoEntryMinutesBeforeFlat cut-off.
// Fixed or research-tuned: sweep axis {1330, 1430} (catalogue DV-06)
//
// Input: TrendDayFrac
// Purpose: the trend-day threshold (spec 48 section 4 step 2; locked section 14 item 2).
// Default: 0.7
// Units: fraction of the RTH range so far, 0 to 1 (not a percentage)
// Range: 0 < TrendDayFrac <= 1
// Effect: a trend day needs |close - RTH open| >= TrendDayFrac x (RTH high - RTH low) at the window start (equality qualifies); higher means fewer trend days.
// Interactions: the sign of close - RTH open sets the side.
// Fixed or research-tuned: fixed (catalogue DV-06)
//
// Input: LevelLookbackMinutes
// Purpose: the level-profile window before the window start (spec 48 section 4 step 2; locked section 14 item 3).
// Default: 180
// Units: minutes
// Range: 30 to 390
// Effect: the profile covers the Data1 bars closing in (t1 - LevelLookbackMinutes, t1]; the start is clamped to the 09:30 ET RTH open, so no Globex bars enter.
// Interactions: WindowStartHHMM sets t1; a larger value tends towards the whole-session profile (the item 3 alternative).
// Fixed or research-tuned: fixed (catalogue DV-06 "last 3 hours")
//
// Input: StopAtrFracLong / StopAtrFracShort
// Purpose: the stop distance beyond the edge (spec 48 section 5; locked section 14 item 6).
// Default: 0.15 / 0.15
// Units: multiples of ATR20d (M-DAILY on Data2), not a percentage
// Range: 0 < value <= 1
// Effect: structural stop = edge - side x StopAtrFrac x ATR20d (ATR20d read at the window start, frozen), widened to the cost floor when closer.
// Interactions: both the structural and the widened stop must be >= 1 tick beyond the edge before proposeSize; the stop distance drives the risk cap of the sizer.
// Fixed or research-tuned: sweep axis {0.10, 0.15} (catalogue DV-06)
//
// Input: TargetAtrFracLong / TargetAtrFracShort
// Purpose: the target distance beyond the edge (spec 48 section 5; locked section 14 item 7).
// Default: 0.15 / 0.15
// Units: multiples of ATR20d (M-DAILY on Data2), not a percentage
// Range: 0 < value <= 1
// Effect: target = edge + side x TargetAtrFrac x ATR20d, frozen at the arm; GX SingleTarget in Points = |target - edge|.
// Interactions: the target must be >= 1 tick beyond the edge (else no-target); 1:1 with the default stop.
// Fixed or research-tuned: fixed
//
// Input: NewsExitMinutes
// Purpose: the pre-release exit and entry window (programme overview section 7.6).
// Default: 0 (off)
// Units: minutes
// Range: 0 to 120
// Effect: > 0 blocks the arm and pauses a pending limit while 0 < MinutesTo(T1) < NewsExitMinutes + bar minutes, and GX closes an open trade before the release.
// Interactions: the tier-1 EventBlackout (-2 / +10 minutes) applies independently.
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: minutes before the flat-by cut-off with no new entries (owner 2026-11-22, catalogue section 2.1 "no new entries after 15:30").
// Default: 25 minutes
// Units: minutes
// Range: >= 0 (0 = off)
// Effect: entryOpen() = !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); a pending limit is cancelled at that cut-off (entry-expired), about 15:30 ET.
// Interactions: an early close moves the flat-by and the cut-off with it.
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview section 7.8.1).
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset (the research chart sets 2).
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1; AdvDataStream 0 or a Data index.
// Effect: sets the entry size through proposeSize(side, edge, structuralStop, widenedStop). ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT); q < 1 skips (size-0), never a forced 1.
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-11-15. No result for this file has been read.
// catalogue-default: judge this file by its catalogue kill (no lift over K-RT, random-time entries in 14:00-15:30 ET on trend days with the same bracket), catalogue section 2.3 and the A2 generic kill. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: Not yet verified
// Window used: a run, when one exists, uses data through 2024-12-31 only.
// Holdout (W-M and W-D Jan 2025-Oct 2026; W-T last 125 sessions) stays unviewed. Do not put those results here.
//
// ## 20. Edge monitoring
// A person reads this section. It does not place orders and it does not change parameters.
// Expectancy: Not yet verified
//   Formula: win_rate * avg_win - loss_rate * avg_loss, same cost model as section 11.
// Observations: Not yet verified
// Drift: Not yet verified
// Warning: Not yet verified
// Pause: Not yet verified
// Review: Not yet verified
// Uncertainty: no run yet; the frequency sanity check (spec 48 section 10, about 1.2-1.3 fills per month on the synthetic replay) not yet run natively; the holdout still sealed.
// No automatic retune. No autonomous live trading. A later parameter change is a new set, written offline.
//
// ## 21. Log diagnostics
// journalArm name: DV06LE / DV06SE.
// logSignal tag: DV-06
// Skip / flatten lines: DV-06 CFG / DAY / LEVEL / ARM / FILL-EXIT / EXIT, and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay.
// No sandbox file derives from this class.
// IOG is disabled.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>DV-06 rules that do not touch MultiCharts (spec 48 sections 4, 5, 5a, 8). tests/Dv06Tests compiles this file with DV06_OFFMC.</summary>
	internal static class _Dv06Rules
	{
		public const int AtrLength = 20;            // spec 48 section 8.1: the ATR20d length is a constant
		public const double MinCoverage = 0.95;     // spec 48 section 3: a level profile with coverage < 0.95 is missing (no-profile)
		private const double Eps = 1e-9;

		public static string Num(double v) { return double.IsNaN(v) ? "NaN" : v.ToString("0.00##", CultureInfo.InvariantCulture); }
		public static string Clock(TimeSpan t) { return t.ToString(@"hh\:mm", CultureInfo.InvariantCulture); }

		/// <summary>A valid HHMM (hours 0-23, minutes 0-59).</summary>
		public static bool ValidHhmm(int hhmm) { return hhmm >= 0 && hhmm / 100 <= 23 && hhmm % 100 <= 59; }
		public static TimeSpan HhmmToTime(int hhmm) { return new TimeSpan(hhmm / 100, hhmm % 100, 0); }

		/// <summary>Section 4 step 2: +1 trend-up when span > 0 and move >= frac x span, -1 trend-down when move <= -frac x span (equality qualifies), else 0.</summary>
		public static int TrendDir(double close, double rthOpen, double rthHigh, double rthLow, double frac)
		{
			double span = rthHigh - rthLow, move = close - rthOpen;
			if (!(span > 0) || double.IsNaN(move)) return 0;
			double need = frac * span;
			if (move >= need - Eps * span) return +1;
			if (move <= -need + Eps * span) return -1;
			return 0;
		}

		/// <summary>Section 4 step 2: the window-start bar is the first RTH value bar of the day whose ET close is at or after the window start.</summary>
		public static bool IsWindowStartBar(bool rthValueBar, TimeSpan closeEt, TimeSpan windowStart, bool evaluatedToday)
		{
			return !evaluatedToday && rthValueBar && closeEt >= windowStart;
		}

		/// <summary>Section 4 step 2 (Rev 1.1): the level-profile start t0 (ET) = max(close - lookback, the RTH open), so no Globex bars enter (exclusive start).</summary>
		public static TimeSpan LevelStartEt(TimeSpan closeEt, TimeSpan rthStart, int lookbackMinutes)
		{
			TimeSpan t0 = closeEt - TimeSpan.FromMinutes(lookbackMinutes);
			return t0 < rthStart ? rthStart : t0;
		}

		/// <summary>Section 4 step 2: the HVN whose peak is nearest the trend extreme (up: rthHigh, down: rthLow); ties take the higher peak on an up day and the
		/// lower peak on a down day. -1 when there is none.</summary>
		public static int PickHvn(int side, double[] peaks, double rthHigh, double rthLow)
		{
			if (peaks == null || side == 0) return -1;
			int best = -1; double bestD = double.MaxValue;
			double ext = side > 0 ? rthHigh : rthLow;
			for (int i = 0; i < peaks.Length; i++)
			{
				if (double.IsNaN(peaks[i])) continue;
				double d = Math.Abs(peaks[i] - ext);
				if (best < 0 || d < bestD - Eps) { best = i; bestD = d; continue; }
				if (Math.Abs(d - bestD) <= Eps && (side > 0 ? peaks[i] > peaks[best] : peaks[i] < peaks[best])) { best = i; bestD = d; }
			}
			return best;
		}

		/// <summary>Section 4 step 2 / 5a: the near edge, the HVN high for a long and its low for a short.</summary>
		public static double NearEdge(int side, double hvnLow, double hvnHigh) { return side > 0 ? hvnHigh : hvnLow; }

		/// <summary>Section 4 step 2 / 5a: the edge is strictly below the window-start close (long) / strictly above it (short).</summary>
		public static bool EdgeSideOk(int side, double edge, double close) { return side > 0 ? edge < close : side < 0 && edge > close; }

		/// <summary>A Data1 trade at or through the edge: long Low <= edge, short High >= edge.</summary>
		public static bool Touched(int side, double high, double low, double edge) { return side > 0 ? low <= edge : side < 0 && high >= edge; }

		/// <summary>Section 5: structural stop = edge - side x frac x ATR20d.</summary>
		public static double StructuralStop(int side, double edge, double atr, double frac) { return edge - side * frac * atr; }

		/// <summary>Section 5: the stop moved to floorDist from the edge when closer.</summary>
		public static double Widen(int side, double edge, double stop, double floorDist)
		{
			double lim = edge - side * Math.Max(0, floorDist);
			return side > 0 ? Math.Min(stop, lim) : Math.Max(stop, lim);
		}

		/// <summary>Section 4 step 3 (AV-07 / VW-04 bug class): the stop is at least 1 tick beyond the planned entry.</summary>
		public static bool StopOk(int side, double plannedEntry, double stop, double tick)
		{
			if (double.IsNaN(stop)) return false;
			double tol = 1e-6 * tick;   // GX spec rev 1.4 §4.14.4 item 4: tick-relative, exact on grid prices for any tick size
			return side > 0 ? stop <= plannedEntry - tick + tol : side < 0 && stop >= plannedEntry + tick - tol;
		}

		/// <summary>Section 5: target = edge + side x frac x ATR20d.</summary>
		public static double Target(int side, double edge, double atr, double frac) { return edge + side * frac * atr; }

		/// <summary>Section 4 step 3: the target is at least 1 tick beyond the planned entry.</summary>
		public static bool TargetOk(int side, double target, double plannedEntry, double tick)
		{
			if (double.IsNaN(target)) return false;
			return side > 0 ? target >= plannedEntry + tick - Eps : side < 0 && target <= plannedEntry - tick + Eps;
		}

		/// <summary>Section 5 (f): a limit is sent / resent only on an RTH value bar inside the entry window.</summary>
		public static bool SendWindow(bool rthValueBar, bool entryOpen) { return rthValueBar && entryOpen; }

		/// <summary>Risk per contract in dollars (|entry - stop| x big point value); NaN when unknown.</summary>
		public static double RiskPerContract(double entry, double stop, double bpv)
		{
			if (double.IsNaN(entry) || double.IsNaN(stop) || !(bpv > 0)) return double.NaN;
			return Math.Abs(entry - stop) * bpv;
		}

		/// <summary>Section 8.1 input validation. Returns the problems, empty when valid.</summary>
		public static List<string> InputProblems(int windowStartHhmm, double trendFrac, int lookback, double stopL, double stopS, double tgtL, double tgtS, int newsExit, int noEntry)
		{
			var bad = new List<string>();
			if (!ValidHhmm(windowStartHhmm) || windowStartHhmm < 1200 || windowStartHhmm > 1500) bad.Add("WindowStartHHMM " + windowStartHhmm + " must be a valid HHMM from 1200 to 1500");
			if (!fracOk(trendFrac)) bad.Add("TrendDayFrac " + Num(trendFrac) + " must be > 0 and <= 1");
			if (lookback < 30 || lookback > 390) bad.Add("LevelLookbackMinutes " + lookback + " must be 30 to 390");
			if (!fracOk(stopL)) bad.Add("StopAtrFracLong " + Num(stopL) + " must be > 0 and <= 1");
			if (!fracOk(stopS)) bad.Add("StopAtrFracShort " + Num(stopS) + " must be > 0 and <= 1");
			if (!fracOk(tgtL)) bad.Add("TargetAtrFracLong " + Num(tgtL) + " must be > 0 and <= 1");
			if (!fracOk(tgtS)) bad.Add("TargetAtrFracShort " + Num(tgtS) + " must be > 0 and <= 1");
			if (newsExit < 0 || newsExit > 120) bad.Add("NewsExitMinutes " + newsExit + " must be 0 to 120");
			if (noEntry < 0) bad.Add("NoEntryMinutesBeforeFlat " + noEntry + " must be >= 0");
			return bad;
		}
		private static bool fracOk(double v) { return v > 0 && v <= 1; }
	}

	/// <summary>One closed Data1 bar as the DV-06 setup sees it.</summary>
	internal sealed class _Dv06Bar
	{
		public DateTime Day;
		public TimeSpan CloseEt;
		public double High, Low, Close;
		public bool Rth;            // Data1 RTH value bar (IsRthValueBarEt)
		public bool EntryOpen;      // entryOpen()
		public bool Blackout;       // EventBlackout
		public bool News;           // newsWindow()
		public bool RollWindow;     // IsRollWindow(day) || rollOn(1)
		public bool PositionOpen;   // StrategyInfo.MarketPosition != 0
		// Window-start data (filled by the host only on the window-start bar).
		public double Atr = double.NaN;                     // DailyContext.Atr20d
		public double RthOpen, RthHigh, RthLow;             // Session statistics
		public bool ProfileOk;                              // level profile present, coverage >= 0.95
		public double Coverage = double.NaN;
		public double[] HvnLow, HvnHigh, HvnPeak;
	}

	/// <summary>What the strategy must do after one bar of the setup.</summary>
	[Flags]
	internal enum _Dv06Act { None = 0, SendLimit = 1, Plan = 2, Disarm = 4 }

	/// <summary>DV-06 setup state machine (spec 48 sections 4, 5, 5a, 9): the once-per-day window-start evaluation, the arm with its gates, the pending-limit
	/// lifecycle and the attempt bookkeeping. The strategy feeds it bars and executes its actions; tests/Dv06Tests drives it directly.</summary>
	internal sealed class _Dv06Book
	{
		public const int None = 0, Setup = 1, Pending = 2, InTrade = 3, Done = 4;
		public int State = None;
		public DateTime Day = DateTime.MinValue;
		public bool Evaluated;       // the window-start bar of this trading day has been evaluated
		public bool AttemptUsed;
		public int Side;
		public double Edge = double.NaN, Structural = double.NaN, Stop = double.NaN, Target = double.NaN, Atr = double.NaN;   // frozen at the window start
		public int Q;
		public bool Working;         // the limit was sent on the previous bar (resting during this bar)
		public bool Paused;          // the pending limit was not resent on the last pending bar
		// Inputs (synced by the host each bar).
		public bool LongAllowed = true, ShortAllowed = true;
		public TimeSpan WindowStart = new TimeSpan(14, 0, 0);
		public double TrendFrac = 0.7, StopFracLong = 0.15, StopFracShort = 0.15, TargetFracLong = 0.15, TargetFracShort = 0.15;
		public double Tick = 0.25, Bpv;
		public int FloorTicks;
		// Per-bar outputs.
		public readonly List<string> Events = new List<string>();   // "key|detail"
		public _Dv06Act Act;
		public bool EvalNow, LevelNow, ArmedNow;
		public int EvalDir, HvnCount;
		public double EvalMove, EvalSpan, PickPeak = double.NaN, PickLow = double.NaN, PickHigh = double.NaN;

		public void ResetRun() { clearSetup(); State = None; Day = DateTime.MinValue; Evaluated = false; AttemptUsed = false; Events.Clear(); Act = _Dv06Act.None; }

		private void clearSetup()
		{
			Side = 0; Edge = Structural = Stop = Target = Atr = double.NaN; Q = 0; Working = false; Paused = false;
		}

		private void ev(string key, string detail) { Events.Add(key + "|" + detail); }
		private bool sideOff(int side) { return side > 0 ? !LongAllowed : !ShortAllowed; }

		/// <summary>The setup's prices, with risk$/ct (and risk$ for q) once the stop is known (owner 2026-12-02 skip-line rule).</summary>
		public string Px()
		{
			string s = "side(" + Side + ") edge(" + _Dv06Rules.Num(Edge) + ")";
			if (!double.IsNaN(Stop)) s += " stop(" + _Dv06Rules.Num(Stop) + ")";
			s += ((!(double.IsNaN(Stop) || double.IsInfinity(Stop)) && Side * (Edge - Stop) > 0) ? " risk$/ct(" + _Dv06Rules.Num(Math.Abs(Edge - Stop) * Bpv) + ")" : (!(double.IsNaN(Structural) || double.IsInfinity(Structural)) && Side * (Edge - Structural) > 0) ? " risk$/ct(" + _Dv06Rules.Num(Math.Abs(Edge - Structural) * Bpv) + ")" : (double.IsNaN(Stop) || double.IsInfinity(Stop)) && (double.IsNaN(Structural) || double.IsInfinity(Structural)) ? " risk$/ct(n/a: no stop)" : " risk$/ct(n/a: stop on the wrong side of the entry)");
			double r = _Dv06Rules.RiskPerContract(Edge, Stop, Bpv);
			if (Q > 0 && ((!(double.IsNaN(Stop) || double.IsInfinity(Stop)) && Side * (Edge - Stop) > 0) || (!(double.IsNaN(Structural) || double.IsInfinity(Structural)) && Side * (Edge - Structural) > 0)) && !double.IsNaN(r)) s += " q(" + Q + ") risk$(" + _Dv06Rules.Num(r * Q) + ")";
			return s;
		}

		/// <summary>Steps (00) and (0): the roll clear (a pending limit cancelled, the setup cleared, the attempt kept) and the day reset (a pending limit disarmed,
		/// the attempt, direction, level, edge and armed state cleared).</summary>
		public void Begin(DateTime day, bool rollReset)
		{
			Events.Clear(); Act = _Dv06Act.None; EvalNow = LevelNow = ArmedNow = false;
			if (rollReset && (State == Setup || State == Pending))
			{
				if (State == Pending) Act |= _Dv06Act.Disarm;
				ev("roll-window", Px() + " rollResetOn(1): " + (State == Pending ? "pending limit cancelled" : "setup cleared") + " (attempt kept)");
				clearSetup(); State = Done;
			}
			if (day != Day)
			{
				if (State == Pending) Act |= _Dv06Act.Disarm;
				Day = day; Evaluated = false; AttemptUsed = false;
				if (State != InTrade) { clearSetup(); State = None; }
			}
		}

		/// <summary>The limit filled: the attempt stays used.</summary>
		public void Filled() { AttemptUsed = true; Working = false; Paused = false; State = InTrade; }

		/// <summary>The trade exited: nothing more this day.</summary>
		public void Exited() { if (State == InTrade) { clearSetup(); State = Done; } }

		/// <summary>True when this bar is the day's window-start bar (the host then reads the session statistics, ATR20d and the level profile).</summary>
		public bool NeedsEvaluation(_Dv06Bar b) { return State == None && _Dv06Rules.IsWindowStartBar(b.Rth, b.CloseEt, WindowStart, Evaluated); }

		/// <summary>Step (1): the pending-limit lifecycle (section 5) on a flat bar.</summary>
		public void Lifecycle(_Dv06Bar b, Func<int, double, double, double, int> size)
		{
			if (State != Pending) return;
			int side = Side;
			bool touched = _Dv06Rules.Touched(side, b.High, b.Low, Edge);
			bool wasWorking = Working;
			Working = false;
			if (b.RollWindow) { cancel("roll-window", "pending limit on a roll-window day: cancelled (attempt used at the arm)"); return; }
			if (touched)
			{
				if (wasWorking) cancel("touch-unfilled", "first touch while the limit was working, not filled: level spent");
				else cancel("touch-while-paused", "touched while the limit was paused: level spent");
				return;
			}
			if (!b.EntryOpen) { cancel("entry-expired", "pending limit cancelled at the entry cut-off"); return; }
			if (b.Blackout || b.News || !b.Rth)
			{
				if (!Paused) ev(b.Blackout ? "event-blackout" : b.News ? "news" : "entry-cutoff", Px() + " limit paused" + (b.Rth ? "" : " outside RTH value bars"));
				Paused = true;
				return;
			}
			Paused = false;
			int q = size(side, Edge, Structural, Stop);
			if (q < 1) { cancel("size-0", "recomputed q 0 while pending: limit cancelled, not resent"); return; }
			if (q != Q) Act |= _Dv06Act.Plan;
			Q = q;
			Act |= _Dv06Act.SendLimit;
			Working = true;
		}

		private void cancel(string key, string detail)
		{
			ev(key, Px() + " " + detail);
			Act |= _Dv06Act.Disarm;
			clearSetup(); State = Done;
		}

		/// <summary>Steps (3) and (4): the window-start evaluation, or a setup kept pending by a block, then the arm and the first send.</summary>
		public void SetupStep(_Dv06Bar b, Func<int, double, double, double, int> size)
		{
			if (State == Setup) { tryArm(b, size, false); return; }
			if (!NeedsEvaluation(b)) return;
			evaluate(b, size);
		}

		private void evaluate(_Dv06Bar b, Func<int, double, double, double, int> size)
		{
			Evaluated = true; EvalNow = true;
			EvalSpan = b.RthHigh - b.RthLow; EvalMove = b.Close - b.RthOpen;
			EvalDir = _Dv06Rules.TrendDir(b.Close, b.RthOpen, b.RthHigh, b.RthLow, TrendFrac);
			State = Done;   // no setup unless one is found below (no attempt arises)
			if (EvalDir == 0) { ev("no-trend", "move(" + _Dv06Rules.Num(EvalMove) + ") span(" + _Dv06Rules.Num(EvalSpan) + ") below TrendDayFrac(" + _Dv06Rules.Num(TrendFrac) + ") x span"); return; }
			if (!(b.Atr > 0)) { ev("warmup", "ATR20d not warm (M-DAILY on Data2)"); return; }
			HvnCount = b.HvnPeak == null ? 0 : b.HvnPeak.Length;
			if (!b.ProfileOk || HvnCount == 0) { ev("no-profile", "level profile missing, coverage(" + _Dv06Rules.Num(b.Coverage) + ") < " + _Dv06Rules.Num(_Dv06Rules.MinCoverage) + " or no HVN (hvns " + HvnCount + ")"); return; }
			int k = _Dv06Rules.PickHvn(EvalDir, b.HvnPeak, b.RthHigh, b.RthLow);
			if (k < 0) { ev("no-profile", "no HVN with a peak"); return; }
			int side = EvalDir;
			PickPeak = b.HvnPeak[k]; PickLow = b.HvnLow[k]; PickHigh = b.HvnHigh[k];
			double edge = TickGrid.Round(EPriceRole.LimitEntry, side > 0, _Dv06Rules.NearEdge(side, PickLow, PickHigh), Tick);   // GX spec rev 1.4 §4.14.4 step 1: the limit, the harder way
			Side = side; Edge = edge; LevelNow = true;
			if (!_Dv06Rules.EdgeSideOk(side, edge, b.Close))
			{
				ev(side > 0 ? "edge-not-below" : "edge-not-above", Px() + " not strictly " + (side > 0 ? "below" : "above") + " the window-start close(" + _Dv06Rules.Num(b.Close) + ")");
				clearSetup(); return;
			}
			if (_Dv06Rules.Touched(side, b.High, b.Low, edge))
			{
				ev("edge-touched", Px() + " window-start bar already at the edge (first touch spent)");
				clearSetup(); return;
			}
			Atr = b.Atr;
			// GX spec rev 1.4 §4.14.4 steps 2, 3 and 5: the structural stop, the widened stop and the target on the tick grid, stops and target away from the edge
			Structural = TickGrid.Round(EPriceRole.Stop, side > 0, _Dv06Rules.StructuralStop(side, edge, Atr, side > 0 ? StopFracLong : StopFracShort), Tick);
			Stop = TickGrid.Round(EPriceRole.Stop, side > 0, _Dv06Rules.Widen(side, edge, Structural, FloorTicks * Tick), Tick);
			Target = TickGrid.Round(EPriceRole.Target, side > 0, _Dv06Rules.Target(side, edge, Atr, side > 0 ? TargetFracLong : TargetFracShort), Tick);
			State = Setup;
			tryArm(b, size, true);
		}

		private void tryArm(_Dv06Bar b, Func<int, double, double, double, int> size, bool windowStart)
		{
			int side = Side;
			if (!windowStart && _Dv06Rules.Touched(side, b.High, b.Low, Edge)) { ev("touch-while-blocked", Px() + " touched before the arm: level spent (attempt kept)"); clearSetup(); State = Done; return; }
			// Section 4 step 3: the structural and the widened stop are checked against the planned entry (the edge) before proposeSize.
			if (!_Dv06Rules.StopOk(side, Edge, Structural, Tick) || !_Dv06Rules.StopOk(side, Edge, Stop, Tick))
			{
				AttemptUsed = true;
				ev("stop-beyond-entry", Px() + " structuralStop(" + _Dv06Rules.Num(Structural) + ") or widenedStop(" + _Dv06Rules.Num(Stop) + ") not at least 1 tick beyond the edge: attempt used");
				clearSetup(); State = Done; return;
			}
			if (!_Dv06Rules.TargetOk(side, Target, Edge, Tick))
			{
				AttemptUsed = true;
				ev("no-target", Px() + " target(" + _Dv06Rules.Num(Target) + ") not at least 1 tick beyond the edge: attempt used");
				clearSetup(); State = Done; return;
			}
			if (b.RollWindow) { ev("roll-window", Px() + " roll-window day: no arm (attempt kept)"); clearSetup(); State = Done; return; }
			if (b.Blackout) { ev("event-blackout", Px() + " tier-1 blackout: setup kept pending"); return; }
			if (b.News) { ev("news", Px() + " inside the news window: setup kept pending"); return; }
			if (!b.EntryOpen) { ev("entry-cutoff", Px() + " entryOpen() false: no arm (attempt kept)"); clearSetup(); State = Done; return; }
			if (!b.Rth) return;   // kept pending until the next RTH value bar
			if (b.PositionOpen) { ev("position-open", Px() + " a position is open: setup kept pending"); return; }
			if (AttemptUsed) { ev("attempt-used", Px() + " the day's attempt is used"); clearSetup(); State = Done; return; }
			if (sideOff(side)) { AttemptUsed = true; ev("side-off", Px() + " blocked by Side: attempt used"); clearSetup(); State = Done; return; }
			int q = size(side, Edge, Structural, Stop);
			if (q < 1) { AttemptUsed = true; ev("size-0", Px() + " sizer q 0 at the arm: attempt used"); clearSetup(); State = Done; return; }
			Q = q; AttemptUsed = true;
			State = Pending; Working = true; Paused = false; ArmedNow = true;
			Act |= _Dv06Act.Plan | _Dv06Act.SendLimit;
		}
	}
}

#if !DV06_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _DV_06_EndOfTrend : _VolumeProfileFuturesBase
	{
		// Spec 48 section 8.1: typed nested enum.
		public enum ESide { Both, LongOnly, ShortOnly }          // default Both

		private const string ID = "DV-06";
		private const string RulesVersion = "spec48-rev1.2";

		[Input] public ESide Side { get; set; }
		[Input] public int WindowStartHHMM { get; set; }
		[Input] public double TrendDayFrac { get; set; }
		[Input] public int LevelLookbackMinutes { get; set; }
		[Input] public double StopAtrFracLong { get; set; }
		[Input] public double StopAtrFracShort { get; set; }
		[Input] public double TargetAtrFracLong { get; set; }
		[Input] public double TargetAtrFracShort { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview section 7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		public _DV_06_EndOfTrend(object _ctx) : base(_ctx)
		{
			Side = ESide.Both;
			WindowStartHHMM = 1400; TrendDayFrac = 0.7; LevelLookbackMinutes = 180;
			StopAtrFracLong = 0.15; StopAtrFracShort = 0.15;
			TargetAtrFracLong = 0.15; TargetAtrFracShort = 0.15;
			NewsExitMinutes = 0; NoEntryMinutesBeforeFlat = 25;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "DV"; } }

		private IOrderPriced m_le, m_se;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private readonly _Dv06Book m_bk = new _Dv06Book();
		private bool m_cfgLogged, m_floorResolved, m_deferTouch;
		private int m_floorTicks, m_plannedQty;

		// Trade state.
		private bool m_inTrade;
		private int m_side, m_tradeQty;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR;

		protected override void Create()
		{
			base.Create();
			RangeProfiles.enabled = true;
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			NeedsDaily = true; DailyConfig.dataStream = 2; DailyConfig.atrLength = _Dv06Rules.AtrLength; DailyConfig.atrRestartOnRoll = false;   // spec 48 section 3: ATR20d from the Data2 daily series
			GxOrderPrefix = "DV06"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650)
			m_le = OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, "DV06LE", EOrderAction.Buy));
			m_se = OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, "DV06SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			// M-DAILY (spec 48 section 3): ATR20d from the Data2 daily series, carried over the roll (owner 2026-11-16, PR #46). Re-applied before base.StartCalc.
			NeedsDaily = true; DailyConfig.dataStream = 2; DailyConfig.atrLength = _Dv06Rules.AtrLength; DailyConfig.atrRestartOnRoll = false;
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22: the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _Dv06Rules.InputProblems(WindowStartHHMM, TrendDayFrac, LevelLookbackMinutes, StopAtrFracLong, StopAtrFracShort, TargetAtrFracLong, TargetAtrFracShort, NewsExitMinutes, NoEntryMinutesBeforeFlat);
			if (!Enum.IsDefined(typeof(ESide), Side)) bad.Add("Side is not a defined ESide");
			if (bad.Count > 0)
			{
				trace(ETraceLevel.Error, ID + " Error: invalid inputs: " + string.Join("; ", bad.ToArray()));
				throw new ArgumentException("_DV_06_EndOfTrend: invalid inputs: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false; m_deferTouch = false; m_plannedQty = 0;
			m_bk.ResetRun();
			resetTrade();
		}

		private void resetTrade()
		{
			m_inTrade = false; m_side = 0; m_tradeQty = 0;
			m_fill = 0; m_mfe = 0; m_mae = 0; m_netAtEntry = 0; m_oneR = 0;
		}

		/// <summary>optionalCostFloor(1) (Ettienne 2026-12-20, all signals): a symbol with no cost row logs one startup Warning and gets no floor (0: the stop
		/// is not widened); a known floor is used; a symbol with a cost row but an unknown floor, or no profile, still goes through requireCostFloor
		/// (Error + throw unknown-field:cost). Resolved once per run (reset in resetRun).</summary>
		private void ensureFloor()
		{
			if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }
		}

		// Coder 2026-11-22 (owner 22:50 CT): catalogue 2.1 "no new entries after 15:30" as the NoEntryMinutesBeforeFlat input (default 25; 0 = off). gxPastFlatCutoff is
		// false in the evening Globex session, so the limit is also resent only on RTH value bars (spec 48 section 5 (f)).
		private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }   // #146 date-aware cutoff

		/// <summary>Spec 48 section 4 intra-bar order: (00) rollResetOn(1) before any early return; (0) the day reset; (1) the pending-limit lifecycle; (2)
		/// GxInvalidate cleared when flat, GxMinutesToNews, exitBar (then a deferred touch of a working limit); (3) the window-start evaluation; (4) the first send.</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;

			// (00) roll reset, before any early return, and (0) the day reset
			bool rollReset = rollResetOn(1);
			DateTime day = tradingDayKey(Bars.Time[0]);
			m_bk.Begin(day, rollReset);
			syncBook();
			m_deferTouch = false;
			int pos = StrategyInfo.MarketPosition;
			if (!m_cfgLogged) logCfg();
			DateTime et = ToEastern(Bars.Time[0]);
			_Dv06Bar b = readBar(day, et, pos);
			act(b);   // roll-window / day-reset cancels: disarm GX while flat

			if (pos != 0 && !m_inTrade) onFill(pos);

			// (1) the pending-limit lifecycle, before exitBar. A working limit whose bar trades at or through the edge may have filled and been closed on this
			// bar: GX only drops the arm inside exitBar(), so that touch is judged after exitBar() (as PS-12 after the Analyst audit of #295).
			if (pos == 0 && !m_inTrade && m_bk.State == _Dv06Book.Pending)
			{
				m_deferTouch = m_bk.Working && _Dv06Rules.Touched(m_bk.Side, b.High, b.Low, m_bk.Edge);
				if (!m_deferTouch) { m_bk.Lifecycle(b, sizeFor); act(b); }
			}

			// (2)
			if (pos != 0) track();
			else if (GxInvalidate) GxInvalidate = false;
			GxMinutesToNews = minutesToNews();
			exitBar();
			pos = StrategyInfo.MarketPosition;
			if (pos != 0) { afterExitBar(); return; }
			if (m_inTrade) onFlat();
			if (m_deferTouch)
			{
				m_deferTouch = false;
				if (!m_inTrade && m_bk.State == _Dv06Book.Pending)
				{
					if (!GxArmed) { m_bk.Filled(); m_bk.Exited(); logFillExit(b); return; }   // same-bar fill and exit: the attempt stays used, never resent
					m_bk.Lifecycle(b, sizeFor); act(b);   // not filled: the touch spends the level (touch-unfilled)
				}
			}

			// (3) the window-start evaluation (or a setup kept pending by a block) and (4) the first send
			if (m_bk.State == _Dv06Book.None || m_bk.State == _Dv06Book.Setup)
			{
				b.PositionOpen = pos != 0;
				if (m_bk.NeedsEvaluation(b)) readWindowStart(b);
				m_bk.SetupStep(b, sizeFor);
				act(b);
			}
		}

		private void syncBook()
		{
			m_bk.Tick = orderTick(); m_bk.Bpv = bpv(); m_bk.FloorTicks = m_floorTicks;
			m_bk.LongAllowed = Side != ESide.ShortOnly; m_bk.ShortAllowed = Side != ESide.LongOnly;
			m_bk.WindowStart = _Dv06Rules.HhmmToTime(WindowStartHHMM);
			m_bk.TrendFrac = TrendDayFrac;
			m_bk.StopFracLong = StopAtrFracLong; m_bk.StopFracShort = StopAtrFracShort;
			m_bk.TargetFracLong = TargetAtrFracLong; m_bk.TargetFracShort = TargetAtrFracShort;
		}

		private _Dv06Bar readBar(DateTime day, DateTime et, int pos)
		{
			var b = new _Dv06Bar();
			b.Day = day; b.CloseEt = et.TimeOfDay; b.High = Bars.High[0]; b.Low = Bars.Low[0]; b.Close = Bars.Close[0];
			b.Rth = IsRthValueBarEt(et);   // spec 48 section 2: RTH by ET close time, never IsRth()
			b.EntryOpen = entryOpen(); b.Blackout = EventBlackout; b.News = newsWindow();
			b.RollWindow = IsRollWindow(day) || rollOn(1);
			b.PositionOpen = pos != 0;
			return b;
		}

		/// <summary>Section 4 step 2 inputs on the window-start bar: the session statistics, ATR20d and the level profile of the bars closing in
		/// (max(t1 - LevelLookbackMinutes, the 09:30 ET bar), t1].</summary>
		private void readWindowStart(_Dv06Bar b)
		{
			SessionStats s = Session;
			if (s != null) { b.RthOpen = s.rthOpen; b.RthHigh = s.rthHigh; b.RthLow = s.rthLow; }
			b.Atr = DailyContext != null ? DailyContext.Atr20d : double.NaN;
			if (_Dv06Rules.TrendDir(b.Close, b.RthOpen, b.RthHigh, b.RthLow, TrendDayFrac) == 0 || !(b.Atr > 0)) return;   // no profile needed (no-trend / warmup)
			DateTime t1 = Bars.Time[0];
			TimeSpan t0Et = _Dv06Rules.LevelStartEt(b.CloseEt, SessionClock.RthStart, LevelLookbackMinutes);
			DateTime t0 = t1 - (b.CloseEt - t0Et);   // the exchange-time stamp of the clamped ET start (same offset within the session)
			VpExtra prof = null;
			try { prof = RangeProfileAfter(1, t0, t1); } catch (Exception) { prof = null; }
			RangeStats st = prof != null ? RangeStatsOf(prof) : null;
			b.Coverage = st != null ? st.coverage : double.NaN;
			b.ProfileOk = prof != null && st != null && st.coverage >= _Dv06Rules.MinCoverage;
			if (!b.ProfileOk || prof.hvns == null) return;
			int n = prof.hvns.Count;
			b.HvnLow = new double[n]; b.HvnHigh = new double[n]; b.HvnPeak = new double[n];
			for (int i = 0; i < n; i++) { Node h = prof.hvns[i]; b.HvnLow[i] = h.low; b.HvnHigh[i] = h.high; b.HvnPeak[i] = h.peak; }
		}

		private int sizeFor(int side, double entry, double structural, double widened) { return proposeSize(side, entry, structural, widened); }

		private void act(_Dv06Bar b)
		{
			string at = " at " + _Dv06Rules.Clock(b.CloseEt) + " ET";
			if (m_bk.EvalNow) { m_bk.EvalNow = false; logDay(b); }
			if (m_bk.LevelNow) { m_bk.LevelNow = false; logLevel(b); }
			foreach (string e in m_bk.Events)
			{
				int k = e.IndexOf('|');
				logSkip(e.Substring(0, k), e.Substring(k + 1) + at);
			}
			m_bk.Events.Clear();
			if ((m_bk.Act & _Dv06Act.Disarm) != 0 && GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
			bool send = (m_bk.Act & _Dv06Act.SendLimit) != 0, plan = (m_bk.Act & _Dv06Act.Plan) != 0;
			m_bk.Act = _Dv06Act.None;
			if (!send) return;
			int side = m_bk.Side;
			string name = side > 0 ? "DV06LE" : "DV06SE";
			if (plan || m_bk.Q != m_plannedQty || !GxArmed)
			{
				configureGx(m_bk.Edge, m_bk.Target);
				double gxStop = exitPlan(side > 0, m_bk.Edge, m_bk.Structural, m_bk.Q, market_(m_bk.Structural), name);
				if (double.IsNaN(gxStop))
				{
					logSkip("stop-beyond-entry", m_bk.Px() + " GX exitPlan rejected the plan" + at);
					m_bk.State = _Dv06Book.Done; m_bk.Working = false;
					if (GxArmed) exitDisarm();
					return;
				}
				m_plannedQty = m_bk.Q;
			}
			if (side > 0) (entryOpen() ? m_le : null)?.Send(m_bk.Edge, m_bk.Q);
			else (entryOpen() ? m_se : null)?.Send(m_bk.Edge, m_bk.Q);
			if (m_bk.ArmedNow) { m_bk.ArmedNow = false; logArm(name, side); }
		}

		private void logDay(_Dv06Bar b)
		{
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " DAY time(" + _Dv06Rules.Clock(b.CloseEt) + ") move(" + _Dv06Rules.Num(m_bk.EvalMove) + ") span(" + _Dv06Rules.Num(m_bk.EvalSpan) + ") frac("
				+ (m_bk.EvalSpan > 0 ? _Dv06Rules.Num(m_bk.EvalMove / m_bk.EvalSpan) : "NaN") + ") dir(" + m_bk.EvalDir + ") atr20d(" + _Dv06Rules.Num(b.Atr) + ")");
		}

		private void logLevel(_Dv06Bar b)
		{
			if (!journalOn()) return;
			trace(ETraceLevel.Journal, ID + " LEVEL hvns(" + m_bk.HvnCount + ") peak(" + _Dv06Rules.Num(m_bk.PickPeak) + ") low(" + _Dv06Rules.Num(m_bk.PickLow) + ") high(" + _Dv06Rules.Num(m_bk.PickHigh)
				+ ") edge(" + _Dv06Rules.Num(m_bk.Edge) + ") close(" + _Dv06Rules.Num(b.Close) + ") cov(" + _Dv06Rules.Num(b.Coverage) + ")");
		}

		private void logArm(string name, int side)
		{
			if (!journalOn()) return;
			journalArm(name, m_bk.Edge, m_bk.Stop, m_bk.Target, null);
			trace(ETraceLevel.Journal, ID + " ARM " + name + " side(" + side + ") edge(" + _Dv06Rules.Num(m_bk.Edge) + ") stop(" + _Dv06Rules.Num(m_bk.Structural) + ") widenedStop(" + _Dv06Rules.Num(m_bk.Stop)
				+ ") target(" + _Dv06Rules.Num(m_bk.Target) + ") q(" + m_bk.Q + ") atr20d(" + _Dv06Rules.Num(m_bk.Atr) + ")");
		}

		private void logFillExit(_Dv06Bar b)
		{
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " FILL-EXIT time(" + _Dv06Rules.Clock(b.CloseEt) + "): the limit filled and GX closed the trade on the same bar (" + (GxLastCloseReason ?? "") + "): attempt used, no resend");
		}

		private void configureGx(double plannedEntry, double target)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = ETargetMode.SingleTarget;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = -1;
			GxConfig.MaxHoldDays = 0;
			GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;
			GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;
			GxConfig.NewsExitMinutes = NewsExitMinutes;
		}

		private ExitMarket market_(double structural)
		{
			ExitMarket mkt = new ExitMarket();
			mkt.Tick = orderTick(); mkt.FloorTicks = m_floorTicks;   // rev 1.4 §4.14.2 item 1: MinMove / PriceScale
			try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			mkt.EntryStop = structural;
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);
			return mkt;
		}

		private void onFill(int pos)
		{
			m_inTrade = true;
			m_side = pos > 0 ? +1 : -1;
			m_bk.Filled();   // the attempt stays used
			m_fill = StrategyInfo.AvgEntryPrice;
			m_mfe = 0; m_mae = 0; m_netAtEntry = NetProfit;
		}

		private void track()
		{
			double hi = Bars.High[0], lo = Bars.Low[0];
			if (m_side > 0) { m_mfe = Math.Max(m_mfe, hi - m_fill); m_mae = Math.Max(m_mae, m_fill - lo); }
			else { m_mfe = Math.Max(m_mfe, m_fill - lo); m_mae = Math.Max(m_mae, hi - m_fill); }
		}

		private void afterExitBar()
		{
			ExitPosition p = GxPosition;
			if (p == null) return;
			if (p.InitialRPrice > 0) m_oneR = p.InitialRPrice;
			if (p.Qty > 0) m_tradeQty = p.Qty;
		}

		private void onFlat()
		{
			string r = GxLastCloseReason ?? "";
			if (string.IsNullOrEmpty(r)) r = Environment.ApplicationCode == EApplicationCode.Portfolio ? "MM" : "UNKNOWN";
			double pnl = NetProfit - m_netAtEntry;
			double rDollars = m_oneR * bpv() * Math.Max(1, m_tradeQty);
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Dv06Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ")");
			resetTrade();
			m_bk.Exited();   // one setup per day: nothing more today
			GxInvalidate = false;
		}

		private double lastExitPrice()
		{
			try
			{
				IMarketPosition held = Positions != null && Positions.Count > 1 ? Positions[1] : CurrentPosition;
				if (held != null && held.ClosedTrades != null && held.ClosedTrades.Count > 0)
				{
					ITrade t = held.ClosedTrades[held.ClosedTrades.Count - 1];
					if (t != null && t.ExitOrder != null) return t.ExitOrder.Price;
				}
			}
			catch (Exception) { }
			return Bars.Open[0];
		}

		private double bpv() { try { return Bars.Info.BigPointValue; } catch (Exception) { return 0; } }

		private void logCfg()
		{
			m_cfgLogged = true;
			ensureFloor();
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") WindowStart(" + WindowStartHHMM.ToString(CultureInfo.InvariantCulture) + ") TrendDayFrac(" + _Dv06Rules.Num(TrendDayFrac)
				+ ") LevelLookback(" + LevelLookbackMinutes + ") StopAtrFrac(" + _Dv06Rules.Num(StopAtrFracLong) + "/" + _Dv06Rules.Num(StopAtrFracShort) + ") TargetAtrFrac(" + _Dv06Rules.Num(TargetAtrFracLong) + "/" + _Dv06Rules.Num(TargetAtrFracShort)
				+ ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ") daily(Data" + DailyConfig.dataStream + ") newsExitMin(" + (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off") + ") cutOffMin(" + NoEntryMinutesBeforeFlat
				+ ") sizing(" + SizingMode + " risk " + _Dv06Rules.Num(RiskPct) + ") family(" + PortfolioFamily + ")");
		}

		private double minutesToNews()
		{
			if (NewsExitMinutes <= 0) return double.NaN;
			try { var e = EventCalendar; return e != null ? e.MinutesTo(EEventTier.T1) : double.NaN; } catch (Exception) { return double.NaN; }
		}

		/// <summary>Prog 7.6: 0 < MinutesTo(T1) < NewsExitMinutes + bar minutes blocks new entries (PS-25:1069).</summary>
		private bool newsWindow()
		{
			if (NewsExitMinutes <= 0) return false;
			double m = minutesToNews();
			return !double.IsNaN(m) && m > 0 && m < NewsExitMinutes + barMinutes(1);
		}

		/// <summary>Bar minutes of a stream (private per strategy, as PS-19:798): 1 for a non-minute or unreadable resolution.</summary>
		private int barMinutes(int ds)
		{
			try { Resolution r = BarsOfData(ds).Info.Resolution; if (r.Type == EResolution.Minute && r.Size > 0) return (int)r.Size; } catch (Exception) { }
			return 1;
		}
	}
}
#endif
