// ## 1. Identity
// Catalogue ID: A2-54
// ID mapping: A2-54 -> _A2_54_UpGapPullback.Strategy.CS (class _A2_54_UpGapPullback).
// Name: A2-54 gap pullback to the prior close
// Header version: 1
// Rules version: catalogue specification under the A2-54 heading, rewritten 2026-11-15.
// Study class: _A2_54_UpGapPullback
// File: sandbox/_A2_54_UpGapPullback.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/trading-idea-catalogue.md, the A2-54 heading and its Analyst 2 specification.
// Taken from the source: the entry, the filters, the stop, the target and the time exit named there.
// Research assumption: ASSUMPTION: ASSUMPTION: the gap threshold is 0.4 percent, the middle of the catalogue set 0.2, 0.4 and 0.6. An up gap sells a stop at the prior RTH close minus one tick; a down gap buys a stop at the prior close plus one tick. The stop is live from RthStart plus 15 minutes until RthValueEnd minus 30 minutes. The protective stop is the session extreme at the fill plus one tick, and it is no tighter than one 14-bar ATR. The exit is the next RTH open, which is not a GX FlatBy because FlatBy is the same session.
//
// ## 3. Hypothesis
// Mechanism: the catalogue entry. This file does not add a claim beyond that entry.
// Link: specs/trading-idea-catalogue.md, the A2-54 heading. Do not paste the entry.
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
// Chart: Data1 = 1-minute. Data2 = daily (the #159 sizer ADV20 series).
// Data1: the chart. Tests use data through 2024-12-31 only.
// Data2: the same instrument on DAILY bars (1-day): ADV20 for the #159 shared sizer (AdvDataStream default 2; pr191-sizing-followup §3.3, Ettienne 2026-12-08 Q2). Required: without it ThreeCap stops at StartCalc with SIZE Error.
// Further series: Not applicable
// Warmup: the average or profile the rule names.
//
// ## 9. Entry and filters
// All of these must be true: the catalogue trigger and a sizer q of at least 1 when the order is armed.
// Skip when: rollOn on a futures profile idea, the profile or average is not ready, or the sizer q is 0 (rate-limited "size 0 (<cap>)" line; no entry that day).
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it (catalogue 2.1, early closes included); evening-session entries are allowed.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = min(qA, qR, qV) (programme overview §7.8.1), or FixedContracts in the mechanics mode (section 17). The resting entry stop sends q.
// Risk limit: qR keeps q x the stop distance (the protective stop m_stop, cost-floor widened when wider) x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader). q < 1 skips with a rate-limited "size 0 (<cap>)" line, never a forced 1.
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
// Exit orders: sendExits. Protective stop while the position is open, and a market order on the first RTH bar of the next session. No same-session target.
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
// Other: ASSUMPTION: ASSUMPTION: the gap threshold is 0.4 percent, the middle of the catalogue set 0.2, 0.4 and 0.6. An up gap sells a stop at the prior RTH close minus one tick; a down gap buys a stop at the prior close plus one tick. The stop is live from RthStart plus 15 minutes until RthValueEnd minus 30 minutes. The protective stop is the session extreme at the fill plus one tick, and it is no tighter than one 14-bar ATR. The exit is the next RTH open, which is not a GX FlatBy because FlatBy is the same session.
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core, not a sweep. The sweep stays in the catalogue.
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
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 2
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1.
// Effect: sets the entry size. ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Required chart data: a separate DAILY series (1-day bars) of the traded instrument at Data2. ThreeCap needs it for ADV20; without it, or if it is not 1-day, the study stops at StartCalc with SIZE Error.
// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT); AbsoluteSize > 0 (where it exists) overrides the sizer.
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
// logSignal tag: A2-54
// Skip / flatten lines: the trace strings in this file.
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay.
// Market tag: futures-only
// ASSUMPTION: ASSUMPTION: the gap threshold is 0.4 percent, the middle of the catalogue set 0.2, 0.4 and 0.6. An up gap sells a stop at the prior RTH close minus one tick; a down gap buys a stop at the prior close plus one tick. The stop is live from RthStart plus 15 minutes until RthValueEnd minus 30 minutes. The protective stop is the session extreme at the fill plus one tick, and it is no tighter than one 14-bar ATR. The exit is the next RTH open, which is not a GX FlatBy because FlatBy is the same session.
// IOG is disabled.


using System;
using PowerLanguage.Function;
namespace PowerLanguage.Strategy
{
	[IOGMode(IOGMode.Disabled)]
	public class _A2_54_UpGapPullback : _VolumeProfileFuturesBase
	{
		private IOrderPriced m_le, m_se, m_ls, m_ss;
		private IOrderMarket m_lx, m_sx;
		private DateTime m_day = DateTime.MinValue, m_entryDay = DateTime.MinValue;
		private double m_stop; private int m_side; private bool m_armed;
		private bool m_done;
		private readonly RestingEntry m_resting; private double m_restPx; private bool m_restBuy; private int m_restQty;
		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		// #159 / pr191-sizing-followup §4.7: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }
		// pr191-sizing-followup §3.3 (Ettienne 2026-12-08 Q2): Data1 only today, so the chart adds a daily Data2 for ADV20.
		public const int DEFAULT_ADV_DATA_STREAM = 2;
		public _A2_54_UpGapPullback(object _ctx) : base(_ctx) { m_resting = new RestingEntry(this); NoEntryMinutesBeforeFlat = 25; SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = DEFAULT_ADV_DATA_STREAM; }
		protected override void Create()
		{
			base.Create(); RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			m_le = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "A254LE", EOrderAction.Buy));   // #159: Send(px, q) needs UserSpecified
			m_se = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "A254SE", EOrderAction.SellShort));
			m_lx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "A254LX", EOrderAction.Sell, OrderExit.FromAll));
			m_sx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "A254SX", EOrderAction.BuyToCover, OrderExit.FromAll));
			m_ls = OrderCreator.Stop(new SOrderParameters(Contracts.Default, "A254LS", EOrderAction.Sell, OrderExit.FromAll));
			m_ss = OrderCreator.Stop(new SOrderParameters(Contracts.Default, "A254SS", EOrderAction.BuyToCover, OrderExit.FromAll));
		}
		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   //#159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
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
			if (day != m_day) { m_day = day; m_armed = false; m_done = false; m_resting.Filled = false; m_resting.On = false; }
			if (sandboxBook()) return;   // Coder 2026-11-22: the entry stop is resent every bar of its window (house rule 5); before any position return so Rest() sees the fill
			int pos = StrategyInfo.MarketPosition;
			if (pos != 0) { if (m_entryDay == DateTime.MinValue) m_entryDay = day; sendExits(pos, day); return; }
			m_entryDay = DateTime.MinValue;
			if (m_armed || m_done || rollOn(1) || !IsRth()) return;
			SessionStats s = Session;
			if (!(s.priorRthClose > 0) || !(s.rthOpen > 0)) return;
			double gap = (s.rthOpen - s.priorRthClose) / s.priorRthClose;
			if (Math.Abs(gap) < 0.004) return;
			TimeSpan tod = sessionClock(Bars.Time[0]);
			if (tod < m_rthStart.Add(TimeSpan.FromMinutes(15)) || tod > m_rthValueEnd.Subtract(TimeSpan.FromMinutes(30))) return;
			double atr = averageTrueRange(Bars, 14);
			if (!(atr > 0)) return;
			bool up = gap > 0;
			m_side = up ? -1 : 1;
			double tick = orderTick();
			m_stop = roundPx(EPriceRole.Stop, !up, up ? s.rthHigh + tick : s.rthLow - tick);   // GX spec rev 1.4 §4.14.4 step 2: the structural stop beyond today's RTH extreme, rounded away from the entry
			double structural = m_stop;
			double floor = Math.Max(atr, floorTicks() * tick);
			if (up && m_stop - s.priorRthClose < floor) m_stop = s.priorRthClose + floor;
			if (!up && s.priorRthClose - m_stop < floor) m_stop = s.priorRthClose - floor;
			m_stop = roundPx(EPriceRole.Stop, !up, m_stop);   // step 3: the floored stop re-rounded
			// The protective stop sent with the entry is the exit for that side (the short's buy-to-cover stop on an up gap; it was the
			// long's sell stop before, which protected nothing).
			m_restPx = roundPx(EPriceRole.StopEntry, !up, up ? s.priorRthClose - tick : s.priorRthClose + tick);   // GX spec rev 1.4 §4.14.4 step 1: the stop entry the harder way
			// pr191-sizing-followup §4.7: the #159 sizer at the resting entry price with the protective stop m_stop (was a fixed 1). q 0 skips
			// the day's setup; proposeSize wrote the rate-limited "size 0 (<cap>)" line.
			if (!stopsOk(!up, m_restPx, structural, m_stop)) { m_done = true; return; }   // step 4: StopOk on both (stop-beyond-entry line with the rule and risk$/ct)
			m_restQty = proposeSize(m_side, m_restPx, m_structural, m_stop);   // step 6: the rounded structural and widened stops
			if (m_restQty < 1) { m_done = true; return; }
			m_restBuy = !up; m_resting.On = true;
			if (up) { (entryOpen() ? m_se : null)?.Send(m_restPx, m_restQty); m_ss.Send(m_stop); } else { (entryOpen() ? m_le : null)?.Send(m_restPx, m_restQty); m_ls.Send(m_stop); }
			m_armed = true;
		}
		private void sendExits(int pos, DateTime day)
		{
			TimeSpan tod = sessionClock(Bars.Time[0]);
			if (day != m_entryDay && IsRth() && tod <= m_rthStart.Add(TimeSpan.FromMinutes(1)))
			{
				if (pos > 0) m_lx.Send(); else m_sx.Send();
				return;
			}
			if (pos > 0) m_ls.Send(m_stop); else m_ss.Send(m_stop);
		}
		private int floorTicks()
		{
			return optionalCostFloor(1);   // T-C2/T-C3: Ettienne 2026-12-20 (all signals): no cost row = one Warning, floor 0, stop unchanged; any other unknown floor: Error + throw unknown-field:cost (no return-1 fallback)
		}

		private DateTime m_bookDay = DateTime.MinValue;
		private bool sandboxBook()
		{
			DateTime bookDay = tradingDayKey(Bars.Time[0]);   // Analyst MC17 (A2-32/A2-35): one trade per anchor per day, so a fill on an earlier
			if (bookDay != m_bookDay) { m_bookDay = bookDay; m_resting.Filled = false; m_resting.SeenEntries = 0; }   // trading day never blocks today (Rest returned Done forever)
			int anchor = 0;
			bool window = !gxPastFlatCutoff(-1)
				&& IsRth() && sessionClock(Bars.Time[0]) <= m_rthValueEnd.Subtract(TimeSpan.FromMinutes(30));   // the stop is live until RthValueEnd - 30 min
			ERestStep step = m_resting.Step(anchor, window);
			if (step == ERestStep.Done) { m_done = true; return true; }
			if (step != ERestStep.Resend) return false;
			if (m_restBuy)
			{
				(entryOpen() ? m_le : null)?.Send(m_restPx, m_restQty); m_ls.Send(m_stop);
			}
			else
			{
				(entryOpen() ? m_se : null)?.Send(m_restPx, m_restQty); m_ss.Send(m_stop);
			}
			return true;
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