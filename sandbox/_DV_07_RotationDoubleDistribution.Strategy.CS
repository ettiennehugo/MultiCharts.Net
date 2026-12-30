// ## 1. Identity
// Catalogue ID: DV-07
// ID mapping: DV-07 -> _DV_07_RotationDoubleDistribution.Strategy.CS (class _DV_07_RotationDoubleDistribution).
// Name: DV-07 rotation / double-distribution edge to centre (fade the outer HVN peaks of a multi-day double distribution back to the LVN waist)
// Header version: 2
// Rules version: specs/strategies/53-dv-07-double-distribution-edge-to-centre.md Rev 1.2 (locked 2026-12-29). Full-spec rebuild in place of the sandbox port.
// Study class: _DV_07_RotationDoubleDistribution
// File: sandbox/_DV_07_RotationDoubleDistribution.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/53-dv-07-double-distribution-edge-to-centre.md Rev 1.2 (catalogue DV-07; Trader Dale double distribution and rotation videos; catalogue sections 2.1-2.3).
// Taken from the source: a CompositeSessions (5) completed non-partial Own RTH composite, roll-free; its two HVNs with the largest peakVol and a smoothed valley between
// them <= ValleyFrac (0.30) x the smaller peakVol; the RTH open strictly between the two peaks (BalanceMode OpenInside); resting limits at the upper peak (short) and
// the lower peak (long) from the 09:45 ET first send to the entry cut-off, first touch only, one order per bar (the level nearer the close; equal distance: the level on
// the RTH open's side), one entry per trading day; the stop StopAtrFrac (0.15) x ATR20d beyond the peak (cost-floored); the target the waist (the lowest smoothed
// composite row between the peaks); flat by 15:55 ET; no trailing; the long mirror.
// Research assumption: none beyond the locked spec. The port's Gate / ExitMode inputs, entryGateNeeds, hostGate, entryCutoff(), honorExit(), sandboxBook() / m_resting,
// sized(), widen() and rollSkip() are replaced by this rebuild; the file and class name are kept (spec 53 section 14 item 10).
//
// ## 3. Hypothesis
// Mechanism: inside a multi-day balance with two distributions, responsive traders sell the upper HVN and buy the lower HVN, and price rotates back toward the LVN waist.
// Link: specs/strategies/53-dv-07-double-distribution-edge-to-centre.md section 1. Test: K-FL, K-DR. Kill: standard. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: on the first RTH value bar of the trading day (ET close 09:31), flat, not a roll-window day: the last CompositeSessions completed Own RTH profiles must all be
// non-partial (else warmup), Composite(1, CompositeSessions) must exist (no-composite) and not cross a roll splice (composite-crosses-roll), ATR20d must be warm (warmup).
// The two composite HVNs with the largest peakVol (ties: the wider node, then the lower one) form the pair; the minimum 3-row smoothed dense row strictly between their
// peaks must be <= ValleyFrac x the smaller peakVol (equality qualifies), else no-double. upper = the upper peak (short level), lower = the lower peak (long level),
// waist = the valley row's price (ties: nearest the peaks' midpoint, then the lower row). Balance (OpenInside): lower < RTH open < upper, else not-balanced.
// Entry: limit DV07SE at upper / DV07LE at lower. At the close of the first RTH value bar at or after 09:45 ET a level is spent crossed-before-window when any RTH value bar
// from 09:31 through that bar traded through it or the close is not on the approach side; after the check a touch on that bar spends it (touch-unfilled). From then on
// the first RTH touch spends a level, filled or not, sent or not, paused or not. Each bar sends at most one limit: the level nearer the close; on equal distance the
// level on the RTH open's side of the peaks' midpoint (open above: upper / short; below or exactly at it: lower / long).
// Management: none by the host. GX holds the stop, the single target and the flat-by exit; no break-even, no trail, no adds.
// Exit: GX stop DV07LS / DV07SS, target DV07LT / DV07ST at the waist, flat by 15:55 ET (DV07LX / DV07SX); a news exit when NewsExitMinutes > 0.
// The host sends no exit order of its own; exitPlan is called in the same CalcBar as the entry Send whenever the side changed, q changed or GX is not armed.
//
// ## 5. Timing
// Signal evaluated: closed bars only. CalcBar returns unless Bars.Status is EBarState.Close. The levels are fixed once per session on the first RTH value bar; the
// first-send check, touches, fills and resends run on closed Data1 RTH value bars.
// Order sent: limit DV07LE / DV07SE at the level, re-sent on every qualifying closed Data1 bar.
// Can fill: the next Data1 bar while the order rests. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: no. One entry per trading day; each level gives one first touch. A fill drops the other level (attempt-used).
// Same session after a stop: no.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; @NQ as replication; 6E later with its own RTH clock. Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, ATR20d, AdvDataStream).
// Data1: @ES 1-minute, dxFeed continuous unadjusted, 24h Globex template, Build Volume On = Trade Volume (the base class refuses a futures stream on Tick Count with an Error
// and an exception at StartCalc). Tests use data through 2024-12-31 only; Data1 and Data2 start 2023-11-01 or earlier so every 2024 session is warm.
// Data2: @ES 1-day, same symbol, Trade Volume: M-DAILY ATR20d (DailyConfig.dataStream = 2, atrLength = 20, atrRestartOnRoll = false) and the ThreeCap ADV20 (the research
// chart sets AdvDataStream = 2; the input default stays 0 = not set).
// Further series: none.
// Warmup: CompositeSessions completed non-partial Own RTH profiles and 20 daily bars for ATR20d.
//
// ## 9. Entry and filters
// All of these must be true: a live level that passed this session's first-send check and was not touched since, flat, an RTH value bar with ET close at or after 09:45 ET
// and entryOpen() true, no EventBlackout, not inside the NewsExitMinutes window, the level chosen for this bar (nearer the close, tie on the open's side) and a sizer q >= 1.
// Skip when: warmup, no-composite, composite-crosses-roll, no-double, not-balanced, open-beyond-level, stop-beyond-entry, no-target, side-off, crossed-before-window,
// touch-unfilled, size-0, event-blackout, news, entry-cutoff, roll-window, attempt-used, position-open, plan-rejected (rate-limited Info lines through logSkip; lines after
// the arm carry risk$/ct, and risk$ once q is known).
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it (catalogue 2.1,
// early closes included); there a pending limit is cancelled and both live levels are spent (entry-cutoff). There is no next-session resend.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, plannedEntry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview section 7.8.1), or FixedContracts in the
// mechanics mode. Planned entry = the level. q is recomputed on each send. Every entry order sends q; GX plans q lots.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a rate-limited
// size-0 line naming risk$ per contract (the level is kept and retried), never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: DV07LE / DV07SE (limit at the level), Contracts.UserSpecified with q in Send; at most one entry order per bar.
// Exit orders: GX only (prefix DV07): DV07LS / DV07SS stop, DV07LT / DV07ST target, DV07LX / DV07SX market exits (DV07LT1 / ST1 and DV07LF / SF are created by createGxOrders and
// unused with SingleTarget).
// Fill assumption: a limit rests until filled; the research rules count a touch of the level as the first touch (spec 53 section 14 item 4). IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor (@ES 14 ticks) widens a stop that is closer. Not yet verified on this file.
//
// ## 12. Trade management
// While open: exitBar on every closed Data1 bar (GxMinutesToNews = minutesToNews() first). No break-even, no trail, no partial, no adds.
//
// ## 13. Exits
// Hard stop: upper + StopAtrFrac x ATR20d (long: lower - StopAtrFrac x ATR20d), ATR20d read at the arm and frozen, widened to m_floorTicks ticks from the level when closer.
// Both stops must be at least 1 tick beyond the planned entry before proposeSize (stop-beyond-entry). GX EntryProvided.
// Target: the waist, frozen at the arm; it must be at least 1 tick inside the level (no-target). GX SingleTarget, FinalTargetUnit Points, FinalTargetValue = |level - waist|.
// Time exit: flat by 15:55 ET (GxConfig.SessionExit = FlatBy, FlatByHHMM = -1, early close RTH close - 5 min). No overnight hold. TimeStopBars / TimeStopMinutes / MaxHoldDays 0.
// Invalidation: before the fill: the first touch, crossed-before-window, the entry cut-off, the other level's fill, the day reset and rollResetOn(1). None after the fill.
//
// ## 14. Regimes
// Suitable: multi-day balance with two distributions where the session opens between the peaks.
// Unsuitable: balance breaks (PS-01 territory), roll-window days, tier-1 news windows.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "DV").
// Engines enabled: F-COMP (DevelopingSource Own, OwnProfileWindow Rth, OwnCompletedProfiles / Composite(1, CompositeSessions), crossesRoll), F-HVN (comp.hvns), F-SESS
// (Session.rthOpen, tradingDayKey, IsRollWindow, rollOn, rollResetOn), M-DAILY (NeedsDaily, DailyConfig.dataStream 2, atrLength 20, atrRestartOnRoll false), M-EVENT (T1 -2/+10),
// M-INSTR (cost floor), embedded GX. ProfileMath.ToDense for the dense composite rows; ProfileMath.IsBalanced only with BalanceMode = VaOverlap.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10
// (no flatten). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: the composite merges completed RTH profiles only (never the developing session); the levels are fixed on the first RTH value bar and orders go out from a closed
// Data1 bar for a later bar.
// Repaint: Not applicable (closed bars only).
// Survivorship: Not applicable
// Rolls: no levels on a roll-window day (IsRollWindow(day) || rollOn(1)); a composite across a splice gives composite-crosses-roll; rollResetOn(1) clears both levels and any
// pending limit on every closed Data1 bar, before any early return.
// Data quality: half days are partial profiles; a composite needs CompositeSessions non-partial profiles (warmup otherwise).
// Other: the first-send check also judges the check bar's own range: a trade through the level on that bar spends it (crossed-before-window); once the check passes, a touch on
// that bar that only reaches the level spends it (touch-unfilled) before any sizing or send. A working limit whose price was reached on a flat bar is judged after exitBar()
// (a same-bar fill and exit uses the day's entry).
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
//
// Input: Side
// Purpose: direction filter (spec 53 section 4 step 8, section 14 item 9).
// Default: Both
// Units: none (typed nested enum ESide)
// Range: Both, LongOnly, ShortOnly. Any other value logs an Error and throws ArgumentException.
// Effect: a level on a blocked side is skipped side-off at the arm and spent; the other side trades normally.
// Interactions: the one-order-per-bar choice only sees live levels, so a blocked side never competes.
// Fixed or research-tuned: fixed
//
// Input: BalanceMode
// Purpose: the balance gate (spec 53 section 4 step 3, section 14 item 3).
// Default: OpenInside
// Units: none (typed nested enum EDv07Balance)
// Range: OpenInside, VaOverlap, Off. Any other value logs an Error and throws ArgumentException.
// Effect: OpenInside needs lower < RTH open < upper (strict) or both levels are dropped (not-balanced); VaOverlap also needs every consecutive pair of the composite
// sessions' value areas to overlap by >= BalanceOverlap of the narrower one (ProfileMath.IsBalanced); Off has no balance test and drops only a side whose RTH open is
// already at or beyond its level (open-beyond-level).
// Interactions: BalanceOverlap (VaOverlap only); the equal-distance tie-break also reads the RTH open.
// Fixed or research-tuned: fixed (VaOverlap and Off are registered alternatives)
//
// Input: CompositeSessions
// Purpose: the composite length (spec 53 section 3, section 4 step 2, section 14 item 2).
// Default: 5
// Units: completed non-partial Own RTH sessions
// Range: 3 to 10. Outside the range logs an Error and throws ArgumentException.
// Effect: Composite(1, CompositeSessions) merges the last CompositeSessions completed Own RTH profiles; fewer non-partial ones log warmup for the day.
// Interactions: a composite across a roll splice gives no levels until CompositeSessions post-roll sessions exist.
// Fixed or research-tuned: research-tuned (sweep axis {3, 5})
//
// Input: ValleyFrac
// Purpose: the double-distribution valley depth (spec 53 section 4 step 2, section 14 item 2).
// Default: 0.30
// Units: fraction of the smaller HVN peakVol (smoothed rows)
// Range: greater than 0 and at most 1. Outside the range logs an Error and throws ArgumentException.
// Effect: the minimum 3-row smoothed composite row strictly between the two peaks must be <= ValleyFrac x min(lower.peakVol, upper.peakVol); equality qualifies; else no-double.
// Interactions: CompositeSessions.
// Fixed or research-tuned: fixed
//
// Input: BalanceOverlap
// Purpose: the value-area overlap of BalanceMode = VaOverlap (spec 53 section 3, section 4 step 3).
// Default: 0.5
// Units: fraction of the narrower value area
// Range: 0 to 1. Outside the range logs an Error and throws ArgumentException.
// Effect: with BalanceMode = VaOverlap every consecutive pair of the composite sessions' value areas must overlap by at least this fraction. Ignored by OpenInside and Off.
// Interactions: BalanceMode.
// Fixed or research-tuned: fixed
//
// Input: StopAtrFrac
// Purpose: the stop distance beyond the peak (spec 53 section 5, section 14 item 5).
// Default: 0.15
// Units: multiple of ATR20d (M-DAILY Wilder ATR, length 20, carried over rolls)
// Range: greater than 0 and at most 1. Outside the range logs an Error and throws ArgumentException.
// Effect: structural stop = level +/- StopAtrFrac x ATR20d, widened to the cost floor from the level when closer; both must be at least 1 tick beyond the planned entry.
// Interactions: the cost floor (optionalCostFloor); the reward / risk against the waist target.
// Fixed or research-tuned: research-tuned (sweep axis {0.10, 0.15})
//
// Input: NewsExitMinutes
// Purpose: pre-release exit and entry window (Prog 7.6).
// Default: 0 (off)
// Units: minutes
// Range: 0 to 120. Outside the range logs an Error and throws ArgumentException.
// Effect: when > 0, no limit is sent (news, the level is kept) while 0 < minutes to the next tier-1 release < NewsExitMinutes + Data1 bar minutes, and GX exits NewsExitMinutes
// before the release. A touch during the pause still spends the level.
// Interactions: the tier-1 EventBlackout (-2/+10 minutes).
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: no new entry in the last N minutes before the date-aware flat-by cutoff (catalogue 2.1: no new entries after 15:30; flat by 15:55).
// Default: 25 minutes (owner 2026-11-22 22:50 CT).
// Units: minutes
// Range: 0 or more. Below 0 logs an Error and throws ArgumentException. 0 disables the window (the flat-by cutoff itself still blocks).
// Effect: an entry order is not sent when its fill bar (the next bar) would end at or after the cutoff minus N minutes. An early close moves it (ES 13:10 ET flat: none from 12:45 ET).
// There a pending limit is cancelled and both live levels are spent (entry-cutoff).
// Interactions: the flat-by cutoff (FlatBy, early-close aware).
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview section 7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset.
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1; AdvDataStream 0 or a 1-day Data
// index (2 on the research chart).
// Effect: sets the entry size. ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT); a 1-lot q with a scale exit follows SingleLotMode.
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-12-29. No result for this file has been read.
// catalogue-default: judge this file by its catalogue kill (standard), catalogue section 2.3 and the A2 generic kill. The stricter stated rule decides. This
// header does not change the catalogue.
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
// Uncertainty: no run yet; synthetic replay about 0.7-2.2 fills per month (spec 53 section 1); the holdout still sealed.
// No automatic retune. No autonomous live trading. A later parameter change is a new set, written offline.
//
// ## 21. Log diagnostics
// journalArm name: DV07LE / DV07SE, when a side's limit is first sent (and again after a side switch).
// logSignal tag: DV-07
// Skip / flatten lines: DV-07 SKIP reason(...) lines at Info, rate-limited per reason per trading day (risk$/ct once a stop exists); DV-07 CFG (Info), DV-07 LEVELS, DV-07 ARM,
// DV-07 SEND (on a side or q change, tie(1) on an equal-distance send), DV-07 FILL-EXIT and DV-07 EXIT at Journal.
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the skip lines). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together, also
// rename the internal _Dv07Rules, _Dv07Double, _Dv07Bar, _Dv07Act, _Dv07Balance and _Dv07Book.
// The pure rules (_Dv07Rules) and the setup state machine (_Dv07Book) compile off-MC under DV07_OFFMC for tests/Dv07Tests; the strategy class is behind #if !DV07_OFFMC.
// No sandbox file derives from this class.
// IOG is disabled.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>DV-07 rules that do not touch MultiCharts (spec 53 sections 3, 4, 5, 5a, 8). tests/Dv07Tests compiles this file with DV07_OFFMC.</summary>
	internal static class _Dv07Rules
	{
		public const int SmoothRows = 3;                                  // the waist smoothing (the engine's node smoothing length)
		public static readonly TimeSpan FirstSend = new TimeSpan(9, 45, 0);
		private const double Eps = 1e-9;

		public static string Num(double v) { return double.IsNaN(v) ? "NaN" : v.ToString("0.00##", CultureInfo.InvariantCulture); }
		public static string Clock(TimeSpan t) { return t.ToString(@"hh\:mm", CultureInfo.InvariantCulture); }

		/// <summary>Section 4 step 2: the day's context skip, or null. Fewer than n non-partial completed profiles or ATR20d not warm -> warmup; no composite ->
		/// no-composite; a composite across a roll splice -> composite-crosses-roll.</summary>
		public static string ContextKey(int completedNonPartial, int sessions, bool hasComposite, bool crossesRoll, double atr20d)
		{
			if (completedNonPartial < sessions) return "warmup";
			if (!hasComposite) return "no-composite";
			if (crossesRoll) return "composite-crosses-roll";
			if (double.IsNaN(atr20d) || !(atr20d > 0)) return "warmup";
			return null;
		}

		/// <summary>Section 4 step 2: the two HVNs with the largest peakVol (ties: the wider node, then the lower peak). lower / upper index by peak price.
		/// False when fewer than 2 nodes or both peaks are at the same price.</summary>
		public static bool PickPair(double[] peak, double[] peakVol, double[] low, double[] high, out int lower, out int upper)
		{
			lower = upper = -1;
			if (peak == null || peakVol == null || low == null || high == null) return false;
			int n = peak.Length;
			if (n < 2 || peakVol.Length != n || low.Length != n || high.Length != n) return false;
			int a = -1, b = -1;
			for (int i = 0; i < n; i++)
			{
				if (a < 0 || better(i, a, peak, peakVol, low, high)) { b = a; a = i; }
				else if (b < 0 || better(i, b, peak, peakVol, low, high)) b = i;
			}
			if (a < 0 || b < 0 || Math.Abs(peak[a] - peak[b]) < Eps) return false;
			if (peak[a] < peak[b]) { lower = a; upper = b; } else { lower = b; upper = a; }
			return true;
		}

		private static bool better(int i, int j, double[] peak, double[] vol, double[] low, double[] high)
		{
			if (vol[i] > vol[j] + Eps) return true;
			if (vol[i] < vol[j] - Eps) return false;
			double wi = high[i] - low[i], wj = high[j] - low[j];
			if (wi > wj + Eps) return true;
			if (wi < wj - Eps) return false;
			return peak[i] < peak[j];
		}

		/// <summary>Section 3: the private 3-row centred mean (edges average the rows that exist, as the engine's node smoothing).</summary>
		public static double[] Smooth(double[] v)
		{
			if (v == null) return new double[0];
			int half = SmoothRows / 2;
			var d = new double[v.Length];
			for (int i = 0; i < v.Length; i++)
			{
				int a = Math.Max(0, i - half), b = Math.Min(v.Length - 1, i + half);
				double s = 0;
				for (int k = a; k <= b; k++) s += v[k];
				d[i] = s / (b - a + 1);
			}
			return d;
		}

		/// <summary>Section 3: the valley = the minimum smoothed row strictly between the two peaks; the waist = that row's price (ties: nearest the peaks' midpoint,
		/// then the lower row). False when no row lies strictly between.</summary>
		public static bool Valley(double[] prices, double[] smoothed, double lowerPeak, double upperPeak, out double valley, out double waist)
		{
			valley = double.NaN; waist = double.NaN;
			if (prices == null || smoothed == null || prices.Length != smoothed.Length) return false;
			double mid = (lowerPeak + upperPeak) / 2;
			int best = -1;
			for (int i = 0; i < prices.Length; i++)
			{
				if (!(prices[i] > lowerPeak + Eps && prices[i] < upperPeak - Eps)) continue;
				if (best < 0 || smoothed[i] < smoothed[best] - Eps) { best = i; continue; }
				if (smoothed[i] > smoothed[best] + Eps) continue;
				double di = Math.Abs(prices[i] - mid), db = Math.Abs(prices[best] - mid);
				if (di < db - Eps || (Math.Abs(di - db) <= Eps && prices[i] < prices[best])) best = i;
			}
			if (best < 0) return false;
			valley = smoothed[best]; waist = prices[best];
			return true;
		}

		/// <summary>Section 4 step 2: the valley qualifies when it is <= frac x the smaller peakVol (equality qualifies).</summary>
		public static bool ValleyOk(double valley, double lowerVol, double upperVol, double frac)
		{
			return !double.IsNaN(valley) && valley <= frac * Math.Min(lowerVol, upperVol) + Eps;
		}

		/// <summary>Section 3 / section 4 step 2 in one call: the HVN pair, the smoothed valley and the waist from the composite's HVNs and its dense rows.
		/// Returns false with the no-double detail in why.</summary>
		public static bool FindDouble(double[] peak, double[] peakVol, double[] low, double[] high, double[] densePrices, double[] denseVols, double valleyFrac, out _Dv07Double d, out string why)
		{
			d = new _Dv07Double();
			d.Hvns = peak == null ? 0 : peak.Length;
			int lo, up;
			if (!PickPair(peak, peakVol, low, high, out lo, out up)) { why = "hvns(" + d.Hvns + "): fewer than 2 HVNs with distinct peaks"; return false; }
			d.Lower = peak[lo]; d.Upper = peak[up]; d.LowerVol = peakVol[lo]; d.UpperVol = peakVol[up];
			double valley, waist;
			if (!Valley(densePrices, Smooth(denseVols), d.Lower, d.Upper, out valley, out waist)) { why = "lower(" + Num(d.Lower) + ") upper(" + Num(d.Upper) + "): no composite row between the peaks"; return false; }
			d.Valley = valley; d.Waist = waist;
			if (!ValleyOk(valley, d.LowerVol, d.UpperVol, valleyFrac))
			{
				why = "lower(" + Num(d.Lower) + ") upper(" + Num(d.Upper) + ") valley(" + Num(valley) + ") > ValleyFrac(" + Num(valleyFrac) + ") x min(lowerVol " + Num(d.LowerVol) + ", upperVol " + Num(d.UpperVol) + ")";
				return false;
			}
			why = null;
			return true;
		}

		/// <summary>Section 4 step 3 (OpenInside): the RTH open strictly between the two peaks.</summary>
		public static bool OpenInside(double lower, double upper, double rthOpen) { return rthOpen > lower && rthOpen < upper; }

		/// <summary>Section 4 step 3 (Off): the RTH open is at or beyond a side's level (long: open <= lower; short: open >= upper).</summary>
		public static bool OpenBeyond(int side, double level, double rthOpen) { return side > 0 ? rthOpen <= level : rthOpen >= level; }

		/// <summary>A touch: long Low <= level, short High >= level.</summary>
		public static bool Touched(int side, double high, double low, double level) { return side > 0 ? low <= level : side < 0 && high >= level; }

		/// <summary>A trade through the level (a crossing): long Low < level, short High > level. An exact touch is not a crossing.</summary>
		public static bool Through(int side, double high, double low, double level) { return side > 0 ? low < level : side < 0 && high > level; }

		/// <summary>Section 4 first send (b): the close is on the approach side (long Close > lower, short Close < upper).</summary>
		public static bool ApproachOk(int side, double close, double level) { return side > 0 ? close > level : side < 0 && close < level; }

		/// <summary>Section 4 first send: passes when no RTH value bar from 09:31 traded through the level (this bar included) and the close is on the approach side.</summary>
		public static bool FirstSendOk(int side, bool crossedBefore, double high, double low, double close, double level)
		{
			return !crossedBefore && !Through(side, high, low, level) && ApproachOk(side, close, level);
		}

		/// <summary>Section 4 step 6: the side to send this bar (+1 lower / long, -1 upper / short, 0 none). Both live: the level nearer the close; equal distance:
		/// the RTH open's side of the peaks' midpoint (above: upper; below or exactly at it: lower).</summary>
		public static int PickSend(bool lowerLive, bool upperLive, double lower, double upper, double close, double rthOpen, out bool tie)
		{
			tie = false;
			if (lowerLive && !upperLive) return +1;
			if (upperLive && !lowerLive) return -1;
			if (!lowerLive) return 0;
			double dl = Math.Abs(close - lower), du = Math.Abs(upper - close);
			if (dl < du - Eps) return +1;
			if (du < dl - Eps) return -1;
			tie = true;
			return rthOpen > (lower + upper) / 2 ? -1 : +1;
		}

		/// <summary>Section 5: structural stop = level -/+ StopAtrFrac x ATR20d (long below, short above).</summary>
		public static double StructuralStop(int side, double level, double stopAtrFrac, double atr20d) { return level - side * stopAtrFrac * atr20d; }

		/// <summary>Section 5: the stop moved out to floorDist from the level when it is closer.</summary>
		public static double Widen(int side, double level, double stop, double floorDist)
		{
			double lim = level - side * Math.Max(0, floorDist);
			return side > 0 ? Math.Min(stop, lim) : Math.Max(stop, lim);
		}

		/// <summary>Section 4 step 4: the stop is at least 1 tick beyond the planned entry (long below, short above).</summary>
		public static bool StopOk(int side, double plannedEntry, double stop, double tick)
		{
			if (double.IsNaN(stop) || double.IsNaN(plannedEntry)) return false;
			double tol = 1e-6 * tick;   // GX spec rev 1.4 §4.14.4 item 4: tick-relative, exact on grid prices for any tick size
			return side > 0 ? stop <= plannedEntry - tick + tol : side < 0 && stop >= plannedEntry + tick - tol;
		}

		/// <summary>Section 4 step 4: the waist target is at least 1 tick inside the level (long above, short below).</summary>
		public static bool TargetOk(int side, double target, double plannedEntry, double tick)
		{
			if (double.IsNaN(target) || double.IsNaN(plannedEntry)) return false;
			return side > 0 ? target >= plannedEntry + tick - Eps : side < 0 && target <= plannedEntry - tick + Eps;
		}

		/// <summary>risk$ per contract for the skip lines.</summary>
		public static double RiskPerContract(double entry, double stop, double bpv)
		{
			return double.IsNaN(entry) || double.IsNaN(stop) ? double.NaN : Math.Abs(entry - stop) * bpv;
		}

		/// <summary>Whole ticks between two prices (the ARM line's rewardTicks / riskTicks).</summary>
		public static double Ticks(double a, double b, double tick) { return tick > 0 && !double.IsNaN(a) && !double.IsNaN(b) ? Math.Round(Math.Abs(a - b) / tick, 2) : double.NaN; }

		/// <summary>Section 8.1 input validation. Returns the problems, empty when valid.</summary>
		public static List<string> InputProblems(int compositeSessions, double valleyFrac, double balanceOverlap, double stopAtrFrac, int newsExit, int noEntry)
		{
			var bad = new List<string>();
			if (compositeSessions < 3 || compositeSessions > 10) bad.Add("CompositeSessions " + compositeSessions + " must be 3 to 10");
			if (!(valleyFrac > 0 && valleyFrac <= 1)) bad.Add("ValleyFrac " + Num(valleyFrac) + " must be > 0 and <= 1");
			if (!(balanceOverlap >= 0 && balanceOverlap <= 1)) bad.Add("BalanceOverlap " + Num(balanceOverlap) + " must be 0 to 1");
			if (!(stopAtrFrac > 0 && stopAtrFrac <= 1)) bad.Add("StopAtrFrac " + Num(stopAtrFrac) + " must be > 0 and <= 1");
			if (newsExit < 0 || newsExit > 120) bad.Add("NewsExitMinutes " + newsExit + " must be 0 to 120");
			if (noEntry < 0) bad.Add("NoEntryMinutesBeforeFlat " + noEntry + " must be >= 0");
			return bad;
		}
	}

	/// <summary>The day's double distribution (section 4 step 2).</summary>
	internal sealed class _Dv07Double
	{
		public int Hvns;
		public double Lower = double.NaN, Upper = double.NaN, LowerVol = double.NaN, UpperVol = double.NaN, Valley = double.NaN, Waist = double.NaN;
	}

	/// <summary>The balance gate the book applies (the strategy maps its nested EDv07Balance input onto it).</summary>
	internal enum _Dv07Balance { OpenInside, VaOverlap, Off }

	/// <summary>One closed Data1 bar as the DV-07 setup sees it.</summary>
	internal sealed class _Dv07Bar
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
	}

	/// <summary>What the strategy must do after one step of the setup.</summary>
	[Flags]
	internal enum _Dv07Act { None = 0, SendLimit = 1, Disarm = 2, Plan = 4, Tie = 8 }

	/// <summary>DV-07 setup state machine (spec 53 sections 4, 5, 5a, 7): the day reset, the two session-scoped levels, the balance gate, the arm, the first-send
	/// check, the first-touch spend, one order per bar with the equal-distance tie-break, pauses, the cut-off and the pending-limit lifecycle. The strategy feeds
	/// it closed Data1 bars and executes its actions; tests/Dv07Tests drives it directly.</summary>
	internal sealed class _Dv07Book
	{
		// configuration (synced by the strategy each bar)
		public bool LongAllowed = true, ShortAllowed = true;
		public _Dv07Balance Balance = _Dv07Balance.OpenInside;
		public double StopAtrFrac = 0.15, Tick = 0.25, Bpv = 50;
		public int FloorTicks;

		// the trading day
		public DateTime Day = DateTime.MinValue;
		public bool Formed;           // this day's first RTH value bar has been evaluated (levels formed or skipped)
		public bool Checked;          // this session's first-send check has run
		public bool AttemptUsed;      // the day's one entry is used (a fill)

		// the levels (frozen at the arm); NaN = not live
		public double Upper = double.NaN, Lower = double.NaN, Waist = double.NaN, RthOpen = double.NaN, Atr = double.NaN;
		public double StructU = double.NaN, WideU = double.NaN, StructL = double.NaN, WideL = double.NaN;
		public bool CrossU, CrossL;   // an RTH value bar from 09:31 traded through the level before the first-send check

		// the pending limit
		public int WorkSide;          // the side whose limit was sent on the last step (it rests during the next bar); 0 = none
		public int PlanSide;          // the side GX was last planned for (0 after a cancel)
		public int Q;
		public string Paused;         // the pause reason already logged for the current pause
		public int TieSends;          // equal-distance tie-break sends this run (section 10 count)

		public readonly List<string> Events = new List<string>();   // "key|detail"
		public _Dv07Act Act;

		public bool UpperLive { get { return !double.IsNaN(Upper); } }
		public bool LowerLive { get { return !double.IsNaN(Lower); } }
		public bool AnyLive { get { return UpperLive || LowerLive; } }
		public double LevelOf(int side) { return side > 0 ? Lower : Upper; }
		public double StructOf(int side) { return side > 0 ? StructL : StructU; }
		public double WideOf(int side) { return side > 0 ? WideL : WideU; }
		/// <summary>The side's waist target on the tick grid, away from the level (GX spec rev 1.4 §4.14.4 step 5).</summary>
		public double TargetOf(int side) { return TickGrid.Round(EPriceRole.Target, side > 0, Waist, Tick); }
		public bool LiveOf(int side) { return side > 0 ? LowerLive : UpperLive; }

		public void ResetRun()
		{
			clearLevels(); Day = DateTime.MinValue; Formed = Checked = AttemptUsed = false; PlanSide = 0; TieSends = 0;
			Events.Clear(); Act = _Dv07Act.None;
		}

		private void clearLevels()
		{
			Upper = Lower = Waist = RthOpen = Atr = double.NaN;
			StructU = WideU = StructL = WideL = double.NaN;
			CrossU = CrossL = false; WorkSide = 0; Q = 0; Paused = null;
		}

		private void ev(string key, string detail) { Events.Add(key + "|" + detail); }
		private bool sideOff(int side) { return side > 0 ? !LongAllowed : !ShortAllowed; }

		/// <summary>One side's prices, with risk$/ct (and risk$ for q) once the stop is known (owner 2026-12-02 skip-line rule).</summary>
		public string Px(int side)
		{
			double level = LevelOf(side), wide = WideOf(side);
			string s = "side(" + side + ") level(" + _Dv07Rules.Num(level) + ")";
			if (!double.IsNaN(wide) || !double.IsNaN(StructOf(side))) s += " stop(" + _Dv07Rules.Num(StructOf(side)) + ") widenedStop(" + _Dv07Rules.Num(wide) + ") target(" + _Dv07Rules.Num(TargetOf(side)) + ")";
			s += ((!(double.IsNaN(wide) || double.IsInfinity(wide)) && side * (level - wide) > 0) ? " risk$/ct(" + _Dv07Rules.Num(Math.Abs(level - wide) * Bpv) + ")" : (!(double.IsNaN(StructOf(side)) || double.IsInfinity(StructOf(side))) && side * (level - StructOf(side)) > 0) ? " risk$/ct(" + _Dv07Rules.Num(Math.Abs(level - StructOf(side)) * Bpv) + ")" : (double.IsNaN(wide) || double.IsInfinity(wide)) && (double.IsNaN(StructOf(side)) || double.IsInfinity(StructOf(side))) ? " risk$/ct(n/a: no stop)" : " risk$/ct(n/a: stop on the wrong side of the entry)");
			double r = _Dv07Rules.RiskPerContract(level, wide, Bpv);
			if (Q > 0 && side == WorkSide && ((!(double.IsNaN(wide) || double.IsInfinity(wide)) && side * (level - wide) > 0) || (!(double.IsNaN(StructOf(side)) || double.IsInfinity(StructOf(side))) && side * (level - StructOf(side)) > 0)) && !double.IsNaN(r)) s += " q(" + Q + ") risk$(" + _Dv07Rules.Num(r * Q) + ")";
			return s;
		}

		/// <summary>Spends (or drops) one side's level; a limit working on that side is cancelled by the caller's Disarm check.</summary>
		private void spend(int side, string key, string detail)
		{
			if (!LiveOf(side)) return;
			ev(key, Px(side) + " " + detail);
			if (side > 0) { Lower = StructL = WideL = double.NaN; CrossL = false; }
			else { Upper = StructU = WideU = double.NaN; CrossU = false; }
			if (!AnyLive) { Waist = RthOpen = Atr = double.NaN; }
		}

		private void spendAll(string key, string detail) { spend(-1, key, detail); spend(+1, key, detail); }

		/// <summary>Intra-bar steps (00) and (0): rollResetOn(1) cancels a pending limit and clears both levels (roll-window); the first bar of a new trading day
		/// cancels a pending limit and clears both levels and the attempt flag.</summary>
		public void Begin(DateTime day, bool rollReset)
		{
			Events.Clear(); Act = _Dv07Act.None;
			if (rollReset && AnyLive)
			{
				if (WorkSide != 0) Act |= _Dv07Act.Disarm;
				spendAll("roll-window", "rollResetOn(1): level cleared" + (WorkSide != 0 ? ", pending limit cancelled" : ""));
				clearLevels(); PlanSide = 0;
			}
			if (day != Day)
			{
				if (WorkSide != 0) Act |= _Dv07Act.Disarm;
				clearLevels(); PlanSide = 0;
				Day = day; Formed = Checked = AttemptUsed = false;
			}
		}

		/// <summary>The limit filled: the day's entry is used and the other level is dropped (attempt-used).</summary>
		public void Filled() { useEntry("the other level filled today: dropped"); }

		/// <summary>The limit filled and GX closed the trade on the same bar (gxNoteEmbeddedFillStop): the entry stays used, never resend.</summary>
		public void FillAndExit() { useEntry("the entry filled and GX closed the trade on the same bar: dropped"); }

		private void useEntry(string detail)
		{
			int filled = WorkSide;
			AttemptUsed = true; WorkSide = 0; PlanSide = 0;
			if (filled != 0) spend(-filled, "attempt-used", detail);
			clearLevels();
		}

		/// <summary>True when the limit working during this bar reached its price on a flat bar: its outcome is judged after exitBar().</summary>
		public bool WorkingReached(_Dv07Bar b)
		{
			return WorkSide != 0 && LiveOf(WorkSide) && _Dv07Rules.Touched(WorkSide, b.High, b.Low, LevelOf(WorkSide));
		}

		/// <summary>True on the day's first RTH value bar before it is evaluated (section 4 step 2).</summary>
		public bool NeedsLevels(_Dv07Bar b) { return b.Rth && !Formed; }

		/// <summary>The day's first RTH value bar gives no levels (roll-window, position-open, warmup, no-composite, composite-crosses-roll, no-double).</summary>
		public void Skip(string key, string detail) { Formed = true; ev(key, detail); }

		/// <summary>Section 4 steps 2-4 on the day's first RTH value bar: the levels, the balance gate and the arm of both sides (stop checks before any sizing,
		/// the waist target check and Side). Returns true when at least one side is armed. Nothing is sent here.</summary>
		public bool Form(double lower, double upper, double waist, double atr20d, double rthOpen, bool vaBalanced)
		{
			Formed = true; Checked = false;
			clearLevels();
			// GX spec rev 1.4 §4.14.4 step 1: the levels are the limit prices, rounded the harder way (buy limit down, sell limit up)
			lower = TickGrid.Round(EPriceRole.LimitEntry, true, lower, Tick);
			upper = TickGrid.Round(EPriceRole.LimitEntry, false, upper, Tick);
			Lower = lower; Upper = upper; Waist = waist; Atr = atr20d; RthOpen = rthOpen;
			if (Balance != _Dv07Balance.Off)
			{
				bool inside = _Dv07Rules.OpenInside(lower, upper, rthOpen);
				bool ok = Balance == _Dv07Balance.OpenInside ? inside : inside && vaBalanced;
				if (!ok)
				{
					string why = !inside ? "rthOpen(" + _Dv07Rules.Num(rthOpen) + ") not strictly between lower(" + _Dv07Rules.Num(lower) + ") and upper(" + _Dv07Rules.Num(upper) + ")"
						: "composite value areas do not overlap pairwise (VaOverlap)";
					ev("not-balanced", why + ": both levels dropped for the day");
					clearLevels();
					return false;
				}
			}
			else
			{
				foreach (int s in new[] { -1, +1 })
					if (_Dv07Rules.OpenBeyond(s, LevelOf(s), rthOpen)) spend(s, "open-beyond-level", "BalanceMode Off: rthOpen(" + _Dv07Rules.Num(rthOpen) + ") already at or beyond the level: side dropped");
			}
			foreach (int s in new[] { -1, +1 })
			{
				if (!LiveOf(s)) continue;
				double level = LevelOf(s);
				double st = TickGrid.Round(EPriceRole.Stop, s > 0, _Dv07Rules.StructuralStop(s, level, StopAtrFrac, atr20d), Tick);   // rev 1.4 §4.14.4 steps 2-3
				double wd = TickGrid.Round(EPriceRole.Stop, s > 0, _Dv07Rules.Widen(s, level, st, FloorTicks * Tick), Tick);
				if (s > 0) { StructL = st; WideL = wd; } else { StructU = st; WideU = wd; }
				// Section 4 step 4: StopOk on the structural and the widened stop against the planned entry (the level), before any proposeSize (AV-07 / VW-04 bug class)
				if (!_Dv07Rules.StopOk(s, level, st, Tick) || !_Dv07Rules.StopOk(s, level, wd, Tick)) { spend(s, "stop-beyond-entry", "structural or widened stop not at least 1 tick beyond the level: side spent"); continue; }
				if (!_Dv07Rules.TargetOk(s, TargetOf(s), level, Tick)) { spend(s, "no-target", "waist(" + _Dv07Rules.Num(waist) + ") not at least 1 tick inside the level: side spent"); continue; }
				if (sideOff(s)) { spend(s, "side-off", "blocked by Side: side spent"); continue; }
			}
			return AnyLive;
		}

		/// <summary>Intra-bar step (1) on each closed Data1 bar while a level is live (and once more on the forming bar): the first-send check, the first touch,
		/// the cut-off, pauses and the one send of the bar.</summary>
		public void Step(_Dv07Bar b, Func<int, double, int> size)
		{
			if (!AnyLive) return;
			int ws = WorkSide;
			WorkSide = 0;
			core(b, size, ws);
			if (ws != 0 && WorkSide != ws) { Act |= _Dv07Act.Disarm; if (WorkSide == 0) PlanSide = 0; }   // a working limit not re-sent on this bar (or a side switch) is cancelled first
		}

		private void core(_Dv07Bar b, Func<int, double, int> size, int ws)
		{
			// keep-level gates first: a position open or a bar outside the RTH value window never touches, crosses or spends a level
			if (!b.Flat) { ev("position-open", "a position is open: levels kept, no limit sent"); return; }
			if (!b.Rth) return;
			if (b.RollWindow) { spendAll("roll-window", "roll-window day (IsRollWindow(day) || rollOn(1))" + (ws != 0 ? ": pending limit cancelled" : "") + ", levels cleared"); return; }
			bool tU = UpperLive && _Dv07Rules.Touched(-1, b.High, b.Low, Upper), xU = UpperLive && _Dv07Rules.Through(-1, b.High, b.Low, Upper);
			bool tL = LowerLive && _Dv07Rules.Touched(+1, b.High, b.Low, Lower), xL = LowerLive && _Dv07Rules.Through(+1, b.High, b.Low, Lower);
			if (!Checked)
			{
				if (b.CloseEt < _Dv07Rules.FirstSend) { CrossU |= xU; CrossL |= xL; return; }   // 09:31-09:44: judged only by the first-send check
				Checked = true;
				firstSend(-1, b, tU, xU);
				firstSend(+1, b, tL, xL);
			}
			else
			{
				if (tU) spend(-1, "touch-unfilled", touchWhy(-1, ws));
				if (tL) spend(+1, "touch-unfilled", touchWhy(+1, ws));
			}
			if (!AnyLive) return;
			if (!b.EntryOpen) { spendAll("entry-cutoff", "entryOpen() false" + (ws != 0 ? ": pending limit cancelled" : "") + ", level spent (no next-session resend)"); return; }
			if (b.Blackout) { pause("event-blackout", "tier-1 blackout -2/+10"); return; }
			if (b.News) { pause("news", "NewsExitMinutes window"); return; }
			Paused = null;
			bool tie;
			int side = _Dv07Rules.PickSend(LowerLive, UpperLive, Lower, Upper, b.Close, RthOpen, out tie);
			if (side == 0) return;
			int q = size(side, LevelOf(side));
			if (q < 1) { ev("size-0", Px(side) + " limit not sent: sizer q 0 (the binding cap is named by proposeSize's own size 0 (<cap>) line and its SIZE Info qA / qR / qV / bind detail on this bar): level kept"); return; }
			Q = q; WorkSide = side;
			Act |= _Dv07Act.SendLimit;
			if (side != PlanSide) { Act |= _Dv07Act.Plan; PlanSide = side; }
			if (tie) { Act |= _Dv07Act.Tie; TieSends++; }
		}

		/// <summary>Section 4 first send on the check bar: crossed-before-window (a crossing 09:31 through this bar, or the close not on the approach side), then the
		/// first-send bar's own touch (touch-unfilled) before any sizing or send.</summary>
		private void firstSend(int s, _Dv07Bar b, bool touch, bool through)
		{
			if (!LiveOf(s)) return;
			bool crossedBefore = s > 0 ? CrossL : CrossU;
			double level = LevelOf(s);
			if (!_Dv07Rules.FirstSendOk(s, crossedBefore, b.High, b.Low, b.Close, level))
			{
				spend(s, "crossed-before-window", crossedBefore || through ? "traded through between 09:31 and the first send (this bar included): level spent"
					: "close(" + _Dv07Rules.Num(b.Close) + ") not on the approach side at the first send: level spent");
				return;
			}
			if (touch) spend(s, "touch-unfilled", "first touch on this session's first-send bar (after the check), limit not resting: level spent");
		}

		private string touchWhy(int s, int ws)
		{
			if (ws == s) return "first touch while the limit was working, not filled: level spent";
			if (Paused != null) return "first touch while the limit was paused (" + Paused + "): level spent";
			return "first touch of a level not sent on the last bar (one order per bar): level spent";
		}

		private void pause(string key, string what)
		{
			if (Paused == key) return;
			Paused = key;
			string lv = (LowerLive ? Px(+1) : "") + (LowerLive && UpperLive ? "; " : "") + (UpperLive ? Px(-1) : "");
			ev(key, lv + " limit paused (" + what + "): levels kept");
		}

		/// <summary>GX exitPlan rejected the plan: that side is spent (plan-rejected).</summary>
		public void Reject(int side, string detail)
		{
			if (WorkSide == side) WorkSide = 0;
			PlanSide = 0;
			spend(side, "plan-rejected", detail);
		}
	}
}

#if !DV07_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _DV_07_RotationDoubleDistribution : _VolumeProfileFuturesBase
	{
		// Spec 53 section 8.1: typed nested enums.
		public enum ESide { Both, LongOnly, ShortOnly }            // default Both
		public enum EDv07Balance { OpenInside, VaOverlap, Off }   // default OpenInside

		private const string ID = "DV-07";
		private const string RulesVersion = "spec53-rev1.2";

		[Input] public ESide Side { get; set; }
		[Input] public EDv07Balance BalanceMode { get; set; }
		[Input] public int CompositeSessions { get; set; }
		[Input] public double ValleyFrac { get; set; }
		[Input] public double BalanceOverlap { get; set; }
		[Input] public double StopAtrFrac { get; set; }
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

		public _DV_07_RotationDoubleDistribution(object _ctx) : base(_ctx)
		{
			Side = ESide.Both; BalanceMode = EDv07Balance.OpenInside;
			CompositeSessions = 5; ValleyFrac = 0.30; BalanceOverlap = 0.5; StopAtrFrac = 0.15;
			NewsExitMinutes = 0; NoEntryMinutesBeforeFlat = 25;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "DV"; } }

		private IOrderPriced m_le, m_se;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private readonly _Dv07Book m_bk = new _Dv07Book();
		private bool m_cfgLogged, m_floorResolved;
		private int m_floorTicks, m_q, m_restQty, m_lastSendSide, m_lastSendQ;

		// Trade state.
		private bool m_inTrade;
		private int m_side, m_tradeQty;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR;

		protected override void Create()
		{
			base.Create();
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   // F-COMP: Composite(1, n) merges completed Own RTH profiles
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			NeedsDaily = true; DailyConfig.dataStream = 2; DailyConfig.atrLength = 20; DailyConfig.atrRestartOnRoll = false;   // spec 53 section 3: M-DAILY ATR20d from the Data2 daily series
			GxOrderPrefix = "DV07"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650)
			m_le = OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, "DV07LE", EOrderAction.Buy));
			m_se = OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, "DV07SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			// M-DAILY (spec 53 section 3) and F-COMP re-applied before base.StartCalc (the chart's saved DevelopingSource input replaces the Create() value).
			NeedsDaily = true; DailyConfig.dataStream = 2; DailyConfig.atrLength = 20; DailyConfig.atrRestartOnRoll = false;
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22: the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _Dv07Rules.InputProblems(CompositeSessions, ValleyFrac, BalanceOverlap, StopAtrFrac, NewsExitMinutes, NoEntryMinutesBeforeFlat);
			if (!Enum.IsDefined(typeof(ESide), Side)) bad.Add("Side is not a defined ESide");
			if (!Enum.IsDefined(typeof(EDv07Balance), BalanceMode)) bad.Add("BalanceMode is not a defined EDv07Balance");
			if (bad.Count > 0)
			{
				trace(ETraceLevel.Error, ID + " Error: invalid inputs: " + string.Join("; ", bad.ToArray()));
				throw new ArgumentException("_DV_07_RotationDoubleDistribution: invalid inputs: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false; m_q = 0; m_restQty = 0; m_lastSendSide = 0; m_lastSendQ = 0;
			m_bk.ResetRun();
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

		// Coder 2026-11-22 (owner 22:50 CT): catalogue 2.1 "no new entries after 15:30" as the NoEntryMinutesBeforeFlat input (default 25; 0 = off). gxPastFlatCutoff is
		// false in the evening Globex session, so sends also need the RTH value-bar test (spec 53 section 7).
		private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }   // #146 date-aware cutoff

		/// <summary>Spec 53 section 4 intra-bar order: (00) rollResetOn(1) before any early return; (0) the day reset; (1) the pending-limit lifecycle (a working
		/// limit whose price was reached on a flat bar is judged after exitBar(): same-bar fill and exit); (2) GxMinutesToNews, exitBar; (3) the levels on the day's
		/// first RTH value bar (then that bar's own step); (4) the first-send check runs inside the step; (5) at most one entry Send.</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;

			// (00) roll reset and (0) day reset, before any early return
			bool rollReset = rollResetOn(1);
			DateTime day = tradingDayKey(Bars.Time[0]);
			m_bk.Begin(day, rollReset);
			syncBook();

			if (!m_cfgLogged) logCfg();
			DateTime et = ToEastern(Bars.Time[0]);
			bool rth = IsRthValueBarEt(et);
			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos);
			_Dv07Bar b = readBar(day, et.TimeOfDay, rth, pos == 0);
			flushEvents(b);

			// (1) pending-limit lifecycle
			bool defer = pos == 0 && m_bk.WorkingReached(b);
			if (!defer) m_bk.Step(b, sizeFor);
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
					// Same-bar fill and exit (spec 53 section 5 (a)): GX drops its arm inside exitBar() when the limit filled and the trade closed on this bar.
					if (!GxArmed)
					{
						m_bk.FillAndExit(); m_restQty = 0;
						if (journalOn()) trace(ETraceLevel.Journal, ID + " FILL-EXIT the limit filled and GX closed the trade on the same bar at " + _Dv07Rules.Clock(b.CloseEt) + " ET: the day's entry is used, no resend");
					}
					else m_bk.Step(b, sizeFor);   // not filled: the touch is judged now (touch-unfilled)
					flushEvents(b);
				}
			}
			b.Flat = pos == 0;

			// (3) the levels on the day's first RTH value bar, then that bar's own step (09:31 crossings, or the first-send check when it is already 09:45 or later)
			if (m_bk.NeedsLevels(b))
			{
				formLevels(b);
				flushEvents(b);
				m_bk.Step(b, sizeFor);
				flushEvents(b);
			}

			// (5)
			sendEntry(b);
		}

		private void syncBook()
		{
			m_bk.Tick = orderTick();   // rev 1.4 §4.14.2 item 1: MinMove / PriceScale
			m_bk.Bpv = bpv();
			m_bk.LongAllowed = Side != ESide.ShortOnly; m_bk.ShortAllowed = Side != ESide.LongOnly;
			m_bk.StopAtrFrac = StopAtrFrac;
			m_bk.FloorTicks = m_floorTicks;
			switch (BalanceMode)
			{
				case EDv07Balance.VaOverlap: m_bk.Balance = _Dv07Balance.VaOverlap; break;
				case EDv07Balance.Off: m_bk.Balance = _Dv07Balance.Off; break;
				default: m_bk.Balance = _Dv07Balance.OpenInside; break;
			}
		}

		private _Dv07Bar readBar(DateTime day, TimeSpan closeEt, bool rth, bool flat)
		{
			var b = new _Dv07Bar();
			b.Day = day; b.CloseEt = closeEt; b.High = Bars.High[0]; b.Low = Bars.Low[0]; b.Close = Bars.Close[0];
			b.Rth = rth; b.EntryOpen = entryOpen(); b.Blackout = EventBlackout; b.News = newsWindow();
			b.RollWindow = IsRollWindow(day) || rollOn(1);
			b.Flat = flat;
			return b;
		}

		/// <summary>Spec 53 section 4 steps 2-4 on the day's first RTH value bar: the composite count and roll checks, ATR20d, the HVN pair, the valley and the waist
		/// (read once per session), the balance gate and the arm.</summary>
		private void formLevels(_Dv07Bar b)
		{
			string d = b.Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
			if (b.RollWindow) { m_bk.Skip("roll-window", "day(" + d + ") roll-window day: no levels"); return; }
			if (!b.Flat) { m_bk.Skip("position-open", "day(" + d + ") a position is open on the first RTH value bar: no levels"); return; }
			int n = CompositeSessions, nonPartial = 0;
			List<VpExtra> own = null;
			try { own = OwnCompletedProfiles(n); } catch (Exception) { own = null; }
			if (own != null) foreach (VpExtra e in own) if (e != null && !e.isPartial) nonPartial++;
			VpExtra comp = null;
			if (nonPartial >= n) { try { comp = Composite(1, n); } catch (Exception) { comp = null; } }
			double atr;
			try { atr = DailyContext != null ? DailyContext.Atr20d : double.NaN; } catch (Exception) { atr = double.NaN; }
			bool crosses = comp != null && comp.crossesRoll;
			string key = _Dv07Rules.ContextKey(nonPartial, n, comp != null, crosses, atr);
			if (key != null)
			{
				m_bk.Skip(key, "day(" + d + ") sessions(" + nonPartial + "/" + n + ") composite(" + (comp != null ? 1 : 0) + ") crossesRoll(" + crosses + ") atr20d(" + _Dv07Rules.Num(atr) + ")");
				return;
			}
			int h = comp.hvns.Count;
			double[] pk = new double[h], pv = new double[h], lo = new double[h], hi = new double[h];
			for (int i = 0; i < h; i++) { Node nd = comp.hvns[i]; pk[i] = nd.peak; pv[i] = nd.peakVol; lo[i] = nd.low; hi[i] = nd.high; }
			var pr = new List<double>(comp.levels.Count); var vo = new List<double>(comp.levels.Count);
			for (int i = 0; i < comp.levels.Count; i++) { pr.Add(comp.levels[i].price); vo.Add(comp.levels[i].total); }
			double[] dp, dv;
			if (!ProfileMath.ToDense(pr, vo, tickSize(), out dp, out dv)) { dp = new double[0]; dv = new double[0]; }
			_Dv07Double dd;
			string why;
			if (!_Dv07Rules.FindDouble(pk, pv, lo, hi, dp, dv, ValleyFrac, out dd, out why)) { m_bk.Skip("no-double", "day(" + d + ") " + why); return; }
			bool va = true;
			if (BalanceMode == EDv07Balance.VaOverlap)
			{
				var vahs = new List<double>(); var vals = new List<double>();
				for (int i = own.Count - 1; i >= 0; i--) if (own[i] != null && !own[i].isPartial) { vahs.Add(own[i].vah); vals.Add(own[i].val); }   // oldest first
				va = ProfileMath.IsBalanced(vahs, vals, BalanceOverlap);
			}
			double rthOpen = Session != null ? Session.rthOpen : double.NaN;
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " LEVELS day(" + d + ") sessions(" + nonPartial + ") hvns(" + dd.Hvns + ") lower(" + _Dv07Rules.Num(dd.Lower) + ") upper(" + _Dv07Rules.Num(dd.Upper) + ") lowerVol("
					+ _Dv07Rules.Num(dd.LowerVol) + ") upperVol(" + _Dv07Rules.Num(dd.UpperVol) + ") valley(" + _Dv07Rules.Num(dd.Valley) + ") waist(" + _Dv07Rules.Num(dd.Waist) + ") rthOpen(" + _Dv07Rules.Num(rthOpen)
					+ ") atr20d(" + _Dv07Rules.Num(atr) + ") crossesRoll(" + crosses + ")");
			ensureFloor();
			m_bk.FloorTicks = m_floorTicks;
			bool armed = m_bk.Form(dd.Lower, dd.Upper, dd.Waist, atr, rthOpen, va);
			if (armed && journalOn())
				foreach (int s in new[] { -1, +1 })
					if (m_bk.LiveOf(s))
						trace(ETraceLevel.Journal, ID + " ARM side(" + s + ") level(" + _Dv07Rules.Num(m_bk.LevelOf(s)) + ") stop(" + _Dv07Rules.Num(m_bk.StructOf(s)) + ") widenedStop(" + _Dv07Rules.Num(m_bk.WideOf(s))
							+ ") target(" + _Dv07Rules.Num(m_bk.TargetOf(s)) + ") rewardTicks(" + _Dv07Rules.Num(_Dv07Rules.Ticks(m_bk.TargetOf(s), m_bk.LevelOf(s), m_bk.Tick)) + ") riskTicks("
							+ _Dv07Rules.Num(_Dv07Rules.Ticks(m_bk.WideOf(s), m_bk.LevelOf(s), m_bk.Tick)) + ")");
		}

		private int sizeFor(int side, double entry) { return proposeSize(side, entry, m_bk.StructOf(side), m_bk.WideOf(side)); }

		/// <summary>Writes the setup's skip lines and runs its cancels: every cancel drops the GX arm while flat (exitDisarm) and clears m_restQty.</summary>
		private void flushEvents(_Dv07Bar b)
		{
			string at = " at " + _Dv07Rules.Clock(b.CloseEt) + " ET";
			foreach (string e in m_bk.Events)
			{
				int k = e.IndexOf('|');
				logSkip(e.Substring(0, k), e.Substring(k + 1) + at);
			}
			m_bk.Events.Clear();
			if ((m_bk.Act & _Dv07Act.Disarm) != 0)
			{
				m_bk.Act &= ~_Dv07Act.Disarm;
				cancelEntry();
			}
		}

		/// <summary>The one cancel helper (spec 53 section 5 cancel paths): exitDisarm() when GX is armed while flat; m_restQty cleared.</summary>
		private void cancelEntry()
		{
			if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
			m_restQty = 0;
		}

		/// <summary>(5) The bar's one entry Send: exitPlan on a side's first send or a side switch, and again only when q != m_restQty || !GxArmed.</summary>
		private void sendEntry(_Dv07Bar b)
		{
			bool send = (m_bk.Act & _Dv07Act.SendLimit) != 0, plan = (m_bk.Act & _Dv07Act.Plan) != 0, tie = (m_bk.Act & _Dv07Act.Tie) != 0;
			m_bk.Act = _Dv07Act.None;
			int side = m_bk.WorkSide;
			if (!send || side == 0 || !m_bk.LiveOf(side) || StrategyInfo.MarketPosition != 0) return;
			double level = m_bk.LevelOf(side), structural = m_bk.StructOf(side);
			string name = side > 0 ? "DV07LE" : "DV07SE";
			m_q = m_bk.Q;
			if (plan || m_q != m_restQty || !GxArmed)
			{
				configureGx(level, m_bk.TargetOf(side));
				double gxStop = exitPlan(side > 0, level, structural, m_q, market_(structural), name);
				if (double.IsNaN(gxStop))
				{
					m_bk.Reject(side, "GX exitPlan rejected the plan: level spent");
					flushEvents(b);
					cancelEntry();
					return;
				}
				m_restQty = m_q;
			}
			double lower = m_bk.Lower, upper = m_bk.Upper;
			if (side > 0) (entryOpen() ? m_le : null)?.Send(lower, m_q);
			else (entryOpen() ? m_se : null)?.Send(upper, m_q);
			if (journalOn())
			{
				if (plan) journalArm(name, level, m_bk.WideOf(side), m_bk.TargetOf(side), null);
				if (side != m_lastSendSide || m_q != m_lastSendQ)
					trace(ETraceLevel.Journal, ID + " SEND time(" + _Dv07Rules.Clock(b.CloseEt) + ") side(" + side + ") q(" + m_q + ") level(" + _Dv07Rules.Num(level) + ") tie(" + (tie ? 1 : 0) + ") tieSends(" + m_bk.TieSends + ")");
			}
			m_lastSendSide = side; m_lastSendQ = m_q;
		}

		private void configureGx(double plannedEntry, double target)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = ETargetMode.SingleTarget;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			GxConfig.FinalTargetValue = Math.Abs(plannedEntry - target);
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
			m_bk.Filled();   // the day's entry is used; the other level is dropped (attempt-used)
			m_restQty = 0; m_lastSendSide = 0; m_lastSendQ = 0;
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
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Dv07Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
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
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ") CompositeSessions(" + CompositeSessions + ") ValleyFrac(" + _Dv07Rules.Num(ValleyFrac)
				+ ") BalanceMode(" + BalanceMode + ") BalanceOverlap(" + _Dv07Rules.Num(BalanceOverlap) + ") StopAtrFrac(" + _Dv07Rules.Num(StopAtrFrac) + ") Side(" + Side + ") daily(Data" + DailyConfig.dataStream
				+ " atr" + DailyConfig.atrLength + ") newsExitMin(" + (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off") + ") cutOffMin(" + NoEntryMinutesBeforeFlat + ") sizing("
				+ SizingMode + " risk " + _Dv07Rules.Num(RiskPct) + ") family(" + PortfolioFamily + ")");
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
