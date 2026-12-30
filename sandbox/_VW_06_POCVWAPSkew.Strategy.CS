// ## 1. Identity
// Catalogue ID: VW-06
// ID mapping: VW-06 -> _VW_06_POCVWAPSkew.Strategy.CS (class _VW_06_POCVWAPSkew).
// Name: VW-06 POC-VWAP skew pullback
// Header version: 2
// Rules version: specs/strategies/31-vw-06-poc-vwap-skew-pullback.md Rev 1.3 (locked 2026-12-27). Full-spec rebuild in place of the 2026-11-15 sandbox port.
// Study class: _VW_06_POCVWAPSkew
// File: sandbox/_VW_06_POCVWAPSkew.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/31-vw-06-poc-vwap-skew-pullback.md Rev 1.3 (catalogue VW-06, sections 2.1-2.3; programme overview rev 1.53 sections 3-8, 7.6a, 7.9).
// Taken from the source: the skew filter (developing Own RTH POC - RTH VWAP >= SkewSigmaLong x sigma, tested at the HL's confirmation bar, not latched), the
// 11:00 ET start (only 5-minute bars closing strictly after SkewStartHHMM), the pullback (the first confirmed 5-minute layer-0 pivot low labelled HL with price
// <= VWAP - PullbackSigmaLong x sigma, VWAP / sigma of the confirmation bar, the HL extreme inside the current RTH session), the buy-stop 1 tick above the
// confirming 5-minute bar valid EntryValidBarsLong five-minute bars, trigger-passed on the current Data1 close, the stop VWAP - StopSigmaLong x sigma widened to
// the cost floor, the target the developing POC frozen at the arm, flat by 15:55 ET; the short side is the mechanical mirror (downward skew, LH).
// Research assumption: none beyond the locked spec 31 section 14 decisions (all eight locked by Ettienne 2026-12-27).
// The port (Gate, ExitMode EGxPreset, hostGate / entryCutoff, sandboxBook / RestingEntry, RangeProfiles / RangeProfileAfter, the Data1 ring lbBar / requireRing,
// the chart-session CurrentVwap1 and IsRth() bars) is replaced by this rebuild; the file and class name are kept (spec 31 section 14 item 8).
//
// ## 3. Hypothesis
// Mechanism: when the developing POC sits above VWAP, the mode of business is above the mean: most volume accepted higher prices, so a dip below VWAP is cheap
// relative to where business is being done (catalogue VW-06; Levy P-profile; a hypothesis). Mirror for a POC below VWAP.
// Link: specs/strategies/31-vw-06-poc-vwap-skew-pullback.md section 1. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: every closed Data1 RTH value bar (ET close in (09:30, RTH value end]) feeds the local RTH VWAP accumulator and stores a snapshot (VWAP, sigma,
// developing POC) under its bar time. A new PRICEACTION commit on Data2 with a layer-0 pivot low labelled HL (short: pivot high labelled LH), confirmed on
// a 5-minute bar closing strictly after SkewStartHHMM ET and inside RTH, whose extreme is in the current RTH session, is judged with the snapshot of the
// confirmation bar: skew (dev POC - VWAP >= SkewSigmaLong x sigma) and pullback (pivot price <= VWAP - PullbackSigmaLong x sigma). The first pivot that
// passes both arms a buy-stop 1 tick above the confirming 5-minute bar (found by p.confirmTime among the last 13 closed Data2 bars), unless the Data1 close
// is already at or above the trigger (trigger-passed). Short: the mirror.
// Management: none from the host; no break-even, no adds, no time stop.
// Exit: GX stop VW06LS / VW06SS, target VW06LT / VW06ST (the developing POC at the arm), market exits VW06LX / VW06SX (flat by 15:55 ET, news exit when
// NewsExitMinutes > 0). The host sends no exit order of its own; exitPlan is called in the same CalcBar as the first stop Send.
//
// ## 5. Timing
// Signal evaluated: closed Data1 bars only. CalcBar returns unless Bars.Status is EBarState.Close. Intra-bar order (spec 31 section 4): (0) the day reset
// (accumulator, attempt, pending stop with exitDisarm while flat); (1) the RTH VWAP accumulator and the bar's snapshot; (2) GxMinutesToNews = minutesToNews()
// and exitBar; (3) the Data2 guard; (4) the fill check (armed && !GxArmed), the one new-5-minute-bar flag, the pending-stop cancels and resend; (5) the setup.
// Order sent: a stop entry (buy-stop / sell-stop), re-sent on every closed Data1 bar while pending.
// Can fill: from the bar after the first send until filled, cancelled (hl-broken, a gate) or expired. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: one attempt per trading day, both sides together. The attempt is used when the stop is first armed, or by a size-0, no-target, stop-beyond-entry,
// trigger-passed, side-off or gate skip at the arm. Pivots that fail the skew or pullback test (or warmup, no-profile, no-confirm-bar, hl-outside-rth) do not use it.
// Same session after a stop: no. A cancelled or expired stop does not give the attempt back.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; NQ as replication (catalogue VW-06). Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 5-minute. Data3 = 1-day (AdvDataStream).
// Data1: @ES 1-minute, 24h Globex template, dxFeed continuous unadjusted: the RTH VWAP accumulator, the developing Own RTH profile, GX. Tests use data through 2024-12-31 only.
// Data2: @ES 5-minute, same symbol and template: the PRICEACTION pivots (PriceActionConfig.dataStream = 2) and the closed 5-minute bars (HtfClosedBar). Required:
// starting PRICEACTION on a chart without Data2 throws at startup (requireDataStream); the IsExist(2) guard after exitBar logs a missing series and trades nothing.
// Further series: a 1-day series as Data3 for ThreeCap only (the research chart sets AdvDataStream = 3; the input default stays 0 = not set). M-DAILY is not used.
// Warmup: a warm PRICEACTION engine on Data2, a developing RTH profile with poc > 0 and an RTH VWAP sigma > 0 at the confirmation bar.
//
// ## 9. Entry and filters
// All of these must be true: a matching pivot (HL long / LH short) confirmed strictly after SkewStartHHMM ET on an RTH 5-minute bar of the current trading day,
// its extreme inside the current RTH session, the confirmation bar's snapshot warm (sigma > 0, developing POC > 0), the skew and the pullback at the confirmation
// bar, the confirming 5-minute bar found, the attempt unused, the Data1 close not already at or beyond the trigger, the Side input allows the side, not a
// roll-window day (IsRollWindow(day) || rollOn(1)), no EventBlackout, not inside the NewsExitMinutes window, the entry cut-off open, the target at least 1 tick
// beyond the planned entry, the stop at least 1 tick on the protective side of the planned entry and a sizer q of at least 1.
// Skip when: warmup, no-profile, no-skew, no-pullback, no-confirm-bar, hl-outside-rth, trigger-passed, no-target, stop-beyond-entry, hl-broken, expired,
// roll-window, news, event-blackout, side-off, size-0, attempt-used, entry-cutoff, plan-rejected (rate-limited Info lines through logSkip, each naming the condition).
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, entry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview section 7.8.1), or FixedContracts
// in the mechanics mode, on the arming bar and every pending bar.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips
// with a rate-limited size-0 line naming risk$, never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: VW06LE / VW06SE (stop, Contracts.UserSpecified with q in Send).
// Exit orders: GX only (prefix VW06): VW06LS / VW06SS stop, VW06LT1 / VW06ST1 (unused with SingleTarget), VW06LT / VW06ST target, VW06LX / VW06SX market exits,
// VW06LF / VW06SF protective stops. The host creates no exit orders.
// Fill assumption: a stop rests until filled, cancelled or expired. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: GxMinutesToNews = minutesToNews() and exitBar on every closed Data1 bar. No break-even, no partial, no trail, no adds.
//
// ## 13. Exits
// Hard stop: VWAP - StopSigmaLong x sigma (short: VWAP + StopSigmaShort x sigma) at the confirmation bar, frozen, widened to optionalCostFloor(1) ticks from the
// planned entry when shorter; GX EntryProvided. stop-beyond-entry when the stop is not at least 1 tick below (short: above) the planned entry.
// Target: the developing POC at the confirmation bar, frozen: GX SingleTarget, FinalTargetUnit Points, FinalTargetValue = |target - planned entry|; no-target
// skip when not at least 1 tick beyond the planned entry.
// Time exit: flat by 15:55 ET (GxConfig.SessionExit = FlatBy, FlatByHHMM = -1, early-close aware); TimeStopBars / TimeStopMinutes / MaxHoldDays 0. No overnight hold.
// Invalidation: before the fill, a 5-minute close beyond the pivot (hl-broken: long close < HL, short close > LH), expiry after EntryValidBars new 5-minute
// closes from the first send, a blocking gate or size-0 at a resend bar cancels the pending stop (exitDisarm when GxArmed, logged). No post-fill invalidation.
//
// ## 14. Regimes
// Suitable: RTH sessions whose developing POC has migrated away from VWAP by mid-session (P / b profiles) and then pull back through VWAP.
// Unsuitable: a stale morning skew (catalogue "fails when"), no-RTH days, roll-window days, tier-1 news windows.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "VW").
// Engines enabled: F-SESS (tradingDayKey, ToEastern, RthValueEndEt), F-DEV (RthProfile: DevelopingSource Own, OwnProfileWindow Rth), F-VWAP (local RTH
// accumulator; Vwap1Type Session on Data1 only in the ChartSession cell), M-PA (PriceActionConfig.enabled, dataStream 2), M-MTF (HtfClosedBar on Data2),
// M-EVENT (T1 -2/+10), M-INSTR (cost floor), embedded GX.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10 (no flatten). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; 5-minute bars and pivots are read only from closed Data2 bars (HtfClosedBar, PRICEACTION
// commits); the skew, pullback, stop and target use the snapshot of the confirmation bar, never the pivot's earlier extreme bar.
// Repaint: Not applicable (closed bars only; a pivot is used from its confirmation bar).
// Survivorship: Not applicable
// Rolls: no entry on a roll-window day (IsRollWindow(day) || rollOn(1)); the RTH VWAP and the developing RTH profile live inside one RTH session, so no level
// spans a splice; all state is cleared at the day reset. Continuous unadjusted data.
// Data quality: the RTH bars are tested on the ET close time ((09:30, RthValueEndEt]), never IsRth(), so the 09:30 bar is excluded. PRICEACTION keeps pivots
// across sessions, so the HL / LH label may be relative to an overnight or prior-session pivot (accepted, spec 31 G8); only the pivot's own extreme must be in RTH.
// Other: volume is max(1, Volume) per bar, so a zero-volume bar still counts once.
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core is fixed; the registered sweep is SkewSigmaLong / SkewSigmaShort {0.5, 1} (2 cells per side). VwapAnchor =
// ChartSession and the no-skew-filter arm are comparison cells, not sweep cells.
//
// Input: Side
// Purpose: direction filter (spec 31 section 4 step 7; locked section 14 item 7).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly blocks the short (LH) arm, ShortOnly the long (HL) arm; a blocked side logs side-off at the arm and uses the day's attempt.
// Interactions: the one attempt per day is shared by both sides, so a side-off skip ends the day.
// Fixed or research-tuned: fixed
//
// Input: VwapAnchor
// Purpose: the VWAP and sigma the skew, pullback and stop use (spec 31 section 3 F-VWAP; locked section 14 item 2).
// Default: RthLocal
// Units: enum EVw06VwapAnchor { RthLocal, ChartSession }
// Range: RthLocal, ChartSession
// Effect: RthLocal uses the local accumulator from the first bar with ET close after 09:30; ChartSession uses CurrentVwap1 / CurrentVwapSigma1 (Vwap1Type
// Session on Data1, which resets at 18:00 ET and includes the overnight session).
// Interactions: the snapshot of the confirmation bar is taken from the chosen source; the developing RTH profile is the same in both cells.
// Fixed or research-tuned: comparison cell (not a sweep axis)
//
// Input: SkewStartHHMM
// Purpose: the 11:00 ET start (spec 31 section 4 step 2; locked section 14 item 4).
// Default: 1100 (11:00 ET)
// Units: ET HHMM of the 5-minute bar close time
// Range: a valid HHMM with 0931 <= value <= 1530 (outside is invalid: an Error line and an ArgumentException in StartCalc)
// Effect: only pivots confirmed on 5-minute bars closing strictly after it are judged, so the first is the 11:05 bar by default.
// Interactions: the entry cut-off (NoEntryMinutesBeforeFlat) closes the window at the other end.
// Fixed or research-tuned: fixed (catalogue VW-06 "after 11:00")
//
// Input: SkewSigmaLong
// Purpose: the minimum upward skew, developing POC - VWAP, in sigma (spec 31 section 4 step 3; locked section 14 item 3).
// Default: 0.5
// Units: multiple of the VWAP sigma (not a percentage)
// Range: greater than 0 (0 or less is invalid: an Error line and an ArgumentException in StartCalc); sweep {0.5, 1}
// Effect: a long HL qualifies only when dev POC - VWAP >= SkewSigmaLong x sigma at its confirmation bar (inclusive, not latched); else no-skew.
// Interactions: VwapAnchor picks the VWAP / sigma; PullbackSigmaLong is tested after it.
// Fixed or research-tuned: research-tuned (sweep axis {0.5, 1})
//
// Input: SkewSigmaShort
// Purpose: the minimum downward skew, VWAP - developing POC, in sigma (spec 31 section 5a).
// Default: 0.5
// Units: multiple of the VWAP sigma (not a percentage)
// Range: greater than 0 (0 or less is invalid: an Error line and an ArgumentException in StartCalc); sweep {0.5, 1}
// Effect: a short LH qualifies only when VWAP - dev POC >= SkewSigmaShort x sigma at its confirmation bar (inclusive, not latched); else no-skew.
// Interactions: VwapAnchor picks the VWAP / sigma; PullbackSigmaShort is tested after it.
// Fixed or research-tuned: research-tuned (sweep axis {0.5, 1})
//
// Input: PullbackSigmaLong
// Purpose: how far below VWAP the HL must be (spec 31 section 4 step 3; locked section 14 item 5).
// Default: 0.25
// Units: multiple of the VWAP sigma (not a percentage)
// Range: 0 or more (negative is invalid: an Error line and an ArgumentException in StartCalc)
// Effect: the HL price must be <= VWAP - PullbackSigmaLong x sigma of the confirmation bar (inclusive); else no-pullback and a later HL may still qualify.
// Interactions: tested after the skew; neither failure uses the attempt.
// Fixed or research-tuned: fixed (catalogue VW-06)
//
// Input: PullbackSigmaShort
// Purpose: how far above VWAP the LH must be (spec 31 section 5a).
// Default: 0.25
// Units: multiple of the VWAP sigma (not a percentage)
// Range: 0 or more (negative is invalid: an Error line and an ArgumentException in StartCalc)
// Effect: the LH price must be >= VWAP + PullbackSigmaShort x sigma of the confirmation bar (inclusive); else no-pullback.
// Interactions: tested after the skew; neither failure uses the attempt.
// Fixed or research-tuned: fixed (catalogue VW-06)
//
// Input: StopSigmaLong
// Purpose: the long stop distance below VWAP (spec 31 section 5).
// Default: 1.5
// Units: multiple of the VWAP sigma (not a percentage)
// Range: greater than 0 (0 or less is invalid: an Error line and an ArgumentException in StartCalc)
// Effect: the structural stop is VWAP - StopSigmaLong x sigma at the confirmation bar, frozen, widened to the cost floor; stop-beyond-entry when not at least 1 tick below the entry.
// Interactions: the stop distance drives the sizer's qR.
// Fixed or research-tuned: fixed (catalogue VW-06)
//
// Input: StopSigmaShort
// Purpose: the short stop distance above VWAP (spec 31 section 5a).
// Default: 1.5
// Units: multiple of the VWAP sigma (not a percentage)
// Range: greater than 0 (0 or less is invalid: an Error line and an ArgumentException in StartCalc)
// Effect: the structural stop is VWAP + StopSigmaShort x sigma at the confirmation bar, frozen, widened to the cost floor; stop-beyond-entry when not at least 1 tick above the entry.
// Interactions: the stop distance drives the sizer's qR.
// Fixed or research-tuned: fixed (catalogue VW-06)
//
// Input: EntryValidBarsLong
// Purpose: the life of the pending buy-stop (spec 31 section 4 step 4; locked section 14 item 6).
// Default: 2
// Units: new closed 5-minute bars after the first send
// Range: 1 to 12 (outside is invalid: an Error line and an ArgumentException in StartCalc)
// Effect: the pending stop is cancelled (expired) on the Data1 bar where the EntryValidBarsLong-th new 5-minute close after the first send arrives.
// Interactions: hl-broken, the gates and size-0 also cancel it.
// Fixed or research-tuned: fixed
//
// Input: EntryValidBarsShort
// Purpose: the life of the pending sell-stop (spec 31 section 5a).
// Default: 2
// Units: new closed 5-minute bars after the first send
// Range: 1 to 12 (outside is invalid: an Error line and an ArgumentException in StartCalc)
// Effect: the pending stop is cancelled (expired) on the Data1 bar where the EntryValidBarsShort-th new 5-minute close after the first send arrives.
// Interactions: hl-broken, the gates and size-0 also cancel it.
// Fixed or research-tuned: fixed
//
// Input: NewsExitMinutes
// Purpose: the pre-release exit and entry block (programme overview section 7.6).
// Default: 0 (off)
// Units: minutes before a tier-1 release
// Range: 0 to 120 (outside is invalid: an Error line and an ArgumentException in StartCalc)
// Effect: GX exits an open trade within NewsExitMinutes of a tier-1 release; no stop is armed or re-sent inside that window (news skip).
// Interactions: the event calendar (enabled in Create); EventBlackout -2/+10 blocks entries independently.
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: entry cut-off before the flat-by (catalogue 2.1 "no new entries after 15:30").
// Default: 25 minutes
// Units: minutes
// Range: 0 or more (0 = off; a negative value is invalid: an Error line and an ArgumentException in StartCalc)
// Effect: no entry order is sent when its fill bar would end within this many minutes of the date-aware flat-by cutoff; at or after it the arm skips and a pending stop is cancelled (entry-cutoff).
// Interactions: GxConfig.FlatByHHMM -1 (15:55 ET, early-close aware); SkewStartHHMM opens the window.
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
// catalogue-default: judge this file by its catalogue kill (the skew filter adds < 0.05 R over the same entry without it; K-FL on VWAP), catalogue section 2.3. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/Vw06Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified.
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
// journalArm name: VW06LE / VW06SE.
// logSignal tag: VW-06
// Skip / flatten lines: VW-06 CFG / PIVOT (Verbose) / SIGNAL / ARM / EXIT, and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the CFG / SIGNAL and skip lines; Verbose for PIVOT). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together,
// also rename the internal _Vw06Rules, _Vw06RthVwap, _Vw06Day, _Vw06Snap and EVw06PivotLabel.
// The pure rules (_Vw06Rules, _Vw06RthVwap, _Vw06Day) compile off-MC under VW06_OFFMC for tests/Vw06Tests; the strategy class is behind #if !VW06_OFFMC.
// No sandbox file derives from this class.
// IOG is disabled.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>VW-06 pivot label, mapped from EPivotLabel by the strategy (keeps the rules MultiCharts-free).</summary>
	internal enum EVw06PivotLabel { HL, LH, Other }

	/// <summary>One closed Data1 RTH bar's snapshot (spec 31 section 3 sample alignment): the VWAP and sigma of the chosen anchor and the developing POC.</summary>
	internal struct _Vw06Snap
	{
		public double Vwap, Sigma, DevPoc;
		public _Vw06Snap(double vwap, double sigma, double devPoc) { Vwap = vwap; Sigma = sigma; DevPoc = devPoc; }
	}

	/// <summary>VW-06 rules that do not touch MultiCharts (spec 31 sections 3, 4, 5, 5a, 8). tests/Vw06Tests compiles this file with VW06_OFFMC.</summary>
	internal static class _Vw06Rules
	{
		/// <summary>The RTH open (09:30 ET): RTH value bars have ET close strictly after it (Batch 6 B1 lesson).</summary>
		public static readonly TimeSpan RthOpenEt = new TimeSpan(9, 30, 0);
		public const int MinValidBars = 1, MaxValidBars = 12, MinSkewStart = 931, MaxSkewStart = 1530, ConfirmSearchBars = 12;

		/// <summary>Section 2 / 3: an RTH value bar has ET close in (09:30, rthValueEnd] (rthValueEnd is the early close on a short day). Never IsRth().</summary>
		public static bool RthValueBar(TimeSpan closeEt, TimeSpan rthValueEnd) { return closeEt > RthOpenEt && closeEt <= rthValueEnd; }

		/// <summary>Section 4 step 2 (locked item 4): the pivot's confirmation bar closes strictly after SkewStartHHMM and inside RTH.</summary>
		public static bool InWindow(TimeSpan confirmEt, int skewStartHhmm, TimeSpan rthValueEnd) { return confirmEt > Hhmm(skewStartHhmm) && confirmEt <= rthValueEnd; }

		/// <summary>Section 4 step 3 / 5a: +1 for a pivot low labelled HL, -1 for a pivot high labelled LH, else 0.</summary>
		public static int PivotSide(bool isHigh, EVw06PivotLabel label)
		{
			if (!isHigh && label == EVw06PivotLabel.HL) return +1;
			if (isHigh && label == EVw06PivotLabel.LH) return -1;
			return 0;
		}

		/// <summary>The skew in sigma: (dev POC - VWAP) / sigma for a long, (VWAP - dev POC) / sigma for a short; NaN when sigma is not &gt; 0.</summary>
		public static double SkewSigmas(int side, double devPoc, double vwap, double sigma)
		{
			if (!(sigma > 0) || double.IsNaN(devPoc) || double.IsNaN(vwap)) return double.NaN;
			return (side > 0 ? devPoc - vwap : vwap - devPoc) / sigma;
		}

		/// <summary>Section 4 step 3 / 5a (locked item 3): dev POC - VWAP &gt;= mult x sigma (short: VWAP - dev POC &gt;= mult x sigma), inclusive.</summary>
		public static bool SkewOk(int side, double devPoc, double vwap, double sigma, double mult)
		{
			if (!(sigma > 0) || double.IsNaN(devPoc) || double.IsNaN(vwap)) return false;
			return side > 0 ? devPoc - vwap >= mult * sigma : vwap - devPoc >= mult * sigma;
		}

		/// <summary>Section 4 step 3 / 5a (locked item 5): pivot price &lt;= VWAP - mult x sigma (short: &gt;= VWAP + mult x sigma), inclusive.</summary>
		public static bool PullbackOk(int side, double price, double vwap, double sigma, double mult)
		{
			if (!(sigma > 0) || double.IsNaN(price) || double.IsNaN(vwap)) return false;
			return side > 0 ? price <= vwap - mult * sigma : price >= vwap + mult * sigma;
		}

		/// <summary>Section 4 step 3 (G8): the pivot's own extreme is in the current RTH session (same trading day, RTH value bar).</summary>
		public static bool ExtremeInRth(bool sameDay, TimeSpan extremeEt, TimeSpan rthValueEnd) { return sameDay && RthValueBar(extremeEt, rthValueEnd); }

		/// <summary>Section 4 step 4: the confirming 5-minute bar is the closed Data2 bar whose time equals confirmTime, searched k = 0..maxK; -1 when none.
		/// timeAt returns null when bar k cannot be read.</summary>
		public static int FindConfirmBar(Func<int, DateTime?> timeAt, DateTime confirmTime, int maxK)
		{
			for (int k = 0; k <= maxK; k++)
			{
				DateTime? t = timeAt(k);
				if (!t.HasValue) return -1;
				if (t.Value == confirmTime) return k;
				if (t.Value < confirmTime) return -1;   // closed bars only go back in time
			}
			return -1;
		}

		/// <summary>Section 4 step 4 / 5a: buy-stop 1 tick above the confirming 5-minute bar's high (short: sell-stop 1 tick below its low).</summary>
		public static double Trigger(int side, double high, double low, double tick) { return side > 0 ? high + tick : low - tick; }

		/// <summary>Section 4 step 4 (locked item 6): the current Data1 close at or beyond the trigger (long at or above, short at or below): trigger-passed.</summary>
		public static bool TriggerPassed(int side, double close, double trigger) { return side > 0 ? close >= trigger : close <= trigger; }

		/// <summary>Section 5 / 5a: the structural stop VWAP - mult x sigma (short: VWAP + mult x sigma).</summary>
		public static double SigmaStop(int side, double vwap, double sigma, double mult) { return side > 0 ? vwap - mult * sigma : vwap + mult * sigma; }

		/// <summary>The cost floor: the stop at least floorDist from the planned entry (long min, short max); 0 leaves the stop unchanged.</summary>
		public static double Widen(int side, double entry, double stop, double floorDist)
		{
			if (!(floorDist > 0)) return stop;
			return side > 0 ? Math.Min(stop, entry - floorDist) : Math.Max(stop, entry + floorDist);
		}

		/// <summary>Section 5: the stop at least 1 tick below the planned entry (short: above), else stop-beyond-entry.</summary>
		public static bool StopOk(int side, double entry, double stop, double tick)
		{
			if (double.IsNaN(entry) || double.IsNaN(stop)) return false;
			double eps = tick * 1e-6;
			return side > 0 ? stop <= entry - tick + eps : stop >= entry + tick - eps;
		}

		/// <summary>Section 5 (no target behind entry): the target at least 1 tick beyond the planned entry (short: below), else no-target.</summary>
		public static bool TargetOk(int side, double target, double entry, double tick)
		{
			if (double.IsNaN(target) || double.IsNaN(entry) || !(target > 0)) return false;
			double eps = tick * 1e-6;
			return side > 0 ? target >= entry + tick - eps : target <= entry - tick + eps;
		}

		/// <summary>Section 5 pending lifecycle: a 5-minute close below the HL (short: above the LH) cancels the stop (hl-broken).</summary>
		public static bool HlBroken(int side, double close5, double pivot) { return side > 0 ? close5 < pivot : close5 > pivot; }

		/// <summary>Section 5: the stop expires once validBars new 5-minute closes have arrived after the first send.</summary>
		public static bool Expired(int barsSinceSend, int validBars) { return barsSinceSend >= validBars; }

		/// <summary>Side input as booleans: LongOnly blocks the short side, ShortOnly the long side.</summary>
		public static bool SideOff(int side, bool longAllowed, bool shortAllowed) { return side > 0 ? !longAllowed : side < 0 && !shortAllowed; }

		public static TimeSpan Hhmm(int hhmm) { return new TimeSpan(hhmm / 100, hhmm % 100, 0); }
		public static bool ValidHhmm(int hhmm) { return hhmm >= 0 && hhmm <= 2359 && hhmm % 100 < 60; }

		/// <summary>Section 9: culture-invariant ET HH:mm.</summary>
		public static string Clock(TimeSpan t) { return t.ToString(@"hh\:mm", CultureInfo.InvariantCulture); }

		/// <summary>StartCalc validation of the strategy inputs (spec 31 section 8.1 ranges). Empty when every input is valid.</summary>
		public static List<string> InputProblems(int skewStart, double skewLong, double skewShort, double pullLong, double pullShort, double stopLong, double stopShort,
			int validLong, int validShort, int newsExitMinutes, int noEntryMinutes)
		{
			var bad = new List<string>();
			if (!ValidHhmm(skewStart) || skewStart < MinSkewStart || skewStart > MaxSkewStart) bad.Add("SkewStartHHMM(" + skewStart + ") must be a valid HHMM in [0931, 1530]");
			if (double.IsNaN(skewLong) || !(skewLong > 0)) bad.Add("SkewSigmaLong(" + Num(skewLong) + ") must be > 0");
			if (double.IsNaN(skewShort) || !(skewShort > 0)) bad.Add("SkewSigmaShort(" + Num(skewShort) + ") must be > 0");
			if (double.IsNaN(pullLong) || pullLong < 0) bad.Add("PullbackSigmaLong(" + Num(pullLong) + ") must be >= 0");
			if (double.IsNaN(pullShort) || pullShort < 0) bad.Add("PullbackSigmaShort(" + Num(pullShort) + ") must be >= 0");
			if (double.IsNaN(stopLong) || !(stopLong > 0)) bad.Add("StopSigmaLong(" + Num(stopLong) + ") must be > 0");
			if (double.IsNaN(stopShort) || !(stopShort > 0)) bad.Add("StopSigmaShort(" + Num(stopShort) + ") must be > 0");
			if (validLong < MinValidBars || validLong > MaxValidBars) bad.Add("EntryValidBarsLong(" + validLong + ") must be 1 to 12");
			if (validShort < MinValidBars || validShort > MaxValidBars) bad.Add("EntryValidBarsShort(" + validShort + ") must be 1 to 12");
			if (newsExitMinutes < 0 || newsExitMinutes > 120) bad.Add("NewsExitMinutes(" + newsExitMinutes + ") must be 0 to 120");
			if (noEntryMinutes < 0) bad.Add("NoEntryMinutesBeforeFlat(" + noEntryMinutes + ") must be >= 0");
			return bad;
		}

		public static string Num(double v)
		{
			if (double.IsNaN(v)) return "NaN";
			if (double.IsInfinity(v)) return v > 0 ? "+inf" : "-inf";
			return Math.Round(v, 6).ToString("0.######", CultureInfo.InvariantCulture);
		}
	}

	/// <summary>The local RTH VWAP accumulator (spec 31 section 3 F-VWAP, as VW-03): sums of p x v, p^2 x v and v over RTH value bars, p = (H + L + C) / 3,
	/// v = max(1, Volume); VWAP = sum pv / sum v, sigma = sqrt(max(0, sum p^2 v / sum v - VWAP^2)) (_VpVwapEngine formula).</summary>
	internal sealed class _Vw06RthVwap
	{
		private double m_sv, m_spv, m_sp2v;
		public int Count { get; private set; }
		public void Reset() { m_sv = m_spv = m_sp2v = 0; Count = 0; }
		public void Add(double high, double low, double close, double volume)
		{
			double p = (high + low + close) / 3.0;
			double v = double.IsNaN(volume) || double.IsInfinity(volume) ? 1.0 : Math.Max(1.0, volume);
			m_sv += v; m_spv += p * v; m_sp2v += p * p * v; Count++;
		}
		public double Vwap { get { return m_sv > 0 ? m_spv / m_sv : double.NaN; } }
		public double Sigma
		{
			get
			{
				if (!(m_sv > 0)) return double.NaN;
				double m = m_spv / m_sv;
				return Math.Sqrt(Math.Max(0.0, m_sp2v / m_sv - m * m));
			}
		}
	}

	/// <summary>The day's VW-06 state (spec 31 section 4 steps 1, 3-6, section 5 pending lifecycle): the per-bar snapshots for sample alignment, the one
	/// attempt shared by both sides, and the armed pivot, trigger, stop, target and the pending stop's life.</summary>
	internal sealed class _Vw06Day
	{
		private readonly Dictionary<DateTime, _Vw06Snap> m_snaps = new Dictionary<DateTime, _Vw06Snap>();
		public DateTime Day { get; private set; }
		/// <summary>The day's attempt is used (armed, or a skip at the arm).</summary>
		public bool Used { get; private set; }
		public bool Pending { get; private set; }
		public int Side { get; private set; }
		public double Pivot { get; private set; }
		public DateTime ConfirmTime { get; private set; }
		public double Trigger { get; private set; }
		public double Stop { get; private set; }
		public double Target { get; private set; }
		public double Skew { get; private set; }
		public int BarsSinceSend { get; private set; }
		public int SnapCount { get { return m_snaps.Count; } }

		public _Vw06Day() { Reset(); }

		public void Reset()
		{
			Day = DateTime.MinValue; ConfirmTime = DateTime.MinValue;
			Used = Pending = false; Side = 0; BarsSinceSend = 0;
			Pivot = Trigger = Stop = Target = Skew = double.NaN;
			m_snaps.Clear();
		}

		/// <summary>Section 4 step 1: a new trading day starts a fresh state (snapshots, attempt, pending stop); true when the day changed.</summary>
		public bool Roll(DateTime day)
		{
			if (day == Day) return false;
			Reset(); Day = day;
			return true;
		}

		/// <summary>Section 3 sample alignment: stores the snapshot under the Data1 bar time.</summary>
		public void Snap(DateTime barTime, _Vw06Snap s) { m_snaps[barTime] = s; }
		/// <summary>The snapshot of the Data1 bar whose time equals t (the Data2 confirmation bar's close time).</summary>
		public bool TryGetSnap(DateTime t, out _Vw06Snap s) { return m_snaps.TryGetValue(t, out s); }

		/// <summary>Locks the armed setup's levels (side, pivot, confirmation, trigger, structural stop, target, skew) before the gates run.</summary>
		public void Plan(int side, double pivot, DateTime confirmTime, double trigger, double stop, double target, double skew)
		{
			Side = side; Pivot = pivot; ConfirmTime = confirmTime; Trigger = trigger; Stop = stop; Target = target; Skew = skew;
		}

		/// <summary>Arms the stop entry: the attempt is used here; the entry life counts from this first send.</summary>
		public void Arm() { Used = true; Pending = true; BarsSinceSend = 0; }
		/// <summary>Uses the attempt without a resting stop (trigger-passed, side-off, a gate, no-target, stop-beyond-entry, size-0 or a rejected plan at the arm).</summary>
		public void Spend() { Used = true; Pending = false; }
		/// <summary>Cancels the pending stop (hl-broken, expiry, a gate, size-0, the fill-bar stop-out, the day reset). The attempt stays used.</summary>
		public void Cancel() { Pending = false; Used = true; }
		/// <summary>The pending stop filled.</summary>
		public void Filled() { Pending = false; Used = true; }
		/// <summary>A new closed 5-minute bar while the stop is pending (after the first send).</summary>
		public void FiveMinuteClose() { if (Pending) BarsSinceSend++; }
	}
}

#if !VW06_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _VW_06_POCVWAPSkew : _VolumeProfileFuturesBase
	{
		// Spec 31 section 8.1: typed nested enums.
		public enum ESide { Both, LongOnly, ShortOnly }               // default Both (locked mirror, section 14 item 7)
		public enum EVw06VwapAnchor { RthLocal, ChartSession }        // default RthLocal (locked section 14 item 2); ChartSession is a comparison cell

		private const string ID = "VW-06";
		private const string RulesVersion = "spec31-rev1.3";
		private const int SignalDs = 2;                               // Data2 = 5-minute: pivots and closed 5-minute bars

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public ESide Side { get; set; }
		[Input] public EVw06VwapAnchor VwapAnchor { get; set; }
		[Input] public int SkewStartHHMM { get; set; }
		[Input] public double SkewSigmaLong { get; set; }
		[Input] public double SkewSigmaShort { get; set; }
		[Input] public double PullbackSigmaLong { get; set; }
		[Input] public double PullbackSigmaShort { get; set; }
		[Input] public double StopSigmaLong { get; set; }
		[Input] public double StopSigmaShort { get; set; }
		[Input] public int EntryValidBarsLong { get; set; }
		[Input] public int EntryValidBarsShort { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		public _VW_06_POCVWAPSkew(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Side = ESide.Both; VwapAnchor = EVw06VwapAnchor.RthLocal;
			SkewStartHHMM = 1100;
			SkewSigmaLong = 0.5; SkewSigmaShort = 0.5;
			PullbackSigmaLong = 0.25; PullbackSigmaShort = 0.25;
			StopSigmaLong = 1.5; StopSigmaShort = 1.5;
			EntryValidBarsLong = 2; EntryValidBarsShort = 2;
			NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "VW"; } }

		private IOrderPriced m_leStp, m_seStp;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_cfgLogged, m_floorResolved;
		private int m_floorTicks;
		private readonly _Vw06Day m_day = new _Vw06Day();
		private readonly _Vw06RthVwap m_vwap = new _Vw06RthVwap();
		private DateTime m_paSeen = DateTime.MinValue;

		// The last closed 5-minute Data2 bar (section 4 intra-bar step 4: one new-bar flag per Data1 bar).
		private DateTime m_t5 = DateTime.MinValue;
		private double m_h5 = double.NaN, m_l5 = double.NaN, m_c5 = double.NaN;

		// Pending stop entry (spec 31 section 5).
		private bool m_armed;
		private int m_restQty;
		private double m_pWidened = double.NaN, m_sigHigh = double.NaN, m_sigLow = double.NaN;

		// Trade state.
		private bool m_inTrade;
		private int m_side, m_tradeQty;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR;

		protected override void Create()
		{
			base.Create();
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   // F-DEV: RthProfile() is the developing Own RTH profile (locked item 1)
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			NeedsDaily = false;                                                                     // M-DAILY not used: Data3 serves only ThreeCap (AdvDataStream = 3)
			PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;                     // M-PA: 5-minute pivots on Data2 (PS-07:576-577)
			GxOrderPrefix = "VW06"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650)
			m_leStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "VW06LE", EOrderAction.Buy));
			m_seStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "VW06SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;   // PS-07:588: re-applied after sizerNeeds, before base.StartCalc (requireDataStream throws without Data2)
			NeedsDaily = false;
			// Spec 31 section 3 F-VWAP: Vwap1Type / Vwap1DataStream are [Input]s on the base; the chart-session slot runs only in the ChartSession comparison cell.
			if (VwapAnchor == EVw06VwapAnchor.ChartSession) { Vwap1Type = EVwapType.Session; Vwap1DataStream = 1; }
			else Vwap1Type = EVwapType.Disabled;
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   /* Analyst MC17 (A2-13): DevelopingSource is an [Input]; the chart's saved value replaces the Create() value, so re-apply it */ DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _Vw06Rules.InputProblems(SkewStartHHMM, SkewSigmaLong, SkewSigmaShort, PullbackSigmaLong, PullbackSigmaShort, StopSigmaLong, StopSigmaShort,
				EntryValidBarsLong, EntryValidBarsShort, NewsExitMinutes, NoEntryMinutesBeforeFlat);
			if (bad.Count > 0)
			{
				string msg = ID + " _VW_06_POCVWAPSkew invalid inputs: " + string.Join("; ", bad.ToArray());
				trace(ETraceLevel.Error, msg);
				throw new ArgumentException(msg);   // spec 31 section 8.1: an invalid SkewStartHHMM (and any other invalid input) stops the run at StartCalc
			}
		}

		private void resetRun()
		{
			m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false;
			m_day.Reset(); m_vwap.Reset(); m_paSeen = DateTime.MinValue;
			m_t5 = DateTime.MinValue; m_h5 = m_l5 = m_c5 = double.NaN;
			m_armed = false; m_restQty = 0; m_pWidened = double.NaN; m_sigHigh = m_sigLow = double.NaN;
			resetTrade();
		}

		private void resetTrade()
		{
			m_inTrade = false; m_side = 0; m_tradeQty = 0;
			m_fill = 0; m_mfe = 0; m_mae = 0; m_oneR = 0;
		}

		// Coder 2026-11-22 (Analyst native retest of #152: entries filled after the flat-by cutoff): no entry order is sent on or after
		// the cutoff bar (session end minus 5 minutes, early-close aware) until 18:00 ET; an order sent on that bar would fill after the cutoff.
		// Coder 2026-11-22 (owner 22:50 CT): catalogue 2.1 "no new entries after 15:30" as the NoEntryMinutesBeforeFlat input (default 25; 0 = off).
		private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }   // #146 date-aware cutoff

		/// <summary>Spec 31 section 4 intra-bar order: (0) the day reset; (1) the RTH VWAP accumulator and the bar's snapshot; (2) GxMinutesToNews and exitBar;
		/// (3) the Data2 guard; (4) the fill check, the one new-5-minute-bar flag, the pending-stop cancels and resend; (5) the setup and the arm.</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();
			DateTime et = ToEastern(Bars.Time[0]);
			TimeSpan closeEt = et.TimeOfDay;
			DateTime day = tradingDayKey(Bars.Time[0]);
			if (m_day.Day != day) newDay(day);                                   // (0) before exitBar and the resend
			TimeSpan rthEnd = RthValueEndEt(day);
			if (_Vw06Rules.RthValueBar(closeEt, rthEnd)) accumulate(closeEt);   // (1) RTH by ET close time, never IsRth()
			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos);
			if (pos != 0) track();
			GxMinutesToNews = minutesToNews();                                   // (2)
			exitBar();
			if (pos != 0) { afterExitBar(); return; }
			if (m_inTrade) onFlat();
			if (!IsExist(2)) { logMissingData("Data2"); return; }                // (3) after exitBar (spec 31 section 2)
			// (4) Spec 31 section 5: while flat, armed && !GxArmed = the resting stop filled and was stopped out on the same bar: the attempt is used, nothing re-arms.
			if (m_armed && !GxArmed) { m_armed = false; m_restQty = 0; m_day.Cancel(); fillBarStop(); }
			bool new5 = readData2();
			if (m_day.Pending) pendingBar(day, closeEt, new5);
			setupBar(day, rthEnd);                                               // (5)
		}

		/// <summary>Section 4 step 1: a new trading day clears the accumulator, the snapshots, the attempt and any pending stop (exitDisarm while flat).</summary>
		private void newDay(DateTime day)
		{
			if (m_armed && GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
			m_armed = false; m_restQty = 0; m_pWidened = double.NaN; m_sigHigh = m_sigLow = double.NaN;
			m_day.Roll(day);
			m_vwap.Reset();
		}

		/// <summary>Section 3 F-VWAP / sample alignment: an RTH value bar feeds the local accumulator; bars after SkewStartHHMM store a snapshot (VWAP, sigma of
		/// the chosen anchor, developing Own RTH POC) under this Data1 bar time, read back by the Data2 confirmation bar's close time.</summary>
		private void accumulate(TimeSpan closeEt)
		{
			m_vwap.Add(Bars.High[0], Bars.Low[0], Bars.Close[0], Bars.Volume[0]);
			if (closeEt <= _Vw06Rules.Hhmm(SkewStartHHMM)) return;
			double vwap, sigma;
			if (VwapAnchor == EVw06VwapAnchor.ChartSession) { vwap = CurrentVwap1; sigma = CurrentVwapSigma1; }   // comparison cell only
			else { vwap = m_vwap.Vwap; sigma = m_vwap.Sigma; }
			VpExtra dev = null;
			try { dev = RthProfile(); } catch (Exception) { dev = null; }
			m_day.Snap(Bars.Time[0], new _Vw06Snap(vwap, sigma, dev != null && dev.poc > 0 ? dev.poc : double.NaN));
		}

		/// <summary>Section 4 step 4: a new closed 5-minute Data2 bar (M-MTF closed-bar rule through HtfClosedBar), read once per Data1 bar.</summary>
		private bool readData2()
		{
			DateTime t; double o, h, l, c, v;
			try { HtfClosedBar(SignalDs, 0, out t, out o, out h, out l, out c, out v); } catch (Exception) { return false; }
			if (t == m_t5) return false;
			m_t5 = t; m_h5 = h; m_l5 = l; m_c5 = c;
			return true;
		}

		// ---- the pending stop (spec 31 section 5) ----

		/// <summary>A closed Data1 bar while the stop is pending (fill check done): hl-broken on a new 5-minute close beyond the pivot, expiry after EntryValidBars
		/// new 5-minute closes from the first send, the side and gates, then proposeSize and the resend (exitPlan again whenever q != m_restQty || !GxArmed).</summary>
		private void pendingBar(DateTime day, TimeSpan closeEt, bool new5)
		{
			int side = m_day.Side, valid = side > 0 ? EntryValidBarsLong : EntryValidBarsShort;
			if (new5 && tradingDayKey(m_t5) == day)
			{
				m_day.FiveMinuteClose();
				if (_Vw06Rules.HlBroken(side, m_c5, m_day.Pivot))
				{
					cancelPending("hl-broken", "side(" + side + ") 5-minute close(" + _Vw06Rules.Num(m_c5) + ") at " + _Vw06Rules.Clock(ToEastern(m_t5).TimeOfDay) + " ET " + (side > 0 ? "below the HL(" : "above the LH(") + _Vw06Rules.Num(m_day.Pivot) + "): pending stop cancelled, attempt used");
					return;
				}
			}
			if (_Vw06Rules.Expired(m_day.BarsSinceSend, valid)) { cancelPending("expired", "side(" + side + ") stop(" + _Vw06Rules.Num(m_day.Trigger) + ") not filled within EntryValidBars(" + valid + ") 5-minute closes of the first send (bar " + _Vw06Rules.Clock(closeEt) + " ET): pending stop cancelled"); return; }
			if (sideOff(side)) { cancelPending("side-off", "side(" + side + ") blocked by Side(" + Side + "): pending stop cancelled"); return; }
			string g = gateKey(day);
			if (g != null) { cancelPending(g, "side(" + side + ") " + gateDetail(g, day) + ": pending stop cancelled, attempt used"); return; }
			int q = proposeSize(side, m_day.Trigger, m_day.Stop, m_pWidened);
			if (q < 1) { cancelPending("size-0", "side(" + side + ") pending stop(" + _Vw06Rules.Num(m_day.Trigger) + ") risk$/ct(" + _Vw06Rules.Num(Math.Abs(m_day.Trigger - m_pWidened) * bpv()) + ") sizer q 0 (see the SIZE line for the binding cap): stop cancelled, attempt used"); return; }
			sendStop(q);
		}

		/// <summary>exitPlan when the quantity changed or GX is not armed, then the stop Send through the entry cut-off.</summary>
		private bool sendStop(int q)
		{
			int side = m_day.Side;
			string name = side > 0 ? "VW06LE" : "VW06SE";
			double trigger = m_day.Trigger;
			if (q != m_restQty || !GxArmed)
			{
				configureGx(trigger, m_day.Target);
				double gxStop = exitPlan(side > 0, trigger, m_day.Stop, q, market(m_day.Stop), name);
				if (double.IsNaN(gxStop)) { cancelPending("plan-rejected", "side(" + side + ") GX exitPlan rejected the plan"); return false; }
				m_pWidened = gxStop; m_restQty = q;
			}
			m_armed = true;
			if (side > 0) (entryOpen() ? m_leStp : null)?.Send(trigger, q);
			else (entryOpen() ? m_seStp : null)?.Send(trigger, q);
			return true;
		}

		/// <summary>Cancels the resting stop (not re-sent from this bar), disarms GX and logs the reason. The attempt stays used.</summary>
		private void cancelPending(string key, string detail)
		{
			m_day.Cancel();
			m_armed = false; m_restQty = 0;
			if (GxArmed) exitDisarm();
			logSkip(key, detail);
		}

		// ---- the setup (spec 31 section 4 steps 2-6, section 5a) ----

		/// <summary>Flat, Data2 present: the PRICEACTION commit is consumed once per Data2 bar; each new layer-0 HL (long) or LH (short) is offered.</summary>
		private void setupBar(DateTime day, TimeSpan rthEnd)
		{
			_PriceActionEngine pa = null;
			try { pa = PriceActionEngine; } catch (Exception) { }
			if (pa == null || !pa.IsWarm || pa.LastBarTime == m_paSeen) return;
			m_paSeen = pa.LastBarTime;
			if (pa.NewPivotLow) offerPivot(pa.LastLow(0), day, rthEnd);
			if (pa.NewPivotHigh) offerPivot(pa.LastHigh(0), day, rthEnd);
		}

		private static EVw06PivotLabel labelOf(_Pivot pv) { return pv.label == EPivotLabel.HL ? EVw06PivotLabel.HL : pv.label == EPivotLabel.LH ? EVw06PivotLabel.LH : EVw06PivotLabel.Other; }

		/// <summary>Section 4 steps 2-4 / 5a: the window, the attempt, the RTH extreme, the confirmation bar's snapshot (warmup, no-profile), the skew, the pullback,
		/// the confirming 5-minute bar by p.confirmTime, then the arm. Failures before the arm do not use the attempt.</summary>
		private void offerPivot(_Pivot pv, DateTime day, TimeSpan rthEnd)
		{
			if (pv == null) return;
			int side = _Vw06Rules.PivotSide(pv.isHigh, labelOf(pv));
			if (side == 0) return;                                                // the HL / LH label is required
			string kind = side > 0 ? "HL" : "LH";
			TimeSpan confirmEt = ToEastern(pv.confirmTime).TimeOfDay;
			if (tradingDayKey(pv.confirmTime) != day || !_Vw06Rules.InWindow(confirmEt, SkewStartHHMM, rthEnd)) return;   // only RTH 5-minute closes strictly after SkewStartHHMM
			string at = kind + "(" + _Vw06Rules.Num(pv.price) + ") confirmed " + _Vw06Rules.Clock(confirmEt) + " ET";
			if (m_day.Used) { logSkip("attempt-used", "side(" + side + ") " + at + " after the day's one attempt"); return; }
			TimeSpan extremeEt = ToEastern(pv.extremeTime).TimeOfDay;
			if (!_Vw06Rules.ExtremeInRth(tradingDayKey(pv.extremeTime) == day, extremeEt, rthEnd))
			{
				pivotLine(side, pv, confirmEt, double.NaN, double.NaN, double.NaN, double.NaN, "hl-outside-rth");
				logSkip("hl-outside-rth", "side(" + side + ") " + at + ": extreme " + pv.extremeTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " (ET " + _Vw06Rules.Clock(extremeEt) + ") not in the current RTH session: ignored, attempt kept");
				return;
			}
			_Vw06Snap snap;
			if (!m_day.TryGetSnap(pv.confirmTime, out snap) || double.IsNaN(snap.Vwap) || !(snap.Sigma > 0))
			{
				logSkip("warmup", "side(" + side + ") " + at + ": no RTH VWAP / sigma > 0 at the confirmation bar (vwap " + _Vw06Rules.Num(snap.Vwap) + ", sigma " + _Vw06Rules.Num(snap.Sigma) + ", anchor " + VwapAnchor + ")");
				return;
			}
			if (!(snap.DevPoc > 0)) { logSkip("no-profile", "side(" + side + ") " + at + ": no developing RTH profile with poc > 0 at the confirmation bar"); return; }
			double skew = _Vw06Rules.SkewSigmas(side, snap.DevPoc, snap.Vwap, snap.Sigma);
			double skewMult = side > 0 ? SkewSigmaLong : SkewSigmaShort, pullMult = side > 0 ? PullbackSigmaLong : PullbackSigmaShort;
			if (!_Vw06Rules.SkewOk(side, snap.DevPoc, snap.Vwap, snap.Sigma, skewMult))
			{
				pivotLine(side, pv, confirmEt, snap.DevPoc, snap.Vwap, snap.Sigma, skew, "no-skew");
				logSkip("no-skew", "side(" + side + ") " + at + ": skew " + _Vw06Rules.Num(skew) + " sigma < SkewSigma(" + _Vw06Rules.Num(skewMult) + ") (devPoc " + _Vw06Rules.Num(snap.DevPoc) + ", vwap " + _Vw06Rules.Num(snap.Vwap) + ", sigma " + _Vw06Rules.Num(snap.Sigma) + ")");
				return;
			}
			if (!_Vw06Rules.PullbackOk(side, pv.price, snap.Vwap, snap.Sigma, pullMult))
			{
				pivotLine(side, pv, confirmEt, snap.DevPoc, snap.Vwap, snap.Sigma, skew, "no-pullback");
				logSkip("no-pullback", "side(" + side + ") " + at + ": not " + (side > 0 ? "<= vwap - " : ">= vwap + ") + "PullbackSigma(" + _Vw06Rules.Num(pullMult) + ") x sigma = " + _Vw06Rules.Num(side > 0 ? snap.Vwap - pullMult * snap.Sigma : snap.Vwap + pullMult * snap.Sigma));
				return;
			}
			pivotLine(side, pv, confirmEt, snap.DevPoc, snap.Vwap, snap.Sigma, skew, "qualified");
			double h, l;
			if (!confirmingBar(pv.confirmTime, out h, out l)) { logSkip("no-confirm-bar", "side(" + side + ") " + at + ": no closed Data2 bar with that time in the last " + (_Vw06Rules.ConfirmSearchBars + 1) + " bars: attempt kept"); return; }
			armStop(side, pv, confirmEt, snap, skew, h, l, day);
		}

		/// <summary>Section 4 step 4: the confirming 5-minute bar is the closed Data2 bar whose time equals p.confirmTime, searched HtfClosedBar(2, k) for k &lt;= 12.</summary>
		private bool confirmingBar(DateTime t, out double high, out double low)
		{
			high = low = double.NaN;
			var hs = new double[_Vw06Rules.ConfirmSearchBars + 1];
			var ls = new double[_Vw06Rules.ConfirmSearchBars + 1];
			int k = _Vw06Rules.FindConfirmBar(i =>
			{
				DateTime bt; double o, bh, bl, c, v;
				try { HtfClosedBar(SignalDs, i, out bt, out o, out bh, out bl, out c, out v); } catch (Exception) { return null; }
				hs[i] = bh; ls[i] = bl;
				return bt;
			}, t, _Vw06Rules.ConfirmSearchBars);
			if (k < 0) return false;
			high = hs[k]; low = ls[k];
			return true;
		}

		/// <summary>Section 4 steps 4-6 / 5: trigger-passed on the current Data1 close, side, gates, no-target, stop-beyond-entry, the cost floor, the sizer; the
		/// attempt is used; exitPlan in the same CalcBar as the first Send.</summary>
		private void armStop(int side, _Pivot pv, TimeSpan confirmEt, _Vw06Snap snap, double skew, double h, double l, DateTime day)
		{
			double tick = orderTick();
			double trigger = roundPx(EPriceRole.StopEntry, side > 0, _Vw06Rules.Trigger(side, h, l, tick));   // GX spec rev 1.4 §4.14.4 step 1: the stop entry the harder way
			double structural = roundPx(EPriceRole.Stop, side > 0, _Vw06Rules.SigmaStop(side, snap.Vwap, snap.Sigma, side > 0 ? StopSigmaLong : StopSigmaShort));   // GX spec rev 1.4 §4.14.4 step 2: the structural stop away from the entry
			double target = roundPx(EPriceRole.Target, side > 0, snap.DevPoc);   // GX spec rev 1.4 §4.14.4 step 5: the frozen developing-POC target away from the entry   // the developing POC at the confirmation bar, frozen
			m_day.Plan(side, pv.price, pv.confirmTime, trigger, structural, target, skew);
			m_sigHigh = h; m_sigLow = l;
			if (traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, ID + " SIGNAL side(" + side + ") time(" + _Vw06Rules.Clock(confirmEt) + ") trigger(" + _Vw06Rules.Num(trigger) + ") stop(" + _Vw06Rules.Num(structural) + ") target(" + _Vw06Rules.Num(target)
					+ ") skew(" + _Vw06Rules.Num(skew) + ") pivot(" + _Vw06Rules.Num(pv.price) + ") vwap(" + _Vw06Rules.Num(snap.Vwap) + ") sigma(" + _Vw06Rules.Num(snap.Sigma) + ")");
			var ctx = new Dictionary<string, string> { { "pivot", _Vw06Rules.Num(pv.price) }, { "devPoc", _Vw06Rules.Num(snap.DevPoc) }, { "vwap", _Vw06Rules.Num(snap.Vwap) }, { "sigma", _Vw06Rules.Num(snap.Sigma) },
				{ "skew", _Vw06Rules.Num(skew) }, { "target", _Vw06Rules.Num(target) }, { "vwapAnchor", VwapAnchor.ToString() }, { "confirm", _Vw06Rules.Clock(confirmEt) } };
			if (_Vw06Rules.TriggerPassed(side, Bars.Close[0], trigger)) { m_day.Spend(); logSkip("trigger-passed", "side(" + side + ") close(" + _Vw06Rules.Num(Bars.Close[0]) + ") already " + (side > 0 ? "at or above" : "at or below") + " the trigger(" + _Vw06Rules.Num(trigger) + ") at the arm: no stop, attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			if (sideOff(side)) { m_day.Spend(); logSkip("side-off", "side(" + side + ") blocked by Side(" + Side + "): no stop, attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			string g = gateKey(day);
			if (g != null) { m_day.Spend(); logSkip(g, "side(" + side + ") " + gateDetail(g, day) + ": no stop, attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			if (!_Vw06Rules.TargetOk(side, target, trigger, tick)) { m_day.Spend(); logSkip("no-target", "side(" + side + ") devPoc target(" + _Vw06Rules.Num(target) + ") not at least 1 tick " + (side > 0 ? "above" : "below") + " the planned entry(" + _Vw06Rules.Num(trigger) + "): attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			if (!_Vw06Rules.StopOk(side, trigger, structural, tick)) { m_day.Spend(); logSkip("stop-beyond-entry", "side(" + side + ") stop(" + _Vw06Rules.Num(structural) + ") not at least 1 tick " + (side > 0 ? "below" : "above") + " the planned entry(" + _Vw06Rules.Num(trigger) + ")" + (double.IsNaN(structural) || double.IsInfinity(structural) ? " risk$/ct(n/a: no stop)" : !(side * (trigger - structural) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _Vw06Rules.Num(Math.Abs(trigger - structural) * bpv()) + ")") + ": attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, side > 0, _Vw06Rules.Widen(side, trigger, structural, m_floorTicks * tick));   // GX spec rev 1.4 §4.14.4 step 3: the widened stop re-rounded
			if (!_Vw06Rules.StopOk(side, trigger, widened, tick)) { m_day.Spend(); logSkip("stop-beyond-entry", "side(" + side + ") widened stop(" + _Vw06Rules.Num(widened) + ") not at least 1 tick " + (side > 0 ? "below" : "above") + " the planned entry(" + _Vw06Rules.Num(trigger) + ")" + (double.IsNaN(widened) || double.IsInfinity(widened) ? " risk$/ct(n/a: no stop)" : !(side * (trigger - widened) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _Vw06Rules.Num(Math.Abs(trigger - widened) * bpv()) + ")") + ": attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }   // GX spec rev 1.4 §4.14.4 step 4: StopOk on the rounded structural and the rounded widened stop before proposeSize (the structural check is above)
			int q = proposeSize(side, trigger, structural, widened);
			m_day.Arm();   // the attempt is used here; the entry life counts from this first send
			if (q < 1) { m_day.Cancel(); sizeZero(side, trigger, widened); signal(side, trigger, widened, ctx, false); return; }
			m_pWidened = widened; m_restQty = 0;
			if (!sendStop(q)) { signal(side, trigger, widened, ctx, false); return; }
			armed(side > 0 ? "VW06LE" : "VW06SE", side, trigger, structural, m_pWidened, q, ctx);
		}

		private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }   // spec 31 section 4 step 5 / section 7 (PS-24:763)

		/// <summary>The entry gates of spec 31 section 4 step 5 (roll window, EventBlackout, news window, cut-off): null when open, else the skip key.</summary>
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
			if (key == "event-blackout") return "tier-1 blackout -2/+10 at " + _Vw06Rules.Clock(et) + " ET";
			if (key == "news") return "minutesTo(" + _Vw06Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + ")";
			return "bar " + _Vw06Rules.Clock(et) + " ET at or after the entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + ")";
		}

		private bool sideOff(int side) { return _Vw06Rules.SideOff(side, Side != ESide.ShortOnly, Side != ESide.LongOnly); }

		// ---- GX (spec 31 section 5) ----

		private void configureGx(double plannedEntry, double target)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.TargetMode = ETargetMode.SingleTarget; GxConfig.T1Value = 0;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);   // the developing POC at the arm, from the planned entry
			GxConfig.TrailMode = ETrailMode.None;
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
			mkt.EntryStop = structural; mkt.SignalLow = m_sigLow; mkt.SignalHigh = m_sigHigh;   // the confirming 5-minute bar
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);   // Data1 minutes: GX steps on every closed Data1 bar
			return mkt;
		}

		// ---- position ----

		private void onFill(int pos)
		{
			m_inTrade = true;
			m_side = pos > 0 ? +1 : -1;
			if (m_day.Pending) m_day.Filled();
			m_armed = false; m_restQty = 0;
			m_fill = StrategyInfo.AvgEntryPrice;
			m_mfe = 0; m_mae = 0; m_netAtEntry = NetProfit;
		}

		private void track()
		{
			double hi = Bars.High[0], lo = Bars.Low[0];
			if (m_side > 0) { m_mfe = Math.Max(m_mfe, hi - m_fill); m_mae = Math.Max(m_mae, m_fill - lo); }
			else { m_mfe = Math.Max(m_mfe, m_fill - lo); m_mae = Math.Max(m_mae, hi - m_fill); }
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
			double pnl = NetProfit - m_netAtEntry;
			double rDollars = m_oneR * bpv() * Math.Max(1, m_tradeQty);
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Vw06Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") plannedR$(" + _Vw06Rules.Num(rDollars) + ") pnl$(" + _Vw06Rules.Num(pnl) + ")");
			resetTrade();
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

		/// <summary>Section 9: VW-06 PIVOT at Verbose, one line per offered pivot with its outcome.</summary>
		private void pivotLine(int side, _Pivot pv, TimeSpan confirmEt, double devPoc, double vwap, double sigma, double skew, string outcome)
		{
			if (!traceOn(ETraceLevel.Verbose)) return;
			trace(ETraceLevel.Verbose, ID + " PIVOT side(" + side + ") time(" + _Vw06Rules.Clock(confirmEt) + ") price(" + _Vw06Rules.Num(pv.price) + ") label(" + pv.label + ") devPoc(" + _Vw06Rules.Num(devPoc) + ") vwap(" + _Vw06Rules.Num(vwap)
				+ ") sigma(" + _Vw06Rules.Num(sigma) + ") skew(" + _Vw06Rules.Num(skew) + ") extreme(" + _Vw06Rules.Clock(ToEastern(pv.extremeTime).TimeOfDay) + ") outcome(" + outcome + ")");
		}

		/// <summary>Section 5: the resting stop filled and was stopped out on its fill bar (armed && !GxArmed while flat).</summary>
		private void fillBarStop()
		{
			if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, ID + " FILLBAR side(" + m_day.Side + ") stop(" + _Vw06Rules.Num(m_day.Trigger) + ") filled and closed on the same bar: attempt used");
		}

		private void armed(string name, int side, double entry, double structural, double widened, int q, Dictionary<string, string> ctx)
		{
			signal(side, entry, widened, ctx, true);
			if (!journalOn()) return;
			journalArm(name, entry, widened, m_day.Target, ctx);
			trace(ETraceLevel.Journal, ID + " ARM " + name + " side(" + side + ") entry(" + _Vw06Rules.Num(entry) + ") stop(" + _Vw06Rules.Num(structural) + ") widenedStop(" + _Vw06Rules.Num(widened) + ") target("
				+ _Vw06Rules.Num(m_day.Target) + ") qty(" + q + ") R$(" + _Vw06Rules.Num(q * Math.Abs(entry - widened) * bpv()) + ") floorTicks(" + m_floorTicks
				+ ") validBars(" + (side > 0 ? EntryValidBarsLong : EntryValidBarsShort) + " x 5m)");
		}

		private void sizeZero(int side, double entry, double widened)
		{
			logSkip("size-0", "side(" + side + ") stop entry(" + _Vw06Rules.Num(entry) + ") widenedStop(" + _Vw06Rules.Num(widened) + ") risk$/ct(" + _Vw06Rules.Num(Math.Abs(entry - widened) * bpv()) + ") (see the SIZE line for the binding cap): attempt used");
		}

		private void signal(int side, double price, double stop, Dictionary<string, string> ctx, bool taken)
		{
			logSignal(ID, side, price, double.IsNaN(stop) ? price : stop, ctx, taken);
		}

		/// <summary>optionalCostFloor(1) (Ettienne 2026-12-20, all signals): a symbol with no cost row logs one startup Warning and gets no floor (0: the stop
		/// is not widened); a known floor is used; a symbol with a cost row but an unknown floor, or no profile, still goes through requireCostFloor
		/// (Error + throw unknown-field:cost). Resolved once per run (reset in resetRun).</summary>
		private void ensureFloor()
		{
			if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }
		}

		private void logCfg()
		{
			m_cfgLogged = true;
			ensureFloor();   // the CFG line reports the floor
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") vwapAnchor(" + VwapAnchor + ") skewStart(" + SkewStartHHMM + ") skewSigma(" + _Vw06Rules.Num(SkewSigmaLong) + "/" + _Vw06Rules.Num(SkewSigmaShort)
				+ ") pullbackSigma(" + _Vw06Rules.Num(PullbackSigmaLong) + "/" + _Vw06Rules.Num(PullbackSigmaShort) + ") stopSigma(" + _Vw06Rules.Num(StopSigmaLong) + "/" + _Vw06Rules.Num(StopSigmaShort)
				+ ") validBars(" + EntryValidBarsLong + "/" + EntryValidBarsShort + ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ") signal(Data2 5-minute PRICEACTION, Data1 RTH VWAP)"
				+ " session(flat-by 15:55 ET, cut-off " + NoEntryMinutesBeforeFlat + " min) newsExitMin(" + (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off") + ") sizing(" + SizingMode + " risk " + _Vw06Rules.Num(RiskPct)
				+ " advData " + AdvDataStream + ") family(" + PortfolioFamily + ")");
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
