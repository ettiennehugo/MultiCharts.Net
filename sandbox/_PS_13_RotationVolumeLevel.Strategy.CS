// ## 1. Identity
// Catalogue ID: PS-13
// ID mapping: PS-13 -> _PS_13_RotationVolumeLevel.Strategy.CS (class _PS_13_RotationVolumeLevel).
// Name: PS-13 volume-accumulation breakout, first-touch retest of the rotation POC (merged DV-03)
// Header version: 2
// Rules version: specs/strategies/49-ps-13-volume-accumulation-breakout-first-touch.md Rev 1.2 (locked 2026-12-29). Full-spec rebuild in place of the 2026-11-15 sandbox port.
// Study class: _PS_13_RotationVolumeLevel
// File: sandbox/_PS_13_RotationVolumeLevel.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/49-ps-13-volume-accumulation-breakout-first-touch.md Rev 1.2 (catalogue PS-13 with merged DV-03; Dale VP "volume accumulation"; catalogue sections 2.1-2.3).
// Taken from the source: a RotationBars (6) 15-minute rotation with box range <= BoxAtrFrac (1.5) x ATR15m(14), a 15-minute breakout bar closing strictly outside the box with range
// >= BreakoutAtrFrac (1.5) x ATR15m, the rotation POC from the 1-minute range profile as the level (variant: the near edge of the HVN containing the POC), the first-send check
// (crossed-before-window), a resting limit at the level on RTH value bars from 09:45 ET to the entry cut-off, first touch only, valid 5 sessions, the stop StopAtrFrac (0.10) x ATR200d
// beyond the level (cost-floored), the 2R target, flat by 15:55 ET, the short mirror; the HL / LH sweep variant and the DV-03 follow-through variant.
// Research assumption: none beyond the locked spec. The port's Ps13Config, its own daily ATR (stepDailyAtr), RestingEntry / sandboxBook(), flatAt() and the host exit orders
// are replaced by this rebuild; the file and class name are kept (spec 49 section 14 item 12).
//
// ## 3. Hypothesis
// Mechanism: a rotation with a heavy-volume price that is then left with a strong move marks where the move's sponsors built positions; they defend the first retest.
// Link: specs/strategies/49-ps-13-volume-accumulation-breakout-first-touch.md section 1. Test: K-FL, K-ST. Kill: first touches <= stale touches. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: on each new closed 15-minute Data2 bar (24h, overnight included): box = the RotationBars closed bars before it; ATR15m = the mean true range of the 14 closed bars
// before it. Rotation when ATR15m > 0 and box high - box low <= BoxAtrFrac x ATR15m (equality qualifies); upward breakout when the bar closes strictly above the box high and
// its range >= BreakoutAtrFrac x ATR15m (equality qualifies); downward mirror. A qualifying breakout replaces any live level (same or opposite side, level-replaced). The level is
// the POC of RangeProfileAfter(1, boxStart, boxEnd) (coverage >= 0.95), or the HVN near edge. The stops and the target are frozen at the arm.
// Entry: the limit PS13LE (short PS13SE) at the level, sent only on an RTH value bar (IsRthValueBarEt) with ET close at or after 09:45 ET while entryOpen() is true, never in the
// evening session. At each session's first send the level is spent as crossed-before-window when any bar since the breakout (later sessions: since the last check) traded through
// it, or the close is not on the approach side; a level armed inside the window is sent on its arming bar and skips the check. After the check the first RTH touch spends the
// level, filled or not. Variant Hl: after the check, the first RTH touch at or after 09:45 ET, then the first completed RTH 5-minute HL (low above the previous 5-minute low,
// close above the level) within HlBars (6) 5-minute bars: buy stop PS13LE 1 tick above its high until the entry cut-off.
// Management: none by the host. GX holds the stop, the single target and the flat-by exit; no break-even, no trail, no adds.
// Exit: GX stop PS13LS / PS13SS, target PS13LT / PS13ST at level +/- TargetR x risk, flat by 15:55 ET (PS13LX / PS13SX); a news exit when NewsExitMinutes > 0.
// The host sends no exit order of its own; exitPlan is called in the same CalcBar as the entry Send whenever q changed or GX is not armed.
//
// ## 5. Timing
// Signal evaluated: closed bars only. CalcBar returns unless Bars.Status is EBarState.Close. Rotation and breakout on closed 15-minute Data2 bars (HtfClosedBar(2, ...)), detected on
// the Data1 bar that closes with them; the profile, touches, the first-send check, the 5-minute HL and fills on Data1.
// Order sent: limit PS13LE / PS13SE at the level (Hl variant: stop PS13LE / PS13SE), re-sent on every qualifying closed Data1 bar.
// Can fill: the next Data1 bar or a later bar while the order rests. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: no. Each level gives one first touch; a fill, a touch, a crossing, expiry, replacement and a roll reset spend or clear it.
// Same session after a stop: only on a new level from a new qualifying breakout.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; @NQ and @CL as replication (MiniPC dxFeed has no 2024 one-minute @CL history). Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 15-minute. Data3 = 1-day (ADV20, AdvDataStream).
// Data1: @ES 1-minute, dxFeed continuous unadjusted, 24h Globex template, Build Volume On = Trade Volume (the base class refuses a futures stream on Tick Count with an Error
// and an exception at StartCalc). Tests use data through 2024-12-31 only; Data1 and Data3 start around March 2023 or earlier so ATR200d is warm for 2024.
// Data2: @ES 15-minute, same symbol and template, Trade Volume: the rotation, the breakout and ATR15m.
// Further series: Data3 = 1-day, same symbol, Trade Volume: M-DAILY ATR200d (DailyConfig.dataStream = 3, atrLength = 200, atrRestartOnRoll = false) and the ThreeCap ADV20
// (the research chart sets AdvDataStream = 3; the input default stays 0 = not set).
// Warmup: max(RotationBars, 14) + 3 Data2 bars (the box, ATR15m and their prior closes); ATR200d (about 200 daily sessions; DailyContext reads one Data3 bar per close with no backfill).
//
// ## 9. Entry and filters
// All of these must be true: a live level that passed this session's first-send check, follow-through met (FollowThroughFrac > 0 only), flat, an RTH value bar with ET close at or
// after 09:45 ET and entryOpen() true, not a roll-window day (IsRollWindow(day) || rollOn(1)), no EventBlackout, not inside the NewsExitMinutes window, and a sizer q of at least 1.
// Skip when: warmup, no-profile, stop-beyond-entry, no-target, size-0, side-off, touch-unfilled, touch-outside-rth, crossed-before-window, no-follow-through, hl-timeout,
// hl-failed, entry-paused, level-expired, level-replaced, roll-window, event-blackout, news, position-open (rate-limited Info lines through logSkip; lines after the arm carry risk$/ct).
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it (catalogue 2.1,
// early closes included); the limit is cancelled there (entry-paused) and the next session's first send re-runs the check.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, plannedEntry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview section 7.8.1), or FixedContracts in the
// mechanics mode. Planned entry = the level (Hl variant: the stop price). q is recomputed on each send. Every entry order sends q; GX plans q lots.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a rate-limited
// size-0 line naming risk$ per contract, never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: PS13LE / PS13SE (limit at the level; Hl variant: stop 1 tick beyond the HL / LH bar), Contracts.UserSpecified with q in Send.
// Exit orders: GX only (prefix PS13): PS13LS / PS13SS stop, PS13LT / PS13ST target, PS13LX / PS13SX market exits (PS13LT1 / ST1 and PS13LF / SF are created by createGxOrders and
// unused with SingleTarget).
// Fill assumption: a limit rests until filled and needs a trade-through; a stop fills on a touch. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor (@ES 14 ticks) widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: exitBar on every closed Data1 bar (GxMinutesToNews = minutesToNews() first). No break-even, no trail, no partial, no adds. The level is spent by the fill.
//
// ## 13. Exits
// Hard stop: level - StopAtrFracLong x ATR200d (short: level + StopAtrFracShort x ATR200d), ATR200d read at the arm, widened to m_floorTicks ticks from the level when closer.
// Both stops must be at least 1 tick beyond the planned entry before proposeSize (stop-beyond-entry). GX EntryProvided.
// Target: level + TargetR x (level - structural stop) (short mirror), frozen at the arm. GX SingleTarget, FinalTargetUnit Points, FinalTargetValue = |target - planned entry|.
// Time exit: flat by 15:55 ET (GxConfig.SessionExit = FlatBy, FlatByHHMM = -1, early close RTH close - 5 min). No overnight hold. TimeStopBars / TimeStopMinutes / MaxHoldDays 0.
// Invalidation: before the fill: the first touch, crossed-before-window, no-follow-through, hl-timeout, hl-failed, level-expired (more than ValidSessions sessions), level-replaced,
// rollResetOn(1). None after the fill.
//
// ## 14. Regimes
// Suitable: sessions that leave a tight rotation with a strong breakout and then pull back to it.
// Unsuitable: failed breakouts (the level becomes resistance), roll-window days, tier-1 news windows.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "PS").
// Engines enabled: F-PROF (RangeProfiles.enabled, RangeProfileAfter on Data1, RangeStatsOf coverage, hvns), M-MTF (HtfStreams = { 2 }, HtfClosedBar), M-DAILY (NeedsDaily,
// DailyConfig.dataStream 3, atrLength 200, atrRestartOnRoll false: DailyContext.Atr20d is the Wilder ATR of atrLength, so with 200 it is ATR200d; the name is misleading),
// F-SESS, M-EVENT (T1 -2/+10), M-INSTR (cost floor), embedded GX.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10
// (no flatten). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; 15-minute bars, the box, ATR15m and the breakout are read only from closed Data2 bars (HtfClosedBar); the
// range profile covers closed 1-minute bars inside the box; 5-minute HL bars are completed Data1 aggregates.
// Repaint: Not applicable (closed bars only).
// Survivorship: Not applicable
// Rolls: rollResetOn(1) clears the level and any pending order (multi-day levels reset at rolls); no entry on a roll-window day (IsRollWindow(day) || rollOn(1)).
// Data quality: a breakout whose box profile covers less than 95% of the box bars is skipped (no-profile). Most breakouts complete outside RTH (synthetic replay about two thirds).
// Other: the first-send check also judges the check bar's own range: a trade through the level on that bar spends it (crossed-before-window; the 09:45 bar is one of the 09:31-09:45
// touches); once the check passes, a touch on that bar that only reaches the level is the first touch (Limit: touch-unfilled before any send; Hl: the touch bar).
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
//
// Input: Side
// Purpose: direction filter (spec 49 section 4 step 8).
// Default: Both
// Units: none (typed nested enum ESide)
// Range: Both, LongOnly, ShortOnly. Any other value logs an Error and throws ArgumentException.
// Effect: a level on a blocked side is skipped side-off and spent (it still replaces a live level, being a newer qualifying breakout).
// Interactions: StopAtrFracLong / StopAtrFracShort.
// Fixed or research-tuned: fixed
//
// Input: EntryMode
// Purpose: the entry at the level (spec 49 section 4 steps 5-7, section 14 item 5).
// Default: Limit
// Units: none (typed nested enum EEntryMode)
// Range: Limit, Hl. Any other value logs an Error and throws ArgumentException.
// Effect: Limit rests a limit at the level from the first send; Hl waits for the first RTH touch, then the first completed RTH 5-minute HL (short: LH) closing beyond the level within
// HlBars bars and sends a stop 1 tick beyond that bar; the touch spends the level either way.
// Interactions: HlBars; the first-send check applies to both.
// Fixed or research-tuned: research-tuned (sweep axis Limit / Hl)
//
// Input: LevelMode
// Purpose: which price in the rotation is the level (spec 49 section 4 step 3, section 14 item 3).
// Default: Poc
// Units: none (typed nested enum ELevelMode)
// Range: Poc, HvnNearEdge. Any other value logs an Error and throws ArgumentException.
// Effect: Poc uses the rotation POC; HvnNearEdge uses the near edge (long: high, short: low) of the HVN containing the POC, or the POC when no HVN contains it.
// Interactions: the stop and target are measured from the level.
// Fixed or research-tuned: fixed (DV-03 variant B registered)
//
// Input: RotationBars
// Purpose: the rotation length (spec 49 section 4 step 2).
// Default: 6
// Units: closed 15-minute Data2 bars
// Range: 3 to 24. Outside the range logs an Error and throws ArgumentException.
// Effect: the box is the RotationBars closed 15-minute bars before the breakout bar.
// Interactions: BoxAtrFrac; the warm-up needs max(RotationBars, 14) + 3 Data2 bars.
// Fixed or research-tuned: fixed (DV-03 sweep {6, 12} not run)
//
// Input: BoxAtrFrac
// Purpose: the maximum rotation range (spec 49 section 4 step 2).
// Default: 1.5
// Units: multiple of ATR15m (simple mean of the 14 closed 15-minute true ranges before the breakout bar)
// Range: greater than 0 and at most 5. Outside the range logs an Error and throws ArgumentException.
// Effect: a rotation needs box high - box low <= BoxAtrFrac x ATR15m; equality qualifies.
// Interactions: RotationBars, BreakoutAtrFrac.
// Fixed or research-tuned: fixed
//
// Input: BreakoutAtrFrac
// Purpose: the minimum breakout-bar range (spec 49 section 4 step 2).
// Default: 1.5
// Units: multiple of ATR15m
// Range: greater than 0 and at most 5. Outside the range logs an Error and throws ArgumentException.
// Effect: the breakout bar's high - low must be >= BreakoutAtrFrac x ATR15m (equality qualifies) and its close strictly outside the box.
// Interactions: BoxAtrFrac.
// Fixed or research-tuned: fixed
//
// Input: FollowThroughFrac
// Purpose: the DV-03 follow-through variant (spec 49 section 4 step 4a, section 14 item 4).
// Default: 0 (not required)
// Units: multiple of the box width (box high - box low)
// Range: 0 to 3. Outside the range logs an Error and throws ArgumentException.
// Effect: when > 0, a closed Data1 bar after the arming bar must reach box high + FollowThroughFrac x box width (short: box low - ... ) before the level is eligible; a touch of the
// level first spends it (no-follow-through); the first-send check runs at the first send after follow-through.
// Interactions: the first-send check.
// Fixed or research-tuned: fixed (DV-03 variant 1.0 registered)
//
// Input: HlBars
// Purpose: the HL time limit of the Hl variant (spec 49 section 4 step 7).
// Default: 6
// Units: completed RTH 5-minute bars after the touch bar
// Range: 1 to 24. Outside the range logs an Error and throws ArgumentException.
// Effect: with EntryMode = Hl, no HL within HlBars completed RTH 5-minute bars after the touch spends the level (hl-timeout). Ignored with EntryMode = Limit.
// Interactions: EntryMode.
// Fixed or research-tuned: fixed
//
// Input: ValidSessions
// Purpose: the level's validity (spec 49 section 4 step 1, section 14 item 7).
// Default: 5
// Units: sessions after the arming session, counted on the first RTH value bar of each trading day
// Range: 1 to 20. Outside the range logs an Error and throws ArgumentException.
// Effect: when the count exceeds ValidSessions the level is cleared (level-expired) on that session's first RTH value bar.
// Interactions: rolls clear the level earlier.
// Fixed or research-tuned: fixed (catalogue PS-13)
//
// Input: StopAtrFracLong / StopAtrFracShort
// Purpose: the stop distance beyond the level (spec 49 section 5, section 14 item 8).
// Default: 0.10 / 0.10
// Units: multiple of ATR200d (M-DAILY Wilder ATR, length 200, carried over rolls)
// Range: greater than 0 and at most 1. Outside the range logs an Error and throws ArgumentException.
// Effect: structural stop = level -/+ StopAtrFrac x ATR200d, widened to the cost floor from the level when closer; both must be at least 1 tick beyond the planned entry.
// Interactions: TargetR (the target is measured from the structural stop); the cost floor (optionalCostFloor).
// Fixed or research-tuned: research-tuned (sweep axis {0.10, 0.20})
//
// Input: TargetR
// Purpose: the target distance (spec 49 section 5, section 14 item 9).
// Default: 2.0
// Units: multiple of the structural risk (|level - structural stop|)
// Range: greater than 0 and at most 10. Outside the range logs an Error and throws ArgumentException.
// Effect: target = level +/- TargetR x |level - structural stop|, frozen at the arm; a target not at least 1 tick beyond the planned entry skips no-target.
// Interactions: StopAtrFracLong / StopAtrFracShort.
// Fixed or research-tuned: fixed
//
// Input: NewsExitMinutes
// Purpose: pre-release exit and entry window (Prog 7.6).
// Default: 0 (off)
// Units: minutes
// Range: 0 to 120. Outside the range logs an Error and throws ArgumentException.
// Effect: when > 0, no order is sent (news, the level is kept) while 0 < minutes to the next tier-1 release < NewsExitMinutes + Data1 bar minutes, and GX exits NewsExitMinutes
// before the release.
// Interactions: the tier-1 EventBlackout (-2/+10 minutes).
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: no new entry in the last N minutes before the date-aware flat-by cutoff (catalogue 2.1: no new entries after 15:30; flat by 15:55).
// Default: 25 minutes (owner 2026-11-22 22:50 CT).
// Units: minutes
// Range: 0 or more. Below 0 logs an Error and throws ArgumentException. 0 disables the window (the flat-by cutoff itself still blocks).
// Effect: an entry order is not sent when its fill bar (the next bar) would end at or after the cutoff minus N minutes. An early close moves it (ES 13:10 ET flat: none from 12:45 ET).
// A pending limit is cancelled there (entry-paused) and the level stays live for the next session; an Hl stop is cancelled and the level spent.
// Interactions: the flat-by cutoff (FlatBy, early-close aware).
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview section 7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset.
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1; AdvDataStream 0 or a 1-day Data
// index (3 on the research chart).
// Effect: sets the entry size. ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT); a 1-lot q with a scale exit follows SingleLotMode.
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-12-29. No result for this file has been read.
// catalogue-default: judge this file by its catalogue kill (first touches <= stale touches), catalogue section 2.3 and the A2 generic kill. The stricter stated rule decides. This
// header does not change the catalogue.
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
// Uncertainty: no run yet; synthetic replay about 0.75-0.9 fills per month (spec 49 section 1); the holdout still sealed.
// No automatic retune. No autonomous live trading. A later parameter change is a new set, written offline.
//
// ## 21. Log diagnostics
// journalArm name: PS13LE / PS13SE, when a level's entry is first sent.
// logSignal tag: PS-13
// Skip / flatten lines: PS-13 SKIP reason(...) lines at Info, rate-limited per reason per trading day (risk$/ct once a stop exists); PS-13 CFG (Info), PS-13 BOX, PS-13 ARM,
// PS-13 HLTOUCH, PS-13 FILL-EXIT and PS-13 EXIT at Journal; PS-13 DIAG15 at Verbose (box and breakout ranges in ATR15m units, no prices).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the skip lines; Verbose for DIAG15). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together, also
// rename the internal _Ps13Rules, _Ps13Bar, _Ps13Act and _Ps13Book.
// The pure rules (_Ps13Rules) and the setup state machine (_Ps13Book) compile off-MC under PS13_OFFMC for tests/Ps13Tests; the strategy class is behind #if !PS13_OFFMC.
// The worked example class was _Ex07RotationVolumeLevel. No sandbox file derives from this class.
// IOG is disabled.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>PS-13 rules that do not touch MultiCharts (spec 49 sections 3, 4, 5, 5a, 8). tests/Ps13Tests compiles this file with PS13_OFFMC.</summary>
	internal static class _Ps13Rules
	{
		public const int Atr15Length = 14;
		public const double CoverageMin = 0.95;
		public static readonly TimeSpan EntryStart = new TimeSpan(9, 45, 0);
		private const double Eps = 1e-9;

		public static string Num(double v) { return double.IsNaN(v) ? "NaN" : v.ToString("0.00##", CultureInfo.InvariantCulture); }
		public static string Clock(TimeSpan t) { return t.ToString(@"hh\:mm", CultureInfo.InvariantCulture); }

		/// <summary>One true range: max(high - low, |high - prevClose|, |low - prevClose|).</summary>
		public static double TrueRange(double high, double low, double prevClose)
		{
			return Math.Max(high - low, Math.Max(Math.Abs(high - prevClose), Math.Abs(low - prevClose)));
		}

		/// <summary>Section 3: ATR15m = the simple mean of the true ranges (index 0 = the newest bar before the breakout bar); NaN when empty or the lengths differ.</summary>
		public static double MeanTrueRange(double[] high, double[] low, double[] prevClose)
		{
			if (high == null || low == null || prevClose == null || high.Length == 0 || high.Length != low.Length || high.Length != prevClose.Length) return double.NaN;
			double s = 0;
			for (int i = 0; i < high.Length; i++) s += TrueRange(high[i], low[i], prevClose[i]);
			return s / high.Length;
		}

		/// <summary>Section 4 step 2: box high / low = the highest high / lowest low of the rotation bars.</summary>
		public static void Box(double[] high, double[] low, out double boxH, out double boxL)
		{
			boxH = double.NaN; boxL = double.NaN;
			if (high == null || low == null || high.Length == 0 || high.Length != low.Length) return;
			boxH = high[0]; boxL = low[0];
			for (int i = 1; i < high.Length; i++) { boxH = Math.Max(boxH, high[i]); boxL = Math.Min(boxL, low[i]); }
		}

		/// <summary>Section 4 step 2: rotation when ATR15m > 0 and box high - box low <= BoxAtrFrac x ATR15m (equality qualifies).</summary>
		public static bool Rotation(double boxH, double boxL, double atr15, double boxAtrFrac)
		{
			return atr15 > 0 && !double.IsNaN(boxH) && !double.IsNaN(boxL) && boxH - boxL <= boxAtrFrac * atr15 + Eps;
		}

		/// <summary>Section 4 step 2 / 5a: +1 when the bar closes strictly above the box high, -1 strictly below the box low, and its range >= BreakoutAtrFrac x ATR15m
		/// (equality qualifies); 0 otherwise.</summary>
		public static int BreakoutSide(double close, double high, double low, double boxH, double boxL, double atr15, double breakoutAtrFrac)
		{
			if (!(atr15 > 0) || high - low < breakoutAtrFrac * atr15 - Eps) return 0;
			if (close > boxH) return +1;
			if (close < boxL) return -1;
			return 0;
		}

		/// <summary>Section 4 step 3 variant B: the near edge of the HVN containing the POC (long: its high, short: its low); the POC when no HVN contains it.</summary>
		public static double HvnNearEdge(int side, double poc, double[] hvnLow, double[] hvnHigh)
		{
			if (hvnLow == null || hvnHigh == null) return poc;
			for (int i = 0; i < hvnLow.Length && i < hvnHigh.Length; i++)
				if (hvnLow[i] <= poc && poc <= hvnHigh[i]) return side > 0 ? hvnHigh[i] : hvnLow[i];
			return poc;
		}

		/// <summary>A touch: long Low <= level, short High >= level.</summary>
		public static bool Touched(int side, double high, double low, double level)
		{
			return side > 0 ? low <= level : side < 0 && high >= level;
		}

		/// <summary>A trade through the level (a crossing): long Low < level, short High > level. A bar that only reaches the level is not a crossing.</summary>
		public static bool Through(int side, double high, double low, double level)
		{
			return side > 0 ? low < level : side < 0 && high > level;
		}

		/// <summary>Section 4 step 5 (b): the close is on the approach side (long Close > level, short Close < level).</summary>
		public static bool ApproachOk(int side, double close, double level)
		{
			return side > 0 ? close > level : side < 0 && close < level;
		}

		/// <summary>Section 4 step 5: the first-send check passes when nothing traded through the level since the breakout / the last check (this bar included) and the close
		/// is on the approach side.</summary>
		public static bool FirstSendOk(int side, bool crossedBefore, double high, double low, double close, double level)
		{
			return !crossedBefore && !Through(side, high, low, level) && ApproachOk(side, close, level);
		}

		/// <summary>Section 4 step 4a: follow-through met when a bar's high >= box high + frac x width (short: low <= box low - frac x width).</summary>
		public static bool FollowThrough(int side, double high, double low, double boxH, double boxL, double frac)
		{
			double w = boxH - boxL;
			return side > 0 ? high >= boxH + frac * w - Eps : side < 0 && low <= boxL - frac * w + Eps;
		}

		/// <summary>Section 5: structural stop = level -/+ StopAtrFrac x ATR200d.</summary>
		public static double StructuralStop(int side, double level, double stopAtrFrac, double atr200d)
		{
			return level - side * stopAtrFrac * atr200d;
		}

		/// <summary>Section 5: the stop moved out to floorDist from the level when it is closer.</summary>
		public static double Widen(int side, double level, double stop, double floorDist)
		{
			double lim = level - side * Math.Max(0, floorDist);
			return side > 0 ? Math.Min(stop, lim) : Math.Max(stop, lim);
		}

		/// <summary>Section 4 step 4: the stop is at least 1 tick beyond the planned entry (long below, short above).</summary>
		public static bool StopOk(int side, double plannedEntry, double stop, double tick)
		{
			if (double.IsNaN(stop) || double.IsNaN(plannedEntry)) return false;
			double tol = 1e-6 * tick;   // GX spec rev 1.4 §4.14.4 item 4: tick-relative, exact on grid prices for any tick size
			return side > 0 ? stop <= plannedEntry - tick + tol : side < 0 && stop >= plannedEntry + tick - tol;
		}

		/// <summary>Section 5: target = level +/- TargetR x |level - structural stop|.</summary>
		public static double Target(int side, double level, double structural, double targetR)
		{
			return level + side * targetR * Math.Abs(level - structural);
		}

		/// <summary>Section 4 step 4: the target is at least 1 tick beyond the planned entry.</summary>
		public static bool TargetOk(int side, double target, double plannedEntry, double tick)
		{
			if (double.IsNaN(target) || double.IsNaN(plannedEntry)) return false;
			return side > 0 ? target >= plannedEntry + tick - Eps : side < 0 && target <= plannedEntry - tick + Eps;
		}

		/// <summary>Section 4 step 5 / 7: the entry window = an RTH value bar with ET close at or after 09:45 ET and entryOpen() true (never the evening session).</summary>
		public static bool EntryWindow(bool rthValueBar, TimeSpan closeEt, bool entryOpen)
		{
			return rthValueBar && closeEt >= EntryStart && entryOpen;
		}

		/// <summary>Section 4 step 7: the HL (short: LH) is a completed RTH 5-minute bar whose low is above the previous 5-minute bar's low (short: high below the previous
		/// high) and whose close is beyond the level.</summary>
		public static bool HlOk(int side, double fiveHigh, double fiveLow, double fiveClose, double prevHigh, double prevLow, double level)
		{
			if (side > 0) return !double.IsNaN(prevLow) && fiveLow > prevLow && fiveClose > level;
			return side < 0 && !double.IsNaN(prevHigh) && fiveHigh < prevHigh && fiveClose < level;
		}

		/// <summary>Section 4 step 7: hl-failed, a 5-minute close back through the level (long below, short above) before the HL.</summary>
		public static bool HlFailed(int side, double fiveClose, double level)
		{
			return side > 0 ? fiveClose < level : side < 0 && fiveClose > level;
		}

		/// <summary>Section 4 step 7: the stop entry 1 tick beyond the HL bar (long above its high, short below its low).</summary>
		public static double HlStopPrice(int side, double fiveHigh, double fiveLow, double tick)
		{
			return side > 0 ? fiveHigh + tick : fiveLow - tick;
		}

		/// <summary>risk$ per contract for the skip lines.</summary>
		public static double RiskPerContract(double entry, double stop, double bpv)
		{
			return double.IsNaN(entry) || double.IsNaN(stop) ? double.NaN : Math.Abs(entry - stop) * bpv;
		}

		/// <summary>Section 8.1 input validation. Returns the problems, empty when valid.</summary>
		public static List<string> InputProblems(int rotationBars, double boxAtrFrac, double breakoutAtrFrac, double followThroughFrac, int hlBars, int validSessions,
			double stopLong, double stopShort, double targetR, int newsExit, int noEntry)
		{
			var bad = new List<string>();
			if (rotationBars < 3 || rotationBars > 24) bad.Add("RotationBars " + rotationBars + " must be 3 to 24");
			if (!(boxAtrFrac > 0 && boxAtrFrac <= 5)) bad.Add("BoxAtrFrac " + Num(boxAtrFrac) + " must be > 0 and <= 5");
			if (!(breakoutAtrFrac > 0 && breakoutAtrFrac <= 5)) bad.Add("BreakoutAtrFrac " + Num(breakoutAtrFrac) + " must be > 0 and <= 5");
			if (!(followThroughFrac >= 0 && followThroughFrac <= 3)) bad.Add("FollowThroughFrac " + Num(followThroughFrac) + " must be 0 to 3");
			if (hlBars < 1 || hlBars > 24) bad.Add("HlBars " + hlBars + " must be 1 to 24");
			if (validSessions < 1 || validSessions > 20) bad.Add("ValidSessions " + validSessions + " must be 1 to 20");
			if (!(stopLong > 0 && stopLong <= 1)) bad.Add("StopAtrFracLong " + Num(stopLong) + " must be > 0 and <= 1");
			if (!(stopShort > 0 && stopShort <= 1)) bad.Add("StopAtrFracShort " + Num(stopShort) + " must be > 0 and <= 1");
			if (!(targetR > 0 && targetR <= 10)) bad.Add("TargetR " + Num(targetR) + " must be > 0 and <= 10");
			if (newsExit < 0 || newsExit > 120) bad.Add("NewsExitMinutes " + newsExit + " must be 0 to 120");
			if (noEntry < 0) bad.Add("NoEntryMinutesBeforeFlat " + noEntry + " must be >= 0");
			return bad;
		}
	}

	/// <summary>One closed Data1 bar as the PS-13 setup sees it.</summary>
	internal sealed class _Ps13Bar
	{
		public DateTime Day;          // tradingDayKey (changes at 18:00 ET)
		public TimeSpan CloseEt;
		public double High, Low, Close;
		public bool Rth;              // IsRthValueBarEt on the Data1 close
		public bool EntryOpen;        // entryOpen()
		public bool Blackout;         // EventBlackout
		public bool News;             // newsWindow()
		public bool RollWindow;       // IsRollWindow(day) || rollOn(1)
		public bool Flat = true;      // no position
		public bool FiveDone;         // a completed RTH 5-minute bar (built from Data1) closes on this bar
		public double FiveHigh, FiveLow, FiveClose;
		public double PrevFiveHigh = double.NaN, PrevFiveLow = double.NaN;   // the previous completed RTH 5-minute bar of the session (NaN at the session's first)
	}

	/// <summary>What the strategy must do after one step of the setup.</summary>
	[Flags]
	internal enum _Ps13Act { None = 0, SendLimit = 1, SendStop = 2, Disarm = 4, Plan = 8, Armed = 16, HlTouch = 32 }

	/// <summary>PS-13 setup state machine (spec 49 sections 4, 5, 5a, 7): the live level, the session count, follow-through, the first-send check, the pending-limit
	/// lifecycle, the first touch and the Hl variant. The strategy feeds it closed Data1 bars and executes its actions; tests/Ps13Tests drives it directly.</summary>
	internal sealed class _Ps13Book
	{
		public const int HlNone = 0, HlWait = 1, HlStop = 2;

		// configuration (synced by the strategy each bar)
		public bool LongAllowed = true, ShortAllowed = true, HlMode;
		public int ValidSessions = 5, HlBars = 6;
		public double FollowThroughFrac;
		public double Tick = 0.25, Bpv = 50;

		// the level (frozen at the arm)
		public int Side;
		public double Level = double.NaN, BoxH = double.NaN, BoxL = double.NaN;
		public double Structural = double.NaN, Widened = double.NaN, Target = double.NaN;
		public DateTime ArmDay = DateTime.MinValue, CountedDay = DateTime.MinValue, CheckedDay = DateTime.MinValue;
		public int Sessions;
		public bool FtMet;
		public bool Crossed;          // a closed Data1 bar after the arm / the last check traded through the level
		public bool Working;          // an entry order was sent on the last step (it rests during the next bar)
		public bool Sent;             // the level's entry has been sent at least once (Plan on the first send)
		public int Q;
		public int Hl = HlNone;
		public DateTime TouchDay = DateTime.MinValue;
		public int FiveCount;
		public bool SkipTouchBucket;  // the touch bar is inside a 5-minute bucket: that bucket is not one of the HlBars bars after it
		public double StopPx = double.NaN;

		public readonly List<string> Events = new List<string>();   // "key|detail"
		public _Ps13Act Act;

		public bool Live { get { return !double.IsNaN(Level); } }
		public double Entry { get { return Hl == HlStop ? StopPx : Level; } }

		public void ResetRun() { Clear(); Events.Clear(); Act = _Ps13Act.None; }

		/// <summary>Clears the level; a working order is cancelled (Disarm).</summary>
		public void Clear()
		{
			if (Working) Act |= _Ps13Act.Disarm;
			Side = 0; Level = BoxH = BoxL = Structural = Widened = Target = double.NaN;
			ArmDay = CountedDay = CheckedDay = DateTime.MinValue; Sessions = 0; FtMet = false; Crossed = false;
			Working = false; Sent = false; Q = 0; Hl = HlNone; TouchDay = DateTime.MinValue; FiveCount = 0; SkipTouchBucket = false; StopPx = double.NaN;
		}

		public void Begin() { Events.Clear(); Act = _Ps13Act.None; }

		private void ev(string key, string detail) { Events.Add(key + "|" + detail); }
		public string Px()
		{
			string s = "side(" + Side + ") level(" + _Ps13Rules.Num(Level) + ")";
			if (!double.IsNaN(Widened) || !double.IsNaN(Structural)) s += " stop(" + _Ps13Rules.Num(Structural) + ") widenedStop(" + _Ps13Rules.Num(Widened) + ")";
			s += ((!(double.IsNaN(Widened) || double.IsInfinity(Widened)) && Side * (Entry - Widened) > 0) ? " risk$/ct(" + _Ps13Rules.Num(Math.Abs(Entry - Widened) * Bpv) + ")" : (!(double.IsNaN(Structural) || double.IsInfinity(Structural)) && Side * (Entry - Structural) > 0) ? " risk$/ct(" + _Ps13Rules.Num(Math.Abs(Entry - Structural) * Bpv) + ")" : (double.IsNaN(Widened) || double.IsInfinity(Widened)) && (double.IsNaN(Structural) || double.IsInfinity(Structural)) ? " risk$/ct(n/a: no stop)" : " risk$/ct(n/a: stop on the wrong side of the entry)");
			return s;
		}
		private void clear(string key, string detail) { ev(key, Px() + " " + detail); Clear(); }
		private bool sideOff(int side) { return side > 0 ? !LongAllowed : !ShortAllowed; }
		private static bool win(_Ps13Bar b) { return _Ps13Rules.EntryWindow(b.Rth, b.CloseEt, b.EntryOpen); }

		/// <summary>Intra-bar step (00): rollResetOn(1) clears the level and cancels any pending order.</summary>
		public void RollReset()
		{
			if (Live) clear("roll-window", "rollResetOn(1): level cleared, any pending order cancelled (multi-day levels reset at rolls)");
		}

		/// <summary>Section 4 step 3: a new qualifying breakout replaces a live level (same or opposite side).</summary>
		public void Replace()
		{
			if (Live) clear("level-replaced", "replaced by a newer qualifying breakout");
		}

		/// <summary>The entry filled: the level is spent.</summary>
		public void Filled() { Working = false; Clear(); }

		/// <summary>The entry filled and GX closed the trade on the same bar (gxNoteEmbeddedFillStop): the level stays spent and the order is never re-sent.</summary>
		public void FillAndExit() { Working = false; Clear(); }

		/// <summary>True when the order working during this bar reached its price (limit: a touch; Hl stop: High >= stop, short Low <= stop): its outcome is judged after exitBar().</summary>
		public bool WorkingReached(_Ps13Bar b)
		{
			if (!Live || !Working) return false;
			if (Hl == HlStop) return Side > 0 ? b.High >= StopPx : b.Low <= StopPx;
			return _Ps13Rules.Touched(Side, b.High, b.Low, Level);
		}

		/// <summary>Section 4 step 1 (intra-bar step 0): on the first RTH value bar of a new trading day count one session against a live level; more than ValidSessions
		/// clears it (level-expired); an order or Hl setup left from the previous session is cancelled.</summary>
		public void Session(_Ps13Bar b)
		{
			if (!Live || !b.Rth || b.Day == CountedDay) return;
			CountedDay = b.Day;
			Sessions++;
			if (Hl != HlNone) { clear("hl-timeout", "Hl setup left from the previous session: level spent"); return; }
			if (Sessions > ValidSessions) { clear("level-expired", "more than ValidSessions(" + ValidSessions + ") sessions after the arming session"); return; }
			if (Working) { Working = false; Act |= _Ps13Act.Disarm; }
		}

		/// <summary>Section 4 step 4: arm a level. Side, both stop checks (before any sizing) and the target check; the level is armed even outside the entry window. A level armed
		/// inside the entry window skips the first-send check and is sent on its arming bar.</summary>
		public bool Arm(_Ps13Bar b, int side, double level, double boxH, double boxL, double structural, double widened, double target, Func<int, double, int> size)
		{
			Side = side; Level = level; BoxH = boxH; BoxL = boxL; Structural = structural; Widened = widened; Target = target;
			if (sideOff(side)) { clear("side-off", "blocked by Side: level spent"); return false; }
			if (!_Ps13Rules.StopOk(side, level, structural, Tick) || !_Ps13Rules.StopOk(side, level, widened, Tick))
			{ clear("stop-beyond-entry", "structuralStop(" + _Ps13Rules.Num(structural) + ") or widenedStop(" + _Ps13Rules.Num(widened) + ") not at least 1 tick beyond the level(" + _Ps13Rules.Num(level) + ")" + ((!(double.IsNaN(widened) || double.IsInfinity(widened)) && side * (level - widened) > 0) ? " risk$/ct(" + _Ps13Rules.Num(Math.Abs(level - widened) * Bpv) + ")" : (!(double.IsNaN(structural) || double.IsInfinity(structural)) && side * (level - structural) > 0) ? " risk$/ct(" + _Ps13Rules.Num(Math.Abs(level - structural) * Bpv) + ")" : (double.IsNaN(widened) || double.IsInfinity(widened)) && (double.IsNaN(structural) || double.IsInfinity(structural)) ? " risk$/ct(n/a: no stop)" : " risk$/ct(n/a: stop on the wrong side of the entry)") + ": level spent"); return false; }
			if (!_Ps13Rules.TargetOk(side, target, level, Tick)) { clear("no-target", "target(" + _Ps13Rules.Num(target) + ") not at least 1 tick beyond the level: level spent"); return false; }
			ArmDay = CountedDay = b.Day; Sessions = 0; FtMet = !(FollowThroughFrac > 0); CheckedDay = DateTime.MinValue; Crossed = false;
			Working = false; Sent = false; Q = 0; Hl = HlNone; StopPx = double.NaN;
			Act |= _Ps13Act.Armed;
			if (FtMet && win(b))
			{
				CheckedDay = b.Day;   // armed inside the entry window: sent on its arming bar, no first-send check
				if (!HlMode && b.Flat && !b.RollWindow) send(b, size, false);
			}
			return true;
		}

		/// <summary>Intra-bar step (1) on each closed Data1 bar after the arming bar: follow-through, crossings, the first-send check, the first touch, pause / resume and sends.</summary>
		public void Step(_Ps13Bar b, Func<int, double, int> size)
		{
			if (!Live) return;
			bool was = Working;
			Working = false;
			core(b, size, was);
			if (was && !Working) Act |= _Ps13Act.Disarm;   // a working order not re-sent on this bar is cancelled
		}

		private void core(_Ps13Bar b, Func<int, double, int> size, bool was)
		{
			int s = Side;
			bool touch = _Ps13Rules.Touched(s, b.High, b.Low, Level), through = _Ps13Rules.Through(s, b.High, b.Low, Level);
			if (!FtMet)
			{
				if (touch) { clear("no-follow-through", "level touched before follow-through (FollowThroughFrac " + _Ps13Rules.Num(FollowThroughFrac) + "): level spent"); return; }
				if (!_Ps13Rules.FollowThrough(s, b.High, b.Low, BoxH, BoxL, FollowThroughFrac)) return;
				FtMet = true;   // eligible from this bar's close; the first-send check runs at the first send
			}
			if (!b.Flat)
			{
				if (through) Crossed = true;
				if (win(b)) ev("position-open", Px() + " a position is open: level kept");
				return;
			}
			if (HlMode) { hl(b, size, was, touch, through); return; }

			bool checkedToday = CheckedDay == b.Day;
			if (was && touch) { clear("touch-unfilled", "first touch while the limit was working, not filled: level spent"); return; }
			if (checkedToday && b.Rth && touch) { clear("touch-unfilled", "first RTH touch after this session's first-send check, limit not resting: level spent"); return; }
			if (b.RollWindow)
			{
				if (was) ev("roll-window", Px() + " roll-window day: pending limit cancelled, level kept");
				preCheck(b, touch, through);
				return;
			}
			if (!win(b))
			{
				if (was) ev("entry-paused", Px() + " pending limit cancelled at the entry cut-off: level kept, the next session's first send re-runs the check");
				preCheck(b, touch, through);
				return;
			}
			if (!checkedToday)
			{
				if (!check(b)) return;
				// Section 4 step 6 (Analyst audit of #311): this session's check has run, so the first-send bar's own touch (one that only reaches the level;
				// a trade through it failed the check) is the first touch: spent before any send, no limit was resting.
				if (touch) { clear("touch-unfilled", "first touch on this session's first-send bar (after the check), limit not resting: level spent"); return; }
			}
			send(b, size, was);
		}

		/// <summary>Before a session's first-send check: an RTH touch that does not cross does not spend the level; outside RTH value bars it is logged; any crossing is
		/// remembered for the check.</summary>
		private void preCheck(_Ps13Bar b, bool touch, bool through)
		{
			if (!b.Rth && touch) ev("touch-outside-rth", Px() + " touched outside RTH value bars (" + (through ? "traded through" : "reached only") + "): judged at the next first-send check");
			if (through) Crossed = true;
		}

		/// <summary>Section 4 step 5: the first-send check of this session; spends the level as crossed-before-window when it fails.</summary>
		private bool check(_Ps13Bar b)
		{
			if (!_Ps13Rules.FirstSendOk(Side, Crossed, b.High, b.Low, b.Close, Level))
			{
				bool crossed = Crossed || _Ps13Rules.Through(Side, b.High, b.Low, Level);
				clear("crossed-before-window", crossed ? "traded through since the breakout or the last check: level spent" : "close(" + _Ps13Rules.Num(b.Close) + ") not on the approach side at the first send: level spent");
				return false;
			}
			CheckedDay = b.Day; Crossed = false;
			return true;
		}

		private void send(_Ps13Bar b, Func<int, double, int> size, bool was)
		{
			string what = HlMode ? "Hl stop" : "limit";
			if (b.Blackout) { ev("event-blackout", Px() + " " + what + " paused (tier-1 blackout -2/+10): level kept"); return; }
			if (b.News) { ev("news", Px() + " " + what + " paused (NewsExitMinutes window): level kept"); return; }
			int q = size(Side, Entry);
			if (q < 1) { ev("size-0", Px() + " " + what + " not sent: sizer q 0 (the binding cap is named by proposeSize's own size 0 (<cap>) line and its SIZE Info qA / qR / qV / bind detail on this bar): level kept"); return; }
			Q = q; Working = true;
			Act |= HlMode ? _Ps13Act.SendStop : _Ps13Act.SendLimit;
			if (!Sent) { Sent = true; Act |= _Ps13Act.Plan; }
		}

		/// <summary>Section 4 step 7: the touch bar (RTH, at or after 09:45 ET) spends the level and starts the HL wait. HlBars counts the completed RTH 5-minute bars
		/// after the touch bar: the bucket that holds a touch bar in its middle is not counted and cannot be the HL (it still counts as hl-failed and as the previous bar).</summary>
		private void startHl(_Ps13Bar b)
		{
			Hl = HlWait; TouchDay = b.Day; FiveCount = 0; Act |= _Ps13Act.HlTouch;   // the touch spends the level: only this Hl setup remains
			SkipTouchBucket = ((int)b.CloseEt.TotalMinutes) % 5 != 0;
		}

		private void hl(_Ps13Bar b, Func<int, double, int> size, bool was, bool touch, bool through)
		{
			if (Hl == HlNone)
			{
				bool checkedToday = CheckedDay == b.Day;
				if (checkedToday && b.Rth && touch)
				{
					if (b.RollWindow) { clear("roll-window", "first touch on a roll-window day (Hl variant): level spent"); return; }
					if (!b.EntryOpen) { clear("touch-unfilled", "first RTH touch after the entry cut-off (Hl variant): level spent"); return; }
					startHl(b);
					return;
				}
				if (b.RollWindow || !win(b)) { preCheck(b, touch, through); return; }
				if (!checkedToday && check(b) && touch) startHl(b);   // Analyst audit of #311: the first-send bar's own touch starts the HL wait (section 4 step 7)
				return;
			}
			if (Hl == HlWait)
			{
				if (b.RollWindow) { clear("roll-window", "roll-window day while waiting for the HL: level spent"); return; }
				if (b.Rth && !b.EntryOpen) { clear("hl-timeout", "no HL before the entry cut-off: level spent"); return; }
				if (!b.FiveDone) return;
				if (_Ps13Rules.HlFailed(Side, b.FiveClose, Level)) { clear("hl-failed", "5-minute close(" + _Ps13Rules.Num(b.FiveClose) + ") back through the level before the HL: level spent"); return; }
				if (SkipTouchBucket) { SkipTouchBucket = false; return; }   // the touch bar's own 5-minute bucket is not after the touch bar
				FiveCount++;
				if (_Ps13Rules.HlOk(Side, b.FiveHigh, b.FiveLow, b.FiveClose, b.PrevFiveHigh, b.PrevFiveLow, Level))
				{
					double entry = TickGrid.Round(EPriceRole.StopEntry, Side > 0, _Ps13Rules.HlStopPrice(Side, b.FiveHigh, b.FiveLow, Tick), Tick);   // GX spec rev 1.4 §4.14.4 step 1: the Hl stop entry, the harder way
					if (!_Ps13Rules.StopOk(Side, entry, Structural, Tick) || !_Ps13Rules.StopOk(Side, entry, Widened, Tick))
					{ clear("stop-beyond-entry", "structuralStop(" + _Ps13Rules.Num(Structural) + ") or widenedStop(" + _Ps13Rules.Num(Widened) + ") not at least 1 tick beyond the Hl stop entry(" + _Ps13Rules.Num(entry) + ")" + ((!(double.IsNaN(Widened) || double.IsInfinity(Widened)) && Side * (entry - Widened) > 0) ? " risk$/ct(" + _Ps13Rules.Num(Math.Abs(entry - Widened) * Bpv) + ")" : (!(double.IsNaN(Structural) || double.IsInfinity(Structural)) && Side * (entry - Structural) > 0) ? " risk$/ct(" + _Ps13Rules.Num(Math.Abs(entry - Structural) * Bpv) + ")" : (double.IsNaN(Widened) || double.IsInfinity(Widened)) && (double.IsNaN(Structural) || double.IsInfinity(Structural)) ? " risk$/ct(n/a: no stop)" : " risk$/ct(n/a: stop on the wrong side of the entry)") + ": level spent"); return; }
					if (!_Ps13Rules.TargetOk(Side, Target, entry, Tick)) { clear("no-target", "target(" + _Ps13Rules.Num(Target) + ") not at least 1 tick beyond the Hl stop entry(" + _Ps13Rules.Num(entry) + "): level spent"); return; }
					Hl = HlStop; StopPx = entry;
					if (win(b)) send(b, size, false);
					return;
				}
				if (FiveCount >= HlBars) clear("hl-timeout", "no HL within HlBars(" + HlBars + ") completed RTH 5-minute bars after the touch: level spent");
				return;
			}
			// HlStop: the stop works until the entry cut-off of the touch session
			if (b.RollWindow) { clear("roll-window", "roll-window day: Hl stop cancelled, level spent"); return; }
			if (!win(b)) { clear("touch-unfilled", "Hl stop cancelled unfilled at the entry cut-off: level spent"); return; }
			send(b, size, was);
		}
	}
}

#if !PS13_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _PS_13_RotationVolumeLevel : _VolumeProfileFuturesBase
	{
		// Spec 49 section 8.1: typed nested enums.
		public enum ESide { Both, LongOnly, ShortOnly }        // default Both
		public enum EEntryMode { Limit, Hl }                   // default Limit (sweep: Hl)
		public enum ELevelMode { Poc, HvnNearEdge }            // default Poc

		private const string ID = "PS-13";
		private const string RulesVersion = "spec49-rev1.2";
		private const int Ds15 = 2;

		[Input] public ESide Side { get; set; }
		[Input] public EEntryMode EntryMode { get; set; }
		[Input] public ELevelMode LevelMode { get; set; }
		[Input] public int RotationBars { get; set; }
		[Input] public double BoxAtrFrac { get; set; }
		[Input] public double BreakoutAtrFrac { get; set; }
		[Input] public double FollowThroughFrac { get; set; }
		[Input] public int HlBars { get; set; }
		[Input] public int ValidSessions { get; set; }
		[Input] public double StopAtrFracLong { get; set; }
		[Input] public double StopAtrFracShort { get; set; }
		[Input] public double TargetR { get; set; }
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

		public _PS_13_RotationVolumeLevel(object _ctx) : base(_ctx)
		{
			Side = ESide.Both; EntryMode = EEntryMode.Limit; LevelMode = ELevelMode.Poc;
			RotationBars = 6; BoxAtrFrac = 1.5; BreakoutAtrFrac = 1.5; FollowThroughFrac = 0; HlBars = 6; ValidSessions = 5;
			StopAtrFracLong = 0.10; StopAtrFracShort = 0.10; TargetR = 2.0;
			NewsExitMinutes = 0; NoEntryMinutesBeforeFlat = 25;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "PS"; } }

		private IOrderPriced m_leLmt, m_seLmt, m_leStp, m_seStp;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private readonly _Ps13Book m_bk = new _Ps13Book();
		private bool m_cfgLogged, m_floorResolved;
		private int m_floorTicks, m_q, m_restQty;
		private DateTime m_last15 = DateTime.MinValue;

		// 5-minute bars built from closed Data1 RTH value bars (Hl variant).
		private DateTime m_fiveDay = DateTime.MinValue;
		private double m_fHigh = double.NaN, m_fLow = double.NaN, m_prevFiveHigh = double.NaN, m_prevFiveLow = double.NaN;
		private bool m_fAny;

		// Trade state.
		private bool m_inTrade;
		private int m_side, m_tradeQty;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR;

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			RangeProfiles.enabled = true;              // F-PROF: the rotation profile from the Data1 bar ring (two days of 1-minute bars)
			NeedsDaily = true; DailyConfig.dataStream = 3; DailyConfig.atrLength = 200; DailyConfig.atrRestartOnRoll = false;   // spec 49 section 3: M-DAILY ATR200d from the Data3 daily series
			GxOrderPrefix = "PS13"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650)
			m_leLmt = OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, "PS13LE", EOrderAction.Buy));
			m_seLmt = OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, "PS13SE", EOrderAction.SellShort));
			// EntryMode = Hl (spec 49 section 5 Orders): the stop entries carry the same names; only one of a side's two orders is sent on a bar.
			m_leStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "PS13LE", EOrderAction.Buy));
			m_seStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "PS13SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			// M-DAILY (spec 49 section 3): DailyContext.Atr20d is the Wilder ATR of DailyConfig.atrLength, so with 200 it is ATR200d. Re-applied before base.StartCalc.
			NeedsDaily = true; DailyConfig.dataStream = 3; DailyConfig.atrLength = 200; DailyConfig.atrRestartOnRoll = false;
			HtfStreams = new[] { Ds15 };
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22: the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _Ps13Rules.InputProblems(RotationBars, BoxAtrFrac, BreakoutAtrFrac, FollowThroughFrac, HlBars, ValidSessions, StopAtrFracLong, StopAtrFracShort, TargetR,
				NewsExitMinutes, NoEntryMinutesBeforeFlat);
			if (!Enum.IsDefined(typeof(ESide), Side)) bad.Add("Side is not a defined ESide");
			if (!Enum.IsDefined(typeof(EEntryMode), EntryMode)) bad.Add("EntryMode is not a defined EEntryMode");
			if (!Enum.IsDefined(typeof(ELevelMode), LevelMode)) bad.Add("LevelMode is not a defined ELevelMode");
			if (bad.Count > 0)
			{
				trace(ETraceLevel.Error, ID + " Error: invalid inputs: " + string.Join("; ", bad.ToArray()));
				throw new ArgumentException("_PS_13_RotationVolumeLevel: invalid inputs: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false; m_q = 0; m_restQty = 0;
			m_bk.ResetRun();
			m_last15 = DateTime.MinValue;
			m_fiveDay = DateTime.MinValue; m_fHigh = m_fLow = m_prevFiveHigh = m_prevFiveLow = double.NaN; m_fAny = false;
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
		// false in the evening Globex session, so the entry window also needs the RTH value-bar test (spec 49 section 7).
		private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }   // #146 date-aware cutoff

		/// <summary>Spec 49 section 4 intra-bar order: (00) rollResetOn(1) before any early return; (0) the session count; (1) the pending-order lifecycle (a working
		/// order whose price was reached is judged after exitBar(): same-bar fill and exit); (2) GxMinutesToNews, exitBar; (3) the Data2 guard and a new closed
		/// 15-minute bar: rotation, breakout, replacement and the arm; (4) the entry Send (a newly armed level inside the entry window is sent on its arming bar).</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;

			// (00) roll reset, before any early return
			bool rollReset = rollResetOn(1);
			m_bk.Begin();
			syncBook();
			if (rollReset) m_bk.RollReset();

			if (!m_cfgLogged) logCfg();
			DateTime day = tradingDayKey(Bars.Time[0]);
			DateTime et = ToEastern(Bars.Time[0]);
			bool rth = IsRthValueBarEt(et);
			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos);
			_Ps13Bar b = readBar(day, et.TimeOfDay, rth, pos == 0);
			flushEvents(b);

			// (0) session count, (1) pending-order lifecycle
			m_bk.Session(b);
			bool defer = pos == 0 && m_bk.WorkingReached(b);
			if (!defer) m_bk.Step(b, sizeFor);
			flushEvents(b);

			// (2)
			if (pos != 0) track();
			else if (GxInvalidate) GxInvalidate = false;
			GxMinutesToNews = minutesToNews();
			exitBar();
			pos = StrategyInfo.MarketPosition;
			if (pos != 0) afterExitBar();
			else
			{
				if (m_inTrade) onFlat();
				if (defer)
				{
					// Same-bar fill and exit (spec 49 section 5 (a)): GX drops its arm inside exitBar() when the entry filled and the trade closed on this bar.
					if (!GxArmed)
					{
						m_bk.FillAndExit(); m_restQty = 0;
						if (journalOn()) trace(ETraceLevel.Journal, ID + " FILL-EXIT the entry filled and GX closed the trade on the same bar at " + _Ps13Rules.Clock(b.CloseEt) + " ET: level spent, no resend");
					}
					else m_bk.Step(b, sizeFor);   // not filled: the touch is judged now (touch-unfilled), or the order is re-sent
					flushEvents(b);
				}
			}
			b.Flat = pos == 0;

			// (3)
			if (!IsExist(Ds15)) logMissingData("Data2");
			else step15(b);
			flushEvents(b);

			// (4)
			sendEntry();
		}

		private void syncBook()
		{
			m_bk.Tick = orderTick();   // rev 1.4 §4.14.2 item 1: MinMove / PriceScale (the book builds the Hl stop-entry price from it)
			m_bk.Bpv = bpv();
			m_bk.HlMode = EntryMode == EEntryMode.Hl;
			m_bk.LongAllowed = Side != ESide.ShortOnly; m_bk.ShortAllowed = Side != ESide.LongOnly;
			m_bk.ValidSessions = ValidSessions; m_bk.HlBars = HlBars; m_bk.FollowThroughFrac = FollowThroughFrac;
		}

		private _Ps13Bar readBar(DateTime day, TimeSpan closeEt, bool rth, bool flat)
		{
			var b = new _Ps13Bar();
			b.Day = day; b.CloseEt = closeEt; b.High = Bars.High[0]; b.Low = Bars.Low[0]; b.Close = Bars.Close[0];
			b.Rth = rth; b.EntryOpen = entryOpen(); b.Blackout = EventBlackout; b.News = newsWindow();
			b.RollWindow = IsRollWindow(day) || rollOn(1);
			b.Flat = flat;
			// 5-minute bars from closed Data1 RTH value bars by ET clock buckets (spec 49 section 4 step 7); the previous bar is per session
			b.FiveDone = false;
			if (rth)
			{
				if (day != m_fiveDay) { m_fiveDay = day; m_prevFiveHigh = m_prevFiveLow = double.NaN; m_fAny = false; }
				m_fHigh = m_fAny ? Math.Max(m_fHigh, b.High) : b.High;
				m_fLow = m_fAny ? Math.Min(m_fLow, b.Low) : b.Low;
				m_fAny = true;
				if (((int)closeEt.TotalMinutes) % 5 == 0)
				{
					b.FiveDone = true; b.FiveHigh = m_fHigh; b.FiveLow = m_fLow; b.FiveClose = b.Close;
					b.PrevFiveHigh = m_prevFiveHigh; b.PrevFiveLow = m_prevFiveLow;
					m_prevFiveHigh = m_fHigh; m_prevFiveLow = m_fLow;
					m_fAny = false;
				}
			}
			else m_fAny = false;
			return b;
		}

		/// <summary>Spec 49 section 4 steps 2-4 on a new closed 15-minute Data2 bar: box, ATR15m, rotation, breakout; a qualifying breakout replaces a live level; level,
		/// ATR200d, stops and target; the arm.</summary>
		private void step15(_Ps13Bar b)
		{
			DateTime tb; double ob, hb, lb, cb, vb;
			HtfClosedBar(Ds15, 0, out tb, out ob, out hb, out lb, out cb, out vb);
			if (tb == m_last15 || tb == DateTime.MinValue) return;
			m_last15 = tb;
			int n = RotationBars, a = _Ps13Rules.Atr15Length;
			if (BarsOfData(Ds15).CurrentBar <= Math.Max(n, a) + 2) { logSkip("warmup", "fewer than " + (Math.Max(n, a) + 3) + " closed 15-minute bars for the box and ATR15m"); return; }
			double[] ah = new double[a], al = new double[a], apc = new double[a];
			for (int k = 1; k <= a; k++)
			{
				DateTime tk; double ok, hk, lk, ck, vk, pk;
				HtfClosedBar(Ds15, k + 1, out tk, out ok, out hk, out lk, out pk, out vk);
				HtfClosedBar(Ds15, k, out tk, out ok, out hk, out lk, out ck, out vk);
				ah[k - 1] = hk; al[k - 1] = lk; apc[k - 1] = pk;
			}
			double atr15 = _Ps13Rules.MeanTrueRange(ah, al, apc);   // the 14 closed bars BEFORE the breakout bar
			double[] bh = new double[n], bl = new double[n];
			DateTime boxStart = DateTime.MinValue, boxEnd = DateTime.MinValue;
			for (int k = 1; k <= n + 1; k++)
			{
				DateTime tk; double ok, hk, lk, ck, vk;
				HtfClosedBar(Ds15, k, out tk, out ok, out hk, out lk, out ck, out vk);
				if (k == 1) boxEnd = tk;
				if (k <= n) { bh[k - 1] = hk; bl[k - 1] = lk; } else boxStart = tk;   // exclusive start: the bar before the box
			}
			double boxH, boxL;
			_Ps13Rules.Box(bh, bl, out boxH, out boxL);
			bool rotation = _Ps13Rules.Rotation(boxH, boxL, atr15, BoxAtrFrac);
			int side = rotation ? _Ps13Rules.BreakoutSide(cb, hb, lb, boxH, boxL, atr15, BreakoutAtrFrac) : 0;
			DateTime et15 = ToEastern(tb);
			if (traceOn(ETraceLevel.Verbose))
				trace(ETraceLevel.Verbose, ID + " DIAG15 time(" + _Ps13Rules.Clock(et15.TimeOfDay) + ") boxRatio(" + (atr15 > 0 ? _Ps13Rules.Num((boxH - boxL) / atr15) : "NaN") + ") brkRatio("
					+ (atr15 > 0 ? _Ps13Rules.Num((hb - lb) / atr15) : "NaN") + ") rotation(" + (rotation ? 1 : 0) + ") breakout(" + side + ") live(" + (m_bk.Live ? 1 : 0) + ")");
			if (!(atr15 > 0)) { logSkip("warmup", "ATR15m not available"); return; }
			if (side == 0) return;

			// a qualifying breakout replaces a live level, same or opposite side (spec 49 section 4 step 3, section 14 item 7)
			m_bk.Replace();
			flushEvents(b);
			string at = "breakout " + _Ps13Rules.Clock(et15.TimeOfDay) + " ET side(" + side + ")";
			VpExtra e = null;
			try { e = RangeProfileAfter(1, boxStart, boxEnd); } catch (Exception) { e = null; }
			RangeStats st = null;
			if (e != null) { try { st = RangeStatsOf(e); } catch (Exception) { st = null; } }
			if (e == null || !(e.poc > 0) || st == null || !(st.coverage >= _Ps13Rules.CoverageMin))
			{
				logSkip("no-profile", at + ": rotation profile missing, coverage(" + (st == null ? "NaN" : _Ps13Rules.Num(st.coverage)) + ") < 0.95 or no POC");
				return;
			}
			double level = e.poc;
			if (LevelMode == ELevelMode.HvnNearEdge)
			{
				double[] hl = new double[e.hvns.Count], hh = new double[e.hvns.Count];
				for (int i = 0; i < e.hvns.Count; i++) { hl[i] = e.hvns[i].low; hh[i] = e.hvns[i].high; }
				level = _Ps13Rules.HvnNearEdge(side, e.poc, hl, hh);
			}
			level = roundPx(EPriceRole.LimitEntry, side > 0, level);   // GX spec rev 1.4 §4.14.4 step 1: the level limit, the harder way
			double atr200 = double.NaN;
			try { atr200 = DailyContext != null ? DailyContext.Atr20d : double.NaN; } catch (Exception) { atr200 = double.NaN; }   // Atr20d = the Wilder ATR of atrLength (200)
			if (double.IsNaN(atr200) || !(atr200 > 0)) { logSkip("warmup", at + ": ATR200d (M-DAILY, Data3) not warm"); return; }
			ensureFloor();
			double tick = orderTick();
			bool lng = side > 0;   // GX spec rev 1.4 §4.14.4 steps 2, 3 and 5: the structural and the widened stop and the target away from the level
			double structural = roundPx(EPriceRole.Stop, lng, _Ps13Rules.StructuralStop(side, level, side > 0 ? StopAtrFracLong : StopAtrFracShort, atr200));
			double widened = roundPx(EPriceRole.Stop, lng, _Ps13Rules.Widen(side, level, structural, m_floorTicks * tick));
			double target = roundPx(EPriceRole.Target, lng, _Ps13Rules.Target(side, level, structural, TargetR));
			// StopOk on the structural and the widened stop against the planned entry (the level) inside Arm, before any proposeSize (AV-07 / VW-04 bug class)
			bool armed = m_bk.Arm(b, side, level, boxH, boxL, structural, widened, target, sizeFor);
			if (armed && journalOn())
				trace(ETraceLevel.Journal, ID + " BOX time(" + _Ps13Rules.Clock(et15.TimeOfDay) + ") boxH(" + _Ps13Rules.Num(boxH) + ") boxL(" + _Ps13Rules.Num(boxL) + ") atr15(" + _Ps13Rules.Num(atr15)
					+ ") side(" + side + ") poc(" + _Ps13Rules.Num(e.poc) + ") level(" + _Ps13Rules.Num(level) + ") atr200d(" + _Ps13Rules.Num(atr200) + ") stop(" + _Ps13Rules.Num(structural)
					+ ") widenedStop(" + _Ps13Rules.Num(widened) + ") target(" + _Ps13Rules.Num(target) + ") rthBreakout(" + (IsRthValueBarEt(et15) ? 1 : 0) + ")");
		}

		private int sizeFor(int side, double entry) { return proposeSize(side, entry, m_bk.Structural, m_bk.Widened); }

		/// <summary>Writes the setup's skip lines and runs its cancels: every cancel drops the GX arm while flat (exitDisarm) and clears m_restQty.</summary>
		private void flushEvents(_Ps13Bar b)
		{
			string at = " at " + _Ps13Rules.Clock(b.CloseEt) + " ET";
			foreach (string e in m_bk.Events)
			{
				int k = e.IndexOf('|');
				logSkip(e.Substring(0, k), e.Substring(k + 1) + at);
			}
			m_bk.Events.Clear();
			if ((m_bk.Act & _Ps13Act.Disarm) != 0)
			{
				m_bk.Act &= ~_Ps13Act.Disarm;
				cancelEntry();
			}
			if ((m_bk.Act & _Ps13Act.HlTouch) != 0 && journalOn())
				trace(ETraceLevel.Journal, ID + " HLTOUCH side(" + m_bk.Side + ") level(" + _Ps13Rules.Num(m_bk.Level) + ") at " + _Ps13Rules.Clock(b.CloseEt) + " ET: waiting up to " + HlBars + " RTH 5-minute bars for the HL");
			m_bk.Act &= ~_Ps13Act.HlTouch;
		}

		/// <summary>The one cancel helper (spec 49 section 5 cancel paths): exitDisarm() when GX is armed while flat; m_restQty cleared.</summary>
		private void cancelEntry()
		{
			if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
			m_restQty = 0;
		}

		/// <summary>(4) The entry Send for the live level's working order: exitPlan on the first send and again only when q != m_restQty || !GxArmed.</summary>
		private void sendEntry()
		{
			bool limit = (m_bk.Act & _Ps13Act.SendLimit) != 0, stop = (m_bk.Act & _Ps13Act.SendStop) != 0, plan = (m_bk.Act & _Ps13Act.Plan) != 0;
			m_bk.Act = _Ps13Act.None;
			if (!m_bk.Live || !m_bk.Working || (!limit && !stop) || StrategyInfo.MarketPosition != 0) return;
			int side = m_bk.Side;
			double entry = m_bk.Entry;
			string name = side > 0 ? "PS13LE" : "PS13SE";
			m_q = m_bk.Q;
			if (plan || m_q != m_restQty || !GxArmed)
			{
				configureGx(entry, m_bk.Target);
				double gxStop = exitPlan(side > 0, entry, m_bk.Structural, m_q, market_(m_bk.Structural), name);
				if (double.IsNaN(gxStop))
				{
					logSkip("stop-beyond-entry", m_bk.Px() + " GX exitPlan rejected the plan: level spent");
					m_bk.Working = false; m_bk.Clear(); m_bk.Act = _Ps13Act.None;
					cancelEntry();
					return;
				}
				m_restQty = m_q;
			}
			if (limit)
			{
				double level = m_bk.Level;
				if (side > 0) (entryOpen() ? m_leLmt : null)?.Send(level, m_q);
				else (entryOpen() ? m_seLmt : null)?.Send(level, m_q);
			}
			else
			{
				double stopPx = m_bk.StopPx;
				if (side > 0) (entryOpen() ? m_leStp : null)?.Send(stopPx, m_q);
				else (entryOpen() ? m_seStp : null)?.Send(stopPx, m_q);
			}
			if (plan && journalOn())
			{
				journalArm(name, entry, m_bk.Widened, m_bk.Target, null);
				trace(ETraceLevel.Journal, ID + " ARM " + name + (stop ? " stop" : " limit") + " side(" + side + ") entry(" + _Ps13Rules.Num(entry) + ") stop(" + _Ps13Rules.Num(m_bk.Structural) + ") widenedStop("
					+ _Ps13Rules.Num(m_bk.Widened) + ") target(" + _Ps13Rules.Num(m_bk.Target) + ") qty(" + m_q + ")");
			}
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
			mkt.Tick = orderTick(); mkt.FloorTicks = m_floorTicks;
			try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			mkt.EntryStop = structural;
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);
			return mkt;
		}

		private void onFill(int pos)
		{
			m_inTrade = true;
			m_side = pos > 0 ? +1 : -1;
			m_bk.Filled();   // the level is spent by the fill
			m_restQty = 0;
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
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Ps13Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ")");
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

		private void logCfg()
		{
			m_cfgLogged = true;
			ensureFloor();
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ") RotationBars(" + RotationBars + ") BoxAtrFrac(" + _Ps13Rules.Num(BoxAtrFrac)
				+ ") BreakoutAtrFrac(" + _Ps13Rules.Num(BreakoutAtrFrac) + ") FollowThroughFrac(" + _Ps13Rules.Num(FollowThroughFrac) + ") ValidSessions(" + ValidSessions + ") StopAtrFrac("
				+ _Ps13Rules.Num(StopAtrFracLong) + "/" + _Ps13Rules.Num(StopAtrFracShort) + ") TargetR(" + _Ps13Rules.Num(TargetR) + ") EntryMode(" + EntryMode + ") HlBars(" + HlBars + ") LevelMode(" + LevelMode
				+ ") Side(" + Side + ") daily(Data" + DailyConfig.dataStream + " atr" + DailyConfig.atrLength + ") newsExitMin(" + (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off")
				+ ") cutOffMin(" + NoEntryMinutesBeforeFlat + ") sizing(" + SizingMode + " risk " + _Ps13Rules.Num(RiskPct) + ") family(" + PortfolioFamily + ")");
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
