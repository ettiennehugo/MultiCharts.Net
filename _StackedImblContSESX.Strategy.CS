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
	// Catalogue ID: none (owner variant of OF-01)
	// ID mapping: not applicable, root owner study (D-10 spec §2.1)
	// Name: Stacked-imbalance continuation, short
	// Header version: 1
	// Rules version: D-10 spec rev 1.5 (specs/d10-orderflow-strategies-spec.md §4; decisions §10 D1-D13, Ettienne 2026-12-08)
	// Study class: _StackedImblContSESX
	// File: _StackedImblContSESX.Strategy.CS
	// Stage: root
	// Owner approval: rules accepted 2026-12-08 (D-10 §10); results Not yet verified
	// Implementation: Entry: none (placeholder) (RB-46 / D-10). The rules below are the D-10 plan; the code lands in D10-3
	//
	// ## 2. Provenance
	// Source: Volume Profile Book 1 ch. 6.3 (the stub)
	// Taken from the source: the stub's Planned rules (D-10 spec §4)
	// Research assumption: self-calibrated level-volume floor (catalogue P70), state machine of D-10 §4.2-4.3 (overlapping inside bar, consecutive Arm B count, only a Fresh zone is replaced; §10 D8)
	//
	// ## 3. Hypothesis
	// Mechanism: a stack of sell imbalances marks initiative activity; the first retest of that zone tends to hold and continue
	// Link: specs/trading-idea-catalogue.md OF-01 (L1509); specs/strategies/06-of-01-stacked-imbalance-retest.md
	//
	// ## 4. Trade walkthrough
	// Trigger: a closed bar with a run of >= 3 sell imbalances at 300 % (levels above the 70th percentile of recent ladder volume) creates a zone (highest sell run)
	// Management: Arm A: after a move of 1 ATR away, a later bar that dips into the zone, closes down and holds the zone high places a sell stop at its close; Arm B: on the 2nd consecutive bar touching the zone a sell limit rests at the zone middle; an order lives 3 bars or until the zone ends
	// Exit: GX stop two ticks beyond the zone high (widened to the cost floor), a 2 R target, or the RTH flat-by
	// Lifecycle: Create -> StartCalc (sizer, order flow) -> each closed bar (exitBar, CFG once, calibrator feed, zone state) -> arm -> fill -> GX -> flat-by -> next session (zones end at the Globex day change)
	//
	// ## 5. Timing
	// Signal evaluated: closed Data1 bars (zone creation on bar c, arms on bars after c)
	// Order sent: Arm A sell stop at the test bar close; Arm B sell limit at the zone middle (tick-rounded)
	// Can fill: the bar after it is sent, or any later bar it is resent for
	//
	// ## 6. Position and re-entry
	// Position: flat or one; no scale-in, no reversal; this class trades one side
	// Re-entry: MaxEntriesPerSession per Globex trading day (default 2); one entry per zone; each arm places at most one order per zone
	// Same session after a stop: yes, on a new zone, up to MaxEntriesPerSession
	//
	// ## 7. Instruments
	// Typical: CME index futures (@ES, @NQ, @MES, @MNQ)
	// Validated: Not yet verified
	//
	// ## 8. Data
	// Data1: same futures symbol, 5-minute (1-30 allowed), Build Volume On = Trade Volume
	// Data2: daily, same symbol: ADV20 for the sizer (AdvDataStream = 2)
	// Further series: optional Data3 HTF VWAP (not read by this pair's rules in v1)
	// Warmup: ceil(CalibSessions / 2) completed RTH sessions for the levelVol calibrator; 15 Data1 bars for ATR(14)
	//
	// ## 9. Entry and filters
	// All of these must be true: flat; RTH; a live zone; the arm's conditions (D-10 §4.3); before the entry cutoff; not a roll day; no recalc pending; q >= 1
	// Skip when: any of the above fails (SKIP lines, section 21)
	//
	// ## 10. Position sizing and risk
	// Size: the #159 sizer, q = proposeSize(side, entry, structural, widened) = min(qA allocation, qR risk on the widened stop, qV fraction of ADV20); FixedContracts in mechanics mode
	// Risk limit: RiskPct of equity on the cost-floor-widened stop (D-10 §10 D13); no other cap, no forced 1
	// Size is never shrunk to fit a stop: yes; q = 0 skips with the sizer's own 'size 0 (<bind>)' line
	//
	// ## 11. Orders, execution, and costs
	// Entry order: sell stop (Arm A) or sell limit (Arm B) named SICSE
	// Exit orders: embedded GX (GxOrderPrefix SICSE): the built-in fill-bar stop from exitPlan, then GX's working stop, single target and flat-by from exitBar
	// Fill assumption: MultiCharts backtest fills on a later bar; no Bar Magnifier for the acceptance runs
	// Costs: the M-INSTR cost floor widens the stop (ES 14 / MES 20 / NQ 19 / MNQ 35 ticks); no fallback floor: an unknown floor writes one Error and every setup skips 'no-cost-floor'
	//
	// ## 12. Trade management
	// While open: GX only (no break-even, no trail in v1, D-10 §2.7); the strategy sends no stop or target of its own
	//
	// ## 13. Exits
	// Hard stop: zone high + StopBufferTicks, widened to the cost floor
	// Target: TargetR (2.0) x R
	// Time exit: RTH flat-by
	// Invalidation: a trade above the zone high, ZoneMaxBars, a new Globex day or a roll ends the zone
	//
	// ## 14. Regimes
	// Suitable: initiative / trend sessions
	// Unsuitable: thin or chopping sessions with stale stacks
	//
	// ## 15. Dependencies
	// Base class: _VolumeProfileFuturesBase
	// Engines enabled: F-OF order flow (OrderFlowEnabled = true), #159 sizer, embedded GX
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
	// Default: 2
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
	// Interactions: HVN / VAH structural targets are not in v1 for this pair (D-10 §10 D8)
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
	// Default: High
	// Units: n/a
	// Range: _OrderFlow.FlowQuality
	// Effect: a signal value worse than this, Unavailable or Developing skips with 'flow quality'
	// Interactions: stacks need a ladder; TickRule imbalances are artefacts
	// Fixed or research-tuned: fixed (D-10 §10 D3)
	// Input: CvdReset
	// Purpose: cumulative delta reset, copied to FlowCfg.ResetMode
	// Default: Session
	// Units: n/a
	// Range: _OrderFlow.ResetMode (Session, Rth)
	// Effect: not read by this strategy (only DeltaDiv reads CVD)
	// Interactions: Not applicable
	// Fixed or research-tuned: fixed
	// Input: CalibSessions
	// Purpose: window of the self-calibrating percentiles, in completed RTH sessions
	// Default: 20
	// Units: completed RTH sessions
	// Range: >= 5
	// Effect: warm-up lasts ceil(CalibSessions / 2) completed sessions; the current session is never in the window
	// Interactions: D-10 §2.5 SessionPercentile
	// Fixed or research-tuned: fixed (D-10 §10 D7)
	// Input: Ratio
	// Purpose: diagonal imbalance ratio
	// Default: 3.0
	// Units: x diagonal
	// Range: >= 3 (engine floor)
	// Effect: a larger ratio finds fewer imbalances
	// Interactions: MinStack
	// Fixed or research-tuned: fixed
	// Input: MinStack
	// Purpose: consecutive imbalanced levels that make a stack
	// Default: 3
	// Units: levels
	// Range: >= 3 (engine floor)
	// Effect: a larger value finds fewer zones
	// Interactions: Ratio, LevelVolPctl
	// Fixed or research-tuned: fixed
	// Input: LevelVolPctl
	// Purpose: minimum level volume, as a percentile of recent ladder rows
	// Default: 0.7
	// Units: fraction (0 to 1, 1 = 100 %; a percentile as a fraction)
	// Range: 0-0.99
	// Effect: a higher value ignores thin levels
	// Interactions: levelVol calibrator, CalibSessions
	// Fixed or research-tuned: fixed
	// Input: EntryArm
	// Purpose: which entry arms may place an order
	// Default: Both
	// Units: n/a
	// Range: EStackArm (Both, ReturnTest, InsideTest)
	// Effect: ReturnTest = stub 2.1 only, InsideTest = stub 2.2 only
	// Interactions: AwayAtr, TestBarIndex
	// Fixed or research-tuned: fixed
	// Input: AwayAtr
	// Purpose: move away from the zone that arms the return test, in ATR(14) of the excursion bar
	// Default: 1.0
	// Units: x ATR(14) Data1
	// Range: > 0
	// Effect: a larger value needs a bigger excursion
	// Interactions: Arm A only
	// Fixed or research-tuned: fixed
	// Input: TestBarIndex
	// Purpose: the consecutive inside bar that places the Arm B limit
	// Default: 2
	// Units: n-th consecutive inside bar
	// Range: 2 or 3
	// Effect: 3 waits one more test bar
	// Interactions: Arm B only
	// Fixed or research-tuned: fixed
	// Input: ZoneMaxBars
	// Purpose: zone life after its creation bar
	// Default: 36
	// Units: bars
	// Range: >= 1
	// Effect: ends the zone and any order on it
	// Interactions: EntryValidBars (the shorter wins)
	// Fixed or research-tuned: fixed (D-10 §10 D8)
	// Input: EntryValidBars
	// Purpose: order life for the stop (Arm A) and the limit (Arm B)
	// Default: 3
	// Units: bars
	// Range: >= 1
	// Effect: a larger value keeps the order longer
	// Interactions: capped by the remaining zone life
	// Fixed or research-tuned: fixed
	// Input: StopBufferTicks
	// Purpose: stop distance beyond the zone extreme
	// Default: 2
	// Units: ticks
	// Range: >= 0
	// Effect: a larger buffer moves the stop away
	// Interactions: then widened to the cost floor
	// Fixed or research-tuned: fixed (D-10 §10 D8)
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
	// Evidence: Not yet verified. D-10 §7.2 Tier B: mechanics-only 2024 check with FlowSource = None (decided §10 D2)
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
	// journalArm name: SICSE (exitPlan)
	// logSignal tag: Not applicable
	// Skip / flatten lines: 'CFG SICSE ...' at the first closed bar; SKIP keys: warm-up, data series missing, profile stream not data1, no-cost-floor, session entry limit, roll day, stop wrong side, stop too wide, entry window (flat-by), flow recalc pending, order pending, size 0 (<bind>) (the sizer's own SIZE line); every host skip detail ends with risk$/ct(..) rule(..); own keys: no stack (count only), zone broken, zone expired, no away move, test bar not bearish, zone already has entry, zone replaced / zone active (count only), limit expired
	// How to turn logging on: engines manual §1.5 (TraceLevel Journal). Do not paste that section.
	//
	// ## 22. Notes
	// Stacks need a footprint ladder (Aggressor / McBidAsk / Quote / TickRule), so on minute-only history the study takes no entry (D-10 §7.2 Tier B).
	// Historical stub text (superseded by D-10 spec rev 1.0):
	//   Stacked imbalance continuation for futures trading. Discussed in Volume Profile Book 1 chapter 6.3.
	//   The strategy is discussed more in the context of scalping in the book so stick to shorter time frames.
	//   Data feeds:
	//    * Primary - candlestick 1-minute up to 30-minute time frame or contract based counts if you want to stay at the pace of the market movement.
	//    * [optional] Secondary - 30-minutes to 1/2/4 hours - this secondary timeframe will be used to determine confluence accross the primary data feed and the secondary data feed.
	//   Planned:
	//     1. Price sweep through at least a specific number of levels on the VP of imbalances between the bid/ask - creating a zone of support/resistance.
	//     2. Price either moves away or keeps on testing the zone without breaking the zone extreme high.
	//       2.1 If price moves away and returns to the zone testing it a stop entry is placed at the bar close if the bar fails to break the extreme high - the last close bar should also be bearish.
	//       2.2 If price keeps on testing inside the zone without breaking the extreme high a limit order entry is placed in the middle of the zone on the second/third bar testing the zone.
	//   Exit:
	//     * Stop loss goes above the zone high of the stacked imbalance high + a buffer.
	//     * Take profit goes by the given reward factor - typically keep this 1.5 to 3 range. TBD - Should you support HVN/VAH exits???
	public class _StackedImblContSESX : _VolumeProfileFuturesBase
	{
		//constants


		//types


		//properties


		//attribute


		//interface methods
		public _StackedImblContSESX(object _ctx) : base(_ctx) { }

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
