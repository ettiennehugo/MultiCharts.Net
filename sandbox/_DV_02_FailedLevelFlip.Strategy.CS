// ## 1. Identity
// Catalogue ID: DV-02
// ID mapping: DV-02 -> _DV_02_FailedLevelFlip.Strategy.CS (class _DV_02_FailedLevelFlip).
// Name: DV-02 failed level flip
// Header version: 1
// Rules version: catalogue entry as implemented by the engines-manual worked example. Ported 2026-11-15. The ten sandbox files from PR 124 are not edited.
// Study class: _DV_02_FailedLevelFlip
// File: sandbox/_DV_02_FailedLevelFlip.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/trading-idea-catalogue.md heading for DV-02. The code is the engines-manual worked example, renamed to the catalogue file stem.
// Taken from the source: the example's core arm, including its labelled assumptions.
// Research assumption: where the example labels an assumption, that label still applies. GX is not built, so the example's own exit orders remain. The control-arm exit is pending _GenericExit.
//
// ## 3. Hypothesis
// Mechanism: the catalogue entry. This file does not add a claim beyond that entry and the example.
// Link: specs/trading-idea-catalogue.md, the DV-02 heading. Do not paste the entry.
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
// logSignal tag: DV-02
// Skip / flatten lines: the example's trace strings.
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay.
// The worked example class was _Ex32FailedLevelFlip.
// IOG is disabled. GX exitPlan is not called because _GenericExit is not in this build. The example's own exits remain.

// Manual v4 example 32 - DV-02 failed level -> reversal (flip) limit, with the CS-8 event log and control layer.
// Level L: the prior completed RTH POC (a DV-01 level), passed through controlAdjustLevel() so a ShiftLevels control run moves it.
// Failure: after the first touch of L, a 5m close >= s x the bracket distance beyond L on the far side within M bars, with
// "no reaction" (max adverse excursion against the break after the touch < 0.25 x bracket). Entry: limit at L in the break
// direction, valid to the session end (X = 1 session), one flip per level. Bracket: +/- f x ATR20d (f = 0.10); the stop side is widened to
// the cost floor if narrower (target unchanged), skipped only on a sizer q of 0, never resized. s = 1.0 and f = 0.10 are catalogue grid points; M = 12 bars is a PLACEHOLDER.
// Every armed flip is logged with logSignal(taken = true); skipped ones with taken = false (needs TraceLevel >= Journal).
// Chart: Data1 = 1-minute. Data2 = 5-minute. Features: F-EVT/CS-8 (logSignal, ControlMode, controlAdjustLevel,
// controlAdjustDelayBars), F-VP (PriorRthProfile), M-DAILY (Atr20d), F-TM.
using System;
using System.Collections.Generic;
using PowerLanguage.Function;

namespace PowerLanguage.Strategy
{
	[IOGMode(IOGMode.Disabled)]
	public class _DV_02_FailedLevelFlip : _VolumeProfileFuturesBase
	{
		protected sealed class Dv02Config
		{
			public int breakWithinBars = 12;   // M: PLACEHOLDER
			public double s = 1.0, f = 0.10, noReaction = 0.25;
			public TimeSpan flat = new TimeSpan(15, 55, 0);
		}
		protected Dv02Config Cfg { get; } = new Dv02Config();

		private IOrderPriced m_leLmt, m_seLmt, m_lxStp, m_sxStp, m_lxLmt, m_sxLmt;
		private IOrderMarket m_lx, m_sx;
		private DateTime m_day = DateTime.MinValue;
		private double m_level, m_br, m_sd, m_hiSince, m_loSince;
		private int m_touchBar, m_side, m_armBar;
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
		public _DV_02_FailedLevelFlip(object _ctx) : base(_ctx) { m_resting = new RestingEntry(this); NoEntryMinutesBeforeFlat = 25; SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault; }

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;
			FlatBy = Cfg.flat;
			// Placebo run: ControlMode = EControlMode.ShiftLevels; ControlShiftTicks = 8;  (protected properties, never [Input])
			m_leLmt = OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, "DV02LE", EOrderAction.Buy));
			m_seLmt = OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, "DV02SE", EOrderAction.SellShort));
			m_lx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "DV02LX", EOrderAction.Sell));
			m_sx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "DV02SX", EOrderAction.BuyToCover));
			m_lxStp = OrderCreator.Stop(new SOrderParameters(Contracts.Default, "DV02LS", EOrderAction.Sell, OrderExit.FromAll));
			m_sxStp = OrderCreator.Stop(new SOrderParameters(Contracts.Default, "DV02SS", EOrderAction.BuyToCover, OrderExit.FromAll));
			m_lxLmt = OrderCreator.Limit(new SOrderParameters(Contracts.Default, "DV02LT", EOrderAction.Sell, OrderExit.FromAll));
			m_sxLmt = OrderCreator.Limit(new SOrderParameters(Contracts.Default, "DV02ST", EOrderAction.BuyToCover, OrderExit.FromAll));
		}

		protected override void StartCalc() {
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)

		if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
 NeedsDaily = true; DailyConfig.atrRestartOnRoll = false;   /* owner 2026-11-16: carry the 20-day ATR over the roll (PR #46) */ DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   /* Analyst MC17 (A2-13): DevelopingSource is an [Input]; the chart's saved value replaces the Create() value, so re-apply it */ DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc(); m_day = DateTime.MinValue; }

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
			if (day != m_day) newDay(day);
			if (rollOn(1)) { logSkip("roll day", "Data1 is on a roll: no entry today"); m_done = true; }
			int pos = StrategyInfo.MarketPosition, bar = Bars.FullSymbolData.Current;
						// Exits. The only place this bar sends an exit order. A later GX exitPlan replaces this local function.
			bool sendExits()
			{
				m_done = true;
				if ((mustFlatten() || flatByEarlyCloseDue(-1))) { if (pos > 0) m_lx.Send(); else m_sx.Send(); return true; }
				double e = StrategyInfo.AvgEntryPrice;
				if (pos > 0) { m_lxStp.Send(roundPx(EPriceRole.Stop, true, e - m_sd)); m_lxLmt.Send(roundPx(EPriceRole.Target, true, e + m_br)); } else { m_sxStp.Send(roundPx(EPriceRole.Stop, false, e + m_sd)); m_sxLmt.Send(roundPx(EPriceRole.Target, false, e - m_br)); }   // GX spec rev 1.4 §4.14.3: the stop and target from the fill, rounded away from it
				return true;
			
			}
			if (pos != 0 && sendExits()) return;
			if (m_done || !(m_br > 0) || !IsRth()) return;
			if (sandboxBook()) return;
			double h = Bars.High[0], l = Bars.Low[0], c = Bars.Close[0];
			if (m_side != 0)                                           // armed: work the limit at L until the session ends
			{
				if (IsExist(2) && BarsOfData(2).CurrentBar >= m_armBar + controlAdjustDelayBars())
				{ if (m_side > 0) (entryOpen() && sizeEntry(1, m_entryPx, m_entryPx - m_sd) ? m_leLmt : null)?.Send(m_entryPx, m_q); else (entryOpen() && sizeEntry(-1, m_entryPx, m_entryPx + m_sd) ? m_seLmt : null)?.Send(m_entryPx, m_q); }   // the rounded limit and stop of the arm
				return;
			}
			if (!takeNative()) return;
			h = BarsOfData(2).High[0]; l = BarsOfData(2).Low[0]; c = BarsOfData(2).Close[0]; bar = BarsOfData(2).CurrentBar;
			if (m_touchBar == 0)
			{
				if (l <= m_level && h >= m_level) { m_touchBar = bar; m_hiSince = h; m_loSince = l; }
				return;
			}
			m_hiSince = Math.Max(m_hiSince, h); m_loSince = Math.Min(m_loSince, l);
			if (bar - m_touchBar > Cfg.breakWithinBars) { logSkip("setup failed", "no failure within " + Cfg.breakWithinBars + " bars of the touch (bar " + bar + ", touch " + m_touchBar + ")"); m_done = true; return; }    // no failure within M bars: level held
			int side = c >= m_level + Cfg.s * m_br ? +1 : c <= m_level - Cfg.s * m_br ? -1 : 0;
			if (side == 0) return;
			double mae = side > 0 ? m_level - m_loSince : m_hiSince - m_level;
			bool reaction = mae >= Cfg.noReaction * m_br;
			bool taken = !reaction;   // T-SR2: the 1 percent budget is gone; the sizer sizes the limit on every bar it is sent
			double entryPx = roundPx(EPriceRole.LimitEntry, side > 0, m_level);   // GX spec rev 1.4 §4.14.4 step 1: the limit at L the harder way (buy down, sell up)
			double stopPx = widen(side > 0, entryPx, entryPx - side * m_br);   // steps 2-4: stop = max(structural bracket, cost floor), rounded; NaN when refused
			logSignal("DV02", side, entryPx, stopPx, new Dictionary<string, string> { { "mae", mae.ToString("F2") }, { "control", ControlMode.ToString() } }, taken);
			if (!taken) { logSkip("setup not met", "mae(" + mae.ToString("F2") + ") noReaction x br(" + (Cfg.noReaction * m_br).ToString("F2") + ") reaction(" + reaction + ")"); m_done = true; return; }
			if (double.IsNaN(stopPx)) { m_done = true; return; }   // stopsOk refused the plan (its stop-beyond-entry line is written)
			m_side = side; m_armBar = bar; m_entryPx = entryPx; m_sd = Math.Abs(entryPx - stopPx); m_armStructural = m_structural;   // the stop distance in whole ticks, also used from the fill
			if (journalOn()) journalArm(side > 0 ? "DV02LE" : "DV02SE", m_entryPx, stopPx, roundPx(EPriceRole.Target, side > 0, m_entryPx + side * m_br), null);
		}

		/// <summary>Hook for POC gate modules (Ex35: A2-25/A2-26). May widen the bracket; return false to skip the day.</summary>
		protected virtual bool pocGate(DateTime day, double poc, ref double bracket, out string why) { why = null; return true; }

		private void newDay(DateTime day)
		{
			m_day = day; m_done = false; m_resting.Filled = false; m_resting.On = false; m_touchBar = m_side = 0;
			VpExtra prior = PriorRthProfile();
			double atr = DailyContext != null ? DailyContext.Atr20d : double.NaN;
			m_br = atr > 0 ? Cfg.f * atr : double.NaN;
			if (prior == null || prior.crossesRoll || !(prior.poc > 0)) { logSkip("prior profile not usable", prior == null ? "no prior RTH profile" : "crossesRoll(" + prior.crossesRoll + ") poc(" + prior.poc + ")"); m_done = true; return; }
			m_level = controlAdjustLevel(prior.poc);
			string gw;
			if (!pocGate(day, prior.poc, ref m_br, out gw)) { if (journalOn()) trace(ETraceLevel.Journal, $"DV-02 {day:yyyy-MM-dd} gate: {gw}"); m_done = true; return; }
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
				(entryOpen() && sizeEntry(1, m_restPx, m_restPx - m_sd) ? m_leLmt : null)?.Send(m_restPx, m_q);
			}
			else
			{
				(entryOpen() && sizeEntry(-1, m_restPx, m_restPx + m_sd) ? m_seLmt : null)?.Send(m_restPx, m_q);
			}
			return true;
		}

		// GX spec rev 1.4 §4.14.4 step 1: the rounded limit price of the arm (L rounded the harder way for its side); m_sd is its rounded stop distance.
		private double m_entryPx = double.NaN;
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