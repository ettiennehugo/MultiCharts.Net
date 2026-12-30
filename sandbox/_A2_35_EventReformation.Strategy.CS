// ## 1. Identity
// Catalogue ID: A2-35
// ID mapping: A2-35 -> _A2_35_EventReformation.Strategy.CS (class _A2_35_EventReformation).
// Name: A2-35 macro-event re-formation value area
// Header version: 1
// Rules version: catalogue text, coded 2026-11-15 after main 9107598.
// Study class: _A2_35_EventReformation
// File: sandbox/_A2_35_EventReformation.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/trading-idea-catalogue.md heading for A2-35.
// Taken from the source: the Rules or Analyst 2 specification under that heading.
// Research assumption: ASSUMPTION: CPI, NFP and FOMC decision times come from EventCalendar.EventsOn. The T+1 to T+20 profile is RangeProfileAfter. The acceptance arm is the default; it counts 5-minute closes (the 1m close on each 5-minute boundary after T+20) and enters at the next 5-minute open. Its stop, point target and flat time go through GX. Size is 2 contracts (catalogue "T1 50% at 0.5x" and coding-plan decision 10): GX takes T1, 1 lot, at 0.5 x the VA height beyond the edge and the other lot at 1.0 x. The failed-break arm is the other enum value and also uses GX, with the new POC as the point target. Nothing is sent before T+20.
//
// ## 3. Hypothesis
// Mechanism: the catalogue entry. This file does not add a claim beyond that entry.
// Link: specs/trading-idea-catalogue.md, the A2-35 heading. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: the catalogue rule, on a closed bar.
// Management: two contracts (T1 lot and the other lot).
// Exit: see section 13.
//
// ## 5. Timing
// Signal evaluated: closed bar only, after base.CalcBar.
// Order sent: market next bar when this file trades. Acceptance arm: sent on the 1m bar that closes a 5-minute bar, so it fills at the next 5-minute open.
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
// Other: ASSUMPTION: CPI, NFP and FOMC decision times come from EventCalendar.EventsOn. The T+1 to T+20 profile is RangeProfileAfter. The acceptance arm is the default; it counts 5-minute closes (the 1m close on each 5-minute boundary after T+20) and enters at the next 5-minute open. Its stop, point target and flat time go through GX. Size is 2 contracts (catalogue "T1 50% at 0.5x" and coding-plan decision 10): GX takes T1, 1 lot, at 0.5 x the VA height beyond the edge and the other lot at 1.0 x. The failed-break arm is the other enum value and also uses GX, with the new POC as the point target. Nothing is sent before T+20.
//
// ## 17. Parameters
// Each [Input] below is one of this strategy's own parameters. TraceLevel stays on the base.
// Input: see the [Input] properties on the class
// Purpose: the catalogue sweep named in section 22
// Default: the value set in the constructor
// Units: as the property name states
// Range: the enum members, checked with Enum.IsDefined in StartCalc
// Effect: selects the arm. It does not resize a position.
// Interactions: GX settings stay on GxConfig, not on a new production input
// Fixed or research-tuned: research-tuned where the catalogue names a sweep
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
// logSignal tag: A2-35
// Skip / flatten lines: the trace strings in the file.
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay.
// ASSUMPTION: CPI, NFP and FOMC decision times come from EventCalendar.EventsOn. The T+1 to T+20 profile is RangeProfileAfter. The acceptance arm is the default; it counts 5-minute closes (the 1m close on each 5-minute boundary after T+20) and enters at the next 5-minute open. Its stop, point target and flat time go through GX. Size is 2 contracts (catalogue "T1 50% at 0.5x" and coding-plan decision 10): GX takes T1, 1 lot, at 0.5 x the VA height beyond the edge and the other lot at 1.0 x. The failed-break arm is the other enum value and also uses GX, with the new POC as the point target. Nothing is sent before T+20.
// IOG is disabled.


using System;
using System.Collections.Generic;
using PowerLanguage.Function;

namespace PowerLanguage.Strategy
{
	[IOGMode(IOGMode.Disabled)]
	public class _A2_35_EventReformation : _VolumeProfileFuturesBase
	{
		public enum EArm { Acceptance, Failed }
		[Input] public EArm Arm { get; set; }
		private IOrderMarket m_le, m_se;
		private IOrderMarket m_lxFlat, m_sxFlat;   // Analyst MC17: closes every contract still open at flat-by or from an earlier day
		private DateTime m_entryDay = DateTime.MinValue, m_openSkipDay = DateTime.MinValue;
		private DateTime m_day = DateTime.MinValue, m_event = DateTime.MinValue;
		private bool m_done, m_built, m_out;
		private int m_outCount, m_back;
		private double m_vah, m_val, m_poc;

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
		public _A2_35_EventReformation(object _ctx) : base(_ctx) { m_resting = new RestingEntry(this); NoEntryMinutesBeforeFlat = 25; Arm = EArm.Acceptance;  Gate = EEntryGate.Off; ExitMode = EGxPreset.Off; SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault; }

		protected override void Create()
		{
			base.Create();
			RangeProfiles.enabled = true;   // RangeProfileAfter returns null while RangeProfiles is off
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			EventConfig.enabled = true;
			GxOrderPrefix = "A235"; createGxOrders();
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A235LE", EOrderAction.Buy));
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A235SE", EOrderAction.SellShort));
			m_lxFlat = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A235FLX", EOrderAction.Sell));
			m_sxFlat = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A235FSX", EOrderAction.BuyToCover));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			entryGateNeeds(Gate, false);   // before base.StartCalc: the gate input decides which engines start (T-SR1 SR-3 home)

		if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;

			if (!Enum.IsDefined(typeof(EArm), Arm)) throw new ArgumentException("_A2_35_EventReformation: Arm is not a defined EArm");
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
		}


		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (sandboxBook()) return;
			exitBar();
			DateTime day = GlobexDate(Bars.Time[0]);
			DateTime et = ToEastern(Bars.Time[0]);
			if (day != m_day) { m_day = day; m_done = m_built = m_out = false; m_outCount = m_back = 0; m_event = findEvent(day); }
			int posNow = StrategyInfo.MarketPosition;
			if (posNow != 0 && (m_entryDay != day || flatByDue(-1, out _)))
			{   // Analyst MC17: close any remaining contract at flat-by or the next day (Coder 2026-11-22: the GX plan now covers both contracts; this stays as a backstop)
				if (journalOn()) trace(ETraceLevel.Journal, $"A2-35 {day:yyyy-MM-dd} flat: closing {Math.Abs(posNow)} remaining contract(s) from {m_entryDay:yyyy-MM-dd}");
				if (posNow > 0) m_lxFlat.Send(posNow); else m_sxFlat.Send(-posNow);
			}
			if (posNow != 0 && m_entryDay != day && m_openSkipDay != day)
			{ m_openSkipDay = day; if (journalOn()) trace(ETraceLevel.Journal, $"A2-35 {day:yyyy-MM-dd} entry skipped: position still open ({posNow} from {m_entryDay:yyyy-MM-dd})"); }
			if (m_done || StrategyInfo.MarketPosition != 0 || m_event == DateTime.MinValue) return;
			if (!m_built)
			{
				if (et < m_event.AddMinutes(20)) return;
				DateTime evBar = SessionClock.FromEastern(m_event);   // m_event is ET wall clock; the bar ring is in chart time
				VpExtra prof = RangeProfileAfter(1, evBar.AddMinutes(1), evBar.AddMinutes(20));
				if (prof == null || !(prof.vah > prof.val)) { if (journalOn()) trace(ETraceLevel.Journal, $"A2-35 {day:yyyy-MM-dd} skip: no event profile T+1..T+20"); m_done = true; return; }
				if (journalOn()) trace(ETraceLevel.Journal, $"A2-35 {day:yyyy-MM-dd} event {m_event:HH:mm} profile VAL {prof.val:F2} POC {prof.poc:F2} VAH {prof.vah:F2}");
				m_vah = prof.vah; m_val = prof.val; m_poc = prof.poc; m_built = true;
			}
			if (flatByDue(-1, out _)) return;   // Analyst MC17: no entry after that day's flat-by cutoff (Good Friday 2023 ended 09:15 ET)
			if (Arm == EArm.Acceptance) accept(et); else fail(et);
		}

		private void accept(DateTime et)
		{   // Coder 2026-11-22 (catalogue Rev 6: "2 consecutive 5m closes outside the re-formation VA -> enter at the next 5m open"):
			// the 5m close is the 1m close stamped on a 5-minute boundary (bars are end-stamped), counted only after T+20; the market
			// order sent on that bar fills on the next 1m open, which is the next 5m bar's open.
			if (et.Minute % 5 != 0 || et <= m_event.AddMinutes(20)) return;
			bool up = Bars.Close[0] > m_vah;
			bool dn = Bars.Close[0] < m_val;
			m_outCount = (up || dn) ? m_outCount + 1 : 0;
			if (m_outCount < 2) return;
			bool longSide = Bars.Close[0] > m_vah;
			double entry = Bars.Close[0];
			double height = m_vah - m_val;
			double tick = orderTick();
			double structural = roundPx(EPriceRole.Stop, longSide, longSide ? m_vah - 0.3 * height : m_val + 0.3 * height);   // GX spec rev 1.4 §4.14.4 step 2
			double stop = structural;
			double floor = optionalCostFloor(1) * tick;
			if ((longSide ? entry - stop : stop - entry) < floor) stop = entry - (longSide ? floor : -floor);
			stop = roundPx(EPriceRole.Stop, longSide, stop);   // step 3: the widened stop re-rounded
			double target = longSide ? m_vah + height : m_val - height;
			int flat = m_event.Hour < 12 ? etToExchangeHhmm(1130) : -1;
			if (!stopsOk(longSide, entry, structural, stop) || !ok(entry, stop, target, longSide)) { m_done = true; return; }   // step 4 before the room check and proposeSize
			plan(longSide, entry, stop, longSide ? m_vah + 0.5 * height : m_val - 0.5 * height, target, flat);   // Coder 2026-11-22 (catalogue: "T1 50% at 0.5x"): T1 1 lot at 0.5 x VA height beyond the edge
			m_entryDay = m_day; if (longSide) { if (hostGate(true)) m_le.Send(m_q); } else { if (hostGate(false)) m_se.Send(m_q); }
		}

		private void fail(DateTime et)
		{
			bool outside = Bars.Close[0] > m_vah || Bars.Close[0] < m_val;
			if (outside && !m_out) { m_out = true; m_back = 0; return; }
			if (!m_out) return;
			m_back++;
			bool back = Bars.Close[0] <= m_vah && Bars.Close[0] >= m_val;
			if (!back || m_back > 2) { if (!back && m_back > 2) m_done = true; return; }
			bool longSide = Bars.Close[0] >= m_poc;
			double entry = Bars.Close[0];
			double tick = orderTick();
			double stop = roundPx(EPriceRole.Stop, longSide, longSide ? Bars.Low[0] - tick : Bars.High[0] + tick);   // GX spec rev 1.4 §4.14.4 step 2 (no cost-floor widen on this path)
			if (!stopsOk(longSide, entry, stop, stop) || !ok(entry, stop, m_poc, longSide)) { m_done = true; return; }   // step 4 before the room check and proposeSize
			plan(longSide, entry, stop, m_poc, m_poc, m_event.Hour < 12 ? etToExchangeHhmm(1130) : -1);
			m_entryDay = m_day; if (longSide) { if (hostGate(true)) m_le.Send(m_q); } else { if (hostGate(false)) m_se.Send(m_q); }
		}

		private bool ok(double entry, double stop, double target, bool longSide)
		{
			double risk = Math.Abs(entry - stop);
			double room = longSide ? target - entry : entry - target;
			if (!(risk > 0) || !(room > 0)) { if (journalOn()) trace(ETraceLevel.Journal, "A2-35 skip: no room to the target"); return false; }
			if (!sized(entry, stop)) { if (journalOn()) trace(ETraceLevel.Journal, "A2-35 skip: sizer q 0"); return false; }   // T-SR2: entries send the sizer's q
			return true;
		}

		private void plan(bool longSide, double entry, double stop, double t1Price, double target, int flat)
		{   // Coder 2026-11-22: the entry (catalogue scale; T-SR2: the sizer's q lots) is planned as q lots: T1 (50 percent) at t1Price
			// when it lies before the target, the rest at the target (a 1-lot q follows SingleLotMode).
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			target = roundPx(EPriceRole.Target, longSide, target);   // GX spec rev 1.4 §4.14.4 step 5: the target rounded away from the entry
			t1Price = roundPx(EPriceRole.Target, longSide, t1Price);   // the T1 price on the grid the same way
			double t1 = longSide ? t1Price - entry : entry - t1Price, fin = Math.Abs(target - entry);
			bool scale = t1 > 0 && t1 < fin;
			GxConfig.TargetMode = scale ? ETargetMode.ScaleOutThenRunner : ETargetMode.SingleTarget;
			GxConfig.T1Unit = ETriggerUnit.Points; GxConfig.T1Value = scale ? t1 : 0; GxConfig.T1ScalePct = 0.5;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			GxConfig.FinalTargetValue = Math.Abs(target - entry);
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = flat;
			GxConfig.TimeStopMinutes = 90;
			ExitMarket mkt = new ExitMarket();
			mkt.Tick = orderTick();
			try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			mkt.EntryStop = stop; mkt.SignalLow = Bars.Low[0]; mkt.SignalHigh = Bars.High[0];
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = 1;
			exitPlan(longSide, entry, stop, m_q, mkt, longSide ? "A235LE" : "A235SE");
		}

		private DateTime findEvent(DateTime day)
		{
			if (EventCalendar == null) return DateTime.MinValue;
			foreach (EventRec r in EventCalendar.EventsOn(day))
			{
				if (r.kind == EEventKind.Cpi || r.kind == EEventKind.Nfp || r.kind == EEventKind.FomcDecision) return r.etTime;
			}
			return DateTime.MinValue;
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
		// GX spec rev 1.4 §4.14.4 step 2: the rounded structural stop of the last plan; sized() passes it to proposeSize with the rounded widened stop.
		private double m_structural = double.NaN;
		/// <summary>GX spec rev 1.4 §4.14.4 step 4: StopOk on the rounded structural stop and the rounded widened stop, before proposeSize. A failure is the
		/// stop-beyond-entry skip (rate-limited Info line with risk$/ct). Records the structural stop for sized().</summary>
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
		private bool sized(double entry, double stop) { if (double.IsNaN(stop)) { m_q = 0; return false; } m_q = proposeSize(entry > stop ? 1 : -1, entry, m_structural, stop); return m_q >= 1; }   // GX spec rev 1.4 §4.14.4 steps 4 and 6: a NaN stop (stopsOk failed) is never sized; proposeSize gets the rounded structural and widened stops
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