// ## 1. Identity
// Catalogue ID: A2-46
// ID mapping: A2-46 -> _A2_46_VolumeGapCommitment.Strategy.CS (class _A2_46_VolumeGapCommitment).
// Name: A2-46 volume-gap commitment entry to the far node
// Header version: 2
// Rules version: specs/strategies/25-a2-46-volume-gap-commitment.md Rev 1.2 (locked 2026-12-27). Full-spec rebuild in place of the 2026-11-15 sandbox port.
// Study class: _A2_46_VolumeGapCommitment
// File: sandbox/_A2_46_VolumeGapCommitment.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/25-a2-46-volume-gap-commitment.md Rev 1.2 (catalogue A2-46, Analyst 2 Rev 6 from Keller B4 Ch 6.6; catalogue sections 2.1-2.3).
// Taken from the source: the volume gap between two adjacent HVNs of the 10-session composite of completed RTH Own profiles (every row strictly inside the gap edges below 0.35 x the smaller smoothed peak, width >= 1.0 x ATR30), the first closed 5-minute close >= 0.15 x |G| inside the gap from the lower node (short mirror from the upper node) with the 5-minute close time in [09:45, 14:30] ET, the market entry, the stop at the near gap edge -/+ 0.25 x ATR5 (cost-floored), T1 50% at the far gap edge -/+ 1 tick, the runner that exits on a 5-minute close back inside the gap after price traded beyond the far peak, and the overnight hold to the next session's flat-by cutoff (MaxHoldDays 1).
// Research assumption: none beyond the locked spec. The port's Gate / ExitMode presets, hostGate / entryCutoff, the resting book, the Data1 30-minute block ATR, the missing 0.35 row test and the 2-lot far-peak target are replaced by this rebuild; the file and class name are kept (spec 25 section 14 item 9).
//
// ## 3. Hypothesis
// Mechanism: a volume gap between two composite HVNs is a thin zone between two accepted areas. A committed close inside the gap (not the approach) tends to carry to the far node, a real destination, but not quickly (Keller B4 Ch 6.6; catalogue A2-46). A hypothesis.
// Link: specs/strategies/25-a2-46-volume-gap-commitment.md section 1. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: at the first closed RTH Data1 bar of the trading day (09:31 ET) while flat, the day's gap is sampled per side from the CompositeSessions composite and ATR30. Then the first closed 5-minute bar with ET close in [WindowStartHHMM, WindowEndHHMM] whose close commits into the gap: long c5 >= lo + CommitDepthLong x |G|, c5 < hi, prev5 below that level and prev5 >= the lower node's low (short mirrors from the upper node).
// Management: the host manages the runner only: once a closed Data1 bar from the fill bar onward trades at or beyond the far peak, the first later closed 5-minute close back inside the gap sets GxInvalidate before exitBar. GX holds the stop, T1 and the overnight time exit; no break-even, no trail, no adds.
// Exit: GX stop A246LS / A246SS, T1 A246LT1 / A246ST1 (T1ScalePct of q at the far gap edge -/+ TargetOffsetTicks), runner exit A246LX / A246SX (INVALIDATE, the host logs RUNNER-BACK-IN-GAP), time exit at the next session's flat-by cutoff (MaxHoldDays 1), news exit when NewsExitMinutes > 0.
// The host sends no exit order of its own; exitPlan is called in the same CalcBar as the entry Send, with the committing 5-minute close as the planned entry.
//
// ## 5. Timing
// Signal evaluated: closed bars only. CalcBar returns unless Bars.Status is EBarState.Close; the signal logic runs once per new closed 5-minute Data2 bar (HtfClosedBar(2, ...)).
// Order sent: market next bar A246LE / A246SE on the Data1 bar that sees the committing 5-minute close.
// Can fill: the next Data1 bar. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: one attempt per trading day, both sides together. The attempt is used when the entry is sent, or by a size-0 / no-target / stop-beyond-entry / side-off / gate skip at the signal (spec 25 section 4 step 7).
// Same session after a stop: no.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; @NQ as the correlated replication. Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 5-minute. Data3 = 1-day (AdvDataStream).
// Data1: @ES 1-minute, dxFeed continuous unadjusted, 24h Globex template (the Own RTH profiles, the composite, the far-peak touch and GX). Tests use data through 2024-12-31 only.
// Data2: @ES 5-minute, same symbol and template (the signal closes, ATR5 and ATR30, Globex bars included). Read through HtfClosedBar only.
// Further series: Data3 = @ES 1-day for the ThreeCap ADV cap (the research chart sets AdvDataStream = 3). No Data4 (the runner uses 5-minute closes, spec 25 section 14 item 5).
// Warmup: CompositeSessions completed RTH Own profiles (no gap before that), 15 closed 5-minute bars (ATR5) and 15 clock-aligned 30-minute bars built from closed 5-minute bars (ATR30).
//
// ## 9. Entry and filters
// All of these must be true: the day's gap for that side, the commitment close in the window, no roll-window day (IsRollWindow(day) || rollOn(1)), no EventBlackout, not inside the NewsExitMinutes window, entryOpen(), flat, the day's attempt unused, Side allows the side, a stop at least 1 tick beyond the planned entry, T1 at least 1 tick beyond the planned entry, and a sizer q of at least 1.
// Skip when (logSkip, Info, rate-limited per reason per trading day): warmup, no-composite, composite-crosses-roll, no-gap, no-target, stop-beyond-entry, roll-window, news, event-blackout, side-off, size-0, attempt-used, entry-cutoff.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = min(qA, qR, qV) (programme overview §7.8.1) through proposeSize(side, entry, structuralStop, widenedStop), or FixedContracts in the mechanics mode (section 17). Every entry order sends q; GX plans q lots.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a rate-limited size-0 line naming risk$ per contract, never a forced 1.
// Size is never shrunk to fit a stop: yes. Cost floor: optionalCostFloor(1) resolved once per run (Ettienne 2026-12-20: no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: A246LE / A246SE (market next bar), Contracts.UserSpecified with q in Send.
// Exit orders: GX only (prefix A246): A246LS / A246SS stop, A246LT1 / A246ST1 T1, A246LX / A246SX market exits (runner INVALIDATE, time, news, roll); A246LT / A246ST and A246LF / A246SF are created by createGxOrders and unused (no final target). MaxHoldDays is 1. GX holds it overnight (SessionExit HoldOvernight); MaxHoldDays 1 closes it at the next trading session's flat-by cutoff (session end minus 5 minutes, early-close aware; an evening entry belongs to the next trading date), if no stop, T1 or runner exit fills first (owner decision 2026-11-22: keep holding overnight); entries stay RTH-only on 5-minute closes in [09:45, 14:30] ET.
// Fill assumption: next bar for a market order. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: the far-peak touch on each closed Data1 bar, then (behind its own IsExist(2) test) the runner back-in-gap check on each new closed 5-minute bar, then GxMinutesToNews = minutesToNews() and exitBar. No break-even, no trail, no adds. GxInvalidate is cleared when flat.
//
// ## 13. Exits
// Hard stop: long lo - StopAtrLong x ATR5 (short hi + StopAtrShort x ATR5), widened to the cost floor; GX EntryProvided.
// Target: GX ScaleOutThenRunner: T1 (T1ScalePct of q, Points) at hi - TargetOffsetTicksLong x tick (short lo + TargetOffsetTicksShort x tick); FinalTargetValue 0 (no runner target). A 1-lot q exits at T1 (SingleLotMode ExitAtT1).
// Time exit: GX SessionExit HoldOvernight, MaxHoldDays 1 (fixed, not an input), FlatByHHMM -1 (the next trading session's flat-by cutoff); TimeStopBars 0, TimeStopMinutes 0.
// Invalidation: the runner exit. Against the lo, hi, P_lo, P_hi and side frozen when the entry was sent: after a closed Data1 bar trades at or beyond the far peak (long High >= P_hi, short Low <= P_lo), the first later closed 5-minute close back inside the gap (long close < hi, short close > lo; Globex bars included) sets GxInvalidate; a touch on the same Data1 bar counts only for a 5-minute close time at or after the touch (R3). An unfilled market entry drops the GX arm on the next bar (exitDisarm). GX RollExit FlattenBeforeSplice closes a held position before a splice.
//
// ## 14. Regimes
// Suitable: RTH sessions that commit into a fresh multi-session composite volume gap.
// Unsuitable: composites across a roll splice, roll-window days, tier-1 news windows, fewer than CompositeSessions completed RTH sessions.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "PS").
// Engines enabled: F-COMP / F-HVN (DevelopingSource Own, OwnProfileWindow Rth, Composite(1, CompositeSessions) hvns / levels, crossesRoll; the gap row test reads the composite rows through the same dense rows, sparse-row fallback and 3-tick smoothing as node detection), F-SESS, M-MTF (HtfStreams = Data2), M-EVENT (T1 -2/+10), M-INSTR (cost floor, margin), embedded GX. M-DAILY is not used (NeedsDaily false); PriceAction, _DvpEngine and _TodNormaliser are not used.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10 (no flatten). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; 5-minute bars are read through HtfClosedBar only; the composite holds COMPLETED RTH profiles only (never the developing one).
// Repaint: Not applicable (closed bars only).
// Survivorship: Not applicable
// Rolls: no entry on a roll-window day (IsRollWindow(day) || rollOn(1)); a composite across a roll splice gives no gap until CompositeSessions post-roll sessions exist; continuous unadjusted data.
// Data quality: HVN nodes and rows come from the Own profiles' rows; Not yet verified on a chart.
// Other: Composite() merges whatever completed profiles exist, so the warmup check counts them first (spec 25 section 3). ATR30 needs about 90 closed 5-minute bars, deeper than MaxBarsBack 49, so the host keeps its own buffer of closed 5-minute bars (fed from HtfClosedBar on every closed Data1 bar) instead of indexing Data2 history.
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core is fixed; the registered sweep is CommitDepthLong / CommitDepthShort {0.10, 0.15, 0.25} x GapFloorFracLong / GapFloorFracShort {0.35, 0.25} (6 cells). The sweep stays in the catalogue.
//
// Input: Side
// Purpose: direction filter (spec 25 section 4 step 8).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly skips a short commitment and ShortOnly a long one, each with a rate-limited side-off Info line; that commitment still uses the day's attempt.
// Interactions: the one attempt per day is shared by both sides.
// Fixed or research-tuned: fixed
//
// Input: CompositeSessions
// Purpose: the number of completed RTH Own profiles merged into the composite (catalogue A2-46; locked, section 14 item 1).
// Default: 10
// Units: sessions
// Range: 2 to 60; an invalid value logs an Error and the run takes no trades.
// Effect: the HVNs and rows come from the composite of the last CompositeSessions completed, non-partial RTH profiles; fewer completed profiles give no gap that day (warmup), and a composite that crosses a roll splice gives none (composite-crosses-roll).
// Interactions: a longer composite crosses a roll splice more often; GapMinAtrLong / GapMinAtrShort and GapFloorFracLong / GapFloorFracShort select the gap from it.
// Fixed or research-tuned: fixed
//
// Input: CommitDepthLong / CommitDepthShort
// Purpose: how far inside the gap the committing 5-minute close must be (catalogue "closes >= 0.15 x |G| inside G"; locked, section 14 item 3).
// Default: 0.15
// Units: fraction of the gap width |G|, 0 to 1 with 1 = 100%
// Range: greater than 0 and less than 1 (sweep 0.10, 0.15, 0.25); an invalid value logs an Error and the run takes no trades.
// Effect: long c5 >= lo + CommitDepthLong x |G| (inclusive) with prev5 below that level; short c5 <= hi - CommitDepthShort x |G| with prev5 above it.
// Interactions: the gap width (GapMinAtrLong / GapMinAtrShort); the stop distance grows with the depth.
// Fixed or research-tuned: research-tuned (sweep axis)
//
// Input: GapFloorFracLong / GapFloorFracShort
// Purpose: rows strictly inside the gap edges must be below this, on the smoothed scale (locked, section 14 item 2; R1).
// Default: 0.35
// Units: fraction of the smaller smoothed peak volume (peakVol) of the two nodes, 0 to 1 with 1 = 100%
// Range: greater than 0 and less than 1 (sweep 0.25, 0.35); an invalid value logs an Error and the run takes no trades.
// Effect: a gap qualifies for the side only when every row with lo < price < hi has a 3-tick smoothed volume strictly below GapFloorFrac x min(lower peakVol, upper peakVol); exactly at the floor fails.
// Interactions: GapMinAtrLong / GapMinAtrShort (both must pass); the long and short gaps are selected separately (I1).
// Fixed or research-tuned: research-tuned (sweep axis)
//
// Input: GapMinAtrLong / GapMinAtrShort
// Purpose: the minimum gap width (catalogue A2-46; locked, section 14 item 2).
// Default: 1.0
// Units: multiple of ATR30 (clock-aligned 30-minute bars built from closed 5-minute bars, 14-bar simple mean)
// Range: greater than 0; an invalid value logs an Error and the run takes no trades.
// Effect: a gap qualifies for the side only when hi - lo >= GapMinAtr x ATR30 at the sampling bar (inclusive); the widest qualifying gap is used.
// Interactions: GapFloorFracLong / GapFloorFracShort; ATR30 NaN in warm-up gives no gap that day (warmup).
// Fixed or research-tuned: fixed
//
// Input: StopAtrLong / StopAtrShort
// Purpose: the stop beyond the near gap edge (catalogue "lower gap edge - 0.25 x ATR(14, 5m)").
// Default: 0.25
// Units: multiple of ATR5 (14 closed 5-minute bars, simple mean)
// Range: 0 or more; an invalid value logs an Error and the run takes no trades.
// Effect: long stop = lo - StopAtrLong x ATR5, short stop = hi + StopAtrShort x ATR5, widened to the cost floor when closer to the planned entry.
// Interactions: the cost floor; the sizer's qR (risk per contract follows the widened stop).
// Fixed or research-tuned: fixed
//
// Input: TargetOffsetTicksLong / TargetOffsetTicksShort
// Purpose: T1 just inside the far gap edge (catalogue "T1 50% at the upper gap edge - 1 tick").
// Default: 1
// Units: ticks
// Range: 0 or more; an invalid value logs an Error and the run takes no trades.
// Effect: long T1 = hi - TargetOffsetTicksLong x tick, short T1 = lo + TargetOffsetTicksShort x tick; a T1 less than 1 tick beyond the planned entry skips (no-target).
// Interactions: T1ScalePct; the runner exit (section 13).
// Fixed or research-tuned: fixed
//
// Input: T1ScalePct
// Purpose: the share of the position closed at T1 (catalogue "T1 50%").
// Default: 0.50
// Units: fraction of q, 0 to 1 with 1 = 100%
// Range: greater than 0 and at most 1; an invalid value logs an Error and the run takes no trades.
// Effect: GX T1ScalePct: T1 closes this share of q (rounded by GX) and the rest is the runner; a 1-lot q exits whole at T1 (SingleLotMode ExitAtT1).
// Interactions: TargetOffsetTicksLong / TargetOffsetTicksShort; the runner exit.
// Fixed or research-tuned: fixed
//
// Input: WindowStartHHMM
// Purpose: the first signal bar on the 5-minute ET close time (catalogue 09:45; locked, section 14 item 4).
// Default: 945 (09:45 ET)
// Units: ET clock HHMM
// Range: a valid HHMM (0000 to 2359, minutes 00 to 59) below WindowEndHHMM; an invalid value throws ArgumentException in StartCalc. Signals also need an RTH value bar (ET close in (09:30, 16:00]).
// Effect: a 5-minute bar closing before it is not a signal; one closing exactly at it is (the shared 09:30-09:45 block is covered).
// Interactions: WindowEndHHMM; the gap is sampled at 09:31 ET regardless.
// Fixed or research-tuned: fixed
//
// Input: WindowEndHHMM
// Purpose: the last signal bar on the 5-minute ET close time, inclusive (catalogue 14:30; locked, section 14 item 4).
// Default: 1430 (14:30 ET)
// Units: ET clock HHMM
// Range: a valid HHMM (0000 to 2359, minutes 00 to 59) above WindowStartHHMM; an invalid value throws ArgumentException in StartCalc.
// Effect: a 5-minute bar closing after it is not a signal; one closing exactly at it is. A gap not yet sampled when the position goes flat after this time is skipped for the day.
// Interactions: WindowStartHHMM; NoEntryMinutesBeforeFlat (an early close can shut entries first).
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
// Effect: an entry order is not sent when its fill bar (the next bar) would end at or after the cutoff minus N minutes (entry-cutoff skip). The 14:30 ET window end already precedes it on a normal day.
// Interactions: the flat-by cutoff (early-close aware); the overnight hold does not change it (entries are RTH-only).
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview §7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset (the research chart sets 3).
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1; AdvDataStream 0 or a Data index.
// Effect: sets the entry size through proposeSize(side, entry, structuralStop, widenedStop). ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT, family PS).
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-11-15 (kept for the 2026-12-28 rebuild). No result for this file has been read.
// catalogue-default: judge this file by its catalogue kill (far-edge hit rate within the destination-control CI, or the commitment arm no better than the approach arm), catalogue section 2.3. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/A246Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified.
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
// journalArm name: A246LE / A246SE.
// logSignal tag: A2-46
// Skip / flatten lines: A2-46 CFG / GAP / SIGNAL / ARM / RUNNER-BACK-IN-GAP / EXIT, and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the CFG, GAP, runner and skip lines). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together, also rename the internal _A246Rules, _A246Gap, _A246Day, _A246Runner and _A246Bars5.
// The pure rules (_A246Rules, _A246Gap, _A246Day, _A246Runner, _A246Bars5) compile off-MC under A246_OFFMC for tests/A246Tests; the strategy class is behind #if !A246_OFFMC.
// No sandbox file derives from this class.
// IOG is disabled.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>One side's gap of the day (spec 25 section 4 step 2): lo = the lower node's high, hi = the upper node's low, P_lo / P_hi = the node
	/// peaks, LowerLow = the lower node's low (long commitment origin), UpperHigh = the upper node's high (short commitment origin).</summary>
	internal sealed class _A246Gap
	{
		public double Lo, Hi, PLo, PHi, LowerLow, UpperHigh, PeakVolLo, PeakVolHi;
		public double Width { get { return Hi - Lo; } }
	}

	/// <summary>A2-46 rules that do not touch MultiCharts (spec 25 sections 3, 4, 5, 5a, 8). tests/A246Tests compiles this file with A246_OFFMC.</summary>
	internal static class _A246Rules
	{
		/// <summary>ATR length of ATR5 and ATR30 (spec 25 section 3: 14 closed bars, simple mean).</summary>
		public const int AtrLength = 14;
		/// <summary>The Data2 bar minutes (Data2 = 5-minute) and the clock-aligned ATR30 bar minutes.</summary>
		public const int Bar5Minutes = 5, Bar30Minutes = 30;
		/// <summary>Spec 25 section 5 (I12): the overnight hold is fixed at one trading session, not an input.</summary>
		public const int MaxHoldDays = 1;
		private const double Eps = 1e-9;

		/// <summary>A valid HHMM clock: 0000-2359 with minutes 00-59.</summary>
		public static bool ValidHhmm(int hhmm) { return hhmm >= 0 && hhmm / 100 <= 23 && hhmm % 100 <= 59; }
		public static TimeSpan Clock(int hhmm) { return new TimeSpan(hhmm / 100, hhmm % 100, 0); }
		/// <summary>Section 4 step 4 (locked, section 14 item 4): the 5-minute bar's ET close time is in [start, end], both inclusive.</summary>
		public static bool InWindow(TimeSpan closeEt, int startHhmm, int endHhmm) { return closeEt >= Clock(startHhmm) && closeEt <= Clock(endHhmm); }

		/// <summary>Section 4 step 2 (locked, section 14 item 1): null when the composite can be used, else the skip key. completed = the completed
		/// non-partial RTH Own profiles found (asked for up to sessions); Composite() is read only when completed >= sessions.</summary>
		public static string CompositeSkip(int completed, int sessions, bool hasComposite, bool crossesRoll)
		{
			if (completed < sessions) return "warmup";
			if (!hasComposite) return "no-composite";
			if (crossesRoll) return "composite-crosses-roll";
			return null;
		}

		/// <summary>Section 4 step 2 row test (B3, R1): every row strictly inside the gap edges (lo &lt; price &lt; hi) has a smoothed volume strictly below
		/// floorFrac x the smaller smoothed peak. rowPrice / rowVol are the rows node detection used (dense rows, or the sparse fallback, R4) with
		/// their 3-tick smoothed volumes; the edge rows at lo and hi belong to the HVNs and are not read.</summary>
		public static bool RowTestPasses(double[] rowPrice, double[] rowVol, double lo, double hi, double floorFrac, double peakVolLo, double peakVolHi)
		{
			double floor = floorFrac * Math.Min(peakVolLo, peakVolHi);
			if (double.IsNaN(floor) || !(floor > 0)) return false;
			int n = rowPrice == null || rowVol == null ? 0 : Math.Min(rowPrice.Length, rowVol.Length);
			for (int i = 0; i < n; i++)
			{
				double p = rowPrice[i];
				if (!(p > lo + Eps && p < hi - Eps)) continue;
				if (!(rowVol[i] < floor)) return false;
			}
			return true;
		}

		/// <summary>Section 4 step 2 (locked, section 14 item 2; I1): the side's gap. The HVNs are sorted by peak; for each adjacent pair the gap is
		/// [lower node high, upper node low]; it qualifies when its width is positive, at least minAtr x atr30 (inclusive) and it passes the row test
		/// with floorFrac. The widest qualifying gap wins (an exact tie keeps the lower one). qualifying = the number of qualifying gaps. Null when
		/// none, or when atr30 is NaN or not positive.</summary>
		public static _A246Gap SelectGap(double[] nodeLow, double[] nodeHigh, double[] nodePeak, double[] nodePeakVol, double[] rowPrice, double[] rowVol,
			double atr30, double minAtr, double floorFrac, out int qualifying)
		{
			qualifying = 0;
			if (double.IsNaN(atr30) || !(atr30 > 0)) return null;
			int n = nodeLow == null || nodeHigh == null || nodePeak == null || nodePeakVol == null ? 0 : Math.Min(Math.Min(nodeLow.Length, nodeHigh.Length), Math.Min(nodePeak.Length, nodePeakVol.Length));
			if (n < 2) return null;
			var idx = new int[n];
			for (int i = 0; i < n; i++) idx[i] = i;
			Array.Sort(idx, (a, b) => { int c = nodePeak[a].CompareTo(nodePeak[b]); return c != 0 ? c : a.CompareTo(b); });
			_A246Gap best = null;
			for (int k = 0; k + 1 < n; k++)
			{
				int a = idx[k], b = idx[k + 1];
				double lo = nodeHigh[a], hi = nodeLow[b], w = hi - lo;
				if (!(w > 0) || !(w >= minAtr * atr30)) continue;
				if (!RowTestPasses(rowPrice, rowVol, lo, hi, floorFrac, nodePeakVol[a], nodePeakVol[b])) continue;
				qualifying++;
				if (best != null && !(w > best.Width)) continue;
				best = new _A246Gap { Lo = lo, Hi = hi, PLo = nodePeak[a], PHi = nodePeak[b], LowerLow = nodeLow[a], UpperHigh = nodeHigh[b], PeakVolLo = nodePeakVol[a], PeakVolHi = nodePeakVol[b] };
			}
			return best;
		}

		/// <summary>The commitment level: long lo + depth x |G|, short hi - depth x |G|.</summary>
		public static double CommitLevel(int side, _A246Gap g, double depth) { return side > 0 ? g.Lo + depth * g.Width : g.Hi - depth * g.Width; }

		/// <summary>Section 4 step 3 (long; locked, section 14 item 3): c5 >= lo + depth x |G| (inclusive), c5 &lt; hi, prev5 below the level (the first
		/// commitment) and prev5 >= the lower node's low (price comes from the lower node).</summary>
		public static bool CommitsLong(double c5, double prev5, _A246Gap g, double depth)
		{
			if (g == null || double.IsNaN(c5) || double.IsNaN(prev5)) return false;
			double level = CommitLevel(+1, g, depth);
			return c5 >= level && c5 < g.Hi && prev5 < level && prev5 >= g.LowerLow;
		}
		/// <summary>Section 5a (short mirror): c5 &lt;= hi - depth x |G|, c5 > lo, prev5 above the level and prev5 &lt;= the upper node's high.</summary>
		public static bool CommitsShort(double c5, double prev5, _A246Gap g, double depth)
		{
			if (g == null || double.IsNaN(c5) || double.IsNaN(prev5)) return false;
			double level = CommitLevel(-1, g, depth);
			return c5 <= level && c5 > g.Lo && prev5 > level && prev5 <= g.UpperHigh;
		}

		/// <summary>Section 5: the structural stop at the near gap edge: long lo - k x ATR5, short hi + k x ATR5.</summary>
		public static double StructuralStop(int side, _A246Gap g, double atr5, double k) { return side > 0 ? g.Lo - k * atr5 : g.Hi + k * atr5; }
		/// <summary>Cost floor: a stop closer than floorDistance to the entry moves out to it; 0 (no cost row) leaves it unchanged.</summary>
		public static double Widen(int side, double entry, double stop, double floorDistance)
		{
			if (floorDistance > 0 && side * (entry - stop) < floorDistance) return entry - side * floorDistance;
			return stop;
		}
		/// <summary>Section 5: the stop is at least 1 tick beyond the planned entry on the loss side (else stop-beyond-entry).</summary>
		public static bool StopValid(int side, double entry, double stop, double tick) { return !double.IsNaN(entry) && !double.IsNaN(stop) && side * (entry - stop) >= tick - 1e-6 * tick; }   // GX spec rev 1.4 §4.14.4 item 4: tick-relative tolerance
		/// <summary>Section 5: T1 at the far gap edge: long hi - offset x tick, short lo + offset x tick.</summary>
		public static double T1(int side, _A246Gap g, int offsetTicks, double tick) { return side > 0 ? g.Hi - Math.Max(0, offsetTicks) * tick : g.Lo + Math.Max(0, offsetTicks) * tick; }
		/// <summary>Section 5 (spec 11 section 5): T1 is at least 1 tick beyond the planned entry on the profit side (else no-target).</summary>
		public static bool TargetValid(int side, double entry, double t1, double tick) { return !double.IsNaN(entry) && !double.IsNaN(t1) && side * (t1 - entry) >= tick - Eps; }

		public static double TrueRange(double high, double low, double prevClose) { return Math.Max(high, prevClose) - Math.Min(low, prevClose); }

		/// <summary>Section 3 ATR5: the simple mean of the last 14 true ranges of closed 5-minute bars (arrays newest first, 15 bars needed), NaN in
		/// warm-up. I14: a bar k whose previous bar k + 1 does not end exactly 5 minutes earlier (a missing bar, or the 18:00 ET bar after the
		/// 17:00-18:00 ET halt) uses high - low instead of the previous close.</summary>
		public static double Atr5(DateTime[] time, double[] high, double[] low, double[] close, int count)
		{
			int n = AtrLength;
			if (time == null || high == null || low == null || close == null || count < n + 1) return double.NaN;
			double sum = 0;
			for (int k = 0; k < n; k++)
			{
				bool contiguous = time[k] - time[k + 1] == TimeSpan.FromMinutes(Bar5Minutes);
				sum += contiguous ? TrueRange(high[k], low[k], close[k + 1]) : high[k] - low[k];
			}
			return sum / n;
		}

		/// <summary>Section 3 ATR30: clock-aligned 30-minute bars built from the six consecutive closed 5-minute bars ending at HH:00 or HH:30 (all six
		/// present and contiguous, I14); the simple mean of the last 14 true ranges, the previous 30-minute close used only when that bar ends
		/// exactly 30 minutes earlier (else high - low: the 18:30 ET bar after the halt); NaN until 15 such bars exist. Arrays newest first.</summary>
		public static double Atr30(DateTime[] time, double[] high, double[] low, double[] close, int count)
		{
			int need = AtrLength + 1, per = Bar30Minutes / Bar5Minutes;
			if (time == null || high == null || low == null || close == null) return double.NaN;
			var t30 = new List<DateTime>(need); var h30 = new List<double>(need); var l30 = new List<double>(need); var c30 = new List<double>(need);
			for (int i = 0; i + per - 1 < count && t30.Count < need; i++)
			{
				DateTime t = time[i];
				if (t.Second != 0 || t.Millisecond != 0 || t.Minute % Bar30Minutes != 0) continue;
				bool ok = true;
				for (int j = 0; j < per - 1 && ok; j++) ok = time[i + j] - time[i + j + 1] == TimeSpan.FromMinutes(Bar5Minutes);
				if (!ok) continue;
				double h = double.MinValue, l = double.MaxValue;
				for (int j = 0; j < per; j++) { h = Math.Max(h, high[i + j]); l = Math.Min(l, low[i + j]); }
				t30.Add(t); h30.Add(h); l30.Add(l); c30.Add(close[i]);
			}
			if (t30.Count < need) return double.NaN;
			double sum = 0;
			for (int k = 0; k < AtrLength; k++)
			{
				bool contiguous = t30[k] - t30[k + 1] == TimeSpan.FromMinutes(Bar30Minutes);
				sum += contiguous ? TrueRange(h30[k], l30[k], c30[k + 1]) : h30[k] - l30[k];
			}
			return sum / AtrLength;
		}

		/// <summary>The invalid-input list of StartCalc (an Error line and no trades when not empty). Pairs are (long, short). The HHMM window inputs
		/// are checked by WindowProblem (an ArgumentException).</summary>
		public static List<string> InputProblems(int sessions, double depthL, double depthS, double floorL, double floorS, double minAtrL, double minAtrS,
			double stopAtrL, double stopAtrS, int offL, int offS, double t1Scale, int newsExitMinutes)
		{
			var bad = new List<string>();
			if (sessions < 2 || sessions > 60) bad.Add("CompositeSessions(" + sessions.ToString(CultureInfo.InvariantCulture) + ") must be 2..60");
			if (!(depthL > 0 && depthL < 1) || !(depthS > 0 && depthS < 1)) bad.Add("CommitDepthLong / CommitDepthShort must be in (0, 1)");
			if (!(floorL > 0 && floorL < 1) || !(floorS > 0 && floorS < 1)) bad.Add("GapFloorFracLong / GapFloorFracShort must be in (0, 1)");
			if (!(minAtrL > 0) || !(minAtrS > 0)) bad.Add("GapMinAtrLong / GapMinAtrShort must be > 0");
			if (!(stopAtrL >= 0) || !(stopAtrS >= 0)) bad.Add("StopAtrLong / StopAtrShort must be >= 0");
			if (offL < 0 || offS < 0) bad.Add("TargetOffsetTicksLong / TargetOffsetTicksShort must be >= 0");
			if (!(t1Scale > 0 && t1Scale <= 1)) bad.Add("T1ScalePct must be in (0, 1]");
			if (newsExitMinutes < 0 || newsExitMinutes > 120) bad.Add("NewsExitMinutes(" + newsExitMinutes.ToString(CultureInfo.InvariantCulture) + ") must be 0..120");
			return bad;
		}

		/// <summary>Section 8.1: null when the window inputs are valid HHMM clocks with start before end, else the ArgumentException text.</summary>
		public static string WindowProblem(int startHhmm, int endHhmm)
		{
			if (!ValidHhmm(startHhmm)) return "WindowStartHHMM(" + startHhmm.ToString(CultureInfo.InvariantCulture) + ") must be a valid HHMM (0000-2359, minutes 00-59)";
			if (!ValidHhmm(endHhmm)) return "WindowEndHHMM(" + endHhmm.ToString(CultureInfo.InvariantCulture) + ") must be a valid HHMM (0000-2359, minutes 00-59)";
			if (startHhmm >= endHhmm) return "WindowStartHHMM(" + startHhmm.ToString(CultureInfo.InvariantCulture) + ") must be before WindowEndHHMM(" + endHhmm.ToString(CultureInfo.InvariantCulture) + ")";
			return null;
		}

		public static string Num(double v) { return double.IsNaN(v) ? "NaN" : v.ToString("0.####", CultureInfo.InvariantCulture); }
		public static string Hm(TimeSpan t) { return t.ToString(@"hh\:mm", CultureInfo.InvariantCulture); }
	}

	/// <summary>The A2-46 day record (spec 25 section 4 steps 1, 7): the trading day, the one attempt (both sides together) and the day's gap per side,
	/// sampled once on the first closed RTH Data1 bar while flat (B4, I2). Pure state.</summary>
	internal sealed class _A246Day
	{
		public DateTime Day { get; private set; }
		/// <summary>The day's attempt is used (entry sent, or a size-0 / no-target / stop-beyond-entry / side-off / gate skip at the signal).</summary>
		public bool Used { get; private set; }
		/// <summary>The day's gap was sampled (or the day was skipped).</summary>
		public bool Sampled { get; private set; }
		public _A246Gap GapLong { get; private set; }
		public _A246Gap GapShort { get; private set; }

		public _A246Day() { Reset(); }
		public void Reset() { Day = DateTime.MinValue; Used = false; Sampled = false; GapLong = GapShort = null; }

		/// <summary>A new trading day (GlobexDate, 18:00 ET) clears the attempt and marks the gap not yet sampled; returns true on the change. It never
		/// touches an open runner's frozen levels (_A246Runner).</summary>
		public bool Roll(DateTime day)
		{
			if (day == Day) return false;
			Reset(); Day = day;
			return true;
		}

		/// <summary>The day's sample: the long and short gaps (either may be null).</summary>
		public void SetSample(_A246Gap gapLong, _A246Gap gapShort) { GapLong = gapLong; GapShort = gapShort; Sampled = true; }
		public void Spend() { Used = true; }
	}

	/// <summary>The runner (spec 25 section 5, locked section 14 item 5; B4, I3, R3): lo, hi, P_lo, P_hi and side frozen when the entry was sent; the
	/// far-peak touch on closed Data1 bars from the fill bar; the back-in-gap test on later closed 5-minute closes. Pure state.</summary>
	internal sealed class _A246Runner
	{
		public int Side { get; private set; }
		public double Lo { get; private set; }
		public double Hi { get; private set; }
		public double PLo { get; private set; }
		public double PHi { get; private set; }
		/// <summary>Frozen (the entry was sent) and filled.</summary>
		public bool Active { get; private set; }
		public bool Frozen { get { return Side != 0; } }
		public bool Touched { get; private set; }
		/// <summary>The time of the Data1 bar on which the far-peak touch was detected.</summary>
		public DateTime TouchTime { get; private set; }

		public _A246Runner() { Clear(); }
		public void Clear() { Side = 0; Lo = Hi = PLo = PHi = double.NaN; Active = false; Touched = false; TouchTime = DateTime.MinValue; }

		/// <summary>Freeze the gap levels and side when the entry is sent.</summary>
		public void Freeze(int side, _A246Gap g)
		{
			Clear();
			if (g == null || side == 0) return;
			Side = side > 0 ? +1 : -1; Lo = g.Lo; Hi = g.Hi; PLo = g.PLo; PHi = g.PHi;
		}
		/// <summary>The position is open (the fill bar): the touch check runs from this bar on.</summary>
		public void Activate() { if (Frozen) Active = true; }

		/// <summary>One closed Data1 bar while the runner is active: long High >= P_hi, short Low &lt;= P_lo. Returns true on the first touch.</summary>
		public bool Touch(double high, double low, DateTime barTime)
		{
			if (!Active || Touched) return false;
			bool hit = Side > 0 ? high >= PHi : low <= PLo;
			if (!hit) return false;
			Touched = true; TouchTime = barTime;
			return true;
		}

		/// <summary>One new closed 5-minute bar (close c5, close time t5) seen on the Data1 bar at data1Time: true when the close is back inside the gap
		/// (long c5 &lt; hi, short c5 > lo) after the touch. R3: the touch on an earlier Data1 bar, or on this Data1 bar only when t5 >= the touch time.</summary>
		public bool BackInGap(double c5, DateTime t5, DateTime data1Time)
		{
			if (!Active || !Touched || double.IsNaN(c5)) return false;
			bool after = TouchTime < data1Time || t5 >= TouchTime;
			if (!after) return false;
			return Side > 0 ? c5 < Hi : c5 > Lo;
		}
	}

	/// <summary>A buffer of closed 5-minute bars (newest first on read) for ATR30, which needs about 90 bars, deeper than MaxBarsBack 49. Add ignores a
	/// bar whose time is not after the newest stored one (recalc and the multi-bar catch-up read stay idempotent).</summary>
	internal sealed class _A246Bars5
	{
		private readonly DateTime[] m_t; private readonly double[] m_h, m_l, m_c;
		private int m_head, m_count;

		public _A246Bars5(int capacity) { int n = Math.Max(1, capacity); m_t = new DateTime[n]; m_h = new double[n]; m_l = new double[n]; m_c = new double[n]; }
		public int Count { get { return m_count; } }
		public int Capacity { get { return m_t.Length; } }
		public DateTime Newest { get { return m_count == 0 ? DateTime.MinValue : m_t[(m_head - 1 + m_t.Length) % m_t.Length]; } }
		public void Clear() { m_head = 0; m_count = 0; }

		public bool Add(DateTime time, double high, double low, double close)
		{
			if (m_count > 0 && time <= Newest) return false;
			m_t[m_head] = time; m_h[m_head] = high; m_l[m_head] = low; m_c[m_head] = close;
			m_head = (m_head + 1) % m_t.Length;
			if (m_count < m_t.Length) m_count++;
			return true;
		}

		/// <summary>Copies the stored bars newest first; returns the count.</summary>
		public int Read(out DateTime[] time, out double[] high, out double[] low, out double[] close)
		{
			time = new DateTime[m_count]; high = new double[m_count]; low = new double[m_count]; close = new double[m_count];
			for (int k = 0; k < m_count; k++)
			{
				int i = (m_head - 1 - k + 2 * m_t.Length) % m_t.Length;
				time[k] = m_t[i]; high[k] = m_h[i]; low[k] = m_l[i]; close[k] = m_c[i];
			}
			return m_count;
		}

		public double Atr30() { DateTime[] t; double[] h, l, c; int n = Read(out t, out h, out l, out c); return _A246Rules.Atr30(t, h, l, c, n); }
	}
}

#if !A246_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _A2_46_VolumeGapCommitment : _VolumeProfileFuturesBase
	{
		// Spec 25 section 8.1: typed nested enum.
		public enum ESide { Both, LongOnly, ShortOnly }   // default Both

		private const string ID = "A2-46";
		private const string RulesVersion = "spec25-rev1.2";
		private const int Bars5Capacity = 600;   // ~2 Globex sessions of closed 5-minute bars (ATR30 needs ~90)

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public ESide Side { get; set; }
		[Input] public int CompositeSessions { get; set; }
		[Input] public double CommitDepthLong { get; set; }
		[Input] public double CommitDepthShort { get; set; }
		[Input] public double GapFloorFracLong { get; set; }
		[Input] public double GapFloorFracShort { get; set; }
		[Input] public double GapMinAtrLong { get; set; }
		[Input] public double GapMinAtrShort { get; set; }
		[Input] public double StopAtrLong { get; set; }
		[Input] public double StopAtrShort { get; set; }
		[Input] public int TargetOffsetTicksLong { get; set; }
		[Input] public int TargetOffsetTicksShort { get; set; }
		[Input] public double T1ScalePct { get; set; }
		[Input] public int WindowStartHHMM { get; set; }
		[Input] public int WindowEndHHMM { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		public _A2_46_VolumeGapCommitment(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Side = ESide.Both; CompositeSessions = 10;
			CommitDepthLong = 0.15; CommitDepthShort = 0.15;
			GapFloorFracLong = 0.35; GapFloorFracShort = 0.35;
			GapMinAtrLong = 1.0; GapMinAtrShort = 1.0;
			StopAtrLong = 0.25; StopAtrShort = 0.25;
			TargetOffsetTicksLong = 1; TargetOffsetTicksShort = 1;
			T1ScalePct = 0.50;
			WindowStartHHMM = 945; WindowEndHHMM = 1430;
			NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "PS"; } }

		private IOrderMarket m_le, m_se;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_invalid, m_cfgLogged, m_floorResolved;
		private int m_floorTicks;
		private readonly _A246Day m_st = new _A246Day();
		private readonly _A246Runner m_run = new _A246Runner();
		private readonly _A246Bars5 m_bars5 = new _A246Bars5(Bars5Capacity);
		private DateTime m_last5 = DateTime.MinValue, m_runLast5 = DateTime.MinValue;
		private double m_h5, m_l5, m_c5, m_prev5;

		// A market entry was sent on the previous bar (the unfilled check drops the GX arm and the frozen runner).
		private bool m_sent;

		// Trade state.
		private bool m_inTrade;
		private int m_side, m_tradeQty;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR;

		protected override void Create()
		{
			base.Create();
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   // Composite(1, n) merges completed Own RTH profiles
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			GxOrderPrefix = "A246"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650)
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A246LE", EOrderAction.Buy));
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A246SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			string window = _A246Rules.WindowProblem(WindowStartHHMM, WindowEndHHMM);
			if (window != null) throw new ArgumentException("_A2_46_VolumeGapCommitment: " + window);   // spec 25 section 8.1
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			HtfStreams = new[] { 2 };
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   /* Analyst MC17 (A2-13): DevelopingSource is an [Input]; the chart's saved value replaces the Create() value, so re-apply it */ DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _A246Rules.InputProblems(CompositeSessions, CommitDepthLong, CommitDepthShort, GapFloorFracLong, GapFloorFracShort, GapMinAtrLong, GapMinAtrShort,
				StopAtrLong, StopAtrShort, TargetOffsetTicksLong, TargetOffsetTicksShort, T1ScalePct, NewsExitMinutes);
			if (bad.Count > 0)
			{
				m_invalid = true;
				trace(ETraceLevel.Error, ID + " Error: invalid inputs, no trades this run: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_invalid = false; m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false;
			m_st.Reset(); m_run.Clear(); m_bars5.Clear();
			m_last5 = DateTime.MinValue; m_runLast5 = DateTime.MinValue; m_h5 = m_l5 = m_c5 = m_prev5 = double.NaN;
			m_sent = false;
			resetTrade();
		}

		private void resetTrade()
		{
			m_inTrade = false; m_side = 0; m_tradeQty = 0;
			m_fill = 0; m_mfe = 0; m_mae = 0; m_oneR = 0;
		}

		// Coder 2026-11-22 (Analyst native retest of #152: entries filled after the flat-by cutoff): no entry order is sent on or after
		// the cutoff bar (session end minus 5 minutes, early-close aware) until 18:00 ET; an order sent on that bar would fill after the cutoff.
		// Coder 2026-11-22 (owner 22:50 CT): catalogue 2.1 "no new entries after 15:30" as the NoEntryMinutesBeforeFlat input (default 25; 0 = off).
		private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }   // #146 date-aware cutoff

		/// <summary>Spec 25 section 4 intra-bar order (Batch 7 B2, I3): (1) the far-peak touch, (2) the runner back-in-gap check behind its own IsExist(2)
		/// test, (3) GxMinutesToNews and exitBar, (4) the Data2 guard, (5) the new 5-minute bar flag, (6) the gap sample and the setup / entry.</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();
			DateTime day = tradingDayKey(Bars.Time[0]);
			if (m_st.Roll(day)) newDay();
			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos);
			if (pos != 0)
			{
				track();
				runnerTouch();
				if (IsExist(2)) runnerBackInGap();
			}
			else if (GxInvalidate) GxInvalidate = false;
			GxMinutesToNews = minutesToNews();
			exitBar();
			if (pos != 0) { afterExitBar(); return; }
			if (m_inTrade) onFlat();
			dropUnfilled();
			if (m_invalid) return;
			if (!IsExist(2)) { logMissingData("Data2"); return; }
			feed5();
			bool new5 = newSignalBar();
			if (!m_st.Sampled) sample(day);
			if (new5) signalBar(day);
		}

		/// <summary>A market entry sent on the previous bar and still flat: filled and stopped on its fill bar (GX already dropped the arm), or not
		/// filled at all (e.g. the Portfolio Trader MM refused it). An unfilled entry must not leave GX armed while flat; the frozen runner is cleared.</summary>
		private void dropUnfilled()
		{
			if (!m_sent) return;
			m_sent = false;
			if (!m_inTrade) m_run.Clear();
			if (GxArmed) { exitDisarm(); logSkip("unfilled", "the market entry sent on the previous bar did not fill: GX arm dropped (the day stays used)"); }
		}

		/// <summary>Section 4 step 1 (B4, I2): a new trading day (GlobexDate, 18:00 ET) clears the attempt and marks the gap not yet sampled. It does not
		/// read the composite or ATR30, and an overnight runner keeps its frozen levels.</summary>
		private void newDay()
		{
			if (GxArmed && StrategyInfo.MarketPosition == 0) { exitDisarm(); m_sent = false; if (!m_inTrade) m_run.Clear(); }
		}

		// ---- Data2 (5-minute) ----

		/// <summary>Feeds the ATR30 buffer with the closed 5-minute bars not stored yet (the last three, oldest first; a bar already stored is ignored).</summary>
		private void feed5()
		{
			if (BarsOfData(2).CurrentBar < 4) return;
			for (int k = 2; k >= 0; k--)
			{
				DateTime t; double o, h, l, c, v;
				HtfClosedBar(2, k, out t, out o, out h, out l, out c, out v);
				m_bars5.Add(t, h, l, c);
			}
		}

		/// <summary>Section 4 step 5: true once per new closed 5-minute Data2 bar; caches its high, low, close and the previous closed close (M-MTF).</summary>
		private bool newSignalBar()
		{
			if (BarsOfData(2).CurrentBar < 3) return false;
			DateTime t5, tp; double o5, h5, l5, c5, v5, op, hp, lp, cp, vp;
			HtfClosedBar(2, 0, out t5, out o5, out h5, out l5, out c5, out v5);
			if (t5 == m_last5) return false;
			HtfClosedBar(2, 1, out tp, out op, out hp, out lp, out cp, out vp);
			m_last5 = t5; m_h5 = h5; m_l5 = l5; m_c5 = c5; m_prev5 = cp;
			return true;
		}

		/// <summary>Section 3 ATR5: the last 14 closed 5-minute true ranges (PS-19 closed-bar loop, I14 halt / missing-bar guard), NaN in warm-up.</summary>
		private double atr5()
		{
			int n = _A246Rules.AtrLength + 1;
			if (BarsOfData(2).CurrentBar < n + 2) return double.NaN;
			var t = new DateTime[n]; var h = new double[n]; var l = new double[n]; var c = new double[n];
			for (int k = 0; k < n; k++) { double o, v; HtfClosedBar(2, k, out t[k], out o, out h[k], out l[k], out c[k], out v); }
			return _A246Rules.Atr5(t, h, l, c, n);
		}

		// ---- the day's gap (spec 25 section 4 steps 1-2) ----

		/// <summary>Section 4 step 1 (I2): the gap is sampled once per trading day on the first closed RTH value Data1 bar (ET close strictly after 09:30)
		/// while flat; a sample that would fall after the entry window skips the day.</summary>
		private void sample(DateTime day)
		{
			DateTime et = ToEastern(Bars.Time[0]);
			if (!IsRthValueBarEt(et)) return;
			if (et.TimeOfDay > _A246Rules.Clock(WindowEndHHMM))
			{
				m_st.SetSample(null, null);
				logSkip("no-gap", "day(" + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ") flat only at " + _A246Rules.Hm(et.TimeOfDay) + " ET, after the entry window: no gap sampled today");
				return;
			}
			int completed = 0; VpExtra comp = null;
			try { completed = migrationProfiles(1, CompositeSessions).Count; } catch (Exception) { completed = 0; }   // OwnCompletedProfiles(n), partial sessions removed
			if (completed >= CompositeSessions) { try { comp = Composite(1, CompositeSessions); } catch (Exception) { comp = null; } }
			bool crosses = comp != null && comp.crossesRoll;
			string skip = _A246Rules.CompositeSkip(completed, CompositeSessions, comp != null, crosses);
			if (skip != null)
			{
				m_st.SetSample(null, null);
				logSkip(skip, "day(" + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ") completed(" + completed + ") compositeSessions(" + CompositeSessions + ") composite(" + (comp != null ? "yes" : "none") + ") crossesRoll(" + crosses + ")");
				return;
			}
			double atr30 = m_bars5.Atr30();
			if (double.IsNaN(atr30) || !(atr30 > 0))
			{
				m_st.SetSample(null, null);
				logSkip("warmup", "day(" + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ") atr30(" + _A246Rules.Num(atr30) + ") from " + m_bars5.Count + " closed 5-minute bars (15 clock-aligned 30-minute bars needed)");
				return;
			}
			int nh = comp.hvns == null ? 0 : comp.hvns.Count;
			double[] nLow = new double[nh], nHigh = new double[nh], nPeak = new double[nh], nPeakVol = new double[nh];
			for (int i = 0; i < nh; i++) { nLow[i] = comp.hvns[i].low; nHigh[i] = comp.hvns[i].high; nPeak[i] = comp.hvns[i].peak; nPeakVol[i] = comp.hvns[i].peakVol; }
			double[] rowPrice, rowVol;
			compositeRows(comp, out rowPrice, out rowVol);
			int qL, qS;
			_A246Gap gl = _A246Rules.SelectGap(nLow, nHigh, nPeak, nPeakVol, rowPrice, rowVol, atr30, GapMinAtrLong, GapFloorFracLong, out qL);
			_A246Gap gs = _A246Rules.SelectGap(nLow, nHigh, nPeak, nPeakVol, rowPrice, rowVol, atr30, GapMinAtrShort, GapFloorFracShort, out qS);
			m_st.SetSample(gl, gs);
			bool same = GapMinAtrLong == GapMinAtrShort && GapFloorFracLong == GapFloorFracShort;
			logGap(day, same ? "both" : "long", gl, nh, qL, atr30, crosses);
			if (!same) logGap(day, "short", gs, nh, qS, atr30, crosses);
			if (gl == null && gs == null) logSkip("no-gap", "day(" + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ") hvns(" + nh + ") atr30(" + _A246Rules.Num(atr30) + "): no adjacent HVN pair passes the width and row tests");
		}

		/// <summary>Section 3 (B3, R4): the composite rows exactly as node detection reads them: dense rows (missing prices get volume 0), the sparse-row
		/// fallback when the composite exceeds MAX_DENSE_ROWS, and the 3-tick centred-mean smoothing (DEFAULT_SMOOTH_TICKS) that peakVol is on.</summary>
		private void compositeRows(VpExtra comp, out double[] rowPrice, out double[] rowVol)
		{
			bool[] traded;
			List<Row> rows = _VpHistogram.denseRowsFromLevels(comp.levels, tickSize(), out traded);
			if (rows.Count == 0) rows = _VpHistogram.rowsFromLevels(comp.levels);   // R4: the same sparse fallback as buildNodesFromLevels
			rowPrice = new double[rows.Count]; double[] vols = new double[rows.Count];
			for (int j = 0; j < rows.Count; j++) { rowPrice[j] = rows[j].price; vols[j] = rows[j].volume; }
			rowVol = _VpHistogram.smooth(vols, DEFAULT_SMOOTH_TICKS);
		}

		// ---- signal and entry (spec 25 sections 4, 5, 5a) ----

		private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }   // spec 25 section 4 step 6 / section 7 (PS-02:893)

		/// <summary>The entry gates of spec 25 section 4 step 6 (roll window, EventBlackout, news window, cut-off): null when open, else the skip key.</summary>
		private string gateKey(DateTime day)
		{
			if (rollDay(day)) return "roll-window";
			if (EventBlackout) return "event-blackout";
			if (newsWindow()) return "news";
			if (!entryOpen()) return "entry-cutoff";
			return null;
		}

		private string gateDetail(string key, DateTime day)
		{
			TimeSpan et = ToEastern(Bars.Time[0]).TimeOfDay;
			if (key == "roll-window") return "trading day " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " is a roll-window day (G0-c)";
			if (key == "event-blackout") return "tier-1 blackout -2/+10 at " + _A246Rules.Hm(et) + " ET";
			if (key == "news") return "minutesTo(" + _A246Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + ")";
			return "bar " + _A246Rules.Hm(et) + " ET at or after the entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + ")";
		}

		private void signalBar(DateTime day)
		{
			DateTime et5full = ToEastern(m_last5);
			TimeSpan et5 = et5full.TimeOfDay;
			if (!IsRthValueBarEt(et5full) || !_A246Rules.InWindow(et5, WindowStartHHMM, WindowEndHHMM)) return;   // RTH-only, [09:45, 14:30] ET (locked, section 14 items 4, 7)
			int side = 0; _A246Gap g = null;
			if (_A246Rules.CommitsLong(m_c5, m_prev5, m_st.GapLong, CommitDepthLong)) { side = +1; g = m_st.GapLong; }
			else if (_A246Rules.CommitsShort(m_c5, m_prev5, m_st.GapShort, CommitDepthShort)) { side = -1; g = m_st.GapShort; }
			if (side == 0) return;
			double depth = side > 0 ? CommitDepthLong : CommitDepthShort, commit = _A246Rules.CommitLevel(side, g, depth);
			if (m_st.Used) { logSkip("attempt-used", "side(" + side + ") c5(" + _A246Rules.Num(m_c5) + ") commits past(" + _A246Rules.Num(commit) + "): the day's attempt was already used (one per day, both sides together)"); return; }
			double atr = atr5();
			if (double.IsNaN(atr) || !(atr > 0)) { logSkip("warmup", "side(" + side + ") atr5(" + _A246Rules.Num(atr) + ") not ready at " + _A246Rules.Hm(et5) + " ET"); return; }
			m_st.Spend();   // section 4 step 7: the attempt is used by the entry or by a skip at the signal
			double tick = orderTick(), entry = m_c5;
			double structural = roundPx(EPriceRole.Stop, side > 0, _A246Rules.StructuralStop(side, g, atr, side > 0 ? StopAtrLong : StopAtrShort));   // GX spec rev 1.4 §4.14.4 step 2: the structural stop away from the entry
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, side > 0, _A246Rules.Widen(side, entry, structural, m_floorTicks * tick));   // GX spec rev 1.4 §4.14.4 step 3: the widened stop re-rounded
			double t1 = roundPx(EPriceRole.Target, side > 0, _A246Rules.T1(side, g, side > 0 ? TargetOffsetTicksLong : TargetOffsetTicksShort, tick));   // GX spec rev 1.4 §4.14.4 step 5: the target away from the entry
			var ctx = new Dictionary<string, string> { { "lo", _A246Rules.Num(g.Lo) }, { "hi", _A246Rules.Num(g.Hi) }, { "pLo", _A246Rules.Num(g.PLo) }, { "pHi", _A246Rules.Num(g.PHi) },
				{ "commit", _A246Rules.Num(commit) }, { "prev5", _A246Rules.Num(m_prev5) }, { "atr5", _A246Rules.Num(atr) }, { "t1", _A246Rules.Num(t1) }, { "close5", _A246Rules.Hm(et5) } };
			if (journalOn()) trace(ETraceLevel.Journal, ID + " SIGNAL side(" + side + ") time(" + _A246Rules.Hm(et5) + ") c5(" + _A246Rules.Num(m_c5) + ") prev5(" + _A246Rules.Num(m_prev5) + ") lo(" + _A246Rules.Num(g.Lo) + ") hi(" + _A246Rules.Num(g.Hi)
				+ ") commit(" + _A246Rules.Num(commit) + ") stop(" + _A246Rules.Num(widened) + ") t1(" + _A246Rules.Num(t1) + ")");
			double bpvS = 0; try { bpvS = Bars.Info.BigPointValue; } catch (Exception) { }   // GX spec rev 1.4 §4.14.4 step 4: StopOk on the rounded structural and the rounded widened stop before proposeSize; bpvS is for risk$/ct on the skip line
			if (!_A246Rules.StopValid(side, entry, structural, tick) || !_A246Rules.StopValid(side, entry, widened, tick)) { logSkip("stop-beyond-entry", "side(" + side + ") entry(" + _A246Rules.Num(entry) + ") structuralStop(" + _A246Rules.Num(structural) + ") stop(" + _A246Rules.Num(widened) + ") is not 1 tick beyond the entry" + ((!(double.IsNaN(widened) || double.IsInfinity(widened)) && side * (entry - widened) > 0) ? " risk$/ct(" + _A246Rules.Num(Math.Abs(entry - widened) * bpvS) + ")" : (!(double.IsNaN(structural) || double.IsInfinity(structural)) && side * (entry - structural) > 0) ? " risk$/ct(" + _A246Rules.Num(Math.Abs(entry - structural) * bpvS) + ")" : (double.IsNaN(widened) || double.IsInfinity(widened)) && (double.IsNaN(structural) || double.IsInfinity(structural)) ? " risk$/ct(n/a: no stop)" : " risk$/ct(n/a: stop on the wrong side of the entry)") + ": the day is used"); signal(side, entry, double.NaN, ctx, false); return; }
			if (!_A246Rules.TargetValid(side, entry, t1, tick)) { logSkip("no-target", "side(" + side + ") entry(" + _A246Rules.Num(entry) + ") t1(" + _A246Rules.Num(t1) + ") is not 1 tick beyond the entry: the day is used"); signal(side, entry, widened, ctx, false); return; }
			if (Side == ESide.LongOnly && side < 0 || Side == ESide.ShortOnly && side > 0) { logSkip("side-off", "Side(" + Side + ") blocks side(" + side + "): the day is used"); signal(side, entry, widened, ctx, false); return; }
			string gk = gateKey(day);
			if (gk != null) { logSkip(gk, "side(" + side + ") " + gateDetail(gk, day) + ": the day is used"); signal(side, entry, widened, ctx, false); return; }
			marketEntry(side, g, entry, structural, widened, t1, ctx);
		}

		/// <summary>Section 4 step 5, section 6: the sizer (q &gt; 0) and the order are checked before exitPlan; exitPlan runs in the same CalcBar as the
		/// market Send with the committing 5-minute close as the planned entry; an entry not sent after exitPlan drops the GX arm. The runner's gap
		/// levels and side are frozen here (B4).</summary>
		private void marketEntry(int side, _A246Gap g, double entry, double structural, double widened, double t1, Dictionary<string, string> ctx)
		{
			int q = proposeSize(side, entry, structural, widened);
			if (q < 1) { sizeZero(side, entry, widened); signal(side, entry, widened, ctx, false); return; }
			IOrderMarket order = side > 0 ? m_le : m_se;
			if (order == null || !entryOpen()) { logSkip("entry-cutoff", "side(" + side + ") no entry order or the cut-off closed: the day is used"); signal(side, entry, widened, ctx, false); return; }
			configureGx(entry, t1);
			ExitMarket mkt = market(structural);
			string name = side > 0 ? "A246LE" : "A246SE";
			double gxStop = exitPlan(side > 0, entry, structural, q, mkt, name);
			if (double.IsNaN(gxStop)) { if (GxArmed) exitDisarm(); logSkip("plan-rejected", "side(" + side + ") GX exitPlan rejected the plan: the day is used"); signal(side, entry, widened, ctx, false); return; }
			bool open = entryOpen();
			if (side > 0) (entryOpen() ? m_le : null)?.Send(q);
			else (entryOpen() ? m_se : null)?.Send(q);
			if (!open) { exitDisarm(); logSkip("entry-cutoff", "side(" + side + ") the entry was not sent after exitPlan: GX arm dropped (the day is used)"); signal(side, entry, widened, ctx, false); return; }
			m_sent = true;
			m_run.Freeze(side, g);
			armed(name, side, entry, structural, gxStop, t1, q, ctx);
		}

		// ---- GX (spec 25 section 5) ----

		private void configureGx(double entry, double t1)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = ETargetMode.ScaleOutThenRunner;
			GxConfig.T1Mode = ET1Mode.Trigger;
			GxConfig.T1Unit = ETriggerUnit.Points; GxConfig.T1Value = Math.Abs(t1 - entry);
			GxConfig.T1ScalePct = T1ScalePct;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points; GxConfig.FinalTargetValue = 0;   // no runner target: the runner leaves through GxInvalidate or the time stop
			GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.HoldOvernight;
			GxConfig.FlatByHHMM = -1;   // the default flat-by (GX resolves -1 from the regular session: 15:55 ET, early-close aware)
			GxConfig.MaxHoldDays = _A246Rules.MaxHoldDays;   // fixed 1 (I12): the next trading session's flat-by cutoff
			GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;
			GxConfig.NewsExitMinutes = NewsExitMinutes;
			GxConfig.ExitControl = EExitControl.None;
		}

		private ExitMarket market(double structural)
		{
			ExitMarket mkt = new ExitMarket();
			mkt.Tick = orderTick(); mkt.FloorTicks = m_floorTicks;
			try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			mkt.EntryStop = structural; mkt.SignalLow = m_l5; mkt.SignalHigh = m_h5;   // the committing closed 5-minute bar
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);   // Data1 minutes: GX steps on every closed Data1 bar (hold cutoff, news window)
			return mkt;
		}

		// ---- the runner (spec 25 section 5; B4, I3, R3) ----

		/// <summary>Intra-bar order step 1: the far-peak touch on this closed Data1 bar (from the fill bar, Globex bars included).</summary>
		private void runnerTouch()
		{
			if (m_run.Touch(Bars.High[0], Bars.Low[0], Bars.Time[0]) && traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, ID + " RUNNER-TOUCH side(" + m_run.Side + ") far peak(" + _A246Rules.Num(m_run.Side > 0 ? m_run.PHi : m_run.PLo) + ") at " + _A246Rules.Hm(ToEastern(Bars.Time[0]).TimeOfDay) + " ET");
		}

		/// <summary>Intra-bar order step 2 (behind its own IsExist(2) test in CalcBar): on a new closed 5-minute bar, a close back inside the frozen gap
		/// after the touch sets GxInvalidate before exitBar, so GX exits at market on the next bar. Its new-bar test is its own (m_runLast5).</summary>
		private void runnerBackInGap()
		{
			feed5();
			if (!m_run.Active || BarsOfData(2).CurrentBar < 3) return;
			DateTime t5; double o5, h5, l5, c5, v5;
			HtfClosedBar(2, 0, out t5, out o5, out h5, out l5, out c5, out v5);
			if (t5 == m_runLast5) return;
			m_runLast5 = t5;
			if (GxInvalidate || !m_run.BackInGap(c5, t5, Bars.Time[0])) return;
			GxInvalidate = true;
			if (traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, ID + " RUNNER-BACK-IN-GAP side(" + m_run.Side + ") c5(" + _A246Rules.Num(c5) + ") at(" + _A246Rules.Hm(ToEastern(t5).TimeOfDay) + " ET) lo(" + _A246Rules.Num(m_run.Lo) + ") hi(" + _A246Rules.Num(m_run.Hi)
					+ ") touch(" + _A246Rules.Hm(ToEastern(m_run.TouchTime).TimeOfDay) + " ET): GxInvalidate, GX exits at market next bar");
		}

		// ---- position ----

		private void onFill(int pos)
		{
			m_inTrade = true;
			m_sent = false;
			m_side = pos > 0 ? +1 : -1;
			m_fill = StrategyInfo.AvgEntryPrice;
			m_mfe = 0; m_mae = 0; m_netAtEntry = NetProfit;
			m_run.Activate();
			m_runLast5 = m_last5;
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
			if (p.Qty > 0) m_tradeQty = Math.Max(m_tradeQty, p.Qty);
		}

		private void onFlat()
		{
			string r = GxLastCloseReason ?? "";
			if (string.IsNullOrEmpty(r)) r = Environment.ApplicationCode == EApplicationCode.Portfolio ? "MM" : "UNKNOWN";
			double pnl = NetProfit - m_netAtEntry;
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			double rDollars = m_oneR * bpv * Math.Max(1, m_tradeQty);
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _A246Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") touched(" + m_run.Touched + ") plannedR$(" + _A246Rules.Num(rDollars) + ") pnl$(" + _A246Rules.Num(pnl) + ")");
			m_run.Clear();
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

		private void armed(string name, int side, double entry, double structural, double widened, double t1, int q, Dictionary<string, string> ctx)
		{
			signal(side, entry, widened, ctx, true);
			if (!journalOn()) return;
			journalArm(name, entry, widened, t1, ctx);
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			trace(ETraceLevel.Journal, ID + " ARM " + name + " side(" + side + ") entry(" + _A246Rules.Num(entry) + ") stop(" + _A246Rules.Num(structural) + ") widenedStop(" + _A246Rules.Num(widened) + ") t1(" + _A246Rules.Num(t1)
				+ ") t1Scale(" + _A246Rules.Num(T1ScalePct) + ") runner(back-in-gap after the far peak " + _A246Rules.Num(side > 0 ? m_run.PHi : m_run.PLo) + ") qty(" + q + ") R$(" + _A246Rules.Num(q * Math.Abs(entry - widened) * bpv) + ") floorTicks(" + m_floorTicks + ") maxHoldDays(" + _A246Rules.MaxHoldDays + ")");
		}

		private void sizeZero(int side, double entry, double widened)
		{
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			logSkip("size-0", "side(" + side + ") entry(" + _A246Rules.Num(entry) + ") widenedStop(" + _A246Rules.Num(widened) + ") risk$/ct(" + _A246Rules.Num(Math.Abs(entry - widened) * bpv) + ") (see the SIZE line for the binding cap): the day is used");
		}

		private void signal(int side, double price, double stop, Dictionary<string, string> ctx, bool taken)
		{
			logSignal(ID, side, price, double.IsNaN(stop) ? price : stop, ctx, taken);
		}

		/// <summary>Section 9: the GAP line once per trading day at the sample (per side when the side inputs differ).</summary>
		private void logGap(DateTime day, string sideLabel, _A246Gap g, int hvns, int gaps, double atr30, bool crossesRoll)
		{
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " GAP side(" + sideLabel + ") day(" + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ") compositeSessions(" + CompositeSessions + ") hvns(" + hvns + ") gaps(" + gaps
				+ ") lo(" + _A246Rules.Num(g != null ? g.Lo : double.NaN) + ") hi(" + _A246Rules.Num(g != null ? g.Hi : double.NaN) + ") pLo(" + _A246Rules.Num(g != null ? g.PLo : double.NaN) + ") pHi(" + _A246Rules.Num(g != null ? g.PHi : double.NaN)
				+ ") atr30(" + _A246Rules.Num(atr30) + ") crossesRoll(" + crossesRoll + ")");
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
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") compositeSessions(" + CompositeSessions + ") commitDepth(" + _A246Rules.Num(CommitDepthLong) + "/" + _A246Rules.Num(CommitDepthShort)
				+ ") gapFloorFrac(" + _A246Rules.Num(GapFloorFracLong) + "/" + _A246Rules.Num(GapFloorFracShort) + ") gapMinAtr30(" + _A246Rules.Num(GapMinAtrLong) + "/" + _A246Rules.Num(GapMinAtrShort)
				+ ") stopAtr5(" + _A246Rules.Num(StopAtrLong) + "/" + _A246Rules.Num(StopAtrShort) + ") t1OffsetTicks(" + TargetOffsetTicksLong + "/" + TargetOffsetTicksShort + ") t1Scale(" + _A246Rules.Num(T1ScalePct)
				+ ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ") window(" + WindowStartHHMM.ToString("0000", CultureInfo.InvariantCulture) + "-" + WindowEndHHMM.ToString("0000", CultureInfo.InvariantCulture)
				+ " ET on the 5m close, inclusive) hold(overnight, MaxHoldDays " + _A246Rules.MaxHoldDays + ", cut-off " + NoEntryMinutesBeforeFlat + " min) newsExitMin(" + (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off")
				+ ") sizing(" + SizingMode + " risk " + _A246Rules.Num(RiskPct) + ") family(" + PortfolioFamily + ")");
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
