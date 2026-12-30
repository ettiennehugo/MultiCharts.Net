// ## 1. Identity
// Catalogue ID: TS-06
// ID mapping: TS-06 -> _TS_06_OvernightInventoryCorrection.Strategy.CS (class _TS_06_OvernightInventoryCorrection).
// Name: TS-06 overnight inventory correction at the open
// Header version: 2
// Rules version: specs/strategies/17-ts-06-overnight-inventory-correction.md Rev 1.3 (locked 2026-12-27). Full-spec rebuild in place of the 2026-11 sandbox port.
// Study class: _TS_06_OvernightInventoryCorrection
// File: sandbox/_TS_06_OvernightInventoryCorrection.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/17-ts-06-overnight-inventory-correction.md Rev 1.3 (catalogue TS-06, TS-07, sections 2.1-2.3; programme overview sections 3-8, 7.6a).
// Taken from the source: the overnight (ETH) VWAP from the Globex open to the RTH open (the 09:30 bar included) frozen at the open, the inventory filter
// Session.rthOpen - V >= InventoryAtrShort x ATR20d (long: V - Session.rthOpen >= InventoryAtrLong x ATR20d), the open inside the prior RTH value area, the
// 09:35-09:45 ET window, the first 1-minute lower high High[0] < High[1] (long: higher low Low[0] > Low[1]), the sell-stop 1 tick below the signal bar
// (long: buy-stop 1 tick above), the stop at the overnight extreme (Session.ethHigh / ethLow, variant 0.5 x ATR5), the target at V, the 10:15 ET clock exit.
// Research assumption: the long side is the locked mechanical mirror, flagged "long side unconfirmed" until reviewed (spec 17 section 14 item 3).
// The port (Gate, ExitMode, hostGate / entryCutoff, sandboxBook, the 40-minute TimeStopMinutes, the host-kept m_onHigh) is replaced by this rebuild;
// the file and class name are kept (spec 17 section 14 item 8).
//
// ## 3. Hypothesis
// Mechanism: when the overnight session is heavily one-sided but the RTH open is still inside prior value, the overnight inventory is early; its partial
// liquidation in the first 30 minutes pulls price back toward the ETH VWAP (catalogue TS-06, a hypothesis; Dalton, Keller B3).
// Link: specs/strategies/17-ts-06-overnight-inventory-correction.md section 1. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: the Data1 bars of the overnight session (ET close after the Globex open, or at or before the RTH open, 09:30 included) build the ETH VWAP V;
// at the first RTH bar V is frozen and the day's filters run once (prior RTH profile present and not across a roll splice, ATR20d warm, the open inside
// [prior VAL, prior VAH], the inventory threshold on one side). In [EntryStartHHMM, EntryEndHHMM] ET the first 1-minute lower high (long: higher low)
// locks the trigger 1 tick beyond the signal bar and arms the stop entry, re-sent on every closed Data1 bar while pending until EntryEndHHMM.
// Management: on the first closed Data1 bar at or after TimeStopHHMM ET in position the host sets GxInvalidate before exitBar; GX exits at market next bar
// (INVALIDATE, logged TIME). No break-even, no trail, no adds.
// Exit: GX stop TS06LS / TS06SS, target TS06LT / TS06ST at V, market exits TS06LX / TS06SX (time stop, flat by 15:55 ET, news exit when NewsExitMinutes > 0).
// The host sends no exit order of its own; exitPlan is called in the same CalcBar as the first stop Send.
//
// ## 5. Timing
// Signal evaluated: closed Data1 bars only. CalcBar returns unless Bars.Status is EBarState.Close. Intra-bar order (spec 17 section 4): (1) read the ET close
// time (and ATR5 for StopMode Atr5); (2) in position at or after TimeStopHHMM set GxInvalidate; (3) exitBar; (4) the entry and pending-stop logic.
// Order sent: stop TS06LE / TS06SE on the signal bar, re-sent on every closed Data1 bar while pending; a stop sent or re-sent on the bar stamped EntryEndHHMM
// may fill on the next bar; no send after it.
// Can fill: a later Data1 bar for the resting stop. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: one attempt per trading day, both sides together. The attempt is used when the stop entry is first armed, or when the sizer returns q 0, a gate
// blocks, target-passed or bad-stop at the first signal (the first signal locks the trigger).
// Same session after a stop: no. A cancelled or expired stop does not give the attempt back.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; NQ as correlated replication (catalogue TS-06, programme overview section 6 item 8). Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Data1: @ES 1-minute, 24h Globex template (the overnight ETH bars are needed), dxFeed continuous unadjusted. Tests use data through 2024-12-31 only.
// Data2: @ES 5-minute, same symbol and 24h Globex template, continuous (overnight bars included): ATR5 = averageTrueRange(BarsOfData(2), 14) of the closed
// 5-minute bars. Required: no Data2 logs the missing series (after exitBar, so an open trade keeps GX and the 10:15 exit) and trades nothing.
// Further series: a 1-day series for ThreeCap as Data3 (the research chart sets AdvDataStream = 3; the input default stays 0 = not set).
// Warmup: one completed Own RTH profile (the prior value area), DailyContext.Atr20d (20 daily true ranges), ETH bars for V; 15 closed 5-minute bars for ATR5.
//
// ## 9. Entry and filters
// All of these must be true: a prior RTH profile that does not cross a roll splice, ATR20d > 0, V and the RTH open known, the open inside [prior VAL, prior VAH],
// the inventory threshold on the side, the Side input allows the side, not a roll-window day (IsRollWindow(day) || rollOn(1)), no EventBlackout, not inside
// the NewsExitMinutes window, the entry cut-off open, the bar in [EntryStartHHMM, EntryEndHHMM], the first lower high (long: higher low), the attempt unused,
// V beyond the planned entry, the overnight extreme on the protective side (StopMode OvernightExtreme) and a sizer q of at least 1.
// Skip when: warmup, no-inventory, open-outside-value, prior-crosses-roll, target-passed, bad-stop, expired, roll-window, news, event-blackout, cutoff, side-off,
// size-0, attempt-used, plan-rejected (rate-limited Info lines through logSkip, each naming the condition).
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, entry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview section 7.8.1), or FixedContracts in the
// mechanics mode, on the arming bar and every pending bar.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a
// rate-limited size-0 line, never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: TS06LE / TS06SE (stop, Contracts.UserSpecified with q in Send).
// Exit orders: GX only (prefix TS06): TS06LS / TS06SS stop, TS06LT1 / TS06ST1 (unused with SingleTarget), TS06LT / TS06ST target, TS06LX / TS06SX market exits,
// TS06LF / TS06SF protective stops. The host creates no exit orders.
// Fill assumption: a stop rests until filled, cancelled or expired. IOG is off; Bar Magnifier off by default. Opening-bar slippage of 2 ticks is a fill-model assumption.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: at or after TimeStopHHMM ET the host sets GxInvalidate; then GxMinutesToNews = minutesToNews() and exitBar on every closed Data1 bar.
// GxInvalidate is cleared whenever flat. No break-even, no trail, no partial, no adds.
//
// ## 13. Exits
// Hard stop: StopMode OvernightExtreme: the ON high Session.ethHigh (long: the ON low Session.ethLow); Atr5: planned entry + StopAtrShort x ATR5 (long: - StopAtrLong x ATR5);
// widened to optionalCostFloor(1) ticks from the planned entry when shorter; GX EntryProvided. OvernightExtreme only: an extreme at or beyond the planned entry skips bad-stop.
// Target: GX SingleTarget, FinalTargetUnit Points, FinalTargetValue = |V - planned entry|; target-passed skip when V is not beyond the entry.
// Time exit: 10:15 ET through GxInvalidate (TimeStopHHMM); flat by 15:55 ET safety net (GxConfig.SessionExit = FlatBy, FlatByHHMM = -1, early-close aware);
// TimeStopBars / TimeStopMinutes / MaxHoldDays 0. No overnight hold.
// Invalidation: before the fill, EntryEndHHMM passing, a gate or size-0 cancels the pending stop (exitDisarm when GxArmed, logged).
//
// ## 14. Regimes
// Suitable: one-sided overnight sessions that open back inside prior value.
// Unsuitable: opens outside value (initiative), roll-window days, tier-1 news windows.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "TS").
// Engines enabled: F-SESS (Session.rthOpen, Session.ethHigh / ethLow, tradingDayKey, sessionClock), F-PROF (PriorRthProfile, DevelopingSource Own, OwnProfileWindow Rth),
// M-DAILY (NeedsDaily, atrLength 20, atrRestartOnRoll false: DailyContext.Atr20d), M-EVENT (T1 -2/+10), M-INSTR (cost floor), embedded GX. The ETH VWAP is host-accumulated
// (no EVwapType gives an ETH-only VWAP).
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10 (no flatten). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; V is frozen at the first RTH bar; ATR5 reads only closed 5-minute bars (HtfClosedIndex).
// Repaint: Not applicable (closed bars only).
// Survivorship: Not applicable
// Rolls: no entry on a roll-window day (IsRollWindow(day) || rollOn(1)); a prior RTH profile across a splice gives no setup (prior-crosses-roll, read through
// profileCrossesRoll because PriorRthProfile() does not stamp VpExtra.crossesRoll); continuous unadjusted data.
// Data quality: the VWAP sums, the day state and the locked trigger live in member variables, never deep Bars[k] reads; a zero-volume bar counts with volume 1.
// Other: none.
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core is fixed; the registered sweep is InventoryAtrLong / InventoryAtrShort {0.3, 0.5} (2 cells); StopMode Atr5 is a catalogue variant.
//
// Input: Side
// Purpose: direction filter (spec 17 section 4 step 8; locked section 14 item 3).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly drops the short setup (overnight inventory long), ShortOnly the long mirror (overnight inventory short); a blocked side logs side-off and trades nothing that day.
// Interactions: the inventory filter picks at most one side per day; Side only removes it.
// Fixed or research-tuned: fixed (long side unconfirmed until reviewed)
//
// Input: StopMode
// Purpose: the stop rule (spec 17 section 5; locked section 14 item 5).
// Default: OvernightExtreme
// Units: enum ETs06Stop { OvernightExtreme, Atr5 }
// Range: OvernightExtreme, Atr5
// Effect: OvernightExtreme stops at Session.ethHigh (long: ethLow), skipping bad-stop when that extreme is at or beyond the planned entry; Atr5 stops StopAtrShort x ATR5 above the planned entry (long: StopAtrLong x ATR5 below); both are widened to the cost floor.
// Interactions: StopAtrLong / StopAtrShort and Data2 (ATR5) matter only with Atr5; a wider stop lowers qR.
// Fixed or research-tuned: catalogue variant
//
// Input: InventoryAtrLong
// Purpose: the long (overnight inventory short) threshold (spec 17 section 5a).
// Default: 0.3
// Units: multiple of ATR20d (not a percentage)
// Range: greater than 0 (0 or less is invalid: an Error line, no trades this run)
// Effect: the long side qualifies when V - Session.rthOpen >= InventoryAtrLong x ATR20d; larger values keep only more stretched overnight sessions.
// Interactions: ATR20d (M-DAILY, 20 days); the open must also be inside the prior value area.
// Fixed or research-tuned: research-tuned (sweep {0.3, 0.5})
//
// Input: InventoryAtrShort
// Purpose: the short (overnight inventory long) threshold (spec 17 section 4 step 2).
// Default: 0.3
// Units: multiple of ATR20d (not a percentage)
// Range: greater than 0 (0 or less is invalid: an Error line, no trades this run)
// Effect: the short side qualifies when Session.rthOpen - V >= InventoryAtrShort x ATR20d; larger values keep only more stretched overnight sessions.
// Interactions: ATR20d (M-DAILY, 20 days); the open must also be inside the prior value area.
// Fixed or research-tuned: research-tuned (sweep {0.3, 0.5})
//
// Input: StopAtrLong
// Purpose: the long stop distance for StopMode Atr5 (spec 17 section 5a).
// Default: 0.5
// Units: multiple of ATR5, the ATR(14) of the 5-minute Data2 bars (not a percentage)
// Range: greater than 0 (0 or less is invalid: an Error line, no trades this run)
// Effect: the long stop is the planned entry - StopAtrLong x ATR5, widened to the cost floor.
// Interactions: used only when StopMode = Atr5; a larger value lowers qR.
// Fixed or research-tuned: catalogue variant
//
// Input: StopAtrShort
// Purpose: the short stop distance for StopMode Atr5 (spec 17 section 5).
// Default: 0.5
// Units: multiple of ATR5, the ATR(14) of the 5-minute Data2 bars (not a percentage)
// Range: greater than 0 (0 or less is invalid: an Error line, no trades this run)
// Effect: the short stop is the planned entry + StopAtrShort x ATR5, widened to the cost floor.
// Interactions: used only when StopMode = Atr5; a larger value lowers qR.
// Fixed or research-tuned: catalogue variant
//
// Input: EntryStartHHMM
// Purpose: the entry window start (spec 17 section 4 step 3; locked section 14 item 1).
// Default: 935 (09:35 ET)
// Units: ET HHMM of the Data1 bar close time
// Range: a valid HHMM with 0931 <= value < 0945, and before EntryEndHHMM (outside is invalid: an Error line, no trades this run)
// Effect: a lower high (long: higher low) on a bar closing before this time does not signal.
// Interactions: EntryEndHHMM; TS-06 is an opening idea, so the shared 09:30-09:45 block does not apply.
// Fixed or research-tuned: fixed (catalogue TS-06)
//
// Input: EntryEndHHMM
// Purpose: the entry window end (spec 17 section 4 step 3).
// Default: 945 (09:45 ET)
// Units: ET HHMM of the Data1 bar close time
// Range: a valid HHMM with value > 0935, after EntryStartHHMM and before TimeStopHHMM (outside is invalid: an Error line, no trades this run)
// Effect: the last bar that may signal, send or re-send the stop; a stop re-sent on this bar may fill on the next bar; a pending stop is cancelled (expired) on the first bar after it.
// Interactions: must be before TimeStopHHMM.
// Fixed or research-tuned: fixed (catalogue TS-06)
//
// Input: TimeStopHHMM
// Purpose: the clock time stop (spec 17 section 5; locked section 14 item 7).
// Default: 1015 (10:15 ET)
// Units: ET HHMM of the Data1 bar close time
// Range: a valid HHMM with 0945 < value < 1530, and after EntryEndHHMM (outside is invalid: an Error line, no trades this run)
// Effect: on the first closed Data1 bar at or after this time in position the host sets GxInvalidate before exitBar; GX exits at market next bar (logged TIME).
// Interactions: GxConfig.FlatByHHMM stays -1 (15:55 ET safety net); GxConfig.TimeStopMinutes stays 0.
// Fixed or research-tuned: fixed (catalogue TS-06)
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
// Effect: no entry order is sent when its fill bar would end within this many minutes of the date-aware flat-by cutoff; the 09:35-09:45 window is far from it on normal days.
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
// Predeclared before any result was read: yes, 2026-11-15 (kept for the 2026-12-27 rebuild). No result for this file has been read.
// catalogue-default: judge this file by its catalogue kill (no better than a random-time entry at the same time on qualifying days, K-RT), catalogue section 2.3. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/Ts06Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified.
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
// journalArm name: TS06LE / TS06SE.
// logSignal tag: TS-06
// Skip / flatten lines: TS-06 CFG / OPEN / SIGNAL / ARM / TIME-STOP / EXIT, and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the skip lines). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together,
// also rename the internal _Ts06Rules, _Ts06EthVwap and _Ts06Day.
// The pure rules (_Ts06Rules, _Ts06EthVwap, _Ts06Day) compile off-MC under TS06_OFFMC for tests/Ts06Tests; the strategy class is behind #if !TS06_OFFMC.
// No sandbox file derives from this class.
// IOG is disabled.


using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>TS-06 rules that do not touch MultiCharts (spec 17 sections 3, 4, 5, 5a, 8). tests/Ts06Tests compiles this file with TS06_OFFMC.</summary>
	internal static class _Ts06Rules
	{
		/// <summary>Section 3: the typical price (H + L + C) / 3.</summary>
		public static double Typical(double high, double low, double close) { return (high + low + close) / 3.0; }
		/// <summary>Section 3: v = max(1, volume), so a zero-volume bar still counts once (NaN counts as 1).</summary>
		public static double Weight(double volume) { return double.IsNaN(volume) ? 1.0 : Math.Max(1.0, volume); }

		/// <summary>Section 3 / 4 step 1: a Data1 bar belongs to the overnight (ETH) VWAP when it is not an RTH value bar and it closes on the evening before the
		/// Globex trading day, or at or before the RTH open (the 09:30 bar included), the same bars as Session.ethHigh / ethLow.</summary>
		public static bool EthBar(bool rthValueBar, bool sameCalendarDay, TimeSpan closeEt, TimeSpan rthStart)
		{
			return !rthValueBar && (!sameCalendarDay || closeEt <= rthStart);
		}

		/// <summary>One true range: max(high - low, |high - prevClose|, |low - prevClose|).</summary>
		public static double TrueRange(double high, double low, double prevClose)
		{
			return Math.Max(high - low, Math.Max(Math.Abs(high - prevClose), Math.Abs(low - prevClose)));
		}

		/// <summary>Section 4 step 2 / 5a: the day's filters, run once at the first RTH bar. Returns null when one side qualifies (side = +1 long, -1 short), else the
		/// skip key: warmup (no prior RTH profile, ATR20d not warm, V or the RTH open unknown), prior-crosses-roll, open-outside-value, no-inventory.</summary>
		public static string Context(bool hasPrior, bool priorCrossesRoll, double atr20d, double v, double rthOpen, double priorVah, double priorVal,
			double invLong, double invShort, out int side)
		{
			side = 0;
			if (!hasPrior || double.IsNaN(atr20d) || !(atr20d > 0) || double.IsNaN(v) || !(v > 0) || double.IsNaN(rthOpen) || !(rthOpen > 0)) return "warmup";
			if (priorCrossesRoll) return "prior-crosses-roll";
			if (!(rthOpen >= priorVal && rthOpen <= priorVah)) return "open-outside-value";
			if (rthOpen - v >= invShort * atr20d) { side = -1; return null; }   // overnight inventory long: fade it short
			if (v - rthOpen >= invLong * atr20d) { side = +1; return null; }    // overnight inventory short: the long mirror
			return "no-inventory";
		}

		/// <summary>Section 4 step 3: the ET close time is in [start, end], both inclusive.</summary>
		public static bool InWindow(TimeSpan closeEt, int startHhmm, int endHhmm) { return closeEt >= Hhmm(startHhmm) && closeEt <= Hhmm(endHhmm); }

		/// <summary>Section 4 step 4 / 5a (locked section 14 item 4): short needs a lower high High[0] &lt; High[1], long a higher low Low[0] &gt; Low[1].</summary>
		public static bool Signal(int side, double high0, double high1, double low0, double low1)
		{
			return side > 0 ? low0 > low1 : side < 0 && high0 < high1;
		}

		/// <summary>Section 4 step 5 / 5a: sell-stop 1 tick below the signal bar's low (long: buy-stop 1 tick above its high).</summary>
		public static double Trigger(int side, double high, double low, double tick) { return side > 0 ? high + tick : low - tick; }

		/// <summary>Section 5 (locked section 14 item 5): the structural stop. OvernightExtreme (atr5Mode false): the ON high (long: the ON low);
		/// Atr5 (atr5Mode true): the planned entry + stopAtr x ATR5 (long: - stopAtr x ATR5).</summary>
		public static double Stop(int side, bool atr5Mode, double entry, double onHigh, double onLow, double atr5, double stopAtr)
		{
			if (atr5Mode) return side > 0 ? entry - stopAtr * atr5 : entry + stopAtr * atr5;
			return side > 0 ? onLow : onHigh;
		}

		/// <summary>Section 5 (R1): with StopMode OvernightExtreme only, an ON high at or below the planned short entry (long: an ON low at or above the planned
		/// long entry, or an unknown extreme) is a structural stop on the wrong side: bad-stop. Atr5 is measured from the entry, so it never gives bad-stop.</summary>
		public static bool BadStop(int side, bool atr5Mode, double entry, double structural)
		{
			if (atr5Mode) return false;
			if (double.IsNaN(structural) || !(structural > 0)) return true;
			return side > 0 ? structural >= entry : structural <= entry;
		}

		/// <summary>The cost floor: the stop at least floorDist from the planned entry (long min, short max); 0 leaves the stop unchanged.</summary>
		public static double Widen(int side, double entry, double stop, double floorDist)
		{
			if (!(floorDist > 0)) return stop;
			return side > 0 ? Math.Min(stop, entry - floorDist) : Math.Max(stop, entry + floorDist);
		}

		/// <summary>The stop sits on the protective side of the planned entry.</summary>
		/// <summary>GX spec rev 1.3 §4.14.4 step 4: the stop is at least 1 tick beyond the planned entry; tick-relative tolerance 1e-6 x tick, exact on grid prices for any tick size.</summary>
		public static bool StopOk(int side, double entry, double stop, double tick)
		{
			if (double.IsNaN(entry) || double.IsNaN(stop)) return false;
			double tol = 1e-6 * tick;
			return side > 0 ? stop <= entry - tick + tol : side < 0 && stop >= entry + tick - tol;
		}
		public static bool StopValid(int side, double entry, double stop)
		{
			if (double.IsNaN(entry) || double.IsNaN(stop)) return false;
			return side > 0 ? stop < entry : stop > entry;
		}

		/// <summary>Section 4 step 5 / 5a: the target V must be beyond the planned entry (short below, long above), else target-passed.</summary>
		public static bool TargetOk(int side, double v, double entry)
		{
			if (double.IsNaN(v) || double.IsNaN(entry)) return false;
			return side > 0 ? v > entry : v < entry;
		}

		/// <summary>Section 5 pending lifecycle: the Data1 ET close time has passed EntryEndHHMM (no send or re-send after the EntryEndHHMM bar).</summary>
		public static bool Expired(TimeSpan closeEt, int endHhmm) { return closeEt > Hhmm(endHhmm); }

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

		/// <summary>StartCalc validation of the strategy inputs (spec 17 section 8.1 ranges). Empty when every input is valid.</summary>
		public static List<string> InputProblems(double invLong, double invShort, double stopAtrLong, double stopAtrShort, int entryStart, int entryEnd, int timeStop,
			int newsExitMinutes, int noEntryMinutes)
		{
			var bad = new List<string>();
			if (double.IsNaN(invLong) || !(invLong > 0)) bad.Add("InventoryAtrLong(" + Num(invLong) + ") must be > 0");
			if (double.IsNaN(invShort) || !(invShort > 0)) bad.Add("InventoryAtrShort(" + Num(invShort) + ") must be > 0");
			if (double.IsNaN(stopAtrLong) || !(stopAtrLong > 0)) bad.Add("StopAtrLong(" + Num(stopAtrLong) + ") must be > 0");
			if (double.IsNaN(stopAtrShort) || !(stopAtrShort > 0)) bad.Add("StopAtrShort(" + Num(stopAtrShort) + ") must be > 0");
			bool startOk = ValidHhmm(entryStart) && entryStart >= 931 && entryStart < 945;
			bool endOk = ValidHhmm(entryEnd) && entryEnd > 935;
			bool stopOk = ValidHhmm(timeStop) && timeStop > 945 && timeStop < 1530;
			if (!startOk) bad.Add("EntryStartHHMM(" + entryStart + ") must be a valid HHMM in [0931, 0945)");
			if (!endOk) bad.Add("EntryEndHHMM(" + entryEnd + ") must be a valid HHMM after 0935");
			if (!stopOk) bad.Add("TimeStopHHMM(" + timeStop + ") must be a valid HHMM in (0945, 1530)");
			if (startOk && endOk && entryStart >= entryEnd) bad.Add("EntryStartHHMM(" + entryStart + ") must be before EntryEndHHMM(" + entryEnd + ")");
			if (endOk && stopOk && entryEnd >= timeStop) bad.Add("EntryEndHHMM(" + entryEnd + ") must be before TimeStopHHMM(" + timeStop + ")");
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

	/// <summary>Section 3 (locked section 14 item 2): the overnight ETH VWAP, the volume-weighted typical price of the ETH Data1 bars (v = max(1, volume)),
	/// reset each trading day and frozen at the first RTH bar (later Add calls are ignored).</summary>
	internal sealed class _Ts06EthVwap
	{
		public double Spv { get; private set; }
		public double Sv { get; private set; }
		public int Bars { get; private set; }
		public bool Frozen { get; private set; }

		public void Reset() { Spv = Sv = 0; Bars = 0; Frozen = false; }

		/// <summary>Adds one ETH bar; false (ignored) once frozen.</summary>
		public bool Add(double high, double low, double close, double volume)
		{
			if (Frozen) return false;
			double v = _Ts06Rules.Weight(volume);
			Spv += _Ts06Rules.Typical(high, low, close) * v; Sv += v; Bars++;
			return true;
		}

		public void Freeze() { Frozen = true; }
		public double Value { get { return Sv > 0 ? Spv / Sv : double.NaN; } }
	}

	/// <summary>The day's TS-06 state (spec 17 section 4 steps 1-8, section 5 attempts): the ETH VWAP, the opening filters, the locked trigger and the one attempt.</summary>
	internal sealed class _Ts06Day
	{
		public readonly _Ts06EthVwap Vwap = new _Ts06EthVwap();
		public DateTime Day { get; private set; }
		/// <summary>The opening filters ran (first RTH bar); V is frozen.</summary>
		public bool Opened { get; private set; }
		/// <summary>The candidate side after the opening filters and the Side input (+1 long, -1 short, 0 none).</summary>
		public int Side { get; private set; }
		public double V { get; private set; }
		public double OnHigh { get; private set; }
		public double OnLow { get; private set; }
		public bool Locked { get; private set; }
		public bool Used { get; private set; }
		public bool Pending { get; private set; }
		public double Trigger { get; private set; }
		public double Stop { get; private set; }
		public double Target { get; private set; }

		public _Ts06Day() { Reset(); }

		public void Reset()
		{
			Day = DateTime.MinValue; Vwap.Reset();
			Opened = Locked = Used = Pending = false; Side = 0;
			V = OnHigh = OnLow = Trigger = Stop = Target = double.NaN;
		}

		/// <summary>A new trading day starts a fresh state (the VWAP sums reset); true when the day changed.</summary>
		public bool Roll(DateTime day)
		{
			if (day == Day) return false;
			Reset(); Day = day;
			return true;
		}

		/// <summary>First RTH bar: freezes the VWAP and records V, the overnight extremes and the candidate side (0 = no setup today).</summary>
		public void Open(int side, double onHigh, double onLow)
		{
			Vwap.Freeze();
			Opened = true; V = Vwap.Value; OnHigh = onHigh; OnLow = onLow; Side = side;
		}

		/// <summary>Locks the first signal's trigger, structural stop and target.</summary>
		public void Lock(double trigger, double stop, double target) { Locked = true; Trigger = trigger; Stop = stop; Target = target; }
		/// <summary>Arms the stop entry: the attempt is used here.</summary>
		public void Arm() { Used = true; Pending = true; }
		/// <summary>Uses the attempt without a resting stop (a gate, target-passed, bad-stop, warmup or a rejected plan at the first signal).</summary>
		public void Spend() { Used = true; Pending = false; }
		/// <summary>Cancels the pending stop (expiry, a gate, size-0, the fill-bar stop-out). The attempt stays used.</summary>
		public void Cancel() { Pending = false; Used = true; }
		/// <summary>The pending stop filled.</summary>
		public void Filled() { Pending = false; Used = true; }
	}
}

#if !TS06_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _TS_06_OvernightInventoryCorrection : _VolumeProfileFuturesBase
	{
		// Spec 17 section 8.1: typed nested enums.
		public enum ESide { Both, LongOnly, ShortOnly }                 // default Both (locked mirror)
		public enum ETs06Stop { OvernightExtreme, Atr5 }                // default OvernightExtreme

		private const string ID = "TS-06";
		private const string RulesVersion = "spec17-rev1.3";

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public ESide Side { get; set; }
		[Input] public ETs06Stop StopMode { get; set; }
		[Input] public double InventoryAtrLong { get; set; }
		[Input] public double InventoryAtrShort { get; set; }
		[Input] public double StopAtrLong { get; set; }
		[Input] public double StopAtrShort { get; set; }
		[Input] public int EntryStartHHMM { get; set; }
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

		public _TS_06_OvernightInventoryCorrection(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Side = ESide.Both; StopMode = ETs06Stop.OvernightExtreme;
			InventoryAtrLong = 0.3; InventoryAtrShort = 0.3;
			StopAtrLong = 0.5; StopAtrShort = 0.5;
			EntryStartHHMM = 935; EntryEndHHMM = 945; TimeStopHHMM = 1015;
			NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "TS"; } }

		private IOrderPriced m_leStp, m_seStp;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_invalid, m_cfgLogged, m_floorResolved;
		private int m_floorTicks;
		private readonly _Ts06Day m_day = new _Ts06Day();
		private double m_atr5;

		// Pending stop entry (spec 17 section 5).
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
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   // PriorRthProfile() reads the completed Own RTH profile
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			GxOrderPrefix = "TS06"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650, I1)
			m_leStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "TS06LE", EOrderAction.Buy));
			m_seStp = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "TS06SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			NeedsDaily = true; DailyConfig.atrRestartOnRoll = false;   /* owner 2026-11-16: carry the 20-day ATR over the roll (PR #46) */ DailyConfig.atrLength = 20;
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   /* Analyst MC17 (A2-13): DevelopingSource is an [Input]; the chart's saved value replaces the Create() value, so re-apply it */ DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _Ts06Rules.InputProblems(InventoryAtrLong, InventoryAtrShort, StopAtrLong, StopAtrShort, EntryStartHHMM, EntryEndHHMM, TimeStopHHMM, NewsExitMinutes, NoEntryMinutesBeforeFlat);
			if (bad.Count > 0)
			{
				m_invalid = true;
				trace(ETraceLevel.Error, ID + " Error: invalid inputs, no trades this run: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_invalid = false; m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false;
			m_day.Reset(); m_atr5 = 0;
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

		/// <summary>Spec 17 section 4 intra-bar order: (1) the ET close time (and ATR5 for StopMode Atr5); (2) in position at or after TimeStopHHMM set GxInvalidate;
		/// (3) exitBar; (4) the entry and pending-stop logic. The ETH VWAP and the opening filters run first on every closed Data1 bar.</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();
			DateTime et = ToEastern(Bars.Time[0]);
			TimeSpan closeEt = et.TimeOfDay;                          // (1)
			DateTime day = tradingDayKey(Bars.Time[0]);
			if (m_day.Roll(day)) newDay();
			accumulate(et, day);
			if (!m_day.Opened && IsRthValueBarEt(et) && Session != null && Session.rthOpen > 0) openDay(day);
			if (StopMode == ETs06Stop.Atr5 && IsExist(2)) m_atr5 = atr5();
			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos);
			if (pos != 0)
			{
				track();
				if (!GxInvalidate && _Ts06Rules.TimeStopDue(closeEt, TimeStopHHMM))   // (2) before exitBar, so the time stop is never one bar late
				{
					GxInvalidate = true;   // GX exits at market next bar, reason INVALIDATE (logged TIME); the host sends no TS06LX / TS06SX
					if (journalOn()) trace(ETraceLevel.Journal, ID + " TIME-STOP side(" + m_side + ") bar(" + closeEt.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET) timeStop(" + TimeStopHHMM + "): GxInvalidate before exitBar");
				}
			}
			else if (GxInvalidate) GxInvalidate = false;              // cleared whenever flat (section 5, PS-02:823)
			GxMinutesToNews = minutesToNews();
			exitBar();                                                // (3)
			if (pos != 0) { afterExitBar(); return; }
			if (m_inTrade) onFlat(closeEt);
			// Spec 17 section 5: while flat, armed && !GxArmed = the resting stop filled and was stopped out on the same bar: the attempt is used, nothing re-arms.
			if (m_armed && !GxArmed) { m_armed = false; m_restQty = 0; m_day.Cancel(); return; }
			if (m_invalid) return;
			if (!IsExist(2)) { logMissingData("Data2"); return; }     // after exitBar (spec 17 Rev 1.2 R2)
			if (m_day.Pending) { pendingBar(day, closeEt); return; }  // (4)
			signalBar(day, closeEt);
		}

		/// <summary>A new trading day: a stop still resting from the prior day is disarmed (it cannot be pending past EntryEndHHMM, so this is a safety net).</summary>
		private void newDay()
		{
			if (m_armed && GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
			m_armed = false; m_restQty = 0; m_pWidened = double.NaN; m_sigHigh = m_sigLow = double.NaN;
		}

		/// <summary>Section 3 / 4 step 1: the overnight bars (ET close after the Globex open, or at or before the RTH open, 09:30 included) add to the ETH VWAP until it freezes.</summary>
		private void accumulate(DateTime et, DateTime day)
		{
			if (m_day.Vwap.Frozen) return;
			if (!_Ts06Rules.EthBar(IsRthValueBarEt(et), et.Date == day.Date, et.TimeOfDay, m_rthStart)) return;
			m_day.Vwap.Add(Bars.High[0], Bars.Low[0], Bars.Close[0], Bars.Volume[0]);
		}

		/// <summary>Section 4 step 2 / 5a, once per day at the first RTH bar: freeze V, read the overnight extremes (Session.ethHigh / ethLow, locked section 14 item 6),
		/// the prior RTH value area and ATR20d, and pick the candidate side. Skips are logged once.</summary>
		private void openDay(DateTime day)
		{
			double v = m_day.Vwap.Value, open = Session.rthOpen, onHigh = Session.ethHigh, onLow = Session.ethLow;
			VpExtra prior = null;
			try { prior = PriorRthProfile(); } catch (Exception) { prior = null; }
			// PriorRthProfile() does not stamp VpExtra.crossesRoll (only NakedPocs / Composite do), so the splice test also asks profileCrossesRoll directly.
			bool crosses = prior != null && (prior.crossesRoll || profileCrossesRoll(prior));
			double atr = double.NaN;
			try { atr = DailyContext != null ? DailyContext.Atr20d : double.NaN; } catch (Exception) { atr = double.NaN; }
			int side;
			string key = _Ts06Rules.Context(prior != null, crosses, atr, v, open, prior != null ? prior.vah : double.NaN, prior != null ? prior.val : double.NaN, InventoryAtrLong, InventoryAtrShort, out side);
			string d = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
			string priorVal = prior != null ? _Ts06Rules.Num(prior.val) : "NaN", priorVah = prior != null ? _Ts06Rules.Num(prior.vah) : "NaN";
			if (traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, ID + " OPEN day(" + d + ") ethVwap(" + _Ts06Rules.Num(v) + ") rthOpen(" + _Ts06Rules.Num(open) + ") onHigh(" + _Ts06Rules.Num(onHigh) + ") onLow(" + _Ts06Rules.Num(onLow)
					+ ") priorVal(" + priorVal + ") priorVah(" + priorVah + ") atr20d(" + _Ts06Rules.Num(atr) + ") ethBars(" + m_day.Vwap.Bars + ") crossesRoll(" + crosses + ") side(" + side + ")");
			if (key != null)
			{
				m_day.Open(0, onHigh, onLow);
				if (key == "warmup") logSkip(key, "day " + d + ": prior RTH profile(" + (prior != null) + ") atr20d(" + _Ts06Rules.Num(atr) + ") ethVwap(" + _Ts06Rules.Num(v) + ") rthOpen(" + _Ts06Rules.Num(open) + ") not ready");
				else if (key == "prior-crosses-roll") logSkip(key, "day " + d + ": the prior RTH profile spans a roll splice");
				else if (key == "open-outside-value") logSkip(key, "day " + d + ": rthOpen(" + _Ts06Rules.Num(open) + ") outside the prior value area [" + priorVal + ", " + priorVah + "]");
				else logSkip(key, "day " + d + ": |rthOpen(" + _Ts06Rules.Num(open) + ") - ethVwap(" + _Ts06Rules.Num(v) + ")| below InventoryAtrLong(" + _Ts06Rules.Num(InventoryAtrLong) + ") / InventoryAtrShort(" + _Ts06Rules.Num(InventoryAtrShort) + ") x atr20d(" + _Ts06Rules.Num(atr) + ")");
				return;
			}
			if (sideOff(side)) { m_day.Open(0, onHigh, onLow); logSkip("side-off", "day " + d + ": the " + (side > 0 ? "long (overnight inventory short)" : "short (overnight inventory long)") + " setup is blocked by Side(" + Side + ")"); return; }
			if (rollDay(day)) { m_day.Open(0, onHigh, onLow); logSkip("roll-window", "day " + d + ": " + gateDetail("roll-window", day) + ", no setup"); return; }
			m_day.Open(side, onHigh, onLow);
		}

		// ---- the entry (spec 17 section 4 steps 3-8) ----

		/// <summary>Flat with no pending stop: in [EntryStartHHMM, EntryEndHHMM] ET the first lower high (long: higher low) locks the trigger and arms the stop.
		/// After the attempt a later signal in the window logs attempt-used.</summary>
		private void signalBar(DateTime day, TimeSpan closeEt)
		{
			int side = m_day.Side;
			if (!m_day.Opened || side == 0) return;
			if (!_Ts06Rules.InWindow(closeEt, EntryStartHHMM, EntryEndHHMM)) return;
			if (Bars.CurrentBar < 2) return;
			if (!_Ts06Rules.Signal(side, Bars.High[0], Bars.High[1], Bars.Low[0], Bars.Low[1])) return;
			string bar = closeEt.ToString(@"hh\:mm", CultureInfo.InvariantCulture);
			if (m_day.Used) { logSkip("attempt-used", "side(" + side + ") " + (side > 0 ? "higher low" : "lower high") + " at " + bar + " ET after the day's one attempt"); return; }
			double tick = orderTick();
			m_sigHigh = Bars.High[0]; m_sigLow = Bars.Low[0];
			bool atrMode = StopMode == ETs06Stop.Atr5;
			double trigger = roundPx(EPriceRole.StopEntry, side > 0, _Ts06Rules.Trigger(side, m_sigHigh, m_sigLow, tick));   // GX spec rev 1.3 §4.14.4 step 1: the stop entry the harder way
			double structural = roundPx(EPriceRole.Stop, side > 0, _Ts06Rules.Stop(side, atrMode, trigger, m_day.OnHigh, m_day.OnLow, m_atr5, side > 0 ? StopAtrLong : StopAtrShort));   // GX spec rev 1.3 §4.14.4 step 2: the structural stop away from the entry
			double target = roundPx(EPriceRole.Target, side > 0, m_day.V);   // GX spec rev 1.3 §4.14.4 step 5: the ETH-VWAP target away from the entry
			m_day.Lock(trigger, structural, target);
			if (traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, ID + " SIGNAL side(" + side + ") barTime(" + bar + " ET) trigger(" + _Ts06Rules.Num(trigger) + ") stop(" + _Ts06Rules.Num(structural) + ") target(" + _Ts06Rules.Num(target)
					+ ") stopMode(" + StopMode + ") atr5(" + _Ts06Rules.Num(m_atr5) + ")");
			armStop(day, side, bar);
		}

		/// <summary>Arms the stop entry: side, gates, target-passed, bad-stop, the cost floor, the sizer; the attempt is used; exitPlan in the same CalcBar as the first Send.</summary>
		private void armStop(DateTime day, int side, string bar)
		{
			double trigger = m_day.Trigger, structural = m_day.Stop, target = m_day.Target;
			bool atrMode = StopMode == ETs06Stop.Atr5;
			var ctx = new Dictionary<string, string> { { "ethVwap", _Ts06Rules.Num(m_day.V) }, { "onHigh", _Ts06Rules.Num(m_day.OnHigh) }, { "onLow", _Ts06Rules.Num(m_day.OnLow) }, { "target", _Ts06Rules.Num(target) }, { "stopMode", StopMode.ToString() }, { "atr5", _Ts06Rules.Num(m_atr5) }, { "bar", bar } };
			if (sideOff(side)) { m_day.Spend(); logSkip("side-off", "side(" + side + ") blocked by Side(" + Side + "): the locked trigger is not armed, attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			string g = gateKey(day);
			if (g != null) { m_day.Spend(); logSkip(g, "side(" + side + ") " + gateDetail(g, day) + ": the locked trigger is not armed, attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			if (!_Ts06Rules.TargetOk(side, target, trigger)) { m_day.Spend(); logSkip("target-passed", "side(" + side + ") ethVwap(" + _Ts06Rules.Num(target) + ") not " + (side > 0 ? "above" : "below") + " the planned entry(" + _Ts06Rules.Num(trigger) + "): the day is used"); signal(side, trigger, double.NaN, ctx, false); return; }
			if (_Ts06Rules.BadStop(side, atrMode, trigger, structural)) { m_day.Spend(); logSkip("bad-stop", "side(" + side + ") overnight " + (side > 0 ? "low" : "high") + "(" + _Ts06Rules.Num(structural) + ") on the wrong side of the planned entry(" + _Ts06Rules.Num(trigger) + ")" + (double.IsNaN(structural) || double.IsInfinity(structural) ? " risk$/ct(n/a: no stop)" : !(side * (trigger - structural) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _Ts06Rules.Num(Math.Abs(trigger - structural) * bpv()) + ")") + ": attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			if (atrMode && !(m_atr5 > 0)) { m_day.Spend(); logSkip("warmup", "side(" + side + ") StopMode Atr5: ATR5 (ATR(14) of the 5-minute Data2) not ready: attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, side > 0, _Ts06Rules.Widen(side, trigger, structural, m_floorTicks * orderTick()));   // GX spec rev 1.3 §4.14.4 step 3: the widened stop re-rounded
			if (!_Ts06Rules.StopOk(side, trigger, structural, orderTick()) || !_Ts06Rules.StopOk(side, trigger, widened, orderTick())) { m_day.Spend(); logSkip("plan-rejected", "side(" + side + ") trigger(" + _Ts06Rules.Num(trigger) + ") structuralStop(" + _Ts06Rules.Num(structural) + ") stop(" + _Ts06Rules.Num(widened) + ") not at least 1 tick beyond the trigger"  + ((!(double.IsNaN(widened) || double.IsInfinity(widened)) && side * (trigger - widened) > 0) ? " risk$/ct(" + _Ts06Rules.Num(Math.Abs(trigger - widened) * bpv()) + ")" : (!(double.IsNaN(structural) || double.IsInfinity(structural)) && side * (trigger - structural) > 0) ? " risk$/ct(" + _Ts06Rules.Num(Math.Abs(trigger - structural) * bpv()) + ")" : (double.IsNaN(widened) || double.IsInfinity(widened)) && (double.IsNaN(structural) || double.IsInfinity(structural)) ? " risk$/ct(n/a: no stop)" : " risk$/ct(n/a: stop on the wrong side of the entry)") + ": attempt used"); signal(side, trigger, double.NaN, ctx, false); return; }
			int q = proposeSize(side, trigger, structural, widened);
			m_day.Arm();   // the attempt is used here
			if (q < 1) { m_day.Cancel(); sizeZero(side, trigger, widened); signal(side, trigger, widened, ctx, false); return; }
			m_pWidened = widened; m_restQty = 0;
			if (!sendStop(q)) return;
			armed(side > 0 ? "TS06LE" : "TS06SE", side, trigger, structural, m_pWidened, q, ctx);
		}

		/// <summary>A closed Data1 bar while the stop is pending (fill check already done in CalcBar): expiry after EntryEndHHMM, then the side and gates,
		/// then proposeSize and the resend (exitPlan again whenever q != m_restQty || !GxArmed, PS-01:1075).</summary>
		private void pendingBar(DateTime day, TimeSpan closeEt)
		{
			int side = m_day.Side;
			if (_Ts06Rules.Expired(closeEt, EntryEndHHMM)) { cancelPending("expired", "side(" + side + ") stop(" + _Ts06Rules.Num(m_day.Trigger) + ") not filled by EntryEndHHMM(" + EntryEndHHMM + ") ET (bar " + closeEt.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET): pending stop cancelled"); return; }
			if (sideOff(side)) { cancelPending("side-off", "side(" + side + ") blocked by Side(" + Side + "): pending stop cancelled"); return; }
			string g = gateKey(day);
			if (g != null) { cancelPending(g, "side(" + side + ") " + gateDetail(g, day) + ": pending stop cancelled, attempt used"); return; }
			int q = proposeSize(side, m_day.Trigger, m_day.Stop, m_pWidened);
			if (q < 1) { cancelPending("size-0", "side(" + side + ") pending stop(" + _Ts06Rules.Num(m_day.Trigger) + ") risk$/ct(" + _Ts06Rules.Num(Math.Abs(m_day.Trigger - m_pWidened) * bpv()) + ") sizer q 0 (see the SIZE line for the binding cap): stop cancelled, attempt used"); return; }
			sendStop(q);
		}

		/// <summary>exitPlan when the quantity changed or GX is not armed, then the stop Send through the entry cut-off.</summary>
		private bool sendStop(int q)
		{
			int side = m_day.Side;
			string name = side > 0 ? "TS06LE" : "TS06SE";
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

		private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }   // spec 17 section 4 step 6 / section 7 (PS-02:893)

		/// <summary>The entry gates of spec 17 section 4 step 6 (roll window, EventBlackout, news window, cut-off): null when open, else the skip key.</summary>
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
			if (key == "event-blackout") return "tier-1 blackout -2/+10 at " + et.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET";
			if (key == "news") return "minutesTo(" + _Ts06Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + ")";
			return "bar " + et.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET at or after the entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + ")";
		}

		private bool sideOff(int side) { return _Ts06Rules.SideOff(side, Side != ESide.ShortOnly, Side != ESide.LongOnly); }

		/// <summary>ATR5 = averageTrueRange(BarsOfData(2), 14), the ATR(14) of the closed 5-minute Data2 bars (spec 17 section 3, as A2-15); when Data2 bar 0 is
		/// still forming (M-MTF closed-bar rule) the same mean is taken from the last closed bar. 0 until 15 bars exist.</summary>
		private double atr5()
		{
			IInstrument b = BarsOfData(2);
			int i = HtfClosedIndex(2, 0);
			if (i == 0) return averageTrueRange(BarsOfData(2), 14);
			if (b.CurrentBar <= i + 14) return 0;
			double s = 0;
			for (int k = i; k < i + 14; k++) s += _Ts06Rules.TrueRange(b.High[k], b.Low[k], b.Close[k + 1]);
			return s / 14.0;
		}

		// ---- GX (spec 17 section 5) ----

		private void configureGx(double plannedEntry, double target)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = ETargetMode.SingleTarget; GxConfig.T1Value = 0;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);   // the frozen ETH VWAP V from the planned entry
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = -1;   // 15:55 ET safety net (early-close aware); never 1015: the 10:15 exit is GxInvalidate (the entry cut-off resolves the flat-by from GX)
			GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;   // the clock exit is GxInvalidate, not minutes from the fill
			GxConfig.MaxHoldDays = 0;
			GxConfig.NewsExitMinutes = NewsExitMinutes;
			GxConfig.ExitControl = EExitControl.None;
		}

		private ExitMarket market(double structural)
		{
			ExitMarket mkt = new ExitMarket();
			mkt.Tick = orderTick(); mkt.FloorTicks = m_floorTicks;
			try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			mkt.EntryStop = structural; mkt.SignalLow = m_sigLow; mkt.SignalHigh = m_sigHigh;   // the 1-minute signal bar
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
			r = _Ts06Rules.ExitLabel(r, closeEt, TimeStopHHMM);
			double pnl = NetProfit - m_netAtEntry;
			double rDollars = m_oneR * bpv() * Math.Max(1, m_tradeQty);
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Ts06Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") plannedR$(" + _Ts06Rules.Num(rDollars) + ") pnl$(" + _Ts06Rules.Num(pnl) + ")");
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

		private void armed(string name, int side, double entry, double structural, double widened, int q, Dictionary<string, string> ctx)
		{
			signal(side, entry, widened, ctx, true);
			if (!journalOn()) return;
			journalArm(name, entry, widened, m_day.Target, ctx);
			trace(ETraceLevel.Journal, ID + " ARM " + name + " side(" + side + ") entry(" + _Ts06Rules.Num(entry) + ") stop(" + _Ts06Rules.Num(structural) + ") widenedStop(" + _Ts06Rules.Num(widened) + ") target(" + _Ts06Rules.Num(m_day.Target)
				+ ") qty(" + q + ") R$(" + _Ts06Rules.Num(q * Math.Abs(entry - widened) * bpv()) + ") floorTicks(" + m_floorTicks + ") validUntil(" + EntryEndHHMM + " ET) timeStop(" + TimeStopHHMM + " ET)");
		}

		private void sizeZero(int side, double entry, double widened)
		{
			logSkip("size-0", "side(" + side + ") stop entry(" + _Ts06Rules.Num(entry) + ") widenedStop(" + _Ts06Rules.Num(widened) + ") risk$/ct(" + _Ts06Rules.Num(Math.Abs(entry - widened) * bpv()) + ") (see the SIZE line for the binding cap): attempt used");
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
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") stopMode(" + StopMode + ") inventoryAtr(" + _Ts06Rules.Num(InventoryAtrLong) + "/" + _Ts06Rules.Num(InventoryAtrShort)
				+ ") stopAtr(" + _Ts06Rules.Num(StopAtrLong) + "/" + _Ts06Rules.Num(StopAtrShort) + ") window(" + EntryStartHHMM + "-" + EntryEndHHMM + ") timeStop(" + TimeStopHHMM + ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection
				+ ") signal(Data1 1-minute, ATR5 Data2 5-minute) session(flat-by 15:55 ET, cut-off " + NoEntryMinutesBeforeFlat + " min) newsExitMin(" + (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off") + ") sizing(" + SizingMode + " risk " + _Ts06Rules.Num(RiskPct)
				+ ") family(" + PortfolioFamily + ") longSide(unconfirmed)");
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
