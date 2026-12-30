// ## 1. Identity
// Catalogue ID: TS-04
// ID mapping: TS-04 -> _TS_04_CLGCPit.Strategy.CS (class _TS_04_CLGCPit).
// Name: TS-04 pit-session host variant
// Header version: 1
// Rules version: catalogue specification under the TS-04 heading, rewritten 2026-11-15.
// Study class: _TS_04_CLGCPit
// File: sandbox/_TS_04_CLGCPit.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/trading-idea-catalogue.md, the TS-04 heading and its Analyst 2 specification.
// Taken from the source: the entry, the filters, the stop, the target and the time exit named there.
// Research assumption: ASSUMPTION: This file runs the PS-01 balance-break rules on the pit clock that the base reads from the root's M-INSTR regular-session row (SR-7, stored in exchange time): CL 08:00 to 13:30 Central (09:00 to 14:30 Eastern), GC 07:20 to 12:30 Central (08:20 to 13:30 Eastern) (coding-plan decision 9). Early closes follow the session calendar. PS-24 is not a second base.
//
// ## 3. Hypothesis
// Mechanism: the catalogue entry. This file does not add a claim beyond that entry.
// Link: specs/trading-idea-catalogue.md, the TS-04 heading. Do not paste the entry.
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
// Size: inherited from _PS_01_BalanceBreakPullback: the #159 shared sizer q = min(qA, qR, qV) (programme overview §7.8.1), with that file's six sizer Inputs (SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream; T-SR2 batch 1).
// Risk limit: inherited: qR keeps q x the stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity; q < 1 skips with a rate-limited "size 0 (<cap>)" line.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) times orderTick() (MinMove / PriceScale).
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
// No exit orders. This file does not open a position.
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
// Base class: _PS_01_BalanceBreakPullback
// Engines enabled: set in Create.
// Engine settings enabled: set in code. They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders from a closed bar.
// Repaint: Not applicable.
// Survivorship: Not applicable
// Rolls: RollDetection Table (CME roll-date table), inherited from _PS_01_BalanceBreakPullback.
// Data quality: Not yet verified on a chart.
// Other: ASSUMPTION: This file runs the PS-01 balance-break rules on the pit clock that the base reads from the root's M-INSTR regular-session row (SR-7, stored in exchange time): CL 08:00 to 13:30 Central (09:00 to 14:30 Eastern), GC 07:20 to 12:30 Central (08:20 to 13:30 Eastern) (coding-plan decision 9). Early closes follow the session calendar. PS-24 is not a second base.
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
// logSignal tag: TS-04
// Skip / flatten lines: the trace strings in this file.
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay.
// Market tag: futures-only
// ASSUMPTION: This file runs the PS-01 balance-break rules on the pit clock that the base reads from the root's M-INSTR regular-session row (SR-7, stored in exchange time): CL 08:00 to 13:30 Central (09:00 to 14:30 Eastern), GC 07:20 to 12:30 Central (08:20 to 13:30 Eastern) (coding-plan decision 9). Early closes follow the session calendar. PS-24 is not a second base.
// IOG is disabled.


using System;
using System.Collections.Generic;
using PowerLanguage.Function;
namespace PowerLanguage.Strategy
{
	[IOGMode(IOGMode.Disabled)]
	public class _TS_04_CLGCPit : _PS_01_BalanceBreakPullback
	{
		public _TS_04_CLGCPit(object _ctx) : base(_ctx) { }
		// Coder 2026-11-22 (coding-plan decision 9): no hard-coded CL clock. SR-7 (Ettienne 2026-12-06): PS-01's base (_VolumeProfileFuturesBase)
		// applies the root's M-INSTR regular-session row in configureSessions, which StartCalc calls: CL 08:00-13:30 CT (09:00-14:30 ET),
		// GC 07:20-12:30 CT (08:20-13:30 ET). The same file is the CL and the GC arm, and every other host on those roots reads the same row.
	}
}
