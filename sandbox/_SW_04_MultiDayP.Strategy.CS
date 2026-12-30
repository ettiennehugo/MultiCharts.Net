// ## 1. Identity
// Catalogue ID: SW-04
// ID mapping: SW-04 -> _SW_04_MultiDayP.Strategy.CS (class _SW_04_MultiDayP).
// Name: SW-04 multi-day P-profile hold (Levy "will it move within 3 days?")
// Header version: 2
// Rules version: specs/strategies/52-sw-04-multi-day-p-profile-hold.md Rev 1.2 (2026-12-29, locked). Full-spec rebuild in place of the 2026-11-15 sandbox port;
// the file and class name are kept (spec 52 section 14 item 10).
// Study class: _SW_04_MultiDayP
// File: sandbox/_SW_04_MultiDayP.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/trading-idea-catalogue.md heading for SW-04 (Levy swing checklist, Keller B1 P shape); specs/strategies/52-sw-04-multi-day-p-profile-hold.md Rev 1.2.
// Taken from the source: the Rules line of the catalogue heading (3-day composite shape P with the close in its upper third, the next day's open above the 3-day POC,
// the stop below the 3-day POC - 0.25 ATR20d floored, exit after 3 sessions or on a close below the POC) and the locked section 14 decisions of spec 52.
// Research assumption: the composite is the last 3 completed non-partial Own RTH profiles (item 2); the shape is ProfileShape (Double tested before P / b); the close
// zone is exactly the top / bottom third (item 3); the decision is the close of the first RTH value bar (09:31 ET) with a market entry on the next bar (item 4); the
// hold counts the entry session (item 5); "close < POC" is the RTH close (item 6); the b-shaped short mirror is traded (item 9).
//
// ## 3. Hypothesis
// Mechanism: a 3-day composite with a P shape (value built high, thin below) that closes in its upper third is a continuation setup (initiative buying or short
// covering); Levy's 3-day rule bounds the holding time. The b shape is the mirror.
// Link: specs/trading-idea-catalogue.md, the SW-04 heading. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: once per trading day, on the first RTH value bar (ET close = RTH start + 1 minute, 09:31 ET on @ES), flat: the last 3 completed non-partial Own RTH profiles
// exist and their composite does not cross a roll splice, ATR20d is warm; long when ProfileShape(composite) == P, Session.priorRthClose >= low + 2/3 x (high - low)
// (equality qualifies) and Session.rthOpen > composite POC (strict); short when the shape is b, priorRthClose <= low + 1/3 x (high - low) and rthOpen < POC.
// Management: a market order SW04LE / SW04SE sent on the decision bar's close, filled at the next bar's open; no break-even, no trail, no target, no adds.
// Exit: GX stop SW04LS / SW04SS at POC -/+ 0.25 x ATR20d (cost-floored); GX holds overnight and closes at the flat-by of the (HoldSessions - 1)-th trading session after
// the entry session; the first RTH close beyond the POC (the last RTH value bar of a held session) exits at market next bar through GxInvalidate (SW04LX / SW04SX).
//
// ## 5. Timing
// Signal evaluated: closed Data1 bars only, after base.CalcBar.
// Intra-bar order (spec 52 section 4): (0) the day reset, then (00) rollResetOn(1), both on every closed Data1 bar before any early return (rollResetOn(1) while flat:
// today's decision dropped, roll-window); (2) the POC-exit check on the last RTH value bar (GxInvalidate), GxInvalidate cleared by the strategy whenever flat; (3) GxMinutesToNews = minutesToNews(),
// exitBar; (1) right after exitBar, before any early return: the unfilled-entry disarm (flat with GX armed after the bar following a send), or a same-bar fill and exit
// (flat with GX disarmed); (4) the decision bar (steps 2-5) and the market Send in the same CalcBar.
// Order sent: market next bar, on the decision bar only (never resent).
// Can fill: the next Data1 bar's open. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: one position at most, long or short (Side), the size q from the shared sizer.
// Re-entry: one decision and at most one entry per trading day; while a position is held the decision is not evaluated (position-open) and no new entry is made.
// Same session after a stop: no new entry that day (the decision bar has passed).
//
// ## 7. Instruments
// Market tag: futures
// Typical: ES first; NQ as replication; GC with its own RTH clock from the M-INSTR row (catalogue SW-04).
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, ATR20d, AdvDataStream).
// Data1: @ES 1-minute, 24h Globex template, dxFeed continuous unadjusted (Own RTH profiles, the composite, session statistics, execution and GX). Tests use data through 2024-12-31 only.
// Data2: @ES 1-day, the same symbol: M-DAILY ATR20d (DailyConfig.dataStream = 2, atrLength 20) and the ThreeCap ADV20 (the research chart sets AdvDataStream = 2).
// Further series: Not applicable
// Warmup: 3 completed non-partial Own RTH profiles and about 20 daily sessions (else warmup); the chart starts 2023-11-01 for a 2024 run. Every futures series must use
// Build Volume On = Trade Volume (Tick Count is refused at StartCalc).
//
// ## 9. Entry and filters
// All of these must be true to send: the decision bar (first RTH value bar, ET close RTH start + 1 minute), flat, 3 non-partial completed profiles, a composite that
// does not cross a roll, ATR20d warm, the P (b) shape, the prior RTH close in the top (bottom) third, the RTH open strictly above (below) the POC, the structural and
// the widened stop each >= 1 tick beyond the planned entry (the decision close), not a roll-window day (IsRollWindow(day) || rollOn(1)), no tier-1 EventBlackout, not
// inside the NewsExitMinutes window, entryOpen(), Side allows the side, and a sizer q >= 1.
// Skip when (logSkip, Info, rate-limited per reason per trading day): warmup, no-composite, composite-crosses-roll, no-shape, close-not-top-third,
// close-not-bottom-third, open-below-poc, open-above-poc, stop-beyond-entry, size-0, side-off, roll-window, event-blackout, news, entry-cutoff, position-open,
// unfilled, plan-rejected, no-decision-bar. Lines written after the stop is known carry risk$/ct (and risk$ for q).
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, entry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview section 7.8.1), or FixedContracts in the
// mechanics mode (section 17). The market order sends q; GX plans q lots. No other size cap.
// Risk: the stop always exists, so the sizer's missing-stop rejection does not arise. M-PORT family SW. SW-04 never adds.
//
// ## 11. Orders, execution, and costs
// Entry order: market SW04LE / SW04SE (OrderCreator.MarketNextBar, Contracts.UserSpecified), sent only through entryOpen().
// Exit orders: GX only (prefix SW04): SW04LS / SW04SS stop, SW04LX / SW04SX market exits (POC exit, hold deadline), SW04LF / SW04SF protective stop. No target orders.
// Fill assumption: next bar's open for the market entry (2 ticks of opening slippage in the fill model, programme overview section 7.6a). IOG is off.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions. This file does not set a fee or a slippage number.
//
// ## 12. Trade management
// While open: on the last RTH value bar of each held session (ET close 16:00, or the early-close RTH end), including the entry session, an RTH close beyond the
// POC frozen at the decision bar sets GxInvalidate before exitBar (PocExit RthClose); GxMinutesToNews = minutesToNews() and exitBar on every closed Data1 bar.
// GxInvalidate is cleared by the strategy itself whenever flat (as AV-02); the base never clears it. No break-even, no trail, no partial, no adds.
//
// ## 13. Exits
// Exit orders: GX. Stop at the 3-day POC -/+ 0.25 x ATR20d, widened to the cost floor. No target. Held overnight; the time exit counts the entry session.
// Hard stop: long POC - StopAtrFrac (0.25) x ATR20d (short POC + StopAtrFrac x ATR20d), frozen at the decision bar, widened to m_floorTicks ticks from the entry when
// closer; GX EntryProvided.
// Target: none (TargetMode None).
// Time exit: GX holds the trade overnight (SessionExit HoldOvernight, no flatten on the entry day; owner decision 2026-11-22: keep holding overnight). MaxHoldDays =
// HoldSessions - 1: HoldSessions = 3 closes at the flat-by of the 2nd trading session after the entry session (session end minus 5 minutes, early-close aware);
// HoldSessions = 2 (sweep) closes at the next session's flat-by. Weekends and calendar-closed dates are not sessions (GX HoldDeadline).
// Invalidation: PocExit RthClose: the first RTH close beyond the POC on the last RTH value bar of a held session (GxInvalidate, INVALIDATE, logged POC-EXIT).
// Roll: no entry on a roll-window day; a composite across a splice gives no setup; GX flattens a held position before a splice (RollExit FlattenBeforeSplice).
//
// ## 14. Regimes
// Suitable: balance-to-trend continuation after a 3-day composite built high (P) or low (b) with the close at its extreme third.
// Unsuitable: a composite with a second distribution (Double, tested first by ProfileShape), a roll window, and opens back inside the composite past the POC.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "SW").
// Engines enabled: F-COMP (DevelopingSource Own, OwnProfileWindow Rth, OwnCompletedProfiles / Composite(1, 3), crossesRoll), F-PROF (ProfileShape on the composite),
// F-SESS (Session rthOpen / priorRthClose, tradingDayKey, IsRthValueBarEt, RthValueEndEt), M-DAILY (NeedsDaily, DailyConfig.dataStream 2, atrLength 20,
// atrRestartOnRoll false), M-EVENT (T1 -2/+10), M-INSTR (cost floor, margin), embedded GX. PRICEACTION and M-AVWAP are not used.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, contract years 2000-2035, RollTableFromProfile; Off on a non-futures symbol), with the other protected settings set in code. They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed bar for a later bar; the composite holds only completed sessions, the decision reads the 09:31 ET bar's close.
// Repaint: the POC, stop and side are fixed once at the decision bar and never move.
// Survivorship: Not applicable
// Rolls: RollDetection Table; a composite across a splice gives no setup (composite-crosses-roll); no entry on a roll-window day; rollResetOn(1) drops the day's decision.
// Data quality: Not yet verified on a chart.
// Other: RTH bars are tested by ET close time (IsRthValueBarEt), never IsRth(), which is already true on the 09:30 bar. HoldSessions is 2 to 5
// (Analyst ruling 2026-12-29): 1 would give GX MaxHoldDays 0, which is no time exit under HoldOvernight, so it is refused at startup. Data1 must be 1-minute (a
// startup Warning otherwise: the 09:31 decision bar would never exist).
//
// ## 17. Parameters
// Each [Input] below is one of this strategy's own parameters. TraceLevel stays on the base.
//
// Input: Side
// Purpose: the direction filter (spec 52 section 4 step 7; locked section 14 item 9).
// Default: Both
// Units: enum ESide
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly skips a b setup and ShortOnly a P setup at the decision bar (side-off, the day is used).
// Interactions: the composite shape picks the side; Side only filters it.
// Fixed or research-tuned: fixed
//
// Input: HoldSessions
// Purpose: the time exit in RTH sessions, the entry session included (spec 52 section 5; locked section 14 item 5).
// Default: 3
// Units: RTH sessions including the entry session
// Range: 2 to 5 (sweep {2, 3}); 1 or any other value logs an Error and throws at startup (Analyst ruling 2026-12-29: 1 would give MaxHoldDays 0,
// which GX treats as no time exit under HoldOvernight)
// Effect: GxConfig.MaxHoldDays = HoldSessions - 1: GX closes at the flat-by cutoff (session end minus 5 minutes, early-close aware) of the (HoldSessions - 1)-th open
// trading date after the entry session (2 -> the next session's flat-by).
// Interactions: the stop and the POC exit can close the trade earlier; NewsExitMinutes can too.
// Fixed or research-tuned: sweep axis {2, 3} (catalogue SW-04)
//
// Input: StopAtrFrac
// Purpose: the stop distance beyond the 3-day POC (spec 52 section 5; locked section 14 item 7).
// Default: 0.25
// Units: multiples of ATR20d (M-DAILY on Data2), not a percentage
// Range: 0 < value <= 2
// Effect: structural stop = POC - side x StopAtrFrac x ATR20d (ATR20d read at the decision bar, frozen), widened to the cost floor when closer to the entry.
// Interactions: both the structural and the widened stop must be >= 1 tick beyond the planned entry before proposeSize; the stop distance drives the risk cap.
// Fixed or research-tuned: fixed
//
// Input: PocExit
// Purpose: the RTH-close POC exit (spec 52 section 5; locked section 14 item 6).
// Default: RthClose
// Units: enum ESw04PocExit
// Range: RthClose, Off
// Effect: RthClose sets GxInvalidate when the last RTH value bar of a held session closes beyond the POC frozen at the decision bar (exit at market next bar); Off keeps
// only the stop and the time exit.
// Interactions: on the final hold session the GX flat-by (15:55 ET) comes before the 16:00 ET POC-exit bar.
// Fixed or research-tuned: fixed
//
// Input: NewsExitMinutes
// Purpose: the pre-release exit and entry window (programme overview section 7.6).
// Default: 0 (off)
// Units: minutes
// Range: 0 to 120
// Effect: > 0 skips the decision while 0 < MinutesTo(T1) < NewsExitMinutes + bar minutes (news, the day is used), and GX closes an open trade before the release.
// Interactions: the tier-1 EventBlackout (-2 / +10 minutes) applies independently.
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: minutes before the flat-by cut-off with no new entries (owner 2026-11-22, catalogue section 2.1 "no new entries after 15:30").
// Default: 25 minutes
// Units: minutes
// Range: >= 0 (0 = off)
// Effect: entryOpen() = !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); the 09:31 ET decision bar is long before it, but every entry is still sent through entryOpen().
// Interactions: an early close moves the flat-by and the cut-off with it.
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview section 7.8.1).
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset (the research chart sets 2).
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1; AdvDataStream 0 or a Data index.
// Effect: sets the entry size through proposeSize(side, entry, structuralStop, widenedStop). ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT); q < 1 skips (size-0), never a forced 1.
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-11-15. No result for this file has been read.
// catalogue-default: judge this file by its catalogue kill (<= K-RT: random 3-day holds on the same side with the same entry time, stop and exits; K-DR against ES drift), catalogue section 2.3 and the A2 generic kill. The stricter stated rule decides. This header does not change the catalogue.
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
// Uncertainty: no run yet; the frequency sanity check (spec 52 section 10, about 0.4-1.4 entries per month with both sides on the synthetic replay) and the composite
// shape mix not yet run natively; the POC-exit count is judged natively; the holdout still sealed.
// No automatic retune. No autonomous live trading. A later parameter change is a new set, written offline.
//
// ## 21. Log diagnostics
// journalArm name: SW04LE / SW04SE.
// logSignal tag: SW-04
// Skip / flatten lines: SW-04 CFG / DAY / SIGNAL / POCEXIT / FILL-EXIT / EXIT, and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together, also rename the internal _Sw04Rules, _Sw04Bar, _Sw04Book, _Sw04Act and ESw04Decision.
// The pure rules and the setup book (_Sw04Rules, _Sw04Bar, _Sw04Book) compile off-MC under SW04_OFFMC for tests/Sw04Tests; the strategy class is behind #if !SW04_OFFMC.
// No sandbox file derives from this class.
// IOG is disabled.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>What one closed Data1 bar means for the SW-04 decision (spec 52 section 4 "Event semantics", first send).</summary>
	internal enum ESw04Decision { None, Decide, Missed }

	/// <summary>SW-04 rules that do not touch MultiCharts (spec 52 sections 4, 5, 5a, 8). tests/Sw04Tests compiles this file with SW04_OFFMC.</summary>
	internal static class _Sw04Rules
	{
		public const int CompositeSessions = 3;     // spec 52 section 8.1: the composite length is a constant
		public const int AtrLength = 20;            // spec 52 section 8.1: the ATR20d length is a constant
		public const int DecisionMinutes = 1;       // spec 52 section 14 item 4: the first RTH value bar (ET close RTH start + 1 minute, 09:31 ET)
		public const double TopZone = 2.0 / 3.0, BottomZone = 1.0 / 3.0;   // spec 52 section 14 item 3: the top / bottom third of the composite range
		private const double Eps = 1e-9;

		public static string Num(double v) { return double.IsNaN(v) ? "NaN" : v.ToString("0.00##", CultureInfo.InvariantCulture); }
		public static string Clock(TimeSpan t) { return t.ToString(@"hh\:mm", CultureInfo.InvariantCulture); }

		/// <summary>The decision bar's ET close: the RTH start + 1 minute (09:31 ET on @ES).</summary>
		public static TimeSpan DecisionTime(TimeSpan rthStart) { return rthStart + TimeSpan.FromMinutes(DecisionMinutes); }

		/// <summary>Section 4 / 7: an RTH value bar whose ET close equals the RTH start + 1 minute is the decision bar (Decide); a later RTH value bar with no decision yet
		/// means the decision bar is missing from the data (Missed, no-decision-bar). Non-RTH bars, earlier bars and decided days do nothing.</summary>
		public static ESw04Decision Decision(bool rthValueBar, TimeSpan closeEt, TimeSpan rthStart, bool decided)
		{
			if (decided || !rthValueBar) return ESw04Decision.None;
			TimeSpan at = DecisionTime(rthStart);
			if (closeEt == at) return ESw04Decision.Decide;
			return closeEt > at ? ESw04Decision.Missed : ESw04Decision.None;
		}

		/// <summary>Section 5 POC exit: the last RTH value bar of the session (ET close = the RTH value end, 16:00 or the early-close RTH end).</summary>
		public static bool IsPocExitBar(bool rthValueBar, TimeSpan closeEt, TimeSpan rthValueEnd) { return rthValueBar && closeEt == rthValueEnd; }

		/// <summary>Section 4 step 2: null when the composite and ATR20d are usable, else the skip key. Fewer than 3 completed non-partial Own RTH profiles = warmup;
		/// no composite = no-composite; a merged profile across a splice = composite-crosses-roll; ATR20d not &gt; 0 = warmup.</summary>
		public static string ContextKey(int completedNonPartial, bool hasComposite, bool crossesRoll, double atr20d)
		{
			if (completedNonPartial < CompositeSessions) return "warmup";
			if (!hasComposite) return "no-composite";
			if (crossesRoll) return "composite-crosses-roll";
			if (double.IsNaN(atr20d) || !(atr20d > 0)) return "warmup";
			return null;
		}

		/// <summary>Section 4 step 3: the top-third threshold low + 2/3 x (high - low).</summary>
		public static double TopThird(double low, double high) { return low + TopZone * (high - low); }

		/// <summary>Section 5a: the bottom-third threshold low + 1/3 x (high - low).</summary>
		public static double BottomThird(double low, double high) { return low + BottomZone * (high - low); }

		/// <summary>Section 4 steps 3-4 / 5a. shapeSide is +1 for ProfileMath.Shape.P, -1 for Shape.b, 0 for any other shape. Null when there is a setup (side set),
		/// else no-shape / close-not-top-third / close-not-bottom-third / open-below-poc / open-above-poc. The zone is inclusive, the open strict.</summary>
		public static string SetupKey(int shapeSide, double priorClose, double low, double high, double rthOpen, double poc, out int side)
		{
			side = 0;
			if (shapeSide == 0) return "no-shape";
			double tol = Eps * Math.Max(1, Math.Abs(high - low));
			if (shapeSide > 0)
			{
				if (double.IsNaN(priorClose) || !(priorClose > 0) || !(priorClose >= TopThird(low, high) - tol)) return "close-not-top-third";
				if (double.IsNaN(rthOpen) || !(rthOpen > 0) || !(rthOpen > poc)) return "open-below-poc";
				side = +1; return null;
			}
			if (double.IsNaN(priorClose) || !(priorClose > 0) || !(priorClose <= BottomThird(low, high) + tol)) return "close-not-bottom-third";
			if (double.IsNaN(rthOpen) || !(rthOpen > 0) || !(rthOpen < poc)) return "open-above-poc";
			side = -1; return null;
		}

		/// <summary>Section 5: structural stop = POC - side x frac x ATR20d.</summary>
		public static double StructuralStop(int side, double poc, double atr, double frac) { return poc - side * frac * atr; }

		/// <summary>Section 5: the stop moved to floorDist from the planned entry when closer.</summary>
		public static double Widen(int side, double entry, double stop, double floorDist)
		{
			double lim = entry - side * Math.Max(0, floorDist);
			return side > 0 ? Math.Min(stop, lim) : Math.Max(stop, lim);
		}

		/// <summary>Section 4 step 5 (AV-07 / VW-04 bug class): the stop is at least 1 tick beyond the planned entry.</summary>
		public static bool StopOk(int side, double plannedEntry, double stop, double tick)
		{
			if (double.IsNaN(stop) || double.IsNaN(plannedEntry)) return false;
			double tol = 1e-6 * tick;   // GX spec rev 1.4 §4.14.4 item 4: tick-relative, exact on grid prices for any tick size
			return side > 0 ? stop <= plannedEntry - tick + tol : side < 0 && stop >= plannedEntry + tick - tol;
		}

		/// <summary>Section 5 time exit: GX MaxHoldDays = HoldSessions - 1 (the entry session counts as session 1).</summary>
		public static int MaxHoldDays(int holdSessions) { return holdSessions - 1; }

		/// <summary>Section 5 / 5a POC exit: the RTH close strictly beyond the frozen POC (long close &lt; POC, short close &gt; POC).</summary>
		public static bool PocExitHit(int side, double close, double poc)
		{
			if (double.IsNaN(close) || double.IsNaN(poc)) return false;
			return side > 0 ? close < poc : side < 0 && close > poc;
		}

		/// <summary>The EXIT line's reason: GX INVALIDATE is the POC exit, TIME the hold deadline.</summary>
		public static string ExitLabel(string gxReason) { return gxReason == "INVALIDATE" ? "POC-EXIT" : gxReason == "TIME" ? "HOLD" : gxReason; }

		/// <summary>Risk per contract in dollars (|entry - stop| x big point value); NaN when unknown.</summary>
		public static double RiskPerContract(double entry, double stop, double bpv)
		{
			if (double.IsNaN(entry) || double.IsNaN(stop) || !(bpv > 0)) return double.NaN;
			return Math.Abs(entry - stop) * bpv;
		}

		/// <summary>Section 8.1 input validation. Returns the problems, empty when valid.</summary>
		public static List<string> InputProblems(int holdSessions, double stopAtrFrac, int newsExit, int noEntry)
		{
			var bad = new List<string>();
			if (holdSessions < 2 || holdSessions > 5) bad.Add("HoldSessions " + holdSessions + " must be 2 to 5");   // Analyst ruling 2026-12-29: 1 gives MaxHoldDays 0 (no time exit)
			if (double.IsNaN(stopAtrFrac) || !(stopAtrFrac > 0) || stopAtrFrac > 2) bad.Add("StopAtrFrac " + Num(stopAtrFrac) + " must be > 0 and <= 2");
			if (newsExit < 0 || newsExit > 120) bad.Add("NewsExitMinutes " + newsExit + " must be 0 to 120");
			if (noEntry < 0) bad.Add("NoEntryMinutesBeforeFlat " + noEntry + " must be >= 0");
			return bad;
		}

		/// <summary>Startup refusal (section 8.1): with any problem, logs one Error line through error, then throws ArgumentException. No problem: nothing.</summary>
		public static void Refuse(List<string> bad, Action<string> error)
		{
			if (bad == null || bad.Count == 0) return;
			string msg = string.Join("; ", bad.ToArray());
			error("Error: invalid inputs: " + msg);
			throw new ArgumentException("_SW_04_MultiDayP: invalid inputs: " + msg);
		}

		/// <summary>Data1 must be 1-minute: the decision bar is the RTH bar closing at RTH start + DecisionMinutes. Returns the startup Warning text, or null.</summary>
		public static string Data1ResolutionWarning(bool isMinute, long size, string resolution)
		{
			if (isMinute && size == DecisionMinutes) return null;
			return "Warning: Data1 is " + resolution + ", not 1-minute: the decision bar is the RTH bar closing at RTH start + 1 minute, so no-decision-bar would fire every day";
		}
	}

	/// <summary>One closed Data1 bar as the SW-04 decision sees it.</summary>
	internal sealed class _Sw04Bar
	{
		public DateTime Day;
		public TimeSpan CloseEt;
		public double Close;
		public bool Rth;            // Data1 RTH value bar (IsRthValueBarEt)
		public bool PocExitBar;     // the last RTH value bar of the session (RthValueEndEt)
		public bool EntryOpen;      // entryOpen()
		public bool Blackout;       // EventBlackout
		public bool News;           // newsWindow()
		public bool RollWindow;     // IsRollWindow(day) || rollOn(1)
		public bool PositionOpen;   // StrategyInfo.MarketPosition != 0
		// Decision data (filled by the host only on the decision bar while flat).
		public int NonPartial;                              // completed non-partial Own RTH profiles among OwnCompletedProfiles(3)
		public bool HasComposite, CrossesRoll;              // Composite(1, 3) != null; comp.crossesRoll
		public double Atr = double.NaN;                     // DailyContext.Atr20d
		public int ShapeSide;                               // +1 P, -1 b, 0 other
		public string ShapeName = "n/a";
		public double CompHigh = double.NaN, CompLow = double.NaN, CompPoc = double.NaN;
		public double PriorClose = double.NaN, RthOpen = double.NaN;   // Session.priorRthClose, Session.rthOpen
	}

	/// <summary>What the strategy must do after one step of the book.</summary>
	[Flags]
	internal enum _Sw04Act { None = 0, Send = 1, Disarm = 2 }

	/// <summary>SW-04 decision book (spec 52 sections 4, 5, 5a, 9): the once-per-day decision with its gates, the sent / unfilled / same-bar fill-and-exit
	/// bookkeeping, the trade's frozen POC and the POC-exit test. The strategy feeds it bars and executes its actions; tests/Sw04Tests drives it directly.</summary>
	internal sealed class _Sw04Book
	{
		public DateTime Day = DateTime.MinValue;
		public bool Decided;          // the day's decision bar has been judged (or dropped)
		public bool AttemptUsed;
		public bool Sent;             // the market entry was sent on the previous bar
		public bool InTrade;
		public int TradeSide;         // the side of the sent / held trade
		public double TradePoc = double.NaN;   // the POC frozen at the decision bar for the POC exit
		public int SessionsHeld;      // RTH sessions held, the entry session included
		// The setup of the decision bar.
		public int Side, Q;
		public double Entry = double.NaN, Structural = double.NaN, Stop = double.NaN, Poc = double.NaN, Atr = double.NaN;
		// Inputs (synced by the host each bar).
		public bool LongAllowed = true, ShortAllowed = true, PocExitOn = true;
		public TimeSpan RthStart = new TimeSpan(9, 30, 0);
		public double StopFrac = 0.25, Tick = 0.25, Bpv;
		public int FloorTicks;
		// Per-step outputs.
		public readonly List<string> Events = new List<string>();   // "key|detail"
		public _Sw04Act Act;
		public bool EvalNow, FillExitNow;

		public void ResetRun()
		{
			clearSetup(); Day = DateTime.MinValue; Decided = false; AttemptUsed = false; Sent = false;
			InTrade = false; TradeSide = 0; TradePoc = double.NaN; SessionsHeld = 0;
			Events.Clear(); Act = _Sw04Act.None; EvalNow = FillExitNow = false;
		}

		private void clearSetup() { Side = 0; Q = 0; Entry = Structural = Stop = Poc = Atr = double.NaN; }
		private void ev(string key, string detail) { Events.Add(key + "|" + detail); }
		private bool sideOff(int side) { return side > 0 ? !LongAllowed : !ShortAllowed; }

		/// <summary>The setup's prices, with risk$/ct (and risk$ for q) once the stop is known (owner 2026-12-02 skip-line rule).</summary>
		public string Px()
		{
			string s = "side(" + Side + ") entry(" + _Sw04Rules.Num(Entry) + ") poc(" + _Sw04Rules.Num(Poc) + ")";
			if (!double.IsNaN(Stop) || !double.IsNaN(Structural)) s += " stop(" + _Sw04Rules.Num(Structural) + ") widenedStop(" + _Sw04Rules.Num(Stop) + ")";
			s += ((!(double.IsNaN(Stop) || double.IsInfinity(Stop)) && Side * (Entry - Stop) > 0) ? " risk$/ct(" + _Sw04Rules.Num(Math.Abs(Entry - Stop) * Bpv) + ")" : (!(double.IsNaN(Structural) || double.IsInfinity(Structural)) && Side * (Entry - Structural) > 0) ? " risk$/ct(" + _Sw04Rules.Num(Math.Abs(Entry - Structural) * Bpv) + ")" : (double.IsNaN(Stop) || double.IsInfinity(Stop)) && (double.IsNaN(Structural) || double.IsInfinity(Structural)) ? " risk$/ct(n/a: no stop)" : " risk$/ct(n/a: stop on the wrong side of the entry)");
			double r = _Sw04Rules.RiskPerContract(Entry, Stop, Bpv);
			if (Q > 0 && ((!(double.IsNaN(Stop) || double.IsInfinity(Stop)) && Side * (Entry - Stop) > 0) || (!(double.IsNaN(Structural) || double.IsInfinity(Structural)) && Side * (Entry - Structural) > 0)) && !double.IsNaN(r)) s += " q(" + Q + ") risk$(" + _Sw04Rules.Num(r * Q) + ")";
			return s;
		}

		/// <summary>Steps (0) and (00): the day reset (decision and attempt cleared; a held trade counts one more RTH session), then the roll reset: rollResetOn(1)
		/// while flat drops today's decision (roll-window, the day is used). The day reset runs first so a roll on the day's first bar is not undone by it.</summary>
		public void Begin(DateTime day, bool rollReset, bool flat, bool rthDay)
		{
			Events.Clear(); Act = _Sw04Act.None; EvalNow = FillExitNow = false;
			if (day != Day)
			{
				Day = day; Decided = false; AttemptUsed = false; clearSetup();
				if (InTrade && rthDay) SessionsHeld++;
			}
			if (rollReset && flat && !Decided)
			{
				Decided = true; AttemptUsed = true;
				ev("roll-window", "rollResetOn(1) while flat: today's decision dropped (the day is used)");
			}
		}

		/// <summary>Which decision step this bar is.</summary>
		public ESw04Decision Step(_Sw04Bar b) { return _Sw04Rules.Decision(b.Rth, b.CloseEt, RthStart, Decided); }

		/// <summary>Step (2): true when the held trade's last RTH value bar closes beyond the frozen POC (PocExit RthClose).</summary>
		public bool PocExitDue(_Sw04Bar b) { return InTrade && PocExitOn && b.PocExitBar && _Sw04Rules.PocExitHit(TradeSide, b.Close, TradePoc); }

		/// <summary>The market entry filled: the trade keeps the side and POC frozen at the send; the entry session is session 1.</summary>
		public void Filled(int side) { InTrade = true; Sent = false; TradeSide = side; SessionsHeld = 1; }

		/// <summary>The trade exited.</summary>
		public void Exited() { InTrade = false; TradeSide = 0; TradePoc = double.NaN; SessionsHeld = 0; }

		/// <summary>Step (1), right after exitBar while flat: a market entry sent on the previous bar that left GX armed did not fill (unfilled: disarm, the day stays
		/// used); with GX already disarmed it filled and GX closed it on the same bar (FILL-EXIT, the day stays used).</summary>
		public void AfterExitFlat(bool gxArmed)
		{
			if (!Sent) return;
			Sent = false;
			if (gxArmed)
			{
				Act |= _Sw04Act.Disarm;
				ev("unfilled", "side(" + TradeSide + ") the market entry sent on the decision bar did not fill: GX arm dropped (the day stays used)");
			}
			else FillExitNow = true;
			TradeSide = 0; TradePoc = double.NaN;
		}

		/// <summary>The decision bar while a position is held: not evaluated (position-open), the day is decided but its attempt is not used.</summary>
		public void Held(_Sw04Bar b)
		{
			Decided = true;
			ev("position-open", "decision bar " + _Sw04Rules.Clock(b.CloseEt) + " ET: a position (side " + TradeSide + ") is held, sessions held " + SessionsHeld + ": no decision today");
		}

		/// <summary>No Data1 bar closed at the decision time (a data gap): no decision today.</summary>
		public void Missed(_Sw04Bar b)
		{
			Decided = true; AttemptUsed = true;
			ev("no-decision-bar", "no RTH value bar closed at " + _Sw04Rules.Clock(_Sw04Rules.DecisionTime(RthStart)) + " ET (first RTH bar after it closed " + _Sw04Rules.Clock(b.CloseEt) + " ET): no decision today");
		}

		/// <summary>Section 4 steps 2-5 on the decision bar: the composite and ATR20d, the shape and close zone, the open, then the stops (StopOk on both before
		/// proposeSize), the gates, the side and the sizer. Every outcome uses the day; a send sets Act.Send (the host plans GX and sends in the same CalcBar).</summary>
		public void Evaluate(_Sw04Bar b, Func<int, double, double, double, int> size)
		{
			Decided = true; EvalNow = true;
			clearSetup();
			if (b.PositionOpen) { ev("position-open", "a position is held: no decision today"); return; }
			AttemptUsed = true;
			string key = _Sw04Rules.ContextKey(b.NonPartial, b.HasComposite, b.CrossesRoll, b.Atr);
			if (key != null)
			{
				if (key == "warmup") ev(key, b.NonPartial < _Sw04Rules.CompositeSessions ? b.NonPartial + " of " + _Sw04Rules.CompositeSessions + " completed non-partial Own RTH profiles" : "ATR20d(" + _Sw04Rules.Num(b.Atr) + ") not ready (M-DAILY on Data2)");
				else if (key == "no-composite") ev(key, "Composite(1, " + _Sw04Rules.CompositeSessions + ") is null");
				else ev(key, "the " + _Sw04Rules.CompositeSessions + "-session composite spans a roll splice");
				return;
			}
			int side;
			key = _Sw04Rules.SetupKey(b.ShapeSide, b.PriorClose, b.CompLow, b.CompHigh, b.RthOpen, b.CompPoc, out side);
			if (key != null)
			{
				if (key == "no-shape") ev(key, "composite shape " + b.ShapeName + " (P long / b short)");
				else if (key == "close-not-top-third") ev(key, "P: priorRthClose(" + _Sw04Rules.Num(b.PriorClose) + ") < top third(" + _Sw04Rules.Num(_Sw04Rules.TopThird(b.CompLow, b.CompHigh)) + ")");
				else if (key == "close-not-bottom-third") ev(key, "b: priorRthClose(" + _Sw04Rules.Num(b.PriorClose) + ") > bottom third(" + _Sw04Rules.Num(_Sw04Rules.BottomThird(b.CompLow, b.CompHigh)) + ")");
				else ev(key, (key == "open-below-poc" ? "P: rthOpen(" : "b: rthOpen(") + _Sw04Rules.Num(b.RthOpen) + ") not strictly " + (key == "open-below-poc" ? "above" : "below") + " poc(" + _Sw04Rules.Num(b.CompPoc) + ")");
				return;
			}
			// GX spec rev 1.4 §4.14.4: the planned entry (the decision close, a bar price: StopEntry leaves an on-grid close unchanged), the structural and
			// the widened stop on the tick grid, stops away from the entry
			Side = side; Poc = b.CompPoc; Atr = b.Atr; Entry = TickGrid.Round(EPriceRole.StopEntry, side > 0, b.Close, Tick);
			Structural = TickGrid.Round(EPriceRole.Stop, side > 0, _Sw04Rules.StructuralStop(side, Poc, Atr, StopFrac), Tick);
			Stop = TickGrid.Round(EPriceRole.Stop, side > 0, _Sw04Rules.Widen(side, Entry, Structural, FloorTicks * Tick), Tick);
			// Section 4 step 5: the structural and the widened stop are checked against the planned entry (the decision close) before proposeSize.
			if (!_Sw04Rules.StopOk(side, Entry, Structural, Tick) || !_Sw04Rules.StopOk(side, Entry, Stop, Tick))
			{
				ev("stop-beyond-entry", Px() + " structural or widened stop not at least 1 tick beyond the planned entry: the day is used");
				return;
			}
			if (b.RollWindow) { ev("roll-window", Px() + " roll-window day: the day is used"); return; }
			if (b.Blackout) { ev("event-blackout", Px() + " tier-1 blackout at the decision bar: the day is used"); return; }
			if (b.News) { ev("news", Px() + " inside the news window at the decision bar: the day is used"); return; }
			if (!b.EntryOpen) { ev("entry-cutoff", Px() + " entryOpen() false: the day is used"); return; }
			if (sideOff(side)) { ev("side-off", Px() + " blocked by Side: the day is used"); return; }
			int q = size(side, Entry, Structural, Stop);
			if (q < 1) { ev("size-0", Px() + " sizer q 0 (see the SIZE line for the binding cap): the day is used"); return; }
			Q = q;
			Act |= _Sw04Act.Send;
		}

		/// <summary>The host planned GX and sent the market entry: the trade's side and POC are frozen here.</summary>
		public void Sending() { Sent = true; TradeSide = Side; TradePoc = Poc; }

		/// <summary>GX exitPlan rejected the plan: nothing is sent (plan-rejected, the day stays used).</summary>
		public void PlanRejected() { ev("plan-rejected", Px() + " GX exitPlan rejected the plan: the day is used"); }
	}
}

#if !SW04_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _SW_04_MultiDayP : _VolumeProfileFuturesBase
	{
		// Spec 52 section 8.1: typed nested enums.
		public enum ESide { Both, LongOnly, ShortOnly }          // default Both
		public enum ESw04PocExit { RthClose, Off }              // default RthClose

		private const string ID = "SW-04";
		private const string RulesVersion = "spec52-rev1.2";

		[Input] public ESide Side { get; set; }
		[Input] public int HoldSessions { get; set; }
		[Input] public double StopAtrFrac { get; set; }
		[Input] public ESw04PocExit PocExit { get; set; }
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

		public _SW_04_MultiDayP(object _ctx) : base(_ctx)
		{
			Side = ESide.Both; HoldSessions = 3; StopAtrFrac = 0.25; PocExit = ESw04PocExit.RthClose;
			NewsExitMinutes = 0; NoEntryMinutesBeforeFlat = 25;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "SW"; } }

		private IOrderMarket m_le, m_se;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private readonly _Sw04Book m_bk = new _Sw04Book();
		private bool m_cfgLogged, m_floorResolved;
		private int m_floorTicks;

		// Trade state.
		private int m_side, m_tradeQty;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR;

		protected override void Create()
		{
			base.Create();
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   // Composite(1, 3) merges completed Own RTH profiles
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			NeedsDaily = true; DailyConfig.dataStream = 2; DailyConfig.atrLength = _Sw04Rules.AtrLength; DailyConfig.atrRestartOnRoll = false;   // spec 52 section 3: ATR20d from the Data2 daily series
			GxOrderPrefix = "SW04"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650)
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "SW04LE", EOrderAction.Buy));
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "SW04SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			// M-DAILY (spec 52 section 3): ATR20d from the Data2 daily series, carried over the roll (owner 2026-11-16, PR #46). Re-applied before base.StartCalc.
			NeedsDaily = true; DailyConfig.dataStream = 2; DailyConfig.atrLength = _Sw04Rules.AtrLength; DailyConfig.atrRestartOnRoll = false;
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   /* Analyst MC17 (A2-13): DevelopingSource is an [Input]; the chart's saved value replaces the Create() value, so re-apply it */
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22: the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _Sw04Rules.InputProblems(HoldSessions, StopAtrFrac, NewsExitMinutes, NoEntryMinutesBeforeFlat);
			if (!Enum.IsDefined(typeof(ESide), Side)) bad.Add("Side is not a defined ESide");
			if (!Enum.IsDefined(typeof(ESw04PocExit), PocExit)) bad.Add("PocExit is not a defined ESw04PocExit");
			_Sw04Rules.Refuse(bad, line => trace(ETraceLevel.Error, ID + " " + line));   // Error, then throw ArgumentException (HoldSessions 2 to 5: Analyst ruling 2026-12-29)
			Resolution res1 = Bars.Info.Resolution;   // typed: Data1 must be 1-minute or no-decision-bar fires every day
			string resWarn = _Sw04Rules.Data1ResolutionWarning(res1.Type == EResolution.Minute, (long)res1.Size, res1.Type + " " + res1.Size);
			if (resWarn != null) trace(ETraceLevel.Warning, ID + " " + resWarn);
		}

		private void resetRun()
		{
			m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false;
			m_bk.ResetRun();
			resetTrade();
		}

		private void resetTrade()
		{
			m_side = 0; m_tradeQty = 0;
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

		private int maxHoldDays() { return _Sw04Rules.MaxHoldDays(HoldSessions); }

		/// <summary>Spec 52 section 4 intra-bar order: (0) the day reset, then (00) rollResetOn(1), both before any early return; (2) the POC exit (GxInvalidate) while held,
		/// GxInvalidate cleared when flat; (3) GxMinutesToNews, exitBar; (1) the unfilled-entry disarm right after exitBar, before any early return; (4) the decision.</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;

			// (00) roll reset, before any early return, and (0) the day reset
			bool rollReset = rollResetOn(1);
			DateTime day = tradingDayKey(Bars.Time[0]);
			int pos = StrategyInfo.MarketPosition;
			syncBook();
			m_bk.Begin(day, rollReset, pos == 0, !IsNoRthDay(day));
			if (!m_cfgLogged) logCfg();
			DateTime et = ToEastern(Bars.Time[0]);
			_Sw04Bar b = readBar(day, et, pos);
			act(b);

			if (pos != 0 && !m_bk.InTrade) onFill(pos);

			// (2) the POC exit on the last RTH value bar of a held session; GxInvalidate cleared by the strategy itself whenever flat (the base never clears it)
			if (pos != 0)
			{
				track();
				if (!GxInvalidate && m_bk.PocExitDue(b)) { GxInvalidate = true; logPocExit(b); }
			}
			else if (GxInvalidate) GxInvalidate = false;

			// (3)
			GxMinutesToNews = minutesToNews();
			exitBar();
			pos = StrategyInfo.MarketPosition;
			ESw04Decision step = m_bk.Step(b);
			if (pos != 0) { afterExitBar(); if (step != ESw04Decision.None) { m_bk.Held(b); act(b); } return; }
			if (m_bk.InTrade) onFlat();

			// (1) a market entry sent on the previous bar and still flat: not filled (GX armed: disarm) or filled and closed on this bar (GX disarmed)
			m_bk.AfterExitFlat(GxArmed);
			act(b);

			// (4) the decision bar
			if (step == ESw04Decision.Missed) { m_bk.Missed(b); act(b); return; }
			if (step != ESw04Decision.Decide) return;
			b.PositionOpen = false;
			readDecision(b);
			m_bk.Evaluate(b, sizeFor);
			act(b);
		}

		private void syncBook()
		{
			m_bk.Tick = orderTick(); m_bk.Bpv = bpv(); m_bk.FloorTicks = m_floorTicks;
			m_bk.LongAllowed = Side != ESide.ShortOnly; m_bk.ShortAllowed = Side != ESide.LongOnly;
			m_bk.PocExitOn = PocExit == ESw04PocExit.RthClose;
			m_bk.StopFrac = StopAtrFrac;
			m_bk.RthStart = m_rthStart;
		}

		private _Sw04Bar readBar(DateTime day, DateTime et, int pos)
		{
			var b = new _Sw04Bar();
			b.Day = day; b.CloseEt = et.TimeOfDay; b.Close = Bars.Close[0];
			b.Rth = IsRthValueBarEt(et);   // spec 52 section 2: RTH by ET close time, never IsRth()
			b.PocExitBar = _Sw04Rules.IsPocExitBar(b.Rth, b.CloseEt, RthValueEndEt(day));
			b.EntryOpen = entryOpen(); b.Blackout = EventBlackout; b.News = newsWindow();
			b.RollWindow = IsRollWindow(day) || rollOn(1);
			b.PositionOpen = pos != 0;
			return b;
		}

		/// <summary>Section 4 step 2-4 inputs on the decision bar, read only while flat: the non-partial completed Own RTH profiles, Composite(1, 3), crossesRoll,
		/// ATR20d, then (only for a usable composite) ProfileShape and the session values.</summary>
		private void readDecision(_Sw04Bar b)
		{
			int n = _Sw04Rules.CompositeSessions;
			List<VpExtra> own = null;
			try { own = OwnCompletedProfiles(n); } catch (Exception) { own = null; }
			if (own != null) foreach (VpExtra e in own) if (e != null && !e.isPartial) b.NonPartial++;
			VpExtra comp = null;
			if (b.NonPartial >= n) { try { comp = Composite(1, n); } catch (Exception) { comp = null; } }
			b.HasComposite = comp != null;
			b.CrossesRoll = comp != null && comp.crossesRoll;
			try { b.Atr = DailyContext != null ? DailyContext.Atr20d : double.NaN; } catch (Exception) { b.Atr = double.NaN; }
			SessionStats s = Session;
			if (s != null) { b.PriorClose = s.priorRthClose; b.RthOpen = s.rthOpen; }
			if (comp == null) return;
			b.CompHigh = comp.high; b.CompLow = comp.low; b.CompPoc = comp.poc;
			if (_Sw04Rules.ContextKey(b.NonPartial, b.HasComposite, b.CrossesRoll, b.Atr) != null) return;   // engines run only when used
			ProfileMath.Shape shape = ProfileShape(comp);
			b.ShapeName = shape.ToString();
			b.ShapeSide = shape == ProfileMath.Shape.P ? +1 : shape == ProfileMath.Shape.b ? -1 : 0;
		}

		private int sizeFor(int side, double entry, double structural, double widened) { return proposeSize(side, entry, structural, widened); }

		/// <summary>Executes the book's step: the DAY line, the skip lines, the disarm while flat, and the GX plan and the market Send.</summary>
		private void act(_Sw04Bar b)
		{
			string at = " at " + _Sw04Rules.Clock(b.CloseEt) + " ET";
			if (m_bk.EvalNow) { m_bk.EvalNow = false; logDay(b); }
			if (m_bk.FillExitNow) { m_bk.FillExitNow = false; logFillExit(b); }
			foreach (string e in m_bk.Events)
			{
				int k = e.IndexOf('|');
				logSkip(e.Substring(0, k), e.Substring(k + 1) + at);
			}
			m_bk.Events.Clear();
			if ((m_bk.Act & _Sw04Act.Disarm) != 0 && GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
			bool send = (m_bk.Act & _Sw04Act.Send) != 0;
			m_bk.Act = _Sw04Act.None;
			if (!send) return;
			int side = m_bk.Side;
			string name = side > 0 ? "SW04LE" : "SW04SE";
			configureGx();
			double gxStop = exitPlan(side > 0, m_bk.Entry, m_bk.Structural, m_bk.Q, market_(m_bk.Structural), name);
			if (double.IsNaN(gxStop))
			{
				m_bk.PlanRejected();
				foreach (string e in m_bk.Events) { int k = e.IndexOf('|'); logSkip(e.Substring(0, k), e.Substring(k + 1) + at); }
				m_bk.Events.Clear();
				if (GxArmed) exitDisarm();
				return;
			}
			if (side > 0) (entryOpen() ? m_le : null)?.Send(m_bk.Q);
			else (entryOpen() ? m_se : null)?.Send(m_bk.Q);
			m_bk.Sending();
			logSignal_(b, name, side, gxStop);
		}

		private void logDay(_Sw04Bar b)
		{
			if (!journalOn()) return;
			trace(ETraceLevel.Journal, ID + " DAY day(" + b.Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ") shape(" + b.ShapeName + ") compHigh(" + _Sw04Rules.Num(b.CompHigh) + ") compLow(" + _Sw04Rules.Num(b.CompLow)
				+ ") compPoc(" + _Sw04Rules.Num(b.CompPoc) + ") priorClose(" + _Sw04Rules.Num(b.PriorClose) + ") zone(" + _Sw04Rules.Num(_Sw04Rules.BottomThird(b.CompLow, b.CompHigh)) + "/" + _Sw04Rules.Num(_Sw04Rules.TopThird(b.CompLow, b.CompHigh))
				+ ") rthOpen(" + _Sw04Rules.Num(b.RthOpen) + ") atr20d(" + _Sw04Rules.Num(b.Atr) + ") crossesRoll(" + b.CrossesRoll + ") sessions(" + b.NonPartial + "/" + _Sw04Rules.CompositeSessions + ")");
		}

		private void logSignal_(_Sw04Bar b, string name, int side, double gxStop)
		{
			if (!journalOn()) return;
			journalArm(name, m_bk.Entry, m_bk.Stop, double.NaN, null);
			trace(ETraceLevel.Journal, ID + " SIGNAL time(" + _Sw04Rules.Clock(b.CloseEt) + ") side(" + side + ") entry(" + _Sw04Rules.Num(m_bk.Entry) + ") stop(" + _Sw04Rules.Num(m_bk.Structural) + ") widenedStop(" + _Sw04Rules.Num(m_bk.Stop)
				+ ") gxStop(" + _Sw04Rules.Num(gxStop) + ") poc(" + _Sw04Rules.Num(m_bk.Poc) + ") q(" + m_bk.Q + ") risk$(" + _Sw04Rules.Num(m_bk.Q * _Sw04Rules.RiskPerContract(m_bk.Entry, m_bk.Stop, bpv())) + ") maxHoldDays(" + maxHoldDays() + ")");
		}

		private void logPocExit(_Sw04Bar b)
		{
			if (!journalOn()) return;
			trace(ETraceLevel.Journal, ID + " POCEXIT time(" + _Sw04Rules.Clock(b.CloseEt) + ") side(" + m_bk.TradeSide + ") close(" + _Sw04Rules.Num(b.Close) + ") poc(" + _Sw04Rules.Num(m_bk.TradePoc) + ") sessionsHeld(" + m_bk.SessionsHeld + "): GxInvalidate before exitBar");
		}

		private void logFillExit(_Sw04Bar b)
		{
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " FILL-EXIT time(" + _Sw04Rules.Clock(b.CloseEt) + "): the market entry filled and GX closed the trade on the same bar (" + (GxLastCloseReason ?? "") + "): the day stays used");
		}

		private void configureGx()
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = ETargetMode.None; GxConfig.T1Value = 0;   // no target (time and POC exits, catalogue SW-04)
			GxConfig.FinalTargetUnit = ETriggerUnit.Points; GxConfig.FinalTargetValue = 0;
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.HoldOvernight;   // owner decision 2026-11-22: keep holding overnight
			GxConfig.FlatByHHMM = -1;                             // the default flat-by (session end - 5 min, early-close aware), used by the hold deadline
			GxConfig.MaxHoldDays = HoldSessions - 1;              // the entry session counts as session 1 (spec 52 section 14 item 5)
			GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;
			GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;
			GxConfig.NewsExitMinutes = NewsExitMinutes;
			GxConfig.RollExit = ERollExit.FlattenBeforeSplice;    // GX default, set explicitly: a held position is closed before a splice
			GxConfig.ExitControl = EExitControl.None;
		}

		private ExitMarket market_(double structural)
		{
			ExitMarket mkt = new ExitMarket();
			mkt.Tick = orderTick(); mkt.FloorTicks = m_floorTicks;   // rev 1.4 §4.14.2 item 1: MinMove / PriceScale
			try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			mkt.EntryStop = structural; mkt.SignalLow = Bars.Low[0]; mkt.SignalHigh = Bars.High[0];   // the decision bar
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);   // Data1 minutes: GX steps on every closed Data1 bar (hold deadline, news window)
			return mkt;
		}

		private void onFill(int pos)
		{
			m_side = pos > 0 ? +1 : -1;
			m_bk.Filled(m_side);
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
			r = _Sw04Rules.ExitLabel(r);
			double pnl = NetProfit - m_netAtEntry;
			double rDollars = m_oneR * bpv() * Math.Max(1, m_tradeQty);
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Sw04Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") sessionsHeld(" + m_bk.SessionsHeld + ") plannedR$(" + _Sw04Rules.Num(rDollars) + ") pnl$(" + _Sw04Rules.Num(pnl) + ")");
			resetTrade();
			m_bk.Exited();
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
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") HoldSessions(" + HoldSessions + ") maxHoldDays(" + maxHoldDays() + ") StopAtrFrac(" + _Sw04Rules.Num(StopAtrFrac) + ") PocExit(" + PocExit
				+ ") composite(" + _Sw04Rules.CompositeSessions + ") decision(" + _Sw04Rules.Clock(_Sw04Rules.DecisionTime(m_rthStart)) + " ET) floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ") daily(Data" + DailyConfig.dataStream
				+ ") hold(overnight) newsExitMin(" + (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off") + ") cutOffMin(" + NoEntryMinutesBeforeFlat
				+ ") sizing(" + SizingMode + " risk " + _Sw04Rules.Num(RiskPct) + ") family(" + PortfolioFamily + ")");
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
