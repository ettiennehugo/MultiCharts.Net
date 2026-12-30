// ## 1. Identity
// Catalogue ID: PS-07
// ID mapping: PS-07 -> _PS_07_OpenDrive.Strategy.CS (class _PS_07_OpenDrive).
// Name: PS-07 open-drive / one-way open, first-pullback continuation
// Header version: 2
// Rules version: specs/strategies/10-ps-07-open-drive-first-pullback.md Rev 1.4 (locked 2026-12-27). Full-spec rebuild in place of the 2026-11-15 engines-manual example 19 port.
// Study class: _PS_07_OpenDrive
// File: sandbox/_PS_07_OpenDrive.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/10-ps-07-open-drive-first-pullback.md Rev 1.4 (catalogue PS-07 section 3.1, sections 2.1-2.3; R1 S5; Dalton opening types; Keller B2 15.7).
// Taken from the source: the 09:30-09:45 ET opening range classified at 09:45 against 0.6 x the 20-session median 09:30-09:45 high-low range, the side from the 09:45 close vs the RTH open, the open within 10% of the opposite extreme, the 09:45 close in the drive half, the first 5-minute HL (short: LH) after a pullback of at least 30% of the drive, the buy-stop 1 tick above the confirming 5-minute bar, the stop HL - 1 tick floored, the 1.0 R / 1.5 R / EX-05 trail exit cells, the 11:30 ET time stop, one trade per day.
// Research assumption: none beyond the locked spec. The engines-manual example 19 port (outer-third close, 1-minute-sum TOD median, local exit orders, sandboxBook) is replaced by this rebuild; the file and class name are kept (spec 10 section 14 item 6).
//
// ## 3. Hypothesis
// Mechanism: an open-drive means one side is executing urgently; late responsive traders who fade the drive are forced out on the first pullback failure (catalogue PS-07, a hypothesis).
// Link: specs/strategies/10-ps-07-open-drive-first-pullback.md section 1. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: at 09:45 ET the 09:30-09:45 range is at least DriveMult x the 20-session median opening range, the 09:45 close is above the RTH open (short: below), the open sits within OpenExtremePct of the range low (short: high) and the 09:45 close is in the upper (short: lower) half. After 09:45 the first confirmed 5-minute HL (short: LH) whose pullback depth (D - HL) / (D - O) is at least PullbackPct arms a buy-stop (short: sell-stop) 1 tick beyond the confirming 5-minute bar.
// Management: the host sets GxInvalidate = true on the first closed Data1 bar at or after TimeStopHHMM (11:30 ET); in the Trail cell it hands GX the raw price of each confirmed HL (short: LH) after the fill (EX-05). No break-even, no partial, no adds.
// Exit: GX stop PS07LS / PS07SS, target PS07LT / PS07ST at 1.0 R or 1.5 R (none in the Trail cell), market exits PS07LX / PS07SX (11:30 time stop through GxInvalidate, flat by 15:55 ET, news exit when NewsExitMinutes > 0).
// The host sends no exit order of its own; exitPlan is called in the same CalcBar as the first stop Send.
//
// ## 5. Timing
// Signal evaluated: closed bars only. CalcBar returns unless Bars.Status is EBarState.Close. The drive is measured on closed Data1 bars with ET close time in (09:30, 09:45]; pivots are read once per new PRICEACTION commit on the 5-minute Data2 stream.
// Order sent: stop PS07LE / PS07SE on the Data1 bar that sees the qualifying pivot, re-sent on every closed Data1 bar while pending, until EntryValidUntilHHMM.
// Can fill: a later Data1 bar for the resting stop. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: one trade per day. The attempt is used when the stop entry is first armed (exitPlan + first Send) or when the sizer returns q 0 at that point.
// Same session after a stop: no. A cancelled or expired stop does not give the attempt back; the first qualifying HL (short: LH) locks and a later one does not replace it.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; CL / GC only as later replications (K-DR), with the opening clock taken from the M-INSTR session rows. Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Data1: @ES 1-minute, dxFeed continuous unadjusted. Tests use data through 2024-12-31 only.
// Data2: @ES 5-minute, same symbol and template (the PRICEACTION pivot stream).
// Further series: a 1-day series named by AdvDataStream for ThreeCap.
// Warmup: 20 completed sessions of 09:30-09:45 ranges in the host ring (tod-warmup until then); PRICEACTION warm on Data2; Session.rthOpen known at 09:45.
//
// ## 9. Entry and filters
// All of these must be true: the ring holds 20 ranges, the drive tests at 09:45, the Side input allows the side, not a roll-window day (IsRollWindow(day) || rollOn(1)), the first qualifying 5-minute HL (short: LH) confirmed after 09:45 and before EntryValidUntilHHMM, no EventBlackout, not inside the NewsExitMinutes window, the entry cutoff is open, the attempt is unused, and a sizer q of at least 1.
// Skip when: no-drive, tod-warmup, shallow-pullback, roll-window, news, event-blackout, cutoff, side-off, size-0, attempt-used, expired, plan-rejected (rate-limited Info lines through logSkip, each naming the condition).
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it (catalogue 2.1, early closes included). The 11:30 ET entry end comes first on a normal day.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, entry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview §7.8.1), or FixedContracts in the mechanics mode. Every entry order sends q; GX plans q lots.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a rate-limited size-0 line, never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: PS07LE / PS07SE (stop, Contracts.UserSpecified with q in Send).
// Exit orders: GX only (prefix PS07): PS07LS / PS07SS stop, PS07LT / PS07ST target, PS07LX / PS07SX market exits. The host creates no exit orders and sends no PS07LX / PS07SX.
// Fill assumption: a stop rests until filled, cancelled or expired. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: GxMinutesToNews = minutesToNews() then exitBar on every closed Data1 bar. 11:30 ET: GxInvalidate = true (GX exits at market next bar, reason INVALIDATE, logged as TIME). Trail cell: EX-05 under confirmed HLs (short: above LHs) after the fill. No break-even, no partial, no adds.
//
// ## 13. Exits
// Hard stop: the HL pivot price - 1 tick (short: LH + 1 tick), widened to the cost floor; GX EntryProvided.
// Target: ExitMode R1 / R15: GX SingleTarget, FinalTargetUnit RMultiple, FinalTargetValue 1.0 / 1.5 (R from the planned entry to the widened stop). Trail: no target, GX BarExtreme trail started immediately, levels from EX-05 (GxTrailLow / GxTrailHigh = -inf / +inf until a pivot after the fill).
// Time exit: 11:30 ET time stop in every cell (GxInvalidate, never FlatByHHMM = 1130); flat by 15:55 ET (GxConfig.SessionExit = FlatBy, FlatByHHMM = flatByExchangeHhmm(-1), early close RTH close - 5 min) as the safety net. No overnight hold.
// Invalidation: the 11:30 time stop only. Before the fill: EntryValidUntilHHMM or a gate cancels the pending stop (exitDisarm).
//
// ## 14. Regimes
// Suitable: drive days where the opening 15 minutes trade one way from an open near the opposite extreme.
// Unsuitable: news-driven drives that mean-revert; low-volatility regimes; roll-window days; tier-1 news windows.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "PS").
// Engines enabled: F-SESS (Session.rthOpen, ToEastern, tradingDayKey), PRICEACTION (Data2 5-minute pivots, layer 0, HL / LH labels), M-EVENT (T1 -2/+10), embedded GX. M-TOD is not used (the host keeps its own 20-session ring).
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10 (no flatten), PriceActionConfig.enabled = true with dataStream = 2. They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; pivots are read only after PRICEACTION commits a closed 5-minute bar.
// Repaint: Not applicable (closed bars only; pivots are immutable once confirmed).
// Survivorship: Not applicable
// Rolls: no entry on a roll-window day (IsRollWindow(day) || rollOn(1)); roll-window ranges are still stored in the ring; continuous unadjusted data.
// Data quality: Data1 reads past MaxBarsBack 49 fail, so the opening range, the drive extreme D, the pivot lock and the 20-session ring live in member variables, never deep Bars[k] reads.
// Other: the ring median of 20 ranges is the mean of the 10th and 11th sorted values.
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core is fixed; the registered sweep is DriveMultLong / DriveMultShort {0.6, 1.0} x ExitMode {R1, R15, Trail} (6 cells). The sweep stays in the catalogue.
//
// Input: Side
// Purpose: direction filter (spec 10 section 4 step 7).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly skips short drive days and ShortOnly skips long ones, each with a rate-limited side-off Info line at 09:45; the attempt is not used.
// Interactions: the one trade per day is shared by both sides; the side itself comes from the 09:45 close vs the RTH open.
// Fixed or research-tuned: fixed
//
// Input: DriveMultLong
// Purpose: the long opening-range size test (spec 10 section 4 step 2).
// Default: 0.6
// Units: multiple of the 20-session median 09:30-09:45 high-low range
// Range: greater than 0 (0 or less is invalid: an Error line, no trades this run)
// Effect: an up drive needs range >= DriveMultLong x median; otherwise no-drive.
// Interactions: the ring must hold 20 ranges (tod-warmup); used only when the 09:45 close is above the open.
// Fixed or research-tuned: research-tuned (sweep axis {0.6, 1.0})
//
// Input: DriveMultShort
// Purpose: the short opening-range size test (spec 10 section 5a).
// Default: 0.6
// Units: multiple of the 20-session median 09:30-09:45 high-low range
// Range: greater than 0 (0 or less is invalid: an Error line, no trades this run)
// Effect: a down drive needs range >= DriveMultShort x median; otherwise no-drive.
// Interactions: the ring must hold 20 ranges (tod-warmup); used only when the 09:45 close is below the open.
// Fixed or research-tuned: research-tuned (sweep axis {0.6, 1.0})
//
// Input: OpenExtremePctLong
// Purpose: the long open-near-the-low test (spec 10 section 4 step 3; catalogue "within 10% of the range extreme").
// Default: 0.10
// Units: fraction of the 09:30-09:45 range, 0 to 1 (1 = 100%)
// Range: 0 to 1 (outside is invalid: an Error line, no trades this run)
// Effect: an up drive needs (O - lo) / range <= OpenExtremePctLong; otherwise no-drive.
// Interactions: the drive-half close test ((hi + lo) / 2) applies as well.
// Fixed or research-tuned: fixed (catalogue PS-07)
//
// Input: OpenExtremePctShort
// Purpose: the short open-near-the-high test (spec 10 section 5a).
// Default: 0.10
// Units: fraction of the 09:30-09:45 range, 0 to 1 (1 = 100%)
// Range: 0 to 1 (outside is invalid: an Error line, no trades this run)
// Effect: a down drive needs (hi - O) / range <= OpenExtremePctShort; otherwise no-drive.
// Interactions: the drive-half close test ((hi + lo) / 2) applies as well.
// Fixed or research-tuned: fixed (catalogue PS-07)
//
// Input: PullbackPctLong
// Purpose: the long minimum pullback depth (spec 10 section 4 step 4).
// Default: 0.30
// Units: fraction of the drive (D - O), 0 to 1 (1 = 100%)
// Range: 0 to 1 (outside is invalid: an Error line, no trades this run)
// Effect: an HL pivot qualifies only when (D - HL) / (D - O) >= PullbackPctLong and D > O; a shallower HL logs shallow-pullback and is not locked.
// Interactions: D is the highest Data1 high since 09:30, updated until a pivot locks.
// Fixed or research-tuned: fixed (catalogue PS-07)
//
// Input: PullbackPctShort
// Purpose: the short minimum pullback depth (spec 10 section 5a).
// Default: 0.30
// Units: fraction of the drive (O - D), 0 to 1 (1 = 100%)
// Range: 0 to 1 (outside is invalid: an Error line, no trades this run)
// Effect: an LH pivot qualifies only when (LH - D) / (O - D) >= PullbackPctShort and O > D; a shallower LH logs shallow-pullback and is not locked.
// Interactions: D is the lowest Data1 low since 09:30, updated until a pivot locks.
// Fixed or research-tuned: fixed (catalogue PS-07)
//
// Input: ExitMode
// Purpose: the exit cell (spec 10 section 5; rev 1.2 rename from TargetMode).
// Default: R15 (locked, Ettienne 2026-12-27)
// Units: enum EPs07Exit { R1, R15, Trail }
// Range: R1, R15, Trail
// Effect: R1 / R15: GX SingleTarget at 1.0 R / 1.5 R (FinalTargetUnit RMultiple). Trail: no target, GX BarExtreme trail under confirmed HLs after the fill (EX-05).
// Interactions: the 11:30 ET time stop and BreakEven Off apply in every cell.
// Fixed or research-tuned: research-tuned (sweep axis {R1, R15, Trail})
//
// Input: EntryValidUntilHHMM
// Purpose: the time an unfilled entry stop is cancelled, and the last pivot confirmation time (spec 10 section 4 step 5).
// Default: 1130
// Units: ET clock, HHMM
// Range: a valid HHMM with 0945 < value <= 1530 and value <= TimeStopHHMM (otherwise invalid: an Error line, no trades this run)
// Effect: no stop is armed from a pivot confirmed at or after this time; a pending stop is not re-sent at or after it (expired, exitDisarm).
// Interactions: TimeStopHHMM (never later than it, so no unfilled stop outlives the time stop).
// Fixed or research-tuned: fixed
//
// Input: TimeStopHHMM
// Purpose: the time exit (spec 10 section 5; catalogue 11:30 ET).
// Default: 1130
// Units: ET clock, HHMM
// Range: a valid HHMM with 0945 < value < 1555 (otherwise invalid: an Error line, no trades this run)
// Effect: on the first closed Data1 bar at or after this time while in position the host sets GxInvalidate = true; GX exits at market next bar (INVALIDATE, logged as TIME).
// Interactions: applies in every ExitMode cell; GxConfig.FlatByHHMM is never set to it (that would pull the entry cut-off back).
// Fixed or research-tuned: fixed (catalogue PS-07)
//
// Input: NewsExitMinutes
// Purpose: pre-release exit and entry gate before a tier-1 event (spec 10 section 7).
// Default: 0 (off)
// Units: minutes
// Range: 0 to 120 (outside is invalid: an Error line, no trades this run)
// Effect: when above 0, GX exits before a tier-1 release (GxMinutesToNews = minutesToNews() before every exitBar) and 0 < MinutesTo(T1) < NewsExitMinutes + Data1 bar minutes blocks a new stop and cancels a pending one (news).
// Interactions: EventBlackout -2/+10 (always on) blocks entries separately (event-blackout).
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: no new entry in the last N minutes before the date-aware flat-by cutoff (catalogue 2.1: no new entries after 15:30; flat by 15:55).
// Default: 25 minutes (owner 2026-11-22 22:50 CT).
// Units: minutes
// Range: 0 or more (a negative value is invalid: an Error line, no trades this run). 0 disables the window (the flat-by cutoff itself still blocks).
// Effect: an entry order is not sent when its fill bar (the next bar) would end at or after the cutoff minus N minutes (cutoff skip). The 11:30 ET entry end already precedes it on a normal day.
// Interactions: the flat-by cutoff (GX FlatBy, early-close aware).
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview §7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset.
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1; AdvDataStream 0 or a Data index.
// Effect: sets the entry size through proposeSize(side, entry, structuralStop, widenedStop). ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT); q < 1 skips (size-0), never a forced 1.
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-11-15 (kept for the 2026-12-27 rebuild). No result for this file has been read.
// catalogue-default: judge this file by its catalogue kill (lift over entering at 09:45 market in the drive direction < 0.05 R kills it), catalogue section 2.3. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/Ps07Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified.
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
// journalArm name: PS07LE / PS07SE.
// logSignal tag: PS-07
// Skip / flatten lines: PS-07 CFG / DRIVE / PULLBACK / ARM / TIME-STOP / EXIT, and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the skip lines). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together, also rename the internal _Ps07Rules, _Ps07RangeRing, _Ps07Day and EPs07PivotLabel.
// The pure rules (_Ps07Rules, _Ps07RangeRing, _Ps07Day) compile off-MC under PS07_OFFMC for tests/Ps07Tests; the strategy class is behind #if !PS07_OFFMC.
// The worked example class was _Ex19OpenDrive. No sandbox file derives from this class.
// IOG is disabled.


using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>PS-07 pivot label, mapped from EPivotLabel by the strategy (keeps the rules MultiCharts-free).</summary>
	internal enum EPs07PivotLabel { HL, LH, Other }

	/// <summary>PS-07 rules that do not touch MultiCharts (spec 10 sections 4, 5, 5a, 8). tests/Ps07Tests compiles this file with PS07_OFFMC.</summary>
	internal static class _Ps07Rules
	{
		/// <summary>Spec 10 section 4 step 1: the drive window is the Data1 bars with ET close time in (09:30, 09:45].</summary>
		public static readonly TimeSpan DriveFrom = new TimeSpan(9, 30, 0), DriveEnd = new TimeSpan(9, 45, 0);
		/// <summary>The Globex evening session starts the next trading day at 18:00 ET; a bar at or after it never classifies today's drive.</summary>
		public static readonly TimeSpan EveningStart = new TimeSpan(18, 0, 0);
		/// <summary>Locked (section 14 item 4): the median of the last 20 completed sessions' 09:30-09:45 high-low ranges.</summary>
		public const int RingSessions = 20;
		/// <summary>The R1 / R15 exit cells (section 5): 1.0 R and 1.5 R (primary, locked section 14 item 5).</summary>
		public const double TargetR1 = 1.0, TargetR15 = 1.5;

		public static bool InDriveWindow(TimeSpan closeEt) { return closeEt > DriveFrom && closeEt <= DriveEnd; }
		/// <summary>The first closed Data1 bar at or after 09:45 ET (and before the 18:00 evening start) classifies the day.</summary>
		public static bool ClassifyNow(TimeSpan closeEt) { return closeEt >= DriveEnd && closeEt < EveningStart; }

		/// <summary>Median of the values (the mean of the two middle values for an even count); NaN when empty.</summary>
		public static double Median(IList<double> values)
		{
			if (values == null || values.Count == 0) return double.NaN;
			var a = new List<double>(values);
			a.Sort();
			int n = a.Count;
			return n % 2 == 1 ? a[n / 2] : (a[n / 2 - 1] + a[n / 2]) / 2.0;
		}

		/// <summary>Section 4 step 3 (I9): the side first from the 09:45 close vs the RTH open: +1 above, -1 below, 0 equal (no-drive).</summary>
		public static int SideOf(double close0945, double open) { return close0945 > open ? +1 : close0945 < open ? -1 : 0; }
		/// <summary>Where the open sits from the extreme opposite the drive: long (O - lo) / range, short (hi - O) / range; NaN for an empty range.</summary>
		public static double OpenFrac(int side, double open, double hi, double lo)
		{
			double range = hi - lo;
			if (!(range > 0)) return double.NaN;
			return side > 0 ? (open - lo) / range : (hi - open) / range;
		}
		/// <summary>Rev 1.3 (locked): the 09:45 close in the drive half of the range: long close &gt;= (hi + lo) / 2, short close &lt;= (hi + lo) / 2.</summary>
		public static bool DriveHalf(int side, double close0945, double hi, double lo)
		{
			double mid = (hi + lo) / 2.0;
			return side > 0 ? close0945 >= mid : close0945 <= mid;
		}

		/// <summary>The 09:45 classification (section 4 steps 2-3, section 5a): returns +1 / -1 for a drive, else 0 with the skip key
		/// (tod-warmup, no-drive) and a detail naming the failed condition. ringCount counts prior sessions only.</summary>
		public static int Classify(double open, double hi, double lo, double close0945, int ringCount, double median,
			double driveMultLong, double driveMultShort, double openExtremeLong, double openExtremeShort, out string key, out string detail)
		{
			key = null; detail = null;
			if (ringCount < RingSessions) { key = "tod-warmup"; detail = "ring holds " + ringCount.ToString(CultureInfo.InvariantCulture) + " of " + RingSessions.ToString(CultureInfo.InvariantCulture) + " prior 09:30-09:45 ranges"; return 0; }
			double range = hi - lo;
			if (!(open > 0) || !(range > 0)) { key = "no-drive"; detail = "open(" + Num(open) + ") or range(" + Num(range) + ") unknown or empty"; return 0; }
			int side = SideOf(close0945, open);
			if (side == 0) { key = "no-drive"; detail = "close0945(" + Num(close0945) + ") equals the open(" + Num(open) + ")"; return 0; }
			double mult = side > 0 ? driveMultLong : driveMultShort;
			if (!(range >= mult * median)) { key = "no-drive"; detail = "side(" + side + ") range(" + Num(range) + ") < DriveMult(" + Num(mult) + ") x median(" + Num(median) + ")"; return 0; }
			double frac = OpenFrac(side, open, hi, lo), oe = side > 0 ? openExtremeLong : openExtremeShort;
			if (!(frac <= oe)) { key = "no-drive"; detail = "side(" + side + ") openFrac(" + Num(frac) + ") > OpenExtremePct(" + Num(oe) + ")"; return 0; }
			if (!DriveHalf(side, close0945, hi, lo)) { key = "no-drive"; detail = "side(" + side + ") close0945(" + Num(close0945) + ") not in the drive half of " + Num(lo) + "-" + Num(hi); return 0; }
			return side;
		}

		/// <summary>Section 4 step 4 (I9): long depth = (D - p) / (D - O), short depth = (p - D) / (O - D); NaN unless D is beyond the open.</summary>
		public static double Depth(int side, double driveExtreme, double open, double pivot)
		{
			double den = side > 0 ? driveExtreme - open : open - driveExtreme;
			if (!(den > 0)) return double.NaN;
			return side > 0 ? (driveExtreme - pivot) / den : (pivot - driveExtreme) / den;
		}
		/// <summary>A qualifying pullback: D beyond the open and depth &gt;= PullbackPct.</summary>
		public static bool DeepEnough(int side, double driveExtreme, double open, double pivot, double pullbackPct)
		{
			double d = Depth(side, driveExtreme, open, pivot);
			return !double.IsNaN(d) && d >= pullbackPct;
		}
		/// <summary>The pivot kind that can trigger: long a pivot low labelled HL, short a pivot high labelled LH.</summary>
		public static bool PivotMatches(int side, bool pivotIsHigh, EPs07PivotLabel label)
		{
			return side > 0 ? !pivotIsHigh && label == EPs07PivotLabel.HL : pivotIsHigh && label == EPs07PivotLabel.LH;
		}
		/// <summary>The pivot confirmation window: after the 09:45 classification and before EntryValidUntilHHMM (ET).</summary>
		public static bool PivotInWindow(TimeSpan confirmEt, int entryValidUntilHhmm) { return confirmEt > DriveEnd && confirmEt < Hhmm(entryValidUntilHhmm); }

		/// <summary>The pivot's extreme belongs to today's RTH: its ET bar time is after 09:30 and before the 18:00 evening start.</summary>
		public static bool ExtremeAfterOpen(TimeSpan extremeEt) { return extremeEt > DriveFrom && extremeEt < EveningStart; }
		/// <summary>The stop-entry trigger 1 tick beyond the confirming 5-minute bar: long high + tick, short low - tick.</summary>
		public static double StopTrigger(int side, double high, double low, double tick) { return side > 0 ? high + tick : low - tick; }
		/// <summary>Section 5: the structural stop HL - 1 tick (short: LH + 1 tick).</summary>
		public static double PivotStop(int side, double pivot, double tick) { return pivot - side * tick; }
		/// <summary>Cost floor: a stop closer than floorDistance to the entry moves out to it; 0 (no cost row) leaves it unchanged.</summary>
		public static double Widen(int side, double entry, double stop, double floorDistance)
		{
			if (floorDistance > 0 && side * (entry - stop) < floorDistance) return entry - side * floorDistance;
			return stop;
		}
		/// <summary>True when the stop sits on the loss side of the entry (a plan exitPlan and the sizer can use).</summary>
		public static bool StopValid(int side, double entry, double stop) { return !double.IsNaN(entry) && !double.IsNaN(stop) && side * (entry - stop) > 0; }

		/// <summary>GX spec rev 1.3 §4.14.4 step 4: the stop is at least 1 tick beyond the planned entry; tick-relative tolerance 1e-6 x tick.</summary>
		public static bool StopOk(int side, double entry, double stop, double tick)
		{
			if (double.IsNaN(entry) || double.IsNaN(stop)) return false;
			double tol = 1e-6 * tick;   // GX spec rev 1.3 §4.14.4 item 4: tick-relative, exact on grid prices for any tick size
			return side > 0 ? stop <= entry - tick + tol : side < 0 && stop >= entry + tick - tol;
		}
		/// <summary>The GX target for the journal: entry +/- targetR x R, R = |entry - widened stop|; NaN for the Trail cell (targetR NaN).</summary>
		public static double Target(int side, double entry, double widenedStop, double targetR) { return double.IsNaN(targetR) ? double.NaN : entry + side * targetR * Math.Abs(entry - widenedStop); }

		/// <summary>Section 5: the time stop is due on a closed Data1 bar whose ET close time is at or after TimeStopHHMM.</summary>
		public static bool TimeStopDue(TimeSpan closeEt, int timeStopHhmm) { return closeEt >= Hhmm(timeStopHhmm) && closeEt < EveningStart; }
		/// <summary>Section 5 / 9: an INVALIDATE close at or after TimeStopHHMM is the time stop and logs as TIME; any other reason is kept.</summary>
		public static string ExitLabel(string gxReason, TimeSpan exitEt, int timeStopHhmm)
		{
			if (gxReason == "INVALIDATE" && TimeStopDue(exitEt, timeStopHhmm)) return "TIME";
			return gxReason;
		}

		/// <summary>EX-05 (PS-25 wiring, I5): a confirmed HL (long) / LH (short) whose extreme is after the fill bar moves the trail.</summary>
		public static bool Ex05Pivot(int side, bool isLowPivot, EPs07PivotLabel label, DateTime extremeTime, DateTime fillBarTime)
		{
			bool kind = side > 0 ? isLowPivot && label == EPs07PivotLabel.HL : !isLowPivot && label == EPs07PivotLabel.LH;
			return kind && extremeTime > fillBarTime;
		}
		/// <summary>EX-05 levels for GX: the raw pivot price on the trade's side (GX BarExtreme adds the tick itself), +/- infinity on the other.</summary>
		public static void Ex05Level(int side, double pivot, out double trailLow, out double trailHigh)
		{
			trailLow = side > 0 ? pivot : double.NegativeInfinity;
			trailHigh = side > 0 ? double.PositiveInfinity : pivot;
		}

		/// <summary>An ET clock HHMM as a TimeSpan (no validation).</summary>
		public static TimeSpan Hhmm(int hhmm) { return new TimeSpan(hhmm / 100, hhmm % 100, 0); }
		public static bool ValidHhmm(int hhmm) { return hhmm >= 0 && hhmm <= 2359 && hhmm % 100 <= 59; }

		/// <summary>The invalid-input list of StartCalc (an Error line and no trades when not empty). Pairs are (long, short).</summary>
		public static List<string> InputProblems(double driveL, double driveS, double oeL, double oeS, double pbL, double pbS,
			int entryValidUntilHhmm, int timeStopHhmm, int newsExitMinutes, int noEntryMinutesBeforeFlat)
		{
			var bad = new List<string>();
			if (!(driveL > 0) || !(driveS > 0)) bad.Add("DriveMultLong / DriveMultShort must be > 0");
			if (!(oeL >= 0 && oeL <= 1) || !(oeS >= 0 && oeS <= 1)) bad.Add("OpenExtremePctLong / OpenExtremePctShort must be 0..1");
			if (!(pbL >= 0 && pbL <= 1) || !(pbS >= 0 && pbS <= 1)) bad.Add("PullbackPctLong / PullbackPctShort must be 0..1");
			if (!ValidHhmm(entryValidUntilHhmm) || entryValidUntilHhmm <= 945 || entryValidUntilHhmm > 1530) bad.Add("EntryValidUntilHHMM(" + entryValidUntilHhmm.ToString(CultureInfo.InvariantCulture) + ") must be a valid HHMM in (0945, 1530]");
			if (!ValidHhmm(timeStopHhmm) || timeStopHhmm <= 945 || timeStopHhmm >= 1555) bad.Add("TimeStopHHMM(" + timeStopHhmm.ToString(CultureInfo.InvariantCulture) + ") must be a valid HHMM in (0945, 1555)");
			if (entryValidUntilHhmm > timeStopHhmm) bad.Add("EntryValidUntilHHMM(" + entryValidUntilHhmm.ToString(CultureInfo.InvariantCulture) + ") must be <= TimeStopHHMM(" + timeStopHhmm.ToString(CultureInfo.InvariantCulture) + ")");
			if (newsExitMinutes < 0 || newsExitMinutes > 120) bad.Add("NewsExitMinutes(" + newsExitMinutes.ToString(CultureInfo.InvariantCulture) + ") must be 0..120");
			if (noEntryMinutesBeforeFlat < 0) bad.Add("NoEntryMinutesBeforeFlat(" + noEntryMinutesBeforeFlat.ToString(CultureInfo.InvariantCulture) + ") must be >= 0");
			return bad;
		}

		public static string Num(double v) { return double.IsNaN(v) ? "NaN" : v.ToString("0.####", CultureInfo.InvariantCulture); }
	}

	/// <summary>Locked (section 14 item 4, B5): the host's ring of the last 20 completed sessions' 09:30-09:45 high-low ranges (like PS-08's
	/// m_ibHist). Today's range is added after today's test, so the median always describes prior sessions.</summary>
	internal sealed class _Ps07RangeRing
	{
		private readonly List<double> m_ranges = new List<double>();
		public int Count { get { return m_ranges.Count; } }
		public void Clear() { m_ranges.Clear(); }
		/// <summary>Stores one completed session's range (ignored when not positive); the oldest drops out past 20.</summary>
		public void Add(double range)
		{
			if (!(range > 0)) return;
			m_ranges.Add(range);
			while (m_ranges.Count > _Ps07Rules.RingSessions) m_ranges.RemoveAt(0);
		}
		public double Median { get { return _Ps07Rules.Median(m_ranges); } }
	}

	/// <summary>The PS-07 trading-day record (spec 10 sections 4, 5): the opening range, the 09:45 classification, the drive extreme D, the
	/// locked pullback pivot, the pending stop entry and the one attempt per day. Pure state; the strategy owns the orders and GX.</summary>
	internal sealed class _Ps07Day
	{
		public DateTime Day { get; private set; }
		public int WindowBars { get; private set; }
		public double Hi { get; private set; }
		public double Lo { get; private set; }
		public double Close0945 { get; private set; }
		public bool Classified { get; private set; }
		/// <summary>The drive side after 09:45 (0 when no drive or the side is blocked).</summary>
		public int Side { get; private set; }
		public double Open { get; private set; }
		/// <summary>The drive extreme D: long the highest high since 09:30, short the lowest low, updated until a pivot locks.</summary>
		public double Extreme { get; private set; }
		/// <summary>The first qualifying HL / LH has locked the trigger and the stop (a later pivot never replaces it).</summary>
		public bool Locked { get; private set; }
		public double Pivot { get; private set; }
		public double Depth { get; private set; }
		public double Trigger { get; private set; }
		public double Stop { get; private set; }
		/// <summary>The day's one attempt is used (first stop Send, or a size-0 / gate skip at that point).</summary>
		public bool Used { get; private set; }
		/// <summary>The stop entry is armed and re-sent each closed Data1 bar.</summary>
		public bool Pending { get; private set; }

		public _Ps07Day() { Reset(); }

		public void Reset()
		{
			Day = DateTime.MinValue; WindowBars = 0; Hi = double.NaN; Lo = double.NaN; Close0945 = double.NaN; Classified = false; Side = 0; Open = double.NaN;
			Extreme = double.NaN; Locked = false; Pivot = double.NaN; Depth = double.NaN; Trigger = double.NaN; Stop = double.NaN; Used = false; Pending = false;
		}

		/// <summary>A new trading day resets everything; returns true on the change.</summary>
		public bool Roll(DateTime day)
		{
			if (day == Day) return false;
			Reset(); Day = day;
			return true;
		}

		/// <summary>One closed Data1 bar inside (09:30, 09:45]: extends the opening range; the last one's close is close0945.</summary>
		public void WindowBar(double high, double low, double close)
		{
			if (Classified) return;
			Hi = WindowBars == 0 ? high : Math.Max(Hi, high);
			Lo = WindowBars == 0 ? low : Math.Min(Lo, low);
			Close0945 = close; WindowBars++;
		}

		/// <summary>Marks the day classified with its drive side (0 = none or blocked); D starts at the range extreme on the drive side.</summary>
		public void Classify(int side, double open)
		{
			Classified = true; Side = side; Open = open;
			Extreme = side > 0 ? Hi : side < 0 ? Lo : double.NaN;
		}

		/// <summary>A closed Data1 bar after 09:45: D follows the drive side's new extremes until a pivot locks (member state, no Bars[k] reads).</summary>
		public void Track(double high, double low)
		{
			if (Side == 0 || Locked) return;
			if (Side > 0) Extreme = Math.Max(Extreme, high); else Extreme = Math.Min(Extreme, low);
		}

		/// <summary>Locks the first qualifying pivot with its trigger and structural stop.</summary>
		public void Lock(double pivot, double depth, double trigger, double stop)
		{
			Locked = true; Pivot = pivot; Depth = depth; Trigger = trigger; Stop = stop;
		}

		/// <summary>Arms the stop entry: the attempt is used here.</summary>
		public void Arm() { Used = true; Pending = true; }
		/// <summary>Uses the attempt without a resting stop (size-0, a gate or a rejected plan at the arm).</summary>
		public void Spend() { Used = true; Pending = false; }
		/// <summary>Cancels the pending stop (expiry, a gate, size-0, fill-bar stop-out). The attempt stays used.</summary>
		public void Cancel() { Pending = false; Used = true; }
		/// <summary>The pending stop filled.</summary>
		public void Filled() { Pending = false; Used = true; }
	}
}

#if !PS07_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _PS_07_OpenDrive : _VolumeProfileFuturesBase
	{
		// Spec 10 section 8.1: typed nested enums.
		public enum ESide { Both, LongOnly, ShortOnly }          // default Both
		public enum EPs07Exit { R1, R15, Trail }                 // default R15 (locked, Ettienne 2026-12-27); rev 1.2 rename from EPs07Target

		private const string ID = "PS-07";
		private const string RulesVersion = "spec10-rev1.4";

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public ESide Side { get; set; }
		[Input] public double DriveMultLong { get; set; }
		[Input] public double DriveMultShort { get; set; }
		[Input] public double OpenExtremePctLong { get; set; }
		[Input] public double OpenExtremePctShort { get; set; }
		[Input] public double PullbackPctLong { get; set; }
		[Input] public double PullbackPctShort { get; set; }
		[Input] public EPs07Exit ExitMode { get; set; }
		[Input] public int EntryValidUntilHHMM { get; set; }
		[Input] public int TimeStopHHMM { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		public _PS_07_OpenDrive(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Side = ESide.Both; ExitMode = EPs07Exit.R15;
			DriveMultLong = 0.6; DriveMultShort = 0.6;
			OpenExtremePctLong = 0.10; OpenExtremePctShort = 0.10;
			PullbackPctLong = 0.30; PullbackPctShort = 0.30;
			EntryValidUntilHHMM = 1130; TimeStopHHMM = 1130;
			NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "PS"; } }

		private IOrderPriced m_leStp, m_seStp;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_invalid, m_cfgLogged, m_floorResolved;
		private int m_floorTicks;
		private readonly _Ps07Day m_st = new _Ps07Day();
		private readonly _Ps07RangeRing m_ring = new _Ps07RangeRing();
		private DateTime m_paSeen = DateTime.MinValue;
		private double m_sigHigh = double.NaN, m_sigLow = double.NaN;

		// Pending stop entry (spec 10 section 5, I4).
		private bool m_armed;
		private int m_restQty;
		private double m_pWidened = double.NaN;

		// Trade state.
		private bool m_inTrade, m_timeStopped;
		private int m_side, m_tradeQty;
		private DateTime m_fillTime = DateTime.MinValue;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR, m_trailLevel = double.NaN;

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			PriceActionConfig.enabled = true;               // Futures preset applied by the base
			PriceActionConfig.dataStream = 2;               // locked (section 14 item 3): 5-minute pivots
			GxOrderPrefix = "PS07"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6
			m_leStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "PS07LE", EOrderAction.Buy));
			m_seStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "PS07SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _Ps07Rules.InputProblems(DriveMultLong, DriveMultShort, OpenExtremePctLong, OpenExtremePctShort, PullbackPctLong, PullbackPctShort,
				EntryValidUntilHHMM, TimeStopHHMM, NewsExitMinutes, NoEntryMinutesBeforeFlat);
			if (bad.Count > 0)
			{
				m_invalid = true;
				trace(ETraceLevel.Error, ID + " Error: invalid inputs, no trades this run: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_invalid = false; m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false;
			m_st.Reset(); m_ring.Clear(); m_paSeen = DateTime.MinValue; m_sigHigh = m_sigLow = double.NaN;
			m_armed = false; m_restQty = 0; m_pWidened = double.NaN;
			resetTrade();
		}

		private void resetTrade()
		{
			m_inTrade = false; m_timeStopped = false; m_side = 0; m_tradeQty = 0; m_fillTime = DateTime.MinValue;
			m_fill = 0; m_mfe = 0; m_mae = 0; m_oneR = 0; m_trailLevel = double.NaN;
		}

		// Coder 2026-11-22 (Analyst native retest of #152: entries filled after the flat-by cutoff): no entry order is sent on or after
		// the cutoff bar (session end minus 5 minutes, early-close aware) until 18:00 ET; an order sent on that bar would fill after the cutoff.
		// Coder 2026-11-22 (owner 22:50 CT): catalogue 2.1 "no new entries after 15:30" as the NoEntryMinutesBeforeFlat input (default 25; 0 = off).
		private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }   // #146 date-aware cutoff

		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();
			DateTime day = tradingDayKey(Bars.Time[0]);
			if (m_st.Roll(day)) newDay();
			TimeSpan et = ToEastern(Bars.Time[0]).TimeOfDay;
			driveBar(day, et);   // the opening range, the 09:45 classification, the ring and D run on every closed bar, in or out of a position
			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos);
			if (pos != 0) { track(); manage(et); }
			else if (GxInvalidate) GxInvalidate = false;   // cleared when flat (section 5 time-stop row)
			GxMinutesToNews = minutesToNews();
			exitBar();
			if (pos != 0) { afterExitBar(); return; }
			if (m_inTrade) onFlat(et);
			// Spec 10 section 5 (I4): while flat, armed && !GxArmed = the resting stop filled and was stopped out on the same bar: the attempt is used, nothing re-arms.
			if (m_armed && !GxArmed) { m_armed = false; m_restQty = 0; m_st.Cancel(); return; }
			if (m_invalid) return;
			if (!IsExist(2)) { logMissingData("Data2"); return; }
			if (m_st.Pending) { pendingBar(day, et); return; }
			if (m_st.Side != 0) pivotBar(day);
		}

		private void newDay()
		{
			if (m_armed && GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
			m_armed = false; m_restQty = 0; m_pWidened = double.NaN;
		}

		// ---- the drive (spec 10 section 4 steps 1-3, section 5a; section 14 items 1 and 4) ----

		private void driveBar(DateTime day, TimeSpan et)
		{
			if (m_st.Classified) { m_st.Track(Bars.High[0], Bars.Low[0]); return; }
			if (_Ps07Rules.InDriveWindow(et)) m_st.WindowBar(Bars.High[0], Bars.Low[0], Bars.Close[0]);
			if (_Ps07Rules.ClassifyNow(et)) classify(day);
		}

		/// <summary>09:45: the range test against the prior 20 sessions' median, side first from the 09:45 close, the open-extreme and drive-half
		/// tests; then today's range is stored in the ring (roll-window days included) and the gates that end the day are logged.</summary>
		private void classify(DateTime day)
		{
			if (m_st.WindowBars == 0) { m_st.Classify(0, double.NaN); logSkip("no-drive", "day " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " has no closed Data1 bar in 09:30-09:45 ET"); return; }
			SessionStats s = Session;
			double open = s != null ? s.rthOpen : double.NaN, hi = m_st.Hi, lo = m_st.Lo, range = hi - lo, median = m_ring.Median;
			int ringCount = m_ring.Count;
			string key, detail;
			int side = _Ps07Rules.Classify(open, hi, lo, m_st.Close0945, ringCount, median, DriveMultLong, DriveMultShort, OpenExtremePctLong, OpenExtremePctShort, out key, out detail);
			m_ring.Add(range);   // today's range is stored after the test (prior sessions only in today's median)
			int cand = _Ps07Rules.SideOf(m_st.Close0945, open);
			logDrive(day, side, open, hi, lo, range, median, ringCount, cand != 0 ? _Ps07Rules.OpenFrac(cand, open, hi, lo) : double.NaN);
			if (side == 0) { m_st.Classify(0, open); logSkip(key, detail); return; }
			if ((Side == ESide.LongOnly && side < 0) || (Side == ESide.ShortOnly && side > 0)) { m_st.Classify(0, open); logSkip("side-off", "side(" + side + ") drive blocked by Side(" + Side + ")"); return; }
			if (rollDay(day)) { m_st.Classify(0, open); logSkip("roll-window", gateDetail("roll-window", day)); return; }
			m_st.Classify(side, open);
		}

		private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }   // spec 10 section 4 step 6 / section 7 (PS-02:893)

		/// <summary>The entry gates of spec 10 section 4 step 6 (roll window, EventBlackout, news window, cut-off): null when open, else the skip key.</summary>
		private string gateKey(DateTime day)
		{
			if (rollDay(day)) return "roll-window";
			if (EventBlackout) return "event-blackout";
			if (newsWindow()) return "news";
			if (!entryOpen()) return "cutoff";
			return null;
		}

		private string gateDetail(string key, DateTime day)
		{
			TimeSpan et = ToEastern(Bars.Time[0]).TimeOfDay;
			if (key == "roll-window") return "trading day " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " is a roll-window day (G0-c)";
			if (key == "event-blackout") return "tier-1 blackout -2/+10 at " + et.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET";
			if (key == "news") return "minutesTo(" + _Ps07Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + ")";
			return "bar " + et.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET at or after the entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + ")";
		}

		// ---- the pullback (spec 10 section 4 steps 4-5, section 5a) ----

		/// <summary>Once per new PRICEACTION commit on Data2: the first confirmed 5-minute HL (short: LH) after 09:45 with depth &gt;= PullbackPct locks
		/// and arms the stop 1 tick beyond the confirming 5-minute bar. Shallow pivots log shallow-pullback and do not lock.</summary>
		private void pivotBar(DateTime day)
		{
			_PriceActionEngine pa = null;
			try { pa = PriceActionEngine; } catch (Exception) { }
			if (pa == null || !pa.IsWarm || pa.LastBarTime == m_paSeen) return;
			m_paSeen = pa.LastBarTime;
			int side = m_st.Side;
			_Pivot pv = side > 0 ? (pa.NewPivotLow ? pa.LastLow(0) : null) : (pa.NewPivotHigh ? pa.LastHigh(0) : null);
			if (pv == null || !_Ps07Rules.PivotMatches(side, pv.isHigh, labelOf(pv))) return;
			if (!_Ps07Rules.PivotInWindow(ToEastern(pv.confirmTime).TimeOfDay, EntryValidUntilHHMM) || !_Ps07Rules.ExtremeAfterOpen(ToEastern(pv.extremeTime).TimeOfDay) || tradingDayKey(pv.extremeTime) != day) return;
			if (m_st.Used) { logSkip("attempt-used", "side(" + side + ") pivot(" + _Ps07Rules.Num(pv.price) + ") after the day's one attempt"); return; }
			double depth = _Ps07Rules.Depth(side, m_st.Extreme, m_st.Open, pv.price);
			double pct = side > 0 ? PullbackPctLong : PullbackPctShort;
			if (!_Ps07Rules.DeepEnough(side, m_st.Extreme, m_st.Open, pv.price, pct)) { logSkip("shallow-pullback", "side(" + side + ") pivot(" + _Ps07Rules.Num(pv.price) + ") depth(" + _Ps07Rules.Num(depth) + ") < PullbackPct(" + _Ps07Rules.Num(pct) + ") D(" + _Ps07Rules.Num(m_st.Extreme) + ") O(" + _Ps07Rules.Num(m_st.Open) + ")"); return; }
			IInstrument d2 = BarsOfData(2);
			if (d2.Time[0] != pa.LastBarTime) return;   // the confirming 5-minute bar is the one PRICEACTION just committed
			m_sigHigh = d2.High[0]; m_sigLow = d2.Low[0];
			double tick = orderTick();
			bool lng = side > 0;   // GX spec rev 1.3 §4.14.4 steps 1-2: the stop entry the harder way, the structural stop away from it
			double trigger = roundPx(EPriceRole.StopEntry, lng, _Ps07Rules.StopTrigger(side, m_sigHigh, m_sigLow, tick)), structural = roundPx(EPriceRole.Stop, lng, _Ps07Rules.PivotStop(side, pv.price, tick));
			m_st.Lock(pv.price, depth, trigger, structural);
			if (journalOn()) trace(ETraceLevel.Journal, ID + " PULLBACK side(" + side + ") depth(" + _Ps07Rules.Num(depth) + ") pivot(" + _Ps07Rules.Num(pv.price) + ") confirmHigh(" + _Ps07Rules.Num(m_sigHigh) + ") confirmLow(" + _Ps07Rules.Num(m_sigLow)
				+ ") D(" + _Ps07Rules.Num(m_st.Extreme) + ") O(" + _Ps07Rules.Num(m_st.Open) + ") confirm(" + ToEastern(pv.confirmTime).TimeOfDay.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET)");
			armStop(day, side, trigger, structural);
		}

		private static EPs07PivotLabel labelOf(_Pivot pv) { return pv.label == EPivotLabel.HL ? EPs07PivotLabel.HL : pv.label == EPivotLabel.LH ? EPs07PivotLabel.LH : EPs07PivotLabel.Other; }

		/// <summary>Arms the stop entry: gates, sizer, the attempt is used, exitPlan in the same CalcBar as the first Send.</summary>
		private void armStop(DateTime day, int side, double trigger, double structural)
		{
			var ctx = new Dictionary<string, string> { { "pivot", _Ps07Rules.Num(m_st.Pivot) }, { "depth", _Ps07Rules.Num(m_st.Depth) }, { "D", _Ps07Rules.Num(m_st.Extreme) }, { "O", _Ps07Rules.Num(m_st.Open) }, { "exitMode", ExitMode.ToString() } };
			string g = gateKey(day);
			if (g != null) { m_st.Spend(); logSkip(g, "side(" + side + ") " + gateDetail(g, day) + ": the locked pivot is not armed, attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			if (!_Ps07Rules.StopOk(side, trigger, structural, orderTick())) { m_st.Spend(); double bpvS = 0; try { bpvS = Bars.Info.BigPointValue; } catch (Exception) { } logSkip("plan-rejected", "side(" + side + ") trigger(" + _Ps07Rules.Num(trigger) + ") stop(" + _Ps07Rules.Num(structural) + ") on the wrong side" + (double.IsNaN(structural) || double.IsInfinity(structural) ? " risk$/ct(n/a: no stop)" : !(side * (trigger - structural) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _Ps07Rules.Num(Math.Abs(trigger - structural) * bpvS) + ")")); return; }
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, side > 0, _Ps07Rules.Widen(side, trigger, structural, m_floorTicks * orderTick()));   // GX spec rev 1.3 §4.14.4 step 3: re-rounded, only further from the entry
			int q = proposeSize(side, trigger, structural, widened);
			m_st.Arm();   // the attempt is used here
			if (q < 1) { m_st.Cancel(); sizeZero(side, trigger, widened); signal(side, trigger, widened, ctx, false); return; }
			m_pWidened = widened; m_restQty = 0;
			if (!sendStop(q)) return;
			armed(side > 0 ? "PS07LE" : "PS07SE", side, trigger, structural, m_pWidened, q, ctx);
		}

		/// <summary>A closed Data1 bar while the stop is pending (fill check already done in CalcBar): EntryValidUntilHHMM, gates, then proposeSize
		/// and the resend (exitPlan again whenever q != m_restQty || !GxArmed, R1).</summary>
		private void pendingBar(DateTime day, TimeSpan et)
		{
			int side = m_st.Side;
			if (et >= _Ps07Rules.Hhmm(EntryValidUntilHHMM)) { cancelPending("expired", "side(" + side + ") stop(" + _Ps07Rules.Num(m_st.Trigger) + ") not filled by EntryValidUntilHHMM(" + EntryValidUntilHHMM + ") ET"); return; }
			string g = gateKey(day);
			if (g != null) { cancelPending(g, "side(" + side + ") " + gateDetail(g, day) + ": pending stop cancelled, attempt used"); return; }
			int q = proposeSize(side, m_st.Trigger, m_st.Stop, m_pWidened);
			if (q < 1) { cancelPending("size-0", "side(" + side + ") pending stop(" + _Ps07Rules.Num(m_st.Trigger) + ") sizer q 0 (see the SIZE line for the binding cap): stop cancelled, attempt used"); return; }
			sendStop(q);
		}

		/// <summary>exitPlan when the quantity changed or GX is not armed, then the stop Send through the entry cut-off.</summary>
		private bool sendStop(int q)
		{
			int side = m_st.Side;
			string name = side > 0 ? "PS07LE" : "PS07SE";
			if (q != m_restQty || !GxArmed)
			{
				configureGx(side);
				double gxStop = exitPlan(side > 0, m_st.Trigger, m_st.Stop, q, market(m_st.Stop), name);
				if (double.IsNaN(gxStop)) { cancelPending("plan-rejected", "side(" + side + ") GX exitPlan rejected the plan"); return false; }
				m_pWidened = gxStop; m_restQty = q;
				GxTrailLow = double.NegativeInfinity; GxTrailHigh = double.PositiveInfinity;   // EX-05 (PS-25:822): no BarExtreme move until a confirmed pivot after the fill
			}
			m_armed = true;
			double trigger = m_st.Trigger;
			if (side > 0) (entryOpen() ? m_leStp : null)?.Send(trigger, q);
			else (entryOpen() ? m_seStp : null)?.Send(trigger, q);
			return true;
		}

		/// <summary>Cancels the resting stop (not re-sent from this bar), disarms GX and logs the reason. The attempt stays used.</summary>
		private void cancelPending(string key, string detail)
		{
			m_st.Cancel();
			m_armed = false; m_restQty = 0;
			if (GxArmed) exitDisarm();
			logSkip(key, detail);
		}

		// ---- GX (spec 10 section 5) ----

		private double targetR() { return ExitMode == EPs07Exit.R1 ? _Ps07Rules.TargetR1 : ExitMode == EPs07Exit.R15 ? _Ps07Rules.TargetR15 : double.NaN; }

		private void configureGx(int side)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.BreakEven = EBreakEven.Off;   // every cell (B3): the default AfterT1 with no T1 would fall back to AtTrigger at +1 R
			GxConfig.FinalTargetUnit = ETriggerUnit.RMultiple;
			if (ExitMode == EPs07Exit.Trail)
			{
				GxConfig.TargetMode = ETargetMode.None; GxConfig.T1Value = 0; GxConfig.FinalTargetValue = 0;
				GxConfig.TrailMode = ETrailMode.BarExtreme; GxConfig.TrailStart = ETrailStart.Immediately;
			}
			else
			{
				GxConfig.TargetMode = ETargetMode.SingleTarget; GxConfig.T1Value = 0;
				GxConfig.FinalTargetValue = targetR();   // 1.0 (R1) or 1.5 (R15): R from the planned entry to the widened stop (B2)
				GxConfig.TrailMode = ETrailMode.None;
			}
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = flatByExchangeHhmm(-1);   // flat by 15:55 ET (RTH close - 5 min, early-close aware); never 1130 (B1: the 11:30 exit is GxInvalidate)
			GxConfig.MaxHoldDays = 0;
			GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;
			GxConfig.NewsExitMinutes = NewsExitMinutes;
			GxConfig.ExitControl = EExitControl.None;
		}

		private ExitMarket market(double structural)
		{
			ExitMarket mkt = new ExitMarket();
			mkt.Tick = orderTick(); mkt.FloorTicks = m_floorTicks;
			try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			mkt.EntryStop = structural; mkt.SignalLow = m_sigLow; mkt.SignalHigh = m_sigHigh;   // the confirming 5-minute bar
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);   // Data1 minutes: GX steps on every closed Data1 bar (flat-by cutoff, news window)
			return mkt;
		}

		// ---- position ----

		private void onFill(int pos)
		{
			m_inTrade = true;
			m_side = pos > 0 ? +1 : -1;
			if (m_st.Pending) m_st.Filled();
			m_armed = false; m_restQty = 0;
			m_fill = StrategyInfo.AvgEntryPrice; m_fillTime = Bars.Time[0];
			m_mfe = 0; m_mae = 0; m_netAtEntry = NetProfit;
			if (double.IsNaN(GxTrailLow)) { GxTrailLow = double.NegativeInfinity; GxTrailHigh = double.PositiveInfinity; }
		}

		private void track()
		{
			double hi = Bars.High[0], lo = Bars.Low[0];
			if (m_side > 0) { m_mfe = Math.Max(m_mfe, hi - m_fill); m_mae = Math.Max(m_mae, m_fill - lo); }
			else { m_mfe = Math.Max(m_mfe, m_fill - lo); m_mae = Math.Max(m_mae, hi - m_fill); }
		}

		/// <summary>While in position, before exitBar: the 11:30 ET time stop (GxInvalidate, B1) and the EX-05 trail in the Trail cell (I5).</summary>
		private void manage(TimeSpan et)
		{
			if (double.IsNaN(GxTrailLow)) { GxTrailLow = double.NegativeInfinity; GxTrailHigh = double.PositiveInfinity; }   // NaN would trail the bar low (PS-25:953)
			if (!GxInvalidate && _Ps07Rules.TimeStopDue(et, TimeStopHHMM))
			{
				GxInvalidate = true; m_timeStopped = true;
				if (journalOn()) trace(ETraceLevel.Journal, ID + " TIME-STOP side(" + m_side + ") bar(" + et.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET) TimeStopHHMM(" + TimeStopHHMM + "): GxInvalidate, GX exits at market next bar");
			}
			if (ExitMode == EPs07Exit.Trail) ex05();
		}

		/// <summary>EX-05 (PS-25 wiring, spec 10 I5): a newly confirmed HL (long) / LH (short) whose extreme is after the fill bar sets GxTrailLow /
		/// GxTrailHigh to the raw pivot price; GX BarExtreme moves the stop one tick past it (no second tick here).</summary>
		private void ex05()
		{
			_PriceActionEngine pa = null;
			try { pa = PriceActionEngine; } catch (Exception) { }
			if (pa == null || !pa.IsWarm) return;
			_Pivot pv = m_side > 0 ? (pa.NewPivotLow ? pa.LastLow(0) : null) : (pa.NewPivotHigh ? pa.LastHigh(0) : null);
			if (pv == null) return;
			if (!_Ps07Rules.Ex05Pivot(m_side, !pv.isHigh, labelOf(pv), pv.extremeTime, m_fillTime)) return;
			double lo, hi; _Ps07Rules.Ex05Level(m_side, pv.price, out lo, out hi);
			GxTrailLow = lo; GxTrailHigh = hi;
			if (pv.price != m_trailLevel && journalOn()) trace(ETraceLevel.Journal, ID + " TRAIL side(" + m_side + ") ex05-" + (m_side > 0 ? "HL" : "LH") + "(" + _Ps07Rules.Num(pv.price) + ")");
			m_trailLevel = pv.price;
		}

		/// <summary>After exitBar: cache the GX position (not readable once flat).</summary>
		private void afterExitBar()
		{
			ExitPosition p = GxPosition;
			if (p == null) return;
			if (p.InitialRPrice > 0) m_oneR = p.InitialRPrice;
			if (p.Qty > 0) m_tradeQty = p.Qty;
		}

		private void onFlat(TimeSpan et)
		{
			string r = GxLastCloseReason ?? "";
			if (string.IsNullOrEmpty(r)) r = Environment.ApplicationCode == EApplicationCode.Portfolio ? "MM" : "UNKNOWN";
			if (m_timeStopped) r = _Ps07Rules.ExitLabel(r, et, TimeStopHHMM);
			double pnl = NetProfit - m_netAtEntry;
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			double rDollars = m_oneR * bpv * Math.Max(1, m_tradeQty);
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Ps07Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") plannedR$(" + _Ps07Rules.Num(rDollars) + ") pnl$(" + _Ps07Rules.Num(pnl) + ")");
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

		// ---- logging ----

		private void armed(string name, int side, double entry, double structural, double widened, int q, Dictionary<string, string> ctx)
		{
			double tr = targetR(), target = roundPx(EPriceRole.Target, side > 0, _Ps07Rules.Target(side, entry, widened, tr));   // GX spec rev 1.3 §4.14.4 step 5: the journalled planned target away from the entry
			ctx["target"] = _Ps07Rules.Num(target);
			signal(side, entry, widened, ctx, true);
			if (!journalOn()) return;
			journalArm(name, entry, widened, target, ctx);
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			trace(ETraceLevel.Journal, ID + " ARM " + name + " side(" + side + ") entry(" + _Ps07Rules.Num(entry) + ") stop(" + _Ps07Rules.Num(structural) + ") widenedStop(" + _Ps07Rules.Num(widened) + ") target(" + _Ps07Rules.Num(target)
				+ ") exitMode(" + ExitMode + ") qty(" + q + ") R$(" + _Ps07Rules.Num(q * Math.Abs(entry - widened) * bpv) + ") floorTicks(" + m_floorTicks + ") validUntil(" + EntryValidUntilHHMM + " ET)");
		}

		private void sizeZero(int side, double entry, double widened)
		{
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			logSkip("size-0", "side(" + side + ") stop entry(" + _Ps07Rules.Num(entry) + ") widenedStop(" + _Ps07Rules.Num(widened) + ") risk$/ct(" + _Ps07Rules.Num(Math.Abs(entry - widened) * bpv) + ") (see the SIZE line for the binding cap): attempt used");
		}

		private void signal(int side, double price, double stop, Dictionary<string, string> ctx, bool taken)
		{
			logSignal(ID, side, price, double.IsNaN(stop) ? price : stop, ctx, taken);
		}

		private void logDrive(DateTime day, int side, double open, double hi, double lo, double range, double median, int ringCount, double openFrac)
		{
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " DRIVE day(" + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ") side(" + side + ") open(" + _Ps07Rules.Num(open) + ") hi(" + _Ps07Rules.Num(hi) + ") lo(" + _Ps07Rules.Num(lo)
				+ ") range(" + _Ps07Rules.Num(range) + ") median(" + _Ps07Rules.Num(median) + ") ring(" + ringCount + ") openFrac(" + _Ps07Rules.Num(openFrac) + ") close0945(" + _Ps07Rules.Num(m_st.Close0945) + ")");
		}

		/// <summary>optionalCostFloor(1) (Ettienne 2026-12-20, all signals): a symbol with no cost row logs one startup Warning and gets no floor (0: the stop
		/// is not widened); a known floor is used; a symbol with a cost row but an unknown floor, or no profile, still goes through requireCostFloor
		/// (Error + throw unknown-field:cost). Resolved once per run (reset in resetRun).</summary>
		private void ensureFloor()
		{
			if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }
		}

		private void logCfg()
		{
			m_cfgLogged = true;
			ensureFloor();   // the CFG line reports the floor; an unknown floor throws here, on the first closed bar
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") DriveMultLong(" + _Ps07Rules.Num(DriveMultLong) + ") DriveMultShort(" + _Ps07Rules.Num(DriveMultShort) + ") openExtreme(" + _Ps07Rules.Num(OpenExtremePctLong) + "/" + _Ps07Rules.Num(OpenExtremePctShort)
				+ ") pullback(" + _Ps07Rules.Num(PullbackPctLong) + "/" + _Ps07Rules.Num(PullbackPctShort) + ") ExitMode(" + ExitMode + ") validUntil(" + EntryValidUntilHHMM + ") timeStop(" + TimeStopHHMM + ") ring(" + _Ps07Rules.RingSessions
				+ " sessions) floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ") pivots(Data2) session(flat-by 15:55 ET, cut-off " + NoEntryMinutesBeforeFlat + " min) newsExitMin("
				+ (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off") + ") sizing(" + SizingMode + " risk " + _Ps07Rules.Num(RiskPct) + ") family(" + PortfolioFamily + ")");
		}

		private double minutesToNews()
		{
			if (NewsExitMinutes <= 0) return double.NaN;
			try { var e = EventCalendar; return e != null ? e.MinutesTo(EEventTier.T1) : double.NaN; } catch (Exception) { return double.NaN; }
		}

		/// <summary>Prog 7.6: 0 &lt; MinutesTo(T1) &lt; NewsExitMinutes + bar minutes blocks new entries.</summary>
		private bool newsWindow()
		{
			if (NewsExitMinutes <= 0) return false;
			double m = minutesToNews();
			return !double.IsNaN(m) && m > 0 && m < NewsExitMinutes + barMinutes(1);
		}

		/// <summary>Bar minutes of a stream (private per strategy, as PS-25:1099): 1 for a non-minute or unreadable resolution.</summary>
		private int barMinutes(int ds)
		{
			try { Resolution r = BarsOfData(ds).Info.Resolution; if (r.Type == EResolution.Minute && r.Size > 0) return (int)r.Size; } catch (Exception) { }
			return 1;
		}
	}
}
#endif
