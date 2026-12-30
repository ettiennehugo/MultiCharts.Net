// ## 1. Identity
// Catalogue ID: PS-20
// ID mapping: PS-20 -> _PS_20_SinglePrintInitiative.Strategy.CS (class _PS_20_SinglePrintInitiative).
// Name: PS-20 single-print (initiative tail) pullback continuation
// Header version: 2
// Rules version: specs/strategies/20-ps-20-single-print-pullback-continuation.md Rev 1.2 (locked 2026-12-27). Full-spec rebuild in place of the 2026-11-15 sandbox port.
// Study class: _PS_20_SinglePrintInitiative
// File: sandbox/_PS_20_SinglePrintInitiative.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/20-ps-20-single-print-pullback-continuation.md Rev 1.2 (catalogue PS-20, A2-45, DV-08, sections 2.1-2.3; programme overview sections 3-8, 7.6a).
// Taken from the source: the zone (a SinglePrints run of at least ZoneMinTicks rows outside the developing value area of today's RTH RangeProfile from the
// 09:31 open bar through the previous Data1 bar), scanned on 5-minute closes from ZoneStartHHMM (10:00 ET) through ZoneEndHHMM (12:00 ET) and latched once
// (nearest to the close, ties to the larger zone); the zone failure (a 5-minute close or a post-latch pivot beyond the far edge); the first confirmed
// 5-minute layer-0 HL after the latch inside the entry band (UpperHalf or TopOfZone); the buy-stop 1 tick above the confirming 5-minute bar valid 2 five-minute
// bars from the first send; the stop 1 tick beyond the zone, widened to the cost floor; the target Session.rthHigh at the signal + TargetZoneLong x zone height
// (or the EX-05 trail); flat by 15:55 ET; the short side is the mechanical mirror at a high tail (short side unconfirmed).
// Research assumption: none beyond the locked spec 20 section 14 decisions (all nine locked by Ettienne 2026-12-27).
// The port (Gate, ExitMode EGxPreset, hostGate / entryCutoff, sandboxBook / RestingEntry, the Data1 ring lbBar / requireRing, the m_chk counters, the first-run
// latch and the 5-bar Data1 HL window) is replaced by this rebuild; the file and class name are kept (spec 20 section 14 item 8).
//
// ## 3. Hypothesis
// Mechanism: single prints left by an initiative move mark urgency; full reversal through them is rare, so the top of a low single-print tail is the line the
// initiators defend, and the first pullback into it that holds is a continuation entry (catalogue PS-20; Dalton, Keller B1 / B4 Ch 6.5; a hypothesis).
// Link: specs/strategies/20-ps-20-single-print-pullback-continuation.md section 1. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: the day-open bar is the first Data1 bar with ET close after 09:30 and Session.rthOpen > 0 (the 09:31 bar; the 09:30 bar never opens the day, B1); its
// close stamp is m_open. On each new closed 5-minute Data2 bar with ET close in [ZoneStartHHMM, ZoneEndHHMM], dev = RangeProfile(1, m_open, Bars.Time[1]);
// the SinglePrints runs below dev.val with the Data1 close above them are long candidates, the runs above dev.vah with the close below them short candidates;
// the candidate nearest to the close latches [zL, zH] for the day (never re-scanned). Then the first new Data2 layer-0 pivot low labelled HL with extremeTime
// strictly after the latch and price in the entry band locks the trigger 1 tick above the confirming 5-minute bar; the stop is armed on that bar (or the first
// Data1 bar at or after 09:45 ET) and re-sent on every closed Data1 bar while pending. Short: the mirror.
// Management: none from the host beyond the EX-05 trail level in the Trail cell; no break-even, no adds, no time stop.
// Exit: GX stop PS20LS / PS20SS, target PS20LT / PS20ST (ZoneTarget), market exits PS20LX / PS20SX (flat by 15:55 ET, news exit when NewsExitMinutes > 0).
// The host sends no exit order of its own; exitPlan is called in the same CalcBar as the first stop Send.
//
// ## 5. Timing
// Signal evaluated: closed Data1 bars only. CalcBar returns unless Bars.Status is EBarState.Close. Intra-bar order (spec 20 section 4): (1) the new closed
// 5-minute Data2 bar flag (HtfClosedBar, read once per Data1 bar); (2) GxMinutesToNews = minutesToNews(), GxInvalidate cleared when flat, exitBar; (3) the
// Data2 guard; (4) the zone scan, the zone failure, the signal, the pending stop and the entry, reusing the same new-bar flag.
// Order sent: stop PS20LE / PS20SE on the arming bar (never before the 09:45 ET Data1 bar), re-sent on every closed Data1 bar while pending.
// Can fill: a later Data1 bar for the resting stop. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: one attempt per trading day, both sides together. The attempt is used when the stop entry is first armed, or by a size-0, no-target,
// trigger-passed, side-off or gate skip at the arm.
// Same session after a stop: no. A cancelled or expired stop does not give the attempt back.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; NQ as correlated replication (catalogue PS-20, programme overview section 6 item 8). Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 5-minute. Data3 = 1-day (AdvDataStream).
// Data1: @ES 1-minute, 24h Globex template, dxFeed continuous unadjusted: the RTH range profile (RangeProfiles enabled) and the closes. Tests use data through 2024-12-31 only.
// Data2: @ES 5-minute, same symbol and template: the PRICEACTION pivots (PriceActionConfig.dataStream = 2), the scan clock and the zone-failure closes. Required: no
// Data2 logs the missing series (after exitBar, so an open trade keeps GX) and trades nothing.
// Further series: a 1-day series as Data3 for ThreeCap (the research chart sets AdvDataStream = 3; the input default stays 0 = not set).
// Warmup: today's RTH range profile from the 09:31 open bar (scanned from 10:00 ET, 30 one-minute bars), a warm PRICEACTION engine on Data2.
//
// ## 9. Entry and filters
// All of these must be true: a zone latched by ZoneEndHHMM, no 5-minute close or post-latch pivot beyond the far zone edge before the fill, a qualifying HL
// (short: LH) after the latch inside the entry band, the bar at or after 09:45 ET, the Side input allows the side, not a roll-window day (IsRollWindow(day) ||
// rollOn(1)), no EventBlackout, not inside the NewsExitMinutes window, the entry cut-off open, the attempt unused, the Data1 close not already at or beyond the
// trigger, the target at least 1 tick beyond the planned entry (ZoneTarget) and a sizer q of at least 1.
// Skip when: no-zone, zone-filled, no-target, trigger-passed, expired, roll-window, news, event-blackout, cutoff, side-off, size-0, attempt-used, plan-rejected
// (rate-limited Info lines through logSkip, each naming the condition).
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, entry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview section 7.8.1), or FixedContracts
// in the mechanics mode, on the arming bar and every pending bar.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); a tall zone
// lowers q or skips with a rate-limited size-0 line, never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: PS20LE / PS20SE (stop, Contracts.UserSpecified with q in Send).
// Exit orders: GX only (prefix PS20): PS20LS / PS20SS stop, PS20LT1 / PS20ST1 (unused with SingleTarget), PS20LT / PS20ST target, PS20LX / PS20SX market exits,
// PS20LF / PS20SF protective stops. The host creates no exit orders.
// Fill assumption: a stop rests until filled, cancelled or expired. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: GxMinutesToNews = minutesToNews() and exitBar on every closed Data1 bar; in the Trail cell the EX-05 level (GxTrailLow / GxTrailHigh) follows
// confirmed 5-minute HLs (short: LHs) whose extreme is after the fill. GxInvalidate stays false and is cleared whenever flat. No break-even, no partial, no adds.
//
// ## 13. Exits
// Hard stop: the zone low - 1 tick (short: the zone high + 1 tick), widened to optionalCostFloor(1) ticks from the planned entry when shorter; GX EntryProvided.
// Target: ExitMode ZoneTarget: GX SingleTarget, FinalTargetUnit Points, FinalTargetValue = |Session.rthHigh at the signal + TargetZoneLong x zone height - planned
// entry| (short: Session.rthLow - TargetZoneShort x zone height); no-target skip when not at least 1 tick beyond the planned entry. ExitMode Trail: no target,
// GX BarExtreme trail started immediately on the EX-05 level (GxTrailLow / GxTrailHigh = -inf / +inf until a confirmed pivot after the fill; the raw pivot price).
// Time exit: flat by 15:55 ET (GxConfig.SessionExit = FlatBy, FlatByHHMM = -1, early-close aware); TimeStopBars / TimeStopMinutes / MaxHoldDays 0. No overnight hold.
// Invalidation: before the fill, a 5-minute close or a post-latch pivot beyond the far zone edge (zone-filled), expiry after EntryValidBars 5-minute closes from the
// first send, trigger-passed, a gate or size-0 cancels the pending stop (exitDisarm when GxArmed, logged). No post-fill invalidation exit.
//
// ## 14. Regimes
// Suitable: days with an initiative single-print tail formed before noon that holds on the first pullback.
// Unsuitable: no-zone days, tails that fill (zone-filled), roll-window days, tier-1 news windows.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "PS").
// Engines enabled: F-PROF (RangeProfiles.enabled, RangeProfile, SinglePrints), F-SESS (Session.rthOpen / rthHigh / rthLow, tradingDayKey, IsRthValueBarEt),
// M-PA (PriceActionConfig.enabled, dataStream 2), M-MTF (HtfClosedBar on Data2), M-EVENT (T1 -2/+10), M-INSTR (cost floor), embedded GX.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10 (no flatten). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; the profile runs through the previous Data1 bar (SinglePrints reads only a completed profile);
// 5-minute closes and pivots are read only from closed Data2 bars (HtfClosedBar, PRICEACTION commits).
// Repaint: Not applicable (closed bars only; the zone is latched once and never re-scanned, because a pullback adds volume to the zone rows).
// Survivorship: Not applicable
// Rolls: no entry on a roll-window day (IsRollWindow(day) || rollOn(1)); RangeProfile returns null across a splice (no zone); continuous unadjusted data.
// Data quality: the day state, the zone and the locked trigger live in member variables, never deep Bars[k] reads. Data2 pivots run 24h, so the engine's HL
// label can be relative to an overnight pivot: the strict extremeTime > latch time filter rejects pre-latch, latch-bar and overnight pivots.
// Other: ZoneStartHHMM (10:00 ET) keeps thin opening wicks from latching as single prints (spec 20 B3).
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core is fixed; the registered sweep is ZoneMinTicksLong / ZoneMinTicksShort {4, 8} x EntryDepth {TopOfZone, UpperHalf}
// (4 cells); ExitMode Trail is a labelled variant outside the sweep.
//
// Input: Side
// Purpose: direction filter (spec 20 section 4 step 9; locked section 14 item 5).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly drops the short (high tail) setup, ShortOnly the long (low tail) setup; a blocked side logs side-off at the arm and uses the day's attempt.
// Interactions: the latched zone picks one side per day; Side only removes it at the arm. The short side is flagged unconfirmed (Prog 7.9 item 11).
// Fixed or research-tuned: fixed
//
// Input: EntryDepth
// Purpose: the entry band for the HL (spec 20 section 4 step 4; locked section 14 item 4).
// Default: UpperHalf
// Units: enum EPs20Depth { UpperHalf, TopOfZone }
// Range: UpperHalf, TopOfZone
// Effect: UpperHalf takes an HL pivot in [zone mid, zone high] (short: [zone low, zone mid]); TopOfZone takes an HL within TopTicksLong ticks of the zone high
// (short: within TopTicksShort ticks of the zone low). An HL outside the band keeps scanning and never ends the day.
// Interactions: TopTicksLong / TopTicksShort matter only with TopOfZone; the zone failure is independent of the band.
// Fixed or research-tuned: research-tuned (sweep axis {TopOfZone, UpperHalf})
//
// Input: ExitMode
// Purpose: the exit rule (spec 20 section 5; locked section 14 item 7).
// Default: ZoneTarget
// Units: enum EPs20Exit { ZoneTarget, Trail }
// Range: ZoneTarget, Trail
// Effect: ZoneTarget exits at Session.rthHigh at the signal + TargetZoneLong x zone height (short: rthLow - TargetZoneShort x zone height) through a GX
// SingleTarget; Trail has no target and trails GX BarExtreme under confirmed 5-minute HLs (short: above LHs) after the fill (EX-05, PS-25 wiring).
// Interactions: TargetZoneLong / TargetZoneShort and the no-target skip matter only with ZoneTarget; both keep the zone stop and the 15:55 ET flat-by.
// Fixed or research-tuned: labelled variant (Trail is outside the registered sweep)
//
// Input: ZoneMinTicksLong
// Purpose: the minimum low-tail single-print run height (spec 20 section 4 step 2; locked section 14 items 1-2).
// Default: 4
// Units: ticks (profile rows)
// Range: 2 to 40 (outside throws ArgumentException at StartCalc)
// Effect: SinglePrints(dev, ZoneMinTicksLong) returns only runs of at least this many rows; a larger value needs a longer tail before a long zone latches.
// Interactions: the 0.2-quantile row cut is the base default (not an input); ZoneStartHHMM / ZoneEndHHMM bound the scan.
// Fixed or research-tuned: research-tuned (sweep {4, 8})
//
// Input: ZoneMinTicksShort
// Purpose: the minimum high-tail single-print run height (spec 20 section 5a).
// Default: 4
// Units: ticks (profile rows)
// Range: 2 to 40 (outside throws ArgumentException at StartCalc)
// Effect: SinglePrints(dev, ZoneMinTicksShort) returns only runs of at least this many rows; a larger value needs a longer tail before a short zone latches.
// Interactions: the 0.2-quantile row cut is the base default (not an input); ZoneStartHHMM / ZoneEndHHMM bound the scan.
// Fixed or research-tuned: research-tuned (sweep {4, 8})
//
// Input: TopTicksLong
// Purpose: the TopOfZone band half-width for longs (spec 20 section 4 step 4).
// Default: 2
// Units: ticks
// Range: 0 to 8 (outside throws ArgumentException at StartCalc)
// Effect: with EntryDepth TopOfZone, the HL must be in [zone high - TopTicksLong ticks, zone high + TopTicksLong ticks].
// Interactions: EntryDepth (ignored with UpperHalf).
// Fixed or research-tuned: fixed
//
// Input: TopTicksShort
// Purpose: the TopOfZone band half-width for shorts (spec 20 section 5a).
// Default: 2
// Units: ticks
// Range: 0 to 8 (outside throws ArgumentException at StartCalc)
// Effect: with EntryDepth TopOfZone, the LH must be in [zone low - TopTicksShort ticks, zone low + TopTicksShort ticks].
// Interactions: EntryDepth (ignored with UpperHalf).
// Fixed or research-tuned: fixed
//
// Input: TargetZoneLong
// Purpose: the long ZoneTarget distance beyond the session high (spec 20 section 5).
// Default: 0.5
// Units: multiple of the zone height (not a percentage)
// Range: greater than 0 (otherwise throws ArgumentException at StartCalc)
// Effect: target = Session.rthHigh at the signal (frozen) + TargetZoneLong x (zH - zL).
// Interactions: ExitMode ZoneTarget only; no-target when the target is not at least 1 tick above the planned entry.
// Fixed or research-tuned: fixed (catalogue PS-20)
//
// Input: TargetZoneShort
// Purpose: the short ZoneTarget distance beyond the session low (spec 20 section 5a).
// Default: 0.5
// Units: multiple of the zone height (not a percentage)
// Range: greater than 0 (otherwise throws ArgumentException at StartCalc)
// Effect: target = Session.rthLow at the signal (frozen) - TargetZoneShort x (zH - zL).
// Interactions: ExitMode ZoneTarget only; no-target when the target is not at least 1 tick below the planned entry.
// Fixed or research-tuned: fixed (catalogue PS-20)
//
// Input: EntryValidBarsLong
// Purpose: the life of the pending long stop (spec 20 section 4 step 6).
// Default: 2
// Units: 5-minute bars
// Range: 1 to 12 (outside throws ArgumentException at StartCalc)
// Effect: the buy-stop is cancelled (expired) after this many new closed 5-minute bars counted from the first send.
// Interactions: trigger-passed and the zone failure can cancel it earlier.
// Fixed or research-tuned: fixed
//
// Input: EntryValidBarsShort
// Purpose: the life of the pending short stop (spec 20 section 5a).
// Default: 2
// Units: 5-minute bars
// Range: 1 to 12 (outside throws ArgumentException at StartCalc)
// Effect: the sell-stop is cancelled (expired) after this many new closed 5-minute bars counted from the first send.
// Interactions: trigger-passed and the zone failure can cancel it earlier.
// Fixed or research-tuned: fixed
//
// Input: ZoneStartHHMM
// Purpose: the first 5-minute close on which the zone scan runs (spec 20 B3; locked section 14 item 9).
// Default: 1000 (10:00 ET)
// Units: ET HHMM
// Range: a valid HHMM with 0935 <= value < ZoneEndHHMM (otherwise throws ArgumentException at StartCalc)
// Effect: earlier 5-minute closes are not scanned, so thin opening wicks cannot latch as single prints; the profile still starts at the 09:31 open bar.
// Interactions: ZoneEndHHMM; 1030 (post-IB) is the documented sweep note.
// Fixed or research-tuned: fixed
//
// Input: ZoneEndHHMM
// Purpose: the last 5-minute close on which a zone may be latched (catalogue PS-20 "before 12:00").
// Default: 1200 (12:00 ET)
// Units: ET HHMM
// Range: a valid HHMM with 0945 < value <= 1400 (otherwise throws ArgumentException at StartCalc)
// Effect: no latch by this close ends the day (no-zone).
// Interactions: ZoneStartHHMM; on a 13:00 ET early close the 12:00 deadline still applies.
// Fixed or research-tuned: fixed
//
// Input: NewsExitMinutes
// Purpose: the pre-release exit and entry block (programme overview section 7.6).
// Default: 0 (off)
// Units: minutes before a tier-1 release
// Range: 0 to 120 (outside throws ArgumentException at StartCalc)
// Effect: GX exits an open trade within NewsExitMinutes of a tier-1 release; no stop is sent or re-sent inside that window (news skip).
// Interactions: the event calendar (enabled in Create); EventBlackout -2/+10 blocks entries independently.
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: entry cut-off before the flat-by (catalogue 2.1 "no new entries after 15:30").
// Default: 25 minutes
// Units: minutes
// Range: 0 or more (0 = off; a negative value throws ArgumentException at StartCalc)
// Effect: no entry order is sent when its fill bar would end within this many minutes of the date-aware flat-by cutoff; entries end there (no other deadline).
// Interactions: GxConfig.FlatByHHMM -1 (15:55 ET, early-close aware; a 13:00 ET close ends entries at 12:30 ET).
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
// Predeclared before any result was read: yes, 2026-11-15 (kept for the 2026-12-27 rebuild). No result for this file has been read.
// catalogue-default: judge this file by its catalogue kill (no lift over K-RT, random entries on single-print days; K-FL shifted zone), catalogue section 2.3. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/Ps20Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified (the run must log PS-20 ZONE lines on some days).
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
// Uncertainty: no run yet; the short side is unconfirmed; the holdout is still sealed.
// No automatic retune. No autonomous live trading. A later parameter change is a new set, written offline.
//
// ## 21. Log diagnostics
// journalArm name: PS20LE / PS20SE.
// logSignal tag: PS-20
// Skip / flatten lines: PS-20 CFG / ZONE / SIGNAL / DAY / ARM / TRAIL / EXIT, and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the CFG / ZONE / SIGNAL / DAY and skip lines). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together,
// also rename the internal _Ps20Rules, _Ps20Day, EPs20PivotLabel and EPs20Pivot.
// The pure rules (_Ps20Rules, _Ps20Day) compile off-MC under PS20_OFFMC for tests/Ps20Tests; the strategy class is behind #if !PS20_OFFMC.
// No sandbox file derives from this class.
// IOG is disabled.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>PS-20 pivot label, mapped from EPivotLabel by the strategy (keeps the rules MultiCharts-free).</summary>
	internal enum EPs20PivotLabel { HL, LH, Other }

	/// <summary>What a new Data2 pivot means for the latched zone (spec 20 section 4 steps 3-4, section 5a).</summary>
	internal enum EPs20Pivot { Ignore, PreLatch, ZoneFilled, NotLabel, OutsideBand, Signal }

	/// <summary>PS-20 rules that do not touch MultiCharts (spec 20 sections 4, 5, 5a, 8, 9). tests/Ps20Tests compiles this file with PS20_OFFMC.</summary>
	internal static class _Ps20Rules
	{
		/// <summary>The RTH open (09:30 ET) and the end of the shared opening block (09:45 ET).</summary>
		public static readonly TimeSpan RthOpenEt = new TimeSpan(9, 30, 0), BlockEndEt = new TimeSpan(9, 45, 0);
		public const int MinZoneTicks = 2, MaxZoneTicks = 40, MinTopTicks = 0, MaxTopTicks = 8, MinValidBars = 1, MaxValidBars = 12;
		public const int MinZoneStart = 935, MinZoneEndExclusive = 945, MaxZoneEnd = 1400;

		/// <summary>Section 4 step 1 (B1): the day-open bar is an RTH value bar with ET close strictly after 09:30 and Session.rthOpen &gt; 0 (normally 09:31);
		/// the 09:30 bar (covering 09:29-09:30) never sets m_open.</summary>
		public static bool OpenBar(bool rthValueBar, TimeSpan closeEt, double rthOpen) { return rthValueBar && closeEt > RthOpenEt && rthOpen > 0; }

		/// <summary>Section 4 step 2 (B3, locked section 14 items 2 and 9): a 5-minute close in [ZoneStartHHMM, ZoneEndHHMM] is scanned.</summary>
		public static bool InScanWindow(TimeSpan close5Et, int zoneStartHhmm, int zoneEndHhmm) { return close5Et >= Hhmm(zoneStartHhmm) && close5Et <= Hhmm(zoneEndHhmm); }

		/// <summary>Section 4 step 2: a Data1 close after ZoneEndHHMM with no latch ends the day (no-zone).</summary>
		public static bool PastZoneEnd(TimeSpan closeEt, int zoneEndHhmm) { return closeEt > Hhmm(zoneEndHhmm); }

		/// <summary>Section 4 step 2 / 5a (locked section 14 item 2): the long candidates are runs { low, high } below VAL with the close above the run high
		/// (distance close - high); the short candidates runs above VAH with the close below the run low (distance low - close). The candidate nearest to the
		/// close wins; ties go to the larger zone; a remaining tie keeps the first found (longs before shorts, low to high). False when there is none.</summary>
		public static bool PickZone(IList<double[]> longRuns, IList<double[]> shortRuns, double val, double vah, double close, out int side, out double low, out double high)
		{
			side = 0; low = high = double.NaN;
			if (double.IsNaN(close) || double.IsNaN(val) || double.IsNaN(vah)) return false;
			double best = double.PositiveInfinity, bestH = -1;
			const double eps = 1e-9;
			for (int pass = 0; pass < 2; pass++)
			{
				IList<double[]> runs = pass == 0 ? longRuns : shortRuns;
				if (runs == null) continue;
				foreach (double[] r in runs)
				{
					if (r == null || r.Length < 2) continue;
					double lo = r[0], hi = r[1], d;
					if (pass == 0) { if (!(hi < val) || !(close > hi)) continue; d = close - hi; }
					else { if (!(lo > vah) || !(close < lo)) continue; d = lo - close; }
					double h = hi - lo;
					if (d < best - eps || (Math.Abs(d - best) <= eps && h > bestH + eps))
					{
						best = d; bestH = h; side = pass == 0 ? +1 : -1; low = lo; high = hi;
					}
				}
			}
			return side != 0;
		}

		/// <summary>Section 4 step 4 / 5a (locked section 14 item 4): the entry band. Long UpperHalf [mid, zH], TopOfZone [zH - top, zH + top]; short UpperHalf
		/// mirror [zL, mid], TopOfZone [zL - top, zL + top] (top = topTicks x tick). Edges inclusive.</summary>
		public static bool InBand(int side, bool topOfZone, double price, double zoneLow, double zoneHigh, int topTicks, double tick)
		{
			if (double.IsNaN(price)) return false;
			double eps = Math.Abs(tick) * 1e-6, mid = (zoneLow + zoneHigh) / 2.0, top = topTicks * tick;
			if (side > 0) return topOfZone ? price >= zoneHigh - top - eps && price <= zoneHigh + top + eps : price >= mid - eps && price <= zoneHigh + eps;
			if (side < 0) return topOfZone ? price >= zoneLow - top - eps && price <= zoneLow + top + eps : price >= zoneLow - eps && price <= mid + eps;
			return false;
		}

		/// <summary>Section 4 step 3 / 5a: a price beyond the far zone edge (long below zL, short above zH): zone-filled.</summary>
		public static bool BeyondFarEdge(int side, double price, double zoneLow, double zoneHigh) { return side > 0 ? price < zoneLow : side < 0 && price > zoneHigh; }

		/// <summary>Section 4 step 4 / 5a: a pivot low labelled HL (short: a pivot high labelled LH).</summary>
		public static bool PivotMatches(int side, bool isHigh, EPs20PivotLabel label) { return side > 0 ? !isHigh && label == EPs20PivotLabel.HL : side < 0 && isHigh && label == EPs20PivotLabel.LH; }

		/// <summary>Section 4 steps 3-4 / 5a (I1, I4): a new Data2 pivot against the latched zone. Ignore = the other pivot kind; PreLatch = extremeTime not strictly
		/// after the latch (pre-latch, latch-bar or overnight); ZoneFilled = a post-latch pivot beyond the far edge (any label); NotLabel = not HL (short: LH);
		/// OutsideBand = an HL (LH) outside the selected band (keeps scanning, never ends the day); Signal = an HL (LH) in the band.</summary>
		public static EPs20Pivot Classify(int side, bool isHigh, EPs20PivotLabel label, DateTime extremeTime, DateTime latchTime, double price, double zoneLow, double zoneHigh,
			bool topOfZone, int topTicks, double tick)
		{
			if (side == 0 || (side > 0 && isHigh) || (side < 0 && !isHigh)) return EPs20Pivot.Ignore;
			if (!(extremeTime > latchTime)) return EPs20Pivot.PreLatch;
			if (BeyondFarEdge(side, price, zoneLow, zoneHigh)) return EPs20Pivot.ZoneFilled;
			if (!PivotMatches(side, isHigh, label)) return EPs20Pivot.NotLabel;
			return InBand(side, topOfZone, price, zoneLow, zoneHigh, topTicks, tick) ? EPs20Pivot.Signal : EPs20Pivot.OutsideBand;
		}

		/// <summary>Section 4 step 6 / 5a: buy-stop 1 tick above the confirming 5-minute bar's high (short: sell-stop 1 tick below its low).</summary>
		public static double Trigger(int side, double high, double low, double tick) { return side > 0 ? high + tick : low - tick; }

		/// <summary>Section 5 / 5a: the structural stop, zone low - 1 tick (short: zone high + 1 tick).</summary>
		public static double ZoneStop(int side, double zoneLow, double zoneHigh, double tick) { return side > 0 ? zoneLow - tick : zoneHigh + tick; }

		/// <summary>The cost floor: the stop at least floorDist from the planned entry (long min, short max); 0 leaves the stop unchanged.</summary>
		public static double Widen(int side, double entry, double stop, double floorDist)
		{
			if (!(floorDist > 0)) return stop;
			return side > 0 ? Math.Min(stop, entry - floorDist) : Math.Max(stop, entry + floorDist);
		}

		/// <summary>The stop sits on the protective side of the planned entry.</summary>
		public static bool StopValid(int side, double entry, double stop)
		{
			if (double.IsNaN(entry) || double.IsNaN(stop)) return false;
			return side > 0 ? stop < entry : stop > entry;
		}

		/// <summary>GX spec rev 1.4 §4.14.4 step 4: the stop is at least 1 tick beyond the planned entry; tick-relative tolerance 1e-6 x tick.</summary>
		public static bool StopOk(int side, double entry, double stop, double tick)
		{
			if (double.IsNaN(entry) || double.IsNaN(stop)) return false;
			double tol = 1e-6 * tick;   // GX spec rev 1.4 §4.14.4 item 4: tick-relative, exact on grid prices for any tick size
			return side > 0 ? stop <= entry - tick + tol : side < 0 && stop >= entry + tick - tol;
		}

		/// <summary>Section 5 / 5a: the ZoneTarget price, rthHigh + mult x zone height (short: rthLow - mult x zone height), the session extreme read on the signal bar.</summary>
		public static double Target(int side, double rthExtreme, double zoneHeight, double mult) { return side > 0 ? rthExtreme + mult * zoneHeight : rthExtreme - mult * zoneHeight; }

		/// <summary>Section 5 (no target behind entry): the target at least 1 tick beyond the planned entry (short: below), else no-target.</summary>
		public static bool TargetOk(int side, double target, double entry, double tick)
		{
			if (double.IsNaN(target) || double.IsNaN(entry)) return false;
			double eps = tick * 1e-6;
			return side > 0 ? target >= entry + tick - eps : target <= entry - tick + eps;
		}

		/// <summary>Section 4 step 6 (I3): the Data1 close at or beyond the trigger (long at or above, short at or below): trigger-passed.</summary>
		public static bool TriggerPassed(int side, double close, double trigger) { return side > 0 ? close >= trigger : close <= trigger; }

		/// <summary>Section 4 step 5: no stop is sent on a Data1 bar with ET close before 09:45 (shared opening block, Prog 7.6a).</summary>
		public static bool OpeningBlock(TimeSpan closeEt) { return closeEt < BlockEndEt; }

		/// <summary>Section 4 step 6: the stop expires once validBars new 5-minute closes have arrived after the first send.</summary>
		public static bool Expired(int barsSinceSend, int validBars) { return barsSinceSend >= validBars; }

		/// <summary>Side input as booleans: LongOnly blocks the short side, ShortOnly the long side.</summary>
		public static bool SideOff(int side, bool longAllowed, bool shortAllowed) { return side > 0 ? !longAllowed : side < 0 && !shortAllowed; }

		/// <summary>Section 5 (EX-05, PS-25 wiring): a confirmed HL (long) / LH (short) whose extreme is after the fill bar moves the trail.</summary>
		public static bool Ex05Pivot(int side, bool isHigh, EPs20PivotLabel label, DateTime extremeTime, DateTime fillBarTime)
		{
			return PivotMatches(side, isHigh, label) && extremeTime > fillBarTime;
		}

		/// <summary>Section 5: the raw pivot price as GxTrailLow (long) or GxTrailHigh (short); the other side stays -/+ infinity (GX adds the tick).</summary>
		public static void Ex05Level(int side, double pivot, out double trailLow, out double trailHigh)
		{
			trailLow = side > 0 ? pivot : double.NegativeInfinity;
			trailHigh = side < 0 ? pivot : double.PositiveInfinity;
		}

		public static TimeSpan Hhmm(int hhmm) { return new TimeSpan(hhmm / 100, hhmm % 100, 0); }
		public static bool ValidHhmm(int hhmm) { return hhmm >= 0 && hhmm <= 2359 && hhmm % 100 < 60; }

		/// <summary>Section 9 (I8): culture-invariant ET HH:mm.</summary>
		public static string Clock(TimeSpan t) { return t.ToString(@"hh\:mm", CultureInfo.InvariantCulture); }

		/// <summary>StartCalc validation of the strategy inputs (spec 20 section 8.1 ranges). Empty when every input is valid.</summary>
		public static List<string> InputProblems(int zoneMinLong, int zoneMinShort, int topLong, int topShort, double targetLong, double targetShort,
			int validLong, int validShort, int zoneStart, int zoneEnd, int newsExitMinutes, int noEntryMinutes)
		{
			var bad = new List<string>();
			if (zoneMinLong < MinZoneTicks || zoneMinLong > MaxZoneTicks) bad.Add("ZoneMinTicksLong(" + zoneMinLong + ") must be 2 to 40");
			if (zoneMinShort < MinZoneTicks || zoneMinShort > MaxZoneTicks) bad.Add("ZoneMinTicksShort(" + zoneMinShort + ") must be 2 to 40");
			if (topLong < MinTopTicks || topLong > MaxTopTicks) bad.Add("TopTicksLong(" + topLong + ") must be 0 to 8");
			if (topShort < MinTopTicks || topShort > MaxTopTicks) bad.Add("TopTicksShort(" + topShort + ") must be 0 to 8");
			if (double.IsNaN(targetLong) || double.IsInfinity(targetLong) || !(targetLong > 0)) bad.Add("TargetZoneLong(" + Num(targetLong) + ") must be > 0");
			if (double.IsNaN(targetShort) || double.IsInfinity(targetShort) || !(targetShort > 0)) bad.Add("TargetZoneShort(" + Num(targetShort) + ") must be > 0");
			if (validLong < MinValidBars || validLong > MaxValidBars) bad.Add("EntryValidBarsLong(" + validLong + ") must be 1 to 12");
			if (validShort < MinValidBars || validShort > MaxValidBars) bad.Add("EntryValidBarsShort(" + validShort + ") must be 1 to 12");
			bool endOk = ValidHhmm(zoneEnd) && zoneEnd > MinZoneEndExclusive && zoneEnd <= MaxZoneEnd;
			if (!endOk) bad.Add("ZoneEndHHMM(" + zoneEnd + ") must be a valid HHMM in (0945, 1400]");
			if (!ValidHhmm(zoneStart) || zoneStart < MinZoneStart || zoneStart >= zoneEnd) bad.Add("ZoneStartHHMM(" + zoneStart + ") must be a valid HHMM with 0935 <= value < ZoneEndHHMM(" + zoneEnd + ")");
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

	/// <summary>The day's PS-20 state (spec 20 section 4 steps 1-8, section 5 pending lifecycle, section 9 DAY line): m_open, the latched zone, the zone failure,
	/// the locked HL / LH trigger, the pending stop's life, the one attempt and the DAY counters.</summary>
	internal sealed class _Ps20Day
	{
		public DateTime Day { get; private set; }
		/// <summary>The open bar was seen (section 4 step 1): OpenTime is its close stamp (m_open, normally 09:31 ET).</summary>
		public bool Opened { get; private set; }
		public DateTime OpenTime { get; private set; }
		public bool Latched { get; private set; }
		/// <summary>The zone side (+1 low tail = long, -1 high tail = short, 0 no zone).</summary>
		public int Side { get; private set; }
		public double ZoneLow { get; private set; }
		public double ZoneHigh { get; private set; }
		public double DevVal { get; private set; }
		public double DevVah { get; private set; }
		/// <summary>The last Data1 bar in the profile (Bars.Time[1] at the latch).</summary>
		public DateTime ProfileThrough { get; private set; }
		/// <summary>The close time of the 5-minute bar on which the zone latched: pivots must have extremeTime strictly after it (I1).</summary>
		public DateTime LatchTime { get; private set; }
		public int Checks5m { get; private set; }
		public int HlOutsideBand { get; private set; }
		public bool Locked { get; private set; }
		public double Pivot { get; private set; }
		public DateTime PivotTime { get; private set; }
		public double Trigger { get; private set; }
		public double Stop { get; private set; }
		public double Target { get; private set; }
		public double RthExtreme { get; private set; }
		public bool Used { get; private set; }
		public bool Pending { get; private set; }
		/// <summary>The day is finished: no scan, no search, no pending stop (no-zone, zone-filled, a cancel, a skip at the arm or the fill).</summary>
		public bool Done { get; private set; }
		public int BarsSinceSend { get; private set; }
		/// <summary>The DAY line outcome (section 9); empty until the day ends one way or another.</summary>
		public string Result { get; private set; }

		public _Ps20Day() { Reset(); }

		public void Reset()
		{
			Day = OpenTime = ProfileThrough = LatchTime = PivotTime = DateTime.MinValue;
			Opened = Latched = Locked = Used = Pending = Done = false; Side = 0; Checks5m = HlOutsideBand = BarsSinceSend = 0;
			ZoneLow = ZoneHigh = DevVal = DevVah = Pivot = Trigger = Stop = Target = RthExtreme = double.NaN;
			Result = "";
		}

		/// <summary>A new trading day starts a fresh state; true when the day changed.</summary>
		public bool Roll(DateTime day)
		{
			if (day == Day) return false;
			Reset(); Day = day;
			return true;
		}

		/// <summary>Section 4 step 1 (B1): the first RTH value bar after 09:30 records m_open (its close stamp); the zone, signal and attempt start clear.</summary>
		public void Open(DateTime openBarTime) { Opened = true; OpenTime = openBarTime; }

		public double Mid { get { return (ZoneLow + ZoneHigh) / 2.0; } }
		public double Height { get { return ZoneHigh - ZoneLow; } }
		/// <summary>Scanning for the zone (opened, not latched, not done).</summary>
		public bool Scanning { get { return Opened && !Latched && !Done; } }
		/// <summary>Searching for the HL / LH (latched, not locked, not done).</summary>
		public bool Searching { get { return Latched && !Locked && !Done; } }
		/// <summary>The zone failure is live: latched and not done (searching, waiting for 09:45 or pending; the fill ends it).</summary>
		public bool FailureLive { get { return Latched && !Done; } }

		/// <summary>Section 4 step 2: latches the zone for the day (never re-scanned).</summary>
		public void Latch(int side, double low, double high, double val, double vah, DateTime profileThrough, DateTime latchTime)
		{
			Latched = true; Side = side; ZoneLow = low; ZoneHigh = high; DevVal = val; DevVah = vah; ProfileThrough = profileThrough; LatchTime = latchTime;
		}

		/// <summary>One post-latch 5-minute close checked before the fill (the DAY checks5m counter).</summary>
		public void Check5m() { if (FailureLive) Checks5m++; }
		/// <summary>An HL (LH) outside the entry band: the scan continues (I4).</summary>
		public void OutsideBand() { HlOutsideBand++; }

		/// <summary>Locks the first qualifying pivot's trigger, structural stop, target and session extreme (the search ends; the arm may wait for 09:45).</summary>
		public void Lock(double pivot, DateTime pivotTime, double trigger, double stop, double target, double rthExtreme)
		{
			Locked = true; Pivot = pivot; PivotTime = pivotTime; Trigger = trigger; Stop = stop; Target = target; RthExtreme = rthExtreme;
		}

		/// <summary>Ends the day with an outcome (no-zone, zone-filled, ...); a pending stop is cancelled by the host. The attempt is not touched.</summary>
		public void Finish(string result) { Pending = false; Done = true; if (Result.Length == 0) Result = result; }
		/// <summary>Arms the stop entry: the attempt is used here; the entry life counts from this send.</summary>
		public void Arm() { Used = true; Pending = true; BarsSinceSend = 0; }
		/// <summary>Uses the attempt without a resting stop (a gate, side-off, trigger-passed, no-target or a rejected plan at the arm).</summary>
		public void Spend(string result) { Used = true; Finish(result); }
		/// <summary>Cancels the pending stop (expiry, zone failure, trigger-passed, a gate, size-0, the fill-bar stop-out). The attempt stays used.</summary>
		public void Cancel(string result) { Used = true; Finish(result); }
		/// <summary>The pending stop filled.</summary>
		public void Filled() { Used = true; Finish("filled"); }
		/// <summary>A new closed 5-minute bar while the stop is pending (after the first send).</summary>
		public void FiveMinuteClose() { if (Pending) BarsSinceSend++; }

		/// <summary>The DAY outcome: the recorded result, else no-open (no RTH open bar), no-zone (not latched) or no-hl (latched, no qualifying pivot).</summary>
		public string Outcome()
		{
			if (Result.Length > 0) return Result;
			if (!Opened) return "no-open";
			if (!Latched) return "no-zone";
			return Locked ? "locked" : "no-hl";
		}
	}
}

#if !PS20_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _PS_20_SinglePrintInitiative : _VolumeProfileFuturesBase
	{
		// Spec 20 section 8.1: typed nested enums.
		public enum ESide { Both, LongOnly, ShortOnly }      // default Both (short side unconfirmed, locked section 14 item 5)
		public enum EPs20Depth { UpperHalf, TopOfZone }      // default UpperHalf (locked section 14 item 4)
		public enum EPs20Exit { ZoneTarget, Trail }          // default ZoneTarget (locked section 14 item 7)

		private const string ID = "PS-20";
		private const string RulesVersion = "spec20-rev1.2";
		private const int SignalDs = 2;                      // Data2 = 5-minute: pivots, the scan clock and the zone-failure closes

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public ESide Side { get; set; }
		[Input] public EPs20Depth EntryDepth { get; set; }
		[Input] public EPs20Exit ExitMode { get; set; }
		[Input] public int ZoneMinTicksLong { get; set; }
		[Input] public int ZoneMinTicksShort { get; set; }
		[Input] public int TopTicksLong { get; set; }
		[Input] public int TopTicksShort { get; set; }
		[Input] public double TargetZoneLong { get; set; }
		[Input] public double TargetZoneShort { get; set; }
		[Input] public int EntryValidBarsLong { get; set; }
		[Input] public int EntryValidBarsShort { get; set; }
		[Input] public int ZoneStartHHMM { get; set; }
		[Input] public int ZoneEndHHMM { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		public _PS_20_SinglePrintInitiative(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Side = ESide.Both; EntryDepth = EPs20Depth.UpperHalf; ExitMode = EPs20Exit.ZoneTarget;
			ZoneMinTicksLong = 4; ZoneMinTicksShort = 4;
			TopTicksLong = 2; TopTicksShort = 2;
			TargetZoneLong = 0.5; TargetZoneShort = 0.5;
			EntryValidBarsLong = 2; EntryValidBarsShort = 2;
			ZoneStartHHMM = 1000; ZoneEndHHMM = 1200;
			NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "PS"; } }

		private IOrderPriced m_leStp, m_seStp;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_cfgLogged, m_floorResolved;
		private int m_floorTicks;
		private readonly _Ps20Day m_day = new _Ps20Day();
		private DateTime m_paSeen = DateTime.MinValue;
		private DateTime m_open = DateTime.MinValue;          // section 4 step 1 (B1): the 09:31 open bar's close stamp, the range profile start

		// The last closed 5-minute Data2 bar (section 4 intra-bar step 1).
		private DateTime m_t5 = DateTime.MinValue;
		private double m_h5 = double.NaN, m_l5 = double.NaN, m_c5 = double.NaN;

		// Pending stop entry (spec 20 section 5).
		private bool m_armed;
		private int m_restQty;
		private double m_pWidened = double.NaN, m_sigHigh = double.NaN, m_sigLow = double.NaN;

		// Trade state.
		private bool m_inTrade;
		private int m_side, m_tradeQty;
		private DateTime m_fillTime = DateTime.MinValue;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR, m_trailLevel = double.NaN;

		protected override void Create()
		{
			base.Create();
			RangeProfiles.enabled = true;   // F-PROF: RangeProfile(1, m_open, Bars.Time[1]) for the developing RTH profile (spec 20 section 3)
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;   // M-PA: 5-minute pivots on Data2 (locked section 14 item 3)
			GxOrderPrefix = "PS20"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650)
			m_leStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "PS20LE", EOrderAction.Buy));
			m_seStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "PS20SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2;   // re-applied before base.StartCalc, which starts the engines (spec 20 section 3)
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _Ps20Rules.InputProblems(ZoneMinTicksLong, ZoneMinTicksShort, TopTicksLong, TopTicksShort, TargetZoneLong, TargetZoneShort,
				EntryValidBarsLong, EntryValidBarsShort, ZoneStartHHMM, ZoneEndHHMM, NewsExitMinutes, NoEntryMinutesBeforeFlat);
			if (bad.Count > 0)
			{
				string msg = ID + " invalid inputs: " + string.Join("; ", bad.ToArray());
				trace(ETraceLevel.Error, ID + " Error: " + msg);
				throw new ArgumentException(msg);   // spec 20 section 8.1: ZoneStartHHMM / ZoneEndHHMM (and every other range) are validated in StartCalc
			}
		}

		private void resetRun()
		{
			m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false;
			m_day.Reset(); m_paSeen = DateTime.MinValue; m_open = DateTime.MinValue;
			m_t5 = DateTime.MinValue; m_h5 = m_l5 = m_c5 = double.NaN;
			m_armed = false; m_restQty = 0; m_pWidened = double.NaN; m_sigHigh = m_sigLow = double.NaN;
			resetTrade();
		}

		private void resetTrade()
		{
			m_inTrade = false; m_side = 0; m_tradeQty = 0; m_fillTime = DateTime.MinValue;
			m_fill = 0; m_mfe = 0; m_mae = 0; m_oneR = 0; m_trailLevel = double.NaN;
		}

		// Coder 2026-11-22 (Analyst native retest of #152: entries filled after the flat-by cutoff): no entry order is sent on or after
		// the cutoff bar (session end minus 5 minutes, early-close aware) until 18:00 ET; an order sent on that bar would fill after the cutoff.
		// Coder 2026-11-22 (owner 22:50 CT): catalogue 2.1 "no new entries after 15:30" as the NoEntryMinutesBeforeFlat input (default 25; 0 = off).
		private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }   // #146 date-aware cutoff

		/// <summary>Spec 20 section 4 intra-bar order: (1) the new closed 5-minute Data2 bar flag; (2) GxMinutesToNews, GxInvalidate cleared when flat, exitBar;
		/// (3) the Data2 guard; (4) the zone scan, the zone failure, the signal, the pending stop and the entry, reusing the same new-bar flag.</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();
			bool new5 = readData2();                                  // (1) one new-bar flag for this Data1 bar
			DateTime et = ToEastern(Bars.Time[0]);
			TimeSpan closeEt = et.TimeOfDay;
			DateTime day = tradingDayKey(Bars.Time[0]);
			if (day != m_day.Day) newDay(day);
			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos);
			if (pos != 0) { track(); manage(); }
			else if (GxInvalidate) GxInvalidate = false;              // (2) no post-fill invalidation; cleared whenever flat (PS-07:632)
			GxMinutesToNews = minutesToNews();
			exitBar();
			if (pos != 0) { afterExitBar(); return; }
			if (m_inTrade) onFlat();
			// Spec 20 section 5: while flat, armed && !GxArmed = the resting stop filled and was stopped out on the same bar: the attempt is used, nothing re-arms.
			if (m_armed && !GxArmed) { m_armed = false; m_restQty = 0; m_day.Cancel("filled-stopped"); return; }
			if (!IsExist(2)) { logMissingData("Data2"); return; }     // (3) after exitBar (spec 20 section 2)
			setupBar(day, et, closeEt, new5);                         // (4)
		}

		/// <summary>Section 4 intra-bar step (1): a new closed 5-minute Data2 bar (M-MTF closed-bar rule through HtfClosedBar), read once per Data1 bar.</summary>
		private bool readData2()
		{
			if (!IsExist(2)) return false;
			DateTime t; double o, h, l, c, v;
			try { HtfClosedBar(SignalDs, 0, out t, out o, out h, out l, out c, out v); } catch (Exception) { return false; }
			if (t == m_t5) return false;
			m_t5 = t; m_h5 = h; m_l5 = l; m_c5 = c;
			return true;
		}

		/// <summary>A new trading day: the prior day's PS-20 DAY line, a fresh day state, and a stop still resting from the prior day is disarmed (a safety net).</summary>
		private void newDay(DateTime day)
		{
			dayLine();
			m_day.Roll(day); m_open = DateTime.MinValue;
			if (m_armed && GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
			m_armed = false; m_restQty = 0; m_pWidened = double.NaN; m_sigHigh = m_sigLow = double.NaN;
		}

		// ---- the setup (spec 20 section 4 steps 1-8, section 5a) ----

		/// <summary>Flat, Data2 present: the day open (B1), the zone scan (B3), the zone failure, the HL / LH lock, the 09:45 opening block, the pending stop.
		/// The PRICEACTION commit is consumed once per Data2 bar.</summary>
		private void setupBar(DateTime day, DateTime et, TimeSpan closeEt, bool new5)
		{
			_Pivot pv = newPivot();
			if (!m_day.Opened)
			{
				if (!_Ps20Rules.OpenBar(IsRthValueBarEt(et), closeEt, Session != null ? Session.rthOpen : 0)) return;
				m_open = Bars.Time[0]; m_day.Open(m_open);                 // m_open = the 09:31 bar's close stamp (B1), never the IsRth() 09:30 bar
			}
			if (m_day.Done) { if (m_day.Used) attemptUsed(day, pv); return; }
			bool today5 = new5 && tradingDayKey(m_t5) == day;
			TimeSpan et5 = today5 ? ToEastern(m_t5).TimeOfDay : TimeSpan.Zero;
			if (!m_day.Latched)
			{
				if (today5 && _Ps20Rules.InScanWindow(et5, ZoneStartHHMM, ZoneEndHHMM)) scanZone(et5);
				if (!m_day.Latched && _Ps20Rules.PastZoneEnd(closeEt, ZoneEndHHMM))
				{
					m_day.Finish("no-zone");
					logSkip("no-zone", "day " + m_day.Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ": no single-print zone of ZoneMinTicks(" + ZoneMinTicksLong + "/" + ZoneMinTicksShort + ") latched from ZoneStartHHMM(" + ZoneStartHHMM + ") through ZoneEndHHMM(" + ZoneEndHHMM + ") ET");
				}
				return;
			}
			int side = m_day.Side;
			if (today5)
			{
				m_day.FiveMinuteClose();                                   // the entry life counts 5-minute closes after the first send
				m_day.Check5m();
				if (_Ps20Rules.BeyondFarEdge(side, m_c5, m_day.ZoneLow, m_day.ZoneHigh)) { zoneFilled("5-minute close(" + _Ps20Rules.Num(m_c5) + ") at " + _Ps20Rules.Clock(et5) + " ET"); return; }
			}
			bool signalNow = false;
			if (pv != null && tradingDayKey(pv.confirmTime) == day)
			{
				EPs20Pivot k = _Ps20Rules.Classify(side, pv.isHigh, labelOf(pv), pv.extremeTime, m_day.LatchTime, pv.price, m_day.ZoneLow, m_day.ZoneHigh, EntryDepth == EPs20Depth.TopOfZone, side > 0 ? TopTicksLong : TopTicksShort, orderTick());
				if (k == EPs20Pivot.ZoneFilled) { zoneFilled("post-latch pivot " + (side > 0 ? "low(" : "high(") + _Ps20Rules.Num(pv.price) + ") at " + _Ps20Rules.Clock(ToEastern(pv.extremeTime).TimeOfDay) + " ET"); return; }
				if (m_day.Searching)
				{
					if (k == EPs20Pivot.OutsideBand) m_day.OutsideBand();   // I4: outside the band keeps scanning, never ends the day
					else if (k == EPs20Pivot.Signal) signalNow = lockSignal(pv);
				}
			}
			if (m_day.Pending) { pendingBar(day, closeEt); return; }
			if (m_day.Locked && !_Ps20Rules.OpeningBlock(closeEt)) armStop(day, closeEt);   // an HL locked before 09:45 arms on the first Data1 bar at or after 09:45
			if (signalNow && _Ps20Rules.OpeningBlock(closeEt) && traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, ID + " SIGNAL waits for the 09:45 ET opening block (bar " + _Ps20Rules.Clock(closeEt) + " ET)");
		}

		/// <summary>Section 4 step 2 (locked section 14 items 1-2, B3): on a 5-minute close in the scan window, today's RTH profile from m_open through the previous
		/// Data1 bar; the SinglePrints runs outside value give the long / short candidates; the one nearest to the Data1 close latches (never re-scanned).</summary>
		private void scanZone(TimeSpan et5)
		{
			if (m_open == DateTime.MinValue || Bars.CurrentBar < 2 || Bars.Time[1] < m_open) return;
			VpExtra dev = null;
			try { dev = RangeProfile(1, m_open, Bars.Time[1]); } catch (Exception) { dev = null; }
			if (dev == null || dev.crossesRoll) return;                  // null across a roll splice or when disabled: no zone
			List<double[]> longRuns = SinglePrints(dev, ZoneMinTicksLong), shortRuns = SinglePrints(dev, ZoneMinTicksShort);
			int side; double lo, hi;
			if (!_Ps20Rules.PickZone(longRuns, shortRuns, dev.val, dev.vah, Bars.Close[0], out side, out lo, out hi)) return;
			m_day.Latch(side, lo, hi, dev.val, dev.vah, Bars.Time[1], m_t5);
			if (traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, ID + " ZONE side(" + side + ") low(" + _Ps20Rules.Num(lo) + ") high(" + _Ps20Rules.Num(hi) + ") height(" + _Ps20Rules.Num(hi - lo) + ") devVal(" + _Ps20Rules.Num(dev.val) + ") devVah(" + _Ps20Rules.Num(dev.vah)
					+ ") profileThrough(" + _Ps20Rules.Clock(ToEastern(Bars.Time[1]).TimeOfDay) + ") latchTime(" + _Ps20Rules.Clock(et5) + ") close(" + _Ps20Rules.Num(Bars.Close[0]) + ") candidates(" + longRuns.Count + "/" + shortRuns.Count + ")");
		}

		/// <summary>The PRICEACTION commit on Data2, consumed once (m_paSeen): the new layer-0 pivot of the zone side (low for a long zone, high for a short), or null.</summary>
		private _Pivot newPivot()
		{
			_PriceActionEngine pa = null;
			try { pa = PriceActionEngine; } catch (Exception) { }
			if (pa == null || !pa.IsWarm || pa.LastBarTime == m_paSeen) return null;
			m_paSeen = pa.LastBarTime;
			if (m_day.Side > 0) return pa.NewPivotLow ? pa.LastLow(0) : null;
			if (m_day.Side < 0) return pa.NewPivotHigh ? pa.LastHigh(0) : null;
			return null;
		}

		private static EPs20PivotLabel labelOf(_Pivot pv) { return pv.label == EPivotLabel.HL ? EPs20PivotLabel.HL : pv.label == EPivotLabel.LH ? EPs20PivotLabel.LH : EPs20PivotLabel.Other; }

		/// <summary>Section 4 step 4 / 5a: the first HL (LH) in the band after the latch locks the trigger 1 tick beyond the confirming 5-minute bar, the stop
		/// 1 tick beyond the zone and the ZoneTarget from the session extreme on this bar (frozen). True when locked.</summary>
		private bool lockSignal(_Pivot pv)
		{
			int side = m_day.Side;
			double h, l;
			if (!confirmingBar(pv.confirmTime, out h, out l)) return false;
			m_sigHigh = h; m_sigLow = l;
			double tick = orderTick();
			bool lng = side > 0;   // GX spec rev 1.4 §4.14.4 steps 1, 2 and 5: the stop entry the harder way, the structural stop and the target away from it
			double trigger = roundPx(EPriceRole.StopEntry, lng, _Ps20Rules.Trigger(side, h, l, tick)), structural = roundPx(EPriceRole.Stop, lng, _Ps20Rules.ZoneStop(side, m_day.ZoneLow, m_day.ZoneHigh, tick));
			double rthExtreme = Session != null ? (side > 0 ? Session.rthHigh : Session.rthLow) : double.NaN;
			double target = roundPx(EPriceRole.Target, lng, _Ps20Rules.Target(side, rthExtreme, m_day.Height, side > 0 ? TargetZoneLong : TargetZoneShort));
			m_day.Lock(pv.price, pv.extremeTime, trigger, structural, target, rthExtreme);
			if (traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, ID + " SIGNAL side(" + side + ") pivotTime(" + _Ps20Rules.Clock(ToEastern(pv.extremeTime).TimeOfDay) + ") confirm(" + _Ps20Rules.Clock(ToEastern(pv.confirmTime).TimeOfDay) + ") pivot(" + _Ps20Rules.Num(pv.price)
					+ ") trigger(" + _Ps20Rules.Num(trigger) + ") stop(" + _Ps20Rules.Num(structural) + ") target(" + (ExitMode == EPs20Exit.ZoneTarget ? _Ps20Rules.Num(target) : "trail") + ") rthExtreme(" + _Ps20Rules.Num(rthExtreme)
					+ ") zone(" + _Ps20Rules.Num(m_day.ZoneLow) + "-" + _Ps20Rules.Num(m_day.ZoneHigh) + ") depth(" + EntryDepth + ")");
			return true;
		}

		/// <summary>The confirming 5-minute bar (the bar PRICEACTION committed): the closed bar read this Data1 bar, else Data2 bar 0 or 1 with that time.</summary>
		private bool confirmingBar(DateTime t, out double high, out double low)
		{
			high = low = double.NaN;
			if (m_t5 == t) { high = m_h5; low = m_l5; return true; }
			IInstrument d2 = BarsOfData(SignalDs);
			for (int k = 0; k <= 1 && k <= d2.CurrentBar; k++)
				if (d2.Time[k] == t) { high = d2.High[k]; low = d2.Low[k]; return true; }
			return false;
		}

		/// <summary>After the day's attempt: a later qualifying HL (LH) logs attempt-used.</summary>
		private void attemptUsed(DateTime day, _Pivot pv)
		{
			if (pv == null || !m_day.Latched || tradingDayKey(pv.confirmTime) != day) return;
			int side = m_day.Side;
			EPs20Pivot k = _Ps20Rules.Classify(side, pv.isHigh, labelOf(pv), pv.extremeTime, m_day.LatchTime, pv.price, m_day.ZoneLow, m_day.ZoneHigh, EntryDepth == EPs20Depth.TopOfZone, side > 0 ? TopTicksLong : TopTicksShort, orderTick());
			if (k != EPs20Pivot.Signal) return;
			logSkip("attempt-used", "side(" + side + ") " + (side > 0 ? "HL" : "LH") + "(" + _Ps20Rules.Num(pv.price) + ") confirmed " + _Ps20Rules.Clock(ToEastern(pv.confirmTime).TimeOfDay) + " ET after the day's one attempt");
		}

		/// <summary>Section 4 step 3 / 5a: a 5-minute close or a post-latch pivot beyond the far zone edge before the fill ends the day; a pending stop is cancelled.</summary>
		private void zoneFilled(string what)
		{
			bool pending = m_day.Pending;
			m_day.Finish("zone-filled");
			if (pending) { m_armed = false; m_restQty = 0; if (GxArmed) exitDisarm(); }
			logSkip("zone-filled", "side(" + m_day.Side + ") " + what + " beyond the far zone edge " + (m_day.Side > 0 ? "low(" + _Ps20Rules.Num(m_day.ZoneLow) : "high(" + _Ps20Rules.Num(m_day.ZoneHigh)) + ") before the fill"
				+ (pending ? ": pending stop cancelled" : m_day.Locked ? ": the locked trigger is not armed" : ": the day ends"));
		}

		/// <summary>Arms the stop entry on the first Data1 bar at or after 09:45 ET: side, gates, trigger-passed, no-target, the cost floor, the sizer; the attempt
		/// is used; exitPlan in the same CalcBar as the first Send.</summary>
		private void armStop(DateTime day, TimeSpan closeEt)
		{
			int side = m_day.Side;
			double trigger = m_day.Trigger, structural = m_day.Stop, target = m_day.Target;
			var ctx = new Dictionary<string, string> { { "pivot", _Ps20Rules.Num(m_day.Pivot) }, { "zoneLow", _Ps20Rules.Num(m_day.ZoneLow) }, { "zoneHigh", _Ps20Rules.Num(m_day.ZoneHigh) }, { "rthExtreme", _Ps20Rules.Num(m_day.RthExtreme) },
				{ "target", ExitMode == EPs20Exit.ZoneTarget ? _Ps20Rules.Num(target) : "trail" }, { "exitMode", ExitMode.ToString() }, { "depth", EntryDepth.ToString() }, { "bar", _Ps20Rules.Clock(closeEt) } };
			if (sideOff(side)) { m_day.Spend("side-off"); logSkip("side-off", "side(" + side + ") blocked by Side(" + Side + "): the locked trigger is not armed, attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			string g = gateKey(day);
			if (g != null) { m_day.Spend(g); logSkip(g, "side(" + side + ") " + gateDetail(g, day) + ": the locked trigger is not armed, attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			if (_Ps20Rules.TriggerPassed(side, Bars.Close[0], trigger)) { m_day.Spend("trigger-passed"); logSkip("trigger-passed", "side(" + side + ") close(" + _Ps20Rules.Num(Bars.Close[0]) + ") already " + (side > 0 ? "at or above" : "at or below") + " the trigger(" + _Ps20Rules.Num(trigger) + ") at the first send: no stop, attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			if (ExitMode == EPs20Exit.ZoneTarget && !_Ps20Rules.TargetOk(side, target, trigger, orderTick())) { m_day.Spend("no-target"); logSkip("no-target", "side(" + side + ") target(" + _Ps20Rules.Num(target) + ") = rthExtreme(" + _Ps20Rules.Num(m_day.RthExtreme) + ") " + (side > 0 ? "+ " : "- ") + _Ps20Rules.Num(side > 0 ? TargetZoneLong : TargetZoneShort) + " x zone height(" + _Ps20Rules.Num(m_day.Height) + ") not at least 1 tick " + (side > 0 ? "above" : "below") + " the planned entry(" + _Ps20Rules.Num(trigger) + "): attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			if (!_Ps20Rules.StopOk(side, trigger, structural, orderTick())) { m_day.Spend("plan-rejected"); logSkip("plan-rejected", "side(" + side + ") trigger(" + _Ps20Rules.Num(trigger) + ") stop(" + _Ps20Rules.Num(structural) + ") on the wrong side" + (double.IsNaN(structural) || double.IsInfinity(structural) ? " risk$/ct(n/a: no stop)" : !(side * (trigger - structural) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _Ps20Rules.Num(Math.Abs(trigger - structural) * bpv()) + ")") + ": attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, side > 0, _Ps20Rules.Widen(side, trigger, structural, m_floorTicks * orderTick()));   // GX spec rev 1.4 §4.14.4 step 3: re-rounded, only further from the entry
			int q = proposeSize(side, trigger, structural, widened);
			m_day.Arm();   // the attempt is used here; the entry life counts from this first send
			if (q < 1) { m_day.Cancel("size-0"); sizeZero(side, trigger, widened); signal(side, trigger, widened, ctx, false); return; }
			m_pWidened = widened; m_restQty = 0;
			if (!sendStop(q)) return;
			armed(side > 0 ? "PS20LE" : "PS20SE", side, trigger, structural, m_pWidened, q, ctx);
		}

		/// <summary>A closed Data1 bar while the stop is pending (fill check and zone failure already done): expiry after EntryValidBars 5-minute closes,
		/// trigger-passed on the resend (I3), the side and gates, then proposeSize and the resend (exitPlan again whenever q != m_restQty || !GxArmed).</summary>
		private void pendingBar(DateTime day, TimeSpan closeEt)
		{
			int side = m_day.Side, valid = side > 0 ? EntryValidBarsLong : EntryValidBarsShort;
			if (_Ps20Rules.Expired(m_day.BarsSinceSend, valid)) { cancelPending("expired", "side(" + side + ") stop(" + _Ps20Rules.Num(m_day.Trigger) + ") not filled within EntryValidBars(" + valid + ") 5-minute closes of the first send (bar " + _Ps20Rules.Clock(closeEt) + " ET): pending stop cancelled"); return; }
			if (_Ps20Rules.TriggerPassed(side, Bars.Close[0], m_day.Trigger)) { cancelPending("trigger-passed", "side(" + side + ") close(" + _Ps20Rules.Num(Bars.Close[0]) + ") " + (side > 0 ? "at or above" : "at or below") + " the unfilled trigger(" + _Ps20Rules.Num(m_day.Trigger) + "): not re-sent, pending stop cancelled"); return; }
			if (sideOff(side)) { cancelPending("side-off", "side(" + side + ") blocked by Side(" + Side + "): pending stop cancelled"); return; }
			string g = gateKey(day);
			if (g != null) { cancelPending(g, "side(" + side + ") " + gateDetail(g, day) + ": pending stop cancelled, attempt used"); return; }
			int q = proposeSize(side, m_day.Trigger, m_day.Stop, m_pWidened);
			if (q < 1) { cancelPending("size-0", "side(" + side + ") pending stop(" + _Ps20Rules.Num(m_day.Trigger) + ") risk$/ct(" + _Ps20Rules.Num(Math.Abs(m_day.Trigger - m_pWidened) * bpv()) + ") sizer q 0 (see the SIZE line for the binding cap): stop cancelled, attempt used"); return; }
			sendStop(q);
		}

		/// <summary>exitPlan when the quantity changed or GX is not armed, then the stop Send through the entry cut-off.</summary>
		private bool sendStop(int q)
		{
			int side = m_day.Side;
			string name = side > 0 ? "PS20LE" : "PS20SE";
			double trigger = m_day.Trigger;
			if (q != m_restQty || !GxArmed)
			{
				configureGx(trigger, m_day.Target);
				double gxStop = exitPlan(side > 0, trigger, m_day.Stop, q, market(m_day.Stop), name);
				if (double.IsNaN(gxStop)) { cancelPending("plan-rejected", "side(" + side + ") GX exitPlan rejected the plan"); return false; }
				m_pWidened = gxStop; m_restQty = q;
				GxTrailLow = double.NegativeInfinity; GxTrailHigh = double.PositiveInfinity;   // EX-05 (PS-25:822): no BarExtreme move until a confirmed pivot after the fill
			}
			m_armed = true;
			if (side > 0) (entryOpen() ? m_leStp : null)?.Send(trigger, q);
			else (entryOpen() ? m_seStp : null)?.Send(trigger, q);
			return true;
		}

		/// <summary>Cancels the resting stop (not re-sent from this bar), disarms GX and logs the reason. The attempt stays used.</summary>
		private void cancelPending(string key, string detail)
		{
			m_day.Cancel(key);
			m_armed = false; m_restQty = 0;
			if (GxArmed) exitDisarm();
			logSkip(key, detail);
		}

		private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }   // spec 20 section 4 step 7 / section 7 (PS-24:763)

		/// <summary>The entry gates of spec 20 section 4 step 7 (roll window, EventBlackout, news window, cut-off): null when open, else the skip key.</summary>
		private string gateKey(DateTime day)
		{
			if (rollDay(day)) return "roll-window";
			if (EventBlackout) return "event-blackout";
			if (newsWindow()) return "news";
			if (!entryOpen()) return "cutoff";
			return null;
		}

		private string gateDetail(string key, DateTime day)
		{
			TimeSpan et = ToEastern(Bars.Time[0]).TimeOfDay;
			if (key == "roll-window") return "trading day " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " is a roll-window day (G0-c)";
			if (key == "event-blackout") return "tier-1 blackout -2/+10 at " + _Ps20Rules.Clock(et) + " ET";
			if (key == "news") return "minutesTo(" + _Ps20Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + ")";
			return "bar " + _Ps20Rules.Clock(et) + " ET at or after the entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + ")";
		}

		private bool sideOff(int side) { return _Ps20Rules.SideOff(side, Side != ESide.ShortOnly, Side != ESide.LongOnly); }

		// ---- GX (spec 20 section 5) ----

		private void configureGx(double plannedEntry, double target)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			if (ExitMode == EPs20Exit.Trail)
			{
				GxConfig.TargetMode = ETargetMode.None; GxConfig.T1Value = 0; GxConfig.FinalTargetValue = 0;
				GxConfig.TrailMode = ETrailMode.BarExtreme; GxConfig.TrailStart = ETrailStart.Immediately;   // EX-05 under confirmed 5-minute HLs (spec 11 section 5)
			}
			else
			{
				GxConfig.TargetMode = ETargetMode.SingleTarget; GxConfig.T1Value = 0;
				GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);   // rthHigh + TargetZone x zone height from the planned entry
				GxConfig.TrailMode = ETrailMode.None;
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
			m_fill = StrategyInfo.AvgEntryPrice; m_fillTime = Bars.Time[0];
			m_mfe = 0; m_mae = 0; m_netAtEntry = NetProfit;
			if (double.IsNaN(GxTrailLow)) { GxTrailLow = double.NegativeInfinity; GxTrailHigh = double.PositiveInfinity; }
		}

		private void track()
		{
			double hi = Bars.High[0], lo = Bars.Low[0];
			if (m_side > 0) { m_mfe = Math.Max(m_mfe, hi - m_fill); m_mae = Math.Max(m_mae, m_fill - lo); }
			else { m_mfe = Math.Max(m_mfe, m_fill - lo); m_mae = Math.Max(m_mae, hi - m_fill); }
		}

		/// <summary>While in position, before exitBar: the trail levels stay -/+ infinity until a pivot (NaN would trail the bar low, PS-25:953); the EX-05 trail in the Trail cell.</summary>
		private void manage()
		{
			if (double.IsNaN(GxTrailLow)) { GxTrailLow = double.NegativeInfinity; GxTrailHigh = double.PositiveInfinity; }
			if (ExitMode == EPs20Exit.Trail) ex05();
		}

		/// <summary>EX-05 (PS-25 wiring): a newly confirmed 5-minute HL (long) / LH (short) whose extreme is after the fill bar sets GxTrailLow / GxTrailHigh to
		/// the raw pivot price; GX BarExtreme moves the stop one tick past it (no extra tick here).</summary>
		private void ex05()
		{
			_PriceActionEngine pa = null;
			try { pa = PriceActionEngine; } catch (Exception) { }
			if (pa == null || !pa.IsWarm) return;
			_Pivot pv = m_side > 0 ? (pa.NewPivotLow ? pa.LastLow(0) : null) : (pa.NewPivotHigh ? pa.LastHigh(0) : null);
			if (pv == null || !_Ps20Rules.Ex05Pivot(m_side, pv.isHigh, labelOf(pv), pv.extremeTime, m_fillTime)) return;
			double lo, hi; _Ps20Rules.Ex05Level(m_side, pv.price, out lo, out hi);
			GxTrailLow = lo; GxTrailHigh = hi;
			if (pv.price != m_trailLevel && journalOn()) trace(ETraceLevel.Journal, ID + " TRAIL side(" + m_side + ") ex05-" + (m_side > 0 ? "HL" : "LH") + "(" + _Ps20Rules.Num(pv.price) + ")");
			m_trailLevel = pv.price;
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
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Ps20Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") plannedR$(" + _Ps20Rules.Num(rDollars) + ") pnl$(" + _Ps20Rules.Num(pnl) + ")");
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

		/// <summary>Section 9: exactly one PS-20 DAY line per trading day with an RTH open bar, written when the next trading day starts (replaces the port's chkDay()).</summary>
		private void dayLine()
		{
			if (m_day.Day == DateTime.MinValue || !m_day.Opened || !traceOn(ETraceLevel.Info)) return;
			string zone = m_day.Latched ? (m_day.Side > 0 ? "L " : "S ") + _Ps20Rules.Num(m_day.ZoneLow) + "-" + _Ps20Rules.Num(m_day.ZoneHigh) + " @" + _Ps20Rules.Clock(ToEastern(m_day.LatchTime).TimeOfDay) : "none";
			trace(ETraceLevel.Info, ID + " DAY day(" + m_day.Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ") zone(" + zone + ") checks5m(" + m_day.Checks5m + ") hlOutsideBand(" + m_day.HlOutsideBand + ") result(" + m_day.Outcome() + ")");
		}

		private void armed(string name, int side, double entry, double structural, double widened, int q, Dictionary<string, string> ctx)
		{
			signal(side, entry, widened, ctx, true);
			if (!journalOn()) return;
			journalArm(name, entry, widened, ExitMode == EPs20Exit.ZoneTarget ? m_day.Target : double.NaN, ctx);
			trace(ETraceLevel.Journal, ID + " ARM " + name + " side(" + side + ") entry(" + _Ps20Rules.Num(entry) + ") stop(" + _Ps20Rules.Num(structural) + ") widenedStop(" + _Ps20Rules.Num(widened) + ") target("
				+ (ExitMode == EPs20Exit.ZoneTarget ? _Ps20Rules.Num(m_day.Target) : "trail") + ") qty(" + q + ") R$(" + _Ps20Rules.Num(q * Math.Abs(entry - widened) * bpv()) + ") floorTicks(" + m_floorTicks
				+ ") validBars(" + (side > 0 ? EntryValidBarsLong : EntryValidBarsShort) + " x 5m)" + (side < 0 ? " short side unconfirmed" : ""));
		}

		private void sizeZero(int side, double entry, double widened)
		{
			logSkip("size-0", "side(" + side + ") stop entry(" + _Ps20Rules.Num(entry) + ") widenedStop(" + _Ps20Rules.Num(widened) + ") risk$/ct(" + _Ps20Rules.Num(Math.Abs(entry - widened) * bpv()) + ") (see the SIZE line for the binding cap): attempt used");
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
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") entryDepth(" + EntryDepth + ") exitMode(" + ExitMode + ") zoneMinTicks(" + ZoneMinTicksLong + "/" + ZoneMinTicksShort + ") topTicks(" + TopTicksLong + "/" + TopTicksShort
				+ ") targetZone(" + _Ps20Rules.Num(TargetZoneLong) + "/" + _Ps20Rules.Num(TargetZoneShort) + ") validBars(" + EntryValidBarsLong + "/" + EntryValidBarsShort + ") zoneStart(" + ZoneStartHHMM + ") zoneEnd(" + ZoneEndHHMM
				+ ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ") signal(Data2 5-minute, RTH RangeProfile on Data1) session(flat-by 15:55 ET, cut-off " + NoEntryMinutesBeforeFlat + " min) newsExitMin("
				+ (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off") + ") sizing(" + SizingMode + " risk " + _Ps20Rules.Num(RiskPct) + ") family(" + PortfolioFamily + ") short(unconfirmed)");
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
