// ## 1. Identity
// Catalogue ID: OF-01
// ID mapping: OF-01 -> _OF_01_StackedImbalanceRetest.Strategy.CS (class _OF_01_StackedImbalanceRetest).
// Name: OF-01 stacked-imbalance origin, first retest
// Header version: 1
// Rules version: catalogue entry as implemented by the engines-manual worked example. Ported 2026-11-15. The ten sandbox files from PR 124 are not edited.
// Study class: _OF_01_StackedImbalanceRetest
// File: sandbox/_OF_01_StackedImbalanceRetest.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/trading-idea-catalogue.md heading for OF-01. The code is the engines-manual worked example, renamed to the catalogue file stem.
// Taken from the source: the example's core arm, including its labelled assumptions.
// Research assumption: where the example labels an assumption, that label still applies. GX is not built, so the example's own exit orders remain. The control-arm exit is pending _GenericExit. A zone lives until its first retest or the roll, not only for the day; its move-away and retest are tracked in ETH too, and the retest limit is sent in RTH only. A sell stack needs the 5-minute close in the bottom 30 percent (the mirror of the buy rule).
//
// ## 3. Hypothesis
// Mechanism: the catalogue entry. This file does not add a claim beyond that entry and the example.
// Link: specs/trading-idea-catalogue.md, the OF-01 heading. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: the worked example's entry, on a closed bar.
// Management: the example's stop, if it has one, re-sent while the position is open. Size stays 1 contract.
// Exit: the example's target, stop or time exit. Not the GX wrapper. GX is specified and not yet in the build.
// Exit orders are sent only from sendExits. Replacing that method with exitPlan is the GX move.
//
// ## 5. Timing
// Signal evaluated: closed bar only. CalcBar returns unless Bars.Status is EBarState.Close, after base.CalcBar.
// Order sent: the example's order type (market next bar, stop or limit).
// Can fill: the next bar after the signal bar, or a later bar for a resting stop or limit. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: the example's position rule, flat or one unless the example says otherwise.
// Re-entry: as the example codes it.
// Same session after a stop: as the example codes it.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES, the example's chart. Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Data1: the example's chart, dxFeed continuous unadjusted. Tests use data through 2024-12-31 only.
// Data2: the example's second series, or Not applicable when the example has none.
// Further series: Not applicable unless the example names one.
// Warmup: the example's indicator warmup.
//
// ## 9. Entry and filters
// All of these must be true: the example's entry conditions, and the 1 percent risk-budget check when the example has one.
// Skip when: the example journals a skip, a roll day when the example skips rolls, or the risk budget fails.
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it (catalogue 2.1, early closes included); evening-session entries are allowed.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = min(qA, qR, qV) (programme overview §7.8.1), or FixedContracts in the mechanics mode (section 17). Every entry order sends q; GX plans q lots.
// Risk limit: qR keeps q x the stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a rate-limited "size 0 (<cap>)" line, never a forced 1.
// Size is never shrunk to fit a stop: yes.
//
// ## 11. Orders, execution, and costs
// Entry order: the example's entry order name.
// Exit orders: the example's exit order names.
// Fill assumption: next bar for a market order. A stop or limit rests until filled. IOG is off.
// Costs: MultiCharts commission and slippage. This file does not set a fee or a slippage number. Not yet verified
//
// ## 12. Trade management
// While open: the example re-sends its stop or target. Nothing else is added.
//
// ## 13. Exits
// Hard stop: the example's stop, or Not applicable when the example has none.
// Target: the example's target, or Not applicable.
// Time exit: the example's flat time, or Not applicable.
// Invalidation: the example's skip rules.
//
// ## 14. Regimes
// Suitable: the example's session window.
// Unsuitable: outside that window, and where the example stands aside.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase
// Engines enabled: those the example turns on in Create or StartCalc.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, contract years 2000-2035, RollTableFromProfile; Off on a non-futures symbol), with the other protected settings the example sets. They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed bar for a later bar. HTF reads use HtfClosedBar when the example does.
// Repaint: Not applicable when the example uses closed bars only.
// Survivorship: Not applicable
// Rolls: as the example sets RollDetection.
// Data quality: Not yet verified on a chart.
// Other: this is a port of the worked example, not a new rule set. ASSUMPTION: the example's labelled choices stand until an owner changes them.
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: Not applicable
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: no new entry in the last N minutes before the date-aware flat-by cutoff (catalogue 2.1: no new entries after 15:30; flat by 15:55).
// Default: 25 minutes (owner 2026-11-22 22:50 CT).
// Units: minutes
// Range: 0 or more. 0 disables the window (the flat-by cutoff itself still blocks). A negative value acts as 0.
// Effect: an entry order is not sent when its fill bar (the next bar) would end at or after the cutoff minus N minutes. An early close moves it (ES 13:10 ET flat: none from 12:45 ET). Evening-session entries are not affected.
// Interactions: the flat-by cutoff (FlatBy, early-close aware).
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview §7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset.
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 0.01, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1.
// Effect: sets the entry size. ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT); a 1-lot q with a scale exit follows SingleLotMode.
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-11-15. No result for this file has been read.
// catalogue-default: judge this file by its catalogue kill, catalogue section 2.3. The stricter stated rule decides. This header does not change the catalogue.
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
// Uncertainty: no run yet; the example's assumptions; GX is not in the build; the holdout still sealed.
// No automatic retune. No autonomous live trading. A later parameter change is a new set, written offline.
//
// ## 21. Log diagnostics
// journalArm name: the example's entry order name, when it calls journalArm.
// logSignal tag: OF-01
// Skip / flatten lines: the example's trace strings.
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay.
// The worked example class was _Ex38StackedImbalanceRetest.
// IOG is disabled. GX exitPlan is not called because _GenericExit is not in this build. The example's own exits remain.

// Manual v4 example 38 - OF-01 stacked-imbalance origin, first retest continuation (long side shown; short mirrors).
// Zone: a closed 5m bar with >= 3 stacked BUY imbalances (ratio 3:1, VPF-5 StackedImbalances) that closes in its upper 30%;
// zone = the lowest buy run [lo, hi]. Flow quality must be Exact or High (the catalogue warns TickRule imbalances are artefacts).
// Arming: price then moves >= 1 x ATR(14, 5m) above the zone top. Entry: first retest only - buy limit at the zone top
// (catalogue entry arm "limit"; the 1m HL arm is not coded). Stop: zone low - 1 tick, floored at 14 ticks. Target: 1R.
// Deviation: the catalogue's volume floor P70 is not computed; minVol = 10 contracts is a PLACEHOLDER. Zone expires at session end.
// Chart: Data1 = 1-minute. Data2 = 5-minute. Features: VPF order flow (OrderFlowEnabled, StackedImbalances, FlowQuality).
using System;
using PowerLanguage.Function;

namespace PowerLanguage.Strategy
{
	[IOGMode(IOGMode.Disabled)]
	public class _OF_01_StackedImbalanceRetest : _VolumeProfileFuturesBase
	{
		protected sealed class Of01Config
		{
			public int minStack = 3, atrLength = 14, costFloorTicks = 14;
			public double ratio = 3.0, minVol = 10 /* PLACEHOLDER for P70 */, closeTopFrac = 0.30, awayAtr = 1.0, targetR = 1.0;
			public TimeSpan flat = new TimeSpan(15, 55, 0);
		}
		protected Of01Config Cfg { get; } = new Of01Config();

		private IOrderPriced m_leLmt, m_seLmt, m_lxStp, m_sxStp, m_lxLmt, m_sxLmt;
		private IOrderMarket m_lx, m_sx;
		private bool m_buyRun = true;
		private DateTime m_day = DateTime.MinValue;
		private bool m_zone, m_armed, m_used;
		private double m_zLo, m_zHi, m_stop, m_target;

		[Input] public ETradeSide Side { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }
		private bool m_done;
		private readonly RestingEntry m_resting; private double m_restPx; private bool m_restBuy; private int m_restQty = 1;
		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		public _OF_01_StackedImbalanceRetest(object _ctx) : base(_ctx) { m_resting = new RestingEntry(this); NoEntryMinutesBeforeFlat = 25; Side = ETradeSide.Both; SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault; }

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			OrderFlowEnabled = true;                          // lazy: footprints only exist when enabled
			FlatBy = Cfg.flat;
			m_leLmt = OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, "OF01LE", EOrderAction.Buy));
			m_seLmt = OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, "OF01SE", EOrderAction.SellShort));
			m_lx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "OF01LX", EOrderAction.Sell));
			m_sx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "OF01SX", EOrderAction.BuyToCover));
			m_lxStp = OrderCreator.Stop(new SOrderParameters(Contracts.Default, "OF01LS", EOrderAction.Sell, OrderExit.FromAll));
			m_sxStp = OrderCreator.Stop(new SOrderParameters(Contracts.Default, "OF01SS", EOrderAction.BuyToCover, OrderExit.FromAll));
			m_lxLmt = OrderCreator.Limit(new SOrderParameters(Contracts.Default, "OF01LT", EOrderAction.Sell, OrderExit.FromAll));
			m_sxLmt = OrderCreator.Limit(new SOrderParameters(Contracts.Default, "OF01ST", EOrderAction.BuyToCover, OrderExit.FromAll));
		}

		protected override void StartCalc() {
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)

		if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
 DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc(); m_day = DateTime.MinValue; }

		private int m_nativeSeen = -1;
		private bool takeNative()
		{
			if (!IsExist(2)) { logMissingData("Data2"); return false; }
			if (BarsOfData(2).Status != EBarState.Close) return false;
			int bar = BarsOfData(2).CurrentBar;
			if (bar == m_nativeSeen) return false;
			m_nativeSeen = bar;
			return true;
		}

		// Coder 2026-11-22 (Analyst native retest of #152: entries filled after the flat-by cutoff): no entry order is sent on or after
		// the cutoff bar (session end minus 5 minutes, early-close aware) until 18:00 ET; an order sent on that bar would fill after the cutoff.
		// Coder 2026-11-22 (owner 22:50 CT): catalogue 2.1 "no new entries after 15:30" as the NoEntryMinutesBeforeFlat input (default 25; 0 = off).
		private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }   // #146 date-aware cutoff
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			DateTime day = GlobexDate(Bars.Time[0]);
			// Coder 2026-11-22: a zone lives until its first retest or the roll (the catalogue gives it no daily expiry); m_used still
			// allows one trade per Globex day. sandboxBook runs before the position return so Rest() sees the fill.
			if (day != m_day) { m_day = day; m_used = m_done = false; }
			if (sandboxBook()) return;
			if (rollOn(1)) m_zone = false;
			int pos = StrategyInfo.MarketPosition;
						// Exits. The only place this bar sends an exit order. A later GX exitPlan replaces this local function.
			bool sendExits()
			{
				m_used = true; m_zone = false;   // the zone has had its retest
				if ((mustFlatten() || flatByEarlyCloseDue(-1))) { if (pos > 0) m_lx.Send(); else m_sx.Send(); return true; }
				if (pos > 0) { m_lxStp.Send(m_stop); m_lxLmt.Send(m_target); }
				else { m_sxStp.Send(m_stop); m_sxLmt.Send(m_target); }
				return true;
			
			}
			if (pos != 0 && sendExits()) return;
			bool rth = IsRth();   // Coder 2026-11-22: the zone's move-away and first retest are tracked in ETH too; entries are RTH only, so an ETH retest uses the zone up
			double tick = tickSize(), h = Bars.High[0], l = Bars.Low[0], c = Bars.Close[0];
			double atr = averageTrueRange(Bars, Cfg.atrLength);
			if (m_zone && !m_used)
			{
				if (m_buyRun)
				{
					if (!m_armed && h >= m_zHi + Cfg.awayAtr * atr) m_armed = true;
					else if (m_armed && l <= m_zHi) { m_used = true; m_zone = false; return; }
					if (rth && m_armed && !(mustFlatten() || flatByEarlyCloseDue(-1)) && sideAllows(Side, true))
					{ if (entryOpen() && !sizeEntry(1, m_zHi)) return; (entryOpen() ? m_leLmt : null)?.Send(m_zHi, m_restQty); m_lxStp.Send(m_stop); return; }
				}
				else
				{
					if (!m_armed && l <= m_zLo - Cfg.awayAtr * atr) m_armed = true;
					else if (m_armed && h >= m_zLo) { m_used = true; m_zone = false; return; }
					if (rth && m_armed && !(mustFlatten() || flatByEarlyCloseDue(-1)) && sideAllows(Side, false))
					{ if (entryOpen() && !sizeEntry(-1, m_zLo)) return; (entryOpen() ? m_seLmt : null)?.Send(m_zLo, m_restQty); m_sxStp.Send(m_stop); return; }
				}
			}
			if (m_zone || m_used || !rth) return;
			if (!takeNative()) return;
			h = BarsOfData(2).High[0]; l = BarsOfData(2).Low[0]; c = BarsOfData(2).Close[0];
			atr = averageTrueRange(BarsOfData(2), Cfg.atrLength);
			if (h - l <= 0) return;
			_OrderFlow.StackedResult s = StackedImbalances(0, Cfg.ratio, Cfg.minVol, Cfg.minStack);
			if (!s.Found || s.Quality > _OrderFlow.FlowQuality.High) return;
			foreach (double[] run in s.Runs)
			{
				bool buyRun = run[3] > 0;
				if (buyRun && !sideAllows(Side, true)) continue;
				if (!buyRun && !sideAllows(Side, false)) continue;
				// Coder 2026-11-22: a buy stack needs the 5m close in the top 30 percent, a sell stack (the mirror) in the bottom 30 percent
				if (buyRun ? (c - l) / (h - l) < 1 - Cfg.closeTopFrac : (h - c) / (h - l) < 1 - Cfg.closeTopFrac) continue;
				double stop = buyRun ? run[0] - tick : run[1] + tick;
				double entry = buyRun ? run[1] : run[0];
				double risk = Math.Abs(entry - stop);
				if (risk < Cfg.costFloorTicks * tick)
				{
					stop = buyRun ? entry - Cfg.costFloorTicks * tick : entry + Cfg.costFloorTicks * tick;
					risk = Cfg.costFloorTicks * tick;
				}
				m_buyRun = buyRun;
				m_zLo = run[0]; m_zHi = run[1]; m_stop = stop;
				m_target = buyRun ? entry + Cfg.targetR * risk : entry - Cfg.targetR * risk;
				m_zone = true; m_armed = false;
				if (journalOn()) journalArm(buyRun ? "OF01LE" : "OF01SE", entry, m_stop, m_target, null);
				return;
			}
		}

		/// <summary>#159 / T-SR2: the shared sizer's q for the resting limit, on every bar it is sent (arms M-PORT). False (no send) when
		/// q is 0; proposeSize writes the rate-limited "size 0 (<cap>)" line.</summary>
		private bool sizeEntry(int side, double entry)
		{
			m_restQty = proposeSize(side, entry, m_stop);
			return m_restQty >= 1;
		}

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
				(entryOpen() ? m_leLmt : null)?.Send(m_restPx, m_restQty);
			}
			else
			{
				(entryOpen() ? m_seLmt : null)?.Send(m_restPx, m_restQty);   // Coder 2026-11-22: the short limit is resent too
			}
			return true;
		}

	}
}