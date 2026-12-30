// ## 1. Identity
// Catalogue ID: DV-08
// ID mapping: DV-08 -> _DV_08_FvgHvnAlignment.Strategy.CS (class _DV_08_FvgHvnAlignment).
// Name: DV-08 FVG and HVN alignment
// Header version: 1
// Rules version: catalogue entry as implemented by the engines-manual worked example. Ported 2026-11-15. The ten sandbox files from PR 124 are not edited.
// Study class: _DV_08_FvgHvnAlignment
// File: sandbox/_DV_08_FvgHvnAlignment.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/trading-idea-catalogue.md heading for DV-08. The code is the engines-manual worked example, renamed to the catalogue file stem.
// Taken from the source: the example's core arm, including its labelled assumptions.
// Research assumption: where the example labels an assumption, that label still applies. GX is not built, so the example's own exit orders remain. The control-arm exit is pending _GenericExit.
//
// ## 3. Hypothesis
// Mechanism: the catalogue entry. This file does not add a claim beyond that entry and the example.
// Link: specs/trading-idea-catalogue.md, the DV-08 heading. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: the worked example's entry, on a closed bar.
// Management: the example's stop, if it has one, re-sent while the position is open. Size stays 1 contract where the example fixes size.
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
// Market tag: both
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
// All of these must be true: the example's entry conditions, and a sizer q of at least 1 when an order is sent.
// Skip when: the example journals a skip, a roll day when the example skips rolls, or the sizer returns q 0.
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
// Uncertainty: no run yet; the example's assumptions; GX is not in the build; the holdout still sealed.
// No automatic retune. No autonomous live trading. A later parameter change is a new set, written offline.
//
// ## 21. Log diagnostics
// journalArm name: the example's entry order name, when it calls journalArm.
// logSignal tag: DV-08
// Skip / flatten lines: the example's trace strings.
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay.
// The worked example class was _Ex33FvgHvnAlignment.
// IOG is disabled. GX exitPlan is not called because _GenericExit is not in this build. The example's own exits remain.

// Manual v4 example 33 - DV-08 Fair Value Gap + heavy-volume alignment as a level layer (bullish side, as catalogued).
// Level: a new bullish FVG on closed 30m bars (Fvgs, minAtrFrac = g x ATR30m; g = 0.25 is a PLACEHOLDER). The level is the FVG start
// edge (high of bar 1, fvgLevel(f, true)) and is kept only if it lies within 0.2 x ATR30m of an HVN edge of the range profile of the
// last 20 closed 30m bars (RangeProfileBars). Entry (DV-03/04 host style): buy limit at the level while the gap is live and untouched,
// valid until the gap fills or expires. Bracket: +/- f x ATR20d, f = 0.10 (catalogue grid point); the stop is widened to the cost floor if narrower; skipped only on a sizer q of 0.
// Chart: Data1 = 1-minute. Data2 = 30-minute. Features: F-FVG (Fvgs, FvgDetector.NewThisBar/Live, fvgLevel -> LevelRef),
// F-RANGE (RangeProfiles.enabled, RangeProfileBars), M-DAILY (Atr20d), F-TM.
using System;
using PowerLanguage.Function;

namespace PowerLanguage.Strategy
{
	[IOGMode(IOGMode.Disabled)]
	public class _DV_08_FvgHvnAlignment : _VolumeProfileFuturesBase
	{
		protected sealed class Dv08Config
		{
			public int profileBars = 20;
			public double gapAtr = 0.25, alignAtr = 0.2, f = 0.10;   // gapAtr PLACEHOLDER; alignAtr and f from the catalogue
		}
		protected Dv08Config Cfg { get; } = new Dv08Config();

		private IOrderPriced m_leLmt, m_lxStp, m_lxLmt;
		private Fvg m_gap;
		private double m_level, m_br, m_sd;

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
		/// <summary>#159 / T-SR2: the shared sizer's q for the entry at `entry` against `stop`, on every bar it is sent (arms M-PORT).
		/// False (no send) when q is 0; proposeSize writes the rate-limited "size 0 (<cap>)" line.</summary>
		private int m_q;
		private bool sizeEntry(int side, double entry, double stop) { m_q = proposeSize(side, entry, m_armStructural, stop); return m_q >= 1; }   // GX spec rev 1.4 §4.14.4 step 6: the structural stop saved at the arm and the rounded widened stop
		public _DV_08_FvgHvnAlignment(object _ctx) : base(_ctx) { m_resting = new RestingEntry(this); NoEntryMinutesBeforeFlat = 25; SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault; }

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			Fvgs.enabled = true; Fvgs.dataStream = 2; Fvgs.minAtrFrac = Cfg.gapAtr; Fvgs.atrLen = 14; Fvgs.maxAgeSessions = 5;
			RangeProfiles.enabled = true; RangeProfiles.streams = new[] { 2 };
			m_leLmt = OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, "DV08LE", EOrderAction.Buy));
			m_lxStp = OrderCreator.Stop(new SOrderParameters(Contracts.Default, "DV08LS", EOrderAction.Sell, OrderExit.FromAll));
			m_lxLmt = OrderCreator.Limit(new SOrderParameters(Contracts.Default, "DV08LT", EOrderAction.Sell, OrderExit.FromAll));
		}

		protected override void StartCalc() {
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)

		if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
 NeedsDaily = true; DailyConfig.atrRestartOnRoll = false;   /* owner 2026-11-16: carry the 20-day ATR over the roll (PR #46) */ DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc(); m_gap = null; }

		// Coder 2026-11-22 (Analyst native retest of #152: entries filled after the flat-by cutoff): no entry order is sent on or after
		// the cutoff bar (session end minus 5 minutes, early-close aware) until 18:00 ET; an order sent on that bar would fill after the cutoff.
		// Coder 2026-11-22 (owner 22:50 CT): catalogue 2.1 "no new entries after 15:30" as the NoEntryMinutesBeforeFlat input (default 25; 0 = off).
		private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }   // #146 date-aware cutoff
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (sandboxBook()) return;
			if (rollOn(1)) m_gap = null;
						// Exits. The only place this bar sends an exit order. A later GX exitPlan replaces this local function.
			bool sendExits()
			{
				m_gap = null;
				double e = StrategyInfo.AvgEntryPrice;
				m_lxStp.Send(roundPx(EPriceRole.Stop, true, e - m_sd)); m_lxLmt.Send(roundPx(EPriceRole.Target, true, e + m_br)); return true;   // GX spec rev 1.4 §4.14.3: from the fill, rounded away from it
			
			}
			if (StrategyInfo.MarketPosition > 0 && sendExits()) return;
			if (!IsExist(2)) { logMissingData("Data2"); return; }
			_FvgDetector det = FvgDetector;
			if (det == null) return;
			Fvg nf = det.NewThisBar;
			if (nf != null && nf.dir > 0) consider(nf, det.Atr);
			if (m_gap == null) return;
			if (!m_gap.IsLive || m_gap.touched) { m_gap = null; return; }       // first touch only
			(entryOpen() && sizeEntry(1, m_level, m_level - m_sd) ? m_leLmt : null)?.Send(m_level, m_q);
		}

		private void consider(Fvg f, double atr30)
		{
			LevelRef lv = fvgLevel(f, true);
			VpExtra rp = RangeProfileBars(2, 0, Cfg.profileBars);
			double atrD = DailyContext != null ? DailyContext.Atr20d : double.NaN;
			if (lv == null || lv.crossesRoll || rp == null || !(atr30 > 0) || !(atrD > 0)) return;
			bool aligned = false;
			foreach (Node n in rp.hvns)
				if (Math.Abs(lv.price - n.high) <= Cfg.alignAtr * atr30 || Math.Abs(lv.price - n.low) <= Cfg.alignAtr * atr30) { aligned = true; break; }
			double br = Cfg.f * atrD;
			string why = !aligned ? "no HVN edge within 0.2 ATR30m" : null;   // T-SR2: the sizer sizes the limit on every bar it is sent
			if (why != null) { if (journalOn()) trace(ETraceLevel.Journal, $"DV-08 {lv.tag} skip: {why}"); return; }
			double entryPx = roundPx(EPriceRole.LimitEntry, true, lv.price);   // GX spec rev 1.4 §4.14.4 step 1: the buy limit the harder way (down)
			double stopPx = widen(true, entryPx, entryPx - br);   // steps 2-4: stop = max(structural, cost floor), rounded; NaN when refused
			if (double.IsNaN(stopPx)) return;
			m_gap = f; m_level = entryPx; m_br = br; m_sd = entryPx - stopPx; m_armStructural = m_structural;
			if (journalOn()) journalArm("DV08LE", m_level, stopPx, roundPx(EPriceRole.Target, true, m_level + br), null);
		}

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
				(entryOpen() && sizeEntry(1, m_restPx, m_restPx - m_sd) ? m_leLmt : null)?.Send(m_restPx, m_q);
			}
			else
			{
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
		// #327 audit: the rounded structural stop saved at the arm; the resend sizer (sizeEntry) reuses it, so a later refused plan can't change it.
		private double m_armStructural = double.NaN;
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
