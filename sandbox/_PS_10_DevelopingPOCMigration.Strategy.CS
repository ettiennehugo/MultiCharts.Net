// ## 1. Identity
// Catalogue ID: PS-10
// ID mapping: PS-10 -> _PS_10_DevelopingPOCMigration.Strategy.CS (class _PS_10_DevelopingPOCMigration).
// Name: PS-10 developing-POC migration join (VAH-as-support pullback)
// Header version: 2
// Rules version: specs/strategies/27-ps-10-developing-poc-migration-join.md Rev 1.2 (locked 2026-12-27). Full-spec rebuild in place of the 2026-11-15 sandbox port.
// Study class: _PS_10_DevelopingPOCMigration
// File: sandbox/_PS_10_DevelopingPOCMigration.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/27-ps-10-developing-poc-migration-join.md Rev 1.2 (catalogue PS-10 with merged A2-18, sections 2.1-2.3; programme overview rev 1.49
// sections 3-8, 7.6a, 7.9; spec 11 sections 4-5 for the confirmed-HL buy-stop and the pending-stop lifecycle).
// Taken from the source: the developing (Own RTH) POC migrated at least MigrationAtrLong (3.0) x ATR5 above the IB-end POC, tested at the HL's confirmation bar
// (not latched); only 5-minute pivots confirmed on RTH bars closing strictly after 11:00 ET; the first confirmed layer-0 5-minute HL within
// delta = max(2 ticks, 0.10 x ATR5) of the developing VAH (EntryLevel Poc: the developing POC); a buy-stop 1 tick above the confirming 5-minute bar valid 2
// five-minute bars, cancelled on a 5-minute close below the HL, trigger-passed when the current Data1 close is already at or above it; the stop the nearer of
// dev VAL - 1 tick and HL - 1 tick, widened to the cost floor; the target session high + 0.5 x IB range (or the EX-05 trail); flat by 15:55 ET; the short side
// is the mechanical mirror (downward migration, LH within delta of the developing VAL).
// Research assumption: none beyond the locked spec 27 section 14 decisions (all nine locked by Ettienne 2026-12-27). A2-18 (sVWAP-lag variant B) is not built.
// The port (Gate / entryGateNeeds, ExitMode EGxPreset / honorExit, hostGate / entryCutoff, sandboxBook / RestingEntry, RangeProfiles / RangeProfileAfter,
// requireRing / lbBar, the 1-minute ATR and 5-minute bars built from Data1) is replaced by this rebuild; the file and class name are kept (spec 27 section 14 item 8).
//
// ## 3. Hypothesis
// Mechanism: when the developing POC migrates, the bulk of today's business is being done at higher prices; late shorts at the old value are offside and the
// developing VAH turns into the floor that new business defends (catalogue PS-10; Keller B1 "POC migration ratifies the move"; a hypothesis).
// Link: specs/strategies/27-ps-10-developing-poc-migration-join.md section 1. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: on the first closed Data1 bar of the trading day with Session.ibComplete (the 10:30 ET bar) the developing Own RTH POC is stored as the IB-end POC.
// Afterwards, on each new PRICEACTION commit on Data2 with a new layer-0 pivot low labelled HL whose confirmation 5-minute bar is an RTH bar closing strictly
// after MigrationStartHHMM (11:00 ET), the developing profile and ATR5 are read on that Data1 bar: dev POC - IB POC >= MigrationAtrLong x ATR5 and
// |HL - dev VAH| <= delta qualify. The first qualifying HL arms a buy-stop 1 tick above the confirming 5-minute bar (found by p.confirmTime, k <= 12) unless the
// current Data1 close is already at or above it. Short: the mirror (LH, dev VAL, sell-stop 1 tick below the confirming bar's low).
// Management: none from the host beyond the EX-05 trail level in the Trail variant; no break-even, no adds, no time stop.
// Exit: GX stop PS10LS / PS10SS, target PS10LT / PS10ST (ExitMode Target), market exits PS10LX / PS10SX (flat by 15:55 ET, news exit when NewsExitMinutes > 0).
// The host sends no exit order of its own; exitPlan is called in the same CalcBar as the first stop Send.
//
// ## 5. Timing
// Signal evaluated: closed Data1 bars only. CalcBar returns unless Bars.Status is EBarState.Close. Intra-bar order (spec 27 section 4): (0) the day reset
// (tradingDayKey) before exitBar and the pending-stop resend; (1) GxMinutesToNews = minutesToNews(), exitBar; (2) the Data2 guard before any HtfClosedBar(2, ...)
// read; (3) the pending-stop fill check (armed && !GxArmed), the one new 5-minute bar flag, the pending stop's cancel checks and resend; (4) the setup and the arm,
// reusing the same new-bar flag.
// Order sent: stop PS10LE / PS10SE on the Data1 bar where the qualifying pivot is committed, re-sent on every closed Data1 bar while pending.
// Can fill: a later Data1 bar for the resting stop. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: one attempt per trading day, both sides together. The attempt is used when the stop entry is first armed, or by a side-off, gate, trigger-passed,
// no-target, stop-beyond-entry or size-0 skip at the arm. HLs that fail the migration or level test, and a no-confirm-bar skip, do not use it.
// Same session after a stop: no. A cancelled or expired stop does not give the attempt back.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; NQ, CL and GC as replication, each with its own RTH clock from the M-INSTR row (catalogue PS-10, programme overview section 6 item 8).
// MiniPC dxFeed has no 2024 1-minute @CL / @GC history. Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 5-minute. Data3 = 1-day (AdvDataStream).
// Data1: @ES 1-minute, 24h Globex template, dxFeed continuous unadjusted (the developing Own RTH profile, Session, GX). Tests use data through 2024-12-31 only.
// Data2: @ES 5-minute, same symbol and template: the PRICEACTION pivots (PriceActionConfig.dataStream = 2), the closed 5-minute bars (HtfClosedBar) and ATR5.
// Required: no Data2 logs the missing series (after exitBar, so an open trade keeps GX) and trades nothing.
// Further series: a 1-day series as Data3 for ThreeCap only (the research chart sets AdvDataStream = 3; the input default stays 0 = not set). M-DAILY is not used.
// Warmup: the developing Own RTH profile with poc > 0 and vah > val, the IB-end POC (10:30 ET), ATR5 (14 closed 5-minute true ranges), a warm PRICEACTION engine.
//
// ## 9. Entry and filters
// All of these must be true: an IB-end POC today, a confirmed 5-minute HL (short: LH) on an RTH bar closing strictly after MigrationStartHHMM, a usable developing
// profile and ATR5 at that bar, the migration (dev POC - IB POC >= MigrationAtrLong x ATR5; short: IB POC - dev POC >= MigrationAtrShort x ATR5), the pivot within
// delta of the level (VAH / VAL or POC), the confirming bar found, the Side input allows the side, not a roll-window day (IsRollWindow(day) || rollOn(1)), no
// EventBlackout, not inside the NewsExitMinutes window, the entry cut-off open, flat, the attempt unused, the Data1 close not already at or beyond the trigger,
// the target at least 1 tick beyond the planned entry (Target), the stop at least 1 tick behind it, and a sizer q of at least 1.
// Skip when: warmup, no-profile, no-ib-poc, no-migration, not-at-level, no-confirm-bar, trigger-passed, no-target, stop-beyond-entry, hl-broken, expired,
// roll-window, news, event-blackout, side-off, size-0, attempt-used, entry-cutoff (plus plan-rejected when GX refuses a plan): rate-limited Info lines through
// logSkip, each naming the condition; no-migration and not-at-level also write a Verbose PS-10 PIVOT line per pivot.
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, entry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview section 7.8.1), or FixedContracts
// in the mechanics mode, on the arming bar and every pending bar.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips
// with a rate-limited size-0 line (risk$ per contract, the SIZE line names the binding cap), never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: PS10LE / PS10SE (stop, Contracts.UserSpecified with q in Send).
// Exit orders: GX only (prefix PS10): PS10LS / PS10SS stop, PS10LT1 / PS10ST1 (unused with SingleTarget), PS10LT / PS10ST target, PS10LX / PS10SX market exits,
// PS10LF / PS10SF protective stops. The host creates no exit orders.
// Fill assumption: a stop rests until filled, cancelled or expired. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: GxMinutesToNews = minutesToNews() and exitBar on every closed Data1 bar; in the Trail variant the EX-05 level (GxTrailLow / GxTrailHigh) follows
// confirmed 5-minute HLs (short: LHs) whose extreme is after the fill. No break-even, no partial, no adds.
//
// ## 13. Exits
// Hard stop: the nearer of dev VAL - StopBufferTicksLong ticks and HL - StopBufferTicksLong ticks (short: the nearer of dev VAH + and LH + StopBufferTicksShort
// ticks), read at the arm bar, widened to optionalCostFloor(1) ticks from the planned entry when shorter; GX EntryProvided.
// Target: ExitMode Target: GX SingleTarget, FinalTargetUnit Points, FinalTargetValue = |Session.rthHigh + TargetIbLong x Session.IbRange - planned entry| (short:
// Session.rthLow - TargetIbShort x IbRange), read at the arm bar and frozen; no-target skip when not at least 1 tick beyond the planned entry. ExitMode Trail: no
// target, GX BarExtreme trail started immediately on the EX-05 level (GxTrailLow / GxTrailHigh = -inf / +inf until a confirmed pivot after the fill; the raw
// pivot price, GX adds the tick).
// Time exit: flat by 15:55 ET (GxConfig.SessionExit = FlatBy, FlatByHHMM = -1, early-close aware); TimeStopBars / TimeStopMinutes / MaxHoldDays 0. No overnight hold.
// Invalidation: before the fill, a 5-minute close below the HL (short: above the LH; hl-broken), expiry after EntryValidBars new 5-minute closes from the first
// send, a gate or size-0 cancels the pending stop (exitDisarm when GxArmed, logged). No post-fill invalidation exit.
//
// ## 14. Regimes
// Suitable: trend days whose developing POC migrates away from the IB value and pulls back to the developing value edge after 11:00 ET.
// Unsuitable: P-shaped short-covering days (the POC migrates but the move is exhausted; catalogue "Fails when"), roll-window days, tier-1 news windows.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "PS").
// Engines enabled: F-DEV (RthProfile(): DevelopingSource Own, OwnProfileWindow Rth, re-applied in StartCalc before base.StartCalc), F-SESS (Session.ibComplete,
// IbRange, ibHigh, ibLow, rthHigh, rthLow, tradingDayKey, IsRthValueBarEt), M-PA (PriceActionConfig.enabled, dataStream 2), M-MTF (HtfClosedBar on Data2,
// HtfStreams = Data2), M-EVENT (T1 -2/+10), M-INSTR (cost floor, margin row), embedded GX. M-DAILY is not used (NeedsDaily stays false).
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10 (no flatten). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; 5-minute closes and pivots are read only from closed Data2 bars (HtfClosedBar, PRICEACTION commits);
// a pivot is used only from its confirmation bar.
// Repaint: Not applicable (closed bars only).
// Survivorship: Not applicable
// Rolls: no entry on a roll-window day (IsRollWindow(day) || rollOn(1)); the developing RTH profile and the IB POC live within one RTH session, so no level spans
// a splice; all state is cleared at the day reset. Continuous unadjusted data.
// Data quality: RTH 5-minute bars are tested by ET close time (IsRthValueBarEt: close in (09:30, 16:00], early close aware), never IsRth(). ATR5 runs on the 24h
// Data2 series (overnight bars included); a true range whose bar k and bar k + 1 are not exactly one Data2 bar apart (halt, missing bar, the daily break) uses
// high - low of bar k instead of the previous close.
// Other: the developing profile is approximate on 1-minute bars (parity-checked in W-T).
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core is fixed; the registered sweep is MigrationAtrLong / MigrationAtrShort {2, 3} x EntryLevel {Vah, Poc} (4 cells per side);
// ExitMode Trail is a variant, not a sweep cell.
//
// Input: Side
// Purpose: direction filter (spec 27 section 4 step 8; locked section 14 item 6).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly drops the short (downward migration) setup, ShortOnly the long setup; a blocked side logs side-off at the arm and uses the day's one attempt,
// so LongOnly trades exactly the long subset of Both.
// Interactions: the one attempt per day is shared by both sides.
// Fixed or research-tuned: fixed
//
// Input: EntryLevel
// Purpose: the developing level the pullback pivot must touch (spec 27 section 4 step 4; locked section 14 item 3).
// Default: Vah
// Units: enum EEntryLevel { Vah, Poc }
// Range: Vah, Poc
// Effect: Vah tests the HL against the developing VAH (short: the LH against the developing VAL); Poc tests both sides against the developing POC.
// Interactions: DeltaAtrLong / DeltaAtrShort and DeltaMinTicksLong / DeltaMinTicksShort set the proximity band around the level.
// Fixed or research-tuned: research-tuned (sweep axis {Vah, Poc})
//
// Input: ExitMode
// Purpose: the exit rule (spec 27 section 5; section 8.1).
// Default: Target
// Units: enum EExitMode { Target, Trail }
// Range: Target, Trail
// Effect: Target exits at Session.rthHigh + TargetIbLong x IbRange (short: rthLow - TargetIbShort x IbRange) through a GX SingleTarget; Trail has no target and trails
// GX BarExtreme under confirmed 5-minute HLs (short: above LHs) after the fill (EX-05, PS-25 wiring).
// Interactions: TargetIbLong / TargetIbShort and the no-target skip matter only with Target; both keep the structural stop and the 15:55 ET flat-by.
// Fixed or research-tuned: research-tuned (variant, not a sweep cell)
//
// Input: MigrationStartHHMM
// Purpose: the start of the signal window (spec 27 section 4 step 3; locked section 14 item 4).
// Default: 1100
// Units: ET HHMM of the 5-minute confirmation bar's close time
// Range: a valid HHMM with 1031 <= value <= 1530 (outside throws ArgumentException in StartCalc)
// Effect: only pivots confirmed on RTH 5-minute bars closing strictly after this time are evaluated (default: the first is the 11:05 bar).
// Interactions: the entry cut-off (NoEntryMinutesBeforeFlat) ends the window; the IB-end POC is read at 10:30 ET, before the window opens.
// Fixed or research-tuned: fixed (catalogue PS-10 "after 11:00")
//
// Input: MigrationAtrLong
// Purpose: the minimum upward developing-POC migration from the IB-end POC (spec 27 section 4 step 4; locked section 14 item 2).
// Default: 3.0
// Units: multiples of ATR5 (14 closed 5-minute true ranges, simple mean)
// Range: greater than 0 (0 or less is invalid: an Error line, no trades this run)
// Effect: a long needs dev POC - IB POC >= MigrationAtrLong x ATR5 at the HL's confirmation bar (not latched: a POC that migrated and fell back does not qualify).
// Interactions: ATR5 warm-up; EntryLevel (the level tested after the migration).
// Fixed or research-tuned: research-tuned (sweep {2, 3})
//
// Input: MigrationAtrShort
// Purpose: the minimum downward developing-POC migration from the IB-end POC (spec 27 section 5a).
// Default: 3.0
// Units: multiples of ATR5
// Range: greater than 0 (0 or less is invalid: an Error line, no trades this run)
// Effect: a short needs IB POC - dev POC >= MigrationAtrShort x ATR5 at the LH's confirmation bar (not latched).
// Interactions: ATR5 warm-up; EntryLevel.
// Fixed or research-tuned: research-tuned (sweep {2, 3})
//
// Input: DeltaAtrLong
// Purpose: the ATR part of the long proximity band delta (catalogue section 2.1).
// Default: 0.10
// Units: multiples of ATR5
// Range: 0 or more (negative is invalid: an Error line, no trades this run)
// Effect: delta = max(DeltaMinTicksLong x tick, DeltaAtrLong x ATR5); the HL qualifies when |HL - level| <= delta (boundary inclusive).
// Interactions: DeltaMinTicksLong (the floor of delta); EntryLevel.
// Fixed or research-tuned: fixed (catalogue section 2.1)
//
// Input: DeltaAtrShort
// Purpose: the ATR part of the short proximity band delta (catalogue section 2.1).
// Default: 0.10
// Units: multiples of ATR5
// Range: 0 or more (negative is invalid: an Error line, no trades this run)
// Effect: delta = max(DeltaMinTicksShort x tick, DeltaAtrShort x ATR5); the LH qualifies when |LH - level| <= delta (boundary inclusive).
// Interactions: DeltaMinTicksShort; EntryLevel.
// Fixed or research-tuned: fixed (catalogue section 2.1)
//
// Input: DeltaMinTicksLong
// Purpose: the minimum long proximity band (catalogue section 2.1).
// Default: 2
// Units: ticks
// Range: 0 or more (negative is invalid: an Error line, no trades this run)
// Effect: delta is never smaller than DeltaMinTicksLong ticks.
// Interactions: DeltaAtrLong.
// Fixed or research-tuned: fixed (catalogue section 2.1)
//
// Input: DeltaMinTicksShort
// Purpose: the minimum short proximity band (catalogue section 2.1).
// Default: 2
// Units: ticks
// Range: 0 or more (negative is invalid: an Error line, no trades this run)
// Effect: delta is never smaller than DeltaMinTicksShort ticks.
// Interactions: DeltaAtrShort.
// Fixed or research-tuned: fixed (catalogue section 2.1)
//
// Input: EntryValidBarsLong
// Purpose: the life of the pending long buy-stop (spec 27 section 5; locked section 14 item 7).
// Default: 2
// Units: new closed 5-minute bars after the first send
// Range: 1 to 12 (outside is invalid: an Error line, no trades this run)
// Effect: the stop is cancelled (expired) once this many new 5-minute closes have arrived without a fill.
// Interactions: a 5-minute close below the HL cancels earlier (hl-broken); the gates cancel on any resend bar.
// Fixed or research-tuned: fixed
//
// Input: EntryValidBarsShort
// Purpose: the life of the pending short sell-stop (spec 27 section 5a).
// Default: 2
// Units: new closed 5-minute bars after the first send
// Range: 1 to 12 (outside is invalid: an Error line, no trades this run)
// Effect: the stop is cancelled (expired) once this many new 5-minute closes have arrived without a fill.
// Interactions: a 5-minute close above the LH cancels earlier (hl-broken); the gates cancel on any resend bar.
// Fixed or research-tuned: fixed
//
// Input: StopBufferTicksLong
// Purpose: the buffer beyond the developing VAL and the HL for the long stop (spec 27 section 5).
// Default: 1
// Units: ticks
// Range: 0 or more (negative is invalid: an Error line, no trades this run)
// Effect: stop = max(dev VAL - buffer, HL - buffer), the nearer to the entry; skip stop-beyond-entry when it is not at least 1 tick below the planned entry.
// Interactions: the cost floor widens a shorter stop; the sizer's qR uses the widened distance.
// Fixed or research-tuned: fixed (catalogue PS-10)
//
// Input: StopBufferTicksShort
// Purpose: the buffer beyond the developing VAH and the LH for the short stop (spec 27 section 5a).
// Default: 1
// Units: ticks
// Range: 0 or more (negative is invalid: an Error line, no trades this run)
// Effect: stop = min(dev VAH + buffer, LH + buffer), the nearer to the entry; skip stop-beyond-entry when it is not at least 1 tick above the planned entry.
// Interactions: the cost floor widens a shorter stop; the sizer's qR uses the widened distance.
// Fixed or research-tuned: fixed (catalogue PS-10)
//
// Input: TargetIbLong
// Purpose: the long target beyond the session high (spec 27 section 5).
// Default: 0.5
// Units: multiples of the IB range (Session.IbRange)
// Range: greater than 0 (0 or less is invalid: an Error line, no trades this run)
// Effect: target = Session.rthHigh + TargetIbLong x IbRange, read at the arm bar and frozen (ExitMode Target).
// Interactions: ExitMode (unused with Trail); the no-target skip.
// Fixed or research-tuned: fixed (catalogue PS-10)
//
// Input: TargetIbShort
// Purpose: the short target beyond the session low (spec 27 section 5a).
// Default: 0.5
// Units: multiples of the IB range (Session.IbRange)
// Range: greater than 0 (0 or less is invalid: an Error line, no trades this run)
// Effect: target = Session.rthLow - TargetIbShort x IbRange, read at the arm bar and frozen (ExitMode Target).
// Interactions: ExitMode (unused with Trail); the no-target skip.
// Fixed or research-tuned: fixed (catalogue PS-10)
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
// Effect: no entry order is sent when its fill bar would end within this many minutes of the date-aware flat-by cutoff; a pending stop is cancelled there (entry-cutoff).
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
// catalogue-default: judge this file by its catalogue kill (the POC-migration filter adds < 0.05 R over the same pullback without it; K-FL VAH shift +/-0.5 x ATR5
// offline), catalogue section 2.3, per-side reporting. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/Ps10Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified.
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
// journalArm name: PS10LE / PS10SE.
// logSignal tag: PS-10
// Skip / flatten lines: PS-10 CFG / IB / PIVOT (Verbose) / SIGNAL / ARM / TRAIL / EXIT, and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the CFG / IB / SIGNAL and skip lines; Verbose adds PIVOT). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together,
// also rename the internal _Ps10Rules, _Ps10Day and EPs10PivotLabel.
// The pure rules (_Ps10Rules, _Ps10Day) compile off-MC under PS10_OFFMC for tests/Ps10Tests; the strategy class is behind #if !PS10_OFFMC.
// No sandbox file derives from this class.
// IOG is disabled.


using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>PS-10 pivot label, mapped from EPivotLabel by the strategy (keeps the rules MultiCharts-free).</summary>
	internal enum EPs10PivotLabel { HL, LH, Other }

	/// <summary>PS-10 rules that do not touch MultiCharts (spec 27 sections 3, 4, 5, 5a, 8). tests/Ps10Tests compiles this file with PS10_OFFMC.</summary>
	internal static class _Ps10Rules
	{
		/// <summary>ATR5: the simple mean of the last 14 closed 5-minute true ranges (locked section 14 item 2).</summary>
		public const int AtrLength = 14;
		/// <summary>Section 4 step 5 (I8): the confirming 5-minute bar is searched at HtfClosedBar(2, k) for k &lt;= 12.</summary>
		public const int MaxConfirmK = 12;
		public const int MinValidBars = 1, MaxValidBars = 12, MinStartHhmm = 1031, MaxStartHhmm = 1530;

		/// <summary>The true range of bar k against bar k + 1's close.</summary>
		public static double TrueRange(double high, double low, double prevClose)
		{
			return Math.Max(high - low, Math.Max(Math.Abs(high - prevClose), Math.Abs(low - prevClose)));
		}

		/// <summary>Section 3 (spec 26 I14): when bar k and bar k + 1 are not exactly barMinutes apart (a halt, a missing bar, the daily break) the true range
		/// is high - low of bar k, not the gap to the previous close.</summary>
		public static double TrueRange(double high, double low, double prevClose, DateTime time, DateTime prevTime, int barMinutes)
		{
			if (time - prevTime != TimeSpan.FromMinutes(Math.Max(1, barMinutes))) return high - low;
			return TrueRange(high, low, prevClose);
		}

		/// <summary>The simple mean of the first n true ranges; NaN when fewer than n or any is not a number (warm-up).</summary>
		public static double Mean(IList<double> trueRanges, int n)
		{
			if (trueRanges == null || n < 1 || trueRanges.Count < n) return double.NaN;
			double sum = 0;
			for (int k = 0; k < n; k++)
			{
				double x = trueRanges[k];
				if (double.IsNaN(x) || double.IsInfinity(x) || x < 0) return double.NaN;
				sum += x;
			}
			return sum / n;
		}

		/// <summary>Section 3: a usable developing profile has poc &gt; 0 and vah &gt; val.</summary>
		public static bool ProfileUsable(double poc, double vah, double val) { return poc > 0 && vah > val && !double.IsNaN(vah) && !double.IsNaN(val); }

		/// <summary>Section 4 step 3 (locked section 14 item 4): the 5-minute confirmation bar is an RTH value bar (ET close in (09:30, 16:00]) closing strictly
		/// after MigrationStartHHMM.</summary>
		public static bool InWindow(bool rthValueBar, TimeSpan closeEt, int startHhmm) { return rthValueBar && closeEt > Hhmm(startHhmm); }

		/// <summary>Section 4 step 4 / 5a (locked section 14 item 2): dev POC - IB POC &gt;= mult x ATR5 (short: IB POC - dev POC), tested at the pivot's
		/// confirmation bar. The boundary is inclusive (a relative 1e-9 tolerance absorbs binary rounding).</summary>
		public static bool Migrated(int side, double devPoc, double ibPoc, double mult, double atr)
		{
			if (double.IsNaN(devPoc) || double.IsNaN(ibPoc) || double.IsNaN(atr) || !(atr > 0)) return false;
			double need = mult * atr, got = Migration(side, devPoc, ibPoc);
			return got >= need - Eps(need);
		}

		/// <summary>The signed migration in the trade direction: dev POC - IB POC (short: IB POC - dev POC).</summary>
		public static double Migration(int side, double devPoc, double ibPoc) { return side > 0 ? devPoc - ibPoc : ibPoc - devPoc; }

		/// <summary>Catalogue section 2.1: delta = max(minTicks x tick, atrMult x ATR5).</summary>
		public static double Delta(int minTicks, double atrMult, double atr, double tick) { return Math.Max(Math.Max(0, minTicks) * tick, Math.Max(0, atrMult) * atr); }

		/// <summary>Section 4 step 4 / 5a: the level the pivot must touch: EntryLevel Vah = the developing VAH (short: the developing VAL); Poc = the developing POC.</summary>
		public static double Level(int side, bool usePoc, double poc, double vah, double val) { return usePoc ? poc : side > 0 ? vah : val; }

		/// <summary>Section 4 step 4: |price - level| &lt;= delta, boundary inclusive.</summary>
		public static bool AtLevel(double price, double level, double delta)
		{
			if (double.IsNaN(price) || double.IsNaN(level) || double.IsNaN(delta)) return false;
			return Math.Abs(price - level) <= delta + Eps(Math.Max(Math.Abs(level), delta));
		}

		/// <summary>Section 4 step 4 / 5a: a pivot low labelled HL (short: a pivot high labelled LH).</summary>
		public static bool PivotMatches(int side, bool isHigh, EPs10PivotLabel label) { return side > 0 ? !isHigh && label == EPs10PivotLabel.HL : side < 0 && isHigh && label == EPs10PivotLabel.LH; }

		/// <summary>Section 4 step 5 (I8): the k (0..maxK, at most available - 1) whose Data2 closed-bar time equals the pivot's confirmTime, else -1.</summary>
		public static int ConfirmIndex(Func<int, DateTime> timeAt, int available, DateTime confirmTime, int maxK)
		{
			int last = Math.Min(maxK, available - 1);
			for (int k = 0; k <= last; k++)
			{
				DateTime t = timeAt(k);
				if (t == confirmTime) return k;
				if (t < confirmTime) return -1;   // walking back past the confirm time: it is not on the series
			}
			return -1;
		}

		/// <summary>Section 4 step 5 / 5a: buy-stop 1 tick above the confirming 5-minute bar's high (short: sell-stop 1 tick below its low).</summary>
		public static double Trigger(int side, double high, double low, double tick) { return side > 0 ? high + tick : low - tick; }

		/// <summary>Section 4 step 5 (R1): the current Data1 close already at or beyond the trigger (long at or above, short at or below).</summary>
		public static bool TriggerPassed(int side, double close, double trigger) { return side > 0 ? close >= trigger : close <= trigger; }

		/// <summary>Section 5 / 5a: the nearer of dev VAL - buffer and HL - buffer (short: the nearer of dev VAH + buffer and LH + buffer).</summary>
		public static double StructuralStop(int side, double devVal, double devVah, double pivot, int bufferTicks, double tick)
		{
			double b = Math.Max(0, bufferTicks) * tick;
			return side > 0 ? Math.Max(devVal - b, pivot - b) : Math.Min(devVah + b, pivot + b);
		}

		/// <summary>Section 5: the stop at least 1 tick behind the planned entry (long below, short above), else stop-beyond-entry.</summary>
		public static bool StopValid(int side, double entry, double stop, double tick)
		{
			if (double.IsNaN(entry) || double.IsNaN(stop)) return false;
			double eps = tick * 1e-6;
			return side > 0 ? stop <= entry - tick + eps : stop >= entry + tick - eps;
		}

		/// <summary>The cost floor: the stop at least floorDist from the planned entry (long min, short max); 0 leaves the stop unchanged.</summary>
		public static double Widen(int side, double entry, double stop, double floorDist)
		{
			if (!(floorDist > 0)) return stop;
			return side > 0 ? Math.Min(stop, entry - floorDist) : Math.Max(stop, entry + floorDist);
		}

		/// <summary>Section 5 / 5a: Session.rthHigh + mult x IbRange (short: rthLow - mult x IbRange).</summary>
		public static double Target(int side, double rthHigh, double rthLow, double ibRange, double mult) { return side > 0 ? rthHigh + mult * ibRange : rthLow - mult * ibRange; }

		/// <summary>Section 5 (no target behind entry): the target at least 1 tick beyond the planned entry (short: below), else no-target.</summary>
		public static bool TargetOk(int side, double target, double entry, double tick)
		{
			if (double.IsNaN(target) || double.IsNaN(entry)) return false;
			double eps = tick * 1e-6;
			return side > 0 ? target >= entry + tick - eps : target <= entry - tick + eps;
		}

		/// <summary>Section 5 (locked section 14 item 7): a 5-minute close below the HL (short: above the LH) cancels the pending stop.</summary>
		public static bool HlBroken(int side, double close5, double pivot) { return side > 0 ? close5 < pivot : close5 > pivot; }

		/// <summary>Section 5: the stop expires once validBars new 5-minute closes have arrived after the first send.</summary>
		public static bool Expired(int barsSinceSend, int validBars) { return barsSinceSend >= validBars; }

		/// <summary>Side input as booleans: LongOnly blocks the short side, ShortOnly the long side.</summary>
		public static bool SideOff(int side, bool longAllowed, bool shortAllowed) { return side > 0 ? !longAllowed : side < 0 && !shortAllowed; }

		/// <summary>Section 5 (EX-05, PS-25 wiring): a confirmed HL (long) / LH (short) whose extreme is after the fill bar moves the trail.</summary>
		public static bool Ex05Pivot(int side, bool isHigh, EPs10PivotLabel label, DateTime extremeTime, DateTime fillBarTime)
		{
			return PivotMatches(side, isHigh, label) && extremeTime > fillBarTime;
		}

		/// <summary>Section 5: the raw pivot price as GxTrailLow (long) or GxTrailHigh (short); the other side stays -/+ infinity (GX adds the tick).</summary>
		public static void Ex05Level(int side, double pivot, out double trailLow, out double trailHigh)
		{
			trailLow = side > 0 ? pivot : double.NegativeInfinity;
			trailHigh = side < 0 ? pivot : double.PositiveInfinity;
		}

		public static TimeSpan Hhmm(int hhmm) { return new TimeSpan(hhmm / 100, hhmm % 100, 0); }
		public static bool ValidHhmm(int hhmm) { return hhmm >= 0 && hhmm <= 2359 && hhmm % 100 < 60; }

		/// <summary>Section 8.1: MigrationStartHHMM must be a valid HHMM in [1031, 1530]; null when valid, else the ArgumentException text.</summary>
		public static string StartProblem(int startHhmm)
		{
			if (!ValidHhmm(startHhmm) || startHhmm < MinStartHhmm || startHhmm > MaxStartHhmm) return "PS-10 MigrationStartHHMM(" + startHhmm + ") must be a valid ET HHMM in [1031, 1530]";
			return null;
		}

		/// <summary>Section 9: culture-invariant ET HH:mm.</summary>
		public static string Clock(TimeSpan t) { return t.ToString(@"hh\:mm", CultureInfo.InvariantCulture); }

		/// <summary>StartCalc validation of the numeric strategy inputs (spec 27 section 8.1 ranges). Empty when every input is valid.</summary>
		public static List<string> InputProblems(double migLong, double migShort, double deltaAtrLong, double deltaAtrShort, int deltaTicksLong, int deltaTicksShort,
			int validLong, int validShort, int bufferLong, int bufferShort, double targetLong, double targetShort, int newsExitMinutes, int noEntryMinutes)
		{
			var bad = new List<string>();
			if (double.IsNaN(migLong) || !(migLong > 0)) bad.Add("MigrationAtrLong(" + Num(migLong) + ") must be > 0");
			if (double.IsNaN(migShort) || !(migShort > 0)) bad.Add("MigrationAtrShort(" + Num(migShort) + ") must be > 0");
			if (double.IsNaN(deltaAtrLong) || deltaAtrLong < 0) bad.Add("DeltaAtrLong(" + Num(deltaAtrLong) + ") must be >= 0");
			if (double.IsNaN(deltaAtrShort) || deltaAtrShort < 0) bad.Add("DeltaAtrShort(" + Num(deltaAtrShort) + ") must be >= 0");
			if (deltaTicksLong < 0) bad.Add("DeltaMinTicksLong(" + deltaTicksLong + ") must be >= 0");
			if (deltaTicksShort < 0) bad.Add("DeltaMinTicksShort(" + deltaTicksShort + ") must be >= 0");
			if (validLong < MinValidBars || validLong > MaxValidBars) bad.Add("EntryValidBarsLong(" + validLong + ") must be 1 to 12");
			if (validShort < MinValidBars || validShort > MaxValidBars) bad.Add("EntryValidBarsShort(" + validShort + ") must be 1 to 12");
			if (bufferLong < 0) bad.Add("StopBufferTicksLong(" + bufferLong + ") must be >= 0");
			if (bufferShort < 0) bad.Add("StopBufferTicksShort(" + bufferShort + ") must be >= 0");
			if (double.IsNaN(targetLong) || !(targetLong > 0)) bad.Add("TargetIbLong(" + Num(targetLong) + ") must be > 0");
			if (double.IsNaN(targetShort) || !(targetShort > 0)) bad.Add("TargetIbShort(" + Num(targetShort) + ") must be > 0");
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

		private static double Eps(double scale) { return 1e-9 * Math.Max(1.0, Math.Abs(scale)); }
	}

	/// <summary>The day's PS-10 state (spec 27 section 4 steps 1-2 and 7, section 5 pending lifecycle): the IB-end POC, the one attempt, the pending stop.</summary>
	internal sealed class _Ps10Day
	{
		public DateTime Day { get; private set; }
		/// <summary>The IB-end POC was read (or found unusable) on the first bar with Session.ibComplete (section 4 step 2).</summary>
		public bool IbRead { get; private set; }
		/// <summary>The IB-end POC; NaN when not read yet or unusable (no-ib-poc: no setup today).</summary>
		public double IbPoc { get; private set; }
		public bool Used { get; private set; }
		public bool Pending { get; private set; }
		public int Side { get; private set; }
		public double Pivot { get; private set; }
		public double Trigger { get; private set; }
		public double Stop { get; private set; }
		public double Target { get; private set; }
		public int ValidBars { get; private set; }
		public int BarsSinceSend { get; private set; }

		public _Ps10Day() { Reset(); }

		public void Reset()
		{
			Day = DateTime.MinValue;
			IbRead = Used = Pending = false; Side = 0; ValidBars = 0; BarsSinceSend = 0;
			IbPoc = Pivot = Trigger = Stop = Target = double.NaN;
		}

		/// <summary>Section 4 step 1: a new trading day clears the IB POC, the attempt and any pending stop; true when the day changed.</summary>
		public bool Roll(DateTime day)
		{
			if (day == Day) return false;
			Reset(); Day = day;
			return true;
		}

		/// <summary>Section 4 step 2: the IB-end POC (NaN = unusable: no setup today).</summary>
		public void SetIb(double poc) { IbRead = true; IbPoc = poc; }
		/// <summary>The setup can run: the IB POC is known.</summary>
		public bool HasIb { get { return IbRead && !double.IsNaN(IbPoc); } }

		/// <summary>Arms the stop entry: the attempt is used here; the entry life counts from this send.</summary>
		public void Arm(int side, double pivot, double trigger, double stop, double target, int validBars)
		{
			Used = true; Pending = true; Side = side; Pivot = pivot; Trigger = trigger; Stop = stop; Target = target; ValidBars = validBars; BarsSinceSend = 0;
		}
		/// <summary>Uses the attempt without a resting stop (side-off, a gate, trigger-passed, no-target, stop-beyond-entry or size-0 at the arm).</summary>
		public void Spend(int side) { Used = true; Pending = false; Side = side; }
		/// <summary>Cancels the pending stop (hl-broken, expiry, a gate, size-0, the fill-bar stop-out). The attempt stays used.</summary>
		public void Cancel() { Pending = false; Used = true; }
		/// <summary>The pending stop filled.</summary>
		public void Filled() { Pending = false; Used = true; }
		/// <summary>A new closed 5-minute bar while the stop is pending (after the first send).</summary>
		public void FiveMinuteClose() { if (Pending) BarsSinceSend++; }
	}
}

#if !PS10_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _PS_10_DevelopingPOCMigration : _VolumeProfileFuturesBase
	{
		// Spec 27 section 8.1: typed nested enums.
		public enum ESide { Both, LongOnly, ShortOnly }      // default Both (locked mirror, section 14 item 6)
		public enum EEntryLevel { Vah, Poc }                 // default Vah (locked section 14 item 3; Poc is the sweep cell)
		public enum EExitMode { Target, Trail }              // default Target (Trail is the EX-05 variant)

		private const string ID = "PS-10";
		private const string RulesVersion = "spec27-rev1.2";
		private const int SignalDs = 2;                      // Data2 = 5-minute: pivots, closed 5-minute bars, ATR5

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public ESide Side { get; set; }
		[Input] public EEntryLevel EntryLevel { get; set; }
		[Input] public EExitMode ExitMode { get; set; }
		[Input] public int MigrationStartHHMM { get; set; }
		[Input] public double MigrationAtrLong { get; set; }
		[Input] public double MigrationAtrShort { get; set; }
		[Input] public double DeltaAtrLong { get; set; }
		[Input] public double DeltaAtrShort { get; set; }
		[Input] public int DeltaMinTicksLong { get; set; }
		[Input] public int DeltaMinTicksShort { get; set; }
		[Input] public int EntryValidBarsLong { get; set; }
		[Input] public int EntryValidBarsShort { get; set; }
		[Input] public int StopBufferTicksLong { get; set; }
		[Input] public int StopBufferTicksShort { get; set; }
		[Input] public double TargetIbLong { get; set; }
		[Input] public double TargetIbShort { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		public _PS_10_DevelopingPOCMigration(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Side = ESide.Both; EntryLevel = EEntryLevel.Vah; ExitMode = EExitMode.Target;
			MigrationStartHHMM = 1100;
			MigrationAtrLong = 3.0; MigrationAtrShort = 3.0;
			DeltaAtrLong = 0.10; DeltaAtrShort = 0.10;
			DeltaMinTicksLong = 2; DeltaMinTicksShort = 2;
			EntryValidBarsLong = 2; EntryValidBarsShort = 2;
			StopBufferTicksLong = 1; StopBufferTicksShort = 1;
			TargetIbLong = 0.5; TargetIbShort = 0.5;
			NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "PS"; } }

		private IOrderPriced m_leStp, m_seStp;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_invalid, m_cfgLogged, m_floorResolved;
		private int m_floorTicks;
		private readonly _Ps10Day m_day = new _Ps10Day();
		private DateTime m_paSeen = DateTime.MinValue;

		// The last closed 5-minute Data2 bar (section 4 intra-bar step 3: one new-bar flag per Data1 bar).
		private DateTime m_t5 = DateTime.MinValue;
		private double m_h5 = double.NaN, m_l5 = double.NaN, m_c5 = double.NaN;

		// Pending stop entry (spec 27 section 5).
		private bool m_armed;
		private int m_restQty;
		private double m_pWidened = double.NaN, m_sigHigh = double.NaN, m_sigLow = double.NaN;

		// Trade state.
		private bool m_inTrade;
		private int m_side, m_tradeQty;
		private DateTime m_fillTime = DateTime.MinValue;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR, m_trailLevel = double.NaN;

		protected override void Create()
		{
			base.Create();
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   // F-DEV: RthProfile() is the developing Own RTH profile (locked section 14 item 1)
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;   // M-PA: 5-minute pivots on Data2 (locked section 14 item 5)
			GxOrderPrefix = "PS10"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650)
			m_leStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "PS10LE", EOrderAction.Buy));
			m_seStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "PS10SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			string startBad = _Ps10Rules.StartProblem(MigrationStartHHMM);
			if (startBad != null) throw new ArgumentException(startBad + " (_PS_10_DevelopingPOCMigration)");
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;   // re-applied after sizerNeeds (PS-07:588)
			HtfStreams = new[] { 2 };
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   /* Analyst MC17 (A2-13): DevelopingSource is an [Input]; the chart's saved value replaces the Create() value, so re-apply it */ DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _Ps10Rules.InputProblems(MigrationAtrLong, MigrationAtrShort, DeltaAtrLong, DeltaAtrShort, DeltaMinTicksLong, DeltaMinTicksShort,
				EntryValidBarsLong, EntryValidBarsShort, StopBufferTicksLong, StopBufferTicksShort, TargetIbLong, TargetIbShort, NewsExitMinutes, NoEntryMinutesBeforeFlat);
			if (bad.Count > 0)
			{
				m_invalid = true;
				trace(ETraceLevel.Error, ID + " Error: invalid inputs, no trades this run: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_invalid = false; m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false;
			m_day.Reset(); m_paSeen = DateTime.MinValue;
			m_t5 = DateTime.MinValue; m_h5 = m_l5 = m_c5 = double.NaN;
			m_armed = false; m_restQty = 0; m_pWidened = double.NaN; m_sigHigh = m_sigLow = double.NaN;
			resetTrade();
		}

		private void resetTrade()
		{
			m_inTrade = false; m_side = 0; m_tradeQty = 0; m_fillTime = DateTime.MinValue;
			m_fill = 0; m_mfe = 0; m_mae = 0; m_oneR = 0; m_trailLevel = double.NaN;
		}

		// Coder 2026-11-22 (Analyst native retest of #152: entries filled after the flat-by cutoff): no entry order is sent on or after
		// the cutoff bar (session end minus 5 minutes, early-close aware) until 18:00 ET; an order sent on that bar would fill after the cutoff.
		// Coder 2026-11-22 (owner 22:50 CT): catalogue 2.1 "no new entries after 15:30" as the NoEntryMinutesBeforeFlat input (default 25; 0 = off).
		private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }   // #146 date-aware cutoff

		/// <summary>Spec 27 section 4 intra-bar order: (0) the day reset before exitBar and the pending-stop resend (I7, PS-19:503-504); (1) GxMinutesToNews and
		/// exitBar; (2) the Data2 guard before any HtfClosedBar(2, ...) read; (3) the fill check, the one new 5-minute bar flag, the pending stop; (4) the setup.</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();
			DateTime day = tradingDayKey(Bars.Time[0]);
			if (m_day.Roll(day)) newDay();                            // (0)
			ibBar(day);                                               // section 4 step 2: the IB-end POC on the first bar with Session.ibComplete
			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos);
			if (pos != 0) { track(); manage(); }
			GxMinutesToNews = minutesToNews();                        // (1)
			exitBar();
			if (pos != 0) { afterExitBar(); return; }
			if (m_inTrade) onFlat();
			if (!IsExist(2)) { logMissingData("Data2"); return; }     // (2) after exitBar, before any HtfClosedBar(2, ...) call
			// (3) Spec 27 section 5: while flat, armed && !GxArmed = the resting stop filled and was stopped out on the same bar: the attempt is used, nothing re-arms.
			if (m_armed && !GxArmed) { m_armed = false; m_restQty = 0; m_day.Cancel(); return; }
			if (m_invalid) return;
			bool new5 = readData2();                                  // one new-bar flag for this Data1 bar
			_Pivot lowPv, highPv;
			takePivots(out lowPv, out highPv);                        // the PRICEACTION commit is consumed once per Data2 bar
			if (m_day.Pending) { pendingBar(day, new5); return; }
			setupBar(day, lowPv, highPv);                             // (4)
		}

		/// <summary>Section 4 intra-bar step (3): a new closed 5-minute Data2 bar (M-MTF closed-bar rule through HtfClosedBar), read once per Data1 bar.</summary>
		private bool readData2()
		{
			DateTime t; double o, h, l, c, v;
			try { HtfClosedBar(SignalDs, 0, out t, out o, out h, out l, out c, out v); } catch (Exception) { return false; }
			if (t == m_t5) return false;
			m_t5 = t; m_h5 = h; m_l5 = l; m_c5 = c;
			return true;
		}

		/// <summary>Section 4 step 1: a stop still resting from the prior trading day is disarmed before exitBar and the resend (I7); the day state was cleared by Roll.</summary>
		private void newDay()
		{
			if (m_armed && GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
			m_armed = false; m_restQty = 0; m_pWidened = double.NaN; m_sigHigh = m_sigLow = double.NaN;
		}

		/// <summary>Section 4 step 2: on the first closed Data1 bar of the trading day with Session.ibComplete (the 10:30 ET bar) the developing Own RTH POC is
		/// stored as the IB-end POC; an unusable profile means no setup today (no-ib-poc, once).</summary>
		private void ibBar(DateTime day)
		{
			if (m_day.IbRead) return;
			SessionStats s = Session;
			if (s == null || !s.ibComplete) return;
			VpExtra dev = null;
			try { dev = RthProfile(); } catch (Exception) { dev = null; }
			bool ok = dev != null && _Ps10Rules.ProfileUsable(dev.poc, dev.vah, dev.val);
			m_day.SetIb(ok ? dev.poc : double.NaN);
			string d = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
			if (traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, ID + " IB day(" + d + ") ibPoc(" + _Ps10Rules.Num(m_day.IbPoc) + ") ibHigh(" + _Ps10Rules.Num(s.ibHigh) + ") ibLow(" + _Ps10Rules.Num(s.ibLow) + ") ibRange(" + _Ps10Rules.Num(s.IbRange) + ")");
			if (!ok) logSkip("no-ib-poc", "day " + d + ": the developing RTH profile at the IB end is not usable (" + (dev == null ? "null" : "poc " + _Ps10Rules.Num(dev.poc) + ", vah " + _Ps10Rules.Num(dev.vah) + ", val " + _Ps10Rules.Num(dev.val)) + "): no setup today");
		}

		// ---- the signal stream ----

		/// <summary>The PRICEACTION commit on Data2, consumed once (m_paSeen): the new layer-0 pivot low and pivot high, or null.</summary>
		private void takePivots(out _Pivot low, out _Pivot high)
		{
			low = high = null;
			_PriceActionEngine pa = null;
			try { pa = PriceActionEngine; } catch (Exception) { }
			if (pa == null || !pa.IsWarm || pa.LastBarTime == m_paSeen) return;
			m_paSeen = pa.LastBarTime;
			low = pa.NewPivotLow ? pa.LastLow(0) : null;
			high = pa.NewPivotHigh ? pa.LastHigh(0) : null;
		}

		private static EPs10PivotLabel labelOf(_Pivot pv) { return pv.label == EPivotLabel.HL ? EPs10PivotLabel.HL : pv.label == EPivotLabel.LH ? EPs10PivotLabel.LH : EPs10PivotLabel.Other; }

		/// <summary>ATR5 (section 3): the simple mean of the last 14 CLOSED 5-minute true ranges (PS-19:558-572), NaN in warm-up; a true range whose bars are not
		/// exactly one Data2 bar apart uses high - low (halt / missing-bar guard, spec 26 I14). Data2 is the 24h series, so overnight bars count.</summary>
		private double atr5()
		{
			int n = _Ps10Rules.AtrLength;
			try { if (BarsOfData(SignalDs).CurrentBar < n + 2) return double.NaN; } catch (Exception) { return double.NaN; }
			int mins = barMinutes(SignalDs);
			var tr = new List<double>(n);
			for (int k = 0; k < n; k++)
			{
				DateTime t, t1; double o, h, l, c, v, o1, h1, l1, pc, v1;
				try
				{
					HtfClosedBar(SignalDs, k, out t, out o, out h, out l, out c, out v);
					HtfClosedBar(SignalDs, k + 1, out t1, out o1, out h1, out l1, out pc, out v1);
				}
				catch (Exception) { return double.NaN; }
				tr.Add(_Ps10Rules.TrueRange(h, l, pc, t, t1, mins));
			}
			return _Ps10Rules.Mean(tr, n);
		}

		/// <summary>Section 4 step 5 (I8): the confirming 5-minute bar is the Data2 closed bar whose time equals p.confirmTime (pa.LastBarTime), searched at
		/// HtfClosedBar(2, k) for k &lt;= 12; not assumed to be bar 0.</summary>
		private bool confirmingBar(DateTime confirmTime, out double high, out double low, out int k)
		{
			high = low = double.NaN; k = -1;
			int available;
			try { available = BarsOfData(SignalDs).CurrentBar; } catch (Exception) { return false; }
			var hs = new Dictionary<int, double>(); var ls = new Dictionary<int, double>();
			Func<int, DateTime> timeAt = j =>
			{
				DateTime t; double o, h, l, c, v;
				try { HtfClosedBar(SignalDs, j, out t, out o, out h, out l, out c, out v); } catch (Exception) { return DateTime.MinValue; }
				hs[j] = h; ls[j] = l;
				return t;
			};
			k = _Ps10Rules.ConfirmIndex(timeAt, available, confirmTime, _Ps10Rules.MaxConfirmK);
			if (k < 0 || !hs.ContainsKey(k)) return false;
			high = hs[k]; low = ls[k];
			return true;
		}

		// ---- the setup (spec 27 section 4 steps 3-7, section 5a) ----

		/// <summary>Flat, no stop pending: a new HL (long) or LH (short) committed by PRICEACTION is tested; the first that passes the window, migration and level
		/// tests arms the day's one stop.</summary>
		private void setupBar(DateTime day, _Pivot lowPv, _Pivot highPv)
		{
			if (lowPv != null && offerPivot(day, +1, lowPv)) return;
			if (highPv != null) offerPivot(day, -1, highPv);
		}

		/// <summary>Section 4 steps 3-5 / 5a for one committed pivot. True when the day's attempt was used here (armed or skipped at the arm).</summary>
		private bool offerPivot(DateTime day, int side, _Pivot pv)
		{
			if (!_Ps10Rules.PivotMatches(side, pv.isHigh, labelOf(pv)) || tradingDayKey(pv.confirmTime) != day) return false;
			DateTime confirmEtFull = ToEastern(pv.confirmTime);
			TimeSpan confirmEt = confirmEtFull.TimeOfDay;
			if (!_Ps10Rules.InWindow(IsRthValueBarEt(confirmEtFull), confirmEt, MigrationStartHHMM)) return false;   // step 3: RTH 5-minute bars closing strictly after 11:00 ET
			string pivotName = side > 0 ? "HL" : "LH";
			if (!m_day.HasIb) return false;                           // no-ib-poc was logged once in ibBar
			if (m_day.Used) { logSkip("attempt-used", "side(" + side + ") " + pivotName + "(" + _Ps10Rules.Num(pv.price) + ") confirmed " + _Ps10Rules.Clock(confirmEt) + " ET after the day's one attempt"); return false; }
			VpExtra dev = null;
			try { dev = RthProfile(); } catch (Exception) { dev = null; }
			if (dev == null || !_Ps10Rules.ProfileUsable(dev.poc, dev.vah, dev.val)) { logSkip("no-profile", "side(" + side + ") the developing RTH profile is not usable at " + _Ps10Rules.Clock(confirmEt) + " ET"); return false; }
			double atr = atr5();
			if (double.IsNaN(atr) || !(atr > 0)) { logSkip("warmup", "side(" + side + ") ATR5 needs " + (_Ps10Rules.AtrLength + 2) + " closed 5-minute bars (atr5 " + _Ps10Rules.Num(atr) + ")"); return false; }
			double tick = orderTick();
			double migration = _Ps10Rules.Migration(side, dev.poc, m_day.IbPoc), mult = side > 0 ? MigrationAtrLong : MigrationAtrShort;
			double delta = side > 0 ? _Ps10Rules.Delta(DeltaMinTicksLong, DeltaAtrLong, atr, tick) : _Ps10Rules.Delta(DeltaMinTicksShort, DeltaAtrShort, atr, tick);
			double level = _Ps10Rules.Level(side, EntryLevel == EEntryLevel.Poc, dev.poc, dev.vah, dev.val);
			if (traceOn(ETraceLevel.Verbose))
				trace(ETraceLevel.Verbose, ID + " PIVOT side(" + side + ") time(" + _Ps10Rules.Clock(confirmEt) + ") price(" + _Ps10Rules.Num(pv.price) + ") label(" + pivotName + ") devPoc(" + _Ps10Rules.Num(dev.poc) + ") devVah(" + _Ps10Rules.Num(dev.vah)
					+ ") devVal(" + _Ps10Rules.Num(dev.val) + ") migration(" + _Ps10Rules.Num(migration) + ") atr5(" + _Ps10Rules.Num(atr) + ") delta(" + _Ps10Rules.Num(delta) + ")");
			if (!_Ps10Rules.Migrated(side, dev.poc, m_day.IbPoc, mult, atr))
			{
				logSkip("no-migration", "side(" + side + ") " + pivotName + "(" + _Ps10Rules.Num(pv.price) + ") at " + _Ps10Rules.Clock(confirmEt) + " ET: migration(" + _Ps10Rules.Num(migration) + ") < MigrationAtr(" + _Ps10Rules.Num(mult) + ") x atr5(" + _Ps10Rules.Num(atr) + ") (devPoc "
					+ _Ps10Rules.Num(dev.poc) + ", ibPoc " + _Ps10Rules.Num(m_day.IbPoc) + "): a later pivot may still qualify");
				return false;
			}
			if (!_Ps10Rules.AtLevel(pv.price, level, delta))
			{
				logSkip("not-at-level", "side(" + side + ") " + pivotName + "(" + _Ps10Rules.Num(pv.price) + ") at " + _Ps10Rules.Clock(confirmEt) + " ET: |price - " + levelName(side) + "(" + _Ps10Rules.Num(level) + ")| > delta(" + _Ps10Rules.Num(delta) + "): a later pivot may still qualify");
				return false;
			}
			double h, l; int k;
			if (!confirmingBar(pv.confirmTime, out h, out l, out k))
			{
				if (traceOn(ETraceLevel.Verbose)) trace(ETraceLevel.Verbose, ID + " no-confirm-bar side(" + side + ") confirmTime(" + _Ps10Rules.Clock(confirmEt) + ") not found at HtfClosedBar(2, k <= " + _Ps10Rules.MaxConfirmK + ")");
				logSkip("no-confirm-bar", "side(" + side + ") the confirming 5-minute bar " + _Ps10Rules.Clock(confirmEt) + " ET is not within HtfClosedBar(2, k <= " + _Ps10Rules.MaxConfirmK + "): no attempt used");
				return false;
			}
			armStop(day, side, pv, confirmEt, dev, atr, migration, h, l, k);
			return true;
		}

		private string levelName(int side) { return EntryLevel == EEntryLevel.Poc ? "devPoc" : side > 0 ? "devVah" : "devVal"; }

		/// <summary>Section 4 steps 5-7 / section 5: the trigger 1 tick beyond the confirming bar, the structural stop and the frozen target; side-off, the gates,
		/// trigger-passed (the current Data1 close), no-target, stop-beyond-entry, the cost floor and the sizer. The attempt is used here (armed or skipped);
		/// exitPlan in the same CalcBar as the first Send.</summary>
		private void armStop(DateTime day, int side, _Pivot pv, TimeSpan confirmEt, VpExtra dev, double atr, double migration, double high, double low, int k)
		{
			double tick = orderTick();
			bool lng = side > 0;   // GX spec rev 1.3 §4.14.4 steps 1, 2 and 5: the stop entry the harder way, the structural stop and the target away from it
			double trigger = roundPx(EPriceRole.StopEntry, lng, _Ps10Rules.Trigger(side, high, low, tick));
			double structural = roundPx(EPriceRole.Stop, lng, _Ps10Rules.StructuralStop(side, dev.val, dev.vah, pv.price, side > 0 ? StopBufferTicksLong : StopBufferTicksShort, tick));
			SessionStats s = Session;
			double target = ExitMode == EExitMode.Target && s != null ? roundPx(EPriceRole.Target, lng, _Ps10Rules.Target(side, s.rthHigh, s.rthLow, s.IbRange, side > 0 ? TargetIbLong : TargetIbShort)) : double.NaN;
			m_sigHigh = high; m_sigLow = low;
			if (traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, ID + " SIGNAL side(" + side + ") time(" + _Ps10Rules.Clock(confirmEt) + ") trigger(" + _Ps10Rules.Num(trigger) + ") stop(" + _Ps10Rules.Num(structural) + ") target(" + (ExitMode == EExitMode.Target ? _Ps10Rules.Num(target) : "trail")
					+ ") migration(" + _Ps10Rules.Num(migration) + ") pivot(" + _Ps10Rules.Num(pv.price) + ") confirmK(" + k + ") atr5(" + _Ps10Rules.Num(atr) + ")");
			var ctx = new Dictionary<string, string> { { "pivot", _Ps10Rules.Num(pv.price) }, { "devPoc", _Ps10Rules.Num(dev.poc) }, { "devVah", _Ps10Rules.Num(dev.vah) }, { "devVal", _Ps10Rules.Num(dev.val) },
				{ "ibPoc", _Ps10Rules.Num(m_day.IbPoc) }, { "migration", _Ps10Rules.Num(migration) }, { "atr5", _Ps10Rules.Num(atr) }, { "entryLevel", EntryLevel.ToString() },
				{ "target", ExitMode == EExitMode.Target ? _Ps10Rules.Num(target) : "trail" }, { "exitMode", ExitMode.ToString() }, { "confirm", _Ps10Rules.Clock(confirmEt) } };
			if (sideOff(side)) { m_day.Spend(side); logSkip("side-off", "side(" + side + ") blocked by Side(" + Side + "): no stop, attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			string g = gateKey(day);
			if (g != null) { m_day.Spend(side); logSkip(g, "side(" + side + ") " + gateDetail(g, day) + ": no stop, attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			if (_Ps10Rules.TriggerPassed(side, Bars.Close[0], trigger)) { m_day.Spend(side); logSkip("trigger-passed", "side(" + side + ") Data1 close(" + _Ps10Rules.Num(Bars.Close[0]) + ") already " + (side > 0 ? "at or above" : "at or below") + " the trigger(" + _Ps10Rules.Num(trigger) + ") (confirmK " + k + "): no stop, attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			if (ExitMode == EExitMode.Target && !_Ps10Rules.TargetOk(side, target, trigger, tick)) { m_day.Spend(side); logSkip("no-target", "side(" + side + ") target(" + _Ps10Rules.Num(target) + ") not at least 1 tick " + (side > 0 ? "above" : "below") + " the planned entry(" + _Ps10Rules.Num(trigger) + "): attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			if (!_Ps10Rules.StopValid(side, trigger, structural, tick)) { m_day.Spend(side); logSkip("stop-beyond-entry", "side(" + side + ") stop(" + _Ps10Rules.Num(structural) + ") not at least 1 tick " + (side > 0 ? "below" : "above") + " the planned entry(" + _Ps10Rules.Num(trigger) + ")" + (double.IsNaN(structural) || double.IsInfinity(structural) ? " risk$/ct(n/a: no stop)" : !(side * (trigger - structural) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _Ps10Rules.Num(Math.Abs(trigger - structural) * bpv()) + ")") + ": attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, lng, _Ps10Rules.Widen(side, trigger, structural, m_floorTicks * tick));   // step 3: re-rounded, only further from the entry
			int q = proposeSize(side, trigger, structural, widened);
			m_day.Arm(side, pv.price, trigger, structural, target, side > 0 ? EntryValidBarsLong : EntryValidBarsShort);   // the attempt is used here; the entry life counts from this first send
			if (q < 1) { m_day.Cancel(); sizeZero(side, trigger, widened); signal(side, trigger, widened, ctx, false); return; }
			m_pWidened = widened; m_restQty = 0;
			if (!sendStop(q)) return;
			armed(side > 0 ? "PS10LE" : "PS10SE", side, trigger, structural, m_pWidened, q, ctx);
		}

		/// <summary>A closed Data1 bar while the stop is pending (fill check already done): on a new 5-minute close of today hl-broken (a close beyond the pivot),
		/// then expiry after EntryValidBars 5-minute closes; the gates; then proposeSize and the resend (exitPlan again whenever q != m_restQty || !GxArmed).</summary>
		private void pendingBar(DateTime day, bool new5)
		{
			int side = m_day.Side;
			if (new5 && tradingDayKey(m_t5) == day)
			{
				m_day.FiveMinuteClose();
				if (_Ps10Rules.HlBroken(side, m_c5, m_day.Pivot)) { cancelPending("hl-broken", "side(" + side + ") 5-minute close(" + _Ps10Rules.Num(m_c5) + ") at " + _Ps10Rules.Clock(ToEastern(m_t5).TimeOfDay) + " ET " + (side > 0 ? "below the HL(" : "above the LH(") + _Ps10Rules.Num(m_day.Pivot) + "): pending stop cancelled, attempt used"); return; }
				if (_Ps10Rules.Expired(m_day.BarsSinceSend, m_day.ValidBars)) { cancelPending("expired", "side(" + side + ") stop(" + _Ps10Rules.Num(m_day.Trigger) + ") not filled within EntryValidBars(" + m_day.ValidBars + ") 5-minute closes of the first send: pending stop cancelled, attempt used"); return; }
			}
			string g = gateKey(day);
			if (g != null) { cancelPending(g, "side(" + side + ") " + gateDetail(g, day) + ": pending stop cancelled, attempt used"); return; }
			int q = proposeSize(side, m_day.Trigger, m_day.Stop, m_pWidened);
			if (q < 1) { cancelPending("size-0", "side(" + side + ") pending stop(" + _Ps10Rules.Num(m_day.Trigger) + ") risk$/ct(" + _Ps10Rules.Num(Math.Abs(m_day.Trigger - m_pWidened) * bpv()) + ") sizer q 0 (see the SIZE line for the binding cap): stop cancelled, attempt used"); return; }
			sendStop(q);
		}

		/// <summary>exitPlan when the quantity changed or GX is not armed, then the stop Send through the entry cut-off.</summary>
		private bool sendStop(int q)
		{
			int side = m_day.Side;
			string name = side > 0 ? "PS10LE" : "PS10SE";
			double trigger = m_day.Trigger;
			if (q != m_restQty || !GxArmed)
			{
				configureGx(trigger, m_day.Target);
				double gxStop = exitPlan(side > 0, trigger, m_day.Stop, q, market(m_day.Stop), name);
				if (double.IsNaN(gxStop)) { cancelPending("plan-rejected", "side(" + side + ") GX exitPlan rejected the plan"); return false; }
				m_pWidened = gxStop; m_restQty = q;
				GxTrailLow = double.NegativeInfinity; GxTrailHigh = double.PositiveInfinity;   // EX-05 (PS-25:822): no BarExtreme move until a confirmed pivot after the fill
			}
			m_armed = true;
			if (side > 0) (entryOpen() ? m_leStp : null)?.Send(trigger, q);
			else (entryOpen() ? m_seStp : null)?.Send(trigger, q);
			return true;
		}

		/// <summary>Cancels the resting stop (not re-sent from this bar), disarms GX while flat and logs the reason. The attempt stays used.</summary>
		private void cancelPending(string key, string detail)
		{
			m_day.Cancel();
			m_armed = false; m_restQty = 0;
			if (GxArmed) exitDisarm();
			logSkip(key, detail);
		}

		private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }   // spec 27 section 4 step 6 / section 7 (PS-02:893)

		/// <summary>The entry gates of spec 27 section 4 step 6 (roll window, EventBlackout, news window, cut-off): null when open, else the skip key.</summary>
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
			if (key == "event-blackout") return "tier-1 blackout -2/+10 at " + _Ps10Rules.Clock(et) + " ET";
			if (key == "news") return "minutesTo(" + _Ps10Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + ")";
			return "bar " + _Ps10Rules.Clock(et) + " ET at or after the entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + ")";
		}

		private bool sideOff(int side) { return _Ps10Rules.SideOff(side, Side != ESide.ShortOnly, Side != ESide.LongOnly); }

		// ---- GX (spec 27 section 5) ----

		private void configureGx(double plannedEntry, double target)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			if (ExitMode == EExitMode.Trail)
			{
				GxConfig.TargetMode = ETargetMode.None; GxConfig.T1Value = 0; GxConfig.FinalTargetValue = 0;
				GxConfig.TrailMode = ETrailMode.BarExtreme; GxConfig.TrailStart = ETrailStart.Immediately;   // EX-05 under confirmed 5-minute HLs (spec 11 section 5, I5)
			}
			else
			{
				GxConfig.TargetMode = ETargetMode.SingleTarget; GxConfig.T1Value = 0;
				GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);   // session high + TargetIb x IB range from the planned entry
				GxConfig.TrailMode = ETrailMode.None;
			}
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = -1;   // 15:55 ET (RTH close - 5 min, early-close aware)
			GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;
			GxConfig.MaxHoldDays = 0;
			GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;   // a no-op under SingleTarget, set for consistency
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
			m_inTrade = true;
			m_side = pos > 0 ? +1 : -1;
			if (m_day.Pending) m_day.Filled();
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

		/// <summary>While in position, before exitBar: the trail levels stay -/+ infinity until a pivot (NaN would trail the bar low, PS-25:953); the EX-05 trail in the Trail variant.</summary>
		private void manage()
		{
			if (double.IsNaN(GxTrailLow)) { GxTrailLow = double.NegativeInfinity; GxTrailHigh = double.PositiveInfinity; }
			if (ExitMode == EExitMode.Trail) ex05();
		}

		/// <summary>EX-05 (PS-25 wiring): a newly confirmed 5-minute HL (long) / LH (short) whose extreme is after the fill bar sets GxTrailLow / GxTrailHigh to
		/// the raw pivot price; GX BarExtreme moves the stop one tick past it (no extra tick here).</summary>
		private void ex05()
		{
			_PriceActionEngine pa = null;
			try { pa = PriceActionEngine; } catch (Exception) { }
			if (pa == null || !pa.IsWarm) return;
			_Pivot pv = m_side > 0 ? (pa.NewPivotLow ? pa.LastLow(0) : null) : (pa.NewPivotHigh ? pa.LastHigh(0) : null);
			if (pv == null || !_Ps10Rules.Ex05Pivot(m_side, pv.isHigh, labelOf(pv), pv.extremeTime, m_fillTime)) return;
			double lo, hi; _Ps10Rules.Ex05Level(m_side, pv.price, out lo, out hi);
			GxTrailLow = lo; GxTrailHigh = hi;
			if (pv.price != m_trailLevel && journalOn()) trace(ETraceLevel.Journal, ID + " TRAIL side(" + m_side + ") ex05-" + (m_side > 0 ? "HL" : "LH") + "(" + _Ps10Rules.Num(pv.price) + ")");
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

		private void onFlat()
		{
			string r = GxLastCloseReason ?? "";
			if (string.IsNullOrEmpty(r)) r = Environment.ApplicationCode == EApplicationCode.Portfolio ? "MM" : "UNKNOWN";
			double pnl = NetProfit - m_netAtEntry;
			double rDollars = m_oneR * bpv() * Math.Max(1, m_tradeQty);
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Ps10Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") exit(" + ExitMode + ") plannedR$(" + _Ps10Rules.Num(rDollars) + ") pnl$(" + _Ps10Rules.Num(pnl) + ")");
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

		private double bpv() { try { return Bars.Info.BigPointValue; } catch (Exception) { return 0; } }

		// ---- logging ----

		private void armed(string name, int side, double entry, double structural, double widened, int q, Dictionary<string, string> ctx)
		{
			signal(side, entry, widened, ctx, true);
			if (!journalOn()) return;
			journalArm(name, entry, widened, ExitMode == EExitMode.Target ? m_day.Target : double.NaN, ctx);
			trace(ETraceLevel.Journal, ID + " ARM " + name + " side(" + side + ") entry(" + _Ps10Rules.Num(entry) + ") stop(" + _Ps10Rules.Num(structural) + ") widenedStop(" + _Ps10Rules.Num(widened) + ") target("
				+ (ExitMode == EExitMode.Target ? _Ps10Rules.Num(m_day.Target) : "trail") + ") qty(" + q + ") R$(" + _Ps10Rules.Num(q * Math.Abs(entry - widened) * bpv()) + ") floorTicks(" + m_floorTicks
				+ ") validBars(" + m_day.ValidBars + " x 5m)");
		}

		private void sizeZero(int side, double entry, double widened)
		{
			logSkip("size-0", "side(" + side + ") stop entry(" + _Ps10Rules.Num(entry) + ") widenedStop(" + _Ps10Rules.Num(widened) + ") risk$/ct(" + _Ps10Rules.Num(Math.Abs(entry - widened) * bpv()) + ") (see the SIZE line for the binding cap): attempt used");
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
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") entryLevel(" + EntryLevel + ") exitMode(" + ExitMode + ") migrationStart(" + MigrationStartHHMM + ") migrationAtr(" + _Ps10Rules.Num(MigrationAtrLong) + "/" + _Ps10Rules.Num(MigrationAtrShort)
				+ ") deltaAtr(" + _Ps10Rules.Num(DeltaAtrLong) + "/" + _Ps10Rules.Num(DeltaAtrShort) + ") deltaMinTicks(" + DeltaMinTicksLong + "/" + DeltaMinTicksShort + ") validBars(" + EntryValidBarsLong + "/" + EntryValidBarsShort
				+ ") stopBufferTicks(" + StopBufferTicksLong + "/" + StopBufferTicksShort + ") targetIb(" + _Ps10Rules.Num(TargetIbLong) + "/" + _Ps10Rules.Num(TargetIbShort) + ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection
				+ ") signal(Data2 5-minute, ATR5 " + _Ps10Rules.AtrLength + ") session(IB 10:30 ET, flat-by 15:55 ET, cut-off " + NoEntryMinutesBeforeFlat + " min) newsExitMin(" + (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off")
				+ ") sizing(" + SizingMode + " risk " + _Ps10Rules.Num(RiskPct) + ") family(" + PortfolioFamily + ")");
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
