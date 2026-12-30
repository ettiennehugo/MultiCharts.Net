// ## 1. Identity
// Catalogue ID: A2-52
// ID mapping: A2-52 -> _A2_52_TimeConfirmedOpening.Strategy.CS (class _A2_52_TimeConfirmedOpening).
// Name: A2-52 time-confirmed opening range
// Header version: 1
// Rules version: catalogue specification under the A2-52 heading, rewritten 2026-11-15.
// Study class: _A2_52_TimeConfirmedOpening
// File: sandbox/_A2_52_TimeConfirmedOpening.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/trading-idea-catalogue.md, the A2-52 heading and its Analyst 2 specification.
// Taken from the source: the entry, the filters, the stop, the target and the time exit named there.
// Research assumption: ASSUMPTION: The opening range is the first 15 minutes after RthStart. A_up is ORH plus 0.5 times the range and A_dn is ORL minus 0.5 times the range. ASSUMPTION: eight consecutive 1-minute closes is the half-of-15 hold. The entry window ends at RthStart plus 2 hours. The pivot band is DPP plus or minus the absolute pivot differential of the prior RTH. A long requires the prior close at or above the band low and the current RTH low still above that band. The failure exit (flat when open profit is not positive 15 minutes after entry) is not a GX time stop, because a GX time stop exits a winner too.
//
// ## 3. Hypothesis
// Mechanism: the catalogue entry. This file does not add a claim beyond that entry.
// Link: specs/trading-idea-catalogue.md, the A2-52 heading. Do not paste the entry.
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
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it (catalogue 2.1, early closes included); evening-session entries are allowed.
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
// Exit orders: sendExits. Protective stop at the far side of the opening range, target one times the opening range, flat at the session value end, and a market exit when 15 closed bars have passed and the open profit is not positive.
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
// Other: ASSUMPTION: The opening range is the first 15 minutes after RthStart. A_up is ORH plus 0.5 times the range and A_dn is ORL minus 0.5 times the range. ASSUMPTION: eight consecutive 1-minute closes is the half-of-15 hold. The entry window ends at RthStart plus 2 hours. The pivot band is DPP plus or minus the absolute pivot differential of the prior RTH. A long requires the prior close at or above the band low and the current RTH low still above that band. The failure exit (flat when open profit is not positive 15 minutes after entry) is not a GX time stop, because a GX time stop exits a winner too.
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
// logSignal tag: A2-52
// Skip / flatten lines: the trace strings in this file.
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay.
// Market tag: futures-only
// ASSUMPTION: The opening range is the first 15 minutes after RthStart. A_up is ORH plus 0.5 times the range and A_dn is ORL minus 0.5 times the range. ASSUMPTION: eight consecutive 1-minute closes is the half-of-15 hold. The entry window ends at RthStart plus 2 hours. The pivot band is DPP plus or minus the absolute pivot differential of the prior RTH. A long requires the prior close at or above the band low and the current RTH low still above that band. The failure exit (flat when open profit is not positive 15 minutes after entry) is not a GX time stop, because a GX time stop exits a winner too.
// IOG is disabled.


using System;
using PowerLanguage.Function;
namespace PowerLanguage.Strategy
{
	[IOGMode(IOGMode.Disabled)]
	public class _A2_52_TimeConfirmedOpening : _VolumeProfileFuturesBase
	{
		private IOrderMarket m_le, m_se, m_lx, m_sx;
		private IOrderPriced m_ls, m_ss, m_lt, m_st;
		private DateTime m_day = DateTime.MinValue;
		private double m_orh = double.NaN, m_orl = double.NaN, m_stop, m_target;
		private int m_hold, m_entryBar, m_side;
		private bool m_done;
		private readonly RestingEntry m_resting; private double m_restPx; private bool m_restBuy; private int m_restQty = 1;
		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }
		public _A2_52_TimeConfirmedOpening(object _ctx) : base(_ctx) { m_resting = new RestingEntry(this); NoEntryMinutesBeforeFlat = 25; SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault; }
		protected override void Create()
		{
			base.Create(); RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A252LE", EOrderAction.Buy));
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A252SE", EOrderAction.SellShort));
			m_lx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "A252LX", EOrderAction.Sell, OrderExit.FromAll));
			m_sx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "A252SX", EOrderAction.BuyToCover, OrderExit.FromAll));
			m_ls = OrderCreator.Stop(new SOrderParameters(Contracts.Default, "A252LS", EOrderAction.Sell, OrderExit.FromAll));
			m_ss = OrderCreator.Stop(new SOrderParameters(Contracts.Default, "A252SS", EOrderAction.BuyToCover, OrderExit.FromAll));
			m_lt = OrderCreator.Limit(new SOrderParameters(Contracts.Default, "A252LT", EOrderAction.Sell, OrderExit.FromAll));
			m_st = OrderCreator.Limit(new SOrderParameters(Contracts.Default, "A252ST", EOrderAction.BuyToCover, OrderExit.FromAll));
		}
		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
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
			if (day != m_day) { m_day = day; m_done = false; m_resting.Filled = false; m_resting.On = false; m_hold = 0; m_orh = m_orl = double.NaN; }
			int pos = StrategyInfo.MarketPosition;
			if (pos != 0) { sendExits(pos); return; }
			if (sandboxBook()) return;
			if (m_done || rollOn(1) || !IsRth()) return;
			TimeSpan tod = sessionClock(Bars.Time[0]);
			TimeSpan orEnd = m_rthStart.Add(TimeSpan.FromMinutes(15));
			if (tod > m_rthStart && tod <= orEnd)
			{
				if (double.IsNaN(m_orh)) { m_orh = Bars.High[0]; m_orl = Bars.Low[0]; }
				else { m_orh = Math.Max(m_orh, Bars.High[0]); m_orl = Math.Min(m_orl, Bars.Low[0]); }
				return;
			}
			if (tod < orEnd || tod > m_rthStart.Add(TimeSpan.FromHours(2))) return;
			double w = m_orh - m_orl;
			if (!(w > 0)) return;
			SessionStats s = Session;
			double dpp = (s.priorRthHigh + s.priorRthLow + s.priorRthClose) / 3.0;
			double half = Math.Abs(dpp - (s.priorRthHigh + s.priorRthLow) / 2.0);
			bool longOk = s.priorRthClose >= dpp - half && !(s.rthLow > 0 && s.rthLow < dpp - half);
			bool shortOk = s.priorRthClose <= dpp + half && !(s.rthHigh > dpp + half);
			bool up = Bars.Close[0] >= m_orh + 0.5 * w;
			bool dn = Bars.Close[0] <= m_orl - 0.5 * w;
			if (up && longOk) m_hold = m_hold > 0 ? m_hold + 1 : 1;
			else if (dn && shortOk) m_hold = m_hold < 0 ? m_hold - 1 : -1;
			else m_hold = 0;
			if (Math.Abs(m_hold) < 8) return;
			bool buy = m_hold > 0;
			double entry = Bars.Close[0];
			m_stop = widen(buy, entry, buy ? m_orl - orderTick() : m_orh + orderTick());   // GX spec rev 1.4 §4.14.4 steps 2-4 (market entry at the close)
			m_target = roundPx(EPriceRole.Target, buy, buy ? entry + w : entry - w);   // GX spec rev 1.4 §4.14.4 step 5: away from the entry
			if (!sized(entry, m_stop)) { m_done = true; return; }
			m_side = buy ? 1 : -1; m_entryBar = Bars.CurrentBar;
			if (buy) { (entryOpen() ? m_le : null)?.Send(m_q); m_ls.Send(m_stop); } else { (entryOpen() ? m_se : null)?.Send(m_q); m_ss.Send(m_stop); }
		}
		private void sendExits(int pos)
		{
			TimeSpan tod = sessionClock(Bars.Time[0]);
			bool flat = flatByDue(-1, out _);
			double openPts = (Bars.Close[0] - StrategyInfo.AvgEntryPrice) * pos;
			bool failed = Bars.CurrentBar - m_entryBar >= 15 && openPts <= 0;
			if (flat || failed) { if (pos > 0) m_lx.Send(); else m_sx.Send(); return; }
			if (pos > 0) { m_ls.Send(m_stop); m_lt.Send(m_target); }
			else { m_ss.Send(m_stop); m_st.Send(m_target); }
		}
		private DateTime m_bookDay = DateTime.MinValue;
		private bool sandboxBook()
		{
			DateTime bookDay = tradingDayKey(Bars.Time[0]);   // Analyst MC17 (A2-32/A2-35): one trade per anchor per day, so a fill on an earlier
			if (bookDay != m_bookDay) { m_bookDay = bookDay; m_resting.Filled = false; m_resting.SeenEntries = 0; }   // trading day never blocks today (Rest returned Done forever)
			bool window = !gxPastFlatCutoff(-1);
			ERestStep step = m_resting.Step(0, window);
			if (step == ERestStep.Done) { m_done = true; return true; }
			return false;
		}
		// #159 / T-SR2: the shared sizer's q for the pending entry (0 = skip; proposeSize writes the rate-limited "size 0 (<cap>)" line).
		private int m_q;
		private bool sized(double entry, double stop) { if (double.IsNaN(stop)) { m_q = 0; return false; } m_q = proposeSize(entry > stop ? 1 : -1, entry, m_structural, stop); return m_q >= 1; }   // GX spec rev 1.4 §4.14.4 steps 4 and 6: a NaN stop (stopsOk failed) is never sized; proposeSize gets the rounded structural and widened stops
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
