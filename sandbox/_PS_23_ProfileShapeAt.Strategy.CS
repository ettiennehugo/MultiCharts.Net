// ## 1. Identity
// Catalogue ID: PS-23
// ID mapping: PS-23 -> _PS_23_ProfileShapeAt.Strategy.CS (class _PS_23_ProfileShapeAt).
// Name: PS-23 profile shape at the close -> next-session tilt
// Header version: 2
// Rules version: specs/strategies/39-ps-23-profile-shape-next-session-tilt.md Rev 1.1 (locked 2026-12-28). Full-spec rebuild in place of the 2026-11-15 sandbox port.
// Study class: _PS_23_ProfileShapeAt
// File: sandbox/_PS_23_ProfileShapeAt.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/39-ps-23-profile-shape-next-session-tilt.md Rev 1.1 (catalogue PS-23; programme overview rev 1.62 sections 3-8, 7.6a, 7.9).
// Taken from the source: the prior completed RTH profile shape P (b mirror) with the RTH open strictly above (below) its POC, AcceptPeriods (2) consecutive completed
// RTH 30-minute closes strictly beyond the prior POC, the first later completed RTH 5-minute HL (low strictly above the previous RTH 5-minute bar's low and strictly
// above the POC), a buy-stop 1 tick above the HL bar high valid until the session's entry cut-off, the stop at the prior POC - 1 tick widened to the cost floor, the
// target at the prior high + 0.5 x ATR20d, flat by 15:55 ET; the short side is the mirror on a b-shape day.
// Research assumption: none beyond the locked spec 39 section 14 decisions (all ten locked by Ettienne 2026-12-28).
// The port (Gate, ExitMode EGxPreset, honorExit, hostGate / entryCutoff, sandboxBook / RestingEntry, rollSkip, the Data1 ring lbBar / requireRing, the 30-minute hold
// counted on 1-minute closes at :00 / :30, the unused 30-minute Data2 guard, the per-bar optionalCostFloor) is replaced by this rebuild; the file and class name are kept
// (spec 39 section 14 item 10). The RTH 30-minute and 5-minute bars are built from closed Data1 bars; the daily series is Data2 (section 14 item 7).
//
// ## 3. Hypothesis
// Mechanism: a P-shape close (value built high, thin tail below) can be new buying (continuation) or short covering (exhaustion); Dalton's distinction is whether the next
// open accepts above the P's POC (catalogue PS-23, Levy, Keller B1; a hypothesis). The b shape is the mirror.
// Link: specs/strategies/39-ps-23-profile-shape-next-session-tilt.md section 1. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: the level bar is the first Data1 bar with ET close strictly after 09:30 (normally 09:31); it reads the prior RTH profile once (warmup when missing, partial,
// POC not positive or ATR20d NaN; prior-crosses-roll across a splice) and freezes its POC, high, low and shape. A P day (shape P, Session.rthOpen > prior POC) counts
// consecutive completed RTH 30-minute closes strictly above the POC; a b day (shape b, open < POC) counts closes strictly below it. When the count reaches
// AcceptPeriods, acceptance is latched. On each later completed RTH 5-minute bar the first HL (long: low strictly above the previous RTH 5-minute bar's low and strictly
// above the POC; short LH: high strictly below the previous high and strictly below the POC) sets the buy-stop PS23LE 1 tick above the HL high (sell-stop PS23SE 1 tick
// below the LH low), re-sent on every closed Data1 bar while pending.
// Management: none from the host; no break-even, no trail, no adds. A pending stop is cancelled when a later 5-minute bar breaks the HL low (LH high), when a 30-minute
// close strictly back through the POC loses acceptance, on a roll-window day or roll reset, and at the entry cut-off (never carried overnight).
// Exit: GX stop PS23LS / PS23SS, target PS23LT / PS23ST, market exits PS23LX / PS23SX (flat by 15:55 ET, news exit when NewsExitMinutes > 0). The host sends no exit
// order of its own; exitPlan is called in the same CalcBar as the first stop Send.
//
// ## 5. Timing
// Signal evaluated: closed Data1 bars only. CalcBar returns unless Bars.Status is EBarState.Close. Intra-bar order: (0) the day reset (before exitBar and the pending-stop
// resend), the fill detection and the prior-profile read on the level bar; (1) GxMinutesToNews = minutesToNews(), exitBar; (2) the same-bar fill-and-exit check (while flat,
// m_armed && !GxArmed); (3) the new completed RTH 30-minute and 5-minute bars built from this Data1 bar; (4) the pending-stop lifecycle (cancels, pause, resend); (5) the
// acceptance, HL and arm. The same-bar check follows exitBar because GX drops the arm of a fill-bar stop inside exitBar (spec 39 section 4 lists it inside step 1).
// Order sent: buy-stop PS23LE / sell-stop PS23SE on the HL bar's close, re-sent each closed Data1 bar until filled or cancelled.
// Can fill: a later bar that trades through the trigger. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: one attempt per trading day, both sides together. The attempt is used when the stop is first armed, or by a side-off, trigger-passed, stop-beyond-entry,
// no-target or size-0 skip at the arm. An event-blackout, news, roll-window, opening-block or entry-cutoff block at the arm keeps the attempt and the HL.
// Same session after a stop: no. A cancelled or expired stop, or a stop that filled and was closed on the same bar, does not give the attempt back.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; NQ, CL and GC as replication (catalogue PS-23). Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 1-day (daily ATR20 and ADV20, AdvDataStream).
// Data1: @ES 1-minute, 24h Globex template, dxFeed continuous unadjusted. Tests use data through 2024-12-31 only. The RTH 30-minute and 5-minute bars are built from closed
// Data1 bars by ET clock buckets (completed when the Data1 bar that ends the bucket closes).
// Data2: @ES 1-day, the same symbol: M-DAILY (DailyConfig.dataStream = 2, ATR20d) and the ThreeCap ADV20 (the research chart sets AdvDataStream = 2). A missing daily Data2
// fails at startup (requireDataStream / the ThreeCap AdvDataStream checks), not through a per-bar guard.
// Further series: Not applicable (the RTH 30-minute and 5-minute bars are built from closed Data1 bars).
// Warmup: a completed prior RTH profile (else warmup); DailyContext.Atr20d needs 20 daily true ranges (else warmup).
//
// ## 9. Entry and filters
// All of these must be true: a completed prior RTH profile not across a splice, ATR20d warm, shape P with the open above the POC (b with the open below), acceptance latched,
// an HL (LH) found, the Side input allows the side, the Data1 close not already at or through the trigger, a stop at least 1 tick beyond the trigger, a target strictly beyond
// the trigger, not a roll-window day (IsRollWindow(day) || rollOn(1)), no EventBlackout, not inside the NewsExitMinutes window, the bar closing at or after 09:45 ET, the entry
// cut-off open, flat, the attempt unused and a sizer q of at least 1.
// Skip when: warmup, prior-crosses-roll, no-shape, acceptance-lost, hl-broken, trigger-passed, stop-beyond-entry, no-target, roll-window, news, event-blackout, opening-block,
// side-off, size-0, attempt-used, position-open, entry-cutoff, entry-expired, plan-rejected (rate-limited Info lines through logSkip, each naming the condition).
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it (catalogue 2.1).
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, entry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview section 7.8.1), or FixedContracts in the mechanics mode.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a rate-limited size-0 line, never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: PS23LE (buy-stop) / PS23SE (sell-stop), Contracts.UserSpecified with q in Send, sent only through entryOpen().
// Exit orders: GX only (prefix PS23): PS23LS / PS23SS stop, PS23LT / PS23ST target, PS23LX / PS23SX market exits (PS23LF / PS23SF protective stops; PS23LT1 / PS23ST1 unused).
// Fill assumption: a resting stop fills when a later bar trades through it. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: GxMinutesToNews = minutesToNews() and exitBar on every closed Data1 bar. No break-even, no trail, no partial, no adds.
//
// ## 13. Exits
// Hard stop: prior POC - 1 tick (short: prior POC + 1 tick), widened to optionalCostFloor(1) ticks from the trigger when shorter; GX EntryProvided.
// Target: GX SingleTarget, FinalTargetUnit Points, FinalTargetValue = |target - trigger|, target = prior high + TargetAtrLong x ATR20d (short: prior low - TargetAtrShort x ATR20d).
// Time exit: flat by 15:55 ET (GxConfig.SessionExit = FlatBy, FlatByHHMM = -1, early close RTH close - 5 min). No overnight hold. TimeStopBars / TimeStopMinutes / MaxHoldDays 0.
// Invalidation: none after the fill (GxInvalidate unused). Before the fill the pending stop is cancelled by hl-broken, acceptance-lost, roll-window, entry-expired or trigger-passed.
//
// ## 14. Regimes
// Suitable: sessions after a P-shape (b-shape) RTH close whose open accepts beyond the prior POC.
// Unsuitable: D, Thin, Double and Unknown prior shapes; prior profiles across a roll splice; roll-window days; tier-1 news windows.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "PS").
// Engines enabled: F-PROF (DevelopingSource Own, OwnProfileWindow Rth, PriorRthProfile, ProfileShape, isPartial, profileCrossesRoll), F-SESS (Session.rthOpen, tradingDayKey,
// IsRthValueBarEt, RthValueEndEt), M-DAILY (NeedsDaily, DailyConfig.dataStream 2, atrLength 20, atrRestartOnRoll false: DailyContext.Atr20d), M-EVENT (T1 -2/+10), M-INSTR
// (cost floor), embedded GX. PRICEACTION is not used.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, contract years 2000-2035, RollTableFromProfile; Off on a non-futures symbol),
// EventConfig T1 blackout -2/+10 (no flatten), DailyConfig as above. They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; the prior profile is completed; the built 30-minute / 5-minute bars use closed Data1 bars only.
// Repaint: Not applicable (closed bars only).
// Survivorship: Not applicable
// Rolls: no entry on a roll-window day (IsRollWindow(day) || rollOn(1)); a prior profile across a splice is skipped (prior-crosses-roll, profileCrossesRoll(prior)); a pending
// stop is cancelled on rollResetOn(1); continuous unadjusted data.
// Data quality: RTH bars are tested by their ET close time (IsRthValueBarEt), never IsRth(); a built bar counts only when its ET start is at or after 09:30 and its ET close is
// at or before the RTH value end, so a 5-minute bar spanning 09:30 and a bar cut short by an early close are not counted.
// Other: ATR20d comes from the Data2 daily series (DailyConfig.dataStream = 2), so it can differ from the port's Data1 aggregation and the PR #155 native baseline.
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core is fixed; the registered sweep is AcceptPeriods {1, 2}. The D-shape control runs offline.
//
// Input: Side
// Purpose: direction filter (spec 39 section 4 step 8, section 5a).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: a setup on a blocked side is not armed and logs side-off; the day's attempt is used.
// Interactions: the one attempt per day is shared by both sides; the prior shape picks the side (P long, b short).
// Fixed or research-tuned: fixed
//
// Input: AcceptPeriods
// Purpose: acceptance beyond the prior POC (spec 39 section 4 step 3; locked section 14 item 3).
// Default: 2
// Units: consecutive completed RTH 30-minute closes
// Range: 1 to 2 (sweep {1, 2}); any other value logs an Error and throws at StartCalc
// Effect: acceptance is latched when this many consecutive 30-minute closes are strictly beyond the prior POC; a close not strictly beyond resets the count.
// Interactions: the HL is sought only on 5-minute bars that close after the acceptance bar's close.
// Fixed or research-tuned: sweep axis (catalogue PS-23)
//
// Input: TargetAtrLong
// Purpose: the long target beyond the prior RTH high (spec 39 section 5; locked section 14 item 6).
// Default: 0.5
// Units: multiple of ATR(20, daily), not a percentage
// Range: greater than 0; any other value logs an Error and throws at StartCalc
// Effect: target = prior high + TargetAtrLong x ATR20d; a target not strictly above the trigger skips no-target.
// Interactions: TargetAtrShort is the short mirror.
// Fixed or research-tuned: fixed (catalogue PS-23)
//
// Input: TargetAtrShort
// Purpose: the short target beyond the prior RTH low (spec 39 section 5a).
// Default: 0.5
// Units: multiple of ATR(20, daily), not a percentage
// Range: greater than 0; any other value logs an Error and throws at StartCalc
// Effect: target = prior low - TargetAtrShort x ATR20d; a target not strictly below the trigger skips no-target.
// Interactions: TargetAtrLong is the long mirror.
// Fixed or research-tuned: fixed (catalogue PS-23)
//
// Input: NewsExitMinutes
// Purpose: pre-release exit and entry window before a tier-1 release (spec 39 section 7).
// Default: 0 (off)
// Units: minutes
// Range: 0 to 120 (0 = off)
// Effect: when above 0, new arms and pending-stop resends pause while 0 < minutes to the next tier-1 release < NewsExitMinutes + the Data1 bar minutes, and GX exits an open trade NewsExitMinutes before it.
// Interactions: the tier-1 EventBlackout (-2/+10) always applies.
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: no new entry in the last N minutes before the date-aware flat-by cutoff (catalogue 2.1: no new entries after 15:30; flat by 15:55).
// Default: 25 minutes (owner 2026-11-22 22:50 CT).
// Units: minutes
// Range: 0 or more (0 = the flat-by cutoff itself); a negative value logs an Error and throws at StartCalc
// Effect: an entry stop is not sent or re-sent when its fill bar would end at or after the cutoff minus N minutes; a pending stop is cancelled there (entry-expired). An early close moves it.
// Interactions: the flat-by cutoff (FlatBy, early-close aware).
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview section 7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset.
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1; AdvDataStream 0 or a 1-day series.
// Effect: sets the entry size through proposeSize(side, entry, structuralStop, widenedStop). ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: on the research chart the daily series is Data2 (AdvDataStream = 2); in Portfolio Trader the caps use pm.book and the MM may lower or deny q (M-PORT); q < 1 skips (size-0), never a forced 1.
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-11-15 (kept for the 2026-12-28 rebuild). No result for this file has been read.
// catalogue-default: judge this file by its catalogue kill (P-day results <= D-day results with the same entry), catalogue section 2.3 and the A2 generic kill. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/Ps23Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified.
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
// Uncertainty: no run yet; the holdout still sealed.
// No automatic retune. No autonomous live trading. A later parameter change is a new set, written offline.
//
// ## 21. Log diagnostics
// journalArm name: the entry order name when an entry stop is armed.
// logSignal tag: PS-23
// Skip / flatten lines: PS-23 SKIP lines with the keys in section 9; PS-23 CFG, SHAPE, ACCEPT, HL, ARM and EXIT lines.
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay.
// Market tag: futures-only
// IOG is disabled.


using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>PS-23 prior-profile shape, mapped from ProfileMath.Shape by the strategy (keeps the rules MultiCharts-free).</summary>
	internal enum EPs23Shape { Unknown, D, P, B, Thin, Double }

	/// <summary>What one completed RTH 30-minute bar did to the acceptance count (spec 39 section 4 step 3).</summary>
	internal enum EPs23Acc { None, Counted, Reset, Latched, Lost }

	/// <summary>What one completed RTH 5-minute bar did to the HL / LH (spec 39 section 4 step 4).</summary>
	internal enum EPs23Hl { None, Found, BrokenUnarmed, BrokenArmed }

	/// <summary>PS-23 rules that do not touch MultiCharts (spec 39 sections 2-5a, 8). tests/Ps23Tests compiles this file with PS23_OFFMC.
	/// Side convention: +1 = long (prior P shape), -1 = short (prior b shape).</summary>
	internal static class _Ps23Rules
	{
		/// <summary>The RTH open (09:30 ET) and the end of the shared opening block (09:45 ET, Prog 7.6a).</summary>
		public static readonly TimeSpan RthOpenEt = new TimeSpan(9, 30, 0), BlockEndEt = new TimeSpan(9, 45, 0);
		public const int MinAccept = 1, MaxAccept = 2;

		/// <summary>Section 4 step 1: the level bar is the first closed Data1 bar of the RTH value window with ET close strictly after 09:30 (normally 09:31).</summary>
		public static bool LevelBar(bool rthValueBar, TimeSpan closeEt) { return rthValueBar && closeEt > RthOpenEt; }

		/// <summary>Section 4 step 1: null when the prior profile is usable, else warmup (missing, partial, POC not positive, ATR20d NaN) or prior-crosses-roll.</summary>
		public static string PriorCheck(bool hasPrior, bool isPartial, double poc, double atr, bool crossesRoll)
		{
			if (!hasPrior || isPartial || double.IsNaN(poc) || !(poc > 0) || double.IsNaN(atr)) return "warmup";
			if (crossesRoll) return "prior-crosses-roll";
			return null;
		}

		/// <summary>Section 4 step 2: +1 on a P day with the RTH open strictly above the POC, -1 on a b day with the open strictly below it, else 0 (no-shape).
		/// Double, Thin, D and Unknown shapes are no-setup days (locked section 14 item 1).</summary>
		public static int SetupSide(EPs23Shape shape, double rthOpen, double poc)
		{
			if (double.IsNaN(rthOpen) || !(rthOpen > 0)) return 0;
			if (shape == EPs23Shape.P && rthOpen > poc) return +1;
			if (shape == EPs23Shape.B && rthOpen < poc) return -1;
			return 0;
		}

		/// <summary>Section 2: the ET clock end of the bucket of the given length that holds a close-stamped bar (a bar closing on a boundary ends its bucket).</summary>
		public static TimeSpan BucketEnd(TimeSpan closeEt, int minutes)
		{
			long ticks = closeEt.Ticks, span = TimeSpan.FromMinutes(minutes).Ticks;
			long end = ((ticks + span - 1) / span) * span;
			return TimeSpan.FromTicks(end);
		}

		/// <summary>Section 2 (Batch 6 B1): a built bar counts only when it is made of RTH value bars: its ET start is at or after 09:30 and its ET close is at or
		/// before the RTH value end (a bar spanning 09:30 or cut short by an early close is not counted).</summary>
		public static bool CompleteRthBar(TimeSpan bucketEndEt, int minutes, TimeSpan rthValueEndEt)
		{
			return bucketEndEt - TimeSpan.FromMinutes(minutes) >= RthOpenEt && bucketEndEt <= rthValueEndEt;
		}

		/// <summary>Section 4 step 3: a 30-minute close strictly beyond the POC on the setup side.</summary>
		public static bool Beyond(int side, double close, double poc) { return side > 0 ? close > poc : side < 0 && close < poc; }

		/// <summary>Section 4 step 3 (locked item 3): after acceptance, a 30-minute close strictly back through the POC loses it (a close equal to the POC does not).</summary>
		public static bool BackThrough(int side, double close, double poc) { return side > 0 ? close < poc : side < 0 && close > poc; }

		/// <summary>Section 4 step 4: an HL (long) has its low strictly above the previous RTH 5-minute bar's low and strictly above the POC; LH mirror.</summary>
		public static bool IsHl(int side, double high, double low, double prevHigh, double prevLow, double poc)
		{
			if (side > 0) return low > prevLow && low > poc;
			if (side < 0) return high < prevHigh && high < poc;
			return false;
		}

		/// <summary>Section 4 step 4 / section 5: a later 5-minute bar breaks the HL when its low is strictly below the HL bar's low (LH: high strictly above).</summary>
		public static bool HlBroken(int side, double high, double low, double hlHigh, double hlLow) { return side > 0 ? low < hlLow : side < 0 && high > hlHigh; }

		/// <summary>Section 4 step 5: buy-stop 1 tick above the HL bar high (sell-stop 1 tick below the LH bar low).</summary>
		public static double Trigger(int side, double hlHigh, double hlLow, double tick) { return side > 0 ? hlHigh + tick : hlLow - tick; }

		/// <summary>Section 4 step 5 / section 5: the Data1 close is already at or through the trigger.</summary>
		public static bool TriggerPassed(int side, double close, double trigger) { return side > 0 ? close >= trigger : close <= trigger; }

		/// <summary>Section 5: stop at the prior POC - 1 tick (short: + 1 tick).</summary>
		public static double StructuralStop(int side, double poc, double tick) { return side > 0 ? poc - tick : poc + tick; }

		/// <summary>Section 5: the structural stop widened to floorDist from the trigger when shorter.</summary>
		public static double Widen(int side, double trigger, double stop, double floorDist)
		{
			if (floorDist <= 0) return stop;
			if (side > 0 && trigger - stop < floorDist) return trigger - floorDist;
			if (side < 0 && stop - trigger < floorDist) return trigger + floorDist;
			return stop;
		}

		/// <summary>Section 5: the stop must be at least 1 tick beyond the trigger.</summary>
		public static bool StopOk(int side, double trigger, double stop, double tick)
		{
			if (side > 0) return stop <= trigger - tick + tick * 1e-6;
			return side < 0 && stop >= trigger + tick - tick * 1e-6;
		}

		/// <summary>Section 5: target = prior high + mult x ATR20d (short: prior low - mult x ATR20d).</summary>
		public static double Target(int side, double priorHigh, double priorLow, double mult, double atr) { return side > 0 ? priorHigh + mult * atr : priorLow - mult * atr; }

		/// <summary>Section 5: the target must be strictly beyond the trigger.</summary>
		public static bool TargetOk(int side, double target, double trigger) { return side > 0 ? target > trigger : side < 0 && target < trigger; }

		/// <summary>Prog 7.6a: no entry on a bar closing before 09:45 ET.</summary>
		public static bool OpeningBlock(TimeSpan closeEt) { return closeEt < BlockEndEt; }

		public static bool SideOff(int side, bool longAllowed, bool shortAllowed) { return side > 0 ? !longAllowed : side < 0 && !shortAllowed; }

		/// <summary>Section 8.1 input validation (Rev 1.1 G13): each problem names the input.</summary>
		public static List<string> InputProblems(int acceptPeriods, double targetAtrLong, double targetAtrShort, int noEntryMinutesBeforeFlat)
		{
			var bad = new List<string>();
			if (acceptPeriods < MinAccept || acceptPeriods > MaxAccept) bad.Add("AcceptPeriods(" + acceptPeriods + ") must be 1 or 2");
			if (double.IsNaN(targetAtrLong) || !(targetAtrLong > 0)) bad.Add("TargetAtrLong(" + Num(targetAtrLong) + ") must be > 0");
			if (double.IsNaN(targetAtrShort) || !(targetAtrShort > 0)) bad.Add("TargetAtrShort(" + Num(targetAtrShort) + ") must be > 0");
			if (noEntryMinutesBeforeFlat < 0) bad.Add("NoEntryMinutesBeforeFlat(" + noEntryMinutesBeforeFlat + ") must be >= 0");
			return bad;
		}

		public static string Clock(TimeSpan t) { return t.ToString(@"hh\:mm", CultureInfo.InvariantCulture); }

		public static string Num(double v) { return double.IsNaN(v) ? "NaN" : v.ToString("0.00##", CultureInfo.InvariantCulture); }
	}

	/// <summary>One RTH clock-bucket bar built from closed Data1 bars.</summary>
	internal sealed class _Ps23Bucket
	{
		public readonly int Minutes;
		private bool m_open;
		private TimeSpan m_end;
		private double m_h, m_l, m_c;
		public _Ps23Bucket(int minutes) { Minutes = minutes; Reset(); }
		public void Reset() { m_open = false; m_end = TimeSpan.Zero; m_h = m_l = m_c = double.NaN; }

		/// <summary>Adds one closed Data1 bar. Returns true when a complete RTH bucket bar closed on this bar (high, low, close and bucket end filled).</summary>
		public bool Add(bool rthValueBar, TimeSpan closeEt, double high, double low, double close, TimeSpan rthValueEndEt, out double h, out double l, out double c, out TimeSpan end)
		{
			h = l = c = double.NaN; end = TimeSpan.Zero;
			if (!rthValueBar) return false;
			TimeSpan b = _Ps23Rules.BucketEnd(closeEt, Minutes);
			if (!m_open || b != m_end) { m_open = true; m_end = b; m_h = high; m_l = low; }
			else { m_h = Math.Max(m_h, high); m_l = Math.Min(m_l, low); }
			m_c = close;
			if (closeEt != b) return false;                       // the bucket is completed only by the Data1 bar that ends it
			m_open = false;
			if (!_Ps23Rules.CompleteRthBar(b, Minutes, rthValueEndEt)) return false;
			h = m_h; l = m_l; c = m_c; end = b;
			return true;
		}
	}

	/// <summary>PS-23 per-trading-day state (spec 39 section 4): the frozen prior profile, the acceptance count, the HL / LH and the day's attempt.</summary>
	internal sealed class _Ps23Day
	{
		public DateTime Day { get; private set; }
		public bool PriorRead { get; private set; }
		public bool HasPrior { get; private set; }
		public int Side { get; private set; }
		public double Poc { get; private set; }
		public double PriorHigh { get; private set; }
		public double PriorLow { get; private set; }
		public double Atr { get; private set; }
		public int AcceptCount { get; private set; }
		public bool Accepted { get; private set; }
		public bool AcceptanceLost { get; private set; }
		public TimeSpan AcceptEnd { get; private set; }
		public bool HlFound { get; private set; }
		public double HlHigh { get; private set; }
		public double HlLow { get; private set; }
		public bool HlBlocked { get; private set; }
		public bool NoNewHl { get; private set; }
		public bool AttemptUsed { get; private set; }
		public bool Pending { get; private set; }
		public bool ArmedOnce { get; private set; }

		private bool m_hasPrev5;
		private double m_prev5High, m_prev5Low;

		public _Ps23Day() { Clear(); }

		/// <summary>StartCalc / resetRun: no day yet.</summary>
		public void Clear() { Day = DateTime.MinValue; ResetDay(); }

		private void ResetDay()
		{
			PriorRead = false; HasPrior = false; Side = 0;
			Poc = PriorHigh = PriorLow = Atr = double.NaN;
			AcceptCount = 0; Accepted = false; AcceptanceLost = false; AcceptEnd = TimeSpan.Zero;
			HlFound = false; HlHigh = HlLow = double.NaN; HlBlocked = false; NoNewHl = false;
			AttemptUsed = false; Pending = false; ArmedOnce = false;
			m_hasPrev5 = false; m_prev5High = m_prev5Low = double.NaN;
		}

		/// <summary>Section 4 step 1: true on the first bar of a new trading day (the day state is cleared).</summary>
		public bool Roll(DateTime day)
		{
			if (day == Day) return false;
			Day = day; ResetDay();
			return true;
		}

		public void SetPrior(int side, double poc, double high, double low, double atr)
		{
			PriorRead = true; HasPrior = true; Side = side; Poc = poc; PriorHigh = high; PriorLow = low; Atr = atr;
		}

		public void NoPrior() { PriorRead = true; HasPrior = false; Side = 0; }

		public void Spend() { AttemptUsed = true; }

		/// <summary>Section 4 step 3 on a completed RTH 30-minute bar (bucket end).</summary>
		public EPs23Acc Thirty(double close, TimeSpan end)
		{
			if (Side == 0 || AcceptanceLost) return EPs23Acc.None;
			if (!Accepted)
			{
				if (!_Ps23Rules.Beyond(Side, close, Poc)) { bool had = AcceptCount > 0; AcceptCount = 0; return had ? EPs23Acc.Reset : EPs23Acc.None; }
				AcceptCount++;
				return EPs23Acc.Counted;
			}
			if (_Ps23Rules.BackThrough(Side, close, Poc)) { AcceptanceLost = true; Accepted = false; HlFound = false; Pending = false; return EPs23Acc.Lost; }
			return EPs23Acc.None;
		}

		/// <summary>Latches acceptance once the count reaches AcceptPeriods (called by the strategy after Thirty returned Counted).</summary>
		public bool Latch(int acceptPeriods, TimeSpan end)
		{
			if (Accepted || AcceptCount < acceptPeriods) return false;
			Accepted = true; AcceptEnd = end;
			return true;
		}

		/// <summary>Section 4 step 4 on a completed RTH 5-minute bar (bucket end). The previous RTH 5-minute bar of the same session is kept here.</summary>
		public EPs23Hl Five(double high, double low, TimeSpan end)
		{
			EPs23Hl ev = EPs23Hl.None;
			if (Side != 0 && HlFound)
			{
				if (_Ps23Rules.HlBroken(Side, high, low, HlHigh, HlLow))
				{
					if (Pending || ArmedOnce) { Pending = false; NoNewHl = true; ev = EPs23Hl.BrokenArmed; }
					else if (HlBlocked) { HlFound = false; HlBlocked = false; ev = EPs23Hl.BrokenUnarmed; }   // a new HL may be sought on later bars
				}
			}
			else if (Side != 0 && Accepted && !AcceptanceLost && !NoNewHl && !AttemptUsed && end > AcceptEnd && m_hasPrev5)
			{
				if (_Ps23Rules.IsHl(Side, high, low, m_prev5High, m_prev5Low, Poc))
				{
					HlFound = true; HlHigh = high; HlLow = low; HlBlocked = false;
					ev = EPs23Hl.Found;
				}
			}
			m_hasPrev5 = true; m_prev5High = high; m_prev5Low = low;
			return ev;
		}

		public bool HasPrev5 { get { return m_hasPrev5; } }

		/// <summary>The arm was blocked by a gate that keeps the attempt: the HL stays valid and may be replaced after hl-broken.</summary>
		public void BlockHl() { HlBlocked = true; }

		public void Arm() { Pending = true; ArmedOnce = true; AttemptUsed = true; HlBlocked = false; }

		/// <summary>The pending stop is gone (filled, cancelled or expired); the attempt stays used.</summary>
		public void ClearPending() { Pending = false; }
	}
}

#if !PS23_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _PS_23_ProfileShapeAt : _VolumeProfileFuturesBase
	{
		// Spec 39 section 8.1: typed nested enum.
		public enum ESide { Both, LongOnly, ShortOnly }                 // default Both

		private const string ID = "PS-23";
		private const string RulesVersion = "spec39-rev1.1";

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public ESide Side { get; set; }
		[Input] public int AcceptPeriods { get; set; }
		[Input] public double TargetAtrLong { get; set; }
		[Input] public double TargetAtrShort { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		public _PS_23_ProfileShapeAt(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Side = ESide.Both; AcceptPeriods = 2;
			TargetAtrLong = 0.5; TargetAtrShort = 0.5;
			NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "PS"; } }

		private IOrderPriced m_le, m_se;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_cfgLogged, m_floorResolved;
		private int m_floorTicks;
		private readonly _Ps23Day m_day = new _Ps23Day();
		private readonly _Ps23Bucket m_b30 = new _Ps23Bucket(30), m_b5 = new _Ps23Bucket(5);

		// Pending stop entry (spec 39 section 5).
		private bool m_armed, m_paused;
		private int m_restQty, m_pSide;
		private double m_trigger = double.NaN, m_structural = double.NaN, m_target = double.NaN, m_pWidened = double.NaN, m_sigHigh = double.NaN, m_sigLow = double.NaN;

		// Trade state.
		private bool m_inTrade;
		private int m_side, m_tradeQty;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR;

		protected override void Create()
		{
			base.Create();
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   // PriorRthProfile() reads the completed Own RTH profile
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			NeedsDaily = true; DailyConfig.dataStream = 2; DailyConfig.atrLength = 20; DailyConfig.atrRestartOnRoll = false;   // Rev 1.1 G15: M-DAILY from the Data2 daily series
			GxOrderPrefix = "PS23"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650)
			m_le = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "PS23LE", EOrderAction.Buy));
			m_se = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "PS23SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			NeedsDaily = true; DailyConfig.dataStream = 2; DailyConfig.atrRestartOnRoll = false;   /* owner 2026-11-16: carry the 20-day ATR over the roll (PR #46); _CustomSignal reads NeedsDaily / DailyConfig.dataStream inside base.StartCalc, so they are re-applied first */ DailyConfig.atrLength = 20;
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   /* Analyst MC17 (A2-13): DevelopingSource is an [Input]; the chart's saved value replaces the Create() value, so re-apply it */ DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _Ps23Rules.InputProblems(AcceptPeriods, TargetAtrLong, TargetAtrShort, NoEntryMinutesBeforeFlat);
			if (bad.Count > 0)
			{
				string msg = ID + " Error: invalid inputs: " + string.Join("; ", bad.ToArray());
				trace(ETraceLevel.Error, msg);
				throw new ArgumentException("_PS_23_ProfileShapeAt: " + msg);   // Rev 1.1 G13: the study stops
			}
		}

		private void resetRun()
		{
			m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false;
			m_day.Clear(); m_b30.Reset(); m_b5.Reset();
			clearPending();
			m_trigger = m_structural = m_target = m_pWidened = m_sigHigh = m_sigLow = double.NaN; m_pSide = 0;
			resetTrade();
		}

		private void clearPending() { m_armed = false; m_paused = false; m_restQty = 0; }

		private void resetTrade()
		{
			m_inTrade = false; m_side = 0; m_tradeQty = 0;
			m_fill = 0; m_mfe = 0; m_mae = 0; m_oneR = 0;
		}

		// Coder 2026-11-22 (Analyst native retest of #152: entries filled after the flat-by cutoff): no entry order is sent on or after
		// the cutoff bar (session end minus 5 minutes, early-close aware) until 18:00 ET; an order sent on that bar would fill after the cutoff.
		// Coder 2026-11-22 (owner 22:50 CT): catalogue 2.1 "no new entries after 15:30" as the NoEntryMinutesBeforeFlat input (default 25; 0 = off).
		private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }   // #146 date-aware cutoff

		/// <summary>Intra-bar order: (0) the day reset, the fill detection and the prior-profile read, before exitBar and any pending-stop resend; (1) GxMinutesToNews,
		/// exitBar; (2) the same-bar fill-and-exit check; (3) the built RTH 30-minute / 5-minute bars; (4) the pending-stop lifecycle; (5) acceptance, HL and arm.</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();
			DateTime et = ToEastern(Bars.Time[0]);
			TimeSpan closeEt = et.TimeOfDay;
			DateTime day = tradingDayKey(Bars.Time[0]);
			if (m_day.Roll(day)) newDay();                            // (0) before exitBar and the pending-stop resend
			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos);
			if (pos != 0) track();
			else if (GxInvalidate) GxInvalidate = false;
			bool rth = IsRthValueBarEt(et);
			if (!m_day.PriorRead && _Ps23Rules.LevelBar(rth, closeEt)) readPrior(day);
			GxMinutesToNews = minutesToNews();
			exitBar();                                                // (1)
			if (pos != 0) { afterExitBar(); return; }
			if (m_inTrade) onFlat();
			// Spec 39 section 5 (Rev 1.1 B2, AV-11:850-851): while flat, m_armed && !GxArmed = the resting stop filled and was stopped out on the same bar:
			// the attempt stays used, the pending stop is cleared and never resent.
			if (m_armed && !GxArmed) { clearPending(); m_day.ClearPending(); logSkip("attempt-used", "the resting stop filled and was closed on the same bar: the day's attempt stays used, no resend"); return; }

			// (3) new completed RTH 30-minute and 5-minute bars built from this closed Data1 bar.
			TimeSpan valueEnd = RthValueEndEt(day);
			double h30, l30, c30, h5, l5, c5; TimeSpan e30, e5;
			bool new30 = m_b30.Add(rth, closeEt, Bars.High[0], Bars.Low[0], Bars.Close[0], valueEnd, out h30, out l30, out c30, out e30);
			bool new5 = m_b5.Add(rth, closeEt, Bars.High[0], Bars.Low[0], Bars.Close[0], valueEnd, out h5, out l5, out c5, out e5);

			bool lostNow = false;
			if (new30 && m_day.HasPrior) lostNow = acceptance(c30, e30);   // acceptance first: the 5-minute bar ending with it is not "after" it
			EPs23Hl hl = EPs23Hl.None;
			if (new5 && m_day.HasPrior) hl = fiveMinute(h5, l5, e5);

			if (m_armed) pendingBar(day, et, rth, closeEt, lostNow, hl);   // (4)
			if (hl == EPs23Hl.Found && !m_armed) tryArm(day, et, rth, closeEt);   // (5)
			else if (m_day.HlFound && m_day.HlBlocked && !m_day.AttemptUsed && !m_armed && !m_day.AcceptanceLost) tryArm(day, et, rth, closeEt);
		}

		/// <summary>Section 4 step 1: a new trading day. A stop still pending from the prior day is disarmed (exitDisarm when GxArmed while flat) and never resent.</summary>
		private void newDay()
		{
			if (m_armed && GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
			clearPending();
			m_b30.Reset(); m_b5.Reset();
		}

		/// <summary>Section 4 steps 1-2, once per day on the level bar: the prior RTH profile and its shape, frozen for the day.</summary>
		private void readPrior(DateTime day)
		{
			VpExtra prior = null;
			try { prior = PriorRthProfile(); } catch (Exception) { prior = null; }
			double atr = double.NaN;
			try { if (DailyContext != null) atr = DailyContext.Atr20d; } catch (Exception) { atr = double.NaN; }
			bool partial = prior != null && prior.isPartial;
			bool crosses = prior != null && (prior.crossesRoll || profileCrossesRoll(prior));
			double poc = prior != null ? prior.poc : double.NaN;
			string key = _Ps23Rules.PriorCheck(prior != null, partial, poc, atr, crosses);
			string d = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
			if (key != null)
			{
				m_day.NoPrior();
				if (key == "warmup") logSkip(key, "day " + d + ": prior RTH profile(" + (prior != null) + ") partial(" + partial + ") poc(" + _Ps23Rules.Num(poc) + ") atr20d(" + _Ps23Rules.Num(atr) + ") not usable");
				else logSkip(key, "day " + d + ": the prior RTH profile spans a roll splice");
				return;
			}
			EPs23Shape shape = shapeOf(prior);
			double open = Session.rthOpen;
			int side = _Ps23Rules.SetupSide(shape, open, poc);
			m_day.SetPrior(side, poc, prior.high, prior.low, atr);
			if (traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, ID + " SHAPE day(" + d + ") shape(" + shape + ") poc(" + _Ps23Rules.Num(poc) + ") high(" + _Ps23Rules.Num(prior.high) + ") low(" + _Ps23Rules.Num(prior.low)
					+ ") rthOpen(" + _Ps23Rules.Num(open) + ") setup(" + (side > 0 ? "P" : side < 0 ? "b" : "none") + ")");
			if (side == 0) logSkip("no-shape", "day " + d + ": prior shape " + shape + ", RTH open " + _Ps23Rules.Num(open) + ", POC " + _Ps23Rules.Num(poc) + ": no PS-23 setup today");
		}

		private EPs23Shape shapeOf(VpExtra prior)
		{
			ProfileMath.Shape s;
			try { s = ProfileShape(prior); } catch (Exception) { return EPs23Shape.Unknown; }
			if (s == ProfileMath.Shape.P) return EPs23Shape.P;
			if (s == ProfileMath.Shape.b) return EPs23Shape.B;
			if (s == ProfileMath.Shape.D) return EPs23Shape.D;
			if (s == ProfileMath.Shape.Thin) return EPs23Shape.Thin;
			if (s == ProfileMath.Shape.Double) return EPs23Shape.Double;
			return EPs23Shape.Unknown;
		}

		/// <summary>Section 4 step 3 on a completed RTH 30-minute bar. Returns true when acceptance was lost on this bar.</summary>
		private bool acceptance(double close, TimeSpan end)
		{
			bool wasPending = m_armed;
			EPs23Acc ev = m_day.Thirty(close, end);
			string t = _Ps23Rules.Clock(end);
			if (ev == EPs23Acc.Counted)
			{
				bool latched = m_day.Latch(AcceptPeriods, end);
				if (journalOn()) trace(ETraceLevel.Journal, ID + " ACCEPT time(" + t + ") close(" + _Ps23Rules.Num(close) + ") count(" + m_day.AcceptCount + ")" + (latched ? " latched" : ""));
			}
			else if (ev == EPs23Acc.Reset && journalOn())
				trace(ETraceLevel.Journal, ID + " ACCEPT time(" + t + ") close(" + _Ps23Rules.Num(close) + ") count(0) reset");
			else if (ev == EPs23Acc.Lost)
			{
				if (wasPending) cancelPending("acceptance-lost", "30-minute close(" + _Ps23Rules.Num(close) + ") at " + t + " ET strictly back through the prior POC(" + _Ps23Rules.Num(m_day.Poc) + "): pending stop cancelled, attempt stays used");
				else logSkip("acceptance-lost", "30-minute close(" + _Ps23Rules.Num(close) + ") at " + t + " ET strictly back through the prior POC(" + _Ps23Rules.Num(m_day.Poc) + "): acceptance lost for the day" + (m_day.AttemptUsed ? "" : ", attempt not used"));
				return true;
			}
			return false;
		}

		/// <summary>Section 4 step 4 on a completed RTH 5-minute bar.</summary>
		private EPs23Hl fiveMinute(double high, double low, TimeSpan end)
		{
			bool wasPending = m_armed;
			EPs23Hl ev = m_day.Five(high, low, end);
			string t = _Ps23Rules.Clock(end);
			if (ev == EPs23Hl.Found && journalOn())
				trace(ETraceLevel.Journal, ID + " HL time(" + t + ") low(" + _Ps23Rules.Num(low) + ") high(" + _Ps23Rules.Num(high) + ") trigger(" + _Ps23Rules.Num(roundPx(EPriceRole.StopEntry, m_day.Side > 0, _Ps23Rules.Trigger(m_day.Side, high, low, orderTick()))) + ")" + (m_day.Side < 0 ? " (LH)" : ""));
			else if (ev == EPs23Hl.BrokenArmed)
			{
				string what = "5-minute bar " + t + " ET broke the " + (m_day.Side > 0 ? "HL low" : "LH high") + ": ";
				if (wasPending) cancelPending("hl-broken", what + "pending stop cancelled, attempt stays used, no new HL today");
				else logSkip("hl-broken", what + "attempt stays used, no new HL today");
			}
			else if (ev == EPs23Hl.BrokenUnarmed)
				logSkip("hl-broken", "5-minute bar " + t + " ET broke the unarmed " + (m_day.Side > 0 ? "HL low" : "LH high") + " (the arm was blocked): discarded, a new one may be sought while acceptance holds");
			return ev;
		}

		// ---- the arm (spec 39 section 4 steps 5-7) ----

		private void tryArm(DateTime day, DateTime et, bool rth, TimeSpan closeEt)
		{
			int side = m_day.Side;
			if (side == 0 || !m_day.HlFound || m_day.AcceptanceLost) return;
			if (m_day.AttemptUsed) return;
			double tick = orderTick();
			bool lng = side > 0;   // GX spec rev 1.4 §4.14.4 steps 1, 2 and 5: the stop entry the harder way, the structural stop and the target away from it
			double trigger = roundPx(EPriceRole.StopEntry, lng, _Ps23Rules.Trigger(side, m_day.HlHigh, m_day.HlLow, tick));
			double structural = roundPx(EPriceRole.Stop, lng, _Ps23Rules.StructuralStop(side, m_day.Poc, tick));
			double target = roundPx(EPriceRole.Target, lng, _Ps23Rules.Target(side, m_day.PriorHigh, m_day.PriorLow, side > 0 ? TargetAtrLong : TargetAtrShort, m_day.Atr));
			string hlName = side > 0 ? "HL" : "LH";
			if (sideOff(side)) { m_day.Spend(); logSkip("side-off", "side(" + side + ") " + hlName + " blocked by Side(" + Side + "): not armed, attempt used"); return; }
			if (_Ps23Rules.TriggerPassed(side, Bars.Close[0], trigger)) { m_day.Spend(); logSkip("trigger-passed", "side(" + side + ") close(" + _Ps23Rules.Num(Bars.Close[0]) + ") already " + (side > 0 ? "at or above" : "at or below") + " the trigger(" + _Ps23Rules.Num(trigger) + "): no stop, attempt used"); return; }
			string g = gateKey(day, rth, closeEt);
			if (g != null) { m_day.BlockHl(); logSkip(g, "side(" + side + ") " + gateDetail(g, day) + ": not armed, attempt kept, the " + hlName + " stays valid"); return; }
			if (!_Ps23Rules.StopOk(side, trigger, structural, tick)) { m_day.Spend(); logSkip("stop-beyond-entry", "side(" + side + ") stop(" + _Ps23Rules.Num(structural) + ") not at least 1 tick " + (side > 0 ? "below" : "above") + " the trigger(" + _Ps23Rules.Num(trigger) + ")" + (double.IsNaN(structural) || double.IsInfinity(structural) ? " risk$/ct(n/a: no stop)" : !(side * (trigger - structural) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _Ps23Rules.Num(Math.Abs(trigger - structural) * bpv()) + ")") + ": attempt used"); return; }
			if (!_Ps23Rules.TargetOk(side, target, trigger)) { m_day.Spend(); logSkip("no-target", "side(" + side + ") target(" + _Ps23Rules.Num(target) + ") not strictly " + (side > 0 ? "above" : "below") + " the trigger(" + _Ps23Rules.Num(trigger) + "): attempt used"); return; }
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, lng, _Ps23Rules.Widen(side, trigger, structural, m_floorTicks * tick));   // step 3: re-rounded, only further from the entry
			int q = proposeSize(side, trigger, structural, widened);
			if (q < 1) { m_day.Spend(); logSkip("size-0", "side(" + side + ") trigger(" + _Ps23Rules.Num(trigger) + ") widenedStop(" + _Ps23Rules.Num(widened) + ") risk$/ct(" + _Ps23Rules.Num(Math.Abs(trigger - widened) * bpv()) + ") (see the SIZE line for the binding cap): attempt used"); return; }
			m_pSide = side; m_trigger = trigger; m_structural = structural; m_target = target; m_pWidened = widened;
			m_sigHigh = m_day.HlHigh; m_sigLow = m_day.HlLow;
			m_day.Arm();                                              // the attempt is used here
			m_restQty = 0; m_paused = false;
			if (!sendStop(q)) return;
			if (journalOn())
			{
				journalArm(side > 0 ? "PS23LE" : "PS23SE", trigger, m_pWidened, target, null);
				trace(ETraceLevel.Journal, ID + " ARM " + (side > 0 ? "PS23LE" : "PS23SE") + " side(" + side + ") entry(" + _Ps23Rules.Num(trigger) + ") stop(" + _Ps23Rules.Num(structural) + ") widenedStop(" + _Ps23Rules.Num(m_pWidened)
					+ ") target(" + _Ps23Rules.Num(target) + ") qty(" + q + ") floorTicks(" + m_floorTicks + ")");
			}
			logSignal(ID, side, trigger, structural, new Dictionary<string, string> { { "poc", _Ps23Rules.Num(m_day.Poc) }, { "target", _Ps23Rules.Num(target) } }, true);
		}

		/// <summary>Section 5 pending-stop lifecycle on a closed Data1 bar while the stop is armed (the fill checks already done).</summary>
		private void pendingBar(DateTime day, DateTime et, bool rth, TimeSpan closeEt, bool lostNow, EPs23Hl hl)
		{
			int side = m_pSide;
			if (lostNow || hl == EPs23Hl.BrokenArmed) return;          // already cancelled by acceptance() / fiveMinute()
			if (rollDay(day) || rollResetOn(1)) { cancelPending("roll-window", "side(" + side + ") roll-window day or roll reset: pending stop cancelled, attempt stays used"); return; }
			if (!entryOpen()) { cancelPending("entry-expired", "side(" + side + ") bar " + _Ps23Rules.Clock(closeEt) + " ET at or after the entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + "): pending stop cancelled, never carried overnight"); return; }
			if (EventBlackout || newsWindow()) { m_paused = true; return; }   // paused: not resent
			if (m_paused)
			{
				m_paused = false;
				if (_Ps23Rules.TriggerPassed(side, Bars.Close[0], m_trigger)) { cancelPending("trigger-passed", "side(" + side + ") first resend after a blackout / news pause: close(" + _Ps23Rules.Num(Bars.Close[0]) + ") already through the trigger(" + _Ps23Rules.Num(m_trigger) + "): pending stop cancelled"); return; }
			}
			if (!rth || _Ps23Rules.OpeningBlock(closeEt)) return;      // resend only on an RTH bar at or after 09:45 ET
			int q = proposeSize(side, m_trigger, m_structural, m_pWidened);
			if (q < 1) { cancelPending("size-0", "side(" + side + ") pending stop(" + _Ps23Rules.Num(m_trigger) + ") sizer q 0 (see the SIZE line for the binding cap): stop cancelled, attempt stays used"); return; }
			sendStop(q);
		}

		/// <summary>exitPlan again only when the quantity changed (Rev 1.1 B2), then the stop Send through the entry cut-off.</summary>
		private bool sendStop(int q)
		{
			int side = m_pSide;
			string name = side > 0 ? "PS23LE" : "PS23SE";
			if (q != m_restQty)
			{
				configureGx(m_trigger, m_target);
				double gxStop = exitPlan(side > 0, m_trigger, m_structural, q, market(), name);
				if (double.IsNaN(gxStop)) { cancelPending("plan-rejected", "side(" + side + ") GX exitPlan rejected the plan"); return false; }
				m_pWidened = gxStop; m_restQty = q;
			}
			m_armed = true;
			if (side > 0) (entryOpen() ? m_le : null)?.Send(m_trigger, q);
			else (entryOpen() ? m_se : null)?.Send(m_trigger, q);
			return true;
		}

		/// <summary>Every cancel path (Rev 1.1 G1): clears the pending stop, m_armed and m_restQty, and calls exitDisarm() when GxArmed while flat.</summary>
		private void cancelPending(string key, string detail)
		{
			m_day.ClearPending();
			clearPending();
			if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
			logSkip(key, detail);
		}

		private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }

		/// <summary>Section 4 step 6 gates: null when open, else the skip key. None of these consumes the attempt.</summary>
		private string gateKey(DateTime day, bool rth, TimeSpan closeEt)
		{
			if (rollDay(day)) return "roll-window";
			if (EventBlackout) return "event-blackout";
			if (newsWindow()) return "news";
			if (!rth || _Ps23Rules.OpeningBlock(closeEt)) return "opening-block";
			if (!entryOpen()) return "entry-cutoff";
			return null;
		}

		private string gateDetail(string key, DateTime day)
		{
			TimeSpan t = ToEastern(Bars.Time[0]).TimeOfDay;
			if (key == "roll-window") return "trading day " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " is a roll-window day";
			if (key == "event-blackout") return "tier-1 blackout -2/+10 at " + _Ps23Rules.Clock(t) + " ET";
			if (key == "news") return "minutesTo(" + _Ps23Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + ")";
			if (key == "opening-block") return "bar " + _Ps23Rules.Clock(t) + " ET before 09:45 ET";
			return "bar " + _Ps23Rules.Clock(t) + " ET at or after the entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + ")";
		}

		private bool sideOff(int side) { return _Ps23Rules.SideOff(side, Side != ESide.ShortOnly, Side != ESide.LongOnly); }

		// ---- GX (spec 39 section 5) ----

		private void configureGx(double plannedEntry, double target)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = ETargetMode.SingleTarget;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = -1;   // 15:55 ET (RTH close - 5 min, early-close aware)
			GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;
			GxConfig.MaxHoldDays = 0;
			GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;
			GxConfig.NewsExitMinutes = NewsExitMinutes;
		}

		private ExitMarket market()
		{
			ExitMarket mkt = new ExitMarket();
			mkt.Tick = orderTick(); mkt.FloorTicks = m_floorTicks;
			try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			mkt.EntryStop = m_structural; mkt.SignalLow = m_sigLow; mkt.SignalHigh = m_sigHigh;   // the HL / LH bar
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);   // Data1 minutes
			return mkt;
		}

		// ---- position ----

		private void onFill(int pos)
		{
			m_inTrade = true;
			m_side = pos > 0 ? +1 : -1;
			m_day.ClearPending(); m_day.Spend();
			clearPending();
			m_fill = StrategyInfo.AvgEntryPrice;
			m_mfe = 0; m_mae = 0; m_netAtEntry = NetProfit;
		}

		private void track()
		{
			double hi = Bars.High[0], lo = Bars.Low[0];
			if (m_side > 0) { m_mfe = Math.Max(m_mfe, hi - m_fill); m_mae = Math.Max(m_mae, m_fill - lo); }
			else { m_mfe = Math.Max(m_mfe, m_fill - lo); m_mae = Math.Max(m_mae, hi - m_fill); }
		}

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
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Ps23Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ")");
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

		// ---- logging and helpers ----

		/// <summary>optionalCostFloor(1) (Ettienne 2026-12-20, all signals): a symbol with no cost row logs one startup Warning and gets no floor (0: the stop
		/// is not widened); a known floor is used. Resolved once per run (m_floorResolved reset in resetRun).</summary>
		private void ensureFloor()
		{
			if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }
		}

		private void logCfg()
		{
			m_cfgLogged = true;
			ensureFloor();
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") acceptPeriods(" + AcceptPeriods + ") targetAtr(" + _Ps23Rules.Num(TargetAtrLong) + "/" + _Ps23Rules.Num(TargetAtrShort)
				+ ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ") signal(prior Own RTH shape; 30-minute / 5-minute bars built from Data1) daily(Data" + DailyConfig.dataStream
				+ ") session(flat-by 15:55 ET, cut-off " + NoEntryMinutesBeforeFlat + " min) newsExitMin(" + (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off")
				+ ") sizing(" + SizingMode + " risk " + _Ps23Rules.Num(RiskPct) + ") family(" + PortfolioFamily + ")");
		}

		private double minutesToNews()
		{
			if (NewsExitMinutes <= 0) return double.NaN;
			try { var e = EventCalendar; return e != null ? e.MinutesTo(EEventTier.T1) : double.NaN; } catch (Exception) { return double.NaN; }
		}

		/// <summary>Prog 7.6: 0 &lt; MinutesTo(T1) &lt; NewsExitMinutes + bar minutes blocks new entries (PS-25:1069).</summary>
		private bool newsWindow()
		{
			if (NewsExitMinutes <= 0) return false;
			double m = minutesToNews();
			return !double.IsNaN(m) && m > 0 && m < NewsExitMinutes + barMinutes(1);
		}

		/// <summary>Bar minutes of a stream (private per strategy, as PS-19:798): 1 for a non-minute or unreadable resolution.</summary>
		private int barMinutes(int ds)
		{
			try { Resolution r = BarsOfData(ds).Info.Resolution; if (r.Type == EResolution.Minute && r.Size > 0) return (int)r.Size; } catch (Exception) { }
			return 1;
		}
	}
}
#endif
