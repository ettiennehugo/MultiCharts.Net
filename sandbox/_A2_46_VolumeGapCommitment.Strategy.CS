// ## 1. Identity
// Catalogue ID: A2-46
// ID mapping: A2-46 -> _A2_46_VolumeGapCommitment.Strategy.CS (class _A2_46_VolumeGapCommitment).
// Name: A2-46 volume-gap commitment
// Header version: 1
// Rules version: catalogue specification under the A2-46 heading, rewritten 2026-11-15.
// Study class: _A2_46_VolumeGapCommitment
// File: sandbox/_A2_46_VolumeGapCommitment.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/trading-idea-catalogue.md, the A2-46 heading and its Analyst 2 specification.
// Taken from the source: the entry, the filters, the stop, the target and the time exit named there.
// Research assumption: ASSUMPTION: ASSUMPTION: adjacent HVNs on the 10-session composite are the gap edges, and the price width must be at least one 30-minute ATR. The 0.35 row-volume test is not applied because the volume of the rows between two nodes is not a public field. The 30-minute ATR is the mean of 14 non-overlapping 30 one-minute ranges. The 5-minute closes and ATR5 come from closed Data2 5-minute bars. The window is RthStart plus 15 minutes through RthStart plus 5 hours. Two contracts (coding-plan decision 10): GX takes T1, 1 lot, at the far gap edge minus 1 tick and the other lot at the far node's peak; the trailing runner needs a third lot and is not sent.
//
// ## 3. Hypothesis
// Mechanism: the catalogue entry. This file does not add a claim beyond that entry.
// Link: specs/trading-idea-catalogue.md, the A2-46 heading. Do not paste the entry.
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
// Chart: Data1 = 1-minute. Data2 = 5-minute (Coder 2026-11-22: the entry timeframe; it was declared 30-minute and never read).
// Data1: the chart. Tests use data through 2024-12-31 only.
// Data2: the same instrument on 5-minute bars. CalcBar reads closed Data2 bars only, through HtfClosedBar, for the 5-minute closes and ATR5. ATR30 is built from Data1 30-minute blocks.
// Further series: Not applicable
// Warmup: the average or profile the rule names.
//
// ## 9. Entry and filters
// All of these must be true: the catalogue trigger and the 1 percent budget when an order is sent.
// Skip when: rollOn on a futures profile idea, the profile or average is not ready, or the budget fails.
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
// Exit orders: GX exitPlan and exitBar. The stop is the nearer gap edge minus 0.25 times the 5-minute ATR. T1 (1 lot) is the far gap edge minus 1 tick and the other lot targets the far node peak. MaxHoldDays is 1. GX holds it overnight (SessionExit HoldOvernight, no flat at the session value end); MaxHoldDays 1 closes it at the next trading session's flat-by cutoff (session end minus 5 minutes, early-close aware; an evening entry belongs to the next trading date), if no stop or target fills first (owner decision 2026-11-22: keep holding overnight); the entry window stays RthStart plus 15 minutes through plus 5 hours.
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
// Other: ASSUMPTION: ASSUMPTION: adjacent HVNs on the 10-session composite are the gap edges, and the price width must be at least one 30-minute ATR. The 0.35 row-volume test is not applied because the volume of the rows between two nodes is not a public field. The 30-minute ATR is the mean of 14 non-overlapping 30 one-minute ranges. The 5-minute closes and ATR5 come from closed Data2 5-minute bars. The window is RthStart plus 15 minutes through RthStart plus 5 hours. Two contracts (coding-plan decision 10): GX takes T1, 1 lot, at the far gap edge minus 1 tick and the other lot at the far node's peak; the trailing runner needs a third lot and is not sent.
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
// logSignal tag: A2-46
// Skip / flatten lines: the trace strings in this file.
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay.
// Market tag: futures-only
// ASSUMPTION: ASSUMPTION: adjacent HVNs on the 10-session composite are the gap edges, and the price width must be at least one 30-minute ATR. The 0.35 row-volume test is not applied because the volume of the rows between two nodes is not a public field. The 30-minute ATR is the mean of 14 non-overlapping 30 one-minute ranges. The 5-minute closes and ATR5 come from closed Data2 5-minute bars. The window is RthStart plus 15 minutes through RthStart plus 5 hours. Two contracts (coding-plan decision 10): GX takes T1, 1 lot, at the far gap edge minus 1 tick and the other lot at the far node's peak; the trailing runner needs a third lot and is not sent.
// IOG is disabled.


using System;
using System.Collections.Generic;
using PowerLanguage.Function;
namespace PowerLanguage.Strategy
{
	[IOGMode(IOGMode.Disabled)]
	public class _A2_46_VolumeGapCommitment : _VolumeProfileFuturesBase
	{
		private IOrderMarket m_le, m_se;
		private bool m_done; private DateTime m_day = DateTime.MinValue;
		private double m_lo, m_hi, m_pLo = double.NaN, m_pHi = double.NaN;   // gap edges; the peaks of the lower and upper nodes (catalogue P_lo / P_hi)
		[Input] public ESandboxGate Gate { get; set; }
		[Input] public ESandboxExit ExitMode { get; set; }
		private readonly RestingEntry m_resting; private double m_restPx; private bool m_restBuy; private int m_restQty = 1;

		public _A2_46_VolumeGapCommitment(object _ctx) : base(_ctx) { m_resting = new RestingEntry(this); Gate = ESandboxGate.Off; ExitMode = ESandboxExit.Off; }
		protected override void Create()
		{
			base.Create(); RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   // composites from Own RTH profiles, not MC's Volume Profile (not on the research charts)
			GxOrderPrefix = "A246"; createGxOrders();
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A246LE", EOrderAction.Buy));
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A246SE", EOrderAction.SellShort));
		}
		/// <summary>Analyst MC17 run: Data1 lookback past MaxBarsBack 49 comes from the engine ring (see ringAgo).</summary>
		private RingBar lbBar(int ago) { return ringAgo(1, ago); }

		protected override void StartCalc()
		{
			applyGateNeeds();   // before base.StartCalc: the gate input decides which engines start
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			_SandboxRules.ApplyPit(Bars.Info.Name, ref m_rthStart, ref m_rthEnd, ref m_rthValueEnd, Bars.Sessions != null && Bars.Sessions.Count > 0 ? _SandboxRules.DaytimeEnd(Bars.Sessions[Bars.Sessions.Count - 1].EndTime) : TimeSpan.Zero);
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   /* Analyst MC17 (A2-13): DevelopingSource is an [Input]; the chart's saved value replaces the Create() value, so re-apply it */ DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc(); requireRing(1, 2000, "A2-46 lookback");   /* Analyst MC17: deep Data1 lookback without raising MaxBarsBack 49 */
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

		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (sandboxBook()) return;
			exitBar();
			DateTime day = GlobexDate(Bars.Time[0]);
			if (day != m_day) { m_day = day; m_done = false; m_resting.Filled = false; m_resting.On = false; }
			// Coder 2026-11-22: the commitment test reads closed Data2 5-minute bars (Data2 = 5-minute, the entry timeframe): this
			// 5-minute close against the previous one (Close[1] was the previous 1-minute close, so a one-minute spike could pass).
			bool stamp5 = newNativeBar() && nativeReady(14);
			double c5 = double.NaN, prev5 = double.NaN;
			if (stamp5) { double o, h, l, v, po, ph, pl, pv; nativeBar(0, out o, out h, out l, out c5, out v); nativeBar(1, out po, out ph, out pl, out prev5, out pv); }
			if (StrategyInfo.MarketPosition != 0 || m_done || rollSkip() || !IsRth()) return;
			TimeSpan tod = sessionClock(Bars.Time[0]);
			if (tod < m_rthStart.Add(TimeSpan.FromMinutes(15)) || tod > m_rthStart.Add(TimeSpan.FromHours(5))) return;
			if (!IsExist(2)) { logMissingData("Data2"); return; }
			if (!stamp5 || double.IsNaN(prev5)) return;
			double atr30 = blockAtr(30, 14), atr5 = nativeAtr(14);   // ATR30 from Data1 30-minute blocks; ATR5 from the Data2 5-minute bars
			if (!(atr30 > 0) || !(atr5 > 0) || !findGap(atr30)) return;
			double g = m_hi - m_lo;
			bool up = c5 >= m_lo + 0.15 * g && c5 < m_hi && prev5 < m_lo + 0.15 * g;
			bool dn = c5 <= m_hi - 0.15 * g && c5 > m_lo && prev5 > m_hi - 0.15 * g;
			if (!up && !dn) return;
			double entry = Bars.Close[0];
			double stop = up ? m_lo - 0.25 * atr5 : m_hi + 0.25 * atr5;
			stop = widen(up, entry, stop);
			if (!budget(entry, stop)) { m_done = true; return; }
			GxConfig.MaxHoldDays = 1;
			arm(up, entry, stop, up ? m_hi - tickSize() : m_lo + tickSize(), up ? m_pHi : m_pLo, up ? "A246LE" : "A246SE");
			if (up) { if (hostGate(true)) m_le.Send(2); } else { if (hostGate(false)) m_se.Send(2); }
		}
		private double blockAtr(int width, int n)
		{
			if (Bars.CurrentBar < width * n + 1) return double.NaN;
			double s = 0;
			for (int k = 0; k < n; k++)
			{
				double hi = double.MinValue, lo = double.MaxValue;
				for (int i = k * width; i < (k + 1) * width; i++) { hi = Math.Max(hi, lbBar(i).h); lo = Math.Min(lo, lbBar(i).l); }
				s += hi - lo;
			}
			return s / n;
		}
		private bool findGap(double atr)
		{
			VpExtra comp = Composite(1, 10);
			if (comp == null || comp.hvns == null || comp.hvns.Count < 2) return false;
			List<Node> nodes = new List<Node>(comp.hvns);
			nodes.Sort((a, b) => a.low.CompareTo(b.low));
			double best = 0; bool any = false;
			for (int i = 0; i + 1 < nodes.Count; i++)
			{
				double gap = nodes[i + 1].low - nodes[i].high;
				double smaller = Math.Min(nodes[i].peakVol, nodes[i + 1].peakVol);
				if (!(gap >= atr) || !(smaller > 0)) continue;
				if (gap > best) { best = gap; m_lo = nodes[i].high; m_hi = nodes[i + 1].low; m_pLo = nodes[i].peak; m_pHi = nodes[i + 1].peak; any = true; }
			}
			return any;
		}

		private int floorTicks()
		{
			try { InstrumentProfile p = InstrumentProfileOf(1); if (p != null && p.costFloorTicks > 0) return p.costFloorTicks; }
			catch (Exception) { }
			return 1;
		}
		private double widen(bool longSide, double entry, double stop)
		{
			double floor = floorTicks() * tickSize();
			if (longSide && entry - stop < floor) return entry - floor;
			if (!longSide && stop - entry < floor) return entry + floor;
			return stop;
		}
		private bool budget(double entry, double stop)
		{
			int qty = 2; if (journalOn()) trace(ETraceLevel.Warning, "multi-contract size " + qty); bool ok = riskBudgetOk(entry, stop, qty); if (!ok && journalOn()) trace(ETraceLevel.Error, "skipped: multi-contract risk exceeds 1 percent"); return ok;
		}

		private void arm(bool longSide, double entry, double stop, double t1Price, double peak, string name)
		{   // Coder 2026-11-22 (catalogue: "T1 50% at the upper gap edge - 1 tick; T2 25% at P_hi; runner ..."): the 2-contract entry
			// (coding-plan decision 10) is planned as 2 lots, T1 1 lot at the far gap edge - 1 tick and the other lot at the far node's
			// peak P_hi. It was planned as 1 lot against Send(2). Two lots leave no third piece for the catalogue's trailing runner.
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			double t1 = longSide ? t1Price - entry : entry - t1Price, fin = longSide ? peak - entry : entry - peak;
			bool scale = t1 > 0 && fin > t1;
			GxConfig.TargetMode = scale ? ETargetMode.ScaleOutThenRunner : ETargetMode.SingleTarget;
			GxConfig.T1Unit = ETriggerUnit.Points; GxConfig.T1Value = scale ? t1 : 0; GxConfig.T1ScalePct = 50;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			GxConfig.FinalTargetValue = scale ? fin : Math.Abs(t1Price - entry);
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.HoldOvernight;
			GxConfig.FlatByHHMM = etToExchangeHhmm(_SandboxRules.FlatByEtHhmm(0, Bars.Info.Name, m_rthValueEnd));
			GxConfig.TimeStopMinutes = 0;
			GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;
			ExitMarket mkt = new ExitMarket();
			mkt.Tick = tickSize();
			try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			mkt.EntryStop = stop; mkt.SignalLow = Bars.Low[0]; mkt.SignalHigh = Bars.High[0];
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = 1;
			exitPlan(longSide, entry, stop, 2, mkt, name);   // the plan covers both contracts sent with Send(2)
		}

		// Coder 2026-11-22 (Analyst native retest of #152: A2-11 / A2-32 entries filled after the 15:55 ET flat-by cutoff): a study whose
		// position is flat by the session cutoff sends no entry on or after the cutoff bar (session end minus 5 minutes, early-close
		// aware) until 18:00 ET. Entries that GX holds overnight (SessionExit HoldOvernight) are not blocked.
		private DateTime m_cutoffLogDay = DateTime.MinValue;
		private bool entryCutoff()
		{
			if (GxConfig.SessionExit == ESessionExit.HoldOvernight || !gxPastFlatCutoff(etToExchangeHhmm(_SandboxRules.FlatByEtHhmm(0, Bars.Info.Name, m_rthValueEnd)))) return false;   // #146 date-aware cutoff
			DateTime day = GlobexDate(Bars.Time[0]);
			if (day != m_cutoffLogDay) { m_cutoffLogDay = day; if (journalOn()) trace(ETraceLevel.Journal, "entry blocked: at or after the flat-by cutoff"); }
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
			int anchor = 0;
			bool window = !gxPastFlatCutoff(etToExchangeHhmm(_SandboxRules.FlatByEtHhmm(0, Bars.Info.Name, m_rthValueEnd)));
			ERestStep step = m_resting.Step(anchor, window);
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