// ## 1. Identity
// Catalogue ID: SW-05
// ID mapping: SW-05 -> _SW_05_CompositeGapAnd.Strategy.CS (class _SW_05_CompositeGapAnd).
// Name: SW-05 composite gap-and-go (out of a 20-day composite)
// Header version: 2
// Rules version: specs/strategies/30-sw-05-composite-gap-and-go.md Rev 1.2 (locked 2026-12-27). Full-spec rebuild in place of the 2026-11-15 sandbox port;
// the file and class name are kept (spec 30 section 14 item 9).
// Study class: _SW_05_CompositeGapAnd
// File: sandbox/_SW_05_CompositeGapAnd.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/30-sw-05-composite-gap-and-go.md Rev 1.2 (catalogue SW-05, sections 2.1-2.3; programme overview rev 1.53 sections 3-8).
// Taken from the source: the RTH open at least 0.25 x ATR20d beyond the 20-session Own RTH composite value area (inclusive), the first-hour acceptance (the Data1 close at
// the RTH start + 60 minutes, 10:30 ET on ES / NQ, strictly beyond the edge), the market entry at that close, the stop at the composite edge (VAH long / VAL short) widened
// to the cost floor, no target, the hold to the next session's flat-by (HoldSessions 1; sweep 2) and the gap-AVWAP trail variant, the short mirror below the composite VAL.
// Research assumption: none beyond the locked section 14 items (Ettienne, 2026-12-27). GX holds the trade overnight (SessionExit HoldOvernight, no flatten on the entry day);
// MaxHoldDays 1 closes it at the next trading session's flat-by cutoff (session end minus 5 minutes, early-close aware; an evening entry belongs to the next trading date),
// if no stop fills first (owner decision 2026-11-22: keep holding overnight). HoldSessions = 2 exits one session later (MaxHoldDays = HoldSessions).
//
// ## 3. Hypothesis
// Mechanism: an overnight gap that opens outside the 20-day composite value area and is accepted in the first hour is a multi-week repricing; the composite's responsive
// traders are offside for days (catalogue SW-05, a hypothesis).
// Link: specs/strategies/30-sw-05-composite-gap-and-go.md section 1. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: on the closed Data1 bar whose ET close equals the RTH start + FirstHourMinutes (60: 10:30 ET on ES / NQ), with CompositeSessions (20) completed non-partial Own RTH
// profiles whose composite does not cross a roll splice and ATR20d warm: long when Session.rthOpen >= composite VAH + GapAtrLong x ATR20d and that close > VAH;
// short when Session.rthOpen <= composite VAL - GapAtrShort x ATR20d and that close < VAL. A market order SW05LE / SW05SE is sent on that bar and fills at the next bar's open.
// Management: no target, no break-even, no trail stop. ExitMode AvwapTrail: the first closed Data1 bar after the fill bar whose close is strictly through the trade-owned
// gap AVWAP (long below, short above) sets GxInvalidate before exitBar; GX exits at market next bar (INVALIDATE, logged AVWAP-TRAIL).
// Exit: GX stop SW05LS / SW05SS at the composite edge (cost-floored); market exits SW05LX / SW05SX (the hold deadline, the AVWAP trail, the news exit, the roll flatten).
// The host sends no exit order of its own; exitPlan is called in the same CalcBar as the entry Send.
//
// ## 5. Timing
// Signal evaluated: closed Data1 bars only. CalcBar returns unless Bars.Status is EBarState.Close. Intra-bar order (spec 30 section 4): (0) the day reset; (1) the daily and
// trade-owned AVWAP accumulators, the fill detection and the trail test; (2) GxMinutesToNews = minutesToNews(), GxInvalidate cleared when flat, exitBar; (3) the unfilled-entry
// disarm (exitDisarm when GxArmed while flat) before any early return; (4) the decision-bar setup and entry.
// Order sent: market SW05LE / SW05SE on the decision bar (10:30 ET), once per trading day.
// Can fill: the next Data1 bar's open. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: one attempt per trading day, both sides together. The attempt is used when the entry is sent, or by an avwap-wrong-side, side-off, stop-beyond-entry, gate or size-0
// skip at the entry.
// Same session after a stop: no. The decision is made once per day on the decision bar; no later bar can enter.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; NQ, CL and GC as replication, each with its own RTH clock from the M-INSTR row (catalogue SW-05). Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 1-day (daily ATR20d and ADV20).
// Data1: @ES 1-minute, 24h Globex template, dxFeed continuous unadjusted. Tests use data through 2024-12-31 only. The first-hour close is read from Data1 (no 60-minute series).
// Data2: @ES 1-day, the same symbol: M-DAILY (DailyConfig.dataStream = 2, ATR20d) and the ThreeCap ADV20 (the research chart sets AdvDataStream = 2). A missing daily Data2 fails at
// startup (requireDataStream / the ThreeCap AdvDataStream checks), not through a per-bar guard.
// Further series: Not applicable
// Warmup: CompositeSessions completed non-partial Own RTH profiles (else warmup); DailyContext.Atr20d needs 20 daily true ranges (else warmup).
//
// ## 9. Entry and filters
// All of these must be true: CompositeSessions completed non-partial Own RTH profiles, a composite that does not cross a roll splice, ATR20d > 0, the decision bar (ET close =
// RTH start + FirstHourMinutes), the gap (inclusive) and the acceptance close (strict), the Side input allows the side, (AvwapTrail) the close not strictly on the wrong side
// of the daily RTH-open AVWAP, a stop at least 1 tick beyond the entry, not a roll-window day (IsRollWindow(day) || rollOn(1)), no EventBlackout, not inside the NewsExitMinutes
// window, the entry cut-off open, flat (no position held from an earlier day), the attempt unused and a sizer q of at least 1.
// Skip when: warmup, no-composite, composite-crosses-roll, no-decision-bar, no-gap, not-accepted, avwap-wrong-side, stop-beyond-entry, roll-window, news, event-blackout, side-off,
// size-0, attempt-used, position-open, unfilled, entry-cutoff, plan-rejected (rate-limited Info lines through logSkip, each naming the condition).
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it (catalogue 2.1).
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, entry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview section 7.8.1), or FixedContracts in the mechanics mode.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a rate-limited size-0 line, never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: SW05LE / SW05SE (market next bar, Contracts.UserSpecified with q in Send), sent only through entryOpen().
// Exit orders: GX only (prefix SW05), held overnight to the HoldSessions-th next session's flat-by (owner decision 2026-11-22: keep holding overnight): SW05LS / SW05SS stop,
// SW05LX / SW05SX market exits, SW05LF / SW05SF protective stops (SW05LT1 / SW05ST1 and SW05LT / SW05ST exist but are unused: no target). The host creates no exit orders.
// Fill assumption: next bar open for the market entry. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: ExitMode AvwapTrail adds every closed Data1 bar after the fill to the trade-owned AVWAP and sets GxInvalidate on the first close strictly through it; then
// GxMinutesToNews = minutesToNews() and exitBar on every closed Data1 bar. GxInvalidate is cleared whenever flat. No break-even, no trail stop, no partial, no adds.
//
// ## 13. Exits
// Hard stop: the composite edge frozen at the decision bar (VAH long / VAL short), widened to optionalCostFloor(1) ticks from the planned entry when shorter; GX EntryProvided.
// Target: none (GxConfig.TargetMode = ETargetMode.None).
// Time exit: GX holds it overnight (SessionExit HoldOvernight, no flatten on the entry day); MaxHoldDays 1 closes it at the next trading session's flat-by cutoff (session end minus 5 minutes, early-close aware; an evening entry belongs to the next trading date), if no stop fills first (owner decision 2026-11-22: keep holding overnight). HoldSessions = 2 exits one session later (GxConfig.MaxHoldDays = HoldSessions).
// Invalidation: ExitMode AvwapTrail only: the first closed Data1 close after the fill bar strictly through the trade-owned gap AVWAP (GxInvalidate, INVALIDATE -> AVWAP-TRAIL).
// Roll: GX RollExit FlattenBeforeSplice closes a held position before a contract splice.
//
// ## 14. Regimes
// Suitable: overnight gaps that open beyond the 20-day composite value and stay accepted through the first hour.
// Unsuitable: gaps that fill back into value in the first hour; roll-window days and the about 20 sessions after each roll (the composite spans the splice); tier-1 news windows.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "SW").
// Engines enabled: F-COMP (DevelopingSource Own, OwnProfileWindow Rth, OwnCompletedProfiles / Composite(1, CompositeSessions), crossesRoll), F-SESS (Session.rthOpen, tradingDayKey,
// IsRthValueBarEt), M-DAILY (NeedsDaily, DailyConfig.dataStream 2, atrLength 20, atrRestartOnRoll false: DailyContext.Atr20d), M-EVENT (T1 -2/+10), embedded GX.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10
// (no flatten), DailyConfig as above. They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for the next bar; the composite holds completed profiles only; ATR20d is from completed daily bars.
// Repaint: Not applicable (closed bars only).
// Survivorship: Not applicable
// Rolls: no entry on a roll-window day (IsRollWindow(day) || rollOn(1)); a composite across a splice gives no setup (composite-crosses-roll, about 20 sessions after every
// roll); GX flattens a held position before a splice; continuous unadjusted data.
// Data quality: RTH bars are tested by their ET close time (IsRthValueBarEt), never IsRth(); the AVWAP sums live in member variables, never deep Bars[k] reads; a zero-volume bar counts with volume 1.
// Other: the M-AVWAP anchors have no RTH-open anchor, so the host accumulates its own daily RTH-open AVWAP and copies it into a trade-owned AVWAP on the fill.
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core is fixed; the registered sweep is HoldSessions {1, 2} x ExitMode {Time, AvwapTrail} (4 cells), per side; CompositeSessions 10 is the K-FL control.
//
// Input: Side
// Purpose: direction filter (spec 30 section 4 step 8, section 5a).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: a setup on a blocked side is not entered and logs side-off; the day's attempt is used.
// Interactions: the one attempt per day is shared by both sides; the gap direction picks the side.
// Fixed or research-tuned: fixed
//
// Input: ExitMode
// Purpose: the exit rule (spec 30 section 5; locked section 14 items 4 and 5).
// Default: Time
// Units: enum ESw05ExitMode { Time, AvwapTrail }
// Range: Time, AvwapTrail
// Effect: Time: the stop and the HoldSessions hold deadline only; AvwapTrail: also exits on the first close strictly through the trade-owned gap AVWAP, and skips an entry whose decision close is already strictly on the wrong side of the daily RTH-open AVWAP (avwap-wrong-side).
// Interactions: HoldSessions stays the backstop in both modes.
// Fixed or research-tuned: sweep axis (catalogue SW-05)
//
// Input: CompositeSessions
// Purpose: the composite length (spec 30 section 3 F-COMP, section 4 step 2; locked section 14 item 1).
// Default: 20
// Units: completed Own RTH sessions
// Range: 2 to 60 (K-FL control cell 10)
// Effect: Composite(1, n) merges the last n completed non-partial Own RTH profiles; fewer than n logs warmup; a merged profile across a roll splice logs composite-crosses-roll.
// Interactions: about n sessions after every roll take no setup (the composite still holds a pre-roll session).
// Fixed or research-tuned: fixed (catalogue SW-05; 10 is the K-FL control, not a sweep cell)
//
// Input: FirstHourMinutes
// Purpose: the decision time after the RTH start (spec 30 section 4 step 3; locked section 14 item 3).
// Default: 60
// Units: minutes after the RTH start (09:30 ET on ES / NQ)
// Range: 30 to 120
// Effect: the decision bar is the closed Data1 bar whose ET close equals the RTH start + FirstHourMinutes; no such bar logs no-decision-bar once.
// Interactions: the acceptance close and the planned entry are that bar's close; the daily AVWAP covers the bars up to it.
// Fixed or research-tuned: fixed (catalogue SW-05)
//
// Input: GapAtrLong
// Purpose: the minimum gap up (spec 30 section 4 step 4; locked section 14 item 2).
// Default: 0.25
// Units: multiples of DailyContext.Atr20d (not a percentage)
// Range: >= 0
// Effect: long needs Session.rthOpen >= composite VAH + GapAtrLong x ATR20d (inclusive); otherwise no-gap.
// Interactions: GapAtrShort is the short mirror; the acceptance close must also be strictly above VAH.
// Fixed or research-tuned: fixed (catalogue SW-05)
//
// Input: GapAtrShort
// Purpose: the minimum gap down (spec 30 section 5a; locked section 14 item 2).
// Default: 0.25
// Units: multiples of DailyContext.Atr20d (not a percentage)
// Range: >= 0
// Effect: short needs Session.rthOpen <= composite VAL - GapAtrShort x ATR20d (inclusive); otherwise no-gap.
// Interactions: GapAtrLong is the long mirror; the acceptance close must also be strictly below VAL.
// Fixed or research-tuned: fixed (catalogue SW-05)
//
// Input: HoldSessions
// Purpose: the hold length (spec 30 section 5; locked section 14 item 4).
// Default: 1
// Units: trading sessions after the entry session
// Range: 1 to 5 (sweep {1, 2})
// Effect: GxConfig.MaxHoldDays = HoldSessions: GX exits at the flat-by cutoff (session end minus 5 minutes, early-close aware) of the HoldSessions-th open trading date after the entry session.
// Interactions: the backstop for ExitMode AvwapTrail; GX RollExit flattens before a splice first.
// Fixed or research-tuned: sweep axis (catalogue SW-05)
//
// Input: NewsExitMinutes
// Purpose: the pre-release exit and entry window (programme overview section 7.6).
// Default: 0
// Units: minutes before a tier-1 release
// Range: 0 to 120 (0 = off)
// Effect: GX exits an open position inside the window (GxConfig.NewsExitMinutes); no entry while 0 < MinutesTo(T1) < NewsExitMinutes + bar minutes (news).
// Interactions: the tier-1 EventBlackout (-2 / +10 minutes) blocks the entry independently.
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: the entry cut-off before the flat-by (owner 2026-11-22 22:50 CT, catalogue 2.1 "no new entries after 15:30").
// Default: 25 minutes
// Units: minutes before the date-aware flat-by cutoff
// Range: >= 0 (0 = off)
// Effect: entryOpen() is false from NoEntryMinutesBeforeFlat minutes before the flat-by cutoff until 18:00 ET (entry-cutoff); the 10:30 ET decision bar is far from it.
// Interactions: early closes move the cutoff; every entry is sent through entryOpen().
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview section 7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset (the research chart sets 2).
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1; AdvDataStream 0 or a Data index.
// Effect: sets the entry size through proposeSize(side, entry, structuralStop, widenedStop). ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT); q < 1 skips (size-0), never a forced 1.
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-11-15 (kept for the 2026-12-28 rebuild). No result for this file has been read.
// catalogue-default: judge this file by its catalogue kill (no better than K-RT, random-time entries with the same side, stop and hold; K-FL is the 10-session composite),
// catalogue section 2.3, longs and shorts reported separately. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/Sw05Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified.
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
// journalArm name: SW05LE / SW05SE.
// logSignal tag: SW-05
// Skip / flatten lines: SW-05 CFG / LEVEL / SIGNAL / ARM / TRAIL / EXIT, and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the skip lines). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together, also rename the internal _Sw05Rules, _Sw05Avwap, _Sw05Day and ESw05Decision.
// The pure rules (_Sw05Rules, _Sw05Avwap, _Sw05Day) compile off-MC under SW05_OFFMC for tests/Sw05Tests; the strategy class is behind #if !SW05_OFFMC.
// No sandbox file derives from this class.
// IOG is disabled.


using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>What one closed Data1 bar means for the SW-05 decision (spec 30 section 4 step 3).</summary>
	internal enum ESw05Decision { None, Decide, Missed }

	/// <summary>SW-05 rules that do not touch MultiCharts (spec 30 sections 4, 5, 5a, 8). tests/Sw05Tests compiles this file with SW05_OFFMC.</summary>
	internal static class _Sw05Rules
	{
		/// <summary>Section 4 step 3: an RTH value bar (ET close strictly after the RTH start) whose ET close equals the RTH start + firstHourMinutes is the decision bar;
		/// a later RTH value bar with no decision yet means the decision bar is missing (no-decision-bar). Non-RTH bars and earlier bars do nothing.</summary>
		public static ESw05Decision Decision(bool rthValueBar, TimeSpan closeEt, TimeSpan rthStart, int firstHourMinutes, bool decided)
		{
			if (decided || !rthValueBar) return ESw05Decision.None;
			TimeSpan at = rthStart + TimeSpan.FromMinutes(firstHourMinutes);
			if (closeEt == at) return ESw05Decision.Decide;
			return closeEt > at ? ESw05Decision.Missed : ESw05Decision.None;
		}

		/// <summary>Section 3 F-COMP / section 4 step 2 (locked section 14 item 1): null when the composite and ATR20d are usable, else the skip key. Fewer than n
		/// completed non-partial Own RTH profiles = warmup; no composite = no-composite; a merged profile across a splice = composite-crosses-roll; ATR20d not &gt; 0 = warmup.</summary>
		public static string ContextKey(int completedNonPartial, int sessions, bool hasComposite, bool crossesRoll, double atr20d)
		{
			if (completedNonPartial < sessions) return "warmup";
			if (!hasComposite) return "no-composite";
			if (crossesRoll) return "composite-crosses-roll";
			if (double.IsNaN(atr20d) || !(atr20d > 0)) return "warmup";
			return null;
		}

		/// <summary>Section 4 step 4 / section 5a (locked section 14 item 2): +1 when rthOpen &gt;= VAH + gapLong x ATR20d, -1 when rthOpen &lt;= VAL - gapShort x ATR20d (both
		/// inclusive), else 0.</summary>
		public static int GapSide(double rthOpen, double vah, double val, double atr20d, double gapLong, double gapShort)
		{
			if (double.IsNaN(rthOpen) || !(rthOpen > 0) || double.IsNaN(atr20d)) return 0;
			if (rthOpen >= vah + gapLong * atr20d) return +1;
			if (rthOpen <= val - gapShort * atr20d) return -1;
			return 0;
		}

		/// <summary>Section 4 step 4: the decision close strictly beyond the edge (long close &gt; VAH, short close &lt; VAL).</summary>
		public static bool Accepted(int side, double close, double vah, double val)
		{
			if (double.IsNaN(close)) return false;
			return side > 0 ? close > vah : side < 0 && close < val;
		}

		/// <summary>Section 4 step 4: null when there is a setup (side set), else no-gap / not-accepted.</summary>
		public static string SetupKey(double rthOpen, double vah, double val, double atr20d, double gapLong, double gapShort, double close, out int side)
		{
			side = GapSide(rthOpen, vah, val, atr20d, gapLong, gapShort);
			if (side == 0) return "no-gap";
			if (!Accepted(side, close, vah, val)) return "not-accepted";
			return null;
		}

		/// <summary>Section 5 (locked section 14 item 6): the structural stop is the composite edge (VAH long / VAL short).</summary>
		public static double Stop(int side, double vah, double val) { return side > 0 ? vah : val; }

		/// <summary>The cost floor: the stop at least floorDist from the planned entry (long min, short max); 0 leaves the stop unchanged.</summary>
		public static double Widen(int side, double entry, double stop, double floorDist)
		{
			if (!(floorDist > 0)) return stop;
			return side > 0 ? Math.Min(stop, entry - floorDist) : Math.Max(stop, entry + floorDist);
		}

		/// <summary>Section 5: the (widened) stop must be at least 1 tick beyond the planned entry (long below, short above), else stop-beyond-entry.</summary>
		public static bool StopBeyondEntryOk(int side, double entry, double stop, double tick)
		{
			if (double.IsNaN(entry) || double.IsNaN(stop) || !(tick > 0)) return false;
			double eps = tick * 1e-6;
			return side > 0 ? entry - stop >= tick - eps : side < 0 && stop - entry >= tick - eps;
		}

		/// <summary>Section 4 step 8: the Side input allows the side.</summary>
		public static bool SideAllowed(bool longOnly, bool shortOnly, int side) { return side > 0 ? !shortOnly : side < 0 && !longOnly; }

		/// <summary>Section 4 step 5 (Rev 1.1 G4b): with AvwapTrail, a decision close strictly on the wrong side of the daily RTH-open AVWAP (long close &lt; AVWAP, short
		/// close &gt; AVWAP) skips the entry; equality is allowed. A missing AVWAP (NaN) never blocks.</summary>
		public static bool AvwapWrongSide(int side, double close, double avwap)
		{
			if (double.IsNaN(close) || double.IsNaN(avwap)) return false;
			return side > 0 ? close < avwap : side < 0 && close > avwap;
		}

		/// <summary>Section 5 trail (locked section 14 item 5): a close strictly through the gap AVWAP (long below, short above); equality does not exit.</summary>
		public static bool TrailExit(int side, double close, double avwap) { return AvwapWrongSide(side, close, avwap); }

		/// <summary>Section 3: the typical price (H + L + C) / 3.</summary>
		public static double Typical(double high, double low, double close) { return (high + low + close) / 3.0; }
		/// <summary>Section 3: v = max(1, volume), so a zero-volume bar still counts once (NaN counts as 1).</summary>
		public static double Weight(double volume) { return double.IsNaN(volume) ? 1.0 : Math.Max(1.0, volume); }

		/// <summary>Section 9: an INVALIDATE close is the AVWAP trail (AVWAP-TRAIL); a TIME close is the hold deadline (HOLD); other GX reasons pass through.</summary>
		public static string ExitLabel(string gxReason) { return gxReason == "INVALIDATE" ? "AVWAP-TRAIL" : gxReason == "TIME" ? "HOLD" : gxReason; }

		/// <summary>StartCalc validation of the strategy inputs (spec 30 section 8.1 ranges). Empty when every input is valid.</summary>
		public static List<string> InputProblems(int compositeSessions, int firstHourMinutes, double gapAtrLong, double gapAtrShort, int holdSessions, int newsExitMinutes, int noEntryMinutes)
		{
			var bad = new List<string>();
			if (compositeSessions < 2 || compositeSessions > 60) bad.Add("CompositeSessions(" + compositeSessions + ") must be 2 to 60");
			if (firstHourMinutes < 30 || firstHourMinutes > 120) bad.Add("FirstHourMinutes(" + firstHourMinutes + ") must be 30 to 120");
			if (double.IsNaN(gapAtrLong) || double.IsInfinity(gapAtrLong) || gapAtrLong < 0) bad.Add("GapAtrLong(" + Num(gapAtrLong) + ") must be >= 0");
			if (double.IsNaN(gapAtrShort) || double.IsInfinity(gapAtrShort) || gapAtrShort < 0) bad.Add("GapAtrShort(" + Num(gapAtrShort) + ") must be >= 0");
			if (holdSessions < 1 || holdSessions > 5) bad.Add("HoldSessions(" + holdSessions + ") must be 1 to 5");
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
	}

	/// <summary>Section 3: an AVWAP accumulator, sum(p v) / sum(v) with p = (H + L + C) / 3 and v = max(1, volume).</summary>
	internal sealed class _Sw05Avwap
	{
		public double Spv { get; private set; }
		public double Sv { get; private set; }
		public int Bars { get; private set; }

		public void Reset() { Spv = Sv = 0; Bars = 0; }

		public void Add(double high, double low, double close, double volume)
		{
			double v = _Sw05Rules.Weight(volume);
			Spv += _Sw05Rules.Typical(high, low, close) * v; Sv += v; Bars++;
		}

		/// <summary>Rev 1.1 G4a: the trade-owned accumulator starts from the daily sums on the fill.</summary>
		public void CopyFrom(_Sw05Avwap other) { Spv = other.Spv; Sv = other.Sv; Bars = other.Bars; }

		public double Value { get { return Sv > 0 ? Spv / Sv : double.NaN; } }
	}

	/// <summary>The SW-05 day and trade state (spec 30 section 3 AVWAP, section 4 steps 1, 3, 7): the trading-day reset, the one decision and the one attempt per day,
	/// the daily RTH-open AVWAP and the trade-owned AVWAP (Rev 1.1 G4a).</summary>
	internal sealed class _Sw05Day
	{
		/// <summary>The daily accumulator: starts at each session's first RTH value bar and runs through the overnight bars until the next session's RTH accumulation starts.</summary>
		public readonly _Sw05Avwap Daily = new _Sw05Avwap();
		/// <summary>The trade-owned accumulator: the daily sums copied on the fill bar, then every later closed bar; never reset at the RTH open or 18:00; discarded when flat.</summary>
		public readonly _Sw05Avwap Trade = new _Sw05Avwap();
		public DateTime Day { get; private set; }
		public DateTime DailyDay { get; private set; }
		public bool Decided { get; private set; }
		public bool AttemptUsed { get; private set; }
		public bool TradeOpen { get; private set; }
		/// <summary>True on the bar the fill was detected (the trail is not tested on the fill bar).</summary>
		public bool FillBar { get; private set; }
		/// <summary>Trading-day changes seen while the trade is open (the EXIT sessionsHeld).</summary>
		public int SessionsHeld { get; private set; }

		public void Reset()
		{
			Daily.Reset(); Trade.Reset();
			Day = DateTime.MinValue; DailyDay = DateTime.MinValue;
			Decided = false; AttemptUsed = false; TradeOpen = false; FillBar = false; SessionsHeld = 0;
		}

		/// <summary>Section 4 step 1: on a new trading day (18:00 ET change) clear the decision and the attempt; a held position and its trade-owned AVWAP are not touched.</summary>
		public bool Roll(DateTime tradingDay)
		{
			if (tradingDay == Day) return false;
			Day = tradingDay;
			Decided = false; AttemptUsed = false;
			if (TradeOpen) SessionsHeld++;
			return true;
		}

		/// <summary>Section 4 intra-bar step (1): one closed Data1 bar. The daily accumulator resets on the first RTH value bar of a new trading day and takes every bar
		/// from then on; while in position the trade-owned accumulator is seeded from the daily sums on the fill bar (this bar included) and takes every later bar.</summary>
		public void Bar(DateTime tradingDay, bool rthValueBar, double high, double low, double close, double volume, bool inPosition)
		{
			if (rthValueBar && DailyDay != tradingDay) { Daily.Reset(); DailyDay = tradingDay; }
			if (DailyDay != DateTime.MinValue) Daily.Add(high, low, close, volume);
			FillBar = false;
			if (inPosition)
			{
				if (!TradeOpen) { Trade.CopyFrom(Daily); TradeOpen = true; FillBar = true; SessionsHeld = 0; }
				else Trade.Add(high, low, close, volume);
			}
			else if (TradeOpen) { Trade.Reset(); TradeOpen = false; }
		}

		/// <summary>Section 5 trail: after the fill bar, a close strictly through the trade-owned AVWAP.</summary>
		public bool TrailHit(int side, double close) { return TradeOpen && !FillBar && _Sw05Rules.TrailExit(side, close, Trade.Value); }

		public void Decide() { Decided = true; }
		public void Spend() { AttemptUsed = true; }
	}
}

#if !SW05_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _SW_05_CompositeGapAnd : _VolumeProfileFuturesBase
	{
		// Spec 30 section 8.1: typed nested enums.
		public enum ESide { Both, LongOnly, ShortOnly }                 // default Both
		public enum ESw05ExitMode { Time, AvwapTrail }                  // default Time

		private const string ID = "SW-05";
		private const string RulesVersion = "spec30-rev1.2";

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public ESide Side { get; set; }
		[Input] public ESw05ExitMode ExitMode { get; set; }
		[Input] public int CompositeSessions { get; set; }
		[Input] public int FirstHourMinutes { get; set; }
		[Input] public double GapAtrLong { get; set; }
		[Input] public double GapAtrShort { get; set; }
		[Input] public int HoldSessions { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		public _SW_05_CompositeGapAnd(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Side = ESide.Both; ExitMode = ESw05ExitMode.Time; CompositeSessions = 20; FirstHourMinutes = 60;
			GapAtrLong = 0.25; GapAtrShort = 0.25;
			HoldSessions = 1; NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "SW"; } }

		private IOrderMarket m_le, m_se;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_invalid, m_cfgLogged, m_floorResolved;
		private int m_floorTicks;
		private readonly _Sw05Day m_day = new _Sw05Day();

		// A market entry was sent on the previous bar (the unfilled check drops the GX arm, spec 30 section 4 intra-bar step 3).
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
			NeedsDaily = true; DailyConfig.dataStream = 2; DailyConfig.atrLength = 20; DailyConfig.atrRestartOnRoll = false;   // Rev 1.1 G5: M-DAILY from the Data2 daily series
			GxOrderPrefix = "SW05"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650)
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "SW05LE", EOrderAction.Buy));
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "SW05SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			NeedsDaily = true; DailyConfig.dataStream = 2; DailyConfig.atrRestartOnRoll = false;   /* owner 2026-11-16: carry the 20-day ATR over the roll (PR #46); _CustomSignal reads NeedsDaily / DailyConfig.dataStream inside base.StartCalc, so they are re-applied first */ DailyConfig.atrLength = 20;
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   /* Analyst MC17 (A2-13): DevelopingSource is an [Input]; the chart's saved value replaces the Create() value, so re-apply it */ DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _Sw05Rules.InputProblems(CompositeSessions, FirstHourMinutes, GapAtrLong, GapAtrShort, HoldSessions, NewsExitMinutes, NoEntryMinutesBeforeFlat);
			if (bad.Count > 0)
			{
				m_invalid = true;
				trace(ETraceLevel.Error, ID + " Error: invalid inputs, no trades this run: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_invalid = false; m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false;
			m_day.Reset();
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

		/// <summary>Spec 30 section 4 intra-bar order: (0) the day reset; (1) the AVWAP accumulators, the fill and the trail test (GxInvalidate); (2) GxMinutesToNews,
		/// GxInvalidate cleared when flat, exitBar; (3) the unfilled-entry disarm before any early return; (4) the decision-bar setup and entry.</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();
			DateTime day = tradingDayKey(Bars.Time[0]);
			m_day.Roll(day);                                          // (0) a held position and its trade-owned AVWAP are untouched
			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos);
			DateTime et = ToEastern(Bars.Time[0]);
			bool rthValue = IsRthValueBarEt(et);                      // RTH by ET close time, never IsRth() (Batch 6 B1)
			m_day.Bar(day, rthValue, Bars.High[0], Bars.Low[0], Bars.Close[0], Bars.Volume[0], pos != 0);   // (1)
			if (pos != 0) { track(); trailBar(et); }
			else if (GxInvalidate) GxInvalidate = false;              // (2) cleared whenever flat (section 5, _CustomSignal:7534)
			GxMinutesToNews = minutesToNews();
			exitBar();
			ESw05Decision step = _Sw05Rules.Decision(rthValue, et.TimeOfDay, m_rthStart, FirstHourMinutes, m_day.Decided);
			if (pos != 0) { afterExitBar(); if (step != ESw05Decision.None) heldDecision(day, et); return; }
			if (m_inTrade) onFlat();
			// (3) A market entry sent on the previous bar and still flat: filled and stopped on its fill bar (GX already dropped the arm), or not
			// filled at all (e.g. the Portfolio Trader MM refused it). An unfilled entry must not leave GX armed while flat (Rev 1.1 G5, PS-19:513).
			if (m_sent) { m_sent = false; if (GxArmed) { exitDisarm(); logSkip("unfilled", "the market entry sent on the previous bar did not fill: GX arm dropped (the day stays used)"); } }
			if (m_invalid) return;
			if (step == ESw05Decision.Missed) { m_day.Decide(); logSkip("no-decision-bar", "day " + dayText(day) + ": no Data1 bar closed at " + decisionTime().ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET (first RTH bar after it closed " + et.TimeOfDay.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET): no decision today"); return; }
			if (step == ESw05Decision.Decide) decisionBar(day, et);   // (4)
		}

		private TimeSpan decisionTime() { return m_rthStart + TimeSpan.FromMinutes(FirstHourMinutes); }
		private static string dayText(DateTime day) { return day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }

		/// <summary>Section 4 step 6: the decision bar while a position is open (held from an earlier day): no entry, position-open; the day is decided.</summary>
		private void heldDecision(DateTime day, DateTime et)
		{
			m_day.Decide();
			logSkip("position-open", "day " + dayText(day) + " decision bar " + et.TimeOfDay.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET: a position (side " + m_side + ") is still held from an earlier session, no new entry");
		}

		// ---- the decision (spec 30 section 4 steps 2-8) ----

		/// <summary>The decision bar: the composite and ATR20d (step 2), the gap and acceptance (step 4), then the entry (steps 5-7). Decided once per day.</summary>
		private void decisionBar(DateTime day, DateTime et)
		{
			m_day.Decide();
			string d = dayText(day);
			int n = CompositeSessions, nonPartial = 0;
			List<VpExtra> own = null;
			try { own = OwnCompletedProfiles(n); } catch (Exception) { own = null; }
			if (own != null) foreach (VpExtra e in own) if (e != null && !e.isPartial) nonPartial++;
			VpExtra comp = null;
			if (nonPartial >= n) { try { comp = Composite(1, n); } catch (Exception) { comp = null; } }
			double atr;
			try { atr = DailyContext != null ? DailyContext.Atr20d : double.NaN; } catch (Exception) { atr = double.NaN; }
			double rthOpen = Session != null ? Session.rthOpen : 0, c = Bars.Close[0];
			double vah = comp != null ? comp.vah : double.NaN, val = comp != null ? comp.val : double.NaN, poc = comp != null ? comp.poc : double.NaN;
			bool crosses = comp != null && comp.crossesRoll;
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " LEVEL day(" + d + ") compVah(" + _Sw05Rules.Num(vah) + ") compVal(" + _Sw05Rules.Num(val) + ") compPoc(" + _Sw05Rules.Num(poc) + ") sessions(" + nonPartial + "/" + n
					+ ") crossesRoll(" + crosses + ") atr20d(" + _Sw05Rules.Num(atr) + ") rthOpen(" + _Sw05Rules.Num(rthOpen) + ") close(" + _Sw05Rules.Num(c) + ") avwap(" + _Sw05Rules.Num(m_day.Daily.Value) + ")");
			string key = _Sw05Rules.ContextKey(nonPartial, n, comp != null, crosses, atr);
			if (key != null)
			{
				if (key == "warmup") logSkip(key, "day " + d + ": " + (nonPartial < n ? nonPartial + " of " + n + " completed non-partial Own RTH profiles" : "ATR20d(" + _Sw05Rules.Num(atr) + ") not ready"));
				else if (key == "no-composite") logSkip(key, "day " + d + ": no " + n + "-session Own RTH composite");
				else logSkip(key, "day " + d + ": the " + n + "-session composite spans a roll splice");
				return;
			}
			int side;
			key = _Sw05Rules.SetupKey(rthOpen, vah, val, atr, GapAtrLong, GapAtrShort, c, out side);
			if (key == "no-gap") { logSkip(key, "day " + d + ": rthOpen(" + _Sw05Rules.Num(rthOpen) + ") inside [VAL(" + _Sw05Rules.Num(val) + ") - " + _Sw05Rules.Num(GapAtrShort) + " x ATR20d, VAH(" + _Sw05Rules.Num(vah) + ") + " + _Sw05Rules.Num(GapAtrLong) + " x ATR20d] (ATR20d " + _Sw05Rules.Num(atr) + ")"); return; }
			if (key == "not-accepted") { logSkip(key, "day " + d + ": side(" + side + ") gap, but the " + et.TimeOfDay.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET close(" + _Sw05Rules.Num(c) + ") is not strictly beyond " + (side > 0 ? "VAH(" + _Sw05Rules.Num(vah) : "VAL(" + _Sw05Rules.Num(val)) + ")"); return; }
			entry(day, et, side, c, vah, val, poc, atr, rthOpen);
		}

		private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }   // spec 30 section 4 step 6 / section 7

		/// <summary>The entry gates of spec 30 section 4 step 6 (roll window, EventBlackout, news window, cut-off): null when open, else the skip key.</summary>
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
			if (key == "roll-window") return "trading day " + dayText(day) + " is a roll-window day (G0-c)";
			if (key == "event-blackout") return "tier-1 blackout -2/+10 at " + et.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET";
			if (key == "news") return "minutesTo(" + _Sw05Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + ")";
			return "bar " + et.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET at or after the entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + ")";
		}

		/// <summary>Section 4 steps 5-7: side, the AVWAP wrong-side skip, the stop at the composite edge (cost-floored), stop-beyond-entry, the gates, the attempt, the
		/// sizer, then exitPlan and the market Send in the same CalcBar. Every skip here uses the day's attempt.</summary>
		private void entry(DateTime day, DateTime et, int side, double c, double vah, double val, double poc, double atr, double rthOpen)
		{
			double tick = orderTick(), avwap = m_day.Daily.Value;
			var ctx = new Dictionary<string, string> { { "vah", _Sw05Rules.Num(vah) }, { "val", _Sw05Rules.Num(val) }, { "poc", _Sw05Rules.Num(poc) }, { "atr20d", _Sw05Rules.Num(atr) }, { "rthOpen", _Sw05Rules.Num(rthOpen) },
				{ "avwap", _Sw05Rules.Num(avwap) }, { "hold", HoldSessions.ToString(CultureInfo.InvariantCulture) }, { "exitMode", ExitMode.ToString() } };
			string time = et.TimeOfDay.ToString(@"hh\:mm", CultureInfo.InvariantCulture);
			if (m_day.AttemptUsed) { logSkip("attempt-used", "side(" + side + ") at " + time + " ET: the day's one attempt is already used"); return; }
			ensureFloor();
			double structural = roundPx(EPriceRole.Stop, side > 0, _Sw05Rules.Stop(side, vah, val));   // GX spec rev 1.4 §4.14.4 step 2: the structural stop away from the entry
			double widened = roundPx(EPriceRole.Stop, side > 0, _Sw05Rules.Widen(side, c, structural, m_floorTicks * tick));   // GX spec rev 1.4 §4.14.4 step 3: the widened stop re-rounded
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " SIGNAL side(" + side + ") time(" + time + " ET) entry(" + _Sw05Rules.Num(c) + ") stop(" + _Sw05Rules.Num(widened) + ") structural(" + _Sw05Rules.Num(structural) + ") hold(" + HoldSessions + ") exitMode(" + ExitMode + ")");
			if (!_Sw05Rules.SideAllowed(Side == ESide.LongOnly, Side == ESide.ShortOnly, side)) { m_day.Spend(); logSkip("side-off", "Side(" + Side + ") blocks side(" + side + "): the day is used"); signal(side, c, double.NaN, ctx, false); return; }
			if (ExitMode == ESw05ExitMode.AvwapTrail && _Sw05Rules.AvwapWrongSide(side, c, avwap))
			{
				m_day.Spend();
				logSkip("avwap-wrong-side", "side(" + side + ") close(" + _Sw05Rules.Num(c) + ") strictly " + (side > 0 ? "below" : "above") + " the RTH-open AVWAP(" + _Sw05Rules.Num(avwap) + "): the trail would exit at once, the day is used");
				signal(side, c, double.NaN, ctx, false);
				return;
			}
			if (!_Sw05Rules.StopBeyondEntryOk(side, c, structural, tick) || !_Sw05Rules.StopBeyondEntryOk(side, c, widened, tick)) { m_day.Spend(); logSkip("stop-beyond-entry", "side(" + side + ") entry(" + _Sw05Rules.Num(c) + ") structuralStop(" + _Sw05Rules.Num(structural) + ") stop(" + _Sw05Rules.Num(widened) + ") not at least 1 tick beyond the entry" + ((!(double.IsNaN(widened) || double.IsInfinity(widened)) && side * (c - widened) > 0) ? " risk$/ct(" + _Sw05Rules.Num(Math.Abs(c - widened) * bpv()) + ")" : (!(double.IsNaN(structural) || double.IsInfinity(structural)) && side * (c - structural) > 0) ? " risk$/ct(" + _Sw05Rules.Num(Math.Abs(c - structural) * bpv()) + ")" : (double.IsNaN(widened) || double.IsInfinity(widened)) && (double.IsNaN(structural) || double.IsInfinity(structural)) ? " risk$/ct(n/a: no stop)" : " risk$/ct(n/a: stop on the wrong side of the entry)") + ": the day is used"); signal(side, c, double.NaN, ctx, false); return; }
			string g = gateKey(day);
			if (g != null) { m_day.Spend(); logSkip(g, "side(" + side + ") " + gateDetail(g, day) + ": the day is used"); signal(side, c, double.NaN, ctx, false); return; }
			int q = proposeSize(side, c, structural, widened);
			m_day.Spend();   // the attempt is used here (sent or size-0)
			if (q < 1) { logSkip("size-0", "side(" + side + ") entry(" + _Sw05Rules.Num(c) + ") widenedStop(" + _Sw05Rules.Num(widened) + ") risk$/ct(" + _Sw05Rules.Num(Math.Abs(c - widened) * bpv()) + ") (see the SIZE line for the binding cap): the day is used"); signal(side, c, widened, ctx, false); return; }
			configureGx();
			string name = side > 0 ? "SW05LE" : "SW05SE";
			double gxStop = exitPlan(side > 0, c, structural, q, market(structural), name);
			if (double.IsNaN(gxStop)) { logSkip("plan-rejected", "side(" + side + ") GX exitPlan rejected the plan: the day is used"); signal(side, c, widened, ctx, false); return; }
			if (side > 0) (entryOpen() ? m_le : null)?.Send(q);
			else (entryOpen() ? m_se : null)?.Send(q);
			m_sent = true;
			armed(name, side, c, structural, gxStop, q, ctx);
		}

		// ---- GX (spec 30 section 5) ----

		private void configureGx()
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = ETargetMode.None; GxConfig.T1Value = 0;   // no target (time exit, catalogue SW-05)
			GxConfig.FinalTargetUnit = ETriggerUnit.Points; GxConfig.FinalTargetValue = 0;
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.HoldOvernight;   // owner decision 2026-11-22: keep holding overnight
			GxConfig.FlatByHHMM = -1;                             // the default flat-by (session end - 5 min, early-close aware), used by the hold deadline
			GxConfig.MaxHoldDays = HoldSessions;                  // exit at the HoldSessions-th next trading session's flat-by cutoff
			GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;
			GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;
			GxConfig.NewsExitMinutes = NewsExitMinutes;
			GxConfig.RollExit = ERollExit.FlattenBeforeSplice;    // GX default, set explicitly: a held position is closed before a splice
			GxConfig.ExitControl = EExitControl.None;
		}

		private ExitMarket market(double structural)
		{
			ExitMarket mkt = new ExitMarket();
			mkt.Tick = orderTick(); mkt.FloorTicks = m_floorTicks;
			try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			mkt.EntryStop = structural; mkt.SignalLow = Bars.Low[0]; mkt.SignalHigh = Bars.High[0];   // the decision bar
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);   // Data1 minutes: GX steps on every closed Data1 bar (hold deadline, news window)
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

		/// <summary>Section 5 trail (ExitMode AvwapTrail): after the fill bar, a close strictly through the trade-owned gap AVWAP sets GxInvalidate before exitBar.</summary>
		private void trailBar(DateTime et)
		{
			if (ExitMode != ESw05ExitMode.AvwapTrail || GxInvalidate || m_side == 0) return;
			double c = Bars.Close[0];
			if (!m_day.TrailHit(m_side, c)) return;
			GxInvalidate = true;   // GX exits at market next bar, reason INVALIDATE (logged AVWAP-TRAIL); the host sends no SW05LX / SW05SX
			if (journalOn()) trace(ETraceLevel.Journal, ID + " TRAIL side(" + m_side + ") close(" + _Sw05Rules.Num(c) + ") avwap(" + _Sw05Rules.Num(m_day.Trade.Value) + ") bars(" + m_day.Trade.Bars + ") bar("
				+ et.TimeOfDay.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET): GxInvalidate before exitBar");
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
			r = _Sw05Rules.ExitLabel(r);
			double pnl = NetProfit - m_netAtEntry;
			double rDollars = m_oneR * bpv() * Math.Max(1, m_tradeQty);
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Sw05Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") sessionsHeld(" + m_day.SessionsHeld + ") plannedR$(" + _Sw05Rules.Num(rDollars) + ") pnl$(" + _Sw05Rules.Num(pnl) + ")");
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

		// ---- logging ----

		private void armed(string name, int side, double entry, double structural, double widened, int q, Dictionary<string, string> ctx)
		{
			signal(side, entry, widened, ctx, true);
			if (!journalOn()) return;
			journalArm(name, entry, widened, double.NaN, ctx);
			trace(ETraceLevel.Journal, ID + " ARM " + name + " side(" + side + ") entry(" + _Sw05Rules.Num(entry) + ") stop(" + _Sw05Rules.Num(structural) + ") widenedStop(" + _Sw05Rules.Num(widened) + ") qty(" + q
				+ ") R$(" + _Sw05Rules.Num(q * Math.Abs(entry - widened) * bpv()) + ") floorTicks(" + m_floorTicks + ") hold(" + HoldSessions + " sessions) exitMode(" + ExitMode + ")");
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
			ensureFloor();   // the CFG line reports the floor
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " CFG rules(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") exitMode(" + ExitMode + ") compositeSessions(" + CompositeSessions + ") firstHourMinutes(" + FirstHourMinutes
				+ ") decision(" + decisionTime().ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET) gapAtr(" + _Sw05Rules.Num(GapAtrLong) + "/" + _Sw05Rules.Num(GapAtrShort) + ") holdSessions(" + HoldSessions
				+ ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ") daily(Data2) session(HoldOvernight, cut-off " + NoEntryMinutesBeforeFlat + " min) newsExitMin("
				+ (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off") + ") sizing(" + SizingMode + " risk " + _Sw05Rules.Num(RiskPct) + ") family(" + PortfolioFamily + ")");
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
