// ## 1. Identity
// Catalogue ID: PS-14 (with merged DV-05)
// ID mapping: PS-14 -> _PS_14_RejectionLedgeRevisit.Strategy.CS (class _PS_14_RejectionLedgeRevisit).
// Name: PS-14 rejection-ledge revisit fade (high-volume rejection ledge at a session extreme, faded on the first slow revisit that rejects)
// Header version: 2
// Rules version: specs/strategies/50-ps-14-rejection-ledge-revisit-fade.md Rev 1.2 (locked 2026-12-29). Full-spec rebuild in place of the 2026-11-15 sandbox port.
// Study class: _PS_14_RejectionLedgeRevisit
// File: sandbox/_PS_14_RejectionLedgeRevisit.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/50-ps-14-rejection-ledge-revisit-fade.md Rev 1.2 (catalogue PS-14 with merged DV-05, sections 2.1-2.3; programme overview rev 1.72).
// Taken from the source: the completed RTH 5-minute ledge bar at the session extreme with same-clock-slot volume z >= LedgeZ (2) against the last 20 full RTH
// sessions and its close in the opposite CloseFrac (0.3) of its range; the departure of >= DepartureAtr (1.0) x ATR5 within DepartureBars (3) bars (ATR5 RTH-only,
// frozen at the candidate bar); the revisit from RevisitBars (12) bars after the ledge bar at level -/+ delta (LevelTolTicks); the run-through spend (a 5-minute
// close beyond level +/- delta on any bar after the confirmation, bars 4-11 included); the speed filter on the 3 bars before the revisit bar (< SlowRangeFrac (1.2)
// x ATR5 at the revisit bar); the rejection close; the market entry at the next bar; the stop level +/- max(1 tick, cost floor); the developing Own RTH POC target,
// else 1 R; flat by 15:55 ET.
// Research assumption: none beyond the locked spec. The port (z against the prior 20 five-minute blocks, 1-minute rejection, % 5 marks, IsRth(), Gate / ExitMode /
// hostGate / entryCutoff / sandboxBook, a 1 R target, the unread Data2 guard) is replaced by this rebuild; the file and class name are kept (spec 50 section 14
// item 13). The merged DV-05 4-point checklist is not built (locked section 14 item 12).
//
// ## 3. Hypothesis
// Mechanism: a high-volume spike at a session extreme that reverses fast shows a large responsive participant; on a slow revisit the same participant may still be
// there (catalogue PS-14, a hypothesis). Fails when the revisit is a breakout run (run-throughs are logged for the kill test).
// Link: specs/strategies/50-ps-14-rejection-ledge-revisit-fade.md section 1. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: a completed RTH 5-minute bar (built from closed Data1 bars by ET clock buckets) whose high >= the session high so far (itself included), whose same-slot
// volume z >= LedgeZ, whose range > 0 and whose close <= low + CloseFrac x range is a high-ledge candidate (short side; long: low <= the session low, close >= high -
// CloseFrac x range), unless it is inside a tier-1 blackout. Within the next DepartureBars bars the lowest low must reach level - DepartureAtr x ATR5 (confirmed);
// a trade above the level drops it (ledge-broken), no departure in time drops it (no-departure). From RevisitBars bars after the ledge bar, a bar whose high >=
// level - delta is a revisit; when the 3 bars before it average a range < SlowRangeFrac x ATR5 and it closes below level - delta in the lower half of its range it is
// a rejection: sell market PS14SE at the next bar. A close above level + delta on any bar after the confirmation spends the ledge (run-through).
// Management: GX only. No break-even, no trail, no adds.
// Exit: GX stop PS14SS / PS14LS (level +/- max(1 tick, floor)), target PS14ST / PS14LT (developing Own RTH POC, else 1 R), market exits PS14SX / PS14LX (flat by
// 15:55 ET, news exit when NewsExitMinutes > 0). The host sends no exit order of its own; exitPlan is called in the same CalcBar as the entry Send.
//
// ## 5. Timing
// Signal evaluated: closed bars only. CalcBar returns unless Bars.Status is EBarState.Close. RTH 5-minute bars are evaluated once, on the Data1 bar that ends the bucket.
// Order sent: market PS14SE / PS14LE on the Data1 bar that completes the rejection 5-minute bar.
// Can fill: the next Data1 bar (market next bar). IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: one attempt per ledge and one entry per trading day. A ledge is spent by the entry, a stop-beyond-entry / no-target / side-off / size-0 skip
// (size-0 on purpose, spec 50 section 14 item 9), a run-through, attempt-used or the session end. Kept: event-blackout, news, entry-cutoff, roll-window, position-open.
// Same session after a stop: no (one entry per trading day).
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; NQ and GC as replication with their own RTH clocks from the M-INSTR row (catalogue PS-14). Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, AdvDataStream).
// Data1: @ES 1-minute, dxFeed continuous unadjusted, 24h Globex template. The RTH 5-minute bars (OHLC + volume) and the RTH-only ATR5 are built from closed Data1 bars.
// Every futures series must use Build Volume On = Trade Volume (a futures chart on Tick Count logs an Error and throws in _VolumeProfileBase.StartCalc).
// Tests use data through 2024-12-31 only.
// Data2: @ES 1-day, read by the ThreeCap sizer through AdvDataStream (the research chart sets AdvDataStream = 2). Not read by the signal.
// Further series: Not applicable
// Warmup: 10 full RTH sessions of slot volumes before a slot z exists; 14 completed RTH 5-minute true ranges for ATR5 (NaN until then: warmup).
//
// ## 9. Entry and filters
// All of these must be true: a confirmed live ledge, a revisit bar at least RevisitBars after the ledge bar, the speed filter (SpeedFilter = On), the rejection close,
// the day's entry unused, no open position, the ET close at or after 09:45, not a roll-window day (IsRollWindow(day) || rollOn(1)), no EventBlackout, not inside
// the NewsExitMinutes window, the entry cut-off open, the Side input allows the side, the structural and the widened stop each at least 1 tick beyond the planned
// entry (checked before proposeSize), the target at least 1 tick beyond the entry and a sizer q of at least 1.
// Skip when: warmup, ledge-broken, no-departure, not-slow, run-through, candidate-ignored, stop-beyond-entry, no-target, size-0, side-off, roll-window,
// event-blackout, news, entry-cutoff, position-open, attempt-used, before-0945, unfilled, plan-rejected (rate-limited Info lines through logSkip, each naming the
// condition; skip lines at the signal carry risk$/ct).
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it
// (catalogue 2.1, early closes included). A ledge formed after about 14:30 ET cannot reach a revisit before the cut-off (spec 50 section 1); such ledges are counted
// (late) in the DIAGDAY line.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, entry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview section 7.8.1), or FixedContracts in the
// mechanics mode.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a
// rate-limited size-0 line, never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: PS14LE / PS14SE (market next bar, Contracts.UserSpecified with q in Send), sent through (entryOpen() ? m_le : null)?.Send( / (entryOpen() ? m_se : null)?.Send(.
// Exit orders: GX only (prefix PS14): PS14LS / PS14SS stop, PS14LT / PS14ST target, PS14LX / PS14SX market exits, PS14LF / PS14SF protective stops. The host creates no exit orders.
// Fill assumption: market next bar. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens the stop from the level. Not yet verified on this file.
//
// ## 12. Trade management
// While open: GxMinutesToNews = minutesToNews() and exitBar on every closed Data1 bar. Slot volumes, the session extremes and ATR5 keep building while in a position.
// No break-even, no trail, no partial, no adds.
//
// ## 13. Exits
// Hard stop: level + max(1 tick, m_floorTicks ticks) (long: level - max(1 tick, m_floorTicks ticks)), frozen at the signal; structural stop level +/- 1 tick; GX EntryProvided.
// Target: GX SingleTarget, FinalTargetUnit Points, FinalTargetValue = |entry - target|; target = the developing Own RTH POC (RthProfile().poc) at the rejection bar when it
// is at least 1 tick beyond the entry on the profit side, else entry -/+ 1 R (R = |widened stop - entry|); TargetMode = OneR always uses 1 R.
// Time exit: flat by 15:55 ET (GxConfig.SessionExit = FlatBy, FlatByHHMM = -1 = RTH close - 5 min, early-close aware; TimeStopBars / TimeStopMinutes / MaxHoldDays 0). No overnight hold.
// Invalidation: before the entry, a run-through, the session end and rollResetOn(1) clear the ledge.
//
// ## 14. Regimes
// Suitable: rotational sessions where a high-volume rejection at an extreme is revisited slowly.
// Unsuitable: breakout runs through the level (run-through), roll-window days, tier-1 news spikes (a ledge bar in a blackout is not recorded), half days (not in the slot pools).
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "PS").
// Engines enabled: F-DEV (RthProfile, DevelopingSource Own, OwnProfileWindow Rth), F-SESS (sessionClock, tradingDayKey, IsRthValueBarEt, RthValueEndEt, todHalfDay, roll helpers), M-EVENT (T1 -2/+10), M-INSTR (cost floor, margin rows), embedded GX.
// Not used for signals: PRICEACTION, M-AVWAP, _TodNormaliser, M-DAILY.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10 (no flatten). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for the next bar; a 5-minute bar is read only once its last Data1 bar closed.
// Repaint: Not applicable (closed bars only).
// Survivorship: Not applicable
// Rolls: no entry on a roll-window day (IsRollWindow(day) || rollOn(1)); rollResetOn(1) clears the ledge; the slot pools and the ATR5 history are kept across rolls.
// Data quality: the slot pools, the 5-minute bars and the setup state live in member variables, never deep Bars[k] reads.
// Other: the current session never enters its own slot pool; half days are not committed. The first RTH 5-minute true range uses the 09:25 ET Globex bar's close (high - low when missing).
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core is fixed; the registered sweep is LedgeZ {2, 3} x SpeedFilter {On, Off} (4 cells).
//
// Input: Side
// Purpose: direction filter (spec 50 section 4 step 8; locked section 14 item 11).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: a rejection on a blocked side is skipped side-off and spends the ledge.
// Interactions: the one entry per trading day is shared by both sides.
// Fixed or research-tuned: fixed
//
// Input: SpeedFilter
// Purpose: the slow-approach requirement (spec 50 section 4 step 5; locked section 14 item 6).
// Default: On
// Units: enum ESpeedFilter { On, Off }
// Range: On, Off
// Effect: On: the 3 completed RTH 5-minute bars before the revisit bar must average a range < SlowRangeFrac x ATR5, else not-slow (ledge kept). Off: no speed test.
// Interactions: SlowRangeFrac.
// Fixed or research-tuned: research-tuned (catalogue sweep On / Off)
//
// Input: TargetMode
// Purpose: the target source (spec 50 section 5; locked section 14 item 8).
// Default: PocElseR
// Units: enum EPs14Target { PocElseR, OneR }
// Range: PocElseR, OneR
// Effect: PocElseR: the developing Own RTH POC when at least 1 tick beyond the entry on the profit side, else 1 R; OneR: always 1 R.
// Interactions: the cost floor widens R.
// Fixed or research-tuned: fixed
//
// Input: LedgeZ
// Purpose: the minimum same-slot volume z of a ledge bar (spec 50 section 4 step 2; locked section 14 item 2).
// Default: 2.0
// Units: same-slot volume z-score (population sigma)
// Range: 0 to 10 (otherwise invalid: an Error line and ArgumentException)
// Effect: z >= LedgeZ qualifies (equality qualifies).
// Interactions: the slot pools (20 sessions, at least 10).
// Fixed or research-tuned: research-tuned (catalogue sweep {2, 3})
//
// Input: CloseFrac
// Purpose: the opposite-close requirement of the ledge bar (spec 50 section 4 step 2).
// Default: 0.3
// Units: fraction of the ledge bar's range (0 to 1; not a percentage)
// Range: greater than 0 and at most 0.5 (otherwise invalid: an Error line and ArgumentException)
// Effect: a high ledge needs close <= low + CloseFrac x range (long: close >= high - CloseFrac x range); equality qualifies.
// Interactions: LedgeZ.
// Fixed or research-tuned: fixed
//
// Input: DepartureBars
// Purpose: the departure window (spec 50 section 4 step 3; locked section 14 item 3).
// Default: 3
// Units: completed RTH 5-minute bars after the ledge bar
// Range: 1 to 10 (otherwise invalid: an Error line and ArgumentException)
// Effect: the departure must be reached within this many bars (no-departure); a trade beyond the level in the window drops the candidate (ledge-broken).
// Interactions: DepartureAtr.
// Fixed or research-tuned: fixed
//
// Input: DepartureAtr
// Purpose: the minimum departure (spec 50 section 4 step 3; locked section 14 item 3).
// Default: 1.0
// Units: multiple of ATR5 (RTH-only, frozen at the candidate bar)
// Range: greater than 0 and at most 5 (otherwise invalid: an Error line and ArgumentException)
// Effect: the lowest low of the window <= level - DepartureAtr x ATR5 confirms a high ledge (long: highest high >= level + DepartureAtr x ATR5); equality qualifies.
// Interactions: DepartureBars.
// Fixed or research-tuned: fixed
//
// Input: RevisitBars
// Purpose: the minimum bars before a revisit (spec 50 section 4 step 4; locked section 14 item 5).
// Default: 12
// Units: completed RTH 5-minute bars after the ledge bar
// Range: 4 to 60 (otherwise invalid: an Error line and ArgumentException)
// Effect: a revisit bar counts from the bar RevisitBars after the ledge bar (bar 11 not eligible, bar 12 eligible); run-throughs count from the confirmation.
// Interactions: the entry cut-off (a ledge after about 14:30 ET cannot reach a revisit in time).
// Fixed or research-tuned: fixed
//
// Input: SlowRangeFrac
// Purpose: the slow-approach threshold (spec 50 section 4 step 5; locked section 14 item 6, Ettienne 2026-12-29).
// Default: 1.2
// Units: multiple of ATR5 (RTH-only, at the revisit bar; not a percentage)
// Range: greater than 0 and at most 3 (otherwise invalid: an Error line and ArgumentException)
// Effect: the average range of the 3 bars before the revisit bar must be < SlowRangeFrac x ATR5 (equality fails), else not-slow.
// Interactions: SpeedFilter (Off ignores it).
// Fixed or research-tuned: fixed
//
// Input: LevelTolTicks
// Purpose: delta around the level (spec 50 section 4 steps 4 and 6; locked section 14 item 5).
// Default: 2
// Units: ticks
// Range: 0 to 20 (otherwise invalid: an Error line and ArgumentException)
// Effect: revisit: high >= level - delta (long: low <= level + delta); rejection: close < level - delta (long: close > level + delta); run-through: close > level + delta (long: close < level - delta).
// Interactions: RevisitBars.
// Fixed or research-tuned: fixed
//
// Input: NewsExitMinutes
// Purpose: pre-release exit and entry window before a tier-1 event (spec 50 section 7).
// Default: 0 (off)
// Units: minutes
// Range: 0 to 120 (otherwise invalid: an Error line and ArgumentException)
// Effect: when above 0, GX exits before a tier-1 release (GxMinutesToNews = minutesToNews() before every exitBar) and 0 < MinutesTo(T1) < NewsExitMinutes + Data1 bar minutes blocks an entry (news, ledge kept).
// Interactions: EventBlackout -2/+10 (always on) blocks entries separately (event-blackout).
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: no new entry in the last N minutes before the date-aware flat-by cutoff (catalogue 2.1: no new entries after 15:30; flat by 15:55).
// Default: 25 minutes (owner 2026-11-22 22:50 CT).
// Units: minutes
// Range: 0 or more (a negative value is invalid: an Error line and ArgumentException). 0 disables the window (the flat-by cutoff itself still blocks).
// Effect: an entry order is not sent when its fill bar (the next bar) would end at or after the cutoff minus N minutes (entry-cutoff, ledge kept).
// Interactions: the flat-by cutoff (GX FlatBy, early-close aware).
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview section 7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset.
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1; AdvDataStream 0 or a Data index.
// Effect: sets the entry size through proposeSize(side, entry, structuralStop, widenedStop). ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT); q < 1 skips (size-0, ledge spent), never a forced 1.
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-12-29. No result for this file has been read.
// catalogue-default: judge this file by its catalogue kill (K-FL, K-RT: run-through rate at real ledges vs fake levels mirrored at the same distance from the session extreme; a higher run-through rate at real levels reverses the idea into a continuation as a new, budgeted config), catalogue section 2.3. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/Ps14Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified.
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
// Uncertainty: no run yet; the holdout is still sealed.
// No automatic retune. No autonomous live trading. A later parameter change is a new set, written offline.
//
// ## 21. Log diagnostics
// journalArm name: PS14LE / PS14SE.
// logSignal tag: PS-14
// Skip / flatten lines: PS-14 CFG / LEDGE / CONFIRM / SIGNAL / EXIT (Info / Journal), DIAGDAY (Journal, once per trading day: candidates, confirmed, broken, no-departure,
// revisits, not-slow, rejections, run-throughs, ignored, late ledges after 14:30 ET, entries), DIAG5 (Verbose, per RTH 5-minute bar while a ledge is live: ATR5 ratios
// and flags, no prices), and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the skip lines). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together, also rename the internal _Ps14Rules, _Ps14Setup, _Ps14Event and _Ps14Signal.
// The pure rules (_Ps14Rules) and the setup state machine (_Ps14Setup) compile off-MC under PS14_OFFMC for tests/Ps14Tests; the strategy class is behind #if !PS14_OFFMC.
// No sandbox file derives from this class.
// IOG is disabled.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>PS-14 rules that do not touch MultiCharts (spec 50 sections 3, 4, 5, 5a, 8). tests/Ps14Tests compiles this file with PS14_OFFMC.</summary>
	internal static class _Ps14Rules
	{
		public const int PoolSessions = 20;     // slot pool length (constant, spec 50 section 8.1)
		public const int PoolMinSessions = 10;  // fewer pool values -> warmup
		public const int AtrLength = 14;        // ATR5 length (constant)
		public const int SpeedBars = 3;         // the speed filter averages the 3 completed 5-minute bars before the revisit bar
		public static readonly TimeSpan FiveMinutes = TimeSpan.FromMinutes(5);
		public static readonly TimeSpan EntryFrom = new TimeSpan(9, 45, 0);     // Prog 7.6a
		public static readonly TimeSpan LateLedgeFrom = new TimeSpan(14, 30, 0); // spec 50 section 1 entry-window clash (counted, not blocked)
		private const double Eps = 1e-9;

		/// <summary>Section 3: the ET close minute of the clock 5-minute bucket that holds a Data1 bar with ET close minute m (bars ending :x1-:x5 -> :x5).</summary>
		public static int BucketEndMinute(int minuteOfDay)
		{
			int r = minuteOfDay % 5;
			return r == 0 ? minuteOfDay : minuteOfDay + (5 - r);
		}

		/// <summary>Section 3: the slot key of a 5-minute bar, its ET close time as HHmm (as _Av07Rules.SlotKey).</summary>
		public static int SlotKey(int endMinute) { int m = ((endMinute % 1440) + 1440) % 1440; return (m / 60) * 100 + m % 60; }

		/// <summary>Section 2: a built 5-minute bar counts as an RTH bar only when its ET start is at or after 09:30 and its ET close is at or before the RTH value end.</summary>
		public static bool RthFiveBar(int endMinute, int rthStartMinute, int valueEndMinute) { return endMinute - 5 >= rthStartMinute && endMinute <= valueEndMinute; }

		/// <summary>Section 3: z = (v - mean) / population sigma; NaN when fewer than PoolMinSessions values (warmup); sigma = 0 gives z = 0.</summary>
		public static double Z(double v, IList<double> pool)
		{
			if (pool == null || pool.Count < PoolMinSessions) return double.NaN;
			double mean = 0;
			for (int i = 0; i < pool.Count; i++) mean += pool[i];
			mean /= pool.Count;
			double ss = 0;
			for (int i = 0; i < pool.Count; i++) ss += (pool[i] - mean) * (pool[i] - mean);
			double sd = Math.Sqrt(ss / pool.Count);
			if (!(sd > 0)) return 0;
			return (v - mean) / sd;
		}

		/// <summary>Section 4 step 2: z >= LedgeZ (equality qualifies); NaN never qualifies.</summary>
		public static bool ZOk(double z, double ledgeZ) { return !double.IsNaN(z) && z >= ledgeZ - Eps; }

		private static double Tol(double x) { return Eps * Math.Max(1.0, Math.Abs(x)); }

		/// <summary>Section 4 step 2 / 5a: the ledge-bar shape. Short (high ledge): high >= the session high so far (sessionHighBefore = -inf on the first bar), range > 0
		/// and close <= low + closeFrac x range. Long (low ledge): low <= the session low so far, close >= high - closeFrac x range. Equality qualifies.</summary>
		public static bool LedgeShape(int side, double high, double low, double close, double sessionHighBefore, double sessionLowBefore, double closeFrac)
		{
			double range = high - low;
			if (!(range > 0)) return false;
			if (side < 0) { double lim = low + closeFrac * range; return high >= sessionHighBefore && close <= lim + Tol(lim); }
			if (side > 0) { double lim = high - closeFrac * range; return low <= sessionLowBefore && close >= lim - Tol(lim); }
			return false;
		}

		/// <summary>The close position of a bar as a fraction of its range measured from the low (0 = at the low, 1 = at the high); NaN for a zero range.</summary>
		public static double ClosePos(double high, double low, double close) { double r = high - low; return r > 0 ? (close - low) / r : double.NaN; }

		/// <summary>Section 3: the true range; high - low when the previous close is unknown (NaN).</summary>
		public static double TrueRange(double high, double low, double previousClose)
		{
			if (double.IsNaN(previousClose)) return high - low;
			return Math.Max(high, previousClose) - Math.Min(low, previousClose);
		}

		/// <summary>Section 3: the previous close for an RTH 5-minute bar's true range. The first RTH bar of a session uses the immediately preceding 5-minute bar
		/// (the 09:25 ET Globex bar closing at the RTH bar's start) when it exists, else NaN (high - low); every other RTH bar uses the previous RTH bar's close.</summary>
		public static double PrevCloseForTr(bool firstRthBarOfSession, double prevRthClose, DateTime barStart, DateTime prevAnyEnd, double prevAnyClose)
		{
			if (!firstRthBarOfSession) return prevRthClose;
			return prevAnyEnd == barStart ? prevAnyClose : double.NaN;
		}

		/// <summary>Section 3: ATR5 = the simple mean of the last n RTH true ranges (index 0 = newest), NaN with fewer than n.</summary>
		public static double MeanTrueRange(IList<double> trNewestFirst, int n)
		{
			if (n < 1 || trNewestFirst == null || trNewestFirst.Count < n) return double.NaN;
			double s = 0;
			for (int k = 0; k < n; k++) s += trNewestFirst[k];
			return s / n;
		}

		/// <summary>Section 4 step 3: a departure-window bar trades beyond the level (short: high strictly above; long: low strictly below) and drops the candidate.</summary>
		public static bool Broken(int side, double high, double low, double level) { return side < 0 ? high > level : side > 0 && low < level; }

		/// <summary>Section 4 step 3: the departure. Short: lowest low <= level - depAtr x atr; long: highest high >= level + depAtr x atr. Equality qualifies; NaN ATR never.</summary>
		public static bool Departed(int side, double extreme, double level, double depAtr, double atr)
		{
			if (double.IsNaN(atr) || double.IsNaN(extreme)) return false;
			if (side < 0) { double lim = level - depAtr * atr; return extreme <= lim + Tol(lim); }
			if (side > 0) { double lim = level + depAtr * atr; return extreme >= lim - Tol(lim); }
			return false;
		}

		/// <summary>Section 4 step 4: a revisit is eligible from the bar revisitBars after the ledge bar (barsSinceLedge >= revisitBars).</summary>
		public static bool RevisitEligible(int barsSinceLedge, int revisitBars) { return barsSinceLedge >= revisitBars; }

		/// <summary>Section 4 step 4: the revisit bar reaches the level band. Short: high >= level - delta; long: low <= level + delta.</summary>
		public static bool Revisit(int side, double high, double low, double level, double delta) { return side < 0 ? high >= level - delta : side > 0 && low <= level + delta; }

		/// <summary>Section 4 step 4: a run-through. Short: close strictly above level + delta; long: close strictly below level - delta.</summary>
		public static bool RunThrough(int side, double close, double level, double delta) { return side < 0 ? close > level + delta : side > 0 && close < level - delta; }

		/// <summary>Section 4 step 5: the average range of the bars before the revisit bar (rangesNewestFirst excludes the revisit bar); NaN with fewer than n.</summary>
		public static double AverageRange(IList<double> rangesNewestFirst, int n)
		{
			if (rangesNewestFirst == null || rangesNewestFirst.Count < n || n < 1) return double.NaN;
			double s = 0;
			for (int k = 0; k < n; k++) s += rangesNewestFirst[k];
			return s / n;
		}

		/// <summary>Section 4 step 5: slow approach, avgRange strictly below slowFrac x ATR5 (equality fails); NaN never passes.</summary>
		public static bool Slow(double avgRange, double slowFrac, double atr)
		{
			if (double.IsNaN(avgRange) || double.IsNaN(atr)) return false;
			double lim = slowFrac * atr;
			return avgRange < lim - Tol(lim);
		}

		/// <summary>Section 4 step 6 / 5a: the rejection close. Short: close strictly below level - delta and close <= low + 0.5 x range; long: close strictly above
		/// level + delta and close >= high - 0.5 x range.</summary>
		public static bool Rejection(int side, double high, double low, double close, double level, double delta)
		{
			double mid = low + 0.5 * (high - low);
			if (side < 0) return close < level - delta && close <= mid + Tol(mid);
			if (side > 0) return close > level + delta && close >= mid - Tol(mid);
			return false;
		}

		/// <summary>Section 5: the structural stop, level + 1 tick (long: level - 1 tick).</summary>
		public static double StructuralStop(int side, double level, double tick) { return side > 0 ? level - tick : level + tick; }

		/// <summary>Section 5: the widened stop, level + max(1 tick, floorTicks ticks) (long: level - max(...)). A floor of 0 (no cost row) leaves level +/- 1 tick.</summary>
		public static double WidenedStop(int side, double level, double tick, int floorTicks)
		{
			double d = Math.Max(1, floorTicks) * tick;
			return side > 0 ? level - d : level + d;
		}

		/// <summary>Section 4 step 6: StopOk, the stop at least 1 tick beyond the planned entry (short above, long below).</summary>
		public static bool StopOk(int side, double entry, double stop, double tick)
		{
			if (double.IsNaN(entry) || double.IsNaN(stop)) return false;
			double eps = tick * 1e-6;
			return side > 0 ? stop <= entry - tick + eps : side < 0 && stop >= entry + tick - eps;
		}

		/// <summary>Section 5: the target. usePoc: the developing POC when it is at least 1 tick beyond the entry on the profit side; else entry -/+ 1 R on the widened stop.</summary>
		public static double Target(int side, double entry, double widened, bool usePoc, double poc, double tick, out bool fromPoc)
		{
			fromPoc = false;
			double eps = tick * 1e-6;
			if (usePoc && !double.IsNaN(poc) && poc > 0)
			{
				bool beyond = side > 0 ? poc >= entry + tick - eps : side < 0 && poc <= entry - tick + eps;
				if (beyond) { fromPoc = true; return poc; }
			}
			double r = Math.Abs(widened - entry);
			return side > 0 ? entry + r : entry - r;
		}

		/// <summary>Section 4 step 6: the target at least 1 tick beyond the entry, else no-target.</summary>
		public static bool TargetOk(int side, double target, double entry, double tick)
		{
			if (double.IsNaN(target) || double.IsNaN(entry)) return false;
			double eps = tick * 1e-6;
			return side > 0 ? target >= entry + tick - eps : side < 0 && target <= entry - tick + eps;
		}

		/// <summary>Section 4 step 6: the pre-size checks, run BEFORE proposeSize (the AV-07 / VW-04 / AV-03 bug class). Returns null when the structural stop, the widened
		/// stop and the target are all valid against the planned entry, else the skip key (stop-beyond-entry or no-target).</summary>
		public static string PreSizeCheck(int side, double entry, double level, double tick, int floorTicks, bool usePoc, double poc,
			out double structural, out double widened, out double target, out bool fromPoc)
		{
			// GX spec rev 1.4 §4.14.4 steps 2, 3 and 5 (the market entry is the 5-minute close, a bar price on the grid): the structural and the widened stop and the
			// target on the tick grid, away from the entry, before the checks below
			structural = TickGrid.Round(EPriceRole.Stop, side > 0, StructuralStop(side, level, tick), tick);
			widened = TickGrid.Round(EPriceRole.Stop, side > 0, WidenedStop(side, level, tick, floorTicks), tick);
			target = TickGrid.Round(EPriceRole.Target, side > 0, Target(side, entry, widened, usePoc, poc, tick, out fromPoc), tick);
			if (!StopOk(side, entry, structural, tick) || !StopOk(side, entry, widened, tick)) return "stop-beyond-entry";
			if (!TargetOk(side, target, entry, tick)) return "no-target";
			return null;
		}

		/// <summary>The market-entry outcome on the bar after the send: 0 nothing pending or in a position, 1 unfilled (GX still armed while flat), 2 filled and closed by GX on the fill bar.</summary>
		public static int SentOutcome(bool sent, int pos, bool gxArmed)
		{
			if (!sent || pos != 0) return 0;
			return gxArmed ? 1 : 2;
		}

		public static string Clock(TimeSpan t) { return t.ToString(@"hh\:mm", CultureInfo.InvariantCulture); }

		/// <summary>StartCalc validation (spec 50 section 8.1). Empty when every input is valid.</summary>
		public static List<string> InputProblems(double ledgeZ, double closeFrac, int departureBars, double departureAtr, int revisitBars, double slowRangeFrac, int levelTolTicks, int newsExit, int noEntry)
		{
			var bad = new List<string>();
			if (double.IsNaN(ledgeZ) || ledgeZ < 0 || ledgeZ > 10) bad.Add("LedgeZ(" + Num(ledgeZ) + ") must be 0 to 10");
			if (double.IsNaN(closeFrac) || !(closeFrac > 0) || closeFrac > 0.5) bad.Add("CloseFrac(" + Num(closeFrac) + ") must be > 0 and <= 0.5");
			if (departureBars < 1 || departureBars > 10) bad.Add("DepartureBars(" + departureBars + ") must be 1 to 10");
			if (double.IsNaN(departureAtr) || !(departureAtr > 0) || departureAtr > 5) bad.Add("DepartureAtr(" + Num(departureAtr) + ") must be > 0 and <= 5");
			if (revisitBars < 4 || revisitBars > 60) bad.Add("RevisitBars(" + revisitBars + ") must be 4 to 60");
			if (double.IsNaN(slowRangeFrac) || !(slowRangeFrac > 0) || slowRangeFrac > 3) bad.Add("SlowRangeFrac(" + Num(slowRangeFrac) + ") must be > 0 and <= 3");
			if (levelTolTicks < 0 || levelTolTicks > 20) bad.Add("LevelTolTicks(" + levelTolTicks + ") must be 0 to 20");
			if (newsExit < 0 || newsExit > 120) bad.Add("NewsExitMinutes(" + newsExit + ") must be 0 to 120");
			if (noEntry < 0) bad.Add("NoEntryMinutesBeforeFlat(" + noEntry + ") must be >= 0");
			return bad;
		}

		public static string Num(double v)
		{
			if (double.IsNaN(v)) return "NaN";
			if (double.IsInfinity(v)) return v > 0 ? "+inf" : "-inf";
			return Math.Round(v, 6).ToString("0.######", CultureInfo.InvariantCulture);
		}

		public static string Ratio(double v)
		{
			if (double.IsNaN(v) || double.IsInfinity(v)) return "NaN";
			return v.ToString("0.00", CultureInfo.InvariantCulture);
		}
	}

	/// <summary>One event the setup reports to the host for logging (spec 50 section 9).</summary>
	internal sealed class _Ps14Event
	{
		public string Key;
		public int Side;
		public string Detail;
		public _Ps14Event(string key, int side, string detail) { Key = key; Side = side; Detail = detail; }
	}

	/// <summary>A rejection on a confirmed ledge that passed the speed filter (spec 50 section 4 step 6). The host runs the gates, the stop checks and the sizer.</summary>
	internal sealed class _Ps14Signal
	{
		public int Side;
		public double Entry, Level, High, Low, Atr, AvgRange;
		public int BarsSince;
		public TimeSpan CloseEt;
	}

	/// <summary>The PS-14 state (spec 50 sections 3 and 4): the slot pools, the RTH 5-minute bars built from closed Data1 bars, the RTH-only ATR5, the session
	/// extremes, the ledge (candidate, confirmed), the revisit / speed / rejection tests and the day's entry flag. The host runs the gates and the entry.</summary>
	internal sealed class _Ps14Setup
	{
		public const int StageNone = 0, StageCandidate = 1, StageConfirmed = 2;

		// Slot pools (multi-session; cleared only by ResetRun; kept across rolls).
		private readonly Dictionary<int, List<double>> m_pools = new Dictionary<int, List<double>>();
		private readonly Dictionary<int, double> m_sessSlots = new Dictionary<int, double>();
		private bool m_sessHalf;
		public int SessionsCommitted { get; private set; }

		// RTH-only true ranges, newest first (multi-session; cleared only by ResetRun).
		private readonly List<double> m_tr = new List<double>();
		// The previous completed 5-minute bar of any kind (for the first RTH bar's true range).
		private DateTime m_prevAnyEnd = DateTime.MinValue;
		private double m_prevAnyClose = double.NaN;

		// Day.
		public DateTime Day { get; private set; }
		public bool DayUsed { get; set; }
		public int RthBars { get; private set; }
		public double SessHigh { get; private set; }
		public double SessLow { get; private set; }
		private double m_prevRthClose = double.NaN;
		private readonly List<double> m_ranges = new List<double>();   // session RTH 5-minute ranges, newest first

		// Forming bucket.
		private DateTime m_bEnd = DateTime.MinValue;
		private bool m_bAny, m_bBlackout, m_bOpen = true;
		private double m_bH, m_bL, m_bC, m_bV;

		// The last completed RTH 5-minute bar.
		public bool FiveDone { get; private set; }
		public double FHigh, FLow, FClose, FVol;
		public int FEndMinute;
		public TimeSpan FCloseEt;
		public bool FBlackout;
		private DateTime m_fStart, m_fPrevAnyEnd;
		private double m_fPrevAnyClose;

		// Ledge.
		public int Stage { get; private set; }
		public int Side { get; private set; }
		public double Level { get; private set; }
		public int LedgeBar { get; private set; }
		public double LedgeAtr { get; private set; }
		public int ConfirmBar { get; private set; }
		public TimeSpan LedgeCloseEt { get; private set; }
		private double m_depExtreme;

		// Last evaluation (diagnostics).
		public double LastAtr { get; private set; }
		public double LastZ { get; private set; }
		public string LastDiag { get; private set; }

		// Day tallies (DIAGDAY).
		public int DayCandidates, DayConfirmed, DayBroken, DayNoDeparture, DayRevisits, DayNotSlow, DayRejections, DayRunThroughs, DayIgnored, DayLate, DayEntries;

		public _Ps14Signal Signal;
		public readonly List<_Ps14Event> Events = new List<_Ps14Event>();

		public _Ps14Setup() { ResetRun(); }

		public void ResetRun()
		{
			m_pools.Clear(); SessionsCommitted = 0;
			m_tr.Clear(); m_prevAnyEnd = DateTime.MinValue; m_prevAnyClose = double.NaN;
			Day = DateTime.MinValue;
			ResetDay();
		}

		private void ResetDay()
		{
			m_sessSlots.Clear(); m_sessHalf = false;
			DayUsed = false;
			RthBars = 0; SessHigh = double.NegativeInfinity; SessLow = double.PositiveInfinity; m_prevRthClose = double.NaN; m_ranges.Clear();
			m_bAny = false; m_bEnd = DateTime.MinValue;
			FiveDone = false; Signal = null; LastDiag = null;
			DayCandidates = DayConfirmed = DayBroken = DayNoDeparture = DayRevisits = DayNotSlow = DayRejections = DayRunThroughs = DayIgnored = DayLate = DayEntries = 0;
			ClearLedge();
		}

		/// <summary>Clears the ledge (session end, rollResetOn(1), or a spend). Returns true when a ledge or candidate was live.</summary>
		public bool ClearLedge()
		{
			bool had = Stage != StageNone;
			Stage = StageNone; Side = 0; Level = double.NaN; LedgeBar = -1; LedgeAtr = double.NaN; ConfirmBar = -1; LedgeCloseEt = TimeSpan.Zero; m_depExtreme = double.NaN;
			return had;
		}

		/// <summary>Section 4 step 7: the ledge is spent (entry, stop-beyond-entry, no-target, side-off, size-0, attempt-used).</summary>
		public void Spend() { ClearLedge(); Signal = null; }

		/// <summary>Section 4 step 1: a new trading day commits the finished session's slot volumes (full sessions only) and clears the day state. True when the day changed.</summary>
		public bool BeginDay(DateTime day, bool halfDay)
		{
			if (day == Day) return false;
			if (Day != DateTime.MinValue) Commit();
			Day = day;
			ResetDay();
			m_sessHalf = halfDay;
			return true;
		}

		private void Commit()
		{
			if (m_sessHalf || m_sessSlots.Count == 0) return;
			SessionsCommitted++;
			foreach (var kv in m_sessSlots)
			{
				List<double> p;
				if (!m_pools.TryGetValue(kv.Key, out p)) { p = new List<double>(); m_pools[kv.Key] = p; }
				p.Add(kv.Value);
				while (p.Count > _Ps14Rules.PoolSessions) p.RemoveAt(0);
			}
		}

		public int PoolCount(int slot) { List<double> p; return m_pools.TryGetValue(slot, out p) ? p.Count : 0; }
		public IList<double> Pool(int slot) { List<double> p; return m_pools.TryGetValue(slot, out p) ? p : new List<double>(); }

		/// <summary>Section 3: the RTH-only ATR5 before the next RTH 5-minute bar (the 14 newest completed RTH true ranges).</summary>
		public double Atr5 { get { return _Ps14Rules.MeanTrueRange(m_tr, _Ps14Rules.AtrLength); } }

		/// <summary>One closed Data1 bar: builds the ET clock 5-minute bucket and records its blackout flag. FiveDone says whether an RTH 5-minute bar completed.</summary>
		public void OnBar(DateTime et, double high, double low, double close, double volume, bool blackout, int rthStartMinute, int valueEndMinute, bool fullBar)
		{
			Events.Clear();
			FiveDone = false; Signal = null; LastDiag = null;
			int minute = (int)et.TimeOfDay.TotalMinutes;
			int bucket = _Ps14Rules.BucketEndMinute(minute);
			DateTime bucketEnd = et.Date.AddMinutes(bucket);
			bool ends = minute == bucket && fullBar;
			if (m_bAny && bucketEnd != m_bEnd) m_bAny = false;   // the previous bucket never saw its end bar: not a bar
			if (!m_bAny) { m_bEnd = bucketEnd; m_bH = high; m_bL = low; m_bV = 0; m_bAny = true; m_bBlackout = false; m_bOpen = fullBar; }
			else { m_bH = Math.Max(m_bH, high); m_bL = Math.Min(m_bL, low); }
			m_bC = close; m_bV += double.IsNaN(volume) ? 0 : volume;
			if (blackout) m_bBlackout = true;
			if (ends && m_bAny && m_bEnd == bucketEnd)
			{
				if (m_bOpen)
				{
					if (_Ps14Rules.RthFiveBar(bucket, rthStartMinute, valueEndMinute))
					{
						FiveDone = true; FHigh = m_bH; FLow = m_bL; FClose = m_bC; FVol = m_bV; FEndMinute = bucket; FCloseEt = TimeSpan.FromMinutes(bucket % 1440); FBlackout = m_bBlackout;
						m_fStart = bucketEnd - _Ps14Rules.FiveMinutes; m_fPrevAnyEnd = m_prevAnyEnd; m_fPrevAnyClose = m_prevAnyClose;
					}
					m_prevAnyEnd = bucketEnd; m_prevAnyClose = m_bC;
				}
				m_bAny = false;
			}
		}

		private void Ev(string key, int side, string detail) { Events.Add(new _Ps14Event(key, side, detail)); }

		/// <summary>Section 4 steps 2-6 on the completed RTH 5-minute bar (FiveDone): departure of a candidate, run-through / revisit / speed filter / rejection of a
		/// confirmed ledge, then ledge-candidate detection. delta = LevelTolTicks x tick. A rejection that passes the speed filter sets Signal.</summary>
		public void EvaluateFive(double ledgeZ, double closeFrac, int departureBars, double departureAtr, int revisitBars, bool speedOn, double slowRangeFrac, double delta)
		{
			if (!FiveDone) return;
			int slot = _Ps14Rules.SlotKey(FEndMinute);
			m_sessSlots[slot] = FVol;
			double z = _Ps14Rules.Z(FVol, Pool(slot));
			double atr = Atr5;   // before this bar: the 14 completed RTH bars before it
			bool first = RthBars == 0;
			double tr = _Ps14Rules.TrueRange(FHigh, FLow, _Ps14Rules.PrevCloseForTr(first, m_prevRthClose, m_fStart, m_fPrevAnyEnd, m_fPrevAnyClose));
			int idx = RthBars;
			LastAtr = atr; LastZ = z;
			string t = _Ps14Rules.Clock(FCloseEt);

			if (Stage == StageCandidate)
			{
				int k = idx - LedgeBar;
				if (_Ps14Rules.Broken(Side, FHigh, FLow, Level))
				{
					DayBroken++;
					Ev("ledge-broken", Side, "bar " + k + " of the departure window at " + t + " ET trades beyond the level: candidate dropped");
					ClearLedge();
				}
				else
				{
					m_depExtreme = Side < 0 ? (double.IsNaN(m_depExtreme) ? FLow : Math.Min(m_depExtreme, FLow)) : (double.IsNaN(m_depExtreme) ? FHigh : Math.Max(m_depExtreme, FHigh));
					if (_Ps14Rules.Departed(Side, m_depExtreme, Level, departureAtr, LedgeAtr))
					{
						Stage = StageConfirmed; ConfirmBar = idx; DayConfirmed++;
						Ev("confirm", Side, "bar(" + k + ") departure(" + _Ps14Rules.Ratio(Math.Abs(Level - m_depExtreme) / LedgeAtr) + " x ATR5)");
					}
					else if (k >= departureBars)
					{
						DayNoDeparture++;
						Ev("no-departure", Side, "departure " + _Ps14Rules.Ratio(Math.Abs(Level - m_depExtreme) / LedgeAtr) + " x ATR5 < " + _Ps14Rules.Num(departureAtr) + " within " + departureBars + " bars: candidate dropped");
						ClearLedge();
					}
				}
			}
			else if (Stage == StageConfirmed && idx > ConfirmBar)
			{
				int k = idx - LedgeBar;
				bool eligible = _Ps14Rules.RevisitEligible(k, revisitBars);
				bool revisit = _Ps14Rules.Revisit(Side, FHigh, FLow, Level, delta);
				bool rej = _Ps14Rules.Rejection(Side, FHigh, FLow, FClose, Level, delta);
				double avg = _Ps14Rules.AverageRange(m_ranges, _Ps14Rules.SpeedBars);
				bool slow = _Ps14Rules.Slow(avg, slowRangeFrac, atr);
				bool run = _Ps14Rules.RunThrough(Side, FClose, Level, delta);
				LastDiag = DiagText(k, atr, avg, eligible, revisit, slow, rej, run, delta);
				if (run)
				{
					DayRunThroughs++;
					Ev("run-through", Side, "bar " + k + " after the ledge closes beyond the level band" + (eligible ? "" : " (before the revisit window)") + ": ledge spent");
					ClearLedge();
				}
				else if (eligible && revisit)
				{
					DayRevisits++;
					if (speedOn && !slow)
					{
						DayNotSlow++;
						Ev("not-slow", Side, "bar " + k + " revisit: avgRange3 " + _Ps14Rules.Ratio(avg / atr) + " x ATR5 not < " + _Ps14Rules.Num(slowRangeFrac) + " rejection(" + rej + "): ledge kept");
					}
					else if (rej)
					{
						DayRejections++;
						var s = new _Ps14Signal();
						s.Side = Side; s.Entry = FClose; s.Level = Level; s.High = FHigh; s.Low = FLow; s.Atr = atr; s.AvgRange = avg; s.BarsSince = k; s.CloseEt = FCloseEt;
						Signal = s;
					}
				}
			}

			// Step 2: ledge candidate on this bar.
			int cs = 0;
			if (_Ps14Rules.LedgeShape(-1, FHigh, FLow, FClose, SessHigh, SessLow, closeFrac)) cs = -1;
			else if (_Ps14Rules.LedgeShape(+1, FHigh, FLow, FClose, SessHigh, SessLow, closeFrac)) cs = +1;
			if (cs != 0)
			{
				if (FBlackout) Ev("event-blackout", cs, "ledge bar at " + t + " ET inside a tier-1 blackout: not recorded");
				else if (double.IsNaN(z) || double.IsNaN(atr)) { if (double.IsNaN(z) || _Ps14Rules.ZOk(z, ledgeZ)) Ev("warmup", cs, "ledge shape at " + t + " ET: slot " + slot + " pool(" + PoolCount(slot) + "/" + _Ps14Rules.PoolMinSessions + ") atr5(" + (double.IsNaN(atr) ? "NaN" : "ok") + "): not recorded"); }
				else if (_Ps14Rules.ZOk(z, ledgeZ))
				{
					if (Stage == StageConfirmed)
					{
						DayIgnored++;
						Ev("candidate-ignored", cs, "candidate at " + t + " ET z(" + _Ps14Rules.Ratio(z) + ") while a confirmed ledge is live: confirmed ledge kept");
					}
					else
					{
						if (Stage == StageCandidate) Ev("candidate-replaced", cs, "a newer candidate at " + t + " ET replaces the unconfirmed one");
						Stage = StageCandidate; Side = cs; Level = cs < 0 ? FHigh : FLow; LedgeBar = idx; LedgeAtr = atr; ConfirmBar = -1; LedgeCloseEt = FCloseEt; m_depExtreme = double.NaN;
						DayCandidates++;
						bool late = FCloseEt > _Ps14Rules.LateLedgeFrom;
						if (late) DayLate++;
						Ev("ledge", cs, "z(" + _Ps14Rules.Ratio(z) + ") closeFrac(" + _Ps14Rules.Ratio(cs < 0 ? _Ps14Rules.ClosePos(FHigh, FLow, FClose) : 1 - _Ps14Rules.ClosePos(FHigh, FLow, FClose)) + ") atr5(" + _Ps14Rules.Num(atr) + ")" + (late ? " late(after 14:30 ET)" : ""));
					}
				}
			}

			// Finish the bar.
			m_tr.Insert(0, tr); if (m_tr.Count > 64) m_tr.RemoveAt(64);
			m_ranges.Insert(0, FHigh - FLow); if (m_ranges.Count > 16) m_ranges.RemoveAt(16);
			SessHigh = Math.Max(SessHigh, FHigh); SessLow = Math.Min(SessLow, FLow);
			m_prevRthClose = FClose;
			RthBars++;
		}

		/// <summary>DIAG5 body for a confirmed ledge (Verbose): ATR5 ratios and flags only, no prices (as AV-03 DIAG60).</summary>
		private string DiagText(int k, double atr, double avg, bool eligible, bool revisit, bool slow, bool rej, bool run, double delta)
		{
			bool okAtr = !double.IsNaN(atr) && atr > 0;
			// beyond: how far the close is past the level toward a run-through (short: close - level; long: level - close), in ATR5.
			double beyond = okAtr ? (Side < 0 ? FClose - Level : Level - FClose) / atr : double.NaN;
			double reach = okAtr ? (Side < 0 ? FHigh - Level : Level - FLow) / atr : double.NaN;
			return "side(" + Side + ") k(" + k + ") eligible(" + eligible + ") reach(" + _Ps14Rules.Ratio(reach) + ") closeBeyond(" + _Ps14Rules.Ratio(beyond) + ") delta(" + _Ps14Rules.Ratio(okAtr ? delta / atr : double.NaN)
				+ ") revisit(" + revisit + ") speed(" + _Ps14Rules.Ratio(okAtr ? avg / atr : double.NaN) + ") slow(" + slow + ") closePos(" + _Ps14Rules.Ratio(_Ps14Rules.ClosePos(FHigh, FLow, FClose)) + ") rejection(" + rej + ") runThrough(" + run + ")";
		}
	}
}

#if !PS14_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _PS_14_RejectionLedgeRevisit : _VolumeProfileFuturesBase
	{
		// Spec 50 section 8.1: typed nested enums (EPs14Target is named so it does not clash with GX ETargetMode).
		public enum ESide { Both, LongOnly, ShortOnly }       // default Both
		public enum ESpeedFilter { On, Off }                  // default On
		public enum EPs14Target { PocElseR, OneR }            // default PocElseR

		private const string ID = "PS-14";
		private const string RulesVersion = "spec50-rev1.2";

		[Input] public ESide Side { get; set; }
		[Input] public ESpeedFilter SpeedFilter { get; set; }
		[Input] public EPs14Target TargetMode { get; set; }
		[Input] public double LedgeZ { get; set; }
		[Input] public double CloseFrac { get; set; }
		[Input] public int DepartureBars { get; set; }
		[Input] public double DepartureAtr { get; set; }
		[Input] public int RevisitBars { get; set; }
		[Input] public double SlowRangeFrac { get; set; }
		[Input] public int LevelTolTicks { get; set; }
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

		public _PS_14_RejectionLedgeRevisit(object _ctx) : base(_ctx)
		{
			Side = ESide.Both; SpeedFilter = ESpeedFilter.On; TargetMode = EPs14Target.PocElseR;
			LedgeZ = 2.0; CloseFrac = 0.3; DepartureBars = 3; DepartureAtr = 1.0; RevisitBars = 12; SlowRangeFrac = 1.2; LevelTolTicks = 2;
			NewsExitMinutes = 0; NoEntryMinutesBeforeFlat = 25;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "PS"; } }

		private IOrderMarket m_le, m_se;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_cfgLogged, m_floorResolved, m_sent;
		private int m_floorTicks, m_q;
		private readonly _Ps14Setup m_st = new _Ps14Setup();

		// Trade state.
		private bool m_inTrade;
		private int m_side, m_tradeQty;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR;

		protected override void Create()
		{
			base.Create();
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   // RthProfile() reads the developing Own RTH profile (spec 50 section 3)
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			GxOrderPrefix = "PS14"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650)
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "PS14LE", EOrderAction.Buy));
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "PS14SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   /* the chart's saved value replaces the Create() value, so re-apply it (PS-11:813) */ DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22: the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _Ps14Rules.InputProblems(LedgeZ, CloseFrac, DepartureBars, DepartureAtr, RevisitBars, SlowRangeFrac, LevelTolTicks, NewsExitMinutes, NoEntryMinutesBeforeFlat);
			if (!Enum.IsDefined(typeof(ESide), Side)) bad.Add("Side is not a defined ESide");
			if (!Enum.IsDefined(typeof(ESpeedFilter), SpeedFilter)) bad.Add("SpeedFilter is not a defined ESpeedFilter");
			if (!Enum.IsDefined(typeof(EPs14Target), TargetMode)) bad.Add("TargetMode is not a defined EPs14Target");
			if (bad.Count > 0)
			{
				trace(ETraceLevel.Error, ID + " Error: invalid inputs: " + string.Join("; ", bad.ToArray()));
				throw new ArgumentException("_PS_14_RejectionLedgeRevisit: invalid inputs: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false; m_sent = false; m_q = 0;
			m_st.ResetRun();
			resetTrade();
		}

		private void resetTrade()
		{
			m_inTrade = false; m_side = 0; m_tradeQty = 0;
			m_fill = 0; m_mfe = 0; m_mae = 0; m_netAtEntry = 0; m_oneR = 0;
		}

		/// <summary>optionalCostFloor(1) (Ettienne 2026-12-20, all signals): a symbol with no cost row logs one startup Warning and gets no floor (0: the stop
		/// stays level +/- 1 tick); a known floor is used; a symbol with a cost row but an unknown floor, or no profile, still goes through requireCostFloor
		/// (Error + throw unknown-field:cost). Resolved once per run (reset in resetRun).</summary>
		private void ensureFloor()
		{
			if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }
		}

		// Coder 2026-11-22 (owner 22:50 CT): catalogue 2.1 "no new entries after 15:30" as the NoEntryMinutesBeforeFlat input (default 25; 0 = off).
		private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }   // #146 date-aware cutoff

		/// <summary>Spec 50 section 4 intra-bar order: (00) rollResetOn(1) on every closed Data1 bar before any early return; (0) day reset; (1) GxMinutesToNews,
		/// exitBar, the market-entry check; (2) a completed RTH 5-minute bar: departure, revisit, speed filter, rejection, ledge candidate, then the entry.</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;

			// (00) roll reset, before any early return
			if (rollResetOn(1) && m_st.ClearLedge()) logSkip("roll-window", "rollResetOn(1): the ledge is cleared");

			if (!m_cfgLogged) logCfg();
			DateTime day = tradingDayKey(Bars.Time[0]);

			// (0) day reset: the previous day's tallies, the slot commit, the ledge and the day's entry
			if (day != m_st.Day)
			{
				if (m_st.Day != DateTime.MinValue) logDiagDay();
				m_st.BeginDay(day, todHalfDay(day));
			}

			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos);

			// (1) GxInvalidate cleared when flat, GxMinutesToNews, exitBar
			if (pos != 0) track();
			else if (GxInvalidate) GxInvalidate = false;
			GxMinutesToNews = minutesToNews();
			exitBar();

			pos = StrategyInfo.MarketPosition;
			if (pos != 0) afterExitBar();
			else
			{
				if (m_inTrade) onFlat();
				// a market entry sent on the previous bar: GxArmed while flat = unfilled; !GxArmed = filled and closed by GX on the fill bar (a completed trade)
				if (m_sent)
				{
					int outcome = _Ps14Rules.SentOutcome(m_sent, pos, GxArmed);
					m_sent = false;
					if (outcome == 1) { exitDisarm(); logSkip("unfilled", "the market entry sent on the previous bar did not fill: GX arm dropped (the day's entry stays used)"); }
				}
			}

			// (2) the completed RTH 5-minute bar
			DateTime et = ToEastern(Bars.Time[0]);
			int valueEnd = (int)RthValueEndEt(GlobexDate(Bars.Time[0])).TotalMinutes;
			m_st.OnBar(et, Bars.High[0], Bars.Low[0], Bars.Close[0], Bars.Volume[0], EventBlackout, (int)DefaultRthStart.TotalMinutes, valueEnd, true);
			if (!m_st.FiveDone) return;
			m_st.EvaluateFive(LedgeZ, CloseFrac, DepartureBars, DepartureAtr, RevisitBars, SpeedFilter == ESpeedFilter.On, SlowRangeFrac, LevelTolTicks * orderTick());
			logEvents();
			logDiag5();
			_Ps14Signal s = m_st.Signal;
			m_st.Signal = null;
			if (s != null) onSignal(s, day, et);
		}

		private void logEvents()
		{
			foreach (_Ps14Event e in m_st.Events)
			{
				string t = _Ps14Rules.Clock(m_st.FCloseEt);
				string side = e.Side > 0 ? "long" : e.Side < 0 ? "short" : "none";
				if (e.Key == "ledge")
				{
					if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, ID + " LEDGE time(" + t + " ET) side(" + side + ") level(" + _Ps14Rules.Num(m_st.Level) + ") " + e.Detail);
				}
				else if (e.Key == "confirm")
				{
					if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, ID + " CONFIRM time(" + t + " ET) side(" + side + ") level(" + _Ps14Rules.Num(m_st.Level) + ") " + e.Detail);
				}
				else if (e.Key == "candidate-replaced")
				{
					if (traceOn(ETraceLevel.Verbose)) trace(ETraceLevel.Verbose, ID + " candidate-replaced side(" + side + ") time(" + t + " ET): " + e.Detail);
				}
				else logSkip(e.Key, "side(" + side + ") " + t + " ET: " + e.Detail);
			}
			m_st.Events.Clear();
		}

		/// <summary>Verbose (TraceLevel-gated), once per RTH 5-minute bar while a confirmed ledge is live: why a revisit does or does not trade. No prices: ATR5 ratios and flags.</summary>
		private void logDiag5()
		{
			if (m_st.LastDiag == null || !traceOn(ETraceLevel.Verbose)) return;
			trace(ETraceLevel.Verbose, ID + " DIAG5 time(" + _Ps14Rules.Clock(m_st.FCloseEt) + " ET) " + m_st.LastDiag);
		}

		/// <summary>Journal once per trading day (on the first Data1 bar of the next day): the day's ledge tallies for the spec 50 section 10 frequency check.</summary>
		private void logDiagDay()
		{
			if (!journalOn()) return;
			trace(ETraceLevel.Journal, ID + " DIAGDAY day(" + m_st.Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ") rthBars(" + m_st.RthBars + ") candidates(" + m_st.DayCandidates + ") confirmed(" + m_st.DayConfirmed
				+ ") broken(" + m_st.DayBroken + ") noDeparture(" + m_st.DayNoDeparture + ") revisits(" + m_st.DayRevisits + ") notSlow(" + m_st.DayNotSlow + ") rejections(" + m_st.DayRejections
				+ ") runThroughs(" + m_st.DayRunThroughs + ") ignored(" + m_st.DayIgnored + ") late(" + m_st.DayLate + ") entries(" + m_st.DayEntries + ")");
		}

		private bool sideOff(int side) { return Side == ESide.LongOnly && side < 0 || Side == ESide.ShortOnly && side > 0; }
		private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }

		private double developingPoc()
		{
			VpExtra dev = null;
			try { dev = RthProfile(); } catch (Exception) { dev = null; }
			return dev != null && dev.poc > 0 ? dev.poc : double.NaN;
		}

		/// <summary>Section 4 steps 6-7 on a rejection: the kept gates leave the ledge live; attempt-used, side-off, stop-beyond-entry, no-target and size-0 spend it.
		/// The structural and the widened stop are checked against the planned entry BEFORE proposeSize (AV-07 / VW-04 / AV-03 bug class).</summary>
		private void onSignal(_Ps14Signal s, DateTime day, DateTime et)
		{
			int side = s.Side;
			string sd = side > 0 ? "long" : "short", time = _Ps14Rules.Clock(s.CloseEt);
			double tick = orderTick(), entry = s.Entry, poc = developingPoc();
			ensureFloor();
			double structural, widened, target; bool fromPoc;
			string pre = _Ps14Rules.PreSizeCheck(side, entry, s.Level, tick, m_floorTicks, TargetMode == EPs14Target.PocElseR, poc, out structural, out widened, out target, out fromPoc);
			string at = "side(" + sd + ") rejection at " + time + " ET entry(" + _Ps14Rules.Num(entry) + ") level(" + _Ps14Rules.Num(s.Level) + ") widenedStop(" + _Ps14Rules.Num(widened)
				+ ")" + (double.IsNaN(widened) || double.IsInfinity(widened) ? " risk$/ct(n/a: no stop)" : !(side * (entry - widened) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _Ps14Rules.Num(Math.Abs(entry - widened) * bpv()) + ")") + ": ";
			if (m_st.DayUsed) { m_st.Spend(); logSkip("attempt-used", at + "the day's entry is used: ledge spent"); return; }
			if (StrategyInfo.MarketPosition != 0) { logSkip("position-open", at + "a position is open: ledge kept"); return; }
			if (et.TimeOfDay < _Ps14Rules.EntryFrom) { logSkip("before-0945", at + "entries start at 09:45 ET: ledge kept"); return; }
			if (rollDay(day)) { logSkip("roll-window", at + "roll-window day: ledge kept"); return; }
			if (EventBlackout) { logSkip("event-blackout", at + "tier-1 blackout -2/+10: ledge kept"); return; }
			if (newsWindow()) { logSkip("news", at + "inside the NewsExitMinutes(" + NewsExitMinutes + ") window: ledge kept"); return; }
			if (!entryOpen()) { logSkip("entry-cutoff", at + "entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + "): ledge kept"); return; }
			if (sideOff(side)) { m_st.Spend(); logSkip("side-off", at + "Side(" + Side + ") blocks the side: ledge spent"); return; }
			if (pre != null)
			{
				m_st.Spend();
				if (pre == "stop-beyond-entry") logSkip("stop-beyond-entry", at + "structuralStop(" + _Ps14Rules.Num(structural) + ") or widenedStop(" + _Ps14Rules.Num(widened) + ") is not at least 1 tick beyond the planned entry: ledge spent");
				else logSkip("no-target", at + "target(" + _Ps14Rules.Num(target) + ") is not at least 1 tick beyond the planned entry: ledge spent");
				return;
			}
			int q = proposeSize(side, entry, structural, widened);
			if (q < 1) { m_st.Spend(); logSkip("size-0", at + "sizer q 0 (see the SIZE line for the binding cap): ledge spent on purpose (spec 50 section 14 item 9)"); return; }
			configureGx(Math.Abs(target - entry));
			string name = side > 0 ? "PS14LE" : "PS14SE";
			double gxStop = exitPlan(side > 0, entry, widened, q, market(widened, s), name);
			if (double.IsNaN(gxStop)) { m_st.Spend(); logSkip("plan-rejected", at + "GX exitPlan rejected the plan: ledge spent"); return; }
			m_q = q;
			if (side > 0) (entryOpen() ? m_le : null)?.Send(m_q);
			else (entryOpen() ? m_se : null)?.Send(m_q);
			m_sent = true;
			m_st.DayUsed = true; m_st.DayEntries++;
			m_st.Spend();
			if (traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, ID + " SIGNAL time(" + time + " ET) side(" + sd + ") entry(" + _Ps14Rules.Num(entry) + ") stop(" + _Ps14Rules.Num(gxStop) + ") target(" + _Ps14Rules.Num(target) + ") targetSrc(" + (fromPoc ? "poc" : "1R")
					+ ") R(" + _Ps14Rules.Num(Math.Abs(entry - gxStop)) + ") q(" + q + ") level(" + _Ps14Rules.Num(s.Level) + ") bars(" + s.BarsSince + ")");
			if (journalOn()) journalArm(name, entry, gxStop, target, null);
		}

		// ---- GX (spec 50 section 5) ----

		private void configureGx(double targetPoints)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = ETargetMode.SingleTarget; GxConfig.T1Value = 0;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points; GxConfig.FinalTargetValue = targetPoints;
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = -1;
			GxConfig.MaxHoldDays = 0;
			GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;
			GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;
			GxConfig.NewsExitMinutes = NewsExitMinutes;
		}

		private ExitMarket market(double widened, _Ps14Signal s)
		{
			ExitMarket mkt = new ExitMarket();
			mkt.Tick = orderTick(); mkt.FloorTicks = m_floorTicks;
			try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			mkt.EntryStop = widened; mkt.SignalLow = s.Low; mkt.SignalHigh = s.High;
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);   // Data1 minutes
			return mkt;
		}

		// ---- position ----

		private void onFill(int pos)
		{
			m_inTrade = true; m_sent = false;
			m_side = pos > 0 ? +1 : -1;
			m_st.DayUsed = true;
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
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Ps14Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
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

		// ---- logging and helpers ----

		private void logCfg()
		{
			m_cfgLogged = true;
			ensureFloor();
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " LedgeZ(" + _Ps14Rules.Num(LedgeZ) + ") CloseFrac(" + _Ps14Rules.Num(CloseFrac) + ") DepartureBars(" + DepartureBars + ") DepartureAtr(" + _Ps14Rules.Num(DepartureAtr)
				+ ") RevisitBars(" + RevisitBars + ") SlowRangeFrac(" + _Ps14Rules.Num(SlowRangeFrac) + ") SpeedFilter(" + SpeedFilter + ") LevelTolTicks(" + LevelTolTicks + ") TargetMode(" + TargetMode + ") Side(" + Side
				+ ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ") newsExitMin(" + NewsExitMinutes + ") cut-off(" + NoEntryMinutesBeforeFlat + " min) daily(Data2, AdvDataStream " + AdvDataStream + ") sizing(" + SizingMode + ") family(" + PortfolioFamily + ")");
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
