// ## 1. Identity
// Catalogue ID: VW-01
// ID mapping: VW-01 -> _VW_01_TrendDayFirst.Strategy.CS (class _VW_01_TrendDayFirst).
// Name: VW-01 trend-day first VWAP pullback
// Header version: 2
// Rules version: spec 03 rev 1.8 (full-spec GX-5 rebuild; shared rules programme overview rev 1.16).
// Study class: _VW_01_TrendDayFirst
// File: sandbox/_VW_01_TrendDayFirst.Strategy.CS
// Stage: sandbox
// Owner approval: Approved for Batch 1 full-spec rebuild; SHORT SIDE UNCONFIRMED — testing must confirm short-side trades (Prog §7.9 item 11)
//
// ## 2. Provenance
// Source: specs/strategies/03-vw-01-trend-day-vwap-pullback.md (rev 1.8), specs/strategies/00-programme-overview.md (rev 1.16), Keller B1 Ch 4.3 VWAP Setup 1 (Kindle Loc ~1307-1358), Dale VP Setup #2 cross-reference (pp. 81-89, 98/100).
// Taken from the source: trend-day classifier (one-sided VWAP since 09:45 ET, 30-min VWAP slope > 0.15 ATR5/bar, developing RTH POC migration >= 0.5 ATR5), first/second VWAP touch episode with LVN skip, confirmed PRICEACTION 5m HL/LH stop entry, farther-of-1-sigma-or-pivot stop floored to M-INSTR cost floor, half-at-session-extreme + EX-04 VWAP runner trail, accept-across-VWAP invalidation & declassification, optional OnNewPullback adds, news blackout and NewsExitMinutes.
// Research assumption: SHORT SIDE UNCONFIRMED — testing must confirm short-side trades (Prog §7.9 item 11). Own-mirror short rules are accepted pending 20-trade short review. RTH local VWAP accumulator (VwapAnchor = RthLocal), touch band 0.25 sigma, stop 1.0 sigma, 6-bar episode limit, 2-close >= median-volume accept-across rule, half-and-trail split, and Trail-mode +1R activation are PROPOSED items per spec 03 §14.
//
// ## 3. Hypothesis
// Mechanism: On a classified trend day, session VWAP is the benchmark execution algorithms are measured against; behind-schedule institutional flow executes at or near VWAP and counter-trend fades cover there, while a pullback that accepts across VWAP with volume signals the day changing type.
// Link: specs/strategies/03-vw-01-trend-day-vwap-pullback.md.
//
// ## 4. Trade walkthrough
// Trigger: From ClassifyHHMM (default 10:30 ET), classify a trend-up (or trend-down) day when <= MaxClosesThroughVwap 5m closes since 09:45 ET crossed VWAP, 30m VWAP slope exceeds SlopeAtrPerBar x ATR5, and developing RTH POC migrated >= PocMigrationAtr x ATR5 from IB completion (10:30 ET). After classification, a 5m bar touching VWAP +/- TouchBandSigma x sigma starts a touch episode (LVN-skipped if LvnSkip and VWAP sits in a developing RTH LVN). Within an allowed episode (TouchMode), a confirmed PRICEACTION layer-0 HL (long) or LH (short) arms a stop order VW01LE (confirming high + 1 tick) or VW01SE (confirming low - 1 tick).
// Management: Initial stop = farther of (VWAP -/+ StopSigma x sigma) and (HL - 1 tick / LH + 1 tick), widened to optionalCostFloor(1). Shared #159 three-cap sizer (or FixedContracts in mechanics mode). Optional OnNewPullback adds (default None) after T1 with open-risk check and M-PORT portfolioArmAdd.
// Exit: Embedded GX. TargetMode = SessionHigh exits floor(q/2) at the frozen RTH session extreme (VW01LT1/VW01ST1) and trails the runner on RTH VWAP -/+ TrailOffsetTicks (EX-04); if T1 is already passed at entry/fill, T1 is skipped and the whole position trails with VW01 Info: T1-SKIPPED. TargetMode = Trail trails the whole position after +1R. AcceptAcrossExit flattens and declassifies the day on AcceptAcrossCloses consecutive 5m closes across VWAP with >= median RTH volume. FlatBy 15:55 ET (early-close aware); optional NewsExitMinutes.
//
// ## 5. Timing
// Signal evaluated: closed 5-minute signal bars (Data1 if 5-minute, else Data2 5-minute); pending stops re-sent and GX managed on every closed Data1 bar.
// Order sent: buy-stop VW01LE / sell-short-stop VW01SE; optional add stops VW01LA1..2 / VW01SA1..2; GX stop, T1 limit, and market exits.
// Can fill: next bar or later for resting stops/limits. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one direction (no reversals). Adds only when AddMode = OnNewPullback (default None).
// Re-entry: one trade per day across all TouchMode values; FirstOrSecond moves to episode 2 only if episode 1 produced no fill.
// Same session after a stop: no new entry that session.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES, @NQ; @CL/@GC later. No symbol is hard-coded.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 5-minute (or Data1 = 1-minute + Data2 = 5-minute), dxFeed continuous unadjusted, 24h Globex template.
// Data1: 5-minute (or 1-minute detail series). Tests use data through 2024-12-31 only.
// Data2: 5-minute signal series when Data1 is 1-minute; or 1-day series for AdvDataStream when Data1 is 5-minute.
// Further series: 1-day series on AdvDataStream (Data2 or Data3) required when SizingMode = ThreeCap.
// Warmup: 20 sessions (ATR5, M-DAILY Atr20d, and engines).
//
// ## 9. Entry and filters
// All of these must be true: classified trend day (not declassified), allowed touch episode (not LVN-skipped), confirmed PRICEACTION HL/LH, Side allows direction, inside RTH before EntryEndHHMM and before flat-by cutoff minus NoEntryMinutesBeforeFlat, not a roll-window day, not in EventBlackout (-2/+10 min tier-1) or NewsExitMinutes window, valid stop, and shared sizer q >= 1.
// Skip when: roll-window, declassified, no-trend-day (NOCLASS at EntryEndHHMM), lvn-touch, episode-failed, episode-timeout, side-off, event-blackout, news-window, after-cutoff, invalid-stop, size 0 (sizer), add-risk.
// Entry cutoff: no new entry after EntryEndHHMM (default 15:30 ET) or within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff (early closes included).
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = min(qA, qR, qV) (programme overview §7.8.1), or FixedContracts in mechanics mode. No arbitrary position-size cap.
// Risk limit: qR keeps q x widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a rate-limited "size 0 (<cap>)" line.
// Size is never shrunk to fit a stop: yes. Cost floor: optionalCostFloor(1) resolved once at startup — a symbol with no cost row logs one Warning at startup and no cost floor applies, so the stop distance is unchanged (Ettienne 2026-12-20); symbols with a cost row enforce the floor.
//
// ## 11. Orders, execution, and costs
// Entry order: VW01LE (Buy Stop) / VW01SE (SellShort Stop); adds VW01LA1, VW01LA2, VW01SA1, VW01SA2.
// Exit orders: embedded GX prefix VW01 (VW01LS/SS, VW01LT1/ST1, VW01LX/SX).
// Fill assumption: resting stop/limit orders; market exits fill next bar. IOG is off.
// Costs: MultiCharts commission and slippage. Stop distance is floored via optionalCostFloor(1) (no cost row logs one startup Warning and leaves the stop unchanged).
//
// ## 12. Trade management
// While open: embedded GX (exitBar), EX-04 VWAP trail via GxTrailLow/GxTrailHigh, AcceptAcrossExit via GxInvalidate, NewsExitMinutes via GxMinutesToNews, and optional OnNewPullback adds.
//
// ## 13. Exits
// Exit orders: embedded GX exitPlan and exitBar. Same-bar precedence: MM force-close -> stop -> T1 -> news exit -> FlatBy -> accept-across / VWAP-loss close -> trail update.
// Hard stop: farther of VWAP -/+ StopSigma x sigma and HL/LH -/+ 1 tick, widened to optionalCostFloor(1); frozen at entry.
// Target: TargetMode = SessionHigh scales floor(q/2) at frozen RTH session high (long) / low (short) and trails runner on VWAP; TargetMode = Trail trails whole position after +1R. T1-SKIPPED trails whole position if entry/fill is already at or beyond T1.
// Time exit: intraday FlatBy at FlatHHMM (default 15:55 ET, early-close aware). No overnight.
// Invalidation: AcceptAcrossExit — AcceptAcrossCloses consecutive 5m closes across VWAP with volume >= median 5m RTH volume so far today -> market exit (INVALIDATION) and session declassification.
//
// ## 14. Regimes
// Suitable: one-sided trend sessions with sustained VWAP slope and developing POC migration.
// Unsuitable: balanced/choppy sessions (repeated VWAP crossings), LVN vacuums, roll windows, tier-1 macro blackouts.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "VW").
// Engines enabled: F-DEV (DevelopingSource = Own, OwnProfileWindow = Rth), F-SESS (SessionStats), M-PA (PriceActionConfig on 5m signal stream), M-EVENT (EventConfig tier-1 blackout with partial coverage), M-INSTR (applyCostFloor, Table rolls), M-DAILY (NeedsDaily = true for Atr20d -> stopPctDailyAtr), embedded GX, shared #159 sizer.
// Engine settings enabled: set in Create/StartCalc. RollDetection = Table (the CME roll-date table from the Data1 profile, contract years 2000-2035, RollTableFromProfile; Off on a non-futures symbol). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: all signals and VWAP updates use closed bars only.
// Repaint: Not applicable (closed-bar pivots and closed-bar VWAP accumulator).
// Survivorship: Not applicable.
// Rolls: RollDetection = Table (CME roll-date table) on futures; roll days skipped.
// Data quality: Not yet verified natively on a chart.
// Other: SHORT SIDE UNCONFIRMED — testing must confirm short-side trades (Prog §7.9 item 11). Spec-vs-GX note: in TargetMode = Trail, GX ETrailStart.AtTrigger checks bar.Close >= entry + 1R (close-based per GX spec), whereas spec 03 §5/§5a writes high >= entry + 1R (short: low <= entry - 1R); shared _GenericExit is left untouched.
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below (spec 03 sections 6, 8.1 and 8.2). Enums are nested typed enums except ESingleLotMode, ESizingMode and EAddStopMode (shared). An invalid input logs Error and the run takes no trades.
// Fixed or research-tuned: ClassifyHHMM, TouchMode and TargetMode are research-tuned (the registered 2 x 2 x 2 sweep); the rest is fixed.
//
// Input: Side
// Purpose: direction filter
// Default: Both
// Units: ESide
// Range: Both, LongOnly, ShortOnly
// Effect: a switched-off side logs VW-01 SKIP side-off and logSignal(VW01, taken = false) and ends the day
// Interactions: one trade per day across both sides
// Fixed or research-tuned: fixed
//
// Input: ClassifyHHMM
// Purpose: earliest ET clock time at which a day may be classified as a trend day
// Default: 1030
// Units: ET HHMM
// Range: 0945..1500 valid clock (otherwise Error, no trades)
// Effect: earlier allows classification sooner inside Keller's 30-60 min window; later waits for more session structure
// Interactions: EntryEndHHMM, IB completion (10:30 ET)
// Fixed or research-tuned: research-tuned (registered sweep {1030, 1100})
//
// Input: TouchMode
// Purpose: which VWAP touch episode(s) after classification may be traded
// Default: FirstOrSecond
// Units: ETouchMode
// Range: FirstOrSecond, FirstOnly, SecondOnly
// Effect: FirstOrSecond trades episode 1, or episode 2 if episode 1 produced no fill; FirstOnly trades episode 1 only; SecondOnly trades episode 2 only (always max one trade per day)
// Interactions: LvnSkip (an LVN-skipped touch still counts as a used episode), EpisodeMaxBarsLong / EpisodeMaxBarsShort
// Fixed or research-tuned: research-tuned (registered sweep {FirstOrSecond, FirstOnly}; SecondOnly selectable)
//
// Input: LvnSkip
// Purpose: skip touch episodes where VWAP lies inside a developing RTH LVN node
// Default: true
// Units: bool
// Range: true, false
// Effect: true skips the episode with SKIP lvn-touch (counts as a used touch); false allows trading touches in LVNs
// Interactions: TouchMode, DevelopingExtra(1).lvns
// Fixed or research-tuned: fixed (Keller Ch 4.3)
//
// Input: AcceptAcrossExit
// Purpose: enable day-changes-type exit and session declassification when price accepts across VWAP
// Default: true
// Units: bool
// Range: true, false
// Effect: true exits open trades (INVALIDATION) and declassifies the day when AcceptAcrossCloses consecutive 5m closes cross VWAP with >= median RTH volume; false keeps classification sticky and disables accept-across invalidation
// Interactions: AcceptAcrossClosesLong / AcceptAcrossClosesShort
// Fixed or research-tuned: fixed (Keller Ch 4.3)
//
// Input: AcceptAcrossClosesLong / AcceptAcrossClosesShort
// Purpose: consecutive 5m closes across VWAP with >= median RTH volume needed to trigger accept-across exit and declassification
// Default: 2 / 2 (PROPOSED)
// Units: 5m closes
// Range: 1..4 (otherwise Error, no trades)
// Effect: smaller reacts faster to VWAP acceptance; larger tolerates deeper probes
// Interactions: AcceptAcrossExit
// Fixed or research-tuned: fixed (PROPOSED)
//
// Input: VwapAnchor
// Purpose: choose which VWAP and sigma series drive classification, touch episodes, stops, and EX-04 trailing
// Default: RthLocal (PROPOSED)
// Units: EVwapAnchor
// Range: RthLocal, ChartSession
// Effect: RthLocal uses the local RTH 09:30 ET accumulator on closed 5m bars; ChartSession uses the F-VWAP Session slot (for an RTH chart template)
// Interactions: logged in CFG line; control shadows always come from the RTH accumulator
// Fixed or research-tuned: fixed (PROPOSED)
//
// Input: TargetMode
// Purpose: target and runner structure
// Default: SessionHigh
// Units: ETargetMode
// Range: SessionHigh, Trail
// Effect: SessionHigh scales floor(q/2) at the frozen RTH session extreme and trails the runner on VWAP; Trail has no fixed target and trails the whole position after +1R
// Interactions: SingleLotMode, TrailOffsetTicksLong / TrailOffsetTicksShort, T1-SKIPPED
// Fixed or research-tuned: research-tuned (registered sweep {SessionHigh, Trail})
//
// Input: TouchBandSigmaLong / TouchBandSigmaShort
// Purpose: distance in sigma from VWAP that defines the touch zone
// Default: 0.25 / 0.25 (PROPOSED)
// Units: sigma
// Range: > 0 (otherwise Error, no trades)
// Effect: long episode starts when 5m low <= VWAP + TouchBandSigmaLong x sigma (short: high >= VWAP - TouchBandSigmaShort x sigma)
// Interactions: TouchMode, EpisodeMaxBarsLong / EpisodeMaxBarsShort
// Fixed or research-tuned: fixed (PROPOSED)
//
// Input: StopSigmaLong / StopSigmaShort
// Purpose: structural stop distance beyond VWAP in sigma (proxy for far-side value)
// Default: 1.0 / 1.0 (PROPOSED)
// Units: sigma
// Range: > 0 (otherwise Error, no trades)
// Effect: initial stop is the farther of VWAP -/+ StopSigma x sigma and HL/LH -/+ 1 tick, then floored; also defines episode failure (close beyond VWAP -/+ StopSigma x sigma)
// Interactions: optionalCostFloor(1), shared sizer qR
// Fixed or research-tuned: fixed (PROPOSED)
//
// Input: SlopeAtrPerBarLong / SlopeAtrPerBarShort
// Purpose: minimum 30-minute (6-bar) VWAP slope per 5m bar required to classify a trend day
// Default: 0.15 / 0.15
// Units: x ATR5 per 5m bar
// Range: > 0 (otherwise Error, no trades)
// Effect: higher requires a steeper VWAP trend before classification
// Interactions: ClassifyHHMM, PocMigrationAtrLong / PocMigrationAtrShort, MaxClosesThroughVwapLong / MaxClosesThroughVwapShort
// Fixed or research-tuned: fixed (Cat. §2.2)
//
// Input: PocMigrationAtrLong / PocMigrationAtrShort
// Purpose: minimum developing RTH POC migration from IB completion (10:30 ET) required to classify a trend day
// Default: 0.5 / 0.5
// Units: x ATR5
// Range: >= 0 (otherwise Error, no trades)
// Effect: higher requires stronger value migration before classification
// Interactions: ClassifyHHMM, SlopeAtrPerBarLong / SlopeAtrPerBarShort
// Fixed or research-tuned: fixed (Cat. §2.2)
//
// Input: MaxClosesThroughVwapLong / MaxClosesThroughVwapShort
// Purpose: maximum 5m closes on the wrong side of VWAP since 09:45 ET allowed for trend-day classification
// Default: 1 / 1
// Units: 5m closes
// Range: >= 0 (otherwise Error, no trades)
// Effect: enforces one-sided session behaviour before classification
// Interactions: ClassifyHHMM
// Fixed or research-tuned: fixed (Cat. §2.2)
//
// Input: EpisodeMaxBarsLong / EpisodeMaxBarsShort
// Purpose: maximum 5m bars a touch episode remains active without a fill before timing out
// Default: 6 / 6 (PROPOSED)
// Units: 5m bars
// Range: 3..12 (otherwise Error, no trades)
// Effect: shorter requires an immediate HL/LH bounce; longer allows deeper consolidation at VWAP
// Interactions: TouchMode
// Fixed or research-tuned: fixed (PROPOSED)
//
// Input: TrailOffsetTicksLong / TrailOffsetTicksShort
// Purpose: tick offset below (long) or above (short) VWAP for the EX-04 runner trail and VWAP-loss close exit
// Default: 2 / 2
// Units: ticks
// Range: >= 0 (otherwise Error, no trades)
// Effect: trail stop = VWAP -/+ TrailOffsetTicks x tick (one-way); 5m close beyond it exits at market next bar
// Interactions: TargetMode, T1-SKIPPED
// Fixed or research-tuned: fixed (Cat. EX-04)
//
// Input: AddMode
// Purpose: enable or disable adding to a winning runner on a subsequent VWAP pullback
// Default: None
// Units: EAddMode
// Range: None, OnNewPullback
// Effect: None disables adds; OnNewPullback arms a stop order on a new post-T1 VWAP touch + HL/LH when profit >= AddMinR x R and open-risk check passes
// Interactions: MaxAdds, AddContracts, AddMinRLong / AddMinRShort, AddStopMode, M-PORT AddPolicy
// Fixed or research-tuned: fixed per registration
//
// Input: MaxAdds
// Purpose: maximum number of add legs allowed per trade when AddMode = OnNewPullback
// Default: 2 (PROPOSED)
// Units: adds
// Range: 0..4 (otherwise Error, no trades)
// Effect: caps add count; 0 prevents adds even when AddMode = OnNewPullback
// Interactions: AddMode, AddContracts
// Fixed or research-tuned: fixed (PROPOSED)
//
// Input: AddContracts
// Purpose: contracts requested per add leg when AddMode = OnNewPullback
// Default: 1 (PROPOSED)
// Units: contracts
// Range: 1..5 (otherwise Error, no trades)
// Effect: size of each add stop order (VW01LA1..2 / VW01SA1..2)
// Interactions: AddMode, MaxAdds, open-risk check
// Fixed or research-tuned: fixed (PROPOSED)
//
// Input: AddMinRLong / AddMinRShort
// Purpose: minimum open profit in current 1R units required before an add may be armed
// Default: 1.0 / 1.0 (PROPOSED)
// Units: R
// Range: 0.5..3.0 (otherwise Error, no trades)
// Effect: enforces adding only to winners (Prog §7.7)
// Interactions: AddMode, AddStopMode
// Fixed or research-tuned: fixed (PROPOSED)
//
// Input: AddStopMode
// Purpose: how the whole-position stop updates when an add fills
// Default: RaiseToAddLow
// Units: EAddStopMode
// Range: RaiseToAddLow, KeepCurrent
// Effect: RaiseToAddLow tightens the whole-position stop to the add HL - 1 tick (short: LH + 1 tick), one-way; KeepCurrent leaves the current stop unchanged
// Interactions: AddMode, open-risk check
// Fixed or research-tuned: fixed
//
// Input: SingleLotMode
// Purpose: target vs runner behaviour when actual sized quantity q == 1 in TargetMode = SessionHigh
// Default: ExitAtT1
// Units: ESingleLotMode
// Range: ExitAtT1, RunnerOnly
// Effect: ExitAtT1 exits the single lot at T1; RunnerOnly skips T1 and trails the single lot as a runner
// Interactions: TargetMode, shared sizer q
// Fixed or research-tuned: fixed
//
// Input: EntryEndHHMM
// Purpose: ET clock cut-off after which no new entries or resting stops remain active (and unclassified days log NOCLASS)
// Default: 1530
// Units: ET HHMM
// Range: valid clock > ClassifyHHMM and <= FlatHHMM (otherwise Error, no trades)
// Effect: cancels resting entry stops at or after EntryEndHHMM with SKIP after-cutoff
// Interactions: ClassifyHHMM, FlatHHMM, NoEntryMinutesBeforeFlat
// Fixed or research-tuned: fixed
//
// Input: FlatHHMM
// Purpose: ET clock time for GX intraday FlatBy exit on regular sessions
// Default: 1555
// Units: ET HHMM
// Range: valid clock >= EntryEndHHMM (otherwise Error, no trades)
// Effect: flattens any open position by FlatHHMM (early-close calendar overrides to close - 5 min)
// Interactions: EntryEndHHMM, NoEntryMinutesBeforeFlat
// Fixed or research-tuned: fixed
//
// Input: NewsExitMinutes
// Purpose: minutes before a tier-1 scheduled release to flatten open positions and cancel pending entries
// Default: 0 (off; PROPOSED)
// Units: minutes
// Range: 0..120 (otherwise Error, no trades)
// Effect: 0 holds through releases with the stop; > 0 flattens when 0 < MinutesTo(T1) < NewsExitMinutes + barMinutes and consumes the day's attempt
// Interactions: EventConfig tier-1 blackout
// Fixed or research-tuned: fixed (PROPOSED)
//
// Input: SizingMode
// Purpose: select shared #159 three-cap position sizing or fixed-contract mechanics mode
// Default: ThreeCap
// Units: ESizingMode
// Range: ThreeCap, FixedContracts
// Effect: ThreeCap computes q = min(qA, qR, qV); FixedContracts trades FixedContracts without caps
// Interactions: AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Fixed or research-tuned: fixed (FixedContracts for mechanics tests only)
//
// Input: AllocationPct
// Purpose: maximum position notional as a fraction of equity (qA cap)
// Default: 0 (= class default: 0.5 futures, 0.3 stocks/ETFs)
// Units: fraction of equity, 0 to 1 (1 = 100%)
// Range: 0 or (0, 1]
// Effect: caps notional exposure in ThreeCap mode
// Interactions: SizingMode, M-PORT book equity
// Fixed or research-tuned: fixed
//
// Input: RiskPct
// Purpose: maximum initial trade risk as a fraction of equity on the cost-floor-widened stop (qR cap)
// Default: 0.01 (1%)
// Units: fraction of equity, 0 to 1 (1 = 100%)
// Range: (0, 1] (otherwise Error, no trades)
// Effect: caps q x widened stop distance x BigPointValue <= RiskPct x equity; also bounds open risk on adds
// Interactions: SizingMode, optionalCostFloor(1), AddMode
// Fixed or research-tuned: fixed
//
// Input: MaxAdvPct
// Purpose: maximum position size as a fraction of 20-day average daily volume (qV cap)
// Default: 0.2
// Units: fraction of ADV20, 0 to 1 (1 = 100%)
// Range: (0, 1]
// Effect: caps liquidity participation in ThreeCap mode
// Interactions: SizingMode, AdvDataStream
// Fixed or research-tuned: fixed
//
// Input: FixedContracts
// Purpose: contract count traded when SizingMode = FixedContracts
// Default: 2
// Units: contracts
// Range: >= 1
// Effect: ignored in ThreeCap mode; trades FixedContracts in mechanics mode so 50/50 scale-out can be exercised
// Interactions: SizingMode, SingleLotMode
// Fixed or research-tuned: fixed (mechanics tests only)
//
// Input: AdvDataStream
// Purpose: Data stream index of the 1-day series supplying ADV20 to the shared sizer
// Default: 0 (= unset)
// Units: Data stream index
// Range: 0 or >= 2 (1-day series required when SizingMode = ThreeCap)
// Effect: ThreeCap stops at StartCalc with SIZE Error if unset, missing, Data1, or not 1-day
// Interactions: SizingMode, MaxAdvPct
// Fixed or research-tuned: fixed
//
// Input: ControlArm
// Purpose: optional research control mode (random entry, shifted levels, delayed entry)
// Default: None
// Units: EControlArm
// Range: None, RandomEntry, ShiftLevels, DelayEntryBars
// Effect: routes ControlMode to _CustomSignal control infrastructure; None runs normal rules
// Interactions: logSignal ctx always logs P2 volume-shuffled VWAP and distance-matched SMA shadows
// Fixed or research-tuned: fixed (research control)
//
// Input: AcceptancePolicy
// Purpose: offline evaluator acceptance policy tag recorded in CFG
// Default: CatalogueDefault
// Units: EAcceptancePolicy
// Range: CatalogueDefault, BigWinnerTrend
// Effect: journaled in CFG line for offline evaluation
// Interactions: MaxSingleTradeNetProfitPct, OutlierRemovalPct
// Fixed or research-tuned: fixed
//
// Input: MaxSingleTradeNetProfitPct
// Purpose: offline evaluator single-trade net profit cap fraction recorded in CFG
// Default: 0.1 (10%)
// Units: fraction, 0 to 1 (1 = 100%)
// Range: (0, 1] (otherwise Error, no trades)
// Effect: journaled in CFG line for offline evaluation
// Interactions: AcceptancePolicy
// Fixed or research-tuned: fixed
//
// Input: OutlierRemovalPct
// Purpose: offline evaluator top-winner outlier removal fraction recorded in CFG
// Default: 0.01 (1%)
// Units: fraction, 0 to 1 (1 = 100%)
// Range: [0, 0.5] (otherwise Error, no trades)
// Effect: journaled in CFG line for offline evaluation
// Interactions: AcceptancePolicy
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: no new entry in the last N minutes before the date-aware flat-by cutoff (early closes included)
// Default: 25 minutes
// Units: minutes
// Range: >= 0 (0 disables the pre-flat cutoff; otherwise Error, no trades)
// Effect: blocks entry orders whose fill bar would end within N minutes of the date-aware flat-by cutoff
// Interactions: FlatHHMM, EntryEndHHMM
// Fixed or research-tuned: fixed
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-11-15. No result for this file has been read.
// catalogue-default: judge this file by its catalogue kill (real VWAP must beat volume-shuffled VWAP and distance-matched SMA), catalogue section 2.3 and the A2 generic kill.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: Not yet verified
// Window used: tests use data through 2024-12-31 only (fixed holdout cut 2025-01-01).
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
// Uncertainty: no run yet; SHORT SIDE UNCONFIRMED — testing must confirm short-side trades (Prog §7.9 item 11); PROPOSED rules in spec 03 §14; holdout still sealed.
// No automatic retune. No autonomous live trading.
//
// ## 21. Log diagnostics
// journalArm name: VW01LE / VW01SE (adds VW01LA1..2 / VW01SA1..2)
// logSignal tag: VW01 (with P2-VWAP and SMA control values, b, stopPctDailyAtr)
// Skip / flatten lines: VW-01 CFG, VW-01 CLASSIFY, VW-01 NOCLASS, VW-01 TOUCH, VW-01 SKIP, VW-01 DECLASSIFY, VW-01 T1, VW-01 TRAIL, VW-01 ADD, VW-01 NEWS-EXIT, VW-01 EXIT, VW01 Info: T1-SKIPPED.
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay.
// Market tag: futures-only
// SHORT SIDE UNCONFIRMED — testing must confirm short-side trades (Prog §7.9 item 11).
// IOG is disabled.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	internal enum EVw01TouchMode { FirstOrSecond, FirstOnly, SecondOnly }
	internal enum EVw01TargetMode { SessionHigh, Trail }
	internal enum EVw01VwapAnchor { RthLocal, ChartSession }
	internal enum EVw01AddMode { None, OnNewPullback }
	internal enum EVw01AddStopMode { RaiseToAddLow, KeepCurrent }
	internal enum EVw01PivotLabel { Other, HL, LH }

	/// <summary>
	/// Local RTH VWAP &amp; volume-weighted standard deviation (sigma) accumulator on closed 5-minute RTH bars (spec 03 §2, §10),
	/// plus the two mandatory control series: deterministic volume-shuffled VWAP (P2 twin) and distance-matched SMA,
	/// and the running median 5-minute RTH bar volume for the accept-across rule (§5).
	/// </summary>
	internal sealed class Vw01RthVwapAccumulator
	{
		public const int DefaultSmaControlLength = 12;

		private double m_sumV;
		private double m_sumPV;
		private double m_sumP2V;
		private readonly List<double> m_tp = new List<double>();
		private readonly List<double> m_vol = new List<double>();
		private readonly List<double> m_vwapHist = new List<double>();
		private int m_seed;

		public int Count { get { return m_vwapHist.Count; } }
		public double Vwap { get { return m_sumV > 0 ? m_sumPV / m_sumV : double.NaN; } }
		public double Sigma
		{
			get
			{
				if (!(m_sumV > 0)) return double.NaN;
				double mean = m_sumPV / m_sumV;
				double var = m_sumP2V / m_sumV - mean * mean;
				return var > 0 ? Math.Sqrt(var) : 0.0;
			}
		}

		public void Reset(DateTime sessionDate)
		{
			m_sumV = 0; m_sumPV = 0; m_sumP2V = 0;
			m_tp.Clear(); m_vol.Clear(); m_vwapHist.Clear();
			// Deterministic per-session seed for the P2 volume-shuffled VWAP control
			m_seed = (sessionDate.Year * 10000 + sessionDate.Month * 100 + sessionDate.Day) ^ 0x5A3C19;
		}

		public void Update(double high, double low, double close, double volume)
		{
			double tp = (high + low + close) / 3.0;
			double v = volume > 0 && !double.IsNaN(volume) && !double.IsInfinity(volume) ? volume : 0.0;
			m_sumV += v;
			m_sumPV += tp * v;
			m_sumP2V += tp * tp * v;
			m_tp.Add(tp);
			m_vol.Add(v);
			m_vwapHist.Add(Vwap);
		}

		/// <summary>5-minute VWAP slope over the last 30 minutes (6 five-minute bars): (VWAP_t - VWAP_{t-6}) / 6. NaN if fewer than 7 bars.</summary>
		public double Slope30m()
		{
			int n = m_vwapHist.Count;
			if (n < 7) return double.NaN;
			double now = m_vwapHist[n - 1];
			double ago = m_vwapHist[n - 7];
			if (double.IsNaN(now) || double.IsNaN(ago)) return double.NaN;
			return (now - ago) / 6.0;
		}

		/// <summary>Median 5-minute RTH bar volume so far today (exact median of all accumulated RTH bars).</summary>
		public double MedianVolume()
		{
			int n = m_vol.Count;
			if (n == 0) return double.NaN;
			double[] copy = new double[n];
			for (int i = 0; i < n; i++) copy[i] = m_vol[i];
			Array.Sort(copy);
			int mid = n / 2;
			return (n & 1) == 1 ? copy[mid] : 0.5 * (copy[mid - 1] + copy[mid]);
		}

		/// <summary>Control (a): deterministic volume-shuffled VWAP over the session so far (seeded Fisher-Yates permutation of bar volumes).</summary>
		public double ShuffledVwap()
		{
			int n = m_tp.Count;
			if (n == 0 || !(m_sumV > 0)) return double.NaN;
			double[] perm = new double[n];
			for (int i = 0; i < n; i++) perm[i] = m_vol[i];
			unchecked
			{
				uint state = (uint)m_seed ^ ((uint)n * 2654435761u);
				if (state == 0) state = 1u;
				for (int i = n - 1; i > 0; i--)
				{
					state ^= state << 13; state ^= state >> 17; state ^= state << 5;
					int j = (int)(state % (uint)(i + 1));
					double tmp = perm[i]; perm[i] = perm[j]; perm[j] = tmp;
				}
			}
			double sv = 0, spv = 0;
			for (int i = 0; i < n; i++) { sv += perm[i]; spv += m_tp[i] * perm[i]; }
			return sv > 0 ? spv / sv : double.NaN;
		}

		/// <summary>Control (b): distance-matched SMA of typical prices over the session so far.</summary>
		public double SmaControl(int length)
		{
			int n = m_tp.Count;
			if (n == 0 || length < 1) return double.NaN;
			int take = n < length ? n : length;
			double sum = 0;
			for (int i = n - take; i < n; i++) sum += m_tp[i];
			return sum / take;
		}
	}

	/// <summary>
	/// Pure MultiCharts-free rules for VW-01 (spec 03 rev 1.8). Compiled directly into tests/Vw01Tests under VW01_OFFMC.
	/// </summary>
	internal static class _Vw01Rules
	{
		public static int Minutes(int hhmm) { return (hhmm / 100) * 60 + (hhmm % 100); }

		public static bool ValidClock(int hhmm)
		{
			int h = hhmm / 100, m = hhmm % 100;
			return hhmm >= 0 && h <= 23 && m >= 0 && m <= 59;
		}

		public static string Num(double v)
		{
			if (double.IsNaN(v)) return "NaN";
			if (double.IsInfinity(v)) return v > 0 ? "+Inf" : "-Inf";
			return v.ToString("0.########", CultureInfo.InvariantCulture);
		}

		public static List<string> Validate(
			int classifyHHMM,
			int acceptAcrossClosesLong, int acceptAcrossClosesShort,
			double touchBandSigmaLong, double touchBandSigmaShort,
			double stopSigmaLong, double stopSigmaShort,
			double slopeAtrPerBarLong, double slopeAtrPerBarShort,
			double pocMigrationAtrLong, double pocMigrationAtrShort,
			int maxClosesThroughLong, int maxClosesThroughShort,
			int episodeMaxBarsLong, int episodeMaxBarsShort,
			int trailOffsetTicksLong, int trailOffsetTicksShort,
			int maxAdds, int addContracts,
			double addMinRLong, double addMinRShort,
			int entryEndHHMM, int flatHHMM, int newsExitMinutes,
			double riskPct, double maxSingleTradePct, double outlierRemovalPct,
			int noEntryMinutesBeforeFlat)
		{
			var bad = new List<string>();
			if (!ValidClock(classifyHHMM) || Minutes(classifyHHMM) < Minutes(945) || Minutes(classifyHHMM) > Minutes(1500))
				bad.Add("ClassifyHHMM must be a valid ET clock in 0945..1500");
			if (acceptAcrossClosesLong < 1 || acceptAcrossClosesLong > 4) bad.Add("AcceptAcrossClosesLong must be in 1..4");
			if (acceptAcrossClosesShort < 1 || acceptAcrossClosesShort > 4) bad.Add("AcceptAcrossClosesShort must be in 1..4");
			if (!(touchBandSigmaLong > 0)) bad.Add("TouchBandSigmaLong must be > 0");
			if (!(touchBandSigmaShort > 0)) bad.Add("TouchBandSigmaShort must be > 0");
			if (!(stopSigmaLong > 0)) bad.Add("StopSigmaLong must be > 0");
			if (!(stopSigmaShort > 0)) bad.Add("StopSigmaShort must be > 0");
			if (!(slopeAtrPerBarLong > 0)) bad.Add("SlopeAtrPerBarLong must be > 0");
			if (!(slopeAtrPerBarShort > 0)) bad.Add("SlopeAtrPerBarShort must be > 0");
			if (double.IsNaN(pocMigrationAtrLong) || pocMigrationAtrLong < 0) bad.Add("PocMigrationAtrLong must be >= 0");
			if (double.IsNaN(pocMigrationAtrShort) || pocMigrationAtrShort < 0) bad.Add("PocMigrationAtrShort must be >= 0");
			if (maxClosesThroughLong < 0) bad.Add("MaxClosesThroughVwapLong must be >= 0");
			if (maxClosesThroughShort < 0) bad.Add("MaxClosesThroughVwapShort must be >= 0");
			if (episodeMaxBarsLong < 3 || episodeMaxBarsLong > 12) bad.Add("EpisodeMaxBarsLong must be in 3..12");
			if (episodeMaxBarsShort < 3 || episodeMaxBarsShort > 12) bad.Add("EpisodeMaxBarsShort must be in 3..12");
			if (trailOffsetTicksLong < 0) bad.Add("TrailOffsetTicksLong must be >= 0");
			if (trailOffsetTicksShort < 0) bad.Add("TrailOffsetTicksShort must be >= 0");
			if (maxAdds < 0 || maxAdds > 4) bad.Add("MaxAdds must be in 0..4");
			if (addContracts < 1 || addContracts > 5) bad.Add("AddContracts must be in 1..5");
			if (double.IsNaN(addMinRLong) || addMinRLong < 0.5 || addMinRLong > 3.0) bad.Add("AddMinRLong must be in 0.5..3.0");
			if (double.IsNaN(addMinRShort) || addMinRShort < 0.5 || addMinRShort > 3.0) bad.Add("AddMinRShort must be in 0.5..3.0");
			if (!ValidClock(entryEndHHMM)) bad.Add("EntryEndHHMM is not a valid HHMM clock");
			if (!ValidClock(flatHHMM)) bad.Add("FlatHHMM is not a valid HHMM clock");
			if (ValidClock(classifyHHMM) && ValidClock(entryEndHHMM) && Minutes(entryEndHHMM) <= Minutes(classifyHHMM))
				bad.Add("EntryEndHHMM must be after ClassifyHHMM");
			if (ValidClock(entryEndHHMM) && ValidClock(flatHHMM) && Minutes(flatHHMM) < Minutes(entryEndHHMM))
				bad.Add("FlatHHMM must be >= EntryEndHHMM");
			if (newsExitMinutes < 0 || newsExitMinutes > 120) bad.Add("NewsExitMinutes must be in 0..120");
			if (double.IsNaN(riskPct) || !(riskPct > 0 && riskPct <= 1.0)) bad.Add("RiskPct must be a fraction in (0, 1]");
			if (double.IsNaN(maxSingleTradePct) || !(maxSingleTradePct > 0 && maxSingleTradePct <= 1.0)) bad.Add("MaxSingleTradeNetProfitPct must be a fraction in (0, 1]");
			if (double.IsNaN(outlierRemovalPct) || outlierRemovalPct < 0 || outlierRemovalPct > 0.5) bad.Add("OutlierRemovalPct must be a fraction in [0, 0.5]");
			if (noEntryMinutesBeforeFlat < 0) bad.Add("NoEntryMinutesBeforeFlat must be >= 0");
			return bad;
		}

		/// <summary>
		/// Trend-day classifier (spec 03 §4 item 1, §5a). Returns +1 (trend-up), -1 (trend-down), or 0 (unclassified).
		/// Evaluated from ClassifyHHMM onward; first classification wins for the session.
		/// </summary>
		public static int ClassifyDay(
			int closesBelowVwap, int closesAboveVwap,
			double slopePerBar, double devPoc, double ibPoc, double atr5,
			int maxClosesLong, double slopeAtrLong, double pocMigAtrLong,
			int maxClosesShort, double slopeAtrShort, double pocMigAtrShort)
		{
			if (!(atr5 > 0) || double.IsNaN(slopePerBar) || double.IsNaN(devPoc) || double.IsNaN(ibPoc)) return 0;
			double pocMig = devPoc - ibPoc;
			bool up = closesBelowVwap <= maxClosesLong
				&& slopePerBar > slopeAtrLong * atr5
				&& pocMig >= pocMigAtrLong * atr5;
			if (up) return +1;
			// SHORT SIDE UNCONFIRMED — testing must confirm short-side trades (Prog §7.9 item 11)
			bool dn = closesAboveVwap <= maxClosesShort
				&& slopePerBar < -slopeAtrShort * atr5
				&& pocMig <= -pocMigAtrShort * atr5;
			return dn ? -1 : 0;
		}

		/// <summary>Touch zone check (spec 03 §4 item 2, §5a): long low <= VWAP + band*sigma; short high >= VWAP - band*sigma.</summary>
		public static bool InTouchZone(int side, double high, double low, double vwap, double sigma, double touchBandSigma)
		{
			if (double.IsNaN(vwap) || !(sigma >= 0)) return false;
			return side > 0 ? low <= vwap + touchBandSigma * sigma : high >= vwap - touchBandSigma * sigma;
		}

		/// <summary>Separation bar required between episodes: long low > VWAP + band*sigma; short high < VWAP - band*sigma.</summary>
		public static bool SeparatedFromZone(int side, double high, double low, double vwap, double sigma, double touchBandSigma)
		{
			if (double.IsNaN(vwap) || !(sigma >= 0)) return false;
			return side > 0 ? low > vwap + touchBandSigma * sigma : high < vwap - touchBandSigma * sigma;
		}

		/// <summary>Episode failure check (spec 03 §4 item 2, §5a): long close < VWAP - stopSigma*sigma; short close > VWAP + stopSigma*sigma.</summary>
		public static bool EpisodeFailed(int side, double close, double vwap, double sigma, double stopSigma)
		{
			if (double.IsNaN(vwap) || !(sigma >= 0)) return false;
			return side > 0 ? close < vwap - stopSigma * sigma : close > vwap + stopSigma * sigma;
		}

		/// <summary>LVN skip (spec 03 §4 item 2, Keller Ch 4.3): true if VWAP lies inside any developing RTH LVN [low, high].</summary>
		public static bool VwapInLvn(double vwap, IList<double> lvnLows, IList<double> lvnHighs)
		{
			if (double.IsNaN(vwap) || lvnLows == null || lvnHighs == null) return false;
			int n = Math.Min(lvnLows.Count, lvnHighs.Count);
			for (int i = 0; i < n; i++)
				if (vwap >= lvnLows[i] && vwap <= lvnHighs[i]) return true;
			return false;
		}

		/// <summary>TouchMode filter (spec 03 §4 item 2, §8.1).</summary>
		public static bool EpisodeAllowed(EVw01TouchMode mode, int episodeNumber)
		{
			if (mode == EVw01TouchMode.FirstOrSecond) return episodeNumber == 1 || episodeNumber == 2;
			if (mode == EVw01TouchMode.FirstOnly) return episodeNumber == 1;
			return episodeNumber == 2;
		}

		/// <summary>True when no further episode can ever be allowed in this TouchMode.</summary>
		public static bool EpisodesExhausted(EVw01TouchMode mode, int episodeNumber)
		{
			if (mode == EVw01TouchMode.FirstOnly) return episodeNumber >= 1;
			return episodeNumber >= 2;
		}

		/// <summary>Accept-across consecutive-close counter step (spec 03 §5, §5a).</summary>
		public static int AcceptAcrossStep(int prevCount, int side, double close, double vwap, double volume, double medianVolume)
		{
			if (double.IsNaN(vwap) || double.IsNaN(medianVolume)) return 0;
			bool across = side > 0 ? close < vwap : close > vwap;
			return (across && volume >= medianVolume) ? prevCount + 1 : 0;
		}

		/// <summary>Trigger stop price: long confirming bar high + 1 tick; short confirming bar low - 1 tick.</summary>
		public static double TriggerPrice(int side, double barHigh, double barLow, double tick)
		{
			return side > 0 ? barHigh + tick : barLow - tick;
		}

		/// <summary>Structural stop: farther of (VWAP -/+ stopSigma*sigma) and (HL - 1 tick / LH + 1 tick).</summary>
		public static double StructuralStop(int side, double vwap, double sigma, double stopSigma, double pivotPrice, double tick)
		{
			return side > 0
				? Math.Min(vwap - stopSigma * sigma, pivotPrice - tick)
				: Math.Max(vwap + stopSigma * sigma, pivotPrice + tick);
		}

		/// <summary>Widen stop to cost floor (floorPoints = floorTicks * tick). Floor 0 leaves structural stop unchanged.</summary>
		public static double Widen(int side, double entry, double structuralStop, double floorPoints)
		{
			if (!(floorPoints > 0)) return structuralStop;
			if (side > 0) return (entry - structuralStop < floorPoints) ? entry - floorPoints : structuralStop;
			return (structuralStop - entry < floorPoints) ? entry + floorPoints : structuralStop;
		}

		/// <summary>True when T1 is already at or behind the planned/actual entry price (Prog §7.2a).</summary>
		public static bool IsT1Passed(int side, double px, double t1)
		{
			if (double.IsNaN(px) || double.IsNaN(t1)) return false;
			return side > 0 ? px >= t1 : px <= t1;
		}

		/// <summary>Reward-to-risk b = (T1 - entry) / R for long, (entry - T1) / R for short (EX-08).</summary>
		/// <summary>GX spec rev 1.4 §4.14.4 step 4: the stop is at least 1 tick beyond the planned entry; tick-relative tolerance 1e-6 x tick, exact on grid prices for any tick size.</summary>
		public static bool StopOk(int side, double entry, double stop, double tick)
		{
			if (double.IsNaN(entry) || double.IsNaN(stop)) return false;
			double tol = 1e-6 * tick;
			return side > 0 ? stop <= entry - tick + tol : side < 0 && stop >= entry + tick - tol;
		}
		public static double RewardToRisk(int side, double entry, double stop, double t1)
		{
			double r = Math.Abs(entry - stop);
			if (!(r > 0) || double.IsNaN(t1)) return double.NaN;
			return side * (t1 - entry) / r;
		}

		/// <summary>EX-04 VWAP trail stop level: long VWAP - offset*tick; short VWAP + offset*tick.</summary>
		public static double VwapTrailLevel(int side, double vwap, int offsetTicks, double tick)
		{
			return side > 0 ? vwap - offsetTicks * tick : vwap + offsetTicks * tick;
		}

		/// <summary>Host level passed to GX GxTrailLow / GxTrailHigh (GX BarExtreme subtracts/adds 1 tick).</summary>
		public static double GxVwapTrailHostLevel(int side, double vwap, int offsetTicks, double tick)
		{
			return side > 0 ? vwap - (offsetTicks - 1) * tick : vwap + (offsetTicks - 1) * tick;
		}

		/// <summary>EX-04 VWAP-loss market exit: long close < VWAP - offset*tick; short close > VWAP + offset*tick.</summary>
		public static bool VwapLossClose(int side, double close, double vwap, int offsetTicks, double tick)
		{
			if (double.IsNaN(vwap)) return false;
			double lvl = VwapTrailLevel(side, vwap, offsetTicks, tick);
			return side > 0 ? close < lvl : close > lvl;
		}

		/// <summary>One-way stop tightening helper (Prog §7.3).</summary>
		public static double TightenOneWay(int side, double currentStop, double candidate)
		{
			return side > 0 ? Math.Max(currentStop, candidate) : Math.Min(currentStop, candidate);
		}

		/// <summary>Add in-profit gate (spec 03 §5, §5a, Prog §7.7): close >= avgEntry + addMinR * currentOneR (short: <= avgEntry - addMinR * currentOneR).</summary>
		public static bool AddProfitGateOk(int side, double close, double avgEntry, double addMinR, double currentOneR)
		{
			if (!(currentOneR > 0) || double.IsNaN(close) || double.IsNaN(avgEntry)) return false;
			return side > 0 ? close >= avgEntry + addMinR * currentOneR : close <= avgEntry - addMinR * currentOneR;
		}

		/// <summary>Proposed whole-position stop on an add fill (spec 03 §5, §5a).</summary>
		public static double AddStopCandidate(int side, EVw01AddStopMode mode, double currentStop, double pivotPrice, double tick)
		{
			if (mode == EVw01AddStopMode.KeepCurrent) return currentStop;
			double cand = side > 0 ? pivotPrice - tick : pivotPrice + tick;
			return TightenOneWay(side, currentStop, cand);
		}

		/// <summary>Open-risk check for an add leg (Prog §7.7): combined open risk against newStop must stay <= riskPct * equity.</summary>
		public static bool AddOpenRiskOk(int side, int openQty, double avgEntry, int addQty, double addEntry, double newStop, double bpv, double equity, double riskPct)
		{
			if (!(bpv > 0) || !(equity > 0) || !(riskPct > 0)) return false;
			double existingRisk = Math.Max(0.0, side * (avgEntry - newStop)) * bpv * openQty;
			double addRisk = Math.Max(0.0, side * (addEntry - newStop)) * bpv * addQty;
			return (existingRisk + addRisk) <= riskPct * equity;
		}

		/// <summary>News exit window (Prog §7.6): 0 < MinutesTo(T1) < NewsExitMinutes + barMinutes. Boundary == N + B is NOT reached.</summary>
		public static bool InNewsExitWindow(double minutesTo, int newsExitMinutes, int barMinutes)
		{
			return newsExitMinutes > 0 && !double.IsNaN(minutesTo) && minutesTo > 0 && minutesTo < newsExitMinutes + barMinutes;
		}

		/// <summary>True when ET time is strictly before EntryEndHHMM.</summary>
		public static bool BeforeEntryCutoff(TimeSpan et, int entryEndHHMM)
		{
			return (int)et.TotalMinutes < Minutes(entryEndHHMM);
		}

		/// <summary>True when pivot label matches the side's trigger (long = HL, short = LH).</summary>
		public static bool TriggerPivotMatches(int side, bool isPivotLow, EVw01PivotLabel label)
		{
			return side > 0 ? (isPivotLow && label == EVw01PivotLabel.HL) : (!isPivotLow && label == EVw01PivotLabel.LH);
		}
	}
}

#if !VW01_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _VW_01_TrendDayFirst : _VolumeProfileFuturesBase
	{
		// Spec 03 §8.1: nested typed enums; ESingleLotMode, ESizingMode and EAddStopMode are reused from shared top-level types.
		public enum ESide { Both, LongOnly, ShortOnly }
		public enum ETouchMode { FirstOrSecond, FirstOnly, SecondOnly }
		public enum ETargetMode { SessionHigh, Trail }
		public enum EVwapAnchor { RthLocal, ChartSession }
		public enum EAddMode { None, OnNewPullback }
		public enum EControlArm { None, RandomEntry, ShiftLevels, DelayEntryBars }
		public enum EAcceptancePolicy { CatalogueDefault, BigWinnerTrend }

		private const string ID = "VW-01";
		private const string RulesVersion = "spec03-rev1.8";
		private const string SizeZeroReason = "size 0 (sizer)";

		protected override string PortfolioFamily { get { return "VW"; } }

		// ---- Spec 03 §8.1 & §8.2 Inputs (all percentage inputs are 0-1 fractions) ----
		[Input] public ESide Side { get; set; }
		[Input] public int ClassifyHHMM { get; set; }
		[Input] public ETouchMode TouchMode { get; set; }
		[Input] public bool LvnSkip { get; set; }
		[Input] public bool AcceptAcrossExit { get; set; }
		[Input] public int AcceptAcrossClosesLong { get; set; }
		[Input] public int AcceptAcrossClosesShort { get; set; }
		[Input] public EVwapAnchor VwapAnchor { get; set; }
		[Input] public ETargetMode TargetMode { get; set; }
		[Input] public double TouchBandSigmaLong { get; set; }
		[Input] public double TouchBandSigmaShort { get; set; }
		[Input] public double StopSigmaLong { get; set; }
		[Input] public double StopSigmaShort { get; set; }
		[Input] public double SlopeAtrPerBarLong { get; set; }
		[Input] public double SlopeAtrPerBarShort { get; set; }
		[Input] public double PocMigrationAtrLong { get; set; }
		[Input] public double PocMigrationAtrShort { get; set; }
		[Input] public int MaxClosesThroughVwapLong { get; set; }
		[Input] public int MaxClosesThroughVwapShort { get; set; }
		[Input] public int EpisodeMaxBarsLong { get; set; }
		[Input] public int EpisodeMaxBarsShort { get; set; }
		[Input] public int TrailOffsetTicksLong { get; set; }
		[Input] public int TrailOffsetTicksShort { get; set; }
		[Input] public EAddMode AddMode { get; set; }
		[Input] public int MaxAdds { get; set; }
		[Input] public int AddContracts { get; set; }
		[Input] public double AddMinRLong { get; set; }
		[Input] public double AddMinRShort { get; set; }
		[Input] public EAddStopMode AddStopMode { get; set; }
		[Input] public ESingleLotMode SingleLotMode { get; set; }
		[Input] public int EntryEndHHMM { get; set; }
		[Input] public int FlatHHMM { get; set; }
		[Input] public int NewsExitMinutes { get; set; }

		// #159 / T-SR2 shared three-cap sizer Inputs (Prog §7.8.1 item 9)
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		[Input] public EControlArm ControlArm { get; set; }
		[Input] public EAcceptancePolicy AcceptancePolicy { get; set; }
		[Input] public double MaxSingleTradeNetProfitPct { get; set; }
		[Input] public double OutlierRemovalPct { get; set; }
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }

		public _VW_01_TrendDayFirst(object _ctx) : base(_ctx)
		{
			Side = ESide.Both;
			ClassifyHHMM = 1030;
			TouchMode = ETouchMode.FirstOrSecond;
			LvnSkip = true;
			AcceptAcrossExit = true;
			AcceptAcrossClosesLong = 2; AcceptAcrossClosesShort = 2;
			VwapAnchor = EVwapAnchor.RthLocal;
			TargetMode = ETargetMode.SessionHigh;
			TouchBandSigmaLong = 0.25; TouchBandSigmaShort = 0.25;
			StopSigmaLong = 1.0; StopSigmaShort = 1.0;
			SlopeAtrPerBarLong = 0.15; SlopeAtrPerBarShort = 0.15;
			PocMigrationAtrLong = 0.5; PocMigrationAtrShort = 0.5;
			MaxClosesThroughVwapLong = 1; MaxClosesThroughVwapShort = 1;
			EpisodeMaxBarsLong = 6; EpisodeMaxBarsShort = 6;
			TrailOffsetTicksLong = 2; TrailOffsetTicksShort = 2;
			AddMode = EAddMode.None;
			MaxAdds = 2;
			AddContracts = 1;
			AddMinRLong = 1.0; AddMinRShort = 1.0;
			AddStopMode = EAddStopMode.RaiseToAddLow;
			SingleLotMode = ESingleLotMode.ExitAtT1;
			EntryEndHHMM = 1530;
			FlatHHMM = 1555;
			NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap;
			AllocationPct = _PortSize.AllocationPctClassDefault;
			RiskPct = _PortSize.RiskPctDefault;
			MaxAdvPct = _PortSize.MaxAdvPctDefault;
			FixedContracts = _PortSize.FixedContractsDefault;
			AdvDataStream = _PortSize.AdvDataStreamDefault;
			ControlArm = EControlArm.None;
			AcceptancePolicy = EAcceptancePolicy.CatalogueDefault;
			MaxSingleTradeNetProfitPct = 0.1;
			OutlierRemovalPct = 0.01;
			NoEntryMinutesBeforeFlat = 25;
		}

		// ---- Orders ----
		private IOrderPriced m_leStp, m_seStp;
		private IOrderPriced m_la1, m_la2, m_sa1, m_sa2;

		// ---- Run state ----
		private bool m_invalid, m_cfgLogged;
		private int m_sig = 1;            // 5-minute signal stream (Data1 if 5m, else Data2)
		private int m_floorTicks;
		private bool m_floorResolved;     // Ettienne 2026-12-20 (all signals): resolved once per run via optionalCostFloor(1)
		private int m_sigSeen = -1;

		// ---- Daily state ----
		private DateTime m_day = DateTime.MinValue;
		private bool m_rollDay, m_done, m_noClassLogged, m_declassified;
		private bool m_blackoutLogged, m_newsLogged, m_sideOffLogged;
		private int m_side;               // +1 trend-up, -1 trend-down, 0 unclassified
		private int m_closesBelow, m_closesAbove;
		private double m_ibPoc = double.NaN;
		private double m_rthHigh = double.NaN, m_rthLow = double.NaN;
		private int m_acceptAcrossCount;
		private readonly Vw01RthVwapAccumulator m_rthVwap = new Vw01RthVwapAccumulator();
		private readonly List<double> m_sessionVwapHist = new List<double>();
		private int m_delayLeft = -1;

		// ---- Touch episode state ----
		private int m_episodeNum;
		private bool m_inEpisode, m_episodeTradable, m_needSeparation;
		private int m_episodeBars;
		private DateTime m_episodeStartTime = DateTime.MinValue;
		private DateTime m_lastPivotConfirmTime = DateTime.MinValue;

		// ---- Pending entry & open trade state ----
		private bool m_inTrade, m_armedEntry, m_needPlan;
		private bool m_plannedT1Skipped;
		private double m_trigger = double.NaN, m_structuralStop = double.NaN, m_widened = double.NaN, m_t1 = double.NaN;
		private double m_pivotPrice = double.NaN, m_entryRewardR = double.NaN, m_entryStopPctDailyAtr = double.NaN;
		private int m_restQty, m_tradeQty, m_lastPosAbs;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR;
		private double m_lastStopLogged = double.NaN;
		private bool m_t1Logged, m_t1Filled, m_t1Skipped;
		private DateTime m_cutoffLogDay = DateTime.MinValue;

		// ---- Add state (AddMode = OnNewPullback) ----
		private int m_addCount;
		private bool m_addInEpisode, m_addNeedSep, m_addPending;
		private int m_addEpisodeBars;
		private double m_addTrigger = double.NaN, m_addPivot = double.NaN, m_addStop = double.NaN;
		private DateTime m_addLastPivotTime = DateTime.MinValue;

		protected override void Create()
		{
			base.Create();
			GxOrderPrefix = "VW01"; createGxOrders();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;
			PriceActionConfig.enabled = true;
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;
			InstrumentConfig.applyCostFloor = true;
			NeedsDaily = true; DailyConfig.atrRestartOnRoll = false;
			Vwap1Type = EVwapType.Session;
			m_leStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "VW01LE", EOrderAction.Buy));
			m_seStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "VW01SE", EOrderAction.SellShort));
			m_la1 = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "VW01LA1", EOrderAction.Buy));
			m_la2 = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "VW01LA2", EOrderAction.Buy));
			m_sa1 = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "VW01SA1", EOrderAction.SellShort));
			m_sa2 = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "VW01SA2", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: first in StartCalc, before base.StartCalc
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;
			NeedsDaily = true; DailyConfig.atrRestartOnRoll = false;
			Vwap1Type = VwapAnchor == EVwapAnchor.ChartSession ? EVwapType.Session : EVwapType.Disabled;
			m_sig = isFiveMinute(Bars) ? 1 : 2;
			PriceActionConfig.dataStream = m_sig;
			ControlMode = ControlArm == EControlArm.RandomEntry ? EControlMode.RandomEntry
				: ControlArm == EControlArm.ShiftLevels ? EControlMode.ShiftLevels
				: ControlArm == EControlArm.DelayEntryBars ? EControlMode.DelayEntryBars
				: EControlMode.None;
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);
			base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve once at startup so a symbol with no cost row logs its one Warning here
			List<string> bad = _Vw01Rules.Validate(
				ClassifyHHMM,
				AcceptAcrossClosesLong, AcceptAcrossClosesShort,
				TouchBandSigmaLong, TouchBandSigmaShort,
				StopSigmaLong, StopSigmaShort,
				SlopeAtrPerBarLong, SlopeAtrPerBarShort,
				PocMigrationAtrLong, PocMigrationAtrShort,
				MaxClosesThroughVwapLong, MaxClosesThroughVwapShort,
				EpisodeMaxBarsLong, EpisodeMaxBarsShort,
				TrailOffsetTicksLong, TrailOffsetTicksShort,
				MaxAdds, AddContracts, AddMinRLong, AddMinRShort,
				EntryEndHHMM, FlatHHMM, NewsExitMinutes, RiskPct,
				MaxSingleTradeNetProfitPct, OutlierRemovalPct, NoEntryMinutesBeforeFlat);
			if (!Enum.IsDefined(typeof(ESide), Side)) bad.Add("Side is not a defined ESide");
			if (!Enum.IsDefined(typeof(ETouchMode), TouchMode)) bad.Add("TouchMode is not a defined ETouchMode");
			if (!Enum.IsDefined(typeof(ETargetMode), TargetMode)) bad.Add("TargetMode is not a defined ETargetMode");
			if (!Enum.IsDefined(typeof(EVwapAnchor), VwapAnchor)) bad.Add("VwapAnchor is not a defined EVwapAnchor");
			if (!Enum.IsDefined(typeof(EAddMode), AddMode)) bad.Add("AddMode is not a defined EAddMode");
			if (!Enum.IsDefined(typeof(EAddStopMode), AddStopMode)) bad.Add("AddStopMode is not a defined EAddStopMode");
			if (!Enum.IsDefined(typeof(ESingleLotMode), SingleLotMode)) bad.Add("SingleLotMode is not a defined ESingleLotMode");
			if (!Enum.IsDefined(typeof(EControlArm), ControlArm)) bad.Add("ControlArm is not a defined EControlArm");
			if (!Enum.IsDefined(typeof(EAcceptancePolicy), AcceptancePolicy)) bad.Add("AcceptancePolicy is not a defined EAcceptancePolicy");
			if (m_sig == 2)
			{
				IInstrument d2 = null;
				try { d2 = BarsOfData(2); } catch (Exception) { d2 = null; }
				if (!isFiveMinute(d2)) bad.Add("Data1 is not 5-minute and Data2 is missing or not 5-minute (spec 03 section 2: signal series is 5-minute)");
			}
			if (bad.Count > 0)
			{
				m_invalid = true;
				if (traceOn(ETraceLevel.Error)) trace(ETraceLevel.Error, ID + " Error: invalid inputs — " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_invalid = false; m_cfgLogged = false;
			m_floorTicks = 0; m_floorResolved = false; m_sigSeen = -1;
			m_day = DateTime.MinValue; m_cutoffLogDay = DateTime.MinValue;
			resetDayState(DateTime.MinValue);
			clearPending();
			resetTrade();
		}

		private void resetDayState(DateTime day)
		{
			m_day = day; m_rollDay = false; m_done = false; m_noClassLogged = false; m_declassified = false;
			m_blackoutLogged = false; m_newsLogged = false; m_sideOffLogged = false;
			m_side = 0; m_closesBelow = 0; m_closesAbove = 0;
			m_ibPoc = double.NaN; m_rthHigh = double.NaN; m_rthLow = double.NaN;
			m_acceptAcrossCount = 0;
			m_rthVwap.Reset(day);
			m_sessionVwapHist.Clear();
			m_delayLeft = -1;
			m_episodeNum = 0; m_inEpisode = false; m_episodeTradable = false; m_needSeparation = false;
			m_episodeBars = 0; m_episodeStartTime = DateTime.MinValue; m_lastPivotConfirmTime = DateTime.MinValue;
		}

		private void clearPending()
		{
			m_armedEntry = false; m_needPlan = false; m_plannedT1Skipped = false;
			m_trigger = double.NaN; m_structuralStop = double.NaN; m_widened = double.NaN; m_t1 = double.NaN;
			m_pivotPrice = double.NaN; m_entryRewardR = double.NaN; m_entryStopPctDailyAtr = double.NaN;
			m_restQty = 0;
		}

		private void disarmPending()
		{
			clearPending();
			if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
		}

		private void resetTrade()
		{
			m_inTrade = false; m_fill = 0; m_mfe = 0; m_mae = 0; m_netAtEntry = 0; m_oneR = 0;
			m_tradeQty = 0; m_lastPosAbs = 0;
			m_t1Logged = false; m_t1Filled = false; m_t1Skipped = false;
			m_lastStopLogged = double.NaN;
			m_addCount = 0; m_addInEpisode = false; m_addNeedSep = false; m_addPending = false;
			m_addEpisodeBars = 0; m_addTrigger = double.NaN; m_addPivot = double.NaN; m_addStop = double.NaN;
			m_addLastPivotTime = DateTime.MinValue;
			GxInvalidate = false; GxTrailLow = double.NaN; GxTrailHigh = double.NaN;
		}

		private static bool isFiveMinute(IInstrument b)
		{
			try { return b != null && b.Info.Resolution.Type == EResolution.Minute && b.Info.Resolution.Size == 5; }
			catch (Exception) { return false; }
		}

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

		private double currentVwap()
		{
			return VwapAnchor == EVwapAnchor.ChartSession ? CurrentVwap1 : m_rthVwap.Vwap;
		}

		private double currentSigma()
		{
			return VwapAnchor == EVwapAnchor.ChartSession ? CurrentVwapSigma1 : m_rthVwap.Sigma;
		}

		private double currentSlope30m()
		{
			if (VwapAnchor == EVwapAnchor.RthLocal) return m_rthVwap.Slope30m();
			int n = m_sessionVwapHist.Count;
			if (n < 7) return double.NaN;
			double now = m_sessionVwapHist[n - 1], ago = m_sessionVwapHist[n - 7];
			return (double.IsNaN(now) || double.IsNaN(ago)) ? double.NaN : (now - ago) / 6.0;
		}

		private double rthHighNow()
		{
			double s = Session.rthHigh;
			if (!double.IsNaN(s) && s > 0) return s;
			return m_rthHigh;
		}

		private double rthLowNow()
		{
			double s = Session.rthLow;
			if (!double.IsNaN(s) && s > 0) return s;
			return m_rthLow;
		}

		private double developingPoc()
		{
			try
			{
				VpExtra dev = DevelopingExtra(1);
				return dev != null ? dev.poc : double.NaN;
			}
			catch (Exception) { return double.NaN; }
		}

		private void developingLvns(List<double> lows, List<double> highs)
		{
			lows.Clear(); highs.Clear();
			try
			{
				VpExtra dev = DevelopingExtra(1);
				if (dev == null || dev.lvns == null) return;
				foreach (Node n in dev.lvns) { lows.Add(n.low); highs.Add(n.high); }
			}
			catch (Exception) { }
		}

		private double dailyAtr20()
		{
			try
			{
				_DailyContext d = DailyContext;
				return d != null ? d.Atr20d : double.NaN;
			}
			catch (Exception) { return double.NaN; }
		}

		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();

			DateTime day = GlobexDate(Bars.Time[0]);
			if (day != m_day) newDay(day);

			bool sig = takeSignal();
			double tick = orderTick();   // rev 1.4 §4.14.2 item 1: order prices and GX (mkt.Tick below) use MinMove / PriceScale

			// Always update RTH VWAP accumulator, RTH extremes, IB POC, and classifier/declassification on closed 5m RTH bars
			if (sig) updateRthSignalBar(day, tick);

			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos, tick);
			if (pos != 0) manage(sig, pos, tick);

			GxMinutesToNews = minutesToNews();
			exitBar();

			if (pos != 0)
			{
				afterExitBar(pos);
				if (AddMode == EAddMode.OnNewPullback) manageAdds(sig, pos, tick);
				return;
			}
			if (m_inTrade) onFlat();
			// Fill-bar stop detection: resting entry filled and hit its fill-bar protective stop on the same bar
			if (m_armedEntry && !GxArmed) { clearPending(); m_done = true; return; }

			if (m_invalid || m_done || m_rollDay) return;
			if (rollOn(1))
			{
				skip("roll-window", "Data1 is on a roll: no entry today");
				disarmPending();
				m_done = true;
				return;
			}

			// Log NOCLASS once at EntryEndHHMM for unclassified days (§9)
			TimeSpan etNow = ToEastern(Bars.Time[0]).TimeOfDay;
			if (m_side == 0 && !m_declassified && !m_noClassLogged && isRthBar(Bars.Time[0]) && !_Vw01Rules.BeforeEntryCutoff(etNow, EntryEndHHMM))
			{
				m_noClassLogged = true;
				if (journalOn()) trace(ETraceLevel.Journal, ID + " NOCLASS " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
					+ " below(" + m_closesBelow + ") above(" + m_closesAbove + ")");
				noteSkip(ID + " no-trend-day");
			}

			if (m_side == 0 || m_declassified) return;
			evaluateEpisodesAndPending(day, sig, tick);
		}

		private void newDay(DateTime day)
		{
			resetDayState(day);
			if (StrategyInfo.MarketPosition == 0) disarmPending();
			coverageWarn(day);
			string d = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
			if (IsRollWindow(day) || rollOn(1))
			{
				m_rollDay = true;
				skip("roll-window", "Globex day " + d + " is a roll-window day");
			}
		}

		private void updateRthSignalBar(DateTime day, double tick)
		{
			IInstrument s = Sig;
			if (!isRthBar(s.Time[0])) return;

			double hi = s.High[0], lo = s.Low[0], cl = s.Close[0], vol = s.Volume[0];
			if (double.IsNaN(m_rthHigh) || hi > m_rthHigh) m_rthHigh = hi;
			if (double.IsNaN(m_rthLow) || lo < m_rthLow) m_rthLow = lo;

			m_rthVwap.Update(hi, lo, cl, vol);
			if (VwapAnchor == EVwapAnchor.ChartSession) m_sessionVwapHist.Add(CurrentVwap1);

			double vwap = currentVwap();
			TimeSpan et = ToEastern(s.Time[0]).TimeOfDay;
			int etMin = (int)et.TotalMinutes;

			// Track closes through VWAP since 09:45 ET (§4 item 1a, §5a)
			if (!double.IsNaN(vwap) && etMin >= _Vw01Rules.Minutes(945))
			{
				if (cl < vwap) m_closesBelow++;
				else if (cl > vwap) m_closesAbove++;
			}

			// Capture developing RTH POC at IB completion (10:30 ET)
			if (double.IsNaN(m_ibPoc) && (Session.ibComplete || etMin >= _Vw01Rules.Minutes(1030)))
			{
				double poc = developingPoc();
				if (!double.IsNaN(poc)) m_ibPoc = poc;
			}

			// Trend-day classification from ClassifyHHMM onward (runs even on blackout/news bars, §5)
			if (m_side == 0 && !m_declassified && !m_rollDay && etMin >= _Vw01Rules.Minutes(ClassifyHHMM))
			{
				double atr5 = averageTrueRange(s, 14);
				double slope = currentSlope30m();
				double devPoc = developingPoc();
				int cls = _Vw01Rules.ClassifyDay(
					m_closesBelow, m_closesAbove, slope, devPoc, m_ibPoc, atr5,
					MaxClosesThroughVwapLong, SlopeAtrPerBarLong, PocMigrationAtrLong,
					MaxClosesThroughVwapShort, SlopeAtrPerBarShort, PocMigrationAtrShort);
				if (cls != 0)
				{
					m_side = cls;
					int closesThrough = cls > 0 ? m_closesBelow : m_closesAbove;
					double pocMig = devPoc - m_ibPoc;
					if (journalOn())
						trace(ETraceLevel.Journal, ID + " CLASSIFY " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
							+ " side(" + m_side + ") t(" + et.ToString(@"hh\:mm", CultureInfo.InvariantCulture)
							+ ") closesThrough(" + closesThrough + ") slope(" + _Vw01Rules.Num(slope)
							+ ") pocMig(" + _Vw01Rules.Num(pocMig) + ") atr5(" + _Vw01Rules.Num(atr5) + ")");
				}
			}

			// Accept-across-VWAP check (declassifies session & invalidates open trade, §4 item 1, §5, §5a)
			if (m_side != 0 && !m_declassified && AcceptAcrossExit)
			{
				double medVol = m_rthVwap.MedianVolume();
				m_acceptAcrossCount = _Vw01Rules.AcceptAcrossStep(m_acceptAcrossCount, m_side, cl, vwap, vol, medVol);
				int req = m_side > 0 ? AcceptAcrossClosesLong : AcceptAcrossClosesShort;
				if (m_acceptAcrossCount >= req)
				{
					m_declassified = true;
					if (journalOn())
						trace(ETraceLevel.Journal, ID + " DECLASSIFY " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
							+ " side(" + m_side + ") accept-across closes(" + m_acceptAcrossCount
							+ ") close(" + _Vw01Rules.Num(cl) + ") vwap(" + _Vw01Rules.Num(vwap)
							+ ") vol(" + _Vw01Rules.Num(vol) + ") medVol(" + _Vw01Rules.Num(medVol) + ")");
					if (StrategyInfo.MarketPosition != 0) GxInvalidate = true;
					else
					{
						skip("declassified", "side(" + m_side + ") accept-across declassified session");
						disarmPending();
						m_done = true;
					}
				}
			}
		}

		// ---- Touch episodes, LVN skip, HL/LH trigger & pending stop lifecycle (§4 items 2-5, §5a) ----

		private void evaluateEpisodesAndPending(DateTime day, bool sig, double tick)
		{
			// 1. Side filter check (§8.1)
			if ((Side == ESide.LongOnly && m_side < 0) || (Side == ESide.ShortOnly && m_side > 0))
			{
				if (!m_sideOffLogged)
				{
					m_sideOffLogged = true;
					skip("side-off", "Side(" + Side + ") side(" + m_side + ")");
					var ctx = signalContext(m_side, Bars.Close[0], double.NaN, double.NaN, double.NaN);
					logSignal("VW01", m_side, Bars.Close[0], double.NaN, ctx, false);
				}
				disarmPending();
				m_done = true;
				return;
			}

			// 2. Entry cutoff check (EntryEndHHMM = 15:30 ET)
			TimeSpan et = ToEastern(Bars.Time[0]).TimeOfDay;
			if (!isRthBar(Bars.Time[0]) || !_Vw01Rules.BeforeEntryCutoff(et, EntryEndHHMM))
			{
				if (!double.IsNaN(m_trigger) || m_inEpisode)
					skip("after-cutoff", "side(" + m_side + ") time(" + et.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + ") EntryEndHHMM(" + EntryEndHHMM + ")");
				disarmPending();
				m_done = true;
				return;
			}

			// 3. News exit window cancels working stop and consumes the day's attempt (§5 News)
			if (newsWindow())
			{
				if (!m_newsLogged)
				{
					m_newsLogged = true;
					skip("news-window", "side(" + m_side + ") minutesTo(" + _Vw01Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + ")");
				}
				disarmPending();
				m_done = true;
				return;
			}

			// 4. Closed 5m signal bar: episode transitions, LVN skip, failure/timeout, HL/LH trigger
			if (sig)
			{
				IInstrument s = Sig;
				double vwap = currentVwap();
				double sigma = currentSigma();
				if (double.IsNaN(vwap) || !(sigma >= 0)) return;

				double touchBand = m_side > 0 ? TouchBandSigmaLong : TouchBandSigmaShort;
				double stopSig = m_side > 0 ? StopSigmaLong : StopSigmaShort;
				int maxBars = m_side > 0 ? EpisodeMaxBarsLong : EpisodeMaxBarsShort;
				EVw01TouchMode tm = TouchMode == ETouchMode.FirstOnly ? EVw01TouchMode.FirstOnly
					: TouchMode == ETouchMode.SecondOnly ? EVw01TouchMode.SecondOnly
					: EVw01TouchMode.FirstOrSecond;

				// Separation check between episodes
				if (m_needSeparation)
				{
					if (_Vw01Rules.SeparatedFromZone(m_side, s.High[0], s.Low[0], vwap, sigma, touchBand))
						m_needSeparation = false;
					else
						return;
				}

				// Start a new episode if not currently in one
				if (!m_inEpisode)
				{
					if (!_Vw01Rules.InTouchZone(m_side, s.High[0], s.Low[0], vwap, sigma, touchBand)) return;
					m_episodeNum++;
					m_episodeStartTime = s.Time[0];
					m_episodeBars = 0;
					TimeSpan sigEt = ToEastern(s.Time[0]).TimeOfDay;
					if (journalOn())
						trace(ETraceLevel.Journal, ID + " TOUCH n(" + m_episodeNum + ") t(" + sigEt.ToString(@"hh\:mm", CultureInfo.InvariantCulture)
							+ ") side(" + m_side + ") vwap(" + _Vw01Rules.Num(vwap) + ") sigma(" + _Vw01Rules.Num(sigma) + ")");

					// LVN skip (§4 item 2, Keller Ch 4.3)
					if (LvnSkip)
					{
						var lvnLo = new List<double>(); var lvnHi = new List<double>();
						developingLvns(lvnLo, lvnHi);
						if (_Vw01Rules.VwapInLvn(vwap, lvnLo, lvnHi))
						{
							skip("lvn-touch", "episode(" + m_episodeNum + ") side(" + m_side + ") vwap(" + _Vw01Rules.Num(vwap) + ") inside developing RTH LVN");
							m_needSeparation = true;
							if (_Vw01Rules.EpisodesExhausted(tm, m_episodeNum)) m_done = true;
							return;
						}
					}

					m_inEpisode = true;
					m_episodeTradable = _Vw01Rules.EpisodeAllowed(tm, m_episodeNum);
				}

				// Active episode bar count, failure, timeout
				m_episodeBars++;
				if (_Vw01Rules.EpisodeFailed(m_side, s.Close[0], vwap, sigma, stopSig))
				{
					if (m_episodeTradable)
						skip("episode-failed", "episode(" + m_episodeNum + ") side(" + m_side + ") close(" + _Vw01Rules.Num(s.Close[0]) + ") vwap(" + _Vw01Rules.Num(vwap) + ") sigma(" + _Vw01Rules.Num(sigma) + ")");
					endEpisode(tm);
					return;
				}
				if (m_episodeBars > maxBars)
				{
					if (m_episodeTradable)
						skip("episode-timeout", "episode(" + m_episodeNum + ") side(" + m_side + ") bars(" + m_episodeBars + ") max(" + maxBars + ")");
					endEpisode(tm);
					return;
				}

				if (!m_episodeTradable) return;

				// DelayEntryBars control arm
				if (m_delayLeft > 0)
				{
					m_delayLeft--;
					if (m_delayLeft > 0) return;
				}

				// Trigger: confirmed PRICEACTION layer-0 HL (long) or LH (short)
				// SHORT SIDE UNCONFIRMED — testing must confirm short-side trades (Prog §7.9 item 11)
				_PriceActionEngine pa = PriceActionEngine;
				if (pa != null && pa.IsWarm)
				{
					_Pivot pv = m_side > 0 ? (pa.NewPivotLow ? pa.LastLow(0) : null) : (pa.NewPivotHigh ? pa.LastHigh(0) : null);
					if (pv != null && s.Time[0] != m_lastPivotConfirmTime)
					{
						EVw01PivotLabel lbl = pv.label == EPivotLabel.HL ? EVw01PivotLabel.HL
							: pv.label == EPivotLabel.LH ? EVw01PivotLabel.LH
							: EVw01PivotLabel.Other;
						if (_Vw01Rules.TriggerPivotMatches(m_side, !pv.isHigh, lbl))
						{
							m_lastPivotConfirmTime = s.Time[0];
							if (ControlMode == EControlMode.DelayEntryBars && m_delayLeft < 0 && controlAdjustDelayBars() > 0)
							{
								m_delayLeft = controlAdjustDelayBars();
								return;
							}
							if (!armNewTrigger(s, pv, vwap, sigma, tick)) return;
						}
					}
				}
				else if (ControlMode == EControlMode.RandomEntry && controlRandomEntry() && double.IsNaN(m_trigger))
				{
					double trig = _Vw01Rules.TriggerPrice(m_side, s.High[0], s.Low[0], tick);
					double pvPx = m_side > 0 ? s.Low[0] : s.High[0];
					if (!armTriggerPrices(trig, pvPx, vwap, sigma, tick)) return;
				}
			}

			if (double.IsNaN(m_trigger)) return;

			// 5. Event blackout: hold off arming/sending while in tier-1 blackout (-2/+10 min)
			if (EventBlackout)
			{
				if (!m_blackoutLogged)
				{
					m_blackoutLogged = true;
					skip("event-blackout", "side(" + m_side + ") tier-1 blackout active");
				}
				if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
				return;
			}

			// 6. Size through the #159 shared three-cap sizer (no arbitrary cap)
			int q = proposeSize(m_side, m_trigger, m_structuralStop, m_widened);
			if (q < 1)
			{
				skip("risk-budget", SizeZeroReason + " side(" + m_side + ") entry(" + _Vw01Rules.Num(m_trigger) + ") stop(" + _Vw01Rules.Num(m_widened) + ")");
				disarmPending();
				m_done = true;
				return;
			}
			if (m_needPlan || q != m_restQty || !GxArmed)
			{
				m_restQty = q;
				m_needPlan = false;
				configureGx(m_side, m_trigger, m_t1, q, out m_plannedT1Skipped);
				ExitMarket mkt = new ExitMarket();
				mkt.Tick = tick;
				try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
				mkt.EntryStop = m_widened; mkt.SignalLow = Bars.Low[0]; mkt.SignalHigh = Bars.High[0];
				mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes();
				string ordName = m_side > 0 ? "VW01LE" : "VW01SE";
				exitPlan(m_side > 0, m_trigger, m_structuralStop, q, mkt, ordName);
				m_armedEntry = true;
			}

			// 7. Send/re-send resting entry stop on every closed Data1 bar while pending
			if (m_side > 0) { if (hostGate(true)) m_leStp.Send(m_trigger, q); }
			else { if (hostGate(false)) m_seStp.Send(m_trigger, q); }
		}

		private void endEpisode(EVw01TouchMode tm)
		{
			m_inEpisode = false;
			m_episodeTradable = false;
			m_episodeBars = 0;
			m_needSeparation = true;
			disarmPending();
			if (_Vw01Rules.EpisodesExhausted(tm, m_episodeNum)) m_done = true;
		}

		private bool armNewTrigger(IInstrument s, _Pivot pv, double vwap, double sigma, double tick)
		{
			double trigger = _Vw01Rules.TriggerPrice(m_side, s.High[0], s.Low[0], tick);
			return armTriggerPrices(trigger, pv.price, vwap, sigma, tick);
		}

		private bool armTriggerPrices(double trigger, double pivotPrice, double vwap, double sigma, double tick)
		{
			trigger = roundPx(EPriceRole.StopEntry, m_side > 0, trigger);   // GX spec rev 1.4 §4.14.4 step 1: the stop entry the harder way (both arm paths)
			double stopSig = m_side > 0 ? StopSigmaLong : StopSigmaShort;
			double structural = roundPx(EPriceRole.Stop, m_side > 0, _Vw01Rules.StructuralStop(m_side, vwap, sigma, stopSig, pivotPrice, tick));   // GX spec rev 1.4 §4.14.4 step 2: the structural stop away from the entry
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, m_side > 0, _Vw01Rules.Widen(m_side, trigger, structural, m_floorTicks * tick));   // GX spec rev 1.4 §4.14.4 step 3: the widened stop re-rounded
			if (!_Vw01Rules.StopOk(m_side, trigger, structural, tick) || !_Vw01Rules.StopOk(m_side, trigger, widened, tick))   // GX spec rev 1.4 §4.14.4 step 4: StopOk on the rounded structural and the rounded widened stop before proposeSize
			{
				double bpvS = 0; try { bpvS = Bars.Info.BigPointValue; } catch (Exception) { }   // risk$/ct on the skip line
				skip("invalid-stop", "side(" + m_side + ") trigger(" + _Vw01Rules.Num(trigger) + ") structuralStop(" + _Vw01Rules.Num(structural) + ") stop(" + _Vw01Rules.Num(widened) + ") not at least 1 tick beyond the trigger"  + ((!(double.IsNaN(widened) || double.IsInfinity(widened)) && m_side * (trigger - widened) > 0) ? " risk$/ct(" + _Vw01Rules.Num(Math.Abs(trigger - widened) * bpvS) + ")" : (!(double.IsNaN(structural) || double.IsInfinity(structural)) && m_side * (trigger - structural) > 0) ? " risk$/ct(" + _Vw01Rules.Num(Math.Abs(trigger - structural) * bpvS) + ")" : (double.IsNaN(widened) || double.IsInfinity(widened)) && (double.IsNaN(structural) || double.IsInfinity(structural)) ? " risk$/ct(n/a: no stop)" : " risk$/ct(n/a: stop on the wrong side of the entry)"));
				disarmPending();
				m_done = true;
				return false;
			}

			double t1 = TargetMode == ETargetMode.SessionHigh ? roundPx(EPriceRole.Target, m_side > 0, m_side > 0 ? rthHighNow() : rthLowNow()) : double.NaN;   // GX spec rev 1.4 §4.14.4 step 5: the target away from the entry
			double b = _Vw01Rules.RewardToRisk(m_side, trigger, widened, t1);
			double dAtr = dailyAtr20();
			double stopPctDaily = (dAtr > 0 && !double.IsNaN(dAtr)) ? Math.Abs(trigger - widened) / dAtr : double.NaN;

			m_trigger = trigger;
			m_structuralStop = structural;
			m_widened = widened;
			m_t1 = t1;
			m_pivotPrice = pivotPrice;
			m_entryRewardR = b;
			m_entryStopPctDailyAtr = stopPctDaily;
			m_needPlan = true;

			var ctx = signalContext(m_side, trigger, widened, t1, pivotPrice);
			logSignal("VW01", m_side, trigger, widened, ctx, true);
			return true;
		}

		// ---- GX configuration & helpers (§5, §5a) ----

		private void configureGx(int side, double entry, double t1, int q, out bool plannedT1Skipped)
		{
			plannedT1Skipped = false;
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.BreakEvenOffsetTicks = 0;
			GxConfig.AddStopMode = AddStopMode;

			if (TargetMode == ETargetMode.SessionHigh)
			{
				if (_Vw01Rules.IsT1Passed(side, entry, t1))
				{
					// Prog §7.2a: T1 already passed at planned entry -> skip T1, trail whole position immediately
					plannedT1Skipped = true;
					GxConfig.TargetMode = PowerLanguage.Function.ETargetMode.None;
					GxConfig.T1Value = 0;
					GxConfig.FinalTargetValue = 0;
					GxConfig.TrailMode = ETrailMode.BarExtreme;
					GxConfig.TrailStart = ETrailStart.Immediately;
				}
				else
				{
					GxConfig.TargetMode = PowerLanguage.Function.ETargetMode.ScaleOutThenRunner;
					GxConfig.T1Mode = ET1Mode.Trigger;
					GxConfig.T1Unit = ETriggerUnit.Points;
					GxConfig.T1Value = Math.Abs(t1 - entry);
					GxConfig.T1ScalePct = 0.5;
					GxConfig.FinalTargetUnit = ETriggerUnit.Points;
					GxConfig.FinalTargetValue = 0;
					GxConfig.SingleLotMode = SingleLotMode;
					GxConfig.TrailMode = ETrailMode.BarExtreme;
					GxConfig.TrailStart = q == 1 && SingleLotMode == ESingleLotMode.RunnerOnly ? ETrailStart.Immediately : ETrailStart.AfterT1;
				}
			}
			else // TargetMode == Trail: no fixed target; EX-04 trail activates at +1R (GX close-based AtTrigger)
			{
				GxConfig.TargetMode = PowerLanguage.Function.ETargetMode.None;
				GxConfig.T1Value = 0;
				GxConfig.FinalTargetValue = 0;
				GxConfig.TrailMode = ETrailMode.BarExtreme;
				GxConfig.TrailStart = ETrailStart.AtTrigger;
				GxConfig.TrailStartUnit = ETriggerUnit.RMultiple;
				GxConfig.TrailStartValue = 1.0;
			}

			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = flatByExchangeHhmm(FlatHHMM);
			GxConfig.MaxHoldDays = 0; GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;
			GxConfig.NewsExitMinutes = NewsExitMinutes > 0 ? NewsExitMinutes : 0;
			GxConfig.ExitControl = EExitControl.None;
		}

		/// <summary>Ettienne 2026-12-20 (all signals): resolve cost floor once per run via optionalCostFloor(1). No cost row = one startup Warning, floor 0 (stop unchanged); cost row = floor enforced; unknown floor on a row or invalid config = Error + throw.</summary>
		private void ensureFloor()
		{
			if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }
		}

		private Dictionary<string, string> signalContext(int side, double trigger, double stop, double t1, double pivotPx)
		{
			var ctx = new Dictionary<string, string>();
			ctx["episode"] = m_episodeNum.ToString(CultureInfo.InvariantCulture);
			ctx["vwap"] = _Vw01Rules.Num(currentVwap());
			ctx["sigma"] = _Vw01Rules.Num(currentSigma());
			ctx["p2Vwap"] = _Vw01Rules.Num(m_rthVwap.ShuffledVwap());
			ctx["smaCtrl"] = _Vw01Rules.Num(m_rthVwap.SmaControl(Vw01RthVwapAccumulator.DefaultSmaControlLength));
			ctx["pivot"] = _Vw01Rules.Num(pivotPx);
			ctx["trigger"] = _Vw01Rules.Num(trigger);
			ctx["stop"] = _Vw01Rules.Num(stop);
			ctx["t1"] = _Vw01Rules.Num(t1);
			ctx["b"] = _Vw01Rules.Num(_Vw01Rules.RewardToRisk(side, trigger, stop, t1));
			double dAtr = dailyAtr20();
			double sp = (dAtr > 0 && !double.IsNaN(dAtr) && !double.IsNaN(stop)) ? Math.Abs(trigger - stop) / dAtr : double.NaN;
			ctx["stopPctDailyAtr"] = _Vw01Rules.Num(sp);
			ctx["targetMode"] = TargetMode.ToString();
			ctx["vwapAnchor"] = VwapAnchor.ToString();
			return ctx;
		}

		private int barMinutes()
		{
			try { if (Bars.Info.Resolution.Type == EResolution.Minute && Bars.Info.Resolution.Size > 0) return (int)Bars.Info.Resolution.Size; }
			catch (Exception) { }
			return m_sig == 1 ? 5 : 1;
		}

		private double minutesToNews()
		{
			if (NewsExitMinutes <= 0) return double.NaN;
			try { var e = EventCalendar; return e != null ? e.MinutesTo(EEventTier.T1) : double.NaN; }
			catch (Exception) { return double.NaN; }
		}

		private bool newsWindow()
		{
			return _Vw01Rules.InNewsExitWindow(minutesToNews(), NewsExitMinutes, barMinutes());
		}

		private double equityNow()
		{
			try { return equityBase(); } catch (Exception) { return double.NaN; }
		}

		private void skip(string reason, string detail)
		{
			if (journalOn()) trace(ETraceLevel.Journal, ID + " SKIP " + reason + ": " + detail);
			noteSkip(ID + " " + reason);
		}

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
			trace(ETraceLevel.Warning, ID + " Warning: event calendar coverage gap on " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
				+ " kinds(" + (kinds.Count > 0 ? string.Join(",", kinds.ToArray()) : "engine disabled or table missing")
				+ ") tier1Blind(" + (tier1.Count > 0 ? string.Join(",", tier1.ToArray()) : "none") + "): trading allowed, the tier-1 blackout cannot see the missing releases");
		}

		// ---- Trade management & EX-04 VWAP trail (§5, §5a) ----

		private void onFill(int pos, double tick)
		{
			m_inTrade = true; m_done = true; m_armedEntry = false;
			m_side = pos > 0 ? +1 : -1;
			m_fill = StrategyInfo.AvgEntryPrice;
			m_mfe = 0; m_mae = 0;
			m_netAtEntry = NetProfit;
			m_tradeQty = Math.Abs(pos);
			m_lastPosAbs = Math.Abs(pos);
			m_t1Logged = false; m_t1Filled = false; m_t1Skipped = m_plannedT1Skipped;
			m_lastStopLogged = double.NaN;
			m_addCount = 0; m_addInEpisode = false; m_addNeedSep = true; m_addPending = false;
			GxInvalidate = false; GxTrailLow = double.NaN; GxTrailHigh = double.NaN;

			if (m_plannedT1Skipped && traceOn(ETraceLevel.Info))
			{
				double past = tick > 0 && !double.IsNaN(m_t1) ? Math.Abs(m_fill - m_t1) / tick : 0;
				trace(ETraceLevel.Info, "VW01 Info: T1-SKIPPED side(" + (m_side > 0 ? "+1" : "-1")
					+ ") fill(" + _Vw01Rules.Num(m_fill) + ") t1(" + _Vw01Rules.Num(m_t1)
					+ ") past(" + past.ToString("0", CultureInfo.InvariantCulture) + ") qty(" + m_tradeQty
					+ ") action(trail-all)");
			}
		}

		private void manage(bool sig, int pos, double tick)
		{
			double fav = m_side > 0 ? Bars.High[0] - m_fill : m_fill - Bars.Low[0];
			double adv = m_side > 0 ? m_fill - Bars.Low[0] : Bars.High[0] - m_fill;
			if (fav > m_mfe) m_mfe = fav;
			if (adv > m_mae) m_mae = adv;

			// Detect add fill (position grew in same direction)
			int absPos = Math.Abs(pos);
			if (absPos > m_lastPosAbs && m_addPending)
			{
				int added = absPos - m_lastPosAbs;
				onAddFill(added, tick);
			}
			m_lastPosAbs = absPos;

			if (!sig) return;

			// EX-04 VWAP trail update on closed 5m bars
			double vwap = currentVwap();
			if (double.IsNaN(vwap)) return;
			int off = m_side > 0 ? TrailOffsetTicksLong : TrailOffsetTicksShort;
			double hostLvl = _Vw01Rules.GxVwapTrailHostLevel(m_side, vwap, off, tick);
			if (m_side > 0) { GxTrailLow = hostLvl; GxTrailHigh = double.PositiveInfinity; }
			else { GxTrailHigh = hostLvl; GxTrailLow = double.NegativeInfinity; }

			// Explicit 5m close beyond VWAP -/+ offsetTicks while trail is active -> market exit next bar (EX-04)
			ExitPosition p = GxPosition;
			if (p != null && p.TrailOn && _Vw01Rules.VwapLossClose(m_side, Sig.Close[0], vwap, off, tick))
				GxInvalidate = true;
		}

		private void onAddFill(int addedQty, double tick)
		{
			m_addPending = false;
			m_addInEpisode = false;
			m_addNeedSep = true;
			m_addCount++;
			m_fill = StrategyInfo.AvgEntryPrice;
			ExitPosition p = GxPosition;
			if (p != null)
			{
				double bpv = 1.0;
				try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
				// Same old-segment R close as _GenericExit.OnAdd / OpenPnl (before lots, quantity, stop or SegmentOneR change).
				double openPnl = 0;
				for (int i = 0; i < p.Lots.Count; i++) { ExitLot lot = p.Lots[i]; openPnl += (p.Long ? Bars.Close[0] - lot.Fill : lot.Fill - Bars.Close[0]) * bpv * lot.Qty; }
				double segOpen = p.SegmentRealized + openPnl;
				if (p.SegmentOneR > 0) p.ClosedSegmentR += segOpen / p.SegmentOneR;
				p.SegmentRealized = 0;
				p.AddCount = m_addCount;
				p.OpenQty = Math.Abs(StrategyInfo.MarketPosition);
				p.SegmentQty = p.OpenQty;
				p.Lots.Add(new ExitLot { Fill = m_addTrigger, Qty = addedQty });
				if (AddStopMode == EAddStopMode.RaiseToAddLow && !double.IsNaN(m_addStop))
				{
					bool through;
					p.Stop = ExitSession.Tighten(p.Long, p.Stop, m_addStop, Bars.Close[0], tick, out through);
					if (through) p.TrailThroughNext = true;
				}
				double segR = Math.Abs(Bars.Close[0] - p.Stop);
				if (segR > 0)
				{
					m_oneR = segR;
					p.SegmentOneR = segR * bpv * p.SegmentQty;
					if (p.SegmentOneR > p.PeakRiskDollars) p.PeakRiskDollars = p.SegmentOneR;
				}
			}
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " ADD n(" + m_addCount + ") side(" + m_side + ") qty(" + addedQty
					+ ") px(" + _Vw01Rules.Num(m_addTrigger) + ") stop(" + _Vw01Rules.Num(p != null ? p.Stop : m_addStop) + ")");
		}

		private void manageAdds(bool sig, int pos, double tick)
		{
			ExitPosition p = GxPosition;
			if (p == null || !(p.T1Filled || p.T1Skipped || TargetMode == ETargetMode.Trail)) return;
			if (m_addCount >= MaxAdds || m_declassified || EventBlackout || newsWindow()) { m_addPending = false; return; }
			TimeSpan et = ToEastern(Bars.Time[0]).TimeOfDay;
			if (!isRthBar(Bars.Time[0]) || !_Vw01Rules.BeforeEntryCutoff(et, EntryEndHHMM)) { m_addPending = false; return; }

			if (sig)
			{
				IInstrument s = Sig;
				double vwap = currentVwap(), sigma = currentSigma();
				if (double.IsNaN(vwap) || !(sigma >= 0)) return;
				double touchBand = m_side > 0 ? TouchBandSigmaLong : TouchBandSigmaShort;
				double stopSig = m_side > 0 ? StopSigmaLong : StopSigmaShort;
				int maxBars = m_side > 0 ? EpisodeMaxBarsLong : EpisodeMaxBarsShort;

				if (m_addNeedSep)
				{
					if (_Vw01Rules.SeparatedFromZone(m_side, s.High[0], s.Low[0], vwap, sigma, touchBand)) m_addNeedSep = false;
					else return;
				}
				if (!m_addInEpisode)
				{
					if (!_Vw01Rules.InTouchZone(m_side, s.High[0], s.Low[0], vwap, sigma, touchBand)) return;
					m_addInEpisode = true; m_addEpisodeBars = 0; m_addPending = false;
				}
				m_addEpisodeBars++;
				if (_Vw01Rules.EpisodeFailed(m_side, s.Close[0], vwap, sigma, stopSig) || m_addEpisodeBars > maxBars)
				{
					m_addInEpisode = false; m_addPending = false; m_addNeedSep = true; return;
				}

				_PriceActionEngine pa = PriceActionEngine;
				if (pa != null && pa.IsWarm)
				{
					_Pivot pv = m_side > 0 ? (pa.NewPivotLow ? pa.LastLow(0) : null) : (pa.NewPivotHigh ? pa.LastHigh(0) : null);
					if (pv != null && s.Time[0] != m_addLastPivotTime)
					{
						EVw01PivotLabel lbl = pv.label == EPivotLabel.HL ? EVw01PivotLabel.HL
							: pv.label == EPivotLabel.LH ? EVw01PivotLabel.LH
							: EVw01PivotLabel.Other;
						if (_Vw01Rules.TriggerPivotMatches(m_side, !pv.isHigh, lbl))
						{
							m_addLastPivotTime = s.Time[0];
							double addMinR = m_side > 0 ? AddMinRLong : AddMinRShort;
							if (!_Vw01Rules.AddProfitGateOk(m_side, s.Close[0], StrategyInfo.AvgEntryPrice, addMinR, m_oneR)) return;
							double trig = roundPx(EPriceRole.StopEntry, m_side > 0, _Vw01Rules.TriggerPrice(m_side, s.High[0], s.Low[0], tick));   // GX spec rev 1.4 §4.14.4 step 1 (adds too): the add stop entry the harder way and its stop candidate away from it, before the add risk check
							EVw01AddStopMode asm = AddStopMode == EAddStopMode.KeepCurrent ? EVw01AddStopMode.KeepCurrent : EVw01AddStopMode.RaiseToAddLow;
							double candStop = roundPx(EPriceRole.Stop, m_side > 0, _Vw01Rules.AddStopCandidate(m_side, asm, p.Stop, pv.price, tick));
							double bpv = 1.0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
							if (SizingMode == ESizingMode.ThreeCap && !_Vw01Rules.AddOpenRiskOk(m_side, Math.Abs(pos), StrategyInfo.AvgEntryPrice, AddContracts, trig, candStop, bpv, equityNow(), RiskPct))
							{
								skip("add-risk", "side(" + m_side + ") add(" + (m_addCount + 1) + ") exceeds RiskPct(" + _Vw01Rules.Num(RiskPct) + ")");
								return;
							}
							m_addTrigger = trig; m_addPivot = pv.price; m_addStop = candStop; m_addPending = true;
							portfolioArmAdd(m_side, trig, candStop, AddContracts, m_addCount + 1, candStop);
						}
					}
				}
			}

			if (!m_addPending) return;
			if (m_side > 0)
			{
				if (m_addCount == 0) { if (hostGate(true)) m_la1.Send(m_addTrigger, AddContracts); }
				else { if (hostGate(true)) m_la2.Send(m_addTrigger, AddContracts); }
			}
			else
			{
				if (m_addCount == 0) { if (hostGate(false)) m_sa1.Send(m_addTrigger, AddContracts); }
				else { if (hostGate(false)) m_sa2.Send(m_addTrigger, AddContracts); }
			}
		}

		private void afterExitBar(int pos)
		{
			ExitPosition p = GxPosition;
			if (p == null) return;
			m_t1Filled = p.T1Filled;
			m_t1Skipped = m_t1Skipped || p.T1Skipped;
			if (m_oneR <= 0 && p.InitialRPrice > 0) m_oneR = p.InitialRPrice;
			if (p.Qty > 0 && m_tradeQty <= 0) m_tradeQty = p.Qty;
			if (!journalOn()) return;
			if (!m_t1Logged && p.T1Filled)
			{
				m_t1Logged = true;
				trace(ETraceLevel.Journal, ID + " T1 side(" + m_side + ") qty(" + p.T1Qty + ") px(" + _Vw01Rules.Num(p.T1Level) + ")");
			}
			if (p.TrailOn && !double.IsNaN(m_lastStopLogged) && p.Stop != m_lastStopLogged)
				trace(ETraceLevel.Journal, ID + " TRAIL side(" + m_side + ") stop(" + _Vw01Rules.Num(p.Stop) + ") vwap(" + _Vw01Rules.Num(currentVwap()) + ")");
			m_lastStopLogged = p.Stop;
		}

		private void onFlat()
		{
			string reason = GxLastCloseReason ?? "";
			string r = reason == "INVALIDATE" ? "INVALIDATION" : reason;
			if (string.IsNullOrEmpty(r)) r = Environment.ApplicationCode == EApplicationCode.Portfolio ? "MM" : "UNKNOWN";
			double pnl = NetProfit - m_netAtEntry;
			double rDollars = m_oneR * Bars.Info.BigPointValue * Math.Max(1, m_tradeQty);
			double px = lastExitPrice();
			if (r == "NEWS" && journalOn())
				trace(ETraceLevel.Journal, ID + " NEWS-EXIT t(" + Bars.Time[0].ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ") lead(" + NewsExitMinutes + ") pos(" + m_side + ") px(" + _Vw01Rules.Num(px) + ")");
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Vw01Rules.Num(px)
					+ ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") b(" + _Vw01Rules.Num(m_entryRewardR)
					+ ") stopPctDailyAtr(" + _Vw01Rules.Num(m_entryStopPctDailyAtr)
					+ ") t1Filled(" + (m_t1Filled ? 1 : 0) + ") t1Skipped(" + (m_t1Skipped ? 1 : 0)
					+ ") adds(" + m_addCount + ") declassified(" + (m_declassified ? 1 : 0) + ")");
			clearPending();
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
			ensureFloor();
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") classify(" + ClassifyHHMM
				+ ") touchMode(" + TouchMode + ") lvnSkip(" + (LvnSkip ? "on" : "off")
				+ ") acceptAcross(" + (AcceptAcrossExit ? "on" : "off") + " " + AcceptAcrossClosesLong + "/" + AcceptAcrossClosesShort
				+ ") vwapAnchor(" + VwapAnchor + ") targetMode(" + TargetMode + ") singleLot(" + SingleLotMode
				+ ") addMode(" + AddMode + " max " + MaxAdds + " qty " + AddContracts + " minR " + _Vw01Rules.Num(AddMinRLong) + "/" + _Vw01Rules.Num(AddMinRShort) + " stop " + AddStopMode
				+ ") policy(" + AcceptancePolicy + ") maxTradePct(" + _Vw01Rules.Num(MaxSingleTradeNetProfitPct) + ") outlierPct(" + _Vw01Rules.Num(OutlierRemovalPct)
				+ ") costFloor(on) floorTicks(" + m_floorTicks + ") roll(" + RollDetection
				+ ") evtCoverage(" + (EventConfig.allowPartialCoverage ? "partial" : "strict")
				+ ") newsExitMin(" + (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off")
				+ ") holdoutCut(2025-01-01) detail(" + (m_sig == 1 ? "5m" : "1m") + ") signal(Data" + m_sig + " 5m)"
				+ " sizing(sizer " + SizingMode + " risk " + _Vw01Rules.Num(RiskPct * 100) + "% of equity, allocation and ADV caps: see SIZE Info config)"
				+ " control(" + ControlArm + ")");
		}

		private bool entryCutoff()
		{
			bool open = !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat);
			if (open && etToExchangeHhmm(FlatHHMM) != gxRegularFlatByHhmm())
				open = !gxPastFlatCutoff(etToExchangeHhmm(FlatHHMM), NoEntryMinutesBeforeFlat);
			if (GxConfig.SessionExit == ESessionExit.HoldOvernight || open) return false;
			DateTime day = GlobexDate(Bars.Time[0]);
			if (day != m_cutoffLogDay) { m_cutoffLogDay = day; if (journalOn()) trace(ETraceLevel.Journal, "entry blocked: " + gxEntryCutoffNote(flatByExchangeHhmm(FlatHHMM), NoEntryMinutesBeforeFlat)); }
			noteSkip("entry window (flat-by)");
			return true;
		}

		private bool hostGate(bool buy)
		{
			if (entryCutoff()) return false;
			return true;
		}
	}
}
#endif
