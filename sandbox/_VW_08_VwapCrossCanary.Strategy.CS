// ## 1. Identity
// Catalogue ID: VW-08
// ID mapping: VW-08 -> _VW_08_VwapCrossCanary.Strategy.CS (class _VW_08_VwapCrossCanary). VwapCrossCanary names the VWAP-cross "Holy Grail" canary.
// Name: VW-08 VWAP-cross "Holy Grail" (canary)
// Header version: 1
// Rules version: specs/strategies/34-vw-08-vwap-cross-holy-grail-canary.md Rev 1.3 (locked 2026-12-27). New standalone sandbox host; the Gate 0 canary EGate0Canary.VW08 stays the reference.
// Study class: _VW_08_VwapCrossCanary
// File: sandbox/_VW_08_VwapCrossCanary.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/34-vw-08-vwap-cross-holy-grail-canary.md Rev 1.3 (catalogue VW-08, sections 2.1 and 2.6; Zarattini and Aziz 2023, SSRN 4631351).
// Taken from the source: long when a closed 1-minute bar closes above the RTH session VWAP, short when it closes below, a close equal to the VWAP keeps the side,
// reverse on the opposite close (host exit and opposite market entry on the same closed bar), no stop, no target, flat by 15:55 ET, 1 contract, the roll session and
// the session after it skipped (G0-b common rules), judged by net Sharpe at 1-tick slippage.
// Research assumption: none beyond the locked spec. _Gate0.Function.CS and _TestGate0.Strategy.CS are not changed (spec 34 section 14 item 1).
//
// ## 3. Hypothesis
// Mechanism: none. This is a control: with honest 1-tick slippage on every fill the rule must come out near 0 or negative. A strongly positive result means the
// simulator, not the rule, is wrong (catalogue VW-08, "Why include it"). Kill the simulator, not the idea, when net Sharpe > 0.5.
// Link: specs/strategies/34-vw-08-vwap-cross-holy-grail-canary.md section 1. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: a closed Data1 bar in the RTH window (ET close strictly after 09:30 and strictly before the flat-by) whose close is above the RTH VWAP (desired side long)
// or below it (desired side short). Flat: a market entry VW08LE / VW08SE at the next bar open. On the other side: the host exit VW08LX / VW08SX for the open quantity and
// the opposite market entry on the same closed bar, both filling at the next bar open (single-bar reversal, Gate 0 parity).
// Management: none. No stop, no target, no break-even, no trail, no adds. A close equal to the VWAP keeps the side.
// Exit: the opposite close (reversal), or the host flat-by exit VW08LX / VW08SX on the first closed bar at or after the flat-by (15:55 ET, early-close aware, flatByDue).
// The host does not call exitBar(), exitPlan() or createGxOrders() and never sets GxInvalidate.
//
// ## 5. Timing
// Signal evaluated: closed Data1 bars only (CalcBar returns unless Bars.Status is EBarState.Close). Intra-bar order (spec 34 section 4): (0) day reset, roll latch;
// (1) the RTH VWAP takes this bar; (2) the flat-by test; (3) the unfilled check of the orders sent on the previous bar (before any early return); then the flat-by exit
// returns, or (4) the signal on this bar.
// Order sent: market orders on the signal bar; the flat-by exit on every closed bar from the flat-by while a position is open.
// Can fill: the next bar's open. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat, long 1 or short 1 (the sized quantity); no adds.
// Re-entry: unlimited (about 15 reversals per day, catalogue VW-08). The desired side is kept while flat, so a flat host re-enters the desired side on the next evaluated bar.
// Same session after a stop: not applicable (no stop).
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: MES / MNQ (catalogue VW-08); ES / NQ as the index reference. Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 1-day only when SizingMode = ThreeCap (AdvDataStream = 2).
// Data1: MES or MNQ 1-minute, 24h Globex template, dxFeed continuous unadjusted. Tests use data through 2024-12-31 only.
// Data2: none for the research chart (SizingMode = FixedContracts, FixedContracts = 1). A 1-day series named by AdvDataStream only with ThreeCap.
// Further series: Not applicable
// Warmup: none beyond the first RTH bar with volume of each day (the VWAP is NaN until then: warmup skip). NeedsDaily = false (no disaster stop).
//
// ## 9. Entry and filters
// All of these must be true: a closed Data1 bar in the RTH window, a VWAP with volume, a desired side (close != VWAP, or the side kept from an earlier bar), the
// position not already on that side, not a roll session or the session after a roll, the entry cut-off open (entryOpen()), and a sizer q of at least 1.
// Skip when: warmup, roll-window, entry-cutoff, size-0, unfilled (rate-limited Info lines through logSkip, each naming the condition; risk$ is n/a for the no-stop canary).
// A blocked opposite entry still sends the host exit for the open side, so the position goes flat instead of reversing (spec 34 Rev 1.2, O4).
// Entry cutoff: entryOpen() = !gxPastFlatCutoff(-1): no entry when the fill bar (the next bar) would end at or after the date-aware flat-by cutoff, so the 15:54 bar
// sends no entry. No NoEntryMinutesBeforeFlat input (spec 34 section 14 item 6, B3); no 09:30-09:45 block.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, entry, entry - side * orderTick()) with a sizing-only reference stop one tick on the protective side of the planned entry
// (spec 34 section 6, NB1). Under FixedContracts the quantity is FixedContracts whatever the stop distance; the reference stop places no order.
// Risk limit: none for the canary (judged by Sharpe, not R). ThreeCap would size on the 1-tick reference risk, so it applies only with the (not built) disaster-stop
// alternative; StartCalc logs a Warning when ThreeCap is selected. q < 1 skips (size-0), never a forced 1.
// Size is never shrunk to fit a stop: yes. The cost floor optionalCostFloor(1) is resolved once per run (no cost row = one startup Warning); no stop is widened.
//
// ## 11. Orders, execution, and costs
// Entry order: VW08LE / VW08SE (MarketNextBar, Contracts.UserSpecified with q in Send), only through entryOpen().
// Exit orders: VW08LX (Sell) / VW08SX (BuyToCover), MarketNextBar, Contracts.UserSpecified with the open quantity. No GX exit orders.
// Fill assumption: the next bar's open for every order. IOG is off; Bar Magnifier off.
// Costs: MultiCharts commission and 1 tick of slippage per fill per the IBKR cost assumptions (MES 2.50 USD round trip); the canary is judged net of them. Not yet verified on this file.
//
// ## 12. Trade management
// While open: nothing but the reversal and the flat-by. No break-even, no trail, no partial, no adds.
//
// ## 13. Exits
// Hard stop: none (spec 34 section 14 item 4; the disaster-stop alternative is not built).
// Target: none.
// Time exit: flat by 15:55 ET through the host's own flatByDue(-1, out reason) exit (early-close aware). The host writes no ESessionExit.FlatBy.
// Invalidation: the opposite close reverses (or, with the entry blocked, exits).
//
// ## 14. Regimes
// Suitable: any RTH session; the canary has no expected edge in any regime.
// Unsuitable: the roll session and the session after a roll (skipped). No news filter (spec 34 section 14 item 7).
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "VW").
// Engines enabled: F-SESS (sessionClock, tradingDayKey, IsRthValueBarEt, rollResetOn), the #159 sizer, M-PORT. A strategy-local RTH VWAP accumulator (_Vw08Vwap).
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, RollTableFromProfile; Off on a non-futures symbol), NeedsDaily = false. They are not strategy inputs.
// Not used: GX, PRICEACTION, M-EVENT, _TodNormaliser, _DvpEngine, the base Session VWAP slot (it includes overnight bars on a 24h chart).
//
// ## 16. Pitfalls
// Lookahead: orders are sent at a closed bar's close for the next bar's open; the VWAP includes the signal bar, which is closed.
// Repaint: Not applicable (closed bars only).
// Survivorship: Not applicable
// Rolls: a session is latched as a roll session when rollResetOn(1) is seen on it (the roll-event bar or a late splice); that session and the next one take no entry.
// The session before a roll is not skipped (Gate 0 parity, G2b), so IsRollWindow(day) is not used.
// Data quality: a bar with Volume <= 0 is not added to the VWAP (Gate 0 parity, G2a).
// Other: an opposite close on the 15:54 bar exits but cannot re-enter (O4); Gate 0 still reverses on that bar, so the two differ there by design.
//
// ## 17. Parameters
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview section 7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode; the canary trades 1 contract (spec 34 section 6).
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2 (_PortSize.FixedContractsDefault); AdvDataStream 0 = unset. Research chart: SizingMode = FixedContracts, FixedContracts = 1.
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1 (0 = class default), 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1; AdvDataStream 0 or a Data index.
// Effect: sets the entry size through proposeSize(side, entry, entry - side * orderTick()). ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row, and otherwise sizes on the 1-tick reference risk (StartCalc Warning).
// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT); q < 1 skips (size-0), never a forced 1.
// Fixed or research-tuned: fixed (FixedContracts = 1 on the research chart; no sweep, 1 config charged to the trial budget as a control)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-12-27 (spec 34 Rev 1.3). No result for this file has been read.
// catalogue-default: the canary passes (simulator honest) when net Sharpe <= 0.5 at 1-tick slippage; net Sharpe > 0.5 means the simulator is suspect (catalogue VW-08). This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/Vw08Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified.
// Window used: a run, when one exists, uses data through 2024-12-31 only.
// Holdout (W-M and W-D Jan 2025-Oct 2026; W-T last 125 sessions) stays unviewed. Do not put those results here.
//
// ## 20. Edge monitoring
// A person reads this section. It does not place orders and it does not change parameters.
// Expectancy: Not yet verified (expected near 0 or negative net of costs: this is a control)
//   Formula: win_rate * avg_win - loss_rate * avg_loss, same cost model as section 11.
// Observations: Not yet verified
// Drift: Not yet verified
// Warning: Not yet verified
// Pause: Not yet verified
// Review: compare trade by trade with the Gate 0 VW08 canary on the same data (spec 34 section 10).
// Uncertainty: no run yet; the holdout is still sealed.
// No automatic retune. No autonomous live trading. A later parameter change is a new set, written offline.
//
// ## 21. Log diagnostics
// journalArm name: not used (no stop, no GX plan).
// logSignal tag: VW-08
// Skip / flatten lines: VW-08 CFG / SIGNAL / EXIT / DAY, and logSkip reasons warmup / roll-window / entry-cutoff / size-0 / unfilled (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the CFG, DAY and skip lines). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any text that names the class, to _TestNN. Order names stay. If slot copies are compiled together, also rename the internal _Vw08Rules, _Vw08Vwap, _Vw08Day, Vw08Decision and EVw08Action.
// The pure rules (_Vw08Rules, _Vw08Vwap, _Vw08Day) compile off-MC under VW08_OFFMC for tests/Vw08Tests; the strategy class is behind #if !VW08_OFFMC.
// The reference implementation is the Gate 0 canary EGate0Canary.VW08 (_Gate0.Function.CS / _TestGate0.Strategy.CS), unchanged.
// IOG is disabled.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>What the VW-08 signal does on one evaluated bar (spec 34 section 4 step 4 and step 5).</summary>
	internal enum EVw08Action { None, Hold, Enter, Reverse, ExitOnly }

	/// <summary>One VW-08 decision: the action, the desired side, the side whose position the host exit closes (0 = none), the side of the market entry
	/// (0 = none) and the skip key of a blocked entry (null = not blocked).</summary>
	internal struct Vw08Decision
	{
		public EVw08Action Action;
		public int Desired, ExitSide, EntrySide;
		public string Skip;
	}

	/// <summary>The strategy-local RTH VWAP (spec 34 section 3, section 14 item 3): sum(p x v) / sum(v) with p = (H + L + C) / 3 over the day's RTH value bars;
	/// a bar with Volume &lt;= 0 (or NaN) is not added, as Gate0Vwap.Add (_Gate0.Function.CS:238). NaN until a bar with volume is added.</summary>
	internal sealed class _Vw08Vwap
	{
		private double m_pv, m_v;
		public int Bars { get; private set; }
		public void Reset() { m_pv = 0; m_v = 0; Bars = 0; }
		public bool Add(double high, double low, double close, double volume)
		{
			if (!(volume > 0) || double.IsInfinity(volume)) return false;
			double p = _Vw08Rules.Typical(high, low, close);
			if (double.IsNaN(p) || double.IsInfinity(p)) return false;
			m_pv += p * volume; m_v += volume; Bars++;
			return true;
		}
		public double Value { get { return m_v > 0 ? m_pv / m_v : double.NaN; } }
	}

	/// <summary>VW-08 rules that do not touch MultiCharts (spec 34 sections 4 to 7). tests/Vw08Tests compiles this file with VW08_OFFMC.</summary>
	internal static class _Vw08Rules
	{
		/// <summary>Section 3: the typical price (H + L + C) / 3.</summary>
		public static double Typical(double high, double low, double close) { return (high + low + close) / 3.0; }

		/// <summary>Section 4 step 3: close &gt; VWAP -&gt; long (+1), close &lt; VWAP -&gt; short (-1), close == VWAP (or either NaN) -&gt; the current desired side unchanged.</summary>
		public static int DesiredSide(double close, double vwap, int current)
		{
			if (double.IsNaN(close) || double.IsNaN(vwap)) return current;
			if (close > vwap) return 1;
			if (close < vwap) return -1;
			return current;
		}

		/// <summary>Section 4 step 5: the entry gate. The roll gate (the roll session or the session after it) first, then the entry cut-off. null = open.</summary>
		public static string GateKey(bool rollBlocked, bool entryOpen)
		{
			if (rollBlocked) return "roll-window";
			if (!entryOpen) return "entry-cutoff";
			return null;
		}

		/// <summary>Section 4 steps 4 and 5 (Rev 1.1 B2, Rev 1.2 O4): posSide is the sign of the open position, desired the desired side, gate the entry gate key.
		/// Same side: Hold. Flat: Enter (or None with the skip key when gated). Other side: Reverse = the host exit for the open side and the opposite entry on the
		/// same bar; when gated, ExitOnly = the host exit still fires and only the opposite entry is skipped. No desired side yet: None.</summary>
		public static Vw08Decision Decide(int posSide, int desired, string gate)
		{
			posSide = Math.Sign(posSide); desired = Math.Sign(desired);
			var d = new Vw08Decision { Action = EVw08Action.None, Desired = desired };
			if (desired == 0) return d;
			if (posSide == desired) { d.Action = EVw08Action.Hold; return d; }
			if (posSide == 0)
			{
				if (gate != null) { d.Skip = gate; return d; }
				d.Action = EVw08Action.Enter; d.EntrySide = desired;
				return d;
			}
			d.ExitSide = posSide;
			if (gate != null) { d.Action = EVw08Action.ExitOnly; d.Skip = gate; return d; }
			d.Action = EVw08Action.Reverse; d.EntrySide = desired;
			return d;
		}

		/// <summary>Section 6 / section 9: a sizer q below 1 drops the entry (size-0). A reversal keeps its host exit (ExitOnly), a flat entry becomes None.
		/// False when the entry was dropped; true when q &gt;= 1 or there was no entry.</summary>
		public static bool ApplySize(ref Vw08Decision d, int q)
		{
			if (d.EntrySide == 0 || q >= 1) return true;
			d.Action = d.ExitSide != 0 ? EVw08Action.ExitOnly : EVw08Action.None;
			d.EntrySide = 0;
			return false;
		}

		/// <summary>Section 6 (Rev 1.2, NB1): the sizing-only reference stop one tick on the protective side of the planned entry (long below, short above).</summary>
		public static double ReferenceStop(int side, double entry, double tick) { return entry - side * tick; }

		/// <summary>Section 9: the SIGNAL action word.</summary>
		public static string ActionWord(EVw08Action a)
		{
			switch (a)
			{
				case EVw08Action.Enter: return "enter";
				case EVw08Action.Reverse: return "reverse";
				case EVw08Action.ExitOnly: return "exit-only";
				case EVw08Action.Hold: return "hold";
				default: return "blocked";
			}
		}

		public static string EntryName(int side) { return side > 0 ? "VW08LE" : "VW08SE"; }
		public static string ExitName(int posSide) { return posSide > 0 ? "VW08LX" : "VW08SX"; }
		public static string SideText(int side) { return side > 0 ? "+1" : side < 0 ? "-1" : "0"; }
		public static string Num(double v) { return double.IsNaN(v) ? "NaN" : v.ToString("0.#####", CultureInfo.InvariantCulture); }
	}

	/// <summary>The VW-08 trading-day state (spec 34 sections 4, 7 and 9): the day key, the RTH VWAP, the desired side, the roll latch (this session and the
	/// previous one), the orders sent on the last bar (unfilled check) and the day's counters. Reset by Reset() in StartCalc (MultiCharts reuses the instance).</summary>
	internal sealed class _Vw08Day
	{
		public readonly _Vw08Vwap Vwap = new _Vw08Vwap();
		public DateTime Day { get; private set; }
		public int Desired;
		public bool RollToday { get; private set; }
		public bool RollPrev { get; private set; }
		public int Entries, Reversals, Exits;
		public DateTime LastDay { get; private set; }
		public int LastEntries { get; private set; }
		public int LastReversals { get; private set; }
		private bool m_sent;
		private int m_sentSide;

		public _Vw08Day() { Reset(); }

		public void Reset()
		{
			Vwap.Reset(); Day = DateTime.MinValue; Desired = 0; RollToday = RollPrev = false;
			Entries = Reversals = Exits = 0; LastDay = DateTime.MinValue; LastEntries = LastReversals = 0;
			m_sent = false; m_sentSide = 0;
		}

		/// <summary>Section 4 step 1: on the first bar of a new trading day the VWAP sums, the desired side and the counters reset, and this session's roll
		/// latch becomes the previous session's. True on a new day.</summary>
		public bool Roll(DateTime day)
		{
			day = day.Date;
			if (day == Day) return false;
			bool first = Day == DateTime.MinValue;
			LastDay = Day; LastEntries = Entries; LastReversals = Reversals;
			RollPrev = !first && RollToday;
			RollToday = false;
			Day = day;
			Vwap.Reset(); Desired = 0; Entries = Reversals = Exits = 0;
			return true;
		}

		/// <summary>Section 4 step 5 (O4): the session is a roll session once rollResetOn(1) is seen on any of its bars.</summary>
		public void MarkRoll() { RollToday = true; }

		/// <summary>Section 4 step 5 / section 7 (G2b): no entry on the roll session or the session after it; the session before a roll is not skipped.</summary>
		public bool RollBlocked { get { return RollToday || RollPrev; } }

		/// <summary>Records the position side the orders sent on this bar should produce at the next open (0 = flat after an exit only).</summary>
		public void Sent(int intendedSide) { m_sent = true; m_sentSide = Math.Sign(intendedSide); }

		/// <summary>Section 4 step 3: on the next closed bar, true when orders were sent on the previous bar and the position is not the intended side.
		/// The record is cleared either way.</summary>
		public bool Unfilled(int posSide, out int expected)
		{
			expected = m_sentSide;
			if (!m_sent) return false;
			m_sent = false;
			return Math.Sign(posSide) != m_sentSide;
		}

		public bool Pending { get { return m_sent; } }
	}
}

#if !VW08_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _VW_08_VwapCrossCanary : _VolumeProfileFuturesBase
	{
		private const string ID = "VW-08";
		private const string RulesVersion = "spec34-rev1.3";

		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview section 7.8.1 item 9), passed to sizerNeeds in StartCalc. The research chart sets
		// SizingMode = FixedContracts and FixedContracts = 1 (spec 34 section 6, B4: the constructor keeps the _PortSize defaults).
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		public _VW_08_VwapCrossCanary(object _ctx) : base(_ctx)
		{
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "VW"; } }

		private IOrderMarket m_le, m_se, m_lx, m_sx;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_cfgLogged, m_floorResolved;
		private int m_floorTicks;
		private readonly _Vw08Day m_day = new _Vw08Day();
		private double m_netAtDay;

		// Position tracking (EXIT lines).
		private int m_posSide, m_posQty;
		private double m_fill, m_netAtEntry;
		private string m_exitReason;

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;   // spec 34 section 7
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "VW08LE", EOrderAction.Buy));
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "VW08SE", EOrderAction.SellShort));
			m_lx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "VW08LX", EOrderAction.Sell));
			m_sx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "VW08SX", EOrderAction.BuyToCover));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			NeedsDaily = false;   // spec 34 section 2 / G1: no disaster stop, so no daily series (re-applied before base.StartCalc)
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* spec 34 Rev 1.2 O1: the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			if (SizingMode == ESizingMode.ThreeCap && traceOn(ETraceLevel.Warning))
				trace(ETraceLevel.Warning, ID + " Warning: SizingMode ThreeCap sizes the no-stop canary on the 1-tick reference stop (spec 34 section 6); the research chart uses SizingMode = FixedContracts, FixedContracts = 1");
		}

		private void resetRun()
		{
			m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false;
			m_day.Reset(); m_netAtDay = 0;
			m_posSide = 0; m_posQty = 0; m_fill = 0; m_netAtEntry = 0; m_exitReason = null;
		}

		// Spec 34 section 7 (Rev 1.1, B3): the own-entry cut-off with no NoEntryMinutesBeforeFlat input; VW_08 is in ownWindowExempt (tests/SandboxCompile).
		private bool entryOpen() { return !gxPastFlatCutoff(-1); }

		/// <summary>Spec 34 section 4 intra-bar order: (0) day reset and the roll latch (before any early return); (1) the RTH VWAP takes the bar; (2) the flat-by
		/// test; (3) the unfilled check (before any early return); the flat-by exit returns; (4) the signal. No exitBar / exitPlan / GX.</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();
			DateTime day = tradingDayKey(Bars.Time[0]);
			if (m_day.Roll(day)) newDay();                                   // (0)
			if (rollResetOn(1)) m_day.MarkRoll();                            // O4: the roll event or a late splice latches the session, every closed Data1 bar
			DateTime et = ToEastern(Bars.Time[0]);
			bool rth = IsRthValueBarEt(et);
			if (rth) m_day.Vwap.Add(Bars.High[0], Bars.Low[0], Bars.Close[0], Bars.Volume[0]);   // (1)
			int pos = StrategyInfo.MarketPosition;
			int posSide = Math.Sign(pos);
			if (posSide != m_posSide || (posSide != 0 && Math.Abs(pos) != m_posQty)) positionChanged(pos);
			string flatWhy;
			bool flatDue = flatByDue(-1, out flatWhy);                       // (2)
			int expected;
			if (m_day.Unfilled(posSide, out expected)) unfilled(posSide, expected);   // (3)
			if (flatDue) { if (pos != 0) flatten(pos, flatWhy); return; }
			if (!rth) return;
			signalBar(et, pos);                                              // (4)
		}

		private void newDay()
		{
			if (m_day.LastDay != DateTime.MinValue && traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, ID + " DAY day(" + m_day.LastDay.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ") entries(" + m_day.LastEntries + ") reversals(" + m_day.LastReversals
					+ ") pnl(" + _Vw08Rules.Num(NetProfit - m_netAtDay) + ") roll(" + m_day.RollPrev + ")");
			m_netAtDay = NetProfit;
		}

		private void unfilled(int posSide, int expected)
		{
			logSkip("unfilled", "the orders sent on the previous bar expected position side " + _Vw08Rules.SideText(expected) + ", position side is " + _Vw08Rules.SideText(posSide) + " (risk$ n/a, no stop)");
		}

		/// <summary>Section 5: the host flat-by exit on every closed bar at or after the flat-by while a position is open (flatByDue reason as GX's wording).</summary>
		private void flatten(int pos, string flatWhy)
		{
			sendExit(Math.Sign(pos), Math.Abs(pos), "flat-by: " + flatWhy);
			m_day.Sent(0);
		}

		/// <summary>Section 4 steps 3 to 5 on an evaluated RTH bar.</summary>
		private void signalBar(DateTime et, int pos)
		{
			double c = Bars.Close[0], vw = m_day.Vwap.Value;
			if (double.IsNaN(vw)) { logSkip("warmup", "bar " + et.TimeOfDay.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET: no RTH bar with volume yet, the VWAP is NaN"); return; }
			int prev = m_day.Desired;
			int desired = _Vw08Rules.DesiredSide(c, vw, prev);
			m_day.Desired = desired;
			int posSide = Math.Sign(pos);
			string gate = _Vw08Rules.GateKey(m_day.RollBlocked, entryOpen());
			Vw08Decision d = _Vw08Rules.Decide(posSide, desired, gate);
			bool changed = desired != prev;
			int q = 0;
			if (d.EntrySide != 0)
			{
				double entry = c;
				int side = d.EntrySide;
				q = size(side, entry);
				if (!_Vw08Rules.ApplySize(ref d, q))
					logSkip("size-0", "side(" + _Vw08Rules.SideText(side) + ") entry(" + _Vw08Rules.Num(entry) + ") risk$ n/a (no stop; 1-tick reference stop) sizer q 0 (see the SIZE line for the binding cap)" + (d.ExitSide != 0 ? ": host exit still sent" : ""));
			}
			if (d.Skip != null) logSkip(d.Skip, skipDetail(d, et));
			if (changed) logChange(d, et, c, vw, q);
			if (d.ExitSide != 0) sendExit(d.ExitSide, Math.Abs(pos), d.Action == EVw08Action.Reverse ? "reverse" : "exit-only (" + (d.Skip ?? "size-0") + ")");
			if (d.EntrySide != 0)
			{
				if (d.EntrySide > 0) (entryOpen() ? m_le : null)?.Send(q);
				else (entryOpen() ? m_se : null)?.Send(q);
				if (d.Action == EVw08Action.Reverse) m_day.Reversals++; else m_day.Entries++;
			}
			if (d.ExitSide != 0 || d.EntrySide != 0) m_day.Sent(d.EntrySide);
		}

		/// <summary>Section 6 (NB1): the no-stop canary sizes through proposeSize with the sizing-only reference stop one tick on the protective side.</summary>
		private int size(int side, double entry)
		{
			double stop = roundPx(EPriceRole.Stop, side > 0, entry - side * orderTick());   // GX spec rev 1.4 §4.14.4 step 2: the 1-tick reference stop on the grid
			if (!stopsOk(side > 0, entry, stop, stop)) return 0;   // step 4: no widen (the canary reports the floor only), so the widened stop is the reference stop
			return proposeSize(side, entry, stop, stop);
		}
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

		private void sendExit(int posSide, int qty, string reason)
		{
			if (qty < 1) return;
			if (posSide > 0) m_lx.Send(qty); else m_sx.Send(qty);
			m_exitReason = reason;
		}

		private string skipDetail(Vw08Decision d, DateTime et)
		{
			string bar = et.TimeOfDay.ToString(@"hh\:mm", CultureInfo.InvariantCulture);
			string what = d.ExitSide != 0 ? "reversal to side(" + _Vw08Rules.SideText(d.Desired) + ") blocked, host exit " + _Vw08Rules.ExitName(d.ExitSide) + " still sent" : "entry side(" + _Vw08Rules.SideText(d.Desired) + ") blocked";
			if (d.Skip == "roll-window")
				return what + ": trading day " + m_day.Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + (m_day.RollToday ? " is a roll session" : " follows a roll session") + " (G0-b rule; risk$ n/a, no stop)";
			return what + ": bar " + bar + " ET, the fill bar is at or after the flat-by cutoff (entryOpen; risk$ n/a, no stop)";
		}

		private void logChange(Vw08Decision d, DateTime et, double c, double vw, int q)
		{
			var ctx = new Dictionary<string, string> { { "vwap", _Vw08Rules.Num(vw) }, { "action", _Vw08Rules.ActionWord(d.Action) } };
			if (d.Skip != null) ctx["blocked"] = d.Skip;
			bool taken = d.EntrySide != 0;
			logSignal(ID, d.Desired, c, c, ctx, taken);
			if (!journalOn()) return;
			trace(ETraceLevel.Journal, ID + " SIGNAL side(" + _Vw08Rules.SideText(d.Desired) + ") time(" + et.TimeOfDay.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + ") close(" + _Vw08Rules.Num(c) + ") vwap(" + _Vw08Rules.Num(vw)
				+ ") action(" + _Vw08Rules.ActionWord(d.Action) + ")" + (d.Skip != null ? " blocked(" + d.Skip + ")" : "") + (taken ? " qty(" + q + ")" : ""));
		}

		/// <summary>A change in the position (a fill, a reversal or a flat-by): the EXIT line for the closed side, then the new position's entry state.</summary>
		private void positionChanged(int pos)
		{
			int side = Math.Sign(pos);
			if (m_posSide != 0 && side != m_posSide)
			{
				double pnl = NetProfit - m_netAtEntry;
				m_day.Exits++;
				if (journalOn())
					trace(ETraceLevel.Journal, ID + " EXIT side(" + _Vw08Rules.SideText(m_posSide) + ") reason(" + (m_exitReason ?? (Environment.ApplicationCode == EApplicationCode.Portfolio ? "MM" : "UNKNOWN")) + ") px(" + _Vw08Rules.Num(lastExitPrice())
						+ ") entry(" + _Vw08Rules.Num(m_fill) + ") qty(" + m_posQty + ") pnl(" + _Vw08Rules.Num(pnl) + ")");
				m_exitReason = null;
			}
			if (side != 0 && side != m_posSide) { m_fill = StrategyInfo.AvgEntryPrice; m_netAtEntry = NetProfit; }
			m_posSide = side; m_posQty = Math.Abs(pos);
		}

		private double lastExitPrice()
		{
			try
			{
				IMarketPosition held = Positions != null && Positions.Count > 1 ? Positions[1] : CurrentPosition;
				if (held != null && held.ClosedTrades != null && held.ClosedTrades.Count > 0)
				{
					ITrade t = held.ClosedTrades[held.ClosedTrades.Count - 1];
					if (t != null && t.ExitOrder != null) return t.ExitOrder.Price;
				}
			}
			catch (Exception) { }
			return Bars.Open[0];
		}

		/// <summary>optionalCostFloor(1) (Ettienne 2026-12-20, all signals): a symbol with no cost row logs one startup Warning and gets no floor; a known floor is
		/// used (the canary has no stop to widen, so it is reported only); a symbol with a cost row but an unknown floor, or no profile, still goes through
		/// requireCostFloor (Error + throw). Resolved once per run (reset in resetRun).</summary>
		private void ensureFloor()
		{
			if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }
		}

		private void logCfg()
		{
			m_cfgLogged = true;
			ensureFloor();   // the CFG line reports the floor
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ") signal(Data1 close vs RTH VWAP, typical price, Volume <= 0 skipped) reverse(host exits, no GX) stop(none) target(none) disasterStopAtr(off)"
				+ " session(RTH value bars, flat-by 15:55 ET early-close aware, entryOpen cut-off, no 09:30-09:45 block) roll(" + RollDetection + ", roll session + next skipped) news(off) floorTicks(" + m_floorTicks
				+ ")" + tickCfgFields() + " sizing(" + SizingMode + " fixed " + FixedContracts + " risk " + _Vw08Rules.Num(RiskPct) + " advDs " + AdvDataStream + ") needsDaily(" + NeedsDaily + ") family(" + PortfolioFamily + ")");
		}
	}
}
#endif
