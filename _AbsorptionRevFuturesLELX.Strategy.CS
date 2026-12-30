using System;
using System.Collections.Generic;
using System.Globalization;
using PowerLanguage.Function;

namespace PowerLanguage.Strategy
{
	// Research strategy header (sandbox/ResearchStrategyHeader.template.txt; standard docs/research-strategy-header.md).
	//
	// ## 1. Identity
	// Catalogue ID: none (owner variant of OF-04)
	// ID mapping: not applicable, root owner study (D-10 spec §2.1)
	// Name: Absorption reversal, long
	// Header version: 1
	// Rules version: D-10 spec rev 1.5 (specs/d10-orderflow-strategies-spec.md §3; decisions §10 D1-D13, Ettienne 2026-12-08)
	// Study class: _AbsorptionRevFuturesLELX
	// File: _AbsorptionRevFuturesLELX.Strategy.CS
	// Stage: root
	// Owner approval: rules accepted 2026-12-08 (D-10 §10); results Not yet verified
	// Implementation: D10-3; this file trades
	//
	// ## 2. Provenance
	// Source: Volume Profile Book 1 ch. 6.2 (the stub)
	// Taken from the source: the stub's Planned rules (D-10 spec §3)
	// Research assumption: needs both the host Absorption() test and a self-calibrated bar-volume percentile (D-10 §10 D7); catalogue OF-04 grades absorption fades B(-), so acceptance is about mechanics
	//
	// ## 3. Hypothesis
	// Mechanism: passive bids absorbing aggressive flow at a volume-profile or VWAP level can mark a short-term low
	// Link: specs/trading-idea-catalogue.md OF-04 (L1552)
	//
	// ## 4. Trade walkthrough
	// Trigger: the previous bar was a bid-absorption bar at its low, this bar did not break that low, its volume was in the top 10 % of recent RTH bars, and its low sat within 4 ticks of a prior-RTH POC / VAH / VAL / HVN or today's VWAP that price came into
	// Management: a buy limit just above the absorption band is resent for up to 3 bars and dropped at once if the absorption low breaks; GX holds the stop and target once filled
	// Exit: GX stop one tick under the absorption low (widened to the cost floor), a 2 R target, or the RTH flat-by
	// Lifecycle: Create -> StartCalc (sizer, Own RTH profile, order flow) -> each closed bar (exitBar, CFG once, calibrator feed, setup) -> arm -> fill -> GX -> flat-by -> next session (counters reset, calibrators keep history)
	//
	// ## 5. Timing
	// Signal evaluated: closed Data1 bar t, absorption read at ago = 1 (final once bar t closed)
	// Order sent: buy limit at the absorption band edge + 1 tick, resent through RestingEntry
	// Can fill: the bar after it is sent, or any later bar it is resent for
	//
	// ## 6. Position and re-entry
	// Position: flat or one; no scale-in, no reversal; this class trades one side
	// Re-entry: MaxEntriesPerSession per Globex trading day (default 2); one order per absorption bar (anchor = the absorption bar number)
	// Same session after a stop: yes, up to MaxEntriesPerSession
	//
	// ## 7. Instruments
	// Typical: CME index futures (@ES, @NQ, @MES, @MNQ)
	// Validated: Not yet verified
	//
	// ## 8. Data
	// Data1: same futures symbol, 1-minute (1-30 allowed), Build Volume On = Trade Volume
	// Data2: daily, same symbol: ADV20 for the sizer (AdvDataStream = 2)
	// Further series: optional Data3 30m / 60m as the VWAP slot 2 level (Vwap2Type = Session and CurrentVwap2Stream == 3)
	// Warmup: ceil(CalibSessions / 2) completed RTH sessions for the absVol calibrator; one usable prior RTH profile for the profile levels
	//
	// ## 9. Entry and filters
	// All of these must be true: flat; RTH; Absorption(1) available, final, value 1, quality <= MinFlowQuality; bar volume >= the VolPctl percentile; a level within ZoneTicks of the absorption extreme that price came into; before the entry cutoff; not a roll day; no recalc pending; q >= 1
	// Skip when: any of the above fails (SKIP lines, section 21)
	//
	// ## 10. Position sizing and risk
	// Size: the #159 sizer, q = proposeSize(side, entry, structural, widened) = min(qA allocation, qR risk on the widened stop, qV fraction of ADV20); FixedContracts in mechanics mode
	// Risk limit: RiskPct of equity on the cost-floor-widened stop (D-10 §10 D13); no other cap, no forced 1
	// Size is never shrunk to fit a stop: yes; q = 0 skips with the sizer's own 'size 0 (<bind>)' line
	//
	// ## 11. Orders, execution, and costs
	// Entry order: buy limit named ABSLE
	// Exit orders: embedded GX (GxOrderPrefix ABSLE): the built-in fill-bar stop from exitPlan, then GX's working stop, single target and flat-by from exitBar
	// Fill assumption: MultiCharts backtest fills on a later bar; no Bar Magnifier for the acceptance runs
	// Costs: the M-INSTR cost floor widens the stop (ES 14 / MES 20 / NQ 19 / MNQ 35 ticks); a symbol with no cost row logs one Warning at startup and no cost floor applies, so the stop distance is unchanged (Ettienne 2026-12-16); any other unknown floor logs an Error and throws unknown-field:cost (#216)
	//
	// ## 12. Trade management
	// While open: GX only (no break-even, no trail in v1, D-10 §2.7); the strategy sends no stop or target of its own
	//
	// ## 13. Exits
	// Hard stop: absorption low - StopBufferTicks, widened to the cost floor
	// Target: TargetR (2.0) x R
	// Time exit: RTH flat-by
	// Invalidation: a trade below the absorption low drops the limit (zone broken)
	//
	// ## 14. Regimes
	// Suitable: rotational sessions where levels hold
	// Unsuitable: trend days that sweep levels (catalogue: absorption predicts continuation at sweeps)
	//
	// ## 15. Dependencies
	// Base class: _VolumeProfileFuturesBase
	// Engines enabled: F-OF order flow (OrderFlowEnabled = true), Own RTH profile, VWAP slot 1 (and optional slot 2), #159 sizer, embedded GX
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
	// Interactions: Not applicable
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
	// Interactions: the absorption engine itself needs High or better (MC-BidAsk or Quote)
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
	// Input: EdgeTicks
	// Purpose: absorption edge band at the bar extreme
	// Default: 2
	// Units: ticks
	// Range: >= 1
	// Effect: a wider band counts more levels as the edge
	// Interactions: engine default (_OrderFlow Absorption)
	// Fixed or research-tuned: fixed
	// Input: AbsorbVolMult
	// Purpose: edge volume needed, as a multiple of the bar's mean level volume
	// Default: 2.0
	// Units: x mean level volume
	// Range: >= 1
	// Effect: a larger value needs heavier absorption
	// Interactions: engine default
	// Fixed or research-tuned: fixed
	// Input: HoldTicks
	// Purpose: close must hold this far off the extreme
	// Default: 1
	// Units: ticks
	// Range: >= 0
	// Effect: a larger value needs a stronger rejection
	// Interactions: engine default
	// Fixed or research-tuned: fixed
	// Input: VolPctl
	// Purpose: the absorption bar's total volume must be at least this percentile of recent RTH bars
	// Default: 0.9
	// Units: fraction (0 to 1, 1 = 100 %; a percentile as a fraction)
	// Range: 0.5-0.999
	// Effect: a higher value takes fewer, heavier bars
	// Interactions: CalibSessions window (absVol calibrator)
	// Fixed or research-tuned: fixed (D-10 §10 D7)
	// Input: ZoneTicks
	// Purpose: largest distance from the absorption extreme to a VP / VWAP level
	// Default: 4
	// Units: ticks
	// Range: >= 0
	// Effect: a larger value accepts levels further away
	// Interactions: the level set of D-10 §3.2
	// Fixed or research-tuned: fixed (D-10 §10 D7)
	// Input: EntryValidBars
	// Purpose: sent bars the limit stays alive
	// Default: 3
	// Units: bars
	// Range: >= 1
	// Effect: a larger value keeps the limit longer
	// Interactions: zone broken ends it earlier
	// Fixed or research-tuned: fixed (D-10 §10 D7)
	// Input: StopBufferTicks
	// Purpose: stop distance beyond the absorption extreme
	// Default: 1
	// Units: ticks
	// Range: >= 0
	// Effect: a larger buffer moves the stop away
	// Interactions: then widened to the cost floor
	// Fixed or research-tuned: fixed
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
	// journalArm name: ABSLE (exitPlan)
	// logSignal tag: Not applicable
	// Skip / flatten lines: 'CFG ABSLE ...' at the first closed bar; SKIP keys: warm-up, data series missing, profile stream not data1, session entry limit, roll day, stop wrong side, stop too wide, entry window (flat-by), flow recalc pending, order pending, size 0 (<bind>) (the sizer's own SIZE line); every host skip detail ends with risk$/ct(..) rule(..); own keys: no absorption (count only), volume below percentile, no zone level, not entering zone, zone broken, limit expired, prior profile crosses roll
	// How to turn logging on: engines manual §1.5 (TraceLevel Journal). Do not paste that section.
	//
	// ## 22. Notes
	// The engine needs High quality, so on minute-only history (FlowSource = None) the study takes no entry; the 2024 acceptance is mechanics-only (D-10 §7.2 Tier B).
	// Historical stub text (superseded by D-10 spec rev 1.0):
	//   Absorption reversal for futures trading. Discussed in Volume Profile Book 1 chapter 6.2.
	//   The strategy is discussed more in the context of scalping in the book so stick to shorter time frames.
	//   Data feeds:
	//    * Primary - 1-minute up to 30-minute time frame or contract based counts if you want to stay at the pace of the market movement.
	//    * [optional] Secondary - 30-minutes to 1/2/4 hours - this secondary timeframe will be used to determine confluence accross the shorter data feed and the secondary data feed.
	//   Planned:
	//     1. Price is entering a support/resistance zone as defined by the volume profile and VWAP (based on the primary and secondary data feeds).
	//     2. High volume, as measured by volume percentile, comes into the market at the zone.
	//     3. A limit entry is taken at the price level just above the absorption zone.
	//   Exit:
	//     * Stop loss goes below the absorption low.
	//     * Take profit goes by the given reward factor as a limit order - typically keep this 1.5 to 3 range.
	[IOGMode(IOGMode.Disabled)]
	public class _AbsorptionRevFuturesLELX : _VolumeProfileFuturesBase
	{
		// <rb-pure> D-10 §3 / §2.8: MC-free rules shared by the Absorption pair (AbsRules in tests/RootStrategyTests); buy = LE, !buy = SE
		/// <summary>D-10 §3.3 item 2 / §2.4: 0 = absorption usable; 1 = "flow quality" (Unavailable, Developing or worse than MinFlowQuality);
		/// 2 = "no absorption" (value not 1; counted only). FlowQuality as its int value (lower is better).</summary>
		public static int absorptionCheck(bool available, bool developing, double value, int quality, int minQuality)
		{
			if (!available || developing || quality > minQuality) return 1;
			return value == 1 ? 0 : 2;
		}

		/// <summary>D-10 §3.3 item 3: the absorption bar's total volume is at least the VolPctl percentile (NaN percentile = not ready, false).</summary>
		public static bool volumeHigh(double barVolume, double percentileValue)
		{
			return !double.IsNaN(percentileValue) && barVolume >= percentileValue;
		}

		/// <summary>D-10 §3.3 item 4: the level nearest to the absorption extreme; non-positive and non-finite levels are left out; NaN when none.</summary>
		public static double nearestLevel(double extreme, System.Collections.Generic.IList<double> levels)
		{
			double best = double.NaN;
			if (levels == null) return best;
			foreach (double l in levels)
			{
				if (!(l > 0) || double.IsInfinity(l)) continue;
				if (double.IsNaN(best) || Math.Abs(extreme - l) < Math.Abs(extreme - best)) best = l;
			}
			return best;
		}

		/// <summary>D-10 §3.3 item 4: |extreme - level| &lt;= ZoneTicks x tick.</summary>
		public static bool atZone(double extreme, double level, int zoneTicks, double tick)
		{
			return !double.IsNaN(level) && Math.Abs(extreme - level) <= zoneTicks * tick + tick * 1e-6;
		}

		/// <summary>D-10 §3.3 item 5: price came into the level. LE: High[2] &gt; level (from above); SE: Low[2] &lt; level (from below).</summary>
		public static bool enteringZone(bool buy, double high2, double low2, double level)
		{
			return buy ? high2 > level : low2 < level;
		}

		/// <summary>D-10 §3.4: the limit just beyond the absorption band. LE: TradeLow + EdgeTicks x tick + 1 tick; SE: TradeHigh - EdgeTicks x tick - 1 tick.</summary>
		public static double absEntryPrice(bool buy, double extreme, int edgeTicks, double tick)
		{
			return buy ? extreme + edgeTicks * tick + tick : extreme - edgeTicks * tick - tick;
		}

		/// <summary>D-10 §3.4: structural stop beyond the absorption extreme. LE: TradeLow - StopBufferTicks x tick; SE: TradeHigh + StopBufferTicks x tick.</summary>
		public static double absStructuralStop(bool buy, double extreme, int stopBufferTicks, double tick)
		{
			return buy ? extreme - stopBufferTicks * tick : extreme + stopBufferTicks * tick;
		}

		/// <summary>D-10 §3.4 "zone broken": a bar traded beyond the absorption extreme (LE: Low &lt; TradeLow; SE: High &gt; TradeHigh).</summary>
		public static bool absZoneBroken(bool buy, double low, double high, double extreme)
		{
			return buy ? low < extreme : high > extreme;
		}

		/// <summary>D-10 §2.8 item 3: a resting order stays open while sent bars &lt; validity, the setup is valid and the cutoff has not come.</summary>
		public static bool restWindowOpen(int sentBars, int validity, bool setupInvalid, bool pastCutoff)
		{
			return sentBars < validity && !setupInvalid && !pastCutoff;
		}

		/// <summary>D-10 §2.11 / §3.6: input range problems of the Absorption pair (null when every input is in range).
		/// NoEntryMinutesBeforeFlat is not checked: negative = 0 (gxPastFlatCutoff clamps it).</summary>
		public static string absInputProblem(int edgeTicks, double absorbVolMult, int holdTicks, double volPctl, int zoneTicks, int entryValidBars, int stopBufferTicks, double targetR, int maxEntriesPerSession, int calibSessions)
		{
			CultureInfo ci = CultureInfo.InvariantCulture;
			if (edgeTicks < 1) return "EdgeTicks(" + edgeTicks.ToString(ci) + ") must be >= 1";
			if (!(absorbVolMult >= 1) || double.IsInfinity(absorbVolMult)) return "AbsorbVolMult(" + absorbVolMult.ToString("0.########", ci) + ") must be >= 1";
			if (holdTicks < 0) return "HoldTicks(" + holdTicks.ToString(ci) + ") must be >= 0";
			if (!(volPctl >= 0.5 && volPctl <= 0.999 + 1e-9)) return "VolPctl(" + volPctl.ToString("0.########", ci) + ") must be 0.5-0.999 (a fraction, 1 = 100 %)";
			if (zoneTicks < 0) return "ZoneTicks(" + zoneTicks.ToString(ci) + ") must be >= 0";
			if (entryValidBars < 1) return "EntryValidBars(" + entryValidBars.ToString(ci) + ") must be >= 1";
			if (stopBufferTicks < 0) return "StopBufferTicks(" + stopBufferTicks.ToString(ci) + ") must be >= 0";
			if (!(targetR > 0) || double.IsInfinity(targetR)) return "TargetR(" + targetR.ToString("0.########", ci) + ") must be > 0";
			if (maxEntriesPerSession < 0) return "MaxEntriesPerSession(" + maxEntriesPerSession.ToString(ci) + ") must be >= 0";
			if (calibSessions < 5) return "CalibSessions(" + calibSessions.ToString(ci) + ") must be >= 5";
			return null;
		}
		// </rb-pure>

		private const string ID = "ABSLE";
		private const bool BUY = true;
		private IOrderPriced m_entry;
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
		// D-10 §3.6
		[Input] public int EdgeTicks { get; set; }
		[Input] public double AbsorbVolMult { get; set; }
		[Input] public int HoldTicks { get; set; }
		[Input] public double VolPctl { get; set; }
		[Input] public int ZoneTicks { get; set; }
		[Input] public int EntryValidBars { get; set; }
		[Input] public int StopBufferTicks { get; set; }

		// per-run state (all reset in StartCalc, D-10 §2.2 step 7; no static mutable state)
		private int m_lastBar;
		private bool m_cfgDone;
		private int m_floorTicks;
		private bool m_floorResolved;   // Ettienne 2026-12-16: the floor is resolved once at startup (optionalCostFloor)
		private bool m_streamBad, m_streamErrDone;
		private DateTime m_day, m_cutoffLogDay;
		private _OrderFlow.SessionPercentile m_absVol;   // D-10 §3.3 item 3 calibrator, rebuilt in StartCalc
		private int m_restAnchor, m_restQty, m_restSent;
		private double m_restPx, m_restStop, m_restExtreme;

		public _AbsorptionRevFuturesLELX(object _ctx) : base(_ctx)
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
			EdgeTicks = 2; AbsorbVolMult = 2.0; HoldTicks = 1;   // engine defaults (D-10 §3.6)
			VolPctl = 0.9; ZoneTicks = 4; EntryValidBars = 3;   // D-10 §10 D7
			StopBufferTicks = 1;
		}

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table;
			RollTableFromProfile = true;
			GxOrderPrefix = ID;
			createGxOrders();
			m_entry = OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, ID, EOrderAction.Buy));
			OrderFlowEnabled = true;   // D-10 §2.2: the T-OF1 footprint host
		}

		protected override void StartCalc()
		{
			string bad = absInputProblem(EdgeTicks, AbsorbVolMult, HoldTicks, VolPctl, ZoneTicks, EntryValidBars, StopBufferTicks, TargetR, MaxEntriesPerSession, CalibSessions);
			if (bad != null)
			{
				string msg = ID + " Error: input out of range - " + bad + " (D-10 spec §3.6); no trades";
				traceAlways(ETraceLevel.Error, null, msg);
				throw new ArgumentException(msg);
			}
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // before base.StartCalc (D-10 §2.2 step 1)
			FlowTickSource = FlowSource;   // D-10 §2.2 step 2
			FlowCfg.ResetMode = CvdReset;
			DevelopingSource = EDevelopingSource.Own;   // D-10 §2.2 step 3: Own RTH profile (PriorRthProfile)
			OwnProfileWindow = EOwnProfileWindow.Rth;
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			base.StartCalc();   // Tick Count guard and INSTR build: loud, not caught
			m_lastBar = -1;
			m_cfgDone = false;
			m_floorTicks = 0; m_floorResolved = false;
			ensureFloor();   // Ettienne 2026-12-16: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			m_streamBad = DevProfileDataStream != 1; m_streamErrDone = false;
			m_day = DateTime.MinValue; m_cutoffLogDay = DateTime.MinValue;
			m_absVol = new _OrderFlow.SessionPercentile(CalibSessions);
			m_restAnchor = 0; m_restQty = 0; m_restSent = 0;
			m_restPx = m_restStop = m_restExtreme = double.NaN;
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
			// state phase: the Globex day reset (D-10 §2.8 item 6)
			DateTime day = tradingDayKey(Bars.Time[0]);
			if (day != m_day)
			{
				if (m_resting.On && StrategyInfo.MarketPosition == 0) exitDisarm();
				m_day = day;
				m_resting.Filled = false; m_resting.SeenEntries = 0; m_resting.On = false;
			}
			if (StrategyInfo.MarketPosition == 0) decide();
			feedCalibrator();   // after this bar's signal has been evaluated (D-10 §2.5)
		}

		/// <summary>Embedded GX uses the same non-throwing floor as the strategy (Ettienne 2026-12-16): 0 = no cost row, no widening.</summary>
		protected override int gxFloorTicks() { return optionalCostFloor(1); }

		protected override void StopCalc() { base.StopCalc(); }

		/// <summary>D-10 §2.5 / §3.3 item 3: the total volume (Bars.Ticks[0]) of a closed RTH Data1 bar, never on a roll bar.</summary>
		private void feedCalibrator()
		{
			if (!IsRth() || rollOn(1)) return;
			double v = Bars.Ticks[0];
			if (v > 0) m_absVol.Add(tradingDayKey(Bars.Time[0]), v);
		}

		// ---- decision phase (flat only) ----
		private void decide()
		{
			bool wasOn = m_resting.On;
			bool cutoff = gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat);
			bool broken = wasOn && absZoneBroken(BUY, Bars.Low[0], Bars.High[0], m_restExtreme);
			ERestStep step = m_resting.Step(m_restAnchor, restWindowOpen(m_restSent, EntryValidBars, broken, cutoff));
			if (step == ERestStep.InPosition) return;
			if (step == ERestStep.Done && wasOn && !(m_resting.Filled && m_resting.FillAnchor == m_restAnchor))
			{
				exitDisarm();   // the resting limit ended unfilled: drop GX's armed stop (D-10 §2.8 item 7)
				if (cutoff) entryCutoff();
				else if (broken) logSkip("zone broken", _POCPullbackLELX.skipDetail((BUY ? "low(" + _POCPullbackLELX.px(Bars.Low[0]) : "high(" + _POCPullbackLELX.px(Bars.High[0])) + ") extreme(" + _POCPullbackLELX.px(m_restExtreme) + ")", riskNow(m_restPx, m_restStop), "absorption extreme"));
				else logSkip("limit expired", _POCPullbackLELX.skipDetail("bars(" + m_restSent.ToString(CultureInfo.InvariantCulture) + ")", riskNow(m_restPx, m_restStop), "EntryValidBars=" + EntryValidBars.ToString(CultureInfo.InvariantCulture)));
			}
			if (step == ERestStep.Resend)
			{
				if (RecalcPending) { noteSkip("flow recalc pending"); return; }   // pause, keep On; not a sent bar (D-10 §2.8 item 8)
				m_entry.Send(m_restPx, m_restQty);
				m_restSent++;
				armExit(m_restPx, m_restStop, m_restQty);
				if (absorptionAt1()) noteSkip("order pending");   // a newer absorption bar never replaces a live order (§3.4)
				return;
			}
			lookForSetup();
		}

		/// <summary>True when bar ago = 1 is a usable absorption bar (only to count "order pending" while a limit rests).</summary>
		private bool absorptionAt1()
		{
			_OrderFlow.FlowValue a = Absorption(1, BUY ? _OrderFlow.Side.Sell : _OrderFlow.Side.Buy, EdgeTicks, AbsorbVolMult, HoldTicks);
			return absorptionCheck(a.IsAvailable, a.Developing, a.Value, (int)a.Quality, (int)MinFlowQuality) == 0;
		}

		private void lookForSetup()
		{
			CultureInfo ci = CultureInfo.InvariantCulture;
			if (!IsExist(2)) { logMissingData("Data2 daily"); return; }
			if (m_streamBad)
			{
				logSkip(m_streamErrDone ? ETraceLevel.Info : ETraceLevel.Error, "profile stream not data1",
					_POCPullbackLELX.skipDetail("DevProfileDataStream(" + DevProfileDataStream.ToString(ci) + ") must be 1", double.NaN, "DevProfileDataStream=1"));
				m_streamErrDone = true;
				return;
			}
			ensureFloor();
			int entries = TradesToday;
			if (!_POCPullbackLELX.sessionEntryAllowed(entries, MaxEntriesPerSession))
			{
				logSkip("session entry limit", _POCPullbackLELX.skipDetail("entries(" + entries.ToString(ci) + ")", double.NaN, "MaxEntriesPerSession=" + MaxEntriesPerSession.ToString(ci)));
				return;
			}
			if (rollOn(1)) { logSkip("roll day", _POCPullbackLELX.skipDetail("Data1 is on a roll: no entry", double.NaN, "RollDetection=" + RollDetectionText(RollDetection))); return; }   // D-10 §2.9: the detail ends with risk$/ct(..) rule(..)
			// §3.3 item 2: the absorption bar at ago = 1 (final once bar t has closed)
			_OrderFlow.FlowValue a = Absorption(1, BUY ? _OrderFlow.Side.Sell : _OrderFlow.Side.Buy, EdgeTicks, AbsorbVolMult, HoldTicks);
			_OrderFlow.FootprintBar fp = Footprint(1);
			int chk = absorptionCheck(a.IsAvailable, a.Developing, a.Value, (int)a.Quality, (int)MinFlowQuality);
			if (chk == 1 || (chk == 0 && fp == null))
			{
				logSkip("flow quality", _POCPullbackLELX.skipDetail("src(" + (fp != null ? fp.Source.ToString() : a.Source.ToString()) + ") q(" + (fp != null ? fp.Quality.ToString() : a.Quality.ToString()) + ") min(" + MinFlowQuality.ToString() + ")"
					+ (a.Developing ? " developing" : "") + (fp == null ? " footprint(1) null" : ""), double.NaN, "MinFlowQuality=" + MinFlowQuality.ToString()));
				return;
			}
			if (chk == 2) { noteSkip("no absorption"); return; }   // most bars: counted only, never a line (§3.5)
			// §3.3 item 3: high volume against the absVol calibrator (completed RTH sessions only)
			if (!m_absVol.Ready)
			{
				logSkip("warm-up", _POCPullbackLELX.skipDetail("calibrator(absVol) sessions(" + m_absVol.CompletedSessions.ToString(ci) + "/" + m_absVol.NeededSessions.ToString(ci) + ")", double.NaN, "CalibSessions=" + CalibSessions.ToString(ci)));
				return;
			}
			double vol = Bars.Ticks[1], pctl = m_absVol.Percentile(VolPctl);
			if (!volumeHigh(vol, pctl))
			{
				logSkip("volume below percentile", _POCPullbackLELX.skipDetail("vol(" + _POCPullbackLELX.px(vol) + ") pctl(" + _POCPullbackLELX.px(pctl) + ") need(" + _POCPullbackLELX.px(VolPctl) + ")", double.NaN, "VolPctl=" + _POCPullbackLELX.px(VolPctl)));
				return;
			}
			// §3.2 / §3.3 items 4-5: the level set, the nearest level and the entry from the right side
			double tick = orderTick();   // GX spec rev 1.4 §4.14.2 item 1: the MinMove / PriceScale order-price tick (never the profile tick)
			double extreme = BUY ? fp.TradeLow : fp.TradeHigh;
			string priorProblem;
			int priorStart;
			List<double> levels = zoneLevels(out priorProblem, out priorStart);
			if (levels.Count == 0)
			{
				if (priorProblem == "roll") logSkip("prior profile crosses roll", _POCPullbackLELX.skipDetail("priorStart(" + priorStart.ToString(ci) + ") bar(" + Bars.FullSymbolData.Current.ToString(ci) + ")", double.NaN, "priorProfileUsable"));
				else if (priorProblem != null) logSkip("warm-up", _POCPullbackLELX.skipDetail("prior profile(" + priorProblem + ")", double.NaN, "priorProfileUsable"));
				else logSkip("no zone level", _POCPullbackLELX.skipDetail("nearest(none) distTicks(NA) zoneTicks(" + ZoneTicks.ToString(ci) + ")", double.NaN, "ZoneTicks=" + ZoneTicks.ToString(ci)));
				return;
			}
			double level = nearestLevel(extreme, levels);
			if (!atZone(extreme, level, ZoneTicks, tick))
			{
				logSkip("no zone level", _POCPullbackLELX.skipDetail("nearest(" + _POCPullbackLELX.px(level) + ") distTicks(" + _POCPullbackLELX.ticksOf(extreme - level, tick).ToString(ci) + ") zoneTicks(" + ZoneTicks.ToString(ci) + ")", double.NaN, "ZoneTicks=" + ZoneTicks.ToString(ci)));
				return;
			}
			if (!enteringZone(BUY, Bars.High[2], Bars.Low[2], level))
			{
				logSkip("not entering zone", _POCPullbackLELX.skipDetail("level(" + _POCPullbackLELX.px(level) + ") " + (BUY ? "high2(" + _POCPullbackLELX.px(Bars.High[2]) : "low2(" + _POCPullbackLELX.px(Bars.Low[2])) + ")", double.NaN, "entering from " + (BUY ? "above" : "below")));
				return;
			}
			// §3.3 item 6
			if (!IsRth()) { logSkip("not RTH", _POCPullbackLELX.skipDetail("time(" + Bars.Time[0].ToString("yyyy-MM-dd HH:mm", ci) + ")", double.NaN, "RTH only")); return; }
			if (entryCutoff()) return;
			// §3.4 order, stop, size
			double entry = roundPx(EPriceRole.LimitEntry, BUY, absEntryPrice(BUY, extreme, EdgeTicks, tick));   // GX spec rev 1.4 §4.14.4 step 1: LimitEntry role, the harder way (buy down, sell up)
			double structural = roundPx(EPriceRole.Stop, BUY, absStructuralStop(BUY, extreme, StopBufferTicks, tick));   // GX spec rev 1.4 §4.14.4 step 2: Stop role, away from the entry
			// GX spec rev 1.4 §4.14.4 step 4: StopOk (at least 1 tick beyond the planned entry, tolerance 1e-6 x tick) on the rounded structural stop
			if (!_POCPullbackLELX.stopOk(BUY, entry, structural, tick)) { logSkip("stop wrong side", _POCPullbackLELX.skipDetail(BUY, entry, structural, "structural", Bars.Info.BigPointValue, "StopBufferTicks=" + StopBufferTicks.ToString(ci))); return; }
			double widened = roundPx(EPriceRole.Stop, BUY, _POCPullbackLELX.widenStop(BUY, entry, structural, m_floorTicks, tick));   // GX spec rev 1.4 §4.14.4 step 3: widen, then re-round (Stop role)
			if (!_POCPullbackLELX.stopOk(BUY, entry, widened, tick)) { logSkip("stop wrong side", _POCPullbackLELX.skipDetail(BUY, entry, widened, "widened", Bars.Info.BigPointValue, "CostFloorTicks=" + m_floorTicks.ToString(CultureInfo.InvariantCulture))); return; }
			if (RecalcPending) { noteSkip("flow recalc pending"); return; }
			int q = proposeSize(BUY ? 1 : -1, entry, structural, widened);   // q < 1: the sizer logged "size 0 (<bind>)" itself
			if (q < 1) return;
			if (traceOn(ETraceLevel.Debug)) trace(ETraceLevel.Debug, "absorption setup bar(" + (Bars.CurrentBar - 1).ToString(ci) + ") extreme(" + _POCPullbackLELX.px(extreme) + ") level(" + _POCPullbackLELX.px(level) + ") vol(" + _POCPullbackLELX.px(vol) + ") pctl(" + _POCPullbackLELX.px(pctl) + ")");
			m_restAnchor = Bars.CurrentBar - 1;   // the absorption bar number (D-10 §2.8 item 1)
			m_restPx = entry; m_restStop = structural; m_restExtreme = extreme; m_restQty = q; m_restSent = 1;
			m_entry.Send(entry, q);
			m_resting.On = true;   // only the host sets On (D-10 §2.8 item 4)
			armExit(entry, structural, q);
		}

		/// <summary>D-10 §3.2: prior RTH POC / VAH / VAL / HVN peaks (only when the prior profile is usable), VWAP slot 1, and VWAP slot 2 on Data3.
		/// priorProblem is the prior profile's reason when it was left out (null when usable).</summary>
		private List<double> zoneLevels(out string priorProblem, out int priorStart)
		{
			List<double> levels = new List<double>();
			VpExtra prior = PriorRthProfile();
			priorStart = prior != null ? prior.startBar : 0;
			bool crosses = prior != null && profileCrossesRoll(prior);   // not prior.crossesRoll: buildOwnExtra never sets it (D-10 §2.3b item 4)
			priorProblem = _POCPullbackLELX.priorProfileProblem(prior == null, prior != null && prior.pocComplete, prior != null && prior.isPartial, crosses);
			if (priorProblem == null)
			{
				levels.Add(prior.poc); levels.Add(prior.vah); levels.Add(prior.val);
				foreach (Node n in prior.hvns) levels.Add(n.peak);
			}
			if (Vwap1Active) levels.Add(CurrentVwap1);
			if (Vwap2Active && CurrentVwap2Stream == 3) levels.Add(CurrentVwap2);
			levels.RemoveAll(l => !(l > 0) || double.IsInfinity(l));
			return levels;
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
		private void armExit(double entry, double structural, int q)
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
			trace(ETraceLevel.Info, "CFG " + ID + " _AbsorptionRevFuturesLELX side(" + (BUY ? "long" : "short") + ") tf(" + mkt.ResolutionLabel + ")" + tickCfgFields()
				+ " data2(" + (IsExist(2) ? "daily" : "missing") + ") data3(" + (IsExist(3) ? BarsOfData(3).Info.Name : "none") + ")"
				+ " profile(own-rth src=" + DevelopingSource.ToString() + " window=" + OwnProfileWindow.ToString() + " ds=" + DevProfileDataStream.ToString(ci) + ")"
				+ " htfVwap(" + htf + ") flow(on src=" + FlowSource.ToString() + " minQ=" + MinFlowQuality.ToString() + " reset=" + CvdReset.ToString() + ") floor(" + floor + ")"
				+ " sizer(" + SizingMode.ToString() + " alloc=" + _POCPullbackLELX.px(AllocationPct) + " risk=" + _POCPullbackLELX.px(RiskPct) + " adv=" + _POCPullbackLELX.px(MaxAdvPct) + " advDs=" + AdvDataStream.ToString(ci) + ")"
				+ " gx(target=" + _POCPullbackLELX.px(TargetR) + "R control=" + ExitControl.ToString() + "/" + n.ToString(ci) + " " + mapped + ")"
				+ " NoEntryMinutesBeforeFlat=" + NoEntryMinutesBeforeFlat.ToString(ci) + " MaxEntriesPerSession=" + MaxEntriesPerSession.ToString(ci) + " FixedContracts=" + FixedContracts.ToString(ci)
				+ " ControlExitBars=" + ControlExitBarsM1.ToString(ci) + "/" + ControlExitBarsM5.ToString(ci) + "/" + ControlExitBarsM15.ToString(ci) + "/" + ControlExitBarsH1.ToString(ci) + "/" + ControlExitBarsD1.ToString(ci)
				+ " CalibSessions=" + CalibSessions.ToString(ci) + " EdgeTicks=" + EdgeTicks.ToString(ci) + " AbsorbVolMult=" + _POCPullbackLELX.px(AbsorbVolMult) + " HoldTicks=" + HoldTicks.ToString(ci)
				+ " VolPctl=" + _POCPullbackLELX.px(VolPctl) + " ZoneTicks=" + ZoneTicks.ToString(ci) + " EntryValidBars=" + EntryValidBars.ToString(ci) + " StopBufferTicks=" + StopBufferTicks.ToString(ci) + " TargetR=" + _POCPullbackLELX.px(TargetR));
		}
	}
}
