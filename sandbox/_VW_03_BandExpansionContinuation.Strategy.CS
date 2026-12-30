// ## 1. Identity
// Catalogue ID: VW-03
// ID mapping: VW-03 -> _VW_03_BandExpansionContinuation.Strategy.CS (class _VW_03_BandExpansionContinuation).
// Name: VW-03 sigma-band expansion continuation (merged A2-10)
// Header version: 2
// Rules version: specs/strategies/21-vw-03-sigma-band-expansion-continuation.md Rev 1.2 (locked 2026-12-27). Full-spec rebuild in place of the 2026-11-15 sandbox port.
// Study class: _VW_03_BandExpansionContinuation
// File: sandbox/_VW_03_BandExpansionContinuation.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/21-vw-03-sigma-band-expansion-continuation.md Rev 1.2 (catalogue VW-03 with merged A2-10, sections 2.1-2.3; programme overview sections 3-8, 7.6a).
// Taken from the source: a local RTH VWAP and volume-weighted sigma from the first Data1 bar with ET close after 09:30 (typical price, engine sigma formula),
// sampled on each closed 5-minute Data2 bar; the filter (VWAP(t) - VWAP(t - SlopeBars)) / SlopeBars > SlopeAtrPerBarLong x ATR5 and sigma(t) > sigma(t - SlopeBars)
// x (1 + SigmaExpandPctLong); the trigger, the second consecutive 5-minute close above VWAP + BandSigmaLong x sigma, each close against its own bar's band;
// a market entry next bar; the stop VWAP + StopSigmaLong x sigma of the signal bar (frozen, cost-floored); the target VWAP + TargetSigmaLong x sigma of the
// signal bar (BandTarget) or a 5-minute close back below the live VWAP + StopSigmaLong x sigma (Trail); flat by 15:55 ET; the short side is the mechanical mirror.
// Research assumption: none beyond the locked spec 21 section 14 decisions (all nine locked by Ettienne 2026-12-27).
// The port (Gate, ExitMode EGxPreset, honorExit, hostGate / entryCutoff, sandboxBook / RestingEntry, Data1 sampled on a 5-minute clock, CurrentVwap1 with the
// chart-session reset, ATR(5) of 1-minute bars, the 6-bar change slope, both closes against the current band) is replaced by this rebuild; the file and class
// name are kept (spec 21 section 14 item 8). A2-10 variant B (the pullback entry after 10:30) is not built (section 14 item 9).
//
// ## 3. Hypothesis
// Mechanism: a close beyond +2 sigma while sigma itself is expanding and VWAP is sloping up means price is accelerating away from where most volume traded;
// mean-reverters who sold +2 sigma are trapped (catalogue VW-03, an author hypothesis: a losing fade does not imply a winning mirror).
// Link: specs/strategies/21-vw-03-sigma-band-expansion-continuation.md section 1. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: on each new closed 5-minute Data2 bar with ET close in the RTH value window (IsRthValueBarEt: after 09:30, up to 16:00 or the early close), a
// sample (close, VWAP, sigma) is recorded; VWAP and sigma are the accumulator snapshot stored on the Data1 bar whose time equals the Data2 close time (I3).
// With at least SlopeBars + 1 samples today and ATR5 warm, the long setup needs the VWAP slope per bar above SlopeAtrPerBarLong x ATR5, sigma expanded by
// more than SigmaExpandPctLong, and the last two 5-minute closes each strictly above their own bar's VWAP + BandSigmaLong x sigma. Short: the mirror.
// Management: in the Trail cell only, a later 5-minute close back below the live VWAP + StopSigmaLong x sigma sets GxInvalidate (TRAIL-1S); otherwise none.
// Exit: GX stop VW03LS / VW03SS, target VW03LT / VW03ST (BandTarget), market exits VW03LX / VW03SX (flat by 15:55 ET, Trail invalidation, news exit when
// NewsExitMinutes > 0). The host sends no exit order of its own; exitPlan is called on the signal bar before the entry Send.
//
// ## 5. Timing
// Signal evaluated: closed Data1 bars only. CalcBar returns unless Bars.Status is EBarState.Close. Intra-bar order (spec 21 section 4, B2): (1) the RTH
// accumulator and its snapshot on RTH value bars; (2) GxMinutesToNews = minutesToNews(), GxInvalidate cleared when flat, exitBar; (3) the Data2 guard
// (IsExist(2) / logMissingData); (4) the new closed 5-minute Data2 bar (HtfClosedBar), one flag per Data1 bar; (5) the Trail check; (6) the setup and entry.
// Order sent: market VW03LE / VW03SE at the close of the signal's Data1 bar.
// Can fill: the next Data1 bar's open. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: one attempt per trading day, both sides together. The attempt is used when the entry is sent, or by a size-0, no-target, stop-beyond-entry,
// side-off or gate skip at the signal.
// Same session after a stop: no.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; NQ, CL and GC as replication, each with its own RTH clock from the M-INSTR row (catalogue VW-03, programme overview section 6 item 8). Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 5-minute. Data3 = 1-day (AdvDataStream).
// Data1: @ES 1-minute, 24h Globex template, dxFeed continuous unadjusted: the RTH VWAP accumulator and GX. Tests use data through 2024-12-31 only.
// Data2: @ES 5-minute, same symbol and template: the 5-minute closes, the samples and ATR5 (closed bars only, HtfClosedBar). Required: no Data2 logs the
// missing series (after exitBar, so an open trade keeps GX) and trades nothing.
// Further series: a 1-day series as Data3 for ThreeCap only (the research chart sets AdvDataStream = 3; the input default stays 0 = not set). M-DAILY is not used.
// Warmup: SlopeBars + 1 RTH 5-minute samples today (the first evaluable sample is the 10:05 ET bar at the default 6) and 16 Data2 bars for ATR5.
//
// ## 9. Entry and filters
// All of these must be true: SlopeBars + 1 valid samples today and ATR5 > 0, the slope and sigma-expansion filters, two consecutive closes beyond the band,
// the bar at or after 09:45 ET, the Side input allows the side, not a roll-window day (IsRollWindow(day) || rollOn(1)), no EventBlackout, not inside the
// NewsExitMinutes window, the entry cut-off open, flat, the attempt unused, the stop at least 1 tick behind the planned entry, the target at least 1 tick
// beyond it (BandTarget) and a sizer q of at least 1.
// Skip when: warmup, no-slope, no-expansion, opening-block, side-off, roll-window, event-blackout, news, entry-cutoff, attempt-used, stop-beyond-entry,
// no-target, size-0, plan-rejected (rate-limited Info lines through logSkip, each naming the condition).
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, entry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview section 7.8.1), or FixedContracts
// in the mechanics mode, on the signal bar.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips
// with a rate-limited size-0 line, never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: VW03LE / VW03SE (market next bar, Contracts.UserSpecified with q in Send).
// Exit orders: GX only (prefix VW03): VW03LS / VW03SS stop, VW03LT1 / VW03ST1 (unused with SingleTarget), VW03LT / VW03ST target, VW03LX / VW03SX market exits,
// VW03LF / VW03SF protective stops. The host creates no exit orders.
// Fill assumption: next bar open for the market entry. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: GxMinutesToNews = minutesToNews() and exitBar on every closed Data1 bar; in the Trail cell a new 5-minute sample closing back inside the live
// VWAP +/- StopSigma x sigma sets GxInvalidate for the next exitBar (logged TRAIL-1S; GX logs INVALIDATE). GxInvalidate is cleared whenever flat.
// No break-even, no partial, no adds.
//
// ## 13. Exits
// Hard stop: VWAP + StopSigmaLong x sigma of the signal sample (short: VWAP - StopSigmaShort x sigma), frozen, widened to optionalCostFloor(1) ticks from the planned
// entry when shorter; GX EntryProvided.
// Target: ExitMode BandTarget: GX SingleTarget, FinalTargetUnit Points, FinalTargetValue = |VWAP + TargetSigmaLong x sigma - planned entry| (short: VWAP - TargetSigmaShort
// x sigma), frozen at the signal; no-target skip when not at least 1 tick beyond the planned entry. ExitMode Trail: no target (TargetMode None); the 5-minute
// close trail through GxInvalidate, the initial stop underneath.
// Time exit: flat by 15:55 ET (GxConfig.SessionExit = FlatBy, FlatByHHMM = -1, early-close aware); TimeStopBars / TimeStopMinutes / MaxHoldDays 0. No overnight hold.
// Invalidation: the Trail cell's 5-minute close back inside the live +/- StopSigma band (TRAIL-1S).
//
// ## 14. Regimes
// Suitable: RTH sessions where price accelerates away from a sloping VWAP while sigma expands.
// Unsuitable: flat-VWAP or contracting-sigma sessions, roll-window days, tier-1 news windows.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "VW").
// Engines enabled: F-VWAP (a local RTH accumulator in this file; VwapAnchor ChartSession reads CurrentVwap1 / CurrentVwapSigma1), F-SESS (IsRthValueBarEt, tradingDayKey,
// ToEastern), M-MTF (HtfClosedBar on Data2), M-EVENT (T1 -2/+10), M-INSTR (cost floor), embedded GX. M-DAILY, PRICEACTION, _TodNormaliser and _DvpEngine are not used.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10 (no flatten), Vwap1Type = Session on Data1 only when VwapAnchor = ChartSession. They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for the next bar; 5-minute closes are read only from closed Data2 bars (HtfClosedBar), and a sample's VWAP / sigma
// is the snapshot at the Data2 close time, so a late detection adds no extra minute (I3).
// Repaint: Not applicable (closed bars only).
// Survivorship: Not applicable
// Rolls: no entry on a roll-window day (IsRollWindow(day) || rollOn(1)); the RTH accumulator resets every trading day, so it never spans a splice; continuous unadjusted data.
// Data quality: the accumulator, the snapshots and the samples live in member variables, never deep Bars[k] reads. ATR5 reads 15 closed 24-hour Data2 bars, so
// pre-open Globex bars are included (intended, I4). A zero-volume Data1 bar weighs 1.
// Other: RTH bars are tested by ET close time (IsRthValueBarEt), never IsRth(), which is already true on the 09:30 bar.
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core is fixed; the registered sweep is BandSigmaLong / BandSigmaShort {1.5, 2.0} x ExitMode {BandTarget, Trail} (4 cells).
//
// Input: Side
// Purpose: direction filter (spec 21 section 4 step 9; locked section 14 item 7).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly drops the short setup, ShortOnly the long setup; a blocked side logs side-off at the signal and uses the day's attempt.
// Interactions: the trigger picks at most one side per sample; Side only removes it.
// Fixed or research-tuned: fixed
//
// Input: VwapAnchor
// Purpose: the VWAP / sigma source (spec 21 section 3; locked section 14 item 1).
// Default: RthLocal
// Units: enum EVw03VwapAnchor { RthLocal, ChartSession }
// Range: RthLocal, ChartSession
// Effect: RthLocal: the local RTH accumulator from the first Data1 bar with ET close after 09:30 (primary). ChartSession: F-VWAP CurrentVwap1 / CurrentVwapSigma1 with
// the chart-session reset (18:00 ET on Globex, overnight volume inside the bands), a comparison cell; StartCalc sets Vwap1Type = Session and Vwap1DataStream = 1.
// Interactions: every filter, the trigger, the stop, the target and the Trail exit read the chosen source; the samples stay RTH-only.
// Fixed or research-tuned: fixed (ChartSession is a comparison cell)
//
// Input: ExitMode
// Purpose: the exit rule (spec 21 section 5; locked section 14 item 5).
// Default: BandTarget
// Units: enum EVw03Exit { BandTarget, Trail }
// Range: BandTarget, Trail
// Effect: BandTarget exits at the frozen VWAP + TargetSigmaLong x sigma (short: VWAP - TargetSigmaShort x sigma) through a GX SingleTarget; Trail has no target and exits
// at market after a 5-minute close back below the live VWAP + StopSigmaLong x sigma (short: above VWAP - StopSigmaShort x sigma) through GxInvalidate.
// Interactions: TargetSigmaLong / TargetSigmaShort and the no-target skip matter only with BandTarget; both keep the frozen stop and the 15:55 ET flat-by.
// Fixed or research-tuned: research-tuned (sweep axis {BandTarget, Trail})
//
// Input: BandSigmaLong
// Purpose: the long trigger band in sigma (spec 21 section 4 step 4; locked section 14 item 3).
// Default: 2.0
// Units: sigma multiples
// Range: greater than 1 and greater than StopSigmaLong, less than TargetSigmaLong (an invalid value: an Error line, no trades this run)
// Effect: the last two 5-minute closes must each be strictly above their own bar's VWAP + BandSigmaLong x sigma.
// Interactions: StopSigmaLong < BandSigmaLong < TargetSigmaLong.
// Fixed or research-tuned: research-tuned (sweep axis {1.5, 2.0})
//
// Input: BandSigmaShort
// Purpose: the short trigger band in sigma (spec 21 section 5a).
// Default: 2.0
// Units: sigma multiples
// Range: greater than 1 and greater than StopSigmaShort, less than TargetSigmaShort (an invalid value: an Error line, no trades this run)
// Effect: the last two 5-minute closes must each be strictly below their own bar's VWAP - BandSigmaShort x sigma.
// Interactions: StopSigmaShort < BandSigmaShort < TargetSigmaShort.
// Fixed or research-tuned: research-tuned (sweep axis {1.5, 2.0})
//
// Input: SlopeAtrPerBarLong
// Purpose: the long VWAP slope filter (spec 21 section 4 step 3; locked section 14 item 2).
// Default: 0.15
// Units: ATR5 multiples per 5-minute bar
// Range: 0 or more (an invalid value: an Error line, no trades this run)
// Effect: (VWAP(t) - VWAP(t - SlopeBars)) / SlopeBars must be strictly above SlopeAtrPerBarLong x ATR5, else no-slope.
// Interactions: SlopeBars sets the look-back; ATR5 is the simple mean of the last 14 closed 5-minute true ranges.
// Fixed or research-tuned: fixed
//
// Input: SlopeAtrPerBarShort
// Purpose: the short VWAP slope filter (spec 21 section 5a).
// Default: 0.15
// Units: ATR5 multiples per 5-minute bar
// Range: 0 or more (an invalid value: an Error line, no trades this run)
// Effect: (VWAP(t - SlopeBars) - VWAP(t)) / SlopeBars must be strictly above SlopeAtrPerBarShort x ATR5, else no-slope.
// Interactions: SlopeBars sets the look-back.
// Fixed or research-tuned: fixed
//
// Input: SlopeBars
// Purpose: the look-back for the slope and the sigma expansion (spec 21 section 4 step 3, N2).
// Default: 6
// Units: 5-minute samples
// Range: 1 to 24 (an invalid value: an Error line, no trades this run)
// Effect: the filters compare sample t with sample t - SlopeBars of the same day; SlopeBars + 1 samples are needed (the 10:05 ET sample at 6).
// Interactions: both sides; the history is cleared at the day reset, so the look-back never reaches the prior session.
// Fixed or research-tuned: fixed
//
// Input: SigmaExpandPctLong
// Purpose: the long sigma-expansion filter (spec 21 section 4 step 3).
// Default: 0.1
// Units: fraction, 0 to 1 with 1 = 100%
// Range: 0 to 1 (an invalid value: an Error line, no trades this run)
// Effect: sigma(t) must be strictly above sigma(t - SlopeBars) x (1 + SigmaExpandPctLong), else no-expansion.
// Interactions: SlopeBars.
// Fixed or research-tuned: fixed
//
// Input: SigmaExpandPctShort
// Purpose: the short sigma-expansion filter (spec 21 section 5a).
// Default: 0.1
// Units: fraction, 0 to 1 with 1 = 100%
// Range: 0 to 1 (an invalid value: an Error line, no trades this run)
// Effect: sigma(t) must be strictly above sigma(t - SlopeBars) x (1 + SigmaExpandPctShort), else no-expansion.
// Interactions: SlopeBars.
// Fixed or research-tuned: fixed
//
// Input: StopSigmaLong
// Purpose: the long stop band and the Trail exit band (spec 21 section 5).
// Default: 1.0
// Units: sigma multiples
// Range: 0 or more and less than BandSigmaLong (an invalid value: an Error line, no trades this run)
// Effect: the frozen stop VWAP + StopSigmaLong x sigma of the signal sample, widened to the cost floor; in the Trail cell a 5-minute close below the live
// VWAP + StopSigmaLong x sigma exits.
// Interactions: stop-beyond-entry when the stop is not at least 1 tick below the planned entry.
// Fixed or research-tuned: fixed
//
// Input: StopSigmaShort
// Purpose: the short stop band and the Trail exit band (spec 21 section 5a).
// Default: 1.0
// Units: sigma multiples
// Range: 0 or more and less than BandSigmaShort (an invalid value: an Error line, no trades this run)
// Effect: the frozen stop VWAP - StopSigmaShort x sigma of the signal sample, widened to the cost floor; in the Trail cell a 5-minute close above the live
// VWAP - StopSigmaShort x sigma exits.
// Interactions: stop-beyond-entry when the stop is not at least 1 tick above the planned entry.
// Fixed or research-tuned: fixed
//
// Input: TargetSigmaLong
// Purpose: the long BandTarget level (spec 21 section 5).
// Default: 3.0
// Units: sigma multiples
// Range: greater than BandSigmaLong (an invalid value: an Error line, no trades this run)
// Effect: the frozen GX target VWAP + TargetSigmaLong x sigma of the signal sample (ExitMode BandTarget only).
// Interactions: no-target when not at least 1 tick above the planned entry.
// Fixed or research-tuned: fixed
//
// Input: TargetSigmaShort
// Purpose: the short BandTarget level (spec 21 section 5a).
// Default: 3.0
// Units: sigma multiples
// Range: greater than BandSigmaShort (an invalid value: an Error line, no trades this run)
// Effect: the frozen GX target VWAP - TargetSigmaShort x sigma of the signal sample (ExitMode BandTarget only).
// Interactions: no-target when not at least 1 tick below the planned entry.
// Fixed or research-tuned: fixed
//
// Input: NewsExitMinutes
// Purpose: the pre-release exit and entry window around tier-1 events (programme overview section 7.6).
// Default: 0 (off)
// Units: minutes
// Range: 0 to 120 (an invalid value: an Error line, no trades this run)
// Effect: when above 0, GX exits an open trade this many minutes before a tier-1 release (GxConfig.NewsExitMinutes, GxMinutesToNews), and no entry is sent while
// 0 < minutes to the release < NewsExitMinutes + Data1 bar minutes (news skip).
// Interactions: the tier-1 EventBlackout -2/+10 blocks entries independently (event-blackout skip).
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: entry cut-off before the flat-by (catalogue 2.1 "no new entries after 15:30").
// Default: 25 minutes
// Units: minutes
// Range: 0 or more (0 = off; a negative value is invalid: an Error line, no trades this run)
// Effect: no entry order is sent when its fill bar would end within this many minutes of the date-aware flat-by cutoff (entry-cutoff skip).
// Interactions: GxConfig.FlatByHHMM -1 (15:55 ET, early-close aware).
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview section 7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset.
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1; AdvDataStream 0 or a Data index.
// Effect: sets the entry size through proposeSize(side, entry, structuralStop, widenedStop). ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: on the 1-minute + 5-minute research chart the daily series is Data3 (AdvDataStream = 3); in Portfolio Trader the caps use pm.book and the MM may lower or deny q (M-PORT); q < 1 skips (size-0), never a forced 1.
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-11-15 (kept for the 2026-12-28 rebuild). No result for this file has been read.
// catalogue-default: judge this file by its catalogue kill (the VWAP version <= the same rule on Keltner EMA +/- ATR bands with matched trigger frequency), catalogue section 2.3. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/Vw03Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified.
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
// Uncertainty: no run yet; the holdout is still sealed.
// No automatic retune. No autonomous live trading. A later parameter change is a new set, written offline.
//
// ## 21. Log diagnostics
// journalArm name: VW03LE / VW03SE.
// logSignal tag: VW-03
// Skip / flatten lines: VW-03 CFG / SAMPLE (Verbose) / SIGNAL / ARM / TRAIL-1S / EXIT, and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the CFG / SIGNAL and skip lines; Verbose for SAMPLE). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together,
// also rename the internal _Vw03Rules, Vw03RthVwap, Vw03Sample and _Vw03Day.
// The pure rules (_Vw03Rules, Vw03RthVwap, Vw03Sample, _Vw03Day) compile off-MC under VW03_OFFMC for tests/Vw03Tests; the strategy class is behind #if !VW03_OFFMC.
// No sandbox file derives from this class.
// IOG is disabled.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>VW-03 local RTH VWAP and volume-weighted sigma (spec 21 section 3, F-VWAP): typical price (H + L + C) / 3, weight max(1, volume),
	/// VWAP = sum(pv) / sum(v), sigma = sqrt(max(0, sum(p2v) / sum(v) - VWAP^2)) (the engine formula, _VpVwapEngine).</summary>
	internal sealed class Vw03RthVwap
	{
		private double m_sumW, m_sumPW, m_sumP2W;
		public int Count { get; private set; }
		public double Vwap { get { return m_sumW > 0 ? m_sumPW / m_sumW : double.NaN; } }
		public double Sigma
		{
			get
			{
				if (!(m_sumW > 0)) return double.NaN;
				double vw = m_sumPW / m_sumW;
				return Math.Sqrt(Math.Max(0, m_sumP2W / m_sumW - vw * vw));
			}
		}

		public void Reset() { m_sumW = 0; m_sumPW = 0; m_sumP2W = 0; Count = 0; }

		/// <summary>Adds one closed RTH Data1 bar; a bar with zero (or negative) volume weighs 1.</summary>
		public void Add(double high, double low, double close, double volume)
		{
			double p = (high + low + close) / 3.0;
			double w = Math.Max(1.0, volume);
			m_sumW += w; m_sumPW += p * w; m_sumP2W += p * p * w;
			Count++;
		}
	}

	/// <summary>One RTH 5-minute sample (spec 21 section 4 step 2): the Data2 bar's close and the VWAP / sigma snapshot at its close time.</summary>
	internal sealed class Vw03Sample
	{
		public DateTime Time;      // the Data2 bar time (bar end, exchange time as HtfClosedBar reports it)
		public TimeSpan CloseEt;   // its ET close time
		public double Close, Vwap, Sigma;
		/// <summary>Sigma &gt; 0 and VWAP &gt; 0; an invalid sample breaks any consecutive-close count.</summary>
		public bool Valid { get { return Sigma > 0 && Vwap > 0 && !double.IsNaN(Close); } }
	}

	/// <summary>VW-03 rules that do not touch MultiCharts (spec 21 sections 4, 5, 5a, 8, 9). tests/Vw03Tests compiles this file with VW03_OFFMC.</summary>
	internal static class _Vw03Rules
	{
		/// <summary>The RTH open (09:30 ET) and the end of the shared opening block (09:45 ET, Prog 7.6a).</summary>
		public static readonly TimeSpan RthOpenEt = new TimeSpan(9, 30, 0), RthEndEt = new TimeSpan(16, 0, 0), BlockEndEt = new TimeSpan(9, 45, 0);
		public const int AtrLength = 14, MinSlopeBars = 1, MaxSlopeBars = 24;

		/// <summary>Section 2 (Batch 6 B1 lesson): an RTH value bar has its ET close strictly after the RTH open and at or before the RTH end (the day's
		/// early close when earlier). The strategy uses IsRthValueBarEt, which applies this with the instrument's clock; never IsRth().</summary>
		public static bool RthValueBar(TimeSpan closeEt, TimeSpan rthOpen, TimeSpan rthEnd) { return closeEt > rthOpen && closeEt <= rthEnd; }

		/// <summary>Section 4 step 4 (locked item 3): the last two samples both valid and each close strictly beyond its own bar's VWAP +/- band x sigma.
		/// +1 long, -1 short, 0 none.</summary>
		public static int Trigger(IList<Vw03Sample> s, double bandLong, double bandShort)
		{
			int n = s.Count;
			if (n < 2) return 0;
			Vw03Sample a = s[n - 1], b = s[n - 2];
			if (!a.Valid || !b.Valid) return 0;
			if (a.Close > a.Vwap + bandLong * a.Sigma && b.Close > b.Vwap + bandLong * b.Sigma) return +1;
			if (a.Close < a.Vwap - bandShort * a.Sigma && b.Close < b.Vwap - bandShort * b.Sigma) return -1;
			return 0;
		}

		/// <summary>Section 4 step 3 / 5a (locked item 2, N2): null when the side's filters pass, else the skip key: warmup (fewer than slopeBars + 1 samples,
		/// ATR5 NaN or not &gt; 0, or the look-back sample invalid), no-slope (the per-bar slope not strictly beyond slopeAtr x ATR5), no-expansion (sigma(t) not
		/// strictly above sigma(t - n) x (1 + expandPct)). slopePerBar = (VWAP(t) - VWAP(t - n)) / n; sigmaRatio = sigma(t) / sigma(t - n).</summary>
		public static string Filters(IList<Vw03Sample> s, int side, int slopeBars, double atr5, double slopeAtrLong, double slopeAtrShort, double expandLong, double expandShort,
			out double slopePerBar, out double sigmaRatio)
		{
			slopePerBar = double.NaN; sigmaRatio = double.NaN;
			int n = s.Count;
			if (slopeBars < 1 || n < slopeBars + 1) return "warmup";
			Vw03Sample t = s[n - 1], b = s[n - 1 - slopeBars];
			if (!t.Valid || !b.Valid) return "warmup";
			slopePerBar = (t.Vwap - b.Vwap) / slopeBars;
			sigmaRatio = t.Sigma / b.Sigma;
			if (double.IsNaN(atr5) || !(atr5 > 0)) return "warmup";
			double slope = side > 0 ? slopePerBar : -slopePerBar;
			if (!(slope > (side > 0 ? slopeAtrLong : slopeAtrShort) * atr5)) return "no-slope";
			if (!(t.Sigma > b.Sigma * (1 + (side > 0 ? expandLong : expandShort)))) return "no-expansion";
			return null;
		}

		/// <summary>Sections 5 / 5a: VWAP + side x k x sigma (the stop with StopSigma, the target with TargetSigma).</summary>
		public static double BandLevel(int side, double vwap, double sigma, double k) { return side > 0 ? vwap + k * sigma : vwap - k * sigma; }

		/// <summary>Section 5: the frozen stop is not at least 1 tick behind the planned entry (long below, short above): stop-beyond-entry.</summary>
		public static bool StopBeyondEntry(int side, double entry, double stop, double tick)
		{
			if (double.IsNaN(entry) || double.IsNaN(stop)) return true;
			double eps = tick * 1e-6;
			return side > 0 ? !(stop <= entry - tick + eps) : !(stop >= entry + tick - eps);
		}

		/// <summary>Section 5 (no target behind entry): the target at least 1 tick beyond the planned entry (short: below), else no-target.</summary>
		public static bool TargetOk(int side, double target, double entry, double tick)
		{
			if (double.IsNaN(target) || double.IsNaN(entry)) return false;
			double eps = tick * 1e-6;
			return side > 0 ? target >= entry + tick - eps : target <= entry - tick + eps;
		}

		/// <summary>The cost floor: the stop at least floorDist from the planned entry (long min, short max); 0 leaves the stop unchanged.</summary>
		public static double Widen(int side, double entry, double stop, double floorDist)
		{
			if (!(floorDist > 0)) return stop;
			return side > 0 ? Math.Min(stop, entry - floorDist) : Math.Max(stop, entry + floorDist);
		}

		/// <summary>Section 5 (ExitMode Trail, N3): a valid 5-minute sample closing strictly below the live VWAP + k x sigma (short: strictly above VWAP - k x sigma).</summary>
		public static bool TrailExit(int side, Vw03Sample s, double k)
		{
			if (s == null || !s.Valid) return false;
			return side > 0 ? s.Close < s.Vwap + k * s.Sigma : s.Close > s.Vwap - k * s.Sigma;
		}

		/// <summary>Section 4 step 5 (locked item 6): no entry on a Data1 bar with ET close before 09:45.</summary>
		public static bool OpeningBlock(TimeSpan closeEt) { return closeEt < BlockEndEt; }

		/// <summary>Side input as booleans: LongOnly blocks the short side, ShortOnly the long side.</summary>
		public static bool SideOff(int side, bool longAllowed, bool shortAllowed) { return side > 0 ? !longAllowed : side < 0 && !shortAllowed; }

		/// <summary>True range of a bar against the prior close.</summary>
		public static double TrueRange(double high, double low, double prevClose)
		{
			return Math.Max(high - low, Math.Max(Math.Abs(high - prevClose), Math.Abs(low - prevClose)));
		}

		/// <summary>Section 3 (B1, locked item 4): ATR5 = the simple mean of AtrLength true ranges, bar k against the close of bar k + 1 (index 0 = the last closed
		/// 5-minute bar); NaN when fewer than AtrLength + 1 bars are given (warm-up).</summary>
		public static double MeanTrueRange(IList<double> high, IList<double> low, IList<double> close)
		{
			if (high == null || low == null || close == null || high.Count < AtrLength + 1 || low.Count < AtrLength + 1 || close.Count < AtrLength + 1) return double.NaN;
			double sum = 0;
			for (int k = 0; k < AtrLength; k++) sum += TrueRange(high[k], low[k], close[k + 1]);
			return sum / AtrLength;
		}

		/// <summary>Section 9 (I8): culture-invariant ET HH:mm.</summary>
		public static string Clock(TimeSpan t) { return t.ToString(@"hh\:mm", CultureInfo.InvariantCulture); }

		/// <summary>StartCalc validation of the strategy inputs (spec 21 section 8.1 ranges). Empty when every input is valid.</summary>
		public static List<string> InputProblems(double bandLong, double bandShort, double slopeLong, double slopeShort, int slopeBars, double expandLong, double expandShort,
			double stopLong, double stopShort, double targetLong, double targetShort, int newsExitMinutes, int noEntryMinutes)
		{
			var bad = new List<string>();
			if (double.IsNaN(bandLong) || !(bandLong > 1)) bad.Add("BandSigmaLong(" + Num(bandLong) + ") must be > 1");
			if (double.IsNaN(bandShort) || !(bandShort > 1)) bad.Add("BandSigmaShort(" + Num(bandShort) + ") must be > 1");
			if (double.IsNaN(slopeLong) || slopeLong < 0) bad.Add("SlopeAtrPerBarLong(" + Num(slopeLong) + ") must be >= 0");
			if (double.IsNaN(slopeShort) || slopeShort < 0) bad.Add("SlopeAtrPerBarShort(" + Num(slopeShort) + ") must be >= 0");
			if (slopeBars < MinSlopeBars || slopeBars > MaxSlopeBars) bad.Add("SlopeBars(" + slopeBars.ToString(CultureInfo.InvariantCulture) + ") must be 1 to 24");
			if (double.IsNaN(expandLong) || expandLong < 0 || expandLong > 1) bad.Add("SigmaExpandPctLong(" + Num(expandLong) + ") must be a fraction in [0, 1]");
			if (double.IsNaN(expandShort) || expandShort < 0 || expandShort > 1) bad.Add("SigmaExpandPctShort(" + Num(expandShort) + ") must be a fraction in [0, 1]");
			if (double.IsNaN(stopLong) || stopLong < 0 || !(stopLong < bandLong)) bad.Add("StopSigmaLong(" + Num(stopLong) + ") must be >= 0 and < BandSigmaLong(" + Num(bandLong) + ")");
			if (double.IsNaN(stopShort) || stopShort < 0 || !(stopShort < bandShort)) bad.Add("StopSigmaShort(" + Num(stopShort) + ") must be >= 0 and < BandSigmaShort(" + Num(bandShort) + ")");
			if (double.IsNaN(targetLong) || !(targetLong > bandLong)) bad.Add("TargetSigmaLong(" + Num(targetLong) + ") must be > BandSigmaLong(" + Num(bandLong) + ")");
			if (double.IsNaN(targetShort) || !(targetShort > bandShort)) bad.Add("TargetSigmaShort(" + Num(targetShort) + ") must be > BandSigmaShort(" + Num(bandShort) + ")");
			if (newsExitMinutes < 0 || newsExitMinutes > 120) bad.Add("NewsExitMinutes(" + newsExitMinutes.ToString(CultureInfo.InvariantCulture) + ") must be 0 to 120");
			if (noEntryMinutes < 0) bad.Add("NoEntryMinutesBeforeFlat(" + noEntryMinutes.ToString(CultureInfo.InvariantCulture) + ") must be >= 0");
			return bad;
		}

		public static string Num(double v)
		{
			if (double.IsNaN(v)) return "NaN";
			if (double.IsInfinity(v)) return v > 0 ? "+inf" : "-inf";
			return Math.Round(v, 6).ToString("0.######", CultureInfo.InvariantCulture);
		}
	}

	/// <summary>The trading day's VW-03 state (spec 21 section 4 steps 1, 2, 8): the RTH accumulator, the ring of Data1 snapshots (I3), the RTH 5-minute samples
	/// and the one attempt per trading day. Roll clears all of it on the first Data1 bar of a new trading day.</summary>
	internal sealed class _Vw03Day
	{
		public const int RingSize = 32;
		private struct Snap { public DateTime Time; public double Vwap, Sigma; }
		private readonly List<Snap> m_ring = new List<Snap>();
		private readonly List<Vw03Sample> m_samples = new List<Vw03Sample>();
		public readonly Vw03RthVwap Vwap = new Vw03RthVwap();
		public DateTime Day { get; private set; }
		public bool Used { get; private set; }
		public IList<Vw03Sample> Samples { get { return m_samples; } }
		public int SnapCount { get { return m_ring.Count; } }

		public _Vw03Day() { Reset(); }

		/// <summary>Run reset (StartCalc).</summary>
		public void Reset() { Day = DateTime.MinValue; clearDay(); }

		/// <summary>Section 4 step 1: true (and the day cleared) on the first bar of a new trading day.</summary>
		public bool Roll(DateTime day)
		{
			if (day == Day) return false;
			Day = day; clearDay();
			return true;
		}

		private void clearDay() { Vwap.Reset(); m_ring.Clear(); m_samples.Clear(); Used = false; }

		/// <summary>The attempt is consumed (an entry sent, or a size-0 / no-target / stop-beyond-entry / side-off / gate skip at the signal).</summary>
		public void Spend() { Used = true; }

		/// <summary>Section 4 intra-bar step 1: the VWAP / sigma as of a closed RTH Data1 bar, kept in a small ring for the 5-minute sample (I3).</summary>
		public void Snapshot(DateTime barTime, double vwap, double sigma)
		{
			m_ring.Add(new Snap { Time = barTime, Vwap = vwap, Sigma = sigma });
			if (m_ring.Count > RingSize) m_ring.RemoveAt(0);
		}

		/// <summary>Section 4 step 2 (I3): the snapshot stored on the Data1 bar whose time equals the Data2 close time; when no Data1 bar has exactly that time
		/// (a missing minute) the latest snapshot before it. False when there is none.</summary>
		public bool SnapshotAt(DateTime closeTime, out double vwap, out double sigma)
		{
			vwap = double.NaN; sigma = double.NaN;
			for (int i = m_ring.Count - 1; i >= 0; i--)
			{
				if (m_ring[i].Time > closeTime) continue;
				vwap = m_ring[i].Vwap; sigma = m_ring[i].Sigma;
				return true;
			}
			return false;
		}

		/// <summary>Section 4 step 2: records a sample (close of the Data2 bar, the snapshot at its close time).</summary>
		public Vw03Sample AddSample(DateTime time, TimeSpan closeEt, double close)
		{
			double vw, sg;
			bool ok = SnapshotAt(time, out vw, out sg);
			var s = new Vw03Sample { Time = time, CloseEt = closeEt, Close = close, Vwap = ok ? vw : double.NaN, Sigma = ok ? sg : double.NaN };
			m_samples.Add(s);
			return s;
		}
	}
}

#if !VW03_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _VW_03_BandExpansionContinuation : _VolumeProfileFuturesBase
	{
		// Spec 21 section 8.1: typed nested enums.
		public enum ESide { Both, LongOnly, ShortOnly }                 // default Both (locked mirror, section 14 item 7)
		public enum EVw03VwapAnchor { RthLocal, ChartSession }          // default RthLocal (locked section 14 item 1)
		public enum EVw03Exit { BandTarget, Trail }                     // default BandTarget (locked section 14 item 5)

		private const string ID = "VW-03";
		private const string RulesVersion = "spec21-rev1.2";
		private const int SignalDs = 2;                                 // Data2 = 5-minute: the samples and ATR5

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public ESide Side { get; set; }
		[Input] public EVw03VwapAnchor VwapAnchor { get; set; }
		[Input] public EVw03Exit ExitMode { get; set; }
		[Input] public double BandSigmaLong { get; set; }
		[Input] public double BandSigmaShort { get; set; }
		[Input] public double SlopeAtrPerBarLong { get; set; }
		[Input] public double SlopeAtrPerBarShort { get; set; }
		[Input] public int SlopeBars { get; set; }
		[Input] public double SigmaExpandPctLong { get; set; }
		[Input] public double SigmaExpandPctShort { get; set; }
		[Input] public double StopSigmaLong { get; set; }
		[Input] public double StopSigmaShort { get; set; }
		[Input] public double TargetSigmaLong { get; set; }
		[Input] public double TargetSigmaShort { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		public _VW_03_BandExpansionContinuation(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Side = ESide.Both; VwapAnchor = EVw03VwapAnchor.RthLocal; ExitMode = EVw03Exit.BandTarget;
			BandSigmaLong = 2.0; BandSigmaShort = 2.0;
			SlopeAtrPerBarLong = 0.15; SlopeAtrPerBarShort = 0.15;
			SlopeBars = 6;
			SigmaExpandPctLong = 0.1; SigmaExpandPctShort = 0.1;
			StopSigmaLong = 1.0; StopSigmaShort = 1.0;
			TargetSigmaLong = 3.0; TargetSigmaShort = 3.0;
			NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "VW"; } }

		private IOrderMarket m_le, m_se;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_invalid, m_cfgLogged, m_floorResolved;
		private int m_floorTicks;
		private readonly _Vw03Day m_day = new _Vw03Day();
		private DateTime m_t5 = DateTime.MinValue;                     // the last closed 5-minute Data2 bar seen (section 4 intra-bar step 4)

		// Entry sent on the signal bar, waiting for the next bar's fill.
		private bool m_entrySent;

		// Trade state.
		private bool m_inTrade, m_trailSet;
		private int m_side, m_tradeQty;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR;

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			GxOrderPrefix = "VW03"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650)
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "VW03LE", EOrderAction.Buy));
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "VW03SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			if (VwapAnchor == EVw03VwapAnchor.ChartSession) { Vwap1Type = EVwapType.Session; Vwap1DataStream = 1; }   // I2 (A2-12:537): the comparison cell only; Vwap1Type is an [Input], so it is set here, before base.StartCalc
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _Vw03Rules.InputProblems(BandSigmaLong, BandSigmaShort, SlopeAtrPerBarLong, SlopeAtrPerBarShort, SlopeBars, SigmaExpandPctLong, SigmaExpandPctShort,
				StopSigmaLong, StopSigmaShort, TargetSigmaLong, TargetSigmaShort, NewsExitMinutes, NoEntryMinutesBeforeFlat);
			if (bad.Count > 0)
			{
				m_invalid = true;
				trace(ETraceLevel.Error, ID + " Error: invalid inputs, no trades this run: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_invalid = false; m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false;
			m_day.Reset(); m_t5 = DateTime.MinValue;
			m_entrySent = false;
			resetTrade();
		}

		private void resetTrade()
		{
			m_inTrade = false; m_trailSet = false; m_side = 0; m_tradeQty = 0;
			m_fill = 0; m_mfe = 0; m_mae = 0; m_oneR = 0;
		}

		// Coder 2026-11-22 (Analyst native retest of #152: entries filled after the flat-by cutoff): no entry order is sent on or after
		// the cutoff bar (session end minus 5 minutes, early-close aware) until 18:00 ET; an order sent on that bar would fill after the cutoff.
		// Coder 2026-11-22 (owner 22:50 CT): catalogue 2.1 "no new entries after 15:30" as the NoEntryMinutesBeforeFlat input (default 25; 0 = off).
		private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }   // #146 date-aware cutoff

		/// <summary>Spec 21 section 4 intra-bar order (B2, as PS-19:509-517): (1) the day reset and the RTH accumulator snapshot; (2) GxMinutesToNews, GxInvalidate
		/// cleared when flat, exitBar; (3) the Data2 guard; (4) the new closed 5-minute Data2 bar (one flag); (5) the Trail check; (6) the setup and the entry.</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();
			DateTime et = ToEastern(Bars.Time[0]);
			TimeSpan closeEt = et.TimeOfDay;
			DateTime day = tradingDayKey(Bars.Time[0]);
			m_day.Roll(day);                                          // section 4 step 1: the accumulator, the snapshots, the samples and the attempt
			accumulate(et);                                           // (1)
			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos);
			if (pos != 0) track();
			else if (GxInvalidate) GxInvalidate = false;              // (2) cleared whenever flat (PS-07:632)
			GxMinutesToNews = minutesToNews();
			exitBar();
			if (pos != 0) afterExitBar();
			else
			{
				if (m_inTrade) onFlat();
				if (m_entrySent) entryNotFilled();
			}
			if (!IsExist(2)) { logMissingData("Data2"); return; }     // (3) after exitBar, before any HtfClosedBar(2, ...) (spec 21 section 2, B2)
			Vw03Sample s = readData2(day);                            // (4) one new-bar flag (non-null = a new RTH sample today)
			if (s == null) return;
			if (pos != 0) { if (m_inTrade) trail(s); return; }        // (5) the Trail exit check on the new 5-minute close
			if (m_invalid || m_entrySent) return;
			setup(day, closeEt, s);                                   // (6)
		}

		/// <summary>Section 4 intra-bar step 1 / section 3: on an RTH value bar (ET close in (RTH open, RTH end], IsRthValueBarEt, never IsRth()) add the bar to the
		/// local accumulator (RthLocal) and store this bar's VWAP / sigma with its time for the 5-minute sample (I3). ChartSession snapshots CurrentVwap1.</summary>
		private void accumulate(DateTime et)
		{
			if (!IsRthValueBarEt(et)) return;
			double vw, sg;
			if (VwapAnchor == EVw03VwapAnchor.ChartSession)
			{
				vw = double.NaN; sg = double.NaN;
				try { vw = CurrentVwap1; sg = CurrentVwapSigma1; } catch (Exception) { }
			}
			else
			{
				m_day.Vwap.Add(Bars.High[0], Bars.Low[0], Bars.Close[0], Bars.Volume[0]);
				vw = m_day.Vwap.Vwap; sg = m_day.Vwap.Sigma;
			}
			m_day.Snapshot(Bars.Time[0], vw, sg);
		}

		/// <summary>Section 4 intra-bar step 4 / step 2: a new closed 5-minute Data2 bar (M-MTF closed-bar rule through HtfClosedBar), read once per Data1 bar. Returns
		/// the new sample when the bar is an RTH value bar of today (VWAP / sigma from the snapshot at its close time, I3), else null.</summary>
		private Vw03Sample readData2(DateTime day)
		{
			DateTime t; double o, h, l, c, v;
			try { HtfClosedBar(SignalDs, 0, out t, out o, out h, out l, out c, out v); } catch (Exception) { return null; }
			if (t == m_t5) return null;
			m_t5 = t;
			DateTime et5 = ToEastern(t);
			if (tradingDayKey(t) != day || !IsRthValueBarEt(et5)) return null;
			Vw03Sample s = m_day.AddSample(t, et5.TimeOfDay, c);
			if (traceOn(ETraceLevel.Verbose)) logSample(s);
			return s;
		}

		/// <summary>Section 3 (B1, locked item 4; PS-19:558-572): the simple mean of the last 14 CLOSED 5-minute true ranges, NaN in warm-up
		/// (BarsOfData(2).CurrentBar &lt; 16). Never averageTrueRange on Data2, which reads the forming bar and returns 0 in warm-up.</summary>
		private double atr5()
		{
			int n = _Vw03Rules.AtrLength;
			if (BarsOfData(SignalDs).CurrentBar < n + 2) return double.NaN;
			var hi = new List<double>(n + 1); var lo = new List<double>(n + 1); var cl = new List<double>(n + 1);
			try
			{
				for (int k = 0; k <= n; k++)
				{
					DateTime t; double o, h, l, c, v;
					HtfClosedBar(SignalDs, k, out t, out o, out h, out l, out c, out v);
					hi.Add(h); lo.Add(l); cl.Add(c);
				}
			}
			catch (Exception) { return double.NaN; }
			return _Vw03Rules.MeanTrueRange(hi, lo, cl);
		}

		// ---- the setup (spec 21 sections 4, 5, 5a) ----

		/// <summary>Flat, Data2 present, a new RTH sample: the two-close trigger, the slope and sigma-expansion filters, then the signal: attempt, side, gates,
		/// opening block, stop-beyond-entry, no-target, the cost floor, proposeSize, exitPlan and the market entry.</summary>
		private void setup(DateTime day, TimeSpan closeEt, Vw03Sample s)
		{
			IList<Vw03Sample> hist = m_day.Samples;
			int side = _Vw03Rules.Trigger(hist, BandSigmaLong, BandSigmaShort);
			if (side == 0) return;
			double atr = atr5(), slope, ratio;
			string f = _Vw03Rules.Filters(hist, side, SlopeBars, atr, SlopeAtrPerBarLong, SlopeAtrPerBarShort, SigmaExpandPctLong, SigmaExpandPctShort, out slope, out ratio);
			if (f != null) { logSkip(f, "side(" + side + ") two closes beyond the band at " + _Vw03Rules.Clock(s.CloseEt) + " ET but " + filterDetail(f, side, hist.Count, atr, slope, ratio) + ": no signal"); return; }
			if (m_day.Used) { logSkip("attempt-used", "side(" + side + ") signal at " + _Vw03Rules.Clock(s.CloseEt) + " ET: the trading day's one attempt is already used"); return; }
			double entry = Bars.Close[0];
			double stop = roundPx(EPriceRole.Stop, side > 0, _Vw03Rules.BandLevel(side, s.Vwap, s.Sigma, side > 0 ? StopSigmaLong : StopSigmaShort));   // GX spec rev 1.4 §4.14.4 step 2: the structural stop away from the entry
			double target = ExitMode == EVw03Exit.BandTarget ? roundPx(EPriceRole.Target, side > 0, _Vw03Rules.BandLevel(side, s.Vwap, s.Sigma, side > 0 ? TargetSigmaLong : TargetSigmaShort)) : double.NaN;   // GX spec rev 1.4 §4.14.4 step 5: the target away from the entry
			var ctx = new Dictionary<string, string> { { "vwap", _Vw03Rules.Num(s.Vwap) }, { "sigma", _Vw03Rules.Num(s.Sigma) }, { "atr5", _Vw03Rules.Num(atr) }, { "slopePerBar", _Vw03Rules.Num(slope) },
				{ "sigmaRatio", _Vw03Rules.Num(ratio) }, { "anchor", VwapAnchor.ToString() }, { "exitMode", ExitMode.ToString() }, { "bar", _Vw03Rules.Clock(closeEt) } };
			logSignalLine(side, s, entry, stop, target);
			if (sideOff(side)) { m_day.Spend(); logSkip("side-off", "side(" + side + ") blocked by Side(" + Side + "): attempt used"); signal(side, entry, double.NaN, ctx, false); return; }
			string g = gateKey(day);
			if (g != null) { m_day.Spend(); logSkip(g, "side(" + side + ") " + gateDetail(g, day) + ": attempt used"); signal(side, entry, double.NaN, ctx, false); return; }
			if (_Vw03Rules.OpeningBlock(closeEt)) { logSkip("opening-block", "side(" + side + ") bar " + _Vw03Rules.Clock(closeEt) + " ET before 09:45 ET (shared opening block): attempt kept"); signal(side, entry, double.NaN, ctx, false); return; }
			if (_Vw03Rules.StopBeyondEntry(side, entry, stop, orderTick())) { m_day.Spend(); logSkip("stop-beyond-entry", "side(" + side + ") stop(" + _Vw03Rules.Num(stop) + ") not at least 1 tick " + (side > 0 ? "below" : "above") + " the planned entry(" + _Vw03Rules.Num(entry) + ")" + (double.IsNaN(stop) || double.IsInfinity(stop) ? " risk$/ct(n/a: no stop)" : !(side * (entry - stop) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _Vw03Rules.Num(Math.Abs(entry - stop) * bpv()) + ")") + ": attempt used"); signal(side, entry, double.NaN, ctx, false); return; }
			if (ExitMode == EVw03Exit.BandTarget && !_Vw03Rules.TargetOk(side, target, entry, orderTick())) { m_day.Spend(); logSkip("no-target", "side(" + side + ") target(" + _Vw03Rules.Num(target) + ") not at least 1 tick " + (side > 0 ? "above" : "below") + " the planned entry(" + _Vw03Rules.Num(entry) + "): attempt used"); signal(side, entry, double.NaN, ctx, false); return; }
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, side > 0, _Vw03Rules.Widen(side, entry, stop, m_floorTicks * orderTick()));   // GX spec rev 1.4 §4.14.4 step 3: the widened stop re-rounded
			if (_Vw03Rules.StopBeyondEntry(side, entry, widened, orderTick())) { m_day.Spend(); logSkip("stop-beyond-entry", "side(" + side + ") widened stop(" + _Vw03Rules.Num(widened) + ") not at least 1 tick " + (side > 0 ? "below" : "above") + " the planned entry(" + _Vw03Rules.Num(entry) + ")" + (double.IsNaN(widened) || double.IsInfinity(widened) ? " risk$/ct(n/a: no stop)" : !(side * (entry - widened) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _Vw03Rules.Num(Math.Abs(entry - widened) * bpv()) + ")") + ": attempt used"); signal(side, entry, double.NaN, ctx, false); return; }   // GX spec rev 1.4 §4.14.4 step 4: StopOk on the rounded structural and the rounded widened stop before proposeSize (the structural check is above)
			int q = proposeSize(side, entry, stop, widened);
			m_day.Spend();   // the attempt is used at the signal from here on
			if (q < 1) { sizeZero(side, entry, widened); signal(side, entry, widened, ctx, false); return; }
			string name = side > 0 ? "VW03LE" : "VW03SE";
			configureGx(entry, target);
			double gxStop = exitPlan(side > 0, entry, stop, q, market(stop), name);
			if (double.IsNaN(gxStop)) { logSkip("plan-rejected", "side(" + side + ") GX exitPlan rejected the plan entry(" + _Vw03Rules.Num(entry) + ") stop(" + _Vw03Rules.Num(stop) + "): attempt used"); signal(side, entry, widened, ctx, false); return; }
			if (side > 0) (entryOpen() ? m_le : null)?.Send(q);
			else (entryOpen() ? m_se : null)?.Send(q);
			m_entrySent = true;
			armed(name, side, entry, stop, gxStop, target, q, ctx);
		}

		private string filterDetail(string key, int side, int count, double atr, double slope, double ratio)
		{
			if (key == "warmup") return "samples(" + count + ") need SlopeBars + 1 (" + (SlopeBars + 1) + ") valid, atr5(" + _Vw03Rules.Num(atr) + ") must be > 0";
			if (key == "no-slope") return "slopePerBar(" + _Vw03Rules.Num(slope) + ") not " + (side > 0 ? "above " : "below -") + _Vw03Rules.Num(side > 0 ? SlopeAtrPerBarLong : SlopeAtrPerBarShort) + " x atr5(" + _Vw03Rules.Num(atr) + ")";
			return "sigmaRatio(" + _Vw03Rules.Num(ratio) + ") not above 1 + " + _Vw03Rules.Num(side > 0 ? SigmaExpandPctLong : SigmaExpandPctShort);
		}

		/// <summary>The market entry sent on the prior bar did not open a position (Portfolio MM denial or a fill-and-exit on the fill bar): GX is disarmed when
		/// still armed. The attempt stays used.</summary>
		private void entryNotFilled()
		{
			m_entrySent = false;
			if (!GxArmed) return;
			exitDisarm();
			if (journalOn()) trace(ETraceLevel.Journal, ID + " entry not filled on the next bar: GX disarmed, attempt used");
		}

		private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }   // spec 21 section 4 step 7 / section 7 (PS-24:763)

		/// <summary>The entry gates of spec 21 section 4 step 7 (roll window, EventBlackout, news window, cut-off): null when open, else the skip key.</summary>
		private string gateKey(DateTime day)
		{
			if (rollDay(day)) return "roll-window";
			if (EventBlackout) return "event-blackout";
			if (newsWindow()) return "news";
			if (!entryOpen()) return "entry-cutoff";
			return null;
		}

		private string gateDetail(string key, DateTime day)
		{
			TimeSpan et = ToEastern(Bars.Time[0]).TimeOfDay;
			if (key == "roll-window") return "trading day " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " is a roll-window day (G0-c)";
			if (key == "event-blackout") return "tier-1 blackout -2/+10 at " + _Vw03Rules.Clock(et) + " ET";
			if (key == "news") return "minutesTo(" + _Vw03Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + ")";
			return "bar " + _Vw03Rules.Clock(et) + " ET at or after the entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + ")";
		}

		private bool sideOff(int side) { return _Vw03Rules.SideOff(side, Side != ESide.ShortOnly, Side != ESide.LongOnly); }

		// ---- GX (spec 21 section 5) ----

		private void configureGx(double plannedEntry, double target)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			GxConfig.TrailMode = ETrailMode.None;
			if (ExitMode == EVw03Exit.Trail)
			{
				GxConfig.TargetMode = ETargetMode.None; GxConfig.T1Value = 0; GxConfig.FinalTargetValue = 0;   // the 5-minute close trail runs through GxInvalidate
			}
			else
			{
				GxConfig.TargetMode = ETargetMode.SingleTarget; GxConfig.T1Value = 0;
				GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);   // VWAP +/- TargetSigma x sigma of the signal sample, from the planned entry
			}
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = -1;   // 15:55 ET (RTH close - 5 min, early-close aware)
			GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;
			GxConfig.MaxHoldDays = 0;
			GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;
			GxConfig.NewsExitMinutes = NewsExitMinutes;
			GxConfig.ExitControl = EExitControl.None;
		}

		private ExitMarket market(double structural)
		{
			ExitMarket mkt = new ExitMarket();
			mkt.Tick = orderTick(); mkt.FloorTicks = m_floorTicks;
			try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			mkt.EntryStop = structural; mkt.SignalLow = Bars.Low[0]; mkt.SignalHigh = Bars.High[0];   // the signal's Data1 bar
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);   // Data1 minutes: GX steps on every closed Data1 bar
			return mkt;
		}

		// ---- position ----

		private void onFill(int pos)
		{
			m_inTrade = true; m_entrySent = false; m_trailSet = false;
			m_side = pos > 0 ? +1 : -1;
			m_fill = StrategyInfo.AvgEntryPrice;
			m_mfe = 0; m_mae = 0; m_netAtEntry = NetProfit;
		}

		private void track()
		{
			double hi = Bars.High[0], lo = Bars.Low[0];
			if (m_side > 0) { m_mfe = Math.Max(m_mfe, hi - m_fill); m_mae = Math.Max(m_mae, m_fill - lo); }
			else { m_mfe = Math.Max(m_mfe, m_fill - lo); m_mae = Math.Max(m_mae, hi - m_fill); }
		}

		/// <summary>Section 5 (ExitMode Trail, N3): a new 5-minute close back inside the live VWAP +/- StopSigma x sigma sets GxInvalidate for the next exitBar
		/// and logs TRAIL-1S (GX then exits at market and logs INVALIDATE). The initial stop stays underneath.</summary>
		private void trail(Vw03Sample s)
		{
			if (ExitMode != EVw03Exit.Trail || m_trailSet) return;
			double k = m_side > 0 ? StopSigmaLong : StopSigmaShort;
			if (!_Vw03Rules.TrailExit(m_side, s, k)) return;
			GxInvalidate = true; m_trailSet = true;
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " TRAIL-1S side(" + m_side + ") time(" + _Vw03Rules.Clock(s.CloseEt) + ") close(" + _Vw03Rules.Num(s.Close) + ") band(" + _Vw03Rules.Num(_Vw03Rules.BandLevel(m_side, s.Vwap, s.Sigma, k))
					+ ") vwap(" + _Vw03Rules.Num(s.Vwap) + ") sigma(" + _Vw03Rules.Num(s.Sigma) + "): GxInvalidate set, GX exits at market next bar");
		}

		/// <summary>After exitBar: cache the GX position (not readable once flat).</summary>
		private void afterExitBar()
		{
			ExitPosition p = GxPosition;
			if (p == null) return;
			if (p.InitialRPrice > 0) m_oneR = p.InitialRPrice;
			if (p.Qty > 0) m_tradeQty = p.Qty;
		}

		private void onFlat()
		{
			string r = GxLastCloseReason ?? "";
			if (string.IsNullOrEmpty(r)) r = Environment.ApplicationCode == EApplicationCode.Portfolio ? "MM" : "UNKNOWN";
			if (m_trailSet && r == "INVALIDATE") r = "TRAIL-1S";   // section 9 (N3): the strategy's own label for the Trail exit
			double pnl = NetProfit - m_netAtEntry;
			double rDollars = m_oneR * bpv() * Math.Max(1, m_tradeQty);
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Vw03Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") plannedR$(" + _Vw03Rules.Num(rDollars) + ") pnl$(" + _Vw03Rules.Num(pnl) + ")");
			resetTrade();
			GxInvalidate = false;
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

		private double bpv() { try { return Bars.Info.BigPointValue; } catch (Exception) { return 0; } }

		// ---- logging ----

		private void logSample(Vw03Sample s)
		{
			IList<Vw03Sample> h = m_day.Samples;
			int n = h.Count;
			double slope = double.NaN, ratio = double.NaN;
			if (SlopeBars >= 1 && n >= SlopeBars + 1)
			{
				Vw03Sample b = h[n - 1 - SlopeBars];
				if (s.Valid && b.Valid) { slope = (s.Vwap - b.Vwap) / SlopeBars; ratio = s.Sigma / b.Sigma; }
			}
			trace(ETraceLevel.Verbose, ID + " SAMPLE time(" + _Vw03Rules.Clock(s.CloseEt) + ") close(" + _Vw03Rules.Num(s.Close) + ") vwap(" + _Vw03Rules.Num(s.Vwap) + ") sigma(" + _Vw03Rules.Num(s.Sigma) + ") atr5(" + _Vw03Rules.Num(atr5())
				+ ") slopePerBar(" + _Vw03Rules.Num(slope) + ") sigmaRatio(" + _Vw03Rules.Num(ratio) + ")" + (s.Valid ? "" : " invalid"));
		}

		private void logSignalLine(int side, Vw03Sample s, double entry, double stop, double target)
		{
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " SIGNAL side(" + side + ") time(" + _Vw03Rules.Clock(s.CloseEt) + ") close(" + _Vw03Rules.Num(entry) + ") vwap(" + _Vw03Rules.Num(s.Vwap) + ") sigma(" + _Vw03Rules.Num(s.Sigma)
				+ ") stop(" + _Vw03Rules.Num(stop) + ") target(" + (ExitMode == EVw03Exit.BandTarget ? _Vw03Rules.Num(target) : "trail") + ")");
		}

		private void armed(string name, int side, double entry, double structural, double widened, double target, int q, Dictionary<string, string> ctx)
		{
			signal(side, entry, widened, ctx, true);
			if (!journalOn()) return;
			journalArm(name, entry, widened, ExitMode == EVw03Exit.BandTarget ? target : double.NaN, ctx);
			trace(ETraceLevel.Journal, ID + " ARM " + name + " side(" + side + ") entry(" + _Vw03Rules.Num(entry) + ") stop(" + _Vw03Rules.Num(structural) + ") widenedStop(" + _Vw03Rules.Num(widened) + ") target("
				+ (ExitMode == EVw03Exit.BandTarget ? _Vw03Rules.Num(target) : "trail") + ") qty(" + q + ") R$(" + _Vw03Rules.Num(q * Math.Abs(entry - widened) * bpv()) + ") floorTicks(" + m_floorTicks + ")");
		}

		private void sizeZero(int side, double entry, double widened)
		{
			logSkip("size-0", "side(" + side + ") market entry(" + _Vw03Rules.Num(entry) + ") widenedStop(" + _Vw03Rules.Num(widened) + ") risk$/ct(" + _Vw03Rules.Num(Math.Abs(entry - widened) * bpv()) + ") (see the SIZE line for the binding cap): attempt used");
		}

		private void signal(int side, double price, double stop, Dictionary<string, string> ctx, bool taken)
		{
			logSignal(ID, side, price, double.IsNaN(stop) ? price : stop, ctx, taken);
		}

		/// <summary>optionalCostFloor(1) (Ettienne 2026-12-20, all signals): a symbol with no cost row logs one startup Warning and gets no floor (0: the stop
		/// is not widened); a known floor is used; a symbol with a cost row but an unknown floor, or no profile, still goes through requireCostFloor
		/// (Error + throw unknown-field:cost). Resolved once per run (reset in resetRun, N6).</summary>
		private void ensureFloor()
		{
			if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }
		}

		private void logCfg()
		{
			m_cfgLogged = true;
			ensureFloor();   // the CFG line reports the floor
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") anchor(" + VwapAnchor + ") exitMode(" + ExitMode + ") bandSigma(" + _Vw03Rules.Num(BandSigmaLong) + "/" + _Vw03Rules.Num(BandSigmaShort)
				+ ") slopeAtr(" + _Vw03Rules.Num(SlopeAtrPerBarLong) + "/" + _Vw03Rules.Num(SlopeAtrPerBarShort) + ") slopeBars(" + SlopeBars + ") sigmaExpand(" + _Vw03Rules.Num(SigmaExpandPctLong) + "/" + _Vw03Rules.Num(SigmaExpandPctShort)
				+ ") stopSigma(" + _Vw03Rules.Num(StopSigmaLong) + "/" + _Vw03Rules.Num(StopSigmaShort) + ") targetSigma(" + _Vw03Rules.Num(TargetSigmaLong) + "/" + _Vw03Rules.Num(TargetSigmaShort) + ") floorTicks(" + m_floorTicks
				+ ") roll(" + RollDetection + ") signal(Data2 5-minute) session(flat-by 15:55 ET, cut-off " + NoEntryMinutesBeforeFlat + " min) newsExitMin(" + (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off")
				+ ") sizing(" + SizingMode + " risk " + _Vw03Rules.Num(RiskPct) + ") family(" + PortfolioFamily + ")");
		}

		private double minutesToNews()
		{
			if (NewsExitMinutes <= 0) return double.NaN;
			try { var e = EventCalendar; return e != null ? e.MinutesTo(EEventTier.T1) : double.NaN; } catch (Exception) { return double.NaN; }
		}

		/// <summary>Prog 7.6: 0 &lt; MinutesTo(T1) &lt; NewsExitMinutes + bar minutes blocks new entries (PS-25:1069-1074).</summary>
		private bool newsWindow()
		{
			if (NewsExitMinutes <= 0) return false;
			double m = minutesToNews();
			return !double.IsNaN(m) && m > 0 && m < NewsExitMinutes + barMinutes(1);
		}

		/// <summary>Bar minutes of a stream (private per strategy, as PS-25:1099): 1 for a non-minute or unreadable resolution.</summary>
		private int barMinutes(int ds)
		{
			try { Resolution r = BarsOfData(ds).Info.Resolution; if (r.Type == EResolution.Minute && r.Size > 0) return (int)r.Size; } catch (Exception) { }
			return 1;
		}
	}
}
#endif
