// ## 1. Identity
// Catalogue ID: PS-11
// ID mapping: PS-11 -> _PS_11_UnratifiedNewExtreme.Strategy.CS (class _PS_11_UnratifiedNewExtreme).
// Name: PS-11 unratified new extreme (POC refuses to follow), confirmed fade
// Header version: 2
// Rules version: specs/strategies/43-ps-11-unratified-new-extreme-fade.md Rev 1.2 (locked 2026-12-28). Full-spec rebuild in place of the 2026-11-15 sandbox port.
// Study class: _PS_11_UnratifiedNewExtreme
// File: sandbox/_PS_11_UnratifiedNewExtreme.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/43-ps-11-unratified-new-extreme-fade.md Rev 1.2 (catalogue PS-11; PS / Keller B1, POC refusal = unratified move; programme overview sections 3-8, 7.6a, 7.9).
// Taken from the source: a new RTH session high on a complete 5-minute bar closing strictly after 11:00 ET, at least ExtensionAtrShort x ATR5 above the developing Own RTH POC, with the
// developing POC not higher at any 5-minute sample of the last StallWindow minutes than it was at the window start; the first later complete RTH 5-minute lower high (high strictly below the
// previous 5-minute high) that closes strictly below the developing VAH; a sell-stop 1 tick below the LH bar low; the stop at hiRef + 1 tick widened to the cost floor; the target at the
// developing POC read on the LH bar; flat by 15:55 ET. The long side is the mirror at an unratified new session low.
// Research assumption: none beyond the locked spec 43 section 14 decisions (all eleven locked by Ettienne 2026-12-28).
// The port (Gate, ExitMode, honorExit, hostGate / entryCutoff, sandboxBook / RestingEntry, the Data1 ring lbBar / requireRing, the unused Data2 guard, a 1-minute ATR-5, the HH:00 POC snapshot,
// RangeProfileAfter from the first IsRth() bar, short only) is replaced by this rebuild; the file and class name are kept (spec 43 section 14 item 11).
//
// ## 3. Hypothesis
// Mechanism: a new session high without the developing POC following is a probe that has not attracted business. Late breakout buyers are long at prices nobody else values (catalogue PS-11
// "Why it might work"; Keller B1, POC refusal = unratified move). A hypothesis; evidence D, untested; the fade family is (-) by default.
// Link: specs/strategies/43-ps-11-unratified-new-extreme-fade.md section 1. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: each completed 24-hour 5-minute bar built from closed Data1 bars updates ATR5 (14 true ranges, I14 gap rule). Each complete RTH 5-minute bar built from closed Data1 bars stores the
// developing POC sample and is tested as a new session extreme; a qualifying unratified new high (low) starts or replaces the short (long) setup. The first later complete RTH 5-minute LH
// (HL) arms the sell-stop PS11SE 1 tick below its low (buy-stop PS11LE 1 tick above its high), re-sent on every closed Data1 bar while pending.
// Management: none from the host; no break-even, no trail, no adds, no time stop.
// Exit: GX stop PS11SS / PS11LS, target PS11ST / PS11LT, market exits PS11SX / PS11LX, protective PS11SF / PS11LF; flat by 15:55 ET, news exit when NewsExitMinutes > 0. The host sends no exit
// order of its own; exitPlan is called in the same CalcBar as the first stop Send.
//
// ## 5. Timing
// Signal evaluated: closed Data1 bars only. CalcBar returns unless Bars.Status is EBarState.Close. Intra-bar order (spec 43 section 4): (00) rollResetOn(1) on every closed Data1 bar before any
// early return; (0) the day reset, before exitBar(); (1) position tracking, GxMinutesToNews = minutesToNews(), exitBar; (2) the pending-stop lifecycle including the same-bar fill-and-exit
// check (while flat, m_armed && !GxArmed), which GX only makes visible inside exitBar; (3) the new completed 5-minute bars built from Data1 and the POC sample; (4) new extreme, LH / HL and arm.
// Order sent: stop PS11SE / PS11LE on the arming bar, re-sent on every closed RTH Data1 bar at or after 09:45 ET while pending.
// Can fill: a later Data1 bar for the resting stop. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: one attempt per trading day, both sides together. The attempt is used when the stop entry is first armed, or by a side-off, trigger-passed, stop-beyond-entry, no-target or size-0
// skip at the arm. An event-blackout, news, entry-cutoff, roll-window or position-open block at the arm keeps the attempt; the LH / HL stays found and the arm is retried on later closed Data1 bars.
// Same session after a stop: no. A cancelled or expired stop does not give the attempt back. A stop that fills and is closed on the same bar also uses the attempt.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: ES first; NQ as replication (catalogue PS-11). Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, AdvDataStream).
// Data1: @ES 1-minute, 24h Globex template, dxFeed continuous unadjusted. The RTH 5-minute bars and the 24-hour 5-minute bars for ATR5 are built from closed Data1 bars by ET clock buckets.
// Tests use data through 2024-12-31 only.
// Data2: a separate 1-day series of the same instrument for ThreeCap (ADV20) only; the research chart sets AdvDataStream = 2 (the input default stays 0 = not set). Nothing reads DailyContext.
// Further series: Not applicable
// Warmup: 15 closed 24-hour 5-minute bars for ATR5; POC samples reaching back StallWindow minutes; a usable developing Own RTH profile.
//
// ## 9. Entry and filters
// All of these must be true: a live setup (new session extreme after 11:00 ET, extended from the developing POC, POC not following; ControlArm = PlainLh drops the last two), the first LH / HL
// after it with the developing VAH / VAL close, the Side input allows the side, not a roll-window day (IsRollWindow(day) || rollOn(1)), no EventBlackout, not inside the NewsExitMinutes window,
// the entry cut-off open, the day's attempt unused, no open position, the Data1 close not already at or beyond the trigger, the stop at least 1 tick beyond the trigger, the target at least
// 1 tick beyond the trigger and a sizer q of at least 1.
// Skip when: warmup, no-profile, not-extended, poc-following, setup-cleared, new-extreme, lh-broken, hl-broken, ambiguous-signal, trigger-passed, stop-beyond-entry, no-target, roll-window, news,
// event-blackout, side-off, size-0, attempt-used, position-open, entry-cutoff, entry-expired, plan-rejected, same-bar-exit (rate-limited lines through logSkip, each naming the condition;
// not-extended, poc-following and setup-cleared at Verbose).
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
// Entry order: PS11SE (sell-stop) / PS11LE (buy-stop), Contracts.UserSpecified with q in Send.
// Exit orders: GX only (prefix PS11): PS11SS / PS11LS stop, PS11ST / PS11LT target, PS11SX / PS11LX market exits, PS11SF / PS11LF protective stops. The host creates no exit orders.
// Fill assumption: a stop rests until filled, cancelled or expired. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: GxMinutesToNews = minutesToNews() and exitBar on every closed Data1 bar. GxInvalidate stays false and is cleared whenever flat. No break-even, no trail, no adds.
//
// ## 13. Exits
// Hard stop: hiRef + 1 tick (long: loRef - 1 tick), widened to optionalCostFloor(1) ticks from the trigger when shorter; GX EntryProvided. Any R in the logs uses the widened stop.
// Target: the developing POC read on the LH / HL bar, frozen at the arm; GX SingleTarget, FinalTargetUnit Points. No minimum R.
// Time exit: flat by 15:55 ET (GxConfig.SessionExit = FlatBy, FlatByHHMM = -1, early-close aware); TimeStopBars / TimeStopMinutes / MaxHoldDays 0. No overnight hold.
// Invalidation: before the fill, a completed RTH 5-minute bar with a high strictly above the LH bar high (lh-broken; long: low strictly below the HL bar low, hl-broken), a Data1 trade strictly
// above hiRef (new-extreme; long: below loRef), a roll-window day or rollResetOn(1) (roll-window), the entry cut-off (entry-expired), trigger-passed on the first resend after a blackout / news
// pause, size-0 while pending, and the day reset cancel the pending stop (exitDisarm when GxArmed while flat, logged). No post-fill invalidation exit.
//
// ## 14. Regimes
// Suitable: days with a late unratified probe beyond the session extreme that rotates back toward the developing POC.
// Unsuitable: trend days where the POC catches up later, roll-window days, tier-1 news windows.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "PS").
// Engines enabled: F-DEV (RthProfile, DevelopingSource Own, OwnProfileWindow Rth), F-SESS (tradingDayKey, sessionClock, RthValueEndEt, IsNoRthDay, IsRollWindow, rollResetOn), M-EVENT
// (T1 -2/+10), M-INSTR (cost floor), embedded GX. PRICEACTION, RangeProfiles, composites and M-DAILY are not used.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10 (no flatten). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; 5-minute bars are built only from closed Data1 bars and complete when the Data1 bar that ends the bucket closes.
// Repaint: Not applicable (closed bars only).
// Survivorship: Not applicable
// Rolls: no entry on a roll-window day (IsRollWindow(day) || rollOn(1)); rollResetOn(1) clears the day's setup and a pending stop on every closed Data1 bar; continuous unadjusted data.
// Data quality: the setups, LH / HL, built bars, POC samples and frozen prices live in member variables, never deep Bars[k] reads. ATR5 uses high - low for a 5-minute bar whose predecessor is not
// exactly 5 minutes earlier (the daily halt, a missing bar). A 5-minute bucket whose ending Data1 bar is missing, or that an early close cuts short, is not complete and is not counted. RTH
// 5-minute bars are tested by ET close time, never IsRth().
// Other: the pending stop and the setups stay inside the session and are never carried overnight.
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core is fixed; the registered sweep is StallWindow {Thirty, Sixty} (2 cells). The sweep stays in the catalogue.
//
// Input: Side
// Purpose: direction filter (spec 43 section 4 step 8).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly blocks a short arm and ShortOnly a long arm, each with a rate-limited side-off Info line that uses the shared daily attempt.
// Interactions: one attempt per trading day is shared by both sides; both sides' setups are still tracked.
// Fixed or research-tuned: fixed
//
// Input: StallWindow
// Purpose: the window over which the developing POC must not follow the new extreme (spec 43 section 4 step 3; catalogue PS-11 sweep axis).
// Default: Sixty
// Units: enum EStallWindow { Thirty, Sixty } (minutes)
// Range: Thirty, Sixty
// Effect: Sixty needs every 5-minute POC sample in the last 60 minutes at or below (long: at or above) the sample 60 minutes earlier; Thirty uses 30 minutes.
// Interactions: the POC samples stored on complete RTH 5-minute bars; skipped by ControlArm = PlainLh.
// Fixed or research-tuned: research-tuned (sweep axis Thirty / Sixty)
//
// Input: ControlArm
// Purpose: the catalogue kill control, the plain LH-after-new-high entry (spec 43 section 10; section 14 item 10).
// Default: Off
// Units: enum EControlArm { Off, PlainLh }
// Range: Off, PlainLh
// Effect: PlainLh drops the extension and POC stall filters, so any new session extreme after 11:00 ET starts a setup; Off applies both filters.
// Interactions: ExtensionAtrLong / ExtensionAtrShort and StallWindow have no effect under PlainLh.
// Fixed or research-tuned: research control
//
// Input: ExtensionAtrLong / ExtensionAtrShort
// Purpose: the minimum distance of the new extreme from the developing POC (catalogue PS-11 "1.5 x ATR5").
// Default: 1.5
// Units: x ATR5 (a multiple, not a percentage)
// Range: above 0. A value of 0 or less, or non-finite, logs an Error and throws an ArgumentException at StartCalc.
// Effect: a new high needs h - dev.poc >= ExtensionAtrShort x ATR5 (long: dev.poc - l >= ExtensionAtrLong x ATR5); equality passes.
// Interactions: ATR5 (14 closed 24-hour 5-minute bars, simple mean); ControlArm = PlainLh skips the test.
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
// catalogue-default: judge this file by the catalogue section 2.3 controls; K-RT on days with new highs / lows; kill at <= 0 R or the same as the plain LH-after-new-high entry (ControlArm = PlainLh).
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/Ps11Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified.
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
// journalArm name: PS11SE / PS11LE.
// logSignal tag: PS-11
// Skip / flatten lines: PS-11 CFG / EXTREME / LH / HL / ARM / EXIT, and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the CFG / EXTREME and skip lines, Verbose for not-extended / poc-following). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together,
// also rename the internal _Ps11Rules, _Ps11Buckets, _Ps11Side, _Ps11Book and _Ps11Bar.
// The pure rules (_Ps11Rules, _Ps11Buckets, _Ps11Side, _Ps11Book, _Ps11Bar) compile off-MC under PS11_OFFMC for tests/Ps11Tests; the strategy class is behind #if !PS11_OFFMC.
// No sandbox file derives from this class.
// IOG is disabled.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>PS-11 rules that do not touch MultiCharts (spec 43 sections 3, 4, 5, 5a, 8). tests/Ps11Tests compiles this file with PS11_OFFMC.
	/// Side convention: -1 = short (an unratified new session high, then an LH), +1 = long (an unratified new session low, then an HL).</summary>
	internal static class _Ps11Rules
	{
		public static readonly TimeSpan FiveMinutes = TimeSpan.FromMinutes(5);
		public static readonly TimeSpan RthOpenEt = new TimeSpan(9, 30, 0);
		public static readonly TimeSpan BlockEndEt = new TimeSpan(9, 45, 0);
		public static readonly TimeSpan ExtremeStartEt = new TimeSpan(11, 0, 0);   // ExtremeStartHHMM 1100, a constant (Cat. PS-11 "after 11:00")
		public const int AtrLength = 14;

		public const int StallWarmup = 0, StallPass = 1, StallFail = 2;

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

		/// <summary>Section 4 step 2: the new-extreme bar closes strictly after 11:00 ET (the 11:00 bar is excluded, the 11:05 bar included).</summary>
		public static bool AfterExtremeStart(TimeSpan closeEt) { return closeEt > ExtremeStartEt; }

		/// <summary>Section 4 step 2: a new session extreme, strictly beyond every earlier complete RTH 5-minute extreme of the session (h == m_hi5 is not new).</summary>
		public static bool NewExtreme(int side, bool hasSession, double high, double low, double hi5, double lo5)
		{
			if (!hasSession) return false;
			return side < 0 ? high > hi5 : low < lo5;
		}

		/// <summary>Section 3: a usable developing profile has poc > 0 and vah > val.</summary>
		public static bool ProfileUsable(bool has, double poc, double vah, double val)
		{
			return has && poc > 0 && vah > val && !double.IsInfinity(poc);
		}

		/// <summary>Section 4 step 2: extension of the new extreme from the developing POC (short: h - poc; long: poc - l).</summary>
		public static double Extension(int side, double extreme, double poc) { return side < 0 ? extreme - poc : poc - extreme; }

		/// <summary>Section 4 step 2: extension >= ExtensionAtr x ATR5; equality passes; NaN ATR5 fails.</summary>
		public static bool Extended(double ext, double mult, double atr5)
		{
			if (double.IsNaN(atr5) || double.IsNaN(ext)) return false;
			return ext >= mult * atr5 - 1e-9;
		}

		/// <summary>Section 4 step 3: the POC stall. p0 = the sample at exactly t - W, else the latest sample at or before t - W (none: StallWarmup).
		/// Short: every sample in (t - W, t] is &lt;= p0 (the POC has not moved up); long: every sample is &gt;= p0 (the POC has not moved down).</summary>
		public static int Stall(int side, IList<TimeSpan> times, IList<double> pocs, TimeSpan t, int windowMinutes, out double p0, out double worst)
		{
			p0 = double.NaN; worst = double.NaN;
			TimeSpan t0 = t - TimeSpan.FromMinutes(windowMinutes);
			int i0 = -1;
			for (int i = 0; i < times.Count; i++)
				if (times[i] <= t0 && (i0 < 0 || times[i] >= times[i0])) i0 = i;
			if (i0 < 0 || double.IsNaN(pocs[i0])) return StallWarmup;
			p0 = pocs[i0];
			bool ok = true;
			for (int i = 0; i < times.Count; i++)
			{
				if (!(times[i] > t0 && times[i] <= t)) continue;
				double p = pocs[i];
				if (double.IsNaN(p)) { ok = false; continue; }
				if (side < 0) { if (double.IsNaN(worst) || p > worst) worst = p; if (p > p0 + 1e-9) ok = false; }
				else { if (double.IsNaN(worst) || p < worst) worst = p; if (p < p0 - 1e-9) ok = false; }
			}
			return ok ? StallPass : StallFail;
		}

		/// <summary>Section 4 step 4 / 5a: the LH bar (short): high strictly below the previous complete RTH 5-minute high and close strictly below the developing VAH.
		/// The HL bar (long): low strictly above the previous low and close strictly above the developing VAL.</summary>
		public static bool LhBar(int side, bool hasPrev, double high, double low, double close, double prevHigh, double prevLow, double vah, double val)
		{
			if (!hasPrev) return false;
			return side < 0 ? (high < prevHigh && close < vah) : (low > prevLow && close > val);
		}

		/// <summary>Section 4 step 4 / section 5: a later complete RTH 5-minute bar breaks the LH (high strictly above the LH bar high; long: low strictly below the HL bar low).</summary>
		public static bool LhBroken(int side, double fiveHigh, double fiveLow, double lhHigh, double lhLow) { return side < 0 ? fiveHigh > lhHigh : fiveLow < lhLow; }

		/// <summary>Section 4 step 2 / section 5: a Data1 trade strictly beyond the setup extreme (short: high above hiRef; long: low below loRef).</summary>
		public static bool BeyondRef(int side, double barHigh, double barLow, double refPx) { return side < 0 ? barHigh > refPx : barLow < refPx; }

		/// <summary>Section 4 step 5: trigger = LH bar low - 1 tick (long: HL bar high + 1 tick).</summary>
		public static double Trigger(int side, double lhHigh, double lhLow, double tick) { return side < 0 ? lhLow - tick : lhHigh + tick; }

		/// <summary>Section 4 step 5: the Data1 close is already at or beyond the trigger.</summary>
		public static bool TriggerPassed(int side, double close, double trigger) { return side < 0 ? close <= trigger : close >= trigger; }

		/// <summary>Section 5: structural stop = hiRef + 1 tick (long: loRef - 1 tick).</summary>
		public static double StructuralStop(int side, double refPx, double tick) { return side < 0 ? refPx + tick : refPx - tick; }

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

		/// <summary>Section 5: the target (developing POC) is at least 1 tick beyond the trigger.</summary>
		public static bool TargetOk(int side, double trigger, double target, double tick)
		{
			if (double.IsNaN(target)) return false;
			return side > 0 ? target >= trigger + tick - 1e-9 : target <= trigger - tick + 1e-9;
		}

		/// <summary>Section 5 (a): while flat, armed and GX no longer armed = the resting stop filled and was closed on the same bar.</summary>
		public static bool SameBarFillExit(bool armed, bool gxArmed, int position) { return position == 0 && armed && !gxArmed; }

		/// <summary>Section 5 (d): a pending stop is resent only on an RTH Data1 bar at or after 09:45 ET.</summary>
		public static bool ResendWindow(bool rthValueBar, TimeSpan closeEt) { return rthValueBar && closeEt >= BlockEndEt; }

		/// <summary>Section 4 step 8: Side blocks the side.</summary>
		public static bool SideOff(int side, bool allowLong, bool allowShort) { return side > 0 ? !allowLong : !allowShort; }

		public static int StallMinutes(bool thirty) { return thirty ? 30 : 60; }

		/// <summary>Section 8: invalid inputs, each named; empty when all are valid.</summary>
		public static List<string> InputProblems(double extLong, double extShort, int newsExitMinutes, int noEntryMinutes)
		{
			var bad = new List<string>();
			if (!(extLong > 0) || double.IsInfinity(extLong)) bad.Add("ExtensionAtrLong(" + Num(extLong) + ") must be > 0");
			if (!(extShort > 0) || double.IsInfinity(extShort)) bad.Add("ExtensionAtrShort(" + Num(extShort) + ") must be > 0");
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

	/// <summary>Builds 5-minute bars from closed Data1 bars by ET clock buckets (spec 43 sections 2, 3). A bucket completes when the Data1 bar that ends it
	/// closes; a bucket whose ending bar is missing is dropped when a later bucket starts.</summary>
	internal sealed class _Ps11Buckets
	{
		private bool m_open;
		private DateTime m_end;
		private double m_h, m_l, m_c;

		public void Reset() { m_open = false; m_end = DateTime.MinValue; m_h = m_l = m_c = double.NaN; }

		/// <summary>One closed Data1 bar (ET stamp). True when a 5-minute bar completed on this bar.</summary>
		public bool Add(DateTime et, double high, double low, double close, out DateTime end, out double h, out double l, out double c)
		{
			end = DateTime.MinValue; h = l = c = double.NaN;
			DateTime be = _Ps11Rules.BucketEnd(et);
			if (!m_open || be != m_end || et < m_end - _Ps11Rules.FiveMinutes)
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

	/// <summary>One closed Data1 bar as the host reads it for the PS-11 state machine.</summary>
	internal sealed class _Ps11Bar
	{
		public DateTime Day;
		public TimeSpan CloseEt;
		public double High, Low, Close;          // Data1
		public bool FiveDone;                    // a 5-minute bucket completed on this Data1 bar
		public bool RthFive;                     // that bucket is a complete RTH 5-minute bar
		public TimeSpan FiveCloseEt;
		public double FiveHigh, FiveLow, FiveClose;
		public bool HasProfile;                  // developing Own RTH profile usable (poc > 0, vah > val)
		public double Poc = double.NaN, Vah = double.NaN, Val = double.NaN;
		public double Atr5 = double.NaN;
		public bool EntryOpen, Blackout, News, RollWindow;
		public bool RthValueBar;                 // Data1 RTH value bar by ET close time
		public int Position;
		public bool GxArmed;
		public bool AllowLong = true, AllowShort = true;
		public bool PlainLh;
		public int StallMinutes = 60;
		public double ExtLong = 1.5, ExtShort = 1.5;
		public double Tick = 0.25, Bpv = 0;   // Bpv: BigPointValue, for risk$/ct on the skip lines
		public int FloorTicks;
	}

	/// <summary>One side's setup: the unratified new extreme and the LH / HL found for it.</summary>
	internal sealed class _Ps11Side
	{
		public readonly int Side;
		public bool Setup;
		public double Ref = double.NaN;
		public TimeSpan SetupTime;
		public bool LhFound, LhBlocked;
		public double LhHigh = double.NaN, LhLow = double.NaN, Trigger = double.NaN, Target = double.NaN;

		public _Ps11Side(int side) { Side = side; Clear(); }

		public void ClearLh() { LhFound = false; LhBlocked = false; LhHigh = LhLow = Trigger = Target = double.NaN; }
		public void Clear() { Setup = false; Ref = double.NaN; SetupTime = TimeSpan.Zero; ClearLh(); }
	}

	[Flags]
	internal enum _Ps11Act { None = 0, Send = 1, Disarm = 2 }

	/// <summary>PS-11 day state machine (spec 43 sections 4, 5, 5a): setups of both sides, LH / HL search, arm gates and the pending-stop lifecycle.</summary>
	internal sealed class _Ps11Book
	{
		public readonly _Ps11Side Short = new _Ps11Side(-1);
		public readonly _Ps11Side Long = new _Ps11Side(+1);
		public DateTime Day = DateTime.MinValue;
		public bool AttemptUsed;
		public bool HasSession;
		public double Hi5 = double.NaN, Lo5 = double.NaN;
		public bool HasPrev;
		public double PrevHigh = double.NaN, PrevLow = double.NaN;
		public readonly List<TimeSpan> SampleT = new List<TimeSpan>();
		public readonly List<double> SamplePoc = new List<double>();

		public bool Armed, Paused;
		public int PSide, RestQty, SendQty;
		public double Trigger = double.NaN, Structural = double.NaN, Widened = double.NaN, Target = double.NaN;
		public double PLhHigh = double.NaN, PLhLow = double.NaN, PRef = double.NaN;
		public _Ps11Act Act;
		public readonly List<string> Events = new List<string>();   // "level|key|detail": level I (Info skip), V (Verbose skip), X (EXTREME info), J (LH / HL journal)

		public _Ps11Side SideOf(int side) { return side < 0 ? Short : Long; }
		private static string Brk(int side) { return side < 0 ? "lh-broken" : "hl-broken"; }
		private static string Nm(int side) { return side < 0 ? "LH" : "HL"; }

		private void ev(string level, string key, string detail) { Events.Add(level + "|" + key + "|" + detail); }

		public void ResetRun()
		{
			Day = DateTime.MinValue; ClearDay(); ClearPending();
		}

		private void ClearDay()
		{
			AttemptUsed = false; HasSession = false; Hi5 = Lo5 = double.NaN; HasPrev = false; PrevHigh = PrevLow = double.NaN;
			SampleT.Clear(); SamplePoc.Clear(); Short.Clear(); Long.Clear();
		}

		public void ClearPending()
		{
			Armed = false; Paused = false; PSide = 0; RestQty = 0; SendQty = 0;
			Trigger = Structural = Widened = Target = double.NaN;
			PLhHigh = PLhLow = PRef = double.NaN;
		}

		public void ClearSetups() { Short.Clear(); Long.Clear(); }

		/// <summary>Section 4 step 1: a new trading day. True when the day changed; a pending stop left from the previous day is cancelled (Disarm).</summary>
		public bool NewDay(DateTime day)
		{
			if (day == Day) return false;
			Day = day;
			if (Armed) { Act |= _Ps11Act.Disarm; ev("I", "entry-expired", "side(" + PSide + ") pending stop left from the previous trading day cancelled at the day reset"); ClearPending(); }
			ClearDay();
			return true;
		}

		/// <summary>Section 4 (00): rollResetOn(1) clears the day's setup and cancels a pending stop (roll-window).</summary>
		public void RollReset()
		{
			bool had = Armed || Short.Setup || Long.Setup;
			if (Armed) { Act |= _Ps11Act.Disarm; ClearPending(); }
			Short.Clear(); Long.Clear();
			HasSession = false; Hi5 = Lo5 = double.NaN; HasPrev = false; PrevHigh = PrevLow = double.NaN; SampleT.Clear(); SamplePoc.Clear();
			if (had) ev("I", "roll-window", "roll splice on this Data1 bar: pending stop cancelled and the day's setup cleared");
		}

		/// <summary>A fill while the position stays open: the pending stop is done; the attempt stays used.</summary>
		public void Filled() { AttemptUsed = true; ClearPending(); ClearSetups(); }

		private void cancel(string key, string detail)
		{
			Act |= _Ps11Act.Disarm;
			ev("I", key, detail);
			ClearPending();
		}

		/// <summary>Section 5 pending-stop lifecycle, after exitBar(). five = the completed 5-minute bar of this Data1 bar is cached by the host.</summary>
		public void Pending(_Ps11Bar b)
		{
			if (!Armed) return;
			int side = PSide;
			if (_Ps11Rules.SameBarFillExit(Armed, b.GxArmed, b.Position))
			{
				// The resting stop filled and GX closed the trade on the same bar: the attempt stays used, nothing is resent or re-armed.
				ev("I", "same-bar-exit", "side(" + side + ") resting stop filled and closed on the same bar: attempt stays used, setup cleared, no resend");
				AttemptUsed = true; ClearPending(); ClearSetups();
				return;
			}
			if (b.Position != 0) { Filled(); return; }
			if (b.FiveDone && b.RthFive && _Ps11Rules.LhBroken(side, b.FiveHigh, b.FiveLow, PLhHigh, PLhLow))
			{ cancel(Brk(side), "side(" + side + ") 5-minute bar " + _Ps11Rules.Clock(b.FiveCloseEt) + " ET broke the " + Nm(side) + ": pending stop cancelled, attempt stays used"); return; }
			if (_Ps11Rules.BeyondRef(side, b.High, b.Low, PRef))
			{ cancel("new-extreme", "side(" + side + ") Data1 trade beyond the setup extreme(" + _Ps11Rules.Num(PRef) + "): pending stop cancelled, attempt stays used"); return; }
			if (b.RollWindow) { cancel("roll-window", "side(" + side + ") roll-window day: pending stop cancelled"); return; }
			if (!b.EntryOpen) { cancel("entry-expired", "side(" + side + ") entry cut-off at " + _Ps11Rules.Clock(b.CloseEt) + " ET: pending stop cancelled"); return; }
			if (!b.RthValueBar) { cancel("entry-expired", "side(" + side + ") bar " + _Ps11Rules.Clock(b.CloseEt) + " ET outside RTH: pending stop cancelled, never carried overnight"); return; }
			if (b.Blackout || b.News) { Paused = true; return; }
			if (Paused)
			{
				Paused = false;
				if (_Ps11Rules.TriggerPassed(side, b.Close, Trigger)) { cancel("trigger-passed", "side(" + side + ") close(" + _Ps11Rules.Num(b.Close) + ") at or beyond the trigger(" + _Ps11Rules.Num(Trigger) + ") on the first resend after a pause: pending stop cancelled"); return; }
			}
			if (!_Ps11Rules.ResendWindow(b.RthValueBar, b.CloseEt)) return;
			Act |= _Ps11Act.Send;
		}

		/// <summary>The host's recomputed q while pending; q &lt; 1 cancels (size-0, attempt used).</summary>
		public bool PendingSize(int q)
		{
			if (q < 1) { cancel("size-0", "side(" + PSide + ") pending stop sizer q 0: stop cancelled, attempt stays used"); return false; }
			SendQty = q;
			return true;
		}

		public void PlanRejected() { cancel("plan-rejected", "side(" + PSide + ") GX exitPlan rejected the plan"); }

		/// <summary>Section 4 steps 2-4 and 5a on a flat bar with no pending stop: pre-arm new-extreme, the completed RTH 5-minute bar, LH / HL and arm.</summary>
		public void Setup(_Ps11Bar b, Func<int, double, double, double, int> size)
		{
			// Before the arm, a Data1 trade strictly beyond hiRef / loRef clears the setup and any LH / HL found for it (attempt kept).
			foreach (_Ps11Side s in new[] { Short, Long })
			{
				if (s.Setup && _Ps11Rules.BeyondRef(s.Side, b.High, b.Low, s.Ref))
				{
					ev("I", "new-extreme", "side(" + s.Side + ") Data1 trade beyond the setup extreme(" + _Ps11Rules.Num(s.Ref) + ") before the arm: setup cleared, attempt kept");
					s.Clear();
				}
			}
			bool five = b.FiveDone && b.RthFive;
			bool lhNew = false, hlNew = false;
			if (five)
			{
				SampleT.Add(b.FiveCloseEt); SamplePoc.Add(b.HasProfile ? b.Poc : double.NaN);
				extremeBar(Short, b);
				extremeBar(Long, b);
				lhNew = lhBar(Short, b);
				hlNew = lhBar(Long, b);
				HasPrev = true; PrevHigh = b.FiveHigh; PrevLow = b.FiveLow;
				if (!HasSession) { HasSession = true; Hi5 = b.FiveHigh; Lo5 = b.FiveLow; }
				else { Hi5 = Math.Max(Hi5, b.FiveHigh); Lo5 = Math.Min(Lo5, b.FiveLow); }
			}
			if (lhNew) Short.LhBlocked = true;
			if (hlNew) Long.LhBlocked = true;
			if (lhNew && hlNew)
			{
				ev("I", "ambiguous-signal", "an LH and an HL complete on the same 5-minute bar " + _Ps11Rules.Clock(b.FiveCloseEt) + " ET: both skipped, attempt kept");
				Short.ClearLh(); Long.ClearLh();
				return;
			}
			// The LH / HL found on this bar is armed here; a blocked LH / HL is retried on later closed Data1 bars.
			if (Short.LhFound && Short.LhBlocked) tryArm(Short, b, size);
			if (!Armed && Long.LhFound && Long.LhBlocked) tryArm(Long, b, size);
		}

		private void extremeBar(_Ps11Side s, _Ps11Bar b)
		{
			int side = s.Side;
			double ext = side < 0 ? b.FiveHigh : b.FiveLow;
			if (!_Ps11Rules.AfterExtremeStart(b.FiveCloseEt)) return;
			if (!_Ps11Rules.NewExtreme(side, HasSession, b.FiveHigh, b.FiveLow, Hi5, Lo5)) return;
			string at = "side(" + side + ") 5-minute bar " + _Ps11Rules.Clock(b.FiveCloseEt) + " ET extreme(" + _Ps11Rules.Num(ext) + ")";
			double p0 = double.NaN, worst = double.NaN, e = double.NaN;
			if (!b.PlainLh)
			{
				if (!b.HasProfile) { failExtreme(s, "no-profile", "I", at + ": developing RTH profile not usable"); return; }
				if (double.IsNaN(b.Atr5)) { failExtreme(s, "warmup", "I", at + ": ATR5 not warm"); return; }
				e = _Ps11Rules.Extension(side, ext, b.Poc);
				double mult = side < 0 ? b.ExtShort : b.ExtLong;
				if (!_Ps11Rules.Extended(e, mult, b.Atr5)) { failExtreme(s, "not-extended", "V", at + " poc(" + _Ps11Rules.Num(b.Poc) + ") ext(" + _Ps11Rules.Num(e) + ") < " + _Ps11Rules.Num(mult) + " x ATR5(" + _Ps11Rules.Num(b.Atr5) + ")"); return; }
				int st = _Ps11Rules.Stall(side, SampleT, SamplePoc, b.FiveCloseEt, b.StallMinutes, out p0, out worst);
				if (st == _Ps11Rules.StallWarmup) { failExtreme(s, "warmup", "I", at + ": no POC sample at or before " + b.StallMinutes + " minutes earlier"); return; }
				if (st == _Ps11Rules.StallFail) { failExtreme(s, "poc-following", "V", at + " p0(" + _Ps11Rules.Num(p0) + ") worstPoc(" + _Ps11Rules.Num(worst) + "): the developing POC followed the extreme"); return; }
			}
			bool replaced = s.Setup;
			s.Clear();
			s.Setup = true; s.Ref = ext; s.SetupTime = b.FiveCloseEt;
			ev("X", "EXTREME", "side(" + side + ") time(" + _Ps11Rules.Clock(b.FiveCloseEt) + ") extreme(" + _Ps11Rules.Num(ext) + ") poc(" + _Ps11Rules.Num(b.Poc) + ") atr5(" + _Ps11Rules.Num(b.Atr5)
				+ ") ext(" + _Ps11Rules.Num(e) + ") p0(" + _Ps11Rules.Num(p0) + ") maxPoc(" + _Ps11Rules.Num(worst) + ")" + (b.PlainLh ? " control(PlainLh)" : "") + (replaced ? " replaced(true)" : ""));
		}

		/// <summary>A later new extreme that fails a filter (or cannot be evaluated) clears the setup: the probe has been ratified or is not extended.</summary>
		private void failExtreme(_Ps11Side s, string key, string level, string detail)
		{
			// Only a filter failure (not-extended / poc-following) shows the probe ratified or not extended; warmup / no-profile cannot evaluate it and keep the setup.
			if (s.Setup && (key == "not-extended" || key == "poc-following")) { ev("V", "setup-cleared", detail + ": later new extreme failed a filter, setup cleared"); s.Clear(); }
			ev(level, key, detail);
		}

		/// <summary>Section 4 step 4: LH / HL search and the unarmed break. True when a new LH / HL was found on this bar.</summary>
		private bool lhBar(_Ps11Side s, _Ps11Bar b)
		{
			int side = s.Side;
			if (!s.Setup) return false;
			if (s.LhFound)
			{
				if (_Ps11Rules.LhBroken(side, b.FiveHigh, b.FiveLow, s.LhHigh, s.LhLow))
				{
					ev("I", Brk(side), "side(" + side + ") 5-minute bar " + _Ps11Rules.Clock(b.FiveCloseEt) + " ET broke the unarmed " + Nm(side) + ": " + Nm(side) + " discarded, attempt kept, a new " + Nm(side) + " is sought");
					s.ClearLh();
				}
				else return false;
			}
			if (!_Ps11Rules.LhBar(side, HasPrev, b.FiveHigh, b.FiveLow, b.FiveClose, PrevHigh, PrevLow, b.Vah, b.Val)) return false;
			s.LhFound = true; s.LhBlocked = true; s.LhHigh = b.FiveHigh; s.LhLow = b.FiveLow;
			// GX spec rev 1.4 §4.14.4 steps 1 and 5: the stop entry the harder way, the developing-POC target away from it (b.Tick = MinMove / PriceScale)
			s.Trigger = TickGrid.Round(EPriceRole.StopEntry, side > 0, _Ps11Rules.Trigger(side, b.FiveHigh, b.FiveLow, b.Tick), b.Tick);
			s.Target = b.HasProfile ? TickGrid.Round(EPriceRole.Target, side > 0, b.Poc, b.Tick) : double.NaN;
			s.LhBlocked = false;   // armed (or consumed) on this bar below, after the ambiguous-signal check
			ev("J", Nm(side), "time(" + _Ps11Rules.Clock(b.FiveCloseEt) + ") high(" + _Ps11Rules.Num(b.FiveHigh) + ") low(" + _Ps11Rules.Num(b.FiveLow) + ") close(" + _Ps11Rules.Num(b.FiveClose)
				+ ") " + (side < 0 ? "vah(" + _Ps11Rules.Num(b.Vah) : "val(" + _Ps11Rules.Num(b.Val)) + ") trigger(" + _Ps11Rules.Num(s.Trigger) + ")");
			return true;
		}

		private Func<int, double, double, double, int> m_size;

		/// <summary>Section 4 steps 5-7: gates, trigger-passed, stop, target, sizer; the arm asks the host to send the first stop in this CalcBar.</summary>
		private void tryArm(_Ps11Side s, _Ps11Bar b, Func<int, double, double, double, int> size)
		{
			int side = s.Side;
			double tick = b.Tick, trigger = s.Trigger;
			string what = "side(" + side + ") trigger(" + _Ps11Rules.Num(trigger) + ") at " + _Ps11Rules.Clock(b.CloseEt) + " ET";
			if (Armed) return;
			if (b.Position != 0) { log("position-open", what + ": position open, not armed, attempt kept"); return; }
			if (AttemptUsed) { log("attempt-used", what + ": the day's one attempt is used"); return; }
			if (b.RollWindow) { log("roll-window", what + ": roll-window day, not armed, attempt kept"); return; }
			if (b.Blackout) { log("event-blackout", what + ": tier-1 blackout, not armed, attempt kept"); return; }
			if (b.News) { log("news", what + ": NewsExitMinutes window, not armed, attempt kept"); return; }
			if (!b.EntryOpen) { log("entry-cutoff", what + ": entry cut-off passed, not armed, attempt kept"); return; }
			if (_Ps11Rules.SideOff(side, b.AllowLong, b.AllowShort)) { AttemptUsed = true; s.ClearLh(); log("side-off", what + " blocked by Side: attempt used"); return; }
			if (_Ps11Rules.TriggerPassed(side, b.Close, trigger)) { AttemptUsed = true; s.ClearLh(); log("trigger-passed", what + ": close(" + _Ps11Rules.Num(b.Close) + ") already at or beyond the trigger: attempt used"); return; }
			// GX spec rev 1.4 §4.14.4 steps 2-3: the structural and the widened stop away from the trigger, the widened stop re-rounded
			double structural = TickGrid.Round(EPriceRole.Stop, side > 0, _Ps11Rules.StructuralStop(side, s.Ref, tick), tick);
			double widened = TickGrid.Round(EPriceRole.Stop, side > 0, _Ps11Rules.Widen(side, trigger, structural, b.FloorTicks * tick), tick);
			// GX spec rev 1.4 §4.14.4 step 4: StopOk on the rounded structural stop as well as the rounded widened stop
			if (!_Ps11Rules.StopOk(side, trigger, structural, tick)) { AttemptUsed = true; s.ClearLh(); log("stop-beyond-entry", what + ": structuralStop(" + _Ps11Rules.Num(structural) + ") not at least 1 tick beyond the trigger" + (double.IsNaN(structural) || double.IsInfinity(structural) ? " risk$/ct(n/a: no stop)" : !(side * (trigger - structural) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : !(b.Bpv > 0) ? " risk$/ct(n/a: no big point value)" : " risk$/ct(" + _Ps11Rules.Num(Math.Abs(trigger - structural) * b.Bpv) + ")") + ": attempt used"); return; }
			if (!_Ps11Rules.StopOk(side, trigger, widened, tick)) { AttemptUsed = true; s.ClearLh(); log("stop-beyond-entry", what + ": stop(" + _Ps11Rules.Num(widened) + ") not at least 1 tick beyond the trigger" + (double.IsNaN(widened) || double.IsInfinity(widened) ? " risk$/ct(n/a: no stop)" : !(side * (trigger - widened) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : !(b.Bpv > 0) ? " risk$/ct(n/a: no big point value)" : " risk$/ct(" + _Ps11Rules.Num(Math.Abs(trigger - widened) * b.Bpv) + ")") + ": attempt used"); return; }
			double target = s.Target;
			if (!_Ps11Rules.TargetOk(side, trigger, target, tick)) { AttemptUsed = true; s.ClearLh(); log("no-target", what + ": developing POC(" + _Ps11Rules.Num(target) + ") not at least 1 tick beyond the trigger: attempt used"); return; }
			int q = size(side, trigger, structural, widened);
			AttemptUsed = true;
			if (q < 1)
			{
				s.ClearLh();
				log("size-0", what + " widenedStop(" + _Ps11Rules.Num(widened) + ") sizer q 0 (see the SIZE line for the binding cap): attempt used");
				return;
			}
			PSide = side; Trigger = trigger; Structural = structural; Widened = widened; Target = target;
			PLhHigh = s.LhHigh; PLhLow = s.LhLow; PRef = s.Ref;
			RestQty = 0; SendQty = q; Paused = false; Armed = true;
			Act |= _Ps11Act.Send;
			ev("J", "ARM", "side(" + side + ") trigger(" + _Ps11Rules.Num(trigger) + ") stop(" + _Ps11Rules.Num(structural) + ") widenedStop(" + _Ps11Rules.Num(widened) + ") target(" + _Ps11Rules.Num(target)
				+ ") R(" + _Ps11Rules.Num(Math.Abs(trigger - target) / Math.Max(tick, Math.Abs(trigger - widened))) + ") q(" + q + ")");
			ClearSetups();
		}

		private void log(string key, string detail) { ev("I", key, detail); }

		public void SetupWithSize(_Ps11Bar b, Func<int, double, double, double, int> size) { m_size = size; Setup(b, size); }
	}
}

#if !PS11_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _PS_11_UnratifiedNewExtreme : _VolumeProfileFuturesBase
	{
		// Spec 43 section 8.1: typed nested enums.
		public enum ESide { Both, LongOnly, ShortOnly }                          // default Both
		public enum EStallWindow { Thirty, Sixty }                               // default Sixty
		public enum EControlArm { Off, PlainLh }                                 // default Off

		private const string ID = "PS-11";
		private const string RulesVersion = "spec43-rev1.2";

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public ESide Side { get; set; }
		[Input] public EStallWindow StallWindow { get; set; }
		[Input] public EControlArm ControlArm { get; set; }
		[Input] public double ExtensionAtrLong { get; set; }
		[Input] public double ExtensionAtrShort { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		public _PS_11_UnratifiedNewExtreme(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Side = ESide.Both; StallWindow = EStallWindow.Sixty; ControlArm = EControlArm.Off;
			ExtensionAtrLong = 1.5; ExtensionAtrShort = 1.5;
			NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "PS"; } }

		private IOrderPriced m_le, m_se;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_cfgLogged, m_floorResolved;
		private int m_floorTicks;
		private readonly _Ps11Book m_book = new _Ps11Book();
		private readonly _Ps11Buckets m_buckets = new _Ps11Buckets();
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
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   // RthProfile() reads the developing Own RTH profile
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			GxOrderPrefix = "PS11"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650)
			m_se = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "PS11SE", EOrderAction.SellShort));
			m_le = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "PS11LE", EOrderAction.Buy));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   /* Analyst MC17 (A2-13): DevelopingSource is an [Input]; the chart's saved value replaces the Create() value, so re-apply it */ DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _Ps11Rules.InputProblems(ExtensionAtrLong, ExtensionAtrShort, NewsExitMinutes, NoEntryMinutesBeforeFlat);
			if (bad.Count > 0)
			{
				trace(ETraceLevel.Error, ID + " Error: invalid inputs: " + string.Join("; ", bad.ToArray()));
				throw new ArgumentException(ID + " invalid inputs: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false;
			m_book.ResetRun(); m_buckets.Reset();
			m_atrT.Clear(); m_atrH.Clear(); m_atrL.Clear(); m_atrC.Clear(); m_atr5 = double.NaN;
			resetTrade();
		}

		private void resetTrade()
		{
			m_inTrade = false; m_side = 0; m_tradeQty = 0;
			m_fill = 0; m_mfe = 0; m_mae = 0; m_oneR = 0;
		}

		// Coder 2026-11-22 (owner 22:50 CT): catalogue 2.1 "no new entries after 15:30" as the NoEntryMinutesBeforeFlat input (default 25; 0 = off).
		private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }   // #146 date-aware cutoff

		/// <summary>Spec 43 section 4 intra-bar order: (00) rollResetOn(1) before any early return; (0) the day reset; (1) position tracking and exitBar;
		/// (2) the pending-stop lifecycle with the same-bar fill-and-exit check; (3) the built 5-minute bars; (4) new extreme, LH / HL and arm.</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();
			DateTime et = ToEastern(Bars.Time[0]);
			DateTime day = tradingDayKey(Bars.Time[0]);

			m_book.Act = _Ps11Act.None; m_book.Events.Clear();
			if (rollResetOn(1)) m_book.RollReset();                   // (00) every closed Data1 bar, before any early return

			m_book.NewDay(day);                                       // (0) before exitBar and the pending-stop lifecycle

			int pos = StrategyInfo.MarketPosition;                    // (1)
			if (pos != 0 && !m_inTrade) onFill(pos);
			if (pos != 0) track();
			else if (GxInvalidate) GxInvalidate = false;
			GxMinutesToNews = minutesToNews();
			exitBar();
			applyDisarm();
			if (pos != 0)
			{
				stepBuckets(et);                                      // keep ATR5 and the built bars current while in a position
				afterExitBar(); flush(); return;
			}
			if (m_inTrade) onFlat();

			bool five = stepBuckets(et);                              // (3) built once per Data1 bar, before the lifecycle reads the completed bar
			_Ps11Bar b = readBar(day, et, five, pos);
			if (m_book.Armed)
			{
				m_book.Pending(b);                                    // (2) after exitBar: GX drops the arm of a same-bar fill and exit inside exitBar
				if ((m_book.Act & _Ps11Act.Send) != 0)
				{
					int q = proposeSize(m_book.PSide, m_book.Trigger, m_book.Structural, m_book.Widened);
					if (m_book.PendingSize(q)) sendStop(q);
				}
				applyDisarm(); flush();
				return;                                               // while pending (or just cancelled / stopped out on the same bar) no new setup is armed on this bar
			}
			m_book.SetupWithSize(b, sizeFor);                         // (4)
			if ((m_book.Act & _Ps11Act.Send) != 0) sendStop(m_book.SendQty);
			applyDisarm(); flush();
		}

		private bool m_rthFive;
		private DateTime m_bEnd;
		private double m_bH, m_bL, m_bC;

		/// <summary>Section 3: one closed Data1 bar into the 24-hour 5-minute buckets; a completed bucket updates ATR5. Caches the completed bar.</summary>
		private bool stepBuckets(DateTime et)
		{
			m_rthFive = false;
			DateTime end; double h, l, c;
			if (!m_buckets.Add(et, Bars.High[0], Bars.Low[0], Bars.Close[0], out end, out h, out l, out c)) return false;
			m_bEnd = end; m_bH = h; m_bL = l; m_bC = c;
			m_atrT.Insert(0, end); m_atrH.Insert(0, h); m_atrL.Insert(0, l); m_atrC.Insert(0, c);
			int keep = _Ps11Rules.AtrLength + 1;
			while (m_atrT.Count > keep) { int last = m_atrT.Count - 1; m_atrT.RemoveAt(last); m_atrH.RemoveAt(last); m_atrL.RemoveAt(last); m_atrC.RemoveAt(last); }
			m_atr5 = _Ps11Rules.MeanTrueRange(m_atrT, m_atrH, m_atrL, m_atrC, _Ps11Rules.AtrLength);
			DateTime gx = GlobexDate(Bars.Time[0]);
			m_rthFive = _Ps11Rules.RthFive(end, RthValueEndEt(gx), IsNoRthDay(gx));
			return true;
		}

		private _Ps11Bar readBar(DateTime day, DateTime et, bool five, int pos)
		{
			var b = new _Ps11Bar();
			b.Day = day; b.CloseEt = et.TimeOfDay;
			b.High = Bars.High[0]; b.Low = Bars.Low[0]; b.Close = Bars.Close[0];
			b.FiveDone = five; b.RthFive = five && m_rthFive;
			if (five) { b.FiveCloseEt = m_bEnd.TimeOfDay; b.FiveHigh = m_bH; b.FiveLow = m_bL; b.FiveClose = m_bC; }
			if (b.RthFive || m_book.Short.LhFound || m_book.Long.LhFound)
			{
				VpExtra dev = null;
				try { dev = RthProfile(); } catch (Exception) { dev = null; }
				if (dev != null && _Ps11Rules.ProfileUsable(true, dev.poc, dev.vah, dev.val)) { b.HasProfile = true; b.Poc = dev.poc; b.Vah = dev.vah; b.Val = dev.val; }
			}
			b.Atr5 = m_atr5;
			b.EntryOpen = entryOpen(); b.Blackout = EventBlackout; b.News = newsWindow();
			b.RollWindow = IsRollWindow(day) || rollOn(1);
			b.RthValueBar = IsRthValueBarEt(et);   // RTH tested by ET close time, never IsRth()
			b.Position = pos; b.GxArmed = GxArmed;
			b.AllowLong = Side != ESide.ShortOnly; b.AllowShort = Side != ESide.LongOnly;
			b.PlainLh = ControlArm == EControlArm.PlainLh;
			b.StallMinutes = _Ps11Rules.StallMinutes(StallWindow == EStallWindow.Thirty);
			b.ExtLong = ExtensionAtrLong; b.ExtShort = ExtensionAtrShort;
			b.Tick = orderTick();   // rev 1.4 §4.14.2 item 1: MinMove / PriceScale (the book builds the stop-entry price from it)
			try { b.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			ensureFloor();
			b.FloorTicks = m_floorTicks;
			return b;
		}

		private int sizeFor(int side, double trigger, double structural, double widened) { return proposeSize(side, trigger, structural, widened); }

		/// <summary>exitPlan only when q changed (never because GX is not armed), then the stop Send through the entry cut-off.</summary>
		private bool sendStop(int q)
		{
			int side = m_book.PSide;
			string name = side > 0 ? "PS11LE" : "PS11SE";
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
			if ((m_book.Act & _Ps11Act.Disarm) == 0) return;
			m_book.Act &= ~_Ps11Act.Disarm;
			if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
		}

		private void flush()
		{
			foreach (string e in m_book.Events)
			{
				int i = e.IndexOf('|'); int j = e.IndexOf('|', i + 1);
				string level = e.Substring(0, i), key = e.Substring(i + 1, j - i - 1), detail = e.Substring(j + 1);
				if (level == "X") { if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, ID + " EXTREME " + detail); }
				else if (level == "J") { if (journalOn()) trace(ETraceLevel.Journal, ID + " " + key + " " + detail); }
				else if (level == "V") logSkip(ETraceLevel.Verbose, key, detail);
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
				trace(ETraceLevel.Journal, ID + " EXIT reason(" + r + ") px(" + _Ps11Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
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
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") StallWindow(" + StallWindow + ") ControlArm(" + ControlArm + ") extension(" + _Ps11Rules.Num(ExtensionAtrLong) + "/" + _Ps11Rules.Num(ExtensionAtrShort)
				+ " x ATR5) floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ") session(flat-by 15:55 ET, cut-off " + NoEntryMinutesBeforeFlat + " min) newsExitMin(" + (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off")
				+ ") sizing(" + SizingMode + " risk " + _Ps11Rules.Num(RiskPct) + ") family(" + PortfolioFamily + ")");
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
