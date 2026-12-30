// ## 1. Identity
// Catalogue ID: A2-13
// ID mapping: A2-13 -> _A2_13_GapAvwapOpen.Strategy.CS (class _A2_13_GapAvwapOpen).
// Name: A2-13 gap-day AVWAP-from-open: hold -> go-with, fail -> fade-to-value
// Header version: 2
// Rules version: specs/strategies/23-a2-13-gap-avwap-from-open.md Rev 1.2 (locked 2026-12-27). Full-spec rebuild in place of the 2026-11-15 sandbox port.
// Study class: _A2_13_GapAvwapOpen
// File: sandbox/_A2_13_GapAvwapOpen.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/23-a2-13-gap-avwap-from-open.md Rev 1.2 (catalogue A2-13, PS-05, PS-06, sections 2.1-2.3; Shannon gap chapter via A2; complements Keller IX-2 / IX-3).
// Taken from the source: the gap filter (|RTH open - prior RTH close| >= 0.50 x ATR20d, the open strictly outside the prior value area on the gap side, the gap sign agreeing),
// AVWAP_open from the first Data1 bar with ET close after 09:30, branch Hold (no 5-minute close through AVWAP_open, a pullback within 0.10 x ATR5 from 10:15, a 1-minute close
// in the gap direction, stop 0.30 x ATR5 beyond AVWAP_open, 1 R or the AVWAP trail), branch Fail (two consecutive 5-minute closes through AVWAP_open by 10:30, a 1-minute close
// beyond the second bar's extreme, stop beyond the extreme since the first close + 1 tick, target the prior VAH then the prior RTH close), flat by 15:55 ET, one attempt per day.
// Research assumption: none beyond the locked spec. The port (5-minute closes built from Data1, 1-minute ATR(14), host exit orders, ETradeSide Side) is replaced; file and class name kept (section 14 item 9).
//
// ## 3. Hypothesis
// Mechanism: the AVWAP from the RTH open is the gap-day cohort's cost. If it holds the gap is accepted (go with it); if price is accepted beyond it the gap traders become
// supply (fade back to value). The same mechanism as RRO / IX-2 with an AVWAP location instead of the prior value area (catalogue A2-13, a hypothesis).
// Link: specs/strategies/23-a2-13-gap-avwap-from-open.md section 1. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: Hold (gap up): no closed 5-minute Data2 close below AVWAP_open (strict) before the fill; from the HoldCheckHHMM (10:15) close, the first Data1 bar with Low <= AVWAP_open +
// PullbackAtrLong x ATR5 arms the pullback, then the same or a later Data1 bar with Close > the prior Data1 High is the signal (market long A213LE). Fail (gap up): two consecutive
// closed 5-minute closes below AVWAP_open, the second closing at or before FailDeadlineHHMM (10:30); then the first later Data1 close below the second 5-minute bar's low, at or after
// 09:45 ET and before the entry cut-off, is the signal (market short A213SE). The gap-down mirror is section 5a.
// Management: none by the host except the AvwapTrail variant (after +1 R from the fill, a Data1 close through AVWAP_open sets GxInvalidate). GX holds the stop, the target and the flat-by exit.
// Exit: GX stop A213LS / A213SS, target A213LT / A213ST (Hold OneR: 1 R; Fail: the prior VAH / VAL or the prior RTH close in points), market exits A213LX / A213SX (INVALIDATE, FLATBY, NEWS).
// The host sends no exit order of its own; exitPlan is called in the same CalcBar as the entry Send, with the signal close as the planned entry.
//
// ## 5. Timing
// Signal evaluated: closed bars only. CalcBar returns unless Bars.Status is EBarState.Close. The 5-minute logic runs once per new closed Data2 bar (HtfClosedBar(2, ...)); the pullback,
// the 1-minute triggers and the AVWAP accumulator run on Data1.
// Intra-bar order (spec 23 section 4, B2): (1) AVWAP_open update; (2) GxMinutesToNews = minutesToNews(), GxInvalidate cleared when flat, exitBar(); (3) the Data2 guard
// (logMissingData); (4) the new closed 5-minute bar flag; (5) the AvwapTrail check (sets GxInvalidate for the next exitBar); (6) the day open, the gap filter, the branch logic and the entry.
// Order sent: market next bar A213LE / A213SE on the signal Data1 bar.
// Can fill: the next Data1 bar. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: one attempt per trading day per run, both branches and both gap directions together. The day's signal uses the attempt whether it is traded or blocked by Side
// (side-off), a gate (roll-window, event-blackout, news), stop-beyond-entry, no-target or the sizer (size-0). A Fail trigger close before 09:45 ET is ignored and does not use it.
// Same session after a stop: no.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; @NQ as the correlated replication. Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Data1: @ES 1-minute, dxFeed continuous unadjusted, 24h Globex template. Tests use data through 2024-12-31 only.
// Data2: @ES 5-minute, same symbol and template (the 5-minute closes and ATR5).
// Further series: Data3 = @ES 1-day (M-DAILY DailyConfig.dataStream = 3 for ATR20d, and the ThreeCap ADV series: set AdvDataStream = 3 on the research chart).
// Warmup: ATR5 needs 16 closed 5-minute bars; ATR20d needs 20 daily bars; the gap needs a completed prior RTH Own profile and a prior RTH close.
//
// ## 9. Entry and filters
// All of these must be true: the day-open facts (prior RTH profile, ATR20d, RTH open, prior RTH close), the prior profile not across a roll splice, the gap filter, the branch
// setup, the day's attempt unused, the Side input allows the trade direction, not a roll-window day (IsRollWindow(day) || rollOn(1), rollOn(1) latched on every closed Data1 bar),
// no EventBlackout, not inside the NewsExitMinutes window, the entry cut-off open, a valid stop (and a target for Fail), and a sizer q of at least 1.
// Skip when: warmup, prior-crosses-roll, no-gap, open-inside-value, gap-against-value, hold-lost, fail-deadline (no confirmation by FailDeadlineHHMM / no trigger by cut-off),
// stop-beyond-entry, no-target, roll-window, news, event-blackout, side-off, size-0, attempt-used, entry-cutoff, plan-rejected, unfilled (rate-limited Info lines through logSkip).
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it (catalogue 2.1, early closes included).
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, entry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview §7.8.1), or FixedContracts in the mechanics mode. Every entry order sends q; GX plans q lots.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a rate-limited size-0 line, never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: A213LE / A213SE (market next bar), Contracts.UserSpecified with q in Send, through entryOpen().
// Exit orders: GX only (prefix A213, createGxOrders): A213LS / A213SS stop, A213LT / A213ST target, A213LX / A213SX market exits, A213LF / A213SF and A213LT1 / A213ST1 (unused).
// Fill assumption: next bar for a market order. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: exitBar on every closed Data1 bar (GxMinutesToNews = minutesToNews() first). HoldExit AvwapTrail: once the trade has traded at or beyond +1 R from the fill
// (1 R = |StrategyInfo.AvgEntryPrice - the frozen GX stop|), a Data1 close through AVWAP_open sets GxInvalidate = true for the next exitBar. No break-even, no trail stop, no partial, no adds.
//
// ## 13. Exits
// Hard stop: Hold AVWAP_open -/+ StopAtr x ATR5 at the signal (frozen); Fail the extreme since the first of the two 5-minute closes +/- 1 tick; both widened to the cost floor; GX EntryProvided.
// Target: Hold OneR: GX SingleTarget, FinalTargetUnit RMultiple, FinalTargetValue 1.0. Hold AvwapTrail: GX TargetMode None. Fail: GX SingleTarget, FinalTargetUnit Points,
// FinalTargetValue = |target - planned entry|, target = the prior VAH (gap down: VAL) when at least 1 tick ahead of the entry, else the prior RTH close, else no-target.
// Time exit: flat by 15:55 ET (GxConfig.SessionExit = FlatBy, FlatByHHMM = -1, early close RTH close - 5 min). No overnight hold.
// Invalidation: the AvwapTrail close through AVWAP_open (GX reason INVALIDATE). A market entry that did not fill drops the GX arm on the next bar (exitDisarm).
//
// ## 14. Regimes
// Suitable: RTH gap days with the open outside the prior value area.
// Unsuitable: roll-window days, a prior profile across a roll splice, tier-1 news windows, opens inside value.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "AV").
// Engines enabled: F-PROF (DevelopingSource Own, OwnProfileWindow Rth, PriorRthProfile vah / val), F-SESS (Session.rthOpen, Session.priorRthClose, tradingDayKey), M-DAILY
// (NeedsDaily, DailyConfig.dataStream 3, atrLength 20, atrRestartOnRoll false: DailyContext.Atr20d), M-MTF (HtfStreams = Data2), M-EVENT (T1 -2/+10), embedded GX.
// AVWAP_open is a local accumulator (no EAvwapAnchor is the RTH open). _TodNormaliser, _DvpEngine and PriceAction are not used.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, contract years 2000-2035, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10 (no flatten). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; 5-minute bars are read through HtfClosedBar only; the value area is the last COMPLETED RTH profile.
// Repaint: Not applicable (closed bars only).
// Survivorship: Not applicable
// Rolls: no entry on a roll-window day; a prior profile across a roll splice gives no setup (prior.crossesRoll || profileCrossesRoll(prior): PriorRthProfile() does not stamp crossesRoll).
// Data quality: Not yet verified on a chart.
// Other: the 09:30 bar is never the open bar and never enters AVWAP_open (Session.rthOpen is still 0 there). ATR5 includes pre-open Globex 5-minute bars (intended, I4).
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core is fixed; the registered sweep is Branch {Hold, Fail} (2 cells); HoldExit AvwapTrail is a labelled variant.
//
// Input: Branch
// Purpose: which branch trades (catalogue A2-13; locked, section 14 item 7).
// Default: Hold
// Units: enum EBranch { Hold, Fail }
// Range: Hold, Fail
// Effect: Hold trades with the gap while AVWAP_open holds; Fail trades against the gap after two 5-minute closes through AVWAP_open.
// Interactions: HoldExit, PullbackAtr and StopAtr apply to Hold only; FailDeadlineHHMM to Fail only; HoldCheckHHMM to Hold only.
// Fixed or research-tuned: research-tuned (sweep axis Hold / Fail, 2 cells)
//
// Input: Side
// Purpose: trade-direction filter (spec 23 section 4 step 8).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly skips a short signal and ShortOnly a long one with a rate-limited side-off Info line; the blocked signal still uses the day's attempt (section 4 step 6).
// Interactions: filters the trade direction (Hold long / Fail short on a gap up), not the gap direction that keys the Long / Short pairs.
// Fixed or research-tuned: fixed
//
// Input: HoldExit
// Purpose: the Hold exit (locked, section 14 item 4).
// Default: OneR
// Units: enum EA213HoldExit { OneR, AvwapTrail }
// Range: OneR, AvwapTrail
// Effect: OneR: GX closes the whole position at 1 R. AvwapTrail: no target; after the trade has traded at or beyond +1 R from the fill, a Data1 close through AVWAP_open exits at market (GX INVALIDATE).
// Interactions: Branch Hold only (Fail always targets the prior value edge or the prior close); the stop and the flat-by exit apply in both modes.
// Fixed or research-tuned: variant (OneR primary, AvwapTrail labelled)
//
// Input: GapMinAtrLong / GapMinAtrShort
// Purpose: the minimum gap (catalogue A2-13; locked, section 14 item 1), keyed by gap direction (gap up: Long, gap down: Short) in both branches.
// Default: 0.50
// Units: multiple of ATR20d
// Range: 0 or more; an invalid value logs an Error and the run takes no trades.
// Effect: a day trades only when |RTH open - prior RTH close| >= GapMinAtr x ATR20d (no-gap otherwise).
// Interactions: the open must also be strictly outside the prior value area on the gap side (open-inside-value) with the gap sign agreeing (gap-against-value).
// Fixed or research-tuned: fixed
//
// Input: PullbackAtrLong / PullbackAtrShort
// Purpose: the Hold pullback proximity to AVWAP_open (locked, section 14 item 3), keyed by gap direction.
// Default: 0.10
// Units: multiple of ATR5
// Range: 0 or more; an invalid value logs an Error and the run takes no trades.
// Effect: from the HoldCheckHHMM close the first Data1 bar with Low <= AVWAP_open + PullbackAtrLong x ATR5 (gap down: High >= AVWAP_open - PullbackAtrShort x ATR5) arms the trigger.
// Interactions: Branch Hold only; StopAtr (a deep pullback can put the stop beyond the signal close: stop-beyond-entry).
// Fixed or research-tuned: fixed
//
// Input: StopAtrLong / StopAtrShort
// Purpose: the Hold stop beyond AVWAP_open (catalogue A2-13), keyed by gap direction.
// Default: 0.30
// Units: multiple of ATR5
// Range: greater than 0; an invalid value logs an Error and the run takes no trades.
// Effect: Hold stop = AVWAP_open - StopAtrLong x ATR5 (gap down: + StopAtrShort x ATR5) at the signal, frozen, widened to the cost floor when closer.
// Interactions: R, the OneR target and the AvwapTrail 1 R; the sizer's qR. Fail uses the extreme stop instead.
// Fixed or research-tuned: fixed
//
// Input: HoldCheckHHMM
// Purpose: the end of the Hold test (catalogue A2-13 "by 10:15").
// Default: 1015 (10:15 ET)
// Units: ET clock HHMM
// Range: a valid HHMM with 0930 < value < 1555 (after 09:30, before the 15:55 flat-by); StartCalc throws ArgumentException otherwise (N4).
// Effect: the pullback and the trigger are looked for only on Data1 bars closing at or after it; a 5-minute close through AVWAP_open kills Hold at any time before the fill.
// Interactions: Branch Hold only; NoEntryMinutesBeforeFlat ends the search.
// Fixed or research-tuned: fixed
//
// Input: FailDeadlineHHMM
// Purpose: the Fail confirmation deadline (catalogue A2-13 "before 10:30").
// Default: 1030 (10:30 ET)
// Units: ET clock HHMM
// Range: a valid HHMM with 0930 < value < 1555 (after 09:30, before the 15:55 flat-by); StartCalc throws ArgumentException otherwise (N4).
// Effect: the second of the two 5-minute closes through AVWAP_open must close at or before it (inclusive); a later 5-minute close without confirmation ends the day (fail-deadline).
// Interactions: Branch Fail only; the trigger itself may come until the entry cut-off (fail-deadline no trigger by cut-off).
// Fixed or research-tuned: fixed
//
// Input: NewsExitMinutes
// Purpose: pre-release exit and entry block before a tier-1 event (Prog 7.6).
// Default: 0 (off)
// Units: minutes
// Range: 0 to 120; an invalid value logs an Error and the run takes no trades.
// Effect: GX closes an open position this many minutes before a tier-1 release; no new entry while 0 < MinutesTo(T1) < NewsExitMinutes + the Data1 bar minutes (news skip).
// Interactions: the EventBlackout -2/+10 block applies regardless.
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: no new entry in the last N minutes before the date-aware flat-by cutoff (catalogue 2.1: no new entries after 15:30; flat by 15:55).
// Default: 25 minutes (owner 2026-11-22 22:50 CT).
// Units: minutes
// Range: 0 or more. 0 disables the window (the flat-by cutoff itself still blocks). A negative value acts as 0.
// Effect: an entry order is not sent when its fill bar (the next bar) would end at or after the cutoff minus N minutes; Hold ends with entry-cutoff, a confirmed Fail with fail-deadline (no trigger by cut-off).
// Interactions: the flat-by cutoff (GX FlatBy, early-close aware).
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview §7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset (research chart: 3).
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1; AdvDataStream 0 or a Data index.
// Effect: sets the entry size through proposeSize(side, entry, structuralStop, widenedStop). ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT, family AV).
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-11-15 (kept for the 2026-12-28 rebuild). The port's native run (7 trades, 2023-2024) is not used to tune this file.
// catalogue-default: judge each branch by its catalogue kill (catalogue section 2.3, the A2 generic kill), against the P1 / P2 placebos, with the overlap with RRO / IX-2 reported. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/A213Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified.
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
// Uncertainty: no run of the rebuild yet; the holdout is still sealed.
// No automatic retune. No autonomous live trading. A later parameter change is a new set, written offline.
//
// ## 21. Log diagnostics
// journalArm name: A213LE / A213SE.
// logSignal tag: A2-13
// Skip / flatten lines: A2-13 CFG / GAP / SIGNAL / ARM / TRAIL / EXIT, and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the CFG, GAP and skip lines). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together, also rename the internal _A213Rules, _A213Day, EA213BranchRule, EA213SideRule and EA213Step.
// The pure rules (_A213Rules, _A213Day) compile off-MC under A213_OFFMC for tests/A213Tests; the strategy class is behind #if !A213_OFFMC.
// No sandbox file derives from this class.
// IOG is disabled.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>A2-13 branch, mapped from the strategy's nested EBranch input (keeps the rules MultiCharts-free).</summary>
	internal enum EA213BranchRule { Hold, Fail }
	/// <summary>A2-13 trade-direction filter, mapped from the strategy's nested ESide input.</summary>
	internal enum EA213SideRule { Both, LongOnly, ShortOnly }
	/// <summary>One step of the A2-13 day (spec 23 section 4): what a closed 5-minute bar or a closed Data1 bar did.</summary>
	internal enum EA213Step { None, HoldLost, FailConfirmed, FailNoConfirmation, Warmup, PullbackArmed, HoldSignal, FailSignal, FailBlocked }

	/// <summary>A2-13 rules that do not touch MultiCharts (spec 23 sections 3, 4, 5, 5a, 8). tests/A213Tests compiles this file with A213_OFFMC.
	/// gapSide is +1 on a gap up and -1 on a gap down; the trade side is +gapSide for Hold and -gapSide for Fail.</summary>
	internal static class _A213Rules
	{
		/// <summary>ATR5: simple mean of the last 14 closed 5-minute true ranges (PS-19 atr5(), B1); NaN until Data2 has AtrLength + 2 bars.</summary>
		public const int AtrLength = 14;
		public static readonly TimeSpan RthOpenEt = new TimeSpan(9, 30, 0), BlockEndEt = new TimeSpan(9, 45, 0), RthEndEt = new TimeSpan(16, 0, 0), FlatByEt = new TimeSpan(15, 55, 0);

		/// <summary>A valid HHMM clock: 0000-2359 with minutes 00-59.</summary>
		public static bool ValidHhmm(int hhmm) { return hhmm >= 0 && hhmm / 100 <= 23 && hhmm % 100 <= 59; }
		public static TimeSpan Clock(int hhmm) { return new TimeSpan(hhmm / 100, hhmm % 100, 0); }
		/// <summary>HoldCheckHHMM / FailDeadlineHHMM range (section 8.1, N4): a valid HHMM after 09:30 and before the 15:55 flat-by.</summary>
		public static bool SessionHhmm(int hhmm) { return ValidHhmm(hhmm) && Clock(hhmm) > RthOpenEt && Clock(hhmm) < FlatByEt; }

		/// <summary>Section 3 (AVWAP_open, Batch 6 B1): a Data1 bar enters AVWAP_open when its ET close time is in (09:30, 16:00]; the 09:30 bar never does.</summary>
		public static bool AvwapBar(TimeSpan closeEt) { return closeEt > RthOpenEt && closeEt <= RthEndEt; }
		/// <summary>Section 4 step 1 (B1): the day-open bar is an RTH value bar with ET close strictly after 09:30 and Session.rthOpen &gt; 0 (normally 09:31).</summary>
		public static bool OpenBar(bool rthValueBar, TimeSpan closeEt, double rthOpen) { return rthValueBar && closeEt > RthOpenEt && rthOpen > 0; }
		/// <summary>Section 3: the typical price (H + L + C) / 3.</summary>
		public static double Typical(double high, double low, double close) { return (high + low + close) / 3.0; }
		/// <summary>Section 3: v = max(1, Volume).</summary>
		public static double Weight(double volume) { return Math.Max(1.0, volume); }
		/// <summary>The shared 09:30-09:45 opening block (B4): a Data1 bar closing before 09:45 ET.</summary>
		public static bool OpeningBlock(TimeSpan closeEt) { return closeEt < BlockEndEt; }

		/// <summary>Section 4 steps 1-2 / 5a (locked, section 14 item 1): null when the day is tradable (gapSide +1 gap up, -1 gap down), else the skip key:
		/// warmup (no prior RTH profile, ATR20d not &gt; 0, open or prior close not &gt; 0), prior-crosses-roll, open-inside-value (the open not strictly above the
		/// prior VAH nor strictly below the prior VAL), gap-against-value (open above VAH with gap &lt;= 0, or below VAL with gap &gt;= 0), no-gap (|gap| below
		/// GapMinAtr x ATR20d, the pair keyed by gap direction).</summary>
		public static string GapKey(bool hasPrior, bool priorCrossesRoll, double atr20d, double open, double priorClose, double priorVah, double priorVal,
			double gapMinLong, double gapMinShort, out int gapSide, out double gap)
		{
			gapSide = 0; gap = double.NaN;
			if (!hasPrior || !(atr20d > 0) || !(open > 0) || !(priorClose > 0)) return "warmup";
			if (priorCrossesRoll) return "prior-crosses-roll";
			double g = open - priorClose;
			gap = g;
			int s = open > priorVah ? +1 : open < priorVal ? -1 : 0;
			if (s == 0) return "open-inside-value";
			if (s * g <= 0) return "gap-against-value";
			if (Math.Abs(g) < (s > 0 ? gapMinLong : gapMinShort) * atr20d) return "no-gap";
			gapSide = s;
			return null;
		}

		/// <summary>A close through AVWAP_open against the gap (gap up: close &lt; AVWAP_open, strict; gap down: close &gt; AVWAP_open). Equality is not through.</summary>
		public static bool Through(int gapSide, double close, double avwap) { return !double.IsNaN(avwap) && (gapSide > 0 ? close < avwap : close > avwap); }
		/// <summary>Section 4 step 3 / 5a: the pullback arms when Low &lt;= AVWAP_open + PullbackAtr x ATR5 (gap down: High &gt;= AVWAP_open - PullbackAtr x ATR5); it may trade through AVWAP_open.</summary>
		public static bool Pullback(int gapSide, double high, double low, double avwap, double pullbackAtr, double atr5)
		{
			if (double.IsNaN(avwap) || double.IsNaN(atr5)) return false;
			return gapSide > 0 ? low <= avwap + pullbackAtr * atr5 : high >= avwap - pullbackAtr * atr5;
		}
		/// <summary>Section 4 step 3 / 5a: a 1-minute close in the gap direction (gap up: Close[0] &gt; High[1]; gap down: Close[0] &lt; Low[1]).</summary>
		public static bool HoldTrigger(int gapSide, double close, double prevHigh, double prevLow) { return gapSide > 0 ? close > prevHigh : close < prevLow; }
		/// <summary>Section 5: the Hold stop AVWAP_open - StopAtr x ATR5 (gap down: +), frozen at the signal.</summary>
		public static double HoldStop(int gapSide, double avwap, double stopAtr, double atr5) { return avwap - gapSide * stopAtr * atr5; }
		/// <summary>Section 5 (I8): the stop at or beyond the planned entry on the wrong side (long: stop &gt;= entry; short: stop &lt;= entry).</summary>
		public static bool StopBeyondEntry(int tradeSide, double entry, double stop) { return double.IsNaN(stop) || (tradeSide > 0 ? stop >= entry : stop <= entry); }
		/// <summary>Section 4 step 4 / 5a: the Fail trigger, a Data1 close beyond the second 5-minute bar's extreme (gap up: Close &lt; its low; gap down: Close &gt; its high).</summary>
		public static bool FailTrigger(int gapSide, double close, double trigger) { return !double.IsNaN(trigger) && (gapSide > 0 ? close < trigger : close > trigger); }
		/// <summary>Section 5 (locked, section 14 item 5): the Fail stop = the extreme since the first close through + 1 tick (gap down: - 1 tick).</summary>
		public static double FailStop(int gapSide, double extreme, double tick) { return extreme + gapSide * tick; }
		/// <summary>Section 5 (locked, section 14 item 6): the Fail target for the trade (tradeSide = -gapSide): the prior VAH on a gap up (VAL on a gap down) when it is at
		/// least 1 tick ahead of the planned entry, else the prior RTH close when that is, else NaN (no-target). source = "priorVah" / "priorVal" / "priorClose" / null.</summary>
		public static double FailTarget(int tradeSide, double entry, double priorVah, double priorVal, double priorClose, double tick, out string source)
		{
			double edge = tradeSide < 0 ? priorVah : priorVal;
			if (Ahead(tradeSide, entry, edge, tick)) { source = tradeSide < 0 ? "priorVah" : "priorVal"; return edge; }
			if (Ahead(tradeSide, entry, priorClose, tick)) { source = "priorClose"; return priorClose; }
			source = null;
			return double.NaN;
		}
		/// <summary>A target at least 1 tick ahead of the entry in the trade direction.</summary>
		public static bool Ahead(int tradeSide, double entry, double target, double tick)
		{
			if (double.IsNaN(target) || !(target > 0)) return false;
			return tradeSide > 0 ? target >= entry + tick - 1e-9 : target <= entry - tick + 1e-9;
		}
		/// <summary>Cost floor: a stop closer than floorDistance to the entry moves out to it; 0 (no cost row) leaves it unchanged.</summary>
		public static double Widen(int side, double entry, double stop, double floorDistance)
		{
			if (floorDistance > 0 && side * (entry - stop) < floorDistance) return entry - side * floorDistance;
			return stop;
		}
		/// <summary>True when the stop sits on the loss side of the entry.</summary>

		/// <summary>GX spec rev 1.4 §4.14.4 step 4: the stop is at least 1 tick beyond the planned entry; tick-relative tolerance 1e-6 x tick, exact on grid prices for any tick size.</summary>
		public static bool StopOk(int side, double entry, double stop, double tick)
		{
			if (double.IsNaN(entry) || double.IsNaN(stop)) return false;
			double tol = 1e-6 * tick;
			return side > 0 ? stop <= entry - tick + tol : side < 0 && stop >= entry + tick - tol;
		}
		public static bool StopValid(int side, double entry, double stop) { return !double.IsNaN(entry) && !double.IsNaN(stop) && side * (entry - stop) > 0; }
		/// <summary>One true range: max(high, prevClose) - min(low, prevClose).</summary>
		public static double TrueRange(double high, double low, double prevClose) { return Math.Max(high, prevClose) - Math.Min(low, prevClose); }
		/// <summary>The AvwapTrail 1 R (I8): |fill - frozen stop|, the fill being StrategyInfo.AvgEntryPrice, not the planned entry.</summary>
		public static double OneR(double fill, double frozenStop) { return Math.Abs(fill - frozenStop); }
		/// <summary>The trade has traded at or beyond +1 R from the fill (best = the highest high since the fill for a long, the lowest low for a short).</summary>
		public static bool OneRReached(int tradeSide, double fill, double frozenStop, double best)
		{
			double r = OneR(fill, frozenStop);
			if (!(r > 0) || double.IsNaN(best)) return false;
			return tradeSide > 0 ? best - fill >= r - 1e-9 : fill - best >= r - 1e-9;
		}
		/// <summary>The AvwapTrail exit close: a Data1 close through AVWAP_open against the trade (long: Close &lt; AVWAP_open; short: Close &gt; AVWAP_open).</summary>
		public static bool TrailExit(int tradeSide, double close, double avwap) { return !double.IsNaN(avwap) && (tradeSide > 0 ? close < avwap : close > avwap); }
		/// <summary>Section 4 step 8: Side filters the trade direction.</summary>
		public static bool SideAllows(EA213SideRule side, int tradeSide) { return side == EA213SideRule.Both || (side == EA213SideRule.LongOnly ? tradeSide > 0 : tradeSide < 0); }
		/// <summary>The trade side of a branch: Hold goes with the gap, Fail against it.</summary>
		public static int TradeSide(EA213BranchRule branch, int gapSide) { return branch == EA213BranchRule.Hold ? gapSide : -gapSide; }

		/// <summary>The HHMM inputs StartCalc rejects with ArgumentException (N4); null when both are valid.</summary>
		public static string HhmmProblem(int holdCheckHhmm, int failDeadlineHhmm)
		{
			if (!SessionHhmm(holdCheckHhmm)) return "HoldCheckHHMM(" + holdCheckHhmm.ToString(CultureInfo.InvariantCulture) + ") must be a valid HHMM after 0930 and before 1555";
			if (!SessionHhmm(failDeadlineHhmm)) return "FailDeadlineHHMM(" + failDeadlineHhmm.ToString(CultureInfo.InvariantCulture) + ") must be a valid HHMM after 0930 and before 1555";
			return null;
		}

		/// <summary>The invalid-input list of StartCalc (an Error line and no trades when not empty). Pairs are (long, short).</summary>
		public static List<string> InputProblems(double gapL, double gapS, double pullL, double pullS, double stopL, double stopS, int newsExitMinutes)
		{
			var bad = new List<string>();
			if (!(gapL >= 0) || !(gapS >= 0)) bad.Add("GapMinAtrLong / GapMinAtrShort must be >= 0");
			if (!(pullL >= 0) || !(pullS >= 0)) bad.Add("PullbackAtrLong / PullbackAtrShort must be >= 0");
			if (!(stopL > 0) || !(stopS > 0)) bad.Add("StopAtrLong / StopAtrShort must be > 0");
			if (newsExitMinutes < 0 || newsExitMinutes > 120) bad.Add("NewsExitMinutes(" + newsExitMinutes.ToString(CultureInfo.InvariantCulture) + ") must be 0..120");
			return bad;
		}

		public static string Num(double v) { return double.IsNaN(v) ? "NaN" : v.ToString("0.####", CultureInfo.InvariantCulture); }
		public static string Hhmm(TimeSpan t) { return t.ToString(@"hh\:mm", CultureInfo.InvariantCulture); }
	}

	/// <summary>The A2-13 day record (spec 23 section 4): AVWAP_open, the gap facts read once at the open bar, the Hold and Fail state machines and the one attempt
	/// per trading day (both branches and both gap directions together). Pure state; the host feeds closed 5-minute and Data1 bars and applies the gates.</summary>
	internal sealed class _A213Day
	{
		public DateTime Day { get; private set; }
		// AVWAP_open (section 3): sum(p x v) / sum(v) over Data1 bars with ET close in (09:30, 16:00].
		public double SumPv { get; private set; }
		public double SumV { get; private set; }
		public double Avwap { get { return SumV > 0 ? SumPv / SumV : double.NaN; } }
		/// <summary>rollOn(1) was seen on a closed Data1 bar of this trading day (latched; rollOn(1) is true on the roll bar only).</summary>
		public bool RollSeen { get; private set; }
		/// <summary>The open bar has been processed (tradable or not).</summary>
		public bool Opened { get; private set; }
		public bool Tradable { get; private set; }
		/// <summary>The day ended without a trade signal (hold-lost, fail-deadline, warmup, entry-cutoff): nothing more is evaluated.</summary>
		public bool Ended { get; private set; }
		/// <summary>The day's attempt is used (a signal, traded or blocked).</summary>
		public bool Used { get; private set; }
		/// <summary>attempt-used was logged today (once per day).</summary>
		public bool UsedLogged { get; set; }
		public int GapSide { get; private set; }
		public double Open { get; private set; }
		public double PriorClose { get; private set; }
		public double Vah { get; private set; }
		public double Val { get; private set; }
		public double Atr20d { get; private set; }
		// Hold.
		public bool HoldLost { get; private set; }
		public bool Armed { get; private set; }
		// Fail.
		public int FailRun { get; private set; }
		public bool FailConfirmed { get; private set; }
		public double FailExtreme { get; private set; }
		public double FailTrigger { get; private set; }
		private bool m_failFresh;

		public _A213Day() { Reset(); }

		public void Reset()
		{
			Day = DateTime.MinValue; SumPv = 0; SumV = 0; RollSeen = false;
			Opened = false; Tradable = false; Ended = false; Used = false; UsedLogged = false;
			GapSide = 0; Open = PriorClose = Vah = Val = Atr20d = double.NaN;
			HoldLost = false; Armed = false;
			FailRun = 0; FailConfirmed = false; FailExtreme = double.NaN; FailTrigger = double.NaN; m_failFresh = false;
		}

		/// <summary>A new trading day resets everything; returns true on the change.</summary>
		public bool Roll(DateTime day)
		{
			if (day == Day) return false;
			Reset(); Day = day;
			return true;
		}

		public void MarkRoll() { RollSeen = true; }

		/// <summary>Section 3: adds one closed Data1 bar to AVWAP_open when its ET close is in (09:30, 16:00]; true when added.</summary>
		public bool AddBar(TimeSpan closeEt, double high, double low, double close, double volume)
		{
			if (!_A213Rules.AvwapBar(closeEt)) return false;
			double v = _A213Rules.Weight(volume);
			SumPv += _A213Rules.Typical(high, low, close) * v; SumV += v;
			return true;
		}

		/// <summary>The open bar of a day without a setup (a skip key at the gap check).</summary>
		public void OpenNone(double open, double priorClose, double vah, double val, double atr20d)
		{
			Opened = true; Tradable = false; Open = open; PriorClose = priorClose; Vah = vah; Val = val; Atr20d = atr20d;
		}
		/// <summary>The open bar of a tradable gap day.</summary>
		public void OpenSetup(int gapSide, double open, double priorClose, double vah, double val, double atr20d)
		{
			Opened = true; Tradable = true; GapSide = gapSide; Open = open; PriorClose = priorClose; Vah = vah; Val = val; Atr20d = atr20d;
		}

		/// <summary>True while the branch logic still runs (tradable, not ended). After Used it keeps running only to report attempt-used.</summary>
		public bool Live { get { return Opened && Tradable && !Ended; } }

		/// <summary>Uses the day's attempt (a signal, traded or blocked by Side, a gate, the stop, the target or the sizer).</summary>
		public void Spend() { Used = true; }
		/// <summary>Ends the day without a signal (hold-lost, fail-deadline, warmup, entry-cutoff).</summary>
		public void End() { Ended = true; }

		/// <summary>One new closed 5-minute bar of today's RTH (ET close in (09:30, 16:00]), with AVWAP_open as of this Data1 bar. Section 4 steps 3-4 / 5a.
		/// Hold: a close through AVWAP_open before the fill kills Hold at any time (locked, section 14 item 2; HoldLost). Fail: two consecutive closes through
		/// AVWAP_open, the second at or before FailDeadlineHHMM, confirm (FailConfirmed); a later close without confirmation ends the day (FailNoConfirmation).
		/// Nothing happens once the attempt is used.</summary>
		public EA213Step FiveMinute(EA213BranchRule branch, TimeSpan close5Et, double high5, double low5, double close5, int failDeadlineHhmm)
		{
			if (!Live || Used || !_A213Rules.AvwapBar(close5Et)) return EA213Step.None;
			double av = Avwap;
			if (double.IsNaN(av)) return EA213Step.None;
			bool through = _A213Rules.Through(GapSide, close5, av);
			if (branch == EA213BranchRule.Hold)
			{
				if (!through) return EA213Step.None;
				HoldLost = true; Ended = true;
				return EA213Step.HoldLost;
			}
			if (FailConfirmed) return EA213Step.None;
			if (close5Et > _A213Rules.Clock(failDeadlineHhmm)) { Ended = true; return EA213Step.FailNoConfirmation; }
			if (!through) { FailRun = 0; FailExtreme = double.NaN; return EA213Step.None; }
			double ext = GapSide > 0 ? high5 : low5;
			if (FailRun == 0) { FailRun = 1; FailExtreme = ext; return EA213Step.None; }
			FailRun = 2;
			FailExtreme = GapSide > 0 ? Math.Max(FailExtreme, ext) : Math.Min(FailExtreme, ext);   // locked item 5: the extreme since the FIRST of the two closes
			FailTrigger = GapSide > 0 ? low5 : high5;
			FailConfirmed = true; m_failFresh = true;
			return EA213Step.FailConfirmed;
		}

		/// <summary>One closed Data1 bar (after FiveMinute on the same bar), while flat and live. Section 4 steps 3-4 / 5a.
		/// Hold: from the HoldCheckHHMM close, ATR5 NaN = Warmup (ends the day); the first bar whose Low reaches AVWAP_open + PullbackAtr x ATR5 arms (PullbackArmed,
		/// or HoldSignal when the same bar also closes above the prior high); then Close[0] &gt; High[1] = HoldSignal.
		/// Fail: after confirmation (not on the confirming bar itself), the extreme takes this bar's high (low); a close beyond the trigger is FailSignal at or after
		/// 09:45 ET, FailBlocked before (ignored, the attempt is not used, B4).</summary>
		public EA213Step Data1(EA213BranchRule branch, TimeSpan closeEt, double high, double low, double close, double prevHigh, double prevLow,
			double atr5, double pullbackAtr, int holdCheckHhmm)
		{
			if (!Live) return EA213Step.None;
			if (branch == EA213BranchRule.Hold)
			{
				if (closeEt < _A213Rules.Clock(holdCheckHhmm)) return EA213Step.None;
				if (!Armed)
				{
					if (double.IsNaN(atr5)) { if (!Used) Ended = true; return EA213Step.Warmup; }
					if (!_A213Rules.Pullback(GapSide, high, low, Avwap, pullbackAtr, atr5)) return EA213Step.None;
					Armed = true;
					return _A213Rules.HoldTrigger(GapSide, close, prevHigh, prevLow) ? EA213Step.HoldSignal : EA213Step.PullbackArmed;
				}
				return _A213Rules.HoldTrigger(GapSide, close, prevHigh, prevLow) ? EA213Step.HoldSignal : EA213Step.None;
			}
			if (!FailConfirmed) return EA213Step.None;
			if (m_failFresh) { m_failFresh = false; return EA213Step.None; }   // "the first LATER Data1 bar": the confirming bar is inside the second 5-minute bar
			FailExtreme = GapSide > 0 ? Math.Max(FailExtreme, high) : Math.Min(FailExtreme, low);
			if (!_A213Rules.FailTrigger(GapSide, close, FailTrigger)) return EA213Step.None;
			return _A213Rules.OpeningBlock(closeEt) ? EA213Step.FailBlocked : EA213Step.FailSignal;
		}

		/// <summary>The entry cut-off reached while the branch still waits (section 4 step 4, R2): the skip key and its detail, or null when nothing waits.
		/// Hold: entry-cutoff. Fail confirmed: fail-deadline "no trigger by cut-off". Fail not yet confirmed: fail-deadline "no confirmation by FailDeadlineHHMM".</summary>
		public string CutoffKey(EA213BranchRule branch, out string detail)
		{
			detail = null;
			if (!Live || Used) return null;
			if (branch == EA213BranchRule.Hold) { detail = "Hold still waiting at the entry cut-off"; return "entry-cutoff"; }
			detail = FailConfirmed ? "no trigger by cut-off" : "no confirmation by FailDeadlineHHMM";
			return "fail-deadline";
		}
	}
}

#if !A213_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _A2_13_GapAvwapOpen : _VolumeProfileFuturesBase
	{
		// Spec 23 section 8.1: typed nested enums.
		public enum EBranch { Hold, Fail }                   // default Hold (sweep axis, locked section 14 item 7)
		public enum ESide { Both, LongOnly, ShortOnly }      // default Both
		public enum EA213HoldExit { OneR, AvwapTrail }       // default OneR (locked section 14 item 4)

		private const string ID = "A2-13";
		private const string RulesVersion = "spec23-rev1.2";

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public EBranch Branch { get; set; }
		[Input] public ESide Side { get; set; }
		[Input] public EA213HoldExit HoldExit { get; set; }
		[Input] public double GapMinAtrLong { get; set; }
		[Input] public double GapMinAtrShort { get; set; }
		[Input] public double PullbackAtrLong { get; set; }
		[Input] public double PullbackAtrShort { get; set; }
		[Input] public double StopAtrLong { get; set; }
		[Input] public double StopAtrShort { get; set; }
		[Input] public int HoldCheckHHMM { get; set; }
		[Input] public int FailDeadlineHHMM { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		public _A2_13_GapAvwapOpen(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Branch = EBranch.Hold; Side = ESide.Both; HoldExit = EA213HoldExit.OneR;
			GapMinAtrLong = 0.50; GapMinAtrShort = 0.50;
			PullbackAtrLong = 0.10; PullbackAtrShort = 0.10;
			StopAtrLong = 0.30; StopAtrShort = 0.30;
			HoldCheckHHMM = 1015; FailDeadlineHHMM = 1030;
			NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "AV"; } }

		private IOrderMarket m_le, m_se;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_invalid, m_cfgLogged, m_floorResolved;
		private int m_floorTicks;
		private readonly _A213Day m_day = new _A213Day();
		private DateTime m_t5 = DateTime.MinValue;
		private double m_h5, m_l5, m_c5;

		// A market entry was sent on the previous bar (the unfilled check drops the GX arm).
		private bool m_sent;
		// The frozen GX stop of the last plan (the AvwapTrail 1 R is measured from the fill to it, I8) and whether the trail applies to this trade.
		private double m_planStop = double.NaN;
		private bool m_planTrail;

		// Trade state.
		private bool m_inTrade, m_trail, m_trailFired;
		private int m_side, m_tradeQty;
		private double m_fill, m_best, m_mfe, m_mae, m_netAtEntry, m_oneR, m_frozenStop;

		protected override void Create()
		{
			base.Create();
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   // PriorRthProfile() is built from Own RTH profiles; null without this
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			NeedsDaily = true; DailyConfig.dataStream = 3; DailyConfig.atrLength = 20; DailyConfig.atrRestartOnRoll = false;   // M-DAILY from the Data3 daily series (spec 23 section 3)
			GxOrderPrefix = "A213"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650)
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A213LE", EOrderAction.Buy));
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A213SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			string hhmm = _A213Rules.HhmmProblem(HoldCheckHHMM, FailDeadlineHHMM);
			if (hhmm != null) throw new ArgumentException("_A2_13_GapAvwapOpen: " + hhmm);   // N4
			HtfStreams = new[] { 2 };
			NeedsDaily = true; DailyConfig.dataStream = 3; DailyConfig.atrRestartOnRoll = false;   /* owner 2026-11-16: carry the 20-day ATR over the roll (PR #46); _CustomSignal reads NeedsDaily / DailyConfig.dataStream inside base.StartCalc, so they are re-applied first */ DailyConfig.atrLength = 20;
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   /* Analyst MC17 (A2-13): DevelopingSource is an [Input]; the chart's saved value replaces the Create() value, so re-apply it */ DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _A213Rules.InputProblems(GapMinAtrLong, GapMinAtrShort, PullbackAtrLong, PullbackAtrShort, StopAtrLong, StopAtrShort, NewsExitMinutes);
			if (!Enum.IsDefined(typeof(EBranch), Branch)) bad.Add("Branch is not a defined EBranch");
			if (!Enum.IsDefined(typeof(ESide), Side)) bad.Add("Side is not a defined ESide");
			if (!Enum.IsDefined(typeof(EA213HoldExit), HoldExit)) bad.Add("HoldExit is not a defined EA213HoldExit");
			if (bad.Count > 0)
			{
				m_invalid = true;
				trace(ETraceLevel.Error, ID + " Error: invalid inputs, no trades this run: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_invalid = false; m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false;
			m_day.Reset(); m_t5 = DateTime.MinValue; m_h5 = m_l5 = m_c5 = double.NaN;
			m_sent = false; m_planStop = double.NaN; m_planTrail = false;
			resetTrade();
		}

		private void resetTrade()
		{
			m_inTrade = false; m_trail = false; m_trailFired = false; m_side = 0; m_tradeQty = 0;
			m_fill = 0; m_best = double.NaN; m_mfe = 0; m_mae = 0; m_oneR = 0; m_frozenStop = double.NaN;
		}

		// Coder 2026-11-22 (Analyst native retest of #152: entries filled after the flat-by cutoff): no entry order is sent on or after
		// the cutoff bar (session end minus 5 minutes, early-close aware) until 18:00 ET; an order sent on that bar would fill after the cutoff.
		// Coder 2026-11-22 (owner 22:50 CT): catalogue 2.1 "no new entries after 15:30" as the NoEntryMinutesBeforeFlat input (default 25; 0 = off).
		private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }   // #146 date-aware cutoff

		/// <summary>Spec 23 section 4 intra-bar order (B2, as PS-19): (1) AVWAP_open; (2) GxMinutesToNews, GxInvalidate cleared when flat, exitBar; (3) the Data2 guard;
		/// (4) the new closed 5-minute bar flag; (5) the AvwapTrail check (GxInvalidate for the next exitBar); (6) the day open, the gap filter, the branches and the entry.</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();
			DateTime et = ToEastern(Bars.Time[0]);
			TimeSpan closeEt = et.TimeOfDay;
			DateTime day = tradingDayKey(Bars.Time[0]);
			if (m_day.Roll(day)) newDay();
			if (rollOn(1)) m_day.MarkRoll();                          // rollOn(1) is true on the roll bar only: latched for the trading day on every closed Data1 bar
			m_day.AddBar(closeEt, Bars.High[0], Bars.Low[0], Bars.Close[0], Bars.Volume[0]);   // (1) AVWAP_open, ET close in (09:30, 16:00]
			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos);
			if (pos != 0) track();
			else if (GxInvalidate) GxInvalidate = false;              // (2) cleared whenever flat (PS-07:632)
			GxMinutesToNews = minutesToNews();
			exitBar();
			if (pos != 0) afterExitBar();
			else
			{
				if (m_inTrade) onFlat();
				// A market entry sent on the previous bar and still flat: filled and stopped on its fill bar (GX already dropped the arm), or not
				// filled at all (e.g. the Portfolio Trader MM refused it). An unfilled entry must not leave GX armed while flat.
				if (m_sent) { m_sent = false; if (GxArmed) { exitDisarm(); logSkip("unfilled", "the market entry sent on the previous bar did not fill: GX arm dropped (the day stays used)"); } }
			}
			if (!IsExist(2)) { logMissingData("Data2"); return; }     // (3) after exitBar, before any HtfClosedBar(2, ...) call (B2)
			bool new5 = readData2();                                  // (4) one new-bar flag for this Data1 bar
			if (pos != 0) { trailCheck(); return; }                   // (5) the AvwapTrail check sets GxInvalidate for the next exitBar
			if (m_invalid) return;
			setupBar(day, et, closeEt, new5);                         // (6)
		}

		/// <summary>Intra-bar step (4): a new closed 5-minute Data2 bar (M-MTF closed-bar rule through HtfClosedBar), read once per Data1 bar.</summary>
		private bool readData2()
		{
			if (BarsOfData(2).CurrentBar < 3) return false;
			DateTime t; double o, h, l, c, v;
			HtfClosedBar(2, 0, out t, out o, out h, out l, out c, out v);
			if (t == m_t5) return false;
			m_t5 = t; m_h5 = h; m_l5 = l; m_c5 = c;
			return true;
		}

		/// <summary>A new trading day: a GX arm left from an unfilled entry is dropped.</summary>
		private void newDay()
		{
			if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
			m_sent = false;
		}

		/// <summary>Mean true range of the last 14 CLOSED 5-minute bars (simple mean, PS-19 atr5(), B1), NaN in warm-up (BarsOfData(2).CurrentBar &lt; 16).
		/// Not averageTrueRange(BarsOfData(2), 14), which reads the forming Data2 bar and returns 0 in warm-up.</summary>
		private double atr5()
		{
			int n = _A213Rules.AtrLength;
			if (BarsOfData(2).CurrentBar < n + 2) return double.NaN;
			double sum = 0;
			for (int k = 0; k < n; k++)
			{
				DateTime t; double o, h, l, c, v, o1, h1, l1, pc, v1;
				HtfClosedBar(2, k, out t, out o, out h, out l, out c, out v);
				HtfClosedBar(2, k + 1, out t, out o1, out h1, out l1, out pc, out v1);
				sum += _A213Rules.TrueRange(h, l, pc);
			}
			return sum / n;
		}

		private EA213BranchRule branchRule() { return Branch == EBranch.Fail ? EA213BranchRule.Fail : EA213BranchRule.Hold; }
		private EA213SideRule sideRule() { return Side == ESide.LongOnly ? EA213SideRule.LongOnly : Side == ESide.ShortOnly ? EA213SideRule.ShortOnly : EA213SideRule.Both; }

		// ---- the setup (spec 23 section 4 steps 1-8, section 5a) ----

		/// <summary>Flat, Data2 present: the day open (B1), the gap filter, the 5-minute Hold / Fail checks, the entry cut-off, the Data1 pullback and triggers.</summary>
		private void setupBar(DateTime day, DateTime et, TimeSpan closeEt, bool new5)
		{
			if (!m_day.Opened)
			{
				if (!_A213Rules.OpenBar(IsRthValueBarEt(et), closeEt, Session != null ? Session.rthOpen : 0)) return;
				openDay(day);
			}
			if (!m_day.Live) return;
			EA213BranchRule br = branchRule();
			if (new5 && tradingDayKey(m_t5) == day)
			{
				TimeSpan et5 = ToEastern(m_t5).TimeOfDay;
				EA213Step s5 = m_day.FiveMinute(br, et5, m_h5, m_l5, m_c5, FailDeadlineHHMM);
				if (s5 == EA213Step.HoldLost)
				{
					logSkip("hold-lost", "day " + dayText(day) + ": 5-minute close(" + _A213Rules.Num(m_c5) + ") at " + _A213Rules.Hhmm(et5) + " ET through AVWAP_open(" + _A213Rules.Num(m_day.Avwap) + ") gapSide(" + m_day.GapSide + ")"
						+ (et5 <= _A213Rules.Clock(HoldCheckHHMM) ? " at or before HoldCheckHHMM(" + HoldCheckHHMM + ")" : " after HoldCheckHHMM(" + HoldCheckHHMM + ") before a fill (locked item 2)"));
					return;
				}
				if (s5 == EA213Step.FailNoConfirmation) { logSkip("fail-deadline", "no confirmation by FailDeadlineHHMM(" + FailDeadlineHHMM + "): 5-minute close at " + _A213Rules.Hhmm(et5) + " ET, run(" + m_day.FailRun + ")"); return; }
				if (s5 == EA213Step.FailConfirmed && journalOn())
					trace(ETraceLevel.Journal, ID + " FAIL-CONFIRMED day(" + dayText(day) + ") at(" + _A213Rules.Hhmm(et5) + " ET) avwap(" + _A213Rules.Num(m_day.Avwap) + ") trigger(" + _A213Rules.Num(m_day.FailTrigger) + ") extreme(" + _A213Rules.Num(m_day.FailExtreme) + ")");
			}
			if (!entryOpen())
			{
				string detail, key = m_day.CutoffKey(br, out detail);
				if (key != null)
				{
					m_day.End();
					logSkip(key, detail + ": bar " + _A213Rules.Hhmm(closeEt) + " ET at or after the entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + ")");
				}
				return;
			}
			double atr = br == EA213BranchRule.Hold ? atr5() : double.NaN;
			int gs = m_day.GapSide;
			EA213Step s1 = m_day.Data1(br, closeEt, Bars.High[0], Bars.Low[0], Bars.Close[0], Bars.High[1], Bars.Low[1], atr, gs > 0 ? PullbackAtrLong : PullbackAtrShort, HoldCheckHHMM);
			if (s1 == EA213Step.Warmup) { if (!m_day.Used) logSkip("warmup", "ATR5 needs " + (_A213Rules.AtrLength + 2) + " closed 5-minute bars at the Hold check"); return; }
			if (s1 == EA213Step.PullbackArmed && journalOn()) trace(ETraceLevel.Journal, ID + " PULLBACK day(" + dayText(day) + ") at(" + _A213Rules.Hhmm(closeEt) + " ET) low(" + _A213Rules.Num(Bars.Low[0]) + ") high(" + _A213Rules.Num(Bars.High[0]) + ") avwap(" + _A213Rules.Num(m_day.Avwap) + ") atr5(" + _A213Rules.Num(atr) + ")");
			if (s1 == EA213Step.FailBlocked) { if (!m_day.Used) logSkip("opening-block", "Fail trigger close(" + _A213Rules.Num(Bars.Close[0]) + ") at " + _A213Rules.Hhmm(closeEt) + " ET before 09:45: ignored, the attempt is not used (B4)"); return; }
			if (s1 != EA213Step.HoldSignal && s1 != EA213Step.FailSignal) return;
			signalBar(day, br, closeEt, atr);
		}

		/// <summary>Section 4 steps 1-2 / 5a, once per day on the open bar: the prior RTH value area, ATR20d, the RTH open, the prior RTH close and the gap filter.</summary>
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
			int gapSide; double gap;
			string key = _A213Rules.GapKey(prior != null, crosses, atr, o, pc, vah, val, GapMinAtrLong, GapMinAtrShort, out gapSide, out gap);
			string d = dayText(day);
			if (traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, ID + " GAP day(" + d + ") open(" + _A213Rules.Num(o) + ") priorClose(" + _A213Rules.Num(pc) + ") gap(" + _A213Rules.Num(o - pc) + ") priorVal(" + _A213Rules.Num(val)
					+ ") priorVah(" + _A213Rules.Num(vah) + ") atr20d(" + _A213Rules.Num(atr) + ") crossesRoll(" + crosses + ") tradable(" + (key == null) + ") gapSide(" + gapSide + ") branch(" + Branch + ")");
			if (key == null) { m_day.OpenSetup(gapSide, o, pc, vah, val, atr); return; }
			m_day.OpenNone(o, pc, vah, val, atr);
			if (key == "warmup") logSkip(key, "day " + d + ": prior RTH profile(" + (prior != null) + ") atr20d(" + _A213Rules.Num(atr) + ") rthOpen(" + _A213Rules.Num(o) + ") priorClose(" + _A213Rules.Num(pc) + ") not ready");
			else if (key == "prior-crosses-roll") logSkip(key, "day " + d + ": the prior RTH profile spans a roll splice");
			else if (key == "open-inside-value") logSkip(key, "day " + d + ": rthOpen(" + _A213Rules.Num(o) + ") not strictly outside the prior value area [" + _A213Rules.Num(val) + ", " + _A213Rules.Num(vah) + "]");
			else if (key == "gap-against-value") logSkip(key, "day " + d + ": gap(" + _A213Rules.Num(o - pc) + ") sign disagrees with the open's side of value (rthOpen " + _A213Rules.Num(o) + ", prior value [" + _A213Rules.Num(val) + ", " + _A213Rules.Num(vah) + "])");
			else logSkip(key, "day " + d + ": |gap|(" + _A213Rules.Num(Math.Abs(o - pc)) + ") < GapMinAtr(" + _A213Rules.Num(GapMinAtrLong) + "/" + _A213Rules.Num(GapMinAtrShort) + ") x atr20d(" + _A213Rules.Num(atr) + ")");
		}

		private static string dayText(DateTime day) { return day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }

		private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1) || m_day.RollSeen; }   // spec 23 section 4 step 5 (PS-02:893); rollOn(1) latched per trading day

		/// <summary>The entry gates of spec 23 section 4 step 5 (roll window, EventBlackout, news window): null when open, else the skip key. The cut-off is handled before the signal.</summary>
		private string gateKey(DateTime day)
		{
			if (rollDay(day)) return "roll-window";
			if (EventBlackout) return "event-blackout";
			if (newsWindow()) return "news";
			return null;
		}

		private string gateDetail(string key, DateTime day)
		{
			TimeSpan et = ToEastern(Bars.Time[0]).TimeOfDay;
			if (key == "roll-window") return "trading day " + dayText(day) + " is a roll-window day (G0-c)";
			if (key == "event-blackout") return "tier-1 blackout -2/+10 at " + _A213Rules.Hhmm(et) + " ET";
			return "minutesTo(" + _A213Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + ")";
		}

		// ---- signal and entry (spec 23 sections 4 steps 5-8, 5, 5a) ----

		private void signalBar(DateTime day, EA213BranchRule br, TimeSpan closeEt, double atr)
		{
			int gs = m_day.GapSide, side = _A213Rules.TradeSide(br, gs);
			double entry = Bars.Close[0], av = m_day.Avwap, tick = orderTick();
			if (m_day.Used)
			{
				if (!m_day.UsedLogged) { m_day.UsedLogged = true; logSkip("attempt-used", "branch(" + Branch + ") side(" + side + ") at " + _A213Rules.Hhmm(closeEt) + " ET: the day's attempt was already used (one attempt per day)"); }
				return;
			}
			m_day.Spend();   // section 4 step 6: the day's signal uses the attempt, traded or blocked
			var ctx = new Dictionary<string, string> { { "branch", Branch.ToString() }, { "gapSide", gs.ToString(CultureInfo.InvariantCulture) }, { "avwap", _A213Rules.Num(av) }, { "atr5", _A213Rules.Num(atr) }, { "time", _A213Rules.Hhmm(closeEt) } };
			double structural, target = double.NaN; string tsrc = null;
			if (br == EA213BranchRule.Hold) structural = roundPx(EPriceRole.Stop, side > 0, _A213Rules.HoldStop(gs, av, gs > 0 ? StopAtrLong : StopAtrShort, atr));   // GX spec rev 1.4 §4.14.4 step 2: the structural stop away from the entry (trade side)
			else
			{
				structural = roundPx(EPriceRole.Stop, side > 0, _A213Rules.FailStop(gs, m_day.FailExtreme, tick));   // GX spec rev 1.4 §4.14.4 step 2
				target = roundPx(EPriceRole.Target, side > 0, _A213Rules.FailTarget(side, entry, m_day.Vah, m_day.Val, m_day.PriorClose, tick, out tsrc));   // GX spec rev 1.4 §4.14.4 step 5: the target away from the entry
			}
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " SIGNAL branch(" + Branch + ") side(" + side + ") time(" + _A213Rules.Hhmm(closeEt) + ") avwap(" + _A213Rules.Num(av) + ") atr5(" + _A213Rules.Num(atr) + ") stop(" + _A213Rules.Num(structural) + ") target(" + _A213Rules.Num(target) + (tsrc != null ? " " + tsrc : "") + ")");
			if (!_A213Rules.SideAllows(sideRule(), side)) { logSkip("side-off", "Side(" + Side + ") blocks side(" + side + ") branch(" + Branch + "): the day is used"); signal(side, entry, double.NaN, ctx, false); return; }
			string g = gateKey(day);
			if (g != null) { logSkip(g, "side(" + side + ") " + gateDetail(g, day) + ": the day is used"); signal(side, entry, double.NaN, ctx, false); return; }
			if (br == EA213BranchRule.Hold && !_A213Rules.StopOk(side, entry, structural, tick)) { double bpvS = 0; try { bpvS = Bars.Info.BigPointValue; } catch (Exception) { } logSkip("stop-beyond-entry", "side(" + side + ") signal close(" + _A213Rules.Num(entry) + ") stop(" + _A213Rules.Num(structural) + ") = AVWAP_open(" + _A213Rules.Num(av) + ") -/+ StopAtr x ATR5(" + _A213Rules.Num(atr) + ") not at least 1 tick beyond the entry" + (double.IsNaN(structural) || double.IsInfinity(structural) ? " risk$/ct(n/a: no stop)" : !(side * (entry - structural) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _A213Rules.Num(Math.Abs(entry - structural) * bpvS) + ")") + ": the day is used"); signal(side, entry, double.NaN, ctx, false); return; }
			if (br == EA213BranchRule.Fail && double.IsNaN(target)) { logSkip("no-target", "side(" + side + ") entry(" + _A213Rules.Num(entry) + ") prior " + (side < 0 ? "VAH(" + _A213Rules.Num(m_day.Vah) : "VAL(" + _A213Rules.Num(m_day.Val)) + ") and priorClose(" + _A213Rules.Num(m_day.PriorClose) + ") not at least 1 tick ahead: the day is used"); signal(side, entry, double.NaN, ctx, false); return; }
			marketEntry(br, side, entry, structural, target, ctx);
		}

		/// <summary>Section 4 step 7: market next bar, exitPlan in the same CalcBar with the signal close as the planned entry.</summary>
		private void marketEntry(EA213BranchRule br, int side, double entry, double structural, double target, Dictionary<string, string> ctx)
		{
			if (!_A213Rules.StopOk(side, entry, structural, orderTick())) { double bpvS = 0; try { bpvS = Bars.Info.BigPointValue; } catch (Exception) { } logSkip("plan-rejected", "side(" + side + ") entry(" + _A213Rules.Num(entry) + ") stop(" + _A213Rules.Num(structural) + ") not at least 1 tick beyond the entry" + (double.IsNaN(structural) || double.IsInfinity(structural) ? " risk$/ct(n/a: no stop)" : !(side * (entry - structural) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _A213Rules.Num(Math.Abs(entry - structural) * bpvS) + ")")); signal(side, entry, double.NaN, ctx, false); return; }
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, side > 0, _A213Rules.Widen(side, entry, structural, m_floorTicks * orderTick()));   // GX spec rev 1.4 §4.14.4 step 3: the widened stop re-rounded
			if (!_A213Rules.StopOk(side, entry, widened, orderTick())) { double bpvS = 0; try { bpvS = Bars.Info.BigPointValue; } catch (Exception) { } logSkip("plan-rejected", "side(" + side + ") entry(" + _A213Rules.Num(entry) + ") widenedStop(" + _A213Rules.Num(widened) + ") not at least 1 tick beyond the entry" + (double.IsNaN(widened) || double.IsInfinity(widened) ? " risk$/ct(n/a: no stop)" : !(side * (entry - widened) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _A213Rules.Num(Math.Abs(entry - widened) * bpvS) + ")")); signal(side, entry, double.NaN, ctx, false); return; }   // GX spec rev 1.4 §4.14.4 step 4: StopOk on the rounded structural and the rounded widened stop before proposeSize
			int q = proposeSize(side, entry, structural, widened);
			if (q < 1) { sizeZero(side, entry, widened); signal(side, entry, widened, ctx, false); return; }
			configureGx(br, entry, target);
			GxInvalidate = false;
			string name = side > 0 ? "A213LE" : "A213SE";
			double gxStop = exitPlan(side > 0, entry, structural, q, market(structural), name);
			if (double.IsNaN(gxStop)) { logSkip("plan-rejected", "side(" + side + ") GX exitPlan rejected the plan"); return; }
			if (side > 0) (entryOpen() ? m_le : null)?.Send(q);
			else (entryOpen() ? m_se : null)?.Send(q);
			m_sent = true;
			m_planStop = gxStop; m_planTrail = br == EA213BranchRule.Hold && HoldExit == EA213HoldExit.AvwapTrail;
			armed(name, br, side, entry, structural, gxStop, target, q, ctx);
		}

		// ---- GX (spec 23 section 5) ----

		private void configureGx(EA213BranchRule br, double entry, double target)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.T1Value = 0;
			if (br == EA213BranchRule.Fail)
			{
				GxConfig.TargetMode = ETargetMode.SingleTarget;
				GxConfig.FinalTargetUnit = ETriggerUnit.Points;
				GxConfig.FinalTargetValue = Math.Abs(target - entry);   // locked item 6: the prior VAH / VAL or the prior RTH close, as a points distance from the planned entry
			}
			else if (HoldExit == EA213HoldExit.AvwapTrail)
			{
				GxConfig.TargetMode = ETargetMode.None;                // the AVWAP trail exits through GxInvalidate (section 5)
				GxConfig.FinalTargetUnit = ETriggerUnit.RMultiple;
				GxConfig.FinalTargetValue = 0;
			}
			else
			{
				GxConfig.TargetMode = ETargetMode.SingleTarget;
				GxConfig.FinalTargetUnit = ETriggerUnit.RMultiple;
				GxConfig.FinalTargetValue = 1.0;                       // locked item 4: full exit at 1 R
			}
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = -1;   // the default flat-by (GX resolves -1 from the regular session: 15:55 ET, early-close aware); no overnight hold
			GxConfig.MaxHoldDays = 0;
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
			mkt.EntryStop = structural; mkt.SignalLow = Bars.Low[0]; mkt.SignalHigh = Bars.High[0];   // the signal Data1 bar
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);   // Data1 minutes: GX steps on every closed Data1 bar (flat-by cutoff, news window)
			return mkt;
		}

		// ---- position ----

		private void onFill(int pos)
		{
			m_inTrade = true;
			m_sent = false;
			m_side = pos > 0 ? +1 : -1;
			m_fill = StrategyInfo.AvgEntryPrice;
			m_frozenStop = m_planStop;
			m_oneR = _A213Rules.OneR(m_fill, m_frozenStop);   // I8: 1 R from the fill to the frozen stop
			m_trail = m_planTrail; m_trailFired = false;
			m_best = double.NaN; m_mfe = 0; m_mae = 0; m_netAtEntry = NetProfit;
		}

		private void track()
		{
			double hi = Bars.High[0], lo = Bars.Low[0];
			if (m_side > 0) { m_best = double.IsNaN(m_best) ? hi : Math.Max(m_best, hi); m_mfe = Math.Max(m_mfe, hi - m_fill); m_mae = Math.Max(m_mae, m_fill - lo); }
			else { m_best = double.IsNaN(m_best) ? lo : Math.Min(m_best, lo); m_mfe = Math.Max(m_mfe, m_fill - lo); m_mae = Math.Max(m_mae, hi - m_fill); }
		}

		/// <summary>Intra-bar step (5), HoldExit AvwapTrail only: after the trade has traded at or beyond +1 R from the fill, a Data1 close through AVWAP_open sets
		/// GxInvalidate = true; the next exitBar exits at market (GX reason INVALIDATE).</summary>
		private void trailCheck()
		{
			if (!m_trail || m_trailFired || GxInvalidate) return;
			if (!_A213Rules.OneRReached(m_side, m_fill, m_frozenStop, m_best)) return;
			double av = m_day.Avwap;
			if (!_A213Rules.TrailExit(m_side, Bars.Close[0], av)) return;
			GxInvalidate = true; m_trailFired = true;
			if (journalOn()) trace(ETraceLevel.Journal, ID + " TRAIL side(" + m_side + ") close(" + _A213Rules.Num(Bars.Close[0]) + ") through avwap(" + _A213Rules.Num(av) + ") after +1R(" + _A213Rules.Num(m_oneR) + ") from fill(" + _A213Rules.Num(m_fill) + "): GxInvalidate");
		}

		/// <summary>After exitBar: cache the GX position (not readable once flat).</summary>
		private void afterExitBar()
		{
			ExitPosition p = GxPosition;
			if (p == null) return;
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
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _A213Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") fillR$(" + _A213Rules.Num(rDollars) + ") pnl$(" + _A213Rules.Num(pnl) + ")");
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

		private void armed(string name, EA213BranchRule br, int side, double entry, double structural, double widened, double target, int q, Dictionary<string, string> ctx)
		{
			double shown = br == EA213BranchRule.Fail ? target : HoldExit == EA213HoldExit.OneR ? entry + side * Math.Abs(entry - widened) : double.NaN;
			ctx["target"] = _A213Rules.Num(shown);
			signal(side, entry, widened, ctx, true);
			if (!journalOn()) return;
			journalArm(name, entry, widened, shown, ctx);
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			trace(ETraceLevel.Journal, ID + " ARM " + name + " branch(" + Branch + ") side(" + side + ") entry(" + _A213Rules.Num(entry) + ") stop(" + _A213Rules.Num(structural) + ") widenedStop(" + _A213Rules.Num(widened) + ") target(" + _A213Rules.Num(shown)
				+ ") holdExit(" + (br == EA213BranchRule.Hold ? HoldExit.ToString() : "n/a") + ") qty(" + q + ") R$(" + _A213Rules.Num(q * Math.Abs(entry - widened) * bpv) + ") floorTicks(" + m_floorTicks + ")");
		}

		private void sizeZero(int side, double entry, double widened)
		{
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			logSkip("size-0", "side(" + side + ") entry(" + _A213Rules.Num(entry) + ") widenedStop(" + _A213Rules.Num(widened) + ") risk$/ct(" + _A213Rules.Num(Math.Abs(entry - widened) * bpv) + ") (see the SIZE line for the binding cap): the day is used");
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
			ensureFloor();   // the CFG line reports the floor; an unknown floor throws here, on the first closed bar
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " branch(" + Branch + ") side(" + Side + ") holdExit(" + HoldExit + ") gapMinAtr(" + _A213Rules.Num(GapMinAtrLong) + "/" + _A213Rules.Num(GapMinAtrShort)
				+ ") pullbackAtr(" + _A213Rules.Num(PullbackAtrLong) + "/" + _A213Rules.Num(PullbackAtrShort) + ") stopAtr(" + _A213Rules.Num(StopAtrLong) + "/" + _A213Rules.Num(StopAtrShort)
				+ ") holdCheck(" + HoldCheckHHMM.ToString("0000", CultureInfo.InvariantCulture) + ") failDeadline(" + FailDeadlineHHMM.ToString("0000", CultureInfo.InvariantCulture) + ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection
				+ ") session(flat-by 15:55 ET, cut-off " + NoEntryMinutesBeforeFlat + " min) newsExitMin(" + (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off") + ") sizing(" + SizingMode + " risk " + _A213Rules.Num(RiskPct)
				+ ") daily(Data" + DailyConfig.dataStream + ") family(" + PortfolioFamily + ")");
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
