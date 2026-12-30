using System;
using System.Collections.Generic;
using System.Globalization;
using PowerLanguage.Function;

namespace PowerLanguage.Strategy
{
	// Research strategy header (sandbox/ResearchStrategyHeader.template.txt; standard docs/research-strategy-header.md).
	//
	// ## 1. Identity
	// Catalogue ID: none (owner variant of OF-01)
	// ID mapping: not applicable, root owner study (D-10 spec §2.1)
	// Name: Stacked-imbalance continuation, long
	// Header version: 1
	// Rules version: D-10 spec rev 1.5 (specs/d10-orderflow-strategies-spec.md §4; decisions §10 D1-D13, Ettienne 2026-12-08)
	// Study class: _StackedImblContLELX
	// File: _StackedImblContLELX.Strategy.CS
	// Stage: root
	// Owner approval: rules accepted 2026-12-08 (D-10 §10); results Not yet verified
	// Implementation: D10-3; this file trades
	//
	// ## 2. Provenance
	// Source: Volume Profile Book 1 ch. 6.3 (the stub)
	// Taken from the source: the stub's Planned rules (D-10 spec §4)
	// Research assumption: self-calibrated level-volume floor (catalogue P70), state machine of D-10 §4.2-4.3 (overlapping inside bar, consecutive Arm B count, only a Fresh zone is replaced; §10 D8)
	//
	// ## 3. Hypothesis
	// Mechanism: a stack of buy imbalances marks initiative activity; the first retest of that zone tends to hold and continue
	// Link: specs/trading-idea-catalogue.md OF-01 (L1509); specs/strategies/06-of-01-stacked-imbalance-retest.md
	//
	// ## 4. Trade walkthrough
	// Trigger: a closed bar with a run of >= 3 buy imbalances at 300 % (levels above the 0.7 percentile fraction (70th percentile) of recent ladder volume) creates a zone (lowest buy run)
	// Management: Arm A: after a move of 1 ATR away, a later bar that dips into the zone, closes up and holds the zone low places a buy stop at its close; Arm B: on the 2nd consecutive bar touching the zone a buy limit rests at the zone middle; an order lives 3 bars or until the zone ends
	// Exit: GX stop two ticks beyond the zone low (widened to the cost floor), a 2 R target, or the RTH flat-by
	// Lifecycle: Create -> StartCalc (sizer, order flow) -> each closed bar (exitBar, CFG once, calibrator feed, zone state) -> arm -> fill -> GX -> flat-by -> next session (zones end at the Globex day change)
	//
	// ## 5. Timing
	// Signal evaluated: closed Data1 bars (zone creation on bar c, arms on bars after c)
	// Order sent: Arm A buy stop at the test bar close; Arm B buy limit at the zone middle (tick-rounded; a half tick rounds up, D-10 rev 1.6 §4.3)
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
	// Entry order: buy stop (Arm A) or buy limit (Arm B) named SICLE
	// Exit orders: embedded GX (GxOrderPrefix SICLE): the built-in fill-bar stop from exitPlan, then GX's working stop, single target and flat-by from exitBar
	// Fill assumption: MultiCharts backtest fills on a later bar; no Bar Magnifier for the acceptance runs
	// Costs: the M-INSTR cost floor widens the stop (ES 14 / MES 20 / NQ 19 / MNQ 35 ticks); a symbol with no cost row logs one Warning at startup and no cost floor applies, so the stop distance is unchanged (Ettienne 2026-12-16); any other unknown floor logs an Error and throws unknown-field:cost (#216)
	//
	// ## 12. Trade management
	// While open: GX only (no break-even, no trail in v1, D-10 §2.7); the strategy sends no stop or target of its own
	//
	// ## 13. Exits
	// Hard stop: zone low - StopBufferTicks, widened to the cost floor
	// Target: TargetR (2.0) x R
	// Time exit: RTH flat-by
	// Invalidation: a trade below the zone low, ZoneMaxBars, a new Globex day or a roll ends the zone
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
	// journalArm name: SICLE (exitPlan)
	// logSignal tag: Not applicable
	// Skip / flatten lines: 'CFG SICLE ...' at the first closed bar; SKIP keys: warm-up, data series missing, profile stream not data1, session entry limit, roll day, stop wrong side, stop too wide, entry window (flat-by), flow recalc pending, order pending, size 0 (<bind>) (the sizer's own SIZE line); every host skip detail ends with risk$/ct(..) rule(..); own keys: no stack (count only), zone broken, zone expired, no away move, test bar not bullish, zone replaced / zone active (count only), limit expired
	// How to turn logging on: engines manual §1.5 (TraceLevel Journal). Do not paste that section.
	//
	// ## 22. Notes
	// Stacks need a footprint ladder (Aggressor / McBidAsk / Quote / TickRule), so on minute-only history the study takes no entry (D-10 §7.2 Tier B).
	// The spec key 'zone already has entry' (D-10 §4.5) is not written: a fill ends the zone (§4.2 item 5), so no later setup can see a zone with an entry (removed from the spec in rev 1.6 §4.5).
	// Historical stub text (superseded by D-10 spec rev 1.0):
	//   Stacked imbalance continuation for futures trading. Discussed in Volume Profile Book 1 chapter 6.3.
	//   The strategy is discussed more in the context of scalping in the book so stick to shorter time frames.
	//   Data feeds:
	//    * Primary - candlestick 1-minute up to 30-minute time frame or contract based counts if you want to stay at the pace of the market movement.
	//    * [optional] Secondary - 30-minutes to 1/2/4 hours - this secondary timeframe will be used to determine confluence accross the primary data feed and the secondary data feed.
	//   Planned:
	//     1. Price sweep through at least a specific number of levels on the VP of imbalances between the bid/ask - creating a zone of support/resistance.
	//     2. Price either moves away or keeps on testing the zone without breaking the zone extreme low.
	//       2.1 If price moves away and returns to the zone testing it a stop entry is placed at the bar close if the bar fails to break the extreme low - the last close bar should also be bullish.
	//       2.2 If price keeps on testing inside the zone without breaking the extreme low a limit order entry is placed in the middle of the zone on the second/third bar testing the zone.
	//   Exit:
	//     * Stop loss goes below the zone low of the stacked imbalance low + a buffer.
	//     * Take profit goes by the given reward factor - typically keep this 1.5 to 3 range. TBD - Should you support HVN/VAH exits???
	[IOGMode(IOGMode.Disabled)]
	public class _StackedImblContLELX : _VolumeProfileFuturesBase
	{
		/// <summary>D-10 §4.6: which entry arms may place an order. Members carry explicit values (defaults are never implied by member order).</summary>
		public enum EStackArm { Both = 0, ReturnTest = 1, InsideTest = 2 }

		// <rb-pure> D-10 §4.2 / §4.3 / §4.4: MC-free rules shared by the StackedImbl pair (SicRules in tests/RootStrategyTests); buy = LE, !buy = SE
		/// <summary>D-10 §4.2 item 1: the zone of a stacked result. Runs are {lo, hi, count, side (+1 buy / -1 sell)}. LE: the lowest buy run;
		/// SE: the highest sell run. False when the side has no run.</summary>
		public static bool stackZone(bool buy, System.Collections.Generic.IList<double[]> runs, out double zLo, out double zHi)
		{
			zLo = double.NaN; zHi = double.NaN;
			if (runs == null) return false;
			bool found = false;
			foreach (double[] r in runs)
			{
				if (r == null || r.Length < 4) continue;
				if (buy ? !(r[3] > 0) : !(r[3] < 0)) continue;
				if (!found || (buy ? r[0] < zLo : r[1] > zHi)) { zLo = r[0]; zHi = r[1]; found = true; }
			}
			return found;
		}

		/// <summary>D-10 §4.2 item 5: a trade beyond the zone extreme breaks it (LE: Low &lt; zLo; SE: High &gt; zHi).</summary>
		public static bool zoneBroken(bool buy, double low, double high, double zLo, double zHi)
		{
			return buy ? low < zLo : high > zHi;
		}

		/// <summary>D-10 §4.2 item 4 "Fresh": a bar after c touched the zone (LE: Low &lt;= zHi; SE: High &gt;= zLo).</summary>
		public static bool zoneTouched(bool buy, double low, double high, double zLo, double zHi)
		{
			return buy ? low <= zHi : high >= zLo;
		}

		/// <summary>D-10 §4.2 item 4: a zone is Fresh while untouched, not away, with no inside bar counted and no order placed; only a Fresh zone is replaced.</summary>
		public static bool zoneFresh(bool touched, bool away, int insideCount, bool ordered)
		{
			return !touched && !away && insideCount == 0 && !ordered;
		}

		/// <summary>D-10 §4.3: an inside bar overlaps the zone (Low &lt;= zHi and High &gt;= zLo; the same test for both sides).</summary>
		public static bool insideBar(double low, double high, double zLo, double zHi)
		{
			return low <= zHi && high >= zLo;
		}

		/// <summary>D-10 §4.3 Arm A test geometry. LE: zLo &lt;= Low &lt;= zHi; SE: zLo &lt;= High &lt;= zHi.</summary>
		public static bool testGeometry(bool buy, double low, double high, double zLo, double zHi)
		{
			return buy ? low <= zHi && low >= zLo : high >= zLo && high <= zHi;
		}

		/// <summary>D-10 §4.3: the close is with the side (LE: Close &gt; Open, bullish; SE: Close &lt; Open, bearish).</summary>
		public static bool closeWithSide(bool buy, double open, double close)
		{
			return buy ? close > open : close < open;
		}

		/// <summary>D-10 §4.3 away flag test on the excursion bar j: ATR_j &gt; 0 and (LE: High &gt;= zHi + AwayAtr x ATR_j; SE: Low &lt;= zLo - AwayAtr x ATR_j).</summary>
		public static bool awayHit(bool buy, double high, double low, double zLo, double zHi, double awayAtr, double atr)
		{
			if (!(atr > 0)) return false;
			return buy ? high >= zHi + awayAtr * atr : low <= zLo - awayAtr * atr;
		}

		/// <summary>D-10 §4.2 item 3: the zone expires when the bars since its creation bar exceed ZoneMaxBars.</summary>
		public static bool zoneExpired(int barsSinceCreation, int zoneMaxBars)
		{
			return barsSinceCreation > zoneMaxBars;
		}

		/// <summary>D-10 §4.3 validity: min(EntryValidBars, remaining zone life) in sent bars, the placement bar included.
		/// Remaining zone life at placement = bars c+since .. c+ZoneMaxBars.</summary>
		public static int orderValidity(int entryValidBars, int zoneMaxBars, int barsSinceCreation)
		{
			return Math.Max(0, Math.Min(entryValidBars, zoneMaxBars - barsSinceCreation + 1));
		}

		/// <summary>D-10 §4.3 Arm B (rev 1.6): the zone middle rounded to the nearest tick. A half tick rounds toward the side price arrives
		/// from, so SE mirrors LE: buy (LE) up toward zHi, !buy (SE) down toward zLo.</summary>
		public static double midZone(bool buy, double zLo, double zHi, double tick)
		{
			double mid = (zLo + zHi) / 2;
			if (!(tick > 0)) return mid;
			double x = mid / tick;
			double below = Math.Floor(x), frac = x - below;   // frac in [0, 1)
			if (frac > 0.5) return (below + 1) * tick;
			if (frac < 0.5) return below * tick;
			return (buy ? below + 1 : below) * tick;   // exactly half a tick: LE up, SE down
		}

		/// <summary>D-10 §4.4: structural stop beyond the zone extreme. LE: zLo - StopBufferTicks x tick; SE: zHi + StopBufferTicks x tick.</summary>
		public static double sicStructuralStop(bool buy, double zLo, double zHi, int stopBufferTicks, double tick)
		{
			return buy ? zLo - stopBufferTicks * tick : zHi + stopBufferTicks * tick;
		}

		/// <summary>D-10 §2.8 item 1: the resting-entry anchor of a zone order, creation bar c x 2 + arm id (0 = Arm A, 1 = Arm B).</summary>
		public static int sicAnchor(int creationBar, int armId)
		{
			return creationBar * 2 + armId;
		}

		/// <summary>D-10 §4.6 EntryArm as its int value (0 Both, 1 ReturnTest, 2 InsideTest): may arm a (1 = Arm A, 2 = Arm B) place an order.</summary>
		public static bool armAllowed(int entryArm, int arm)
		{
			return entryArm == 0 || (arm == 1 && entryArm == 1) || (arm == 2 && entryArm == 2);
		}

		/// <summary>D-10 §4.3 per-bar order on a closed bar t &gt; c with the zone live: 1. break (-1); 2. Arm A on the away flag as it stood
		/// before bar t (1); 3. Arm B consecutive inside count while not away (2 when it reaches TestBarIndex); 4. away flag update with bar t.
		/// Returns 0 when no arm places. testNotWithSide: a test bar with the flag set but the wrong close. testNoAway: a test-geometry bar
		/// before the flag is set (logged as "no away move" for ReturnTest only).</summary>
		public static int stackStep(bool buy, int entryArm, bool armAUsed, bool armBUsed, double open, double high, double low, double close,
			double zLo, double zHi, double atr, double awayAtr, int testBarIndex, ref bool away, ref int insideCount, out bool testNotWithSide, out bool testNoAway)
		{
			testNotWithSide = false; testNoAway = false;
			if (zoneBroken(buy, low, high, zLo, zHi)) return -1;
			int result = 0;
			bool test = testGeometry(buy, low, high, zLo, zHi);
			if (away && test)
			{
				if (!closeWithSide(buy, open, close)) testNotWithSide = true;
				else if (armAllowed(entryArm, 1) && !armAUsed) result = 1;
			}
			else if (!away && test) testNoAway = true;
			if (result == 0 && !away)
			{
				if (insideBar(low, high, zLo, zHi))
				{
					insideCount++;
					if (insideCount == testBarIndex && armAllowed(entryArm, 2) && !armBUsed) result = 2;
				}
				else insideCount = 0;
			}
			if (!away && awayHit(buy, high, low, zLo, zHi, awayAtr, atr)) away = true;
			return result;
		}

		/// <summary>D-10 §2.11 / §4.6: input range problems of the StackedImbl pair (null when every input is in range).
		/// NoEntryMinutesBeforeFlat is not checked: negative = 0 (gxPastFlatCutoff clamps it).</summary>
		public static string sicInputProblem(double ratio, int minStack, double levelVolPctl, double awayAtr, int testBarIndex, int zoneMaxBars, int entryValidBars, int stopBufferTicks, double targetR, int maxEntriesPerSession, int calibSessions)
		{
			CultureInfo ci = CultureInfo.InvariantCulture;
			if (!(ratio >= 3) || double.IsInfinity(ratio)) return "Ratio(" + ratio.ToString("0.########", ci) + ") must be >= 3";
			if (minStack < 3) return "MinStack(" + minStack.ToString(ci) + ") must be >= 3";
			if (!(levelVolPctl >= 0 && levelVolPctl <= 0.99)) return "LevelVolPctl(" + levelVolPctl.ToString("0.########", ci) + ") must be 0-0.99 (a fraction, 1 = 100 %)";
			if (!(awayAtr > 0) || double.IsInfinity(awayAtr)) return "AwayAtr(" + awayAtr.ToString("0.########", ci) + ") must be > 0";
			if (testBarIndex != 2 && testBarIndex != 3) return "TestBarIndex(" + testBarIndex.ToString(ci) + ") must be 2 or 3";
			if (zoneMaxBars < 1) return "ZoneMaxBars(" + zoneMaxBars.ToString(ci) + ") must be >= 1";
			if (entryValidBars < 1) return "EntryValidBars(" + entryValidBars.ToString(ci) + ") must be >= 1";
			if (stopBufferTicks < 0) return "StopBufferTicks(" + stopBufferTicks.ToString(ci) + ") must be >= 0";
			if (!(targetR > 0) || double.IsInfinity(targetR)) return "TargetR(" + targetR.ToString("0.########", ci) + ") must be > 0";
			if (maxEntriesPerSession < 0) return "MaxEntriesPerSession(" + maxEntriesPerSession.ToString(ci) + ") must be >= 0";
			if (calibSessions < 5) return "CalibSessions(" + calibSessions.ToString(ci) + ") must be >= 5";
			return null;
		}
		// </rb-pure>

		private const string ID = "SICLE";
		private const bool BUY = true;
		private IOrderPriced m_stopEntry, m_limitEntry;   // Arm A stop, Arm B limit
		private readonly RestingEntry m_resting;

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
		// D-10 §4.6
		[Input] public double Ratio { get; set; }
		[Input] public int MinStack { get; set; }
		[Input] public double LevelVolPctl { get; set; }
		[Input] public _StackedImblContLELX.EStackArm EntryArm { get; set; }
		[Input] public double AwayAtr { get; set; }
		[Input] public int TestBarIndex { get; set; }
		[Input] public int ZoneMaxBars { get; set; }
		[Input] public int EntryValidBars { get; set; }
		[Input] public int StopBufferTicks { get; set; }

		// per-run state (all reset in StartCalc, D-10 §2.2 step 7; no static mutable state)
		private int m_lastBar;
		private bool m_cfgDone;
		private int m_floorTicks;
		private bool m_floorResolved;   // Ettienne 2026-12-16: the floor is resolved once at startup (optionalCostFloor)
		private DateTime m_day, m_cutoffLogDay;
		private _OrderFlow.SessionPercentile m_levelVol;   // D-10 §4.2 item 2 calibrator, rebuilt in StartCalc
		// the one live zone (D-10 §4.2)
		private bool m_zLive, m_zAway, m_zTouched, m_zArmAUsed, m_zArmBUsed;
		private int m_zC, m_zInside;
		private double m_zLo, m_zHi;
		// this bar's arm signal (state phase -> decision phase)
		private int m_sigBar, m_sigArm;
		private bool m_sigNotWithSide, m_sigNoAway;
		// the resting order
		private int m_restAnchor, m_restZoneC, m_restArm, m_restQty, m_restSent, m_restValidity;
		private double m_restPx, m_restStop;

		public _StackedImblContLELX(object _ctx) : base(_ctx)
		{
			m_resting = new RestingEntry(this);
			SizingMode = ESizingMode.ThreeCap;
			AllocationPct = _PortSize.AllocationPctClassDefault;
			RiskPct = _PortSize.RiskPctDefault;
			MaxAdvPct = _PortSize.MaxAdvPctDefault;
			FixedContracts = _PortSize.FixedContractsDefault;
			AdvDataStream = 2;   // D-10 §10 D11: Data2 is the required daily stream
			NoEntryMinutesBeforeFlat = 25;
			MaxEntriesPerSession = 2;   // D-10 §10 D9
			TargetR = 2.0;   // D-10 §10 D5
			ExitControl = EExitControl.None;
			ControlExitBarsM1 = 30; ControlExitBarsM5 = 12; ControlExitBarsM15 = 8; ControlExitBarsH1 = 6; ControlExitBarsD1 = 5;
			FlowSource = EFlowTickSource.DataLoader;
			MinFlowQuality = _OrderFlow.FlowQuality.High;   // D-10 §10 D3
			CvdReset = _OrderFlow.ResetMode.Session;
			CalibSessions = 20;   // D-10 §10 D7
			Ratio = 3.0; MinStack = 3; LevelVolPctl = 0.7;   // D-10 §4.6
			EntryArm = _StackedImblContLELX.EStackArm.Both;
			AwayAtr = 1.0; TestBarIndex = 2;
			ZoneMaxBars = 36; EntryValidBars = 3; StopBufferTicks = 2;   // D-10 §10 D8
		}

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table;
			RollTableFromProfile = true;
			GxOrderPrefix = ID;
			createGxOrders();
			m_stopEntry = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, ID + "A", EOrderAction.Buy));
			m_limitEntry = OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, ID + "B", EOrderAction.Buy));
			OrderFlowEnabled = true;   // D-10 §2.2: the T-OF1 footprint host
		}

		protected override void StartCalc()
		{
			string bad = sicInputProblem(Ratio, MinStack, LevelVolPctl, AwayAtr, TestBarIndex, ZoneMaxBars, EntryValidBars, StopBufferTicks, TargetR, MaxEntriesPerSession, CalibSessions);
			if (bad != null)
			{
				string msg = ID + " Error: input out of range - " + bad + " (D-10 spec §4.6); no trades";
				traceAlways(ETraceLevel.Error, null, msg);
				throw new ArgumentException(msg);
			}
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // before base.StartCalc (D-10 §2.2 step 1)
			FlowTickSource = FlowSource;   // D-10 §2.2 step 2
			FlowCfg.ResetMode = CvdReset;
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			base.StartCalc();   // Tick Count guard and INSTR build: loud, not caught
			m_lastBar = -1;
			m_cfgDone = false;
			m_floorTicks = 0; m_floorResolved = false;
			ensureFloor();   // Ettienne 2026-12-16: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			m_day = DateTime.MinValue; m_cutoffLogDay = DateTime.MinValue;
			m_levelVol = new _OrderFlow.SessionPercentile(CalibSessions);
			m_zLive = false; m_zAway = false; m_zTouched = false; m_zArmAUsed = false; m_zArmBUsed = false; m_zC = 0; m_zInside = 0; m_zLo = m_zHi = double.NaN;
			m_sigBar = -1; m_sigArm = 0; m_sigNotWithSide = false; m_sigNoAway = false;
			m_restAnchor = 0; m_restZoneC = 0; m_restArm = 0; m_restQty = 0; m_restSent = 0; m_restValidity = 0;
			m_restPx = m_restStop = double.NaN;
			m_resting.On = false; m_resting.Filled = false; m_resting.FillAnchor = 0; m_resting.SeenEntries = 0; m_resting.PrevPosition = 0;
		}

		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (Bars.CurrentBar == m_lastBar) return;
			m_lastBar = Bars.CurrentBar;
			exitBar();   // GX working stop / target / flat-by after a fill, on every closed bar
			if (!m_cfgDone) { m_cfgDone = true; writeCfg(); }
			// state phase (every closed bar, never sends an order)
			DateTime day = tradingDayKey(Bars.Time[0]);
			if (day != m_day)
			{
				if (m_resting.On && StrategyInfo.MarketPosition == 0) exitDisarm();
				m_day = day;
				m_resting.Filled = false; m_resting.SeenEntries = 0; m_resting.On = false;
				m_zLive = false;   // a zone ends at the Globex day change (D-10 §4.2 item 5)
			}
			if (StrategyInfo.MarketPosition != 0 && m_zLive && (m_zArmAUsed || m_zArmBUsed)) m_zLive = false;   // its entry filled: one entry per zone
			advanceZone();
			createZone();
			if (StrategyInfo.MarketPosition == 0) decide();
			feedCalibrator();   // after this bar has been evaluated (D-10 §2.5)
		}

		/// <summary>Embedded GX uses the same non-throwing floor as the strategy (Ettienne 2026-12-16): 0 = no cost row, no widening.</summary>
		protected override int gxFloorTicks() { return optionalCostFloor(1); }

		protected override void StopCalc() { base.StopCalc(); }

		// ---- state phase ----

		/// <summary>D-10 §4.2 item 5 / §4.3: end the live zone (roll, expiry, break) or step its arms on a bar after c.</summary>
		private void advanceZone()
		{
			if (!m_zLive) return;
			CultureInfo ci = CultureInfo.InvariantCulture;
			if (rollOn(1)) { m_zLive = false; return; }
			int since = Bars.CurrentBar - m_zC;
			if (since <= 0) return;
			if (zoneExpired(since, ZoneMaxBars))
			{
				m_zLive = false;
				logSkip("zone expired", _POCPullbackLELX.skipDetail("zone(" + _POCPullbackLELX.px(m_zLo) + "-" + _POCPullbackLELX.px(m_zHi) + ") bars(" + since.ToString(ci) + ")", double.NaN, "ZoneMaxBars=" + ZoneMaxBars.ToString(ci)));
				return;
			}
			double atr = averageTrueRange(Bars, 14);
			if (!(atr > 0)) logSkip("warm-up", _POCPullbackLELX.skipDetail("atr14(0)", double.NaN, "AwayAtr=" + _POCPullbackLELX.px(AwayAtr)));
			bool notWithSide, noAway;
			int res = stackStep(BUY, (int)EntryArm, m_zArmAUsed, m_zArmBUsed, Bars.Open[0], Bars.High[0], Bars.Low[0], Bars.Close[0], m_zLo, m_zHi, atr, AwayAtr, TestBarIndex,
				ref m_zAway, ref m_zInside, out notWithSide, out noAway);
			if (res < 0)
			{
				m_zLive = false;
				logSkip("zone broken", _POCPullbackLELX.skipDetail("zone(" + _POCPullbackLELX.px(m_zLo) + "-" + _POCPullbackLELX.px(m_zHi) + ") " + (BUY ? "low(" + _POCPullbackLELX.px(Bars.Low[0]) : "high(" + _POCPullbackLELX.px(Bars.High[0])) + ")", double.NaN, "zone extreme"));
				return;
			}
			if (zoneTouched(BUY, Bars.Low[0], Bars.High[0], m_zLo, m_zHi)) m_zTouched = true;
			m_sigBar = Bars.CurrentBar; m_sigArm = res; m_sigNotWithSide = notWithSide; m_sigNoAway = noAway;
		}

		/// <summary>D-10 §4.2 items 1-2 and 4: a qualifying stack on bar t creates a zone, replacing only a Fresh zone.</summary>
		private void createZone()
		{
			CultureInfo ci = CultureInfo.InvariantCulture;
			_OrderFlow.FootprintBar fp = Footprint(0);
			if (fp == null || !fp.HasLadder || fp.Quality > MinFlowQuality)
			{
				logSkip("flow quality", _POCPullbackLELX.skipDetail("src(" + (fp != null ? fp.Source.ToString() : "Unavailable") + ") q(" + (fp != null ? fp.Quality.ToString() : "Unknown") + ") min(" + MinFlowQuality.ToString() + ")"
					+ (fp != null && !fp.HasLadder ? " no ladder" : "") + (fp == null ? " footprint(0) null" : ""), double.NaN, "MinFlowQuality=" + MinFlowQuality.ToString()));
				return;
			}
			if (!m_levelVol.Ready)
			{
				logSkip("warm-up", _POCPullbackLELX.skipDetail("calibrator(levelVol) sessions(" + m_levelVol.CompletedSessions.ToString(ci) + "/" + m_levelVol.NeededSessions.ToString(ci) + ")", double.NaN, "CalibSessions=" + CalibSessions.ToString(ci)));
				return;
			}
			double minVol = m_levelVol.Percentile(LevelVolPctl);
			_OrderFlow.StackedResult s = StackedImbalances(0, Ratio, minVol, MinStack);
			if (s == null || !s.Found) { noteSkip("no stack"); return; }   // counted only (§4.5)
			if (s.Quality > MinFlowQuality)
			{
				logSkip("flow quality", _POCPullbackLELX.skipDetail("src(" + fp.Source.ToString() + ") q(" + s.Quality.ToString() + ") min(" + MinFlowQuality.ToString() + ")", double.NaN, "MinFlowQuality=" + MinFlowQuality.ToString()));
				return;
			}
			double zLo, zHi;
			if (!stackZone(BUY, s.Runs, out zLo, out zHi)) { noteSkip("no stack"); return; }   // no run on this side
			if (m_zLive && !zoneFresh(m_zTouched, m_zAway, m_zInside, m_zArmAUsed || m_zArmBUsed)) { noteSkip("zone active"); return; }
			if (m_zLive) noteSkip("zone replaced");
			m_zLive = true; m_zLo = zLo; m_zHi = zHi; m_zC = Bars.CurrentBar;
			m_zAway = false; m_zTouched = false; m_zInside = 0; m_zArmAUsed = false; m_zArmBUsed = false;
			if (traceOn(ETraceLevel.Debug)) trace(ETraceLevel.Debug, "stack zone c(" + m_zC.ToString(ci) + ") zone(" + _POCPullbackLELX.px(zLo) + "-" + _POCPullbackLELX.px(zHi) + ") minVol(" + _POCPullbackLELX.px(minVol) + ") runs(" + s.Runs.Count.ToString(ci) + ")");
		}

		/// <summary>D-10 §2.5 / §4.2 item 2: the non-zero Bid and Ask volume of every ladder row of a closed RTH Data1 bar, never on a roll bar.</summary>
		private void feedCalibrator()
		{
			if (!IsRth() || rollOn(1)) return;
			_OrderFlow.FootprintBar fp = Footprint(0);
			if (fp == null || !fp.HasLadder) return;
			DateTime key = tradingDayKey(Bars.Time[0]);
			foreach (double[] r in fp.Rows())
			{
				if (r[1] > 0) m_levelVol.Add(key, r[1]);
				if (r[2] > 0) m_levelVol.Add(key, r[2]);
			}
		}

		// ---- decision phase (flat only) ----
		private void decide()
		{
			bool wasOn = m_resting.On;
			bool cutoff = gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat);
			bool zoneOk = m_zLive && m_zC == m_restZoneC;
			ERestStep step = m_resting.Step(m_restAnchor, _AbsorptionRevFuturesLELX.restWindowOpen(m_restSent, m_restValidity, !zoneOk, cutoff));
			if (step == ERestStep.InPosition) return;
			if (step == ERestStep.Done)
			{
				if (m_resting.Filled && m_resting.FillAnchor == m_restAnchor)
				{
					if (m_zLive && m_zC == m_restZoneC) m_zLive = false;   // filled (also inside one bar): one entry per zone
				}
				else if (wasOn)
				{
					exitDisarm();   // the resting order ended unfilled: drop GX's armed stop (D-10 §2.8 item 7)
					if (cutoff) entryCutoff();
					else if (zoneOk) logSkip("limit expired", _POCPullbackLELX.skipDetail("bars(" + m_restSent.ToString(CultureInfo.InvariantCulture) + ") arm(" + (m_restArm == 1 ? "A" : "B") + ")", riskNow(m_restPx, m_restStop),
						"EntryValidBars=" + EntryValidBars.ToString(CultureInfo.InvariantCulture)));
					// a zone end (broken / expired / day / roll) was logged by the state phase
				}
			}
			if (step == ERestStep.Resend)
			{
				if (RecalcPending) { noteSkip("flow recalc pending"); return; }   // pause, keep On; not a sent bar (D-10 §2.8 item 8)
				send(m_restArm, m_restPx, m_restQty);
				m_restSent++;
				armExit(m_restPx, m_restStop, m_restQty, m_restArm);
				if (m_sigBar == Bars.CurrentBar && m_sigArm > 0) noteSkip("order pending");   // one resting order at a time (§2.8 item 7)
				return;
			}
			lookForSetup();
		}

		private void lookForSetup()
		{
			CultureInfo ci = CultureInfo.InvariantCulture;
			if (!m_zLive || m_sigBar != Bars.CurrentBar) return;
			if (m_sigNotWithSide) logSkip(BUY ? "test bar not bullish" : "test bar not bearish", _POCPullbackLELX.skipDetail("open(" + _POCPullbackLELX.px(Bars.Open[0]) + ") close(" + _POCPullbackLELX.px(Bars.Close[0]) + ")", double.NaN, "Arm A test"));
			if (m_sigNoAway && EntryArm == _StackedImblContLELX.EStackArm.ReturnTest)
				logSkip("no away move", _POCPullbackLELX.skipDetail("zone(" + _POCPullbackLELX.px(m_zLo) + "-" + _POCPullbackLELX.px(m_zHi) + ")", double.NaN, "AwayAtr=" + _POCPullbackLELX.px(AwayAtr)));
			if (m_sigArm <= 0) return;
			if (!IsExist(2)) { logMissingData("Data2 daily"); return; }
			ensureFloor();
			int entries = TradesToday;
			if (!_POCPullbackLELX.sessionEntryAllowed(entries, MaxEntriesPerSession))
			{
				logSkip("session entry limit", _POCPullbackLELX.skipDetail("entries(" + entries.ToString(ci) + ")", double.NaN, "MaxEntriesPerSession=" + MaxEntriesPerSession.ToString(ci)));
				return;
			}
			if (rollOn(1)) { logSkip("roll day", _POCPullbackLELX.skipDetail("Data1 is on a roll: no entry", double.NaN, "RollDetection=" + RollDetectionText(RollDetection))); return; }   // D-10 §2.9: the detail ends with risk$/ct(..) rule(..)
			if (!IsRth()) { logSkip("not RTH", _POCPullbackLELX.skipDetail("time(" + Bars.Time[0].ToString("yyyy-MM-dd HH:mm", ci) + ")", double.NaN, "RTH only")); return; }
			if (entryCutoff()) return;
			int arm = m_sigArm;
			double tick = orderTick();   // GX spec rev 1.4 §4.14.2 item 1: the MinMove / PriceScale order-price tick (never the profile tick)
			double entry = arm == 1 ? roundPx(EPriceRole.StopEntry, BUY, Bars.Close[0]) : roundPx(EPriceRole.LimitEntry, BUY, midZone(BUY, m_zLo, m_zHi, tick));   // GX spec rev 1.4 §4.14.4 step 1: Arm A stop entry, Arm B limit entry, the harder way
			double structural = roundPx(EPriceRole.Stop, BUY, sicStructuralStop(BUY, m_zLo, m_zHi, StopBufferTicks, tick));   // GX spec rev 1.4 §4.14.4 step 2: Stop role, away from the entry
			// GX spec rev 1.4 §4.14.4 step 4: StopOk (at least 1 tick beyond the planned entry, tolerance 1e-6 x tick) on the rounded structural stop
			if (!_POCPullbackLELX.stopOk(BUY, entry, structural, tick)) { logSkip("stop wrong side", _POCPullbackLELX.skipDetail(BUY, entry, structural, "structural", Bars.Info.BigPointValue, "StopBufferTicks=" + StopBufferTicks.ToString(ci))); return; }
			double widened = roundPx(EPriceRole.Stop, BUY, _POCPullbackLELX.widenStop(BUY, entry, structural, m_floorTicks, tick));   // GX spec rev 1.4 §4.14.4 step 3: widen, then re-round (Stop role)
			if (!_POCPullbackLELX.stopOk(BUY, entry, widened, tick)) { logSkip("stop wrong side", _POCPullbackLELX.skipDetail(BUY, entry, widened, "widened", Bars.Info.BigPointValue, "CostFloorTicks=" + m_floorTicks.ToString(CultureInfo.InvariantCulture))); return; }
			int validity = orderValidity(EntryValidBars, ZoneMaxBars, Bars.CurrentBar - m_zC);
			if (RecalcPending) { noteSkip("flow recalc pending"); return; }
			int q = proposeSize(BUY ? 1 : -1, entry, structural, widened);   // q < 1: the sizer logged "size 0 (<bind>)" itself
			if (q < 1) return;
			if (arm == 1) m_zArmAUsed = true; else m_zArmBUsed = true;   // each arm places at most one order per zone
			m_restAnchor = sicAnchor(m_zC, arm == 1 ? 0 : 1);
			m_restZoneC = m_zC; m_restArm = arm; m_restPx = entry; m_restStop = structural; m_restQty = q; m_restSent = 1; m_restValidity = validity;
			send(arm, entry, q);
			m_resting.On = true;   // only the host sets On (D-10 §2.8 item 4)
			armExit(entry, structural, q, arm);
		}

		private void send(int arm, double price, int q)
		{
			if (arm == 1) m_stopEntry.Send(price, q);
			else m_limitEntry.Send(price, q);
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

		private double riskNow(double entry, double structural)
		{
			if (double.IsNaN(entry) || double.IsNaN(structural) || !m_floorResolved) return double.NaN;
			return _POCPullbackLELX.riskPerContract(entry, roundPx(EPriceRole.Stop, BUY, _POCPullbackLELX.widenStop(BUY, entry, structural, m_floorTicks, orderTick())), Bars.Info.BigPointValue);   // GX spec rev 1.4 §4.14.4: risk$/ct at the rounded widened stop
		}

		/// <summary>D-10 §2.6 item 5 / §2.7: arm embedded GX on every bar the entry is live. GX widens to the same floor, sends the fill-bar stop.</summary>
		private void armExit(double entry, double structural, int q, int arm)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = ETargetMode.SingleTarget;
			GxConfig.FinalTargetUnit = ETriggerUnit.RMultiple;
			GxConfig.FinalTargetValue = TargetR;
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
			exitPlan(BUY, entry, structural, q, market(structural), arm == 1 ? ID + "A" : ID + "B");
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
			trace(ETraceLevel.Info, "CFG " + ID + " _StackedImblContLELX side(" + (BUY ? "long" : "short") + ") tf(" + mkt.ResolutionLabel + ")" + tickCfgFields()
				+ " data2(" + (IsExist(2) ? "daily" : "missing") + ") data3(" + (IsExist(3) ? BarsOfData(3).Info.Name : "none") + ")"
				+ " profile(default src=" + DevelopingSource.ToString() + " window=" + OwnProfileWindow.ToString() + " ds=" + DevProfileDataStream.ToString(ci) + ")"
				+ " htfVwap(" + htf + ") flow(on src=" + FlowSource.ToString() + " minQ=" + MinFlowQuality.ToString() + " reset=" + CvdReset.ToString() + ") floor(" + floor + ")"
				+ " sizer(" + SizingMode.ToString() + " alloc=" + _POCPullbackLELX.px(AllocationPct) + " risk=" + _POCPullbackLELX.px(RiskPct) + " adv=" + _POCPullbackLELX.px(MaxAdvPct) + " advDs=" + AdvDataStream.ToString(ci) + ")"
				+ " gx(target=" + _POCPullbackLELX.px(TargetR) + "R control=" + ExitControl.ToString() + "/" + n.ToString(ci) + " " + mapped + ")"
				+ " NoEntryMinutesBeforeFlat=" + NoEntryMinutesBeforeFlat.ToString(ci) + " MaxEntriesPerSession=" + MaxEntriesPerSession.ToString(ci) + " FixedContracts=" + FixedContracts.ToString(ci)
				+ " ControlExitBars=" + ControlExitBarsM1.ToString(ci) + "/" + ControlExitBarsM5.ToString(ci) + "/" + ControlExitBarsM15.ToString(ci) + "/" + ControlExitBarsH1.ToString(ci) + "/" + ControlExitBarsD1.ToString(ci)
				+ " CalibSessions=" + CalibSessions.ToString(ci) + " Ratio=" + _POCPullbackLELX.px(Ratio) + " MinStack=" + MinStack.ToString(ci) + " LevelVolPctl=" + _POCPullbackLELX.px(LevelVolPctl) + " EntryArm=" + EntryArm.ToString()
				+ " AwayAtr=" + _POCPullbackLELX.px(AwayAtr) + " TestBarIndex=" + TestBarIndex.ToString(ci) + " ZoneMaxBars=" + ZoneMaxBars.ToString(ci) + " EntryValidBars=" + EntryValidBars.ToString(ci)
				+ " StopBufferTicks=" + StopBufferTicks.ToString(ci) + " TargetR=" + _POCPullbackLELX.px(TargetR));
		}
	}
}
