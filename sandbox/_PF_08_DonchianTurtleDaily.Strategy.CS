// ## 1. Identity
// Catalogue ID: PF-08
// ID mapping: PF-08 -> _PF_08_DonchianTurtleDaily.Strategy.CS (class _PF_08_DonchianTurtleDaily).
// Name: PF-08 Donchian system 2
// Header version: 1
// Rules version: catalogue specification under the PF-08 heading, rewritten 2026-11-15.
// Study class: _PF_08_DonchianTurtleDaily
// File: sandbox/_PF_08_DonchianTurtleDaily.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/trading-idea-catalogue.md, the PF-08 heading and its Analyst 2 specification.
// Taken from the source: the entry, the filters, the stop, the target and the time exit named there.
// Research assumption: ASSUMPTION: the primary cell is system 2, long and short. A buy stop rests at the prior 55 Globex-day high plus one tick, and a sell stop at the prior 55 Globex-day low minus one tick. The long exits at the prior 20-day low minus one tick. The short exits at the prior 20-day high plus one tick. That channel is the stop and is not widened. Size is floor of 1 percent of equity divided by the entry-to-exit distance times BigPointValue. A splice day does not enter. System 1, the EMA arm and the Faith arms are not coded.
//
// ## 3. Hypothesis
// Mechanism: the catalogue entry. This file does not add a claim beyond that entry.
// Link: specs/trading-idea-catalogue.md, the PF-08 heading. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: see CalcBar. Closed bar only.
// Management: one position, long or short. Contracts follow the size formula. No partial, no breakeven, no pyramid.
// Exit: see section 13.
//
// ## 5. Timing
// Signal evaluated: closed bar only, after base.CalcBar.
// Order sent: the order type named in the catalogue (market next bar, stop, or limit).
// Can fill: the next bar, or later for a resting stop or limit. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position. An opposite 55-day break is taken only after this position is flat.
// Re-entry: one attempt per session unless the catalogue says otherwise.
// Same session after a stop: no new entry that session unless the catalogue says otherwise.
//
// ## 7. Instruments
// Market tag: futures-only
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
// Size: the #159 shared sizer q = min(qA, qR, qV) (programme overview §7.8.1), or FixedContracts in the mechanics mode (section 17). qR is the Turtle 1 percent formula: RiskPct of equity over the distance from the entry stop to the 20-day exit stop, times BigPointValue. Zero skips that side.
// Risk limit: qR at the channel distance (RiskPct default 1, not widened to the cost floor); q < 1 skips that side with a rate-limited "size 0 (<cap>)" line.
// Size is never shrunk to fit a stop: the channel distance is the risk. The cost floor does not widen this stop.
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
// Exit orders: sendExits. GX has no Donchian trail. The long stop is the prior 20-day low minus one tick. The short stop is the prior 20-day high plus one tick.
// Hard stop: that channel stop. It is not widened to the instrument cost floor.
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
// Other: ASSUMPTION: the chart has no daily stream, so a completed Globex day is the daily bar. On a roll the stored highs and lows are shifted by the roll bar's open minus the prior completed close, the same offset M-DAILY uses. IOG is off, so the entry stop is sent at a bar close and rests afterwards. An open already through that stop is a market order for the next bar.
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
// logSignal tag: PF-08
// Skip / flatten lines: the trace strings in this file.
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay.
// Market tag: futures-only
// ASSUMPTION: the primary cell is system 2, long and short, with the resting 55-day stop, the 20-day channel exit, the 1 percent size formula (now the sizer's qR), and no 14-tick widen. A splice day does not enter.
// IOG is disabled.


using System;
using System.Collections.Generic;
using PowerLanguage.Function;
namespace PowerLanguage.Strategy
{
	[IOGMode(IOGMode.Disabled)]
	public class _PF_08_DonchianTurtleDaily : _VolumeProfileFuturesBase
	{
		private IOrderPriced m_le, m_se, m_lx, m_sx;
		private IOrderMarket m_leM, m_seM, m_lxM, m_sxM;
		private readonly List<double> m_hi = new List<double>(), m_lo = new List<double>();
		private double m_runHi, m_runLo, m_prevClose, m_lastClose;
		private bool m_seen, m_skipDay;
		private DateTime m_day = DateTime.MinValue;
		[Input] public EEntryGate Gate { get; set; }
		[Input] public EGxPreset ExitMode { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }
		private bool m_done;
		private readonly RestingEntry m_resting; private double m_restPx; private bool m_restBuy; private int m_restQty = 1;

		public _PF_08_DonchianTurtleDaily(object _ctx) : base(_ctx) { m_resting = new RestingEntry(this); Gate = EEntryGate.Off; ExitMode = EGxPreset.Off; SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault; }
		protected override void Create()
		{
			base.Create(); RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			m_le = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "PF08LE", EOrderAction.Buy));
			m_se = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "PF08SE", EOrderAction.SellShort));
			m_leM = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "PF08LG", EOrderAction.Buy));
			m_seM = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "PF08SG", EOrderAction.SellShort));
			m_lx = OrderCreator.Stop(new SOrderParameters(Contracts.Default, "PF08LX", EOrderAction.Sell, OrderExit.FromAll));
			m_sx = OrderCreator.Stop(new SOrderParameters(Contracts.Default, "PF08SX", EOrderAction.BuyToCover, OrderExit.FromAll));
			m_lxM = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "PF08LM", EOrderAction.Sell, OrderExit.FromAll));
			m_sxM = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "PF08SM", EOrderAction.BuyToCover, OrderExit.FromAll));
		}
		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			entryGateNeeds(Gate, false);   // before base.StartCalc: the gate input decides which engines start (T-SR1 SR-3 home)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
		}
		protected override void CalcBar()
		{
			base.CalcBar(); if (Bars.Status != EBarState.Close) return;
			if (sandboxBook()) return;
			DateTime day = GlobexDate(Bars.Time[0]);
			if (day != m_day)
			{
				if (m_seen) { m_hi.Add(m_runHi); m_lo.Add(m_runLo); m_prevClose = m_lastClose; }
				m_day = day; m_seen = false; m_skipDay = false; m_runHi = double.MinValue; m_runLo = double.MaxValue;
			}
			if (rollOn(1) && m_hi.Count > 0 && m_prevClose > 0)
			{
				double offset = Bars.Open[0] - m_prevClose;
				for (int i = 0; i < m_hi.Count; i++) { m_hi[i] += offset; m_lo[i] += offset; }
				m_prevClose += offset;
				if (m_seen) { m_runHi += offset; m_runLo += offset; }
				m_skipDay = true;
			}
			m_seen = true;
			m_runHi = Math.Max(m_runHi, Bars.High[0]);
			m_runLo = Math.Min(m_runLo, Bars.Low[0]);
			m_lastClose = Bars.Close[0];
			int pos = StrategyInfo.MarketPosition;
			double tick = orderTick();
			if (pos != 0 && m_hi.Count < 20) return;
			if (pos > 0)
			{
				double stop = extreme(m_lo, 20, false) - tick;
				if (Bars.Low[0] <= stop) m_lxM.Send();
				else m_lx.Send(stop);
				return;
			}
			if (pos < 0)
			{
				double stop = extreme(m_hi, 20, true) + tick;
				if (Bars.High[0] >= stop) m_sxM.Send();
				else m_sx.Send(stop);
				return;
			}
			if (m_skipDay || m_hi.Count < 55) return;
			double buy = roundPx(EPriceRole.StopEntry, true, extreme(m_hi, 55, true) + tick);   // GX spec rev 1.3 §4.14.4 step 1: the stop-order entry rounded the harder way
			double sell = roundPx(EPriceRole.StopEntry, false, extreme(m_lo, 55, false) - tick);   // GX spec rev 1.3 §4.14.4 step 1: the stop-order entry rounded the harder way
			double exitLong = extreme(m_lo, 20, false) - tick;
			double exitShort = extreme(m_hi, 20, true) + tick;
			if (Bars.Open[0] >= buy)
			{
				int qty = size(1, Bars.Open[0], exitLong);
				if (qty >= 1) { if (hostGate(true)) m_leM.Send(qty); }
			}
			else if (Bars.Open[0] <= sell)
			{
				int qty = size(-1, Bars.Open[0], exitShort);
				if (qty >= 1) { if (hostGate(false)) m_seM.Send(qty); }
			}
			else
			{
				int longQty = size(1, buy, exitLong);
				int shortQty = size(-1, sell, exitShort);
				if (longQty >= 1) { if (hostGate(true)) m_le.Send(buy, longQty); }
				if (shortQty >= 1) { if (hostGate(false)) m_se.Send(sell, shortQty); }
			}
		}
		/// <summary>#159 / T-SR2: the Turtle "1 percent of equity over the channel distance" formula is the sizer's qR (RiskPct 0.01) on the
		/// 20-day exit stop. The widened stop is the structural one, so the catalogue's "no 14-tick widen" holds; qA / qV also apply.</summary>
		private int size(int side, double entry, double stop)
		{
			double s = roundPx(EPriceRole.Stop, side > 0, stop);   // GX spec rev 1.3 §4.14.4 step 2: the 20-day exit stop rounded away from the entry
			if (!stopsOk(side > 0, entry, s, s)) return 0;   // step 4: no cost-floor widen (catalogue), so the widened stop is the structural one
			return proposeSize(side, entry, s, s);
		}
		private double extreme(List<double> src, int n, bool high)
		{
			double v = high ? double.MinValue : double.MaxValue;
			int c = src.Count;
			for (int i = c - n; i < c; i++) v = high ? Math.Max(v, src[i]) : Math.Min(v, src[i]);
			return v;
		}

		/// <summary>GX spec rev 1.3 §4.14.4 steps 2-4: the structural stop rounded away from the entry (Stop role, orderTick()), widened to the cost floor and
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
		// GX spec rev 1.3 §4.14.4 step 2: the rounded structural stop of the last plan; sized() passes it to proposeSize with the rounded widened stop.
		private double m_structural = double.NaN;
		/// <summary>GX spec rev 1.3 §4.14.4 step 4: StopOk on the rounded structural stop and the rounded widened stop, before proposeSize. A failure is the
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
		/// <summary>GX spec rev 1.3 §4.14.4 step 4: the stop is at least 1 tick beyond the planned entry; tick-relative tolerance 1e-6 x tick, exact on grid prices for any tick size.</summary>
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
		private void arm(bool buy, double entry, double stop, double target, string name, int holdDays)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			target = roundPx(EPriceRole.Target, buy, target);   // GX spec rev 1.3 §4.14.4 step 5: the target rounded away from the entry (rev 1.4: a target 1 tick away is kept)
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
			bool window = !gxPastFlatCutoff(-1);
			ERestStep step = m_resting.Step(0, window);
			if (step == ERestStep.Done) { m_done = true; return true; }
			if (step != ERestStep.Resend) return false;
			if (m_restBuy)
			{
				{ if (hostGate(true)) m_le.Send(m_restPx, m_restQty); }
			}
			else
			{
				{ if (hostGate(false)) m_se.Send(m_restPx, m_restQty); }
			}
			return true;
		}

	}
}