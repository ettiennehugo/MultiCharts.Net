// ## 1. Identity
// Catalogue ID: PS-22
// ID mapping: PS-22 -> _PS_22_LvnEdgeRejection.Strategy.CS (class _PS_22_LvnEdgeRejection).
// Name: PS-22 composite LVN-edge rejection vs HVN-ceiling veto
// Header version: 2
// Rules version: specs/strategies/15-ps-22-composite-lvn-edge-rejection.md Rev 1.2 (locked 2026-12-27). Full-spec rebuild in place of the 2026-11-15 engines-manual example 29 port.
// Study class: _PS_22_LvnEdgeRejection
// File: sandbox/_PS_22_LvnEdgeRejection.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/15-ps-22-composite-lvn-edge-rejection.md Rev 1.2 (catalogue PS-22 and PS-16, sections 2.1-2.3; Keller B1 windows; engines manual section 3.28, example 29).
// Taken from the source: the LVN edges of the 20-session composite of completed RTH Own profiles, the first closed 5-minute rejection close at an LVN edge (wick into the LVN from outside, close back beyond the edge + 1 tick in the outer half of the bar) with the 5-minute close time in [09:45, 15:00] ET, the market entry, the stop at the rejection-bar extreme -/+ 1 tick (cost-floored), the 1.0 R target, the optional HVN-ceiling veto (long and short), flat by 15:55 ET, one trade per day.
// Research assumption: none beyond the locked spec. The example 29 port (Cfg class, Data1 time window, first LVN in list order, long-only veto, Gate / ExitMode presets, local exit orders) is replaced by this rebuild; the file and class name are kept (spec 15 section 14 item 7).
//
// ## 3. Hypothesis
// Mechanism: at a composite LVN edge price is entering a zone the longer-term market rejected; short-term momentum traders have no longer-term counterparties there, so a rejection at the edge tends to hold. A composite HVN beyond the entry acts as a ceiling (the veto layer). A hypothesis (catalogue PS-22).
// Link: specs/strategies/15-ps-22-composite-lvn-edge-rejection.md section 1. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: the first closed 5-minute bar of the day, its ET close time in [WindowStartHHMM, WindowEndHHMM] (09:45-15:00, both inclusive), that rejects an LVN edge of the CompositeSessions-session composite: long = low <= z.high, previous 5-minute close > z.high, close > z.high + DeltaTicksLong x tick and close >= high - CloseHalfFracLong x range (short mirrors at z.low). Several qualifying LVNs: the edge nearest the close.
// Management: none by the host. GX holds the stop, the single target and the flat-by exit; no break-even, no trail, no adds.
// Exit: GX stop PS22LS / PS22SS, target PS22LT / PS22ST at TargetR x R, flat by 15:55 ET (PS22LX / PS22SX); a news exit when NewsExitMinutes > 0.
// The host sends no exit order of its own; exitPlan is called in the same CalcBar as the entry Send, with the qualifying 5-minute close as the planned entry.
//
// ## 5. Timing
// Signal evaluated: closed bars only. CalcBar returns unless Bars.Status is EBarState.Close; the signal logic runs once per new closed 5-minute Data2 bar (HtfClosedBar(2, ...)).
// Order sent: market next bar PS22LE / PS22SE on the Data1 bar that sees the qualifying 5-minute close.
// Can fill: the next Data1 bar. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: one trade per day, both sides together. The day's first qualifying rejection uses the day whether it is traded, vetoed by the HVN ceiling, or blocked by a gate, Side or the sizer (locked, section 14 item 6).
// Same session after a stop: no.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; @NQ as the correlated replication. Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 5-minute.
// Data1: @ES 1-minute, dxFeed continuous unadjusted, 24h Globex template (the Own RTH profiles and the composite). Tests use data through 2024-12-31 only.
// Data2: @ES 5-minute, same symbol and template (the signal bars).
// Further series: a 1-day series named by AdvDataStream for ThreeCap.
// Warmup: CompositeSessions (default 20) completed, non-partial RTH Own profiles; fewer gives no level that day (warmup skip).
//
// ## 9. Entry and filters
// All of these must be true: at least CompositeSessions completed non-partial RTH Own profiles, a composite that does not cross a roll splice, the 5-minute close time inside the window, a rejection close at an LVN edge, the day's first qualifying rejection, the HVN veto (when on) does not block it, the Side input allows the side, not a roll-window day (IsRollWindow(day) || rollOn(1)), no EventBlackout, not inside the NewsExitMinutes window, the entry cutoff open, and a sizer q of at least 1.
// Skip when: warmup, no-composite, composite-crosses-roll, hvn-veto, roll-window, news, event-blackout, cutoff, side-off, size-0, attempt-used, plan-rejected, unfilled (rate-limited Info lines through logSkip).
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it (catalogue 2.1, early closes included). On an early close the cutoff ends entries before the 15:00 ET window end.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, entry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview §7.8.1), or FixedContracts in the mechanics mode. Every entry order sends q; GX plans q lots.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a rate-limited size-0 line, never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: PS22LE / PS22SE (market next bar), Contracts.UserSpecified with q in Send.
// Exit orders: GX only (prefix PS22): PS22LS / PS22SS stop, PS22LT / PS22ST target, PS22LX / PS22SX market exits (PS22LT1 / ST1 and PS22LF / SF are created by createGxOrders and unused with SingleTarget).
// Fill assumption: next bar for a market order. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: exitBar on every closed Data1 bar (GxMinutesToNews = minutesToNews() first). No break-even, no trail, no partial, no adds.
//
// ## 13. Exits
// Hard stop: the rejection-bar low - StopBufferTicksLong x tick (short: high + StopBufferTicksShort x tick), widened to the cost floor; GX EntryProvided.
// Target: GX SingleTarget, FinalTargetUnit RMultiple, FinalTargetValue = TargetRLong / TargetRShort (R from the planned entry to the widened stop).
// Time exit: flat by 15:55 ET (GxConfig.SessionExit = FlatBy, FlatByHHMM = -1, early close RTH close - 5 min). No overnight hold.
// Invalidation: none after the fill (GxInvalidate unused). A market entry that did not fill (e.g. the Portfolio Trader MM refused it) drops the GX arm on the next bar (exitDisarm).
//
// ## 14. Regimes
// Suitable: RTH sessions that probe a fresh composite LVN edge and reject it.
// Unsuitable: stale composite levels (K-ST), composites across a roll splice, roll-window days, tier-1 news windows.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "PS").
// Engines enabled: F-COMP / F-HVN (DevelopingSource Own, OwnProfileWindow Rth, Composite(1, CompositeSessions) lvns / hvns, crossesRoll), F-SESS, M-MTF (HtfStreams = Data2), M-EVENT (T1 -2/+10), embedded GX.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, contract years 2000-2035, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10 (no flatten). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; 5-minute bars are read through HtfClosedBar only; the composite holds COMPLETED RTH profiles only (never the developing one).
// Repaint: Not applicable (closed bars only).
// Survivorship: Not applicable
// Rolls: no entry on a roll-window day (IsRollWindow(day) || rollOn(1)); a composite across a roll splice gives no level; continuous unadjusted data.
// Data quality: LVN / HVN nodes come from the Own profiles' rows; Not yet verified on a chart.
// Other: Composite() merges whatever completed profiles exist, so the warmup check counts them first (spec 15 section 4 step 1, I2).
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core is fixed; the registered sweep is CompositeSessions {10, 20} x HvnVeto {off, on} (4 cells). The sweep stays in the catalogue.
//
// Input: Side
// Purpose: direction filter (spec 15 section 4 step 9).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly skips a short first qualifying rejection and ShortOnly a long one, each with a rate-limited side-off Info line; that rejection still uses the day (section 14 item 6).
// Interactions: the one trade per day is shared by both sides.
// Fixed or research-tuned: fixed
//
// Input: CompositeSessions
// Purpose: the number of completed RTH Own profiles merged into the composite (catalogue PS-22; locked, section 14 item 2).
// Default: 20
// Units: sessions
// Range: 2 to 60; the catalogue sweep is 10, 20. An invalid value logs an Error and the run takes no trades.
// Effect: the LVN edges (levels) and HVN ceilings come from the composite of the last CompositeSessions completed, non-partial RTH profiles; fewer completed profiles give no level that day (warmup).
// Interactions: a longer composite crosses a roll splice more often (composite-crosses-roll); HvnVeto reads the same composite's HVNs.
// Fixed or research-tuned: research-tuned (sweep axis 10 / 20)
//
// Input: HvnVeto
// Purpose: the HVN-ceiling veto layer (catalogue PS-22; locked, section 14 item 3).
// Default: false
// Units: bool
// Range: true, false
// Effect: when true, a long whose TargetRLong x R target lies beyond the low of the nearest composite HVN above the entry is skipped (hvn-veto); a short mirrors with the high of the nearest HVN below. A vetoed signal uses the day.
// Interactions: CompositeSessions; TargetRLong / TargetRShort and the cost floor (the target follows the widened stop).
// Fixed or research-tuned: research-tuned (sweep axis off / on)
//
// Input: DeltaTicksLong / DeltaTicksShort
// Purpose: how far beyond the LVN edge the rejection close must be (example 29; locked, section 14 item 1).
// Default: 1
// Units: ticks
// Range: 0 or more; an invalid value logs an Error and the run takes no trades.
// Effect: long close > z.high + DeltaTicksLong x tick; short close < z.low - DeltaTicksShort x tick.
// Interactions: CloseHalfFracLong / CloseHalfFracShort.
// Fixed or research-tuned: fixed
//
// Input: CloseHalfFracLong / CloseHalfFracShort
// Purpose: the rejection close sits in the outer part of the 5-minute bar (example 29; locked, section 14 item 1).
// Default: 0.5
// Units: fraction of the 5-minute bar range, 0 to 1 with 1 = 100%
// Range: greater than 0 and at most 1; an invalid value logs an Error and the run takes no trades.
// Effect: long close >= high - CloseHalfFracLong x (high - low) (0.5 = the upper half); short close <= low + CloseHalfFracShort x (high - low).
// Interactions: DeltaTicksLong / DeltaTicksShort.
// Fixed or research-tuned: fixed
//
// Input: StopBufferTicksLong / StopBufferTicksShort
// Purpose: the stop beyond the rejection-bar extreme (example 29).
// Default: 1
// Units: ticks
// Range: 0 or more; an invalid value logs an Error and the run takes no trades.
// Effect: long stop = 5-minute low - StopBufferTicksLong x tick, short stop = 5-minute high + StopBufferTicksShort x tick, widened to the cost floor when closer.
// Interactions: R and the target; the sizer's qR; the HVN veto (R sets the target it tests).
// Fixed or research-tuned: fixed
//
// Input: TargetRLong / TargetRShort
// Purpose: the target R multiple (example 29).
// Default: 1.0
// Units: multiple of R (R = planned entry - widened stop)
// Range: greater than 0; an invalid value logs an Error and the run takes no trades.
// Effect: GX places the whole-position target at entry +/- TargetR x R (FinalTargetUnit RMultiple).
// Interactions: the stop and the cost floor (R follows the widened stop); HvnVeto tests this target.
// Fixed or research-tuned: fixed
//
// Input: WindowStartHHMM
// Purpose: the window start on the 5-minute close time (example 29; locked, section 14 item 4).
// Default: 945 (09:45 ET)
// Units: ET clock HHMM
// Range: a valid HHMM with 930 <= value < 1500, and below WindowEndHHMM; an invalid value logs an Error and the run takes no trades.
// Effect: a 5-minute bar closing before it is not a signal.
// Interactions: WindowEndHHMM; the shared 09:30-09:45 block.
// Fixed or research-tuned: fixed
//
// Input: WindowEndHHMM
// Purpose: the window end on the 5-minute close time, inclusive (example 29; locked, section 14 item 4).
// Default: 1500 (15:00 ET)
// Units: ET clock HHMM
// Range: a valid HHMM with 945 < value <= 1530, and above WindowStartHHMM; an invalid value logs an Error and the run takes no trades.
// Effect: a 5-minute bar closing after it is not a signal; one closing exactly at it is.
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
// Effect: an entry order is not sent when its fill bar (the next bar) would end at or after the cutoff minus N minutes (cutoff skip). The 15:00 ET window end already precedes it on a normal day.
// Interactions: the flat-by cutoff (GX FlatBy, early-close aware).
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview §7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset.
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1; AdvDataStream 0 or a Data index.
// Effect: sets the entry size through proposeSize(side, entry, structuralStop, widenedStop). ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT, family PS).
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-11-15 (kept for the 2026-12-27 rebuild). No result for this file has been read.
// catalogue-default: judge this file by its catalogue kill (the HVN veto removes winners and losers at the same rate: HvnVeto on vs off), catalogue section 2.3, with K-ST for stale composite levels. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/Ps22Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified.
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
// journalArm name: PS22LE / PS22SE.
// logSignal tag: PS-22
// Skip / flatten lines: PS-22 CFG / LEVEL / SIGNAL / ARM / EXIT, and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the CFG, LEVEL and skip lines). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together, also rename the internal _Ps22Rules and _Ps22Attempt.
// The pure rules (_Ps22Rules, _Ps22Attempt) compile off-MC under PS22_OFFMC for tests/Ps22Tests; the strategy class is behind #if !PS22_OFFMC.
// The worked example class was _Ex29LvnEdgeRejection. No sandbox file derives from this class.
// IOG is disabled.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>PS-22 rules that do not touch MultiCharts (spec 15 sections 4, 5, 5a, 7). tests/Ps22Tests compiles this file with PS22_OFFMC.</summary>
	internal static class _Ps22Rules
	{
		/// <summary>A valid HHMM clock: 0000-2359 with minutes 00-59.</summary>
		public static bool ValidHhmm(int hhmm) { return hhmm >= 0 && hhmm / 100 <= 23 && hhmm % 100 <= 59; }
		public static TimeSpan Clock(int hhmm) { return new TimeSpan(hhmm / 100, hhmm % 100, 0); }
		/// <summary>Section 4 step 2 (locked, section 14 item 4): the 5-minute bar's ET close time is in [start, end], both inclusive.</summary>
		public static bool InWindow(TimeSpan closeEt, int startHhmm, int endHhmm) { return closeEt >= Clock(startHhmm) && closeEt <= Clock(endHhmm); }

		/// <summary>Section 4 step 1 (I2): null when the day has composite levels, else the skip key. completed = the completed non-partial RTH Own
		/// profiles found (asked for up to sessions); Composite() is read only when completed >= sessions (hasComposite is ignored before that).</summary>
		public static string LevelSkip(int completed, int sessions, bool hasComposite, bool crossesRoll)
		{
			if (completed < sessions) return "warmup";
			if (!hasComposite) return "no-composite";
			if (crossesRoll) return "composite-crosses-roll";
			return null;
		}

		/// <summary>Section 4 step 3 (long; locked, section 14 item 1): the 5-minute low trades into the LVN (low &lt;= edge) from above (previous close
		/// &gt; edge), the close is beyond edge + delta, and the close is in the upper part of the bar (close &gt;= high - frac x range).</summary>
		public static bool RejectsLong(double high, double low, double close, double prevClose, double edgeHigh, double delta, double frac)
		{
			if (double.IsNaN(close) || double.IsNaN(prevClose) || double.IsNaN(edgeHigh)) return false;
			return low <= edgeHigh && prevClose > edgeHigh && close > edgeHigh + delta && close >= high - frac * (high - low);
		}
		/// <summary>Section 5a (short): high &gt;= edge, previous close &lt; edge (approach from below), close &lt; edge - delta, close &lt;= low + frac x range.</summary>
		public static bool RejectsShort(double high, double low, double close, double prevClose, double edgeLow, double delta, double frac)
		{
			if (double.IsNaN(close) || double.IsNaN(prevClose) || double.IsNaN(edgeLow)) return false;
			return high >= edgeLow && prevClose < edgeLow && close < edgeLow - delta && close <= low + frac * (high - low);
		}

		/// <summary>Section 4 step 5 (locked, section 14 item 5): the index of the qualifying LVN whose edge (long z.high, short z.low) is nearest the
		/// close, or -1. An exact distance tie keeps the earlier node in list order.</summary>
		public static int Nearest(int side, double[] lvnLow, double[] lvnHigh, double high, double low, double close, double prevClose, double delta, double frac)
		{
			int best = -1; double bestDist = double.MaxValue;
			int n = lvnLow == null || lvnHigh == null ? 0 : Math.Min(lvnLow.Length, lvnHigh.Length);
			for (int i = 0; i < n; i++)
			{
				double edge = side > 0 ? lvnHigh[i] : lvnLow[i];
				bool ok = side > 0 ? RejectsLong(high, low, close, prevClose, edge, delta, frac) : RejectsShort(high, low, close, prevClose, edge, delta, frac);
				if (!ok) continue;
				double d = Math.Abs(close - edge);
				if (d < bestDist) { bestDist = d; best = i; }
			}
			return best;
		}

		/// <summary>Section 5: the structural stop at the rejection-bar extreme: long low - buffer x tick, short high + buffer x tick.</summary>
		public static double BarStop(int side, double high, double low, int bufferTicks, double tick) { return side > 0 ? low - Math.Max(0, bufferTicks) * tick : high + Math.Max(0, bufferTicks) * tick; }
		/// <summary>Cost floor: a stop closer than floorDistance to the entry moves out to it (the port's Math.Min(l - tick, c - floor x tick));
		/// 0 (no cost row) leaves it unchanged.</summary>
		public static double Widen(int side, double entry, double stop, double floorDistance)
		{
			if (floorDistance > 0 && side * (entry - stop) < floorDistance) return entry - side * floorDistance;
			return stop;
		}
		/// <summary>GX spec rev 1.3 §4.14.4 step 4: the stop is at least 1 tick beyond the planned entry (else stop-beyond-entry); tick-relative tolerance 1e-6 x tick.</summary>
		public static bool StopOk(int side, double entry, double stop, double tick)
		{
			if (double.IsNaN(stop)) return false;
			double tol = 1e-6 * tick;   // GX spec rev 1.3 §4.14.4 item 4: tick-relative, exact on grid prices for any tick size
			return side > 0 ? stop <= entry - tick + tol : side < 0 && stop >= entry + tick - tol;
		}

		/// <summary>True when the stop sits on the loss side of the entry (a plan exitPlan and the sizer can use).</summary>
		public static bool StopValid(int side, double entry, double stop) { return !double.IsNaN(entry) && !double.IsNaN(stop) && side * (entry - stop) > 0; }
		/// <summary>The GX target for the journal and the veto: entry +/- TargetR x R, R = |entry - widened stop| (GX computes the same from FinalTargetUnit RMultiple).</summary>
		public static double Target(int side, double entry, double widenedStop, double targetR) { return entry + side * targetR * Math.Abs(entry - widenedStop); }

		/// <summary>Section 4 step 6 / section 5a (locked, section 14 item 3): the HVN ceiling. Long: the lowest HVN low above the entry; short: the
		/// highest HVN high below the entry; NaN when there is none.</summary>
		public static double Ceiling(int side, double entry, double[] hvnLow, double[] hvnHigh)
		{
			double best = double.NaN;
			int n = hvnLow == null || hvnHigh == null ? 0 : Math.Min(hvnLow.Length, hvnHigh.Length);
			for (int i = 0; i < n; i++)
			{
				if (side > 0) { double v = hvnLow[i]; if (v > entry && (double.IsNaN(best) || v < best)) best = v; }
				else { double v = hvnHigh[i]; if (v < entry && (double.IsNaN(best) || v > best)) best = v; }
			}
			return best;
		}
		/// <summary>The veto: long when the ceiling is below the target (best &lt; target), short when the floor is above it (best &gt; target).</summary>
		public static bool Vetoed(int side, double entry, double target, double[] hvnLow, double[] hvnHigh)
		{
			double best = Ceiling(side, entry, hvnLow, hvnHigh);
			if (double.IsNaN(best)) return false;
			return side > 0 ? best < target : best > target;
		}

		/// <summary>The invalid-input list of StartCalc (an Error line and no trades when not empty). Pairs are (long, short).</summary>
		public static List<string> InputProblems(int sessions, int dL, int dS, double fracL, double fracS, int bufL, int bufS, double tgtL, double tgtS, int startHhmm, int endHhmm, int newsExitMinutes)
		{
			var bad = new List<string>();
			if (sessions < 2 || sessions > 60) bad.Add("CompositeSessions(" + sessions.ToString(CultureInfo.InvariantCulture) + ") must be 2..60");
			if (dL < 0 || dS < 0) bad.Add("DeltaTicksLong / DeltaTicksShort must be >= 0");
			if (!(fracL > 0 && fracL <= 1) || !(fracS > 0 && fracS <= 1)) bad.Add("CloseHalfFracLong / CloseHalfFracShort must be in (0, 1]");
			if (bufL < 0 || bufS < 0) bad.Add("StopBufferTicksLong / StopBufferTicksShort must be >= 0");
			if (!(tgtL > 0) || !(tgtS > 0)) bad.Add("TargetRLong / TargetRShort must be > 0");
			bool startOk = ValidHhmm(startHhmm) && startHhmm >= 930 && startHhmm < 1500, endOk = ValidHhmm(endHhmm) && endHhmm > 945 && endHhmm <= 1530;
			if (!startOk) bad.Add("WindowStartHHMM(" + startHhmm.ToString(CultureInfo.InvariantCulture) + ") must be a valid HHMM in [0930, 1500)");
			if (!endOk) bad.Add("WindowEndHHMM(" + endHhmm.ToString(CultureInfo.InvariantCulture) + ") must be a valid HHMM in (0945, 1530]");
			if (startOk && endOk && startHhmm >= endHhmm) bad.Add("WindowStartHHMM must be before WindowEndHHMM");
			if (newsExitMinutes < 0 || newsExitMinutes > 120) bad.Add("NewsExitMinutes(" + newsExitMinutes.ToString(CultureInfo.InvariantCulture) + ") must be 0..120");
			return bad;
		}

		public static string Num(double v) { return double.IsNaN(v) ? "NaN" : v.ToString("0.####", CultureInfo.InvariantCulture); }
	}

	/// <summary>The PS-22 day record (spec 15 section 4 steps 1, 5-8, section 5): the day's composite LVN / HVN nodes and the one trade per day
	/// (both sides together). The day's first qualifying rejection uses the day whether it is traded, vetoed or blocked (locked, section 14 item 6). Pure state.</summary>
	internal sealed class _Ps22Attempt
	{
		public DateTime Day { get; private set; }
		/// <summary>The day's first qualifying rejection has been seen (traded, vetoed, gate-blocked, side-off or size-0).</summary>
		public bool Used { get; private set; }
		/// <summary>The day has composite levels (SetLevels was called).</summary>
		public bool HasLevels { get; private set; }
		public double[] LvnLow { get; private set; }
		public double[] LvnHigh { get; private set; }
		public double[] HvnLow { get; private set; }
		public double[] HvnHigh { get; private set; }

		private static readonly double[] None = new double[0];

		public _Ps22Attempt() { Reset(); }

		public void Reset() { Day = DateTime.MinValue; Used = false; HasLevels = false; LvnLow = LvnHigh = HvnLow = HvnHigh = None; }

		/// <summary>A new trading day resets everything; returns true on the change.</summary>
		public bool Roll(DateTime day)
		{
			if (day == Day) return false;
			Reset(); Day = day;
			return true;
		}

		/// <summary>The day's composite nodes, read once at the first bar of the trading day (low / high pairs).</summary>
		public void SetLevels(double[] lvnLow, double[] lvnHigh, double[] hvnLow, double[] hvnHigh)
		{
			LvnLow = lvnLow ?? None; LvnHigh = lvnHigh ?? None; HvnLow = hvnLow ?? None; HvnHigh = hvnHigh ?? None;
			HasLevels = true;
		}

		/// <summary>One closed 5-minute bar: the qualifying side (0 = none) and the index of the nearest qualifying LVN. Long is tested first
		/// (as the port); a bar that rejects both sides takes the long. Does not use the day; the caller calls Spend.</summary>
		public int Check(double high, double low, double close, double prevClose, double deltaLong, double deltaShort, double fracLong, double fracShort, out int lvn)
		{
			lvn = -1;
			if (!HasLevels) return 0;
			int i = _Ps22Rules.Nearest(+1, LvnLow, LvnHigh, high, low, close, prevClose, deltaLong, fracLong);
			if (i >= 0) { lvn = i; return +1; }
			i = _Ps22Rules.Nearest(-1, LvnLow, LvnHigh, high, low, close, prevClose, deltaShort, fracShort);
			if (i >= 0) { lvn = i; return -1; }
			return 0;
		}

		/// <summary>Uses the day: the first qualifying rejection, traded or blocked.</summary>
		public void Spend() { Used = true; }
	}
}

#if !PS22_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _PS_22_LvnEdgeRejection : _VolumeProfileFuturesBase
	{
		// Spec 15 section 8.1: typed nested enum.
		public enum ESide { Both, LongOnly, ShortOnly }   // default Both

		private const string ID = "PS-22";
		private const string RulesVersion = "spec15-rev1.2";

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public ESide Side { get; set; }
		[Input] public int CompositeSessions { get; set; }
		[Input] public bool HvnVeto { get; set; }
		[Input] public int DeltaTicksLong { get; set; }
		[Input] public int DeltaTicksShort { get; set; }
		[Input] public double CloseHalfFracLong { get; set; }
		[Input] public double CloseHalfFracShort { get; set; }
		[Input] public int StopBufferTicksLong { get; set; }
		[Input] public int StopBufferTicksShort { get; set; }
		[Input] public double TargetRLong { get; set; }
		[Input] public double TargetRShort { get; set; }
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

		public _PS_22_LvnEdgeRejection(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Side = ESide.Both; CompositeSessions = 20; HvnVeto = false;
			DeltaTicksLong = 1; DeltaTicksShort = 1;
			CloseHalfFracLong = 0.5; CloseHalfFracShort = 0.5;
			StopBufferTicksLong = 1; StopBufferTicksShort = 1;
			TargetRLong = 1.0; TargetRShort = 1.0;
			WindowStartHHMM = 945; WindowEndHHMM = 1500;
			NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "PS"; } }

		private IOrderMarket m_le, m_se;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_invalid, m_cfgLogged, m_floorResolved, m_levelLogged;
		private int m_floorTicks;
		private readonly _Ps22Attempt m_st = new _Ps22Attempt();
		private DateTime m_last5 = DateTime.MinValue;
		private double m_h5, m_l5, m_c5, m_prev5;

		// The day's composite facts, for the LEVEL line and the level skip key.
		private int m_completed;
		private bool m_hasComp, m_crossesRoll;
		private string m_levelSkip;

		// A market entry was sent on the previous bar (the unfilled check drops the GX arm).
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
			GxOrderPrefix = "PS22"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650, I1)
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "PS22LE", EOrderAction.Buy));
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "PS22SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			HtfStreams = new[] { 2 };
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   /* Analyst MC17 (A2-13): DevelopingSource is an [Input]; the chart's saved value replaces the Create() value, so re-apply it */ DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _Ps22Rules.InputProblems(CompositeSessions, DeltaTicksLong, DeltaTicksShort, CloseHalfFracLong, CloseHalfFracShort, StopBufferTicksLong, StopBufferTicksShort,
				TargetRLong, TargetRShort, WindowStartHHMM, WindowEndHHMM, NewsExitMinutes);
			if (bad.Count > 0)
			{
				m_invalid = true;
				trace(ETraceLevel.Error, ID + " Error: invalid inputs, no trades this run: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_invalid = false; m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false; m_levelLogged = false;
			m_st.Reset(); m_last5 = DateTime.MinValue; m_h5 = m_l5 = m_c5 = m_prev5 = double.NaN;
			m_completed = 0; m_hasComp = m_crossesRoll = false; m_levelSkip = null;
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

		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();
			DateTime day = tradingDayKey(Bars.Time[0]);
			if (m_st.Roll(day)) newDay();
			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos);
			if (pos != 0) track();
			GxMinutesToNews = minutesToNews();
			exitBar();
			if (pos != 0) { afterExitBar(); return; }
			if (m_inTrade) onFlat();
			dropUnfilled();
			if (m_invalid) return;
			if (!IsExist(2)) { logMissingData("Data2"); return; }
			if (newSignalBar()) signalBar(day);
		}

		/// <summary>A market entry sent on the previous bar and still flat: filled and stopped on its fill bar (GX already dropped the arm), or not
		/// filled at all (e.g. the Portfolio Trader MM refused it). An unfilled entry must not leave GX armed while flat (section 4 step 8, I3).</summary>
		private void dropUnfilled()
		{
			if (!m_sent) return;
			m_sent = false;
			if (GxArmed) { exitDisarm(); logSkip("unfilled", "the market entry sent on the previous bar did not fill: GX arm dropped (the day stays used)"); }
		}

		/// <summary>Section 4 step 1 (I2): the composite is read once, at the first bar of each trading day, and only when at least CompositeSessions
		/// completed non-partial RTH Own profiles exist (Composite() would otherwise merge fewer sessions).</summary>
		private void newDay()
		{
			m_levelLogged = false;
			if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
			m_sent = false;
			m_completed = 0; m_hasComp = false; m_crossesRoll = false;
			try { m_completed = migrationProfiles(1, CompositeSessions).Count; } catch (Exception) { m_completed = 0; }   // OwnCompletedProfiles(n), partial sessions removed
			VpExtra comp = null;
			if (m_completed >= CompositeSessions) { try { comp = Composite(1, CompositeSessions); } catch (Exception) { comp = null; } }
			m_hasComp = comp != null;
			m_crossesRoll = m_hasComp && comp.crossesRoll;
			m_levelSkip = _Ps22Rules.LevelSkip(m_completed, CompositeSessions, m_hasComp, m_crossesRoll);
			if (m_levelSkip != null) return;
			int nl = comp.lvns.Count, nh = comp.hvns.Count;
			double[] lvnLow = new double[nl], lvnHigh = new double[nl], hvnLow = new double[nh], hvnHigh = new double[nh];
			for (int i = 0; i < nl; i++) { lvnLow[i] = comp.lvns[i].low; lvnHigh[i] = comp.lvns[i].high; }
			for (int i = 0; i < nh; i++) { hvnLow[i] = comp.hvns[i].low; hvnHigh[i] = comp.hvns[i].high; }
			m_st.SetLevels(lvnLow, lvnHigh, hvnLow, hvnHigh);
		}

		// ---- the signal stream ----

		/// <summary>True once per new closed 5-minute Data2 bar; caches its high, low, close and the previous closed close (M-MTF closed-bar rule).</summary>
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

		private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }   // spec 15 section 4 step 7 / section 7 (PS-02:893)

		/// <summary>The entry gates of spec 15 section 4 step 7 (roll window, EventBlackout, news window, cut-off): null when open, else the skip key.</summary>
		private string gateKey(DateTime day)
		{
			if (rollDay(day)) return "roll-window";
			if (EventBlackout) return "event-blackout";
			if (newsWindow()) return "news";
			if (!entryOpen()) return "cutoff";
			return null;
		}

		private string gateDetail(string key, DateTime day)
		{
			TimeSpan et = ToEastern(Bars.Time[0]).TimeOfDay;
			if (key == "roll-window") return "trading day " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " is a roll-window day (G0-c)";
			if (key == "event-blackout") return "tier-1 blackout -2/+10 at " + et.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET";
			if (key == "news") return "minutesTo(" + _Ps22Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + ")";
			return "bar " + et.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET at or after the entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + ")";
		}

		// ---- signal and entry (spec 15 sections 4, 5, 5a) ----

		private void signalBar(DateTime day)
		{
			TimeSpan et5 = ToEastern(m_last5).TimeOfDay;
			if (!_Ps22Rules.InWindow(et5, WindowStartHHMM, WindowEndHHMM)) return;   // the 5-minute close time in [09:45, 15:00] ET (locked, section 14 item 4)
			logLevel(day);
			if (m_levelSkip != null) return;   // no level today (the level skip line was written once above)
			double tick = orderTick();
			double dL = Math.Max(0, DeltaTicksLong) * tick, dS = Math.Max(0, DeltaTicksShort) * tick;
			int lvn;
			int side = m_st.Check(m_h5, m_l5, m_c5, m_prev5, dL, dS, CloseHalfFracLong, CloseHalfFracShort, out lvn);
			if (side == 0) return;
			double zLow = m_st.LvnLow[lvn], zHigh = m_st.LvnHigh[lvn], edge = side > 0 ? zHigh : zLow, delta = side > 0 ? dL : dS;
			if (m_st.Used) { logSkip("attempt-used", "side(" + side + ") close(" + _Ps22Rules.Num(m_c5) + ") rejects LVN edge(" + _Ps22Rules.Num(edge) + "): the day's first qualifying rejection was already used (one trade per day, both sides together)"); return; }
			m_st.Spend();   // locked, section 14 item 6: the first qualifying rejection uses the day, traded, vetoed or blocked
			double entry = m_c5;
			bool lng = side > 0;   // GX spec rev 1.3 §4.14.4 steps 2, 3 and 5 (the market entry is the 5-minute close, a bar price on the grid): stops and target away from it
			double structural = roundPx(EPriceRole.Stop, lng, _Ps22Rules.BarStop(side, m_h5, m_l5, side > 0 ? StopBufferTicksLong : StopBufferTicksShort, tick));
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, lng, _Ps22Rules.Widen(side, entry, structural, m_floorTicks * tick));
			double tr = side > 0 ? TargetRLong : TargetRShort, target = roundPx(EPriceRole.Target, lng, _Ps22Rules.Target(side, entry, widened, tr));
			var ctx = new Dictionary<string, string> { { "lvnLow", _Ps22Rules.Num(zLow) }, { "lvnHigh", _Ps22Rules.Num(zHigh) }, { "delta", _Ps22Rules.Num(delta) }, { "compositeSessions", CompositeSessions.ToString(CultureInfo.InvariantCulture) },
				{ "hvnVeto", HvnVeto ? "on" : "off" }, { "target", _Ps22Rules.Num(target) }, { "close5", et5.ToString(@"hh\:mm", CultureInfo.InvariantCulture) } };
			if (journalOn()) trace(ETraceLevel.Journal, ID + " SIGNAL side(" + side + ") lvnLow(" + _Ps22Rules.Num(zLow) + ") lvnHigh(" + _Ps22Rules.Num(zHigh) + ") close(" + _Ps22Rules.Num(m_c5) + ") delta(" + _Ps22Rules.Num(delta)
				+ ") stop(" + _Ps22Rules.Num(widened) + ") target(" + _Ps22Rules.Num(target) + ") at(" + et5.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET)");
			// GX spec rev 1.3 §4.14.4 step 4: StopOk on the rounded structural stop before the widened-stop check
			if (!_Ps22Rules.StopOk(side, entry, structural, tick))
			{
				double bpvS = 0; try { bpvS = Bars.Info.BigPointValue; } catch (Exception) { }
				logSkip("stop-beyond-entry", "side(" + side + ") entry(" + _Ps22Rules.Num(entry) + ") structuralStop(" + _Ps22Rules.Num(structural) + ") not at least 1 tick beyond the entry"
					+ (double.IsNaN(structural) || double.IsInfinity(structural) ? " risk$/ct(n/a: no stop)" : !(side * (entry - structural) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _Ps22Rules.Num(Math.Abs(entry - structural) * bpvS) + ")") + ": the day is used");
				signal(side, entry, widened, ctx, false); return;
			}
			if (!_Ps22Rules.StopValid(side, entry, widened)) { double bpvS = 0; try { bpvS = Bars.Info.BigPointValue; } catch (Exception) { } logSkip("plan-rejected", "side(" + side + ") entry(" + _Ps22Rules.Num(entry) + ") stop(" + _Ps22Rules.Num(widened) + ") on the wrong side" + (double.IsNaN(widened) || double.IsInfinity(widened) ? " risk$/ct(n/a: no stop)" : !(side * (entry - widened) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _Ps22Rules.Num(Math.Abs(entry - widened) * bpvS) + ")") + ": the day is used"); signal(side, entry, double.NaN, ctx, false); return; }
			if (HvnVeto && _Ps22Rules.Vetoed(side, entry, target, m_st.HvnLow, m_st.HvnHigh))
			{
				logSkip("hvn-veto", "side(" + side + ") target(" + _Ps22Rules.Num(target) + ") beyond the nearest composite HVN " + (side > 0 ? "ceiling" : "floor") + "(" + _Ps22Rules.Num(_Ps22Rules.Ceiling(side, entry, m_st.HvnLow, m_st.HvnHigh)) + "): the day is used");
				signal(side, entry, widened, ctx, false);
				return;
			}
			if (Side == ESide.LongOnly && side < 0 || Side == ESide.ShortOnly && side > 0) { logSkip("side-off", "Side(" + Side + ") blocks side(" + side + "): the day is used"); signal(side, entry, widened, ctx, false); return; }
			string g = gateKey(day);
			if (g != null) { logSkip(g, "side(" + side + ") " + gateDetail(g, day) + ": the day is used"); signal(side, entry, widened, ctx, false); return; }
			marketEntry(side, entry, structural, widened, ctx);
		}

		/// <summary>Section 4 step 8: every gate, the sizer (q &gt; 0) and the order are checked before exitPlan; exitPlan runs in the same CalcBar as the
		/// market Send with the qualifying 5-minute close as the planned entry; an entry not sent after exitPlan drops the GX arm (I3).</summary>
		private void marketEntry(int side, double entry, double structural, double widened, Dictionary<string, string> ctx)
		{
			int q = proposeSize(side, entry, structural, widened);
			if (q < 1) { sizeZero(side, entry, widened); signal(side, entry, widened, ctx, false); return; }
			IOrderMarket order = side > 0 ? m_le : m_se;
			if (order == null || !entryOpen()) { logSkip("plan-rejected", "side(" + side + ") no entry order or the cut-off closed: the day is used"); signal(side, entry, widened, ctx, false); return; }
			configureGx(side);
			ExitMarket mkt = market(structural);
			string name = side > 0 ? "PS22LE" : "PS22SE";
			double gxStop = exitPlan(side > 0, entry, structural, q, mkt, name);
			if (double.IsNaN(gxStop)) { if (GxArmed) exitDisarm(); logSkip("plan-rejected", "side(" + side + ") GX exitPlan rejected the plan: the day is used"); signal(side, entry, widened, ctx, false); return; }
			bool open = entryOpen();
			if (side > 0) (entryOpen() ? m_le : null)?.Send(q);
			else (entryOpen() ? m_se : null)?.Send(q);
			if (!open) { exitDisarm(); logSkip("cutoff", "side(" + side + ") the entry was not sent after exitPlan: GX arm dropped (the day is used)"); signal(side, entry, widened, ctx, false); return; }
			m_sent = true;
			armed(name, side, entry, structural, gxStop, q, ctx);
		}

		// ---- GX (spec 15 section 5) ----

		private void configureGx(int side)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = ETargetMode.SingleTarget; GxConfig.T1Value = 0;
			GxConfig.FinalTargetUnit = ETriggerUnit.RMultiple;
			GxConfig.FinalTargetValue = side > 0 ? TargetRLong : TargetRShort;
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = -1;   // the default flat-by (GX resolves -1 from the regular session: 15:55 ET, early-close aware; = flatByExchangeHhmm(-1)); no overnight hold
			GxConfig.MaxHoldDays = 0;
			GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;
			GxConfig.NewsExitMinutes = NewsExitMinutes;
			GxConfig.ExitControl = EExitControl.None;
		}

		private ExitMarket market(double structural)
		{
			ExitMarket mkt = new ExitMarket();
			mkt.Tick = orderTick(); mkt.FloorTicks = m_floorTicks;
			try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			mkt.EntryStop = structural; mkt.SignalLow = m_l5; mkt.SignalHigh = m_h5;   // the qualifying closed 5-minute rejection bar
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
			m_mfe = 0; m_mae = 0; m_netAtEntry = NetProfit;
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
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			double rDollars = m_oneR * bpv * Math.Max(1, m_tradeQty);
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Ps22Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") plannedR$(" + _Ps22Rules.Num(rDollars) + ") pnl$(" + _Ps22Rules.Num(pnl) + ")");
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

		private void armed(string name, int side, double entry, double structural, double widened, int q, Dictionary<string, string> ctx)
		{
			double tr = side > 0 ? TargetRLong : TargetRShort, target = roundPx(EPriceRole.Target, side > 0, _Ps22Rules.Target(side, entry, widened, tr));   // the journalled target, as at the signal
			ctx["target"] = _Ps22Rules.Num(target);
			signal(side, entry, widened, ctx, true);
			if (!journalOn()) return;
			journalArm(name, entry, widened, target, ctx);
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			trace(ETraceLevel.Journal, ID + " ARM " + name + " side(" + side + ") entry(" + _Ps22Rules.Num(entry) + ") stop(" + _Ps22Rules.Num(structural) + ") widenedStop(" + _Ps22Rules.Num(widened) + ") target(" + _Ps22Rules.Num(target)
				+ ") targetR(" + _Ps22Rules.Num(tr) + ") qty(" + q + ") R$(" + _Ps22Rules.Num(q * Math.Abs(entry - widened) * bpv) + ") floorTicks(" + m_floorTicks + ")");
		}

		private void sizeZero(int side, double entry, double widened)
		{
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			logSkip("size-0", "side(" + side + ") entry(" + _Ps22Rules.Num(entry) + ") widenedStop(" + _Ps22Rules.Num(widened) + ") risk$/ct(" + _Ps22Rules.Num(Math.Abs(entry - widened) * bpv) + ") (see the SIZE line for the binding cap): the day is used");
		}

		private void signal(int side, double price, double stop, Dictionary<string, string> ctx, bool taken)
		{
			logSignal(ID, side, price, double.IsNaN(stop) ? price : stop, ctx, taken);
		}

		/// <summary>Once per session, on the first in-window 5-minute bar: the LEVEL line and the level skip key when the day has no level.</summary>
		private void logLevel(DateTime day)
		{
			if (m_levelLogged) return;
			m_levelLogged = true;
			if (m_levelSkip != null) logSkip(m_levelSkip, "no level today: completed(" + m_completed + ") compositeSessions(" + CompositeSessions + ") composite(" + (m_hasComp ? "yes" : "none") + ") crossesRoll(" + m_crossesRoll + ")");
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " LEVEL day(" + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ") compositeSessions(" + CompositeSessions + ") completed(" + m_completed + ") lvns(" + m_st.LvnLow.Length + ") hvns(" + m_st.HvnLow.Length
				+ ") crossesRoll(" + m_crossesRoll + ") level(" + (m_levelSkip ?? "ok") + ")");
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
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") compositeSessions(" + CompositeSessions + ") hvnVeto(" + HvnVeto + ") deltaTicks(" + DeltaTicksLong + "/" + DeltaTicksShort
				+ ") closeHalfFrac(" + _Ps22Rules.Num(CloseHalfFracLong) + "/" + _Ps22Rules.Num(CloseHalfFracShort) + ") stopBufferTicks(" + StopBufferTicksLong + "/" + StopBufferTicksShort + ") targetR(" + _Ps22Rules.Num(TargetRLong) + "/" + _Ps22Rules.Num(TargetRShort)
				+ ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ") window(" + WindowStartHHMM.ToString("0000", CultureInfo.InvariantCulture) + "-" + WindowEndHHMM.ToString("0000", CultureInfo.InvariantCulture)
				+ " ET on the 5m close, inclusive) session(flat-by 15:55 ET, cut-off " + NoEntryMinutesBeforeFlat + " min) newsExitMin(" + (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off") + ") sizing(" + SizingMode + " risk " + _Ps22Rules.Num(RiskPct) + ") family(" + PortfolioFamily + ")");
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
