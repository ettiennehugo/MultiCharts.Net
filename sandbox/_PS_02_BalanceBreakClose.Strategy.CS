// ## 1. Identity
// Catalogue ID: PS-02
// ID mapping: PS-02 -> _PS_02_BalanceBreakClose.Strategy.CS (class _PS_02_BalanceBreakClose).
// Name: PS-02 balance break at acceptance close (full spec)
// Header version: 1
// Rules version: specs/strategies/01-ps-02-balance-break-close.md Rev 1.6 (full-spec rebuild, GX-5, batch-1 plan section PS-02). Rewritten in place 2026-12-03; the engines-manual port stays at commit 621df46 as the check-D (D2) comparison target.
// Study class: _PS_02_BalanceBreakClose
// File: sandbox/_PS_02_BalanceBreakClose.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/01-ps-02-balance-break-close.md (spec 01); shared rules specs/strategies/00-programme-overview.md (Prog); catalogue PS-02 and A2-41.
// Taken from the source: spec 01 sections 4 (entry), 5 (exits), 5a (short side), 6 (sizing), 8 / 8.1 / 8.2 (inputs) and 9 (logging).
// Research assumption: the PROPOSED spec values stay PROPOSED (AcceptCloses 2, delta, FailCloses 2, the flow-check thresholds, the 2-tick runner offset).
//
// ## 3. Hypothesis
// Mechanism: after a 3-session RTH balance, a break accepted outside composite value traps the responsive side; their covering carries price about one balance width (spec 01 section 1).
// Link: specs/trading-idea-catalogue.md, the PS-02 heading. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: two 5m closes beyond the 3-session balanced composite edge + delta, V aligned, 09:45-14:30 ET -> buy (sell short) next bar open.
// Management: stop 0.25 W inside the composite (cost-floored); half off at 1.0 W beyond the edge (PS02LT1 / PS02ST1); runner trailed under each new confirmed 5m HL (over each LH for a short).
// Exit: stop, T1 / trail, 2 closes back inside the old value (failed break, INVALIDATION), news exit when NewsExitMinutes > 0, or flat 15:55 ET (early close: RTH close - 5 min).
// Exit orders go through GX exitPlan and exitBar (embedded, ScaleOutThenRunner).
//
// ## 5. Timing
// Signal evaluated: closed 5m bars only: Data1 when Data1 is 5-minute, else Data2 (5-minute). CalcBar returns unless Bars.Status is EBarState.Close, after base.CalcBar.
// Order sent: MarketNextBar entry PS02LE / PS02SE; GX stop PS02LS / PS02SS, T1 limit PS02LT1 / PS02ST1, optional runner limit PS02LT / PS02ST, market exit PS02LX / PS02SX.
// Can fill: the next Data1 bar after the signal bar; a resting stop or limit on a later bar. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds (spec 01 section 5, Prog 7.7).
// Re-entry: not allowed: one attempt per instrument per Globex day for both sides together.
// Same session after a stop: no.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES, then @NQ (separate runs). Cost rows in code: ES, MES, NQ, MNQ, CL, 6E (futures), SPY, AMD (stocks; Confirmed by Ettienne 2026-12-08; CL / 6E added 2026-12-08). A root with no row stops the study with an Error.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute with Data2 = 5-minute (validation on 1-minute bars, the D2 chart), or Data1 = 5-minute alone (spec 01 section 2).
// Data1: @ES dxFeed continuous unadjusted, 24h CME Globex template, exchange time zone. Composite and V-score use the Own RTH profile. Tests use data through 2024-12-31 only.
// Data2: the same instrument on 5-minute bars when Data1 is 1-minute: the 5m signal, ATR5 and PRICEACTION stream. Not used when Data1 is 5-minute.
// Further series: Not applicable
// Warmup: n + 20 sessions (composite + 20-day ATR); 250 composites before the Q1 stratifier is defined. A composite spanning a roll splice is not traded (SKIP roll-warmup).
//
// ## 9. Entry and filters
// All of these must be true: Composite(1, n) exists, IsBalanced(1, n, BalanceOverlapPct), W > 0, Hnorm <= MaxEntropy when EntropyFilter is on, AcceptCloses consecutive RTH 5m closes beyond the edge +/- delta (delta = max(DeltaMinTicks, 0.10 x ATR5)), V >= +1 long / <= -1 short, the signal bar closes in [EntryStartHHMM, EntryEndHHMM] ET, not a roll-window day, EventBlackout false, and the risk-sized quantity is at least 1.
// Skip when: no-composite, no-balance, entropy, v-against, outside-window, event-blackout, news-window, roll-window, roll-warmup, size 0 (risk too small for stop), noise and too-wide (BookSpec), accept-flow (when on), side-off, plan-rejected, mm-denied (PT, inferred). Each is a "PS-02 SKIP <reason>: <detail>" journal line, at most once per reason per day, plus the base skip tally (noteSkip).
// Entry cutoff (catalogue 2.1: no new entries after 15:30, flat by 15:55): no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25, 0 = off) minutes of the date-aware flat-by cutoff, or after it, via gxPastFlatCutoff / gxEntryCutoffNote as A2-04 / A2-09 / A2-11 do. An early close moves the cutoff (session end - 5) automatically. PS-02 is intraday (FlatBy, never HoldOvernight), so the cutoff always applies; the 09:45-14:30 entry window ends before the regular 15:30 cutoff, so the cutoff binds on early-close days.
// Calendar coverage: a day with an event-calendar coverage gap still trades (EventConfig.allowPartialCoverage = true); a Warning, once per day, names the kinds with no coverage.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = min(qA, qR, qV) (programme overview §7.8.1; S7: RiskFractionPct is its RiskPct; the owner's rule allows only percent of equity, percent risk and percent of volume), or FixedContracts in the mechanics mode. qR uses the widened stop. Chart: chart equity; Portfolio Trader: the book equity pm.book. Quantity 0 skips with the sizer's rate-limited "size 0 (<cap>)" line and a journal SKIP "size 0 (sizer)".
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskFractionPct (default 0.01, at most 1; a fraction, 0.01 = 1%) of equity.
// Size is never shrunk to fit a stop: yes. No other size cap or limit of any kind (owner rule: only percent of equity, percent risk and percent of volume).
//
// ## 11. Orders, execution, and costs
// Entry order: MarketNextBar PS02LE (Buy) / PS02SE (SellShort), Contracts.UserSpecified.
// Exit orders: GX PS02LS / PS02SS (stop), PS02LT1 / PS02ST1 (T1, floor(q / 2)), PS02LT / PS02ST (runner destination, NearestDestination only), PS02LX / PS02SX (failed break, news, flat-by).
// Fill assumption: next bar for a market order; limits on trade-through; Bar Magnifier off (Prog 4). IOG is off.
// Costs: MultiCharts commission and slippage (Prog 4: $17.00 ES round turn). Stop floor: the M-INSTR profile floor (ES 14 ticks), InstrumentConfig.applyCostFloor = true.
//
// ## 12. Trade management
// While open: GX re-sends the stop and T1 every closed bar. After T1 fills (or T1-SKIPPED), the EX-05 trail: each new confirmed layer-0 PRICEACTION HL whose extreme is after the entry bar moves the stop to pivot - 1 tick (LH + 1 tick short), one way, capped one tick inside the last close. BookSpec: highest 30m close since entry - 0.5 W, break-even after T1, hard exit on a 30m close back inside the composite VA.
//
// ## 13. Exits
// Hard stop: Primary comp.vah - StopWidthWLong x W (short comp.val + StopWidthWShort x W); BookSpec 0.30 W; widened to the cost floor from the signal close.
// Target: T1 at comp.vah + TargetWLong x W (short comp.val - TargetWShort x W) for half (a T1 not beyond the planned entry moves to entry +- MinT1RMultiple x R, rev 1.7); runner by trail, optional NearestDestination limit.
// Time exit: FlatHHMM ET (15:55), early close RTH close - 5 minutes (GX date-aware flat-by). No overnight.
// Invalidation: FailedBreakExit: FailClosesLong consecutive 5m closes < comp.vah - delta (short > comp.val + delta) -> market exit, reason INVALIDATION, before or after T1.
//
// ## 14. Regimes
// Suitable: balanced 3-session RTH composites with value migration aligned to the break.
// Unsuitable: unbalanced or high-entropy composites, roll-window days, news blackouts.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "PS").
// Engines enabled: F-COMP / F-VP (Own RTH profile), F-PSTAT (ProfileStats.enabled, entropy), PRICEACTION on the 5m stream, M-DAILY (NeedsDaily, Atr20d for BookSpec), M-EVENT (tier-1 blackout -2/+10), M-INSTR M7 cost floor, GX embedded exits.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, RollTableFromProfile; Off on a non-futures symbol), TrackNakedPoc. They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed bar for a later bar; the composite uses completed RTH sessions only; pivots are confirmed pivots.
// Repaint: Not applicable (closed bars only).
// Survivorship: Not applicable
// Rolls: continuous unadjusted; no entry on a roll-window day; a composite spanning the splice is not traded (roll-warmup). Intraday, never held over a splice.
// Data quality: Not yet verified on a chart.
// Other: EventConfig.allowPartialCoverage = true (owner 2026-12-03): a day with an event-calendar coverage gap trades, with a once-per-day Warning naming the kinds; the CFG line prints evtCoverage(partial). EntropyFilter default is false (Ettienne 2026-12-06, after Analyst's native PRIMARY-NOENT run of 11 trades on @ES 2023-2024); the input is kept, on is still a sweep option; the CFG line prints entropy(off|on).
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below (spec 01 sections 8, 8.1 and 8.2). Enums are nested typed enums except ESingleLotMode (GX). An invalid input logs Error and the run takes no trades.
// Fixed or research-tuned: AcceptCloses*, StopWidthW* and EntropyFilter are research-tuned (the catalogue 8-config sweep, per side); the rest is fixed.
//
// Input: Variant
// Purpose: Primary (PS-02) or BookSpec (A2-41: 0.30 W stop, noise / too-wide skips, 30m trail, break-even after T1)
// Default: Primary
// Units: EVariant
// Range: Primary, BookSpec
// Effect: BookSpec replaces the stop width and the runner management
// Interactions: StopWidthW* are ignored in BookSpec
// Fixed or research-tuned: fixed per run
//
// Input: Side
// Purpose: restrict the direction
// Default: Both
// Units: ESide
// Range: Both, LongOnly, ShortOnly
// Effect: a switched-off side logs SKIP side-off and logSignal(taken = false)
// Interactions: one attempt per day for both sides
// Fixed or research-tuned: fixed
//
// Input: CompositeSessions
// Purpose: n completed RTH sessions in the composite, the balance test and the V-score
// Default: 3
// Units: sessions
// Range: 3-5
// Effect: a longer composite needs a longer balance
// Interactions: BalanceOverlapPct
// Fixed or research-tuned: fixed
//
// Input: BalanceOverlapPct
// Purpose: value-area overlap needed for a balance
// Default: 0.6
// Units: fraction of the narrower value area, 0 to 1 (1 = 100%)
// Range: 0.5-0.8
// Effect: higher is stricter
// Interactions: CompositeSessions
// Fixed or research-tuned: fixed
//
// Input: AcceptClosesLong / AcceptClosesShort
// Purpose: consecutive RTH 5m closes beyond the edge + delta before entry
// Default: 2 / 2 (PROPOSED)
// Units: 5m closes
// Range: 1 or 2
// Effect: 1 enters on the first close beyond
// Interactions: DeltaMinTicks*
// Fixed or research-tuned: research-tuned
//
// Input: StopWidthWLong / StopWidthWShort
// Purpose: stop distance back inside the composite, in W
// Default: 0.25 / 0.25
// Units: x W
// Range: 0.25 or 0.50 (BookSpec uses 0.30); a mechanics run (MechanicsStopWidth = true) may use a smaller value in (0, 0.25), e.g. 0.05 (Ettienne 2026-12-08)
// Effect: wider stop, larger R
// Interactions: cost floor (sets the stop, so the size)
// Fixed or research-tuned: research-tuned
//
// Input: EntropyFilter
// Purpose: skip composites with Hnorm > MaxEntropy
// Default: false (Ettienne 2026-12-06; on remains a catalogue sweep option)
// Units: bool
// Range: on / off
// Effect: off trades high-entropy composites; on skips Hnorm > MaxEntropy
// Interactions: MaxEntropy
// Fixed or research-tuned: research-tuned
//
// Input: MaxEntropy
// Purpose: entropy veto threshold
// Default: 0.93
// Units: normalised entropy
// Range: 0.80-1.00
// Effect: lower is stricter
// Interactions: EntropyFilter
// Fixed or research-tuned: fixed
//
// Input: DeltaMinTicksLong / DeltaMinTicksShort
// Purpose: floor of delta = max(ticks, 0.10 x ATR5)
// Default: 2 / 2
// Units: ticks
// Range: 1-8
// Effect: a larger delta needs closes further beyond the edge
// Interactions: AcceptCloses*, FailCloses*
// Fixed or research-tuned: fixed
//
// Input: TargetWLong / TargetWShort
// Purpose: T1 distance beyond the broken edge, in W
// Default: 1.0 / 1.0
// Units: x W
// Range: fixed 1.0
// Effect: T1 level (moved when it is not beyond the planned entry: see MinT1RMultipleLong / MinT1RMultipleShort)
// Interactions: RunnerTarget, MinT1RMultipleLong / MinT1RMultipleShort
// Fixed or research-tuned: fixed
//
// Input: FailedBreakExit
// Purpose: exit when the break is accepted back inside value (EX-10)
// Default: true
// Units: bool
// Range: on / off
// Effect: off keeps the trade until stop, target, trail or flat-by
// Interactions: FailCloses*
// Fixed or research-tuned: fixed
//
// Input: FailClosesLong / FailClosesShort
// Purpose: consecutive 5m closes back inside the edge -/+ delta for the failed-break exit
// Default: 2 / 2 (PROPOSED)
// Units: 5m closes
// Range: 1-3
// Effect: fewer closes exit sooner
// Interactions: FailedBreakExit
// Fixed or research-tuned: fixed
//
// Input: AcceptFlowCheck
// Purpose: Keller 3.3 acceptance flow check (developing POC vs composite POC, volume beyond the edge)
// Default: false
// Units: bool
// Range: on / off
// Effect: on adds SKIP accept-flow
// Interactions: VolBeyondPct*
// Fixed or research-tuned: fixed (pre-registered ablation)
//
// Input: VolBeyondPctLong / VolBeyondPctShort
// Purpose: RTH volume beyond the edge since the open, as a share of RTH volume so far
// Default: 0.25 / 0.25 (PROPOSED)
// Units: fraction of RTH volume so far, 0 to 1 (1 = 100%)
// Range: 0.1-0.5
// Effect: higher is stricter
// Interactions: AcceptFlowCheck
// Fixed or research-tuned: fixed
//
// Input: RunnerTarget
// Purpose: runner exits by the trail only, or also at the nearest destination (next composite HVN edge or naked POC beyond T1, 2 ticks short)
// Default: TrailOnly
// Units: ERunnerTarget
// Range: TrailOnly, NearestDestination
// Effect: adds a runner limit PS02LT / PS02ST
// Interactions: the trail still applies
// Fixed or research-tuned: fixed (ablation)
//
// Input: SingleLotMode
// Purpose: behaviour when the filled size is 1
// Default: ExitAtT1
// Units: ESingleLotMode (GX)
// Range: ExitAtT1, RunnerOnly
// Effect: RunnerOnly skips T1 and trails the single lot from the fill
// Interactions: the risk-sized quantity
// Fixed or research-tuned: fixed
//
// Input: EntryStartHHMM / EntryEndHHMM / FlatHHMM
// Purpose: entry window and flatten clock, ET
// Default: 945 / 1430 / 1555
// Units: HHMM ET
// Range: valid HHMM with start < end < flat
// Effect: the signal bar must close inside the window; GX flattens at FlatHHMM (earlier on an early close)
// Interactions: NoEntryMinutesBeforeFlat
// Fixed or research-tuned: fixed
//
// Input: NewsExitMinutes
// Purpose: flatten and block entries N minutes before a tier-1 release
// Default: 0 (disabled; PROPOSED)
// Units: minutes
// Range: 0-120; 0 or less is disabled
// Effect: NEWS exit at the last bar before release - N; entries blocked until the -2/+10 blackout ends
// Interactions: the event blackout
// Fixed or research-tuned: fixed
//
// Input: RiskFractionPct
// Purpose: risk per trade: the sizer's RiskPct; qR = floor(equity x RiskFractionPct / (|entry - widened stop| x BigPointValue))
// Default: 0.01 (1 percent; owner 2026-12-03; a fraction, 0 to 1 scale, 1 = 100%)
// Units: fraction of equity
// Range: above 0 and at most 0.01 (§7.8.1 item 5; the sizer logs a Warning and uses 0.01 otherwise)
// Effect: the risk cap of the size on the chart and in Portfolio Trader (Portfolio supplies only the equity base); T1 = floor(q / 2), the runner the rest
// Interactions: the stop distance (a wider stop gives fewer contracts); the MM may still resize or deny in Portfolio Trader
// Fixed or research-tuned: fixed
//
// Input: ControlArm
// Purpose: K-RT / K-FL controls, mapped to the base ControlMode
// Default: None
// Units: EControlArm
// Range: None, RandomEntry, ShiftLevels, DelayEntryBars
// Effect: a control run, not a trading variant
// Interactions: the base ControlRandomProbability / ControlShiftTicks / ControlDelayBars defaults
// Fixed or research-tuned: fixed per run
//
// Input: AcceptancePolicy
// Purpose: logged on the CFG line for the offline evaluator
// Default: CatalogueDefault
// Units: EAcceptancePolicy
// Range: CatalogueDefault, BigWinnerTrend
// Effect: none on trading
// Interactions: MaxSingleTradeNetProfitPct, OutlierRemovalPct
// Fixed or research-tuned: fixed before any result
//
// Input: MaxSingleTradeNetProfitPct
// Purpose: concentration cap, logged for the evaluator
// Default: 0.1
// Units: fraction of net profit, 0 to 1 (1 = 100%)
// Range: (0, 1]
// Effect: none on trading
// Interactions: AcceptancePolicy
// Fixed or research-tuned: fixed
//
// Input: OutlierRemovalPct
// Purpose: top-winner trim for the stress, logged for the evaluator
// Default: 0.01
// Units: fraction of winners, 0 to 1 (1 = 100%)
// Range: (0, 0.1]
// Effect: none on trading
// Interactions: AcceptancePolicy
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: no new entry in the last N minutes before the date-aware flat-by cutoff (catalogue 2.1: no new entries after 15:30; flat by 15:55).
// Default: 25 minutes (owner 2026-11-22 22:50 CT).
// Units: minutes
// Range: 0 or more. 0 disables the window (the flat-by cutoff itself still blocks). A negative value acts as 0.
// Effect: an entry order is not sent when its fill bar (the next bar) would end at or after the cutoff minus N minutes.
// Interactions: FlatHHMM, the early-close cutoff
// Fixed or research-tuned: fixed
//
// Input: MechanicsStopWidth
// Purpose: mechanics runs only (Ettienne 2026-12-08, decision 1): lets StopWidthWLong / StopWidthWShort take a smaller value in (0, 0.25), e.g. 0.05, to force the cost-floor widening in a native check.
// Default: false (a normal run: StopWidthW* must be 0.25 or 0.50)
// Range: true or false
// Effect: true: a StopWidthW* value in (0, 0.25) is accepted, and StartCalc logs one Info line "MECHANICS RUN"; false: unchanged validation.
// Interactions: StopWidthWLong / StopWidthWShort, cost floor. BookSpec ignores StopWidthW* (0.30 W).
// Fixed or research-tuned: fixed (mechanics tests only)
//
// Input: MinT1RMultipleLong / MinT1RMultipleShort
// Purpose: when the planned T1 (comp.vah / comp.val +- TargetW x W) is not beyond the planned entry (long: T1 <= entry; short: T1 >= entry), move T1 to at least this many R past the entry instead of keeping a T1 at or behind it (spec 01 rev 1.7, owner 2026-12-13).
// Default: 1.0 / 1.0
// Units: multiple of R, R = |planned entry - widened stop|
// Range: > 0 each (invalid: Error, no trades)
// Effect: long T1 = planned entry + MinT1RMultipleLong x R rounded up to the tick; short T1 = planned entry - MinT1RMultipleShort x R rounded down to the tick; Info line "T1-ADJUSTED" with the original and adjusted T1 and the reason; takes precedence over Prog 7.2a: T1-SKIPPED only if the fill itself is at or beyond the adjusted T1. Not used when the planned T1 is already beyond the planned entry.
// Interactions: TargetWLong / TargetWShort, StopWidthWLong / StopWidthWShort (set R), RunnerTarget (the destination is looked up beyond the adjusted T1)
// Fixed or research-tuned: fixed (owner 2026-12-13)
//
// Input: SizingMode, AllocationPct, MaxAdvPct, FixedContracts, AdvDataStream (RiskPct is RiskFractionPct above)
// Purpose: the #159 shared sizer (programme overview §7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset.
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1.
// Effect: sets the entry size. ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT); a 1-lot q with a scale exit follows SingleLotMode.
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-11-15 (spec 01 section 11). No result for this file has been read.
// catalogue-default: judge this file by its catalogue kill, catalogue section 2.3, plus the A2-41 kill for BookSpec. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: Not yet verified
// Window used: validation 2023-01-01 to 2024-12-31 on 1-minute bars; development 2016-06 to 2022-12-31.
// Holdout (2025-01-01 onward) stays unviewed. Do not put those results here.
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
// Uncertainty: no run yet; PROPOSED spec values; the holdout is sealed.
// No automatic retune. No autonomous live trading. A later parameter change is a new set, written offline.
//
// ## 21. Log diagnostics
// journalArm name: PS02LE / PS02SE (planned entry, widened stop, T1, ctx with W / vah / val / V / Hnorm / delta / stratifiers).
// logSignal tag: PS02 (every accepted break, traded or skipped)
// Skip / flatten lines: "PS-02 CFG", "PS-02 DAY", "PS-02 SETUP", "PS-02 ARM", "PS-02 SKIP <reason>: <detail>", "PS-02 T1", "PS-02 BE", "PS-02 TRAIL", "PS-02 NEWS-EXIT", "PS-02 EXIT side() reason() px() R() mfe() mae()"; GX EXIT CLOSE / PARTIAL / T1-SKIPPED lines.
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay.
// The pure rules (_Ps02Rules) compile off-MC under PS02_OFFMC for tests/Ps02Tests; the strategy class is behind #if !PS02_OFFMC.
// Check D is D2: trade-by-trade against the port at 621df46 with the expected-difference list in specs/ps02-d2-check.md.
// IOG is disabled. Exits go through exitPlan and exitBar.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>PS-02 rules that do not touch MultiCharts (spec 01 sections 4, 5, 5a). tests/Ps02Tests links this file with PS02_OFFMC.</summary>
	internal static class _Ps02Rules
	{
		/// <summary>Ettienne 2026-12-06: EntropyFilter is off by default; on remains a catalogue sweep option. Analyst's native PRIMARY-NOENT run (@ES 2023-2024) made 11 trades with T1 scale-out verified.</summary>
		public const bool DefaultEntropyFilter = false;

		/// <summary>Overlap of each consecutive pair of value areas as a fraction of the narrower area (oldest first; negative when the areas do not touch; NaN for a zero-width area). The same pair test as ProfileMath.IsBalanced, reported instead of thresholded.</summary>
		public static List<double> VaOverlaps(IList<double> vahs, IList<double> vals)
		{
			var r = new List<double>();
			if (vahs == null || vals == null || vahs.Count != vals.Count) return r;
			for (int i = 1; i < vahs.Count; i++)
			{
				double w = Math.Min(vahs[i] - vals[i], vahs[i - 1] - vals[i - 1]);
				double ov = Math.Min(vahs[i], vahs[i - 1]) - Math.Max(vals[i], vals[i - 1]);
				r.Add(w > 0 ? ov / w : double.NaN);
			}
			return r;
		}

		/// <summary>Spec 01 section 4 item 2: delta = max(minTicks x tick, 0.10 x ATR5). A missing ATR gives the tick floor.</summary>
		public static double Delta(double tick, double atr5, int minTicks)
		{
			double floor = minTicks * tick;
			double atrPart = atr5 > 0 ? 0.10 * atr5 : 0;
			return Math.Max(floor, atrPart);
		}

		/// <summary>Section 4 item 4 / 5a acceptance counter: long counts closes &gt; vah + delta, short closes &lt; val - delta; any other close resets.</summary>
		public static int AcceptStep(int count, int side, double close, double vah, double val, double delta)
		{
			bool beyond = side > 0 ? close > vah + delta : close < val - delta;
			return beyond ? count + 1 : 0;
		}

		/// <summary>Section 5 / 5a failed-break counter: long counts closes &lt; vah - delta, short closes &gt; val + delta; any other close resets.</summary>
		public static int FailStep(int count, int side, double close, double vah, double val, double delta)
		{
			bool back = side > 0 ? close < vah - delta : close > val + delta;
			return back ? count + 1 : 0;
		}

		/// <summary>Structural stop inside the composite: long vah - stopW x W, short val + stopW x W.</summary>
		public static double StructuralStop(int side, double vah, double val, double stopW)
		{
			double w = vah - val;
			return side > 0 ? vah - stopW * w : val + stopW * w;
		}

		/// <summary>T1 from the broken edge: long vah + targetW x W, short val - targetW x W.</summary>
		public static double T1Level(int side, double vah, double val, double targetW)
		{
			double w = vah - val;
			return side > 0 ? vah + targetW * w : val - targetW * w;
		}

		/// <summary>Spec 01 rev 1.7 section 5 / 5a: the planned T1 is not beyond the planned entry (long: T1 &lt;= entry; short: T1 &gt;= entry). A NaN T1 is not moved.</summary>
		public static bool T1NotBeyondEntry(int side, double entry, double t1) { return side > 0 ? t1 <= entry : t1 >= entry; }

		/// <summary>Spec 01 rev 1.7 section 5 / 5a: long T1 = entry + minR x R rounded UP to the tick; short T1 = entry - minR x R rounded DOWN to the tick,
		/// with R = |planned entry - widened stop|. A tick of 0 or less leaves the value unrounded.</summary>
		public static double MinR1Level(int side, double entry, double widenedStop, double minR, double tick)
		{
			double r = Math.Abs(entry - widenedStop);
			double raw = side > 0 ? entry + minR * r : entry - minR * r;
			if (!(tick > 0)) return raw;
			double n = raw / tick;
			double k = side > 0 ? Math.Ceiling(n - 1e-9) : Math.Floor(n + 1e-9);
			return k * tick;
		}

		/// <summary>Spec 01 rev 1.7: the T1 to plan. Unchanged when the planned T1 is beyond the planned entry; otherwise MinR1Level. adjusted tells which.
		/// This is the planned T1 the GX engine and the Prog 7.2a fill-time T1-SKIPPED check use, so T1-SKIPPED is only against the adjusted T1.</summary>
		public static double PlanT1(int side, double entry, double widenedStop, double t1, double minR, double tick, out bool adjusted)
		{
			adjusted = T1NotBeyondEntry(side, entry, t1);
			return adjusted ? MinR1Level(side, entry, widenedStop, minR, tick) : t1;
		}

		/// <summary>The T1-ADJUSTED Info text (spec 01 rev 1.7 section 5), without the "PS-02 Info: " prefix; minT1R is the value of the side used.</summary>
		public static string T1AdjustedText(int side, double origT1, double t1, double entry, double stop, double minR)
		{
			return "T1-ADJUSTED side(" + (side > 0 ? "+1" : "-1") + ") origT1(" + Num(origT1) + ") t1(" + Num(t1) + ") entry(" + Num(entry) + ") stop(" + Num(stop) + ") minT1R(" + Num(minR) + ") reason(T1 not beyond entry)";
		}

		/// <summary>GX spec rev 1.4 §4.14.4 step 4: the stop is at least 1 tick beyond the planned entry (else stop-beyond-entry); tick-relative tolerance 1e-6 x tick.</summary>
		public static bool StopOk(int side, double entry, double stop, double tick)
		{
			if (double.IsNaN(stop)) return false;
			double tol = 1e-6 * tick;   // GX spec rev 1.4 §4.14.4 item 4: tick-relative, exact on grid prices for any tick size
			return side > 0 ? stop <= entry - tick + tol : side < 0 && stop >= entry + tick - tol;
		}

		/// <summary>The stop widened away from the planned entry to the cost floor (the GX ExitSession.Widen rule).</summary>
		public static double Widen(double entry, double stop, double floorDistance)
		{
			double use = Math.Max(Math.Abs(entry - stop), floorDistance > 0 ? floorDistance : 0);
			return stop < entry ? entry - use : entry + use;
		}

		/// <summary>The sizer's per-trade risk upper bound as a fraction (1 = 100%; default 0.01): the same value as _PortSize.RiskPctMax (this rules class is compiled standalone in tests/Ps02Tests, so it keeps its own copy).</summary>
		public const double RiskFractionPctMax = 1.0;

		/// <summary>Sizing (owner 2026-12-03): floor(equity x RiskFractionPct / (|entry - stop| x BPV)); 0 when it cannot be sized. No cap.</summary>
		public static int RiskQty(double equity, double riskFractionPct, double entry, double stop, double bpv)
		{
			double dollarRisk = Math.Abs(entry - stop) * bpv;
			if (!(equity > 0) || !(riskFractionPct > 0) || !(dollarRisk > 0)) return 0;
			double q = Math.Floor(equity * riskFractionPct / dollarRisk);
			return double.IsNaN(q) || double.IsInfinity(q) || q > int.MaxValue || q < 0 ? 0 : (int)q;
		}

		/// <summary>BookSpec (A2-41) skips: too-wide when the daily ATR is not ready (the cap cannot be tested, as the port did) or
		/// 0.30 W &gt; 1.5 x Atr20d; noise when 0.30 W &lt; ATR5 + 2 ticks. Null = trade.</summary>
		public static string BookSpecSkip(double stopDistance, double atr5, double tick, double atr20d)
		{
			if (!(atr20d > 0)) return "too-wide";
			if (stopDistance < atr5 + 2 * tick) return "noise";
			if (stopDistance > 1.5 * atr20d) return "too-wide";
			return null;
		}

		/// <summary>Section 5 runner destination: the nearest candidate beyond T1 (above for a long, below for a short), moved offsetTicks
		/// back toward the entry. NaN when none lies beyond T1 or the offset brings it back to T1 or inside.</summary>
		public static double NearestDestination(int side, double t1, IList<double> candidates, double tick, int offsetTicks)
		{
			double best = double.NaN;
			if (candidates != null)
				foreach (double c in candidates)
				{
					if (double.IsNaN(c) || c <= 0) continue;
					if (side > 0 ? c <= t1 : c >= t1) continue;
					if (double.IsNaN(best) || (side > 0 ? c < best : c > best)) best = c;
				}
			if (double.IsNaN(best)) return double.NaN;
			double dest = side > 0 ? best - offsetTicks * tick : best + offsetTicks * tick;
			return (side > 0 ? dest > t1 : dest < t1) ? dest : double.NaN;
		}

		/// <summary>EX-05: a new confirmed pivot moves the trail when it is a low labelled HL (long) or a high labelled LH (short)
		/// and its extreme is after the entry bar.</summary>
		public static bool Ex05Pivot(int side, bool isLowPivot, EPs02PivotLabel label, DateTime extremeTime, DateTime entryBarClose)
		{
			bool kind = side > 0 ? isLowPivot && label == EPs02PivotLabel.HL : !isLowPivot && label == EPs02PivotLabel.LH;
			return kind && extremeTime > entryBarClose;
		}

		/// <summary>EX-05 stop candidate: pivot - 1 tick (long) or + 1 tick (short).</summary>
		public static double Ex05Candidate(int side, double pivot, double tick) { return side > 0 ? pivot - tick : pivot + tick; }

		/// <summary>One-way trail: the tighter of the current stop and the candidate, capped one tick inside the close. Returns the
		/// current stop when the candidate is looser.</summary>
		public static double Tighten(int side, double stop, double candidate, double close, double tick)
		{
			if (double.IsNaN(candidate) || double.IsInfinity(candidate)) return stop;
			double c = side > 0 ? Math.Min(candidate, close - tick) : Math.Max(candidate, close + tick);
			return side > 0 ? Math.Max(stop, c) : Math.Min(stop, c);
		}

		/// <summary>BookSpec runner trail candidate: long highest 30m close since entry - 0.5 W, short lowest 30m close + 0.5 W.</summary>
		public static double BookSpecTrail(int side, double extreme30, double w)
		{
			return side > 0 ? extreme30 - 0.5 * w : extreme30 + 0.5 * w;
		}

		/// <summary>BookSpec hard exit: a 30m close back inside the composite VA (long below vah, short above val).</summary>
		public static bool BookSpecBackInside(int side, double close30, double vah, double val)
		{
			return side > 0 ? close30 < vah : close30 > val;
		}

		/// <summary>A 5m bar closing on a 30-minute clock boundary closes a 30m bar.</summary>
		public static bool ThirtyMinuteClose(DateTime barClose) { return barClose.Second == 0 && barClose.Minute % 30 == 0; }

		/// <summary>GX 50% scale-out quantity (GX T1Qty): floor(q / 2); q = 1 exits 1 at T1 with ExitAtT1, none with RunnerOnly.</summary>
		public static int T1Quantity(int q, bool exitAtT1) { return q < 1 ? 0 : q == 1 ? (exitAtT1 ? 1 : 0) : q / 2; }

		public static bool ValidHhmm(int hhmm) { return hhmm >= 0 && hhmm <= 2359 && hhmm % 100 < 60; }

		public static int Minutes(int hhmm) { return hhmm / 100 * 60 + hhmm % 100; }

		/// <summary>Section 4 item 3: the signal bar's ET close inside [start, end].</summary>
		public static bool InWindow(TimeSpan etClose, int startHhmm, int endHhmm)
		{
			int m = etClose.Hours * 60 + etClose.Minutes;
			return m >= Minutes(startHhmm) && m <= Minutes(endHhmm);
		}

		/// <summary>Stratifier: a node peak within (edge, edge + 0.5 W] beyond the broken edge (below for a short).</summary>
		public static bool NodeBeyond(int side, double edge, double w, IList<double> peaks)
		{
			if (peaks == null) return false;
			foreach (double p in peaks)
				if (side > 0 ? p > edge && p <= edge + 0.5 * w : p < edge && p >= edge - 0.5 * w) return true;
			return false;
		}

		/// <summary>Acceptance flow check: developing POC at or beyond the composite POC and the RTH share beyond the edge at least volBeyondPct. NaN fails.</summary>
		public static bool FlowOk(int side, double devPoc, double compPoc, double shareBeyondPct, double volBeyondPct)
		{
			bool poc = side > 0 ? devPoc >= compPoc : devPoc <= compPoc;
			return poc && shareBeyondPct >= volBeyondPct;
		}

		/// <summary>Median (NaN when empty).</summary>
		public static double Median(IList<double> v)
		{
			if (v == null || v.Count == 0) return double.NaN;
			var s = new List<double>(v); s.Sort();
			int n = s.Count;
			return n % 2 == 1 ? s[n / 2] : 0.5 * (s[n / 2 - 1] + s[n / 2]);
		}

		/// <summary>StopWidthW: 0.25 or 0.50 in a normal run. Ettienne 2026-12-08 (decision 1, "Follow your recommendations"): a mechanics run
		/// (MechanicsStopWidth = true) may also use a smaller value in (0, 0.25), e.g. 0.05, to force the cost-floor widening; values above 0.50 and
		/// anything that is not a finite number stay invalid.</summary>
		public static bool IsStandardStopWidth(double w) { return Near(w, 0.25) || Near(w, 0.50); }
		public static bool MechanicsStopWidthAllowed(double w) { return !double.IsNaN(w) && !double.IsInfinity(w) && w > 0 && w < 0.25; }
		static void CheckStopWidth(List<string> e, string name, double w, bool mechanics)
		{
			if (IsStandardStopWidth(w)) return;
			if (mechanics && MechanicsStopWidthAllowed(w)) return;
			e.Add(name + "(" + Num(w) + ") not 0.25 or 0.50" + (mechanics ? ", and not a mechanics value in (0, 0.25)" : " (outside {0.25, 0.50}; a smaller value in (0, 0.25) needs MechanicsStopWidth = true)"));
		}

		/// <summary>Spec 01 section 8 / 8.2 ranges. Returns the invalid inputs (empty when all are valid).</summary>
		public static List<string> Validate(int compositeSessions, double balanceOverlapPct, int acceptLong, int acceptShort,
			double stopWLong, double stopWShort, double maxEntropy, int deltaLong, int deltaShort, double targetWLong, double targetWShort,
			int failLong, int failShort, double volLong, double volShort, int startHhmm, int endHhmm, int flatHhmm,
			int newsExitMinutes, double riskFractionPct, double maxTradePct, double outlierPct, bool mechanicsStopWidth = false,
			double minT1RLong = 1.0, double minT1RShort = 1.0)
		{
			var e = new List<string>();
			if (compositeSessions < 3 || compositeSessions > 5) e.Add("CompositeSessions(" + compositeSessions + ") not in 3-5");
			if (!(balanceOverlapPct >= 0.5 && balanceOverlapPct <= 0.8)) e.Add("BalanceOverlapPct(" + Num(balanceOverlapPct) + ") not in 0.5-0.8");
			if (acceptLong < 1 || acceptLong > 2) e.Add("AcceptClosesLong(" + acceptLong + ") not 1 or 2");
			if (acceptShort < 1 || acceptShort > 2) e.Add("AcceptClosesShort(" + acceptShort + ") not 1 or 2");
			CheckStopWidth(e, "StopWidthWLong", stopWLong, mechanicsStopWidth);
			CheckStopWidth(e, "StopWidthWShort", stopWShort, mechanicsStopWidth);
			if (!(maxEntropy >= 0.80 && maxEntropy <= 1.00)) e.Add("MaxEntropy(" + Num(maxEntropy) + ") not in 0.80-1.00");
			if (deltaLong < 1 || deltaLong > 8) e.Add("DeltaMinTicksLong(" + deltaLong + ") not in 1-8");
			if (deltaShort < 1 || deltaShort > 8) e.Add("DeltaMinTicksShort(" + deltaShort + ") not in 1-8");
			if (!Near(targetWLong, 1.0)) e.Add("TargetWLong(" + Num(targetWLong) + ") is fixed at 1.0");
			if (!Near(targetWShort, 1.0)) e.Add("TargetWShort(" + Num(targetWShort) + ") is fixed at 1.0");
			if (failLong < 1 || failLong > 3) e.Add("FailClosesLong(" + failLong + ") not in 1-3");
			if (failShort < 1 || failShort > 3) e.Add("FailClosesShort(" + failShort + ") not in 1-3");
			if (!(volLong >= 0.1 && volLong <= 0.5)) e.Add("VolBeyondPctLong(" + Num(volLong) + ") not in 0.1-0.5");
			if (!(volShort >= 0.1 && volShort <= 0.5)) e.Add("VolBeyondPctShort(" + Num(volShort) + ") not in 0.1-0.5");
			if (!ValidHhmm(startHhmm) || !ValidHhmm(endHhmm) || !ValidHhmm(flatHhmm) || !(Minutes(startHhmm) < Minutes(endHhmm) && Minutes(endHhmm) < Minutes(flatHhmm)))
				e.Add("EntryStartHHMM(" + startHhmm + ") / EntryEndHHMM(" + endHhmm + ") / FlatHHMM(" + flatHhmm + ") not valid with start < end < flat");
			if (newsExitMinutes > 120) e.Add("NewsExitMinutes(" + newsExitMinutes + ") above 120");
			if (!(riskFractionPct > 0 && riskFractionPct <= RiskFractionPctMax)) e.Add("RiskFractionPct(" + Num(riskFractionPct) + ") not in (0, " + Num(RiskFractionPctMax) + "]");   // #159 §7.8.1 item 5: it is the sizer's RiskPct
			if (!(maxTradePct > 0 && maxTradePct <= 1)) e.Add("MaxSingleTradeNetProfitPct(" + Num(maxTradePct) + ") not in (0, 1]");
			if (!(outlierPct > 0 && outlierPct <= 0.1)) e.Add("OutlierRemovalPct(" + Num(outlierPct) + ") not in (0, 0.1]");
			if (!(minT1RLong > 0) || double.IsInfinity(minT1RLong)) e.Add("MinT1RMultipleLong(" + Num(minT1RLong) + ") not a finite number > 0");   // spec 01 rev 1.7 section 8: > 0 each; NaN and infinity are not numbers T1 can be planned from
			if (!(minT1RShort > 0) || double.IsInfinity(minT1RShort)) e.Add("MinT1RMultipleShort(" + Num(minT1RShort) + ") not a finite number > 0");
			return e;
		}

		static bool Near(double a, double b) { return Math.Abs(a - b) < 1e-9; }

		public static string Num(double v) { return double.IsNaN(v) ? "NaN" : v.ToString("0.########", CultureInfo.InvariantCulture); }
	}

	/// <summary>The two PRICEACTION labels the EX-05 trail reads, without the engine type (off-MC tests).</summary>
	internal enum EPs02PivotLabel { Other, HL, LH }
}

#if !PS02_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _PS_02_BalanceBreakClose : _VolumeProfileFuturesBase
	{
		// Spec 01 section 8.1: nested typed enums; ESingleLotMode is the shared top-level GX enum (reused, not redeclared).
		public enum EVariant { Primary, BookSpec }
		public enum ESide { Both, LongOnly, ShortOnly }
		public enum ERunnerTarget { TrailOnly, NearestDestination }
		public enum EControlArm { None, RandomEntry, ShiftLevels, DelayEntryBars }
		public enum EAcceptancePolicy { CatalogueDefault, BigWinnerTrend }

		private const string ID = "PS-02";
		// M-PORT: the portfolio family (Batch 1 Portfolio Trader run published family() empty); PS = the profile-structure family.
		protected override string PortfolioFamily { get { return "PS"; } }
		private const string RulesVersion = "spec01-rev1.6";
		private const double BookSpecStopW = 0.30;       // A2-41
		private const string SizeZeroReason = "size 0 (sizer)";
		private const int DestOffsetTicks = 2;           // spec 01 section 5 (PROPOSED)

		[Input] public EVariant Variant { get; set; }
		[Input] public ESide Side { get; set; }
		[Input] public int CompositeSessions { get; set; }
		[Input] public double BalanceOverlapPct { get; set; }
		[Input] public int AcceptClosesLong { get; set; }
		[Input] public int AcceptClosesShort { get; set; }
		[Input] public double StopWidthWLong { get; set; }
		[Input] public double StopWidthWShort { get; set; }
		[Input] public bool EntropyFilter { get; set; }
		[Input] public double MaxEntropy { get; set; }
		[Input] public int DeltaMinTicksLong { get; set; }
		[Input] public int DeltaMinTicksShort { get; set; }
		[Input] public double TargetWLong { get; set; }
		[Input] public double TargetWShort { get; set; }
		[Input] public bool FailedBreakExit { get; set; }
		[Input] public int FailClosesLong { get; set; }
		[Input] public int FailClosesShort { get; set; }
		[Input] public bool AcceptFlowCheck { get; set; }
		[Input] public double VolBeyondPctLong { get; set; }
		[Input] public double VolBeyondPctShort { get; set; }
		[Input] public ERunnerTarget RunnerTarget { get; set; }
		[Input] public ESingleLotMode SingleLotMode { get; set; }
		[Input] public int EntryStartHHMM { get; set; }
		[Input] public int EntryEndHHMM { get; set; }
		[Input] public int FlatHHMM { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		[Input] public double RiskFractionPct { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc; RiskFractionPct is the RiskPct (S7).
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }
		[Input] public EControlArm ControlArm { get; set; }
		[Input] public EAcceptancePolicy AcceptancePolicy { get; set; }
		[Input] public double MaxSingleTradeNetProfitPct { get; set; }
		[Input] public double OutlierRemovalPct { get; set; }
		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		// Ettienne 2026-12-08 (decision 1): mechanics runs only. true lets StopWidthWLong / StopWidthWShort take a smaller value in (0, 0.25), e.g. 0.05, to force the cost-floor widening. Default false: the spec 01 section 8 set {0.25, 0.50} stays.
		[Input] public bool MechanicsStopWidth { get; set; }
		// Spec 01 rev 1.7 (owner 2026-12-13): minimum T1 distance past the planned entry, in R, used only when the planned T1 is not beyond the planned entry. Default 1.0 / 1.0; > 0 each. Appended last so the saved positions of the other inputs do not move.
		[Input] public double MinT1RMultipleLong { get; set; }
		[Input] public double MinT1RMultipleShort { get; set; }

		public _PS_02_BalanceBreakClose(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Variant = EVariant.Primary; Side = ESide.Both;
			CompositeSessions = 3; BalanceOverlapPct = 0.6;
			AcceptClosesLong = 2; AcceptClosesShort = 2;
			StopWidthWLong = 0.25; StopWidthWShort = 0.25;
			MechanicsStopWidth = false;
			MinT1RMultipleLong = 1.0; MinT1RMultipleShort = 1.0;
			EntropyFilter = _Ps02Rules.DefaultEntropyFilter; MaxEntropy = 0.93;
			DeltaMinTicksLong = 2; DeltaMinTicksShort = 2;
			TargetWLong = 1.0; TargetWShort = 1.0;
			FailedBreakExit = true; FailClosesLong = 2; FailClosesShort = 2;
			AcceptFlowCheck = false; VolBeyondPctLong = 0.25; VolBeyondPctShort = 0.25;
			RunnerTarget = ERunnerTarget.TrailOnly; SingleLotMode = ESingleLotMode.ExitAtT1;
			EntryStartHHMM = 945; EntryEndHHMM = 1430; FlatHHMM = 1555;
			NewsExitMinutes = 0;
			RiskFractionPct = 0.01;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
			ControlArm = EControlArm.None; AcceptancePolicy = EAcceptancePolicy.CatalogueDefault;
			MaxSingleTradeNetProfitPct = 0.1; OutlierRemovalPct = 0.01;
		}

		private IOrderMarket m_le, m_se;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_invalid, m_cfgLogged;
		private int m_sig = 1;            // the 5m signal stream
		private int m_floorTicks;
		private bool m_floorResolved;   // Ettienne 2026-12-20 (all signals): the floor is resolved once per run (optionalCostFloor); 0 can mean no cost row
		private int m_sigSeen = -1;

		// Daily setup (section 4 item 1).
		private DateTime m_day = DateTime.MinValue;
		private bool m_setupOk, m_done;
		private double m_vah, m_val, m_poc, m_w, m_hnorm = double.NaN, m_q1 = double.NaN;
		private int? m_v;
		private int m_upCount, m_dnCount;
		private bool m_vAgainstLongLogged, m_vAgainstShortLogged, m_blackoutLogged, m_newsLogged;
		private int m_delayLeft = -1, m_delaySide;
		private readonly List<double> m_balanceVols = new List<double>();
		private readonly List<double> m_hvnLow = new List<double>(), m_hvnHigh = new List<double>(), m_hvnPeaks = new List<double>(), m_lvnPeaks = new List<double>();

		// Trade state.
		private bool m_inTrade, m_armedEntry;
		private int m_side, m_failCount, m_entrySentBar = -1, m_tradeQty;
		private double m_delta, m_entryPlan, m_widened, m_t1, m_dest = double.NaN, m_fill, m_mfe, m_mae, m_netAtEntry;
		private double m_trailLevel = double.NaN, m_extreme30 = double.NaN, m_lastStopLogged = double.NaN, m_oneR;
		private bool m_t1Logged, m_beLogged, m_t1Filled, m_t1Skipped, m_runner;
		private string m_trailBasis = "";
		private DateTime m_sigTime = DateTime.MinValue, m_cutoffLogDay = DateTime.MinValue;

		protected override void Create()
		{
			base.Create();
			GxOrderPrefix = "PS02"; createGxOrders();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;
			ProfileStats.enabled = true;              // F-PSTAT helpers (entropy) only exist when enabled
			PriceActionConfig.enabled = true;         // EX-05 trail; dataStream set in StartCalc (the 5m stream)
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6
			InstrumentConfig.applyCostFloor = true;   // M-INSTR M7 profile floor
			TrackNakedPoc = true;                     // RunnerTarget = NearestDestination reads NakedPocs(1)
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "PS02LE", EOrderAction.Buy));
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "PS02SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskFractionPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there); RiskFractionPct is the RiskPct (S7)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			NeedsDaily = true; DailyConfig.atrRestartOnRoll = false;   /* owner 2026-11-16: carry the 20-day ATR over the roll (PR #46); BookSpec reads Atr20d */
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   /* Analyst MC17 (A2-13): DevelopingSource is an [Input]; the chart's saved value replaces the Create() value, so re-apply it */
			TrackNakedPoc = true;
			m_sig = isFiveMinute(Bars) ? 1 : 2;
			PriceActionConfig.dataStream = m_sig;
			ControlMode = ControlArm == EControlArm.RandomEntry ? EControlMode.RandomEntry : ControlArm == EControlArm.ShiftLevels ? EControlMode.ShiftLevels
				: ControlArm == EControlArm.DelayEntryBars ? EControlMode.DelayEntryBars : EControlMode.None;
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);
			base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _Ps02Rules.Validate(CompositeSessions, BalanceOverlapPct, AcceptClosesLong, AcceptClosesShort, StopWidthWLong, StopWidthWShort,
				MaxEntropy, DeltaMinTicksLong, DeltaMinTicksShort, TargetWLong, TargetWShort, FailClosesLong, FailClosesShort, VolBeyondPctLong, VolBeyondPctShort,
				EntryStartHHMM, EntryEndHHMM, FlatHHMM, NewsExitMinutes, RiskFractionPct, MaxSingleTradeNetProfitPct, OutlierRemovalPct, MechanicsStopWidth, MinT1RMultipleLong, MinT1RMultipleShort);
			if (MechanicsStopWidth)   // traceAlways: written whatever TraceLevel is (default None), so a mechanics run is always on record
				traceAlways(ETraceLevel.Info, Bars.Info.Name, ID + " Info: MECHANICS RUN: MechanicsStopWidth = true, StopWidthWLong(" + _Ps02Rules.Num(StopWidthWLong) + ") StopWidthWShort(" + _Ps02Rules.Num(StopWidthWShort)
					+ ")" + (Variant == EVariant.BookSpec ? "; BookSpec ignores StopWidthW* (0.30 W)" : "") + ": not a normal run, do not use its results for acceptance");
			if (m_sig == 2)
			{
				IInstrument d2 = null;
				try { d2 = BarsOfData(2); } catch (Exception) { d2 = null; }
				if (!isFiveMinute(d2)) bad.Add("Data1 is not 5-minute and Data2 is missing or not 5-minute (spec 01 section 2: the signal series is 5-minute)");
			}
			if (bad.Count > 0)
			{
				m_invalid = true;
				trace(ETraceLevel.Error, ID + " Error: invalid inputs, no trades this run: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_invalid = false; m_cfgLogged = false; m_sigSeen = -1; m_floorTicks = 0; m_floorResolved = false;
			m_day = DateTime.MinValue; m_setupOk = false; m_done = false; m_cutoffLogDay = DateTime.MinValue;
			m_balanceVols.Clear();
			m_entrySentBar = -1; m_armedEntry = false;
			resetTrade();
		}

		private void resetTrade()
		{
			m_inTrade = false; m_side = 0; m_failCount = 0; m_tradeQty = 0;
			m_trailLevel = double.NaN; m_extreme30 = double.NaN; m_dest = double.NaN; m_lastStopLogged = double.NaN; m_oneR = 0;
			m_t1Logged = m_beLogged = m_t1Filled = m_t1Skipped = m_runner = false; m_trailBasis = "";
			GxInvalidate = false; GxTrailLow = double.NaN; GxTrailHigh = double.NaN;
		}

		private static bool isFiveMinute(IInstrument b)
		{
			try { return b != null && b.Info.Resolution.Type == EResolution.Minute && b.Info.Resolution.Size == 5; }
			catch (Exception) { return false; }
		}

		/// <summary>True once per closed bar of the 5m signal stream (Data1 when it is 5-minute, else Data2).</summary>
		private bool takeSignal()
		{
			if (m_sig == 1) { int b1 = Bars.CurrentBar; if (b1 == m_sigSeen) return false; m_sigSeen = b1; return true; }
			if (!IsExist(2)) { logMissingData("Data2"); return false; }
			if (BarsOfData(2).Status != EBarState.Close) return false;
			int bar = BarsOfData(2).CurrentBar;
			if (bar == m_sigSeen) return false;
			m_sigSeen = bar;
			return true;
		}

		private IInstrument Sig { get { return m_sig == 1 ? Bars : BarsOfData(2); } }

		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();
			DateTime day = GlobexDate(Bars.Time[0]);
			if (day != m_day) newDay(day);
			bool sig = takeSignal();
			int pos = StrategyInfo.MarketPosition;
			double tick = orderTick();
			if (pos != 0 && !m_inTrade) onFill(pos);
			if (pos == 0 && m_armedEntry && Bars.CurrentBar > m_entrySentBar) noteDenied();
			if (pos != 0) manage(sig, tick);
			GxMinutesToNews = minutesToNews();
			exitBar();
			if (pos != 0) { afterExitBar(); return; }
			if (m_inTrade) onFlat();
			if (m_invalid || !sig) return;
			evaluateEntry(day, tick);
		}

		// ---- daily setup (section 4 item 1) ----

		private void newDay(DateTime day)
		{
			m_day = day; m_done = false; m_upCount = m_dnCount = 0;
			m_vAgainstLongLogged = m_vAgainstShortLogged = m_blackoutLogged = m_newsLogged = false;
			m_delayLeft = -1; m_delaySide = 0;
			m_setupOk = false; m_v = null; m_hnorm = double.NaN; m_q1 = double.NaN;
			m_hvnLow.Clear(); m_hvnHigh.Clear(); m_hvnPeaks.Clear(); m_lvnPeaks.Clear();
			coverageWarn(day);
			int n = CompositeSessions;
			double balVol = balanceVolume(n);
			if (!double.IsNaN(balVol))
			{
				if (m_balanceVols.Count >= 250) { double med = _Ps02Rules.Median(m_balanceVols); m_q1 = med > 0 ? balVol / med : double.NaN; }
				m_balanceVols.Add(balVol); if (m_balanceVols.Count > 250) m_balanceVols.RemoveAt(0);
			}
			VpExtra comp = Composite(1, n);
			if (comp == null) { daySkip("no-composite", "no completed RTH composite of " + n + " sessions"); return; }
			m_vah = controlAdjustLevel(comp.vah); m_val = controlAdjustLevel(comp.val); m_poc = comp.poc; m_w = m_vah - m_val;
			foreach (Node h in comp.hvns) { m_hvnLow.Add(h.low); m_hvnHigh.Add(h.high); m_hvnPeaks.Add(h.peak); }
			foreach (Node l in comp.lvns) m_lvnPeaks.Add(l.peak);
			m_v = ValueMigrationScore(1, n, 0.10, 20, false);
			EntropyResult en = ProfileEntropy(comp, comp.endBar - comp.startBar + 1);   // mmN = bars in the window (EMmN.Bars convention)
			m_hnorm = en.Hnorm;
			string d = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
			if (IsRollWindow(day) || rollOn(1)) { daySkip("roll-window", "Globex day " + d + " is a roll-window day"); return; }
			if (comp.crossesRoll) { daySkip("roll-warmup", "the " + n + "-session composite spans a roll splice"); return; }
			if (!IsBalanced(1, n, BalanceOverlapPct)) { daySkip("no-balance", "IsBalanced(1, " + n + ", " + _Ps02Rules.Num(BalanceOverlapPct) + ") false; VA overlap of the narrower, oldest pair first: " + overlapText(n)); return; }
			if (!(m_w > 0)) { daySkip("no-balance", "W(" + _Ps02Rules.Num(m_w) + ") not positive"); return; }
			if (EntropyFilter && !(m_hnorm <= MaxEntropy)) { daySkip("entropy", "Hnorm(" + _Ps02Rules.Num(m_hnorm) + ") > MaxEntropy(" + _Ps02Rules.Num(MaxEntropy) + ")"); return; }
			m_setupOk = true;
			if (journalOn()) trace(ETraceLevel.Journal, ID + " DAY " + d + " W(" + _Ps02Rules.Num(m_w) + ") vah(" + _Ps02Rules.Num(m_vah) + ") val(" + _Ps02Rules.Num(m_val)
				+ ") poc(" + _Ps02Rules.Num(m_poc) + ") V(" + vText() + ") Hnorm(" + _Ps02Rules.Num(m_hnorm) + ") Q1(" + _Ps02Rules.Num(m_q1) + ")");
		}

		/// <summary>A calendar coverage gap does not stop trading (owner 2026-12-03, allowPartialCoverage): one Warning per day names the kinds
		/// with no coverage, so the tier-1 blackout is known to be blind to them.</summary>
		private void coverageWarn(DateTime day)
		{
			if (!traceOn(ETraceLevel.Warning)) return;
			_EventCalendar ev = null;
			try { ev = EventCalendar; } catch (Exception) { }
			if (ev == null || !ev.NoCoverage(day, EEventClassMask.Macro)) return;
			var kinds = new List<string>();
			var tier1 = new List<string>();
			foreach (EEventKind k in EventRules.TableKinds)
				if (ev.Coverage(k, day) == EEventCoverage.Unknown) { kinds.Add(k.ToString()); if (EventRules.DefaultTier(k) == EEventTier.T1) tier1.Add(k.ToString()); }
			trace(ETraceLevel.Warning, ID + " Warning: event calendar coverage gap on " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " kinds(" + (kinds.Count > 0 ? string.Join(",", kinds.ToArray()) : "engine disabled or table missing")
				+ ") tier1Blind(" + (tier1.Count > 0 ? string.Join(",", tier1.ToArray()) : "none") + "): trading allowed, the tier-1 blackout cannot see the missing releases");
		}

		/// <summary>Diagnostic for no-balance: the value-area overlap (share of the narrower area) of each consecutive pair of the last n completed Own RTH profiles, oldest pair first.</summary>
		private string overlapText(int n)
		{
			List<VpExtra> s = OwnCompletedProfiles(n);
			if (s == null || s.Count < 2) return "n/a";
			var hi = new List<double>(); var lo = new List<double>();
			for (int i = s.Count - 1; i >= 0; i--) { hi.Add(s[i].vah); lo.Add(s[i].val); }
			var parts = new List<string>();
			foreach (double f in _Ps02Rules.VaOverlaps(hi, lo)) parts.Add(_Ps02Rules.Num(Math.Round(f * 100.0, 1)) + "%");
			return string.Join(" ", parts.ToArray());
		}

		private double equityNow()
		{
			try { return equityBase(); } catch (Exception) { return double.NaN; }   // journal only; the sizer reads pm.book in Portfolio Trader
		}

		private string vText() { return m_v.HasValue ? m_v.Value.ToString(CultureInfo.InvariantCulture) : "NaN"; }

		/// <summary>A2-41 Q1 input: total volume of the n completed RTH sessions.</summary>
		private double balanceVolume(int n)
		{
			List<VpExtra> s = OwnCompletedProfiles(n);
			if (s == null || s.Count < n) return double.NaN;
			double v = 0;
			foreach (VpExtra e in s) foreach (LevelVol l in e.levels) v += l.total;
			return v;
		}

		private void daySkip(string reason, string detail)
		{
			m_setupOk = false;
			skip(reason, detail);
		}

		/// <summary>"PS-02 SKIP reason: detail" (Journal) plus the base skip tally. Callers log a reason at most once per day.</summary>
		private void skip(string reason, string detail)
		{
			if (journalOn()) trace(ETraceLevel.Journal, ID + " SKIP " + reason + ": " + detail);
			noteSkip(ID + " " + reason);
		}

		// ---- entry (sections 4 and 5a) ----

		private void evaluateEntry(DateTime day, double tick)
		{
			if (m_done || !m_setupOk) return;
			IInstrument s = Sig;
			if (!isRthBar(s.Time[0])) { m_upCount = m_dnCount = 0; return; }   // RTH 5m closes only (Own RTH value)
			double c = s.Close[0];
			double atr5 = averageTrueRange(s, 14);
			double dL = _Ps02Rules.Delta(tick, atr5, DeltaMinTicksLong), dS = _Ps02Rules.Delta(tick, atr5, DeltaMinTicksShort);
			m_upCount = _Ps02Rules.AcceptStep(m_upCount, +1, c, m_vah, m_val, dL);
			m_dnCount = _Ps02Rules.AcceptStep(m_dnCount, -1, c, m_vah, m_val, dS);
			int side = 0;
			if (ControlMode == EControlMode.RandomEntry) { if (controlRandomEntry() && m_v.HasValue && m_v.Value != 0) side = m_v.Value > 0 ? +1 : -1; }
			else if (m_upCount >= AcceptClosesLong) side = +1;
			else if (m_dnCount >= AcceptClosesShort) side = -1;
			if (m_delayLeft > 0) { m_delayLeft--; if (m_delayLeft > 0) return; side = m_delaySide; }
			if (side == 0) return;
			TimeSpan et = ToEastern(s.Time[0]).TimeOfDay;
			if ((int)et.TotalMinutes < _Ps02Rules.Minutes(EntryStartHHMM)) return;   // before the window: the counters keep running
			double delta = side > 0 ? dL : dS;
			int accept = side > 0 ? m_upCount : m_dnCount;
			var ctx = setupContext(side, delta, accept, c);
			// Direction filter (section 4 item 5): not an attempt; logged once per side per day.
			bool aligned = m_v.HasValue && (side > 0 ? m_v.Value >= 1 : m_v.Value <= -1);
			if (!aligned)
			{
				bool logged = side > 0 ? m_vAgainstLongLogged : m_vAgainstShortLogged;
				if (!logged)
				{
					if (side > 0) m_vAgainstLongLogged = true; else m_vAgainstShortLogged = true;
					skip("v-against", "side(" + side + ") V(" + vText() + ")");
					signal(side, c, double.NaN, ctx, false);
				}
				return;
			}
			if (!_Ps02Rules.InWindow(et, EntryStartHHMM, EntryEndHHMM))
			{
				m_done = true;
				skip("outside-window", "side(" + side + ") signal close " + et.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET after EntryEndHHMM(" + EntryEndHHMM + ")");
				signal(side, c, double.NaN, ctx, false);
				return;
			}
			if (EventBlackout) { if (!m_blackoutLogged) { m_blackoutLogged = true; skip("event-blackout", "side(" + side + ") tier-1 blackout -2/+10 at the signal bar"); } return; }
			if (newsWindow()) { if (!m_newsLogged) { m_newsLogged = true; skip("news-window", "side(" + side + ") minutesTo(" + _Ps02Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + ")"); } return; }
			if (ControlMode == EControlMode.DelayEntryBars && m_delayLeft < 0 && controlAdjustDelayBars() > 0) { m_delayLeft = controlAdjustDelayBars(); m_delaySide = side; return; }
			m_done = true;   // one attempt per day for both sides, whatever the outcome below
			if (journalOn()) trace(ETraceLevel.Journal, ID + " SETUP " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " side(" + side + ") " + ctxText(ctx));
			bool book = Variant == EVariant.BookSpec;
			double stopW = book ? BookSpecStopW : side > 0 ? StopWidthWLong : StopWidthWShort;
			bool lng = side > 0;   // GX spec rev 1.4 §4.14.4 steps 2-3 (the entry is the signal close, a bar price on the grid): the structural and the widened stop away from it
			double structural = roundPx(EPriceRole.Stop, lng, _Ps02Rules.StructuralStop(side, m_vah, m_val, stopW));
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, lng, _Ps02Rules.Widen(c, structural, m_floorTicks * tick));
			if (book)
			{
				double atrD = double.NaN;
				try { if (DailyContext != null) atrD = DailyContext.Atr20d; } catch (Exception) { }
				string why = _Ps02Rules.BookSpecSkip(stopW * m_w, atr5, tick, atrD);
				if (why != null)
				{
					skip(why, "side(" + side + ") 0.30W(" + _Ps02Rules.Num(stopW * m_w) + ") ATR5(" + _Ps02Rules.Num(atr5) + ") Atr20d(" + _Ps02Rules.Num(atrD) + ")");
					signal(side, c, widened, ctx, false);
					return;
				}
			}
			if (AcceptFlowCheck)
			{
				double devPoc, share; flowValues(side, out devPoc, out share);
				if (!_Ps02Rules.FlowOk(side, devPoc, m_poc, share, side > 0 ? VolBeyondPctLong : VolBeyondPctShort))
				{
					skip("accept-flow", "side(" + side + ") devPoc(" + _Ps02Rules.Num(devPoc) + ") compPoc(" + _Ps02Rules.Num(m_poc) + ") volBeyondPct(" + _Ps02Rules.Num(share) + ")");
					signal(side, c, widened, ctx, false);
					return;
				}
			}
			if (Side == ESide.LongOnly && side < 0 || Side == ESide.ShortOnly && side > 0) { skip("side-off", "Side(" + Side + ") side(" + side + ")"); signal(side, c, widened, ctx, false); return; }
			// #159 / T-SR2 (S7): the shared sizer, q = min(qA, qR, qV) with RiskFractionPct as RiskPct (percent of equity, percent risk and
			// percent of volume only: the owner's rule). qR uses the widened stop, the stop the order carries. It arms M-PORT on the chart's
			// equity or the Portfolio book (pm.book). A 0 logs the rate-limited "size 0 (<cap>)" skip; the journal line below adds PS-02's values.
			// GX spec rev 1.4 §4.14.4 step 4: StopOk on the rounded structural and the rounded widened stop before proposeSize
			if (!_Ps02Rules.StopOk(side, c, structural, tick) || !_Ps02Rules.StopOk(side, c, widened, tick))
			{
				double bpvS = 0; try { bpvS = Bars.Info.BigPointValue; } catch (Exception) { }
				skip("stop-beyond-entry", "side(" + side + ") entry(" + _Ps02Rules.Num(c) + ") structuralStop(" + _Ps02Rules.Num(structural) + ") widenedStop(" + _Ps02Rules.Num(widened) + ") not at least 1 tick beyond the entry"
					+ ((!(double.IsNaN(widened) || double.IsInfinity(widened)) && side * (c - widened) > 0) ? " risk$/ct(" + _Ps02Rules.Num(Math.Abs(c - widened) * bpvS) + ")" : (!(double.IsNaN(structural) || double.IsInfinity(structural)) && side * (c - structural) > 0) ? " risk$/ct(" + _Ps02Rules.Num(Math.Abs(c - structural) * bpvS) + ")" : (double.IsNaN(widened) || double.IsInfinity(widened)) && (double.IsNaN(structural) || double.IsInfinity(structural)) ? " risk$/ct(n/a: no stop)" : " risk$/ct(n/a: stop on the wrong side of the entry)"));
				signal(side, c, widened, ctx, false);
				return;
			}
			int q = proposeSize(side, c, structural, widened);
			if (q < 1)
			{
				if (journalOn()) trace(ETraceLevel.Journal, ID + " SKIP " + SizeZeroReason + ": side(" + side + ") entry(" + _Ps02Rules.Num(c) + ") widenedStop(" + _Ps02Rules.Num(widened) + ") riskPerContract($" + _Ps02Rules.Num(Math.Abs(c - widened) * Bars.Info.BigPointValue)
					+ ") equity($" + _Ps02Rules.Num(equityNow()) + ") RiskFractionPct(" + _Ps02Rules.Num(RiskFractionPct) + ")");
				signal(side, c, widened, ctx, false);
				return;
			}
			double t1Orig = roundPx(EPriceRole.Target, lng, _Ps02Rules.T1Level(side, m_vah, m_val, side > 0 ? TargetWLong : TargetWShort));   // GX spec rev 1.4 §4.14.4 step 5: targets away from the entry
			// Spec 01 rev 1.7 (owner 2026-12-13): a planned T1 that is not beyond the planned entry is moved to MinT1RMultiple x R past it (R = planned entry to the widened stop).
			// The adjusted T1 is the T1 everywhere (runner destination, GX plan, ARM line, journal), so Prog 7.2a T1-SKIPPED only fires if the fill is at or beyond the adjusted T1.
			double minT1R = side > 0 ? MinT1RMultipleLong : MinT1RMultipleShort;
			bool t1Adjusted;
			double t1 = roundPx(EPriceRole.Target, lng, _Ps02Rules.PlanT1(side, c, widened, t1Orig, minT1R, tick, out t1Adjusted));
			double dest = double.NaN;
			if (RunnerTarget == ERunnerTarget.NearestDestination)
			{
				dest = roundPx(EPriceRole.Target, lng, _Ps02Rules.NearestDestination(side, t1, destinations(side), tick, DestOffsetTicks));   // NaN (no destination) stays NaN
				if (double.IsNaN(dest) && traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, ID + " Info: no runner destination beyond T1(" + _Ps02Rules.Num(t1) + "): trail only");
			}
			if (!hostGate(side > 0)) { signal(side, c, widened, ctx, false); return; }
			configureGx(side, c, t1, dest, q);
			ExitMarket mkt = new ExitMarket();
			mkt.Tick = tick; mkt.FloorTicks = m_floorTicks;
			try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			mkt.EntryStop = structural; mkt.SignalLow = s.Low[0]; mkt.SignalHigh = s.High[0];
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes();
			string name = side > 0 ? "PS02LE" : "PS02SE";
			double gxStop = exitPlan(side > 0, c, structural, q, mkt, name);
			if (double.IsNaN(gxStop)) { skip("plan-rejected", "side(" + side + ") GX exitPlan rejected the plan"); signal(side, c, widened, ctx, false); return; }
			if (t1Adjusted && traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, ID + " Info: " + _Ps02Rules.T1AdjustedText(side, t1Orig, t1, c, gxStop, minT1R));
			ctx["t1"] = _Ps02Rules.Num(t1); ctx["dest"] = _Ps02Rules.Num(dest); ctx["variant"] = Variant.ToString();
			if (journalOn()) journalArm(name, c, gxStop, t1, ctx);
			signal(side, c, gxStop, ctx, true);
			if (journalOn()) trace(ETraceLevel.Journal, ID + " ARM side(" + side + ") entry(" + _Ps02Rules.Num(c) + ") stop(" + _Ps02Rules.Num(structural) + ") widenedStop(" + _Ps02Rules.Num(gxStop)
				+ ") target(" + _Ps02Rules.Num(t1) + ") dest(" + _Ps02Rules.Num(dest) + ") qty(" + q + ") equity(" + _Ps02Rules.Num(equityNow()) + ") riskPct(" + _Ps02Rules.Num(RiskFractionPct) + ") t1Qty(" + _Ps02Rules.T1Quantity(q, SingleLotMode == ESingleLotMode.ExitAtT1) + ") R$(" + _Ps02Rules.Num(q * Math.Abs(c - gxStop) * Bars.Info.BigPointValue) + ")"
				+ " floorTicks(" + m_floorTicks + ") floorWidened(" + (Math.Abs(c - gxStop) > Math.Abs(c - structural) + 1e-9 ? "yes" : "no") + ")");   // journal only; floorWidened = the sent stop is farther from the entry than the structural stop
			m_side = side; m_delta = delta; m_entryPlan = c; m_widened = gxStop; m_t1 = t1; m_dest = dest; m_tradeQty = q; m_sigTime = s.Time[0];
			m_oneR = Math.Abs(c - gxStop);
			GxTrailLow = double.NegativeInfinity; GxTrailHigh = double.PositiveInfinity;   // no BarExtreme move until a structural level exists
			m_armedEntry = true; m_entrySentBar = Bars.CurrentBar;
			if (side > 0) { if (hostGate(true)) m_le.Send(q); }
			else { if (hostGate(false)) m_se.Send(q); }
		}

		/// <summary>GX for this trade (spec 01 section 5): ScaleOutThenRunner, T1 at 50% (points from the planned entry); the trail is
		/// BarExtreme on host levels (EX-05 pivots, or the BookSpec 30m rule); break-even after T1 in BookSpec only; date-aware flat-by; news exit.</summary>
		private void configureGx(int side, double entry, double t1, double dest, int q)
		{
			bool book = Variant == EVariant.BookSpec;
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = ETargetMode.ScaleOutThenRunner;
			GxConfig.T1Mode = ET1Mode.Trigger;
			GxConfig.T1Unit = ETriggerUnit.Points;
			GxConfig.T1Value = Math.Abs(t1 - entry);
			GxConfig.T1ScalePct = 0.5;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			GxConfig.FinalTargetValue = double.IsNaN(dest) ? 0 : Math.Abs(dest - entry);
			GxConfig.SingleLotMode = SingleLotMode;
			GxConfig.BreakEven = book ? EBreakEven.AfterT1 : EBreakEven.Off;
			GxConfig.BreakEvenOffsetTicks = 0;
			GxConfig.TrailMode = ETrailMode.BarExtreme;
			GxConfig.TrailStart = q == 1 && SingleLotMode == ESingleLotMode.RunnerOnly ? ETrailStart.Immediately : ETrailStart.AfterT1;
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = flatByExchangeHhmm(FlatHHMM);
			GxConfig.MaxHoldDays = 0; GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;
			GxConfig.NewsExitMinutes = NewsExitMinutes > 0 ? NewsExitMinutes : 0;
			GxConfig.ExitControl = EExitControl.None;
		}

		/// <summary>M-INSTR 9.1 / Prog 9 item 1 + T-C2 (#216, Ettienne 2026-12-15: Error plus exception everywhere): the profile cost floor through the shared
		/// optionalCostFloor(1) (Ettienne 2026-12-20, all signals; was requireCostFloor(1), #216): a symbol with no cost row at all logs one startup
		/// Warning and gets no floor (0: the stop is not widened); a known floor is used as before; a symbol that has a cost row but an unknown floor,
		/// or no profile, still goes through requireCostFloor (Error + throw unknown-field:cost). No fallback floor. Resolved once per run.</summary>
		private void ensureFloor()
		{
			if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }
		}

		private List<double> destinations(int side)
		{
			var c = new List<double>(side > 0 ? m_hvnLow : m_hvnHigh);   // the near edge of the next composite HVN beyond T1
			try { foreach (VpExtra e in NakedPocs(1)) if (e != null && e.poc > 0 && !e.crossesRoll) c.Add(e.poc); } catch (Exception) { }
			return c;
		}

		private void flowValues(int side, out double devPoc, out double sharePct)
		{
			devPoc = double.NaN; sharePct = double.NaN;
			VpExtra dev = null;
			try { dev = DevelopingExtra(1); } catch (Exception) { }
			if (dev == null) return;
			devPoc = dev.poc;
			double all = 0, beyond = 0;
			foreach (LevelVol l in dev.levels) { all += l.total; if (side > 0 ? l.price > m_vah : l.price < m_val) beyond += l.total; }
			sharePct = all > 0 ? beyond / all : double.NaN;   // fraction, 0 to 1
		}

		private Dictionary<string, string> setupContext(int side, double delta, int accept, double close)
		{
			double devPoc, share; flowValues(side, out devPoc, out share);
			double edge = side > 0 ? m_vah : m_val;
			var ctx = new Dictionary<string, string>();
			ctx["W"] = _Ps02Rules.Num(m_w); ctx["vah"] = _Ps02Rules.Num(m_vah); ctx["val"] = _Ps02Rules.Num(m_val);
			ctx["V"] = vText(); ctx["Hnorm"] = _Ps02Rules.Num(m_hnorm); ctx["delta"] = _Ps02Rules.Num(delta);
			ctx["acceptCount"] = accept.ToString(CultureInfo.InvariantCulture);
			ctx["lvnBeyond"] = _Ps02Rules.NodeBeyond(side, edge, m_w, m_lvnPeaks) ? "1" : "0";
			ctx["hvnBeyond"] = _Ps02Rules.NodeBeyond(side, edge, m_w, m_hvnPeaks) ? "1" : "0";
			ctx["devPocVsCompPoc"] = _Ps02Rules.Num(double.IsNaN(devPoc) ? double.NaN : devPoc - m_poc);
			ctx["volBeyondPct"] = _Ps02Rules.Num(share);
			ctx["Q1"] = _Ps02Rules.Num(m_q1);
			ctx["close"] = _Ps02Rules.Num(close);
			return ctx;
		}

		private static string ctxText(Dictionary<string, string> ctx)
		{
			var parts = new List<string>();
			foreach (var kv in ctx) parts.Add(kv.Key + "(" + kv.Value + ")");
			return string.Join(" ", parts.ToArray());
		}

		private void signal(int side, double price, double stop, Dictionary<string, string> ctx, bool taken)
		{
			logSignal("PS02", side, price, double.IsNaN(stop) ? price : stop, ctx, taken);
		}

		private int barMinutes()
		{
			try { if (Bars.Info.Resolution.Type == EResolution.Minute && Bars.Info.Resolution.Size > 0) return (int)Bars.Info.Resolution.Size; } catch (Exception) { }
			return 1;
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
			return !double.IsNaN(m) && m > 0 && m < NewsExitMinutes + barMinutes();
		}

		// ---- position (section 5) ----

		private void onFill(int pos)
		{
			m_inTrade = true; m_armedEntry = false;
			if (m_side == 0) m_side = pos > 0 ? +1 : -1;
			m_fill = StrategyInfo.AvgEntryPrice;
			m_mfe = 0; m_mae = 0; m_failCount = 0;
			m_netAtEntry = NetProfit;
			if (double.IsNaN(GxTrailLow)) { GxTrailLow = double.NegativeInfinity; GxTrailHigh = double.PositiveInfinity; }
		}

		/// <summary>Before exitBar: excursions, the failed-break counter (section 5 EX-10), and the runner trail level (EX-05 or BookSpec).</summary>
		private void manage(bool sig, double tick)
		{
			double hi = Bars.High[0], lo = Bars.Low[0];
			if (m_side > 0) { m_mfe = Math.Max(m_mfe, hi - m_fill); m_mae = Math.Max(m_mae, m_fill - lo); }
			else { m_mfe = Math.Max(m_mfe, m_fill - lo); m_mae = Math.Max(m_mae, hi - m_fill); }
			if (!sig) return;
			IInstrument s = Sig;
			double c = s.Close[0];
			DateTime entryBarClose = m_sigTime.AddMinutes(5);   // the 5m bar the entry filled in
			if (FailedBreakExit && s.Time[0] >= entryBarClose)
			{
				m_failCount = _Ps02Rules.FailStep(m_failCount, m_side, c, m_vah, m_val, m_delta);
				if (m_failCount >= (m_side > 0 ? FailClosesLong : FailClosesShort)) GxInvalidate = true;
			}
			if (Variant == EVariant.BookSpec)
			{
				bool close30 = _Ps02Rules.ThirtyMinuteClose(s.Time[0]) && s.Time[0] >= entryBarClose;
				if (close30) m_extreme30 = double.IsNaN(m_extreme30) ? c : m_side > 0 ? Math.Max(m_extreme30, c) : Math.Min(m_extreme30, c);
				if (m_runner && close30 && _Ps02Rules.BookSpecBackInside(m_side, c, m_vah, m_val)) GxInvalidate = true;
				if (m_runner && !double.IsNaN(m_extreme30))
				{
					m_trailLevel = _Ps02Rules.BookSpecTrail(m_side, m_extreme30, m_w);
					setTrail(m_side > 0 ? m_trailLevel + tick : m_trailLevel - tick, "bookspec-30m");   // GX BarExtreme moves one tick past the level
				}
				return;
			}
			_PriceActionEngine pa = null;
			try { pa = PriceActionEngine; } catch (Exception) { }
			if (!m_runner || pa == null || !pa.IsWarm) return;   // EX-05 applies after T1 (or T1-SKIPPED / RunnerOnly): pivots confirmed from then on
			_Pivot pv = m_side > 0 ? (pa.NewPivotLow ? pa.LastLow(0) : null) : (pa.NewPivotHigh ? pa.LastHigh(0) : null);
			if (pv == null) return;
			EPs02PivotLabel k = pv.label == EPivotLabel.HL ? EPs02PivotLabel.HL : pv.label == EPivotLabel.LH ? EPs02PivotLabel.LH : EPs02PivotLabel.Other;
			if (!_Ps02Rules.Ex05Pivot(m_side, !pv.isHigh, k, pv.extremeTime, entryBarClose)) return;
			m_trailLevel = pv.price;
			setTrail(pv.price, "ex05-" + (m_side > 0 ? "HL" : "LH"));
		}

		private void setTrail(double level, string basis)
		{
			m_trailBasis = basis;
			if (m_side > 0) { GxTrailLow = level; GxTrailHigh = double.PositiveInfinity; }
			else { GxTrailHigh = level; GxTrailLow = double.NegativeInfinity; }
		}

		/// <summary>After exitBar: cache the GX position (it is not readable once flat) and write the T1 / BE / TRAIL journal lines.</summary>
		private void afterExitBar()
		{
			ExitPosition p = GxPosition;
			if (p == null) return;
			m_t1Filled = p.T1Filled; m_t1Skipped = p.T1Skipped; m_runner = p.T1Filled || p.T1Skipped || p.TrailOn;
			if (p.InitialRPrice > 0) m_oneR = p.InitialRPrice;
			if (p.Qty > 0) m_tradeQty = p.Qty;
			if (!journalOn()) return;
			if (!m_t1Logged && p.T1Filled) { m_t1Logged = true; trace(ETraceLevel.Journal, ID + " T1 side(" + m_side + ") qty(" + p.T1Qty + ") px(" + _Ps02Rules.Num(p.T1Level) + ")"); }
			if (!m_beLogged && p.BeDone) { m_beLogged = true; trace(ETraceLevel.Journal, ID + " BE side(" + m_side + ") stop(" + _Ps02Rules.Num(p.Stop) + ")"); }
			if (p.TrailOn && m_trailBasis.Length > 0 && !double.IsNaN(m_lastStopLogged) && p.Stop != m_lastStopLogged)
				trace(ETraceLevel.Journal, ID + " TRAIL side(" + m_side + ") stop(" + _Ps02Rules.Num(p.Stop) + ") basis(" + m_trailBasis + " " + _Ps02Rules.Num(m_trailLevel) + ")");
			m_lastStopLogged = p.Stop;
		}

		private void onFlat()
		{
			string reason = GxLastCloseReason ?? "";
			string r = reason == "INVALIDATE" ? "INVALIDATION" : reason;
			if (r == "INVALIDATION" && Variant == EVariant.BookSpec && m_runner && !(m_failCount >= (m_side > 0 ? FailClosesLong : FailClosesShort))) r = "BOOKSPEC-30M-INSIDE";
			if (string.IsNullOrEmpty(r)) r = Environment.ApplicationCode == EApplicationCode.Portfolio ? "MM" : "UNKNOWN";
			double pnl = NetProfit - m_netAtEntry;
			double rDollars = m_oneR * Bars.Info.BigPointValue * Math.Max(1, m_tradeQty);
			double px = lastExitPrice();
			if (r == "NEWS" && journalOn())
				trace(ETraceLevel.Journal, ID + " NEWS-EXIT t(" + Bars.Time[0].ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ") lead(" + NewsExitMinutes + ") pos(" + m_side + ") px(" + _Ps02Rules.Num(px) + ")");
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Ps02Rules.Num(px) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") t1Filled(" + (m_t1Filled ? 1 : 0) + ") t1Skipped(" + (m_t1Skipped ? 1 : 0) + ")");
			resetTrade();
		}

		private void noteDenied()
		{
			m_armedEntry = false;
			if (Environment.ApplicationCode == EApplicationCode.Portfolio) skip("mm-denied", "entry sent on bar " + m_entrySentBar + " did not fill (inferred)");
			resetTrade();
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

		private void logCfg()
		{
			m_cfgLogged = true;
			ensureFloor();   // T-C2: the CFG line reports the floor; an unknown floor throws here, on the first closed bar
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " variant(" + Variant + ") side(" + Side + ") policy(" + AcceptancePolicy + ") maxTradePct(" + _Ps02Rules.Num(MaxSingleTradeNetProfitPct)
				+ ") outlierPct(" + _Ps02Rules.Num(OutlierRemovalPct) + ") costFloor(on) floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ") evtCoverage(" + (EventConfig.allowPartialCoverage ? "partial" : "strict")
				+ ") newsExitMin(" + (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off") + ") holdoutCut(2025-01-01) holdoutMonths(n/a) detail(" + (m_sig == 1 ? "5m" : "1m")
				+ ") signal(Data" + m_sig + " 5m) sizing(sizer " + SizingMode + " risk " + _Ps02Rules.Num(RiskFractionPct * 100) + "% of equity, allocation and ADV caps: see SIZE Info config) trail(" + (Variant == EVariant.BookSpec ? "bookspec-30m" : "ex05-pivot") + ") runner(" + RunnerTarget + ") singleLot(" + SingleLotMode + ") failedBreak(" + (FailedBreakExit ? FailClosesLong + "/" + FailClosesShort : "off")
				+ ") entropy(" + (EntropyFilter ? "on" : "off") + ") flow(" + (AcceptFlowCheck ? "on" : "off") + ") control(" + ControlArm + ")");
		}

		// Coder 2026-11-22 (Analyst native retest of #152): no entry on or after the flat-by cutoff bar (session end minus 5 minutes,
		// early-close aware) until 18:00 ET, and none in the last NoEntryMinutesBeforeFlat minutes (owner 22:50 CT). An earlier FlatHHMM
		// moves the same window earlier.
		private bool entryCutoff()
		{
			bool open = !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat);   // #146 date-aware cutoff
			if (open && etToExchangeHhmm(FlatHHMM) != gxRegularFlatByHhmm()) open = !gxPastFlatCutoff(etToExchangeHhmm(FlatHHMM), NoEntryMinutesBeforeFlat);
			if (GxConfig.SessionExit == ESessionExit.HoldOvernight || open) return false;
			DateTime day = GlobexDate(Bars.Time[0]);
			if (day != m_cutoffLogDay) { m_cutoffLogDay = day; if (journalOn()) trace(ETraceLevel.Journal, "entry blocked: " + gxEntryCutoffNote(flatByExchangeHhmm(FlatHHMM), NoEntryMinutesBeforeFlat)); }
			noteSkip("entry window (flat-by)");
			return true;
		}

		/// <summary>The spec has no other entry gate; this keeps the shared flat-by entry cutoff in front of every entry Send.</summary>
		private bool hostGate(bool buy)
		{
			if (entryCutoff()) return false;
			return true;
		}
	}
}
#endif
