// ## 1. Identity
// Catalogue ID: PS-01
// ID mapping: PS-01 -> _PS_01_BalanceBreakPullback.Strategy.CS (class _PS_01_BalanceBreakPullback).
// Name: PS-01 accepted balance break -> first-pullback higher low (ABB-HL)
// Header version: 1
// Rules version: specs/strategies/02-ps-01-balance-break-pullback.md Rev 1.7 (target full-spec rebuild; shared rules 00-programme-overview.md Rev 1.16; batch1-full-spec-plan.md).
// Study class: _PS_01_BalanceBreakPullback
// File: sandbox/_PS_01_BalanceBreakPullback.Strategy.CS
// Stage: sandbox
// Owner approval: Approved for Batch 1 full-spec rebuild (t1011u / 2026-11-22 decision 3; pending Analyst review and native MiniPC check)
//
// ## 2. Provenance
// Source: specs/strategies/02-ps-01-balance-break-pullback.md Rev 1.7 (Cat. PS-01, EX-01, EX-05, EX-10; Keller B1 Ch 3.3; Keller B4 §2.4, §8.3, §8.4).
// Taken from the source: full primary and variant rules (BalancePoc / HlPivot stop, BalanceWidth scale-out + runner / NextHvn / TrailEx05 targets, EX-05 trail, Long/Short input pairs, news blackout & NewsExitMinutes, shared #159 three-cap sizer, optionalCostFloor(1)).
// Research assumption: PROPOSED items (AcceptCloses, delta, StopBufferTicks, DestOffsetTicks, BreakEvenR offset 0, pending buy-stop life until 14:30 ET with newer-HL replacement, NewsExitMinutes default 0) are exposed as typed Inputs and logged in CFG.
//
// ## 3. Hypothesis
// Mechanism: trapped participants on an accepted break of an n-session balanced composite; waiting for the first pullback that holds above the old edge (within 0.25 W) and prints a confirmed 5m HL (short LH) tests whether waiting adds net R over PS-02's acceptance-close entry on the same break cohort.
// Link: specs/trading-idea-catalogue.md, the PS-01 heading. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: after AcceptCloses consecutive closed 5m RTH closes beyond comp.vah + delta (short comp.val - delta) with V aligned (V >= +1 long, V <= -1 short), wait for the first confirmed layer-0 5m PRICEACTION pivot low labelled HL (short pivot high labelled LH) while price holds above comp.vah - HoldW * W (short below comp.val + HoldW * W). Send buy-stop PS01LE at confirming bar high + 1 tick (short sell-stop PS01SE at confirming bar low - 1 tick). Re-sent on every closed Data1 bar until fill, cancel, or EntryEndHHMM; a newer confirmed HL/LH replaces the trigger and stop.
// Management: StopMode = BalancePoc (primary: comp.poc -/+ StopBufferTicks) or HlPivot (HL/LH pivot -/+ 1 tick), widened to optionalCostFloor(1); break-even at +BreakEvenR * R (offset 0 ticks); EX-05 runner trail under confirmed post-entry 5m HLs (short above LHs).
// Exit: embedded _GenericExit (exitPlan / exitBar): BalanceWidth (50% scale-out at T1 = VAH + TargetW * W / VAL - TargetW * W, runner to nearest composite HVN / naked POC +/- DestOffsetTicks and EX-05 trailed), NextHvn (single target at next composite HVN +/- DestOffsetTicks, skipped if < 0.75 R), or TrailEx05 (no fixed target, EX-05 trail from fill); failed-break exit after FailCloses 5m closes back inside edge -/+ delta; news exit (NewsExitMinutes); FlatBy 15:55 ET (early close - 5 min).
//
// ## 5. Timing
// Signal evaluated: closed bar only. CalcBar returns unless Bars.Status is EBarState.Close, after base.CalcBar. Acceptance, hold zone, HL/LH trigger, failed-break count, and EX-05 trail run on closed 5-minute signal bars (Data1 if 5-minute, else Data2). Pending entry stop resend, M-PORT arming, and GX exitBar run on every closed Data1 bar.
// Order sent: buy-stop PS01LE / sell-stop PS01SE, re-sent every closed Data1 bar while pending.
// Can fill: next bar after signal bar or any subsequent bar while resting until fill, cancel, or 14:30 ET. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position per instrument.
// Re-entry: none. One attempt per instrument per day for both sides combined.
// Same session after a stop: no re-entry.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES, @NQ; CL/GC later; 6E after M8/M9.
// Validated: Not yet verified (pending Analyst native MiniPC check)
//
// ## 8. Data
// Data1: @ES 5-minute (spec §2 primary) OR 1-minute with Data2 = 5-minute (magnifier / Check D2 compatibility), dxFeed continuous unadjusted, 24h Globex template. Tests use data through 2024-12-31 only; 2025-01-01 onward is held out.
// Data2: 5-minute when Data1 is 1-minute; Not applicable when Data1 is 5-minute.
// Further series: daily series named by AdvDataStream (required in SizingMode = ThreeCap).
// Warmup: n completed Own RTH sessions (3 or 5), ATR(14) on 5m, PRICEACTION warmup, and 20 daily bars for ADV20.
//
// ## 9. Entry and filters
// All of these must be true: completed n-session composite with W > 0 and IsBalanced(1, n, BalanceOverlapPct); not a roll-window day and composite does not cross a roll splice; AcceptCloses consecutive 5m RTH closes beyond edge +/- delta where delta = max(DeltaMinTicks * tick, 0.10 * ATR5); V aligned (>= +1 long, <= -1 short); optional AcceptFlowCheck (dev POC >= comp.poc and share beyond >= VolBeyondPct); Side allows direction; pullback holds within HoldW * W of edge; confirmed 5m HL (short LH) pivot; not in EventBlackout (-2/+10 min tier-1) or news exit window; legSkewAllows(side); sizer q >= 1.
// Skip when: roll-window, roll-warmup, no-composite, no-balance, v-against, outside-window, accept-flow, side-off, pullback-too-deep, no-hl, trigger-expired, event-blackout, news-window, no-hvn-target, hvn-too-close, leg-skew, invalid-stop, size 0 (sizer), plan-rejected, entry window (flat-by).
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it (catalogue 2.1, early closes included).
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = min(qA, qR, qV) (programme overview §7.8.1), or FixedContracts in the mechanics mode (section 17). Every entry order sends q; GX plans q lots. M-PORT default sizing is MinOfProposed (#226).
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a rate-limited "size 0 (<cap>)" line and PS-01 SKIP size 0 (sizer), never a forced 1.
// Size is never shrunk to fit a stop: yes. No arbitrary position-size cap.
//
// ## 11. Orders, execution, and costs
// Entry order: PS01LE (Buy stop, Contracts.UserSpecified), PS01SE (SellShort stop, Contracts.UserSpecified).
// Exit orders: embedded GX prefix PS01 (PS01LS/PS01SS stop, PS01LT1/PS01ST1 T1 limit, PS01LT/PS01ST final limit, PS01LX/PS01SX market).
// Fill assumption: resting stop fills on trade-through (or bar open on gap); limits on trade-through; market next bar. IOG is off.
// Costs: M-INSTR cost floor via optionalCostFloor(1) resolved once at startup (Ettienne 2026-12-20, all signals): a symbol with no cost row logs one Warning at startup and no cost floor applies, so the stop distance is unchanged; symbols with a cost row enforce the floor; unknown floor on a symbol with a row or invalid config logs Error and throws.
//
// ## 12. Trade management
// Stop: BalancePoc (comp.poc -/+ StopBufferTicks) or HlPivot (HL/LH pivot -/+ 1 tick), widened by optionalCostFloor(1).
// Break-even: AtTrigger at +BreakEvenR * R, offset 0 ticks (0 = off).
// Trail: EX-05 confirmed post-entry 5m HL - 1 tick (short LH + 1 tick), one-way, capped 1 tick from close; runner after T1 in BalanceWidth (immediately in TrailEx05 or SingleLotMode = RunnerOnly when q = 1).
//
// ## 13. Exits
// Precedence (GX): MM force-close -> stop -> target -> news exit -> FlatBy/early close -> invalidation (FailCloses 5m closes back inside edge -/+ delta) -> BE update -> trail.
// Scale-out: BalanceWidth scales floor(q/2) at T1 (1.0 W), runner to nearest composite HVN / naked POC +/- DestOffsetTicks; T1-SKIPPED trails full position if fill is at or beyond T1.
//
// ## 14. Regimes
// Balanced n-session composite (IsBalanced overlap >= BalanceOverlapPct) with directional value migration (V >= +1 long, <= -1 short).
//
// ## 15. Dependencies
// _VolumeProfileFuturesBase, _CustomSignal (shared sizer #159, embedded _GenericExit, EventCalendar, RollDetection Table, InstrumentConfig, NakedPocs, ControlMode), _PriceActionEngine (layer-0 HL/LH pivots on 5m stream).
// Engine settings enabled: RollDetection = Table (the CME roll-date table, filled from the M-INSTR profile), DevelopingSource = Own (RTH), PriceActionConfig (5m), EventConfig (T1 -2/+10), InstrumentConfig.applyCostFloor = true, TrackNakedPoc = true.
//
// ## 16. Pitfalls
// Resting buy-stop / sell-stop must be re-sent on every closed Data1 bar and must call proposeSize on every pending bar so M-PORT stays armed. DevelopingSource is re-applied in StartCalc so a chart's saved input cannot override Own RTH.
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below (spec 02 sections 6, 8.1 and 8.2). Enums are nested typed enums except ESingleLotMode and ESizingMode (shared). An invalid input logs Error and the run takes no trades.
// Fixed or research-tuned: CompositeSessions, AcceptCloses* and TargetMode are research-tuned (the registered 2 x 3 x 3 sweep, per side); the rest is fixed.
//
// Input: Side
// Purpose: restrict the direction
// Default: Both
// Units: ESide
// Range: Both, LongOnly, ShortOnly
// Effect: a switched-off side logs SKIP side-off and logSignal(PS01, taken = false) and ends the day
// Interactions: one attempt per day for both sides together
// Fixed or research-tuned: fixed
//
// Input: CompositeSessions
// Purpose: n completed RTH sessions in the composite, the balance test and the V-score
// Default: 3
// Units: sessions
// Range: 3 or 5 (otherwise Error, no trades)
// Effect: a longer composite needs a longer balance
// Interactions: BalanceOverlapPct
// Fixed or research-tuned: research-tuned ({3, 5}, part of the registered sweep)
//
// Input: BalanceOverlapPct
// Purpose: value-area overlap needed for a balance (IsBalanced at the prior close)
// Default: 0.6
// Units: fraction of the narrower value area, 0 to 1 (1 = 100%)
// Range: (0, 1] (otherwise Error, no trades)
// Effect: higher is stricter
// Interactions: CompositeSessions
// Fixed or research-tuned: fixed
//
// Input: AcceptClosesLong / AcceptClosesShort
// Purpose: consecutive RTH 5m closes beyond the edge + delta that accept the break before the pullback is watched
// Default: 2 / 2 (PROPOSED)
// Units: 5m closes
// Range: 1, 2 or 3 (otherwise Error, no trades)
// Effect: 1 accepts on the first close beyond
// Interactions: DeltaMinTicksLong / DeltaMinTicksShort, FailClosesLong / FailClosesShort
// Fixed or research-tuned: research-tuned (part of the registered 2 x 3 x 3 sweep)
//
// Input: DeltaMinTicksLong / DeltaMinTicksShort
// Purpose: floor of delta = max(minTicks x tick, 0.10 x ATR5)
// Default: 2 / 2
// Units: ticks
// Range: 1 or more (otherwise Error, no trades)
// Effect: a larger delta needs closes further beyond the edge
// Interactions: AcceptClosesLong / AcceptClosesShort, FailClosesLong / FailClosesShort
// Fixed or research-tuned: fixed
//
// Input: HoldWLong / HoldWShort
// Purpose: depth the pullback may reach back inside the broken edge (hold = edge -/+ HoldW x W)
// Default: 0.25 / 0.25
// Units: x W
// Range: above 0 (otherwise Error, no trades)
// Effect: a 5m low below the hold (short: high above) cancels the setup with SKIP pullback-too-deep
// Interactions: CompositeSessions (sets W)
// Fixed or research-tuned: fixed
//
// Input: StopMode
// Purpose: initial stop placement
// Default: BalancePoc
// Units: EStopMode
// Range: BalancePoc, HlPivot
// Effect: BalancePoc: comp.poc -/+ StopBufferTicks x tick; HlPivot: trigger HL pivot - 1 tick (short: LH pivot + 1 tick)
// Interactions: StopBufferTicksLong / StopBufferTicksShort, cost floor (optionalCostFloor)
// Fixed or research-tuned: fixed per registration (HlPivot is one extra pre-registered comparison on the primary cell)
//
// Input: StopBufferTicksLong / StopBufferTicksShort
// Purpose: distance through the balance POC of the BalancePoc stop
// Default: 1 / 1 (PROPOSED)
// Units: ticks
// Range: 0-4 (otherwise Error, no trades)
// Effect: larger puts the stop further through the POC
// Interactions: StopMode (not used by HlPivot), cost floor
// Fixed or research-tuned: fixed
//
// Input: TargetMode
// Purpose: target structure
// Default: BalanceWidth
// Units: ETargetMode
// Range: BalanceWidth, NextHvn, TrailEx05
// Effect: BalanceWidth: floor(q/2) at T1 = edge +/- TargetW x W plus a runner; NextHvn: whole position at the next composite HVN edge -/+ DestOffsetTicks (SKIP no-hvn-target / hvn-too-close when none or < 0.75 R away); TrailEx05: no fixed target, EX-05 trail from the fill
// Interactions: TargetWLong / TargetWShort, RunnerTarget, DestOffsetTicksLong / DestOffsetTicksShort, SingleLotMode
// Fixed or research-tuned: research-tuned (sweep axis)
//
// Input: TargetWLong / TargetWShort
// Purpose: T1 distance beyond the broken edge, in W
// Default: 1.0 / 1.0
// Units: x W
// Range: above 0 (otherwise Error, no trades); fixed 1.0 (Keller B4 section 8.4)
// Effect: T1 level of BalanceWidth
// Interactions: TargetMode, RunnerTarget
// Fixed or research-tuned: fixed
//
// Input: RunnerTarget
// Purpose: BalanceWidth runner limit at the nearest destination beyond T1 (nearer of the next composite HVN edge and the nearest naked POC, DestOffsetTicks short), or trail only
// Default: NearestDestination
// Units: ERunnerTarget
// Range: TrailOnly, NearestDestination
// Effect: NearestDestination adds the runner limit PS01LT / PS01ST (no limit when neither destination exists)
// Interactions: TargetMode (used by BalanceWidth), DestOffsetTicksLong / DestOffsetTicksShort; the EX-05 runner trail still applies
// Fixed or research-tuned: fixed per registration
//
// Input: DestOffsetTicksLong / DestOffsetTicksShort
// Purpose: runner limit (or NextHvn target) before the destination level
// Default: 2 / 2 (PROPOSED)
// Units: ticks
// Range: 0-8 (otherwise Error, no trades)
// Effect: more ticks puts the limit further in front of the destination
// Interactions: RunnerTarget, TargetMode
// Fixed or research-tuned: fixed
//
// Input: SingleLotMode
// Purpose: behaviour when the filled size is 1 (BalanceWidth)
// Default: ExitAtT1
// Units: ESingleLotMode (GX)
// Range: ExitAtT1, RunnerOnly
// Effect: RunnerOnly skips T1 and trails the single lot from the fill
// Interactions: the sizer quantity
// Fixed or research-tuned: fixed
//
// Input: BreakEvenRLong / BreakEvenRShort
// Purpose: break-even trigger: GX AtTrigger, stop to entry + 0 ticks (PROPOSED offset 0) from the next bar
// Default: 1.0 / 1.0
// Units: R, R = |planned entry - widened stop|
// Range: 0 or more (otherwise Error, no trades); 0 = off
// Effect: larger moves to break-even later; GX reads the bar close for the trigger
// Interactions: the widened stop distance
// Fixed or research-tuned: fixed (0 = off is a new trial)
//
// Input: FailClosesLong / FailClosesShort
// Purpose: consecutive closed 5m bars back inside the edge -/+ delta for the failed-break exit (INVALIDATION)
// Default: 1 / 1 (the catalogue value)
// Units: 5m closes
// Range: 1-3 (otherwise Error, no trades)
// Effect: more closes exit later
// Interactions: DeltaMinTicksLong / DeltaMinTicksShort
// Fixed or research-tuned: fixed
//
// Input: AcceptFlowCheck
// Purpose: Keller 3.3 acceptance flow check (developing POC vs composite POC, volume beyond the edge), shared with PS-02
// Default: false
// Units: bool
// Range: true / false
// Effect: on adds SKIP accept-flow
// Interactions: VolBeyondPctLong / VolBeyondPctShort
// Fixed or research-tuned: fixed (pre-registered ablation)
//
// Input: VolBeyondPctLong / VolBeyondPctShort
// Purpose: developing RTH volume beyond the edge, as a share of developing RTH volume so far
// Default: 0.25 / 0.25
// Units: fraction of developing RTH volume so far, 0 to 1 (0.25 = 25%)
// Range: (0, 1] (otherwise Error, no trades)
// Effect: higher is stricter
// Interactions: AcceptFlowCheck
// Fixed or research-tuned: fixed
//
// Input: EntryStartHHMM / EntryEndHHMM / FlatHHMM
// Purpose: acceptance entry window and flatten clock, ET
// Default: 945 / 1430 / 1555
// Units: HHMM ET
// Range: valid HHMM with start < end < flat (otherwise Error, no trades)
// Effect: acceptance counts before the start; a pending trigger expires after the end (SKIP trigger-expired / no-hl); GX flattens at FlatHHMM (earlier on an early close)
// Interactions: NoEntryMinutesBeforeFlat
// Fixed or research-tuned: fixed
//
// Input: NewsExitMinutes
// Purpose: flatten and block entries N minutes before a tier-1 release; a working entry stop is cancelled
// Default: 0 (disabled; PROPOSED)
// Units: minutes
// Range: 0 or more (otherwise Error, no trades); 0 = off
// Effect: NEWS exit at the last bar close before release - N (0 < MinutesTo < N + bar minutes); the day's attempt is used
// Interactions: the tier-1 event blackout (-2/+10)
// Fixed or research-tuned: fixed
//
// Input: RiskPct
// Purpose: risk per trade of the #159 shared sizer: qR = floor(equity x RiskPct / (|entry - widened stop| x BigPointValue))
// Default: 0.01 (1 percent; a fraction, 0 to 1 scale, 1 = 100%)
// Units: fraction of equity, 0 to 1
// Range: (0, 1] (otherwise Error, no trades)
// Effect: the risk cap of the size on the chart and in Portfolio Trader (Portfolio supplies the book equity)
// Interactions: the widened stop distance; SizingMode
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, MaxAdvPct, FixedContracts, AdvDataStream (RiskPct is above)
// Purpose: the #159 shared sizer (programme overview section 7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts (FixedContracts), a Data index (AdvDataStream)
// Range: 0 < AllocationPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1
// Effect: sets the entry size. ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row
// Interactions: in Portfolio Trader the caps use the book equity pm.book and M-PORT (MinOfProposed) may lower but never raise q; a 1-lot q follows SingleLotMode
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// Input: ControlArm
// Purpose: K-RT / K-FL controls, mapped to the base ControlMode
// Default: None
// Units: EControlArm
// Range: None, RandomEntry, ShiftLevels, DelayEntryBars
// Effect: a control run, not a trading variant
// Interactions: the base ControlRandomProbability / ControlShiftTicks / ControlDelayBars defaults
// Fixed or research-tuned: fixed per run
//
// Input: AcceptancePolicy
// Purpose: logged on the CFG line for the offline evaluator
// Default: CatalogueDefault
// Units: EAcceptancePolicy
// Range: CatalogueDefault, BigWinnerTrend
// Effect: none on trading
// Interactions: MaxSingleTradeNetProfitPct, OutlierRemovalPct
// Fixed or research-tuned: fixed before any result
//
// Input: MaxSingleTradeNetProfitPct
// Purpose: concentration cap, logged for the evaluator
// Default: 0.1
// Units: fraction of net profit, 0 to 1 (1 = 100%)
// Range: (0, 1] (otherwise Error, no trades)
// Effect: none on trading
// Interactions: AcceptancePolicy
// Fixed or research-tuned: fixed
//
// Input: OutlierRemovalPct
// Purpose: top-winner trim for the stress, logged for the evaluator
// Default: 0.01
// Units: fraction of winners, 0 to 1 (1 = 100%)
// Range: (0, 1] (otherwise Error, no trades)
// Effect: none on trading
// Interactions: AcceptancePolicy
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: no new entry in the last N minutes before the date-aware flat-by cutoff (catalogue 2.1: no new entries after 15:30; flat by 15:55).
// Default: 25 minutes (owner 2026-11-22 22:50 CT).
// Units: minutes
// Range: 0 or more (otherwise Error, no trades). 0 disables the window (the flat-by cutoff itself still blocks).
// Effect: an entry order is not sent when its fill bar (the next bar) would end at or after the cutoff minus N minutes.
// Interactions: FlatHHMM, the early-close cutoff
// Fixed or research-tuned: fixed
//
// ## 18. Acceptance policy
// catalogue-default (Prog §6 + Cat. PS-01 kill: lift over PS-02 on same events, >= 56% reach of 1.0 W net of slippage).
//
// ## 19. Validation
// Off-MC spec-assertion tests + Check D2 diff in tests/Ps01Tests/; native MiniPC compile, determinism, D2 equivalence, and PT reconciliation by Analyst.
//
// ## 20. Edge monitoring
// Compare PS-01 (PS01-HL) against PS-02 on identical PS01 accepted-break cohorts; split long / short / combined.
//
// ## 21. Log diagnostics
// Prefix PS-01: CFG (Info), DAY, SETUP, ARM, T1, BE, TRAIL, NEWS-EXIT, EXIT (with R, mfe, mae, t1Filled, t1Skipped), SKIP (<reason>), logSignal("PS01", ...) on accepted breaks and logSignal("PS01-HL", ...) on armed triggers.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay.
// The pure rules (_Ps01Rules) compile off-MC under PS01_OFFMC for tests/Ps01Tests; the strategy class is behind #if !PS01_OFFMC.
// Protected hook legSkewAllows(int side) and m_acceptTime are preserved for inheritors _A2_15_LegSkew and _TS_04_CLGCPit.
// IOG is disabled. Exits go through embedded GX (exitPlan / exitBar).

using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>The two PRICEACTION labels PS-01 reads (entry trigger and EX-05 trail), without the engine type (off-MC tests).</summary>
	internal enum EPs01PivotLabel { Other, HL, LH }

	/// <summary>Stop placement rule mirror for off-MC _Ps01Rules (matches _PS_01_BalanceBreakPullback.EStopMode).</summary>
	internal enum EPs01StopMode { BalancePoc, HlPivot }

	/// <summary>PS-01 pure rules that do not touch MultiCharts (spec 02 rev 1.7 §§4, 5, 5a, 8). tests/Ps01Tests compiles this file with PS01_OFFMC.</summary>
	internal static class _Ps01Rules
	{
		/// <summary>Shared sizer per-trade risk upper bound as a fraction (1 = 100%; matches _PortSize.RiskPctMax).</summary>
		public const double RiskPctMax = 1.0;

		/// <summary>EX-01 minimum reward-to-risk ratio for NextHvn target mode (spec 02 §12).</summary>
		public const double NextHvnMinR = 0.75;

		/// <summary>Overlap of each consecutive pair of value areas as a fraction of the narrower area (oldest first).</summary>
		public static List<double> VaOverlaps(IList<double> vahs, IList<double> vals)
		{
			var r = new List<double>();
			if (vahs == null || vals == null || vahs.Count != vals.Count) return r;
			for (int i = 1; i < vahs.Count; i++)
			{
				double w = Math.Min(vahs[i] - vals[i], vahs[i - 1] - vals[i - 1]);
				double ov = Math.Min(vahs[i], vahs[i - 1]) - Math.Max(vals[i], vals[i - 1]);
				r.Add(w > 0 ? ov / w : double.NaN);
			}
			return r;
		}

		/// <summary>Spec 02 §4 item 2: delta = max(minTicks x tick, 0.10 x ATR5). Missing/non-positive ATR falls back to the tick floor.</summary>
		public static double Delta(double tick, double atr5, int minTicks)
		{
			double floor = minTicks * tick;
			double atrPart = atr5 > 0 ? 0.10 * atr5 : 0;
			return Math.Max(floor, atrPart);
		}

		/// <summary>Spec 02 §4 item 2 / §5a acceptance counter: long counts closes &gt; vah + delta, short closes &lt; val - delta; any other close resets.</summary>
		public static int AcceptStep(int count, int side, double close, double vah, double val, double delta)
		{
			bool ok = side > 0 ? close > vah + delta : side < 0 && close < val - delta;
			return ok ? count + 1 : 0;
		}

		/// <summary>Spec 02 §5 / §5a failed-break counter: long counts closes &lt; vah - delta, short closes &gt; val + delta; any other close resets.</summary>
		public static int FailStep(int count, int side, double close, double vah, double val, double delta)
		{
			bool ok = side > 0 ? close < vah - delta : side < 0 && close > val + delta;
			return ok ? count + 1 : 0;
		}

		/// <summary>Spec 02 §4 item 3 / §5a hold zone: long vah - holdW * W, short val + holdW * W.</summary>
		public static double HoldLevel(int side, double vah, double val, double holdW)
		{
			double w = vah - val;
			return side > 0 ? vah - holdW * w : val + holdW * w;
		}

		/// <summary>Spec 02 §4 item 3 / §5a: true when the bar breaches the hold zone (long low &lt; hold, short high &gt; hold).</summary>
		public static bool PullbackTooDeep(int side, double barLow, double barHigh, double holdLevel)
		{
			return side > 0 ? barLow < holdLevel : side < 0 && barHigh > holdLevel;
		}

		/// <summary>Spec 02 §4 item 4 / §5a trigger price: long confirming bar high + 1 tick, short confirming bar low - 1 tick.</summary>
		public static double TriggerPrice(int side, double barHigh, double barLow, double tick)
		{
			return side > 0 ? barHigh + tick : barLow - tick;
		}

		/// <summary>Spec 02 §5 / §5a structural stop: BalancePoc = comp.poc -/+ StopBufferTicks * tick; HlPivot = pivot -/+ 1 tick.</summary>
		public static double StructuralStop(int side, EPs01StopMode mode, double compPoc, double pivotPrice, int stopBufferTicks, double tick)
		{
			if (mode == EPs01StopMode.HlPivot)
				return side > 0 ? pivotPrice - tick : pivotPrice + tick;
			return side > 0 ? compPoc - stopBufferTicks * tick : compPoc + stopBufferTicks * tick;
		}

		/// <summary>GX spec rev 1.3 §4.14.4 step 4: the stop is at least 1 tick beyond the planned entry (else stop-beyond-entry); tick-relative tolerance 1e-6 x tick.</summary>
		public static bool StopOk(int side, double entry, double stop, double tick)
		{
			if (double.IsNaN(stop)) return false;
			double tol = 1e-6 * tick;   // GX spec rev 1.3 §4.14.4 item 4: tick-relative, exact on grid prices for any tick size
			return side > 0 ? stop <= entry - tick + tol : side < 0 && stop >= entry + tick - tol;
		}

		/// <summary>Spec 02 §5 / §5a: widen stop to at least floorDistance from planned entry (floorDistance = 0 leaves structural stop unchanged).</summary>
		public static double Widen(int side, double entry, double stop, double floorDistance)
		{
			if (floorDistance <= 0) return stop;
			double d = side > 0 ? entry - stop : stop - entry;
			if (d >= floorDistance) return stop;
			return side > 0 ? entry - floorDistance : entry + floorDistance;
		}

		/// <summary>Spec 02 §5 / §5a T1 level: long vah + targetW * W, short val - targetW * W.</summary>
		public static double T1Level(int side, double vah, double val, double targetW)
		{
			double w = vah - val;
			return side > 0 ? vah + targetW * w : val - targetW * w;
		}

		/// <summary>Spec 02 §5 / §5a NearestDestination: nearest candidate strictly beyond t1, offset toward t1 by offsetTicks; NaN if none remains beyond t1.</summary>
		public static double NearestDestination(int side, double t1, IList<double> candidates, double tick, int offsetTicks)
		{
			if (candidates == null || candidates.Count == 0) return double.NaN;
			double best = double.NaN;
			double off = offsetTicks * tick;
			for (int i = 0; i < candidates.Count; i++)
			{
				double c = candidates[i];
				if (double.IsNaN(c) || double.IsInfinity(c)) continue;
				if (side > 0 ? c <= t1 : c >= t1) continue;
				double lvl = side > 0 ? c - off : c + off;
				if (side > 0 ? lvl <= t1 : lvl >= t1) continue;
				if (double.IsNaN(best) || (side > 0 ? lvl < best : lvl > best)) best = lvl;
			}
			return best;
		}

		/// <summary>Spec 02 §5 / §5a / §12 NextHvn target: first composite HVN strictly beyond entry +/- offsetTicks; skips if none or &lt; 0.75 R from entry.</summary>
		public static double NextHvnTarget(int side, double entry, double widenedStop, IList<double> hvnEdges, double tick, int offsetTicks, out string skipReason)
		{
			skipReason = null;
			double lvl = NearestDestination(side, entry, hvnEdges, tick, offsetTicks);
			if (double.IsNaN(lvl)) { skipReason = "no-hvn-target"; return double.NaN; }
			double r = Math.Abs(entry - widenedStop);
			double dist = side > 0 ? lvl - entry : entry - lvl;
			if (r > 0 && dist < NextHvnMinR * r) { skipReason = "hvn-too-close"; return double.NaN; }
			return lvl;
		}

		/// <summary>Spec 02 §5 / §5a / Prog §7.3 EX-05 pivot filter: confirmed HL (long) or LH (short) whose extreme occurred strictly after the entry bar close.</summary>
		public static bool Ex05Pivot(int side, bool isLowPivot, EPs01PivotLabel label, DateTime extremeTime, DateTime entryBarClose)
		{
			if (extremeTime <= entryBarClose) return false;
			return side > 0 ? isLowPivot && label == EPs01PivotLabel.HL : side < 0 && !isLowPivot && label == EPs01PivotLabel.LH;
		}

		/// <summary>Spec 02 §5 / §5a EX-05 candidate stop: HL - 1 tick (long), LH + 1 tick (short).</summary>
		public static double Ex05Candidate(int side, double pivot, double tick) { return side > 0 ? pivot - tick : pivot + tick; }

		/// <summary>One-way stop tightening capped 1 tick from the last close.</summary>
		public static double Tighten(int side, double stop, double candidate, double close, double tick)
		{
			if (double.IsNaN(candidate)) return stop;
			if (side > 0) { double cap = close - tick; double c = Math.Min(candidate, cap); return double.IsNaN(stop) ? c : Math.Max(stop, c); }
			double capS = close + tick; double cs = Math.Max(candidate, capS); return double.IsNaN(stop) ? cs : Math.Min(stop, cs);
		}

		/// <summary>Prog §7.2 split rule: floor(q/2) at T1 when q &gt;= 2; q = 1 exits at T1 if exitAtT1 else 0 (runner only).</summary>
		public static int T1Quantity(int q, bool exitAtT1) { return q < 1 ? 0 : q == 1 ? (exitAtT1 ? 1 : 0) : q / 2; }

		/// <summary>Prog §7.6 news exit window edge: 0 &lt; minutesTo &lt; newsExitMinutes + barMinutes (strict inequality on both ends).</summary>
		public static bool InNewsExitWindow(double minutesTo, int newsExitMinutes, int barMinutes)
		{
			if (newsExitMinutes <= 0 || double.IsNaN(minutesTo)) return false;
			return minutesTo > 0 && minutesTo < newsExitMinutes + barMinutes;
		}

		public static bool ValidHhmm(int hhmm) { return hhmm >= 0 && hhmm <= 2359 && hhmm % 100 < 60; }

		public static int Minutes(int hhmm) { return hhmm / 100 * 60 + hhmm % 100; }

		/// <summary>Entry window check in ET minutes: start &lt;= et &lt;= end.</summary>
		public static bool InWindow(TimeSpan etClose, int startHhmm, int endHhmm)
		{
			int m = (int)etClose.TotalMinutes;
			return m >= Minutes(startHhmm) && m <= Minutes(endHhmm);
		}

		/// <summary>Spec 02 §4 item 2 / §5a optional AcceptFlowCheck: dev POC on break side of comp POC and share beyond edge &gt;= volBeyondPct (fraction 0-1).</summary>
		public static bool FlowOk(int side, double devPoc, double compPoc, double shareBeyondPct, double volBeyondPct)
		{
			if (double.IsNaN(devPoc) || double.IsNaN(compPoc) || double.IsNaN(shareBeyondPct)) return false;
			bool pocOk = side > 0 ? devPoc >= compPoc : devPoc <= compPoc;
			return pocOk && shareBeyondPct >= volBeyondPct;
		}

		public static bool NodeBeyond(int side, double edge, double w, IList<double> peaks)
		{
			if (peaks == null || !(w > 0)) return false;
			for (int i = 0; i < peaks.Count; i++)
			{
				double d = side > 0 ? peaks[i] - edge : edge - peaks[i];
				if (d > 0 && d <= w) return true;
			}
			return false;
		}

		/// <summary>Validate all PS-01 spec 02 §8 inputs. Returns empty list when valid; non-empty triggers Error + no trades.</summary>
		public static List<string> Validate(
			int compositeSessions, double balanceOverlapPct,
			int acceptL, int acceptS, int deltaL, int deltaS,
			double holdWL, double holdWS,
			int stopBufL, int stopBufS,
			double targetWL, double targetWS,
			int destOffL, int destOffS,
			double beRL, double beRS,
			int failL, int failS,
			double volL, double volS,
			int startHhmm, int endHhmm, int flatHhmm,
			int newsExitMinutes, double riskPct,
			double maxTradePct, double outlierPct, int noEntryMin)
		{
			var e = new List<string>();
			if (compositeSessions != 3 && compositeSessions != 5) e.Add("CompositeSessions must be 3 or 5");
			if (!(balanceOverlapPct > 0 && balanceOverlapPct <= 1.0)) e.Add("BalanceOverlapPct must be in (0, 1] (fraction, e.g. 0.6 = 60%)");
			if (acceptL < 1 || acceptL > 3 || acceptS < 1 || acceptS > 3) e.Add("AcceptClosesLong/Short must be in {1, 2, 3}");
			if (deltaL < 1 || deltaS < 1) e.Add("DeltaMinTicksLong/Short must be >= 1");
			if (!(holdWL > 0 && holdWS > 0)) e.Add("HoldWLong/Short must be > 0");
			if (stopBufL < 0 || stopBufL > 4 || stopBufS < 0 || stopBufS > 4) e.Add("StopBufferTicksLong/Short must be in 0..4");
			if (!(targetWL > 0 && targetWS > 0)) e.Add("TargetWLong/Short must be > 0");
			if (destOffL < 0 || destOffL > 8 || destOffS < 0 || destOffS > 8) e.Add("DestOffsetTicksLong/Short must be in 0..8");
			if (double.IsNaN(beRL) || double.IsInfinity(beRL) || beRL < 0 || double.IsNaN(beRS) || double.IsInfinity(beRS) || beRS < 0) e.Add("BreakEvenRLong/Short must be >= 0");
			if (failL < 1 || failL > 3 || failS < 1 || failS > 3) e.Add("FailClosesLong/Short must be in 1..3");
			if (!(volL > 0 && volL <= 1.0 && volS > 0 && volS <= 1.0)) e.Add("VolBeyondPctLong/Short must be in (0, 1] (fraction, e.g. 0.25 = 25%)");
			if (!ValidHhmm(startHhmm) || !ValidHhmm(endHhmm) || !ValidHhmm(flatHhmm)) e.Add("EntryStartHHMM, EntryEndHHMM and FlatHHMM must be valid HHMM");
			else if (!(Minutes(startHhmm) < Minutes(endHhmm) && Minutes(endHhmm) < Minutes(flatHhmm))) e.Add("require EntryStartHHMM < EntryEndHHMM < FlatHHMM");
			if (newsExitMinutes < 0) e.Add("NewsExitMinutes must be >= 0");
			if (!(riskPct > 0 && riskPct <= RiskPctMax)) e.Add("RiskPct must be in (0, " + Num(RiskPctMax) + "] (fraction, e.g. 0.01 = 1%)");
			if (!(maxTradePct > 0 && maxTradePct <= 1.0)) e.Add("MaxSingleTradeNetProfitPct must be in (0, 1] (fraction, e.g. 0.1 = 10%)");
			if (!(outlierPct > 0 && outlierPct <= 1.0)) e.Add("OutlierRemovalPct must be in (0, 1] (fraction, e.g. 0.01 = 1%)");
			if (noEntryMin < 0) e.Add("NoEntryMinutesBeforeFlat must be >= 0");
			return e;
		}

		public static string Num(double v) { return double.IsNaN(v) ? "NaN" : v.ToString("0.########", CultureInfo.InvariantCulture); }
	}
}

#if !PS01_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _PS_01_BalanceBreakPullback : _VolumeProfileFuturesBase
	{
		// Spec 02 §8.1: nested typed enums; ESingleLotMode and ESizingMode are reused from shared top-level types.
		public enum ESide { Both, LongOnly, ShortOnly }
		public enum EStopMode { BalancePoc, HlPivot }
		public enum ETargetMode { BalanceWidth, NextHvn, TrailEx05 }
		public enum ERunnerTarget { TrailOnly, NearestDestination }
		public enum EControlArm { None, RandomEntry, ShiftLevels, DelayEntryBars }
		public enum EAcceptancePolicy { CatalogueDefault, BigWinnerTrend }

		private const string ID = "PS-01";
		// M-PORT: the portfolio family (Batch 1 Portfolio Trader run published family() empty); PS = the profile-structure family.
		protected override string PortfolioFamily { get { return "PS"; } }
		private const string RulesVersion = "spec02-rev1.7";
		private const string SizeZeroReason = "size 0 (sizer)";

		// ---- Spec 02 §8.1 & §8.2 Inputs (all percentage inputs are 0-1 fractions) ----
		[Input] public ESide Side { get; set; }
		[Input] public int CompositeSessions { get; set; }
		[Input] public double BalanceOverlapPct { get; set; }
		[Input] public int AcceptClosesLong { get; set; }
		[Input] public int AcceptClosesShort { get; set; }
		[Input] public int DeltaMinTicksLong { get; set; }
		[Input] public int DeltaMinTicksShort { get; set; }
		[Input] public double HoldWLong { get; set; }
		[Input] public double HoldWShort { get; set; }
		[Input] public EStopMode StopMode { get; set; }
		[Input] public int StopBufferTicksLong { get; set; }
		[Input] public int StopBufferTicksShort { get; set; }
		[Input] public ETargetMode TargetMode { get; set; }
		[Input] public double TargetWLong { get; set; }
		[Input] public double TargetWShort { get; set; }
		[Input] public ERunnerTarget RunnerTarget { get; set; }
		[Input] public int DestOffsetTicksLong { get; set; }
		[Input] public int DestOffsetTicksShort { get; set; }
		[Input] public ESingleLotMode SingleLotMode { get; set; }
		[Input] public double BreakEvenRLong { get; set; }
		[Input] public double BreakEvenRShort { get; set; }
		[Input] public int FailClosesLong { get; set; }
		[Input] public int FailClosesShort { get; set; }
		[Input] public bool AcceptFlowCheck { get; set; }
		[Input] public double VolBeyondPctLong { get; set; }
		[Input] public double VolBeyondPctShort { get; set; }
		[Input] public int EntryStartHHMM { get; set; }
		[Input] public int EntryEndHHMM { get; set; }
		[Input] public int FlatHHMM { get; set; }
		[Input] public int NewsExitMinutes { get; set; }

		// #159 / T-SR2 shared three-cap sizer Inputs (Prog §7.8.1 item 9)
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		[Input] public EControlArm ControlArm { get; set; }
		[Input] public EAcceptancePolicy AcceptancePolicy { get; set; }
		[Input] public double MaxSingleTradeNetProfitPct { get; set; }
		[Input] public double OutlierRemovalPct { get; set; }
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }

		public _PS_01_BalanceBreakPullback(object _ctx) : base(_ctx)
		{
			Side = ESide.Both;
			CompositeSessions = 3;
			BalanceOverlapPct = 0.6;
			AcceptClosesLong = 2; AcceptClosesShort = 2;
			DeltaMinTicksLong = 2; DeltaMinTicksShort = 2;
			HoldWLong = 0.25; HoldWShort = 0.25;
			StopMode = EStopMode.BalancePoc;
			StopBufferTicksLong = 1; StopBufferTicksShort = 1;
			TargetMode = ETargetMode.BalanceWidth;
			TargetWLong = 1.0; TargetWShort = 1.0;
			RunnerTarget = ERunnerTarget.NearestDestination;
			DestOffsetTicksLong = 2; DestOffsetTicksShort = 2;
			SingleLotMode = ESingleLotMode.ExitAtT1;
			BreakEvenRLong = 1.0; BreakEvenRShort = 1.0;
			FailClosesLong = 1; FailClosesShort = 1;
			AcceptFlowCheck = false;
			VolBeyondPctLong = 0.25; VolBeyondPctShort = 0.25;
			EntryStartHHMM = 945; EntryEndHHMM = 1430; FlatHHMM = 1555;
			NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap;
			AllocationPct = _PortSize.AllocationPctClassDefault;
			RiskPct = _PortSize.RiskPctDefault;
			MaxAdvPct = _PortSize.MaxAdvPctDefault;
			FixedContracts = _PortSize.FixedContractsDefault;
			AdvDataStream = _PortSize.AdvDataStreamDefault;
			ControlArm = EControlArm.None;
			AcceptancePolicy = EAcceptancePolicy.CatalogueDefault;
			MaxSingleTradeNetProfitPct = 0.1;
			OutlierRemovalPct = 0.01;
			NoEntryMinutesBeforeFlat = 25;
		}

		// ---- Orders ----
		private IOrderPriced m_leStp, m_seStp;

		// ---- Run state ----
		private bool m_invalid, m_cfgLogged;
		private int m_sig = 1;            // 5-minute signal stream (Data1 if 5m, else Data2)
		private int m_floorTicks;
		private bool m_floorResolved;     // Ettienne 2026-12-20 (all signals): resolved once per run via optionalCostFloor(1)
		private int m_sigSeen = -1;

		// ---- Daily setup & acceptance state (protected fields preserved for _A2_15_LegSkew / _TS_04_CLGCPit) ----
		private DateTime m_day = DateTime.MinValue;
		private bool m_setupOk, m_done;
		protected int m_side;
		protected double m_vah, m_val, m_w;
		private double m_poc;
		protected DateTime m_acceptTime = DateTime.MinValue;
		private double m_acceptDelta;
		private int? m_v;
		private int m_upCount, m_dnCount;
		private bool m_vAgainstLongLogged, m_vAgainstShortLogged, m_blackoutLogged, m_newsLogged;
		private int m_delayLeft = -1, m_delaySide;
		private readonly List<double> m_hvnLow = new List<double>();
		private readonly List<double> m_hvnHigh = new List<double>();
		private readonly List<double> m_hvnPeaks = new List<double>();
		private readonly List<double> m_lvnPeaks = new List<double>();

		// ---- Pending stop & open trade state ----
		private bool m_inTrade, m_armedEntry, m_needPlan;
		private double m_trigger = double.NaN, m_structuralStop = double.NaN, m_widened = double.NaN, m_t1 = double.NaN, m_dest = double.NaN;
		private double m_hlPrice = double.NaN;
		private DateTime m_hlConfirmTime = DateTime.MinValue;
		private int m_restQty, m_failCount, m_tradeQty;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR;
		private double m_trailLevel = double.NaN, m_lastStopLogged = double.NaN;
		private bool m_t1Logged, m_beLogged, m_t1Filled, m_t1Skipped;
		private string m_trailBasis = "";
		private DateTime m_entryBarClose = DateTime.MinValue, m_cutoffLogDay = DateTime.MinValue;

		protected override void Create()
		{
			base.Create();
			GxOrderPrefix = "PS01"; createGxOrders();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;
			PriceActionConfig.enabled = true;         // HL/LH entry trigger + EX-05 trail; dataStream set in StartCalc
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;
			InstrumentConfig.applyCostFloor = true;   // M-INSTR M7 profile floor
			TrackNakedPoc = true;                     // RunnerTarget = NearestDestination reads NakedPocs(1)
			m_leStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "PS01LE", EOrderAction.Buy));
			m_seStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "PS01SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: first in StartCalc, before base.StartCalc
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   // Analyst MC17 (A2-13): re-apply over chart-saved Input
			TrackNakedPoc = true;
			m_sig = isFiveMinute(Bars) ? 1 : 2;
			PriceActionConfig.dataStream = m_sig;
			ControlMode = ControlArm == EControlArm.RandomEntry ? EControlMode.RandomEntry
				: ControlArm == EControlArm.ShiftLevels ? EControlMode.ShiftLevels
				: ControlArm == EControlArm.DelayEntryBars ? EControlMode.DelayEntryBars
				: EControlMode.None;
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);
			base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve once at startup so a symbol with no cost row logs its one Warning here
			List<string> bad = _Ps01Rules.Validate(
				CompositeSessions, BalanceOverlapPct,
				AcceptClosesLong, AcceptClosesShort, DeltaMinTicksLong, DeltaMinTicksShort,
				HoldWLong, HoldWShort, StopBufferTicksLong, StopBufferTicksShort,
				TargetWLong, TargetWShort, DestOffsetTicksLong, DestOffsetTicksShort,
				BreakEvenRLong, BreakEvenRShort, FailClosesLong, FailClosesShort,
				VolBeyondPctLong, VolBeyondPctShort,
				EntryStartHHMM, EntryEndHHMM, FlatHHMM, NewsExitMinutes, RiskPct,
				MaxSingleTradeNetProfitPct, OutlierRemovalPct, NoEntryMinutesBeforeFlat);
			if (!Enum.IsDefined(typeof(ESide), Side)) bad.Add("Side is not a defined ESide");
			if (!Enum.IsDefined(typeof(EStopMode), StopMode)) bad.Add("StopMode is not a defined EStopMode");
			if (!Enum.IsDefined(typeof(ETargetMode), TargetMode)) bad.Add("TargetMode is not a defined ETargetMode");
			if (!Enum.IsDefined(typeof(ERunnerTarget), RunnerTarget)) bad.Add("RunnerTarget is not a defined ERunnerTarget");
			if (!Enum.IsDefined(typeof(ESingleLotMode), SingleLotMode)) bad.Add("SingleLotMode is not a defined ESingleLotMode");
			if (!Enum.IsDefined(typeof(EControlArm), ControlArm)) bad.Add("ControlArm is not a defined EControlArm");
			if (!Enum.IsDefined(typeof(EAcceptancePolicy), AcceptancePolicy)) bad.Add("AcceptancePolicy is not a defined EAcceptancePolicy");
			if (m_sig == 2)
			{
				IInstrument d2 = null;
				try { d2 = BarsOfData(2); } catch (Exception) { d2 = null; }
				if (!isFiveMinute(d2)) bad.Add("Data1 is not 5-minute and Data2 is missing or not 5-minute (spec 02 section 2: signal series is 5-minute)");
			}
			if (bad.Count > 0)
			{
				m_invalid = true;
				trace(ETraceLevel.Error, ID + " Error: invalid inputs, no trades this run: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_invalid = false; m_cfgLogged = false; m_sigSeen = -1; m_floorTicks = 0; m_floorResolved = false;
			m_day = DateTime.MinValue; m_setupOk = false; m_done = false; m_cutoffLogDay = DateTime.MinValue;
			m_side = 0; m_acceptTime = DateTime.MinValue; m_acceptDelta = 0;
			m_upCount = m_dnCount = 0; m_delayLeft = -1; m_delaySide = 0;
			clearPending();
			resetTrade();
		}

		private void clearPending()
		{
			m_armedEntry = false; m_needPlan = false;
			m_trigger = double.NaN; m_structuralStop = double.NaN; m_widened = double.NaN;
			m_t1 = double.NaN; m_dest = double.NaN; m_hlPrice = double.NaN;
			m_hlConfirmTime = DateTime.MinValue; m_restQty = 0;
		}

		private void disarmPending()
		{
			clearPending();
			if (GxArmed) exitDisarm();
		}

		private void resetTrade()
		{
			m_inTrade = false; m_failCount = 0; m_tradeQty = 0;
			m_trailLevel = double.NaN; m_lastStopLogged = double.NaN; m_oneR = 0;
			m_t1Logged = m_beLogged = m_t1Filled = m_t1Skipped = false; m_trailBasis = "";
			m_entryBarClose = DateTime.MinValue;
			GxInvalidate = false; GxTrailLow = double.NaN; GxTrailHigh = double.NaN;
		}

		private static bool isFiveMinute(IInstrument b)
		{
			try { return b != null && b.Info.Resolution.Type == EResolution.Minute && b.Info.Resolution.Size == 5; }
			catch (Exception) { return false; }
		}

		/// <summary>True once per closed bar of the 5m signal stream (Data1 when 5-minute, else Data2).</summary>
		private bool takeSignal()
		{
			if (m_sig == 1) { int b1 = Bars.CurrentBar; if (b1 == m_sigSeen) return false; m_sigSeen = b1; return true; }
			if (!IsExist(2)) { logMissingData("Data2"); return false; }
			if (BarsOfData(2).Status != EBarState.Close) return false;
			int bar = BarsOfData(2).CurrentBar;
			if (bar == m_sigSeen) return false;
			m_sigSeen = bar;
			return true;
		}

		private IInstrument Sig { get { return m_sig == 1 ? Bars : BarsOfData(2); } }

		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();
			DateTime day = GlobexDate(Bars.Time[0]);
			if (day != m_day) newDay(day);
			bool sig = takeSignal();
			int pos = StrategyInfo.MarketPosition;
			double tick = orderTick();   // rev 1.3 §4.14.2 item 1: MinMove / PriceScale (the order prices below are built from it)
			if (pos != 0 && !m_inTrade) onFill(pos);
			if (pos != 0) manage(sig, tick);
			GxMinutesToNews = minutesToNews();
			exitBar();
			if (pos != 0) { afterExitBar(); return; }
			if (m_inTrade) onFlat();
			// Fill-bar stop detection: resting entry filled and hit its fill-bar protective stop on the same bar
			if (m_armedEntry && !GxArmed) { clearPending(); m_done = true; return; }
			if (m_invalid || m_done || !m_setupOk) return;
			if (rollOn(1)) { skip("roll-window", "Data1 is on a roll: no entry today"); disarmPending(); m_done = true; return; }
			if (m_side == 0)
			{
				if (sig) evaluateAcceptance(day, tick);
				return;
			}
			evaluatePullbackAndPending(day, sig, tick);
		}

		// ---- Daily setup (§4 item 1) ----

		private void newDay(DateTime day)
		{
			m_day = day; m_done = false; m_setupOk = false;
			m_side = 0; m_acceptTime = DateTime.MinValue; m_acceptDelta = 0;
			m_upCount = m_dnCount = 0;
			m_vAgainstLongLogged = m_vAgainstShortLogged = m_blackoutLogged = m_newsLogged = false;
			m_delayLeft = -1; m_delaySide = 0;
			m_v = null;
			m_hvnLow.Clear(); m_hvnHigh.Clear(); m_hvnPeaks.Clear(); m_lvnPeaks.Clear();
			if (StrategyInfo.MarketPosition == 0) disarmPending();
			coverageWarn(day);
			int n = CompositeSessions;
			VpExtra comp = Composite(1, n);
			if (comp == null) { daySkip("no-composite", "no completed RTH composite of " + n + " sessions"); return; }
			m_vah = controlAdjustLevel(comp.vah); m_val = controlAdjustLevel(comp.val); m_poc = comp.poc; m_w = m_vah - m_val;
			foreach (Node h in comp.hvns) { m_hvnLow.Add(h.low); m_hvnHigh.Add(h.high); m_hvnPeaks.Add(h.peak); }
			foreach (Node l in comp.lvns) m_lvnPeaks.Add(l.peak);
			m_v = ValueMigrationScore(1, n, 0.10, 20, false);
			string d = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
			if (IsRollWindow(day) || rollOn(1)) { daySkip("roll-window", "Globex day " + d + " is a roll-window day"); return; }
			if (comp.crossesRoll) { daySkip("roll-warmup", "the " + n + "-session composite spans a roll splice"); return; }
			if (!IsBalanced(1, n, BalanceOverlapPct)) { daySkip("no-balance", "IsBalanced(1, " + n + ", " + _Ps01Rules.Num(BalanceOverlapPct) + ") false; VA overlap of the narrower, oldest pair first: " + overlapText(n)); return; }
			if (!(m_w > 0)) { daySkip("no-balance", "W(" + _Ps01Rules.Num(m_w) + ") not positive"); return; }
			m_setupOk = true;
			if (journalOn()) trace(ETraceLevel.Journal, ID + " DAY " + d + " W(" + _Ps01Rules.Num(m_w) + ") vah(" + _Ps01Rules.Num(m_vah)
				+ ") val(" + _Ps01Rules.Num(m_val) + ") poc(" + _Ps01Rules.Num(m_poc) + ") V(" + vText() + ")");
		}

		private void coverageWarn(DateTime day)
		{
			if (!traceOn(ETraceLevel.Warning)) return;
			_EventCalendar ev = null;
			try { ev = EventCalendar; } catch (Exception) { }
			if (ev == null || !ev.NoCoverage(day, EEventClassMask.Macro)) return;
			var kinds = new List<string>();
			var tier1 = new List<string>();
			foreach (EEventKind k in EventRules.TableKinds)
				if (ev.Coverage(k, day) == EEventCoverage.Unknown) { kinds.Add(k.ToString()); if (EventRules.DefaultTier(k) == EEventTier.T1) tier1.Add(k.ToString()); }
			trace(ETraceLevel.Warning, ID + " Warning: event calendar coverage gap on " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
				+ " kinds(" + (kinds.Count > 0 ? string.Join(",", kinds.ToArray()) : "engine disabled or table missing")
				+ ") tier1Blind(" + (tier1.Count > 0 ? string.Join(",", tier1.ToArray()) : "none") + "): trading allowed, the tier-1 blackout cannot see the missing releases");
		}

		private string overlapText(int n)
		{
			List<VpExtra> s = OwnCompletedProfiles(n);
			if (s == null || s.Count < 2) return "n/a";
			var hi = new List<double>(); var lo = new List<double>();
			for (int i = s.Count - 1; i >= 0; i--) { hi.Add(s[i].vah); lo.Add(s[i].val); }
			var parts = new List<string>();
			foreach (double f in _Ps01Rules.VaOverlaps(hi, lo)) parts.Add(_Ps01Rules.Num(Math.Round(f * 100.0, 1)) + "%");
			return string.Join(" ", parts.ToArray());
		}

		private double equityNow()
		{
			try { return equityBase(); } catch (Exception) { return double.NaN; }
		}

		private string vText() { return m_v.HasValue ? m_v.Value.ToString(CultureInfo.InvariantCulture) : "NaN"; }

		private void daySkip(string reason, string detail)
		{
			m_setupOk = false;
			skip(reason, detail);
		}

		private void skip(string reason, string detail)
		{
			if (journalOn()) trace(ETraceLevel.Journal, ID + " SKIP " + reason + ": " + detail);
			noteSkip(ID + " " + reason);
		}

		// ---- Phase 1: Break & acceptance (§4 item 2, §5a; shared cohort with PS-02) ----

		private void evaluateAcceptance(DateTime day, double tick)
		{
			IInstrument s = Sig;
			if (!isRthBar(s.Time[0])) { m_upCount = m_dnCount = 0; return; }
			double c = s.Close[0];
			double atr5 = averageTrueRange(s, 14);
			double dL = _Ps01Rules.Delta(tick, atr5, DeltaMinTicksLong);
			double dS = _Ps01Rules.Delta(tick, atr5, DeltaMinTicksShort);
			m_upCount = _Ps01Rules.AcceptStep(m_upCount, +1, c, m_vah, m_val, dL);
			m_dnCount = _Ps01Rules.AcceptStep(m_dnCount, -1, c, m_vah, m_val, dS);
			int cand = 0;
			if (ControlMode == EControlMode.RandomEntry) { if (controlRandomEntry() && m_v.HasValue && m_v.Value != 0) cand = m_v.Value > 0 ? +1 : -1; }
			else if (m_upCount >= AcceptClosesLong) cand = +1;
			else if (m_dnCount >= AcceptClosesShort) cand = -1;
			if (m_delayLeft > 0) { m_delayLeft--; if (m_delayLeft > 0) return; cand = m_delaySide; }
			if (cand == 0) return;
			TimeSpan et = ToEastern(s.Time[0]).TimeOfDay;
			if ((int)et.TotalMinutes < _Ps01Rules.Minutes(EntryStartHHMM)) return;   // before window: counters keep running
			double delta = cand > 0 ? dL : dS;
			int accept = cand > 0 ? m_upCount : m_dnCount;
			var ctx = setupContext(cand, delta, accept, c, s.Time[0]);
			bool aligned = m_v.HasValue && (cand > 0 ? m_v.Value >= 1 : m_v.Value <= -1);
			if (!aligned)
			{
				bool logged = cand > 0 ? m_vAgainstLongLogged : m_vAgainstShortLogged;
				if (!logged)
				{
					if (cand > 0) m_vAgainstLongLogged = true; else m_vAgainstShortLogged = true;
					skip("v-against", "side(" + cand + ") V(" + vText() + ")");
					logSignal("PS01", cand, c, double.NaN, ctx, false);
				}
				return;
			}
			if (!_Ps01Rules.InWindow(et, EntryStartHHMM, EntryEndHHMM))
			{
				m_done = true;
				skip("outside-window", "side(" + cand + ") signal close " + et.ToString(@"hh:mm", CultureInfo.InvariantCulture) + " ET after EntryEndHHMM(" + EntryEndHHMM + ")");
				logSignal("PS01", cand, c, double.NaN, ctx, false);
				return;
			}
			if (ControlMode == EControlMode.DelayEntryBars && m_delayLeft < 0 && controlAdjustDelayBars() > 0)
			{
				m_delayLeft = controlAdjustDelayBars(); m_delaySide = cand; return;
			}
			if (AcceptFlowCheck)
			{
				double devPoc, share; flowValues(cand, out devPoc, out share);
				if (!_Ps01Rules.FlowOk(cand, devPoc, m_poc, share, cand > 0 ? VolBeyondPctLong : VolBeyondPctShort))
				{
					m_done = true;
					skip("accept-flow", "side(" + cand + ") devPoc(" + _Ps01Rules.Num(devPoc) + ") compPoc(" + _Ps01Rules.Num(m_poc) + ") volBeyondPct(" + _Ps01Rules.Num(share) + ")");
					logSignal("PS01", cand, c, double.NaN, ctx, false);
					return;
				}
			}
			if ((Side == ESide.LongOnly && cand < 0) || (Side == ESide.ShortOnly && cand > 0))
			{
				m_done = true;
				skip("side-off", "Side(" + Side + ") side(" + cand + ")");
				logSignal("PS01", cand, c, double.NaN, ctx, false);
				return;
			}
			m_side = cand;
			m_acceptTime = s.Time[0];
			m_acceptDelta = delta;
			if (journalOn()) trace(ETraceLevel.Journal, ID + " SETUP " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " side(" + m_side + ") " + ctxText(ctx));
			logSignal("PS01", m_side, c, double.NaN, ctx, true);
		}

		// ---- Phase 2: Hold zone, HL/LH trigger & pending stop order lifecycle (§4 items 3-6, §5, §5a) ----

		private void evaluatePullbackAndPending(DateTime day, bool sig, double tick)
		{
			// 1. Window expiry check on every closed Data1 bar
			TimeSpan et = ToEastern(Bars.Time[0]).TimeOfDay;
			if (!isRthBar(Bars.Time[0]) || !_Ps01Rules.InWindow(et, EntryStartHHMM, EntryEndHHMM))
			{
				if (!double.IsNaN(m_trigger)) skip("trigger-expired", "side(" + m_side + ") trigger(" + _Ps01Rules.Num(m_trigger) + ") passed EntryEndHHMM(" + EntryEndHHMM + ")");
				else skip("no-hl", "side(" + m_side + ") no confirmed " + (m_side > 0 ? "HL" : "LH") + " before EntryEndHHMM(" + EntryEndHHMM + ")");
				disarmPending();
				m_done = true;
				return;
			}

			// 2. News exit window cancels working stop and uses the day's attempt (§5 News)
			if (newsWindow())
			{
				if (!m_newsLogged) { m_newsLogged = true; skip("news-window", "side(" + m_side + ") minutesTo(" + _Ps01Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + ")"); }
				disarmPending();
				m_done = true;
				return;
			}

			// 3. On closed 5m signal bars: check hold zone and HL/LH trigger (newer HL/LH replaces trigger & stop)
			if (sig)
			{
				IInstrument s = Sig;
				double holdW = m_side > 0 ? HoldWLong : HoldWShort;
				double hold = _Ps01Rules.HoldLevel(m_side, m_vah, m_val, holdW);
				if (_Ps01Rules.PullbackTooDeep(m_side, s.Low[0], s.High[0], hold))
				{
					skip("pullback-too-deep", "side(" + m_side + ") hold(" + _Ps01Rules.Num(hold) + ") low(" + _Ps01Rules.Num(s.Low[0]) + ") high(" + _Ps01Rules.Num(s.High[0]) + ")");
					disarmPending();
					m_done = true;
					return;
				}
				_PriceActionEngine pa = PriceActionEngine;
				if (pa != null && pa.IsWarm)
				{
					_Pivot pv = m_side > 0 ? (pa.NewPivotLow ? pa.LastLow(0) : null) : (pa.NewPivotHigh ? pa.LastHigh(0) : null);
					if (pv != null && pv.label == (m_side > 0 ? EPivotLabel.HL : EPivotLabel.LH))
					{
						if (!armNewTrigger(day, s, pv, tick)) return;
					}
				}
			}

			if (double.IsNaN(m_trigger)) return;

			// 4. EventBlackout (-2/+10 min tier-1): do not send/resend working stop during blackout
			if (EventBlackout)
			{
				if (!m_blackoutLogged) { m_blackoutLogged = true; skip("event-blackout", "side(" + m_side + ") tier-1 blackout -2/+10: resting stop paused"); }
				if (GxArmed) exitDisarm();
				m_armedEntry = false;
				m_needPlan = true;
				return;
			}

			// 5. Flat-by entry cutoff check
			if (!hostGate(m_side > 0))
			{
				disarmPending();
				return;
			}

			// 6. #159 shared three-cap sizer called on EVERY closed Data1 bar while stop is pending (re-arms M-PORT every bar)
			int q = proposeSize(m_side, m_trigger, m_structuralStop, m_widened);
			if (q < 1)
			{
				if (journalOn()) trace(ETraceLevel.Journal, ID + " SKIP " + SizeZeroReason + ": side(" + m_side + ") entry(" + _Ps01Rules.Num(m_trigger)
					+ ") widenedStop(" + _Ps01Rules.Num(m_widened) + ") riskPerContract($" + _Ps01Rules.Num(Math.Abs(m_trigger - m_widened) * Bars.Info.BigPointValue)
					+ ") equity($" + _Ps01Rules.Num(equityNow()) + ") RiskPct(" + _Ps01Rules.Num(RiskPct) + ")");
				noteSkip(ID + " " + SizeZeroReason);
				disarmPending();
				m_done = true;
				return;
			}

			string ordName = m_side > 0 ? "PS01LE" : "PS01SE";
			if (m_needPlan || q != m_restQty || !GxArmed)
			{
				configureGx(m_side, m_trigger, m_t1, m_dest, q);
				ExitMarket mkt = new ExitMarket();
				mkt.Tick = tick; mkt.FloorTicks = m_floorTicks;
				try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
				IInstrument s = Sig;
				mkt.EntryStop = m_structuralStop; mkt.SignalLow = s.Low[0]; mkt.SignalHigh = s.High[0];
				mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes();
				double gxStop = exitPlan(m_side > 0, m_trigger, m_structuralStop, q, mkt, ordName);
				if (double.IsNaN(gxStop))
				{
					skip("plan-rejected", "side(" + m_side + ") GX exitPlan rejected the plan");
					disarmPending();
					m_done = true;
					return;
				}
				m_widened = gxStop;
				m_restQty = q;
				m_needPlan = false;
				m_armedEntry = true;
				if (journalOn()) trace(ETraceLevel.Journal, ID + " ARM side(" + m_side + ") entry(" + _Ps01Rules.Num(m_trigger)
					+ ") stop(" + _Ps01Rules.Num(m_structuralStop) + ") widenedStop(" + _Ps01Rules.Num(gxStop)
					+ ") t1(" + _Ps01Rules.Num(m_t1) + ") dest(" + _Ps01Rules.Num(m_dest) + ") q(" + q
					+ ") hlPrice(" + _Ps01Rules.Num(m_hlPrice) + ") hlConfirmTime(" + m_hlConfirmTime.ToString("HH:mm", CultureInfo.InvariantCulture)
					+ ") stopMode(" + StopMode + ") targetMode(" + TargetMode + ")");
			}

			// 7. Send/re-send resting entry stop on every closed Data1 bar while pending (fixes PR #231 §14 item 7)
			if (m_side > 0) { if (hostGate(true)) m_leStp.Send(m_trigger, q); }
			else { if (hostGate(false)) m_seStp.Send(m_trigger, q); }
		}

		private bool armNewTrigger(DateTime day, IInstrument s, _Pivot pv, double tick)
		{
			bool lng = m_side > 0;   // GX spec rev 1.3 §4.14.4 steps 1-3: the stop entry the harder way, the structural and the widened stop away from it
			double trigger = roundPx(EPriceRole.StopEntry, lng, _Ps01Rules.TriggerPrice(m_side, s.High[0], s.Low[0], tick));
			int buf = m_side > 0 ? StopBufferTicksLong : StopBufferTicksShort;
			EPs01StopMode sm = StopMode == EStopMode.HlPivot ? EPs01StopMode.HlPivot : EPs01StopMode.BalancePoc;
			double structural = roundPx(EPriceRole.Stop, lng, _Ps01Rules.StructuralStop(m_side, sm, m_poc, pv.price, buf, tick));
			ensureFloor();
			// GX spec rev 1.3 §4.14.4 step 4: StopOk on the rounded structural stop before the widened-stop check
			if (!_Ps01Rules.StopOk(m_side, trigger, structural, tick))
			{
				double bpvS = 0; try { bpvS = Bars.Info.BigPointValue; } catch (Exception) { }
				skip("stop-beyond-entry", "side(" + m_side + ") trigger(" + _Ps01Rules.Num(trigger) + ") structuralStop(" + _Ps01Rules.Num(structural) + ") not at least 1 tick beyond the trigger"
					+ (double.IsNaN(structural) || double.IsInfinity(structural) ? " risk$/ct(n/a: no stop)" : !(m_side * (trigger - structural) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _Ps01Rules.Num(Math.Abs(trigger - structural) * bpvS) + ")"));
				disarmPending();
				m_done = true;
				return false;
			}
			double widened = roundPx(EPriceRole.Stop, lng, _Ps01Rules.Widen(m_side, trigger, structural, m_floorTicks * tick));
			if (!(m_side * (trigger - widened) > 0))
			{
				skip("invalid-stop", "side(" + m_side + ") trigger(" + _Ps01Rules.Num(trigger) + ") stop(" + _Ps01Rules.Num(widened) + ")" + (double.IsNaN(widened) || double.IsInfinity(widened) ? " risk$/ct(n/a: no stop)" : " risk$/ct(n/a: stop on the wrong side of the entry)"));
				disarmPending();
				m_done = true;
				return false;
			}
			double t1 = double.NaN, dest = double.NaN;
			int destOff = m_side > 0 ? DestOffsetTicksLong : DestOffsetTicksShort;
			if (TargetMode == ETargetMode.BalanceWidth)
			{
				t1 = roundPx(EPriceRole.Target, lng, _Ps01Rules.T1Level(m_side, m_vah, m_val, m_side > 0 ? TargetWLong : TargetWShort));   // GX spec rev 1.3 §4.14.4 step 5: targets away from the entry
				if (RunnerTarget == ERunnerTarget.NearestDestination)
				{
					dest = roundPx(EPriceRole.Target, lng, _Ps01Rules.NearestDestination(m_side, t1, destinations(m_side), tick, destOff));   // NaN (no destination) stays NaN
					if (double.IsNaN(dest) && traceOn(ETraceLevel.Info))
						trace(ETraceLevel.Info, ID + " Info: no runner destination beyond T1(" + _Ps01Rules.Num(t1) + "): trail only");
				}
			}
			else if (TargetMode == ETargetMode.NextHvn)
			{
				string hvnSkip;
				dest = roundPx(EPriceRole.Target, lng, _Ps01Rules.NextHvnTarget(m_side, trigger, widened, m_side > 0 ? m_hvnLow : m_hvnHigh, tick, destOff, out hvnSkip));
				if (hvnSkip != null)
				{
					skip(hvnSkip, "side(" + m_side + ") trigger(" + _Ps01Rules.Num(trigger) + ") widenedStop(" + _Ps01Rules.Num(widened) + ") nextHvn(" + _Ps01Rules.Num(dest) + ")");
					disarmPending();
					m_done = true;
					return false;
				}
			}
			if (!legSkewAllows(m_side))
			{
				skip("leg-skew", "side(" + m_side + ") legSkewAllows returned false");
				disarmPending();
				m_done = true;
				return false;
			}
			m_trigger = trigger;
			m_structuralStop = structural;
			m_widened = widened;
			m_t1 = t1;
			m_dest = dest;
			m_hlPrice = pv.price;
			m_hlConfirmTime = s.Time[0];
			m_needPlan = true;

			var ctx = triggerContext(m_side, trigger, widened, t1, dest, pv.price, s.Time[0]);
			logSignal("PS01-HL", m_side, trigger, widened, ctx, true);
			return true;
		}

		// ---- GX configuration & helpers (§5, §5a) ----

		private void configureGx(int side, double entry, double t1, double dest, int q)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			double beR = side > 0 ? BreakEvenRLong : BreakEvenRShort;
			if (beR > 0)
			{
				GxConfig.BreakEven = EBreakEven.AtTrigger;
				GxConfig.BreakEvenUnit = ETriggerUnit.RMultiple;
				GxConfig.BreakEvenValue = beR;
				GxConfig.BreakEvenOffsetTicks = 0;
			}
			else
			{
				GxConfig.BreakEven = EBreakEven.Off;
				GxConfig.BreakEvenOffsetTicks = 0;
			}
			if (TargetMode == ETargetMode.BalanceWidth)
			{
				GxConfig.TargetMode = PowerLanguage.Function.ETargetMode.ScaleOutThenRunner;
				GxConfig.T1Mode = ET1Mode.Trigger;
				GxConfig.T1Unit = ETriggerUnit.Points;
				GxConfig.T1Value = Math.Abs(t1 - entry);
				GxConfig.T1ScalePct = 0.5;
				GxConfig.FinalTargetUnit = ETriggerUnit.Points;
				GxConfig.FinalTargetValue = double.IsNaN(dest) ? 0 : Math.Abs(dest - entry);
				GxConfig.SingleLotMode = SingleLotMode;
				GxConfig.TrailMode = ETrailMode.BarExtreme;
				GxConfig.TrailStart = q == 1 && SingleLotMode == ESingleLotMode.RunnerOnly ? ETrailStart.Immediately : ETrailStart.AfterT1;
			}
			else if (TargetMode == ETargetMode.NextHvn)
			{
				GxConfig.TargetMode = PowerLanguage.Function.ETargetMode.SingleTarget;
				GxConfig.FinalTargetUnit = ETriggerUnit.Points;
				GxConfig.FinalTargetValue = Math.Abs(dest - entry);
				GxConfig.T1Value = 0;
				GxConfig.TrailMode = ETrailMode.None;
			}
			else // TrailEx05
			{
				GxConfig.TargetMode = PowerLanguage.Function.ETargetMode.None;
				GxConfig.T1Value = 0;
				GxConfig.FinalTargetValue = 0;
				GxConfig.TrailMode = ETrailMode.BarExtreme;
				GxConfig.TrailStart = ETrailStart.Immediately;
			}
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = flatByExchangeHhmm(FlatHHMM);
			GxConfig.MaxHoldDays = 0; GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;
			GxConfig.NewsExitMinutes = NewsExitMinutes > 0 ? NewsExitMinutes : 0;
			GxConfig.ExitControl = EExitControl.None;
		}

		/// <summary>Ettienne 2026-12-20 (all signals): resolve cost floor once per run via optionalCostFloor(1). No cost row = one startup Warning, floor 0 (stop unchanged); cost row = floor enforced; unknown floor on a row or invalid config = Error + throw.</summary>
		private void ensureFloor()
		{
			if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }
		}

		private List<double> destinations(int side)
		{
			var c = new List<double>(side > 0 ? m_hvnLow : m_hvnHigh);
			try { foreach (VpExtra e in NakedPocs(1)) if (e != null && e.poc > 0 && !e.crossesRoll) c.Add(e.poc); } catch (Exception) { }
			return c;
		}

		private void flowValues(int side, out double devPoc, out double sharePct)
		{
			devPoc = double.NaN; sharePct = double.NaN;
			VpExtra dev = null;
			try { dev = DevelopingExtra(1); } catch (Exception) { }
			if (dev == null) return;
			devPoc = dev.poc;
			double all = 0, beyond = 0;
			foreach (LevelVol l in dev.levels) { all += l.total; if (side > 0 ? l.price > m_vah : l.price < m_val) beyond += l.total; }
			sharePct = all > 0 ? beyond / all : double.NaN;
		}

		private Dictionary<string, string> setupContext(int side, double delta, int accept, double close, DateTime acceptTime)
		{
			double devPoc, share; flowValues(side, out devPoc, out share);
			double edge = side > 0 ? m_vah : m_val;
			var ctx = new Dictionary<string, string>();
			ctx["W"] = _Ps01Rules.Num(m_w);
			ctx["vah"] = _Ps01Rules.Num(m_vah);
			ctx["val"] = _Ps01Rules.Num(m_val);
			ctx["poc"] = _Ps01Rules.Num(m_poc);
			ctx["V"] = vText();
			ctx["delta"] = _Ps01Rules.Num(delta);
			ctx["acceptCount"] = accept.ToString(CultureInfo.InvariantCulture);
			ctx["acceptTime"] = acceptTime.ToString("HH:mm", CultureInfo.InvariantCulture);
			ctx["lvnBeyond"] = _Ps01Rules.NodeBeyond(side, edge, m_w, m_lvnPeaks) ? "1" : "0";
			ctx["hvnBeyond"] = _Ps01Rules.NodeBeyond(side, edge, m_w, m_hvnPeaks) ? "1" : "0";
			ctx["devPocVsCompPoc"] = _Ps01Rules.Num(double.IsNaN(devPoc) ? double.NaN : devPoc - m_poc);
			ctx["volBeyondPct"] = _Ps01Rules.Num(share);
			ctx["close"] = _Ps01Rules.Num(close);
			return ctx;
		}

		private Dictionary<string, string> triggerContext(int side, double trigger, double stop, double t1, double dest, double hlPrice, DateTime hlTime)
		{
			var ctx = new Dictionary<string, string>();
			ctx["W"] = _Ps01Rules.Num(m_w);
			ctx["vah"] = _Ps01Rules.Num(m_vah);
			ctx["val"] = _Ps01Rules.Num(m_val);
			ctx["V"] = vText();
			ctx["delta"] = _Ps01Rules.Num(m_acceptDelta);
			ctx["acceptTime"] = m_acceptTime == DateTime.MinValue ? "n/a" : m_acceptTime.ToString("HH:mm", CultureInfo.InvariantCulture);
			ctx["hlPrice"] = _Ps01Rules.Num(hlPrice);
			ctx["hlConfirmTime"] = hlTime.ToString("HH:mm", CultureInfo.InvariantCulture);
			ctx["trigger"] = _Ps01Rules.Num(trigger);
			ctx["stop"] = _Ps01Rules.Num(stop);
			ctx["t1"] = _Ps01Rules.Num(t1);
			ctx["dest"] = _Ps01Rules.Num(dest);
			ctx["stopMode"] = StopMode.ToString();
			ctx["targetMode"] = TargetMode.ToString();
			return ctx;
		}

		private static string ctxText(Dictionary<string, string> ctx)
		{
			var parts = new List<string>();
			foreach (var kv in ctx) parts.Add(kv.Key + "(" + kv.Value + ")");
			return string.Join(" ", parts.ToArray());
		}

		private int barMinutes()
		{
			try { if (Bars.Info.Resolution.Type == EResolution.Minute && Bars.Info.Resolution.Size > 0) return (int)Bars.Info.Resolution.Size; }
			catch (Exception) { }
			return m_sig == 1 ? 5 : 1;
		}

		private double minutesToNews()
		{
			if (NewsExitMinutes <= 0) return double.NaN;
			try { var e = EventCalendar; return e != null ? e.MinutesTo(EEventTier.T1) : double.NaN; }
			catch (Exception) { return double.NaN; }
		}

		private bool newsWindow()
		{
			return _Ps01Rules.InNewsExitWindow(minutesToNews(), NewsExitMinutes, barMinutes());
		}

		// ---- Trade management & exits (§5, §5a) ----

		private void onFill(int pos)
		{
			m_inTrade = true; m_done = true; m_armedEntry = false;
			m_side = pos > 0 ? +1 : -1;
			m_fill = StrategyInfo.AvgEntryPrice;
			m_mfe = 0; m_mae = 0;
			m_netAtEntry = NetProfit;
			m_entryBarClose = Bars.Time[0];
			m_failCount = 0;
			m_t1Logged = m_beLogged = m_t1Filled = m_t1Skipped = false;
			m_trailLevel = double.NaN; m_lastStopLogged = double.NaN; m_trailBasis = "";
			GxInvalidate = false; GxTrailLow = double.NaN; GxTrailHigh = double.NaN;
		}

		private void manage(bool sig, double tick)
		{
			double fav = m_side > 0 ? Bars.High[0] - m_fill : m_fill - Bars.Low[0];
			double adv = m_side > 0 ? m_fill - Bars.Low[0] : Bars.High[0] - m_fill;
			if (fav > m_mfe) m_mfe = fav;
			if (adv > m_mae) m_mae = adv;
			if (!sig) return;
			IInstrument s = Sig;
			// Failed-break invalidation: FailCloses consecutive closed 5m bars back inside value beyond delta
			double d = _Ps01Rules.Delta(tick, averageTrueRange(s, 14), m_side > 0 ? DeltaMinTicksLong : DeltaMinTicksShort);
			m_failCount = _Ps01Rules.FailStep(m_failCount, m_side, s.Close[0], m_vah, m_val, d);
			if (m_failCount >= (m_side > 0 ? FailClosesLong : FailClosesShort)) GxInvalidate = true;
			// EX-05 pivot trail (runner after T1 in BalanceWidth, or whole position in TrailEx05)
			if (TargetMode == ETargetMode.NextHvn) return;
			_PriceActionEngine pa = PriceActionEngine;
			if (pa == null || !pa.IsWarm) return;
			_Pivot pv = m_side > 0 ? (pa.NewPivotLow ? pa.LastLow(0) : null) : (pa.NewPivotHigh ? pa.LastHigh(0) : null);
			if (pv == null) return;
			EPs01PivotLabel k = pv.label == EPivotLabel.HL ? EPs01PivotLabel.HL : pv.label == EPivotLabel.LH ? EPs01PivotLabel.LH : EPs01PivotLabel.Other;
			if (!_Ps01Rules.Ex05Pivot(m_side, !pv.isHigh, k, pv.extremeTime, m_entryBarClose)) return;
			m_trailLevel = pv.price;
			setTrail(pv.price, "ex05-" + (m_side > 0 ? "HL" : "LH"));
		}

		private void setTrail(double level, string basis)
		{
			m_trailBasis = basis;
			if (m_side > 0) { GxTrailLow = level; GxTrailHigh = double.PositiveInfinity; }
			else { GxTrailHigh = level; GxTrailLow = double.NegativeInfinity; }
		}

		private void afterExitBar()
		{
			ExitPosition p = GxPosition;
			if (p == null) return;
			m_t1Filled = p.T1Filled; m_t1Skipped = p.T1Skipped;
			if (p.InitialRPrice > 0) m_oneR = p.InitialRPrice;
			if (p.Qty > 0) m_tradeQty = p.Qty;
			if (!journalOn()) return;
			if (!m_t1Logged && p.T1Filled) { m_t1Logged = true; trace(ETraceLevel.Journal, ID + " T1 side(" + m_side + ") qty(" + p.T1Qty + ") px(" + _Ps01Rules.Num(p.T1Level) + ")"); }
			if (!m_beLogged && p.BeDone) { m_beLogged = true; trace(ETraceLevel.Journal, ID + " BE side(" + m_side + ") stop(" + _Ps01Rules.Num(p.Stop) + ")"); }
			if (p.TrailOn && m_trailBasis.Length > 0 && !double.IsNaN(m_lastStopLogged) && p.Stop != m_lastStopLogged)
				trace(ETraceLevel.Journal, ID + " TRAIL side(" + m_side + ") stop(" + _Ps01Rules.Num(p.Stop) + ") basis(" + m_trailBasis + " " + _Ps01Rules.Num(m_trailLevel) + ")");
			m_lastStopLogged = p.Stop;
		}

		private void onFlat()
		{
			string reason = GxLastCloseReason ?? "";
			string r = reason == "INVALIDATE" ? "INVALIDATION" : reason;
			if (string.IsNullOrEmpty(r)) r = Environment.ApplicationCode == EApplicationCode.Portfolio ? "MM" : "UNKNOWN";
			double pnl = NetProfit - m_netAtEntry;
			double rDollars = m_oneR * Bars.Info.BigPointValue * Math.Max(1, m_tradeQty);
			double px = lastExitPrice();
			if (r == "NEWS" && journalOn())
				trace(ETraceLevel.Journal, ID + " NEWS-EXIT t(" + Bars.Time[0].ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ") lead(" + NewsExitMinutes + ") pos(" + m_side + ") px(" + _Ps01Rules.Num(px) + ")");
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Ps01Rules.Num(px)
					+ ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") t1Filled(" + (m_t1Filled ? 1 : 0) + ") t1Skipped(" + (m_t1Skipped ? 1 : 0) + ")");
			clearPending();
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

		private void logCfg()
		{
			m_cfgLogged = true;
			ensureFloor();
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") stopMode(" + StopMode + ") targetMode(" + TargetMode
				+ ") runner(" + RunnerTarget + ") singleLot(" + SingleLotMode + ") policy(" + AcceptancePolicy
				+ ") maxTradePct(" + _Ps01Rules.Num(MaxSingleTradeNetProfitPct) + ") outlierPct(" + _Ps01Rules.Num(OutlierRemovalPct)
				+ ") costFloor(on) floorTicks(" + m_floorTicks + ") roll(" + RollDetection
				+ ") evtCoverage(" + (EventConfig.allowPartialCoverage ? "partial" : "strict")
				+ ") newsExitMin(" + (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off")
				+ ") holdoutCut(2025-01-01) detail(" + (m_sig == 1 ? "5m" : "1m") + ") signal(Data" + m_sig + " 5m)"
				+ " sizing(sizer " + SizingMode + " risk " + _Ps01Rules.Num(RiskPct * 100) + "% of equity, allocation and ADV caps: see SIZE Info config)"
				+ " beR(" + _Ps01Rules.Num(BreakEvenRLong) + "/" + _Ps01Rules.Num(BreakEvenRShort) + ")"
				+ " failedBreak(" + FailClosesLong + "/" + FailClosesShort + ") flow(" + (AcceptFlowCheck ? "on" : "off") + ") control(" + ControlArm + ")");
		}

		// A2-15 overrides this. The base returns true, so PS-01's orders are unchanged.
		protected virtual bool legSkewAllows(int side) { return true; }

		private bool entryCutoff()
		{
			bool open = !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat);
			if (open && etToExchangeHhmm(FlatHHMM) != gxRegularFlatByHhmm())
				open = !gxPastFlatCutoff(etToExchangeHhmm(FlatHHMM), NoEntryMinutesBeforeFlat);
			if (GxConfig.SessionExit == ESessionExit.HoldOvernight || open) return false;
			DateTime day = GlobexDate(Bars.Time[0]);
			if (day != m_cutoffLogDay) { m_cutoffLogDay = day; if (journalOn()) trace(ETraceLevel.Journal, "entry blocked: " + gxEntryCutoffNote(flatByExchangeHhmm(FlatHHMM), NoEntryMinutesBeforeFlat)); }
			noteSkip("entry window (flat-by)");
			return true;
		}

		private bool hostGate(bool buy)
		{
			if (entryCutoff()) return false;
			return true;
		}
	}
}
#endif
