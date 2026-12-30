// ## 1. Identity
// Catalogue ID: OF-01
// ID mapping: OF-01 -> _OF_01_StackedImbalanceRetest.Strategy.CS (class _OF_01_StackedImbalanceRetest).
// Name: OF-01 stacked imbalance zone first-test retest (Dale p.76), with Keller renewed-aggression variant K
// Header version: 2
// Rules version: spec 06 rev 1.7 (full-spec GX rebuild; shared rules programme overview).
// Study class: _OF_01_StackedImbalanceRetest
// File: sandbox/_OF_01_StackedImbalanceRetest.Strategy.CS
// Stage: sandbox
// Owner approval: Approved for Batch 1 full-spec rebuild; SHORT SIDE UNCONFIRMED — testing must confirm short-side trades (Prog §7.9 item 11)
//
// ## 2. Provenance
// Source: specs/strategies/06-of-01-stacked-imbalance-retest.md (rev 1.7), specs/strategies/00-programme-overview.md, specs/batch1-full-spec-plan.md, Trader Dale Volume Profile & Order Flow p.76, Keller 6.3, catalogue OF-01.
// Taken from the source: 30m zones from summed 5m footprints (ratio 300%, stack 3, minVol 1), arm after a move away, first test only, limit at the zone's near edge, stop beyond the zone inside a 10-20% daily ATR band, T1 short of the next HVN, half off at T1, aggression trail on new imbalances, absorption / divergence freeze, flow-warning exit, 15:55 ET flat; variant K renewed aggression with trend-day sizing.
// Research assumption: SHORT SIDE UNCONFIRMED — testing must confirm short-side trades (Prog §7.9 item 11). Zone life 5 sessions, RTH-only zone bars, 09:45-15:00 ET window, one filled trade per side per session, BehindHvn fallback and the escape filter composite are PROPOSED items per spec 06 §14.
//
// ## 3. Hypothesis
// Mechanism: a stack of diagonal imbalances marks a price band where one side hit the book aggressively; when price leaves and comes back for the first time, the same initiators defend their average price, so the first retest of the band offers a small-risk entry toward the next high-volume node.
// Link: specs/strategies/06-of-01-stacked-imbalance-retest.md.
//
// ## 4. Trade walkthrough
// Trigger: six closed 5m footprints (Globex :00/:30 aligned) are summed into a 30m footprint; each separate run of >= MinStack buying imbalances (ratio 3.0, minVol 1) on an RTH zone bar becomes a zone [run low, run high]. The zone arms after MinAwayBars whole 30m bars entirely above it. From the next closed 5m bar inside 09:45-15:00 ET the plan is frozen and limit OF01LE rests at the zone high.
// Management: stop = zone low - StopBufferTicks, kept inside [StopMinAtrPct, StopMaxAtrPct] x daily ATR14 (Skip or ClampFixed); the cost floor is an absolute minimum. T1 = nearest HVN low above entry + 1 tick in Composite(1, 5) - 2 ticks (no HVN -> skip), MinRR 1.0. Shared #159 sizer.
// Exit: embedded GX. floor(q/2) at T1 (OF01LT1); the runner trails one-way under each new 5m buying imbalance (cluster low - TrailBufferTicks); absorption against the trade or a price/delta divergence freezes the trail; an opposite sell stack with negative delta exits at market (FLOW-WARN). FlatBy 15:55 ET, optional news exit and time stop.
// First test: the first touch spends the zone, filled or not (ETH touch, no limit working, outside the window).
// Variant K (EntryMode = KellerRenewed): the first RTH test opens a KAggressionBars watch; a bar that holds the zone with a fresh same-side imbalance or delta reasserting triggers a market entry next bar (OF01LK); T1 = drive extreme - 1 tick, runner to the nearer naked POC / HVN edge; full size only on a VW-01 trend day in the trade direction, else q = 1 exiting at T1.
// Short (SHORT SIDE UNCONFIRMED — testing must confirm short-side trades (Prog §7.9 item 11)): mirror from selling stacks; limit OF01SE at the zone low; stop above the zone high.
//
// ## 5. Timing
// Signal evaluated: closed Data1 5-minute bars; zones on completed zone-TF buckets.
// Order sent: limit OF01LE / OF01SE re-sent each closed bar while armed; variant K market OF01LK / OF01SK; GX stop, T1 limit and market exits.
// Can fill: the next bar or later (the first-test bar can fill the resting limit). IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one direction; one position at a time (the armed zone nearest the close is worked). Adds: none (spec 06 §5).
// Re-entry: never on the same zone (first test only); one filled trade per side per Globex session.
// Same session after a stop: only from another zone on the other side.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES, then @NQ. No symbol is hard-coded.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 5-minute (spec 06 §2; 30-minute only as fallback a) dxFeed continuous unadjusted, 24h Globex template, with a tick-built footprint (MC bid/ask level sets) on Data1.
// Data1: 5-minute bars with footprint. Build Volume On = Trade Volume on futures (Tick Count logs Error and throws at startup through the shared base guard; Tick Count on a stock / ETF / forex chart runs with no exception and no Warning). Tests use data through 2024-12-31 only.
// Further series: 1-day series on AdvDataStream required when SizingMode = ThreeCap.
// Warmup: TargetProfileSessions sessions of profiles and DailyAtrLength daily bars.
//
// ## 9. Entry and filters
// All of these must be true: armed untested zone, Side allows the direction, RTH bar inside EntryStartHHMM <= t < EntryEndHHMM, before the flat-by cutoff minus NoEntryMinutesBeforeFlat, not a roll-window day, not in EventBlackout or the NewsExitMinutes window, the side's trade not yet filled this session, valid frozen plan (band, cost floor, target, R:R), shared sizer q >= 1.
// Skip when: side-off, cap, window, news-window, event-blackout, roll-window, stop-out-of-band, floor-above-band, daily-atr-warmup, invalid-stop, no-hvn, rr-too-low, no-travel, risk-budget, quality, opposing-stack, no-aggression, stale, mid-value.
// Entry cutoff: no entry outside 09:45-15:00 ET (defaults) or within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = min(qA, qR, qV) (programme overview §7.8.1), or FixedContracts in mechanics mode. No arbitrary position-size cap; variant K's q = 1 on a non-trend day is the spec 06 §5a rule.
// Risk limit: qR keeps q x stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity; q < 1 skips with SKIP risk-budget naming risk$ and the budget.
// Size is never shrunk to fit a stop: yes. Cost floor: optionalCostFloor(1) resolved once per run (m_floorResolved, reset in resetRun) — a symbol with no cost row logs one Warning at startup and no cost floor applies (Ettienne 2026-12-20); symbols with a cost row enforce the floor as an absolute minimum stop distance.
//
// ## 11. Orders, execution, and costs
// Entry order: OF01LE (Buy Limit) / OF01SE (SellShort Limit); variant K OF01LK (Buy Market) / OF01SK (SellShort Market).
// Exit orders: embedded GX prefix OF01 (OF01LS/SS, OF01LT1/ST1, OF01LX/SX). GX FlatBy: flat at 15:55 ET (early-close aware).
// Fill assumption: resting limit orders; market orders fill next bar. IOG is off.
// Costs: MultiCharts commission and slippage. Stop distance is floored via optionalCostFloor(1).
//
// ## 12. Trade management
// While open: embedded GX (exitBar), aggression trail via GxTrailLow/GxTrailHigh, flow-warning exit via GxInvalidate, warning freeze, news exit via GxMinutesToNews, optional TimeStopBars.
//
// ## 13. Exits
// Exit orders: embedded GX exitPlan and exitBar. Same-bar precedence (GX): MM force-close -> stop -> T1 -> news exit -> FlatBy -> roll -> FLOW-WARN (INVALIDATE) -> time stop.
// Hard stop: structural (zone edge or BehindHvn) inside the daily-ATR band and at least the cost floor; frozen at entry, then only tightened by the trail.
// Target: floor(q/2) at T1, runner trailed (variant K: runner target at the next structure). q = 1 follows SingleLotMode.
// Time exit: intraday FlatBy at 15:55 ET (early-close aware). No overnight.
// Invalidation: flow-warning exit (opposite stack + adverse delta).
//
// ## 14. Regimes
// Suitable: sessions with directional initiative and clean returns to fresh imbalance zones.
// Unsuitable: balanced sessions churning through zones, roll windows, tier-1 macro blackouts.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "OF").
// Engines enabled: F-OF order flow (Footprint, BarDelta, Absorption; MC bid/ask Prefer; quality <= High), M-VP Own RTH developing profile, Composite and NakedPocs, M-EVENT tier-1 blackout, M-INSTR cost floor and rolls, M-DAILY ATR(DailyAtrLength), embedded GX, shared #159 sizer.
// Engine settings enabled: set in Create/StartCalc. RollDetection = Table (the CME roll-date table from the Data1 profile, contract years 2000-2035, RollTableFromProfile; Off on a non-futures symbol). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: closed bars only; zones exist from the close of their zone-TF bar.
// Repaint: Not applicable.
// Survivorship: Not applicable.
// Rolls: RollDetection Table; a roll clears all zones; roll-window days take no entry.
// Data quality: footprints below High quality (TickRule / BarUpDown) are never used. Not yet verified natively on a chart.
// Other: SHORT SIDE UNCONFIRMED — testing must confirm short-side trades (Prog §7.9 item 11). Spec-vs-GX note: GX evaluates FlatBy before INVALIDATE, so on the 15:55 bar a FLOW-WARN exit reports FLATBY (spec 06 lists the warning exit first); shared _GenericExit is left untouched.
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below (spec 06 sections 6, 8.1 and 8.2). An invalid input logs Error and the run takes no trades.
// Fixed or research-tuned: EntryMode, ContextMode, EscapeFilter, StopBasis, StopOutOfBandMode, TargetMode, CloseTopFrac and VolFloorPct are research-tuned (registered variants); the rest is fixed.
//
// Input: Side
// Purpose: direction filter: which zones may be traded
// Default: Both
// Units: ESide
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly cancels selling (resistance) zones with OF-01 Info: SKIP side-off; ShortOnly cancels buying zones
// Interactions: one filled trade per side per session
// Fixed or research-tuned: fixed
//
// Input: EntryMode
// Purpose: entry variant
// Default: ZoneLimit
// Units: EEntryMode
// Range: ZoneLimit, KellerRenewed
// Effect: ZoneLimit rests limit OF01LE at the zone high (OF01SE at the zone low) on the first test; KellerRenewed (variant K) waits for renewed same-side aggression after the test and enters at market next bar (OF01LK / OF01SK), with T1 at the drive extreme - 1 tick, the runner to the nearer naked POC / HVN edge and trend-day sizing
// Interactions: VolFloorPct (variant K registers 0.70), KAggressionBarsLong / KAggressionBarsShort, EscapeFilter
// Fixed or research-tuned: research-tuned (registered variant K)
//
// Input: ImbalanceRatio
// Purpose: diagonal imbalance ratio (ask at price vs bid one tick lower, and the mirror)
// Default: 3.0 (300%)
// Units: ratio
// Range: >= 3.0 (the engine floor; otherwise Error, no trades)
// Effect: larger needs stronger one-sided aggression for each imbalance
// Interactions: MinStackLong / MinStackShort, minVol 1 (fixed constant, Dale Minimal Imbalance Volume 0)
// Fixed or research-tuned: fixed (Dale)
//
// Input: MinStackLong / MinStackShort
// Purpose: consecutive same-side imbalance prices that form a zone
// Default: 3 / 3
// Units: price levels
// Range: 3..5 (otherwise Error, no trades)
// Effect: larger gives fewer, stronger zones; variant K trail rungs also need this many
// Interactions: ImbalanceRatio, VolFloorPct
// Fixed or research-tuned: fixed (§8.2 pair)
//
// Input: ZoneTfMinutes
// Purpose: zone timeframe: Data1 footprints are summed into Globex-aligned buckets of this length
// Default: 30
// Units: minutes
// Range: 5 or 30, and a multiple of the Data1 minutes (otherwise Error / layout Warning, no trades)
// Effect: 30 sums six 5m footprints into one 30m footprint (:00/:30 aligned); 5 uses each 5m footprint
// Interactions: MinAwayBarsLong / MinAwayBarsShort, ContextBars
// Fixed or research-tuned: fixed (Dale p.76 30m zones)
//
// Input: MinAwayBarsLong / MinAwayBarsShort
// Purpose: consecutive whole zone-TF bars beyond the zone that arm it (move away)
// Default: 1 / 1
// Units: zone-TF bars
// Range: 1..2 (otherwise Error, no trades)
// Effect: larger waits for a cleaner move away before the limit may rest
// Interactions: ZoneTfMinutes
// Fixed or research-tuned: fixed (§8.2 pair)
//
// Input: ZoneMaxSessions
// Purpose: zone life in Globex sessions before it expires untested
// Default: 5
// Units: sessions
// Range: 1..10 (otherwise Error, no trades)
// Effect: shorter forgets old zones sooner (CANCEL reason expired)
// Interactions: ZoneMaxAgeMinutes, rolls (a roll clears all zones)
// Fixed or research-tuned: fixed (PROPOSED)
//
// Input: ContextMode
// Purpose: optional one-way-move context filter on new zones
// Default: Off
// Units: EContextMode
// Range: Off, OneWayMove
// Effect: OneWayMove keeps a zone only when the zone-TF close moved at least ContextAtr x ATR14(zone TF) over ContextBars bars in the zone's direction
// Interactions: ContextAtrLong / ContextAtrShort, ContextBars
// Fixed or research-tuned: research-tuned (Dale context, off by default)
//
// Input: ContextAtrLong / ContextAtrShort
// Purpose: one-way move size for ContextMode OneWayMove
// Default: 1.5 / 1.5
// Units: x ATR14 of the zone timeframe
// Range: > 0 (otherwise Error, no trades)
// Effect: larger needs a stronger move before the zone counts
// Interactions: ContextMode, ContextBars
// Fixed or research-tuned: fixed (§8.2 pair)
//
// Input: ContextBars
// Purpose: look-back for the one-way move
// Default: 4
// Units: zone-TF bars
// Range: 1..20 (otherwise Error, no trades)
// Effect: longer measures the move over more bars
// Interactions: ContextMode
// Fixed or research-tuned: fixed (PROPOSED)
//
// Input: KAggressionBarsLong / KAggressionBarsShort
// Purpose: variant K: Data1 bars after the first test in which renewed same-side aggression must appear
// Default: 3 / 3
// Units: Data1 bars
// Range: 1..12 (otherwise Error, no trades)
// Effect: no trigger within the window spends the zone (CANCEL no-aggression)
// Interactions: EntryMode = KellerRenewed
// Fixed or research-tuned: fixed (§8.2 pair)
//
// Input: ZoneMaxAgeMinutes
// Purpose: optional zone age limit in minutes
// Default: 0 (off)
// Units: minutes
// Range: >= 0 (0 = off; otherwise Error, no trades)
// Effect: a zone older than this is cancelled stale
// Interactions: ZoneMaxSessions
// Fixed or research-tuned: fixed (PROPOSED)
//
// Input: EscapeFilter
// Purpose: Keller 6.3 escape filter on new zones
// Default: false
// Units: bool
// Range: true, false
// Effect: true cancels a zone that formed inside value (no VAH/VAL escape of Composite(1, 3) and no LVN overlap) with CANCEL mid-value
// Interactions: EntryMode
// Fixed or research-tuned: research-tuned (variant K)
//
// Input: StopBasis
// Purpose: structural stop basis
// Default: ZoneEdge
// Units: EStopBasis
// Range: ZoneEdge, BehindHvn
// Effect: ZoneEdge = zone low - StopBufferTicks (short: zone high + buffer); BehindHvn = behind the nearest HVN beyond the zone, falling back to the zone edge when there is none
// Interactions: StopBufferTicksLong / StopBufferTicksShort, stop band
// Fixed or research-tuned: research-tuned
//
// Input: StopBufferTicksLong / StopBufferTicksShort
// Purpose: ticks beyond the zone edge (or HVN) for the structural stop
// Default: 1 / 1
// Units: ticks
// Range: >= 0 (otherwise Error, no trades)
// Effect: larger widens the stop
// Interactions: StopBasis, stop band, optionalCostFloor(1)
// Fixed or research-tuned: fixed (§8.2 pair)
//
// Input: DailyAtrLength
// Purpose: daily ATR length for the Dale stop band (M-DAILY DailyConfig.atrLength)
// Default: 14
// Units: daily bars
// Range: >= 1 (otherwise Error, no trades)
// Effect: longer smooths the band
// Interactions: StopMinAtrPctLong / StopMinAtrPctShort, StopMaxAtrPctLong / StopMaxAtrPctShort
// Fixed or research-tuned: fixed (Dale)
//
// Input: StopMinAtrPctLong / StopMinAtrPctShort
// Purpose: stop band floor as a fraction of the daily ATR
// Default: 0.10 / 0.10
// Units: fraction of daily ATR, 0 to 1 (1 = 100%)
// Range: (0, 1] and <= the band ceiling (otherwise Error, no trades)
// Effect: a structural stop tighter than this skips (Skip) or is widened to it (ClampFixed)
// Interactions: StopOutOfBandMode, optionalCostFloor(1)
// Fixed or research-tuned: fixed (§8.2 pair)
//
// Input: StopMaxAtrPctLong / StopMaxAtrPctShort
// Purpose: stop band ceiling as a fraction of the daily ATR
// Default: 0.20 / 0.20
// Units: fraction of daily ATR, 0 to 1 (1 = 100%)
// Range: (0, 1] and >= the band floor (otherwise Error, no trades)
// Effect: a structural stop wider than this skips (Skip) or is tightened to it (ClampFixed); a cost floor above the ceiling always skips (floor-above-band)
// Interactions: StopOutOfBandMode, optionalCostFloor(1)
// Fixed or research-tuned: fixed (§8.2 pair)
//
// Input: StopOutOfBandMode
// Purpose: what happens when the structural stop is outside the band
// Default: Skip
// Units: EStopBandMode
// Range: Skip, ClampFixed
// Effect: Skip spends the zone with SKIP stop-out-of-band; ClampFixed moves the stop to the nearest band edge
// Interactions: stop band inputs
// Fixed or research-tuned: research-tuned
//
// Input: TargetMode
// Purpose: T1 structure
// Default: DaleHvn
// Units: ETargetMode
// Range: DaleHvn, FixedR
// Effect: DaleHvn = low of the nearest HVN above entry + 1 tick in Composite(1, TargetProfileSessions) minus TargetOffsetTicks (none -> SKIP no-hvn); FixedR = entry + TargetR x stop distance; variant K ignores this (drive extreme - 1 tick)
// Interactions: TargetProfileSessions, TargetOffsetTicksLong / TargetOffsetTicksShort, MinRRLong / MinRRShort, TargetRLong / TargetRShort
// Fixed or research-tuned: research-tuned (registered FixedR variant)
//
// Input: TargetProfileSessions
// Purpose: sessions in the composite profile that supplies HVNs (target, BehindHvn stop, variant K runner)
// Default: 5
// Units: sessions
// Range: 1..20 (otherwise Error, no trades)
// Effect: more sessions gives broader, more stable nodes
// Interactions: TargetMode, StopBasis
// Fixed or research-tuned: fixed (PROPOSED)
//
// Input: TargetOffsetTicksLong / TargetOffsetTicksShort
// Purpose: ticks short of the HVN edge for T1 and the variant K runner
// Default: 2 / 2
// Units: ticks
// Range: >= 0 (otherwise Error, no trades)
// Effect: larger takes profit earlier
// Interactions: TargetMode
// Fixed or research-tuned: fixed (§8.2 pair)
//
// Input: MinRRLong / MinRRShort
// Purpose: minimum reward to risk at the planned entry
// Default: 1.0 / 1.0
// Units: R
// Range: > 0 (otherwise Error, no trades)
// Effect: a lower plan spends the zone with SKIP rr-too-low
// Interactions: TargetMode, stop band
// Fixed or research-tuned: fixed (§8.2 pair)
//
// Input: TargetRLong / TargetRShort
// Purpose: T1 distance in R for TargetMode = FixedR
// Default: 1.0 / 1.0
// Units: R
// Range: > 0 (otherwise Error, no trades)
// Effect: larger moves T1 farther
// Interactions: TargetMode
// Fixed or research-tuned: fixed (§8.2 pair)
//
// Input: TrailBufferTicksLong / TrailBufferTicksShort
// Purpose: ticks beyond the aggression cluster for the runner trail
// Default: 1 / 1
// Units: ticks
// Range: >= 0 (otherwise Error, no trades)
// Effect: larger trails looser; candidate = cluster low - buffer (short: cluster high + buffer), one-way through GX
// Interactions: WarnFreeze
// Fixed or research-tuned: fixed (§8.2 pair)
//
// Input: WarnExit
// Purpose: warning exit: an opposite qualified stack and bar delta against the trade exit at market
// Default: true
// Units: bool
// Range: true, false
// Effect: true exits with reason FLOW-WARN (GxInvalidate)
// Interactions: WarnFreeze
// Fixed or research-tuned: fixed
//
// Input: WarnFreeze
// Purpose: warning freeze: absorption against the trade or a price/delta divergence freezes the trail
// Default: true
// Units: bool
// Range: true, false
// Effect: true stops the trail tightening for the rest of the trade
// Interactions: WarnExit, TrailBufferTicksLong / TrailBufferTicksShort
// Fixed or research-tuned: fixed
//
// Input: CloseTopFrac
// Purpose: Cat-CloseTop variant: the zone bar must close in the top (bottom for shorts) fraction of its range
// Default: 0 (off)
// Units: fraction of the zone bar range, 0 to 1 (1 = 100%)
// Range: [0, 1) (otherwise Error, no trades)
// Effect: 0.30 reproduces the old sandbox port's close-location filter
// Interactions: none
// Fixed or research-tuned: research-tuned (variant)
//
// Input: VolFloorPct
// Purpose: real-volume floor: the stack's average row volume must reach this percentile of the zone bar's row volumes
// Default: 0 (off)
// Units: fraction (percentile), 0 to 1 (0.70 = 70th percentile)
// Range: [0, 1] (otherwise Error, no trades)
// Effect: larger keeps only heavy-volume stacks; variant K registers 0.70 (spec 06 lists it as 70)
// Interactions: EntryMode
// Fixed or research-tuned: research-tuned (variant K)
//
// Input: TimeStopBars
// Purpose: optional time stop on Data1 bars (GX TimeStopBars)
// Default: 0 (off)
// Units: Data1 bars
// Range: >= 0 (0 = off; otherwise Error, no trades)
// Effect: exits a trade that has not resolved within N bars
// Interactions: GX precedence
// Fixed or research-tuned: fixed (PROPOSED)
//
// Input: SingleLotMode
// Purpose: target vs runner behaviour when the sized quantity q == 1
// Default: ExitAtT1
// Units: ESingleLotMode
// Range: ExitAtT1, RunnerOnly
// Effect: ExitAtT1 exits the single lot at T1; RunnerOnly skips T1 and trails the single lot; variant K on a non-trend day always exits at T1
// Interactions: shared sizer q, EntryMode
// Fixed or research-tuned: fixed
//
// Input: EntryStartHHMM
// Purpose: first ET time (Data1 bar close stamp) at which an entry may be sent
// Default: 945
// Units: ET HHMM
// Range: valid clock < EntryEndHHMM (otherwise Error, no trades)
// Effect: later delays entries after the open
// Interactions: EntryEndHHMM
// Fixed or research-tuned: fixed (spec 06 §4)
//
// Input: EntryEndHHMM
// Purpose: ET time from which no entry is sent (window is start <= t < end)
// Default: 1500
// Units: ET HHMM
// Range: valid clock > EntryStartHHMM (otherwise Error, no trades)
// Effect: a zone tested outside the window is spent with TEST ... missed-no-order
// Interactions: EntryStartHHMM, NoEntryMinutesBeforeFlat
// Fixed or research-tuned: fixed (spec 06 §4)
//
// Input: NewsExitMinutes
// Purpose: minutes before a tier-1 scheduled release to flatten and stop sending limits
// Default: 0 (off)
// Units: minutes
// Range: 0..120 (otherwise Error, no trades)
// Effect: > 0 flattens via GX NEWS and spends a zone that would rest a limit inside the window
// Interactions: EventConfig tier-1 blackout (-2/+10 min)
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
// Purpose: maximum initial trade risk as a fraction of equity on the planned stop (qR cap)
// Default: 0.01 (1%)
// Units: fraction of equity, 0 to 1 (1 = 100%)
// Range: (0, 1] (otherwise Error, no trades)
// Effect: caps q x stop distance x BigPointValue <= RiskPct x equity; q < 1 logs SKIP risk-budget with risk$ and the budget
// Interactions: SizingMode, optionalCostFloor(1), stop band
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
// Effect: ignored in ThreeCap mode; trades FixedContracts in mechanics mode so the 50/50 scale-out can be exercised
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
// Effect: routes ControlMode to the _CustomSignal control infrastructure; None runs the normal rules
// Interactions: logSignal ctx carries zoneAtr14 for the K-FL shifted-zone control
// Fixed or research-tuned: fixed (research control)
//
// Input: AcceptancePolicy
// Purpose: offline evaluator acceptance policy tag recorded in CFG
// Default: CatalogueDefault
// Units: EAcceptancePolicy
// Range: CatalogueDefault, BigWinnerTrend
// Effect: journaled in the CFG line for offline evaluation
// Interactions: MaxSingleTradeNetProfitPct, OutlierRemovalPct
// Fixed or research-tuned: fixed
//
// Input: MaxSingleTradeNetProfitPct
// Purpose: offline evaluator single-trade net profit cap fraction recorded in CFG
// Default: 0.1 (10%)
// Units: fraction, 0 to 1 (1 = 100%)
// Range: (0, 1] (otherwise Error, no trades)
// Effect: journaled in the CFG line for offline evaluation
// Interactions: AcceptancePolicy
// Fixed or research-tuned: fixed
//
// Input: OutlierRemovalPct
// Purpose: offline evaluator top-winner outlier removal fraction recorded in CFG
// Default: 0.01 (1%)
// Units: fraction, 0 to 1 (1 = 100%)
// Range: (0, 0.1] (otherwise Error, no trades)
// Effect: journaled in the CFG line for offline evaluation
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
// Predeclared before any result was read: yes. No result for this file has been read.
// catalogue-default: judge this file by its catalogue kill (catalogue section 2.3 and the A2 generic kill).
// big-winner-trend: Not applied
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: Not yet verified
// Window used: a run, when one exists, uses data through 2024-12-31 only.
// Holdout stays unviewed.
//
// ## 20. Edge monitoring
// A person reads this section. It does not place orders and it does not change parameters.
// Expectancy: Not yet verified
// No automatic retune. No autonomous live trading.
//
// ## 21. Log diagnostics
// journalArm name: OF01LE / OF01SE (variant K OF01LK / OF01SK).
// logSignal tag: OF01
// Lines: OF-01 CFG, OF-01 ZONE, OF-01 ARM, OF-01 TEST, OF-01 CANCEL, OF-01 PLAN, OF-01 KTRIG, OF-01 CLASSIFY, OF-01 WARN, OF-01 T1, OF-01 TRAIL, OF-01 NEWS-EXIT, OF-01 EXIT, OF-01 Info: SKIP <reason>, OF01 Info: T1-SKIPPED (GX).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal).
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay.
// Market tag: futures-only
// SHORT SIDE UNCONFIRMED — testing must confirm short-side trades (Prog §7.9 item 11)
// IOG is disabled.



using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	// Pure OF-01 rules (spec 06 rev 1.7), free of MultiCharts types so tests/Of01Tests can run them off MultiCharts (OF01_OFFMC).
	// side = +1 long (buying stack = support tested from above), -1 short (selling stack = resistance tested from below).
	// SHORT SIDE UNCONFIRMED — testing must confirm short-side trades (Prog §7.9 item 11)
	internal enum EOf01EntryMode { ZoneLimit, KellerRenewed }
	internal enum EOf01TargetMode { DaleHvn, FixedR }
	internal enum EOf01StopBasis { ZoneEdge, BehindHvn }
	internal enum EOf01BandMode { Skip, ClampFixed }
	internal enum EOf01Band { Ok, ClampTight, ClampWide, SkipTight, SkipWide, FloorAboveBand, NoAtr, InvalidStop }
	internal enum EOf01Test { None, Working, MissedNoOrder, OutsideRth, KWatch }
	internal enum EOf01KTrigger { None, Imbalance, Delta }

	/// <summary>One diagonal imbalance on a (summed) footprint ladder: price, side (+1 buy / -1 sell) and its ladder row.</summary>
	internal struct Of01Imb
	{
		public double Price; public int Side; public long Row;
		public Of01Imb(double price, int side, long row) { Price = price; Side = side; Row = row; }
	}

	/// <summary>A run (cluster) of consecutive same-side imbalance prices: [Lo, Hi], Count levels, Side.</summary>
	internal sealed class Of01Run
	{
		public double Lo, Hi; public long LoRow, HiRow; public int Count, Side;
	}

	/// <summary>
	/// Spec 06 §2: a strategy-local footprint ladder that sums the bid/ask rows ({price, bid, ask}, _OrderFlow.FootprintBar.Rows())
	/// of every Data1 footprint in one zone-TF bucket (six 5m bars = one 30m footprint). Bid = sell volume, Ask = buy volume
	/// (footprint naming). Quality is the worst part quality (as the int of _OrderFlow.FlowQuality: 0 Exact .. 4 Unknown); a part
	/// with no ladder breaks the bucket (no zones from it).
	/// </summary>
	internal sealed class Of01Ladder
	{
		public readonly SortedDictionary<long, double[]> Rows = new SortedDictionary<long, double[]>();
		public double Tick;
		public int Parts;
		public int WorstQuality;
		public bool Broken;
		public double Open = double.NaN, High = double.NaN, Low = double.NaN, Close = double.NaN;
		public DateTime End = DateTime.MinValue;

		public void Clear()
		{
			Rows.Clear(); Parts = 0; WorstQuality = 0; Broken = false;
			Open = High = Low = Close = double.NaN; End = DateTime.MinValue;
		}
		public long Row(double price) { return (long)Math.Round(price / Tick); }
		public double Bid(long row) { double[] v; return Rows.TryGetValue(row, out v) ? v[0] : 0; }
		public double Ask(long row) { double[] v; return Rows.TryGetValue(row, out v) ? v[1] : 0; }
		public double Volume(long row) { double[] v; return Rows.TryGetValue(row, out v) ? v[0] + v[1] : 0; }
		public bool HasLadder { get { return !Broken && Rows.Count > 0 && Tick > 0; } }
		public long LoRow { get { foreach (var k in Rows.Keys) return k; return 0; } }
		public long HiRow { get { long h = 0; foreach (var k in Rows.Keys) h = k; return h; } }

		/// <summary>Adds one Data1 bar: OHLC, close time, its footprint rows ({price, bid, ask}) and quality (0..4). rows null/empty = no ladder.</summary>
		public void AddBar(double open, double high, double low, double close, DateTime end, IList<double[]> rows, double tick, int quality)
		{
			if (Parts == 0) Open = open;
			if (double.IsNaN(High) || high > High) High = high;
			if (double.IsNaN(Low) || low < Low) Low = low;
			Close = close; End = end;
			Parts++;
			if (quality > WorstQuality) WorstQuality = quality;
			if (tick > 0) Tick = tick;
			if (rows == null || rows.Count == 0 || !(Tick > 0)) { Broken = true; WorstQuality = 4; return; }
			foreach (double[] r in rows)
			{
				if (r == null || r.Length < 3) continue;
				long k = Row(r[0]);
				double[] v;
				if (!Rows.TryGetValue(k, out v)) { v = new double[2]; Rows[k] = v; }
				v[0] += r[1]; v[1] += r[2];
			}
		}
	}

	/// <summary>Wilder ATR on closed bars (zone-TF context filter, spec 06 §4 item 4).</summary>
	internal sealed class Of01Atr
	{
		private readonly int m_len; private int m_n; private double m_sum, m_atr = double.NaN, m_prevClose = double.NaN;
		public Of01Atr(int length) { m_len = Math.Max(1, length); }
		public double Value { get { return m_atr; } }
		public void Reset() { m_n = 0; m_sum = 0; m_atr = double.NaN; m_prevClose = double.NaN; }
		public void Add(double high, double low, double close)
		{
			double tr = high - low;
			if (!double.IsNaN(m_prevClose)) tr = Math.Max(tr, Math.Max(Math.Abs(high - m_prevClose), Math.Abs(low - m_prevClose)));
			m_prevClose = close;
			m_n++;
			if (m_n < m_len) { m_sum += tr; return; }
			if (m_n == m_len) { m_sum += tr; m_atr = m_sum / m_len; return; }
			m_atr = (m_atr * (m_len - 1) + tr) / m_len;
		}
	}

	/// <summary>
	/// One stacked-imbalance zone (spec 06 §4 / §5a): created on a closed zone-TF bar, armed after MinAwayBars whole zone-TF bars beyond
	/// it, spent on its first test (first test only, Dale p.76), whether or not an order filled.
	/// </summary>
	internal sealed class Of01Zone
	{
		public int Id, Side, Levels, AgeSessions, AwayCount, KBars;
		public double Lo, Hi;
		public DateTime ZoneTime;              // close time of the zone-TF bar
		public bool Armed, Spent, LimitSent, Planned, KWatch, Opposing;
		public double Extreme = double.NaN;    // long: highest high since the zone bar; short: lowest low (drive extreme)
		public double Entry = double.NaN, Structural = double.NaN, Stop = double.NaN, T1 = double.NaN, Runner = double.NaN, Rr = double.NaN, DailyAtr = double.NaN;
		public EOf01Band Band = EOf01Band.Ok;
		public string Quality = "", Context = "off";
		public DateTime TestTime = DateTime.MinValue;

		/// <summary>One completed zone-TF bar after the zone bar: counts consecutive whole bars beyond the zone (long: low above zone hi;
		/// short: high below zone lo). True on the bar that arms the zone (spec 06 §4 item 3).</summary>
		public bool StepAway(double high, double low, int minAwayBars)
		{
			if (Spent || Armed) return false;
			bool away = Side > 0 ? low > Hi : high < Lo;
			AwayCount = away ? AwayCount + 1 : 0;
			if (AwayCount >= Math.Max(1, minAwayBars)) { Armed = true; return true; }
			return false;
		}

		/// <summary>Drive extreme since the zone bar (variant K T1 and real travel).</summary>
		public void Track(double high, double low)
		{
			if (Side > 0) { if (double.IsNaN(Extreme) || high > Extreme) Extreme = high; }
			else if (double.IsNaN(Extreme) || low < Extreme) Extreme = low;
		}

		/// <summary>
		/// First-test step on a closed Data1 bar after arming (spec 06 §4 item 5): long low <= zone hi, short high >= zone lo. The
		/// limit sent on the previous bar (LimitSent) was working on this bar. ZoneLimit: the zone is spent here, filled or not;
		/// Working = the limit was working, MissedNoOrder = no limit was working (outside the window, in a position, another zone chosen),
		/// OutsideRth = an ETH test (spends the zone, no entry). KellerRenewed: an RTH test opens the aggression watch (KWatch).
		/// </summary>
		public EOf01Test Test(double high, double low, bool rth, bool kMode)
		{
			bool working = LimitSent;
			LimitSent = false;
			if (!Armed || Spent || KWatch) return EOf01Test.None;
			bool hit = Side > 0 ? low <= Hi : high >= Lo;
			if (!hit) return EOf01Test.None;
			if (!rth) { Spent = true; return EOf01Test.OutsideRth; }
			if (kMode) { KWatch = true; KBars = 0; return EOf01Test.KWatch; }
			Spent = true;
			return working ? EOf01Test.Working : EOf01Test.MissedNoOrder;
		}
	}

	internal static class _Of01Rules
	{
		public static int Minutes(int hhmm) { return (hhmm / 100) * 60 + (hhmm % 100); }

		public static bool ValidClock(int hhmm)
		{
			if (hhmm < 0 || hhmm > 2359) return false;
			return hhmm % 100 <= 59;
		}

		public static string Num(double v)
		{
			if (double.IsNaN(v)) return "NaN";
			if (double.IsPositiveInfinity(v)) return "Inf";
			if (double.IsNegativeInfinity(v)) return "-Inf";
			return v.ToString("0.#####", CultureInfo.InvariantCulture);
		}

		private static bool Finite(double v) { return !double.IsNaN(v) && !double.IsInfinity(v); }

		// ---- Footprint rules (Dale pp.74-76; same diagonal rule as _OrderFlow.Imbalances, base-class-spec VPF-5) ----

		/// <summary>Diagonal imbalances on a summed ladder: buy at row r when Ask[r] >= ratio x Bid[r-1] and Ask[r] >= minVol (r above the
		/// ladder low); sell at r when Bid[r] >= ratio x Ask[r+1] and Bid[r] >= minVol (r below the ladder high). ratio is floored at 3.0
		/// and minVol at 1, as the engine. An untraded diagonal inside the ladder counts (infinite ratio); a ladder edge never does.</summary>
		public static List<Of01Imb> Imbalances(Of01Ladder fp, double ratio, double minVol)
		{
			var res = new List<Of01Imb>();
			if (fp == null || !fp.HasLadder) return res;
			ratio = Math.Max(3.0, ratio);
			minVol = Math.Max(1.0, minVol);
			long lo = fp.LoRow, hi = fp.HiRow;
			for (long r = lo; r <= hi; r++)
			{
				double ask = fp.Ask(r), bid = fp.Bid(r);
				if (r > lo && ask >= minVol && ask >= ratio * fp.Bid(r - 1)) res.Add(new Of01Imb(r * fp.Tick, +1, r));
				if (r < hi && bid >= minVol && bid >= ratio * fp.Ask(r + 1)) res.Add(new Of01Imb(r * fp.Tick, -1, r));
			}
			return res;
		}

		/// <summary>Runs of consecutive same-side imbalance rows with at least minLen levels (buy runs first, each side low to high).</summary>
		public static List<Of01Run> Clusters(IList<Of01Imb> imbs, double tick, int minLenBuy, int minLenSell)
		{
			var res = new List<Of01Run>();
			if (imbs == null) return res;
			foreach (int side in new[] { +1, -1 })
			{
				var rows = new List<long>();
				foreach (Of01Imb i in imbs) if (i.Side == side) rows.Add(i.Row);
				rows.Sort();
				int minLen = Math.Max(1, side > 0 ? minLenBuy : minLenSell);
				int a = 0;
				while (a < rows.Count)
				{
					int b = a;
					while (b + 1 < rows.Count && rows[b + 1] == rows[b] + 1) b++;
					if (b - a + 1 >= minLen)
						res.Add(new Of01Run { LoRow = rows[a], HiRow = rows[b], Lo = rows[a] * tick, Hi = rows[b] * tick, Count = b - a + 1, Side = side });
					a = b + 1;
				}
			}
			return res;
		}

		/// <summary>Stacked runs (zones): at least minStack (floored at 3, Dale "cluster size 3") consecutive imbalances per side.</summary>
		public static List<Of01Run> Stacks(IList<Of01Imb> imbs, double tick, int minStackBuy, int minStackSell)
		{
			return Clusters(imbs, tick, Math.Max(3, minStackBuy), Math.Max(3, minStackSell));
		}

		/// <summary>True when the ladder has a stacked run of the given side (warning exit / opposing stack).</summary>
		public static bool HasStack(IList<Of01Run> stacks, int side)
		{
			if (stacks == null) return false;
			foreach (Of01Run r in stacks) if (r.Side == side) return true;
			return false;
		}

		/// <summary>Nearest-rank percentile (frac 0..1) of the traded row volumes (bid + ask > 0) of the ladder; NaN when empty.</summary>
		public static double RowVolumePercentile(Of01Ladder fp, double frac)
		{
			if (fp == null || !fp.HasLadder) return double.NaN;
			var v = new List<double>();
			foreach (var kv in fp.Rows) { double t = kv.Value[0] + kv.Value[1]; if (t > 0) v.Add(t); }
			if (v.Count == 0) return double.NaN;
			v.Sort();
			int idx = (int)Math.Ceiling(Math.Max(0, Math.Min(1, frac)) * v.Count) - 1;
			if (idx < 0) idx = 0;
			if (idx >= v.Count) idx = v.Count - 1;
			return v[idx];
		}

		/// <summary>VolFloorPct (fraction, 0 = off; 0.70 = the 70th percentile): every level of the run trades at least that percentile.</summary>
		public static bool VolFloorOk(Of01Ladder fp, Of01Run run, double volFloorFrac)
		{
			if (!(volFloorFrac > 0)) return true;
			double p = RowVolumePercentile(fp, volFloorFrac);
			if (double.IsNaN(p)) return false;
			for (long r = run.LoRow; r <= run.HiRow; r++) if (fp.Volume(r) < p) return false;
			return true;
		}

		/// <summary>CloseTopFrac (0 = off): a buying zone bar closes in its upper frac of the range, a selling one in its lower frac.</summary>
		public static bool CloseLocationOk(int side, double high, double low, double close, double frac)
		{
			if (!(frac > 0)) return true;
			double rng = high - low;
			if (!(rng > 0)) return false;
			return side > 0 ? (close - low) / rng >= 1 - frac : (high - close) / rng >= 1 - frac;
		}

		// ---- Zone-TF buckets (Globex-aligned :00 / :30) ----

		/// <summary>Bucket start of a bar stamped at its close time: the close minus one tick of time, floored to tfMinutes.</summary>
		public static DateTime BucketStart(DateTime close, int tfMinutes)
		{
			DateTime t = close.AddTicks(-1);
			int tf = Math.Max(1, tfMinutes);
			int minuteOfDay = t.Hour * 60 + t.Minute;
			return t.Date.AddMinutes(minuteOfDay / tf * tf);
		}

		/// <summary>True when a bar closing at this time completes its tfMinutes bucket.</summary>
		public static bool IsBucketEnd(DateTime close, int tfMinutes)
		{
			int tf = Math.Max(1, tfMinutes);
			return close.Second == 0 && close.Millisecond == 0 && (close.Hour * 60 + close.Minute) % tf == 0;
		}

		// ---- Zone life, context, escape (spec 06 §4 items 2-5, §5a) ----

		/// <summary>Cancel before fill: long close < zone lo - 1 tick; short close > zone hi + 1 tick (a sliced origin, Keller).</summary>
		public static bool SlicedClose(int side, double close, double zoneLo, double zoneHi, double tick)
		{
			return side > 0 ? close < zoneLo - tick - 1e-9 : close > zoneHi + tick + 1e-9;
		}

		public static bool ZoneExpired(int ageSessions, int zoneMaxSessions) { return ageSessions >= Math.Max(1, zoneMaxSessions); }

		public static bool ZoneStale(double ageMinutes, int zoneMaxAgeMinutes) { return zoneMaxAgeMinutes > 0 && ageMinutes > zoneMaxAgeMinutes; }

		/// <summary>OneWayMove context: the zone-TF close moved at least k x ATR14(zone TF) in the trade direction over ContextBars bars.</summary>
		public static bool ContextOk(int side, double closeNow, double closeAgo, double atr, double k)
		{
			if (!Finite(closeNow) || !Finite(closeAgo) || !(atr > 0)) return false;
			return side > 0 ? closeNow - closeAgo >= k * atr : closeAgo - closeNow >= k * atr;
		}

		public static bool Overlaps(double aLo, double aHi, double bLo, double bHi) { return aLo <= bHi && bLo <= aHi; }

		/// <summary>Escaped-balance filter (Keller 6.3): long zone lo >= VAH, short zone hi <= VAL, or the zone overlaps an LVN.</summary>
		public static bool EscapeOk(int side, double zoneLo, double zoneHi, double vah, double val, IList<double> lvnLows, IList<double> lvnHighs)
		{
			if (side > 0 && vah > 0 && zoneLo >= vah) return true;
			if (side < 0 && val > 0 && zoneHi <= val) return true;
			if (lvnLows != null && lvnHighs != null)
				for (int i = 0; i < Math.Min(lvnLows.Count, lvnHighs.Count); i++)
					if (Overlaps(zoneLo, zoneHi, lvnLows[i], lvnHighs[i])) return true;
			return false;
		}

		// ---- Prices: rounding away from the entry (Prog §7.9 item 3) ----

		/// <summary>GX spec rev 1.4 §4.14.4 step 4: the stop is at least 1 tick beyond the planned entry; tick-relative tolerance 1e-6 x tick.</summary>
		public static bool StopOk(int side, double entry, double stop, double tick)
		{
			if (double.IsNaN(entry) || double.IsNaN(stop)) return false;
			double tol = 1e-6 * tick;
			return side > 0 ? stop <= entry - tick + tol : side < 0 && stop >= entry + tick - tol;
		}
		/// <summary>Skip-log rule (Ettienne): risk$/ct at a rounded stop, or n/a with the reason when it cannot be computed.</summary>
		public static string RiskCt(int side, double entry, double stop, double bpv)
		{
			if (double.IsNaN(entry) || double.IsInfinity(entry)) return "n/a: no entry price";
			if (double.IsNaN(stop) || double.IsInfinity(stop)) return "n/a: no stop";
			if (!(side * (entry - stop) > 0)) return "n/a: stop on or across the entry";
			if (!(bpv > 0)) return "n/a: no big point value";
			return Num(Math.Abs(entry - stop) * bpv);
		}
		public static double RoundDown(double px, double tick) { return tick > 0 ? Math.Floor(px / tick + 1e-9) * tick : px; }
		public static double RoundUp(double px, double tick) { return tick > 0 ? Math.Ceiling(px / tick - 1e-9) * tick : px; }

		/// <summary>Planned entry = the near edge: long zone hi, short zone lo.</summary>
		public static double EntryEdge(int side, double zoneLo, double zoneHi) { return side > 0 ? zoneHi : zoneLo; }

		/// <summary>Structural stop beyond the far edge: long zone lo - buffer ticks, short zone hi + buffer ticks (Dale p.136).</summary>
		public static double StructuralStop(int side, double zoneLo, double zoneHi, int bufferTicks, double tick)
		{
			return side > 0 ? RoundDown(zoneLo - bufferTicks * tick, tick) : RoundUp(zoneHi + bufferTicks * tick, tick);
		}

		/// <summary>StopBasis BehindHvn: long below the low edge of the HVN that contains the zone (overlapping; the lowest such low) or
		/// else the nearest HVN entirely below it; short above the high edge of the mirror node. NaN when no such node.</summary>
		public static double BehindHvnStop(int side, double zoneLo, double zoneHi, IList<double> nodeLows, IList<double> nodeHighs, int bufferTicks, double tick)
		{
			if (nodeLows == null || nodeHighs == null) return double.NaN;
			int n = Math.Min(nodeLows.Count, nodeHighs.Count);
			double best = double.NaN; bool overlap = false;
			for (int i = 0; i < n; i++)
			{
				double lo = nodeLows[i], hi = nodeHighs[i];
				bool ov = Overlaps(zoneLo, zoneHi, lo, hi);
				if (side > 0)
				{
					if (ov) { if (!overlap || lo < best) best = lo; overlap = true; }
					else if (!overlap && hi < zoneLo && (double.IsNaN(best) || lo > best)) best = lo;
				}
				else
				{
					if (ov) { if (!overlap || hi > best) best = hi; overlap = true; }
					else if (!overlap && lo > zoneHi && (double.IsNaN(best) || hi < best)) best = hi;
				}
			}
			if (double.IsNaN(best)) return double.NaN;
			return side > 0 ? RoundDown(best - bufferTicks * tick, tick) : RoundUp(best + bufferTicks * tick, tick);
		}

		/// <summary>
		/// Dale p.136 stop band and the cost floor (spec 06 §5): d = |entry - structural stop| must lie in [minPct, maxPct] x daily ATR.
		/// Skip mode skips (SkipTight / SkipWide); ClampFixed moves d to the nearest band edge. The cost floor (floorPoints; 0 = no cost
		/// row, stop unchanged) is an absolute minimum; a floor above the band ceiling skips (FloorAboveBand). The final stop is rounded
		/// away from the entry.
		/// </summary>
		public static EOf01Band Band(int side, double entry, double structuralStop, double dailyAtr, double minPct, double maxPct,
			EOf01BandMode mode, double floorPoints, double tick, out double stop)
		{
			stop = double.NaN;
			double d0 = side > 0 ? entry - structuralStop : structuralStop - entry;
			if (!Finite(d0) || !(d0 > 0)) return EOf01Band.InvalidStop;
			if (!(dailyAtr > 0)) return EOf01Band.NoAtr;
			double lo = minPct * dailyAtr, hi = maxPct * dailyAtr;
			double d = d0;
			EOf01Band res = EOf01Band.Ok;
			if (d0 < lo - 1e-9)
			{
				if (mode == EOf01BandMode.Skip) return EOf01Band.SkipTight;
				d = lo; res = EOf01Band.ClampTight;
			}
			else if (d0 > hi + 1e-9)
			{
				if (mode == EOf01BandMode.Skip) return EOf01Band.SkipWide;
				d = hi; res = EOf01Band.ClampWide;
			}
			if (floorPoints > hi + 1e-9) return EOf01Band.FloorAboveBand;
			if (d < floorPoints) d = floorPoints;
			stop = side > 0 ? RoundDown(entry - d, tick) : RoundUp(entry + d, tick);
			return res;
		}

		/// <summary>DaleHvn T1 (pp.124-128): long = the nearest HVN above with low edge > entry + 1 tick, T1 = its low - offset ticks;
		/// short = the nearest HVN below with high edge < entry - 1 tick, T1 = its high + offset ticks. NaN = no HVN (skip no-hvn).</summary>
		public static double HvnTarget(int side, double entry, IList<double> nodeLows, IList<double> nodeHighs, int offsetTicks, double tick)
		{
			if (nodeLows == null || nodeHighs == null) return double.NaN;
			double best = double.NaN;
			for (int i = 0; i < Math.Min(nodeLows.Count, nodeHighs.Count); i++)
			{
				if (side > 0) { double e = nodeLows[i]; if (e > entry + tick + 1e-9 && (double.IsNaN(best) || e < best)) best = e; }
				else { double e = nodeHighs[i]; if (e < entry - tick - 1e-9 && (double.IsNaN(best) || e > best)) best = e; }
			}
			if (double.IsNaN(best)) return double.NaN;
			return side > 0 ? RoundUp(best - offsetTicks * tick, tick) : RoundDown(best + offsetTicks * tick, tick);
		}

		/// <summary>FixedR T1: entry +/- r x d, rounded away from the entry.</summary>
		public static double FixedRTarget(int side, double entry, double stop, double r, double tick)
		{
			double d = Math.Abs(entry - stop);
			return side > 0 ? RoundUp(entry + r * d, tick) : RoundDown(entry - r * d, tick);
		}

		public static double RewardToRisk(int side, double entry, double stop, double t1)
		{
			double d = Math.Abs(entry - stop);
			if (!(d > 0) || !Finite(t1)) return double.NaN;
			return side > 0 ? (t1 - entry) / d : (entry - t1) / d;
		}

		// ---- Aggression trail and warnings (Dale pp.129-131; spec 06 §5 / §5a) ----

		/// <summary>
		/// Aggression trail candidate on a closed 5m bar: long = the highest (lowest price of a same-side imbalance cluster) that is above
		/// the current stop and above entry, minus bufferTicks; short = the lowest (highest price of a selling cluster) below stop and entry,
		/// plus bufferTicks. A cluster is one lone imbalance or a run (with >= MinStack stacked levels the run's far price is used).
		/// minLen = 1 for the Dale trail, = MinStack for variant K chained-origin rungs. NaN when nothing tightens the stop.
		/// </summary>
		public static double TrailCandidate(int side, IList<Of01Run> clusters, double stop, double entry, int bufferTicks, double tick, int minLen)
		{
			if (clusters == null) return double.NaN;
			double best = double.NaN;
			foreach (Of01Run c in clusters)
			{
				if (c.Side != side || c.Count < Math.Max(1, minLen)) continue;
				if (side > 0)
				{
					if (!(c.Lo > stop && c.Lo > entry)) continue;
					double cand = c.Lo - bufferTicks * tick;
					if (double.IsNaN(best) || cand > best) best = cand;
				}
				else
				{
					if (!(c.Hi < stop && c.Hi < entry)) continue;
					double cand = c.Hi + bufferTicks * tick;
					if (double.IsNaN(best) || cand < best) best = cand;
				}
			}
			if (double.IsNaN(best)) return double.NaN;
			return (side > 0 ? best > stop : best < stop) ? best : double.NaN;
		}

		/// <summary>GX BarExtreme trail moves the stop to (host level - 1 tick) long / (host level + 1 tick) short, caps it one tick inside
		/// the close and only tightens (TRAIL-THROUGH when the candidate is at or through the close, Prog §7.3). Host level for a candidate.</summary>
		public static double GxTrailHostLevel(int side, double candidate, double tick) { return side > 0 ? candidate + tick : candidate - tick; }

		public static double TightenOneWay(int side, double currentStop, double candidate)
		{
			if (double.IsNaN(candidate)) return currentStop;
			if (double.IsNaN(currentStop)) return candidate;
			return side > 0 ? Math.Max(currentStop, candidate) : Math.Min(currentStop, candidate);
		}

		/// <summary>Price/delta divergence warning: long bar high > highest high since entry while bar delta < 0; short mirror.</summary>
		public static bool DivergenceWarn(int side, double high, double low, double extremeSinceEntry, double barDelta)
		{
			if (!Finite(extremeSinceEntry) || !Finite(barDelta)) return false;
			return side > 0 ? high > extremeSinceEntry && barDelta < 0 : low < extremeSinceEntry && barDelta > 0;
		}

		/// <summary>Warning exit: an opposite stacked imbalance in the bar and bar delta against the trade (long: sell stack and delta < 0).</summary>
		public static bool FlowWarnExit(int side, bool oppositeStack, double barDelta)
		{
			if (!oppositeStack || !Finite(barDelta)) return false;
			return side > 0 ? barDelta < 0 : barDelta > 0;
		}

		// ---- Variant K (Keller B1 Ch 6.3) ----

		/// <summary>Real travel: the drive from the near edge to its extreme before the test is at least 1 x ATR5 (Data1 ATR14).</summary>
		public static bool KTravelOk(int side, double extreme, double zoneLo, double zoneHi, double atr5)
		{
			if (!Finite(extreme) || !(atr5 > 0)) return false;
			return side > 0 ? extreme - zoneHi >= atr5 : zoneLo - extreme >= atr5;
		}

		/// <summary>Renewed same-side aggression on a closed bar that holds the zone (long close >= zone lo; short close <= zone hi): a fresh
		/// same-side diagonal imbalance, or bar delta reasserting (long delta > 0 after a negative-delta bar; short mirror).</summary>
		public static EOf01KTrigger KTrigger(int side, double close, double zoneLo, double zoneHi, bool freshSameSideImbalance, double barDelta, double prevBarDelta)
		{
			bool holds = side > 0 ? close >= zoneLo : close <= zoneHi;
			if (!holds) return EOf01KTrigger.None;
			if (freshSameSideImbalance) return EOf01KTrigger.Imbalance;
			if (Finite(barDelta) && Finite(prevBarDelta) && (side > 0 ? barDelta > 0 && prevBarDelta < 0 : barDelta < 0 && prevBarDelta > 0)) return EOf01KTrigger.Delta;
			return EOf01KTrigger.None;
		}

		/// <summary>Variant K T1: the drive extreme -/+ 1 tick (long highest high - 1 tick; short lowest low + 1 tick).</summary>
		public static double KT1(int side, double driveExtreme, double tick) { return side > 0 ? driveExtreme - tick : driveExtreme + tick; }

		/// <summary>Variant K runner: the nearer, beyond T1, of the nearest naked POC and the next HVN's near edge, minus (long) / plus (short)
		/// the target offset. NaN when neither exists beyond T1 (the runner then exits by the trail / warnings / session).</summary>
		public static double KRunnerTarget(int side, double t1, IList<double> nakedPocs, IList<double> nodeLows, IList<double> nodeHighs, int offsetTicks, double tick)
		{
			double best = double.NaN;
			if (nakedPocs != null)
				foreach (double p in nakedPocs)
					if (p > 0 && (side > 0 ? p > t1 : p < t1) && (double.IsNaN(best) || (side > 0 ? p < best : p > best))) best = p;
			if (nodeLows != null && nodeHighs != null)
				for (int i = 0; i < Math.Min(nodeLows.Count, nodeHighs.Count); i++)
				{
					double e = side > 0 ? nodeLows[i] : nodeHighs[i];
					if ((side > 0 ? e > t1 : e < t1) && (double.IsNaN(best) || (side > 0 ? e < best : e > best))) best = e;
				}
			if (double.IsNaN(best)) return double.NaN;
			double r = side > 0 ? RoundUp(best - offsetTicks * tick, tick) : RoundDown(best + offsetTicks * tick, tick);
			return (side > 0 ? r > t1 : r < t1) ? r : double.NaN;
		}

		/// <summary>
		/// Trend-day classifier (variant K size rule; a local copy of the VW-01 rule, spec 03 §4 item 1 / §5a, _Vw01Rules.ClassifyDay, with
		/// the VW-01 default thresholds, because a sandbox file compiles on its own). +1 trend-up, -1 trend-down, 0 unclassified.
		/// </summary>
		public static int ClassifyDay(int closesBelowVwap, int closesAboveVwap, double slopePerBar, double devPoc, double ibPoc, double atr5,
			int maxCloses, double slopeAtr, double pocMigAtr)
		{
			if (!(atr5 > 0) || double.IsNaN(slopePerBar) || double.IsNaN(devPoc) || double.IsNaN(ibPoc)) return 0;
			double pocMig = devPoc - ibPoc;
			if (closesBelowVwap <= maxCloses && slopePerBar > slopeAtr * atr5 && pocMig >= pocMigAtr * atr5) return +1;
			// SHORT SIDE UNCONFIRMED — testing must confirm short-side trades (Prog §7.9 item 11)
			if (closesAboveVwap <= maxCloses && slopePerBar < -slopeAtr * atr5 && pocMig <= -pocMigAtr * atr5) return -1;
			return 0;
		}

		/// <summary>Variant K size (Keller "full size only on a confirmed trend day, at most a scalp in balance"): the sizer's q on a trend day in
		/// the trade's direction, else one contract (the scalp, which exits whole at T1). 0 stays 0 (the sizer skip).</summary>
		public static int KellerQty(int sizerQty, int side, int trendDay)
		{
			if (sizerQty < 1) return 0;
			return trendDay == side ? sizerQty : 1;
		}

		// ---- Window, news, caps ----

		/// <summary>Entry window on the send bar's ET close stamp: EntryStartHHMM <= t < EntryEndHHMM (an order sent on the 15:00 bar would
		/// work after 15:00).</summary>
		public static bool InEntryWindow(int etMinutes, int entryStartHHMM, int entryEndHHMM)
		{
			return etMinutes >= Minutes(entryStartHHMM) && etMinutes < Minutes(entryEndHHMM);
		}

		public static bool InNewsExitWindow(double minutesTo, int newsExitMinutes, int barMinutes)
		{
			if (newsExitMinutes <= 0 || double.IsNaN(minutesTo)) return false;
			return minutesTo > 0 && minutesTo < newsExitMinutes + barMinutes;
		}

		/// <summary>At most one filled trade per side per session (spec 06 §4 item 9).</summary>
		public static bool SideCapReached(int side, int longFills, int shortFills) { return side > 0 ? longFills >= 1 : shortFills >= 1; }

		/// <summary>Zone TF / Data1 layout: Data1 minute bars of 5 or 30 minutes and ZoneTfMinutes in {5, 30}, a multiple of the Data1 size.</summary>
		public static bool LayoutOk(int data1Minutes, int zoneTfMinutes)
		{
			if (zoneTfMinutes != 5 && zoneTfMinutes != 30) return false;
			if (data1Minutes != 5 && data1Minutes != 30) return false;
			return zoneTfMinutes % data1Minutes == 0;
		}

		public static List<string> Validate(
			double imbalanceRatio, int minStackLong, int minStackShort, int zoneTfMinutes, int minAwayLong, int minAwayShort,
			int zoneMaxSessions, double contextAtrLong, double contextAtrShort, int contextBars, int kAggLong, int kAggShort,
			int zoneMaxAgeMinutes, int stopBufLong, int stopBufShort, int dailyAtrLength,
			double stopMinLong, double stopMinShort, double stopMaxLong, double stopMaxShort,
			int targetProfileSessions, int targetOffLong, int targetOffShort, double minRrLong, double minRrShort,
			double targetRLong, double targetRShort, int trailBufLong, int trailBufShort,
			double closeTopFrac, double volFloorPct, int timeStopBars, int entryStart, int entryEnd, int newsExit,
			double riskPct, double maxSingleTradePct, double outlierPct, int noEntryMinutesBeforeFlat)
		{
			var bad = new List<string>();
			if (!(Finite(imbalanceRatio) && imbalanceRatio >= 3.0)) bad.Add("ImbalanceRatio must be >= 3.0 (300%, the engine floor)");
			if (minStackLong < 3 || minStackLong > 5) bad.Add("MinStackLong must be 3..5");
			if (minStackShort < 3 || minStackShort > 5) bad.Add("MinStackShort must be 3..5");
			if (zoneTfMinutes != 5 && zoneTfMinutes != 30) bad.Add("ZoneTfMinutes must be 5 or 30");
			if (minAwayLong < 1 || minAwayLong > 2) bad.Add("MinAwayBarsLong must be 1..2");
			if (minAwayShort < 1 || minAwayShort > 2) bad.Add("MinAwayBarsShort must be 1..2");
			if (zoneMaxSessions < 1 || zoneMaxSessions > 10) bad.Add("ZoneMaxSessions must be 1..10");
			if (!(Finite(contextAtrLong) && contextAtrLong > 0)) bad.Add("ContextAtrLong must be > 0");
			if (!(Finite(contextAtrShort) && contextAtrShort > 0)) bad.Add("ContextAtrShort must be > 0");
			if (contextBars < 1 || contextBars > 20) bad.Add("ContextBars must be 1..20");
			if (kAggLong < 1 || kAggLong > 12) bad.Add("KAggressionBarsLong must be 1..12");
			if (kAggShort < 1 || kAggShort > 12) bad.Add("KAggressionBarsShort must be 1..12");
			if (zoneMaxAgeMinutes < 0) bad.Add("ZoneMaxAgeMinutes must be >= 0 (0 = off)");
			if (stopBufLong < 0) bad.Add("StopBufferTicksLong must be >= 0");
			if (stopBufShort < 0) bad.Add("StopBufferTicksShort must be >= 0");
			if (dailyAtrLength < 1) bad.Add("DailyAtrLength must be >= 1");
			if (!(Finite(stopMinLong) && stopMinLong > 0 && stopMinLong <= 1)) bad.Add("StopMinAtrPctLong must be in (0, 1]");
			if (!(Finite(stopMinShort) && stopMinShort > 0 && stopMinShort <= 1)) bad.Add("StopMinAtrPctShort must be in (0, 1]");
			if (!(Finite(stopMaxLong) && stopMaxLong > 0 && stopMaxLong <= 1)) bad.Add("StopMaxAtrPctLong must be in (0, 1]");
			if (!(Finite(stopMaxShort) && stopMaxShort > 0 && stopMaxShort <= 1)) bad.Add("StopMaxAtrPctShort must be in (0, 1]");
			if (Finite(stopMinLong) && Finite(stopMaxLong) && stopMinLong > stopMaxLong) bad.Add("need StopMinAtrPctLong <= StopMaxAtrPctLong");
			if (Finite(stopMinShort) && Finite(stopMaxShort) && stopMinShort > stopMaxShort) bad.Add("need StopMinAtrPctShort <= StopMaxAtrPctShort");
			if (targetProfileSessions < 1 || targetProfileSessions > 20) bad.Add("TargetProfileSessions must be 1..20");
			if (targetOffLong < 0) bad.Add("TargetOffsetTicksLong must be >= 0");
			if (targetOffShort < 0) bad.Add("TargetOffsetTicksShort must be >= 0");
			if (!(Finite(minRrLong) && minRrLong > 0)) bad.Add("MinRRLong must be > 0");
			if (!(Finite(minRrShort) && minRrShort > 0)) bad.Add("MinRRShort must be > 0");
			if (!(Finite(targetRLong) && targetRLong > 0)) bad.Add("TargetRLong must be > 0");
			if (!(Finite(targetRShort) && targetRShort > 0)) bad.Add("TargetRShort must be > 0");
			if (trailBufLong < 0) bad.Add("TrailBufferTicksLong must be >= 0");
			if (trailBufShort < 0) bad.Add("TrailBufferTicksShort must be >= 0");
			if (!(Finite(closeTopFrac) && closeTopFrac >= 0 && closeTopFrac < 1)) bad.Add("CloseTopFrac must be in [0, 1) (0 = off)");
			if (!(Finite(volFloorPct) && volFloorPct >= 0 && volFloorPct <= 1)) bad.Add("VolFloorPct must be a fraction in [0, 1] (0 = off; 0.7 = 70th percentile)");
			if (timeStopBars < 0) bad.Add("TimeStopBars must be >= 0 (0 = off)");
			if (!ValidClock(entryStart)) bad.Add("EntryStartHHMM is not a valid clock");
			if (!ValidClock(entryEnd)) bad.Add("EntryEndHHMM is not a valid clock");
			if (ValidClock(entryStart) && ValidClock(entryEnd) && !(Minutes(entryStart) < Minutes(entryEnd))) bad.Add("need EntryStartHHMM < EntryEndHHMM");
			if (newsExit > 120) bad.Add("NewsExitMinutes must be <= 120");
			if (!(Finite(riskPct) && riskPct > 0 && riskPct <= 1)) bad.Add("RiskPct must be in (0, 1]");
			if (!(Finite(maxSingleTradePct) && maxSingleTradePct > 0 && maxSingleTradePct <= 1)) bad.Add("MaxSingleTradeNetProfitPct must be in (0, 1]");
			if (!(Finite(outlierPct) && outlierPct > 0 && outlierPct <= 0.1)) bad.Add("OutlierRemovalPct must be in (0, 0.1]");
			if (noEntryMinutesBeforeFlat < 0) bad.Add("NoEntryMinutesBeforeFlat must be >= 0");
			return bad;
		}
	}
}


#if !OF01_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _OF_01_StackedImbalanceRetest : _VolumeProfileFuturesBase
	{
		// Spec 06 §8.1: nested typed enums (default = primary, set in the constructor); ESingleLotMode and ESizingMode are shared top-level types.
		public enum ESide { Both, LongOnly, ShortOnly }
		public enum EEntryMode { ZoneLimit, KellerRenewed }
		public enum ETargetMode { DaleHvn, FixedR }
		public enum EStopBasis { ZoneEdge, BehindHvn }
		public enum EStopBandMode { Skip, ClampFixed }
		public enum EContextMode { Off, OneWayMove }
		public enum EControlArm { None, RandomEntry, ShiftLevels, DelayEntryBars }
		public enum EAcceptancePolicy { CatalogueDefault, BigWinnerTrend }

		private const string ID = "OF-01";
		private const string RulesVersion = "spec06-rev1.7";
		private const string SizeZeroReason = "size 0 (sizer)";
		private const double MinImbalanceVolume = 1.0;   // Dale "Minimal Imbalance Volume 0" = no floor; the engine floors minVol at 1 (spec 06 §3)
		private const int FlatHHMM = 1555;               // F-TM FlatBy 15:55 ET (early-close aware through GX)
		private const int ZoneAtrLength = 14;            // ATR14(zone TF) for ContextMode OneWayMove
		private const int Data1AtrLength = 14;           // ATR5 = ATR14 of the 5m Data1 bars (variant K real travel, classifier)
		private const int EscapeCompositeSessions = 3;   // Keller 6.3 escape filter: Composite(1, 3) (PROPOSED)
		private const int ZoneBarKeep = 400;
		// Variant K trend-day classifier: VW-01 §4 item 1 defaults (ClassifyHHMM 10:30, 1 close through VWAP, 0.15 x ATR5 slope per bar, 0.5 x ATR5 POC migration)
		private const int ClassifyHHMM = 1030, VwMaxCloses = 1;
		private const double VwSlopeAtr = 0.15, VwPocMigAtr = 0.5;

		protected override string PortfolioFamily { get { return "OF"; } }

		// ---- Spec 06 §8.1 & §8.2 Inputs (all percentage inputs are 0-1 fractions) ----
		[Input] public ESide Side { get; set; }
		[Input] public EEntryMode EntryMode { get; set; }
		[Input] public double ImbalanceRatio { get; set; }
		[Input] public int MinStackLong { get; set; }
		[Input] public int MinStackShort { get; set; }
		[Input] public int ZoneTfMinutes { get; set; }
		[Input] public int MinAwayBarsLong { get; set; }
		[Input] public int MinAwayBarsShort { get; set; }
		[Input] public int ZoneMaxSessions { get; set; }
		[Input] public EContextMode ContextMode { get; set; }
		[Input] public double ContextAtrLong { get; set; }
		[Input] public double ContextAtrShort { get; set; }
		[Input] public int ContextBars { get; set; }
		[Input] public int KAggressionBarsLong { get; set; }
		[Input] public int KAggressionBarsShort { get; set; }
		[Input] public int ZoneMaxAgeMinutes { get; set; }
		[Input] public bool EscapeFilter { get; set; }
		[Input] public EStopBasis StopBasis { get; set; }
		[Input] public int StopBufferTicksLong { get; set; }
		[Input] public int StopBufferTicksShort { get; set; }
		[Input] public int DailyAtrLength { get; set; }
		[Input] public double StopMinAtrPctLong { get; set; }
		[Input] public double StopMinAtrPctShort { get; set; }
		[Input] public double StopMaxAtrPctLong { get; set; }
		[Input] public double StopMaxAtrPctShort { get; set; }
		[Input] public EStopBandMode StopOutOfBandMode { get; set; }
		[Input] public ETargetMode TargetMode { get; set; }
		[Input] public int TargetProfileSessions { get; set; }
		[Input] public int TargetOffsetTicksLong { get; set; }
		[Input] public int TargetOffsetTicksShort { get; set; }
		[Input] public double MinRRLong { get; set; }
		[Input] public double MinRRShort { get; set; }
		[Input] public double TargetRLong { get; set; }
		[Input] public double TargetRShort { get; set; }
		[Input] public int TrailBufferTicksLong { get; set; }
		[Input] public int TrailBufferTicksShort { get; set; }
		[Input] public bool WarnExit { get; set; }
		[Input] public bool WarnFreeze { get; set; }
		[Input] public double CloseTopFrac { get; set; }
		[Input] public double VolFloorPct { get; set; }
		[Input] public new int TimeStopBars { get; set; }   // hides _CustomSignal's protected CS-7 TimeStopBars (left 0); GX GxConfig.TimeStopBars runs the time stop
		[Input] public ESingleLotMode SingleLotMode { get; set; }
		[Input] public int EntryStartHHMM { get; set; }
		[Input] public int EntryEndHHMM { get; set; }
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

		public _OF_01_StackedImbalanceRetest(object _ctx) : base(_ctx)
		{
			Side = ESide.Both;
			EntryMode = EEntryMode.ZoneLimit;
			ImbalanceRatio = 3.0;
			MinStackLong = 3; MinStackShort = 3;
			ZoneTfMinutes = 30;
			MinAwayBarsLong = 1; MinAwayBarsShort = 1;
			ZoneMaxSessions = 5;
			ContextMode = EContextMode.Off;
			ContextAtrLong = 1.5; ContextAtrShort = 1.5;
			ContextBars = 4;
			KAggressionBarsLong = 3; KAggressionBarsShort = 3;
			ZoneMaxAgeMinutes = 0;
			EscapeFilter = false;
			StopBasis = EStopBasis.ZoneEdge;
			StopBufferTicksLong = 1; StopBufferTicksShort = 1;
			DailyAtrLength = 14;
			StopMinAtrPctLong = 0.10; StopMinAtrPctShort = 0.10;
			StopMaxAtrPctLong = 0.20; StopMaxAtrPctShort = 0.20;
			StopOutOfBandMode = EStopBandMode.Skip;
			TargetMode = ETargetMode.DaleHvn;
			TargetProfileSessions = 5;
			TargetOffsetTicksLong = 2; TargetOffsetTicksShort = 2;
			MinRRLong = 1.0; MinRRShort = 1.0;
			TargetRLong = 1.0; TargetRShort = 1.0;
			TrailBufferTicksLong = 1; TrailBufferTicksShort = 1;
			WarnExit = true; WarnFreeze = true;
			CloseTopFrac = 0;
			VolFloorPct = 0;
			TimeStopBars = 0;
			SingleLotMode = ESingleLotMode.ExitAtT1;
			EntryStartHHMM = 945;
			EntryEndHHMM = 1500;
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
		private IOrderPriced m_leLmt, m_seLmt;     // primary: limit at the zone's near edge
		private IOrderMarket m_leMkt, m_seMkt;     // variant K: market next bar

		// ---- Run state ----
		private bool m_invalid, m_cfgLogged, m_layoutBad;
		private int m_data1Minutes = 5;
		private int m_floorTicks;
		private bool m_floorResolved;      // Ettienne 2026-12-20 (all signals): resolved once per run via optionalCostFloor(1)

		// ---- Zone-TF aggregator (spec 06 §2: six 5m footprints = one 30m footprint) ----
		private readonly Of01Ladder m_bucket = new Of01Ladder();
		private DateTime m_bucketStart = DateTime.MinValue, m_bucketFirstClose = DateTime.MinValue;
		private struct SZb { public DateTime t; public double o, h, l, c; }
		private readonly List<SZb> m_zoneBars = new List<SZb>();
		private readonly Of01Atr m_zoneAtr = new Of01Atr(ZoneAtrLength);

		// ---- Zones ----
		private readonly List<Of01Zone> m_zones = new List<Of01Zone>();
		private int m_nextZoneId = 1;

		// ---- This Data1 bar's footprint ----
		private List<double[]> m_fpRows;
		private int m_fpQuality = 4;
		private double m_prevDelta = double.NaN;

		// ---- Daily state ----
		private DateTime m_day = DateTime.MinValue;
		private bool m_rollDay;
		private int m_longFills, m_shortFills;
		private readonly HashSet<string> m_skipLogged = new HashSet<string>();
		private DateTime m_cutoffLogDay = DateTime.MinValue;

		// ---- Variant K trend-day classifier (local copy of the VW-01 rule) ----
		private double m_vwPV, m_vwV, m_ibPoc = double.NaN;
		private readonly List<double> m_vwHist = new List<double>();
		private int m_closesBelow, m_closesAbove, m_trendDay;

		// ---- Armed entry and open trade ----
		private bool m_armedEntry;
		private Of01Zone m_armedZone;
		private int m_armedQty;
		private bool m_inTrade;
		private int m_side;
		private Of01Zone m_tradeZone;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR, m_extremeSinceEntry = double.NaN;
		private int m_tradeQty;
		private bool m_t1Logged, m_t1Filled, m_t1Skipped, m_frozen;
		private string m_hostExit, m_trailBasis = "";
		private double m_lastStopLogged = double.NaN, m_entryRr = double.NaN, m_entryStopPctDailyAtr = double.NaN;

		// ---- Long / Short pair readers (spec 06 §8.2) ----
		private int minStack(int side) { return side > 0 ? MinStackLong : MinStackShort; }
		private int minAway(int side) { return side > 0 ? MinAwayBarsLong : MinAwayBarsShort; }
		private double contextAtr(int side) { return side > 0 ? ContextAtrLong : ContextAtrShort; }
		private int kAggressionBars(int side) { return side > 0 ? KAggressionBarsLong : KAggressionBarsShort; }
		private int stopBuffer(int side) { return side > 0 ? StopBufferTicksLong : StopBufferTicksShort; }
		private double stopMinPct(int side) { return side > 0 ? StopMinAtrPctLong : StopMinAtrPctShort; }
		private double stopMaxPct(int side) { return side > 0 ? StopMaxAtrPctLong : StopMaxAtrPctShort; }
		private int targetOffset(int side) { return side > 0 ? TargetOffsetTicksLong : TargetOffsetTicksShort; }
		private double minRr(int side) { return side > 0 ? MinRRLong : MinRRShort; }
		private double targetR(int side) { return side > 0 ? TargetRLong : TargetRShort; }
		private int trailBuffer(int side) { return side > 0 ? TrailBufferTicksLong : TrailBufferTicksShort; }
		private bool kMode { get { return EntryMode == EEntryMode.KellerRenewed; } }

		protected override void Create()
		{
			base.Create();
			GxOrderPrefix = "OF01"; createGxOrders();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;
			InstrumentConfig.applyCostFloor = true;
			NeedsDaily = true; DailyConfig.atrRestartOnRoll = false;
			OrderFlowEnabled = true;                          // lazy: footprints only exist when enabled
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;
			m_leLmt = OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, "OF01LE", EOrderAction.Buy));
			m_seLmt = OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, "OF01SE", EOrderAction.SellShort));
			m_leMkt = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "OF01LK", EOrderAction.Buy));
			m_seMkt = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "OF01SK", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: first in StartCalc, before base.StartCalc
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			NeedsDaily = true; DailyConfig.atrRestartOnRoll = false;
			DailyConfig.atrLength = DailyAtrLength >= 1 ? DailyAtrLength : 14;   // spec 06 §3: M-DAILY ATR of DailyAtrLength for the Dale stop band
			OrderFlowEnabled = true;
			FlowCfg.McBidAsk = _OrderFlow.EMcBidAsk.Prefer;   // spec 06 §2: MC bid/ask level sets become the footprint ladder
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   // DevelopingSource is an [Input]; the chart's saved value replaces the Create() value, so re-apply it
			ControlMode = ControlArm == EControlArm.RandomEntry ? EControlMode.RandomEntry
				: ControlArm == EControlArm.ShiftLevels ? EControlMode.ShiftLevels
				: ControlArm == EControlArm.DelayEntryBars ? EControlMode.DelayEntryBars
				: EControlMode.None;
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);
			// Build Volume On (Ettienne 2026-11-01, D-10 futures footprint rule): _VolumeProfileBase.StartCalc refuses a futures Data1 on
			// Tick Count with the FlowEngine.VolumeBasisError Error line and an InvalidOperationException (not caught here); Tick Count on a
			// stock, ETF or forex chart runs with no exception and no Warning.
			base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve once at startup so a symbol with no cost row logs its one Warning here
			List<string> bad = _Of01Rules.Validate(
				ImbalanceRatio, MinStackLong, MinStackShort, ZoneTfMinutes, MinAwayBarsLong, MinAwayBarsShort,
				ZoneMaxSessions, ContextAtrLong, ContextAtrShort, ContextBars, KAggressionBarsLong, KAggressionBarsShort,
				ZoneMaxAgeMinutes, StopBufferTicksLong, StopBufferTicksShort, DailyAtrLength,
				StopMinAtrPctLong, StopMinAtrPctShort, StopMaxAtrPctLong, StopMaxAtrPctShort,
				TargetProfileSessions, TargetOffsetTicksLong, TargetOffsetTicksShort, MinRRLong, MinRRShort,
				TargetRLong, TargetRShort, TrailBufferTicksLong, TrailBufferTicksShort,
				CloseTopFrac, VolFloorPct, TimeStopBars, EntryStartHHMM, EntryEndHHMM, NewsExitMinutes,
				RiskPct, MaxSingleTradeNetProfitPct, OutlierRemovalPct, NoEntryMinutesBeforeFlat);
			if (!Enum.IsDefined(typeof(ESide), Side)) bad.Add("Side is not a defined ESide");
			if (!Enum.IsDefined(typeof(EEntryMode), EntryMode)) bad.Add("EntryMode is not a defined EEntryMode");
			if (!Enum.IsDefined(typeof(EContextMode), ContextMode)) bad.Add("ContextMode is not a defined EContextMode");
			if (!Enum.IsDefined(typeof(EStopBasis), StopBasis)) bad.Add("StopBasis is not a defined EStopBasis");
			if (!Enum.IsDefined(typeof(EStopBandMode), StopOutOfBandMode)) bad.Add("StopOutOfBandMode is not a defined EStopBandMode");
			if (!Enum.IsDefined(typeof(ETargetMode), TargetMode)) bad.Add("TargetMode is not a defined ETargetMode");
			if (!Enum.IsDefined(typeof(ESingleLotMode), SingleLotMode)) bad.Add("SingleLotMode is not a defined ESingleLotMode");
			if (!Enum.IsDefined(typeof(EControlArm), ControlArm)) bad.Add("ControlArm is not a defined EControlArm");
			if (!Enum.IsDefined(typeof(EAcceptancePolicy), AcceptancePolicy)) bad.Add("AcceptancePolicy is not a defined EAcceptancePolicy");
			m_data1Minutes = data1Minutes();
			if (!_Of01Rules.LayoutOk(m_data1Minutes, ZoneTfMinutes))
			{
				m_layoutBad = true;
				if (traceOn(ETraceLevel.Warning)) trace(ETraceLevel.Warning, ID + " Warning: Data1 must be 5-minute (or 30-minute, spec 06 §2 fallback a) and ZoneTfMinutes (" + ZoneTfMinutes
					+ ") a multiple of it; Data1 is " + (m_data1Minutes > 0 ? m_data1Minutes + "-minute" : "not a minute series") + ": no trades");
			}
			if (bad.Count > 0)
			{
				m_invalid = true;
				if (traceOn(ETraceLevel.Error)) trace(ETraceLevel.Error, ID + " Error: invalid inputs — " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_invalid = false; m_cfgLogged = false; m_layoutBad = false;
			m_floorTicks = 0; m_floorResolved = false;
			m_bucket.Clear(); m_bucketStart = DateTime.MinValue; m_bucketFirstClose = DateTime.MinValue;
			m_zoneBars.Clear(); m_zoneAtr.Reset();
			m_zones.Clear(); m_nextZoneId = 1; m_kTriggered.Clear();
			m_fpRows = null; m_fpQuality = 4; m_prevDelta = double.NaN;
			m_day = DateTime.MinValue; m_cutoffLogDay = DateTime.MinValue;
			m_rollDay = false; m_longFills = 0; m_shortFills = 0;
			m_skipLogged.Clear();
			resetTrendDay();
			m_armedEntry = false; m_armedZone = null; m_armedQty = 0;
			resetTrade();
		}

		private void resetTrade()
		{
			m_inTrade = false; m_side = 0; m_tradeZone = null;
			m_fill = 0; m_mfe = 0; m_mae = 0; m_netAtEntry = 0; m_oneR = 0; m_extremeSinceEntry = double.NaN;
			m_tradeQty = 0;
			m_t1Logged = false; m_t1Filled = false; m_t1Skipped = false; m_frozen = false;
			m_hostExit = null; m_trailBasis = "";
			m_lastStopLogged = double.NaN; m_entryRr = double.NaN; m_entryStopPctDailyAtr = double.NaN;
			GxInvalidate = false; GxTrailLow = double.NegativeInfinity; GxTrailHigh = double.PositiveInfinity;
		}

		private void resetTrendDay()
		{
			m_vwPV = 0; m_vwV = 0; m_ibPoc = double.NaN; m_vwHist.Clear();
			m_closesBelow = 0; m_closesAbove = 0; m_trendDay = 0;
		}

		private int data1Minutes()
		{
			try { if (Bars.Info.Resolution.Type == EResolution.Minute && Bars.Info.Resolution.Size > 0) return (int)Bars.Info.Resolution.Size; }
			catch (Exception) { }
			return 0;
		}

		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();

			DateTime day = GlobexDate(Bars.Time[0]);
			if (day != m_day) newDay(day);

			double tick = orderTick();
			bool rth = isRthBar(Bars.Time[0]);
			Of01Ladder bar = readFootprint(tick);   // this closed 5m bar's footprint; null when missing or worse than High
			double delta = barDelta();
			if (rth) updateTrendDay();

			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos);
			if (pos != 0) manage(bar, delta, tick);

			GxMinutesToNews = minutesToNews();
			exitBar();

			if (pos != 0) afterExitBar();
			else if (m_inTrade) onFlat();
			// Fill-bar stop: the resting entry filled and hit its protective stop on the same bar.
			if (pos == 0 && m_armedEntry && !GxArmed) { m_armedEntry = false; m_armedZone = null; }

			if (rollOn(1))
			{
				if (m_zones.Count > 0) cancelAll("roll");
				if (!m_rollDay) skip("roll-window", "Data1 is on a roll: zones cleared, no entry today");
				m_rollDay = true;
			}
			// Same-bar precedence (spec 06 §5 item 10): zone test / cancel / arm bookkeeping after the exits and the trail.
			stepZones(bar, delta, rth, tick);
			stepBucket(tick);
			m_prevDelta = delta;

			if (pos != 0 || m_invalid || m_layoutBad || m_rollDay)
			{
				foreach (Of01Zone z in m_kTriggered) cancel(z, pos != 0 ? "in-position" : "no-entry", "variant K trigger with no entry allowed");
				m_kTriggered.Clear();
			}
			if (pos != 0) return;   // one position at a time; adds: none (spec 06 §5, Prog §7.7)
			if (m_invalid || m_layoutBad || m_rollDay) { disarmAll(); return; }
			evaluateEntries(rth, tick);
		}

		private void newDay(DateTime day)
		{
			m_day = day; m_rollDay = false; m_longFills = 0; m_shortFills = 0;
			m_skipLogged.Clear();
			resetTrendDay();
			coverageWarn(day);
			foreach (Of01Zone z in m_zones)
			{
				if (z.Spent) continue;
				z.AgeSessions++;
				if (_Of01Rules.ZoneExpired(z.AgeSessions, ZoneMaxSessions)) cancel(z, "expired", "ageSessions(" + z.AgeSessions + ") ZoneMaxSessions(" + ZoneMaxSessions + ")");
			}
			prune();
			if (IsRollWindow(day) || rollOn(1))
			{
				m_rollDay = true;
				skip("roll-window", "Globex day " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " is a roll-window day");
			}
		}

		// ---- Footprints ----

		/// <summary>Reads this closed Data1 bar's footprint once: keeps its rows and quality for the zone-TF bucket, and returns a one-bar
		/// ladder for the 5m trail / warnings / variant K checks, or null when the footprint is missing or its quality is worse than High
		/// (spec 06 §3 data validity: real bid/ask only; TickRule / BarUpDown bars are never used).</summary>
		private Of01Ladder readFootprint(double tick)
		{
			m_fpRows = null; m_fpQuality = 4;
			_OrderFlow.FootprintBar fp = null;
			try { fp = Footprint(0); } catch (Exception) { fp = null; }
			if (fp == null || !fp.HasLadder) return null;
			m_fpRows = fp.Rows();
			m_fpQuality = (int)fp.Quality;
			if (fp.Quality > _OrderFlow.FlowQuality.High || m_fpRows.Count == 0) return null;
			var lad = new Of01Ladder();
			lad.AddBar(Bars.Open[0], Bars.High[0], Bars.Low[0], Bars.Close[0], Bars.Time[0], m_fpRows, tick, m_fpQuality);
			return lad;
		}

		private double barDelta()
		{
			try
			{
				_OrderFlow.FlowValue d = BarDelta(0);
				return d.IsAvailable && d.Quality <= _OrderFlow.FlowQuality.High ? d.Value : double.NaN;
			}
			catch (Exception) { return double.NaN; }
		}

		private bool absorptionWarn(int side)
		{
			try
			{
				_OrderFlow.FlowValue a = Absorption(1, side > 0 ? _OrderFlow.Side.Buy : _OrderFlow.Side.Sell);
				return a.IsAvailable && !a.Developing && a.Quality <= _OrderFlow.FlowQuality.High && a.Value >= 1;
			}
			catch (Exception) { return false; }
		}

		// ---- Zones: first test, cancel, freshness, variant K watch (closed Data1 bars) ----

		private void stepZones(Of01Ladder bar, double delta, bool rth, double tick)
		{
			if (m_zones.Count == 0) return;
			double h = Bars.High[0], l = Bars.Low[0], c = Bars.Close[0];
			List<Of01Imb> imbs = bar != null ? _Of01Rules.Imbalances(bar, ImbalanceRatio, MinImbalanceVolume) : null;
			List<Of01Run> stacks = bar != null ? qualifiedStacks(bar, imbs, tick) : null;
			foreach (Of01Zone z in m_zones)
			{
				if (z.Spent) continue;
				if (z.KWatch) { stepKWatch(z, c, imbs, stacks, delta, rth); continue; }
				z.Track(h, l);
				if (kMode && z.Armed && _Of01Rules.HasStack(stacks, -z.Side))
				{
					cancel(z, "opposing-stack", "opposing qualified stack before the trigger (Keller: stand down)");
					continue;
				}
				EOf01Test t = z.Test(h, l, rth, kMode);
				if (t != EOf01Test.None)
				{
					onTest(z, t);
					if (t == EOf01Test.KWatch) stepKWatch(z, c, imbs, stacks, delta, rth);   // the test bar itself may show the renewed aggression
					continue;
				}
				if (_Of01Rules.SlicedClose(z.Side, c, z.Lo, z.Hi, tick)) { cancel(z, "sliced", "close(" + _Of01Rules.Num(c) + ") beyond the far edge"); continue; }
				double age = (Bars.Time[0] - z.ZoneTime).TotalMinutes;
				if (_Of01Rules.ZoneStale(age, ZoneMaxAgeMinutes)) { cancel(z, "stale", "ageMinutes(" + _Of01Rules.Num(age) + ") ZoneMaxAgeMinutes(" + ZoneMaxAgeMinutes + ")"); continue; }
			}
			prune();
		}

		/// <summary>Variant K (Keller 6.3): within KAggressionBars Data1 bars of the first test, the first closed bar that holds the zone and
		/// shows renewed same-side aggression triggers a market entry next bar; an opposing stack, a sliced close or no trigger spends the zone.</summary>
		private void stepKWatch(Of01Zone z, double close, List<Of01Imb> imbs, List<Of01Run> stacks, double delta, bool rth)
		{
			if (_Of01Rules.HasStack(stacks, -z.Side)) { cancel(z, "opposing-stack", "opposing qualified stack before the trigger"); return; }
			bool fresh = false;
			if (imbs != null) foreach (Of01Imb i in imbs) if (i.Side == z.Side) { fresh = true; break; }
			EOf01KTrigger k = rth ? _Of01Rules.KTrigger(z.Side, close, z.Lo, z.Hi, fresh, delta, m_prevDelta) : EOf01KTrigger.None;
			if (k != EOf01KTrigger.None)
			{
				z.KWatch = false;   // evaluateEntries sends the market entry on this bar or spends the zone
				m_kTriggered.Add(z);
				if (journalOn()) trace(ETraceLevel.Journal, ID + " KTRIG zone(" + z.Id + ") side(" + z.Side + ") kind(" + (k == EOf01KTrigger.Imbalance ? "imb" : "delta")
					+ ") t(" + stamp(Bars.Time[0]) + ") trendDay(" + (m_trendDay == z.Side ? "y" : "n") + ") pullbackDelta(" + _Of01Rules.Num(m_prevDelta) + ")");
				return;
			}
			if (_Of01Rules.SlicedClose(z.Side, close, z.Lo, z.Hi, orderTick())) { cancel(z, "sliced", "close(" + _Of01Rules.Num(close) + ") beyond the far edge"); return; }
			z.KBars++;
			if (z.KBars > kAggressionBars(z.Side)) { cancel(z, "no-aggression", "no renewed aggression within " + kAggressionBars(z.Side) + " bars of the test"); }
		}

		private readonly List<Of01Zone> m_kTriggered = new List<Of01Zone>();

		private List<Of01Run> qualifiedStacks(Of01Ladder lad, List<Of01Imb> imbs, double tick)
		{
			var res = new List<Of01Run>();
			foreach (Of01Run r in _Of01Rules.Stacks(imbs, tick, MinStackLong, MinStackShort))
				if (_Of01Rules.VolFloorOk(lad, r, VolFloorPct)) res.Add(r);
			return res;
		}

		private void onTest(Of01Zone z, EOf01Test t)
		{
			z.TestTime = Bars.Time[0];
			bool filled = m_tradeZone == z || (z == m_armedZone && GxFillBarStopped);
			if (t == EOf01Test.OutsideRth)
			{
				if (journalOn()) trace(ETraceLevel.Journal, ID + " CANCEL zone(" + z.Id + ") side(" + z.Side + ") reason(eth-test) first test outside RTH spends the zone");
				if (z == m_armedZone && StrategyInfo.MarketPosition == 0) disarmAll();
				return;
			}
			if (t == EOf01Test.KWatch)
			{
				if (journalOn()) trace(ETraceLevel.Journal, ID + " TEST zone(" + z.Id + ") side(" + z.Side + ") t(" + stamp(Bars.Time[0]) + ") filled(n) watch(k" + kAggressionBars(z.Side) + ")");
				return;
			}
			string note = t == EOf01Test.Working ? "" : " missed-no-order";
			if (journalOn()) trace(ETraceLevel.Journal, ID + " TEST zone(" + z.Id + ") side(" + z.Side + ") t(" + stamp(Bars.Time[0]) + ") filled(" + (filled ? "y" : "n") + ")" + note);
			logSignal("OF01", z.Side, _Of01Rules.EntryEdge(z.Side, z.Lo, z.Hi), double.IsNaN(z.Stop) ? _Of01Rules.StructuralStop(z.Side, z.Lo, z.Hi, stopBuffer(z.Side), orderTick()) : z.Stop, signalContext(z), filled);
			if (z == m_armedZone && !filled) disarmAll();
		}

		private void cancel(Of01Zone z, string reason, string detail)
		{
			if (z.Spent) return;
			z.Spent = true; z.KWatch = false;
			if (journalOn()) trace(ETraceLevel.Journal, ID + " CANCEL zone(" + z.Id + ") side(" + z.Side + ") reason(" + reason + ") " + detail);
			if (reason == "opposing-stack" || reason == "no-aggression" || reason == "stale" || reason == "mid-value")
				skip(reason, "zone(" + z.Id + ") side(" + z.Side + ") " + detail);
			if (z == m_armedZone && StrategyInfo.MarketPosition == 0) disarmAll();
		}

		private void cancelAll(string reason)
		{
			foreach (Of01Zone z in m_zones) cancel(z, reason, "");
			prune();
		}

		private void prune()
		{
			m_zones.RemoveAll(z => z.Spent && z != m_armedZone && z != m_tradeZone);
		}

		// ---- Zone-TF bucket: arm and create zones on each completed bucket (spec 06 §2, §4 items 1-4) ----

		private void stepBucket(double tick)
		{
			DateTime t = Bars.Time[0];
			DateTime start = _Of01Rules.BucketStart(t, ZoneTfMinutes);
			if (m_bucket.Parts > 0 && start != m_bucketStart) closeBucket(tick);   // a gap: the previous bucket ends without its boundary bar
			if (m_bucket.Parts == 0) { m_bucketStart = start; m_bucketFirstClose = t; }
			m_bucket.AddBar(Bars.Open[0], Bars.High[0], Bars.Low[0], Bars.Close[0], t, m_fpRows, tick, m_fpQuality);
			if (_Of01Rules.IsBucketEnd(t, ZoneTfMinutes)) closeBucket(tick);
		}

		private void closeBucket(double tick)
		{
			Of01Ladder b = m_bucket;
			if (b.Parts == 0) return;
			m_zoneBars.Add(new SZb { t = b.End, o = b.Open, h = b.High, l = b.Low, c = b.Close });
			if (m_zoneBars.Count > ZoneBarKeep) m_zoneBars.RemoveRange(0, m_zoneBars.Count - ZoneBarKeep);
			m_zoneAtr.Add(b.High, b.Low, b.Close);
			// Move away (Dale p.76): whole zone-TF bars beyond the zone arm it; the limit works from this bar's close.
			foreach (Of01Zone z in m_zones)
			{
				if (z.Spent || z.Armed) continue;
				if (z.StepAway(b.High, b.Low, minAway(z.Side)) && journalOn())
					trace(ETraceLevel.Journal, ID + " ARM zone(" + z.Id + ") side(" + z.Side + ") awayBars(" + z.AwayCount + ") t(" + stamp(b.End) + ")");
			}
			bool rthBucket = isRthBar(m_bucketFirstClose) && isRthBar(b.End);   // only RTH zone bars create zones (PROPOSED)
			if (rthBucket && !m_invalid && !m_layoutBad) createZones(b, tick);
			b.Clear();
		}

		private void createZones(Of01Ladder b, double tick)
		{
			if (!b.HasLadder || b.WorstQuality > (int)_OrderFlow.FlowQuality.High)
			{
				skip("quality", "zone bar " + stamp(b.End) + " footprint quality(" + qualityName(b.WorstQuality) + ") parts(" + b.Parts + "): real bid/ask (<= High) needed");
				return;
			}
			List<Of01Imb> imbs = _Of01Rules.Imbalances(b, ImbalanceRatio, MinImbalanceVolume);
			List<Of01Run> runs = _Of01Rules.Stacks(imbs, tick, MinStackLong, MinStackShort);
			if (runs.Count == 0) return;
			VpExtra esc = EscapeFilter ? composite(EscapeCompositeSessions) : null;
			VpExtra dev = EscapeFilter ? developing() : null;
			foreach (Of01Run r in runs)
			{
				// SHORT SIDE UNCONFIRMED — testing must confirm short-side trades (Prog §7.9 item 11): a selling run is a resistance zone tested from below.
				if (!_Of01Rules.CloseLocationOk(r.Side, b.High, b.Low, b.Close, CloseTopFrac)) continue;   // Cat-CloseTop variant (off by default)
				if (!_Of01Rules.VolFloorOk(b, r, VolFloorPct)) continue;                                   // real-volume floor (off by default; variant K registers 0.70)
				string ctx = "off";
				if (ContextMode == EContextMode.OneWayMove)
				{
					int n = m_zoneBars.Count;
					bool ok = n > ContextBars && _Of01Rules.ContextOk(r.Side, m_zoneBars[n - 1].c, m_zoneBars[n - 1 - ContextBars].c, m_zoneAtr.Value, contextAtr(r.Side));
					ctx = ok ? "ok" : "fail";
				}
				var z = new Of01Zone { Id = m_nextZoneId++, Side = r.Side, Lo = r.Lo, Hi = r.Hi, Levels = r.Count, ZoneTime = b.End, Quality = qualityName(b.WorstQuality), Context = ctx };
				z.Extreme = r.Side > 0 ? b.High : b.Low;
				if (journalOn())
					trace(ETraceLevel.Journal, ID + " ZONE id(" + z.Id + ") t(" + stamp(b.End) + ") tf(" + ZoneTfMinutes + ") side(" + z.Side + ") lo(" + _Of01Rules.Num(z.Lo) + ") hi(" + _Of01Rules.Num(z.Hi)
						+ ") levels(" + z.Levels + ") ratio(" + _Of01Rules.Num(ImbalanceRatio) + ") bar(" + stamp(b.End) + ") quality(" + z.Quality + ") context(" + ctx + ")");
				if (ctx == "fail") continue;   // the zone counts only after a one-way move
				if (EscapeFilter)
				{
					var lows = new List<double>(); var highs = new List<double>();
					addNodes(esc, false, lows, highs); addNodes(dev, false, lows, highs);
					if (!_Of01Rules.EscapeOk(z.Side, z.Lo, z.Hi, esc != null ? esc.vah : 0, esc != null ? esc.val : 0, lows, highs))
					{
						m_zones.Add(z);
						cancel(z, "mid-value", "zone formed inside value (no VAH/VAL escape, no LVN overlap)");
						continue;
					}
				}
				m_zones.Add(z);
			}
			prune();
		}

		// ---- Entries (spec 06 §4 items 6-9, §5a) ----

		private void evaluateEntries(bool rth, double tick)
		{
			List<Of01Zone> cands = new List<Of01Zone>();
			if (kMode) { cands.AddRange(m_kTriggered); }
			else
			{
				Of01Zone bestL = null, bestS = null;
				foreach (Of01Zone z in m_zones)
				{
					if (z.Spent || !z.Armed || z.KWatch) continue;
					if (z.Side > 0) { if (bestL == null || z.Hi > bestL.Hi) bestL = z; }
					else if (bestS == null || z.Lo < bestS.Lo) bestS = z;
				}
				if (bestL != null) cands.Add(bestL);
				if (bestS != null) cands.Add(bestS);
			}
			m_kTriggered.Clear();
			Of01Zone pick = null; int pickQ = 0;
			double c = Bars.Close[0];
			foreach (Of01Zone z in cands)
			{
				int q = gateAndSize(z, rth, tick);
				if (kMode && q < 1) { if (!z.Spent) cancel(z, "no-entry", "variant K trigger not taken"); continue; }
				if (q < 1) continue;
				if (pick == null || Math.Abs(c - z.Entry) < Math.Abs(c - pick.Entry)) { pick = z; pickQ = q; }   // one position at a time: the zone nearest the close
			}
			if (pick == null) { disarmAll(); return; }
			if (kMode) foreach (Of01Zone z in cands) if (z != pick && !z.Spent) cancel(z, "no-entry", "another variant K trigger was taken");
			sendEntry(pick, pickQ, tick);
		}

		/// <summary>Entry gates in order, the frozen plan (stop band, cost floor, target, R:R) and the shared sizer; 0 = no order this bar.</summary>
		private int gateAndSize(Of01Zone z, bool rth, double tick)
		{
			if ((Side == ESide.LongOnly && z.Side < 0) || (Side == ESide.ShortOnly && z.Side > 0))
			{
				skip("side-off", "zone(" + z.Id + ") Side(" + Side + ") side(" + z.Side + ")");
				logSignal("OF01", z.Side, _Of01Rules.EntryEdge(z.Side, z.Lo, z.Hi), _Of01Rules.StructuralStop(z.Side, z.Lo, z.Hi, stopBuffer(z.Side), tick), signalContext(z), false);
				cancel(z, "side-off", "Side(" + Side + ")");
				return 0;
			}
			if (_Of01Rules.SideCapReached(z.Side, m_longFills, m_shortFills))
			{
				skip("cap", "zone(" + z.Id + ") side(" + z.Side + ") one filled trade per side per session (longFills " + m_longFills + ", shortFills " + m_shortFills + ")");
				return 0;
			}
			TimeSpan et = ToEastern(Bars.Time[0]).TimeOfDay;
			if (!rth || !_Of01Rules.InEntryWindow((int)et.TotalMinutes, EntryStartHHMM, EntryEndHHMM))
			{
				skip("window", "zone(" + z.Id + ") side(" + z.Side + ") time(" + et.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + ") window(" + EntryStartHHMM + "-" + EntryEndHHMM + ")");
				return 0;
			}
			if (newsWindow())
			{
				skip("news-window", "zone(" + z.Id + ") side(" + z.Side + ") minutesTo(" + _Of01Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + ")");
				cancel(z, "news", "inside the NewsExitMinutes window: the limit is not re-sent and the zone is spent");
				return 0;
			}
			if (EventBlackout)
			{
				skip("event-blackout", "zone(" + z.Id + ") side(" + z.Side + ") tier-1 blackout active");
				return 0;
			}
			if (entryCutoff()) return 0;
			if (!z.Planned && !plan(z, tick)) return 0;
			int q = proposeSize(z.Side, z.Entry, z.Stop, z.Stop);
			if (kMode) q = _Of01Rules.KellerQty(q, z.Side, m_trendDay);
			if (q < 1)
			{
				skip("risk-budget", "zone(" + z.Id + ") " + SizeZeroReason + " side(" + z.Side + ") entry(" + _Of01Rules.Num(z.Entry) + ") stop(" + _Of01Rules.Num(z.Stop)
					+ ") riskPerContract$(" + _Of01Rules.RiskCt(z.Side, z.Entry, z.Stop, bpv()) + ") riskBudget$(" + _Of01Rules.Num(equityNow() * RiskPct) + ") RiskPct(" + _Of01Rules.Num(RiskPct) + ")");
				return 0;
			}
			return q;
		}

		/// <summary>The pre-trade plan at the planned entry (spec 06 §4 item 6, §5): structural or BehindHvn stop, Dale stop band with
		/// StopOutOfBandMode, the cost floor, the DaleHvn / FixedR / variant K T1 and the MinRR skip. A failing zone is logged and spent.</summary>
		private bool plan(Of01Zone z, double tick)
		{
			int s = z.Side;
			double entry = kMode ? Bars.Close[0] : roundPx(EPriceRole.LimitEntry, s > 0, _Of01Rules.EntryEdge(s, z.Lo, z.Hi));   // GX spec rev 1.4 §4.14.4 step 1: the limit entry rounded the harder way   // variant K: market next bar, planned at this close
			if (kMode && !_Of01Rules.KTravelOk(s, z.Extreme, z.Lo, z.Hi, averageTrueRange(Bars, Data1AtrLength)))
				return planFail(z, "no-travel", "drive extreme(" + _Of01Rules.Num(z.Extreme) + ") < 1 x ATR5 beyond the zone");
			VpExtra comp = composite(TargetProfileSessions);
			var lows = new List<double>(); var highs = new List<double>();
			addNodes(comp, true, lows, highs);
			double structural = _Of01Rules.StructuralStop(s, z.Lo, z.Hi, stopBuffer(s), tick);
			string basis = "zone-edge";
			if (StopBasis == EStopBasis.BehindHvn)
			{
				double hv = _Of01Rules.BehindHvnStop(s, z.Lo, z.Hi, lows, highs, stopBuffer(s), tick);
				if (!double.IsNaN(hv) && (s > 0 ? hv < entry : hv > entry)) { structural = hv; basis = "behind-hvn"; }
				else basis = "zone-edge(no-hvn)";
			}
			double atr = dailyAtr();
			ensureFloor();
			double stop;
			EOf01Band band = _Of01Rules.Band(s, entry, structural, atr, stopMinPct(s), stopMaxPct(s),
				StopOutOfBandMode == EStopBandMode.ClampFixed ? EOf01BandMode.ClampFixed : EOf01BandMode.Skip, m_floorTicks * tick, tick, out stop);
			string bandTxt = "band(" + _Of01Rules.Num(stopMinPct(s) * atr) + "-" + _Of01Rules.Num(stopMaxPct(s) * atr) + ") dailyAtr(" + _Of01Rules.Num(atr) + ")";
			if (band == EOf01Band.InvalidStop) return planFail(z, "invalid-stop", "entry(" + _Of01Rules.Num(entry) + ") stop(" + _Of01Rules.Num(structural) + ") rule(Band: the structural stop beyond the entry) risk$/ct("
				+ _Of01Rules.RiskCt(s, entry, structural, bpv()) + ")");   // skip-log rule: risk$/ct at the rounded stop, or n/a with the reason
			if (band == EOf01Band.NoAtr) return planFail(z, "daily-atr-warmup", "no daily ATR(" + DailyAtrLength + ") yet");
			if (band == EOf01Band.SkipTight) return planFail(z, "stop-out-of-band", "(tight) d(" + _Of01Rules.Num(Math.Abs(entry - structural)) + ") " + bandTxt);
			if (band == EOf01Band.SkipWide) return planFail(z, "stop-out-of-band", "(wide) d(" + _Of01Rules.Num(Math.Abs(entry - structural)) + ") " + bandTxt);
			if (band == EOf01Band.FloorAboveBand) return planFail(z, "floor-above-band", "floorTicks(" + m_floorTicks + ") " + bandTxt);
			// GX spec rev 1.4 §4.14.4 step 4: StopOk on the rounded structural and the rounded widened (band / floor) stop before proposeSize
			if (!_Of01Rules.StopOk(s, entry, structural, tick) || !_Of01Rules.StopOk(s, entry, stop, tick))
				return planFail(z, "invalid-stop", "entry(" + _Of01Rules.Num(entry) + ") structuralStop(" + _Of01Rules.Num(structural) + ") stop(" + _Of01Rules.Num(stop) + ") tick(" + _Of01Rules.Num(tick)
					+ ") rule(StopOk on the rounded " + (!_Of01Rules.StopOk(s, entry, structural, tick) ? "structural" : "band / floor") + " stop: at least 1 tick beyond the entry, tolerance 1e-6 x tick) risk$/ct("
					+ _Of01Rules.RiskCt(s, entry, stop, bpv()) + ") structuralRisk$/ct(" + _Of01Rules.RiskCt(s, entry, structural, bpv()) + ")");
			double t1;
			if (kMode) t1 = _Of01Rules.KT1(s, z.Extreme, tick);
			else if (TargetMode == ETargetMode.FixedR) t1 = _Of01Rules.FixedRTarget(s, entry, stop, targetR(s), tick);
			else t1 = _Of01Rules.HvnTarget(s, entry, lows, highs, targetOffset(s), tick);
			if (double.IsNaN(t1)) return planFail(z, "no-hvn", "no HVN " + (s > 0 ? "above" : "below") + " the entry in Composite(1, " + TargetProfileSessions + ")");
			double rr = _Of01Rules.RewardToRisk(s, entry, stop, t1);
			if (double.IsNaN(rr) || rr < minRr(s)) return planFail(z, "rr-too-low", "rr(" + _Of01Rules.Num(rr) + ") MinRR(" + _Of01Rules.Num(minRr(s)) + ") t1(" + _Of01Rules.Num(t1) + ")");
			z.Entry = entry; z.Structural = structural; z.Stop = stop; z.T1 = t1; z.Rr = rr; z.Band = band; z.DailyAtr = atr; z.Planned = true;
			z.Runner = kMode ? _Of01Rules.KRunnerTarget(s, t1, nakedPocs(), lows, highs, targetOffset(s), tick) : double.NaN;
			string mode = band == EOf01Band.ClampTight ? "clamp-tight" : band == EOf01Band.ClampWide ? "clamp-wide" : "ok";
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " PLAN zone(" + z.Id + ") side(" + s + ") entry(" + _Of01Rules.Num(entry) + ") stop(" + _Of01Rules.Num(stop) + ") d(" + _Of01Rules.Num(Math.Abs(entry - stop))
					+ ") " + bandTxt + " mode(" + mode + ") basis(" + basis + ") target(" + (kMode ? "KellerExtreme" : TargetMode.ToString()) + ") t1(" + _Of01Rules.Num(t1) + ") rr(" + _Of01Rules.Num(rr)
					+ ") runner(" + _Of01Rules.Num(z.Runner) + ") ub(none)");
			return true;
		}

		private bool planFail(Of01Zone z, string reason, string detail)
		{
			skip(reason, "zone(" + z.Id + ") side(" + z.Side + ") " + detail);
			logSignal("OF01", z.Side, _Of01Rules.EntryEdge(z.Side, z.Lo, z.Hi), _Of01Rules.StructuralStop(z.Side, z.Lo, z.Hi, stopBuffer(z.Side), orderTick()), signalContext(z), false);
			cancel(z, reason, detail);
			return false;
		}

		private void sendEntry(Of01Zone z, int q, double tick)
		{
			bool nonTrendK = kMode && m_trendDay != z.Side;
			if (!m_armedEntry || m_armedZone != z || m_armedQty != q || !GxArmed)
			{
				configureGx(z, q, nonTrendK);
				ExitMarket mkt = new ExitMarket();
				mkt.Tick = tick;
				mkt.Bpv = bpv();
				mkt.EntryStop = z.Stop; mkt.SignalLow = Bars.Low[0]; mkt.SignalHigh = Bars.High[0];
				mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = m_data1Minutes > 0 ? m_data1Minutes : 5;
				string name = kMode ? (z.Side > 0 ? "OF01LK" : "OF01SK") : (z.Side > 0 ? "OF01LE" : "OF01SE");
				exitPlan(z.Side > 0, z.Entry, z.Stop, q, mkt, name);
				m_armedEntry = true; m_armedZone = z; m_armedQty = q;
				double dAtr = z.DailyAtr;
				m_entryStopPctDailyAtr = dAtr > 0 ? Math.Abs(z.Entry - z.Stop) / dAtr : double.NaN;
				m_entryRr = z.Rr;
			}
			if (kMode)
			{
				if (z.Side > 0) { if (hostGate(true)) m_leMkt.Send(q); }
				else { if (hostGate(false)) m_seMkt.Send(q); }
				z.Spent = true;   // one try per zone (no CANCEL: the zone traded or the order was refused)
				return;
			}
			if (z.Side > 0) { if (hostGate(true)) m_leLmt.Send(z.Entry, q); }
			else { if (hostGate(false)) m_seLmt.Send(z.Entry, q); }   // SHORT SIDE UNCONFIRMED — testing must confirm short-side trades (Prog §7.9 item 11)
			z.LimitSent = true;   // working on the next bar (the first-test bar can fill it)
		}

		private void disarmAll()
		{
			if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
			m_armedEntry = false; m_armedZone = null; m_armedQty = 0;
		}

		private void configureGx(Of01Zone z, int q, bool nonTrendK)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.BreakEven = EBreakEven.Off;   // spec 06 §5: no break-even
			GxConfig.BreakEvenOffsetTicks = 0;
			GxConfig.TrailMode = ETrailMode.BarExtreme;   // the aggression trail: host levels through GxTrailLow / GxTrailHigh
			GxConfig.TrailStart = ETrailStart.Immediately;   // active from entry for the whole open position (one shared stop)
			double t1Pts = Math.Abs(z.T1 - z.Entry);
			if (nonTrendK)
			{
				// Keller "at most a scalp in balance": the whole position exits at T1
				GxConfig.TargetMode = PowerLanguage.Function.ETargetMode.SingleTarget;
				GxConfig.T1Value = 0;
				GxConfig.FinalTargetUnit = ETriggerUnit.Points;
				GxConfig.FinalTargetValue = t1Pts;
				GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;
			}
			else
			{
				GxConfig.TargetMode = PowerLanguage.Function.ETargetMode.ScaleOutThenRunner;   // contract 1 at T1, the rest is the aggression runner
				GxConfig.T1Mode = ET1Mode.Trigger;
				GxConfig.T1Unit = ETriggerUnit.Points;
				GxConfig.T1Value = t1Pts;
				GxConfig.T1ScalePct = 0.5;   // floor(q/2) at T1 (Prog §7.2)
				GxConfig.FinalTargetUnit = ETriggerUnit.Points;
				GxConfig.FinalTargetValue = kMode && !double.IsNaN(z.Runner) ? Math.Abs(z.Runner - z.Entry) : 0;   // variant K runner to the next structure
				GxConfig.SingleLotMode = SingleLotMode;
			}
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = flatByExchangeHhmm(FlatHHMM);
			GxConfig.MaxHoldDays = 0; GxConfig.TimeStopBars = TimeStopBars > 0 ? TimeStopBars : 0; GxConfig.TimeStopMinutes = 0;
			GxConfig.NewsExitMinutes = NewsExitMinutes > 0 ? NewsExitMinutes : 0;
			GxConfig.ExitControl = EExitControl.None;
		}

		/// <summary>Ettienne 2026-12-20 (all signals): resolve cost floor once per run via optionalCostFloor(1). No cost row = one startup Warning, floor 0 (stop unchanged); cost row = floor enforced; unknown floor on a row or invalid config = Error + throw.</summary>
		private void ensureFloor()
		{
			if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }
		}

		// ---- Trade management: aggression trail, warning freeze / exit (spec 06 §5, §5a) ----

		private void onFill(int pos)
		{
			m_inTrade = true; m_armedEntry = false;
			m_side = pos > 0 ? +1 : -1;
			m_tradeZone = m_armedZone != null && m_armedZone.Side == m_side ? m_armedZone : null;
			m_armedZone = null;
			if (m_side > 0) m_longFills++; else m_shortFills++;
			m_fill = StrategyInfo.AvgEntryPrice;
			m_mfe = 0; m_mae = 0;
			m_netAtEntry = NetProfit;
			m_tradeQty = Math.Abs(pos);
			m_t1Logged = false; m_t1Filled = false; m_t1Skipped = false; m_frozen = false;
			m_extremeSinceEntry = double.NaN; m_hostExit = null; m_trailBasis = "";
			m_lastStopLogged = double.NaN;
			GxInvalidate = false; GxTrailLow = double.NegativeInfinity; GxTrailHigh = double.PositiveInfinity;
			// T1-SKIPPED (Prog §7.2a): a fill at or beyond T1 is detected by GX ExitSession.Open (SkipT1), which sends no T1 order, trails the
			// whole position and writes its own "OF01 Info: T1-SKIPPED ... t1(<planned T1>)" line; the host only reads GxPosition.T1Skipped.
		}

		private void manage(Of01Ladder bar, double delta, double tick)
		{
			int s = m_side;
			double h = Bars.High[0], l = Bars.Low[0];
			double fav = s > 0 ? h - m_fill : m_fill - l;
			double adv = s > 0 ? m_fill - l : h - m_fill;
			if (fav > m_mfe) m_mfe = fav;
			if (adv > m_mae) m_mae = adv;

			ExitPosition p = GxPosition;
			double stop = p != null ? p.Stop : (m_tradeZone != null ? m_tradeZone.Stop : double.NaN);
			List<Of01Imb> imbs = bar != null ? _Of01Rules.Imbalances(bar, ImbalanceRatio, MinImbalanceVolume) : null;
			List<Of01Run> stacks = bar != null ? qualifiedStacks(bar, imbs, tick) : null;

			// (5) warning exit: an opposite stacked imbalance and bar delta against the trade -> market exit FLOW-WARN (GxInvalidate)
			if (WarnExit && _Of01Rules.FlowWarnExit(s, _Of01Rules.HasStack(stacks, -s), delta))
			{
				GxInvalidate = true; m_hostExit = "FLOW-WARN";
				if (journalOn()) trace(ETraceLevel.Journal, ID + " WARN side(" + s + ") kind(opp-stack) delta(" + _Of01Rules.Num(delta) + ") action(exit) nearHvn(" + nearHvn(Bars.Close[0], tick) + ")");
			}
			// (8) warning freeze: absorption against the trade on the previous bar, or a price/delta divergence
			if (WarnFreeze && !m_frozen && !GxInvalidate)
			{
				string kind = absorptionWarn(s) ? "absorption" : _Of01Rules.DivergenceWarn(s, h, l, m_extremeSinceEntry, delta) ? "divergence" : null;
				if (kind != null)
				{
					m_frozen = true;
					if (journalOn()) trace(ETraceLevel.Journal, ID + " WARN side(" + s + ") kind(" + kind + ") delta(" + _Of01Rules.Num(delta) + ") action(freeze) nearHvn(" + nearHvn(Bars.Close[0], tick) + ")");
				}
			}
			if (s > 0) { if (double.IsNaN(m_extremeSinceEntry) || h > m_extremeSinceEntry) m_extremeSinceEntry = h; }
			else if (double.IsNaN(m_extremeSinceEntry) || l < m_extremeSinceEntry) m_extremeSinceEntry = l;

			// (9) aggression trail: Dale = each new same-side imbalance (or run) beyond stop and entry; variant K = qualified stacks (chained-origin rungs)
			GxTrailLow = double.NegativeInfinity; GxTrailHigh = double.PositiveInfinity;
			if (m_frozen || GxInvalidate || bar == null) return;
			List<Of01Run> clusters = kMode ? stacks : _Of01Rules.Clusters(imbs, tick, 1, 1);
			double cand = _Of01Rules.TrailCandidate(s, clusters, stop, m_fill, trailBuffer(s), tick, kMode ? minStack(s) : 1);
			if (double.IsNaN(cand)) return;
			double lvl = _Of01Rules.GxTrailHostLevel(s, cand, tick);
			if (s > 0) GxTrailLow = lvl; else GxTrailHigh = lvl;
			m_trailBasis = (kMode ? "rung " : "imb ") + _Of01Rules.Num(s > 0 ? cand + trailBuffer(s) * tick : cand - trailBuffer(s) * tick);
		}

		private void afterExitBar()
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
				trace(ETraceLevel.Journal, ID + " T1 side(" + m_side + ") qty(" + p.T1Qty + ") px(" + _Of01Rules.Num(p.T1Level) + ")");
			}
			if (!double.IsNaN(m_lastStopLogged) && p.Stop != m_lastStopLogged)
				trace(ETraceLevel.Journal, ID + " TRAIL side(" + m_side + ") stop(" + _Of01Rules.Num(p.Stop) + ") basis(" + m_trailBasis + ")");
			m_lastStopLogged = p.Stop;
		}

		private void onFlat()
		{
			string reason = GxLastCloseReason ?? "";
			string r = reason == "INVALIDATE" ? (m_hostExit ?? "FLOW-WARN") : reason;
			if (string.IsNullOrEmpty(r)) r = Environment.ApplicationCode == EApplicationCode.Portfolio ? "MM" : "UNKNOWN";
			double pnl = NetProfit - m_netAtEntry;
			double rDollars = m_oneR * bpv() * Math.Max(1, m_tradeQty);
			double px = lastExitPrice();
			if (r == "NEWS" && journalOn())
				trace(ETraceLevel.Journal, ID + " NEWS-EXIT t(" + stamp(Bars.Time[0]) + ") lead(" + NewsExitMinutes + ") pos(" + m_side + ") px(" + _Of01Rules.Num(px) + ")");
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") zone(" + (m_tradeZone != null ? m_tradeZone.Id : 0) + ") reason(" + r + ") px(" + _Of01Rules.Num(px)
					+ ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") rr(" + _Of01Rules.Num(m_entryRr)
					+ ") stopPctDailyAtr(" + _Of01Rules.Num(m_entryStopPctDailyAtr)
					+ ") t1Filled(" + (m_t1Filled ? 1 : 0) + ") t1Skipped(" + (m_t1Skipped ? 1 : 0)
					+ ") frozen(" + (m_frozen ? 1 : 0) + ") entry(" + (kMode ? "KellerRenewed" : "ZoneLimit") + ")");
			resetTrade();
			prune();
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

		// ---- Variant K trend-day classifier (RTH 5m bars; VW-01 §4 item 1 copy) ----

		private void updateTrendDay()
		{
			double h = Bars.High[0], l = Bars.Low[0], c = Bars.Close[0], v = Bars.Volume[0];
			if (v > 0) { m_vwPV += (h + l + c) / 3.0 * v; m_vwV += v; }
			double vwap = m_vwV > 0 ? m_vwPV / m_vwV : double.NaN;
			m_vwHist.Add(vwap);
			int etMin = (int)ToEastern(Bars.Time[0]).TimeOfDay.TotalMinutes;
			if (!double.IsNaN(vwap) && etMin >= _Of01Rules.Minutes(945))
			{
				if (c < vwap) m_closesBelow++;
				else if (c > vwap) m_closesAbove++;
			}
			if (etMin < _Of01Rules.Minutes(ClassifyHHMM)) return;
			if (double.IsNaN(m_ibPoc)) { VpExtra dev = developing(); if (dev != null && dev.poc > 0) m_ibPoc = dev.poc; }
			if (m_trendDay != 0) return;
			int n = m_vwHist.Count;
			double slope = n >= 7 && !double.IsNaN(m_vwHist[n - 1]) && !double.IsNaN(m_vwHist[n - 7]) ? (m_vwHist[n - 1] - m_vwHist[n - 7]) / 6.0 : double.NaN;
			VpExtra d = developing();
			double devPoc = d != null && d.poc > 0 ? d.poc : double.NaN;
			double atr5 = averageTrueRange(Bars, Data1AtrLength);
			int cls = _Of01Rules.ClassifyDay(m_closesBelow, m_closesAbove, slope, devPoc, m_ibPoc, atr5, VwMaxCloses, VwSlopeAtr, VwPocMigAtr);
			if (cls == 0) return;
			m_trendDay = cls;
			if (journalOn() && kMode)
				trace(ETraceLevel.Journal, ID + " CLASSIFY side(" + cls + ") t(" + stamp(Bars.Time[0]) + ") slope(" + _Of01Rules.Num(slope) + ") pocMig(" + _Of01Rules.Num(devPoc - m_ibPoc) + ") atr5(" + _Of01Rules.Num(atr5) + ")");
		}

		// ---- Profiles, context, helpers ----

		private VpExtra composite(int sessions)
		{
			try { return Composite(1, sessions); } catch (Exception) { return null; }
		}

		private VpExtra developing()
		{
			try { return DevelopingExtra(1); } catch (Exception) { return null; }
		}

		private static void addNodes(VpExtra e, bool hvn, List<double> lows, List<double> highs)
		{
			if (e == null) return;
			List<Node> nodes = hvn ? e.hvns : e.lvns;
			if (nodes == null) return;
			foreach (Node n in nodes) { lows.Add(n.low); highs.Add(n.high); }
		}

		private List<double> nakedPocs()
		{
			var res = new List<double>();
			try { foreach (VpExtra e in NakedPocs(1)) if (e != null && e.poc > 0) res.Add(e.poc); }
			catch (Exception) { }
			return res;
		}

		private string nearHvn(double px, double tick)
		{
			VpExtra comp = composite(TargetProfileSessions);
			if (comp == null || comp.hvns == null) return "n";
			foreach (Node n in comp.hvns) if (px >= n.low - 2 * tick && px <= n.high + 2 * tick) return "y";
			return "n";
		}

		private double dailyAtr()
		{
			try { _DailyContext d = DailyContext; return d != null ? d.Atr20d : double.NaN; }   // Atr20d returns the ATR of DailyConfig.atrLength
			catch (Exception) { return double.NaN; }
		}

		private static string stamp(DateTime t) { return t.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture); }

		private static string qualityName(int q)
		{
			return q == 0 ? "Exact" : q == 1 ? "High" : q == 2 ? "Medium" : q == 3 ? "Low" : "Unknown";
		}

		private Dictionary<string, string> signalContext(Of01Zone z)
		{
			var ctx = new Dictionary<string, string>();
			ctx["zone"] = z.Id.ToString(CultureInfo.InvariantCulture);
			ctx["zoneTime"] = z.ZoneTime.ToString("yyyyMMddHHmm", CultureInfo.InvariantCulture);
			ctx["lo"] = _Of01Rules.Num(z.Lo);
			ctx["hi"] = _Of01Rules.Num(z.Hi);
			ctx["levels"] = z.Levels.ToString(CultureInfo.InvariantCulture);
			ctx["quality"] = z.Quality;
			ctx["context"] = z.Context;
			ctx["zoneAtr14"] = _Of01Rules.Num(m_zoneAtr.Value);   // K-FL: zone shifted +/- 0.5 x ATR14(zone TF)
			ctx["d"] = _Of01Rules.Num(double.IsNaN(z.Stop) ? double.NaN : Math.Abs(z.Entry - z.Stop));
			ctx["rr"] = _Of01Rules.Num(z.Rr);
			ctx["t1"] = _Of01Rules.Num(z.T1);
			ctx["entryMode"] = EntryMode.ToString();
			ctx["trendDay"] = m_trendDay == z.Side ? "y" : "n";
			ctx["source"] = "dale-p76";
			return ctx;
		}

		private double bpv()
		{
			try { return Bars.Info.BigPointValue; } catch (Exception) { return 1.0; }
		}

		private double minutesToNews()
		{
			if (NewsExitMinutes <= 0) return double.NaN;
			try { var e = EventCalendar; return e != null ? e.MinutesTo(EEventTier.T1) : double.NaN; }
			catch (Exception) { return double.NaN; }
		}

		private bool newsWindow()
		{
			return _Of01Rules.InNewsExitWindow(minutesToNews(), NewsExitMinutes, m_data1Minutes > 0 ? m_data1Minutes : 5);
		}

		private double equityNow()
		{
			try { return equityBase(); } catch (Exception) { return double.NaN; }
		}

		/// <summary>Skipped entry: one Info line per reason per zone per Globex day (rate-limited), naming the condition.</summary>
		private void skip(string reason, string detail)
		{
			noteSkip(ID + " " + reason);
			if (!m_skipLogged.Add(reason + "|" + detail.Split(' ')[0])) return;
			if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, ID + " Info: SKIP " + reason + ": " + detail);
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

		private void logCfg()
		{
			m_cfgLogged = true;
			ensureFloor();
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ") side(" + Side + ") entryMode(" + EntryMode + ") ratio(" + _Of01Rules.Num(ImbalanceRatio) + ") minVol(" + _Of01Rules.Num(MinImbalanceVolume)
				+ ") minStack(" + MinStackLong + "/" + MinStackShort + ") zoneTf(" + ZoneTfMinutes + " from Data1 " + m_data1Minutes + "m) minAway(" + MinAwayBarsLong + "/" + MinAwayBarsShort
				+ ") zoneMaxSessions(" + ZoneMaxSessions + ") zoneMaxAgeMin(" + ZoneMaxAgeMinutes + ") context(" + ContextMode + " " + _Of01Rules.Num(ContextAtrLong) + "/" + _Of01Rules.Num(ContextAtrShort) + " x " + ContextBars
				+ ") escape(" + EscapeFilter + ") kAgg(" + KAggressionBarsLong + "/" + KAggressionBarsShort + ") stopBasis(" + StopBasis + ") stopBuf(" + StopBufferTicksLong + "/" + StopBufferTicksShort
				+ ") band(" + _Of01Rules.Num(StopMinAtrPctLong) + "-" + _Of01Rules.Num(StopMaxAtrPctLong) + "/" + _Of01Rules.Num(StopMinAtrPctShort) + "-" + _Of01Rules.Num(StopMaxAtrPctShort)
				+ " x dailyAtr" + DailyAtrLength + " " + StopOutOfBandMode + ") target(" + TargetMode + " sessions " + TargetProfileSessions + " off " + TargetOffsetTicksLong + "/" + TargetOffsetTicksShort
				+ " minRR " + _Of01Rules.Num(MinRRLong) + "/" + _Of01Rules.Num(MinRRShort) + " R " + _Of01Rules.Num(TargetRLong) + "/" + _Of01Rules.Num(TargetRShort)
				+ ") trail(buf " + TrailBufferTicksLong + "/" + TrailBufferTicksShort + ") warn(exit " + WarnExit + " freeze " + WarnFreeze + ") closeTop(" + _Of01Rules.Num(CloseTopFrac) + ") volFloor(" + _Of01Rules.Num(VolFloorPct)
				+ ") timeStop(" + TimeStopBars + ") singleLot(" + SingleLotMode + ") window(" + EntryStartHHMM + "-" + EntryEndHHMM + ") flat(" + FlatHHMM
				+ ") policy(" + AcceptancePolicy + ") maxTradePct(" + _Of01Rules.Num(MaxSingleTradeNetProfitPct) + ") outlierPct(" + _Of01Rules.Num(OutlierRemovalPct)
				+ ") costFloor(on) floorTicks(" + m_floorTicks + ")" + tickCfgFields() + " roll(" + RollDetection
				+ ") evtCoverage(" + (EventConfig.allowPartialCoverage ? "partial" : "strict")
				+ ") newsExitMin(" + (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off")
				+ ") flow(McBidAsk Prefer, quality <= High) holdoutCut(2025-01-01)"
				+ " sizing(sizer " + SizingMode + " risk " + _Of01Rules.Num(RiskPct) + " of equity, allocation and ADV caps: see SIZE Info config)"
				+ " control(" + ControlArm + ")");
		}

		private bool entryCutoff()
		{
			bool open = !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat);
			if (open && etToExchangeHhmm(FlatHHMM) != gxRegularFlatByHhmm())
				open = !gxPastFlatCutoff(etToExchangeHhmm(FlatHHMM), NoEntryMinutesBeforeFlat);
			if (open) return false;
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
