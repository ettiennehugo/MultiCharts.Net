// ## 1. Identity
// Catalogue ID: A2-62
// ID mapping: A2-62 -> _A2_62_Taylor3Day.Strategy.CS (class _A2_62_Taylor3Day).
// Name: A2-62 Taylor three-day buying day
// Header version: 1
// Rules version: catalogue specification under the A2-62 heading, rewritten 2026-11-15.
// Study class: _A2_62_Taylor3Day
// File: sandbox/_A2_62_Taylor3Day.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/trading-idea-catalogue.md, the A2-62 heading and its Analyst 2 specification.
// Taken from the source: the entry, the filters, the stop, the target and the time exit named there.
// Research assumption: ASSUMPTION: every 20 sessions the cycle re-anchors: the buying day is the session after the lowest RTH low of the 10 completed sessions before the anchor, then every third session (the phase does not depend on the trend). An uptrend is the 20-session mean of RTH closes above that mean from five sessions earlier. On a buying day in an uptrend the buy limit at the prior RTH low rests from the RTH open until the session trades the prior RTH high (high first: no trade). A lower open buys at market at 09:35 instead, one entry per day. The exit limit is the completed buying-day high, which is not known at the entry, so it is not an exitPlan target.
//
// ## 3. Hypothesis
// Mechanism: the catalogue entry. This file does not add a claim beyond that entry.
// Link: specs/trading-idea-catalogue.md, the A2-62 heading. Do not paste the entry.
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
// Risk limit: qR keeps q x the stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a rate-limited "size 0 (<cap>)" line, never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is InstrumentProfile.costFloorTicks times orderTick() (MinMove / PriceScale; GX spec rev 1.4 §4.14.2).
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
// Exit orders: sendExits. Stop is the prior RTH low minus 0.5 times DailyContext.Atr20d, widened to the cost floor. On the next session, a limit at the buying day's high, and a market exit at the session value end if that limit has not filled.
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
// Other: ASSUMPTION: every 20 sessions the cycle re-anchors: the buying day is the session after the lowest RTH low of the 10 completed sessions before the anchor, then every third session (the phase does not depend on the trend). An uptrend is the 20-session mean of RTH closes above that mean from five sessions earlier. On a buying day in an uptrend the buy limit at the prior RTH low rests from the RTH open until the session trades the prior RTH high (high first: no trade). A lower open buys at market at 09:35 instead, one entry per day. The exit limit is the completed buying-day high, which is not known at the entry, so it is not an exitPlan target.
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
// logSignal tag: A2-62
// Skip / flatten lines: the trace strings in this file.
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay.
// Market tag: futures-only
// ASSUMPTION: every 20 sessions the cycle re-anchors: the buying day is the session after the lowest RTH low of the 10 completed sessions before the anchor, then every third session (the phase does not depend on the trend). An uptrend is the 20-session mean of RTH closes above that mean from five sessions earlier. On a buying day in an uptrend the buy limit at the prior RTH low rests from the RTH open until the session trades the prior RTH high (high first: no trade). A lower open buys at market at 09:35 instead, one entry per day. The exit limit is the completed buying-day high, which is not known at the entry, so it is not an exitPlan target.
// IOG is disabled.


using System;
using System.Collections.Generic;
using PowerLanguage.Function;
namespace PowerLanguage.Strategy
{
	[IOGMode(IOGMode.Disabled)]
	public class _A2_62_Taylor3Day : _VolumeProfileFuturesBase
	{
		private IOrderMarket m_le, m_lx;
		private IOrderPriced m_ll, m_ls, m_lt;
		private readonly List<double> m_hi = new List<double>(), m_lo = new List<double>(), m_cl = new List<double>();
		private DateTime m_day = DateTime.MinValue, m_entryDay = DateTime.MinValue;
		private double m_runHi, m_runLo, m_runCl, m_stop, m_buyHigh;
		private bool m_seen, m_done, m_buying;
		private readonly RestingEntry m_resting; private double m_restPx; private bool m_restBuy; private int m_restQty = 1;
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }
		public _A2_62_Taylor3Day(object _ctx) : base(_ctx) { m_resting = new RestingEntry(this); SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault; }
		protected override void Create()
		{
			base.Create(); RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A262LE", EOrderAction.Buy));
			m_ll = OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, "A262LL", EOrderAction.Buy));
			m_lx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "A262LX", EOrderAction.Sell, OrderExit.FromAll));
			m_ls = OrderCreator.Stop(new SOrderParameters(Contracts.Default, "A262LS", EOrderAction.Sell, OrderExit.FromAll));
			m_lt = OrderCreator.Limit(new SOrderParameters(Contracts.Default, "A262LT", EOrderAction.Sell, OrderExit.FromAll));
		}
		protected override void StartCalc() {
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)

		if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
 NeedsDaily = true; DailyConfig.atrRestartOnRoll = false;   /* owner 2026-11-16: carry the 20-day ATR over the roll (PR #46) */ DailyConfig.atrLength = 20; m_hi.Clear(); m_lo.Clear(); m_cl.Clear(); m_seen = false; m_day = DateTime.MinValue; m_anchorN = m_origin = -1; m_cls = m_why = ""; /* Coder 2026-11-22: a recalc reuses this object, so the day history is cleared */ DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc(); }
		// Coder 2026-11-22 (Analyst native retest of #152: entries filled after the flat-by cutoff): no entry order is sent on or after
		// the cutoff bar (session end minus 5 minutes, early-close aware) until 18:00 ET; an order sent on that bar would fill after the cutoff.
		private bool entryOpen() { return !gxPastFlatCutoff(-1); }   // #146 date-aware cutoff
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			DateTime day = GlobexDate(Bars.Time[0]);
			if (day != m_day)
			{
				if (m_seen) { m_hi.Add(m_runHi); m_lo.Add(m_runLo); m_cl.Add(m_runCl); }
				chkDay();
				m_day = day; m_seen = false; m_done = false; m_resting.Filled = false; m_resting.On = false; m_runHi = double.MinValue; m_runLo = double.MaxValue; m_buying = classify();
			}
			int pos = StrategyInfo.MarketPosition;
			if (IsRth())
			{
				m_seen = true;
				m_runHi = Math.Max(m_runHi, Bars.High[0]); m_runLo = Math.Min(m_runLo, Bars.Low[0]); m_runCl = Bars.Close[0];
			}
			else if (pos == 0) return;
			if (pos == 0 && m_resting.On && m_lo.Count > 0)
			{   // stop resending the prior-low limit once the prior high trades first, or at 09:35 when the lower-open market buy takes over
				TimeSpan ck = sessionClock(Bars.Time[0]);
				bool lowerOpen = Session.rthOpen < m_cl[m_cl.Count - 1] && ck >= m_rthStart.Add(TimeSpan.FromMinutes(5)) && ck < m_rthStart.Add(TimeSpan.FromMinutes(6));
				if (Session.rthHigh >= m_hi[m_hi.Count - 1] || lowerOpen) m_resting.On = false;
			}
			if (sandboxBook()) return;   // before any position return, so Rest() sees the fill: one attempt per anchor per day
			if (pos > 0)
			{
				if (m_entryDay == DateTime.MinValue) m_entryDay = day;
				if (day == m_entryDay) m_buyHigh = roundPx(EPriceRole.Target, true, m_runHi);   // GX spec rev 1.4 §4.14.4 step 5: the entry-day high target, away from the entry
				m_ls.Send(m_stop);
				if (day != m_entryDay)
				{
					m_lt.Send(m_buyHigh);
					TimeSpan tod = sessionClock(Bars.Time[0]);
					if (flatByDue(-1, out _)) m_lx.Send();
				}
				return;
			}
			m_entryDay = DateTime.MinValue;
			if (m_done || !m_buying || rollOn(1) || m_lo.Count < 1) return;
			double priorLo = m_lo[m_lo.Count - 1], priorHi = m_hi[m_hi.Count - 1], priorCl = m_cl[m_cl.Count - 1];
			double atr = DailyContext.Atr20d;
			if (!(atr > 0)) { m_why = "noAtr"; return; }
			TimeSpan clock = sessionClock(Bars.Time[0]);
			// Taylor "any lower open in an uptrend": a market buy at 09:35 when the RTH open is below the prior close. One entry per day,
			// so it replaces a still-unfilled prior-low limit.
			if (Session.rthOpen < priorCl && clock >= m_rthStart.Add(TimeSpan.FromMinutes(5)) && clock < m_rthStart.Add(TimeSpan.FromMinutes(6)))
			{
				double entry = Bars.Close[0];
				m_stop = widen(true, entry, priorLo - 0.5 * atr);   // GX spec rev 1.4 §4.14.4 steps 2-4 (market entry at the close)
				if (!sized(entry, m_stop)) { m_why = double.IsNaN(m_stop) ? "stopBeyondEntry" : "sizerQ0"; m_done = true; m_resting.On = false; return; }
				m_resting.On = false; m_done = true; m_why = "sentLowerOpen";
				(entryOpen() ? m_le : null)?.Send(m_q); m_ls.Send(m_stop);
				return;
			}
			// Coder 2026-11-22 (Analyst Set2 follow-up: 0 trades): the low must come before the high. The buy limit at the prior RTH low
			// now rests from the RTH open until the session trades the prior high (then the day is over for the limit). Before, it was
			// sent only after a bar had already traded the prior low, so it needed a second touch.
			if (Session.rthHigh >= priorHi) { m_resting.On = false; m_done = true; m_why = "highFirst"; return; }
			if (m_resting.On) return;   // resting; sandboxBook resends it
			double limitPx = roundPx(EPriceRole.LimitEntry, true, priorLo);   // GX spec rev 1.4 §4.14.4 step 1: the buy limit the harder way (down)
			m_stop = widen(true, limitPx, priorLo - 0.5 * atr);   // steps 2-4
			if (!sized(limitPx, m_stop)) { m_why = double.IsNaN(m_stop) ? "stopBeyondEntry" : "sizerQ0"; m_done = true; return; }
			m_restPx = limitPx; m_restBuy = true; m_resting.On = true; m_restQty = m_q; m_buyHigh = 0; m_why = "limitSent";
			(entryOpen() ? m_ll : null)?.Send(limitPx, m_q);
		}
		// Coder 2026-11-22 (Analyst Set2 follow-up: 0 trades): the catalogue cycle. Re-anchor every 20 sessions: the buying day is the
		// session after the lowest RTH low of the 10 completed sessions before the anchor, then every 3rd session forward (causal).
		// Before, a buying day needed YESTERDAY to be the 10-session low (rare in an uptrend), the phase was lost whenever the trend
		// filter failed, and the counter made every 4th session a buying day, not every 3rd.
		private int m_anchorN = -1, m_origin = -1;
		private string m_cls = "", m_why = "";
		private bool classify()
		{
			int n = m_lo.Count;   // completed sessions; today is session index n
			// Coder 2026-11-22 (Analyst Set2: ArgumentOutOfRange on the 21st day): the lagged mean reads m_cl[n - 6 - 19] = m_cl[n - 25],
			// so 25 completed sessions are needed (20 for the mean plus the 5-session lag); the 10-day low needs only 10.
			if (n < 20 + 5) { m_cls = "warmup"; return false; }
			if (m_anchorN < 0 || n - m_anchorN >= 20)
			{
				int arg = n - 10;
				for (int i = n - 10; i < n; i++) if (m_lo[i] <= m_lo[arg]) arg = i;   // the lowest low (latest on a tie)
				m_origin = arg + 1; m_anchorN = n;
				if (journalOn()) trace(ETraceLevel.Journal, "A2-62 cycle anchor: low session " + arg + " -> buying days from session " + m_origin + " every 3rd");
			}
			bool phase = (n - m_origin) % 3 == 0;
			double a = 0, b = 0;
			for (int i = 0; i < 20; i++) { a += m_cl[n - 1 - i]; b += m_cl[n - 6 - i]; }
			bool up = a / 20.0 > b / 20.0;
			m_cls = !phase ? "notBuyingDay(phase " + ((n - m_origin) % 3) + ")" : !up ? "buyingDayNoUptrend" : "buyingDay";
			return phase && up;
		}
		/// <summary>One Journal line per Globex day: the cycle classification and, on a buying day, what happened to the entry.</summary>
		private void chkDay()
		{
			if (m_day != DateTime.MinValue && journalOn())
				trace(ETraceLevel.Journal, "A2-62 " + m_day.ToString("yyyy-MM-dd") + " checks day(" + m_cls + ") entry(" + (m_buying ? (m_why == "" ? "noRthBar" : m_why) : "-") + ")");
			m_why = "";
		}
		// #159 / T-SR2: the shared sizer's q for the pending entry (0 = skip; proposeSize writes the rate-limited "size 0 (<cap>)" line).
		private int m_q;
		private bool sized(double entry, double stop) { if (double.IsNaN(stop)) { m_q = 0; return false; } m_q = proposeSize(entry > stop ? 1 : -1, entry, m_structural, stop); return m_q >= 1; }   // GX spec rev 1.4 §4.14.4 steps 4 and 6: a NaN stop (stopsOk failed) is never sized; proposeSize gets the rounded structural and widened stops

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
			// Coder 2026-11-22: the buy limit at the prior low is resent every bar for the day (house rule 5); the branch was empty,
			// so the limit was cancelled after its first bar. Long only: there is no short resting order.
			if (m_restBuy)
			{
				(entryOpen() && sized(m_restPx, m_stop) ? m_ll : null)?.Send(m_restPx, m_q);
			}
			return true;
		}

		private int floorTicks()
		{
			return optionalCostFloor(1);   // T-C2/T-C3: Ettienne 2026-12-20 (all signals): no cost row = one Warning, floor 0, stop unchanged; any other unknown floor: Error + throw unknown-field:cost (no return-1 fallback)
		}
		/// <summary>GX spec rev 1.4 §4.14.4 steps 2-4 (§4.14.8 item 4, own-send study): the structural stop rounded away from the entry (Stop role, orderTick()),
		/// widened to the cost floor and re-rounded, then stopsOk on both. A failing plan returns NaN, which is never sized or sent.</summary>
		private double widen(bool buy, double entry, double stop)
		{
			int ticks = floorTicks();
			double tick = orderTick();
			double structural = roundPx(EPriceRole.Stop, buy, stop);   // step 2
			double floor = ticks * tick, widened = structural;
			if (buy && entry - structural < floor) widened = entry - floor;
			if (!buy && structural - entry < floor) widened = entry + floor;
			widened = roundPx(EPriceRole.Stop, buy, widened);   // step 3: the widened stop re-rounded
			return stopsOk(buy, entry, structural, widened) ? widened : double.NaN;   // step 4
		}
		// GX spec rev 1.4 §4.14.4 step 2: the rounded structural stop of the last plan; the sizing call passes it to proposeSize with the rounded widened stop.
		private double m_structural = double.NaN;
		/// <summary>GX spec rev 1.4 §4.14.4 step 4: StopOk on the rounded structural stop and the rounded widened stop, before proposeSize. A failure is the
		/// stop-beyond-entry skip (rate-limited Info line with the rule and risk$/ct). Records the structural stop for the sizing call.</summary>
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
	}
}