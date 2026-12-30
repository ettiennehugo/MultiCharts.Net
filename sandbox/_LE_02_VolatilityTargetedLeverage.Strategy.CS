// ## 1. Identity
// Catalogue ID: LE-02
// ID mapping: LE-02 -> _LE_02_VolatilityTargetedLeverage.Strategy.CS (class _LE_02_VolatilityTargetedLeverage).
// Name: LE-02 volatility-targeted leverage
// Header version: 1
// Rules version: catalogue specification under the LE-02 heading, rewritten 2026-11-15.
// Study class: _LE_02_VolatilityTargetedLeverage
// File: sandbox/_LE_02_VolatilityTargetedLeverage.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/trading-idea-catalogue.md, the LE-02 heading and its Analyst 2 specification.
// Taken from the source: the entry, the filters, the stop, the target and the time exit named there.
// Research assumption: ASSUMPTION: ASSUMPTION: the target volatility is 15 percent, the middle of 10, 15 and 20. Realised vol is DailyContext.Hv(20). The capped multiple is min(3, 0.15 / HV20). One contract is held only while that multiple is at least 1, which is HV20 at or below 15 percent, and the prior close is above the 200-session mean. The position is flattened when HV20 rises more than 20 percent above the vol that was current at entry, or when the trend breaks. This is the rebalance band. Size is not cut inside a trade.
//
// ## 3. Hypothesis
// Mechanism: the catalogue entry. This file does not add a claim beyond that entry.
// Link: specs/trading-idea-catalogue.md, the LE-02 heading. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: see CalcBar. Closed bar only.
// Management: one contract when this file trades. Size is never cut to fit the stop.
// Exit: see section 13.
//
// ## 5. Timing
// Signal evaluated: closed bar only, after base.CalcBar.
// Order sent: the order type named in the catalogue (market next bar, stop, or limit).
// Can fill: the next bar, or later for a resting stop or limit. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one, unless the catalogue says a reverse, which this file does not open inside GX.
// Re-entry: one attempt per session unless the catalogue says otherwise.
// Same session after a stop: no new entry that session unless the catalogue says otherwise.
//
// ## 7. Instruments
// Market tag: both
// Typical: the chart instrument. No symbol is hard-coded.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute.
// Data1: the chart. Tests use data through 2024-12-31 only.
// Data2: Not applicable unless CalcBar reads it.
// Further series: Not applicable
// Warmup: the average or profile the rule names.
//
// ## 9. Entry and filters
// All of these must be true: the catalogue trigger and a sizer q of at least 1 when an order is sent.
// Skip when: rollOn on a futures profile idea, the profile or average is not ready, or the sizer returns q 0.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = min(qA, qR, qV) (programme overview §7.8.1), or FixedContracts in the mechanics mode (section 17). Every entry order sends q; GX plans q lots.
// Risk limit: qR keeps q x (1 x the daily ATR20) x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); the rule has no stop, so the ATR20 is a sizing distance only (the A2-69 rule, Ettienne 2026-12-07). q < 1, or no ATR20 yet, skips with a rate-limited line, never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) times orderTick() (MinMove / PriceScale).
//
// ## 11. Orders, execution, and costs
// Entry order: named in Create when this file trades.
// Exit orders: see section 13.
// Fill assumption: next bar for a market order. A stop or limit rests. IOG is off.
// Costs: MultiCharts commission and slippage. This file does not set a fee or a slippage number.
//
// ## 12. Trade management
// While open: exitBar when section 13 says GX, otherwise sendExits.
//
// ## 13. Exits
// Exit orders: a market exit when HV20 leaves the 20 percent band or the prior close falls under the 200-session mean. No stop order. The heading is a sleeve, not a stopped trade.
// Hard stop: none (stop-free sleeve); the ATR20 sizing distance is rounded to the tick and not widened to the cost floor.
// Target: the catalogue target when it is a price known at the signal.
// Time exit: the catalogue clock, taken from the session API when the rule says the session end.
// Invalidation: any extra exit named in the assumption.
//
// ## 14. Regimes
// Suitable: the session the code consults.
// Unsuitable: outside that session, and a roll day when the rule skips rolls.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase
// Engines enabled: set in Create.
// Engine settings enabled: set in code. RollDetection = Table (the CME roll-date table from the Data1 profile, contract years 2000-2035, RollTableFromProfile; Off on a non-futures symbol). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders from a closed bar.
// Repaint: Not applicable.
// Survivorship: Not applicable
// Rolls: RollDetection Table (CME roll-date table) when the base is the futures profile base.
// Data quality: Not yet verified on a chart.
// Other: ASSUMPTION: ASSUMPTION: the target volatility is 15 percent, the middle of 10, 15 and 20. Realised vol is DailyContext.Hv(20). The capped multiple is min(3, 0.15 / HV20). One contract is held only while that multiple is at least 1, which is HV20 at or below 15 percent, and the prior close is above the 200-session mean. The position is flattened when HV20 rises more than 20 percent above the vol that was current at entry, or when the trend breaks. This is the rebalance band. Size is not cut inside a trade.
//
// ## 17. Parameters
// This file declares no strategy [Input] besides the inherited TraceLevel.
// Input: none
// Purpose: Not applicable
// Default: Not applicable
// Units: Not applicable
// Range: Not applicable
// Effect: Not applicable
// Interactions: Not applicable
// Fixed or research-tuned: the catalogue core, not a sweep. The sweep stays in the catalogue.
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview §7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset.
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1.
// Effect: sets the entry size. ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT); a 1-lot q with a scale exit follows SingleLotMode.
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-11-15. No result for this file has been read.
// catalogue-default: judge this file by its catalogue kill, catalogue section 2.3 and the A2 generic kill. The stricter stated rule decides. This header does not change the catalogue.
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
// Uncertainty: no run yet; the ASSUMPTION in section 16; the holdout still sealed.
// No automatic retune. No autonomous live trading. A later parameter change is a new set, written offline.
//
// ## 21. Log diagnostics
// journalArm name: the entry order name when an entry is sent.
// logSignal tag: LE-02
// Skip / flatten lines: the trace strings in this file.
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay.
// Market tag: both
// ASSUMPTION: ASSUMPTION: the target volatility is 15 percent, the middle of 10, 15 and 20. Realised vol is DailyContext.Hv(20). The capped multiple is min(3, 0.15 / HV20). One contract is held only while that multiple is at least 1, which is HV20 at or below 15 percent, and the prior close is above the 200-session mean. The position is flattened when HV20 rises more than 20 percent above the vol that was current at entry, or when the trend breaks. This is the rebalance band. Size is not cut inside a trade.
// IOG is disabled.


using System;
using System.Collections.Generic;
using PowerLanguage.Function;
namespace PowerLanguage.Strategy
{
	[IOGMode(IOGMode.Disabled)]
	public class _LE_02_VolatilityTargetedLeverage : _VolumeProfileFuturesBase
	{
		private IOrderMarket m_le, m_lx;
		private double m_entryHv = double.NaN; private bool m_done; private DateTime m_day = DateTime.MinValue;
		[Input] public EEntryGate Gate { get; set; }
		[Input] public EGxPreset ExitMode { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }
		private readonly RestingEntry m_resting; private double m_restPx; private bool m_restBuy; private int m_restQty = 1;

		public _LE_02_VolatilityTargetedLeverage(object _ctx) : base(_ctx) { m_resting = new RestingEntry(this); Gate = EEntryGate.Off; ExitMode = EGxPreset.Off; SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault; }
		protected override void Create() { base.Create(); RollDetection = ERollDetection.Table; RollTableFromProfile = true; m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "LE02LE", EOrderAction.Buy)); m_lx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "LE02LX", EOrderAction.Sell, OrderExit.FromAll)); }
		protected override void StartCalc() {
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			entryGateNeeds(Gate, false);   // before base.StartCalc: the gate input decides which engines start (T-SR1 SR-3 home)

		if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
 NeedsDaily = true; DailyConfig.hvLengths = new[] { 20 }; DailyConfig.smaLength = 200; DailyConfig.atrRestartOnRoll = false;   /* T-SR2: the sizing ATR20 carries over the roll, as A2-69 (owner 2026-11-16, PR #46) */ DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc(); }
		protected override void CalcBar()
		{
			base.CalcBar(); if (Bars.Status != EBarState.Close) return;
			if (sandboxBook()) return;
			DateTime day = GlobexDate(Bars.Time[0]); if (day != m_day) { m_day = day; m_done = false; m_resting.Filled = false; m_resting.On = false; }
			double hv = DailyContext.Hv(20);
			double multiple = hv > 0 ? Math.Min(3.0, 0.15 / hv) : 0;
			bool trend = Session.priorRthClose > DailyContext.Sma200 && DailyContext.Sma200 > 0;
			int pos = StrategyInfo.MarketPosition;
			if (pos > 0)
			{
				bool band = hv > m_entryHv * 1.20;
				if (!trend || band || multiple < 1) { m_lx.Send(); m_entryHv = double.NaN; }
				return;
			}
			if (m_done || !IsRth() || !trend || multiple < 1) return;
			if (sessionClock(Bars.Time[0]) > m_rthStart.Add(TimeSpan.FromMinutes(1))) return;
			if (!sizedAtr(1)) return;
			m_entryHv = hv; { if (hostGate(true)) m_le.Send(m_q); }
		}

		/// <summary>GX spec rev 1.4 §4.14.4 steps 2-4: the structural stop rounded away from the entry (Stop role, orderTick()), widened to the cost floor and
		/// re-rounded, then stopsOk on both. A failing plan returns NaN, which sized() never sizes.</summary>
		private double widen(bool buy, double entry, double stop)
		{
			int ticks = optionalCostFloor(1);   // T-C2/T-C3: M-INSTR cost floor; Ettienne 2026-12-20 (all signals): no cost row = one Warning, floor 0, stop unchanged; any other unknown floor: Error + throw unknown-field:cost (no 1-tick fallback)
			double tick = orderTick();
			double structural = roundPx(EPriceRole.Stop, buy, stop);   // step 2
			double floor = ticks * tick, widened = structural;
			if (buy && entry - structural < floor) widened = entry - floor;
			if (!buy && structural - entry < floor) widened = entry + floor;
			widened = roundPx(EPriceRole.Stop, buy, widened);   // step 3: the widened stop re-rounded
			return stopsOk(buy, entry, structural, widened) ? widened : double.NaN;   // step 4
		}
		// GX spec rev 1.4 §4.14.4 step 2: the rounded structural stop of the last plan; sized() passes it to proposeSize with the rounded widened stop.
		private double m_structural = double.NaN;
		/// <summary>GX spec rev 1.4 §4.14.4 step 4: StopOk on the rounded structural stop and the rounded widened stop, before proposeSize. A failure is the
		/// stop-beyond-entry skip (rate-limited Info line with risk$/ct). Records the structural stop for sized().</summary>
		private bool stopsOk(bool buy, double entry, double structural, double widened)
		{
			double tick = orderTick();
			m_structural = structural;
			if (stopOk(buy, entry, structural, tick) && stopOk(buy, entry, widened, tick)) return true;
			double bpvS = double.NaN; try { bpvS = Bars.Info.BigPointValue; } catch (Exception) { }
			string rule = !stopOk(buy, entry, structural, tick) ? "structural" : "widened";   // the check that failed (the structural one is checked first)
			logSkip("stop-beyond-entry", "side(" + (buy ? 1 : -1) + ") entry(" + pxText(entry) + ") structuralStop(" + pxText(structural) + ") widenedStop(" + pxText(widened) + ") tick(" + pxText(tick)
				+ ") rule(StopOk on the rounded " + rule + " stop: at least 1 tick beyond the entry, tolerance 1e-6 x tick) risk$/ct(" + riskCt(buy, entry, widened, bpvS) + ") structuralRisk$/ct(" + riskCt(buy, entry, structural, bpvS) + ")");
			return false;
		}
		/// <summary>GX spec rev 1.4 §4.14.4 step 4: the stop is at least 1 tick beyond the planned entry; tick-relative tolerance 1e-6 x tick, exact on grid prices for any tick size.</summary>
		private static bool stopOk(bool buy, double entry, double stop, double tick)
		{
			if (double.IsNaN(entry) || double.IsNaN(stop)) return false;
			double tol = 1e-6 * tick;
			return buy ? stop <= entry - tick + tol : stop >= entry + tick - tol;
		}
		/// <summary>Skip-log rule (Ettienne): risk$/ct at a rounded stop, or n/a with the reason when it cannot be computed.</summary>
		private static string riskCt(bool buy, double entry, double stop, double bpv)
		{
			if (double.IsNaN(entry) || double.IsInfinity(entry)) return "n/a: no entry price";
			if (double.IsNaN(stop) || double.IsInfinity(stop)) return "n/a: no stop";
			if (!(buy ? entry - stop > 0 : stop - entry > 0)) return "n/a: stop on or across the entry";
			if (!(bpv > 0)) return "n/a: no big point value";
			return pxText(Math.Abs(entry - stop) * bpv);
		}
		private static string pxText(double v) { return v.ToString("0.##########", System.Globalization.CultureInfo.InvariantCulture); }
		private int m_timeStop, m_flatOverride;
		private bool m_atrTrail;
		// #159 / T-SR2: the shared sizer's q for the pending entry (0 = skip; proposeSize writes the rate-limited "size 0 (<cap>)" line).
		private int m_q;
		// #159 / T-SR2: this rule has no stop, so the sizer's qR uses 1 x the daily ATR20 as the stop distance (a sizing distance only; no
		// stop order), the rule Ettienne confirmed for A2-69 on 2026-12-07. No valid ATR20 yet is a logged skip.
		private bool sizedAtr(int side)
		{
			double a = DailyContext != null && DailyContext.Valid ? DailyContext.Atr20d : double.NaN, e = Bars.Close[0];
			if (!(a > 0)) { m_q = 0; logSkip("size 0 (no ATR20)", "no daily ATR20 yet"); return false; }
			double stop = roundPx(EPriceRole.Stop, side > 0, e - side * a);   // GX spec rev 1.4 §4.14.4 step 2: the ATR sizing stop rounded away from the entry
			if (!stopsOk(side > 0, e, stop, stop)) { m_q = 0; return false; }   // step 4: no cost-floor widen here, so the widened stop is the structural one
			m_q = proposeSize(side, e, stop, stop);
			return m_q >= 1;
		}
		private void arm(bool buy, double entry, double stop, double target, string name, int holdDays)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			target = roundPx(EPriceRole.Target, buy, target);   // GX spec rev 1.4 §4.14.4 step 5: the target rounded away from the entry (rev 1.4: a target 1 tick away is kept)
			double tk = orderTick(); bool has = Math.Abs(target - entry) >= tk - 1e-6 * tk;
			GxConfig.TargetMode = has ? ETargetMode.SingleTarget : ETargetMode.None;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			GxConfig.FinalTargetValue = has ? Math.Abs(target - entry) : 0;
			GxConfig.BreakEven = EBreakEven.Off; GxConfig.TrailMode = m_atrTrail ? ETrailMode.Atr : ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.HoldOvernight;   /* owner 2026-11-22: multi-day idea, hold overnight */
			GxConfig.MaxHoldDays = holdDays;
			GxConfig.FlatByHHMM = flatByExchangeHhmm(m_flatOverride);
			GxConfig.TimeStopMinutes = m_timeStop; GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;
			ExitMarket mkt = new ExitMarket(); mkt.Tick = orderTick();
			try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			mkt.EntryStop = stop; mkt.SignalLow = Bars.Low[0]; mkt.SignalHigh = Bars.High[0];
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = 1;
			exitPlan(buy, entry, stop, m_q, mkt, name);
		}

		private bool hostGate(bool buy)
		{
			return entryGateAllows(Gate, buy);   // T-SR1 SR-3: journals allowed / blocked, Warning once per day when not ready, skip log
		}



		private void honorExit() { GxConfig.ApplyPreset(ExitMode); }   // T-SR1 SR-4: R-multiple presets; Off and the level presets change nothing


		private DateTime m_bookDay = DateTime.MinValue;
		private bool sandboxBook()
		{
			DateTime bookDay = tradingDayKey(Bars.Time[0]);   // Analyst MC17 (A2-32/A2-35): one trade per anchor per day, so a fill on an earlier
			if (bookDay != m_bookDay) { m_bookDay = bookDay; m_resting.Filled = false; m_resting.SeenEntries = 0; }   // trading day never blocks today (Rest returned Done forever)
			int anchor = 0;
			bool window = !gxPastFlatCutoff(-1);
			ERestStep step = m_resting.Step(anchor, window);
			if (step == ERestStep.Done) { m_done = true; return true; }
			if (step != ERestStep.Resend) return false;
			if (m_restBuy)
			{
			}
			else
			{
			}
			return true;
		}

	}
}