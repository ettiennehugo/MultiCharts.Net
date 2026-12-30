// ## 1. Identity
// Catalogue ID: AV-01
// ID mapping: AV-01 -> _AV_01_SwingHighAVWAP.Strategy.CS (class _AV_01_SwingHighAVWAP).
// Name: AV-01 swing-high AVWAP reclaim (swing sleeve)
// Header version: 2
// Rules version: spec 05 rev 1.8 (full-spec GX-5 rebuild; shared rules programme overview).
// Study class: _AV_01_SwingHighAVWAP
// File: sandbox/_AV_01_SwingHighAVWAP.Strategy.CS
// Stage: sandbox
// Owner approval: Approved for Batch 1 full-spec rebuild (decision 3 of 2026-11-22); SHORT SIDE UNCONFIRMED — testing must confirm short-side trades (Prog §7.9 item 11)
//
// ## 2. Provenance
// Source: specs/strategies/05-av-01-swing-high-avwap-reclaim.md (rev 1.8), specs/strategies/00-programme-overview.md, specs/batch1-full-spec-plan.md, catalogue AV-01, EX-04, RG-06; Shannon, Maximum Trading Gains with Anchored VWAP.
// Taken from the source: 60m zigzag swing-high anchor (AnchorK x ATR), anchor AVWAP from the extreme bar, prior-close SMA50 (or TSMOM) daily filter, >= 10 closes below then a close above AVWAP + delta60, first 15m fractal HL above the AVWAP, buy-stop above the HL bar, stop HL - 1 tick floored at max(0.3 x ATR20d, cost floor), half at the swing high with an EX-04 runner trail on the new impulse AVWAP (60m closes), invalidation, 20-session max hold, roll-ahead flatten, news blackout and NewsExitMinutes, optional adds, short mirror.
// Research assumption: SHORT SIDE UNCONFIRMED — testing must confirm short-side trades (Prog §7.9 item 11). delta60 = max(2 ticks, 0.10 x ATR14(60m)), setup cancel, 09:45-15:30 ET window, half-and-trail, 60m trail closes, invalidation, 20-session max hold, 1-session roll lead, SMA50 filter choice and Trail-mode +1 R activation are PROPOSED items per spec 05 §14.
//
// ## 3. Hypothesis
// Mechanism: buyers since the last significant swing high are under water while price is below that swing-high AVWAP and sell rallies to break even; once price reclaims and holds above it that supply is absorbed and the shorts from the high are under water (Cat. AV-01).
// Link: specs/strategies/05-av-01-swing-high-avwap-reclaim.md.
//
// ## 4. Trade walkthrough
// Trigger: the newest confirmed 60m (Data2) zigzag swing high (AnchorKLong x ATR(20) of Data2) anchors an AVWAP accumulated from the extreme bar and usable from confirmation. With the prior completed daily close above the 50-day SMA, >= BarsBelowMinLong closed 60m closes below the AVWAP followed by a 60m close above AVWAP + delta60 is the reclaim. The first confirmed 15m (Data1) fractal (strength 3) pivot low labelled HL above the AVWAP after the reclaim arms buy-stop AV01LE at the confirming bar high + 1 tick. A 60m close below AVWAP - delta60 before the fill cancels the setup.
// Management: initial stop = HL - 1 tick, at least max(SwingFloorAtr20dLong x ATR20d, cost floor) from the planned entry (optionalCostFloor(1)). Shared #159 three-cap sizer (or FixedContracts). Optional OnNewPullback adds (default None).
// Exit: embedded GX. TargetMode = SwingHigh scales floor(q/2) at the anchor swing-high price (AV01LT1) and trails the runner at the new impulse AVWAP - TrailOffsetTicksLong on closed 60m bars; T1 already passed at the planned entry -> whole position trails with AV01 Info: T1-SKIPPED. TargetMode = Trail trails the whole position from +1 R. Invalidation (60m close below the anchor AVWAP - delta60 before T1), 60m trail close, max hold MaxHoldSessions, roll-ahead flatten, optional news exit. Overnight and weekend holds allowed.
// Short (SHORT SIDE UNCONFIRMED — testing must confirm short-side trades (Prog §7.9 item 11)): mirror from a confirmed 60m zigzag swing low (close < SMA50), >= BarsAboveMinShort closes above then a close below AVWAP - delta60, first 15m LH below the AVWAP, sell-stop AV01SE = confirming bar low - 1 tick.
//
// ## 5. Timing
// Signal evaluated: closed 15-minute Data1 bars; the anchor, reclaim, setup cancel, invalidation and trail use closed 60-minute Data2 bars (M-MTF HtfClosedBar, P2 rule). SignalTf = M15 runs the reclaim / cancel count on the 15m closes instead.
// Order sent: buy-stop AV01LE / sell-short-stop AV01SE; optional add stops AV01LA1..2 / AV01SA1..2; GX stop, T1 limit and market exits.
// Can fill: next bar or later for resting stops/limits. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one direction (no reversals). Adds only when AddMode = OnNewPullback (default None).
// Re-entry: one trade per anchor/reclaim; after any exit a new trade needs a new >= BarsBelowMinLong spell below the AVWAP and a new close above AVWAP + delta60 (short mirror).
// Same session after a stop: only from a new reclaim.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES, then @NQ swing sleeve; CL/GC/ZN later. No symbol is hard-coded.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 15-minute, Data2 = 60-minute, the same symbol (spec 05 §2), dxFeed continuous unadjusted, 24h Globex template; Bar Magnifier 1m on Data1.
// Data1: 15-minute HL / LH trigger, orders and GX management. Tests use data through 2024-12-31 only.
// Data2: 60-minute anchor zigzag, anchor AVWAP, ATR14(60m) for delta60, reclaim, cancel, invalidation and trail closes.
// Further series: 1-day series on AdvDataStream (normally Data3) required when SizingMode = ThreeCap. With Data1 not 15-minute or Data2 not 60-minute the strategy logs one Warning and takes no trades.
// Warmup: 60 sessions (50-day filter and anchors).
//
// ## 9. Entry and filters
// All of these must be true: live anchor, reclaim (loss) signal not cancelled, confirmed 15m HL / LH beyond the AVWAP, trend filter on (prior daily close vs SMA50, or TSMOM), Side allows the direction, RTH signal bar inside EntryStartHHMM..EntryEndHHMM, before an early-close cutoff, not a roll-window day nor within RollFlattenSessions of the next Table roll date, not in EventBlackout or the NewsExitMinutes window, valid stop, shared sizer q >= 1.
// Skip when: filter-off, filter-warmup, no-anchor, reclaim-cancel, roll-lead, roll-window, event-blackout, news-window, risk-budget, after-cutoff, side-off, invalid-stop, add-profit, add-risk.
// Entry cutoff: no entry outside 09:45-15:30 ET (defaults), and none on or after an early-close flat-by cutoff (positions are held over it).
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = min(qA, qR, qV) (programme overview §7.8.1), or FixedContracts in mechanics mode. No arbitrary position-size cap.
// Risk limit: qR keeps q x widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity; q < 1 skips with the sizer's rate-limited "size 0 (<cap>)" line and ends that side's day.
// Size is never shrunk to fit a stop: yes. Cost floor: optionalCostFloor(1) resolved once at startup — a symbol with no cost row logs one Warning at startup and no cost floor applies, so the stop distance is unchanged (Ettienne 2026-12-20); symbols with a cost row enforce the floor.
//
// ## 11. Orders, execution, and costs
// Entry order: AV01LE (Buy Stop) / AV01SE (SellShort Stop); adds AV01LA1, AV01LA2, AV01SA1, AV01SA2.
// Exit orders: embedded GX prefix AV01 (AV01LS/SS, AV01LT1/ST1, AV01LX/SX). GX HoldOvernight with MaxHoldDays = MaxHoldSessions; works 24h on the Globex chart.
// Fill assumption: resting stop/limit orders; market exits fill next bar; a stop gapped through fills at the next bar's open (gap slippage). IOG is off.
// Costs: MultiCharts commission and slippage. Stop distance is floored via optionalCostFloor(1) (no cost row logs one startup Warning and leaves the stop unchanged).
//
// ## 12. Trade management
// While open: embedded GX (exitBar), EX-04 trail on the new impulse AVWAP via GxTrailLow / GxTrailHigh on closed 60m bars, invalidation, trail close and roll flatten via GxInvalidate, news exit via GxMinutesToNews, max hold via GX MaxHoldDays, optional adds.
//
// ## 13. Exits
// Exit orders: embedded GX exitPlan and exitBar. Hold up to 20 sessions (MaxHoldSessions, GX MaxHoldDays, exit at the 15:45 ET cutoff of the last session); overnight and weekend holds allowed. Same-bar precedence: MM force-close -> stop -> T1 -> news exit -> roll flatten -> invalidation / 60m trail close -> max hold -> trail update.
// Hard stop: HL - 1 tick / LH + 1 tick, widened to at least max(SwingFloorAtr20d x ATR20d, optionalCostFloor(1)) from the planned entry; frozen at entry.
// Target: TargetMode = SwingHigh scales floor(q/2) at the anchor swing extreme and trails the runner; TargetMode = Trail trails the whole position after +1 R.
// Time exit: MaxHoldSessions (default 20) trading sessions, at the 15:45 ET cutoff (early-close aware); roll flatten at the 15:45 ET bar of the session RollFlattenSessions before a Table roll date.
// Invalidation: before T1 (trail not on), a 60m close below the anchor AVWAP - delta60 (short: above AVWAP + delta60); after the trail is on, a 60m close beyond the impulse AVWAP -/+ TrailOffsetTicks.
//
// ## 14. Regimes
// Suitable: daily uptrend (close > SMA50) with a pullback below the swing-high AVWAP that is reclaimed.
// Unsuitable: no 60m swings, roll leads, tier-1 macro blackouts.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "AV").
// Engines enabled: M-PA AtrZigZag on Data2 (anchor; "zzs" extra instance when AnchorKShort differs) plus ExtraPriceAction fractal roles "hl" / "lh" on Data1, M-DAILY (smaLength 50, Atr20d, Tsmom), M-EVENT tier-1 blackout with partial coverage, M-INSTR cost floor and Table rolls, embedded GX, shared #159 sizer. The anchor and impulse AVWAPs are local accumulators (no M-AVWAP).
// Engine settings enabled: set in Create/StartCalc. RollDetection = Table (the CME roll-date table from the Data1 profile, contract years 2000-2035, RollTableFromProfile; Off on a non-futures symbol). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: closed bars only; pivots exist from confirmation; Data2 bars are read through HtfClosedBar (P2).
// Repaint: Not applicable.
// Survivorship: Not applicable.
// Rolls: RollDetection Table; anchors dropped at a roll splice; no entries and a flatten RollFlattenSessions before each Table roll date.
// Data quality: Not yet verified natively on a chart.
// Other: SHORT SIDE UNCONFIRMED — testing must confirm short-side trades (Prog §7.9 item 11). Spec-vs-GX note: in TargetMode = Trail, GX ETrailStart.AtTrigger is close-based, whereas spec 05 §5a writes low <= entry - 1 R for shorts; shared _GenericExit is left untouched.
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below (spec 05 sections 6, 8.1 and 8.2). An invalid input logs Error and the run takes no trades.
// Fixed or research-tuned: AnchorKLong / AnchorKShort, SignalTf and TargetMode are the registered 2 x 2 x 2 sweep; the rest is fixed.
//
// Input: Side
// Purpose: direction filter: which arms may trade (long swing-high reclaim, short swing-low loss)
// Default: Both (owner-approved 2026-11-11 09:52 ET)
// Units: ESide
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly drops armed short triggers with AV-01 Info: SKIP side-off; ShortOnly drops long triggers
// Interactions: the short arm is SHORT SIDE UNCONFIRMED until the 20-trade short review
// Fixed or research-tuned: fixed per registration
//
// Input: AnchorKLong / AnchorKShort
// Purpose: zigzag reversal size that confirms the 60m swing high (long anchor) / swing low (short anchor)
// Default: 3.0 / 3.0
// Units: x ATR(20) of the 60-minute Data2 series
// Range: > 0 (registered sweep {2.0, 3.0}; otherwise Error, no trades)
// Effect: larger gives fewer, more significant anchors; when the two differ the short anchors come from a separate zigzag instance (role zzs)
// Interactions: anchor AVWAP, T1 (the anchor swing extreme)
// Fixed or research-tuned: research-tuned (registered sweep)
//
// Input: SignalTf
// Purpose: timeframe of the reclaim / loss close count and of the setup cancel
// Default: H60
// Units: ESignalTf
// Range: H60, M15
// Effect: H60 counts closed 60m closes against the anchor AVWAP; M15 counts the 15m closes against the same (60m-accumulated) AVWAP
// Interactions: BarsBelowMinLong / BarsAboveMinShort; the HL / LH trigger is always 15m
// Fixed or research-tuned: research-tuned (registered sweep {H60, M15})
//
// Input: TargetMode
// Purpose: target structure
// Default: SwingHigh
// Units: ETargetMode
// Range: SwingHigh, Trail
// Effect: SwingHigh scales floor(q/2) at the anchor swing extreme (retest) and trails the runner on the impulse AVWAP; Trail has no fixed target and trails the whole position from +1 R
// Interactions: SingleLotMode, TrailOffsetTicksLong / TrailOffsetTicksShort
// Fixed or research-tuned: research-tuned (registered sweep {SwingHigh, Trail})
//
// Input: BarsBelowMinLong / BarsAboveMinShort
// Purpose: length of the spell beyond the anchor AVWAP before a reclaim (long: closes below) / loss (short: closes above) counts
// Default: 10 / 10
// Units: signal-TF bars (closed 60m bars for SignalTf H60)
// Range: >= 1 (otherwise Error, no trades)
// Effect: larger demands a longer spell under (over) the AVWAP before the reclaim (loss)
// Interactions: SignalTf
// Fixed or research-tuned: fixed (Cat. AV-01)
//
// Input: TrendFilter
// Purpose: daily regime gate at the prior completed daily close
// Default: Sma50
// Units: ETrendFilter
// Range: Sma50, Tsmom
// Effect: Sma50: long needs PrevClose > SMA50, short PrevClose < SMA50; Tsmom: long needs Tsmom(12 months) > 0, short < 0; NaN logs SKIP filter-warmup
// Interactions: M-DAILY (smaLength = 50, tsmomLookbacks)
// Fixed or research-tuned: fixed (PROPOSED choice)
//
// Input: SwingFloorAtr20dLong / SwingFloorAtr20dShort
// Purpose: minimum initial stop distance from the planned entry, as a multiple of the daily ATR20
// Default: 0.3 / 0.3
// Units: x ATR20d
// Range: >= 0 (otherwise Error, no trades)
// Effect: the stop is widened to max(this x ATR20d, cost floor) from the planned entry when the HL - 1 tick (LH + 1 tick) stop is closer
// Interactions: optionalCostFloor(1), RiskPct
// Fixed or research-tuned: fixed (Cat. AV-01)
//
// Input: MaxHoldSessions
// Purpose: time stop for the swing position
// Default: 20
// Units: trading sessions after the entry session (GX MaxHoldDays)
// Range: 5..30 (otherwise Error, no trades)
// Effect: market exit at the 15:45 ET cutoff (early-close aware) of the last session; journaled MAXHOLD
// Interactions: RollFlattenSessions (a roll usually ends the hold first)
// Fixed or research-tuned: fixed (PROPOSED)
//
// Input: RollFlattenSessions
// Purpose: roll-ahead lead: no entries from, and flatten at the 15:45 ET bar of, the session this many sessions before a Table roll date
// Default: 1
// Units: sessions before the roll date
// Range: 1..3 (otherwise Error, no trades)
// Effect: no position is held across the splice of the unadjusted continuous series; journaled ROLL
// Interactions: RollDetection Table
// Fixed or research-tuned: fixed (PROPOSED)
//
// Input: TrailOffsetTicksLong / TrailOffsetTicksShort
// Purpose: EX-04 trail offset from the new impulse AVWAP and the trail-close exit distance
// Default: 2 / 2
// Units: ticks
// Range: >= 1 (otherwise Error, no trades)
// Effect: larger trails farther from the impulse AVWAP and exits later on a 60m close through it
// Interactions: TargetMode
// Fixed or research-tuned: fixed (EX-04)
//
// Input: AddMode
// Purpose: allow adds to an open swing position on a new confirmed 15m HL / LH
// Default: None
// Units: EAddMode
// Range: None, OnNewPullback
// Effect: None never adds; OnNewPullback arms an add stop above a new HL above the impulse AVWAP (below a new LH below it) while the profit gate holds, inside the entry window
// Interactions: MaxAdds, AddContracts, AddMinRLong / AddMinRShort, AddStopMode, M-PORT AddPolicy
// Fixed or research-tuned: fixed per registration
//
// Input: MaxAdds
// Purpose: maximum adds per trade
// Default: 2
// Units: adds
// Range: 0..4 (otherwise Error, no trades)
// Effect: limits add legs (AV01LA1..2 / AV01SA1..2)
// Interactions: AddMode
// Fixed or research-tuned: fixed (PROPOSED)
//
// Input: AddContracts
// Purpose: contracts per add
// Default: 1
// Units: contracts
// Range: 1..5 (otherwise Error, no trades)
// Effect: size of each add leg
// Interactions: AddMode, MaxAdds
// Fixed or research-tuned: fixed (PROPOSED)
//
// Input: AddMinRLong / AddMinRShort
// Purpose: in-profit gate for an add: last close at least this many current R beyond the average entry
// Default: 1.0 / 1.0
// Units: R (re-based on each add fill)
// Range: 0.5..3 (otherwise Error, no trades)
// Effect: larger requires more open profit before an add
// Interactions: AddMode
// Fixed or research-tuned: fixed (PROPOSED)
//
// Input: AddStopMode
// Purpose: whole-position stop handling on an add fill
// Default: RaiseToAddLow
// Units: EAddStopMode
// Range: RaiseToAddLow, KeepCurrent
// Effect: RaiseToAddLow moves the stop one-way to the add HL - 1 tick (short: lowers it to the LH + 1 tick); KeepCurrent leaves it
// Interactions: AddMode
// Fixed or research-tuned: fixed
//
// Input: NewsExitMinutes
// Purpose: minutes before a tier-1 scheduled release to flatten the swing position and block entries
// Default: 0 (off; PROPOSED)
// Units: minutes
// Range: 0..120; <= 0 = disabled (above 120: Error, no trades)
// Effect: > 0 flattens at the last closed 15m bar with 0 < MinutesTo(T1) < NewsExitMinutes + 15 (overnight too) and blocks entries in that window; 0 holds through releases with the stop
// Interactions: EventConfig tier-1 blackout (-2/+10 min)
// Fixed or research-tuned: fixed (PROPOSED; a non-zero value is a separate registered trial)
//
// Input: EntryStartHHMM
// Purpose: first ET time (15m bar close stamp) at which an entry stop may be sent
// Default: 945
// Units: ET HHMM
// Range: valid clock < EntryEndHHMM (otherwise Error, no trades)
// Effect: later delays entries after the RTH open
// Interactions: EntryEndHHMM
// Fixed or research-tuned: fixed (PROPOSED)
//
// Input: EntryEndHHMM
// Purpose: last ET time (15m bar close stamp) at which an entry or add stop may be sent
// Default: 1530 (PROPOSED)
// Units: ET HHMM
// Range: valid clock > EntryStartHHMM (otherwise Error, no trades)
// Effect: a pending trigger is not sent after this time (SKIP after-cutoff); it is sent again in the next session's window while its setup is alive
// Interactions: EntryStartHHMM
// Fixed or research-tuned: fixed (PROPOSED)
//
// Input: SingleLotMode
// Purpose: target vs runner behaviour when the sized quantity q == 1 in TargetMode = SwingHigh
// Default: ExitAtT1
// Units: ESingleLotMode
// Range: ExitAtT1, RunnerOnly
// Effect: ExitAtT1 exits the single lot at T1; RunnerOnly skips T1 and trails the single lot as a runner
// Interactions: TargetMode, shared sizer q
// Fixed or research-tuned: fixed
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
// Purpose: maximum initial trade risk as a fraction of equity on the widened stop (qR cap); the spec name RiskFractionPct is this input
// Default: 0.01 (1%)
// Units: fraction of equity, 0 to 1 (1 = 100%)
// Range: (0, 1] (otherwise Error, no trades)
// Effect: caps q x widened stop distance x BigPointValue <= RiskPct x equity; also bounds open risk on adds
// Interactions: SizingMode, optionalCostFloor(1), SwingFloorAtr20dLong / SwingFloorAtr20dShort, AddMode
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
// Range: 0 or >= 3 here (Data2 is the 60m series; a 1-day series is required when SizingMode = ThreeCap)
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
// Interactions: logSignal ctx logs the K-FL-anchor and K-SMA control values
// Fixed or research-tuned: fixed (research control)
//
// Input: AcceptancePolicy
// Purpose: offline evaluator acceptance policy tag recorded in CFG
// Default: BigWinnerTrend (owner 2026-11-10 19:44 ET)
// Units: EAcceptancePolicy
// Range: CatalogueDefault, BigWinnerTrend
// Effect: journaled in the CFG line for offline evaluation; trading is unchanged
// Interactions: MaxSingleTradeNetProfitPct, OutlierRemovalPct
// Fixed or research-tuned: fixed
//
// Input: MaxSingleTradeNetProfitPct
// Purpose: single-trade net profit share recorded in CFG (logged only under big-winner-trend, not a gate)
// Default: 0.1 (10%)
// Units: fraction, 0 to 1 (1 = 100%)
// Range: (0, 1] (otherwise Error, no trades)
// Effect: journaled in the CFG line for offline evaluation
// Interactions: AcceptancePolicy
// Fixed or research-tuned: fixed
//
// Input: OutlierRemovalPct
// Purpose: offline evaluator top-winner trim fraction recorded in CFG (the top-1% trim of big-winner-trend)
// Default: 0.01 (1%)
// Units: fraction, 0 to 1 (1 = 100%)
// Range: (0, 0.1] (otherwise Error, no trades)
// Effect: journaled in the CFG line for offline evaluation
// Interactions: AcceptancePolicy
// Fixed or research-tuned: fixed
//
// ## 18. Acceptance policy
// Policy: big-winner-trend
// Predeclared before any result was read: yes (owner 2026-11-10 19:44 ET: "yes, use the big-winner rule"; short arm too, owner 2026-11-11 09:52 ET). No result for this file has been read.
// Premise: a swing-trend strategy earns from a few large trend winners, so the 10% largest-winner cap is not applied.
// big-winner-trend: cost-adjusted expectancy E = P(win) x avg win - P(loss) x avg loss > 0, and E stays > 0 after removing the largest 1% of winning trades (K = max(1, ceil(0.01 x winners))); every other Prog §6 gate still applies; long and short judged separately.
// catalogue-default: Not applied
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
// journalArm name: AV01LE / AV01SE.
// logSignal tag: AV01
// Lines: AV-01 CFG, AV-01 ANCHOR, AV-01 RECLAIM, AV-01 CANCEL, AV-01 Info: SKIP <reason>, AV-01 T1, AV-01 TRAIL, AV-01 TRAIL-CLOSE, AV-01 INVALIDATION, AV-01 ROLL-EXIT, AV-01 HOLD, AV-01 ADD, AV-01 NEWS-EXIT, AV-01 EXIT, AV01 Info: T1-SKIPPED.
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
	// Pure AV-01 rules (spec 05 rev 1.8), free of MultiCharts types so tests/Av01Tests can run them off MultiCharts.
	// side = +1 long (swing-high anchor, reclaim), -1 short (swing-low anchor, loss). SHORT SIDE UNCONFIRMED — testing must confirm short-side trades (Prog §7.9 item 11)
	internal enum EAv01PivotLabel { Other, HL, LH }
	internal enum EAv01AddStopMode { RaiseToAddLow, KeepCurrent }
	internal enum EAv01TrendFilter { Sma50, Tsmom }
	internal enum EAv01Filter { Ok, Off, Warmup }
	/// <summary>Outcome of one signal-TF close in the reclaim (loss) state machine.</summary>
	internal enum EAv01SetupEvent { None, Spell, DeadBand, Reset, Reclaim, Cancel }

	/// <summary>One AVWAP accumulated from its anchor bar forward: typical price (H+L+C)/3 weighted by volume, as _AvwapManager.</summary>
	internal sealed class Av01Avwap
	{
		private double m_pv, m_p2v, m_v;
		private double m_tpSum;
		private int m_n;
		public int Bars { get { return m_n; } }
		public double Value { get { return m_v > 0 ? m_pv / m_v : double.NaN; } }
		public double Sigma
		{
			get
			{
				if (!(m_v > 0)) return double.NaN;
				double v = m_pv / m_v, vr = m_p2v / m_v - v * v;
				return vr > 0 ? Math.Sqrt(vr) : 0;
			}
		}
		/// <summary>K-SMA control: unweighted mean typical price over the bars since the anchor (length = bars since anchor).</summary>
		public double Sma { get { return m_n > 0 ? m_tpSum / m_n : double.NaN; } }
		public void Reset() { m_pv = m_p2v = m_v = 0; m_tpSum = 0; m_n = 0; }
		public void Add(double high, double low, double close, double volume)
		{
			double tp = (high + low + close) / 3.0;
			m_n++;
			m_tpSum += tp;
			if (volume > 0) { m_pv += tp * volume; m_p2v += tp * tp * volume; m_v += volume; }
		}
		public void CopyFrom(Av01Avwap o) { m_pv = o.m_pv; m_p2v = o.m_p2v; m_v = o.m_v; m_tpSum = o.m_tpSum; m_n = o.m_n; }
	}

	/// <summary>Wilder ATR (seed = SMA of the first n true ranges), for ATR14 of the 60-minute Data2 series (delta60).</summary>
	internal sealed class Av01Atr
	{
		private readonly int m_len;
		private double m_prevClose = double.NaN, m_sum, m_atr = double.NaN;
		private int m_n;
		public Av01Atr(int length) { m_len = length < 1 ? 1 : length; }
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

	/// <summary>Per-side anchor and reclaim (loss) state (spec 05 §4, §5a).</summary>
	internal sealed class Av01Side
	{
		public readonly int Side;
		public bool Has;
		public long Key;                       // anchor identity (extreme bar time ticks)
		public DateTime AnchorTime, UsableFrom, AvLast;
		public double AnchorPx = double.NaN;   // swing high (long) / swing low (short): T1 in TargetMode SwingHigh
		public readonly Av01Avwap Av = new Av01Avwap();
		public int Count;                      // signal-TF closes in the current spell beyond the AVWAP
		public bool Reclaimed;                 // reclaim (long) / loss (short) seen and not cancelled
		public DateTime ReclaimTime = DateTime.MinValue;
		public bool AnchorDone;                // FLAT-BY-MM: no re-entry on this anchor
		public bool Pending, Sized;
		public double Trigger = double.NaN, PivotPx = double.NaN, Structural = double.NaN, Widened = double.NaN, T1 = double.NaN;
		public DateTime PivotTime = DateTime.MinValue;
		public int Qty;
		public int DelayLeft = -1;             // ControlArm = DelayEntryBars
		public double DelayPivot = double.NaN;
		public DateTime DelayPivotTime = DateTime.MinValue;
		public Av01Side(int side) { Side = side; }
		public void Clear()
		{
			Has = false; Key = 0; AnchorPx = double.NaN; Av.Reset(); AvLast = DateTime.MinValue;
			AnchorDone = false;
			ResetSetup();
			Disarm();
		}
		public void ResetSetup() { Count = 0; Reclaimed = false; ReclaimTime = DateTime.MinValue; DelayLeft = -1; DelayPivot = double.NaN; DelayPivotTime = DateTime.MinValue; }
		public void Disarm() { Pending = false; Sized = false; Trigger = PivotPx = Structural = Widened = T1 = double.NaN; PivotTime = DateTime.MinValue; Qty = 0; }

		/// <summary>One signal-TF close through the reclaim (loss) state machine; see _Av01Rules.SetupStep.</summary>
		public EAv01SetupEvent Step(double close, double avwap, double delta, int minBars)
		{
			EAv01SetupEvent e = _Av01Rules.SetupStep(Side, close, avwap, delta, minBars, ref Count, ref Reclaimed);
			if (e == EAv01SetupEvent.Cancel) ReclaimTime = DateTime.MinValue;
			return e;
		}
	}

	internal static class _Av01Rules
	{
		public const int TsmomMonths = 12;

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

		public static List<string> Validate(
			double anchorKLong, double anchorKShort, int barsBelowLong, int barsAboveShort,
			double swingFloorLong, double swingFloorShort, int maxHold, int rollFlatten, int trailLong, int trailShort,
			int maxAdds, int addContracts, double addMinRLong, double addMinRShort, int newsExit,
			int entryStart, int entryEnd, double riskPct, double maxSingleTradePct, double outlierPct)
		{
			var bad = new List<string>();
			if (!(Finite(anchorKLong) && anchorKLong > 0)) bad.Add("AnchorKLong must be > 0");
			if (!(Finite(anchorKShort) && anchorKShort > 0)) bad.Add("AnchorKShort must be > 0");
			if (barsBelowLong < 1) bad.Add("BarsBelowMinLong must be >= 1");
			if (barsAboveShort < 1) bad.Add("BarsAboveMinShort must be >= 1");
			if (!(Finite(swingFloorLong) && swingFloorLong >= 0)) bad.Add("SwingFloorAtr20dLong must be >= 0");
			if (!(Finite(swingFloorShort) && swingFloorShort >= 0)) bad.Add("SwingFloorAtr20dShort must be >= 0");
			if (maxHold < 5 || maxHold > 30) bad.Add("MaxHoldSessions must be 5..30");
			if (rollFlatten < 1 || rollFlatten > 3) bad.Add("RollFlattenSessions must be 1..3");
			if (trailLong < 1) bad.Add("TrailOffsetTicksLong must be >= 1");
			if (trailShort < 1) bad.Add("TrailOffsetTicksShort must be >= 1");
			if (maxAdds < 0 || maxAdds > 4) bad.Add("MaxAdds must be 0..4");
			if (addContracts < 1 || addContracts > 5) bad.Add("AddContracts must be 1..5");
			if (!(Finite(addMinRLong) && addMinRLong >= 0.5 && addMinRLong <= 3)) bad.Add("AddMinRLong must be 0.5..3");
			if (!(Finite(addMinRShort) && addMinRShort >= 0.5 && addMinRShort <= 3)) bad.Add("AddMinRShort must be 0.5..3");
			if (newsExit > 120) bad.Add("NewsExitMinutes must be <= 120");
			if (!ValidClock(entryStart)) bad.Add("EntryStartHHMM is not a valid clock");
			if (!ValidClock(entryEnd)) bad.Add("EntryEndHHMM is not a valid clock");
			if (ValidClock(entryStart) && ValidClock(entryEnd) && !(Minutes(entryStart) < Minutes(entryEnd))) bad.Add("need EntryStartHHMM < EntryEndHHMM");
			if (!(Finite(riskPct) && riskPct > 0 && riskPct <= 1)) bad.Add("RiskPct must be in (0, 1]");
			if (!(Finite(maxSingleTradePct) && maxSingleTradePct > 0 && maxSingleTradePct <= 1)) bad.Add("MaxSingleTradeNetProfitPct must be in (0, 1]");
			if (!(Finite(outlierPct) && outlierPct > 0 && outlierPct <= 0.1)) bad.Add("OutlierRemovalPct must be in (0, 0.1]");
			return bad;
		}

		/// <summary>Entry window on the 15m bar's ET close stamp: EntryStartHHMM <= t <= EntryEndHHMM.</summary>
		public static bool InEntryWindow(int etMinutes, int entryStartHHMM, int entryEndHHMM)
		{
			return etMinutes >= Minutes(entryStartHHMM) && etMinutes <= Minutes(entryEndHHMM);
		}

		/// <summary>delta60 = max(2 ticks, 0.10 x ATR14(60m)) (spec 05 §4 item 3, PROPOSED); 2 ticks while the ATR is warming up.</summary>
		public static double Delta60(double tick, double atr14)
		{
			double floor = 2 * tick;
			if (double.IsNaN(atr14) || !(atr14 > 0)) return floor;
			return Math.Max(floor, 0.10 * atr14);
		}

		/// <summary>Reclaim / loss state machine on one signal-TF close (spec 05 §4 items 3 and 5; §5a mirror).
		/// Long, before the reclaim: close < AVWAP extends the spell (Spell); close > AVWAP + delta reclaims when the spell has at least
		/// minBars closes (Reclaim), else restarts it (Reset); a close in [AVWAP, AVWAP + delta] neither extends nor breaks it (DeadBand).
		/// Long, after the reclaim: close < AVWAP - delta cancels it (Cancel) and that close is bar 1 of a fresh spell. Short mirrors.</summary>
		public static EAv01SetupEvent SetupStep(int side, double close, double avwap, double delta, int minBars, ref int count, ref bool reclaimed)
		{
			if (double.IsNaN(avwap) || double.IsNaN(close)) return EAv01SetupEvent.None;
			bool beyond = side > 0 ? close < avwap : close > avwap;                       // on the "wrong" side of the AVWAP
			bool through = side > 0 ? close > avwap + delta : close < avwap - delta;      // reclaim (loss) close
			bool cancel = side > 0 ? close < avwap - delta : close > avwap + delta;       // setup cancel close
			if (reclaimed)
			{
				if (!cancel) return EAv01SetupEvent.None;
				reclaimed = false; count = 1;
				return EAv01SetupEvent.Cancel;
			}
			if (beyond) { count++; return EAv01SetupEvent.Spell; }
			if (through)
			{
				if (count >= minBars) { reclaimed = true; return EAv01SetupEvent.Reclaim; }
				count = 0;
				return EAv01SetupEvent.Reset;
			}
			return EAv01SetupEvent.DeadBand;
		}

		/// <summary>Daily regime at the prior completed daily close: Sma50 compares PrevClose with the SMA50, Tsmom the sign of TSMOM.</summary>
		public static EAv01Filter TrendFilter(int side, EAv01TrendFilter mode, double prevClose, double sma50, double tsmom)
		{
			if (mode == EAv01TrendFilter.Tsmom)
			{
				if (double.IsNaN(tsmom)) return EAv01Filter.Warmup;
				return (side > 0 ? tsmom > 0 : tsmom < 0) ? EAv01Filter.Ok : EAv01Filter.Off;
			}
			if (double.IsNaN(prevClose) || double.IsNaN(sma50)) return EAv01Filter.Warmup;
			return (side > 0 ? prevClose > sma50 : prevClose < sma50) ? EAv01Filter.Ok : EAv01Filter.Off;
		}

		/// <summary>Trigger pivot: long confirmed 15m fractal pivot low labelled HL above the AVWAP; short pivot high labelled LH below it.</summary>
		public static bool TriggerPivotMatches(int side, bool pivotIsHigh, EAv01PivotLabel label, double pivotPrice, double avwap)
		{
			if (double.IsNaN(avwap)) return false;
			if (side > 0) return !pivotIsHigh && label == EAv01PivotLabel.HL && pivotPrice > avwap;
			return pivotIsHigh && label == EAv01PivotLabel.LH && pivotPrice < avwap;
		}

		/// <summary>Buy-stop = confirming bar high + 1 tick; sell-stop = confirming bar low - 1 tick.</summary>
		public static double TriggerPrice(int side, double barHigh, double barLow, double tick)
		{
			return side > 0 ? barHigh + tick : barLow - tick;
		}

		/// <summary>Structural stop: HL - 1 tick (long) / LH + 1 tick (short).</summary>
		public static double StructuralStop(int side, double pivotPrice, double tick)
		{
			return side > 0 ? pivotPrice - tick : pivotPrice + tick;
		}

		/// <summary>Minimum stop distance: max(swingFloorAtr x ATR20d, cost floor points); a NaN ATR contributes nothing.</summary>
		public static double MinStopDistance(double swingFloorAtr, double atr20d, double floorPoints)
		{
			double swing = double.IsNaN(atr20d) || !(atr20d > 0) ? 0 : swingFloorAtr * atr20d;
			double fl = floorPoints > 0 ? floorPoints : 0;
			return Math.Max(swing, fl);
		}

		/// <summary>Widen the structural stop to at least minDistance from the planned entry; 0 leaves it unchanged.</summary>
		public static double Widen(int side, double entry, double structuralStop, double minDistance)
		{
			if (!(minDistance > 0)) return structuralStop;
			if (side > 0) return entry - structuralStop < minDistance ? entry - minDistance : structuralStop;
			return structuralStop - entry < minDistance ? entry + minDistance : structuralStop;
		}

		/// <summary>T1 already passed: long px >= T1, short px <= T1 (the same test as _GenericExit.ExitSession.SkipT1).</summary>
		/// <summary>GX spec rev 1.4 §4.14.4 step 4: the stop is at least 1 tick beyond the planned entry; tick-relative tolerance 1e-6 x tick, exact on grid prices for any tick size.</summary>
		public static bool StopOk(int side, double entry, double stop, double tick)
		{
			if (double.IsNaN(entry) || double.IsNaN(stop)) return false;
			double tol = 1e-6 * tick;
			return side > 0 ? stop <= entry - tick + tol : side < 0 && stop >= entry + tick - tol;
		}
		public static bool IsT1Passed(int side, double px, double t1)
		{
			if (double.IsNaN(t1)) return false;
			return side > 0 ? px >= t1 : px <= t1;
		}

		public static double RewardToRisk(int side, double entry, double stop, double t1)
		{
			double r = Math.Abs(entry - stop);
			if (!(r > 0) || double.IsNaN(t1)) return double.NaN;
			return side * (t1 - entry) / r;
		}

		/// <summary>EX-04 trail stop on the new impulse AVWAP: long AVWAP - offset ticks, short AVWAP + offset ticks.</summary>
		public static double TrailLevel(int side, double avwap, int offsetTicks, double tick)
		{
			return side > 0 ? avwap - offsetTicks * tick : avwap + offsetTicks * tick;
		}

		/// <summary>Host level for GxTrailLow / GxTrailHigh: GX BarExtreme moves it one more tick (long down, short up).</summary>
		public static double GxTrailHostLevel(int side, double avwap, int offsetTicks, double tick)
		{
			return side > 0 ? avwap - (offsetTicks - 1) * tick : avwap + (offsetTicks - 1) * tick;
		}

		/// <summary>EX-04 trail close: long 60m close < impulse AVWAP - offset ticks; short 60m close > impulse AVWAP + offset ticks.</summary>
		public static bool TrailCloseExit(int side, double close, double avwap, int offsetTicks, double tick)
		{
			if (double.IsNaN(avwap)) return false;
			double lvl = TrailLevel(side, avwap, offsetTicks, tick);
			return side > 0 ? close < lvl : close > lvl;
		}

		/// <summary>Invalidation before T1: long 60m close < anchor AVWAP - delta60; short 60m close > anchor AVWAP + delta60.</summary>
		public static bool InvalidationClose(int side, double close, double avwap, double delta)
		{
			if (double.IsNaN(avwap)) return false;
			return side > 0 ? close < avwap - delta : close > avwap + delta;
		}

		public static double TightenOneWay(int side, double currentStop, double candidate)
		{
			return side > 0 ? Math.Max(currentStop, candidate) : Math.Min(currentStop, candidate);
		}

		/// <summary>Trading sessions from day (exclusive) to the next roll date on or after it (inclusive), weekends skipped: 0 on the
		/// roll date, 1 on the last session before it. int.MaxValue when no roll date is ahead (no Table, or a non-futures symbol).</summary>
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

		/// <summary>Roll lead: no new entries from RollFlattenSessions sessions before the roll date through the roll date.</summary>
		public static bool RollLead(int sessionsToRoll, int rollFlattenSessions) { return sessionsToRoll <= rollFlattenSessions; }

		/// <summary>Roll flatten: at or after the 15:45 ET bar of the session RollFlattenSessions before the roll, or any later session up to the roll date.</summary>
		public static bool RollFlattenDue(int sessionsToRoll, int rollFlattenSessions, int etMinutes, int flatEtHHMM)
		{
			if (sessionsToRoll < rollFlattenSessions) return true;
			return sessionsToRoll == rollFlattenSessions && etMinutes >= Minutes(flatEtHHMM);
		}

		/// <summary>Add trigger pivot: long new HL above the trade's impulse AVWAP; short new LH below it.</summary>
		public static bool AddPivotOk(int side, bool pivotIsHigh, EAv01PivotLabel label, double pivotPrice, double impulseAvwap)
		{
			return TriggerPivotMatches(side, pivotIsHigh, label, pivotPrice, impulseAvwap);
		}

		public static bool AddProfitGateOk(int side, double close, double avgEntry, double addMinR, double currentOneR)
		{
			if (!(currentOneR > 0)) return false;
			return side > 0 ? close >= avgEntry + addMinR * currentOneR : close <= avgEntry - addMinR * currentOneR;
		}

		public static double AddStopCandidate(int side, EAv01AddStopMode mode, double currentStop, double pivotPrice, double tick)
		{
			if (mode == EAv01AddStopMode.KeepCurrent) return currentStop;
			return TightenOneWay(side, currentStop, StructuralStop(side, pivotPrice, tick));
		}

		/// <summary>Open-risk check for an add: risk from the average entry after the add to the new whole-position stop, in dollars, <= RiskPct x equity.</summary>
		public static bool AddOpenRiskOk(int side, int openQty, double avgEntry, int addQty, double addEntry, double newStop, double bpv, double equity, double riskPct)
		{
			if (!(equity > 0) || double.IsNaN(equity)) return true;   // equity unknown: the MM / sizer decide elsewhere
			int q = openQty + addQty;
			if (q <= 0) return true;
			double avg = (avgEntry * openQty + addEntry * addQty) / q;
			double riskPts = side > 0 ? avg - newStop : newStop - avg;
			if (riskPts < 0) riskPts = 0;
			return riskPts * bpv * q <= equity * riskPct;
		}

		/// <summary>News exit / news window: 0 < minutesTo < N + bar minutes (Prog §7.6).</summary>
		public static bool InNewsExitWindow(double minutesTo, int newsExitMinutes, int barMinutes)
		{
			if (newsExitMinutes <= 0 || double.IsNaN(minutesTo)) return false;
			return minutesTo > 0 && minutesTo < newsExitMinutes + barMinutes;
		}

		/// <summary>Anchor expiry (M-AVWAP maxAgeSessions 30, spec 05 §3 PROPOSED): older than maxAgeSessions completed sessions.</summary>
		public static bool AnchorExpired(int ageSessions, int maxAgeSessions) { return ageSessions > maxAgeSessions; }

		/// <summary>K-FL-anchor control (spec 05 §10): a deterministic fake anchor 20..60 signal bars before the real confirmation.</summary>
		public static int FakeAnchorOffset(long anchorKey)
		{
			long k = anchorKey < 0 ? -anchorKey : anchorKey;
			return 20 + (int)((k / 600000000L) % 41);   // keyed by the anchor minute, so every run picks the same fake anchor
		}
	}
}
#if !AV01_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _AV_01_SwingHighAVWAP : _VolumeProfileFuturesBase
	{
		// Spec 05 §8.1: nested typed enums; ESingleLotMode, ESizingMode and EAddStopMode are reused from shared top-level types.
		public enum ESide { Both, LongOnly, ShortOnly }
		public enum ESignalTf { H60, M15 }
		public enum ETargetMode { SwingHigh, Trail }
		public enum ETrendFilter { Sma50, Tsmom }
		public enum EAddMode { None, OnNewPullback }
		public enum EControlArm { None, RandomEntry, ShiftLevels, DelayEntryBars }
		public enum EAcceptancePolicy { CatalogueDefault, BigWinnerTrend }

		private const string ID = "AV-01";
		private const string RulesVersion = "spec05-rev1.8";
		private const string SizeZeroReason = "size 0 (sizer)";
		private const int TriggerMinutes = 15;        // Data1: 15m HL / LH trigger and orders (spec 05 §2)
		private const int AnchorMinutes = 60;         // Data2: 60m anchor, AVWAP, reclaim, trail closes
		private const int FractalStrength15m = 3;     // Cat. §2.1: fractal N = 3 on 15m
		private const int AnchorAtrLength = 20;       // zigzag ATR(20) on 60m
		private const int DeltaAtrLength = 14;        // delta60 = max(2 ticks, 0.10 x ATR14(60m))
		private const int AnchorMaxAgeSessions = 30;  // M-AVWAP maxAgeSessions (spec 05 §3, PROPOSED)
		private const int RthCloseEtHHMM = 1545;      // RTH close 15m bar: max-hold and roll-flatten time (spec 05 §5)

		protected override string PortfolioFamily { get { return "AV"; } }

		// ---- Spec 05 §8.1 & §8.2 Inputs (all percentage inputs are 0-1 fractions) ----
		[Input] public ESide Side { get; set; }
		[Input] public double AnchorKLong { get; set; }
		[Input] public double AnchorKShort { get; set; }
		[Input] public ESignalTf SignalTf { get; set; }
		[Input] public ETargetMode TargetMode { get; set; }
		[Input] public int BarsBelowMinLong { get; set; }
		[Input] public int BarsAboveMinShort { get; set; }
		[Input] public ETrendFilter TrendFilter { get; set; }
		[Input] public double SwingFloorAtr20dLong { get; set; }
		[Input] public double SwingFloorAtr20dShort { get; set; }
		[Input] public int MaxHoldSessions { get; set; }
		[Input] public int RollFlattenSessions { get; set; }
		[Input] public int TrailOffsetTicksLong { get; set; }
		[Input] public int TrailOffsetTicksShort { get; set; }
		[Input] public EAddMode AddMode { get; set; }
		[Input] public int MaxAdds { get; set; }
		[Input] public int AddContracts { get; set; }
		[Input] public double AddMinRLong { get; set; }
		[Input] public double AddMinRShort { get; set; }
		[Input] public EAddStopMode AddStopMode { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		[Input] public int EntryStartHHMM { get; set; }
		[Input] public int EntryEndHHMM { get; set; }
		[Input] public ESingleLotMode SingleLotMode { get; set; }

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

		public _AV_01_SwingHighAVWAP(object _ctx) : base(_ctx)
		{
			Side = ESide.Both;
			AnchorKLong = 3.0; AnchorKShort = 3.0;
			SignalTf = ESignalTf.H60;
			TargetMode = ETargetMode.SwingHigh;
			BarsBelowMinLong = 10; BarsAboveMinShort = 10;
			TrendFilter = ETrendFilter.Sma50;
			SwingFloorAtr20dLong = 0.3; SwingFloorAtr20dShort = 0.3;
			MaxHoldSessions = 20;
			RollFlattenSessions = 1;
			TrailOffsetTicksLong = 2; TrailOffsetTicksShort = 2;
			AddMode = EAddMode.None;
			MaxAdds = 2;
			AddContracts = 1;
			AddMinRLong = 1.0; AddMinRShort = 1.0;
			AddStopMode = EAddStopMode.RaiseToAddLow;
			NewsExitMinutes = 0;
			EntryStartHHMM = 945;
			EntryEndHHMM = 1530;
			SingleLotMode = ESingleLotMode.ExitAtT1;
			SizingMode = ESizingMode.ThreeCap;
			AllocationPct = _PortSize.AllocationPctClassDefault;
			RiskPct = _PortSize.RiskPctDefault;
			MaxAdvPct = _PortSize.MaxAdvPctDefault;
			FixedContracts = _PortSize.FixedContractsDefault;
			AdvDataStream = _PortSize.AdvDataStreamDefault;
			ControlArm = EControlArm.None;
			AcceptancePolicy = EAcceptancePolicy.BigWinnerTrend;
			MaxSingleTradeNetProfitPct = 0.1;
			OutlierRemovalPct = 0.01;
		}

		// ---- Orders ----
		private IOrderPriced m_leStp, m_seStp;
		private IOrderPriced m_la1, m_la2, m_sa1, m_sa2;

		// ---- Run state ----
		private bool m_invalid, m_cfgLogged, m_noSeries;
		private int m_floorTicks;
		private bool m_floorResolved;      // Ettienne 2026-12-20 (all signals): resolved once per run via optionalCostFloor(1)
		private bool m_splitZigzag;        // AnchorKShort != AnchorKLong: short anchors from the "zzs" zigzag

		// ---- Bar rings: closed 60m Data2 bars (anchor AVWAP, ATR14, age) and 15m Data1 bars (impulse AVWAP back-fill) ----
		private struct HBar { public DateTime t; public double h, l, c, v; public DateTime day; }
		private readonly List<HBar> m_h60 = new List<HBar>();
		private readonly List<HBar> m_m15 = new List<HBar>();
		private const int H60Keep = 2500;  // ~100 Globex sessions of 60m bars (anchors expire after 30 sessions)
		private const int M15Keep = 400;   // the trigger HL extreme is a few 15m bars before its confirmation
		private DateTime m_h60Seen = DateTime.MinValue;
		private readonly Av01Atr m_atr60 = new Av01Atr(DeltaAtrLength);
		private long m_lastHighKey, m_lastLowKey;

		// ---- Anchors / setups ----
		private readonly Av01Side m_L = new Av01Side(+1);
		private readonly Av01Side m_S = new Av01Side(-1);

		// ---- Daily state ----
		private DateTime m_day = DateTime.MinValue;
		private bool m_rollDay, m_longDoneDay, m_shortDoneDay;
		private int m_sessionsToRoll = int.MaxValue;
		private readonly HashSet<string> m_skipLogged = new HashSet<string>();
		private DateTime m_cutoffLogDay = DateTime.MinValue;
		private int m_armedSide;

		// ---- Open trade ----
		private bool m_inTrade, m_armedEntry;
		private int m_side;
		private Av01Side m_tradeAnchor;
		private long m_tradeAnchorKey;
		private readonly Av01Avwap m_tradeAv = new Av01Avwap();   // the original anchor AVWAP (invalidation), kept even if a newer anchor replaces the side's anchor
		private DateTime m_tradeAvLast = DateTime.MinValue;
		private readonly Av01Avwap m_impAv = new Av01Avwap();     // EX-04 new impulse AVWAP anchored at the entry HL / LH bar (15m Data1)
		private DateTime m_impLast = DateTime.MinValue;
		private DateTime m_tradePivotTime = DateTime.MinValue;
		private double m_tradeT1 = double.NaN;
		private bool m_plannedT1Skipped;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR;
		private double m_entryRewardR = double.NaN, m_entryStopPctDailyAtr = double.NaN;
		private int m_tradeQty, m_lastPosAbs, m_holdDays;
		private DateTime m_holdDay = DateTime.MinValue;
		private bool m_t1Logged, m_t1Filled, m_t1Skipped;
		private double m_lastStopLogged = double.NaN;
		private string m_hostExit = "";    // why this host raised GxInvalidate: ROLL, INVALIDATION or TRAIL-CLOSE

		// ---- Adds ----
		private int m_addCount;
		private bool m_addPending;
		private double m_addTrigger = double.NaN, m_addPivot = double.NaN, m_addStop = double.NaN;
		private DateTime m_addLastPivotTime = DateTime.MinValue;

		protected override void Create()
		{
			base.Create();
			GxOrderPrefix = "AV01"; createGxOrders();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;
			InstrumentConfig.applyCostFloor = true;
			NeedsDaily = true; DailyConfig.atrRestartOnRoll = false;
			m_leStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "AV01LE", EOrderAction.Buy));
			m_seStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "AV01SE", EOrderAction.SellShort));
			m_la1 = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "AV01LA1", EOrderAction.Buy));
			m_la2 = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "AV01LA2", EOrderAction.Buy));
			m_sa1 = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "AV01SA1", EOrderAction.SellShort));
			m_sa2 = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "AV01SA2", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: first in StartCalc, before base.StartCalc
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			// M-DAILY (spec 05 §3): DailyConfig.smaLength drives the property named Sma200, so with 50 it is the SMA50 of the level closes.
			NeedsDaily = true; DailyConfig.atrRestartOnRoll = false; DailyConfig.smaLength = 50; DailyConfig.atrLength = 20;
			// Anchor zigzag (spec 05 §3): PRICEACTION AtrZigZag on the 60-minute Data2, atrMultiple = AnchorKLong, ATR(20).
			PriceActionConfig.enabled = true;
			PriceActionConfig.dataStream = 2;
			PriceActionConfig.pivotMode = EPivotMode.AtrZigZag;
			PriceActionConfig.atrMultiple = AnchorKLong > 0 ? AnchorKLong : 3.0;
			PriceActionConfig.atrLength = AnchorAtrLength;
			ExtraPriceAction.Clear();
			// HL / LH trigger: fractal PRICEACTION instances on the 15-minute Data1 (roles "hl" and "lh"; identical configs share one engine).
			var hl = new PriceActionConfig { enabled = true, role = "hl", dataStream = 1, pivotMode = EPivotMode.Fractal, strength = FractalStrength15m, candles = false };
			var lh = new PriceActionConfig { enabled = true, role = "lh", dataStream = 1, pivotMode = EPivotMode.Fractal, strength = FractalStrength15m, candles = false };
			ExtraPriceAction.Add(hl); ExtraPriceAction.Add(lh);
			m_splitZigzag = AnchorKShort != AnchorKLong && AnchorKShort > 0;
			if (m_splitZigzag)
				ExtraPriceAction.Add(new PriceActionConfig { enabled = true, role = "zzs", dataStream = 2, pivotMode = EPivotMode.AtrZigZag, atrMultiple = AnchorKShort, atrLength = AnchorAtrLength, candles = false });
			ControlMode = ControlArm == EControlArm.RandomEntry ? EControlMode.RandomEntry
				: ControlArm == EControlArm.ShiftLevels ? EControlMode.ShiftLevels
				: ControlArm == EControlArm.DelayEntryBars ? EControlMode.DelayEntryBars
				: EControlMode.None;
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);
			base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve once at startup so a symbol with no cost row logs its one Warning here
			List<string> bad = _Av01Rules.Validate(
				AnchorKLong, AnchorKShort, BarsBelowMinLong, BarsAboveMinShort,
				SwingFloorAtr20dLong, SwingFloorAtr20dShort, MaxHoldSessions, RollFlattenSessions, TrailOffsetTicksLong, TrailOffsetTicksShort,
				MaxAdds, AddContracts, AddMinRLong, AddMinRShort, NewsExitMinutes,
				EntryStartHHMM, EntryEndHHMM, RiskPct, MaxSingleTradeNetProfitPct, OutlierRemovalPct);
			if (!Enum.IsDefined(typeof(ESide), Side)) bad.Add("Side is not a defined ESide");
			if (!Enum.IsDefined(typeof(ESignalTf), SignalTf)) bad.Add("SignalTf is not a defined ESignalTf");
			if (!Enum.IsDefined(typeof(ETargetMode), TargetMode)) bad.Add("TargetMode is not a defined ETargetMode");
			if (!Enum.IsDefined(typeof(ETrendFilter), TrendFilter)) bad.Add("TrendFilter is not a defined ETrendFilter");
			if (!Enum.IsDefined(typeof(EAddMode), AddMode)) bad.Add("AddMode is not a defined EAddMode");
			if (!Enum.IsDefined(typeof(EAddStopMode), AddStopMode)) bad.Add("AddStopMode is not a defined EAddStopMode");
			if (!Enum.IsDefined(typeof(ESingleLotMode), SingleLotMode)) bad.Add("SingleLotMode is not a defined ESingleLotMode");
			if (!Enum.IsDefined(typeof(EControlArm), ControlArm)) bad.Add("ControlArm is not a defined EControlArm");
			if (!Enum.IsDefined(typeof(EAcceptancePolicy), AcceptancePolicy)) bad.Add("AcceptancePolicy is not a defined EAcceptancePolicy");
			IInstrument d2 = null;
			try { d2 = IsExist(2) ? BarsOfData(2) : null; } catch (Exception) { d2 = null; }
			if (!isMinutes(Bars, TriggerMinutes) || !isMinutes(d2, AnchorMinutes))
			{
				m_noSeries = true;
				if (traceOn(ETraceLevel.Warning)) trace(ETraceLevel.Warning, ID + " Warning: needs Data1 = 15-minute and Data2 = 60-minute of the same symbol (spec 05 section 2): no trades");
			}
			if (bad.Count > 0)
			{
				m_invalid = true;
				if (traceOn(ETraceLevel.Error)) trace(ETraceLevel.Error, ID + " Error: invalid inputs — " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_invalid = false; m_cfgLogged = false; m_noSeries = false;
			m_floorTicks = 0; m_floorResolved = false;
			m_h60.Clear(); m_m15.Clear(); m_h60Seen = DateTime.MinValue; m_atr60.Reset();
			m_lastHighKey = 0; m_lastLowKey = 0;
			m_L.Clear(); m_S.Clear();
			m_day = DateTime.MinValue; m_cutoffLogDay = DateTime.MinValue;
			m_rollDay = false; m_longDoneDay = false; m_shortDoneDay = false; m_sessionsToRoll = int.MaxValue;
			m_skipLogged.Clear();
			m_armedSide = 0;
			resetTrade();
		}

		private void resetTrade()
		{
			m_inTrade = false; m_armedEntry = false; m_side = 0; m_tradeAnchor = null; m_tradeAnchorKey = 0;
			m_tradeAv.Reset(); m_tradeAvLast = DateTime.MinValue;
			m_impAv.Reset(); m_impLast = DateTime.MinValue; m_tradePivotTime = DateTime.MinValue;
			m_tradeT1 = double.NaN; m_plannedT1Skipped = false;
			m_fill = 0; m_mfe = 0; m_mae = 0; m_netAtEntry = 0; m_oneR = 0;
			m_entryRewardR = double.NaN; m_entryStopPctDailyAtr = double.NaN;
			m_tradeQty = 0; m_lastPosAbs = 0; m_holdDays = 0; m_holdDay = DateTime.MinValue;
			m_t1Logged = false; m_t1Filled = false; m_t1Skipped = false;
			m_lastStopLogged = double.NaN;
			m_hostExit = "";
			m_addCount = 0; m_addPending = false; m_addTrigger = double.NaN; m_addPivot = double.NaN; m_addStop = double.NaN;
			m_addLastPivotTime = DateTime.MinValue;
			GxInvalidate = false; GxTrailLow = double.NaN; GxTrailHigh = double.NaN;
		}

		private static bool isMinutes(IInstrument b, int minutes)
		{
			try { return b != null && b.Info.Resolution.Type == EResolution.Minute && b.Info.Resolution.Size == minutes; }
			catch (Exception) { return false; }
		}

		private double dailyAtr20()
		{
			try { _DailyContext d = DailyContext; return d != null ? d.Atr20d : double.NaN; }
			catch (Exception) { return double.NaN; }
		}

		private double tsmom()
		{
			try
			{
				_DailyContext d = DailyContext;
				int n = DailyConfig.tsmomLookbacks != null && DailyConfig.tsmomLookbacks.Length > 0 ? DailyConfig.tsmomLookbacks[0] : 252;   // 12-month TSMOM (RG-06)
				return d != null ? d.Tsmom(n) : double.NaN;
			}
			catch (Exception) { return double.NaN; }
		}

		private EAv01Filter filterState(int side, out string detail)
		{
			double prev = double.NaN, sma = double.NaN, ts = double.NaN;
			try { _DailyContext d = DailyContext; if (d != null) { prev = d.PrevClose; sma = d.Sma200; } } catch (Exception) { }   // Sma200 is the SMA of DailyConfig.smaLength (50) closes
			EAv01TrendFilter mode = TrendFilter == ETrendFilter.Tsmom ? EAv01TrendFilter.Tsmom : EAv01TrendFilter.Sma50;
			if (mode == EAv01TrendFilter.Tsmom) ts = tsmom();
			detail = mode == EAv01TrendFilter.Tsmom ? "tsmom " + _Av01Rules.Num(ts) : "sma50 " + _Av01Rules.Num(sma) + " prevClose " + _Av01Rules.Num(prev);
			return _Av01Rules.TrendFilter(side, mode, prev, sma, ts);
		}

		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();

			DateTime day = GlobexDate(Bars.Time[0]);
			if (day != m_day) newDay(day);

			double tick = orderTick();   // rev 1.4 §4.14.2 item 1: order prices use MinMove / PriceScale
			bool h60 = false;
			if (!m_noSeries)
			{
				takeM15();
				h60 = takeH60();
				updateAnchors(h60, tick);
			}

			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos, tick);
			if (pos != 0) manage(h60, pos, tick);

			GxMinutesToNews = minutesToNews();
			exitBar();

			if (pos != 0)
			{
				afterExitBar(pos);
				if (AddMode == EAddMode.OnNewPullback) manageAdds(pos, tick);
				return;
			}
			if (m_inTrade) onFlat();
			// Fill-bar stop: the resting entry filled and hit its protective stop on the same bar. That was the reclaim's trade.
			if (m_armedEntry && !GxArmed)
			{
				m_armedEntry = false;
				Av01Side a = m_armedSide > 0 ? m_L : m_armedSide < 0 ? m_S : null;
				if (a != null) { a.Disarm(); a.ResetSetup(); }
			}

			if (m_invalid || m_noSeries) { disarmAll(); return; }
			if (m_rollDay || rollOn(1))
			{
				if (!m_rollDay) skip("roll-window", "Data1 is on a roll: no entry today");
				m_rollDay = true;
				disarmAll();
				return;
			}
			if (_Av01Rules.RollLead(m_sessionsToRoll, RollFlattenSessions))
			{
				if (m_L.Pending || m_S.Pending) skip("roll-lead", "sessionsToRoll(" + m_sessionsToRoll + ") RollFlattenSessions(" + RollFlattenSessions + "): no new entry before the roll");
				disarmAll();
				return;
			}
			evaluateEntries(tick);
		}

		private void newDay(DateTime day)
		{
			m_day = day; m_rollDay = false; m_longDoneDay = false; m_shortDoneDay = false;
			m_skipLogged.Clear();
			coverageWarn(day);
			m_sessionsToRoll = RollDetection == ERollDetection.Off ? int.MaxValue : _Av01Rules.SessionsToRoll(tradingDayKey(Bars.Time[0]), RollDates);
			if (IsRollWindow(day))
			{
				m_rollDay = true;
				skip("roll-window", "Globex day " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " is a roll-window day");
			}
		}

		// ---- Bars: closed 15m Data1 and closed 60m Data2 (M-MTF P2) ----

		private void takeM15()
		{
			m_m15.Add(new HBar { t = Bars.Time[0], h = Bars.High[0], l = Bars.Low[0], c = Bars.Close[0], v = Bars.Volume[0], day = GlobexDate(Bars.Time[0]) });
			if (m_m15.Count > M15Keep) m_m15.RemoveRange(0, m_m15.Count - M15Keep);
		}

		/// <summary>True once per new closed Data2 (60m) bar under the M-MTF closed-bar rule; appends it to the 60m ring and the ATR14.</summary>
		private bool takeH60()
		{
			if (!IsExist(2)) { logMissingData("Data2"); return false; }
			if (BarsOfData(2).CurrentBar < 2) return false;
			DateTime t; double o, h, l, c, v;
			HtfClosedBar(2, 0, out t, out o, out h, out l, out c, out v);
			if (t == m_h60Seen || t == DateTime.MinValue) return false;
			m_h60Seen = t;
			m_h60.Add(new HBar { t = t, h = h, l = l, c = c, v = v, day = GlobexDate(t) });
			if (m_h60.Count > H60Keep) m_h60.RemoveRange(0, m_h60.Count - H60Keep);
			m_atr60.Add(h, l, c);
			return true;
		}

		private double delta60(double tick) { return _Av01Rules.Delta60(tick, m_atr60.Value); }

		private int h60IndexAt(DateTime t)
		{
			for (int i = m_h60.Count - 1; i >= 0; i--) { if (m_h60[i].t == t) return i; if (m_h60[i].t < t) return -1; }
			return -1;
		}

		// ---- Anchors, AVWAP and the reclaim (loss) state machine ----

		private void updateAnchors(bool h60, double tick)
		{
			if (rollOn(1))
			{   // anchors older than the roll splice are dropped (spec 05 §2, M-AVWAP invalidate-on-roll)
				dropAnchor(m_L, "roll"); dropAnchor(m_S, "roll");
			}
			_PriceActionEngine zzL = PriceActionEngine;
			_PriceActionEngine zzS = m_splitZigzag ? PriceActionFor(2, "zzs") : zzL;
			if (zzL != null) { _Pivot p = zzL.LastHigh(0); if (p != null && p.extremeTime.Ticks != m_lastHighKey) { m_lastHighKey = p.extremeTime.Ticks; newAnchor(m_L, p); } }
			if (zzS != null) { _Pivot p = zzS.LastLow(0); if (p != null && p.extremeTime.Ticks != m_lastLowKey) { m_lastLowKey = p.extremeTime.Ticks; newAnchor(m_S, p); } }
			foldAnchor(m_L); foldAnchor(m_S);
			double d = delta60(tick);
			if (h60)
			{
				expire(m_L); expire(m_S);
				if (SignalTf == ESignalTf.H60) { HBar b = m_h60[m_h60.Count - 1]; stepSetup(m_L, b.t, b.c, d); stepSetup(m_S, b.t, b.c, d); }
			}
			if (SignalTf == ESignalTf.M15) { stepSetup(m_L, Bars.Time[0], Bars.Close[0], d); stepSetup(m_S, Bars.Time[0], Bars.Close[0], d); }
		}

		private void newAnchor(Av01Side a, _Pivot p)
		{
			int i = h60IndexAt(p.extremeTime);
			if (i < 0)
			{
				if (traceOn(ETraceLevel.Warning)) trace(ETraceLevel.Warning, ID + " Warning: anchor extreme bar " + p.extremeTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " is not among the kept 60m bars; anchor ignored");
				return;
			}
			if (a.Pending && StrategyInfo.MarketPosition == 0 && journalOn())
				trace(ETraceLevel.Journal, ID + " " + Bars.Time[0].ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " side(" + a.Side + ") entry stop " + _Av01Rules.Num(a.Trigger) + " cancelled unfilled: a new swing " + (a.Side > 0 ? "high" : "low") + " anchor");
			disarmSide(a);
			a.Clear();
			a.Has = true; a.Key = p.extremeTime.Ticks;
			a.AnchorTime = p.extremeTime; a.UsableFrom = p.confirmTime;
			a.AnchorPx = a.Side > 0 ? m_h60[i].h : m_h60[i].l;
			for (int k = i; k < m_h60.Count; k++) { HBar b = m_h60[k]; a.Av.Add(b.h, b.l, b.c, b.v); a.AvLast = b.t; }
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " ANCHOR tag(AV:" + (a.Side > 0 ? "SwingHigh" : "SwingLow") + ":" + a.AnchorTime.ToString("yyyyMMddHHmm", CultureInfo.InvariantCulture)
					+ ") side(" + a.Side + ") " + (a.Side > 0 ? "high(" : "low(") + _Av01Rules.Num(a.AnchorPx) + ") extremeTime(" + a.AnchorTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
					+ ") usable(" + a.UsableFrom.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ") avwap(" + _Av01Rules.Num(a.Av.Value) + ")");
		}

		/// <summary>Fold the 60m bars newer than the last one in the anchor AVWAP.</summary>
		private void foldAnchor(Av01Side a)
		{
			if (!a.Has) return;
			for (int k = 0; k < m_h60.Count; k++)
			{
				HBar b = m_h60[k];
				if (b.t <= a.AvLast) continue;
				a.Av.Add(b.h, b.l, b.c, b.v); a.AvLast = b.t;
			}
		}

		private void dropAnchor(Av01Side a, string why)
		{
			if (!a.Has) return;
			if (a.Pending) skip("no-anchor", "side(" + a.Side + ") anchor dropped (" + why + "): pending trigger cancelled");
			disarmSide(a);
			a.Clear();
		}

		private int ageSessions(Av01Side a)
		{
			int n = 0; DateTime prev = DateTime.MinValue;
			for (int i = 0; i < m_h60.Count; i++)
			{
				if (m_h60[i].t < a.AnchorTime) continue;
				if (m_h60[i].day != prev) { if (prev != DateTime.MinValue) n++; prev = m_h60[i].day; }
			}
			return n;
		}

		private void expire(Av01Side a)
		{
			if (a.Has && _Av01Rules.AnchorExpired(ageSessions(a), AnchorMaxAgeSessions)) dropAnchor(a, "older than " + AnchorMaxAgeSessions + " sessions");
		}

		private void stepSetup(Av01Side a, DateTime t, double close, double delta)
		{
			if (!a.Has || t <= a.UsableFrom) return;
			int min = a.Side > 0 ? BarsBelowMinLong : BarsAboveMinShort;
			int spell = a.Count;
			EAv01SetupEvent e = a.Step(close, a.Av.Value, delta, min);
			if (e == EAv01SetupEvent.Reclaim)
			{
				a.ReclaimTime = Bars.Time[0];
				string fd; EAv01Filter f = filterState(a.Side, out fd);
				if (journalOn())
					trace(ETraceLevel.Journal, ID + " RECLAIM side(" + a.Side + ") t(" + t.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ") " + (a.Side > 0 ? "barsBelow(" : "barsAbove(") + spell
						+ ") close(" + _Av01Rules.Num(close) + ") avwap(" + _Av01Rules.Num(a.Av.Value) + ") delta60(" + _Av01Rules.Num(delta) + ") filter(" + fd + " " + f + ") signalTf(" + SignalTf + ")");
			}
			else if (e == EAv01SetupEvent.Cancel)
			{
				if (journalOn())
					trace(ETraceLevel.Journal, ID + " CANCEL side(" + a.Side + ") t(" + t.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ") close(" + _Av01Rules.Num(close)
						+ ") avwap(" + _Av01Rules.Num(a.Av.Value) + ") delta60(" + _Av01Rules.Num(delta) + "): a new reclaim needs a fresh spell");
				if (a.Pending) skip("reclaim-cancel", "side(" + a.Side + ") close(" + _Av01Rules.Num(close) + ") back beyond AVWAP -/+ delta60: pending trigger cancelled");
				disarmSide(a);
			}
		}

		// ---- Trigger, gates, sizing and resting entry orders ----

		private void evaluateEntries(double tick)
		{
			tryTrigger(m_L, tick);
			// SHORT SIDE UNCONFIRMED — testing must confirm short-side trades (Prog §7.9 item 11)
			tryTrigger(m_S, tick);
			sendPending(m_L, tick);
			sendPending(m_S, tick);
		}

		private void tryTrigger(Av01Side a, double tick)
		{
			if (!a.Has || !a.Reclaimed || a.AnchorDone || a.Pending) return;
			if (a.DelayLeft > 0)   // ControlArm = DelayEntryBars: arm the delayed trigger N 15m bars after the HL / LH
			{
				a.DelayLeft--;
				if (a.DelayLeft > 0) return;
				a.DelayLeft = -1;
				armTrigger(a, _Av01Rules.TriggerPrice(a.Side, Bars.High[0], Bars.Low[0], tick), a.DelayPivot, a.DelayPivotTime, tick);
				return;
			}
			if (ControlMode == EControlMode.RandomEntry)
			{
				if (!controlRandomEntry()) return;
				armTrigger(a, _Av01Rules.TriggerPrice(a.Side, Bars.High[0], Bars.Low[0], tick), a.Side > 0 ? Bars.Low[0] : Bars.High[0], Bars.Time[0], tick);
				return;
			}
			_PriceActionEngine pa = PriceActionFor(1, a.Side > 0 ? "hl" : "lh");
			if (pa == null || !pa.IsWarm) return;
			_Pivot pv = a.Side > 0 ? (pa.NewPivotLow ? pa.LastLow(0) : null) : (pa.NewPivotHigh ? pa.LastHigh(0) : null);
			if (pv == null || pv.confirmTime != Bars.Time[0]) return;
			if (pv.confirmTime < a.ReclaimTime) return;   // the first HL / LH confirmed after the reclaim (loss)
			EAv01PivotLabel lbl = pv.label == EPivotLabel.HL ? EAv01PivotLabel.HL : pv.label == EPivotLabel.LH ? EAv01PivotLabel.LH : EAv01PivotLabel.Other;
			if (!_Av01Rules.TriggerPivotMatches(a.Side, pv.isHigh, lbl, pv.price, a.Av.Value)) return;
			if (ControlMode == EControlMode.DelayEntryBars && controlAdjustDelayBars() > 0)
			{
				a.DelayLeft = controlAdjustDelayBars(); a.DelayPivot = pv.price; a.DelayPivotTime = pv.extremeTime;
				return;
			}
			armTrigger(a, _Av01Rules.TriggerPrice(a.Side, Bars.High[0], Bars.Low[0], tick), pv.price, pv.extremeTime, tick);
		}

		private void armTrigger(Av01Side a, double trigger, double pivotPrice, DateTime pivotTime, double tick)
		{
			if (ControlMode == EControlMode.ShiftLevels) { trigger = controlAdjustLevel(trigger); pivotPrice = controlAdjustLevel(pivotPrice); }
			trigger = roundPx(EPriceRole.StopEntry, a.Side > 0, trigger);   // GX spec rev 1.4 §4.14.4 step 1: the stop entry the harder way (after any ShiftLevels control)
			double atr = dailyAtr20();
			if (double.IsNaN(atr))
			{
				skip("filter-warmup", "side(" + a.Side + ") ATR20d not ready: no trigger");
				return;
			}
			double structural = roundPx(EPriceRole.Stop, a.Side > 0, _Av01Rules.StructuralStop(a.Side, pivotPrice, tick));   // GX spec rev 1.4 §4.14.4 step 2: the structural stop away from the entry
			ensureFloor();
			double swingFloor = a.Side > 0 ? SwingFloorAtr20dLong : SwingFloorAtr20dShort;
			double widened = roundPx(EPriceRole.Stop, a.Side > 0, _Av01Rules.Widen(a.Side, trigger, structural, _Av01Rules.MinStopDistance(swingFloor, atr, m_floorTicks * tick)));   // GX spec rev 1.4 §4.14.4 step 3: the widened stop re-rounded
			if (!_Av01Rules.StopOk(a.Side, trigger, structural, tick) || !_Av01Rules.StopOk(a.Side, trigger, widened, tick))   // GX spec rev 1.4 §4.14.4 step 4: StopOk on the rounded structural and the rounded widened stop before proposeSize
			{
				skip("invalid-stop", "side(" + a.Side + ") trigger(" + _Av01Rules.Num(trigger) + ") structuralStop(" + _Av01Rules.Num(structural) + ") stop(" + _Av01Rules.Num(widened) + ") not at least 1 tick beyond the trigger"  + ((!(double.IsNaN(widened) || double.IsInfinity(widened)) && a.Side * (trigger - widened) > 0) ? " risk$/ct(" + _Av01Rules.Num(Math.Abs(trigger - widened) * bpv()) + ")" : (!(double.IsNaN(structural) || double.IsInfinity(structural)) && a.Side * (trigger - structural) > 0) ? " risk$/ct(" + _Av01Rules.Num(Math.Abs(trigger - structural) * bpv()) + ")" : (double.IsNaN(widened) || double.IsInfinity(widened)) && (double.IsNaN(structural) || double.IsInfinity(structural)) ? " risk$/ct(n/a: no stop)" : " risk$/ct(n/a: stop on the wrong side of the entry)"));
				return;
			}
			a.Trigger = trigger; a.PivotPx = pivotPrice; a.PivotTime = pivotTime; a.Structural = structural; a.Widened = widened;
			a.T1 = TargetMode == ETargetMode.SwingHigh ? roundPx(EPriceRole.Target, a.Side > 0, a.AnchorPx) : double.NaN;   // GX spec rev 1.4 §4.14.4 step 5: the target away from the entry
			a.Pending = true; a.Sized = false; a.Qty = 0;
			logSignal("AV01", a.Side, trigger, widened, signalContext(a), true);
		}

		private void sendPending(Av01Side a, double tick)
		{
			if (!a.Pending) return;
			if ((Side == ESide.LongOnly && a.Side < 0) || (Side == ESide.ShortOnly && a.Side > 0))
			{
				skip("side-off", "Side(" + Side + ") side(" + a.Side + ")");
				logSignal("AV01", a.Side, a.Trigger, a.Widened, signalContext(a), false);
				disarmSide(a); a.ResetSetup();
				return;
			}
			if (a.Side > 0 ? m_longDoneDay : m_shortDoneDay) { disarmGxFor(a); return; }
			string fd; EAv01Filter f = filterState(a.Side, out fd);
			if (f != EAv01Filter.Ok)
			{
				skip(f == EAv01Filter.Warmup ? "filter-warmup" : "filter-off", "side(" + a.Side + ") " + fd + " (" + TrendFilter + ")");
				disarmGxFor(a);
				return;   // the trigger stays pending; it is sent when the daily regime agrees again
			}
			TimeSpan et = ToEastern(Bars.Time[0]).TimeOfDay;
			if (!isRthBar(Bars.Time[0]) || !_Av01Rules.InEntryWindow((int)et.TotalMinutes, EntryStartHHMM, EntryEndHHMM))
			{
				if ((int)et.TotalMinutes > _Av01Rules.Minutes(EntryEndHHMM) && isRthBar(Bars.Time[0]))
					skip("after-cutoff", "side(" + a.Side + ") time(" + et.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + ") EntryEndHHMM(" + EntryEndHHMM + ")");
				disarmGxFor(a);
				return;   // the trigger stays pending; it is sent again in the next session's window while its setup is alive
			}
			if (newsWindow())
			{
				skip("news-window", "side(" + a.Side + ") minutesTo(" + _Av01Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + ")");
				disarmGxFor(a);
				return;
			}
			if (EventBlackout)
			{
				skip("event-blackout", "side(" + a.Side + ") tier-1 blackout active");
				disarmGxFor(a);
				return;
			}
			if (entryCutoff()) { disarmGxFor(a); return; }

			// Other side already armed on this bar: one open position at a time, first side in evaluation order (long) keeps the plan.
			if (m_armedEntry && m_armedSide != a.Side && GxArmed) return;

			int q = proposeSize(a.Side, a.Trigger, a.Structural, a.Widened);
			if (q < 1)
			{
				double riskPer = Math.Abs(a.Trigger - a.Widened) * bpv();
				skip("risk-budget", SizeZeroReason + " side(" + a.Side + ") entry(" + _Av01Rules.Num(a.Trigger) + ") stop(" + _Av01Rules.Num(a.Widened)
					+ ") riskPerContract$(" + _Av01Rules.Num(riskPer) + ") riskBudget$(" + _Av01Rules.Num(equityNow() * RiskPct) + ") RiskPct(" + _Av01Rules.Num(RiskPct) + "): no entry for this side today");
				logSignal("AV01", a.Side, a.Trigger, a.Widened, signalContext(a), false);
				if (a.Side > 0) m_longDoneDay = true; else m_shortDoneDay = true;   // spec 05 §6: q < 1 ends the day
				disarmSide(a);
				return;
			}
			if (!a.Sized || q != a.Qty || !GxArmed || m_armedSide != a.Side)
			{
				a.Qty = q; a.Sized = true;
				configureGx(a.Side, a.Trigger, a.T1, q, out m_plannedT1Skipped);
				ExitMarket mkt = new ExitMarket();
				mkt.Tick = tick;
				mkt.Bpv = bpv();
				mkt.FloorTicks = m_floorTicks;
				mkt.EntryStop = a.Widened; mkt.SignalLow = Bars.Low[0]; mkt.SignalHigh = Bars.High[0];
				mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = TriggerMinutes;
				exitPlan(a.Side > 0, a.Trigger, a.Widened, q, mkt, a.Side > 0 ? "AV01LE" : "AV01SE");
				m_armedEntry = true; m_armedSide = a.Side;
				double dAtr = dailyAtr20();
				m_entryStopPctDailyAtr = (dAtr > 0 && !double.IsNaN(dAtr)) ? Math.Abs(a.Trigger - a.Widened) / dAtr : double.NaN;
				m_entryRewardR = _Av01Rules.RewardToRisk(a.Side, a.Trigger, a.Widened, a.T1);
			}
			if (a.Side > 0) { if (hostGate(true)) m_leStp.Send(a.Trigger, q); }
			else { if (hostGate(false)) m_seStp.Send(a.Trigger, q); }
		}

		/// <summary>Drop the GX plan of this side while flat (the entry stop is not re-sent this bar, so MC cancels it).</summary>
		private void disarmGxFor(Av01Side a)
		{
			if (GxArmed && StrategyInfo.MarketPosition == 0 && m_armedSide == a.Side) { exitDisarm(); m_armedEntry = false; }
		}

		private void disarmSide(Av01Side a)
		{
			if (StrategyInfo.MarketPosition == 0) disarmGxFor(a);
			a.Disarm();
		}

		private void disarmAll()
		{
			disarmSide(m_L); disarmSide(m_S);
		}

		private void configureGx(int side, double entry, double t1, int q, out bool plannedT1Skipped)
		{
			plannedT1Skipped = false;
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.BreakEvenOffsetTicks = 0;
			GxConfig.AddStopMode = AddStopMode;
			if (TargetMode == ETargetMode.SwingHigh)
			{
				if (_Av01Rules.IsT1Passed(side, entry, t1))
				{
					// Prog §7.2a: T1 (the anchor swing extreme) already passed at the planned entry -> no T1, trail the whole position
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
			else // TargetMode == Trail: no fixed target; the EX-04 trail activates at +1 R (GX close-based AtTrigger)
			{
				GxConfig.TargetMode = PowerLanguage.Function.ETargetMode.None;
				GxConfig.T1Value = 0;
				GxConfig.FinalTargetValue = 0;
				GxConfig.TrailMode = ETrailMode.BarExtreme;
				GxConfig.TrailStart = ETrailStart.AtTrigger;
				GxConfig.TrailStartUnit = ETriggerUnit.RMultiple;
				GxConfig.TrailStartValue = 1.0;
			}
			// Swing hold (spec 05 §5): overnight and weekend holds; GX MaxHoldDays counts trading sessions and exits at the 15:45 ET cutoff of the last.
			GxConfig.SessionExit = ESessionExit.HoldOvernight;
			GxConfig.FlatByHHMM = flatByExchangeHhmm(RthCloseEtHHMM);
			GxConfig.MaxHoldDays = MaxHoldSessions; GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;
			GxConfig.NewsExitMinutes = NewsExitMinutes > 0 ? NewsExitMinutes : 0;
			GxConfig.ExitControl = EExitControl.None;
		}

		/// <summary>Ettienne 2026-12-20 (all signals): resolve cost floor once per run via optionalCostFloor(1). No cost row = one startup Warning, floor 0 (stop unchanged); cost row = floor enforced; unknown floor on a row or invalid config = Error + throw.</summary>
		private void ensureFloor()
		{
			if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }
		}

		private double bpv()
		{
			try { return Bars.Info.BigPointValue; } catch (Exception) { return 1.0; }
		}

		/// <summary>K-FL-anchor control (spec 05 §10): the AVWAP anchored at a deterministic 60m bar 20..60 bars before the real confirmation.</summary>
		private double fakeAnchorAvwap(Av01Side a)
		{
			int c = -1;
			for (int i = m_h60.Count - 1; i >= 0; i--) { if (m_h60[i].t <= a.UsableFrom) { c = i; break; } }
			int s = c - _Av01Rules.FakeAnchorOffset(a.Key);
			if (c < 0 || s < 0) return double.NaN;
			var f = new Av01Avwap();
			for (int k = s; k < m_h60.Count; k++) f.Add(m_h60[k].h, m_h60[k].l, m_h60[k].c, m_h60[k].v);
			return f.Value;
		}

		private Dictionary<string, string> signalContext(Av01Side a)
		{
			var ctx = new Dictionary<string, string>();
			string fd; EAv01Filter f = filterState(a.Side, out fd);
			ctx["anchor"] = a.AnchorTime.ToString("yyyyMMddHHmm", CultureInfo.InvariantCulture);
			ctx["anchorPx"] = _Av01Rules.Num(a.AnchorPx);
			ctx["avwap"] = _Av01Rules.Num(a.Av.Value);
			ctx["fakeAnchorAvwap"] = _Av01Rules.Num(fakeAnchorAvwap(a));
			ctx["smaCtrl"] = _Av01Rules.Num(a.Av.Sma);
			ctx["delta60"] = _Av01Rules.Num(_Av01Rules.Delta60(orderTick(), m_atr60.Value));
			ctx["spell"] = a.Count.ToString(CultureInfo.InvariantCulture);
			ctx["filter"] = fd + " " + f;
			ctx["pivot"] = _Av01Rules.Num(a.PivotPx);
			ctx["trigger"] = _Av01Rules.Num(a.Trigger);
			ctx["stop"] = _Av01Rules.Num(a.Widened);
			ctx["t1"] = _Av01Rules.Num(a.T1);
			ctx["b"] = _Av01Rules.Num(_Av01Rules.RewardToRisk(a.Side, a.Trigger, a.Widened, a.T1));
			ctx["targetMode"] = TargetMode.ToString();
			ctx["signalTf"] = SignalTf.ToString();
			return ctx;
		}

		private double minutesToNews()
		{
			if (NewsExitMinutes <= 0) return double.NaN;
			try { var e = EventCalendar; return e != null ? e.MinutesTo(EEventTier.T1) : double.NaN; }
			catch (Exception) { return double.NaN; }
		}

		private bool newsWindow()
		{
			return _Av01Rules.InNewsExitWindow(minutesToNews(), NewsExitMinutes, TriggerMinutes);
		}

		private double equityNow()
		{
			try { return equityBase(); } catch (Exception) { return double.NaN; }
		}

		/// <summary>Skipped entry / add: one Info line per reason per Globex day (rate-limited), naming the condition.</summary>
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

		// ---- Trade management: EX-04 impulse-AVWAP trail, invalidation, roll flatten, max hold (§5, §5a) ----

		private void onFill(int pos, double tick)
		{
			m_inTrade = true; m_armedEntry = false;
			m_side = pos > 0 ? +1 : -1;
			Av01Side a = m_side > 0 ? m_L : m_S;
			m_tradeAnchor = a; m_tradeAnchorKey = a.Key;
			m_tradeT1 = a.T1;
			m_tradePivotTime = a.PivotTime;
			// Original anchor AVWAP (invalidation) from the anchor extreme bar; the new impulse AVWAP from the entry HL / LH bar (EX-04).
			m_tradeAv.Reset(); m_tradeAvLast = DateTime.MinValue;
			for (int i = 0; i < m_h60.Count; i++) { if (m_h60[i].t < a.AnchorTime) continue; m_tradeAv.Add(m_h60[i].h, m_h60[i].l, m_h60[i].c, m_h60[i].v); m_tradeAvLast = m_h60[i].t; }
			m_impAv.Reset(); m_impLast = DateTime.MinValue;
			DateTime from = m_tradePivotTime != DateTime.MinValue ? m_tradePivotTime : Bars.Time[0];
			for (int i = 0; i < m_m15.Count; i++) { if (m_m15[i].t < from) continue; m_impAv.Add(m_m15[i].h, m_m15[i].l, m_m15[i].c, m_m15[i].v); m_impLast = m_m15[i].t; }
			a.Disarm();
			a.ResetSetup();   // one trade per reclaim (loss): a new trade needs a fresh spell and a new reclaim (loss) close
			Av01Side other = m_side > 0 ? m_S : m_L;
			if (other.Pending) other.Disarm();
			m_fill = StrategyInfo.AvgEntryPrice;
			m_mfe = 0; m_mae = 0;
			m_netAtEntry = NetProfit;
			m_tradeQty = Math.Abs(pos);
			m_lastPosAbs = Math.Abs(pos);
			m_holdDays = 0; m_holdDay = GlobexDate(Bars.Time[0]);
			m_t1Logged = false; m_t1Filled = false; m_t1Skipped = m_plannedT1Skipped;
			m_lastStopLogged = double.NaN;
			m_hostExit = "";
			m_addCount = 0; m_addPending = false;
			GxInvalidate = false; GxTrailLow = double.NaN; GxTrailHigh = double.NaN;
			// Prog §7.2a T1-SKIPPED. Planned skip (T1 already passed at the planned entry): GX has no T1, so this host writes the Info line.
			// A fill that gaps to or through a planned T1 is handled by _GenericExit ExitSession.Open (SkipT1): GX itself marks T1Skipped,
			// turns the trail on, sends no T1 and writes its own "AV01 Info: T1-SKIPPED" line, so the host does not repeat it.
			if (m_plannedT1Skipped && traceOn(ETraceLevel.Info))
			{
				double past = tick > 0 && !double.IsNaN(m_tradeT1) ? Math.Abs(m_fill - m_tradeT1) / tick : 0;
				trace(ETraceLevel.Info, "AV01 Info: T1-SKIPPED side(" + (m_side > 0 ? "+1" : "-1")
					+ ") fill(" + _Av01Rules.Num(m_fill) + ") t1(" + _Av01Rules.Num(m_tradeT1)
					+ ") past(" + past.ToString("0", CultureInfo.InvariantCulture) + ") qty(" + m_tradeQty
					+ ") action(trail-all) planned(entry " + (m_side > 0 ? ">=" : "<=") + " anchor swing extreme)");
			}
		}

		private void manage(bool h60, int pos, double tick)
		{
			double fav = m_side > 0 ? Bars.High[0] - m_fill : m_fill - Bars.Low[0];
			double adv = m_side > 0 ? m_fill - Bars.Low[0] : Bars.High[0] - m_fill;
			if (fav > m_mfe) m_mfe = fav;
			if (adv > m_mae) m_mae = adv;

			int absPos = Math.Abs(pos);
			if (absPos > m_lastPosAbs && m_addPending) onAddFill(absPos - m_lastPosAbs, tick);
			m_lastPosAbs = absPos;

			updateTradeAvs();
			holdLine();

			// Roll flatten (spec 05 §5 Roll): the 15:45 ET bar of the session RollFlattenSessions before the Table roll date (GX has no host roll flag).
			int etMin = (int)ToEastern(Bars.Time[0]).TimeOfDay.TotalMinutes;
			if (!GxInvalidate && RollDetection != ERollDetection.Off && _Av01Rules.RollFlattenDue(m_sessionsToRoll, RollFlattenSessions, etMin, RthCloseEtHHMM))
			{
				GxInvalidate = true; m_hostExit = "ROLL";
				if (journalOn()) trace(ETraceLevel.Journal, ID + " ROLL-EXIT side(" + m_side + ") sessionsToRoll(" + m_sessionsToRoll + ") RollFlattenSessions(" + RollFlattenSessions + ")");
			}

			int off = m_side > 0 ? TrailOffsetTicksLong : TrailOffsetTicksShort;
			if (!h60)
			{   // the EX-04 trail moves only on closed 60m bars (spec 05 §5): no GX trail move on the 15m bars in between
				if (m_side > 0) GxTrailLow = double.NegativeInfinity; else GxTrailHigh = double.PositiveInfinity;
				return;
			}
			double imp = m_impAv.Value;
			if (!double.IsNaN(imp))
			{
				double hostLvl = _Av01Rules.GxTrailHostLevel(m_side, imp, off, tick);
				if (m_side > 0) { GxTrailLow = hostLvl; GxTrailHigh = double.PositiveInfinity; }
				else { GxTrailHigh = hostLvl; GxTrailLow = double.NegativeInfinity; }
			}
			else
			{
				if (m_side > 0) GxTrailLow = double.NegativeInfinity; else GxTrailHigh = double.PositiveInfinity;
			}
			if (GxInvalidate) return;
			HBar b = m_h60[m_h60.Count - 1];
			ExitPosition p = GxPosition;
			bool trailOn = p != null && p.TrailOn;
			if (trailOn)
			{
				if (_Av01Rules.TrailCloseExit(m_side, b.c, imp, off, tick))
				{
					GxInvalidate = true; m_hostExit = "TRAIL-CLOSE";
					if (journalOn()) trace(ETraceLevel.Journal, ID + " TRAIL-CLOSE side(" + m_side + ") close60(" + _Av01Rules.Num(b.c) + ") impulseAvwap(" + _Av01Rules.Num(imp) + ") offsetTicks(" + off + ")");
				}
			}
			else
			{
				double d = delta60(tick);
				if (_Av01Rules.InvalidationClose(m_side, b.c, m_tradeAv.Value, d))
				{
					GxInvalidate = true; m_hostExit = "INVALIDATION";
					if (journalOn()) trace(ETraceLevel.Journal, ID + " INVALIDATION side(" + m_side + ") close60(" + _Av01Rules.Num(b.c) + ") anchorAvwap(" + _Av01Rules.Num(m_tradeAv.Value) + ") delta60(" + _Av01Rules.Num(d) + ")");
				}
			}
		}

		/// <summary>Fold the new 60m bars into the trade's original anchor AVWAP and the new 15m bars into its impulse AVWAP.</summary>
		private void updateTradeAvs()
		{
			for (int i = 0; i < m_h60.Count; i++)
			{
				if (m_h60[i].t <= m_tradeAvLast) continue;
				m_tradeAv.Add(m_h60[i].h, m_h60[i].l, m_h60[i].c, m_h60[i].v); m_tradeAvLast = m_h60[i].t;
			}
			for (int i = 0; i < m_m15.Count; i++)
			{
				if (m_m15[i].t <= m_impLast) continue;
				m_impAv.Add(m_m15[i].h, m_m15[i].l, m_m15[i].c, m_m15[i].v); m_impLast = m_m15[i].t;
			}
		}

		/// <summary>AV-01 HOLD day(n): once per Globex session while the swing position is open, with MFE / MAE so far (spec 05 §9).</summary>
		private void holdLine()
		{
			DateTime d = GlobexDate(Bars.Time[0]);
			if (d == m_holdDay) return;
			m_holdDay = d; m_holdDays++;
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " HOLD day(" + m_holdDays + ") side(" + m_side + ") date(" + d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
					+ ") mfeR(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") maeR(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") maxHold(" + MaxHoldSessions + ")");
		}

		private void onAddFill(int addedQty, double tick)
		{
			m_addPending = false;
			m_addCount++;
			m_fill = StrategyInfo.AvgEntryPrice;
			ExitPosition p = GxPosition;
			if (p != null)
			{
				double bpv = this.bpv();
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
					m_oneR = segR;   // R re-based on each add fill (Prog §7.7)
					p.SegmentOneR = segR * bpv * p.SegmentQty;
					if (p.SegmentOneR > p.PeakRiskDollars) p.PeakRiskDollars = p.SegmentOneR;
				}
			}
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " ADD n(" + m_addCount + ") side(" + m_side + ") qty(" + addedQty
					+ ") px(" + _Av01Rules.Num(m_addTrigger) + ") stop(" + _Av01Rules.Num(p != null ? p.Stop : m_addStop) + ")");
		}

		private void manageAdds(int pos, double tick)
		{
			ExitPosition p = GxPosition;
			if (p == null || m_tradeAnchor == null || GxInvalidate) { m_addPending = false; return; }
			if (m_addCount >= MaxAdds) { m_addPending = false; return; }
			if (EventBlackout || newsWindow() || m_rollDay || _Av01Rules.RollLead(m_sessionsToRoll, RollFlattenSessions)) { m_addPending = false; return; }
			TimeSpan et = ToEastern(Bars.Time[0]).TimeOfDay;
			if (!isRthBar(Bars.Time[0]) || !_Av01Rules.InEntryWindow((int)et.TotalMinutes, EntryStartHHMM, EntryEndHHMM)) { m_addPending = false; return; }

			_PriceActionEngine pa = PriceActionFor(1, m_side > 0 ? "hl" : "lh");
			if (pa != null && pa.IsWarm)
			{
				_Pivot pv = m_side > 0 ? (pa.NewPivotLow ? pa.LastLow(0) : null) : (pa.NewPivotHigh ? pa.LastHigh(0) : null);
				if (pv != null && pv.confirmTime == Bars.Time[0] && Bars.Time[0] != m_addLastPivotTime)
				{
					EAv01PivotLabel lbl = pv.label == EPivotLabel.HL ? EAv01PivotLabel.HL : pv.label == EPivotLabel.LH ? EAv01PivotLabel.LH : EAv01PivotLabel.Other;
					if (_Av01Rules.AddPivotOk(m_side, pv.isHigh, lbl, pv.price, m_impAv.Value))
					{
						m_addLastPivotTime = Bars.Time[0];
						double addMinR = m_side > 0 ? AddMinRLong : AddMinRShort;
						double trig = roundPx(EPriceRole.StopEntry, m_side > 0, _Av01Rules.TriggerPrice(m_side, Bars.High[0], Bars.Low[0], tick));   // GX spec rev 1.4 §4.14.4 step 1 (adds too): the add stop entry the harder way and its stop candidate away from it, before the add risk check
						if (!_Av01Rules.AddProfitGateOk(m_side, Bars.Close[0], StrategyInfo.AvgEntryPrice, addMinR, m_oneR))
						{
							skip("add-profit", "side(" + m_side + ") add(" + (m_addCount + 1) + ") close(" + _Av01Rules.Num(Bars.Close[0]) + ") avgEntry(" + _Av01Rules.Num(StrategyInfo.AvgEntryPrice) + ") AddMinR(" + _Av01Rules.Num(addMinR) + ") R(" + _Av01Rules.Num(m_oneR) + ")");
							return;
						}
						EAv01AddStopMode asm = AddStopMode == EAddStopMode.KeepCurrent ? EAv01AddStopMode.KeepCurrent : EAv01AddStopMode.RaiseToAddLow;
						double candStop = roundPx(EPriceRole.Stop, m_side > 0, _Av01Rules.AddStopCandidate(m_side, asm, p.Stop, pv.price, tick));
						if (SizingMode == ESizingMode.ThreeCap && !_Av01Rules.AddOpenRiskOk(m_side, Math.Abs(pos), StrategyInfo.AvgEntryPrice, AddContracts, trig, candStop, bpv(), equityNow(), RiskPct))
						{
							skip("add-risk", "side(" + m_side + ") add(" + (m_addCount + 1) + ") risk$ exceeds RiskPct(" + _Av01Rules.Num(RiskPct) + ") x equity(" + _Av01Rules.Num(equityNow()) + ")");
							return;
						}
						m_addTrigger = trig; m_addPivot = pv.price; m_addStop = candStop; m_addPending = true;
						portfolioArmAdd(m_side, trig, candStop, AddContracts, m_addCount + 1, candStop);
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
				// SHORT SIDE UNCONFIRMED — testing must confirm short-side trades (Prog §7.9 item 11)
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
				trace(ETraceLevel.Journal, ID + " T1 side(" + m_side + ") qty(" + p.T1Qty + ") px(" + _Av01Rules.Num(p.T1Level) + ")");
			}
			if (p.TrailOn && !double.IsNaN(m_lastStopLogged) && p.Stop != m_lastStopLogged)
				trace(ETraceLevel.Journal, ID + " TRAIL side(" + m_side + ") stop(" + _Av01Rules.Num(p.Stop) + ") impulseAvwap(" + _Av01Rules.Num(m_impAv.Value) + ")");
			m_lastStopLogged = p.Stop;
		}

		private void onFlat()
		{
			string reason = GxLastCloseReason ?? "";
			string r = reason == "INVALIDATE" ? (m_hostExit.Length > 0 ? m_hostExit : "INVALIDATION") : reason == "TIME" ? "MAXHOLD" : reason;
			if (string.IsNullOrEmpty(r)) r = Environment.ApplicationCode == EApplicationCode.Portfolio ? "FLAT-BY-MM" : "UNKNOWN";
			double pnl = NetProfit - m_netAtEntry;
			double rDollars = m_oneR * bpv() * Math.Max(1, m_tradeQty);
			double px = lastExitPrice();
			if (r == "FLAT-BY-MM" && m_tradeAnchor != null && m_tradeAnchor.Has && m_tradeAnchor.Key == m_tradeAnchorKey)
				m_tradeAnchor.AnchorDone = true;   // spec 05 §5 MM interaction: no re-entry on that anchor
			if (r == "NEWS" && journalOn())
				trace(ETraceLevel.Journal, ID + " NEWS-EXIT t(" + Bars.Time[0].ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ") lead(" + NewsExitMinutes + ") pos(" + m_side + ") px(" + _Av01Rules.Num(px) + ")");
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Av01Rules.Num(px)
					+ ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") b(" + _Av01Rules.Num(m_entryRewardR)
					+ ") stopPctDailyAtr(" + _Av01Rules.Num(m_entryStopPctDailyAtr)
					+ ") sessions(" + m_holdDays + ") t1Filled(" + (m_t1Filled ? 1 : 0) + ") t1Skipped(" + (m_t1Skipped ? 1 : 0)
					+ ") adds(" + m_addCount + ")");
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
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") anchorK(" + _Av01Rules.Num(AnchorKLong) + "/" + _Av01Rules.Num(AnchorKShort)
				+ ") signalTf(" + SignalTf + ") targetMode(" + TargetMode + ") spell(" + BarsBelowMinLong + "/" + BarsAboveMinShort + ") trendFilter(" + TrendFilter
				+ ") swingFloorAtr20d(" + _Av01Rules.Num(SwingFloorAtr20dLong) + "/" + _Av01Rules.Num(SwingFloorAtr20dShort)
				+ ") maxHold(" + MaxHoldSessions + " sessions) rollFlatten(" + RollFlattenSessions + ") trailOffset(" + TrailOffsetTicksLong + "/" + TrailOffsetTicksShort + ") singleLot(" + SingleLotMode
				+ ") window(" + EntryStartHHMM + "-" + EntryEndHHMM + ") delta60(max 2 ticks, 0.10 x ATR14 60m) anchorMaxAge(" + AnchorMaxAgeSessions
				+ ") addMode(" + AddMode + " max " + MaxAdds + " qty " + AddContracts + " minR " + _Av01Rules.Num(AddMinRLong) + "/" + _Av01Rules.Num(AddMinRShort) + " stop " + AddStopMode
				+ ") policy(" + AcceptancePolicy + ") maxTradePct(" + _Av01Rules.Num(MaxSingleTradeNetProfitPct) + ") outlierPct(" + _Av01Rules.Num(OutlierRemovalPct)
				+ ") costFloor(on) floorTicks(" + m_floorTicks + ") roll(" + RollDetection
				+ ") evtCoverage(" + (EventConfig.allowPartialCoverage ? "partial" : "strict")
				+ ") newsExitMin(" + (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off")
				+ ") anchorAvwap(strategy 60m ring from the zigzag extreme bar) impulseAvwap(15m from the entry HL/LH bar) hlFractal(" + FractalStrength15m
				+ ") holdoutCut(2025-01-01) data(Data1 15m, Data2 60m)"
				+ " sizing(sizer " + SizingMode + " risk " + _Av01Rules.Num(RiskPct) + " of equity, allocation and ADV caps: see SIZE Info config)"
				+ " control(" + ControlArm + ")");
		}

		/// <summary>Swing hold (spec 05 §5 Holiday): no new entry on or after an early-close (or regular) date-aware flat-by cutoff; open positions are held over it.</summary>
		private bool entryCutoff()
		{
			if (!gxPastFlatCutoff(-1)) return false;   // #146 date-aware cutoff: the regular session end minus 5, early-close aware
			DateTime day = GlobexDate(Bars.Time[0]);
			if (day != m_cutoffLogDay) { m_cutoffLogDay = day; if (journalOn()) trace(ETraceLevel.Journal, "entry blocked: " + gxEntryCutoffNote(-1, 0)); }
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
