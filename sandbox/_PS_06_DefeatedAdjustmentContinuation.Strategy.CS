// ## 1. Identity
// Catalogue ID: PS-06
// ID mapping: PS-06 -> _PS_06_DefeatedAdjustmentContinuation.Strategy.CS (class _PS_06_DefeatedAdjustmentContinuation).
// Name: PS-06 defeated adjustment continuation (Keller IX-2)
// Header version: 2
// Rules version: specs/strategies/18-ps-06-defeated-adjustment-continuation.md Rev 1.2 (locked 2026-12-27). Full-spec rebuild in place of the 2026-11-15 sandbox port.
// Study class: _PS_06_DefeatedAdjustmentContinuation
// File: sandbox/_PS_06_DefeatedAdjustmentContinuation.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/18-ps-06-defeated-adjustment-continuation.md Rev 1.2 (catalogue PS-06, PS-05, sections 2.1-2.3; programme overview sections 3-8, 7.6a).
// Taken from the source: the gap filter as PS-05 (open >= prior VAH + GapMinAtrLong x ATR20d, gap <= GapMaxAtrLong x ATR20d; short mirror) plus the intentional
// gap-against-value delta, the adjustment (a Data1 low <= open - RetracePctLong x gap by 10:30 ET), the defeat check (no closed 5-minute Data2 close inside
// [prior VAL, prior VAH] from the 09:35 close until the fill), the first confirmed 5-minute layer-0 HL after the touch's 5-minute bar and above the adjustment
// low confirmed by 10:30 ET, the buy-stop 1 tick above the confirming 5-minute bar valid 2 five-minute bars from the first send, the stop HL - 1 tick
// widened to the cost floor, the target open + TargetGapLong x gap (or the EX-05 trail), flat by 15:55 ET; the short side is the mechanical mirror.
// Research assumption: none beyond the locked spec 18 section 14 decisions (all eight locked by Ettienne 2026-12-27).
// The port (Gate, ExitMode EGxPreset, hostGate / entryCutoff, sandboxBook / RestingEntry, the Data1 ring lbBar / requireRing, the 5-bar Data1 HL window tested
// only from 10:30) is replaced by this rebuild; the file and class name are kept (spec 18 section 14 item 8).
//
// ## 3. Hypothesis
// Mechanism: an open outside prior value first tests back toward the prior value area (the adjustment). If the test fails to get inside, the responsive
// participants are defeated and the repricing is ratified, so the move continues in the gap direction (catalogue PS-06, Keller B3 IX-2; a hypothesis).
// Link: specs/strategies/18-ps-06-defeated-adjustment-continuation.md section 1. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: the day-open bar is the first Data1 bar with ET close after 09:30 and Session.rthOpen > 0 (the 09:31 bar; the 09:30 bar never opens the day, B1).
// There the gap filter runs once (prior RTH profile present and not across a roll splice, ATR20d warm, the open far enough outside value, the gap not too
// large, the gap sign agreeing with the open's side of value). A Data1 low at or below the retrace level with ET close in (09:30, SignalEndHHMM] marks the
// adjustment; then the first new Data2 layer-0 pivot low labelled HL with extremeTime after touchBarEnd (the 5-minute ceiling of the touch's Data1 close, R1)
// and price above the adjustment low, confirmed by SignalEndHHMM, locks the trigger 1 tick above the confirming 5-minute bar; the stop is armed on that bar
// (or on the first Data1 bar at or after 09:45 ET, the opening block) and re-sent on every closed Data1 bar while pending. Short: the mirror.
// Management: none from the host beyond the EX-05 trail level in the Trail cell; no break-even, no adds, no time stop.
// Exit: GX stop PS06LS / PS06SS, target PS06LT / PS06ST (GapTarget), market exits PS06LX / PS06SX (flat by 15:55 ET, news exit when NewsExitMinutes > 0).
// The host sends no exit order of its own; exitPlan is called in the same CalcBar as the first stop Send.
//
// ## 5. Timing
// Signal evaluated: closed Data1 bars only. CalcBar returns unless Bars.Status is EBarState.Close. Intra-bar order (spec 18 section 4): (1) the new closed
// 5-minute Data2 bar flag (HtfClosedBar, read once per Data1 bar); (2) GxMinutesToNews = minutesToNews(), GxInvalidate cleared when flat, exitBar; (3) the
// Data2 guard; (4) the day open, the adjustment, the defeat check, the pivot, the pending stop and the entry, reusing the same new-bar flag.
// Order sent: stop PS06LE / PS06SE on the arming bar (never before the 09:45 ET Data1 bar), re-sent on every closed Data1 bar while pending.
// Can fill: a later Data1 bar for the resting stop. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: one attempt per trading day, both sides together. The attempt is used when the stop entry is first armed, or by a size-0, no-target,
// trigger-passed, side-off or gate skip at the arm.
// Same session after a stop: no. A cancelled or expired stop does not give the attempt back.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; NQ as correlated replication (catalogue PS-06, programme overview section 6 item 8). Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 5-minute. Data3 = 1-day (AdvDataStream).
// Data1: @ES 1-minute, 24h Globex template (the prior RTH close and the overnight bars exist), dxFeed continuous unadjusted. Tests use data through 2024-12-31 only.
// Data2: @ES 5-minute, same symbol and template: the PRICEACTION pivots (PriceActionConfig.dataStream = 2) and the 5-minute value-area closes. Required: no Data2
// logs the missing series (after exitBar, so an open trade keeps GX) and trades nothing.
// Further series: a 1-day series as Data3 for ThreeCap (the research chart sets AdvDataStream = 3; the input default stays 0 = not set) and M-DAILY
// (DailyConfig.dataStream = 3).
// Warmup: one completed Own RTH profile (the prior value area), DailyContext.Atr20d (20 daily true ranges from Data3), a warm PRICEACTION engine on Data2.
//
// ## 9. Entry and filters
// All of these must be true: a prior RTH profile that does not cross a roll splice, ATR20d > 0, the RTH open and prior RTH close known, the gap filter, the
// adjustment touch by SignalEndHHMM, no 5-minute close inside the prior value area before the fill, a qualifying HL (short: LH) confirmed by SignalEndHHMM,
// the bar at or after 09:45 ET, the Side input allows the side, not a roll-window day (IsRollWindow(day) || rollOn(1)), no EventBlackout, not inside the
// NewsExitMinutes window, the entry cut-off open, the attempt unused, the Data1 close not already at or beyond the trigger, the target at least 1 tick
// beyond the planned entry (GapTarget) and a sizer q of at least 1.
// Skip when: warmup, prior-crosses-roll, no-gap, open-inside-value, gap-too-large, gap-against-value, no-retrace, value-reentry, signal-deadline, hl-rejected,
// no-target, trigger-passed, expired, roll-window, news, event-blackout, cutoff, side-off, size-0, attempt-used, plan-rejected (rate-limited Info lines
// through logSkip, each naming the condition).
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
// Entry order: PS06LE / PS06SE (stop, Contracts.UserSpecified with q in Send).
// Exit orders: GX only (prefix PS06): PS06LS / PS06SS stop, PS06LT1 / PS06ST1 (unused with SingleTarget), PS06LT / PS06ST target, PS06LX / PS06SX market exits,
// PS06LF / PS06SF protective stops. The host creates no exit orders.
// Fill assumption: a stop rests until filled, cancelled or expired. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: GxMinutesToNews = minutesToNews() and exitBar on every closed Data1 bar; in the Trail cell the EX-05 level (GxTrailLow / GxTrailHigh) follows
// confirmed 5-minute HLs (short: LHs) whose extreme is after the fill. GxInvalidate stays false and is cleared whenever flat. No break-even, no partial, no adds.
//
// ## 13. Exits
// Hard stop: the HL pivot price - 1 tick (short: the LH pivot price + 1 tick), widened to optionalCostFloor(1) ticks from the planned entry when shorter; GX EntryProvided.
// Target: ExitMode GapTarget: GX SingleTarget, FinalTargetUnit Points, FinalTargetValue = |open + TargetGapLong x gap - planned entry| (short: open - TargetGapShort x gap);
// no-target skip when not at least 1 tick beyond the planned entry. ExitMode Trail: no target, GX BarExtreme trail started immediately on the EX-05 level
// (GxTrailLow / GxTrailHigh = -inf / +inf until a confirmed pivot after the fill; the raw pivot price, GX adds the tick).
// Time exit: flat by 15:55 ET (GxConfig.SessionExit = FlatBy, FlatByHHMM = -1, early-close aware); TimeStopBars / TimeStopMinutes / MaxHoldDays 0. No overnight hold.
// Invalidation: before the fill, a 5-minute close inside the prior value area (value-reentry), expiry after EntryValidBars 5-minute closes from the first send,
// trigger-passed, a gate or size-0 cancels the pending stop (exitDisarm when GxArmed, logged). No post-fill invalidation exit (locked item 5).
//
// ## 14. Regimes
// Suitable: gap days that open outside prior value and whose adjustment fails to get back inside.
// Unsuitable: opens inside value, oversized gaps, roll-window days, tier-1 news windows.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "PS").
// Engines enabled: F-SESS (Session.rthOpen, Session.priorRthClose, tradingDayKey, sessionClock), F-PROF (PriorRthProfile, DevelopingSource Own, OwnProfileWindow Rth),
// M-DAILY (NeedsDaily, DailyConfig.dataStream 3, atrLength 20, atrRestartOnRoll false: DailyContext.Atr20d), M-PA (PriceActionConfig.enabled, dataStream 2),
// M-MTF (HtfClosedBar on Data2), M-EVENT (T1 -2/+10), M-INSTR (cost floor), embedded GX.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10 (no flatten). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; 5-minute closes and pivots are read only from closed Data2 bars (HtfClosedBar, PRICEACTION commits).
// Repaint: Not applicable (closed bars only; a pivot is used from its confirmation bar).
// Survivorship: Not applicable
// Rolls: no entry on a roll-window day (IsRollWindow(day) || rollOn(1)); a prior RTH profile across a splice gives no setup (prior-crosses-roll, read through
// profileCrossesRoll because PriorRthProfile() does not stamp VpExtra.crossesRoll); continuous unadjusted data.
// Data quality: the day state, the adjustment low and the locked trigger live in member variables, never deep Bars[k] reads. Data2 pivots run 24h, so the
// engine's HL label can be relative to an overnight pivot: the strict extremeTime > touchBarEnd and price > adjustment-low filters reject those.
// Other: after a no-RTH day the carried-forward Session.priorRthClose and the last completed RTH profile are used (spec 18 section 7, I5).
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core is fixed; the registered sweep is RetracePctLong / RetracePctShort {0.38, 0.50} x ExitMode {GapTarget, Trail} (4 cells).
//
// Input: Side
// Purpose: direction filter (spec 18 section 4 step 10; locked section 14 item 6).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly drops the short (gap down) setup, ShortOnly the long (gap up) setup; a blocked side logs side-off at the arm and uses the day's attempt.
// Interactions: the gap sign picks at most one side per day; Side only removes it. The PS-06 DIAG line is still written for the blocked side's gap day.
// Fixed or research-tuned: fixed
//
// Input: ExitMode
// Purpose: the exit rule (spec 18 section 5; locked section 14 item 7).
// Default: GapTarget
// Units: enum EPs06Exit { GapTarget, Trail }
// Range: GapTarget, Trail
// Effect: GapTarget exits at open + TargetGapLong x gap (short: open - TargetGapShort x gap) through a GX SingleTarget; Trail has no target and trails GX BarExtreme
// under confirmed 5-minute HLs (short: above LHs) after the fill (EX-05, PS-25 wiring).
// Interactions: TargetGapLong / TargetGapShort and the no-target skip matter only with GapTarget; both keep the HL stop and the 15:55 ET flat-by.
// Fixed or research-tuned: research-tuned (sweep axis {GapTarget, Trail})
//
// Input: RetracePctLong
// Purpose: the long adjustment depth as a fraction of the gap (spec 18 section 4 step 3).
// Default: 0.5
// Units: fraction of the gap, 0 to 1 with 1 = 100% (not 0 to 100)
// Range: greater than 0 and at most 1 (outside is invalid: an Error line, no trades this run)
// Effect: the long adjustment needs a Data1 low <= open - RetracePctLong x gap by SignalEndHHMM; a larger value needs a deeper test back toward value.
// Interactions: SignalEndHHMM (touch deadline); the defeat check still ends the day on any 5-minute close inside value.
// Fixed or research-tuned: research-tuned (sweep {0.38, 0.50})
//
// Input: RetracePctShort
// Purpose: the short adjustment depth as a fraction of the gap (spec 18 section 5a).
// Default: 0.5
// Units: fraction of the gap, 0 to 1 with 1 = 100% (not 0 to 100)
// Range: greater than 0 and at most 1 (outside is invalid: an Error line, no trades this run)
// Effect: the short adjustment needs a Data1 high >= open + RetracePctShort x gap by SignalEndHHMM; a larger value needs a deeper test back toward value.
// Interactions: SignalEndHHMM (touch deadline); the defeat check still ends the day on any 5-minute close inside value.
// Fixed or research-tuned: research-tuned (sweep {0.38, 0.50})
//
// Input: GapMinAtrLong
// Purpose: the minimum distance of a gap-up open above the prior VAH (spec 18 section 4 step 2; PS-05 parity, locked section 14 item 1).
// Default: 0.25
// Units: multiple of ATR20d (not a percentage)
// Range: 0 or more (a negative value is invalid: an Error line, no trades this run)
// Effect: the long setup needs open >= prior VAH + GapMinAtrLong x ATR20d, else open-inside-value.
// Interactions: ATR20d (M-DAILY on Data3, 20 days); must be below GapMaxAtrLong.
// Fixed or research-tuned: fixed (PS-05)
//
// Input: GapMinAtrShort
// Purpose: the minimum distance of a gap-down open below the prior VAL (spec 18 section 5a; PS-05 parity).
// Default: 0.25
// Units: multiple of ATR20d (not a percentage)
// Range: 0 or more (a negative value is invalid: an Error line, no trades this run)
// Effect: the short setup needs open <= prior VAL - GapMinAtrShort x ATR20d, else open-inside-value.
// Interactions: ATR20d (M-DAILY on Data3, 20 days); must be below GapMaxAtrShort.
// Fixed or research-tuned: fixed (PS-05)
//
// Input: GapMaxAtrLong
// Purpose: the maximum gap-up size (spec 18 section 4 step 2; PS-05 parity).
// Default: 1.5
// Units: multiple of ATR20d (not a percentage)
// Range: greater than GapMinAtrLong (otherwise invalid: an Error line, no trades this run)
// Effect: the long setup needs gap = open - prior RTH close <= GapMaxAtrLong x ATR20d, else gap-too-large.
// Interactions: ATR20d; GapMinAtrLong.
// Fixed or research-tuned: fixed (PS-05)
//
// Input: GapMaxAtrShort
// Purpose: the maximum gap-down size (spec 18 section 5a; PS-05 parity).
// Default: 1.5
// Units: multiple of ATR20d (not a percentage)
// Range: greater than GapMinAtrShort (otherwise invalid: an Error line, no trades this run)
// Effect: the short setup needs gap = prior RTH close - open <= GapMaxAtrShort x ATR20d, else gap-too-large.
// Interactions: ATR20d; GapMinAtrShort.
// Fixed or research-tuned: fixed (PS-05)
//
// Input: TargetGapLong
// Purpose: the long GapTarget distance beyond the open (spec 18 section 5; catalogue "1.0 x gap size beyond the open").
// Default: 1.0
// Units: multiple of the gap (not a percentage)
// Range: greater than 0 (0 or less is invalid: an Error line, no trades this run)
// Effect: the long target is open + TargetGapLong x gap; a target not at least 1 tick above the planned entry skips no-target.
// Interactions: used only when ExitMode = GapTarget.
// Fixed or research-tuned: fixed (catalogue PS-06)
//
// Input: TargetGapShort
// Purpose: the short GapTarget distance beyond the open (spec 18 section 5a).
// Default: 1.0
// Units: multiple of the gap (not a percentage)
// Range: greater than 0 (0 or less is invalid: an Error line, no trades this run)
// Effect: the short target is open - TargetGapShort x gap; a target not at least 1 tick below the planned entry skips no-target.
// Interactions: used only when ExitMode = GapTarget.
// Fixed or research-tuned: fixed (catalogue PS-06)
//
// Input: EntryValidBarsLong
// Purpose: the life of the pending long buy-stop (spec 18 section 4 step 7, I2).
// Default: 2
// Units: new closed 5-minute Data2 bars counted from the Data1 bar of the first send
// Range: 1 to 12 (outside is invalid: an Error line, no trades this run)
// Effect: the pending stop is cancelled (expired) on the Data1 bar where the EntryValidBarsLong-th new 5-minute close after the first send arrives; 5-minute bars held back by the 09:30-09:45 block do not count.
// Interactions: the 09:45 opening block; value-reentry, trigger-passed and the gates also cancel it.
// Fixed or research-tuned: fixed
//
// Input: EntryValidBarsShort
// Purpose: the life of the pending short sell-stop (spec 18 section 5a, I2).
// Default: 2
// Units: new closed 5-minute Data2 bars counted from the Data1 bar of the first send
// Range: 1 to 12 (outside is invalid: an Error line, no trades this run)
// Effect: the pending stop is cancelled (expired) on the Data1 bar where the EntryValidBarsShort-th new 5-minute close after the first send arrives; 5-minute bars held back by the 09:30-09:45 block do not count.
// Interactions: the 09:45 opening block; value-reentry, trigger-passed and the gates also cancel it.
// Fixed or research-tuned: fixed
//
// Input: SignalEndHHMM
// Purpose: the deadline for the adjustment touch and the HL / LH confirmation (spec 18 section 4 steps 3 and 5; locked section 14 item 2).
// Default: 1030 (10:30 ET)
// Units: ET HHMM of the bar close time
// Range: a valid HHMM with 0945 <= value <= 1200 (outside is invalid: an Error line, no trades this run)
// Effect: a Data1 touch closing after it does not count (no-retrace on the first Data1 bar after it); a pivot confirmed after it does not qualify (signal-deadline on the first 5-minute close after it).
// Interactions: the 09:45 opening block; the entry life may run past it for a stop armed by it.
// Fixed or research-tuned: fixed (catalogue PS-06 "by 10:30")
//
// Input: NewsExitMinutes
// Purpose: the pre-release exit and entry block (programme overview section 7.6).
// Default: 0 (off)
// Units: minutes before a tier-1 release
// Range: 0 to 120 (outside is invalid: an Error line, no trades this run)
// Effect: GX exits an open trade within NewsExitMinutes of a tier-1 release; no stop is sent or re-sent inside that window (news skip).
// Interactions: the event calendar (enabled in Create); EventBlackout -2/+10 blocks entries independently.
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: entry cut-off before the flat-by (catalogue 2.1 "no new entries after 15:30").
// Default: 25 minutes
// Units: minutes
// Range: 0 or more (0 = off; a negative value is invalid: an Error line, no trades this run)
// Effect: no entry order is sent when its fill bar would end within this many minutes of the date-aware flat-by cutoff; the 09:45-10:40 entry window is far from it on normal days.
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
// Predeclared before any result was read: yes, 2026-11-15 (kept for the 2026-12-27 rebuild). No result for this file has been read.
// catalogue-default: judge this file by its catalogue kill (combined PS-05/06 <= 0 R, or one leg carries everything; K-RT restricted to gap days), catalogue section 2.3. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/Ps06Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified.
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
// journalArm name: PS06LE / PS06SE.
// logSignal tag: PS-06
// Skip / flatten lines: PS-06 CFG / OPEN / ADJUST / SIGNAL / DIAG / ARM / TRAIL / EXIT, and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the CFG / OPEN / ADJUST / SIGNAL / DIAG and skip lines). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together,
// also rename the internal _Ps06Rules, _Ps06Day and EPs06PivotLabel.
// The pure rules (_Ps06Rules, _Ps06Day) compile off-MC under PS06_OFFMC for tests/Ps06Tests; the strategy class is behind #if !PS06_OFFMC.
// No sandbox file derives from this class.
// IOG is disabled.


using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>PS-06 pivot label, mapped from EPivotLabel by the strategy (keeps the rules MultiCharts-free).</summary>
	internal enum EPs06PivotLabel { HL, LH, Other }

	/// <summary>PS-06 rules that do not touch MultiCharts (spec 18 sections 4, 5, 5a, 8, 9). tests/Ps06Tests compiles this file with PS06_OFFMC.</summary>
	internal static class _Ps06Rules
	{
		/// <summary>The RTH open (09:30 ET), the end of the shared opening block (09:45 ET) and the first 5-minute close of the defeat check (09:35 ET).</summary>
		public static readonly TimeSpan RthOpenEt = new TimeSpan(9, 30, 0), BlockEndEt = new TimeSpan(9, 45, 0), FirstDefeatEt = new TimeSpan(9, 35, 0);
		public const int MinValidBars = 1, MaxValidBars = 12, MinSignalEnd = 945, MaxSignalEnd = 1200;

		/// <summary>Section 4 step 1 (B1): the day-open bar is an RTH value bar with ET close strictly after 09:30 and Session.rthOpen &gt; 0 (normally 09:31);
		/// the 09:30 bar (rthOpen still 0) never opens the day.</summary>
		public static bool OpenBar(bool rthValueBar, TimeSpan closeEt, double rthOpen) { return rthValueBar && closeEt > RthOpenEt && rthOpen > 0; }

		/// <summary>Section 4 steps 1-2 / 5a (locked section 14 item 1): the day's filters on the open bar. Returns null when one side qualifies (side +1 long on a
		/// gap up, -1 short on a gap down; gap = |open - prior close|), else the skip key: warmup (no prior RTH profile, ATR20d not warm, open or prior close
		/// unknown), prior-crosses-roll, no-gap, gap-against-value (the open outside value on the side opposite the gap: an intentional delta from PS-05, I5),
		/// open-inside-value (the open not at least GapMin x ATR20d beyond the near value edge), gap-too-large.</summary>
		public static string Context(bool hasPrior, bool priorCrossesRoll, double atr20d, double open, double priorClose, double priorVah, double priorVal,
			double gapMinLong, double gapMaxLong, double gapMinShort, double gapMaxShort, out int side, out double gap)
		{
			side = 0; gap = double.NaN;
			if (!hasPrior || double.IsNaN(atr20d) || !(atr20d > 0) || double.IsNaN(open) || !(open > 0) || double.IsNaN(priorClose) || !(priorClose > 0)) return "warmup";
			if (priorCrossesRoll) return "prior-crosses-roll";
			double g = open - priorClose;
			if (g == 0) return "no-gap";
			if ((g > 0 && open < priorVal) || (g < 0 && open > priorVah)) return "gap-against-value";
			int s = g > 0 ? +1 : -1;
			bool outside = s > 0 ? open >= priorVah + gapMinLong * atr20d : open <= priorVal - gapMinShort * atr20d;
			if (!outside) return "open-inside-value";
			double mag = Math.Abs(g);
			if (mag > (s > 0 ? gapMaxLong : gapMaxShort) * atr20d) return "gap-too-large";
			side = s; gap = mag;
			return null;
		}

		/// <summary>Section 4 step 3 / 5a: the retrace level open - pct x gap (short: open + pct x gap).</summary>
		public static double RetraceLevel(int side, double open, double gap, double pct) { return side > 0 ? open - pct * gap : open + pct * gap; }

		/// <summary>Section 4 step 3 / 5a: a Data1 low at or below the level (short: a high at or above it).</summary>
		public static bool Touched(int side, double high, double low, double level) { return side > 0 ? low <= level : high >= level; }

		/// <summary>Section 4 step 3: the touch window (09:30, SignalEndHHMM] on the Data1 ET close time.</summary>
		public static bool InTouchWindow(TimeSpan closeEt, int signalEndHhmm) { return closeEt > RthOpenEt && closeEt <= Hhmm(signalEndHhmm); }

		/// <summary>Sections 4 steps 3 and 5: an ET close time after SignalEndHHMM (no-retrace on Data1, signal-deadline on Data2).</summary>
		public static bool PastDeadline(TimeSpan closeEt, int signalEndHhmm) { return closeEt > Hhmm(signalEndHhmm); }

		/// <summary>Section 4 step 4 (locked section 14 item 5): a 5-minute close inside [VAL, VAH], both edges inclusive.</summary>
		public static bool InsideValue(double close, double val, double vah) { return close >= val && close <= vah; }

		/// <summary>Section 4 step 4: the defeat check runs on 5-minute closes at or after 09:35 ET.</summary>
		public static bool DefeatBar(TimeSpan close5Et) { return close5Et >= FirstDefeatEt; }

		/// <summary>Section 4 step 5 (I1, R1): touchBarEnd, the 5-minute ceiling of the touch's Data1 close time (09:55 gives 09:55, 09:53 gives 09:55).</summary>
		public static DateTime TouchBarEnd(DateTime touchClose)
		{
			long five = TimeSpan.FromMinutes(5).Ticks, r = touchClose.Ticks % five;
			return r == 0 ? touchClose : new DateTime(touchClose.Ticks - r + five, touchClose.Kind);
		}

		/// <summary>The deeper adjustment price: the lower low (short: the higher high); NaN starts fresh.</summary>
		public static double Deeper(int side, double current, double high, double low)
		{
			double x = side > 0 ? low : high;
			if (double.IsNaN(current)) return x;
			return side > 0 ? Math.Min(current, x) : Math.Max(current, x);
		}

		/// <summary>Section 4 step 5 / 5a: a pivot low labelled HL (short: a pivot high labelled LH).</summary>
		public static bool PivotMatches(int side, bool isHigh, EPs06PivotLabel label) { return side > 0 ? !isHigh && label == EPs06PivotLabel.HL : side < 0 && isHigh && label == EPs06PivotLabel.LH; }

		/// <summary>Section 4 step 5 / 5a (I1, R1): null when the matching pivot qualifies, else why not: before-touch-bar (extremeTime not strictly after
		/// touchBarEnd: the touch's own 5-minute bar or an overnight pivot), not-beyond-adjustment (price not above the adjustment low; short: not below the
		/// adjustment high), after-deadline (confirmation ET close after SignalEndHHMM).</summary>
		public static string PivotQualifies(int side, DateTime extremeTime, DateTime touchBarEnd, double price, double adjExtreme, TimeSpan confirmEt, int signalEndHhmm)
		{
			if (!(extremeTime > touchBarEnd)) return "before-touch-bar";
			if (double.IsNaN(adjExtreme) || (side > 0 ? !(price > adjExtreme) : !(price < adjExtreme))) return "not-beyond-adjustment";
			if (PastDeadline(confirmEt, signalEndHhmm)) return "after-deadline";
			return null;
		}

		/// <summary>Section 4 step 7 / 5a: buy-stop 1 tick above the confirming 5-minute bar's high (short: sell-stop 1 tick below its low).</summary>
		public static double Trigger(int side, double high, double low, double tick) { return side > 0 ? high + tick : low - tick; }

		/// <summary>Section 5: the structural stop, the pivot price - 1 tick (short: + 1 tick).</summary>
		public static double PivotStop(int side, double pivot, double tick) { return side > 0 ? pivot - tick : pivot + tick; }

		/// <summary>The cost floor: the stop at least floorDist from the planned entry (long min, short max); 0 leaves the stop unchanged.</summary>
		public static double Widen(int side, double entry, double stop, double floorDist)
		{
			if (!(floorDist > 0)) return stop;
			return side > 0 ? Math.Min(stop, entry - floorDist) : Math.Max(stop, entry + floorDist);
		}

		/// <summary>The stop sits on the protective side of the planned entry.</summary>
		public static bool StopValid(int side, double entry, double stop)
		{
			if (double.IsNaN(entry) || double.IsNaN(stop)) return false;
			return side > 0 ? stop < entry : stop > entry;
		}

		/// <summary>GX spec rev 1.3 §4.14.4 step 4: the stop is at least 1 tick beyond the planned entry; tick-relative tolerance 1e-6 x tick.</summary>
		public static bool StopOk(int side, double entry, double stop, double tick)
		{
			if (double.IsNaN(entry) || double.IsNaN(stop)) return false;
			double tol = 1e-6 * tick;   // GX spec rev 1.3 §4.14.4 item 4: tick-relative, exact on grid prices for any tick size
			return side > 0 ? stop <= entry - tick + tol : side < 0 && stop >= entry + tick - tol;
		}

		/// <summary>Section 5 / 5a: the GapTarget price open + mult x gap (short: open - mult x gap).</summary>
		public static double Target(int side, double open, double gap, double mult) { return side > 0 ? open + mult * gap : open - mult * gap; }

		/// <summary>Section 5 (no target behind entry): the target at least 1 tick beyond the planned entry (short: below), else no-target.</summary>
		public static bool TargetOk(int side, double target, double entry, double tick)
		{
			if (double.IsNaN(target) || double.IsNaN(entry)) return false;
			double eps = tick * 1e-6;
			return side > 0 ? target >= entry + tick - eps : target <= entry - tick + eps;
		}

		/// <summary>Section 4 step 7 (I3): the Data1 close at or beyond the trigger (long at or above, short at or below): trigger-passed.</summary>
		public static bool TriggerPassed(int side, double close, double trigger) { return side > 0 ? close >= trigger : close <= trigger; }

		/// <summary>Section 4 step 6 (locked section 14 item 4): no stop is sent on a Data1 bar with ET close before 09:45.</summary>
		public static bool OpeningBlock(TimeSpan closeEt) { return closeEt < BlockEndEt; }

		/// <summary>Section 4 step 7 (I2): the stop expires once validBars new 5-minute closes have arrived after the first send.</summary>
		public static bool Expired(int barsSinceSend, int validBars) { return barsSinceSend >= validBars; }

		/// <summary>Side input as booleans: LongOnly blocks the short side, ShortOnly the long side.</summary>
		public static bool SideOff(int side, bool longAllowed, bool shortAllowed) { return side > 0 ? !longAllowed : side < 0 && !shortAllowed; }

		/// <summary>Section 5 (EX-05, PS-25 wiring): a confirmed HL (long) / LH (short) whose extreme is after the fill bar moves the trail.</summary>
		public static bool Ex05Pivot(int side, bool isHigh, EPs06PivotLabel label, DateTime extremeTime, DateTime fillBarTime)
		{
			return PivotMatches(side, isHigh, label) && extremeTime > fillBarTime;
		}

		/// <summary>Section 5: the raw pivot price as GxTrailLow (long) or GxTrailHigh (short); the other side stays -/+ infinity (GX adds the tick).</summary>
		public static void Ex05Level(int side, double pivot, out double trailLow, out double trailHigh)
		{
			trailLow = side > 0 ? pivot : double.NegativeInfinity;
			trailHigh = side < 0 ? pivot : double.PositiveInfinity;
		}

		/// <summary>Section 9 (I9): the deepest adjustment price's distance in ticks to the near value edge (long: extreme - VAH, short: VAL - extreme).</summary>
		public static double ExtremeVsValueTicks(int side, double extreme, double vah, double val, double tick)
		{
			if (double.IsNaN(extreme) || !(tick > 0)) return double.NaN;
			return Math.Round((side > 0 ? extreme - vah : val - extreme) / tick, 2);
		}

		public static TimeSpan Hhmm(int hhmm) { return new TimeSpan(hhmm / 100, hhmm % 100, 0); }
		public static bool ValidHhmm(int hhmm) { return hhmm >= 0 && hhmm <= 2359 && hhmm % 100 < 60; }

		/// <summary>Section 9 (I8): culture-invariant ET HH:mm.</summary>
		public static string Clock(TimeSpan t) { return t.ToString(@"hh\:mm", CultureInfo.InvariantCulture); }

		/// <summary>StartCalc validation of the strategy inputs (spec 18 section 8.1 ranges). Empty when every input is valid.</summary>
		public static List<string> InputProblems(double retraceLong, double retraceShort, double gapMinLong, double gapMinShort, double gapMaxLong, double gapMaxShort,
			double targetLong, double targetShort, int validLong, int validShort, int signalEnd, int newsExitMinutes, int noEntryMinutes)
		{
			var bad = new List<string>();
			if (double.IsNaN(retraceLong) || !(retraceLong > 0) || retraceLong > 1) bad.Add("RetracePctLong(" + Num(retraceLong) + ") must be in (0, 1]");
			if (double.IsNaN(retraceShort) || !(retraceShort > 0) || retraceShort > 1) bad.Add("RetracePctShort(" + Num(retraceShort) + ") must be in (0, 1]");
			if (double.IsNaN(gapMinLong) || gapMinLong < 0) bad.Add("GapMinAtrLong(" + Num(gapMinLong) + ") must be >= 0");
			if (double.IsNaN(gapMinShort) || gapMinShort < 0) bad.Add("GapMinAtrShort(" + Num(gapMinShort) + ") must be >= 0");
			if (double.IsNaN(gapMaxLong) || !(gapMaxLong > gapMinLong)) bad.Add("GapMaxAtrLong(" + Num(gapMaxLong) + ") must be > GapMinAtrLong(" + Num(gapMinLong) + ")");
			if (double.IsNaN(gapMaxShort) || !(gapMaxShort > gapMinShort)) bad.Add("GapMaxAtrShort(" + Num(gapMaxShort) + ") must be > GapMinAtrShort(" + Num(gapMinShort) + ")");
			if (double.IsNaN(targetLong) || !(targetLong > 0)) bad.Add("TargetGapLong(" + Num(targetLong) + ") must be > 0");
			if (double.IsNaN(targetShort) || !(targetShort > 0)) bad.Add("TargetGapShort(" + Num(targetShort) + ") must be > 0");
			if (validLong < MinValidBars || validLong > MaxValidBars) bad.Add("EntryValidBarsLong(" + validLong + ") must be 1 to 12");
			if (validShort < MinValidBars || validShort > MaxValidBars) bad.Add("EntryValidBarsShort(" + validShort + ") must be 1 to 12");
			if (!ValidHhmm(signalEnd) || signalEnd < MinSignalEnd || signalEnd > MaxSignalEnd) bad.Add("SignalEndHHMM(" + signalEnd + ") must be a valid HHMM in [0945, 1200]");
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

	/// <summary>The day's PS-06 state (spec 18 section 4 steps 1-9, section 5 pending lifecycle, section 9 DIAG): the open-bar filters, the adjustment
	/// touch and extremes, the defeat check, the locked HL / LH trigger, the pending stop's life and the one attempt.</summary>
	internal sealed class _Ps06Day
	{
		public DateTime Day { get; private set; }
		/// <summary>The open-bar filters ran (section 4 step 1).</summary>
		public bool Opened { get; private set; }
		/// <summary>The gap side after the filters (+1 long, -1 short, 0 no setup today).</summary>
		public int Side { get; private set; }
		public double Open { get; private set; }
		public double PriorClose { get; private set; }
		public double Gap { get; private set; }
		public double Vah { get; private set; }
		public double Val { get; private set; }
		public double Atr { get; private set; }
		public double Level { get; private set; }
		public bool Adjusted { get; private set; }
		public DateTime TouchTime { get; private set; }
		public TimeSpan TouchEt { get; private set; }
		public DateTime TouchBarEnd { get; private set; }
		/// <summary>The lowest Data1 low (short: highest high) from the touch on: the HL must be above it (adjLow / adjHigh).</summary>
		public double AdjExtreme { get; private set; }
		/// <summary>The deepest adjustment price from the open bar until the DIAG line (section 9).</summary>
		public double Extreme { get; private set; }
		public bool HasValueClose { get; private set; }
		public TimeSpan ValueCloseEt { get; private set; }
		public bool Locked { get; private set; }
		public double Pivot { get; private set; }
		public DateTime PivotTime { get; private set; }
		public double Trigger { get; private set; }
		public double Stop { get; private set; }
		public double Target { get; private set; }
		public bool Used { get; private set; }
		public bool Pending { get; private set; }
		/// <summary>The day is finished: no search, no wait, no pending stop (no-retrace, signal-deadline, value-reentry, a cancel, a skip at the arm or the fill).</summary>
		public bool Done { get; private set; }
		public int BarsSinceSend { get; private set; }
		public bool DiagLogged { get; private set; }

		public _Ps06Day() { Reset(); }

		public void Reset()
		{
			Day = DateTime.MinValue;
			Opened = Adjusted = HasValueClose = Locked = Used = Pending = Done = DiagLogged = false; Side = 0; BarsSinceSend = 0;
			Open = PriorClose = Gap = Vah = Val = Atr = Level = AdjExtreme = Extreme = Pivot = Trigger = Stop = Target = double.NaN;
			TouchTime = TouchBarEnd = PivotTime = DateTime.MinValue; TouchEt = ValueCloseEt = TimeSpan.Zero;
		}

		/// <summary>A new trading day starts a fresh state; true when the day changed.</summary>
		public bool Roll(DateTime day)
		{
			if (day == Day) return false;
			Reset(); Day = day;
			return true;
		}

		/// <summary>The open bar with a qualifying gap side.</summary>
		public void OpenSetup(int side, double open, double priorClose, double gap, double vah, double val, double atr, double level)
		{
			Opened = true; Side = side; Open = open; PriorClose = priorClose; Gap = gap; Vah = vah; Val = val; Atr = atr; Level = level;
		}

		/// <summary>The open bar without a setup (a gap-filter skip): nothing more today.</summary>
		public void OpenNone() { Opened = true; Side = 0; Done = true; }

		/// <summary>Searching for the touch or the HL (not locked, not done).</summary>
		public bool Searching { get { return Opened && Side != 0 && !Done && !Locked; } }
		/// <summary>The defeat check is live: a setup that is searching, waiting for 09:45 or pending, and not filled.</summary>
		public bool DefeatLive { get { return Opened && Side != 0 && !Done; } }

		/// <summary>One closed Data1 bar of the setup: tracks the extreme (until the DIAG line) and, while searching, the touch in (09:30, SignalEndHHMM]
		/// and the adjustment low from the touch on. True on the touch bar.</summary>
		public bool Track(double high, double low, DateTime barTime, TimeSpan closeEt, int signalEndHhmm)
		{
			if (!Opened || Side == 0) return false;
			if (!DiagLogged) Extreme = _Ps06Rules.Deeper(Side, Extreme, high, low);
			if (!Searching) return false;
			if (!Adjusted)
			{
				if (!_Ps06Rules.InTouchWindow(closeEt, signalEndHhmm) || !_Ps06Rules.Touched(Side, high, low, Level)) return false;
				Adjusted = true; TouchTime = barTime; TouchEt = closeEt; TouchBarEnd = _Ps06Rules.TouchBarEnd(barTime);
				AdjExtreme = Side > 0 ? low : high;
				return true;
			}
			AdjExtreme = _Ps06Rules.Deeper(Side, AdjExtreme, high, low);
			return false;
		}

		/// <summary>A 5-minute close inside value before the fill: the day ends (value-reentry); a pending stop is cancelled by the host.</summary>
		public void ValueReentry(TimeSpan close5Et) { HasValueClose = true; ValueCloseEt = close5Et; Pending = false; Done = true; }

		/// <summary>The search ends without a signal (no-retrace, signal-deadline).</summary>
		public void End() { Done = true; }

		/// <summary>Locks the first qualifying pivot's trigger, structural stop and target (the search ends; the arm may wait for 09:45).</summary>
		public void Lock(double pivot, DateTime pivotTime, double trigger, double stop, double target)
		{
			Locked = true; Pivot = pivot; PivotTime = pivotTime; Trigger = trigger; Stop = stop; Target = target;
		}

		/// <summary>Arms the stop entry: the attempt is used here; the entry life counts from this send (I2).</summary>
		public void Arm() { Used = true; Pending = true; BarsSinceSend = 0; }
		/// <summary>Uses the attempt without a resting stop (a gate, side-off, trigger-passed, no-target or a rejected plan at the arm).</summary>
		public void Spend() { Used = true; Pending = false; Done = true; }
		/// <summary>Cancels the pending stop (expiry, value-reentry, trigger-passed, a gate, size-0, the fill-bar stop-out). The attempt stays used.</summary>
		public void Cancel() { Pending = false; Used = true; Done = true; }
		/// <summary>The pending stop filled.</summary>
		public void Filled() { Pending = false; Used = true; Done = true; }
		/// <summary>A new closed 5-minute bar while the stop is pending (after the first send).</summary>
		public void FiveMinuteClose() { if (Pending) BarsSinceSend++; }
		public void MarkDiag() { DiagLogged = true; }
	}
}

#if !PS06_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _PS_06_DefeatedAdjustmentContinuation : _VolumeProfileFuturesBase
	{
		// Spec 18 section 8.1: typed nested enums.
		public enum ESide { Both, LongOnly, ShortOnly }      // default Both (locked mirror, section 14 item 6)
		public enum EPs06Exit { GapTarget, Trail }           // default GapTarget (locked section 14 item 7)

		private const string ID = "PS-06";
		private const string RulesVersion = "spec18-rev1.2";
		private const int SignalDs = 2;                      // Data2 = 5-minute: pivots and value-area closes
		private const int DailyDs = 3;                       // Data3 = 1-day: M-DAILY (and ThreeCap through AdvDataStream = 3)

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public ESide Side { get; set; }
		[Input] public EPs06Exit ExitMode { get; set; }
		[Input] public double RetracePctLong { get; set; }
		[Input] public double RetracePctShort { get; set; }
		[Input] public double GapMinAtrLong { get; set; }
		[Input] public double GapMinAtrShort { get; set; }
		[Input] public double GapMaxAtrLong { get; set; }
		[Input] public double GapMaxAtrShort { get; set; }
		[Input] public double TargetGapLong { get; set; }
		[Input] public double TargetGapShort { get; set; }
		[Input] public int EntryValidBarsLong { get; set; }
		[Input] public int EntryValidBarsShort { get; set; }
		[Input] public int SignalEndHHMM { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		public _PS_06_DefeatedAdjustmentContinuation(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Side = ESide.Both; ExitMode = EPs06Exit.GapTarget;
			RetracePctLong = 0.5; RetracePctShort = 0.5;
			GapMinAtrLong = 0.25; GapMinAtrShort = 0.25;
			GapMaxAtrLong = 1.5; GapMaxAtrShort = 1.5;
			TargetGapLong = 1.0; TargetGapShort = 1.0;
			EntryValidBarsLong = 2; EntryValidBarsShort = 2;
			SignalEndHHMM = 1030;
			NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "PS"; } }

		private IOrderPriced m_leStp, m_seStp;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_invalid, m_cfgLogged, m_floorResolved;
		private int m_floorTicks;
		private readonly _Ps06Day m_day = new _Ps06Day();
		private DateTime m_paSeen = DateTime.MinValue;

		// The last closed 5-minute Data2 bar (section 4 intra-bar step 1).
		private DateTime m_t5 = DateTime.MinValue;
		private double m_h5 = double.NaN, m_l5 = double.NaN, m_c5 = double.NaN;

		// Pending stop entry (spec 18 section 5).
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
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   // PriorRthProfile() reads the completed Own RTH profile
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			NeedsDaily = true; DailyConfig.dataStream = 3; DailyConfig.atrLength = 20; DailyConfig.atrRestartOnRoll = false;   // B2: M-DAILY from the Data3 daily series
			PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;   // M-PA: 5-minute pivots on Data2 (locked section 14 item 3)
			GxOrderPrefix = "PS06"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650)
			m_leStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "PS06LE", EOrderAction.Buy));
			m_seStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "PS06SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			NeedsDaily = true; DailyConfig.dataStream = 3; DailyConfig.atrRestartOnRoll = false;   /* owner 2026-11-16: carry the 20-day ATR over the roll (PR #46); R2: _CustomSignal reads NeedsDaily / DailyConfig.dataStream inside base.StartCalc, so they are re-applied first */ DailyConfig.atrLength = 20;
			PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   /* Analyst MC17 (A2-13): DevelopingSource is an [Input]; the chart's saved value replaces the Create() value, so re-apply it */ DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _Ps06Rules.InputProblems(RetracePctLong, RetracePctShort, GapMinAtrLong, GapMinAtrShort, GapMaxAtrLong, GapMaxAtrShort, TargetGapLong, TargetGapShort,
				EntryValidBarsLong, EntryValidBarsShort, SignalEndHHMM, NewsExitMinutes, NoEntryMinutesBeforeFlat);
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

		/// <summary>Spec 18 section 4 intra-bar order: (1) the new closed 5-minute Data2 bar flag; (2) GxMinutesToNews, GxInvalidate cleared when flat, exitBar;
		/// (3) the Data2 guard; (4) the setup, the pending stop and the entry, reusing the same new-bar flag.</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();
			bool new5 = readData2();                                  // (1) one new-bar flag for this Data1 bar
			DateTime et = ToEastern(Bars.Time[0]);
			TimeSpan closeEt = et.TimeOfDay;
			DateTime day = tradingDayKey(Bars.Time[0]);
			if (m_day.Roll(day)) newDay();
			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos);
			if (pos != 0) { track(); manage(); }
			else if (GxInvalidate) GxInvalidate = false;              // (2) no post-fill invalidation (locked item 5); cleared whenever flat (PS-07:632)
			GxMinutesToNews = minutesToNews();
			exitBar();
			if (pos != 0) { afterExitBar(); return; }
			if (m_inTrade) onFlat();
			// Spec 18 section 5: while flat, armed && !GxArmed = the resting stop filled and was stopped out on the same bar: the attempt is used, nothing re-arms.
			if (m_armed && !GxArmed) { m_armed = false; m_restQty = 0; m_day.Cancel(); return; }
			if (m_invalid) return;
			if (!IsExist(2)) { logMissingData("Data2"); return; }     // (3) after exitBar (spec 18 section 2)
			setupBar(day, et, closeEt, new5);                         // (4)
		}

		/// <summary>Section 4 intra-bar step (1): a new closed 5-minute Data2 bar (M-MTF closed-bar rule through HtfClosedBar), read once per Data1 bar.</summary>
		private bool readData2()
		{
			if (!IsExist(2)) return false;
			DateTime t; double o, h, l, c, v;
			try { HtfClosedBar(SignalDs, 0, out t, out o, out h, out l, out c, out v); } catch (Exception) { return false; }
			if (t == m_t5) return false;
			m_t5 = t; m_h5 = h; m_l5 = l; m_c5 = c;
			return true;
		}

		/// <summary>A new trading day: a stop still resting from the prior day is disarmed (a safety net: the entry life ends long before the close).</summary>
		private void newDay()
		{
			if (m_armed && GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
			m_armed = false; m_restQty = 0; m_pWidened = double.NaN; m_sigHigh = m_sigLow = double.NaN;
		}

		// ---- the setup (spec 18 section 4 steps 1-9, section 5a) ----

		/// <summary>Flat, Data2 present: the day open (B1), the adjustment touch, the 5-minute defeat check, the deadline, the HL / LH lock, the 09:45 opening
		/// block, the pending stop. The PRICEACTION commit is consumed once per Data2 bar.</summary>
		private void setupBar(DateTime day, DateTime et, TimeSpan closeEt, bool new5)
		{
			_Pivot pv = newPivot();
			if (!m_day.Opened)
			{
				if (!_Ps06Rules.OpenBar(IsRthValueBarEt(et), closeEt, Session != null ? Session.rthOpen : 0)) return;
				openDay(day);
			}
			if (m_day.Side == 0) return;
			if (m_day.Done) { if (m_day.Used) attemptUsed(day, pv); return; }
			if (m_day.Track(Bars.High[0], Bars.Low[0], Bars.Time[0], closeEt, SignalEndHHMM)) logAdjust();
			TimeSpan et5 = new5 ? ToEastern(m_t5).TimeOfDay : TimeSpan.Zero;
			if (new5 && tradingDayKey(m_t5) == day)
			{
				m_day.FiveMinuteClose();                                   // the entry life counts 5-minute closes after the first send (I2)
				if (_Ps06Rules.DefeatBar(et5) && _Ps06Rules.InsideValue(m_c5, m_day.Val, m_day.Vah)) { valueReentry(et5); return; }
			}
			if (m_day.Pending) { pendingBar(day, closeEt); return; }
			if (m_day.Locked) { if (!_Ps06Rules.OpeningBlock(closeEt)) armStop(day, closeEt); return; }
			if (!m_day.Adjusted)
			{
				if (_Ps06Rules.PastDeadline(closeEt, SignalEndHHMM)) endSearch("no-retrace", "no-retrace", "no Data1 " + (m_day.Side > 0 ? "low <= " : "high >= ") + "the retrace level(" + _Ps06Rules.Num(m_day.Level) + ") by SignalEndHHMM(" + SignalEndHHMM + ") ET");
				return;
			}
			if (pv != null && offerPivot(day, pv))
			{
				if (!_Ps06Rules.OpeningBlock(closeEt)) armStop(day, closeEt);   // an HL confirmed before 09:45 arms on the first Data1 bar at or after 09:45
				return;
			}
			if (new5 && tradingDayKey(m_t5) == day && _Ps06Rules.PastDeadline(et5, SignalEndHHMM))
				endSearch("signal-deadline", "no-hl", "no qualifying " + (m_day.Side > 0 ? "HL" : "LH") + " confirmed by SignalEndHHMM(" + SignalEndHHMM + ") ET (5-minute close " + _Ps06Rules.Clock(et5) + " ET)");
		}

		/// <summary>The PRICEACTION commit on Data2, consumed once (m_paSeen): the new layer-0 pivot (low or high), or null.</summary>
		private _Pivot newPivot()
		{
			_PriceActionEngine pa = null;
			try { pa = PriceActionEngine; } catch (Exception) { }
			if (pa == null || !pa.IsWarm || pa.LastBarTime == m_paSeen) return null;
			m_paSeen = pa.LastBarTime;
			if (m_day.Side > 0) return pa.NewPivotLow ? pa.LastLow(0) : null;
			if (m_day.Side < 0) return pa.NewPivotHigh ? pa.LastHigh(0) : null;
			return null;
		}

		private static EPs06PivotLabel labelOf(_Pivot pv) { return pv.label == EPivotLabel.HL ? EPs06PivotLabel.HL : pv.label == EPivotLabel.LH ? EPs06PivotLabel.LH : EPs06PivotLabel.Other; }

		/// <summary>Section 4 steps 1-2 / 5a, once per day on the open bar: the prior RTH value area, ATR20d, the RTH open and prior RTH close, the gap filter.</summary>
		private void openDay(DateTime day)
		{
			double o = Session.rthOpen, pc = Session.priorRthClose;
			VpExtra prior = null;
			try { prior = PriorRthProfile(); } catch (Exception) { prior = null; }
			// PriorRthProfile() does not stamp VpExtra.crossesRoll (only NakedPocs / Composite do), so the splice test also asks profileCrossesRoll directly.
			bool crosses = prior != null && (prior.crossesRoll || profileCrossesRoll(prior));
			double atr = double.NaN;
			try { atr = DailyContext != null ? DailyContext.Atr20d : double.NaN; } catch (Exception) { atr = double.NaN; }
			double vah = prior != null ? prior.vah : double.NaN, val = prior != null ? prior.val : double.NaN;
			int side; double gap;
			string key = _Ps06Rules.Context(prior != null, crosses, atr, o, pc, vah, val, GapMinAtrLong, GapMaxAtrLong, GapMinAtrShort, GapMaxAtrShort, out side, out gap);
			string d = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
			if (traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, ID + " OPEN day(" + d + ") rthOpen(" + _Ps06Rules.Num(o) + ") priorClose(" + _Ps06Rules.Num(pc) + ") gap(" + _Ps06Rules.Num(o - pc) + ") priorVal(" + _Ps06Rules.Num(val)
					+ ") priorVah(" + _Ps06Rules.Num(vah) + ") atr20d(" + _Ps06Rules.Num(atr) + ") crossesRoll(" + crosses + ") side(" + side + ")");
			if (key != null)
			{
				m_day.OpenNone();
				if (key == "warmup") logSkip(key, "day " + d + ": prior RTH profile(" + (prior != null) + ") atr20d(" + _Ps06Rules.Num(atr) + ") rthOpen(" + _Ps06Rules.Num(o) + ") priorClose(" + _Ps06Rules.Num(pc) + ") not ready");
				else if (key == "prior-crosses-roll") logSkip(key, "day " + d + ": the prior RTH profile spans a roll splice");
				else if (key == "no-gap") logSkip(key, "day " + d + ": rthOpen(" + _Ps06Rules.Num(o) + ") equals priorClose(" + _Ps06Rules.Num(pc) + ")");
				else if (key == "gap-against-value") logSkip(key, "day " + d + ": gap(" + _Ps06Rules.Num(o - pc) + ") sign disagrees with the open's side of value (rthOpen " + _Ps06Rules.Num(o) + ", prior value [" + _Ps06Rules.Num(val) + ", " + _Ps06Rules.Num(vah) + "])");
				else if (key == "open-inside-value") logSkip(key, "day " + d + ": rthOpen(" + _Ps06Rules.Num(o) + ") not beyond the prior value area [" + _Ps06Rules.Num(val) + ", " + _Ps06Rules.Num(vah) + "] by GapMinAtr(" + _Ps06Rules.Num(GapMinAtrLong) + "/" + _Ps06Rules.Num(GapMinAtrShort) + ") x atr20d(" + _Ps06Rules.Num(atr) + ")");
				else logSkip(key, "day " + d + ": |gap|(" + _Ps06Rules.Num(Math.Abs(o - pc)) + ") > GapMaxAtr(" + _Ps06Rules.Num(GapMaxAtrLong) + "/" + _Ps06Rules.Num(GapMaxAtrShort) + ") x atr20d(" + _Ps06Rules.Num(atr) + ")");
				return;
			}
			double level = _Ps06Rules.RetraceLevel(side, o, gap, side > 0 ? RetracePctLong : RetracePctShort);
			m_day.OpenSetup(side, o, pc, gap, vah, val, atr, level);
		}

		/// <summary>Section 4 step 5 / 5a: the first matching pivot confirmed after the touch that passes the time, price and deadline filters locks the trigger
		/// 1 tick beyond the confirming 5-minute bar and the stop 1 tick beyond the pivot. True when locked.</summary>
		private bool offerPivot(DateTime day, _Pivot pv)
		{
			int side = m_day.Side;
			if (!_Ps06Rules.PivotMatches(side, pv.isHigh, labelOf(pv)) || tradingDayKey(pv.confirmTime) != day) return false;
			TimeSpan confirmEt = ToEastern(pv.confirmTime).TimeOfDay;
			string why = _Ps06Rules.PivotQualifies(side, pv.extremeTime, m_day.TouchBarEnd, pv.price, m_day.AdjExtreme, confirmEt, SignalEndHHMM);
			if (why != null)
			{
				logSkip("hl-rejected", "side(" + side + ") " + (side > 0 ? "HL" : "LH") + "(" + _Ps06Rules.Num(pv.price) + ") confirmed " + _Ps06Rules.Clock(confirmEt) + " ET: " + why + " (touchBarEnd "
					+ _Ps06Rules.Clock(ToEastern(m_day.TouchBarEnd).TimeOfDay) + " ET, adjustment " + (side > 0 ? "low " : "high ") + _Ps06Rules.Num(m_day.AdjExtreme) + ")");
				return false;
			}
			double h, l;
			if (!confirmingBar(pv.confirmTime, out h, out l)) return false;
			m_sigHigh = h; m_sigLow = l;
			double tick = orderTick();
			bool lng = side > 0;   // GX spec rev 1.3 §4.14.4 steps 1, 2 and 5: the stop entry the harder way, the structural stop and the target away from it
			double trigger = roundPx(EPriceRole.StopEntry, lng, _Ps06Rules.Trigger(side, h, l, tick)), structural = roundPx(EPriceRole.Stop, lng, _Ps06Rules.PivotStop(side, pv.price, tick));
			double target = roundPx(EPriceRole.Target, lng, _Ps06Rules.Target(side, m_day.Open, m_day.Gap, side > 0 ? TargetGapLong : TargetGapShort));
			m_day.Lock(pv.price, pv.extremeTime, trigger, structural, target);
			if (traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, ID + " SIGNAL side(" + side + ") pivotTime(" + _Ps06Rules.Clock(ToEastern(pv.extremeTime).TimeOfDay) + ") confirm(" + _Ps06Rules.Clock(confirmEt) + ") pivot(" + _Ps06Rules.Num(pv.price)
					+ ") trigger(" + _Ps06Rules.Num(trigger) + ") stop(" + _Ps06Rules.Num(structural) + ") target(" + (ExitMode == EPs06Exit.GapTarget ? _Ps06Rules.Num(target) : "trail") + ") adjExtreme(" + _Ps06Rules.Num(m_day.AdjExtreme) + ")");
			return true;
		}

		/// <summary>The confirming 5-minute bar (the bar PRICEACTION committed): the closed bar read this Data1 bar, else Data2 bar 0 or 1 with that time.</summary>
		private bool confirmingBar(DateTime t, out double high, out double low)
		{
			high = low = double.NaN;
			if (m_t5 == t) { high = m_h5; low = m_l5; return true; }
			IInstrument d2 = BarsOfData(SignalDs);
			for (int k = 0; k <= 1 && k <= d2.CurrentBar; k++)
				if (d2.Time[k] == t) { high = d2.High[k]; low = d2.Low[k]; return true; }
			return false;
		}

		/// <summary>After the day's attempt: a later matching pivot confirmed by SignalEndHHMM logs attempt-used.</summary>
		private void attemptUsed(DateTime day, _Pivot pv)
		{
			if (pv == null || !_Ps06Rules.PivotMatches(m_day.Side, pv.isHigh, labelOf(pv)) || tradingDayKey(pv.confirmTime) != day) return;
			TimeSpan confirmEt = ToEastern(pv.confirmTime).TimeOfDay;
			if (_Ps06Rules.PastDeadline(confirmEt, SignalEndHHMM) || !(pv.extremeTime > m_day.TouchBarEnd)) return;
			logSkip("attempt-used", "side(" + m_day.Side + ") " + (m_day.Side > 0 ? "HL" : "LH") + "(" + _Ps06Rules.Num(pv.price) + ") confirmed " + _Ps06Rules.Clock(confirmEt) + " ET after the day's one attempt");
		}

		/// <summary>Section 4 step 4: a 5-minute close inside [VAL, VAH] before the fill ends the day; a pending stop is cancelled (exitDisarm when GxArmed).</summary>
		private void valueReentry(TimeSpan et5)
		{
			bool pending = m_day.Pending;
			m_day.ValueReentry(et5);
			if (pending) { m_armed = false; m_restQty = 0; if (GxArmed) exitDisarm(); }
			diag("value-reentry");
			logSkip("value-reentry", "side(" + m_day.Side + ") 5-minute close(" + _Ps06Rules.Num(m_c5) + ") at " + _Ps06Rules.Clock(et5) + " ET inside the prior value area [" + _Ps06Rules.Num(m_day.Val) + ", " + _Ps06Rules.Num(m_day.Vah) + "]"
				+ (pending ? ": pending stop cancelled" : m_day.Locked ? ": the locked trigger is not armed" : ": the day ends"));
		}

		private void endSearch(string skip, string outcome, string detail)
		{
			m_day.End();
			diag(outcome);
			logSkip(skip, "side(" + m_day.Side + ") " + detail);
		}

		/// <summary>Arms the stop entry on the first Data1 bar at or after 09:45 ET: side, gates, trigger-passed, no-target, the cost floor, the sizer; the attempt
		/// is used; exitPlan in the same CalcBar as the first Send.</summary>
		private void armStop(DateTime day, TimeSpan closeEt)
		{
			int side = m_day.Side;
			double trigger = m_day.Trigger, structural = m_day.Stop, target = m_day.Target;
			diag("signal");
			var ctx = new Dictionary<string, string> { { "pivot", _Ps06Rules.Num(m_day.Pivot) }, { "gap", _Ps06Rules.Num(m_day.Gap) }, { "open", _Ps06Rules.Num(m_day.Open) }, { "retraceLevel", _Ps06Rules.Num(m_day.Level) },
				{ "adjExtreme", _Ps06Rules.Num(m_day.AdjExtreme) }, { "target", ExitMode == EPs06Exit.GapTarget ? _Ps06Rules.Num(target) : "trail" }, { "exitMode", ExitMode.ToString() }, { "bar", _Ps06Rules.Clock(closeEt) } };
			if (sideOff(side)) { m_day.Spend(); logSkip("side-off", "side(" + side + ") blocked by Side(" + Side + "): the locked trigger is not armed, attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			string g = gateKey(day);
			if (g != null) { m_day.Spend(); logSkip(g, "side(" + side + ") " + gateDetail(g, day) + ": the locked trigger is not armed, attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			if (_Ps06Rules.TriggerPassed(side, Bars.Close[0], trigger)) { m_day.Spend(); logSkip("trigger-passed", "side(" + side + ") close(" + _Ps06Rules.Num(Bars.Close[0]) + ") already " + (side > 0 ? "at or above" : "at or below") + " the trigger(" + _Ps06Rules.Num(trigger) + ") at the first send: no stop, attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			if (ExitMode == EPs06Exit.GapTarget && !_Ps06Rules.TargetOk(side, target, trigger, orderTick())) { m_day.Spend(); logSkip("no-target", "side(" + side + ") target(" + _Ps06Rules.Num(target) + ") not at least 1 tick " + (side > 0 ? "above" : "below") + " the planned entry(" + _Ps06Rules.Num(trigger) + "): attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			if (!_Ps06Rules.StopOk(side, trigger, structural, orderTick())) { m_day.Spend(); logSkip("plan-rejected", "side(" + side + ") trigger(" + _Ps06Rules.Num(trigger) + ") stop(" + _Ps06Rules.Num(structural) + ") on the wrong side" + (double.IsNaN(structural) || double.IsInfinity(structural) ? " risk$/ct(n/a: no stop)" : !(side * (trigger - structural) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _Ps06Rules.Num(Math.Abs(trigger - structural) * bpv()) + ")") + ": attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, side > 0, _Ps06Rules.Widen(side, trigger, structural, m_floorTicks * orderTick()));   // GX spec rev 1.3 §4.14.4 step 3: re-rounded, only further from the entry
			int q = proposeSize(side, trigger, structural, widened);
			m_day.Arm();   // the attempt is used here; the entry life counts from this first send (I2)
			if (q < 1) { m_day.Cancel(); sizeZero(side, trigger, widened); signal(side, trigger, widened, ctx, false); return; }
			m_pWidened = widened; m_restQty = 0;
			if (!sendStop(q)) return;
			armed(side > 0 ? "PS06LE" : "PS06SE", side, trigger, structural, m_pWidened, q, ctx);
		}

		/// <summary>A closed Data1 bar while the stop is pending (fill check and defeat check already done): expiry after EntryValidBars 5-minute closes,
		/// trigger-passed on the resend (I3), the side and gates, then proposeSize and the resend (exitPlan again whenever q != m_restQty || !GxArmed).</summary>
		private void pendingBar(DateTime day, TimeSpan closeEt)
		{
			int side = m_day.Side, valid = side > 0 ? EntryValidBarsLong : EntryValidBarsShort;
			if (_Ps06Rules.Expired(m_day.BarsSinceSend, valid)) { cancelPending("expired", "side(" + side + ") stop(" + _Ps06Rules.Num(m_day.Trigger) + ") not filled within EntryValidBars(" + valid + ") 5-minute closes of the first send (bar " + _Ps06Rules.Clock(closeEt) + " ET): pending stop cancelled"); return; }
			if (_Ps06Rules.TriggerPassed(side, Bars.Close[0], m_day.Trigger)) { cancelPending("trigger-passed", "side(" + side + ") close(" + _Ps06Rules.Num(Bars.Close[0]) + ") " + (side > 0 ? "at or above" : "at or below") + " the unfilled trigger(" + _Ps06Rules.Num(m_day.Trigger) + "): not re-sent, pending stop cancelled"); return; }
			if (sideOff(side)) { cancelPending("side-off", "side(" + side + ") blocked by Side(" + Side + "): pending stop cancelled"); return; }
			string g = gateKey(day);
			if (g != null) { cancelPending(g, "side(" + side + ") " + gateDetail(g, day) + ": pending stop cancelled, attempt used"); return; }
			int q = proposeSize(side, m_day.Trigger, m_day.Stop, m_pWidened);
			if (q < 1) { cancelPending("size-0", "side(" + side + ") pending stop(" + _Ps06Rules.Num(m_day.Trigger) + ") risk$/ct(" + _Ps06Rules.Num(Math.Abs(m_day.Trigger - m_pWidened) * bpv()) + ") sizer q 0 (see the SIZE line for the binding cap): stop cancelled, attempt used"); return; }
			sendStop(q);
		}

		/// <summary>exitPlan when the quantity changed or GX is not armed, then the stop Send through the entry cut-off.</summary>
		private bool sendStop(int q)
		{
			int side = m_day.Side;
			string name = side > 0 ? "PS06LE" : "PS06SE";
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

		/// <summary>Cancels the resting stop (not re-sent from this bar), disarms GX and logs the reason. The attempt stays used.</summary>
		private void cancelPending(string key, string detail)
		{
			m_day.Cancel();
			m_armed = false; m_restQty = 0;
			if (GxArmed) exitDisarm();
			logSkip(key, detail);
		}

		private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }   // spec 18 section 4 step 8 / section 7 (PS-24:763)

		/// <summary>The entry gates of spec 18 section 4 step 8 (roll window, EventBlackout, news window, cut-off): null when open, else the skip key.</summary>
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
			if (key == "event-blackout") return "tier-1 blackout -2/+10 at " + _Ps06Rules.Clock(et) + " ET";
			if (key == "news") return "minutesTo(" + _Ps06Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + ")";
			return "bar " + _Ps06Rules.Clock(et) + " ET at or after the entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + ")";
		}

		private bool sideOff(int side) { return _Ps06Rules.SideOff(side, Side != ESide.ShortOnly, Side != ESide.LongOnly); }

		// ---- GX (spec 18 section 5) ----

		private void configureGx(double plannedEntry, double target)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			if (ExitMode == EPs06Exit.Trail)
			{
				GxConfig.TargetMode = ETargetMode.None; GxConfig.T1Value = 0; GxConfig.FinalTargetValue = 0;
				GxConfig.TrailMode = ETrailMode.BarExtreme; GxConfig.TrailStart = ETrailStart.Immediately;   // EX-05 under confirmed 5-minute HLs (spec 11 section 5)
			}
			else
			{
				GxConfig.TargetMode = ETargetMode.SingleTarget; GxConfig.T1Value = 0;
				GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);   // open + TargetGap x gap from the planned entry
				GxConfig.TrailMode = ETrailMode.None;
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

		/// <summary>While in position, before exitBar: the trail levels stay -/+ infinity until a pivot (NaN would trail the bar low, PS-25:953); the EX-05 trail in the Trail cell.</summary>
		private void manage()
		{
			if (double.IsNaN(GxTrailLow)) { GxTrailLow = double.NegativeInfinity; GxTrailHigh = double.PositiveInfinity; }
			if (ExitMode == EPs06Exit.Trail) ex05();
		}

		/// <summary>EX-05 (PS-25 wiring): a newly confirmed 5-minute HL (long) / LH (short) whose extreme is after the fill bar sets GxTrailLow / GxTrailHigh to
		/// the raw pivot price; GX BarExtreme moves the stop one tick past it (no extra tick here).</summary>
		private void ex05()
		{
			_PriceActionEngine pa = null;
			try { pa = PriceActionEngine; } catch (Exception) { }
			if (pa == null || !pa.IsWarm) return;
			_Pivot pv = m_side > 0 ? (pa.NewPivotLow ? pa.LastLow(0) : null) : (pa.NewPivotHigh ? pa.LastHigh(0) : null);
			if (pv == null || !_Ps06Rules.Ex05Pivot(m_side, pv.isHigh, labelOf(pv), pv.extremeTime, m_fillTime)) return;
			double lo, hi; _Ps06Rules.Ex05Level(m_side, pv.price, out lo, out hi);
			GxTrailLow = lo; GxTrailHigh = hi;
			if (pv.price != m_trailLevel && journalOn()) trace(ETraceLevel.Journal, ID + " TRAIL side(" + m_side + ") ex05-" + (m_side > 0 ? "HL" : "LH") + "(" + _Ps06Rules.Num(pv.price) + ")");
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
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Ps06Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") plannedR$(" + _Ps06Rules.Num(rDollars) + ") pnl$(" + _Ps06Rules.Num(pnl) + ")");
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

		private void logAdjust()
		{
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " ADJUST side(" + m_day.Side + ") time(" + _Ps06Rules.Clock(m_day.TouchEt) + ") level(" + _Ps06Rules.Num(m_day.Level) + ") " + (m_day.Side > 0 ? "low(" + _Ps06Rules.Num(Bars.Low[0]) : "high(" + _Ps06Rules.Num(Bars.High[0]))
				+ ") touchBarEnd(" + _Ps06Rules.Clock(ToEastern(m_day.TouchBarEnd).TimeOfDay) + ")");
		}

		/// <summary>Section 9 (I9): exactly one PS-06 DIAG line per gap day that passes the gap filter, when the setup ends (outcome no-retrace, value-reentry, no-hl, signal).</summary>
		private void diag(string outcome)
		{
			if (m_day.DiagLogged) return;
			m_day.MarkDiag();
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " DIAG day(" + m_day.Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ") side(" + m_day.Side + ") outcome(" + outcome + ") gap(" + _Ps06Rules.Num(m_day.Gap) + ") retraceLevel(" + _Ps06Rules.Num(m_day.Level)
				+ ") extreme(" + _Ps06Rules.Num(m_day.Extreme) + ") extremeVsValueTicks(" + _Ps06Rules.Num(_Ps06Rules.ExtremeVsValueTicks(m_day.Side, m_day.Extreme, m_day.Vah, m_day.Val, orderTick()))
				+ ") touchTime(" + (m_day.Adjusted ? _Ps06Rules.Clock(m_day.TouchEt) : "none") + ") vaCloseTime(" + (m_day.HasValueClose ? _Ps06Rules.Clock(m_day.ValueCloseEt) : "none") + ")");
		}

		private void armed(string name, int side, double entry, double structural, double widened, int q, Dictionary<string, string> ctx)
		{
			signal(side, entry, widened, ctx, true);
			if (!journalOn()) return;
			journalArm(name, entry, widened, ExitMode == EPs06Exit.GapTarget ? m_day.Target : double.NaN, ctx);
			trace(ETraceLevel.Journal, ID + " ARM " + name + " side(" + side + ") entry(" + _Ps06Rules.Num(entry) + ") stop(" + _Ps06Rules.Num(structural) + ") widenedStop(" + _Ps06Rules.Num(widened) + ") target("
				+ (ExitMode == EPs06Exit.GapTarget ? _Ps06Rules.Num(m_day.Target) : "trail") + ") qty(" + q + ") R$(" + _Ps06Rules.Num(q * Math.Abs(entry - widened) * bpv()) + ") floorTicks(" + m_floorTicks
				+ ") validBars(" + (side > 0 ? EntryValidBarsLong : EntryValidBarsShort) + " x 5m)");
		}

		private void sizeZero(int side, double entry, double widened)
		{
			logSkip("size-0", "side(" + side + ") stop entry(" + _Ps06Rules.Num(entry) + ") widenedStop(" + _Ps06Rules.Num(widened) + ") risk$/ct(" + _Ps06Rules.Num(Math.Abs(entry - widened) * bpv()) + ") (see the SIZE line for the binding cap): attempt used");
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
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") exitMode(" + ExitMode + ") retracePct(" + _Ps06Rules.Num(RetracePctLong) + "/" + _Ps06Rules.Num(RetracePctShort)
				+ ") gapAtr(" + _Ps06Rules.Num(GapMinAtrLong) + "-" + _Ps06Rules.Num(GapMaxAtrLong) + "/" + _Ps06Rules.Num(GapMinAtrShort) + "-" + _Ps06Rules.Num(GapMaxAtrShort) + ") targetGap(" + _Ps06Rules.Num(TargetGapLong) + "/" + _Ps06Rules.Num(TargetGapShort)
				+ ") validBars(" + EntryValidBarsLong + "/" + EntryValidBarsShort + ") signalEnd(" + SignalEndHHMM + ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ") signal(Data2 5-minute, daily Data" + DailyDs
				+ ") session(flat-by 15:55 ET, cut-off " + NoEntryMinutesBeforeFlat + " min) newsExitMin(" + (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off") + ") sizing(" + SizingMode + " risk " + _Ps06Rules.Num(RiskPct)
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
