// ## 1. Identity
// Catalogue ID: PS-03
// ID mapping: PS-03 -> _PS_03_ConfirmedFailedBreak.Strategy.CS (class _PS_03_ConfirmedFailedBreak).
// Name: PS-03 confirmed failed break of value -> rotation to the opposite edge (merged A2-42 / A2-47 not built)
// Header version: 2
// Rules version: specs/strategies/29-ps-03-confirmed-failed-break-rotation.md Rev 1.2 (locked 2026-12-27). Full-spec rebuild in place of the 2026-11-15 sandbox port.
// Study class: _PS_03_ConfirmedFailedBreak
// File: sandbox/_PS_03_ConfirmedFailedBreak.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/29-ps-03-confirmed-failed-break-rotation.md Rev 1.2 (catalogue PS-03 with merged A2-42 and A2-47, sections 2.1-2.3; programme overview sections 3-8, 7.2, 7.2a, 7.6a).
// Taken from the source: the prior RTH value area (skipped across a roll splice), a closed RTH 5-minute poke >= VAH + delta (delta = max(DeltaMinTicks x tick,
// DeltaAtr x ATR5)), at most MaxClosesBeyond 5-minute closes beyond the edge (the poke bar's own close counted once), InsideCloses consecutive 5-minute closes
// back inside, a new poke after an accepted one only after a 5-minute close strictly inside value, the first confirmed layer-0 5-minute LH below the poke high
// confirmed at or after the inside count completed, a sell-stop 1 tick under the confirming 5-minute bar valid EntryValidBars 5-minute bars (trigger-passed
// when the Data1 close is already at or below it), the stop poke high + 1 tick widened to the cost floor, T1 50% at the prior POC and the runner to VAL + 1 tick,
// flat by 15:55 ET; the long side is the mirror at VAL.
// Research assumption: none beyond the locked spec 29 section 14 decisions (all twelve locked by Ettienne 2026-12-27).
// The port (Gate, ExitMode EGxPreset, honorExit, hostGate / entryCutoff, sandboxBook / RestingEntry, rollSkip, the Data1 ring lbBar / requireRing, 5-minute bars
// aggregated from Data1, the "high below the previous high" swing) is replaced by this rebuild; the file and class name are kept (spec 29 section 14 item 10).
//
// ## 3. Hypothesis
// Mechanism: breakout buyers above VAH are trapped once price re-accepts inside value; their stop-outs fuel a rotation to the opposite edge. Most pokes are not
// traps, so the confirmation (acceptance failure, closes back inside and a lower high) is the edge (catalogue PS-03, Keller B1 3.3, B2 15.4; a hypothesis).
// Link: specs/strategies/29-ps-03-confirmed-failed-break-rotation.md section 1. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: the level bar is the first Data1 bar with ET close strictly after 09:30 (normally 09:31); it reads the prior RTH profile once (warmup when missing or
// degenerate, prior-crosses-roll across a splice). Each new closed RTH 5-minute Data2 bar (ET close in (09:30, 16:00]) updates the upside (short) and downside
// (long) episodes: poke, closes beyond, closes back inside, acceptance. While an episode is confirmed, the first new PRICEACTION layer-0 LH (long: HL) below
// the poke high (long: above the poke low), with its extreme after the poke and its confirmation at or after the inside count completed, is the signal: the
// sell-stop sits 1 tick under the confirming 5-minute bar (the Data2 bar at p.confirmTime) and is re-sent on every closed Data1 bar while pending.
// Management: none from the host; no break-even, no adds, no time stop.
// Exit: GX stop PS03LS / PS03SS, T1 PS03LT1 / PS03ST1 (PocThenEdge), target PS03LT / PS03ST, market exits PS03LX / PS03SX (flat by 15:55 ET, news exit when
// NewsExitMinutes > 0). The host sends no exit order of its own; exitPlan is called in the same CalcBar as the first stop Send.
//
// ## 5. Timing
// Signal evaluated: closed Data1 bars only. CalcBar returns unless Bars.Status is EBarState.Close. Intra-bar order (spec 29 section 4): (0) the day reset (before
// exitBar and the pending-stop resend, I7); (1) GxMinutesToNews = minutesToNews(), exitBar; the same-bar fill-and-stop check (armed && !GxArmed); (2) the Data2
// guard; (3) one new closed 5-minute Data2 bar flag (HtfClosedBar), the pending-stop cancels and resend; (4) the episode updates, the pivot check and the arm,
// reusing the same new-bar flag.
// Order sent: stop PS03LE / PS03SE on the arming bar (never on a Data1 bar closing before 09:45 ET), re-sent on every closed Data1 bar while pending.
// Can fill: a later Data1 bar for the resting stop. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: one attempt per trading day, both sides together. The attempt is used when the stop entry is first armed, or by a side-off, gate, trigger-passed,
// no-target, stop-beyond-entry or size-0 skip at the arm (the 09:45 opening block does not use it).
// Same session after a stop: no. A cancelled or expired stop does not give the attempt back.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; NQ, CL and GC as replication, each with its own RTH clock from the M-INSTR row (catalogue PS-03, programme overview section 6 item 8). Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 5-minute. Data3 = 1-day (AdvDataStream).
// Data1: @ES 1-minute, 24h Globex template, dxFeed continuous unadjusted. Tests use data through 2024-12-31 only.
// Data2: @ES 5-minute, same symbol and template: the PRICEACTION pivots (PriceActionConfig.dataStream = 2), the 5-minute closes, highs and lows and ATR5. Required:
// no Data2 logs the missing series (after exitBar, so an open trade keeps GX) and trades nothing.
// Further series: a 1-day series as Data3 for ThreeCap only (the research chart sets AdvDataStream = 3; the input default stays 0 = not set). M-DAILY is not used.
// Warmup: one completed Own RTH profile (the prior value area), 15 closed 5-minute Data2 bars for ATR5, a warm PRICEACTION engine on Data2.
//
// ## 9. Entry and filters
// All of these must be true: a prior RTH profile with VAH > VAL and POC > 0 that does not cross a roll splice, a poke >= VAH + delta (long: <= VAL - delta) with
// ATR5 warm, at most MaxClosesBeyond closes beyond, InsideCloses consecutive closes back inside, a qualifying LH (long: HL), the Data1 bar at or after 09:45 ET,
// the Side input allows the side, not a roll-window day (IsRollWindow(day) || rollOn(1)), no EventBlackout, not inside the NewsExitMinutes window, the entry
// cut-off open, the attempt unused, the Data1 close not already at or beyond the trigger, T1 (or the single target) and the final target at least 1 tick beyond
// the planned entry, the stop at least 1 tick beyond the planned entry and a sizer q of at least 1.
// Skip when: warmup, prior-crosses-roll, accepted, not-lh / not-hl, no-confirm-bar, trigger-passed, opening-block, no-target, stop-beyond-entry, back-beyond,
// new-extreme, expired, roll-window, news, event-blackout, side-off, size-0, attempt-used, entry-cutoff, plan-rejected (rate-limited lines through logSkip,
// each naming the condition; not-lh / not-hl and no-confirm-bar at Verbose).
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, entry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview section 7.8.1), or FixedContracts
// in the mechanics mode, on the arming bar and every pending bar.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips
// with a rate-limited size-0 line, never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: PS03LE / PS03SE (stop, Contracts.UserSpecified with q in Send).
// Exit orders: GX only (prefix PS03): PS03LS / PS03SS stop, PS03LT1 / PS03ST1 T1 (PocThenEdge), PS03LT / PS03ST target, PS03LX / PS03SX market exits,
// PS03LF / PS03SF protective stops. The host creates no exit orders.
// Fill assumption: a stop rests until filled, cancelled or expired. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: GxMinutesToNews = minutesToNews() and exitBar on every closed Data1 bar. GxInvalidate stays false and is cleared whenever flat. No break-even,
// no trail, no adds; under PocThenEdge GX closes T1ScalePct of the position at T1 (a 1-lot exits everything at T1, ExitAtT1).
//
// ## 13. Exits
// Hard stop: the poke high + StopBufferTicksShort ticks (long: the poke low - StopBufferTicksLong ticks), widened to optionalCostFloor(1) ticks from the planned
// entry when shorter; GX EntryProvided. Any R in the logs uses the widened stop (N3).
// Target: Target PocThenEdge: GX ScaleOutThenRunner, T1Mode Trigger, T1Unit Points, T1Value = |prior POC - planned entry|, T1ScalePct, FinalTargetUnit Points,
// FinalTargetValue = |prior VAL + TargetOffsetTicksShort x tick - planned entry| (long: prior VAH - TargetOffsetTicksLong x tick). Poc / OppositeEdge: GX
// SingleTarget at the prior POC / the opposite edge. No min-R rule; a fill at or beyond T1 follows programme overview 7.2a (T1-SKIPPED).
// Time exit: flat by 15:55 ET (GxConfig.SessionExit = FlatBy, FlatByHHMM = -1, early-close aware); TimeStopBars / TimeStopMinutes / MaxHoldDays 0. No overnight hold.
// Invalidation: before the fill, a 5-minute close back beyond the edge (back-beyond), a 5-minute extreme beyond the poke extreme (new-extreme), expiry after
// EntryValidBars 5-minute closes from the first send, a gate or size-0 cancel the pending stop (exitDisarm when GxArmed, logged). No post-fill invalidation exit.
//
// ## 14. Regimes
// Suitable: balance and rotation days where a poke beyond the prior value area fails and price re-accepts inside value.
// Unsuitable: trend days (the poke is the start of acceptance), value migrating in the poke direction, roll-window days, tier-1 news windows.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "PS").
// Engines enabled: F-SESS (tradingDayKey, sessionClock, IsRthValueBarEt, IsRollWindow), F-PROF (PriorRthProfile, DevelopingSource Own, OwnProfileWindow Rth,
// profileCrossesRoll), M-PA (PriceActionConfig.enabled, dataStream 2), M-MTF (HtfClosedBar on Data2), M-EVENT (T1 -2/+10), M-INSTR (cost floor), embedded GX.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10 (no flatten). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; 5-minute closes and pivots are read only from closed Data2 bars (HtfClosedBar, PRICEACTION commits).
// Repaint: Not applicable (closed bars only; a pivot is used from its confirmation bar).
// Survivorship: Not applicable
// Rolls: no entry on a roll-window day (IsRollWindow(day) || rollOn(1)); a prior RTH profile across a splice gives no level (prior-crosses-roll, read through
// profileCrossesRoll because PriorRthProfile() does not stamp VpExtra.crossesRoll); continuous unadjusted data.
// Data quality: the day state, the episodes and the frozen trigger live in member variables, never deep Bars[k] reads. ATR5 uses high - low for a 5-minute bar
// whose predecessor is not exactly 5 minutes earlier (the daily halt, a missing bar). RTH 5-minute bars are tested by ET close time, never IsRth().
// Other: Data2 pivots run 24h, so the engine's LH label can be relative to an overnight pivot: the extremeTime > pokeTime and price filters reject those.
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core is fixed; the registered sweep is InsideClosesLong / InsideClosesShort {1, 2} x Target {Poc, OppositeEdge} (4 cells per side) plus the PocThenEdge primary.
//
// Input: Side
// Purpose: direction filter (spec 29 section 4 step 9; both sides are native to the source).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly drops the short (upside poke) setup, ShortOnly the long (downside poke) setup; a blocked side logs side-off at the arm and uses the day's attempt (I6), so LongOnly trades exactly the long subset of Both.
// Interactions: the episodes of both sides are still tracked and logged; Side only acts at the arm.
// Fixed or research-tuned: fixed
//
// Input: Target
// Purpose: the target geometry (spec 29 section 5; locked section 14 item 6).
// Default: PocThenEdge
// Units: enum ETarget { PocThenEdge, Poc, OppositeEdge }
// Range: PocThenEdge, Poc, OppositeEdge
// Effect: PocThenEdge closes T1ScalePct at the prior POC (T1) and runs the rest to the opposite edge inside by TargetOffsetTicks; Poc is a single target at the prior POC; OppositeEdge a single target at the opposite edge inside by TargetOffsetTicks.
// Interactions: T1ScalePct matters only with PocThenEdge; TargetOffsetTicksLong / TargetOffsetTicksShort set the opposite-edge price; a target not at least 1 tick beyond the planned entry skips no-target.
// Fixed or research-tuned: research-tuned (sweep axis {Poc, OppositeEdge}; PocThenEdge is the primary)
//
// Input: T1ScalePct
// Purpose: the share of the position closed at T1 under PocThenEdge (spec 29 section 5).
// Default: 0.5
// Units: fraction of the position, 0 to 1 with 1 = 100% (not 0 to 100)
// Range: greater than 0 and less than 1 (outside is invalid: an Error line, no trades this run)
// Effect: GxConfig.T1ScalePct: GX closes this fraction of the position at the prior POC; the rest runs to the opposite edge.
// Interactions: used only when Target = PocThenEdge; a 1-lot exits everything at T1 (ExitAtT1).
// Fixed or research-tuned: fixed
//
// Input: DeltaAtrLong
// Purpose: the ATR part of the long poke depth delta (spec 29 section 5a; catalogue 2.1).
// Default: 0.10
// Units: multiple of ATR5 (14 closed 5-minute true ranges, simple mean; not a percentage)
// Range: 0 or more (a negative value is invalid: an Error line, no trades this run)
// Effect: delta = max(DeltaMinTicksLong x tick, DeltaAtrLong x ATR5); a downside poke needs a closed RTH 5-minute low <= prior VAL - delta.
// Interactions: DeltaMinTicksLong (the floor of delta); ATR5 NaN in warm-up skips warmup.
// Fixed or research-tuned: fixed (catalogue 2.1)
//
// Input: DeltaAtrShort
// Purpose: the ATR part of the short poke depth delta (spec 29 section 4 step 2; catalogue 2.1).
// Default: 0.10
// Units: multiple of ATR5 (14 closed 5-minute true ranges, simple mean; not a percentage)
// Range: 0 or more (a negative value is invalid: an Error line, no trades this run)
// Effect: delta = max(DeltaMinTicksShort x tick, DeltaAtrShort x ATR5); an upside poke needs a closed RTH 5-minute high >= prior VAH + delta.
// Interactions: DeltaMinTicksShort (the floor of delta); ATR5 NaN in warm-up skips warmup.
// Fixed or research-tuned: fixed (catalogue 2.1)
//
// Input: DeltaMinTicksLong
// Purpose: the minimum long poke depth (spec 29 section 5a; catalogue 2.1).
// Default: 2
// Units: ticks
// Range: 1 or more (less is invalid: an Error line, no trades this run)
// Effect: the floor of delta for the downside poke.
// Interactions: DeltaAtrLong.
// Fixed or research-tuned: fixed (catalogue 2.1)
//
// Input: DeltaMinTicksShort
// Purpose: the minimum short poke depth (spec 29 section 4 step 2; catalogue 2.1).
// Default: 2
// Units: ticks
// Range: 1 or more (less is invalid: an Error line, no trades this run)
// Effect: the floor of delta for the upside poke.
// Interactions: DeltaAtrShort.
// Fixed or research-tuned: fixed (catalogue 2.1)
//
// Input: MaxClosesBeyondLong
// Purpose: the 5-minute closes below VAL allowed before a downside poke counts as accepted (spec 29 section 5a).
// Default: 1
// Units: 5-minute closes
// Range: 0 to 3 (outside is invalid: an Error line, no trades this run)
// Effect: more than this many closes below VAL during the episode ends it (accepted); the poke bar's own close is counted once; the downside then waits for a 5-minute close strictly inside value before a new poke (locked item 11).
// Interactions: InsideClosesLong.
// Fixed or research-tuned: fixed (catalogue PS-03)
//
// Input: MaxClosesBeyondShort
// Purpose: the 5-minute closes above VAH allowed before an upside poke counts as accepted (spec 29 section 4 step 3).
// Default: 1
// Units: 5-minute closes
// Range: 0 to 3 (outside is invalid: an Error line, no trades this run)
// Effect: more than this many closes above VAH during the episode ends it (accepted); the poke bar's own close is counted once; the upside then waits for a 5-minute close strictly inside value before a new poke (locked item 11).
// Interactions: InsideClosesShort.
// Fixed or research-tuned: fixed (catalogue PS-03)
//
// Input: InsideClosesLong
// Purpose: the consecutive 5-minute closes above VAL that confirm a downside failure (spec 29 section 5a).
// Default: 2
// Units: 5-minute closes
// Range: 1 to 4 (outside is invalid: an Error line, no trades this run); sweep {1, 2}
// Effect: the downside episode is confirmed while this many consecutive closes are above VAL; a close at or below VAL resets the count.
// Interactions: MaxClosesBeyondLong; the HL must be confirmed at or after the bar that completed the count.
// Fixed or research-tuned: research-tuned (sweep {1, 2})
//
// Input: InsideClosesShort
// Purpose: the consecutive 5-minute closes below VAH that confirm an upside failure (spec 29 section 4 step 4).
// Default: 2
// Units: 5-minute closes
// Range: 1 to 4 (outside is invalid: an Error line, no trades this run); sweep {1, 2}
// Effect: the upside episode is confirmed while this many consecutive closes are below VAH; a close at or above VAH resets the count.
// Interactions: MaxClosesBeyondShort; the LH must be confirmed at or after the bar that completed the count.
// Fixed or research-tuned: research-tuned (sweep {1, 2})
//
// Input: EntryValidBarsLong
// Purpose: the life of the pending long buy-stop (spec 29 section 5a).
// Default: 2
// Units: new closed RTH 5-minute Data2 bars counted from the Data1 bar of the first send
// Range: 1 to 12 (outside is invalid: an Error line, no trades this run)
// Effect: the pending stop is cancelled (expired) on the Data1 bar where the EntryValidBarsLong-th new 5-minute close after the first send arrives.
// Interactions: back-beyond, new-extreme and the gates also cancel it.
// Fixed or research-tuned: fixed
//
// Input: EntryValidBarsShort
// Purpose: the life of the pending short sell-stop (spec 29 section 5).
// Default: 2
// Units: new closed RTH 5-minute Data2 bars counted from the Data1 bar of the first send
// Range: 1 to 12 (outside is invalid: an Error line, no trades this run)
// Effect: the pending stop is cancelled (expired) on the Data1 bar where the EntryValidBarsShort-th new 5-minute close after the first send arrives.
// Interactions: back-beyond, new-extreme and the gates also cancel it.
// Fixed or research-tuned: fixed
//
// Input: StopBufferTicksLong
// Purpose: the long stop distance beyond the poke low (spec 29 section 5a).
// Default: 1
// Units: ticks
// Range: 0 or more (a negative value is invalid: an Error line, no trades this run)
// Effect: the long structural stop is the poke low - StopBufferTicksLong x tick, widened to the cost floor when shorter.
// Interactions: the cost floor (optionalCostFloor(1)); the sizer uses the widened stop.
// Fixed or research-tuned: fixed (catalogue PS-03)
//
// Input: StopBufferTicksShort
// Purpose: the short stop distance beyond the poke high (spec 29 section 5).
// Default: 1
// Units: ticks
// Range: 0 or more (a negative value is invalid: an Error line, no trades this run)
// Effect: the short structural stop is the poke high + StopBufferTicksShort x tick, widened to the cost floor when shorter.
// Interactions: the cost floor (optionalCostFloor(1)); the sizer uses the widened stop.
// Fixed or research-tuned: fixed (catalogue PS-03)
//
// Input: TargetOffsetTicksLong
// Purpose: the long runner / single target distance inside the opposite edge (spec 29 section 5a).
// Default: 1
// Units: ticks
// Range: 0 or more (a negative value is invalid: an Error line, no trades this run)
// Effect: the long opposite-edge target is the prior VAH - TargetOffsetTicksLong x tick.
// Interactions: used by Target PocThenEdge (runner) and OppositeEdge (single target).
// Fixed or research-tuned: fixed (A2-42 "VAL0 + 1 tick")
//
// Input: TargetOffsetTicksShort
// Purpose: the short runner / single target distance inside the opposite edge (spec 29 section 5).
// Default: 1
// Units: ticks
// Range: 0 or more (a negative value is invalid: an Error line, no trades this run)
// Effect: the short opposite-edge target is the prior VAL + TargetOffsetTicksShort x tick.
// Interactions: used by Target PocThenEdge (runner) and OppositeEdge (single target).
// Fixed or research-tuned: fixed (A2-42 "VAL0 + 1 tick")
//
// Input: NewsExitMinutes
// Purpose: the pre-release exit and entry block (programme overview section 7.6).
// Default: 0 (off)
// Units: minutes before a tier-1 release
// Range: 0 to 120 (outside is invalid: an Error line, no trades this run)
// Effect: GX exits an open trade within NewsExitMinutes of a tier-1 release; no stop is armed or re-sent inside that window (news skip).
// Interactions: the event calendar (enabled in Create); EventBlackout -2/+10 blocks entries independently.
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: entry cut-off before the flat-by (catalogue 2.1 "no new entries after 15:30").
// Default: 25 minutes
// Units: minutes
// Range: 0 or more (0 = off; a negative value is invalid: an Error line, no trades this run)
// Effect: no entry order is sent when its fill bar would end within this many minutes of the date-aware flat-by cutoff (entry-cutoff skip).
// Interactions: GxConfig.FlatByHHMM -1 (15:55 ET, early-close aware).
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview section 7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset.
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1; AdvDataStream 0 or a Data index.
// Effect: sets the entry size through proposeSize(side, entry, structuralStop, widenedStop). ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: on the 1-minute + 5-minute research chart the daily series is Data3 (AdvDataStream = 3); in Portfolio Trader the caps use pm.book and the MM may lower or deny q (M-PORT); q < 1 skips (size-0), never a forced 1.
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-11-15 (kept for the 2026-12-28 rebuild). No result for this file has been read.
// catalogue-default: judge this file by its catalogue kill (the confirmed variant <= the naive 80% canary EGate0Canary.PS03 + 0.05 R, or <= 0 R on drift-free CL / GC), catalogue PS-03 "Test". The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/Ps03Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified.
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
// journalArm name: PS03LE / PS03SE.
// logSignal tag: PS-03
// Skip / flatten lines: PS-03 CFG / LEVEL / POKE / ACCEPTED / CONFIRMED / SIGNAL / ARM / EXIT, and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the CFG / LEVEL / SIGNAL and skip lines, Verbose for POKE / ACCEPTED / CONFIRMED). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together,
// also rename the internal _Ps03Rules, _Ps03Episode, _Ps03Day, EPs03PivotLabel, EPs03Target and EPs03Ev.
// The pure rules (_Ps03Rules, _Ps03Episode, _Ps03Day) compile off-MC under PS03_OFFMC for tests/Ps03Tests; the strategy class is behind #if !PS03_OFFMC.
// Merged A2-42 (1-in-3 resize) and A2-47 (Variant K4) are not built (locked item 9); the naive 80% canary stays EGate0Canary.PS03 in _TestGate0 (locked item 8).
// No sandbox file derives from this class.
// IOG is disabled.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>PS-03 pivot label, mapped from EPivotLabel by the strategy (keeps the rules MultiCharts-free).</summary>
	internal enum EPs03PivotLabel { HL, LH, Other }

	/// <summary>PS-03 target geometry, mapped from the nested ETarget input (spec 29 section 5, locked section 14 item 6).</summary>
	internal enum EPs03Target { PocThenEdge, Poc, OppositeEdge }

	/// <summary>What one closed RTH 5-minute bar did to an episode (spec 29 section 4 steps 2-4; several can happen on one bar).</summary>
	[Flags]
	internal enum EPs03Ev { None = 0, Warmup = 1, AwaitCleared = 2, Poke = 4, Accepted = 8, Confirmed = 16, Unconfirmed = 32 }

	/// <summary>PS-03 rules that do not touch MultiCharts (spec 29 sections 3, 4, 5, 5a, 8). tests/Ps03Tests compiles this file with PS03_OFFMC.
	/// Side convention: -1 = short (an upside poke above VAH that fails), +1 = long (a downside poke below VAL that fails).</summary>
	internal static class _Ps03Rules
	{
		/// <summary>The RTH open (09:30 ET), the end of the shared opening block (09:45 ET, Prog 7.6a) and the last RTH 5-minute close (16:00 ET).</summary>
		public static readonly TimeSpan RthOpenEt = new TimeSpan(9, 30, 0), BlockEndEt = new TimeSpan(9, 45, 0), RthCloseEt = new TimeSpan(16, 0, 0);
		/// <summary>The Data2 bar spacing used by the ATR5 contiguity test.</summary>
		public static readonly TimeSpan FiveMinutes = TimeSpan.FromMinutes(5);
		public const int AtrLength = 14, ConfirmSearchMax = 12;
		public const int MinValidBars = 1, MaxValidBars = 12, MaxBeyondLimit = 3, MinInside = 1, MaxInside = 4, MaxNewsExit = 120;

		/// <summary>Section 4 step 1: the level bar is the first closed Data1 bar of the RTH value window with ET close strictly after 09:30 (normally 09:31).</summary>
		public static bool LevelBar(bool rthValueBar, TimeSpan closeEt) { return rthValueBar && closeEt > RthOpenEt; }

		/// <summary>Section 2 (Batch 6 B1): a 5-minute Data2 bar is RTH only when its ET close time is in (09:30, 16:00] (never IsRth()).</summary>
		public static bool Rth5(TimeSpan close5Et) { return close5Et > RthOpenEt && close5Et <= RthCloseEt; }

		/// <summary>Section 4 step 1: the prior value area for the day. null when usable, else warmup (no profile, VAH not above VAL, POC not positive)
		/// or prior-crosses-roll (the profile spans a roll splice).</summary>
		public static string LevelCheck(bool hasPrior, double vah, double val, double poc, bool crossesRoll)
		{
			if (!hasPrior || double.IsNaN(vah) || double.IsNaN(val) || double.IsNaN(poc) || !(vah > val) || !(poc > 0)) return "warmup";
			if (crossesRoll) return "prior-crosses-roll";
			return null;
		}

		/// <summary>Section 4 step 2 (locked item 3, catalogue 2.1): delta = max(minTicks x tick, atrMult x ATR5); NaN while ATR5 is NaN (warm-up).</summary>
		public static double Delta(int minTicks, double tick, double atrMult, double atr5)
		{
			if (double.IsNaN(atr5)) return double.NaN;
			return Math.Max(minTicks * tick, atrMult * atr5);
		}

		/// <summary>Section 3 (spec 26 I14): two 5-minute bars are contiguous when exactly 5 minutes apart.</summary>
		public static bool Contiguous(DateTime t, DateTime previous) { return t - previous == FiveMinutes; }

		/// <summary>Section 3: the true range of a bar; high - low when the previous bar is not contiguous (the halt, a missing bar) or unknown.</summary>
		public static double TrueRange(double high, double low, double previousClose, bool contiguous)
		{
			if (!contiguous || double.IsNaN(previousClose)) return high - low;
			return Math.Max(high, previousClose) - Math.Min(low, previousClose);
		}

		/// <summary>Section 3: ATR5, the simple mean of the last n closed 5-minute true ranges (index 0 = newest closed bar; n + 1 bars needed), NaN in warm-up.</summary>
		public static double MeanTrueRange(IList<DateTime> time, IList<double> high, IList<double> low, IList<double> close, int n)
		{
			if (n < 1 || time == null || time.Count < n + 1 || high.Count < n + 1 || low.Count < n + 1 || close.Count < n + 1) return double.NaN;
			double sum = 0;
			for (int k = 0; k < n; k++)
			{
				double tr = TrueRange(high[k], low[k], close[k + 1], Contiguous(time[k], time[k + 1]));
				if (double.IsNaN(tr)) return double.NaN;
				sum += tr;
			}
			return sum / n;
		}

		/// <summary>Section 4 step 2 / 5a: the poke, a high &gt;= VAH + delta (short) or a low &lt;= VAL - delta (long); exact equality counts.</summary>
		public static bool PokeHit(int side, double high, double low, double vah, double val, double delta)
		{
			if (double.IsNaN(delta)) return false;
			return side < 0 ? high >= vah + delta : low <= val - delta;
		}

		/// <summary>Section 4 step 3 / 5a: a close beyond the edge (short: above VAH; long: below VAL). Equality is neither beyond nor inside.</summary>
		public static bool BeyondClose(int side, double close, double vah, double val) { return side < 0 ? close > vah : close < val; }

		/// <summary>Section 4 step 3 / 5a: a close back inside for the count (short: below VAH; long: above VAL).</summary>
		public static bool InsideClose(int side, double close, double vah, double val) { return side < 0 ? close < vah : close > val; }

		/// <summary>Section 4 step 3 (locked item 11, R3): a close strictly inside value, VAL &lt; c &lt; VAH, clears awaitInside.</summary>
		public static bool StrictlyInside(double close, double val, double vah) { return val < close && close < vah; }

		/// <summary>Section 4 step 5 / 5a (locked item 4): the first confirmed pivot labelled LH (long: HL) below the poke high (long: above the poke low), its
		/// extreme after the poke and its confirmation at or after the bar that completed the inside count. null when it qualifies, else the reason:
		/// not-lh / not-hl, beyond-poke, before-poke, before-inside.</summary>
		public static string PivotQualifies(int side, EPs03PivotLabel label, double price, double pokeExtreme, DateTime extremeTime, DateTime pokeTime, DateTime confirmTime, DateTime insideDoneTime)
		{
			if (side < 0 ? label != EPs03PivotLabel.LH : label != EPs03PivotLabel.HL) return side < 0 ? "not-lh" : "not-hl";
			if (double.IsNaN(price) || double.IsNaN(pokeExtreme) || (side < 0 ? !(price < pokeExtreme) : !(price > pokeExtreme))) return "beyond-poke";
			if (!(extremeTime > pokeTime)) return "before-poke";
			if (confirmTime < insideDoneTime) return "before-inside";
			return null;
		}

		/// <summary>Section 4 step 6 / 5a (locked item 12): sell-stop 1 tick under the confirming 5-minute bar's low (long: buy-stop 1 tick above its high).</summary>
		public static double Trigger(int side, double high, double low, double tick) { return side > 0 ? high + tick : low - tick; }

		/// <summary>Section 4 step 6 (R1): the current Data1 close at or beyond the trigger (short: at or below; long: at or above): trigger-passed.</summary>
		public static bool TriggerPassed(int side, double close, double trigger) { return side > 0 ? close >= trigger : close <= trigger; }

		/// <summary>Section 5 / 5a: the structural stop, the poke high + buffer ticks (long: the poke low - buffer ticks).</summary>
		public static double StructuralStop(int side, double pokeExtreme, int bufferTicks, double tick) { return side > 0 ? pokeExtreme - bufferTicks * tick : pokeExtreme + bufferTicks * tick; }

		/// <summary>The cost floor: the stop at least floorDist from the planned entry (long min, short max); 0 leaves the stop unchanged.</summary>
		public static double Widen(int side, double entry, double stop, double floorDist)
		{
			if (!(floorDist > 0)) return stop;
			return side > 0 ? Math.Min(stop, entry - floorDist) : Math.Max(stop, entry + floorDist);
		}

		/// <summary>Section 5 (stop-beyond-entry): the stop at least 1 tick beyond the planned entry on the protective side (short above, long below).</summary>
		public static bool StopOk(int side, double entry, double stop, double tick)
		{
			if (double.IsNaN(entry) || double.IsNaN(stop)) return false;
			double eps = tick * 1e-6;
			return side > 0 ? stop <= entry - tick + eps : stop >= entry + tick - eps;
		}

		/// <summary>Section 5 / 5a: the opposite edge inside by offset ticks (short: VAL + offset; long: VAH - offset).</summary>
		public static double OppositeEdge(int side, double vah, double val, int offsetTicks, double tick) { return side > 0 ? vah - offsetTicks * tick : val + offsetTicks * tick; }

		/// <summary>Section 5 / 5a (locked item 6): the target prices frozen at the arm. PocThenEdge: T1 = prior POC, final = the opposite edge; Poc: no T1,
		/// final = prior POC; OppositeEdge: no T1, final = the opposite edge. T1 is NaN without a scale-out.</summary>
		public static void Targets(EPs03Target mode, int side, double poc, double vah, double val, int offsetTicks, double tick, out double t1, out double final)
		{
			double edge = OppositeEdge(side, vah, val, offsetTicks, tick);
			if (mode == EPs03Target.PocThenEdge) { t1 = poc; final = edge; }
			else if (mode == EPs03Target.Poc) { t1 = double.NaN; final = poc; }
			else { t1 = double.NaN; final = edge; }
		}

		/// <summary>Section 5 (no target behind entry): a price at least 1 tick beyond the planned entry in the trade direction (short below, long above).</summary>
		public static bool TargetOk(int side, double target, double entry, double tick)
		{
			if (double.IsNaN(target) || double.IsNaN(entry)) return false;
			double eps = tick * 1e-6;
			return side > 0 ? target >= entry + tick - eps : target <= entry - tick + eps;
		}

		/// <summary>Section 5: T1 (PocThenEdge) and the final target each at least 1 tick beyond the planned entry; the single target for Poc / OppositeEdge.
		/// The final-target check under PocThenEdge keeps GX from planning a runner on the wrong side of the entry (|final - entry| is a distance).</summary>
		public static bool TargetsOk(EPs03Target mode, int side, double t1, double final, double entry, double tick)
		{
			if (mode == EPs03Target.PocThenEdge && !TargetOk(side, t1, entry, tick)) return false;
			return TargetOk(side, final, entry, tick);
		}

		/// <summary>Section 4 step 7 (Prog 7.6a): no arm on a Data1 bar with ET close before 09:45; the attempt is kept and a later pivot may arm.</summary>
		public static bool OpeningBlock(TimeSpan closeEt) { return closeEt < BlockEndEt; }

		/// <summary>Section 5: the pending stop's 5-minute cancels: a close back beyond the edge (back-beyond, short c &gt; VAH, long c &lt; VAL) and an extreme beyond
		/// the frozen poke extreme (new-extreme, short h &gt; poke high, long l &lt; poke low). null when it stays.</summary>
		public static string PendingCancel(int side, double close, double high, double low, double vah, double val, double pokeExtreme)
		{
			if (side < 0 ? close > vah : close < val) return "back-beyond";
			if (side < 0 ? high > pokeExtreme : low < pokeExtreme) return "new-extreme";
			return null;
		}

		/// <summary>Section 5: the stop expires once validBars new RTH 5-minute closes have arrived after the first send.</summary>
		public static bool Expired(int barsSinceSend, int validBars) { return barsSinceSend >= validBars; }

		/// <summary>Side input as booleans: LongOnly blocks the short side, ShortOnly the long side.</summary>
		public static bool SideOff(int side, bool longAllowed, bool shortAllowed) { return side > 0 ? !longAllowed : side < 0 && !shortAllowed; }

		/// <summary>Section 9: culture-invariant ET HH:mm.</summary>
		public static string Clock(TimeSpan t) { return t.ToString(@"hh\:mm", CultureInfo.InvariantCulture); }

		/// <summary>StartCalc validation of the strategy inputs (spec 29 section 8.1 ranges). Empty when every input is valid.</summary>
		public static List<string> InputProblems(double t1ScalePct, double deltaAtrLong, double deltaAtrShort, int deltaMinLong, int deltaMinShort, int maxBeyondLong, int maxBeyondShort,
			int insideLong, int insideShort, int validLong, int validShort, int bufferLong, int bufferShort, int offsetLong, int offsetShort, int newsExitMinutes, int noEntryMinutes)
		{
			var bad = new List<string>();
			if (double.IsNaN(t1ScalePct) || !(t1ScalePct > 0) || !(t1ScalePct < 1)) bad.Add("T1ScalePct(" + Num(t1ScalePct) + ") must be in (0, 1)");
			if (double.IsNaN(deltaAtrLong) || deltaAtrLong < 0) bad.Add("DeltaAtrLong(" + Num(deltaAtrLong) + ") must be >= 0");
			if (double.IsNaN(deltaAtrShort) || deltaAtrShort < 0) bad.Add("DeltaAtrShort(" + Num(deltaAtrShort) + ") must be >= 0");
			if (deltaMinLong < 1) bad.Add("DeltaMinTicksLong(" + deltaMinLong + ") must be >= 1");
			if (deltaMinShort < 1) bad.Add("DeltaMinTicksShort(" + deltaMinShort + ") must be >= 1");
			if (maxBeyondLong < 0 || maxBeyondLong > MaxBeyondLimit) bad.Add("MaxClosesBeyondLong(" + maxBeyondLong + ") must be 0 to 3");
			if (maxBeyondShort < 0 || maxBeyondShort > MaxBeyondLimit) bad.Add("MaxClosesBeyondShort(" + maxBeyondShort + ") must be 0 to 3");
			if (insideLong < MinInside || insideLong > MaxInside) bad.Add("InsideClosesLong(" + insideLong + ") must be 1 to 4");
			if (insideShort < MinInside || insideShort > MaxInside) bad.Add("InsideClosesShort(" + insideShort + ") must be 1 to 4");
			if (validLong < MinValidBars || validLong > MaxValidBars) bad.Add("EntryValidBarsLong(" + validLong + ") must be 1 to 12");
			if (validShort < MinValidBars || validShort > MaxValidBars) bad.Add("EntryValidBarsShort(" + validShort + ") must be 1 to 12");
			if (bufferLong < 0) bad.Add("StopBufferTicksLong(" + bufferLong + ") must be >= 0");
			if (bufferShort < 0) bad.Add("StopBufferTicksShort(" + bufferShort + ") must be >= 0");
			if (offsetLong < 0) bad.Add("TargetOffsetTicksLong(" + offsetLong + ") must be >= 0");
			if (offsetShort < 0) bad.Add("TargetOffsetTicksShort(" + offsetShort + ") must be >= 0");
			if (newsExitMinutes < 0 || newsExitMinutes > MaxNewsExit) bad.Add("NewsExitMinutes(" + newsExitMinutes + ") must be 0 to 120");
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

	/// <summary>One side's failed-break episode (spec 29 section 4 steps 2-4, section 5a): the poke, the closes beyond (the poke bar's own close counted once),
	/// the consecutive closes back inside, acceptance and the awaitInside re-arm rule (locked item 11).</summary>
	internal sealed class _Ps03Episode
	{
		/// <summary>-1 = the upside (short) episode, +1 = the downside (long) episode.</summary>
		public readonly int Side;
		public bool Active { get; private set; }
		/// <summary>After an accepted episode: no new poke on this side until a 5-minute close strictly inside value (VAL &lt; c &lt; VAH).</summary>
		public bool AwaitInside { get; private set; }
		/// <summary>The inside count is at or above InsideCloses (section 4 step 4).</summary>
		public bool Confirmed { get; private set; }
		/// <summary>The poke high (short) or poke low (long), extended while the episode lives.</summary>
		public double Extreme { get; private set; }
		public DateTime PokeTime { get; private set; }
		/// <summary>The 5-minute bar that completed the inside count (the pivot must be confirmed at or after it).</summary>
		public DateTime InsideDoneTime { get; private set; }
		public int Beyond { get; private set; }
		public int Inside { get; private set; }
		/// <summary>delta at the poke bar (logging).</summary>
		public double Delta { get; private set; }

		public _Ps03Episode(int side) { Side = side; Reset(); }

		/// <summary>Day reset (section 4 step 1): no episode, no awaitInside.</summary>
		public void Reset()
		{
			Active = false; AwaitInside = false; Confirmed = false;
			Extreme = double.NaN; PokeTime = DateTime.MinValue; InsideDoneTime = DateTime.MinValue;
			Beyond = 0; Inside = 0; Delta = double.NaN;
		}

		/// <summary>One new closed RTH 5-minute bar (time t, high, low, close) against the frozen prior value area. delta is NaN in the ATR5 warm-up.</summary>
		public EPs03Ev Bar(DateTime t, double high, double low, double close, double vah, double val, double delta, int maxBeyond, int insideNeed)
		{
			EPs03Ev ev = EPs03Ev.None;
			if (!Active)
			{
				if (AwaitInside)
				{
					if (!_Ps03Rules.StrictlyInside(close, val, vah)) return ev;
					AwaitInside = false;                                   // this bar is then tested as a possible new poke (section 4 step 3)
					ev |= EPs03Ev.AwaitCleared;
				}
				if (double.IsNaN(delta)) return ev | EPs03Ev.Warmup;
				if (!_Ps03Rules.PokeHit(Side, high, low, vah, val, delta)) return ev;
				Active = true; Confirmed = false; InsideDoneTime = DateTime.MinValue;
				Extreme = Side < 0 ? high : low; PokeTime = t; Delta = delta;
				Beyond = _Ps03Rules.BeyondClose(Side, close, vah, val) ? 1 : 0;   // the poke bar's own close counts once, either way
				Inside = _Ps03Rules.InsideClose(Side, close, vah, val) ? 1 : 0;
				ev |= EPs03Ev.Poke;
			}
			else
			{
				Extreme = Side < 0 ? Math.Max(Extreme, high) : Math.Min(Extreme, low);
				if (_Ps03Rules.BeyondClose(Side, close, vah, val)) { Beyond++; Inside = 0; }
				else if (_Ps03Rules.InsideClose(Side, close, vah, val)) Inside++;
				else Inside = 0;                                           // a close exactly on the edge is neither beyond nor inside
			}
			if (Beyond > maxBeyond)
			{
				Active = false; Confirmed = false; Inside = 0; AwaitInside = true;
				return ev | EPs03Ev.Accepted;
			}
			bool confirmed = Inside >= insideNeed;
			if (confirmed && !Confirmed) { Confirmed = true; InsideDoneTime = t; ev |= EPs03Ev.Confirmed; }
			else if (!confirmed && Confirmed) { Confirmed = false; ev |= EPs03Ev.Unconfirmed; }
			return ev;
		}
	}

	/// <summary>The day's PS-03 state (spec 29 section 4 steps 1, 6-8, section 5 pending lifecycle): the frozen prior value area, both episodes, the one
	/// attempt and the pending stop with its frozen prices.</summary>
	internal sealed class _Ps03Day
	{
		public DateTime Day { get; private set; }
		/// <summary>The level bar ran (section 4 step 1).</summary>
		public bool LevelRead { get; private set; }
		public bool HasLevel { get; private set; }
		public double Vah { get; private set; }
		public double Val { get; private set; }
		public double Poc { get; private set; }
		public readonly _Ps03Episode Up = new _Ps03Episode(-1), Down = new _Ps03Episode(+1);
		/// <summary>The day's one attempt is used (section 4 step 8).</summary>
		public bool Used { get; private set; }
		public bool Pending { get; private set; }
		public int Side { get; private set; }
		public double Trigger { get; private set; }
		public double Stop { get; private set; }
		/// <summary>The poke extreme frozen at the arm (new-extreme cancel, the structural stop).</summary>
		public double Extreme { get; private set; }
		public double T1 { get; private set; }
		public double Final { get; private set; }
		public int BarsSinceSend { get; private set; }

		public _Ps03Day() { Day = DateTime.MinValue; Reset(); }

		/// <summary>Section 4 step 1: a new trading day clears the level, both episodes and awaitInside flags, the attempt and the pending stop. True on a change.</summary>
		/// <summary>Run reset (StartCalc): the day key too, so the first bar rolls.</summary>
		public void Clear() { Reset(); Day = DateTime.MinValue; }

		public bool Roll(DateTime day)
		{
			if (day == Day) return false;
			Reset(); Day = day;
			return true;
		}

		public void Reset()
		{
			LevelRead = false; HasLevel = false; Vah = Val = Poc = double.NaN;
			Up.Reset(); Down.Reset();
			Used = false; Pending = false; Side = 0;
			Trigger = Stop = Extreme = T1 = Final = double.NaN; BarsSinceSend = 0;
		}

		public void SetLevel(double vah, double val, double poc) { LevelRead = true; HasLevel = true; Vah = vah; Val = val; Poc = poc; }
		/// <summary>A warmup / prior-crosses-roll level skip: nothing more today.</summary>
		public void NoLevel() { LevelRead = true; HasLevel = false; }

		public _Ps03Episode Episode(int side) { return side > 0 ? Down : Up; }

		/// <summary>Arms the stop entry: the attempt is used here; the entry life counts from this send.</summary>
		public void Arm(int side, double trigger, double stop, double extreme, double t1, double final)
		{
			Used = true; Pending = true; Side = side; Trigger = trigger; Stop = stop; Extreme = extreme; T1 = t1; Final = final; BarsSinceSend = 0;
		}
		/// <summary>Uses the attempt without a resting stop (side-off, a gate, trigger-passed, no-target, stop-beyond-entry at the arm).</summary>
		public void Spend() { Used = true; Pending = false; }
		/// <summary>Cancels the pending stop (back-beyond, new-extreme, expiry, a gate, size-0, the fill-bar stop-out). The attempt stays used.</summary>
		public void Cancel() { Pending = false; Used = true; }
		/// <summary>The pending stop filled.</summary>
		public void Filled() { Pending = false; Used = true; }
		/// <summary>A new closed RTH 5-minute bar while the stop is pending (after the first send).</summary>
		public void FiveMinuteClose() { if (Pending) BarsSinceSend++; }
	}
}

#if !PS03_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _PS_03_ConfirmedFailedBreak : _VolumeProfileFuturesBase
	{
		// Spec 29 section 8.1: typed nested enums.
		public enum ESide { Both, LongOnly, ShortOnly }                 // default Both
		public enum ETarget { PocThenEdge, Poc, OppositeEdge }          // default PocThenEdge (locked section 14 item 6)

		private const string ID = "PS-03";
		private const string RulesVersion = "spec29-rev1.2";
		private const int SignalDs = 2;                      // Data2 = 5-minute: pivots, closes, ATR5

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public ESide Side { get; set; }
		[Input] public ETarget Target { get; set; }
		[Input] public double T1ScalePct { get; set; }
		[Input] public double DeltaAtrLong { get; set; }
		[Input] public double DeltaAtrShort { get; set; }
		[Input] public int DeltaMinTicksLong { get; set; }
		[Input] public int DeltaMinTicksShort { get; set; }
		[Input] public int MaxClosesBeyondLong { get; set; }
		[Input] public int MaxClosesBeyondShort { get; set; }
		[Input] public int InsideClosesLong { get; set; }
		[Input] public int InsideClosesShort { get; set; }
		[Input] public int EntryValidBarsLong { get; set; }
		[Input] public int EntryValidBarsShort { get; set; }
		[Input] public int StopBufferTicksLong { get; set; }
		[Input] public int StopBufferTicksShort { get; set; }
		[Input] public int TargetOffsetTicksLong { get; set; }
		[Input] public int TargetOffsetTicksShort { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		public _PS_03_ConfirmedFailedBreak(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Side = ESide.Both; Target = ETarget.PocThenEdge;
			T1ScalePct = 0.5;
			DeltaAtrLong = 0.10; DeltaAtrShort = 0.10;
			DeltaMinTicksLong = 2; DeltaMinTicksShort = 2;
			MaxClosesBeyondLong = 1; MaxClosesBeyondShort = 1;
			InsideClosesLong = 2; InsideClosesShort = 2;
			EntryValidBarsLong = 2; EntryValidBarsShort = 2;
			StopBufferTicksLong = 1; StopBufferTicksShort = 1;
			TargetOffsetTicksLong = 1; TargetOffsetTicksShort = 1;
			NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "PS"; } }

		private IOrderPriced m_leStp, m_seStp;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_invalid, m_cfgLogged, m_floorResolved;
		private int m_floorTicks;
		private readonly _Ps03Day m_day = new _Ps03Day();
		private DateTime m_paSeen = DateTime.MinValue;

		// The last closed 5-minute Data2 bar (section 4 intra-bar step 3).
		private DateTime m_t5 = DateTime.MinValue;
		private double m_h5 = double.NaN, m_l5 = double.NaN, m_c5 = double.NaN;

		// Pending stop entry (spec 29 section 5).
		private bool m_armed;
		private int m_restQty;
		private double m_pWidened = double.NaN, m_sigHigh = double.NaN, m_sigLow = double.NaN;

		// Trade state.
		private bool m_inTrade, m_t1Hit;
		private int m_side, m_tradeQty;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR;

		protected override void Create()
		{
			base.Create();
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   // PriorRthProfile() reads the completed Own RTH profile
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;   // M-PA: 5-minute pivots on Data2 (locked section 14 item 4)
			GxOrderPrefix = "PS03"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650)
			m_leStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "PS03LE", EOrderAction.Buy));
			m_seStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "PS03SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   /* Analyst MC17 (A2-13): DevelopingSource is an [Input]; the chart's saved value replaces the Create() value, so re-apply it */ DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _Ps03Rules.InputProblems(T1ScalePct, DeltaAtrLong, DeltaAtrShort, DeltaMinTicksLong, DeltaMinTicksShort, MaxClosesBeyondLong, MaxClosesBeyondShort,
				InsideClosesLong, InsideClosesShort, EntryValidBarsLong, EntryValidBarsShort, StopBufferTicksLong, StopBufferTicksShort, TargetOffsetTicksLong, TargetOffsetTicksShort,
				NewsExitMinutes, NoEntryMinutesBeforeFlat);
			if (bad.Count > 0)
			{
				m_invalid = true;
				trace(ETraceLevel.Error, ID + " Error: invalid inputs, no trades this run: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_invalid = false; m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false;
			m_day.Clear(); m_paSeen = DateTime.MinValue;
			m_t5 = DateTime.MinValue; m_h5 = m_l5 = m_c5 = double.NaN;
			m_armed = false; m_restQty = 0; m_pWidened = double.NaN; m_sigHigh = m_sigLow = double.NaN;
			resetTrade();
		}

		private void resetTrade()
		{
			m_inTrade = false; m_t1Hit = false; m_side = 0; m_tradeQty = 0;
			m_fill = 0; m_mfe = 0; m_mae = 0; m_oneR = 0;
		}

		// Coder 2026-11-22 (Analyst native retest of #152: entries filled after the flat-by cutoff): no entry order is sent on or after
		// the cutoff bar (session end minus 5 minutes, early-close aware) until 18:00 ET; an order sent on that bar would fill after the cutoff.
		// Coder 2026-11-22 (owner 22:50 CT): catalogue 2.1 "no new entries after 15:30" as the NoEntryMinutesBeforeFlat input (default 25; 0 = off).
		private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }   // #146 date-aware cutoff

		/// <summary>Spec 29 section 4 intra-bar order: (0) the day reset, before exitBar and the pending-stop resend (I7, PS-19:503-504); (1) GxMinutesToNews,
		/// exitBar, the same-bar fill-and-stop check; (2) the Data2 guard; (3) one new closed 5-minute bar flag, the pending-stop cancels and resend; (4) the
		/// episodes, the pivot check and the arm, reusing the same new-bar flag.</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();
			DateTime et = ToEastern(Bars.Time[0]);
			TimeSpan closeEt = et.TimeOfDay;
			DateTime day = tradingDayKey(Bars.Time[0]);
			if (m_day.Roll(day)) newDay();                            // (0) before exitBar and the pending-stop resend (I7)
			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos);
			if (pos != 0) track();
			else if (GxInvalidate) GxInvalidate = false;              // no post-fill invalidation; cleared whenever flat (PS-07:632)
			GxMinutesToNews = minutesToNews();
			exitBar();                                                // (1)
			if (pos != 0) { afterExitBar(); return; }
			if (m_inTrade) onFlat();
			// Spec 29 section 5 (AV-11:850-851): while flat, armed && !GxArmed = the resting stop filled and was stopped out on the same bar: the attempt is used, nothing re-arms.
			if (m_armed && !GxArmed) { m_armed = false; m_restQty = 0; m_day.Cancel(); return; }
			if (m_invalid) return;
			if (!IsExist(2)) { logMissingData("Data2"); return; }     // (2) after exitBar, before any HtfClosedBar(2, ...) call (spec 29 section 2)
			bool new5 = readData2();                                  // (3) one new-bar flag for this Data1 bar
			setupBar(day, et, closeEt, new5);
		}

		/// <summary>Section 4 intra-bar step 3: a new closed 5-minute Data2 bar (M-MTF closed-bar rule through HtfClosedBar), read once per Data1 bar.</summary>
		private bool readData2()
		{
			DateTime t; double o, h, l, c, v;
			try { HtfClosedBar(SignalDs, 0, out t, out o, out h, out l, out c, out v); } catch (Exception) { return false; }
			if (t == m_t5) return false;
			m_t5 = t; m_h5 = h; m_l5 = l; m_c5 = c;
			return true;
		}

		/// <summary>Section 4 step 1 (I7): a new trading day. A stop still pending from the prior day is disarmed (exitDisarm when GxArmed while flat) and never
		/// resent; m_day.Roll already cleared the attempt, both episodes, both awaitInside flags and the level.</summary>
		private void newDay()
		{
			if (m_armed && GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
			m_armed = false; m_restQty = 0; m_pWidened = double.NaN; m_sigHigh = m_sigLow = double.NaN;
		}

		// ---- the setup (spec 29 section 4 steps 1-9, section 5a) ----

		/// <summary>Flat, Data2 present: the level bar, the pending stop (cancels, resend), the episodes on the new RTH 5-minute bar, the pivot and the arm.
		/// The PRICEACTION commit is consumed once per engine commit.</summary>
		private void setupBar(DateTime day, DateTime et, TimeSpan closeEt, bool new5)
		{
			if (!m_day.LevelRead)
			{
				if (!_Ps03Rules.LevelBar(IsRthValueBarEt(et), closeEt)) return;
				readLevel(day);
			}
			if (!m_day.HasLevel) return;
			TimeSpan et5 = new5 ? ToEastern(m_t5).TimeOfDay : TimeSpan.Zero;
			bool rth5 = new5 && tradingDayKey(m_t5) == day && _Ps03Rules.Rth5(et5);
			if (rth5) m_day.FiveMinuteClose();                        // the entry life counts RTH 5-minute closes after the first send
			if (m_day.Pending) pendingBar(day, closeEt, rth5, et5);
			if (rth5) updateEpisodes(et5);
			_Pivot ph, pl;
			newPivots(out ph, out pl);
			if (m_day.Pending) return;
			if (ph != null) offerPivot(day, closeEt, m_day.Up, ph);
			if (pl != null && !m_day.Pending) offerPivot(day, closeEt, m_day.Down, pl);
		}

		/// <summary>Section 4 step 1 / section 3, once per day on the level bar: the prior RTH value area, frozen for the day; warmup / prior-crosses-roll skip the day.</summary>
		private void readLevel(DateTime day)
		{
			VpExtra prior = null;
			try { prior = PriorRthProfile(); } catch (Exception) { prior = null; }
			// PriorRthProfile() does not stamp VpExtra.crossesRoll (only NakedPocs / Composite do), so the splice test also asks profileCrossesRoll directly.
			bool crosses = prior != null && (prior.crossesRoll || profileCrossesRoll(prior));
			double vah = prior != null ? prior.vah : double.NaN, val = prior != null ? prior.val : double.NaN, poc = prior != null ? prior.poc : double.NaN;
			string key = _Ps03Rules.LevelCheck(prior != null, vah, val, poc, crosses);
			string d = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
			if (traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, ID + " LEVEL day(" + d + ") vah(" + _Ps03Rules.Num(vah) + ") val(" + _Ps03Rules.Num(val) + ") poc(" + _Ps03Rules.Num(poc) + ") width(" + _Ps03Rules.Num(vah - val)
					+ ") crossesRoll(" + crosses + ")");
			if (key != null)
			{
				m_day.NoLevel();
				if (key == "warmup") logSkip(key, "day " + d + ": prior RTH profile(" + (prior != null) + ") vah(" + _Ps03Rules.Num(vah) + ") val(" + _Ps03Rules.Num(val) + ") poc(" + _Ps03Rules.Num(poc) + ") not usable");
				else logSkip(key, "day " + d + ": the prior RTH profile spans a roll splice");
				return;
			}
			m_day.SetLevel(vah, val, poc);
		}

		/// <summary>Section 4 steps 2-4 / 5a on a new closed RTH 5-minute bar: both episodes (upside = short, downside = long). ATR5 is read once, only when an
		/// idle episode can poke.</summary>
		private void updateEpisodes(TimeSpan et5)
		{
			double tick = orderTick(), atr = double.NaN;
			bool atrRead = false;
			foreach (_Ps03Episode ep in new[] { m_day.Up, m_day.Down })
			{
				int side = ep.Side;
				double delta = double.NaN;
				if (!ep.Active)
				{
					if (!atrRead) { atr = atr5(); atrRead = true; }
					delta = _Ps03Rules.Delta(side > 0 ? DeltaMinTicksLong : DeltaMinTicksShort, tick, side > 0 ? DeltaAtrLong : DeltaAtrShort, atr);
				}
				EPs03Ev ev = ep.Bar(m_t5, m_h5, m_l5, m_c5, m_day.Vah, m_day.Val, delta, side > 0 ? MaxClosesBeyondLong : MaxClosesBeyondShort, side > 0 ? InsideClosesLong : InsideClosesShort);
				logEpisode(ep, ev, et5, atr, tick);
			}
		}

		private void logEpisode(_Ps03Episode ep, EPs03Ev ev, TimeSpan et5, double atr, double tick)
		{
			if (ev == EPs03Ev.None) return;
			int side = ep.Side;
			string t = _Ps03Rules.Clock(et5);
			if ((ev & EPs03Ev.Warmup) != 0 && _Ps03Rules.PokeHit(side, m_h5, m_l5, m_day.Vah, m_day.Val, (side > 0 ? DeltaMinTicksLong : DeltaMinTicksShort) * tick))
				logSkip("warmup", "side(" + side + ") 5-minute bar " + t + " ET reached the edge but ATR5 is not warm (" + _Ps03Rules.AtrLength + " closed 5-minute true ranges needed): no poke");
			bool verbose = traceOn(ETraceLevel.Verbose);
			if ((ev & EPs03Ev.AwaitCleared) != 0 && verbose)
				trace(ETraceLevel.Verbose, ID + " REARM side(" + side + ") time(" + t + ") close(" + _Ps03Rules.Num(m_c5) + ") strictly inside value: a new poke may start");
			if ((ev & EPs03Ev.Poke) != 0 && verbose)
				trace(ETraceLevel.Verbose, ID + " POKE side(" + side + ") time(" + t + ") extreme(" + _Ps03Rules.Num(ep.Extreme) + ") delta(" + _Ps03Rules.Num(ep.Delta) + ") atr5(" + _Ps03Rules.Num(atr)
					+ ") beyond(" + ep.Beyond + ") inside(" + ep.Inside + ")");
			if ((ev & EPs03Ev.Accepted) != 0)
			{
				if (verbose) trace(ETraceLevel.Verbose, ID + " ACCEPTED side(" + side + ") time(" + t + ") awaitInside(true)");
				logSkip("accepted", "side(" + side + ") more than " + (side > 0 ? MaxClosesBeyondLong : MaxClosesBeyondShort) + " 5-minute closes beyond the " + (side > 0 ? "VAL" : "VAH")
					+ " at " + t + " ET: the poke was accepted; a new poke on this side needs a 5-minute close strictly inside value first");
			}
			if ((ev & EPs03Ev.Confirmed) != 0 && verbose)
				trace(ETraceLevel.Verbose, ID + " CONFIRMED side(" + side + ") time(" + t + ") inside(" + ep.Inside + ")");
			if ((ev & EPs03Ev.Unconfirmed) != 0 && verbose)
				trace(ETraceLevel.Verbose, ID + " UNCONFIRMED side(" + side + ") time(" + t + ") close(" + _Ps03Rules.Num(m_c5) + ") reset the inside count");
		}

		/// <summary>Section 3: ATR5, the simple mean of the last 14 closed 5-minute true ranges through HtfClosedBar(2, k) / (2, k + 1), NaN in warm-up;
		/// a bar whose predecessor is not exactly 5 minutes earlier uses high - low (spec 26 I14).</summary>
		private double atr5()
		{
			int n = _Ps03Rules.AtrLength;
			try
			{
				if (BarsOfData(SignalDs).CurrentBar < n + 2) return double.NaN;
				var t = new List<DateTime>(n + 1); var h = new List<double>(n + 1); var l = new List<double>(n + 1); var c = new List<double>(n + 1);
				for (int k = 0; k <= n; k++)
				{
					DateTime tk; double o, hk, lk, ck, v;
					HtfClosedBar(SignalDs, k, out tk, out o, out hk, out lk, out ck, out v);
					t.Add(tk); h.Add(hk); l.Add(lk); c.Add(ck);
				}
				return _Ps03Rules.MeanTrueRange(t, h, l, c, n);
			}
			catch (Exception) { return double.NaN; }
		}

		/// <summary>The PRICEACTION commit on Data2, consumed once (m_paSeen): the new layer-0 pivot high and / or low, else null.</summary>
		private void newPivots(out _Pivot high, out _Pivot low)
		{
			high = low = null;
			_PriceActionEngine pa = null;
			try { pa = PriceActionEngine; } catch (Exception) { }
			if (pa == null || !pa.IsWarm || pa.LastBarTime == m_paSeen) return;
			m_paSeen = pa.LastBarTime;
			if (pa.NewPivotHigh) high = pa.LastHigh(0);
			if (pa.NewPivotLow) low = pa.LastLow(0);
		}

		private static EPs03PivotLabel labelOf(_Pivot pv) { return pv.label == EPivotLabel.HL ? EPs03PivotLabel.HL : pv.label == EPivotLabel.LH ? EPs03PivotLabel.LH : EPs03PivotLabel.Other; }

		/// <summary>Section 4 steps 5-6 / 5a: a new pivot offered to a confirmed episode. A qualifying LH (long: HL) is the signal: attempt-used after the day's
		/// attempt, opening-block before 09:45 (the attempt is kept), no-confirm-bar when the confirming Data2 bar is not found (k &lt;= 12), else the arm.</summary>
		private void offerPivot(DateTime day, TimeSpan closeEt, _Ps03Episode ep, _Pivot pv)
		{
			int side = ep.Side;
			if (!ep.Active || !ep.Confirmed || tradingDayKey(pv.confirmTime) != day) return;
			string why = _Ps03Rules.PivotQualifies(side, labelOf(pv), pv.price, ep.Extreme, pv.extremeTime, ep.PokeTime, pv.confirmTime, ep.InsideDoneTime);
			if (why != null)
			{
				string what = "side(" + side + ") pivot " + pv.label + "(" + _Ps03Rules.Num(pv.price) + ") confirmed " + _Ps03Rules.Clock(ToEastern(pv.confirmTime).TimeOfDay) + " ET: " + why
					+ " (poke " + (side > 0 ? "low " : "high ") + _Ps03Rules.Num(ep.Extreme) + " at " + _Ps03Rules.Clock(ToEastern(ep.PokeTime).TimeOfDay) + " ET)";
				if (why == "not-lh" || why == "not-hl") logSkip(ETraceLevel.Verbose, why, what);
				else if (traceOn(ETraceLevel.Verbose)) trace(ETraceLevel.Verbose, ID + " PIVOT-REJECTED " + what);
				return;
			}
			if (m_day.Used) { logSkip("attempt-used", "side(" + side + ") " + (side > 0 ? "HL" : "LH") + "(" + _Ps03Rules.Num(pv.price) + ") after the day's one attempt"); return; }
			if (_Ps03Rules.OpeningBlock(closeEt)) { logSkip("opening-block", "side(" + side + ") " + (side > 0 ? "HL" : "LH") + "(" + _Ps03Rules.Num(pv.price) + ") on a bar closing " + _Ps03Rules.Clock(closeEt) + " ET before 09:45 ET: not armed, attempt kept"); return; }
			double h, l; int k;
			if (!confirmingBar(pv.confirmTime, out h, out l, out k))
			{
				logSkip(ETraceLevel.Verbose, "no-confirm-bar", "side(" + side + ") no Data2 bar at the confirm time " + _Ps03Rules.Clock(ToEastern(pv.confirmTime).TimeOfDay) + " ET within " + _Ps03Rules.ConfirmSearchMax + " closed bars: not armed, attempt kept");
				return;
			}
			armStop(day, closeEt, ep, pv, h, l, k);
		}

		/// <summary>Section 4 step 6: the confirming 5-minute bar is the closed Data2 bar whose time equals p.confirmTime, searched over HtfClosedBar(2, k), k &lt;= 12.</summary>
		private bool confirmingBar(DateTime t, out double high, out double low, out int ago)
		{
			high = low = double.NaN; ago = -1;
			try
			{
				for (int k = 0; k <= _Ps03Rules.ConfirmSearchMax; k++)
				{
					DateTime tk; double o, hk, lk, ck, v;
					HtfClosedBar(SignalDs, k, out tk, out o, out hk, out lk, out ck, out v);
					if (tk == t) { high = hk; low = lk; ago = k; return true; }
					if (tk < t) return false;
				}
			}
			catch (Exception) { }
			return false;
		}

		/// <summary>Section 4 steps 6-8, section 5: side, gates, trigger-passed (the current Data1 close), the targets, stop-beyond-entry, the cost floor, the sizer;
		/// the attempt is used; exitPlan in the same CalcBar as the first Send.</summary>
		private void armStop(DateTime day, TimeSpan closeEt, _Ps03Episode ep, _Pivot pv, double h, double l, int k)
		{
			int side = ep.Side;
			double tick = orderTick(), extreme = ep.Extreme;
			bool lng = side > 0;   // GX spec rev 1.3 §4.14.4 steps 1-2: the stop entry the harder way, the structural stop away from it
			double trigger = roundPx(EPriceRole.StopEntry, lng, _Ps03Rules.Trigger(side, h, l, tick));
			double structural = roundPx(EPriceRole.Stop, lng, _Ps03Rules.StructuralStop(side, extreme, side > 0 ? StopBufferTicksLong : StopBufferTicksShort, tick));
			double t1, final;
			EPs03Target mode = targetMode();
			_Ps03Rules.Targets(mode, side, m_day.Poc, m_day.Vah, m_day.Val, side > 0 ? TargetOffsetTicksLong : TargetOffsetTicksShort, tick, out t1, out final);
			t1 = roundPx(EPriceRole.Target, lng, t1); final = roundPx(EPriceRole.Target, lng, final);   // GX spec rev 1.3 §4.14.4 step 5: targets away from the entry (NaN stays NaN)
			m_sigHigh = h; m_sigLow = l;
			if (traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, ID + " SIGNAL side(" + side + ") time(" + _Ps03Rules.Clock(ToEastern(pv.confirmTime).TimeOfDay) + ") " + (side > 0 ? "hl(" : "lh(") + _Ps03Rules.Num(pv.price) + ") trigger(" + _Ps03Rules.Num(trigger)
					+ ") stop(" + _Ps03Rules.Num(structural) + ") t1(" + _Ps03Rules.Num(t1) + ") final(" + _Ps03Rules.Num(final) + ") confirmAgo(" + k + ") poke(" + _Ps03Rules.Num(extreme) + ")");
			var ctx = new Dictionary<string, string> { { "pivot", _Ps03Rules.Num(pv.price) }, { "poke", _Ps03Rules.Num(extreme) }, { "vah", _Ps03Rules.Num(m_day.Vah) }, { "val", _Ps03Rules.Num(m_day.Val) },
				{ "poc", _Ps03Rules.Num(m_day.Poc) }, { "t1", _Ps03Rules.Num(t1) }, { "final", _Ps03Rules.Num(final) }, { "target", Target.ToString() }, { "bar", _Ps03Rules.Clock(closeEt) } };
			if (sideOff(side)) { m_day.Spend(); logSkip("side-off", "side(" + side + ") blocked by Side(" + Side + "): not armed, attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			string g = gateKey(day);
			if (g != null) { m_day.Spend(); logSkip(g, "side(" + side + ") " + gateDetail(g, day) + ": not armed, attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			if (_Ps03Rules.TriggerPassed(side, Bars.Close[0], trigger)) { m_day.Spend(); logSkip("trigger-passed", "side(" + side + ") close(" + _Ps03Rules.Num(Bars.Close[0]) + ") already " + (side > 0 ? "at or above" : "at or below") + " the trigger(" + _Ps03Rules.Num(trigger) + ") (confirming bar " + k + " closed bars back): no stop, attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			if (!_Ps03Rules.TargetsOk(mode, side, t1, final, trigger, tick)) { m_day.Spend(); logSkip("no-target", "side(" + side + ") t1(" + _Ps03Rules.Num(t1) + ") final(" + _Ps03Rules.Num(final) + ") not at least 1 tick " + (side > 0 ? "above" : "below") + " the planned entry(" + _Ps03Rules.Num(trigger) + ") (Target " + Target + "): attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			if (!_Ps03Rules.StopOk(side, trigger, structural, tick)) { m_day.Spend(); logSkip("stop-beyond-entry", "side(" + side + ") stop(" + _Ps03Rules.Num(structural) + ") not at least 1 tick " + (side > 0 ? "below" : "above") + " the planned entry(" + _Ps03Rules.Num(trigger) + ")" + (double.IsNaN(structural) || double.IsInfinity(structural) ? " risk$/ct(n/a: no stop)" : !(side * (trigger - structural) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _Ps03Rules.Num(Math.Abs(trigger - structural) * bpv()) + ")") + ": attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, lng, _Ps03Rules.Widen(side, trigger, structural, m_floorTicks * tick));   // step 3: re-rounded, only further from the entry
			int q = proposeSize(side, trigger, structural, widened);
			m_day.Arm(side, trigger, structural, extreme, t1, final);   // the attempt is used here; the entry life counts from this first send
			if (q < 1) { m_day.Cancel(); sizeZero(side, trigger, widened); signal(side, trigger, widened, ctx, false); return; }
			m_pWidened = widened; m_restQty = 0;
			if (!sendStop(q)) return;
			armed(side > 0 ? "PS03LE" : "PS03SE", side, trigger, structural, m_pWidened, q, ctx);
		}

		/// <summary>A closed Data1 bar while the stop is pending (the fill check already done): on a new RTH 5-minute bar back-beyond, new-extreme and expiry;
		/// then the gates, proposeSize and the resend (exitPlan again whenever q != m_restQty || !GxArmed).</summary>
		private void pendingBar(DateTime day, TimeSpan closeEt, bool rth5, TimeSpan et5)
		{
			int side = m_day.Side, valid = side > 0 ? EntryValidBarsLong : EntryValidBarsShort;
			if (rth5)
			{
				string c = _Ps03Rules.PendingCancel(side, m_c5, m_h5, m_l5, m_day.Vah, m_day.Val, m_day.Extreme);
				if (c == "back-beyond") { cancelPending(c, "side(" + side + ") 5-minute close(" + _Ps03Rules.Num(m_c5) + ") at " + _Ps03Rules.Clock(et5) + " ET back " + (side > 0 ? "below VAL(" + _Ps03Rules.Num(m_day.Val) : "above VAH(" + _Ps03Rules.Num(m_day.Vah)) + "): pending stop cancelled"); return; }
				if (c == "new-extreme") { cancelPending(c, "side(" + side + ") 5-minute " + (side > 0 ? "low(" + _Ps03Rules.Num(m_l5) + ") below" : "high(" + _Ps03Rules.Num(m_h5) + ") above") + " the poke extreme(" + _Ps03Rules.Num(m_day.Extreme) + ") at " + _Ps03Rules.Clock(et5) + " ET: pending stop cancelled"); return; }
				if (_Ps03Rules.Expired(m_day.BarsSinceSend, valid)) { cancelPending("expired", "side(" + side + ") stop(" + _Ps03Rules.Num(m_day.Trigger) + ") not filled within EntryValidBars(" + valid + ") 5-minute closes of the first send (5-minute close " + _Ps03Rules.Clock(et5) + " ET): pending stop cancelled"); return; }
			}
			string g = gateKey(day);
			if (g != null) { cancelPending(g, "side(" + side + ") " + gateDetail(g, day) + ": pending stop cancelled, attempt used"); return; }
			int q = proposeSize(side, m_day.Trigger, m_day.Stop, m_pWidened);
			if (q < 1) { cancelPending("size-0", "side(" + side + ") pending stop(" + _Ps03Rules.Num(m_day.Trigger) + ") risk$/ct(" + _Ps03Rules.Num(Math.Abs(m_day.Trigger - m_pWidened) * bpv()) + ") sizer q 0 (see the SIZE line for the binding cap): stop cancelled, attempt used"); return; }
			sendStop(q);
		}

		/// <summary>exitPlan when the quantity changed or GX is not armed, then the stop Send through the entry cut-off.</summary>
		private bool sendStop(int q)
		{
			int side = m_day.Side;
			string name = side > 0 ? "PS03LE" : "PS03SE";
			double trigger = m_day.Trigger;
			if (q != m_restQty || !GxArmed)
			{
				configureGx(trigger, m_day.T1, m_day.Final);
				double gxStop = exitPlan(side > 0, trigger, m_day.Stop, q, market(m_day.Stop), name);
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
			m_day.Cancel();
			m_armed = false; m_restQty = 0;
			if (GxArmed) exitDisarm();
			logSkip(key, detail);
		}

		private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }   // spec 29 section 4 step 7 / section 7 (PS-24:763)

		/// <summary>The entry gates of spec 29 section 4 step 7 (roll window, EventBlackout, news window, entry cut-off): null when open, else the skip key.</summary>
		private string gateKey(DateTime day)
		{
			if (rollDay(day)) return "roll-window";
			if (EventBlackout) return "event-blackout";
			if (newsWindow()) return "news";
			if (!entryOpen()) return "entry-cutoff";
			return null;
		}

		private string gateDetail(string key, DateTime day)
		{
			TimeSpan et = ToEastern(Bars.Time[0]).TimeOfDay;
			if (key == "roll-window") return "trading day " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " is a roll-window day (G0-c)";
			if (key == "event-blackout") return "tier-1 blackout -2/+10 at " + _Ps03Rules.Clock(et) + " ET";
			if (key == "news") return "minutesTo(" + _Ps03Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + ")";
			return "bar " + _Ps03Rules.Clock(et) + " ET at or after the entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + ")";
		}

		private bool sideOff(int side) { return _Ps03Rules.SideOff(side, Side != ESide.ShortOnly, Side != ESide.LongOnly); }

		private EPs03Target targetMode() { return Target == ETarget.Poc ? EPs03Target.Poc : Target == ETarget.OppositeEdge ? EPs03Target.OppositeEdge : EPs03Target.PocThenEdge; }

		// ---- GX (spec 29 section 5) ----

		private void configureGx(double plannedEntry, double t1, double final)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.T1Mode = ET1Mode.Trigger;   // the default, set explicitly (N2)
			GxConfig.T1Unit = ETriggerUnit.Points;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			if (targetMode() == EPs03Target.PocThenEdge)
			{
				GxConfig.TargetMode = ETargetMode.ScaleOutThenRunner;
				GxConfig.T1Value = Math.Abs(t1 - plannedEntry);          // T1 at the prior POC
				GxConfig.T1ScalePct = T1ScalePct;
				GxConfig.FinalTargetValue = Math.Abs(final - plannedEntry); // the runner at the opposite edge inside by TargetOffsetTicks
			}
			else
			{
				GxConfig.TargetMode = ETargetMode.SingleTarget; GxConfig.T1Value = 0;
				GxConfig.FinalTargetValue = Math.Abs(final - plannedEntry); // Poc: the prior POC; OppositeEdge: the opposite edge
			}
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = -1;   // 15:55 ET (RTH close - 5 min, early-close aware)
			GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;
			GxConfig.MaxHoldDays = 0;
			GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;
			GxConfig.NewsExitMinutes = NewsExitMinutes;
			GxConfig.ExitControl = EExitControl.None;
		}

		private ExitMarket market(double structural)
		{
			ExitMarket mkt = new ExitMarket();
			mkt.Tick = orderTick(); mkt.FloorTicks = m_floorTicks;
			try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			mkt.EntryStop = structural; mkt.SignalLow = m_sigLow; mkt.SignalHigh = m_sigHigh;   // the confirming 5-minute bar
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);   // Data1 minutes: GX steps on every closed Data1 bar
			return mkt;
		}

		// ---- position ----

		private void onFill(int pos)
		{
			m_inTrade = true; m_t1Hit = false;
			m_side = pos > 0 ? +1 : -1;
			if (m_day.Pending) m_day.Filled();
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
			if (p.T1Filled) m_t1Hit = true;
		}

		private void onFlat()
		{
			string r = GxLastCloseReason ?? "";
			if (string.IsNullOrEmpty(r)) r = Environment.ApplicationCode == EApplicationCode.Portfolio ? "MM" : "UNKNOWN";
			double pnl = NetProfit - m_netAtEntry;
			double rDollars = m_oneR * bpv() * Math.Max(1, m_tradeQty);   // R from the floor-widened stop GX placed (N3)
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Ps03Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") t1Hit(" + m_t1Hit + ") plannedR$(" + _Ps03Rules.Num(rDollars) + ") pnl$(" + _Ps03Rules.Num(pnl) + ")");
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
			journalArm(name, entry, widened, m_day.Final, ctx);
			trace(ETraceLevel.Journal, ID + " ARM " + name + " side(" + side + ") entry(" + _Ps03Rules.Num(entry) + ") stop(" + _Ps03Rules.Num(structural) + ") widenedStop(" + _Ps03Rules.Num(widened) + ") t1("
				+ _Ps03Rules.Num(m_day.T1) + ") final(" + _Ps03Rules.Num(m_day.Final) + ") qty(" + q + ") R$(" + _Ps03Rules.Num(q * Math.Abs(entry - widened) * bpv()) + ") floorTicks(" + m_floorTicks
				+ ") validBars(" + (side > 0 ? EntryValidBarsLong : EntryValidBarsShort) + " x 5m)");
		}

		private void sizeZero(int side, double entry, double widened)
		{
			logSkip("size-0", "side(" + side + ") stop entry(" + _Ps03Rules.Num(entry) + ") widenedStop(" + _Ps03Rules.Num(widened) + ") risk$/ct(" + _Ps03Rules.Num(Math.Abs(entry - widened) * bpv()) + ") (see the SIZE line for the binding cap): attempt used");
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
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") target(" + Target + ") t1Scale(" + _Ps03Rules.Num(T1ScalePct) + ") insideCloses(" + InsideClosesLong + "/" + InsideClosesShort
				+ ") maxClosesBeyond(" + MaxClosesBeyondLong + "/" + MaxClosesBeyondShort + ") delta(max(" + DeltaMinTicksLong + "/" + DeltaMinTicksShort + " ticks, " + _Ps03Rules.Num(DeltaAtrLong) + "/" + _Ps03Rules.Num(DeltaAtrShort)
				+ " x ATR5)) validBars(" + EntryValidBarsLong + "/" + EntryValidBarsShort + ") stopBuffer(" + StopBufferTicksLong + "/" + StopBufferTicksShort + ") targetOffset(" + TargetOffsetTicksLong + "/" + TargetOffsetTicksShort
				+ ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ") signal(Data2 5-minute) session(flat-by 15:55 ET, cut-off " + NoEntryMinutesBeforeFlat + " min) newsExitMin("
				+ (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off") + ") sizing(" + SizingMode + " risk " + _Ps03Rules.Num(RiskPct) + ") family(" + PortfolioFamily + ")");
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
