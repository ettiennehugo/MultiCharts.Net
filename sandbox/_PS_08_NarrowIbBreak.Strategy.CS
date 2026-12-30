// ## 1. Identity
// Catalogue ID: PS-08
// ID mapping: PS-08 -> _PS_08_NarrowIbBreak.Strategy.CS (class _PS_08_NarrowIbBreak).
// Name: PS-08 IB extension with acceptance (narrow-IB tier)
// Header version: 2
// Rules version: specs/strategies/11-ps-08-narrow-ib-extension.md Rev 1.4 (locked 2026-12-27). Full-spec rebuild in place of the 2026-11-15 engines-manual example 15 port.
// Study class: _PS_08_NarrowIbBreak
// File: sandbox/_PS_08_NarrowIbBreak.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/11-ps-08-narrow-ib-extension.md Rev 1.4 (catalogue PS-08 section 3.1, merged A2-08, sections 2.1-2.3; Dalton IB; R1 S2/P3).
// Taken from the source: the narrow-IB tier (IB range at or below the IbTierPct percentile of the last IbLookback IB widths), the acceptance (two consecutive closed 5-minute closes beyond the IB +/- delta after 10:30 ET), the HigherLow stop entry (primary) and the Close market entry (variant), the stop back inside the IB by 0.25 x IB, the 1.0 x IB target (primary) or the EX-05 trail, entries until the 15:30 ET cut-off, flat by 15:55 ET, one attempt per session.
// Research assumption: none beyond the locked spec. The engines-manual example 15 port (market on the 2nd close, own exit orders, 15:00 ET window end) is replaced by this rebuild; the file, the class name, [Input] ETradeSide Side and the hostGate(int side, out string why) hook are kept for _MT_03_CompositeValueGate (spec 11 section 14 items 5-7).
//
// ## 3. Hypothesis
// Mechanism: a narrow IB means other-timeframe participants have not committed; accepted range extension means they have, and responsive IB-edge faders are offside (catalogue PS-08, a hypothesis).
// Link: specs/strategies/11-ps-08-narrow-ib-extension.md section 1. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: on a narrow-IB day, ClosesNeeded consecutive closed 5-minute closes beyond the IB high + delta (short: below the IB low - delta) after the IB completes (10:30 ET).
// Management: none by the host in IbTarget; in Trail the host feeds GX the raw price of each confirmed 5-minute HL (short: LH) whose extreme is after the fill (EX-05). No break-even, no adds.
// Exit: GX stop PS08LS / PS08SS, target PS08LT / PS08ST at the IB edge +/- TargetIb x IB (IbTarget) or the EX-05 trail (Trail), flat by 15:55 ET (PS08LX / PS08SX); a news exit when NewsExitMinutes > 0.
// The host sends no exit order of its own; exitPlan is called in the same CalcBar as every first entry Send (and again on a resend when q != m_restQty || !GxArmed).
//
// ## 5. Timing
// Signal evaluated: closed bars only. CalcBar returns unless Bars.Status is EBarState.Close; the signal logic runs once per new closed 5-minute Data2 bar (takeNative: BarsOfData(2).Status == EBarState.Close, once per Data2 bar).
// Order sent: Close: market next bar PS08LE / PS08SE on the Data1 bar that sees the second qualifying 5-minute close. HigherLow: buy-stop PS08LESTP (short: sell-stop PS08SESTP), re-sent on every closed Data1 bar while pending.
// Can fill: the next Data1 bar for the market order; a later bar for a resting stop. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: one attempt per session, both sides together. The attempt is used at the market Send (Close), at the first HL stop Send with its exitPlan (HigherLow), or at a size-0 / no-target / gate skip at that point.
// Same session after a stop: no. A cancelled or expired HL stop does not give the attempt back; a back-inside 5-minute close after an acceptance but before the HL stop is armed cancels that acceptance and allows a new one.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; @NQ as the correlated replication. Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Data1: @ES 1-minute, dxFeed continuous unadjusted. Tests use data through 2024-12-31 only.
// Data2: @ES 5-minute, same symbol and template (the signal closes and the PRICEACTION pivots).
// Further series: a 1-day series named by AdvDataStream for ThreeCap.
// Warmup: IbLookback (20) completed IB widths before the tier test can pass (ib-warmup); HigherLow and Trail need PRICEACTION (Data2) warm.
//
// ## 9. Entry and filters
// All of these must be true: the IB is complete (Session.ibComplete, 10:30 ET), at least IbLookback stored widths, percentile rank of today's IB <= IbTierPct, the acceptance (ClosesNeeded consecutive 5-minute closes beyond IB +/- delta), the Side input allows the side, the attempt is unused, not a roll-window day (IsRollWindow(day) || rollOn(1)), no EventBlackout, not inside the NewsExitMinutes window, the entry cutoff is open, hostGate(side, out why) is true (always in PS-08; the composite-value gate in MT-03), the IbTarget is at least 1 tick beyond the planned entry, and a sizer q of at least 1.
// Skip when: not-narrow, ib-warmup, gate, no-target, roll-window, news, event-blackout, cutoff, side-off, size-0, attempt-used, expired, back-inside, warmup, plan-rejected (rate-limited Info lines through logSkip).
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it (catalogue 2.1, early closes included): new entries end at 15:30 ET on a normal day.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, entry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview §7.8.1), or FixedContracts in the mechanics mode. Every entry order sends q; GX plans q lots.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a rate-limited size-0 line, never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: PS08LE / PS08SE (market next bar, Close); PS08LESTP / PS08SESTP (stop, HigherLow). All Contracts.UserSpecified with q in Send.
// Exit orders: GX only (prefix PS08): PS08LS / PS08SS stop, PS08LT / PS08ST target, PS08LX / PS08SX market exits.
// Fill assumption: next bar for a market order; a stop rests until filled, cancelled or expired. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: exitBar on every closed Data1 bar (GxMinutesToNews = minutesToNews() first). Trail only: the EX-05 level from confirmed 5-minute HL / LH pivots (GxTrailLow / GxTrailHigh). No break-even, no partial, no adds.
//
// ## 13. Exits
// Hard stop: IB high - StopInsideIbLong x IB (short: IB low + StopInsideIbShort x IB), widened to the cost floor; GX EntryProvided.
// Target: IbTarget: GX SingleTarget, FinalTargetUnit Points, FinalTargetValue = |target - planned entry|, target = IB high + TargetIbLong x IB (short: IB low - TargetIbShort x IB). Trail: TargetMode None, TrailMode BarExtreme from the first bar (EX-05 pivots only). A fill that gaps past the target is left to GX (it skips the target; the stop and flat-by manage the rest).
// Time exit: flat by 15:55 ET (GxConfig.SessionExit = FlatBy, FlatByHHMM = flatByExchangeHhmm(-1), early close RTH close - 5 min). No overnight hold.
// Invalidation: none after the fill. Before the fill: a back-inside 5-minute close, expiry after EntryValidBars 5-minute bars or a gate cancels the pending HL stop (exitDisarm).
//
// ## 14. Regimes
// Suitable: narrow-IB sessions where price accepts beyond the IB after 10:30 ET.
// Unsuitable: normal or wide IBs, the C-period failure (failed C-period on about 30% of days), roll-window days, tier-1 news windows.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "PS"; _MT_03_CompositeValueGate derives from this class and inherits it).
// Engines enabled: F-SESS (Session.ibHigh / ibLow / ibComplete / IbRange, IbMinutes 60), M-MTF (closed Data2 bars), PRICEACTION (Data2 5-minute pivots), M-EVENT (T1 -2/+10), embedded GX.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, contract years 2000-2035, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10 (no flatten), PriceActionConfig.enabled = true with dataStream = 2. They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; the 5-minute bar is read only once it is closed.
// Repaint: Not applicable (closed bars only).
// Survivorship: Not applicable
// Rolls: no entry on a roll-window day (IsRollWindow(day) || rollOn(1)); the IB width is still recorded on those days (widths are ranges, not levels, so the history crosses rolls).
// Data quality: Not yet verified on a chart.
// Other: the percentile rank is the fraction of the stored widths at or below today's width; today's width is stored after the test (port).
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core is fixed; the registered sweep is IbTierPct {0.33, 0.50} x EntryMode {HigherLow, Close} (4 cells); ExitMode Trail is the other exit cell. The sweep stays in the catalogue.
//
// Input: Side
// Purpose: direction filter (spec 11 section 4 step 7); kept as ETradeSide for _MT_03_CompositeValueGate (section 14 item 5).
// Default: Both
// Units: enum ETradeSide { Long, Short, Both }
// Range: Long, Short, Both
// Effect: Long skips short acceptances and Short skips long ones, each with a rate-limited side-off Info line; the attempt is not used.
// Interactions: the one attempt per session is shared by both sides; MT-03 sets Both in its constructor.
// Fixed or research-tuned: fixed
//
// Input: EntryMode
// Purpose: the entry trigger (spec 11 section 4 steps 4-5; section 14 item 1).
// Default: HigherLow (MT-03 sets Close in its constructor, section 14 item 7)
// Units: enum EPs08Entry { HigherLow, Close }
// Range: HigherLow, Close
// Effect: HigherLow: after the acceptance, the first confirmed 5-minute pivot low labelled HL above the IB high arms buy-stop PS08LESTP 1 tick above the confirming 5-minute bar's high (short: LH below the IB low, sell-stop PS08SESTP 1 tick below its low). Close: market next bar PS08LE / PS08SE at the second qualifying close.
// Interactions: EntryValidBars applies only to HigherLow; hostGate runs once, at the acceptance (Close) or the HL arm (HigherLow).
// Fixed or research-tuned: research-tuned (sweep axis {HigherLow, Close})
//
// Input: ExitMode
// Purpose: the exit cell (spec 11 section 5; section 14 item 2).
// Default: IbTarget
// Units: enum EPs08Exit { IbTarget, Trail }
// Range: IbTarget, Trail
// Effect: IbTarget: GX limit at the IB edge +/- TargetIb x IB (FinalTargetUnit Points), no-target skip when that is not 1 tick beyond the entry. Trail: no target; GX BarExtreme trails under confirmed 5-minute HLs (short: above LHs) made after the fill (EX-05).
// Interactions: TargetIbLong / TargetIbShort apply only to IbTarget.
// Fixed or research-tuned: fixed (IbTarget primary; Trail is the other cell)
//
// Input: IbTierPct
// Purpose: the narrow-IB tier (spec 11 section 4 step 2), the catalogue's 33rd percentile as a fraction.
// Default: 0.33
// Units: percentile fraction, 0 to 1 with 1 = 100th percentile
// Range: 0 to 1 inclusive (outside: an Error line, no trades this run)
// Effect: a session is narrow when its IB width's percentile rank among the stored widths (the fraction at or below it) is <= IbTierPct; other sessions log not-narrow and take no trade.
// Interactions: IbLookback (the history size and the warm-up).
// Fixed or research-tuned: research-tuned (sweep axis {0.33, 0.50})
//
// Input: IbLookback
// Purpose: the number of completed IB widths kept for the tier test (spec 11 section 4 step 2).
// Default: 20
// Units: sessions
// Range: 1 or more (0 or less: an Error line, no trades this run)
// Effect: fewer stored widths than IbLookback logs ib-warmup and takes no trade; the oldest width drops out once the history is full.
// Interactions: IbTierPct.
// Fixed or research-tuned: fixed
//
// Input: ClosesNeededLong
// Purpose: consecutive closed 5-minute closes above the IB high + delta that make the long acceptance (spec 11 section 4 step 3).
// Default: 2
// Units: closes (5-minute Data2 bars)
// Range: 1 or more (0 or less: an Error line, no trades this run)
// Effect: a long acceptance needs this many consecutive qualifying closes after 10:30 ET; a close that is not beyond resets the count.
// Interactions: DeltaTicksLong.
// Fixed or research-tuned: fixed
//
// Input: ClosesNeededShort
// Purpose: consecutive closed 5-minute closes below the IB low - delta that make the short acceptance (spec 11 section 5a).
// Default: 2
// Units: closes (5-minute Data2 bars)
// Range: 1 or more (0 or less: an Error line, no trades this run)
// Effect: a short acceptance needs this many consecutive qualifying closes after 10:30 ET; a close that is not beyond resets the count.
// Interactions: DeltaTicksShort.
// Fixed or research-tuned: fixed
//
// Input: DeltaTicksLong
// Purpose: delta beyond the IB high for a qualifying long close (spec 11 section 4 step 3; section 14 item 3).
// Default: 1
// Units: ticks
// Range: 0 or more (negative: an Error line, no trades this run)
// Effect: a long close qualifies when it is strictly above IB high + DeltaTicksLong x tick.
// Interactions: ClosesNeededLong.
// Fixed or research-tuned: fixed
//
// Input: DeltaTicksShort
// Purpose: delta beyond the IB low for a qualifying short close (spec 11 section 5a; section 14 item 3).
// Default: 1
// Units: ticks
// Range: 0 or more (negative: an Error line, no trades this run)
// Effect: a short close qualifies when it is strictly below IB low - DeltaTicksShort x tick.
// Interactions: ClosesNeededShort.
// Fixed or research-tuned: fixed
//
// Input: StopInsideIbLong
// Purpose: how far back inside the IB the long stop sits (spec 11 section 5).
// Default: 0.25
// Units: multiple of the IB range (not a percentage)
// Range: 0 or more (negative: an Error line, no trades this run)
// Effect: long stop = IB high - StopInsideIbLong x IB, then widened to the optionalCostFloor(1) distance from the entry.
// Interactions: the cost floor; the sizer's qR uses the widened stop.
// Fixed or research-tuned: fixed
//
// Input: StopInsideIbShort
// Purpose: how far back inside the IB the short stop sits (spec 11 section 5a).
// Default: 0.25
// Units: multiple of the IB range (not a percentage)
// Range: 0 or more (negative: an Error line, no trades this run)
// Effect: short stop = IB low + StopInsideIbShort x IB, then widened upward to the optionalCostFloor(1) distance from the entry.
// Interactions: the cost floor; the sizer's qR uses the widened stop.
// Fixed or research-tuned: fixed
//
// Input: TargetIbLong
// Purpose: the long IbTarget distance beyond the IB high (spec 11 section 5; section 14 item 2).
// Default: 1.0
// Units: multiple of the IB range (not a percentage)
// Range: greater than 0 (0 or less: an Error line, no trades this run)
// Effect: long target = IB high + TargetIbLong x IB, handed to GX as FinalTargetValue = |target - entry| points; no-target skip when it is not at least 1 tick above the planned entry.
// Interactions: ExitMode IbTarget only.
// Fixed or research-tuned: fixed
//
// Input: TargetIbShort
// Purpose: the short IbTarget distance beyond the IB low (spec 11 section 5a; section 14 item 2).
// Default: 1.0
// Units: multiple of the IB range (not a percentage)
// Range: greater than 0 (0 or less: an Error line, no trades this run)
// Effect: short target = IB low - TargetIbShort x IB, handed to GX as FinalTargetValue = |target - entry| points; no-target skip when it is not at least 1 tick below the planned entry.
// Interactions: ExitMode IbTarget only.
// Fixed or research-tuned: fixed
//
// Input: EntryValidBarsLong
// Purpose: the life of the long HL buy-stop (spec 11 section 4 step 4).
// Default: 2
// Units: new closed 5-minute bars after the arm
// Range: 1 or more (0 or less: an Error line, no trades this run)
// Effect: an unfilled buy-stop is cancelled (expired, exitDisarm) once this many new 5-minute bars have closed; the attempt stays used.
// Interactions: EntryMode HigherLow only; a back-inside close cancels it earlier.
// Fixed or research-tuned: fixed
//
// Input: EntryValidBarsShort
// Purpose: the life of the short LH sell-stop (spec 11 section 5a).
// Default: 2
// Units: new closed 5-minute bars after the arm
// Range: 1 or more (0 or less: an Error line, no trades this run)
// Effect: an unfilled sell-stop is cancelled (expired, exitDisarm) once this many new 5-minute bars have closed; the attempt stays used.
// Interactions: EntryMode HigherLow only; a back-inside close cancels it earlier.
// Fixed or research-tuned: fixed
//
// Input: NewsExitMinutes
// Purpose: the pre-release exit and entry window before a tier-1 event (programme overview 7.6; spec 11 section 5 R2).
// Default: 0 (off)
// Units: minutes
// Range: 0 to 120 (outside: an Error line, no trades this run)
// Effect: when > 0, GX exits before a tier-1 release (GxMinutesToNews = minutesToNews(), GxConfig.NewsExitMinutes) and no entry is sent while 0 < minutes to the event < NewsExitMinutes + bar minutes (news skip).
// Interactions: EventConfig T1 blackout -2/+10 (independent; it blocks entries only).
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: no new entry in the last N minutes before the date-aware flat-by cutoff (catalogue 2.1: no new entries after 15:30; flat by 15:55; spec 11 section 14 item 4).
// Default: 25 minutes (owner 2026-11-22 22:50 CT).
// Units: minutes
// Range: 0 or more. 0 disables the window (the flat-by cutoff itself still blocks). A negative value acts as 0.
// Effect: an entry order is not sent when its fill bar (the next bar) would end at or after the cutoff minus N minutes. An early close moves it (ES 13:10 ET flat: none from 12:45 ET).
// Interactions: the flat-by cutoff (FlatBy, early-close aware); a pending HL stop is cancelled (cutoff) at the window end.
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview §7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset.
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1; AdvDataStream 0 or a Data index of a 1-day series.
// Effect: sets the entry size. ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT); MT-03 inherits these inputs.
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-12-27 (spec 11 Rev 1.4). No result for this rebuild has been read.
// catalogue-default: judge this file by its catalogue kill (the narrow-IB tier adds < 0.05 R over the unconditional IB break, all IB widths) and catalogue section 2.3. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: Not yet verified (results/sandbox/slot-results.csv has a _Test8 row for the old port; it is not a result of this rebuild).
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
// Uncertainty: no run of the rebuild yet; the holdout still sealed.
// No automatic retune. No autonomous live trading. A later parameter change is a new set, written offline.
//
// ## 21. Log diagnostics
// journalArm name: PS08LE / PS08SE (Close) or PS08LESTP / PS08SESTP (HigherLow).
// logSignal tag: PS-08
// Skip / flatten lines: PS-08 CFG, PS-08 IB day() low() high() width() rank() narrow(), PS-08 ACCEPT side() closes(), PS-08 ARM, PS-08 TRAIL, PS-08 EXIT reason() px() R() mfe() mae(); logSkip keys as in section 9.
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. _MT_03_CompositeValueGate extends this class; copy both together.
// The worked example class was _Ex15NarrowIbBreak. tests/Ps08Tests runs the internal _Ps08Rules / _Ps08IbHistory / _Ps08Attempt off MultiCharts (PS08_OFFMC hides the strategy class).
// IOG is disabled. Exits are the embedded _GenericExit (exitPlan / exitBar); the port's sendExits is gone.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>PS-08 pivot label, mapped from EPivotLabel by the strategy (keeps the rules MultiCharts-free).</summary>
	internal enum EPs08PivotLabel { HL, LH, Other }

	/// <summary>PS-08 rules that do not touch MultiCharts (spec 11 sections 4, 5, 5a, 7). tests/Ps08Tests compiles this file with PS08_OFFMC.</summary>
	internal static class _Ps08Rules
	{
		/// <summary>Fraction of the stored IB widths that are &lt;= w (port); 1 when nothing is stored.</summary>
		public static double PercentileRank(IList<double> widths, double w)
		{
			if (widths == null || widths.Count == 0) return 1.0;
			int le = 0;
			foreach (double x in widths) if (x <= w) le++;
			return (double)le / widths.Count;
		}
		/// <summary>Section 4 step 2: at least lookback stored widths and percentileRank(w) &lt;= tierPct.</summary>
		public static bool Narrow(IList<double> widths, double w, int lookback, double tierPct)
		{
			return widths != null && widths.Count >= Math.Max(1, lookback) && PercentileRank(widths, w) <= tierPct;
		}
		/// <summary>delta = DeltaTicks x tick (locked 1 tick, section 14 item 3).</summary>
		public static double Delta(int ticks, double tick) { return Math.Max(0, ticks) * tick; }
		/// <summary>Long: close &gt; IB high + delta; short: close &lt; IB low - delta.</summary>
		public static bool Beyond(int side, double close, double ibHigh, double ibLow, double delta) { return side > 0 ? close > ibHigh + delta : close < ibLow - delta; }
		/// <summary>Section 4 step 3: one more qualifying close extends the run, a non-qualifying close resets it.</summary>
		public static int NextRun(int run, bool beyond) { return beyond ? run + 1 : 0; }
		/// <summary>Section 5: long IB high - StopInsideIb x IB; short IB low + StopInsideIb x IB.</summary>
		public static double InsideStop(int side, double ibHigh, double ibLow, double stopInsideIb, double ib) { return side > 0 ? ibHigh - stopInsideIb * ib : ibLow + stopInsideIb * ib; }
		/// <summary>Section 5: long IB high + TargetIb x IB; short IB low - TargetIb x IB.</summary>
		public static double IbTarget(int side, double ibHigh, double ibLow, double targetIb, double ib) { return side > 0 ? ibHigh + targetIb * ib : ibLow - targetIb * ib; }
		/// <summary>Section 5 no-target: the IbTarget is at least 1 tick beyond the planned entry (long above, short below).</summary>
		public static bool TargetAhead(int side, double entry, double target, double tick)
		{
			if (double.IsNaN(entry) || double.IsNaN(target)) return false;
			return side * (target - entry) >= tick - tick * 1e-6;
		}
		/// <summary>Cost floor: a stop closer than floorDistance to the entry moves out to it; 0 (no cost row) leaves it unchanged.</summary>
		public static double Widen(int side, double entry, double stop, double floorDistance)
		{
			if (floorDistance > 0 && side * (entry - stop) < floorDistance) return entry - side * floorDistance;
			return stop;
		}
		/// <summary>True when the stop sits on the loss side of the entry.</summary>
		public static bool StopValid(int side, double entry, double stop) { return !double.IsNaN(entry) && !double.IsNaN(stop) && side * (entry - stop) > 0; }

		/// <summary>GX spec rev 1.3 §4.14.4 step 4: the stop is at least 1 tick beyond the planned entry; tick-relative tolerance 1e-6 x tick.</summary>
		public static bool StopOk(int side, double entry, double stop, double tick)
		{
			if (double.IsNaN(entry) || double.IsNaN(stop)) return false;
			double tol = 1e-6 * tick;   // GX spec rev 1.3 §4.14.4 item 4: tick-relative, exact on grid prices for any tick size
			return side > 0 ? stop <= entry - tick + tol : side < 0 && stop >= entry + tick - tol;
		}
		/// <summary>Back-inside cancel: long close &lt;= IB high, short close &gt;= IB low (section 4 step 4, section 5a).</summary>
		public static bool BackInside(int side, double close, double ibHigh, double ibLow) { return side > 0 ? close <= ibHigh : close >= ibLow; }
		/// <summary>HigherLow (section 4 step 4): a newly confirmed pivot low labelled HL strictly above the IB high (short: LH high strictly below the IB low),
		/// confirmed after the acceptance bar.</summary>
		public static bool HlPivot(int side, bool pivotIsHigh, EPs08PivotLabel label, double price, double ibHigh, double ibLow, DateTime confirmTime, DateTime acceptTime)
		{
			if (confirmTime <= acceptTime) return false;
			if (side > 0) return !pivotIsHigh && label == EPs08PivotLabel.HL && price > ibHigh;
			return pivotIsHigh && label == EPs08PivotLabel.LH && price < ibLow;
		}
		/// <summary>The stop-entry trigger 1 tick beyond the confirming bar: long high + tick, short low - tick.</summary>
		public static double StopTrigger(int side, double high, double low, double tick) { return side > 0 ? high + tick : low - tick; }
		/// <summary>EX-05 (PS-25 wiring): a new confirmed pivot moves the trail when it is a low labelled HL (long) or a high labelled LH (short)
		/// and its extreme is after the fill bar.</summary>
		public static bool Ex05Pivot(int side, bool isLowPivot, EPs08PivotLabel label, DateTime extremeTime, DateTime fillBarTime)
		{
			bool kind = side > 0 ? isLowPivot && label == EPs08PivotLabel.HL : !isLowPivot && label == EPs08PivotLabel.LH;
			return kind && extremeTime > fillBarTime;
		}
		/// <summary>EX-05 level handed to GX: the raw pivot price (GX BarExtreme moves one tick past it itself). Long (pivot, +inf), short (-inf, pivot).</summary>
		public static void Ex05Level(int side, double pivot, out double trailLow, out double trailHigh)
		{
			if (side > 0) { trailLow = pivot; trailHigh = double.PositiveInfinity; }
			else { trailHigh = pivot; trailLow = double.NegativeInfinity; }
		}

		/// <summary>The invalid-input list of StartCalc (an Error line and no trades when not empty). Pairs are (long, short).</summary>
		public static List<string> InputProblems(double ibTierPct, int ibLookback, int closesL, int closesS, int deltaL, int deltaS,
			double stopL, double stopS, double tgtL, double tgtS, int validL, int validS, int newsExitMinutes)
		{
			var bad = new List<string>();
			if (!(ibTierPct >= 0 && ibTierPct <= 1)) bad.Add("IbTierPct(" + Num(ibTierPct) + ") must be 0..1 (a fraction, 0.33 = 33rd percentile)");
			if (ibLookback < 1) bad.Add("IbLookback must be >= 1");
			if (closesL < 1 || closesS < 1) bad.Add("ClosesNeededLong / ClosesNeededShort must be >= 1");
			if (deltaL < 0 || deltaS < 0) bad.Add("DeltaTicksLong / DeltaTicksShort must be >= 0");
			if (!(stopL >= 0) || !(stopS >= 0)) bad.Add("StopInsideIbLong / StopInsideIbShort must be >= 0");
			if (!(tgtL > 0) || !(tgtS > 0)) bad.Add("TargetIbLong / TargetIbShort must be > 0");
			if (validL < 1 || validS < 1) bad.Add("EntryValidBarsLong / EntryValidBarsShort must be >= 1");
			if (newsExitMinutes < 0 || newsExitMinutes > 120) bad.Add("NewsExitMinutes(" + newsExitMinutes.ToString(CultureInfo.InvariantCulture) + ") must be 0..120");
			return bad;
		}

		public static string Num(double v) { return double.IsNaN(v) ? "NaN" : v.ToString("0.####", CultureInfo.InvariantCulture); }
	}

	/// <summary>The completed IB widths, oldest first (spec 11 section 4 step 2): today's width is tested against the stored widths, then stored;
	/// the last lookback widths are kept. Widths are ranges, so the history crosses rolls and roll-window days are recorded too (I12).</summary>
	internal sealed class _Ps08IbHistory
	{
		private readonly List<double> m_w = new List<double>();
		public int Count { get { return m_w.Count; } }
		public void Clear() { m_w.Clear(); }

		/// <summary>Tests width against the stored widths (rank and narrow before the store), then stores it. stored = widths before the store.</summary>
		public bool Evaluate(double width, int lookback, double tierPct, out double rank, out int stored)
		{
			stored = m_w.Count;
			rank = _Ps08Rules.PercentileRank(m_w, width);
			bool narrow = _Ps08Rules.Narrow(m_w, width, lookback, tierPct);
			m_w.Add(width);
			while (m_w.Count > Math.Max(1, lookback)) m_w.RemoveAt(0);
			return narrow;
		}
	}

	/// <summary>The PS-08 session record (spec 11 section 5): the consecutive-close runs, the HL acceptance that waits for its pivot, the pending
	/// stop entry and the one attempt per session (both sides together). Pure state; the strategy owns the orders and GX.</summary>
	internal sealed class _Ps08Attempt
	{
		public DateTime Day { get; private set; }
		public int RunUp { get; private set; }
		public int RunDn { get; private set; }
		/// <summary>The session's one attempt is used (market Send, first HL stop Send, or a size-0 / no-target / gate skip at that point).</summary>
		public bool Used { get; private set; }
		/// <summary>An HL acceptance is waiting for its pivot (attempt not yet used).</summary>
		public bool Accepted { get; private set; }
		/// <summary>The HL stop entry is armed and re-sent each closed Data1 bar.</summary>
		public bool Pending { get; private set; }
		public int Side { get; private set; }
		public DateTime AcceptTime { get; private set; }
		public int ValidLeft { get; private set; }
		public double Trigger { get; private set; }
		public double Stop { get; private set; }

		public _Ps08Attempt() { Reset(); }

		public void Reset()
		{
			Day = DateTime.MinValue; RunUp = 0; RunDn = 0; Used = false; Accepted = false; Pending = false; Side = 0;
			AcceptTime = DateTime.MinValue; ValidLeft = 0; Trigger = double.NaN; Stop = double.NaN;
		}

		/// <summary>A new trading day resets everything; returns true on the change.</summary>
		public bool Roll(DateTime day)
		{
			if (day == Day) return false;
			Reset(); Day = day;
			return true;
		}

		/// <summary>Resets the runs and cancels a waiting (unarmed) acceptance; the attempt is not touched.</summary>
		public void ResetRuns()
		{
			RunUp = 0; RunDn = 0;
			if (Accepted) { Accepted = false; Side = 0; AcceptTime = DateTime.MinValue; }
		}

		/// <summary>One closed 5-minute close: returns +1 / -1 when the long / short run reaches its count, else 0.</summary>
		public int Count(double close, double ibHigh, double ibLow, double deltaLong, double deltaShort, int closesLong, int closesShort)
		{
			RunUp = _Ps08Rules.NextRun(RunUp, _Ps08Rules.Beyond(+1, close, ibHigh, ibLow, deltaLong));
			RunDn = _Ps08Rules.NextRun(RunDn, _Ps08Rules.Beyond(-1, close, ibHigh, ibLow, deltaShort));
			if (RunUp >= Math.Max(1, closesLong)) return +1;
			if (RunDn >= Math.Max(1, closesShort)) return -1;
			return 0;
		}

		/// <summary>An HL acceptance: wait for the pivot (the attempt is used only when the stop is armed or skipped at the arm).</summary>
		public void Accept(int side, DateTime acceptTime)
		{
			RunUp = 0; RunDn = 0;
			Accepted = true; Side = side; AcceptTime = acceptTime;
		}

		/// <summary>Uses the attempt (market Send, or a size-0 / no-target / gate skip at the acceptance or the arm).</summary>
		public void Spend()
		{
			Used = true; Accepted = false; RunUp = 0; RunDn = 0;
		}

		/// <summary>Arms the HL stop: the attempt is used here; valid for validBars new closed 5-minute bars.</summary>
		public void Arm(int side, double trigger, double stop, int validBars)
		{
			Spend();
			Side = side; Pending = true; Trigger = trigger; Stop = stop; ValidLeft = Math.Max(1, validBars);
		}

		/// <summary>A new closed 5-minute bar while pending: true when the stop has now lived validBars bars (expired).</summary>
		public bool ElapseSignalBar()
		{
			if (!Pending) return false;
			ValidLeft--;
			return ValidLeft <= 0;
		}

		/// <summary>Cancels the pending stop (back-inside, expiry, a gate, size-0, fill-bar stop). The attempt stays used: no re-acceptance.</summary>
		public void Cancel()
		{
			Pending = false; Accepted = false; RunUp = 0; RunDn = 0;
		}

		/// <summary>The pending stop filled.</summary>
		public void Filled() { Pending = false; Accepted = false; }
	}
}

#if !PS08_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _PS_08_NarrowIbBreak : _VolumeProfileFuturesBase
	{
		// Spec 11 section 8.1: typed nested enums (Side stays the shared ETradeSide for MT-03, section 14 item 5).
		public enum EPs08Entry { HigherLow, Close }     // default HigherLow
		public enum EPs08Exit { IbTarget, Trail }       // default IbTarget (locked, Ettienne 2026-12-27)

		private const string ID = "PS-08";
		private const string RulesVersion = "spec11-rev1.4";

		[Input] public ETradeSide Side { get; set; }
		[Input] public EPs08Entry EntryMode { get; set; }
		[Input] public EPs08Exit ExitMode { get; set; }
		[Input] public double IbTierPct { get; set; }
		[Input] public int IbLookback { get; set; }
		[Input] public int ClosesNeededLong { get; set; }
		[Input] public int ClosesNeededShort { get; set; }
		[Input] public int DeltaTicksLong { get; set; }
		[Input] public int DeltaTicksShort { get; set; }
		[Input] public double StopInsideIbLong { get; set; }
		[Input] public double StopInsideIbShort { get; set; }
		[Input] public double TargetIbLong { get; set; }
		[Input] public double TargetIbShort { get; set; }
		[Input] public int EntryValidBarsLong { get; set; }
		[Input] public int EntryValidBarsShort { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		public _PS_08_NarrowIbBreak(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Side = ETradeSide.Both; EntryMode = EPs08Entry.HigherLow; ExitMode = EPs08Exit.IbTarget;
			IbTierPct = 0.33; IbLookback = 20;
			ClosesNeededLong = 2; ClosesNeededShort = 2;
			DeltaTicksLong = 1; DeltaTicksShort = 1;
			StopInsideIbLong = 0.25; StopInsideIbShort = 0.25;
			TargetIbLong = 1.0; TargetIbShort = 1.0;
			EntryValidBarsLong = 2; EntryValidBarsShort = 2;
			NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "PS"; } }

		private IOrderMarket m_le, m_se;
		private IOrderPriced m_leStp, m_seStp;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_invalid, m_cfgLogged, m_floorResolved;
		private int m_floorTicks;
		private readonly _Ps08IbHistory m_ibHist = new _Ps08IbHistory();
		private readonly _Ps08Attempt m_st = new _Ps08Attempt();
		private int m_nativeSeen = -1;
		private DateTime m_t5 = DateTime.MinValue, m_paSeen = DateTime.MinValue;
		private double m_h5, m_l5, m_c5;

		// Session IB (spec 11 section 4 steps 1-2).
		private bool m_ibDone, m_narrow;
		private double m_ibHigh, m_ibLow, m_ib;

		// Pending HL stop (spec 11 section 5, I4).
		private bool m_armed;
		private int m_restQty;
		private double m_pTarget = double.NaN;

		// Trade state.
		private bool m_inTrade;
		private int m_side, m_tradeQty;
		private DateTime m_fillTime = DateTime.MinValue;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR, m_trailLevel = double.NaN;

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			GxOrderPrefix = "PS08"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "PS08LE", EOrderAction.Buy));
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "PS08SE", EOrderAction.SellShort));
			m_leStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "PS08LESTP", EOrderAction.Buy));
			m_seStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "PS08SESTP", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			PriceActionConfig.enabled = true;               // spec 11 section 3: HigherLow entry pivots and the EX-05 trail
			PriceActionConfig.dataStream = 2;               // 5-minute pivots
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _Ps08Rules.InputProblems(IbTierPct, IbLookback, ClosesNeededLong, ClosesNeededShort, DeltaTicksLong, DeltaTicksShort,
				StopInsideIbLong, StopInsideIbShort, TargetIbLong, TargetIbShort, EntryValidBarsLong, EntryValidBarsShort, NewsExitMinutes);
			if (bad.Count > 0)
			{
				m_invalid = true;
				trace(ETraceLevel.Error, ID + " Error: invalid inputs, no trades this run: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_invalid = false; m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false;
			m_ibHist.Clear(); m_st.Reset(); m_nativeSeen = -1; m_t5 = DateTime.MinValue; m_paSeen = DateTime.MinValue; m_h5 = m_l5 = m_c5 = double.NaN;
			resetDay();
			resetTrade();
		}

		private void resetDay()
		{
			m_ibDone = false; m_narrow = false; m_ibHigh = m_ibLow = m_ib = double.NaN;
			m_armed = false; m_restQty = 0; m_pTarget = double.NaN;
		}

		private void resetTrade()
		{
			m_inTrade = false; m_side = 0; m_tradeQty = 0; m_fillTime = DateTime.MinValue;
			m_fill = 0; m_mfe = 0; m_mae = 0; m_oneR = 0; m_trailLevel = double.NaN;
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
			bool fresh = takeNative();
			ibBar(day);   // the IB width is recorded once per session, in or out of a position and on roll-window days (I12)
			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos);
			if (pos != 0) { track(); if (ExitMode == EPs08Exit.Trail) ex05(); }
			GxMinutesToNews = minutesToNews();
			exitBar();
			if (pos != 0) { afterExitBar(); return; }
			if (m_inTrade) onFlat();
			// Spec 11 section 5 (I4): while flat, armed && !GxArmed = the resting stop filled and was stopped out on the same bar: the attempt is used, nothing re-arms.
			if (m_armed && !GxArmed) { m_armed = false; m_restQty = 0; m_st.Cancel(); return; }
			if (m_invalid) return;
			if (m_st.Pending) { pendingBar(day, fresh); return; }
			if (m_st.Accepted) { acceptedBar(day, fresh); return; }
			if (fresh) signalBar(day);
		}

		private void newDay()
		{
			if (m_armed && GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
			resetDay();
		}

		/// <summary>True once per new closed 5-minute Data2 bar (the port's takeNative); caches its time, high, low and close.</summary>
		private bool takeNative()
		{
			if (!IsExist(2)) { logMissingData("Data2"); return false; }
			IInstrument d2 = BarsOfData(2);
			if (d2.Status != EBarState.Close) return false;
			int bar = d2.CurrentBar;
			if (bar == m_nativeSeen) return false;
			m_nativeSeen = bar;
			m_t5 = d2.Time[0]; m_h5 = d2.High[0]; m_l5 = d2.Low[0]; m_c5 = d2.Close[0];
			return true;
		}

		// ---- the IB and the narrow tier (spec 11 section 4 steps 1-2) ----

		private void ibBar(DateTime day)
		{
			if (m_ibDone) return;
			SessionStats s = Session;
			if (s == null || !s.ibComplete) return;
			double ib = s.IbRange;
			if (!(ib > 0)) return;
			m_ibDone = true;
			m_ibHigh = s.ibHigh; m_ibLow = s.ibLow; m_ib = ib;
			double rank; int stored;
			m_narrow = m_ibHist.Evaluate(ib, IbLookback, IbTierPct, out rank, out stored);
			if (traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, ID + " IB day(" + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ") low(" + _Ps08Rules.Num(m_ibLow) + ") high(" + _Ps08Rules.Num(m_ibHigh) + ") width(" + _Ps08Rules.Num(ib)
					+ ") rank(" + (stored > 0 ? _Ps08Rules.Num(rank) : "na") + ") stored(" + stored + "/" + IbLookback + ") narrow(" + m_narrow + ")");
			if (stored < Math.Max(1, IbLookback)) logSkip("ib-warmup", "day " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " only " + stored + " of IbLookback(" + IbLookback + ") IB widths stored: no trade today");
			else if (!m_narrow) logSkip("not-narrow", "day " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " IB width(" + _Ps08Rules.Num(ib) + ") rank(" + _Ps08Rules.Num(rank) + ") > IbTierPct(" + _Ps08Rules.Num(IbTierPct) + "): no trade today");
		}

		private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }   // spec 11 section 7 (PS-02:893)

		/// <summary>The entry gates of spec 11 section 4 step 6 (roll window, EventBlackout, news window, cut-off): null when open, else the skip key.</summary>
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
			if (key == "news") return "minutesTo(" + _Ps08Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + ")";
			return "bar " + et.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET at or after the entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + ")";
		}

		// ---- acceptance (spec 11 section 4 steps 3, 5-7; section 5a) ----

		private void signalBar(DateTime day)
		{
			if (!m_ibDone || !m_narrow) return;   // before 10:30 ET, ib-warmup and not-narrow sessions were logged once in ibBar
			double tick = orderTick();
			double dL = _Ps08Rules.Delta(DeltaTicksLong, tick), dS = _Ps08Rules.Delta(DeltaTicksShort, tick);
			int side = m_st.Count(m_c5, m_ibHigh, m_ibLow, dL, dS, ClosesNeededLong, ClosesNeededShort);
			if (side == 0) return;
			int closes = side > 0 ? m_st.RunUp : m_st.RunDn;
			var ctx = ibCtx();
			if (!sideAllows(Side, side > 0)) { logSkip("side-off", "Side(" + Side + ") blocks side(" + side + ")"); m_st.ResetRuns(); signal(side, m_c5, double.NaN, ctx, false); return; }
			if (m_st.Used) { logSkip("attempt-used", "side(" + side + ") the session's one attempt is already used (both sides together)"); m_st.ResetRuns(); signal(side, m_c5, double.NaN, ctx, false); return; }
			if (journalOn()) trace(ETraceLevel.Journal, ID + " ACCEPT side(" + side + ") closes(" + closes + ") close(" + _Ps08Rules.Num(m_c5) + ") ibHigh(" + _Ps08Rules.Num(m_ibHigh) + ") ibLow(" + _Ps08Rules.Num(m_ibLow) + ") delta(" + _Ps08Rules.Num(side > 0 ? dL : dS) + ") entryMode(" + EntryMode + ")");
			if (EntryMode == EPs08Entry.Close) { marketEntry(day, side, ctx); return; }
			m_st.Accept(side, m_t5);   // HigherLow waits for its pivot; the attempt is used only when the stop is armed or skipped at the arm
		}

		// ---- Close variant (spec 11 section 4 step 5) ----

		private void marketEntry(DateTime day, int side, Dictionary<string, string> ctx)
		{
			string g = gateKey(day);
			if (g != null) { logSkip(g, "side(" + side + ") " + gateDetail(g, day)); m_st.ResetRuns(); signal(side, m_c5, double.NaN, ctx, false); return; }
			string why;
			if (!hostGate(side, out why)) { m_st.Spend(); logSkip("gate", "side(" + side + ") hostGate blocked at the acceptance: " + (why ?? "no reason") + " (attempt used)"); signal(side, m_c5, double.NaN, ctx, false); return; }
			double tick = orderTick(), entry = Bars.Close[0];
			bool lng = side > 0;   // GX spec rev 1.3 §4.14.4 steps 2 and 5 (the market entry is the 5-minute close, a bar price on the grid): the structural stop and the target away from it
			double structural = roundPx(EPriceRole.Stop, lng, _Ps08Rules.InsideStop(side, m_ibHigh, m_ibLow, side > 0 ? StopInsideIbLong : StopInsideIbShort, m_ib));
			double target = ExitMode == EPs08Exit.IbTarget ? roundPx(EPriceRole.Target, lng, _Ps08Rules.IbTarget(side, m_ibHigh, m_ibLow, side > 0 ? TargetIbLong : TargetIbShort, m_ib)) : double.NaN;
			if (ExitMode == EPs08Exit.IbTarget && !_Ps08Rules.TargetAhead(side, entry, target, tick)) { m_st.Spend(); logSkip("no-target", "side(" + side + ") target(" + _Ps08Rules.Num(target) + ") not 1 tick beyond entry(" + _Ps08Rules.Num(entry) + ") (attempt used)"); signal(side, entry, double.NaN, ctx, false); return; }
			if (!_Ps08Rules.StopOk(side, entry, structural, tick)) { m_st.Spend(); double bpvS = 0; try { bpvS = Bars.Info.BigPointValue; } catch (Exception) { } logSkip("plan-rejected", "side(" + side + ") entry(" + _Ps08Rules.Num(entry) + ") stop(" + _Ps08Rules.Num(structural) + ") on the wrong side (attempt used)" + (double.IsNaN(structural) || double.IsInfinity(structural) ? " risk$/ct(n/a: no stop)" : !(side * (entry - structural) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _Ps08Rules.Num(Math.Abs(entry - structural) * bpvS) + ")")); return; }
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, lng, _Ps08Rules.Widen(side, entry, structural, m_floorTicks * tick));   // step 3: re-rounded, only further from the entry
			int q = proposeSize(side, entry, structural, widened);
			m_st.Spend();   // the attempt is used at the market Send, or at a size-0 skip at this point
			if (q < 1) { sizeZero(side, entry, widened, "market"); signal(side, entry, widened, ctx, false); return; }
			configureGx(side, entry, target);
			string name = side > 0 ? "PS08LE" : "PS08SE";
			GxTrailLow = double.NegativeInfinity; GxTrailHigh = double.PositiveInfinity;   // no BarExtreme move until a confirmed pivot after the fill exists (PS-25:822)
			double gxStop = exitPlan(side > 0, entry, structural, q, market(structural), name);
			if (double.IsNaN(gxStop)) { logSkip("plan-rejected", "side(" + side + ") GX exitPlan rejected the plan"); return; }
			if (side > 0) (entryOpen() ? m_le : null)?.Send(q);
			else (entryOpen() ? m_se : null)?.Send(q);
			armed(name, side, entry, structural, gxStop, target, q, ctx);
		}

		// ---- HigherLow primary (spec 11 section 4 step 4; section 5 pending lifecycle) ----

		private static EPs08PivotLabel labelOf(_Pivot pv) { return pv.label == EPivotLabel.HL ? EPs08PivotLabel.HL : pv.label == EPivotLabel.LH ? EPs08PivotLabel.LH : EPs08PivotLabel.Other; }

		/// <summary>An HL acceptance waits for its pivot: a back-inside close cancels it (a new acceptance is allowed), then the first confirmed
		/// 5-minute HL above the IB high (short: LH below the IB low) arms the stop 1 tick beyond the confirming 5-minute bar.</summary>
		private void acceptedBar(DateTime day, bool fresh)
		{
			int side = m_st.Side;
			if (fresh && _Ps08Rules.BackInside(side, m_c5, m_ibHigh, m_ibLow))
			{
				m_st.ResetRuns();
				logSkip("back-inside", "side(" + side + ") 5m close(" + _Ps08Rules.Num(m_c5) + ") back to the IB " + (side > 0 ? "high(" + _Ps08Rules.Num(m_ibHigh) : "low(" + _Ps08Rules.Num(m_ibLow)) + ") before the stop was armed: acceptance cancelled, a new acceptance is allowed");
				return;
			}
			_PriceActionEngine pa = null;
			try { pa = PriceActionEngine; } catch (Exception) { }
			if (pa == null || !pa.IsWarm) { if (fresh) logSkip("warmup", "PRICEACTION (Data2) is not warm"); return; }
			if (pa.LastBarTime == m_paSeen) return;
			m_paSeen = pa.LastBarTime;
			_Pivot pv = side > 0 ? (pa.NewPivotLow ? pa.LastLow(0) : null) : (pa.NewPivotHigh ? pa.LastHigh(0) : null);
			if (pv == null) return;
			EPs08PivotLabel lb = labelOf(pv);
			if (!_Ps08Rules.HlPivot(side, pv.isHigh, lb, pv.price, m_ibHigh, m_ibLow, pv.confirmTime, m_st.AcceptTime)) return;
			IInstrument d2 = BarsOfData(2);
			if (d2.Time[0] != pa.LastBarTime) return;   // the confirming 5-minute bar is the one PRICEACTION just committed
			double trig = roundPx(EPriceRole.StopEntry, side > 0, _Ps08Rules.StopTrigger(side, d2.High[0], d2.Low[0], orderTick()));   // GX spec rev 1.3 §4.14.4 step 1: the stop entry the harder way
			armStop(day, side, trig, "pivot(" + _Ps08Rules.Num(pv.price) + " " + lb + ")");
		}

		/// <summary>Arms the HL stop: gates, hostGate once, the no-target check, the sizer, the attempt is used, exitPlan in the same CalcBar as the first Send.</summary>
		private void armStop(DateTime day, int side, double trigger, string basis)
		{
			var ctx = ibCtx(); ctx["basis"] = basis;
			string g = gateKey(day);
			if (g != null) { logSkip(g, "side(" + side + ") " + gateDetail(g, day) + ": acceptance cancelled before the stop was armed"); m_st.ResetRuns(); signal(side, trigger, double.NaN, ctx, false); return; }
			string why;
			if (!hostGate(side, out why)) { m_st.Spend(); logSkip("gate", "side(" + side + ") hostGate blocked at the HL arm: " + (why ?? "no reason") + " (attempt used)"); signal(side, trigger, double.NaN, ctx, false); return; }
			double tick = orderTick();
			bool lng = side > 0;   // GX spec rev 1.3 §4.14.4 steps 2 and 5: the structural stop and the target away from the stop entry
			double structural = roundPx(EPriceRole.Stop, lng, _Ps08Rules.InsideStop(side, m_ibHigh, m_ibLow, side > 0 ? StopInsideIbLong : StopInsideIbShort, m_ib));
			double target = ExitMode == EPs08Exit.IbTarget ? roundPx(EPriceRole.Target, lng, _Ps08Rules.IbTarget(side, m_ibHigh, m_ibLow, side > 0 ? TargetIbLong : TargetIbShort, m_ib)) : double.NaN;
			if (ExitMode == EPs08Exit.IbTarget && !_Ps08Rules.TargetAhead(side, trigger, target, tick)) { m_st.Spend(); logSkip("no-target", "side(" + side + ") target(" + _Ps08Rules.Num(target) + ") not 1 tick beyond trigger(" + _Ps08Rules.Num(trigger) + ") (attempt used)"); signal(side, trigger, double.NaN, ctx, false); return; }
			if (!_Ps08Rules.StopOk(side, trigger, structural, tick)) { m_st.Spend(); double bpvS = 0; try { bpvS = Bars.Info.BigPointValue; } catch (Exception) { } logSkip("plan-rejected", "side(" + side + ") trigger(" + _Ps08Rules.Num(trigger) + ") stop(" + _Ps08Rules.Num(structural) + ") on the wrong side (attempt used)" + (double.IsNaN(structural) || double.IsInfinity(structural) ? " risk$/ct(n/a: no stop)" : !(side * (trigger - structural) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _Ps08Rules.Num(Math.Abs(trigger - structural) * bpvS) + ")")); return; }
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, lng, _Ps08Rules.Widen(side, trigger, structural, m_floorTicks * tick));   // step 3: re-rounded, only further from the entry
			int q = proposeSize(side, trigger, structural, widened);
			m_st.Arm(side, trigger, structural, side > 0 ? EntryValidBarsLong : EntryValidBarsShort);   // the attempt is used here
			if (q < 1) { m_st.Cancel(); sizeZero(side, trigger, widened, "stop"); signal(side, trigger, widened, ctx, false); return; }
			m_pTarget = target; m_restQty = 0;
			double gxStop;
			if (!sendStop(q, out gxStop)) return;
			armed(side > 0 ? "PS08LESTP" : "PS08SESTP", side, trigger, structural, gxStop, target, q, ctx);
		}

		/// <summary>A closed Data1 bar while the HL stop is pending (fill check already done in CalcBar): back-inside, expiry, gates, then
		/// proposeSize and the resend (exitPlan again whenever q != m_restQty || !GxArmed, R1). hostGate is not called again (section 4 step 6).</summary>
		private void pendingBar(DateTime day, bool fresh)
		{
			int side = m_st.Side;
			if (fresh && _Ps08Rules.BackInside(side, m_c5, m_ibHigh, m_ibLow)) { cancelPending("back-inside", "side(" + side + ") 5m close(" + _Ps08Rules.Num(m_c5) + ") back inside the IB(" + _Ps08Rules.Num(m_ibLow) + "-" + _Ps08Rules.Num(m_ibHigh) + "): stop cancelled, attempt used"); return; }
			if (fresh && m_st.ElapseSignalBar()) { cancelPending("expired", "side(" + side + ") stop(" + _Ps08Rules.Num(m_st.Trigger) + ") not filled within EntryValidBars(" + (side > 0 ? EntryValidBarsLong : EntryValidBarsShort) + ") 5-minute bars"); return; }
			string g = gateKey(day);
			if (g != null) { cancelPending(g, "side(" + side + ") " + gateDetail(g, day) + ": pending stop cancelled, attempt used"); return; }
			double widened = roundPx(EPriceRole.Stop, side > 0, _Ps08Rules.Widen(side, m_st.Trigger, m_st.Stop, m_floorTicks * orderTick()));   // rev 1.3 §4.14.4 step 3 (pending bar)
			int q = proposeSize(side, m_st.Trigger, m_st.Stop, widened);
			if (q < 1) { cancelPending("size-0", "side(" + side + ") pending stop(" + _Ps08Rules.Num(m_st.Trigger) + ") sizer q 0 (see the SIZE line for the binding cap): stop cancelled, attempt used"); return; }
			double gxStop;
			sendStop(q, out gxStop);
		}

		/// <summary>exitPlan when the quantity changed or GX is not armed, then the stop Send through the entry cut-off.</summary>
		private bool sendStop(int q, out double gxStop)
		{
			gxStop = double.NaN;
			int side = m_st.Side;
			string name = side > 0 ? "PS08LESTP" : "PS08SESTP";
			if (q != m_restQty || !GxArmed)
			{
				configureGx(side, m_st.Trigger, m_pTarget);
				GxTrailLow = double.NegativeInfinity; GxTrailHigh = double.PositiveInfinity;   // no BarExtreme move until a confirmed pivot after the fill exists (PS-25:822)
				gxStop = exitPlan(side > 0, m_st.Trigger, m_st.Stop, q, market(m_st.Stop), name);
				if (double.IsNaN(gxStop)) { cancelPending("plan-rejected", "side(" + side + ") GX exitPlan rejected the plan"); return false; }
				m_restQty = q;
			}
			m_armed = true;
			double trigger = m_st.Trigger;
			if (side > 0) (entryOpen() ? m_leStp : null)?.Send(trigger, q);
			else (entryOpen() ? m_seStp : null)?.Send(trigger, q);
			return true;
		}

		/// <summary>Cancels the resting HL stop (not re-sent from this bar), disarms GX and logs the reason. The attempt stays used.</summary>
		private void cancelPending(string key, string detail)
		{
			m_st.Cancel();
			m_armed = false; m_restQty = 0;
			if (GxArmed) exitDisarm();
			logSkip(key, detail);
		}

		// ---- GX (spec 11 section 5) ----

		private void configureGx(int side, double entry, double target)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			if (ExitMode == EPs08Exit.IbTarget)
			{
				GxConfig.TargetMode = ETargetMode.SingleTarget; GxConfig.T1Value = 0;
				GxConfig.FinalTargetValue = Math.Abs(target - entry);
				GxConfig.TrailMode = ETrailMode.None; GxConfig.TrailStart = ETrailStart.Immediately;
			}
			else
			{
				GxConfig.TargetMode = ETargetMode.None; GxConfig.T1Value = 0; GxConfig.FinalTargetValue = 0;
				GxConfig.TrailMode = ETrailMode.BarExtreme; GxConfig.TrailStart = ETrailStart.Immediately;
			}
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = flatByExchangeHhmm(-1);   // flat by 15:55 ET (RTH close - 5 min, early-close aware); no overnight hold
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
			mkt.EntryStop = structural; mkt.SignalLow = m_l5; mkt.SignalHigh = m_h5;   // the last closed 5-minute signal bar
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);   // Data1 minutes: GX steps on every closed Data1 bar (flat-by cutoff, news window)
			return mkt;
		}

		// ---- position ----

		private void onFill(int pos)
		{
			m_inTrade = true;
			m_side = pos > 0 ? +1 : -1;
			if (m_st.Pending) m_st.Filled();
			m_armed = false; m_restQty = 0;
			m_fill = StrategyInfo.AvgEntryPrice; m_fillTime = Bars.Time[0];
			m_mfe = 0; m_mae = 0; m_netAtEntry = NetProfit;
			if (double.IsNaN(GxTrailLow)) { GxTrailLow = double.NegativeInfinity; GxTrailHigh = double.PositiveInfinity; }   // PS-25:953
		}

		private void track()
		{
			double hi = Bars.High[0], lo = Bars.Low[0];
			if (m_side > 0) { m_mfe = Math.Max(m_mfe, hi - m_fill); m_mae = Math.Max(m_mae, m_fill - lo); }
			else { m_mfe = Math.Max(m_mfe, m_fill - lo); m_mae = Math.Max(m_mae, hi - m_fill); }
		}

		/// <summary>EX-05 (PS-25 wiring, spec 11 I5): a newly confirmed 5-minute HL (long) / LH (short) whose extreme is after the fill bar sets
		/// GxTrailLow / GxTrailHigh to the raw pivot price; GX BarExtreme moves the stop one tick past it (no second tick here).</summary>
		private void ex05()
		{
			if (double.IsNaN(GxTrailLow)) { GxTrailLow = double.NegativeInfinity; GxTrailHigh = double.PositiveInfinity; }
			_PriceActionEngine pa = null;
			try { pa = PriceActionEngine; } catch (Exception) { }
			if (pa == null || !pa.IsWarm) return;
			_Pivot pv = m_side > 0 ? (pa.NewPivotLow ? pa.LastLow(0) : null) : (pa.NewPivotHigh ? pa.LastHigh(0) : null);
			if (pv == null) return;
			if (!_Ps08Rules.Ex05Pivot(m_side, !pv.isHigh, labelOf(pv), pv.extremeTime, m_fillTime)) return;
			double lo, hi; _Ps08Rules.Ex05Level(m_side, pv.price, out lo, out hi);
			GxTrailLow = lo; GxTrailHigh = hi;
			if (pv.price != m_trailLevel && journalOn()) trace(ETraceLevel.Journal, ID + " TRAIL side(" + m_side + ") ex05-" + (m_side > 0 ? "HL" : "LH") + "(" + _Ps08Rules.Num(pv.price) + ")");
			m_trailLevel = pv.price;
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
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Ps08Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") exit(" + ExitMode + ") plannedR$(" + _Ps08Rules.Num(rDollars) + ") pnl$(" + _Ps08Rules.Num(pnl) + ")");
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

		/// <summary>Extra entry gate for derived strategies (engines-manual example 21 / MT-03). true = allowed. Called once per attempt: at the
		/// acceptance (Close) or the HL arm (HigherLow), never on a stop resend; a block uses the attempt (spec 11 section 4 step 6, I2).</summary>
		protected virtual bool hostGate(int side, out string why) { why = null; return true; }

		// ---- logging ----

		private Dictionary<string, string> ibCtx()
		{
			return new Dictionary<string, string> { { "ibHigh", _Ps08Rules.Num(m_ibHigh) }, { "ibLow", _Ps08Rules.Num(m_ibLow) }, { "ib", _Ps08Rules.Num(m_ib) }, { "entryMode", EntryMode.ToString() }, { "exitMode", ExitMode.ToString() } };
		}

		private void armed(string name, int side, double entry, double structural, double widened, double target, int q, Dictionary<string, string> ctx)
		{
			ctx["target"] = _Ps08Rules.Num(target);
			signal(side, entry, widened, ctx, true);
			if (!journalOn()) return;
			journalArm(name, entry, widened, double.IsNaN(target) ? entry : target, ctx);
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			trace(ETraceLevel.Journal, ID + " ARM " + name + " side(" + side + ") entry(" + _Ps08Rules.Num(entry) + ") stop(" + _Ps08Rules.Num(structural) + ") widenedStop(" + _Ps08Rules.Num(widened) + ") target(" + _Ps08Rules.Num(target)
				+ ") qty(" + q + ") R$(" + _Ps08Rules.Num(q * Math.Abs(entry - widened) * bpv) + ") exit(" + ExitMode + ") floorTicks(" + m_floorTicks + ")");
		}

		private void sizeZero(int side, double entry, double widened, string kind)
		{
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			logSkip("size-0", "side(" + side + ") " + kind + " entry(" + _Ps08Rules.Num(entry) + ") widenedStop(" + _Ps08Rules.Num(widened) + ") risk$/ct(" + _Ps08Rules.Num(Math.Abs(entry - widened) * bpv) + ") (see the SIZE line for the binding cap): attempt used");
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
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") entryMode(" + EntryMode + ") exitMode(" + ExitMode + ") ibTierPct(" + _Ps08Rules.Num(IbTierPct) + ") ibLookback(" + IbLookback
				+ ") closes(" + ClosesNeededLong + "/" + ClosesNeededShort + ") deltaTicks(" + DeltaTicksLong + "/" + DeltaTicksShort + ") stopInsideIb(" + _Ps08Rules.Num(StopInsideIbLong) + "/" + _Ps08Rules.Num(StopInsideIbShort)
				+ ") targetIb(" + _Ps08Rules.Num(TargetIbLong) + "/" + _Ps08Rules.Num(TargetIbShort) + ") validBars(" + EntryValidBarsLong + "/" + EntryValidBarsShort + ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection
				+ ") session(IB 10:30 ET, flat-by 15:55 ET, cut-off " + NoEntryMinutesBeforeFlat + " min) newsExitMin(" + (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off") + ") sizing(" + SizingMode + " risk " + _Ps08Rules.Num(RiskPct)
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
