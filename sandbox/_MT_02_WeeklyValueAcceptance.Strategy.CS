// ## 1. Identity
// Catalogue ID: MT-02
// ID mapping: MT-02 -> _MT_02_WeeklyValueAcceptance.Strategy.CS (class _MT_02_WeeklyValueAcceptance).
// Name: MT-02 weekly accepted value plus a 60-minute trigger
// Header version: 1
// Rules version: catalogue entry as implemented by the engines-manual worked example. Ported 2026-11-15. The ten sandbox files from PR 124 are not edited.
// Study class: _MT_02_WeeklyValueAcceptance
// File: sandbox/_MT_02_WeeklyValueAcceptance.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/trading-idea-catalogue.md heading for MT-02. The code is the engines-manual worked example, renamed to the catalogue file stem.
// Taken from the source: the example's core arm, including its labelled assumptions.
// Research assumption: where the example labels an assumption, that label still applies. GX is not built, so the example's own exit orders remain. The control-arm exit is pending _GenericExit.
//
// ## 3. Hypothesis
// Mechanism: the catalogue entry. This file does not add a claim beyond that entry and the example.
// Link: specs/trading-idea-catalogue.md, the MT-02 heading. Do not paste the entry.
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
// Input: AcceptanceDays
// Purpose: how many daily closes beyond weekly value count as acceptance
// Default: Two - the catalogue default of 2 closes. Predeclared, not a fitted optimum.
// Units: closes
// Range: One, Two. Any other value throws in StartCalc.
// Effect: One accepts on the first close beyond value. Two waits for a second close.
// Interactions: Not applicable
// Fixed or research-tuned: fixed. Two is the catalogue default. One is the other sweep cell.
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
// logSignal tag: MT-02
// Skip / flatten lines: the example's trace strings.
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay.
// The worked example class was _Ex10WeeklyValueAcceptance.
// IOG is disabled. GX exitPlan is not called because _GenericExit is not in this build. The example's own exits remain.

// Manual v4 example 10 - MT-02 weekly accepted value + 60m trigger (swing, long side as written in the catalogue).
// Chart: Data1 = @ES 1m, Data2 = @ES 60m, dxFeed continuous UNADJUSTED, 24h CME Globex template. Weekly profiles ON (RTH sessions).
using System;
using System.Collections.Generic;
using PowerLanguage.Function;

namespace PowerLanguage.Strategy
{
	[IOGMode(IOGMode.Disabled)]
	public class _MT_02_WeeklyValueAcceptance : _VolumeProfileFuturesBase
	{
		public enum EAcceptanceDays { One, Two }
		[Input] public EAcceptanceDays AcceptanceDays { get; set; }

		protected sealed class Mt02Config
		{
			public double zoneAtr = 0.25, stopHeight = 0.25, targetHeight = 1.0;
			public int timeStopSessions = 7;
		}
		protected Mt02Config Cfg { get; } = new Mt02Config();

		private IOrderMarket m_le, m_lxTime; private IOrderPriced m_lxStp, m_lxLmt;
		private DateTime m_day = DateTime.MinValue, m_week = DateTime.MinValue, m_last60 = DateTime.MinValue;
		private double m_vah = double.NaN, m_height = double.NaN;
		private int m_accept; private bool m_touched, m_doneWeek, m_rollThisWeek;
		private double m_stop, m_target; private int m_heldSessions;

		// #159 / T-SR2: the shared sizer's q (0 = skip; proposeSize writes the rate-limited "size 0 (<cap>)" line).
		private int m_q;
		private double m_restPx; private bool m_restBuy, m_restOn, m_filledSetup; private int m_prevPos, m_fillAnchor, m_restQty = 1;
		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }
		public _MT_02_WeeklyValueAcceptance(object _ctx) : base(_ctx) { NoEntryMinutesBeforeFlat = 25; AcceptanceDays = EAcceptanceDays.Two; SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault; }

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			NeedsDaily = true; DailyConfig.atrRestartOnRoll = false;   /* owner 2026-11-16: carry the 20-day ATR over the roll (PR #46) */                               // Atr20d (NaN for ~20 sessions after each roll: those weeks are skipped)
			WeeklyProfiles.enabled = true;                   // source RthSessions, rollPolicy Reset, minSessions 3
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "MT02LE", EOrderAction.Buy));
			m_lxTime = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "MT02LX", EOrderAction.Sell, OrderExit.FromAll));
			m_lxStp = OrderCreator.Stop(new SOrderParameters(Contracts.Default, "MT02LS", EOrderAction.Sell, OrderExit.FromAll));
			m_lxLmt = OrderCreator.Limit(new SOrderParameters(Contracts.Default, "MT02LT", EOrderAction.Sell, OrderExit.FromAll));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
		if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;

			if (!Enum.IsDefined(typeof(EAcceptanceDays), AcceptanceDays)) throw new ArgumentException("_MT_02_WeeklyValueAcceptance: AcceptanceDays is not a defined EAcceptanceDays");
			HtfStreams = new[] { 2 };
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			m_day = m_week = m_last60 = DateTime.MinValue; m_vah = m_height = double.NaN; m_heldSessions = 0;
		}

		// Coder 2026-11-22 (Analyst native retest of #152: entries filled after the flat-by cutoff): no entry order is sent on or after
		// the cutoff bar (session end minus 5 minutes, early-close aware) until 18:00 ET; an order sent on that bar would fill after the cutoff.
		// Coder 2026-11-22 (owner 22:50 CT): catalogue 2.1 "no new entries after 15:30" as the NoEntryMinutesBeforeFlat input (default 25; 0 = off).
		private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }   // #146 date-aware cutoff
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!IsExist(2)) { logMissingData("Data2"); return; }
			DateTime t = Bars.Time[0], et = ToEastern(t), day = GlobexDate(t);
			bool roll = rollOn(1);
			bool newDay = day != m_day;
			if (newDay) { m_day = day; if (StrategyInfo.MarketPosition > 0) m_heldSessions++; }
			DateTime wk = _WeeklyProfiles.WeekKeyOf(day);
			if (wk != m_week) { m_week = wk; m_vah = double.NaN; m_accept = 0; m_touched = m_doneWeek = m_rollThisWeek = false; }
			if (roll) m_rollThisWeek = true;                 // multi-day levels reset at rolls: no new setup this week

						// Exits. The only place this bar sends an exit order. A later GX exitPlan replaces this local function.
			bool sendExits()
			{
				if (m_heldSessions >= Cfg.timeStopSessions) { m_lxTime.Send(); return true; }
				m_lxStp.Send(m_stop); m_lxLmt.Send(m_target);
				return true;
			
			}
			if (StrategyInfo.MarketPosition > 0 && sendExits()) return;
			m_heldSessions = 0;
			if (m_doneWeek || m_rollThisWeek) return;
			if (double.IsNaN(m_vah) && !loadPriorWeek(wk)) return;

			DayOfWeek dow = day.DayOfWeek;
			TimeSpan tod = et.TimeOfDay;
			bool rth = isRthBar(t);
			_CmeHolidays.Rules.Day cme = _CmeHolidays.Rules.Get(day);
			TimeSpan closeBar = cme.RthCloseEt ?? new TimeSpan(16, 0, 0);   // the RTH close bar (close-stamped 16:00 ET, or the early close)
			// acceptance: RTH closes (the 16:00 ET bar close on 1m) above the prior-week VAH, Monday and Tuesday
			if ((dow == DayOfWeek.Monday || dow == DayOfWeek.Tuesday) && rth && tod == closeBar && Bars.Close[0] > m_vah) m_accept++;
			if (dow < DayOfWeek.Wednesday || dow > DayOfWeek.Friday || cme.NoRth || !rth) return;
			if (m_accept < (AcceptanceDays == EAcceptanceDays.One ? 1 : 2)) { m_doneWeek = true; journal("no acceptance"); return; }

			double atr = DailyContext != null ? DailyContext.Atr20d : double.NaN;
			if (!(atr > 0)) { m_doneWeek = true; journal("Atr20d NaN (post-roll seeding)"); return; }
			double zLo = m_vah - Cfg.zoneAtr * atr, zHi = m_vah + Cfg.zoneAtr * atr;
			if (!m_touched && Bars.Low[0] <= zHi && Bars.High[0] >= zLo) m_touched = true;   // first pullback into the zone
			if (!m_touched) return;
			if (Bars.Close[0] < zLo) { m_doneWeek = true; journal("pullback broke the zone"); return; }   // coding choice (VERIFY)

			// trigger: the first new CLOSED 60m bar after the touch whose low is above the prior 60m low (a 60m higher low)
			DateTime t60; double o, h, l, c, v, o1, h1, l1, c1, v1;
			HtfClosedBar(2, 0, out t60, out o, out h, out l, out c, out v);
			if (t60 == m_last60) return;
			m_last60 = t60;
			DateTime tPrev; HtfClosedBar(2, 1, out tPrev, out o1, out h1, out l1, out c1, out v1);
			if (!(l > l1)) return;
			double structural = roundPx(EPriceRole.Stop, true, m_vah - Cfg.stopHeight * m_height); m_target = roundPx(EPriceRole.Target, true, m_vah + Cfg.targetHeight * m_height);   // GX spec rev 1.4 §4.14.4 steps 2 and 5, rounded before the checks (rev 1.4)
			if (Bars.Close[0] <= structural || Bars.Close[0] >= m_target) { m_doneWeek = true; return; }
			m_stop = widen(true, Bars.Close[0], structural);   // catalogue 2.1: widen to the cost floor; steps 3-4 (market entry at the close); NaN when refused
			if (double.IsNaN(m_stop)) { m_doneWeek = true; return; }
			double r = Bars.Close[0] - m_stop;   // R from the planned (signal-close) entry
			m_q = entryOpen() ? proposeSize(1, Bars.Close[0], m_structural, m_stop) : 0;   // #159 / T-SR2: the shared sizer; not resized to fit; step 6: the rounded stops
			if (entryOpen() && m_q < 1) { m_doneWeek = true; journal("skip: sizer q 0 (stop " + (r / orderTick()).ToString("F0", System.Globalization.CultureInfo.InvariantCulture) + " ticks)"); return; }
			(entryOpen() ? m_le : null)?.Send(m_q); m_doneWeek = true; m_lxStp.Send(m_stop);
			var ctx = new Dictionary<string, string> { { "vah", m_vah.ToString() }, { "height", m_height.ToString() }, { "atr20d", atr.ToString("F2") }, { "accept", m_accept.ToString() } };
			if (journalOn()) { journalArm("MT02LE", Bars.Close[0], m_stop, m_target, ctx); logSignal("MT-02", +1, Bars.Close[0], m_stop, ctx, true); }
		}

		/// <summary>Prior-week profile by KEY: a week is completed only when the next week's first session completes,
		/// so on Monday the prior week is still Week(0) and Week(1) is two weeks back.</summary>
		private bool loadPriorWeek(DateTime wk)
		{
			DateTime prior = wk.AddDays(-7);
			VpExtra e = WeekKey(0) == prior ? Week(0) : WeekKey(1) == prior ? Week(1) : null;
			if (e == null || e.crossesRoll || e.isPartial || !(e.vah > 0) || !(e.val > 0) || e.vah <= e.val) return false;
			m_vah = e.vah; m_height = e.vah - e.val;
			return true;
		}

		private void journal(string why) { if (journalOn()) trace(ETraceLevel.Journal, $"MT-02 week {m_week:yyyy-MM-dd} {why}"); }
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
