// ## 1. Identity
// Catalogue ID: MT-03
// ID mapping: MT-03 -> _MT_03_CompositeValueGate.Strategy.CS (class _MT_03_CompositeValueGate).
// Name: MT-03 composite-value gate
// Header version: 1
// Rules version: catalogue entry as implemented by the engines-manual worked example. Ported 2026-11-15. The ten sandbox files from PR 124 are not edited.
// Study class: _MT_03_CompositeValueGate
// File: sandbox/_MT_03_CompositeValueGate.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/trading-idea-catalogue.md heading for MT-03. The code is the engines-manual worked example, renamed to the catalogue file stem.
// Taken from the source: the example's core arm, including its labelled assumptions.
// Research assumption: where the example labels an assumption, that label still applies. The exits are the embedded _GenericExit inherited from _PS_08_NarrowIbBreak (spec 11 Rev 1.4); this file stays on EntryMode = EPs08Entry.Close (spec 11 section 14 item 7, locked by Ettienne 2026-12-27).
//
// ## 3. Hypothesis
// Mechanism: the catalogue entry. This file does not add a claim beyond that entry and the example.
// Link: specs/trading-idea-catalogue.md, the MT-03 heading. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: the worked example's entry, on a closed bar.
// Management: inherited from _PS_08_NarrowIbBreak: GX holds the stop, the target (ExitMode IbTarget) or the EX-05 trail (ExitMode Trail) and the flat-by exit; size from the #159 shared sizer.
// Exit: the embedded GX exits inherited from _PS_08_NarrowIbBreak: stop PS08LS / PS08SS, target PS08LT / PS08ST, flat by 15:55 ET PS08LX / PS08SX.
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
// Market tag: both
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
// All of these must be true: the example's entry conditions, and the 1 percent risk-budget check when the example has one.
// Skip when: the example journals a skip, a roll day when the example skips rolls, or the risk budget fails.
//
// ## 10. Position sizing and risk
// Size: inherited from _PS_08_NarrowIbBreak: the #159 shared sizer q = min(qA, qR, qV) (programme overview §7.8.1), with that file's six sizer Inputs (SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream; T-SR2 batch 2).
// Risk limit: inherited: qR keeps q x the stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity; q < 1 skips with a rate-limited "size 0 (<cap>)" line.
// Size is never shrunk to fit a stop: yes.
//
// ## 11. Orders, execution, and costs
// Entry order: the example's entry order name.
// Exit orders: GX only, inherited from _PS_08_NarrowIbBreak (prefix PS08): PS08LS / PS08SS, PS08LT / PS08ST, PS08LX / PS08SX. Entry: PS08LE / PS08SE (market, EntryMode Close set in the constructor).
// Fill assumption: next bar for a market order. A stop or limit rests until filled. IOG is off.
// Costs: MultiCharts commission and slippage. This file does not set a fee or a slippage number. Not yet verified
//
// ## 12. Trade management
// While open: the example re-sends its stop or target. Nothing else is added.
//
// ## 13. Exits
// Exit orders: this file sends none. The host _PS_08_NarrowIbBreak arms the embedded GX (exitPlan / exitBar); there is no sendExits.
// Hard stop: the example's stop, or Not applicable when the example has none.
// Target: the example's target, or Not applicable.
// Time exit: inherited GX flat-by at 15:55 ET (early close RTH close - 5 min); entries end at the 15:30 ET cut-off (NoEntryMinutesBeforeFlat 25).
// Invalidation: the example's skip rules.
//
// ## 14. Regimes
// Suitable: the example's session window.
// Unsuitable: outside that window, and where the example stands aside.
//
// ## 15. Dependencies
// Base class: _PS_08_NarrowIbBreak
// Engines enabled: those the example turns on in Create or StartCalc.
// Engine settings enabled: RollDetection and the other protected settings the example sets. They are not strategy inputs.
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
// This file declares no strategy [Input] besides the inherited TraceLevel.
// Input: none
// Purpose: Not applicable
// Default: Not applicable
// Units: Not applicable
// Range: Not applicable
// Effect: Not applicable
// Interactions: Not applicable
// Fixed or research-tuned: Not applicable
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
// Uncertainty: no run yet; the example's assumptions; native re-validation pending after the spec 11 PS-08 rebuild; the holdout still sealed.
// No automatic retune. No autonomous live trading. A later parameter change is a new set, written offline.
//
// ## 21. Log diagnostics
// journalArm name: the example's entry order name, when it calls journalArm.
// logSignal tag: MT-03
// Skip / flatten lines: the example's trace strings.
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay.
// Slot copy: this class extends _PS_08_NarrowIbBreak. That file must be in the same compile or the slot does not build.
// The worked example class was _Ex21CompositeValueGate.
// IOG is disabled. GX exitPlan / exitBar run in the inherited _PS_08_NarrowIbBreak code; this file adds only the composite-value hostGate, called once per attempt (at the acceptance on Close). The constructor sets EntryMode = EPs08Entry.Close (no new [Input]).

// Manual v4 example 21 - MT-03 composite-value gate on the example 15 host (PS-08 narrow-IB breakout).
// Rule: long only if price >= the 20-session composite POC and the 20-session V-score >= 0; short mirrors (price <= POC, V-score <= 0).
// Chart: Data1 = 1-minute. Data2 = 5-minute.
// does not depend on the MC Volume Profile study settings.
// Features: F-VP (Composite, ValueMigrationScore, OwnProfileWindow, DevelopingSource), M-VSCORE.
using System;
using PowerLanguage.Function;

namespace PowerLanguage.Strategy
{
	[IOGMode(IOGMode.Disabled)]
	public class _MT_03_CompositeValueGate : _PS_08_NarrowIbBreak
	{
		private const int N = 20;
		public _MT_03_CompositeValueGate(object _ctx) : base(_ctx) { Side = ETradeSide.Both; EntryMode = EPs08Entry.Close; }   /* spec 11 section 14 item 7 (Ettienne 2026-12-27): MT-03 stays on the Close market entry */   // T-SR2: sizes through _PS_08 (sizerNeeds / proposeSize; batch 2)

		protected override void Create()
		{
			base.Create();
			DevelopingSource = EDevelopingSource.Own;   // [Input] on the base: set in code, not in the Format dialog
			OwnProfileWindow = EOwnProfileWindow.Rth;
		}
		protected override void StartCalc() { DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   /* Analyst MC17 (A2-13): DevelopingSource is an [Input]; the chart's saved value replaces the Create() value, so re-apply it */ DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc(); }

		protected override void CalcBar()
		{
			if (Bars.Status == EBarState.Close && !IsExist(2)) { logMissingData("Data2"); return; }
			base.CalcBar();
		}

		protected override bool hostGate(int side, out string why)
		{
			why = null;
			VpExtra comp = Composite(1, N);
			int? v = ValueMigrationScore(1, N);
			if (comp == null || !v.HasValue) { why = "composite/V-score not ready"; return false; }
			double px = Bars.Close[0];
			bool ok = side > 0 ? (px >= comp.poc && v.Value >= 0) : (px <= comp.poc && v.Value <= 0);
			if (!ok) why = $"px {px:F2} vs POC{N} {comp.poc:F2}, V{N} {v.Value}";
			return ok;
		}
	}
}
