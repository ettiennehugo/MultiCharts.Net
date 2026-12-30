// ## 1. Identity
// Catalogue ID: PS-17
// ID mapping: PS-17 -> _PS_17_DoubleDistributionWaist.Strategy.CS (class _PS_17_DoubleDistributionWaist).
// Name: PS-17 double-distribution waist (first pullback to the LVN between the old and the newer distribution of the developing RTH profile)
// Header version: 2
// Rules version: specs/strategies/51-ps-17-double-distribution-waist.md Rev 1.2 (locked 2026-12-29). Full-spec rebuild in place of the 2026-11-15 sandbox port.
// Study class: _PS_17_DoubleDistributionWaist
// File: sandbox/_PS_17_DoubleDistributionWaist.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/51-ps-17-double-distribution-waist.md Rev 1.2 (catalogue PS-17; Levy double distribution; Keller B1 section 2.2 B-profile waist; catalogue
// sections 2.1-2.3; programme overview rev 1.75).
// Taken from the source: the ProfileMath Double test on the raw 1-tick rows of the developing RTH range profile (09:30 ET exclusive start), checked on every completed RTH
// 5-minute bar with ET close from 12:00 until the entry cut-off; the newer side (RTH open on the old side of the waist, the setup bar's close and the POC row on the new side);
// Side applied at the freeze; the waist = the lowest row of the 3-row centred mean strictly between the POC row and the second peak; delta = max(1 tick, WaistTolFrac (0.10) x
// peak distance); the touch / waist-lost / HL (HlBars 6) state machine on completed RTH 5-minute bars; the buy stop 1 tick above the HL bar (short mirror); the stop waist -
// StopFrac (0.25) x (waist - old peak), floored; the target = the RTH session extreme at the HL bar (DevVah variant: the developing VAH / VAL); flat by 15:55 ET; the NextDay
// sweep cell.
// Research assumption: none beyond the locked spec. The port (ProfileShape(VpExtra) on a developing profile, which is always Unknown, so it never traded; the HVN-peak midpoint
// waist; 5-bar block lows through ringAgo; IsRth() and % 5 marks; Gate / ExitMode / hostGate / entryCutoff / honorExit / sandboxBook / m_resting; sized() / widen(); the
// unread Data2 guard) is replaced by this rebuild; the file and class name are kept (spec 51 section 14 item 11).
//
// ## 3. Hypothesis
// Mechanism: a day that builds two distributions has moved value; the participants who built the newer distribution defend the low-volume waist between the two on the first
// pullback (catalogue PS-17, a hypothesis). Fails when the second distribution was a news shock that reverses.
// Link: specs/strategies/51-ps-17-double-distribution-waist.md section 1. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: on a completed RTH 5-minute bar (built from closed Data1 bars by ET clock buckets) with ET close >= 12:00 while flat, the entry window open and no setup frozen today,
// the developing RTH range profile (bars closing after 09:30 ET through this bar) is converted to dense 1-tick rows; ProfileMath.ProfileShape(rows, ValueAreaPercent) must be
// Double. The POC row and the first second peak that passes the Double test are the two peaks; the waist is the lowest smoothed row between them. Long when the RTH open is below
// the waist and both the bar's close and the POC row are above it (short mirror). A candidate on a side that Side blocks is not frozen (side-off) and scanning continues. The first
// qualifying bar freezes the day's one setup. On a later completed RTH 5-minute bar a close beyond the waist on the old side by more than delta spends it (waist-lost); else a
// bar reaching waist +/- delta is the touch bar. Within HlBars completed bars after the touch bar, a close beyond delta on the old side spends it (hl-failed); the first bar with a
// higher low (short: lower high) than the previous 5-minute bar and a close beyond the waist on the new side is the HL: buy stop PS17LE 1 tick above its high (short: sell stop
// PS17SE 1 tick below its low).
// Management: GX only. No break-even, no trail, no adds.
// Exit: GX stop PS17LS / PS17SS, target PS17LT / PS17ST, market exits PS17LX / PS17SX (flat by 15:55 ET; news exit when NewsExitMinutes > 0). The host sends no exit order.
//
// ## 5. Timing
// Signal evaluated: closed bars only. CalcBar returns unless Bars.Status is EBarState.Close. RTH 5-minute bars are evaluated once, on the Data1 bar whose ET close ends the bucket.
// Order sent: stop PS17LE / PS17SE on the Data1 bar that completes the HL 5-minute bar, then re-sent on each RTH value bar while it works (paused in a blackout / news window).
// Can fill: the next Data1 bar or later while the stop works, until the entry cut-off. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: one setup per trading day (frozen at the first qualifying bar), one HL stop per setup, one entry per trading day. A setup is spent by a fill, waist-lost, hl-failed,
// hl-timeout, stop-beyond-entry, no-target, size-0, entry-cutoff, open-wrong-side, roll-window or the session end. Kept: event-blackout, news, before-0945.
// Same session after a stop: no (one entry per trading day).
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; NQ as replication with its own RTH clock from the M-INSTR row (catalogue PS-17). Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, AdvDataStream).
// Data1: @ES 1-minute, dxFeed continuous unadjusted, 24h Globex template. The RTH 5-minute bars and the developing RTH range profile are built from closed Data1 bars.
// Every futures series must use Build Volume On = Trade Volume (a futures chart on Tick Count logs an Error and throws in _VolumeProfileBase.StartCalc).
// Tests use data through 2024-12-31 only. Chart from 2023-11-01 or earlier for a 2024 run (ADV20 margin).
// Data2: @ES 1-day, read by the ThreeCap sizer through AdvDataStream (the research chart sets AdvDataStream = 2). Not read by the signal.
// Further series: Not applicable
// Warmup: none for the signal (the profile needs only the current RTH session; NextDay only the prior one); ADV20 needs 20 daily bars.
//
// ## 9. Entry and filters
// All of these must be true: a frozen setup (Double developing profile, newer side, Side allows it), a touch bar, an HL within HlBars bars, no open position, the ET close at or
// after 09:45 (NextDay), not a roll-window day (IsRollWindow(day) || rollOn(1)), no EventBlackout, not inside the NewsExitMinutes window, the entry cut-off open, the structural
// and the widened stop each at least 1 tick beyond the planned entry (checked before proposeSize), the target at least 1 tick beyond the entry and a sizer q of at least 1.
// Skip when: no-profile, no-newer-side, side-off, waist-lost, hl-failed, hl-timeout, before-0945, open-wrong-side, stop-beyond-entry, no-target, size-0, roll-window,
// event-blackout, news, entry-cutoff, position-open (rate-limited Info lines through logSkip, each naming the condition; skip lines after a stop exists carry risk$/ct).
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it
// (catalogue 2.1, early closes included). A live setup is spent at the cut-off (entry-cutoff).
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, plannedEntry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview section 7.8.1), or FixedContracts in the
// mechanics mode. Planned entry = the HL stop price. q is recomputed on each send. Every entry order sends q; GX plans q lots.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a
// rate-limited size-0 line naming risk$ per contract, never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: PS17LE buy stop / PS17SE sell stop (OrderCreator.Stop, Contracts.UserSpecified with q in Send).
// Exit orders: GX only (prefix PS17): PS17LS / PS17SS stop, PS17LT / PS17ST target, PS17LX / PS17SX market exits (PS17LT1 / ST1 and PS17LF / SF are created by createGxOrders
// and unused with SingleTarget).
// Fill assumption: a stop fills on a touch of its price. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor (@ES 14 ticks) widens a close stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: exitBar on every closed Data1 bar (GxMinutesToNews = minutesToNews() first). No break-even, no trail, no partial, no adds. The setup is spent by the fill.
//
// ## 13. Exits
// Hard stop: waist - StopFrac x (waist - old peak) (short: waist + StopFrac x (old peak - waist)), frozen at the HL bar, widened to m_floorTicks ticks from the planned entry
// when closer. Both stops must be at least 1 tick beyond the planned entry before proposeSize (stop-beyond-entry). GX EntryProvided.
// Target: TargetMode DistExtreme = the RTH session high so far at the HL bar (short: low); DevVah = the developing RTH range profile VAH (short: VAL) at the HL bar; frozen;
// at least 1 tick beyond the entry (no-target). GX SingleTarget, FinalTargetUnit Points, FinalTargetValue = |target - planned entry|.
// Time exit: flat by 15:55 ET (GxConfig.SessionExit = FlatBy, FlatByHHMM = -1, early close RTH close - 5 min). No overnight hold. TimeStopBars / TimeStopMinutes / MaxHoldDays 0.
// Invalidation: before the fill: waist-lost, hl-failed (also cancels a working stop), hl-timeout, entry-cutoff, rollResetOn(1), the day reset. None after the fill.
//
// ## 14. Regimes
// Suitable: days that move value and build a second distribution, then pull back to the waist without closing back into the old distribution.
// Unsuitable: news-shock second distributions that reverse; half days (the 12:00 ET to cut-off window is empty or short); roll-window days; tier-1 news windows.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "PS").
// Engines enabled: F-PROF (RangeProfiles.enabled, RangeProfileAfter on Data1, RangeStatsOf coverage, levels, vah / val), ProfileMath (ToDense, ProfileShape,
// ValueAreaExpansion; not ProfileShape(VpExtra), which is Unknown for a developing profile), F-SESS (Session rthOpen / rthHigh / rthLow, tradingDayKey, IsRthValueBarEt,
// RthValueEndEt, RthEarlyCloseEt, roll helpers), M-EVENT (T1 -2/+10), M-INSTR (cost floor, margin rows), embedded GX.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout
// -2/+10 (no flatten). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; the profile covers closed Data1 bars up to the bar that completes the 5-minute bar; 5-minute bars are
// completed Data1 aggregates.
// Repaint: Not applicable (closed bars only; the setup is frozen at the first qualifying bar and never re-evaluated).
// Survivorship: Not applicable
// Rolls: rollResetOn(1) clears the setup and cancels a working stop; no setup on a roll-window day (IsRollWindow(day) || rollOn(1)); NextDay does not carry across a roll window.
// Data quality: a developing profile that covers less than 95% of its bars is skipped (no-profile). The Double test on raw 1-tick rows fires on most sessions in the synthetic
// replay; check the native 2024 trace (DAY checks / doubles, RTHSHAPE) before any performance read (spec 51 section 10 check (i)).
// Other: the setup bar never counts as the touch; touches are judged only on completed RTH 5-minute bars while flat; a close equal to waist -/+ delta is not a crossing; on a
// bar that both touches and closes beyond delta the close wins (waist-lost).
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
//
// Input: Side
// Purpose: direction filter (spec 51 section 4 step 8), applied when a candidate would freeze (section 4 step 3; NextDay step 4).
// Default: Both
// Units: none (typed nested enum ESide)
// Range: Both, LongOnly, ShortOnly. Any other value logs an Error and throws ArgumentException.
// Effect: a candidate on a blocked side is not frozen (side-off, Info, rate-limited) and shape checks continue on later bars for an allowed-side setup; NextDay stores nothing.
// Interactions: the newer-side test decides the candidate's side; Side is not checked again at the HL.
// Fixed or research-tuned: fixed
//
// Input: Variant
// Purpose: same-day waist or the next session's first test (spec 51 section 4 step 4, section 14 item 7).
// Default: Intraday
// Units: none (typed nested enum EPs17Variant)
// Range: Intraday, NextDay. Any other value logs an Error and throws ArgumentException.
// Effect: Intraday scans completed RTH 5-minute bars from 12:00 ET; NextDay evaluates the completed RTH profile on the session's last RTH value bar and trades the same waist on the next session when it opens on the new side (else open-wrong-side); HLs before 09:45 ET are skipped (before-0945). No NextDay setup from a half day or a roll-window day.
// Interactions: Side (applied when the setup is stored); TargetMode.
// Fixed or research-tuned: research-tuned (registered sweep axis Intraday / NextDay)
//
// Input: TargetMode
// Purpose: the profit target (spec 51 section 5, section 14 item 6).
// Default: DistExtreme
// Units: none (typed nested enum EPs17Target)
// Range: DistExtreme, DevVah. Any other value logs an Error and throws ArgumentException.
// Effect: DistExtreme targets the RTH session high so far at the HL bar (short: low); DevVah the VAH (short: VAL) of the developing RTH range profile at the HL bar. A target not at least 1 tick beyond the entry spends the setup (no-target).
// Interactions: the entry price (HL high + 1 tick) decides no-target.
// Fixed or research-tuned: fixed
//
// Input: WaistTolFrac
// Purpose: the touch / crossing tolerance delta around the waist (spec 51 section 4 step 5, section 14 item 5).
// Default: 0.10
// Units: fraction of the peak-to-peak distance (new peak - old peak), not a percentage
// Range: greater than 0 and at most 0.5. Outside the range logs an Error and throws ArgumentException.
// Effect: delta = max(1 tick, WaistTolFrac x peak distance), frozen at the setup; a touch is low <= waist + delta (short: high >= waist - delta); a crossing is a close < waist - delta (short: > waist + delta); equality qualifies as a touch and is not a crossing.
// Interactions: HlBars; larger values give more touches (0.25 about 40% more fills in the replay).
// Fixed or research-tuned: fixed
//
// Input: HlBars
// Purpose: the HL time limit (spec 51 section 4 step 6).
// Default: 6
// Units: completed RTH 5-minute bars after the touch bar
// Range: 1 to 24. Outside the range logs an Error and throws ArgumentException.
// Effect: no HL within HlBars counted bars after the touch bar spends the setup (hl-timeout); the touch bar itself is never counted and cannot be the HL.
// Interactions: an HL skipped in a blackout / news window (or before 09:45 ET in NextDay) still counts as one of the HlBars bars.
// Fixed or research-tuned: fixed
//
// Input: StopFrac
// Purpose: the stop depth inside the old distribution (spec 51 section 5, section 14 item 6).
// Default: 0.25
// Units: fraction of the waist-to-old-peak distance, not a percentage
// Range: greater than 0 and at most 1. Outside the range logs an Error and throws ArgumentException.
// Effect: structural stop = waist - StopFrac x (waist - old peak) (short mirror), widened to the cost floor from the planned entry when closer.
// Interactions: the cost floor (optionalCostFloor(1)); the stop-beyond-entry check; RiskPct sizing.
// Fixed or research-tuned: fixed
//
// Input: NewsExitMinutes
// Purpose: the pre-release exit and entry window (programme overview 7.6).
// Default: 0 (off)
// Units: minutes before a tier-1 release
// Range: 0 to 120. Outside the range logs an Error and throws ArgumentException.
// Effect: when > 0, GX exits an open position that many minutes before a tier-1 release, an HL inside the window is skipped (news, setup kept) and a working stop pauses.
// Interactions: the tier-1 EventBlackout (-2/+10) applies regardless of this input.
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: no new entry in the last N minutes before the date-aware flat-by cutoff (catalogue 2.1: no new entries after 15:30; flat by 15:55).
// Default: 25 minutes (owner 2026-11-22 22:50 CT).
// Units: minutes
// Range: 0 or more. 0 disables the window (the flat-by cutoff itself still blocks). A negative value logs an Error and throws ArgumentException.
// Effect: an entry order is not sent when its fill bar (the next bar) would end at or after the cutoff minus N minutes. An early close moves it (ES 13:10 ET flat: none from 12:45 ET). A working stop is cancelled there and a live setup is spent (entry-cutoff).
// Interactions: the flat-by cutoff (FlatBy, early-close aware); the 12:00 ET setup start (on a half day the window is empty or short).
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview section 7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset.
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1; AdvDataStream 0 or a 1-day Data index (2 on the research chart).
// Effect: sets the entry size. ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT); a 1-lot q with a scale exit follows SingleLotMode.
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-12-29. No result for this file has been read.
// catalogue-default: judge this file by its catalogue kill (K-FL fake waists: the same rules at a random row between the two peaks; < 30 events in the W-M dev window -> park as
// inconclusive; <= 0 R -> kill), catalogue section 2.3 and the A2 generic kill. The stricter stated rule decides. Longs and shorts and the two Variant cells are reported
// separately. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: Not yet verified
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
// Uncertainty: no run yet; synthetic replay about 1.9-2.7 fills per month at the locked defaults (spec 51 section 1); the holdout still sealed.
// No automatic retune. No autonomous live trading. A later parameter change is a new set, written offline.
//
// ## 21. Log diagnostics
// journalArm name: PS17LE / PS17SE, when the HL stop is first sent.
// logSignal tag: PS-17
// Skip / flatten lines: PS-17 SKIP reason(...) lines at Info, rate-limited per reason per trading day (risk$/ct once a stop exists); PS-17 CFG (Info); PS-17 SETUP, PS-17 TOUCH,
// PS-17 HL, PS-17 ARM, PS-17 FILL-EXIT, PS-17 EXIT, PS-17 DAY (checks / doubles / setups / noDouble / noNewer / sideOff per day) and PS-17 RTHSHAPE (the completed RTH profile's
// shape, for the section 10 check (i)) at Journal.
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the skip lines). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together, also
// rename the internal _Ps17Rules, _Ps17Eval, _Ps17Five, _Ps17Bar, _Ps17Act and _Ps17Book.
// The pure rules (_Ps17Rules), the 5-minute builder (_Ps17Five) and the setup state machine (_Ps17Book) compile off-MC under PS17_OFFMC for tests/Ps17Tests; the strategy class
// is behind #if !PS17_OFFMC.
// No sandbox file derives from this class.
// IOG is disabled.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>One shape evaluation of an RTH profile (spec 51 sections 3, 4 steps 2-3). Code is null for a candidate, else no-profile / no-double / no-newer-side.</summary>
	internal sealed class _Ps17Eval
	{
		public string Code;
		public bool Double;
		public int Side, Rows;
		public double OldPeak = double.NaN, NewPeak = double.NaN, Waist = double.NaN, Poc = double.NaN, Coverage = double.NaN;
		public static _Ps17Eval Fail(string code) { var e = new _Ps17Eval(); e.Code = code; return e; }
	}

	/// <summary>PS-17 rules that do not touch MultiCharts (spec 51 sections 3, 4, 5, 5a, 8). tests/Ps17Tests compiles this file with PS17_OFFMC.</summary>
	internal static class _Ps17Rules
	{
		public const double CoverageMin = 0.95;
		public const int SmoothRows = 3;
		public static readonly TimeSpan SetupStart = new TimeSpan(12, 0, 0);
		public static readonly TimeSpan EntryStart = new TimeSpan(9, 45, 0);
		private const double Eps = 1e-9;

		public static string Num(double v) { return double.IsNaN(v) ? "NaN" : v.ToString("0.00##", CultureInfo.InvariantCulture); }
		public static string Clock(TimeSpan t) { return t.ToString(@"hh\:mm", CultureInfo.InvariantCulture); }

		/// <summary>Section 2: the ET clock bucket end (minute of day) of a Data1 bar closing at minuteOfDay.</summary>
		public static int BucketEndMinute(int minuteOfDay) { int r = minuteOfDay % 5; return r == 0 ? minuteOfDay : minuteOfDay + (5 - r); }

		/// <summary>Section 2: a built 5-minute bar counts as an RTH bar only when its ET start is at or after 09:30 and its ET close is at or before the RTH value end.</summary>
		public static bool RthFiveBar(int endMinute, int rthStartMinute, int valueEndMinute) { return endMinute - 5 >= rthStartMinute && endMinute <= valueEndMinute; }

		/// <summary>Section 3: the two peaks of a Double profile, repeating ProfileMath.ProfileShape's Double loop exactly (POC = the raw argmax row of ValueAreaExpansion,
		/// scan i = 1 .. n - 2 upward, the first i that passes). True iff ProfileShape(vols, vaPercent) is Double.</summary>
		public static bool DoublePeaks(double[] v, double vaPercent, out int pocIdx, out int peakIdx)
		{
			pocIdx = -1; peakIdx = -1;
			int n = v == null ? 0 : v.Length;
			if (n < 3) return false;
			int lo, hi, poc;
			if (!_ProfileMath.ValueAreaExpansion(v, vaPercent, out lo, out hi, out poc)) return false;
			double total = 0;
			for (int i = 0; i < n; i++) total += v[i];
			if (total <= 0) return false;
			for (int i = 1; i < n - 1; i++)
			{
				if (i == poc || v[i] < v[i - 1] || v[i] < v[i + 1]) continue;
				if (v[i] < _ProfileMath.SHAPE_DOUBLE_PEAK * v[poc] || Math.Abs(i - poc) < _ProfileMath.SHAPE_DOUBLE_SEPARATION * (n - 1)) continue;
				double valley = double.MaxValue;
				for (int j = Math.Min(i, poc) + 1; j < Math.Max(i, poc); j++) valley = Math.Min(valley, v[j]);
				if (valley <= _ProfileMath.SHAPE_DOUBLE_VALLEY * Math.Min(v[i], v[poc])) { pocIdx = poc; peakIdx = i; return true; }
			}
			return false;
		}

		/// <summary>Section 3: the 3-row centred mean of row i (an edge row averages the rows that exist).</summary>
		public static double Smoothed(double[] v, int i)
		{
			int a = Math.Max(0, i - SmoothRows / 2), b = Math.Min(v.Length - 1, i + SmoothRows / 2);
			double s = 0;
			for (int j = a; j <= b; j++) s += v[j];
			return s / (b - a + 1);
		}

		/// <summary>Section 3 / section 14 item 4: the waist = the lowest row of the 3-row centred mean strictly between the two peaks; ties: the row nearest the peaks'
		/// midpoint, then the lower row. -1 when no row lies between them.</summary>
		public static int WaistIndex(double[] v, int peakA, int peakB)
		{
			int lo = Math.Min(peakA, peakB), hi = Math.Max(peakA, peakB);
			double mid = (lo + hi) / 2.0;
			int best = -1; double bestV = double.MaxValue;
			for (int i = lo + 1; i < hi; i++)
			{
				double s = Smoothed(v, i);
				if (best < 0 || s < bestV - Eps) { best = i; bestV = s; continue; }
				if (Math.Abs(s - bestV) <= Eps)
				{
					double d = Math.Abs(i - mid), bd = Math.Abs(best - mid);
					if (d < bd - Eps) { best = i; bestV = s; }   // nearer the midpoint wins; on an equal distance the lower row (found first) stays
				}
			}
			return best;
		}

		/// <summary>Section 4 step 3 / 5a: +1 when the RTH open is below the waist and the close and the POC are above it; -1 for the mirror; 0 otherwise (an open exactly at
		/// the waist is on neither side).</summary>
		public static int NewerSide(double rthOpen, double close, double poc, double waist)
		{
			if (double.IsNaN(rthOpen) || double.IsNaN(close) || double.IsNaN(poc) || double.IsNaN(waist) || !(rthOpen > 0)) return 0;
			if (rthOpen < waist && close > waist && poc > waist) return +1;
			if (rthOpen > waist && close < waist && poc < waist) return -1;
			return 0;
		}

		/// <summary>Sections 3-4: the shape, the peaks, the waist and the newer side of a dense RTH profile (rows ascending in price). close = the setup bar's close (NextDay:
		/// the session's last close).</summary>
		public static _Ps17Eval Evaluate(double[] prices, double[] vols, double vaPercent, double rthOpen, double close)
		{
			if (prices == null || vols == null || prices.Length != vols.Length || prices.Length < 3) return _Ps17Eval.Fail("no-profile");
			if (_ProfileMath.ProfileShape(vols, vaPercent) != _ProfileMath.Shape.Double) return _Ps17Eval.Fail("no-double");
			int poc, peak;
			if (!DoublePeaks(vols, vaPercent, out poc, out peak)) return _Ps17Eval.Fail("no-double");   // never: DoublePeaks finds a pair iff the shape is Double
			int w = WaistIndex(vols, poc, peak);
			if (w < 0) return _Ps17Eval.Fail("no-double");
			var e = new _Ps17Eval();
			e.Double = true; e.Rows = vols.Length;
			e.Waist = prices[w]; e.Poc = prices[poc];
			e.Side = NewerSide(rthOpen, close, e.Poc, e.Waist);
			if (e.Side == 0) { e.Code = "no-newer-side"; e.OldPeak = Math.Min(prices[poc], prices[peak]); e.NewPeak = Math.Max(prices[poc], prices[peak]); return e; }
			double upper = Math.Max(prices[poc], prices[peak]), lower = Math.Min(prices[poc], prices[peak]);
			e.NewPeak = e.Side > 0 ? upper : lower;
			e.OldPeak = e.Side > 0 ? lower : upper;
			return e;
		}

		/// <summary>Section 4 step 5: delta = max(1 tick, WaistTolFrac x |new peak - old peak|).</summary>
		public static double Delta(double newPeak, double oldPeak, double frac, double tick) { return Math.Max(tick, frac * Math.Abs(newPeak - oldPeak)); }

		/// <summary>Section 4 step 5 / 5a: a touch, long low <= waist + delta, short high >= waist - delta (equality qualifies).</summary>
		public static bool Touched(int side, double high, double low, double waist, double delta)
		{
			return side > 0 ? low <= waist + delta + Eps : side < 0 && high >= waist - delta - Eps;
		}

		/// <summary>Section 4 steps 5-6 / 5a: a crossing (waist lost), long close < waist - delta, short close > waist + delta. A close equal to waist -/+ delta is not one.</summary>
		public static bool Lost(int side, double close, double waist, double delta)
		{
			return side > 0 ? close < waist - delta - Eps : side < 0 && close > waist + delta + Eps;
		}

		/// <summary>Section 4 step 6 / 5a: the HL, long low > the previous 5-minute low and close > waist; short high < the previous high and close < waist.</summary>
		public static bool HlOk(int side, double high, double low, double close, double prevHigh, double prevLow, double waist)
		{
			if (side > 0) return !double.IsNaN(prevLow) && low > prevLow && close > waist;
			return side < 0 && !double.IsNaN(prevHigh) && high < prevHigh && close < waist;
		}

		/// <summary>Section 4 step 6 / 5a: the stop entry 1 tick beyond the HL bar (long above its high, short below its low).</summary>
		public static double EntryPrice(int side, double high, double low, double tick) { return side > 0 ? high + tick : low - tick; }

		/// <summary>Section 5 / 5a: structural stop = waist - StopFrac x (waist - old peak) (short: waist + StopFrac x (old peak - waist)).</summary>
		public static double StructuralStop(int side, double waist, double oldPeak, double stopFrac) { return waist - side * stopFrac * Math.Abs(waist - oldPeak); }

		/// <summary>Section 4 step 6: widened stop = min(structural, entry - floor) (short: max(structural, entry + floor)).</summary>
		public static double Widen(int side, double entry, double structural, double floorDist)
		{
			double lim = entry - side * Math.Max(0, floorDist);
			return side > 0 ? Math.Min(structural, lim) : Math.Max(structural, lim);
		}

		/// <summary>Section 4 step 6: the stop is at least 1 tick beyond the planned entry (long below, short above).</summary>
		public static bool StopOk(int side, double plannedEntry, double stop, double tick)
		{
			if (double.IsNaN(stop) || double.IsNaN(plannedEntry)) return false;
			double tol = 1e-6 * tick;   // GX spec rev 1.4 §4.14.4 item 4: tick-relative, exact on grid prices for any tick size
			return side > 0 ? stop <= plannedEntry - tick + tol : side < 0 && stop >= plannedEntry + tick - tol;
		}

		/// <summary>Section 5: the target is at least 1 tick beyond the planned entry.</summary>
		public static bool TargetOk(int side, double target, double plannedEntry, double tick)
		{
			if (double.IsNaN(target) || double.IsNaN(plannedEntry)) return false;
			return side > 0 ? target >= plannedEntry + tick - Eps : side < 0 && target <= plannedEntry - tick + Eps;
		}

		/// <summary>Section 5 / 5a: DistExtreme = the RTH session high (short: low) so far at the HL bar; DevVah = the developing VAH (short: VAL).</summary>
		public static double Target(int side, bool devVah, double sessHigh, double sessLow, double vah, double val)
		{
			if (devVah) return side > 0 ? vah : val;
			return side > 0 ? sessHigh : sessLow;
		}

		/// <summary>risk$ per contract for the skip lines.</summary>
		public static double RiskPerContract(double entry, double stop, double bpv)
		{
			return double.IsNaN(entry) || double.IsNaN(stop) ? double.NaN : Math.Abs(entry - stop) * bpv;
		}

		/// <summary>Section 8.1 input validation. Returns the problems, empty when valid.</summary>
		public static List<string> InputProblems(double waistTolFrac, int hlBars, double stopFrac, int newsExit, int noEntry)
		{
			var bad = new List<string>();
			if (!(waistTolFrac > 0 && waistTolFrac <= 0.5)) bad.Add("WaistTolFrac " + Num(waistTolFrac) + " must be > 0 and <= 0.5");
			if (hlBars < 1 || hlBars > 24) bad.Add("HlBars " + hlBars + " must be 1 to 24");
			if (!(stopFrac > 0 && stopFrac <= 1)) bad.Add("StopFrac " + Num(stopFrac) + " must be > 0 and <= 1");
			if (newsExit < 0 || newsExit > 120) bad.Add("NewsExitMinutes " + newsExit + " must be 0 to 120");
			if (noEntry < 0) bad.Add("NoEntryMinutesBeforeFlat " + noEntry + " must be >= 0");
			return bad;
		}
	}

	/// <summary>RTH 5-minute bars built from closed Data1 bars by ET clock buckets (spec 51 section 2); the previous bar is per trading day.</summary>
	internal sealed class _Ps17Five
	{
		public bool Done;
		public double High, Low, Close, PrevHigh = double.NaN, PrevLow = double.NaN;
		public int EndMinute;
		private DateTime m_day = DateTime.MinValue;
		private bool m_any;
		private int m_bucket;
		private double m_h, m_l, m_ph = double.NaN, m_pl = double.NaN;

		public void Reset() { Done = false; m_day = DateTime.MinValue; m_any = false; m_ph = m_pl = double.NaN; PrevHigh = PrevLow = double.NaN; }

		/// <summary>One closed Data1 bar (minute = its ET close as minute of day). Done says whether an RTH 5-minute bar completed on it.</summary>
		public void OnBar(DateTime day, int minute, double high, double low, double close, int rthStartMinute, int valueEndMinute)
		{
			Done = false;
			if (day != m_day) { m_day = day; m_any = false; m_ph = m_pl = double.NaN; }
			int bucket = _Ps17Rules.BucketEndMinute(minute);
			if (!_Ps17Rules.RthFiveBar(bucket, rthStartMinute, valueEndMinute)) { m_any = false; return; }
			if (m_any && bucket != m_bucket) m_any = false;   // the previous bucket never saw its end bar: not a bar
			if (!m_any) { m_bucket = bucket; m_h = high; m_l = low; m_any = true; }
			else { m_h = Math.Max(m_h, high); m_l = Math.Min(m_l, low); }
			if (minute != bucket) return;
			Done = true; High = m_h; Low = m_l; Close = close; EndMinute = bucket; PrevHigh = m_ph; PrevLow = m_pl;
			m_ph = m_h; m_pl = m_l; m_any = false;
		}
	}

	/// <summary>One closed Data1 bar as the PS-17 setup sees it.</summary>
	internal sealed class _Ps17Bar
	{
		public DateTime Day;          // tradingDayKey (changes at 18:00 ET)
		public TimeSpan CloseEt;
		public double High, Low, Close;
		public bool Rth;              // IsRthValueBarEt on the Data1 close
		public bool EntryOpen;        // entryOpen()
		public bool Blackout;         // EventBlackout
		public bool News;             // newsWindow()
		public bool RollWindow;       // IsRollWindow(day) || rollOn(1)
		public bool Flat = true;      // no position
		public bool HalfDay;          // RthEarlyCloseEt(GlobexDate) has a value
		public bool FiveDone;         // a completed RTH 5-minute bar closes on this bar
		public bool LastRth;          // that 5-minute bar is the session's last RTH value bar
		public double FiveHigh, FiveLow, FiveClose;
		public double PrevFiveHigh = double.NaN, PrevFiveLow = double.NaN;
		public double RthOpen = double.NaN, SessHigh = double.NaN, SessLow = double.NaN;   // Session rthOpen / rthHigh / rthLow
		public double DevVah = double.NaN, DevVal = double.NaN;                             // TargetMode DevVah: the developing RTH range profile at this bar
	}

	/// <summary>What the strategy must do after one step of the setup.</summary>
	[Flags]
	internal enum _Ps17Act { None = 0, SendStop = 1, Disarm = 2, Plan = 4, SetupNow = 8, TouchNow = 16, HlNow = 32, StoredNow = 64 }

	/// <summary>PS-17 setup state machine (spec 51 sections 4, 5, 5a, 7): scanning, the frozen setup, the touch, the HL wait, the working stop, the NextDay stored setup.
	/// The strategy feeds it closed Data1 bars and executes its actions; tests/Ps17Tests drives it directly.</summary>
	internal sealed class _Ps17Book
	{
		public const int None = 0, Stored = 1, Frozen = 2, HlWait = 3, Working = 4, Done = 5;

		// configuration (synced by the strategy each bar)
		public bool LongAllowed = true, ShortAllowed = true, NextDay, DevVahTarget;
		public int HlBars = 6, FloorTicks;
		public double WaistTolFrac = 0.10, StopFrac = 0.25, Tick = 0.25, Bpv = 50;

		// the setup (frozen at the setup bar)
		public int State = None, Side;
		public double OldPeak = double.NaN, NewPeak = double.NaN, Waist = double.NaN, Delta = double.NaN, Poc = double.NaN;
		public double Structural = double.NaN, Widened = double.NaN, Target = double.NaN, StopPx = double.NaN;
		public int Q, FiveCount;
		public bool Resting;          // the stop was sent on the last step (it rests during the next bar)
		public bool PosLogged, RollLogged;
		public DateTime Day = DateTime.MinValue, StoredDay = DateTime.MinValue;
		public bool StoredCarried;
		public _Ps17Eval LastEval;    // the freezing / stored evaluation (SETUP line)

		// per-day counters (DAY line; spec 51 section 10 frequency check)
		public int Checks, Doubles, Setups, NoDouble, NoNewer, SideOff;
		public string DayLine;        // the previous day's summary, written once at the day reset

		public readonly List<string> Events = new List<string>();   // "key|detail"
		public _Ps17Act Act;

		public bool Live { get { return State == Frozen || State == HlWait || State == Working; } }

		public void ResetRun()
		{
			ClearSetup(); State = None; Day = DateTime.MinValue; StoredDay = DateTime.MinValue; StoredCarried = false;
			Checks = Doubles = Setups = NoDouble = NoNewer = SideOff = 0; DayLine = null; PosLogged = RollLogged = false;
			Events.Clear(); Act = _Ps17Act.None;
		}

		public void Begin() { Events.Clear(); Act = _Ps17Act.None; DayLine = null; }

		private void ClearSetup()
		{
			Side = 0; OldPeak = NewPeak = Waist = Delta = Poc = Structural = Widened = Target = StopPx = double.NaN;
			Q = 0; FiveCount = 0; Resting = false; LastEval = null;
		}

		private void ev(string key, string detail) { Events.Add(key + "|" + detail); }
		public string Px()
		{
			string s = "side(" + Side + ") waist(" + _Ps17Rules.Num(Waist) + ") delta(" + _Ps17Rules.Num(Delta) + ")";
			if (!double.IsNaN(Widened) || !double.IsNaN(Structural)) s += " entry(" + _Ps17Rules.Num(StopPx) + ") stop(" + _Ps17Rules.Num(Structural) + ") widenedStop(" + _Ps17Rules.Num(Widened) + ")";
			s += ((!(double.IsNaN(Widened) || double.IsInfinity(Widened)) && Side * (StopPx - Widened) > 0) ? " risk$/ct(" + _Ps17Rules.Num(Math.Abs(StopPx - Widened) * Bpv) + ")" : (!(double.IsNaN(Structural) || double.IsInfinity(Structural)) && Side * (StopPx - Structural) > 0) ? " risk$/ct(" + _Ps17Rules.Num(Math.Abs(StopPx - Structural) * Bpv) + ")" : (double.IsNaN(Widened) || double.IsInfinity(Widened)) && (double.IsNaN(Structural) || double.IsInfinity(Structural)) ? " risk$/ct(n/a: no stop)" : " risk$/ct(n/a: stop on the wrong side of the entry)");
			return s;
		}

		/// <summary>Spends the setup with a skip line; a working stop is cancelled (Disarm).</summary>
		private void spend(string key, string detail)
		{
			ev(key, Px() + " " + detail);
			if (State == Working) Act |= _Ps17Act.Disarm;
			ClearSetup(); State = Done;
		}
		private bool sideOff(int side) { return side > 0 ? !LongAllowed : !ShortAllowed; }

		/// <summary>Intra-bar step (00): rollResetOn(1) clears the setup (a stored NextDay setup included) and cancels a working stop.</summary>
		public void RollReset()
		{
			if (Live || State == Stored) spend("roll-window", "rollResetOn(1): setup cleared, any working stop cancelled");
		}

		/// <summary>Section 4 step 1: on the first Data1 bar of a new trading day the setup, the touch / HL state and the attempt clear and a working stop is cancelled. A NextDay
		/// setup stored on the previous session is carried into this one only (valid for the one following session).</summary>
		public void DayStart(_Ps17Bar b)
		{
			if (b.Day == Day) return;
			if (Day != DateTime.MinValue)
				DayLine = "day(" + Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ") checks(" + Checks + ") doubles(" + Doubles + ") setups(" + Setups + ") noDouble(" + NoDouble + ") noNewer(" + NoNewer + ") sideOff(" + SideOff + ")";
			Day = b.Day;
			Checks = Doubles = Setups = NoDouble = NoNewer = SideOff = 0; PosLogged = RollLogged = false;
			if (State == Working) Act |= _Ps17Act.Disarm;
			if (State == Stored && !StoredCarried) { StoredCarried = true; return; }
			ClearSetup(); State = None;
		}

		/// <summary>The entry filled: the setup is spent (one entry per trading day).</summary>
		public void Filled() { ClearSetup(); State = Done; }

		/// <summary>GX exitPlan rejected the plan at the first send: the setup is spent.</summary>
		public void Abandon() { ClearSetup(); State = Done; }

		/// <summary>The stop filled and GX closed the trade on the same bar (gxNoteEmbeddedFillStop): spent, never re-sent.</summary>
		public void FillAndExit() { ClearSetup(); State = Done; }

		/// <summary>True when the working stop's price was reached during this bar (long High >= stop, short Low <= stop): its outcome is judged after exitBar().</summary>
		public bool WorkingReached(_Ps17Bar b)
		{
			if (State != Working || !Resting) return false;
			return Side > 0 ? b.High >= StopPx : b.Low <= StopPx;
		}

		/// <summary>Section 5 working-stop lifecycle on each closed Data1 bar while flat: (b) a completed 5-minute close beyond delta on the old side cancels it (hl-failed);
		/// (c) the entry cut-off cancels it (entry-cutoff); (d) outside RTH value bars, in a blackout or the news window it is not re-sent (paused); (e) else it is re-sent.</summary>
		public void Lifecycle(_Ps17Bar b, Func<int, double, double, double, int> size)
		{
			if (State != Working) return;
			bool was = Resting;
			Resting = false;
			if (b.FiveDone && _Ps17Rules.Lost(Side, b.FiveClose, Waist, Delta)) { spend("hl-failed", "5-minute close(" + _Ps17Rules.Num(b.FiveClose) + ") beyond the waist by more than delta: working stop cancelled"); return; }
			if (!b.EntryOpen) { spend("entry-cutoff", "working stop cancelled at the entry cut-off: setup spent"); return; }
			if (b.RollWindow) { spend("roll-window", "roll-window day: working stop cancelled, setup spent"); return; }
			if (!b.Rth) { if (was) Act |= _Ps17Act.Disarm; return; }
			if (b.Blackout) { ev("event-blackout", Px() + " stop paused (tier-1 blackout -2/+10): setup kept"); if (was) Act |= _Ps17Act.Disarm; return; }
			if (b.News) { ev("news", Px() + " stop paused (NewsExitMinutes window): setup kept"); if (was) Act |= _Ps17Act.Disarm; return; }
			int q = size(Side, StopPx, Structural, Widened);
			if (q < 1) { spend("size-0", "stop not re-sent: sizer q 0 (the binding cap is named by proposeSize's own size 0 (<cap>) line and its SIZE Info detail on this bar): setup spent"); return; }
			Q = q; Resting = true; Act |= _Ps17Act.SendStop;
		}

		/// <summary>Intra-bar step (3) on a completed RTH 5-minute bar (b.FiveDone), after exitBar: the NextDay open check, the cut-off, the touch / waist-lost / HL steps of a
		/// frozen setup, Intraday setup detection (scan builds and evaluates the developing profile) and the NextDay store on the last RTH value bar.</summary>
		public void Five(_Ps17Bar b, Func<_Ps17Bar, _Ps17Eval> scan, Func<int, double, double, double, int> size)
		{
			if (!b.FiveDone) return;
			string t = _Ps17Rules.Clock(b.CloseEt);

			// NextDay (section 4 step 4): the stored setup is live from the session's first completed RTH 5-minute bar when the RTH open is on the new side
			if (State == Stored && StoredCarried)
			{
				if (b.RollWindow) spend("roll-window", "NextDay setup on a roll-window day: cleared");
				else if (Side > 0 ? b.RthOpen > Waist : b.RthOpen < Waist) { State = Frozen; FiveCount = 0; }
				else spend("open-wrong-side", "NextDay: RTH open(" + _Ps17Rules.Num(b.RthOpen) + ") not on the new side of the waist: setup spent");
			}

			if (State == Frozen || State == HlWait)
			{
				if (!b.Flat)
				{
					if (State == HlWait && !PosLogged && _Ps17Rules.HlOk(Side, b.FiveHigh, b.FiveLow, b.FiveClose, b.PrevFiveHigh, b.PrevFiveLow, Waist)) { PosLogged = true; ev("position-open", Px() + " HL at " + t + " ET while a position is open: not judged"); }
				}
				else if (!b.EntryOpen) spend("entry-cutoff", "setup live at the entry cut-off: spent");
				else if (b.RollWindow) spend("roll-window", "roll-window day: setup cleared");
				else if (State == Frozen) frozen(b);
				else hlWait(b, size);
			}

			if (!NextDay && State == None) scanIntraday(b, scan);
			if (NextDay && b.LastRth) storeNextDay(b, scan);
		}

		/// <summary>Section 4 step 5: on each completed RTH 5-minute bar after the setup bar while no touch is recorded: a close beyond delta on the old side spends it
		/// (waist-lost; on a bar that also touches, the close wins); else a bar reaching waist +/- delta is the touch bar.</summary>
		private void frozen(_Ps17Bar b)
		{
			if (_Ps17Rules.Lost(Side, b.FiveClose, Waist, Delta)) { spend("waist-lost", "5-minute close(" + _Ps17Rules.Num(b.FiveClose) + ") beyond the waist by more than delta before the touch: setup spent"); return; }
			if (!_Ps17Rules.Touched(Side, b.FiveHigh, b.FiveLow, Waist, Delta)) return;
			State = HlWait; FiveCount = 0; Act |= _Ps17Act.TouchNow;
		}

		/// <summary>Section 4 step 6: the counted bars after the touch bar: hl-failed, the HL (gates kept first: before-0945 / event-blackout / news; then the stop checks
		/// before any proposeSize, the target, the sizer), hl-timeout after HlBars.</summary>
		private void hlWait(_Ps17Bar b, Func<int, double, double, double, int> size)
		{
			FiveCount++;
			if (_Ps17Rules.Lost(Side, b.FiveClose, Waist, Delta)) { spend("hl-failed", "5-minute close(" + _Ps17Rules.Num(b.FiveClose) + ") beyond the waist by more than delta after the touch: setup spent"); return; }
			if (_Ps17Rules.HlOk(Side, b.FiveHigh, b.FiveLow, b.FiveClose, b.PrevFiveHigh, b.PrevFiveLow, Waist))
			{
				string kept = null;
				if (NextDay && b.CloseEt < _Ps17Rules.EntryStart) kept = "before-0945";
				else if (b.Blackout) kept = "event-blackout";
				else if (b.News) kept = "news";
				if (kept != null)
				{
					ev(kept, Px() + " HL bar " + FiveCount + " of " + HlBars + " skipped (" + (kept == "before-0945" ? "before 09:45 ET" : kept == "news" ? "NewsExitMinutes window" : "tier-1 blackout -2/+10") + "): setup kept, the HL wait continues");
					if (FiveCount >= HlBars) spend("hl-timeout", "no sendable HL within HlBars(" + HlBars + ") completed RTH 5-minute bars after the touch: setup spent");
					return;
				}
				hl(b, size);
				return;
			}
			if (FiveCount >= HlBars) spend("hl-timeout", "no HL within HlBars(" + HlBars + ") completed RTH 5-minute bars after the touch: setup spent");
		}

		private void hl(_Ps17Bar b, Func<int, double, double, double, int> size)
		{
			// GX spec rev 1.4 §4.14.4 steps 1-3: the stop entry the harder way (buy stop up, sell stop down), the structural and the widened stop away from it
			bool lng = Side > 0;
			double entry = TickGrid.Round(EPriceRole.StopEntry, lng, _Ps17Rules.EntryPrice(Side, b.FiveHigh, b.FiveLow, Tick), Tick);
			double structural = TickGrid.Round(EPriceRole.Stop, lng, _Ps17Rules.StructuralStop(Side, Waist, OldPeak, StopFrac), Tick);
			double widened = TickGrid.Round(EPriceRole.Stop, lng, _Ps17Rules.Widen(Side, entry, structural, FloorTicks * Tick), Tick);
			StopPx = entry; Structural = structural; Widened = widened;
			// AV-07 / VW-04 bug class: both stops against the planned entry, before any proposeSize
			if (!_Ps17Rules.StopOk(Side, entry, structural, Tick) || !_Ps17Rules.StopOk(Side, entry, widened, Tick))
			{ spend("stop-beyond-entry", "structuralStop(" + _Ps17Rules.Num(structural) + ") or widenedStop(" + _Ps17Rules.Num(widened) + ") not at least 1 tick beyond the HL stop entry(" + _Ps17Rules.Num(entry) + ")" + ((!(double.IsNaN(widened) || double.IsInfinity(widened)) && Side * (entry - widened) > 0) ? " risk$/ct(" + _Ps17Rules.Num(Math.Abs(entry - widened) * Bpv) + ")" : (!(double.IsNaN(structural) || double.IsInfinity(structural)) && Side * (entry - structural) > 0) ? " risk$/ct(" + _Ps17Rules.Num(Math.Abs(entry - structural) * Bpv) + ")" : (double.IsNaN(widened) || double.IsInfinity(widened)) && (double.IsNaN(structural) || double.IsInfinity(structural)) ? " risk$/ct(n/a: no stop)" : " risk$/ct(n/a: stop on the wrong side of the entry)") + ": setup spent"); return; }
			double target = TickGrid.Round(EPriceRole.Target, lng, _Ps17Rules.Target(Side, DevVahTarget, b.SessHigh, b.SessLow, b.DevVah, b.DevVal), Tick);   // step 5: away from the entry
			if (!_Ps17Rules.TargetOk(Side, target, entry, Tick)) { spend("no-target", "target(" + _Ps17Rules.Num(target) + ", " + (DevVahTarget ? "DevVah" : "DistExtreme") + ") not at least 1 tick beyond the entry: setup spent"); return; }
			Target = target;
			int q = size(Side, entry, structural, widened);
			if (q < 1) { spend("size-0", "HL stop not sent: sizer q 0 (the binding cap is named by proposeSize's own size 0 (<cap>) line and its SIZE Info detail on this bar): setup spent"); return; }
			Q = q; State = Working; Resting = true;
			Act |= _Ps17Act.SendStop | _Ps17Act.Plan | _Ps17Act.HlNow;
		}

		/// <summary>Section 4 steps 2-3 (Intraday): on each completed RTH 5-minute bar with ET close >= 12:00 while flat, the entry window open, no setup today and not a
		/// roll-window day. The first candidate on an allowed side freezes the day's setup.</summary>
		private void scanIntraday(_Ps17Bar b, Func<_Ps17Bar, _Ps17Eval> scan)
		{
			if (b.CloseEt < _Ps17Rules.SetupStart || !b.EntryOpen || !b.Flat || !b.Rth) return;
			if (b.RollWindow) { if (!RollLogged) { RollLogged = true; ev("roll-window", "roll-window day: no setup is evaluated"); } return; }
			_Ps17Eval e = scan(b);
			if (!consider(b, e, "")) return;
			freeze(e);
			Act |= _Ps17Act.SetupNow;
		}

		/// <summary>Section 4 step 4 (NextDay): on the last RTH value bar the completed RTH profile with the session's last close; a pass stores tomorrow's setup. Not from a
		/// half day or a roll-window day.</summary>
		private void storeNextDay(_Ps17Bar b, Func<_Ps17Bar, _Ps17Eval> scan)
		{
			if (b.HalfDay || b.RollWindow) return;
			_Ps17Eval e = scan(b);
			if (!consider(b, e, "NextDay ")) return;
			freeze(e);
			State = Stored; StoredDay = b.Day; StoredCarried = false;
			Act |= _Ps17Act.StoredNow;
		}

		/// <summary>Counts the check and applies the newer-side and Side tests (side-off: not frozen, scanning continues).</summary>
		private bool consider(_Ps17Bar b, _Ps17Eval e, string what)
		{
			Checks++;
			string t = _Ps17Rules.Clock(b.CloseEt);
			if (e == null || e.Code == "no-profile") { ev("no-profile", what + "range profile missing or coverage(" + (e == null ? "NaN" : _Ps17Rules.Num(e.Coverage)) + ") < 0.95 at " + t + " ET"); return false; }
			if (!e.Double) { NoDouble++; return false; }
			Doubles++;
			if (e.Side == 0) { NoNewer++; ev("no-newer-side", what + "Double at " + t + " ET but not newer: rthOpen(" + _Ps17Rules.Num(b.RthOpen) + ") close(" + _Ps17Rules.Num(b.Close) + ") poc(" + _Ps17Rules.Num(e.Poc) + ") waist(" + _Ps17Rules.Num(e.Waist) + ")"); return false; }
			if (sideOff(e.Side)) { SideOff++; ev("side-off", what + "side(" + e.Side + ") candidate at " + t + " ET blocked by Side: not frozen, scanning continues"); return false; }
			return true;
		}

		private void freeze(_Ps17Eval e)
		{
			ClearSetup();
			Side = e.Side; OldPeak = e.OldPeak; NewPeak = e.NewPeak; Waist = e.Waist; Poc = e.Poc;
			Delta = _Ps17Rules.Delta(NewPeak, OldPeak, WaistTolFrac, Tick);
			LastEval = e; Setups++;
			State = Frozen;
		}
	}
}

#if !PS17_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _PS_17_DoubleDistributionWaist : _VolumeProfileFuturesBase
	{
		// Spec 51 section 8.1: typed nested enums.
		public enum ESide { Both, LongOnly, ShortOnly }       // default Both
		public enum EPs17Variant { Intraday, NextDay }       // default Intraday
		public enum EPs17Target { DistExtreme, DevVah }      // default DistExtreme

		private const string ID = "PS-17";
		private const string RulesVersion = "spec51-rev1.2";

		[Input] public ESide Side { get; set; }
		[Input] public EPs17Variant Variant { get; set; }
		[Input] public EPs17Target TargetMode { get; set; }
		[Input] public double WaistTolFrac { get; set; }
		[Input] public int HlBars { get; set; }
		[Input] public double StopFrac { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview section 7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		public _PS_17_DoubleDistributionWaist(object _ctx) : base(_ctx)
		{
			Side = ESide.Both; Variant = EPs17Variant.Intraday; TargetMode = EPs17Target.DistExtreme;
			WaistTolFrac = 0.10; HlBars = 6; StopFrac = 0.25;
			NewsExitMinutes = 0; NoEntryMinutesBeforeFlat = 25;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "PS"; } }

		private IOrderPriced m_le, m_se;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private readonly _Ps17Book m_bk = new _Ps17Book();
		private readonly _Ps17Five m_five = new _Ps17Five();
		private bool m_cfgLogged, m_floorResolved;
		private int m_floorTicks, m_q, m_restQty;

		// Trade state.
		private bool m_inTrade;
		private int m_side, m_tradeQty;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR;

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			RangeProfiles.enabled = true;              // F-PROF: the developing RTH range profile from the Data1 bar ring
			GxOrderPrefix = "PS17"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650)
			m_le = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "PS17LE", EOrderAction.Buy));
			m_se = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "PS17SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22: the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _Ps17Rules.InputProblems(WaistTolFrac, HlBars, StopFrac, NewsExitMinutes, NoEntryMinutesBeforeFlat);
			if (!Enum.IsDefined(typeof(ESide), Side)) bad.Add("Side is not a defined ESide");
			if (!Enum.IsDefined(typeof(EPs17Variant), Variant)) bad.Add("Variant is not a defined EPs17Variant");
			if (!Enum.IsDefined(typeof(EPs17Target), TargetMode)) bad.Add("TargetMode is not a defined EPs17Target");
			if (bad.Count > 0)
			{
				trace(ETraceLevel.Error, ID + " Error: invalid inputs: " + string.Join("; ", bad.ToArray()));
				throw new ArgumentException("_PS_17_DoubleDistributionWaist: invalid inputs: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false; m_q = 0; m_restQty = 0;
			m_bk.ResetRun();
			m_five.Reset();
			resetTrade();
		}

		private void resetTrade()
		{
			m_inTrade = false; m_side = 0; m_tradeQty = 0;
			m_fill = 0; m_mfe = 0; m_mae = 0; m_netAtEntry = 0; m_oneR = 0;
		}

		/// <summary>optionalCostFloor(1) (Ettienne 2026-12-20, all signals): a symbol with no cost row logs one startup Warning and gets no floor (0: the stop
		/// is not widened); a known floor is used; a symbol with a cost row but an unknown floor, or no profile, still goes through requireCostFloor
		/// (Error + throw unknown-field:cost). Resolved once per run (reset in resetRun).</summary>
		private void ensureFloor()
		{
			if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }
		}

		// Coder 2026-11-22 (owner 22:50 CT): catalogue 2.1 "no new entries after 15:30" as the NoEntryMinutesBeforeFlat input (default 25; 0 = off).
		private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }   // #146 date-aware cutoff

		/// <summary>Spec 51 section 4 intra-bar order: (00) rollResetOn(1) before any early return; (0) the day reset; (1) the working-stop lifecycle (a working stop whose
		/// price was reached is judged after exitBar(): same-bar fill and exit); (2) GxMinutesToNews, exitBar; (3) a completed RTH 5-minute bar: the setup state machine
		/// (setup detection, touch, waist-lost, HL); (4) the entry Send (any cancel is applied before it).</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;

			// (00) roll reset, before any early return, and (0) the day reset
			bool rollReset = rollResetOn(1);
			m_bk.Begin();
			syncBook();
			if (rollReset) m_bk.RollReset();
			DateTime day = tradingDayKey(Bars.Time[0]);
			DateTime et = ToEastern(Bars.Time[0]);
			int pos = StrategyInfo.MarketPosition;
			_Ps17Bar b = readBar(day, et, pos == 0);
			m_bk.DayStart(b);
			flushEvents(b);
			if (!m_cfgLogged) logCfg();
			if (pos != 0 && !m_inTrade) onFill(pos);

			// (1) the working-stop lifecycle
			bool defer = pos == 0 && m_bk.WorkingReached(b);
			if (!defer) m_bk.Lifecycle(b, sizeFor);
			flushEvents(b);

			// (2)
			if (pos != 0) track();
			else if (GxInvalidate) GxInvalidate = false;
			GxMinutesToNews = minutesToNews();
			exitBar();
			pos = StrategyInfo.MarketPosition;
			if (pos != 0) afterExitBar();
			else
			{
				if (m_inTrade) onFlat();
				if (defer)
				{
					// Same-bar fill and exit (spec 51 section 5 (a)): GX drops its arm inside exitBar() when the stop filled and the trade closed on this bar.
					if (!GxArmed)
					{
						m_bk.FillAndExit(); m_restQty = 0;
						if (journalOn()) trace(ETraceLevel.Journal, ID + " FILL-EXIT the stop filled and GX closed the trade on the same bar at " + _Ps17Rules.Clock(b.CloseEt) + " ET: setup spent, no resend");
					}
					else m_bk.Lifecycle(b, sizeFor);   // not filled: the lifecycle runs now (cancel or re-send)
					flushEvents(b);
				}
			}
			b.Flat = pos == 0;

			// (3) the completed RTH 5-minute bar
			if (b.FiveDone)
			{
				if (m_bk.DevVahTarget && m_bk.State == _Ps17Book.HlWait) readDevValue(b);
				m_bk.Five(b, scanProfile, sizeFor);
				flushEvents(b);
				if (b.LastRth && journalOn()) logRthShape(b);
			}

			// (4)
			sendEntry();
		}

		private void syncBook()
		{
			m_bk.Tick = orderTick();   // rev 1.4 §4.14.2 item 1: MinMove / PriceScale (the rule book builds the stop-entry price from it)
			m_bk.Bpv = bpv();
			m_bk.FloorTicks = m_floorTicks;
			m_bk.LongAllowed = Side != ESide.ShortOnly; m_bk.ShortAllowed = Side != ESide.LongOnly;
			m_bk.NextDay = Variant == EPs17Variant.NextDay;
			m_bk.DevVahTarget = TargetMode == EPs17Target.DevVah;
			m_bk.HlBars = HlBars; m_bk.WaistTolFrac = WaistTolFrac; m_bk.StopFrac = StopFrac;
		}

		private _Ps17Bar readBar(DateTime day, DateTime et, bool flat)
		{
			var b = new _Ps17Bar();
			b.Day = day; b.CloseEt = et.TimeOfDay; b.High = Bars.High[0]; b.Low = Bars.Low[0]; b.Close = Bars.Close[0];
			b.Rth = IsRthValueBarEt(et);   // spec 51 section 2: RTH by ET close time, never the session flag
			b.EntryOpen = entryOpen(); b.Blackout = EventBlackout; b.News = newsWindow();
			b.RollWindow = IsRollWindow(day) || rollOn(1);
			b.Flat = flat;
			DateTime gx = GlobexDate(Bars.Time[0]);
			int valueEnd = (int)RthValueEndEt(gx).TotalMinutes;
			b.HalfDay = RthEarlyCloseEt(gx).HasValue;
			// RTH 5-minute bars from closed Data1 bars by ET clock buckets (spec 51 section 2), start at or after 09:30 ET, close at or before the RTH value end
			m_five.OnBar(day, (int)et.TimeOfDay.TotalMinutes, b.High, b.Low, b.Close, (int)SessionClock.RthStart.TotalMinutes, valueEnd);
			if (m_five.Done)
			{
				b.FiveDone = true; b.FiveHigh = m_five.High; b.FiveLow = m_five.Low; b.FiveClose = m_five.Close;
				b.PrevFiveHigh = m_five.PrevHigh; b.PrevFiveLow = m_five.PrevLow;
				b.LastRth = m_five.EndMinute == valueEnd;
			}
			SessionStats s = Session;
			if (s != null)
			{
				if (s.rthOpen > 0) b.RthOpen = s.rthOpen;
				if (s.rthHigh > 0) b.SessHigh = s.rthHigh;
				if (s.rthLow > 0) b.SessLow = s.rthLow;
			}
			return b;
		}

		/// <summary>Section 3: the developing RTH range profile, closed Data1 bars with the 09:30 ET stamp (exclusive) &lt; time &lt;= this bar; null when missing or its
		/// coverage is below 0.95.</summary>
		private VpExtra rthProfile(_Ps17Bar b, out double coverage)
		{
			coverage = double.NaN;
			DateTime t1 = Bars.Time[0];
			DateTime t0 = t1 - (b.CloseEt - SessionClock.RthStart);   // the exchange-time stamp of 09:30 ET (same offset within the session)
			VpExtra e = null;
			try { e = RangeProfileAfter(1, t0, t1); } catch (Exception) { e = null; }
			RangeStats st = null;
			if (e != null) { try { st = RangeStatsOf(e); } catch (Exception) { st = null; } }
			if (st != null) coverage = st.coverage;
			if (e == null || !(e.poc > 0) || st == null || !(st.coverage >= _Ps17Rules.CoverageMin) || e.levels == null || e.levels.Count == 0) return null;
			return e;
		}

		/// <summary>Section 3: the dense 1-tick rows of a range profile (ProfileMath.ToDense on levels price / total, as the private denseOf).</summary>
		private bool denseRows(VpExtra e, out double[] p, out double[] v)
		{
			var prices = new List<double>(e.levels.Count);
			var vols = new List<double>(e.levels.Count);
			for (int i = 0; i < e.levels.Count; i++) { prices.Add(e.levels[i].price); vols.Add(e.levels[i].total); }
			return ProfileMath.ToDense(prices, vols, tickSize(), out p, out v);
		}

		/// <summary>Sections 3-4 steps 2-4: the shape test on the dense rows of the developing (NextDay: completed) RTH profile with this bar's close.</summary>
		private _Ps17Eval scanProfile(_Ps17Bar b)
		{
			double cov;
			VpExtra e = rthProfile(b, out cov);
			double[] p, v;
			if (e == null || !denseRows(e, out p, out v)) { _Ps17Eval f = _Ps17Eval.Fail("no-profile"); f.Coverage = cov; return f; }
			_Ps17Eval r = _Ps17Rules.Evaluate(p, v, ValueAreaPercent, b.RthOpen, b.Close);
			r.Coverage = cov;
			return r;
		}

		/// <summary>TargetMode DevVah (section 5): the developing RTH range profile VAH / VAL at this 5-minute bar (NaN when missing: no-target at an HL).</summary>
		private void readDevValue(_Ps17Bar b)
		{
			double cov;
			VpExtra e = rthProfile(b, out cov);
			if (e == null) return;
			if (e.vah > 0) b.DevVah = e.vah;
			if (e.val > 0) b.DevVal = e.val;
		}

		private int sizeFor(int side, double entry, double structural, double widened) { return proposeSize(side, entry, structural, widened); }

		/// <summary>Writes the setup's skip and journal lines and runs its cancels: every cancel drops the GX arm while flat (exitDisarm) and clears m_restQty.</summary>
		private void flushEvents(_Ps17Bar b)
		{
			string at = " at " + _Ps17Rules.Clock(b.CloseEt) + " ET";
			if (m_bk.DayLine != null)
			{
				if (journalOn()) trace(ETraceLevel.Journal, ID + " DAY " + m_bk.DayLine);
				m_bk.DayLine = null;
			}
			foreach (string e in m_bk.Events)
			{
				int k = e.IndexOf('|');
				logSkip(e.Substring(0, k), e.Substring(k + 1) + at);
			}
			m_bk.Events.Clear();
			if ((m_bk.Act & _Ps17Act.Disarm) != 0)
			{
				m_bk.Act &= ~_Ps17Act.Disarm;
				cancelEntry();
			}
			if ((m_bk.Act & (_Ps17Act.SetupNow | _Ps17Act.StoredNow)) != 0 && journalOn() && m_bk.LastEval != null)
			{
				_Ps17Eval v = m_bk.LastEval;
				trace(ETraceLevel.Journal, ID + " SETUP time(" + _Ps17Rules.Clock(b.CloseEt) + ") side(" + m_bk.Side + ") oldPeak(" + _Ps17Rules.Num(m_bk.OldPeak) + ") newPeak(" + _Ps17Rules.Num(m_bk.NewPeak)
					+ ") waist(" + _Ps17Rules.Num(m_bk.Waist) + ") delta(" + _Ps17Rules.Num(m_bk.Delta) + ") poc(" + _Ps17Rules.Num(m_bk.Poc) + ") rthOpen(" + _Ps17Rules.Num(b.RthOpen) + ") close("
					+ _Ps17Rules.Num(b.Close) + ") rows(" + v.Rows + ") cov(" + _Ps17Rules.Num(v.Coverage) + ")" + ((m_bk.Act & _Ps17Act.StoredNow) != 0 ? " nextDay(1)" : ""));
			}
			if ((m_bk.Act & _Ps17Act.TouchNow) != 0 && journalOn())
				trace(ETraceLevel.Journal, ID + " TOUCH time(" + _Ps17Rules.Clock(b.CloseEt) + ") " + (m_bk.Side > 0 ? "low(" + _Ps17Rules.Num(b.FiveLow) : "high(" + _Ps17Rules.Num(b.FiveHigh)) + ") waist(" + _Ps17Rules.Num(m_bk.Waist)
					+ ") delta(" + _Ps17Rules.Num(m_bk.Delta) + "): waiting up to " + HlBars + " RTH 5-minute bars for the HL");
			if ((m_bk.Act & _Ps17Act.HlNow) != 0 && journalOn())
				trace(ETraceLevel.Journal, ID + " HL time(" + _Ps17Rules.Clock(b.CloseEt) + ") entry(" + _Ps17Rules.Num(m_bk.StopPx) + ") stop(" + _Ps17Rules.Num(m_bk.Structural) + ") widenedStop(" + _Ps17Rules.Num(m_bk.Widened)
					+ ") target(" + _Ps17Rules.Num(m_bk.Target) + ") targetSrc(" + (m_bk.DevVahTarget ? (m_bk.Side > 0 ? "devVah" : "devVal") : (m_bk.Side > 0 ? "sessionHigh" : "sessionLow")) + ") bar(" + m_bk.FiveCount + ")");
			m_bk.Act &= ~(_Ps17Act.SetupNow | _Ps17Act.StoredNow | _Ps17Act.TouchNow | _Ps17Act.HlNow);
		}

		/// <summary>Section 10 check (i): the shape of the completed RTH profile on the session's last RTH value bar (Journal only).</summary>
		private void logRthShape(_Ps17Bar b)
		{
			double cov;
			VpExtra e = rthProfile(b, out cov);
			double[] p, v;
			string shape = e != null && denseRows(e, out p, out v) ? ProfileMath.ProfileShape(v, ValueAreaPercent).ToString() : "no-profile";
			trace(ETraceLevel.Journal, ID + " RTHSHAPE day(" + b.Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ") shape(" + shape + ") cov(" + _Ps17Rules.Num(cov) + ") halfDay(" + (b.HalfDay ? 1 : 0) + ")");
		}

		/// <summary>The one cancel helper (spec 51 section 5 cancel paths): exitDisarm() when GX is armed while flat; m_restQty cleared.</summary>
		private void cancelEntry()
		{
			if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
			m_restQty = 0;
		}

		/// <summary>(4) The entry Send for the working stop: exitPlan on the first send and again only when q != m_restQty || !GxArmed.</summary>
		private void sendEntry()
		{
			bool stop = (m_bk.Act & _Ps17Act.SendStop) != 0, plan = (m_bk.Act & _Ps17Act.Plan) != 0;
			m_bk.Act = _Ps17Act.None;
			if (!stop || m_bk.State != _Ps17Book.Working || !m_bk.Resting || StrategyInfo.MarketPosition != 0) return;
			int side = m_bk.Side;
			double entry = m_bk.StopPx;
			string name = side > 0 ? "PS17LE" : "PS17SE";
			m_q = m_bk.Q;
			if (plan || m_q != m_restQty || !GxArmed)
			{
				configureGx(entry, m_bk.Target);
				double gxStop = exitPlan(side > 0, entry, m_bk.Structural, m_q, market_(m_bk.Structural), name);
				if (double.IsNaN(gxStop))
				{
					logSkip("stop-beyond-entry", m_bk.Px() + " GX exitPlan rejected the plan: setup spent");
					m_bk.Abandon(); m_bk.Act = _Ps17Act.None;
					cancelEntry();
					return;
				}
				m_restQty = m_q;
			}
			if (side > 0) (entryOpen() ? m_le : null)?.Send(entry, m_q);
			else (entryOpen() ? m_se : null)?.Send(entry, m_q);
			if (plan && journalOn())
			{
				journalArm(name, entry, m_bk.Widened, m_bk.Target, null);
				trace(ETraceLevel.Journal, ID + " ARM " + name + " stop side(" + side + ") entry(" + _Ps17Rules.Num(entry) + ") stop(" + _Ps17Rules.Num(m_bk.Structural) + ") widenedStop("
					+ _Ps17Rules.Num(m_bk.Widened) + ") target(" + _Ps17Rules.Num(m_bk.Target) + ") qty(" + m_q + ")");
			}
		}

		private void configureGx(double plannedEntry, double target)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = ETargetMode.SingleTarget;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = -1;
			GxConfig.MaxHoldDays = 0;
			GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;
			GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;
			GxConfig.NewsExitMinutes = NewsExitMinutes;
		}

		private ExitMarket market_(double structural)
		{
			ExitMarket mkt = new ExitMarket();
			mkt.Tick = orderTick(); mkt.FloorTicks = m_floorTicks;   // rev 1.4 §4.14.2 item 1: MinMove / PriceScale
			try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			mkt.EntryStop = structural;
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);
			return mkt;
		}

		private void onFill(int pos)
		{
			m_inTrade = true;
			m_side = pos > 0 ? +1 : -1;
			m_bk.Filled();   // the setup is spent by the fill (one entry per trading day)
			m_restQty = 0;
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
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Ps17Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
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

		private void logCfg()
		{
			m_cfgLogged = true;
			ensureFloor();
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ") Variant(" + Variant + ") WaistTolFrac(" + _Ps17Rules.Num(WaistTolFrac) + ") HlBars(" + HlBars
				+ ") StopFrac(" + _Ps17Rules.Num(StopFrac) + ") TargetMode(" + TargetMode + ") Side(" + Side + ") shape(ProfileMath " + _Ps17Rules.Num(ProfileMath.SHAPE_DOUBLE_PEAK) + "/" + _Ps17Rules.Num(ProfileMath.SHAPE_DOUBLE_VALLEY)
				+ "/" + _Ps17Rules.Num(ProfileMath.SHAPE_DOUBLE_SEPARATION) + ") setupFrom(12:00 ET) waistSmooth(" + _Ps17Rules.SmoothRows + " rows) daily(Data" + AdvDataStream + " ADV20) newsExitMin("
				+ (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off") + ") cutOffMin(" + NoEntryMinutesBeforeFlat + ") sizing(" + SizingMode + " risk " + _Ps17Rules.Num(RiskPct) + ") family(" + PortfolioFamily + ")");
		}

		private double minutesToNews()
		{
			if (NewsExitMinutes <= 0) return double.NaN;
			try { var e = EventCalendar; return e != null ? e.MinutesTo(EEventTier.T1) : double.NaN; } catch (Exception) { return double.NaN; }
		}

		/// <summary>Prog 7.6: 0 < MinutesTo(T1) < NewsExitMinutes + bar minutes blocks new entries (PS-25:1069).</summary>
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
