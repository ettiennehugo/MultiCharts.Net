// ## 1. Identity
// Catalogue ID: A2-09
// ID mapping: A2-09 -> _A2_09_NoiseBandLong.Strategy.CS (class _A2_09_NoiseBandLong).
// Name: A2-09 noise-band long-only
// Header version: 1
// Rules version: catalogue text, coded 2026-11-15. There is no engines-manual example for this id.
// Study class: _A2_09_NoiseBandLong
// File: sandbox/_A2_09_NoiseBandLong.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/trading-idea-catalogue.md heading for A2-09.
// Taken from the source: the Rules line of that heading.
// Research assumption: ASSUMPTION: Chart is 1-minute. The move from the open is a fraction, |close-rthOpen|/rthOpen, averaged over the same clock minute across the last 14 sessions. A gap day uses max(rthOpen, prior RTH close) as the band base. sVWAP is CurrentVwap1 with Vwap1Type Session. Check times are bar-end minutes of :00 and :30. Re-entry is allowed. There is no protective stop in the source; the exit is the band check and the 15:59 flat.
//
// ## 3. Hypothesis
// Mechanism: the catalogue entry. This file does not add a claim beyond that entry.
// Link: specs/trading-idea-catalogue.md, the A2-09 heading. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: the catalogue rule, on a closed bar.
// Management: sendExits re-sends the stop and the target while the position is open. Size stays 1 contract.
// Exit: the catalogue stop, target or time exit, sent only from sendExits. Not the GX wrapper.
//
// ## 5. Timing
// Signal evaluated: closed bar only. CalcBar returns unless Bars.Status is EBarState.Close, after base.CalcBar.
// Order sent: market next bar, or a stop, as the rule states.
// Can fill: the next bar after the signal bar, or a later bar for a resting stop or limit. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: one contract, long or short as the rule states.
// Re-entry: as the catalogue states. Where it is silent, one attempt per session.
// Same session after a stop: no new entry that session, except where the catalogue allows re-entry.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: the catalogue market. Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 30-minute. Data3 = daily (the #159 sizer ADV20 series).
// Data1: the chart the header names. Tests use data through 2024-12-31 only.
// Data2: the same instrument on 30-minute bars (owner rule: Data2 = native timeframe). The :00 / :30 decision close is the closed Data2 bar's close, through HtfClosedBar.
// Data3: the same instrument on DAILY bars (1-day): ADV20 for the #159 shared sizer (AdvDataStream default 3; pr191-sizing-followup §3.3, Ettienne 2026-12-08 Q2). Required: without it ThreeCap stops at StartCalc with SIZE Error.
// Further series: Not applicable
// Warmup: the ATR or average named in the rule; the sizer needs 20 completed days on Data3 (AdvWarmup) and the M-DAILY ATR20.
//
// ## 9. Entry and filters
// All of these must be true: the catalogue setup and a sizer q of at least 1.
// Skip when: the sizer q is 0 (rate-limited "size 0 (<cap>)" line), there is no daily ATR20 yet ("size 0 (no ATR20)"), a required average is not ready, or the rule's filter fails.
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it (catalogue 2.1, early closes included); evening-session entries are allowed.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = min(qA, qR, qV) (programme overview §7.8.1), or FixedContracts in the mechanics mode (section 17). The entry order sends q. journalArm records the planned entry.
// Risk limit: qR keeps q x (1 x the daily ATR20) x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); the ATR20 is a sizing distance only (no stop order; the A2-69 convention, Confirmed by Ettienne 2026-12-07). q < 1, or no ATR20 yet, skips with a rate-limited "size 0 (<cap>)" / "size 0 (no ATR20)" line, never a forced 1.
// Size is never shrunk to fit a stop: yes.
//
// ## 11. Orders, execution, and costs
// Entry order: the order name in Create.
// Exit orders: sent only from sendExits.
// Fill assumption: next bar for a market order. A stop or limit rests until filled. IOG is off.
// Costs: MultiCharts commission and slippage. This file does not set a fee or a slippage number. Not yet verified
//
// ## 12. Trade management
// While open: sendExits re-sends the stop and the target. Nothing else is added.
//
// ## 13. Exits
// Exit orders are sent only from sendExits. Replacing that method with exitPlan is the GX move.
// Hard stop: the catalogue stop, widened to 14 ticks when the rule places a stop.
// Target: the catalogue target, or Not applicable.
// Time exit: the catalogue flat time, via FlatBy and mustFlatten inside sendExits.
// Invalidation: the catalogue skip rules.
//
// ## 14. Regimes
// Suitable: the catalogue session window.
// Unsuitable: outside that window.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase
// Engines enabled: those set in Create or StartCalc.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, contract years 2000-2035, RollTableFromProfile; Off on a non-futures symbol), with the other protected settings set in code. They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed bar for a later bar.
// Repaint: Not applicable. Closed bars only.
// Survivorship: Not applicable
// Rolls: RollDetection Table (CME roll-date table), unless the file says otherwise.
// Data quality: Not yet verified on a chart.
// Other: ASSUMPTION: Chart is 1-minute. The move from the open is a fraction, |close-rthOpen|/rthOpen, averaged over the same clock minute across the last 14 sessions. A gap day uses max(rthOpen, prior RTH close) as the band base. sVWAP is CurrentVwap1 with Vwap1Type Session. Check times are bar-end minutes of :00 and :30. Re-entry is allowed. There is no protective stop in the source; the exit is the band check and the 15:59 flat.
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
// Interactions: the flat-by cutoff (FlatBy, early-close aware).
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview §7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 3
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 0.01, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1.
// Effect: sets the entry size. ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Required chart data: a separate DAILY series (1-day bars) of the traded instrument at Data3. ThreeCap needs it for ADV20; without it, or if it is not 1-day, the study stops at StartCalc with SIZE Error.
// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT); AbsoluteSize > 0 (where it exists) overrides the sizer.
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
// Uncertainty: no run yet; the ASSUMPTION in section 16; GX is not on this branch; the holdout still sealed.
// No automatic retune. No autonomous live trading. A later parameter change is a new set, written offline.
//
// ## 21. Log diagnostics
// journalArm name: the entry order name.
// logSignal tag: A2-09
// Skip / flatten lines: the trace strings in the file.
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay.
// ASSUMPTION: Chart is 1-minute. The move from the open is a fraction, |close-rthOpen|/rthOpen, averaged over the same clock minute across the last 14 sessions. A gap day uses max(rthOpen, prior RTH close) as the band base. sVWAP is CurrentVwap1 with Vwap1Type Session. Check times are bar-end minutes of :00 and :30. Re-entry is allowed. There is no protective stop in the source; the exit is the band check and the 15:59 flat.
// IOG is disabled. GX exitPlan is not called. Exit orders are sent only from sendExits.


using System;
using System.Collections.Generic;
using PowerLanguage.Function;

namespace PowerLanguage.Strategy
{
	[IOGMode(IOGMode.Disabled)]
	public class _A2_09_NoiseBandLong : _VolumeProfileFuturesBase
	{
		private IOrderMarket m_le, m_lx;
		private readonly Dictionary<int, List<double>> m_hist = new Dictionary<int, List<double>>();
		private int m_lastSlot = -1;

		private double m_restPx; private bool m_restBuy, m_restOn, m_filledSetup; private int m_prevPos, m_fillAnchor, m_restQty = 1;
		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		// #159 / pr191-sizing-followup §4.7: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }
		// pr191-sizing-followup §3.3 (Ettienne 2026-12-08 Q2): Data2 is the 30-minute series, so the daily ADV20 series is Data3.
		public const int DEFAULT_ADV_DATA_STREAM = 3;
		// #159: the shared sizer's q (0 = skip; proposeSize writes the rate-limited "size 0 (<cap>)" line).
		private int m_q;
		public _A2_09_NoiseBandLong(object _ctx) : base(_ctx) { NoEntryMinutesBeforeFlat = 25; SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = DEFAULT_ADV_DATA_STREAM; }

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			FlatBy = new TimeSpan(15, 59, 0);
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A209LE", EOrderAction.Buy));   // #159: Send(q) needs UserSpecified
			m_lx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "A209LX", EOrderAction.Sell));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   //#159: before base.StartCalc (validation and the loud failures run there)
			NeedsDaily = true;   // pr191-sizing-followup §3.2: the sizer's risk distance is 1 x the M-DAILY ATR20 (the A2-69 convention), so the daily engine always runs
			DailyConfig.atrRestartOnRoll = false;   // owner 2026-11-16: carry the 20-day ATR over the roll (PR #46)
		if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;

			Vwap1Type = EVwapType.Session; Vwap1DataStream = 1;
			/* Coder 2026-11-22: a recalc reuses this object, so the history from the previous pass is cleared (no lookahead from a reused list) */ m_hist.Clear(); m_lastSlot = -1; m_nativeTime = DateTime.MinValue; DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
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

		// Coder 2026-11-22 (Analyst native retest of #152: entries filled after the flat-by cutoff): no entry order is sent on or after
		// the cutoff bar (session end minus 5 minutes, early-close aware) until 18:00 ET; an order sent on that bar would fill after the cutoff.
		// Coder 2026-11-22 (owner 22:50 CT): catalogue 2.1 "no new entries after 15:30" as the NoEntryMinutesBeforeFlat input (default 25; 0 = off).
		private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }   // #146 date-aware cutoff
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!IsExist(2)) { logMissingData("Data2"); return; }
			TimeSpan tod = ToEastern(Bars.Time[0]).TimeOfDay;
			// Coder 2026-11-22: the :00 / :30 decision close is the closed Data2 30-minute bar's close (owner rule: Data2 = native timeframe)
			bool new30 = newNativeBar();
			bool check = new30 && tod.Seconds == 0 && tod.Minutes % 30 == 0 && tod >= new TimeSpan(9, 30, 0) && tod < new TimeSpan(16, 0, 0);
			double c30 = double.NaN; if (check) { double o, h, l, v; nativeBar(0, out o, out h, out l, out c30, out v); }
			int pos = StrategyInfo.MarketPosition;
			SessionStats s = Session;
			double vwap = CurrentVwap1;
			double upper = double.NaN;
			if (check && s != null && s.rthOpen > 0)
			{
				int slot = (int)tod.TotalMinutes;
				double frac = Math.Abs(c30 - s.rthOpen) / s.rthOpen;
				List<double> hist;
				if (!m_hist.TryGetValue(slot, out hist)) { hist = new List<double>(); m_hist[slot] = hist; }
				if (hist.Count >= 14)
				{
					double mean = 0; for (int i = hist.Count - 14; i < hist.Count; i++) mean += hist[i]; mean /= 14.0;
					bool gap = s.priorRthClose > 0 && Math.Abs(s.rthOpen - s.priorRthClose) > 0;
					double basis = gap ? Math.Max(s.rthOpen, s.priorRthClose) : s.rthOpen;
					upper = basis * (1.0 + mean);
				}
				hist.Add(frac); if (hist.Count > 14) hist.RemoveAt(0);
			}
			bool sendExits()
			{
				if ((mustFlatten() || flatByEarlyCloseDue(-1))) { m_lx.Send(); return true; }
				if (check && !double.IsNaN(upper) && !double.IsNaN(vwap) && c30 < Math.Max(upper, vwap)) { m_lx.Send(); return true; }
				return false;
			}
			if (pos > 0 && sendExits()) return;
			if (pos != 0 || !check || double.IsNaN(upper) || rollOn(1)) return;
			if (!(c30 > upper)) return;
			m_q = 0;
			if (entryOpen())
			{
				// pr191-sizing-followup §4.7: no stop order (market entry, market exit), so the sizer's stop is a sizing distance of 1 x the
				// M-DAILY ATR20 below the close (the A2-69 convention, Confirmed by Ettienne 2026-12-07). No valid ATR20 yet is a logged skip.
				double atr20 = DailyContext != null && DailyContext.Valid ? DailyContext.Atr20d : double.NaN;
				if (!(atr20 > 0) || double.IsInfinity(atr20)) { logSkip("size 0 (no ATR20)", "no valid M-DAILY ATR20 yet (daily warm-up): the sizer has no risk distance"); return; }
				m_q = proposeSize(1, Bars.Close[0], Bars.Close[0] - atr20);
				if (m_q < 1) return;   // proposeSize wrote the rate-limited "size 0 (<cap>)" line
			}
			(entryOpen() ? m_le : null)?.Send(m_q);
			if (journalOn()) journalArm("A209LE", Bars.Close[0], double.NaN, double.NaN, null);
		}
	}
}
