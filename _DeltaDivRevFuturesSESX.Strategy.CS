using System;
using System.Drawing;
using System.Linq;
using PowerLanguage.Function;
using ATCenterProxy.interop;

namespace PowerLanguage.Strategy
{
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
	// Implementation: Entry: none (placeholder) (RB-46 / D-10). The rules below are the D-10 plan; the code lands in D10-2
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
	// Costs: the M-INSTR cost floor widens the stop (ES 14 / MES 20 / NQ 19 / MNQ 35 ticks); no fallback floor: an unknown floor writes one Error and every setup skips 'no-cost-floor'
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
	// Skip / flatten lines: 'CFG DDRSE ...' at the first closed bar; SKIP keys: warm-up, data series missing, profile stream not data1, no-cost-floor, session entry limit, roll day, stop wrong side, stop too wide, entry window (flat-by), flow recalc pending, order pending, size 0 (<bind>) (the sizer's own SIZE line); every host skip detail ends with risk$/ct(..) rule(..); own keys: lower high not stall, cvd across reset, no divergence, cvd not falling, chase, close not bearish, no target clears hurdle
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
	public class _DeltaDivRevFuturesSESX : _VolumeProfileFuturesBase
	{
		//constants


		//types


		//properties


		//attribute


		//interface methods
		public _DeltaDivRevFuturesSESX(object _ctx) : base(_ctx) { }

		protected override void Create()
		{
			base.Create();
		}

		protected override void StartCalc()
		{
			base.StartCalc();
			trace(ETraceLevel.Info, "StartCalc - Entry: none (placeholder) (RB-46)");

		}

		protected override void CalcBar()
		{
			base.CalcBar();
		}

		//methods


	}
}