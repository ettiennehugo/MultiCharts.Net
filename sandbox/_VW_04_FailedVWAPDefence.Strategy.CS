// ## 1. Identity
// Catalogue ID: VW-04
// ID mapping: VW-04 -> _VW_04_FailedVWAPDefence.Strategy.CS (class _VW_04_FailedVWAPDefence).
// Name: VW-04 failed VWAP defence, reversal context
// Header version: 2
// Rules version: specs/strategies/45-vw-04-failed-vwap-defence-reversal.md Rev 1.2 (locked 2026-12-28). Full-spec rebuild in place of the 2026-11-15 sandbox port.
// Study class: _VW_04_FailedVWAPDefence
// File: sandbox/_VW_04_FailedVWAPDefence.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/45-vw-04-failed-vwap-defence-reversal.md Rev 1.2 (catalogue VW-04; VW / Keller B1 Part IV, failed VWAP defence on a heavy one-sided day = reversal context;
// catalogue sections 2.1-2.3; programme overview sections 3-8, 7.6a, 7.9).
// Taken from the source: the catalogue section 2.2 trend-day proxy at the 10:30 ET 5-minute close (one side of the RTH VWAP since 09:45, VWAP slope > 0.15 x ATR5 per bar, developing POC
// migration >= 0.5 x ATR5 from 10:00 to 10:30); after 11:30 ET, AcceptClosesShort consecutive complete RTH 5-minute closes strictly below RTH VWAP - AcceptSigmaShort x sigma; then the first
// later 5-minute lower high below the VWAP; a sell-stop 1 tick below the LH bar low; the stop at VWAP + StopSigmaShort x sigma widened to the cost floor; the target at the IB low (sweep:
// VWAP - 1 sigma); flat by 15:55 ET. The long side is the mirror after a trend-down morning.
// Research assumption: none beyond the locked spec 45 section 14 decisions (all twelve locked by Ettienne 2026-12-28).
// The port (Gate, ExitMode, entryGateNeeds, hostGate / entryCutoff, honorExit, sandboxBook / m_resting, sized(), widen(), the Data1 ring lbBar / requireRing, Vwap1Type = Session with
// CurrentVwap1, the unused Data2 guard, the single-bar morning check, the 1-minute trigger, short only) is replaced by this rebuild; the file and class name are kept (spec 45 section 14 item 12).
//
// ## 3. Hypothesis
// Mechanism: after a one-sided morning the session VWAP is the trend participants' average cost. When price is accepted on the other side of it, the morning's buyers are underwater on
// average and start to liquidate (catalogue VW-04 "Why it might work"; Keller B1 Part IV). A hypothesis; evidence D, untested.
// Link: specs/strategies/45-vw-04-failed-vwap-defence-reversal.md section 1. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: each closed RTH value Data1 bar updates the local RTH VWAP and sigma; each completed 24-hour 5-minute bar built from closed Data1 bars updates ATR5 (14 true ranges, I14 gap rule).
// The complete RTH 5-minute bar with ET close 10:30 decides the morning direction once per day. On a trend-up (trend-down) day, complete RTH 5-minute bars starting at or after 11:30 ET count
// closes strictly below VWAP - AcceptSigmaShort x sigma (above VWAP + AcceptSigmaLong x sigma); AcceptClosesShort (AcceptClosesLong) in a row is acceptance. The first later complete RTH
// 5-minute LH (HL) below (above) the VWAP arms the sell-stop VW04SE 1 tick below its low (buy-stop VW04LE 1 tick above its high), re-sent on every closed RTH Data1 bar while pending.
// Management: none from the host; no break-even, no trail, no adds, no time stop.
// Exit: GX stop VW04SS / VW04LS, target VW04ST / VW04LT, market exits VW04SX / VW04LX, protective VW04SF / VW04LF; flat by 15:55 ET, news exit when NewsExitMinutes > 0. The host sends no exit
// order of its own; exitPlan is called in the same CalcBar as the first stop Send.
//
// ## 5. Timing
// Signal evaluated: closed Data1 bars only. CalcBar returns unless Bars.Status is EBarState.Close. Intra-bar order (spec 45 section 4): (00) rollResetOn(1) on every closed Data1 bar before any
// early return; (0) the day reset, before exitBar(); (1) position tracking, GxMinutesToNews = minutesToNews(), exitBar; (2) the RTH VWAP / sigma update and the new completed 5-minute bars
// built from Data1 (once per Data1 bar, so the lifecycle can read the completed bar), then the pending-stop lifecycle including the same-bar fill-and-exit check (while flat,
// m_armed && !GxArmed), which GX only makes visible inside exitBar; (4) morning proxy, acceptance, LH / HL and arm.
// Order sent: stop VW04SE / VW04LE on the arming bar, re-sent on every closed RTH value Data1 bar while pending.
// Can fill: a later Data1 bar for the resting stop. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: one attempt per trading day, both sides together (the morning direction sets the only live side). The attempt is used when the stop entry is first armed, or by a side-off,
// trigger-passed, no-ib, stop-beyond-entry, no-target or size-0 skip at the arm. An event-blackout, news, entry-cutoff, roll-window or position-open block at the arm keeps the attempt; the
// LH / HL stays pending and the arm is retried on later closed Data1 bars while it is still valid.
// Same session after a stop: no. A cancelled or expired stop does not give the attempt back. A stop that fills and is closed on the same bar also uses the attempt.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: ES first; NQ as replication with its own RTH clock from the M-INSTR row (catalogue VW-04). Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, AdvDataStream).
// Data1: @ES 1-minute, 24h Globex template, dxFeed continuous unadjusted, Build Volume On = Trade Volume (the base class refuses a futures Data1 on Tick Count). The RTH VWAP / sigma
// accumulate closed Data1 RTH value bars; the RTH 5-minute bars and the 24-hour 5-minute bars for ATR5 are built from closed Data1 bars by ET clock buckets.
// Tests use data through 2024-12-31 only.
// Data2: a separate 1-day series of the same instrument for ThreeCap (ADV20) only; the research chart sets AdvDataStream = 2 (the input default stays 0 = not set). Nothing reads DailyContext.
// Further series: Not applicable
// Warmup: 15 closed 24-hour 5-minute bars for ATR5; a usable developing Own RTH profile at 10:00 and 10:30 ET; the 10:30 ET RTH 5-minute bar.
//
// ## 9. Entry and filters
// All of these must be true: the morning proxy decided the side at 10:30 ET (trend-up -> short, trend-down -> long), acceptance beyond VWAP -/+ AcceptSigma x sigma on 5-minute bars starting at
// or after 11:30 ET and still holding, the first later LH / HL strictly beyond the previous 5-minute extreme and the VWAP, the Side input allows the side, not a roll-window day
// (IsRollWindow(day) || rollOn(1)), no EventBlackout, not inside the NewsExitMinutes window, the entry cut-off open, the day's attempt unused, no open position, the Data1 close not already at or
// beyond the trigger, a complete IB, the stop at least 1 tick beyond the trigger, the target at least 1 tick beyond the trigger and a sizer q of at least 1.
// Skip when: warmup, no-profile, no-trend, back-above-vwap, back-below-vwap, lh-broken, hl-broken, trigger-passed, no-ib, stop-beyond-entry, no-target, size-0, side-off, entry-expired,
// roll-window, event-blackout, news, entry-cutoff, position-open, attempt-used, plan-rejected, same-bar-exit (rate-limited Info lines through logSkip, each naming the condition).
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, trigger, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview section 7.8.1), or FixedContracts in the mechanics mode, on the
// arming bar and every pending bar.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a rate-limited size-0 line,
// never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: VW04SE (sell-stop) / VW04LE (buy-stop), Contracts.UserSpecified with q in Send.
// Exit orders: GX only (prefix VW04): VW04SS / VW04LS stop, VW04ST / VW04LT target, VW04SX / VW04LX market exits, VW04SF / VW04LF protective stops. The host creates no exit orders.
// Fill assumption: a stop rests until filled, cancelled or expired. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens the stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: GxMinutesToNews = minutesToNews() and exitBar on every closed Data1 bar. GxInvalidate stays false and is cleared whenever flat. No break-even, no trail, no adds.
//
// ## 13. Exits
// Hard stop: VWAP + StopSigmaShort x sigma (long: VWAP - StopSigmaLong x sigma), VWAP and sigma after the arm bar, frozen at the arm, widened to optionalCostFloor(1) ticks from the trigger when
// closer; GX EntryProvided. Any R in the logs uses the widened stop.
// Target: TargetShort / TargetLong: IbExtreme = Session.ibLow (long: Session.ibHigh); OneSigma = VWAP - 1 x sigma (long: VWAP + 1 x sigma) after the arm bar; frozen at the arm; GX SingleTarget,
// FinalTargetUnit Points. No minimum R.
// Time exit: flat by 15:55 ET (GxConfig.SessionExit = FlatBy, FlatByHHMM = -1, early-close aware); TimeStopBars / TimeStopMinutes / MaxHoldDays 0. No overnight hold.
// Invalidation: before the fill, a completed RTH 5-minute bar with a high strictly above the LH bar high (lh-broken; long: low strictly below the HL bar low, hl-broken), a completed RTH
// 5-minute close at or above the VWAP (back-above-vwap; long: at or below, back-below-vwap), a roll-window day or rollResetOn(1) (roll-window), the entry cut-off (entry-expired),
// trigger-passed on the first resend after a blackout / news pause, size-0 while pending, and the day reset cancel the pending stop (exitDisarm when GxArmed while flat, logged). No post-fill
// invalidation exit.
//
// ## 14. Regimes
// Suitable: days with a one-sided morning whose VWAP defence fails after 11:30 ET.
// Unsuitable: balanced mornings (no setup), roll-window days, tier-1 news windows, half days without a 10:30 ET RTH 5-minute bar.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "VW").
// Engines enabled: local RTH VWAP / sigma (RthLocal, as VW-03 / VW-06), F-DEV (RthProfile, DevelopingSource Own, OwnProfileWindow Rth; the morning-proxy POC leg only), F-SESS (tradingDayKey,
// sessionClock, RthValueEndEt, IsNoRthDay, IsRthValueBarEt, Session.ibHigh / ibLow / ibComplete, IsRollWindow, rollResetOn), M-EVENT (T1 -2/+10), M-INSTR (cost floor), embedded GX.
// PRICEACTION, M-AVWAP, M-TOD, CurrentVwap1, composites and M-DAILY are not used.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10 (no flatten). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; 5-minute bars are built only from closed Data1 bars and complete when the Data1 bar that ends the bucket closes.
// Repaint: Not applicable (closed bars only).
// Survivorship: Not applicable
// Rolls: no entry on a roll-window day (IsRollWindow(day) || rollOn(1)); rollResetOn(1) clears the morning state, acceptance and LH / HL and a pending stop on every closed Data1 bar; continuous
// unadjusted data.
// Data quality: the VWAP sums, morning samples, acceptance, LH / HL, built bars and frozen prices live in member variables, never deep Bars[k] reads. ATR5 uses high - low for a 5-minute bar whose
// predecessor is not exactly 5 minutes earlier (the daily halt, a missing bar). A 5-minute bucket whose ending Data1 bar is missing, or that an early close cuts short, is not complete and is
// not counted. RTH bars are tested by ET close time, never IsRth(). A Data1 bar with zero volume adds nothing to the VWAP.
// Other: the pending stop and the setup stay inside the session and are never carried overnight.
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below. MaxClosesThrough (1), TrendSlopeAtr (0.15), PocMigAtr (0.5), the proxy time (10:30 ET), SignalStartHHMM (11:30 ET) and the
// ATR5 length (14) are constants in the file (catalogue section 2.2 and VW-04 fix them), not inputs.
// Fixed or research-tuned: the catalogue core is fixed; the registered sweep is AcceptClosesLong / AcceptClosesShort {2, 3} x TargetLong / TargetShort {IbExtreme, OneSigma} (4 cells). The sweep stays in the catalogue.
//
// Input: Side
// Purpose: direction filter (spec 45 section 4 step 8).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly blocks a short arm and ShortOnly a long arm, each with a rate-limited side-off Info line that uses the shared daily attempt.
// Interactions: the morning direction decides the only live side; one attempt per trading day is shared by both sides.
// Fixed or research-tuned: fixed
//
// Input: AcceptClosesLong / AcceptClosesShort
// Purpose: consecutive complete RTH 5-minute closes beyond VWAP +/- AcceptSigma x sigma that make acceptance (catalogue VW-04 "two consecutive 5m closes"; spec 45 section 4 step 4).
// Default: 2
// Units: 5-minute closes (a bar count)
// Range: 1 to 6. A value outside it logs an Error and throws an ArgumentException at StartCalc.
// Effect: acceptance is reached on the bar where the run first equals this count; it then holds while closes stay on the accepted side of the VWAP.
// Interactions: AcceptSigmaLong / AcceptSigmaShort set the band; only bars starting at or after 11:30 ET count.
// Fixed or research-tuned: research-tuned (sweep axis 2 / 3)
//
// Input: AcceptSigmaLong / AcceptSigmaShort
// Purpose: the acceptance distance beyond the RTH VWAP (catalogue VW-04 "VWAP - 0.25 sigma").
// Default: 0.25
// Units: x RTH VWAP sigma (a multiple, not a percentage)
// Range: 0 or more. A negative or non-finite value logs an Error and throws an ArgumentException at StartCalc.
// Effect: a short-side close counts when strictly below VWAP - AcceptSigmaShort x sigma (long: strictly above VWAP + AcceptSigmaLong x sigma); equality resets the run.
// Interactions: AcceptClosesLong / AcceptClosesShort; a bar with sigma 0 never counts.
// Fixed or research-tuned: fixed
//
// Input: StopSigmaLong / StopSigmaShort
// Purpose: the stop distance beyond the RTH VWAP (catalogue VW-04 "stop: VWAP + 0.5 sigma, floored").
// Default: 0.5
// Units: x RTH VWAP sigma (a multiple, not a percentage)
// Range: above 0. A value of 0 or less, or non-finite, logs an Error and throws an ArgumentException at StartCalc.
// Effect: the short stop is VWAP + StopSigmaShort x sigma (long: VWAP - StopSigmaLong x sigma) after the arm bar, frozen at the arm and widened to the cost floor when closer.
// Interactions: the cost floor (optionalCostFloor(1)); the sizer risk cap uses the widened stop.
// Fixed or research-tuned: fixed
//
// Input: TargetLong / TargetShort
// Purpose: the target level (catalogue VW-04 "target: IB low / -1 sigma"; sweep axis).
// Default: IbExtreme
// Units: enum EVw04Target { IbExtreme, OneSigma }
// Range: IbExtreme, OneSigma
// Effect: IbExtreme targets Session.ibLow (long: Session.ibHigh); OneSigma targets VWAP - 1 x sigma (long: VWAP + 1 x sigma) after the arm bar; frozen at the arm; no-target when not at least 1 tick beyond the trigger.
// Interactions: GX SingleTarget, FinalTargetUnit Points = |trigger - target|.
// Fixed or research-tuned: research-tuned (sweep axis IbExtreme / OneSigma)
//
// Input: NewsExitMinutes
// Purpose: pre-release exit and entry window (programme overview section 7.6).
// Default: 0 (off)
// Units: minutes
// Range: 0 to 120. A value outside it logs an Error and throws an ArgumentException at StartCalc.
// Effect: above 0, new arms and pending resends pause while 0 < minutes to the next tier-1 release < NewsExitMinutes + bar minutes, and GX exits an open trade that many minutes before it.
// Interactions: the tier-1 EventBlackout (-2/+10) is always on.
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: entry cut-off before flat-by (owner 2026-11-22 22:50 CT).
// Default: 25 minutes
// Units: minutes
// Range: 0 or more. A negative value logs an Error and throws an ArgumentException at StartCalc.
// Effect: no entry is armed or re-sent when its fill bar would end within this many minutes of the flat-by cutoff; a pending stop is cancelled there (entry-expired).
// Interactions: the flat-by 15:55 ET, early-close aware.
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview section 7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset.
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1; AdvDataStream 0 or a Data index.
// Effect: sets the entry size through proposeSize(side, trigger, structuralStop, widenedStop). ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: on the research chart the daily series is Data2 (AdvDataStream = 2); in Portfolio Trader the caps use pm.book and the MM may lower or deny q (M-PORT); q < 1 skips (size-0), never a forced 1.
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-12-28. No result for this file has been read.
// catalogue-default: judge this file by the catalogue section 2.3 controls; the fake-VWAP control as VW-01 (a volume-shuffled VWAP and a distance-matched SMA from the RTH open), run offline from
// the trace; kill at <= 0 R or <= the fake. Longs and shorts reported separately (K-DR); IbExtreme and OneSigma reported as separate sweep cells.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/Vw04Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified.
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
// journalArm name: VW04SE / VW04LE.
// logSignal tag: VW-04
// Skip / flatten lines: VW-04 CFG / MORNING / ACCEPT / LH / HL / ARM / EXIT, and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the CFG / MORNING and skip lines). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together,
// also rename the internal _Vw04Rules, _Vw04Vwap, _Vw04Buckets, _Vw04Bar, _Vw04Act and _Vw04Book.
// The pure rules (_Vw04Rules, _Vw04Vwap, _Vw04Buckets, _Vw04Bar, _Vw04Book) compile off-MC under VW04_OFFMC for tests/Vw04Tests; the strategy class is behind #if !VW04_OFFMC.
// No sandbox file derives from this class.
// IOG is disabled.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>VW-04 rules that do not touch MultiCharts (spec 45 sections 3, 4, 5, 5a, 8). tests/Vw04Tests compiles this file with VW04_OFFMC.
	/// Side convention: -1 = short (trend-up morning, acceptance below the VWAP, then an LH), +1 = long (trend-down morning, acceptance above the VWAP, then an HL).
	/// Morning direction: +1 = trend-up, -1 = trend-down, 0 = none; the trade side is the opposite of the morning direction.</summary>
	internal static class _Vw04Rules
	{
		public static readonly TimeSpan FiveMinutes = TimeSpan.FromMinutes(5);
		public static readonly TimeSpan RthOpenEt = new TimeSpan(9, 30, 0);
		public static readonly TimeSpan OneSideFromEt = new TimeSpan(9, 50, 0);    // first close of the one-side leg (the bar 09:45-09:50)
		public static readonly TimeSpan SlopeFromEt = new TimeSpan(10, 0, 0);      // VWAP and POC reference close of the slope and migration legs
		public static readonly TimeSpan ProxyEt = new TimeSpan(10, 30, 0);         // the proxy is evaluated once on the RTH 5-minute bar with ET close 10:30
		public static readonly TimeSpan SignalStartEt = new TimeSpan(11, 30, 0);   // SignalStartHHMM 1130, a constant: counted bars start at or after 11:30 ET
		public const int MaxClosesThrough = 1;                                     // Cat. 2.2, a constant
		public const double TrendSlopeAtr = 0.15;                                  // Cat. 2.2 "> 0.15 x ATR5 per bar", a constant
		public const double PocMigAtr = 0.5;                                       // Cat. 2.2 ">= 0.5 x ATR5", a constant
		public const int SlopeBars = 6;                                            // 10:00 -> 10:30 = six 5-minute bars
		public const int AtrLength = 14;

		/// <summary>Section 3 (spec 26 I14): two 5-minute bars are contiguous when exactly 5 minutes apart.</summary>
		public static bool Contiguous(DateTime t, DateTime previous) { return t - previous == FiveMinutes; }

		/// <summary>Section 3: the true range of a bar; high - low when the previous bar is not contiguous or unknown.</summary>
		public static double TrueRange(double high, double low, double previousClose, bool contiguous)
		{
			if (!contiguous || double.IsNaN(previousClose)) return high - low;
			return Math.Max(high, previousClose) - Math.Min(low, previousClose);
		}

		/// <summary>Section 3: ATR5, the simple mean of the last n closed 24-hour 5-minute true ranges (index 0 = newest closed bar; n + 1 bars needed), NaN in warm-up.</summary>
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

		/// <summary>Section 3: the ET end of the 5-minute clock bucket that holds a close-stamped Data1 bar.</summary>
		public static DateTime BucketEnd(DateTime et)
		{
			DateTime m = new DateTime(et.Year, et.Month, et.Day, et.Hour, et.Minute, 0);
			int mod = m.Minute % 5;
			if (mod == 0 && et.Second == 0 && et.Millisecond == 0) return m;
			return m.AddMinutes(5 - mod);
		}

		/// <summary>Section 2: a built 5-minute bar counts as RTH only when its ET start is at or after 09:30 and its ET close is at or before the RTH value end.</summary>
		public static bool RthFive(DateTime bucketEndEt, TimeSpan rthEnd, bool noRth)
		{
			if (noRth) return false;
			TimeSpan close = bucketEndEt.TimeOfDay;
			TimeSpan start = close - FiveMinutes;
			return start >= RthOpenEt && close <= rthEnd;
		}

		/// <summary>Section 3: typical price (H + L + C) / 3.</summary>
		public static double TypicalPrice(double high, double low, double close) { return (high + low + close) / 3.0; }

		/// <summary>Section 3: VWAP = sum(pv) / sum(v); NaN without volume.</summary>
		public static double VwapOf(double sumV, double sumPv) { return sumV > 0 ? sumPv / sumV : double.NaN; }

		/// <summary>Section 3: the engine sigma formula sqrt(max(0, sum(p2v) / sum(v) - VWAP^2)) (_VpVwapEngine); NaN without volume.</summary>
		public static double SigmaOf(double sumV, double sumPv, double sumP2v)
		{
			if (!(sumV > 0)) return double.NaN;
			double vw = sumPv / sumV;
			return Math.Sqrt(Math.Max(0, sumP2v / sumV - vw * vw));
		}

		/// <summary>Section 4 step 2 (a): the closes of the one-side leg are those with ET close 09:50 ... 10:30 inclusive.</summary>
		public static bool InOneSideWindow(TimeSpan closeEt) { return closeEt >= OneSideFromEt && closeEt <= ProxyEt; }

		/// <summary>Section 4 step 2 (a): closes strictly through the VWAP after each bar (trend-up: below; trend-down: above).</summary>
		public static int ClosesThrough(int dir, IList<double> closes, IList<double> vwaps)
		{
			int n = 0;
			for (int i = 0; i < closes.Count && i < vwaps.Count; i++)
			{
				if (dir > 0 && closes[i] < vwaps[i]) n++;
				if (dir < 0 && closes[i] > vwaps[i]) n++;
			}
			return n;
		}

		/// <summary>Section 4 step 2 (b): VWAP slope per 5-minute bar, (VWAP after 10:30 - VWAP after 10:00) / 6.</summary>
		public static double SlopePerBar(double vwap1000, double vwap1030) { return (vwap1030 - vwap1000) / SlopeBars; }

		/// <summary>Section 4 step 2 (b): strict, a slope equal to 0.15 x ATR5 does not qualify.</summary>
		public static bool SlopeOk(int dir, double slope, double atr5)
		{
			if (double.IsNaN(slope) || double.IsNaN(atr5)) return false;
			return dir > 0 ? slope > TrendSlopeAtr * atr5 : slope < -TrendSlopeAtr * atr5;
		}

		/// <summary>Section 4 step 2 (c): inclusive, a migration equal to 0.5 x ATR5 qualifies.</summary>
		public static bool PocMigOk(int dir, double mig, double atr5)
		{
			if (double.IsNaN(mig) || double.IsNaN(atr5)) return false;
			return dir > 0 ? mig >= PocMigAtr * atr5 : mig <= -PocMigAtr * atr5;
		}

		/// <summary>Section 4 step 2: the morning direction at 10:30 ET: +1 trend-up, -1 trend-down, 0 none (all three legs must hold).</summary>
		public static int MorningDir(IList<double> closes, IList<double> vwaps, double vwap1000, double vwap1030, double poc1000, double poc1030, double atr5)
		{
			double slope = SlopePerBar(vwap1000, vwap1030), mig = poc1030 - poc1000;
			foreach (int dir in new[] { +1, -1 })
				if (ClosesThrough(dir, closes, vwaps) <= MaxClosesThrough && SlopeOk(dir, slope, atr5) && PocMigOk(dir, mig, atr5)) return dir;
			return 0;
		}

		/// <summary>Section 4: trend-up morning -> short side (-1); trend-down -> long side (+1).</summary>
		public static int TradeSide(int morningDir) { return morningDir > 0 ? -1 : morningDir < 0 ? +1 : 0; }

		/// <summary>Section 4 step 3: a complete RTH 5-minute bar is counted when its ET start is at or after 11:30 (first counted close 11:35).</summary>
		public static bool SignalCounted(TimeSpan fiveCloseEt) { return fiveCloseEt - FiveMinutes >= SignalStartEt; }

		/// <summary>Section 4 step 4: a close strictly beyond VWAP -/+ k x sigma (short: below; long: above); sigma 0 or NaN never counts.</summary>
		public static bool BeyondBand(int side, double close, double vwap, double sigma, double k)
		{
			if (!(sigma > 0) || double.IsNaN(vwap) || double.IsNaN(close)) return false;
			return side < 0 ? close < vwap - k * sigma : close > vwap + k * sigma;
		}

		/// <summary>Section 4 step 4: after acceptance a close at or through the VWAP loses it (short: close >= VWAP; long: close &lt;= VWAP).</summary>
		public static bool LosesAcceptance(int side, double close, double vwap)
		{
			if (double.IsNaN(vwap)) return false;
			return side < 0 ? close >= vwap : close <= vwap;
		}

		/// <summary>Section 4 step 5 / 5a: the LH bar (short): high strictly below the previous complete RTH 5-minute high and strictly below the VWAP after it.
		/// The HL bar (long): low strictly above the previous low and strictly above the VWAP.</summary>
		public static bool LhBar(int side, bool hasPrev, double high, double low, double prevHigh, double prevLow, double vwap)
		{
			if (!hasPrev || double.IsNaN(vwap)) return false;
			return side < 0 ? (high < prevHigh && high < vwap) : (low > prevLow && low > vwap);
		}

		/// <summary>Section 4 step 5 / section 5: a later complete RTH 5-minute bar breaks the LH (high strictly above the LH bar high; long: low strictly below the HL bar low).</summary>
		public static bool LhBroken(int side, double fiveHigh, double fiveLow, double lhHigh, double lhLow) { return side < 0 ? fiveHigh > lhHigh : fiveLow < lhLow; }

		/// <summary>Section 4 step 5: trigger = LH bar low - 1 tick (long: HL bar high + 1 tick), both on the 5-minute bar.</summary>
		public static double Trigger(int side, double lhHigh, double lhLow, double tick) { return side < 0 ? lhLow - tick : lhHigh + tick; }

		/// <summary>Section 4 step 5: the Data1 close is already at or beyond the trigger.</summary>
		public static bool TriggerPassed(int side, double close, double trigger) { return side < 0 ? close <= trigger : close >= trigger; }

		/// <summary>Section 5: structural stop = VWAP + k x sigma (long: VWAP - k x sigma), VWAP and sigma after the arm bar.</summary>
		public static double SigmaStop(int side, double vwap, double sigma, double k) { return side < 0 ? vwap + k * sigma : vwap - k * sigma; }

		/// <summary>Section 5: the structural stop widened to floorDistance from the trigger when closer.</summary>
		public static double Widen(int side, double trigger, double structural, double floorDistance)
		{
			if (side > 0 && trigger - structural < floorDistance) return trigger - floorDistance;
			if (side < 0 && structural - trigger < floorDistance) return trigger + floorDistance;
			return structural;
		}

		/// <summary>Section 5: the stop is at least 1 tick beyond the trigger.</summary>
		public static bool StopOk(int side, double trigger, double stop, double tick)
		{
			if (double.IsNaN(stop)) return false;
			double tol = 1e-6 * tick;   // GX spec rev 1.3 §4.14.4 item 4: tick-relative, exact on grid prices for any tick size
			return side > 0 ? stop <= trigger - tick + tol : stop >= trigger + tick - tol;
		}

		/// <summary>Section 5: the target. IbExtreme: Session.ibLow (long: ibHigh); OneSigma: VWAP - 1 x sigma (long: VWAP + 1 x sigma).</summary>
		public static double Target(int side, bool oneSigma, double ibHigh, double ibLow, double vwap, double sigma)
		{
			if (oneSigma) return side < 0 ? vwap - sigma : vwap + sigma;
			return side < 0 ? ibLow : ibHigh;
		}

		/// <summary>Section 5: the target is at least 1 tick beyond the trigger.</summary>
		public static bool TargetOk(int side, double trigger, double target, double tick)
		{
			if (double.IsNaN(target) || target <= 0) return false;
			return side > 0 ? target >= trigger + tick - 1e-9 : target <= trigger - tick + 1e-9;
		}

		/// <summary>Section 5 (a): while flat, armed and GX no longer armed = the resting stop filled and was closed on the same bar.</summary>
		public static bool SameBarFillExit(bool armed, bool gxArmed, int position) { return position == 0 && armed && !gxArmed; }

		/// <summary>Section 5 (d): a pending stop is resent only on an RTH value Data1 bar (ET close time).</summary>
		public static bool ResendWindow(bool rthValueBar) { return rthValueBar; }

		/// <summary>Section 4 step 8: Side blocks the side.</summary>
		public static bool SideOff(int side, bool allowLong, bool allowShort) { return side > 0 ? !allowLong : !allowShort; }

		/// <summary>Section 8.1: invalid inputs, each named; empty when all are valid.</summary>
		public static List<string> InputProblems(int acceptClosesLong, int acceptClosesShort, double acceptSigmaLong, double acceptSigmaShort, double stopSigmaLong, double stopSigmaShort, int newsExitMinutes, int noEntryMinutes)
		{
			var bad = new List<string>();
			if (acceptClosesLong < 1 || acceptClosesLong > 6) bad.Add("AcceptClosesLong(" + acceptClosesLong + ") must be 1 to 6");
			if (acceptClosesShort < 1 || acceptClosesShort > 6) bad.Add("AcceptClosesShort(" + acceptClosesShort + ") must be 1 to 6");
			if (!(acceptSigmaLong >= 0) || double.IsInfinity(acceptSigmaLong)) bad.Add("AcceptSigmaLong(" + Num(acceptSigmaLong) + ") must be >= 0");
			if (!(acceptSigmaShort >= 0) || double.IsInfinity(acceptSigmaShort)) bad.Add("AcceptSigmaShort(" + Num(acceptSigmaShort) + ") must be >= 0");
			if (!(stopSigmaLong > 0) || double.IsInfinity(stopSigmaLong)) bad.Add("StopSigmaLong(" + Num(stopSigmaLong) + ") must be > 0");
			if (!(stopSigmaShort > 0) || double.IsInfinity(stopSigmaShort)) bad.Add("StopSigmaShort(" + Num(stopSigmaShort) + ") must be > 0");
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

		/// <summary>Section 9: ET HH:mm with the colon escaped, invariant culture.</summary>
		public static string Clock(TimeSpan t) { return t.ToString(@"hh\:mm", CultureInfo.InvariantCulture); }
	}

	/// <summary>VW-04 local RTH VWAP and sigma (spec 45 section 3, locked RthLocal): typical price x volume over closed Data1 RTH value bars of the session;
	/// a bar with zero (or negative, or NaN) volume adds nothing; the engine sigma formula.</summary>
	internal sealed class _Vw04Vwap
	{
		private double m_sumV, m_sumPv, m_sumP2v;
		public int Count { get; private set; }
		public double Vwap { get { return _Vw04Rules.VwapOf(m_sumV, m_sumPv); } }
		public double Sigma { get { return _Vw04Rules.SigmaOf(m_sumV, m_sumPv, m_sumP2v); } }

		public void Reset() { m_sumV = 0; m_sumPv = 0; m_sumP2v = 0; Count = 0; }

		public void Add(double high, double low, double close, double volume)
		{
			if (!(volume > 0) || double.IsInfinity(volume)) return;
			double p = _Vw04Rules.TypicalPrice(high, low, close);
			m_sumV += volume; m_sumPv += p * volume; m_sumP2v += p * p * volume;
			Count++;
		}
	}

	/// <summary>Builds 5-minute bars from closed Data1 bars by ET clock buckets (spec 45 sections 2, 3). A bucket completes when the Data1 bar that ends it
	/// closes; a bucket whose ending bar is missing is dropped when a later bucket starts.</summary>
	internal sealed class _Vw04Buckets
	{
		private bool m_open;
		private DateTime m_end;
		private double m_h, m_l, m_c;

		public void Reset() { m_open = false; m_end = DateTime.MinValue; m_h = m_l = m_c = double.NaN; }

		/// <summary>One closed Data1 bar (ET stamp). True when a 5-minute bar completed on this bar.</summary>
		public bool Add(DateTime et, double high, double low, double close, out DateTime end, out double h, out double l, out double c)
		{
			end = DateTime.MinValue; h = l = c = double.NaN;
			DateTime be = _Vw04Rules.BucketEnd(et);
			if (!m_open || be != m_end || et < m_end - _Vw04Rules.FiveMinutes)
			{
				m_open = true; m_end = be; m_h = high; m_l = low; m_c = close;
			}
			else
			{
				m_h = Math.Max(m_h, high); m_l = Math.Min(m_l, low); m_c = close;
			}
			if (et != be) return false;
			end = be; h = m_h; l = m_l; c = m_c;
			m_open = false;
			return true;
		}
	}

	/// <summary>One closed Data1 bar as the host reads it for the VW-04 state machine.</summary>
	internal sealed class _Vw04Bar
	{
		public DateTime Day;
		public TimeSpan CloseEt;
		public double High, Low, Close;          // Data1
		public bool FiveDone;                    // a 5-minute bucket completed on this Data1 bar
		public bool RthFive;                     // that bucket is a complete RTH 5-minute bar
		public TimeSpan FiveCloseEt;
		public double FiveHigh, FiveLow, FiveClose;
		public double Vwap = double.NaN, Sigma = double.NaN;   // RTH VWAP / sigma after this Data1 bar
		public bool HasPoc;                      // developing Own RTH profile with poc > 0 (read at 10:00 and 10:30 ET only)
		public double Poc = double.NaN;
		public double Atr5 = double.NaN;
		public bool IbComplete;
		public double IbHigh = double.NaN, IbLow = double.NaN;
		public bool EntryOpen, Blackout, News, RollWindow;
		public bool RthValueBar;                 // Data1 RTH value bar by ET close time
		public int Position;
		public bool GxArmed;
		public bool AllowLong = true, AllowShort = true;
		public int AcceptClosesLong = 2, AcceptClosesShort = 2;
		public double AcceptSigmaLong = 0.25, AcceptSigmaShort = 0.25, StopSigmaLong = 0.5, StopSigmaShort = 0.5;
		public bool OneSigmaLong, OneSigmaShort;  // TargetLong / TargetShort == OneSigma
		public double Tick = 0.25, Bpv = 50;
		public int FloorTicks;
	}

	[Flags]
	internal enum _Vw04Act { None = 0, Send = 1, Disarm = 2 }

	/// <summary>VW-04 day state machine (spec 45 sections 4, 5, 5a): morning proxy, acceptance, LH / HL search, arm gates and the pending-stop lifecycle.</summary>
	internal sealed class _Vw04Book
	{
		public DateTime Day = DateTime.MinValue;
		public bool AttemptUsed;
		// Morning proxy (section 4 step 2).
		public bool MorningDone;
		public int Dir;                                      // +1 trend-up, -1 trend-down, 0 none
		public readonly List<double> MornClose = new List<double>(), MornVwap = new List<double>();
		public double Vwap1000 = double.NaN, Poc1000 = double.NaN;
		// Previous complete RTH 5-minute bar.
		public bool HasPrev;
		public double PrevHigh = double.NaN, PrevLow = double.NaN;
		// Acceptance (section 4 step 4).
		public int Run;
		public bool Accepted;
		public TimeSpan AcceptTime;
		// LH / HL found, not yet armed (section 4 step 5).
		public bool LhFound;
		public double LhHigh = double.NaN, LhLow = double.NaN, LhTrigger = double.NaN;
		public TimeSpan LhTime;
		// Pending stop (section 5).
		public bool Armed, Paused;
		public int PSide, RestQty, SendQty;
		public double Trigger = double.NaN, Structural = double.NaN, Widened = double.NaN, Target = double.NaN;
		public double PLhHigh = double.NaN, PLhLow = double.NaN;
		public double PBpv = double.NaN;                      // BigPointValue at the arm, for risk$ on the pending-stop cancel lines
		public _Vw04Act Act;
		public readonly List<string> Events = new List<string>();   // "level|key|detail": level I (Info skip), M (MORNING info), J (ACCEPT / LH / HL / ARM journal)

		public int Side { get { return _Vw04Rules.TradeSide(Dir); } }
		private static string Brk(int side) { return side < 0 ? "lh-broken" : "hl-broken"; }
		private static string Back(int side) { return side < 0 ? "back-above-vwap" : "back-below-vwap"; }
		private static string Nm(int side) { return side < 0 ? "LH" : "HL"; }

		private void ev(string level, string key, string detail) { Events.Add(level + "|" + key + "|" + detail); }

		public void ResetRun() { Day = DateTime.MinValue; ClearDay(); ClearPending(); }

		private void ClearMorning() { MorningDone = false; Dir = 0; MornClose.Clear(); MornVwap.Clear(); Vwap1000 = Poc1000 = double.NaN; }

		public void ClearLh() { LhFound = false; LhHigh = LhLow = LhTrigger = double.NaN; LhTime = TimeSpan.Zero; }

		public void ClearSetup() { Run = 0; Accepted = false; AcceptTime = TimeSpan.Zero; ClearLh(); }

		private void ClearDay()
		{
			AttemptUsed = false; ClearMorning(); HasPrev = false; PrevHigh = PrevLow = double.NaN; ClearSetup();
		}

		public void ClearPending()
		{
			Armed = false; Paused = false; PSide = 0; RestQty = 0; SendQty = 0;
			Trigger = Structural = Widened = Target = double.NaN;
			PLhHigh = PLhLow = double.NaN;
		}

		/// <summary>Section 4 step 1: a new trading day. True when the day changed; a pending stop left from the previous day is cancelled (Disarm). The host resets the VWAP sums.</summary>
		public bool NewDay(DateTime day)
		{
			if (day == Day) return false;
			Day = day;
			if (Armed) { Act |= _Vw04Act.Disarm; ev("I", "entry-expired", "side(" + PSide + ") pending stop left from the previous trading day cancelled at the day reset" + pendingRisk()); ClearPending(); }
			ClearDay();
			return true;
		}

		/// <summary>Section 4 (00): rollResetOn(1) clears the morning state, acceptance and LH / HL and cancels a pending stop (roll-window). The attempt flag is kept.</summary>
		public void RollReset()
		{
			bool had = Armed || MorningDone || Accepted || LhFound || Run > 0;
			string risk = Armed ? pendingRisk() : "";   // read before ClearPending; no frozen stop when nothing was armed
			if (Armed) { Act |= _Vw04Act.Disarm; ClearPending(); }
			ClearMorning(); ClearSetup();
			if (had) ev("I", "roll-window", "roll splice on this Data1 bar: pending stop cancelled, morning state, acceptance and LH / HL cleared" + risk);
		}

		/// <summary>A fill while the position stays open: the pending stop is done; the attempt stays used.</summary>
		public void Filled() { AttemptUsed = true; ClearPending(); ClearSetup(); }

		/// <summary>risk$ per contract from the frozen trigger and widened stop, in the arm-time format.</summary>
		private string pendingRisk() { return " risk$(" + _Vw04Rules.Num(Math.Abs(Trigger - Widened) * PBpv) + "/contract)"; }

		private void cancel(string key, string detail)
		{
			Act |= _Vw04Act.Disarm;
			ev("I", key, detail + pendingRisk());
			ClearPending();
			ClearSetup();
		}

		/// <summary>Section 5 pending-stop lifecycle, after exitBar(). The completed 5-minute bar of this Data1 bar (if any) and the VWAP after it are on b.</summary>
		public void Pending(_Vw04Bar b)
		{
			if (!Armed) return;
			int side = PSide;
			if (_Vw04Rules.SameBarFillExit(Armed, b.GxArmed, b.Position))
			{
				// The resting stop filled and GX closed the trade on the same bar: the attempt stays used, nothing is resent or re-armed.
				ev("I", "same-bar-exit", "side(" + side + ") resting stop filled and closed on the same bar: attempt stays used, setup cleared, no resend");
				AttemptUsed = true; ClearPending(); ClearSetup();
				return;
			}
			if (b.Position != 0) { Filled(); return; }
			if (b.FiveDone && b.RthFive)
			{
				if (_Vw04Rules.LhBroken(side, b.FiveHigh, b.FiveLow, PLhHigh, PLhLow))
				{ cancel(Brk(side), "side(" + side + ") 5-minute bar " + _Vw04Rules.Clock(b.FiveCloseEt) + " ET broke the " + Nm(side) + ": pending stop cancelled, attempt stays used"); return; }
				if (_Vw04Rules.LosesAcceptance(side, b.FiveClose, b.Vwap))
				{ cancel(Back(side), "side(" + side + ") 5-minute close(" + _Vw04Rules.Num(b.FiveClose) + ") at " + _Vw04Rules.Clock(b.FiveCloseEt) + " ET back through the VWAP(" + _Vw04Rules.Num(b.Vwap) + "): pending stop cancelled, attempt stays used"); return; }
			}
			if (b.RollWindow) { cancel("roll-window", "side(" + side + ") roll-window day: pending stop cancelled"); return; }
			if (!b.EntryOpen) { cancel("entry-expired", "side(" + side + ") entry cut-off at " + _Vw04Rules.Clock(b.CloseEt) + " ET: pending stop cancelled"); return; }
			if (!b.RthValueBar) { cancel("entry-expired", "side(" + side + ") bar " + _Vw04Rules.Clock(b.CloseEt) + " ET outside RTH: pending stop cancelled, never carried overnight"); return; }
			if (b.Blackout || b.News) { Paused = true; return; }
			if (Paused)
			{
				Paused = false;
				if (_Vw04Rules.TriggerPassed(side, b.Close, Trigger)) { cancel("trigger-passed", "side(" + side + ") close(" + _Vw04Rules.Num(b.Close) + ") at or beyond the trigger(" + _Vw04Rules.Num(Trigger) + ") on the first resend after a pause: pending stop cancelled"); return; }
			}
			if (!_Vw04Rules.ResendWindow(b.RthValueBar)) return;
			Act |= _Vw04Act.Send;
		}

		/// <summary>The host's recomputed q while pending; q &lt; 1 cancels (size-0, attempt used).</summary>
		public bool PendingSize(int q)
		{
			if (q < 1) { cancel("size-0", "side(" + PSide + ") pending stop sizer q 0 (see the SIZE line for the binding cap): stop cancelled, attempt stays used"); return false; }
			SendQty = q;
			return true;
		}

		public void PlanRejected() { cancel("plan-rejected", "side(" + PSide + ") GX exitPlan rejected the plan"); }

		/// <summary>Section 4 steps 2-7 and 5a on a flat bar with no pending stop: morning proxy, acceptance, LH / HL on a completed RTH 5-minute bar, then the arm
		/// (a found LH / HL blocked by event-blackout / news / entry-cutoff / roll-window stays pending and is retried on every later closed Data1 bar while still valid).</summary>
		public void Setup(_Vw04Bar b, Func<int, double, double, double, int> size)
		{
			if (b.FiveDone && b.RthFive)
			{
				fiveBar(b);
				HasPrev = true; PrevHigh = b.FiveHigh; PrevLow = b.FiveLow;
			}
			if (LhFound && !Armed) tryArm(b, size);
		}

		private void fiveBar(_Vw04Bar b)
		{
			TimeSpan t = b.FiveCloseEt;
			if (!MorningDone)
			{
				if (_Vw04Rules.InOneSideWindow(t)) { MornClose.Add(b.FiveClose); MornVwap.Add(b.Vwap); }
				if (t == _Vw04Rules.SlopeFromEt) { Vwap1000 = b.Vwap; Poc1000 = b.HasPoc ? b.Poc : double.NaN; }
				if (t == _Vw04Rules.ProxyEt) morning(b);
				else if (t > _Vw04Rules.ProxyEt) { MorningDone = true; Dir = 0; ev("I", "warmup", "no complete RTH 5-minute bar with ET close 10:30 (first bar after it " + _Vw04Rules.Clock(t) + " ET): no setup today"); }
				return;
			}
			if (Dir == 0) return;
			int side = Side;
			if (!_Vw04Rules.SignalCounted(t)) return;
			string at = "side(" + side + ") 5-minute bar " + _Vw04Rules.Clock(t) + " ET";
			if (!Accepted)
			{
				double k = side < 0 ? b.AcceptSigmaShort : b.AcceptSigmaLong;
				int n = side < 0 ? b.AcceptClosesShort : b.AcceptClosesLong;
				if (_Vw04Rules.BeyondBand(side, b.FiveClose, b.Vwap, b.Sigma, k)) Run++; else Run = 0;
				if (Run >= n)
				{
					Accepted = true; AcceptTime = t;
					ev("J", "ACCEPT", "side(" + side + ") time(" + _Vw04Rules.Clock(t) + ") close(" + _Vw04Rules.Num(b.FiveClose) + ") vwap(" + _Vw04Rules.Num(b.Vwap) + ") sigma(" + _Vw04Rules.Num(b.Sigma) + ") run(" + Run + ")");
				}
				return;   // the LH / HL is sought strictly after the acceptance bar
			}
			if (_Vw04Rules.LosesAcceptance(side, b.FiveClose, b.Vwap))
			{
				ev("I", Back(side), at + " close(" + _Vw04Rules.Num(b.FiveClose) + ") back through the VWAP(" + _Vw04Rules.Num(b.Vwap) + "): acceptance lost" + (LhFound ? ", " + Nm(side) + " discarded" : "") + ", attempt kept");
				ClearSetup();
				return;
			}
			if (LhFound)
			{
				if (!_Vw04Rules.LhBroken(side, b.FiveHigh, b.FiveLow, LhHigh, LhLow)) return;
				ev("I", Brk(side), at + " broke the unarmed " + Nm(side) + ": " + Nm(side) + " discarded, attempt kept, a new " + Nm(side) + " is sought while acceptance holds");
				ClearLh();
			}
			if (!_Vw04Rules.LhBar(side, HasPrev, b.FiveHigh, b.FiveLow, PrevHigh, PrevLow, b.Vwap)) return;
			LhFound = true; LhHigh = b.FiveHigh; LhLow = b.FiveLow; LhTime = t;
			LhTrigger = TickGrid.Round(EPriceRole.StopEntry, side > 0, _Vw04Rules.Trigger(side, b.FiveHigh, b.FiveLow, b.Tick), b.Tick);   // GX spec rev 1.3 §4.14.4 step 1: the stop entry the harder way
			ev("J", Nm(side), "time(" + _Vw04Rules.Clock(t) + ") low(" + _Vw04Rules.Num(b.FiveLow) + ") high(" + _Vw04Rules.Num(b.FiveHigh) + ") vwap(" + _Vw04Rules.Num(b.Vwap) + ") trigger(" + _Vw04Rules.Num(LhTrigger) + ")");
		}

		/// <summary>Section 4 step 2: the trend-day proxy on the 10:30 ET bar, once per day.</summary>
		private void morning(_Vw04Bar b)
		{
			MorningDone = true; Dir = 0;
			if (double.IsNaN(b.Atr5)) { ev("I", "warmup", "ATR5 not warm at 10:30 ET: no setup today"); return; }
			if (!b.HasPoc || double.IsNaN(Poc1000)) { ev("I", "no-profile", "developing RTH POC missing at " + (double.IsNaN(Poc1000) ? "10:00" : "10:30") + " ET: no setup today"); return; }
			if (double.IsNaN(Vwap1000) || double.IsNaN(b.Vwap)) { ev("I", "warmup", "RTH VWAP missing at " + (double.IsNaN(Vwap1000) ? "10:00" : "10:30") + " ET: no setup today"); return; }
			double slope = _Vw04Rules.SlopePerBar(Vwap1000, b.Vwap), mig = b.Poc - Poc1000;
			int dir = _Vw04Rules.MorningDir(MornClose, MornVwap, Vwap1000, b.Vwap, Poc1000, b.Poc, b.Atr5);
			int below = _Vw04Rules.ClosesThrough(+1, MornClose, MornVwap), above = _Vw04Rules.ClosesThrough(-1, MornClose, MornVwap);
			string through = dir > 0 ? below.ToString(CultureInfo.InvariantCulture) : dir < 0 ? above.ToString(CultureInfo.InvariantCulture) : "below " + below + " / above " + above;
			Dir = dir;
			ev("M", "MORNING", "dir(" + (dir > 0 ? "up" : dir < 0 ? "down" : "none") + ") closesThrough(" + through + "/" + MornClose.Count + ") slope(" + _Vw04Rules.Num(slope) + ") pocMig(" + _Vw04Rules.Num(mig) + ") atr5(" + _Vw04Rules.Num(b.Atr5) + ")");
			if (dir == 0) ev("I", "no-trend", "morning trend proxy false at 10:30 ET (closesThrough(" + through + ") <= " + _Vw04Rules.MaxClosesThrough + ", |slope| > " + _Vw04Rules.Num(_Vw04Rules.TrendSlopeAtr) + " x ATR5, |pocMig| >= " + _Vw04Rules.Num(_Vw04Rules.PocMigAtr) + " x ATR5 not all held): no setup today");
		}

		/// <summary>Section 4 steps 5-7: gates, trigger-passed, IB, stop, target, sizer; the arm asks the host to send the first stop in this CalcBar.</summary>
		private void tryArm(_Vw04Bar b, Func<int, double, double, double, int> size)
		{
			int side = Side;
			double tick = b.Tick, trigger = LhTrigger, lhHigh = LhHigh, lhLow = LhLow;
			string what = "side(" + side + ") trigger(" + _Vw04Rules.Num(trigger) + ") at " + _Vw04Rules.Clock(b.CloseEt) + " ET";
			if (Armed || side == 0) return;
			if (b.Position != 0) { log("position-open", what + ": position open, not armed, attempt kept"); return; }
			if (AttemptUsed) { log("attempt-used", what + ": the day's one attempt is used"); ClearLh(); return; }
			if (b.RollWindow) { log("roll-window", what + ": roll-window day, not armed, attempt kept"); return; }
			if (b.Blackout) { log("event-blackout", what + ": tier-1 blackout, not armed, attempt kept, " + Nm(side) + " stays pending"); return; }
			if (b.News) { log("news", what + ": NewsExitMinutes window, not armed, attempt kept, " + Nm(side) + " stays pending"); return; }
			if (!b.EntryOpen) { log("entry-cutoff", what + ": entry cut-off passed, not armed, attempt kept"); return; }
			if (_Vw04Rules.SideOff(side, b.AllowLong, b.AllowShort)) { consume(); log("side-off", what + " blocked by Side: attempt used"); return; }
			if (_Vw04Rules.TriggerPassed(side, b.Close, trigger)) { consume(); log("trigger-passed", what + ": close(" + _Vw04Rules.Num(b.Close) + ") already at or beyond the trigger: attempt used"); return; }
			if (!b.IbComplete) { consume(); log("no-ib", what + ": initial balance not complete: attempt used"); return; }
			double structural = TickGrid.Round(EPriceRole.Stop, side > 0, _Vw04Rules.SigmaStop(side, b.Vwap, b.Sigma, side < 0 ? b.StopSigmaShort : b.StopSigmaLong), tick);   // GX spec rev 1.3 §4.14.4 step 2: the structural stop away from the entry
			double widened = TickGrid.Round(EPriceRole.Stop, side > 0, _Vw04Rules.Widen(side, trigger, structural, b.FloorTicks * tick), tick);   // GX spec rev 1.3 §4.14.4 step 3: the widened stop re-rounded
			string risk = " risk$(" + _Vw04Rules.Num(Math.Abs(trigger - widened) * b.Bpv) + "/contract)";
			if (!_Vw04Rules.StopOk(side, trigger, structural, tick) || !_Vw04Rules.StopOk(side, trigger, widened, tick)) { consume(); log("stop-beyond-entry", what + ": structural(" + _Vw04Rules.Num(structural) + ") or stop(" + _Vw04Rules.Num(widened) + ") not at least 1 tick beyond the trigger" + ((!(double.IsNaN(widened) || double.IsInfinity(widened)) && side * (trigger - widened) > 0) ? " risk$/ct(" + _Vw04Rules.Num(Math.Abs(trigger - widened) * b.Bpv) + ")" : (!(double.IsNaN(structural) || double.IsInfinity(structural)) && side * (trigger - structural) > 0) ? " risk$/ct(" + _Vw04Rules.Num(Math.Abs(trigger - structural) * b.Bpv) + ")" : (double.IsNaN(widened) || double.IsInfinity(widened)) && (double.IsNaN(structural) || double.IsInfinity(structural)) ? " risk$/ct(n/a: no stop)" : " risk$/ct(n/a: stop on the wrong side of the entry)") + ": attempt used"); return; }
			bool oneSigma = side < 0 ? b.OneSigmaShort : b.OneSigmaLong;
			double target = TickGrid.Round(EPriceRole.Target, side > 0, _Vw04Rules.Target(side, oneSigma, b.IbHigh, b.IbLow, b.Vwap, b.Sigma), tick);   // GX spec rev 1.3 §4.14.4 step 5: the target away from the entry
			if (!_Vw04Rules.TargetOk(side, trigger, target, tick)) { consume(); log("no-target", what + ": target " + (oneSigma ? "OneSigma" : "IbExtreme") + "(" + _Vw04Rules.Num(target) + ") not at least 1 tick beyond the trigger" + risk + ": attempt used"); return; }
			int q = size(side, trigger, structural, widened);
			consume();
			if (q < 1) { log("size-0", what + " widenedStop(" + _Vw04Rules.Num(widened) + ") sizer q 0 (see the SIZE line for the binding cap)" + risk + ": attempt used"); return; }
			PSide = side; Trigger = trigger; Structural = structural; Widened = widened; Target = target;
			PLhHigh = lhHigh; PLhLow = lhLow; PBpv = b.Bpv;
			RestQty = 0; SendQty = q; Paused = false; Armed = true;
			Act |= _Vw04Act.Send;
			ev("J", "ARM", "side(" + side + ") trigger(" + _Vw04Rules.Num(trigger) + ") stop(" + _Vw04Rules.Num(structural) + ") widenedStop(" + _Vw04Rules.Num(widened) + ") target(" + _Vw04Rules.Num(target)
				+ ") R(" + _Vw04Rules.Num(Math.Abs(trigger - target) / Math.Max(tick, Math.Abs(trigger - widened))) + ") q(" + q + ") ib(" + _Vw04Rules.Num(b.IbLow) + "-" + _Vw04Rules.Num(b.IbHigh) + ")");
			ClearSetup();
		}

		/// <summary>Section 4 step 7: a consuming skip (or the arm) uses the day's attempt; the LH / HL is cleared.</summary>
		private void consume() { AttemptUsed = true; ClearLh(); }

		private void log(string key, string detail) { ev("I", key, detail); }
	}
}

#if !VW04_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _VW_04_FailedVWAPDefence : _VolumeProfileFuturesBase
	{
		// Spec 45 section 8.1: typed nested enums. EVw04Target is never named ETargetMode, so it cannot shadow GX's ETargetMode.
		public enum ESide { Both, LongOnly, ShortOnly }                          // default Both
		public enum EVw04Target { IbExtreme, OneSigma }                          // default IbExtreme (sweep: OneSigma)

		private const string ID = "VW-04";
		private const string RulesVersion = "spec45-rev1.2";

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public ESide Side { get; set; }
		[Input] public int AcceptClosesLong { get; set; }
		[Input] public int AcceptClosesShort { get; set; }
		[Input] public double AcceptSigmaLong { get; set; }
		[Input] public double AcceptSigmaShort { get; set; }
		[Input] public double StopSigmaLong { get; set; }
		[Input] public double StopSigmaShort { get; set; }
		[Input] public EVw04Target TargetLong { get; set; }
		[Input] public EVw04Target TargetShort { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		public _VW_04_FailedVWAPDefence(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Side = ESide.Both;
			AcceptClosesLong = 2; AcceptClosesShort = 2;
			AcceptSigmaLong = 0.25; AcceptSigmaShort = 0.25;
			StopSigmaLong = 0.5; StopSigmaShort = 0.5;
			TargetLong = EVw04Target.IbExtreme; TargetShort = EVw04Target.IbExtreme;
			NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "VW"; } }

		private IOrderPriced m_le, m_se;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_cfgLogged, m_floorResolved;
		private int m_floorTicks;
		private readonly _Vw04Book m_book = new _Vw04Book();
		private readonly _Vw04Vwap m_vwap = new _Vw04Vwap();
		private readonly _Vw04Buckets m_buckets = new _Vw04Buckets();
		private readonly List<DateTime> m_atrT = new List<DateTime>();
		private readonly List<double> m_atrH = new List<double>(), m_atrL = new List<double>(), m_atrC = new List<double>();
		private double m_atr5 = double.NaN;

		// Trade state.
		private bool m_inTrade;
		private int m_side, m_tradeQty;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR;

		protected override void Create()
		{
			base.Create();
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   // RthProfile() reads the developing Own RTH profile (morning-proxy POC leg)
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			GxOrderPrefix = "VW04"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650)
			m_se = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "VW04SE", EOrderAction.SellShort));
			m_le = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "VW04LE", EOrderAction.Buy));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   /* Analyst MC17 (A2-13): DevelopingSource is an [Input]; the chart's saved value replaces the Create() value, so re-apply it */ DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _Vw04Rules.InputProblems(AcceptClosesLong, AcceptClosesShort, AcceptSigmaLong, AcceptSigmaShort, StopSigmaLong, StopSigmaShort, NewsExitMinutes, NoEntryMinutesBeforeFlat);
			if (bad.Count > 0)
			{
				trace(ETraceLevel.Error, ID + " Error: invalid inputs: " + string.Join("; ", bad.ToArray()));
				throw new ArgumentException("_VW_04_FailedVWAPDefence: invalid inputs: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false;
			m_book.ResetRun(); m_vwap.Reset(); m_buckets.Reset();
			m_atrT.Clear(); m_atrH.Clear(); m_atrL.Clear(); m_atrC.Clear(); m_atr5 = double.NaN;
			m_rthFive = false;
			resetTrade();
		}

		private void resetTrade()
		{
			m_inTrade = false; m_side = 0; m_tradeQty = 0;
			m_fill = 0; m_mfe = 0; m_mae = 0; m_oneR = 0;
		}

		// Coder 2026-11-22 (owner 22:50 CT): catalogue 2.1 "no new entries after 15:30" as the NoEntryMinutesBeforeFlat input (default 25; 0 = off).
		private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }   // #146 date-aware cutoff

		/// <summary>Spec 45 section 4 intra-bar order: (00) rollResetOn(1) before any early return; (0) the day reset; (1) position tracking and exitBar;
		/// (2) the RTH VWAP / built 5-minute bars, then the pending-stop lifecycle with the same-bar fill-and-exit check; (4) morning proxy, acceptance, LH / HL and arm.</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();
			DateTime et = ToEastern(Bars.Time[0]);
			DateTime day = tradingDayKey(Bars.Time[0]);

			m_book.Act = _Vw04Act.None; m_book.Events.Clear();
			if (rollResetOn(1)) m_book.RollReset();                   // (00) every closed Data1 bar, before any early return

			if (m_book.NewDay(day)) m_vwap.Reset();                   // (0) before exitBar and the pending-stop lifecycle; the VWAP is never carried overnight

			int pos = StrategyInfo.MarketPosition;                    // (1)
			if (pos != 0 && !m_inTrade) onFill(pos);
			if (pos != 0) track();
			else if (GxInvalidate) GxInvalidate = false;
			GxMinutesToNews = minutesToNews();
			exitBar();
			applyDisarm();
			bool five = stepBars(et);                                 // RTH VWAP / sigma and the built 5-minute bars, once per Data1 bar (kept current while in a position)
			if (pos != 0) { afterExitBar(); flush(); return; }
			if (m_inTrade) onFlat();

			_Vw04Bar b = readBar(day, et, five, pos);
			if (m_book.Armed)
			{
				m_book.Pending(b);                                    // (2) after exitBar: GX drops the arm of a same-bar fill and exit inside exitBar
				if ((m_book.Act & _Vw04Act.Send) != 0)
				{
					int q = proposeSize(m_book.PSide, m_book.Trigger, m_book.Structural, m_book.Widened);
					if (m_book.PendingSize(q)) sendStop(q);
				}
				applyDisarm(); flush();
				return;                                               // while pending (or just cancelled / stopped out on the same bar) no new setup is armed on this bar
			}
			m_book.Setup(b, sizeFor);                                 // (4)
			if ((m_book.Act & _Vw04Act.Send) != 0) sendStop(m_book.SendQty);
			applyDisarm(); flush();
		}

		private bool m_rthFive;
		private DateTime m_bEnd;
		private double m_bH, m_bL, m_bC;

		/// <summary>Section 3: one closed Data1 bar into the RTH VWAP (RTH value bars by ET close time only) and the 24-hour 5-minute buckets; a completed bucket
		/// updates ATR5. Caches the completed bar.</summary>
		private bool stepBars(DateTime et)
		{
			if (IsRthValueBarEt(et)) m_vwap.Add(Bars.High[0], Bars.Low[0], Bars.Close[0], Bars.Volume[0]);   // RTH tested by ET close time, never IsRth()
			m_rthFive = false;
			DateTime end; double h, l, c;
			if (!m_buckets.Add(et, Bars.High[0], Bars.Low[0], Bars.Close[0], out end, out h, out l, out c)) return false;
			m_bEnd = end; m_bH = h; m_bL = l; m_bC = c;
			m_atrT.Insert(0, end); m_atrH.Insert(0, h); m_atrL.Insert(0, l); m_atrC.Insert(0, c);
			int keep = _Vw04Rules.AtrLength + 1;
			while (m_atrT.Count > keep) { int last = m_atrT.Count - 1; m_atrT.RemoveAt(last); m_atrH.RemoveAt(last); m_atrL.RemoveAt(last); m_atrC.RemoveAt(last); }
			m_atr5 = _Vw04Rules.MeanTrueRange(m_atrT, m_atrH, m_atrL, m_atrC, _Vw04Rules.AtrLength);
			DateTime gx = GlobexDate(Bars.Time[0]);
			m_rthFive = _Vw04Rules.RthFive(end, RthValueEndEt(gx), IsNoRthDay(gx));
			return true;
		}

		private _Vw04Bar readBar(DateTime day, DateTime et, bool five, int pos)
		{
			var b = new _Vw04Bar();
			b.Day = day; b.CloseEt = et.TimeOfDay;
			b.High = Bars.High[0]; b.Low = Bars.Low[0]; b.Close = Bars.Close[0];
			b.FiveDone = five; b.RthFive = five && m_rthFive;
			if (five) { b.FiveCloseEt = m_bEnd.TimeOfDay; b.FiveHigh = m_bH; b.FiveLow = m_bL; b.FiveClose = m_bC; }
			b.Vwap = m_vwap.Vwap; b.Sigma = m_vwap.Sigma;
			if (b.RthFive && (b.FiveCloseEt == _Vw04Rules.SlopeFromEt || b.FiveCloseEt == _Vw04Rules.ProxyEt))
			{
				VpExtra dev = null;
				try { dev = RthProfile(); } catch (Exception) { dev = null; }
				if (dev != null && dev.poc > 0 && !double.IsInfinity(dev.poc)) { b.HasPoc = true; b.Poc = dev.poc; }
			}
			b.Atr5 = m_atr5;
			b.IbComplete = Session.ibComplete; b.IbHigh = Session.ibHigh; b.IbLow = Session.ibLow;
			b.EntryOpen = entryOpen(); b.Blackout = EventBlackout; b.News = newsWindow();
			b.RollWindow = IsRollWindow(day) || rollOn(1);
			b.RthValueBar = IsRthValueBarEt(et);   // RTH tested by ET close time, never IsRth()
			b.Position = pos; b.GxArmed = GxArmed;
			b.AllowLong = Side != ESide.ShortOnly; b.AllowShort = Side != ESide.LongOnly;
			b.AcceptClosesLong = AcceptClosesLong; b.AcceptClosesShort = AcceptClosesShort;
			b.AcceptSigmaLong = AcceptSigmaLong; b.AcceptSigmaShort = AcceptSigmaShort;
			b.StopSigmaLong = StopSigmaLong; b.StopSigmaShort = StopSigmaShort;
			b.OneSigmaLong = TargetLong == EVw04Target.OneSigma; b.OneSigmaShort = TargetShort == EVw04Target.OneSigma;
			b.Tick = orderTick(); b.Bpv = bpv();   // rev 1.3 §4.14.2 item 1: MinMove / PriceScale (the book builds and rounds the order prices with it)
			ensureFloor();
			b.FloorTicks = m_floorTicks;
			return b;
		}

		private int sizeFor(int side, double trigger, double structural, double widened) { return proposeSize(side, trigger, structural, widened); }

		/// <summary>exitPlan only when q changed (never because GX is not armed), then the stop Send through the entry cut-off.</summary>
		private bool sendStop(int q)
		{
			int side = m_book.PSide;
			string name = side > 0 ? "VW04LE" : "VW04SE";
			if (q != m_book.RestQty)
			{
				configureGx();
				double gxStop = exitPlan(side > 0, m_book.Trigger, m_book.Structural, q, market(), name);
				if (double.IsNaN(gxStop)) { m_book.PlanRejected(); applyDisarm(); return false; }
				m_book.Widened = gxStop; m_book.RestQty = q;
			}
			if (side > 0) (entryOpen() ? m_le : null)?.Send(m_book.Trigger, q);
			else (entryOpen() ? m_se : null)?.Send(m_book.Trigger, q);
			return true;
		}

		/// <summary>Section 5 cancel paths: the book clears the pending stop and asks for a disarm; GX is disarmed when GxArmed while flat.</summary>
		private void applyDisarm()
		{
			if ((m_book.Act & _Vw04Act.Disarm) == 0) return;
			m_book.Act &= ~_Vw04Act.Disarm;
			if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
		}

		private void flush()
		{
			foreach (string e in m_book.Events)
			{
				int i = e.IndexOf('|'); int j = e.IndexOf('|', i + 1);
				string level = e.Substring(0, i), key = e.Substring(i + 1, j - i - 1), detail = e.Substring(j + 1);
				if (level == "M") { if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, ID + " MORNING " + detail); }
				else if (level == "J") { if (journalOn()) trace(ETraceLevel.Journal, ID + " " + key + " " + detail); }
				else logSkip(key, detail);
			}
			m_book.Events.Clear();
		}

		private void configureGx()
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = ETargetMode.SingleTarget;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			GxConfig.FinalTargetValue = Math.Abs(m_book.Target - m_book.Trigger);
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = -1;
			GxConfig.MaxHoldDays = 0;
			GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;
			GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;
			GxConfig.NewsExitMinutes = NewsExitMinutes;
		}

		private ExitMarket market()
		{
			ExitMarket mkt = new ExitMarket();
			mkt.Tick = orderTick(); mkt.FloorTicks = m_floorTicks;
			try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			mkt.EntryStop = m_book.Structural; mkt.SignalLow = m_book.PLhLow; mkt.SignalHigh = m_book.PLhHigh;
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);
			return mkt;
		}

		private void onFill(int pos)
		{
			m_inTrade = true;
			m_side = pos > 0 ? +1 : -1;
			m_book.Filled();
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
			double rDollars = m_oneR * bpv() * Math.Max(1, m_tradeQty);
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " EXIT reason(" + r + ") px(" + _Vw04Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ")");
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

		/// <summary>optionalCostFloor(1) (Ettienne 2026-12-20): resolved once per run (m_floorResolved reset in resetRun).</summary>
		private void ensureFloor()
		{
			if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }
		}

		private void logCfg()
		{
			m_cfgLogged = true;
			ensureFloor();
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") AcceptCloses(" + AcceptClosesLong + "/" + AcceptClosesShort + ") AcceptSigma(" + _Vw04Rules.Num(AcceptSigmaLong) + "/" + _Vw04Rules.Num(AcceptSigmaShort)
				+ " x sigma) StopSigma(" + _Vw04Rules.Num(StopSigmaLong) + "/" + _Vw04Rules.Num(StopSigmaShort) + " x sigma) Target(" + TargetLong + "/" + TargetShort + ") vwap(RthLocal) proxy(10:30 ET, closesThrough <= " + _Vw04Rules.MaxClosesThrough
				+ ", slope > " + _Vw04Rules.Num(_Vw04Rules.TrendSlopeAtr) + " x ATR5, pocMig >= " + _Vw04Rules.Num(_Vw04Rules.PocMigAtr) + " x ATR5) signal(from 11:30 ET) floorTicks(" + m_floorTicks + ") roll(" + RollDetection
				+ ") session(flat-by 15:55 ET, cut-off " + NoEntryMinutesBeforeFlat + " min) newsExitMin(" + (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off")
				+ ") sizing(" + SizingMode + " risk " + _Vw04Rules.Num(RiskPct) + ") family(" + PortfolioFamily + ")");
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
