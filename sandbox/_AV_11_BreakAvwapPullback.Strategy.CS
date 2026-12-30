// ## 1. Identity
// Catalogue ID: AV-11
// ID mapping: AV-11 -> _AV_11_BreakAvwapPullback.Strategy.CS (class _AV_11_BreakAvwapPullback).
// Name: AV-11 breakout-bar AVWAP first pullback (with merged DV-13)
// Header version: 2
// Rules version: specs/strategies/16-av-11-breakout-bar-avwap-pullback.md Rev 1.2 (locked 2026-12-27). Full-spec rebuild in place of the 2026-11-15 engines-manual example 28 port.
// Study class: _AV_11_BreakAvwapPullback
// File: sandbox/_AV_11_BreakAvwapPullback.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/16-av-11-breakout-bar-avwap-pullback.md Rev 1.2 (catalogue AV-11 with merged DV-13, PS-01, sections 2.1-2.3; engines manual v4 section 3.35 example 28).
// Taken from the source: the PS-01 context (IsBalanced(1, 3, 0.6) and V-score >= +1 long / <= -1 short), the first 5-minute close beyond composite VAH + delta (short: VAL - delta) in 09:45-14:30 ET,
// PS-01 acceptance (2 consecutive closes beyond the edge + delta), the AVWAP and volume-weighted sigma anchored at the break bar, the first pullback into AVWAP +/- 0.25 sigma,
// the first 5-minute HL (short: LH), the buy-stop 1 tick above the confirming bar, the stop AVWAP - 1 sigma (variant VAH - 0.25 W), the single target VAH + 1.0 W, the failed-break
// invalidation (a 5-minute close back inside VAH - delta), one attempt per anchor per day, flat by 15:55 ET.
// Research assumption: none beyond the locked spec. The example 28 port (one close anchors, raw-volume AVWAP, own exit orders, sandboxBook, ETradeSide Side) is replaced by this rebuild;
// the file and class name are kept (spec 16 section 14 item 8).
//
// ## 3. Hypothesis
// Mechanism: the AVWAP from the bar that broke balance is the breakout cohort's cost; a pullback that holds there means the breakout buyers are still in profit and defending (catalogue AV-11, a hypothesis).
// Link: specs/strategies/16-av-11-breakout-bar-avwap-pullback.md section 1. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: on a balanced day with V-score >= MinVScoreLong (short: <= -MinVScoreShort), the first closed 5-minute bar in [WindowStartHHMM, WindowEndHHMM] ET closing above composite VAH + delta
// (short: below VAL - delta) anchors the AVWAP. After AcceptClosesLong consecutive closes beyond the edge + delta the break is accepted; the first bar that trades into AVWAP +/- ZoneSigmaLong x sigma
// marks the touch; the first confirmed 5-minute HL (short: LH) after it, confirmed by WindowEndHHMM, arms a buy-stop 1 tick above the confirming bar (short: sell-stop 1 tick below).
// Management: a closed 5-minute close back inside VAH - delta (short: VAL + delta) sets GxInvalidate before exitBar; GX exits at market next bar (INVALIDATE, logged FAILED-BREAK). No break-even, no trail, no adds.
// Exit: GX stop AV11LS / AV11SS, target AV11LT / AV11ST at VAH + TargetWLong x W (short: VAL - TargetWShort x W), market exits AV11LX / AV11SX (invalidation, flat by 15:55 ET, news exit when NewsExitMinutes > 0).
// The host sends no exit order of its own; exitPlan is called in the same CalcBar as the first stop Send.
//
// ## 5. Timing
// Signal evaluated: closed bars only. CalcBar returns unless Bars.Status is EBarState.Close. The setup runs once per new closed 5-minute Data2 bar (HtfClosedBar, M-MTF), detected once per Data1 bar:
// that bar is read and the invalidation test runs before exitBar, then the entry and pending-stop logic reuse the same new-bar flag (spec 16 section 4 intra-bar order).
// Order sent: stop AV11LE / AV11SE on the Data1 bar that sees the qualifying pivot, re-sent on every closed Data1 bar while pending, until the 5-minute close time passes EntryValidUntilHHMM.
// Can fill: a later Data1 bar for the resting stop. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: one attempt per anchor per day. The attempt is used when the stop entry is first armed (exitPlan + first Send), or when the sizer returns q 0, a gate blocks or the target fails at that point.
// Same session after a stop: no. A cancelled or expired stop does not give the attempt back; the first qualifying HL (short: LH) locks the trigger and stop.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; NQ as correlated replication; CL / GC later (catalogue AV-11). Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Data1: @ES 1-minute, dxFeed continuous unadjusted. Tests use data through 2024-12-31 only.
// Data2: @ES 5-minute, same symbol and 24h Globex template (the signal stream and the PRICEACTION pivot stream). Required: no Data2 logs the missing series and trades nothing.
// Further series: a 1-day series named by AdvDataStream for ThreeCap.
// Warmup: CompositeSessions completed Own RTH profiles (IsBalanced needs max(2, n) of them, else not-balanced); 15 closed 5-minute bars for ATR5 (until then delta = DeltaMinTicks x tick); PRICEACTION warm on Data2.
//
// ## 9. Entry and filters
// All of these must be true: a composite that does not cross a roll splice with W > 0, IsBalanced(1, CompositeSessions, BalanceOverlap), the V-score on the break side, the Side input allows the side,
// the break close in the window, acceptance, the touch, the first qualifying HL (short: LH) confirmed by WindowEndHHMM, not a roll-window day (IsRollWindow(day) || rollOn(1)), no EventBlackout,
// not inside the NewsExitMinutes window, the entry cutoff open, the attempt unused, a target beyond the planned entry and a sizer q of at least 1.
// Skip when: no-composite, composite-crosses-roll, not-balanced, v-score, setup-failed, no-target, expired, roll-window, news, event-blackout, cutoff, side-off, size-0, attempt-used, warmup, plan-rejected
// (rate-limited Info lines through logSkip, each naming the condition). A break on a side that Side blocks is ignored (it does not anchor and does not use the day).
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it (catalogue 2.1, early closes included).
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, entry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview section 7.8.1), or FixedContracts in the mechanics mode, on the arming bar and every pending bar.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a rate-limited size-0 line, never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: AV11LE / AV11SE (stop, Contracts.UserSpecified with q in Send).
// Exit orders: GX only (prefix AV11): AV11LS / AV11SS stop, AV11LT / AV11ST target, AV11LX / AV11SX market exits, AV11LF / AV11SF protective stops. The host creates no exit orders.
// Fill assumption: a stop rests until filled, cancelled or expired. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: on each newly closed 5-minute bar the failed-break test (close < VAH - delta, short: > VAL + delta, delta recomputed from the current ATR5) sets GxInvalidate; then
// GxMinutesToNews = minutesToNews() and exitBar on every closed Data1 bar. GxInvalidate is cleared whenever flat. No break-even, no trail, no partial, no adds.
//
// ## 13. Exits
// Hard stop: StopMode AvwapSigma: AVWAP - StopSigmaLong x sigma at the trigger bar (short: AVWAP + StopSigmaShort x sigma); VahMinusW: VAH - StopVahFracLong x W (short: VAL + StopVahFracShort x W);
// widened to optionalCostFloor(1) ticks from the planned entry when shorter; GX EntryProvided.
// Target: GX SingleTarget, FinalTargetUnit Points, FinalTargetValue = |target - planned entry| with target VAH + TargetWLong x W (short: VAL - TargetWShort x W); no-target skip when it is not beyond the entry.
// Time exit: flat by 15:55 ET (GxConfig.SessionExit = FlatBy, FlatByHHMM = -1 = RTH close - 5 min, early-close aware; TimeStopBars / TimeStopMinutes / MaxHoldDays 0). No overnight hold.
// Invalidation: after the fill, GxInvalidate on a 5-minute close back inside the edge - delta. Before the fill: the same close, EntryValidUntilHHMM or a gate cancels the pending stop (exitDisarm).
//
// ## 14. Regimes
// Suitable: balanced composites that break with directional value migration and pull back to the breakout cohort's cost.
// Unsuitable: breaks that fail straight back into value; roll-window days; tier-1 news windows.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "AV").
// Engines enabled: F-COMP (DevelopingSource Own, OwnProfileWindow Rth, Composite(1, CompositeSessions), IsBalanced, crossesRoll), F-PROF (ValueMigrationScore), F-SESS, M-MTF (HtfStreams = Data2),
// PRICEACTION (Data2 5-minute pivots, layer 0, HL / LH labels), M-EVENT (T1 -2/+10), embedded GX.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10 (no flatten), PriceActionConfig.enabled = true with dataStream = 2. They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; the 5-minute bar is read only once closed (HtfClosedBar) and pivots only after PRICEACTION commits that bar.
// Repaint: Not applicable (closed bars only; pivots are immutable once confirmed).
// Survivorship: Not applicable
// Rolls: no entry on a roll-window day (IsRollWindow(day) || rollOn(1)); a composite across a splice gives no setup (composite-crosses-roll); continuous unadjusted data.
// Data quality: the AVWAP sums, the setup state and the locked trigger live in member variables, never deep Bars[k] reads; a zero-volume 5-minute bar counts with volume 1.
// Other: the M-AVWAP Breakout anchor is a PA break-of-structure event, not a composite-edge break (example 28 pitfall), so the host accumulates its own AVWAP.
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core is fixed; the registered sweep is ZoneSigmaLong / ZoneSigmaShort {0.25, 0.5} (2 cells); StopMode VahMinusW is a catalogue variant.
//
// Input: Side
// Purpose: direction filter (spec 16 section 4 steps 2 and 10).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: a break on a blocked side is ignored: it does not anchor and does not use the day, so a later break on the allowed side can still anchor; a Side change while a setup is live logs side-off at the arm.
// Interactions: the one attempt per day is shared by both sides; the context V-score selects the candidate side(s).
// Fixed or research-tuned: fixed
//
// Input: StopMode
// Purpose: the initial stop rule (spec 16 section 5; catalogue AV-11 two stops, locked section 14 item 4).
// Default: AvwapSigma
// Units: enum EAv11Stop { AvwapSigma, VahMinusW }
// Range: AvwapSigma, VahMinusW
// Effect: AvwapSigma: AVWAP -/+ StopSigma x sigma at the trigger bar; VahMinusW: VAH - StopVahFracLong x W (short: VAL + StopVahFracShort x W). Both are widened to the cost floor.
// Interactions: StopSigmaLong / StopSigmaShort apply in AvwapSigma, StopVahFracLong / StopVahFracShort in VahMinusW.
// Fixed or research-tuned: research variant (catalogue AV-11)
//
// Input: CompositeSessions
// Purpose: the composite length (spec 16 section 4 step 1; PS-01).
// Default: 3
// Units: completed Own RTH sessions
// Range: 3 or 5 (any other value is invalid: an Error line, no trades this run)
// Effect: Composite(1, n), IsBalanced(1, n, BalanceOverlap) and ValueMigrationScore(1, n, 0.10, 20, false) all use n; fewer than max(2, n) completed profiles = not-balanced.
// Interactions: MinVScoreLong / MinVScoreShort may not exceed it (ValueMigrationScore returns -n..+n).
// Fixed or research-tuned: fixed (PS-01)
//
// Input: BalanceOverlap
// Purpose: the IsBalanced value-area overlap (spec 16 section 4 step 1; PS-01 balance overlap).
// Default: 0.6
// Units: fraction of the narrower value area, 0 to 1 (1 = 100%)
// Range: greater than 0 and at most 1 (outside is invalid: an Error line, no trades this run)
// Effect: a day whose composite sessions overlap less than this is not balanced (not-balanced) and gives no setup.
// Interactions: CompositeSessions.
// Fixed or research-tuned: fixed (PS-01)
//
// Input: MinVScoreLong
// Purpose: the long context V-score threshold (spec 16 section 4 step 1; locked section 14 item 2).
// Default: 1
// Units: V-score points
// Range: 0 to CompositeSessions (outside is invalid: an Error line, no trades this run)
// Effect: the day is a long candidate only when ValueMigrationScore >= MinVScoreLong; a long break on a day that fails it is ignored with a v-score skip.
// Interactions: CompositeSessions bounds it.
// Fixed or research-tuned: fixed (PS-01)
//
// Input: MinVScoreShort
// Purpose: the short context V-score threshold (spec 16 section 5a).
// Default: 1
// Units: V-score points
// Range: 0 to CompositeSessions (outside is invalid: an Error line, no trades this run)
// Effect: the day is a short candidate only when ValueMigrationScore <= -MinVScoreShort; a short break on a day that fails it is ignored with a v-score skip.
// Interactions: CompositeSessions bounds it.
// Fixed or research-tuned: fixed (PS-01)
//
// Input: AcceptClosesLong
// Purpose: the long acceptance count (spec 16 section 4 step 3; locked section 14 item 1).
// Default: 2
// Units: consecutive closed 5-minute closes
// Range: 1 or more (0 or less is invalid: an Error line, no trades this run)
// Effect: the break is accepted after this many consecutive closes > VAH + delta (the break close counts as the first); a close inside +/- delta before acceptance resets the count and keeps the anchor; a close < VAH - delta ends the setup (setup-failed).
// Interactions: the touch is searched from the acceptance bar on.
// Fixed or research-tuned: fixed (PS-01)
//
// Input: AcceptClosesShort
// Purpose: the short acceptance count (spec 16 section 5a).
// Default: 2
// Units: consecutive closed 5-minute closes
// Range: 1 or more (0 or less is invalid: an Error line, no trades this run)
// Effect: the break is accepted after this many consecutive closes < VAL - delta; a close inside +/- delta resets the count; a close > VAL + delta ends the setup (setup-failed).
// Interactions: the touch is searched from the acceptance bar on.
// Fixed or research-tuned: fixed (PS-01)
//
// Input: DeltaMinTicksLong
// Purpose: the long delta floor (spec 16 section 4 step 2; catalogue 2.1, locked section 14 item 3).
// Default: 2
// Units: ticks
// Range: 0 or more (negative is invalid: an Error line, no trades this run)
// Effect: delta = max(DeltaMinTicksLong x tick, DeltaAtrLong x ATR5), recomputed on each closed 5-minute bar; it sets the break, acceptance and invalidation levels.
// Interactions: DeltaAtrLong.
// Fixed or research-tuned: fixed (catalogue 2.1)
//
// Input: DeltaMinTicksShort
// Purpose: the short delta floor (spec 16 section 5a).
// Default: 2
// Units: ticks
// Range: 0 or more (negative is invalid: an Error line, no trades this run)
// Effect: delta = max(DeltaMinTicksShort x tick, DeltaAtrShort x ATR5), recomputed on each closed 5-minute bar.
// Interactions: DeltaAtrShort.
// Fixed or research-tuned: fixed (catalogue 2.1)
//
// Input: DeltaAtrLong
// Purpose: the long delta ATR term (spec 16 section 4 step 2).
// Default: 0.10
// Units: multiple of ATR5 (the mean of the last 14 closed 5-minute true ranges)
// Range: 0 or more (negative is invalid: an Error line, no trades this run)
// Effect: delta = max(DeltaMinTicksLong x tick, DeltaAtrLong x ATR5); 0 leaves only the tick floor.
// Interactions: DeltaMinTicksLong; ATR5 is 0 until 15 closed 5-minute bars exist.
// Fixed or research-tuned: fixed (catalogue 2.1)
//
// Input: DeltaAtrShort
// Purpose: the short delta ATR term (spec 16 section 5a).
// Default: 0.10
// Units: multiple of ATR5
// Range: 0 or more (negative is invalid: an Error line, no trades this run)
// Effect: delta = max(DeltaMinTicksShort x tick, DeltaAtrShort x ATR5).
// Interactions: DeltaMinTicksShort.
// Fixed or research-tuned: fixed (catalogue 2.1)
//
// Input: ZoneSigmaLong
// Purpose: the long pullback zone around the AVWAP (spec 16 section 4 step 5).
// Default: 0.25
// Units: multiple of the volume-weighted sigma
// Range: greater than 0 (0 or less is invalid: an Error line, no trades this run)
// Effect: a closed 5-minute bar from the acceptance bar on with low <= AVWAP + ZoneSigmaLong x sigma and high >= AVWAP - ZoneSigmaLong x sigma marks the touch.
// Interactions: the HL trigger is searched only after the touch.
// Fixed or research-tuned: research-tuned (sweep axis {0.25, 0.5})
//
// Input: ZoneSigmaShort
// Purpose: the short pullback zone around the AVWAP (spec 16 section 5a).
// Default: 0.25
// Units: multiple of the volume-weighted sigma
// Range: greater than 0 (0 or less is invalid: an Error line, no trades this run)
// Effect: a closed 5-minute bar with low <= AVWAP + ZoneSigmaShort x sigma and high >= AVWAP - ZoneSigmaShort x sigma marks the touch.
// Interactions: the LH trigger is searched only after the touch.
// Fixed or research-tuned: research-tuned (sweep axis {0.25, 0.5})
//
// Input: StopSigmaLong
// Purpose: the long AvwapSigma stop distance (spec 16 section 5).
// Default: 1.0
// Units: multiple of the volume-weighted sigma
// Range: greater than 0 (0 or less is invalid: an Error line, no trades this run)
// Effect: stop = AVWAP - StopSigmaLong x sigma at the trigger bar, widened to the cost floor from the planned entry.
// Interactions: used only when StopMode = AvwapSigma.
// Fixed or research-tuned: fixed (catalogue AV-11)
//
// Input: StopSigmaShort
// Purpose: the short AvwapSigma stop distance (spec 16 section 5a).
// Default: 1.0
// Units: multiple of the volume-weighted sigma
// Range: greater than 0 (0 or less is invalid: an Error line, no trades this run)
// Effect: stop = AVWAP + StopSigmaShort x sigma at the trigger bar, widened to the cost floor.
// Interactions: used only when StopMode = AvwapSigma.
// Fixed or research-tuned: fixed (catalogue AV-11)
//
// Input: StopVahFracLong
// Purpose: the long VahMinusW stop (spec 16 section 5).
// Default: 0.25
// Units: multiple of W (composite VAH - VAL)
// Range: 0 or more (negative is invalid: an Error line, no trades this run)
// Effect: stop = VAH - StopVahFracLong x W, widened to the cost floor.
// Interactions: used only when StopMode = VahMinusW.
// Fixed or research-tuned: research variant
//
// Input: StopVahFracShort
// Purpose: the short VahMinusW stop (spec 16 section 5a).
// Default: 0.25
// Units: multiple of W
// Range: 0 or more (negative is invalid: an Error line, no trades this run)
// Effect: stop = VAL + StopVahFracShort x W, widened to the cost floor.
// Interactions: used only when StopMode = VahMinusW.
// Fixed or research-tuned: research variant
//
// Input: TargetWLong
// Purpose: the long single target (spec 16 section 5; PS-01 T1, locked section 14 item 5).
// Default: 1.0
// Units: multiple of W beyond VAH
// Range: greater than 0 (0 or less is invalid: an Error line, no trades this run)
// Effect: target = VAH + TargetWLong x W for the whole position (GX FinalTargetUnit Points = |target - planned entry|); a target not above the planned entry skips (no-target) and uses the attempt.
// Interactions: W from the day's composite.
// Fixed or research-tuned: fixed (PS-01 T1)
//
// Input: TargetWShort
// Purpose: the short single target (spec 16 section 5a).
// Default: 1.0
// Units: multiple of W beyond VAL
// Range: greater than 0 (0 or less is invalid: an Error line, no trades this run)
// Effect: target = VAL - TargetWShort x W for the whole position; a target not below the planned entry skips (no-target) and uses the attempt.
// Interactions: W from the day's composite.
// Fixed or research-tuned: fixed (PS-01 T1)
//
// Input: EntryValidUntilHHMM
// Purpose: the time an unfilled entry stop is cancelled (spec 16 section 5 pending lifecycle; locked section 14 item 7).
// Default: 1430
// Units: ET clock, HHMM
// Range: a valid HHMM with 0945 < value <= 1530 (otherwise invalid: an Error line, no trades this run)
// Effect: a pending stop is cancelled (expired, exitDisarm) on the first closed 5-minute bar whose ET close time is after this time.
// Interactions: WindowEndHHMM bounds the trigger itself.
// Fixed or research-tuned: fixed
//
// Input: WindowStartHHMM
// Purpose: the break window start (spec 16 section 4 step 2; example 28).
// Default: 945
// Units: ET clock, HHMM (the 5-minute bar close time)
// Range: a valid HHMM with 0930 <= value < 1430 and value < WindowEndHHMM (otherwise invalid: an Error line, no trades this run)
// Effect: a break close before this time does not anchor.
// Interactions: WindowEndHHMM.
// Fixed or research-tuned: fixed (example 28)
//
// Input: WindowEndHHMM
// Purpose: the break and trigger window end (spec 16 section 4 steps 2 and 6; example 28).
// Default: 1430
// Units: ET clock, HHMM (the 5-minute bar close time, inclusive)
// Range: a valid HHMM with 0945 < value <= 1530 and value > WindowStartHHMM (otherwise invalid: an Error line, no trades this run)
// Effect: a break close or an HL confirmation after this time does not anchor or arm; a live setup with no trigger by then ends (expired).
// Interactions: EntryValidUntilHHMM cancels a stop already pending.
// Fixed or research-tuned: fixed (example 28)
//
// Input: NewsExitMinutes
// Purpose: pre-release exit and entry gate before a tier-1 event (spec 16 section 7).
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
// Effect: an entry order is not sent when its fill bar (the next bar) would end at or after the cutoff minus N minutes (cutoff skip; a pending stop is cancelled).
// Interactions: the flat-by cutoff (GX FlatBy, early-close aware); the 14:30 ET entry end comes first on a normal day.
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview section 7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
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
// catalogue-default: judge this file by its catalogue kill (no better than the HL-anywhere version, PS-01, on the same accepted-break cohort), catalogue section 2.3. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/Av11Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified.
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
// journalArm name: AV11LE / AV11SE.
// logSignal tag: AV-11
// Skip / flatten lines: AV-11 CFG / CTX / ANCHOR / ACCEPT / TOUCH / SIGNAL / ARM / INVALIDATE / EXIT, and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the skip lines). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together, also rename the internal _Av11Rules, _Av11Avwap, _Av11Setup, EAv11PivotLabel and EAv11Step.
// The pure rules (_Av11Rules, _Av11Avwap, _Av11Setup) compile off-MC under AV11_OFFMC for tests/Av11Tests; the strategy class is behind #if !AV11_OFFMC.
// The worked example class was _Ex28BreakAvwapPullback. No sandbox file derives from this class.
// IOG is disabled.


using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>AV-11 pivot label, mapped from EPivotLabel by the strategy (keeps the rules MultiCharts-free).</summary>
	internal enum EAv11PivotLabel { HL, LH, Other }

	/// <summary>What one closed 5-minute bar did to the AV-11 setup (spec 16 section 4 steps 2-7). Several flags may be set on one bar.</summary>
	[Flags]
	internal enum EAv11Step { None = 0, Anchor = 1, Accept = 2, Touch = 4, Failed = 8, Reset = 16, BlockedSide = 32, VScore = 64 }

	/// <summary>AV-11 rules that do not touch MultiCharts (spec 16 sections 4, 5, 5a, 8). tests/Av11Tests compiles this file with AV11_OFFMC.</summary>
	internal static class _Av11Rules
	{
		/// <summary>Section 4 step 2 (locked section 14 item 3): delta = max(minTicks x tick, atrMult x ATR5); a missing ATR5 (0 or NaN) leaves the tick floor.</summary>
		public static double Delta(double tick, double atr5, int minTicks, double atrMult)
		{
			double floor = Math.Max(0, minTicks) * tick;
			if (double.IsNaN(atr5) || !(atr5 > 0) || !(atrMult > 0)) return floor;
			return Math.Max(floor, atrMult * atr5);
		}

		/// <summary>One true range: max(high - low, |high - prevClose|, |low - prevClose|).</summary>
		public static double TrueRange(double high, double low, double prevClose)
		{
			return Math.Max(high - low, Math.Max(Math.Abs(high - prevClose), Math.Abs(low - prevClose)));
		}

		/// <summary>Section 4 step 1 (locked section 14 item 2): the day's context. Returns null when at least one side is a candidate, else the skip key
		/// (no-composite, composite-crosses-roll, not-balanced, v-score). longOk / shortOk name the candidate sides.</summary>
		public static string Context(bool hasComp, bool crossesRoll, double w, bool balanced, int vScore, int minVLong, int minVShort, out bool longOk, out bool shortOk)
		{
			longOk = shortOk = false;
			if (!hasComp) return "no-composite";
			if (crossesRoll) return "composite-crosses-roll";
			if (double.IsNaN(w) || !(w > 0) || !balanced) return "not-balanced";
			longOk = vScore >= minVLong;
			shortOk = vScore <= -minVShort;
			return longOk || shortOk ? null : "v-score";
		}

		/// <summary>The ET close time is in [start, end], both inclusive (spec 16 section 4 steps 2 and 6).</summary>
		public static bool InWindow(TimeSpan closeEt, int startHhmm, int endHhmm) { return closeEt >= Hhmm(startHhmm) && closeEt <= Hhmm(endHhmm); }

		/// <summary>A close beyond the edge + delta: long close &gt; VAH + delta, short close &lt; VAL - delta (break and acceptance).</summary>
		public static bool Beyond(int side, double close, double vah, double val, double delta)
		{
			if (double.IsNaN(close)) return false;
			return side > 0 ? close > vah + delta : side < 0 && close < val - delta;
		}

		/// <summary>A close back inside the edge - delta: long close &lt; VAH - delta, short close &gt; VAL + delta (setup-failed before the fill, GxInvalidate after it).</summary>
		public static bool Failed(int side, double close, double vah, double val, double delta)
		{
			if (double.IsNaN(close)) return false;
			return side > 0 ? close < vah - delta : side < 0 && close > val + delta;
		}

		/// <summary>Section 4 step 3 (PS-01 AcceptStep): a close beyond the edge + delta adds one; any other close resets the count to 0.</summary>
		public static int AcceptStep(int count, int side, double close, double vah, double val, double delta)
		{
			return Beyond(side, close, vah, val, delta) ? count + 1 : 0;
		}

		/// <summary>Section 3 / 4 step 4: the 5-minute typical price (H + L + C) / 3.</summary>
		public static double Typical(double high, double low, double close) { return (high + low + close) / 3.0; }
		/// <summary>Section 4 step 4: v = max(1, volume), so a zero-volume bar still counts once (NaN counts as 1).</summary>
		public static double Weight(double volume) { return double.IsNaN(volume) ? 1.0 : Math.Max(1.0, volume); }

		/// <summary>Section 4 step 5: the bar trades into AVWAP +/- zone x sigma (low &lt;= AVWAP + z sigma and high &gt;= AVWAP - z sigma).</summary>
		public static bool Touches(double high, double low, double avwap, double sigma, double zone)
		{
			if (double.IsNaN(avwap) || double.IsNaN(sigma)) return false;
			double band = zone * sigma;
			return low <= avwap + band && high >= avwap - band;
		}

		/// <summary>Section 4 step 6: long needs a layer-0 pivot low labelled HL, short a pivot high labelled LH.</summary>
		public static bool PivotMatches(int side, bool isHigh, EAv11PivotLabel label)
		{
			return side > 0 ? !isHigh && label == EAv11PivotLabel.HL : side < 0 && isHigh && label == EAv11PivotLabel.LH;
		}

		/// <summary>Section 4 step 6 / locked section 14 item 6: buy-stop 1 tick above the confirming bar's high (short: sell-stop 1 tick below its low).</summary>
		public static double Trigger(int side, double high, double low, double tick) { return side > 0 ? high + tick : low - tick; }

		/// <summary>Section 5 (locked section 14 item 4): the structural stop. AvwapSigma (vahMode false): AVWAP -/+ stopSigma x sigma; VahMinusW (vahMode true):
		/// VAH - frac x W (short: VAL + frac x W).</summary>
		public static double Stop(int side, bool vahMode, double avwap, double sigma, double stopSigma, double vah, double val, double w, double frac)
		{
			if (vahMode) return side > 0 ? vah - frac * w : val + frac * w;
			return side > 0 ? avwap - stopSigma * sigma : avwap + stopSigma * sigma;
		}

		/// <summary>The cost floor: the stop at least floorDist from the planned entry (long min, short max); 0 leaves the stop unchanged.</summary>
		public static double Widen(int side, double entry, double stop, double floorDist)
		{
			if (!(floorDist > 0)) return stop;
			return side > 0 ? Math.Min(stop, entry - floorDist) : Math.Max(stop, entry + floorDist);
		}

		/// <summary>The stop sits on the protective side of the planned entry.</summary>
		/// <summary>GX spec rev 1.3 §4.14.4 step 4: the stop is at least 1 tick beyond the planned entry; tick-relative tolerance 1e-6 x tick, exact on grid prices for any tick size.</summary>
		public static bool StopOk(int side, double entry, double stop, double tick)
		{
			if (double.IsNaN(entry) || double.IsNaN(stop)) return false;
			double tol = 1e-6 * tick;
			return side > 0 ? stop <= entry - tick + tol : side < 0 && stop >= entry + tick - tol;
		}
		public static bool StopValid(int side, double entry, double stop)
		{
			if (double.IsNaN(entry) || double.IsNaN(stop)) return false;
			return side > 0 ? stop < entry : stop > entry;
		}

		/// <summary>Section 5 (locked section 14 item 5): the single target VAH + tw x W (short: VAL - tw x W).</summary>
		public static double Target(int side, double vah, double val, double w, double targetW) { return side > 0 ? vah + targetW * w : val - targetW * w; }
		/// <summary>Section 5: the target must be beyond the planned entry (long above, short below), else no-target.</summary>
		public static bool TargetOk(int side, double target, double entry)
		{
			if (double.IsNaN(target) || double.IsNaN(entry)) return false;
			return side > 0 ? target > entry : target < entry;
		}

		/// <summary>Section 5 pending lifecycle (locked section 14 item 7): the 5-minute close time passes EntryValidUntilHHMM.</summary>
		public static bool Expired(TimeSpan closeEt, int validUntilHhmm) { return closeEt > Hhmm(validUntilHhmm); }

		/// <summary>Section 9: an INVALIDATE close is labelled FAILED-BREAK; other GX reasons pass through.</summary>
		public static string ExitLabel(string gxReason) { return gxReason == "INVALIDATE" ? "FAILED-BREAK" : gxReason; }

		public static TimeSpan Hhmm(int hhmm) { return new TimeSpan(hhmm / 100, hhmm % 100, 0); }
		public static bool ValidHhmm(int hhmm) { return hhmm >= 0 && hhmm <= 2359 && hhmm % 100 < 60; }

		/// <summary>StartCalc validation of the strategy inputs (spec 16 section 8.1 ranges). Empty when every input is valid.</summary>
		public static List<string> InputProblems(int compositeSessions, double balanceOverlap, int minVLong, int minVShort, int acceptLong, int acceptShort,
			int deltaTicksLong, int deltaTicksShort, double deltaAtrLong, double deltaAtrShort, double zoneLong, double zoneShort, double stopSigmaLong, double stopSigmaShort,
			double stopFracLong, double stopFracShort, double targetWLong, double targetWShort, int validUntil, int windowStart, int windowEnd, int newsExitMinutes, int noEntryMinutes)
		{
			var bad = new List<string>();
			if (compositeSessions != 3 && compositeSessions != 5) bad.Add("CompositeSessions(" + compositeSessions + ") must be 3 or 5");
			if (double.IsNaN(balanceOverlap) || !(balanceOverlap > 0) || balanceOverlap > 1) bad.Add("BalanceOverlap(" + Num(balanceOverlap) + ") must be in (0, 1]");
			if (minVLong < 0 || minVLong > compositeSessions) bad.Add("MinVScoreLong(" + minVLong + ") must be 0 to CompositeSessions(" + compositeSessions + ")");
			if (minVShort < 0 || minVShort > compositeSessions) bad.Add("MinVScoreShort(" + minVShort + ") must be 0 to CompositeSessions(" + compositeSessions + ")");
			if (acceptLong < 1) bad.Add("AcceptClosesLong(" + acceptLong + ") must be >= 1");
			if (acceptShort < 1) bad.Add("AcceptClosesShort(" + acceptShort + ") must be >= 1");
			if (deltaTicksLong < 0) bad.Add("DeltaMinTicksLong(" + deltaTicksLong + ") must be >= 0");
			if (deltaTicksShort < 0) bad.Add("DeltaMinTicksShort(" + deltaTicksShort + ") must be >= 0");
			if (double.IsNaN(deltaAtrLong) || deltaAtrLong < 0) bad.Add("DeltaAtrLong(" + Num(deltaAtrLong) + ") must be >= 0");
			if (double.IsNaN(deltaAtrShort) || deltaAtrShort < 0) bad.Add("DeltaAtrShort(" + Num(deltaAtrShort) + ") must be >= 0");
			if (double.IsNaN(zoneLong) || !(zoneLong > 0)) bad.Add("ZoneSigmaLong(" + Num(zoneLong) + ") must be > 0");
			if (double.IsNaN(zoneShort) || !(zoneShort > 0)) bad.Add("ZoneSigmaShort(" + Num(zoneShort) + ") must be > 0");
			if (double.IsNaN(stopSigmaLong) || !(stopSigmaLong > 0)) bad.Add("StopSigmaLong(" + Num(stopSigmaLong) + ") must be > 0");
			if (double.IsNaN(stopSigmaShort) || !(stopSigmaShort > 0)) bad.Add("StopSigmaShort(" + Num(stopSigmaShort) + ") must be > 0");
			if (double.IsNaN(stopFracLong) || stopFracLong < 0) bad.Add("StopVahFracLong(" + Num(stopFracLong) + ") must be >= 0");
			if (double.IsNaN(stopFracShort) || stopFracShort < 0) bad.Add("StopVahFracShort(" + Num(stopFracShort) + ") must be >= 0");
			if (double.IsNaN(targetWLong) || !(targetWLong > 0)) bad.Add("TargetWLong(" + Num(targetWLong) + ") must be > 0");
			if (double.IsNaN(targetWShort) || !(targetWShort > 0)) bad.Add("TargetWShort(" + Num(targetWShort) + ") must be > 0");
			if (!ValidHhmm(validUntil) || validUntil <= 945 || validUntil > 1530) bad.Add("EntryValidUntilHHMM(" + validUntil + ") must be a valid HHMM in (0945, 1530]");
			if (!ValidHhmm(windowStart) || windowStart < 930 || windowStart >= 1430) bad.Add("WindowStartHHMM(" + windowStart + ") must be a valid HHMM in [0930, 1430)");
			if (!ValidHhmm(windowEnd) || windowEnd <= 945 || windowEnd > 1530) bad.Add("WindowEndHHMM(" + windowEnd + ") must be a valid HHMM in (0945, 1530]");
			else if (ValidHhmm(windowStart) && windowStart >= windowEnd) bad.Add("WindowStartHHMM(" + windowStart + ") must be before WindowEndHHMM(" + windowEnd + ")");
			if (newsExitMinutes < 0 || newsExitMinutes > 120) bad.Add("NewsExitMinutes(" + newsExitMinutes + ") must be 0 to 120");
			if (noEntryMinutes < 0) bad.Add("NoEntryMinutesBeforeFlat(" + noEntryMinutes + ") must be >= 0");
			return bad;
		}

		public static string Num(double v)
		{
			if (double.IsNaN(v)) return "NaN";
			if (double.IsInfinity(v)) return v > 0 ? "+inf" : "-inf";
			return Math.Round(v, 6).ToString("0.######", CultureInfo.InvariantCulture);
		}
	}

	/// <summary>Section 3 / 4 step 4: the AVWAP and volume-weighted sigma accumulated from the anchor bar (the anchor bar included) on 5-minute typical price,
	/// v = max(1, volume): AVWAP = sum(tp v) / sum(v), sigma = sqrt(max(0, sum(tp^2 v) / sum(v) - AVWAP^2)).</summary>
	internal sealed class _Av11Avwap
	{
		public double Spv { get; private set; }
		public double Sp2v { get; private set; }
		public double Sv { get; private set; }
		public int Bars { get; private set; }

		public void Reset() { Spv = Sp2v = Sv = 0; Bars = 0; }

		public void Add(double high, double low, double close, double volume)
		{
			double tp = _Av11Rules.Typical(high, low, close), v = _Av11Rules.Weight(volume);
			Spv += tp * v; Sp2v += tp * tp * v; Sv += v; Bars++;
		}

		public double Value { get { return Sv > 0 ? Spv / Sv : double.NaN; } }
		public double Sigma
		{
			get
			{
				if (!(Sv > 0)) return double.NaN;
				double av = Spv / Sv;
				return Math.Sqrt(Math.Max(0, Sp2v / Sv - av * av));
			}
		}
	}

	/// <summary>The day's AV-11 setup (spec 16 section 4 steps 2-7, section 5 attempts): anchor, acceptance, touch, the locked trigger and the one attempt.
	/// Step runs once per new closed 5-minute bar while no trigger is locked; the host runs the pivot trigger, the gates and the pending stop.</summary>
	internal sealed class _Av11Setup
	{
		public readonly _Av11Avwap Avwap = new _Av11Avwap();
		public DateTime Day { get; private set; }
		public int Side { get; private set; }
		public bool Anchored { get; private set; }
		public int AcceptCount { get; private set; }
		public bool Accepted { get; private set; }
		public bool Touched { get; private set; }
		/// <summary>The setup failed (a close back inside the edge - delta before the fill): no more setups today.</summary>
		public bool IsFailed { get; private set; }
		/// <summary>The setup ended without a trigger (the window closed): no more setups today.</summary>
		public bool Ended { get; private set; }
		public bool Locked { get; private set; }
		public bool Used { get; private set; }
		public bool Pending { get; private set; }
		public double Trigger { get; private set; }
		public double Stop { get; private set; }
		public double Target { get; private set; }
		public double LockAvwap { get; private set; }
		public double LockSigma { get; private set; }
		public DateTime AnchorTime { get; private set; }

		public _Av11Setup() { Reset(); }

		public void Reset()
		{
			Day = DateTime.MinValue; Avwap.Reset();
			Side = 0; Anchored = Accepted = Touched = IsFailed = Ended = Locked = Used = Pending = false; AcceptCount = 0;
			Trigger = Stop = Target = LockAvwap = LockSigma = double.NaN; AnchorTime = DateTime.MinValue;
		}

		/// <summary>A new trading day starts a fresh setup; true when the day changed.</summary>
		public bool Roll(DateTime day)
		{
			if (day == Day) return false;
			Reset(); Day = day;
			return true;
		}

		/// <summary>The setup is still searching (not failed, ended, locked or used).</summary>
		public bool Live { get { return !IsFailed && !Ended && !Locked && !Used; } }

		/// <summary>One closed 5-minute bar while the setup is live. Before the anchor: the first close beyond the edge + delta in the window on an allowed
		/// candidate side anchors (the anchor bar is in the AVWAP and counts as the first acceptance close); a break on a blocked side is ignored (BlockedSide) and
		/// one on a side the V-score rejects is ignored (VScore), neither uses the day. After the anchor: the AVWAP accumulates; a close back inside the edge - delta
		/// fails the setup; before acceptance a close beyond adds one and a close inside +/- delta resets the count (anchor kept); from the acceptance bar on, a bar
		/// that trades into AVWAP +/- zone x sigma marks the touch.</summary>
		public EAv11Step Step(DateTime closeTime, TimeSpan closeEt, double high, double low, double close, double volume, double vah, double val, double deltaLong, double deltaShort,
			bool ctxLong, bool ctxShort, bool allowLong, bool allowShort, int windowStart, int windowEnd, int acceptLong, int acceptShort, double zoneLong, double zoneShort)
		{
			if (!Live) return EAv11Step.None;
			EAv11Step r = EAv11Step.None;
			if (!Anchored)
			{
				if (!_Av11Rules.InWindow(closeEt, windowStart, windowEnd)) return r;
				int side = _Av11Rules.Beyond(+1, close, vah, val, deltaLong) ? +1 : _Av11Rules.Beyond(-1, close, vah, val, deltaShort) ? -1 : 0;
				if (side == 0) return r;
				if (side > 0 ? !allowLong : !allowShort) return EAv11Step.BlockedSide;
				if (side > 0 ? !ctxLong : !ctxShort) return EAv11Step.VScore;
				Side = side; Anchored = true; AnchorTime = closeTime; AcceptCount = 1;
				Avwap.Add(high, low, close, volume);
				r |= EAv11Step.Anchor;
				if (AcceptCount >= (side > 0 ? acceptLong : acceptShort)) { Accepted = true; r |= EAv11Step.Accept; }
			}
			else
			{
				Avwap.Add(high, low, close, volume);
				double d = Side > 0 ? deltaLong : deltaShort;
				if (_Av11Rules.Failed(Side, close, vah, val, d)) { IsFailed = true; return r | EAv11Step.Failed; }
				if (!Accepted)
				{
					AcceptCount = _Av11Rules.AcceptStep(AcceptCount, Side, close, vah, val, d);
					if (AcceptCount == 0) r |= EAv11Step.Reset;
					else if (AcceptCount >= (Side > 0 ? acceptLong : acceptShort)) { Accepted = true; r |= EAv11Step.Accept; }
				}
			}
			if (Accepted && !Touched && _Av11Rules.Touches(high, low, Avwap.Value, Avwap.Sigma, Side > 0 ? zoneLong : zoneShort)) { Touched = true; r |= EAv11Step.Touch; }
			return r;
		}

		/// <summary>A live setup whose window closed without a trigger ends for the day.</summary>
		public void End() { Ended = true; }
		/// <summary>The setup failed outside Step (a pending stop invalidated by a close back inside the edge - delta).</summary>
		public void Fail() { IsFailed = true; Pending = false; Used = true; }

		/// <summary>Locks the first qualifying HL (short: LH) with its trigger, stop, target and the AVWAP / sigma of the trigger bar.</summary>
		public void Lock(double trigger, double stop, double target, double avwap, double sigma)
		{
			Locked = true; Trigger = trigger; Stop = stop; Target = target; LockAvwap = avwap; LockSigma = sigma;
		}

		/// <summary>Arms the stop entry: the attempt is used here.</summary>
		public void Arm() { Used = true; Pending = true; }
		/// <summary>Uses the attempt without a resting stop (size-0, a gate, no-target or a rejected plan at the arm).</summary>
		public void Spend() { Used = true; Pending = false; }
		/// <summary>Cancels the pending stop (expiry, invalidation, a gate, size-0, fill-bar stop-out). The attempt stays used.</summary>
		public void Cancel() { Pending = false; Used = true; }
		/// <summary>The pending stop filled.</summary>
		public void Filled() { Pending = false; Used = true; }
	}
}

#if !AV11_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _AV_11_BreakAvwapPullback : _VolumeProfileFuturesBase
	{
		// Spec 16 section 8.1: typed nested enums.
		public enum ESide { Both, LongOnly, ShortOnly }          // default Both
		public enum EAv11Stop { AvwapSigma, VahMinusW }          // default AvwapSigma (locked, Ettienne 2026-12-27)

		private const string ID = "AV-11";
		private const string RulesVersion = "spec16-rev1.2";

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public ESide Side { get; set; }
		[Input] public EAv11Stop StopMode { get; set; }
		[Input] public int CompositeSessions { get; set; }
		[Input] public double BalanceOverlap { get; set; }
		[Input] public int MinVScoreLong { get; set; }
		[Input] public int MinVScoreShort { get; set; }
		[Input] public int AcceptClosesLong { get; set; }
		[Input] public int AcceptClosesShort { get; set; }
		[Input] public int DeltaMinTicksLong { get; set; }
		[Input] public int DeltaMinTicksShort { get; set; }
		[Input] public double DeltaAtrLong { get; set; }
		[Input] public double DeltaAtrShort { get; set; }
		[Input] public double ZoneSigmaLong { get; set; }
		[Input] public double ZoneSigmaShort { get; set; }
		[Input] public double StopSigmaLong { get; set; }
		[Input] public double StopSigmaShort { get; set; }
		[Input] public double StopVahFracLong { get; set; }
		[Input] public double StopVahFracShort { get; set; }
		[Input] public double TargetWLong { get; set; }
		[Input] public double TargetWShort { get; set; }
		[Input] public int EntryValidUntilHHMM { get; set; }
		[Input] public int WindowStartHHMM { get; set; }
		[Input] public int WindowEndHHMM { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		public _AV_11_BreakAvwapPullback(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Side = ESide.Both; StopMode = EAv11Stop.AvwapSigma; CompositeSessions = 3; BalanceOverlap = 0.6;
			MinVScoreLong = 1; MinVScoreShort = 1;
			AcceptClosesLong = 2; AcceptClosesShort = 2;
			DeltaMinTicksLong = 2; DeltaMinTicksShort = 2;
			DeltaAtrLong = 0.10; DeltaAtrShort = 0.10;
			ZoneSigmaLong = 0.25; ZoneSigmaShort = 0.25;
			StopSigmaLong = 1.0; StopSigmaShort = 1.0;
			StopVahFracLong = 0.25; StopVahFracShort = 0.25;
			TargetWLong = 1.0; TargetWShort = 1.0;
			EntryValidUntilHHMM = 1430; WindowStartHHMM = 945; WindowEndHHMM = 1430;
			NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "AV"; } }

		private IOrderPriced m_leStp, m_seStp;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_invalid, m_cfgLogged, m_floorResolved;
		private int m_floorTicks;
		private readonly _Av11Setup m_st = new _Av11Setup();

		// The day's context (section 4 step 1).
		private bool m_ctxLong, m_ctxShort;
		private double m_vah = double.NaN, m_val = double.NaN, m_w = double.NaN;

		// The last closed 5-minute bar (one detection per Data1 bar) and its delta.
		private DateTime m_last5 = DateTime.MinValue, m_paSeen = DateTime.MinValue;
		private TimeSpan m_et5;
		private double m_h5 = double.NaN, m_l5 = double.NaN, m_c5 = double.NaN, m_atr5, m_dL, m_dS;
		private double m_sigHigh = double.NaN, m_sigLow = double.NaN;

		// Pending stop entry (spec 16 section 5).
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
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   // Composite(1, n) merges completed Own RTH profiles
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			PriceActionConfig.enabled = true;               // Futures preset applied by the base
			PriceActionConfig.dataStream = 2;               // 5-minute pivots (spec 16 section 2)
			GxOrderPrefix = "AV11"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650, I1)
			m_leStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "AV11LE", EOrderAction.Buy));
			m_seStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "AV11SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			HtfStreams = new[] { 2 };
			PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   /* Analyst MC17 (A2-13): DevelopingSource is an [Input]; the chart's saved value replaces the Create() value, so re-apply it */ DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _Av11Rules.InputProblems(CompositeSessions, BalanceOverlap, MinVScoreLong, MinVScoreShort, AcceptClosesLong, AcceptClosesShort,
				DeltaMinTicksLong, DeltaMinTicksShort, DeltaAtrLong, DeltaAtrShort, ZoneSigmaLong, ZoneSigmaShort, StopSigmaLong, StopSigmaShort,
				StopVahFracLong, StopVahFracShort, TargetWLong, TargetWShort, EntryValidUntilHHMM, WindowStartHHMM, WindowEndHHMM, NewsExitMinutes, NoEntryMinutesBeforeFlat);
			if (bad.Count > 0)
			{
				m_invalid = true;
				trace(ETraceLevel.Error, ID + " Error: invalid inputs, no trades this run: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_invalid = false; m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false;
			m_st.Reset();
			m_ctxLong = m_ctxShort = false; m_vah = m_val = m_w = double.NaN;
			m_last5 = DateTime.MinValue; m_paSeen = DateTime.MinValue; m_et5 = TimeSpan.Zero;
			m_h5 = m_l5 = m_c5 = double.NaN; m_atr5 = 0; m_dL = m_dS = 0; m_sigHigh = m_sigLow = double.NaN;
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

		/// <summary>Spec 16 section 4 intra-bar order: (1) detect the newly closed 5-minute bar once; (2) read it, run the invalidation test (GxInvalidate in
		/// position) and the setup update; (3) exitBar; (4) the entry and pending-stop logic with the same new-bar flag.</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();
			DateTime day = tradingDayKey(Bars.Time[0]);
			if (m_st.Roll(day)) newDay(day);
			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos);
			bool fresh = !m_invalid && IsExist(2) && newSignalBar();   // (1) once per Data1 bar
			if (fresh) fiveMinuteBar(pos);                            // (2) before exitBar
			if (pos != 0) track();
			else if (GxInvalidate) GxInvalidate = false;              // cleared whenever flat (section 5, PS-02:823)
			GxMinutesToNews = minutesToNews();
			exitBar();                                                // (3)
			if (pos != 0) { afterExitBar(); return; }
			if (m_inTrade) onFlat();
			// Spec 16 section 5: while flat, armed && !GxArmed = the resting stop filled and was stopped out on the same bar: the attempt is used, nothing re-arms.
			if (m_armed && !GxArmed) { m_armed = false; m_restQty = 0; m_st.Cancel(); return; }
			if (m_invalid) return;
			if (!IsExist(2)) { logMissingData("Data2"); return; }
			if (m_st.Pending) { pendingBar(day, fresh); return; }     // (4)
			triggerBar(day);
		}

		/// <summary>Section 4 step 1: the context is read once, at the first bar of each trading day. IsBalanced already needs max(2, n) completed profiles.</summary>
		private void newDay(DateTime day)
		{
			if (m_armed && GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
			m_armed = false; m_restQty = 0; m_pWidened = double.NaN;
			m_ctxLong = m_ctxShort = false; m_vah = m_val = m_w = double.NaN;
			VpExtra comp = null;
			try { comp = Composite(1, CompositeSessions); } catch (Exception) { comp = null; }
			bool hasComp = comp != null, crossesRoll = hasComp && comp.crossesRoll, balanced = false;
			int? vs = null;
			if (hasComp) { m_vah = comp.vah; m_val = comp.val; m_w = comp.vah - comp.val; }
			try { balanced = IsBalanced(1, CompositeSessions, BalanceOverlap); } catch (Exception) { balanced = false; }
			try { vs = ValueMigrationScore(1, CompositeSessions, 0.10, 20, false); } catch (Exception) { vs = null; }
			int v = vs ?? 0;
			string key = _Av11Rules.Context(hasComp, crossesRoll, m_w, balanced, v, MinVScoreLong, MinVScoreShort, out m_ctxLong, out m_ctxShort);
			string d = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
			if (traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, ID + " CTX day(" + d + ") vah(" + _Av11Rules.Num(m_vah) + ") val(" + _Av11Rules.Num(m_val) + ") w(" + _Av11Rules.Num(m_w) + ") balanced(" + balanced + ") v(" + (vs.HasValue ? vs.Value.ToString(CultureInfo.InvariantCulture) : "NaN")
					+ ") crossesRoll(" + crossesRoll + ") long(" + m_ctxLong + ") short(" + m_ctxShort + ")");
			if (key == null) return;
			if (key == "no-composite") logSkip(key, "day " + d + ": no completed RTH composite of " + CompositeSessions + " sessions");
			else if (key == "composite-crosses-roll") logSkip(key, "day " + d + ": the " + CompositeSessions + "-session composite spans a roll splice");
			else if (key == "not-balanced") logSkip(key, "day " + d + ": IsBalanced(1, " + CompositeSessions + ", " + _Av11Rules.Num(BalanceOverlap) + ") " + balanced + " W(" + _Av11Rules.Num(m_w) + ")");
			else logSkip(key, "day " + d + ": V(" + v + ") fails both MinVScoreLong(" + MinVScoreLong + ") and -MinVScoreShort(" + (-MinVScoreShort) + ")");
		}

		// ---- the signal stream ----

		/// <summary>True once per new closed 5-minute Data2 bar (M-MTF closed-bar rule); caches its time, high, low and close.</summary>
		private bool newSignalBar()
		{
			if (BarsOfData(2).CurrentBar < 2) return false;
			DateTime t5; double o5, h5, l5, c5, v5;
			HtfClosedBar(2, 0, out t5, out o5, out h5, out l5, out c5, out v5);
			if (t5 == m_last5) return false;
			m_last5 = t5; m_h5 = h5; m_l5 = l5; m_c5 = c5; m_et5 = ToEastern(t5).TimeOfDay;
			m_v5 = v5;
			return true;
		}
		private double m_v5;

		/// <summary>ATR5: the simple mean of the last 14 closed 5-minute true ranges (as averageTrueRange(BarsOfData(2), 14) on the closed bar); 0 until 15 bars exist.</summary>
		private double atr5()
		{
			IInstrument b = BarsOfData(2);
			int i = HtfClosedIndex(2, 0);
			if (b.CurrentBar <= i + 14) return 0;
			double s = 0;
			for (int k = i; k < i + 14; k++) s += _Av11Rules.TrueRange(b.High[k], b.Low[k], b.Close[k + 1]);
			return s / 14.0;
		}

		/// <summary>Step (2) of the intra-bar order: delta from the current ATR5 (recomputed on every 5-minute close, PS-01:1339); in position the failed-break test
		/// sets GxInvalidate; flat, a live setup takes the bar (anchor, acceptance, touch, setup-failed) and a setup still searching after the window ends.</summary>
		private void fiveMinuteBar(int pos)
		{
			double tick = orderTick();
			m_atr5 = atr5();
			m_dL = _Av11Rules.Delta(tick, m_atr5, DeltaMinTicksLong, DeltaAtrLong);
			m_dS = _Av11Rules.Delta(tick, m_atr5, DeltaMinTicksShort, DeltaAtrShort);
			if (pos != 0)
			{
				if (m_side != 0 && !GxInvalidate && _Av11Rules.Failed(m_side, m_c5, m_vah, m_val, m_side > 0 ? m_dL : m_dS))
				{
					GxInvalidate = true;   // GX exits at market next bar, reason INVALIDATE (logged FAILED-BREAK); the host sends no AV11LX / AV11SX
					if (journalOn()) trace(ETraceLevel.Journal, ID + " INVALIDATE side(" + m_side + ") close(" + _Av11Rules.Num(m_c5) + ") edge(" + _Av11Rules.Num(m_side > 0 ? m_vah : m_val) + ") delta(" + _Av11Rules.Num(m_side > 0 ? m_dL : m_dS)
						+ ") bar(" + m_et5.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET): GxInvalidate before exitBar");
				}
				return;
			}
			if (!(m_ctxLong || m_ctxShort) || !m_st.Live) return;
			EAv11Step s = m_st.Step(m_last5, m_et5, m_h5, m_l5, m_c5, m_v5, m_vah, m_val, m_dL, m_dS, m_ctxLong, m_ctxShort,
				Side != ESide.ShortOnly, Side != ESide.LongOnly, WindowStartHHMM, WindowEndHHMM, AcceptClosesLong, AcceptClosesShort, ZoneSigmaLong, ZoneSigmaShort);
			logStep(s);
			if (m_st.Live && m_st.Anchored && m_et5 > _Av11Rules.Hhmm(WindowEndHHMM))
			{
				m_st.End();
				logSkip("expired", "side(" + m_st.Side + ") " + (m_st.Touched ? "touched" : m_st.Accepted ? "accepted" : "anchored") + " setup without a qualifying " + (m_st.Side > 0 ? "HL" : "LH") + " by WindowEndHHMM(" + WindowEndHHMM + ") ET");
			}
		}

		private void logStep(EAv11Step s)
		{
			if (s == EAv11Step.None) return;
			int side = m_st.Side;
			string bar = m_et5.ToString(@"hh\:mm", CultureInfo.InvariantCulture);
			if ((s & EAv11Step.BlockedSide) != 0 && journalOn())
				trace(ETraceLevel.Journal, ID + " BREAK-IGNORED close(" + _Av11Rules.Num(m_c5) + ") bar(" + bar + " ET): the side is blocked by Side(" + Side + "); the day is not used");
			if ((s & EAv11Step.VScore) != 0)
				logSkip("v-score", "break close(" + _Av11Rules.Num(m_c5) + ") at " + bar + " ET on a side the V-score rejects (long " + m_ctxLong + ", short " + m_ctxShort + "): not anchored");
			if ((s & EAv11Step.Anchor) != 0 && journalOn())
				trace(ETraceLevel.Journal, ID + " ANCHOR side(" + side + ") barTime(" + bar + " ET) close(" + _Av11Rules.Num(m_c5) + ") delta(" + _Av11Rules.Num(side > 0 ? m_dL : m_dS) + ") edge(" + _Av11Rules.Num(side > 0 ? m_vah : m_val) + ")");
			if ((s & EAv11Step.Reset) != 0 && journalOn())
				trace(ETraceLevel.Journal, ID + " ACCEPT-RESET side(" + side + ") close(" + _Av11Rules.Num(m_c5) + ") inside +/- delta(" + _Av11Rules.Num(side > 0 ? m_dL : m_dS) + "): anchor kept, count 0");
			if ((s & EAv11Step.Accept) != 0 && journalOn())
				trace(ETraceLevel.Journal, ID + " ACCEPT side(" + side + ") closes(" + m_st.AcceptCount + ") bar(" + bar + " ET)");
			if ((s & EAv11Step.Touch) != 0 && journalOn())
				trace(ETraceLevel.Journal, ID + " TOUCH side(" + side + ") avwap(" + _Av11Rules.Num(m_st.Avwap.Value) + ") sigma(" + _Av11Rules.Num(m_st.Avwap.Sigma) + ") bar(" + bar + " ET)");
			if ((s & EAv11Step.Failed) != 0)
				logSkip("setup-failed", "side(" + side + ") close(" + _Av11Rules.Num(m_c5) + ") back inside the edge(" + _Av11Rules.Num(side > 0 ? m_vah : m_val) + ") -/+ delta(" + _Av11Rules.Num(side > 0 ? m_dL : m_dS) + ") at " + bar + " ET: no setup today");
		}

		private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }   // spec 16 section 4 step 8 / section 7 (PS-02:893)

		/// <summary>The entry gates of spec 16 section 4 step 8 (roll window, EventBlackout, news window, cut-off): null when open, else the skip key.</summary>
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
			if (key == "news") return "minutesTo(" + _Av11Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + ")";
			return "bar " + et.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET at or after the entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + ")";
		}

		private bool sideOff(int side) { return Side == ESide.LongOnly && side < 0 || Side == ESide.ShortOnly && side > 0; }

		// ---- the trigger (spec 16 section 4 steps 6 and 9) ----

		/// <summary>Flat with no pending stop: once per new PRICEACTION commit of the last closed 5-minute bar, the first confirmed HL (short: LH) after the touch,
		/// confirmed by WindowEndHHMM, locks the trigger 1 tick beyond the confirming bar and arms the stop. After the attempt a later pivot logs attempt-used.</summary>
		private void triggerBar(DateTime day)
		{
			int side = m_st.Side;
			if (side == 0 || !m_st.Touched || m_st.IsFailed || m_st.Ended) return;
			if (m_st.Locked && !m_st.Used) return;
			_PriceActionEngine pa = null;
			try { pa = PriceActionEngine; } catch (Exception) { }
			if (pa == null || !pa.IsWarm)
			{
				if (!m_st.Used) logSkip("warmup", "side(" + side + ") touched setup: PRICEACTION on Data2 is not warm, no HL / LH can confirm");
				return;
			}
			if (pa.LastBarTime == m_paSeen || pa.LastBarTime != m_last5) return;   // read once, only when PRICEACTION has committed the last closed 5-minute bar
			m_paSeen = pa.LastBarTime;
			_Pivot pv = side > 0 ? (pa.NewPivotLow ? pa.LastLow(0) : null) : (pa.NewPivotHigh ? pa.LastHigh(0) : null);
			if (pv == null || !_Av11Rules.PivotMatches(side, pv.isHigh, labelOf(pv))) return;
			if (m_st.Used) { logSkip("attempt-used", "side(" + side + ") pivot(" + _Av11Rules.Num(pv.price) + ") after the day's one attempt"); return; }
			if (m_et5 > _Av11Rules.Hhmm(WindowEndHHMM)) return;   // the window end already ended the setup in fiveMinuteBar
			double tick = orderTick(), av = m_st.Avwap.Value, sg = m_st.Avwap.Sigma;
			m_sigHigh = m_h5; m_sigLow = m_l5;
			double trigger = roundPx(EPriceRole.StopEntry, side > 0, _Av11Rules.Trigger(side, m_sigHigh, m_sigLow, tick));   // GX spec rev 1.3 §4.14.4 step 1: the stop entry the harder way
			double structural = roundPx(EPriceRole.Stop, side > 0, _Av11Rules.Stop(side, StopMode == EAv11Stop.VahMinusW, av, sg, side > 0 ? StopSigmaLong : StopSigmaShort, m_vah, m_val, m_w, side > 0 ? StopVahFracLong : StopVahFracShort));   // GX spec rev 1.3 §4.14.4 step 2: the structural stop away from the entry
			double target = roundPx(EPriceRole.Target, side > 0, _Av11Rules.Target(side, m_vah, m_val, m_w, side > 0 ? TargetWLong : TargetWShort));   // GX spec rev 1.3 §4.14.4 step 5: the target away from the entry
			m_st.Lock(trigger, structural, target, av, sg);
			if (journalOn()) trace(ETraceLevel.Journal, ID + " SIGNAL side(" + side + ") trigger(" + _Av11Rules.Num(trigger) + ") avwap(" + _Av11Rules.Num(av) + ") sigma(" + _Av11Rules.Num(sg) + ") stop(" + _Av11Rules.Num(structural)
				+ ") target(" + _Av11Rules.Num(target) + ") stopMode(" + StopMode + ") pivot(" + _Av11Rules.Num(pv.price) + ") confirm(" + m_et5.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET)");
			armStop(day, side);
		}

		private static EAv11PivotLabel labelOf(_Pivot pv) { return pv.label == EPivotLabel.HL ? EAv11PivotLabel.HL : pv.label == EPivotLabel.LH ? EAv11PivotLabel.LH : EAv11PivotLabel.Other; }

		/// <summary>Arms the stop entry: side, gates, target, the cost floor, the sizer; the attempt is used; exitPlan in the same CalcBar as the first Send.</summary>
		private void armStop(DateTime day, int side)
		{
			double trigger = m_st.Trigger, structural = m_st.Stop, target = m_st.Target;
			var ctx = new Dictionary<string, string> { { "avwap", _Av11Rules.Num(m_st.LockAvwap) }, { "sigma", _Av11Rules.Num(m_st.LockSigma) }, { "vah", _Av11Rules.Num(m_vah) }, { "val", _Av11Rules.Num(m_val) }, { "w", _Av11Rules.Num(m_w) }, { "target", _Av11Rules.Num(target) }, { "stopMode", StopMode.ToString() } };
			if (sideOff(side)) { m_st.Spend(); logSkip("side-off", "side(" + side + ") blocked by Side(" + Side + "): the locked trigger is not armed, attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			string g = gateKey(day);
			if (g != null) { m_st.Spend(); logSkip(g, "side(" + side + ") " + gateDetail(g, day) + ": the locked trigger is not armed, attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			if (!_Av11Rules.TargetOk(side, target, trigger)) { m_st.Spend(); logSkip("no-target", "side(" + side + ") target(" + _Av11Rules.Num(target) + ") not beyond the planned entry(" + _Av11Rules.Num(trigger) + "): attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, side > 0, _Av11Rules.Widen(side, trigger, structural, m_floorTicks * orderTick()));   // GX spec rev 1.3 §4.14.4 step 3: the widened stop re-rounded
			if (!_Av11Rules.StopOk(side, trigger, structural, orderTick()) || !_Av11Rules.StopOk(side, trigger, widened, orderTick())) { m_st.Spend(); logSkip("plan-rejected", "side(" + side + ") trigger(" + _Av11Rules.Num(trigger) + ") structuralStop(" + _Av11Rules.Num(structural) + ") stop(" + _Av11Rules.Num(widened) + ") not at least 1 tick beyond the trigger"  + ((!(double.IsNaN(widened) || double.IsInfinity(widened)) && side * (trigger - widened) > 0) ? " risk$/ct(" + _Av11Rules.Num(Math.Abs(trigger - widened) * bpv()) + ")" : (!(double.IsNaN(structural) || double.IsInfinity(structural)) && side * (trigger - structural) > 0) ? " risk$/ct(" + _Av11Rules.Num(Math.Abs(trigger - structural) * bpv()) + ")" : (double.IsNaN(widened) || double.IsInfinity(widened)) && (double.IsNaN(structural) || double.IsInfinity(structural)) ? " risk$/ct(n/a: no stop)" : " risk$/ct(n/a: stop on the wrong side of the entry)") + ": attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			int q = proposeSize(side, trigger, structural, widened);
			m_st.Arm();   // the attempt is used here
			if (q < 1) { m_st.Cancel(); sizeZero(side, trigger, widened); signal(side, trigger, widened, ctx, false); return; }
			m_pWidened = widened; m_restQty = 0;
			if (!sendStop(q)) return;
			armed(side > 0 ? "AV11LE" : "AV11SE", side, trigger, structural, m_pWidened, q, ctx);
		}

		/// <summary>A closed Data1 bar while the stop is pending (fill check already done in CalcBar): on a new 5-minute close the setup-failed and expiry tests,
		/// then the side and gates, then proposeSize and the resend (exitPlan again whenever q != m_restQty || !GxArmed, R1).</summary>
		private void pendingBar(DateTime day, bool fresh)
		{
			int side = m_st.Side;
			if (fresh)
			{
				double d = side > 0 ? m_dL : m_dS;
				if (_Av11Rules.Failed(side, m_c5, m_vah, m_val, d)) { cancelPending("setup-failed", "side(" + side + ") close(" + _Av11Rules.Num(m_c5) + ") back inside the edge(" + _Av11Rules.Num(side > 0 ? m_vah : m_val) + ") -/+ delta(" + _Av11Rules.Num(d) + "): pending stop cancelled"); return; }
				if (_Av11Rules.Expired(m_et5, EntryValidUntilHHMM)) { cancelPending("expired", "side(" + side + ") stop(" + _Av11Rules.Num(m_st.Trigger) + ") not filled by EntryValidUntilHHMM(" + EntryValidUntilHHMM + ") ET (5-minute close " + m_et5.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + ")"); return; }
			}
			if (sideOff(side)) { cancelPending("side-off", "side(" + side + ") blocked by Side(" + Side + "): pending stop cancelled"); return; }
			string g = gateKey(day);
			if (g != null) { cancelPending(g, "side(" + side + ") " + gateDetail(g, day) + ": pending stop cancelled, attempt used"); return; }
			int q = proposeSize(side, m_st.Trigger, m_st.Stop, m_pWidened);
			if (q < 1) { cancelPending("size-0", "side(" + side + ") pending stop(" + _Av11Rules.Num(m_st.Trigger) + ") risk$/ct(" + _Av11Rules.Num(Math.Abs(m_st.Trigger - m_pWidened) * bpv()) + ") sizer q 0 (see the SIZE line for the binding cap): stop cancelled, attempt used"); return; }
			sendStop(q);
		}

		/// <summary>exitPlan when the quantity changed or GX is not armed, then the stop Send through the entry cut-off.</summary>
		private bool sendStop(int q)
		{
			int side = m_st.Side;
			string name = side > 0 ? "AV11LE" : "AV11SE";
			double trigger = m_st.Trigger;
			if (q != m_restQty || !GxArmed)
			{
				configureGx(trigger, m_st.Target);
				double gxStop = exitPlan(side > 0, trigger, m_st.Stop, q, market(m_st.Stop), name);
				if (double.IsNaN(gxStop)) { cancelPending("plan-rejected", "side(" + side + ") GX exitPlan rejected the plan"); return false; }
				m_pWidened = gxStop; m_restQty = q;
			}
			m_armed = true;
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

		// ---- GX (spec 16 section 5) ----

		private void configureGx(double plannedEntry, double target)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = ETargetMode.SingleTarget; GxConfig.T1Value = 0;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);   // VAH + TargetWLong x W (short: VAL - TargetWShort x W) from the planned entry
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = -1;   // the default flat-by (GX resolves -1 from the regular session: 15:55 ET, early-close aware); no overnight hold
			GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;
			GxConfig.MaxHoldDays = 0;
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
			r = _Av11Rules.ExitLabel(r);
			double pnl = NetProfit - m_netAtEntry;
			double rDollars = m_oneR * bpv() * Math.Max(1, m_tradeQty);
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Av11Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") plannedR$(" + _Av11Rules.Num(rDollars) + ") pnl$(" + _Av11Rules.Num(pnl) + ")");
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

		// ---- logging ----

		private void armed(string name, int side, double entry, double structural, double widened, int q, Dictionary<string, string> ctx)
		{
			signal(side, entry, widened, ctx, true);
			if (!journalOn()) return;
			journalArm(name, entry, widened, m_st.Target, ctx);
			trace(ETraceLevel.Journal, ID + " ARM " + name + " side(" + side + ") entry(" + _Av11Rules.Num(entry) + ") stop(" + _Av11Rules.Num(structural) + ") widenedStop(" + _Av11Rules.Num(widened) + ") target(" + _Av11Rules.Num(m_st.Target)
				+ ") qty(" + q + ") R$(" + _Av11Rules.Num(q * Math.Abs(entry - widened) * bpv()) + ") floorTicks(" + m_floorTicks + ") validUntil(" + EntryValidUntilHHMM + " ET)");
		}

		private void sizeZero(int side, double entry, double widened)
		{
			logSkip("size-0", "side(" + side + ") stop entry(" + _Av11Rules.Num(entry) + ") widenedStop(" + _Av11Rules.Num(widened) + ") risk$/ct(" + _Av11Rules.Num(Math.Abs(entry - widened) * bpv()) + ") (see the SIZE line for the binding cap): attempt used");
		}

		private void signal(int side, double price, double stop, Dictionary<string, string> ctx, bool taken)
		{
			logSignal(ID, side, price, double.IsNaN(stop) ? price : stop, ctx, taken);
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
			ensureFloor();   // the CFG line reports the floor
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") stopMode(" + StopMode + ") compositeSessions(" + CompositeSessions + ") balanceOverlap(" + _Av11Rules.Num(BalanceOverlap) + ") minV(" + MinVScoreLong + "/" + MinVScoreShort
				+ ") accept(" + AcceptClosesLong + "/" + AcceptClosesShort + ") deltaTicks(" + DeltaMinTicksLong + "/" + DeltaMinTicksShort + ") deltaAtr(" + _Av11Rules.Num(DeltaAtrLong) + "/" + _Av11Rules.Num(DeltaAtrShort)
				+ ") zoneSigma(" + _Av11Rules.Num(ZoneSigmaLong) + "/" + _Av11Rules.Num(ZoneSigmaShort) + ") stopSigma(" + _Av11Rules.Num(StopSigmaLong) + "/" + _Av11Rules.Num(StopSigmaShort) + ") stopVahFrac(" + _Av11Rules.Num(StopVahFracLong) + "/" + _Av11Rules.Num(StopVahFracShort)
				+ ") targetW(" + _Av11Rules.Num(TargetWLong) + "/" + _Av11Rules.Num(TargetWShort) + ") window(" + WindowStartHHMM + "-" + WindowEndHHMM + ") validUntil(" + EntryValidUntilHHMM + ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection
				+ ") signal(Data2 5-minute) session(flat-by 15:55 ET, cut-off " + NoEntryMinutesBeforeFlat + " min) newsExitMin(" + (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off") + ") sizing(" + SizingMode + " risk " + _Av11Rules.Num(RiskPct) + ") family(" + PortfolioFamily + ")");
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

		/// <summary>Bar minutes of a stream (private per strategy, as PS-25:1099): 1 for a non-minute or unreadable resolution.</summary>
		private int barMinutes(int ds)
		{
			try { Resolution r = BarsOfData(ds).Info.Resolution; if (r.Type == EResolution.Minute && r.Size > 0) return (int)r.Size; } catch (Exception) { }
			return 1;
		}
	}
}
#endif
