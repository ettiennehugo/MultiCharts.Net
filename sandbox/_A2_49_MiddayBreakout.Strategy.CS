// ## 1. Identity
// Catalogue ID: A2-49
// ID mapping: A2-49 → _A2_49_MiddayBreakout.Strategy.CS (class _A2_49_MiddayBreakout). MiddayBreakout shortens the breakout arm of the midday range.
// Name: Kaufman afternoon breakout
// Header version: 1
// Rules version: catalogue v2.7 breakout arm, day-only, as implemented by docs/engines-manual.md §3.4 (example 12)
// Study class: _A2_49_MiddayBreakout
// File: sandbox/_A2_49_MiddayBreakout.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/trading-idea-catalogue.md, heading "A2-49 · Midday support/resistance and afternoon breakout". The code is engines-manual example 12.
// Taken from the source: morning range 09:30–12:00 ET, afternoon break of that range, day-only flat at 15:55, disaster stop 1.5R.
// Research assumption: this arm enters with a market order on a close beyond the morning high or low, and reverses while the midday clock is still open through 15:30. Midday is an input. The default is 12:00, which is the previous trade list. R for the disaster stop is the morning range width.
//
// ## 3. Hypothesis
// Mechanism: the open is more likely than midday to hold the day's extreme, so a break of the morning range in the afternoon tends to close in that direction. Costs on an always-in afternoon are the risk the catalogue names.
// Link: specs/trading-idea-catalogue.md, heading "A2-49 · Midday support/resistance and afternoon breakout (Kaufman TSM)"
//
// ## 4. Trade walkthrough
// Trigger: after 12:00 ET, a closed bar beyond the morning high buys, and a closed bar beyond the morning low sells. A break against an open position reverses it. At most three entries in the afternoon.
// Management: the disaster stop stays at 1.5 × the morning range from the signal close, widened to 14 ticks when that is larger. Nothing else moves it.
// Exit: the stop, a reversal, or a market flatten at 15:55 ET (or five minutes before an early close when that is earlier).
//
// ## 5. Timing
// Signal evaluated: closed bar only (CalcBar returns unless Bars.Status is EBarState.Close), after base.CalcBar.
// Order sent: MarketNextBar A249LE or A249SE. The stop is a Stop order A249LS or A249SS, re-sent while the position is open.
// Can fill: the next bar after the signal close. The stop can fill on a later bar once it is working.
//
// ## 6. Position and re-entry
// Position: flat or one. A break the other way reverses. No scale-in.
// Re-entry: allowed on a later break the same afternoon, up to MaxTradesPerDay = 3.
// Same session after a stop: yes, if a new break prints before 15:30 and the day's entry count allows it.
//
// ## 7. Instruments
// Typical: ES, with NQ, YM and RTY named as cross-market checks. This file is written for @ES.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 30-minute.
// Data1: @ES 1-minute, 24h Globex, dxFeed continuous unadjusted. The clock is Eastern through the CME session adapter.
// Data2: @ES 30-minute, same symbol and session. The midday break is a closed 30-minute bar.
// Further series: Not applicable
// Warmup: the morning range of the same session (bars that close after 09:30 and at or before 12:00 ET).
// Tests use data through 2024-12-31 only.
//
// ## 9. Entry and filters
// All of these must be true: a morning high and low exist; the bar closes after 12:00 and the entry window allows it; the close is beyond the morning high or low; the side is against the current position; the widened stop fits the 1% risk budget.
// Skip when: the day contains a roll (the range would straddle the splice); the sizer returns q 0; entryAllowed blocks (before 12:00, at or after 15:30, at or after the flat time, or three entries already).
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it (catalogue 2.1, early closes included); evening-session entries are allowed.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = min(qA, qR, qV) (programme overview §7.8.1), or FixedContracts in the mechanics mode (section 17). Every entry order sends q; GX plans q lots.
// Risk limit: qR keeps q x the stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a rate-limited "size 0 (<cap>)" line, never a forced 1.
// Size is never shrunk to fit a stop: yes. The stop is widened to 14 ticks and the trade is skipped if that width breaks the budget.
//
// ## 11. Orders, execution, and costs
// Entry order: MarketNextBar A249LE (buy) or A249SE (sell short).
// Exit orders: MarketNextBar A249LX / A249SX; Stop A249LS / A249SS.
// Fill assumption: market on the next bar; the stop works from the bar after it is sent.
// Costs: the example assumes the ES research round trip of $17.00 ($2.25 commission and $6.25 slippage per side) set in MultiCharts, not in this file. Not yet verified
//
// ## 12. Trade management
// While open: the disaster stop is re-sent each bar. FlatBy is set at the start of the Globex day, including an earlier flat on a CME early close.
//
// ## 13. Exits
// Hard stop: entry ± max(1.5 × morning range, 14 ticks).
// Target: Not applicable
// Time exit: FlatBy, default 15:55 ET, or RthCloseEt minus 5 minutes when that is earlier.
// Invalidation: a roll marks the day skipped, so no new entry is sent. mustFlatten still runs.
//
// ## 14. Regimes
// Suitable: the afternoon of an RTH session with a completed morning range.
// Unsuitable: a roll day, and the hours outside 12:00–15:30 ET. No volatility gate is coded.
//
// ## 15. Dependencies
// Base class: _CustomSignal
// Engines enabled: none. The CME session clock is constructed in the signal.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, contract years 2000-2035, RollTableFromProfile; Off on a non-futures symbol). NoEntryBefore, NoEntryAfter, FlatBy and MaxTradesPerDay are set in code from A249Config.
//
// ## 16. Pitfalls
// Lookahead: the range uses bars that have already closed, and the order is for the next bar.
// Repaint: Not applicable
// Survivorship: Not applicable
// Rolls: Table (CME roll-date table). A splice day does not trade the morning range.
// Data quality: Data1 is 1-minute. The morning range is the 1-minute bars that close through midday. An early close moves FlatBy. Not yet verified on a chart.
// Other: mustFlatten is false when the position is flat, so the cover order is sent only while short.
//
// ## 17. Parameters
// Input: Arm
// Purpose: which afternoon rule to run
// Default: CloseBreak — market on a close beyond the morning range. This is the previous trade list. Not a fitted optimum.
// Units: Not applicable
// Range: CloseBreak, SrZone, BreakoutStop, Both. Any other value throws in StartCalc.
// Effect: SrZone trades closes in the outer zone. BreakoutStop rests a stop at the morning high or low ± 1 tick. Both runs both.
// Interactions: Hold and Zone. CloseBreak ignores Zone.
// Fixed or research-tuned: fixed default. The other members are the book arms, not a searched optimum.
// Input: Hold
// Purpose: whether the position is flat at 15:55 or held to the next session
// Default: DayFlat — flat at 15:55, or five minutes before an early close. This is the previous trade list.
// Units: Not applicable
// Range: DayFlat, Overnight. Any other value throws in StartCalc.
// Effect: Overnight does not use FlatBy. It exits on the first RTH bar of the next session.
// Interactions: Arm
// Fixed or research-tuned: fixed default. Overnight is the book hold.
// Input: Zone
// Purpose: SR zone width as a fraction of the morning range
// Default: Pct25 — 25 percent, the book core. CloseBreak does not read it, so the default trade list is unchanged.
// Units: fraction of the morning range
// Range: Pct20 = 0.20, Pct25 = 0.25, Pct33 = 0.33. Any other value throws in StartCalc.
// Effect: a wider zone flags more closes as support or resistance
// Interactions: used only by SrZone and Both
// Fixed or research-tuned: fixed at the book core. The other two are the catalogue sweep.
// Input: Midday
// Purpose: the clock that ends the morning range and opens the afternoon
// Default: At1200 — 12:00. Owner 2026-11-15. This is the previous trade list.
// Units: Eastern clock
// Range: At1130, At1200, At1230. Any other value throws in StartCalc.
// Effect: an earlier clock shortens the morning range and starts the afternoon sooner. NoEntryBefore uses the same clock.
// Interactions: Arm and Hold. The range is still the RTH bars that close after 09:30 and at or before this clock.
// Fixed or research-tuned: fixed default. The other two clocks are the catalogue sweep.
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: no new entry in the last N minutes before the date-aware flat-by cutoff (catalogue 2.1: no new entries after 15:30; flat by 15:55).
// Default: 25 minutes (owner 2026-11-22 22:50 CT).
// Units: minutes
// Range: 0 or more. 0 disables the window (the flat-by cutoff itself still blocks). A negative value acts as 0.
// Effect: an entry order is not sent when its fill bar (the next bar) would end at or after the cutoff minus N minutes. An early close moves it (ES 13:10 ET flat: none from 12:45 ET). Evening-session entries are not affected.
// Interactions: the flat-by cutoff (FlatBy, early-close aware); the Overnight hold arm is not blocked (Hold input).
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
// Predeclared before any result was read: yes, 2026-11-12. No result for this file has been read. The coded arm is the engines-manual example, not a fitted set.
// catalogue-default: judge this file by its catalogue kill, catalogue §2.3, and the A2 generic kill when the idea is A2-origin. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1% of winning trades is not a whole number, remove K = max(1, ceil(0.01 × the number of winning trades)). If there are no winning trades, remove none. This is the programme overview's proposed rounding, adopted here before any run.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: Not yet verified
// Window used: a run, when one exists, uses data through 2024-12-31 only.
// Holdout (W-M and W-D Jan 2025–Oct 2026; W-T last 125 sessions) stays unviewed. Do not put those results here.
//
// ## 20. Edge monitoring
// A person reads this section. It does not place orders and it does not change parameters.
// Expectancy: Not yet verified
//   Formula: win_rate * avg_win - loss_rate * avg_loss, same cost model as section 11.
// Observations: Not yet verified
//   Catalogue M19 discusses sample error. A minimum count for this strategy is written here before incubation, or it stays Not yet verified.
// Drift: Not yet verified
//   Compare regime mix, fill versus system price, and costs with the tested profile. Numbers come from this strategy's own test, written down before incubation.
// Warning: Not yet verified
//   Warning means look. It is not an order.
// Pause: Not yet verified
//   Pause means stop new entries. Open positions keep the exits in section 13.
// Review: Not yet verified
//   Review means the owner looks before new entries resume.
// Uncertainty: no run yet; breakout arm only; the stop is measured from the signal close, not the fill; the holdout still sealed.
// No automatic retune. No autonomous live trading. A later parameter change is a new set, written offline.
//
// ## 21. Log diagnostics
// journalArm name: A249LE or A249SE
// logSignal tag: A2-49
// Skip / flatten lines: "A2-49" plus "skip: sizer q 0" when the sizer returns q 0; logSignal with blocked set when entryAllowed refuses.
// How to turn logging on: engines manual §1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: the study's code identifiers are the public class and its constructor. A _TestNN slot is this file with those two tokens renamed to _TestNN. Order names and journal tags stay.
// Convention: fixed example settings stay in the protected config class, the same shape as the engines-manual example. A multi-value choice this file exposes is a nested public enum on its own [Input]. Catalogue arms the example does not code are not added here.
// Book arms are inputs. Default Arm CloseBreak, Hold DayFlat and Midday At1200 reproduce the previous trade list. Data1 is 1-minute and Data2 is 30-minute. The overnight exit is the first closed 30-minute RTH bar. Owner 2026-11-15: Midday sweeps 11:30, 12:00 and 12:30.
using System;
using System.Collections.Generic;
using PowerLanguage.Function;

namespace PowerLanguage.Strategy
{
	public class _A2_49_MiddayBreakout : _CustomSignal
	{
		/// <summary>CloseBreak is the current market-on-close-beyond-the-range arm. SrZone is book rules 1-2. BreakoutStop is book rules 3-4 (stop at the level ± 1 tick). Both is the book combination.</summary>
		public enum EArm { CloseBreak, SrZone, BreakoutStop, Both }
		/// <summary>DayFlat exits at 15:55. Overnight holds and exits on the first RTH bar of the next session.</summary>
		public enum ESessionHold { DayFlat, Overnight }
		/// <summary>Zone width for the SR arm, as a fraction of the morning range. The book core is 25 percent. CloseBreak ignores it.</summary>
		public enum EZone { Pct20, Pct25, Pct33 }

		/// <summary>End of the morning range. At1200 is the previous trade list. Owner 2026-11-15.</summary>
		public enum EMidday { At1130, At1200, At1230 }

		[Input] public EArm Arm { get; set; }
		[Input] public ESessionHold Hold { get; set; }
		[Input] public EZone Zone { get; set; }
		[Input] public EMidday Midday { get; set; }

		protected sealed class A249Config
		{
			public TimeSpan rthOpen = new TimeSpan(9, 30, 0);
			public TimeSpan lastEntry = new TimeSpan(15, 30, 0), flat = new TimeSpan(15, 55, 0);
			public TimeSpan halfDayExitBefore = new TimeSpan(0, 5, 0);
			public double disasterR = 1.5;
			public int maxEntries = 3;              // the first break plus at most two reversals per afternoon
		}
		protected A249Config Cfg { get; } = new A249Config();

		private IOrderMarket m_le, m_se, m_lx, m_sx;
		private IOrderPriced m_leLvl, m_seLvl, m_lxStp, m_sxStp;
		private _CmeSessionClock m_clock;
		private DateTime m_day = DateTime.MinValue;
		private double m_hi = double.NaN, m_lo = double.NaN, m_stop = double.NaN;
		private bool m_skipDay, m_exitNextRth;
		private double m_restPx;
		private readonly RestingEntry m_resting; private bool m_restBuy;
		private int m_restAnchor, m_restQty = 1;

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }
		public _A2_49_MiddayBreakout(object _ctx) : base(_ctx) { m_resting = new RestingEntry(this); NoEntryMinutesBeforeFlat = 25; Arm = EArm.CloseBreak; Hold = ESessionHold.DayFlat; Zone = EZone.Pct25; Midday = EMidday.At1200; SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault; }

		private double zoneFrac() { return Zone == EZone.Pct20 ? 0.20 : Zone == EZone.Pct33 ? 0.33 : 0.25; }
		private TimeSpan middayAt() { return Midday == EMidday.At1130 ? new TimeSpan(11, 30, 0) : Midday == EMidday.At1230 ? new TimeSpan(12, 30, 0) : new TimeSpan(12, 0, 0); }

		private _CmeSessionClock Clock { get { if (m_clock == null) m_clock = new _CmeSessionClock(resolveBarTimeZone(Bars.Info)); return m_clock; } }
		protected override DateTime tradingDayKey(DateTime t) { return Clock.GlobexDate(t); }
		protected override TimeSpan sessionClock(DateTime t) { return Clock.ToEastern(t).TimeOfDay; }
		protected override bool isRthBar(DateTime t) { return Clock.IsRthValueBarEt(Clock.ToEastern(t)); }

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			// CS-7 primitives: protected properties, set in code (never [Input])
			NoEntryBefore = middayAt(); NoEntryAfter = Cfg.lastEntry; FlatBy = Cfg.flat; MaxTradesPerDay = Cfg.maxEntries;
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A249LE", EOrderAction.Buy));
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A249SE", EOrderAction.SellShort));
			m_lx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "A249LX", EOrderAction.Sell));
			m_sx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "A249SX", EOrderAction.BuyToCover));
			m_leLvl = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "A249LB", EOrderAction.Buy));
			m_seLvl = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "A249SB", EOrderAction.SellShort));
			m_lxStp = OrderCreator.Stop(new SOrderParameters(Contracts.Default, "A249LS", EOrderAction.Sell, OrderExit.FromAll));
			m_sxStp = OrderCreator.Stop(new SOrderParameters(Contracts.Default, "A249SS", EOrderAction.BuyToCover, OrderExit.FromAll));
		}


		protected virtual void configureSessions()
		{
			// SR-7 (Ettienne 2026-12-06): the regular session is the root's M-INSTR row (RthRows, stored in exchange time, read here in Eastern); no sandbox pit table.
			TimeSpan rowStart, rowValueEnd, rowEnd;
			if (regularSessionRowEt(out rowStart, out rowValueEnd, out rowEnd))
			{
				Clock.RthStart = rowStart;
				Clock.RthEnd = rowEnd;
				Clock.RthValueEnd = rowValueEnd;
			}
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;

			if (!Enum.IsDefined(typeof(EArm), Arm)) throw new ArgumentException("_A2_49_MiddayBreakout: Arm is not a defined EArm");
			if (!Enum.IsDefined(typeof(ESessionHold), Hold)) throw new ArgumentException("_A2_49_MiddayBreakout: Hold is not a defined ESessionHold");
			if (!Enum.IsDefined(typeof(EZone), Zone)) throw new ArgumentException("_A2_49_MiddayBreakout: Zone is not a defined EZone");
			if (!Enum.IsDefined(typeof(EMidday), Midday)) throw new ArgumentException("_A2_49_MiddayBreakout: Midday is not a defined EMidday");
			NoEntryBefore = middayAt();
			m_clock = null;
			configureSessions();
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			m_day = DateTime.MinValue; m_hi = m_lo = m_stop = double.NaN; m_skipDay = false; m_exitNextRth = false;
			m_resting.On = m_resting.Filled = false; m_resting.PrevPosition = m_resting.FillAnchor = m_restAnchor = m_resting.SeenEntries = 0;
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

		// Coder 2026-11-22 (Analyst native retest of #152: entries filled after the flat-by cutoff): no entry order is sent on or after
		// the cutoff bar (session end minus 5 minutes, early-close aware) until 18:00 ET; an order sent on that bar would fill after the cutoff.
		// Coder 2026-11-22 (owner 22:50 CT): catalogue 2.1 "no new entries after 15:30" as the NoEntryMinutesBeforeFlat input (default 25; 0 = off).
		private bool entryOpen() { return !gxPastFlatCutoff(-1, Hold == ESessionHold.Overnight ? 0 : NoEntryMinutesBeforeFlat); }   // #146 date-aware cutoff
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			DateTime day = tradingDayKey(Bars.Time[0]);
			if (day != m_day)
			{
				bool held = StrategyInfo.MarketPosition != 0;
				m_day = day; m_hi = m_lo = double.NaN; m_skipDay = false;
				m_resting.On = m_resting.Filled = false; m_resting.PrevPosition = m_resting.FillAnchor = m_restAnchor = m_resting.SeenEntries = 0;
				FlatBy = Hold == ESessionHold.Overnight ? (TimeSpan?)null : flatAt(day);
				m_exitNextRth = Hold == ESessionHold.Overnight && held;
			}
			if (rollOn(1)) m_skipDay = true;                        // the morning range would straddle the splice
			TimeSpan tod = sessionClock(Bars.Time[0]);
			int pos = StrategyInfo.MarketPosition;
			if (m_exitNextRth && isRthBar(Bars.Time[0]) && tod > Cfg.rthOpen && IsExist(2) && BarsOfData(2).Status == EBarState.Close)
			{
				if (pos > 0) m_lx.Send(); else if (pos < 0) m_sx.Send();
				m_exitNextRth = false;
				return;
			}
			if (mustFlatten()) { if (pos > 0) m_lx.Send(); else m_sx.Send(); return; }

			// morning range: RTH bars that close after 09:30 and at or before the midday input
			if (tod > Cfg.rthOpen && tod <= middayAt() && isRthBar(Bars.Time[0]))
			{
				m_hi = double.IsNaN(m_hi) ? Bars.High[0] : Math.Max(m_hi, Bars.High[0]);
				m_lo = double.IsNaN(m_lo) ? Bars.Low[0] : Math.Min(m_lo, Bars.Low[0]);
			}
			if (pos > 0) m_lxStp.Send(m_stop); else if (pos < 0) m_sxStp.Send(m_stop);
			bool window = tod > middayAt() && tod <= Cfg.lastEntry && !gxPastFlatCutoff(-1);
			ERestStep step = m_resting.Step(m_restAnchor, window);
			if (step == ERestStep.Resend)
			{
				if (m_restBuy) { (entryOpen() && sizeEntry(1, m_restPx, m_stop) ? m_leLvl : null)?.Send(m_restPx, m_q); m_lxStp.Send(m_stop); }
				else { (entryOpen() && sizeEntry(-1, m_restPx, m_stop) ? m_seLvl : null)?.Send(m_restPx, m_q); m_sxStp.Send(m_stop); }
			}
			if (m_skipDay || double.IsNaN(m_hi) || tod <= middayAt()) return;

			double tick = orderTick();
			if (!takeNative()) return;
			if (Arm == EArm.CloseBreak) closeBreak(pos, tick);
			else bookArm(pos, tick);
		}

		private void closeBreak(int pos, double tick)
		{
			double c2 = BarsOfData(2).Close[0];
			int side = c2 > m_hi ? +1 : c2 < m_lo ? -1 : 0;
			if (side == 0 || side == Math.Sign(pos)) return;        // SAR: only a break against the current position acts
			string why;
			if (!entryAllowed(out why)) { if (journalOn()) logSignal("A2-49", side, Bars.Close[0], double.NaN, new Dictionary<string, string> { { "blocked", why } }, false); return; }
			double entry = c2;
			double stop = widen(side > 0, entry, entry - side * Cfg.disasterR * (m_hi - m_lo));   // floor rule; GX spec rev 1.4 §4.14.4 steps 2-4: rounded, floored, re-rounded, stopsOk on both (market entry at the Data2 close)
			if (double.IsNaN(stop)) return;
			double r = Math.Abs(entry - stop);
			m_q = entryOpen() ? proposeSize(side, entry, m_structural, stop) : 0;   // #159 / T-SR2: the shared sizer; step 6: the rounded structural and widened stops
			if (entryOpen() && m_q < 1) { budgetSkip(side, entry, r, tick, null); return; }
			m_stop = stop;
			if (side > 0) { (entryOpen() ? m_le : null)?.Send(m_q); m_lxStp.Send(m_stop); } else { (entryOpen() ? m_se : null)?.Send(m_q); m_sxStp.Send(m_stop); }   // stop with the entry
			if (journalOn())
			{
				var ctx = new Dictionary<string, string> { { "mHigh", m_hi.ToString("F2") }, { "mLow", m_lo.ToString("F2") }, { "tradesToday", TradesToday.ToString() } };
				journalArm(side > 0 ? "A249LE" : "A249SE", entry, m_stop, double.NaN, ctx);
				logSignal("A2-49", side, entry, m_stop, ctx, true);
			}
		}

		/// <summary>Book SR zone (close in the outer fraction of the morning range) and breakout stops at ML-1 / MH+1 tick. A bar that trades through the level is a breakout, not an SR close.</summary>
		private void bookArm(int pos, double tick)
		{
			double c2 = BarsOfData(2).Close[0], h2 = BarsOfData(2).High[0], l2 = BarsOfData(2).Low[0];
			double width = m_hi - m_lo;
			if (!(width > 0)) return;
			double frac = zoneFrac();
			double lower = m_lo + frac * width, upper = m_hi - frac * width;
			bool brokeLow = l2 < m_lo, brokeHigh = h2 > m_hi;
			bool sr = Arm == EArm.SrZone || Arm == EArm.Both;
			bool bo = Arm == EArm.BreakoutStop || Arm == EArm.Both;
			int side = 0;
			bool stopEntry = false;
			double entry = c2;
			if (bo && (brokeLow || brokeHigh))
			{
				if (brokeHigh && pos <= 0) { side = +1; stopEntry = true; entry = roundPx(EPriceRole.StopEntry, true, m_hi + tick); }   // GX spec rev 1.4 §4.14.4 step 1: the stop entry the harder way (the SR arm enters at market, the Data2 close)
				else if (brokeLow && pos >= 0) { side = -1; stopEntry = true; entry = roundPx(EPriceRole.StopEntry, false, m_lo - tick); }
			}
			else if (sr)
			{
				if (pos <= 0 && !brokeLow && c2 <= lower) { side = +1; entry = c2; }
				else if (pos >= 0 && c2 >= upper) { side = -1; entry = c2; }
			}
			if (side == 0 || side == Math.Sign(pos)) return;
			string why;
			if (!entryAllowed(out why)) { if (journalOn()) logSignal("A2-49", side, entry, double.NaN, new Dictionary<string, string> { { "blocked", why }, { "arm", Arm.ToString() } }, false); return; }
			double stop = widen(side > 0, entry, entry - side * Cfg.disasterR * width);   // GX spec rev 1.4 §4.14.4 steps 2-4 (floor rule)
			if (double.IsNaN(stop)) return;
			double r = Math.Abs(entry - stop);
			m_q = entryOpen() ? proposeSize(side, entry, m_structural, stop) : 0;   // #159 / T-SR2: the shared sizer; step 6
			if (entryOpen() && m_q < 1) { budgetSkip(side, entry, r, tick, Arm.ToString()); return; }
			m_stop = stop;
			if (stopEntry)
			{
				if (m_resting.Filled && m_resting.FillAnchor == side) return;   // one fill of this breakout anchor per day
				m_restPx = entry; m_restBuy = side > 0; m_resting.On = true; m_restQty = m_q; m_restAnchor = side;
				if (side > 0) { (entryOpen() ? m_leLvl : null)?.Send(entry, m_q); m_lxStp.Send(m_stop); } else { (entryOpen() ? m_seLvl : null)?.Send(entry, m_q); m_sxStp.Send(m_stop); }
			}
			else if (side > 0) { (entryOpen() ? m_le : null)?.Send(m_q); m_lxStp.Send(m_stop); } else { (entryOpen() ? m_se : null)?.Send(m_q); m_sxStp.Send(m_stop); }
			if (journalOn())
			{
				var ctx = new Dictionary<string, string> { { "arm", Arm.ToString() }, { "mHigh", m_hi.ToString("F2") }, { "mLow", m_lo.ToString("F2") }, { "zone", frac.ToString("F2") } };
				journalArm(side > 0 ? (stopEntry ? "A249LB" : "A249LE") : (stopEntry ? "A249SB" : "A249SE"), entry, m_stop, double.NaN, ctx);
				logSignal("A2-49", side, entry, m_stop, ctx, true);
			}
		}

		/// <summary>#159 / T-SR2: the shared sizer's q for the entry at `entry` against `stop`, on every bar it is sent (arms M-PORT).
		/// False (no send) when q is 0; proposeSize writes the rate-limited "size 0 (<cap>)" line.</summary>
		private int m_q;
		private bool sizeEntry(int side, double entry, double stop) { m_q = proposeSize(side, entry, m_structural, stop); return m_q >= 1; }   // the resend sizes the same rounded plan (GX spec rev 1.4 §4.14.4 step 6)
		/// <summary>Coder 2026-11-23 (Analyst run 4ca93ff2): a skipped break is also a taken=false signal event, so the signal events show the
		/// midday breaks. T-SR2: the skip is the sizer's q 0 (blocked = sizer q 0, with the stop); proposeSize also writes the size 0 line.</summary>
		private void budgetSkip(int side, double entry, double r, double tick, string arm)
		{
			if (!journalOn()) return;
			string why = $"sizer q 0: stop {r / tick:F0} ticks";
			trace(ETraceLevel.Journal, $"A2-49 {Bars.Time[0]:yyyy-MM-dd HH:mm} skip: sizer q 0 (stop {r / tick:F0} ticks)");
			var ctx = new Dictionary<string, string> { { "blocked", why }, { "mHigh", m_hi.ToString("F2") }, { "mLow", m_lo.ToString("F2") } };
			if (arm != null) ctx["arm"] = arm;
			logSignal("A2-49", side, entry, entry - side * r, ctx, false);
		}

		private TimeSpan flatAt(DateTime day)
		{
			_CmeHolidays.Rules.Day cme = _CmeHolidays.Rules.Get(day);
			TimeSpan f = Cfg.flat;
			if (cme.RthCloseEt.HasValue && cme.RthCloseEt.Value - Cfg.halfDayExitBefore < f) f = cme.RthCloseEt.Value - Cfg.halfDayExitBefore;
			return f;
		}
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
