// ## 1. Identity
// Catalogue ID: PS-01
// ID mapping: PS-01 -> _PS_01_BalanceBreakPullback.Strategy.CS (class _PS_01_BalanceBreakPullback).
// Name: PS-01 balance break, then the first higher-low pullback
// Header version: 1
// Rules version: catalogue entry as implemented by the engines-manual worked example. Ported 2026-11-15. The ten sandbox files from PR 124 are not edited.
// Study class: _PS_01_BalanceBreakPullback
// File: sandbox/_PS_01_BalanceBreakPullback.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/trading-idea-catalogue.md heading for PS-01. The code is the engines-manual worked example, renamed to the catalogue file stem.
// Taken from the source: the example's core arm, including its labelled assumptions.
// Research assumption: where the example labels an assumption, that label still applies. GX is not built, so the example's own exit orders remain. The control-arm exit is pending _GenericExit.
//
// ## 3. Hypothesis
// Mechanism: the catalogue entry. This file does not add a claim beyond that entry and the example.
// Link: specs/trading-idea-catalogue.md, the PS-01 heading. Do not paste the entry.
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
// logSignal tag: PS-01
// Skip / flatten lines: the example's trace strings.
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay.
// The worked example class was _Ex26CompositeBreakPullback.
// IOG is disabled. GX exitPlan is not called because _GenericExit is not in this build. The example's own exits remain.

// Manual v4 example 26 - PS-01 balance break, acceptance, then the first higher-low pullback (long side shown; short mirrors).
// Filter: IsBalanced(Own RTH profiles, n = 3, 0.6) at the prior close; V-score >= +1 for longs (<= -1 shorts); break 09:45-14:30 ET.
// Acceptance: 2 closed 5m bars > composite VAH + delta (W = composite VAH - VAL). Entry: the first pullback that holds above
// VAH - 0.25 W and prints a PA pivot low labelled HL; buy stop 1 tick above the confirming bar. Stop: max(1 tick below the HL, floor);
// hard invalidation on a 5m close < VAH - delta. Target: VAH + 1.0 W; stop to break-even at +1 R.
// Chart: Data1 = 1-minute. Data2 = 5-minute. dxFeed continuous UNADJUSTED.
// Features: F-COMP (Composite), F-VP (IsBalanced, ValueMigrationScore, OwnProfileWindow), M-PA (HL pivots), F-TM (FlatBy).
using System;
using PowerLanguage.Function;

namespace PowerLanguage.Strategy
{
	[IOGMode(IOGMode.Disabled)]
	public class _PS_01_BalanceBreakPullback : _VolumeProfileFuturesBase
	{
		protected sealed class Ps01Config
		{
			public int n = 3, deltaTicks = 2, acceptCloses = 2;
			public double holdW = 0.25, targetW = 1.0, balanceOverlap = 0.6;
			public TimeSpan from = new TimeSpan(9, 45, 0), to = new TimeSpan(14, 30, 0), flat = new TimeSpan(15, 55, 0);
			public int costFloorTicks = 14;
		}
		protected Ps01Config Cfg { get; } = new Ps01Config();

		private IOrderPriced m_leStp, m_seStp, m_lxStp, m_sxStp, m_lxLmt, m_sxLmt;
		private IOrderMarket m_lx, m_sx;
		private DateTime m_day = DateTime.MinValue;
		private bool m_balanced, m_done;
		private int m_vscore, m_up, m_dn;
		protected int m_side;
		protected double m_vah, m_val, m_w;
		protected DateTime m_acceptTime = DateTime.MinValue;
		private double m_trigger = double.NaN, m_stop, m_target, m_entryRisk;

		[Input] public EEntryGate Gate { get; set; }
		[Input] public EGxPreset ExitMode { get; set; }
		[Input] public ETradeSide Side { get; set; }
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
		public _PS_01_BalanceBreakPullback(object _ctx) : base(_ctx) { m_resting = new RestingEntry(this); NoEntryMinutesBeforeFlat = 25; Gate = EEntryGate.Off; ExitMode = EGxPreset.Off; Side = ETradeSide.Both; SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault; }

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;
			PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;
			FlatBy = Cfg.flat;
			m_leStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "PS01LE", EOrderAction.Buy));
			m_seStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "PS01SE", EOrderAction.SellShort));
			m_lx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "PS01LX", EOrderAction.Sell));
			m_sx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "PS01SX", EOrderAction.BuyToCover));
			m_lxStp = OrderCreator.Stop(new SOrderParameters(Contracts.Default, "PS01LS", EOrderAction.Sell, OrderExit.FromAll));
			m_sxStp = OrderCreator.Stop(new SOrderParameters(Contracts.Default, "PS01SS", EOrderAction.BuyToCover, OrderExit.FromAll));
			m_lxLmt = OrderCreator.Limit(new SOrderParameters(Contracts.Default, "PS01LT", EOrderAction.Sell, OrderExit.FromAll));
			m_sxLmt = OrderCreator.Limit(new SOrderParameters(Contracts.Default, "PS01ST", EOrderAction.BuyToCover, OrderExit.FromAll));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			applyGateNeeds();   // before base.StartCalc: the gate input decides which engines start
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   /* Analyst MC17 (A2-13): DevelopingSource is an [Input]; the chart's saved value replaces the Create() value, so re-apply it */ DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			m_day = DateTime.MinValue;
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
			DateTime day = GlobexDate(Bars.Time[0]);
			if (day != m_day) newDay(day);
			if (rollOn(1)) { logSkip("roll day", "Data1 is on a roll: no entry today"); m_done = true; }
			double tick = tickSize(), c = Bars.Close[0], d = Cfg.deltaTicks * tick;
			int pos = StrategyInfo.MarketPosition;
						// Exits. The only place this bar sends an exit order. A later GX exitPlan replaces this local function.
			bool sendExits()
			{
				m_done = true;
				bool nativeInv = IsExist(2) && BarsOfData(2).Status == EBarState.Close && (pos > 0 ? BarsOfData(2).Close[0] < m_vah - d : BarsOfData(2).Close[0] > m_val + d);
				if ((mustFlatten() || flatByEarlyCloseDue(-1)) || nativeInv) { if (pos > 0) m_lx.Send(); else m_sx.Send(); return true; }  // hard invalidation is a closed 5-minute bar
				double e = StrategyInfo.AvgEntryPrice;
				if (pos > 0 ? Bars.High[0] >= e + m_entryRisk : Bars.Low[0] <= e - m_entryRisk) m_stop = pos > 0 ? Math.Max(m_stop, e) : Math.Min(m_stop, e);   // BE at +1R
				if (pos > 0) { m_lxStp.Send(m_stop); m_lxLmt.Send(m_target); } else { m_sxStp.Send(m_stop); m_sxLmt.Send(m_target); }
				return true;
			
			}
			if (pos != 0 && sendExits()) return;
			TimeSpan tod = ToEastern(Bars.Time[0]).TimeOfDay;
			if (m_done || !m_balanced || !(m_w > 0) || !IsRth() || tod > Cfg.to) return;
			if (sandboxBook()) return;
			if (!takeNative()) return;
			c = BarsOfData(2).Close[0];
			if (m_side == 0)
			{
				if (tod < Cfg.from) return;
				m_up = c > m_vah + d ? m_up + 1 : 0; m_dn = c < m_val - d ? m_dn + 1 : 0;
				if (m_up >= Cfg.acceptCloses && m_vscore >= 1) { m_side = +1; m_acceptTime = Bars.Time[0]; }
				else if (m_dn >= Cfg.acceptCloses && m_vscore <= -1) { m_side = -1; m_acceptTime = Bars.Time[0]; }
				if (m_side != 0 && journalOn()) trace(ETraceLevel.Journal, $"PS-01 {day:yyyy-MM-dd} accepted {(m_side > 0 ? "above VAH" : "below VAL")} W={m_w:F2} V={m_vscore}");
				return;
			}
			double hold = m_side > 0 ? m_vah - Cfg.holdW * m_w : m_val + Cfg.holdW * m_w;
			if (m_side > 0 ? BarsOfData(2).Low[0] < hold : BarsOfData(2).High[0] > hold) { logSkip("setup failed", "the pullback did not hold: hold(" + hold + ") Data2 low(" + BarsOfData(2).Low[0] + ") high(" + BarsOfData(2).High[0] + ")"); m_done = true; return; }   // pullback failed to hold
			_PriceActionEngine pa = PriceActionEngine;
			if (pa != null && pa.IsWarm)
			{
				_Pivot p = m_side > 0 ? (pa.NewPivotLow ? pa.LastLow(0) : null) : (pa.NewPivotHigh ? pa.LastHigh(0) : null);
				if (p != null && p.label == (m_side > 0 ? EPivotLabel.HL : EPivotLabel.LH))
				{
					m_trigger = m_side > 0 ? BarsOfData(2).High[0] + tick : BarsOfData(2).Low[0] - tick;
					double stop = p.price - m_side * tick;
					if (m_side * (m_trigger - stop) < Cfg.costFloorTicks * tick) stop = m_trigger - m_side * Cfg.costFloorTicks * tick;
					m_entryRisk = Math.Abs(m_trigger - stop);
					m_stop = stop; m_target = m_side > 0 ? m_vah + Cfg.targetW * m_w : m_val - Cfg.targetW * m_w;
					if (journalOn()) journalArm(m_side > 0 ? "PS01LE" : "PS01SE", m_trigger, m_stop, m_target, null);
				}
			}
			if (double.IsNaN(m_trigger)) return;
			if (!legSkewAllows(m_side)) { if (journalOn()) trace(ETraceLevel.Journal, $"PS-01 {day:yyyy-MM-dd} skip: leg skew gate"); m_done = true; return; }
			if (!sideAllows(Side, m_side > 0)) return;
			if (!hostGate(m_side > 0)) return;   // hostGate journals the decision
			// #159 / T-SR2: the shared sizer's q on every bar the stop entry is pending (arms M-PORT); 0 logs "size 0 (<cap>)".
			// It replaces the ExitMode 2-lot rule and the 1 percent budget: qR caps q x stop distance at RiskPct of equity.
			int qty = proposeSize(m_side, m_trigger, m_stop);
			if (qty < 1) { if (journalOn()) trace(ETraceLevel.Journal, $"PS-01 {day:yyyy-MM-dd} skip: stop {m_entryRisk / tick:F0} ticks, sizer q 0"); m_done = true; return; }
			m_restQty = qty;
			if (m_side > 0) { { if (hostGate(true)) m_leStp.Send(m_trigger, qty); } m_lxStp.Send(m_stop); }
			else { { if (hostGate(false)) m_seStp.Send(m_trigger, qty); } m_sxStp.Send(m_stop); }
		}

		// PS-01's own arms (ValueMigration, Balance, Noise, Trend, Compression) keep their rules; the other gates use the shared
		// GateAllows rule (before this change they always allowed). Not-ready data blocks with a once-per-day Warning.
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
			if (Gate == EEntryGate.Off) return true;
			string notReady = null;
			bool ok = false;
			try
			{
				SessionStats s = Session;
				double atr = averageTrueRange(Bars, 14);
				_DailyContext d = NeedsDaily ? DailyContext : null;
				if (s == null) notReady = "session stats not ready";
				else if (Gate == EEntryGate.ValueMigration)
				{
					VpExtra prior = PriorRthProfile();
					if (prior == null || !(prior.poc > 0)) notReady = "prior RTH profile not built yet";
					else ok = buy ? Bars.Close[0] >= prior.poc : Bars.Close[0] <= prior.poc;
				}
				else if (Gate == EEntryGate.Balance) { if (!(atr > 0)) notReady = "ATR(14) not ready"; else ok = (s.rthHigh - s.rthLow) < atr; }
				else if (Gate == EEntryGate.Noise) { if (!(atr > 0)) notReady = "ATR(14) not ready"; else ok = (Bars.High[0] - Bars.Low[0]) < atr; }
				else if (Gate == EEntryGate.Trend)
				{
					double sma = d != null ? d.Sma200 : double.NaN;
					if (double.IsNaN(sma)) notReady = "daily SMA200 not ready";
					else ok = buy ? s.priorRthClose > sma : s.priorRthClose < sma;
				}
				else if (Gate == EEntryGate.Compression)
				{
					double atr20 = d != null ? d.Atr20d : double.NaN;
					if (double.IsNaN(atr20)) notReady = "daily ATR20 not ready";
					else ok = (s.rthHigh - s.rthLow) < 0.6 * atr20;
				}
				else
				{
					double sma = d != null && _EntryGates.GateReadsDaily(Gate) ? d.Sma200 : double.NaN;
					int fam = 0, ranges = 0;
					if (Gate == EEntryGate.ThreeFamily && DvpConfig.enabled) dvpFamiliesAt(1, Bars.Close[0], 0.3, out fam, out ranges);
					notReady = _EntryGates.GateNotReady(Gate, double.NaN, sma, s.priorRthClose, atr, DvpConfig.enabled);
					if (notReady == null) ok = _EntryGates.GateAllows(Gate, buy, Bars.Close[0], double.NaN, s.rthHigh, s.rthLow, atr, sma, s.priorRthClose, fam);
				}
			}
			catch (Exception ex) { notReady = ex.GetType().Name; }
			if (notReady != null) { gateWarn(notReady); logGateSkip(Gate, buy, notReady); return false; }
			gateLog(ok, buy); if (!ok) logGateSkip(Gate, buy, null);
			return ok;
		}

		// Gate dependencies (owner-approved follow-up to batch 1). Gate is an input, so what it reads is turned on in StartCalc,
		// before base.StartCalc builds the engines. Gate = Off changes nothing; switching back to Off restores what was forced.
		private DateTime m_gateWarnDay = DateTime.MinValue;
		private void applyGateNeeds()
		{
			m_gateWarnDay = m_gateLogDay = DateTime.MinValue;
			entryGateNeeds(Gate, true);   // T-SR1 SR-3: Own RTH / daily / DVP on (and restored) for the gate; PS-01's Compression reads daily
		}

		// The decision is journalled when it changes within a Globex day, not on every bar.
		private DateTime m_gateLogDay = DateTime.MinValue; private int m_gateLogState;
		private void gateLog(bool ok, bool buy)
		{
			int st = (ok ? 1 : 2) + (buy ? 0 : 2);
			DateTime day = GlobexDate(Bars.Time[0]);
			if (day == m_gateLogDay && st == m_gateLogState) return;
			m_gateLogDay = day; m_gateLogState = st;
			if (journalOn()) trace(ETraceLevel.Journal, "gate " + Gate + (ok ? " allowed " : " blocked ") + (buy ? "buy" : "sell"));
		}

		// A gate whose data is not ready blocks; the reason is a Warning once per Globex day.
		private void gateWarn(string why)
		{
			DateTime day = GlobexDate(Bars.Time[0]);
			if (day == m_gateWarnDay) return;
			m_gateWarnDay = day;
			if (traceOn(ETraceLevel.Warning)) trace(ETraceLevel.Warning, "gate " + Gate + " not ready (" + why + "): blocked");
		}
		private void newDay(DateTime day)
		{
			m_day = day; m_done = false; m_resting.Filled = false; m_resting.On = false; m_up = m_dn = m_side = 0; m_trigger = double.NaN; m_acceptTime = DateTime.MinValue;
			VpExtra comp = Composite(1, Cfg.n);                       // the n completed RTH profiles before today
			m_balanced = comp != null && IsBalanced(1, Cfg.n, Cfg.balanceOverlap);
			int? v = ValueMigrationScore(1, Cfg.n, 0.10, 20, false);  // completed sessions only (as of the prior close)
			m_vscore = v ?? 0;
			if (comp != null) { m_vah = comp.vah; m_val = comp.val; m_w = comp.vah - comp.val; } else m_w = double.NaN;
		}

		// A2-15 overrides this. The base returns true, so PS-01's orders are unchanged.
		protected virtual bool legSkewAllows(int side) { return true; }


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
				{ if (hostGate(true)) m_leStp.Send(m_restPx, m_restQty); }
			}
			else
			{
				{ if (hostGate(false)) m_seStp.Send(m_restPx, m_restQty); }
			}
			return true;
		}

	}
}