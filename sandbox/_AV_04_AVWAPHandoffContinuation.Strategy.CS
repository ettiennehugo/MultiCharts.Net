// ## 1. Identity
// Catalogue ID: AV-04 (with merged A2-01, the primary spec)
// ID mapping: AV-04 -> _AV_04_AVWAPHandoffContinuation.Strategy.CS (class _AV_04_AVWAPHandoffContinuation).
// Name: AV-04 AVWAP handoff continuation (pullback to the newest AVWAP after a test-and-acceleration of the older one; long in a 60-minute uptrend, short mirror)
// Header version: 2
// Rules version: specs/strategies/47-av-04-avwap-handoff-continuation.md Rev 1.2 (locked 2026-12-28). Full-spec rebuild in place of the 2026-11-15 sandbox port.
// Study class: _AV_04_AVWAPHandoffContinuation
// File: sandbox/_AV_04_AVWAPHandoffContinuation.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/47-av-04-avwap-handoff-continuation.md Rev 1.2 (catalogue AV-04 with merged A2-01, sections 2.1-2.3; programme overview rev 1.65).
// Taken from the source: 60-minute fractal swings (PivotN 3) on Data2, state UP = rising highs and rising lows, AV1 from the origin of the rising-lows run usable from
// the first HH, the handoff test (60-minute low <= AV1 + 0.25 x ATR60) confirmed within AccelBars (10) 60-minute bars by a close strictly above the prior swing high,
// AV2 from the pullback low, Shannon's chain (AV1 test first, then the AV2 test), the filter (AV2 > AV1, AV2 rising over 6 x 60m, state UP, close above both),
// the first RTH 5-minute pullback to AV2 + 0.15 x ATR60, the 1-minute trigger over the pullback's lowest 5-minute bar, the stop min(pullback low, AV2 - 0.25 x ATR60)
// - 1 tick widened to the cost floor, T1 +1 R for 50%, the runner exit on a 60-minute close below the trade's AV2, a 5-session time stop.
// Research assumption: none beyond the locked spec. The port (one 1-minute swing-low AVWAP, a sigma test, host exit orders, Gate / ExitMode / hostGate, long only)
// is replaced by this rebuild; the file and class name are kept (spec 47 section 14 item 15). AV-04's sigma-zone sweep is not run (locked section 14 item 13).
//
// ## 3. Hypothesis
// Mechanism: each test-and-acceleration marks a fresh, more aggressive cohort; trading pullbacks to the newest AVWAP keeps entries close to the most urgent
// buyers' cost (catalogue AV-04, a hypothesis).
// Link: specs/strategies/47-av-04-avwap-handoff-continuation.md section 1. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: with state UP and AV1 usable, a closed 60-minute bar whose low <= AV1 + TestAtrLong x ATR60 (the AV1 test is checked first; only a bar that is not an
// AV1 test is an AV2 test against AV2) starts a test; a 60-minute close strictly above the prior swing high within AccelBars bars (the test bar is bar 1) confirms
// the handoff and anchors AV2 at the lowest 60-minute low from the test bar through the confirming bar. With the filter holding, the first complete RTH 5-minute
// bar with low <= AV2 + PullbackAtrLong x ATR60 starts the pullback; the first closed RTH 1-minute close at or after 09:45 ET strictly above the high of the
// pullback's lowest 5-minute bar is the trigger: market AV04LE next bar (short: state DOWN, mirror, market AV04SE).
// Management: GX only. T1 at +T1RLong x R closes 50% (a 1-lot trade exits whole at T1); no break-even, no trail, no adds.
// Exit: GX stop AV04LS / AV04SS, T1 AV04LT1 / AV04ST1, market exits AV04LX / AV04SX: the runner (and before T1 the whole position) exits on a 60-minute close
// strictly beyond the trade's AV2 (GxInvalidate set before exitBar on the Data1 bar that closes with the 60-minute bar), the time stop (MaxHoldDays 4) or the
// pre-splice roll flatten (GxInvalidate at the 15:45 ET bar of the last session before the roll date). The host sends no exit order of its own.
//
// ## 5. Timing
// Signal evaluated: closed bars only. CalcBar returns unless Bars.Status is EBarState.Close. 60-minute bars are read from Data2 through HtfClosedBar on the Data1
// bar that closes with them; RTH 5-minute bars are built from closed Data1 bars by ET clock buckets and evaluated once, on the Data1 bar that ends the bucket.
// Order sent: market AV04LE / AV04SE on the closed Data1 trigger bar, for the next bar's open. The unfilled / same-bar check runs after exitBar on the next bar.
// Can fill: the next Data1 bar's open. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: one attempt per handoff (per AV2). It is used by the entry, or by a stop-beyond-entry / size-0 / side-off skip at the trigger, by pullback-failed,
// by filter-failed after the pullback started, or by entry-expired. An event-blackout, news, before-0945, roll-window, roll-lead or position-open block at the
// trigger keeps it (the pullback stays live). A new AV2 opens a fresh attempt.
// Same session after a stop: only through a new handoff (a new AV2).
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; NQ, GC and CL as replication with their own RTH clocks from the M-INSTR row (catalogue AV-04). Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 60-minute (swings, AV1 / AV2, ATR60). Data3 = 1-day (ADV20, AdvDataStream).
// Data1: @ES 1-minute, dxFeed continuous unadjusted, 24h Globex template: the trigger, the Data1-built RTH 5-minute pullback bars and GX. Tests use data through 2024-12-31 only.
// Data2: @ES 60-minute (same symbol): PRICEACTION fractal swings (strength PivotN), the host 60-minute ring (1,500 bars), ATR60 (Wilder 14), AV1 / AV2 and the runner exit.
// With Data2 not a 60-minute series the strategy logs one Warning and takes no trades.
// Data3: @ES 1-day, read by the ThreeCap sizer through AdvDataStream (the research chart sets AdvDataStream = 3). Not required by the signal.
// Further series: Not applicable
// Warmup: 14 closed 60-minute bars for ATR60 and two confirmed swing highs and lows for the state (warmup); 7 AV2 values for the slope (av2-young).
//
// ## 9. Entry and filters
// All of these must be true: a confirmed handoff with its attempt unused, the filter (AV2 strictly beyond AV1, AV2 after the newest 60-minute bar strictly beyond
// AV2 six 60-minute bars earlier, state UP (short DOWN), the newest 60-minute close strictly beyond both), a live first pullback, the 1-minute trigger close, an RTH
// value bar with ET close at or after 09:45, no position, not a roll-window day (IsRollWindow(day) || rollOn(1)), not the roll lead, no EventBlackout, not inside
// the NewsExitMinutes window, the entry cutoff open, the Side input allows the side, the structural and widened stops at least 1 tick beyond the planned entry and
// a sizer q of at least 1.
// Skip when: warmup, sequence-broken, av2-young, filter-failed, pullback-failed, entry-expired, stop-beyond-entry, size-0, side-off, roll-window, roll-lead,
// event-blackout, news, before-0945, position-open, unfilled (rate-limited Info lines through logSkip, each naming the condition); no-acceleration is Verbose.
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it;
// a pullback still live there expires (entry-expired, attempt used).
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, plannedEntry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview section 7.8.1), or FixedContracts
// in the mechanics mode, at the trigger.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a
// rate-limited size-0 line, never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: AV04LE / AV04SE (market next bar, Contracts.UserSpecified with q in Send), sent through (entryOpen() ? m_le : null)?.Send( / (entryOpen() ? m_se : null)?.Send(.
// Exit orders: GX only (prefix AV04): AV04LS / AV04SS stop, AV04LT1 / AV04ST1 T1, AV04LX / AV04SX market exits, AV04LF / AV04SF protective stops. The host creates no exit orders. Hold up to 5 sessions (MaxHoldDays is 4 sessions after the entry session).
// Fill assumption: the market entry fills at the next Data1 bar's open. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: GxMinutesToNews = minutesToNews() and exitBar on every closed Data1 bar. On each new closed 60-minute bar the trade's AV2 (the AV2 the entry was taken
// on, still updating) is folded first and a close strictly beyond it sets GxInvalidate before exitBar (av2-close). The chain keeps rolling; a new AV2 does not touch
// the trade. No break-even, no trail, no adds.
//
// ## 13. Exits
// Hard stop: min(pullback low, AV2 - StopAtrLong x ATR60) - 1 tick (short: max(rally high, AV2 + StopAtrShort x ATR60) + 1 tick), widened to m_floorTicks ticks from
// the planned entry when closer; GX EntryProvided, frozen.
// Target: GX ScaleOutThenRunner: T1 Points = T1RLong x R (short T1RShort) for T1ScalePct 0.5, FinalTargetUnit Points, FinalTargetValue 0 (no final target);
// SingleLotMode ExitAtT1. R = planned entry - widened stop.
// Time exit: GX HoldOvernight; MaxHoldDays = MaxHoldSessions (4) exits at the flat-by cutoff of the 4th trading session after the entry session (5 sessions counting it);
// FlatByHHMM -1, TimeStopBars / TimeStopMinutes 0.
// Invalidation: the runner exit on a 60-minute close strictly beyond the trade's AV2 and the pre-splice roll flatten, both through GxInvalidate (INVALIDATE);
// rollResetOn(1) with a position open is the fallback flatten.
//
// ## 14. Regimes
// Suitable: persistent 60-minute trends with orderly test-and-acceleration handoffs.
// Unsuitable: late-stage trends (each handoff closer to the top), choppy tape, roll-window days.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "AV").
// Engines enabled: PRICEACTION (main instance on Data2, Fractal, strength PivotN), M-MTF (HtfClosedBar on Data2), F-SESS (sessionClock, tradingDayKey, IsRthValueBarEt,
// RthValueEndEt, roll helpers), M-EVENT (T1 -2/+10), M-INSTR (cost floor, margin rows), embedded GX.
// Not used for signals: _AvwapManager (its swing anchors are PRICEACTION pivots with a 2-bar back-fill ring; AV2 anchors at a non-pivot pullback low), profiles, M-DAILY, M-TOD.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10 (no flatten). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; a 60-minute bar is read only once closed (HtfClosedBar); a 5-minute bar only once its last Data1 bar closed.
// Repaint: Not applicable (closed bars only; fractal swings are used from their confirmation).
// Survivorship: Not applicable
// Rolls: rollResetOn(1) drops the swings, AV1, AV2, the handoff and any pullback (pivots older than the splice are ignored); no entry on a roll-window day or in the
// roll lead; the pre-splice flatten closes a held trade.
// Data quality: the 60-minute ring, the swing lists and the AVWAP sums live in member variables, never deep Bars[k] reads; a zero-volume bar adds nothing to an AVWAP;
// an anchor whose bar left the ring is ignored with a Warning.
// Other: the pullback does not carry overnight (cleared at the trading-day change).
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the A2-01 core is fixed; the registered sweep is PivotN {2, 3, 5} x PullbackAtrLong / PullbackAtrShort {0.1, 0.15, 0.25} (9 cells).
//
// Input: Side
// Purpose: direction filter (spec 47 section 4 step 10; locked section 14 item 12).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: a trigger on a blocked side is skipped side-off and uses the handoff's attempt.
// Interactions: the long and short chains are built either way.
// Fixed or research-tuned: fixed
//
// Input: PivotN
// Purpose: fractal strength of the 60-minute swings (spec 47 section 3; locked section 14 item 2).
// Default: 3
// Units: 60-minute bars each side
// Range: 1 to 10 (otherwise invalid: an Error line and ArgumentException)
// Effect: PriceActionConfig.strength on Data2; larger values give fewer, later-confirmed swings.
// Interactions: the state, AV1 and the prior swing high of the handoff all come from these swings.
// Fixed or research-tuned: research-tuned (A2-01 sweep {2, 3, 5})
//
// Input: TestAtrLong / TestAtrShort
// Purpose: the handoff test distance from AV1 / AV2 (spec 47 section 4 steps 3-4; locked section 14 items 4-5).
// Default: 0.25 / 0.25
// Units: multiple of ATR60
// Range: 0 or more (otherwise invalid: an Error line and ArgumentException)
// Effect: a 60-minute low <= AV + TestAtrLong x ATR60 is a test (short: high >= AV - TestAtrShort x ATR60); equality qualifies.
// Interactions: AccelBars; the AV1 test takes precedence over the AV2 test.
// Fixed or research-tuned: fixed (A2-01)
//
// Input: AccelBars
// Purpose: the 60-minute bars allowed from the test to the confirming close (spec 47 section 4 step 3; locked section 14 item 4).
// Default: 10
// Units: 60-minute bars, the test bar counted as bar 1
// Range: 1 to 50 (otherwise invalid: an Error line and ArgumentException)
// Effect: a confirming close on bar AccelBars counts; with none by then the test lapses (no-acceleration, Verbose).
// Interactions: TestAtrLong / TestAtrShort.
// Fixed or research-tuned: fixed (catalogue AV-04)
//
// Input: PullbackAtrLong / PullbackAtrShort
// Purpose: the pullback zone around AV2 (spec 47 section 4 step 6; locked section 14 item 7).
// Default: 0.15 / 0.15
// Units: multiple of ATR60
// Range: 0 or more (otherwise invalid: an Error line and ArgumentException)
// Effect: the first complete RTH 5-minute low <= AV2 + PullbackAtrLong x ATR60 starts the pullback (short: high >= AV2 - PullbackAtrShort x ATR60); equality qualifies.
// Interactions: the filter must hold; FailAtrLong / FailAtrShort.
// Fixed or research-tuned: research-tuned (A2-01 sweep {0.1, 0.15, 0.25})
//
// Input: FailAtrLong / FailAtrShort
// Purpose: the 5-minute close beyond AV2 that fails the pullback (spec 47 section 4 step 6; locked section 14 item 7).
// Default: 0.10 / 0.10
// Units: multiple of ATR60
// Range: 0 or more (otherwise invalid: an Error line and ArgumentException)
// Effect: a complete RTH 5-minute close strictly below AV2 - FailAtrLong x ATR60 (short: strictly above AV2 + FailAtrShort x ATR60) fails it (pullback-failed, attempt used).
// Interactions: PullbackAtrLong / PullbackAtrShort.
// Fixed or research-tuned: fixed (A2-01)
//
// Input: StopAtrLong / StopAtrShort
// Purpose: the AV2 part of the stop (spec 47 section 5; locked section 14 item 9).
// Default: 0.25 / 0.25
// Units: multiple of ATR60
// Range: 0 or more (otherwise invalid: an Error line and ArgumentException)
// Effect: stop = min(pullback low, AV2 - StopAtrLong x ATR60) - 1 tick (short: max(rally high, AV2 + StopAtrShort x ATR60) + 1 tick), then the cost floor.
// Interactions: the cost floor widens R; T1RLong / T1RShort.
// Fixed or research-tuned: fixed (A2-01)
//
// Input: T1RLong / T1RShort
// Purpose: the T1 distance (spec 47 section 5; locked section 14 item 10).
// Default: 1.0 / 1.0
// Units: R (R = planned entry - widened stop, short widened stop - planned entry)
// Range: greater than 0 (otherwise invalid: an Error line and ArgumentException)
// Effect: GX T1 at planned entry + T1RLong x R (short: - T1RShort x R) closes 50%; a 1-lot trade exits whole there.
// Interactions: StopAtrLong / StopAtrShort and the cost floor.
// Fixed or research-tuned: fixed (A2-01)
//
// Input: MaxHoldSessions
// Purpose: the time stop (spec 47 section 5; locked section 14 item 11).
// Default: 4
// Units: GX MaxHoldDays, trading sessions after the entry session
// Range: 1 to 20 (otherwise invalid: an Error line and ArgumentException)
// Effect: GxConfig.MaxHoldDays = MaxHoldSessions: GX exits at the flat-by cutoff of the MaxHoldSessions-th trading session after the entry session (4 = 5 sessions counting the entry session).
// Interactions: the runner exit and the roll flatten may close the trade earlier.
// Fixed or research-tuned: fixed (A2-01)
//
// Input: NewsExitMinutes
// Purpose: pre-release exit and entry window before a tier-1 event (spec 47 section 7).
// Default: 0 (off)
// Units: minutes
// Range: 0 to 120 (otherwise invalid: an Error line and ArgumentException)
// Effect: when above 0, GX exits before a tier-1 release (GxMinutesToNews = minutesToNews() before every exitBar) and 0 < MinutesTo(T1) < NewsExitMinutes + Data1 bar minutes blocks a trigger (news, attempt kept).
// Interactions: EventBlackout -2/+10 (always on) blocks triggers separately (event-blackout).
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: no new entry in the last N minutes before the date-aware flat-by cutoff (catalogue 2.1: no new entries after 15:30).
// Default: 25 minutes (owner 2026-11-22 22:50 CT).
// Units: minutes
// Range: 0 or more (a negative value is invalid: an Error line and ArgumentException). 0 disables the window (the flat-by cutoff itself still blocks).
// Effect: an entry order is not sent when its fill bar (the next bar) would end at or after the cutoff minus N minutes; a live pullback expires there (entry-expired, attempt used).
// Interactions: the flat-by cutoff (GX FlatByHHMM -1, early-close aware); the trade itself holds overnight.
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview section 7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset.
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1; AdvDataStream 0 or a Data index.
// Effect: sets the entry size through proposeSize(side, plannedEntry, structuralStop, widenedStop). ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT); q < 1 skips (size-0), never a forced 1.
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-12-28. No result for this file has been read.
// catalogue-default: judge this file by its catalogue kills (spec 47 section 10): handoff entries no better than the same machinery on the original AV1 only (AV-02
// comparison); AV-04 must beat the P1 (unweighted, logged p1Sma), P2 (volume-shuffled) and P3 (EMA20) placebos by >= 0.05 R; A2's generic kill and no improvement
// over PS-01 as a location filter. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/Av04Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified.
// Window used: a run, when one exists, uses data through 2024-12-31 only.
// Holdout (W-M Jan 2025-Oct 2026) stays unviewed. Do not put those results here.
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
// journalArm name: AV04LE / AV04SE.
// logSignal tag: AV-04
// Skip / flatten lines: AV-04 CFG / SWING / AV1 / HANDOFF / PULLBACK / ARM / EXIT, AV-04 av2-close, AV-04 roll-flatten, and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the skip lines). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together, also rename the internal _Av04 classes.
// The pure rules (_Av04Rules) and the 60-minute structure / 5-minute builder (_Av04Structure, _Av04Side, _Av04Five, _Av04Avwap, _Av04Atr) compile off-MC under AV04_OFFMC for
// tests/Av04Tests; the strategy class is behind #if !AV04_OFFMC.
// No sandbox file derives from this class.
// IOG is disabled.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>AV-04 rules that do not touch MultiCharts (spec 47 sections 3, 4, 5, 5a, 8). tests/Av04Tests compiles this file with AV04_OFFMC.</summary>
	internal static class _Av04Rules
	{
		public const int AtrLength = 14;            // ATR60 = Wilder ATR(14) of closed 60-minute bars (section 3)
		public const int SlopeSpan = 6;             // AV2 slope over 6 x 60m (section 4 step 5): 7 AV2 values needed
		public const int RingKeep = 1500;           // closed 60-minute bars kept (about 65 sessions, section 3)
		public const int RollFlattenSessions = 1;   // roll lead and pre-splice flatten: the last session before the roll date (section 5)
		public const int RollFlattenEtHHMM = 1545;  // the pre-splice flatten bar, ET
		public static readonly TimeSpan TriggerFrom = new TimeSpan(9, 45, 0);   // Prog 7.6a

		public static int Minutes(int hhmm) { return (hhmm / 100) * 60 + hhmm % 100; }

		/// <summary>Section 3: the ET close minute of the clock 5-minute bucket that holds a Data1 bar with ET close minute m (bars ending :x1-:x5 -> :x5), as AV-07.</summary>
		public static int BucketEndMinute(int minuteOfDay)
		{
			int r = minuteOfDay % 5;
			return r == 0 ? minuteOfDay : minuteOfDay + (5 - r);
		}

		/// <summary>Section 2: a built 5-minute bar counts as an RTH bar only when its ET start is at or after 09:30 and its ET close is at or before the RTH value end.</summary>
		public static bool RthFiveBar(int endMinute, int rthStartMinute, int valueEndMinute) { return endMinute - 5 >= rthStartMinute && endMinute <= valueEndMinute; }

		/// <summary>Section 3: +1 = UP (the two newest swing highs rising and the two newest swing lows rising, strictly), -1 = DOWN (both falling), 0 = none.
		/// h0 / l0 are the newest, h1 / l1 the previous; NaN gives 0.</summary>
		public static int State(double h1, double h0, double l1, double l0)
		{
			if (double.IsNaN(h1) || double.IsNaN(h0) || double.IsNaN(l1) || double.IsNaN(l0)) return 0;
			if (h0 > h1 && l0 > l1) return 1;
			if (h0 < h1 && l0 < l1) return -1;
			return 0;
		}

		/// <summary>Section 4 step 2: long, a new swing low at or below the previous swing low ends the sequence; short, a new swing high at or above the previous one.</summary>
		public static bool SequenceBroken(int side, double previous, double newest) { return side > 0 ? newest <= previous : newest >= previous; }

		/// <summary>Section 4 step 2: the first HH of the sequence (long: a swing high strictly above the swing high before the origin; short: a swing low strictly below
		/// the swing low before the origin) makes AV1 usable.</summary>
		public static bool FirstExtreme(int side, double swingPrice, double referencePrice)
		{
			if (double.IsNaN(swingPrice) || double.IsNaN(referencePrice)) return false;
			return side > 0 ? swingPrice > referencePrice : swingPrice < referencePrice;
		}

		/// <summary>Section 4 step 3: long low <= av + k x ATR60 (equality qualifies, a low below the AVWAP counts); short high >= av - k x ATR60.</summary>
		public static bool TestHit(int side, double low, double high, double av, double atr, double k)
		{
			if (double.IsNaN(av) || double.IsNaN(atr)) return false;
			return side > 0 ? low <= av + k * atr : high >= av - k * atr;
		}

		/// <summary>Section 4 step 4 (Rev 1.1 blocker): the AV1 test first, then the AV2 test only if the bar is not an AV1 test. 1 = AV1 test, 2 = AV2 test, 0 = none.</summary>
		public static int Classify(int side, double low, double high, double av1, double av2, bool hasAv2, double atr, double k)
		{
			if (TestHit(side, low, high, av1, atr, k)) return 1;
			if (hasAv2 && TestHit(side, low, high, av2, atr, k)) return 2;
			return 0;
		}

		/// <summary>Section 4 step 3: a 60-minute close strictly beyond the prior swing (long above the prior swing high, short below the prior swing low).</summary>
		public static bool Confirms(int side, double close, double priorSwing)
		{
			if (double.IsNaN(close) || double.IsNaN(priorSwing)) return false;
			return side > 0 ? close > priorSwing : close < priorSwing;
		}

		/// <summary>Section 4 step 3: the test bar is bar 1; with no confirmation by the close of bar accelBars the test lapses (bar accelBars + 1 is outside the window).</summary>
		public static bool Lapsed(int barNo, int accelBars) { return barNo >= accelBars; }

		/// <summary>The lowest low (short: highest high) so far, ties taking the later bar.</summary>
		public static bool NewExtremeBar(int side, double low, double high, double best)
		{
			if (double.IsNaN(best)) return true;
			return side > 0 ? low <= best : high >= best;
		}

		/// <summary>Section 4 step 5 (long; short mirrors). Null when the filter holds; "av2-young" with fewer than SlopeSpan + 1 AV2 values (wait); else "filter-failed".</summary>
		public static string FilterCheck(int side, double av1, double av2, IList<double> av2Values, int state, double close, out string detail)
		{
			detail = "";
			if (double.IsNaN(av1) || double.IsNaN(av2) || !(side > 0 ? av2 > av1 : av2 < av1)) { detail = "AV2(" + Num(av2) + ") not strictly " + (side > 0 ? "above" : "below") + " AV1(" + Num(av1) + ")"; return "filter-failed"; }
			int n = av2Values == null ? 0 : av2Values.Count;
			if (n < SlopeSpan + 1) { detail = n + " of " + (SlopeSpan + 1) + " AV2 values for the 6-bar slope"; return "av2-young"; }
			double now = av2Values[n - 1], then = av2Values[n - 1 - SlopeSpan];
			if (!(side > 0 ? now > then : now < then)) { detail = "AV2 slope over 6 x 60m not strictly " + (side > 0 ? "positive" : "negative") + " (" + Num(then) + " -> " + Num(now) + ")"; return "filter-failed"; }
			if (state != side) { detail = "60-minute state " + (state > 0 ? "UP" : state < 0 ? "DOWN" : "none") + " is not " + (side > 0 ? "UP" : "DOWN"); return "filter-failed"; }
			if (double.IsNaN(close) || !(side > 0 ? close > av1 && close > av2 : close < av1 && close < av2)) { detail = "60-minute close(" + Num(close) + ") not strictly " + (side > 0 ? "above" : "below") + " both AV1 and AV2"; return "filter-failed"; }
			return null;
		}

		/// <summary>Section 4 step 6: long low5 <= AV2 + k x ATR60 (equality qualifies); short high5 >= AV2 - k x ATR60.</summary>
		public static bool PullbackStart(int side, double low, double high, double av2, double atr, double k) { return TestHit(side, low, high, av2, atr, k); }

		/// <summary>Section 4 step 6: long a 5-minute close strictly below AV2 - k x ATR60; short strictly above AV2 + k x ATR60 (equality does not fail).</summary>
		public static bool PullbackFail(int side, double close, double av2, double atr, double k)
		{
			if (double.IsNaN(close) || double.IsNaN(av2) || double.IsNaN(atr)) return false;
			return side > 0 ? close < av2 - k * atr : close > av2 + k * atr;
		}

		/// <summary>Section 4 step 7: long a 1-minute close strictly above the reference high; short strictly below the reference low.</summary>
		public static bool Trigger(int side, double close, double refHigh, double refLow)
		{
			if (double.IsNaN(close)) return false;
			return side > 0 ? !double.IsNaN(refHigh) && close > refHigh : !double.IsNaN(refLow) && close < refLow;
		}

		/// <summary>Section 5: long min(pullback low, AV2 - k x ATR60) - 1 tick; short max(rally high, AV2 + k x ATR60) + 1 tick.</summary>
		public static double StructuralStop(int side, double pullbackExtreme, double av2, double atr, double k, double tick)
		{
			if (double.IsNaN(pullbackExtreme) || double.IsNaN(av2) || double.IsNaN(atr)) return double.NaN;
			return side > 0 ? Math.Min(pullbackExtreme, av2 - k * atr) - tick : Math.Max(pullbackExtreme, av2 + k * atr) + tick;
		}

		/// <summary>The cost floor: the stop at least floorDist from the planned entry (long min, short max); 0 leaves the stop unchanged.</summary>
		public static double Widen(int side, double entry, double stop, double floorDist)
		{
			if (!(floorDist > 0)) return stop;
			return side > 0 ? Math.Min(stop, entry - floorDist) : Math.Max(stop, entry + floorDist);
		}

		/// <summary>Section 5: the stop at least 1 tick beyond the planned entry, else stop-beyond-entry.</summary>
		public static bool StopBeyond(int side, double entry, double stop, double tick)
		{
			if (double.IsNaN(entry) || double.IsNaN(stop)) return false;
			double eps = tick * 1e-6;
			return side > 0 ? stop <= entry - tick + eps : side < 0 && stop >= entry + tick - eps;
		}

		/// <summary>Section 5: the T1 distance in points, t1R x R with R on the widened stop.</summary>
		public static double T1Points(double entry, double widened, double t1R) { return t1R * Math.Abs(entry - widened); }

		/// <summary>Section 5: the runner exit, a 60-minute close strictly beyond the trade's AV2 (long below, short above).</summary>
		public static bool RunnerExit(int side, double close60, double tradeAv2)
		{
			if (double.IsNaN(close60) || double.IsNaN(tradeAv2)) return false;
			return side > 0 ? close60 < tradeAv2 : side < 0 && close60 > tradeAv2;
		}

		/// <summary>Intra-bar step (3): a market entry sent on the previous bar, still flat after exitBar(): 1 = unfilled (GxArmed: disarm and log unfilled),
		/// 2 = filled and closed by GX on its fill bar (!GxArmed: a completed trade), 0 = not applicable.</summary>
		public static int SentOutcome(bool sent, int pos, bool gxArmed)
		{
			if (!sent || pos != 0) return 0;
			return gxArmed ? 1 : 2;
		}

		/// <summary>Trading sessions from day (exclusive) to the next roll date on or after it (inclusive), weekends skipped: 0 on the
		/// roll date, 1 on the last session before it. int.MaxValue when no roll date is ahead (no Table, or a non-futures symbol). Copied from AV-01.</summary>
		public static int SessionsToRoll(DateTime day, IEnumerable<DateTime> rollDates)
		{
			DateTime d0 = day.Date, next = DateTime.MaxValue;
			if (rollDates != null) foreach (DateTime r in rollDates) { DateTime rd = r.Date; if (rd >= d0 && rd < next) next = rd; }
			if (next == DateTime.MaxValue) return int.MaxValue;
			int n = 0;
			for (DateTime d = d0.AddDays(1); d <= next; d = d.AddDays(1))
				if (d.DayOfWeek != DayOfWeek.Saturday && d.DayOfWeek != DayOfWeek.Sunday) n++;
			return n;
		}

		/// <summary>Roll lead: no new entries from rollFlattenSessions sessions before the roll date through the roll date (AV-01).</summary>
		public static bool RollLead(int sessionsToRoll, int rollFlattenSessions) { return sessionsToRoll <= rollFlattenSessions; }

		/// <summary>Roll flatten: at or after the flatEtHHMM ET bar of the session rollFlattenSessions before the roll, or any later session up to the roll date (AV-01).</summary>
		public static bool RollFlattenDue(int sessionsToRoll, int rollFlattenSessions, int etMinutes, int flatEtHHMM)
		{
			if (sessionsToRoll < rollFlattenSessions) return true;
			return sessionsToRoll == rollFlattenSessions && etMinutes >= Minutes(flatEtHHMM);
		}

		public static string Clock(TimeSpan t) { return t.ToString(@"hh\:mm", CultureInfo.InvariantCulture); }
		public static string Stamp(DateTime t) { return t.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture); }

		/// <summary>StartCalc validation (spec 47 section 8.1). Empty when every input is valid.</summary>
		public static List<string> InputProblems(int pivotN, int accelBars, double testL, double testS, double pbL, double pbS, double failL, double failS,
			double stopL, double stopS, double t1L, double t1S, int maxHold, int newsExit, int noEntry)
		{
			var bad = new List<string>();
			if (pivotN < 1 || pivotN > 10) bad.Add("PivotN(" + pivotN + ") must be 1 to 10");
			if (accelBars < 1 || accelBars > 50) bad.Add("AccelBars(" + accelBars + ") must be 1 to 50");
			NonNegative(bad, "TestAtrLong", testL); NonNegative(bad, "TestAtrShort", testS);
			NonNegative(bad, "PullbackAtrLong", pbL); NonNegative(bad, "PullbackAtrShort", pbS);
			NonNegative(bad, "FailAtrLong", failL); NonNegative(bad, "FailAtrShort", failS);
			NonNegative(bad, "StopAtrLong", stopL); NonNegative(bad, "StopAtrShort", stopS);
			if (!(t1L > 0) || double.IsInfinity(t1L)) bad.Add("T1RLong(" + Num(t1L) + ") must be > 0");
			if (!(t1S > 0) || double.IsInfinity(t1S)) bad.Add("T1RShort(" + Num(t1S) + ") must be > 0");
			if (maxHold < 1 || maxHold > 20) bad.Add("MaxHoldSessions(" + maxHold + ") must be 1 to 20");
			if (newsExit < 0 || newsExit > 120) bad.Add("NewsExitMinutes(" + newsExit + ") must be 0 to 120");
			if (noEntry < 0) bad.Add("NoEntryMinutesBeforeFlat(" + noEntry + ") must be >= 0");
			return bad;
		}

		private static void NonNegative(List<string> bad, string name, double v)
		{
			if (!(v >= 0) || double.IsInfinity(v)) bad.Add(name + "(" + Num(v) + ") must be >= 0");
		}

		public static string Num(double v)
		{
			if (double.IsNaN(v)) return "NaN";
			if (double.IsInfinity(v)) return v > 0 ? "+inf" : "-inf";
			return Math.Round(v, 6).ToString("0.######", CultureInfo.InvariantCulture);
		}
	}

	/// <summary>One AVWAP accumulated from its anchor bar forward: typical price (H+L+C)/3 weighted by volume (copied from AV-01 Av01Avwap). Sma is the P1 placebo.</summary>
	internal sealed class _Av04Avwap
	{
		private double m_pv, m_v, m_tpSum;
		private int m_n;
		public int Bars { get { return m_n; } }
		public double Value { get { return m_v > 0 ? m_pv / m_v : double.NaN; } }
		/// <summary>P1 placebo: the unweighted mean typical price over the bars since the anchor.</summary>
		public double Sma { get { return m_n > 0 ? m_tpSum / m_n : double.NaN; } }
		public void Reset() { m_pv = m_v = m_tpSum = 0; m_n = 0; }
		public void Add(double high, double low, double close, double volume)
		{
			double tp = (high + low + close) / 3.0;
			m_n++;
			m_tpSum += tp;
			if (volume > 0) { m_pv += tp * volume; m_v += volume; }   // v = 0 adds nothing
		}
		public void CopyFrom(_Av04Avwap o) { m_pv = o.m_pv; m_v = o.m_v; m_tpSum = o.m_tpSum; m_n = o.m_n; }
	}

	/// <summary>Wilder ATR (seed = SMA of the first n true ranges), ATR60 on closed 60-minute bars (copied from AV-01 Av01Atr).</summary>
	internal sealed class _Av04Atr
	{
		private readonly int m_len;
		private double m_prevClose = double.NaN, m_sum, m_atr = double.NaN;
		private int m_n;
		public _Av04Atr(int length) { m_len = length < 1 ? 1 : length; }
		public double Value { get { return m_atr; } }
		public void Reset() { m_prevClose = double.NaN; m_sum = 0; m_atr = double.NaN; m_n = 0; }
		public void Add(double high, double low, double close)
		{
			double tr = high - low;
			if (!double.IsNaN(m_prevClose)) tr = Math.Max(tr, Math.Max(Math.Abs(high - m_prevClose), Math.Abs(low - m_prevClose)));
			m_prevClose = close;
			m_n++;
			if (m_n <= m_len) { m_sum += tr; if (m_n == m_len) m_atr = m_sum / m_len; return; }
			m_atr = (m_atr * (m_len - 1) + tr) / m_len;
		}
	}

	/// <summary>A closed 60-minute bar (Data2).</summary>
	internal struct _Av04Bar
	{
		public DateTime T; public double H, L, C, V;
		public _Av04Bar(DateTime t, double h, double l, double c, double v) { T = t; H = h; L = l; C = c; V = v; }
	}

	/// <summary>A confirmed 60-minute fractal swing (PRICEACTION on Data2).</summary>
	internal sealed class _Av04Swing
	{
		public readonly bool IsHigh; public readonly double Price; public readonly DateTime Extreme, Confirm;
		public _Av04Swing(bool isHigh, double price, DateTime extreme, DateTime confirm) { IsHigh = isHigh; Price = price; Extreme = extreme; Confirm = confirm; }
	}

	internal sealed class _Av04Event
	{
		public readonly string Key; public readonly int Side; public readonly string Detail;
		public _Av04Event(string key, int side, string detail) { Key = key; Side = side; Detail = detail; }
	}

	/// <summary>One side's chain (long: AV1 / AV2 below price in an UP state; short mirror): AV1, AV2, the pending test, the filter and the handoff's pullback.</summary>
	internal sealed class _Av04Side
	{
		public readonly int Dir;
		public _Av04Side(int dir) { Dir = dir; Clear(); }

		// AV1 (section 4 step 2)
		public bool Av1Has, Av1Usable;
		public DateTime Av1Anchor, Av1Origin, Av1Last;
		public double Av1Reference = double.NaN;   // the swing high before the origin low (short: the swing low before the origin high)
		public readonly _Av04Avwap Av1 = new _Av04Avwap();

		// AV2 (section 4 steps 3-4)
		public bool Av2Has;
		public DateTime Av2Anchor, Av2Last;
		public readonly _Av04Avwap Av2 = new _Av04Avwap();
		public readonly List<double> Av2Values = new List<double>();   // AV2 after each 60-minute bar since its anchor (slope)

		// pending test (section 4 step 3)
		public bool Testing;
		public int TestKind, TestBarNo;   // 1 = AV1 test, 2 = AV2 test; the test bar is bar 1
		public DateTime TestStart, TestExtremeTime;
		public double TestPrior = double.NaN, TestExtreme = double.NaN;

		// filter (section 4 step 5), from the newest closed 60-minute bar
		public bool FilterOk;

		// handoff setup and its first pullback (section 4 steps 6-8)
		public bool SetupLive, PbStarted;
		public double PbExtreme = double.NaN, RefHigh = double.NaN, RefLow = double.NaN;

		public bool Any { get { return Av1Has || Av2Has || Testing; } }

		public void Clear()
		{
			Av1Has = Av1Usable = false; Av1Anchor = Av1Origin = Av1Last = DateTime.MinValue; Av1Reference = double.NaN; Av1.Reset();
			ClearAv2();
		}

		public void ClearAv2()
		{
			Av2Has = false; Av2Anchor = Av2Last = DateTime.MinValue; Av2.Reset(); Av2Values.Clear();
			Testing = false; TestKind = 0; TestBarNo = 0; TestStart = TestExtremeTime = DateTime.MinValue; TestPrior = TestExtreme = double.NaN;
			FilterOk = false;
			SetupLive = false;
			ClearPullback();
		}

		public void ClearPullback() { PbStarted = false; PbExtreme = RefHigh = RefLow = double.NaN; }

		/// <summary>The handoff's one attempt is used (section 4 step 8).</summary>
		public void UseSetup() { SetupLive = false; ClearPullback(); }
	}

	/// <summary>Spec 47 sections 3-4: the closed 60-minute ring, ATR60, the confirmed swing lists, the state and both sides' chains, plus the 5-minute pullback step.
	/// The host feeds closed Data2 bars (AddBar), new PRICEACTION pivots (AddSwing), then Step() on a new 60-minute bar and OnFive() on a new RTH 5-minute bar.</summary>
	internal sealed class _Av04Structure
	{
		public readonly List<_Av04Bar> Ring = new List<_Av04Bar>();
		public readonly List<_Av04Swing> Highs = new List<_Av04Swing>(), Lows = new List<_Av04Swing>();
		public readonly _Av04Atr Atr = new _Av04Atr(_Av04Rules.AtrLength);
		public readonly _Av04Side Long = new _Av04Side(1), Short = new _Av04Side(-1);
		public readonly List<_Av04Event> Events = new List<_Av04Event>();
		public DateTime ResetTime = DateTime.MinValue;   // pivots whose extreme is at or before the last roll reset are ignored

		public int AccelBars = 10;
		public double TestAtrLong = 0.25, TestAtrShort = 0.25, PullbackAtrLong = 0.15, PullbackAtrShort = 0.15, FailAtrLong = 0.10, FailAtrShort = 0.10;

		public bool HasStructure { get { return Highs.Count > 0 || Lows.Count > 0 || Long.Any || Short.Any; } }
		public _Av04Side For(int side) { return side > 0 ? Long : Short; }

		public int State
		{
			get
			{
				if (Highs.Count < 2 || Lows.Count < 2) return 0;
				return _Av04Rules.State(Highs[Highs.Count - 2].Price, Highs[Highs.Count - 1].Price, Lows[Lows.Count - 2].Price, Lows[Lows.Count - 1].Price);
			}
		}

		public void ResetRun() { Ring.Clear(); Atr.Reset(); Events.Clear(); ResetTime = DateTime.MinValue; DropStructure(); }

		/// <summary>Section 7: a roll drops the swing lists, AV1, AV2, the handoff and any pullback. The 60-minute ring and ATR60 are kept.</summary>
		public void Roll(DateTime at) { ResetTime = at; DropStructure(); }

		private void DropStructure() { Highs.Clear(); Lows.Clear(); Long.Clear(); Short.Clear(); }

		/// <summary>Section 4 step 1: a new trading day clears any pullback in progress (pullbacks do not carry overnight; the handoff's attempt is used).</summary>
		public void DayReset()
		{
			foreach (_Av04Side s in new[] { Long, Short })
				if (s.SetupLive && s.PbStarted) s.UseSetup();
		}

		public int IndexOf(DateTime t)
		{
			for (int i = Ring.Count - 1; i >= 0; i--) { if (Ring[i].T == t) return i; if (Ring[i].T < t) return -1; }
			return -1;
		}

		/// <summary>A new closed 60-minute bar: the ring, ATR60 and both sides' AV1 / AV2 (the AVWAP used on a bar is the value after that bar).</summary>
		public void AddBar(_Av04Bar b)
		{
			Ring.Add(b);
			if (Ring.Count > _Av04Rules.RingKeep) Ring.RemoveRange(0, Ring.Count - _Av04Rules.RingKeep);
			Atr.Add(b.H, b.L, b.C);
			Fold(Long, b); Fold(Short, b);
		}

		private static void Fold(_Av04Side s, _Av04Bar b)
		{
			if (s.Av1Has && b.T > s.Av1Last) { s.Av1.Add(b.H, b.L, b.C, b.V); s.Av1Last = b.T; }
			if (s.Av2Has && b.T > s.Av2Last) { s.Av2.Add(b.H, b.L, b.C, b.V); s.Av2Last = b.T; s.Av2Values.Add(s.Av2.Value); }
		}

		/// <summary>Section 3 / section 4 step 2: a newly confirmed swing. Long: a swing low at or below the previous one drops AV1, AV2 and the handoff
		/// (sequence-broken); with no AV1, the newest swing low is the origin of the rising-lows run and anchors AV1; a swing high strictly above the swing high
		/// before the origin makes AV1 usable. The short side mirrors on the opposite swings.</summary>
		public void AddSwing(_Av04Swing s)
		{
			if (s == null || s.Extreme <= ResetTime) return;
			List<_Av04Swing> same = s.IsHigh ? Highs : Lows, other = s.IsHigh ? Lows : Highs;
			_Av04Side seq = s.IsHigh ? Short : Long;     // the side whose run is on this swing type
			_Av04Side usable = s.IsHigh ? Long : Short;  // the side whose first HH / LL is on this swing type
			if (same.Count > 0 && _Av04Rules.SequenceBroken(seq.Dir, same[same.Count - 1].Price, s.Price))
			{
				if (seq.Any) Events.Add(new _Av04Event("sequence-broken", seq.Dir, "swing " + (s.IsHigh ? "high " : "low ") + _Av04Rules.Num(s.Price) + " at or " + (s.IsHigh ? "above" : "below") + " the previous " + _Av04Rules.Num(same[same.Count - 1].Price) + ": AV1, AV2 and the handoff dropped"));
				seq.Clear();
			}
			same.Add(s);
			Events.Add(new _Av04Event("swing", 0, "type(" + (s.IsHigh ? "H" : "L") + ") px(" + _Av04Rules.Num(s.Price) + ") extremeTime(" + _Av04Rules.Stamp(s.Extreme) + ") confirmTime(" + _Av04Rules.Stamp(s.Confirm) + ") state(" + StateText(State) + ")"));
			if (!seq.Av1Has) SetOrigin(seq, s);
			if (usable.Av1Has && !usable.Av1Usable && s.Extreme > usable.Av1Origin && _Av04Rules.FirstExtreme(usable.Dir, s.Price, usable.Av1Reference))
			{
				usable.Av1Usable = true;
				Events.Add(new _Av04Event("av1", usable.Dir, "anchor(" + _Av04Rules.Stamp(usable.Av1Anchor) + ") usable(" + _Av04Rules.Stamp(s.Confirm) + ") avwap(" + _Av04Rules.Num(usable.Av1.Value) + ")"));
			}
		}

		private void SetOrigin(_Av04Side side, _Av04Swing origin)
		{
			int i = IndexOf(origin.Extreme);
			if (i < 0) { Events.Add(new _Av04Event("anchor-outside-ring", side.Dir, "AV1 origin " + _Av04Rules.Stamp(origin.Extreme) + " is not among the kept 60-minute bars: AV1 not set")); return; }
			List<_Av04Swing> opposite = side.Dir > 0 ? Highs : Lows;
			_Av04Swing before = null;
			for (int k = opposite.Count - 1; k >= 0; k--) if (opposite[k].Extreme < origin.Extreme) { before = opposite[k]; break; }
			side.Av1.Reset();
			for (int k = i; k < Ring.Count; k++) side.Av1.Add(Ring[k].H, Ring[k].L, Ring[k].C, Ring[k].V);
			side.Av1Has = true; side.Av1Usable = false;
			side.Av1Anchor = side.Av1Origin = origin.Extreme; side.Av1Last = Ring[Ring.Count - 1].T;
			side.Av1Reference = before == null ? double.NaN : before.Price;
			// a first HH (short: LL) already confirmed after the origin
			foreach (_Av04Swing o in opposite)
				if (o.Extreme > origin.Extreme && _Av04Rules.FirstExtreme(side.Dir, o.Price, side.Av1Reference)) { side.Av1Usable = true; break; }
			Events.Add(new _Av04Event("av1", side.Dir, "anchor(" + _Av04Rules.Stamp(origin.Extreme) + ") usable(" + (side.Av1Usable ? "yes" : "after the first " + (side.Dir > 0 ? "HH" : "LL")) + ") avwap(" + _Av04Rules.Num(side.Av1.Value) + ")"));
		}

		public static string StateText(int state) { return state > 0 ? "UP" : state < 0 ? "DOWN" : "none"; }

		/// <summary>Section 4 steps 3-5 on the newest closed 60-minute bar (after AddBar and the swings of this Data1 bar).</summary>
		public void Step()
		{
			if (Ring.Count == 0) return;
			_Av04Bar b = Ring[Ring.Count - 1];
			int state = State;
			double atr = Atr.Value;
			if (double.IsNaN(atr) || Highs.Count < 2 || Lows.Count < 2)
				Events.Add(new _Av04Event("warmup", 0, "ATR60(" + _Av04Rules.Num(atr) + ") swings H" + Highs.Count + " / L" + Lows.Count + ": needs 14 closed 60-minute bars and two swing highs and lows"));
			StepSide(Long, b, atr, state);
			StepSide(Short, b, atr, state);
		}

		private void StepSide(_Av04Side s, _Av04Bar b, double atr, int state)
		{
			int d = s.Dir;
			double k = d > 0 ? TestAtrLong : TestAtrShort;
			if (s.Testing)
			{
				s.TestBarNo++;
				if (_Av04Rules.NewExtremeBar(d, b.L, b.H, s.TestExtreme)) { s.TestExtreme = d > 0 ? b.L : b.H; s.TestExtremeTime = b.T; }
				// precedence (section 4 step 4): a pending AV2 test whose window reaches the AV1 test zone becomes an AV1 test (keeps AV1, replaces AV2)
				if (s.TestKind == 2 && _Av04Rules.TestHit(d, b.L, b.H, s.Av1.Value, atr, k)) s.TestKind = 1;
				if (_Av04Rules.Confirms(d, b.C, s.TestPrior)) Confirm(s, b);
				else if (_Av04Rules.Lapsed(s.TestBarNo, AccelBars))
				{
					s.Testing = false;
					Events.Add(new _Av04Event("no-acceleration", d, "test at " + _Av04Rules.Stamp(s.TestStart) + " not confirmed within " + AccelBars + " 60-minute bars (prior " + (d > 0 ? "high " : "low ") + _Av04Rules.Num(s.TestPrior) + "): lapsed"));
				}
			}
			else if (s.Av1Has && s.Av1Usable && state == d && !double.IsNaN(atr))
			{
				List<_Av04Swing> prior = d > 0 ? Highs : Lows;
				int kind = _Av04Rules.Classify(d, b.L, b.H, s.Av1.Value, s.Av2Has ? s.Av2.Value : double.NaN, s.Av2Has, atr, k);
				if (kind != 0 && prior.Count > 0)
				{
					s.Testing = true; s.TestKind = kind; s.TestBarNo = 1; s.TestStart = b.T;
					s.TestExtreme = d > 0 ? b.L : b.H; s.TestExtremeTime = b.T;
					s.TestPrior = prior[prior.Count - 1].Price;
					Events.Add(new _Av04Event("test", d, "AV" + kind + " test at " + _Av04Rules.Stamp(b.T) + " " + (d > 0 ? "low(" + _Av04Rules.Num(b.L) : "high(" + _Av04Rules.Num(b.H)) + ") av1(" + _Av04Rules.Num(s.Av1.Value) + ") av2(" + _Av04Rules.Num(s.Av2Has ? s.Av2.Value : double.NaN) + ") atr60(" + _Av04Rules.Num(atr) + ") prior(" + _Av04Rules.Num(s.TestPrior) + ")"));
					if (_Av04Rules.Confirms(d, b.C, s.TestPrior)) Confirm(s, b);
					else if (_Av04Rules.Lapsed(s.TestBarNo, AccelBars))
					{
						s.Testing = false;
						Events.Add(new _Av04Event("no-acceleration", d, "test at " + _Av04Rules.Stamp(s.TestStart) + " not confirmed within " + AccelBars + " 60-minute bars: lapsed"));
					}
				}
			}
			EvalFilter(s, b, state);
		}

		/// <summary>Section 4 steps 3-4: AV2 at the lowest low (short: highest high) from the test bar through the confirming bar, back-filled, usable from this close.
		/// An AV2 test rolls the chain (old AV2 -> AV1); an AV1 test replaces AV2 and keeps AV1. Each new AV2 is a fresh handoff with one attempt.</summary>
		private void Confirm(_Av04Side s, _Av04Bar b)
		{
			s.Testing = false;
			int i = IndexOf(s.TestExtremeTime);
			if (i < 0) { Events.Add(new _Av04Event("anchor-outside-ring", s.Dir, "AV2 anchor " + _Av04Rules.Stamp(s.TestExtremeTime) + " is not among the kept 60-minute bars: handoff ignored")); return; }
			int kind = s.TestKind;
			double oldAv1 = s.Av1.Value;
			if (kind == 2)
			{
				s.Av1.CopyFrom(s.Av2); s.Av1Anchor = s.Av2Anchor; s.Av1Last = s.Av2Last; s.Av1Usable = true;
			}
			DateTime testStart = s.TestStart; double prior = s.TestPrior; DateTime anchor = s.TestExtremeTime;
			s.ClearAv2();
			for (int k = i; k < Ring.Count; k++) { s.Av2.Add(Ring[k].H, Ring[k].L, Ring[k].C, Ring[k].V); s.Av2Values.Add(s.Av2.Value); }
			s.Av2Has = true; s.Av2Anchor = anchor; s.Av2Last = Ring[Ring.Count - 1].T;
			s.SetupLive = true;
			Events.Add(new _Av04Event("handoff", s.Dir, "side(" + s.Dir + ") kind(AV" + kind + (kind == 2 ? " test: old AV2 -> AV1" : " test: AV1 kept, AV2 replaced") + ") test(" + _Av04Rules.Stamp(testStart) + ") confirm(" + _Av04Rules.Stamp(b.T)
				+ ") " + (s.Dir > 0 ? "priorHigh(" : "priorLow(") + _Av04Rules.Num(prior) + ") av2Anchor(" + _Av04Rules.Stamp(anchor) + ") av1(" + _Av04Rules.Num(s.Av1.Value) + (kind == 2 ? " was " + _Av04Rules.Num(oldAv1) : "") + ") av2(" + _Av04Rules.Num(s.Av2.Value) + ") p1Sma(" + _Av04Rules.Num(s.Av2.Sma) + ")"));
		}

		/// <summary>Section 4 step 5: the filter on the newest closed 60-minute bar. Failing after the pullback started ends it and uses the setup; failing before keeps it.</summary>
		private void EvalFilter(_Av04Side s, _Av04Bar b, int state)
		{
			if (!s.Av2Has) { s.FilterOk = false; return; }
			string detail;
			string key = _Av04Rules.FilterCheck(s.Dir, s.Av1.Value, s.Av2.Value, s.Av2Values, state, b.C, out detail);
			s.FilterOk = key == null;
			if (s.FilterOk || !s.SetupLive) return;
			if (s.PbStarted) { s.UseSetup(); Events.Add(new _Av04Event("filter-failed", s.Dir, detail + ": the pullback ends, attempt used")); }
			else Events.Add(new _Av04Event(key, s.Dir, detail + ": no pullback yet, attempt kept"));
		}

		/// <summary>Section 4 step 6 on a complete RTH 5-minute bar: the handoff's first pullback starts, its lowest 5-minute bar (short: highest) moves on a new
		/// extreme (later bar on a tie), and a close beyond AV2 -/+ FailAtr x ATR60 fails it. AV2 and ATR60 are the values after the newest closed 60-minute bar.</summary>
		public void OnFive(double high, double low, double close)
		{
			double atr = Atr.Value;
			foreach (_Av04Side s in new[] { Long, Short })
			{
				if (!s.SetupLive || !s.FilterOk) continue;
				int d = s.Dir;
				double av2 = s.Av2.Value;
				if (!s.PbStarted)
				{
					if (!_Av04Rules.PullbackStart(d, low, high, av2, atr, d > 0 ? PullbackAtrLong : PullbackAtrShort)) continue;
					s.PbStarted = true; s.PbExtreme = d > 0 ? low : high; s.RefHigh = high; s.RefLow = low;
					Events.Add(new _Av04Event("pullback", d, "start() " + (d > 0 ? "low(" : "high(") + _Av04Rules.Num(s.PbExtreme) + ") " + (d > 0 ? "refHigh(" + _Av04Rules.Num(s.RefHigh) : "refLow(" + _Av04Rules.Num(s.RefLow)) + ") av2(" + _Av04Rules.Num(av2) + ")"));
				}
				else if (_Av04Rules.NewExtremeBar(d, low, high, s.PbExtreme))
				{
					bool moved = d > 0 ? low < s.PbExtreme || high != s.RefHigh : high > s.PbExtreme || low != s.RefLow;
					s.PbExtreme = d > 0 ? low : high; s.RefHigh = high; s.RefLow = low;
					if (moved) Events.Add(new _Av04Event("pullback", d, (d > 0 ? "low(" : "high(") + _Av04Rules.Num(s.PbExtreme) + ") " + (d > 0 ? "refHigh(" + _Av04Rules.Num(s.RefHigh) : "refLow(" + _Av04Rules.Num(s.RefLow)) + ")"));
				}
				if (_Av04Rules.PullbackFail(d, close, av2, atr, d > 0 ? FailAtrLong : FailAtrShort))
				{
					s.UseSetup();
					Events.Add(new _Av04Event("pullback-failed", d, "5-minute close(" + _Av04Rules.Num(close) + ") " + (d > 0 ? "below AV2 - " : "above AV2 + ") + _Av04Rules.Num(d > 0 ? FailAtrLong : FailAtrShort) + " x ATR60 (" + _Av04Rules.Num(av2) + ", " + _Av04Rules.Num(atr) + "): attempt used"));
				}
			}
		}
	}

	/// <summary>Section 3: RTH 5-minute bars (OHLC) built from closed Data1 bars by ET clock buckets, complete when the Data1 bar that ends the bucket closes (AV-07).</summary>
	internal sealed class _Av04Five
	{
		private bool m_any;
		private int m_bucket;
		private double m_h, m_l, m_c;
		public bool Done;
		public double High, Low, Close;
		public int EndMinute;

		public void Reset() { m_any = false; Done = false; }

		public void OnBar(int minuteOfDay, double high, double low, double close, int rthStartMinute, int valueEndMinute)
		{
			Done = false;
			int bucket = _Av04Rules.BucketEndMinute(minuteOfDay);
			if (m_any && bucket != m_bucket) m_any = false;   // the previous bucket never saw its end bar: not a bar
			if (!m_any) { m_bucket = bucket; m_h = high; m_l = low; m_any = true; }
			else { m_h = Math.Max(m_h, high); m_l = Math.Min(m_l, low); }
			m_c = close;
			if (minuteOfDay == bucket)
			{
				if (_Av04Rules.RthFiveBar(bucket, rthStartMinute, valueEndMinute)) { Done = true; High = m_h; Low = m_l; Close = m_c; EndMinute = bucket; }
				m_any = false;
			}
		}
	}
}

#if !AV04_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _AV_04_AVWAPHandoffContinuation : _VolumeProfileFuturesBase
	{
		// Spec 47 section 8.1: typed nested enum.
		public enum ESide { Both, LongOnly, ShortOnly }          // default Both

		private const string ID = "AV-04";
		private const string RulesVersion = "spec47-rev1.2";

		[Input] public ESide Side { get; set; }
		[Input] public int PivotN { get; set; }
		[Input] public double TestAtrLong { get; set; }
		[Input] public double TestAtrShort { get; set; }
		[Input] public int AccelBars { get; set; }
		[Input] public double PullbackAtrLong { get; set; }
		[Input] public double PullbackAtrShort { get; set; }
		[Input] public double FailAtrLong { get; set; }
		[Input] public double FailAtrShort { get; set; }
		[Input] public double StopAtrLong { get; set; }
		[Input] public double StopAtrShort { get; set; }
		[Input] public double T1RLong { get; set; }
		[Input] public double T1RShort { get; set; }
		[Input] public int MaxHoldSessions { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview section 7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		public _AV_04_AVWAPHandoffContinuation(object _ctx) : base(_ctx)
		{
			Side = ESide.Both; PivotN = 3; AccelBars = 10;
			TestAtrLong = 0.25; TestAtrShort = 0.25;
			PullbackAtrLong = 0.15; PullbackAtrShort = 0.15;
			FailAtrLong = 0.10; FailAtrShort = 0.10;
			StopAtrLong = 0.25; StopAtrShort = 0.25;
			T1RLong = 1.0; T1RShort = 1.0;
			MaxHoldSessions = 4; NewsExitMinutes = 0; NoEntryMinutesBeforeFlat = 25;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "AV"; } }

		private IOrderMarket m_le, m_se;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_cfgLogged, m_floorResolved, m_noSeries;
		private int m_floorTicks;
		private readonly _Av04Structure m_s = new _Av04Structure();
		private readonly _Av04Five m_five = new _Av04Five();
		private DateTime m_day = DateTime.MinValue, m_h60Seen = DateTime.MinValue;
		private long m_lastHighKey, m_lastLowKey;

		// Market entry sent on the previous bar (section 4 intra-bar step (3)).
		private bool m_sent;
		private double m_sentRisk = double.NaN;   // risk$ per contract of the sent market entry (planned entry to the widened stop), for the unfilled skip line
		private int m_q;

		// Trade state; the trade's AV2 is a copy of the AV2 the entry was taken on, folded on every new 60-minute bar.
		private bool m_inTrade, m_tradeAvHas;
		private readonly _Av04Avwap m_tradeAv = new _Av04Avwap();
		private DateTime m_tradeAvAnchor = DateTime.MinValue;
		private int m_side, m_tradeQty, m_held;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR;
		private string m_hostExit = "";

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			GxOrderPrefix = "AV04"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650)
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "AV04LE", EOrderAction.Buy));
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "AV04SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			// Spec 47 section 3: 60-minute fractal swings from the PRICEACTION main instance on Data2.
			PriceActionConfig.enabled = true; PriceActionConfig.dataStream = 2; PriceActionConfig.pivotMode = EPivotMode.Fractal; PriceActionConfig.strength = PivotN;
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _Av04Rules.InputProblems(PivotN, AccelBars, TestAtrLong, TestAtrShort, PullbackAtrLong, PullbackAtrShort, FailAtrLong, FailAtrShort,
				StopAtrLong, StopAtrShort, T1RLong, T1RShort, MaxHoldSessions, NewsExitMinutes, NoEntryMinutesBeforeFlat);
			if (!Enum.IsDefined(typeof(ESide), Side)) bad.Add("Side is not a defined ESide");
			if (bad.Count > 0)
			{
				trace(ETraceLevel.Error, ID + " Error: invalid inputs: " + string.Join("; ", bad.ToArray()));
				throw new ArgumentException("_AV_04_AVWAPHandoffContinuation: invalid inputs: " + string.Join("; ", bad.ToArray()));
			}
			m_s.AccelBars = AccelBars;
			m_s.TestAtrLong = TestAtrLong; m_s.TestAtrShort = TestAtrShort;
			m_s.PullbackAtrLong = PullbackAtrLong; m_s.PullbackAtrShort = PullbackAtrShort;
			m_s.FailAtrLong = FailAtrLong; m_s.FailAtrShort = FailAtrShort;
			IInstrument d2 = null;
			try { d2 = IsExist(2) ? BarsOfData(2) : null; } catch (Exception) { d2 = null; }
			if (!isMinutes(d2, 60))
			{
				m_noSeries = true;
				if (traceOn(ETraceLevel.Warning)) trace(ETraceLevel.Warning, ID + " Warning: needs Data2 = 60-minute of the same symbol (spec 47 section 2): no trades");
			}
		}

		private void resetRun()
		{
			m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false; m_noSeries = false;
			m_s.ResetRun(); m_five.Reset();
			m_day = DateTime.MinValue; m_h60Seen = DateTime.MinValue;
			m_lastHighKey = 0; m_lastLowKey = 0;
			m_sent = false; m_q = 0;
			resetTrade();
		}

		private void resetTrade()
		{
			m_inTrade = false; m_tradeAvHas = false; m_tradeAv.Reset(); m_tradeAvAnchor = DateTime.MinValue;
			m_side = 0; m_tradeQty = 0; m_held = 0;
			m_fill = 0; m_mfe = 0; m_mae = 0; m_netAtEntry = 0; m_oneR = 0;
			m_hostExit = "";
		}

		/// <summary>optionalCostFloor(1) (Ettienne 2026-12-20, all signals): a symbol with no cost row logs one startup Warning and gets no floor (0: the stop
		/// is not widened); a known floor is used; a symbol with a cost row but an unknown floor still goes through requireCostFloor (Error + throw).
		/// Resolved once per run (reset in resetRun).</summary>
		private void ensureFloor()
		{
			if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }
		}

		// Coder 2026-11-22 (owner 22:50 CT): catalogue 2.1 "no new entries after 15:30" as the NoEntryMinutesBeforeFlat input (default 25; 0 = off).
		private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }   // #146 date-aware cutoff

		/// <summary>Spec 47 section 4 intra-bar order: (00) roll reset on every closed Data1 bar; (0) day reset; (1) the pre-splice roll flatten flag, the new
		/// closed 60-minute bar and the runner exit flag (before exitBar, no 1-bar delay); (2) GxInvalidate cleared when flat, GxMinutesToNews, exitBar; (3) the
		/// market-entry unfilled / same-bar check; (4) the 60-minute structure; (5) the RTH 5-minute pullback; (6) the 1-minute trigger.</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();
			m_s.Events.Clear();
			DateTime day = tradingDayKey(Bars.Time[0]);
			DateTime et = ToEastern(Bars.Time[0]);
			int pos = StrategyInfo.MarketPosition;

			// (00) roll reset, before any early return
			if (rollResetOn(1)) rollReset(pos);

			// (0) day reset
			if (day != m_day)
			{
				m_day = day;
				m_s.DayReset(); m_five.Reset();
				if (m_inTrade) m_held++;
			}

			if (pos != 0 && !m_inTrade) onFill(pos);
			if (pos != 0) track();

			// (1) the pre-splice flatten, then the new closed 60-minute bar and the runner exit, both before exitBar
			if (pos != 0) rollFlatten(et);
			bool h60 = takeH60();
			if (h60 && pos != 0) runnerExit();

			// (2)
			if (pos == 0 && GxInvalidate) GxInvalidate = false;
			GxMinutesToNews = minutesToNews();
			exitBar();
			pos = StrategyInfo.MarketPosition;
			if (pos != 0) afterExitBar();
			else if (m_inTrade) onFlat();

			// (3) a market entry sent on the previous bar: unfilled (GxArmed while flat) or filled and closed by GX on its fill bar
			if (m_sent) sentCheck(pos);

			if (m_noSeries) return;

			// (4) swings, then the handoff, the chain and the filter on the new 60-minute bar
			pollSwings();
			if (h60) m_s.Step();
			logEvents();

			// (5) the RTH 5-minute pullback
			buildFive(et);
			if (m_five.Done) { m_s.OnFive(m_five.High, m_five.Low, m_five.Close); logEvents(); }
			expirePullbacks();

			// (6) the 1-minute trigger
			tryTrigger(day, et, pos);
		}

		/// <summary>Section 4 (00) / section 7: rollResetOn(1) drops the swing lists, AV1, AV2, the handoff and any pullback; a position still open is flattened (fallback).</summary>
		private void rollReset(int pos)
		{
			bool had = m_s.HasStructure;
			m_s.Roll(Bars.Time[0]);
			if (had) logSkip("roll-window", "rollResetOn(1): swings, AV1, AV2, the handoff and any pullback dropped");
			if (pos != 0 && !GxInvalidate)
			{
				GxInvalidate = true; m_hostExit = "ROLL";
				logSkip("roll-flatten", "fallback flatten on the splice bar (rollResetOn): GxInvalidate before exitBar");
			}
		}

		/// <summary>Section 5 roll flatten (AV-01 pre-splice rule): GxInvalidate at or after the 15:45 ET bar of the last session before the Table roll date.</summary>
		private void rollFlatten(DateTime et)
		{
			if (GxInvalidate || RollDetection == ERollDetection.Off) return;
			int sessionsToRoll = _Av04Rules.SessionsToRoll(tradingDayKey(Bars.Time[0]), RollDates);
			int etMinutes = (int)et.TimeOfDay.TotalMinutes;
			if (!_Av04Rules.RollFlattenDue(sessionsToRoll, _Av04Rules.RollFlattenSessions, etMinutes, _Av04Rules.RollFlattenEtHHMM)) return;
			GxInvalidate = true; m_hostExit = "ROLL";
			if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, ID + " roll-flatten side(" + m_side + ") sessionsToRoll(" + sessionsToRoll + ") time(" + _Av04Rules.Clock(et.TimeOfDay) + " ET): GxInvalidate before exitBar");
		}

		/// <summary>True once per new closed Data2 (60m) bar under the M-MTF closed-bar rule; feeds the ring, ATR60 and the AVWAPs, and the trade's AV2.</summary>
		private bool takeH60()
		{
			if (!IsExist(2)) { logMissingData("Data2"); return false; }
			if (BarsOfData(2).CurrentBar < 2) return false;
			DateTime t; double o, h, l, c, v;
			HtfClosedBar(2, 0, out t, out o, out h, out l, out c, out v);
			if (t == m_h60Seen || t == DateTime.MinValue) return false;
			m_h60Seen = t;
			m_s.AddBar(new _Av04Bar(t, h, l, c, v));
			if (m_tradeAvHas) m_tradeAv.Add(h, l, c, v);
			return true;
		}

		/// <summary>Section 5 runner exit: a new closed 60-minute close strictly beyond the trade's AV2 (after this bar) sets GxInvalidate before exitBar.</summary>
		private void runnerExit()
		{
			if (!m_tradeAvHas || GxInvalidate || m_s.Ring.Count == 0) return;
			_Av04Bar b = m_s.Ring[m_s.Ring.Count - 1];
			double av2 = m_tradeAv.Value;
			if (!_Av04Rules.RunnerExit(m_side, b.C, av2)) return;
			GxInvalidate = true; m_hostExit = "AV2-CLOSE";
			if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, ID + " av2-close side(" + m_side + ") h60(" + _Av04Rules.Stamp(b.T) + ") close(" + _Av04Rules.Num(b.C) + ") tradeAv2(" + _Av04Rules.Num(av2) + ") anchor(" + _Av04Rules.Stamp(m_tradeAvAnchor) + "): GxInvalidate before exitBar");
		}

		private void sentCheck(int pos)
		{
			int outcome = _Av04Rules.SentOutcome(m_sent, pos, GxArmed);
			m_sent = false;   // a position open on the fill bar also clears it
			if (outcome == 1)
			{
				exitDisarm();
				m_tradeAvHas = false;
				logSkip("unfilled", "the market entry sent on the previous bar did not fill: GX arm dropped risk$/ct(" + _Av04Rules.Num(m_sentRisk) + "), the handoff's attempt stays used");
			}
			else if (outcome == 2) m_tradeAvHas = false;   // filled and closed by GX on its fill bar: a completed trade, not unfilled
		}

		/// <summary>Section 3: the newest confirmed PRICEACTION pivots on Data2, older first.</summary>
		private void pollSwings()
		{
			_PriceActionEngine pa = PriceActionEngine;
			if (pa == null) return;
			_Pivot h = pa.LastHigh(0), l = pa.LastLow(0);
			bool newH = h != null && h.extremeTime.Ticks != m_lastHighKey, newL = l != null && l.extremeTime.Ticks != m_lastLowKey;
			if (newH) m_lastHighKey = h.extremeTime.Ticks;
			if (newL) m_lastLowKey = l.extremeTime.Ticks;
			if (newH && newL && l.extremeTime < h.extremeTime) { addSwing(l); addSwing(h); return; }
			if (newH) addSwing(h);
			if (newL) addSwing(l);
		}

		private void addSwing(_Pivot p) { m_s.AddSwing(new _Av04Swing(p.isHigh, p.price, p.extremeTime, p.confirmTime)); }

		private void buildFive(DateTime et)
		{
			int valueEnd = (int)RthValueEndEt(GlobexDate(Bars.Time[0])).TotalMinutes;
			m_five.OnBar((int)et.TimeOfDay.TotalMinutes, Bars.High[0], Bars.Low[0], Bars.Close[0], (int)DefaultRthStart.TotalMinutes, valueEnd);
		}

		/// <summary>Section 4 step 6: a pullback still live at the entry cut-off expires and uses the handoff's attempt.</summary>
		private void expirePullbacks()
		{
			foreach (_Av04Side s in new[] { m_s.Long, m_s.Short })
			{
				if (!s.SetupLive || !s.PbStarted || entryOpen()) continue;
				s.UseSetup();
				logSkip("entry-expired", "side(" + s.Dir + ") pullback still live at the entry cut-off (" + NoEntryMinutesBeforeFlat + " min before flat-by): attempt used");
			}
		}

		private void logEvents()
		{
			foreach (_Av04Event e in m_s.Events)
			{
				if (e.Key == "swing") { if (journalOn()) trace(ETraceLevel.Journal, ID + " SWING " + e.Detail); }
				else if (e.Key == "av1") { if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, ID + " AV1 side(" + e.Side + ") " + e.Detail); }
				else if (e.Key == "handoff") { if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, ID + " HANDOFF " + e.Detail); }
				else if (e.Key == "pullback") { if (journalOn()) trace(ETraceLevel.Journal, ID + " PULLBACK side(" + e.Side + ") " + e.Detail); }
				else if (e.Key == "test" || e.Key == "no-acceleration") { if (traceOn(ETraceLevel.Verbose)) trace(ETraceLevel.Verbose, ID + " " + e.Key + " side(" + e.Side + ") " + e.Detail); }
				else if (e.Key == "anchor-outside-ring") { if (traceOn(ETraceLevel.Warning)) trace(ETraceLevel.Warning, ID + " Warning: side(" + e.Side + ") " + e.Detail); }
				else logSkip(e.Key, "side(" + e.Side + ") " + e.Detail);   // warmup, sequence-broken, av2-young, filter-failed, pullback-failed
			}
			m_s.Events.Clear();
		}

		private bool sideOff(int side) { return Side == ESide.LongOnly && side < 0 || Side == ESide.ShortOnly && side > 0; }
		private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }
		private bool rollLead(DateTime day) { return RollDetection != ERollDetection.Off && _Av04Rules.RollLead(_Av04Rules.SessionsToRoll(day, RollDates), _Av04Rules.RollFlattenSessions); }

		/// <summary>Section 4 steps 7-9: the first 1-minute close strictly beyond the reference bar of a live pullback. Kept blocks (before-0945, position-open,
		/// roll-window, roll-lead, event-blackout, news) leave the pullback live; side-off, stop-beyond-entry and size-0 use the handoff's attempt.</summary>
		private void tryTrigger(DateTime day, DateTime et, int pos)
		{
			foreach (_Av04Side s in new[] { m_s.Long, m_s.Short })
			{
				if (!s.SetupLive || !s.PbStarted) continue;
				int side = s.Dir;
				double close = Bars.Close[0];
				if (!_Av04Rules.Trigger(side, close, s.RefHigh, s.RefLow)) continue;
				if (!IsRthValueBarEt(et)) continue;
				string at = "side(" + side + ") close(" + _Av04Rules.Num(close) + ") " + (side > 0 ? "refHigh(" + _Av04Rules.Num(s.RefHigh) : "refLow(" + _Av04Rules.Num(s.RefLow)) + ") at " + _Av04Rules.Clock(et.TimeOfDay) + " ET";
				if (et.TimeOfDay < _Av04Rules.TriggerFrom) { logSkip("before-0945", at + ": trigger before 09:45 ET, pullback stays live"); continue; }
				if (pos != 0 || m_sent) { logSkip("position-open", at + ": a position is open, pullback stays live"); continue; }
				if (rollDay(day)) { logSkip("roll-window", at + ": roll-window day, pullback stays live"); continue; }
				if (rollLead(day)) { logSkip("roll-lead", at + ": the roll lead (last session before the roll date), pullback stays live"); continue; }
				if (EventBlackout) { logSkip("event-blackout", at + ": tier-1 blackout -2/+10, attempt kept"); continue; }
				if (newsWindow()) { logSkip("news", at + ": NewsExitMinutes window, attempt kept"); continue; }
				if (!entryOpen()) { s.UseSetup(); logSkip("entry-expired", at + ": entry cut-off, attempt used"); continue; }
				if (sideOff(side)) { s.UseSetup(); logSkip("side-off", at + ": blocked by Side(" + Side + "), attempt used"); continue; }
				arm(s, et);
			}
		}

		private void arm(_Av04Side s, DateTime et)
		{
			int side = s.Dir;
			ensureFloor();
			double tick = orderTick(), entry = Bars.Close[0], atr = m_s.Atr.Value, av2 = s.Av2.Value;
			double structural = roundPx(EPriceRole.Stop, side > 0, _Av04Rules.StructuralStop(side, s.PbExtreme, av2, atr, side > 0 ? StopAtrLong : StopAtrShort, tick));   // GX spec rev 1.4 §4.14.4 step 2: the structural stop away from the entry
			double widened = roundPx(EPriceRole.Stop, side > 0, _Av04Rules.Widen(side, entry, structural, m_floorTicks * tick));   // GX spec rev 1.4 §4.14.4 step 3: the widened stop re-rounded
			string risk = " risk$/ct(" + _Av04Rules.Num(Math.Abs(entry - widened) * bpv()) + ")";   // the stop exists from here on: every skip line carries risk$
			if (!_Av04Rules.StopBeyond(side, entry, structural, tick) || !_Av04Rules.StopBeyond(side, entry, widened, tick))
			{
				s.UseSetup();
				logSkip("stop-beyond-entry", "side(" + side + ") structural(" + _Av04Rules.Num(structural) + ") or widened stop(" + _Av04Rules.Num(widened) + ") not at least 1 tick beyond the planned entry(" + _Av04Rules.Num(entry) + ")" + ((!(double.IsNaN(widened) || double.IsInfinity(widened)) && side * (entry - widened) > 0) ? " risk$/ct(" + _Av04Rules.Num(Math.Abs(entry - widened) * bpv()) + ")" : (!(double.IsNaN(structural) || double.IsInfinity(structural)) && side * (entry - structural) > 0) ? " risk$/ct(" + _Av04Rules.Num(Math.Abs(entry - structural) * bpv()) + ")" : (double.IsNaN(widened) || double.IsInfinity(widened)) && (double.IsNaN(structural) || double.IsInfinity(structural)) ? " risk$/ct(n/a: no stop)" : " risk$/ct(n/a: stop on the wrong side of the entry)") + ": attempt used");
				return;
			}
			int q = proposeSize(side, entry, structural, widened);
			if (q < 1)
			{
				s.UseSetup();
				logSkip("size-0", "side(" + side + ") entry(" + _Av04Rules.Num(entry) + ") widenedStop(" + _Av04Rules.Num(widened) + ") risk$/ct(" + _Av04Rules.Num(Math.Abs(entry - widened) * bpv()) + ") sizer q 0 (see the SIZE line for the binding cap): attempt used");
				return;
			}
			double t1Points = _Av04Rules.T1Points(entry, widened, side > 0 ? T1RLong : T1RShort);
			configureGx(t1Points);
			string name = side > 0 ? "AV04LE" : "AV04SE";
			double gxStop = exitPlan(side > 0, entry, structural, q, market(s, structural), name);
			double refHigh = s.RefHigh, refLow = s.RefLow, pbExtreme = s.PbExtreme;
			s.UseSetup();   // the entry uses the handoff's attempt
			if (double.IsNaN(gxStop)) { logSkip("plan-rejected", "side(" + side + ") GX exitPlan rejected the plan" + risk + ": attempt used"); return; }
			m_q = q;
			m_tradeAv.CopyFrom(s.Av2); m_tradeAvHas = true; m_tradeAvAnchor = s.Av2Anchor;
			if (side > 0) (entryOpen() ? m_le : null)?.Send(m_q);
			else (entryOpen() ? m_se : null)?.Send(m_q);
			m_sent = true; m_sentRisk = Math.Abs(entry - widened) * bpv();
			double t1 = roundPx(EPriceRole.Target, side > 0, side > 0 ? entry + t1Points : entry - t1Points);   // GX spec rev 1.4 §4.14.4 step 5: the journalled t1 away from the entry (journal only; GX gets t1Points)
			if (traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, ID + " ARM side(" + side + ") entry(" + _Av04Rules.Num(entry) + ") stop(" + _Av04Rules.Num(gxStop) + ") t1(" + _Av04Rules.Num(t1) + ") R(" + _Av04Rules.Num(Math.Abs(entry - gxStop))
					+ ") q(" + q + ") av1(" + _Av04Rules.Num(s.Av1.Value) + ") av2(" + _Av04Rules.Num(av2) + ") av2Slope(" + _Av04Rules.Num(av2Slope(s)) + ") p1Sma(" + _Av04Rules.Num(s.Av2.Sma) + ") pullback(" + _Av04Rules.Num(pbExtreme)
					+ ") ref(" + _Av04Rules.Num(side > 0 ? refHigh : refLow) + ") time(" + _Av04Rules.Clock(et.TimeOfDay) + " ET)");
			if (journalOn()) journalArm(name, entry, gxStop, t1, null);
		}

		private static double av2Slope(_Av04Side s)
		{
			int n = s.Av2Values.Count;
			return n > _Av04Rules.SlopeSpan ? s.Av2Values[n - 1] - s.Av2Values[n - 1 - _Av04Rules.SlopeSpan] : double.NaN;
		}

		/// <summary>Section 5 GX configuration, all fields explicit: EntryProvided stop, ScaleOutThenRunner T1 at T1R x R for 50% (1 lot exits at T1), no final
		/// target, no break-even, no trail, HoldOvernight with MaxHoldDays = MaxHoldSessions.</summary>
		private void configureGx(double t1Points)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = PowerLanguage.Function.ETargetMode.ScaleOutThenRunner;
			GxConfig.T1Mode = ET1Mode.Trigger;
			GxConfig.T1Unit = ETriggerUnit.Points;
			GxConfig.T1Value = t1Points;
			GxConfig.T1ScalePct = 0.5;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			GxConfig.FinalTargetValue = 0;
			GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.HoldOvernight;   // owner 2026-11-22: multi-day idea, hold overnight
			GxConfig.FlatByHHMM = -1;
			GxConfig.MaxHoldDays = MaxHoldSessions;   // 4: the flat-by cutoff of the 4th trading session after the entry session
			GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;
			GxConfig.NewsExitMinutes = NewsExitMinutes;
		}

		private ExitMarket market(_Av04Side s, double structural)
		{
			ExitMarket mkt = new ExitMarket();
			mkt.Tick = orderTick(); mkt.FloorTicks = m_floorTicks;
			try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			mkt.EntryStop = structural; mkt.SignalLow = s.RefLow; mkt.SignalHigh = s.RefHigh;
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);
			return mkt;
		}

		private void onFill(int pos)
		{
			m_inTrade = true;
			m_side = pos > 0 ? +1 : -1;
			m_held = 0;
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
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + (m_hostExit.Length > 0 && r == "INVALIDATE" ? ":" + m_hostExit : "") + ") px(" + _Av04Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") held(" + m_held + " sessions after entry)");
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

		private static bool isMinutes(IInstrument b, int minutes)
		{
			try { return b != null && b.Info.Resolution.Type == EResolution.Minute && b.Info.Resolution.Size == minutes; }
			catch (Exception) { return false; }
		}

		private void logCfg()
		{
			m_cfgLogged = true;
			ensureFloor();
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " Side(" + Side + ") PivotN(" + PivotN + ") AccelBars(" + AccelBars + ") testAtr(" + _Av04Rules.Num(TestAtrLong) + "/" + _Av04Rules.Num(TestAtrShort)
				+ ") PullbackAtr(" + _Av04Rules.Num(PullbackAtrLong) + "/" + _Av04Rules.Num(PullbackAtrShort) + ") failAtr(" + _Av04Rules.Num(FailAtrLong) + "/" + _Av04Rules.Num(FailAtrShort)
				+ ") stopAtr(" + _Av04Rules.Num(StopAtrLong) + "/" + _Av04Rules.Num(StopAtrShort) + ") t1R(" + _Av04Rules.Num(T1RLong) + "/" + _Av04Rules.Num(T1RShort) + ") MaxHoldSessions(" + MaxHoldSessions
				+ ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ") data2(" + (m_noSeries ? "not 60m: no trades" : "60m") + ") adv(Data" + AdvDataStream + ") newsExitMin(" + NewsExitMinutes + ") cut-off(" + NoEntryMinutesBeforeFlat
				+ " min) session(HoldOvernight) sizing(" + SizingMode + ") family(" + PortfolioFamily + ")");
		}

		private double minutesToNews()
		{
			if (NewsExitMinutes <= 0) return double.NaN;
			try { var e = EventCalendar; return e != null ? e.MinutesTo(EEventTier.T1) : double.NaN; } catch (Exception) { return double.NaN; }
		}

		/// <summary>Prog 7.6: 0 < MinutesTo(T1) < NewsExitMinutes + bar minutes blocks new entries (PS-25:1069-1074).</summary>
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
