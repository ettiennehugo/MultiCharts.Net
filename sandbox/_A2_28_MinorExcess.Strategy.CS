// ## 1. Identity
// Catalogue ID: A2-28
// ID mapping: A2-28 -> _A2_28_MinorExcess.Strategy.CS (class _A2_28_MinorExcess).
// Name: A2-28 minor-component excess rejection
// Header version: 1
// Rules version: catalogue text, coded 2026-11-15 after main 9107598.
// Study class: _A2_28_MinorExcess
// File: sandbox/_A2_28_MinorExcess.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/trading-idea-catalogue.md heading for A2-28.
// Taken from the source: the Rules or Analyst 2 specification under that heading.
// Research assumption: ASSUMPTION: Prior-session mixture is ProfileMixture K<=2 on SessionBars of the previous RTH day. The minor component is the smaller weight. Two contracts (coding-plan decision 10): GX takes 50 percent at the void minimum (the lowest-volume price between the two means) when it lies before the major mean, and the final target is the major mean, in points from the signal close. The 5-minute confirmation reads closed Data2 5-minute bars (long confirms back above mu_minor + sd_minor, short back below mu_minor - sd_minor). The 1.2 ATR cap is applied to the structural stop before exitPlan. ATR5 is averageTrueRange(Bars, 14) on the 1-minute chart. The trigger is a later 1-minute close beyond the high (long) or low (short) of the second 5-minute bar that closed back through the edge.
//
// ## 3. Hypothesis
// Mechanism: the catalogue entry. This file does not add a claim beyond that entry.
// Link: specs/trading-idea-catalogue.md, the A2-28 heading. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: the catalogue rule, on a closed bar.
// Management: two contracts (coding-plan decision 10): T1 (50 percent) at the void minimum, the other lot at mu_major. When the void is not between the entry and mu_major, T1 is the midpoint of entry and mu_major rounded to the tick (owner decision 2026-11-22 16:39 CT: "A2-28: use T1 halfway between entry and mu_major when the void is behind entry"). After T1 the runner's stop moves to entry (GX BreakEven AfterT1; owner decision 2026-11-22 15:18 CT: "Yes, move A2-28's runner stop to entry after T1").
// Exit: see section 13.
//
// ## 5. Timing
// Signal evaluated: closed bar only, after base.CalcBar.
// Order sent: market next bar when this file trades.
// Can fill: the next bar. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one.
// Re-entry: one attempt per session where the file trades.
// Same session after a stop: no new entry that session.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: ES or NQ as the catalogue says. Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 5-minute.
// Data1: 1-minute unless section 22 says daily. Tests use data through 2024-12-31 only.
// Data2: the same instrument on 5-minute bars (owner rule: Data2 = native timeframe). CalcBar reads closed Data2 bars only, through HtfClosedBar.
// Further series: Not applicable
// Warmup: the statistic named in the rule.
//
// ## 9. Entry and filters
// All of these must be true: the catalogue setup, and a sizer q of at least 1 when an order is sent.
// Skip when: the statistic is not ready, or the sizer returns q 0.
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it (catalogue 2.1, early closes included); evening-session entries are allowed.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = min(qA, qR, qV) (programme overview §7.8.1), or FixedContracts in the mechanics mode (section 17). Every entry order sends q; GX plans q lots.
// Risk limit: qR keeps q x the stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a rate-limited "size 0 (<cap>)" line, never a forced 1.
// Size is never shrunk to fit a stop: yes.
//
// ## 11. Orders, execution, and costs
// Entry order: the order name in Create, when this file trades.
// Exit orders: see section 13.
// Fill assumption: next bar for a market order. IOG is off.
// Costs: MultiCharts commission and slippage. This file does not set a fee or a slippage number.
//
// ## 12. Trade management
// While open: exitBar, or sendExits, as section 13 says.
//
// ## 13. Exits
// Exit orders: GX exitPlan on the entry bar and exitBar on each later closed bar. sendExits is not used.
// Hard stop: the catalogue stop when this file trades.
// Target: the catalogue target when GX or sendExits names one.
// Time exit: the catalogue flat time.
// Invalidation: the catalogue skip.
//
// ## 14. Regimes
// Suitable: the catalogue window.
// Unsuitable: outside that window.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase
// Engines enabled: those set in Create or StartCalc.
// Engine settings enabled: set in code. RollDetection = Table (the CME roll-date table from the Data1 profile, contract years 2000-2035, RollTableFromProfile; Off on a non-futures symbol). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders from a closed bar.
// Repaint: Not applicable.
// Survivorship: Not applicable
// Rolls: RollDetection Table (CME roll-date table) where this file trades.
// Data quality: Not yet verified on a chart.
// Other: ASSUMPTION: Prior-session mixture is ProfileMixture K<=2 on SessionBars of the previous RTH day. The minor component is the smaller weight. Two contracts (coding-plan decision 10): GX takes 50 percent at the void minimum (the lowest-volume price between the two means) when it lies before the major mean, and the final target is the major mean, in points from the signal close. The 5-minute confirmation reads closed Data2 5-minute bars (long confirms back above mu_minor + sd_minor, short back below mu_minor - sd_minor). The 1.2 ATR cap is applied to the structural stop before exitPlan. ATR5 is averageTrueRange(Bars, 14) on the 1-minute chart. The trigger is a later 1-minute close beyond the high (long) or low (short) of the second 5-minute bar that closed back through the edge.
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
// Interactions: the flat-by cutoff (FlatBy, early-close aware); entries GX holds overnight (SessionExit HoldOvernight) are not blocked.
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
// journalArm name: the entry order name, when an entry is sent.
// logSignal tag: A2-28
// Skip / flatten lines: the trace strings in the file.
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay.
// ASSUMPTION: Prior-session mixture is ProfileMixture K<=2 on SessionBars of the previous RTH day. The minor component is the smaller weight. Two contracts (coding-plan decision 10): GX takes 50 percent at the void minimum (the lowest-volume price between the two means) when it lies before the major mean, and the final target is the major mean, in points from the signal close. The 5-minute confirmation reads closed Data2 5-minute bars (long confirms back above mu_minor + sd_minor, short back below mu_minor - sd_minor). The 1.2 ATR cap is applied to the structural stop before exitPlan. ATR5 is averageTrueRange(Bars, 14) on the 1-minute chart. The trigger is a later 1-minute close beyond the high (long) or low (short) of the second 5-minute bar that closed back through the edge.
// IOG is disabled.


using System;
using System.Collections.Generic;
using PowerLanguage.Function;

namespace PowerLanguage.Strategy
{
	[IOGMode(IOGMode.Disabled)]
	public class _A2_28_MinorExcess : _VolumeProfileFuturesBase
	{
		private IOrderMarket m_le, m_se;
		private DateTime m_day = DateTime.MinValue;
		private double m_muMinor, m_sdMinor, m_muMajor, m_edge, m_extreme;
		private int m_side, m_back;
		private bool m_done, m_inMinor;
		private double m_trig = double.NaN, m_void = double.NaN;   // the 1-minute trigger level; the density minimum between the components (T1)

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

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		public _A2_28_MinorExcess(object _ctx) : base(_ctx) { m_resting = new RestingEntry(this); NoEntryMinutesBeforeFlat = 25; Gate = EEntryGate.Off; ExitMode = EGxPreset.Off; SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault; }

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			ProfileStats.enabled = true;
			GxOrderPrefix = "A228"; createGxOrders();
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A228LE", EOrderAction.Buy));
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A228SE", EOrderAction.SellShort));
		}

		protected override void StartCalc() {
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			entryGateNeeds(Gate, false);   // before base.StartCalc: the gate input decides which engines start (T-SR1 SR-3 home)

		if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
 m_nativeTime = DateTime.MinValue; DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc(); m_muMinor = double.NaN; m_void = double.NaN; }


		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (sandboxBook()) return;
			if (!IsExist(2)) { logMissingData("Data2"); return; }
			exitBar();
			DateTime day = GlobexDate(Bars.Time[0]);
			if (day != m_day) { m_day = day; m_done = m_inMinor = false; m_side = m_back = 0; m_extreme = double.NaN; m_trig = double.NaN; loadPrior(day); }
			if (StrategyInfo.MarketPosition != 0 || m_done || double.IsNaN(m_muMinor) || !IsRth()) return;
			// Coder 2026-11-22: long (minor below major, m_side = 1) trades down into the minor (low <= mu + sd) and confirms back above
			// mu + sd; short mirrors at mu - sd (catalogue short case). The signs were swapped, so each side tested the other side's edge.
			double edge = m_muMinor + m_side * m_sdMinor;
			bool inside = m_side > 0 ? Bars.Low[0] <= edge : Bars.High[0] >= edge;
			if (inside) { m_inMinor = true; m_extreme = double.IsNaN(m_extreme) ? (m_side > 0 ? Bars.Low[0] : Bars.High[0]) : (m_side > 0 ? Math.Min(m_extreme, Bars.Low[0]) : Math.Max(m_extreme, Bars.High[0])); }
			step5(edge);
		}

		private void step5(double edge)
		{
			// Coder 2026-11-22: the 5-minute confirmation reads the closed Data2 5-minute bars (owner rule: Data2 = native timeframe).
			// The second 5-minute close back through the edge sets the trigger at that bar's high (long) or low (short), and every later
			// 1-minute close is tested against it (the catalogue's 1m trigger).
			if (newNativeBar() && nativeReady(1))
			{
				double o, h, l, c, v; nativeBar(0, out o, out h, out l, out c, out v);
				bool back = m_side > 0 ? c > edge : c < edge;
				m_back = m_inMinor && back ? m_back + 1 : 0;
				if (m_back == 2) m_trig = m_side > 0 ? h : l;
				else if (m_back == 0) m_trig = double.NaN;
				return;   // the bar that closes the 5-minute bar is not its own trigger
			}
			if (!double.IsNaN(m_trig) && (m_side > 0 ? Bars.Close[0] > m_trig : Bars.Close[0] < m_trig)) { m_trig = double.NaN; enter(); }
		}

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

		private void enter()
		{
			double tick = orderTick();
			double atr = averageTrueRange(Bars, 14);
			if (!(atr > 0) || double.IsNaN(m_extreme)) { logSkip("warm-up", "atr(" + atr + ") extreme(" + m_extreme + ")"); m_done = true; return; }
			double entry = Bars.Close[0];
			double structural = m_side > 0 ? m_extreme - tick : m_extreme + tick;
			double cap = entry - m_side * 1.2 * atr;
			if (m_side * (entry - structural) > m_side * (entry - cap)) structural = cap;
			structural = roundPx(EPriceRole.Stop, m_side > 0, structural);   // GX spec rev 1.3 §4.14.4 step 2: the structural stop rounded away from the entry
			double floor = optionalCostFloor(1) * tick, widened = structural;
			if (m_side * (entry - structural) < floor) widened = entry - m_side * floor;
			widened = roundPx(EPriceRole.Stop, m_side > 0, widened);   // step 3: the widened stop re-rounded
			if (!stopsOk(m_side > 0, entry, structural, widened)) { m_done = true; return; }   // step 4: stop-beyond-entry (the day is used, as a size-0 skip)
			if (!sized(entry, widened)) { if (journalOn()) trace(ETraceLevel.Journal, "A2-28 skip: sizer q 0"); m_done = true; return; }
			string name = m_side > 0 ? "A228LE" : "A228SE";
			armGx(m_side > 0, entry, widened, m_muMajor, -1, name);
			if (m_side > 0) { if (hostGate(true)) m_le.Send(m_q); } else { if (hostGate(false)) m_se.Send(m_q); }
		}

		private void loadPrior(DateTime day)
		{
			m_muMinor = double.NaN; m_side = 0; m_void = double.NaN;
			DateTime prev = DateTime.MinValue;
			int maxAgo = Math.Min(2000, Bars.CurrentBar);
			for (int ago = 0; ago < maxAgo; ago++)
			{
				RingBar rb = ringBarOf(1, ago);
				if (rb.tradingDay < day && rb.tradingDay != DateTime.MinValue) { prev = rb.tradingDay; break; }
			}
			if (prev == DateTime.MinValue) return;
			List<RingBar> bars = SessionBars(prev, true);
			if (bars == null || bars.Count < 30) return;
			double[] p, v;
			if (!_ProfileStats.Histogram(bars, null, tickSize(), 2, out p, out v)) return;
			ProfileMixtureResult mix = _ProfileStats.ProfileMixture(p, v, 2, _ProfileStats.MixtureSeed(prev), EGmmNeff.Bars, bars.Count, tickSize());
			if (mix == null || mix.K != 2) return;
			int minor = mix.pi[0] <= mix.pi[1] ? 0 : 1;
			int major = 1 - minor;
			if (mix.pi[minor] > 0.30) return;
			m_muMinor = mix.mu[minor]; m_sdMinor = mix.sd[minor]; m_muMajor = mix.mu[major];
			// Coder 2026-11-22 (Analyst native retest of #152: both lots always exited together, 0 partials): T1 is the mixture's density
			// minimum between the two components (ProfileMixture voidPrice, the GMM void). The raw tick histogram's lowest-volume row (ties
			// to the lowest price) sat at a thin row at or behind the entry, so T1 was never ahead of the entry and GX fell back to
			// SingleTarget on every trade.
			if (mix.voidPrice.Length > 0 && !double.IsNaN(mix.voidPrice[0])) m_void = mix.voidPrice[0];
			m_side = mix.mu[minor] < mix.mu[major] ? 1 : -1;
		}

		// #159 / T-SR2: the shared sizer's q for the pending entry (0 = skip; proposeSize writes the rate-limited "size 0 (<cap>)" line).
		private int m_q;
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
		private bool sized(double entry, double stop) { if (double.IsNaN(stop)) { m_q = 0; return false; } m_q = proposeSize(entry > stop ? 1 : -1, entry, m_structural, stop); return m_q >= 1; }   // GX spec rev 1.3 §4.14.4 steps 4 and 6: a NaN stop (stopsOk failed) is never sized; proposeSize gets the rounded structural and widened stops

		private void armGx(bool longSide, double entry, double stop, double target, int flatHHMM, string name)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			target = roundPx(EPriceRole.Target, longSide, target);   // GX spec rev 1.3 §4.14.4 step 5: the target rounded away from the entry
			// Coder 2026-11-22 (catalogue: "Target: mu_major (T1 50% at the void minimum)"): 2 lots, T1 1 lot at the void minimum when it
			// lies between the entry and mu_major, the other lot at mu_major.
			double t1 = longSide ? m_void - entry : entry - m_void, fin = Math.Abs(target - entry);
			bool scale = !double.IsNaN(m_void) && t1 > 0 && t1 < fin;
			string t1Src = "void";
			if (!scale)
			{   // Owner 2026-11-22 16:39 CT: "A2-28: use T1 halfway between entry and mu_major when the void is behind entry"
				t1 = _ExitEngine.MidT1Points(longSide, entry, target, orderTick());
				scale = !double.IsNaN(t1) && t1 > 0 && t1 < fin;
				t1Src = "mid";
			}
			// Coder 2026-11-22 (Analyst #152 recheck): one line per trade at entry with every level the plan uses.
			if (journalOn()) trace(ETraceLevel.Journal, "A2-28 plan " + (longSide ? "long" : "short") + " entry " + entry.ToString("0.00") + " stop " + stop.ToString("0.00")
				+ " muMinor " + m_muMinor.ToString("0.00") + " sdMinor " + m_sdMinor.ToString("0.00") + " void " + m_void.ToString("0.00") + " muMajor " + target.ToString("0.00")
				+ (scale ? " T1 " + (longSide ? entry + t1 : entry - t1).ToString("0.00") + " source " + t1Src + " (1 lot, then the runner's stop to entry)" : " T1 none: void not between the entry and mu_major and mu_major under 2 ticks away, both lots at mu_major"));
			GxConfig.TargetMode = scale ? ETargetMode.ScaleOutThenRunner : ETargetMode.SingleTarget;
			GxConfig.T1Unit = ETriggerUnit.Points; GxConfig.T1Value = scale ? t1 : 0; GxConfig.T1ScalePct = 0.5;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			GxConfig.FinalTargetValue = fin;
			GxConfig.BreakEven = scale ? EBreakEven.AfterT1 : EBreakEven.Off;   // Owner 2026-11-22 15:18 CT: "Yes, move A2-28's runner stop to entry after T1" (as A2-45)
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = flatHHMM;
			GxConfig.TimeStopBars = 0;
			GxConfig.TimeStopMinutes = 0;
			GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;
			ExitMarket mkt = new ExitMarket();
			mkt.Tick = orderTick();
			try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			mkt.EntryStop = stop;
			mkt.SignalLow = Bars.Low[0]; mkt.SignalHigh = Bars.High[0];
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = 1; mkt.ResolutionLabel = "1 min";
			exitPlan(longSide, entry, stop, m_q, mkt, name);   // T-SR2: the plan covers the q lots sent with Send(q)
		}

		// Coder 2026-11-22 (Analyst native retest of #152: A2-11 / A2-32 entries filled after the 15:55 ET flat-by cutoff): a study whose
		// position is flat by the session cutoff sends no entry on or after the cutoff bar (session end minus 5 minutes, early-close
		// aware) until 18:00 ET. Entries that GX holds overnight (SessionExit HoldOvernight) are not blocked.
		private DateTime m_cutoffLogDay = DateTime.MinValue;
		// Coder 2026-11-22 (owner 22:50 CT): catalogue 2.1 "no new entries after 15:30" as the NoEntryMinutesBeforeFlat input (default 25; 0 = off).
		private bool entryCutoff()
		{
			if (GxConfig.SessionExit == ESessionExit.HoldOvernight || !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat)) return false;   // #146 date-aware cutoff
			DateTime day = GlobexDate(Bars.Time[0]);
			if (day != m_cutoffLogDay) { m_cutoffLogDay = day; if (journalOn()) trace(ETraceLevel.Journal, "entry blocked: " + gxEntryCutoffNote(-1, NoEntryMinutesBeforeFlat)); }
			noteSkip("entry window (flat-by)");
			return true;
		}
		private bool hostGate(bool buy)
		{
			if (entryCutoff()) return false;   // Coder 2026-11-22: no entry on or after the flat-by cutoff bar (it would fill after the cutoff)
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
			}
			else
			{
			}
			return true;
		}

	}
}