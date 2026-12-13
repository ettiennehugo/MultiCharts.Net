// ## 1. Identity
// Catalogue ID: PS-19
// ID mapping: PS-19 -> _PS_19_PoorHighRun.Strategy.CS (class _PS_19_PoorHighRun).
// Name: PS-19 prior-session poor high or poor low run-through
// Header version: 1
// Rules version: catalogue entry as implemented by the engines-manual worked example. Ported 2026-11-15. The ten sandbox files from PR 124 are not edited.
// Study class: _PS_19_PoorHighRun
// File: sandbox/_PS_19_PoorHighRun.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/trading-idea-catalogue.md heading for PS-19. The code is the engines-manual worked example, renamed to the catalogue file stem.
// Taken from the source: the example's core arm, including its labelled assumptions.
// Research assumption: where the example labels an assumption, that label still applies. GX is not built, so the example's own exit orders remain. The control-arm exit is pending _GenericExit.
//
// ## 3. Hypothesis
// Mechanism: the catalogue entry. This file does not add a claim beyond that entry and the example.
// Link: specs/trading-idea-catalogue.md, the PS-19 heading. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: the worked example's entry, on a closed bar.
// Management: the example's stop, if it has one, re-sent while the position is open. Size stays 1 contract.
// Exit: the example's target, stop or time exit. Not the GX wrapper. GX is specified and not yet in the build.
// Exit orders go through exitPlan and exitBar.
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
// All of these must be true: the example's entry conditions, and a sizer q of at least 1 when the example has one.
// Skip when: the example journals a skip, a roll day when the example skips rolls, or the sizer returns q 0 (rate-limited "size 0 (<cap>)" line).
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
// Interactions: the flat-by cutoff (FlatBy, early-close aware); entries GX holds overnight (SessionExit HoldOvernight) are not blocked.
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
// logSignal tag: PS-19
// Skip / flatten lines: the example's trace strings.
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay.
// The worked example class was _Ex22PoorHighRun.
// IOG is disabled. Exits go through exitPlan and exitBar.

// Manual v4 example 22 - PS-19 prior-session poor high / poor low run-through.
// Level: the prior RTH profile's high when IsPoorHigh (low when IsPoorLow). Signal: the first 5m close >= delta beyond it, 09:45-14:30 ET.
// Entry: market next bar. Stop: 0.5 x ATR(14, 5m) back inside the level, floored. Target: b x R (b = 1; the catalogue sweeps 0.75/1/1.5).
// Flat 15:55. One trade per day.
// Chart: Data1 = 1-minute. Data2 = 5-minute. dxFeed continuous UNADJUSTED.
// Features: F-VP (DevelopingSource = Own, OwnProfileWindow = Rth, PriorRthProfile, IsPoorHigh/IsPoorLow), F-SESS, F-TM (FlatBy).
using System;
using PowerLanguage.Function;

namespace PowerLanguage.Strategy
{
	[IOGMode(IOGMode.Disabled)]
	public class _PS_19_PoorHighRun : _VolumeProfileFuturesBase
	{
		protected sealed class Ps19Config
		{
			public int deltaTicks = 2, atrLength = 14;
			public double stopAtr = 0.5, targetR = 1.0;
			public TimeSpan from = new TimeSpan(9, 45, 0), to = new TimeSpan(14, 30, 0), flat = new TimeSpan(15, 55, 0);
			public int costFloorTicks = 14;
		}
		protected Ps19Config Cfg { get; } = new Ps19Config();

		private IOrderMarket m_le, m_se, m_lx, m_sx;
		private IOrderPriced m_lxStp, m_sxStp, m_lxLmt, m_sxLmt;
		private DateTime m_day = DateTime.MinValue;
		private double m_hiLvl, m_loLvl, m_stop, m_target;
		private bool m_done;

		[Input] public EEntryGate Gate { get; set; }
		[Input] public EGxPreset ExitMode { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }
		private double m_restPx; private bool m_restBuy, m_restOn, m_filledSetup; private int m_prevPos, m_fillAnchor, m_restQty = 1;

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		public _PS_19_PoorHighRun(object _ctx) : base(_ctx) { NoEntryMinutesBeforeFlat = 25; Gate = EEntryGate.Off; ExitMode = EGxPreset.Off; SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault; }

		protected override void Create()
		{
			base.Create();
			GxOrderPrefix = "PS19"; createGxOrders();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			DevelopingSource = EDevelopingSource.Own;      // PriorRthProfile() is built from Own profiles
			OwnProfileWindow = EOwnProfileWindow.Rth;
			FlatBy = Cfg.flat;
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "PS19LE", EOrderAction.Buy));
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "PS19SE", EOrderAction.SellShort));
			m_lx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "PS19LX", EOrderAction.Sell));
			m_sx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "PS19SX", EOrderAction.BuyToCover));
			m_lxStp = OrderCreator.Stop(new SOrderParameters(Contracts.Default, "PS19LS", EOrderAction.Sell, OrderExit.FromAll));
			m_sxStp = OrderCreator.Stop(new SOrderParameters(Contracts.Default, "PS19SS", EOrderAction.BuyToCover, OrderExit.FromAll));
			m_lxLmt = OrderCreator.Limit(new SOrderParameters(Contracts.Default, "PS19LT", EOrderAction.Sell, OrderExit.FromAll));
			m_sxLmt = OrderCreator.Limit(new SOrderParameters(Contracts.Default, "PS19ST", EOrderAction.BuyToCover, OrderExit.FromAll));
		}

		protected override void StartCalc() {
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			entryGateNeeds(Gate, false);   // before base.StartCalc: the gate input decides which engines start (T-SR1 SR-3 home)

		if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
 DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   /* Analyst MC17 (A2-13): DevelopingSource is an [Input]; the chart's saved value replaces the Create() value, so re-apply it */ DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc(); m_day = DateTime.MinValue; m_done = false; m_filledSetup = false; m_restOn = false; }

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
			DateTime day = GlobexDate(Bars.Time[0]);
			if (day != m_day)
			{
				m_day = day; m_done = false; m_filledSetup = false; m_restOn = false; m_hiLvl = m_loLvl = double.NaN;
				VpExtra prior = PriorRthProfile();
				if (prior != null && !prior.crossesRoll)
				{
					if (IsPoorHigh(prior)) m_hiLvl = prior.high;
					if (IsPoorLow(prior)) m_loLvl = prior.low;
				}
			}
			if (rollOn(1)) { logSkip("roll day", "Data1 is on a roll: no entry today"); m_done = true; }
			int pos = StrategyInfo.MarketPosition;
			exitBar();
			if (pos != 0) return;
			TimeSpan tod = ToEastern(Bars.Time[0]).TimeOfDay;
			if (m_done || !IsRth() || tod < Cfg.from || tod > Cfg.to) return;
			if (!takeNative()) return;
			double tick = tickSize(), c = BarsOfData(2).Close[0], d = Cfg.deltaTicks * tick;
			int side = !double.IsNaN(m_hiLvl) && c >= m_hiLvl + d ? +1 : !double.IsNaN(m_loLvl) && c <= m_loLvl - d ? -1 : 0;
			if (side == 0) return;
			m_done = true;                                                  // the FIRST qualifying close only
			double atr = averageTrueRange(BarsOfData(2), Cfg.atrLength);
			if (!(atr > 0)) return;
			double lvl = side > 0 ? m_hiLvl : m_loLvl, stop = lvl - side * Cfg.stopAtr * atr;
			if (side * (c - stop) < Cfg.costFloorTicks * tick) stop = c - side * Cfg.costFloorTicks * tick;
			double r = Math.Abs(c - stop);
			if (!sized(c, stop)) { if (journalOn()) trace(ETraceLevel.Journal, $"PS-19 {day:yyyy-MM-dd} skip: sizer q 0 (stop {r / tick:F0} ticks)"); return; }
			m_stop = stop; m_target = c + side * Cfg.targetR * r;
			takeGx(side > 0, Bars.Close[0], m_stop, m_target, side > 0 ? "PS19LE" : "PS19SE");
			if (side > 0) { if (hostGate(true)) m_le.Send(m_q); } else { if (hostGate(false)) m_se.Send(m_q); }
			if (journalOn()) journalArm(side > 0 ? "PS19LE" : "PS19SE", c, stop, m_target, null);
		}

		private void takeGx(bool longSide, double entry, double stop, double target, string name)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = ETargetMode.SingleTarget;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			GxConfig.FinalTargetValue = Math.Abs(target - entry);
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = -1;
			ExitMarket mkt = new ExitMarket();
			mkt.Tick = tickSize();
			try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			mkt.EntryStop = stop; mkt.SignalLow = Bars.Low[0]; mkt.SignalHigh = Bars.High[0];
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = 1;
			exitPlan(longSide, entry, stop, m_q, mkt, name);
		}

		// #159 / T-SR2: the shared sizer's q for the pending entry (0 = skip; proposeSize writes the rate-limited "size 0 (<cap>)" line).
		private int m_q;
		private bool sized(double entry, double stop) { m_q = proposeSize(entry > stop ? 1 : -1, entry, stop); return m_q >= 1; }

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

	}
}