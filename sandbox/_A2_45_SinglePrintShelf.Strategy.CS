// ## 1. Identity
// Catalogue ID: A2-45
// ID mapping: A2-45 -> _A2_45_SinglePrintShelf.Strategy.CS (class _A2_45_SinglePrintShelf).
// Name: A2-45 single-print shelf as a destination
// Header version: 1
// Rules version: catalogue specification under the A2-45 heading, rewritten 2026-11-15.
// Study class: _A2_45_SinglePrintShelf
// File: sandbox/_A2_45_SinglePrintShelf.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/trading-idea-catalogue.md, the A2-45 heading and its Analyst 2 specification.
// Taken from the source: the entry, the filters, the stop, the target and the time exit named there.
// Research assumption: ASSUMPTION: A shelf is a SinglePrints run of at least 4 rows on a completed profile from the last 5 sessions. The near edge is the edge closer to price. ASSUMPTION: two contracts (coding-plan decision 10): GX takes T1 (60 percent, 1 lot) at the near edge minus 1 tick, moves the stop to entry, and runs the other lot to the far edge minus 1 tick. The decision bar is a 1-minute close whose session clock is on a 15-minute boundary. The 10:00 clock is RthStart plus 30 minutes.
//
// ## 3. Hypothesis
// Mechanism: the catalogue entry. This file does not add a claim beyond that entry.
// Link: specs/trading-idea-catalogue.md, the A2-45 heading. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: see CalcBar. Closed bar only.
// Management: two contracts when this file trades (T1 lot and runner). Size is never cut to fit the stop.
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
// Chart: Data1 = 1-minute. Data2 = 15-minute.
// Data1: the chart. Tests use data through 2024-12-31 only.
// Data2: Not applicable unless CalcBar reads it.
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
// Exit orders: GX exitPlan (stop, T1 at the near edge, runner to the far edge, break-even after T1) and exitBar. Flat at the session value end.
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
// Engine settings enabled: set in code. RollDetection = Table (the CME roll-date table from the Data1 profile, contract years 2000-2035, RollTableFromProfile; Off on a non-futures symbol). They are not strategy inputs. DevelopingSource = Own and OwnProfileWindow = Rth: shelves, VA migration and the composite HVNs come from completed Own RTH profiles; MC's Volume Profile is not needed on the chart.
//
// ## 16. Pitfalls
// Lookahead: orders from a closed bar.
// Repaint: Not applicable.
// Survivorship: Not applicable
// Rolls: RollDetection Table (CME roll-date table) when the base is the futures profile base.
// Data quality: Not yet verified on a chart.
// Other: ASSUMPTION: A shelf is a SinglePrints run of at least 4 rows on a completed profile from the last 5 sessions. The near edge is the edge closer to price. ASSUMPTION: two contracts (coding-plan decision 10): GX takes T1 (60 percent, 1 lot) at the near edge minus 1 tick, moves the stop to entry, and runs the other lot to the far edge minus 1 tick. The decision bar is a 1-minute close whose session clock is on a 15-minute boundary. The 10:00 clock is RthStart plus 30 minutes.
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
// logSignal tag: A2-45
// Skip / flatten lines: the trace strings in this file.
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay.
// Market tag: futures-only
// ASSUMPTION: A shelf is a SinglePrints run of at least 4 rows on a completed profile from the last 5 sessions. The near edge is the edge closer to price. ASSUMPTION: two contracts (coding-plan decision 10): GX takes T1 (60 percent, 1 lot) at the near edge minus 1 tick, moves the stop to entry, and runs the other lot to the far edge minus 1 tick. The decision bar is a 1-minute close whose session clock is on a 15-minute boundary. The 10:00 clock is RthStart plus 30 minutes.
// IOG is disabled.


using System;
using System.Collections.Generic;
using PowerLanguage.Function;

namespace PowerLanguage.Strategy
{
	[IOGMode(IOGMode.Disabled)]
	public class _A2_45_SinglePrintShelf : _VolumeProfileFuturesBase
	{
		private IOrderMarket m_le, m_se, m_lx, m_sx;
		private bool m_done; private DateTime m_day = DateTime.MinValue; private double m_near, m_far;
		[Input] public ESandboxGate Gate { get; set; }
		[Input] public ESandboxExit ExitMode { get; set; }
		private readonly RestingEntry m_resting; private double m_restPx; private bool m_restBuy; private int m_restQty = 1;

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		public _A2_45_SinglePrintShelf(object _ctx) : base(_ctx) { m_resting = new RestingEntry(this); NoEntryMinutesBeforeFlat = 25; Gate = ESandboxGate.Off; ExitMode = ESandboxExit.Off; }
		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			Vwap1Type = EVwapType.Session; Vwap1DataStream = 1;
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   // Coder 2026-11-22 (Analyst Set2: 0 trades): shelves from Own RTH profiles, not MC's Volume Profile (not on the research charts)
			GxOrderPrefix = "A245"; createGxOrders();
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A245LE", EOrderAction.Buy));
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A245SE", EOrderAction.SellShort));
		}
		/// <summary>Analyst MC17 run: Data1 lookback past MaxBarsBack 49 comes from the engine ring (see ringAgo).</summary>
		private RingBar lbBar(int ago) { return ringAgo(1, ago); }

		protected override void StartCalc()
		{
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   /* Coder 2026-11-22: DevelopingSource is an [Input]; the chart's saved value replaces the Create() value, so re-apply it */
			m_chk = new int[5]; m_chkDay = DateTime.MinValue;
			applyGateNeeds();   // before base.StartCalc: the gate input decides which engines start
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			_SandboxRules.ApplyPit(Bars.Info.Name, ref m_rthStart, ref m_rthEnd, ref m_rthValueEnd, Bars.Sessions != null && Bars.Sessions.Count > 0 ? _SandboxRules.DaytimeEnd(Bars.Sessions[Bars.Sessions.Count - 1].EndTime) : TimeSpan.Zero);
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc(); requireRing(1, 2000, "A2-45 lookback");   /* Analyst MC17: deep Data1 lookback without raising MaxBarsBack 49 */
		}

		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (sandboxBook()) return;
			
			exitBar();
			DateTime day = GlobexDate(Bars.Time[0]);
			if (day != m_day) { m_day = day; m_done = false; m_resting.Filled = false; m_resting.On = false; }
			if (StrategyInfo.MarketPosition != 0 || m_done || rollSkip() || !IsRth()) return;
			TimeSpan tod = sessionClock(Bars.Time[0]);
			if (tod < m_rthStart.Add(TimeSpan.FromMinutes(30))) return;
			if (!IsExist(2)) { logMissingData("Data2"); return; }
			if (((int)tod.TotalMinutes) % 15 != 0 || Bars.CurrentBar < 30 * 15) return;
			double atr30 = atrOf(30, 14), atr15 = atrOf(15, 14);
			double vwap = CurrentVwap1;
			if (!(atr30 > 0) || !(atr15 > 0) || double.IsNaN(vwap)) return;
			chkDay();
			if (!pickShelf(atr30)) { m_chk[0]++; return; }
			bool up = m_near > Bars.Close[0];
			// Coder 2026-11-22: the filters skip this decision bar only (catalogue: "skip if..."); they no longer end the day at the first check
			if (migrationAgainst(up) || hvnBetween(up)) { m_chk[1]++; return; }
			double priorHigh = blockExtreme(15, 1, true), priorLow = blockExtreme(15, 1, false);
			double thisLow = blockExtreme(15, 0, false), thisHigh = blockExtreme(15, 0, true);
			bool bos = up ? Bars.Close[0] > priorHigh && Bars.Close[0] > vwap : Bars.Close[0] < priorLow && Bars.Close[0] < vwap;
			if (!bos) { m_chk[2]++; return; }
			double entry = Bars.Close[0];
			double structural = up ? Math.Min(thisLow, priorLow) : Math.Max(thisHigh, priorHigh);
			structural = up ? structural - tickSize() : structural + tickSize();
			double atrStop = up ? entry - atr15 : entry + atr15;
			double stop = up ? Math.Min(structural, atrStop) : Math.Max(structural, atrStop);
			stop = widen(up, entry, stop);
			if (up ? m_near - entry < Math.Abs(entry - stop) : entry - m_near < Math.Abs(entry - stop)) { m_chk[3]++; m_done = true; return; }
			if (!budget(entry, stop)) { m_chk[4]++; m_done = true; return; }
			arm(up, entry, stop, m_near, m_far, up ? "A245LE" : "A245SE", 0);
			if (up) { if (hostGate(true)) m_le.Send(2); } else { if (hostGate(false)) m_se.Send(2); }
		}
		// Coder 2026-11-22: one Journal line per trading day with the decision-bar skip counts, so a zero-trade run shows where it stops.
		private int[] m_chk = new int[5]; private DateTime m_chkDay = DateTime.MinValue;
		private void chkDay()
		{
			DateTime d = GlobexDate(Bars.Time[0]);
			if (d == m_chkDay) return;
			if (m_chkDay != DateTime.MinValue && journalOn())
				trace(ETraceLevel.Journal, "A2-45 " + m_chkDay.ToString("yyyy-MM-dd") + " checks noShelf(" + m_chk[0] + ") filter(" + m_chk[1] + ") noBos(" + m_chk[2] + ") t1UnderR(" + m_chk[3] + ") budget(" + m_chk[4] + ")");
			m_chkDay = d; for (int i = 0; i < m_chk.Length; i++) m_chk[i] = 0;
		}
		private double blockExtreme(int minutes, int ago, bool high)
		{
			double v = high ? double.MinValue : double.MaxValue;
			int from = ago * minutes;
			for (int i = from; i < from + minutes; i++) v = high ? Math.Max(v, lbBar(i).h) : Math.Min(v, lbBar(i).l);
			return v;
		}
		private double atrOf(int minutes, int length)
		{
			double sum = 0; int n = 0;
			for (int k = 0; k < length; k++)
			{
				double h = blockExtreme(minutes, k, true), l = blockExtreme(minutes, k, false);
				double prev = k + 1 < Bars.CurrentBar / minutes ? lbBar((k + 1) * minutes).c : l;
				double tr = Math.Max(h - l, Math.Max(Math.Abs(h - prev), Math.Abs(l - prev)));
				sum += tr; n++;
			}
			return n > 0 ? sum / n : 0;
		}
		private bool migrationAgainst(bool up)
		{
			List<VpExtra> profs = migrationProfiles(1, 2);   // Coder 2026-11-22: completed Own RTH profiles (RecentCompletedProfiles reads MC's Volume Profile only)
			if (profs == null || profs.Count < 2) return false;
			double mid0 = (profs[0].vah + profs[0].val) / 2.0, mid1 = (profs[1].vah + profs[1].val) / 2.0;
			return up ? mid0 < mid1 : mid0 > mid1;
		}
		private bool hvnBetween(bool up)
		{
			VpExtra comp = Composite(1, 5);
			if (comp == null || comp.hvns == null) return false;
			int n = 0;
			foreach (Node node in comp.hvns)
			{
				bool between = up ? node.peak > Bars.Close[0] && node.peak < m_near : node.peak < Bars.Close[0] && node.peak > m_near;
				if (between) n++;
			}
			return n >= 2;
		}
		
		private bool pickShelf(double atr)
		{
			List<VpExtra> profs = migrationProfiles(1, 5);   // Coder 2026-11-22: completed Own RTH profiles (RecentCompletedProfiles reads MC's Volume Profile only)
			double best = double.MaxValue; bool any = false;
			if (profs == null) return false;
			foreach (VpExtra e in profs)
			{
				foreach (double[] run in SinglePrints(e, 4))
				{
					double lo = run[0], hi = run[1];
					double near = Math.Abs(Bars.Close[0] - lo) < Math.Abs(Bars.Close[0] - hi) ? lo : hi;
					double far = near == lo ? hi : lo;
					double dist = Math.Abs(near - Bars.Close[0]);
					if (dist < 0.5 * atr || dist > 2.5 * atr || Session == null) continue;
					bool filled = near > Bars.Close[0] ? Session.rthHigh >= near : Session.rthLow > 0 && Session.rthLow <= near;
					if (filled) continue;
					if (dist < best) { best = dist; m_near = near; m_far = far; any = true; }
				}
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
		private void arm(bool longSide, double entry, double stop, double near, double far, string name, int holdDays)
		{   // Coder 2026-11-22 (catalogue: "T1 = 60% at E_n - 1 tick; runner to the far edge E_f - 1 tick; stop to entry after T1"): the
			// 2-contract entry (coding-plan decision 10) is planned as 2 lots, T1 (60 percent, 1 lot) at the near edge and the runner at the far edge.
			double tick = tickSize();
			double t1 = Math.Abs((longSide ? near - tick : near + tick) - entry), fin = Math.Abs((longSide ? far - tick : far + tick) - entry);
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			bool runner = fin > t1 && t1 > 0;
			GxConfig.TargetMode = runner ? ETargetMode.ScaleOutThenRunner : t1 > 0 ? ETargetMode.SingleTarget : ETargetMode.None;
			GxConfig.T1Unit = ETriggerUnit.Points; GxConfig.T1Value = t1; GxConfig.T1ScalePct = 60;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			GxConfig.FinalTargetValue = runner ? fin : t1;
			GxConfig.BreakEven = runner ? EBreakEven.AfterT1 : EBreakEven.Off;
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = holdDays > 0 ? ESessionExit.HoldOvernight : ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = etToExchangeHhmm(_SandboxRules.FlatByEtHhmm(0, Bars.Info.Name, m_rthValueEnd));
			GxConfig.MaxHoldDays = holdDays;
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
		// Coder 2026-11-22 (owner 22:50 CT): catalogue 2.1 "no new entries after 15:30" as the NoEntryMinutesBeforeFlat input (default 25; 0 = off).
		private bool entryCutoff()
		{
			// A2-45 sits on #152 too (Analyst 4fbc309 item b), so it keeps the #152 form: the plain flat-by cutoff, then the window.
			if (GxConfig.SessionExit == ESessionExit.HoldOvernight) return false;
			if (!gxPastFlatCutoff(etToExchangeHhmm(_SandboxRules.FlatByEtHhmm(0, Bars.Info.Name, m_rthValueEnd)))   // #146 date-aware cutoff
				&& !gxPastFlatCutoff(etToExchangeHhmm(_SandboxRules.FlatByEtHhmm(0, Bars.Info.Name, m_rthValueEnd)), NoEntryMinutesBeforeFlat)) return false;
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