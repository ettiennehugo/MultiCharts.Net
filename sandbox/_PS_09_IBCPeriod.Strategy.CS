// ## 1. Identity
// Catalogue ID: PS-09
// ID mapping: PS-09 -> _PS_09_IBCPeriod.Strategy.CS (class _PS_09_IBCPeriod).
// Name: PS-09 IB C-period failure -> IB midpoint
// Header version: 2
// Rules version: specs/strategies/19-ps-09-ib-c-period-failure.md Rev 1.2 (locked 2026-12-27). Full-spec rebuild in place of the 2026-11-15 sandbox port.
// Study class: _PS_09_IBCPeriod
// File: sandbox/_PS_09_IBCPeriod.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/19-ps-09-ib-c-period-failure.md Rev 1.2 (catalogue PS-09, PS-08, DV-23, sections 2.1-2.3, 2.6; programme overview sections 3-8).
// Taken from the source: the C period (the closed 30-minute Data2 bar stamped RthStart + 90 min, 11:00 ET) trades at least pen beyond the IB
// (pen = DeltaTicks x tick, or PenIb x IB range rounded up to whole ticks, at least 1 tick) and closes strictly back inside the IB; a sell-stop 1 tick
// under the C bar (upside failure; the long mirror is a buy-stop 1 tick above the C bar after a downside failure) valid until 12:00 ET and cancelled on a
// Data1 close beyond the C bar's stop-side extreme; stop C high + 1 tick (long: C low - 1 tick) widened to the cost floor; target the IB midpoint (sweep:
// the opposite IB edge); a 13:30 ET clock exit through GxInvalidate; flat by 15:55 ET.
// Research assumption: none beyond the locked spec 19 section 14 decisions (all eight locked by Ettienne 2026-12-27).
// The port (Gate, ExitMode EGxPreset, honorExit, hostGate / entryCutoff, sandboxBook / RestingEntry, nativeAtr, the 150-minute TimeStopMinutes) is replaced
// by this rebuild; the file and class name are kept (spec 19 section 14 item 8).
//
// ## 3. Hypothesis
// Mechanism: breakout buyers in the C period (10:30-11:00 ET, the first 30 minutes after the IB) are trapped when the C period trades beyond the IB but
// closes back inside it; their exits push price back toward the IB midpoint (catalogue PS-09; a hypothesis, evidence B (0)).
// Link: specs/strategies/19-ps-09-ib-c-period-failure.md section 1. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: on the Data1 bar where the closed Data2 bar stamped 11:00 ET (RthStart + 90 min) is first seen (HtfClosedBar, M-MTF closed-bar rule), once per
// session: the IB (Session.ibHigh / ibLow, ibComplete and IbRange > 0) is read, pen is computed per side, and the C bar is tested: upside failure (short)
// cHigh >= IBH + pen and IBL < cClose < IBH; downside failure (long) cLow <= IBL - pen and IBL < cClose < IBH; both on one bar skips (both-sides).
// The stop entry is armed on that bar (trigger locked) and re-sent on every closed Data1 bar while pending.
// Management: none from the host beyond the 13:30 ET clock exit (GxInvalidate before exitBar); no break-even, no trail, no adds.
// Exit: GX stop PS09LS / PS09SS, target PS09LT / PS09ST, market exits PS09LX / PS09SX (the 13:30 time stop as INVALIDATE, flat by 15:55 ET, news exit when
// NewsExitMinutes > 0). The host sends no exit order of its own; exitPlan is called in the same CalcBar as the first stop Send.
//
// ## 5. Timing
// Signal evaluated: closed Data1 bars only. CalcBar returns unless Bars.Status is EBarState.Close. Intra-bar order (spec 19 section 4): (1) the Data1 ET close
// time; (2) in position at or after TimeStopHHMM set GxInvalidate = true, flat GxInvalidate = false; (3) GxMinutesToNews = minutesToNews() and exitBar;
// (4) the Data2 guard, the C-bar evaluation, the pending-stop logic and the entry.
// Order sent: stop PS09SE / PS09LE on the C-bar evaluation bar (11:00 ET), re-sent on every closed Data1 bar while pending through EntryEndHHMM (12:00 ET).
// Can fill: a later Data1 bar for the resting stop (a stop re-sent on the 12:00 bar may fill on 12:01). IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: one attempt per session (one C period). The attempt is used when the stop entry is first armed, or by a size-0, no-target, side-off or gate
// skip on the evaluation bar.
// Same session after a stop: no. A cancelled or expired stop does not give the attempt back.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; NQ as correlated replication (catalogue PS-09, programme overview section 6 item 8). Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 30-minute. Data3 = 1-day (AdvDataStream).
// Data1: @ES 1-minute, 24h Globex template, dxFeed continuous unadjusted. Tests use data through 2024-12-31 only.
// Data2: the same instrument on 30-minute bars (same symbol and template, so a bar is stamped 11:00 ET). CalcBar reads the closed Data2 bar stamped
// RthStart + 90 minutes (the C period, 10:30-11:00 ET) through HtfClosedBar. Required: no Data2 logs the missing series (after exitBar, so an open trade keeps GX)
// and trades nothing.
// Further series: a 1-day series as Data3 for ThreeCap only (the research chart sets AdvDataStream = 3; the input default stays 0 = not set). No M-DAILY.
// Warmup: the day's IB (Session.ibComplete, IbRange > 0); no profile, average or daily engine.
//
// ## 9. Entry and filters
// All of these must be true: the IB complete with a positive range, the 11:00 ET C bar seen, a one-sided failure (pen beyond one IB edge and the close strictly
// inside the IB), the Side input allows the side, not a roll-window day (IsRollWindow(day) || rollOn(1)), no EventBlackout, not inside the NewsExitMinutes
// window, the entry cut-off open, the attempt unused, the target at least 1 tick beyond the planned entry and a sizer q of at least 1.
// Skip when: ib-not-ready, no-c-bar, no-failure, both-sides, no-target, expired, invalidated, roll-window, news, event-blackout, cutoff, side-off, size-0,
// attempt-used, plan-rejected (rate-limited Info lines through logSkip, each naming the condition).
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, entry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview section 7.8.1), or FixedContracts
// in the mechanics mode, on the arming bar and every pending bar.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips
// with a rate-limited size-0 line, never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: PS09LE / PS09SE (stop, Contracts.UserSpecified with q in Send).
// Exit orders: GX only (prefix PS09): PS09LS / PS09SS stop, PS09LT1 / PS09ST1 (unused with SingleTarget), PS09LT / PS09ST target, PS09LX / PS09SX market exits
// (time stop, flat-by, news), PS09LF / PS09SF protective stops. The host creates no exit orders.
// Fill assumption: a stop rests until filled, cancelled or expired. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: at or after TimeStopHHMM ET the host sets GxInvalidate; then GxMinutesToNews = minutesToNews() and exitBar on every closed Data1 bar.
// GxInvalidate is cleared whenever flat. No break-even, no trail, no partial, no adds.
//
// ## 13. Exits
// Hard stop: the C-bar high + 1 tick (long: the C-bar low - 1 tick), widened to optionalCostFloor(1) ticks from the planned entry when shorter; GX EntryProvided.
// Target: TargetMode IbMid: (IBH + IBL) / 2; OppositeEdge: IBL for a short, IBH for a long. GX SingleTarget, FinalTargetUnit Points, FinalTargetValue =
// |target - planned entry|; no-target skip when not at least 1 tick beyond the planned entry. A fill that gaps past the target is left to GX.
// Time exit: 13:30 ET (TimeStopHHMM) through GxInvalidate (GX INVALIDATE, logged TIME); flat by 15:55 ET safety net (GxConfig.SessionExit = FlatBy,
// FlatByHHMM = -1, early-close aware; never 1330, which would move the entry cut-off); TimeStopBars / TimeStopMinutes / MaxHoldDays 0. No overnight hold.
// Invalidation: before the fill, expiry after EntryEndHHMM, a Data1 close beyond the C bar's stop-side extreme (short: close > cHigh; long: close < cLow),
// a gate or size-0 cancels the pending stop (exitDisarm when GxArmed, logged). No post-fill invalidation exit other than the time stop.
//
// ## 14. Regimes
// Suitable: balanced days whose C period probes beyond the IB and fails back inside.
// Unsuitable: trend days (no filter by design, locked item 6; the 13:30 exit and the structural stop bound the loss), roll-window days, tier-1 news windows.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "PS").
// Engines enabled: F-SESS (Session.ibHigh / ibLow / ibComplete / IbRange, sessionClock, tradingDayKey), M-MTF (HtfClosedBar on Data2), M-EVENT (T1 -2/+10),
// M-INSTR (cost floor), embedded GX. No profile, M-DAILY or PRICEACTION engine.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10 (no flatten). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; the C bar is read only once closed (HtfClosedBar, M-MTF closed-bar rule).
// Repaint: Not applicable (closed bars only).
// Survivorship: Not applicable
// Rolls: no entry on a roll-window day (IsRollWindow(day) || rollOn(1)); continuous unadjusted data. PS-09 reads no prior profile, so no splice test is needed.
// Data quality: the day state, the IB and the locked trigger live in member variables, never deep Bars[k] reads. A Data2 template whose 30-minute bars are not
// stamped on the hour / half hour never shows an 11:00 bar (no-c-bar on every day): use the 24h Globex template on Data2.
// Other: on a 13:00 ET early close the flat-by is 12:55 ET and the entry cut-off 12:30 ET, so the 12:00 pending window still fits; the 13:30 time stop never fires there.
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core is fixed; the registered sweep is Penetration {Delta, IbFraction 0.25} x TargetMode {IbMid, OppositeEdge} (4 cells).
//
// Input: Side
// Purpose: direction filter (spec 19 section 4 step 8; locked section 14 item 7).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly drops the short (upside failure) setup, ShortOnly the long (downside failure) setup; a blocked side logs side-off at the arm and uses the day's attempt.
// Interactions: the C bar gives at most one side per day (a both-sides bar is skipped first); Side only removes it. The CBAR line is still written.
// Fixed or research-tuned: fixed
//
// Input: Penetration
// Purpose: how far beyond the IB the C bar must trade (spec 19 section 4 step 3; locked section 14 item 1).
// Default: Delta
// Units: enum EPs09Pen { Delta, IbFraction }
// Range: Delta, IbFraction
// Effect: Delta uses pen = DeltaTicksLong / DeltaTicksShort x tick; IbFraction uses pen = Math.Max(1, Math.Ceiling(PenIb x IB range / tick)) x tick (whole ticks, at least 1).
// Interactions: DeltaTicksLong / DeltaTicksShort (Delta) or PenIbLong / PenIbShort (IbFraction); the close-back-inside test does not depend on it.
// Fixed or research-tuned: research-tuned (sweep axis {Delta, IbFraction 0.25})
//
// Input: TargetMode
// Purpose: the target (spec 19 section 5).
// Default: IbMid
// Units: enum EPs09Target { IbMid, OppositeEdge }
// Range: IbMid, OppositeEdge
// Effect: IbMid targets (IBH + IBL) / 2; OppositeEdge targets IBL for a short and IBH for a long, through a GX SingleTarget in points from the planned entry.
// Interactions: the no-target skip (target not at least 1 tick beyond the planned entry) is tested against the chosen target.
// Fixed or research-tuned: research-tuned (sweep axis {IbMid, OppositeEdge})
//
// Input: DeltaTicksLong
// Purpose: the long (downside failure) penetration in the Delta cell (spec 19 section 4 step 3 / 5a; catalogue 2.1 delta floor).
// Default: 2
// Units: ticks
// Range: 1 or more (0 or less is invalid: an Error line, no trades this run)
// Effect: a downside failure needs cLow <= IBL - DeltaTicksLong x tick (exactly that level qualifies, one tick less deep does not).
// Interactions: used only when Penetration = Delta.
// Fixed or research-tuned: fixed (catalogue 2.1 floor)
//
// Input: DeltaTicksShort
// Purpose: the short (upside failure) penetration in the Delta cell (spec 19 section 4 step 3; catalogue 2.1 delta floor).
// Default: 2
// Units: ticks
// Range: 1 or more (0 or less is invalid: an Error line, no trades this run)
// Effect: an upside failure needs cHigh >= IBH + DeltaTicksShort x tick (exactly that level qualifies, one tick less does not).
// Interactions: used only when Penetration = Delta.
// Fixed or research-tuned: fixed (catalogue 2.1 floor)
//
// Input: PenIbLong
// Purpose: the long (downside failure) penetration in the IbFraction cell (spec 19 section 4 step 3, I6).
// Default: 0.25
// Units: fraction of the IB range, 0 to 1 with 1 = 100% (not 0 to 100)
// Range: greater than 0 and at most 1 (outside is invalid: an Error line, no trades this run)
// Effect: pen = Math.Max(1, Math.Ceiling(PenIbLong x IB range / tick)) x tick, e.g. ES IB 9.75 points x 0.25 = 2.4375 -> 10 ticks = 2.50 points.
// Interactions: used only when Penetration = IbFraction.
// Fixed or research-tuned: research-tuned (sweep cell 0.25)
//
// Input: PenIbShort
// Purpose: the short (upside failure) penetration in the IbFraction cell (spec 19 section 4 step 3, I6).
// Default: 0.25
// Units: fraction of the IB range, 0 to 1 with 1 = 100% (not 0 to 100)
// Range: greater than 0 and at most 1 (outside is invalid: an Error line, no trades this run)
// Effect: pen = Math.Max(1, Math.Ceiling(PenIbShort x IB range / tick)) x tick, rounded up to whole ticks, at least 1 tick.
// Interactions: used only when Penetration = IbFraction.
// Fixed or research-tuned: research-tuned (sweep cell 0.25)
//
// Input: EntryEndHHMM
// Purpose: the last bar on which the stop is sent or re-sent (spec 19 section 5; locked section 14 item 4).
// Default: 1200 (12:00 ET)
// Units: ET HHMM of the Data1 bar close time
// Range: a valid HHMM with 1100 < value and value < TimeStopHHMM (outside is invalid: an Error line, no trades this run)
// Effect: the pending stop is cancelled (expired) on the first Data1 bar closing after it; a stop re-sent on the EntryEndHHMM bar may fill on the next bar.
// Interactions: must be before TimeStopHHMM; the C-extreme cancel and the gates also cancel the stop.
// Fixed or research-tuned: fixed
//
// Input: TimeStopHHMM
// Purpose: the clock time stop (spec 19 section 5; catalogue PS-09 13:30; locked section 14 item 5).
// Default: 1330 (13:30 ET)
// Units: ET HHMM of the Data1 bar close time
// Range: a valid HHMM with 1100 < value < 1530 (outside is invalid: an Error line, no trades this run)
// Effect: on the first closed Data1 bar at or after this time in position the host sets GxInvalidate before exitBar; GX exits at market next bar (logged TIME).
// Interactions: must be after EntryEndHHMM; the 15:55 ET flat-by (12:55 ET on an early close) exits first when earlier.
// Fixed or research-tuned: fixed (catalogue PS-09)
//
// Input: NewsExitMinutes
// Purpose: the pre-release exit and entry block (programme overview section 7.6).
// Default: 0 (off)
// Units: minutes before a tier-1 release
// Range: 0 to 120 (outside is invalid: an Error line, no trades this run)
// Effect: GX exits an open trade within NewsExitMinutes of a tier-1 release; no stop is sent or re-sent inside that window (news skip).
// Interactions: the event calendar (enabled in Create); EventBlackout -2/+10 blocks entries independently.
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: entry cut-off before the flat-by (catalogue 2.1 "no new entries after 15:30").
// Default: 25 minutes
// Units: minutes
// Range: 0 or more (0 = off; a negative value is invalid: an Error line, no trades this run)
// Effect: no entry order is sent when its fill bar would end within this many minutes of the date-aware flat-by cutoff; the 11:00-12:00 entry window is far from it on normal days.
// Interactions: GxConfig.FlatByHHMM -1 (15:55 ET, early-close aware: 12:55 ET flat-by and 12:30 ET cut-off on a 13:00 ET close).
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview section 7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset.
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1; AdvDataStream 0 or a Data index.
// Effect: sets the entry size through proposeSize(side, entry, structuralStop, widenedStop). ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: on the 1-minute + 30-minute research chart the daily series is Data3 (AdvDataStream = 3); in Portfolio Trader the caps use pm.book and the MM may lower or deny q (M-PORT); q < 1 skips (size-0), never a forced 1.
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-11-15 (kept for the 2026-12-27 rebuild). No result for this file has been read.
// catalogue-default: judge this file by its catalogue kill (<= 0 R against K-FL on the IB edges; a marginal result is queued for the trapped-trader round), catalogue section 2.3. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/Ps09Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified.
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
// journalArm name: PS09LE / PS09SE.
// logSignal tag: PS-09
// Skip / flatten lines: PS-09 CFG / CBAR / SIGNAL / ARM / TIME-STOP / EXIT, and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the CFG / CBAR / SIGNAL and skip lines). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together,
// also rename the internal _Ps09Rules and _Ps09Day.
// The pure rules (_Ps09Rules, _Ps09Day) compile off-MC under PS09_OFFMC for tests/Ps09Tests; the strategy class is behind #if !PS09_OFFMC.
// No sandbox file derives from this class.
// IOG is disabled.


using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>PS-09 rules that do not touch MultiCharts (spec 19 sections 4, 5, 5a, 8, 9). tests/Ps09Tests compiles this file with PS09_OFFMC.</summary>
	internal static class _Ps09Rules
	{
		/// <summary>The C period ends RthStart + 90 minutes (11:00 ET); a missing C bar is declared on the first RTH Data1 bar 5 minutes later (11:05 ET).</summary>
		public static readonly TimeSpan CBarOffset = TimeSpan.FromMinutes(90), NoCBarGrace = TimeSpan.FromMinutes(5);
		public const int MinTimeHhmm = 1100, MaxTimeStopHhmm = 1530, MaxNewsExitMinutes = 120;

		/// <summary>Section 3: the ET close time of the C-period Data2 bar, RthStart + 90 minutes.</summary>
		public static TimeSpan CBarEnd(TimeSpan rthStart) { return rthStart + CBarOffset; }

		/// <summary>Section 3: a closed Data2 bar is the C bar when its ET close time is exactly RthStart + 90 minutes.</summary>
		public static bool IsCBar(TimeSpan data2CloseEt, TimeSpan rthStart) { return data2CloseEt == CBarEnd(rthStart); }

		/// <summary>Section 3 (no-c-bar): no C bar seen by the RTH Data1 bar closing at or after RthStart + 95 minutes (11:05 ET).</summary>
		public static bool CBarOverdue(bool rthValueBar, TimeSpan closeEt, TimeSpan rthStart) { return rthValueBar && closeEt >= CBarEnd(rthStart) + NoCBarGrace; }

		/// <summary>Section 4 step 3 (I6): pen in the Delta cell = deltaTicks x tick; in the IbFraction cell = Math.Max(1, Math.Ceiling(penIb x ib / tick)) x tick
		/// (whole ticks, at least 1). A ratio within 1e-9 of a whole number counts as that number, so binary rounding never adds a tick.</summary>
		public static double Penetration(bool ibFraction, int deltaTicks, double penIb, double ib, double tick)
		{
			if (!ibFraction) return deltaTicks * tick;
			double raw = penIb * ib / tick, whole = Math.Round(raw);
			double n = Math.Abs(raw - whole) < 1e-9 ? whole : Math.Ceiling(raw);
			return Math.Max(1.0, n) * tick;
		}

		/// <summary>Section 4 step 4 / 5a: null when exactly one side failed (side -1 = upside failure, short; +1 = downside failure, long), else the skip key:
		/// both-sides (both edges failed on the same bar, locked item 3) or no-failure (neither; a close at or beyond the far IB edge is not back inside).
		/// The penetration compares with a tolerance of 1e-6 tick, so a C extreme exactly at IBH + pen (IBL - pen) qualifies.</summary>
		public static string Failure(double cHigh, double cLow, double cClose, double ibHigh, double ibLow, double penShort, double penLong, double tick, out int side)
		{
			side = 0;
			double eps = tick * 1e-6;
			bool inside = cClose > ibLow && cClose < ibHigh;
			bool up = inside && cHigh >= ibHigh + penShort - eps;
			bool dn = inside && cLow <= ibLow - penLong + eps;
			if (up && dn) return "both-sides";
			if (!up && !dn) return "no-failure";
			side = up ? -1 : +1;
			return null;
		}

		/// <summary>Section 4 step 5 / 5a (locked item 2): sell-stop 1 tick under the C bar's low (long: buy-stop 1 tick above its high).</summary>
		public static double Trigger(int side, double cHigh, double cLow, double tick) { return side > 0 ? cHigh + tick : cLow - tick; }

		/// <summary>Section 5: the structural stop, the C high + 1 tick (long: the C low - 1 tick).</summary>
		public static double StructuralStop(int side, double cHigh, double cLow, double tick) { return side > 0 ? cLow - tick : cHigh + tick; }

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

		/// <summary>GX spec rev 1.3 §4.14.4 step 4: the stop is at least 1 tick beyond the planned entry; tick-relative tolerance 1e-6 x tick.</summary>
		public static bool StopOk(int side, double entry, double stop, double tick)
		{
			if (double.IsNaN(entry) || double.IsNaN(stop)) return false;
			double tol = 1e-6 * tick;   // GX spec rev 1.3 §4.14.4 item 4: tick-relative, exact on grid prices for any tick size
			return side > 0 ? stop <= entry - tick + tol : side < 0 && stop >= entry + tick - tol;
		}

		/// <summary>Section 5 / 5a: IbMid = (IBH + IBL) / 2; OppositeEdge = IBL for a short, IBH for a long.</summary>
		public static double Target(int side, bool oppositeEdge, double ibHigh, double ibLow)
		{
			if (oppositeEdge) return side > 0 ? ibHigh : ibLow;
			return (ibHigh + ibLow) / 2.0;
		}

		/// <summary>Section 4 step 5 (no-target): the target at least 1 tick beyond the planned entry (short: below), else no-target.</summary>
		public static bool TargetOk(int side, double target, double entry, double tick)
		{
			if (double.IsNaN(target) || double.IsNaN(entry)) return false;
			double eps = tick * 1e-6;
			return side > 0 ? target >= entry + tick - eps : target <= entry - tick + eps;
		}

		/// <summary>Section 5 pending lifecycle: the Data1 ET close time has passed EntryEndHHMM (no send or re-send after the EntryEndHHMM bar).</summary>
		public static bool Expired(TimeSpan closeEt, int entryEndHhmm) { return closeEt > Hhmm(entryEndHhmm); }

		/// <summary>Section 5 pending lifecycle (locked item 4): a Data1 close beyond the stop side of the C bar (short: close &gt; cHigh; long: close &lt; cLow).</summary>
		public static bool Invalidated(int side, double close, double cHigh, double cLow) { return side > 0 ? close < cLow : close > cHigh; }

		/// <summary>Section 4 intra-bar step (2) / section 5: the time stop is due on a Data1 bar closing at or after TimeStopHHMM ET.</summary>
		public static bool TimeStopDue(TimeSpan closeEt, int timeStopHhmm) { return closeEt >= Hhmm(timeStopHhmm); }

		/// <summary>Section 9: an INVALIDATE close at or after TimeStopHHMM is labelled TIME; other GX reasons pass through.</summary>
		public static string ExitLabel(string gxReason, TimeSpan closeEt, int timeStopHhmm)
		{
			return gxReason == "INVALIDATE" && TimeStopDue(closeEt, timeStopHhmm) ? "TIME" : gxReason;
		}

		/// <summary>Side input as booleans: LongOnly blocks the short side, ShortOnly the long side.</summary>
		public static bool SideOff(int side, bool longAllowed, bool shortAllowed) { return side > 0 ? !longAllowed : side < 0 && !shortAllowed; }

		public static TimeSpan Hhmm(int hhmm) { return new TimeSpan(hhmm / 100, hhmm % 100, 0); }
		public static bool ValidHhmm(int hhmm) { return hhmm >= 0 && hhmm <= 2359 && hhmm % 100 < 60; }

		/// <summary>Section 9 (I8): culture-invariant ET HH:mm.</summary>
		public static string Clock(TimeSpan t) { return t.ToString(@"hh\:mm", CultureInfo.InvariantCulture); }

		/// <summary>StartCalc validation of the strategy inputs (spec 19 section 8.1 ranges). Empty when every input is valid.</summary>
		public static List<string> InputProblems(int deltaLong, int deltaShort, double penIbLong, double penIbShort, int entryEnd, int timeStop, int newsExitMinutes, int noEntryMinutes)
		{
			var bad = new List<string>();
			if (deltaLong < 1) bad.Add("DeltaTicksLong(" + deltaLong + ") must be >= 1");
			if (deltaShort < 1) bad.Add("DeltaTicksShort(" + deltaShort + ") must be >= 1");
			if (double.IsNaN(penIbLong) || !(penIbLong > 0) || penIbLong > 1) bad.Add("PenIbLong(" + Num(penIbLong) + ") must be in (0, 1]");
			if (double.IsNaN(penIbShort) || !(penIbShort > 0) || penIbShort > 1) bad.Add("PenIbShort(" + Num(penIbShort) + ") must be in (0, 1]");
			bool endOk = ValidHhmm(entryEnd) && entryEnd > MinTimeHhmm;
			bool stopOk = ValidHhmm(timeStop) && timeStop > MinTimeHhmm && timeStop < MaxTimeStopHhmm;
			if (!endOk) bad.Add("EntryEndHHMM(" + entryEnd + ") must be a valid HHMM after 1100");
			if (!stopOk) bad.Add("TimeStopHHMM(" + timeStop + ") must be a valid HHMM in (1100, 1530)");
			if (endOk && stopOk && entryEnd >= timeStop) bad.Add("EntryEndHHMM(" + entryEnd + ") must be before TimeStopHHMM(" + timeStop + ")");
			if (newsExitMinutes < 0 || newsExitMinutes > MaxNewsExitMinutes) bad.Add("NewsExitMinutes(" + newsExitMinutes + ") must be 0 to 120");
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

	/// <summary>The session's PS-09 state (spec 19 section 4 steps 1-7, section 5 pending lifecycle): the one C-bar evaluation, the IB and C-bar values, the
	/// locked trigger, stop and target, the pending stop and the one attempt.</summary>
	internal sealed class _Ps09Day
	{
		public DateTime Day { get; private set; }
		/// <summary>The C bar was evaluated (or declared missing / not ready) this session: one evaluation per session.</summary>
		public bool Evaluated { get; private set; }
		/// <summary>The failure side (+1 long after a downside failure, -1 short after an upside failure, 0 none).</summary>
		public int Side { get; private set; }
		public double IbHigh { get; private set; }
		public double IbLow { get; private set; }
		public double CHigh { get; private set; }
		public double CLow { get; private set; }
		public double CClose { get; private set; }
		public double PenShort { get; private set; }
		public double PenLong { get; private set; }
		public double Trigger { get; private set; }
		public double Stop { get; private set; }
		public double Target { get; private set; }
		public bool Used { get; private set; }
		public bool Pending { get; private set; }
		/// <summary>The session is finished: no evaluation, no pending stop (a skip, a cancel, the fill).</summary>
		public bool Done { get; private set; }
		/// <summary>The attempt-used line was written for this session.</summary>
		public bool UsedLogged { get; private set; }
		/// <summary>The stop filled this session (including a fill stopped out on its own bar).</summary>
		public bool Traded { get; private set; }

		public _Ps09Day() { Reset(); }

		public void Reset()
		{
			Day = DateTime.MinValue;
			Evaluated = Used = Pending = Done = UsedLogged = Traded = false; Side = 0;
			IbHigh = IbLow = CHigh = CLow = CClose = PenShort = PenLong = Trigger = Stop = Target = double.NaN;
		}

		/// <summary>A new trading day starts a fresh state; true when the day changed.</summary>
		public bool Roll(DateTime day)
		{
			if (day == Day) return false;
			Reset(); Day = day;
			return true;
		}

		/// <summary>Section 4 step 1 / 3 (ib-not-ready, no-c-bar): the session ends without a C-bar test.</summary>
		public void Skip() { Evaluated = true; Done = true; }

		/// <summary>Section 4 steps 2-5 / 5a, once per session: records the IB and the C bar, tests the failure and, when one side failed, locks the trigger
		/// (1 tick beyond the C bar), the structural stop (1 tick beyond the other C extreme) and the target. Returns the skip key (no-failure, both-sides) or null.</summary>
		public string Evaluate(double ibHigh, double ibLow, double cHigh, double cLow, double cClose, double penShort, double penLong, bool oppositeEdge, double tick)
		{
			Evaluated = true;
			IbHigh = ibHigh; IbLow = ibLow; CHigh = cHigh; CLow = cLow; CClose = cClose; PenShort = penShort; PenLong = penLong;
			int side;
			string key = _Ps09Rules.Failure(cHigh, cLow, cClose, ibHigh, ibLow, penShort, penLong, tick, out side);
			if (key != null) { Done = true; return key; }
			Side = side;
			// GX spec rev 1.3 §4.14.4 steps 1, 2 and 5: the stop entry the harder way, the structural stop and the target away from it (tick = MinMove / PriceScale)
			Trigger = TickGrid.Round(EPriceRole.StopEntry, side > 0, _Ps09Rules.Trigger(side, cHigh, cLow, tick), tick);
			Stop = TickGrid.Round(EPriceRole.Stop, side > 0, _Ps09Rules.StructuralStop(side, cHigh, cLow, tick), tick);
			Target = TickGrid.Round(EPriceRole.Target, side > 0, _Ps09Rules.Target(side, oppositeEdge, ibHigh, ibLow), tick);
			return null;
		}

		/// <summary>The stop entry is armed: the attempt is used here.</summary>
		public void Arm() { Used = true; Pending = true; }
		/// <summary>Uses the attempt without a resting stop (side-off, a gate, no-target, expired or a rejected plan on the evaluation bar).</summary>
		public void Spend() { Used = true; Pending = false; Done = true; }
		/// <summary>Cancels the pending stop (expired, invalidated, a gate, size-0, the fill-bar stop-out). The attempt stays used.</summary>
		public void Cancel() { Pending = false; Used = true; Done = true; }
		/// <summary>The pending stop filled (also a fill stopped out on its own bar, seen as armed &amp;&amp; !GxArmed while flat).</summary>
		public void Filled() { Pending = false; Used = true; Done = true; Traded = true; }
		/// <summary>The attempt-used line is written once per session.</summary>
		public void MarkUsedLogged() { UsedLogged = true; }
	}
}

#if !PS09_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _PS_09_IBCPeriod : _VolumeProfileFuturesBase
	{
		// Spec 19 section 8.1: typed nested enums.
		public enum ESide { Both, LongOnly, ShortOnly }      // default Both (locked mirror, section 14 item 7)
		public enum EPs09Pen { Delta, IbFraction }           // default Delta (2 ticks, locked section 14 item 1)
		public enum EPs09Target { IbMid, OppositeEdge }      // default IbMid

		private const string ID = "PS-09";
		private const string RulesVersion = "spec19-rev1.2";

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public ESide Side { get; set; }
		[Input] public EPs09Pen Penetration { get; set; }
		[Input] public EPs09Target TargetMode { get; set; }
		[Input] public int DeltaTicksLong { get; set; }
		[Input] public int DeltaTicksShort { get; set; }
		[Input] public double PenIbLong { get; set; }
		[Input] public double PenIbShort { get; set; }
		[Input] public int EntryEndHHMM { get; set; }
		[Input] public int TimeStopHHMM { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		public _PS_09_IBCPeriod(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Side = ESide.Both; Penetration = EPs09Pen.Delta; TargetMode = EPs09Target.IbMid;
			DeltaTicksLong = 2; DeltaTicksShort = 2;
			PenIbLong = 0.25; PenIbShort = 0.25;
			EntryEndHHMM = 1200; TimeStopHHMM = 1330;
			NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "PS"; } }

		private IOrderPriced m_leStp, m_seStp;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_invalid, m_cfgLogged, m_floorResolved;
		private int m_floorTicks;
		private readonly _Ps09Day m_day = new _Ps09Day();
		private DateTime m_t2 = DateTime.MinValue;   // the last closed Data2 bar seen (new-bar check, as the port's newNativeBar())

		// Pending stop entry (spec 19 section 5).
		private bool m_armed;
		private int m_restQty;
		private double m_pWidened = double.NaN;

		// Trade state.
		private bool m_inTrade;
		private int m_side, m_tradeQty;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR;

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			GxOrderPrefix = "PS09"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650)
			m_leStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "PS09LE", EOrderAction.Buy));
			m_seStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "PS09SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _Ps09Rules.InputProblems(DeltaTicksLong, DeltaTicksShort, PenIbLong, PenIbShort, EntryEndHHMM, TimeStopHHMM, NewsExitMinutes, NoEntryMinutesBeforeFlat);
			if (bad.Count > 0)
			{
				m_invalid = true;
				trace(ETraceLevel.Error, ID + " Error: invalid inputs, no trades this run: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_invalid = false; m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false;
			m_day.Reset(); m_t2 = DateTime.MinValue;
			m_armed = false; m_restQty = 0; m_pWidened = double.NaN;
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

		/// <summary>Spec 19 section 4 intra-bar order: (1) the Data1 ET close time; (2) in position at or after TimeStopHHMM set GxInvalidate (cleared when flat);
		/// (3) GxMinutesToNews and exitBar; (4) the Data2 guard, the C-bar evaluation, the pending-stop logic and the entry.</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();
			DateTime et = ToEastern(Bars.Time[0]);
			TimeSpan closeEt = et.TimeOfDay;                          // (1)
			DateTime day = tradingDayKey(Bars.Time[0]);
			if (m_day.Roll(day)) newDay();
			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos);
			if (pos != 0)
			{
				track();
				if (!GxInvalidate && _Ps09Rules.TimeStopDue(closeEt, TimeStopHHMM))   // (2) before exitBar, so the time stop is never one bar late
				{
					GxInvalidate = true;   // GX exits at market next bar, reason INVALIDATE (logged TIME); the host sends no PS09LX / PS09SX
					if (journalOn()) trace(ETraceLevel.Journal, ID + " TIME-STOP side(" + m_side + ") bar(" + closeEt.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET) timeStop(" + TimeStopHHMM + "): GxInvalidate before exitBar");
				}
			}
			else if (GxInvalidate) GxInvalidate = false;              // cleared whenever flat (section 5, TS-06 / PS-07 pattern)
			GxMinutesToNews = minutesToNews();
			exitBar();                                                // (3)
			if (pos != 0) { afterExitBar(); return; }
			if (m_inTrade) onFlat(closeEt);
			// Spec 19 section 5: while flat, armed && !GxArmed = the resting stop filled and was stopped out on the same bar (PS-07:638): the attempt is used.
			if (m_armed && !GxArmed) { m_armed = false; m_restQty = 0; m_day.Filled(); }
			if (m_invalid) return;
			if (!IsExist(2)) { logMissingData("Data2"); return; }     // (4) after exitBar (spec 19 section 2)
			if (m_day.Pending) { pendingBar(day, closeEt); return; }
			cBar(day, et, closeEt);
		}

		/// <summary>A new trading day: a stop still resting from the prior day is disarmed (it cannot be pending past EntryEndHHMM, so this is a safety net).</summary>
		private void newDay()
		{
			if (m_armed && GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
			m_armed = false; m_restQty = 0; m_pWidened = double.NaN;
		}

		// ---- the C-bar evaluation (spec 19 section 4 steps 1-7, section 5a) ----

		/// <summary>Flat, no pending stop, Data2 present: on the Data1 bar where the closed Data2 bar stamped RthStart + 90 min (11:00 ET) is first seen (new-bar check
		/// on its time, HtfClosedBar(2, 0, ...) under the M-MTF closed-bar rule), the one evaluation of the session; no-c-bar when it is not seen by 11:05 ET.</summary>
		private void cBar(DateTime day, DateTime et, TimeSpan closeEt)
		{
			if (m_day.Done) { attemptUsed(closeEt); return; }
			if (m_day.Evaluated) return;
			DateTime t; double o, h, l, c, v;
			bool fresh = false;
			if (BarsOfData(2).CurrentBar >= 1)
			{
				try { HtfClosedBar(2, 0, out t, out o, out h, out l, out c, out v); }
				catch (Exception) { t = DateTime.MinValue; o = h = l = c = v = double.NaN; }
				if (t != DateTime.MinValue && t != m_t2) { m_t2 = t; fresh = true; }
			}
			else { t = DateTime.MinValue; o = h = l = c = v = double.NaN; }
			if (fresh && tradingDayKey(t) == day && _Ps09Rules.IsCBar(sessionClock(t), m_rthStart)) { evaluate(day, closeEt, h, l, c); return; }
			if (_Ps09Rules.CBarOverdue(IsRthValueBarEt(et), closeEt, m_rthStart))
			{
				m_day.Skip();
				logSkip("no-c-bar", "day " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ": no closed Data2 30-minute bar stamped " + _Ps09Rules.Clock(_Ps09Rules.CBarEnd(m_rthStart)) + " ET seen by the "
					+ _Ps09Rules.Clock(closeEt) + " ET Data1 bar (last Data2 bar " + (m_t2 == DateTime.MinValue ? "none" : ToEastern(m_t2).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " ET") + ")");
			}
		}

		/// <summary>Section 4 steps 1-5: the IB, the per-side penetration, the failure test, the CBAR line, then the arm.</summary>
		private void evaluate(DateTime day, TimeSpan closeEt, double cHigh, double cLow, double cClose)
		{
			string d = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
			SessionStats s = Session;
			if (s == null || !s.ibComplete || !(s.IbRange > 0))
			{
				m_day.Skip();
				logSkip("ib-not-ready", "day " + d + ": the IB is not complete with a positive range at the C-bar close (ibComplete " + (s != null && s.ibComplete) + ", ibRange " + _Ps09Rules.Num(s != null ? s.IbRange : double.NaN) + ")");
				cbarLine(d, s != null ? s.ibHigh : double.NaN, s != null ? s.ibLow : double.NaN, cHigh, cLow, cClose, double.NaN, double.NaN, "ib-not-ready");
				return;
			}
			double tick = orderTick(), ibH = s.ibHigh, ibL = s.ibLow, ib = ibH - ibL;
			bool frac = Penetration == EPs09Pen.IbFraction;
			double penS = _Ps09Rules.Penetration(frac, DeltaTicksShort, PenIbShort, ib, tick), penL = _Ps09Rules.Penetration(frac, DeltaTicksLong, PenIbLong, ib, tick);
			string key = m_day.Evaluate(ibH, ibL, cHigh, cLow, cClose, penS, penL, TargetMode == EPs09Target.OppositeEdge, tick);
			cbarLine(d, ibH, ibL, cHigh, cLow, cClose, penS, penL, key ?? (m_day.Side > 0 ? "long" : "short"));
			if (key == "both-sides") { logSkip(key, "day " + d + ": the C bar high(" + _Ps09Rules.Num(cHigh) + ") >= IBH(" + _Ps09Rules.Num(ibH) + ") + pen(" + _Ps09Rules.Num(penS) + ") and low(" + _Ps09Rules.Num(cLow) + ") <= IBL(" + _Ps09Rules.Num(ibL) + ") - pen(" + _Ps09Rules.Num(penL) + ") with the close inside: skipped"); return; }
			if (key != null) { logSkip(key, "day " + d + ": the C bar [" + _Ps09Rules.Num(cLow) + ", " + _Ps09Rules.Num(cHigh) + "] close(" + _Ps09Rules.Num(cClose) + ") vs IB [" + _Ps09Rules.Num(ibL) + ", " + _Ps09Rules.Num(ibH) + "] pen(" + _Ps09Rules.Num(penS) + "/" + _Ps09Rules.Num(penL) + "): no one-sided failure closing strictly back inside"); return; }
			int side = m_day.Side;
			if (traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, ID + " SIGNAL side(" + side + ") trigger(" + _Ps09Rules.Num(m_day.Trigger) + ") stop(" + _Ps09Rules.Num(m_day.Stop) + ") target(" + _Ps09Rules.Num(m_day.Target) + ") targetMode(" + TargetMode + ") time(" + _Ps09Rules.Clock(closeEt) + ")");
			armStop(day, closeEt);
		}

		/// <summary>Arms the stop entry on the evaluation bar: side, gates, expiry, no-target, the stop side, the cost floor, the sizer; the attempt is used;
		/// exitPlan in the same CalcBar as the first Send.</summary>
		private void armStop(DateTime day, TimeSpan closeEt)
		{
			int side = m_day.Side;
			double trigger = m_day.Trigger, structural = m_day.Stop, target = m_day.Target;
			var ctx = new Dictionary<string, string> { { "ibHigh", _Ps09Rules.Num(m_day.IbHigh) }, { "ibLow", _Ps09Rules.Num(m_day.IbLow) }, { "cHigh", _Ps09Rules.Num(m_day.CHigh) }, { "cLow", _Ps09Rules.Num(m_day.CLow) },
				{ "cClose", _Ps09Rules.Num(m_day.CClose) }, { "pen", _Ps09Rules.Num(side > 0 ? m_day.PenLong : m_day.PenShort) }, { "target", _Ps09Rules.Num(target) }, { "targetMode", TargetMode.ToString() }, { "penetration", Penetration.ToString() }, { "bar", _Ps09Rules.Clock(closeEt) } };
			if (sideOff(side)) { m_day.Spend(); logSkip("side-off", "side(" + side + ") blocked by Side(" + Side + "): the stop is not armed, attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			string g = gateKey(day);
			if (g != null) { m_day.Spend(); logSkip(g, "side(" + side + ") " + gateDetail(g, day) + ": the stop is not armed, attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			if (_Ps09Rules.Expired(closeEt, EntryEndHHMM)) { m_day.Spend(); logSkip("expired", "side(" + side + ") the C bar was first seen at " + _Ps09Rules.Clock(closeEt) + " ET, after EntryEndHHMM(" + EntryEndHHMM + "): the stop is not armed, attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			if (!_Ps09Rules.TargetOk(side, target, trigger, orderTick())) { m_day.Spend(); logSkip("no-target", "side(" + side + ") target(" + _Ps09Rules.Num(target) + ", " + TargetMode + ") not at least 1 tick " + (side > 0 ? "above" : "below") + " the planned entry(" + _Ps09Rules.Num(trigger) + "): attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			if (!_Ps09Rules.StopOk(side, trigger, structural, orderTick())) { m_day.Spend(); logSkip("plan-rejected", "side(" + side + ") trigger(" + _Ps09Rules.Num(trigger) + ") stop(" + _Ps09Rules.Num(structural) + ") on the wrong side" + (double.IsNaN(structural) || double.IsInfinity(structural) ? " risk$/ct(n/a: no stop)" : !(side * (trigger - structural) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _Ps09Rules.Num(Math.Abs(trigger - structural) * bpv()) + ")") + ": attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, side > 0, _Ps09Rules.Widen(side, trigger, structural, m_floorTicks * orderTick()));   // GX spec rev 1.3 §4.14.4 step 3: re-rounded, only further from the entry
			int q = proposeSize(side, trigger, structural, widened);
			m_day.Arm();   // the attempt is used here
			if (q < 1) { m_day.Cancel(); sizeZero(side, trigger, widened); signal(side, trigger, widened, ctx, false); return; }
			m_pWidened = widened; m_restQty = 0;
			if (!sendStop(q)) return;
			armed(side > 0 ? "PS09LE" : "PS09SE", side, trigger, structural, m_pWidened, q, ctx);
		}

		/// <summary>A closed Data1 bar while the stop is pending (fill check already done in CalcBar): expiry after EntryEndHHMM, the C-extreme cancel, the side
		/// and gates, then proposeSize and the resend (exitPlan again whenever q != m_restQty || !GxArmed, PS-24:918).</summary>
		private void pendingBar(DateTime day, TimeSpan closeEt)
		{
			int side = m_day.Side;
			if (_Ps09Rules.Expired(closeEt, EntryEndHHMM)) { cancelPending("expired", "side(" + side + ") stop(" + _Ps09Rules.Num(m_day.Trigger) + ") not filled by EntryEndHHMM(" + EntryEndHHMM + ") ET (bar " + _Ps09Rules.Clock(closeEt) + " ET): pending stop cancelled"); return; }
			if (_Ps09Rules.Invalidated(side, Bars.Close[0], m_day.CHigh, m_day.CLow)) { cancelPending("invalidated", "side(" + side + ") Data1 close(" + _Ps09Rules.Num(Bars.Close[0]) + ") " + (side > 0 ? "below the C low(" + _Ps09Rules.Num(m_day.CLow) : "above the C high(" + _Ps09Rules.Num(m_day.CHigh)) + ") at " + _Ps09Rules.Clock(closeEt) + " ET: pending stop cancelled"); return; }
			if (sideOff(side)) { cancelPending("side-off", "side(" + side + ") blocked by Side(" + Side + "): pending stop cancelled"); return; }
			string g = gateKey(day);
			if (g != null) { cancelPending(g, "side(" + side + ") " + gateDetail(g, day) + ": pending stop cancelled, attempt used"); return; }
			int q = proposeSize(side, m_day.Trigger, m_day.Stop, m_pWidened);
			if (q < 1) { cancelPending("size-0", "side(" + side + ") pending stop(" + _Ps09Rules.Num(m_day.Trigger) + ") risk$/ct(" + _Ps09Rules.Num(Math.Abs(m_day.Trigger - m_pWidened) * bpv()) + ") sizer q 0 (see the SIZE line for the binding cap): stop cancelled, attempt used"); return; }
			sendStop(q);
		}

		/// <summary>exitPlan when the quantity changed or GX is not armed, then the stop Send through the entry cut-off. The trigger is locked at the first send.</summary>
		private bool sendStop(int q)
		{
			int side = m_day.Side;
			string name = side > 0 ? "PS09LE" : "PS09SE";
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

		/// <summary>Section 4 step 7: after a fill (or a fill stopped out on its own bar) the C-bar failure is not re-armed; logged once while the pending window is open.</summary>
		private void attemptUsed(TimeSpan closeEt)
		{
			if (!m_day.Traded || m_day.UsedLogged || _Ps09Rules.Expired(closeEt, EntryEndHHMM)) return;
			m_day.MarkUsedLogged();
			logSkip("attempt-used", "side(" + m_day.Side + ") the C-bar " + (m_day.Side > 0 ? "downside" : "upside") + " failure already traded this session (bar " + _Ps09Rules.Clock(closeEt) + " ET): no re-arm, one attempt per session");
		}

		private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }   // spec 19 section 4 step 6 / section 7 (PS-24:763)

		/// <summary>The entry gates of spec 19 section 4 step 6 (roll window, EventBlackout, news window, cut-off): null when open, else the skip key.</summary>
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
			if (key == "event-blackout") return "tier-1 blackout -2/+10 at " + _Ps09Rules.Clock(et) + " ET";
			if (key == "news") return "minutesTo(" + _Ps09Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + ")";
			return "bar " + _Ps09Rules.Clock(et) + " ET at or after the entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + ")";
		}

		private bool sideOff(int side) { return _Ps09Rules.SideOff(side, Side != ESide.ShortOnly, Side != ESide.LongOnly); }

		// ---- GX (spec 19 section 5) ----

		private void configureGx(double plannedEntry, double target)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = ETargetMode.SingleTarget; GxConfig.T1Value = 0;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);   // the IB midpoint (or the opposite IB edge) from the planned entry
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = -1;   // 15:55 ET safety net (early-close aware); never 1330: the 13:30 exit is GxInvalidate (the entry cut-off resolves the flat-by from GX)
			GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;   // the clock exit is GxInvalidate, not the port's 150 minutes from the fill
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
			mkt.EntryStop = structural; mkt.SignalLow = m_day.CLow; mkt.SignalHigh = m_day.CHigh;   // the 30-minute C bar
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

		private void onFlat(TimeSpan closeEt)
		{
			string r = GxLastCloseReason ?? "";
			if (string.IsNullOrEmpty(r)) r = Environment.ApplicationCode == EApplicationCode.Portfolio ? "MM" : "UNKNOWN";
			r = _Ps09Rules.ExitLabel(r, closeEt, TimeStopHHMM);
			double pnl = NetProfit - m_netAtEntry;
			double rDollars = m_oneR * bpv() * Math.Max(1, m_tradeQty);
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Ps09Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") plannedR$(" + _Ps09Rules.Num(rDollars) + ") pnl$(" + _Ps09Rules.Num(pnl) + ") time(" + _Ps09Rules.Clock(closeEt) + ")");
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

		/// <summary>Section 9: one PS-09 CBAR line per session at the C-bar evaluation (pen printed short / long).</summary>
		private void cbarLine(string d, double ibH, double ibL, double cHigh, double cLow, double cClose, double penS, double penL, string result)
		{
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " CBAR day(" + d + ") ibHigh(" + _Ps09Rules.Num(ibH) + ") ibLow(" + _Ps09Rules.Num(ibL) + ") ib(" + _Ps09Rules.Num(ibH - ibL) + ") cHigh(" + _Ps09Rules.Num(cHigh) + ") cLow(" + _Ps09Rules.Num(cLow)
				+ ") cClose(" + _Ps09Rules.Num(cClose) + ") pen(" + _Ps09Rules.Num(penS) + "/" + _Ps09Rules.Num(penL) + ") result(" + result + ") cBar(" + _Ps09Rules.Clock(_Ps09Rules.CBarEnd(m_rthStart)) + " ET)");
		}

		private void armed(string name, int side, double entry, double structural, double widened, int q, Dictionary<string, string> ctx)
		{
			signal(side, entry, widened, ctx, true);
			if (!journalOn()) return;
			journalArm(name, entry, widened, m_day.Target, ctx);
			trace(ETraceLevel.Journal, ID + " ARM " + name + " side(" + side + ") entry(" + _Ps09Rules.Num(entry) + ") stop(" + _Ps09Rules.Num(structural) + ") widenedStop(" + _Ps09Rules.Num(widened) + ") target(" + _Ps09Rules.Num(m_day.Target)
				+ ") qty(" + q + ") R$(" + _Ps09Rules.Num(q * Math.Abs(entry - widened) * bpv()) + ") floorTicks(" + m_floorTicks + ") validUntil(" + EntryEndHHMM + " ET) timeStop(" + TimeStopHHMM + " ET)");
		}

		private void sizeZero(int side, double entry, double widened)
		{
			logSkip("size-0", "side(" + side + ") stop entry(" + _Ps09Rules.Num(entry) + ") widenedStop(" + _Ps09Rules.Num(widened) + ") risk$/ct(" + _Ps09Rules.Num(Math.Abs(entry - widened) * bpv()) + ") (see the SIZE line for the binding cap): attempt used");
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
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") penetration(" + Penetration + ") deltaTicks(" + DeltaTicksLong + "/" + DeltaTicksShort + ") penIb(" + _Ps09Rules.Num(PenIbLong) + "/" + _Ps09Rules.Num(PenIbShort)
				+ ") targetMode(" + TargetMode + ") entryEnd(" + EntryEndHHMM + ") timeStop(" + TimeStopHHMM + ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ") signal(Data2 30-minute C bar " + _Ps09Rules.Clock(_Ps09Rules.CBarEnd(m_rthStart))
				+ " ET) session(flat-by 15:55 ET, cut-off " + NoEntryMinutesBeforeFlat + " min) newsExitMin(" + (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off") + ") sizing(" + SizingMode + " risk " + _Ps09Rules.Num(RiskPct)
				+ ") family(" + PortfolioFamily + ")");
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
