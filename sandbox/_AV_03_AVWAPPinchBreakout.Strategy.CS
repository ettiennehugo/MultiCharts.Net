// ## 1. Identity
// Catalogue ID: AV-03
// ID mapping: AV-03 -> _AV_03_AVWAPPinchBreakout.Strategy.CS (class _AV_03_AVWAPPinchBreakout).
// Name: AV-03 AVWAP pinch breakout (Shannon), with the merged A2-02 left offline
// Header version: 2
// Rules version: specs/strategies/46-av-03-avwap-pinch-breakout.md Rev 1.3 (2026-12-28; Rev 1.2 locked, Rev 1.3 pinch overlap). Full-spec rebuild in place of the 2026-11-15 sandbox port;
// the file and class name are kept (spec 46 section 14 item 14).
// Study class: _AV_03_AVWAPPinchBreakout
// File: sandbox/_AV_03_AVWAPPinchBreakout.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/trading-idea-catalogue.md heading for AV-03 (with the merged A2-02); specs/strategies/46-av-03-avwap-pinch-breakout.md Rev 1.3.
// Taken from the source: the Rules line of the catalogue heading and the locked section 14 decisions of spec 46.
// Research assumption: the swing anchors are the latest confirmed 60-minute AtrZigZag swing high and low (PRICEACTION on Data2, 3 x ATR(20, 60m)); both AVWAPs are
// accumulated here from closed 60-minute bars from each extreme bar (the AV-01 pattern, no M-AVWAP). The merged A2-02 daily four-anchor arm is not built here; it runs
// offline as an event study first (spec 46 section 14 item 12). The first-HL entry and the trail-on-the-surviving-AVWAP target are not built (items 6 and 9).
//
// ## 3. Hypothesis
// Mechanism: when the AVWAP from the last significant high and the AVWAP from the last significant low converge, both cohorts share one average cost; whichever side
// price is accepted on, the other cohort is underwater and must cover or liquidate.
// Link: specs/trading-idea-catalogue.md, the AV-03 heading. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: a pinch run of >= PinchBars (5) consecutive closed 60-minute bars with |AVWAP_H - AVWAP_L| <= PinchAtr (0.5) x ATR14(60m) (equality qualifies) and the bar's
// range overlapping the AVWAP band (low <= upper and high >= lower; Ettienne 2026-12-28, option A); break 1 = the very next 60-minute close strictly beyond the outer AVWAP + delta60
// (the break test comes first on the bar after a qualified run, so a breakout bar that still overlaps the band is break 1, not a sixth pinch bar), break 2 = the next 60-minute close also beyond it,
// in the direction of the 20-day trend (prior daily close vs SMA20; Direction = Both trades either way).
// Management: no break-even, no trail, no adds. GX holds the trade overnight.
// Exit: GX stop AV03LS / AV03SS at the opposite AVWAP -/+ delta60 (cost-floored), GX target AV03LT / AV03ST at 2 x the pinch-period range, the GX hold deadline (10 sessions
// counting the entry session), the news exit, or the pre-splice roll flatten (GxInvalidate at the 15:45 ET bar of the last session before the Table roll date).
//
// ## 5. Timing
// Signal evaluated: closed Data1 bars only; the pinch and the breaks on closed 60-minute Data2 bars (M-MTF HtfClosedBar), detected on the Data1 bar that closes with them.
// Intra-bar order (spec 46 section 4): (00) rollResetOn(1) on every closed Data1 bar before any early return (anchors, AVWAPs, run and break dropped); (1) the pre-splice
// roll flatten flag; (2) GxInvalidate cleared when flat, GxMinutesToNews = minutesToNews(), exitBar; (3) the market-entry check (unfilled: exitDisarm + unfilled; filled and
// closed on the fill bar: a completed trade); (4) the Data2 guard, a new closed 60-minute bar into the ring and ATR14, the anchors and AVWAPs, then the pinch, breaks and entry.
// Order sent: market AV03LE / AV03SE on the Data1 bar that closes with break 2; break 2 must be an RTH value bar (IsRthValueBarEt) with ET close from 10:00 ET to 16:00 ET
// and entryOpen() true. An evening or overnight break 2 (for example 19:00 or 20:00 ET, where entryOpen() is true) skips outside-window.
// Can fill: the next Data1 bar's open. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: one position at most, long or short (Side), the size q from the shared sizer.
// Re-entry: one attempt per qualified pinch run, consumed at break 2 by the entry or by any skip there; a new trade needs a new qualified run.
// Same session after a stop: no rule beyond the one attempt per run.
//
// ## 7. Instruments
// Market tag: futures
// Typical: ES first; NQ, CL, GC and ZN as replication (catalogue AV-03). MiniPC dxFeed has no 2024 1-minute @CL or @GC history.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 60-minute (anchors, AVWAPs, pinch). Data3 = 1-day (SMA20, ADV20, AdvDataStream).
// Data1: @ES 1-minute, 24h Globex template, dxFeed continuous unadjusted (execution and GX). Tests use data through 2024-12-31 only.
// Data2: @ES 60-minute, the same symbol: the AtrZigZag anchors, both AVWAPs, ATR14(60m), the pinch and the break closes. With Data2 not 60-minute the strategy logs one Warning and takes no trades.
// Further series: Data3 = 1-day, the same symbol: M-DAILY SMA20 trend (DailyConfig.dataStream = 3, smaLength = 20) and the ThreeCap ADV20 (the research chart sets AdvDataStream = 3).
// Warmup: 14 closed 60-minute bars for ATR14(60m), a confirmed swing high and swing low, and 20 daily closes for the SMA20 (else warmup).
//
// ## 9. Entry and filters
// All of these must be true at break 2: the qualified run and both breaks, the trend (WithTrend), break 2 an RTH value bar with ET close in [10:00, 16:00] and entryOpen(),
// not a roll-window day (IsRollWindow(day) || rollOn(1)) and not the roll lead, no tier-1 EventBlackout, not inside the NewsExitMinutes window, flat, Side allows the side,
// a pinch-period range >= 1 tick, the widened stop >= 1 tick beyond the planned entry, and a sizer q >= 1.
// Skip when (logSkip, Info, rate-limited per reason per trading day): warmup, anchor-changed, no-follow-through, against-trend, outside-window, stop-beyond-entry, no-target,
// size-0, side-off, roll-window, roll-lead, event-blackout, news, position-open, unfilled; no-break at Verbose.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, plannedEntry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview section 7.8.1), or FixedContracts in the
// mechanics mode (section 17). The entry order sends q; GX plans q lots.
// Risk limit: qR keeps q x the stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity; q < 1 skips (size-0), never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: market AV03LE / AV03SE (Contracts.UserSpecified), sent only through entryOpen() on the Data1 bar that closes with break 2.
// Exit orders: GX only (prefix AV03): AV03LS / AV03SS stop, AV03LT / AV03ST target, AV03LX / AV03SX market exits, AV03LF / AV03SF protective stop. Hold up to 10 sessions (MaxHoldDays is 9 sessions after the entry session); flatten before a roll splice.
// Fill assumption: next bar open for the market entry. IOG is off.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions. This file does not set a fee or a slippage number.
//
// ## 12. Trade management
// While open: GxMinutesToNews = minutesToNews() and exitBar on every closed Data1 bar. The pre-splice roll flatten sets GxInvalidate at or after the 15:45 ET bar of the last
// session before the Table roll date (rollResetOn(1) only as a fallback). A new anchor while a position is open does not touch the trade. GxInvalidate is cleared whenever flat.
//
// ## 13. Exits
// Hard stop: long the lower AVWAP at break 2 - delta60 (short the upper AVWAP + delta60), widened once to m_floorTicks ticks from the planned entry when closer; GX EntryProvided.
// Target: planned entry + TargetRangeMultLong (2.0) x the pinch-period range (short: - TargetRangeMultShort x range); SingleTarget, Points.
// Time exit: GX HoldOvernight; MaxHoldDays = MaxHoldSessions (9) exits at the flat-by cutoff of the 9th open trading date after the entry session (10 sessions counting
// the entry session; GX HoldDeadline counting, as A2-14).
// Invalidation: none beyond the roll flatten.
// Roll: pre-splice flatten through _Av03Rules.SessionsToRoll / RollFlattenDue (AV-01 rule) and GxInvalidate; rollResetOn(1) only as a fallback on the splice bar.
//
// ## 14. Regimes
// Suitable: a compression between the swing-high and swing-low AVWAPs that resolves with the 20-day trend.
// Unsuitable: false breaks; roll weeks (anchors are within-contract only).
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "AV").
// Engines enabled: M-PA AtrZigZag on Data2 (PriceActionConfig, atrMultiple = AnchorK, atrLength 20), M-DAILY (NeedsDaily, DailyConfig.dataStream 3, smaLength 20,
// atrRestartOnRoll false), F-SESS, M-EVENT (T1 -2/+10), M-INSTR (cost floor, margin), embedded GX. The anchor AVWAPs are local accumulators (no M-AVWAP). _DvpEngine and _TodNormaliser are not used.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, contract years 2000-2035, RollTableFromProfile; Off on a non-futures symbol), with the other protected settings set in code. They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed bar for a later bar; the 60-minute bars are closed bars only (HtfClosedBar); the trend uses the prior completed daily close.
// Repaint: the zigzag swing is usable only from its confirmation time; the AVWAP is back-filled from the extreme bar at confirmation.
// Survivorship: Not applicable
// Rolls: RollDetection Table; anchors, AVWAPs, the pinch run and any break are dropped on rollResetOn(1), and a later pivot whose extreme is not after that roll bar is ignored,
// so a pinch never spans a splice; no entry on a roll-window day or in the roll lead; a held trade is flattened before the splice.
// Data quality: Not yet verified on a chart.
// Other: DailyContext.Sma200 is the SMA of DailyConfig.smaLength closes, so with 20 it is the SMA20 (the property name is misleading).
//
// ## 17. Parameters
// Each [Input] below is one of this strategy's own parameters. TraceLevel stays on the base.
//
// Input: Side
// Purpose: the direction filter (spec 46 section 4 step 8; locked section 14 item 13).
// Default: Both
// Units: enum ESide
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly skips a short signal and ShortOnly a long signal at break 2 (side-off, the run's attempt is used).
// Interactions: Direction filters by the 20-day trend after Side.
// Fixed or research-tuned: fixed
//
// Input: Direction
// Purpose: trade only with the 20-day trend, or either way (spec 46 section 4 step 4; locked section 14 item 5).
// Default: WithTrend
// Units: enum EDirection
// Range: WithTrend, Both
// Effect: WithTrend: a long needs PrevClose > SMA20 and a short PrevClose < SMA20 (equal skips against-trend, SMA20 not ready skips warmup); Both logs the trend only.
// Interactions: Side; the SMA20 is DailyContext.Sma200 on Data3 with smaLength 20.
// Fixed or research-tuned: sweep axis {WithTrend, Both} (catalogue AV-03)
//
// Input: AnchorK
// Purpose: the zigzag reversal of the swing anchors (spec 46 section 3; locked section 14 item 2).
// Default: 3.0
// Units: multiples of ATR(20) of the 60-minute Data2 series (not a percentage)
// Range: > 0
// Effect: PriceActionConfig.atrMultiple = AnchorK on Data2; a larger value confirms fewer, more significant swings. Shared by both anchors.
// Interactions: each new swing high or low restarts its AVWAP and resets the pinch run.
// Fixed or research-tuned: fixed (catalogue AV-03 k = 3)
//
// Input: PinchAtr
// Purpose: the maximum AVWAP spread for a pinch bar (spec 46 section 4 step 2; locked section 14 item 3).
// Default: 0.5
// Units: multiples of ATR14(60m) (not a percentage)
// Range: > 0
// Effect: a 60-minute bar is a pinch bar when upper - lower <= PinchAtr x ATR14(60m) (equality qualifies) and its range overlaps the AVWAP band (low <= upper and high >= lower; Ettienne 2026-12-28, option A).
// Interactions: PinchBars sets the run length that qualifies.
// Fixed or research-tuned: sweep axis {0.5, 1.0} (catalogue AV-03)
//
// Input: PinchBars
// Purpose: the minimum pinch run (spec 46 section 4 step 2; locked section 14 item 3).
// Default: 5
// Units: consecutive closed 60-minute bars
// Range: >= 1
// Effect: a run of >= PinchBars pinch bars qualifies; the bar right after it can be break 1.
// Interactions: the pinch-period range (run high - run low) sets the target distance.
// Fixed or research-tuned: fixed (catalogue AV-03)
//
// Input: DeltaMinTicksLong, DeltaMinTicksShort
// Purpose: the minimum delta60 of the break and the stop (spec 46 sections 3 and 5; catalogue section 2.1).
// Default: 2 ticks each
// Units: ticks
// Range: >= 0
// Effect: delta60 = max(DeltaMinTicks x tick, DeltaAtr x ATR14(60m)) per side.
// Interactions: break: close beyond the outer AVWAP + delta60; stop: the opposite AVWAP -/+ delta60.
// Fixed or research-tuned: fixed (catalogue section 2.1)
//
// Input: DeltaAtrLong, DeltaAtrShort
// Purpose: the ATR part of delta60 (spec 46 sections 3 and 5; catalogue section 2.1).
// Default: 0.10 each
// Units: multiples of ATR14(60m) (not a percentage)
// Range: >= 0
// Effect: delta60 = max(DeltaMinTicks x tick, DeltaAtr x ATR14(60m)) per side.
// Interactions: a larger delta60 needs a stronger break and places the stop further out.
// Fixed or research-tuned: fixed (catalogue section 2.1)
//
// Input: TargetRangeMultLong, TargetRangeMultShort
// Purpose: the target distance (spec 46 section 5; locked section 14 item 9).
// Default: 2.0 each
// Units: multiples of the pinch-period range (not a percentage)
// Range: > 0
// Effect: target = planned entry +/- TargetRangeMult x (run high - run low); GxConfig.FinalTargetValue in Points.
// Interactions: a pinch-period range below 1 tick skips no-target.
// Fixed or research-tuned: fixed (catalogue AV-03)
//
// Input: MaxHoldSessions
// Purpose: the time stop (spec 46 section 5; locked section 14 item 10).
// Default: 9
// Units: GX MaxHoldDays, trading sessions after the entry session
// Range: 1 to 20
// Effect: GxConfig.MaxHoldDays = MaxHoldSessions: GX exits at the flat-by cutoff of the MaxHoldSessions-th open trading date after the entry session (9 = 10 sessions counting the entry session).
// Interactions: the stop, the target, the news exit and the roll flatten can close the trade earlier.
// Fixed or research-tuned: fixed (A2-02 time stop 10 sessions)
//
// Input: NewsExitMinutes
// Purpose: the pre-release exit and entry window (spec 46 section 7).
// Default: 0 minutes (off)
// Units: minutes before a tier-1 release
// Range: 0 to 120
// Effect: GxConfig.NewsExitMinutes; a break 2 inside 0 < MinutesTo(T1) < NewsExitMinutes + bar minutes skips news.
// Interactions: the tier-1 EventBlackout (-2/+10 minutes) applies regardless.
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: the entry cut-off before the date-aware flat-by cutoff (programme overview section 7.6a; spec 46 section 7).
// Default: 25 minutes
// Units: minutes
// Range: >= 0 (0 = the flat-by cutoff itself)
// Effect: entryOpen() = !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); with 60-minute signals the last tradeable break 2 is the 15:00 ET close.
// Interactions: the RTH value-bar test and the 10:00 ET start also bound the window (gxPastFlatCutoff is false in the evening session).
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview section 7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset (the research chart sets 3).
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1; AdvDataStream 0 or a Data index.
// Effect: sets the entry size through proposeSize(side, plannedEntry, structuralStop, widenedStop). ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT); q < 1 skips (size-0), never a forced 1.
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-11-15. No result for this file has been read.
// catalogue-default: judge this file by its catalogue kill (the pinch version <= the plain compression break of equal width), catalogue section 2.3 and the A2 generic kill. The stricter stated rule decides. This header does not change the catalogue.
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
// Uncertainty: no run yet; the compression control (spec 46 section 10) not yet run; the holdout still sealed.
// No automatic retune. No autonomous live trading. A later parameter change is a new set, written offline.
//
// ## 21. Log diagnostics
// journalArm name: AV03LE / AV03SE.
// logSignal tag: AV-03
// Skip / flatten lines: AV-03 CFG / ANCHOR / PINCH / BREAK / ARM / EXIT / roll-flatten, and logSkip reasons (section 9).
// Diagnostics (Verbose, TraceLevel-gated, no prices): AV-03 DIAG60 once per closed 60-minute bar in ATR14(60m) units (ratio = spread / ATR, limit = PinchAtr, tight,
// overlap, closePos, hiOff, loOff, run, anchorReset, b1, H / L anchor time and age) and AV-03 DIAGDAY once per trading day (bars, live, tight, overlap, pinchBars, maxRun, minRatio).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay.
// The AVWAP accumulator, the Wilder ATR, delta60 and the roll helpers are copied from AV-01 (renamed), not referenced (spec 46 section 2).
// No sandbox file derives from this class.
// IOG is disabled.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>AV-03 rules that do not touch MultiCharts (spec 46 sections 3-5, 5a, 7, 8). tests/Av03Tests compiles this file with AV03_OFFMC.</summary>
	internal static class _Av03Rules
	{
		public const int AtrLength = 14;                   // ATR14(60m), constant (spec 46 section 8.1)
		public const int ZigZagAtrLength = 20;             // ATR(20, 60m) of the AtrZigZag anchors, constant
		public const int SmaLength = 20;                   // the 20-day trend SMA, constant
		public const int EntryStartHHMM = 1000;            // break 2 ET close from 10:00 ET (constant, section 4 step 5)
		public const int EntryEndHHMM = 1600;              // to 16:00 ET
		public const int RollFlattenSessions = 1;          // the last session before the Table roll date (AV-01 rule)
		public const int RollFlattenEtHHMM = 1545;         // the 15:45 ET bar
		public const int H60Keep = 2500;                   // closed 60-minute bars kept for the AVWAP back-fill (~100 Globex sessions)

		public const int TrendNotReady = 2;                // Trend(): SMA20 or the prior close not ready

		public static string Num(double v)
		{
			if (double.IsNaN(v)) return "NaN";
			if (double.IsInfinity(v)) return v > 0 ? "+inf" : "-inf";
			return Math.Round(v, 6).ToString("0.######", CultureInfo.InvariantCulture);
		}

		public static string Clock(TimeSpan t) { return t.ToString(@"hh\:mm", CultureInfo.InvariantCulture); }

		public static int Minutes(int hhmm) { return (hhmm / 100) * 60 + (hhmm % 100); }

		/// <summary>Section 3: delta60 = max(minTicks x tick, atrMult x ATR14(60m)); NaN while the ATR is NaN or not positive (warmup).</summary>
		public static double Delta(int minTicks, double tick, double atrMult, double atr)
		{
			if (double.IsNaN(atr) || !(atr > 0)) return double.NaN;
			return Math.Max(minTicks * tick, atrMult * atr);
		}

		/// <summary>Section 4 step 2 (Ettienne 2026-12-28, option A): a pinch bar has upper - lower &lt;= pinchAtr x ATR (equality qualifies) and a 60-minute range that
		/// overlaps the AVWAP band, low &lt;= upper and high &gt;= lower (equality overlaps). Replaces "lower &lt; close &lt; upper (strictly)".</summary>
		public static bool IsPinchBar(double upper, double lower, double high, double low, double atr, double pinchAtr)
		{
			return IsTight(upper, lower, atr, pinchAtr) && Overlaps(upper, lower, high, low);
		}

		/// <summary>The overlap half of a pinch bar (and the DIAG60 overlap flag): low &lt;= upper and high &gt;= lower; NaN never overlaps.</summary>
		public static bool Overlaps(double upper, double lower, double high, double low)
		{
			return low <= upper && high >= lower;
		}

		/// <summary>Section 4 step 2, the spread half of a pinch bar: upper - lower &lt;= pinchAtr x ATR (equality qualifies). Also the DIAG60 tight flag.</summary>
		public static bool IsTight(double upper, double lower, double atr, double pinchAtr)
		{
			if (double.IsNaN(upper) || double.IsNaN(lower) || double.IsNaN(atr) || !(atr > 0)) return false;
			double limit = pinchAtr * atr, eps = 1e-9 * Math.Max(1.0, Math.Abs(limit));
			return upper - lower <= limit + eps;
		}

		/// <summary>Section 4 step 3: a break. Long: close strictly above upper + delta; short: close strictly below lower - delta (equality is not a break).</summary>
		public static bool Break(int side, double close, double upper, double lower, double delta)
		{
			if (double.IsNaN(close) || double.IsNaN(upper) || double.IsNaN(lower) || double.IsNaN(delta)) return false;
			return side > 0 ? close > upper + delta : side < 0 && close < lower - delta;
		}

		/// <summary>Section 3: the 20-day trend at the prior completed daily close. 1 up (PrevClose &gt; SMA20), -1 down, 0 none (equal), TrendNotReady when NaN.</summary>
		public static int Trend(double prevClose, double sma20)
		{
			if (double.IsNaN(prevClose) || double.IsNaN(sma20)) return TrendNotReady;
			return prevClose > sma20 ? 1 : prevClose < sma20 ? -1 : 0;
		}

		/// <summary>Section 4 step 4: WithTrend needs the trend on the side; Both ignores it.</summary>
		public static bool TrendAllows(bool withTrend, int side, int trend) { return !withTrend || trend == side; }

		/// <summary>Section 4 step 5: break 2 is an RTH value bar (IsRthValueBarEt), its ET close in [EntryStartHHMM, EntryEndHHMM], and entryOpen() is true.</summary>
		public static bool InEntryWindow(bool rthValueBar, int etMinutes, bool entryOpen)
		{
			return rthValueBar && entryOpen && etMinutes >= Minutes(EntryStartHHMM) && etMinutes <= Minutes(EntryEndHHMM);
		}

		/// <summary>Section 5: the structural stop. Long: the lower AVWAP - delta; short: the upper AVWAP + delta.</summary>
		public static double StructuralStop(int side, double upper, double lower, double delta) { return side > 0 ? lower - delta : upper + delta; }

		/// <summary>Section 5: widen the stop once to floorDist from the planned entry when it is closer (long min, short max); 0 leaves it unchanged.</summary>
		public static double Widen(int side, double entry, double stop, double floorDist)
		{
			if (!(floorDist > 0)) return stop;
			return side > 0 ? Math.Min(stop, entry - floorDist) : Math.Max(stop, entry + floorDist);
		}

		/// <summary>Section 5: the widened stop at least 1 tick beyond the planned entry, else stop-beyond-entry.</summary>
		public static bool StopBeyond(int side, double entry, double widened, double tick)
		{
			if (double.IsNaN(entry) || double.IsNaN(widened)) return false;
			double eps = tick * 1e-6;
			return side > 0 ? widened <= entry - tick + eps : side < 0 && widened >= entry + tick - eps;
		}

		/// <summary>Section 5: no-target when the pinch-period range is below 1 tick.</summary>
		public static bool TargetOk(double range, double tick) { return !double.IsNaN(range) && range >= tick - tick * 1e-6; }

		/// <summary>Section 5: target = planned entry + mult x range (short: - mult x range).</summary>
		public static double Target(int side, double entry, double range, double mult) { return side > 0 ? entry + mult * range : entry - mult * range; }

		/// <summary>Trading sessions from day (exclusive) to the next roll date on or after it (inclusive), weekends skipped: 0 on the
		/// roll date, 1 on the last session before it. int.MaxValue when no roll date is ahead (no Table, or a non-futures symbol). Copied from AV-01.</summary>
		public static int SessionsToRoll(DateTime day, IEnumerable<DateTime> rollDates)
		{
			DateTime d0 = day.Date, next = DateTime.MaxValue;
			if (rollDates != null) foreach (DateTime r in rollDates) { DateTime rd = r.Date; if (rd >= d0 && rd < next) next = rd; }
			if (next == DateTime.MaxValue) return int.MaxValue;
			int n = 0;
			for (DateTime d = d0.AddDays(1); d <= next; d = d.AddDays(1))
				if (d.DayOfWeek != DayOfWeek.Saturday && d.DayOfWeek != DayOfWeek.Sunday) n++;
			return n;
		}

		/// <summary>Roll lead: no new entries from RollFlattenSessions sessions before the roll date through the roll date. Copied from AV-01.</summary>
		public static bool RollLead(int sessionsToRoll, int rollFlattenSessions) { return sessionsToRoll <= rollFlattenSessions; }

		/// <summary>Roll flatten: at or after the 15:45 ET bar of the session RollFlattenSessions before the roll, or any later session up to the roll date. Copied from AV-01.</summary>
		public static bool RollFlattenDue(int sessionsToRoll, int rollFlattenSessions, int etMinutes, int flatEtHHMM)
		{
			if (sessionsToRoll < rollFlattenSessions) return true;
			return sessionsToRoll == rollFlattenSessions && etMinutes >= Minutes(flatEtHHMM);
		}

		/// <summary>Section 4 step (3), after exitBar: 0 = nothing to check (not sent, or in a position), 1 = unfilled (GxArmed while flat: exitDisarm + unfilled),
		/// 2 = filled and closed by GX on its fill bar (!GxArmed while flat: a completed trade, not unfilled).</summary>
		public static int SentOutcome(bool sent, int pos, bool gxArmed)
		{
			if (!sent || pos != 0) return 0;
			return gxArmed ? 1 : 2;
		}

		/// <summary>StartCalc validation (spec 46 section 8.1). Empty when every input is valid.</summary>
		public static List<string> InputProblems(double anchorK, double pinchAtr, int pinchBars, int dtL, int dtS, double daL, double daS, double trL, double trS,
			int maxHoldSessions, int newsExit, int noEntry)
		{
			var bad = new List<string>();
			if (double.IsNaN(anchorK) || double.IsInfinity(anchorK) || !(anchorK > 0)) bad.Add("AnchorK(" + Num(anchorK) + ") must be > 0");
			if (double.IsNaN(pinchAtr) || double.IsInfinity(pinchAtr) || !(pinchAtr > 0)) bad.Add("PinchAtr(" + Num(pinchAtr) + ") must be > 0");
			if (pinchBars < 1) bad.Add("PinchBars(" + pinchBars + ") must be >= 1");
			if (dtL < 0) bad.Add("DeltaMinTicksLong(" + dtL + ") must be >= 0");
			if (dtS < 0) bad.Add("DeltaMinTicksShort(" + dtS + ") must be >= 0");
			if (double.IsNaN(daL) || double.IsInfinity(daL) || daL < 0) bad.Add("DeltaAtrLong(" + Num(daL) + ") must be >= 0");
			if (double.IsNaN(daS) || double.IsInfinity(daS) || daS < 0) bad.Add("DeltaAtrShort(" + Num(daS) + ") must be >= 0");
			if (double.IsNaN(trL) || double.IsInfinity(trL) || !(trL > 0)) bad.Add("TargetRangeMultLong(" + Num(trL) + ") must be > 0");
			if (double.IsNaN(trS) || double.IsInfinity(trS) || !(trS > 0)) bad.Add("TargetRangeMultShort(" + Num(trS) + ") must be > 0");
			if (maxHoldSessions < 1 || maxHoldSessions > 20) bad.Add("MaxHoldSessions(" + maxHoldSessions + ") must be 1 to 20");
			if (newsExit < 0 || newsExit > 120) bad.Add("NewsExitMinutes(" + newsExit + ") must be 0 to 120");
			if (noEntry < 0) bad.Add("NoEntryMinutesBeforeFlat(" + noEntry + ") must be >= 0");
			return bad;
		}
	}

	/// <summary>One AVWAP accumulated from its anchor bar forward: typical price (H+L+C)/3 weighted by volume; a bar with v = 0 adds nothing to the AVWAP.
	/// Copied from AV-01 Av01Avwap (spec 46 section 2).</summary>
	internal sealed class _Av03Avwap
	{
		private double m_pv, m_v;
		private int m_n;
		public int Bars { get { return m_n; } }
		public double Value { get { return m_v > 0 ? m_pv / m_v : double.NaN; } }
		public void Reset() { m_pv = m_v = 0; m_n = 0; }
		public void Add(double high, double low, double close, double volume)
		{
			double tp = (high + low + close) / 3.0;
			m_n++;
			if (volume > 0) { m_pv += tp * volume; m_v += volume; }
		}
	}

	/// <summary>Wilder ATR (seed = SMA of the first n true ranges), for ATR14 of the 60-minute Data2 series. Copied from AV-01 Av01Atr.</summary>
	internal sealed class _Av03Atr
	{
		private readonly int m_len;
		private double m_prevClose = double.NaN, m_sum, m_atr = double.NaN;
		private int m_n;
		public _Av03Atr(int length) { m_len = length < 1 ? 1 : length; }
		public double Value { get { return m_atr; } }
		public void Reset() { m_prevClose = double.NaN; m_sum = 0; m_atr = double.NaN; m_n = 0; }
		public void Add(double high, double low, double close)
		{
			double tr = high - low;
			if (!double.IsNaN(m_prevClose)) tr = Math.Max(tr, Math.Max(Math.Abs(high - m_prevClose), Math.Abs(low - m_prevClose)));
			m_prevClose = close;
			m_n++;
			if (m_n <= m_len) { m_sum += tr; if (m_n == m_len) m_atr = m_sum / m_len; return; }
			m_atr = (m_atr * (m_len - 1) + tr) / m_len;
		}
	}

	/// <summary>One closed 60-minute bar (its MultiCharts end time stamp).</summary>
	internal struct _Av03Bar
	{
		public DateTime T;
		public double H, L, C, V;
		public _Av03Bar(DateTime t, double h, double l, double c, double v) { T = t; H = h; L = l; C = c; V = v; }
	}

	/// <summary>One swing anchor (spec 46 section 3): the extreme bar, the confirmation time and its AVWAP.</summary>
	internal sealed class _Av03Anchor
	{
		public bool Has;
		public DateTime ExtremeTime, UsableFrom, AvLast;
		public double Px = double.NaN;
		public readonly _Av03Avwap Av = new _Av03Avwap();
		public void Clear() { Has = false; ExtremeTime = UsableFrom = AvLast = DateTime.MinValue; Px = double.NaN; Av.Reset(); }
		/// <summary>The AVWAP is usable only from the pivot's confirmTime.</summary>
		public bool Live(DateTime t) { return Has && t >= UsableFrom && !double.IsNaN(Av.Value); }
	}

	/// <summary>One event the setup reports to the host for logging (spec 46 section 9).</summary>
	internal sealed class _Av03Event
	{
		public string Key;
		public int Side;
		public DateTime Time;
		public string Detail;
		public _Av03Event(string key, int side, DateTime time, string detail) { Key = key; Side = side; Time = time; Detail = detail; }
	}

	/// <summary>The break-2 signal handed to the host (spec 46 section 4 step 5).</summary>
	internal sealed class _Av03Signal
	{
		public int Side;
		public DateTime Time;
		public double Close, Upper, Lower, Delta, Range;
		public int RunBars;
	}

	/// <summary>The AV-03 60-minute state (spec 46 sections 3 and 4 steps 1-3): the ring of closed 60-minute bars, ATR14(60m), the swing-high and swing-low
	/// anchors with their AVWAPs, the pinch run, break 1 and the break-2 signal. The host runs the trend, window, roll, news, side and sizing gates.</summary>
	internal sealed class _Av03Setup
	{
		private readonly List<_Av03Bar> m_ring = new List<_Av03Bar>();
		private readonly _Av03Atr m_atr = new _Av03Atr(_Av03Rules.AtrLength);
		public readonly _Av03Anchor High = new _Av03Anchor();
		public readonly _Av03Anchor Low = new _Av03Anchor();
		public DateTime RollCut { get; private set; }       // the last roll reset bar: a pivot whose extreme is not after it is ignored (within-contract anchors)

		// Pinch run.
		public int RunBars { get; private set; }
		public double RunHigh { get; private set; }
		public double RunLow { get; private set; }
		public DateTime RunStart { get; private set; }
		// Break 1 in progress (the next 60-minute bar is the break-2 candidate).
		public int B1Side { get; private set; }
		public double B1Range { get; private set; }
		public int B1RunBars { get; private set; }

		public _Av03Signal Signal;
		public readonly List<_Av03Event> Events = new List<_Av03Event>();

		// Diagnostics of the last Step (the host's Verbose DIAG60 line) and the trading-day tallies (the host's Verbose DIAGDAY line).
		public bool DiagLive { get; private set; }
		public double DiagClose { get; private set; }
		public double DiagHigh { get; private set; }
		public double DiagLow { get; private set; }
		public double DiagUpper { get; private set; }
		public double DiagLower { get; private set; }
		public double DiagRatio { get; private set; }          // (upper - lower) / ATR14(60m)
		public bool DiagTight { get; private set; }            // upper - lower <= pinchAtr x ATR14(60m)
		public bool DiagOverlap { get; private set; }
		public bool DiagAnchorReset { get; private set; }      // a new anchor was adopted (and reset the run) since the previous 60-minute bar
		public string DiagWhy { get; private set; }            // why the bar is not live (warmup reason), else null
		private bool m_anchorResetPending;          // low <= upper && high >= lower (the bar's range overlaps the AVWAP band)
		public int DayBars { get; private set; }
		public int DayLive { get; private set; }
		public int DayTight { get; private set; }
		public int DayOverlap { get; private set; }
		public int DayPinchBars { get; private set; }
		public int DayMaxRun { get; private set; }
		public double DayMinRatio { get; private set; }
		public void ResetDay() { DayBars = DayLive = DayTight = DayOverlap = DayPinchBars = DayMaxRun = 0; DayMinRatio = double.NaN; }

		public _Av03Setup() { ResetRun(); ResetDay(); }

		public int RingCount { get { return m_ring.Count; } }
		public double Atr { get { return m_atr.Value; } }
		public DateTime LastBarTime { get { return m_ring.Count > 0 ? m_ring[m_ring.Count - 1].T : DateTime.MinValue; } }

		/// <summary>The Verbose no-break skip detail (Ettienne 2026-12-28: no prices), in ATR14(60m) units: closePos = (close - lower) / ATR,
		/// needLong = (upper + delta60 long - close) / ATR and needShort = (close - (lower - delta60 short)) / ATR, the distance the close still lacked to break
		/// (both &gt;= 0 on a no-break bar: a close exactly on the threshold is 0.000 and is not a break).</summary>
		public static string NoBreakDetail(int runBars, double close, double upper, double lower, double dL, double dS, double atr)
		{
			return "the bar after a qualified run of " + runBars + " is neither a pinch bar nor a break: closePos(" + Atr3((close - lower) / atr) + ") needLong(" + Atr3((upper + dL - close) / atr)
				+ ") needShort(" + Atr3((close - (lower - dS)) / atr) + ")";
		}

		/// <summary>The DIAG60 body after "time(..)" (spec 46 section 9 diagnostics; Ettienne 2026-12-28: no prices). Every number is an ATR14(60m) multiple,
		/// a count or a flag: ratio = (upper - lower) / ATR, closePos = (close - lower) / ATR, hiOff = (high - upper) / ATR, loOff = (low - lower) / ATR.</summary>
		public string DiagLine(double pinchAtr, int pinchBars)
		{
			string tail = " run(" + RunBars + "/" + pinchBars + ") anchorReset(" + (DiagAnchorReset ? 1 : 0) + ") b1(" + B1Side + ") H(" + AnchorDiag(High) + ") L(" + AnchorDiag(Low) + ")";
			if (!DiagLive) return "live(0) why(" + (DiagWhy ?? "no bar") + ")" + tail;
			double atr = m_atr.Value;
			return "live(1) ratio(" + Atr3(DiagRatio) + ") limit(" + Atr3(pinchAtr) + ") tight(" + (DiagTight ? 1 : 0) + ") overlap(" + (DiagOverlap ? 1 : 0)
				+ ") closePos(" + Atr3((DiagClose - DiagLower) / atr) + ") hiOff(" + Atr3((DiagHigh - DiagUpper) / atr) + ") loOff(" + Atr3((DiagLow - DiagLower) / atr) + ")" + tail;
		}

		/// <summary>An ATR-unit ratio with 3 decimals (invariant culture); NaN / infinity as text.</summary>
		public static string Atr3(double v)
		{
			if (double.IsNaN(v)) return "NaN";
			if (double.IsInfinity(v)) return v > 0 ? "+inf" : "-inf";
			return v.ToString("0.000", CultureInfo.InvariantCulture);
		}

		/// <summary>An anchor for DIAG60: its extreme time and age in closed 60-minute bars (no price).</summary>
		public static string AnchorDiag(_Av03Anchor x)
		{
			if (!x.Has) return "none";
			return x.ExtremeTime.ToString(@"yyyy-MM-dd HH\:mm", CultureInfo.InvariantCulture) + " age " + x.Av.Bars;
		}

		public void ResetRun()
		{
			m_ring.Clear(); m_atr.Reset();
			High.Clear(); Low.Clear();
			RollCut = DateTime.MinValue;
			ResetRunState();
			Signal = null; Events.Clear();
			m_anchorResetPending = false;
		}

		private void ResetRunState()
		{
			RunBars = 0; RunHigh = double.NaN; RunLow = double.NaN; RunStart = DateTime.MinValue;
			B1Side = 0; B1Range = double.NaN; B1RunBars = 0;
		}

		/// <summary>Section 7: a roll drops both anchors, both AVWAPs, the pinch run and any break; later pivots must have their extreme after rollBar. True when something was dropped.</summary>
		public bool DropAll(DateTime rollBar)
		{
			bool had = High.Has || Low.Has || RunBars > 0 || B1Side != 0;
			High.Clear(); Low.Clear();
			ResetRunState();
			Signal = null;
			if (rollBar > RollCut) RollCut = rollBar;
			return had;
		}

		/// <summary>Section 4 step (4): append a new closed 60-minute bar to the ring and ATR14(60m).</summary>
		public void AddBar(DateTime t, double h, double l, double c, double v)
		{
			m_ring.Add(new _Av03Bar(t, h, l, c, v));
			if (m_ring.Count > _Av03Rules.H60Keep) m_ring.RemoveRange(0, m_ring.Count - _Av03Rules.H60Keep);
			m_atr.Add(h, l, c);
		}

		private int IndexAt(DateTime t)
		{
			for (int i = m_ring.Count - 1; i >= 0; i--) { if (m_ring[i].T == t) return i; if (m_ring[i].T < t) return -1; }
			return -1;
		}

		/// <summary>Section 4 step 1: a new confirmed swing (high = true for H) replaces its anchor, restarts its AVWAP from the extreme bar (back-filled from the ring)
		/// and resets the pinch run; a break in progress is cancelled (anchor-changed). 1 = adopted, 0 = the extreme bar is not in the ring (anchor ignored, the host
		/// logs a Warning), -1 = the extreme is not after the last roll reset (anchor ignored, within-contract anchors only).</summary>
		public int NewAnchor(bool high, DateTime extremeTime, DateTime confirmTime, DateTime now)
		{
			if (RollCut != DateTime.MinValue && extremeTime <= RollCut) return -1;
			int i = IndexAt(extremeTime);
			if (i < 0) return 0;
			_Av03Anchor a = high ? High : Low;
			if (B1Side != 0) Events.Add(new _Av03Event("anchor-changed", B1Side, now, "a new swing " + (high ? "high" : "low") + " anchor cancels the break in progress"));
			ResetRunState();
			m_anchorResetPending = true;
			a.Clear();
			a.Has = true; a.ExtremeTime = extremeTime; a.UsableFrom = confirmTime;
			a.Px = high ? m_ring[i].H : m_ring[i].L;
			for (int k = i; k < m_ring.Count; k++) { _Av03Bar b = m_ring[k]; a.Av.Add(b.H, b.L, b.C, b.V); a.AvLast = b.T; }
			return 1;
		}

		/// <summary>Fold the ring bars newer than each anchor's last bar into its AVWAP.</summary>
		public void Fold() { Fold(High); Fold(Low); }

		private void Fold(_Av03Anchor a)
		{
			if (!a.Has) return;
			for (int k = 0; k < m_ring.Count; k++)
			{
				_Av03Bar b = m_ring[k];
				if (b.T <= a.AvLast) continue;
				a.Av.Add(b.H, b.L, b.C, b.V); a.AvLast = b.T;
			}
		}

		/// <summary>Section 4 steps 2-3 on the newest closed 60-minute bar (after AddBar, the anchors and Fold): the pinch run, break 1 and break 2.
		/// A break-2 success sets Signal; the other outcomes are Events.</summary>
		public void Step(double pinchAtr, int pinchBars, int dtL, double daL, int dtS, double daS, double tick)
		{
			Signal = null;
			DiagAnchorReset = m_anchorResetPending; m_anchorResetPending = false; DiagWhy = null;
			DiagLive = DiagTight = DiagOverlap = false; DiagClose = DiagHigh = DiagLow = DiagUpper = DiagLower = DiagRatio = double.NaN;
			if (m_ring.Count == 0) return;
			_Av03Bar b = m_ring[m_ring.Count - 1];
			double atr = m_atr.Value;
			DayBars++; DiagClose = b.C; DiagHigh = b.H; DiagLow = b.L;
			if (!High.Live(b.T) || !Low.Live(b.T) || double.IsNaN(atr) || !(atr > 0))
			{
				string why = double.IsNaN(atr) || !(atr > 0) ? "ATR14(60m) not ready" : !High.Has || !Low.Has ? "no confirmed swing " + (!High.Has ? "high" : "low") + " anchor" : "an anchor AVWAP is not usable yet";
				DiagWhy = why;
				if (B1Side != 0) Events.Add(new _Av03Event("no-follow-through", B1Side, b.T, "break 2 cannot be read: " + why));
				ResetRunState();
				Events.Add(new _Av03Event("warmup", 0, b.T, why));
				return;
			}
			double avH = High.Av.Value, avL = Low.Av.Value;
			double upper = Math.Max(avH, avL), lower = Math.Min(avH, avL);
			double dL = _Av03Rules.Delta(dtL, tick, daL, atr), dS = _Av03Rules.Delta(dtS, tick, daS, atr);
			bool pinch = _Av03Rules.IsPinchBar(upper, lower, b.H, b.L, atr, pinchAtr);
			DiagLive = true; DiagUpper = upper; DiagLower = lower; DiagRatio = (upper - lower) / atr;
			DiagTight = _Av03Rules.IsTight(upper, lower, atr, pinchAtr);
			DiagOverlap = _Av03Rules.Overlaps(upper, lower, b.H, b.L);
			DayLive++; if (DiagTight) DayTight++; if (DiagOverlap) DayOverlap++; if (pinch) DayPinchBars++;
			if (double.IsNaN(DayMinRatio) || DiagRatio < DayMinRatio) DayMinRatio = DiagRatio;
			string lv = " close(" + _Av03Rules.Num(b.C) + ") high(" + _Av03Rules.Num(b.H) + ") low(" + _Av03Rules.Num(b.L) + ") upper(" + _Av03Rules.Num(upper) + ") lower(" + _Av03Rules.Num(lower) + ")";

			if (B1Side != 0)
			{   // break 2 candidate: the next 60-minute bar after break 1
				int side = B1Side;
				double d = side > 0 ? dL : dS;
				double range = B1Range; int runBars = B1RunBars;
				B1Side = 0; B1Range = double.NaN; B1RunBars = 0;
				if (_Av03Rules.Break(side, b.C, upper, lower, d))
				{
					Events.Add(new _Av03Event("break2", side, b.T, lv + " outer(" + _Av03Rules.Num(side > 0 ? upper : lower) + ") delta(" + _Av03Rules.Num(d) + ")"));
					Signal = new _Av03Signal { Side = side, Time = b.T, Close = b.C, Upper = upper, Lower = lower, Delta = d, Range = range, RunBars = runBars };
					ResetRunState();
					return;
				}
				Events.Add(new _Av03Event("no-follow-through", side, b.T, "break 2 did not close beyond the outer AVWAP + delta60:" + lv + " delta(" + _Av03Rules.Num(d) + ")"));
				RunBars = 0;   // the setup ends; this bar may start a new run below
			}
			else if (RunBars >= pinchBars)
			{   // the bar right after a qualified run: break 1 first (a breakout bar may still overlap the band), else a pinch bar extends the run, else the run ends
				int side = _Av03Rules.Break(1, b.C, upper, lower, dL) ? 1 : _Av03Rules.Break(-1, b.C, upper, lower, dS) ? -1 : 0;
				if (side != 0 || !pinch)
				{
					double range = RunHigh - RunLow; int runBars = RunBars;
					ResetRunState();
					if (side != 0)
					{
						B1Side = side; B1Range = range; B1RunBars = runBars;
						Events.Add(new _Av03Event("break1", side, b.T, lv + " outer(" + _Av03Rules.Num(side > 0 ? upper : lower) + ") delta(" + _Av03Rules.Num(side > 0 ? dL : dS) + ")"));
					}
					else Events.Add(new _Av03Event("no-break", 0, b.T, NoBreakDetail(runBars, b.C, upper, lower, dL, dS, atr)));
					return;
				}
			}

			if (pinch)
			{
				if (RunBars == 0) { RunHigh = b.H; RunLow = b.L; RunStart = b.T; }
				else { RunHigh = Math.Max(RunHigh, b.H); RunLow = Math.Min(RunLow, b.L); }
				RunBars++;
				if (RunBars > DayMaxRun) DayMaxRun = RunBars;
				if (RunBars == pinchBars)
					Events.Add(new _Av03Event("pinch", 0, b.T, "start(" + RunStart.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ") bars(" + RunBars + ") spread(" + _Av03Rules.Num(upper - lower)
						+ ") atr60(" + _Av03Rules.Num(atr) + ") range(" + _Av03Rules.Num(RunHigh - RunLow) + ")"));
			}
			else ResetRunState();
		}
	}
}

#if !AV03_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _AV_03_AVWAPPinchBreakout : _VolumeProfileFuturesBase
	{
		// Spec 46 section 8.1: typed nested enums.
		public enum ESide { Both, LongOnly, ShortOnly }                          // default Both
		public enum EDirection { WithTrend, Both }                               // default WithTrend (sweep: Both)

		private const string ID = "AV-03";
		private const string RulesVersion = "spec46-rev1.3";

		[Input] public ESide Side { get; set; }
		[Input] public EDirection Direction { get; set; }
		[Input] public double AnchorK { get; set; }
		[Input] public double PinchAtr { get; set; }
		[Input] public int PinchBars { get; set; }
		[Input] public int DeltaMinTicksLong { get; set; }
		[Input] public int DeltaMinTicksShort { get; set; }
		[Input] public double DeltaAtrLong { get; set; }
		[Input] public double DeltaAtrShort { get; set; }
		[Input] public double TargetRangeMultLong { get; set; }
		[Input] public double TargetRangeMultShort { get; set; }
		[Input] public int MaxHoldSessions { get; set; }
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

		public _AV_03_AVWAPPinchBreakout(object _ctx) : base(_ctx)
		{
			Side = ESide.Both; Direction = EDirection.WithTrend;
			AnchorK = 3.0; PinchAtr = 0.5; PinchBars = 5;
			DeltaMinTicksLong = 2; DeltaMinTicksShort = 2;
			DeltaAtrLong = 0.10; DeltaAtrShort = 0.10;
			TargetRangeMultLong = 2.0; TargetRangeMultShort = 2.0;
			MaxHoldSessions = 9; NewsExitMinutes = 0; NoEntryMinutesBeforeFlat = 25;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "AV"; } }

		private IOrderMarket m_le, m_se;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_cfgLogged, m_floorResolved, m_noSeries, m_sent;
		private int m_floorTicks, m_q;
		private long m_lastHighKey, m_lastLowKey;
		private DateTime m_h60Seen = DateTime.MinValue, m_diagDay = DateTime.MinValue;
		private readonly _Av03Setup m_st = new _Av03Setup();

		// Trade state.
		private bool m_inTrade;
		private int m_side, m_tradeQty, m_held;
		private DateTime m_heldDay = DateTime.MinValue;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR;

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			NeedsDaily = true; DailyConfig.dataStream = 3; DailyConfig.smaLength = _Av03Rules.SmaLength; DailyConfig.atrRestartOnRoll = false;   // spec 46 section 3: SMA20 of the Data3 daily closes
			GxOrderPrefix = "AV03"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650)
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "AV03LE", EOrderAction.Buy));
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "AV03SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			// M-DAILY (spec 46 section 3): DailyConfig.smaLength drives the property named Sma200, so with 20 it is the SMA20 of the Data3 daily closes. Re-applied before base.StartCalc.
			NeedsDaily = true; DailyConfig.dataStream = 3; DailyConfig.smaLength = _Av03Rules.SmaLength; DailyConfig.atrRestartOnRoll = false;
			// Anchor zigzag (spec 46 section 3): PRICEACTION AtrZigZag on the 60-minute Data2, atrMultiple = AnchorK, ATR(20).
			PriceActionConfig.enabled = true;
			PriceActionConfig.dataStream = 2;
			PriceActionConfig.pivotMode = EPivotMode.AtrZigZag;
			PriceActionConfig.atrMultiple = AnchorK > 0 ? AnchorK : 3.0;
			PriceActionConfig.atrLength = _Av03Rules.ZigZagAtrLength;
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22: the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _Av03Rules.InputProblems(AnchorK, PinchAtr, PinchBars, DeltaMinTicksLong, DeltaMinTicksShort, DeltaAtrLong, DeltaAtrShort,
				TargetRangeMultLong, TargetRangeMultShort, MaxHoldSessions, NewsExitMinutes, NoEntryMinutesBeforeFlat);
			if (!Enum.IsDefined(typeof(ESide), Side)) bad.Add("Side is not a defined ESide");
			if (!Enum.IsDefined(typeof(EDirection), Direction)) bad.Add("Direction is not a defined EDirection");
			if (bad.Count > 0)
			{
				trace(ETraceLevel.Error, ID + " Error: invalid inputs: " + string.Join("; ", bad.ToArray()));
				throw new ArgumentException("_AV_03_AVWAPPinchBreakout: invalid inputs: " + string.Join("; ", bad.ToArray()));
			}
			IInstrument d2 = null;
			try { d2 = IsExist(2) ? BarsOfData(2) : null; } catch (Exception) { d2 = null; }
			if (d2 != null && !isMinutes(d2, 60))
			{
				m_noSeries = true;
				if (traceOn(ETraceLevel.Warning)) trace(ETraceLevel.Warning, ID + " Warning: needs Data2 = 60-minute of the same symbol (spec 46 section 2): no trades");
			}
		}

		private void resetRun()
		{
			m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false; m_noSeries = false; m_sent = false; m_q = 0;
			m_lastHighKey = 0; m_lastLowKey = 0; m_h60Seen = DateTime.MinValue; m_diagDay = DateTime.MinValue;
			m_st.ResetRun(); m_st.ResetDay();
			resetTrade();
		}

		private void resetTrade()
		{
			m_inTrade = false; m_side = 0; m_tradeQty = 0; m_held = 0; m_heldDay = DateTime.MinValue;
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
		// false in the evening Globex session, so the entry window also needs the RTH value-bar test (spec 46 section 4 step 5).
		private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }   // #146 date-aware cutoff

		/// <summary>Spec 46 section 4 intra-bar order: (00) rollResetOn(1) before any early return; (1) the pre-splice roll flatten flag; (2) GxInvalidate cleared when
		/// flat, GxMinutesToNews, exitBar; (3) the market-entry check after exitBar; (4) the Data2 guard, a new closed 60-minute bar, the anchors and AVWAPs, the
		/// pinch, the breaks and the entry.</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;

			// (00) roll reset, before any early return
			bool rollReset = rollResetOn(1);
			if (rollReset && m_st.DropAll(Bars.Time[0]))
				logSkip("roll-window", "rollResetOn(1): both anchors, both AVWAPs, the pinch run and any break dropped (within-contract anchors)");

			if (!m_cfgLogged) logCfg();
			DateTime day = tradingDayKey(Bars.Time[0]);
			DateTime et = ToEastern(Bars.Time[0]);
			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos);

			// (1) the pre-splice roll flatten flag, (2) GxInvalidate when flat, GxMinutesToNews, exitBar
			if (pos != 0) { track(day); rollFlatten(day, et, pos, rollReset); }
			else if (GxInvalidate) GxInvalidate = false;
			GxMinutesToNews = minutesToNews();
			exitBar();

			pos = StrategyInfo.MarketPosition;
			if (pos != 0) afterExitBar();
			else
			{
				if (m_inTrade) onFlat();
				// (3) a market entry sent on the previous bar: GxArmed while flat = unfilled; !GxArmed = filled and closed by GX on the fill bar (a completed trade)
				if (m_sent)
				{
					int outcome = _Av03Rules.SentOutcome(m_sent, pos, GxArmed);
					m_sent = false;
					if (outcome == 1) { exitDisarm(); logSkip("unfilled", "the market entry sent on the previous bar did not fill: GX arm dropped (the pinch run stays used)"); }
				}
			}

			// (4) a new closed 60-minute bar
			if (!IsExist(2)) { logMissingData("Data2"); return; }
			if (m_noSeries) return;
			bool h60 = takeH60();
			updateAnchors();
			if (!h60) return;
			onH60(day, et);
		}

		/// <summary>True once per new closed Data2 (60m) bar under the M-MTF closed-bar rule; appends it to the 60m ring and ATR14(60m).</summary>
		private bool takeH60()
		{
			if (BarsOfData(2).CurrentBar < 2) return false;
			DateTime t; double o, h, l, c, v;
			HtfClosedBar(2, 0, out t, out o, out h, out l, out c, out v);
			if (t == m_h60Seen || t == DateTime.MinValue) return false;
			m_h60Seen = t;
			m_st.AddBar(t, h, l, c, v);
			return true;
		}

		/// <summary>Section 4 step 1: the newest confirmed AtrZigZag swing high and low on Data2; a pivot is new when its extremeTime differs from the stored key.</summary>
		private void updateAnchors()
		{
			_PriceActionEngine zz = PriceActionEngine;
			if (zz != null)
			{
				_Pivot ph = zz.LastHigh(0);
				if (ph != null && ph.extremeTime.Ticks != m_lastHighKey) { m_lastHighKey = ph.extremeTime.Ticks; newAnchor(true, ph); }
				_Pivot pl = zz.LastLow(0);
				if (pl != null && pl.extremeTime.Ticks != m_lastLowKey) { m_lastLowKey = pl.extremeTime.Ticks; newAnchor(false, pl); }
			}
			m_st.Fold();
		}

		private void newAnchor(bool high, _Pivot p)
		{
			string ext = p.extremeTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
			int r = m_st.NewAnchor(high, p.extremeTime, p.confirmTime, Bars.Time[0]);
			logEvents();
			if (r == 0)
			{
				if (traceOn(ETraceLevel.Warning)) trace(ETraceLevel.Warning, ID + " Warning: anchor extreme bar " + ext + " is not among the kept 60m bars; anchor ignored");
				return;
			}
			if (r < 0)
			{
				if (journalOn()) trace(ETraceLevel.Journal, ID + " ANCHOR type(" + (high ? "H" : "L") + ") extremeTime(" + ext + ") ignored: the extreme is not after the last roll reset (within-contract anchors)");
				return;
			}
			_Av03Anchor a = high ? m_st.High : m_st.Low;
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " ANCHOR type(" + (high ? "H" : "L") + ") extremeTime(" + ext + ") usable(" + a.UsableFrom.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
					+ ") px(" + _Av03Rules.Num(a.Px) + ") avwap(" + _Av03Rules.Num(a.Av.Value) + ")");
		}

		/// <summary>Section 4 steps 2-5 on a new closed 60-minute bar.</summary>
		private void onH60(DateTime day, DateTime et)
		{
			if (m_diagDay != DateTime.MinValue && day != m_diagDay) logDiagDay();
			m_diagDay = day;
			m_st.Step(PinchAtr, PinchBars, DeltaMinTicksLong, DeltaAtrLong, DeltaMinTicksShort, DeltaAtrShort, orderTick());
			logEvents();
			logDiag60();
			_Av03Signal s = m_st.Signal;
			m_st.Signal = null;
			if (s != null) onSignal(s, day, et);
		}

		/// <summary>Verbose (TraceLevel-gated) per closed 60-minute bar, once per Data2 bar: why a pinch run does or does not build (spec 46 section 4 step 2).
		/// No prices: the body is _Av03Setup.DiagLine (ATR14(60m) ratios, counts and flags; Ettienne 2026-12-28).</summary>
		private void logDiag60()
		{
			if (!traceOn(ETraceLevel.Verbose)) return;
			trace(ETraceLevel.Verbose, ID + " DIAG60 time(" + _Av03Rules.Clock(ToEastern(m_st.LastBarTime).TimeOfDay) + " ET) " + m_st.DiagLine(PinchAtr, PinchBars));
		}

		/// <summary>Verbose once per trading day (on the first 60-minute bar of the next day): the day's pinch tallies, then reset.</summary>
		private void logDiagDay()
		{
			if (traceOn(ETraceLevel.Verbose))
				trace(ETraceLevel.Verbose, ID + " DIAGDAY day(" + m_diagDay.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ") bars(" + m_st.DayBars + ") live(" + m_st.DayLive + ") tight(" + m_st.DayTight
					+ ") overlap(" + m_st.DayOverlap + ") pinchBars(" + m_st.DayPinchBars + ") maxRun(" + m_st.DayMaxRun + "/" + PinchBars + ") minRatio(" + _Av03Rules.Num(m_st.DayMinRatio) + ")");
			m_st.ResetDay();
		}

		private void logEvents()
		{
			foreach (_Av03Event e in m_st.Events)
			{
				string t = _Av03Rules.Clock(ToEastern(e.Time).TimeOfDay);
				string side = e.Side > 0 ? "long" : e.Side < 0 ? "short" : "none";
				if (e.Key == "pinch") { if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, ID + " PINCH " + e.Detail + " time(" + t + " ET)"); }
				else if (e.Key == "break1" || e.Key == "break2") { if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, ID + " BREAK n(" + (e.Key == "break1" ? 1 : 2) + ") side(" + side + ") time(" + t + " ET)" + e.Detail); }
				else if (e.Key == "no-break") logSkip(ETraceLevel.Verbose, "no-break", e.Detail + " at " + t + " ET");
				else logSkip(e.Key, "side(" + side + ") " + t + " ET: " + e.Detail);
			}
			m_st.Events.Clear();
		}

		private bool sideAllowed(int side) { return side > 0 ? Side != ESide.ShortOnly : Side != ESide.LongOnly; }

		private int trend()
		{
			double prev = double.NaN, sma = double.NaN;
			try { _DailyContext d = DailyContext; if (d != null) { prev = d.PrevClose; sma = d.Sma200; } } catch (Exception) { }   // Sma200 is the SMA of DailyConfig.smaLength (20) closes
			return _Av03Rules.Trend(prev, sma);
		}

		/// <summary>Section 4 steps 4-7 at break 2: every gate, the stop, the target and the sizer; then exitPlan and the market entry through entryOpen().
		/// The pinch run's one attempt is used by the entry or by any skip here.</summary>
		private void onSignal(_Av03Signal s, DateTime day, DateTime et)
		{
			int side = s.Side;
			string sd = side > 0 ? "long" : "short", time = _Av03Rules.Clock(et.TimeOfDay);
			string at = "side(" + sd + ") break 2 at " + time + " ET: ";
			if (StrategyInfo.MarketPosition != 0) { logSkip("position-open", at + "a position is open"); return; }
			if (!sideAllowed(side)) { logSkip("side-off", at + "Side(" + Side + ") blocks the side (the run's attempt is used)"); return; }
			int tr = trend();
			string trText = tr == _Av03Rules.TrendNotReady ? "not ready" : tr > 0 ? "up" : tr < 0 ? "down" : "none";
			if (Direction == EDirection.WithTrend)
			{
				if (tr == _Av03Rules.TrendNotReady) { logSkip("warmup", at + "the SMA20 of the Data3 daily closes or the prior daily close is not ready"); return; }
				if (!_Av03Rules.TrendAllows(true, side, tr)) { logSkip("against-trend", at + "trend(" + trText + ") does not match the side (Direction WithTrend)"); return; }
			}
			bool rthBar = IsRthValueBarEt(et), open = entryOpen();
			if (!_Av03Rules.InEntryWindow(rthBar, (int)et.TimeOfDay.TotalMinutes, open))
			{
				logSkip("outside-window", at + "rthValueBar(" + rthBar + ") entryOpen(" + open + "): break 2 must be an RTH value bar with ET close from 10:00 to 16:00 before the entry cut-off");
				return;
			}
			if (IsRollWindow(day) || rollOn(1)) { logSkip("roll-window", at + "roll-window day"); return; }
			int sessionsToRoll = RollDetection == ERollDetection.Off ? int.MaxValue : _Av03Rules.SessionsToRoll(tradingDayKey(Bars.Time[0]), RollDates);
			if (RollDetection != ERollDetection.Off && _Av03Rules.RollLead(sessionsToRoll, _Av03Rules.RollFlattenSessions))
			{
				logSkip("roll-lead", at + "sessionsToRoll " + sessionsToRoll + ": no entry from the last session before the roll date through the roll date");
				return;
			}
			if (EventBlackout) { logSkip("event-blackout", at + "tier-1 blackout -2/+10"); return; }
			if (newsWindow()) { logSkip("news", at + "inside the NewsExitMinutes(" + NewsExitMinutes + ") window"); return; }
			double tick = orderTick(), planned = Bars.Close[0];
			if (!_Av03Rules.TargetOk(s.Range, tick)) { logSkip("no-target", at + "pinch-period range(" + _Av03Rules.Num(s.Range) + ") is below 1 tick"); return; }
			ensureFloor();
			double structural = roundPx(EPriceRole.Stop, side > 0, _Av03Rules.StructuralStop(side, s.Upper, s.Lower, s.Delta));   // GX spec rev 1.3 §4.14.4 step 2: the structural stop away from the entry
			double widened = roundPx(EPriceRole.Stop, side > 0, _Av03Rules.Widen(side, planned, structural, m_floorTicks * tick));   // GX spec rev 1.3 §4.14.4 step 3: the widened stop re-rounded
			if (!_Av03Rules.StopBeyond(side, planned, structural, tick) || !_Av03Rules.StopBeyond(side, planned, widened, tick))
			{
				logSkip("stop-beyond-entry", at + "entry(" + _Av03Rules.Num(planned) + ") structuralStop(" + _Av03Rules.Num(structural) + ") or widenedStop(" + _Av03Rules.Num(widened) + ") is not at least 1 tick beyond the planned entry" + ((!(double.IsNaN(widened) || double.IsInfinity(widened)) && side * (planned - widened) > 0) ? " risk$/ct(" + _Av03Rules.Num(Math.Abs(planned - widened) * bpv()) + ")" : (!(double.IsNaN(structural) || double.IsInfinity(structural)) && side * (planned - structural) > 0) ? " risk$/ct(" + _Av03Rules.Num(Math.Abs(planned - structural) * bpv()) + ")" : (double.IsNaN(widened) || double.IsInfinity(widened)) && (double.IsNaN(structural) || double.IsInfinity(structural)) ? " risk$/ct(n/a: no stop)" : " risk$/ct(n/a: stop on the wrong side of the entry)") + " (the run's attempt is used)");
				return;
			}
			int q = proposeSize(side, planned, structural, widened);
			if (q < 1)
			{
				logSkip("size-0", at + "entry(" + _Av03Rules.Num(planned) + ") widenedStop(" + _Av03Rules.Num(widened) + ") risk$/ct(" + _Av03Rules.Num(Math.Abs(planned - widened) * bpv()) + ") (see the SIZE line for the binding cap)");
				return;
			}
			double target = roundPx(EPriceRole.Target, side > 0, _Av03Rules.Target(side, planned, s.Range, side > 0 ? TargetRangeMultLong : TargetRangeMultShort));   // GX spec rev 1.3 §4.14.4 step 5: the target away from the entry
			configureGx(Math.Abs(target - planned));
			string name = side > 0 ? "AV03LE" : "AV03SE";
			double gxStop = exitPlan(side > 0, planned, widened, q, market(widened), name);
			if (double.IsNaN(gxStop)) { logSkip("plan-rejected", at + "GX exitPlan rejected the plan"); return; }
			m_q = q;
			if (side > 0) (entryOpen() ? m_le : null)?.Send(m_q);
			else (entryOpen() ? m_se : null)?.Send(m_q);
			m_sent = true;
			double r = Math.Abs(planned - gxStop);
			if (traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, ID + " ARM side(" + sd + ") entry(" + _Av03Rules.Num(planned) + ") stop(" + _Av03Rules.Num(gxStop) + ") target(" + _Av03Rules.Num(target) + ") R(" + _Av03Rules.Num(r)
					+ ") q(" + q + ") trend(" + trText + ") range(" + _Av03Rules.Num(s.Range) + ") time(" + time + " ET)");
			if (journalOn()) journalArm(name, planned, gxStop, target, null);
		}

		// ---- GX (spec 46 section 5) ----

		private void configureGx(double targetPoints)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = ETargetMode.SingleTarget;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points; GxConfig.FinalTargetValue = targetPoints;
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.HoldOvernight;
			GxConfig.FlatByHHMM = -1;
			GxConfig.MaxHoldDays = MaxHoldSessions;   // 9: the flat-by cutoff of the 9th open trading date after the entry session (10 sessions counting the entry session)
			GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;
			GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;
			GxConfig.NewsExitMinutes = NewsExitMinutes;
		}

		private ExitMarket market(double widened)
		{
			ExitMarket mkt = new ExitMarket();
			mkt.Tick = orderTick(); mkt.FloorTicks = m_floorTicks;
			try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			mkt.EntryStop = widened; mkt.SignalLow = Bars.Low[0]; mkt.SignalHigh = Bars.High[0];
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);   // Data1 minutes
			return mkt;
		}

		/// <summary>Section 5 roll flatten (AV-01 pre-splice flatten, as A2-14): GxInvalidate at or after the 15:45 ET bar of the last session before the Table roll
		/// date; rollResetOn(1) only as a fallback if a position is still open on the splice bar.</summary>
		private void rollFlatten(DateTime day, DateTime et, int pos, bool rollReset)
		{
			if (GxInvalidate || pos == 0 || RollDetection == ERollDetection.Off) return;
			int sessionsToRoll = _Av03Rules.SessionsToRoll(tradingDayKey(Bars.Time[0]), RollDates);
			int etMin = (int)et.TimeOfDay.TotalMinutes;
			bool due = _Av03Rules.RollFlattenDue(sessionsToRoll, _Av03Rules.RollFlattenSessions, etMin, _Av03Rules.RollFlattenEtHHMM);
			if (!due && !rollReset) return;
			GxInvalidate = true;
			if (traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, ID + " roll-flatten day(" + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ") time(" + _Av03Rules.Clock(et.TimeOfDay) + " ET) "
					+ (due ? "pre-splice flatten, sessionsToRoll " + sessionsToRoll : "fallback flatten on the splice bar (rollResetOn)") + ": GxInvalidate before exitBar");
		}

		// ---- position ----

		private void onFill(int pos)
		{
			m_inTrade = true; m_sent = false;
			m_side = pos > 0 ? +1 : -1;
			m_held = 1; m_heldDay = tradingDayKey(Bars.Time[0]);
			m_fill = StrategyInfo.AvgEntryPrice;
			m_mfe = 0; m_mae = 0; m_netAtEntry = NetProfit;
		}

		private void track(DateTime day)
		{
			if (day != m_heldDay) { m_heldDay = day; m_held++; }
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
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Av03Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") held(" + m_held + ")");
			resetTrade();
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

		private static bool isMinutes(IInstrument b, int minutes)
		{
			try { return b != null && b.Info.Resolution.Type == EResolution.Minute && b.Info.Resolution.Size == minutes; }
			catch (Exception) { return false; }
		}

		// ---- logging and helpers ----

		private void logCfg()
		{
			m_cfgLogged = true;
			ensureFloor();
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " AnchorK(" + _Av03Rules.Num(AnchorK) + ") PinchAtr(" + _Av03Rules.Num(PinchAtr) + ") PinchBars(" + PinchBars + ") Direction(" + Direction + ") Side(" + Side
				+ ") deltaTicks(" + DeltaMinTicksLong + "/" + DeltaMinTicksShort + ") deltaAtr(" + _Av03Rules.Num(DeltaAtrLong) + "/" + _Av03Rules.Num(DeltaAtrShort) + ") targetRangeMult(" + _Av03Rules.Num(TargetRangeMultLong) + "/" + _Av03Rules.Num(TargetRangeMultShort)
				+ ") MaxHoldSessions(" + MaxHoldSessions + ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ") newsExitMin(" + NewsExitMinutes + ") cut-off(" + NoEntryMinutesBeforeFlat + " min) data2(60m"
				+ (m_noSeries ? ", NOT 60m: no trades" : "") + ") daily(Data3, sma20) sizing(" + SizingMode + ") family(" + PortfolioFamily + ")");
		}

		private double minutesToNews()
		{
			if (NewsExitMinutes <= 0) return double.NaN;
			try { var e = EventCalendar; return e != null ? e.MinutesTo(EEventTier.T1) : double.NaN; } catch (Exception) { return double.NaN; }
		}

		/// <summary>Prog 7.6: 0 &lt; MinutesTo(T1) &lt; NewsExitMinutes + bar minutes blocks new entries (PS-25:1069-1074).</summary>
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
