// ## 1. Identity
// Catalogue ID: A2-11
// ID mapping: A2-11 -> _A2_11_PriorDayVwap.Strategy.CS (class _A2_11_PriorDayVwap).
// Name: A2-11 prior-day VWAP static-level acceptance
// Header version: 2
// Rules version: specs/strategies/35-a2-11-prior-day-vwap-static-acceptance.md Rev 1.3 (locked 2026-12-27). Full-spec rebuild in place of the 2026-11-15 sandbox port.
// Study class: _A2_11_PriorDayVwap
// File: sandbox/_A2_11_PriorDayVwap.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/35-a2-11-prior-day-vwap-static-acceptance.md Rev 1.3 (catalogue A2-11, sections 2.1-2.3; VW / A2 from Telonics: pdVWAP reach-first 51.18%).
// Taken from the source: pdVWAP = the prior trading day's RTH VWAP (RTH value bars only, latched at that day's RTH value end), the RTH open strictly below pdVWAP,
// AcceptBars (2) consecutive closed RTH 15-minute Data2 closes strictly above pdVWAP, the first completed RTH 5-minute higher low above pdVWAP (cancelled by a 5-minute
// close back below pdVWAP), a 1-minute close above the HL bar high (market next bar), stop HL low - 1 tick (cost-floored), target the nearer of the prior RTH high and the
// prior VAH when at least MinTargetRLong (1.0) R away, flat by 15:55 ET, one attempt per day, the short side a mechanical mirror (Side Both).
// Research assumption: none beyond the locked spec. The port (Session-slot CurrentVwap1 with overnight bars, IsRth() gating, hostGate / entryCutoff, host exit
// orders, FlatBy 15:55 field) is replaced; file and class name kept (section 14 item 9).
//
// ## 3. Hypothesis
// Mechanism: once price has accepted back above yesterday's RTH VWAP (the day's average cost), the longs who bought yesterday are back in profit and there is less
// overhead supply (catalogue A2-11 "Why it might work", a hypothesis). The short side is the mirror below pdVWAP.
// Link: specs/strategies/35-a2-11-prior-day-vwap-static-acceptance.md section 1. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: long: the RTH open is strictly below pdVWAP; AcceptBars consecutive closed RTH 15-minute Data2 closes strictly above pdVWAP latch acceptance; then the first
// completed RTH 5-minute bar (built from Data1) whose low is strictly above pdVWAP and strictly above the previous completed 5-minute low is the HL bar; then the first
// closed RTH 1-minute Data1 close strictly above the HL bar high, from 09:45 ET, is the signal (market long A211LE). A completed 5-minute close below pdVWAP before the
// trigger cancels the HL (a new HL may form; acceptance stays latched). The short mirror is section 5a of the spec (open above, closes below, LH, close below the LH low).
// Management: none by the host. GX holds the stop, the target and the flat-by exit.
// Exit: GX stop A211LS / A211SS, target A211LT / A211ST (points from the planned entry), market exits A211LX / A211SX (FLATBY, NEWS).
// The host sends no exit order of its own; exitPlan is called in the same CalcBar as the entry Send, with the signal close as the planned entry.
//
// ## 5. Timing
// Signal evaluated: closed bars only. CalcBar returns unless Bars.Status is EBarState.Close. The 15-minute acceptance runs once per new closed Data2 bar (HtfClosedBar(2, ...));
// the pdVWAP accumulator, the 5-minute builder and the 1-minute trigger run on Data1.
// Intra-bar order (spec 35 section 4, PS-19:503-517): (0) the day reset; (1) the RTH VWAP accumulator, the pdVWAP latch at the RTH value end and the 5-minute builder;
// (2) GxMinutesToNews = minutesToNews(), GxInvalidate cleared when flat, exitBar(); (3) the unfilled-entry disarm; (4) the Data2 guard (logMissingData);
// (5) the new closed 15-minute bar flag; (6) the day open, acceptance, HL and the trigger / entry.
// Order sent: market next bar A211LE / A211SE on the signal Data1 bar.
// Can fill: the next Data1 bar. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: one attempt per trading day, both sides together. The attempt is used when the entry is sent, or by a side-off, roll-window, entry-cutoff, stop-beyond-entry,
// no-target or size-0 skip at the trigger. An event-blackout or news skip on the trigger bar does not use it (spec Rev 1.1 G11): a later trigger the same day may still enter.
// Same session after a stop: no.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; @NQ as the replication. Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 15-minute. Data3 = 1-day (AdvDataStream).
// Data1: @ES 1-minute, dxFeed continuous unadjusted, 24h Globex template (pdVWAP, the 5-minute HL bars, the trigger, the Own RTH profiles and GX). Tests use data through 2024-12-31 only.
// Data2: @ES 15-minute, same symbol and template (owner rule: Data2 = native timeframe). Read through HtfClosedBar only, for the acceptance closes.
// Further series: Data3 = @ES 1-day for the ThreeCap ADV cap (the research chart sets AdvDataStream = 3; the input default stays 0 = not set). NeedsDaily = false (no rule reads M-DAILY).
// Warmup: pdVWAP needs one completed RTH day after the run start; the target needs Session.priorRthHigh / priorRthLow or a completed prior RTH Own profile.
//
// ## 9. Entry and filters
// All of these must be true: a latched pdVWAP from an earlier trading day not across a roll splice, the RTH open strictly on the setup side of pdVWAP, acceptance,
// an HL (LH), the trigger close, the day's attempt unused, the Side input allows the side, not a roll-window day or the first session after a splice
// (IsRollWindow(day) || rollOn(1), rollOn(1) / rollResetOn(1) latched on every closed Data1 bar), no EventBlackout, not inside the NewsExitMinutes window, the entry cut-off
// open, a stop at least 1 tick beyond the entry, a target at least MinTargetR x risk away and a sizer q of at least 1.
// Skip when: warmup, open-not-below, pd-crosses-roll, no-target, stop-beyond-entry, roll-window, news, event-blackout, side-off, size-0, attempt-used, position-open,
// unfilled, entry-cutoff, opening-block, plan-rejected (rate-limited Info lines through logSkip).
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it (catalogue 2.1, early closes included).
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, entry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview §7.8.1), or FixedContracts in the mechanics mode. Every entry order sends q; GX plans q lots.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a rate-limited size-0 line, never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: A211LE / A211SE (market next bar), Contracts.UserSpecified with q in Send, through entryOpen().
// Exit orders: GX only (prefix A211, createGxOrders): A211LS / A211SS stop, A211LT / A211ST target, A211LX / A211SX market exits, A211LF / A211SF and A211LT1 / A211ST1 (unused).
// Fill assumption: next bar for a market order. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: exitBar on every closed Data1 bar (GxMinutesToNews = minutesToNews() first). No break-even, no trail, no partial, no adds.
//
// ## 13. Exits
// Hard stop: long HL low - 1 tick (short: LH high + 1 tick), widened to the cost floor when closer; GX EntryProvided.
// Target: GX SingleTarget, FinalTargetUnit Points, FinalTargetValue = |target - planned entry|; long target = the nearer of Session.priorRthHigh and the prior VAH above the
// entry (short: priorRthLow and the prior VAL below), the prior VAH / VAL unusable when the prior RTH profile spans a roll splice; skipped (no-target) when none, or when
// target - entry < MinTargetRLong x (entry - widened stop).
// Time exit: flat by 15:55 ET (GxConfig.SessionExit = FlatBy, FlatByHHMM = -1, early close RTH close - 5 min). No overnight hold.
// Invalidation: none by the host (GxInvalidate stays false). A market entry that did not fill drops the GX arm on the next bar (exitDisarm).
//
// ## 14. Regimes
// Suitable: RTH days that open on the far side of pdVWAP and accept back through it.
// Unsuitable: roll-window days and the first session after a splice, a pdVWAP session across a splice, tier-1 news windows.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "A2").
// Engines enabled: F-PROF (DevelopingSource Own, OwnProfileWindow Rth, PriorRthProfile vah / val), F-SESS (Session.rthOpen, rthComplete, priorRthHigh / priorRthLow,
// tradingDayKey, IsRthValueBarEt), M-MTF (HtfStreams = Data2), M-EVENT (T1 -2/+10), embedded GX. pdVWAP is a strategy-local accumulator (not the Session VWAP slot).
// _TodNormaliser, _DvpEngine, M-DAILY and PriceAction are not used.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, contract years 2000-2035, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10 (no flatten). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; 15-minute bars are read through HtfClosedBar only; pdVWAP is latched at the PRIOR day's RTH value end.
// Repaint: Not applicable (closed bars only).
// Survivorship: Not applicable
// Rolls: no entry on a roll-window day or the first session after a splice; pdVWAP from a session across a splice is not used (pd-crosses-roll, ResetBars); a prior
// profile across a splice makes the prior VAH / VAL unusable (prior.crossesRoll || profileCrossesRoll(prior): PriorRthProfile() does not stamp crossesRoll).
// Data quality: Not yet verified on a chart.
// Other: RTH bars are tested by ET close time (IsRthValueBarEt), never IsRth(): the 09:30 bar is not an RTH value bar; a 15-minute bar counts only when its start
// (end - 15 min) is at or after the RTH start.
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core is fixed; the registered sweep is AcceptBars {Two, Three} (2 cells), per side.
//
// Input: Side
// Purpose: trade-direction filter (spec 35 section 4 step 9; locked, section 14 item 7).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly skips a short trigger and ShortOnly a long one with a rate-limited side-off Info line; the blocked trigger still uses the day's attempt (section 4 step 7).
// Interactions: the day's side comes from the RTH open against pdVWAP (below: long, above: short); Side filters it at the trigger.
// Fixed or research-tuned: fixed
//
// Input: AcceptBars
// Purpose: the number of consecutive closed RTH 15-minute closes beyond pdVWAP that latch acceptance (catalogue A2-11; locked, section 14 item 2).
// Default: Two
// Units: enum EAcceptBars { Two, Three } (15-minute Data2 bars)
// Range: Two, Three
// Effect: acceptance latches for the day when the count of consecutive closes strictly beyond pdVWAP reaches 2 (Three: 3); a close at or through pdVWAP resets the count.
// Interactions: Data2 must be 15-minute; the HL is looked for only after acceptance.
// Fixed or research-tuned: research-tuned (sweep axis Two / Three, 2 cells)
//
// Input: MinTargetRLong / MinTargetRShort
// Purpose: the minimum target distance in R (catalogue A2-11 "if >= 1 R away, else skip"; locked, section 14 item 6).
// Default: 1.0
// Units: R multiple (target distance / (planned entry - widened stop)), not a percentage
// Range: greater than 0; an invalid value logs an Error and the run takes no trades.
// Effect: the trade is skipped (no-target) when the nearer target is less than MinTargetR x risk from the planned entry; exactly MinTargetR x risk is accepted.
// Interactions: the cost floor widens the stop and so raises the risk; the target is the prior RTH high / prior VAH (long) or low / VAL (short).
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
// Effect: an entry order is not sent when its fill bar (the next bar) would end at or after the cutoff minus N minutes; a trigger then logs entry-cutoff and uses the day.
// Interactions: the flat-by cutoff (GX FlatBy, early-close aware).
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview §7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset (research chart: 3).
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1; AdvDataStream 0 or a Data index.
// Effect: sets the entry size through proposeSize(side, entry, structuralStop, widenedStop). ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT, family A2).
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-11-15 (kept for the 2026-12-28 rebuild). The port's native run (29 trades, 2023-2024, PF 0.494) is not used to tune this file.
// catalogue-default: the Cat. A2-11 kill (pdVWAP does not beat both offline controls, the same rule at the prior-day midpoint and at the prior POC) and the A2 generic kill
// (catalogue section 2.3), longs and shorts reported separately. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/A211Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified.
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
// journalArm name: A211LE / A211SE.
// logSignal tag: A2-11
// Skip / flatten lines: A2-11 CFG / LEVEL / ACCEPT / HL / HL-CANCEL / SIGNAL / ARM / EXIT, and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the CFG, LEVEL and skip lines). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together, also rename the internal _A211Rules, _A211Level, _A211Day, EA211SideRule and EA211Step.
// The pure rules (_A211Rules, _A211Level, _A211Day) compile off-MC under A211_OFFMC for tests/A211Tests; the strategy class is behind #if !A211_OFFMC.
// No sandbox file derives from this class.
// IOG is disabled.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>A2-11 trade-direction filter, mapped from the strategy's nested ESide input (keeps the rules MultiCharts-free).</summary>
	internal enum EA211SideRule { Both, LongOnly, ShortOnly }
	/// <summary>One step of the A2-11 day (spec 35 section 4): what a closed 15-minute bar, a completed 5-minute bar or a closed Data1 bar did.</summary>
	internal enum EA211Step { None, Accepted, HlSet, HlCancelled, Trigger }

	/// <summary>A2-11 rules that do not touch MultiCharts (spec 35 sections 3, 4, 5, 5a, 7, 8). tests/A211Tests compiles this file with A211_OFFMC.
	/// side is +1 for the long setup (open below pdVWAP, acceptance above) and -1 for the short mirror.</summary>
	internal static class _A211Rules
	{
		public static readonly TimeSpan RthOpenEt = new TimeSpan(9, 30, 0), EntryStartEt = new TimeSpan(9, 45, 0);
		/// <summary>The Data2 bar length the acceptance start test assumes (spec 35 section 2, G10b: start = end - 15 min).</summary>
		public const int Data2Minutes = 15;

		/// <summary>Section 3: the typical price (H + L + C) / 3.</summary>
		public static double Typical(double high, double low, double close) { return (high + low + close) / 3.0; }
		/// <summary>Section 3: v = max(1, Volume).</summary>
		public static double Weight(double volume) { return Math.Max(1.0, volume); }
		/// <summary>Section 8.1: AcceptBars Two / Three as a bar count (2 / 3).</summary>
		public static int AcceptNeed(bool three) { return three ? 3 : 2; }

		/// <summary>Section 2 (B1, G10b): a closed Data2 bar counts for acceptance only when its ET end is an RTH value bar (strictly after the RTH start, at or before the
		/// RTH value end) and its ET start (end - Data2Minutes) is at or after the RTH start, so a bar spanning the open is not counted.</summary>
		public static bool Rth15(bool rthValueEnd, TimeSpan endEt, TimeSpan rthStart, int minutes)
		{
			return rthValueEnd && endEt - TimeSpan.FromMinutes(minutes) >= rthStart;
		}

		/// <summary>Section 7 (G10a, O3): pdVWAP crosses a roll when some ResetBars entry r has firstBar &lt; r &lt;= current (the profileCrossesRoll test, FullSymbolData numbering).</summary>
		public static bool PdCrossesRoll(IList<int> resetBars, int firstBar, int current)
		{
			if (resetBars == null || firstBar < 0) return false;
			for (int i = 0; i < resetBars.Count; i++)
				if (resetBars[i] > firstBar && resetBars[i] <= current) return true;
			return false;
		}

		/// <summary>Section 4 step 2 / 5a: null when the day has a setup (side +1: open strictly below pdVWAP; -1: open strictly above), else the skip key:
		/// warmup (no pdVWAP from an earlier day, or no RTH open), pd-crosses-roll, open-not-below (open equal to pdVWAP: no side).</summary>
		public static string OpenKey(bool hasPd, double pd, double open, bool pdCrossesRoll, out int side)
		{
			side = 0;
			if (!hasPd || !(pd > 0) || !(open > 0)) return "warmup";
			if (pdCrossesRoll) return "pd-crosses-roll";
			if (open < pd) { side = +1; return null; }
			if (open > pd) { side = -1; return null; }
			return "open-not-below";
		}

		/// <summary>Section 4 step 3 / 5a: a close strictly beyond pdVWAP on the setup side (long: close &gt; pdVWAP; short: close &lt; pdVWAP). Equality is not beyond.</summary>
		public static bool Beyond(int side, double close, double pd) { return side > 0 ? close > pd : close < pd; }
		/// <summary>Section 4 step 4 / 5a (locked item 4): long HL = low strictly above pdVWAP and strictly above the previous completed 5-minute low;
		/// short LH = high strictly below pdVWAP and strictly below the previous 5-minute high. No previous bar: no HL.</summary>
		public static bool IsHl(int side, double low5, double high5, double prevLow5, double prevHigh5, double pd)
		{
			if (side > 0) return !double.IsNaN(prevLow5) && low5 > pd && low5 > prevLow5;
			return !double.IsNaN(prevHigh5) && high5 < pd && high5 < prevHigh5;
		}
		/// <summary>Section 4 step 8 (locked item 4): a completed 5-minute close back through pdVWAP cancels the HL (long: close &lt; pdVWAP; short: close &gt; pdVWAP).</summary>
		public static bool HlCancel(int side, double close5, double pd) { return side > 0 ? close5 < pd : close5 > pd; }
		/// <summary>Section 4 step 5 / 5a: the 1-minute trigger, long Close[0] &gt; HL bar high, short Close[0] &lt; LH bar low.</summary>
		public static bool Trigger(int side, double close, double hlHigh, double hlLow) { return side > 0 ? close > hlHigh : close < hlLow; }
		/// <summary>Prog §7.6a: entries only from 09:45 ET (a Data1 bar closing before 09:45 is in the opening block).</summary>
		public static bool OpeningBlock(TimeSpan closeEt) { return closeEt < EntryStartEt; }

		/// <summary>Section 5 / 5a: the structural stop, long HL low - 1 tick, short LH high + 1 tick.</summary>
		public static double StructuralStop(int side, double hlLow, double hlHigh, double tick) { return side > 0 ? hlLow - tick : hlHigh + tick; }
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

		/// <summary>Section 5 / 5a (locked item 6): the nearer of the prior RTH extreme and the prior value edge that is strictly beyond the planned entry
		/// (long: priorRthHigh and the prior VAH above; short: priorRthLow and the prior VAL below). The value edge is skipped when !valueUsable (prior profile across a roll).
		/// NaN when none (no-target). source = "priorHigh" / "priorVah" / "priorLow" / "priorVal" / null.</summary>
		public static double Target(int side, double entry, double priorHigh, double priorLow, double vah, double val, bool valueUsable, out string source)
		{
			double ext = side > 0 ? priorHigh : priorLow, edge = valueUsable ? (side > 0 ? vah : val) : double.NaN;
			bool e1 = Ahead(side, entry, ext), e2 = Ahead(side, entry, edge);
			source = null;
			if (e1 && e2)
			{
				bool extNearer = side > 0 ? ext <= edge : ext >= edge;
				source = extNearer ? (side > 0 ? "priorHigh" : "priorLow") : (side > 0 ? "priorVah" : "priorVal");
				return extNearer ? ext : edge;
			}
			if (e1) { source = side > 0 ? "priorHigh" : "priorLow"; return ext; }
			if (e2) { source = side > 0 ? "priorVah" : "priorVal"; return edge; }
			return double.NaN;
		}
		/// <summary>A positive target strictly beyond the entry in the trade direction.</summary>
		public static bool Ahead(int side, double entry, double target)
		{
			if (double.IsNaN(target) || !(target > 0)) return false;
			return side > 0 ? target > entry : target < entry;
		}
		/// <summary>Section 5: the target is far enough when |target - entry| &gt;= minR x |entry - stop| (exactly minR R is accepted).</summary>
		public static bool FarEnough(int side, double entry, double stop, double target, double minR)
		{
			if (double.IsNaN(target) || double.IsNaN(stop)) return false;
			double risk = side * (entry - stop), reward = side * (target - entry);
			return risk > 0 && reward >= minR * risk - 1e-9;
		}

		/// <summary>Section 4 step 9: Side filters the trade direction.</summary>
		public static bool SideAllows(EA211SideRule side, int tradeSide) { return side == EA211SideRule.Both || (side == EA211SideRule.LongOnly ? tradeSide > 0 : tradeSide < 0); }
		/// <summary>Section 4 step 7 (G11): every skip at the trigger uses the day's attempt except event-blackout and news (and the opening block, which is ignored).</summary>
		public static bool ConsumesAttempt(string key) { return key != "event-blackout" && key != "news" && key != "opening-block"; }

		/// <summary>The invalid-input list of StartCalc (an Error line and no trades when not empty).</summary>
		public static List<string> InputProblems(double minTargetRLong, double minTargetRShort, int newsExitMinutes)
		{
			var bad = new List<string>();
			if (!(minTargetRLong > 0) || !(minTargetRShort > 0) || double.IsInfinity(minTargetRLong) || double.IsInfinity(minTargetRShort)) bad.Add("MinTargetRLong / MinTargetRShort must be > 0");
			if (newsExitMinutes < 0 || newsExitMinutes > 120) bad.Add("NewsExitMinutes(" + newsExitMinutes.ToString(CultureInfo.InvariantCulture) + ") must be 0..120");
			return bad;
		}

		public static string Num(double v) { return double.IsNaN(v) ? "NaN" : v.ToString("0.####", CultureInfo.InvariantCulture); }
		public static string Hhmm(TimeSpan t) { return t.ToString(@"hh\:mm", CultureInfo.InvariantCulture); }
	}

	/// <summary>The latched pdVWAP (spec 35 section 3): the RTH VWAP of the last completed RTH day, its trading-day key and the FullSymbolData bar number
	/// of that day's first RTH value bar (the pd-crosses-roll test). Run state: survives the day reset, cleared in StartCalc. A day with no RTH bars leaves it unchanged.</summary>
	internal sealed class _A211Level
	{
		public bool Has { get; private set; }
		public double Pd { get; private set; }
		public DateTime Day { get; private set; }
		public int FirstBar { get; private set; }

		public _A211Level() { Clear(); }
		public void Clear() { Has = false; Pd = double.NaN; Day = DateTime.MinValue; FirstBar = -1; }
		/// <summary>Stores the day's RTH VWAP at its RTH value end as the next trading day's pdVWAP; a day without RTH volume (NaN) leaves the level unchanged.</summary>
		public bool Latch(DateTime day, double vwap, int firstBar)
		{
			if (double.IsNaN(vwap) || !(vwap > 0)) return false;
			Has = true; Pd = vwap; Day = day; FirstBar = firstBar;
			return true;
		}
		/// <summary>pdVWAP is usable on a trading day after the latched day (never the same day's own VWAP).</summary>
		public bool UsableOn(DateTime day) { return Has && Day < day; }
	}

	/// <summary>The A2-11 day record (spec 35 section 4): the day's RTH VWAP accumulator, the 5-minute builder, the day-open facts, acceptance, the HL and the
	/// one attempt per trading day (both sides together). Pure state; the host feeds closed Data1 bars, closed 15-minute bars and applies the gates.</summary>
	internal sealed class _A211Day
	{
		public DateTime Day { get; private set; }
		// The day's RTH VWAP (section 3): sum(p x v) / sum(v) over the RTH value bars.
		public double SumPv { get; private set; }
		public double SumV { get; private set; }
		public double Vwap { get { return SumV > 0 ? SumPv / SumV : double.NaN; } }
		/// <summary>FullSymbolData bar number of the day's first RTH value bar (-1 until one is added).</summary>
		public int FirstBar { get; private set; }
		/// <summary>rollOn(1) / rollResetOn(1) was seen on a closed Data1 bar of this trading day (latched; both are true on one bar only).</summary>
		public bool RollSeen { get; private set; }
		// The 5-minute builder (section 3): RTH value Data1 bars, a bar completes on an ET close minute divisible by 5.
		private double m_bh, m_bl, m_bc;
		private bool m_bOpen;
		public bool Has5 { get; private set; }
		public double High5 { get; private set; }
		public double Low5 { get; private set; }
		public double Close5 { get; private set; }
		public double PrevHigh5 { get; private set; }
		public double PrevLow5 { get; private set; }
		// The day open (section 4 step 2).
		public bool Opened { get; private set; }
		public int Side { get; private set; }
		public double Pd { get; private set; }
		public double Open { get; private set; }
		public double PriorHigh { get; private set; }
		public double PriorLow { get; private set; }
		public double Vah { get; private set; }
		public double Val { get; private set; }
		public bool ValueUsable { get; private set; }
		// Acceptance and HL (section 4 steps 3-4, 8).
		public int AcceptCount { get; private set; }
		public bool Accepted { get; private set; }
		public bool HlSet { get; private set; }
		public double HlLow { get; private set; }
		public double HlHigh { get; private set; }
		/// <summary>The day's attempt is used.</summary>
		public bool Used { get; private set; }
		/// <summary>attempt-used was logged today (once per day).</summary>
		public bool UsedLogged { get; set; }

		public _A211Day() { Reset(); }

		public void Reset()
		{
			Day = DateTime.MinValue; SumPv = 0; SumV = 0; FirstBar = -1; RollSeen = false;
			m_bh = m_bl = m_bc = double.NaN; m_bOpen = false;
			Has5 = false; High5 = Low5 = Close5 = PrevHigh5 = PrevLow5 = double.NaN;
			Opened = false; Side = 0; Pd = Open = PriorHigh = PriorLow = Vah = Val = double.NaN; ValueUsable = false;
			AcceptCount = 0; Accepted = false; HlSet = false; HlLow = HlHigh = double.NaN;
			Used = false; UsedLogged = false;
		}

		/// <summary>Section 4 step 1: a new trading day resets everything; returns true on the change.</summary>
		public bool Roll(DateTime day)
		{
			if (day == Day) return false;
			Reset(); Day = day;
			return true;
		}

		public void MarkRoll() { RollSeen = true; }

		/// <summary>Section 3: adds one closed RTH value Data1 bar to the day's VWAP (the host tests IsRthValueBarEt). bar = Bars.FullSymbolData.Current.</summary>
		public void AddVwapBar(double high, double low, double close, double volume, int bar)
		{
			double v = _A211Rules.Weight(volume);
			SumPv += _A211Rules.Typical(high, low, close) * v; SumV += v;
			if (FirstBar < 0) FirstBar = bar;
		}

		/// <summary>Section 3: adds one closed RTH value Data1 bar to the 5-minute builder; true when it completes a 5-minute bar (ET close minute divisible by 5).
		/// The completed bar becomes High5 / Low5 / Close5 and the one before it PrevHigh5 / PrevLow5.</summary>
		public bool Add5(TimeSpan closeEt, double high, double low, double close)
		{
			m_bh = m_bOpen ? Math.Max(m_bh, high) : high;
			m_bl = m_bOpen ? Math.Min(m_bl, low) : low;
			m_bc = close; m_bOpen = true;
			if (closeEt.Minutes % 5 != 0 || closeEt.Seconds != 0) return false;
			PrevHigh5 = Has5 ? High5 : double.NaN; PrevLow5 = Has5 ? Low5 : double.NaN;
			High5 = m_bh; Low5 = m_bl; Close5 = m_bc; Has5 = true;
			m_bOpen = false; m_bh = m_bl = m_bc = double.NaN;
			return true;
		}

		/// <summary>The open bar of a day without a setup (a skip key at the open).</summary>
		public void OpenNone(double pd, double open) { Opened = true; Side = 0; Pd = pd; Open = open; }
		/// <summary>The open bar of a day with a setup on side (+1 long, -1 short).</summary>
		public void OpenSetup(int side, double pd, double open, double priorHigh, double priorLow, double vah, double val, bool valueUsable)
		{
			Opened = true; Side = side; Pd = pd; Open = open; PriorHigh = priorHigh; PriorLow = priorLow; Vah = vah; Val = val; ValueUsable = valueUsable;
		}

		/// <summary>True while the setup still runs (a setup side today). After Used the trigger still reports attempt-used.</summary>
		public bool Live { get { return Opened && Side != 0; } }

		/// <summary>Section 4 step 3: one new closed RTH 15-minute close (the host applies the RTH / start test). Consecutive closes strictly beyond pdVWAP count;
		/// a close at or through pdVWAP resets the count; reaching need latches acceptance (Accepted). Nothing happens after acceptance or once the attempt is used.</summary>
		public EA211Step FifteenMinute(double close15, int need)
		{
			if (!Live || Used || Accepted) return EA211Step.None;
			AcceptCount = _A211Rules.Beyond(Side, close15, Pd) ? AcceptCount + 1 : 0;
			if (AcceptCount < need) return EA211Step.None;
			Accepted = true;
			return EA211Step.Accepted;
		}

		/// <summary>Section 4 steps 4 and 8: the 5-minute bar just completed (Add5 true on this Data1 bar), after acceptance. An HL in place is cancelled by a close
		/// back through pdVWAP (HlCancelled); without an HL the first bar that IsHl is the HL (HlSet).</summary>
		public EA211Step FiveMinute()
		{
			if (!Live || Used || !Accepted || !Has5) return EA211Step.None;
			if (HlSet)
			{
				if (!_A211Rules.HlCancel(Side, Close5, Pd)) return EA211Step.None;
				HlSet = false; HlLow = HlHigh = double.NaN;
				return EA211Step.HlCancelled;
			}
			if (!_A211Rules.IsHl(Side, Low5, High5, PrevLow5, PrevHigh5, Pd)) return EA211Step.None;
			HlSet = true; HlLow = Low5; HlHigh = High5;
			return EA211Step.HlSet;
		}

		/// <summary>Section 4 step 5: a closed RTH Data1 close beyond the HL bar (long above its high, short below its low) is a trigger; reported after Used too (attempt-used).</summary>
		public EA211Step Data1(double close)
		{
			if (!Live || !HlSet) return EA211Step.None;
			return _A211Rules.Trigger(Side, close, HlHigh, HlLow) ? EA211Step.Trigger : EA211Step.None;
		}

		/// <summary>Uses the day's attempt.</summary>
		public void Spend() { Used = true; }
	}
}

#if !A211_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _A2_11_PriorDayVwap : _VolumeProfileFuturesBase
	{
		// Spec 35 section 8.1: typed nested enums.
		public enum ESide { Both, LongOnly, ShortOnly }      // default Both (locked section 14 item 7)
		public enum EAcceptBars { Two, Three }              // default Two (sweep axis, locked section 14 item 2)

		private const string ID = "A2-11";
		private const string RulesVersion = "spec35-rev1.3";

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public ESide Side { get; set; }
		[Input] public EAcceptBars AcceptBars { get; set; }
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

		public _A2_11_PriorDayVwap(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Side = ESide.Both; AcceptBars = EAcceptBars.Two;
			MinTargetRLong = 1.0; MinTargetRShort = 1.0;
			NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "A2"; } }

		private IOrderMarket m_le, m_se;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_invalid, m_cfgLogged, m_floorResolved;
		private int m_floorTicks;
		// Session.rthComplete on the previous closed Data1 bar: its false -> true edge latches pdVWAP at the RTH value end.
		private bool m_wasComplete;
		private readonly _A211Level m_level = new _A211Level();
		private readonly _A211Day m_day = new _A211Day();
		private DateTime m_t15 = DateTime.MinValue;
		private double m_c15;

		// A market entry was sent on the previous bar (the unfilled check drops the GX arm).
		private bool m_sent;
		// The frozen GX stop of the last plan (1 R of the EXIT line).
		private double m_planStop = double.NaN;

		// Trade state.
		private bool m_inTrade;
		private int m_side, m_tradeQty;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR;

		protected override void Create()
		{
			base.Create();
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   // PriorRthProfile() is built from Own RTH profiles; null without this
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			NeedsDaily = false;   // spec 35 section 3 (G9): no rule reads M-DAILY; ThreeCap reads the Data3 daily series through AdvDataStream = 3
			GxOrderPrefix = "A211"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650)
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A211LE", EOrderAction.Buy));
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A211SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			HtfStreams = new[] { 2 };
			NeedsDaily = false;   /* spec 35 section 3 (G9): _CustomSignal reads NeedsDaily inside base.StartCalc, so it is re-applied first */
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   /* Analyst MC17 (A2-13): DevelopingSource is an [Input]; the chart's saved value replaces the Create() value, so re-apply it */ /* Coder 2026-11-22: a recalc starts the prior-day VWAP latch again */ m_wasComplete = false; DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _A211Rules.InputProblems(MinTargetRLong, MinTargetRShort, NewsExitMinutes);
			if (!Enum.IsDefined(typeof(ESide), Side)) bad.Add("Side is not a defined ESide");
			if (!Enum.IsDefined(typeof(EAcceptBars), AcceptBars)) bad.Add("AcceptBars is not a defined EAcceptBars");
			if (bad.Count > 0)
			{
				m_invalid = true;
				trace(ETraceLevel.Error, ID + " Error: invalid inputs, no trades this run: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_invalid = false; m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false;
			m_wasComplete = false; m_level.Clear(); m_day.Reset();
			m_t15 = DateTime.MinValue; m_c15 = double.NaN;
			m_sent = false; m_planStop = double.NaN;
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

		/// <summary>Spec 35 section 4 intra-bar order (PS-19:503-517): (0) the day reset; (1) the RTH VWAP accumulator, the pdVWAP latch and the 5-minute builder;
		/// (2) GxMinutesToNews, GxInvalidate cleared when flat, exitBar; (3) the unfilled-entry disarm; (4) the Data2 guard; (5) the new closed 15-minute bar flag;
		/// (6) the day open, acceptance, HL and the trigger / entry.</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();
			DateTime et = ToEastern(Bars.Time[0]);
			TimeSpan closeEt = et.TimeOfDay;
			DateTime day = tradingDayKey(Bars.Time[0]);
			if (m_day.Roll(day)) newDay();                            // (0) day reset
			if (rollOn(1) || rollResetOn(1)) m_day.MarkRoll();        // both are true on one bar only: latched for the trading day on every closed Data1 bar
			bool rthBar = IsRthValueBarEt(et);                        // RTH by ET close time (Batch 6 B1), never IsRth()
			bool new5 = false;
			if (rthBar)
			{
				m_day.AddVwapBar(Bars.High[0], Bars.Low[0], Bars.Close[0], Bars.Volume[0], Bars.FullSymbolData.Current);   // (1) the day's RTH VWAP
				new5 = m_day.Add5(closeEt, Bars.High[0], Bars.Low[0], Bars.Close[0]);                                    // (1) the 5-minute builder
			}
			latchPd(day);                                             // (1) pdVWAP at the RTH value end
			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos);
			if (pos != 0) track();
			else if (GxInvalidate) GxInvalidate = false;              // (2) cleared whenever flat (PS-07:632)
			GxMinutesToNews = minutesToNews();
			exitBar();
			if (pos != 0) afterExitBar();
			else
			{
				if (m_inTrade) onFlat();
				// (3) A market entry sent on the previous bar and still flat: filled and stopped on its fill bar (GX already dropped the arm), or not
				// filled at all (e.g. the Portfolio Trader MM refused it). An unfilled entry must not leave GX armed while flat.
				if (m_sent) { m_sent = false; if (GxArmed) { exitDisarm(); logSkip("unfilled", "the market entry sent on the previous bar did not fill: GX arm dropped (the day stays used)"); } }
			}
			if (!IsExist(2)) { logMissingData("Data2"); return; }     // (4) after exitBar and the unfilled disarm, before any HtfClosedBar(2, ...) call
			bool new15 = readData2();                                 // (5) one new-bar flag for this Data1 bar
			if (pos != 0 || m_invalid) return;
			setupBar(day, closeEt, rthBar, new5, new15);              // (6)
		}

		/// <summary>Section 3: on the Session.rthComplete false -&gt; true edge (the RTH value end) the day's RTH VWAP becomes the next trading day's pdVWAP,
		/// with the FullSymbolData number of the day's first RTH value bar. A day without RTH bars leaves pdVWAP unchanged.</summary>
		private void latchPd(DateTime day)
		{
			SessionStats s = Session;
			bool complete = s != null && s.rthComplete;
			if (complete && !m_wasComplete && m_day.SumV > 0 && m_level.Latch(day, m_day.Vwap, m_day.FirstBar) && journalOn())
				trace(ETraceLevel.Journal, ID + " PDVWAP day(" + dayText(day) + ") vwap(" + _A211Rules.Num(m_level.Pd) + ") firstBar(" + m_level.FirstBar + ") latched at " + _A211Rules.Hhmm(ToEastern(Bars.Time[0]).TimeOfDay) + " ET");
			m_wasComplete = complete;
		}

		/// <summary>Intra-bar step (5): a new closed 15-minute Data2 bar (M-MTF closed-bar rule through HtfClosedBar), read once per Data1 bar.</summary>
		private bool readData2()
		{
			if (BarsOfData(2).CurrentBar < 3) return false;
			DateTime t; double o, h, l, c, v;
			HtfClosedBar(2, 0, out t, out o, out h, out l, out c, out v);
			if (t == m_t15) return false;
			m_t15 = t; m_c15 = c;
			return true;
		}

		/// <summary>A new trading day: a GX arm left from an unfilled entry is dropped.</summary>
		private void newDay()
		{
			if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
			m_sent = false;
		}

		private EA211SideRule sideRule() { return Side == ESide.LongOnly ? EA211SideRule.LongOnly : Side == ESide.ShortOnly ? EA211SideRule.ShortOnly : EA211SideRule.Both; }
		private int acceptNeed() { return _A211Rules.AcceptNeed(AcceptBars == EAcceptBars.Three); }

		// ---- the setup (spec 35 section 4 steps 2-5, 8, section 5a) ----

		/// <summary>Flat, Data2 present: the day open, the 15-minute acceptance, the 5-minute HL and the 1-minute trigger.</summary>
		private void setupBar(DateTime day, TimeSpan closeEt, bool rthBar, bool new5, bool new15)
		{
			if (!m_day.Opened)
			{
				if (!rthBar || Session == null || !(Session.rthOpen > 0)) return;   // the first RTH value bar (ET close after the RTH start) with the RTH open
				openDay(day);
			}
			if (!m_day.Live) return;
			int side = m_day.Side;
			if (new15 && tradingDayKey(m_t15) == day)
			{
				DateTime et15 = ToEastern(m_t15);
				if (_A211Rules.Rth15(IsRthValueBarEt(et15), et15.TimeOfDay, m_rthStart, _A211Rules.Data2Minutes)
					&& m_day.FifteenMinute(m_c15, acceptNeed()) == EA211Step.Accepted && journalOn())
					trace(ETraceLevel.Journal, ID + " ACCEPT side(" + side + ") time(" + _A211Rules.Hhmm(et15.TimeOfDay) + ") count(" + m_day.AcceptCount + ") close(" + _A211Rules.Num(m_c15) + ") pdVwap(" + _A211Rules.Num(m_day.Pd) + ")");
			}
			if (new5)
			{
				EA211Step s5 = m_day.FiveMinute();
				if (s5 == EA211Step.HlSet && journalOn())
					trace(ETraceLevel.Journal, ID + " HL side(" + side + ") time(" + _A211Rules.Hhmm(closeEt) + ") low(" + _A211Rules.Num(m_day.HlLow) + ") high(" + _A211Rules.Num(m_day.HlHigh) + ") pdVwap(" + _A211Rules.Num(m_day.Pd) + ")");
				else if (s5 == EA211Step.HlCancelled && journalOn())
					trace(ETraceLevel.Journal, ID + " HL-CANCEL side(" + side + ") time(" + _A211Rules.Hhmm(closeEt) + ") close5(" + _A211Rules.Num(m_day.Close5) + ") back through pdVwap(" + _A211Rules.Num(m_day.Pd) + ")");
			}
			if (!rthBar) return;
			if (m_day.Data1(Bars.Close[0]) != EA211Step.Trigger) return;
			signalBar(day, closeEt);
		}

		/// <summary>Section 4 step 2 / 5a, once per day on the first RTH value bar: pdVWAP (latched on an earlier day, not across a roll), the RTH open, the prior RTH
		/// high / low and the prior RTH value area (unusable across a roll).</summary>
		private void openDay(DateTime day)
		{
			double o = Session.rthOpen, ph = Session.priorRthHigh, pl = Session.priorRthLow;
			bool hasPd = m_level.UsableOn(day);
			double pd = hasPd ? m_level.Pd : double.NaN;
			bool pdCrosses = hasPd && _A211Rules.PdCrossesRoll(ResetBars, m_level.FirstBar, Bars.FullSymbolData.Current);
			VpExtra prior = null;
			try { prior = PriorRthProfile(); } catch (Exception) { prior = null; }
			// PriorRthProfile() does not stamp VpExtra.crossesRoll (only NakedPocs / Composite do), so the splice test also asks profileCrossesRoll directly.
			bool priorCrosses = prior != null && (prior.crossesRoll || profileCrossesRoll(prior));
			double vah = prior != null ? prior.vah : double.NaN, val = prior != null ? prior.val : double.NaN;
			int side;
			string key = _A211Rules.OpenKey(hasPd, pd, o, pdCrosses, out side);
			string d = dayText(day);
			if (traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, ID + " LEVEL day(" + d + ") pdVwap(" + _A211Rules.Num(pd) + ") rthOpen(" + _A211Rules.Num(o) + ") priorHigh(" + _A211Rules.Num(ph) + ") priorLow(" + _A211Rules.Num(pl)
					+ ") priorVah(" + _A211Rules.Num(vah) + ") priorVal(" + _A211Rules.Num(val) + ") priorCrossesRoll(" + priorCrosses + ") pdCrossesRoll(" + pdCrosses + ") side(" + side + ")");
			if (key == null) { m_day.OpenSetup(side, pd, o, ph, pl, vah, val, prior != null && !priorCrosses); return; }
			m_day.OpenNone(pd, o);
			if (key == "warmup") logSkip(key, "day " + d + ": pdVWAP(" + _A211Rules.Num(pd) + ") from an earlier RTH day or rthOpen(" + _A211Rules.Num(o) + ") not ready");
			else if (key == "pd-crosses-roll") logSkip(key, "day " + d + ": the pdVWAP session (" + dayText(m_level.Day) + ", first bar " + m_level.FirstBar + ") spans a roll splice (ResetBars)");
			else logSkip(key, "day " + d + ": rthOpen(" + _A211Rules.Num(o) + ") equals pdVWAP(" + _A211Rules.Num(pd) + "): not strictly below (long) nor above (short)");
		}

		private static string dayText(DateTime day) { return day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }

		private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1) || m_day.RollSeen; }   // spec 35 section 4 step 6; rollOn(1) / rollResetOn(1) latched per trading day

		/// <summary>The entry gates of spec 35 section 4 step 6 at the trigger: null when open, else the skip key (side-off, roll-window, event-blackout, news, entry-cutoff).</summary>
		private string gateKey(int side, DateTime day)
		{
			if (!_A211Rules.SideAllows(sideRule(), side)) return "side-off";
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
			if (key == "roll-window") return "trading day " + dayText(day) + " is a roll-window day or the first session after a splice (G0-c)";
			if (key == "event-blackout") return "tier-1 blackout -2/+10 at " + _A211Rules.Hhmm(et) + " ET";
			if (key == "news") return "minutesTo(" + _A211Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + ")";
			return "bar " + _A211Rules.Hhmm(et) + " ET at or after the entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + ")";
		}

		// ---- signal and entry (spec 35 sections 4 steps 5-7, 5, 5a) ----

		private void signalBar(DateTime day, TimeSpan closeEt)
		{
			int side = m_day.Side;
			double entry = Bars.Close[0], tick = orderTick();
			if (_A211Rules.OpeningBlock(closeEt)) { logSkip("opening-block", "trigger close(" + _A211Rules.Num(entry) + ") at " + _A211Rules.Hhmm(closeEt) + " ET before 09:45 (Prog 7.6a): ignored, the attempt is kept"); return; }
			if (m_day.Used)
			{
				if (!m_day.UsedLogged) { m_day.UsedLogged = true; logSkip("attempt-used", "side(" + side + ") at " + _A211Rules.Hhmm(closeEt) + " ET: the day's attempt was already used (one attempt per day)"); }
				return;
			}
			if (StrategyInfo.MarketPosition != 0) { logSkip("position-open", "side(" + side + ") at " + _A211Rules.Hhmm(closeEt) + " ET: a position is open"); return; }
			string g = gateKey(side, day);
			if (g != null && !_A211Rules.ConsumesAttempt(g)) { logSkip(g, "side(" + side + ") " + gateDetail(g, side, day) + ": the attempt is kept (G11)"); return; }
			m_day.Spend();   // section 4 step 7: the trigger uses the day's attempt, traded or skipped (except event-blackout / news above)
			double structural = roundPx(EPriceRole.Stop, side > 0, _A211Rules.StructuralStop(side, m_day.HlLow, m_day.HlHigh, tick));   // GX spec rev 1.4 §4.14.4 step 2: the structural stop away from the entry
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, side > 0, _A211Rules.Widen(side, entry, structural, m_floorTicks * tick));   // GX spec rev 1.4 §4.14.4 step 3: the widened stop re-rounded
			string tsrc;
			double target = roundPx(EPriceRole.Target, side > 0, _A211Rules.Target(side, entry, m_day.PriorHigh, m_day.PriorLow, m_day.Vah, m_day.Val, m_day.ValueUsable, out tsrc));   // GX spec rev 1.4 §4.14.4 step 5: the target away from the entry
			double minR = side > 0 ? MinTargetRLong : MinTargetRShort;
			var ctx = new Dictionary<string, string> { { "pdVwap", _A211Rules.Num(m_day.Pd) }, { "hlLow", _A211Rules.Num(m_day.HlLow) }, { "hlHigh", _A211Rules.Num(m_day.HlHigh) }, { "acceptBars", AcceptBars.ToString() }, { "time", _A211Rules.Hhmm(closeEt) } };
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " SIGNAL side(" + side + ") time(" + _A211Rules.Hhmm(closeEt) + ") entry(" + _A211Rules.Num(entry) + ") stop(" + _A211Rules.Num(structural) + ") widenedStop(" + _A211Rules.Num(widened) + ") target(" + _A211Rules.Num(target) + (tsrc != null ? " " + tsrc : "") + ")");
			if (g != null) { logSkip(g, "side(" + side + ") " + gateDetail(g, side, day) + ": the day is used"); signal(side, entry, double.NaN, ctx, false); return; }
			double bpvS = 0; try { bpvS = Bars.Info.BigPointValue; } catch (Exception) { }   // GX spec rev 1.4 §4.14.4 step 4: StopOk on the rounded structural and the rounded widened stop before proposeSize; bpvS is for risk$/ct on the skip line
			if (_A211Rules.StopBeyondEntry(side, entry, structural, tick) || _A211Rules.StopBeyondEntry(side, entry, widened, tick)) { logSkip("stop-beyond-entry", "side(" + side + ") entry(" + _A211Rules.Num(entry) + ") stop(" + _A211Rules.Num(structural) + ") widenedStop(" + _A211Rules.Num(widened) + ") not at least 1 tick beyond the entry" + ((!(double.IsNaN(widened) || double.IsInfinity(widened)) && side * (entry - widened) > 0) ? " risk$/ct(" + _A211Rules.Num(Math.Abs(entry - widened) * bpvS) + ")" : (!(double.IsNaN(structural) || double.IsInfinity(structural)) && side * (entry - structural) > 0) ? " risk$/ct(" + _A211Rules.Num(Math.Abs(entry - structural) * bpvS) + ")" : (double.IsNaN(widened) || double.IsInfinity(widened)) && (double.IsNaN(structural) || double.IsInfinity(structural)) ? " risk$/ct(n/a: no stop)" : " risk$/ct(n/a: stop on the wrong side of the entry)") + ": the day is used"); signal(side, entry, double.NaN, ctx, false); return; }
			if (double.IsNaN(target)) { logSkip("no-target", "side(" + side + ") entry(" + _A211Rules.Num(entry) + ") no prior " + (side > 0 ? "high(" + _A211Rules.Num(m_day.PriorHigh) + ") / VAH(" + _A211Rules.Num(m_day.Vah) : "low(" + _A211Rules.Num(m_day.PriorLow) + ") / VAL(" + _A211Rules.Num(m_day.Val)) + ") beyond the entry (value usable " + m_day.ValueUsable + "): the day is used"); signal(side, entry, widened, ctx, false); return; }
			if (!_A211Rules.FarEnough(side, entry, widened, target, minR))
			{
				double bpv0 = 0; try { bpv0 = Bars.Info.BigPointValue; } catch (Exception) { }
				logSkip("no-target", "side(" + side + ") target(" + _A211Rules.Num(target) + " " + tsrc + ") distance(" + _A211Rules.Num(Math.Abs(target - entry)) + ") < MinTargetR(" + _A211Rules.Num(minR) + ") x risk(" + _A211Rules.Num(Math.Abs(entry - widened)) + ") risk$/ct(" + _A211Rules.Num(Math.Abs(entry - widened) * bpv0) + "): the day is used");
				signal(side, entry, widened, ctx, false); return;
			}
			marketEntry(side, entry, structural, widened, target, ctx);
		}

		/// <summary>Section 4 step 5: market next bar, exitPlan in the same CalcBar with the signal close as the planned entry.</summary>
		private void marketEntry(int side, double entry, double structural, double widened, double target, Dictionary<string, string> ctx)
		{
			if (!_A211Rules.StopValid(side, entry, structural)) { double bpvS = 0; try { bpvS = Bars.Info.BigPointValue; } catch (Exception) { } logSkip("plan-rejected", "side(" + side + ") entry(" + _A211Rules.Num(entry) + ") stop(" + _A211Rules.Num(structural) + ") on the wrong side" + (double.IsNaN(structural) || double.IsInfinity(structural) ? " risk$/ct(n/a: no stop)" : !(side * (entry - structural) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _A211Rules.Num(Math.Abs(entry - structural) * bpvS) + ")")); signal(side, entry, double.NaN, ctx, false); return; }
			int q = proposeSize(side, entry, structural, widened);
			if (q < 1) { sizeZero(side, entry, widened); signal(side, entry, widened, ctx, false); return; }
			configureGx(entry, target);
			GxInvalidate = false;
			string name = side > 0 ? "A211LE" : "A211SE";
			double gxStop = exitPlan(side > 0, entry, structural, q, market(structural), name);
			if (double.IsNaN(gxStop)) { logSkip("plan-rejected", "side(" + side + ") GX exitPlan rejected the plan: the day is used"); signal(side, entry, widened, ctx, false); return; }
			if (side > 0) (entryOpen() ? m_le : null)?.Send(q);
			else (entryOpen() ? m_se : null)?.Send(q);
			m_sent = true;
			m_planStop = gxStop;
			armed(name, side, entry, structural, gxStop, target, q, ctx);
		}

		// ---- GX (spec 35 section 5) ----

		private void configureGx(double entry, double target)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.T1Value = 0;
			GxConfig.TargetMode = ETargetMode.SingleTarget;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			GxConfig.FinalTargetValue = Math.Abs(target - entry);   // locked item 6: the prior RTH extreme or the prior value edge, as a points distance from the planned entry
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = -1;   // the default flat-by (GX resolves -1 from the regular session: 15:55 ET, early-close aware); no overnight hold
			GxConfig.MaxHoldDays = 0;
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
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _A211Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") fillR$(" + _A211Rules.Num(rDollars) + ") pnl$(" + _A211Rules.Num(pnl) + ")");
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
			ctx["target"] = _A211Rules.Num(target);
			signal(side, entry, widened, ctx, true);
			if (!journalOn()) return;
			journalArm(name, entry, widened, target, ctx);
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			trace(ETraceLevel.Journal, ID + " ARM " + name + " side(" + side + ") entry(" + _A211Rules.Num(entry) + ") stop(" + _A211Rules.Num(structural) + ") widenedStop(" + _A211Rules.Num(widened) + ") target(" + _A211Rules.Num(target)
				+ ") qty(" + q + ") R$(" + _A211Rules.Num(q * Math.Abs(entry - widened) * bpv) + ") floorTicks(" + m_floorTicks + ")");
		}

		private void sizeZero(int side, double entry, double widened)
		{
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			logSkip("size-0", "side(" + side + ") entry(" + _A211Rules.Num(entry) + ") widenedStop(" + _A211Rules.Num(widened) + ") risk$/ct(" + _A211Rules.Num(Math.Abs(entry - widened) * bpv) + ") (see the SIZE line for the binding cap): the day is used");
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
			int d2 = IsExist(2) ? barMinutes(2) : 0;
			if (d2 != 0 && d2 != _A211Rules.Data2Minutes)
				trace(ETraceLevel.Warning, ID + " Warning: Data2 is " + d2 + "-minute; spec 35 section 2 needs Data2 = 15-minute for the acceptance closes");
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") acceptBars(" + AcceptBars + ") minTargetR(" + _A211Rules.Num(MinTargetRLong) + "/" + _A211Rules.Num(MinTargetRShort)
				+ ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ") data2(" + d2 + "m) session(flat-by 15:55 ET, cut-off " + NoEntryMinutesBeforeFlat + " min) newsExitMin("
				+ (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off") + ") sizing(" + SizingMode + " risk " + _A211Rules.Num(RiskPct) + " advDs " + AdvDataStream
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
