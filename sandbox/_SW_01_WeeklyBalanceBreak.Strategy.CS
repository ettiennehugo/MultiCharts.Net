// ## 1. Identity
// Catalogue ID: SW-01
// ID mapping: SW-01 -> _SW_01_WeeklyBalanceBreak.Strategy.CS (class _SW_01_WeeklyBalanceBreak).
// Name: SW-01 weekly balance break (3-6-week composite)
// Header version: 2
// Rules version: specs/strategies/22-sw-01-weekly-balance-break.md Rev 1.2 (locked 2026-12-27). Full-spec rebuild in place of the 2026-11-15 sandbox port.
// Study class: _SW_01_WeeklyBalanceBreak
// File: sandbox/_SW_01_WeeklyBalanceBreak.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/22-sw-01-weekly-balance-break.md Rev 1.2 (catalogue SW-01, sections 2.1-2.3; programme overview sections 3-8, 7.6a).
// Taken from the source: the balance (the last Weeks completed weekly value areas, every consecutive pair overlapping by at least OverlapMinPct of the
// narrower one, WeeklyComposite(Weeks) not across a roll), AcceptDays consecutive daily closes (Session.rthClose at the RTH value end) beyond the composite
// edge + AcceptAtr x ATR20d with the edges frozen at the first acceptance close, from the next trading day the first 60-minute Data2 layer-0 HL (short: LH)
// whose extreme is on a later trading day, inside RTH and beyond the frozen edge, the buy-stop 1 tick above the confirming 60-minute bar valid 2 sixty-minute
// bars from the first send (RTH-only sends and fills), the stop edge - 0.25 W widened to the cost floor, the target edge + 1.0 W, hold up to 15 sessions;
// one trade per break; the break ends on a close back inside, after BreakValidDays, on a roll or on the fill; the short side is the mechanical mirror.
// Research assumption: none beyond the locked spec 22 section 14 decisions (all ten locked by Ettienne 2026-12-27). Prices the rules derive from W (the
// stop and the target) are rounded to the tick away from the entry, for the stop and for the target (order prices sit on the tick grid; GX spec rev 1.4 §4.14.1).
// The port (Gate, ExitMode EGxPreset, hostGate / entryCutoff, sandboxBook / RestingEntry, the Data1 ring lbBar / requireRing, the 60-bar Data1 window
// compare at RTH hour closes, the 15:55 ET flat-window close) is replaced by this rebuild; the file and class name are kept (spec 22 section 14 item 9).
//
// ## 3. Hypothesis
// Mechanism: multi-week balance means longer-term participants agree on value. An accepted break forces the range's responsive traders to rethink, and these
// flows play out over days (catalogue SW-01; Keller B4 section 8.4 transposed to weekly, Dalton; a hypothesis).
// Link: specs/strategies/22-sw-01-weekly-balance-break.md section 1. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: once per trading day, on the first Data1 bar at or after that day's RTH value end (Session.rthComplete; 16:00 ET on ES, earlier on an early-close
// day), dc = Session.rthClose and ATR20d are read. With no break armed and flat: the balance holds and dc > composite VAH + AcceptAtrLong x ATR20d freezes
// eVah / eVal / W and counts acceptance 1 (short: dc < VAL - AcceptAtrShort x ATR20d). Each later counted close beyond the frozen edge + AcceptAtr x ATR20d
// counts on; a close that does not resets (accept-failed). At AcceptDays the break is confirmed. From the next trading day the first new Data2 layer-0 pivot
// low labelled HL (deduped on LastLow(0).seq) whose extreme 60-minute bar lies wholly inside RTH (ET close >= 10:30 and <= the RTH value end) on a trading day
// after the confirmation day, with pivot price > eVah, locks the trigger 1 tick above the confirming 60-minute bar. Short: the mirror.
// Management: none from the host; no break-even, no trail, no adds.
// Exit: GX stop SW01LS / SW01SS, target SW01LT / SW01ST, market exits SW01LX / SW01SX (the MaxHoldDays time stop, the news exit when NewsExitMinutes > 0,
// the GX roll flatten before a splice). The host sends no exit order of its own; exitPlan is called in the same CalcBar as the first stop Send.
//
// ## 5. Timing
// Signal evaluated: closed Data1 bars only. CalcBar returns unless Bars.Status is EBarState.Close. Intra-bar order (spec 22 section 4, B2): (1)
// GxMinutesToNews = minutesToNews(), exitBar; (2) the Data2 guard (logMissingData, never before exitBar); (3) the new closed 60-minute Data2 bar flag
// (HtfClosedBar, read once per Data1 bar) and the PRICEACTION pivot dedupe; (4) the break-roll check, the daily acceptance count, the signal, the pending
// stop and the entry, reusing the same new-bar flag.
// Order sent: stop SW01LE / SW01SE first on an entry-eligible Data1 bar (ET close after 09:30, at or before the RTH value end, entryOpen() true) at or after
// 09:45 ET, re-sent on every entry-eligible closed Data1 bar while pending; not re-sent outside that window (exitDisarm when GxArmed).
// Can fill: a later entry-eligible Data1 bar for the resting stop (RTH only). IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: one trade per break. A trigger-passed, expired, size-0, no-target, side-off or gate skip of one HL does not end the break; a later HL may trade.
// Same session after a stop: the break ended at the fill, so a new break needs a fresh first acceptance close (never armed while a position is open).
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; NQ, CL, GC, ZN pooled for the test (catalogue SW-01). Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 60-minute. Data3 = 1-day (AdvDataStream).
// Data1: @ES 1-minute, 24h Globex template, dxFeed continuous unadjusted. Tests use data through 2024-12-31 only.
// Data2: @ES 60-minute, same symbol and template: the PRICEACTION pivots (PriceActionConfig.dataStream = 2) and the closed 60-minute bars that count the
// entry life. Required: no Data2 logs the missing series (after exitBar, so an open trade keeps GX) and trades nothing.
// Further series: a 1-day series as Data3 for ThreeCap (the research chart sets AdvDataStream = 3; the input default stays 0 = not set) and M-DAILY
// (DailyConfig.dataStream = 3).
// Warmup: Weeks completed weekly profiles (VP-2, RthSessions, keepWeeks 8), DailyContext.Atr20d (20 daily true ranges from Data3), a warm PRICEACTION engine on Data2.
//
// ## 9. Entry and filters
// All of these must be true: a confirmed break (balance, AcceptDays consecutive accepted closes, no roll since the first acceptance close), a qualifying HL
// (short: LH), an entry-eligible RTH Data1 bar at or after 09:45 ET, the Side input allows the side, not a roll-window day (IsRollWindow(day) || rollOn(1)),
// no EventBlackout, not inside the NewsExitMinutes window, the entry cut-off open, flat, the Data1 close not already at or beyond the trigger, the target at
// least 1 tick beyond the planned entry and a sizer q of at least 1.
// Skip when: warmup, weeks-lt-n, composite-crosses-roll, no-overlap, balance-no-close, accept-failed, break-failed, break-expired, break-roll, hl-rejected,
// trigger-passed, expired, no-target, roll-window, news, event-blackout, side-off, size-0, entry-cutoff, plan-rejected (rate-limited Info lines through
// logSkip, each naming the condition).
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
// Entry order: SW01LE / SW01SE (stop, Contracts.UserSpecified with q in Send).
// Exit orders: GX only (prefix SW01): SW01LS / SW01SS stop, SW01LT1 / SW01ST1 (unused with SingleTarget), SW01LT / SW01ST target, SW01LX / SW01SX market exits,
// SW01LF / SW01SF protective stops. The host creates no exit orders.
// Fill assumption: a stop rests until filled, cancelled or expired. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: GxMinutesToNews = minutesToNews() and exitBar on every closed Data1 bar. No break-even, no trail, no partial, no adds. The daily acceptance count
// keeps running while a position is open (the DAY line), but no new break is armed until flat.
//
// ## 13. Exits
// Exit orders: GX. Stop and target as above. MaxHoldDays is 15.
// Hard stop: eVah - StopWidthLong x W (short: eVal + StopWidthShort x W), widened to optionalCostFloor(1) ticks from the planned entry when shorter; GX EntryProvided.
// Target: eVah + TargetWidthLong x W (short: eVal - TargetWidthShort x W): GX SingleTarget, FinalTargetUnit Points, FinalTargetValue = |target - planned entry|;
// no-target skip when not at least 1 tick beyond the planned entry.
// Time exit: GX SessionExit HoldOvernight, MaxHoldDays = MaxHoldSessions (15): exit at the flat-by cutoff of the 15th open trading date after the entry session;
// TimeStopBars / TimeStopMinutes 0; FlatByHHMM -1. GX RollExit FlattenBeforeSplice closes a held position before a contract splice.
// Invalidation: before the fill, a counted close back inside the composite (break-failed), BreakValidDays trading days after confirmation (break-expired), a
// roll (break-roll), expiry after EntryValidBars counted 60-minute closes, trigger-passed, a gate or size-0 cancel the pending stop (exitDisarm when GxArmed, logged).
//
// ## 14. Regimes
// Suitable: multi-week balance (3-6 overlapping weekly value areas) followed by an accepted daily break.
// Unsuitable: composites across a roll, roll-window days, tier-1 news windows, Globex hours for entries.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "SW").
// Engines enabled: VP-2 weekly profiles (WeeklyProfiles.enabled; Week, WeeklyComposite, CompletedWeeks), F-SESS (Session.rthClose, Session.rthComplete,
// tradingDayKey, sessionClock, IsRthValueBarEt), M-DAILY (NeedsDaily, DailyConfig.dataStream 3, atrLength 20, atrRestartOnRoll false: DailyContext.Atr20d),
// M-PA (PriceActionConfig.enabled, dataStream 2), M-MTF (HtfClosedBar on Data2), M-EVENT (T1 -2/+10), M-INSTR (cost floor), embedded GX.
// _TodNormaliser and _DvpEngine are not used.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10 (no flatten). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; 60-minute closes and pivots are read only from closed Data2 bars (HtfClosedBar, PRICEACTION commits);
// ATR20d read at the RTH value end excludes today's incomplete daily bar.
// Repaint: Not applicable (closed bars only; a pivot is used from its confirmation bar).
// Survivorship: Not applicable
// Rolls: no entry on a roll-window day (IsRollWindow(day) || rollOn(1)); WeeklyComposite returns null across a roll (composite-crosses-roll); an active
// break ends (break-roll) on any roll bar (rollOn(1), or a late splice through rollResetOn(1), latched on every closed Data1 bar) or roll-window day between
// the first acceptance close and the fill, so the frozen edges are never compared with new-contract prices; continuous unadjusted data.
// Data quality: the break state, the frozen edges and the locked trigger live in member variables, never deep Bars[k] reads. Data2 pivots run 24h, so the
// engine's HL label can be relative to an overnight pivot: the extreme-in-RTH and later-trading-day filters reject those; NewPivotLow stays true for about
// 60 Data1 bars, so each pivot is handled once per seq.
// Other: a day with no RTH session never becomes rthComplete, is not counted and does not break the consecutive-acceptance chain.
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core is fixed; the registered sweep is Weeks {3, 6} x AcceptDays {1, 2} (4 cells).
//
// Input: Side
// Purpose: direction filter (spec 22 section 4 step 8; locked section 14 item 7).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly drops the short (downside) break entries, ShortOnly the long (upside) ones; a blocked side logs side-off at the send and the break stays armed.
// Interactions: the break itself is still tracked and logged (DAY line) for a blocked side; Side only removes its entries.
// Fixed or research-tuned: fixed
//
// Input: Weeks
// Purpose: the composite length and overlap window (spec 22 section 4 step 2; locked section 14 item 1).
// Default: 3
// Units: completed weekly profiles
// Range: 3 to 6 (outside is invalid: an Error line, no trades this run)
// Effect: the balance needs Week(1) ... Week(Weeks) with every consecutive pair overlapping by OverlapMinPct of the narrower VA; the edges come from WeeklyComposite(Weeks).
// Interactions: WeeklyProfiles keepWeeks 8 (>= 6); a longer composite is more often null across a roll (composite-crosses-roll).
// Fixed or research-tuned: research-tuned (sweep {3, 6})
//
// Input: OverlapMinPct
// Purpose: the minimum overlap of each consecutive pair of weekly value areas (spec 22 section 4 step 2).
// Default: 0.6
// Units: fraction of the narrower value area, 0 to 1 with 1 = 100% (not 0 to 100)
// Range: greater than 0 and at most 1 (outside is invalid: an Error line, no trades this run)
// Effect: overlap = min(VAH) - max(VAL) must be >= OverlapMinPct x the narrower width (inclusive at equality), else no-overlap.
// Interactions: Weeks (how many pairs must pass).
// Fixed or research-tuned: fixed (catalogue SW-01)
//
// Input: AcceptDays
// Purpose: the number of consecutive accepted daily closes that confirm the break (spec 22 section 4 step 3; locked section 14 item 3).
// Default: 2
// Units: daily closes (Session.rthClose at the RTH value end)
// Range: 1 to 3 (outside is invalid: an Error line, no trades this run)
// Effect: the break is confirmed on the AcceptDays-th consecutive close beyond the frozen edge + AcceptAtr x ATR20d; entries start the next trading day.
// Interactions: AcceptAtrLong / AcceptAtrShort; a no-RTH day is not counted and does not break the chain.
// Fixed or research-tuned: research-tuned (sweep {1, 2})
//
// Input: AcceptAtrLong
// Purpose: the long acceptance distance above the composite VAH (spec 22 section 4 steps 2-3).
// Default: 0.1
// Units: multiple of ATR20d (not a percentage)
// Range: 0 or more (a negative value is invalid: an Error line, no trades this run)
// Effect: an accepted long close needs dc > eVah + AcceptAtrLong x ATR20d (strict).
// Interactions: ATR20d (M-DAILY on Data3, 20 days); AcceptDays.
// Fixed or research-tuned: fixed (catalogue SW-01)
//
// Input: AcceptAtrShort
// Purpose: the short acceptance distance below the composite VAL (spec 22 section 5a).
// Default: 0.1
// Units: multiple of ATR20d (not a percentage)
// Range: 0 or more (a negative value is invalid: an Error line, no trades this run)
// Effect: an accepted short close needs dc < eVal - AcceptAtrShort x ATR20d (strict).
// Interactions: ATR20d (M-DAILY on Data3, 20 days); AcceptDays.
// Fixed or research-tuned: fixed (catalogue SW-01)
//
// Input: StopWidthLong
// Purpose: the long stop back inside the composite (spec 22 section 5).
// Default: 0.25
// Units: multiple of the composite width W = eVah - eVal (not a percentage)
// Range: greater than 0 (otherwise invalid: an Error line, no trades this run)
// Effect: the structural stop is eVah - StopWidthLong x W (floored to the tick), widened to the cost floor when closer to the planned entry.
// Interactions: the sizer's qR uses the widened stop distance, so a wide W often gives size-0 at RiskPct 0.01.
// Fixed or research-tuned: fixed (catalogue SW-01)
//
// Input: StopWidthShort
// Purpose: the short stop back inside the composite (spec 22 section 5a).
// Default: 0.25
// Units: multiple of the composite width W = eVah - eVal (not a percentage)
// Range: greater than 0 (otherwise invalid: an Error line, no trades this run)
// Effect: the structural stop is eVal + StopWidthShort x W (ceiled to the tick), widened to the cost floor when closer to the planned entry.
// Interactions: the sizer's qR uses the widened stop distance.
// Fixed or research-tuned: fixed (catalogue SW-01)
//
// Input: TargetWidthLong
// Purpose: the long target beyond the composite edge (spec 22 section 5).
// Default: 1.0
// Units: multiple of the composite width W (not a percentage)
// Range: greater than 0 (otherwise invalid: an Error line, no trades this run)
// Effect: GX SingleTarget at eVah + TargetWidthLong x W (floored to the tick); no-target when not at least 1 tick above the planned entry.
// Interactions: the HL trigger may already be far above eVah, so a small W can leave no room (no-target, the break stays armed).
// Fixed or research-tuned: fixed (catalogue SW-01)
//
// Input: TargetWidthShort
// Purpose: the short target beyond the composite edge (spec 22 section 5a).
// Default: 1.0
// Units: multiple of the composite width W (not a percentage)
// Range: greater than 0 (otherwise invalid: an Error line, no trades this run)
// Effect: GX SingleTarget at eVal - TargetWidthShort x W (ceiled to the tick); no-target when not at least 1 tick below the planned entry.
// Interactions: the LH trigger may already be far below eVal, so a small W can leave no room (no-target, the break stays armed).
// Fixed or research-tuned: fixed (catalogue SW-01)
//
// Input: EntryValidBarsLong
// Purpose: the life of the long pending buy-stop (spec 22 section 4 step 5; locked section 14 items 5 and 10).
// Default: 2
// Units: counted 60-minute Data2 closes after the first send
// Range: 1 to 12 (outside is invalid: an Error line, no trades this run)
// Effect: the stop expires (expired) once EntryValidBarsLong 60-minute closes have been detected on entry-eligible Data1 bars after the first send; on ES's
// on-the-hour closes a stop first sent at 09:45 uses 1 bar at 10:00 and expires at 11:00 if unfilled.
// Interactions: Globex 60-minute closes and closes after entryOpen() turns false do not count (R1); the life resumes on the next eligible RTH bar.
// Fixed or research-tuned: fixed
//
// Input: EntryValidBarsShort
// Purpose: the life of the short pending sell-stop (spec 22 section 5a).
// Default: 2
// Units: counted 60-minute Data2 closes after the first send
// Range: 1 to 12 (outside is invalid: an Error line, no trades this run)
// Effect: the stop expires (expired) once EntryValidBarsShort 60-minute closes have been detected on entry-eligible Data1 bars after the first send.
// Interactions: Globex 60-minute closes and closes after entryOpen() turns false do not count (R1).
// Fixed or research-tuned: fixed
//
// Input: BreakValidDays
// Purpose: the break expiry without an entry (spec 22 section 4 step 6; locked section 14 item 6).
// Default: 10
// Units: counted trading days after the confirmation day
// Range: 1 to 30 (outside is invalid: an Error line, no trades this run)
// Effect: on the BreakValidDays-th counted close after confirmation without a fill the break ends (break-expired) and any pending stop is cancelled.
// Interactions: a no-RTH day is not counted; break-failed and break-roll can end the break earlier.
// Fixed or research-tuned: fixed
//
// Input: MaxHoldSessions
// Purpose: the time stop (spec 22 section 5; locked section 14 item 8).
// Default: 15
// Units: trading sessions after the entry session (GX MaxHoldDays)
// Range: 1 to 30 (outside is invalid: an Error line, no trades this run)
// Effect: GX MaxHoldDays: the position is closed at the flat-by cutoff of the MaxHoldSessions-th open trading date after the entry session.
// Interactions: GX SessionExit HoldOvernight; GX flattens before a roll splice first when one comes earlier.
// Fixed or research-tuned: fixed (catalogue SW-01)
//
// Input: NewsExitMinutes
// Purpose: the pre-release exit and entry window before a tier-1 event (Prog 7.6; spec 22 section 7).
// Default: 0 (off)
// Units: minutes before a tier-1 release
// Range: 0 to 120 (outside is invalid: an Error line, no trades this run)
// Effect: GX closes an open position NewsExitMinutes before a T1 release; no new entry while 0 < MinutesTo(T1) < NewsExitMinutes + bar minutes (news skip).
// Interactions: the tier-1 EventBlackout -2/+10 blocks entries regardless of this input.
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: no new entry within this many minutes before the date-aware flat-by cutoff (owner 2026-11-22 22:50 CT, catalogue 2.1 "no new entries after 15:30").
// Default: 25 minutes
// Units: minutes before the GX flat-by cutoff (session end minus 5 minutes, early-close aware)
// Range: 0 or more (0 = off; a negative value is invalid: an Error line, no trades this run)
// Effect: entryOpen() is false from the cutoff minus NoEntryMinutesBeforeFlat until 18:00 ET (from the 15:29 ET bar on a normal day), so no stop is sent or re-sent then.
// Interactions: GxConfig.FlatByHHMM -1 (15:55 ET, early-close aware); the RTH-only entry gate is an extra explicit test because entryOpen() reopens at 18:00 ET.
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview section 7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset.
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1; AdvDataStream 0 or a Data index.
// Effect: sets the entry size through proposeSize(side, entry, structuralStop, widenedStop). ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: on the 1-minute + 60-minute research chart the daily series is Data3 (AdvDataStream = 3); in Portfolio Trader the caps use pm.book and the MM may lower or deny q (M-PORT); q < 1 skips (size-0), never a forced 1.
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-11-15 (kept for the 2026-12-27 rebuild). No result for this file has been read.
// catalogue-default: judge this file by its catalogue kill (pooled <= 0 R; K-FL, K-DR and the weekly 80% rotation control twin reported), catalogue section 2.3. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/Sw01Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified (record the Data2 60-minute stamps).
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
// Uncertainty: no run yet; a thin sample (0.5-1.5 events per month per market), so markets are pooled; the short side is unconfirmed; the holdout is still sealed.
// No automatic retune. No autonomous live trading. A later parameter change is a new set, written offline.
//
// ## 21. Log diagnostics
// journalArm name: SW01LE / SW01SE.
// logSignal tag: SW-01
// Skip / flatten lines: SW-01 CFG / DAY / SIGNAL / ARM / EXIT, and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the CFG / DAY / SIGNAL and skip lines). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together,
// also rename the internal _Sw01Rules, _Sw01Break and ESw01PivotLabel / ESw01Phase.
// The pure rules (_Sw01Rules, _Sw01Break) compile off-MC under SW01_OFFMC for tests/Sw01Tests; the strategy class is behind #if !SW01_OFFMC.
// No sandbox file derives from this class.
// IOG is disabled.


using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>SW-01 pivot label, mapped from EPivotLabel by the strategy (keeps the rules MultiCharts-free).</summary>
	internal enum ESw01PivotLabel { HL, LH, Other }

	/// <summary>SW-01 break phase: no break, counting acceptance closes, confirmed (entries allowed from the next trading day).</summary>
	internal enum ESw01Phase { Idle, Accepting, Confirmed }

	/// <summary>SW-01 rules that do not touch MultiCharts (spec 22 sections 4, 5, 5a, 8, 9). tests/Sw01Tests compiles this file with SW01_OFFMC.</summary>
	internal static class _Sw01Rules
	{
		/// <summary>The RTH open (09:30 ET) and the end of the shared opening block (09:45 ET).</summary>
		public static readonly TimeSpan RthOpenEt = new TimeSpan(9, 30, 0), BlockEndEt = new TimeSpan(9, 45, 0);
		public const int MinWeeks = 3, MaxWeeks = 6, MinAcceptDays = 1, MaxAcceptDays = 3, MinValidBars = 1, MaxValidBars = 12, MinBreakDays = 1, MaxBreakDays = 30, MinHold = 1, MaxHold = 30;

		/// <summary>Section 4 step 2 (locked section 14 item 1): one pair of weekly value areas overlaps by at least pct of the narrower width, inclusive at
		/// equality; both widths must be positive. overlap = min(VAH) - max(VAL).</summary>
		public static bool PairOverlaps(double vahA, double valA, double vahB, double valB, double pct)
		{
			if (double.IsNaN(vahA) || double.IsNaN(valA) || double.IsNaN(vahB) || double.IsNaN(valB)) return false;
			double wa = vahA - valA, wb = vahB - valB;
			if (!(wa > 0) || !(wb > 0)) return false;
			double narrow = Math.Min(wa, wb), overlap = Math.Min(vahA, vahB) - Math.Max(valA, valB);
			return overlap >= pct * narrow - 1e-9 * Math.Max(1.0, narrow);
		}

		/// <summary>Section 4 step 2: every consecutive pair (Week(k), Week(k+1)) overlaps. vah[0] / val[0] are Week(1). Returns -1 when the balance holds,
		/// else the index k (1-based week) of the first failing pair (Week(k), Week(k+1)).</summary>
		public static int BalanceFails(IList<double> vah, IList<double> val, double pct)
		{
			if (vah == null || val == null || vah.Count != val.Count || vah.Count < 2) return 0;
			for (int k = 0; k + 1 < vah.Count; k++)
				if (!PairOverlaps(vah[k], val[k], vah[k + 1], val[k + 1], pct)) return k + 1;
			return -1;
		}

		/// <summary>Section 4 step 2 / 5a: the side of a first acceptance close (+1 above VAH + acceptLong x ATR, -1 below VAL - acceptShort x ATR, strict), else 0.</summary>
		public static int FirstAcceptSide(double dc, double atr, double vah, double val, double acceptLong, double acceptShort)
		{
			if (double.IsNaN(dc) || double.IsNaN(atr) || !(atr > 0)) return 0;
			if (dc > vah + acceptLong * atr) return +1;
			if (dc < val - acceptShort * atr) return -1;
			return 0;
		}

		/// <summary>Section 4 step 3 / 5a: a further acceptance close beyond the frozen edge + accept x ATR (strict).</summary>
		public static bool Accepts(int side, double dc, double atr, double eVah, double eVal, double accept)
		{
			if (double.IsNaN(dc) || double.IsNaN(atr) || !(atr > 0)) return false;
			return side > 0 ? dc > eVah + accept * atr : dc < eVal - accept * atr;
		}

		/// <summary>Section 4 step 6 (b) / 5a: a counted close back inside the composite (long dc &lt;= eVah, short dc &gt;= eVal) before the fill.</summary>
		public static bool BackInside(int side, double dc, double eVah, double eVal) { return side > 0 ? dc <= eVah : dc >= eVal; }

		/// <summary>Section 4 step 4 / 5a: a pivot low labelled HL (short: a pivot high labelled LH).</summary>
		public static bool PivotMatches(int side, bool isHigh, ESw01PivotLabel label) { return side > 0 ? !isHigh && label == ESw01PivotLabel.HL : side < 0 && isHigh && label == ESw01PivotLabel.LH; }

		/// <summary>Section 4 step 4 (I5): the extreme 60-minute bar lies wholly inside RTH: it starts at or after 09:30 ET (ET close &gt;= 09:30 + bar minutes,
		/// 10:30 for 60) and ends at or before the day's RTH value end (16:00 ET, earlier on an early-close day). The 10:00-stamped bar (09:00-10:00) does not count.</summary>
		public static bool ExtremeInRth(TimeSpan extremeCloseEt, TimeSpan rthValueEnd, int barMinutes)
		{
			int m = barMinutes > 0 ? barMinutes : 60;
			return extremeCloseEt >= RthOpenEt + TimeSpan.FromMinutes(m) && extremeCloseEt <= rthValueEnd;
		}

		/// <summary>Section 4 step 4 / 5a: null when a matching pivot qualifies, else why not: before-entry-day (the extreme's trading day is not strictly after the
		/// confirmation day: a pre-confirmation pivot), extreme-outside-rth (an overnight or part-Globex extreme bar), not-beyond-edge (long price not above eVah;
		/// short not below eVal).</summary>
		public static string PivotQualifies(int side, DateTime extremeDay, DateTime confirmDay, TimeSpan extremeCloseEt, TimeSpan rthValueEnd, int barMinutes, double price, double eVah, double eVal)
		{
			if (!(extremeDay > confirmDay)) return "before-entry-day";
			if (!ExtremeInRth(extremeCloseEt, rthValueEnd, barMinutes)) return "extreme-outside-rth";
			if (side > 0 ? !(price > eVah) : !(price < eVal)) return "not-beyond-edge";
			return null;
		}

		/// <summary>Section 3 (I5): NewPivotLow / NewPivotHigh stay true until the next Data2 commit, so a pivot is new only when its seq differs from the last one handled.</summary>
		public static bool IsNewPivot(bool flag, long seq, long lastSeq) { return flag && seq != lastSeq; }

		/// <summary>Section 4 step 5 / 5a: buy-stop 1 tick above the confirming 60-minute bar's high (short: sell-stop 1 tick below its low).</summary>
		public static double Trigger(int side, double high, double low, double tick) { return side > 0 ? high + tick : low - tick; }

		/// <summary>Section 5 / 5a: the structural stop eVah - mult x W (short: eVal + mult x W), rounded to the tick away from the entry.</summary>
		public static double StructuralStop(int side, double eVah, double eVal, double w, double mult, double tick)
		{
			return side > 0 ? Floor(eVah - mult * w, tick) : Ceil(eVal + mult * w, tick);
		}

		/// <summary>Section 5 / 5a: the target eVah + mult x W (short: eVal - mult x W), rounded to the tick away from the entry.</summary>
		public static double TargetPrice(int side, double eVah, double eVal, double w, double mult, double tick)
		{
			return side > 0 ? Ceil(eVah + mult * w, tick) : Floor(eVal - mult * w, tick);   // GX spec rev 1.4 §4.14.1 Target role: away from the entry (long up, short down); the Floor / Ceil helpers move to TickGrid in Phase 4
		}

		public static double Floor(double x, double tick) { if (!(tick > 0)) return x; return Math.Round(Math.Floor(x / tick + 1e-9) * tick, 10); }
		public static double Ceil(double x, double tick) { if (!(tick > 0)) return x; return Math.Round(Math.Ceiling(x / tick - 1e-9) * tick, 10); }

		/// <summary>The cost floor: the stop at least floorDist from the planned entry (long min, short max); 0 leaves the stop unchanged.</summary>
		public static double Widen(int side, double entry, double stop, double floorDist)
		{
			if (!(floorDist > 0)) return stop;
			return side > 0 ? Math.Min(stop, entry - floorDist) : Math.Max(stop, entry + floorDist);
		}

		/// <summary>The stop sits on the protective side of the planned entry.</summary>
		/// <summary>GX spec rev 1.4 §4.14.4 step 4: the stop is at least 1 tick beyond the planned entry; tick-relative tolerance 1e-6 x tick, exact on grid prices for any tick size.</summary>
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

		/// <summary>Section 5 (no target behind entry): the target at least 1 tick beyond the planned entry (short: below), else no-target.</summary>
		public static bool TargetOk(int side, double target, double entry, double tick)
		{
			if (double.IsNaN(target) || double.IsNaN(entry)) return false;
			double eps = tick * 1e-6;
			return side > 0 ? target >= entry + tick - eps : target <= entry - tick + eps;
		}

		/// <summary>Section 4 step 5: the Data1 close at or beyond the trigger (long at or above, short at or below): trigger-passed.</summary>
		public static bool TriggerPassed(int side, double close, double trigger) { return side > 0 ? close >= trigger : close <= trigger; }

		/// <summary>Section 4 step 5 (locked section 14 item 10, I6, R2): an entry-eligible Data1 bar is an RTH value bar (at or before the day's RTH value end)
		/// with ET close strictly after 09:30, while entryOpen() is true. Globex bars never send, re-send or fill.</summary>
		public static bool EntryEligible(bool rthValueBar, TimeSpan closeEt, bool entryOpen) { return rthValueBar && closeEt > RthOpenEt && entryOpen; }

		/// <summary>Section 4 step 5: the shared 09:30-09:45 block: no first send on a Data1 bar with ET close before 09:45.</summary>
		public static bool OpeningBlock(TimeSpan closeEt) { return closeEt < BlockEndEt; }

		/// <summary>Section 4 step 5 (R1): the stop expires once validBars counted 60-minute closes have arrived after the first send.</summary>
		public static bool Expired(int barsSinceSend, int validBars) { return barsSinceSend >= validBars; }

		/// <summary>Side input as booleans: LongOnly blocks the short side, ShortOnly the long side.</summary>
		public static bool SideOff(int side, bool longAllowed, bool shortAllowed) { return side > 0 ? !longAllowed : side < 0 && !shortAllowed; }

		/// <summary>Section 9: culture-invariant ET HH:mm.</summary>
		public static string Clock(TimeSpan t) { return t.ToString(@"hh\:mm", CultureInfo.InvariantCulture); }
		public static string Date(DateTime d) { return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }

		/// <summary>StartCalc validation of the strategy inputs (spec 22 section 8.1 ranges). Empty when every input is valid.</summary>
		public static List<string> InputProblems(int weeks, double overlapPct, int acceptDays, double acceptLong, double acceptShort, double stopLong, double stopShort,
			double targetLong, double targetShort, int validLong, int validShort, int breakDays, int maxHold, int newsExitMinutes, int noEntryMinutes)
		{
			var bad = new List<string>();
			if (weeks < MinWeeks || weeks > MaxWeeks) bad.Add("Weeks(" + weeks + ") must be 3 to 6");
			if (double.IsNaN(overlapPct) || !(overlapPct > 0) || overlapPct > 1) bad.Add("OverlapMinPct(" + Num(overlapPct) + ") must be in (0, 1]");
			if (acceptDays < MinAcceptDays || acceptDays > MaxAcceptDays) bad.Add("AcceptDays(" + acceptDays + ") must be 1 to 3");
			if (double.IsNaN(acceptLong) || acceptLong < 0) bad.Add("AcceptAtrLong(" + Num(acceptLong) + ") must be >= 0");
			if (double.IsNaN(acceptShort) || acceptShort < 0) bad.Add("AcceptAtrShort(" + Num(acceptShort) + ") must be >= 0");
			if (double.IsNaN(stopLong) || !(stopLong > 0)) bad.Add("StopWidthLong(" + Num(stopLong) + ") must be > 0");
			if (double.IsNaN(stopShort) || !(stopShort > 0)) bad.Add("StopWidthShort(" + Num(stopShort) + ") must be > 0");
			if (double.IsNaN(targetLong) || !(targetLong > 0)) bad.Add("TargetWidthLong(" + Num(targetLong) + ") must be > 0");
			if (double.IsNaN(targetShort) || !(targetShort > 0)) bad.Add("TargetWidthShort(" + Num(targetShort) + ") must be > 0");
			if (validLong < MinValidBars || validLong > MaxValidBars) bad.Add("EntryValidBarsLong(" + validLong + ") must be 1 to 12");
			if (validShort < MinValidBars || validShort > MaxValidBars) bad.Add("EntryValidBarsShort(" + validShort + ") must be 1 to 12");
			if (breakDays < MinBreakDays || breakDays > MaxBreakDays) bad.Add("BreakValidDays(" + breakDays + ") must be 1 to 30");
			if (maxHold < MinHold || maxHold > MaxHold) bad.Add("MaxHoldSessions(" + maxHold + ") must be 1 to 30");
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

	/// <summary>The SW-01 break (spec 22 section 4 steps 2-6, section 5 pending lifecycle): the frozen composite edges, the consecutive acceptance count, the
	/// confirmation day, the break life, the locked HL / LH trigger and the pending stop's life. One trade per break.</summary>
	internal sealed class _Sw01Break
	{
		public ESw01Phase Phase { get; private set; }
		/// <summary>+1 upside break (long), -1 downside break (short), 0 none.</summary>
		public int Side { get; private set; }
		public double EVah { get; private set; }
		public double EVal { get; private set; }
		public double W { get; private set; }
		public int Accepted { get; private set; }
		public DateTime FirstAcceptDay { get; private set; }
		public DateTime ConfirmDay { get; private set; }
		/// <summary>Counted closes after the confirmation day (break-expired at BreakValidDays).</summary>
		public int DaysSinceConfirm { get; private set; }
		public bool Locked { get; private set; }
		public bool Pending { get; private set; }
		public double Pivot { get; private set; }
		public DateTime PivotTime { get; private set; }
		public DateTime ConfirmTime { get; private set; }
		public double Trigger { get; private set; }
		public double Stop { get; private set; }
		public double Target { get; private set; }
		public double SigHigh { get; private set; }
		public double SigLow { get; private set; }
		public int BarsSinceSend { get; private set; }

		public _Sw01Break() { Reset(); }

		public bool Active { get { return Phase != ESw01Phase.Idle; } }
		public bool Confirmed { get { return Phase == ESw01Phase.Confirmed; } }

		/// <summary>The break ends (fill, break-failed, break-expired, break-roll, accept-failed): no break, no signal, no pending stop.</summary>
		public void Reset()
		{
			Phase = ESw01Phase.Idle; Side = 0; Accepted = 0; DaysSinceConfirm = 0;
			EVah = EVal = W = double.NaN; FirstAcceptDay = ConfirmDay = DateTime.MinValue;
			DropSignal();
		}

		/// <summary>One HL / LH is dropped (trigger-passed, expired, size-0, no-target, a gate): the break stays armed for a later pivot.</summary>
		public void DropSignal()
		{
			Locked = Pending = false; BarsSinceSend = 0;
			Pivot = Trigger = Stop = Target = SigHigh = SigLow = double.NaN; PivotTime = ConfirmTime = DateTime.MinValue;
		}

		/// <summary>Section 4 step 2: the first acceptance close freezes the composite edges (eVah, eVal, W); AcceptDays 1 confirms on the same day.</summary>
		public string Start(int side, DateTime day, double vah, double val, int acceptDays)
		{
			Reset();
			Phase = ESw01Phase.Accepting; Side = side; EVah = vah; EVal = val; W = vah - val; Accepted = 1; FirstAcceptDay = day;
			if (Accepted >= acceptDays) { Phase = ESw01Phase.Confirmed; ConfirmDay = day; return "confirmed"; }
			return "accept";
		}

		/// <summary>Sections 4 steps 3 and 6 / 5a: one counted daily close on an active break. Returns the outcome: accept, confirmed, accept-failed (reset),
		/// break-failed (reset), break-expired (reset), holding, or warmup (ATR not warm: the close is not counted).</summary>
		public string DailyClose(DateTime day, double dc, double atr, double acceptLong, double acceptShort, int acceptDays, int breakValidDays)
		{
			if (Phase == ESw01Phase.Idle) return "idle";
			if (Phase == ESw01Phase.Accepting)
			{
				if (double.IsNaN(atr) || !(atr > 0) || double.IsNaN(dc)) return "warmup";
				if (!_Sw01Rules.Accepts(Side, dc, atr, EVah, EVal, Side > 0 ? acceptLong : acceptShort)) { Reset(); return "accept-failed"; }
				Accepted++;
				if (Accepted >= acceptDays) { Phase = ESw01Phase.Confirmed; ConfirmDay = day; DaysSinceConfirm = 0; return "confirmed"; }
				return "accept";
			}
			if (double.IsNaN(dc)) return "warmup";
			if (_Sw01Rules.BackInside(Side, dc, EVah, EVal)) { Reset(); return "break-failed"; }
			DaysSinceConfirm++;
			if (DaysSinceConfirm >= breakValidDays) { Reset(); return "break-expired"; }
			return "holding";
		}

		/// <summary>Entries are possible on trading days strictly after the confirmation day.</summary>
		public bool EntryDay(DateTime day) { return Phase == ESw01Phase.Confirmed && day > ConfirmDay; }

		/// <summary>Locks the first qualifying pivot's trigger, structural stop, target and confirming bar (the send waits for an entry-eligible bar).</summary>
		public void Lock(double pivot, DateTime pivotTime, DateTime confirmTime, double sigHigh, double sigLow, double trigger, double stop, double target)
		{
			Locked = true; Pending = false; BarsSinceSend = 0;
			Pivot = pivot; PivotTime = pivotTime; ConfirmTime = confirmTime; SigHigh = sigHigh; SigLow = sigLow; Trigger = trigger; Stop = stop; Target = target;
		}

		/// <summary>The first send: the entry life counts from here.</summary>
		public void Arm() { Pending = true; BarsSinceSend = 0; }

		/// <summary>A new closed 60-minute bar detected on an entry-eligible Data1 bar while the stop is pending (R1).</summary>
		public void SixtyMinuteClose() { if (Pending) BarsSinceSend++; }
	}
}

#if !SW01_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _SW_01_WeeklyBalanceBreak : _VolumeProfileFuturesBase
	{
		// Spec 22 section 8.1: typed nested enum.
		public enum ESide { Both, LongOnly, ShortOnly }      // default Both (locked)

		private const string ID = "SW-01";
		private const string RulesVersion = "spec22-rev1.2";
		private const int SignalDs = 2;                      // Data2 = 60-minute: pivots and the entry-life closes
		private const int DailyDs = 3;                       // Data3 = 1-day: M-DAILY (and ThreeCap through AdvDataStream = 3)

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public ESide Side { get; set; }
		[Input] public int Weeks { get; set; }
		[Input] public double OverlapMinPct { get; set; }
		[Input] public int AcceptDays { get; set; }
		[Input] public double AcceptAtrLong { get; set; }
		[Input] public double AcceptAtrShort { get; set; }
		[Input] public double StopWidthLong { get; set; }
		[Input] public double StopWidthShort { get; set; }
		[Input] public double TargetWidthLong { get; set; }
		[Input] public double TargetWidthShort { get; set; }
		[Input] public int EntryValidBarsLong { get; set; }
		[Input] public int EntryValidBarsShort { get; set; }
		[Input] public int BreakValidDays { get; set; }
		[Input] public int MaxHoldSessions { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		public _SW_01_WeeklyBalanceBreak(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Side = ESide.Both;
			Weeks = 3; OverlapMinPct = 0.6; AcceptDays = 2;
			AcceptAtrLong = 0.1; AcceptAtrShort = 0.1;
			StopWidthLong = 0.25; StopWidthShort = 0.25;
			TargetWidthLong = 1.0; TargetWidthShort = 1.0;
			EntryValidBarsLong = 2; EntryValidBarsShort = 2;
			BreakValidDays = 10; MaxHoldSessions = 15;
			NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "SW"; } }

		private IOrderPriced m_leStp, m_seStp;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_invalid, m_cfgLogged, m_floorResolved, m_rollSeen;
		private int m_floorTicks;
		private readonly _Sw01Break m_brk = new _Sw01Break();
		private DateTime m_countDay = DateTime.MinValue;
		private long m_lowSeq = -1, m_highSeq = -1;

		// The last closed 60-minute Data2 bar (section 4 intra-bar step 3).
		private DateTime m_t60 = DateTime.MinValue;
		private double m_h60 = double.NaN, m_l60 = double.NaN;

		// Pending stop entry (spec 22 section 5).
		private bool m_armed;
		private int m_restQty;
		private double m_pWidened = double.NaN;

		// Trade state.
		private bool m_inTrade;
		private int m_side, m_tradeQty, m_sessionsHeld;
		private DateTime m_tradeDay = DateTime.MinValue;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR;

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			WeeklyProfiles.enabled = true;   // VP-2: Week(k), WeeklyComposite(n), CompletedWeeks (RthSessions, keepWeeks 8, rollPolicy Reset)
			NeedsDaily = true; DailyConfig.dataStream = 3; DailyConfig.atrLength = 20; DailyConfig.atrRestartOnRoll = false;   // M-DAILY from the Data3 daily series
			PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;   // M-PA: 60-minute pivots on Data2 (locked section 14 item 4)
			GxOrderPrefix = "SW01"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650)
			m_leStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "SW01LE", EOrderAction.Buy));
			m_seStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "SW01SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			NeedsDaily = true; DailyConfig.dataStream = 3; DailyConfig.atrRestartOnRoll = false;   /* owner 2026-11-16: carry the 20-day ATR over the roll (PR #46); _CustomSignal reads NeedsDaily / DailyConfig.dataStream inside base.StartCalc, so they are re-applied first */ DailyConfig.atrLength = 20;
			WeeklyProfiles.enabled = true;
			PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _Sw01Rules.InputProblems(Weeks, OverlapMinPct, AcceptDays, AcceptAtrLong, AcceptAtrShort, StopWidthLong, StopWidthShort, TargetWidthLong, TargetWidthShort,
				EntryValidBarsLong, EntryValidBarsShort, BreakValidDays, MaxHoldSessions, NewsExitMinutes, NoEntryMinutesBeforeFlat);
			if (bad.Count > 0)
			{
				m_invalid = true;
				trace(ETraceLevel.Error, ID + " Error: invalid inputs, no trades this run: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_invalid = false; m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false; m_rollSeen = false;
			m_brk.Reset(); m_countDay = DateTime.MinValue; m_lowSeq = m_highSeq = -1;
			m_t60 = DateTime.MinValue; m_h60 = m_l60 = double.NaN;
			m_armed = false; m_restQty = 0; m_pWidened = double.NaN;
			resetTrade();
		}

		private void resetTrade()
		{
			m_inTrade = false; m_side = 0; m_tradeQty = 0; m_sessionsHeld = 0; m_tradeDay = DateTime.MinValue;
			m_fill = 0; m_mfe = 0; m_mae = 0; m_oneR = 0;
		}

		// Coder 2026-11-22 (Analyst native retest of #152: entries filled after the flat-by cutoff): no entry order is sent on or after
		// the cutoff bar (session end minus 5 minutes, early-close aware) until 18:00 ET; an order sent on that bar would fill after the cutoff.
		// Coder 2026-11-22 (owner 22:50 CT): catalogue 2.1 "no new entries after 15:30" as the NoEntryMinutesBeforeFlat input (default 25; 0 = off).
		private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }   // #146 date-aware cutoff

		/// <summary>Spec 22 section 4 intra-bar order (B2): (1) GxMinutesToNews, exitBar; (2) the Data2 guard; (3) the new closed 60-minute Data2 bar flag and the
		/// pivot dedupe; (4) the break-roll check, the daily count (also while in position), then, flat, the signal, the pending stop and the entry.</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();
			if (rollOn(1) || rollResetOn(1)) m_rollSeen = true;      // latched on every closed Data1 bar (a late splice too), consumed by the break-roll check
			DateTime et = ToEastern(Bars.Time[0]);
			TimeSpan closeEt = et.TimeOfDay;
			DateTime day = tradingDayKey(Bars.Time[0]);
			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos, day);
			if (pos != 0) track(day);
			GxMinutesToNews = minutesToNews();
			exitBar();                                                 // (1)
			if (pos != 0) afterExitBar();
			else if (m_inTrade) onFlat();
			// Spec 22 section 5: while flat, armed && !GxArmed = the resting stop filled and was stopped out on the same bar: the break is used.
			if (pos == 0 && m_armed && !GxArmed) { m_armed = false; m_restQty = 0; endBreak("filled", "the pending stop filled and GX closed the position on the fill bar: one trade per break", false); }
			if (m_invalid) return;
			if (!IsExist(2)) { logMissingData("Data2"); return; }     // (2) after exitBar (spec 22 section 2, B2)
			bool new60 = readData2();                                  // (3) one new-bar flag for this Data1 bar
			_Pivot pv = newPivot();
			rollCheck(day);                                            // (4)
			dailyCount(pos);
			if (pos != 0) return;
			setupBar(day, et, closeEt, new60, pv);
		}

		/// <summary>Section 4 intra-bar step (3): a new closed 60-minute Data2 bar (M-MTF closed-bar rule through HtfClosedBar), read once per Data1 bar.</summary>
		private bool readData2()
		{
			DateTime t; double o, h, l, c, v;
			try { HtfClosedBar(SignalDs, 0, out t, out o, out h, out l, out c, out v); } catch (Exception) { return false; }
			if (t == m_t60) return false;
			m_t60 = t; m_h60 = h; m_l60 = l;
			return true;
		}

		/// <summary>Section 3 (I5): the PRICEACTION layer-0 pivot new on this Data1 bar for the break's side, deduped on LastLow(0).seq / LastHigh(0).seq (the
		/// engine flags stay true until the next Data2 commit). Both seqs are consumed on every bar, so a pivot seen while idle is never offered later.</summary>
		private _Pivot newPivot()
		{
			_PriceActionEngine pa = null;
			try { pa = PriceActionEngine; } catch (Exception) { }
			if (pa == null || !pa.IsWarm) return null;
			_Pivot lo = null, hi = null;
			if (pa.NewPivotLow) { _Pivot p = pa.LastLow(0); if (p != null && _Sw01Rules.IsNewPivot(true, p.seq, m_lowSeq)) { m_lowSeq = p.seq; lo = p; } }
			if (pa.NewPivotHigh) { _Pivot p = pa.LastHigh(0); if (p != null && _Sw01Rules.IsNewPivot(true, p.seq, m_highSeq)) { m_highSeq = p.seq; hi = p; } }
			if (m_brk.Side > 0) return lo;
			if (m_brk.Side < 0) return hi;
			return null;
		}

		private static ESw01PivotLabel labelOf(_Pivot pv) { return pv.label == EPivotLabel.HL ? ESw01PivotLabel.HL : pv.label == EPivotLabel.LH ? ESw01PivotLabel.LH : ESw01PivotLabel.Other; }

		// ---- the break (spec 22 section 4 steps 1-3 and 6) ----

		/// <summary>Section 4 step 6 (d) (B3): from the first acceptance close until the fill, a roll bar (rollOn(1) or a late splice, latched) or a roll-window
		/// trading day ends the break and cancels any pending stop (break-roll).</summary>
		private void rollCheck(DateTime day)
		{
			bool roll = m_rollSeen;
			m_rollSeen = false;
			if (!m_brk.Active) return;
			if (roll || IsRollWindow(day))
				endBreak("break-roll", "trading day " + _Sw01Rules.Date(day) + (roll ? " has a roll / splice bar" : " is a roll-window day") + ": the frozen edges eVah(" + _Sw01Rules.Num(m_brk.EVah) + ") eVal(" + _Sw01Rules.Num(m_brk.EVal) + ") belong to the old contract", true);
		}

		/// <summary>Section 4 steps 1-3 and 6 (b, c), once per trading day on the first Data1 bar at or after the RTH value end (Session.rthComplete): dc =
		/// Session.rthClose, ATR20d from M-DAILY (Data3; today's daily bar is not complete yet). Runs while in position too, but arms no new break then.</summary>
		private void dailyCount(int pos)
		{
			SessionStats s = Session;
			if (s == null || !s.rthComplete || s.globexDate == m_countDay) return;
			DateTime day = s.globexDate;
			m_countDay = day;
			double dc = s.rthClose, atr = double.NaN;
			try { atr = DailyContext != null ? DailyContext.Atr20d : double.NaN; } catch (Exception) { atr = double.NaN; }
			string state;
			if (m_brk.Active)
			{
				int side = m_brk.Side;
				state = m_brk.DailyClose(day, dc, atr, AcceptAtrLong, AcceptAtrShort, AcceptDays, BreakValidDays);
				if (state == "accept-failed")
					logSkip(state, "day " + _Sw01Rules.Date(day) + " side(" + side + ") close(" + _Sw01Rules.Num(dc) + ") not beyond the frozen edge + AcceptAtr x atr20d(" + _Sw01Rules.Num(atr) + "): the break resets");
				else if (state == "break-failed" || state == "break-expired")
				{
					cancelResting();
					logSkip(state, "day " + _Sw01Rules.Date(day) + " side(" + side + ") " + (state == "break-failed" ? "close(" + _Sw01Rules.Num(dc) + ") back inside the composite before the fill" : "BreakValidDays(" + BreakValidDays + ") trading days after confirmation without a fill") + ": the break ends");
				}
				else if (state == "warmup") logSkip("warmup", "day " + _Sw01Rules.Date(day) + ": close(" + _Sw01Rules.Num(dc) + ") atr20d(" + _Sw01Rules.Num(atr) + ") not ready: the close is not counted");
			}
			else state = firstAcceptance(day, dc, atr, pos);
			if (traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, ID + " DAY day(" + _Sw01Rules.Date(day) + ") close(" + _Sw01Rules.Num(dc) + ") atr20d(" + _Sw01Rules.Num(atr) + ") state(" + state + ") side(" + m_brk.Side + ") accepted(" + m_brk.Accepted
					+ ") eVah(" + _Sw01Rules.Num(m_brk.EVah) + ") eVal(" + _Sw01Rules.Num(m_brk.EVal) + ") W(" + _Sw01Rules.Num(m_brk.W) + ") pos(" + pos + ")");
		}

		/// <summary>Section 4 step 2 / 5a: with no break armed and flat, the balance on the last Weeks completed weekly profiles and the composite, then the
		/// first acceptance close freezes eVah / eVal / W. Returns the DAY state (the failing gate or accept / confirmed).</summary>
		private string firstAcceptance(DateTime day, double dc, double atr, int pos)
		{
			string d = _Sw01Rules.Date(day);
			if (pos != 0) return "in-position";   // the count runs while in position, but no new break is armed (section 4 step 1)
			if (double.IsNaN(atr) || !(atr > 0) || double.IsNaN(dc) || !(dc > 0)) { logSkip("warmup", "day " + d + ": close(" + _Sw01Rules.Num(dc) + ") atr20d(" + _Sw01Rules.Num(atr) + ") not ready"); return "warmup"; }
			int done = CompletedWeeks;
			if (done < Weeks) { logSkip("weeks-lt-n", "day " + d + ": CompletedWeeks(" + done + ") < Weeks(" + Weeks + ")"); return "weeks-lt-n"; }
			var vah = new List<double>(); var val = new List<double>();
			for (int k = 1; k <= Weeks; k++)
			{
				VpExtra wk = Week(k);
				if (wk == null) { logSkip("weeks-lt-n", "day " + d + ": Week(" + k + ") missing (CompletedWeeks " + done + ")"); return "weeks-lt-n"; }
				vah.Add(wk.vah); val.Add(wk.val);
			}
			VpExtra comp = WeeklyComposite(Weeks);
			if (comp == null) { logSkip("composite-crosses-roll", "day " + d + ": WeeklyComposite(" + Weeks + ") is null (its weeks cross a roll)"); return "composite-crosses-roll"; }
			int failAt = _Sw01Rules.BalanceFails(vah, val, OverlapMinPct);
			if (failAt >= 0) { logSkip("no-overlap", "day " + d + ": Week(" + failAt + ") [" + _Sw01Rules.Num(val[Math.Max(0, failAt - 1)]) + ", " + _Sw01Rules.Num(vah[Math.Max(0, failAt - 1)]) + "] and Week(" + (failAt + 1) + ") overlap less than OverlapMinPct(" + _Sw01Rules.Num(OverlapMinPct) + ") of the narrower"); return "no-overlap"; }
			int side = _Sw01Rules.FirstAcceptSide(dc, atr, comp.vah, comp.val, AcceptAtrLong, AcceptAtrShort);
			if (side == 0) { logSkip("balance-no-close", "day " + d + ": close(" + _Sw01Rules.Num(dc) + ") inside composite [" + _Sw01Rules.Num(comp.val) + ", " + _Sw01Rules.Num(comp.vah) + "] +/- AcceptAtr x atr20d(" + _Sw01Rules.Num(atr) + ")"); return "balance-no-close"; }
			if (rollDay(day)) { logSkip("roll-window", "day " + d + ": no break is armed on a roll-window day (the frozen edges would belong to the old contract)"); return "roll-window"; }
			return m_brk.Start(side, day, comp.vah, comp.val, AcceptDays);
		}

		/// <summary>Ends the break (fill, break-roll, fill-and-stop) and cancels a resting stop; logs a skip line for the non-fill reasons.</summary>
		private void endBreak(string key, string detail, bool skip)
		{
			cancelResting();
			m_brk.Reset();
			if (skip) logSkip(key, detail);
			else if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, ID + " BREAK end(" + key + ") " + detail);
		}

		/// <summary>Stops re-sending the resting stop and disarms GX while flat (the break or the signal has ended).</summary>
		private void cancelResting()
		{
			bool had = m_armed;
			m_armed = false; m_restQty = 0;
			if (had && GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
		}

		// ---- the signal and the pending stop (spec 22 section 4 steps 4-7, section 5) ----

		/// <summary>Flat, Data2 present: the counted 60-minute closes (R1), the pending stop, the HL / LH lock, the first send on an entry-eligible bar after 09:45.</summary>
		private void setupBar(DateTime day, DateTime et, TimeSpan closeEt, bool new60, _Pivot pv)
		{
			if (!m_brk.Confirmed) return;
			bool open = entryOpen();
			bool rthBar = IsRthValueBarEt(et);
			bool eligible = _Sw01Rules.EntryEligible(rthBar, closeEt, open);
			if (new60 && eligible) m_brk.SixtyMinuteClose();          // R1: only closes detected on entry-eligible Data1 bars count
			if (m_brk.Pending) { pendingBar(day, closeEt, eligible, rthBar && closeEt > _Sw01Rules.RthOpenEt && !open); return; }
			if (!m_brk.Locked)
			{
				if (pv == null || !m_brk.EntryDay(day) || !offerPivot(pv)) return;
			}
			if (!eligible)
			{
				if (rthBar && closeEt > _Sw01Rules.RthOpenEt && !open) logSkip("entry-cutoff", "side(" + m_brk.Side + ") locked trigger(" + _Sw01Rules.Num(m_brk.Trigger) + ") held at " + _Sw01Rules.Clock(closeEt) + " ET: at or after the entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + "); waits for the next RTH bar");
				return;                                                // an HL confirmed outside RTH waits for the first entry-eligible RTH bar (section 14 item 10)
			}
			if (_Sw01Rules.OpeningBlock(closeEt)) return;              // the shared 09:30-09:45 block applies to the first send
			armStop(day, closeEt);
		}

		/// <summary>Section 4 step 4 / 5a: the first matching pivot whose extreme lies wholly inside RTH on a trading day after the confirmation day, beyond the
		/// frozen edge, locks the trigger 1 tick beyond the confirming 60-minute bar, the stop edge -/+ StopWidth x W and the target edge +/- TargetWidth x W.</summary>
		private bool offerPivot(_Pivot pv)
		{
			int side = m_brk.Side;
			if (!_Sw01Rules.PivotMatches(side, pv.isHigh, labelOf(pv))) return false;
			DateTime xEt = ToEastern(pv.extremeTime), xDay = tradingDayKey(pv.extremeTime);
			TimeSpan confirmEt = ToEastern(pv.confirmTime).TimeOfDay;
			string why = _Sw01Rules.PivotQualifies(side, xDay, m_brk.ConfirmDay, xEt.TimeOfDay, RthValueEndEt(xDay), barMinutes(SignalDs), pv.price, m_brk.EVah, m_brk.EVal);
			if (why != null)
			{
				logSkip("hl-rejected", "side(" + side + ") " + (side > 0 ? "HL" : "LH") + "(" + _Sw01Rules.Num(pv.price) + ") extreme " + _Sw01Rules.Date(xDay) + " " + _Sw01Rules.Clock(xEt.TimeOfDay) + " ET confirmed " + _Sw01Rules.Clock(confirmEt) + " ET: " + why
					+ " (confirmation day " + _Sw01Rules.Date(m_brk.ConfirmDay) + ", eVah " + _Sw01Rules.Num(m_brk.EVah) + ", eVal " + _Sw01Rules.Num(m_brk.EVal) + ")");
				return false;
			}
			double h, l;
			if (!confirmingBar(pv.confirmTime, out h, out l)) return false;
			double tick = orderTick();
			double trigger = roundPx(EPriceRole.StopEntry, side > 0, _Sw01Rules.Trigger(side, h, l, tick));   // GX spec rev 1.4 §4.14.4 step 1: the stop entry the harder way (structural and target are on the grid from the rules' Floor / Ceil)
			double structural = _Sw01Rules.StructuralStop(side, m_brk.EVah, m_brk.EVal, m_brk.W, side > 0 ? StopWidthLong : StopWidthShort, tick);
			double target = _Sw01Rules.TargetPrice(side, m_brk.EVah, m_brk.EVal, m_brk.W, side > 0 ? TargetWidthLong : TargetWidthShort, tick);
			m_brk.Lock(pv.price, pv.extremeTime, pv.confirmTime, h, l, trigger, structural, target);
			if (traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, ID + " SIGNAL side(" + side + ") pivotTime(" + _Sw01Rules.Clock(xEt.TimeOfDay) + ") confirmTime(" + _Sw01Rules.Clock(confirmEt) + ") pivot(" + _Sw01Rules.Num(pv.price) + ") trigger(" + _Sw01Rules.Num(trigger)
					+ ") stop(" + _Sw01Rules.Num(structural) + ") target(" + _Sw01Rules.Num(target) + ") eVah(" + _Sw01Rules.Num(m_brk.EVah) + ") eVal(" + _Sw01Rules.Num(m_brk.EVal) + ") W(" + _Sw01Rules.Num(m_brk.W) + ")");
			return true;
		}

		/// <summary>The confirming 60-minute bar (the bar PRICEACTION committed): the closed bar read this Data1 bar, else Data2 bar 0 or 1 with that time.</summary>
		private bool confirmingBar(DateTime t, out double high, out double low)
		{
			high = low = double.NaN;
			if (m_t60 == t) { high = m_h60; low = m_l60; return true; }
			IInstrument d2 = BarsOfData(SignalDs);
			for (int k = 0; k <= 1 && k <= d2.CurrentBar; k++)
				if (d2.Time[k] == t) { high = d2.High[k]; low = d2.Low[k]; return true; }
			return false;
		}

		/// <summary>The first send on an entry-eligible bar at or after 09:45 ET: side, gates, trigger-passed, no-target, the cost floor, the sizer; exitPlan in
		/// the same CalcBar as the first Send. A skip drops this HL only; the break stays armed.</summary>
		private void armStop(DateTime day, TimeSpan closeEt)
		{
			int side = m_brk.Side;
			double trigger = m_brk.Trigger, structural = m_brk.Stop, target = m_brk.Target;
			var ctx = new Dictionary<string, string> { { "pivot", _Sw01Rules.Num(m_brk.Pivot) }, { "eVah", _Sw01Rules.Num(m_brk.EVah) }, { "eVal", _Sw01Rules.Num(m_brk.EVal) }, { "W", _Sw01Rules.Num(m_brk.W) },
				{ "target", _Sw01Rules.Num(target) }, { "confirmDay", _Sw01Rules.Date(m_brk.ConfirmDay) }, { "bar", _Sw01Rules.Clock(closeEt) } };
			if (sideOff(side)) { dropSignal("side-off", "side(" + side + ") blocked by Side(" + Side + "): the locked trigger is not sent; the break stays armed", trigger, ctx); return; }
			string g = gateKey(day);
			if (g != null) { dropSignal(g, "side(" + side + ") " + gateDetail(g, day) + ": the locked trigger is not sent; the break stays armed", trigger, ctx); return; }
			if (_Sw01Rules.TriggerPassed(side, Bars.Close[0], trigger)) { dropSignal("trigger-passed", "side(" + side + ") close(" + _Sw01Rules.Num(Bars.Close[0]) + ") already " + (side > 0 ? "at or above" : "at or below") + " the trigger(" + _Sw01Rules.Num(trigger) + ") at the first send: no stop; the break stays armed", trigger, ctx); return; }
			if (!_Sw01Rules.TargetOk(side, target, trigger, orderTick())) { dropSignal("no-target", "side(" + side + ") target(" + _Sw01Rules.Num(target) + ") not at least 1 tick " + (side > 0 ? "above" : "below") + " the planned entry(" + _Sw01Rules.Num(trigger) + "); the break stays armed", trigger, ctx); return; }
			if (!_Sw01Rules.StopOk(side, trigger, structural, orderTick())) { dropSignal("plan-rejected", "side(" + side + ") trigger(" + _Sw01Rules.Num(trigger) + ") stop(" + _Sw01Rules.Num(structural) + ") not at least 1 tick beyond the trigger" + (double.IsNaN(structural) || double.IsInfinity(structural) ? " risk$/ct(n/a: no stop)" : !(side * (trigger - structural) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _Sw01Rules.Num(Math.Abs(trigger - structural) * bpv()) + ")") + "; the break stays armed", trigger, ctx); return; }   // GX spec rev 1.4 §4.14.4 step 4: StopOk on the rounded structural and the rounded widened stop before proposeSize
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, side > 0, _Sw01Rules.Widen(side, trigger, structural, m_floorTicks * orderTick()));   // GX spec rev 1.4 §4.14.4 step 3: the widened stop re-rounded
			if (!_Sw01Rules.StopOk(side, trigger, widened, orderTick())) { dropSignal("plan-rejected", "side(" + side + ") trigger(" + _Sw01Rules.Num(trigger) + ") widenedStop(" + _Sw01Rules.Num(widened) + ") not at least 1 tick beyond the trigger" + (double.IsNaN(widened) || double.IsInfinity(widened) ? " risk$/ct(n/a: no stop)" : !(side * (trigger - widened) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _Sw01Rules.Num(Math.Abs(trigger - widened) * bpv()) + ")") + "; the break stays armed", trigger, ctx); return; }
			int q = proposeSize(side, trigger, structural, widened);
			if (q < 1)
			{
				dropSignal("size-0", "side(" + side + ") stop entry(" + _Sw01Rules.Num(trigger) + ") widenedStop(" + _Sw01Rules.Num(widened) + ") risk$/ct(" + _Sw01Rules.Num(Math.Abs(trigger - widened) * bpv()) + ") RiskPct(" + _Sw01Rules.Num(RiskPct) + ") (see the SIZE line for the binding cap); the break stays armed", widened, ctx);
				return;
			}
			m_brk.Arm();   // the entry life counts from this first send
			m_pWidened = widened; m_restQty = 0;
			if (!sendStop(q)) return;
			armed(side > 0 ? "SW01LE" : "SW01SE", side, trigger, structural, m_pWidened, q, ctx);
		}

		/// <summary>A closed Data1 bar while the stop is pending (fill check done): expiry after EntryValidBars counted 60-minute closes, then outside the
		/// entry window the stop is not re-sent (exitDisarm when GxArmed; the life resumes on the next eligible bar), trigger-passed on the resend, the side and
		/// gates, then proposeSize and the resend (exitPlan again whenever q != m_restQty || !GxArmed).</summary>
		private void pendingBar(DateTime day, TimeSpan closeEt, bool eligible, bool pastCutoff)
		{
			int side = m_brk.Side, valid = side > 0 ? EntryValidBarsLong : EntryValidBarsShort;
			if (_Sw01Rules.Expired(m_brk.BarsSinceSend, valid)) { cancelPending("expired", "side(" + side + ") stop(" + _Sw01Rules.Num(m_brk.Trigger) + ") not filled within EntryValidBars(" + valid + ") counted 60-minute closes of the first send (bar " + _Sw01Rules.Clock(closeEt) + " ET): pending stop cancelled; the break stays armed"); return; }
			if (!eligible)
			{
				cancelResting();                                       // not working outside RTH / after the cut-off: no Globex fill; the pending state is kept
				if (pastCutoff) logSkip("entry-cutoff", "side(" + side + ") pending stop(" + _Sw01Rules.Num(m_brk.Trigger) + ") not re-sent at " + _Sw01Rules.Clock(closeEt) + " ET: at or after the entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + "); resumes on the next RTH bar");
				return;
			}
			if (_Sw01Rules.TriggerPassed(side, Bars.Close[0], m_brk.Trigger)) { cancelPending("trigger-passed", "side(" + side + ") close(" + _Sw01Rules.Num(Bars.Close[0]) + ") " + (side > 0 ? "at or above" : "at or below") + " the unfilled trigger(" + _Sw01Rules.Num(m_brk.Trigger) + "): not re-sent, pending stop cancelled; the break stays armed"); return; }
			if (sideOff(side)) { cancelPending("side-off", "side(" + side + ") blocked by Side(" + Side + "): pending stop cancelled"); return; }
			string g = gateKey(day);
			if (g != null) { cancelPending(g, "side(" + side + ") " + gateDetail(g, day) + ": pending stop cancelled; the break stays armed"); return; }
			int q = proposeSize(side, m_brk.Trigger, m_brk.Stop, m_pWidened);
			if (q < 1) { cancelPending("size-0", "side(" + side + ") pending stop(" + _Sw01Rules.Num(m_brk.Trigger) + ") risk$/ct(" + _Sw01Rules.Num(Math.Abs(m_brk.Trigger - m_pWidened) * bpv()) + ") RiskPct(" + _Sw01Rules.Num(RiskPct) + ") sizer q 0 (see the SIZE line for the binding cap): stop cancelled; the break stays armed"); return; }
			sendStop(q);
		}

		/// <summary>exitPlan when the quantity changed or GX is not armed, then the stop Send through the entry cut-off.</summary>
		private bool sendStop(int q)
		{
			int side = m_brk.Side;
			string name = side > 0 ? "SW01LE" : "SW01SE";
			double trigger = m_brk.Trigger;
			if (q != m_restQty || !GxArmed)
			{
				configureGx(trigger, m_brk.Target);
				double gxStop = exitPlan(side > 0, trigger, m_brk.Stop, q, market(m_brk.Stop), name);
				if (double.IsNaN(gxStop)) { cancelPending("plan-rejected", "side(" + side + ") GX exitPlan rejected the plan"); return false; }
				m_pWidened = gxStop; m_restQty = q;
			}
			m_armed = true;
			if (side > 0) (entryOpen() ? m_leStp : null)?.Send(trigger, q);
			else (entryOpen() ? m_seStp : null)?.Send(trigger, q);
			return true;
		}

		/// <summary>Cancels the resting stop (not re-sent from this bar), disarms GX and logs the reason. The break stays armed for a later HL / LH.</summary>
		private void cancelPending(string key, string detail)
		{
			cancelResting();
			m_brk.DropSignal();
			logSkip(key, detail);
		}

		/// <summary>A skip at the first send: the HL / LH is dropped (logged, signal event taken=false); the break stays armed.</summary>
		private void dropSignal(string key, string detail, double stop, Dictionary<string, string> ctx)
		{
			int side = m_brk.Side; double trigger = m_brk.Trigger;
			m_brk.DropSignal();
			logSkip(key, detail);
			signal(side, trigger, stop, ctx, false);
		}

		private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }   // spec 22 section 4 step 7 / section 7 (PS-24:763)

		/// <summary>The entry gates of spec 22 section 4 step 7 (roll window, EventBlackout, news window, cut-off): null when open, else the skip key.</summary>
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
			if (key == "roll-window") return "trading day " + _Sw01Rules.Date(day) + " is a roll-window day (G0-c)";
			if (key == "event-blackout") return "tier-1 blackout -2/+10 at " + _Sw01Rules.Clock(et) + " ET";
			if (key == "news") return "minutesTo(" + _Sw01Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + ")";
			return "bar " + _Sw01Rules.Clock(et) + " ET at or after the entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + ")";
		}

		private bool sideOff(int side) { return _Sw01Rules.SideOff(side, Side != ESide.ShortOnly, Side != ESide.LongOnly); }

		// ---- GX (spec 22 section 5) ----

		private void configureGx(double plannedEntry, double target)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = ETargetMode.SingleTarget; GxConfig.T1Value = 0;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);   // edge +/- TargetWidth x W from the planned entry
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.HoldOvernight;
			GxConfig.MaxHoldDays = MaxHoldSessions;   // 15: exit at the flat-by cutoff of the 15th open trading date after the entry session
			GxConfig.FlatByHHMM = -1;
			GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;
			GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;
			GxConfig.NewsExitMinutes = NewsExitMinutes;
			GxConfig.ExitControl = EExitControl.None;
		}

		private ExitMarket market(double structural)
		{
			ExitMarket mkt = new ExitMarket();
			mkt.Tick = orderTick(); mkt.FloorTicks = m_floorTicks;
			try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			mkt.EntryStop = structural; mkt.SignalLow = m_brk.SigLow; mkt.SignalHigh = m_brk.SigHigh;   // the confirming 60-minute bar
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);   // Data1 minutes: GX steps on every closed Data1 bar
			return mkt;
		}

		// ---- position ----

		/// <summary>The pending stop filled: one trade per break, so the break ends here (section 4 step 6 a).</summary>
		private void onFill(int pos, DateTime day)
		{
			m_inTrade = true;
			m_side = pos > 0 ? +1 : -1;
			m_armed = false; m_restQty = 0;
			if (m_brk.Active) { m_brk.Reset(); if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, ID + " BREAK end(filled) side(" + m_side + "): one trade per break"); }
			m_fill = StrategyInfo.AvgEntryPrice;
			m_mfe = 0; m_mae = 0; m_netAtEntry = NetProfit;
			m_tradeDay = day; m_sessionsHeld = 0;
		}

		private void track(DateTime day)
		{
			if (day != m_tradeDay) { m_tradeDay = day; m_sessionsHeld++; }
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
			double rDollars = m_oneR * bpv() * Math.Max(1, m_tradeQty);
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Sw01Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") sessionsHeld(" + m_sessionsHeld + ") plannedR$(" + _Sw01Rules.Num(rDollars) + ") pnl$(" + _Sw01Rules.Num(pnl) + ")");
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
			journalArm(name, entry, widened, m_brk.Target, ctx);
			trace(ETraceLevel.Journal, ID + " ARM " + name + " side(" + side + ") entry(" + _Sw01Rules.Num(entry) + ") stop(" + _Sw01Rules.Num(structural) + ") widenedStop(" + _Sw01Rules.Num(widened) + ") target("
				+ _Sw01Rules.Num(m_brk.Target) + ") qty(" + q + ") R$(" + _Sw01Rules.Num(q * Math.Abs(entry - widened) * bpv()) + ") floorTicks(" + m_floorTicks
				+ ") validBars(" + (side > 0 ? EntryValidBarsLong : EntryValidBarsShort) + " x 60m) maxHold(" + MaxHoldSessions + ")");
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
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") Weeks(" + Weeks + ") overlapMinPct(" + _Sw01Rules.Num(OverlapMinPct) + ") AcceptDays(" + AcceptDays + ") acceptAtr(" + _Sw01Rules.Num(AcceptAtrLong) + "/" + _Sw01Rules.Num(AcceptAtrShort)
				+ ") stopW(" + _Sw01Rules.Num(StopWidthLong) + "/" + _Sw01Rules.Num(StopWidthShort) + ") targetW(" + _Sw01Rules.Num(TargetWidthLong) + "/" + _Sw01Rules.Num(TargetWidthShort) + ") validBars(" + EntryValidBarsLong + "/" + EntryValidBarsShort
				+ ") breakValidDays(" + BreakValidDays + ") maxHold(" + MaxHoldSessions + ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ") signal(Data2 60-minute, daily Data" + DailyDs
				+ ") session(HoldOvernight, RTH-only entries, cut-off " + NoEntryMinutesBeforeFlat + " min) newsExitMin(" + (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off") + ") sizing(" + SizingMode + " risk " + _Sw01Rules.Num(RiskPct)
				+ ") family(" + PortfolioFamily + ")");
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
