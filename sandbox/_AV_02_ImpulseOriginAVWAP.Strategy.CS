// ## 1. Identity
// Catalogue ID: AV-02
// ID mapping: AV-02 -> _AV_02_ImpulseOriginAVWAP.Strategy.CS (class _AV_02_ImpulseOriginAVWAP).
// Name: AV-02 impulse-origin AVWAP
// Header version: 1
// Rules version: catalogue specification under the AV-02 heading, rewritten 2026-11-15.
// Study class: _AV_02_ImpulseOriginAVWAP
// File: sandbox/_AV_02_ImpulseOriginAVWAP.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/trading-idea-catalogue.md, the AV-02 heading and its Analyst 2 specification.
// Taken from the source: the entry, the filters, the stop, the target and the time exit named there.
// Research assumption: ASSUMPTION: the impulse anchor is the newest confirmed Data2 (15-minute) zigzag low whose reversal is at least 3 x ATR(20) of Data2 (catalogue: "the low that starts an impulse of >= 3 x ATR (anchor TF), confirmed"; 15m swing for the intraday arm), read as AvwapManager.Latest(SwingLow) with the AVWAP on Data2. The first pullback is a closed Data2 bar after confirmation whose low is inside the band from AVWAP minus 0.25 sigma to AVWAP plus 0.5 sigma and above the anchor low; a Data2 low below the anchor low ends the anchor. The buy stop is the high of that 15-minute bar. The target is the highest high since the anchor. The trail is not sent.
//
// ## 3. Hypothesis
// Mechanism: the catalogue entry. This file does not add a claim beyond that entry.
// Link: specs/trading-idea-catalogue.md, the AV-02 heading. Do not paste the entry.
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
// Chart: Data1 = 1-minute. Data2 = 15-minute, the same symbol as Data1 (required).
// Data1: the chart and the orders. Tests use data through 2024-12-31 only.
// Data2: the anchor timeframe. PRICEACTION AtrZigZag (3 x ATR(20)) and the AVWAP run on Data2; the pullback bar is a closed Data2 bar.
// Further series: Not applicable
// Warmup: the average or profile the rule names.
//
// ## 9. Entry and filters
// All of these must be true: the catalogue trigger and the 1 percent budget when an order is sent.
// Skip when: rollOn on a futures profile idea, the profile or average is not ready, or the budget fails.
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it (catalogue 2.1, early closes included); evening-session entries are allowed.
//
// ## 10. Position sizing and risk
// Size: 1 contract when this file trades.
// Risk limit: skip when 1 contract times the widened stop times BigPointValue exceeds 1 percent of equity.
// Size is never shrunk to fit a stop: yes. The floor is InstrumentProfile.costFloorTicks times tickSize().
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
// Exit orders: GX. Stop is the nearer of the pullback low minus one tick and AVWAP minus 1 sigma. Target is the impulse high. GX FlatBy: flat 5 minutes before the regular session end (owner 2026-11-22; was hold up to 10 sessions).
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
// Engine settings enabled: set in code. RollDetection = Table (the CME roll-date table from the Data1 profile, contract years 2000-2035, RollTableFromProfile; Off on a non-futures symbol). They are not strategy inputs. AvwapLimits.dataStream = 2, AvwapLimits.backfillBars = 400; PriceActionConfig.dataStream = 2, pivotMode = AtrZigZag, atrMultiple = 3.0, atrLength = 20.
//
// ## 16. Pitfalls
// Lookahead: orders from a closed bar.
// Repaint: Not applicable.
// Survivorship: Not applicable
// Rolls: RollDetection Table (CME roll-date table) when the base is the futures profile base.
// Data quality: Not yet verified on a chart.
// Other: ASSUMPTION: the impulse anchor is the newest confirmed Data2 (15-minute) zigzag low whose reversal is at least 3 x ATR(20) of Data2 (catalogue: "the low that starts an impulse of >= 3 x ATR (anchor TF), confirmed"; 15m swing for the intraday arm), read as AvwapManager.Latest(SwingLow) with the AVWAP on Data2. The first pullback is a closed Data2 bar after confirmation whose low is inside the band from AVWAP minus 0.25 sigma to AVWAP plus 0.5 sigma and above the anchor low; a Data2 low below the anchor low ends the anchor. The buy stop is the high of that 15-minute bar. The target is the highest high since the anchor. The trail is not sent.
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
// Interactions: the flat-by cutoff (FlatBy, early-close aware); entries GX holds overnight (SessionExit HoldOvernight) are not blocked.
// Fixed or research-tuned: fixed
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
// logSignal tag: AV-02
// Skip / flatten lines: the trace strings in this file.
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay.
// Market tag: futures-only
// ASSUMPTION: the impulse anchor is the newest confirmed Data2 (15-minute) zigzag low whose reversal is at least 3 x ATR(20) of Data2 (catalogue: "the low that starts an impulse of >= 3 x ATR (anchor TF), confirmed"; 15m swing for the intraday arm), read as AvwapManager.Latest(SwingLow) with the AVWAP on Data2. The first pullback is a closed Data2 bar after confirmation whose low is inside the band from AVWAP minus 0.25 sigma to AVWAP plus 0.5 sigma and above the anchor low; a Data2 low below the anchor low ends the anchor. The buy stop is the high of that 15-minute bar. The target is the highest high since the anchor. The trail is not sent.
// IOG is disabled.


using System;
using System.Collections.Generic;
using PowerLanguage.Function;
namespace PowerLanguage.Strategy
{
	[IOGMode(IOGMode.Disabled)]
	public class _AV_02_ImpulseOriginAVWAP : _VolumeProfileFuturesBase
	{
		private IOrderPriced m_le; private bool m_done; private int m_anchor = -1;
		// Coder 2026-11-22 (Analyst Set2: AV-02 never entered; the 1-minute strength-1 SwingLow anchor was replaced every ~4 minutes):
		// the closed Data2 (15-minute) bars since the oldest live anchor, for the anchor low and the impulse high.
		private struct NBar { public DateTime t; public double h, l; }
		private readonly List<NBar> m_nb = new List<NBar>();
		private const int NativeKeep = 3000;   // ~30 Globex sessions of 15m; anchors expire after AvwapLimits.maxAgeSessions (10)
		private DateTime m_nativeTime = DateTime.MinValue;
		private double m_sigLo, m_sigHi;   // the 15-minute pullback bar, for the GX signal-bar fields
		[Input] public ESandboxGate Gate { get; set; }
		[Input] public ESandboxExit ExitMode { get; set; }
		private readonly RestingEntry m_resting; private double m_restPx; private bool m_restBuy; private int m_restQty = 1;

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		public _AV_02_ImpulseOriginAVWAP(object _ctx) : base(_ctx) { m_resting = new RestingEntry(this); NoEntryMinutesBeforeFlat = 25; Gate = ESandboxGate.Off; ExitMode = ESandboxExit.Off; }
		protected override void Create() { base.Create(); RollDetection = ERollDetection.Table; RollTableFromProfile = true; AvwapEvents = EAvwapAnchor.SwingLow; GxOrderPrefix = "AV02"; createGxOrders(); m_le = OrderCreator.Stop(new SOrderParameters(Contracts.Default, "AV02LE", EOrderAction.Buy)); }
		/// <summary>Coder 2026-11-22: true once per new closed Data2 bar (M-MTF closed-bar rule); its values come back in the out parameters.</summary>
		private bool newNativeBar(out DateTime t, out double h, out double l)
		{
			t = DateTime.MinValue; h = l = double.NaN;
			if (!IsExist(2) || BarsOfData(2).CurrentBar < 3) return false;
			double o, c, v; HtfClosedBar(2, 0, out t, out o, out h, out l, out c, out v);
			if (t == m_nativeTime) return false;
			m_nativeTime = t; return true;
		}

		protected override void StartCalc()
		{
			applyGateNeeds();   // before base.StartCalc: the gate input decides which engines start
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			_SandboxRules.ApplyPit(Bars.Info.Name, ref m_rthStart, ref m_rthEnd, ref m_rthValueEnd, Bars.Sessions != null && Bars.Sessions.Count > 0 ? _SandboxRules.DaytimeEnd(Bars.Sessions[Bars.Sessions.Count - 1].EndTime) : TimeSpan.Zero);
			// Coder 2026-11-22 (Analyst Set2, catalogue AV-02 "the low that starts an impulse of >= 3 x ATR (anchor TF), confirmed"; 15m swing):
			// the anchor is a Data2 15-minute zigzag low confirmed by a 3 x ATR(20) reversal, not a 1-minute strength-1 fractal.
			AvwapLimits.dataStream = 2; AvwapLimits.backfillBars = 400;   // a zigzag low can confirm many bars after its extreme
			PriceActionConfig.dataStream = 2; PriceActionConfig.pivotMode = EPivotMode.AtrZigZag; PriceActionConfig.atrMultiple = 3.0; PriceActionConfig.atrLength = 20;
			m_nb.Clear(); m_nativeTime = DateTime.MinValue; m_anchor = -1; m_done = false;
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
		}

		protected override void CalcBar()
		{
			base.CalcBar(); if (Bars.Status != EBarState.Close) return; exitBar();
			if (!IsExist(2)) { logMissingData("Data2"); return; }
			DateTime nt; double nh, nl;
			bool fresh = newNativeBar(out nt, out nh, out nl);
			if (fresh) { m_nb.Add(new NBar { t = nt, h = nh, l = nl }); if (m_nb.Count > NativeKeep) m_nb.RemoveRange(0, m_nb.Count - NativeKeep); }
			var mgr = AvwapManager; var a = mgr == null ? null : mgr.Latest(EAvwapAnchor.SwingLow);
			if (a == null || !a.Valid || !(a.Sigma > 0)) return;
			if (a.AnchorBar != m_anchor) { m_anchor = a.AnchorBar; if (StrategyInfo.MarketPosition == 0) m_done = false; m_resting.Filled = false; m_resting.On = false; }
			if (sandboxBook()) return;   // before any position return, so Rest() sees the fill: one attempt per anchor per day
			if (StrategyInfo.MarketPosition != 0 || m_done || rollOn(1) || !fresh) return;
			if (nt <= a.UsableFrom) return;   // the pullback comes after the confirmation bar
			// The anchor low is the zigzag extreme (the Data2 bar at AnchorTime); the impulse high is the highest Data2 high since it.
			int first = -1;
			for (int i = m_nb.Count - 1; i >= 0; i--) { if (m_nb[i].t < a.AnchorTime) break; first = i; }
			if (first < 0 || (first == 0 && m_nb[0].t > a.AnchorTime)) return;   // anchor older than the kept Data2 bars (first is the anchor bar, or the first kept bar after it)
			double anchorLow = m_nb[first].l, peak = m_nb[first].h, minAfter = double.MaxValue;
			for (int i = first + 1; i < m_nb.Count; i++) { peak = Math.Max(peak, m_nb[i].h); minAfter = Math.Min(minAfter, m_nb[i].l); }
			if (minAfter < anchorLow) { logSkip("setup failed", "Data2 low(" + minAfter + ") is below the anchor low(" + anchorLow + ")"); m_done = true; return; }   // a Data2 low below the anchor low ends this anchor
			double lo = nl, hi = nh;
			if (lo < a.Band(-0.25) || lo > a.Band(0.5)) return;
			if (!(lo > anchorLow)) return;
			double entry = hi + tickSize();
			double stop = Math.Min(lo - tickSize(), a.Band(-1));
			stop = widen(true, entry, stop);
			if (!(peak > entry) || !budget(entry, stop)) { m_done = true; return; }
			m_sigLo = lo; m_sigHi = hi;
			honorExit(entry, 0); m_restPx = entry; m_restBuy = true; m_resting.On = true; m_restQty = _SandboxRules.ScaleQty(ExitMode, false); arm(true, entry, stop, peak, "AV02LE", false);   /* owner 2026-11-22 ("fix the flat-by gaps"): intraday, GX FlatBy through exitBar() */ { if (hostGate(true)) m_le.Send(entry, m_restQty); }
		}

		private double widen(bool buy, double entry, double stop)
		{
			int ticks = 1;
			try { InstrumentProfile p = InstrumentProfileOf(1); if (p != null && p.costFloorTicks > 0) ticks = p.costFloorTicks; } catch (Exception) { }
			double floor = ticks * tickSize();
			if (buy && entry - stop < floor) return entry - floor;
			if (!buy && stop - entry < floor) return entry + floor;
			return stop;
		}
		private bool budget(double a, double b) { return riskBudgetOk(a, b); }
		private void arm(bool buy, double entry, double stop, double target, string name, bool hold)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			bool has = Math.Abs(target - entry) > tickSize();
			GxConfig.TargetMode = has ? ETargetMode.SingleTarget : ETargetMode.None;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			GxConfig.FinalTargetValue = Math.Abs(target - entry);
			GxConfig.BreakEven = EBreakEven.Off; GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = hold ? ESessionExit.HoldOvernight : ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = etToExchangeHhmm(_SandboxRules.FlatByEtHhmm(0, Bars.Info.Name, m_rthValueEnd));
			GxConfig.MaxHoldDays = hold ? 10 : 0;
			GxConfig.TimeStopMinutes = 0; GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;
			ExitMarket mkt = new ExitMarket(); mkt.Tick = tickSize();
			try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			mkt.EntryStop = stop; mkt.SignalLow = m_sigLo; mkt.SignalHigh = m_sigHi;   // the 15-minute pullback bar
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = 1;
			exitPlan(buy, entry, stop, 1, mkt, name);
		}

		// Coder 2026-11-22 (Analyst native retest of #152: A2-11 / A2-32 entries filled after the 15:55 ET flat-by cutoff): a study whose
		// position is flat by the session cutoff sends no entry on or after the cutoff bar (session end minus 5 minutes, early-close
		// aware) until 18:00 ET. Entries that GX holds overnight (SessionExit HoldOvernight) are not blocked.
		private DateTime m_cutoffLogDay = DateTime.MinValue;
		// Coder 2026-11-22 (owner 22:50 CT): catalogue 2.1 "no new entries after 15:30" as the NoEntryMinutesBeforeFlat input (default 25; 0 = off).
		private bool entryCutoff()
		{
			if (GxConfig.SessionExit == ESessionExit.HoldOvernight || !gxPastFlatCutoff(etToExchangeHhmm(_SandboxRules.FlatByEtHhmm(0, Bars.Info.Name, m_rthValueEnd)), NoEntryMinutesBeforeFlat)) return false;   // #146 date-aware cutoff
			DateTime day = GlobexDate(Bars.Time[0]);
			if (day != m_cutoffLogDay) { m_cutoffLogDay = day; if (journalOn()) trace(ETraceLevel.Journal, "entry blocked: " + gxEntryCutoffNote(etToExchangeHhmm(_SandboxRules.FlatByEtHhmm(0, Bars.Info.Name, m_rthValueEnd)), NoEntryMinutesBeforeFlat)); }
			noteSkip("entry window (flat-by)");
			return true;
		}
		private bool hostGate(bool buy)
		{
			if (entryCutoff()) return false;   // Coder 2026-11-22: no entry on or after the flat-by cutoff bar (it would fill after the cutoff)
			if (Gate == ESandboxGate.Off) return true;
			double poc = double.NaN, sma = double.NaN, prev = double.NaN, atr = double.NaN, hi = Bars.High[0], lo = Bars.Low[0];
			int fam = 0, ranges = 0;
			string notReady;
			try
			{
				SessionStats s = Session;
				if (s != null) { hi = s.rthHigh; lo = s.rthLow; prev = s.priorRthClose; }
				atr = averageTrueRange(Bars, 14);
				if (Gate == ESandboxGate.ValueMigration) { VpExtra prior = PriorRthProfile(); if (prior != null) poc = prior.poc; }
				if (_EntryGates.GateReadsDaily((EEntryGate)(int)Gate) && NeedsDaily) { _DailyContext d = DailyContext; if (d != null) sma = d.Sma200; }
				if (Gate == ESandboxGate.ThreeFamily && DvpConfig.enabled) dvpFamiliesAt(1, Bars.Close[0], 0.3, out fam, out ranges);
				notReady = _EntryGates.GateNotReady((EEntryGate)(int)Gate, poc, sma, prev, atr, DvpConfig.enabled);
			}
			catch (Exception ex) { notReady = ex.GetType().Name; }
			if (notReady != null) { gateWarn(notReady); logGateSkip((EEntryGate)(int)Gate, buy, notReady, poc, hi, lo, atr, sma, prev, fam); return false; }
			bool ok = _EntryGates.GateAllows((EEntryGate)(int)Gate, buy, Bars.Close[0], poc, hi, lo, atr, sma, prev, fam);
			gateLog(ok, buy); if (!ok) logGateSkip((EEntryGate)(int)Gate, buy, null, poc, hi, lo, atr, sma, prev, fam);
			return ok;
		}

		// Gate dependencies (owner-approved follow-up to batch 1). Gate is an input, so what it reads is turned on in StartCalc,
		// before base.StartCalc builds the engines. Gate = Off changes nothing; switching back to Off restores what was forced.
		private bool m_gateOwnForced, m_gateDailyForced, m_gateDvpForced;
		private EDevelopingSource m_gateSrcWas; private EOwnProfileWindow m_gateWinWas;
		private DateTime m_gateWarnDay = DateTime.MinValue;
		private void applyGateNeeds()
		{
			if (m_gateOwnForced) { DevelopingSource = m_gateSrcWas; OwnProfileWindow = m_gateWinWas; m_gateOwnForced = false; }
			if (m_gateDailyForced) { NeedsDaily = false; m_gateDailyForced = false; }
			if (m_gateDvpForced) { DvpConfig.enabled = false; m_gateDvpForced = false; }
			m_gateWarnDay = m_gateLogDay = DateTime.MinValue;
			bool own, daily, dvp;
			_EntryGates.GateNeeds((EEntryGate)(int)Gate, false, out own, out daily, out dvp);
			if (own && !(DevelopingSource == EDevelopingSource.Own && OwnProfileWindow == EOwnProfileWindow.Rth))
			{ m_gateSrcWas = DevelopingSource; m_gateWinWas = OwnProfileWindow; DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth; m_gateOwnForced = true; }
			if (daily && !NeedsDaily) { NeedsDaily = true; m_gateDailyForced = true; }
			if (dvp && !DvpConfig.enabled) { DvpConfig.enabled = true; m_gateDvpForced = true; }
			if (Gate != ESandboxGate.Off && traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, "gate " + Gate + " needs ownRth(" + own + ") daily(" + daily + ") dvp(" + dvp + ") forced(" + m_gateOwnForced + "," + m_gateDailyForced + "," + m_gateDvpForced + ")");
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
		private void honorExit(double entry, double risk)
		{
			double t1; int pct; bool be;
			if (!ExitConfig.PresetParams((EGxPreset)(int)ExitMode, out t1, out pct, out be)) return;
			int qty = _SandboxRules.ScaleQty(ExitMode, false);
			if (qty > 1 && journalOn()) trace(ETraceLevel.Warning, "multi-contract size " + qty);
			if (qty > 1 && risk > 0 && qty * risk * Bars.Info.BigPointValue > equityAvailable(0.01))
			{
				if (journalOn()) trace(ETraceLevel.Error, "skipped: multi-contract risk exceeds 1 percent"); logRiskSkip(risk, qty);
				m_done = true; m_resting.On = false; return;
			}
			GxConfig.TargetMode = pct > 0 ? ETargetMode.ScaleOutThenRunner : ETargetMode.SingleTarget;
			GxConfig.T1Unit = ETriggerUnit.RMultiple;
			GxConfig.T1Value = t1;
			GxConfig.T1ScalePct = pct;
			GxConfig.FinalTargetUnit = ETriggerUnit.RMultiple;
			GxConfig.FinalTargetValue = t1;
			if (be) GxConfig.BreakEven = EBreakEven.AfterT1;
			GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;
		}


		private DateTime m_bookDay = DateTime.MinValue;
		private bool sandboxBook()
		{
			DateTime bookDay = tradingDayKey(Bars.Time[0]);   // Analyst MC17 (A2-32/A2-35): one trade per anchor per day, so a fill on an earlier
			if (bookDay != m_bookDay) { m_bookDay = bookDay; m_resting.Filled = false; m_resting.SeenEntries = 0; }   // trading day never blocks today (Rest returned Done forever)
			int anchor = m_anchor;
			bool window = !gxPastFlatCutoff(etToExchangeHhmm(_SandboxRules.FlatByEtHhmm(0, Bars.Info.Name, m_rthValueEnd)));
			ERestStep step = m_resting.Step(anchor, window);
			if (step == ERestStep.Done) { m_done = true; return true; }
			if (step != ERestStep.Resend) return false;
			if (m_restBuy)
			{
				{ if (hostGate(true)) m_le.Send(m_restPx, m_restQty); }
			}
			else
			{
			}
			return true;
		}

	}
}