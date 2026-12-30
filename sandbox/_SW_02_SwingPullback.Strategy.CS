// ## 1. Identity
// Catalogue ID: SW-02
// ID mapping: SW-02 → _SW_02_SwingPullback.Strategy.CS (class _SW_02_SwingPullback). SwingPullback names the RSI(2) dip with the swing-low AVWAP filter.
// Name: Swing pullback
// Header version: 1
// Rules version: catalogue v2.7 AVWAP-filter arm, as implemented by docs/engines-manual.md §3.5 (example 16)
// Study class: _SW_02_SwingPullback
// File: sandbox/_SW_02_SwingPullback.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/trading-idea-catalogue.md, heading "SW-02 · RSI(2) dip-buy". The code is engines-manual example 16.
// Taken from the source: close above the 200-day average and RSI(2) under 10 buys; exit when the close is above the 5-day average or after 5 bars. The filter variant also requires the close above the latest swing-low AVWAP. Disaster stop 3 × ATR(20).
// Research assumption: the RSI is Cutler's simple-average RSI, labelled in the method, not Wilder's. The default filter is the swing-low AVWAP. Composite uses _VolumeProfileBase.Composite. The buy is at the signal close for the next bar's open.
//
// ## 3. Hypothesis
// Mechanism: a short-term oversold dip in an index that is still above its long average tends to revert. The AVWAP filter tries to keep the dip on the side of the last swing-low cohort. The catalogue grades the filter as a hypothesis.
// Link: specs/trading-idea-catalogue.md, heading "SW-02 · RSI(2) dip-buy with a profile/AVWAP location filter"
//
// ## 4. Trade walkthrough
// Trigger: on a daily close, if the close is above the 200-bar average, RSI(2) is under 10, and the close is above the latest valid swing-low AVWAP, buy the next bar.
// Management: the disaster stop stays 3 × ATR(20) under the signal close, floored at 14 ticks.
// Exit: the stop, a close above the 5-bar average, or the fifth daily bar after the entry bar.
//
// ## 5. Timing
// Signal evaluated: closed bar only, after base.CalcBar, once CurrentBar is past the 200-bar average.
// Order sent: MarketNextBar SW02LE. The stop is SW02LS. The time or average exit is MarketNextBar SW02LX.
// Can fill: the next daily bar's open.
//
// ## 6. Position and re-entry
// Position: flat or one long. No scale-in and no short.
// Re-entry: a later day can enter after the position is flat.
// Same session after a stop: a daily bar is the session. The next bar may enter if the rules pass. A roll bar does not.
//
// ## 7. Instruments
// Typical: MES and MNQ, also GC. The daily bar is Data2. This file is written for @ES.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = daily.
// Data1: @ES 1-minute, RTH session template, dxFeed continuous unadjusted.
// Data2: @ES daily, same symbol. The average, RSI, ATR, and hold are daily bars. Roll gaps sit inside the 200-bar average.
// Further series: Not applicable. The swing-low AVWAP is built on Data2.
// Warmup: 201 daily bars before an entry is considered (CurrentBar > smaLong + 1).
// Tests use daily data through 2024-12-31 only.
//
// ## 9. Entry and filters
// All of these must be true: flat; not a roll bar; close above the 200-bar average; RSI(2) under 10; if the filter is on, a valid swing-low AVWAP exists and the close is above it; ATR(20) is positive; the widened stop fits the 1% budget.
// Skip when: the AVWAP is missing or the close is not above it (logSignal false); the sizer returns q 0.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = min(qA, qR, qV) (programme overview §7.8.1), or FixedContracts in the mechanics mode (section 17). Every entry order sends q; GX plans q lots.
// Risk limit: qR keeps q x the stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a rate-limited "size 0 (<cap>)" line, never a forced 1.
// Size is never shrunk to fit a stop: yes.
//
// ## 11. Orders, execution, and costs
// Entry order: MarketNextBar SW02LE.
// Exit orders: MarketNextBar SW02LX; Stop SW02LS.
// Fill assumption: next bar's open. The stop is sent on the signal bar, but the stored stop is measured from the signal close.
// Costs: the example assumes the ES research round trip of $17.00 ($2.25 commission and $6.25 slippage per side) set in MultiCharts, not in this file. The catalogue's market is MES. Not yet verified
//
// ## 12. Trade management
// While open: the stop is re-sent. The average exit and the five-bar exit are checked on each close.
//
// ## 13. Exits
// Hard stop: signal close minus max(3 × ATR(20), 14 ticks).
// Target: Not applicable. The 5-bar average is an exit, not a limit target.
// Time exit: five daily bars after the entry bar, counted with CurrentBar.
// Invalidation: a roll bar does not enter. An open trade is not flattened by the roll.
//
// ## 14. Regimes
// Suitable: a daily uptrend (close above the 200-bar average) with a short-term dip.
// Unsuitable: close at or below the 200-bar average, and a close that is not above the swing-low AVWAP.
//
// ## 15. Dependencies
// Base class: _VolumeProfileBase
// Engines enabled: M-AVWAP with AvwapEvents = SwingLow. That anchor turns price action on for Data1.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, contract years 2000-2035, RollTableFromProfile; Off on a non-futures symbol). AvwapLimits.maxAgeSessions = 60.
//
// ## 16. Pitfalls
// Lookahead: the averages, RSI and ATR use bars that have closed, including the signal bar, and the order is for the next bar. The AVWAP is the latest valid swing-low anchor.
// Repaint: Not applicable. The anchor is used from the manager's latest valid value.
// Survivorship: Not applicable
// Rolls: Table (CME roll-date table). A roll bar does not enter. An unadjusted splice still sits inside the 200-bar average.
// Data quality: an RTH daily template is required. A 24-hour daily bar is a different series. Not yet verified on a chart.
// Other: RSI here is Cutler's simple average, not Wilder's smoothing.
//
// ## 17. Parameters
// Input: Filter
// Purpose: the location filter on the RSI(2) dip
// Default: Avwap — close must be above the latest valid swing-low AVWAP. This is the previous trade list.
// Units: Not applicable
// Range: Avwap, None, Composite. Any other value throws in StartCalc.
// Effect: None is the unfiltered base (close above the 200-bar average and RSI(2) under 10). Composite also requires the close at or below the prior 20-session composite VAH.
// Interactions: Composite calls _VolumeProfileBase.Composite on Data1. Owner 2026-11-15. That arm turns the own profile engine on. The default Avwap arm does not.
// Fixed or research-tuned: fixed default. None and Composite are the catalogue arms.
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
// Predeclared before any result was read: yes, 2026-11-12. No result for this file has been read. The coded arm is the engines-manual example, not a fitted set.
// catalogue-default: judge this file by its catalogue kill, catalogue §2.3, and the A2 generic kill when the idea is A2-origin. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1% of winning trades is not a whole number, remove K = max(1, ceil(0.01 × the number of winning trades)). If there are no winning trades, remove none. This is the programme overview's proposed rounding, adopted here before any run.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: Not yet verified
// Window used: a run, when one exists, uses data through 2024-12-31 only.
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
// Uncertainty: no run yet; Cutler RSI and the AVWAP filter are example choices; unadjusted daily gaps sit in the 200-bar average; the holdout still sealed.
// No automatic retune. No autonomous live trading. A later parameter change is a new set, written offline.
//
// ## 21. Log diagnostics
// journalArm name: SW02LE
// logSignal tag: SW-02
// Skip / flatten lines: logSignal false when the AVWAP filter blocks; "SW-02" plus "skip: sizer q 0" when the sizer returns q 0.
// How to turn logging on: engines manual §1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: the study's code identifiers are the public class and its constructor. A _TestNN slot is this file with those two tokens renamed to _TestNN. Order names and journal tags stay.
// Convention: fixed example settings stay in the protected config class, the same shape as the engines-manual example. A multi-value choice this file exposes is a nested public enum on its own [Input]. Catalogue arms the example does not code are not added here.
// avwapFilter stays true inside the protected config. It is a bool, not a multi-value input.
// Filter defaults to Avwap, the previous trade list. None and Composite are selectable. Owner 2026-11-15: the composite VAH is _VolumeProfileBase.Composite, not a uniform spread of daily bars. RSI stays Cutler, threshold 10. Wilder RSI and the threshold 5 are not inputs.
using System;
using System.Collections.Generic;
using PowerLanguage.Function;

namespace PowerLanguage.Strategy
{
	public class _SW_02_SwingPullback : _VolumeProfileBase
	{
		/// <summary>Location filter. Avwap is the current arm. None is the RSI base. Composite requires the close at or below the prior 20-day composite VAH.</summary>
		public enum EFilter { Avwap, None, Composite }

		[Input] public EFilter Filter { get; set; }

		protected sealed class Sw02Config
		{
			public int smaLong = 200, smaExit = 5, rsiLength = 2, maxHoldBars = 5, atrLength = 20;
			public double rsiEntry = 10, disasterAtr = 3.0;
			public int compositeDays = 20;
		}
		protected Sw02Config Cfg { get; } = new Sw02Config();

		private IOrderMarket m_le, m_lx;
		private IOrderPriced m_lxStp;
		private double m_stop = double.NaN;
		private int m_entryBar = -1;

		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }
		public _SW_02_SwingPullback(object _ctx) : base(_ctx) { Filter = EFilter.Avwap; SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault; }

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			AvwapEvents = EAvwapAnchor.SwingLow;      // lazy: creates the AVWAP manager; swing anchors force PRICEACTION on (Data1)
			AvwapLimits.maxAgeSessions = 60;          // daily bars: one session per bar
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "SW02LE", EOrderAction.Buy));
			m_lx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "SW02LX", EOrderAction.Sell));
			m_lxStp = OrderCreator.Stop(new SOrderParameters(Contracts.Default, "SW02LS", EOrderAction.Sell, OrderExit.FromAll));
		}

		/// <summary>Owner 2026-11-16: sma(200) reads 200 Data2 bars back, past MaxBarsBack 49, so Data2 closes come from an engine ring on stream 2 (see ringAgo).</summary>
		private RingBar d2Bar(int ago) { return ringAgo(2, ago); }

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			if (!Enum.IsDefined(typeof(EFilter), Filter)) throw new ArgumentException("_SW_02_SwingPullback: Filter is not a defined EFilter");
			if (Filter == EFilter.Composite) { DevelopingSource = EDevelopingSource.Own; DevProfileDataStream = 1; }
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc(); requireRing(2, Math.Max(Cfg.smaLong, Math.Max(Cfg.smaExit, Cfg.rsiLength + 1)) + 2, "SW-02 lookback");   // MaxBarsBack 49: daily history from the ring
			m_stop = double.NaN; m_entryBar = -1;
		}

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

		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			int pos = StrategyInfo.MarketPosition;
			if (pos > 0) m_lxStp.Send(m_stop);
			if (!takeNative() || BarsOfData(2).CurrentBar <= Cfg.smaLong + 1) return;
			double c = BarsOfData(2).Close[0];
			int dailyBar = BarsOfData(2).CurrentBar;
			if (pos > 0)
			{
				if (m_entryBar < 0) m_entryBar = dailyBar;
				if (c > sma(Cfg.smaExit) || dailyBar - m_entryBar >= Cfg.maxHoldBars) m_lx.Send();
				return;
			}
			m_entryBar = -1;
			if (rollOn(1)) return;
			if (!(c > sma(Cfg.smaLong)) || !(rsi(Cfg.rsiLength) < Cfg.rsiEntry)) return;
			double av = double.NaN;
			if (Filter == EFilter.Avwap)
			{
				_AvwapManager mgr = AvwapManager;
				_Avwap a = mgr != null ? mgr.Latest(EAvwapAnchor.SwingLow) : null;
				av = a != null && a.Valid ? a.Value : double.NaN;
				if (double.IsNaN(av) || c <= av) { if (journalOn()) logSignal("SW-02", +1, c, double.NaN, new Dictionary<string, string> { { "avwap", double.IsNaN(av) ? "na" : av.ToString("F2") } }, false); return; }
			}
			else if (Filter == EFilter.Composite)
			{
				VpExtra comp = Composite(1, Cfg.compositeDays);
				double vah = comp != null && comp.vah > 0 ? comp.vah : double.NaN;
				if (double.IsNaN(vah) || c > vah) { if (journalOn()) logSignal("SW-02", +1, c, double.NaN, new Dictionary<string, string> { { "vah", double.IsNaN(vah) ? "na" : vah.ToString("F2") } }, false); return; }
				av = vah;
			}
			double tick = orderTick(), atr = averageTrueRange(BarsOfData(2), Cfg.atrLength);
			if (!(atr > 0)) return;
			double stop = widen(true, c, c - Cfg.disasterAtr * atr);   // GX spec rev 1.4 §4.14.4 steps 2-4: the disaster stop rounded, floored, re-rounded (market entry at the daily close); NaN when refused
			if (double.IsNaN(stop)) return;
			double r = c - stop;
			m_q = proposeSize(1, c, m_structural, stop);   // #159 / T-SR2: the shared sizer; step 6: the rounded stops
			if (m_q < 1) { if (journalOn()) trace(ETraceLevel.Journal, $"SW-02 {Bars.Time[0]:yyyy-MM-dd} skip: sizer q 0 (stop {r / tick:F0} ticks)"); return; }
			m_stop = stop;
			m_le.Send(m_q); m_lxStp.Send(m_stop);
			if (journalOn())
			{
				var ctx = new Dictionary<string, string> { { "filter", Filter.ToString() }, { "rsi2", rsi(Cfg.rsiLength).ToString("F1") }, { "atr20", atr.ToString("F2") }, { "level", Filter == EFilter.None ? "off" : double.IsNaN(av) ? "na" : av.ToString("F2") } };
				journalArm("SW02LE", c, m_stop, double.NaN, ctx);
				logSignal("SW-02", +1, c, m_stop, ctx, true);
			}
		}

		private double sma(int n) { double s = 0; for (int i = 0; i < n; i++) s += d2Bar(i).c; return s / n; }

		/// <summary>Cutler RSI (simple averages) over n closes; 50 when flat.</summary>
		private double rsi(int n)
		{
			double up = 0, dn = 0;
			for (int i = 0; i < n; i++) { double d = d2Bar(i).c - d2Bar(i + 1).c; if (d > 0) up += d; else dn -= d; }
			return up + dn == 0 ? 50.0 : 100.0 * up / (up + dn);
		}

		// #159 / T-SR2: the shared sizer's q (0 = skip; proposeSize writes the rate-limited "size 0 (<cap>)" line).
		private int m_q;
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
