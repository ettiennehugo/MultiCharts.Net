// ## 1. Identity
// Catalogue ID: A2-32
// ID mapping: A2-32 -> _A2_32_SigmaMixture.Strategy.CS (class _A2_32_SigmaMixture).
// Name: A2-32 volatility-normalised (sigma-space) mixture composite levels
// Header version: 2
// Rules version: specs/strategies/37-a2-32-sigma-mixture-composite-levels.md Rev 1.2 (locked 2026-12-28). Full-spec rebuild in place of the 2026-11-15 sandbox port.
// Study class: _A2_32_SigmaMixture
// File: sandbox/_A2_32_SigmaMixture.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/37-a2-32-sigma-mixture-composite-levels.md Rev 1.2 (catalogue A2-32; PS, Analyst 2 Rev 6; Keller B2 Ch 10.5 and 10.4).
// Taken from the source: the sigma-space 20-session mixture of _GmmProfileTracker (LastSigma), component edges priorVwap + (mu_k +/- sd_k) x sigmaHat rounded to the
// tick away from the centre, after 10:00 ET 2 consecutive RTH 15-minute closes strictly beyond the reference edge (the nearest edge in the break direction, frozen from
// the previous 15-minute close), market at the second close (fills at the next 15-minute open), stop back inside the broken edge by 0.3 x ATR(14, 30m) (cost-floored),
// single target at the next component centre if at least 1.2 R away (measured to the floor-widened stop), else skip; flat by 15:55 ET; one attempt per day; short mirror.
// Research assumption: none beyond the locked spec. The port (component centres, nearest-centre break, opposite centre - 1 tick stop, T1 + runner scale-out,
// hostGate / entryCutoff, host backstop exits, rollOn(1) read on the RTH-complete bar) is replaced; file and class name kept (section 14 item 9).
//
// ## 3. Hypothesis
// Mechanism: tick-space composites are biased toward quiet days; normalising each session's profile to sigma-space before pooling gives levels that scale with
// volatility (Keller B2 Ch 10.5, Heresy 7; mixture fit Ch 10.4, as cited in Cat. A2-32). Acceptance beyond a component edge is a breakout of a volatility-scaled level.
// Link: specs/strategies/37-a2-32-sigma-mixture-composite-levels.md section 1. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: long: after 10:00 ET (the 10:00 close counts), on each RTH 15-minute close built from Data1, if no upside run is counting the reference edge is frozen as the
// lowest upper edge strictly above the previous RTH 15-minute close; consecutive closes strictly above it count; a close at or below it ends the run. When the count
// reaches 2 the second bar is the signal bar (market long A232LE). Short mirror: the highest lower edge strictly below the previous close, closes strictly below it.
// Management: none by the host. GX holds the stop, the single target and the flat-by exit.
// Exit: GX stop A232LS / A232SS, target A232LT / A232ST (points from the planned entry), market exits A232LX / A232SX (FLATBY, NEWS).
// The host sends no exit order of its own; exitPlan is called in the same CalcBar as the entry Send, with the signal close as the planned entry.
//
// ## 5. Timing
// Signal evaluated: closed bars only. CalcBar returns unless Bars.Status is EBarState.Close. 15-minute closes are the Data1 bars whose ET close minute is divisible by 15;
// 30-minute ATR bars are built from closed RTH Data1 bars.
// Intra-bar order (spec 37 section 4, PS-19:503-517): (0) the day reset; (0a) the roll latch m_rollSinceFeed |= rollResetOn(1); (1) the tracker feed at the RTH value end,
// the 30-minute ATR builder and the 15-minute close detection; (2) GxMinutesToNews = minutesToNews(), GxInvalidate cleared when flat, exitBar(); (3) the unfilled-entry
// disarm; (4) the 15-minute close; (5) the setup and entry.
// Order sent: market next bar A232LE / A232SE on the signal Data1 bar (the second 15-minute close).
// Can fill: the next Data1 bar, the next 15-minute open. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: one attempt per trading day, both sides together. The attempt is used when the entry is sent, or by a size-0, no-target, stop-beyond-entry or side-off skip at
// the entry. An event-blackout, news or entry-cutoff skip on the signal bar does not use it (spec 37 section 4 step 6): a later qualifying break the same day may still enter.
// Same session after a stop: no.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; @NQ as the replication. Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 1-day (AdvDataStream).
// Data1: @ES 1-minute, dxFeed continuous unadjusted, 24h Globex template (the RTH sessions fed to the tracker, the 15-minute closes, the 30-minute ATR bars and GX).
// Tests use data through 2024-12-31 only.
// Data2: named in section 22, or Not applicable.
// Further series: Data2 = 1-day (AdvDataStream).
// Warmup: the tracker needs 20 closed RTH sessions of one contract (insufficient-window until then); ATR(14, 30m) needs 14 complete RTH 30-minute bars.
//
// ## 9. Entry and filters
// All of these must be true: today's levels (LastSigma of the prior RTH session close) ok, a 2-close acceptance beyond the reference edge after 10:00 ET, the day's attempt
// unused, no position open, the Side input allows the side, not a roll-window day (IsRollWindow(day) || rollOn(1)), no EventBlackout, not inside the NewsExitMinutes window,
// the entry cut-off open, ATR(14, 30m) ready, a stop at least 1 tick beyond the entry, a component centre beyond the entry at least MinTargetR x risk away and a sizer q of at least 1.
// Skip when: warmup, insufficient-window, fit-failed, no-target, stop-beyond-entry, roll-window, news, event-blackout, side-off, size-0, attempt-used, position-open,
// unfilled, entry-cutoff, plan-rejected (rate-limited Info lines through logSkip).
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it (catalogue 2.1, early closes included).
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, entry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview §7.8.1), or FixedContracts in the mechanics mode. Every entry order sends q; GX plans q lots.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a rate-limited size-0 line, never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: A232LE / A232SE (market next bar), Contracts.UserSpecified with q in Send, through entryOpen().
// Exit orders: GX only (prefix A232, createGxOrders): A232LS / A232SS stop, A232LT / A232ST target, A232LX / A232SX market exits, A232LF / A232SF and A232LT1 / A232ST1 (unused).
// Fill assumption: next bar for a market order. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: exitBar on every closed Data1 bar (GxMinutesToNews = minutesToNews() first). No break-even, no trail, no partial, no adds.
//
// ## 13. Exits
// Hard stop: long broken edge - StopAtrLong (0.3) x ATR(14, 30m), short broken edge + StopAtrShort x ATR(14, 30m), widened to the cost floor when closer; GX EntryProvided.
// Target: GX SingleTarget, FinalTargetUnit Points, FinalTargetValue = |target - planned entry|; long target = the lowest component centre strictly above the planned entry
// (short: the highest strictly below), skipped (no-target) when none, or when |target - entry| < MinTargetR x |entry - widened stop|.
// Time exit: flat by 15:55 ET (GxConfig.SessionExit = FlatBy, FlatByHHMM = -1, early close RTH close - 5 min). No overnight hold.
// Invalidation: none by the host (GxInvalidate stays false). A market entry that did not fill drops the GX arm on the next bar (exitDisarm).
//
// ## 14. Regimes
// Suitable: RTH days inside one contract's 20-session sigma-space composite with acceptance beyond a component edge.
// Unsuitable: the first 20 sessions of a contract after a roll (insufficient window), roll-window days, tier-1 news windows.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "A2").
// Engines enabled: ProfileStats (Data1 ring, SessionBars), _GmmProfileTracker (sigma-space mixture), F-SESS (Session.rthComplete, GlobexDate, IsRthValueBarEt),
// M-DAILY (NeedsDaily, DailyConfig.dataStream = 2, read by ThreeCap through AdvDataStream = 2), M-EVENT (T1 -2/+10), embedded GX.
// _TodNormaliser, _DvpEngine and PriceAction are not used.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, contract years 2000-2035, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10 (no flatten). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; today's levels come from the prior RTH session's close.
// Repaint: Not applicable (closed bars only).
// Survivorship: Not applicable
// Rolls: rollResetOn(1) (roll bars and late splices, including the 18:00 ET Globex-open splice) is latched on every closed Data1 bar before the tracker feed and passed to
// OnSessionClose, so the tracker's contract id advances and a window across a roll gives insufficient window; no entry on a roll-window day.
// Data quality: Not yet verified on a chart.
// Other: RTH bars are tested by ET close time (IsRthValueBarEt), never IsRth(); a 15-minute bar counts only when its start (end - 15 min) is at or after the RTH start.
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core is fixed; the registered sweep is the pre-registered ranges in A2's specification (M2/M3; <= 30 configs; W-T <= 4).
//
// Input: Side
// Purpose: trade-direction filter (spec 37 section 4 step 7; locked, section 14 item 7).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly skips a short signal and ShortOnly a long one with a rate-limited side-off Info line; the blocked signal still uses the day's attempt.
// Interactions: the signal side comes from the break direction (above an upper edge: long, below a lower edge: short); Side filters it at the entry.
// Fixed or research-tuned: fixed
//
// Input: StopAtrLong / StopAtrShort
// Purpose: the stop distance back inside the broken edge (catalogue A2-32 "back inside the edge by 0.3xATR(14, 30m)"; locked, section 14 item 3).
// Default: 0.3
// Units: multiple of ATR(14, 30m) (simple mean of the true ranges of the last 14 complete RTH 30-minute bars), not a percentage
// Range: greater than 0; an invalid value logs an Error and the run takes no trades.
// Effect: long stop = broken upper edge - StopAtrLong x ATR30m, short stop = broken lower edge + StopAtrShort x ATR30m, then widened to the cost floor when closer.
// Interactions: a larger value puts the stop further from the entry, raises the risk and so the MinTargetR distance, and lowers the sizer's q.
// Fixed or research-tuned: fixed
//
// Input: MinTargetRLong / MinTargetRShort
// Purpose: the minimum target distance in R (catalogue A2-32 "Target: next mu (>= 1.2R, else skip)"; locked, section 14 item 4).
// Default: 1.2
// Units: R multiple (target distance / (planned entry - widened stop)), not a percentage
// Range: greater than 0; an invalid value logs an Error and the run takes no trades.
// Effect: the trade is skipped (no-target) when the next component centre is less than MinTargetR x risk from the planned entry; exactly MinTargetR x risk is accepted.
// Interactions: the cost floor widens the stop and so raises the risk (Rev 1.1 G11); the target is the next component centre in the trade direction.
// Fixed or research-tuned: fixed
//
// Input: NewsExitMinutes
// Purpose: pre-release exit and entry block before a tier-1 event (Prog 7.6).
// Default: 0 (off)
// Units: minutes
// Range: 0 to 120; an invalid value logs an Error and the run takes no trades.
// Effect: GX closes an open position this many minutes before a tier-1 release; no new entry while 0 < MinutesTo(T1) < NewsExitMinutes + the Data1 bar minutes (news skip, the attempt kept).
// Interactions: the EventBlackout -2/+10 block applies regardless.
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: no new entry in the last N minutes before the date-aware flat-by cutoff (catalogue 2.1: no new entries after 15:30; flat by 15:55).
// Default: 25 minutes (owner 2026-11-22 22:50 CT).
// Units: minutes
// Range: 0 or more. 0 disables the window (the flat-by cutoff itself still blocks). A negative value acts as 0.
// Effect: an entry order is not sent when its fill bar (the next bar) would end at or after the cutoff minus N minutes; a signal then logs entry-cutoff and keeps the day's attempt.
// Interactions: the flat-by cutoff (GX FlatBy, early-close aware).
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview §7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset (research chart: 2).
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1; AdvDataStream 0 or a Data index.
// Effect: sets the entry size through proposeSize(side, entry, structuralStop, widenedStop). ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT, family A2). The owner's 2026-11-22 "Make A2-32 2 contracts" applies only to the FixedContracts mechanics mode.
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-11-15 (kept for the 2026-12-28 rebuild). The port's native run (_Test26, 105 trades, 2023-2024, PF 1.056) is not used to tune this file.
// catalogue-default: the Cat. A2-32 kill (sigma-levels do not beat tick levels on the level study, or strategy lift < 0.05 R over the tick-space control) and the A2 generic kill
// (catalogue section 2.3), longs and shorts reported separately. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/A232Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified.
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
// Uncertainty: no run of the rebuild yet; the holdout is still sealed.
// No automatic retune. No autonomous live trading. A later parameter change is a new set, written offline.
//
// ## 21. Log diagnostics
// journalArm name: A232LE / A232SE.
// logSignal tag: A2-32
// Skip / flatten lines: A2-32 CFG / LEVELS / BREAK / SIGNAL / ARM / EXIT, and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the CFG, LEVELS and skip lines). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together, also rename the internal _A232Rules, _A232Levels, _A232Day, _A232Atr, _A232RollLatch, EA232SideRule and EA232Step.
// The pure rules (_A232Rules, _A232Levels, _A232Day, _A232Atr, _A232RollLatch) compile off-MC under A232_OFFMC for tests/A232Tests; the strategy class is behind #if !A232_OFFMC.
// No sandbox file derives from this class.
// IOG is disabled.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>A2-32 trade-direction filter, mapped from the strategy's nested ESide input (keeps the rules MultiCharts-free).</summary>
	internal enum EA232SideRule { Both, LongOnly, ShortOnly }
	/// <summary>One step of the A2-32 acceptance (spec 37 section 4 step 3): what a counted RTH 15-minute close did on one side.</summary>
	internal enum EA232Step { None, Counting, Reset, Signal }

	/// <summary>A2-32 rules that do not touch MultiCharts (spec 37 sections 3, 4, 5, 5a, 7, 8). tests/A232Tests compiles this file with A232_OFFMC.
	/// side is +1 for the long setup (upside break of an upper edge) and -1 for the short mirror (downside break of a lower edge).</summary>
	internal static class _A232Rules
	{
		public static readonly TimeSpan EntryStartEt = new TimeSpan(10, 0, 0);
		public const int FifteenMinutes = 15, ThirtyMinutes = 30, AtrLength = 14, AcceptCloses = 2;

		/// <summary>Section 2: the Data1 bar whose ET close minute is divisible by 15 ends a 15-minute bar.</summary>
		public static bool Is15Close(TimeSpan closeEt) { return closeEt.Minutes % FifteenMinutes == 0 && closeEt.Seconds == 0; }
		/// <summary>Section 3: the Data1 bar whose ET close minute is divisible by 30 ends a 30-minute bar.</summary>
		public static bool Is30Close(TimeSpan closeEt) { return closeEt.Minutes % ThirtyMinutes == 0 && closeEt.Seconds == 0; }

		/// <summary>Section 2 (B1): a 15-minute (or 30-minute) bar counts only when its ET close is an RTH value bar (strictly after 09:30, at or before the RTH
		/// value end) and its start (end - minutes) is at or after the RTH start, so a bar spanning 09:30 is not counted.</summary>
		public static bool RthBar(bool rthValueEnd, TimeSpan endEt, TimeSpan rthStart, int minutes)
		{
			return rthValueEnd && endEt - TimeSpan.FromMinutes(minutes) >= rthStart;
		}

		/// <summary>Section 4 step 3 (G10): the 15-minute close at exactly 10:00 ET counts.</summary>
		public static bool AfterEntryStart(TimeSpan closeEt) { return closeEt >= EntryStartEt; }

		/// <summary>Section 3: round a price to the tick away from the centre (upper edge up, lower edge down); a price already on a tick stays.</summary>
		public static double RoundAway(double price, double tick, bool up)
		{
			if (!(tick > 0) || double.IsNaN(price)) return price;
			double n = price / tick, r = Math.Round(n);
			if (Math.Abs(n - r) < 1e-7) return r * tick;
			return (up ? Math.Ceiling(n) : Math.Floor(n)) * tick;
		}

		/// <summary>Section 4 step 3 / 5a: the reference edge. Long: the lowest upper edge strictly above the previous 15-minute close; short: the highest lower
		/// edge strictly below it. NaN when there is none.</summary>
		public static double ReferenceEdge(int side, double prevClose, double[] upper, double[] lower)
		{
			double best = double.NaN;
			double[] edges = side > 0 ? upper : lower;
			if (edges == null || double.IsNaN(prevClose)) return best;
			for (int i = 0; i < edges.Length; i++)
			{
				double e = edges[i];
				if (double.IsNaN(e)) continue;
				if (side > 0) { if (e > prevClose && (double.IsNaN(best) || e < best)) best = e; }
				else { if (e < prevClose && (double.IsNaN(best) || e > best)) best = e; }
			}
			return best;
		}

		/// <summary>Section 4 step 3: a close strictly beyond the reference edge (long: close &gt; edge; short: close &lt; edge). A close on the edge does not count.</summary>
		public static bool Beyond(int side, double close, double edge) { return !double.IsNaN(edge) && (side > 0 ? close > edge : close < edge); }

		/// <summary>Section 5 / 5a: the structural stop, broken edge back inside by stopAtr x ATR(14, 30m). NaN when the ATR is not ready.</summary>
		public static double StructuralStop(int side, double edge, double stopAtr, double atr)
		{
			if (double.IsNaN(edge) || double.IsNaN(atr) || !(atr > 0)) return double.NaN;
			return edge - side * stopAtr * atr;
		}
		/// <summary>Section 5: stop-beyond-entry when the stop is not at least 1 tick beyond the planned entry on the loss side.</summary>
		public static bool StopBeyondEntry(int side, double entry, double stop, double tick)
		{
			if (double.IsNaN(stop) || double.IsNaN(entry)) return true;
			return side * (entry - stop) < tick - 1e-6 * tick;   // GX spec rev 1.4 §4.14.4 item 4: tick-relative, exact on grid prices for any tick size
		}
		/// <summary>Cost floor: a stop closer than floorDistance to the entry moves out to it; 0 (no cost row) leaves it unchanged.</summary>
		public static double Widen(int side, double entry, double stop, double floorDistance)
		{
			if (floorDistance > 0 && side * (entry - stop) < floorDistance) return entry - side * floorDistance;
			return stop;
		}
		/// <summary>True when the stop sits on the loss side of the entry.</summary>
		public static bool StopValid(int side, double entry, double stop) { return !double.IsNaN(entry) && !double.IsNaN(stop) && side * (entry - stop) > 0; }

		/// <summary>Section 5 / 5a: the next component centre in the trade direction: the lowest centre strictly above the planned entry (short: the highest
		/// strictly below). NaN when none (no-target).</summary>
		public static double Target(int side, double entry, double[] centres)
		{
			double best = double.NaN;
			if (centres == null) return best;
			for (int i = 0; i < centres.Length; i++)
			{
				double c = centres[i];
				if (double.IsNaN(c) || !(c > 0)) continue;
				if (side > 0) { if (c > entry && (double.IsNaN(best) || c < best)) best = c; }
				else { if (c < entry && (double.IsNaN(best) || c > best)) best = c; }
			}
			return best;
		}
		/// <summary>Section 5 (G11): the target is far enough when |target - entry| &gt;= minR x |entry - widened stop| (exactly minR R is accepted).</summary>
		public static bool FarEnough(int side, double entry, double widenedStop, double target, double minR)
		{
			if (double.IsNaN(target) || double.IsNaN(widenedStop)) return false;
			double risk = side * (entry - widenedStop), reward = side * (target - entry);
			return risk > 0 && reward >= minR * risk - 1e-9;
		}

		/// <summary>Section 4 step 2 (G10): the skip key for today's levels from the tracker result. null when usable.</summary>
		public static string LevelsKey(bool hasResult, bool ok, string reason, bool hasMix)
		{
			if (!hasResult) return "warmup";
			if (!ok)
			{
				if (reason == "insufficient window") return "insufficient-window";
				if (reason == "fit failed") return "fit-failed";
				return "warmup";   // "no sessions" and any other reason
			}
			return hasMix ? null : "fit-failed";
		}

		/// <summary>Section 4 step 7: Side filters the trade direction.</summary>
		public static bool SideAllows(EA232SideRule side, int tradeSide) { return side == EA232SideRule.Both || (side == EA232SideRule.LongOnly ? tradeSide > 0 : tradeSide < 0); }
		/// <summary>Section 4 step 6: the skips at the entry that use the day's attempt (size-0, no-target, stop-beyond-entry, side-off, and the sent entry);
		/// event-blackout, news and entry-cutoff keep it, as do the day-level roll-window and warmup skips.</summary>
		public static bool ConsumesAttempt(string key)
		{
			return key == null || key == "size-0" || key == "no-target" || key == "stop-beyond-entry" || key == "side-off" || key == "plan-rejected";
		}

		/// <summary>The invalid-input list of StartCalc (an Error line and no trades when not empty).</summary>
		public static List<string> InputProblems(double stopAtrLong, double stopAtrShort, double minTargetRLong, double minTargetRShort, int newsExitMinutes)
		{
			var bad = new List<string>();
			if (!(stopAtrLong > 0) || !(stopAtrShort > 0) || double.IsInfinity(stopAtrLong) || double.IsInfinity(stopAtrShort)) bad.Add("StopAtrLong / StopAtrShort must be > 0");
			if (!(minTargetRLong > 0) || !(minTargetRShort > 0) || double.IsInfinity(minTargetRLong) || double.IsInfinity(minTargetRShort)) bad.Add("MinTargetRLong / MinTargetRShort must be > 0");
			if (newsExitMinutes < 0 || newsExitMinutes > 120) bad.Add("NewsExitMinutes(" + newsExitMinutes.ToString(CultureInfo.InvariantCulture) + ") must be 0..120");
			return bad;
		}

		public static string Num(double v) { return double.IsNaN(v) ? "NaN" : v.ToString("0.####", CultureInfo.InvariantCulture); }
		public static string Hhmm(TimeSpan t) { return t.ToString(@"hh\:mm", CultureInfo.InvariantCulture); }
		public static string List(double[] a)
		{
			if (a == null) return "-";
			var s = new string[a.Length];
			for (int i = 0; i < a.Length; i++) s[i] = Num(a[i]);
			return string.Join(",", s);
		}
	}

	/// <summary>Today's component levels (spec 37 section 3): centres priorVwap + mu_k x sigmaHat and edges priorVwap + (mu_k +/- sd_k) x sigmaHat,
	/// edges rounded to the tick away from the centre. Built once per session from LastSigma.</summary>
	internal sealed class _A232Levels
	{
		public bool Ok { get; private set; }
		public string Key { get; private set; }
		public string Reason { get; private set; }
		public int K { get; private set; }
		public double[] Centres { get; private set; }
		public double[] Upper { get; private set; }
		public double[] Lower { get; private set; }
		public double SigmaHat { get; private set; }
		public double PriorVwap { get; private set; }

		public _A232Levels() { Clear(); }
		public void Clear()
		{
			Ok = false; Key = "warmup"; Reason = null; K = 0; SigmaHat = PriorVwap = double.NaN;
			Centres = Upper = Lower = new double[0];
		}

		/// <summary>Builds the levels from the tracker result fields (null result: hasResult false).</summary>
		public void Build(bool hasResult, bool ok, string reason, double[] mu, double[] sd, double priorVwap, double sigmaHat, double tick)
		{
			Clear();
			Reason = reason;
			bool hasMix = mu != null && sd != null && mu.Length > 0 && sd.Length >= mu.Length;
			Key = _A232Rules.LevelsKey(hasResult, ok, reason, hasMix);
			if (Key != null) return;
			if (!(sigmaHat > 0) || !(priorVwap > 0)) { Key = "fit-failed"; return; }
			int k = mu.Length;
			Centres = new double[k]; Upper = new double[k]; Lower = new double[k];
			for (int i = 0; i < k; i++)
			{
				Centres[i] = priorVwap + mu[i] * sigmaHat;
				Upper[i] = _A232Rules.RoundAway(priorVwap + (mu[i] + sd[i]) * sigmaHat, tick, true);
				Lower[i] = _A232Rules.RoundAway(priorVwap + (mu[i] - sd[i]) * sigmaHat, tick, false);
			}
			K = k; SigmaHat = sigmaHat; PriorVwap = priorVwap; Ok = true;
		}
	}

	/// <summary>The A2-32 day record (spec 37 section 4): the previous RTH 15-minute close, the upside and downside acceptance runs with their frozen
	/// reference edges, and the one attempt per trading day (both sides together).</summary>
	internal sealed class _A232Day
	{
		public DateTime Day { get; private set; }
		public bool Fed { get; set; }
		public bool HasPrev15 { get; private set; }
		public double Prev15 { get; private set; }
		public int UpCount { get; private set; }
		public int DnCount { get; private set; }
		public double UpEdge { get; private set; }
		public double DnEdge { get; private set; }
		public bool Used { get; private set; }
		public bool UsedLogged { get; set; }
		public bool LevelsLogged { get; set; }

		public _A232Day() { Reset(); Day = DateTime.MinValue; }

		/// <summary>Section 4 step 1: clears the acceptance counts, the frozen edges, the 15-minute state, the attempt flag and the fed flag.</summary>
		public void Reset()
		{
			Fed = false; HasPrev15 = false; Prev15 = double.NaN;
			UpCount = DnCount = 0; UpEdge = DnEdge = double.NaN;
			Used = false; UsedLogged = false; LevelsLogged = false;
		}

		/// <summary>A new Globex date resets the day; true on the change.</summary>
		public bool Roll(DateTime day)
		{
			if (day == Day) return false;
			Reset(); Day = day;
			return true;
		}

		public int Count(int side) { return side > 0 ? UpCount : DnCount; }
		public double Edge(int side) { return side > 0 ? UpEdge : DnEdge; }

		/// <summary>Section 4 step 3 / 5a: one counted RTH 15-minute close. Before 10:00 ET the close only becomes the previous close. Otherwise, when no run
		/// is counting on a side, the reference edge is frozen from the previous close; a close strictly beyond it counts, any other close ends the run and
		/// clears the frozen edge. Signal when the count reaches 2 (the second bar is the signal bar).</summary>
		public EA232Step FifteenMinute(int side, TimeSpan closeEt, double close, double[] upper, double[] lower)
		{
			EA232Step step = EA232Step.None;
			if (_A232Rules.AfterEntryStart(closeEt))
			{
				int count = Count(side);
				double edge = Edge(side);
				if (count == 0)
					edge = HasPrev15 ? _A232Rules.ReferenceEdge(side, Prev15, upper, lower) : double.NaN;
				if (_A232Rules.Beyond(side, close, edge))
				{
					count++;
					step = count >= _A232Rules.AcceptCloses ? EA232Step.Signal : EA232Step.Counting;   // the second close and, while the run holds and the attempt is kept, later closes
				}
				else
				{
					if (count > 0) step = EA232Step.Reset;
					count = 0; edge = double.NaN;
				}
				Set(side, count, edge);
			}
			return step;
		}

		/// <summary>Stores the counted RTH 15-minute close as the previous close for the next bar (called after both sides ran).</summary>
		public void CloseFifteen(double close) { Prev15 = close; HasPrev15 = true; }

		private void Set(int side, int count, double edge)
		{
			if (side > 0) { UpCount = count; UpEdge = edge; }
			else { DnCount = count; DnEdge = edge; }
		}

		public void Spend() { Used = true; }
	}

	/// <summary>ATR(14, 30m) (spec 37 section 3): complete RTH 30-minute bars built from closed RTH Data1 bars; the simple mean of the true ranges of the
	/// last 14 complete bars, NaN until 14 exist. Run state across days (cleared in StartCalc).</summary>
	internal sealed class _A232Atr
	{
		private readonly List<double> m_tr = new List<double>();
		private bool m_open;
		private double m_h, m_l, m_c;
		private double m_prevClose = double.NaN;
		public int Bars { get; private set; }

		public void Clear() { m_tr.Clear(); m_open = false; m_h = m_l = m_c = double.NaN; m_prevClose = double.NaN; Bars = 0; }
		/// <summary>Drops a 30-minute bar still open at the day change (never completed).</summary>
		public void DropOpen() { m_open = false; }

		/// <summary>Adds one closed RTH Data1 bar; true when it completes a counted RTH 30-minute bar.</summary>
		public bool Add(TimeSpan closeEt, bool counted30, double high, double low, double close)
		{
			m_h = m_open ? Math.Max(m_h, high) : high;
			m_l = m_open ? Math.Min(m_l, low) : low;
			m_c = close; m_open = true;
			if (!_A232Rules.Is30Close(closeEt)) return false;
			bool done = counted30;
			if (done)
			{
				double tr = m_h - m_l;
				if (!double.IsNaN(m_prevClose)) tr = Math.Max(tr, Math.Max(Math.Abs(m_h - m_prevClose), Math.Abs(m_l - m_prevClose)));
				m_tr.Add(tr);
				while (m_tr.Count > _A232Rules.AtrLength) m_tr.RemoveAt(0);
				m_prevClose = m_c;
				Bars++;
			}
			m_open = false;
			return done;
		}

		public double Atr
		{
			get
			{
				if (m_tr.Count < _A232Rules.AtrLength) return double.NaN;
				double s = 0;
				for (int i = 0; i < m_tr.Count; i++) s += m_tr[i];
				return s / m_tr.Count;
			}
		}
	}

	/// <summary>The roll latch (spec 37 section 3, Rev 1.1 B3, Rev 1.2 R1): rollResetOn(1) seen on any closed Data1 bar since the last tracker feed.
	/// Survives the day reset; cleared after the feed and in StartCalc.</summary>
	internal sealed class _A232RollLatch
	{
		public bool Latched { get; private set; }
		public void Clear() { Latched = false; }
		/// <summary>Step 0a, on every closed Data1 bar before the feed.</summary>
		public void Observe(bool rollReset) { if (rollReset) Latched = true; }
		/// <summary>The feed: returns the latched flag and clears it.</summary>
		public bool TakeForFeed() { bool v = Latched; Latched = false; return v; }
	}
}

#if !A232_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _A2_32_SigmaMixture : _VolumeProfileFuturesBase
	{
		// Spec 37 section 8.1: typed nested enum.
		public enum ESide { Both, LongOnly, ShortOnly }      // default Both (locked section 14 item 7)

		private const string ID = "A2-32";
		private const string RulesVersion = "spec37-rev1.2";

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public ESide Side { get; set; }
		[Input] public double StopAtrLong { get; set; }
		[Input] public double StopAtrShort { get; set; }
		[Input] public double MinTargetRLong { get; set; }
		[Input] public double MinTargetRShort { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		public _A2_32_SigmaMixture(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Side = ESide.Both;
			StopAtrLong = 0.3; StopAtrShort = 0.3;
			MinTargetRLong = 1.2; MinTargetRShort = 1.2;
			NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "A2"; } }

		private IOrderMarket m_le, m_se;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_invalid, m_cfgLogged, m_floorResolved;
		private int m_floorTicks;
		private _GmmProfileTracker m_gmm;
		private readonly _A232RollLatch m_rollLatch = new _A232RollLatch();
		private readonly _A232Day m_day = new _A232Day();
		private readonly _A232Atr m_atr = new _A232Atr();
		private readonly _A232Levels m_levels = new _A232Levels();

		// A market entry was sent on the previous bar (the unfilled check drops the GX arm).
		private bool m_sent;
		private int m_q;
		// The frozen GX stop of the last plan (1 R of the EXIT line).
		private double m_planStop = double.NaN;

		// Trade state.
		private bool m_inTrade;
		private int m_side, m_tradeQty;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR;

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			ProfileStats.enabled = true;
			NeedsDaily = true; DailyConfig.dataStream = 2;   // spec 37 section 2 (G11): the daily series is Data2, read by ThreeCap through AdvDataStream = 2
			GxOrderPrefix = "A232"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650)
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A232LE", EOrderAction.Buy));
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A232SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			NeedsDaily = true; DailyConfig.dataStream = 2;   // spec 37 section 2 (G11): re-applied before base.StartCalc, which reads NeedsDaily
			ProfileStats.enabled = true;
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _A232Rules.InputProblems(StopAtrLong, StopAtrShort, MinTargetRLong, MinTargetRShort, NewsExitMinutes);
			if (!Enum.IsDefined(typeof(ESide), Side)) bad.Add("Side is not a defined ESide");
			if (bad.Count > 0)
			{
				m_invalid = true;
				trace(ETraceLevel.Error, ID + " Error: invalid inputs, no trades this run: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_invalid = false; m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false;
			m_gmm = new _GmmProfileTracker(tickSize());   // recreated on a recalc: the session history starts clean
			m_rollLatch.Clear(); m_day.Reset(); m_day.Roll(DateTime.MinValue); m_atr.Clear(); m_levels.Clear();
			m_sent = false; m_q = 0; m_planStop = double.NaN;
			resetTrade();
		}

		private void resetTrade()
		{
			m_inTrade = false; m_side = 0; m_tradeQty = 0;
			m_fill = 0; m_mfe = 0; m_mae = 0; m_oneR = 0;
		}

		// Coder 2026-11-22 (owner 22:50 CT): catalogue 2.1 "no new entries after 15:30" as the NoEntryMinutesBeforeFlat input (default 25; 0 = off).
		private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }   // #146 date-aware cutoff

		/// <summary>Spec 37 section 4 intra-bar order: (0) the day reset; (0a) the roll latch; (1) the tracker feed at the RTH value end, the 30-minute ATR
		/// builder and the 15-minute close detection; (2) GxMinutesToNews, GxInvalidate cleared when flat, exitBar; (3) the unfilled-entry disarm;
		/// (4) the 15-minute close; (5) the setup and entry.</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();
			DateTime et = ToEastern(Bars.Time[0]);
			TimeSpan closeEt = et.TimeOfDay;
			DateTime day = GlobexDate(Bars.Time[0]);
			if (m_day.Roll(day)) { newDay(); m_atr.DropOpen(); }          // (0) day reset (the roll latch survives it)
			m_rollLatch.Observe(rollResetOn(1));                          // (0a) before the tracker feed on this same bar (Rev 1.2 R1)
			bool rthBar = IsRthValueBarEt(et);                            // RTH by ET close time (Batch 6 B1), never IsRth()
			if (rthBar) m_atr.Add(closeEt, _A232Rules.RthBar(true, closeEt, m_rthStart, _A232Rules.ThirtyMinutes), Bars.High[0], Bars.Low[0], Bars.Close[0]);   // (1)
			feedTracker(day);                                             // (1)
			bool is15 = !(et.Minute % 15 != 0) && et.Second == 0;   // the Data1 bar whose ET close minute is divisible by 15 ends a 15-minute bar
			bool counted15 = is15 && _A232Rules.RthBar(rthBar, closeEt, m_rthStart, _A232Rules.FifteenMinutes);

			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos);
			if (pos != 0) track();
			else if (GxInvalidate) GxInvalidate = false;                  // (2) cleared whenever flat
			GxMinutesToNews = minutesToNews();
			exitBar();
			if (pos != 0) afterExitBar();
			else
			{
				if (m_inTrade) onFlat();
				// (3) A market entry sent on the previous bar and still flat did not fill (or filled and stopped on its fill bar): an unfilled entry
				// must not leave GX armed while flat. Before any early return.
				if (m_sent) { m_sent = false; if (GxArmed) { exitDisarm(); logSkip("unfilled", "the market entry sent on the previous bar did not fill: GX arm dropped (the day stays used)"); } }
			}
			if (!counted15 || m_invalid) return;                          // (4)
			fifteenClose(day, closeEt, Bars.Close[0], pos);               // (5)
		}

		/// <summary>Section 3: at the day's RTH value end (Session.rthComplete first true, once per day) feed the day's RTH bars with the latched roll flag,
		/// fit the levels, then clear the latch. A day without RTH bars is not fed and keeps the latch for the next fed RTH session.</summary>
		private void feedTracker(DateTime day)
		{
			SessionStats s = Session;
			if (s == null || !s.rthComplete || m_day.Fed || m_gmm == null) return;
			m_day.Fed = true;
			List<RingBar> bars = SessionBars(day, true);
			if (bars == null || bars.Count == 0) return;
			bool roll = m_rollLatch.TakeForFeed();
			m_gmm.OnSessionClose(day, bars, roll);
			m_gmm.Levels();
			if (journalOn())
			{
				SigmaMixtureResult r = m_gmm.LastSigma;
				trace(ETraceLevel.Journal, ID + " FEED day(" + dayText(day) + ") bars(" + bars.Count + ") roll(" + roll + ") sigma(" + (r == null ? "none" : r.ok ? "ok K " + (r.mix != null ? r.mix.K : 0) : r.reason) + ")");
			}
		}

		/// <summary>A new trading day: a GX arm left from an unfilled entry is dropped.</summary>
		private void newDay()
		{
			if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
			m_sent = false;
		}

		private EA232SideRule sideRule() { return Side == ESide.LongOnly ? EA232SideRule.LongOnly : Side == ESide.ShortOnly ? EA232SideRule.ShortOnly : EA232SideRule.Both; }
		private static string dayText(DateTime day) { return day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }

		/// <summary>Section 4 step 2: today's levels are LastSigma (computed at the prior RTH session's close). Logged once per session.</summary>
		private void readLevels(DateTime day)
		{
			SigmaMixtureResult r = m_gmm != null ? m_gmm.LastSigma : null;
			bool hasMix = r != null && r.mix != null && r.mix.model != null;
			m_levels.Build(r != null, r != null && r.ok, r != null ? r.reason : null, hasMix ? r.mix.mu : null, hasMix ? r.mix.sd : null,
				r != null ? r.priorVwap : double.NaN, r != null ? r.sigmaHat : double.NaN, tickSize());
			if (m_day.LevelsLogged) return;
			m_day.LevelsLogged = true;
			if (!traceOn(ETraceLevel.Info)) return;
			if (m_levels.Ok)
				trace(ETraceLevel.Info, ID + " LEVELS day(" + dayText(day) + ") K(" + m_levels.K + ") centres(" + _A232Rules.List(m_levels.Centres) + ") edges(" + edgesText()
					+ ") sigmaHat(" + _A232Rules.Num(m_levels.SigmaHat) + ") priorVwap(" + _A232Rules.Num(m_levels.PriorVwap) + ")");
			else
				trace(ETraceLevel.Info, ID + " LEVELS day(" + dayText(day) + ") none(" + m_levels.Key + (m_levels.Reason != null ? ": " + m_levels.Reason : "") + ")");
		}

		private string edgesText()
		{
			var s = new List<string>();
			for (int i = 0; i < m_levels.K; i++) s.Add(_A232Rules.Num(m_levels.Lower[i]) + "/" + _A232Rules.Num(m_levels.Upper[i]));
			return string.Join(",", s.ToArray());
		}

		/// <summary>Section 4 steps 2-5 on a counted RTH 15-minute close.</summary>
		private void fifteenClose(DateTime day, TimeSpan closeEt, double close, int pos)
		{
			readLevels(day);
			if (!m_levels.Ok)
			{
					if (_A232Rules.AfterEntryStart(closeEt)) logSkip(m_levels.Key, "day " + dayText(day) + ": no sigma-space levels today (" + (m_levels.Reason ?? "no result") + ")");
				m_day.CloseFifteen(close);
				return;
			}
			EA232Step up = m_day.FifteenMinute(+1, closeEt, close, m_levels.Upper, m_levels.Lower);
			EA232Step dn = m_day.FifteenMinute(-1, closeEt, close, m_levels.Upper, m_levels.Lower);
			m_day.CloseFifteen(close);
			if (up == EA232Step.Signal && journalOn())
				trace(ETraceLevel.Journal, ID + " BREAK side(1) time(" + _A232Rules.Hhmm(closeEt) + ") close(" + _A232Rules.Num(close) + ") edge(" + _A232Rules.Num(m_day.UpEdge) + ")");
			if (dn == EA232Step.Signal && journalOn())
				trace(ETraceLevel.Journal, ID + " BREAK side(-1) time(" + _A232Rules.Hhmm(closeEt) + ") close(" + _A232Rules.Num(close) + ") edge(" + _A232Rules.Num(m_day.DnEdge) + ")");
			if (up == EA232Step.Signal) { signalBar(+1, day, closeEt, close, pos); if (m_day.Used || StrategyInfo.MarketPosition != 0) return; }
			if (dn == EA232Step.Signal) signalBar(-1, day, closeEt, close, pos);
		}

		private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }   // spec 37 section 4 step 5

		/// <summary>The entry gates of spec 37 section 4 step 5: null when open, else the skip key.</summary>
		private string gateKey(int side, DateTime day)
		{
			if (!_A232Rules.SideAllows(sideRule(), side)) return "side-off";
			if (rollDay(day)) return "roll-window";
			if (EventBlackout) return "event-blackout";
			if (newsWindow()) return "news";
			if (!entryOpen()) return "entry-cutoff";
			return null;
		}

		private string gateDetail(string key, int side, DateTime day)
		{
			TimeSpan et = ToEastern(Bars.Time[0]).TimeOfDay;
			if (key == "side-off") return "Side(" + Side + ") blocks side(" + side + ")";
			if (key == "roll-window") return "trading day " + dayText(day) + " is a roll-window day (IsRollWindow || rollOn(1))";
			if (key == "event-blackout") return "tier-1 blackout -2/+10 at " + _A232Rules.Hhmm(et) + " ET";
			if (key == "news") return "minutesTo(" + _A232Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + ")";
			return "bar " + _A232Rules.Hhmm(et) + " ET at or after the entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + ")";
		}

		// ---- signal and entry (spec 37 sections 4 steps 4-6, 5, 5a) ----

		private void signalBar(int side, DateTime day, TimeSpan closeEt, double close, int pos)
		{
			double entry = close, tick = orderTick();
			double edge = m_day.Edge(side);
			if (m_day.Used)
			{
				if (!m_day.UsedLogged) { m_day.UsedLogged = true; logSkip("attempt-used", "side(" + side + ") at " + _A232Rules.Hhmm(closeEt) + " ET: the day's attempt was already used (one attempt per day)"); }
				return;
			}
			if (StrategyInfo.MarketPosition != 0) { logSkip("position-open", "side(" + side + ") at " + _A232Rules.Hhmm(closeEt) + " ET: a position is open"); return; }
			string g = gateKey(side, day);
			if (g != null && !_A232Rules.ConsumesAttempt(g)) { logSkip(g, "side(" + side + ") " + gateDetail(g, side, day) + ": the attempt is kept"); return; }
			double atr = m_atr.Atr;
			if (double.IsNaN(atr)) { logSkip("warmup", "side(" + side + ") ATR(14, 30m) not ready (" + m_atr.Bars + " complete RTH 30-minute bars): the attempt is kept"); return; }
			m_day.Spend();   // section 4 step 6: the entry, or a side-off / stop-beyond-entry / no-target / size-0 skip, uses the day's attempt
			double structural = roundPx(EPriceRole.Stop, side > 0, _A232Rules.StructuralStop(side, edge, side > 0 ? StopAtrLong : StopAtrShort, atr));   // GX spec rev 1.4 §4.14.4 step 2: the structural stop away from the entry
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, side > 0, _A232Rules.Widen(side, entry, structural, m_floorTicks * tick));   // GX spec rev 1.4 §4.14.4 step 3: the widened stop re-rounded
			double target = roundPx(EPriceRole.Target, side > 0, _A232Rules.Target(side, entry, m_levels.Centres));   // GX spec rev 1.4 §4.14.4 step 5: the target away from the entry
			double minR = side > 0 ? MinTargetRLong : MinTargetRShort;
			var ctx = new Dictionary<string, string> { { "edge", _A232Rules.Num(edge) }, { "atr30m", _A232Rules.Num(atr) }, { "sigmaHat", _A232Rules.Num(m_levels.SigmaHat) }, { "time", _A232Rules.Hhmm(closeEt) } };
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " SIGNAL side(" + side + ") time(" + _A232Rules.Hhmm(closeEt) + ") entry(" + _A232Rules.Num(entry) + ") edge(" + _A232Rules.Num(edge) + ") atr30m(" + _A232Rules.Num(atr)
					+ ") stop(" + _A232Rules.Num(structural) + ") widenedStop(" + _A232Rules.Num(widened) + ") target(" + _A232Rules.Num(target) + ")");
			if (g != null) { logSkip(g, "side(" + side + ") " + gateDetail(g, side, day) + ": the day is used"); signal(side, entry, double.NaN, ctx, false); return; }
			double bpvS = 0; try { bpvS = Bars.Info.BigPointValue; } catch (Exception) { }   // GX spec rev 1.4 §4.14.4 step 4: StopOk on the rounded structural and the rounded widened stop before proposeSize; bpvS is for risk$/ct on the skip line
			if (_A232Rules.StopBeyondEntry(side, entry, structural, tick) || _A232Rules.StopBeyondEntry(side, entry, widened, tick)) { logSkip("stop-beyond-entry", "side(" + side + ") entry(" + _A232Rules.Num(entry) + ") structuralStop(" + _A232Rules.Num(structural) + ") stop(" + _A232Rules.Num(widened) + ") not at least 1 tick beyond the entry" + ((!(double.IsNaN(widened) || double.IsInfinity(widened)) && side * (entry - widened) > 0) ? " risk$/ct(" + _A232Rules.Num(Math.Abs(entry - widened) * bpvS) + ")" : (!(double.IsNaN(structural) || double.IsInfinity(structural)) && side * (entry - structural) > 0) ? " risk$/ct(" + _A232Rules.Num(Math.Abs(entry - structural) * bpvS) + ")" : (double.IsNaN(widened) || double.IsInfinity(widened)) && (double.IsNaN(structural) || double.IsInfinity(structural)) ? " risk$/ct(n/a: no stop)" : " risk$/ct(n/a: stop on the wrong side of the entry)") + ": the day is used"); signal(side, entry, double.NaN, ctx, false); return; }
			if (double.IsNaN(target)) { logSkip("no-target", "side(" + side + ") entry(" + _A232Rules.Num(entry) + ") no component centre beyond the entry: the day is used"); signal(side, entry, widened, ctx, false); return; }
			if (!_A232Rules.FarEnough(side, entry, widened, target, minR))
			{
				double bpv0 = 0; try { bpv0 = Bars.Info.BigPointValue; } catch (Exception) { }
				logSkip("no-target", "side(" + side + ") target(" + _A232Rules.Num(target) + ") distance(" + _A232Rules.Num(Math.Abs(target - entry)) + ") < MinTargetR(" + _A232Rules.Num(minR) + ") x risk(" + _A232Rules.Num(Math.Abs(entry - widened)) + ") risk$/ct(" + _A232Rules.Num(Math.Abs(entry - widened) * bpv0) + "): the day is used");
				signal(side, entry, widened, ctx, false); return;
			}
			marketEntry(side, entry, structural, widened, target, ctx);
		}

		/// <summary>Section 4 step 4: market next bar, exitPlan in the same CalcBar with the signal close as the planned entry.</summary>
		private void marketEntry(int side, double entry, double structural, double widened, double target, Dictionary<string, string> ctx)
		{
			if (!_A232Rules.StopValid(side, entry, structural)) { double bpvS = 0; try { bpvS = Bars.Info.BigPointValue; } catch (Exception) { } logSkip("plan-rejected", "side(" + side + ") entry(" + _A232Rules.Num(entry) + ") stop(" + _A232Rules.Num(structural) + ") on the wrong side" + (double.IsNaN(structural) || double.IsInfinity(structural) ? " risk$/ct(n/a: no stop)" : !(side * (entry - structural) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _A232Rules.Num(Math.Abs(entry - structural) * bpvS) + ")")); signal(side, entry, double.NaN, ctx, false); return; }
			m_q = proposeSize(side, entry, structural, widened);
			if (m_q < 1) { sizeZero(side, entry, widened); signal(side, entry, widened, ctx, false); return; }
			configureGx(entry, target);
			GxInvalidate = false;
			string name = side > 0 ? "A232LE" : "A232SE";
			ExitMarket mkt = market(structural);
			double gxStop = exitPlan(side > 0, entry, structural, m_q, mkt, name);
			if (double.IsNaN(gxStop)) { logSkip("plan-rejected", "side(" + side + ") GX exitPlan rejected the plan: the day is used"); signal(side, entry, widened, ctx, false); return; }
			if (side > 0) (entryOpen() ? m_le : null)?.Send(m_q);
			else (entryOpen() ? m_se : null)?.Send(m_q);
			m_sent = true;
			m_planStop = gxStop;
			armed(name, side, entry, structural, gxStop, target, m_q, ctx);
		}

		// ---- GX (spec 37 section 5) ----

		private void configureGx(double entry, double target)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = ETargetMode.SingleTarget;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			GxConfig.FinalTargetValue = Math.Abs(target - entry);   // locked item 4: the next component centre, as a points distance from the planned entry
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = -1;   // the default flat-by (GX resolves -1 from the regular session: 15:55 ET, early-close aware); no overnight hold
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
			mkt.EntryStop = structural; mkt.SignalLow = Bars.Low[0]; mkt.SignalHigh = Bars.High[0];   // the signal Data1 bar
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
			m_oneR = double.IsNaN(m_planStop) ? 0 : Math.Abs(m_fill - m_planStop);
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
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _A232Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") fillR$(" + _A232Rules.Num(rDollars) + ") pnl$(" + _A232Rules.Num(pnl) + ")");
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

		private void armed(string name, int side, double entry, double structural, double widened, double target, int q, Dictionary<string, string> ctx)
		{
			ctx["target"] = _A232Rules.Num(target);
			signal(side, entry, widened, ctx, true);
			if (!journalOn()) return;
			journalArm(name, entry, widened, target, ctx);
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			trace(ETraceLevel.Journal, ID + " ARM " + name + " side(" + side + ") entry(" + _A232Rules.Num(entry) + ") stop(" + _A232Rules.Num(structural) + ") widenedStop(" + _A232Rules.Num(widened) + ") target(" + _A232Rules.Num(target)
				+ ") qty(" + q + ") R$(" + _A232Rules.Num(q * Math.Abs(entry - widened) * bpv) + ") floorTicks(" + m_floorTicks + ")");
		}

		private void sizeZero(int side, double entry, double widened)
		{
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			logSkip("size-0", "side(" + side + ") entry(" + _A232Rules.Num(entry) + ") widenedStop(" + _A232Rules.Num(widened) + ") risk$/ct(" + _A232Rules.Num(Math.Abs(entry - widened) * bpv) + ") (see the SIZE line for the binding cap): the day is used");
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
			ensureFloor();   // the CFG line reports the floor; an unknown floor throws here, on the first closed bar
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") stopAtr(" + _A232Rules.Num(StopAtrLong) + "/" + _A232Rules.Num(StopAtrShort)
				+ ") minTargetR(" + _A232Rules.Num(MinTargetRLong) + "/" + _A232Rules.Num(MinTargetRShort)
				+ ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ") daily(Data" + DailyConfig.dataStream + ") session(flat-by 15:55 ET, cut-off " + NoEntryMinutesBeforeFlat + " min) newsExitMin("
				+ (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off") + ") sizing(" + SizingMode + " risk " + _A232Rules.Num(RiskPct) + " advDs " + AdvDataStream
				+ ") family(" + PortfolioFamily + ")");
		}

		private double minutesToNews()
		{
			if (NewsExitMinutes <= 0) return double.NaN;
			try { var e = EventCalendar; return e != null ? e.MinutesTo(EEventTier.T1) : double.NaN; } catch (Exception) { return double.NaN; }
		}

		/// <summary>Prog 7.6: 0 &lt; MinutesTo(T1) &lt; NewsExitMinutes + bar minutes blocks new entries.</summary>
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
