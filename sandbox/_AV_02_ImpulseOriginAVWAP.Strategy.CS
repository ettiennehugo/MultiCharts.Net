// ## 1. Identity
// Catalogue ID: AV-02
// ID mapping: AV-02 -> _AV_02_ImpulseOriginAVWAP.Strategy.CS (class _AV_02_ImpulseOriginAVWAP).
// Name: AV-02 impulse-origin AVWAP higher-low continuation
// Header version: 2
// Rules version: spec 04 rev 1.8 (full-spec GX-5 rebuild; shared rules programme overview).
// Study class: _AV_02_ImpulseOriginAVWAP
// File: sandbox/_AV_02_ImpulseOriginAVWAP.Strategy.CS
// Stage: sandbox
// Owner approval: Approved for Batch 1 full-spec rebuild; SHORT SIDE UNCONFIRMED — testing must confirm short-side trades (Prog §7.9 item 11)
//
// ## 2. Provenance
// Source: specs/strategies/04-av-02-impulse-avwap-higher-low.md (rev 1.8), specs/strategies/00-programme-overview.md, specs/batch1-full-spec-plan.md, catalogue AV-02 (+ DV-12), EX-04.
// Taken from the source: zigzag impulse anchor (3 x ATR), anchor AVWAP from the extreme bar, first pullback into the touch zone, confirmed fractal HL/LH trigger, farther-of stop floored to the cost floor, half at the impulse extreme with an EX-04 AVWAP runner trail, anchor invalidation, 15:45 ET flat, TradesPerDay, optional adds, news blackout and NewsExitMinutes, short mirror.
// Research assumption: SHORT SIDE UNCONFIRMED — testing must confirm short-side trades (Prog §7.9 item 11). Single 15m stream, touch-zone lower edge sweep, half-and-trail, Trail-mode +1 R activation, 15:00 ET entry cut-off, 15:45 ET flat, anchor expiry 5 sessions and anchor invalidation are PROPOSED items per spec 04 §14.
//
// ## 3. Hypothesis
// Mechanism: after an impulse leg from a significant low, the AVWAP anchored at that low is the impulse buyers' average cost; the first pullback toward it that holds with a higher low shows them defending, and late shorts are trapped.
// Link: specs/strategies/04-av-02-impulse-avwap-higher-low.md.
//
// ## 4. Trade walkthrough
// Trigger: the newest confirmed 15m zigzag low (ImpulseAtrLong x ATR(20)) anchors an AVWAP accumulated from the extreme bar and usable from confirmation. The impulse high is tracked until the first 15m bar whose low enters [AVWAP - TouchLowerSigma x sigma, AVWAP + TouchUpperSigma x sigma]. Within that first pullback, a confirmed fractal (strength 3) pivot low labelled HL above the anchor low arms buy-stop AV02LE at the confirming bar high + 1 tick. The pullback fails (anchor done) on a close < AVWAP - 1 sigma or any low < anchor low.
// Management: initial stop = farther of HL - 1 tick and AVWAP - StopSigma x sigma, widened to optionalCostFloor(1). Shared #159 three-cap sizer (or FixedContracts). Optional OnNewPullback adds (default None).
// Exit: embedded GX. TargetMode = ImpulseHigh scales floor(q/2) at the frozen impulse high (AV02LT1) and trails the runner at AVWAP - TrailOffsetTicks; T1 already passed -> whole position trails with AV02 Info: T1-SKIPPED. TargetMode = Trail trails the whole position from +1 R. AVWAP-loss close, anchor-low close before the trail, FlatBy 15:45 ET, optional news exit.
// Short (SHORT SIDE UNCONFIRMED — testing must confirm short-side trades (Prog §7.9 item 11)): mirror from a confirmed zigzag high; sell-stop AV02SE = confirming bar low - 1 tick.
//
// ## 5. Timing
// Signal evaluated: closed 15-minute signal bars (Data1 if 15-minute, else Data2 15-minute); pending stops re-sent and GX managed on every closed Data1 bar.
// Order sent: buy-stop AV02LE / sell-short-stop AV02SE; optional add stops AV02LA1..2 / AV02SA1..2; GX stop, T1 limit and market exits.
// Can fill: next bar or later for resting stops/limits. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one direction (no reversals). Adds only when AddMode = OnNewPullback (default None).
// Re-entry: one trade per anchor; a new trade needs a new confirmed anchor. Trades per day per TradesPerDay.
// Same session after a stop: only from a new anchor, subject to TradesPerDay.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES, then @NQ; CL/GC later. No symbol is hard-coded.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 15-minute (spec 04 §2), or Data1 = 1-minute + Data2 = 15-minute (the previous port layout), dxFeed continuous unadjusted, 24h Globex template.
// Data1: 15-minute signal series, or the 1-minute detail series. Tests use data through 2024-12-31 only.
// Data2: 15-minute signal series when Data1 is 1-minute; or the 1-day series for AdvDataStream when Data1 is 15-minute.
// Further series: 1-day series on AdvDataStream required when SizingMode = ThreeCap.
// Warmup: 20 sessions.
//
// ## 9. Entry and filters
// All of these must be true: live anchor with its first pullback started and not failed, confirmed HL/LH, Side allows the direction, RTH signal bar inside EntryStartHHMM..EntryEndHHMM, before the flat-by cutoff minus NoEntryMinutesBeforeFlat, not a roll-window day, not in EventBlackout or the NewsExitMinutes window, TradesPerDay not reached, valid stop, shared sizer q >= 1.
// Skip when: no-anchor, pullback-failed, no-hl, event-blackout, news-window, roll-window, risk-budget, after-cutoff, daily-limit, side-off, invalid-stop, add-profit, add-risk.
// Entry cutoff: no entry outside 09:45-15:00 ET (defaults) or within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = min(qA, qR, qV) (programme overview §7.8.1), or FixedContracts in mechanics mode. No arbitrary position-size cap.
// Risk limit: qR keeps q x widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity; q < 1 skips with the sizer's rate-limited "size 0 (<cap>)" line.
// Size is never shrunk to fit a stop: yes. Cost floor: optionalCostFloor(1) resolved once at startup — a symbol with no cost row logs one Warning at startup and no cost floor applies, so the stop distance is unchanged (Ettienne 2026-12-20); symbols with a cost row enforce the floor.
//
// ## 11. Orders, execution, and costs
// Entry order: AV02LE (Buy Stop) / AV02SE (SellShort Stop); adds AV02LA1, AV02LA2, AV02SA1, AV02SA2.
// Exit orders: embedded GX prefix AV02 (AV02LS/SS, AV02LT1/ST1, AV02LX/SX). GX FlatBy: flat at 15:45 ET (early-close aware).
// Fill assumption: resting stop/limit orders; market exits fill next bar. IOG is off.
// Costs: MultiCharts commission and slippage. Stop distance is floored via optionalCostFloor(1) (no cost row logs one startup Warning and leaves the stop unchanged).
//
// ## 12. Trade management
// While open: embedded GX (exitBar), EX-04 AVWAP trail via GxTrailLow/GxTrailHigh, AVWAP-loss and anchor invalidation via GxInvalidate, news exit via GxMinutesToNews, optional adds.
//
// ## 13. Exits
// Exit orders: embedded GX exitPlan and exitBar. Same-bar precedence: MM force-close -> stop -> T1 -> news exit -> FlatBy -> anchor invalidation / AVWAP-loss close -> trail update.
// Hard stop: farther of HL - 1 tick / LH + 1 tick and AVWAP -/+ StopSigma x sigma, widened to optionalCostFloor(1); frozen at entry.
// Target: TargetMode = ImpulseHigh scales floor(q/2) at the frozen impulse extreme and trails the runner; TargetMode = Trail trails the whole position after +1 R.
// Time exit: intraday FlatBy at FlatHHMM (default 15:45 ET, early-close aware). No overnight.
// Invalidation: before the trail is on, a 15m close below the anchor low (short: above the anchor high); after the trail is on, a 15m close beyond AVWAP -/+ TrailOffsetTicks.
//
// ## 14. Regimes
// Suitable: impulse legs followed by a defended first pullback to the impulse AVWAP.
// Unsuitable: choppy sessions without impulses, roll windows, tier-1 macro blackouts.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "AV").
// Engines enabled: M-PA AtrZigZag (anchor) plus ExtraPriceAction fractal roles "hl" / "lh" (and "zzs" when ImpulseAtrShort differs), M-AVWAP swing anchors (P2 shadow on Data1), M-EVENT tier-1 blackout with partial coverage, M-INSTR cost floor and Table rolls, M-DAILY Atr20d, embedded GX, shared #159 sizer.
// Engine settings enabled: set in Create/StartCalc. RollDetection = Table (the CME roll-date table from the Data1 profile, contract years 2000-2035, RollTableFromProfile; Off on a non-futures symbol). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: closed bars only; pivots exist from confirmation.
// Repaint: Not applicable.
// Survivorship: Not applicable.
// Rolls: RollDetection Table; anchors invalidated at a roll; roll-window days skipped.
// Data quality: Not yet verified natively on a chart.
// Other: SHORT SIDE UNCONFIRMED — testing must confirm short-side trades (Prog §7.9 item 11). Spec-vs-GX note: in TargetMode = Trail, GX ETrailStart.AtTrigger checks bar.Close (close-based per GX spec), whereas spec 04 §5a writes low <= entry - 1 R for shorts; shared _GenericExit is left untouched.
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below (spec 04 sections 6, 8.1 and 8.2). An invalid input logs Error and the run takes no trades.
// Fixed or research-tuned: TouchLowerSigmaLong / TouchLowerSigmaShort and TargetMode are research-tuned (the registered 2 x 2 sweep); the rest is fixed.
//
// Input: Side
// Purpose: direction filter: which impulse anchors may be traded
// Default: Both
// Units: ESide
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly ignores short (swing-high) triggers with AV-02 Info: SKIP side-off; ShortOnly ignores long triggers
// Interactions: TradesPerDay (counted across both sides for OnePerInstrument)
// Fixed or research-tuned: fixed
//
// Input: ImpulseAtrLong / ImpulseAtrShort
// Purpose: zigzag reversal size that defines the impulse: a swing low (long) / swing high (short) is confirmed only after a reversal of this many ATR(20)
// Default: 3.0 / 3.0
// Units: x ATR(20) of the 15-minute signal stream
// Range: > 0 (otherwise Error, no trades)
// Effect: larger gives fewer, more significant anchors; when the two differ the short anchors come from a separate zigzag instance (role zzs)
// Interactions: anchor AVWAP, AnchorMaxAgeSessions
// Fixed or research-tuned: fixed (Cat. AV-02)
//
// Input: TouchLowerSigmaLong / TouchLowerSigmaShort
// Purpose: far-side edge of the first-pullback touch zone: below AVWAP for longs, above AVWAP for shorts
// Default: 0.25 / 0.25
// Units: sigma of the anchor AVWAP
// Range: >= 0 (otherwise Error, no trades)
// Effect: larger widens the zone away from the impulse
// Interactions: TouchUpperSigmaLong / TouchUpperSigmaShort
// Fixed or research-tuned: research-tuned (registered sweep {0.25, 0.5})
//
// Input: TouchUpperSigmaLong / TouchUpperSigmaShort
// Purpose: near-side edge of the touch zone: above AVWAP for longs, below AVWAP for shorts
// Default: 0.5 / 0.5
// Units: sigma of the anchor AVWAP
// Range: >= 0 (otherwise Error, no trades)
// Effect: larger lets a shallower pullback start the first pullback
// Interactions: TouchLowerSigmaLong / TouchLowerSigmaShort
// Fixed or research-tuned: fixed (Cat. AV-02 rule line)
//
// Input: TargetMode
// Purpose: target structure
// Default: ImpulseHigh
// Units: ETargetMode
// Range: ImpulseHigh, Trail
// Effect: ImpulseHigh scales floor(q/2) at the frozen impulse extreme and trails the runner on the anchor AVWAP -/+ TrailOffsetTicks; Trail has no fixed target and trails the whole position from +1 R
// Interactions: SingleLotMode, TrailOffsetTicksLong / TrailOffsetTicksShort
// Fixed or research-tuned: research-tuned (registered sweep {ImpulseHigh, Trail})
//
// Input: StopSigmaLong / StopSigmaShort
// Purpose: AVWAP band leg of the initial stop: AVWAP - k sigma (long) / AVWAP + k sigma (short)
// Default: 1.0 / 1.0
// Units: sigma of the anchor AVWAP
// Range: > 0 (otherwise Error, no trades)
// Effect: larger puts the stop farther from the AVWAP; the stop is the farther of this leg and the HL - 1 tick / LH + 1 tick
// Interactions: optionalCostFloor(1), RiskPct
// Fixed or research-tuned: fixed
//
// Input: TrailOffsetTicksLong / TrailOffsetTicksShort
// Purpose: EX-04 trail offset from the anchor AVWAP, and the AVWAP-loss close distance
// Default: 2 / 2
// Units: ticks
// Range: >= 1 (otherwise Error, no trades)
// Effect: larger trails farther from the AVWAP and exits later on an AVWAP-loss close
// Interactions: TargetMode
// Fixed or research-tuned: fixed (EX-04)
//
// Input: AddMode
// Purpose: allow adds to an open runner on a new confirmed HL / LH
// Default: None
// Units: EAddMode
// Range: None, OnNewPullback
// Effect: None never adds; OnNewPullback arms an add stop above a new HL (below a new LH) that holds beyond AVWAP +/- 0.25 sigma while the profit gate holds
// Interactions: MaxAdds, AddContracts, AddMinRLong / AddMinRShort, AddStopMode, M-PORT AddPolicy
// Fixed or research-tuned: fixed per registration
//
// Input: MaxAdds
// Purpose: maximum adds per trade
// Default: 2
// Units: adds
// Range: 0..4 (otherwise Error, no trades)
// Effect: limits add legs (AV02LA1..2 / AV02SA1..2)
// Interactions: AddMode
// Fixed or research-tuned: fixed (PROPOSED)
//
// Input: AddContracts
// Purpose: contracts per add
// Default: 1
// Units: contracts
// Range: 1..5 (otherwise Error, no trades)
// Effect: size of each add leg
// Interactions: AddMode, MaxAdds
// Fixed or research-tuned: fixed (PROPOSED)
//
// Input: AddMinRLong / AddMinRShort
// Purpose: in-profit gate for an add: last close at least this many current R beyond the average entry
// Default: 1.0 / 1.0
// Units: R (re-based on each add fill)
// Range: 0.5..3 (otherwise Error, no trades)
// Effect: larger requires more open profit before an add
// Interactions: AddMode
// Fixed or research-tuned: fixed (PROPOSED)
//
// Input: AddStopMode
// Purpose: whole-position stop handling on an add fill
// Default: RaiseToAddLow
// Units: EAddStopMode
// Range: RaiseToAddLow, KeepCurrent
// Effect: RaiseToAddLow moves the stop one-way to the add HL - 1 tick (LH + 1 tick); KeepCurrent leaves it
// Interactions: AddMode
// Fixed or research-tuned: fixed
//
// Input: TradesPerDay
// Purpose: daily trade cap counted on fills
// Default: OnePerInstrument (owner-approved 2026-11-11 10:08 ET)
// Units: ETradesPerDay
// Range: OnePerInstrument, OnePerSide, Unlimited
// Effect: OnePerInstrument: the first fill of either side ends the day; OnePerSide: at most one long and one short per day; Unlimited: only the one-trade-per-anchor rule
// Interactions: Side
// Fixed or research-tuned: fixed per registration
//
// Input: AnchorMaxAgeSessions
// Purpose: anchor expiry
// Default: 5 (PROPOSED)
// Units: sessions
// Range: 1..10 (otherwise Error, no trades)
// Effect: an anchor older than this many completed sessions is dropped with its pending trigger
// Interactions: ImpulseAtrLong / ImpulseAtrShort
// Fixed or research-tuned: fixed (PROPOSED)
//
// Input: SingleLotMode
// Purpose: target vs runner behaviour when the actual sized quantity q == 1 in TargetMode = ImpulseHigh
// Default: ExitAtT1
// Units: ESingleLotMode
// Range: ExitAtT1, RunnerOnly
// Effect: ExitAtT1 exits the single lot at T1; RunnerOnly skips T1 and trails the single lot as a runner
// Interactions: TargetMode, shared sizer q
// Fixed or research-tuned: fixed
//
// Input: EntryStartHHMM
// Purpose: first ET time (signal-bar close stamp) at which an entry stop may be sent
// Default: 945
// Units: ET HHMM
// Range: valid clock < EntryEndHHMM (otherwise Error, no trades)
// Effect: later delays entries after the open
// Interactions: EntryEndHHMM
// Fixed or research-tuned: fixed (PROPOSED)
//
// Input: EntryEndHHMM
// Purpose: last ET time (signal-bar close stamp) at which an entry stop may be sent
// Default: 1500 (PROPOSED)
// Units: ET HHMM
// Range: valid clock > EntryStartHHMM and <= FlatHHMM (otherwise Error, no trades)
// Effect: a pending trigger is not sent after this time (SKIP after-cutoff) and is sent again next session while its pullback is alive
// Interactions: EntryStartHHMM, FlatHHMM, NoEntryMinutesBeforeFlat
// Fixed or research-tuned: fixed (PROPOSED)
//
// Input: FlatHHMM
// Purpose: ET clock time for the GX intraday FlatBy exit on regular sessions
// Default: 1545 (PROPOSED bar alignment)
// Units: ET HHMM
// Range: valid clock >= EntryEndHHMM (otherwise Error, no trades)
// Effect: flattens any open position at FlatHHMM (early-close calendar overrides to close - 5 min); no overnight
// Interactions: EntryEndHHMM, NoEntryMinutesBeforeFlat
// Fixed or research-tuned: fixed (PROPOSED)
//
// Input: NewsExitMinutes
// Purpose: minutes before a tier-1 scheduled release to flatten open positions and cancel pending entries
// Default: 0 (off; PROPOSED)
// Units: minutes
// Range: 0..120 (otherwise Error, no trades)
// Effect: 0 holds through releases with the stop; > 0 flattens when 0 < MinutesTo(T1) < NewsExitMinutes + bar minutes and uses the setup's attempt
// Interactions: EventConfig tier-1 blackout
// Fixed or research-tuned: fixed (PROPOSED)
//
// Input: SizingMode
// Purpose: select shared #159 three-cap position sizing or fixed-contract mechanics mode
// Default: ThreeCap
// Units: ESizingMode
// Range: ThreeCap, FixedContracts
// Effect: ThreeCap computes q = min(qA, qR, qV); FixedContracts trades FixedContracts without caps
// Interactions: AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Fixed or research-tuned: fixed (FixedContracts for mechanics tests only)
//
// Input: AllocationPct
// Purpose: maximum position notional as a fraction of equity (qA cap)
// Default: 0 (= class default: 0.5 futures, 0.3 stocks/ETFs)
// Units: fraction of equity, 0 to 1 (1 = 100%)
// Range: 0 or (0, 1]
// Effect: caps notional exposure in ThreeCap mode
// Interactions: SizingMode, M-PORT book equity
// Fixed or research-tuned: fixed
//
// Input: RiskPct
// Purpose: maximum initial trade risk as a fraction of equity on the cost-floor-widened stop (qR cap); the spec 04 name RiskFractionPct is this input
// Default: 0.01 (1%)
// Units: fraction of equity, 0 to 1 (1 = 100%)
// Range: (0, 1] (otherwise Error, no trades)
// Effect: caps q x widened stop distance x BigPointValue <= RiskPct x equity; also bounds open risk on adds
// Interactions: SizingMode, optionalCostFloor(1), AddMode
// Fixed or research-tuned: fixed
//
// Input: MaxAdvPct
// Purpose: maximum position size as a fraction of 20-day average daily volume (qV cap)
// Default: 0.2
// Units: fraction of ADV20, 0 to 1 (1 = 100%)
// Range: (0, 1]
// Effect: caps liquidity participation in ThreeCap mode
// Interactions: SizingMode, AdvDataStream
// Fixed or research-tuned: fixed
//
// Input: FixedContracts
// Purpose: contract count traded when SizingMode = FixedContracts
// Default: 2
// Units: contracts
// Range: >= 1
// Effect: ignored in ThreeCap mode; trades FixedContracts in mechanics mode so the 50/50 scale-out can be exercised
// Interactions: SizingMode, SingleLotMode
// Fixed or research-tuned: fixed (mechanics tests only)
//
// Input: AdvDataStream
// Purpose: Data stream index of the 1-day series supplying ADV20 to the shared sizer
// Default: 0 (= unset)
// Units: Data stream index
// Range: 0 or >= 2 (1-day series required when SizingMode = ThreeCap)
// Effect: ThreeCap stops at StartCalc with SIZE Error if unset, missing, Data1, or not 1-day
// Interactions: SizingMode, MaxAdvPct
// Fixed or research-tuned: fixed
//
// Input: ControlArm
// Purpose: optional research control mode (random entry, shifted levels, delayed entry)
// Default: None
// Units: EControlArm
// Range: None, RandomEntry, ShiftLevels, DelayEntryBars
// Effect: routes ControlMode to the _CustomSignal control infrastructure; None runs the normal rules
// Interactions: logSignal ctx logs the P2, SMA and 50% retracement shadows
// Fixed or research-tuned: fixed (research control)
//
// Input: AcceptancePolicy
// Purpose: offline evaluator acceptance policy tag recorded in CFG
// Default: CatalogueDefault
// Units: EAcceptancePolicy
// Range: CatalogueDefault, BigWinnerTrend
// Effect: journaled in the CFG line for offline evaluation
// Interactions: MaxSingleTradeNetProfitPct, OutlierRemovalPct
// Fixed or research-tuned: fixed
//
// Input: MaxSingleTradeNetProfitPct
// Purpose: offline evaluator single-trade net profit cap fraction recorded in CFG
// Default: 0.1 (10%)
// Units: fraction, 0 to 1 (1 = 100%)
// Range: (0, 1] (otherwise Error, no trades)
// Effect: journaled in the CFG line for offline evaluation
// Interactions: AcceptancePolicy
// Fixed or research-tuned: fixed
//
// Input: OutlierRemovalPct
// Purpose: offline evaluator top-winner outlier removal fraction recorded in CFG
// Default: 0.01 (1%)
// Units: fraction, 0 to 1 (1 = 100%)
// Range: (0, 0.1] (otherwise Error, no trades)
// Effect: journaled in the CFG line for offline evaluation
// Interactions: AcceptancePolicy
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: no new entry in the last N minutes before the date-aware flat-by cutoff (early closes included)
// Default: 25 minutes
// Units: minutes
// Range: >= 0 (0 disables the pre-flat cutoff; otherwise Error, no trades)
// Effect: blocks entry orders whose fill bar would end within N minutes of the date-aware flat-by cutoff
// Interactions: FlatHHMM, EntryEndHHMM
// Fixed or research-tuned: fixed
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes. No result for this file has been read.
// catalogue-default: judge this file by its catalogue kill (not better than the 50% retracement benchmark, the fake anchor and the SMA control), catalogue section 2.3 and the A2 generic kill.
// big-winner-trend: Not applied
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: Not yet verified
// Window used: a run, when one exists, uses data through 2024-12-31 only.
// Holdout stays unviewed.
//
// ## 20. Edge monitoring
// A person reads this section. It does not place orders and it does not change parameters.
// Expectancy: Not yet verified
// No automatic retune. No autonomous live trading.
//
// ## 21. Log diagnostics
// journalArm name: AV02LE / AV02SE.
// logSignal tag: AV02
// Lines: AV-02 CFG, AV-02 ANCHOR, AV-02 PULLBACK, AV-02 FAIL, AV-02 Info: SKIP <reason>, AV-02 T1, AV-02 TRAIL, AV-02 ADD, AV-02 EXIT, AV02 Info: T1-SKIPPED.
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal).
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay.
// Market tag: futures-only
// SHORT SIDE UNCONFIRMED — testing must confirm short-side trades (Prog §7.9 item 11)
// IOG is disabled.


using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	// Pure AV-02 rules (spec 04 rev 1.8), free of MultiCharts types so tests/Av02Tests can run them off MultiCharts.
	// side = +1 long (swing-low anchor), -1 short (swing-high anchor). SHORT SIDE UNCONFIRMED — testing must confirm short-side trades (Prog §7.9 item 11)
	internal enum EAv02TargetMode { ImpulseHigh, Trail }
	internal enum EAv02TradesPerDay { OnePerInstrument, OnePerSide, Unlimited }
	internal enum EAv02AddMode { None, OnNewPullback }
	internal enum EAv02AddStopMode { RaiseToAddLow, KeepCurrent }
	internal enum EAv02PivotLabel { Other, HL, LH }

	/// <summary>One anchor AVWAP accumulated from the anchor (extreme) bar forward: typical price (H+L+C)/3 weighted by volume, as _AvwapManager.</summary>
	internal sealed class Av02Avwap
	{
		private double m_pv, m_p2v, m_v;
		private double m_tpSum;
		private int m_n;
		public int Bars { get { return m_n; } }
		public double Value { get { return m_v > 0 ? m_pv / m_v : double.NaN; } }
		public double Sigma
		{
			get
			{
				if (!(m_v > 0)) return double.NaN;
				double v = m_pv / m_v, vr = m_p2v / m_v - v * v;
				return vr > 0 ? Math.Sqrt(vr) : 0;
			}
		}
		/// <summary>K-SMA control: unweighted mean typical price over the bars since the anchor.</summary>
		public double Sma { get { return m_n > 0 ? m_tpSum / m_n : double.NaN; } }
		public void Reset() { m_pv = m_p2v = m_v = 0; m_tpSum = 0; m_n = 0; }
		public void Add(double high, double low, double close, double volume)
		{
			double tp = (high + low + close) / 3.0;
			m_n++;
			m_tpSum += tp;
			if (volume > 0) { m_pv += tp * volume; m_p2v += tp * tp * volume; m_v += volume; }
		}
		public double Band(double k) { double v = Value, s = Sigma; return double.IsNaN(v) || double.IsNaN(s) ? double.NaN : v + k * s; }
	}

	/// <summary>Per-side anchor and first-pullback state (spec 04 §4, §5a).</summary>
	internal sealed class Av02Side
	{
		public readonly int Side;
		public bool Has;
		public long Key;                 // anchor identity (extreme bar time ticks + side)
		public DateTime AnchorTime, UsableFrom, AnchorDay;
		public double AnchorPx = double.NaN;
		public double Extreme = double.NaN;   // impulse high (long) / impulse low (short), frozen when the pullback starts
		public readonly Av02Avwap Av = new Av02Avwap();
		public bool Pullback, Failed, Traded, Pending;
		public string FailReason = "";
		public DateTime PullbackTime = DateTime.MinValue;
		public double Trigger = double.NaN, PivotPx = double.NaN, Structural = double.NaN, Widened = double.NaN, T1 = double.NaN;
		public int Qty;
		public bool Sized;
		public int DelayLeft = -1;          // ControlArm = DelayEntryBars
		public double DelayPivot = double.NaN;
		public Av02Side(int side) { Side = side; }
		public void Clear()
		{
			Has = false; Key = 0; AnchorPx = double.NaN; Extreme = double.NaN; Av.Reset();
			Pullback = Failed = Traded = Pending = Sized = false; DelayLeft = -1; DelayPivot = double.NaN; FailReason = ""; PullbackTime = DateTime.MinValue;
			Trigger = PivotPx = Structural = Widened = T1 = double.NaN; Qty = 0;
		}
		public void Disarm() { Pending = false; Sized = false; Trigger = PivotPx = Structural = Widened = T1 = double.NaN; Qty = 0; }
	}

	internal static class _Av02Rules
	{
		public static int Minutes(int hhmm) { return (hhmm / 100) * 60 + (hhmm % 100); }

		public static bool ValidClock(int hhmm)
		{
			if (hhmm < 0 || hhmm > 2359) return false;
			int m = hhmm % 100;
			return m <= 59;
		}

		public static string Num(double v)
		{
			if (double.IsNaN(v)) return "NaN";
			if (double.IsPositiveInfinity(v)) return "Inf";
			if (double.IsNegativeInfinity(v)) return "-Inf";
			return v.ToString("0.#####", CultureInfo.InvariantCulture);
		}

		private static bool Finite(double v) { return !double.IsNaN(v) && !double.IsInfinity(v); }

		public static List<string> Validate(
			double impulseAtrLong, double impulseAtrShort,
			double touchLowerLong, double touchLowerShort, double touchUpperLong, double touchUpperShort,
			double stopSigmaLong, double stopSigmaShort, int trailLong, int trailShort,
			int maxAdds, int addContracts, double addMinRLong, double addMinRShort, int anchorMaxAge,
			int entryStart, int entryEnd, int flat, int newsExit, double riskPct,
			double maxSingleTradePct, double outlierPct, int noEntryMinutesBeforeFlat)
		{
			var bad = new List<string>();
			if (!(Finite(impulseAtrLong) && impulseAtrLong > 0)) bad.Add("ImpulseAtrLong must be > 0");
			if (!(Finite(impulseAtrShort) && impulseAtrShort > 0)) bad.Add("ImpulseAtrShort must be > 0");
			if (!(Finite(touchLowerLong) && touchLowerLong >= 0)) bad.Add("TouchLowerSigmaLong must be >= 0");
			if (!(Finite(touchLowerShort) && touchLowerShort >= 0)) bad.Add("TouchLowerSigmaShort must be >= 0");
			if (!(Finite(touchUpperLong) && touchUpperLong >= 0)) bad.Add("TouchUpperSigmaLong must be >= 0");
			if (!(Finite(touchUpperShort) && touchUpperShort >= 0)) bad.Add("TouchUpperSigmaShort must be >= 0");
			if (!(Finite(stopSigmaLong) && stopSigmaLong > 0)) bad.Add("StopSigmaLong must be > 0");
			if (!(Finite(stopSigmaShort) && stopSigmaShort > 0)) bad.Add("StopSigmaShort must be > 0");
			if (trailLong < 1) bad.Add("TrailOffsetTicksLong must be >= 1");
			if (trailShort < 1) bad.Add("TrailOffsetTicksShort must be >= 1");
			if (maxAdds < 0 || maxAdds > 4) bad.Add("MaxAdds must be 0..4");
			if (addContracts < 1 || addContracts > 5) bad.Add("AddContracts must be 1..5");
			if (!(Finite(addMinRLong) && addMinRLong >= 0.5 && addMinRLong <= 3)) bad.Add("AddMinRLong must be 0.5..3");
			if (!(Finite(addMinRShort) && addMinRShort >= 0.5 && addMinRShort <= 3)) bad.Add("AddMinRShort must be 0.5..3");
			if (anchorMaxAge < 1 || anchorMaxAge > 10) bad.Add("AnchorMaxAgeSessions must be 1..10");
			if (!ValidClock(entryStart)) bad.Add("EntryStartHHMM is not a valid clock");
			if (!ValidClock(entryEnd)) bad.Add("EntryEndHHMM is not a valid clock");
			if (!ValidClock(flat)) bad.Add("FlatHHMM is not a valid clock");
			if (ValidClock(entryStart) && ValidClock(entryEnd) && ValidClock(flat) && !(Minutes(entryStart) < Minutes(entryEnd) && Minutes(entryEnd) <= Minutes(flat)))
				bad.Add("need EntryStartHHMM < EntryEndHHMM <= FlatHHMM");
			if (newsExit > 120) bad.Add("NewsExitMinutes must be <= 120");
			if (!(Finite(riskPct) && riskPct > 0 && riskPct <= 1)) bad.Add("RiskPct must be in (0, 1]");
			if (!(Finite(maxSingleTradePct) && maxSingleTradePct > 0 && maxSingleTradePct <= 1)) bad.Add("MaxSingleTradeNetProfitPct must be in (0, 1]");
			if (!(Finite(outlierPct) && outlierPct > 0 && outlierPct <= 0.1)) bad.Add("OutlierRemovalPct must be in (0, 0.1]");
			if (noEntryMinutesBeforeFlat < 0) bad.Add("NoEntryMinutesBeforeFlat must be >= 0");
			return bad;
		}

		/// <summary>Entry window on the signal bar's ET close stamp: EntryStartHHMM <= t <= EntryEndHHMM (the bar stamped 15:00 closes at 15:00).</summary>
		public static bool InEntryWindow(int etMinutes, int entryStartHHMM, int entryEndHHMM)
		{
			return etMinutes >= Minutes(entryStartHHMM) && etMinutes <= Minutes(entryEndHHMM);
		}

		/// <summary>First pullback: long low inside [AVWAP - lower*sigma, AVWAP + upper*sigma]; short high inside [AVWAP - upper*sigma, AVWAP + lower*sigma].</summary>
		public static bool InTouchZone(int side, double high, double low, double avwap, double sigma, double lowerSigma, double upperSigma)
		{
			if (double.IsNaN(avwap) || double.IsNaN(sigma)) return false;
			double px = side > 0 ? low : high;
			double lo = side > 0 ? avwap - lowerSigma * sigma : avwap - upperSigma * sigma;
			double hi = side > 0 ? avwap + upperSigma * sigma : avwap + lowerSigma * sigma;
			return px >= lo && px <= hi;
		}

		/// <summary>Pullback failure: long close < AVWAP - 1 sigma or low < anchor low; short close > AVWAP + 1 sigma or high > anchor high. "" = not failed.</summary>
		public static string FailReason(int side, double close, double high, double low, double avwap, double sigma, double anchorPx)
		{
			if (side > 0)
			{
				if (low < anchorPx) return "below-anchor";
				if (!double.IsNaN(avwap) && !double.IsNaN(sigma) && close < avwap - sigma) return "close<avwap-1s";
			}
			else
			{
				if (high > anchorPx) return "above-anchor";
				if (!double.IsNaN(avwap) && !double.IsNaN(sigma) && close > avwap + sigma) return "close>avwap+1s";
			}
			return "";
		}

		/// <summary>Trigger pivot: long confirmed fractal pivot low labelled HL above the anchor low; short pivot high labelled LH below the anchor high.</summary>
		public static bool TriggerPivotMatches(int side, bool pivotIsHigh, EAv02PivotLabel label, double pivotPrice, double anchorPx)
		{
			if (side > 0) return !pivotIsHigh && label == EAv02PivotLabel.HL && pivotPrice > anchorPx;
			return pivotIsHigh && label == EAv02PivotLabel.LH && pivotPrice < anchorPx;
		}

		/// <summary>Buy-stop = confirming bar high + 1 tick; sell-stop = confirming bar low - 1 tick.</summary>
		public static double TriggerPrice(int side, double barHigh, double barLow, double tick)
		{
			return side > 0 ? barHigh + tick : barLow - tick;
		}

		/// <summary>Initial stop: farther of pivot -/+ 1 tick and AVWAP -/+ StopSigma*sigma.</summary>
		public static double StructuralStop(int side, double avwap, double sigma, double stopSigma, double pivotPrice, double tick)
		{
			double band = side > 0 ? avwap - stopSigma * sigma : avwap + stopSigma * sigma;
			double piv = side > 0 ? pivotPrice - tick : pivotPrice + tick;
			return side > 0 ? Math.Min(piv, band) : Math.Max(piv, band);
		}

		/// <summary>Cost-floor widening from the planned entry; floorPoints 0 (no cost row) leaves the stop unchanged.</summary>
		public static double Widen(int side, double entry, double structuralStop, double floorPoints)
		{
			if (!(floorPoints > 0)) return structuralStop;
			if (side > 0) return entry - structuralStop < floorPoints ? entry - floorPoints : structuralStop;
			return structuralStop - entry < floorPoints ? entry + floorPoints : structuralStop;
		}

		/// <summary>T1 already passed: long px >= T1, short px <= T1.</summary>
		/// <summary>GX spec rev 1.4 §4.14.4 step 4: the stop is at least 1 tick beyond the planned entry; tick-relative tolerance 1e-6 x tick, exact on grid prices for any tick size.</summary>
		public static bool StopOk(int side, double entry, double stop, double tick)
		{
			if (double.IsNaN(entry) || double.IsNaN(stop)) return false;
			double tol = 1e-6 * tick;
			return side > 0 ? stop <= entry - tick + tol : side < 0 && stop >= entry + tick - tol;
		}
		public static bool IsT1Passed(int side, double px, double t1)
		{
			if (double.IsNaN(t1)) return false;
			return side > 0 ? px >= t1 : px <= t1;
		}

		public static double RewardToRisk(int side, double entry, double stop, double t1)
		{
			double r = Math.Abs(entry - stop);
			if (!(r > 0) || double.IsNaN(t1)) return double.NaN;
			return side * (t1 - entry) / r;
		}

		/// <summary>EX-04 trail stop: long AVWAP - offset ticks, short AVWAP + offset ticks.</summary>
		public static double AvwapTrailLevel(int side, double avwap, int offsetTicks, double tick)
		{
			return side > 0 ? avwap - offsetTicks * tick : avwap + offsetTicks * tick;
		}

		/// <summary>Host level for GxTrailLow / GxTrailHigh: GX BarExtreme subtracts (long) / adds (short) one tick.</summary>
		public static double GxTrailHostLevel(int side, double avwap, int offsetTicks, double tick)
		{
			return side > 0 ? avwap - (offsetTicks - 1) * tick : avwap + (offsetTicks - 1) * tick;
		}

		/// <summary>EX-04 AVWAP-loss market exit: long close < AVWAP - offset ticks; short close > AVWAP + offset ticks.</summary>
		public static bool AvwapLossClose(int side, double close, double avwap, int offsetTicks, double tick)
		{
			if (double.IsNaN(avwap)) return false;
			double lvl = AvwapTrailLevel(side, avwap, offsetTicks, tick);
			return side > 0 ? close < lvl : close > lvl;
		}

		/// <summary>Anchor invalidation before T1: long close < anchor low; short close > anchor high.</summary>
		public static bool AnchorInvalidClose(int side, double close, double anchorPx)
		{
			return side > 0 ? close < anchorPx : close > anchorPx;
		}

		public static double TightenOneWay(int side, double currentStop, double candidate)
		{
			return side > 0 ? Math.Max(currentStop, candidate) : Math.Min(currentStop, candidate);
		}

		/// <summary>Trades-per-day gate, counted on fills.</summary>
		public static bool DailyLimitReached(EAv02TradesPerDay mode, int side, int longFillsToday, int shortFillsToday)
		{
			if (mode == EAv02TradesPerDay.Unlimited) return false;
			if (mode == EAv02TradesPerDay.OnePerSide) return side > 0 ? longFillsToday >= 1 : shortFillsToday >= 1;
			return longFillsToday + shortFillsToday >= 1;
		}

		/// <summary>Add hold rule: long HL above AVWAP + 0.25 sigma; short LH below AVWAP - 0.25 sigma.</summary>
		public static bool AddPivotHolds(int side, double pivotPrice, double avwap, double sigma, double holdSigma)
		{
			if (double.IsNaN(avwap) || double.IsNaN(sigma)) return false;
			return side > 0 ? pivotPrice > avwap + holdSigma * sigma : pivotPrice < avwap - holdSigma * sigma;
		}

		public static bool AddProfitGateOk(int side, double close, double avgEntry, double addMinR, double currentOneR)
		{
			if (!(currentOneR > 0)) return false;
			return side > 0 ? close >= avgEntry + addMinR * currentOneR : close <= avgEntry - addMinR * currentOneR;
		}

		public static double AddStopCandidate(int side, EAv02AddStopMode mode, double currentStop, double pivotPrice, double tick)
		{
			if (mode == EAv02AddStopMode.KeepCurrent) return currentStop;
			double cand = side > 0 ? pivotPrice - tick : pivotPrice + tick;
			return TightenOneWay(side, currentStop, cand);
		}

		/// <summary>Open-risk check for an add: risk from the average entry after the add to the new whole-position stop, in dollars, <= RiskPct x equity.</summary>
		public static bool AddOpenRiskOk(int side, int openQty, double avgEntry, int addQty, double addEntry, double newStop, double bpv, double equity, double riskPct)
		{
			if (!(equity > 0) || double.IsNaN(equity)) return true;   // equity unknown: the MM / sizer decide elsewhere
			int q = openQty + addQty;
			if (q <= 0) return true;
			double avg = (avgEntry * openQty + addEntry * addQty) / q;
			double riskPts = side > 0 ? avg - newStop : newStop - avg;
			if (riskPts < 0) riskPts = 0;
			return riskPts * bpv * q <= equity * riskPct;
		}

		/// <summary>News exit / news window: 0 < minutesTo < N + bar minutes (Prog §7.6).</summary>
		public static bool InNewsExitWindow(double minutesTo, int newsExitMinutes, int barMinutes)
		{
			if (newsExitMinutes <= 0 || double.IsNaN(minutesTo)) return false;
			return minutesTo > 0 && minutesTo < newsExitMinutes + barMinutes;
		}

		/// <summary>50% retracement benchmark price of anchor -> impulse extreme.</summary>
		public static double HalfRetracement(double anchorPx, double extreme)
		{
			if (double.IsNaN(anchorPx) || double.IsNaN(extreme)) return double.NaN;
			return anchorPx + 0.5 * (extreme - anchorPx);
		}

		/// <summary>Anchor expiry: older than maxAgeSessions completed sessions.</summary>
		public static bool AnchorExpired(int ageSessions, int maxAgeSessions) { return ageSessions > maxAgeSessions; }
	}
}
#if !AV02_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _AV_02_ImpulseOriginAVWAP : _VolumeProfileFuturesBase
	{
		// Spec 04 §8.1: nested typed enums; ESingleLotMode, ESizingMode and EAddStopMode are reused from shared top-level types.
		public enum ESide { Both, LongOnly, ShortOnly }
		public enum ETargetMode { ImpulseHigh, Trail }
		public enum EAddMode { None, OnNewPullback }
		public enum ETradesPerDay { OnePerInstrument, OnePerSide, Unlimited }
		public enum EControlArm { None, RandomEntry, ShiftLevels, DelayEntryBars }
		public enum EAcceptancePolicy { CatalogueDefault, BigWinnerTrend }

		private const string ID = "AV-02";
		private const string RulesVersion = "spec04-rev1.8";
		private const string SizeZeroReason = "size 0 (sizer)";
		private const int SignalMinutes = 15;
		private const int FractalStrength15m = 3;     // Cat. §2.1: fractal N = 3 on 15m
		private const double FailSigma = 1.0;         // §4 item 3: close beyond AVWAP -/+ 1 sigma
		private const double AddHoldSigma = 0.25;     // §5 Adds: HL holds above AVWAP + 0.25 sigma

		protected override string PortfolioFamily { get { return "AV"; } }

		// ---- Spec 04 §8.1 & §8.2 Inputs (all percentage inputs are 0-1 fractions) ----
		[Input] public ESide Side { get; set; }
		[Input] public double ImpulseAtrLong { get; set; }
		[Input] public double ImpulseAtrShort { get; set; }
		[Input] public double TouchLowerSigmaLong { get; set; }
		[Input] public double TouchLowerSigmaShort { get; set; }
		[Input] public double TouchUpperSigmaLong { get; set; }
		[Input] public double TouchUpperSigmaShort { get; set; }
		[Input] public ETargetMode TargetMode { get; set; }
		[Input] public double StopSigmaLong { get; set; }
		[Input] public double StopSigmaShort { get; set; }
		[Input] public int TrailOffsetTicksLong { get; set; }
		[Input] public int TrailOffsetTicksShort { get; set; }
		[Input] public EAddMode AddMode { get; set; }
		[Input] public int MaxAdds { get; set; }
		[Input] public int AddContracts { get; set; }
		[Input] public double AddMinRLong { get; set; }
		[Input] public double AddMinRShort { get; set; }
		[Input] public EAddStopMode AddStopMode { get; set; }
		[Input] public ETradesPerDay TradesPerDay { get; set; }
		[Input] public int AnchorMaxAgeSessions { get; set; }
		[Input] public ESingleLotMode SingleLotMode { get; set; }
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

		public _AV_02_ImpulseOriginAVWAP(object _ctx) : base(_ctx)
		{
			Side = ESide.Both;
			ImpulseAtrLong = 3.0; ImpulseAtrShort = 3.0;
			TouchLowerSigmaLong = 0.25; TouchLowerSigmaShort = 0.25;
			TouchUpperSigmaLong = 0.5; TouchUpperSigmaShort = 0.5;
			TargetMode = ETargetMode.ImpulseHigh;
			StopSigmaLong = 1.0; StopSigmaShort = 1.0;
			TrailOffsetTicksLong = 2; TrailOffsetTicksShort = 2;
			AddMode = EAddMode.None;
			MaxAdds = 2;
			AddContracts = 1;
			AddMinRLong = 1.0; AddMinRShort = 1.0;
			AddStopMode = EAddStopMode.RaiseToAddLow;
			TradesPerDay = ETradesPerDay.OnePerInstrument;
			AnchorMaxAgeSessions = 5;
			SingleLotMode = ESingleLotMode.ExitAtT1;
			EntryStartHHMM = 945;
			EntryEndHHMM = 1500;
			FlatHHMM = 1545;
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
		private IOrderPriced m_la1, m_la2, m_sa1, m_sa2;

		// ---- Run state ----
		private bool m_invalid, m_cfgLogged, m_noSignalSeries;
		private int m_sig = 1;             // 15-minute signal stream (Data1 if 15m, else Data2)
		private int m_floorTicks;
		private bool m_floorResolved;      // Ettienne 2026-12-20 (all signals): resolved once per run via optionalCostFloor(1)
		private DateTime m_sigSeen = DateTime.MinValue;
		private bool m_splitZigzag;        // ImpulseAtrShort != ImpulseAtrLong: short anchors from the "zzs" zigzag

		// ---- Signal-bar ring (anchor price, impulse extreme, anchor AVWAP) ----
		private struct SBar { public DateTime t; public double h, l, c, v; public DateTime day; }
		private readonly List<SBar> m_ring = new List<SBar>();
		private const int RingKeep = 6000;  // ~60 Globex sessions of 15m bars

		// ---- Anchors ----
		private readonly Av02Side m_L = new Av02Side(+1);
		private readonly Av02Side m_S = new Av02Side(-1);

		// ---- Daily state ----
		private DateTime m_day = DateTime.MinValue;
		private bool m_rollDay;
		private int m_longFills, m_shortFills;
		private readonly HashSet<string> m_skipLogged = new HashSet<string>();
		private DateTime m_cutoffLogDay = DateTime.MinValue;

		// ---- Open trade ----
		private bool m_inTrade, m_armedEntry;
		private int m_side;
		private Av02Side m_tradeAnchor;
		private readonly Av02Avwap m_tradeAv = new Av02Avwap();   // the open trade's own anchor AVWAP (a newer anchor may replace the side's anchor while in the trade)
		private DateTime m_tradeAvLast = DateTime.MinValue;
		private double m_tradeAnchorPx = double.NaN, m_tradeT1 = double.NaN;
		private bool m_plannedT1Skipped;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR;
		private double m_entryRewardR = double.NaN, m_entryStopPctDailyAtr = double.NaN;
		private int m_tradeQty, m_lastPosAbs;
		private bool m_t1Logged, m_t1Filled, m_t1Skipped;
		private double m_lastStopLogged = double.NaN;

		// ---- Adds ----
		private int m_addCount;
		private bool m_addPending;
		private double m_addTrigger = double.NaN, m_addPivot = double.NaN, m_addStop = double.NaN;
		private DateTime m_addLastPivotTime = DateTime.MinValue;

		protected override void Create()
		{
			base.Create();
			GxOrderPrefix = "AV02"; createGxOrders();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;
			InstrumentConfig.applyCostFloor = true;
			NeedsDaily = true; DailyConfig.atrRestartOnRoll = false;
			m_leStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "AV02LE", EOrderAction.Buy));
			m_seStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "AV02SE", EOrderAction.SellShort));
			m_la1 = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "AV02LA1", EOrderAction.Buy));
			m_la2 = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "AV02LA2", EOrderAction.Buy));
			m_sa1 = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "AV02SA1", EOrderAction.SellShort));
			m_sa2 = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "AV02SA2", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: first in StartCalc, before base.StartCalc
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			NeedsDaily = true; DailyConfig.atrRestartOnRoll = false;
			m_sig = isFifteenMinute(Bars) ? 1 : 2;
			// Anchor zigzag (spec 04 §3): PRICEACTION AtrZigZag, atrMultiple = ImpulseAtrLong, ATR(20), on the 15m signal stream.
			PriceActionConfig.enabled = true;
			PriceActionConfig.dataStream = m_sig;
			PriceActionConfig.pivotMode = EPivotMode.AtrZigZag;
			PriceActionConfig.atrMultiple = ImpulseAtrLong > 0 ? ImpulseAtrLong : 3.0;
			PriceActionConfig.atrLength = 20;
			// M-AVWAP runs on the same stream for its P2 placebo twin (P2 needs dataStream 1) and as a cross-check of the anchor AVWAP.
			AvwapEvents = EAvwapAnchor.Swing;
			AvwapLimits.dataStream = m_sig;
			AvwapLimits.backfillBars = 3000;   // a zigzag low can confirm many bars after its extreme
			AvwapLimits.maxAgeSessions = AnchorMaxAgeSessions >= 1 && AnchorMaxAgeSessions <= 10 ? AnchorMaxAgeSessions : 5;
			AvwapLimits.replaceSameType = true;
			AvwapLimits.placebos = m_sig == 1 ? EAvwapPlacebo.P2 : EAvwapPlacebo.None;
			ExtraPriceAction.Clear();
			// HL / LH trigger: fractal PRICEACTION instances (roles "hl" and "lh"; identical configs share one engine).
			var hl = new PriceActionConfig { enabled = true, role = "hl", dataStream = m_sig, pivotMode = EPivotMode.Fractal, strength = FractalStrength15m, candles = false };
			var lh = new PriceActionConfig { enabled = true, role = "lh", dataStream = m_sig, pivotMode = EPivotMode.Fractal, strength = FractalStrength15m, candles = false };
			ExtraPriceAction.Add(hl); ExtraPriceAction.Add(lh);
			m_splitZigzag = ImpulseAtrShort != ImpulseAtrLong && ImpulseAtrShort > 0;
			if (m_splitZigzag)
				ExtraPriceAction.Add(new PriceActionConfig { enabled = true, role = "zzs", dataStream = m_sig, pivotMode = EPivotMode.AtrZigZag, atrMultiple = ImpulseAtrShort, atrLength = 20, candles = false });
			ControlMode = ControlArm == EControlArm.RandomEntry ? EControlMode.RandomEntry
				: ControlArm == EControlArm.ShiftLevels ? EControlMode.ShiftLevels
				: ControlArm == EControlArm.DelayEntryBars ? EControlMode.DelayEntryBars
				: EControlMode.None;
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);
			base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve once at startup so a symbol with no cost row logs its one Warning here
			List<string> bad = _Av02Rules.Validate(
				ImpulseAtrLong, ImpulseAtrShort, TouchLowerSigmaLong, TouchLowerSigmaShort, TouchUpperSigmaLong, TouchUpperSigmaShort,
				StopSigmaLong, StopSigmaShort, TrailOffsetTicksLong, TrailOffsetTicksShort,
				MaxAdds, AddContracts, AddMinRLong, AddMinRShort, AnchorMaxAgeSessions,
				EntryStartHHMM, EntryEndHHMM, FlatHHMM, NewsExitMinutes, RiskPct,
				MaxSingleTradeNetProfitPct, OutlierRemovalPct, NoEntryMinutesBeforeFlat);
			if (!Enum.IsDefined(typeof(ESide), Side)) bad.Add("Side is not a defined ESide");
			if (!Enum.IsDefined(typeof(ETargetMode), TargetMode)) bad.Add("TargetMode is not a defined ETargetMode");
			if (!Enum.IsDefined(typeof(EAddMode), AddMode)) bad.Add("AddMode is not a defined EAddMode");
			if (!Enum.IsDefined(typeof(EAddStopMode), AddStopMode)) bad.Add("AddStopMode is not a defined EAddStopMode");
			if (!Enum.IsDefined(typeof(ETradesPerDay), TradesPerDay)) bad.Add("TradesPerDay is not a defined ETradesPerDay");
			if (!Enum.IsDefined(typeof(ESingleLotMode), SingleLotMode)) bad.Add("SingleLotMode is not a defined ESingleLotMode");
			if (!Enum.IsDefined(typeof(EControlArm), ControlArm)) bad.Add("ControlArm is not a defined EControlArm");
			if (!Enum.IsDefined(typeof(EAcceptancePolicy), AcceptancePolicy)) bad.Add("AcceptancePolicy is not a defined EAcceptancePolicy");
			if (m_sig == 2)
			{
				IInstrument d2 = null;
				try { d2 = IsExist(2) ? BarsOfData(2) : null; } catch (Exception) { d2 = null; }
				if (!isFifteenMinute(d2))
				{
					m_noSignalSeries = true;
					if (traceOn(ETraceLevel.Warning)) trace(ETraceLevel.Warning, ID + " Warning: no 15-minute signal series (Data1 is not 15-minute and Data2 is missing or not 15-minute; spec 04 section 2): no trades");
				}
			}
			if (bad.Count > 0)
			{
				m_invalid = true;
				if (traceOn(ETraceLevel.Error)) trace(ETraceLevel.Error, ID + " Error: invalid inputs — " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_invalid = false; m_cfgLogged = false;
			m_floorTicks = 0; m_floorResolved = false;
			m_sigSeen = DateTime.MinValue;
			m_ring.Clear();
			m_L.Clear(); m_S.Clear();
			m_day = DateTime.MinValue; m_cutoffLogDay = DateTime.MinValue;
			m_rollDay = false; m_longFills = 0; m_shortFills = 0;
			m_skipLogged.Clear();
			resetTrade();
		}

		private void resetTrade()
		{
			m_inTrade = false; m_armedEntry = false; m_side = 0; m_tradeAnchor = null;
			m_tradeAnchorPx = double.NaN; m_tradeT1 = double.NaN; m_plannedT1Skipped = false;
			m_fill = 0; m_mfe = 0; m_mae = 0; m_netAtEntry = 0; m_oneR = 0;
			m_tradeQty = 0; m_lastPosAbs = 0;
			m_t1Logged = false; m_t1Filled = false; m_t1Skipped = false;
			m_lastStopLogged = double.NaN;
			m_addCount = 0; m_addPending = false; m_addTrigger = double.NaN; m_addPivot = double.NaN; m_addStop = double.NaN;
			m_addLastPivotTime = DateTime.MinValue;
			GxInvalidate = false; GxTrailLow = double.NaN; GxTrailHigh = double.NaN;
		}

		private static bool isFifteenMinute(IInstrument b)
		{
			try { return b != null && b.Info.Resolution.Type == EResolution.Minute && b.Info.Resolution.Size == SignalMinutes; }
			catch (Exception) { return false; }
		}

		private IInstrument Sig { get { return m_sig == 1 ? Bars : BarsOfData(2); } }

		/// <summary>True once per new closed 15m signal bar; appends it to the ring.</summary>
		private bool takeSignal()
		{
			IInstrument s;
			if (m_sig == 1) s = Bars;
			else
			{
				if (!IsExist(2)) { logMissingData("Data2"); return false; }
				s = BarsOfData(2);
				if (s.Status != EBarState.Close) return false;
			}
			if (s.CurrentBar < 1) return false;
			DateTime t = s.Time[0];
			if (t == m_sigSeen) return false;
			m_sigSeen = t;
			m_ring.Add(new SBar { t = t, h = s.High[0], l = s.Low[0], c = s.Close[0], v = s.Volume[0], day = GlobexDate(t) });
			if (m_ring.Count > RingKeep) m_ring.RemoveRange(0, m_ring.Count - RingKeep);
			return true;
		}

		private int ringIndexAt(DateTime t)
		{
			for (int i = m_ring.Count - 1; i >= 0; i--) { if (m_ring[i].t == t) return i; if (m_ring[i].t < t) return -1; }
			return -1;
		}

		private double dailyAtr20()
		{
			try { _DailyContext d = DailyContext; return d != null ? d.Atr20d : double.NaN; }
			catch (Exception) { return double.NaN; }
		}

		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();

			DateTime day = GlobexDate(Bars.Time[0]);
			if (day != m_day) newDay(day);

			double tick = orderTick();   // rev 1.4 §4.14.2 item 1: order prices use MinMove / PriceScale
			bool sig = !m_noSignalSeries && takeSignal();
			if (sig) updateSignalBar(tick);

			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos, tick);
			if (pos != 0) manage(sig, pos, tick);

			GxMinutesToNews = minutesToNews();
			exitBar();

			if (pos != 0)
			{
				afterExitBar(pos);
				if (AddMode == EAddMode.OnNewPullback) manageAdds(sig, pos, tick);
				return;
			}
			if (m_inTrade) onFlat();
			// Fill-bar stop: the resting entry filled and hit its protective stop on the same bar.
			if (m_armedEntry && !GxArmed) { m_armedEntry = false; m_L.Disarm(); m_S.Disarm(); }

			if (m_invalid || m_noSignalSeries || m_rollDay) { disarmAll(); return; }
			if (rollOn(1))
			{
				skip("roll-window", "Data1 is on a roll: no entry today");
				m_rollDay = true;
				disarmAll();
				return;
			}
			evaluateEntries(sig, tick);
		}

		private void newDay(DateTime day)
		{
			m_day = day; m_rollDay = false; m_longFills = 0; m_shortFills = 0;
			m_skipLogged.Clear();
			coverageWarn(day);
			if (IsRollWindow(day) || rollOn(1))
			{
				m_rollDay = true;
				skip("roll-window", "Globex day " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " is a roll-window day");
			}
		}

		// ---- Anchors, impulse extreme, first pullback and failure (closed 15m signal bars) ----

		private void updateSignalBar(double tick)
		{
			IInstrument s = Sig;
			DateTime t = s.Time[0];
			_PriceActionEngine zzL = PriceActionEngine;
			_PriceActionEngine zzS = m_splitZigzag ? PriceActionFor(m_sig, "zzs") : zzL;
			if (zzL != null && zzL.NewPivotLow) { _Pivot p = zzL.LastLow(0); if (p != null) newAnchor(m_L, p, t); }
			if (zzS != null && zzS.NewPivotHigh) { _Pivot p = zzS.LastHigh(0); if (p != null) newAnchor(m_S, p, t); }
			stepAnchor(m_L, s, t);
			stepAnchor(m_S, s, t);
		}

		private void newAnchor(Av02Side a, _Pivot p, DateTime confirmTime)
		{
			long key = p.extremeTime.Ticks;
			if (a.Has && a.Key == key) return;
			int i = ringIndexAt(p.extremeTime);
			if (i < 0)
			{
				if (traceOn(ETraceLevel.Warning)) trace(ETraceLevel.Warning, ID + " Warning: anchor extreme bar " + p.extremeTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " is older than the kept 15m bars; anchor ignored");
				return;
			}
			if (a.Pending && StrategyInfo.MarketPosition == 0) a.Disarm();
			a.Clear();
			a.Has = true; a.Key = key;
			a.AnchorTime = p.extremeTime; a.UsableFrom = confirmTime;
			a.AnchorPx = a.Side > 0 ? m_ring[i].l : m_ring[i].h;
			a.AnchorDay = m_ring[i].day;
			a.Extreme = a.Side > 0 ? m_ring[i].h : m_ring[i].l;
			for (int k = i; k < m_ring.Count; k++)
			{
				SBar b = m_ring[k];
				a.Av.Add(b.h, b.l, b.c, b.v);
				if (a.Side > 0) { if (b.h > a.Extreme) a.Extreme = b.h; } else { if (b.l < a.Extreme) a.Extreme = b.l; }
			}
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " ANCHOR tag(AV:" + (a.Side > 0 ? "SwingLow" : "SwingHigh") + ":" + a.AnchorTime.ToString("yyyyMMddHHmm", CultureInfo.InvariantCulture)
					+ ") side(" + a.Side + ") " + (a.Side > 0 ? "low(" : "high(") + _Av02Rules.Num(a.AnchorPx) + ") extremeTime(" + a.AnchorTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
					+ ") usable(" + a.UsableFrom.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ") avwap(" + _Av02Rules.Num(a.Av.Value) + ") sigma(" + _Av02Rules.Num(a.Av.Sigma) + ")");
		}

		private int ageSessions(Av02Side a)
		{
			int n = 0; DateTime prev = DateTime.MinValue;
			for (int i = 0; i < m_ring.Count; i++)
			{
				if (m_ring[i].t < a.AnchorTime) continue;
				if (m_ring[i].day != prev) { if (prev != DateTime.MinValue) n++; prev = m_ring[i].day; }
			}
			return n;
		}

		private void stepAnchor(Av02Side a, IInstrument s, DateTime t)
		{
			if (!a.Has) return;
			if (t > a.UsableFrom && m_ring.Count > 0)
			{
				SBar b = m_ring[m_ring.Count - 1];
				a.Av.Add(b.h, b.l, b.c, b.v);
			}
			if (rollOn(m_sig)) { if (a.Pending) a.Disarm(); a.Has = false; return; }   // a roll invalidates all anchors (M-AVWAP)
			if (_Av02Rules.AnchorExpired(ageSessions(a), AnchorMaxAgeSessions))
			{
				if (a.Pending) { skip("no-anchor", "side(" + a.Side + ") anchor expired after " + AnchorMaxAgeSessions + " sessions"); a.Disarm(); }
				a.Has = false;
				return;
			}
			if (t <= a.UsableFrom || a.Failed || a.Traded) return;
			double hi = s.High[0], lo = s.Low[0], cl = s.Close[0];
			if (!a.Pullback)
			{
				if (a.Side > 0) { if (hi > a.Extreme) a.Extreme = hi; } else { if (lo < a.Extreme) a.Extreme = lo; }
			}
			// Failure before a trigger: any low below the anchor low (short: high above the anchor high), at any time after confirmation;
			// a close beyond AVWAP -/+ 1 sigma once the pullback has started.
			string why = _Av02Rules.FailReason(a.Side, cl, hi, lo, a.Av.Value, a.Av.Sigma, a.AnchorPx);
			if (why.Length > 0 && (a.Pullback || why == "below-anchor" || why == "above-anchor"))
			{
				a.Failed = true; a.FailReason = why;
				if (journalOn())
					trace(ETraceLevel.Journal, ID + " FAIL side(" + a.Side + ") reason(" + why + ") close(" + _Av02Rules.Num(cl) + ") low(" + _Av02Rules.Num(lo)
						+ ") high(" + _Av02Rules.Num(hi) + ") avwap(" + _Av02Rules.Num(a.Av.Value) + ") sigma(" + _Av02Rules.Num(a.Av.Sigma) + ") anchor(" + _Av02Rules.Num(a.AnchorPx) + ")");
				if (a.Pending) { skip("pullback-failed", "side(" + a.Side + ") reason(" + why + ") pending trigger cancelled"); a.Disarm(); }
				return;
			}
			if (!a.Pullback)
			{
				double lower = a.Side > 0 ? TouchLowerSigmaLong : TouchLowerSigmaShort;
				double upper = a.Side > 0 ? TouchUpperSigmaLong : TouchUpperSigmaShort;
				if (_Av02Rules.InTouchZone(a.Side, hi, lo, a.Av.Value, a.Av.Sigma, lower, upper))
				{
					a.Pullback = true; a.PullbackTime = t;
					if (journalOn())
						trace(ETraceLevel.Journal, ID + " PULLBACK side(" + a.Side + ") t(" + t.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ") " + (a.Side > 0 ? "low(" + _Av02Rules.Num(lo) : "high(" + _Av02Rules.Num(hi))
							+ ") avwap(" + _Av02Rules.Num(a.Av.Value) + ") sigma(" + _Av02Rules.Num(a.Av.Sigma) + ") impulseExtreme(" + _Av02Rules.Num(a.Extreme) + ")");
				}
			}
		}

		// ---- Trigger, gates, sizing and resting entry orders ----

		private void evaluateEntries(bool sig, double tick)
		{
			if (sig)
			{
				tryTrigger(m_L, tick);
				// SHORT SIDE UNCONFIRMED — testing must confirm short-side trades (Prog §7.9 item 11)
				tryTrigger(m_S, tick);
			}
			sendPending(m_L, tick);
			sendPending(m_S, tick);
		}

		private void tryTrigger(Av02Side a, double tick)
		{
			if (!a.Has || !a.Pullback || a.Failed || a.Traded || a.Pending) return;
			IInstrument s = Sig;
			if (a.DelayLeft > 0)   // ControlArm = DelayEntryBars: arm the delayed trigger N signal bars after the HL / LH
			{
				a.DelayLeft--;
				if (a.DelayLeft > 0) return;
				a.DelayLeft = -1;
				armTrigger(a, _Av02Rules.TriggerPrice(a.Side, s.High[0], s.Low[0], tick), a.DelayPivot, tick);
				return;
			}
			if (ControlMode == EControlMode.RandomEntry)
			{
				if (!controlRandomEntry()) return;
				armTrigger(a, _Av02Rules.TriggerPrice(a.Side, s.High[0], s.Low[0], tick), a.Side > 0 ? s.Low[0] : s.High[0], tick);
				return;
			}
			_PriceActionEngine pa = PriceActionFor(m_sig, a.Side > 0 ? "hl" : "lh");
			if (pa == null || !pa.IsWarm) return;
			_Pivot pv = a.Side > 0 ? (pa.NewPivotLow ? pa.LastLow(0) : null) : (pa.NewPivotHigh ? pa.LastHigh(0) : null);
			if (pv == null || pv.confirmTime != s.Time[0]) return;
			if (pv.extremeTime < a.PullbackTime) return;   // the HL / LH belongs to this pullback
			EAv02PivotLabel lbl = pv.label == EPivotLabel.HL ? EAv02PivotLabel.HL : pv.label == EPivotLabel.LH ? EAv02PivotLabel.LH : EAv02PivotLabel.Other;
			if (!_Av02Rules.TriggerPivotMatches(a.Side, pv.isHigh, lbl, pv.price, a.AnchorPx)) return;
			if (ControlMode == EControlMode.DelayEntryBars && controlAdjustDelayBars() > 0)
			{
				a.DelayLeft = controlAdjustDelayBars(); a.DelayPivot = pv.price;
				return;
			}
			armTrigger(a, _Av02Rules.TriggerPrice(a.Side, s.High[0], s.Low[0], tick), pv.price, tick);
		}

		private void armTrigger(Av02Side a, double trigger, double pivotPrice, double tick)
		{
			if (ControlMode == EControlMode.ShiftLevels) { trigger = controlAdjustLevel(trigger); pivotPrice = controlAdjustLevel(pivotPrice); }
			trigger = roundPx(EPriceRole.StopEntry, a.Side > 0, trigger);   // GX spec rev 1.4 §4.14.4 step 1: the stop entry the harder way (after any ShiftLevels control)
			double avwap = a.Av.Value, sigma = a.Av.Sigma;
			double stopSig = a.Side > 0 ? StopSigmaLong : StopSigmaShort;
			double structural = roundPx(EPriceRole.Stop, a.Side > 0, _Av02Rules.StructuralStop(a.Side, avwap, sigma, stopSig, pivotPrice, tick));   // GX spec rev 1.4 §4.14.4 step 2: the structural stop away from the entry
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, a.Side > 0, _Av02Rules.Widen(a.Side, trigger, structural, m_floorTicks * tick));   // GX spec rev 1.4 §4.14.4 step 3: the widened stop re-rounded
			if (!_Av02Rules.StopOk(a.Side, trigger, structural, tick) || !_Av02Rules.StopOk(a.Side, trigger, widened, tick))   // GX spec rev 1.4 §4.14.4 step 4: StopOk on the rounded structural and the rounded widened stop before proposeSize
			{
				skip("invalid-stop", "side(" + a.Side + ") trigger(" + _Av02Rules.Num(trigger) + ") structuralStop(" + _Av02Rules.Num(structural) + ") stop(" + _Av02Rules.Num(widened) + ") not at least 1 tick beyond the trigger"  + ((!(double.IsNaN(widened) || double.IsInfinity(widened)) && a.Side * (trigger - widened) > 0) ? " risk$/ct(" + _Av02Rules.Num(Math.Abs(trigger - widened) * bpv()) + ")" : (!(double.IsNaN(structural) || double.IsInfinity(structural)) && a.Side * (trigger - structural) > 0) ? " risk$/ct(" + _Av02Rules.Num(Math.Abs(trigger - structural) * bpv()) + ")" : (double.IsNaN(widened) || double.IsInfinity(widened)) && (double.IsNaN(structural) || double.IsInfinity(structural)) ? " risk$/ct(n/a: no stop)" : " risk$/ct(n/a: stop on the wrong side of the entry)"));
				a.Failed = true; a.FailReason = "invalid-stop";
				return;
			}
			a.Trigger = trigger; a.PivotPx = pivotPrice; a.Structural = structural; a.Widened = widened;
			a.T1 = TargetMode == ETargetMode.ImpulseHigh ? roundPx(EPriceRole.Target, a.Side > 0, a.Extreme) : double.NaN;   // GX spec rev 1.4 §4.14.4 step 5: the target away from the entry
			a.Pending = true; a.Sized = false; a.Qty = 0;
			logSignal("AV02", a.Side, trigger, widened, signalContext(a), true);
		}

		private void sendPending(Av02Side a, double tick)
		{
			if (!a.Pending) return;
			if ((Side == ESide.LongOnly && a.Side < 0) || (Side == ESide.ShortOnly && a.Side > 0))
			{
				skip("side-off", "Side(" + Side + ") side(" + a.Side + ")");
				logSignal("AV02", a.Side, a.Trigger, a.Widened, signalContext(a), false);
				a.Disarm(); a.Traded = true;
				return;
			}
			if (_Av02Rules.DailyLimitReached(tradesPerDay(), a.Side, m_longFills, m_shortFills))
			{
				skip("daily-limit", "side(" + a.Side + ") TradesPerDay(" + TradesPerDay + ") longFills(" + m_longFills + ") shortFills(" + m_shortFills + ")");
				a.Disarm();
				return;
			}
			IInstrument s = Sig;
			TimeSpan et = ToEastern(s.Time[0]).TimeOfDay;
			if (!isRthBar(s.Time[0]) || !_Av02Rules.InEntryWindow((int)et.TotalMinutes, EntryStartHHMM, EntryEndHHMM))
			{
				if ((int)et.TotalMinutes > _Av02Rules.Minutes(EntryEndHHMM) && isRthBar(s.Time[0]))
					skip("after-cutoff", "side(" + a.Side + ") time(" + et.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + ") EntryEndHHMM(" + EntryEndHHMM + ")");
				if (GxArmed && StrategyInfo.MarketPosition == 0 && m_armedSide == a.Side) { exitDisarm(); m_armedEntry = false; }
				return;   // the trigger stays pending; it is sent again inside the window while the pullback is alive
			}
			if (newsWindow())
			{
				skip("news-window", "side(" + a.Side + ") minutesTo(" + _Av02Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + ")");
				a.Disarm(); a.Traded = true;
				return;
			}
			if (EventBlackout)
			{
				skip("event-blackout", "side(" + a.Side + ") tier-1 blackout active");
				if (GxArmed && StrategyInfo.MarketPosition == 0 && m_armedSide == a.Side) { exitDisarm(); m_armedEntry = false; }
				return;
			}
			if (entryCutoff()) return;

			// Other side already armed on this bar: one open position at a time, first side in evaluation order (long) keeps the plan.
			if (m_armedEntry && m_armedSide != a.Side && GxArmed) return;

			int q = proposeSize(a.Side, a.Trigger, a.Structural, a.Widened);
			if (q < 1)
			{
				double riskPer = Math.Abs(a.Trigger - a.Widened) * bpv();
				skip("risk-budget", SizeZeroReason + " side(" + a.Side + ") entry(" + _Av02Rules.Num(a.Trigger) + ") stop(" + _Av02Rules.Num(a.Widened)
					+ ") riskPerContract$(" + _Av02Rules.Num(riskPer) + ") riskBudget$(" + _Av02Rules.Num(equityNow() * RiskPct) + ") RiskPct(" + _Av02Rules.Num(RiskPct) + ")");
				a.Disarm(); a.Traded = true;
				return;
			}
			if (!a.Sized || q != a.Qty || !GxArmed || m_armedSide != a.Side)
			{
				a.Qty = q; a.Sized = true;
				configureGx(a.Side, a.Trigger, a.T1, q, out m_plannedT1Skipped);
				ExitMarket mkt = new ExitMarket();
				mkt.Tick = tick;
				mkt.Bpv = bpv();
				mkt.EntryStop = a.Widened; mkt.SignalLow = s.Low[0]; mkt.SignalHigh = s.High[0];
				mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes();
				exitPlan(a.Side > 0, a.Trigger, a.Structural, q, mkt, a.Side > 0 ? "AV02LE" : "AV02SE");
				m_armedEntry = true; m_armedSide = a.Side;
				double dAtr = dailyAtr20();
				m_entryStopPctDailyAtr = (dAtr > 0 && !double.IsNaN(dAtr)) ? Math.Abs(a.Trigger - a.Widened) / dAtr : double.NaN;
				m_entryRewardR = _Av02Rules.RewardToRisk(a.Side, a.Trigger, a.Widened, a.T1);
			}
			if (a.Side > 0) { if (hostGate(true)) m_leStp.Send(a.Trigger, q); }
			else { if (hostGate(false)) m_seStp.Send(a.Trigger, q); }
		}

		private int m_armedSide;

		private EAv02TradesPerDay tradesPerDay()
		{
			return TradesPerDay == ETradesPerDay.OnePerSide ? EAv02TradesPerDay.OnePerSide
				: TradesPerDay == ETradesPerDay.Unlimited ? EAv02TradesPerDay.Unlimited
				: EAv02TradesPerDay.OnePerInstrument;
		}

		private void disarmAll()
		{
			m_L.Disarm(); m_S.Disarm();
			if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
			m_armedEntry = false;
		}

		private void configureGx(int side, double entry, double t1, int q, out bool plannedT1Skipped)
		{
			plannedT1Skipped = false;
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.BreakEvenOffsetTicks = 0;
			GxConfig.AddStopMode = AddStopMode;
			if (TargetMode == ETargetMode.ImpulseHigh)
			{
				if (_Av02Rules.IsT1Passed(side, entry, t1))
				{
					// Prog §7.2a: T1 already passed at the planned entry -> skip T1, trail the whole position
					plannedT1Skipped = true;
					GxConfig.TargetMode = PowerLanguage.Function.ETargetMode.None;
					GxConfig.T1Value = 0;
					GxConfig.FinalTargetValue = 0;
					GxConfig.TrailMode = ETrailMode.BarExtreme;
					GxConfig.TrailStart = ETrailStart.Immediately;
				}
				else
				{
					GxConfig.TargetMode = PowerLanguage.Function.ETargetMode.ScaleOutThenRunner;
					GxConfig.T1Mode = ET1Mode.Trigger;
					GxConfig.T1Unit = ETriggerUnit.Points;
					GxConfig.T1Value = Math.Abs(t1 - entry);
					GxConfig.T1ScalePct = 0.5;
					GxConfig.FinalTargetUnit = ETriggerUnit.Points;
					GxConfig.FinalTargetValue = 0;
					GxConfig.SingleLotMode = SingleLotMode;
					GxConfig.TrailMode = ETrailMode.BarExtreme;
					GxConfig.TrailStart = q == 1 && SingleLotMode == ESingleLotMode.RunnerOnly ? ETrailStart.Immediately : ETrailStart.AfterT1;
				}
			}
			else // TargetMode == Trail: no fixed target; the EX-04 trail activates at +1 R (GX close-based AtTrigger)
			{
				GxConfig.TargetMode = PowerLanguage.Function.ETargetMode.None;
				GxConfig.T1Value = 0;
				GxConfig.FinalTargetValue = 0;
				GxConfig.TrailMode = ETrailMode.BarExtreme;
				GxConfig.TrailStart = ETrailStart.AtTrigger;
				GxConfig.TrailStartUnit = ETriggerUnit.RMultiple;
				GxConfig.TrailStartValue = 1.0;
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

		private double bpv()
		{
			try { return Bars.Info.BigPointValue; } catch (Exception) { return 1.0; }
		}

		private Dictionary<string, string> signalContext(Av02Side a)
		{
			var ctx = new Dictionary<string, string>();
			ctx["anchor"] = a.AnchorTime.ToString("yyyyMMddHHmm", CultureInfo.InvariantCulture);
			ctx["anchorPx"] = _Av02Rules.Num(a.AnchorPx);
			ctx["avwap"] = _Av02Rules.Num(a.Av.Value);
			ctx["sigma"] = _Av02Rules.Num(a.Av.Sigma);
			ctx["p2Avwap"] = _Av02Rules.Num(p2Of(a));
			ctx["smaCtrl"] = _Av02Rules.Num(a.Av.Sma);
			ctx["halfRetrace"] = _Av02Rules.Num(_Av02Rules.HalfRetracement(a.AnchorPx, a.Extreme));
			ctx["impulseExtreme"] = _Av02Rules.Num(a.Extreme);
			ctx["pivot"] = _Av02Rules.Num(a.PivotPx);
			ctx["trigger"] = _Av02Rules.Num(a.Trigger);
			ctx["stop"] = _Av02Rules.Num(a.Widened);
			ctx["t1"] = _Av02Rules.Num(a.T1);
			ctx["b"] = _Av02Rules.Num(_Av02Rules.RewardToRisk(a.Side, a.Trigger, a.Widened, a.T1));
			ctx["targetMode"] = TargetMode.ToString();
			return ctx;
		}

		/// <summary>P2 placebo twin from M-AVWAP when it tracks the same anchor (Data1 signal stream only).</summary>
		private double p2Of(Av02Side a)
		{
			try
			{
				var mgr = AvwapManager;
				if (mgr == null) return double.NaN;
				_Avwap m = mgr.Latest(a.Side > 0 ? EAvwapAnchor.SwingLow : EAvwapAnchor.SwingHigh);
				return m != null && m.AnchorTime == a.AnchorTime ? m.P2 : double.NaN;
			}
			catch (Exception) { return double.NaN; }
		}

		private int barMinutes()
		{
			try { if (Bars.Info.Resolution.Type == EResolution.Minute && Bars.Info.Resolution.Size > 0) return (int)Bars.Info.Resolution.Size; }
			catch (Exception) { }
			return m_sig == 1 ? SignalMinutes : 1;
		}

		private double minutesToNews()
		{
			if (NewsExitMinutes <= 0) return double.NaN;
			try { var e = EventCalendar; return e != null ? e.MinutesTo(EEventTier.T1) : double.NaN; }
			catch (Exception) { return double.NaN; }
		}

		private bool newsWindow()
		{
			return _Av02Rules.InNewsExitWindow(minutesToNews(), NewsExitMinutes, barMinutes());
		}

		private double equityNow()
		{
			try { return equityBase(); } catch (Exception) { return double.NaN; }
		}

		/// <summary>Skipped entry / add: one Info line per reason per Globex day (rate-limited), naming the condition.</summary>
		private void skip(string reason, string detail)
		{
			noteSkip(ID + " " + reason);
			if (!m_skipLogged.Add(reason + "|" + detail.Split(' ')[0])) return;
			if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, ID + " Info: SKIP " + reason + ": " + detail);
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

		// ---- Trade management: EX-04 AVWAP trail, AVWAP-loss close, anchor invalidation (§5, §5a) ----

		private void onFill(int pos, double tick)
		{
			m_inTrade = true; m_armedEntry = false;
			m_side = pos > 0 ? +1 : -1;
			m_tradeAnchor = m_side > 0 ? m_L : m_S;
			m_tradeAnchor.Traded = true;   // one trade per anchor
			m_tradeAnchorPx = m_tradeAnchor.AnchorPx;
			m_tradeT1 = m_tradeAnchor.T1;
			m_tradeAnchor.Disarm();
			m_tradeAv.Reset();
			for (int i = 0; i < m_ring.Count; i++)
			{
				if (m_ring[i].t < m_tradeAnchor.AnchorTime) continue;
				m_tradeAv.Add(m_ring[i].h, m_ring[i].l, m_ring[i].c, m_ring[i].v);
				m_tradeAvLast = m_ring[i].t;
			}
			Av02Side other = m_side > 0 ? m_S : m_L;
			if (other.Pending) other.Disarm();
			if (m_side > 0) m_longFills++; else m_shortFills++;
			m_fill = StrategyInfo.AvgEntryPrice;
			m_mfe = 0; m_mae = 0;
			m_netAtEntry = NetProfit;
			m_tradeQty = Math.Abs(pos);
			m_lastPosAbs = Math.Abs(pos);
			m_t1Logged = false; m_t1Filled = false; m_t1Skipped = m_plannedT1Skipped;
			m_lastStopLogged = double.NaN;
			m_addCount = 0; m_addPending = false;
			GxInvalidate = false; GxTrailLow = double.NaN; GxTrailHigh = double.NaN;
			if (TargetMode == ETargetMode.ImpulseHigh && !m_t1Skipped && _Av02Rules.IsT1Passed(m_side, m_fill, m_tradeT1))
				m_t1Skipped = true;   // fill at or beyond T1 (Prog §7.2a)
			if (m_t1Skipped && traceOn(ETraceLevel.Info))
			{
				double past = tick > 0 && !double.IsNaN(m_tradeT1) ? Math.Abs(m_fill - m_tradeT1) / tick : 0;
				trace(ETraceLevel.Info, "AV02 Info: T1-SKIPPED side(" + (m_side > 0 ? "+1" : "-1")
					+ ") fill(" + _Av02Rules.Num(m_fill) + ") t1(" + _Av02Rules.Num(m_tradeT1)
					+ ") past(" + past.ToString("0", CultureInfo.InvariantCulture) + ") qty(" + m_tradeQty
					+ ") action(trail-all)");
			}
		}

		private void manage(bool sig, int pos, double tick)
		{
			double fav = m_side > 0 ? Bars.High[0] - m_fill : m_fill - Bars.Low[0];
			double adv = m_side > 0 ? m_fill - Bars.Low[0] : Bars.High[0] - m_fill;
			if (fav > m_mfe) m_mfe = fav;
			if (adv > m_mae) m_mae = adv;

			int absPos = Math.Abs(pos);
			if (absPos > m_lastPosAbs && m_addPending) onAddFill(absPos - m_lastPosAbs, tick);
			m_lastPosAbs = absPos;

			if (!sig || m_tradeAnchor == null) return;
			updateTradeAv();
			double avwap = m_tradeAv.Value;
			int off = m_side > 0 ? TrailOffsetTicksLong : TrailOffsetTicksShort;
			ExitPosition p = GxPosition;
			bool trailOn = p != null && p.TrailOn;
			if (!double.IsNaN(avwap))
			{
				double hostLvl = _Av02Rules.GxTrailHostLevel(m_side, avwap, off, tick);
				if (m_side > 0) { GxTrailLow = hostLvl; GxTrailHigh = double.PositiveInfinity; }
				else { GxTrailHigh = hostLvl; GxTrailLow = double.NegativeInfinity; }
			}
			else
			{
				if (m_side > 0) GxTrailLow = double.NegativeInfinity; else GxTrailHigh = double.PositiveInfinity;
			}
			double cl = Sig.Close[0];
			if (trailOn)
			{
				if (_Av02Rules.AvwapLossClose(m_side, cl, avwap, off, tick))
				{
					GxInvalidate = true;
					if (journalOn()) trace(ETraceLevel.Journal, ID + " AVWAP-LOSS side(" + m_side + ") close(" + _Av02Rules.Num(cl) + ") avwap(" + _Av02Rules.Num(avwap) + ") offsetTicks(" + off + ")");
				}
			}
			else if (!double.IsNaN(m_tradeAnchorPx) && _Av02Rules.AnchorInvalidClose(m_side, cl, m_tradeAnchorPx))
			{
				GxInvalidate = true;
				if (journalOn()) trace(ETraceLevel.Journal, ID + " INVALIDATION side(" + m_side + ") reason(anchor) close(" + _Av02Rules.Num(cl) + ") anchor(" + _Av02Rules.Num(m_tradeAnchorPx) + ")");
			}
		}

		/// <summary>Append signal bars newer than the last one folded into the trade's anchor AVWAP.</summary>
		private void updateTradeAv()
		{
			for (int i = 0; i < m_ring.Count; i++)
			{
				if (m_ring[i].t <= m_tradeAvLast) continue;
				m_tradeAv.Add(m_ring[i].h, m_ring[i].l, m_ring[i].c, m_ring[i].v);
				m_tradeAvLast = m_ring[i].t;
			}
		}

		private void onAddFill(int addedQty, double tick)
		{
			m_addPending = false;
			m_addCount++;
			m_fill = StrategyInfo.AvgEntryPrice;
			ExitPosition p = GxPosition;
			if (p != null)
			{
				double bpv = this.bpv();
				// Same old-segment R close as _GenericExit.OnAdd / OpenPnl (before lots, quantity, stop or SegmentOneR change).
				double openPnl = 0;
				for (int i = 0; i < p.Lots.Count; i++) { ExitLot lot = p.Lots[i]; openPnl += (p.Long ? Bars.Close[0] - lot.Fill : lot.Fill - Bars.Close[0]) * bpv * lot.Qty; }
				double segOpen = p.SegmentRealized + openPnl;
				if (p.SegmentOneR > 0) p.ClosedSegmentR += segOpen / p.SegmentOneR;
				p.SegmentRealized = 0;
				p.AddCount = m_addCount;
				p.OpenQty = Math.Abs(StrategyInfo.MarketPosition);
				p.SegmentQty = p.OpenQty;
				p.Lots.Add(new ExitLot { Fill = m_addTrigger, Qty = addedQty });
				if (AddStopMode == EAddStopMode.RaiseToAddLow && !double.IsNaN(m_addStop))
				{
					bool through;
					p.Stop = ExitSession.Tighten(p.Long, p.Stop, m_addStop, Bars.Close[0], tick, out through);
					if (through) p.TrailThroughNext = true;
				}
				double segR = Math.Abs(Bars.Close[0] - p.Stop);
				if (segR > 0)
				{
					m_oneR = segR;   // R re-based on each add fill (Prog §7.7)
					p.SegmentOneR = segR * bpv * p.SegmentQty;
					if (p.SegmentOneR > p.PeakRiskDollars) p.PeakRiskDollars = p.SegmentOneR;
				}
			}
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " ADD n(" + m_addCount + ") side(" + m_side + ") qty(" + addedQty
					+ ") px(" + _Av02Rules.Num(m_addTrigger) + ") stop(" + _Av02Rules.Num(p != null ? p.Stop : m_addStop) + ")");
		}

		private void manageAdds(bool sig, int pos, double tick)
		{
			ExitPosition p = GxPosition;
			if (p == null || m_tradeAnchor == null) { m_addPending = false; return; }
			// Adds join the runner: only once T1 filled / was skipped, or in Trail mode once the trail is on.
			if (!(p.T1Filled || p.T1Skipped || m_t1Skipped || (TargetMode == ETargetMode.Trail && p.TrailOn))) { m_addPending = false; return; }
			if (m_addCount >= MaxAdds || EventBlackout || newsWindow() || m_rollDay) { m_addPending = false; return; }
			IInstrument s = Sig;
			TimeSpan et = ToEastern(s.Time[0]).TimeOfDay;
			if (!isRthBar(s.Time[0]) || !_Av02Rules.InEntryWindow((int)et.TotalMinutes, EntryStartHHMM, EntryEndHHMM)) { m_addPending = false; return; }

			if (sig)
			{
				updateTradeAv();
				double avwap = m_tradeAv.Value, sigma = m_tradeAv.Sigma;
				_PriceActionEngine pa = PriceActionFor(m_sig, m_side > 0 ? "hl" : "lh");
				if (pa != null && pa.IsWarm)
				{
					_Pivot pv = m_side > 0 ? (pa.NewPivotLow ? pa.LastLow(0) : null) : (pa.NewPivotHigh ? pa.LastHigh(0) : null);
					if (pv != null && pv.confirmTime == s.Time[0] && s.Time[0] != m_addLastPivotTime)
					{
						bool labelOk = m_side > 0 ? (!pv.isHigh && pv.label == EPivotLabel.HL) : (pv.isHigh && pv.label == EPivotLabel.LH);
						if (labelOk && _Av02Rules.AddPivotHolds(m_side, pv.price, avwap, sigma, AddHoldSigma))
						{
							m_addLastPivotTime = s.Time[0];
							double addMinR = m_side > 0 ? AddMinRLong : AddMinRShort;
							double trig = roundPx(EPriceRole.StopEntry, m_side > 0, _Av02Rules.TriggerPrice(m_side, s.High[0], s.Low[0], tick));   // GX spec rev 1.4 §4.14.4 step 1 (adds too): the add stop entry the harder way and its stop candidate away from it, before the add risk check
							if (!_Av02Rules.AddProfitGateOk(m_side, s.Close[0], StrategyInfo.AvgEntryPrice, addMinR, m_oneR))
							{
								skip("add-profit", "side(" + m_side + ") add(" + (m_addCount + 1) + ") close(" + _Av02Rules.Num(s.Close[0]) + ") avgEntry(" + _Av02Rules.Num(StrategyInfo.AvgEntryPrice) + ") AddMinR(" + _Av02Rules.Num(addMinR) + ") R(" + _Av02Rules.Num(m_oneR) + ")");
								return;
							}
							EAv02AddStopMode asm = AddStopMode == EAddStopMode.KeepCurrent ? EAv02AddStopMode.KeepCurrent : EAv02AddStopMode.RaiseToAddLow;
							double candStop = roundPx(EPriceRole.Stop, m_side > 0, _Av02Rules.AddStopCandidate(m_side, asm, p.Stop, pv.price, tick));
							if (SizingMode == ESizingMode.ThreeCap && !_Av02Rules.AddOpenRiskOk(m_side, Math.Abs(pos), StrategyInfo.AvgEntryPrice, AddContracts, trig, candStop, bpv(), equityNow(), RiskPct))
							{
								skip("add-risk", "side(" + m_side + ") add(" + (m_addCount + 1) + ") risk$ exceeds RiskPct(" + _Av02Rules.Num(RiskPct) + ") x equity(" + _Av02Rules.Num(equityNow()) + ")");
								return;
							}
							m_addTrigger = trig; m_addPivot = pv.price; m_addStop = candStop; m_addPending = true;
							portfolioArmAdd(m_side, trig, candStop, AddContracts, m_addCount + 1, candStop);
						}
					}
				}
			}

			if (!m_addPending) return;
			if (m_side > 0)
			{
				if (m_addCount == 0) { if (hostGate(true)) m_la1.Send(m_addTrigger, AddContracts); }
				else { if (hostGate(true)) m_la2.Send(m_addTrigger, AddContracts); }
			}
			else
			{
				if (m_addCount == 0) { if (hostGate(false)) m_sa1.Send(m_addTrigger, AddContracts); }
				else { if (hostGate(false)) m_sa2.Send(m_addTrigger, AddContracts); }
			}
		}

		private void afterExitBar(int pos)
		{
			ExitPosition p = GxPosition;
			if (p == null) return;
			m_t1Filled = p.T1Filled;
			m_t1Skipped = m_t1Skipped || p.T1Skipped;
			if (m_oneR <= 0 && p.InitialRPrice > 0) m_oneR = p.InitialRPrice;
			if (p.Qty > 0 && m_tradeQty <= 0) m_tradeQty = p.Qty;
			if (!journalOn()) return;
			if (!m_t1Logged && p.T1Filled)
			{
				m_t1Logged = true;
				trace(ETraceLevel.Journal, ID + " T1 side(" + m_side + ") qty(" + p.T1Qty + ") px(" + _Av02Rules.Num(p.T1Level) + ")");
			}
			if (p.TrailOn && !double.IsNaN(m_lastStopLogged) && p.Stop != m_lastStopLogged)
				trace(ETraceLevel.Journal, ID + " TRAIL side(" + m_side + ") stop(" + _Av02Rules.Num(p.Stop) + ") avwap(" + _Av02Rules.Num(m_tradeAv.Value) + ")");
			m_lastStopLogged = p.Stop;
		}

		private void onFlat()
		{
			string reason = GxLastCloseReason ?? "";
			string r = reason == "INVALIDATE" ? "INVALIDATION" : reason;
			if (string.IsNullOrEmpty(r)) r = Environment.ApplicationCode == EApplicationCode.Portfolio ? "MM" : "UNKNOWN";
			double pnl = NetProfit - m_netAtEntry;
			double rDollars = m_oneR * bpv() * Math.Max(1, m_tradeQty);
			double px = lastExitPrice();
			if (r == "NEWS" && journalOn())
				trace(ETraceLevel.Journal, ID + " NEWS-EXIT t(" + Bars.Time[0].ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ") lead(" + NewsExitMinutes + ") pos(" + m_side + ") px(" + _Av02Rules.Num(px) + ")");
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Av02Rules.Num(px)
					+ ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") b(" + _Av02Rules.Num(m_entryRewardR)
					+ ") stopPctDailyAtr(" + _Av02Rules.Num(m_entryStopPctDailyAtr)
					+ ") t1Filled(" + (m_t1Filled ? 1 : 0) + ") t1Skipped(" + (m_t1Skipped ? 1 : 0)
					+ ") adds(" + m_addCount + ")");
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
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") impulseAtr(" + _Av02Rules.Num(ImpulseAtrLong) + "/" + _Av02Rules.Num(ImpulseAtrShort)
				+ ") touchLower(" + _Av02Rules.Num(TouchLowerSigmaLong) + "/" + _Av02Rules.Num(TouchLowerSigmaShort) + ") touchUpper(" + _Av02Rules.Num(TouchUpperSigmaLong) + "/" + _Av02Rules.Num(TouchUpperSigmaShort)
				+ ") targetMode(" + TargetMode + ") stopSigma(" + _Av02Rules.Num(StopSigmaLong) + "/" + _Av02Rules.Num(StopSigmaShort)
				+ ") trailOffset(" + TrailOffsetTicksLong + "/" + TrailOffsetTicksShort + ") singleLot(" + SingleLotMode
				+ ") tradesPerDay(" + TradesPerDay + ") anchorMaxAge(" + AnchorMaxAgeSessions
				+ ") window(" + EntryStartHHMM + "-" + EntryEndHHMM + ") flat(" + FlatHHMM + ")"
				+ ") addMode(" + AddMode + " max " + MaxAdds + " qty " + AddContracts + " minR " + _Av02Rules.Num(AddMinRLong) + "/" + _Av02Rules.Num(AddMinRShort) + " stop " + AddStopMode
				+ ") policy(" + AcceptancePolicy + ") maxTradePct(" + _Av02Rules.Num(MaxSingleTradeNetProfitPct) + ") outlierPct(" + _Av02Rules.Num(OutlierRemovalPct)
				+ ") costFloor(on) floorTicks(" + m_floorTicks + ") roll(" + RollDetection
				+ ") evtCoverage(" + (EventConfig.allowPartialCoverage ? "partial" : "strict")
				+ ") newsExitMin(" + (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off")
				+ ") anchorAvwap(strategy ring from the zigzag extreme bar; M-AVWAP " + (m_sig == 1 ? "P2 shadow" : "no P2 on Data" + m_sig)
				+ ") hlFractal(" + FractalStrength15m + ") holdoutCut(2025-01-01) signal(Data" + m_sig + " 15m)"
				+ " sizing(sizer " + SizingMode + " risk " + _Av02Rules.Num(RiskPct) + " of equity, allocation and ADV caps: see SIZE Info config)"
				+ " control(" + ControlArm + ")");
		}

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
