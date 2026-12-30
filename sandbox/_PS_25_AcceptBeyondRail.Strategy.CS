// ## 1. Identity
// Catalogue ID: PS-25 (= KD-01 primary core), with the host-integrated KD-09 gate (spec 08)
// ID mapping: PS-25 -> _PS_25_AcceptBeyondRail.Strategy.CS (class _PS_25_AcceptBeyondRail). KD-09 -> the internal _Kd09Gate in this file.
// Name: PS-25 accept-beyond-rail continuation on detrended rails (DVP rail continuation)
// Header version: 2
// Rules version: specs/strategies/07-ps-25-dvp-rail-continuation.md Rev 1.2 (locked 2026-12-26) and specs/strategies/08-kd-09-fib-family-confluence.md Rev 1.2 (locked 2026-12-26).
// Study class: _PS_25_AcceptBeyondRail
// File: sandbox/_PS_25_AcceptBeyondRail.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/07-ps-25-dvp-rail-continuation.md Rev 1.2 (catalogue PS-25, m-dvp rev 6.4) and specs/strategies/08-kd-09-fib-family-confluence.md Rev 1.2 (catalogue RG-09 / KD-09).
// Taken from the source: the event rail, the DV-8.2 trigger, the N-close acceptance, the entry stop, the farther stop, the EX-05 trail, the 41-bar time stop, the sweep exits, the attempt scope, the RTH session rules and the KD-09 gate.
// Research assumption: none beyond the locked specs. The 2026-11-15 sandbox port (two closes beyond VAH + 0.10 ATR(14), +2 sigma target) is replaced by this full-spec rebuild; the file and class name are kept so MT-07 and KD-05 keep deriving from it (spec 07 section 14 item 1).
//
// ## 3. Hypothesis
// Mechanism: a close beyond a trend-relative value rail that stays beyond it means the trend has re-rated; continuation runs to the next rail (catalogue PS-25; Keller B5 8.3 rule 5, a hypothesis).
// Link: specs/strategies/07-ps-25-dvp-rail-continuation.md section 1. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: a signal-stream close beyond the event rail (VAH long / VAL short, or POC) by 0.10 ATR after the prior close was at or inside it (dvpTriggered, SETUP log only).
// Management: acceptance = the trigger close plus AcceptN further closes, each beyond its own rail (dvpAccepted(ds, rail, dir, AcceptN, true, 0.0)); a stop order 1 tick beyond the N-th acceptance bar, valid EntryValidBars signal bars.
// Exit: EX-05 trail under confirmed HL (long) / LH (short) pivots plus the 41-bar time stop (primary); NextRail / Sigma2Rail limit targets in the sweep cells; invalidation on a close back through rail -/+ delta; flat by 15:55 ET.
//
// ## 5. Timing
// Signal evaluated: closed bar only, after base.CalcBar, once per new closed signal bar (stream ds = signalDs(): Data1 for PS-25, Data2 for MT-07 / KD-05).
// Order sent: a stop entry PS25LE / PS25SE on the acceptance bar, re-sent every closed Data1 bar while pending (proposeSize and exitPlan in the same CalcBar).
// Can fill: the next Data1 bar, while the entry is valid (EntryValidBars signal bars). IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position, no reversal; an opposite setup while a position is open is ignored and logged opposite-open.
// Re-entry: AttemptScope PerSetup (default) = one attempt per setup (side, rail kind, trigger bar time); PerSession = one attempt per trading day for both sides.
// Same session after a stop: PerSetup allows a new setup (a new trigger); PerSession allows none until the next trading day.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES (MES for live sizing). No symbol is hard-coded.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = @ES 15-minute (the PS-25 signal stream), plus a 1-day series named by AdvDataStream for the ThreeCap sizer.
// Data1: the chart, unadjusted, 1-minute built. Tests use data through 2024-12-31 only; chart start 2016-01-01 (m-dvp Q21).
// Data2: Not applicable for PS-25 itself (MT-07 / KD-05 read Data2 = 15-minute through signalDs).
// Further series: the 1-day ADV series named by AdvDataStream.
// Warmup: the M-DVP fit window (winLen 240) and RollMinBars after a roll; dvpTradeable(ds) false while warming.
//
// ## 9. Entry and filters
// All of these must be true: a DVP fit (dvpSnapshot(ds) not null), dvpTradeable(ds), not a roll-window day (IsRollWindow(tradingDayKey)), sigmaAtr <= MaxSigmaAtr, acceptance on the event rail, the KD-09 arm passes (Off never blocks), the Side input allows the side, the attempt scope allows it, an RTH bar outside the 09:30-09:45 ET block and before the entry cut-off, no tier-1 blackout or news window, a target strictly beyond the entry in the NextRail / Sigma2Rail cells, and a sizer q of at least 1.
// Skip when: warming, p2, no-fit, roll-window, sigma-atr, degChange, kd09-<arm>, kd09-not-evaluable, side-off, attempt-used, cutoff, news, no-target, size-0, expired, opposite-open (logSkip, rate-limited per reason per trading day).
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff (15:55 ET; early closes included), so no new entries after 15:30 ET on a normal day.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = min(qA, qR, qV) (programme overview §7.8.1) through the 4-argument proposeSize(side, entry, structuralStop, widenedStop), or FixedContracts in the mechanics mode (section 17). Every entry order sends q; GX plans q lots.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with size-0, never a forced 1. proposeSize arms M-PORT; no separate portfolioArm.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: PS25LE (buy stop) and PS25SE (sell-short stop), Contracts.UserSpecified.
// Exit orders: GX orders with prefix PS25 (stop, T1 PS25LT1 / PS25ST1, target, market exits).
// Fill assumption: a stop rests for one Data1 bar and is re-sent while valid. IOG is off. Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage. This file does not set a fee or a slippage number.
//
// ## 12. Trade management
// While open: exitBar every closed Data1 bar; on each new closed signal bar the host computes the invalidation (close vs dvpRailPrice(ds, kind, 0) -/+ DeltaAtr x dvpSnapshot(ds).atr) and moves the EX-05 trail level (GxTrailLow / GxTrailHigh).
//
// ## 13. Exits
// Exit orders: GX. TrailEx05 (primary): no target, BarExtreme trail on the raw confirmed HL / LH pivot price (GX adds the tick), TrailStart Immediately. NextRail: 50% at the first rail strictly beyond the entry, the rest trailed by EX-05 after T1. Sigma2Rail: one limit at the -/+2 sigma rail, no partial, no trail.
// Hard stop: the farther stop, long Math.Min(lowestAcceptLow - 1 tick, rail - StopRailAtrLong x ATR), short Math.Max(highestAcceptHigh + 1 tick, rail + StopRailAtrShort x ATR); rail = the event rail on the acceptance bar; widened to the cost floor.
// Target: none in the primary cell; the NextRail / Sigma2Rail price frozen at the arm, strictly beyond the entry by at least 1 tick, else no-target.
// Time exit: TimeStopBarsLong / TimeStopBarsShort (41) signal bars (GxConfig.TimeStopBars on Data1, TimeStopMinutes = bars x signal minutes when ds > 1); flat by 15:55 ET (GX FlatBy, early-close aware), no overnight hold.
// Invalidation: a close back through rail -/+ delta on the signal stream (GxInvalidate, reason INVALIDATION); skipped while the rail is NaN or there is no fit.
//
// ## 14. Regimes
// Suitable: RTH, trending detrended profile (sigmaAtr <= 4).
// Unsuitable: ETH, the 09:30-09:45 ET block, after 15:30 ET, roll-window days, tier-1 blackouts.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "PS").
// Engines enabled: M-DVP (DvpConfig.enabled, lattice on), PRICEACTION (EX-05 pivots on stream ds), M-EVENT (tier-1 blackout), GX.
// Engine settings enabled: set in code. RollDetection = Table (the CME roll-date table from the Data1 profile, contract years 2000-2035, RollTableFromProfile; Off on a non-futures symbol). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders from a closed bar; DVP reads are the as-of t-1 fit; HTF streams only through closed bars (newSignalBar).
// Repaint: Not applicable.
// Survivorship: Not applicable
// Rolls: RollDetection Table; no entry on a roll-window day (IsRollWindow(tradingDayKey(Bars.Time[0])), G0-c).
// Data quality: Not yet verified on a chart.
// Other: dvpRails(ds) is called once per closed signal bar and its pooled LevelRefs are copied; ControlArm ShiftLevels / FlatProfile are offline-only (an Error and no trades if selected).
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core and the registered sweep axes (EventRail, AcceptN, ExitMode). The sweep stays in the catalogue.
//
// Input: Side
// Purpose: direction filter (spec 07 section 8.1).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: the three enum values.
// Effect: a switched-off side logs SKIP side-off and logSignal(taken = false).
// Interactions: MT-07 / KD-05 are long-only in code (allowShort false), whatever this input says.
// Fixed or research-tuned: fixed
//
// Input: EventRail
// Purpose: the event rail the trigger and acceptance are measured on.
// Default: VahVal
// Units: enum EPs25EventRail { VahVal, Poc }
// Range: the two enum values.
// Effect: VahVal = the DvpVah rail for longs and the DvpVal rail for shorts; Poc = the DvpPoc rail for both sides.
// Interactions: the stop rail, the invalidation rail and the KD-09 query price are this rail.
// Fixed or research-tuned: research-tuned (sweep axis)
//
// Input: AcceptN
// Purpose: further closes after the trigger close (countTrigger = true).
// Default: 2
// Units: closes on the signal stream
// Range: 1 to 6 (dvpAccepted throws outside 1..6), at least 2 when ds > 1; registered sweep {2, 3, 5}.
// Effect: acceptance completes on the AcceptN-th further close beyond its own rail; an invalid value logs Error and the run takes no trades.
// Interactions: the stop uses the lowest low (long) / highest high (short) of the trigger bar through the N-th acceptance bar.
// Fixed or research-tuned: research-tuned (sweep axis)
//
// Input: ExitMode
// Purpose: the exit cell.
// Default: TrailEx05
// Units: enum EPs25Exit { TrailEx05, NextRail, Sigma2Rail }
// Range: the three enum values.
// Effect: TrailEx05 = EX-05 trail + time stop, no target; NextRail = 50% at the next rail strictly beyond the entry, runner trailed by EX-05; Sigma2Rail = one limit at the -/+2 sigma rail.
// Interactions: SingleLotMode applies to the NextRail partial only; MT-07 pins Sigma2Rail in code (exitMode()).
// Fixed or research-tuned: research-tuned (sweep axis)
//
// Input: AttemptScope
// Purpose: attempt scope (spec 07 section 4 step 9, locked 2026-12-26).
// Default: PerSetup
// Units: enum EAttemptScope { PerSetup, PerSession }
// Range: the two enum values.
// Effect: PerSetup = one attempt per setup (side, rail kind, trigger bar time), not reset by a new day; PerSession = one attempt per trading day for both sides, later setups log attempt-used.
// Interactions: an attempt is spent when its entry is armed (it then fills, expires or is cancelled).
// Fixed or research-tuned: fixed
//
// Input: DeltaAtrLong, DeltaAtrShort
// Purpose: the invalidation buffer delta (spec 07 section 5; DV-1.4).
// Default: 0.10 / 0.10
// Units: multiples of ATR (dvpSnapshot(ds).atr), not percentages
// Range: 0 or more.
// Effect: a long is invalidated on a signal close below rail - DeltaAtrLong x ATR (short: above rail + DeltaAtrShort x ATR).
// Interactions: the DV-8.2 trigger buffer inside the engine stays the fixed 0.10 ATR (DvpAccept.Delta).
// Fixed or research-tuned: fixed
//
// Input: StopRailAtrLong, StopRailAtrShort
// Purpose: the rail-based stop distance of the farther stop.
// Default: 0.5 / 0.5
// Units: multiples of ATR, not percentages
// Range: 0 or more.
// Effect: long stop = Math.Min(lowestAcceptLow - 1 tick, rail - StopRailAtrLong x ATR); short stop = Math.Max(highestAcceptHigh + 1 tick, rail + StopRailAtrShort x ATR).
// Interactions: widened to the cost floor; the sizer measures risk on the widened stop.
// Fixed or research-tuned: fixed
//
// Input: MaxSigmaAtr
// Purpose: the sigmaAtr filter (catalogue PS-25).
// Default: 4
// Units: sigma / ATR
// Range: greater than 0.
// Effect: a setup is skipped (sigma-atr) when dvpSnapshot(ds).sigmaAtr > MaxSigmaAtr.
// Interactions: none.
// Fixed or research-tuned: fixed
//
// Input: EntryValidBars
// Purpose: the life of the entry stop.
// Default: 2
// Units: signal-stream bars
// Range: 1 or more.
// Effect: the stop is re-sent every closed Data1 bar until EntryValidBars new signal bars have closed after the arm, then it expires (expired).
// Interactions: AttemptScope (an expired entry spends its attempt).
// Fixed or research-tuned: fixed
//
// Input: TimeStopBarsLong, TimeStopBarsShort
// Purpose: the time stop.
// Default: 41 / 41
// Units: signal-stream bars
// Range: 0 or more (0 = off).
// Effect: GxConfig.TimeStopBars on Data1 (ds = 1), or TimeStopMinutes = bars x signal-bar minutes when ds > 1 (615 minutes for MT-07 / KD-05).
// Interactions: the 15:55 ET flat-by exits earlier when it comes first.
// Fixed or research-tuned: fixed
//
// Input: Kd09Arm
// Purpose: the KD-09 family-count gate arm (spec 08).
// Default: Off
// Units: enum EKd09Arm { Off, FamGe3, FamLe1, VetoOnly }
// Range: the four enum values.
// Effect: Off journals the gate and never blocks; FamGe3 passes fam >= 3 and not vetoed; FamLe1 passes fam <= 1; VetoOnly passes unless the 0.3-1.0 ATR disagreement veto fires. A not-evaluable gate blocks every arm except Off.
// Interactions: evaluated once on the acceptance bar on the event rail; tolerances are the constants in _Kd09Gate.
// Fixed or research-tuned: fixed (ablation)
//
// Input: SingleLotMode
// Purpose: the 1-lot rule of the NextRail partial.
// Default: ExitAtT1
// Units: enum ESingleLotMode (GX)
// Range: ExitAtT1, RunnerOnly.
// Effect: with q = 1 in the NextRail cell, ExitAtT1 exits the lot at T1; RunnerOnly has no T1 and trails from the entry.
// Interactions: only the NextRail cell.
// Fixed or research-tuned: fixed
//
// Input: NewsExitMinutes
// Purpose: the pre-release exit before a tier-1 release (Prog 7.6).
// Default: 0 (off)
// Units: minutes
// Range: 0 to 120.
// Effect: GX exits at the last bar before release - N; new entries are blocked in that window (news).
// Interactions: the tier-1 EventBlackout -2/+10 minutes always blocks new entries.
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: no new entry in the last N minutes before the date-aware flat-by cutoff (15:55 ET: no new entries after 15:30).
// Default: 25 minutes (owner 2026-11-22 22:50 CT).
// Units: minutes
// Range: 0 or more. 0 disables the window (the flat-by cutoff itself still blocks). A negative value acts as 0.
// Effect: a setup is skipped (cutoff) and no entry order is sent when its fill bar would end at or after the cutoff minus N minutes. An early close moves it.
// Interactions: the flat-by cutoff (FlatBy, early-close aware).
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview §7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset.
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1.
// Effect: sets the entry size. ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT MinOfProposed); a 1-lot q in the NextRail cell follows SingleLotMode.
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// Input: ControlArm
// Purpose: the controls of spec 07 section 10.
// Default: None
// Units: enum EControlArm { None, RandomTime, ShiftLevels, FlatProfile, Fixed1 }
// Range: the five enum values.
// Effect: RandomTime replaces the acceptance by the base random-entry control (side = close vs the POC rail); Fixed1 runs the degree-1 twin (EDvpDegMode.Fixed1, report-only); ShiftLevels and FlatProfile are offline-only and log an Error with no trades.
// Interactions: none of the arms changes the exits or the sizer.
// Fixed or research-tuned: fixed
//
// Input: AcceptancePolicy
// Purpose: the offline evaluator setting (section 18).
// Default: CatalogueDefault
// Units: enum EAcceptancePolicy { CatalogueDefault, BigWinnerTrend }
// Range: the two enum values.
// Effect: written to the CFG line only; it does not change trading.
// Interactions: none.
// Fixed or research-tuned: fixed
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-11-15 (rebuilt to spec 07 Rev 1.2 on 2026-12-26). No result for this file has been read.
// catalogue-default: judge this file by its catalogue kill (spec 07 section 11), catalogue section 2.3 and the A2 generic kill. The stricter stated rule decides. This header does not change the catalogue.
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
// Uncertainty: no run yet; the holdout still sealed.
// No automatic retune. No autonomous live trading. A later parameter change is a new set, written offline.
//
// ## 21. Log diagnostics
// journalArm name: PS25LE / PS25SE when an entry is armed.
// logSignal tag: PS25
// Skip / flatten lines: PS-25 CFG / SETUP / ACCEPT / ARM / TRAIL / EXIT, KD-09 GATE, and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together, also rename the internal _Ps25Rules, _Ps25Attempts, _Kd09Gate, EKd09GateArm and EPs25PivotLabel.
// Market tag: futures-only
// The pure rules (_Ps25Rules, _Ps25Attempts, _Kd09Gate) compile off-MC under PS25_OFFMC for tests/Ps25Tests; the strategy class is behind #if !PS25_OFFMC.
// MT-07 (_MT_07_HtfDetrendedRail) and KD-05 (_KD_05_HTFDetrendedRail) derive from this class; they need native re-validation after the rebuild.
// IOG is disabled.


using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>PS-25 rules that do not touch MultiCharts (spec 07 sections 4, 5, 5a, 7). tests/Ps25Tests compiles this file with PS25_OFFMC.</summary>
	internal static class _Ps25Rules
	{
		/// <summary>dvpAccepted accepts N in 1..6 (DvpAccept.MaxN).</summary>
		public const int MaxAcceptN = 6;

		/// <summary>Spec 07 section 4 step 5: AcceptN in 1..6, and at least 2 when the signal stream is an HTF stream (dvpHtfAccepted needs N &gt;= 2). Null = valid.</summary>
		public static string AcceptNProblem(int n, int ds)
		{
			if (n < 1 || n > MaxAcceptN) return "AcceptN(" + n.ToString(CultureInfo.InvariantCulture) + ") must be 1.." + MaxAcceptN.ToString(CultureInfo.InvariantCulture);
			if (ds > 1 && n < 2) return "AcceptN(" + n.ToString(CultureInfo.InvariantCulture) + ") must be at least 2 on the HTF signal stream Data" + ds.ToString(CultureInfo.InvariantCulture);
			return null;
		}

		/// <summary>Section 4 step 7 / 5a: buy stop 1 tick above the N-th acceptance bar's high; sell stop 1 tick below its low.</summary>
		public static double EntryPrice(int side, double acceptHigh, double acceptLow, double tick) { return side > 0 ? acceptHigh + tick : acceptLow - tick; }

		/// <summary>Section 5 / 5a farther stop (locked 2026-12-26): long Math.Min(lowestAcceptLow - 1 tick, rail - k x ATR),
		/// short Math.Max(highestAcceptHigh + 1 tick, rail + k x ATR); rail = the event rail on the acceptance bar.</summary>
		public static double FartherStop(int side, double acceptExtreme, double rail, double stopRailAtr, double atr, double tick)
		{
			return side > 0 ? Math.Min(acceptExtreme - tick, rail - stopRailAtr * atr) : Math.Max(acceptExtreme + tick, rail + stopRailAtr * atr);
		}

		/// <summary>GX spec rev 1.4 §4.14.4 step 4: the stop is at least 1 tick beyond the planned entry (else stop-beyond-entry); tick-relative tolerance 1e-6 x tick.</summary>
		public static bool StopOk(int side, double entry, double stop, double tick)
		{
			if (double.IsNaN(stop)) return false;
			double tol = 1e-6 * tick;   // GX spec rev 1.4 §4.14.4 item 4: tick-relative, exact on grid prices for any tick size
			return side > 0 ? stop <= entry - tick + tol : side < 0 && stop >= entry + tick - tol;
		}

		/// <summary>The stop widened away from the planned entry to the cost floor (the GX ExitSession.Widen rule); a floor of 0 leaves it unchanged.</summary>
		public static double Widen(double entry, double stop, double floorDistance)
		{
			double use = Math.Max(Math.Abs(entry - stop), floorDistance > 0 ? floorDistance : 0);
			return stop < entry ? entry - use : entry + use;
		}

		/// <summary>Section 5 (B6): a target is usable only when it is strictly beyond the entry in the trade direction by at least minDistance (1 tick).</summary>
		public static bool TargetBeyondEntry(int side, double entry, double target, double minDistance)
		{
			if (double.IsNaN(target) || double.IsInfinity(target)) return false;
			double d = side * (target - entry);
			return d > 0 && d >= minDistance;
		}

		/// <summary>Section 3 / 5 NextRail: the rail with the smallest side x (price - entry) among the candidates strictly beyond the entry by at least
		/// minDistance (rev 1.2 wording). NaN when none (the setup then skips no-target).</summary>
		public static double NextRailTarget(int side, double entry, IList<double> railPrices, double minDistance)
		{
			double best = double.NaN, bestD = double.PositiveInfinity;
			if (railPrices == null) return best;
			for (int i = 0; i < railPrices.Count; i++)
			{
				double p = railPrices[i];
				if (!TargetBeyondEntry(side, entry, p, minDistance)) continue;
				double d = side * (p - entry);
				if (d < bestD) { bestD = d; best = p; }
			}
			return best;
		}

		/// <summary>Section 5 invalidation: long close &lt; rail - delta, short close &gt; rail + delta. A NaN rail or delta holds the position (false).</summary>
		public static bool Invalidated(int side, double close, double rail, double delta)
		{
			if (double.IsNaN(rail) || double.IsNaN(delta) || double.IsNaN(close)) return false;
			return side > 0 ? close < rail - delta : close > rail + delta;
		}

		/// <summary>Section 7 (locked 2026-12-26): the shared 09:30-09:45 ET block. A bar closing at or after 09:30 and before 09:45 ET arms no entry
		/// (its stop could fill inside the block); the 09:45 close may arm (the stop rests from 09:45).</summary>
		public static bool InOpeningBlock(TimeSpan etClose)
		{
			int m = (int)etClose.TotalMinutes;
			return m >= 9 * 60 + 30 && m < 9 * 60 + 45;
		}

		/// <summary>Section 5 time stop on the signal stream: GX bars on Data1 (ds = 1), or minutes = bars x signal-bar minutes when ds &gt; 1.</summary>
		public static void TimeStop(int ds, int bars, int sigMinutes, out int gxBars, out int gxMinutes)
		{
			int b = bars > 0 ? bars : 0;
			gxBars = ds == 1 ? b : 0;
			gxMinutes = ds == 1 ? 0 : b * (sigMinutes > 0 ? sigMinutes : 1);
		}

		/// <summary>EX-05 (PS-02 wiring): a new confirmed pivot moves the trail when it is a low labelled HL (long) or a high labelled LH (short)
		/// and its extreme is after the fill bar.</summary>
		public static bool Ex05Pivot(int side, bool isLowPivot, EPs25PivotLabel label, DateTime extremeTime, DateTime fillBarTime)
		{
			bool kind = side > 0 ? isLowPivot && label == EPs25PivotLabel.HL : !isLowPivot && label == EPs25PivotLabel.LH;
			return kind && extremeTime > fillBarTime;
		}

		/// <summary>EX-05 host level handed to GX: the raw pivot price (GX BarExtreme subtracts / adds the tick itself; no second tick here).
		/// Returns the trail pair (low, high) for the side: long (pivot, +inf), short (-inf, pivot).</summary>
		public static void Ex05Level(int side, double pivot, out double trailLow, out double trailHigh)
		{
			if (side > 0) { trailLow = pivot; trailHigh = double.PositiveInfinity; }
			else { trailHigh = pivot; trailLow = double.NegativeInfinity; }
		}

		/// <summary>GX 50% scale-out quantity (GX T1Qty) in the NextRail cell: floor(q / 2); q = 1 exits 1 at T1 with ExitAtT1, none with RunnerOnly.</summary>
		public static int T1Quantity(int q, bool exitAtT1) { return q < 1 ? 0 : q == 1 ? (exitAtT1 ? 1 : 0) : q / 2; }

		public static string Num(double v)
		{
			if (double.IsNaN(v)) return "NaN";
			if (double.IsPositiveInfinity(v)) return "+inf";
			if (double.IsNegativeInfinity(v)) return "-inf";
			return v.ToString("0.#####", CultureInfo.InvariantCulture);
		}
	}

	/// <summary>Spec 07 section 4 step 9 (locked 2026-12-26): the attempt scope. PerSetup = one attempt per setup record keyed by
	/// (side, event-rail kind, trigger bar time on stream ds), never reset by a new day; PerSession = one attempt per trading day for both sides.
	/// An attempt is spent when its entry is armed (the entry then fills, expires after EntryValidBars, or is cancelled).</summary>
	internal sealed class _Ps25Attempts
	{
		private readonly HashSet<string> m_spent = new HashSet<string>(StringComparer.Ordinal);
		private DateTime m_session = DateTime.MinValue;
		private bool m_sessionUsed;

		public static string Key(int side, int railKind, DateTime triggerTime)
		{
			return (side > 0 ? "L" : "S") + ":" + railKind.ToString(CultureInfo.InvariantCulture) + ":" + triggerTime.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
		}

		public void Reset() { m_spent.Clear(); m_session = DateTime.MinValue; m_sessionUsed = false; }

		private void roll(DateTime session) { if (session != m_session) { m_session = session; m_sessionUsed = false; } }

		/// <summary>Null when the setup may be armed; otherwise the attempt-used detail.</summary>
		public string Blocked(bool perSession, int side, int railKind, DateTime triggerTime, DateTime session)
		{
			roll(session);
			if (perSession) return m_sessionUsed ? "PerSession: the attempt of trading day " + session.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " is used" : null;
			return m_spent.Contains(Key(side, railKind, triggerTime)) ? "PerSetup: the setup " + Key(side, railKind, triggerTime) + " is spent" : null;
		}

		public void Spend(int side, int railKind, DateTime triggerTime, DateTime session)
		{
			roll(session);
			m_sessionUsed = true;
			m_spent.Add(Key(side, railKind, triggerTime));
		}

		public int SpentSetups { get { return m_spent.Count; } }
	}

	/// <summary>The PriceAction pivot label EX-05 reads, mapped by the host from EPivotLabel (keeps _Ps25Rules MC- and engine-free).</summary>
	internal enum EPs25PivotLabel { Other, HL, LH }

	/// <summary>The KD-09 arm the MC-free gate evaluates (the host maps its nested EKd09Arm input one to one).</summary>
	internal enum EKd09GateArm { Off, FamGe3, FamLe1, VetoOnly }

	/// <summary>The KD-09 decision on one accepted event rail (journaled whether or not the arm blocks).</summary>
	internal struct Kd09Decision
	{
		public bool Evaluable;
		public int FamEngine, NRanges, Fam, VetoRanges;
		public bool Veto;
	}

	/// <summary>KD-09 family-count confluence gate (spec 08 Rev 1.2, locked 2026-12-26): a host-integrated, MC-free rule evaluated once on the
	/// host's accepted event rail. It places no orders and has no direction.</summary>
	internal static class _Kd09Gate
	{
		internal const double Kd09TolAtr = 0.3;          // family-count tolerance (rev 3.1; no confTol sweep)
		internal const int Kd09MinRanges = 2;            // the lattice counts as a family only with >= 2 distinct ranges (in-module)
		internal const double Kd09DisagreeMaxAtr = 1.0;  // outer edge of the disagreement band, inclusive (locked 2026-12-26)

		/// <summary>Range id from a DvpFib tag (DvpLattice.Tag: ...DvpFib{f:+0.000}R{j}, j = range + 1): returns j - 1, or -1 when the tag has no R{j} suffix.</summary>
		public static int RangeFromTag(string tag)
		{
			if (string.IsNullOrEmpty(tag)) return -1;
			int i = tag.Length - 1;
			while (i >= 0 && tag[i] >= '0' && tag[i] <= '9') i--;
			if (i == tag.Length - 1 || i < 0 || tag[i] != 'R') return -1;
			int j;
			if (!int.TryParse(tag.Substring(i + 1), NumberStyles.None, CultureInfo.InvariantCulture, out j) || j < 1) return -1;
			return j - 1;
		}

		/// <summary>Spec 08 section 4 rules 1-4. hasFit = dvpSnapshot(ds) was not null; atr = dvpSnapshot(ds).atr; railPrice = the event rail P;
		/// famEngine / nRanges = dvpFamiliesAt(ds, P, Kd09TolAtr); fibPrices / fibRanges = the copied DvpFib levels and their parsed range ids.</summary>
		public static Kd09Decision Evaluate(bool hasFit, double atr, double railPrice, int famEngine, int nRanges, IList<double> fibPrices, IList<int> fibRanges)
		{
			var d = new Kd09Decision { FamEngine = famEngine, NRanges = nRanges };
			// Rule 1: not evaluable without a fit, with ATR <= 0, a NaN price, or famEngine == 0 (the event rail itself is always within tolerance of the manifold family).
			d.Evaluable = hasFit && atr > 0 && !double.IsNaN(railPrice) && !double.IsInfinity(railPrice) && famEngine > 0;
			if (!d.Evaluable) { d.Fam = 0; return d; }
			// Rule 2: the engine counts the lattice with >= 1 range; the module drops it when 0 < nRanges < Kd09MinRanges.
			d.Fam = nRanges > 0 && nRanges < Kd09MinRanges ? famEngine - 1 : famEngine;
			// Rule 4: lattice levels with 0.3 x ATR < d <= 1.0 x ATR from the event rail only, from >= 2 distinct ranges.
			d.VetoRanges = VetoRanges(atr, railPrice, fibPrices, fibRanges);
			d.Veto = d.VetoRanges >= Kd09MinRanges;
			return d;
		}

		/// <summary>Distinct lattice ranges with a level in the disagreement band 0.3 x ATR &lt; |L - P| &lt;= 1.0 x ATR (inner edge exclusive, outer inclusive).</summary>
		public static int VetoRanges(double atr, double railPrice, IList<double> fibPrices, IList<int> fibRanges)
		{
			if (!(atr > 0) || fibPrices == null || fibRanges == null) return 0;
			double inner = Kd09TolAtr * atr, outer = Kd09DisagreeMaxAtr * atr;
			var seen = new List<int>();
			int n = Math.Min(fibPrices.Count, fibRanges.Count);
			for (int i = 0; i < n; i++)
			{
				double l = fibPrices[i]; int r = fibRanges[i];
				if (double.IsNaN(l) || r < 0) continue;
				double dist = Math.Abs(l - railPrice);
				if (dist > inner && dist <= outer && !seen.Contains(r)) seen.Add(r);
			}
			return seen.Count;
		}

		/// <summary>Spec 08 section 4 rule 6: Off never blocks; every other arm blocks a not-evaluable gate.</summary>
		public static bool Passes(EKd09GateArm arm, Kd09Decision d)
		{
			switch (arm)
			{
				case EKd09GateArm.Off: return true;
				case EKd09GateArm.FamGe3: return d.Evaluable && d.Fam >= 3 && !d.Veto;
				case EKd09GateArm.FamLe1: return d.Evaluable && d.Fam <= 1;
				case EKd09GateArm.VetoOnly: return d.Evaluable && !d.Veto;
				default: return true;
			}
		}

		/// <summary>The KD-09 GATE journal fields (spec 08 section 9), without the host prefix.</summary>
		public static string Text(EKd09GateArm arm, Kd09Decision d, double atr)
		{
			return "arm(" + arm + ") famEngine(" + d.FamEngine.ToString(CultureInfo.InvariantCulture) + ") nRanges(" + d.NRanges.ToString(CultureInfo.InvariantCulture) + ") fam(" + d.Fam.ToString(CultureInfo.InvariantCulture)
				+ ") veto(" + (d.Veto ? 1 : 0) + ") vetoRanges(" + d.VetoRanges.ToString(CultureInfo.InvariantCulture) + ") evaluable(" + (d.Evaluable ? 1 : 0) + ") pass(" + (Passes(arm, d) ? 1 : 0)
				+ ") tolAtr(" + _Ps25Rules.Num(Kd09TolAtr) + ") atr(" + _Ps25Rules.Num(atr) + ")";
		}
	}
}

#if !PS25_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _PS_25_AcceptBeyondRail : _VolumeProfileFuturesBase
	{
		// Spec 07 section 8.1 / spec 08 section 8: typed nested enums; ESingleLotMode is the shared top-level GX enum (reused, not redeclared).
		public enum ESide { Both, LongOnly, ShortOnly }
		public enum EPs25EventRail { VahVal, Poc }                 // default VahVal
		public enum EPs25Exit { TrailEx05, NextRail, Sigma2Rail }   // default TrailEx05
		public enum EAttemptScope { PerSetup, PerSession }         // default PerSetup (locked, Ettienne 2026-12-26)
		public enum EKd09Arm { Off, FamGe3, FamLe1, VetoOnly }     // default Off (locked, Ettienne 2026-12-26)
		public enum EControlArm { None, RandomTime, ShiftLevels, FlatProfile, Fixed1 }
		public enum EAcceptancePolicy { CatalogueDefault, BigWinnerTrend }

		private const string ID = "PS-25";
		private const string RulesVersion = "spec07-rev1.2+spec08-rev1.2";

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public ESide Side { get; set; }
		[Input] public EPs25EventRail EventRail { get; set; }
		[Input] public int AcceptN { get; set; }
		[Input] public EPs25Exit ExitMode { get; set; }
		[Input] public EAttemptScope AttemptScope { get; set; }
		[Input] public double DeltaAtrLong { get; set; }
		[Input] public double DeltaAtrShort { get; set; }
		[Input] public double StopRailAtrLong { get; set; }
		[Input] public double StopRailAtrShort { get; set; }
		[Input] public double MaxSigmaAtr { get; set; }
		[Input] public int EntryValidBars { get; set; }
		[Input] public int TimeStopBarsLong { get; set; }
		[Input] public int TimeStopBarsShort { get; set; }
		[Input] public EKd09Arm Kd09Arm { get; set; }
		[Input] public ESingleLotMode SingleLotMode { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }
		[Input] public EControlArm ControlArm { get; set; }
		[Input] public EAcceptancePolicy AcceptancePolicy { get; set; }

		public _PS_25_AcceptBeyondRail(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Side = ESide.Both; EventRail = EPs25EventRail.VahVal; AcceptN = 2; ExitMode = EPs25Exit.TrailEx05; AttemptScope = EAttemptScope.PerSetup;
			DeltaAtrLong = 0.10; DeltaAtrShort = 0.10;
			StopRailAtrLong = 0.5; StopRailAtrShort = 0.5;
			MaxSigmaAtr = 4; EntryValidBars = 2;
			TimeStopBarsLong = 41; TimeStopBarsShort = 41;
			Kd09Arm = EKd09Arm.Off; SingleLotMode = ESingleLotMode.ExitAtT1; NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
			ControlArm = EControlArm.None; AcceptancePolicy = EAcceptancePolicy.CatalogueDefault;
		}

		protected override string PortfolioFamily { get { return "PS"; } }

		// ---- derived-class hooks (spec 07 section 3a; MT-07 overrides them, KD-05 inherits MT-07) ----

		/// <summary>The stream the PS-25 rule reads: 1 = Data1 (PS-25). A derived file returns its native-timeframe stream (MT-07: Data2 15m).</summary>
		protected virtual int signalDs() { return 1; }
		/// <summary>Called on every closed Data1 bar after the engines have stepped (MT-07: its 60m HTF acceptance count).</summary>
		protected virtual void htfStep() { }
		/// <summary>The HTF acceptance state for the side (MT-07: long-only 60m acceptance). True in PS-25.</summary>
		protected virtual bool htfAccepted(int dir) { return true; }
		/// <summary>Null when the target may be used; otherwise the skip reason (MT-07: the target must lie inside the 60m next-rail distance; shorts blocked).</summary>
		protected virtual string targetBlock(int dir, double target) { return null; }
		/// <summary>False keeps a derived file long-only in code whatever the saved Side input says (MT-07 / KD-05); shorts then skip with side-off.</summary>
		protected virtual bool allowShort() { return true; }
		/// <summary>The exit cell; MT-07 pins Sigma2Rail in code (a saved chart input would override a constructor default).</summary>
		protected virtual EPs25Exit exitMode() { return ExitMode; }

		private IOrderPriced m_le, m_se;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_invalid, m_cfgLogged, m_floorResolved, m_freshSignal, m_armedThisBar;
		private int m_floorTicks;
		private readonly _Ps25Attempts m_attempts = new _Ps25Attempts();
		private DateTime m_sigTime = DateTime.MinValue, m_cutoffLogDay = DateTime.MinValue;

		// Rails copied from the single dvpRails(ds) call of the closed signal bar (the list and its LevelRefs are pooled).
		private readonly List<double> m_tgtPrices = new List<double>(), m_fibPrices = new List<double>();
		private readonly List<int> m_fibRanges = new List<int>();

		// Pending entry (spec 07 section 4 step 7).
		private bool m_pending;
		private int m_pSide, m_pValidLeft;
		private ELevelKind m_pKind;
		private double m_pEntry, m_pStop, m_pWidened, m_pTarget, m_pSigLo, m_pSigHi;

		// Trade state.
		private bool m_inTrade, m_t1Logged;
		private int m_side, m_tradeQty, m_timeStop;
		private ELevelKind m_tradeKind;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR, m_trailLevel = double.NaN, m_lastStopLogged = double.NaN;
		private DateTime m_fillTime = DateTime.MinValue;
		private string m_trailBasis = "";

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			GxOrderPrefix = "PS25"; createGxOrders();
			DvpConfig.enabled = true;                 // M-DVP; engine settings stay protected DvpConfig fields (m-dvp DV-0.2), lattice on (useFib default)
			PriceActionConfig.enabled = true;         // EX-05 trail; dataStream = signalDs() in StartCalc
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6
			m_le = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "PS25LE", EOrderAction.Buy));
			m_se = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "PS25SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			int ds = signalDs();
			DvpConfig.enabled = true;
			DvpConfig.degMode = ControlArm == EControlArm.Fixed1 ? EDvpDegMode.Fixed1 : EDvpDegMode.SelfCalibrate;   // spec 07 section 10: the degree-1 twin is report-only
			PriceActionConfig.enabled = true;
			PriceActionConfig.dataStream = ds;   // spec 07 B1: EX-05 pivots come from the signal stream (MT-07: the 15m Data2)
			ControlMode = ControlArm == EControlArm.RandomTime ? EControlMode.RandomEntry : EControlMode.None;
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			var bad = new List<string>();
			string an = _Ps25Rules.AcceptNProblem(AcceptN, ds); if (an != null) bad.Add(an);
			if (ControlArm == EControlArm.ShiftLevels || ControlArm == EControlArm.FlatProfile) bad.Add("ControlArm(" + ControlArm + ") is an offline-only control (spec 07 section 10); run it outside MultiCharts");
			if (!(MaxSigmaAtr > 0)) bad.Add("MaxSigmaAtr(" + _Ps25Rules.Num(MaxSigmaAtr) + ") must be > 0");
			if (EntryValidBars < 1) bad.Add("EntryValidBars(" + EntryValidBars + ") must be >= 1");
			if (!(DeltaAtrLong >= 0) || !(DeltaAtrShort >= 0)) bad.Add("DeltaAtrLong / DeltaAtrShort must be >= 0");
			if (!(StopRailAtrLong >= 0) || !(StopRailAtrShort >= 0)) bad.Add("StopRailAtrLong / StopRailAtrShort must be >= 0");
			if (TimeStopBarsLong < 0 || TimeStopBarsShort < 0) bad.Add("TimeStopBarsLong / TimeStopBarsShort must be >= 0");
			if (NewsExitMinutes < 0 || NewsExitMinutes > 120) bad.Add("NewsExitMinutes(" + NewsExitMinutes + ") must be 0..120");
			if (bad.Count > 0)
			{
				m_invalid = true;
				trace(ETraceLevel.Error, ID + " Error: invalid inputs, no trades this run: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_invalid = false; m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false; m_freshSignal = false; m_armedThisBar = false;
			m_sigTime = DateTime.MinValue; m_cutoffLogDay = DateTime.MinValue;
			m_attempts.Reset();
			m_tgtPrices.Clear(); m_fibPrices.Clear(); m_fibRanges.Clear();
			m_pending = false; m_pSide = 0; m_pValidLeft = 0;
			resetTrade();
		}

		private void resetTrade()
		{
			m_inTrade = false; m_t1Logged = false; m_side = 0; m_tradeQty = 0;
			m_fill = 0; m_mfe = 0; m_mae = 0; m_oneR = 0; m_fillTime = DateTime.MinValue;
			m_trailLevel = double.NaN; m_lastStopLogged = double.NaN; m_trailBasis = "";
			GxInvalidate = false; GxTrailLow = double.NaN; GxTrailHigh = double.NaN;
		}

		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();
			htfStep();   // Coder 2026-11-22: MT-07's HTF acceptance count, after the engines have stepped this bar
			// Spec 07 B1: every DVP read, the ATR, PRICEACTION, the GX bar minutes and the time stop use the signal stream ds (PS-25 Data1, MT-07 Data2).
			int ds = signalDs();
			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos);
			if (pos != 0)
			{
				double hi = Bars.High[0], lo = Bars.Low[0];
				if (m_side > 0) { m_mfe = Math.Max(m_mfe, hi - m_fill); m_mae = Math.Max(m_mae, m_fill - lo); }
				else { m_mfe = Math.Max(m_mfe, m_fill - lo); m_mae = Math.Max(m_mae, hi - m_fill); }
			}
			m_freshSignal = false; m_armedThisBar = false;
			signalBar(ds);   // once per new closed signal bar: in-position invalidation / EX-05, or the pending entry's expiry
			GxMinutesToNews = minutesToNews();
			exitBar();
			if (pos != 0) { afterExitBar(); return; }
			if (m_inTrade) onFlat();
			if (m_invalid) return;
			if (m_freshSignal && !m_pending) evaluateSetup(ds);
			if (m_pending && !m_armedThisBar) resend(ds);
		}

		/// <summary>Runs the signal-bar steps once per new closed signal bar (every closed Data1 bar when ds = 1).</summary>
		private void signalBar(int ds)
		{
			if (ds > 1 && !newSignalBar(ds)) return;
			m_freshSignal = true;
			if (m_inTrade) { manage(ds); return; }
			if (m_pending && --m_pValidLeft <= 0)
			{
				m_pending = false;
				logSkip("expired", "side(" + m_pSide + ") entry(" + _Ps25Rules.Num(m_pEntry) + ") not filled within EntryValidBars(" + EntryValidBars + ") signal bars");
			}
		}

		// ---- entry (spec 07 sections 4 and 5a; spec 08 section 4) ----

		private void evaluateSetup(int ds)
		{
			DvpSnapshot s = dvpSnapshot(ds);
			if (s == null) { logSkip("no-fit", "Data" + ds + " has no DVP fit (warm-up, engine off or a skipped roll window)"); return; }
			if (!dvpTradeable(ds)) { logSkip(ds > 1 && !s.warming ? "p2" : "warming", "dvpTradeable(" + ds + ") false"); return; }
			DateTime day = tradingDayKey(Bars.Time[0]);
			if (IsRollWindow(day)) { logSkip("roll-window", "trading day " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " is a roll-window day (G0-c)"); return; }
			if (!(s.sigmaAtr <= MaxSigmaAtr)) { logSkip("sigma-atr", "sigmaAtr(" + _Ps25Rules.Num(s.sigmaAtr) + ") > MaxSigmaAtr(" + _Ps25Rules.Num(MaxSigmaAtr) + ")"); return; }
			double atr = s.atr;
			if (!(atr > 0)) { logSkip("no-fit", "Data" + ds + " DVP ATR(" + _Ps25Rules.Num(atr) + ") not positive"); return; }
			IReadOnlyList<LevelRef> rails = dvpRails(ds);   // once per closed signal bar (spec 07 gap 12); the needed values are copied below
			copyRails(rails);
			double h0, l0, c0; sigBar(ds, 0, out h0, out l0, out c0);
			if (ControlMode == EControlMode.RandomEntry)
			{
				if (!controlRandomEntry()) return;
				LevelRef poc = findRail(rails, ELevelKind.DvpPoc);
				if (poc == null) return;
				int rs = c0 >= poc.price ? +1 : -1;
				LevelRef rr = eventRail(rails, rs);
				if (rr != null) onAccepted(ds, rs, rr.kind, rr.price, s, day, 0, true);
				return;
			}
			for (int k = 0; k < 2; k++)
			{
				int side = k == 0 ? +1 : -1;
				LevelRef rl = eventRail(rails, side);
				if (rl == null) continue;
				if (dvpTriggered(ds, rl, side))
				{
					if (journalOn()) trace(ETraceLevel.Journal, ID + " SETUP side(" + side + ") railKind(" + rl.kind + ") rail(" + _Ps25Rules.Num(rl.price) + ") z(" + _Ps25Rules.Num(dvpZ(ds, rl.price)) + ") deg(" + s.deg + ") sigmaAtr(" + _Ps25Rules.Num(s.sigmaAtr)
						+ ") triggerTime(" + sigTime(ds, 0).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ")");
				}
				else if (s.degChanged && side * (c0 - rl.price) > DvpAccept.Delta * atr) logSkip("degChange", "side(" + side + ") rail(" + rl.kind + ") degree-change bar suppresses the trigger");
				if (!dvpAccepted(ds, rl, side, AcceptN, true, 0.0)) continue;
				onAccepted(ds, side, rl.kind, rl.price, s, day, AcceptN, false);
				return;   // one accepted setup per signal bar (the two event rails cannot both accept on one close)
			}
		}

		private void onAccepted(int ds, int side, ELevelKind kind, double rail, DvpSnapshot s, DateTime day, int n, bool random)
		{
			double atr = s.atr, tick = orderTick();
			double h0, l0, c0; sigBar(ds, 0, out h0, out l0, out c0);
			double ext = side > 0 ? double.PositiveInfinity : double.NegativeInfinity;
			for (int k = 0; k <= n; k++) { double h, l, c; sigBar(ds, k, out h, out l, out c); ext = side > 0 ? Math.Min(ext, l) : Math.Max(ext, h); }
			DateTime trig = sigTime(ds, n);
			var ctx = new Dictionary<string, string>();
			ctx["railKind"] = kind.ToString(); ctx["rail"] = _Ps25Rules.Num(rail); ctx["atr"] = _Ps25Rules.Num(atr); ctx["sigmaAtr"] = _Ps25Rules.Num(s.sigmaAtr);
			ctx["N"] = n.ToString(CultureInfo.InvariantCulture); ctx["deg"] = s.deg.ToString(CultureInfo.InvariantCulture); ctx["control"] = random ? "RandomTime" : "None";
			if (journalOn()) trace(ETraceLevel.Journal, ID + " ACCEPT side(" + side + ") N(" + n + ") acceptBar(" + sigTime(ds, 0).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ") high(" + _Ps25Rules.Num(h0) + ") low(" + _Ps25Rules.Num(l0) + ") rail(" + _Ps25Rules.Num(rail) + ")");
			// KD-09 (spec 08): evaluated once on the acceptance bar on the event rail, journaled whether or not the arm blocks.
			int famEngine, nRanges;
			dvpFamiliesAt(ds, rail, _Kd09Gate.Kd09TolAtr, out famEngine, out nRanges);
			EKd09GateArm arm = kd09GateArm();
			Kd09Decision kd = _Kd09Gate.Evaluate(true, atr, rail, famEngine, nRanges, m_fibPrices, m_fibRanges);
			if (journalOn()) trace(ETraceLevel.Journal, "KD-09 GATE host(PS-25) side(" + side + ") railKind(" + kind + ") rail(" + _Ps25Rules.Num(rail) + ") " + _Kd09Gate.Text(arm, kd, atr));
			ctx["kd09"] = (kd.Evaluable ? 1 : 0) + "/" + kd.Fam + "/" + (kd.Veto ? 1 : 0);
			if (!_Kd09Gate.Passes(arm, kd)) { logSkip(kd.Evaluable ? "kd09-" + arm : "kd09-not-evaluable", "side(" + side + ") fam(" + kd.Fam + ") nRanges(" + kd.NRanges + ") veto(" + (kd.Veto ? 1 : 0) + ") famEngine(" + kd.FamEngine + ")"); signal(side, c0, double.NaN, ctx, false); return; }
			if (Side == ESide.LongOnly && side < 0 || Side == ESide.ShortOnly && side > 0 || side < 0 && !allowShort()) { logSkip("side-off", "Side(" + Side + ") side(" + side + ")" + (side < 0 && !allowShort() ? " long-only in code" : "")); signal(side, c0, double.NaN, ctx, false); return; }
			bool perSession = AttemptScope == EAttemptScope.PerSession;
			string used = m_attempts.Blocked(perSession, side, (int)kind, trig, day);
			if (used != null) { logSkip("attempt-used", used); signal(side, c0, double.NaN, ctx, false); return; }
			TimeSpan et = ToEastern(Bars.Time[0]).TimeOfDay;
			if (!IsRth() || _Ps25Rules.InOpeningBlock(et) || gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat))
			{
				logSkip("cutoff", "side(" + side + ") bar " + et.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET: " + (!IsRth() ? "not RTH" : _Ps25Rules.InOpeningBlock(et) ? "inside the 09:30-09:45 ET block" : "at or after the entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + ")"));
				signal(side, c0, double.NaN, ctx, false); return;
			}
			if (EventBlackout || newsWindow()) { logSkip("news", "side(" + side + ") " + (EventBlackout ? "tier-1 blackout -2/+10" : "minutesTo(" + _Ps25Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + ")")); signal(side, c0, double.NaN, ctx, false); return; }
			if (!htfAccepted(side)) { logSkip("htf", "side(" + side + ") the HTF acceptance state is not met"); signal(side, c0, double.NaN, ctx, false); return; }
			bool lng = side > 0;   // GX spec rev 1.4 §4.14.4 steps 1-3: the stop entry the harder way, the structural and the widened stop away from it
			double entry = roundPx(EPriceRole.StopEntry, lng, _Ps25Rules.EntryPrice(side, h0, l0, tick));
			double structural = roundPx(EPriceRole.Stop, lng, _Ps25Rules.FartherStop(side, ext, rail, side > 0 ? StopRailAtrLong : StopRailAtrShort, atr, tick));
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, lng, _Ps25Rules.Widen(entry, structural, m_floorTicks * tick));
			EPs25Exit mode = exitMode();
			double target = double.NaN;
			if (mode == EPs25Exit.NextRail) target = _Ps25Rules.NextRailTarget(side, entry, m_tgtPrices, tick);
			else if (mode == EPs25Exit.Sigma2Rail) { double t2 = dvpRailPrice(ds, ELevelKind.DvpSigma, 2 * side); target = _Ps25Rules.TargetBeyondEntry(side, entry, t2, tick) ? t2 : double.NaN; }
			target = roundPx(EPriceRole.Target, lng, target);   // step 5: the rail target away from the entry (NaN stays NaN)
			if (mode != EPs25Exit.TrailEx05 && double.IsNaN(target)) { logSkip("no-target", "side(" + side + ") ExitMode(" + mode + ") no rail strictly beyond the entry " + _Ps25Rules.Num(entry)); signal(side, entry, widened, ctx, false); return; }
			string blk = mode != EPs25Exit.TrailEx05 ? targetBlock(side, target) : null;
			if (blk != null) { logSkip("no-target", blk); signal(side, entry, widened, ctx, false); return; }
			// GX spec rev 1.4 §4.14.4 step 4: StopOk on the rounded structural and the rounded widened stop before proposeSize
			if (!_Ps25Rules.StopOk(side, entry, structural, tick) || !_Ps25Rules.StopOk(side, entry, widened, tick))
			{
				double bpvS = 0; try { bpvS = Bars.Info.BigPointValue; } catch (Exception) { }
				logSkip("stop-beyond-entry", "side(" + side + ") entry(" + _Ps25Rules.Num(entry) + ") structuralStop(" + _Ps25Rules.Num(structural) + ") widenedStop(" + _Ps25Rules.Num(widened) + ") not at least 1 tick beyond the entry"
					+ ((!(double.IsNaN(widened) || double.IsInfinity(widened)) && side * (entry - widened) > 0) ? " risk$/ct(" + _Ps25Rules.Num(Math.Abs(entry - widened) * bpvS) + ")" : (!(double.IsNaN(structural) || double.IsInfinity(structural)) && side * (entry - structural) > 0) ? " risk$/ct(" + _Ps25Rules.Num(Math.Abs(entry - structural) * bpvS) + ")" : (double.IsNaN(widened) || double.IsInfinity(widened)) && (double.IsNaN(structural) || double.IsInfinity(structural)) ? " risk$/ct(n/a: no stop)" : " risk$/ct(n/a: stop on the wrong side of the entry)"));
				signal(side, entry, widened, ctx, false); return;
			}
			int q = proposeSize(side, entry, structural, widened);
			if (q < 1)
			{
				double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
				logSkip("size-0", "side(" + side + ") entry(" + _Ps25Rules.Num(entry) + ") widenedStop(" + _Ps25Rules.Num(widened) + ") risk$/ct(" + _Ps25Rules.Num(Math.Abs(entry - widened) * bpv) + ") (see the SIZE line for the binding cap)");
				signal(side, entry, widened, ctx, false); return;
			}
			m_pending = true; m_armedThisBar = true; m_pSide = side; m_pKind = kind; m_pEntry = entry; m_pStop = structural; m_pWidened = widened; m_pTarget = target;
			m_pValidLeft = EntryValidBars; m_pSigLo = l0; m_pSigHi = h0;
			m_attempts.Spend(side, (int)kind, trig, day);
			GxTrailLow = double.NegativeInfinity; GxTrailHigh = double.PositiveInfinity;   // no BarExtreme move until a confirmed pivot exists (PS-02 wiring, B5)
			string name = side > 0 ? "PS25LE" : "PS25SE";
			ctx["target"] = _Ps25Rules.Num(target); ctx["exit"] = mode.ToString();
			if (journalOn()) journalArm(name, entry, widened, double.IsNaN(target) ? entry : target, ctx);
			signal(side, entry, widened, ctx, true);
			double bpvA = 0; try { bpvA = Bars.Info.BigPointValue; } catch (Exception) { }
			if (journalOn()) trace(ETraceLevel.Journal, ID + " ARM side(" + side + ") entry(" + _Ps25Rules.Num(entry) + ") stop(" + _Ps25Rules.Num(structural) + ") widenedStop(" + _Ps25Rules.Num(widened) + ") target(" + _Ps25Rules.Num(target)
				+ ") qty(" + q + ") R$(" + _Ps25Rules.Num(q * Math.Abs(entry - widened) * bpvA) + ") exit(" + mode + ") floorTicks(" + m_floorTicks + ") validBars(" + EntryValidBars + ")");
			sendPending(ds, q);
		}

		/// <summary>Re-sends the pending stop on every closed Data1 bar while it is valid, with proposeSize and exitPlan in the same CalcBar (Prog 7.5).</summary>
		private void resend(int ds)
		{
			int q = proposeSize(m_pSide, m_pEntry, m_pStop, m_pWidened);
			if (q < 1) { logSkip("size-0", "side(" + m_pSide + ") pending entry(" + _Ps25Rules.Num(m_pEntry) + ") not re-sent this bar: sizer q 0"); return; }
			sendPending(ds, q);
		}

		private void sendPending(int ds, int q)
		{
			configureGx(ds, m_pSide, m_pEntry, m_pTarget, q);
			ExitMarket mkt = new ExitMarket();
			mkt.Tick = orderTick(); mkt.FloorTicks = m_floorTicks;
			try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			mkt.EntryStop = m_pStop; mkt.SignalLow = m_pSigLo; mkt.SignalHigh = m_pSigHi;   // the acceptance bar of the signal stream
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = gxBarMinutes(ds);
			string name = m_pSide > 0 ? "PS25LE" : "PS25SE";
			double gxStop = exitPlan(m_pSide > 0, m_pEntry, m_pStop, q, mkt, name);
			if (double.IsNaN(gxStop)) { m_pending = false; logSkip("plan-rejected", "side(" + m_pSide + ") GX exitPlan rejected the plan"); return; }
			m_pWidened = gxStop;
			if (m_pSide > 0) { if (hostGate(true)) m_le.Send(m_pEntry, q); }
			else { if (hostGate(false)) m_se.Send(m_pEntry, q); }
		}

		/// <summary>GX per exit cell (spec 07 section 5, GX configuration row).</summary>
		private void configureGx(int ds, int side, double entry, double target, int q)
		{
			EPs25Exit mode = exitMode();
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.BreakEven = EBreakEven.Off; GxConfig.BreakEvenOffsetTicks = 0;
			GxConfig.T1Mode = ET1Mode.Trigger; GxConfig.T1Unit = ETriggerUnit.Points; GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			GxConfig.SingleLotMode = SingleLotMode;
			if (mode == EPs25Exit.NextRail)
			{
				GxConfig.TargetMode = ETargetMode.ScaleOutThenRunner; GxConfig.T1ScalePct = 0.5;
				GxConfig.T1Value = Math.Abs(target - entry); GxConfig.FinalTargetValue = 0;
				GxConfig.TrailMode = ETrailMode.BarExtreme;
				GxConfig.TrailStart = q == 1 && SingleLotMode == ESingleLotMode.RunnerOnly ? ETrailStart.Immediately : ETrailStart.AfterT1;
			}
			else if (mode == EPs25Exit.Sigma2Rail)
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
			// The 41-bar time stop counts signal-stream bars: 41 Data1 bars for PS-25, 41 x the Data2 bar minutes for MT-07 / KD-05.
			int sigMin = ds == 1 ? 1 : barMinutes(ds);
			int tsb = side > 0 ? TimeStopBarsLong : TimeStopBarsShort;
			GxConfig.TimeStopBars = ds == 1 ? tsb : 0; m_timeStop = ds == 1 ? 0 : tsb * sigMin;
			GxConfig.TimeStopMinutes = m_timeStop;
			GxConfig.NewsExitMinutes = NewsExitMinutes > 0 ? NewsExitMinutes : 0;
			GxConfig.ExitControl = EExitControl.None;
		}

		/// <summary>GX bar minutes: GX steps on every closed Data1 bar (exitBar), so its bar clock (the flat-by next-bar test, the news window) is the
		/// Data1 bar length; for PS-25 (ds = 1) that is the signal stream's minutes. For MT-07 / KD-05 (ds = 2 on a 1-minute Data1) the 15-minute
		/// signal length would make GX flatten 15 minutes early, so Data1 minutes are used there too (see the PR notes).</summary>
		private int gxBarMinutes(int ds) { return ds == 1 ? barMinutes(1) : barMinutes(1); }

		private EKd09GateArm kd09GateArm()
		{
			switch (Kd09Arm)
			{
				case EKd09Arm.FamGe3: return EKd09GateArm.FamGe3;
				case EKd09Arm.FamLe1: return EKd09GateArm.FamLe1;
				case EKd09Arm.VetoOnly: return EKd09GateArm.VetoOnly;
				default: return EKd09GateArm.Off;
			}
		}

		private LevelRef eventRail(IReadOnlyList<LevelRef> rails, int side)
		{
			return findRail(rails, EventRail == EPs25EventRail.Poc ? ELevelKind.DvpPoc : side > 0 ? ELevelKind.DvpVah : ELevelKind.DvpVal);
		}

		private static LevelRef findRail(IReadOnlyList<LevelRef> rails, ELevelKind kind)
		{
			if (rails == null) return null;
			for (int i = 0; i < rails.Count; i++) if (rails[i] != null && rails[i].kind == kind && !double.IsNaN(rails[i].price)) return rails[i];
			return null;
		}

		/// <summary>Copies what must survive the pooled dvpRails list: the NextRail candidates (manifold and sigma rails; lattice levels are not
		/// targets) and the DvpFib prices with their range ids parsed from the tag suffix R{j} (spec 08 gap 6).</summary>
		private void copyRails(IReadOnlyList<LevelRef> rails)
		{
			m_tgtPrices.Clear(); m_fibPrices.Clear(); m_fibRanges.Clear();
			if (rails == null) return;
			for (int i = 0; i < rails.Count; i++)
			{
				LevelRef r = rails[i];
				if (r == null || double.IsNaN(r.price)) continue;
				switch (r.kind)
				{
					case ELevelKind.DvpPoc: case ELevelKind.DvpVah: case ELevelKind.DvpVal: case ELevelKind.DvpHvn: case ELevelKind.DvpLvn: case ELevelKind.DvpSigma:
						m_tgtPrices.Add(r.price); break;
					case ELevelKind.DvpFib:
						m_fibPrices.Add(r.price); m_fibRanges.Add(_Kd09Gate.RangeFromTag(r.tag)); break;
				}
			}
		}

		// ---- position (spec 07 section 5) ----

		private void onFill(int pos)
		{
			m_inTrade = true;
			m_side = m_pending && m_pSide != 0 ? m_pSide : pos > 0 ? +1 : -1;
			m_tradeKind = m_pKind; m_oneR = Math.Abs(m_pEntry - m_pWidened);
			m_pending = false;
			m_fill = StrategyInfo.AvgEntryPrice; m_fillTime = Bars.Time[0];
			m_mfe = 0; m_mae = 0; m_netAtEntry = NetProfit; m_t1Logged = false;
			if (double.IsNaN(GxTrailLow)) { GxTrailLow = double.NegativeInfinity; GxTrailHigh = double.PositiveInfinity; }
		}

		/// <summary>On each new closed signal bar while in position: the invalidation (spec 07 section 5, host-computed), the EX-05 trail level and
		/// the opposite-open log.</summary>
		private void manage(int ds)
		{
			double h0, l0, c0; sigBar(ds, 0, out h0, out l0, out c0);
			DvpSnapshot s = dvpSnapshot(ds);
			double rail = dvpRailPrice(ds, m_tradeKind, 0);
			double delta = s != null ? (m_side > 0 ? DeltaAtrLong : DeltaAtrShort) * s.atr : double.NaN;
			if (_Ps25Rules.Invalidated(m_side, c0, rail, delta) && !GxInvalidate)
			{
				GxInvalidate = true;
				if (journalOn()) trace(ETraceLevel.Journal, ID + " INVALIDATION side(" + m_side + ") close(" + _Ps25Rules.Num(c0) + ") rail(" + _Ps25Rules.Num(rail) + ") delta(" + _Ps25Rules.Num(delta) + ")");
			}
			if (exitMode() != EPs25Exit.Sigma2Rail) ex05();
			if (m_invalid || s == null) return;
			IReadOnlyList<LevelRef> rails = dvpRails(ds);   // once per closed signal bar
			LevelRef opp = eventRail(rails, -m_side);
			if (opp != null && dvpAccepted(ds, opp, -m_side, AcceptN, true, 0.0)) logSkip("opposite-open", "side(" + (-m_side) + ") accepted while side(" + m_side + ") is open (no reversal)");
		}

		/// <summary>EX-05 (PS-02 wiring, spec 07 B5): a newly confirmed HL (long) / LH (short) whose extreme is after the fill bar sets GxTrailLow /
		/// GxTrailHigh to the raw pivot price; GX BarExtreme moves the stop one tick past it (no second tick here).</summary>
		private void ex05()
		{
			_PriceActionEngine pa = null;
			try { pa = PriceActionEngine; } catch (Exception) { }
			if (pa == null || !pa.IsWarm) return;
			_Pivot pv = m_side > 0 ? (pa.NewPivotLow ? pa.LastLow(0) : null) : (pa.NewPivotHigh ? pa.LastHigh(0) : null);
			if (pv == null) return;
			EPs25PivotLabel lb = pv.label == EPivotLabel.HL ? EPs25PivotLabel.HL : pv.label == EPivotLabel.LH ? EPs25PivotLabel.LH : EPs25PivotLabel.Other;
			if (!_Ps25Rules.Ex05Pivot(m_side, !pv.isHigh, lb, pv.extremeTime, m_fillTime)) return;
			double lo, hi; _Ps25Rules.Ex05Level(m_side, pv.price, out lo, out hi);
			GxTrailLow = lo; GxTrailHigh = hi;
			m_trailLevel = pv.price; m_trailBasis = "ex05-" + (m_side > 0 ? "HL" : "LH");
		}

		/// <summary>After exitBar: cache the GX position (not readable once flat) and write the T1 / TRAIL journal lines.</summary>
		private void afterExitBar()
		{
			ExitPosition p = GxPosition;
			if (p == null) return;
			if (p.InitialRPrice > 0) m_oneR = p.InitialRPrice;
			if (p.Qty > 0) m_tradeQty = p.Qty;
			if (!journalOn()) return;
			if (!m_t1Logged && p.T1Filled) { m_t1Logged = true; trace(ETraceLevel.Journal, ID + " T1 side(" + m_side + ") qty(" + p.T1Qty + ") px(" + _Ps25Rules.Num(p.T1Level) + ")"); }
			if (p.TrailOn && m_trailBasis.Length > 0 && !double.IsNaN(m_lastStopLogged) && p.Stop != m_lastStopLogged)
				trace(ETraceLevel.Journal, ID + " TRAIL side(" + m_side + ") stop(" + _Ps25Rules.Num(p.Stop) + ") basis(" + m_trailBasis + " " + _Ps25Rules.Num(m_trailLevel) + ")");
			m_lastStopLogged = p.Stop;
		}

		private void onFlat()
		{
			string reason = GxLastCloseReason ?? "";
			string r = reason == "INVALIDATE" ? "INVALIDATION" : reason;
			if (string.IsNullOrEmpty(r)) r = Environment.ApplicationCode == EApplicationCode.Portfolio ? "MM" : "UNKNOWN";
			double pnl = NetProfit - m_netAtEntry;
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			double rDollars = m_oneR * bpv * Math.Max(1, m_tradeQty);
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Ps25Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") plannedR$(" + _Ps25Rules.Num(rDollars) + ") pnl$(" + _Ps25Rules.Num(pnl) + ")");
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

		private void signal(int side, double price, double stop, Dictionary<string, string> ctx, bool taken)
		{
			logSignal("PS25", side, price, double.IsNaN(stop) ? price : stop, ctx, taken);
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
			int ds = signalDs();
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " signal(Data" + ds + ") side(" + Side + (allowShort() ? "" : ", long-only in code") + ") eventRail(" + EventRail + ") acceptN(" + AcceptN + ") exit(" + exitMode() + ") attempt(" + AttemptScope
				+ ") deltaAtr(" + _Ps25Rules.Num(DeltaAtrLong) + "/" + _Ps25Rules.Num(DeltaAtrShort) + ") stopRailAtr(" + _Ps25Rules.Num(StopRailAtrLong) + "/" + _Ps25Rules.Num(StopRailAtrShort) + ") maxSigmaAtr(" + _Ps25Rules.Num(MaxSigmaAtr)
				+ ") validBars(" + EntryValidBars + ") timeStop(" + TimeStopBarsLong + "/" + TimeStopBarsShort + ") kd09(" + Kd09Arm + ") degMode(" + DvpConfig.degMode + ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection
				+ ") session(RTH, block 09:30-09:45 ET, flat-by 15:55 ET, cut-off " + NoEntryMinutesBeforeFlat + " min) newsExitMin(" + (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off") + ") sizing(" + SizingMode + " risk " + _Ps25Rules.Num(RiskPct)
				+ ") control(" + ControlArm + ") policy(" + AcceptancePolicy + ")");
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

		// ---- signal stream (ds) ----

		private bool sigReady(int ds, int ago) { return IsExist(ds) && BarsOfData(ds).CurrentBar > ago + 2; }
		private bool newSignalBar(int ds)
		{
			if (!IsExist(ds)) { logMissingData("Data" + ds); return false; }
			if (!sigReady(ds, 15)) return false;
			DateTime t; double o, h, l, c, v; HtfClosedBar(ds, 0, out t, out o, out h, out l, out c, out v);
			if (t == m_sigTime) return false;
			m_sigTime = t; return true;
		}
		/// <summary>The ago-th closed bar of the signal stream (Data1 directly; an HTF stream through the M-MTF closed-bar rule).</summary>
		private void sigBar(int ds, int ago, out double h, out double l, out double c)
		{
			if (ds == 1) { h = Bars.High[ago]; l = Bars.Low[ago]; c = Bars.Close[ago]; return; }
			DateTime t; double o, v; HtfClosedBar(ds, ago, out t, out o, out h, out l, out c, out v);
		}
		private DateTime sigTime(int ds, int ago)
		{
			if (ds == 1) return Bars.Time[ago];
			DateTime t; double o, h, l, c, v; HtfClosedBar(ds, ago, out t, out o, out h, out l, out c, out v);
			return t;
		}
		private int barMinutes(int ds)
		{
			try { Resolution r = BarsOfData(ds).Info.Resolution; if (r.Type == EResolution.Minute && r.Size > 0) return (int)r.Size; } catch (Exception) { }
			return 1;
		}

		// Coder 2026-11-22 (Analyst native retest of #152: A2-11 / A2-32 entries filled after the 15:55 ET flat-by cutoff): a study whose
		// position is flat by the session cutoff sends no entry on or after the cutoff bar (session end minus 5 minutes, early-close
		// aware) until 18:00 ET. Entries that GX holds overnight (SessionExit HoldOvernight) are not blocked.
		// Coder 2026-11-22 (owner 22:50 CT): catalogue 2.1 "no new entries after 15:30" as the NoEntryMinutesBeforeFlat input (default 25; 0 = off).
		private bool entryCutoff()
		{
			if (GxConfig.SessionExit == ESessionExit.HoldOvernight || !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat)) return false;   // #146 date-aware cutoff
			DateTime day = GlobexDate(Bars.Time[0]);
			if (day != m_cutoffLogDay) { m_cutoffLogDay = day; if (journalOn()) trace(ETraceLevel.Journal, "entry blocked: " + gxEntryCutoffNote(-1, NoEntryMinutesBeforeFlat)); }
			noteSkip("entry window (flat-by)");
			return true;
		}
		/// <summary>The spec has no other entry gate (no Gate input, as PS-02); this keeps the shared flat-by entry cutoff in front of every entry Send.</summary>
		private bool hostGate(bool buy)
		{
			if (entryCutoff()) return false;
			return true;
		}
	}
}
#endif
