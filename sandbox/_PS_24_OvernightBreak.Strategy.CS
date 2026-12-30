// ## 1. Identity
// Catalogue ID: PS-24
// ID mapping: PS-24 -> _PS_24_OvernightBreak.Strategy.CS (class _PS_24_OvernightBreak).
// Name: PS-24 overnight high or low break-and-go at RTH
// Header version: 2
// Rules version: specs/strategies/09-ps-24-overnight-break-and-go.md Rev 1.3 (locked 2026-12-27). Full-spec rebuild in place of the 2026-11-15 engines-manual example 11 port.
// Study class: _PS_24_OvernightBreak
// File: sandbox/_PS_24_OvernightBreak.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/09-ps-24-overnight-break-and-go.md Rev 1.3 (catalogue PS-24 section 3.1, sections 2.1-2.3; Keller B3 4.2; SMB Market Memory Model setup 3 for the cited WickRetest variant).
// Taken from the source: the ON-extreme level (PriorRthExtreme as the comparison arm), the 09:45-11:30 ET window on the 5-minute close time, two consecutive 5-minute closes beyond level +/- delta, delta = max(2 ticks, 0.10 x ATR5), the 0.5 x ATR5 distance filter, the V-score filter, the market entry and the HigherLow / WickRetest stop variants, the 0.5 x ATR5 stop, the 1.5 R target, flat by 15:55 ET, one attempt per session.
// Research assumption: none beyond the locked spec. The engines-manual example 11 port (delta 1 tick, target 1.0 R, local exit orders) is replaced by this rebuild; the file and class name are kept (spec 09 section 14 item 6).
//
// ## 3. Hypothesis
// Mechanism: overnight extremes are thin-liquidity prices with resting stops; once RTH participation takes price through them, stops and breakout orders add fuel (catalogue PS-24; Keller B3 4.2, a hypothesis).
// Link: specs/strategies/09-ps-24-overnight-break-and-go.md section 1. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: two consecutive closed 5-minute closes beyond the overnight high (short: low) +/- delta, the 5-minute close time in [09:45, 11:30) ET, the level at least 0.5 x ATR5 outside the RTH open, the V-score not opposed.
// Management: none by the host. GX holds the stop, the single target and the flat-by exit; no break-even, no trail, no adds.
// Exit: GX stop PS24LS / PS24SS, target PS24LT / PS24ST at TargetR x R, flat by 15:55 ET (PS24LX / PS24SX); a news exit when NewsExitMinutes > 0.
// The host sends no exit order of its own; exitPlan is called in the same CalcBar as every entry Send.
//
// ## 5. Timing
// Signal evaluated: closed bars only. CalcBar returns unless Bars.Status is EBarState.Close; the signal logic runs once per new closed 5-minute Data2 bar (HtfClosedBar(2, ...)).
// Order sent: CloseBeyond: market next bar PS24LE / PS24SE on the Data1 bar that sees the second qualifying 5-minute close. HigherLow / WickRetest: stop PS24LESTP / PS24SESTP, re-sent on every closed Data1 bar while pending.
// Can fill: the next Data1 bar for the market order; a later bar for a resting stop. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds (AddPolicy Refuse).
// Re-entry: one attempt per session, both sides together. The attempt is used at the market Send, at the first variant stop Send (with its exitPlan), or at a size-0 skip at that point.
// Same session after a stop: no. A cancelled or expired variant stop does not give the attempt back; a back-inside close after an acceptance but before the variant stop is armed cancels that acceptance and allows a new one.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; @NQ as the correlated replication. Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Data1: @ES 1-minute, dxFeed continuous unadjusted, 24h Globex template (ETH bars needed for the overnight extreme). Tests use data through 2024-12-31 only.
// Data2: @ES 5-minute, same symbol and template (the signal bars and ATR5).
// Further series: a 1-day series named by AdvDataStream for ThreeCap.
// Warmup: ATR5 needs 16 closed 5-minute bars; the level needs a completed overnight session (Session.ethHigh / ethLow) and the RTH open; HigherLow needs PRICEACTION warm.
//
// ## 9. Entry and filters
// All of these must be true: the level and Session.rthOpen are positive, ATR5 is known, the acceptance (ClosesNeeded closes beyond level +/- delta) inside [09:45, 11:30) ET, the distance filter, V-score known and not opposed (long vs >= 0, short vs <= 0), the Side input allows the side, the attempt is unused, not a roll-window day (IsRollWindow(day) || rollOn(1)), no EventBlackout, not inside the NewsExitMinutes window, the entry cutoff is open, and a sizer q of at least 1.
// Skip when: level-too-close, vscore, vscore-unknown, roll-window, news, event-blackout, cutoff, side-off, size-0, attempt-used, expired, back-inside, warmup, plan-rejected (rate-limited Info lines through logSkip).
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it (catalogue 2.1, early closes included). The 11:30 ET window end comes first on a normal day.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, entry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview §7.8.1), or FixedContracts in the mechanics mode. Every entry order sends q; GX plans q lots.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a rate-limited size-0 line, never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: PS24LE / PS24SE (market next bar, CloseBeyond); PS24LESTP / PS24SESTP (stop, HigherLow and WickRetest). All Contracts.UserSpecified with q in Send.
// Exit orders: GX only (prefix PS24): PS24LS / PS24SS stop, PS24LT / PS24ST target, PS24LX / PS24SX market exits.
// Fill assumption: next bar for a market order; a stop rests until filled, cancelled or expired. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: exitBar on every closed Data1 bar (GxMinutesToNews = minutesToNews() first). No break-even, no trail, no partial, no adds.
//
// ## 13. Exits
// Hard stop: level -/+ StopAtr x ATR5 (WickRetest: the wick extreme -/+ 1 tick), widened to the cost floor; GX EntryProvided.
// Target: GX SingleTarget, FinalTargetUnit RMultiple, FinalTargetValue = TargetRLong / TargetRShort (R from the planned entry to the widened stop).
// Time exit: flat by 15:55 ET (GxConfig.SessionExit = FlatBy, FlatByHHMM = flatByExchangeHhmm(-1), early close RTH close - 5 min). No overnight hold.
// Invalidation: none after the fill. Before the fill: a back-inside 5-minute close, expiry, 11:30 ET or a gate cancels the pending stop (exitDisarm).
//
// ## 14. Regimes
// Suitable: RTH mornings where RTH participation runs through a real overnight extreme with value migrating the same way.
// Unsuitable: a flat or opposed V-score, an extreme close to the open, roll-window days, tier-1 news windows.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "PS").
// Engines enabled: F-SESS (Session.ethHigh / ethLow / priorRthHigh / priorRthLow / rthOpen), F-PROF V-score (ValueMigrationScore(1), DevelopingSource Own RTH), M-MTF (HtfStreams = Data2), M-EVENT (T1 -2/+10), PRICEACTION (Data1, HigherLow only), embedded GX.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, contract years 2000-2035, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10 (no flatten), PriceActionConfig.enabled = (EntryMode == HigherLow) set in StartCalc. They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; 5-minute bars are read through HtfClosedBar only.
// Repaint: Not applicable (closed bars only).
// Survivorship: Not applicable
// Rolls: no entry on a roll-window day (IsRollWindow(day) || rollOn(1)); continuous unadjusted data.
// Data quality: ETH bars are required for the overnight extreme (E5). Not yet verified on a chart.
// Other: ATR5 is the simple mean of the last 14 closed 5-minute true ranges, not Wilder ATR(14) (spec 09 section 14 item 3).
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core is fixed; the registered sweep is EntryMode {CloseBeyond, HigherLow} x TargetR {0.75, 1.5} (4 cells). The sweep stays in the catalogue.
//
// Input: Side
// Purpose: direction filter (spec 09 section 4 step 11).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly skips short acceptances and ShortOnly skips long ones, each with a rate-limited side-off Info line; the attempt is not used.
// Interactions: the one attempt per session is shared by both sides.
// Fixed or research-tuned: fixed
//
// Input: Level
// Purpose: the broken level (spec 09 section 4 step 1; section 14 kill test).
// Default: OvernightExtreme
// Units: enum EPs24Level { OvernightExtreme, PriorRthExtreme }
// Range: OvernightExtreme, PriorRthExtreme
// Effect: OvernightExtreme uses Session.ethHigh / ethLow (Globex open to the RTH open); PriorRthExtreme uses Session.priorRthHigh / priorRthLow (the catalogue's comparison arm and the cited PDH / PDL variant).
// Interactions: independent of EntryMode; the distance filter, delta, stop and the back-inside cancel all use the chosen level.
// Fixed or research-tuned: fixed (cited variant / kill comparison, not a primary sweep axis)
//
// Input: EntryMode
// Purpose: the entry trigger (spec 09 section 4 steps 8-10).
// Default: CloseBeyond
// Units: enum EPs24Entry { CloseBeyond, HigherLow, WickRetest }
// Range: CloseBeyond, HigherLow, WickRetest
// Effect: CloseBeyond: market next bar PS24LE / PS24SE after the acceptance. HigherLow: buy-stop PS24LESTP 1 tick above the bar that confirms the first 1-minute HL pivot above the level (short: LH, sell-stop PS24SESTP). WickRetest: stop entry at the 5-minute wick candle's high + 1 tick (short: low - 1 tick), stop at the wick extreme -/+ 1 tick.
// Interactions: PRICEACTION (Data1 pivots) is enabled only for HigherLow; EntryValidBars and the Wick inputs apply only to the stop variants.
// Fixed or research-tuned: research-tuned (sweep axis {CloseBeyond, HigherLow})
//
// Input: ClosesNeededLong
// Purpose: consecutive closed 5-minute closes beyond the level +/- delta that make the long acceptance (spec 09 section 4 step 3).
// Default: 2
// Units: closes (5-minute Data2 bars)
// Range: 1 or more (0 or less is invalid: an Error line, no trades this run)
// Effect: a long acceptance needs this many consecutive qualifying closes; a close that is not beyond resets the count.
// Interactions: Delta inputs; the 09:45-11:30 ET window (closes outside it reset the count).
// Fixed or research-tuned: fixed
//
// Input: ClosesNeededShort
// Purpose: consecutive closed 5-minute closes beyond the level +/- delta that make the short acceptance (spec 09 section 4 step 3).
// Default: 2
// Units: closes (5-minute Data2 bars)
// Range: 1 or more (0 or less is invalid: an Error line, no trades this run)
// Effect: a short acceptance needs this many consecutive qualifying closes; a close that is not beyond resets the count.
// Interactions: Delta inputs; the 09:45-11:30 ET window (closes outside it reset the count).
// Fixed or research-tuned: fixed
//
// Input: DeltaMinTicksLong
// Purpose: the tick floor of delta for the long side (spec 09 section 4 step 4; catalogue 2.1).
// Default: 2
// Units: ticks
// Range: 0 or more (negative is invalid: an Error line, no trades this run)
// Effect: delta = max(DeltaMinTicks x tick, DeltaAtr x ATR5); a long close must be beyond the level by more than delta.
// Interactions: DeltaAtr; ATR5 (simple mean of the last 14 closed 5-minute true ranges).
// Fixed or research-tuned: fixed (catalogue 2.1)
//
// Input: DeltaMinTicksShort
// Purpose: the tick floor of delta for the short side (spec 09 section 4 step 4; catalogue 2.1).
// Default: 2
// Units: ticks
// Range: 0 or more (negative is invalid: an Error line, no trades this run)
// Effect: delta = max(DeltaMinTicks x tick, DeltaAtr x ATR5); a short close must be beyond the level by more than delta.
// Interactions: DeltaAtr; ATR5 (simple mean of the last 14 closed 5-minute true ranges).
// Fixed or research-tuned: fixed (catalogue 2.1)
//
// Input: DeltaAtrLong
// Purpose: the ATR term of delta for the long side (spec 09 section 4 step 4; catalogue 2.1).
// Default: 0.10
// Units: multiple of ATR5
// Range: 0 or more (negative is invalid: an Error line, no trades this run)
// Effect: delta = max(DeltaMinTicks x tick, DeltaAtr x ATR5).
// Interactions: DeltaMinTicks; ATR5.
// Fixed or research-tuned: fixed (catalogue 2.1)
//
// Input: DeltaAtrShort
// Purpose: the ATR term of delta for the short side (spec 09 section 4 step 4; catalogue 2.1).
// Default: 0.10
// Units: multiple of ATR5
// Range: 0 or more (negative is invalid: an Error line, no trades this run)
// Effect: delta = max(DeltaMinTicks x tick, DeltaAtr x ATR5).
// Interactions: DeltaMinTicks; ATR5.
// Fixed or research-tuned: fixed (catalogue 2.1)
//
// Input: MinOutsideAtrLong
// Purpose: the minimum distance of the long level from the RTH open (spec 09 section 4 step 5).
// Default: 0.5
// Units: multiple of ATR5
// Range: 0 or more (negative is invalid: an Error line, no trades this run)
// Effect: a long acceptance whose level is closer than MinOutsideAtr x ATR5 to Session.rthOpen (on the breakout side) is skipped with level-too-close and the run is reset.
// Interactions: Level (applies to both levels).
// Fixed or research-tuned: fixed
//
// Input: MinOutsideAtrShort
// Purpose: the minimum distance of the short level from the RTH open (spec 09 section 4 step 5).
// Default: 0.5
// Units: multiple of ATR5
// Range: 0 or more (negative is invalid: an Error line, no trades this run)
// Effect: a short acceptance whose level is closer than MinOutsideAtr x ATR5 to Session.rthOpen (on the breakout side) is skipped with level-too-close and the run is reset.
// Interactions: Level (applies to both levels).
// Fixed or research-tuned: fixed
//
// Input: StopAtrLong
// Purpose: the long stop distance back inside the level (spec 09 section 5).
// Default: 0.5
// Units: multiple of ATR5
// Range: greater than 0 (0 or less is invalid: an Error line, no trades this run)
// Effect: long stop = level -/+ StopAtr x ATR5 for CloseBeyond and HigherLow, widened to optionalCostFloor(1) ticks from the entry when shorter.
// Interactions: the cost floor; TargetR (R is measured to the widened stop); not used by WickRetest (stop at the wick extreme -/+ 1 tick).
// Fixed or research-tuned: fixed
//
// Input: StopAtrShort
// Purpose: the short stop distance back inside the level (spec 09 section 5).
// Default: 0.5
// Units: multiple of ATR5
// Range: greater than 0 (0 or less is invalid: an Error line, no trades this run)
// Effect: short stop = level -/+ StopAtr x ATR5 for CloseBeyond and HigherLow, widened to optionalCostFloor(1) ticks from the entry when shorter.
// Interactions: the cost floor; TargetR (R is measured to the widened stop); not used by WickRetest (stop at the wick extreme -/+ 1 tick).
// Fixed or research-tuned: fixed
//
// Input: TargetRLong
// Purpose: the long target multiple (spec 09 section 5; locked primary 1.5, Ettienne 2026-12-27).
// Default: 1.5
// Units: multiple of R (R = entry to the widened stop)
// Range: greater than 0 (0 or less is invalid: an Error line, no trades this run)
// Effect: GX SingleTarget limit PS24LT / PS24ST at entry +/- TargetR x R for the whole position (GxConfig.FinalTargetUnit = RMultiple).
// Interactions: StopAtr and the cost floor set R.
// Fixed or research-tuned: research-tuned (sweep axis {0.75, 1.5})
//
// Input: TargetRShort
// Purpose: the short target multiple (spec 09 section 5; locked primary 1.5, Ettienne 2026-12-27).
// Default: 1.5
// Units: multiple of R (R = entry to the widened stop)
// Range: greater than 0 (0 or less is invalid: an Error line, no trades this run)
// Effect: GX SingleTarget limit PS24LT / PS24ST at entry +/- TargetR x R for the whole position (GxConfig.FinalTargetUnit = RMultiple).
// Interactions: StopAtr and the cost floor set R.
// Fixed or research-tuned: research-tuned (sweep axis {0.75, 1.5})
//
// Input: EntryValidBarsLong
// Purpose: life of a long HigherLow / WickRetest stop entry (spec 09 section 4 steps 9-10).
// Default: 2
// Units: new closed 5-minute Data2 bars
// Range: 1 or more (0 or less is invalid: an Error line, no trades this run)
// Effect: an unfilled long variant stop is cancelled (exitDisarm, expired) after this many new closed 5-minute bars; it is also cancelled at 11:30 ET.
// Interactions: EntryMode (not used by CloseBeyond); the one attempt per session is already used when the stop is armed.
// Fixed or research-tuned: fixed
//
// Input: EntryValidBarsShort
// Purpose: life of a short HigherLow / WickRetest stop entry (spec 09 section 4 steps 9-10).
// Default: 2
// Units: new closed 5-minute Data2 bars
// Range: 1 or more (0 or less is invalid: an Error line, no trades this run)
// Effect: an unfilled short variant stop is cancelled (exitDisarm, expired) after this many new closed 5-minute bars; it is also cancelled at 11:30 ET.
// Interactions: EntryMode (not used by CloseBeyond); the one attempt per session is already used when the stop is armed.
// Fixed or research-tuned: fixed
//
// Input: WickRetestTolAtrLong
// Purpose: the long WickRetest pullback tolerance around the level (spec 09 section 4 step 10).
// Default: 0.10
// Units: multiple of ATR5
// Range: 0 or more (negative is invalid: an Error line, no trades this run)
// Effect: the long wick candle's extreme (long: low, short: high) must lie within level +/- WickRetestTolAtr x ATR5.
// Interactions: EntryMode = WickRetest only.
// Fixed or research-tuned: fixed
//
// Input: WickRetestTolAtrShort
// Purpose: the short WickRetest pullback tolerance around the level (spec 09 section 4 step 10).
// Default: 0.10
// Units: multiple of ATR5
// Range: 0 or more (negative is invalid: an Error line, no trades this run)
// Effect: the short wick candle's extreme (long: low, short: high) must lie within level +/- WickRetestTolAtr x ATR5.
// Interactions: EntryMode = WickRetest only.
// Fixed or research-tuned: fixed
//
// Input: WickFractionLong
// Purpose: the long WickRetest wick length test (spec 09 section 4 step 10).
// Default: 0.5
// Units: fraction of the candle range, 0 to 1
// Range: 0 to 1 (outside is invalid: an Error line, no trades this run)
// Effect: the long wick (long: lower wick, short: upper wick) must be at least WickFraction x the 5-minute range.
// Interactions: EntryMode = WickRetest only; WickRetestCloseLoc.
// Fixed or research-tuned: fixed
//
// Input: WickFractionShort
// Purpose: the short WickRetest wick length test (spec 09 section 4 step 10).
// Default: 0.5
// Units: fraction of the candle range, 0 to 1
// Range: 0 to 1 (outside is invalid: an Error line, no trades this run)
// Effect: the short wick (long: lower wick, short: upper wick) must be at least WickFraction x the 5-minute range.
// Interactions: EntryMode = WickRetest only; WickRetestCloseLoc.
// Fixed or research-tuned: fixed
//
// Input: WickRetestCloseLocLong
// Purpose: the long WickRetest close location (spec 09 section 4 step 10).
// Default: 0.25
// Units: fraction of the candle range, 0 to 1
// Range: 0 to 1 (outside is invalid: an Error line, no trades this run)
// Effect: the long wick candle must close in the outer WickRetestCloseLoc of its range (long: top, short: bottom).
// Interactions: EntryMode = WickRetest only; WickFraction.
// Fixed or research-tuned: fixed
//
// Input: WickRetestCloseLocShort
// Purpose: the short WickRetest close location (spec 09 section 4 step 10).
// Default: 0.25
// Units: fraction of the candle range, 0 to 1
// Range: 0 to 1 (outside is invalid: an Error line, no trades this run)
// Effect: the short wick candle must close in the outer WickRetestCloseLoc of its range (long: top, short: bottom).
// Interactions: EntryMode = WickRetest only; WickFraction.
// Fixed or research-tuned: fixed
//
// Input: NewsExitMinutes
// Purpose: pre-release exit and entry gate before a tier-1 event (spec 09 section 7).
// Default: 0 (off)
// Units: minutes
// Range: 0 to 120 (outside is invalid: an Error line, no trades this run)
// Effect: when above 0, GX exits before a tier-1 release (GxMinutesToNews = minutesToNews() before every exitBar) and 0 < MinutesTo(T1) < NewsExitMinutes + Data1 bar minutes blocks new entries and cancels a pending stop (news).
// Interactions: EventBlackout -2/+10 (always on) blocks entries separately (event-blackout).
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: no new entry in the last N minutes before the date-aware flat-by cutoff (catalogue 2.1: no new entries after 15:30; flat by 15:55).
// Default: 25 minutes (owner 2026-11-22 22:50 CT).
// Units: minutes
// Range: 0 or more. 0 disables the window (the flat-by cutoff itself still blocks). A negative value acts as 0.
// Effect: an entry order is not sent when its fill bar (the next bar) would end at or after the cutoff minus N minutes (cutoff skip). The 11:30 ET window end already precedes it on a normal day.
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
// catalogue-default: judge this file by its catalogue kill (ON version <= the prior-RTH-extreme version, Level = PriorRthExtreme), catalogue section 2.3. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/Ps24Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified.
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
// journalArm name: PS24LE / PS24SE (CloseBeyond), PS24LESTP / PS24SESTP (stop variants).
// logSignal tag: PS-24
// Skip / flatten lines: PS-24 CFG / LEVEL / SIGNAL / ARM / EXIT, and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the skip lines). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together, also rename the internal _Ps24Rules, _Ps24Attempt and EPs24PivotLabel.
// The pure rules (_Ps24Rules, _Ps24Attempt) compile off-MC under PS24_OFFMC for tests/Ps24Tests; the strategy class is behind #if !PS24_OFFMC.
// The worked example class was _Ex11OvernightBreak. No sandbox file derives from this class.
// IOG is disabled.


using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>PS-24 pivot label for the HigherLow variant, mapped from EPivotLabel by the strategy (keeps the rules MultiCharts-free).</summary>
	internal enum EPs24PivotLabel { HL, LH, Other }

	/// <summary>PS-24 rules that do not touch MultiCharts (spec 09 sections 4, 5, 5a, 7). tests/Ps24Tests compiles this file with PS24_OFFMC.</summary>
	internal static class _Ps24Rules
	{
		/// <summary>Spec 09 section 4 step 2: the 5-minute bar's ET close time is in [09:45, 11:30).</summary>
		public static readonly TimeSpan WindowFrom = new TimeSpan(9, 45, 0), WindowTo = new TimeSpan(11, 30, 0);
		/// <summary>ATR5 (locked, section 14 item 3): simple mean of the last 14 closed 5-minute true ranges.</summary>
		public const int AtrLength = 14;

		public static bool InWindow(TimeSpan closeEt) { return closeEt >= WindowFrom && closeEt < WindowTo; }
		/// <summary>No variant stop is sent at or after 11:30 ET (section 5).</summary>
		public static bool PastWindow(TimeSpan et) { return et >= WindowTo; }

		/// <summary>delta = max(DeltaMinTicks x tick, DeltaAtr x ATR5) (locked, section 14 item 2).</summary>
		public static double Delta(int minTicks, double deltaAtr, double atr5, double tick) { return Math.Max(Math.Max(0, minTicks) * tick, deltaAtr * atr5); }
		/// <summary>Long: close &gt; level + delta; short: close &lt; level - delta.</summary>
		public static bool Beyond(int side, double close, double level, double delta) { return side > 0 ? close > level + delta : close < level - delta; }
		/// <summary>Section 4 step 3: one more qualifying close extends the run, a non-qualifying close resets it.</summary>
		public static int NextRun(int run, bool beyond) { return beyond ? run + 1 : 0; }
		/// <summary>Section 4 step 5: long level - rthOpen &gt;= MinOutsideAtr x ATR5; short rthOpen - level &gt;= MinOutsideAtr x ATR5.</summary>
		public static bool FarEnough(int side, double level, double rthOpen, double minOutsideAtr, double atr5) { return side * (level - rthOpen) >= minOutsideAtr * atr5; }
		/// <summary>Section 4 step 6: null when allowed (long vs &gt;= 0, short vs &lt;= 0); otherwise the skip key.</summary>
		public static string VScoreBlock(int side, int? vs) { if (!vs.HasValue) return "vscore-unknown"; return side * vs.Value < 0 ? "vscore" : null; }
		/// <summary>Section 5: level -/+ StopAtr x ATR5 back inside the broken level.</summary>
		public static double LevelStop(int side, double level, double stopAtr, double atr5) { return level - side * stopAtr * atr5; }
		/// <summary>Cost floor: a stop closer than floorDistance to the entry moves out to it; 0 (no cost row) leaves it unchanged.</summary>
		public static double Widen(int side, double entry, double stop, double floorDistance)
		{
			if (floorDistance > 0 && side * (entry - stop) < floorDistance) return entry - side * floorDistance;
			return stop;
		}
		/// <summary>True when the stop sits on the loss side of the entry (a plan exitPlan and the sizer can use).</summary>
		public static bool StopValid(int side, double entry, double stop) { return !double.IsNaN(entry) && !double.IsNaN(stop) && side * (entry - stop) > 0; }

		/// <summary>GX spec rev 1.4 §4.14.4 step 4: the stop is at least 1 tick beyond the planned entry; tick-relative tolerance 1e-6 x tick.</summary>
		public static bool StopOk(int side, double entry, double stop, double tick)
		{
			if (double.IsNaN(entry) || double.IsNaN(stop)) return false;
			double tol = 1e-6 * tick;   // GX spec rev 1.4 §4.14.4 item 4: tick-relative, exact on grid prices for any tick size
			return side > 0 ? stop <= entry - tick + tol : side < 0 && stop >= entry + tick - tol;
		}
		/// <summary>The GX target for the journal: entry +/- TargetR x R, R = |entry - widened stop| (GX computes the same from FinalTargetUnit RMultiple).</summary>
		public static double Target(int side, double entry, double widenedStop, double targetR) { return entry + side * targetR * Math.Abs(entry - widenedStop); }
		/// <summary>Back-inside cancel: long close &lt;= level, short close &gt;= level (section 4 steps 9-10).</summary>
		public static bool BackInside(int side, double close, double level) { return side > 0 ? close <= level : close >= level; }
		/// <summary>HigherLow (section 4 step 9): a newly confirmed HL low strictly above the level (short: LH high strictly below), confirmed after the acceptance.</summary>
		public static bool HlPivot(int side, bool pivotIsHigh, EPs24PivotLabel label, double price, double level, DateTime confirmTime, DateTime acceptTime)
		{
			if (confirmTime <= acceptTime) return false;
			if (side > 0) return !pivotIsHigh && label == EPs24PivotLabel.HL && price > level;
			return pivotIsHigh && label == EPs24PivotLabel.LH && price < level;
		}
		/// <summary>The stop-entry trigger 1 tick beyond a bar: long high + tick, short low - tick.</summary>
		public static double StopTrigger(int side, double high, double low, double tick) { return side > 0 ? high + tick : low - tick; }
		/// <summary>WickRetest (section 4 step 10): the wick extreme (long low, short high) lies within level +/- tol.</summary>
		public static bool WickTouch(int side, double high, double low, double level, double tol)
		{
			double x = side > 0 ? low : high;
			return x >= level - tol && x <= level + tol;
		}
		/// <summary>WickRetest candle: long lower wick &gt;= WickFraction x range and close in the top WickRetestCloseLoc of the range; short mirrored.</summary>
		public static bool WickCandle(int side, double open, double high, double low, double close, double wickFraction, double closeLoc)
		{
			double rg = high - low;
			if (!(rg > 0)) return false;
			if (side > 0) return Math.Min(open, close) - low >= wickFraction * rg && close >= high - closeLoc * rg;
			return high - Math.Max(open, close) >= wickFraction * rg && close <= low + closeLoc * rg;
		}
		/// <summary>WickRetest stop: long the wick low - 1 tick, short the wick high + 1 tick.</summary>
		public static double WickStop(int side, double high, double low, double tick) { return side > 0 ? low - tick : high + tick; }
		/// <summary>One true range: max(high, prevClose) - min(low, prevClose).</summary>
		public static double TrueRange(double high, double low, double prevClose) { return Math.Max(high, prevClose) - Math.Min(low, prevClose); }

		/// <summary>The invalid-input list of StartCalc (an Error line and no trades when not empty). Pairs are (long, short).</summary>
		public static List<string> InputProblems(int closesL, int closesS, int dMinL, int dMinS, double dAtrL, double dAtrS, double minOutL, double minOutS,
			double stopL, double stopS, double tgtL, double tgtS, int validL, int validS, double tolL, double tolS, double wickL, double wickS,
			double locL, double locS, int newsExitMinutes)
		{
			var bad = new List<string>();
			if (closesL < 1 || closesS < 1) bad.Add("ClosesNeededLong / ClosesNeededShort must be >= 1");
			if (dMinL < 0 || dMinS < 0) bad.Add("DeltaMinTicksLong / DeltaMinTicksShort must be >= 0");
			if (!(dAtrL >= 0) || !(dAtrS >= 0)) bad.Add("DeltaAtrLong / DeltaAtrShort must be >= 0");
			if (!(minOutL >= 0) || !(minOutS >= 0)) bad.Add("MinOutsideAtrLong / MinOutsideAtrShort must be >= 0");
			if (!(stopL > 0) || !(stopS > 0)) bad.Add("StopAtrLong / StopAtrShort must be > 0");
			if (!(tgtL > 0) || !(tgtS > 0)) bad.Add("TargetRLong / TargetRShort must be > 0");
			if (validL < 1 || validS < 1) bad.Add("EntryValidBarsLong / EntryValidBarsShort must be >= 1");
			if (!(tolL >= 0) || !(tolS >= 0)) bad.Add("WickRetestTolAtrLong / WickRetestTolAtrShort must be >= 0");
			if (!(wickL >= 0 && wickL <= 1) || !(wickS >= 0 && wickS <= 1)) bad.Add("WickFractionLong / WickFractionShort must be 0..1");
			if (!(locL >= 0 && locL <= 1) || !(locS >= 0 && locS <= 1)) bad.Add("WickRetestCloseLocLong / WickRetestCloseLocShort must be 0..1");
			if (newsExitMinutes < 0 || newsExitMinutes > 120) bad.Add("NewsExitMinutes(" + newsExitMinutes.ToString(CultureInfo.InvariantCulture) + ") must be 0..120");
			return bad;
		}

		public static string Num(double v) { return double.IsNaN(v) ? "NaN" : v.ToString("0.####", CultureInfo.InvariantCulture); }
	}

	/// <summary>The PS-24 session record (spec 09 section 5): the consecutive-close runs, the variant acceptance that waits for its trigger, the
	/// pending stop entry and the one attempt per session (both sides together). Pure state; the strategy owns the orders and GX.</summary>
	internal sealed class _Ps24Attempt
	{
		public DateTime Day { get; private set; }
		public int RunUp { get; private set; }
		public int RunDn { get; private set; }
		/// <summary>The session's one attempt is used (market Send, first variant stop Send, or a size-0 skip at that point).</summary>
		public bool Used { get; private set; }
		/// <summary>A variant acceptance is waiting for its HL pivot or wick candle (attempt not yet used).</summary>
		public bool Accepted { get; private set; }
		/// <summary>A variant stop entry is armed and re-sent each closed Data1 bar.</summary>
		public bool Pending { get; private set; }
		public int Side { get; private set; }
		public double Level { get; private set; }
		public DateTime AcceptTime { get; private set; }
		public int ValidLeft { get; private set; }
		public double Trigger { get; private set; }
		public double Stop { get; private set; }

		public _Ps24Attempt() { Reset(); }

		public void Reset()
		{
			Day = DateTime.MinValue; RunUp = 0; RunDn = 0; Used = false; Accepted = false; Pending = false; Side = 0; Level = double.NaN;
			AcceptTime = DateTime.MinValue; ValidLeft = 0; Trigger = double.NaN; Stop = double.NaN;
		}

		/// <summary>A new trading day resets everything; returns true on the change.</summary>
		public bool Roll(DateTime day)
		{
			if (day == Day) return false;
			Reset(); Day = day;
			return true;
		}

		/// <summary>Resets the runs and cancels a waiting (unarmed) acceptance; the attempt is not touched.</summary>
		public void ResetRuns()
		{
			RunUp = 0; RunDn = 0;
			if (Accepted) { Accepted = false; Side = 0; Level = double.NaN; AcceptTime = DateTime.MinValue; }
		}

		/// <summary>One closed 5-minute close: returns +1 / -1 when the long / short run reaches its count, else 0.</summary>
		public int Count(double close, double levelHigh, double levelLow, double deltaLong, double deltaShort, int closesLong, int closesShort)
		{
			RunUp = _Ps24Rules.NextRun(RunUp, _Ps24Rules.Beyond(+1, close, levelHigh, deltaLong));
			RunDn = _Ps24Rules.NextRun(RunDn, _Ps24Rules.Beyond(-1, close, levelLow, deltaShort));
			if (RunUp >= Math.Max(1, closesLong)) return +1;
			if (RunDn >= Math.Max(1, closesShort)) return -1;
			return 0;
		}

		/// <summary>A variant acceptance: wait for the trigger (the attempt is used only when the stop is armed).</summary>
		public void Accept(int side, double level, DateTime acceptTime)
		{
			RunUp = 0; RunDn = 0;
			Accepted = true; Side = side; Level = level; AcceptTime = acceptTime;
		}

		/// <summary>Uses the attempt (market Send or a size-0 skip at the arm).</summary>
		public void Spend()
		{
			Used = true; Accepted = false; RunUp = 0; RunDn = 0;
		}

		/// <summary>Arms the variant stop: the attempt is used here; valid for validBars new closed 5-minute bars.</summary>
		public void Arm(double trigger, double stop, int validBars)
		{
			Spend();
			Pending = true; Trigger = trigger; Stop = stop; ValidLeft = Math.Max(1, validBars);
		}

		/// <summary>A new closed 5-minute bar while pending: true when the stop has now lived validBars bars (expired).</summary>
		public bool ElapseSignalBar()
		{
			if (!Pending) return false;
			ValidLeft--;
			return ValidLeft <= 0;
		}

		/// <summary>Cancels the pending stop (back-inside, expiry, 11:30, a gate, size-0, fill-bar stop). The attempt stays used: no re-acceptance.</summary>
		public void Cancel()
		{
			Pending = false; Accepted = false; RunUp = 0; RunDn = 0;
		}

		/// <summary>The pending stop filled.</summary>
		public void Filled() { Pending = false; Accepted = false; }
	}
}

#if !PS24_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _PS_24_OvernightBreak : _VolumeProfileFuturesBase
	{
		// Spec 09 section 8.1: typed nested enums.
		public enum ESide { Both, LongOnly, ShortOnly }                    // default Both
		public enum EPs24Level { OvernightExtreme, PriorRthExtreme }        // default OvernightExtreme
		public enum EPs24Entry { CloseBeyond, HigherLow, WickRetest }      // default CloseBeyond

		private const string ID = "PS-24";
		private const string RulesVersion = "spec09-rev1.3";

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public ESide Side { get; set; }
		[Input] public EPs24Level Level { get; set; }
		[Input] public EPs24Entry EntryMode { get; set; }
		[Input] public int ClosesNeededLong { get; set; }
		[Input] public int ClosesNeededShort { get; set; }
		[Input] public int DeltaMinTicksLong { get; set; }
		[Input] public int DeltaMinTicksShort { get; set; }
		[Input] public double DeltaAtrLong { get; set; }
		[Input] public double DeltaAtrShort { get; set; }
		[Input] public double MinOutsideAtrLong { get; set; }
		[Input] public double MinOutsideAtrShort { get; set; }
		[Input] public double StopAtrLong { get; set; }
		[Input] public double StopAtrShort { get; set; }
		[Input] public double TargetRLong { get; set; }
		[Input] public double TargetRShort { get; set; }
		[Input] public int EntryValidBarsLong { get; set; }
		[Input] public int EntryValidBarsShort { get; set; }
		[Input] public double WickRetestTolAtrLong { get; set; }
		[Input] public double WickRetestTolAtrShort { get; set; }
		[Input] public double WickFractionLong { get; set; }
		[Input] public double WickFractionShort { get; set; }
		[Input] public double WickRetestCloseLocLong { get; set; }
		[Input] public double WickRetestCloseLocShort { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		public _PS_24_OvernightBreak(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Side = ESide.Both; Level = EPs24Level.OvernightExtreme; EntryMode = EPs24Entry.CloseBeyond;
			ClosesNeededLong = 2; ClosesNeededShort = 2;
			DeltaMinTicksLong = 2; DeltaMinTicksShort = 2;
			DeltaAtrLong = 0.10; DeltaAtrShort = 0.10;
			MinOutsideAtrLong = 0.5; MinOutsideAtrShort = 0.5;
			StopAtrLong = 0.5; StopAtrShort = 0.5;
			TargetRLong = 1.5; TargetRShort = 1.5;
			EntryValidBarsLong = 2; EntryValidBarsShort = 2;
			WickRetestTolAtrLong = 0.10; WickRetestTolAtrShort = 0.10;
			WickFractionLong = 0.5; WickFractionShort = 0.5;
			WickRetestCloseLocLong = 0.25; WickRetestCloseLocShort = 0.25;
			NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "PS"; } }

		private IOrderMarket m_le, m_se;
		private IOrderPriced m_leStp, m_seStp;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_invalid, m_cfgLogged, m_floorResolved, m_levelLogged;
		private int m_floorTicks;
		private readonly _Ps24Attempt m_st = new _Ps24Attempt();
		private DateTime m_last5 = DateTime.MinValue;
		private double m_o5, m_h5, m_l5, m_c5;

		// Pending variant stop (spec 09 section 5, I4).
		private bool m_armed;
		private int m_restQty;
		private double m_pWidened = double.NaN;

		// Trade state.
		private bool m_inTrade;
		private int m_side, m_tradeQty;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR;

		protected override void Create()
		{
			base.Create();
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   // composites from Own RTH profiles, not MC's Volume Profile (not on the research charts)
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			GxOrderPrefix = "PS24"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "PS24LE", EOrderAction.Buy));
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "PS24SE", EOrderAction.SellShort));
			m_leStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "PS24LESTP", EOrderAction.Buy));
			m_seStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "PS24SESTP", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			HtfStreams = new[] { 2 };
			PriceActionConfig.enabled = EntryMode == EPs24Entry.HigherLow;   // spec 09 I7: PRICEACTION only for the HigherLow variant (Data1 pivots)
			PriceActionConfig.dataStream = 1;
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   /* Analyst MC17 (A2-13): DevelopingSource is an [Input]; the chart's saved value replaces the Create() value, so re-apply it */ DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _Ps24Rules.InputProblems(ClosesNeededLong, ClosesNeededShort, DeltaMinTicksLong, DeltaMinTicksShort, DeltaAtrLong, DeltaAtrShort, MinOutsideAtrLong, MinOutsideAtrShort,
				StopAtrLong, StopAtrShort, TargetRLong, TargetRShort, EntryValidBarsLong, EntryValidBarsShort, WickRetestTolAtrLong, WickRetestTolAtrShort, WickFractionLong, WickFractionShort,
				WickRetestCloseLocLong, WickRetestCloseLocShort, NewsExitMinutes);
			if (bad.Count > 0)
			{
				m_invalid = true;
				trace(ETraceLevel.Error, ID + " Error: invalid inputs, no trades this run: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_invalid = false; m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false; m_levelLogged = false;
			m_st.Reset(); m_last5 = DateTime.MinValue; m_o5 = m_h5 = m_l5 = m_c5 = double.NaN;
			m_armed = false; m_restQty = 0; m_pWidened = double.NaN;
			resetTrade();
		}

		private void resetTrade()
		{
			m_inTrade = false; m_side = 0; m_tradeQty = 0;
			m_fill = 0; m_mfe = 0; m_mae = 0; m_oneR = 0;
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
			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos);
			if (pos != 0) track();
			GxMinutesToNews = minutesToNews();
			exitBar();
			if (pos != 0) { afterExitBar(); return; }
			if (m_inTrade) onFlat();
			// Spec 09 section 5 (I4): while flat, armed && !GxArmed = the resting stop filled and was stopped out on the same bar: the attempt is used, nothing re-arms.
			if (m_armed && !GxArmed) { m_armed = false; m_restQty = 0; m_st.Cancel(); return; }
			if (m_invalid) return;
			if (!IsExist(2)) { logMissingData("Data2"); return; }
			bool fresh = newSignalBar();
			if (m_st.Pending) { pendingBar(day, fresh); return; }
			if (m_st.Accepted) { acceptedBar(day, fresh); return; }
			if (fresh) signalBar(day);
		}

		private void newDay()
		{
			m_levelLogged = false;
			if (m_armed && GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
			m_armed = false; m_restQty = 0; m_pWidened = double.NaN;
		}

		// ---- levels and the signal stream ----

		private double levelOf(SessionStats s, int side)
		{
			if (s == null) return double.NaN;
			if (Level == EPs24Level.PriorRthExtreme) return side > 0 ? s.priorRthHigh : s.priorRthLow;
			return side > 0 ? s.ethHigh : s.ethLow;
		}

		/// <summary>True once per new closed 5-minute Data2 bar; caches its OHLC (M-MTF closed-bar rule).</summary>
		private bool newSignalBar()
		{
			if (BarsOfData(2).CurrentBar < 3) return false;
			DateTime t5; double o5, h5, l5, c5, v5;
			HtfClosedBar(2, 0, out t5, out o5, out h5, out l5, out c5, out v5);
			if (t5 == m_last5) return false;
			m_last5 = t5; m_o5 = o5; m_h5 = h5; m_l5 = l5; m_c5 = c5;
			return true;
		}

		/// <summary>Mean true range of the last 14 CLOSED 5m bars (simple mean, not Wilder; locked, spec 09 section 14 item 3), NaN in warm-up.</summary>
		private double atr5()
		{
			int n = _Ps24Rules.AtrLength;
			if (BarsOfData(2).CurrentBar < n + 2) return double.NaN;
			double sum = 0;
			for (int k = 0; k < n; k++)
			{
				DateTime t; double o, h, l, c, v, o1, h1, l1, pc, v1;
				HtfClosedBar(2, k, out t, out o, out h, out l, out c, out v);
				HtfClosedBar(2, k + 1, out t, out o1, out h1, out l1, out pc, out v1);
				sum += _Ps24Rules.TrueRange(h, l, pc);
			}
			return sum / n;
		}

		private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }   // spec 09 section 4 step 7 / section 7 (PS-02:893)

		/// <summary>The entry gates of spec 09 section 4 step 7 (roll window, EventBlackout, news window, cut-off): null when open, else the skip key.</summary>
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
			if (key == "news") return "minutesTo(" + _Ps24Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + ")";
			return "bar " + et.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET at or after the entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + ")";
		}

		// ---- acceptance (spec 09 section 4 steps 1-6, 11; section 5a) ----

		private void signalBar(DateTime day)
		{
			TimeSpan et5 = ToEastern(m_last5).TimeOfDay;
			if (!_Ps24Rules.InWindow(et5)) { m_st.ResetRuns(); return; }   // outside [09:45, 11:30) on the 5-minute close time the counters reset
			if (rollDay(day)) { m_st.ResetRuns(); logSkip("roll-window", gateDetail("roll-window", day)); return; }
			SessionStats s = Session;
			double hi = levelOf(s, +1), lo = levelOf(s, -1);
			if (s == null || !(hi > 0) || !(lo > 0) || !(s.rthOpen > 0)) { m_st.ResetRuns(); logSkip("warmup", "level(" + Level + ") or the RTH open is not known yet"); return; }
			double atr = atr5();
			if (double.IsNaN(atr)) { m_st.ResetRuns(); logSkip("warmup", "ATR5 needs " + (_Ps24Rules.AtrLength + 2) + " closed 5-minute bars"); return; }
			logLevel(day, s, atr);
			double tick = orderTick();
			double dL = _Ps24Rules.Delta(DeltaMinTicksLong, DeltaAtrLong, atr, tick), dS = _Ps24Rules.Delta(DeltaMinTicksShort, DeltaAtrShort, atr, tick);
			int side = m_st.Count(m_c5, hi, lo, dL, dS, ClosesNeededLong, ClosesNeededShort);
			if (side == 0) return;
			double level = side > 0 ? hi : lo, delta = side > 0 ? dL : dS;
			int closes = side > 0 ? m_st.RunUp : m_st.RunDn;
			var ctx = new Dictionary<string, string> { { "level", Level.ToString() }, { "L", _Ps24Rules.Num(level) }, { "atr5", _Ps24Rules.Num(atr) }, { "delta", _Ps24Rules.Num(delta) }, { "entryMode", EntryMode.ToString() } };
			if (Side == ESide.LongOnly && side < 0 || Side == ESide.ShortOnly && side > 0) { logSkip("side-off", "Side(" + Side + ") blocks side(" + side + ")"); m_st.ResetRuns(); signal(side, m_c5, double.NaN, ctx, false); return; }
			if (m_st.Used) { logSkip("attempt-used", "side(" + side + ") the session's one attempt is already used (both sides together)"); m_st.ResetRuns(); signal(side, m_c5, double.NaN, ctx, false); return; }
			double open = s.rthOpen, minOut = side > 0 ? MinOutsideAtrLong : MinOutsideAtrShort;
			if (!_Ps24Rules.FarEnough(side, level, open, minOut, atr))
			{
				logSkip("level-too-close", "side(" + side + ") L(" + _Ps24Rules.Num(level) + ") rthOpen(" + _Ps24Rules.Num(open) + ") needs " + _Ps24Rules.Num(minOut) + " x ATR5(" + _Ps24Rules.Num(atr) + ")");
				m_st.ResetRuns(); signal(side, m_c5, double.NaN, ctx, false); return;
			}
			int? vs = ValueMigrationScore(1);
			ctx["vscore"] = vs.HasValue ? vs.Value.ToString(CultureInfo.InvariantCulture) : "na";
			string vb = _Ps24Rules.VScoreBlock(side, vs);
			if (vb != null) { logSkip(vb, "side(" + side + ") V-score(" + ctx["vscore"] + ") " + (vs.HasValue ? "opposes the side" : "unknown")); m_st.ResetRuns(); signal(side, m_c5, double.NaN, ctx, false); return; }
			if (journalOn()) trace(ETraceLevel.Journal, ID + " SIGNAL side(" + side + ") level(" + Level + " " + _Ps24Rules.Num(level) + ") closes(" + closes + ") close(" + _Ps24Rules.Num(m_c5) + ") delta(" + _Ps24Rules.Num(delta) + ")");
			if (EntryMode == EPs24Entry.CloseBeyond) { marketEntry(day, side, level, atr, ctx); return; }
			m_st.Accept(side, level, m_last5);   // the variant waits for its HL pivot / wick candle; the attempt is used only when the stop is armed
		}

		// ---- primary CloseBeyond entry (spec 09 section 4 step 8) ----

		private void marketEntry(DateTime day, int side, double level, double atr, Dictionary<string, string> ctx)
		{
			string g = gateKey(day);
			if (g != null) { logSkip(g, "side(" + side + ") " + gateDetail(g, day)); m_st.ResetRuns(); signal(side, m_c5, double.NaN, ctx, false); return; }
			double tick = orderTick(), entry = Bars.Close[0];
			double structural = roundPx(EPriceRole.Stop, side > 0, _Ps24Rules.LevelStop(side, level, side > 0 ? StopAtrLong : StopAtrShort, atr));   // GX spec rev 1.4 §4.14.4 steps 2-3 (the market entry is the close, a bar price on the grid)
			if (!_Ps24Rules.StopOk(side, entry, structural, tick)) { double bpvS = 0; try { bpvS = Bars.Info.BigPointValue; } catch (Exception) { } logSkip("plan-rejected", "side(" + side + ") entry(" + _Ps24Rules.Num(entry) + ") stop(" + _Ps24Rules.Num(structural) + ") on the wrong side" + (double.IsNaN(structural) || double.IsInfinity(structural) ? " risk$/ct(n/a: no stop)" : !(side * (entry - structural) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _Ps24Rules.Num(Math.Abs(entry - structural) * bpvS) + ")")); m_st.ResetRuns(); return; }
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, side > 0, _Ps24Rules.Widen(side, entry, structural, m_floorTicks * tick));
			int q = proposeSize(side, entry, structural, widened);
			m_st.Spend();   // the attempt is used at the market Send, or at a size-0 skip at this point
			if (q < 1) { sizeZero(side, entry, widened, "market"); signal(side, entry, widened, ctx, false); return; }
			configureGx(side);
			ExitMarket mkt = market(structural);
			string name = side > 0 ? "PS24LE" : "PS24SE";
			double gxStop = exitPlan(side > 0, entry, structural, q, mkt, name);
			if (double.IsNaN(gxStop)) { logSkip("plan-rejected", "side(" + side + ") GX exitPlan rejected the plan"); return; }
			if (side > 0) (entryOpen() ? m_le : null)?.Send(q);
			else (entryOpen() ? m_se : null)?.Send(q);
			armed(name, side, entry, structural, gxStop, q, ctx);
		}

		// ---- HigherLow / WickRetest variants (spec 09 section 4 steps 9-10; section 5 pending lifecycle) ----

		/// <summary>An acceptance waits for its trigger: 11:30 end, back-inside cancel (a new acceptance is allowed), then the HL pivot or wick candle.</summary>
		private void acceptedBar(DateTime day, bool fresh)
		{
			int side = m_st.Side; double level = m_st.Level;
			if (_Ps24Rules.PastWindow(ToEastern(Bars.Time[0]).TimeOfDay)) { m_st.ResetRuns(); logSkip("expired", "side(" + side + ") no " + EntryMode + " trigger before 11:30 ET"); return; }
			if (fresh && _Ps24Rules.BackInside(side, m_c5, level))
			{
				m_st.ResetRuns();
				logSkip("back-inside", "side(" + side + ") 5m close(" + _Ps24Rules.Num(m_c5) + ") back to L(" + _Ps24Rules.Num(level) + ") before the stop was armed: acceptance cancelled, a new acceptance is allowed");
				return;
			}
			double atr = atr5();
			if (double.IsNaN(atr)) return;
			double tick = orderTick();
			if (EntryMode == EPs24Entry.HigherLow)
			{
				_PriceActionEngine pa = null;
				try { pa = PriceActionEngine; } catch (Exception) { }
				if (pa == null || !pa.IsWarm) { logSkip("warmup", "PRICEACTION (Data1) is not warm"); return; }
				_Pivot pv = side > 0 ? (pa.NewPivotLow ? pa.LastLow(0) : null) : (pa.NewPivotHigh ? pa.LastHigh(0) : null);
				if (pv == null) return;
				EPs24PivotLabel lb = pv.label == EPivotLabel.HL ? EPs24PivotLabel.HL : pv.label == EPivotLabel.LH ? EPs24PivotLabel.LH : EPs24PivotLabel.Other;
				if (!_Ps24Rules.HlPivot(side, pv.isHigh, lb, pv.price, level, pv.confirmTime, m_st.AcceptTime)) return;
				double trig = _Ps24Rules.StopTrigger(side, Bars.High[0], Bars.Low[0], tick);   // 1 tick beyond the confirming Data1 bar
				armStop(day, side, trig, _Ps24Rules.LevelStop(side, level, side > 0 ? StopAtrLong : StopAtrShort, atr), "pivot(" + _Ps24Rules.Num(pv.price) + " " + lb + ")");
				return;
			}
			if (!fresh) return;   // WickRetest reads the 5-minute signal bar (locked, section 14 item 5)
			double tol = (side > 0 ? WickRetestTolAtrLong : WickRetestTolAtrShort) * atr;
			if (!_Ps24Rules.WickTouch(side, m_h5, m_l5, level, tol)) return;
			if (!_Ps24Rules.WickCandle(side, m_o5, m_h5, m_l5, m_c5, side > 0 ? WickFractionLong : WickFractionShort, side > 0 ? WickRetestCloseLocLong : WickRetestCloseLocShort)) return;
			armStop(day, side, _Ps24Rules.StopTrigger(side, m_h5, m_l5, tick), _Ps24Rules.WickStop(side, m_h5, m_l5, tick), "wick(" + _Ps24Rules.Num(m_l5) + "-" + _Ps24Rules.Num(m_h5) + ")");
		}

		/// <summary>Arms the variant stop: gates, sizer, the attempt is used, exitPlan in the same CalcBar as the first Send.</summary>
		private void armStop(DateTime day, int side, double trigger, double structural, string basis)
		{
			// GX spec rev 1.4 §4.14.4 steps 1-2: the stop entry the harder way, the structural stop away from it (both arm paths: HL pivot and wick)
			trigger = roundPx(EPriceRole.StopEntry, side > 0, trigger); structural = roundPx(EPriceRole.Stop, side > 0, structural);
			var ctx = new Dictionary<string, string> { { "level", Level.ToString() }, { "L", _Ps24Rules.Num(m_st.Level) }, { "entryMode", EntryMode.ToString() }, { "basis", basis } };
			string g = gateKey(day);
			if (g != null) { logSkip(g, "side(" + side + ") " + gateDetail(g, day) + ": acceptance cancelled before the stop was armed"); m_st.ResetRuns(); signal(side, trigger, double.NaN, ctx, false); return; }
			if (!_Ps24Rules.StopOk(side, trigger, structural, orderTick())) { double bpvS = 0; try { bpvS = Bars.Info.BigPointValue; } catch (Exception) { } logSkip("plan-rejected", "side(" + side + ") trigger(" + _Ps24Rules.Num(trigger) + ") stop(" + _Ps24Rules.Num(structural) + ") on the wrong side" + (double.IsNaN(structural) || double.IsInfinity(structural) ? " risk$/ct(n/a: no stop)" : !(side * (trigger - structural) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _Ps24Rules.Num(Math.Abs(trigger - structural) * bpvS) + ")")); m_st.ResetRuns(); return; }
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, side > 0, _Ps24Rules.Widen(side, trigger, structural, m_floorTicks * orderTick()));   // step 3: re-rounded, only further from the entry
			int q = proposeSize(side, trigger, structural, widened);
			m_st.Arm(trigger, structural, side > 0 ? EntryValidBarsLong : EntryValidBarsShort);   // the attempt is used here
			if (q < 1) { m_st.Cancel(); sizeZero(side, trigger, widened, "stop"); signal(side, trigger, widened, ctx, false); return; }
			m_pWidened = widened; m_restQty = 0;
			if (!sendStop(q)) return;
			armed(side > 0 ? "PS24LESTP" : "PS24SESTP", side, trigger, structural, m_pWidened, q, ctx);
		}

		/// <summary>A closed Data1 bar while the variant stop is pending (fill check already done in CalcBar): back-inside, expiry, 11:30,
		/// gates, then proposeSize and the resend (exitPlan again whenever q != m_restQty || !GxArmed, R1).</summary>
		private void pendingBar(DateTime day, bool fresh)
		{
			int side = m_st.Side;
			if (fresh && _Ps24Rules.BackInside(side, m_c5, m_st.Level)) { cancelPending("back-inside", "side(" + side + ") 5m close(" + _Ps24Rules.Num(m_c5) + ") back to L(" + _Ps24Rules.Num(m_st.Level) + "): stop cancelled, attempt used"); return; }
			if (fresh && m_st.ElapseSignalBar()) { cancelPending("expired", "side(" + side + ") stop(" + _Ps24Rules.Num(m_st.Trigger) + ") not filled within EntryValidBars(" + (side > 0 ? EntryValidBarsLong : EntryValidBarsShort) + ") 5-minute bars"); return; }
			if (_Ps24Rules.PastWindow(ToEastern(Bars.Time[0]).TimeOfDay)) { cancelPending("expired", "side(" + side + ") stop(" + _Ps24Rules.Num(m_st.Trigger) + ") not re-sent at or after 11:30 ET"); return; }
			string g = gateKey(day);
			if (g != null) { cancelPending(g, "side(" + side + ") " + gateDetail(g, day) + ": pending stop cancelled, attempt used"); return; }
			int q = proposeSize(side, m_st.Trigger, m_st.Stop, m_pWidened);
			if (q < 1) { cancelPending("size-0", "side(" + side + ") pending stop(" + _Ps24Rules.Num(m_st.Trigger) + ") sizer q 0 (see the SIZE line for the binding cap): stop cancelled, attempt used"); return; }
			sendStop(q);
		}

		/// <summary>exitPlan when the quantity changed or GX is not armed, then the stop Send through the entry cut-off.</summary>
		private bool sendStop(int q)
		{
			int side = m_st.Side;
			string name = side > 0 ? "PS24LESTP" : "PS24SESTP";
			if (q != m_restQty || !GxArmed)
			{
				configureGx(side);
				double gxStop = exitPlan(side > 0, m_st.Trigger, m_st.Stop, q, market(m_st.Stop), name);
				if (double.IsNaN(gxStop)) { cancelPending("plan-rejected", "side(" + side + ") GX exitPlan rejected the plan"); return false; }
				m_pWidened = gxStop; m_restQty = q;
			}
			m_armed = true;
			double trigger = m_st.Trigger;
			if (side > 0) (entryOpen() ? m_leStp : null)?.Send(trigger, q);
			else (entryOpen() ? m_seStp : null)?.Send(trigger, q);
			return true;
		}

		/// <summary>Cancels the resting variant stop (not re-sent from this bar), disarms GX and logs the reason. The attempt stays used.</summary>
		private void cancelPending(string key, string detail)
		{
			m_st.Cancel();
			m_armed = false; m_restQty = 0;
			if (GxArmed) exitDisarm();
			logSkip(key, detail);
		}

		// ---- GX (spec 09 section 5) ----

		private void configureGx(int side)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = ETargetMode.SingleTarget; GxConfig.T1Value = 0;
			GxConfig.FinalTargetUnit = ETriggerUnit.RMultiple;
			GxConfig.FinalTargetValue = side > 0 ? TargetRLong : TargetRShort;
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = flatByExchangeHhmm(-1);   // flat by 15:55 ET (RTH close - 5 min, early-close aware); no overnight hold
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
			mkt.EntryStop = structural; mkt.SignalLow = m_l5; mkt.SignalHigh = m_h5;   // the last closed 5-minute signal bar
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
			m_fill = StrategyInfo.AvgEntryPrice;
			m_mfe = 0; m_mae = 0; m_netAtEntry = NetProfit;
		}

		private void track()
		{
			double hi = Bars.High[0], lo = Bars.Low[0];
			if (m_side > 0) { m_mfe = Math.Max(m_mfe, hi - m_fill); m_mae = Math.Max(m_mae, m_fill - lo); }
			else { m_mfe = Math.Max(m_mfe, m_fill - lo); m_mae = Math.Max(m_mae, hi - m_fill); }
		}

		/// <summary>After exitBar: cache the GX position (not readable once flat).</summary>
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
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			double rDollars = m_oneR * bpv * Math.Max(1, m_tradeQty);
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Ps24Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") plannedR$(" + _Ps24Rules.Num(rDollars) + ") pnl$(" + _Ps24Rules.Num(pnl) + ")");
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

		// ---- logging ----

		private void armed(string name, int side, double entry, double structural, double widened, int q, Dictionary<string, string> ctx)
		{
			double tr = side > 0 ? TargetRLong : TargetRShort, target = roundPx(EPriceRole.Target, side > 0, _Ps24Rules.Target(side, entry, widened, tr));   // GX spec rev 1.4 §4.14.4 step 5: the journalled planned target away from the entry
			ctx["target"] = _Ps24Rules.Num(target);
			signal(side, entry, widened, ctx, true);
			if (!journalOn()) return;
			journalArm(name, entry, widened, target, ctx);
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			trace(ETraceLevel.Journal, ID + " ARM " + name + " side(" + side + ") entry(" + _Ps24Rules.Num(entry) + ") stop(" + _Ps24Rules.Num(structural) + ") widenedStop(" + _Ps24Rules.Num(widened) + ") target(" + _Ps24Rules.Num(target)
				+ ") targetR(" + _Ps24Rules.Num(tr) + ") qty(" + q + ") R$(" + _Ps24Rules.Num(q * Math.Abs(entry - widened) * bpv) + ") floorTicks(" + m_floorTicks + ")");
		}

		private void sizeZero(int side, double entry, double widened, string kind)
		{
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			logSkip("size-0", "side(" + side + ") " + kind + " entry(" + _Ps24Rules.Num(entry) + ") widenedStop(" + _Ps24Rules.Num(widened) + ") risk$/ct(" + _Ps24Rules.Num(Math.Abs(entry - widened) * bpv) + ") (see the SIZE line for the binding cap): attempt used");
		}

		private void signal(int side, double price, double stop, Dictionary<string, string> ctx, bool taken)
		{
			logSignal(ID, side, price, double.IsNaN(stop) ? price : stop, ctx, taken);
		}

		private void logLevel(DateTime day, SessionStats s, double atr)
		{
			if (m_levelLogged) return;
			m_levelLogged = true;
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " LEVEL day(" + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ") onHigh(" + _Ps24Rules.Num(s.ethHigh) + ") onLow(" + _Ps24Rules.Num(s.ethLow) + ") priorRthHigh(" + _Ps24Rules.Num(s.priorRthHigh)
				+ ") priorRthLow(" + _Ps24Rules.Num(s.priorRthLow) + ") rthOpen(" + _Ps24Rules.Num(s.rthOpen) + ") atr5(" + _Ps24Rules.Num(atr) + ")");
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
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") level(" + Level + ") entryMode(" + EntryMode + ") closes(" + ClosesNeededLong + "/" + ClosesNeededShort
				+ ") deltaMinTicks(" + DeltaMinTicksLong + "/" + DeltaMinTicksShort + ") deltaAtr(" + _Ps24Rules.Num(DeltaAtrLong) + "/" + _Ps24Rules.Num(DeltaAtrShort) + ") minOutsideAtr(" + _Ps24Rules.Num(MinOutsideAtrLong) + "/" + _Ps24Rules.Num(MinOutsideAtrShort)
				+ ") stopAtr(" + _Ps24Rules.Num(StopAtrLong) + "/" + _Ps24Rules.Num(StopAtrShort) + ") targetR(" + _Ps24Rules.Num(TargetRLong) + "/" + _Ps24Rules.Num(TargetRShort) + ") validBars(" + EntryValidBarsLong + "/" + EntryValidBarsShort
				+ ") wick(tol " + _Ps24Rules.Num(WickRetestTolAtrLong) + "/" + _Ps24Rules.Num(WickRetestTolAtrShort) + " frac " + _Ps24Rules.Num(WickFractionLong) + "/" + _Ps24Rules.Num(WickFractionShort) + " loc " + _Ps24Rules.Num(WickRetestCloseLocLong) + "/" + _Ps24Rules.Num(WickRetestCloseLocShort)
				+ ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ") window(09:45-11:30 ET on the 5m close) session(flat-by 15:55 ET, cut-off " + NoEntryMinutesBeforeFlat + " min) newsExitMin("
				+ (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off") + ") sizing(" + SizingMode + " risk " + _Ps24Rules.Num(RiskPct) + ") family(" + PortfolioFamily + ")");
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
