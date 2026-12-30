// ## 1. Identity
// Catalogue ID: A2-30
// ID mapping: A2-30 -> _A2_30_RisingEntropy.Strategy.CS (class _A2_30_RisingEntropy).
// Name: A2-30 rising-entropy balance break (leading signal)
// Header version: 2
// Rules version: specs/strategies/36-a2-30-rising-entropy-balance-break.md Rev 1.2 (locked 2026-12-28). Full-spec rebuild in place of the 2026-11-15 sandbox port.
// Study class: _A2_30_RisingEntropy
// File: sandbox/_A2_30_RisingEntropy.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/36-a2-30-rising-entropy-balance-break.md Rev 1.2 (catalogue A2-30, Keller B2 Ch 10.3; sections 2.1-2.3).
// Taken from the source: the two-session balance (prior two RTH sessions' combined range <= BalanceAtrMult 1.2 x ATR(14, daily), price strictly inside at 10:30 ET), the rolling 30-minute H_norm of today's RTH profile sampled every 5 minutes, H_slope = the change from the sample 15 minutes earlier, the alert when H_slope > its 90th percentile over the trailing 60 sessions at the same clock slot (from 10:30), the breakout (within AlertWindowMinutes 60 of the alert, 2 consecutive RTH 5-minute closes strictly outside the balance), the market entry at the next 5-minute open, the stop 0.25 x range back inside the broken edge capped at 1.0 x ATR(14, 30m) and cost-floored, T1 50% at 0.5 x range, the final target 1.0 x range, the exit on a 5-minute close back inside, flat by 15:55 ET, and the short mirror.
// Research assumption: none beyond the locked spec. The port's host exits (sendExits, host stop / target / flat-by orders), its missing 1.2 x ATR and 10:30 tests and its missing ATR cap are replaced by this rebuild; the file and class name are kept (spec 36 section 14 item 9).
//
// ## 3. Hypothesis
// Mechanism: a balance about to break shows entropy beginning to rise before price leaves the range (Keller B2 Ch 10.3, catalogue A2-30). A hypothesis.
// Link: specs/strategies/36-a2-30-rising-entropy-balance-break.md section 1. Kill: no lift over the plain breakout without the alert and over a volume-surge alert of the same frequency. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: on a balance day whose 10:30 ET close is strictly inside (lo, hi), an entropy alert (H_slope above its same-slot 90th percentile, from 10:30 ET) opens a 60-minute window; a new alert restarts it. Inside the window, the RTH 5-minute Data2 bar on which the consecutive closes strictly above hi (long) or strictly below lo (short) reach exactly 2 is the signal bar. A 3rd or later consecutive outside close is not a new signal; a fresh break needs a close back at or inside the edge first.
// Management: none by the host except the back-inside exit. GX holds the stop, T1 (50%), the final target and the flat-by exit; no break-even, no trail, no adds.
// Exit: GX stop A230LS / A230SS, T1 A230LT1 / A230ST1 (50% at 0.5 x range from the broken edge), final target A230LT / A230ST (1.0 x range), INVALIDATE market exit (A230LX / A230SX) after a 5-minute close strictly inside (lo, hi), flat by 15:55 ET (A230LF / A230SF); a news exit when NewsExitMinutes > 0.
// The host sends no exit order of its own; exitPlan is called in the same CalcBar as the entry Send, with the signal bar's close as the planned entry.
//
// ## 5. Timing
// Signal evaluated: closed bars only. CalcBar returns unless Bars.Status is EBarState.Close; entropy samples on Data1 RTH 5-minute boundaries (ET close minute divisible by 5, strictly after 09:30); the breakout runs once per new closed 5-minute Data2 bar (HtfClosedBar(2, ...)).
// Order sent: market next bar A230LE / A230SE on the Data1 bar that sees the second consecutive outside 5-minute close.
// Can fill: the next Data1 bar's open, which is the next 5-minute open. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: one attempt per trading day, both sides together. Consumed when the entry is sent or by a size-0 / stop-beyond-entry / target-passed / no-target / side-off skip at the entry. An event-blackout, news or entry-cutoff skip on the signal bar does not consume it; a later entry that day needs a fresh break.
// Same session after a stop: no.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; @NQ as replication. Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 5-minute. Data3 = 1-day (daily ATR14 and ADV20, AdvDataStream).
// Data1: @ES 1-minute, dxFeed continuous unadjusted, 24h Globex template (the session stats for the balance, the RTH ring bars for the entropy samples, the RTH 30-minute bars for ATR(14, 30m)). Tests use data through 2024-12-31 only.
// Data2: @ES 5-minute, same symbol and template (the breakout closes and the back-inside exit), read through HtfClosedBar.
// Further series: Data3 = @ES 1-day for M-DAILY (DailyConfig.dataStream = 3, ATR(14, daily)) and ThreeCap ADV20; the research chart sets AdvDataStream = 3 (the input default stays 0 = not set).
// Warmup: two prior RTH sessions and a valid ATR(14, daily); 60 stored slopes at the clock slot; 14 complete RTH 30-minute bars for ATR(14, 30m).
//
// ## 9. Entry and filters
// All of these must be true: a balance day (both prior RTH sessions, W <= BalanceAtrMult x ATR(14, daily), no roll splice inside the balance), the 10:30 ET close strictly inside (lo, hi), an active alert whose window covers the 5-minute close, the count of consecutive outside 5-minute closes reaching exactly 2, the day's attempt unused, no open position, the Side input allows the side, not a roll-window day (IsRollWindow(day) || rollOn(1)), no EventBlackout, not inside the NewsExitMinutes window, the entry cut-off open, a valid ATR(14, 30m), a final target beyond the planned entry, a stop at least 1 tick beyond the planned entry, and a sizer q of at least 1.
// Skip when: warmup, not-balance, not-inside-1030, balance-crosses-roll, stop-beyond-entry, target-passed, no-target, roll-window, news, event-blackout, side-off, size-0, attempt-used, position-open, unfilled, entry-cutoff (rate-limited Info lines through logSkip).
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it (catalogue 2.1, early closes included).
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, entry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview section 7.8.1), or FixedContracts in the mechanics mode. Every entry order sends q; GX plans q lots.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a rate-limited size-0 line naming risk$ per contract, never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: A230LE / A230SE (market next bar), Contracts.UserSpecified with q in Send.
// Exit orders: GX only (prefix A230): A230LS / A230SS stop, A230LT1 / A230ST1 T1, A230LT / A230ST final target, A230LX / A230SX market exits, A230LF / A230SF flat-by.
// Fill assumption: next bar for a market order. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: exitBar on every closed Data1 bar (GxMinutesToNews = minutesToNews() first). On a new completed RTH 5-minute Data2 bar whose close is strictly inside (lo, hi), GxInvalidate = true before exitBar. No break-even, no trail, no adds.
//
// ## 13. Exits
// Hard stop: long hi - StopInsideFracLong x W (short lo + StopInsideFracShort x W); if the planned entry is farther than StopCapAtrLong (StopCapAtrShort) x ATR(14, 30m) from it, the stop is planned entry -/+ that cap; then widened to the cost floor; GX EntryProvided.
// Target: GX ScaleOutThenRunner: T1 at hi + T1RangeFracLong x W (short lo - T1RangeFracShort x W), T1Unit Points = T1 - planned entry, T1ScalePct 0.5; final target at hi + TargetRangeLong x W (short lo - TargetRangeShort x W), FinalTargetUnit Points. When T1 is not beyond the planned entry, SingleTarget at the final target if that is beyond the entry, else skip no-target.
// Time exit: flat by 15:55 ET (GxConfig.SessionExit = FlatBy, FlatByHHMM = -1, early close aware). No overnight hold. TimeStopBars / TimeStopMinutes / MaxHoldDays 0.
// Invalidation: a completed RTH 5-minute close strictly inside (lo, hi) while in the trade sets GxInvalidate (INVALIDATE, market next bar). A market entry that did not fill drops the GX arm on the next bar (exitDisarm, unfilled).
//
// ## 14. Regimes
// Suitable: two-session balances that price is inside at 10:30 ET and that break after entropy rises.
// Unsuitable: trending days (no balance), balances across a roll splice, roll-window days, tier-1 news windows.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "A2").
// Engines enabled: F-PSTAT (ProfileStats.enabled ring, SessionBars, _ProfileStats.Histogram / Entropy), F-SESS (session stats, GlobexDate, IsNoRthDay, RthValueEndEt), M-DAILY (NeedsDaily, DailyConfig.dataStream 3, atrLength 14, atrRestartOnRoll false: DailyContext.Atr20d = ATR(14, daily)), M-MTF (Data2 closed bars), M-EVENT (T1 -2/+10), M-INSTR (cost floor, margin), embedded GX. PriceAction, _DvpEngine and _TodNormaliser are not used.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10 (no flatten), ProfileStats.enabled = true. They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; 5-minute bars are read through HtfClosedBar only; the same-slot percentile compares with earlier sessions only (today's slope is added after the comparison); the balance uses completed prior RTH sessions.
// Repaint: Not applicable (closed bars only).
// Survivorship: Not applicable
// Rolls: no entry on a roll-window day (IsRollWindow(day) || rollOn(1)); a balance across a splice is skipped (balance-crosses-roll, ResetBars); a 30-minute bar spanning a splice is excluded from ATR(14, 30m) and bars before the splice are not used; the same-slot slope history is not cleared at a roll (entropy is scale-free). Continuous unadjusted data.
// Data quality: a no-RTH Globex date clears the balance; a 5-minute bar spanning 09:30 is not counted; a 30-minute bar cut short by an early close is excluded from ATR(14, 30m). Not yet verified on a chart.
// Other: RTH bars are tested by their ET close time (strictly after 09:30, at or before the RTH value end), never IsRth().
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core is fixed; the controls (plain breakout, volume-surge alert) run offline and are not inputs.
//
// Input: Side
// Purpose: direction filter (spec 36 section 4 step 8).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly skips a short signal and ShortOnly a long one, each with a rate-limited side-off Info line; that skip uses the day's attempt.
// Interactions: the one attempt per day is shared by both sides.
// Fixed or research-tuned: fixed
//
// Input: BalanceAtrMult
// Purpose: the maximum two-session range for a balance day (spec 36 section 4 step 2).
// Default: 1.2
// Units: x ATR(14, daily) (a multiple, not a percentage)
// Range: > 0. An invalid value logs an Error and the run takes no trades.
// Effect: the day is a balance day only when hi - lo of the prior two RTH sessions <= BalanceAtrMult x ATR(14, daily); otherwise not-balance.
// Interactions: ATR(14, daily) from the Data3 daily series (DailyContext.Atr20d with atrLength 14).
// Fixed or research-tuned: fixed (Cat. A2-30)
//
// Input: AlertWindowMinutes
// Purpose: the breakout window after an entropy alert (spec 36 section 4 step 4).
// Default: 60
// Units: minutes
// Range: > 0. An invalid value logs an Error and the run takes no trades.
// Effect: a 5-minute close counts toward the breakout only while an alert is active and the close is within AlertWindowMinutes of the alert time; when the window expires the outside-close counts reset. A new alert restarts the window.
// Interactions: the alert (same-slot 90th percentile of H_slope).
// Fixed or research-tuned: fixed (Cat. A2-30)
//
// Input: StopInsideFracLong / StopInsideFracShort
// Purpose: the stop distance back inside the broken edge (spec 36 section 5).
// Default: 0.25 / 0.25
// Units: x balance range W (a multiple, not a percentage)
// Range: > 0. An invalid value logs an Error and the run takes no trades.
// Effect: long stop hi - StopInsideFracLong x W; short stop lo + StopInsideFracShort x W, before the ATR cap and the cost floor.
// Interactions: StopCapAtrLong / StopCapAtrShort cap the distance from the planned entry; the cost floor widens a shorter stop.
// Fixed or research-tuned: fixed (Cat. A2-30)
//
// Input: StopCapAtrLong / StopCapAtrShort
// Purpose: the maximum stop distance from the planned entry (spec 36 section 5, section 14 item 5).
// Default: 1.0 / 1.0
// Units: x ATR(14, 30m) (a multiple, not a percentage)
// Range: > 0. An invalid value logs an Error and the run takes no trades.
// Effect: when the planned entry is farther than StopCapAtrLong x ATR(14, 30m) from the long stop, the stop moves to planned entry - StopCapAtrLong x ATR(14, 30m) (short mirror).
// Interactions: ATR(14, 30m) from complete RTH 30-minute bars built from Data1; fewer than 14 bars skips warmup.
// Fixed or research-tuned: fixed (Cat. A2-30)
//
// Input: T1RangeFracLong / T1RangeFracShort
// Purpose: the T1 distance from the broken edge (spec 36 section 5).
// Default: 0.5 / 0.5
// Units: x balance range W (a multiple, not a percentage)
// Range: > 0. An invalid value logs an Error and the run takes no trades.
// Effect: long T1 = hi + T1RangeFracLong x W (short lo - T1RangeFracShort x W); 50% of the position exits there (T1ScalePct 0.5). When T1 is not beyond the planned entry the trade uses a single target at the final target, or skips no-target.
// Interactions: TargetRangeLong / TargetRangeShort; SingleLotMode ExitAtT1 for a 1-lot q.
// Fixed or research-tuned: fixed (Cat. A2-30)
//
// Input: TargetRangeLong / TargetRangeShort
// Purpose: the final target distance from the broken edge (spec 36 section 5).
// Default: 1.0 / 1.0
// Units: x balance range W (a multiple, not a percentage)
// Range: > 0. An invalid value logs an Error and the run takes no trades.
// Effect: long final target = hi + TargetRangeLong x W (short lo - TargetRangeShort x W). A planned entry at or beyond it skips target-passed (or no-target when T1 is not beyond the entry either); both use the day's attempt.
// Interactions: T1RangeFracLong / T1RangeFracShort.
// Fixed or research-tuned: fixed (Cat. A2-30)
//
// Input: NewsExitMinutes
// Purpose: the pre-release exit and entry window around tier-1 news (Prog 7.6).
// Default: 0 (off)
// Units: minutes
// Range: 0 to 120. An invalid value logs an Error and the run takes no trades.
// Effect: above 0, GX exits NewsExitMinutes before a tier-1 release and entries are blocked while 0 < minutes to the release < NewsExitMinutes + Data1 bar minutes (news skip, which does not use the day's attempt).
// Interactions: the tier-1 EventBlackout (-2/+10) always blocks entries.
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: no new entry in the last N minutes before the date-aware flat-by cutoff (catalogue 2.1: no new entries after 15:30; flat by 15:55).
// Default: 25 minutes (owner 2026-11-22 22:50 CT).
// Units: minutes
// Range: 0 or more. 0 disables the window (the flat-by cutoff itself still blocks). A negative value acts as 0.
// Effect: an entry order is not sent when its fill bar (the next bar) would end at or after the cutoff minus N minutes. An early close moves it (ES 13:10 ET flat: none from 12:45 ET). An entry-cutoff skip does not use the day's attempt.
// Interactions: the flat-by cutoff (GX FlatByHHMM -1, early-close aware); the missing-10:30 fallback stops looking for the inside test at this cut-off.
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview section 7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset.
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1; AdvDataStream 0 or a Data index (the research chart sets 3, the daily series on Data3).
// Effect: sets the entry size. ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT); a 1-lot q with a scale exit follows SingleLotMode (ExitAtT1).
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-11-15 (kept for the 2026-12-28 rebuild). No result for this file has been read.
// catalogue-default: judge this file by its catalogue kill (no lift over the plain breakout without the alert and over a volume-surge alert of the same frequency), catalogue section 2.3 and the A2 generic kill. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/A230Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified.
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
// journalArm name: A230LE / A230SE.
// logSignal tag: A2-30
// Skip / flatten lines: A2-30 CFG / BALANCE / ALERT / ARM / EXIT, and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the CFG, BALANCE and skip lines). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together, also rename the internal _A230Rules, _A230Entropy, _A230Atr30 and _A230Day.
// The back-inside exit is read on the Data1 bar that sees the completed 5-minute Data2 bar, before exitBar, so GX exits at market on the next Data1 bar.
// IOG is disabled.
// The pure rules (_A230Rules, _A230Entropy, _A230Atr30, _A230Day) compile off-MC under A230_OFFMC for tests/A230Tests; the strategy class is behind #if !A230_OFFMC.
// No sandbox file derives from this class.
// IOG is disabled.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>A2-30 rules that do not touch MultiCharts (spec 36 sections 2-5a, 7). tests/A230Tests compiles this file with A230_OFFMC.</summary>
	internal static class _A230Rules
	{
		public const int AtrLength = 14;
		public const int SlopeHistory = 60;
		public const int MinWindowBars = 10;
		public const double AlertQuantile = 0.9;
		public const double T1Scale = 0.5;
		public static readonly TimeSpan RthOpen = new TimeSpan(9, 30, 0), TenThirty = new TimeSpan(10, 30, 0);
		public static readonly TimeSpan FiveMinutes = TimeSpan.FromMinutes(5), ThirtyMinutes = TimeSpan.FromMinutes(30);

		/// <summary>Section 2 (Batch 6 B1): a Data1 bar is an RTH value bar when its ET close is strictly after 09:30 and at or before the RTH value end
		/// (early-close aware); IsRth() is never used.</summary>
		public static bool IsRthClose(TimeSpan closeEt, TimeSpan rthEnd) { return closeEt > RthOpen && closeEt <= rthEnd; }

		/// <summary>Section 2: a 5-minute Data2 bar counts only when its ET close is strictly after 09:30 and at or before the RTH value end and its ET
		/// start (close - 5 minutes) is at or after 09:30, so a 5-minute bar spanning 09:30 is not counted.</summary>
		public static bool IsRthFive(TimeSpan closeEt, TimeSpan rthEnd) { return IsRthClose(closeEt, rthEnd) && closeEt - FiveMinutes >= RthOpen; }

		/// <summary>Section 4 step 3: an RTH 5-minute boundary: ET close minute divisible by 5, strictly after 09:30, at or before the RTH value end.</summary>
		public static bool IsSampleBoundary(TimeSpan closeEt, TimeSpan rthEnd) { return IsRthClose(closeEt, rthEnd) && closeEt.Minutes % 5 == 0 && closeEt.Seconds == 0; }

		/// <summary>Section 4 step 2: null when the day passes the balance filter, else the skip key. Fewer than two prior RTH sessions or a NaN
		/// ATR(14, daily) = warmup; W above BalanceAtrMult x ATR = not-balance (W exactly BalanceAtrMult x ATR is accepted); a splice inside = balance-crosses-roll.</summary>
		public static string BalanceSkip(bool haveTwo, double w, double mult, double atrDaily, bool crossesRoll)
		{
			if (!haveTwo || double.IsNaN(w)) return "warmup";
			if (double.IsNaN(atrDaily)) return "warmup";
			if (w > mult * atrDaily) return "not-balance";
			if (crossesRoll) return "balance-crosses-roll";
			return null;
		}

		/// <summary>Section 4 step 2: some ResetBars entry r with balFirstBar &lt; r &lt;= current (the balance spans a roll splice).</summary>
		public static bool CrossesRoll(int balFirstBar, int current, IList<int> resetBars)
		{
			if (resetBars == null || balFirstBar < 0) return false;
			for (int i = 0; i < resetBars.Count; i++) { int r = resetBars[i]; if (balFirstBar < r && r <= current) return true; }
			return false;
		}

		/// <summary>Section 4 step 2: today's price strictly inside (lo, hi); a close equal to an edge is not inside.</summary>
		public static bool StrictlyInside(double close, double lo, double hi) { return !double.IsNaN(lo) && !double.IsNaN(hi) && close > lo && close < hi; }

		/// <summary>Section 3: the 30-minute entropy window keeps today's RTH bars with close time strictly after the sample time minus 30 minutes.</summary>
		public static bool InEntropyWindow(DateTime barTime, DateTime sampleTime) { return barTime > sampleTime - ThirtyMinutes && barTime <= sampleTime; }

		/// <summary>Section 5 (long): hi - StopInsideFracLong x W, capped at planned entry - StopCapAtrLong x ATR(14, 30m) when farther, then widened to
		/// floorDistance from the planned entry when shorter. Short mirror below lo.</summary>
		public static double StructuralStop(int side, double entry, double lo, double hi, double w, double insideFrac, double capAtr, double atr30)
		{
			double stop = side > 0 ? hi - insideFrac * w : lo + insideFrac * w;
			if (!double.IsNaN(atr30) && atr30 > 0)
			{
				double cap = capAtr * atr30;
				if (side * (entry - stop) > cap) stop = entry - side * cap;
			}
			return stop;
		}

		public static double Widen(int side, double entry, double stop, double floorDistance)
		{
			if (!(floorDistance > 0)) return stop;
			if (side * (entry - stop) < floorDistance) return entry - side * floorDistance;
			return stop;
		}

		/// <summary>Section 5: the stop must be at least 1 tick beyond the planned entry.</summary>
		public static bool StopOk(int side, double entry, double stop, double tick) { return !double.IsNaN(stop) && side * (entry - stop) >= tick - 1e-6 * tick; }   // GX spec rev 1.4 §4.14.4 item 4: tick-relative tolerance

		public static double T1(int side, double lo, double hi, double w, double frac) { return side > 0 ? hi + frac * w : lo - frac * w; }
		public static double FinalTarget(int side, double lo, double hi, double w, double mult) { return side > 0 ? hi + mult * w : lo - mult * w; }

		/// <summary>Section 5 (G8): "scale" = T1 beyond the planned entry (ScaleOutThenRunner); "single" = T1 not beyond but the final target is
		/// (SingleTarget at the final target); "target-passed" = T1 beyond but the final target not beyond; "no-target" = neither beyond.</summary>
		public static string TargetPlan(int side, double entry, double t1, double target)
		{
			bool t1Beyond = side * (t1 - entry) > 0;
			bool finalBeyond = side * (target - entry) > 0;
			if (t1Beyond) return finalBeyond ? "scale" : "target-passed";
			return finalBeyond ? "single" : "no-target";
		}

		/// <summary>Section 5: a completed RTH 5-minute close strictly inside (lo, hi) while in the trade.</summary>
		public static bool BackInside(double c5, double lo, double hi) { return StrictlyInside(c5, lo, hi); }

		public static bool SideBlocked(bool longOnly, bool shortOnly, int side) { return longOnly && side < 0 || shortOnly && side > 0; }

		/// <summary>Section 4 step 7: a skip that uses the day's attempt.</summary>
		public static bool ConsumesAttempt(string reason)
		{
			return reason == "size-0" || reason == "stop-beyond-entry" || reason == "target-passed" || reason == "no-target" || reason == "side-off";
		}

		public static List<string> InputProblems(double balanceAtrMult, int alertWindowMinutes, double stopInL, double stopInS, double capL, double capS,
			double t1L, double t1S, double tgtL, double tgtS, int newsExitMinutes)
		{
			var bad = new List<string>();
			if (!(balanceAtrMult > 0) || double.IsInfinity(balanceAtrMult)) bad.Add("BalanceAtrMult must be > 0");
			if (alertWindowMinutes <= 0) bad.Add("AlertWindowMinutes must be > 0");
			if (!(stopInL > 0) || !(stopInS > 0)) bad.Add("StopInsideFracLong / StopInsideFracShort must be > 0");
			if (!(capL > 0) || !(capS > 0)) bad.Add("StopCapAtrLong / StopCapAtrShort must be > 0");
			if (!(t1L > 0) || !(t1S > 0)) bad.Add("T1RangeFracLong / T1RangeFracShort must be > 0");
			if (!(tgtL > 0) || !(tgtS > 0)) bad.Add("TargetRangeLong / TargetRangeShort must be > 0");
			if (newsExitMinutes < 0 || newsExitMinutes > 120) bad.Add("NewsExitMinutes must be 0 to 120");
			return bad;
		}

		public static string Num(double v) { return double.IsNaN(v) ? "NaN" : v.ToString("0.####", CultureInfo.InvariantCulture); }
		public static string Hhmm(TimeSpan t) { return t.ToString(@"hh\:mm", CultureInfo.InvariantCulture); }
	}

	/// <summary>The A2-30 entropy samples (spec 36 section 4 step 3): today's H_norm per clock slot and the per-slot slope history of the previous
	/// sessions (last 60). Pure state.</summary>
	internal sealed class _A230Entropy
	{
		private readonly Dictionary<int, List<double>> m_slopes = new Dictionary<int, List<double>>();
		private readonly Dictionary<int, double> m_hDay = new Dictionary<int, double>();

		public void ClearAll() { m_slopes.Clear(); m_hDay.Clear(); }
		public void ClearDay() { m_hDay.Clear(); }
		public int SlotCount(int slot) { List<double> h; return m_slopes.TryGetValue(slot, out h) ? h.Count : 0; }
		public bool TodayHas(int slot) { return m_hDay.ContainsKey(slot); }

		/// <summary>Stores today's H_norm at the slot and computes H_slope against the sample 15 minutes earlier. Returns false (no slope) when there is
		/// no earlier sample or H_norm is NaN.</summary>
		public bool Sample(int slot, double h, out double slope)
		{
			slope = double.NaN;
			if (double.IsNaN(h)) return false;
			m_hDay[slot] = h;
			double prev;
			if (!m_hDay.TryGetValue(slot - 15, out prev)) return false;
			slope = h - prev;
			return true;
		}

		/// <summary>The same slot's 90th percentile over the stored slopes of earlier sessions (index (int)(0.9 x (count - 1)) of the sorted copy);
		/// NaN with fewer than 60 stored slopes.</summary>
		public double P90(int slot)
		{
			List<double> hist;
			if (!m_slopes.TryGetValue(slot, out hist) || hist.Count < _A230Rules.SlopeHistory) return double.NaN;
			var copy = new List<double>(hist); copy.Sort();
			return copy[(int)(_A230Rules.AlertQuantile * (copy.Count - 1))];
		}

		/// <summary>Adds today's slope to the slot history after the comparison; keeps the last 60.</summary>
		public void Store(int slot, double slope)
		{
			if (double.IsNaN(slope)) return;
			List<double> hist;
			if (!m_slopes.TryGetValue(slot, out hist)) { hist = new List<double>(); m_slopes[slot] = hist; }
			hist.Add(slope); if (hist.Count > _A230Rules.SlopeHistory) hist.RemoveAt(0);
		}

		/// <summary>Alert when the slope is strictly above p90 (equal is no alert) and the sample is at or after 10:30 ET.</summary>
		public static bool Alert(double slope, double p90, TimeSpan closeEt) { return !double.IsNaN(p90) && slope > p90 && closeEt >= _A230Rules.TenThirty; }
	}

	/// <summary>ATR(14, 30m) for the stop cap (spec 36 section 3, G7): complete RTH 30-minute bars built from closed Data1 bars, simple mean of the
	/// last 14 true ranges. The prior close is the previous complete RTH 30-minute close, across sessions too; a bar cut short by an early close is
	/// excluded; a bar spanning a roll splice is excluded and bars before the splice are not used. Pure state.</summary>
	internal sealed class _A230Atr30
	{
		private readonly List<double> m_tr = new List<double>();
		private double m_prevClose = double.NaN;
		private DateTime m_bucketEnd = DateTime.MinValue;
		private double m_h, m_l, m_c;
		private bool m_open, m_spliced, m_pendingSplice;

		public int Count { get { return m_tr.Count; } }

		public void Clear() { m_tr.Clear(); m_prevClose = double.NaN; m_open = false; m_spliced = false; m_pendingSplice = false; m_bucketEnd = DateTime.MinValue; }

		/// <summary>A roll splice on this Data1 bar: the bar being built spans it and every earlier bar is dropped.</summary>
		public void OnSplice() { m_tr.Clear(); m_prevClose = double.NaN; if (m_open) m_spliced = true; else m_pendingSplice = true; }

		/// <summary>The end of the RTH 30-minute bucket holding a Data1 bar with ET close closeEt (buckets 09:30-10:00, 10:00-10:30, ...).</summary>
		public static DateTime BucketEnd(DateTime etClose)
		{
			DateTime open = etClose.Date + _A230Rules.RthOpen;
			double mins = (etClose - open).TotalMinutes;
			int k = (int)Math.Ceiling(mins / 30.0 - 1e-9);
			if (k < 1) k = 1;
			return open.AddMinutes(30 * k);
		}

		/// <summary>One closed RTH Data1 bar (ET stamp). rthEndEt = the day's RTH value end.</summary>
		public void Add(DateTime etClose, double high, double low, double close, TimeSpan rthEndEt)
		{
			DateTime end = BucketEnd(etClose);
			if (m_open && end != m_bucketEnd) Finish(rthEndEt, false);   // the previous bucket never saw its end bar: incomplete
			if (!m_open) { m_open = true; m_bucketEnd = end; m_h = high; m_l = low; m_spliced = m_pendingSplice; m_pendingSplice = false; }
			else { m_h = Math.Max(m_h, high); m_l = Math.Min(m_l, low); }
			m_c = close;
			if (etClose == end) Finish(rthEndEt, true);
		}

		/// <summary>The session ended (new trading day): an unfinished bucket is dropped.</summary>
		public void EndSession() { m_open = false; m_spliced = false; }

		private void Finish(TimeSpan rthEndEt, bool sawEnd)
		{
			bool complete = sawEnd && m_bucketEnd.TimeOfDay <= rthEndEt && !m_spliced;
			if (complete)
			{
				double tr = double.IsNaN(m_prevClose) ? m_h - m_l : Math.Max(m_h, m_prevClose) - Math.Min(m_l, m_prevClose);
				m_tr.Add(tr);
				if (m_tr.Count > _A230Rules.AtrLength) m_tr.RemoveAt(0);
				m_prevClose = m_c;
			}
			m_open = false; m_spliced = false;
		}

		/// <summary>Simple mean of the last 14 true ranges; NaN with fewer than 14 complete bars.</summary>
		public double Atr
		{
			get
			{
				if (m_tr.Count < _A230Rules.AtrLength) return double.NaN;
				double s = 0; for (int i = 0; i < m_tr.Count; i++) s += m_tr[i];
				return s / m_tr.Count;
			}
		}
	}

	/// <summary>The A2-30 day record (spec 36 section 4): the balance verdict, the 10:30 inside test, the alert and its window, the consecutive
	/// outside-close counts and the one attempt per day. Pure state.</summary>
	internal sealed class _A230Day
	{
		public DateTime Day { get; private set; }
		public bool Used { get; private set; }
		/// <summary>null = balance day (filter passed), else the skip key (warmup, not-balance, balance-crosses-roll).</summary>
		public string BalanceSkip { get; private set; }
		public bool BalanceLogged { get; set; }
		/// <summary>0 = not yet tested, 1 = strictly inside, -1 = not inside (or no bar before the cut-off).</summary>
		public int Inside { get; private set; }
		public bool AlertActive { get; private set; }
		public DateTime AlertAt { get; private set; }
		public int OutUp { get; private set; }
		public int OutDn { get; private set; }

		public _A230Day() { Reset(); }

		public void Reset()
		{
			Day = DateTime.MinValue;
			Used = false; BalanceSkip = "warmup"; BalanceLogged = false; Inside = 0;
			AlertActive = false; AlertAt = DateTime.MinValue; OutUp = OutDn = 0;
		}

		/// <summary>Step 1: a new trading day clears the alert, the counts, the 10:30 flag and the attempt; returns true on the change.</summary>
		public bool Roll(DateTime day)
		{
			if (day == Day) return false;
			Reset(); Day = day;
			return true;
		}

		public void SetBalance(string skip) { BalanceSkip = skip; }
		public bool IsBalanceDay { get { return BalanceSkip == null; } }
		public bool SetupDay { get { return BalanceSkip == null && Inside == 1; } }

		/// <summary>Step 2 (G9): the inside test on the first RTH Data1 bar closing at or after 10:30 ET. beforeCutoff = the bar closes before the entry
		/// cut-off. Returns true when the test ran on this call.</summary>
		public bool InsideTest(TimeSpan closeEt, double close, double lo, double hi, bool beforeCutoff)
		{
			if (Inside != 0 || closeEt < _A230Rules.TenThirty) return false;
			if (!beforeCutoff) { Inside = -1; return true; }
			Inside = _A230Rules.StrictlyInside(close, lo, hi) ? 1 : -1;
			return true;
		}

		/// <summary>No RTH bar closed at or after 10:30 before the cut-off: the day has no setup.</summary>
		public void InsideMissed() { if (Inside == 0) Inside = -1; }

		/// <summary>Step 3: an alert at the sample time; a new alert while one is active restarts the window.</summary>
		public void Alert(DateTime at) { AlertActive = true; AlertAt = at; }

		public bool WindowOpen(DateTime t5, int windowMinutes) { return AlertActive && (t5 - AlertAt).TotalMinutes <= windowMinutes; }

		/// <summary>Step 4: one completed RTH 5-minute close. Returns the signal side (+1 / -1) only on the bar where a count reaches exactly 2 while the
		/// alert window is open; otherwise 0. Outside the window the counts reset.</summary>
		public int FiveMinuteClose(DateTime t5, double c5, double lo, double hi, int windowMinutes)
		{
			if (double.IsNaN(lo) || double.IsNaN(hi)) return 0;
			if (!WindowOpen(t5, windowMinutes))
			{
				if (AlertActive && (t5 - AlertAt).TotalMinutes > windowMinutes) AlertActive = false;
				OutUp = OutDn = 0;
				return 0;
			}
			OutUp = c5 > hi ? OutUp + 1 : 0;
			OutDn = c5 < lo ? OutDn + 1 : 0;
			if (OutUp == 2) return +1;
			if (OutDn == 2) return -1;
			return 0;
		}

		public void Spend() { Used = true; }
	}
}

#if !A230_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;
	using System;
	using System.Collections.Generic;
	using System.Globalization;
	[IOGMode(IOGMode.Disabled)]
	public class _A2_30_RisingEntropy : _VolumeProfileFuturesBase
	{
		// Spec 36 section 8.1: typed nested enum.
		public enum ESide { Both, LongOnly, ShortOnly }   // default Both

		private const string ID = "A2-30";
		private const string RulesVersion = "spec36-rev1.2";

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public ESide Side { get; set; }
		[Input] public double BalanceAtrMult { get; set; }
		[Input] public int AlertWindowMinutes { get; set; }
		[Input] public double StopInsideFracLong { get; set; }
		[Input] public double StopInsideFracShort { get; set; }
		[Input] public double StopCapAtrLong { get; set; }
		[Input] public double StopCapAtrShort { get; set; }
		[Input] public double T1RangeFracLong { get; set; }
		[Input] public double T1RangeFracShort { get; set; }
		[Input] public double TargetRangeLong { get; set; }
		[Input] public double TargetRangeShort { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		public _A2_30_RisingEntropy(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Side = ESide.Both; BalanceAtrMult = 1.2; AlertWindowMinutes = 60;
			StopInsideFracLong = 0.25; StopInsideFracShort = 0.25;
			StopCapAtrLong = 1.0; StopCapAtrShort = 1.0;
			T1RangeFracLong = 0.5; T1RangeFracShort = 0.5;
			TargetRangeLong = 1.0; TargetRangeShort = 1.0;
			NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "A2"; } }

		private IOrderMarket m_le, m_se;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_invalid, m_cfgLogged, m_floorResolved;
		private int m_floorTicks;
		private readonly _A230Entropy m_ent = new _A230Entropy();
		private readonly _A230Atr30 m_atr30 = new _A230Atr30();
		private readonly _A230Day m_st = new _A230Day();
		private readonly Dictionary<int, List<double>> m_slopes = new Dictionary<int, List<double>>();   // StartCalc reset marker (SandboxCompile pin); the slot history lives in m_ent
		private DateTime m_last5 = DateTime.MinValue, m_exit5 = DateTime.MinValue;
		private double m_c5;

		// Balance: the prior two RTH sessions (port remember()).
		private double m_hi = double.NaN, m_lo = double.NaN;
		private double m_p1Hi = double.NaN, m_p1Lo = double.NaN, m_p1Close = double.NaN, m_p2Hi = double.NaN, m_p2Lo = double.NaN;
		private int m_curFirst = -1, m_p1First = -1, m_p2First = -1, m_balFirstBar = -1;
		private bool m_curFirstSet, m_balanceShifted, m_noRthDay;

		// A market entry was sent on the previous bar (the unfilled check drops the GX arm).
		private bool m_sent;

		// Trade state.
		private bool m_inTrade;
		private int m_side, m_tradeQty;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR, m_target;
		private double m_tradeLo = double.NaN, m_tradeHi = double.NaN;

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			ProfileStats.enabled = true;
			NeedsDaily = true; DailyConfig.dataStream = 3; DailyConfig.atrLength = 14; DailyConfig.atrRestartOnRoll = false;   // M-DAILY from the Data3 daily series: ATR(14, daily) (spec 36 section 3)
			GxOrderPrefix = "A230"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650)
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A230LE", EOrderAction.Buy));
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A230SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			NeedsDaily = true; DailyConfig.dataStream = 3; DailyConfig.atrRestartOnRoll = false; DailyConfig.atrLength = 14;   // re-applied: _CustomSignal reads NeedsDaily / DailyConfig inside base.StartCalc
			ProfileStats.enabled = true;
			/* Coder 2026-11-22: a recalc reuses this object, so the history from the previous pass is cleared (no lookahead from a reused list) */ m_slopes.Clear();
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _A230Rules.InputProblems(BalanceAtrMult, AlertWindowMinutes, StopInsideFracLong, StopInsideFracShort, StopCapAtrLong, StopCapAtrShort,
				T1RangeFracLong, T1RangeFracShort, TargetRangeLong, TargetRangeShort, NewsExitMinutes);
			if (bad.Count > 0)
			{
				m_invalid = true;
				trace(ETraceLevel.Error, ID + " Error: invalid inputs, no trades this run: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_invalid = false; m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false;
			m_ent.ClearAll(); m_atr30.Clear(); m_st.Reset();
			m_last5 = DateTime.MinValue; m_exit5 = DateTime.MinValue; m_c5 = double.NaN;
			m_hi = m_lo = double.NaN; m_p1Hi = m_p1Lo = m_p1Close = m_p2Hi = m_p2Lo = double.NaN;
			m_curFirst = m_p1First = m_p2First = m_balFirstBar = -1; m_curFirstSet = false; m_balanceShifted = false; m_noRthDay = false;
						m_sent = false;
			resetTrade();
		}

		private void resetTrade()
		{
			m_inTrade = false; m_side = 0; m_tradeQty = 0;
			m_fill = 0; m_mfe = 0; m_mae = 0; m_oneR = 0; m_target = double.NaN;
			m_tradeLo = m_tradeHi = double.NaN;
		}

		// Coder 2026-11-22 (Analyst native retest of #152: entries filled after the flat-by cutoff): no entry order is sent on or after
		// the cutoff bar (session end minus 5 minutes, early-close aware) until 18:00 ET; an order sent on that bar would fill after the cutoff.
		// Coder 2026-11-22 (owner 22:50 CT): catalogue 2.1 "no new entries after 15:30" as the NoEntryMinutesBeforeFlat input (default 25; 0 = off).
		private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }   // #146 date-aware cutoff

		/// <summary>Intra-bar order (spec 36 section 4): (0) day reset and balance; (1) entropy sample; (2) back-inside check, GxMinutesToNews, GxInvalidate
		/// cleared when flat, exitBar; (3) unfilled-entry disarm before any early return; (4) the Data2 guard; (5) new closed 5-minute Data2 bar; (6) setup and entry.</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();
			DateTime day = tradingDayKey(Bars.Time[0]);
			DateTime etClose = ToEastern(Bars.Time[0]);
			TimeSpan et = etClose.TimeOfDay;
			TimeSpan rthEnd = RthValueEndEt(day);
			bool rth = _A230Rules.IsRthClose(et, rthEnd);

			// (0) day reset and balance
			if (m_st.Roll(day)) newDay(day);
			if (rollResetOn(1)) m_atr30.OnSplice();
			if (rth && !m_curFirstSet) { m_curFirst = Bars.FullSymbolData.Current; m_curFirstSet = true; }
			if (rth) m_atr30.Add(etClose, Bars.High[0], Bars.Low[0], Bars.Close[0], rthEnd);
			if (m_balanceShifted || (!m_noRthDay && !m_st.BalanceLogged && rth)) { bool shifted = m_balanceShifted; m_balanceShifted = false; judgeBalance(day, shifted); }
			insideTest(et, rth, day);

			// (1) entropy sample on an RTH 5-minute boundary, flat or not
			if (_A230Rules.IsSampleBoundary(et, rthEnd)) sample(day, et);

			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos);
			if (pos != 0) track();

			// (2) back-inside exit, news minutes, exitBar
			if (pos != 0 && m_inTrade && IsExist(2)) backInside(rthEnd, day);
			if (pos == 0 && GxInvalidate) GxInvalidate = false;   // cleared when flat
			GxMinutesToNews = minutesToNews();
			exitBar();
			if (pos != 0) afterExitBar();
			else if (m_inTrade) onFlat();

			// (3) unfilled-entry disarm
			dropUnfilled();
			if (m_invalid) return;

			// (4) Data2 guard
			if (!IsExist(2)) { logMissingData("Data2"); return; }

			// (5) new closed 5-minute Data2 bar
			bool fresh = newSignalBar();

			// (6) setup and entry
			if (fresh) signalBar(day, rthEnd);
		}

		/// <summary>Section 4 step 1: the first Data1 bar of a new Globex date rebuilds the balance (clearing it on a no-RTH date), clears today's H_norm
		/// samples and ends the unfinished 30-minute bucket.</summary>
		private void newDay(DateTime day)
		{
			m_ent.ClearDay();
			m_atr30.EndSession();
			m_curFirstSet = false;
			m_noRthDay = IsNoRthDay(day);
			if (IsNoRthDay(day)) m_hi = m_lo = double.NaN; else remember();
			m_balanceShifted = !m_noRthDay;
			if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
			m_sent = false;
		}

		private void remember()
		{
			m_hi = m_lo = double.NaN;
			m_balanceShifted = false;
			SessionStats s = Session;
			if (s == null || !(s.priorRthHigh > 0) || !(s.priorRthLow > 0)) return;
			bool same = s.priorRthHigh == m_p1Hi && s.priorRthLow == m_p1Lo && s.priorRthClose == m_p1Close;
			if (!same) { m_p2Hi = m_p1Hi; m_p2Lo = m_p1Lo; m_p2First = m_p1First; m_p1Hi = s.priorRthHigh; m_p1Lo = s.priorRthLow; m_p1Close = s.priorRthClose; m_p1First = m_curFirst; }
			m_balanceShifted = !same;
			if (double.IsNaN(m_p2Hi)) return;
			m_hi = Math.Max(m_p1Hi, m_p2Hi); m_lo = Math.Min(m_p1Lo, m_p2Lo);
			m_balFirstBar = m_p2First;
		}

		/// <summary>Section 4 step 2: the balance filter, once per trading day when a new RTH session shifts the balance (BALANCE line).</summary>
		private void judgeBalance(DateTime day, bool shifted)
		{
			bool haveTwo = !double.IsNaN(m_hi) && !double.IsNaN(m_lo);
			double w = haveTwo ? m_hi - m_lo : double.NaN;
			double atr = double.NaN;
			try { if (DailyContext != null) atr = DailyContext.Atr20d; } catch (Exception) { atr = double.NaN; }
			bool crosses = haveTwo && _A230Rules.CrossesRoll(m_balFirstBar, Bars.FullSymbolData.Current, ResetBars);
			string skip = _A230Rules.BalanceSkip(haveTwo, w, BalanceAtrMult, atr, crosses);
			m_st.SetBalance(skip);
			if (m_st.BalanceLogged) return;
			m_st.BalanceLogged = true;
			if (skip != null) logSkip(skip, "day " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ": balance filter failed (lo " + _A230Rules.Num(m_lo) + ", hi " + _A230Rules.Num(m_hi)
				+ ", W " + _A230Rules.Num(w) + ", atr14d " + _A230Rules.Num(atr) + ", BalanceAtrMult " + _A230Rules.Num(BalanceAtrMult) + ")");
			if (!shifted || !traceOn(ETraceLevel.Info)) return;   // the BALANCE line only when a new RTH session shifted the balance
			trace(ETraceLevel.Info, ID + " BALANCE day(" + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ") lo(" + _A230Rules.Num(m_lo) + ") hi(" + _A230Rules.Num(m_hi) + ") W(" + _A230Rules.Num(w)
				+ ") atr14d(" + _A230Rules.Num(atr) + ") balance(" + (skip == null ? "yes" : "no") + ")");
		}

		/// <summary>Section 4 step 2 (G9): the 10:30 inside test on the 10:30 bar, or the first RTH Data1 bar closing at or after 10:30 ET; none before the
		/// entry cut-off = not-inside-1030.</summary>
		private void insideTest(TimeSpan et, bool rth, DateTime day)
		{
			if (m_st.Inside != 0 || m_noRthDay) return;
			bool open = entryOpen();
			if (rth && et >= _A230Rules.TenThirty)
			{
				if (!m_st.InsideTest(et, Bars.Close[0], m_lo, m_hi, open)) return;
			}
			else if (!open && et >= _A230Rules.TenThirty) m_st.InsideMissed();
			else return;
			if (m_st.Inside == -1 && m_st.IsBalanceDay)
				logSkip("not-inside-1030", "day " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ": the 10:30 ET close (" + _A230Rules.Num(Bars.Close[0]) + " at " + _A230Rules.Hhmm(et)
					+ " ET) is not strictly inside (" + _A230Rules.Num(m_lo) + ", " + _A230Rules.Num(m_hi) + "), or no RTH bar closed at or after 10:30 before the entry cut-off: no setup today");
		}

		/// <summary>Section 4 step 3: H_norm of the last 30 minutes of today's RTH bars, the 15-minute slope, the same-slot 90th percentile of earlier sessions.</summary>
		private void sample(DateTime day, TimeSpan tod)
		{
			List<RingBar> bars = SessionBars(day, true);
			if (bars == null) return;
			List<RingBar> win = bars.FindAll(b => _A230Rules.InEntropyWindow(b.time, Bars.Time[0]));
			if (win.Count < _A230Rules.MinWindowBars) return;
			double[] p, v;
			if (!_ProfileStats.Histogram(win, null, tickSize(), 2, out p, out v)) return;
			EntropyResult e = _ProfileStats.Entropy(v, EEntropyRows.DenseRange, win.Count);
			int slot = (int)tod.TotalMinutes;
			double slope;
			if (!m_ent.Sample(slot, e.Hnorm, out slope)) return;
			double p90 = m_ent.P90(slot);
			if (double.IsNaN(p90))
			{
				if (tod >= _A230Rules.TenThirty) logSkip("warmup", "slot " + _A230Rules.Hhmm(tod) + " ET: " + m_ent.SlotCount(slot) + " stored slopes, 60 needed for the same-slot 90th percentile");
			}
			else if (_A230Entropy.Alert(slope, p90, tod) && m_st.SetupDay)
			{
				m_st.Alert(Bars.Time[0]);
				if (journalOn()) trace(ETraceLevel.Journal, ID + " ALERT time(" + _A230Rules.Hhmm(tod) + ") slot(" + slot + ") h(" + _A230Rules.Num(e.Hnorm) + ") slope(" + _A230Rules.Num(slope) + ") p90(" + _A230Rules.Num(p90) + ")");
			}
			m_ent.Store(slot, slope);
		}

		/// <summary>Section 5: on a new completed RTH 5-minute Data2 bar while in the trade, a close strictly inside (lo, hi) sets GxInvalidate before exitBar.</summary>
		private void backInside(TimeSpan rthEnd, DateTime day)
		{
			if (BarsOfData(2).CurrentBar < 3) return;
			DateTime t5; double o5, h5, l5, c5, v5;
			HtfClosedBar(2, 0, out t5, out o5, out h5, out l5, out c5, out v5);
			if (t5 == m_exit5) return;
			m_exit5 = t5;
			if (!_A230Rules.IsRthFive(ToEastern(t5).TimeOfDay, rthEnd) || tradingDayKey(t5) != day) return;
			if (GxInvalidate || !_A230Rules.BackInside(c5, m_tradeLo, m_tradeHi)) return;
			GxInvalidate = true;
			if (traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, ID + " BACK-INSIDE side(" + m_side + ") c5(" + _A230Rules.Num(c5) + ") at(" + _A230Rules.Hhmm(ToEastern(t5).TimeOfDay) + " ET) lo(" + _A230Rules.Num(m_tradeLo)
					+ ") hi(" + _A230Rules.Num(m_tradeHi) + "): GxInvalidate, GX exits at market next bar");
		}

		/// <summary>A market entry sent on the previous bar and still flat: filled and stopped on its fill bar (GX already dropped the arm), or not filled
		/// at all (e.g. the Portfolio Trader MM refused it). An unfilled entry must not leave GX armed while flat.</summary>
		private void dropUnfilled()
		{
			if (!m_sent) return;
			m_sent = false;
			if (GxArmed) { exitDisarm(); logSkip("unfilled", "the market entry sent on the previous bar did not fill: GX arm dropped (the day stays used)"); }
		}

		/// <summary>True once per new closed 5-minute Data2 bar; caches its close (M-MTF closed-bar rule).</summary>
		private bool newSignalBar()
		{
			if (BarsOfData(2).CurrentBar < 3) return false;
			DateTime t5; double o5, h5, l5, c5, v5;
			HtfClosedBar(2, 0, out t5, out o5, out h5, out l5, out c5, out v5);
			if (t5 == m_last5) return false;
			m_last5 = t5; m_c5 = c5;
			return true;
		}

		private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }

		// ---- signal and entry (spec 36 sections 4, 5, 5a) ----

		private void signalBar(DateTime day, TimeSpan rthEnd)
		{
			TimeSpan et5 = ToEastern(m_last5).TimeOfDay;
			if (!_A230Rules.IsRthFive(et5, rthEnd) || tradingDayKey(m_last5) != day) return;
			if (!m_st.SetupDay) return;
			int side = m_st.FiveMinuteClose(m_last5, m_c5, m_lo, m_hi, AlertWindowMinutes);
			if (side == 0) return;
			string d = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
			string at = "side(" + side + ") c5(" + _A230Rules.Num(m_c5) + ") at " + _A230Rules.Hhmm(et5) + " ET";
			if (StrategyInfo.MarketPosition != 0) { logSkip("position-open", at + ": a position is open, no entry"); return; }
			if (m_st.Used) { logSkip("attempt-used", at + ": the day's attempt was already used (one attempt per day, both sides together)"); return; }
			if (rollDay(day)) { logSkip("roll-window", at + ": trading day " + d + " is a roll-window day"); return; }
			if (EventBlackout) { logSkip("event-blackout", at + ": tier-1 blackout -2/+10: the day's attempt is kept"); return; }
			if (newsWindow()) { logSkip("news", at + ": minutesTo(" + _A230Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + "): the day's attempt is kept"); return; }
			if (!entryOpen()) { logSkip("entry-cutoff", at + ": at or after the entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + "): the day's attempt is kept"); return; }
			if (_A230Rules.SideBlocked(Side == ESide.LongOnly, Side == ESide.ShortOnly, side)) { m_st.Spend(); logSkip("side-off", at + ": Side(" + Side + ") blocks this side: the day is used"); return; }

			double tick = orderTick();
			double entry = m_c5;
			double w = m_hi - m_lo;
			double atr30 = m_atr30.Atr;
			if (double.IsNaN(atr30)) { logSkip("warmup", at + ": ATR(14, 30m) not available (" + m_atr30.Count + " complete RTH 30-minute bars, 14 needed)"); return; }
			double structural = roundPx(EPriceRole.Stop, side > 0, _A230Rules.StructuralStop(side, entry, m_lo, m_hi, w, side > 0 ? StopInsideFracLong : StopInsideFracShort, side > 0 ? StopCapAtrLong : StopCapAtrShort, atr30));   // GX spec rev 1.4 §4.14.4 step 2: the structural stop away from the entry
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, side > 0, _A230Rules.Widen(side, entry, structural, m_floorTicks * tick));   // GX spec rev 1.4 §4.14.4 step 3: the widened stop re-rounded
			double t1 = roundPx(EPriceRole.Target, side > 0, _A230Rules.T1(side, m_lo, m_hi, w, side > 0 ? T1RangeFracLong : T1RangeFracShort));   // GX spec rev 1.4 §4.14.4 step 5: both targets away from the entry
			double target = roundPx(EPriceRole.Target, side > 0, _A230Rules.FinalTarget(side, m_lo, m_hi, w, side > 0 ? TargetRangeLong : TargetRangeShort));
			string plan = _A230Rules.TargetPlan(side, entry, t1, target);
			if (plan == "target-passed") { m_st.Spend(); logSkip("target-passed", at + ": planned entry " + _A230Rules.Num(entry) + " is at or beyond the final target " + _A230Rules.Num(target) + ": the day is used"); return; }
			if (plan == "no-target") { m_st.Spend(); logSkip("no-target", at + ": neither T1 " + _A230Rules.Num(t1) + " nor the final target " + _A230Rules.Num(target) + " is beyond the planned entry " + _A230Rules.Num(entry) + ": the day is used"); return; }
			if (!_A230Rules.StopOk(side, entry, structural, tick) || !_A230Rules.StopOk(side, entry, widened, tick)) { double bpvS = 0; try { bpvS = Bars.Info.BigPointValue; } catch (Exception) { } m_st.Spend(); logSkip("stop-beyond-entry", at + ": structural stop " + _A230Rules.Num(structural) + " or stop " + _A230Rules.Num(widened) + " is not at least 1 tick beyond the planned entry " + _A230Rules.Num(entry) + ((!(double.IsNaN(widened) || double.IsInfinity(widened)) && side * (entry - widened) > 0) ? " risk$/ct(" + _A230Rules.Num(Math.Abs(entry - widened) * bpvS) + ")" : (!(double.IsNaN(structural) || double.IsInfinity(structural)) && side * (entry - structural) > 0) ? " risk$/ct(" + _A230Rules.Num(Math.Abs(entry - structural) * bpvS) + ")" : (double.IsNaN(widened) || double.IsInfinity(widened)) && (double.IsNaN(structural) || double.IsInfinity(structural)) ? " risk$/ct(n/a: no stop)" : " risk$/ct(n/a: stop on the wrong side of the entry)") + ": the day is used"); return; }   // GX spec rev 1.4 §4.14.4 step 4: StopOk on the rounded structural and the rounded widened stop before proposeSize
			int q = proposeSize(side, entry, structural, widened);
			if (q < 1)
			{
				m_st.Spend();
				double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
				logSkip("size-0", at + ": entry(" + _A230Rules.Num(entry) + ") widenedStop(" + _A230Rules.Num(widened) + ") risk$/ct(" + _A230Rules.Num(Math.Abs(entry - widened) * bpv) + ") RiskPct(" + _A230Rules.Num(RiskPct) + ") (see the SIZE line for the binding cap): the day is used");
				return;
			}
			configureGx(side, entry, t1, target, plan == "scale");
			ExitMarket mkt = market(structural);
			string name = side > 0 ? "A230LE" : "A230SE";
			double gxStop = exitPlan(side > 0, entry, structural, q, mkt, name);
			if (double.IsNaN(gxStop)) { if (GxArmed) exitDisarm(); m_st.Spend(); logSkip("stop-beyond-entry", at + ": GX exitPlan rejected the plan: the day is used"); return; }
			if (side > 0) (entryOpen() ? m_le : null)?.Send(q);
			else (entryOpen() ? m_se : null)?.Send(q);
			m_st.Spend();
			m_sent = true;
			m_target = target;
			m_tradeLo = m_lo; m_tradeHi = m_hi;
			var ctx = new Dictionary<string, string> { { "lo", _A230Rules.Num(m_lo) }, { "hi", _A230Rules.Num(m_hi) }, { "W", _A230Rules.Num(w) }, { "atr30", _A230Rules.Num(atr30) },
				{ "t1", _A230Rules.Num(plan == "scale" ? t1 : double.NaN) }, { "target", _A230Rules.Num(target) }, { "plan", plan }, { "close5", _A230Rules.Hhmm(et5) } };
			logSignal(ID, side, entry, gxStop, ctx, true);
			if (journalOn())
			{
				journalArm(name, entry, gxStop, target, ctx);
				trace(ETraceLevel.Journal, ID + " ARM " + name + " side(" + side + ") entry(" + _A230Rules.Num(entry) + ") stop(" + _A230Rules.Num(structural) + ") widenedStop(" + _A230Rules.Num(gxStop) + ") t1(" + _A230Rules.Num(t1)
					+ ") target(" + _A230Rules.Num(target) + ") plan(" + plan + ") qty(" + q + ") floorTicks(" + m_floorTicks + ")");
			}
		}

		// ---- GX (spec 36 section 5) ----

		private void configureGx(int side, double entry, double t1, double target, bool scale)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = scale ? ETargetMode.ScaleOutThenRunner : ETargetMode.SingleTarget;
			GxConfig.T1Unit = ETriggerUnit.Points;
			GxConfig.T1Value = scale ? Math.Abs(t1 - entry) : 0;
			GxConfig.T1ScalePct = _A230Rules.T1Scale;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			GxConfig.FinalTargetValue = Math.Abs(target - entry);
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = -1;   // 15:55 ET, early-close aware
			GxConfig.MaxHoldDays = 0;
			GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;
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
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _A230Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") target(" + _A230Rules.Num(m_target) + ") pnl$(" + _A230Rules.Num(pnl) + ")");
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
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") BalanceAtrMult(" + _A230Rules.Num(BalanceAtrMult) + ") alertWindowMin(" + AlertWindowMinutes
				+ ") stopInsideFrac(" + _A230Rules.Num(StopInsideFracLong) + "/" + _A230Rules.Num(StopInsideFracShort) + ") stopCapAtr(" + _A230Rules.Num(StopCapAtrLong) + "/" + _A230Rules.Num(StopCapAtrShort)
				+ ") t1RangeFrac(" + _A230Rules.Num(T1RangeFracLong) + "/" + _A230Rules.Num(T1RangeFracShort) + ") targetRange(" + _A230Rules.Num(TargetRangeLong) + "/" + _A230Rules.Num(TargetRangeShort)
				+ ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ", slope history kept across rolls) daily(Data" + DailyConfig.dataStream + ", atr " + DailyConfig.atrLength
				+ ") session(flat-by 15:55 ET, cut-off " + NoEntryMinutesBeforeFlat + " min) newsExitMin(" + (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off")
				+ ") sizing(" + SizingMode + " risk " + _A230Rules.Num(RiskPct) + ") family(" + PortfolioFamily + ")");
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
