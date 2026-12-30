// ## 1. Identity
// Catalogue ID: DV-11
// ID mapping: DV-11 -> _DV_11_VWAPTrendFailure.Strategy.CS (class _DV_11_VWAPTrendFailure).
// Name: DV-11 weekly VWAP trend failure
// Header version: 1
// Rules version: catalogue specification under the DV-11 heading, rewritten 2026-11-15.
// Study class: _DV_11_VWAPTrendFailure
// File: sandbox/_DV_11_VWAPTrendFailure.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/trading-idea-catalogue.md, the DV-11 heading and its Analyst 2 specification.
// Taken from the source: the entry, the filters, the stop, the target and the time exit named there.
// Research assumption: ASSUMPTION: ASSUMPTION: the weekly VWAP is Vwap1Type Week. A failure short needs at least 6 of the last 10 thirty-minute closes (closed Data2 30-minute bars) above VWAP plus 1 sigma, then a thirty-minute close below that band by 0.1 times ATR(14) of the thirty-minute bars. A limit at the band is live for the next 8 thirty-minute bars. The target is the weekly VWAP. The stop is 0.15 times Atr20d beyond the signal high. The long is the mirror.
//
// ## 3. Hypothesis
// Mechanism: the catalogue entry. This file does not add a claim beyond that entry.
// Link: specs/trading-idea-catalogue.md, the DV-11 heading. Do not paste the entry.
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
// Market tag: futures-only
// Typical: the chart instrument. No symbol is hard-coded.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 30-minute.
// Data1: the chart. Tests use data through 2024-12-31 only.
// Data2: the same instrument on 30-minute bars (owner rule: Data2 = native timeframe). CalcBar reads closed Data2 bars only, through HtfClosedBar.
// Further series: Not applicable
// Warmup: the average or profile the rule names.
//
// ## 9. Entry and filters
// All of these must be true: the catalogue trigger and the 1 percent budget when an order is sent.
// Skip when: rollOn on a futures profile idea, the profile or average is not ready, or the budget fails.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = min(qA, qR, qV) (programme overview §7.8.1), or FixedContracts in the mechanics mode (section 17). Every entry order sends q; GX plans q lots.
// Risk limit: qR keeps q x the stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a rate-limited "size 0 (<cap>)" line, never a forced 1.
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
// Exit orders: GX. Stop 0.15 times Atr20d. Target the weekly VWAP. Hold up to 5 sessions.
// Hard stop: the catalogue stop, widened to the instrument cost floor.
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
// Other: ASSUMPTION: ASSUMPTION: the weekly VWAP is Vwap1Type Week. A failure short needs at least 6 of the last 10 thirty-minute closes (closed Data2 30-minute bars) above VWAP plus 1 sigma, then a thirty-minute close below that band by 0.1 times ATR(14) of the thirty-minute bars. A limit at the band is live for the next 8 thirty-minute bars. The target is the weekly VWAP. The stop is 0.15 times Atr20d beyond the signal high. The long is the mirror.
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
// logSignal tag: DV-11
// Skip / flatten lines: the trace strings in this file.
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay.
// Market tag: futures-only
// ASSUMPTION: ASSUMPTION: the weekly VWAP is Vwap1Type Week. A failure short needs at least 6 of the last 10 thirty-minute closes (closed Data2 30-minute bars) above VWAP plus 1 sigma, then a thirty-minute close below that band by 0.1 times ATR(14) of the thirty-minute bars. A limit at the band is live for the next 8 thirty-minute bars. The target is the weekly VWAP. The stop is 0.15 times Atr20d beyond the signal high. The long is the mirror.
// IOG is disabled.


using System;
using PowerLanguage.Function;
namespace PowerLanguage.Strategy
{
	[IOGMode(IOGMode.Disabled)]
	public class _DV_11_VWAPTrendFailure : _VolumeProfileFuturesBase
	{
		
		private IOrderPriced m_le, m_se; private int m_arm; private bool m_done, m_sell; private double m_limit, m_stop; private DateTime m_day = DateTime.MinValue;
		// Coder 2026-11-22: Data2 (the native timeframe) read through the M-MTF closed-bar rule. newNativeBar() is true once per new
		// closed Data2 bar; nativeBar(ago) is the ago-th closed Data2 bar; nativeAtr(n) is the mean true range of the last n closed bars.
		private DateTime m_nativeTime = DateTime.MinValue;
		private bool nativeReady(int ago) { return IsExist(2) && BarsOfData(2).CurrentBar > ago + 2; }
		private bool newNativeBar()
		{
			if (!nativeReady(0)) return false;
			DateTime t; double o, h, l, c, v; HtfClosedBar(2, 0, out t, out o, out h, out l, out c, out v);
			if (t == m_nativeTime) return false;
			m_nativeTime = t; return true;
		}
		private void nativeBar(int ago, out double o, out double h, out double l, out double c, out double v) { DateTime t; HtfClosedBar(2, ago, out t, out o, out h, out l, out c, out v); }
		private double nativeAtr(int n)
		{
			if (!nativeReady(n)) return double.NaN;
			double sum = 0, o, h, l, c, v, po, ph, pl, pc, pv;
			for (int k = 0; k < n; k++)
			{
				nativeBar(k, out o, out h, out l, out c, out v); nativeBar(k + 1, out po, out ph, out pl, out pc, out pv);
				sum += Math.Max(h, pc) - Math.Min(l, pc);
			}
			return sum / n;
		}
		[Input] public EEntryGate Gate { get; set; }
		[Input] public EGxPreset ExitMode { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }
		[Input] public ETradeSide Side { get; set; }
		private readonly RestingEntry m_resting; private double m_restPx; private bool m_restBuy; private int m_restQty = 1;

		public _DV_11_VWAPTrendFailure(object _ctx) : base(_ctx) { m_resting = new RestingEntry(this); Gate = EEntryGate.Off; ExitMode = EGxPreset.Off; SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault; Side = ETradeSide.Both; }
		protected override void Create() { base.Create(); RollDetection = ERollDetection.Table; RollTableFromProfile = true; Vwap1Type = EVwapType.Week; GxOrderPrefix = "DV11"; createGxOrders(); m_le = OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, "DV11LE", EOrderAction.Buy)); m_se = OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, "DV11SE", EOrderAction.SellShort)); }
		/// <summary>Analyst MC17 run: Data1 lookback past MaxBarsBack 49 comes from the engine ring (see ringAgo).</summary>
		private RingBar lbBar(int ago) { return ringAgo(1, ago); }

		protected override void StartCalc() {
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			entryGateNeeds(Gate, false);   // before base.StartCalc: the gate input decides which engines start (T-SR1 SR-3 home)

		if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
 NeedsDaily = true; DailyConfig.atrRestartOnRoll = false;   /* owner 2026-11-16: carry the 20-day ATR over the roll (PR #46) */ DailyConfig.atrLength = 20; DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc(); requireRing(1, 2000, "DV-11 lookback");   /* Analyst MC17: deep Data1 lookback without raising MaxBarsBack 49 */ }
		protected override void CalcBar()
		{
			base.CalcBar(); if (Bars.Status != EBarState.Close) return; exitBar();
			if (!IsExist(2)) { logMissingData("Data2"); return; }
			// Coder 2026-11-22 (Analyst Set2: 0 trades in 2023-2024): m_done (a 1 percent budget skip) was never cleared, so the first
			// skipped setup ended the run. It now lasts for the Globex day. A filled limit is not resent after the trade closes.
			DateTime day = GlobexDate(Bars.Time[0]); if (day != m_day) { m_day = day; m_done = false; }
			if (StrategyInfo.MarketPosition != 0) { m_arm = 0; return; }
			// Coder 2026-11-23 (Analyst #155 DV-11 ThreeFamily): a fill-bar stop leaves MarketPosition == 0, so the m_arm loop used to
			// resend the limit with GX disarmed. After exitBar, a dead arm is cleared; a fill-bar stop also ends the session (header §6).
			if (m_arm > 0 && !GxArmed)
			{
				m_arm = 0;
				if (GxFillBarStopped) m_done = true;
				return;
			}
			if (rollOn(1) || Bars.CurrentBar < 300) return;
			TimeSpan tod = sessionClock(Bars.Time[0]);
			bool boundary = ((int)tod.TotalMinutes) % 30 == 0;
			if (m_arm > 0)
			{
				sendLimit();
				if (boundary) m_arm--;
				if (m_arm == 0) { m_done = false; m_resting.Filled = false; m_resting.On = false; exitDisarm(); }   // braces: only when the limit's life ends
				return;
			}
			if (!boundary || m_done) return;
			if (sandboxBook()) return;
			double vwap = CurrentVwap1, sig = CurrentVwapSigma1, atr = DailyContext.Atr20d;
			if (double.IsNaN(vwap) || !(sig > 0) || !(atr > 0)) return;
			// Coder 2026-11-22: the thirty-minute closes and the signal bar's range come from the closed Data2 30-minute bars (the range
			// was the 1-minute bar's). nativeBar(0) is the 30-minute bar that closed on this boundary.
			if (!nativeReady(10)) return;
			int above = 0, below = 0; double o, h, l, c, v;
			for (int k = 0; k < 10; k++) { nativeBar(k, out o, out h, out l, out c, out v); if (c > vwap + sig) above++; if (c < vwap - sig) below++; }
			nativeBar(0, out o, out h, out l, out c, out v);
			double atr30 = nativeAtr(14);   // catalogue DV-11: the close buffer is 0.1 x ATR30m (was the signal bar's range); length 14 is an assumption
			if (!(atr30 > 0)) return;
			bool failShort = above >= 6 && c < vwap + sig - 0.1 * atr30;
			bool failLong = below >= 6 && c > vwap - sig + 0.1 * atr30;
			if (!failShort && !failLong) return;
			m_sell = failShort;
			m_limit = roundPx(EPriceRole.LimitEntry, !m_sell, m_sell ? vwap + sig : vwap - sig);   // GX spec rev 1.4 §4.14.4 step 1: the limit-order entry rounded the harder way
			m_stop = widen(!m_sell, m_limit, m_sell ? h + 0.15 * atr : l - 0.15 * atr);   // beyond the 30-minute signal bar
			if (!sideAllows(Side, !m_sell)) return;   // T-SR2: the side first, so a disallowed side never arms the sizer's proposal
			if (!sized(m_limit, m_stop)) { m_done = true; return; }
			arm(!m_sell, m_limit, m_stop, vwap, m_sell ? "DV11SE" : "DV11LE");
			m_arm = 8; m_restQty = m_q; sendLimit();
		}
		private void sendLimit() { if (!sideAllows(Side, !m_sell)) return; if (m_sell) { if (hostGate(false)) m_se.Send(m_limit, m_q); } else { if (hostGate(true)) m_le.Send(m_limit, m_q); } }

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
		// #159 / T-SR2: the shared sizer's q for the pending entry (0 = skip; proposeSize writes the rate-limited "size 0 (<cap>)" line).
		private int m_q;
		private bool sized(double entry, double stop) { if (double.IsNaN(stop)) { m_q = 0; return false; } m_q = proposeSize(entry > stop ? 1 : -1, entry, m_structural, stop); return m_q >= 1; }   // GX spec rev 1.4 §4.14.4 steps 4 and 6: a NaN stop (stopsOk failed) is never sized; proposeSize gets the rounded structural and widened stops
		private void arm(bool buy, double entry, double stop, double target, string name)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			target = roundPx(EPriceRole.Target, buy, target);   // GX spec rev 1.4 §4.14.4 step 5: the target rounded away from the entry (rev 1.4: a target 1 tick away is kept)
			double tk = orderTick(); bool has = Math.Abs(target - entry) >= tk - 1e-6 * tk;
			GxConfig.TargetMode = has ? ETargetMode.SingleTarget : ETargetMode.None;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			GxConfig.FinalTargetValue = has ? Math.Abs(target - entry) : 0;
			GxConfig.BreakEven = EBreakEven.Off; GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.HoldOvernight;
			GxConfig.MaxHoldDays = 5; GxConfig.TimeStopMinutes = 0;
			GxConfig.FlatByHHMM = -1;
			GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;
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
			if (!sideAllows(Side, m_restBuy)) return true;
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