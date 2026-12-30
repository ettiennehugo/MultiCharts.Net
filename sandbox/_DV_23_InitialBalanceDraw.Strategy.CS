// ## 1. Identity
// Catalogue ID: DV-23
// ID mapping: DV-23 -> _DV_23_InitialBalanceDraw.Strategy.CS (class _DV_23_InitialBalanceDraw).
// Name: DV-23 initial-balance draw
// Header version: 2
// Rules version: specs/strategies/14-dv-23-initial-balance-draw.md Rev 1.3 (locked 2026-12-27). Full-spec rebuild in place of the 2026-11-15 sandbox port.
// Study class: _DV_23_InitialBalanceDraw
// File: sandbox/_DV_23_InitialBalanceDraw.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/14-dv-23-initial-balance-draw.md Rev 1.3 (catalogue DV-23, sections 2.1-2.3; Dan McKen, Funded Trader Academy, guest in the videos VoyOpvmre9E and P3qeLp497hk).
// Taken from the source: after the IB (09:30-10:30 ET), if neither IB extreme has been traded since 10:30, the first 5-minute close after the decision time above the IB midpoint buys (below it sells), market next bar; stop IB mid -/+ 0.25 x IB range, cost-floored; target IBH - 1 tick (short: IBL + 1 tick); flat by 15:55 ET; one decision per session.
// Research assumption: none beyond the locked spec. A touch (high >= IBH or low <= IBL) counts as traded (locked item 2); the decision is the first 5-minute close strictly after DecisionHHMM (10:35 for 10:30, locked item 1); a close at the midpoint is no trade (locked item 3); an at-mid or no-target skip on the decision bar ends the session (locked item 8). The touch-rate study is offline post-processing of the DV-23 DECIDE / TOUCH lines, not a switch in this file.
//
// ## 3. Hypothesis
// Mechanism: when neither IB extreme has been traded after the IB completes, price inside the IB is drawn toward the IB extreme on its side of the midpoint (guest claim: a 96.4% chance the day hits the IB high or low). A high touch rate does not imply edge: the target is near and the stop is wide, so the payoff decides (catalogue DV-23).
// Link: specs/strategies/14-dv-23-initial-balance-draw.md section 1. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: once the IB is complete (Session.ibComplete, IbRange > 0), every closed Data1 bar whose ET close time is after 10:30 and not after 16:00 feeds the untouched test (TouchInclusive: high >= IBH or low <= IBL). On the first 5-minute close strictly after DecisionHHMM (ET close minute % 5 == 0; 10:35 for the default 1030, 11:05 for 1100) the day is decided: untouched and close > mid -> long DV23LE; close < mid -> short DV23SE; close = mid -> at-mid; target not at least 1 tick beyond the close -> no-target.
// Management: none by the host. GX owns the stop DV23LS / DV23SS, the target limit DV23LT / DV23ST (FinalTargetUnit Points) and the flat-by DV23LX / DV23SX. No break-even, no trail, no adds.
// Exit: GX stop, target at IBH - TargetOffsetTicksLong ticks (short: IBL + TargetOffsetTicksShort ticks), flat by 15:55 ET (early close: RTH close - 5 min), news exit when NewsExitMinutes > 0.
// The host sends no exit order of its own; exitPlan is called in the same CalcBar as the entry Send.
//
// ## 5. Timing
// Signal evaluated: closed Data1 bars only. CalcBar returns unless Bars.Status is EBarState.Close. The 5-minute close is detected by the ET close minute modulo 5 on Data1 (locked item 6: Data1 only).
// Order sent: market next bar DV23LE / DV23SE on the decision bar.
// Can fill: the next Data1 bar. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: none. One decision per session (locked item 4): the day is decided on the decision bar whether or not a trade follows (at-mid, no-target, side-off, a gate or size-0 all end the session, locked item 8).
// Same session after a stop or target: no new entry that session (attempt-used).
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; @NQ as correlated replication. Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute.
// Data1: @ES 1-minute (24h Globex template), dxFeed continuous unadjusted. Tests use data through 2024-12-31 only.
// Data2: Not applicable. 5-minute closes are detected on Data1 (ET close minute % 5 == 0).
// Further series: a 1-day series named by AdvDataStream for ThreeCap.
// Warmup: none beyond today's IB (09:30-10:30 ET from F-SESS).
//
// ## 9. Entry and filters
// All of these must be true: the IB is complete with IbRange > 0, neither IB extreme touched since 10:30 ET (TouchInclusive), the decision bar (first 5-minute close strictly after DecisionHHMM, not after 16:00 ET), the decision close is not at the IB midpoint, the target is at least 1 tick beyond the decision close, the Side input allows the side, not a roll-window day (IsRollWindow(day) || rollOn(1)), no EventBlackout, not inside the NewsExitMinutes window, the entry cutoff is open, flat, and a sizer q of at least 1.
// Skip when: no-ib, ib-touched, at-mid, no-target, side-off, roll-window, event-blackout, news, cutoff, position-open, size-0, plan-rejected, not-filled, attempt-used (rate-limited Info lines through logSkip, each naming the condition and its values).
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it (catalogue 2.1, early closes included).
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, entry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview §7.8.1), or FixedContracts in the mechanics mode. Every entry order sends q; GX plans q lots.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a rate-limited size-0 line, never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: DV23LE / DV23SE (market next bar, Contracts.UserSpecified with q in Send).
// Exit orders: GX only (prefix DV23): DV23LS / DV23SS stop, DV23LT / DV23ST target limit, DV23LX / DV23SX market exits. The host creates no exit orders.
// Fill assumption: next bar for the market entry. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: GxMinutesToNews = minutesToNews() then exitBar on every closed Data1 bar. No break-even, no trail, no partial, no adds.
//
// ## 13. Exits
// Hard stop: IB mid - StopIbLong x IB range (short: + StopIbShort x IB range), widened to the cost floor from the planned entry; GX EntryProvided.
// Target: GX SingleTarget, FinalTargetUnit Points, FinalTargetValue = |target - planned entry| (target = IBH - TargetOffsetTicksLong x tick; short IBL + TargetOffsetTicksShort x tick). A fill that gaps past the target is left to GX (it skips the target; the stop and flat-by manage the rest).
// Time exit: flat by 15:55 ET (GxConfig.SessionExit = FlatBy, FlatByHHMM = -1 = RTH close - 5 min, early-close aware; TimeStopMinutes 0, MaxHoldDays 0). No overnight hold.
// Invalidation: none; a market entry that did not fill drops the GX arm (exitDisarm).
//
// ## 14. Regimes
// Suitable: balanced mornings where neither IB extreme is traded in the first hour after the IB.
// Unsuitable: trend days that break the IB early (no trade: ib-touched); roll-window days; tier-1 news windows.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "PS").
// Engines enabled: F-SESS (Session.ibHigh / ibLow / ibComplete / IbRange, IbMinutes 60, ToEastern, tradingDayKey), M-EVENT (T1 -2/+10), M-INSTR (cost floor, margin rows), embedded GX.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10 (no flatten). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; the IB, the touch test and the decision use closed bars only.
// Repaint: Not applicable (closed bars only).
// Survivorship: Not applicable
// Rolls: no entry on a roll-window day (IsRollWindow(day) || rollOn(1)); the IB is built from today's bars, so no prior-session level crosses a splice.
// Data quality: a missing 10:35 bar moves the decision to the next 5-minute close present; the untouched test then includes the bars up to it.
// Other: ibComplete is already true on the 10:30 bar (the last IB bar); the touch window and the decision start strictly after 10:30 (N7).
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core is fixed; the registered sweep is StopIbLong / StopIbShort {0.25, 0.4} x DecisionHHMM {1030, 1100} (4 cells). The sweep stays in the catalogue.
//
// Input: Side
// Purpose: direction filter (spec 14 section 4 step 9).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly skips short decisions and ShortOnly skips long ones, each with a rate-limited side-off Info line; the day stays decided.
// Interactions: the one decision per session is shared by both sides; the side itself comes from the decision close vs the IB midpoint.
// Fixed or research-tuned: fixed
//
// Input: DecisionHHMM
// Purpose: the decision time (spec 14 section 4 step 3; locked items 1 and 5).
// Default: 1030
// Units: ET clock, HHMM
// Range: a valid HHMM with 1030 <= value <= 1400 (otherwise invalid: an Error line, no trades this run)
// Effect: the first closed Data1 bar whose ET close time is strictly after this time and on a 5-minute boundary (minute % 5 == 0, not after 16:00 ET) is the decision bar (10:35 for 1030, 11:05 for 1100).
// Interactions: the untouched test always runs from 10:30 ET (locked item 5); NoEntryMinutesBeforeFlat (a decision inside the cut-off window skips with cutoff).
// Fixed or research-tuned: research-tuned (sweep axis {1030, 1100})
//
// Input: StopIbLong
// Purpose: the long stop below the IB midpoint (spec 14 section 5).
// Default: 0.25
// Units: multiple of the IB range (not a percentage)
// Range: greater than 0 (0 or less is invalid: an Error line, no trades this run)
// Effect: the long stop sits at IB mid - StopIbLong x IB range, widened to the cost floor from the planned entry when closer.
// Interactions: the sizer risk (qR) follows the widened stop distance.
// Fixed or research-tuned: research-tuned (sweep axis {0.25, 0.4})
//
// Input: StopIbShort
// Purpose: the short stop above the IB midpoint (spec 14 section 5a).
// Default: 0.25
// Units: multiple of the IB range (not a percentage)
// Range: greater than 0 (0 or less is invalid: an Error line, no trades this run)
// Effect: the short stop sits at IB mid + StopIbShort x IB range, widened to the cost floor from the planned entry when closer.
// Interactions: the sizer risk (qR) follows the widened stop distance.
// Fixed or research-tuned: research-tuned (sweep axis {0.25, 0.4})
//
// Input: TargetOffsetTicksLong
// Purpose: the long target inside the IB high (spec 14 section 5).
// Default: 1
// Units: ticks
// Range: 0 or more (a negative value is invalid: an Error line, no trades this run)
// Effect: long target = IBH - TargetOffsetTicksLong x tick, handed to GX as FinalTargetValue = |target - planned entry| points; no-target skip when it is not at least 1 tick above the decision close.
// Interactions: TouchInclusive (an untouched IBH is above every bar high since 10:30).
// Fixed or research-tuned: fixed (catalogue DV-23)
//
// Input: TargetOffsetTicksShort
// Purpose: the short target inside the IB low (spec 14 section 5a).
// Default: 1
// Units: ticks
// Range: 0 or more (a negative value is invalid: an Error line, no trades this run)
// Effect: short target = IBL + TargetOffsetTicksShort x tick, handed to GX as FinalTargetValue = |target - planned entry| points; no-target skip when it is not at least 1 tick below the decision close.
// Interactions: TouchInclusive (an untouched IBL is below every bar low since 10:30).
// Fixed or research-tuned: fixed (catalogue DV-23)
//
// Input: TouchInclusive
// Purpose: what counts as a traded IB extreme (spec 14 section 4 step 2; locked item 2).
// Default: true
// Units: bool
// Range: true, false
// Effect: true: a bar high >= IBH or low <= IBL after 10:30 ET counts as touched (no trade that session, ib-touched). false: the port's strict high > IBH or low < IBL.
// Interactions: the same rule marks the later hits in the TOUCH line (touch-rate study).
// Fixed or research-tuned: fixed (locked true)
//
// Input: NewsExitMinutes
// Purpose: pre-release exit and entry gate before a tier-1 event (spec 14 section 7).
// Default: 0 (off)
// Units: minutes
// Range: 0 to 120 (outside is invalid: an Error line, no trades this run)
// Effect: when above 0, GX exits before a tier-1 release (GxMinutesToNews = minutesToNews() before every exitBar) and 0 < MinutesTo(T1) < NewsExitMinutes + Data1 bar minutes blocks the entry (news).
// Interactions: EventBlackout -2/+10 (always on) blocks entries separately (event-blackout).
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: no new entry in the last N minutes before the date-aware flat-by cutoff (catalogue 2.1: no new entries after 15:30; flat by 15:55).
// Default: 25 minutes (owner 2026-11-22 22:50 CT).
// Units: minutes
// Range: 0 or more (a negative value is invalid: an Error line, no trades this run). 0 disables the window (the flat-by cutoff itself still blocks).
// Effect: an entry order is not sent when its fill bar (the next bar) would end at or after the cutoff minus N minutes (cutoff skip). An early close moves it (ES 13:10 ET flat: none from 12:45 ET).
// Interactions: the flat-by cutoff (GX FlatBy, early-close aware); DecisionHHMM.
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview §7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset.
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1; AdvDataStream 0 or a Data index.
// Effect: sets the entry size through proposeSize(side, entry, structuralStop, widenedStop). ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT); q < 1 skips (size-0), never a forced 1.
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-11-15 (kept for the 2026-12-27 rebuild). No result for this file has been read.
// catalogue-default: first measure the touch rate (how often either IB extreme is traded after the decision on untouched days, vs the 96.4% claim), then judge by K-RW and K-RT after costs and the catalogue Gate-3 kill (catalogue section 2.3). The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/Dv23Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified.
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
// Uncertainty: no run yet; the touch rate is unmeasured; the holdout still sealed.
// No automatic retune. No autonomous live trading. A later parameter change is a new set, written offline.
//
// ## 21. Log diagnostics
// journalArm name: DV23LE / DV23SE.
// logSignal tag: DV-23
// Skip / flatten lines: DV-23 CFG / IB / DECIDE / TOUCH / ARM / EXIT, and logSkip reasons (section 9). The DECIDE and TOUCH lines (Info, once per session) are the touch-rate record.
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the CFG, IB, DECIDE, TOUCH and skip lines). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together, also rename the internal _Dv23Rules and _Dv23Day.
// The pure rules (_Dv23Rules, _Dv23Day) compile off-MC under DV23_OFFMC for tests/Dv23Tests; the strategy class is behind #if !DV23_OFFMC.
// Catalogue rule 2 ("after an IB break, disable counter-direction trades") is a filter for other ideas; DV-23 already stops when either extreme is touched, so it is not coded here.
// No sandbox file derives from this class.
// IOG is disabled.


using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>DV-23 rules that do not touch MultiCharts (spec 14 sections 4, 5, 5a, 8). tests/Dv23Tests compiles this file with DV23_OFFMC.</summary>
	internal static class _Dv23Rules
	{
		/// <summary>Spec 14 section 2: the IB ends at 10:30 ET (RthStart + IbMinutes 60); the touch window and the decision start strictly after it.</summary>
		public static readonly TimeSpan IbEnd = new TimeSpan(10, 30, 0), RthEnd = new TimeSpan(16, 0, 0);
		/// <summary>Section 8.1: DecisionHHMM range 1030 &lt;= value &lt;= 1400.</summary>
		public const int DecisionMin = 1030, DecisionMax = 1400;
		/// <summary>Locked item 6: 5-minute closes on Data1 by the ET close minute modulo 5.</summary>
		public const int FiveMinutes = 5;

		/// <summary>Section 4 step 2: a closed bar whose ET close time is after the IB end and not after 16:00 ET feeds the untouched test.</summary>
		public static bool InTouchWindow(TimeSpan closeEt, TimeSpan ibEnd) { return closeEt > ibEnd && closeEt <= RthEnd; }
		/// <summary>Locked item 6: the bar closes a 5-minute bucket (ET close minute % 5 == 0, whole minutes).</summary>
		public static bool FiveMinuteClose(TimeSpan closeEt) { return closeEt.Seconds == 0 && ((int)closeEt.TotalMinutes) % FiveMinutes == 0; }
		/// <summary>Section 4 step 3 (locked items 1 and 5): a 5-minute close strictly after DecisionHHMM and not after 16:00 ET (10:35 for 1030, 11:05 for 1100).</summary>
		public static bool IsDecisionBar(TimeSpan closeEt, int decisionHhmm) { return closeEt > Hhmm(decisionHhmm) && closeEt <= RthEnd && FiveMinuteClose(closeEt); }

		/// <summary>Section 4 step 2 (locked item 2): inclusive (high &gt;= IBH or low &lt;= IBL) or the port's strict (&gt; / &lt;) touch.</summary>
		public static bool Touches(double high, double low, double ibHigh, double ibLow, bool inclusive) { return TouchesHigh(high, ibHigh, inclusive) || TouchesLow(low, ibLow, inclusive); }
		public static bool TouchesHigh(double high, double ibHigh, bool inclusive) { return inclusive ? high >= ibHigh : high > ibHigh; }
		public static bool TouchesLow(double low, double ibLow, bool inclusive) { return inclusive ? low <= ibLow : low < ibLow; }

		public static double Mid(double ibHigh, double ibLow) { return (ibHigh + ibLow) / 2.0; }
		/// <summary>Section 4 step 4 (locked item 3): +1 above the midpoint, -1 below, 0 at it (within a millionth of a tick).</summary>
		public static int SideOf(double close, double mid, double tick)
		{
			if (Math.Abs(close - mid) <= Eps(tick)) return 0;
			return close > mid ? +1 : -1;
		}
		/// <summary>Sections 5 / 5a: long target IBH - offset ticks, short target IBL + offset ticks.</summary>
		public static double Target(int side, double ibHigh, double ibLow, int offsetTicks, double tick) { return side > 0 ? ibHigh - offsetTicks * tick : ibLow + offsetTicks * tick; }
		/// <summary>Section 4 step 5: the target is at least 1 tick beyond the decision close (long above, short below).</summary>
		public static bool TargetRoom(int side, double close, double target, double tick) { return side * (target - close) >= tick - Eps(tick); }
		/// <summary>Sections 5 / 5a: the structural stop IB mid -/+ StopIb x IB range.</summary>
		public static double Stop(int side, double mid, double width, double stopIb) { return mid - side * stopIb * width; }
		/// <summary>Cost floor: a stop closer than floorDistance to the entry moves out to it; 0 (no cost row) leaves it unchanged.</summary>
		public static double Widen(int side, double entry, double stop, double floorDistance)
		{
			if (floorDistance > 0 && side * (entry - stop) < floorDistance) return entry - side * floorDistance;
			return stop;
		}
		/// <summary>True when the stop sits on the loss side of the entry (a plan exitPlan and the sizer can use).</summary>
		/// <summary>GX spec rev 1.4 §4.14.4 step 4: the stop is at least 1 tick beyond the planned entry; tick-relative tolerance 1e-6 x tick, exact on grid prices for any tick size.</summary>
		public static bool StopOk(int side, double entry, double stop, double tick)
		{
			if (double.IsNaN(entry) || double.IsNaN(stop)) return false;
			double tol = 1e-6 * tick;
			return side > 0 ? stop <= entry - tick + tol : side < 0 && stop >= entry + tick - tol;
		}
		public static bool StopValid(int side, double entry, double stop) { return !double.IsNaN(entry) && !double.IsNaN(stop) && side * (entry - stop) > 0; }

		/// <summary>Section 4 steps 1-5 on the decision bar: null when the day has a side and a target, else the skip key (no-ib, ib-touched, at-mid, no-target).
		/// The side is set whenever the close is off the midpoint, so a no-target skip still names it.</summary>
		public static string Decide(bool ibReady, bool touched, double close, double ibHigh, double ibLow, double tick, int offsetTicksLong, int offsetTicksShort, out int side, out double target)
		{
			side = 0; target = double.NaN;
			if (!ibReady || !(ibHigh - ibLow > 0)) return "no-ib";
			if (touched) return "ib-touched";
			side = SideOf(close, Mid(ibHigh, ibLow), tick);
			if (side == 0) return "at-mid";
			target = TickGrid.Round(EPriceRole.Target, side > 0, Target(side, ibHigh, ibLow, side > 0 ? offsetTicksLong : offsetTicksShort, tick), tick);   // GX spec rev 1.4 §4.14.4 step 5: the target away from the entry, before the room check
			if (!TargetRoom(side, close, target, tick)) return "no-target";
			return null;
		}

		/// <summary>An ET clock HHMM as a TimeSpan (no validation).</summary>
		public static TimeSpan Hhmm(int hhmm) { return new TimeSpan(hhmm / 100, hhmm % 100, 0); }
		public static bool ValidHhmm(int hhmm) { return hhmm >= 0 && hhmm <= 2359 && hhmm % 100 <= 59; }

		/// <summary>The invalid-input list of StartCalc (an Error line and no trades when not empty). Pairs are (long, short).</summary>
		public static List<string> InputProblems(int decisionHhmm, double stopIbLong, double stopIbShort, int offsetTicksLong, int offsetTicksShort, int newsExitMinutes, int noEntryMinutesBeforeFlat)
		{
			var bad = new List<string>();
			if (!ValidHhmm(decisionHhmm) || decisionHhmm < DecisionMin || decisionHhmm > DecisionMax) bad.Add("DecisionHHMM(" + decisionHhmm.ToString(CultureInfo.InvariantCulture) + ") must be a valid HHMM in [1030, 1400]");
			if (!(stopIbLong > 0) || !(stopIbShort > 0)) bad.Add("StopIbLong / StopIbShort must be > 0");
			if (offsetTicksLong < 0 || offsetTicksShort < 0) bad.Add("TargetOffsetTicksLong / TargetOffsetTicksShort must be >= 0");
			if (newsExitMinutes < 0 || newsExitMinutes > 120) bad.Add("NewsExitMinutes(" + newsExitMinutes.ToString(CultureInfo.InvariantCulture) + ") must be 0..120");
			if (noEntryMinutesBeforeFlat < 0) bad.Add("NoEntryMinutesBeforeFlat(" + noEntryMinutesBeforeFlat.ToString(CultureInfo.InvariantCulture) + ") must be >= 0");
			return bad;
		}

		public static string Num(double v) { return double.IsNaN(v) ? "NaN" : v.ToString("0.####", CultureInfo.InvariantCulture); }
		private static double Eps(double tick) { return Math.Abs(tick) * 1e-6; }
	}

	/// <summary>The DV-23 trading-day record (spec 14 section 4): today's IB, the untouched test since 10:30, the one decision, and the later
	/// IB-extreme hits for the touch-rate TOUCH line (sections 9 / 10).</summary>
	internal sealed class _Dv23Day
	{
		public DateTime Day { get; private set; }
		public bool IbReady { get; private set; }
		public double IbHigh { get; private set; }
		public double IbLow { get; private set; }
		public bool Touched { get; private set; }
		public bool Decided { get; private set; }
		/// <summary>The decision bar was reached with the IB ready and untouched: a touch-rate sample (traded or not).</summary>
		public bool Sampled { get; private set; }
		public int Side { get; private set; }
		public bool Traded { get; private set; }
		public bool HitHigh { get; private set; }
		public bool HitLow { get; private set; }
		public bool TouchLogged { get; private set; }
		public double Mid { get { return IbReady ? _Dv23Rules.Mid(IbHigh, IbLow) : double.NaN; } }
		public double Width { get { return IbReady ? IbHigh - IbLow : double.NaN; } }
		/// <summary>A TOUCH line is still owed for this day.</summary>
		public bool TouchPending { get { return Sampled && !TouchLogged; } }

		public _Dv23Day() { Reset(); }

		public void Reset()
		{
			Day = DateTime.MinValue; IbReady = false; IbHigh = IbLow = double.NaN;
			Touched = Decided = Sampled = Traded = HitHigh = HitLow = TouchLogged = false; Side = 0;
		}

		/// <summary>A new trading day resets everything; returns true on the change.</summary>
		public bool Roll(DateTime day)
		{
			if (day == Day) return false;
			Reset(); Day = day;
			return true;
		}

		/// <summary>Section 4 step 1: the IB, once per day, when Session.ibComplete with IbRange &gt; 0. Returns true when it was set now.</summary>
		public bool SetIb(double ibHigh, double ibLow)
		{
			if (IbReady || !(ibHigh - ibLow > 0)) return false;
			IbReady = true; IbHigh = ibHigh; IbLow = ibLow;
			return true;
		}

		/// <summary>Section 4 step 2: one closed bar in the touch window (ET close after 10:30). Before the decision it feeds the untouched test
		/// (the decision bar itself included); after an untouched decision it records the later hits until the TOUCH line is written.</summary>
		public void Bar(double high, double low, bool inclusive)
		{
			if (!IbReady) return;
			if (!Decided) { if (_Dv23Rules.Touches(high, low, IbHigh, IbLow, inclusive)) Touched = true; return; }
			if (!TouchPending) return;
			if (_Dv23Rules.TouchesHigh(high, IbHigh, inclusive)) HitHigh = true;
			if (_Dv23Rules.TouchesLow(low, IbLow, inclusive)) HitLow = true;
		}

		/// <summary>Section 4 step 7 (locked items 4 and 8): the one decision of the day, traded or not.</summary>
		public void Decide(int side)
		{
			Decided = true; Side = side;
			Sampled = IbReady && !Touched;
		}

		public void MarkTraded() { Traded = true; }
		public void MarkTouchLogged() { TouchLogged = true; }
	}
}

#if !DV23_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _DV_23_InitialBalanceDraw : _VolumeProfileFuturesBase
	{
		// Spec 14 section 8.1: typed nested enum.
		public enum ESide { Both, LongOnly, ShortOnly }     // default Both

		private const string ID = "DV-23";
		private const string RulesVersion = "spec14-rev1.3";

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public ESide Side { get; set; }
		[Input] public int DecisionHHMM { get; set; }
		[Input] public double StopIbLong { get; set; }
		[Input] public double StopIbShort { get; set; }
		[Input] public int TargetOffsetTicksLong { get; set; }
		[Input] public int TargetOffsetTicksShort { get; set; }
		[Input] public bool TouchInclusive { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		public _DV_23_InitialBalanceDraw(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Side = ESide.Both; TouchInclusive = true;
			DecisionHHMM = 1030;
			StopIbLong = 0.25; StopIbShort = 0.25;
			TargetOffsetTicksLong = 1; TargetOffsetTicksShort = 1;
			NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "PS"; } }

		private IOrderMarket m_le, m_se;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_invalid, m_cfgLogged, m_floorResolved;
		private int m_floorTicks;
		private readonly _Dv23Day m_st = new _Dv23Day();
		// A market entry was sent on the previous bar (the unfilled check drops the GX arm).
		private bool m_mktSent;

		// Trade state.
		private bool m_inTrade;
		private int m_side, m_tradeQty;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR;

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			GxOrderPrefix = "DV23"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "DV23LE", EOrderAction.Buy));
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "DV23SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _Dv23Rules.InputProblems(DecisionHHMM, StopIbLong, StopIbShort, TargetOffsetTicksLong, TargetOffsetTicksShort, NewsExitMinutes, NoEntryMinutesBeforeFlat);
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
			m_st.Reset(); m_mktSent = false;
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
			TimeSpan et = ToEastern(Bars.Time[0]).TimeOfDay;
			DateTime day = tradingDayKey(Bars.Time[0]);
			if (day != m_st.Day) newDay(day);
			observe(et, day);   // the IB, the untouched test and the later hits run on every closed bar, in or out of a position
			if (m_st.TouchPending && gxPastFlatCutoff(-1)) logTouch("flat-by");
			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos);
			if (pos != 0) track();
			GxMinutesToNews = minutesToNews();
			exitBar();
			if (pos != 0) { afterExitBar(); inPosition(et, day); return; }
			if (m_inTrade) onFlat();
			if (m_mktSent) { m_mktSent = false; if (GxArmed) notFilled(); }
			if (m_invalid) return;
			if (m_st.Decided) { attemptUsed(et); return; }
			if (!_Dv23Rules.IsDecisionBar(et, DecisionHHMM)) return;
			decide(day, et);
		}

		// ---- the day (spec 14 section 4 steps 1-2) ----

		/// <summary>A new trading day: the owed TOUCH line of the previous day (no flat-by bar seen), then the day record resets.</summary>
		private void newDay(DateTime day)
		{
			if (m_st.TouchPending) logTouch("day-end");
			m_st.Roll(day);
			if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
			m_mktSent = false;
		}

		private TimeSpan ibEnd() { return m_rthStart + TimeSpan.FromMinutes(IbMinutes); }   // 10:30 ET (IbMinutes 60, _Dv23Rules.IbEnd)

		/// <summary>Section 4 steps 1-2: the IB once Session.ibComplete with IbRange &gt; 0 (the 10:30 bar itself, N7); then every closed bar with an
		/// ET close time after 10:30 feeds the untouched test until the decision, and the later hits after it.</summary>
		private void observe(TimeSpan et, DateTime day)
		{
			SessionStats s = Session;
			if (!m_st.IbReady && s != null && s.ibComplete && s.IbRange > 0 && m_st.SetIb(s.ibHigh, s.ibLow)) logIb(day);
			if (_Dv23Rules.InTouchWindow(et, ibEnd())) m_st.Bar(Bars.High[0], Bars.Low[0], TouchInclusive);
		}

		/// <summary>In position (not possible on the decision bar with one decision per day and the 15:55 flat-by): a decision bar reached in
		/// position still decides the day.</summary>
		private void inPosition(TimeSpan et, DateTime day)
		{
			if (m_st.Decided || !_Dv23Rules.IsDecisionBar(et, DecisionHHMM)) return;
			m_st.Decide(0);
			logSkip("position-open", "decision bar " + et.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET reached in position: no decision for " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
		}

		/// <summary>Locked item 4: no re-entry after the day's trade; one rate-limited line per day on a later 5-minute close.</summary>
		private void attemptUsed(TimeSpan et)
		{
			if (!m_st.Traded || !_Dv23Rules.FiveMinuteClose(et) || !entryOpen()) return;
			logSkip("attempt-used", "bar " + et.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET: the day's one decision was traded (one decision per session, no re-entry after an exit)");
		}

		// ---- the decision (spec 14 section 4 steps 3-7, section 5a) ----

		private void decide(DateTime day, TimeSpan et)
		{
			double close = Bars.Close[0], tick = orderTick();
			int side; double target;
			string key = _Dv23Rules.Decide(m_st.IbReady, m_st.Touched, close, m_st.IbHigh, m_st.IbLow, tick, TargetOffsetTicksLong, TargetOffsetTicksShort, out side, out target);
			m_st.Decide(side);   // one decision per session, traded or not; at-mid / no-target end the session (locked item 8)
			logDecide(day, et, close, side, target, key);
			if (key != null) { logSkip(key, decideDetail(key, et, close, side, target)); return; }
			var ctx = new Dictionary<string, string> { { "ibHigh", _Dv23Rules.Num(m_st.IbHigh) }, { "ibLow", _Dv23Rules.Num(m_st.IbLow) }, { "mid", _Dv23Rules.Num(m_st.Mid) }, { "target", _Dv23Rules.Num(target) }, { "decision", et.ToString(@"hh\:mm", CultureInfo.InvariantCulture) } };
			if ((Side == ESide.LongOnly && side < 0) || (Side == ESide.ShortOnly && side > 0)) { logSkip("side-off", "side(" + side + ") blocked by Side(" + Side + "): the day is decided"); signal(side, close, double.NaN, ctx, false); return; }
			string g = gateKey(day);
			if (g != null) { logSkip(g, "side(" + side + ") " + gateDetail(g, day) + ": the day is decided"); signal(side, close, double.NaN, ctx, false); return; }
			double structural = roundPx(EPriceRole.Stop, side > 0, _Dv23Rules.Stop(side, m_st.Mid, m_st.Width, side > 0 ? StopIbLong : StopIbShort));   // GX spec rev 1.4 §4.14.4 step 2: the structural stop away from the entry
			if (!_Dv23Rules.StopOk(side, close, structural, tick)) { double bpvS = 0; try { bpvS = Bars.Info.BigPointValue; } catch (Exception) { } logSkip("plan-rejected", "side(" + side + ") entry(" + _Dv23Rules.Num(close) + ") stop(" + _Dv23Rules.Num(structural) + ") not at least 1 tick beyond the entry" + (double.IsNaN(structural) || double.IsInfinity(structural) ? " risk$/ct(n/a: no stop)" : !(side * (close - structural) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _Dv23Rules.Num(Math.Abs(close - structural) * bpvS) + ")")); return; }   // GX spec rev 1.4 §4.14.4 step 4: StopOk on the rounded structural and the rounded widened stop before proposeSize
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, side > 0, _Dv23Rules.Widen(side, close, structural, m_floorTicks * tick));   // GX spec rev 1.4 §4.14.4 step 3: the widened stop re-rounded
			if (!_Dv23Rules.StopOk(side, close, widened, tick)) { double bpvS = 0; try { bpvS = Bars.Info.BigPointValue; } catch (Exception) { } logSkip("plan-rejected", "side(" + side + ") entry(" + _Dv23Rules.Num(close) + ") widenedStop(" + _Dv23Rules.Num(widened) + ") not at least 1 tick beyond the entry" + (double.IsNaN(widened) || double.IsInfinity(widened) ? " risk$/ct(n/a: no stop)" : !(side * (close - widened) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _Dv23Rules.Num(Math.Abs(close - widened) * bpvS) + ")")); return; }
			int q = proposeSize(side, close, structural, widened);
			if (q < 1) { sizeZero(side, close, widened); signal(side, close, widened, ctx, false); return; }
			configureGx(target, close);
			string name = side > 0 ? "DV23LE" : "DV23SE";
			double gxStop = exitPlan(side > 0, close, structural, q, market(structural), name);
			if (double.IsNaN(gxStop)) { logSkip("plan-rejected", "side(" + side + ") GX exitPlan rejected the plan"); return; }
			if (side > 0) (entryOpen() ? m_le : null)?.Send(q);
			else (entryOpen() ? m_se : null)?.Send(q);
			m_mktSent = true;
			m_st.MarkTraded();
			armed(name, side, close, structural, gxStop, target, q, ctx);
		}

		private string decideDetail(string key, TimeSpan et, double close, int side, double target)
		{
			string at = "decision bar " + et.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET close(" + _Dv23Rules.Num(close) + ")";
			if (key == "no-ib") return at + ": the IB is not complete or its range is not positive (Session.ibComplete / IbRange): no trade today";
			if (key == "ib-touched") return at + ": an IB extreme was traded since 10:30 ET (IBH " + _Dv23Rules.Num(m_st.IbHigh) + ", IBL " + _Dv23Rules.Num(m_st.IbLow) + ", TouchInclusive " + TouchInclusive + "): no trade today";
			if (key == "at-mid") return at + " equals the IB mid(" + _Dv23Rules.Num(m_st.Mid) + "): no trade, the session ends (locked item 8)";
			return at + " side(" + side + ") target(" + _Dv23Rules.Num(target) + ") is not at least 1 tick beyond the close: no trade, the session ends (locked item 8)";
		}

		private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }   // spec 14 section 4 step 6 / section 7 (PS-02:893)

		/// <summary>The entry gates of spec 14 section 4 step 6 (roll window, EventBlackout, news window, cut-off): null when open, else the skip key.</summary>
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
			if (key == "news") return "minutesTo(" + _Dv23Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + ")";
			return "bar " + et.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET at or after the entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + ")";
		}

		/// <summary>The market entry sent on the decision bar did not fill (flat on the next bar, GX still armed, e.g. an MM denial): drop the arm.</summary>
		private void notFilled()
		{
			exitDisarm();
			logSkip("not-filled", "the market entry sent on the decision bar did not fill; GX arm dropped (exitDisarm), the day stays decided");
		}

		// ---- GX (spec 14 section 5) ----

		private void configureGx(double target, double entry)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = ETargetMode.SingleTarget; GxConfig.T1Value = 0;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;   // a price level (the default is RMultiple)
			GxConfig.FinalTargetValue = Math.Abs(target - entry);
			GxConfig.BreakEven = EBreakEven.Off;   // B3: the default AfterT1 with no T1 would fall back to AtTrigger at +1 R
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = -1;   // N6: the default flat-by (15:55 ET, early-close aware); no overnight hold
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
			mkt.EntryStop = structural; mkt.SignalLow = Bars.Low[0]; mkt.SignalHigh = Bars.High[0];   // the decision bar
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);   // Data1 minutes: GX steps on every closed Data1 bar (flat-by cutoff, news window)
			return mkt;
		}

		// ---- position ----

		private void onFill(int pos)
		{
			m_inTrade = true; m_mktSent = false;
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
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Dv23Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") plannedR$(" + _Dv23Rules.Num(rDollars) + ") pnl$(" + _Dv23Rules.Num(pnl) + ")");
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
			signal(side, entry, widened, ctx, true);
			if (!journalOn()) return;
			journalArm(name, entry, widened, target, ctx);
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			trace(ETraceLevel.Journal, ID + " ARM " + name + " side(" + side + ") entry(" + _Dv23Rules.Num(entry) + ") stop(" + _Dv23Rules.Num(structural) + ") widenedStop(" + _Dv23Rules.Num(widened) + ") target(" + _Dv23Rules.Num(target)
				+ ") targetPts(" + _Dv23Rules.Num(Math.Abs(target - entry)) + ") qty(" + q + ") R$(" + _Dv23Rules.Num(q * Math.Abs(entry - widened) * bpv) + ") floorTicks(" + m_floorTicks + ")");
		}

		private void sizeZero(int side, double entry, double widened)
		{
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			logSkip("size-0", "side(" + side + ") market entry(" + _Dv23Rules.Num(entry) + ") widenedStop(" + _Dv23Rules.Num(widened) + ") risk$/ct(" + _Dv23Rules.Num(Math.Abs(entry - widened) * bpv) + ") (see the SIZE line for the binding cap): the day is decided");
		}

		private void signal(int side, double price, double stop, Dictionary<string, string> ctx, bool taken)
		{
			logSignal(ID, side, price, double.IsNaN(stop) ? price : stop, ctx, taken);
		}

		/// <summary>Section 9: once per session when the IB completes.</summary>
		private void logIb(DateTime day)
		{
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " IB day(" + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ") ibHigh(" + _Dv23Rules.Num(m_st.IbHigh) + ") ibLow(" + _Dv23Rules.Num(m_st.IbLow) + ") mid(" + _Dv23Rules.Num(m_st.Mid) + ") width(" + _Dv23Rules.Num(m_st.Width) + ")");
		}

		/// <summary>Section 9 / 10: the once-per-session DECIDE line, traded or not (the touch-rate record).</summary>
		private void logDecide(DateTime day, TimeSpan et, double close, int side, double target, string key)
		{
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " DECIDE day(" + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ") bar(" + et.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET) touched(" + (m_st.Touched ? "yes" : "no") + ") close(" + _Dv23Rules.Num(close)
				+ ") mid(" + _Dv23Rules.Num(m_st.Mid) + ") ibHigh(" + _Dv23Rules.Num(m_st.IbHigh) + ") ibLow(" + _Dv23Rules.Num(m_st.IbLow) + ") side(" + side + ") target(" + _Dv23Rules.Num(target) + ") result(" + (key ?? "setup") + ")");
		}

		/// <summary>Section 9 / 10: at the flat-by (or the day end), whether either IB extreme was touched after an untouched decision.</summary>
		private void logTouch(string at)
		{
			m_st.MarkTouchLogged();
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " TOUCH day(" + m_st.Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ") side(" + m_st.Side + ") hit(" + (m_st.HitHigh || m_st.HitLow ? "yes" : "no") + ") hitHigh(" + (m_st.HitHigh ? "yes" : "no")
				+ ") hitLow(" + (m_st.HitLow ? "yes" : "no") + ") traded(" + (m_st.Traded ? "yes" : "no") + ") at(" + at + ")");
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
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") DecisionHHMM(" + DecisionHHMM.ToString("0000", CultureInfo.InvariantCulture) + " ET, first 5m close after) stopIb(" + _Dv23Rules.Num(StopIbLong) + "/" + _Dv23Rules.Num(StopIbShort)
				+ ") targetOffsetTicks(" + TargetOffsetTicksLong + "/" + TargetOffsetTicksShort + ") touchInclusive(" + TouchInclusive + ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ") session(flat-by 15:55 ET, cut-off " + NoEntryMinutesBeforeFlat
				+ " min) newsExitMin(" + (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off") + ") sizing(" + SizingMode + " risk " + _Dv23Rules.Num(RiskPct) + ") family(" + PortfolioFamily + ")");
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
