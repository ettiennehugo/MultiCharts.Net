// ## 1. Identity
// Catalogue ID: SW-06
// ID mapping: SW-06 -> _SW_06_WeeklyIBMon.Strategy.CS (class _SW_06_WeeklyIBMon).
// Name: SW-06 weekly IB (Monday-Tuesday range) breakout with acceptance
// Header version: 2
// Rules version: specs/strategies/33-sw-06-weekly-ib-breakout-acceptance.md Rev 1.3 (locked 2026-12-27). Full-spec rebuild in place of the 2026-11-15 sandbox port.
// Study class: _SW_06_WeeklyIBMon
// File: sandbox/_SW_06_WeeklyIBMon.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/33-sw-06-weekly-ib-breakout-acceptance.md Rev 1.3 (catalogue SW-06, sections 2.1-2.3; programme overview sections 3-8, 7.6a, 7.9).
// Taken from the source: the weekly IB = Monday and Tuesday RTH value-bar high / low (both days needed), two consecutive complete RTH 60-minute closes on
// Wednesday or Thursday beyond the IB edge + delta60 (delta60 = max(2 ticks, Delta60Atr x ATR14(60m))), the next 60-minute HL above the previous 60-minute low
// and the IB high, the buy-stop 1 tick above the HL bar's high valid 2 sixty-minute bars, the stop at the weekly IB midpoint widened to the cost floor, the
// target planned entry + 1.0 x the weekly IB range, the exit at the flat-by of the week's last open RTH session; the optional narrow-IB filter; short mirror.
// Research assumption: none beyond the locked spec 33 section 14 decisions (all ten locked by Ettienne 2026-12-27).
// The port (Gate, ExitMode EGxPreset, hostGate / entryCutoff, sandboxBook / RestingEntry, the Data1 ring lbBar / requireRing, the unused 60-minute Data2 and its
// guard, clock-hour windows) is replaced by this rebuild; the file and class name are kept (spec 33 section 14 item 10).
//
// ## 3. Hypothesis
// Mechanism: Monday-Tuesday establishes the week's initial balance. An accepted extension mid-week means weekly other-timeframe participants have committed,
// so the move continues (catalogue SW-06, Dalton IB logic transposed to the week; a hypothesis).
// Link: specs/strategies/33-sw-06-weekly-ib-breakout-acceptance.md section 1. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: Monday and Tuesday RTH value bars (ET close strictly after the RTH start, at or before the RTH value end) build the weekly IB. RTH-aligned 60-minute
// bars are built from closed Data1 bars (10:30, 11:30, ... 15:30 ET on ES; the 15:30-16:00 stub and early-close partial buckets are not complete bars).
// On Wednesday / Thursday two consecutive complete 60-minute closes > ibHigh + delta60 latch the upside acceptance; the first later complete 60-minute bar
// whose low is above the previous complete 60-minute low and above ibHigh is the HL; the buy-stop SW06LE 1 tick above its high is armed on its last Data1
// bar and re-sent on every RTH Data1 bar while pending. Short: the mirror below ibLow (LH, sell-stop SW06SE 1 tick below its low).
// Management: none from the host; no break-even, no trail, no adds.
// Exit: GX stop SW06LS / SW06SS, target SW06LT / SW06ST, market exits SW06LX / SW06SX at the flat-by of the week's last open RTH session (news exit when
// NewsExitMinutes > 0). The host sends no exit order of its own; exitPlan is called in the same CalcBar as the first stop Send.
//
// ## 5. Timing
// Signal evaluated: closed Data1 bars only. CalcBar returns unless Bars.Status is EBarState.Close. Intra-bar order (spec 33 section 4): (0) the week reset;
// (1) the weekly IB, the 60-minute builder, ATR14(60m) and the acceptance / HL state; (2) the fill check (a later-day fill re-sets MaxHoldDays / SessionExit
// before exitBar), GxMinutesToNews = minutesToNews(), GxInvalidate cleared when flat, exitBar; (3) the pending-stop lifecycle before any early return;
// (4) the HL / LH arm. No Data2 guard: Data2 is the daily series, checked at startup.
// Order sent: stop SW06LE / SW06SE on the HL / LH bar's last Data1 bar, re-sent on every RTH Data1 bar (after the 09:30-09:45 block, before the entry cut-off)
// while pending.
// Can fill: a later RTH Data1 bar for the resting stop (sends, resends and fills only on RTH Data1 bars). IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds. Held overnight between sessions.
// Re-entry: one attempt per week, both sides together. The attempt is used when the stop entry is first armed, or by a size-0, no-target,
// stop-beyond-entry, trigger-passed, side-off or gate skip at the arm; an entry-cutoff skip at the arm does not use it (G5).
// Same session after a stop: no. A cancelled or expired stop does not give the attempt back.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; NQ, CL, GC, ZN as replication, each with its own RTH clock from the M-INSTR row (catalogue SW-06). Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute.
// Data1: @ES 1-minute, 24h Globex template, dxFeed continuous unadjusted. Tests use data through 2024-12-31 only.
// Data2 = 1-day (daily ATR20d and ADV20): M-DAILY (DailyConfig.dataStream = 2) and ThreeCap (the research chart sets AdvDataStream = 2; the input default stays
// 0 = not set). A missing daily Data2 fails at startup (requireDataStream and the ThreeCap checks), not through a per-bar guard.
// Further series: Not applicable (the 60-minute bars are built from Data1; no 60-minute Data2).
// Warmup: Monday and Tuesday RTH bars of the week (the IB), 14 complete RTH 60-minute bars (ATR14(60m)), and NarrowLookbackWeeks stored weekly IB ranges when
// NarrowIbFilter is on.
//
// ## 9. Entry and filters
// All of these must be true: a valid weekly IB (Monday and Tuesday RTH value bars), the narrow-IB filter when on, no roll splice since the week's first RTH
// value bar (ResetBars), ATR14(60m) warm, upside acceptance (two consecutive complete Wednesday / Thursday 60-minute closes > ibHigh + delta60), an HL on a
// later complete Wednesday / Thursday 60-minute bar, the entry cut-off open, the Data1 close below the trigger, the Side input allows the side, not a
// roll-window day (IsRollWindow(day) || rollOn(1)), no EventBlackout, not inside the NewsExitMinutes window, flat, the week's attempt unused, the stop at least
// 1 tick below the planned entry, the target at least 1 tick above it and a sizer q of at least 1 (short: the mirror).
// Skip when: warmup, no-weekly-ib, ib-not-narrow, week-crosses-roll, trigger-passed, stop-beyond-entry, no-target, roll-window, break-roll, news,
// event-blackout, side-off, size-0, attempt-used, position-open, expired, entry-cutoff, plan-rejected (rate-limited Info lines through logSkip, each naming
// the condition).
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, entry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview section 7.8.1), or FixedContracts
// in the mechanics mode, on the arming bar and every resend.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips
// with a rate-limited size-0 line, never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: SW06LE / SW06SE (stop, Contracts.UserSpecified with q in Send).
// Exit orders: GX only (prefix SW06): SW06LS / SW06SS stop, SW06LT1 / SW06ST1 (unused with SingleTarget), SW06LT / SW06ST target, SW06LX / SW06SX market exits,
// SW06LF / SW06SF protective stops. The host creates no exit orders.
// Fill assumption: a stop rests until filled, cancelled or expired; a stop paused at the cut-off is not working overnight. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: GxMinutesToNews = minutesToNews() and exitBar on every closed Data1 bar. GxInvalidate stays false and is cleared whenever flat. No break-even, no
// trail, no partial, no adds. GX RollExit FlattenBeforeSplice (default) closes a held position before a contract splice.
//
// ## 13. Exits
// Exit orders: GX. Stop at the midpoint, widened to the cost floor. Target is one weekly-IB range. MaxHoldDays is 2 (Wednesday entry) or 1 (Thursday entry).
// Hard stop: the weekly IB midpoint frozen at the arm, widened to optionalCostFloor(1) ticks from the planned entry when shorter; GX EntryProvided.
// Target: GX SingleTarget, FinalTargetUnit Points, FinalTargetValue = |planned entry +/- TargetRange x W - planned entry|; no-target skip when not at least 1
// tick beyond the planned entry.
// Time exit: the flat-by of the week's last open RTH session (Friday, or the last earlier open weekday; InstrumentFlatCalendar of the Data1 profile, every
// weekday open without a profile). remaining = open sessions after the entry date up to that session: remaining >= 1 -> GX HoldOvernight with MaxHoldDays =
// remaining; remaining 0 -> GX FlatBy (FlatByHHMM -1) that day. Re-set on the fill bar, before exitBar, when the stop fills on a later trading date.
// Invalidation: before the fill, expiry after EntryValidBars complete 60-minute bars from the first send, trigger-passed on the first resend after a pause,
// break-roll, a gate, size-0 or the week's end cancels the pending stop (exitDisarm when GxArmed, logged). No post-fill invalidation exit.
//
// ## 14. Regimes
// Suitable: weeks whose Monday-Tuesday balance is broken and accepted mid-week.
// Unsuitable: holiday Mondays or Tuesdays (no weekly IB), weeks spanning a roll splice, roll-window days, tier-1 news windows.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "SW").
// Engines enabled: F-SESS (tradingDayKey / GlobexDate, sessionClock, IsRthValueBarEt, RthValueEndEt, SessionClock.RthStart), M-DAILY (NeedsDaily,
// DailyConfig.dataStream 2, atrLength 20, atrRestartOnRoll false: logged only), M-EVENT (T1 -2/+10), M-INSTR (cost floor, flat calendar), embedded GX.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10 (no flatten). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; a 60-minute bar is used only once the Data1 bar closing at its end has closed.
// Repaint: Not applicable (closed bars only).
// Survivorship: Not applicable
// Rolls: no entry on a roll-window day (IsRollWindow(day) || rollOn(1)); a week with a ResetBars splice after its first RTH value bar is skipped
// (week-crosses-roll; a pending stop is cancelled, break-roll); ATR14(60m) skips 60-minute bars that span a splice; continuous unadjusted data.
// Data quality: the IB, the 60-minute bars and the pending trigger live in member variables, never deep Bars[k] reads. A 60-minute bucket whose end Data1 bar is
// missing is dropped (the boundary does not move).
// Other: RTH bars are tested by ET close time (IsRthValueBarEt), never IsRth(), so the 09:30 Data1 bar is not in the IB.
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core is fixed; the registered sweep is NarrowIbFilter {false, true} (2 cells), per side.
//
// Input: Side
// Purpose: direction filter (spec 33 section 4 step 8).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly drops the short (downside) setup, ShortOnly the long (upside) setup; a blocked side's HL / LH logs side-off at the arm and uses the week's attempt.
// Interactions: one attempt per week for both sides together; if both sides accept, the first HL / LH to arm wins.
// Fixed or research-tuned: fixed
//
// Input: NarrowIbFilter
// Purpose: trade only weeks whose weekly IB range is narrow (spec 33 section 4 step 2; locked section 14 item 8).
// Default: false (primary = unfiltered)
// Units: true / false
// Range: true, false
// Effect: true skips a week whose W = ibHigh - ibLow is above the median of the previous NarrowLookbackWeeks weekly IB ranges (ib-not-narrow), and every week
// until that many ranges are stored (warmup).
// Interactions: NarrowLookbackWeeks; the history keeps every finished week with a valid IB (cleared at StartCalc).
// Fixed or research-tuned: research-tuned (the registered sweep axis {false, true})
//
// Input: NarrowLookbackWeeks
// Purpose: the number of earlier weekly IB ranges in the narrow-IB median (spec 33 section 8.1).
// Default: 20
// Units: weeks
// Range: 4 to 52 (outside is invalid: an Error line, no trades this run)
// Effect: a larger value uses a longer history for the median and a longer warmup when NarrowIbFilter is on.
// Interactions: used only when NarrowIbFilter is true (the IB line still logs the median when enough weeks are stored).
// Fixed or research-tuned: fixed
//
// Input: Delta60AtrLong
// Purpose: the long acceptance margin beyond ibHigh (spec 33 section 4 step 3; locked section 14 item 2).
// Default: 0.10
// Units: multiple of ATR14(60m) (not a percentage)
// Range: 0 or more (a negative value is invalid: an Error line, no trades this run)
// Effect: delta60 = max(2 ticks, Delta60AtrLong x ATR14(60m)); an acceptance close must be strictly above ibHigh + delta60.
// Interactions: ATR14(60m) from complete RTH 60-minute bars; the 2-tick floor applies at 0.
// Fixed or research-tuned: fixed
//
// Input: Delta60AtrShort
// Purpose: the short acceptance margin below ibLow (spec 33 section 5a).
// Default: 0.10
// Units: multiple of ATR14(60m) (not a percentage)
// Range: 0 or more (a negative value is invalid: an Error line, no trades this run)
// Effect: delta60 = max(2 ticks, Delta60AtrShort x ATR14(60m)); an acceptance close must be strictly below ibLow - delta60.
// Interactions: ATR14(60m) from complete RTH 60-minute bars; the 2-tick floor applies at 0.
// Fixed or research-tuned: fixed
//
// Input: EntryValidBarsLong
// Purpose: the life of the pending long buy-stop (spec 33 section 4 step 5; locked section 14 item 5).
// Default: 2
// Units: complete RTH 60-minute bars closed after the first send
// Range: 1 to 6 (outside is invalid: an Error line, no trades this run)
// Effect: the pending stop is cancelled (expired) on the Data1 bar that completes the EntryValidBarsLong-th 60-minute bar after the first send; paused
// overnight bars do not count.
// Interactions: the cut-off pause; trigger-passed, break-roll, the gates and the week's end also cancel it.
// Fixed or research-tuned: fixed
//
// Input: EntryValidBarsShort
// Purpose: the life of the pending short sell-stop (spec 33 section 5a).
// Default: 2
// Units: complete RTH 60-minute bars closed after the first send
// Range: 1 to 6 (outside is invalid: an Error line, no trades this run)
// Effect: the pending stop is cancelled (expired) on the Data1 bar that completes the EntryValidBarsShort-th 60-minute bar after the first send; paused
// overnight bars do not count.
// Interactions: the cut-off pause; trigger-passed, break-roll, the gates and the week's end also cancel it.
// Fixed or research-tuned: fixed
//
// Input: TargetRangeLong
// Purpose: the long target distance (spec 33 section 5; locked section 14 item 6).
// Default: 1.0
// Units: multiple of the weekly IB range W (not a percentage)
// Range: greater than 0 (0 or less is invalid: an Error line, no trades this run)
// Effect: the long target is the planned entry + TargetRangeLong x W; a target not at least 1 tick above the planned entry skips no-target.
// Interactions: W = ibHigh - ibLow; the stop sits at the IB midpoint.
// Fixed or research-tuned: fixed (catalogue SW-06)
//
// Input: TargetRangeShort
// Purpose: the short target distance (spec 33 section 5a).
// Default: 1.0
// Units: multiple of the weekly IB range W (not a percentage)
// Range: greater than 0 (0 or less is invalid: an Error line, no trades this run)
// Effect: the short target is the planned entry - TargetRangeShort x W; a target not at least 1 tick below the planned entry skips no-target.
// Interactions: W = ibHigh - ibLow; the stop sits at the IB midpoint.
// Fixed or research-tuned: fixed (catalogue SW-06)
//
// Input: NewsExitMinutes
// Purpose: the pre-release exit and entry block (programme overview section 7.6).
// Default: 0 (off)
// Units: minutes before a tier-1 release
// Range: 0 to 120 (outside is invalid: an Error line, no trades this run)
// Effect: GX exits an open trade within NewsExitMinutes of a tier-1 release; no stop is armed inside that window (news skip) and a pending stop is cancelled.
// Interactions: the event calendar (enabled in Create); EventBlackout -2/+10 blocks entries independently.
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: entry cut-off before the flat-by (catalogue 2.1 "no new entries after 15:30").
// Default: 25 minutes
// Units: minutes
// Range: 0 or more (0 = off; a negative value is invalid: an Error line, no trades this run)
// Effect: no entry order is sent when its fill bar would end within this many minutes of the date-aware flat-by cutoff; an HL / LH at the cut-off is not armed
// and keeps the week's attempt, and a pending stop pauses (not cancelled) until the next RTH open of the week.
// Interactions: GxConfig.FlatByHHMM -1 (session end - 5 min, early-close aware); the 09:30-09:45 opening block also pauses resends.
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview section 7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset.
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1; AdvDataStream 0 or a Data index.
// Effect: sets the entry size through proposeSize(side, entry, structuralStop, widenedStop). ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: on the 1-minute + daily research chart the daily series is Data2 (AdvDataStream = 2); in Portfolio Trader the caps use pm.book and the MM may lower or deny q (M-PORT); q < 1 skips (size-0), never a forced 1.
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-11-15 (kept for the 2026-12-28 rebuild). No result for this file has been read.
// catalogue-default: judge this file by its catalogue kill (<= K-RT, random Wednesday / Thursday entries in the same direction with the same bracket and hold), catalogue section 2.3. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/Sw06Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified.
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
// journalArm name: SW06LE / SW06SE.
// logSignal tag: SW-06
// Skip / flatten lines: SW-06 CFG / IB / ACCEPT / SIGNAL / FILL / ARM / EXIT, and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the CFG / IB / ACCEPT / SIGNAL / FILL and skip lines). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together,
// also rename the internal _Sw06Rules, _Sw06Hour, _Sw06HourBuilder, _Sw06Atr, _Sw06HourResult and _Sw06Week.
// The pure rules (_Sw06Rules, _Sw06HourBuilder, _Sw06Atr, _Sw06Week) compile off-MC under SW06_OFFMC for tests/Sw06Tests; the strategy class is behind #if !SW06_OFFMC.
// No sandbox file derives from this class.
// IOG is disabled.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>One complete RTH-aligned 60-minute bar built from closed Data1 bars (spec 33 sections 2-3): bar k covers (RTH start + 60(k-1), RTH start + 60k] ET.
	/// StartBar / EndBar are Bars.FullSymbolData numbers: StartBar is the previous complete hour's last Data1 bar (so the true range's prior-close link is covered by
	/// the roll test), or the hour's own first Data1 bar when there is no previous hour.</summary>
	internal struct _Sw06Hour
	{
		public DateTime Day;
		public TimeSpan EndEt;
		public double Open, High, Low, Close;
		public int StartBar, EndBar;
	}

	/// <summary>SW-06 rules that do not touch MultiCharts (spec 33 sections 2-5a, 8, 9). tests/Sw06Tests compiles this file with SW06_OFFMC.</summary>
	internal static class _Sw06Rules
	{
		public const int MinLookback = 4, MaxLookback = 52, MinValidBars = 1, MaxValidBars = 6, MaxNewsExit = 120;
		/// <summary>The shared 09:30-09:45 opening block (Prog 7.6a): 15 minutes after the RTH start.</summary>
		public static readonly TimeSpan OpeningBlockLength = TimeSpan.FromMinutes(15);

		/// <summary>Section 3: the week key is the Monday of the trading (Globex) date's week.</summary>
		public static DateTime WeekKey(DateTime globexDate)
		{
			DateTime d = globexDate.Date;
			int back = ((int)d.DayOfWeek + 6) % 7;
			return d.AddDays(-back);
		}

		/// <summary>Section 4 step 2 (locked item 1): Monday and Tuesday build the weekly IB.</summary>
		public static bool IbDay(DayOfWeek d) { return d == DayOfWeek.Monday || d == DayOfWeek.Tuesday; }

		/// <summary>Section 4 steps 3-4: acceptance and the HL / LH run on Wednesday and Thursday 60-minute bars.</summary>
		public static bool SignalDay(DayOfWeek d) { return d == DayOfWeek.Wednesday || d == DayOfWeek.Thursday; }

		/// <summary>Section 4 step 2: the IB is final once a Wednesday-or-later trading date starts, or on Tuesday's RTH value-end bar.</summary>
		public static bool IbFinalBar(DayOfWeek d, bool rthValueBar, TimeSpan closeEt, TimeSpan rthValueEnd)
		{
			if (d == DayOfWeek.Wednesday || d == DayOfWeek.Thursday || d == DayOfWeek.Friday) return true;
			return d == DayOfWeek.Tuesday && rthValueBar && closeEt >= rthValueEnd;
		}

		/// <summary>Section 2: the end of the RTH-aligned 60-minute bucket holding an RTH value bar closing at closeEt (strictly after rthStart).</summary>
		public static TimeSpan BucketEnd(TimeSpan closeEt, TimeSpan rthStart)
		{
			int m = (int)Math.Round((closeEt - rthStart).TotalMinutes);
			int k = Math.Max(1, (m + 59) / 60);
			return rthStart + TimeSpan.FromMinutes(60 * k);
		}

		/// <summary>Section 2 (G4b): a bucket is a complete 60-minute bar only when it ends at or before the RTH value end (the 15:30-16:00 stub and buckets cut
		/// short by an early close or halt are not complete).</summary>
		public static bool CompleteBucket(TimeSpan bucketEnd, TimeSpan rthValueEnd) { return bucketEnd <= rthValueEnd; }

		/// <summary>Section 4 step 6: the shared opening block, ET close before RTH start + 15 minutes (09:45 on ES / NQ).</summary>
		public static bool OpeningBlock(TimeSpan closeEt, TimeSpan rthStart) { return closeEt < rthStart + OpeningBlockLength; }

		/// <summary>Sections 3 and 7 (G6): a span (startBar, endBar] crosses a roll when some ResetBars entry r has startBar &lt; r &lt;= endBar.</summary>
		public static bool SpansRoll(IList<int> resets, int startBar, int endBar)
		{
			if (resets == null || startBar < 0) return false;
			for (int i = 0; i < resets.Count; i++)
				if (resets[i] > startBar && resets[i] <= endBar) return true;
			return false;
		}

		/// <summary>Section 3: the true range of a 60-minute bar against the previous complete 60-minute close (high - low when there is none).</summary>
		public static double TrueRange(double high, double low, double prevClose)
		{
			if (double.IsNaN(prevClose)) return high - low;
			return Math.Max(high, prevClose) - Math.Min(low, prevClose);
		}

		/// <summary>Section 4 step 3 (locked item 2): delta60 = max(2 ticks, mult x ATR14(60m)); NaN while ATR14(60m) is NaN.</summary>
		public static double Delta60(double atr60, double mult, double tick)
		{
			if (double.IsNaN(atr60)) return double.NaN;
			return Math.Max(2 * tick, mult * atr60);
		}

		/// <summary>Section 4 step 3 / 5a: an acceptance close is strictly beyond the IB edge + delta60 (short: below ibLow - delta60).</summary>
		public static bool AcceptClose(int side, double close, double ibHigh, double ibLow, double delta60)
		{
			if (double.IsNaN(delta60)) return false;
			return side > 0 ? close > ibHigh + delta60 : close < ibLow - delta60;
		}

		/// <summary>Section 4 step 4 / 5a (locked item 4): HL = low strictly above the previous complete 60-minute low and strictly above ibHigh
		/// (LH = high strictly below the previous high and strictly below ibLow).</summary>
		public static bool HigherLow(int side, double high, double low, double prevHigh, double prevLow, double ibHigh, double ibLow)
		{
			return side > 0 ? low > prevLow && low > ibHigh : high < prevHigh && high < ibLow;
		}

		/// <summary>Section 4 step 5 / 5a (locked item 5): buy-stop 1 tick above the HL bar's high (short: sell-stop 1 tick below the LH bar's low).</summary>
		public static double Trigger(int side, double high, double low, double tick) { return side > 0 ? high + tick : low - tick; }

		public static double Mid(double ibHigh, double ibLow) { return (ibHigh + ibLow) / 2; }
		public static double Width(double ibHigh, double ibLow) { return ibHigh - ibLow; }

		/// <summary>Section 5 (locked item 6): the target, planned entry +/- mult x W.</summary>
		public static double Target(int side, double entry, double width, double mult) { return side > 0 ? entry + mult * width : entry - mult * width; }

		/// <summary>The cost floor: the stop at least floorDist from the planned entry (long min, short max); 0 leaves the stop unchanged.</summary>
		public static double Widen(int side, double entry, double stop, double floorDist)
		{
			if (!(floorDist > 0)) return stop;
			return side > 0 ? Math.Min(stop, entry - floorDist) : Math.Max(stop, entry + floorDist);
		}

		/// <summary>Section 5: the stop at least 1 tick on the protective side of the planned entry, else stop-beyond-entry.</summary>
		public static bool StopOk(int side, double entry, double stop, double tick)
		{
			if (double.IsNaN(entry) || double.IsNaN(stop)) return false;
			double eps = tick * 1e-6;
			return side > 0 ? stop <= entry - tick + eps : stop >= entry + tick - eps;
		}

		/// <summary>Section 5: the target at least 1 tick beyond the planned entry, else no-target.</summary>
		public static bool TargetOk(int side, double target, double entry, double tick)
		{
			if (double.IsNaN(target) || double.IsNaN(entry)) return false;
			double eps = tick * 1e-6;
			return side > 0 ? target >= entry + tick - eps : target <= entry - tick + eps;
		}

		/// <summary>Section 4 step 5 and section 5 (NB2): the Data1 close at or beyond the trigger (long at or above, short at or below).</summary>
		public static bool TriggerPassed(int side, double close, double trigger) { return side > 0 ? close >= trigger : close <= trigger; }

		/// <summary>Section 5: the resting stop expires once validBars complete 60-minute bars have closed after the first send.</summary>
		public static bool Expired(int barsSinceSend, int validBars) { return barsSinceSend >= validBars; }

		/// <summary>Side input as booleans: LongOnly blocks the short side, ShortOnly the long side.</summary>
		public static bool SideOff(int side, bool longAllowed, bool shortAllowed) { return side > 0 ? !longAllowed : side < 0 && !shortAllowed; }

		/// <summary>The median of the last n values of history (NaN when fewer than n).</summary>
		public static double Median(IList<double> history, int n)
		{
			if (history == null || n < 1 || history.Count < n) return double.NaN;
			var v = new List<double>(n);
			for (int i = history.Count - n; i < history.Count; i++) v.Add(history[i]);
			v.Sort();
			return n % 2 == 1 ? v[n / 2] : (v[n / 2 - 1] + v[n / 2]) / 2;
		}

		/// <summary>Section 4 step 2 (locked item 8): with the filter on, the week qualifies only when W &lt;= the median of the previous lookback weekly IB ranges.
		/// Null when the week qualifies (or the filter is off), "warmup" when fewer than lookback ranges are stored, else "ib-not-narrow".</summary>
		public static string NarrowCheck(bool filterOn, double width, IList<double> history, int lookback, out double median)
		{
			median = Median(history, lookback);
			if (!filterOn) return null;
			if (double.IsNaN(median)) return "warmup";
			return width <= median ? null : "ib-not-narrow";
		}

		/// <summary>Section 5 Time exit (B1, O2): the open RTH sessions strictly after the entry date up to and including the week's last open session (Friday,
		/// or the last earlier open weekday). closed(d) is InstrumentFlatCalendar.Of(profile.calendar, d).Closed, or always false without a profile.</summary>
		public static int RemainingSessions(DateTime entryDate, DateTime weekKey, Func<DateTime, bool> closed)
		{
			DateTime friday = weekKey.Date.AddDays(4);
			int n = 0;
			for (DateTime d = entryDate.Date.AddDays(1); d <= friday; d = d.AddDays(1))
			{
				if (d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday) continue;
				if (closed != null && closed(d)) continue;
				n++;
			}
			return n;
		}

		public static string Clock(TimeSpan t) { return t.ToString(@"hh\:mm", CultureInfo.InvariantCulture); }

		public static string Num(double v)
		{
			if (double.IsNaN(v)) return "NaN";
			if (double.IsInfinity(v)) return v > 0 ? "+inf" : "-inf";
			return Math.Round(v, 6).ToString("0.######", CultureInfo.InvariantCulture);
		}

		/// <summary>StartCalc validation of the strategy inputs (spec 33 section 8.1 ranges). Empty when every input is valid.</summary>
		public static List<string> InputProblems(int lookback, double deltaLong, double deltaShort, int validLong, int validShort, double targetLong, double targetShort,
			int newsExitMinutes, int noEntryMinutes)
		{
			var bad = new List<string>();
			if (lookback < MinLookback || lookback > MaxLookback) bad.Add("NarrowLookbackWeeks(" + lookback + ") must be 4 to 52");
			if (double.IsNaN(deltaLong) || deltaLong < 0) bad.Add("Delta60AtrLong(" + Num(deltaLong) + ") must be >= 0");
			if (double.IsNaN(deltaShort) || deltaShort < 0) bad.Add("Delta60AtrShort(" + Num(deltaShort) + ") must be >= 0");
			if (validLong < MinValidBars || validLong > MaxValidBars) bad.Add("EntryValidBarsLong(" + validLong + ") must be 1 to 6");
			if (validShort < MinValidBars || validShort > MaxValidBars) bad.Add("EntryValidBarsShort(" + validShort + ") must be 1 to 6");
			if (double.IsNaN(targetLong) || !(targetLong > 0)) bad.Add("TargetRangeLong(" + Num(targetLong) + ") must be > 0");
			if (double.IsNaN(targetShort) || !(targetShort > 0)) bad.Add("TargetRangeShort(" + Num(targetShort) + ") must be > 0");
			if (newsExitMinutes < 0 || newsExitMinutes > MaxNewsExit) bad.Add("NewsExitMinutes(" + newsExitMinutes + ") must be 0 to 120");
			if (noEntryMinutes < 0) bad.Add("NoEntryMinutesBeforeFlat(" + noEntryMinutes + ") must be >= 0");
			return bad;
		}
	}

	/// <summary>Sections 2-3: builds complete RTH-aligned 60-minute bars from closed RTH value Data1 bars. A bucket completes on the Data1 bar whose ET close
	/// equals its end, when that end is at or before the RTH value end; a missing end bar or a partial bucket (the 15:30-16:00 stub, an early close) is dropped.</summary>
	internal sealed class _Sw06HourBuilder
	{
		private bool m_has;
		private DateTime m_day;
		private TimeSpan m_end;
		private double m_o, m_h, m_l, m_c;
		private int m_first;
		private int m_lastEndBar = -1;

		public _Sw06HourBuilder() { Reset(); }

		public void Reset() { m_has = false; m_day = DateTime.MinValue; m_end = TimeSpan.Zero; m_o = m_h = m_l = m_c = double.NaN; m_first = -1; m_lastEndBar = -1; }

		/// <summary>One closed RTH value Data1 bar. True with the completed hour when this bar closes a complete bucket.</summary>
		public bool Add(DateTime day, TimeSpan closeEt, TimeSpan rthStart, TimeSpan rthValueEnd, double open, double high, double low, double close, int barNo, out _Sw06Hour hour)
		{
			hour = new _Sw06Hour();
			TimeSpan end = _Sw06Rules.BucketEnd(closeEt, rthStart);
			if (!m_has || day != m_day || end != m_end)
			{
				m_has = true; m_day = day; m_end = end;
				m_o = open; m_h = high; m_l = low; m_first = barNo;
			}
			else { m_h = Math.Max(m_h, high); m_l = Math.Min(m_l, low); }
			m_c = close;
			if (closeEt != end || !_Sw06Rules.CompleteBucket(end, rthValueEnd)) return false;
			hour.Day = day; hour.EndEt = end; hour.Open = m_o; hour.High = m_h; hour.Low = m_l; hour.Close = m_c;
			hour.StartBar = m_lastEndBar >= 0 ? m_lastEndBar : m_first; hour.EndBar = barNo;
			m_lastEndBar = barNo; m_has = false;
			return true;
		}
	}

	/// <summary>Section 3: ATR14(60m), the mean true range of the last 14 complete RTH 60-minute bars across sessions; a bar that spans a roll is skipped.</summary>
	internal sealed class _Sw06Atr
	{
		public const int Length = 14;
		private readonly Queue<double> m_tr = new Queue<double>();
		private double m_sum, m_prevClose = double.NaN;

		public void Reset() { m_tr.Clear(); m_sum = 0; m_prevClose = double.NaN; }

		/// <summary>Adds a complete hour (spansRoll: the hour's (StartBar, EndBar] crosses a ResetBars entry, so its range is not used).</summary>
		public void Add(double high, double low, double close, bool spansRoll)
		{
			if (!spansRoll)
			{
				double tr = _Sw06Rules.TrueRange(high, low, m_prevClose);
				m_tr.Enqueue(tr); m_sum += tr;
				if (m_tr.Count > Length) m_sum -= m_tr.Dequeue();
			}
			m_prevClose = close;
		}

		public double Value { get { return m_tr.Count < Length ? double.NaN : m_sum / Length; } }
		public int Count { get { return m_tr.Count; } }
	}

	/// <summary>What one complete 60-minute bar did to the week (section 4 steps 3-4).</summary>
	internal struct _Sw06HourResult
	{
		public bool AcceptLong, AcceptShort, HlLong, HlShort, Warmup;
		public double Delta60;
	}

	/// <summary>The week's SW-06 state (spec 33 section 4 steps 1-8, section 5 pending lifecycle): the weekly IB, the skip state, acceptance per side, the
	/// previous complete 60-minute bar, the one attempt and the pending stop's life.</summary>
	internal sealed class _Sw06Week
	{
		public DateTime Key { get; private set; }
		public double IbHigh { get; private set; }
		public double IbLow { get; private set; }
		public bool MondayRth { get; private set; }
		public bool TuesdayRth { get; private set; }
		public bool IbFinal { get; private set; }
		public bool IbValid { get; private set; }
		/// <summary>no-weekly-ib, ib-not-narrow or warmup (narrow filter); null when the week may trade.</summary>
		public string Skip { get; private set; }
		/// <summary>A ResetBars splice fell after the week's first RTH value bar (week-crosses-roll).</summary>
		public bool Crossed { get; private set; }
		/// <summary>Bars.FullSymbolData number of the week's first RTH value bar (-1 before it).</summary>
		public int FirstBar { get; private set; }
		public double NarrowMedian { get; private set; }
		public int CountLong { get; private set; }
		public int CountShort { get; private set; }
		public bool AcceptedLong { get; private set; }
		public bool AcceptedShort { get; private set; }
		public bool HasPrev { get; private set; }
		public double PrevHigh { get; private set; }
		public double PrevLow { get; private set; }
		public bool Used { get; private set; }
		public bool Pending { get; private set; }
		public bool Paused { get; private set; }
		public int Side { get; private set; }
		public double Trigger { get; private set; }
		public double Stop { get; private set; }
		public double Target { get; private set; }
		public DateTime ArmDay { get; private set; }
		public int BarsSinceSend { get; private set; }

		public _Sw06Week() { Reset(); }

		public void Reset()
		{
			Key = DateTime.MinValue; IbHigh = IbLow = NarrowMedian = PrevHigh = PrevLow = Trigger = Stop = Target = double.NaN;
			MondayRth = TuesdayRth = IbFinal = IbValid = Crossed = AcceptedLong = AcceptedShort = HasPrev = Used = Pending = Paused = false;
			Skip = null; FirstBar = -1; CountLong = CountShort = Side = BarsSinceSend = 0; ArmDay = DateTime.MinValue;
		}

		/// <summary>Section 4 step 1: a new week key starts a fresh state; true when the week changed.</summary>
		public bool Roll(DateTime key)
		{
			if (key == Key) return false;
			Reset(); Key = key;
			return true;
		}

		public bool Blocked { get { return Skip != null || Crossed; } }
		public double Mid { get { return _Sw06Rules.Mid(IbHigh, IbLow); } }
		public double Width { get { return _Sw06Rules.Width(IbHigh, IbLow); } }

		/// <summary>Section 4 step 2: one closed RTH value Data1 bar of the week (the first one stamps FirstBar); Monday and Tuesday bars build the IB.</summary>
		public void AddRthBar(DayOfWeek dow, double high, double low, int barNo)
		{
			if (FirstBar < 0) FirstBar = barNo;
			if (IbFinal || !_Sw06Rules.IbDay(dow)) return;
			if (dow == DayOfWeek.Monday) MondayRth = true; else TuesdayRth = true;
			IbHigh = double.IsNaN(IbHigh) ? high : Math.Max(IbHigh, high);
			IbLow = double.IsNaN(IbLow) ? low : Math.Min(IbLow, low);
		}

		/// <summary>Section 4 step 2: the IB is final; valid only when Monday and Tuesday both had RTH value bars, then the narrow-IB filter.</summary>
		public void FinalizeIb(bool narrowOn, IList<double> history, int lookback)
		{
			IbFinal = true;
			IbValid = MondayRth && TuesdayRth && !double.IsNaN(IbHigh) && !double.IsNaN(IbLow);
			if (!IbValid) { Skip = "no-weekly-ib"; return; }
			double med;
			Skip = _Sw06Rules.NarrowCheck(narrowOn, Width, history, lookback, out med);
			NarrowMedian = med;
		}

		/// <summary>Section 7 (G6): the week crosses a roll splice from here on.</summary>
		public void MarkCrossed() { Crossed = true; }

		/// <summary>Sections 4 steps 3-4 / 5a: one complete 60-minute bar. The HL / LH is offered for a side accepted on an earlier bar (the previous bar may be the
		/// acceptance bar), then the acceptance counts update (two consecutive closes beyond the edge + delta60; a bar that is not one resets the count; latched).</summary>
		public _Sw06HourResult OnHour(DayOfWeek dow, double high, double low, double close, double atr60, double tick, double multLong, double multShort)
		{
			var r = new _Sw06HourResult { Delta60 = double.NaN };
			if (IbFinal && !Blocked && _Sw06Rules.SignalDay(dow))
			{
				if (HasPrev)
				{
					if (AcceptedLong && _Sw06Rules.HigherLow(+1, high, low, PrevHigh, PrevLow, IbHigh, IbLow)) r.HlLong = true;
					if (AcceptedShort && _Sw06Rules.HigherLow(-1, high, low, PrevHigh, PrevLow, IbHigh, IbLow)) r.HlShort = true;
				}
				if (double.IsNaN(atr60)) { r.Warmup = true; CountLong = CountShort = 0; }
				else
				{
					double dl = _Sw06Rules.Delta60(atr60, multLong, tick), ds = _Sw06Rules.Delta60(atr60, multShort, tick);
					CountLong = _Sw06Rules.AcceptClose(+1, close, IbHigh, IbLow, dl) ? CountLong + 1 : 0;
					CountShort = _Sw06Rules.AcceptClose(-1, close, IbHigh, IbLow, ds) ? CountShort + 1 : 0;
					if (CountLong >= 2 && !AcceptedLong) { AcceptedLong = true; r.AcceptLong = true; }
					if (CountShort >= 2 && !AcceptedShort) { AcceptedShort = true; r.AcceptShort = true; }
					r.Delta60 = r.AcceptShort && !r.AcceptLong ? ds : dl;
				}
			}
			HasPrev = true; PrevHigh = high; PrevLow = low;
			return r;
		}

		/// <summary>Arms the stop entry: the attempt is used here; the entry life counts complete 60-minute bars from this send.</summary>
		public void Arm(int side, double trigger, double stop, double target, DateTime day)
		{
			Used = true; Pending = true; Paused = false; Side = side; Trigger = trigger; Stop = stop; Target = target; ArmDay = day; BarsSinceSend = 0;
		}

		/// <summary>Uses the week's attempt without a resting stop (a skip at the arm).</summary>
		public void Spend() { Used = true; }
		/// <summary>Cancels the pending stop; the attempt stays used.</summary>
		public void Cancel() { Pending = false; Paused = false; Used = true; }
		public void Filled() { Pending = false; Paused = false; Used = true; }
		/// <summary>A complete 60-minute bar while the stop is pending (after the first send).</summary>
		public void HourWhilePending() { if (Pending) BarsSinceSend++; }
		/// <summary>Section 5 (G5): the stop is not re-sent (cut-off, outside RTH or the opening block); it is not cancelled.</summary>
		public void Pause() { if (Pending) Paused = true; }
		/// <summary>Section 5 (NB2): the first resend after a pause; true when the stop was paused.</summary>
		public bool Resume() { bool p = Paused; Paused = false; return p; }
	}
}

#if !SW06_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _SW_06_WeeklyIBMon : _VolumeProfileFuturesBase
	{
		// Spec 33 section 8.1: typed nested enum.
		public enum ESide { Both, LongOnly, ShortOnly }      // default Both

		private const string ID = "SW-06";
		private const string RulesVersion = "spec33-rev1.3";
		private const int DailyDs = 2;                       // Data2 = 1-day: M-DAILY (and ThreeCap through AdvDataStream = 2); locked section 14 item 3

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public ESide Side { get; set; }
		[Input] public bool NarrowIbFilter { get; set; }
		[Input] public int NarrowLookbackWeeks { get; set; }
		[Input] public double Delta60AtrLong { get; set; }
		[Input] public double Delta60AtrShort { get; set; }
		[Input] public int EntryValidBarsLong { get; set; }
		[Input] public int EntryValidBarsShort { get; set; }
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

		public _SW_06_WeeklyIBMon(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Side = ESide.Both;
			NarrowIbFilter = false; NarrowLookbackWeeks = 20;
			Delta60AtrLong = 0.10; Delta60AtrShort = 0.10;
			EntryValidBarsLong = 2; EntryValidBarsShort = 2;
			TargetRangeLong = 1.0; TargetRangeShort = 1.0;
			NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "SW"; } }

		private IOrderPriced m_leStp, m_seStp;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_invalid, m_cfgLogged, m_floorResolved;
		private int m_floorTicks;
		private readonly _Sw06Week m_week = new _Sw06Week();
		private readonly _Sw06HourBuilder m_hours = new _Sw06HourBuilder();
		private readonly _Sw06Atr m_atr = new _Sw06Atr();
		private readonly List<double> m_ibHistory = new List<double>();   // finished weeks' valid IB ranges (narrow-IB median)
		private _Sw06HourResult m_evt;
		private _Sw06Hour m_hour;
		private bool m_newHour;

		// Pending stop entry (spec 33 section 5).
		private bool m_armed;
		private int m_restQty, m_hold;
		private double m_pWidened = double.NaN;

		// Trade state.
		private bool m_inTrade;
		private int m_side, m_tradeQty;
		private DateTime m_fillDay = DateTime.MinValue;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR;

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			NeedsDaily = true; DailyConfig.dataStream = 2; DailyConfig.atrLength = 20; DailyConfig.atrRestartOnRoll = false;   // M-DAILY from the Data2 daily series (locked section 14 item 3)
			GxOrderPrefix = "SW06"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650)
			m_leStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "SW06LE", EOrderAction.Buy));
			m_seStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "SW06SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			NeedsDaily = true; DailyConfig.dataStream = 2; DailyConfig.atrRestartOnRoll = false;   /* owner 2026-11-16: carry the 20-day ATR over the roll (PR #46); _CustomSignal reads NeedsDaily / DailyConfig.dataStream inside base.StartCalc, so they are re-applied first */ DailyConfig.atrLength = 20;
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _Sw06Rules.InputProblems(NarrowLookbackWeeks, Delta60AtrLong, Delta60AtrShort, EntryValidBarsLong, EntryValidBarsShort, TargetRangeLong, TargetRangeShort,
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
			m_week.Reset(); m_hours.Reset(); m_atr.Reset(); m_ibHistory.Clear();
			m_evt = new _Sw06HourResult(); m_hour = new _Sw06Hour(); m_newHour = false;
			m_armed = false; m_restQty = 0; m_hold = 0; m_pWidened = double.NaN;
			resetTrade();
		}

		private void resetTrade()
		{
			m_inTrade = false; m_side = 0; m_tradeQty = 0; m_fillDay = DateTime.MinValue;
			m_fill = 0; m_mfe = 0; m_mae = 0; m_oneR = 0;
		}

		// Coder 2026-11-22 (Analyst native retest of #152: entries filled after the flat-by cutoff): no entry order is sent on or after
		// the cutoff bar (session end minus 5 minutes, early-close aware) until 18:00 ET; an order sent on that bar would fill after the cutoff.
		// Coder 2026-11-22 (owner 22:50 CT): catalogue 2.1 "no new entries after 15:30" as the NoEntryMinutesBeforeFlat input (default 25; 0 = off).
		private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }   // #146 date-aware cutoff

		/// <summary>Spec 33 section 4 intra-bar order: (0) the week reset; (1) the weekly IB, the 60-minute builder, ATR14(60m) and the week's acceptance / HL
		/// state; (2) the fill check (a later-day fill re-sets MaxHoldDays / SessionExit first), GxMinutesToNews, GxInvalidate cleared when flat, exitBar;
		/// (3) the pending-stop lifecycle before any early return; (4) the HL / LH arm.</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();
			DateTime et = ToEastern(Bars.Time[0]);
			TimeSpan closeEt = et.TimeOfDay;
			DateTime day = tradingDayKey(Bars.Time[0]);
			DateTime wk = _Sw06Rules.WeekKey(day);
			if (wk != m_week.Key) newWeek(wk);                        // (0)
			bool rth = IsRthValueBarEt(et);                           // RTH value bar by ET close time (09:30 bar excluded), never IsRth()
			weekBar(day, closeEt, rth);                               // (1)
			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos, day);             // (2) the later-day hold is set before exitBar (O6)
			if (pos != 0) track();
			else if (GxInvalidate) GxInvalidate = false;              // no invalidation exit; cleared whenever flat (_CustomSignal:7534)
			GxMinutesToNews = minutesToNews();
			exitBar();
			if (pos != 0) { afterExitBar(); heldHour(); return; }
			if (m_inTrade) onFlat();
			// Spec 33 section 5 (AV-11:850-851): while flat, armed && !GxArmed = the resting stop filled and was stopped out on the same bar: the week is used.
			if (m_armed && !GxArmed) { m_armed = false; m_restQty = 0; m_week.Cancel(); return; }
			if (m_invalid) return;
			if (m_week.Pending) { pendingBar(day, closeEt, rth); return; }   // (3)
			setupBar(day, closeEt);                                   // (4)
		}

		/// <summary>Section 4 step 1: the finished week's valid IB range goes into the narrow-IB history; a stop still pending while flat is cancelled (the week
		/// ended) and GX disarmed; the IB, acceptance, HL, attempt and pending state start fresh. An open position is not touched.</summary>
		private void newWeek(DateTime wk)
		{
			if (m_week.Key != DateTime.MinValue && m_week.IbValid)
			{
				m_ibHistory.Add(m_week.Width);
				if (m_ibHistory.Count > _Sw06Rules.MaxLookback) m_ibHistory.RemoveAt(0);
			}
			if (m_week.Pending && StrategyInfo.MarketPosition == 0)
			{
				int side = m_week.Side;
				double trig = m_week.Trigger;
				m_week.Cancel();
				m_armed = false; m_restQty = 0;
				if (GxArmed) exitDisarm();
				logSkip("expired", "side(" + side + ") stop(" + _Sw06Rules.Num(trig) + ") still unfilled when the week ended: pending stop cancelled");
			}
			else if (StrategyInfo.MarketPosition == 0 && GxArmed && m_armed) { m_armed = false; m_restQty = 0; exitDisarm(); }
			m_week.Roll(wk);
		}

		/// <summary>Section 4 intra-bar step (1) on every closed Data1 bar: the IB from Monday / Tuesday RTH value bars, IB finalisation (after Tuesday's RTH
		/// value end), the week-crosses-roll latch through ResetBars, the RTH 60-minute builder, ATR14(60m) and the week's acceptance / HL update.</summary>
		private void weekBar(DateTime day, TimeSpan closeEt, bool rth)
		{
			m_newHour = false; m_evt = new _Sw06HourResult();
			DayOfWeek dow = day.DayOfWeek;
			int cur = Bars.FullSymbolData.Current;
			TimeSpan valueEnd = RthValueEndEt(day);
			if (rth) m_week.AddRthBar(dow, Bars.High[0], Bars.Low[0], cur);
			if (!m_week.IbFinal && _Sw06Rules.IbFinalBar(dow, rth, closeEt, valueEnd)) finalizeIb();
			if (!m_week.Crossed && m_week.FirstBar >= 0 && _Sw06Rules.SpansRoll(ResetBars, m_week.FirstBar, cur))
			{
				bool live = m_week.IbFinal && m_week.Skip == null;
				m_week.MarkCrossed();
				if (live && !m_week.Used) logSkip("week-crosses-roll", "week " + wkText() + ": a roll splice (ResetBars) falls after the week's first RTH value bar: no setup this week");
			}
			if (!rth) return;
			_Sw06Hour h;
			if (!m_hours.Add(day, closeEt, SessionClock.RthStart, valueEnd, Bars.Open[0], Bars.High[0], Bars.Low[0], Bars.Close[0], cur, out h)) return;
			m_atr.Add(h.High, h.Low, h.Close, _Sw06Rules.SpansRoll(ResetBars, h.StartBar, h.EndBar));
			m_hour = h; m_newHour = true;
			m_evt = m_week.OnHour(dow, h.High, h.Low, h.Close, m_atr.Value, orderTick(), Delta60AtrLong, Delta60AtrShort);
			if (m_evt.AcceptLong) logAccept(+1);
			if (m_evt.AcceptShort) logAccept(-1);
			if (m_evt.Warmup && !m_week.Used) logSkip("warmup", "week " + wkText() + ": ATR14(60m) not ready (" + m_atr.Count + " of 14 complete 60-minute bars): no acceptance at " + _Sw06Rules.Clock(h.EndEt) + " ET");
		}

		private void finalizeIb()
		{
			m_week.FinalizeIb(NarrowIbFilter, m_ibHistory, NarrowLookbackWeeks);
			string w = wkText();
			if (!m_week.IbValid) { logSkip("no-weekly-ib", "week " + w + ": mondayRth(" + m_week.MondayRth + ") tuesdayRth(" + m_week.TuesdayRth + "): both days need RTH value bars"); return; }
			if (traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, ID + " IB week(" + w + ") ibHigh(" + _Sw06Rules.Num(m_week.IbHigh) + ") ibLow(" + _Sw06Rules.Num(m_week.IbLow) + ") mid(" + _Sw06Rules.Num(m_week.Mid) + ") W(" + _Sw06Rules.Num(m_week.Width)
					+ ") narrowMedian(" + _Sw06Rules.Num(m_week.NarrowMedian) + ") mondayRth(" + m_week.MondayRth + ") tuesdayRth(" + m_week.TuesdayRth + ")");
			if (m_week.Skip == "warmup") logSkip("warmup", "week " + w + ": NarrowIbFilter on, " + m_ibHistory.Count + " of NarrowLookbackWeeks(" + NarrowLookbackWeeks + ") weekly IB ranges stored");
			else if (m_week.Skip == "ib-not-narrow") logSkip("ib-not-narrow", "week " + w + ": W(" + _Sw06Rules.Num(m_week.Width) + ") > median(" + _Sw06Rules.Num(m_week.NarrowMedian) + ") of the previous " + NarrowLookbackWeeks + " weekly IB ranges");
		}

		private string wkText() { return m_week.Key.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }

		/// <summary>In a position: a later HL / LH of an unused week is skipped (position-open, the attempt is used).</summary>
		private void heldHour()
		{
			if (!m_newHour || !(m_evt.HlLong || m_evt.HlShort) || m_week.Used) return;
			m_week.Spend();
			logSkip("position-open", "side(" + (m_evt.HlLong ? 1 : -1) + ") HL / LH at " + _Sw06Rules.Clock(m_hour.EndEt) + " ET while a position is open: attempt used");
		}

		// ---- the setup (spec 33 section 4 steps 4-8, section 5a) ----

		/// <summary>Flat, no stop pending: an HL (LH) on a complete Wednesday / Thursday 60-minute bar arms the stop on that bar's last Data1 bar.</summary>
		private void setupBar(DateTime day, TimeSpan closeEt)
		{
			if (!m_newHour || !(m_evt.HlLong || m_evt.HlShort)) return;
			int side = m_evt.HlLong ? +1 : -1;
			if (m_week.Used) { logSkip("attempt-used", "side(" + side + ") " + (side > 0 ? "HL" : "LH") + " at " + _Sw06Rules.Clock(m_hour.EndEt) + " ET after the week's one attempt"); return; }
			armStop(side, day, closeEt);
		}

		/// <summary>Section 4 steps 5-7: the entry cut-off (does not use the attempt, G5), trigger-passed, side, gates, stop-beyond-entry, no-target, the cost floor,
		/// the sizer; the session exit for the entry day (B1); exitPlan in the same CalcBar as the first Send.</summary>
		private void armStop(int side, DateTime day, TimeSpan closeEt)
		{
			double tick = orderTick();
			double trigger = roundPx(EPriceRole.StopEntry, side > 0, _Sw06Rules.Trigger(side, m_hour.High, m_hour.Low, tick));   // GX spec rev 1.4 §4.14.4 step 1: the stop entry the harder way
			double structural = roundPx(EPriceRole.Stop, side > 0, m_week.Mid);   // GX spec rev 1.4 §4.14.4 step 2: the IB-mid stop away from the entry
			double target = roundPx(EPriceRole.Target, side > 0, _Sw06Rules.Target(side, trigger, m_week.Width, side > 0 ? TargetRangeLong : TargetRangeShort));   // GX spec rev 1.4 §4.14.4 step 5: the target away from the entry
			int hold = holdSessions(day);
			var ctx = new Dictionary<string, string> { { "ibHigh", _Sw06Rules.Num(m_week.IbHigh) }, { "ibLow", _Sw06Rules.Num(m_week.IbLow) }, { "mid", _Sw06Rules.Num(structural) }, { "W", _Sw06Rules.Num(m_week.Width) },
				{ "target", _Sw06Rules.Num(target) }, { "holdDays", hold.ToString(CultureInfo.InvariantCulture) }, { "bar", _Sw06Rules.Clock(closeEt) } };
			if (!entryOpen()) { logSkip("entry-cutoff", "side(" + side + ") bar " + _Sw06Rules.Clock(closeEt) + " ET at or after the entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + "): not armed, the week's attempt is kept"); return; }
			if (_Sw06Rules.OpeningBlock(closeEt, SessionClock.RthStart)) { logSkip("entry-cutoff", "side(" + side + ") bar " + _Sw06Rules.Clock(closeEt) + " ET inside the 09:30-09:45 opening block: not armed, the week's attempt is kept"); return; }
			logSignalLine(side, trigger, structural, target, hold);
			if (_Sw06Rules.TriggerPassed(side, Bars.Close[0], trigger)) { spend(side, trigger, ctx, "trigger-passed", "close(" + _Sw06Rules.Num(Bars.Close[0]) + ") already " + (side > 0 ? "at or above" : "at or below") + " the trigger(" + _Sw06Rules.Num(trigger) + ") at the arm: no stop"); return; }
			if (sideOff(side)) { spend(side, trigger, ctx, "side-off", "blocked by Side(" + Side + ")"); return; }
			string g = gateKey(day);
			if (g != null) { spend(side, trigger, ctx, g, gateDetail(g, day)); return; }
			if (!_Sw06Rules.StopOk(side, trigger, structural, tick)) { spend(side, trigger, ctx, "stop-beyond-entry", "stop mid(" + _Sw06Rules.Num(structural) + ") not at least 1 tick " + (side > 0 ? "below" : "above") + " the planned entry(" + _Sw06Rules.Num(trigger) + ")" + (double.IsNaN(structural) || double.IsInfinity(structural) ? " risk$/ct(n/a: no stop)" : !(side * (trigger - structural) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _Sw06Rules.Num(Math.Abs(trigger - structural) * bpv()) + ")")); return; }
			if (!_Sw06Rules.TargetOk(side, target, trigger, tick)) { spend(side, trigger, ctx, "no-target", "target(" + _Sw06Rules.Num(target) + ") not at least 1 tick " + (side > 0 ? "above" : "below") + " the planned entry(" + _Sw06Rules.Num(trigger) + ")"); return; }
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, side > 0, _Sw06Rules.Widen(side, trigger, structural, m_floorTicks * tick));   // GX spec rev 1.4 §4.14.4 step 3: the widened stop re-rounded
			if (!_Sw06Rules.StopOk(side, trigger, widened, tick)) { spend(side, trigger, ctx, "stop-beyond-entry", "widened stop(" + _Sw06Rules.Num(widened) + ") not at least 1 tick " + (side > 0 ? "below" : "above") + " the planned entry(" + _Sw06Rules.Num(trigger) + ")" + (double.IsNaN(widened) || double.IsInfinity(widened) ? " risk$/ct(n/a: no stop)" : !(side * (trigger - widened) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _Sw06Rules.Num(Math.Abs(trigger - widened) * bpv()) + ")")); return; }   // GX spec rev 1.4 §4.14.4 step 4: StopOk on the rounded structural and the rounded widened stop before proposeSize (the structural check is above)
			int q = proposeSize(side, trigger, structural, widened);
			m_week.Arm(side, trigger, structural, target, day);   // the attempt is used here; the entry life counts from this first send
			if (q < 1) { m_week.Cancel(); sizeZero(side, trigger, widened); signal(side, trigger, widened, ctx, false); return; }
			m_hold = hold; m_pWidened = widened; m_restQty = 0;
			if (!sendStop(q)) return;
			armed(side > 0 ? "SW06LE" : "SW06SE", side, trigger, structural, m_pWidened, q, ctx);
		}

		private void spend(int side, double trigger, Dictionary<string, string> ctx, string key, string detail)
		{
			m_week.Spend();
			logSkip(key, "side(" + side + ") " + detail + ": attempt used");
			signal(side, trigger, double.NaN, ctx, false);
		}

		/// <summary>Section 5 pending lifecycle on a closed Data1 bar while flat (the same-bar fill check already ran): break-roll, expiry after EntryValidBars
		/// complete 60-minute bars, the cut-off / outside-RTH / opening-block pause (G5: not cancelled, not re-sent), the gates other than time, trigger-passed on
		/// the first resend after a pause (NB2), the sizer, then the resend (exitPlan again whenever q != m_restQty || !GxArmed).</summary>
		private void pendingBar(DateTime day, TimeSpan closeEt, bool rth)
		{
			int side = m_week.Side, valid = side > 0 ? EntryValidBarsLong : EntryValidBarsShort;
			double trig = m_week.Trigger;
			if (m_week.Crossed || rollDay(day)) { cancelPending("break-roll", "side(" + side + ") stop(" + _Sw06Rules.Num(trig) + ") pending on a roll (rollOn(1), IsRollWindow(day) or a ResetBars splice this week): cancelled"); return; }
			if (m_newHour)
			{
				m_week.HourWhilePending();
				if (_Sw06Rules.Expired(m_week.BarsSinceSend, valid)) { cancelPending("expired", "side(" + side + ") stop(" + _Sw06Rules.Num(trig) + ") not filled within EntryValidBars(" + valid + ") complete 60-minute bars (bar " + _Sw06Rules.Clock(closeEt) + " ET): cancelled"); return; }
			}
			if (!rth || _Sw06Rules.OpeningBlock(closeEt, SessionClock.RthStart) || !entryOpen()) { m_week.Pause(); return; }   // G5: paused, GxArmed stays
			if (sideOff(side)) { cancelPending("side-off", "side(" + side + ") blocked by Side(" + Side + "): pending stop cancelled"); return; }
			string g = gateKey(day);
			if (g != null) { cancelPending(g, "side(" + side + ") " + gateDetail(g, day) + ": pending stop cancelled, attempt used"); return; }
			if (m_week.Resume() && _Sw06Rules.TriggerPassed(side, Bars.Close[0], trig))
			{
				cancelPending("trigger-passed", "side(" + side + ") close(" + _Sw06Rules.Num(Bars.Close[0]) + ") " + (side > 0 ? "at or above" : "at or below") + " the trigger(" + _Sw06Rules.Num(trig) + ") on the first resend after a pause (bar " + _Sw06Rules.Clock(closeEt) + " ET): not re-sent");
				return;
			}
			int q = proposeSize(side, trig, m_week.Stop, m_pWidened);
			if (q < 1) { cancelPending("size-0", "side(" + side + ") pending stop(" + _Sw06Rules.Num(trig) + ") risk$/ct(" + _Sw06Rules.Num(Math.Abs(trig - m_pWidened) * bpv()) + ") sizer q 0 (see the SIZE line for the binding cap): stop cancelled, attempt used"); return; }
			sendStop(q);
		}

		/// <summary>exitPlan when the quantity changed or GX is not armed, then the stop Send through the entry cut-off.</summary>
		private bool sendStop(int q)
		{
			int side = m_week.Side;
			string name = side > 0 ? "SW06LE" : "SW06SE";
			double trigger = m_week.Trigger;
			if (q != m_restQty || !GxArmed)
			{
				configureGx(trigger, m_week.Target);
				double gxStop = exitPlan(side > 0, trigger, m_week.Stop, q, market(m_week.Stop), name);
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
			m_week.Cancel();
			m_armed = false; m_restQty = 0;
			if (GxArmed) exitDisarm();
			logSkip(key, detail);
		}

		private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }   // spec 33 section 4 step 6 / section 7 (PS-24:763)

		/// <summary>The entry gates of spec 33 section 4 step 6 other than time of day (roll window, EventBlackout, news window): null when open, else the skip key.</summary>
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
			if (key == "roll-window") return "trading day " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " is a roll-window day (G0-c)";
			if (key == "event-blackout") return "tier-1 blackout -2/+10 at " + _Sw06Rules.Clock(et) + " ET";
			return "minutesTo(" + _Sw06Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + ")";
		}

		private bool sideOff(int side) { return _Sw06Rules.SideOff(side, Side != ESide.ShortOnly, Side != ESide.LongOnly); }

		// ---- GX (spec 33 section 5) ----

		/// <summary>Section 5 Time exit (B1, O2): open RTH sessions after the entry date up to the week's last open RTH session (InstrumentFlatCalendar).</summary>
		private int holdSessions(DateTime entryDay) { return _Sw06Rules.RemainingSessions(entryDay, m_week.Key, closedDay); }

		/// <summary>Section 5 (O2): a weekday is closed when the Data1 profile's calendar says so; no profile (or a failing lookup) counts every weekday as open, as gxFlatDay.</summary>
		private bool closedDay(DateTime d)
		{
			InstrumentProfile p = null;
			try { p = InstrumentProfileOf(1); } catch (Exception) { p = null; }
			if (p == null) return false;
			try { return InstrumentFlatCalendar.Of(p.calendar, d).Closed; } catch (Exception) { return false; }
		}

		/// <summary>Section 5 Time exit: remaining &gt;= 1 holds overnight with MaxHoldDays = remaining; remaining 0 (the week's last open session) exits at that
		/// day's flat-by (MaxHoldDays 0 under HoldOvernight would never fire).</summary>
		private void applyHold()
		{
			if (m_hold >= 1)
			{
				GxConfig.SessionExit = ESessionExit.HoldOvernight;
				GxConfig.MaxHoldDays = m_hold;
			}
			else
			{
				GxConfig.SessionExit = ESessionExit.FlatBy;
				GxConfig.MaxHoldDays = 0;
			}
			GxConfig.FlatByHHMM = -1;   // the flat-by: session end - 5 min, early-close aware
		}

		private void configureGx(double plannedEntry, double target)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.TargetMode = ETargetMode.SingleTarget; GxConfig.T1Value = 0;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);   // planned entry +/- TargetRange x W
			GxConfig.TrailMode = ETrailMode.None;
			applyHold();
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
			mkt.EntryStop = structural; mkt.SignalLow = m_hour.Low; mkt.SignalHigh = m_hour.High;   // the HL / LH 60-minute bar
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);   // Data1 minutes: GX steps on every closed Data1 bar
			return mkt;
		}

		// ---- position ----

		/// <summary>The fill bar, before exitBar: a fill on a later trading date than the arm re-sets MaxHoldDays / SessionExit for the fill date (O6).</summary>
		private void onFill(int pos, DateTime day)
		{
			m_inTrade = true;
			m_side = pos > 0 ? +1 : -1;
			bool wasPending = m_week.Pending;
			DateTime armDay = m_week.ArmDay;
			if (wasPending) m_week.Filled();
			m_armed = false; m_restQty = 0;
			m_fill = StrategyInfo.AvgEntryPrice; m_fillDay = day;
			m_mfe = 0; m_mae = 0; m_netAtEntry = NetProfit;
			if (wasPending && day != armDay)
			{
				m_hold = holdSessions(day);
				applyHold();
				if (traceOn(ETraceLevel.Info))
					trace(ETraceLevel.Info, ID + " FILL side(" + m_side + ") day(" + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ") armDay(" + armDay.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ") holdDays(" + m_hold + ") sessionExit(" + (m_hold >= 1 ? "HoldOvernight" : "FlatBy") + ")");
			}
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
			double rDollars = m_oneR * bpv() * Math.Max(1, m_tradeQty);
			int sessions = 0;
			DateTime today = tradingDayKey(Bars.Time[0]);
			for (DateTime d = m_fillDay.Date.AddDays(1); m_fillDay != DateTime.MinValue && d <= today.Date; d = d.AddDays(1)) if (d.DayOfWeek != DayOfWeek.Saturday && d.DayOfWeek != DayOfWeek.Sunday && !closedDay(d)) sessions++;
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Sw06Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") sessionsHeld(" + sessions + ") plannedR$(" + _Sw06Rules.Num(rDollars) + ") pnl$(" + _Sw06Rules.Num(pnl) + ")");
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

		private void logAccept(int side)
		{
			if (!traceOn(ETraceLevel.Info)) return;
			double d60 = _Sw06Rules.Delta60(m_atr.Value, side > 0 ? Delta60AtrLong : Delta60AtrShort, orderTick());
			trace(ETraceLevel.Info, ID + " ACCEPT side(" + side + ") time(" + _Sw06Rules.Clock(m_hour.EndEt) + ") close(" + _Sw06Rules.Num(m_hour.Close) + ") edge(" + _Sw06Rules.Num(side > 0 ? m_week.IbHigh : m_week.IbLow)
				+ ") delta60(" + _Sw06Rules.Num(d60) + ") atr60(" + _Sw06Rules.Num(m_atr.Value) + ")");
		}

		private void logSignalLine(int side, double trigger, double stop, double target, int hold)
		{
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " SIGNAL side(" + side + ") time(" + _Sw06Rules.Clock(m_hour.EndEt) + ") trigger(" + _Sw06Rules.Num(trigger) + ") stop(" + _Sw06Rules.Num(stop) + ") target(" + _Sw06Rules.Num(target) + ") holdDays(" + hold + ")");
		}

		private void armed(string name, int side, double entry, double structural, double widened, int q, Dictionary<string, string> ctx)
		{
			signal(side, entry, widened, ctx, true);
			if (!journalOn()) return;
			journalArm(name, entry, widened, m_week.Target, ctx);
			trace(ETraceLevel.Journal, ID + " ARM " + name + " side(" + side + ") entry(" + _Sw06Rules.Num(entry) + ") stop(" + _Sw06Rules.Num(structural) + ") widenedStop(" + _Sw06Rules.Num(widened) + ") target(" + _Sw06Rules.Num(m_week.Target)
				+ ") qty(" + q + ") R$(" + _Sw06Rules.Num(q * Math.Abs(entry - widened) * bpv()) + ") floorTicks(" + m_floorTicks + ") holdDays(" + m_hold + ") validBars(" + (side > 0 ? EntryValidBarsLong : EntryValidBarsShort) + " x 60m)");
		}

		private void sizeZero(int side, double entry, double widened)
		{
			logSkip("size-0", "side(" + side + ") stop entry(" + _Sw06Rules.Num(entry) + ") widenedStop(" + _Sw06Rules.Num(widened) + ") risk$/ct(" + _Sw06Rules.Num(Math.Abs(entry - widened) * bpv()) + ") (see the SIZE line for the binding cap): attempt used");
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
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") NarrowIbFilter(" + NarrowIbFilter + ") lookback(" + NarrowLookbackWeeks + ") Delta60Atr(" + _Sw06Rules.Num(Delta60AtrLong) + "/" + _Sw06Rules.Num(Delta60AtrShort)
				+ ") validBars(" + EntryValidBarsLong + "/" + EntryValidBarsShort + " x 60m) targetRange(" + _Sw06Rules.Num(TargetRangeLong) + "/" + _Sw06Rules.Num(TargetRangeShort) + ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection
				+ ") bars(Data1 " + barMinutes(1) + "-minute, RTH 60-minute built from Data1, daily Data" + DailyDs + ") exit(week's last open RTH session flat-by, cut-off " + NoEntryMinutesBeforeFlat + " min) newsExitMin("
				+ (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off") + ") sizing(" + SizingMode + " risk " + _Sw06Rules.Num(RiskPct) + ") family(" + PortfolioFamily + ")");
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
