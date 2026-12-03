// ## 1. Identity
// Catalogue ID: SW-01
// ID mapping: SW-01 -> _SW_01_WeeklyBalanceBreak.Strategy.CS (class _SW_01_WeeklyBalanceBreak).
// Name: SW-01 weekly balance break
// Header version: 1
// Rules version: catalogue specification under the SW-01 heading, rewritten 2026-11-15.
// Study class: _SW_01_WeeklyBalanceBreak
// File: sandbox/_SW_01_WeeklyBalanceBreak.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/trading-idea-catalogue.md, the SW-01 heading and its Analyst 2 specification.
// Taken from the source: the entry, the filters, the stop, the target and the time exit named there.
// Research assumption: ASSUMPTION: ASSUMPTION: the balance is three completed weekly profiles whose value areas overlap by at least 60 percent of the narrower one. WeeklyProfiles is enabled. Two daily closes (taken at the flat window) beyond WeeklyComposite(3) by 0.1 times Atr20d; the balance and the composite edge are frozen at the first close. Then, from the next day, the first 60-minute higher low at an RTH hour close, buy; one trade per break. The stop is a quarter of the composite width back inside. The target is one width. Hold up to 15 sessions.
//
// ## 3. Hypothesis
// Mechanism: the catalogue entry. This file does not add a claim beyond that entry.
// Link: specs/trading-idea-catalogue.md, the SW-01 heading. Do not paste the entry.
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
// Chart: Data1 = 1-minute. Data2 = 60-minute.
// Data1: the chart. Tests use data through 2024-12-31 only.
// Data2: Not applicable unless CalcBar reads it.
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
// Exit orders: GX. Stop and target as above. MaxHoldDays is 15.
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
// Other: ASSUMPTION: ASSUMPTION: the balance is three completed weekly profiles whose value areas overlap by at least 60 percent of the narrower one. WeeklyProfiles is enabled. Two daily closes (taken at the flat window) beyond WeeklyComposite(3) by 0.1 times Atr20d; the balance and the composite edge are frozen at the first close. Then, from the next day, the first 60-minute higher low at an RTH hour close, buy; one trade per break. The stop is a quarter of the composite width back inside. The target is one width. Hold up to 15 sessions.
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
// logSignal tag: SW-01
// Skip / flatten lines: the trace strings in this file.
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay.
// Market tag: futures-only
// ASSUMPTION: ASSUMPTION: the balance is three completed weekly profiles whose value areas overlap by at least 60 percent of the narrower one. WeeklyProfiles is enabled. Two daily closes (taken at the flat window) beyond WeeklyComposite(3) by 0.1 times Atr20d; the balance and the composite edge are frozen at the first close. Then, from the next day, the first 60-minute higher low at an RTH hour close, buy; one trade per break. The stop is a quarter of the composite width back inside. The target is one width. Hold up to 15 sessions.
// IOG is disabled.


using System;
using System.Collections.Generic;
using PowerLanguage.Function;
namespace PowerLanguage.Strategy
{
	[IOGMode(IOGMode.Disabled)]
	public class _SW_01_WeeklyBalanceBreak : _VolumeProfileFuturesBase
	{
		private IOrderMarket m_le; private int m_out; private bool m_done, m_counted; private DateTime m_day = DateTime.MinValue;
		[Input] public ESandboxGate Gate { get; set; }
		[Input] public ESandboxExit ExitMode { get; set; }
		private readonly RestingEntry m_resting; private double m_restPx; private bool m_restBuy; private int m_restQty = 1;

		public _SW_01_WeeklyBalanceBreak(object _ctx) : base(_ctx) { m_resting = new RestingEntry(this); Gate = ESandboxGate.Off; ExitMode = ESandboxExit.Off; }
		protected override void Create() { base.Create(); RollDetection = ERollDetection.Table; RollTableFromProfile = true; GxOrderPrefix = "SW01"; createGxOrders(); m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "SW01LE", EOrderAction.Buy)); }
		/// <summary>Analyst MC17 run: Data1 lookback past MaxBarsBack 49 comes from the engine ring (see ringAgo).</summary>
		private RingBar lbBar(int ago) { return ringAgo(1, ago); }

		protected override void StartCalc() {
			applyGateNeeds();   // before base.StartCalc: the gate input decides which engines start
			_SandboxRules.ApplyPit(Bars.Info.Name, ref m_rthStart, ref m_rthEnd, ref m_rthValueEnd, Bars.Sessions != null && Bars.Sessions.Count > 0 ? _SandboxRules.DaytimeEnd(Bars.Sessions[Bars.Sessions.Count - 1].EndTime) : TimeSpan.Zero);

		if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
 NeedsDaily = true; DailyConfig.atrRestartOnRoll = false;   /* owner 2026-11-16: carry the 20-day ATR over the roll (PR #46) */ DailyConfig.atrLength = 20; WeeklyProfiles.enabled = true; DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc(); requireRing(1, 2000, "SW-01 lookback"); m_out = 0; m_counted = false; m_day = DateTime.MinValue; m_readyAfter = DateTime.MaxValue; m_dayState = "noCount"; for (int i = 0; i < m_chk.Length; i++) m_chk[i] = 0;   /* Analyst MC17: deep Data1 lookback without raising MaxBarsBack 49 */ }

		protected override void CalcBar()
		{
			base.CalcBar(); if (Bars.Status != EBarState.Close) return; exitBar();
			if (sandboxBook()) return;
			if (!IsExist(2)) { logMissingData("Data2"); return; }
			DateTime day = GlobexDate(Bars.Time[0]);
			if (day != m_day) { chkDay(); m_day = day; m_done = false; m_resting.Filled = false; m_resting.On = false; m_counted = false; }
			// Coder 2026-11-22 (Analyst 4fbc309: day(noCount) on 412 of 515 days): m_done is checked after the daily acceptance count.
			// Before, a budget skip at an hourly check (m_done) returned before the 15:50 count every day, so the break was never
			// re-checked: out stayed at 2+ for months (2023-05-31 to 2023-08-24) and the same skip repeated each day.
			if (StrategyInfo.MarketPosition != 0 || !IsRth()) return;
			TimeSpan tod = sessionClock(Bars.Time[0]);
			// Daily acceptance count on the first bar of the flat window (close - 5 minutes). Coder 2026-11-22 (Analyst Set3: 0 trades):
			// the balance (three overlapping weekly VAs) and the composite edge are taken when the FIRST acceptance close happens and
			// then frozen. Before, every bar re-checked the latest three weeks, so once the breakout week completed (Week(1) = the
			// breakout week, whose VA no longer overlaps) the next day's entry check returned early and the break could never trade.
			if (!m_counted && flatByDue(etToExchangeHhmm(_SandboxRules.FlatByEtHhmm(0, Bars.Info.Name, m_rthValueEnd)), out _))
			{
				m_counted = true;
				double atr = DailyContext.Atr20d;
				if (!(atr > 0)) m_dayState = "noAtr20d";
				else if (m_out == 0)
				{
					string why = balance();
					if (why != null) m_dayState = why;
					else if (Bars.Close[0] > m_compVah + 0.1 * atr) { m_eVah = m_compVah; m_eVal = m_compVal; m_out = 1; m_dayState = "accept1"; }
					else m_dayState = "balanceNoClose";
				}
				else if (Bars.Close[0] > m_eVah + 0.1 * atr) { m_out++; m_dayState = "accept" + m_out; if (m_out == 2) m_readyAfter = day; }
				else { m_out = 0; m_dayState = "acceptFailed"; }
			}
			if (m_done) return;
			// Entry: the first 60-minute higher low on a day AFTER the second acceptance close. Coder 2026-11-22: every RTH hour close
			// is checked (10:30, 11:30, ... ET), not only 10:30, and one trade per break.
			if (m_out < 2 || day <= m_readyAfter) return;
			int mins = (int)(tod - m_rthStart).TotalMinutes;
			if (mins < 60 || mins % 60 != 0 || Bars.CurrentBar < 130) return;
			m_chk[0]++;
			double lo = Bars.Low[0], prev = lbBar(60).l, hi = Bars.High[0];
			for (int i = 1; i < 60; i++) { lo = Math.Min(lo, lbBar(i).l); prev = Math.Min(prev, lbBar(60 + i).l); hi = Math.Max(hi, lbBar(i).h); }
			if (!(lo > prev)) { m_chk[1]++; return; }
			double w = m_eVah - m_eVal; if (!(w > 0)) { m_chk[2]++; return; }
			double entry = hi + tickSize();
			double stop = widen(true, entry, m_eVah - 0.25 * w);
			if (!budget(entry, stop)) { m_chk[3]++; m_done = true; if (journalOn()) trace(ETraceLevel.Error, $"SW-01 {Bars.Time[0]:yyyy-MM-dd HH:mm} skipped: risk exceeds 1 percent"); return; }
			m_chk[4]++;
			if (journalOn()) trace(ETraceLevel.Journal, $"SW-01 {Bars.Time[0]:yyyy-MM-dd HH:mm} entry {entry} stop {stop} target {entry + w} composite {m_eVal}-{m_eVah} W {w}");
			m_out = 0;   // one trade per break
			arm(true, entry, stop, entry + w, "SW01LE", 15); { if (hostGate(true)) m_le.Send(); }
		}

		// The balance at the first acceptance close: three completed weekly profiles, pairwise VA overlap >= 60 percent of the narrower,
		// and WeeklyComposite(3). Null when it holds (m_compVah / m_compVal set), else the failing gate for the checks line.
		private double m_compVah, m_compVal, m_eVah, m_eVal; private DateTime m_readyAfter = DateTime.MaxValue;
		private string balance()
		{
			if (CompletedWeeks < 3) return "weeksLt3";
			VpExtra a = Week(1), b = Week(2), c = Week(3), comp = WeeklyComposite(3);
			if (a == null || b == null || c == null) return "weekMissing";
			if (comp == null) return "compositeMissing(roll)";
			if (!overlap(a, b) || !overlap(b, c)) return "noOverlap";
			m_compVah = comp.vah; m_compVal = comp.val;
			return null;
		}

		// One Journal line per Globex day (like A2-45): the daily acceptance state, then the hourly entry checks.
		// day(noCount): the count did not run that day: in a position (held up to 15 days), or no RTH bar reached the flat window (a holiday).
		private readonly int[] m_chk = new int[5]; private string m_dayState = "noCount";
		private void chkDay()
		{
			if (m_day != DateTime.MinValue && journalOn())
				trace(ETraceLevel.Journal, "SW-01 " + m_day.ToString("yyyy-MM-dd") + " checks day(" + m_dayState + ") out(" + m_out + ") hourChecks(" + m_chk[0] + ") noHL(" + m_chk[1] + ") noWidth(" + m_chk[2] + ") budget(" + m_chk[3] + ") sent(" + m_chk[4] + ")");
			m_dayState = "noCount"; for (int i = 0; i < m_chk.Length; i++) m_chk[i] = 0;
		}
		private bool overlap(VpExtra x, VpExtra y)
		{
			double lo = Math.Max(x.val, y.val), hi = Math.Min(x.vah, y.vah);
			double narrow = Math.Min(x.vah - x.val, y.vah - y.val);
			return narrow > 0 && hi - lo >= 0.6 * narrow;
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
		private int m_timeStop, m_flatOverride;
		private bool budget(double a, double b) { return riskBudgetOk(a, b); }
		private void arm(bool buy, double entry, double stop, double target, string name, int holdDays)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			bool has = Math.Abs(target - entry) > tickSize();
			GxConfig.TargetMode = has ? ETargetMode.SingleTarget : ETargetMode.None;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			GxConfig.FinalTargetValue = has ? Math.Abs(target - entry) : 0;
			GxConfig.BreakEven = EBreakEven.Off; GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = holdDays > 0 ? ESessionExit.HoldOvernight : ESessionExit.FlatBy;
			GxConfig.MaxHoldDays = holdDays;
			GxConfig.FlatByHHMM = etToExchangeHhmm(_SandboxRules.FlatByEtHhmm(m_flatOverride, Bars.Info.Name, m_rthValueEnd));
			GxConfig.TimeStopMinutes = m_timeStop; GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;
			ExitMarket mkt = new ExitMarket(); mkt.Tick = tickSize();
			try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			mkt.EntryStop = stop; mkt.SignalLow = Bars.Low[0]; mkt.SignalHigh = Bars.High[0];
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = 1;
			exitPlan(buy, entry, stop, 1, mkt, name);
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