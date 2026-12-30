// ## 1. Identity
// Catalogue ID: PS-19
// ID mapping: PS-19 -> _PS_19_PoorHighRun.Strategy.CS (class _PS_19_PoorHighRun).
// Name: PS-19 prior-session poor high or poor low run-through
// Header version: 2
// Rules version: specs/strategies/13-ps-19-poor-high-low-run-through.md Rev 1.2 (locked 2026-12-27). Full-spec rebuild in place of the 2026-11-15 engines-manual example 22 port.
// Study class: _PS_19_PoorHighRun
// File: sandbox/_PS_19_PoorHighRun.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/13-ps-19-poor-high-low-run-through.md Rev 1.2 (catalogue PS-19, sections 2.1-2.3; Keller B1 card 3.5 re-cast as a run-through trade; engines manual section 3.25, example 22).
// Taken from the source: the prior RTH profile's poor high (short: poor low) as the level, the first closed 5-minute close at least delta beyond it with the 5-minute close time in [09:45, 14:30] ET, delta = max(2 ticks, 0.10 x ATR5), the market entry, the 0.5 x ATR5 stop back inside the level, the 1.0 R target (sweep 0.75 / 1 / 1.5), flat by 15:55 ET, one trade per day.
// Research assumption: none beyond the locked spec. The example 22 port (fixed 2-tick delta, Data1 time window, Gate / ExitMode presets, local exit orders) is replaced by this rebuild; the file and class name are kept (spec 13 section 14 item 6).
//
// ## 3. Hypothesis
// Mechanism: a poor (flat, unfinished) high has resting buy stops above it; once price trades through, those stops fill and add momentum. The break, not the magnet, is the edge (catalogue PS-19, a hypothesis).
// Link: specs/strategies/13-ps-19-poor-high-low-run-through.md section 1. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: the first closed 5-minute close >= L + delta (short: <= L - delta), the 5-minute close time in [WindowStartHHMM, WindowEndHHMM] ET (09:45-14:30, both inclusive), L = the prior RTH high (short: low) chosen by LevelMode (default PoorOnly).
// Management: none by the host. GX holds the stop, the single target and the flat-by exit; no break-even, no trail, no adds.
// Exit: GX stop PS19LS / PS19SS, target PS19LT / PS19ST at TargetR x R, flat by 15:55 ET (PS19LX / PS19SX); a news exit when NewsExitMinutes > 0.
// The host sends no exit order of its own; exitPlan is called in the same CalcBar as the entry Send, with the qualifying 5-minute close as the planned entry.
//
// ## 5. Timing
// Signal evaluated: closed bars only. CalcBar returns unless Bars.Status is EBarState.Close; the signal logic runs once per new closed 5-minute Data2 bar (HtfClosedBar(2, ...)).
// Order sent: market next bar PS19LE / PS19SE on the Data1 bar that sees the qualifying 5-minute close.
// Can fill: the next Data1 bar. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: one trade per day, both sides together. The day's first qualifying close uses the day whether it is traded or blocked by a gate, Side or the sizer (locked, section 14 item 5).
// Same session after a stop: no.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; @NQ as the correlated replication. Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Data1: @ES 1-minute, dxFeed continuous unadjusted, 24h Globex template. Tests use data through 2024-12-31 only.
// Data2: @ES 5-minute, same symbol and template (the signal bars and ATR5).
// Further series: a 1-day series named by AdvDataStream for ThreeCap.
// Warmup: ATR5 needs 16 closed 5-minute bars; the level needs a completed prior RTH Own profile (PriorRthProfile).
//
// ## 9. Entry and filters
// All of these must be true: a level for the side (LevelMode; the prior profile exists and does not cross a roll splice), ATR5 known, the 5-minute close beyond L +/- delta inside the window, the day's first qualifying close, the Side input allows the side, not a roll-window day (IsRollWindow(day) || rollOn(1)), no EventBlackout, not inside the NewsExitMinutes window, the entry cutoff open, and a sizer q of at least 1.
// Skip when: no-poor-high, no-poor-low, poor-high, poor-low, prior-crosses-roll, roll-window, news, event-blackout, cutoff, side-off, size-0, attempt-used, warmup, plan-rejected, unfilled (rate-limited Info lines through logSkip).
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it (catalogue 2.1, early closes included). The 14:30 ET window end comes first on a normal day.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, entry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview §7.8.1), or FixedContracts in the mechanics mode. Every entry order sends q; GX plans q lots.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a rate-limited size-0 line, never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: PS19LE / PS19SE (market next bar), Contracts.UserSpecified with q in Send.
// Exit orders: GX only (prefix PS19): PS19LS / PS19SS stop, PS19LT / PS19ST target, PS19LX / PS19SX market exits.
// Fill assumption: next bar for a market order. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: exitBar on every closed Data1 bar (GxMinutesToNews = minutesToNews() first). No break-even, no trail, no partial, no adds.
//
// ## 13. Exits
// Hard stop: L -/+ StopAtr x ATR5 (0.5 x ATR5 back inside the level), widened to the cost floor; GX EntryProvided.
// Target: GX SingleTarget, FinalTargetUnit RMultiple, FinalTargetValue = TargetRLong / TargetRShort (R from the planned entry to the widened stop).
// Time exit: flat by 15:55 ET (GxConfig.SessionExit = FlatBy, FlatByHHMM = -1, early close RTH close - 5 min). No overnight hold.
// Invalidation: none after the fill. A market entry that did not fill (e.g. the Portfolio Trader MM refused it) drops the GX arm on the next bar (exitDisarm).
//
// ## 14. Regimes
// Suitable: RTH sessions that trade through a prior-session poor extreme with follow-through.
// Unsuitable: a single-tick run-through that reverses (stop hunt), roll-window days, tier-1 news windows.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "PS").
// Engines enabled: F-PROF (DevelopingSource Own, OwnProfileWindow Rth, PriorRthProfile, IsPoorHigh / IsPoorLow), F-SESS, M-MTF (HtfStreams = Data2), M-EVENT (T1 -2/+10), embedded GX.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, contract years 2000-2035, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10 (no flatten). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; 5-minute bars are read through HtfClosedBar only; the level is the last COMPLETED RTH profile.
// Repaint: Not applicable (closed bars only).
// Survivorship: Not applicable
// Rolls: no entry on a roll-window day (IsRollWindow(day) || rollOn(1)); a prior profile across a roll splice gives no level; continuous unadjusted data.
// Data quality: IsPoorHigh / IsPoorLow need the Own profile's rows; Not yet verified on a chart.
// Other: ATR5 is the simple mean of the last 14 closed 5-minute true ranges, not Wilder ATR(14) (spec 13 section 14 item 3).
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core is fixed; the registered sweep is TargetR {0.75, 1, 1.5} (3 cells); LevelMode NonPoorOnly is the K-FL control. The sweep stays in the catalogue.
//
// Input: Side
// Purpose: direction filter (spec 13 section 4 step 7).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly skips a short first qualifying close and ShortOnly a long one, each with a rate-limited side-off Info line; that close still uses the day (section 4 step 5, section 14 item 5).
// Interactions: the one trade per day is shared by both sides.
// Fixed or research-tuned: fixed
//
// Input: LevelMode
// Purpose: which prior RTH extremes are traded (spec 13 sections 4 step 1, 8.1, 10; section 14 item 7).
// Default: PoorOnly
// Units: enum EPs19Level { PoorOnly, AnyPriorExtreme, NonPoorOnly }
// Range: PoorOnly, AnyPriorExtreme, NonPoorOnly
// Effect: PoorOnly: the prior RTH high / low only when it is poor. NonPoorOnly: only when it is not poor (the K-FL normal prior-day highs control). AnyPriorExtreme: whether or not it is poor (reference only).
// Interactions: PoorFractionLong / Short and PoorMinRowsLong / Short decide what is poor; a prior profile across a roll splice gives no level in every mode.
// Fixed or research-tuned: control (locked)
//
// Input: PoorFractionLong / PoorFractionShort
// Purpose: the IsPoorHigh (long) / IsPoorLow (short) volume fraction.
// Default: 0.5 (the IsPoorHigh default)
// Units: fraction of the mean row volume, 0 to 1 with 1 = 100%
// Range: greater than 0 and at most 1 (0 would mark every extreme poor); an invalid value logs an Error and the run takes no trades.
// Effect: the extreme row and PoorMinRows rows inside it must each hold at least this fraction of the mean row volume for the extreme to be poor.
// Interactions: LevelMode; PoorMinRowsLong / PoorMinRowsShort.
// Fixed or research-tuned: fixed
//
// Input: PoorMinRowsLong / PoorMinRowsShort
// Purpose: the IsPoorHigh / IsPoorLow row count inside the extreme.
// Default: 2 (the IsPoorHigh default)
// Units: profile rows
// Range: 1 or more; an invalid value logs an Error and the run takes no trades.
// Effect: more rows need a wider flat top (bottom) before the extreme counts as poor.
// Interactions: LevelMode; PoorFractionLong / PoorFractionShort.
// Fixed or research-tuned: fixed
//
// Input: DeltaMinTicksLong / DeltaMinTicksShort
// Purpose: the delta floor in ticks (catalogue 2.1).
// Default: 2
// Units: ticks
// Range: 0 or more; an invalid value logs an Error and the run takes no trades.
// Effect: delta = max(DeltaMinTicks x tick, DeltaAtr x ATR5); the signal needs the 5-minute close at least delta beyond the level.
// Interactions: DeltaAtrLong / DeltaAtrShort.
// Fixed or research-tuned: fixed
//
// Input: DeltaAtrLong / DeltaAtrShort
// Purpose: the delta ATR term (catalogue 2.1; locked, section 14 item 1).
// Default: 0.10
// Units: multiple of ATR5
// Range: 0 or more (0 gives the port's fixed 2-tick delta); an invalid value logs an Error and the run takes no trades.
// Effect: a larger value needs a deeper close beyond the level.
// Interactions: DeltaMinTicksLong / DeltaMinTicksShort.
// Fixed or research-tuned: fixed
//
// Input: StopAtrLong / StopAtrShort
// Purpose: the stop back inside the level (catalogue PS-19).
// Default: 0.5
// Units: multiple of ATR5
// Range: greater than 0; an invalid value logs an Error and the run takes no trades.
// Effect: long stop = L - StopAtrLong x ATR5, short stop = L + StopAtrShort x ATR5, widened to the cost floor when closer.
// Interactions: R and the target; the sizer's qR.
// Fixed or research-tuned: fixed
//
// Input: TargetRLong / TargetRShort
// Purpose: the target R multiple (locked, section 14 item 2).
// Default: 1.0
// Units: multiple of R (R = planned entry - widened stop)
// Range: greater than 0; the catalogue sweep is 0.75, 1, 1.5. An invalid value logs an Error and the run takes no trades.
// Effect: GX places the whole-position target at entry +/- TargetR x R (FinalTargetUnit RMultiple).
// Interactions: the stop and the cost floor (R follows the widened stop).
// Fixed or research-tuned: research-tuned (sweep axis 0.75 / 1 / 1.5)
//
// Input: WindowStartHHMM
// Purpose: the window start on the 5-minute close time (catalogue PS-19; locked, section 14 item 4).
// Default: 945 (09:45 ET)
// Units: ET clock HHMM
// Range: a valid HHMM with 930 <= value < 1430, and below WindowEndHHMM; an invalid value logs an Error and the run takes no trades.
// Effect: a 5-minute bar closing before it is not a signal.
// Interactions: WindowEndHHMM; the shared 09:30-09:45 block.
// Fixed or research-tuned: fixed
//
// Input: WindowEndHHMM
// Purpose: the window end on the 5-minute close time, inclusive (catalogue PS-19; locked, section 14 item 4).
// Default: 1430 (14:30 ET)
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
// Effect: an entry order is not sent when its fill bar (the next bar) would end at or after the cutoff minus N minutes (cutoff skip). The 14:30 ET window end already precedes it on a normal day.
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
// catalogue-default: judge this file by its catalogue kill (no lift over normal prior-day highs of matched distance: LevelMode PoorOnly vs NonPoorOnly), catalogue section 2.3. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/Ps19Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified.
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
// journalArm name: PS19LE / PS19SE.
// logSignal tag: PS-19
// Skip / flatten lines: PS-19 CFG / LEVEL / SIGNAL / ARM / EXIT, and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the CFG, LEVEL and skip lines). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together, also rename the internal _Ps19Rules, _Ps19Attempt and EPs19LevelRule.
// The pure rules (_Ps19Rules, _Ps19Attempt) compile off-MC under PS19_OFFMC for tests/Ps19Tests; the strategy class is behind #if !PS19_OFFMC.
// The worked example class was _Ex22PoorHighRun. No sandbox file derives from this class.
// IOG is disabled.


using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>PS-19 level selection, mapped from the strategy's nested EPs19Level input (keeps the rules MultiCharts-free).</summary>
	internal enum EPs19LevelRule { PoorOnly, AnyPriorExtreme, NonPoorOnly }

	/// <summary>PS-19 rules that do not touch MultiCharts (spec 13 sections 3, 4, 5, 5a, 7). tests/Ps19Tests compiles this file with PS19_OFFMC.</summary>
	internal static class _Ps19Rules
	{
		/// <summary>ATR5 (locked, section 14 item 3): simple mean of the last 14 closed 5-minute true ranges.</summary>
		public const int AtrLength = 14;

		/// <summary>A valid HHMM clock: 0000-2359 with minutes 00-59.</summary>
		public static bool ValidHhmm(int hhmm) { return hhmm >= 0 && hhmm / 100 <= 23 && hhmm % 100 <= 59; }
		public static TimeSpan Clock(int hhmm) { return new TimeSpan(hhmm / 100, hhmm % 100, 0); }
		/// <summary>Section 4 step 2 (locked, section 14 item 4): the 5-minute bar's ET close time is in [start, end], both inclusive.</summary>
		public static bool InWindow(TimeSpan closeEt, int startHhmm, int endHhmm) { return closeEt >= Clock(startHhmm) && closeEt <= Clock(endHhmm); }

		/// <summary>Section 4 step 1: null when the side has a level under the mode, else the skip key. side +1 tests the high (IsPoorHigh), -1 the low.</summary>
		public static string LevelSkip(int side, EPs19LevelRule mode, bool hasPrior, bool crossesRoll, bool poor)
		{
			if (!hasPrior) return "warmup";
			if (crossesRoll) return "prior-crosses-roll";
			if (mode == EPs19LevelRule.PoorOnly && !poor) return side > 0 ? "no-poor-high" : "no-poor-low";
			if (mode == EPs19LevelRule.NonPoorOnly && poor) return side > 0 ? "poor-high" : "poor-low";
			return null;
		}
		/// <summary>The side's level L (prior.high long, prior.low short), or NaN when LevelSkip gives a key or the extreme is not positive.</summary>
		public static double Level(int side, EPs19LevelRule mode, bool hasPrior, bool crossesRoll, bool poor, double extreme)
		{
			return LevelSkip(side, mode, hasPrior, crossesRoll, poor) == null && extreme > 0 ? extreme : double.NaN;
		}

		/// <summary>delta = max(DeltaMinTicks x tick, DeltaAtr x ATR5) (locked, section 14 item 1).</summary>
		public static double Delta(int minTicks, double deltaAtr, double atr5, double tick) { return Math.Max(Math.Max(0, minTicks) * tick, deltaAtr * atr5); }
		/// <summary>Section 4 step 3: long close &gt;= L + delta; short close &lt;= L - delta. A NaN level never qualifies.</summary>
		public static bool Qualifies(int side, double close, double level, double delta)
		{
			if (double.IsNaN(level) || double.IsNaN(close)) return false;
			return side > 0 ? close >= level + delta : close <= level - delta;
		}
		/// <summary>One closed 5-minute close: +1 when the long side qualifies, -1 the short side, else 0 (long first, as the port).</summary>
		public static int Signal(double close, double levelHigh, double levelLow, double deltaLong, double deltaShort)
		{
			if (Qualifies(+1, close, levelHigh, deltaLong)) return +1;
			if (Qualifies(-1, close, levelLow, deltaShort)) return -1;
			return 0;
		}
		/// <summary>Section 5: L -/+ StopAtr x ATR5 back inside the level.</summary>
		public static double LevelStop(int side, double level, double stopAtr, double atr5) { return level - side * stopAtr * atr5; }
		/// <summary>Cost floor: a stop closer than floorDistance to the entry moves out to it; 0 (no cost row) leaves it unchanged.</summary>
		public static double Widen(int side, double entry, double stop, double floorDistance)
		{
			if (floorDistance > 0 && side * (entry - stop) < floorDistance) return entry - side * floorDistance;
			return stop;
		}
		/// <summary>True when the stop sits on the loss side of the entry (a plan exitPlan and the sizer can use).</summary>
		public static bool StopValid(int side, double entry, double stop) { return !double.IsNaN(entry) && !double.IsNaN(stop) && side * (entry - stop) > 0; }

		/// <summary>GX spec rev 1.4 §4.14.4 step 4: the stop is at least 1 tick beyond the planned entry; tick-relative tolerance 1e-6 x tick.</summary>
		public static bool StopOk(int side, double entry, double stop, double tick)
		{
			if (double.IsNaN(entry) || double.IsNaN(stop)) return false;
			double tol = 1e-6 * tick;   // GX spec rev 1.4 §4.14.4 item 4: tick-relative, exact on grid prices for any tick size
			return side > 0 ? stop <= entry - tick + tol : side < 0 && stop >= entry + tick - tol;
		}
		/// <summary>The GX target for the journal: entry +/- TargetR x R, R = |entry - widened stop| (GX computes the same from FinalTargetUnit RMultiple).</summary>
		public static double Target(int side, double entry, double widenedStop, double targetR) { return entry + side * targetR * Math.Abs(entry - widenedStop); }
		/// <summary>One true range: max(high, prevClose) - min(low, prevClose).</summary>
		public static double TrueRange(double high, double low, double prevClose) { return Math.Max(high, prevClose) - Math.Min(low, prevClose); }

		/// <summary>The invalid-input list of StartCalc (an Error line and no trades when not empty). Pairs are (long, short).</summary>
		public static List<string> InputProblems(double fracL, double fracS, int rowsL, int rowsS, int dMinL, int dMinS, double dAtrL, double dAtrS,
			double stopL, double stopS, double tgtL, double tgtS, int startHhmm, int endHhmm, int newsExitMinutes)
		{
			var bad = new List<string>();
			if (!(fracL > 0 && fracL <= 1) || !(fracS > 0 && fracS <= 1)) bad.Add("PoorFractionLong / PoorFractionShort must be in (0, 1]");
			if (rowsL < 1 || rowsS < 1) bad.Add("PoorMinRowsLong / PoorMinRowsShort must be >= 1");
			if (dMinL < 0 || dMinS < 0) bad.Add("DeltaMinTicksLong / DeltaMinTicksShort must be >= 0");
			if (!(dAtrL >= 0) || !(dAtrS >= 0)) bad.Add("DeltaAtrLong / DeltaAtrShort must be >= 0");
			if (!(stopL > 0) || !(stopS > 0)) bad.Add("StopAtrLong / StopAtrShort must be > 0");
			if (!(tgtL > 0) || !(tgtS > 0)) bad.Add("TargetRLong / TargetRShort must be > 0");
			bool startOk = ValidHhmm(startHhmm) && startHhmm >= 930 && startHhmm < 1430, endOk = ValidHhmm(endHhmm) && endHhmm > 945 && endHhmm <= 1530;
			if (!startOk) bad.Add("WindowStartHHMM(" + startHhmm.ToString(CultureInfo.InvariantCulture) + ") must be a valid HHMM in [0930, 1430)");
			if (!endOk) bad.Add("WindowEndHHMM(" + endHhmm.ToString(CultureInfo.InvariantCulture) + ") must be a valid HHMM in (0945, 1530]");
			if (startOk && endOk && startHhmm >= endHhmm) bad.Add("WindowStartHHMM must be before WindowEndHHMM");
			if (newsExitMinutes < 0 || newsExitMinutes > 120) bad.Add("NewsExitMinutes(" + newsExitMinutes.ToString(CultureInfo.InvariantCulture) + ") must be 0..120");
			return bad;
		}

		public static string Num(double v) { return double.IsNaN(v) ? "NaN" : v.ToString("0.####", CultureInfo.InvariantCulture); }
	}

	/// <summary>The PS-19 day record (spec 13 section 4 steps 1 and 5, section 5): the day's levels and the one trade per day (both sides together).
	/// The day's first qualifying close uses the day whether it is traded or blocked (locked, section 14 item 5). Pure state.</summary>
	internal sealed class _Ps19Attempt
	{
		public DateTime Day { get; private set; }
		/// <summary>The day's first qualifying close has been seen (traded, gate-blocked, side-off or size-0).</summary>
		public bool Used { get; private set; }
		public double LevelHigh { get; private set; }
		public double LevelLow { get; private set; }

		public _Ps19Attempt() { Reset(); }

		public void Reset() { Day = DateTime.MinValue; Used = false; LevelHigh = double.NaN; LevelLow = double.NaN; }

		/// <summary>A new trading day resets everything; returns true on the change.</summary>
		public bool Roll(DateTime day)
		{
			if (day == Day) return false;
			Reset(); Day = day;
			return true;
		}

		/// <summary>The day's levels, read once at the first bar of the trading day (NaN = no level for that side).</summary>
		public void SetLevels(double high, double low) { LevelHigh = high; LevelLow = low; }

		/// <summary>One closed 5-minute close: the qualifying side (0 = none). Does not use the day; the caller calls Spend.</summary>
		public int Check(double close, double deltaLong, double deltaShort) { return _Ps19Rules.Signal(close, LevelHigh, LevelLow, deltaLong, deltaShort); }

		/// <summary>Uses the day: the first qualifying close, traded or blocked.</summary>
		public void Spend() { Used = true; }
	}
}

#if !PS19_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _PS_19_PoorHighRun : _VolumeProfileFuturesBase
	{
		// Spec 13 section 8.1: typed nested enums.
		public enum ESide { Both, LongOnly, ShortOnly }                        // default Both
		public enum EPs19Level { PoorOnly, AnyPriorExtreme, NonPoorOnly }      // default PoorOnly (locked control input); NonPoorOnly = K-FL control (I6)

		private const string ID = "PS-19";
		private const string RulesVersion = "spec13-rev1.2";

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public ESide Side { get; set; }
		[Input] public EPs19Level LevelMode { get; set; }
		[Input] public double PoorFractionLong { get; set; }
		[Input] public double PoorFractionShort { get; set; }
		[Input] public int PoorMinRowsLong { get; set; }
		[Input] public int PoorMinRowsShort { get; set; }
		[Input] public int DeltaMinTicksLong { get; set; }
		[Input] public int DeltaMinTicksShort { get; set; }
		[Input] public double DeltaAtrLong { get; set; }
		[Input] public double DeltaAtrShort { get; set; }
		[Input] public double StopAtrLong { get; set; }
		[Input] public double StopAtrShort { get; set; }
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

		public _PS_19_PoorHighRun(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Side = ESide.Both; LevelMode = EPs19Level.PoorOnly;
			PoorFractionLong = 0.5; PoorFractionShort = 0.5;
			PoorMinRowsLong = 2; PoorMinRowsShort = 2;
			DeltaMinTicksLong = 2; DeltaMinTicksShort = 2;
			DeltaAtrLong = 0.10; DeltaAtrShort = 0.10;
			StopAtrLong = 0.5; StopAtrShort = 0.5;
			TargetRLong = 1.0; TargetRShort = 1.0;
			WindowStartHHMM = 945; WindowEndHHMM = 1430;
			NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "PS"; } }

		private IOrderMarket m_le, m_se;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_invalid, m_cfgLogged, m_floorResolved, m_levelLogged;
		private int m_floorTicks;
		private readonly _Ps19Attempt m_st = new _Ps19Attempt();
		private DateTime m_last5 = DateTime.MinValue;
		private double m_h5, m_l5, m_c5;

		// The day's prior profile facts, for the LEVEL line and the level skip keys.
		private bool m_hasPrior, m_crossesRoll, m_poorHigh, m_poorLow;
		private double m_priorHigh, m_priorLow;

		// A market entry was sent on the previous bar (the unfilled check drops the GX arm).
		private bool m_sent;

		// Trade state.
		private bool m_inTrade;
		private int m_side, m_tradeQty;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR;

		protected override void Create()
		{
			base.Create();
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   // PriorRthProfile() is built from Own RTH profiles
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			GxOrderPrefix = "PS19"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "PS19LE", EOrderAction.Buy));
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "PS19SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			HtfStreams = new[] { 2 };
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   /* Analyst MC17 (A2-13): DevelopingSource is an [Input]; the chart's saved value replaces the Create() value, so re-apply it */ DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _Ps19Rules.InputProblems(PoorFractionLong, PoorFractionShort, PoorMinRowsLong, PoorMinRowsShort, DeltaMinTicksLong, DeltaMinTicksShort, DeltaAtrLong, DeltaAtrShort,
				StopAtrLong, StopAtrShort, TargetRLong, TargetRShort, WindowStartHHMM, WindowEndHHMM, NewsExitMinutes);
			if (bad.Count > 0)
			{
				m_invalid = true;
				trace(ETraceLevel.Error, ID + " Error: invalid inputs, no trades this run: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_invalid = false; m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false; m_levelLogged = false;
			m_st.Reset(); m_last5 = DateTime.MinValue; m_h5 = m_l5 = m_c5 = double.NaN;
			m_hasPrior = m_crossesRoll = m_poorHigh = m_poorLow = false; m_priorHigh = m_priorLow = double.NaN;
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
			// A market entry sent on the previous bar and still flat: filled and stopped on its fill bar (GX already dropped the arm), or not
			// filled at all (e.g. the Portfolio Trader MM refused it). An unfilled entry must not leave GX armed while flat.
			if (m_sent) { m_sent = false; if (GxArmed) { exitDisarm(); logSkip("unfilled", "the market entry sent on the previous bar did not fill: GX arm dropped (the day stays used)"); } }
			if (m_invalid) return;
			if (!IsExist(2)) { logMissingData("Data2"); return; }
			if (newSignalBar()) signalBar(day);
		}

		/// <summary>Section 4 step 1: the prior RTH profile is read once, at the first bar of each trading day.</summary>
		private void newDay()
		{
			m_levelLogged = false;
			if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
			m_sent = false;
			VpExtra prior = null;
			try { prior = PriorRthProfile(); } catch (Exception) { prior = null; }
			m_hasPrior = prior != null;
			m_crossesRoll = m_hasPrior && prior.crossesRoll;
			m_priorHigh = m_hasPrior ? prior.high : double.NaN;
			m_priorLow = m_hasPrior ? prior.low : double.NaN;
			m_poorHigh = m_hasPrior && IsPoorHigh(prior, PoorFractionLong, PoorMinRowsLong);
			m_poorLow = m_hasPrior && IsPoorLow(prior, PoorFractionShort, PoorMinRowsShort);
			EPs19LevelRule mode = levelRule();
			m_st.SetLevels(_Ps19Rules.Level(+1, mode, m_hasPrior, m_crossesRoll, m_poorHigh, m_priorHigh), _Ps19Rules.Level(-1, mode, m_hasPrior, m_crossesRoll, m_poorLow, m_priorLow));
		}

		private EPs19LevelRule levelRule()
		{
			if (LevelMode == EPs19Level.NonPoorOnly) return EPs19LevelRule.NonPoorOnly;
			if (LevelMode == EPs19Level.AnyPriorExtreme) return EPs19LevelRule.AnyPriorExtreme;
			return EPs19LevelRule.PoorOnly;
		}

		// ---- the signal stream ----

		/// <summary>True once per new closed 5-minute Data2 bar; caches its OHLC (M-MTF closed-bar rule).</summary>
		private bool newSignalBar()
		{
			if (BarsOfData(2).CurrentBar < 3) return false;
			DateTime t5; double o5, h5, l5, c5, v5;
			HtfClosedBar(2, 0, out t5, out o5, out h5, out l5, out c5, out v5);
			if (t5 == m_last5) return false;
			m_last5 = t5; m_h5 = h5; m_l5 = l5; m_c5 = c5;
			return true;
		}

		/// <summary>Mean true range of the last 14 CLOSED 5m bars (simple mean, not Wilder; locked, spec 13 section 14 item 3), NaN in warm-up.</summary>
		private double atr5()
		{
			int n = _Ps19Rules.AtrLength;
			if (BarsOfData(2).CurrentBar < n + 2) return double.NaN;
			double sum = 0;
			for (int k = 0; k < n; k++)
			{
				DateTime t; double o, h, l, c, v, o1, h1, l1, pc, v1;
				HtfClosedBar(2, k, out t, out o, out h, out l, out c, out v);
				HtfClosedBar(2, k + 1, out t, out o1, out h1, out l1, out pc, out v1);
				sum += _Ps19Rules.TrueRange(h, l, pc);
			}
			return sum / n;
		}

		private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }   // spec 13 section 4 step 5 / section 7 (PS-02:893)

		/// <summary>The entry gates of spec 13 section 4 step 5 (roll window, EventBlackout, news window, cut-off): null when open, else the skip key.</summary>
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
			if (key == "news") return "minutesTo(" + _Ps19Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + ")";
			return "bar " + et.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET at or after the entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + ")";
		}

		// ---- signal and entry (spec 13 sections 4, 5a) ----

		private void signalBar(DateTime day)
		{
			TimeSpan et5 = ToEastern(m_last5).TimeOfDay;
			if (!_Ps19Rules.InWindow(et5, WindowStartHHMM, WindowEndHHMM)) return;   // the 5-minute close time in [09:45, 14:30] ET (locked, section 14 item 4)
			double atr = atr5();
			logLevel(day, atr);
			if (double.IsNaN(m_st.LevelHigh) && double.IsNaN(m_st.LevelLow)) return;   // no level today (the level skip lines were written once above)
			if (double.IsNaN(atr)) { logSkip("warmup", "ATR5 needs " + (_Ps19Rules.AtrLength + 2) + " closed 5-minute bars"); return; }
			double tick = orderTick();
			double dL = _Ps19Rules.Delta(DeltaMinTicksLong, DeltaAtrLong, atr, tick), dS = _Ps19Rules.Delta(DeltaMinTicksShort, DeltaAtrShort, atr, tick);
			int side = m_st.Check(m_c5, dL, dS);
			if (side == 0) return;
			double level = side > 0 ? m_st.LevelHigh : m_st.LevelLow, delta = side > 0 ? dL : dS;
			if (m_st.Used) { logSkip("attempt-used", "side(" + side + ") close(" + _Ps19Rules.Num(m_c5) + ") beyond L(" + _Ps19Rules.Num(level) + "): the day's first qualifying close was already used (one trade per day, both sides together)"); return; }
			m_st.Spend();   // locked, section 14 item 5: the first qualifying close uses the day, traded or blocked
			var ctx = new Dictionary<string, string> { { "levelMode", LevelMode.ToString() }, { "L", _Ps19Rules.Num(level) }, { "atr5", _Ps19Rules.Num(atr) }, { "delta", _Ps19Rules.Num(delta) }, { "close5", et5.ToString(@"hh\:mm", CultureInfo.InvariantCulture) } };
			if (journalOn()) trace(ETraceLevel.Journal, ID + " SIGNAL side(" + side + ") level(" + LevelMode + " " + _Ps19Rules.Num(level) + ") close(" + _Ps19Rules.Num(m_c5) + ") delta(" + _Ps19Rules.Num(delta) + ") at(" + et5.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET)");
			if (Side == ESide.LongOnly && side < 0 || Side == ESide.ShortOnly && side > 0) { logSkip("side-off", "Side(" + Side + ") blocks side(" + side + "): the day is used"); signal(side, m_c5, double.NaN, ctx, false); return; }
			string g = gateKey(day);
			if (g != null) { logSkip(g, "side(" + side + ") " + gateDetail(g, day) + ": the day is used"); signal(side, m_c5, double.NaN, ctx, false); return; }
			marketEntry(side, level, atr, ctx);
		}

		/// <summary>Section 4 step 6: market next bar, exitPlan in the same CalcBar with the qualifying 5-minute close as the planned entry (N3).</summary>
		private void marketEntry(int side, double level, double atr, Dictionary<string, string> ctx)
		{
			double tick = orderTick(), entry = m_c5;
			double structural = roundPx(EPriceRole.Stop, side > 0, _Ps19Rules.LevelStop(side, level, side > 0 ? StopAtrLong : StopAtrShort, atr));   // GX spec rev 1.4 §4.14.4 steps 2-3 (the market entry is the 5-minute close, a bar price on the grid)
			if (!_Ps19Rules.StopOk(side, entry, structural, tick)) { double bpvS = 0; try { bpvS = Bars.Info.BigPointValue; } catch (Exception) { } logSkip("plan-rejected", "side(" + side + ") entry(" + _Ps19Rules.Num(entry) + ") stop(" + _Ps19Rules.Num(structural) + ") on the wrong side" + (double.IsNaN(structural) || double.IsInfinity(structural) ? " risk$/ct(n/a: no stop)" : !(side * (entry - structural) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _Ps19Rules.Num(Math.Abs(entry - structural) * bpvS) + ")")); signal(side, entry, double.NaN, ctx, false); return; }
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, side > 0, _Ps19Rules.Widen(side, entry, structural, m_floorTicks * tick));
			int q = proposeSize(side, entry, structural, widened);
			if (q < 1) { sizeZero(side, entry, widened); signal(side, entry, widened, ctx, false); return; }
			configureGx(side);
			ExitMarket mkt = market(structural);
			string name = side > 0 ? "PS19LE" : "PS19SE";
			double gxStop = exitPlan(side > 0, entry, structural, q, mkt, name);
			if (double.IsNaN(gxStop)) { logSkip("plan-rejected", "side(" + side + ") GX exitPlan rejected the plan"); return; }
			if (side > 0) (entryOpen() ? m_le : null)?.Send(q);
			else (entryOpen() ? m_se : null)?.Send(q);
			m_sent = true;
			armed(name, side, entry, structural, gxStop, q, ctx);
		}

		// ---- GX (spec 13 section 5) ----

		private void configureGx(int side)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = ETargetMode.SingleTarget; GxConfig.T1Value = 0;
			GxConfig.FinalTargetUnit = ETriggerUnit.RMultiple;
			GxConfig.FinalTargetValue = side > 0 ? TargetRLong : TargetRShort;
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = -1;   // N6: the default flat-by (GX resolves -1 from the regular session: 15:55 ET, early-close aware; = flatByExchangeHhmm(-1)); no overnight hold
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
			mkt.EntryStop = structural; mkt.SignalLow = m_l5; mkt.SignalHigh = m_h5;   // the qualifying closed 5-minute signal bar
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
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Ps19Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") plannedR$(" + _Ps19Rules.Num(rDollars) + ") pnl$(" + _Ps19Rules.Num(pnl) + ")");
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
			double tr = side > 0 ? TargetRLong : TargetRShort, target = roundPx(EPriceRole.Target, side > 0, _Ps19Rules.Target(side, entry, widened, tr));   // GX spec rev 1.4 §4.14.4 step 5: the journalled planned target away from the entry
			ctx["target"] = _Ps19Rules.Num(target);
			signal(side, entry, widened, ctx, true);
			if (!journalOn()) return;
			journalArm(name, entry, widened, target, ctx);
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			trace(ETraceLevel.Journal, ID + " ARM " + name + " side(" + side + ") entry(" + _Ps19Rules.Num(entry) + ") stop(" + _Ps19Rules.Num(structural) + ") widenedStop(" + _Ps19Rules.Num(widened) + ") target(" + _Ps19Rules.Num(target)
				+ ") targetR(" + _Ps19Rules.Num(tr) + ") qty(" + q + ") R$(" + _Ps19Rules.Num(q * Math.Abs(entry - widened) * bpv) + ") floorTicks(" + m_floorTicks + ")");
		}

		private void sizeZero(int side, double entry, double widened)
		{
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			logSkip("size-0", "side(" + side + ") entry(" + _Ps19Rules.Num(entry) + ") widenedStop(" + _Ps19Rules.Num(widened) + ") risk$/ct(" + _Ps19Rules.Num(Math.Abs(entry - widened) * bpv) + ") (see the SIZE line for the binding cap): the day is used");
		}

		private void signal(int side, double price, double stop, Dictionary<string, string> ctx, bool taken)
		{
			logSignal(ID, side, price, double.IsNaN(stop) ? price : stop, ctx, taken);
		}

		/// <summary>Once per session, on the first in-window 5-minute bar: the LEVEL line and the level skip keys for each side without a level.</summary>
		private void logLevel(DateTime day, double atr)
		{
			if (m_levelLogged) return;
			m_levelLogged = true;
			EPs19LevelRule mode = levelRule();
			string kh = _Ps19Rules.LevelSkip(+1, mode, m_hasPrior, m_crossesRoll, m_poorHigh), kl = _Ps19Rules.LevelSkip(-1, mode, m_hasPrior, m_crossesRoll, m_poorLow);
			if (kh != null) logSkip(kh, "no long level today: LevelMode(" + LevelMode + ") prior(" + (m_hasPrior ? "yes" : "none") + ") crossesRoll(" + m_crossesRoll + ") poorHigh(" + m_poorHigh + ")");
			if (kl != null && kl != kh) logSkip(kl, "no short level today: LevelMode(" + LevelMode + ") prior(" + (m_hasPrior ? "yes" : "none") + ") crossesRoll(" + m_crossesRoll + ") poorLow(" + m_poorLow + ")");
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " LEVEL day(" + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ") priorHigh(" + _Ps19Rules.Num(m_priorHigh) + ") priorLow(" + _Ps19Rules.Num(m_priorLow) + ") poorHigh(" + m_poorHigh + ") poorLow(" + m_poorLow
				+ ") crossesRoll(" + m_crossesRoll + ") levelMode(" + LevelMode + ") L(long " + _Ps19Rules.Num(m_st.LevelHigh) + " short " + _Ps19Rules.Num(m_st.LevelLow) + ") atr5(" + _Ps19Rules.Num(atr) + ")");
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
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") levelMode(" + LevelMode + ") poorFraction(" + _Ps19Rules.Num(PoorFractionLong) + "/" + _Ps19Rules.Num(PoorFractionShort) + ") poorMinRows(" + PoorMinRowsLong + "/" + PoorMinRowsShort
				+ ") deltaMinTicks(" + DeltaMinTicksLong + "/" + DeltaMinTicksShort + ") deltaAtr(" + _Ps19Rules.Num(DeltaAtrLong) + "/" + _Ps19Rules.Num(DeltaAtrShort) + ") stopAtr(" + _Ps19Rules.Num(StopAtrLong) + "/" + _Ps19Rules.Num(StopAtrShort)
				+ ") targetR(" + _Ps19Rules.Num(TargetRLong) + "/" + _Ps19Rules.Num(TargetRShort) + ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ") window(" + WindowStartHHMM.ToString("0000", CultureInfo.InvariantCulture) + "-" + WindowEndHHMM.ToString("0000", CultureInfo.InvariantCulture)
				+ " ET on the 5m close, inclusive) session(flat-by 15:55 ET, cut-off " + NoEntryMinutesBeforeFlat + " min) newsExitMin(" + (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off") + ") sizing(" + SizingMode + " risk " + _Ps19Rules.Num(RiskPct) + ") family(" + PortfolioFamily + ")");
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
