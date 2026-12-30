// ## 1. Identity
// Catalogue ID: A2-27
// ID mapping: A2-27 -> _A2_27_BimodalVoidTraverse.Strategy.CS (class _A2_27_BimodalVoidTraverse).
// Name: A2-27 bimodal-profile void traverse
// Header version: 2
// Rules version: specs/strategies/42-a2-27-bimodal-void-traverse.md Rev 1.2 (locked 2026-12-28). Full-spec rebuild in place of the 2026-11-15 sandbox port.
// Study class: _A2_27_BimodalVoidTraverse
// File: sandbox/_A2_27_BimodalVoidTraverse.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/42-a2-27-bimodal-void-traverse.md Rev 1.2 (catalogue A2-27, Keller B2 Ch 10.4; sections 2.1-2.3).
// Taken from the source: the prior RTH session volume-weighted mixture (Data1 ring, BIC K = 2, both pi >= MinComponentPi 0.30, void depth >= MinVoidDepth 0.5, mu2 - mu1 >= MinSepAtr30 1.0 x ATR(14, 30m)), the edges E1 = mu1 + EdgeSigmaLong x sd1 and E2 = mu2 - EdgeSigmaShort x sd2 (E1 < E2), no trade when the RTH open is strictly inside (E1, E2), the origin (a complete RTH 5-minute close at or below E1 for longs, at or above E2 for shorts), acceptance (AcceptCloses consecutive complete RTH 5-minute closes strictly into the void, the signal only on the bar the count reaches exactly AcceptCloses with its ET close in [09:45, 14:30]), the market entry at the next 5-minute open, the stop mu1 - 1 tick (short mu2 + 1 tick) capped at 1.0 x ATR5 from the planned entry and widened once to the cost floor, T1 50% at the far edge and the final target at the far mu (single target at the far mu when the far edge is not beyond the entry), skip when the far mu is closer than 1.2 R on the widened stop, the 90-minute time stop, flat by 15:55 ET, and the short mirror.
// Research assumption: none beyond the locked spec. The port (own exit orders A227LX / A227SX, A227LS / A227SS, A227LT / A227ST, sendExits, FlatBy, Data2 5-minute and Data3 30-minute series, the missing opened-in-void filter, acceptance counted from any RTH bar with the clock tested only at the order, no T1, ETradeSide Side) is replaced by this rebuild; the file and class name are kept (spec 42 section 14 item 12).
//
// ## 3. Hypothesis
// Mechanism: when the prior session's profile is bimodal, the void between the two components is a velocity zone: once price is accepted out of one component into the void, it tends to travel across it to the far component's centre (Keller B2 Ch 10.4, catalogue A2-27). A hypothesis.
// Link: specs/strategies/42-a2-27-bimodal-void-traverse.md section 1. Kill: generic criteria, or no lift over the single-profile control (prior RTH VA edges and the VAH/VAL midpoint). Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: on the first closed Data1 bar of the trading day the prior RTH session is fitted; a bimodal setup stores mu1, sd1, mu2, sd2, E1 and E2. On the first complete RTH 5-minute bar, an RTH open strictly inside (E1, E2) ends the day (opened-in-void). Otherwise a complete RTH 5-minute close at or below E1 gives the long side an origin and resets its count; later closes strictly above E1 count up, and the bar on which the count reaches exactly AcceptCloses (2) with its ET close in [09:45, 14:30] is the signal bar. Short mirror from E2.
// Management: none by the host. GX holds the stop, T1 (50%), the final target, the 90-minute time stop and the flat-by exit; no break-even, no trail, no adds.
// Exit: GX stop A227LS / A227SS, T1 A227LT1 / A227ST1 (50% at E2 long, E1 short), final target A227LT / A227ST (mu2 long, mu1 short), time stop A227LX / A227SX after 90 minutes, flat by 15:55 ET (A227LF / A227SF); a news exit when NewsExitMinutes > 0.
// The host sends no exit order of its own; exitPlan is called in the same CalcBar as the entry Send, with the signal bar's close as the planned entry.
//
// ## 5. Timing
// Signal evaluated: closed bars only. CalcBar returns unless Bars.Status is EBarState.Close; the RTH 5-minute, 24-hour 5-minute and RTH 30-minute bars are built from closed Data1 bars by ET clock buckets and complete when the Data1 bar that ends the bucket closes.
// Order sent: market next bar A227LE / A227SE on the Data1 bar that completes the signal 5-minute bar.
// Can fill: the next Data1 bar's open, which is the next 5-minute open. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: one attempt per trading day, both sides together. Consumed when the entry is sent or by a size-0 / stop-beyond-entry / no-target / side-off skip on the signal bar. An event-blackout, news, roll-window or entry-cutoff block does not consume it; a later entry that day needs a fresh count (a close back at or beyond the origin edge).
// Same session after a stop: no.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; @NQ as replication; @CL / @GC for robustness. Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, AdvDataStream).
// Data1: @ES 1-minute, dxFeed continuous unadjusted, 24h Globex template (the prior RTH session ring bars for the mixture, the RTH 5-minute acceptance bars, the 24-hour 5-minute bars for ATR5, the RTH 30-minute bars for ATR(14, 30m)). Tests use data through 2024-12-31 only.
// Data2: @ES 1-day for ThreeCap ADV20; the research chart sets AdvDataStream = 2 (the input default stays 0 = not set). M-DAILY is not used (NeedsDaily stays false).
// Further series: Not applicable. The 5-minute and 30-minute bars are built from Data1 (spec 42 section 14 item 10).
// Warmup: a prior RTH session with at least 20 ring bars and a completed prior RTH Own profile; 14 complete RTH 30-minute bars for ATR(14, 30m); 14 closed 24-hour 5-minute bars for ATR5.
//
// ## 9. Entry and filters
// All of these must be true: a bimodal prior-session setup, the RTH open not strictly inside (E1, E2), an origin on the side, the count of consecutive complete RTH 5-minute closes into the void reaching exactly AcceptCloses, the signal bar's ET close in [09:45, 14:30], the day's attempt unused, no open position, the Side input allows the side, not a roll-window day (IsRollWindow(day) || rollOn(1)), no EventBlackout, not inside the NewsExitMinutes window, the entry cut-off open, a valid ATR5, a widened stop at least 1 tick beyond the planned entry, the far mu at least MinTargetR x R away, and a sizer q of at least 1.
// Skip when: warmup, prior-crosses-roll, not-bimodal, pi-low, void-shallow, too-close, no-void-gap, opened-in-void, outside-window (Verbose), roll-window, event-blackout, news, entry-cutoff, position-open, attempt-used, side-off, stop-beyond-entry, no-target, size-0, unfilled (rate-limited lines through logSkip).
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it (catalogue 2.1, early closes included).
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, entry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview section 7.8.1), or FixedContracts in the mechanics mode. Every entry order sends q; GX plans q lots.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a rate-limited size-0 line naming risk$ per contract, never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: A227LE / A227SE (market next bar), Contracts.UserSpecified with q in Send.
// Exit orders: GX only (prefix A227): A227LS / A227SS stop, A227LT1 / A227ST1 T1, A227LT / A227ST final target, A227LX / A227SX market exits, A227LF / A227SF flat-by.
// Fill assumption: next bar for a market order. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: GxMinutesToNews = minutesToNews() then exitBar on every closed Data1 bar. No break-even, no trail, no adds.
//
// ## 13. Exits
// Hard stop: long max(mu1 - 1 tick, planned entry - StopCapAtrLong x ATR5); short min(mu2 + 1 tick, planned entry + StopCapAtrShort x ATR5); then widened once to the stored cost floor; GX EntryProvided.
// Target: GX ScaleOutThenRunner: T1 at E2 (short E1), T1Unit Points = |T1 - planned entry|, T1ScalePct 0.5; final target at mu2 (short mu1), FinalTargetUnit Points. When T1 is not beyond the planned entry, SingleTarget at the far mu. A 1-lot q follows SingleLotMode ExitAtT1 (exits at T1 = E2, or at mu2 in the fallback).
// Time exit: GX TimeStopMinutes 90; flat by 15:55 ET (GxConfig.SessionExit = FlatBy, FlatByHHMM = -1, early close aware). No overnight hold.
// Invalidation: none after the fill. A market entry that did not fill drops the GX arm on the next bar (exitDisarm, unfilled); one that filled and was closed by GX on its fill bar is a completed trade.
//
// ## 14. Regimes
// Suitable: sessions after a bimodal prior session with a deep void, opening outside the void.
// Unsuitable: unimodal or trimodal prior sessions, shallow voids, opens inside the void, prior sessions across a roll splice, roll-window days, tier-1 news windows.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "A2").
// Engines enabled: G-P profile mixture (ProfileStats.enabled ring, SessionBars, _ProfileStats.Histogram / ProfileMixture / MixtureSeed), F-PROF (DevelopingSource Own, OwnProfileWindow Rth: PriorRthProfile for the roll check only), F-SESS (session stats rthOpen, tradingDayKey, RthValueEndEt, IsRollWindow, rollOn, rollResetOn, ResetBars), M-EVENT (T1 -2/+10), M-INSTR (cost floor, margin), embedded GX. M-DAILY, PriceAction, _DvpEngine and _TodNormaliser are not used.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10 (no flatten), ProfileStats.enabled = true, DevelopingSource = Own, OwnProfileWindow = Rth. They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; the mixture uses the completed prior RTH session only; built bars complete only on their closing Data1 bar.
// Repaint: Not applicable (closed bars only).
// Survivorship: Not applicable
// Rolls: no entry on a roll-window day (IsRollWindow(day) || rollOn(1)); a prior session across a splice gives no setup (prior-crosses-roll: prior.crossesRoll, profileCrossesRoll(prior), or a ring bar with rollBar / rollMixed); rollResetOn(1) is checked on every closed Data1 bar before any early return and clears the day's setup, origin and counts (roll-window). Continuous unadjusted data.
// Data quality: a no-RTH date is never the prior session; a 5-minute or 30-minute bar cut short by an early close or missing its end bar is not counted; a 5-minute true range whose previous 5-minute bar is not exactly 5 minutes earlier uses high - low. Not yet verified on a chart.
// Other: RTH bars are tested by their ET close time (strictly after 09:30, at or before the RTH value end), never IsRth(). Under the exact-count rule a pair completed before 09:45 does not signal, and later closes into the void do not signal until a close back at or beyond the origin edge resets the count.
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core is fixed; MinComponentPi, AcceptCloses and EdgeSigmaLong / EdgeSigmaShort are the catalogue sweep axes; the A2-33 gate, the void-speed event study and the single-profile control run offline and are not inputs.
//
// Input: Side
// Purpose: direction filter (spec 42 section 4 step 8).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly skips a short signal and ShortOnly a long one, each with a rate-limited side-off line; that skip uses the day's shared attempt.
// Interactions: the one attempt per day is shared by both sides.
// Fixed or research-tuned: fixed
//
// Input: AcceptCloses
// Purpose: the number of consecutive complete RTH 5-minute closes into the void needed for the signal (spec 42 section 4 step 4).
// Default: Two
// Units: enum EAcceptCloses { One, Two } (5-minute closes)
// Range: One, Two
// Effect: the signal is the bar on which the count reaches exactly 2 (Two) or 1 (One); a later consecutive close does not signal again.
// Interactions: the count starts after an origin close and resets on a close at or beyond the origin edge; the signal bar's ET close must be in [09:45, 14:30].
// Fixed or research-tuned: sweep axis {1, 2} (Cat. A2-27)
//
// Input: MinComponentPi
// Purpose: the minimum mixture weight of each component of the prior-session fit (spec 42 section 4 step 1).
// Default: 0.30
// Units: mixture weight pi_k (a fraction 0 to 1)
// Range: greater than 0 and at most 0.5. An invalid value logs an Error and throws ArgumentException.
// Effect: a setup needs both pi_k >= MinComponentPi (equal passes); otherwise pi-low.
// Interactions: the BIC K = 2 requirement (not-bimodal).
// Fixed or research-tuned: sweep axis {0.25, 0.30, 0.35} (Cat. A2-27)
//
// Input: MinVoidDepth
// Purpose: the minimum density dip between the two components (spec 42 section 4 step 1).
// Default: 0.5
// Units: void depth 1 - f(void) / min(f(mu_k), f(mu_k+1)) (a fraction 0 to 1)
// Range: greater than 0 and at most 1. An invalid value logs an Error and throws ArgumentException.
// Effect: a setup needs voidDepth[0] >= MinVoidDepth (equal passes); a NaN depth or no void fails (void-shallow).
// Interactions: MinComponentPi and MinSepAtr30.
// Fixed or research-tuned: fixed (Cat. A2-27)
//
// Input: MinSepAtr30
// Purpose: the minimum separation of the two component centres (spec 42 section 4 step 1).
// Default: 1.0
// Units: x ATR(14, 30m) (a multiple, not a percentage)
// Range: greater than 0. An invalid value logs an Error and throws ArgumentException.
// Effect: a setup needs mu2 - mu1 >= MinSepAtr30 x ATR(14, 30m) (equal passes); otherwise too-close. A NaN ATR(14, 30m) is warmup.
// Interactions: ATR(14, 30m) as of the prior session's last complete RTH 30-minute bar.
// Fixed or research-tuned: fixed (Cat. A2-27)
//
// Input: EdgeSigmaLong / EdgeSigmaShort
// Purpose: the component edges that bound the void (spec 42 section 4 step 1, section 14 item 2).
// Default: 1.0 / 1.0
// Units: x component standard deviation (a multiple, not a percentage)
// Range: greater than 0. An invalid value logs an Error and throws ArgumentException.
// Effect: E1 = mu1 + EdgeSigmaLong x sd1 (long origin edge and short T1); E2 = mu2 - EdgeSigmaShort x sd2 (short origin edge and long T1). E1 < E2 strictly, else no-void-gap.
// Interactions: the opened-in-void test uses (E1, E2).
// Fixed or research-tuned: sweep axis {0.5, 1.0} (Cat. A2-27)
//
// Input: StopCapAtrLong / StopCapAtrShort
// Purpose: the maximum stop distance from the planned entry (spec 42 section 5, section 14 item 6).
// Default: 1.0 / 1.0
// Units: x ATR5 (a multiple, not a percentage)
// Range: greater than 0. An invalid value logs an Error and throws ArgumentException.
// Effect: long stop = max(mu1 - 1 tick, planned entry - StopCapAtrLong x ATR5); short stop = min(mu2 + 1 tick, planned entry + StopCapAtrShort x ATR5). The cap only brings the stop closer.
// Interactions: ATR5 (24-hour 5-minute bars) as of the signal bar; the cost floor then widens a shorter stop.
// Fixed or research-tuned: fixed (Cat. A2-27)
//
// Input: MinTargetRLong / MinTargetRShort
// Purpose: the minimum reward to the far component centre (spec 42 section 5, section 14 item 7).
// Default: 1.2 / 1.2
// Units: R (multiples of the widened stop distance, not a percentage)
// Range: greater than 0. An invalid value logs an Error and throws ArgumentException.
// Effect: skip no-target when the far mu is closer than MinTargetR x R from the planned entry, measured on the widened stop (equal passes); the skip uses the day's attempt.
// Interactions: the stop cap and the cost floor change R.
// Fixed or research-tuned: fixed (Cat. A2-27)
//
// Input: TimeStopMinutes
// Purpose: the GX time stop after entry (spec 42 section 5, section 14 item 8).
// Default: 90
// Units: minutes
// Range: 0 to 390 (0 = off). An invalid value logs an Error and throws ArgumentException.
// Effect: GX exits TimeStopMinutes after the entry fill; the flat-by exit still applies.
// Interactions: flat by 15:55 ET.
// Fixed or research-tuned: fixed (Cat. A2-27)
//
// Input: NewsExitMinutes
// Purpose: the pre-release exit and entry window around tier-1 news (Prog 7.6).
// Default: 0 (off)
// Units: minutes
// Range: 0 to 120. An invalid value logs an Error and throws ArgumentException.
// Effect: above 0, GX exits NewsExitMinutes before a tier-1 release and entries are blocked while 0 < minutes to the release < NewsExitMinutes + Data1 bar minutes (news skip, which does not use the day's attempt).
// Interactions: the tier-1 EventBlackout (-2/+10) always blocks entries.
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: no new entry in the last N minutes before the date-aware flat-by cutoff (catalogue 2.1: no new entries after 15:30; flat by 15:55).
// Default: 25 minutes (owner 2026-11-22 22:50 CT).
// Units: minutes
// Range: 0 or more. 0 disables the window (the flat-by cutoff itself still blocks). A negative value logs an Error and throws ArgumentException.
// Effect: an entry order is not sent when its fill bar (the next bar) would end at or after the cutoff minus N minutes. An early close moves it (ES 13:10 ET flat: none from 12:45 ET). An entry-cutoff skip does not use the day's attempt.
// Interactions: the flat-by cutoff (GX FlatByHHMM -1, early-close aware).
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview section 7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset.
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1; AdvDataStream 0 or a Data index (the research chart sets 2, the daily series on Data2).
// Effect: sets the entry size. ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT); a 1-lot q with a scale exit follows SingleLotMode (ExitAtT1).
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-11-15 (kept for the 2026-12-28 rebuild). No result for this file has been read.
// catalogue-default: judge this file by its catalogue kill (generic criteria, or no lift over the single-profile control), catalogue section 2.3 and the A2 generic kill. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/A227Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified.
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
// journalArm name: A227LE / A227SE.
// logSignal tag: A2-27
// Skip / flatten lines: A2-27 CFG / SETUP / SIGNAL / ARM / EXIT, and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the CFG, SETUP and skip lines). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together, also rename the internal _A227Rules, _A227Five, _A227Atr5, _A227Atr30 and _A227Day.
// The worked example class was _Ex36BimodalVoidTraverse. No sandbox file derives from this class.
// IOG is disabled.
// The pure rules (_A227Rules, _A227Five, _A227Atr5, _A227Atr30, _A227Day) compile off-MC under A227_OFFMC for tests/A227Tests; the strategy class is behind #if !A227_OFFMC.
// When both sides reach their exact count on the same 5-minute bar, the side that Side allows is taken (long when Side is Both).
//
using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>A2-27 rules that do not touch MultiCharts (spec 42 sections 2-5a, 7, 8). tests/A227Tests compiles this file with A227_OFFMC.
	/// side is +1 for the long traverse (up from the lower component) and -1 for the short mirror (down from the upper component).</summary>
	internal static class _A227Rules
	{
		public const int AtrLength = 14, KMax = 3, MinSetupBars = 20, HistogramMode = 2;
		public const double T1Scale = 0.5;
		public static readonly TimeSpan RthOpen = new TimeSpan(9, 30, 0);
		public static readonly TimeSpan EntryStart = new TimeSpan(9, 45, 0), EntryEnd = new TimeSpan(14, 30, 0);
		public static readonly TimeSpan FiveMinutes = TimeSpan.FromMinutes(5), ThirtyMinutes = TimeSpan.FromMinutes(30);

		/// <summary>Section 2 (Batch 6 B1): a Data1 bar is an RTH value bar when its ET close is strictly after 09:30 and at or before the RTH value end
		/// (early-close aware); IsRth() is never used.</summary>
		public static bool IsRthClose(TimeSpan closeEt, TimeSpan rthEnd) { return closeEt > RthOpen && closeEt <= rthEnd; }

		/// <summary>The ET end of the clock bucket of bucketMinutes holding a Data1 bar with ET close etClose (a bar stamped on the boundary ends that bucket).</summary>
		public static DateTime BucketEnd(DateTime etClose, int bucketMinutes)
		{
			long span = TimeSpan.FromMinutes(bucketMinutes).Ticks;
			long rem = etClose.Ticks % span;
			return rem == 0 ? etClose : new DateTime(etClose.Ticks + (span - rem), etClose.Kind);
		}

		/// <summary>Section 2: a built bar counts as a complete RTH bar only when its ET start (end - length) is at or after 09:30 and its ET end is at or
		/// before the RTH value end, so a bar spanning 09:30 or cut short by an early close is not counted.</summary>
		public static bool CompleteRthBar(DateTime bucketEndEt, int bucketMinutes, TimeSpan rthEnd)
		{
			return bucketEndEt.TimeOfDay - TimeSpan.FromMinutes(bucketMinutes) >= RthOpen && bucketEndEt.TimeOfDay <= rthEnd && bucketEndEt.TimeOfDay > RthOpen;
		}

		/// <summary>Section 4 step 4: the signal bar's ET close in [09:45, 14:30].</summary>
		public static bool InEntryWindow(TimeSpan closeEt) { return closeEt >= EntryStart && closeEt <= EntryEnd; }

		/// <summary>Section 4 step 2: the RTH open strictly inside (E1, E2); an open exactly at E1 or E2 is not inside.</summary>
		public static bool OpenedInVoid(double rthOpen, double e1, double e2) { return rthOpen > 0 && e1 < rthOpen && rthOpen < e2; }

		/// <summary>Section 4 step 1: null when the prior-session fit is a valid bimodal setup, else the skip key. Comparisons are exact (a value equal to
		/// its floor passes); a NaN void depth or NaN separation fails.</summary>
		public static string SetupSkip(int k, double[] pi, double[] mu, double[] depth, double minPi, double minDepth, double minSep, double atr30)
		{
			if (k != 2 || pi == null || mu == null || pi.Length < 2 || mu.Length < 2) return "not-bimodal";
			if (!(pi[0] >= minPi) || !(pi[1] >= minPi)) return "pi-low";
			if (!(depth != null && depth.Length > 0 && depth[0] >= minDepth)) return "void-shallow";
			if (double.IsNaN(atr30)) return "warmup";
			if (!(mu[1] - mu[0] >= minSep * atr30)) return "too-close";
			return null;
		}

		public static double Edge1(double mu1, double sd1, double kLong) { return mu1 + kLong * sd1; }
		public static double Edge2(double mu2, double sd2, double kShort) { return mu2 - kShort * sd2; }

		/// <summary>Section 5 / 5a: long max(mu1 - 1 tick, entry - StopCapAtrLong x ATR5); short min(mu2 + 1 tick, entry + StopCapAtrShort x ATR5).
		/// The cap only brings the stop closer. NaN when ATR5 is not ready.</summary>
		public static double StructuralStop(int side, double entry, double muNear, double tick, double capAtr, double atr5)
		{
			if (double.IsNaN(atr5) || !(atr5 > 0)) return double.NaN;
			double structural = muNear - side * tick;
			double cap = entry - side * capAtr * atr5;
			return side > 0 ? Math.Max(structural, cap) : Math.Min(structural, cap);
		}

		/// <summary>Cost floor: a stop closer than floorDistance to the entry moves out to it; 0 (no cost row) leaves it unchanged.</summary>
		public static double Widen(int side, double entry, double stop, double floorDistance)
		{
			if (!(floorDistance > 0) || double.IsNaN(stop)) return stop;
			if (side * (entry - stop) < floorDistance) return entry - side * floorDistance;
			return stop;
		}

		/// <summary>Section 5: the widened stop must be at least 1 tick beyond the planned entry.</summary>
		public static bool StopOk(int side, double entry, double stop, double tick) { return !double.IsNaN(stop) && side * (entry - stop) >= tick - 1e-6 * tick; }   // GX spec rev 1.4 §4.14.4 item 4: tick-relative tolerance

		/// <summary>Section 5 (G8): true when T1 (the far edge) is beyond the planned entry (ScaleOutThenRunner); otherwise a single target at the far mu.</summary>
		public static bool ScalePlan(int side, double entry, double t1) { return side * (t1 - entry) > 0; }

		/// <summary>Section 5: skip no-target when the far mu is closer than minR x R from the planned entry (R on the widened stop); equal passes.</summary>
		public static bool TargetOk(int side, double entry, double farMu, double widenedStop, double minR)
		{
			double r = side * (entry - widenedStop);
			if (!(r > 0) || double.IsNaN(farMu)) return false;
			return side * (farMu - entry) >= minR * r - 1e-9;
		}

		public static bool SideBlocked(bool longOnly, bool shortOnly, int side) { return longOnly && side < 0 || shortOnly && side > 0; }

		/// <summary>Section 4 step 7: a skip that uses the day's attempt.</summary>
		public static bool ConsumesAttempt(string reason)
		{
			return reason == "size-0" || reason == "stop-beyond-entry" || reason == "no-target" || reason == "side-off";
		}

		/// <summary>Intra-bar step (2): a market entry sent on the previous bar, still flat after exitBar(): 1 = unfilled (GxArmed: disarm and log unfilled),
		/// 2 = filled and closed by GX on its fill bar (!GxArmed: a completed trade, no unfilled line), 0 = not applicable.</summary>
		public static int SentOutcome(bool sent, int pos, bool gxArmed)
		{
			if (!sent || pos != 0) return 0;
			return gxArmed ? 1 : 2;
		}

		public static List<string> InputProblems(double minPi, double minDepth, double minSep, double edgeL, double edgeS, double capL, double capS,
			double minRL, double minRS, int timeStopMinutes, int newsExitMinutes, int noEntryMinutesBeforeFlat)
		{
			var bad = new List<string>();
			if (!(minPi > 0 && minPi <= 0.5)) bad.Add("MinComponentPi must be > 0 and <= 0.5");
			if (!(minDepth > 0 && minDepth <= 1)) bad.Add("MinVoidDepth must be > 0 and <= 1");
			if (!(minSep > 0) || double.IsInfinity(minSep)) bad.Add("MinSepAtr30 must be > 0");
			if (!(edgeL > 0) || !(edgeS > 0) || double.IsInfinity(edgeL) || double.IsInfinity(edgeS)) bad.Add("EdgeSigmaLong / EdgeSigmaShort must be > 0");
			if (!(capL > 0) || !(capS > 0) || double.IsInfinity(capL) || double.IsInfinity(capS)) bad.Add("StopCapAtrLong / StopCapAtrShort must be > 0");
			if (!(minRL > 0) || !(minRS > 0) || double.IsInfinity(minRL) || double.IsInfinity(minRS)) bad.Add("MinTargetRLong / MinTargetRShort must be > 0");
			if (timeStopMinutes < 0 || timeStopMinutes > 390) bad.Add("TimeStopMinutes must be 0 to 390");
			if (newsExitMinutes < 0 || newsExitMinutes > 120) bad.Add("NewsExitMinutes must be 0 to 120");
			if (noEntryMinutesBeforeFlat < 0) bad.Add("NoEntryMinutesBeforeFlat must be 0 or more");
			return bad;
		}

		public static string Num(double v) { return double.IsNaN(v) ? "NaN" : v.ToString("0.####", CultureInfo.InvariantCulture); }
		public static string Hhmm(TimeSpan t) { return t.ToString(@"hh\:mm", CultureInfo.InvariantCulture); }
	}

	/// <summary>Complete RTH 5-minute bars built from closed RTH Data1 bars by ET clock buckets (spec 42 section 3). A bucket completes when the Data1 bar
	/// that ends it closes; a bucket whose end bar is missing, or that is cut short by an early close, is not emitted. Pure state.</summary>
	internal sealed class _A227Five
	{
		private DateTime m_bucketEnd = DateTime.MinValue;
		private double m_c;
		private bool m_open;

		public void Clear() { m_open = false; m_bucketEnd = DateTime.MinValue; }

		/// <summary>One closed RTH Data1 bar (ET stamp). Returns true when a complete RTH 5-minute bar closes on it; its close is in Close.</summary>
		public bool Add(DateTime etClose, double close, TimeSpan rthEndEt)
		{
			DateTime end = _A227Rules.BucketEnd(etClose, 5);
			if (!m_open || end != m_bucketEnd) { m_open = true; m_bucketEnd = end; }
			m_c = close;
			if (etClose != end) return false;
			m_open = false;
			return _A227Rules.CompleteRthBar(end, 5, rthEndEt);
		}

		public double Close { get { return m_c; } }
		public DateTime End { get { return m_bucketEnd; } }
	}

	/// <summary>ATR5 (spec 42 section 3, as PS-03 / SP-07): the simple mean of the last 14 closed 24-hour 5-minute true ranges built from closed Data1 bars
	/// (ET clock buckets, overnight bars included). A true range whose bar and the previous completed 5-minute bar are not exactly 5 minutes apart uses
	/// high - low (spec 26 I14). Pure state.</summary>
	internal sealed class _A227Atr5
	{
		private readonly List<double> m_tr = new List<double>();
		private double m_prevClose = double.NaN;
		private DateTime m_prevEnd = DateTime.MinValue, m_bucketEnd = DateTime.MinValue;
		private double m_h, m_l, m_c;
		private bool m_open;

		public int Count { get { return m_tr.Count; } }
		public void Clear() { m_tr.Clear(); m_prevClose = double.NaN; m_prevEnd = DateTime.MinValue; m_bucketEnd = DateTime.MinValue; m_open = false; }

		/// <summary>One closed Data1 bar (ET stamp), any session.</summary>
		public void Add(DateTime etClose, double high, double low, double close)
		{
			DateTime end = _A227Rules.BucketEnd(etClose, 5);
			if (m_open && end != m_bucketEnd) m_open = false;   // the previous bucket never saw its end bar: not a closed bar
			if (!m_open) { m_open = true; m_bucketEnd = end; m_h = high; m_l = low; }
			else { m_h = Math.Max(m_h, high); m_l = Math.Min(m_l, low); }
			m_c = close;
			if (etClose != end) return;
			bool contiguous = m_prevEnd != DateTime.MinValue && end - m_prevEnd == _A227Rules.FiveMinutes && !double.IsNaN(m_prevClose);
			double tr = contiguous ? Math.Max(m_h, m_prevClose) - Math.Min(m_l, m_prevClose) : m_h - m_l;
			m_tr.Add(tr);
			if (m_tr.Count > _A227Rules.AtrLength) m_tr.RemoveAt(0);
			m_prevClose = m_c; m_prevEnd = end; m_open = false;
		}

		public double Atr
		{
			get
			{
				if (m_tr.Count < _A227Rules.AtrLength) return double.NaN;
				double s = 0; for (int i = 0; i < m_tr.Count; i++) s += m_tr[i];
				return s / m_tr.Count;
			}
		}
	}

	/// <summary>ATR(14, 30m) for the separation test (spec 42 section 3, as spec 36 G7): the simple mean of the last 14 complete RTH 30-minute true ranges
	/// built from closed Data1 bars (ET buckets ending 10:00, 10:30, ..., 16:00). The first RTH 30-minute bar of a session uses the prior session's last
	/// complete RTH 30-minute close (overnight gap included); a bar cut short by an early close is excluded. AtrAtPriorEnd is the value as of the prior
	/// session's last complete RTH 30-minute bar, snapshotted when the next trading day starts. Pure state.</summary>
	internal sealed class _A227Atr30
	{
		private readonly List<double> m_tr = new List<double>();
		private double m_prevClose = double.NaN;
		private DateTime m_bucketEnd = DateTime.MinValue;
		private double m_h, m_l, m_c;
		private bool m_open;

		public int Count { get { return m_tr.Count; } }
		public double AtrAtPriorEnd { get; private set; }

		public _A227Atr30() { AtrAtPriorEnd = double.NaN; }

		public void Clear() { m_tr.Clear(); m_prevClose = double.NaN; m_open = false; m_bucketEnd = DateTime.MinValue; AtrAtPriorEnd = double.NaN; }

		/// <summary>The new trading day starts: snapshot the ATR as of the prior session's last complete bar and drop an unfinished bucket.</summary>
		public void EndSession() { AtrAtPriorEnd = Atr; m_open = false; }

		/// <summary>One closed RTH Data1 bar (ET stamp).</summary>
		public void Add(DateTime etClose, double high, double low, double close, TimeSpan rthEndEt)
		{
			DateTime end = _A227Rules.BucketEnd(etClose, 30);
			if (m_open && end != m_bucketEnd) m_open = false;
			if (!m_open) { m_open = true; m_bucketEnd = end; m_h = high; m_l = low; }
			else { m_h = Math.Max(m_h, high); m_l = Math.Min(m_l, low); }
			m_c = close;
			if (etClose != end) return;
			m_open = false;
			if (!_A227Rules.CompleteRthBar(end, 30, rthEndEt)) return;
			double tr = double.IsNaN(m_prevClose) ? m_h - m_l : Math.Max(m_h, m_prevClose) - Math.Min(m_l, m_prevClose);
			m_tr.Add(tr);
			if (m_tr.Count > _A227Rules.AtrLength) m_tr.RemoveAt(0);
			m_prevClose = m_c;
		}

		public double Atr
		{
			get
			{
				if (m_tr.Count < _A227Rules.AtrLength) return double.NaN;
				double s = 0; for (int i = 0; i < m_tr.Count; i++) s += m_tr[i];
				return s / m_tr.Count;
			}
		}
	}

	/// <summary>The A2-27 day record (spec 42 section 4): the prior-session setup, the opened-in-void test, the origins, the consecutive acceptance counts
	/// and the one attempt per day. Pure state.</summary>
	internal sealed class _A227Day
	{
		public DateTime Day { get; private set; }
		public bool Used { get; private set; }
		public bool SetupOk { get; private set; }
		/// <summary>The setup skip key when there is no setup (null when SetupOk).</summary>
		public string SetupSkip { get; private set; }
		public double Mu1 { get; private set; }
		public double Mu2 { get; private set; }
		public double E1 { get; private set; }
		public double E2 { get; private set; }
		public bool OpenChecked { get; private set; }
		public bool OpenedInVoid { get; private set; }
		public bool OriginLong { get; private set; }
		public bool OriginShort { get; private set; }
		public int Up { get; private set; }
		public int Dn { get; private set; }

		public _A227Day() { Reset(); }

		public void Reset()
		{
			Day = DateTime.MinValue;
			ClearDay();
		}

		private void ClearDay()
		{
			Used = false; SetupOk = false; SetupSkip = "warmup";
			Mu1 = Mu2 = E1 = E2 = double.NaN;
			OpenChecked = false; OpenedInVoid = false;
			OriginLong = OriginShort = false; Up = Dn = 0;
		}

		/// <summary>Step 1: a new trading day clears the attempt, the setup, the origin and the counts; returns true on the change.</summary>
		public bool Roll(DateTime day)
		{
			if (day == Day) return false;
			ClearDay(); Day = day;
			return true;
		}

		public void SetSetup(double mu1, double mu2, double e1, double e2) { Mu1 = mu1; Mu2 = mu2; E1 = e1; E2 = e2; SetupOk = true; SetupSkip = null; }
		public void NoSetup(string skip) { SetupOk = false; SetupSkip = skip; }

		/// <summary>rollResetOn(1): the day's setup, origin and counts are cleared (the attempt flag stays as it is).</summary>
		public void ClearSetup()
		{
			SetupOk = false; SetupSkip = "roll-window";
			OpenChecked = false; OpenedInVoid = false;
			OriginLong = OriginShort = false; Up = Dn = 0;
		}

		/// <summary>Steps 2-4 on one complete RTH 5-minute bar (close c, ET close closeEt). need = AcceptCloses (1 or 2). Returns the signal side
		/// (+1 / -1) only on the bar where a count reaches exactly need inside [09:45, 14:30]; 0 otherwise. outsideExact is set when a count reaches
		/// exactly need outside the window; openedNow is set when this bar is the first complete RTH 5-minute bar and the RTH open is strictly inside the void.</summary>
		public int FiveMinuteClose(TimeSpan closeEt, double c, int need, double rthOpen, bool longOnly, bool shortOnly, out bool outsideExact, out bool openedNow)
		{
			outsideExact = false; openedNow = false;
			if (!SetupOk) return 0;
			if (!OpenChecked)
			{
				OpenChecked = true;
				if (_A227Rules.OpenedInVoid(rthOpen, E1, E2)) { OpenedInVoid = true; openedNow = true; return 0; }
			}
			if (OpenedInVoid) return 0;

			bool longExact = false, shortExact = false, longOutside = false, shortOutside = false;
			bool inWindow = _A227Rules.InEntryWindow(closeEt);
			// Long: origin on c <= E1 (resets the count); later c > E1 counts up.
			if (c <= E1) { OriginLong = true; Up = 0; }
			else if (OriginLong)
			{
				Up++;
				if (Up == need) { if (inWindow) longExact = true; else longOutside = true; }
			}
			// Short mirror: origin on c >= E2; later c < E2 counts down.
			if (c >= E2) { OriginShort = true; Dn = 0; }
			else if (OriginShort)
			{
				Dn++;
				if (Dn == need) { if (inWindow) shortExact = true; else shortOutside = true; }
			}
			outsideExact = longOutside || shortOutside;
			if (longExact && shortExact) return shortOnly && !longOnly ? -1 : +1;   // both on one bar: the side Side allows (long when Both)
			if (longExact) return +1;
			if (shortExact) return -1;
			return 0;
		}

		public void Spend() { Used = true; }
	}
}

#if !A227_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;
	using System;
	using System.Collections.Generic;
	using System.Globalization;
	[IOGMode(IOGMode.Disabled)]
	public class _A2_27_BimodalVoidTraverse : _VolumeProfileFuturesBase
	{
		// Spec 42 section 8.1: typed nested enums.
		public enum ESide { Both, LongOnly, ShortOnly }   // default Both
		public enum EAcceptCloses { One, Two }            // default Two

		private const string ID = "A2-27";
		private const string RulesVersion = "spec42-rev1.2";

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public ESide Side { get; set; }
		[Input] public EAcceptCloses AcceptCloses { get; set; }
		[Input] public double MinComponentPi { get; set; }
		[Input] public double MinVoidDepth { get; set; }
		[Input] public double MinSepAtr30 { get; set; }
		[Input] public double EdgeSigmaLong { get; set; }
		[Input] public double EdgeSigmaShort { get; set; }
		[Input] public double StopCapAtrLong { get; set; }
		[Input] public double StopCapAtrShort { get; set; }
		[Input] public double MinTargetRLong { get; set; }
		[Input] public double MinTargetRShort { get; set; }
		[Input] public int TimeStopMinutes { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		public _A2_27_BimodalVoidTraverse(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Side = ESide.Both; AcceptCloses = EAcceptCloses.Two;
			MinComponentPi = 0.30; MinVoidDepth = 0.5; MinSepAtr30 = 1.0;
			EdgeSigmaLong = 1.0; EdgeSigmaShort = 1.0;
			StopCapAtrLong = 1.0; StopCapAtrShort = 1.0;
			MinTargetRLong = 1.2; MinTargetRShort = 1.2;
			TimeStopMinutes = 90; NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "A2"; } }

		private IOrderMarket m_le, m_se;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_cfgLogged, m_floorResolved;
		private int m_floorTicks;
		private readonly _A227Five m_five = new _A227Five();
		private readonly _A227Atr5 m_atr5 = new _A227Atr5();
		private readonly _A227Atr30 m_atr30 = new _A227Atr30();
		private readonly _A227Day m_st = new _A227Day();

		// A market entry was sent on the previous bar (the sent check after exitBar).
		private bool m_sent;

		// Trade state.
		private bool m_inTrade;
		private int m_side, m_tradeQty;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR, m_target;

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			ProfileStats.enabled = true;
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   // PriorRthProfile() for the roll check only (spec 42 section 3)
			GxOrderPrefix = "A227"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650)
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A227LE", EOrderAction.Buy));
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A227SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   // re-applied before base.StartCalc
			ProfileStats.enabled = true;
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _A227Rules.InputProblems(MinComponentPi, MinVoidDepth, MinSepAtr30, EdgeSigmaLong, EdgeSigmaShort, StopCapAtrLong, StopCapAtrShort,
				MinTargetRLong, MinTargetRShort, TimeStopMinutes, NewsExitMinutes, NoEntryMinutesBeforeFlat);
			if (!Enum.IsDefined(typeof(ESide), Side)) bad.Add("Side is not a defined ESide");
			if (!Enum.IsDefined(typeof(EAcceptCloses), AcceptCloses)) bad.Add("AcceptCloses is not a defined EAcceptCloses");
			if (bad.Count > 0)
			{
				trace(ETraceLevel.Error, ID + " Error: invalid inputs: " + string.Join("; ", bad.ToArray()));
				throw new ArgumentException("_A2_27_BimodalVoidTraverse: invalid inputs: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false;
			m_five.Clear(); m_atr5.Clear(); m_atr30.Clear(); m_st.Reset();
			m_sent = false;
			resetTrade();
		}

		private void resetTrade()
		{
			m_inTrade = false; m_side = 0; m_tradeQty = 0;
			m_fill = 0; m_mfe = 0; m_mae = 0; m_oneR = 0; m_target = double.NaN;
		}

		// Coder 2026-11-22 (Analyst native retest of #152: entries filled after the flat-by cutoff): no entry order is sent on or after
		// the cutoff bar (session end minus 5 minutes, early-close aware) until 18:00 ET; an order sent on that bar would fill after the cutoff.
		// Coder 2026-11-22 (owner 22:50 CT): catalogue 2.1 "no new entries after 15:30" as the NoEntryMinutesBeforeFlat input (default 25; 0 = off).
		private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }   // #146 date-aware cutoff

		/// <summary>Intra-bar order (spec 42 section 4): (00) rollResetOn(1) on every closed Data1 bar before any early return; (0) day reset and the setup
		/// fit, before exitBar(); (1) GxMinutesToNews, exitBar(); (2) the sent-entry check after exitBar(); (3) the built bars; (4) origin, acceptance, signal.</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();
			DateTime day = tradingDayKey(Bars.Time[0]);
			DateTime etClose = ToEastern(Bars.Time[0]);
			TimeSpan et = etClose.TimeOfDay;
			TimeSpan rthEnd = RthValueEndEt(day);
			bool rth = _A227Rules.IsRthClose(et, rthEnd);

			// (00) roll reset, before any early return
			bool rollReset = rollResetOn(1);

			// (0) day reset and setup fit
			if (m_st.Roll(day))
			{
				m_five.Clear(); m_atr30.EndSession();
				if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
				m_sent = false;
				fitSetup(day);
			}
			if (rollReset && m_st.SetupOk)
			{
				m_st.ClearSetup();
				logSkip("roll-window", "day " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ": rollResetOn(1) at " + _A227Rules.Hhmm(et) + " ET clears the day's setup, origin and counts");
			}
			else if (rollReset) m_st.ClearSetup();

			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos);
			if (pos != 0) track();

			// (1) news minutes, exitBar
			GxMinutesToNews = minutesToNews();
			exitBar();
			if (pos != 0) afterExitBar();
			else if (m_inTrade) onFlat();

			// (2) sent-entry check after exitBar(): flat with m_sent = unfilled (GxArmed) or filled and closed on the fill bar (!GxArmed)
			if (m_sent)
			{
				int outcome = _A227Rules.SentOutcome(m_sent, pos, GxArmed);
				m_sent = false;   // a position open on the fill bar also clears m_sent
				if (outcome == 1) { exitDisarm(); logSkip("unfilled", "the market entry sent on the previous bar did not fill: GX arm dropped (the day stays used)"); }
				// outcome 2: filled and closed by GX on its fill bar: a completed trade (GX FILLBAR-STOP line), not unfilled; the attempt stays used
			}

			// (3) built bars: 24-hour 5-minute (ATR5), RTH 30-minute (ATR(14, 30m)), complete RTH 5-minute (acceptance)
			m_atr5.Add(etClose, Bars.High[0], Bars.Low[0], Bars.Close[0]);
			bool five = false;
			if (rth)
			{
				m_atr30.Add(etClose, Bars.High[0], Bars.Low[0], Bars.Close[0], rthEnd);
				five = m_five.Add(etClose, Bars.Close[0], rthEnd);
			}

			// (4) origin, acceptance and the signal
			if (five) signalBar(day, m_five.End.TimeOfDay, m_five.Close);
		}

		/// <summary>Section 4 step 1: fit the prior RTH session on the first closed Data1 bar of the new trading day.</summary>
		private void fitSetup(DateTime day)
		{
			string d = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
			DateTime prev = priorTradingDay(day);
			if (prev == DateTime.MinValue) { m_st.NoSetup("warmup"); logSkip("warmup", "day " + d + ": no prior RTH session in the Data1 ring"); return; }
			List<RingBar> bars = SessionBars(prev, true);
			double tick = tickSize();
			double[] px, vol;
			if (bars.Count < _A227Rules.MinSetupBars || !_ProfileStats.Histogram(bars, null, tick, _A227Rules.HistogramMode, out px, out vol))
			{ m_st.NoSetup("warmup"); logSkip("warmup", "day " + d + ": prior session " + prev.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " has " + bars.Count + " RTH ring bars (20 needed) or the histogram failed"); return; }
			VpExtra prior = PriorRthProfile();
			if (prior == null) { m_st.NoSetup("warmup"); logSkip("warmup", "day " + d + ": no completed prior RTH Own profile"); return; }
			bool ringRoll = false;
			for (int i = 0; i < bars.Count; i++) if (bars[i].rollBar || bars[i].rollMixed) { ringRoll = true; break; }
			if (prior.crossesRoll || profileCrossesRoll(prior) || ringRoll)
			{ m_st.NoSetup("prior-crosses-roll"); logSkip("prior-crosses-roll", "day " + d + ": the prior session " + prev.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " spans a roll splice: no setup today"); return; }
			double atr30 = m_atr30.AtrAtPriorEnd;
			ProfileMixtureResult m = _ProfileStats.ProfileMixture(px, vol, _A227Rules.KMax, _ProfileStats.MixtureSeed(prev), EGmmNeff.Bars, bars.Count, tick);
			if (journalOn() && m != null) trace(ETraceLevel.Journal, m.Journal(prev));
			if (m == null) { m_st.NoSetup("warmup"); logSkip("warmup", "day " + d + ": the mixture fit returned nothing"); return; }
			string skip = _A227Rules.SetupSkip(m.K, m.pi, m.mu, m.voidDepth, MinComponentPi, MinVoidDepth, MinSepAtr30, atr30);
			double e1 = double.NaN, e2 = double.NaN;
			if (skip == null)
			{
				e1 = _A227Rules.Edge1(m.mu[0], m.sd[0], EdgeSigmaLong);
				e2 = _A227Rules.Edge2(m.mu[1], m.sd[1], EdgeSigmaShort);
				if (!(e1 < e2)) skip = "no-void-gap";
			}
			if (traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, ID + " SETUP day(" + d + ") prev(" + prev.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ") K(" + m.K + ") pi(" + Join(m.pi) + ") mu(" + Join(m.mu) + ") sd(" + Join(m.sd)
					+ ") depth(" + (m.voidDepth != null && m.voidDepth.Length > 0 ? _A227Rules.Num(m.voidDepth[0]) : "NaN") + ") sep(" + (m.mu != null && m.mu.Length > 1 ? _A227Rules.Num(m.mu[1] - m.mu[0]) : "NaN")
					+ ") atr30(" + _A227Rules.Num(atr30) + ") e1(" + _A227Rules.Num(e1) + ") e2(" + _A227Rules.Num(e2) + ") setup(" + (skip == null ? "yes" : skip) + ")");
			if (skip != null) { m_st.NoSetup(skip); logSkip(skip, "day " + d + ": prior-session setup failed (" + skip + "), K " + m.K + ", atr30 " + _A227Rules.Num(atr30)); return; }
			m_st.SetSetup(m.mu[0], m.mu[1], e1, e2);
		}
		private static string Join(double[] a)
		{
			if (a == null) return "";
			var s = new string[a.Length];
			for (int i = 0; i < a.Length; i++) s[i] = _A227Rules.Num(a[i]);
			return string.Join(",", s);
		}

		/// <summary>Section 3: the most recent ring trading day strictly before today that has RTH bars (a no-RTH date is skipped).</summary>
		private DateTime priorTradingDay(DateTime day)
		{
			_BarRing r = Ring(1);
			if (r == null) return DateTime.MinValue;
			DateTime seen = DateTime.MinValue;
			for (int ago = 0; ago < r.Count; ago++)
			{
				RingBar rb = r.AgoOrNaN(ago);
				if (rb.tradingDay == DateTime.MinValue || rb.tradingDay >= day || rb.tradingDay == seen) continue;
				seen = rb.tradingDay;
				if (SessionBars(seen, true).Count > 0) return seen;
			}
			return DateTime.MinValue;
		}

		private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }

		// ---- signal and entry (spec 42 sections 4, 5, 5a) ----

		private void signalBar(DateTime day, TimeSpan et5, double c5)
		{
			if (!m_st.SetupOk) return;
			SessionStats s = Session;
			double rthOpen = s != null ? s.rthOpen : 0;
			bool outside, openedNow;
			int need = AcceptCloses == EAcceptCloses.One ? 1 : 2;
			int side = m_st.FiveMinuteClose(et5, c5, need, rthOpen, Side == ESide.LongOnly, Side == ESide.ShortOnly, out outside, out openedNow);
			string d = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
			if (openedNow) { logSkip("opened-in-void", "day " + d + ": RTH open " + _A227Rules.Num(rthOpen) + " is strictly inside (" + _A227Rules.Num(m_st.E1) + ", " + _A227Rules.Num(m_st.E2) + "): no trade today on either side"); return; }
			string at = "c5(" + _A227Rules.Num(c5) + ") at " + _A227Rules.Hhmm(et5) + " ET";
			if (outside) logSkip(ETraceLevel.Verbose, "outside-window", at + ": the acceptance count reached exactly " + need + " outside [09:45, 14:30] ET: no signal until a close back at or beyond the origin edge");
			if (side == 0) return;
			at = "side(" + side + ") " + at;
			if (traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, ID + " SIGNAL side(" + side + ") time(" + _A227Rules.Hhmm(et5) + ") close(" + _A227Rules.Num(c5) + ") edge(" + _A227Rules.Num(side > 0 ? m_st.E1 : m_st.E2) + ") count(" + need + ")");

			if (StrategyInfo.MarketPosition != 0) { logSkip("position-open", at + ": a position is open, no entry"); return; }
			if (m_st.Used) { logSkip("attempt-used", at + ": the day's attempt was already used (one attempt per day, both sides together)"); return; }
			if (rollDay(day)) { logSkip("roll-window", at + ": trading day " + d + " is a roll-window day: the day's attempt is kept"); return; }
			if (EventBlackout) { logSkip("event-blackout", at + ": tier-1 blackout -2/+10: the day's attempt is kept"); return; }
			if (newsWindow()) { logSkip("news", at + ": minutesTo(" + _A227Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + "): the day's attempt is kept"); return; }
			if (!entryOpen()) { logSkip("entry-cutoff", at + ": at or after the entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + "): the day's attempt is kept"); return; }
			if (_A227Rules.SideBlocked(Side == ESide.LongOnly, Side == ESide.ShortOnly, side)) { m_st.Spend(); logSkip("side-off", at + ": Side(" + Side + ") blocks this side: the day is used"); return; }

			double tick = orderTick();
			double entry = c5;
			double atr5 = m_atr5.Atr;
			if (double.IsNaN(atr5)) { logSkip("warmup", at + ": ATR5 not available (" + m_atr5.Count + " closed 24-hour 5-minute bars, 14 needed)"); return; }
			double structural = roundPx(EPriceRole.Stop, side > 0, _A227Rules.StructuralStop(side, entry, side > 0 ? m_st.Mu1 : m_st.Mu2, tick, side > 0 ? StopCapAtrLong : StopCapAtrShort, atr5));   // GX spec rev 1.4 §4.14.4 step 2: the structural stop away from the entry
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, side > 0, _A227Rules.Widen(side, entry, structural, m_floorTicks * tick));   // GX spec rev 1.4 §4.14.4 step 3: the widened stop re-rounded
			if (!_A227Rules.StopOk(side, entry, structural, tick) || !_A227Rules.StopOk(side, entry, widened, tick)) { double bpvS = 0; try { bpvS = Bars.Info.BigPointValue; } catch (Exception) { } m_st.Spend(); logSkip("stop-beyond-entry", at + ": structural stop " + _A227Rules.Num(structural) + " or widened stop " + _A227Rules.Num(widened) + " is not at least 1 tick beyond the planned entry " + _A227Rules.Num(entry) + ((!(double.IsNaN(widened) || double.IsInfinity(widened)) && side * (entry - widened) > 0) ? " risk$/ct(" + _A227Rules.Num(Math.Abs(entry - widened) * bpvS) + ")" : (!(double.IsNaN(structural) || double.IsInfinity(structural)) && side * (entry - structural) > 0) ? " risk$/ct(" + _A227Rules.Num(Math.Abs(entry - structural) * bpvS) + ")" : (double.IsNaN(widened) || double.IsInfinity(widened)) && (double.IsNaN(structural) || double.IsInfinity(structural)) ? " risk$/ct(n/a: no stop)" : " risk$/ct(n/a: stop on the wrong side of the entry)") + ": the day is used"); return; }   // GX spec rev 1.4 §4.14.4 step 4: StopOk on the rounded structural and the rounded widened stop before proposeSize
			double t1 = roundPx(EPriceRole.Target, side > 0, side > 0 ? m_st.E2 : m_st.E1);   // GX spec rev 1.4 §4.14.4 step 5: both targets away from the entry
			double target = roundPx(EPriceRole.Target, side > 0, side > 0 ? m_st.Mu2 : m_st.Mu1);
			double minR = side > 0 ? MinTargetRLong : MinTargetRShort;
			if (!_A227Rules.TargetOk(side, entry, target, widened, minR))
			{ m_st.Spend(); logSkip("no-target", at + ": far mu " + _A227Rules.Num(target) + " is closer than " + _A227Rules.Num(minR) + " R from the planned entry " + _A227Rules.Num(entry) + " (R " + _A227Rules.Num(side * (entry - widened)) + " on the widened stop): the day is used"); return; }
			bool scale = _A227Rules.ScalePlan(side, entry, t1);
			string plan = scale ? "scale" : "single";
			int q = proposeSize(side, entry, structural, widened);
			if (q < 1)
			{
				m_st.Spend();
				double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
				logSkip("size-0", at + ": entry(" + _A227Rules.Num(entry) + ") widenedStop(" + _A227Rules.Num(widened) + ") risk$/ct(" + _A227Rules.Num(Math.Abs(entry - widened) * bpv) + ") RiskPct(" + _A227Rules.Num(RiskPct) + ") (see the SIZE line for the binding cap): the day is used");
				return;
			}
			configureGx(entry, t1, target, scale);
			ExitMarket mkt = market(structural);
			string name = side > 0 ? "A227LE" : "A227SE";
			double gxStop = exitPlan(side > 0, entry, structural, q, mkt, name);
			if (double.IsNaN(gxStop)) { if (GxArmed) exitDisarm(); m_st.Spend(); logSkip("stop-beyond-entry", at + ": GX exitPlan rejected the plan: the day is used"); return; }
			if (side > 0) (entryOpen() ? m_le : null)?.Send(q);
			else (entryOpen() ? m_se : null)?.Send(q);
			m_st.Spend();
			m_sent = true;
			m_target = target;
			var ctx = new Dictionary<string, string> { { "mu1", _A227Rules.Num(m_st.Mu1) }, { "mu2", _A227Rules.Num(m_st.Mu2) }, { "e1", _A227Rules.Num(m_st.E1) }, { "e2", _A227Rules.Num(m_st.E2) },
				{ "atr5", _A227Rules.Num(atr5) }, { "t1", _A227Rules.Num(scale ? t1 : double.NaN) }, { "target", _A227Rules.Num(target) }, { "plan", plan }, { "close5", _A227Rules.Hhmm(et5) } };
			logSignal(ID, side, entry, gxStop, ctx, true);
			if (journalOn())
			{
				journalArm(name, entry, gxStop, target, ctx);
				trace(ETraceLevel.Journal, ID + " ARM " + name + " side(" + side + ") entry(" + _A227Rules.Num(entry) + ") stop(" + _A227Rules.Num(structural) + ") widenedStop(" + _A227Rules.Num(gxStop) + ") t1(" + _A227Rules.Num(t1)
					+ ") target(" + _A227Rules.Num(target) + ") plan(" + plan + ") q(" + q + ") floorTicks(" + m_floorTicks + ")");
			}
		}

		// ---- GX (spec 42 section 5) ----

		private void configureGx(double entry, double t1, double target, bool scale)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = scale ? ETargetMode.ScaleOutThenRunner : ETargetMode.SingleTarget;
			GxConfig.T1Unit = ETriggerUnit.Points;
			GxConfig.T1Value = scale ? Math.Abs(t1 - entry) : 0;
			GxConfig.T1ScalePct = _A227Rules.T1Scale;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			GxConfig.FinalTargetValue = Math.Abs(target - entry);
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = -1;   // 15:55 ET, early-close aware
			GxConfig.MaxHoldDays = 0;
			GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = TimeStopMinutes;
			GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;
			GxConfig.NewsExitMinutes = NewsExitMinutes;
		}

		private ExitMarket market(double structural)
		{
			ExitMarket mkt = new ExitMarket();
			mkt.Tick = orderTick(); mkt.FloorTicks = m_floorTicks;
			try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			mkt.EntryStop = structural;
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);   // Data1 minutes
			return mkt;
		}

		// ---- position ----

		private void onFill(int pos)
		{
			m_inTrade = true;
			m_sent = false;
			m_side = pos > 0 ? +1 : -1;
			m_fill = StrategyInfo.AvgEntryPrice;
			m_mfe = 0; m_mae = 0; m_netAtEntry = NetProfit;
		}

		private void track()
		{
			double hi = Bars.High[0], lo = Bars.Low[0];
			if (m_side > 0) { m_mfe = Math.Max(m_mfe, hi - m_fill); m_mae = Math.Max(m_mae, m_fill - lo); }
			else { m_mfe = Math.Max(m_mfe, m_fill - lo); m_mae = Math.Max(m_mae, hi - m_fill); }
		}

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
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _A227Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") target(" + _A227Rules.Num(m_target) + ") pnl$(" + _A227Rules.Num(pnl) + ")");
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

		// ---- helpers ----

		/// <summary>optionalCostFloor(1) (Ettienne 2026-12-20, all signals): a symbol with no cost row logs one startup Warning and gets no floor (0: the stop
		/// is not widened). Resolved once per run (reset in resetRun).</summary>
		private void ensureFloor()
		{
			if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }
		}

		private void logCfg()
		{
			m_cfgLogged = true;
			ensureFloor();
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") AcceptCloses(" + AcceptCloses + ") MinComponentPi(" + _A227Rules.Num(MinComponentPi) + ") MinVoidDepth(" + _A227Rules.Num(MinVoidDepth)
				+ ") MinSepAtr30(" + _A227Rules.Num(MinSepAtr30) + ") EdgeSigma(" + _A227Rules.Num(EdgeSigmaLong) + "/" + _A227Rules.Num(EdgeSigmaShort) + ") stopCapAtr(" + _A227Rules.Num(StopCapAtrLong) + "/" + _A227Rules.Num(StopCapAtrShort)
				+ ") minTargetR(" + _A227Rules.Num(MinTargetRLong) + "/" + _A227Rules.Num(MinTargetRShort) + ") timeStopMin(" + TimeStopMinutes + ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ")"
				+ " session(entries 09:45-14:30 ET, flat-by 15:55 ET, cut-off " + NoEntryMinutesBeforeFlat + " min) newsExitMin(" + (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off")
				+ ") sizing(" + SizingMode + " risk " + _A227Rules.Num(RiskPct) + ") family(" + PortfolioFamily + ")");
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

		/// <summary>Bar minutes of a stream (private per strategy, as PS-19:798): 1 for a non-minute or unreadable resolution.</summary>
		private int barMinutes(int ds)
		{
			try { Resolution r = BarsOfData(ds).Info.Resolution; if (r.Type == EResolution.Minute && r.Size > 0) return (int)r.Size; } catch (Exception) { }
			return 1;
		}
	}
}
#endif
