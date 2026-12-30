using System;
using System.Collections.Generic;
using System.Globalization;
using PowerLanguage.Function;

namespace PowerLanguage.Strategy
{
	/// <summary>D-10 spec §6.3: the DeltaDiv SESX target mode. Members carry explicit values (defaults are never implied by member order).</summary>
	public enum EDdrTarget { RMultiple = 0, Structural = 1 }

	// Research strategy header (sandbox/ResearchStrategyHeader.template.txt; standard docs/research-strategy-header.md).
	//
	// ## 1. Identity
	// Catalogue ID: none (owner variant of OF-05)
	// ID mapping: not applicable, root owner study (D-10 spec §2.1)
	// Name: Delta divergence reversal, short
	// Header version: 1
	// Rules version: D-10 spec rev 1.5 (specs/d10-orderflow-strategies-spec.md §6; decisions §10 D1-D13, Ettienne 2026-12-08)
	// Study class: _DeltaDivRevFuturesSESX
	// File: _DeltaDivRevFuturesSESX.Strategy.CS
	// Stage: root
	// Owner approval: rules accepted 2026-12-08 (D-10 §10); results Not yet verified
	// Implementation: D10-2; this file trades
	//
	// ## 2. Provenance
	// Source: Volume Profile Book 1 ch. 6.1 (the stub)
	// Taken from the source: the stub's Planned rules (D-10 spec §6)
	// Research assumption: CVD from the T-OF1 host CumDelta on Data1, not a Data2 delta chart (D-10 §10 D4); self-calibrated divergence threshold (§10 D3); #159 sizer and embedded GX instead of LELX's own sizing and raw orders
	//
	// ## 3. Hypothesis
	// Mechanism: price stalling at a high while cumulative delta falls shows aggressive selling into the high, which can precede a reversal
	// Link: specs/trading-idea-catalogue.md OF-05 (L1565)
	//
	// ## 4. Trade walkthrough
	// Trigger: the bar PivotStrength back is a swing high that is equal to or higher than the previous swing high in the same CVD period, CVD at the new high is lower than at the old one by at least one typical bar delta, CVD is still falling, the close is within 8 ticks of the high and bearish
	// Management: sell short market next bar; GX holds the stop and target
	// Exit: GX stop one tick above the swing high (widened to the cost floor), a 2 R target (or a structural level), or the RTH flat-by
	// Lifecycle: Create -> StartCalc (sizer, order flow) -> each closed bar (exitBar, CFG once, calibrator feed, swing state) -> entry -> GX -> flat-by; every swing becomes the reference for the next
	//
	// ## 5. Timing
	// Signal evaluated: closed Data1 bar t, swing confirmed at ago = PivotStrength
	// Order sent: sell short market next bar (planned entry = the signal close)
	// Can fill: the next bar's open
	//
	// ## 6. Position and re-entry
	// Position: flat or one; no scale-in, no reversal; this class trades one side
	// Re-entry: MaxEntriesPerSession per Globex trading day (default 0 = unlimited); every qualifying swing
	// Same session after a stop: yes
	//
	// ## 7. Instruments
	// Typical: CME index futures (@ES, @NQ, @MES, @MNQ)
	// Validated: Not yet verified
	//
	// ## 8. Data
	// Data1: same futures symbol, 1-minute (1-30 allowed), Build Volume On = Trade Volume
	// Data2: daily, same symbol: ADV20 for the sizer (AdvDataStream = 2); no delta chart is needed
	// Further series: optional Data3 HTF VWAP (not read in v1)
	// Warmup: ceil(CalibSessions / 2) completed RTH sessions for the absDelta calibrator; two swings in one CVD period
	//
	// ## 9. Entry and filters
	// All of these must be true: flat; RTH; swing high confirmed; stall or higher high; same CVD period; CVD values available, not truncated, final, quality <= MinFlowQuality; bearish divergence and momentum; no chase; bearish close (when required); before the entry cutoff; not a roll day; no recalc pending; q >= 1
	// Skip when: any of the above fails (SKIP lines, section 21)
	//
	// ## 10. Position sizing and risk
	// Size: the #159 sizer, q = proposeSize(side, entry, structural, widened) = min(qA allocation, qR risk on the widened stop, qV fraction of ADV20); FixedContracts in mechanics mode
	// Risk limit: RiskPct of equity on the cost-floor-widened stop (D-10 §10 D13); no other cap, no forced 1
	// Size is never shrunk to fit a stop: yes; q = 0 skips with the sizer's own 'size 0 (<bind>)' line
	//
	// ## 11. Orders, execution, and costs
	// Entry order: sell short market next bar named DDRSE
	// Exit orders: embedded GX (GxOrderPrefix DDRSE): the built-in fill-bar stop from exitPlan, then GX's working stop, single target and flat-by from exitBar
	// Fill assumption: MultiCharts backtest fills on a later bar; no Bar Magnifier for the acceptance runs
	// Costs: the M-INSTR cost floor widens the stop (ES 14 / MES 20 / NQ 19 / MNQ 35 ticks); a symbol with no cost row logs one Warning at startup and no cost floor applies, so the stop distance is unchanged (Ettienne 2026-12-16); any other unknown floor logs an Error and throws unknown-field:cost (#216)
	//
	// ## 12. Trade management
	// While open: GX only (no break-even, no trail in v1, D-10 §2.7); the strategy sends no stop or target of its own
	//
	// ## 13. Exits
	// Hard stop: swing high + StopBufferTicks, widened to the cost floor
	// Target: TargetR (2.0) x R, or with TargetMode = Structural the nearest level below the entry at least TargetR x R away
	// Time exit: RTH flat-by
	// Invalidation: Not applicable (market entry)
	//
	// ## 14. Regimes
	// Suitable: exhaustion highs in rotational sessions
	// Unsuitable: strong trend days
	//
	// ## 15. Dependencies
	// Base class: _VolumeProfileFuturesBase
	// Engines enabled: F-OF order flow (OrderFlowEnabled = true), #159 sizer, embedded GX; Own RTH profile only with TargetMode = Structural
	// Engine settings enabled: RollDetection = Table, RollTableFromProfile = true; FlowTickSource = FlowSource; FlowCfg.ResetMode = CvdReset
	//
	// ## 16. Pitfalls
	// Lookahead: closed bars only (Bars.Status Close); thresholds use completed sessions only; the prior profile is the last completed Own RTH window
	// Repaint: Not applicable (no level is revised after its bar closed)
	// Survivorship: Not applicable (continuous futures)
	// Rolls: RollDetection = Table from the M-INSTR profile; no entry on a roll day ('roll day'); a prior profile that spans a roll is not used; GX RollExit = FlattenBeforeSplice
	// Data quality: futures on Build Volume On = Tick Count stop at StartCalc with the VolumeBasisError Error (base guard, not caught)
	// Other: a recalculation restarts from StartCalc and every counter, calibrator and zone is rebuilt from empty (D-10 §2.2)
	//
	// ## 17. Parameters
	// Each exposed strategy parameter is its own [Input] property. No input class or protected config class for those parameters.
	// No description argument on [Input] was verified in this repo. This section is the description. Do not invent an attribute.
	// TraceLevel stays the base [Input] on _CustomSignal. The VP base inputs (Vwap1Type..Vwap3Type and the rest) are inherited, not redeclared.
	// Input: SizingMode / AllocationPct / RiskPct / MaxAdvPct / FixedContracts / AdvDataStream
	// Purpose: the #159 three-cap sizer inputs (q = min(qA, qR, qV)), passed to sizerNeeds before base.StartCalc
	// Default: ThreeCap / class default (0 = 0.5 on futures) / 0.01 / 0.2 of ADV20 / _PortSize.FixedContractsDefault / 2 (D-10 §10 D11: Data2 is the required daily stream)
	// Units: mode / fraction of equity (0 to 1, 1 = 100 %) / fraction of equity (0 to 1) / fraction of ADV20 (0 to 1) / contracts / Data index
	// Range: AllocationPct 0 < x <= 1; RiskPct 0 < x <= 1; MaxAdvPct 0 < x <= 1; FixedContracts >= 1; AdvDataStream a daily series, not Data1. Invalid values: the sizer's own Warning and default (#159)
	// Effect: q is the smallest of the allocation, risk and ADV caps; qR sizes on the cost-floor-widened stop with no separate 1 % skip (D-10 §10 D13). FixedContracts is a mechanics-only mode
	// Interactions: the size is never shrunk to fit a stop and there is no other cap; in Portfolio Trader M-PORT applies its own book rules
	// Fixed or research-tuned: fixed (programme overview §7.8.1)
	// Input: NoEntryMinutesBeforeFlat
	// Purpose: no new entry order this many minutes before the GX flat-by cutoff
	// Default: 25 (owner 2026-11-22)
	// Units: minutes
	// Range: >= 0 (negative = 0; 0 = off)
	// Effect: a larger value stops entries earlier in the session
	// Interactions: the flat-by comes from the M-INSTR regular-session row (flatByExchangeHhmm(-1))
	// Fixed or research-tuned: fixed
	// Input: MaxEntriesPerSession
	// Purpose: entries allowed per Globex trading day (fills counted by TradesToday)
	// Default: 0
	// Units: entries
	// Range: >= 0 (0 = unlimited)
	// Effect: once reached, setups skip with 'session entry limit' until the next Globex day
	// Interactions: a fill also ends its own setup (RestingEntry anchor)
	// Fixed or research-tuned: fixed (D-10 §10 D9)
	// Input: TargetR
	// Purpose: GX single target in R from the planned entry, R measured to the widened stop
	// Default: 2.0
	// Units: R
	// Range: > 0
	// Effect: a larger value puts the target further away
	// Interactions: TargetMode = Structural uses a level target instead (Points)
	// Fixed or research-tuned: fixed (D-10 §10 D5)
	// Input: ExitControl
	// Purpose: entry-only control arm: None, or GX FixedBars / RandomBars exits
	// Default: None
	// Units: n/a
	// Range: EExitControl
	// Effect: FixedBars closes the trade after the mapped ControlExitBars count; the stop stays active (GX journals CONTROL-BARS)
	// Interactions: ControlExitBarsM1..D1
	// Fixed or research-tuned: fixed
	// Input: ControlExitBarsM1 / ControlExitBarsM5 / ControlExitBarsM15 / ControlExitBarsH1 / ControlExitBarsD1
	// Purpose: bar counts for the control arm, picked by the nearest listed timeframe at or below Data1
	// Default: 30 / 12 / 8 / 6 / 5 (owner 2026-11-11, GX spec §4.9)
	// Units: bars
	// Range: >= 0 (0 = off for that timeframe)
	// Effect: read only when ExitControl is not None
	// Interactions: ExitControl
	// Fixed or research-tuned: fixed
	// Input: FlowSource
	// Purpose: order-flow tick source, copied to FlowTickSource in StartCalc
	// Default: DataLoader
	// Units: n/a
	// Range: EFlowTickSource (DataLoader, Iog, None)
	// Effect: None = BarUpDown only, no tick requests (the D-10 §7.2 mechanics runs; §10 D2: no dxFeed tick download)
	// Interactions: MinFlowQuality: BarUpDown is Low
	// Fixed or research-tuned: fixed
	// Input: MinFlowQuality
	// Purpose: worst order-flow quality a signal may use (lower is better)
	// Default: Medium
	// Units: n/a
	// Range: _OrderFlow.FlowQuality
	// Effect: a signal value worse than this, Unavailable or Developing skips with 'flow quality'
	// Interactions: TickRule or better; BarUpDown only when set to Low for research
	// Fixed or research-tuned: fixed (D-10 §10 D3)
	// Input: CvdReset
	// Purpose: cumulative delta reset, copied to FlowCfg.ResetMode
	// Default: Session
	// Units: n/a
	// Range: _OrderFlow.ResetMode (Session, Rth)
	// Effect: Session = Globex date; Rth = RTH bars and the other bars of a Globex date are separate periods
	// Interactions: the same-period rule of D-10 §6.2 item 4
	// Fixed or research-tuned: fixed
	// Input: CalibSessions
	// Purpose: window of the self-calibrating percentiles, in completed RTH sessions
	// Default: 20
	// Units: completed RTH sessions
	// Range: >= 5
	// Effect: warm-up lasts ceil(CalibSessions / 2) completed sessions; the current session is never in the window
	// Interactions: D-10 §2.5 SessionPercentile
	// Fixed or research-tuned: fixed (D-10 §10 D7)
	// Input: PivotStrength
	// Purpose: bars on each side of a swing high
	// Default: 3
	// Units: bars
	// Range: >= 1
	// Effect: a larger value confirms swings later
	// Interactions: same as LELX
	// Fixed or research-tuned: fixed
	// Input: EqualHighTicks
	// Purpose: a new swing high this far below the previous one still counts as a stall
	// Default: 1
	// Units: ticks
	// Range: >= 0
	// Effect: a larger value accepts lower highs
	// Interactions: mirror of LELX EqualLowTicks
	// Fixed or research-tuned: fixed
	// Input: DeltaFallMult
	// Purpose: CVD fall needed between the swings, as a multiple of the median |bar delta|
	// Default: 1.0
	// Units: x median |bar delta|
	// Range: >= 0
	// Effect: a larger value needs a stronger divergence
	// Interactions: absDelta calibrator, CalibSessions
	// Fixed or research-tuned: fixed (D-10 §10 D3)
	// Input: MaxEntryDistanceTicks
	// Purpose: largest drop of the close below the swing high (no chase)
	// Default: 8
	// Units: ticks
	// Range: >= 1
	// Effect: a larger value allows later entries
	// Interactions: same as LELX
	// Fixed or research-tuned: fixed
	// Input: StopBufferTicks
	// Purpose: stop distance above the swing high
	// Default: 1
	// Units: ticks
	// Range: >= 0
	// Effect: a larger buffer moves the stop away
	// Interactions: then widened to the cost floor
	// Fixed or research-tuned: fixed
	// Input: RequireBearishClose
	// Purpose: the signal bar must close below its open
	// Default: true
	// Units: n/a
	// Range: bool
	// Effect: false allows any close
	// Interactions: mirror of LELX RequireBullishClose
	// Fixed or research-tuned: fixed
	// Input: TargetMode
	// Purpose: R target or nearest structural level below the entry
	// Default: RMultiple
	// Units: n/a
	// Range: EDdrTarget (RMultiple, Structural)
	// Effect: Structural needs a level >= TargetR x R away, else 'no target clears hurdle'
	// Interactions: Structural switches on the Own RTH profile setup
	// Fixed or research-tuned: fixed (D-10 §10 D5 / D8)
	//
	// ## 18. Acceptance policy
	// Policy: catalogue-default
	// Predeclared before any result was read: yes, D-10 spec rev 1.5 and Ettienne's decisions D1-D13 (2026-12-08)
	// catalogue-default: judge this file by its catalogue kill, catalogue §2.3, and the A2 generic kill when the idea is A2-origin. The stricter stated rule decides. This header does not change the catalogue.
	// big-winner-trend: Not applied
	// big-winner-trend applies only when Policy is set to that name before any result is read, and only because the written premise is a few large winners. Then a hard gate of "largest winning trade <= 10% of profits" is not applied to this file. Other gates still apply. Cost-adjusted expectancy must stay positive after the largest 1% of winning trades are removed. Report original expectancy and trimmed expectancy. Write here, before the run, how many winning trades are removed when 1% is not a whole number.
	// Expectancy = win_rate * avg_win - loss_rate * avg_loss, on cost-adjusted trades. avg_win and avg_loss are both positive magnitudes. Define scratches before the run if any trade is neither a win nor a loss.
	//
	// ## 19. Validation
	// Status: Not yet verified
	// Evidence: Not yet verified. D-10 §7.2 Tier B / A-4: mechanics-only 2024 check with FlowSource = None (decided §10 D2)
	// Window used: 2024 data only (D-10 §7.2)
	// Holdout (W-M and W-D Jan 2025–Oct 2026; W-T last 125 sessions) stays unviewed. Do not put those results here.
	//
	// ## 20. Edge monitoring
	// A person reads this section. It does not place orders and it does not change parameters.
	// Expectancy: Not yet verified
	//   Formula: win_rate * avg_win - loss_rate * avg_loss, same cost model as section 11.
	// Observations: Not yet verified
	//   Catalogue M19 discusses sample error. A minimum count for this strategy is written here before incubation, or it stays Not yet verified.
	// Drift: Not yet verified
	//   Compare regime mix, fill versus system price, and costs with the tested profile. Numbers come from this strategy's own test, written down before incubation.
	// Warning: Not yet verified
	//   Warning means look. It is not an order.
	// Pause: Not yet verified
	//   Pause means stop new entries. Open positions keep the exits in section 13.
	// Review: Not yet verified
	//   Review means the owner looks before new entries resume.
	// Uncertainty: 2024-only data, mechanics checks first; the holdout stays sealed
	// No automatic retune. No autonomous live trading. A later parameter change is a new set, written offline.
	//
	// ## 21. Log diagnostics
	// journalArm name: DDRSE (exitPlan)
	// logSignal tag: Not applicable
	// Skip / flatten lines: 'CFG DDRSE ...' at the first closed bar; SKIP keys: warm-up, data series missing, profile stream not data1, session entry limit, roll day, stop wrong side, stop too wide, entry window (flat-by), flow recalc pending, order pending, size 0 (<bind>) (the sizer's own SIZE line); every host skip detail ends with risk$/ct(..) rule(..); own keys: lower high not stall, cvd across reset, no divergence, cvd not falling, chase, close not bearish, no target clears hurdle
	// How to turn logging on: engines manual §1.5 (TraceLevel Journal). Do not paste that section.
	//
	// ## 22. Notes
	// Asymmetry with _DeltaDivRevFuturesLELX (Data2 delta chart, own sizing, raw orders) is follow-up work (D-10 §10 D4, §8).
	// The stub's Exit line put the stop under the local high; for a short it is above it, corrected below (D-10 §2.1, §9 item 1).
	// Historical stub text (superseded by D-10 spec rev 1.0):
	//   Delta divergence reversal for futures trading. Discussed in Volume Profile Book 1 chapter 6.1.
	//   The strategy is discussed more in the context of scalping in the book so stick to shorter time frames.
	//   Data feeds:
	//    * Primary - candlestick 1-minute up to 30-minute time frame or contract based counts if you want to stay at the pace of the market movement.
	//    * Secondary - cumulative delta chart over the same timeframe as the primary chart.
	//    * [optional] Tertiary - 30-minutes to 1/2/4 hours - this tertiary timeframe will be used to determine confluence accross the primary data feed and the secondary data feed.
	//   Planned:
	//     1. Primary price is stalling out at a local high.
	//     2. Secondary cumulative delta is gaining bearish momentum.
	//   Exit:
	//     * Stop loss goes above the local high of the price move.
	//     * Take profit goes by the given reward factor - typically keep this 1.5 to 3 range. TBD - Should you support HVN/VAH exits???
	[IOGMode(IOGMode.Disabled)]
	public class _DeltaDivRevFuturesSESX : _VolumeProfileFuturesBase
	{
		// <rb-pure> D-10 §6.2 / §6.3: MC-free SE rules of the DeltaDiv short (DdrSeRules in tests/RootStrategyTests); mirror of LELX L442-592
		/// <summary>D-10 §6.2 item 1: High[k] is a swing high when it is a valid price and >= every High[i], i = 0..2k (highs[i] = High[i]).</summary>
		public static bool swingHighAt(double[] highs, int k)
		{
			if (highs == null || k < 1 || highs.Length < 2 * k + 1) return false;
			double h = highs[k];
			if (!(h > 0) || double.IsNaN(h) || double.IsInfinity(h)) return false;
			for (int i = 0; i <= 2 * k; i++) if (highs[i] > h) return false;
			return true;
		}

		/// <summary>D-10 §6.2 item 3: stall or higher high, High[k] >= prevHigh - EqualHighTicks x tick (a clearly lower high is no setup).</summary>
		public static bool stallOrHigherHigh(double swingHigh, double prevHigh, int equalHighTicks, double tick)
		{
			return swingHigh >= prevHigh - equalHighTicks * tick;
		}

		/// <summary>D-10 §6.2 item 4: the same-CVD-period rule. 0 = same period; 1 = Footprint(k) null; 2 = Footprint(prevAgo) null
		/// (both "flow quality", a missing footprint is not a reset); 3 = unequal ResetKey ("cvd across reset").</summary>
		public static int samePeriod(bool swingFootprintNull, bool prevFootprintNull, DateTime swingResetKey, DateTime prevResetKey)
		{
			if (swingFootprintNull) return 1;
			if (prevFootprintNull) return 2;
			return swingResetKey == prevResetKey ? 0 : 3;
		}

		/// <summary>D-10 §6.2 item 5 / §2.4: a CVD value is usable when available, not truncated, final and quality &lt;= MinFlowQuality
		/// (FlowQuality as its int value: lower is better).</summary>
		public static bool cvdUsable(bool available, bool truncated, bool developing, int quality, int minQuality)
		{
			return available && !truncated && !developing && quality <= minQuality;
		}

		/// <summary>D-10 §6.2 item 5: MinDeltaFall = DeltaFallMult x the absDelta calibrator median; NaN while the calibrator is not ready.</summary>
		public static double minDeltaFall(double deltaFallMult, double medianAbsDelta)
		{
			return double.IsNaN(medianAbsDelta) ? double.NaN : deltaFallMult * medianAbsDelta;
		}

		/// <summary>D-10 §6.2 item 5: bearish divergence, c_s &lt;= c_p - MinDeltaFall (higher price, lower CVD).</summary>
		public static bool bearishDivergence(double cvdSwing, double cvdPrev, double minFall)
		{
			return cvdSwing <= cvdPrev - minFall;
		}

		/// <summary>D-10 §6.2 item 5: momentum, c_0 &lt; c_s (CVD still falling after the swing).</summary>
		public static bool cvdFalling(double cvdNow, double cvdSwing)
		{
			return cvdNow < cvdSwing;
		}

		/// <summary>D-10 §6.2 item 6: no chase, Close[0] &lt;= High[k] and High[k] - Close[0] &lt;= MaxEntryDistanceTicks x tick.</summary>
		public static bool noChase(double close, double swingHigh, int maxEntryDistanceTicks, double tick)
		{
			return close <= swingHigh && swingHigh - close <= maxEntryDistanceTicks * tick;
		}

		/// <summary>D-10 §6.2 item 7: bearish close, Close[0] &lt; Open[0].</summary>
		public static bool bearishClose(double close, double open)
		{
			return close < open;
		}

		/// <summary>D-10 §6.3: structural stop High[k] + StopBufferTicks x tick (above the local high).</summary>
		public static double ddrStructuralStop(double swingHigh, int stopBufferTicks, double tick)
		{
			return swingHigh + stopBufferTicks * tick;
		}

		/// <summary>D-10 §6.3 Structural: the nearest level below the entry whose distance is >= TargetR x R (R = the widened stop distance).
		/// Non-positive or non-finite levels are left out. NaN when none qualifies ("no target clears hurdle").</summary>
		public static double structuralTarget(double entry, double riskDistance, double targetR, System.Collections.Generic.IList<double> levels)
		{
			double best = double.NaN;
			if (levels == null || !(riskDistance > 0)) return best;
			double need = targetR * riskDistance;
			foreach (double l in levels)
			{
				if (!(l > 0) || double.IsInfinity(l) || !(l < entry)) continue;
				if (entry - l < need - 1e-9) continue;
				if (double.IsNaN(best) || l > best) best = l;
			}
			return best;
		}

		/// <summary>D-10 §2.11 / §6.5: input range problems of the DeltaDiv short (null when every input is in range).
		/// NoEntryMinutesBeforeFlat is not checked: negative = 0 (gxPastFlatCutoff clamps it).</summary>
		public static string ddrInputProblem(int pivotStrength, int equalHighTicks, double deltaFallMult, int maxEntryDistanceTicks, int stopBufferTicks, double targetR, int maxEntriesPerSession, int calibSessions)
		{
			CultureInfo ci = CultureInfo.InvariantCulture;
			if (pivotStrength < 1) return "PivotStrength(" + pivotStrength.ToString(ci) + ") must be >= 1";
			if (equalHighTicks < 0) return "EqualHighTicks(" + equalHighTicks.ToString(ci) + ") must be >= 0";
			if (!(deltaFallMult >= 0) || double.IsInfinity(deltaFallMult)) return "DeltaFallMult(" + deltaFallMult.ToString("0.########", ci) + ") must be >= 0";
			if (maxEntryDistanceTicks < 1) return "MaxEntryDistanceTicks(" + maxEntryDistanceTicks.ToString(ci) + ") must be >= 1";
			if (stopBufferTicks < 0) return "StopBufferTicks(" + stopBufferTicks.ToString(ci) + ") must be >= 0";
			if (!(targetR > 0) || double.IsInfinity(targetR)) return "TargetR(" + targetR.ToString("0.########", ci) + ") must be > 0";
			if (maxEntriesPerSession < 0) return "MaxEntriesPerSession(" + maxEntriesPerSession.ToString(ci) + ") must be >= 0";
			if (calibSessions < 5) return "CalibSessions(" + calibSessions.ToString(ci) + ") must be >= 5";
			return null;
		}
		// </rb-pure>

		private const string ID = "DDRSE";
		private const bool BUY = false;
		private IOrderMarket m_entry;

		// D-10 §2.11 shared inputs (each strategy declares its own copy)
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public int MaxEntriesPerSession { get; set; }
		[Input] public double TargetR { get; set; }
		[Input] public EExitControl ExitControl { get; set; }
		[Input] public int ControlExitBarsM1 { get; set; }
		[Input] public int ControlExitBarsM5 { get; set; }
		[Input] public int ControlExitBarsM15 { get; set; }
		[Input] public int ControlExitBarsH1 { get; set; }
		[Input] public int ControlExitBarsD1 { get; set; }
		// D-10 §2.11 order-flow inputs
		[Input] public EFlowTickSource FlowSource { get; set; }
		[Input] public _OrderFlow.FlowQuality MinFlowQuality { get; set; }
		[Input] public _OrderFlow.ResetMode CvdReset { get; set; }
		[Input] public int CalibSessions { get; set; }
		// D-10 §6.5
		[Input] public int PivotStrength { get; set; }
		[Input] public int EqualHighTicks { get; set; }
		[Input] public double DeltaFallMult { get; set; }
		[Input] public int MaxEntryDistanceTicks { get; set; }
		[Input] public int StopBufferTicks { get; set; }
		[Input] public bool RequireBearishClose { get; set; }
		[Input] public EDdrTarget TargetMode { get; set; }

		// per-run state (all reset in StartCalc, D-10 §2.2 step 7; no static mutable state)
		private int m_lastBar;
		private bool m_cfgDone;
		private int m_floorTicks;
		private bool m_floorResolved;   // Ettienne 2026-12-16: the floor is resolved once at startup (optionalCostFloor)
		private bool m_streamBad, m_streamErrDone;
		private DateTime m_cutoffLogDay;
		private _OrderFlow.SessionPercentile m_absDelta;   // D-10 §6.2 item 5 calibrator, rebuilt in StartCalc
		private bool m_hasPrevSwing;
		private int m_prevSwingBar, m_lastSwingBar;
		private double m_prevSwingHigh;
		private int m_candBar, m_candSwingBar, m_candPrevBar, m_candPrevAgo;
		private double m_candSwingHigh, m_candPrevHigh;
		private int m_prevPosition;
		private bool m_armed;

		public _DeltaDivRevFuturesSESX(object _ctx) : base(_ctx)
		{
			SizingMode = ESizingMode.ThreeCap;
			AllocationPct = _PortSize.AllocationPctClassDefault;
			RiskPct = _PortSize.RiskPctDefault;
			MaxAdvPct = _PortSize.MaxAdvPctDefault;
			FixedContracts = _PortSize.FixedContractsDefault;
			AdvDataStream = 2;   // D-10 §10 D11: Data2 is the required daily stream
			NoEntryMinutesBeforeFlat = 25;
			MaxEntriesPerSession = 0;   // D-10 §10 D9: 0 = unlimited
			TargetR = 2.0;   // D-10 §10 D5
			ExitControl = EExitControl.None;
			ControlExitBarsM1 = 30; ControlExitBarsM5 = 12; ControlExitBarsM15 = 8; ControlExitBarsH1 = 6; ControlExitBarsD1 = 5;
			FlowSource = EFlowTickSource.DataLoader;
			MinFlowQuality = _OrderFlow.FlowQuality.Medium;   // D-10 §10 D3: TickRule or better
			CvdReset = _OrderFlow.ResetMode.Session;
			CalibSessions = 20;   // D-10 §10 D7
			PivotStrength = 3; EqualHighTicks = 1; DeltaFallMult = 1.0; MaxEntryDistanceTicks = 8; StopBufferTicks = 1;   // D-10 §6.5 (D3)
			RequireBearishClose = true;
			TargetMode = EDdrTarget.RMultiple;   // D-10 §10 D5 / D8: structural targets opt-in only
		}

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table;
			RollTableFromProfile = true;
			GxOrderPrefix = ID;
			createGxOrders();
			m_entry = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, ID, EOrderAction.SellShort));
			OrderFlowEnabled = true;   // D-10 §2.2: the T-OF1 host CVD (§10 D4)
		}

		protected override void StartCalc()
		{
			string bad = ddrInputProblem(PivotStrength, EqualHighTicks, DeltaFallMult, MaxEntryDistanceTicks, StopBufferTicks, TargetR, MaxEntriesPerSession, CalibSessions);
			if (bad != null)
			{
				string msg = ID + " Error: input out of range - " + bad + " (D-10 spec §6.5); no trades";
				traceAlways(ETraceLevel.Error, null, msg);
				throw new ArgumentException(msg);
			}
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // before base.StartCalc (D-10 §2.2 step 1)
			FlowTickSource = FlowSource;   // D-10 §2.2 step 2
			FlowCfg.ResetMode = CvdReset;
			if (TargetMode == EDdrTarget.Structural)
			{
				DevelopingSource = EDevelopingSource.Own;   // D-10 §2.2 step 3 / §6.3: Structural reads PriorRthProfile / RthProfile
				OwnProfileWindow = EOwnProfileWindow.Rth;
			}
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			base.StartCalc();   // Tick Count guard and INSTR build: loud, not caught
			m_lastBar = -1;
			m_cfgDone = false;
			m_floorTicks = 0; m_floorResolved = false;
			ensureFloor();   // Ettienne 2026-12-16: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			m_streamBad = TargetMode == EDdrTarget.Structural && DevProfileDataStream != 1; m_streamErrDone = false;
			m_cutoffLogDay = DateTime.MinValue;
			m_absDelta = new _OrderFlow.SessionPercentile(CalibSessions);
			m_hasPrevSwing = false; m_prevSwingBar = 0; m_lastSwingBar = 0; m_prevSwingHigh = double.NaN;
			m_candBar = -1; m_candSwingBar = 0; m_candPrevBar = 0; m_candPrevAgo = 0; m_candSwingHigh = double.NaN; m_candPrevHigh = double.NaN;
			m_prevPosition = 0; m_armed = false;
		}

		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (Bars.CurrentBar == m_lastBar) return;
			m_lastBar = Bars.CurrentBar;
			exitBar();   // GX working stop / target / flat-by after a fill, on every closed bar
			if (!m_cfgDone) { m_cfgDone = true; writeCfg(); }
			// state phase (every closed bar, never sends an order): fill tracking, swing state
			int pos = StrategyInfo.MarketPosition;
			if (m_armed && pos == 0 && m_prevPosition == 0) { exitDisarm(); m_armed = false; }   // the market entry did not fill: drop the still-flat GX arm
			if (pos != 0) m_armed = false;
			m_prevPosition = pos;
			advanceSwing();
			// decision phase (flat only)
			if (pos == 0 && m_candBar == Bars.CurrentBar) decide();
			feedCalibrator();   // after this bar's signal has been evaluated (D-10 §2.5)
		}

		/// <summary>Embedded GX uses the same non-throwing floor as the strategy (Ettienne 2026-12-16): 0 = no cost row, no widening.</summary>
		protected override int gxFloorTicks() { return optionalCostFloor(1); }

		protected override void StopCalc() { base.StopCalc(); }

		// ---- state phase ----

		/// <summary>D-10 §6.2 items 1-2 (mirror of LELX L442-511): confirm a swing high at ago = PivotStrength, keep a candidate when a previous
		/// swing exists, and remember every swing whether or not it trades.</summary>
		private void advanceSwing()
		{
			int k = PivotStrength;
			int span = 2 * k;
			if (Bars.CurrentBar < span) return;
			double[] highs = new double[span + 1];
			for (int i = 0; i <= span; i++) highs[i] = Bars.High[i];
			if (!swingHighAt(highs, k)) return;
			double swingHigh = highs[k];
			int swingBar = Bars.FullSymbolData.Current - k;
			if (swingBar < 1 || swingBar == m_lastSwingBar) { if (traceOn(ETraceLevel.Debug)) trace(ETraceLevel.Debug, "pivot duplicate swingBar(" + swingBar + ") lastSwingBar(" + m_lastSwingBar + ")"); return; }
			if (m_hasPrevSwing && swingBar <= m_prevSwingBar) { if (traceOn(ETraceLevel.Debug)) trace(ETraceLevel.Debug, "pivot not after previous swingBar(" + swingBar + ") prevSwingBar(" + m_prevSwingBar + ")"); return; }
			if (!m_hasPrevSwing)
			{
				if (traceOn(ETraceLevel.Debug)) trace(ETraceLevel.Debug, "pivot first swing bar(" + swingBar + ") high(" + _POCPullbackLELX.px(swingHigh) + ") no previous, chain armed");
				rememberSwing(swingBar, swingHigh);
				return;
			}
			int prevAgo = Bars.FullSymbolData.Current - m_prevSwingBar;
			if (prevAgo >= 0)
			{
				m_candBar = Bars.CurrentBar; m_candSwingBar = swingBar; m_candPrevBar = m_prevSwingBar; m_candPrevAgo = prevAgo;
				m_candSwingHigh = swingHigh; m_candPrevHigh = m_prevSwingHigh;
				if (traceOn(ETraceLevel.Debug)) trace(ETraceLevel.Debug, "swing confirm bar(" + swingBar + ") high(" + _POCPullbackLELX.px(swingHigh) + ") prevBar(" + m_prevSwingBar + ") prevHigh(" + _POCPullbackLELX.px(m_prevSwingHigh) + ") pos(" + StrategyInfo.MarketPosition + ")");
			}
			rememberSwing(swingBar, swingHigh);
		}

		private void rememberSwing(int swingBar, double swingHigh)
		{
			m_prevSwingBar = swingBar;
			m_prevSwingHigh = swingHigh;
			m_hasPrevSwing = true;
			m_lastSwingBar = swingBar;
		}

		/// <summary>D-10 §2.5 / §6.2 item 5: |BarDelta(0)| of a closed RTH Data1 bar with Quality &lt;= MinFlowQuality, never on a roll bar.</summary>
		private void feedCalibrator()
		{
			if (!IsRth() || rollOn(1)) return;
			_OrderFlow.FlowValue d = BarDelta(0);
			if (!d.IsAvailable || d.Developing || d.Quality > MinFlowQuality) return;
			m_absDelta.Add(tradingDayKey(Bars.Time[0]), Math.Abs(d.Value));
		}

		// ---- decision phase (flat only) ----

		/// <summary>D-10 §6.2 items 3-8 and §6.3 on the bar that confirmed a swing with a previous swing (mirror of LELX isDeltaDivergence).</summary>
		private void decide()
		{
			CultureInfo ci = CultureInfo.InvariantCulture;
			int k = PivotStrength, prevAgo = m_candPrevAgo;
			double tick = orderTick();   // GX spec rev 1.4 §4.14.2 item 1: the MinMove / PriceScale order-price tick (never the profile tick)
			double swingHigh = m_candSwingHigh, prevHigh = m_candPrevHigh;
			if (!stallOrHigherHigh(swingHigh, prevHigh, EqualHighTicks, tick))
			{
				logSkip("lower high not stall", _POCPullbackLELX.skipDetail("high(" + _POCPullbackLELX.px(swingHigh) + ") prevHigh(" + _POCPullbackLELX.px(prevHigh) + ")", double.NaN, "EqualHighTicks=" + EqualHighTicks.ToString(ci)));
				return;
			}
			_OrderFlow.FootprintBar fpS = Footprint(k), fpP = Footprint(prevAgo);
			int period = samePeriod(fpS == null, fpP == null, fpS != null ? fpS.ResetKey : DateTime.MinValue, fpP != null ? fpP.ResetKey : DateTime.MinValue);
			if (period == 1 || period == 2)
			{
				logSkip("flow quality", _POCPullbackLELX.skipDetail("footprint(" + (period == 1 ? k : prevAgo).ToString(ci) + ") null", double.NaN, "MinFlowQuality=" + MinFlowQuality.ToString()));
				return;
			}
			if (period == 3)
			{
				logSkip("cvd across reset", _POCPullbackLELX.skipDetail("swingKey(" + fpS.ResetKey.ToString("yyyy-MM-dd HH:mm:ss.fffffff", ci) + ") prevKey(" + fpP.ResetKey.ToString("yyyy-MM-dd HH:mm:ss.fffffff", ci) + ")", double.NaN, "CvdReset=" + CvdReset.ToString()));
				return;
			}
			_OrderFlow.FlowValue cS = CumDelta(k), cP = CumDelta(prevAgo), c0 = CumDelta(0);
			if (!cvdOk(cS, "swing") || !cvdOk(cP, "prev") || !cvdOk(c0, "now")) return;
			if (!m_absDelta.Ready)
			{
				logSkip("warm-up", _POCPullbackLELX.skipDetail("calibrator(absDelta) sessions(" + m_absDelta.CompletedSessions.ToString(ci) + "/" + m_absDelta.NeededSessions.ToString(ci) + ")", double.NaN, "CalibSessions=" + CalibSessions.ToString(ci)));
				return;
			}
			double minFall = minDeltaFall(DeltaFallMult, m_absDelta.Percentile(0.5));
			if (!bearishDivergence(cS.Value, cP.Value, minFall))
			{
				logSkip("no divergence", _POCPullbackLELX.skipDetail("cS(" + _POCPullbackLELX.px(cS.Value) + ") cP(" + _POCPullbackLELX.px(cP.Value) + ") need(" + _POCPullbackLELX.px(minFall) + ")", double.NaN, "DeltaFallMult=" + _POCPullbackLELX.px(DeltaFallMult)));
				return;
			}
			if (!cvdFalling(c0.Value, cS.Value))
			{
				logSkip("cvd not falling", _POCPullbackLELX.skipDetail("c0(" + _POCPullbackLELX.px(c0.Value) + ") cS(" + _POCPullbackLELX.px(cS.Value) + ")", double.NaN, "c0<cS"));
				return;
			}
			double close = Bars.Close[0];
			if (!noChase(close, swingHigh, MaxEntryDistanceTicks, tick))
			{
				logSkip("chase", _POCPullbackLELX.skipDetail("close(" + _POCPullbackLELX.px(close) + ") high(" + _POCPullbackLELX.px(swingHigh) + ")", double.NaN, "MaxEntryDistanceTicks=" + MaxEntryDistanceTicks.ToString(ci)));
				return;
			}
			if (RequireBearishClose && !bearishClose(close, Bars.Open[0]))
			{
				logSkip("close not bearish", _POCPullbackLELX.skipDetail("close(" + _POCPullbackLELX.px(close) + ") open(" + _POCPullbackLELX.px(Bars.Open[0]) + ")", double.NaN, "RequireBearishClose=true"));
				return;
			}
			if (traceOn(ETraceLevel.Debug)) trace(ETraceLevel.Debug, "div pass swingBar(" + m_candSwingBar + ") prevBar(" + m_candPrevBar + ") cS(" + _POCPullbackLELX.px(cS.Value) + ") cP(" + _POCPullbackLELX.px(cP.Value) + ") c0(" + _POCPullbackLELX.px(c0.Value) + ") need(" + _POCPullbackLELX.px(minFall) + ")");
			// item 8 gates
			if (!IsRth()) { logSkip("not RTH", _POCPullbackLELX.skipDetail("time(" + Bars.Time[0].ToString("yyyy-MM-dd HH:mm", ci) + ")", double.NaN, "RTH only")); return; }
			if (!IsExist(2)) { logMissingData("Data2 daily"); return; }
			ensureFloor();
			int entries = TradesToday;
			if (!_POCPullbackLELX.sessionEntryAllowed(entries, MaxEntriesPerSession))
			{
				logSkip("session entry limit", _POCPullbackLELX.skipDetail("entries(" + entries.ToString(ci) + ")", double.NaN, "MaxEntriesPerSession=" + MaxEntriesPerSession.ToString(ci)));
				return;
			}
			if (rollOn(1)) { logSkip("roll day", _POCPullbackLELX.skipDetail("Data1 is on a roll: no entry", double.NaN, "RollDetection=" + RollDetectionText(RollDetection))); return; }   // D-10 §2.9: the detail ends with risk$/ct(..) rule(..)
			if (entryCutoff()) return;
			double entry = close;   // GX spec rev 1.4 §4.14.3: a market entry carries no order price; its planned entry is the bar close, already on the grid
			double structural = roundPx(EPriceRole.Stop, BUY, ddrStructuralStop(swingHigh, StopBufferTicks, tick));   // GX spec rev 1.4 §4.14.4 step 2: Stop role, away from the entry
			// GX spec rev 1.4 §4.14.4 step 4: StopOk (at least 1 tick beyond the planned entry, tolerance 1e-6 x tick) on the rounded structural stop
			if (!_POCPullbackLELX.stopOk(BUY, entry, structural, tick)) { logSkip("stop wrong side", _POCPullbackLELX.skipDetail(BUY, entry, structural, "structural", Bars.Info.BigPointValue, "StopBufferTicks=" + StopBufferTicks.ToString(ci))); return; }
			double widened = roundPx(EPriceRole.Stop, BUY, _POCPullbackLELX.widenStop(BUY, entry, structural, m_floorTicks, tick));   // GX spec rev 1.4 §4.14.4 step 3: widen, then re-round (Stop role)
			if (!_POCPullbackLELX.stopOk(BUY, entry, widened, tick)) { logSkip("stop wrong side", _POCPullbackLELX.skipDetail(BUY, entry, widened, "widened", Bars.Info.BigPointValue, "CostFloorTicks=" + m_floorTicks.ToString(CultureInfo.InvariantCulture))); return; }
			double risk = _POCPullbackLELX.riskPerContract(entry, widened, Bars.Info.BigPointValue);
			double targetPts = double.NaN;
			if (TargetMode == EDdrTarget.Structural)
			{
				double level;
				if (!structuralLevel(entry, widened - entry, risk, out level)) return;
				level = roundPx(EPriceRole.Target, BUY, level);   // GX spec rev 1.4 §4.14.4 step 5: Target role, away from the entry (only moves it further past the hurdle)
				targetPts = entry - level;
			}
			if (RecalcPending) { noteSkip("flow recalc pending"); return; }
			int q = proposeSize(BUY ? 1 : -1, entry, structural, widened);   // q < 1: the sizer logged "size 0 (<bind>)" itself
			if (q < 1) return;
			m_entry.Send(q);
			armExit(entry, structural, q, targetPts);
			m_armed = true;
		}

		private bool cvdOk(_OrderFlow.FlowValue v, string which)
		{
			if (cvdUsable(v.IsAvailable, v.Truncated, v.Developing, (int)v.Quality, (int)MinFlowQuality)) return true;
			logSkip("flow quality", _POCPullbackLELX.skipDetail("cvd(" + which + ") src(" + v.Source.ToString() + ") q(" + v.Quality.ToString() + ") min(" + MinFlowQuality.ToString() + ")"
				+ (v.Truncated ? " truncated" : "") + (v.Developing ? " developing" : ""), double.NaN, "MinFlowQuality=" + MinFlowQuality.ToString()));
			return false;
		}

		/// <summary>D-10 §6.3 Structural: the nearest prior-RTH POC / VAL / HVN peak (prior profile usable only) or today's RTH POC / VAL below
		/// the entry, at least TargetR x R away. False after a skip.</summary>
		private bool structuralLevel(double entry, double riskDistance, double risk, out double level)
		{
			CultureInfo ci = CultureInfo.InvariantCulture;
			level = double.NaN;
			if (m_streamBad)
			{
				logSkip(m_streamErrDone ? ETraceLevel.Info : ETraceLevel.Error, "profile stream not data1",
					_POCPullbackLELX.skipDetail("DevProfileDataStream(" + DevProfileDataStream.ToString(ci) + ") must be 1", risk, "DevProfileDataStream=1"));
				m_streamErrDone = true;
				return false;
			}
			List<double> levels = new List<double>();
			VpExtra prior = PriorRthProfile();
			bool crosses = prior != null && profileCrossesRoll(prior);   // not prior.crossesRoll: buildOwnExtra never sets it (D-10 §2.3b item 4)
			if (_POCPullbackLELX.priorProfileProblem(prior == null, prior != null && prior.pocComplete, prior != null && prior.isPartial, crosses) == null)
			{
				levels.Add(prior.poc); levels.Add(prior.val);
				foreach (Node n in prior.hvns) levels.Add(n.peak);
			}
			VpExtra dev = RthProfile();
			if (dev != null) { levels.Add(dev.poc); levels.Add(dev.val); }
			level = structuralTarget(entry, riskDistance, TargetR, levels);
			if (double.IsNaN(level))
			{
				logSkip("no target clears hurdle", _POCPullbackLELX.skipDetail("levels(" + levels.Count.ToString(ci) + ") needTicks(" + _POCPullbackLELX.ticksOf(TargetR * riskDistance, orderTick()).ToString(ci) + ")", risk, "TargetR=" + _POCPullbackLELX.px(TargetR)));
				return false;
			}
			return true;
		}

		/// <summary>D-10 §2.6 item 2 (rev 1.10, Ettienne 2026-12-16): the M-INSTR cost floor through the shared optionalCostFloor(1). A symbol with no
		/// cost row at all logs one startup Warning and gets no floor (stop unchanged); a known floor is used as before; a symbol that has a cost row but
		/// an unknown floor, or no profile, still goes through requireCostFloor (Error + throw unknown-field:cost, #216). No fallback floor.</summary>
		private void ensureFloor()
		{
			if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }
		}

		/// <summary>No entry order on or after the flat-by cutoff minus NoEntryMinutesBeforeFlat (as _PS_10 entryCutoff).</summary>
		private bool entryCutoff()
		{
			if (!gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat)) return false;
			DateTime day = tradingDayKey(Bars.Time[0]);
			if (day != m_cutoffLogDay) { m_cutoffLogDay = day; if (journalOn()) trace(ETraceLevel.Journal, "entry blocked: " + gxEntryCutoffNote(-1, NoEntryMinutesBeforeFlat)); }
			noteSkip("entry window (flat-by)");
			return true;
		}

		/// <summary>D-10 §2.6 item 5 / §2.7 / §6.3: arm embedded GX on the signal bar. RMultiple: TargetR R; Structural: the level distance in Points.</summary>
		private void armExit(double entry, double structural, int q, double targetPts)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = ETargetMode.SingleTarget;
			if (TargetMode == EDdrTarget.Structural) { GxConfig.FinalTargetUnit = ETriggerUnit.Points; GxConfig.FinalTargetValue = targetPts; }
			else { GxConfig.FinalTargetUnit = ETriggerUnit.RMultiple; GxConfig.FinalTargetValue = TargetR; }
			GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = flatByExchangeHhmm(-1);
			GxConfig.MaxHoldDays = 0;
			GxConfig.RollExit = ERollExit.FlattenBeforeSplice;
			GxConfig.ExitControl = ExitControl;
			GxConfig.ControlExitBarsM1 = ControlExitBarsM1; GxConfig.ControlExitBarsM5 = ControlExitBarsM5; GxConfig.ControlExitBarsM15 = ControlExitBarsM15;
			GxConfig.ControlExitBarsH1 = ControlExitBarsH1; GxConfig.ControlExitBarsD1 = ControlExitBarsD1;
			exitPlan(BUY, entry, structural, q, market(structural), ID);
		}

		private ExitMarket market(double structural)
		{
			ExitMarket mkt = new ExitMarket();
			mkt.Tick = orderTick();
			try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			mkt.EntryStop = structural;
			mkt.SignalLow = Bars.Low[0]; mkt.SignalHigh = Bars.High[0];
			Resolution r = Bars.Info.Resolution;
			int size = (int)r.Size;
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = size; mkt.ResolutionLabel = size.ToString(CultureInfo.InvariantCulture) + " min";
			if (r.Type == EResolution.Hour) { mkt.BarMinutes = size * 60; mkt.ResolutionLabel = size.ToString(CultureInfo.InvariantCulture) + " hour"; }
			else if (r.Type == EResolution.Second) { mkt.BarKind = EGxBarKind.Second; mkt.ResolutionLabel = size.ToString(CultureInfo.InvariantCulture) + " sec"; }
			else if (r.Type == EResolution.Tick) { mkt.BarKind = EGxBarKind.Tick; mkt.ResolutionLabel = size.ToString(CultureInfo.InvariantCulture) + " tick"; }
			else if (r.Type != EResolution.Minute) { mkt.BarKind = EGxBarKind.Range; mkt.ResolutionLabel = size.ToString(CultureInfo.InvariantCulture) + " bars"; }
			return mkt;
		}

		/// <summary>D-10 §2.10: one CFG line at the first closed bar (typed values print through ToString; output only).</summary>
		private void writeCfg()
		{
			if (!traceOn(ETraceLevel.Info)) return;
			InstrumentProfile p = null;
			try { p = InstrumentProfileOf(1); } catch (Exception) { p = null; }
			string floor = p != null && p.cost.known && p.costFloorTicks > 0 ? p.costFloorTicks.ToString(CultureInfo.InvariantCulture) : "unknown";
			string htf = "off";
			if (Vwap2Active) htf = CurrentVwap2Stream == 3 ? "data3" : "ignored stream " + CurrentVwap2Stream.ToString(CultureInfo.InvariantCulture);
			ExitMarket mkt = market(double.NaN);
			string mapped; bool warn;
			GxConfig.ControlExitBarsM1 = ControlExitBarsM1; GxConfig.ControlExitBarsM5 = ControlExitBarsM5; GxConfig.ControlExitBarsM15 = ControlExitBarsM15;
			GxConfig.ControlExitBarsH1 = ControlExitBarsH1; GxConfig.ControlExitBarsD1 = ControlExitBarsD1;
			int n = ExitSession.ControlBars(GxConfig, mkt, out mapped, out warn);
			CultureInfo ci = CultureInfo.InvariantCulture;
			bool own = TargetMode == EDdrTarget.Structural;
			trace(ETraceLevel.Info, "CFG " + ID + " _DeltaDivRevFuturesSESX side(" + (BUY ? "long" : "short") + ") tf(" + mkt.ResolutionLabel + ")" + tickCfgFields()
				+ " data2(" + (IsExist(2) ? "daily" : "missing") + ") data3(" + (IsExist(3) ? BarsOfData(3).Info.Name : "none") + ")"
				+ " profile(" + (own ? "own-rth" : "default") + " src=" + DevelopingSource.ToString() + " window=" + OwnProfileWindow.ToString() + " ds=" + DevProfileDataStream.ToString(ci) + ")"
				+ " htfVwap(" + htf + ") flow(on src=" + FlowSource.ToString() + " minQ=" + MinFlowQuality.ToString() + " reset=" + CvdReset.ToString() + ") floor(" + floor + ")"
				+ " sizer(" + SizingMode.ToString() + " alloc=" + _POCPullbackLELX.px(AllocationPct) + " risk=" + _POCPullbackLELX.px(RiskPct) + " adv=" + _POCPullbackLELX.px(MaxAdvPct) + " advDs=" + AdvDataStream.ToString(ci) + ")"
				+ " gx(target=" + (own ? "level" : _POCPullbackLELX.px(TargetR) + "R") + " control=" + ExitControl.ToString() + "/" + n.ToString(ci) + " " + mapped + ")"
				+ " NoEntryMinutesBeforeFlat=" + NoEntryMinutesBeforeFlat.ToString(ci) + " MaxEntriesPerSession=" + MaxEntriesPerSession.ToString(ci) + " FixedContracts=" + FixedContracts.ToString(ci)
				+ " ControlExitBars=" + ControlExitBarsM1.ToString(ci) + "/" + ControlExitBarsM5.ToString(ci) + "/" + ControlExitBarsM15.ToString(ci) + "/" + ControlExitBarsH1.ToString(ci) + "/" + ControlExitBarsD1.ToString(ci)
				+ " CalibSessions=" + CalibSessions.ToString(ci) + " PivotStrength=" + PivotStrength.ToString(ci) + " EqualHighTicks=" + EqualHighTicks.ToString(ci) + " DeltaFallMult=" + _POCPullbackLELX.px(DeltaFallMult)
				+ " MaxEntryDistanceTicks=" + MaxEntryDistanceTicks.ToString(ci) + " StopBufferTicks=" + StopBufferTicks.ToString(ci) + " RequireBearishClose=" + (RequireBearishClose ? "true" : "false")
				+ " TargetMode=" + TargetMode.ToString() + " TargetR=" + _POCPullbackLELX.px(TargetR));
		}
	}
}
