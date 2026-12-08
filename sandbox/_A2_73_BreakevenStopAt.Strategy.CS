// ## 1. Identity
// Catalogue ID: A2-73
// ID mapping: A2-73 -> _A2_73_BreakevenStopAt.Strategy.CS (class _A2_73_BreakevenStopAt).
// Name: A2-73 breakeven stop after 3R
// Header version: 1
// Rules version: catalogue specification under the A2-73 heading, rewritten 2026-11-15.
// Study class: _A2_73_BreakevenStopAt
// File: sandbox/_A2_73_BreakevenStopAt.Strategy.CS
// Stage: sandbox
// Host option: Host option EGxPreset.BreakEven3R, default Off, on every GX host.
// Non-trading signal: Breakeven overlay. The host turns it on. This file does not enter.
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/trading-idea-catalogue.md, the A2-73 heading and its Analyst 2 specification.
// Taken from the source: the entry, the filters, the stop, the target and the time exit named there.
// Research assumption: ASSUMPTION: The catalogue entry is an exit overlay, not an entry. It maps to GX BreakEven AtTrigger, BreakEvenUnit RMultiple, BreakEvenValue 3. ASSUMPTION: the rolling-average-gain alternative is not coded; the numeric rule that is coded in the note is 3R. This file does not open a host trade.
//
// ## 3. Hypothesis
// Mechanism: the catalogue entry. This file does not add a claim beyond that entry.
// Link: specs/trading-idea-catalogue.md, the A2-73 heading. Do not paste the entry.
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
// Market tag: both
// Typical: the chart instrument. No symbol is hard-coded.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute.
// Data1: the chart. Tests use data through 2024-12-31 only.
// Data2: Not applicable unless CalcBar reads it.
// Further series: Not applicable
// Warmup: the average or profile the rule names.
//
// ## 9. Entry and filters
// All of these must be true: the catalogue trigger and a sizer q of at least 1 when an order is sent.
// Skip when: rollOn on a futures profile idea, the profile or average is not ready, or the sizer returns q 0.
//
// ## 10. Position sizing and risk
// Size: none: this module sends no order (a journal / veto layer). Its unused arm() template takes q from the caller; a trading version calls sizerNeeds in StartCalc and sizes with the #159 shared sizer's proposeSize (programme overview §7.8.1, §7.8.4).
// Risk limit: none (no order). The 1 percent budget template is retired with T-SR2 (the sizer's qR is that measure).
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
// No exit orders of its own. A host that uses GX expresses this overlay with BreakEven AtTrigger and BreakEvenValue 3 in R multiples.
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
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, contract years 2000-2035, RollTableFromProfile; Off on a non-futures symbol), with the other protected settings set in code. They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders from a closed bar.
// Repaint: Not applicable.
// Survivorship: Not applicable
// Rolls: RollDetection Table (CME roll-date table; owner ruling 2026-11-23: the studies that had rolls off move to the table).
// Data quality: Not yet verified on a chart.
// Other: ASSUMPTION: The catalogue entry is an exit overlay, not an entry. It maps to GX BreakEven AtTrigger, BreakEvenUnit RMultiple, BreakEvenValue 3. ASSUMPTION: the rolling-average-gain alternative is not coded; the numeric rule that is coded in the note is 3R. This file does not open a host trade.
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
// logSignal tag: A2-73
// Skip / flatten lines: the trace strings in this file.
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay.
// Market tag: both
// ASSUMPTION: The catalogue entry is an exit overlay, not an entry. It maps to GX BreakEven AtTrigger, BreakEvenUnit RMultiple, BreakEvenValue 3. ASSUMPTION: the rolling-average-gain alternative is not coded; the numeric rule that is coded in the note is 3R. This file does not open a host trade.
// IOG is disabled.


using System;
using PowerLanguage.Function;
namespace PowerLanguage.Strategy
{
	[IOGMode(IOGMode.Disabled)]
	public class _A2_73_BreakevenStopAt : _VolumeProfileFuturesBase
	{
		private DateTime m_day = DateTime.MinValue;
		public _A2_73_BreakevenStopAt(object _ctx) : base(_ctx) { }
		protected override void Create() { base.Create(); RollDetection = ERollDetection.Table; RollTableFromProfile = true; }
		protected override void StartCalc() { if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off; DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose); base.StartCalc(); }
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close || Bars.CurrentBar < 15) return;
			DateTime day = Bars.Time[0].Date;
			if (day == m_day) return;
			m_day = day;
			double atr = averageTrueRange(Bars, 14);
			double trigger = 3 * atr;
			if (journalOn()) trace(ETraceLevel.Journal, "A2-73 GX BreakEven AtTrigger, unit RMultiple, value 3. A 1 ATR risk would move at " + trigger.ToString("0.00") + " points. No order.");
		}
	}
}
