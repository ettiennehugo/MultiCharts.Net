// ## 1. Identity
// Catalogue ID: A2-32
// ID mapping: A2-32 -> _A2_32_SigmaMixture.Strategy.CS (class _A2_32_SigmaMixture).
// Name: A2-32 sigma-space mixture break
// Header version: 1
// Rules version: catalogue text, coded 2026-11-15 after main 9107598.
// Study class: _A2_32_SigmaMixture
// File: sandbox/_A2_32_SigmaMixture.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/trading-idea-catalogue.md heading for A2-32.
// Taken from the source: the Rules or Analyst 2 specification under that heading.
// Research assumption: ASSUMPTION: Levels come from _GmmProfileTracker.LastSigma.levels after each RTH close. The break is of the nearest translated component centre. The catalogue edge is z_k plus or minus one component sigma; that edge is not a separate field on SigmaMixtureResult, so the centre is used. The target is the next centre, passed to GX as a point distance. Flat 15:55. Two contracts (owner decision 2026-11-22 14:03 ET, "Make A2-32 2 contracts"): T1, lot 1, at the next centre; lot 2 runs to the centre beyond it, with the stop at entry after T1. A 50 percent scale at 0.5 of the way is not used.
//
// ## 3. Hypothesis
// Mechanism: the catalogue entry. This file does not add a claim beyond that entry.
// Link: specs/trading-idea-catalogue.md, the A2-32 heading. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: the catalogue rule, on a closed bar.
// Management: two contracts (owner decision 2026-11-22 14:03 ET, coding-plan decision 10): T1 (lot 1) at the next component centre, lot 2 a runner to the centre beyond, stop to entry after T1.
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
// Chart: Data1 = 1-minute.
// Data1: 1-minute unless section 22 says daily. Tests use data through 2024-12-31 only.
// Data2: named in section 22, or Not applicable.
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
// Other: ASSUMPTION: Levels come from _GmmProfileTracker.LastSigma.levels after each RTH close. The break is of the nearest translated component centre. The catalogue edge is z_k plus or minus one component sigma; that edge is not a separate field on SigmaMixtureResult, so the centre is used. The target is the next centre, passed to GX as a point distance. Flat 15:55. Two contracts (owner decision 2026-11-22 14:03 ET, "Make A2-32 2 contracts"): T1, lot 1, at the next centre; lot 2 runs to the centre beyond it, with the stop at entry after T1. A 50 percent scale at 0.5 of the way is not used.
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
// logSignal tag: A2-32
// Skip / flatten lines: the trace strings in the file.
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay.
// ASSUMPTION: Levels come from _GmmProfileTracker.LastSigma.levels after each RTH close. The break is of the nearest translated component centre. The catalogue edge is z_k plus or minus one component sigma; that edge is not a separate field on SigmaMixtureResult, so the centre is used. The target is the next centre, passed to GX as a point distance. Flat 15:55. Two contracts (owner decision 2026-11-22 14:03 ET, "Make A2-32 2 contracts"): T1, lot 1, at the next centre; lot 2 runs to the centre beyond it, with the stop at entry after T1. A 50 percent scale at 0.5 of the way is not used.
// IOG is disabled.


using System;
using System.Collections.Generic;
using PowerLanguage.Function;

namespace PowerLanguage.Strategy
{
	[IOGMode(IOGMode.Disabled)]
	public class _A2_32_SigmaMixture : _VolumeProfileFuturesBase
	{
		private IOrderMarket m_le, m_se;
		private IOrderMarket m_lxFlat, m_sxFlat;   // Analyst MC17: closes every contract still open at flat-by or from an earlier day
		private DateTime m_entryDay = DateTime.MinValue, m_openSkipDay = DateTime.MinValue;
		private _GmmProfileTracker m_gmm;
		private DateTime m_day = DateTime.MinValue;
		private bool m_fed, m_done;
		private int m_up, m_dn;
		private double m_upLvl = double.NaN, m_dnLvl = double.NaN;   // the nearest centre above / below, frozen while a break run is counting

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
		public _A2_32_SigmaMixture(object _ctx) : base(_ctx) { m_resting = new RestingEntry(this); NoEntryMinutesBeforeFlat = 25; Gate = EEntryGate.Off; ExitMode = EGxPreset.Off; SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault; }

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			ProfileStats.enabled = true;
			GxOrderPrefix = "A232"; createGxOrders();
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A232LE", EOrderAction.Buy));
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A232SE", EOrderAction.SellShort));
			m_lxFlat = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A232FLX", EOrderAction.Sell));
			m_sxFlat = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A232FSX", EOrderAction.BuyToCover));
		}

		protected override void StartCalc() {
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			entryGateNeeds(Gate, false);   // before base.StartCalc: the gate input decides which engines start (T-SR1 SR-3 home)

		if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
 DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc(); m_gmm = new _GmmProfileTracker(tickSize()); }


		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (sandboxBook()) return;
			exitBar();
			DateTime day = GlobexDate(Bars.Time[0]);
			if (day != m_day) { m_day = day; m_fed = m_done = false; m_resting.Filled = false; m_resting.On = false; m_up = m_dn = 0; m_upLvl = m_dnLvl = double.NaN; }
			int posNow = StrategyInfo.MarketPosition;
			if (posNow != 0 && (m_entryDay != day || flatByDue(-1, out _)))
			{   // Analyst MC17: close any remaining contract at flat-by or the next day (Coder 2026-11-22: the GX plan now covers both contracts; this stays as a backstop)
				if (journalOn()) trace(ETraceLevel.Journal, $"A2-32 {day:yyyy-MM-dd} flat: closing {Math.Abs(posNow)} remaining contract(s) from {m_entryDay:yyyy-MM-dd}");
				if (posNow > 0) m_lxFlat.Send(posNow); else m_sxFlat.Send(-posNow);
			}
			if (posNow != 0 && m_entryDay != day && m_openSkipDay != day)
			{ m_openSkipDay = day; if (journalOn()) trace(ETraceLevel.Journal, $"A2-32 {day:yyyy-MM-dd} entry skipped: position still open ({posNow} from {m_entryDay:yyyy-MM-dd})"); }
			SessionStats s = Session;
			if (s != null && s.rthComplete && !m_fed)
			{
				m_fed = true;
				List<RingBar> bars = SessionBars(day, true);
				if (bars != null) m_gmm.OnSessionClose(day, bars, rollOn(1));
				m_gmm.Levels();
			}
			if (StrategyInfo.MarketPosition != 0 || m_done || !IsRth()) return;
			if (ToEastern(Bars.Time[0]).TimeOfDay < new TimeSpan(10, 0, 0)) return;
			if (ToEastern(Bars.Time[0]).Minute % 15 != 0) return;   // Coder 2026-11-22 (catalogue: "2 consecutive 15m closes ... enter at the next 15m open"): only the 1m close that ends a 15-minute bar counts
			SigmaMixtureResult sig = m_gmm.LastSigma;
			if (sig == null || !sig.ok || sig.levels == null || sig.levels.Length < 2) return;
			double c = Bars.Close[0];
			double above = double.NaN, below = double.NaN;
			for (int i = 0; i < sig.levels.Length; i++)
			{
				double lv = sig.levels[i];
				if (lv > c && (double.IsNaN(above) || lv < above)) above = lv;
				if (lv < c && (double.IsNaN(below) || lv > below)) below = lv;
			}
			// A break is two closes beyond the centre that was nearest before the run began (the prior bar's nearest level).
			// Comparing with the nearest level to this close can never be true, because that level is beyond the close.
			m_up = !double.IsNaN(m_upLvl) && c > m_upLvl ? m_up + 1 : 0;
			m_dn = !double.IsNaN(m_dnLvl) && c < m_dnLvl ? m_dn + 1 : 0;
			if (m_up == 0) m_upLvl = above;
			if (m_dn == 0) m_dnLvl = below;
			if (m_up < 2 && m_dn < 2) return;
			if (journalOn()) trace(ETraceLevel.Journal, $"A2-32 {day:yyyy-MM-dd} break {(m_up >= 2 ? "above " + m_upLvl.ToString("F2") : "below " + m_dnLvl.ToString("F2"))} close {c:F2}");
			bool longSide = m_up >= 2;
			double entry = c;
			double tick = tickSize();
			double stop = longSide ? below : above;
			if (double.IsNaN(stop)) { logSkip("stop unknown", "the stop is NaN"); m_done = true; return; }
			stop = longSide ? stop - tick : stop + tick;
			double floor = optionalCostFloor(1) * tick;
			if ((longSide ? entry - stop : stop - entry) < floor) stop = entry - (longSide ? floor : -floor);
			double target = longSide ? above : below;
			double risk = Math.Abs(entry - stop);
			if (!(risk > 0) || double.IsNaN(target) || (longSide ? target - entry : entry - target) < 1.2 * risk)
			{ if (journalOn()) trace(ETraceLevel.Journal, $"A2-32 {day:yyyy-MM-dd} skip: next centre under 1.2R or missing"); m_done = true; return; }
			// Owner decision 2026-11-22 14:03 ET ("Make A2-32 2 contracts", coding-plan decision 10) is superseded by T-SR2 / #159: the sizer's q.
			if (!sized(entry, stop))
			{ if (journalOn()) trace(ETraceLevel.Journal, "A2-32 skip: sizer q 0"); m_done = true; return; }
			double runner = double.NaN;   // the next component centre beyond the target, for the second lot
			for (int i = 0; i < sig.levels.Length; i++)
			{
				double lv = sig.levels[i];
				if (longSide ? lv > target && (double.IsNaN(runner) || lv < runner) : lv < target && (double.IsNaN(runner) || lv > runner)) runner = lv;
			}
			arm(longSide, entry, stop, target, runner);
			m_entryDay = m_day; if (longSide) { if (hostGate(true)) m_le.Send(m_q); } else { if (hostGate(false)) m_se.Send(m_q); }
		}

		private void arm(bool longSide, double entry, double stop, double target, double runner)
		{   // Owner decision 2026-11-22 (2 contracts; T-SR2: now the sizer's q lots), the same pattern as A2-28 / A2-45. T1 (50 percent) is the catalogue's
			// single target (the next component centre); the rest runs to the next centre beyond it when there is one (otherwise it has no
			// price target), with the stop moved to entry after T1 and the 15:55 flat-by.
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			double t1 = Math.Abs(target - entry), fin = double.IsNaN(runner) ? 0 : Math.Abs(runner - entry);
			GxConfig.TargetMode = ETargetMode.ScaleOutThenRunner;
			GxConfig.T1Unit = ETriggerUnit.Points; GxConfig.T1Value = t1; GxConfig.T1ScalePct = 0.5;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			GxConfig.FinalTargetValue = fin > t1 ? fin : 0;
			GxConfig.BreakEven = EBreakEven.AfterT1;
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = -1;
			GxConfig.TimeStopMinutes = 0;
			ExitMarket mkt = new ExitMarket();
			mkt.Tick = tickSize();
			try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			mkt.EntryStop = stop; mkt.SignalLow = Bars.Low[0]; mkt.SignalHigh = Bars.High[0];
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = 1;
			exitPlan(longSide, entry, stop, m_q, mkt, longSide ? "A232LE" : "A232SE");   // T-SR2: the plan covers the q lots sent with Send(q)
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



		// #159 / T-SR2: the shared sizer's q for the pending entry (0 = skip; proposeSize writes the rate-limited "size 0 (<cap>)" line).
		private int m_q;
		private bool sized(double entry, double stop) { m_q = proposeSize(entry > stop ? 1 : -1, entry, stop); return m_q >= 1; }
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