// ## 1. Identity
// Catalogue ID: SP-07
// ID mapping: SP-07 -> _SP_07_FailedFailureRe.Strategy.CS (class _SP_07_FailedFailureRe).
// Name: SP-07 failed-failure balance re-break
// Header version: 2
// Rules version: specs/strategies/40-sp-07-failed-failure-balance-rebreak.md Rev 1.1 (locked 2026-12-28). Full-spec rebuild in place of the 2026-11-15 sandbox port.
// Study class: _SP_07_FailedFailureRe
// File: sandbox/_SP_07_FailedFailureRe.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/40-sp-07-failed-failure-balance-rebreak.md Rev 1.1 (catalogue SP-07, final-synthesis Spec 4; PS-03 failure definition, spec 29; programme overview sections 3-8, 7.6a, 7.9).
// Taken from the source: the prior RTH value area (skipped across a roll splice), a PS-03-qualifying upside failure of the prior VAH (poke >= VAH + delta, delta = max(DeltaMinTicks x tick,
// DeltaAtr x ATR5), at most 1 close beyond, then 2 consecutive closes back inside; the poke bar's own close counted once; after an accepted poke a new poke needs a close strictly inside value),
// a second accepted break of the same edge (2 consecutive RTH 5-minute closes strictly above VAH + delta) in the failure session or the next RTH session (RebreakWindow), the first HL after the
// accepted re-break (5-minute low strictly above the previous 5-minute low and strictly above VAH), a buy-stop 1 tick above the HL bar high, the stop at the failure low - 1 tick widened to the
// cost floor, the target trigger + TargetWidthLong x W, flat by 15:55 ET; the short side is the mirror below VAL.
// Research assumption: none beyond the locked spec 40 section 14 decisions (all nine locked by Ettienne 2026-12-28).
// The port (Gate, ExitMode, honorExit, hostGate / entryCutoff, sandboxBook / RestingEntry, the Data1 ring lbBar / requireRing, the Data2 guard, a single poke-and-close-back failure bar, the
// same-session-only re-break, long only) is replaced by this rebuild; the file and class name are kept (spec 40 section 14 item 9).
//
// ## 3. Hypothesis
// Mechanism: a balance break fails (back inside), shorts pile in for the rotation, then price re-breaks the same edge. Both the failed-break faders and the original breakout's stopped-out longs
// re-enter or cover (catalogue SP-07 "Why it might work"). A hypothesis; evidence D, untested.
// Link: specs/strategies/40-sp-07-failed-failure-balance-rebreak.md section 1. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: the level bar is the first Data1 bar with ET close strictly after 09:30 (normally 09:31); it reads the prior RTH profile once (warmup when missing or VAH not above VAL,
// prior-crosses-roll across a splice; either drops a carried failure). Each completed 24-hour 5-minute bar built from closed Data1 bars updates ATR5. Each complete RTH 5-minute bar built from
// closed Data1 bars updates the upside (long) and downside (short) failure episodes, the re-break count of a stored failure and the HL search after an accepted re-break. The first HL bar arms
// the buy-stop SP07LE 1 tick above its high (sell-stop SP07SE 1 tick below the LH bar low), re-sent on every closed Data1 bar while pending.
// Management: none from the host; no break-even, no trail, no adds, no time stop.
// Exit: GX stop SP07LS / SP07SS, target SP07LT / SP07ST, market exits SP07LX / SP07SX, protective SP07LF / SP07SF; flat by 15:55 ET, news exit when NewsExitMinutes > 0. The host sends no exit
// order of its own; exitPlan is called in the same CalcBar as the first stop Send.
//
// ## 5. Timing
// Signal evaluated: closed Data1 bars only. CalcBar returns unless Bars.Status is EBarState.Close. Intra-bar order (spec 40 section 4): (00) rollResetOn(1) on every closed Data1 bar before any
// early return; (0) the day reset and the prior-profile read; (1) position tracking; (2) GxMinutesToNews = minutesToNews(), exitBar; (3) the pending-stop lifecycle including the same-bar
// fill-and-exit check (while flat, m_armed && !GxArmed), which GX only makes visible inside exitBar; (4) the new completed 5-minute bars built from Data1; (5) failure, re-break, HL and arm.
// Order sent: stop SP07LE / SP07SE on the arming bar (never on a Data1 bar closing before 09:45 ET), re-sent on every closed Data1 bar while pending.
// Can fill: a later Data1 bar for the resting stop. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: one attempt per trading day, both sides together. The attempt is used when the stop entry is first armed, or by a side-off, trigger-passed, no-target, stop-beyond-entry or size-0
// skip at the arm (each also consumes the failure). An event-blackout, news, entry-cutoff or before-09:45 block at the arm keeps the attempt and the failure.
// Same session after a stop: no. A cancelled or expired stop does not give the attempt back. A stop that fills and is closed on the same bar also uses the attempt and the failure.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: ES first; NQ as replication (catalogue SP-07). Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, AdvDataStream).
// Data1: @ES 1-minute, 24h Globex template, dxFeed continuous unadjusted. The RTH 5-minute bars and the 24-hour 5-minute bars for ATR5 are built from closed Data1 bars by ET clock buckets.
// Tests use data through 2024-12-31 only.
// Data2: a separate 1-day series of the same instrument for ThreeCap (ADV20) only; the research chart sets AdvDataStream = 2 (the input default stays 0 = not set). Nothing reads DailyContext.
// Further series: Not applicable
// Warmup: one completed Own RTH profile (the prior value area); 15 closed 24-hour 5-minute bars for ATR5.
//
// ## 9. Entry and filters
// All of these must be true: a PS-03-qualifying failure of the prior RTH VA edge, an accepted re-break of the same stored edge inside RebreakWindow, the first HL (short: LH) after it in the same
// session, the Data1 bar at or after 09:45 ET, the Side input allows the side, not a roll-window day (IsRollWindow(day) || rollOn(1)), no EventBlackout, not inside the NewsExitMinutes window,
// the entry cut-off open, the day's attempt unused, no open position, the Data1 close not already at or beyond the trigger, the target at least 1 tick beyond the trigger, the stop at least
// 1 tick beyond the trigger and a sizer q of at least 1.
// Skip when: warmup, prior-crosses-roll, window-expired, hl-broken, back-inside, trigger-passed, stop-beyond-entry, no-target, roll-window, news, event-blackout, side-off, size-0, attempt-used,
// position-open, entry-cutoff, entry-expired, before-0945, plan-rejected (rate-limited lines through logSkip, each naming the condition; window-expired at Verbose).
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
// Entry order: SP07LE (buy-stop) / SP07SE (sell-stop), Contracts.UserSpecified with q in Send.
// Exit orders: GX only (prefix SP07): SP07LS / SP07SS stop, SP07LT / SP07ST target, SP07LX / SP07SX market exits, SP07LF / SP07SF protective stops. The host creates no exit orders.
// Fill assumption: a stop rests until filled, cancelled or expired. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: GxMinutesToNews = minutesToNews() and exitBar on every closed Data1 bar. GxInvalidate stays false and is cleared whenever flat. No break-even, no trail, no adds.
//
// ## 13. Exits
// Hard stop: the failure low - 1 tick (short: the failure high + 1 tick), widened to optionalCostFloor(1) ticks from the trigger when shorter; GX EntryProvided. Any R in the logs uses the widened stop.
// Target: trigger + TargetWidthLong x W (short: trigger - TargetWidthShort x W), W = the failure session's prior VAH - VAL; GX SingleTarget, FinalTargetUnit Points.
// Time exit: flat by 15:55 ET (GxConfig.SessionExit = FlatBy, FlatByHHMM = -1, early-close aware); TimeStopBars / TimeStopMinutes / MaxHoldDays 0. No overnight hold.
// Invalidation: before the fill, a completed RTH 5-minute bar with a low strictly below the HL bar low (hl-broken), a completed RTH 5-minute close strictly back inside the edge (back-inside), a
// roll-window day (roll-window), the entry cut-off (entry-expired), trigger-passed on the first resend after a blackout / news pause, and the day reset cancel the pending stop (exitDisarm when
// GxArmed while flat, logged). No post-fill invalidation exit.
//
// ## 14. Regimes
// Suitable: balance days where a failed break of value is followed by a second, accepted break of the same edge.
// Unsuitable: one-way trend days without a failed break first, roll-window days, tier-1 news windows.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "SP").
// Engines enabled: F-SESS (tradingDayKey, sessionClock, RthValueEndEt, IsNoRthDay, IsRollWindow, rollResetOn), F-PROF (PriorRthProfile, DevelopingSource Own, OwnProfileWindow Rth,
// profileCrossesRoll), M-EVENT (T1 -2/+10), M-INSTR (cost floor), embedded GX. PRICEACTION and M-DAILY are not used.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10 (no flatten). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; 5-minute bars are built only from closed Data1 bars and complete when the Data1 bar that ends the bucket closes.
// Repaint: Not applicable (closed bars only).
// Survivorship: Not applicable
// Rolls: no entry on a roll-window day (IsRollWindow(day) || rollOn(1)); a prior RTH profile across a splice gives no level and drops a carried failure (prior-crosses-roll, read through
// profileCrossesRoll because PriorRthProfile() does not stamp VpExtra.crossesRoll); rollResetOn(1) clears carried state and a pending stop on every closed Data1 bar; continuous unadjusted data.
// Data quality: the failures, episodes, built bars and frozen prices live in member variables, never deep Bars[k] reads. ATR5 uses high - low for a 5-minute bar whose predecessor is not exactly
// 5 minutes earlier (the daily halt, a missing bar). A 5-minute bucket whose ending Data1 bar is missing, or that an early close cuts short, is not complete and is not counted. RTH 5-minute bars
// are tested by ET close time, never IsRth().
// Other: the pending stop and the HL search stay inside the session of the accepted re-break and are never carried overnight.
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core is fixed; the registered sweep is RebreakWindow {SameSession, TwoSessions} (2 cells). The sweep stays in the catalogue.
//
// Input: Side
// Purpose: direction filter (spec 40 section 4 step 8).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly blocks a short arm and ShortOnly a long arm, each with a rate-limited side-off Info line that uses the day's attempt and consumes the failure.
// Interactions: one attempt per trading day is shared by both sides; both sides' failures are still tracked.
// Fixed or research-tuned: fixed
//
// Input: RebreakWindow
// Purpose: how long after the failure the accepted re-break may complete (spec 40 section 4 step 4; catalogue SP-07 sweep axis).
// Default: TwoSessions
// Units: enum ERebreakWindow { SameSession, TwoSessions } (RTH sessions)
// Range: SameSession, TwoSessions
// Effect: TwoSessions lets the accepted re-break complete in the failure session or the next RTH session; SameSession only in the failure session. A no-RTH date does not count as a session.
// Interactions: a carried failure keeps its stored edge and failure low; a new failure on the next session replaces it; a day-2 warmup / prior-crosses-roll drops it.
// Fixed or research-tuned: research-tuned (sweep axis SameSession / TwoSessions)
//
// Input: DeltaMinTicksLong / DeltaMinTicksShort
// Purpose: the minimum delta beyond the edge (catalogue section 2.1).
// Default: 2
// Units: ticks
// Range: 0 or more. A negative value logs an Error and throws an ArgumentException at StartCalc.
// Effect: delta = max(DeltaMinTicks x tick, DeltaAtr x ATR5) is never below this many ticks; it sets the poke and the re-break threshold.
// Interactions: DeltaAtrLong / DeltaAtrShort; ATR5.
// Fixed or research-tuned: fixed
//
// Input: DeltaAtrLong / DeltaAtrShort
// Purpose: the ATR part of delta (catalogue section 2.1).
// Default: 0.10
// Units: x ATR5 (a multiple, not a percentage)
// Range: 0 or more. A negative or non-finite value logs an Error and throws an ArgumentException at StartCalc.
// Effect: a larger value needs a deeper poke and a stronger re-break close.
// Interactions: DeltaMinTicksLong / DeltaMinTicksShort; ATR5 (14 closed 24-hour 5-minute bars, simple mean).
// Fixed or research-tuned: fixed
//
// Input: TargetWidthLong / TargetWidthShort
// Purpose: the target distance from the trigger (catalogue SP-07 "target 1.0 W").
// Default: 1.0
// Units: x prior VA width W (a multiple, not a percentage)
// Range: above 0. A value of 0 or less, or non-finite, logs an Error and throws an ArgumentException at StartCalc.
// Effect: long target = trigger + TargetWidthLong x W; short target = trigger - TargetWidthShort x W.
// Interactions: W is the failure session's prior VAH - VAL.
// Fixed or research-tuned: fixed
//
// Input: NewsExitMinutes
// Purpose: pre-release exit and entry window (programme overview section 7.6).
// Default: 0 (off)
// Units: minutes
// Range: 0 to 120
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
// catalogue-default: judge this file by the catalogue section 2.3 controls; compare with PS-03 and the PS-01 acceptance pullback on the same edges (catalogue SP-07 "Test", deferred to the trapped-trader round).
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/Sp07Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified.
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
// journalArm name: SP07LE / SP07SE.
// logSignal tag: SP-07
// Skip / flatten lines: SP-07 CFG / LEVEL / FAIL / REBREAK / HL / ARM / EXIT, and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the CFG / LEVEL and skip lines, Verbose for episode detail and window-expired). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together,
// also rename the internal _Sp07Rules, _Sp07Buckets, _Sp07Episode, _Sp07Side, _Sp07Book and ESp07Ev.
// The pure rules (_Sp07Rules, _Sp07Buckets, _Sp07Episode, _Sp07Side, _Sp07Book) compile off-MC under SP07_OFFMC for tests/Sp07Tests; the strategy class is behind #if !SP07_OFFMC.
// No sandbox file derives from this class.
// IOG is disabled.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>What one complete RTH 5-minute bar did to a side's failure episode (spec 40 section 4 step 2).</summary>
	[Flags]
	internal enum ESp07Ev { None = 0, Warmup = 1, AwaitCleared = 2, Poke = 4, Accepted = 8, Failed = 16 }

	/// <summary>SP-07 rules that do not touch MultiCharts (spec 40 sections 3, 4, 5, 5a, 8). tests/Sp07Tests compiles this file with SP07_OFFMC.
	/// Side convention: +1 = long (an upside failure of VAH, then a re-break above VAH and an HL), -1 = short (the mirror below VAL).</summary>
	internal static class _Sp07Rules
	{
		public static readonly TimeSpan FiveMinutes = TimeSpan.FromMinutes(5);
		public static readonly TimeSpan RthOpenEt = new TimeSpan(9, 30, 0);
		public static readonly TimeSpan BlockEndEt = new TimeSpan(9, 45, 0);
		public const int AtrLength = 14;
		public const int MaxBeyond = 1;
		public const int InsideCloses = 2;
		public const int RebreakCloses = 2;

		/// <summary>Section 4 step 1: the prior value area for the day. null when usable, else warmup or prior-crosses-roll.</summary>
		public static string LevelCheck(bool hasPrior, double vah, double val, bool crossesRoll)
		{
			if (!hasPrior || double.IsNaN(vah) || double.IsNaN(val) || !(vah > val)) return "warmup";
			if (crossesRoll) return "prior-crosses-roll";
			return null;
		}

		/// <summary>Section 3 / section 4 step 2: delta = max(minTicks x tick, atrMult x ATR5); NaN while ATR5 is NaN (warm-up).</summary>
		public static double Delta(int minTicks, double tick, double atrMult, double atr5)
		{
			if (double.IsNaN(atr5)) return double.NaN;
			return Math.Max(minTicks * tick, atrMult * atr5);
		}

		/// <summary>Section 3 (spec 26 I14): two 5-minute bars are contiguous when exactly 5 minutes apart.</summary>
		public static bool Contiguous(DateTime t, DateTime previous) { return t - previous == FiveMinutes; }

		/// <summary>Section 3: the true range of a bar; high - low when the previous bar is not contiguous or unknown.</summary>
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

		/// <summary>Section 2: the ET end of the 5-minute clock bucket that holds a close-stamped Data1 bar.</summary>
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

		/// <summary>Section 4 step 1: the level bar is the first closed Data1 bar with ET close strictly after 09:30.</summary>
		public static bool AfterRthOpen(TimeSpan closeEt) { return closeEt > RthOpenEt; }

		/// <summary>Section 4 step 6 (Prog 7.6a): no arm on a Data1 bar closing before 09:45 ET.</summary>
		public static bool OpeningBlock(TimeSpan closeEt) { return closeEt < BlockEndEt; }

		/// <summary>Section 4 step 2 / 5a: the poke, a high &gt;= VAH + delta (long) or a low &lt;= VAL - delta (short); exact equality counts.</summary>
		public static bool PokeHit(int side, double high, double low, double vah, double val, double delta)
		{
			if (double.IsNaN(delta)) return false;
			return side > 0 ? high >= vah + delta : low <= val - delta;
		}

		/// <summary>Section 4 step 2 / 5a: a close beyond the edge (long: above VAH; short: below VAL). Equality is neither beyond nor inside.</summary>
		public static bool BeyondClose(int side, double close, double vah, double val) { return side > 0 ? close > vah : close < val; }

		/// <summary>Section 4 step 2 / 5a: a close back inside for the count (long: below VAH; short: above VAL).</summary>
		public static bool InsideClose(int side, double close, double vah, double val) { return side > 0 ? close < vah : close > val; }

		/// <summary>Section 4 step 2 (G3): a close strictly inside value, VAL &lt; c &lt; VAH, clears awaitInside.</summary>
		public static bool StrictlyInside(double close, double val, double vah) { return val < close && close < vah; }

		/// <summary>Section 4 step 3 / 5a: a re-break close strictly beyond the stored edge + delta (long: c &gt; edge + delta; short: c &lt; edge - delta).</summary>
		public static bool RebreakClose(int side, double close, double edge, double delta)
		{
			if (double.IsNaN(delta)) return false;
			return side > 0 ? close > edge + delta : close < edge - delta;
		}

		/// <summary>Section 4 step 5 / 5a: the HL (short: LH) bar: low strictly above the previous RTH 5-minute low and strictly above the edge
		/// (short: high strictly below the previous high and strictly below the edge). hasPrev false = no previous completed RTH 5-minute bar.</summary>
		public static bool HlBar(int side, bool hasPrev, double low, double high, double prevLow, double prevHigh, double edge)
		{
			if (!hasPrev) return false;
			return side > 0 ? (low > prevLow && low > edge) : (high < prevHigh && high < edge);
		}

		/// <summary>Section 5 / 5a: a later RTH 5-minute bar breaks the HL (low strictly below the HL low; short: high strictly above the LH high).</summary>
		public static bool HlBroken(int side, double low, double high, double hlLow, double hlHigh) { return side > 0 ? low < hlLow : high > hlHigh; }

		/// <summary>Section 5 / 5a: a completed RTH 5-minute close strictly back inside the edge (long: c &lt; VAH; short: c &gt; VAL).</summary>
		public static bool BackInside(int side, double close, double edge) { return side > 0 ? close < edge : close > edge; }

		/// <summary>Section 4 step 5: trigger = HL bar high + 1 tick (short: LH bar low - 1 tick).</summary>
		public static double Trigger(int side, double hlHigh, double hlLow, double tick) { return side > 0 ? hlHigh + tick : hlLow - tick; }

		/// <summary>Section 4 step 5 / 5a: the Data1 close is already at or beyond the trigger.</summary>
		public static bool TriggerPassed(int side, double close, double trigger) { return side > 0 ? close >= trigger : close <= trigger; }

		/// <summary>Section 5: structural stop = failure low - 1 tick (short: failure high + 1 tick).</summary>
		public static double StructuralStop(int side, double failExtreme, double tick) { return side > 0 ? failExtreme - tick : failExtreme + tick; }

		/// <summary>Section 5: the structural stop widened to floorDistance from the trigger when shorter.</summary>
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
			double tol = 1e-6 * tick;   // GX spec rev 1.4 §4.14.4 item 4: tick-relative, exact on grid prices for any tick size
			return side > 0 ? stop <= trigger - tick + tol : stop >= trigger + tick - tol;
		}

		/// <summary>Section 5 / 5a: target = trigger + TargetWidthLong x W (short: trigger - TargetWidthShort x W).</summary>
		public static double Target(int side, double trigger, double widthMult, double w) { return side > 0 ? trigger + widthMult * w : trigger - widthMult * w; }

		/// <summary>Section 4 step 5: the target is at least 1 tick beyond the trigger.</summary>
		public static bool TargetOk(int side, double trigger, double target, double tick)
		{
			if (double.IsNaN(target)) return false;
			return side > 0 ? target >= trigger + tick - 1e-9 : target <= trigger - tick + 1e-9;
		}

		/// <summary>Section 4 step 4: the accepted re-break may complete at most this many RTH sessions after the failure session.</summary>
		public static int WindowExtra(bool twoSessions) { return twoSessions ? 1 : 0; }

		/// <summary>Section 4 step 8: Side blocks the side.</summary>
		public static bool SideOff(int side, bool allowLong, bool allowShort) { return side > 0 ? !allowLong : !allowShort; }

		/// <summary>Section 5 (B2): while flat, armed and GX no longer armed = the resting stop filled and was closed on the same bar.</summary>
		public static bool SameBarFillExit(bool armed, bool gxArmed, int position) { return position == 0 && armed && !gxArmed; }

		/// <summary>Section 8.1 (G13): invalid inputs, each named; empty when all are valid.</summary>
		public static List<string> InputProblems(int dmtLong, int dmtShort, double daLong, double daShort, double twLong, double twShort, int newsExitMinutes, int noEntryMinutes)
		{
			var bad = new List<string>();
			if (dmtLong < 0) bad.Add("DeltaMinTicksLong(" + dmtLong + ") must be >= 0");
			if (dmtShort < 0) bad.Add("DeltaMinTicksShort(" + dmtShort + ") must be >= 0");
			if (!(daLong >= 0) || double.IsInfinity(daLong)) bad.Add("DeltaAtrLong(" + Num(daLong) + ") must be >= 0");
			if (!(daShort >= 0) || double.IsInfinity(daShort)) bad.Add("DeltaAtrShort(" + Num(daShort) + ") must be >= 0");
			if (!(twLong > 0) || double.IsInfinity(twLong)) bad.Add("TargetWidthLong(" + Num(twLong) + ") must be > 0");
			if (!(twShort > 0) || double.IsInfinity(twShort)) bad.Add("TargetWidthShort(" + Num(twShort) + ") must be > 0");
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

		/// <summary>Section 9 (N4): ET HH:mm with the colon escaped, invariant culture.</summary>
		public static string Clock(TimeSpan t) { return t.ToString(@"hh\:mm", CultureInfo.InvariantCulture); }
	}

	/// <summary>Builds 5-minute bars from closed Data1 bars by ET clock buckets (spec 40 sections 2, 3). A bucket completes when the Data1 bar that ends it
	/// closes; a bucket whose ending bar is missing is dropped when a later bucket starts.</summary>
	internal sealed class _Sp07Buckets
	{
		private bool m_open;
		private DateTime m_end;
		private double m_h, m_l, m_c;

		public void Reset() { m_open = false; m_end = DateTime.MinValue; m_h = m_l = m_c = double.NaN; }

		/// <summary>One closed Data1 bar (ET stamp). True when a 5-minute bar completed on this bar.</summary>
		public bool Add(DateTime et, double high, double low, double close, out DateTime end, out double h, out double l, out double c)
		{
			end = DateTime.MinValue; h = l = c = double.NaN;
			DateTime be = _Sp07Rules.BucketEnd(et);
			if (!m_open || be != m_end || et < m_end - _Sp07Rules.FiveMinutes)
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

	/// <summary>One side's PS-03-qualifying failure episode (spec 40 section 4 step 2, section 5a), measured against the current session's prior value area.</summary>
	internal sealed class _Sp07Episode
	{
		public readonly int Side;
		public bool Active { get; private set; }
		public bool AwaitInside { get; private set; }
		public double Extreme { get; private set; }
		public int Beyond { get; private set; }
		public int Inside { get; private set; }
		public double Delta { get; private set; }

		public _Sp07Episode(int side) { Side = side; Reset(); }

		public void Reset()
		{
			Active = false; AwaitInside = false;
			Extreme = double.NaN; Beyond = 0; Inside = 0; Delta = double.NaN;
		}

		/// <summary>One complete RTH 5-minute bar. Failed is reported when the inside count reaches 2 with at most 1 close beyond.</summary>
		public ESp07Ev Bar(double high, double low, double close, double vah, double val, double delta)
		{
			ESp07Ev ev = ESp07Ev.None;
			if (!Active)
			{
				if (AwaitInside)
				{
					if (!_Sp07Rules.StrictlyInside(close, val, vah)) return ev;
					AwaitInside = false;
					ev |= ESp07Ev.AwaitCleared;
				}
				if (double.IsNaN(delta)) return ev | ESp07Ev.Warmup;
				if (!_Sp07Rules.PokeHit(Side, high, low, vah, val, delta)) return ev;
				Active = true; Delta = delta;
				Extreme = Side > 0 ? low : high;
				Beyond = _Sp07Rules.BeyondClose(Side, close, vah, val) ? 1 : 0;
				Inside = _Sp07Rules.InsideClose(Side, close, vah, val) ? 1 : 0;
				ev |= ESp07Ev.Poke;
			}
			else
			{
				Extreme = Side > 0 ? Math.Min(Extreme, low) : Math.Max(Extreme, high);
				if (_Sp07Rules.BeyondClose(Side, close, vah, val)) { Beyond++; Inside = 0; }
				else if (_Sp07Rules.InsideClose(Side, close, vah, val)) Inside++;
				else Inside = 0;
			}
			if (Beyond > _Sp07Rules.MaxBeyond)
			{
				Active = false; Inside = 0; AwaitInside = true;
				return ev | ESp07Ev.Accepted;
			}
			if (Inside >= _Sp07Rules.InsideCloses && Beyond <= _Sp07Rules.MaxBeyond)
			{
				Active = false;   // the failure qualifies; a later poke may start a new episode (it replaces this failure)
				return ev | ESp07Ev.Failed;
			}
			return ev;
		}
	}

	/// <summary>One side's stored failure and what followed it (spec 40 section 4 steps 3-5): the stored edge, failure extreme and W, the re-break count,
	/// the accepted re-break and the HL.</summary>
	internal sealed class _Sp07Side
	{
		public readonly int Side;
		public readonly _Sp07Episode Episode;
		public bool HasFailure;
		public double Edge, OtherEdge, FailExtreme, W;
		public DateTime FailDay, FailTime;
		public int FailSession, Beyond;
		public int RebreakCount;
		public bool Accepted;
		public DateTime AcceptDay, AcceptTime;
		public bool HlFound, HlBlocked;
		public double HlLow, HlHigh, Trigger;

		public _Sp07Side(int side) { Side = side; Episode = new _Sp07Episode(side); ClearFailure(); }

		public void ClearFailure()
		{
			HasFailure = false; Edge = OtherEdge = FailExtreme = W = double.NaN;
			FailDay = FailTime = DateTime.MinValue; FailSession = 0; Beyond = 0;
			RebreakCount = 0; Accepted = false; AcceptDay = AcceptTime = DateTime.MinValue;
			ClearHl();
		}

		public void ClearHl() { HlFound = false; HlBlocked = false; HlLow = HlHigh = Trigger = double.NaN; }

		public void SetFailure(double edge, double otherEdge, double extreme, DateTime day, DateTime time, int session)
		{
			ClearFailure();
			HasFailure = true; Edge = edge; OtherEdge = otherEdge; FailExtreme = extreme; W = Math.Abs(edge - otherEdge);
			FailDay = day; FailTime = time; FailSession = session;
		}
	}

	/// <summary>The SP-07 setup state across sessions (spec 40 section 4): both sides, the RTH session count (no-RTH dates excluded), the previous completed
	/// RTH 5-minute bar and the day's attempt / level state.</summary>
	internal sealed class _Sp07Book
	{
		public readonly _Sp07Side Up = new _Sp07Side(+1);
		public readonly _Sp07Side Down = new _Sp07Side(-1);
		public int Session;
		public DateTime RthDay = DateTime.MinValue;
		public bool HasPrevRth;
		public double PrevLow = double.NaN, PrevHigh = double.NaN;
		public DateTime Day = DateTime.MinValue;
		public bool AttemptUsed, LevelRead, LevelOk;
		public double Vah = double.NaN, Val = double.NaN;

		public _Sp07Side SideOf(int side) { return side > 0 ? Up : Down; }

		/// <summary>StartCalc: everything, carried failures included.</summary>
		public void Clear()
		{
			Up.ClearFailure(); Down.ClearFailure(); Up.Episode.Reset(); Down.Episode.Reset();
			Session = 0; RthDay = DateTime.MinValue; HasPrevRth = false; PrevLow = PrevHigh = double.NaN;
			Day = DateTime.MinValue; AttemptUsed = false; LevelRead = false; LevelOk = false; Vah = Val = double.NaN;
		}

		/// <summary>Day reset (section 4 step 1): the attempt and the level read restart; carried failures are kept.</summary>
		public bool Roll(DateTime day)
		{
			if (day == Day) return false;
			Day = day; AttemptUsed = false; LevelRead = false; LevelOk = false; Vah = Val = double.NaN;
			return true;
		}

		/// <summary>rollResetOn(1) or a day-2 level skip: carried failures, accepted re-breaks and HLs of both sides are dropped.</summary>
		public void DropCarried()
		{
			Up.ClearFailure(); Down.ClearFailure();
		}

		/// <summary>A complete RTH 5-minute bar of trading day day opens a new RTH session when the day differs from the last RTH day.</summary>
		public bool NewRthSession(DateTime day)
		{
			if (day == RthDay) return false;
			RthDay = day; Session++;
			return true;
		}
	}
}

#if !SP07_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _SP_07_FailedFailureRe : _VolumeProfileFuturesBase
	{
		// Spec 40 section 8.1: typed nested enums.
		public enum ESide { Both, LongOnly, ShortOnly }                          // default Both
		public enum ERebreakWindow { SameSession, TwoSessions }                  // default TwoSessions

		private const string ID = "SP-07";
		private const string RulesVersion = "spec40-rev1.1";

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public ESide Side { get; set; }
		[Input] public ERebreakWindow RebreakWindow { get; set; }
		[Input] public int DeltaMinTicksLong { get; set; }
		[Input] public int DeltaMinTicksShort { get; set; }
		[Input] public double DeltaAtrLong { get; set; }
		[Input] public double DeltaAtrShort { get; set; }
		[Input] public double TargetWidthLong { get; set; }
		[Input] public double TargetWidthShort { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		public _SP_07_FailedFailureRe(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Side = ESide.Both; RebreakWindow = ERebreakWindow.TwoSessions;
			DeltaMinTicksLong = 2; DeltaMinTicksShort = 2;
			DeltaAtrLong = 0.10; DeltaAtrShort = 0.10;
			TargetWidthLong = 1.0; TargetWidthShort = 1.0;
			NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "SP"; } }

		private IOrderPriced m_le, m_se;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_cfgLogged, m_floorResolved;
		private int m_floorTicks;
		private readonly _Sp07Book m_book = new _Sp07Book();
		private readonly _Sp07Buckets m_buckets = new _Sp07Buckets();
		private readonly List<DateTime> m_atrT = new List<DateTime>();
		private readonly List<double> m_atrH = new List<double>(), m_atrL = new List<double>(), m_atrC = new List<double>();
		private double m_atr5 = double.NaN;

		// Pending stop entry (spec 40 section 5).
		private bool m_armed, m_paused;
		private int m_restQty, m_pSide;
		private double m_trigger = double.NaN, m_structural = double.NaN, m_widened = double.NaN, m_target = double.NaN;
		private double m_hlLow = double.NaN, m_hlHigh = double.NaN, m_edge = double.NaN, m_sigLow = double.NaN, m_sigHigh = double.NaN;

		// Trade state.
		private bool m_inTrade;
		private int m_side, m_tradeQty;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR;

		protected override void Create()
		{
			base.Create();
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   // PriorRthProfile() reads the completed Own RTH profile
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			GxOrderPrefix = "SP07"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650)
			m_le = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "SP07LE", EOrderAction.Buy));
			m_se = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "SP07SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   /* Analyst MC17 (A2-13): DevelopingSource is an [Input]; the chart's saved value replaces the Create() value, so re-apply it */ DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _Sp07Rules.InputProblems(DeltaMinTicksLong, DeltaMinTicksShort, DeltaAtrLong, DeltaAtrShort, TargetWidthLong, TargetWidthShort, NewsExitMinutes, NoEntryMinutesBeforeFlat);
			if (bad.Count > 0)
			{
				trace(ETraceLevel.Error, ID + " Error: invalid inputs: " + string.Join("; ", bad.ToArray()));
				throw new ArgumentException(ID + " invalid inputs: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false;
			m_book.Clear(); m_buckets.Reset();
			m_atrT.Clear(); m_atrH.Clear(); m_atrL.Clear(); m_atrC.Clear(); m_atr5 = double.NaN;
			clearPending();
			resetTrade();
		}

		private void resetTrade()
		{
			m_inTrade = false; m_side = 0; m_tradeQty = 0;
			m_fill = 0; m_mfe = 0; m_mae = 0; m_oneR = 0;
		}

		private void clearPending()
		{
			m_armed = false; m_paused = false; m_restQty = 0; m_pSide = 0;
			m_trigger = m_structural = m_widened = m_target = double.NaN;
			m_hlLow = m_hlHigh = m_edge = m_sigLow = m_sigHigh = double.NaN;
		}

		// Coder 2026-11-22 (owner 22:50 CT): catalogue 2.1 "no new entries after 15:30" as the NoEntryMinutesBeforeFlat input (default 25; 0 = off).
		private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }   // #146 date-aware cutoff

		/// <summary>Spec 40 section 4 intra-bar order: (00) rollResetOn(1) before any early return; (0) the day reset; (1) position tracking; (2) exitBar;
		/// (3) the pending-stop lifecycle with the same-bar fill-and-exit check; (4) the built 5-minute bars; (5) failure, re-break, HL and arm.</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();
			DateTime et = ToEastern(Bars.Time[0]);
			TimeSpan closeEt = et.TimeOfDay;
			DateTime day = tradingDayKey(Bars.Time[0]);

			if (rollResetOn(1)) rollReset();                          // (00) every closed Data1 bar, before any early return

			bool newDay = m_book.Roll(day);                           // (0) before exitBar and the pending-stop lifecycle
			if (newDay) newDayReset();

			int pos = StrategyInfo.MarketPosition;                    // (1)
			if (pos != 0 && !m_inTrade) onFill(pos);
			if (pos != 0) track();
			else if (GxInvalidate) GxInvalidate = false;
			GxMinutesToNews = minutesToNews();
			exitBar();                                                // (2)
			if (pos != 0)
			{
				// keep the built 5-minute bars, ATR5 and the previous RTH bar current while in a position
				if (stepBuckets(et) && m_rthFive) { if (m_book.NewRthSession(m_bDay)) sessionStart(); rememberRth(); }
				afterExitBar(); return;
			}
			if (m_inTrade) onFlat();

			bool five = stepBuckets(et);                              // (4) built once per Data1 bar, also while a stop is pending
			pendingLifecycle(day, closeEt, five);                     // (3) after exitBar: GX drops the arm of a same-bar fill and exit inside exitBar
			if (m_armed) { if (five && m_rthFive) rememberRth(); return; }
			if (!m_book.LevelRead && _Sp07Rules.AfterRthOpen(closeEt)) readLevel(day);
			if (five) fiveMinuteBar(day, closeEt);
			else retryBlockedHl(day, closeEt);
		}

		private bool m_rthFive;
		private DateTime m_bEnd, m_bDay;
		private double m_bH, m_bL, m_bC;

		/// <summary>Section 3: one closed Data1 bar into the 24-hour 5-minute buckets; a completed bucket updates ATR5. Caches the completed bar.</summary>
		private bool stepBuckets(DateTime et)
		{
			m_rthFive = false;
			DateTime end; double h, l, c;
			if (!m_buckets.Add(et, Bars.High[0], Bars.Low[0], Bars.Close[0], out end, out h, out l, out c)) return false;
			m_bEnd = end; m_bH = h; m_bL = l; m_bC = c;
			m_atrT.Insert(0, end); m_atrH.Insert(0, h); m_atrL.Insert(0, l); m_atrC.Insert(0, c);
			int keep = _Sp07Rules.AtrLength + 1;
			while (m_atrT.Count > keep) { int last = m_atrT.Count - 1; m_atrT.RemoveAt(last); m_atrH.RemoveAt(last); m_atrL.RemoveAt(last); m_atrC.RemoveAt(last); }
			m_atr5 = _Sp07Rules.MeanTrueRange(m_atrT, m_atrH, m_atrL, m_atrC, _Sp07Rules.AtrLength);
			DateTime gx = GlobexDate(Bars.Time[0]);
			m_bDay = tradingDayKey(Bars.Time[0]);
			m_rthFive = _Sp07Rules.RthFive(end, RthValueEndEt(gx), IsNoRthDay(gx));
			return true;
		}

		private void rememberRth() { m_book.HasPrevRth = true; m_book.PrevLow = m_bL; m_book.PrevHigh = m_bH; }

		/// <summary>Section 4 (00) / section 7: a roll splice clears carried failures, accepted re-breaks, HLs and a pending stop (roll-window).</summary>
		private void rollReset()
		{
			bool had = m_book.Up.HasFailure || m_book.Down.HasFailure || m_armed;
			if (m_armed) cancelPending("roll-window", "roll splice on this Data1 bar: pending stop cancelled, attempt used");
			m_book.DropCarried();
			m_book.Up.Episode.Reset(); m_book.Down.Episode.Reset();
			if (had) logSkip("roll-window", "roll splice on this Data1 bar: carried failure / re-break / HL state cleared");
		}

		/// <summary>Section 4 step 1: a new trading day cancels a pending stop left from the previous day and clears the attempt; carried failures stay.</summary>
		private void newDayReset()
		{
			if (m_armed) cancelPending("entry-expired", "pending stop left from the previous trading day cancelled at the day reset");
		}

		/// <summary>Section 4 step 1: the prior RTH value area, once per day; warmup / prior-crosses-roll drop a carried failure (G4 b).</summary>
		private void readLevel(DateTime day)
		{
			VpExtra prior = null;
			try { prior = PriorRthProfile(); } catch (Exception) { prior = null; }
			bool crosses = prior != null && (prior.crossesRoll || profileCrossesRoll(prior));
			double vah = prior != null ? prior.vah : double.NaN, val = prior != null ? prior.val : double.NaN;
			string key = _Sp07Rules.LevelCheck(prior != null, vah, val, crosses);
			string d = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
			m_book.LevelRead = true;
			if (traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, ID + " LEVEL day(" + d + ") vah(" + _Sp07Rules.Num(vah) + ") val(" + _Sp07Rules.Num(val) + ") width(" + _Sp07Rules.Num(vah - val) + ") crossesRoll(" + crosses + ")");
			if (key != null)
			{
				m_book.LevelOk = false;
				bool carried = m_book.Up.HasFailure || m_book.Down.HasFailure;
				m_book.DropCarried();
				m_book.Up.Episode.Reset(); m_book.Down.Episode.Reset();
				logSkip(key, "day " + d + ": prior RTH profile(" + (prior != null) + ") vah(" + _Sp07Rules.Num(vah) + ") val(" + _Sp07Rules.Num(val) + ")" + (key == "warmup" ? " not usable" : " spans a roll splice")
					+ (carried ? "; carried failure dropped" : ""));
				return;
			}
			m_book.LevelOk = true; m_book.Vah = vah; m_book.Val = val;
		}

		/// <summary>Section 4 steps 2-5 on a completed 5-minute bar: RTH session count, window expiry, episodes, re-break, HL and arm.</summary>
		private void fiveMinuteBar(DateTime day, TimeSpan closeEt)
		{
			if (!m_rthFive) return;
			bool newSession = m_book.NewRthSession(m_bDay);
			if (newSession) sessionStart();
			bool prevOk = m_book.HasPrevRth; double prevLow = m_book.PrevLow, prevHigh = m_book.PrevHigh;
			if (m_book.LevelOk)
			{
				sideBar(m_book.Up, day, closeEt, prevOk, prevLow, prevHigh);
				sideBar(m_book.Down, day, closeEt, prevOk, prevLow, prevHigh);
			}
			else
			{
				expireWindows();
			}
			rememberRth();
		}

		/// <summary>Section 4 step 4: a new RTH session. An accepted re-break (and its HL) stays inside its own session; a failure older than the window expires.</summary>
		private void sessionStart()
		{
			foreach (_Sp07Side s in new[] { m_book.Up, m_book.Down })
			{
				s.Episode.Reset();
				if (s.HasFailure && s.Accepted && s.AcceptDay != m_book.RthDay)
				{
					s.ClearFailure();
					logSkip(ETraceLevel.Verbose, "window-expired", "side(" + s.Side + ") accepted re-break of " + s.AcceptDay.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " ended with its session: HL search not carried overnight");
				}
			}
			expireWindows();
		}

		private void expireWindows()
		{
			int extra = _Sp07Rules.WindowExtra(RebreakWindow == ERebreakWindow.TwoSessions);
			foreach (_Sp07Side s in new[] { m_book.Up, m_book.Down })
			{
				if (!s.HasFailure || s.Accepted) continue;
				if (m_book.Session - s.FailSession > extra)
				{
					logSkip(ETraceLevel.Verbose, "window-expired", "side(" + s.Side + ") failure of " + s.FailDay.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " edge(" + _Sp07Rules.Num(s.Edge)
						+ ") without an accepted re-break inside RebreakWindow(" + RebreakWindow + ")");
					s.ClearFailure();
				}
			}
		}

		private void sideBar(_Sp07Side s, DateTime day, TimeSpan closeEt, bool prevOk, double prevLow, double prevHigh)
		{
			int side = s.Side;
			double tick = orderTick();
			// Steps 3-5 on a stored failure first: the re-break and HL use later bars only.
			if (s.HasFailure && !(s.FailTime == m_bEnd && s.FailDay == m_bDay))
			{
				if (!s.Accepted)
				{
					double d = _Sp07Rules.Delta(side > 0 ? DeltaMinTicksLong : DeltaMinTicksShort, tick, side > 0 ? DeltaAtrLong : DeltaAtrShort, m_atr5);
					if (_Sp07Rules.RebreakClose(side, m_bC, s.Edge, d)) s.RebreakCount++; else s.RebreakCount = 0;
					if (s.RebreakCount >= _Sp07Rules.RebreakCloses)
					{
						s.Accepted = true; s.AcceptDay = m_bDay; s.AcceptTime = m_bEnd; s.ClearHl();
						if (journalOn())
							trace(ETraceLevel.Journal, ID + " REBREAK side(" + side + ") time(" + _Sp07Rules.Clock(m_bEnd.TimeOfDay) + ") edge(" + _Sp07Rules.Num(s.Edge) + ") close(" + _Sp07Rules.Num(m_bC)
								+ ") delta(" + _Sp07Rules.Num(d) + ") failureDay(" + s.FailDay.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ")");
					}
				}
				else if (s.AcceptTime != m_bEnd && s.AcceptDay == m_bDay)
				{
					hlBar(s, day, closeEt, prevOk, prevLow, prevHigh);
				}
			}
			// Step 2: the failure episode against this session's own prior value area.
			double delta = double.NaN;
			if (!s.Episode.Active)
				delta = _Sp07Rules.Delta(side > 0 ? DeltaMinTicksLong : DeltaMinTicksShort, tick, side > 0 ? DeltaAtrLong : DeltaAtrShort, m_atr5);
			ESp07Ev ev = s.Episode.Bar(m_bH, m_bL, m_bC, m_book.Vah, m_book.Val, delta);
			if ((ev & ESp07Ev.Warmup) != 0 && _Sp07Rules.PokeHit(side, m_bH, m_bL, m_book.Vah, m_book.Val, (side > 0 ? DeltaMinTicksLong : DeltaMinTicksShort) * tick))
				logSkip("warmup", "side(" + side + ") 5-minute bar " + _Sp07Rules.Clock(m_bEnd.TimeOfDay) + " ET reached the edge but ATR5 is not warm: no poke");
			if ((ev & ESp07Ev.Failed) != 0)
			{
				double edge = side > 0 ? m_book.Vah : m_book.Val, other = side > 0 ? m_book.Val : m_book.Vah;
				bool replaced = s.HasFailure;
				s.SetFailure(edge, other, s.Episode.Extreme, m_bDay, m_bEnd, m_book.Session);
				s.Beyond = s.Episode.Beyond;
				if (journalOn())
					trace(ETraceLevel.Journal, ID + " FAIL side(" + side + ") time(" + _Sp07Rules.Clock(m_bEnd.TimeOfDay) + ") edge(" + _Sp07Rules.Num(edge) + ") failLow(" + _Sp07Rules.Num(s.FailExtreme)
						+ ") beyond(" + s.Beyond + ") w(" + _Sp07Rules.Num(s.W) + ")" + (replaced ? " replaced(true)" : ""));
			}
		}

		/// <summary>Section 4 step 5 / G4 (d): the HL search after the accepted re-break, in the same session; a blocked HL broken later is discarded.</summary>
		private void hlBar(_Sp07Side s, DateTime day, TimeSpan closeEt, bool prevOk, double prevLow, double prevHigh)
		{
			int side = s.Side;
			if (s.HlFound)
			{
				if (_Sp07Rules.HlBroken(side, m_bL, m_bH, s.HlLow, s.HlHigh))
				{
					logSkip("hl-broken", "side(" + side + ") 5-minute bar " + _Sp07Rules.Clock(m_bEnd.TimeOfDay) + " ET broke the unarmed HL: HL discarded, a new HL may form later this session");
					s.ClearHl();
					return;
				}
				if (s.HlBlocked) tryArm(s, day, closeEt);
				return;
			}
			if (!_Sp07Rules.HlBar(side, prevOk, m_bL, m_bH, prevLow, prevHigh, s.Edge)) return;
			s.HlFound = true; s.HlLow = m_bL; s.HlHigh = m_bH; s.HlBlocked = false;
			s.Trigger = roundPx(EPriceRole.StopEntry, side > 0, _Sp07Rules.Trigger(side, m_bH, m_bL, orderTick()));   // GX spec rev 1.4 §4.14.4 step 1: the stop entry the harder way
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " HL time(" + _Sp07Rules.Clock(m_bEnd.TimeOfDay) + ") side(" + side + ") low(" + _Sp07Rules.Num(m_bL) + ") high(" + _Sp07Rules.Num(m_bH) + ") trigger(" + _Sp07Rules.Num(s.Trigger) + ")");
			tryArm(s, day, closeEt);
		}

		/// <summary>Section 4 steps 5-7: gates, trigger-passed, stop, target, sizer; the arm sends the first stop in this CalcBar.</summary>
		private void tryArm(_Sp07Side s, DateTime day, TimeSpan closeEt)
		{
			int side = s.Side;
			double tick = orderTick(), trigger = s.Trigger;
			string what = "side(" + side + ") trigger(" + _Sp07Rules.Num(trigger) + ") at " + _Sp07Rules.Clock(closeEt) + " ET";
			if (m_armed) return;
			if (StrategyInfo.MarketPosition != 0) { logSkip("position-open", what + ": position open, not armed"); return; }
			if (m_book.AttemptUsed) { logSkip("attempt-used", what + ": the day's one attempt is used"); s.HlBlocked = true; return; }
			if (rollDay(day)) { logSkip("roll-window", what + ": roll-window day, not armed, attempt kept"); s.HlBlocked = true; return; }
			if (_Sp07Rules.OpeningBlock(closeEt)) { logSkip("before-0945", what + ": before 09:45 ET, not armed, attempt kept"); s.HlBlocked = true; return; }
			if (EventBlackout) { logSkip("event-blackout", what + ": tier-1 blackout, not armed, attempt kept"); s.HlBlocked = true; return; }
			if (newsWindow()) { logSkip("news", what + ": NewsExitMinutes window, not armed, attempt kept"); s.HlBlocked = true; return; }
			if (!entryOpen()) { logSkip("entry-cutoff", what + ": entry cut-off passed, not armed, attempt kept"); s.HlBlocked = true; return; }
			if (_Sp07Rules.SideOff(side, Side != ESide.ShortOnly, Side != ESide.LongOnly)) { spend(s); logSkip("side-off", what + " blocked by Side(" + Side + "): attempt and failure used"); return; }
			if (_Sp07Rules.TriggerPassed(side, Bars.Close[0], trigger)) { spend(s); logSkip("trigger-passed", what + ": close(" + _Sp07Rules.Num(Bars.Close[0]) + ") already at or beyond the trigger: attempt and failure used"); return; }
			double structural = roundPx(EPriceRole.Stop, side > 0, _Sp07Rules.StructuralStop(side, s.FailExtreme, tick));   // GX spec rev 1.4 §4.14.4 step 2: the structural stop away from the entry
			if (!_Sp07Rules.StopOk(side, trigger, structural, tick)) { spend(s); logSkip("stop-beyond-entry", what + ": stop(" + _Sp07Rules.Num(structural) + ") not at least 1 tick beyond the trigger" + (double.IsNaN(structural) || double.IsInfinity(structural) ? " risk$/ct(n/a: no stop)" : !(side * (trigger - structural) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _Sp07Rules.Num(Math.Abs(trigger - structural) * bpv()) + ")") + ": attempt and failure used"); return; }
			double target = roundPx(EPriceRole.Target, side > 0, _Sp07Rules.Target(side, trigger, side > 0 ? TargetWidthLong : TargetWidthShort, s.W));   // GX spec rev 1.4 §4.14.4 step 5: the target away from the entry
			if (!_Sp07Rules.TargetOk(side, trigger, target, tick)) { spend(s); logSkip("no-target", what + ": target(" + _Sp07Rules.Num(target) + ") not at least 1 tick beyond the trigger: attempt and failure used"); return; }
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, side > 0, _Sp07Rules.Widen(side, trigger, structural, m_floorTicks * tick));   // GX spec rev 1.4 §4.14.4 step 3: the widened stop re-rounded
			if (!_Sp07Rules.StopOk(side, trigger, widened, tick)) { spend(s); logSkip("stop-beyond-entry", what + ": widened stop(" + _Sp07Rules.Num(widened) + ") not at least 1 tick beyond the trigger" + (double.IsNaN(widened) || double.IsInfinity(widened) ? " risk$/ct(n/a: no stop)" : !(side * (trigger - widened) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _Sp07Rules.Num(Math.Abs(trigger - widened) * bpv()) + ")") + ": attempt and failure used"); return; }   // GX spec rev 1.4 §4.14.4 step 4: StopOk on the rounded structural and the rounded widened stop before proposeSize (the structural check is above)
			int q = proposeSize(side, trigger, structural, widened);
			m_book.AttemptUsed = true;                                  // the attempt is used when the stop is first armed
			if (q < 1)
			{
				s.ClearFailure();
				logSkip("size-0", what + " widenedStop(" + _Sp07Rules.Num(widened) + ") risk$/ct(" + _Sp07Rules.Num(Math.Abs(trigger - widened) * bpv()) + ") sizer q 0 (see the SIZE line for the binding cap): attempt and failure used");
				return;
			}
			m_pSide = side; m_trigger = trigger; m_structural = structural; m_widened = widened; m_target = target;
			m_hlLow = s.HlLow; m_hlHigh = s.HlHigh; m_edge = s.Edge; m_sigLow = s.HlLow; m_sigHigh = s.HlHigh;
			m_restQty = 0; m_paused = false;
			s.ClearFailure();                                           // after an entry (filled or not) the failure is consumed
			if (!sendStop(q)) return;
			m_armed = true;
			var ctx = new Dictionary<string, string> { { "edge", _Sp07Rules.Num(m_edge) }, { "trigger", _Sp07Rules.Num(trigger) }, { "target", _Sp07Rules.Num(target) }, { "window", RebreakWindow.ToString() } };
			logSignal(ID, side, trigger, widened, ctx, true);
			if (journalOn())
			{
				string name = side > 0 ? "SP07LE" : "SP07SE";
				journalArm(name, trigger, widened, target, ctx);
				trace(ETraceLevel.Journal, ID + " ARM " + name + " side(" + side + ") entry(" + _Sp07Rules.Num(trigger) + ") stop(" + _Sp07Rules.Num(structural) + ") widenedStop(" + _Sp07Rules.Num(widened)
					+ ") target(" + _Sp07Rules.Num(target) + ") qty(" + q + ") floorTicks(" + m_floorTicks + ")");
			}
		}

		/// <summary>G4 (d): an HL found but not armed (blocked by a gate that keeps the attempt) is offered again on later closed Data1 bars.</summary>
		private void retryBlockedHl(DateTime day, TimeSpan closeEt)
		{
			if (m_armed || !m_book.LevelOk) return;
			foreach (_Sp07Side s in new[] { m_book.Up, m_book.Down })
				if (s.HasFailure && s.Accepted && s.HlFound && s.HlBlocked && s.AcceptDay == day && !m_armed) tryArm(s, day, closeEt);
		}

		private void spend(_Sp07Side s) { m_book.AttemptUsed = true; s.ClearFailure(); }

		/// <summary>Section 5 pending-stop lifecycle on each closed Data1 bar while armed. five = a 5-minute bar completed on this Data1 bar.</summary>
		private void pendingLifecycle(DateTime day, TimeSpan closeEt, bool five)
		{
			if (!m_armed) return;
			if (_Sp07Rules.SameBarFillExit(m_armed, GxArmed, StrategyInfo.MarketPosition))
			{
				// B2: the resting stop filled and was closed on the same bar; the attempt and the failure stay used, never resent.
				clearPending();
				logSkip("same-bar-exit", "side(" + m_pSide + ") resting stop filled and closed on the same bar: attempt stays used, no resend");
				return;
			}
			int side = m_pSide;
			if (five && m_rthFive)
			{
				if (_Sp07Rules.HlBroken(side, m_bL, m_bH, m_hlLow, m_hlHigh)) { cancelPending("hl-broken", "side(" + side + ") 5-minute bar " + _Sp07Rules.Clock(m_bEnd.TimeOfDay) + " ET broke the HL: pending stop cancelled, attempt stays used"); return; }
				if (_Sp07Rules.BackInside(side, m_bC, m_edge)) { cancelPending("back-inside", "side(" + side + ") 5-minute close(" + _Sp07Rules.Num(m_bC) + ") at " + _Sp07Rules.Clock(m_bEnd.TimeOfDay) + " ET back inside the edge(" + _Sp07Rules.Num(m_edge) + "): pending stop cancelled"); return; }
			}
			if (rollDay(day)) { cancelPending("roll-window", "side(" + side + ") roll-window day: pending stop cancelled"); return; }
			if (!entryOpen()) { cancelPending("entry-expired", "side(" + side + ") entry cut-off at " + _Sp07Rules.Clock(closeEt) + " ET: pending stop cancelled"); return; }
			if (!m_rthNow(closeEt)) { cancelPending("entry-expired", "side(" + side + ") bar " + _Sp07Rules.Clock(closeEt) + " ET outside RTH: pending stop cancelled, never carried overnight"); return; }
			if (EventBlackout || newsWindow()) { m_paused = true; return; }   // paused: not resent
			if (m_paused)
			{
				m_paused = false;
				if (_Sp07Rules.TriggerPassed(side, Bars.Close[0], m_trigger)) { cancelPending("trigger-passed", "side(" + side + ") close(" + _Sp07Rules.Num(Bars.Close[0]) + ") at or beyond the trigger(" + _Sp07Rules.Num(m_trigger) + ") on the first resend after a pause: pending stop cancelled"); return; }
			}
			int q = proposeSize(side, m_trigger, m_structural, m_widened);
			if (q < 1) { cancelPending("size-0", "side(" + side + ") pending stop sizer q 0: stop cancelled, attempt stays used"); return; }
			sendStop(q);
		}

		private bool m_rthNow(TimeSpan closeEt)
		{
			DateTime gx = GlobexDate(Bars.Time[0]);
			return !IsNoRthDay(gx) && closeEt > _Sp07Rules.RthOpenEt && closeEt <= RthValueEndEt(gx);
		}

		/// <summary>exitPlan only when q changed (B2: never because GX is not armed), then the stop Send through the entry cut-off.</summary>
		private bool sendStop(int q)
		{
			int side = m_pSide;
			string name = side > 0 ? "SP07LE" : "SP07SE";
			if (q != m_restQty)
			{
				configureGx();
				double gxStop = exitPlan(side > 0, m_trigger, m_structural, q, market(), name);
				if (double.IsNaN(gxStop)) { cancelPending("plan-rejected", "side(" + side + ") GX exitPlan rejected the plan"); return false; }
				m_widened = gxStop; m_restQty = q;
			}
			if (side > 0) (entryOpen() ? m_le : null)?.Send(m_trigger, q);
			else (entryOpen() ? m_se : null)?.Send(m_trigger, q);
			return true;
		}

		/// <summary>Section 5 (G1): every cancel clears the pending stop, m_armed and m_restQty, and disarms GX when GxArmed while flat.</summary>
		private void cancelPending(string key, string detail)
		{
			clearPending();
			if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
			logSkip(key, detail);
		}

		private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }

		private void configureGx()
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = ETargetMode.SingleTarget;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			GxConfig.FinalTargetValue = Math.Abs(m_target - m_trigger);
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
			mkt.EntryStop = m_structural; mkt.SignalLow = m_sigLow; mkt.SignalHigh = m_sigHigh;
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);
			return mkt;
		}

		private void onFill(int pos)
		{
			m_inTrade = true;
			m_side = pos > 0 ? +1 : -1;
			clearPending();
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
				trace(ETraceLevel.Journal, ID + " EXIT reason(" + r + ") px(" + _Sp07Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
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
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") RebreakWindow(" + RebreakWindow + ") delta(max(" + DeltaMinTicksLong + "/" + DeltaMinTicksShort + " ticks, "
				+ _Sp07Rules.Num(DeltaAtrLong) + "/" + _Sp07Rules.Num(DeltaAtrShort) + " x ATR5)) targetWidth(" + _Sp07Rules.Num(TargetWidthLong) + "/" + _Sp07Rules.Num(TargetWidthShort) + " x W) floorTicks(" + m_floorTicks
				+ ") roll(" + RollDetection + ") session(flat-by 15:55 ET, cut-off " + NoEntryMinutesBeforeFlat + " min) newsExitMin(" + (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off")
				+ ") sizing(" + SizingMode + " risk " + _Sp07Rules.Num(RiskPct) + ") family(" + PortfolioFamily + ")");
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
