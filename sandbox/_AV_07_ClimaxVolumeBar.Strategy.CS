// ## 1. Identity
// Catalogue ID: AV-07 (with merged A2-17)
// ID mapping: AV-07 -> _AV_07_ClimaxVolumeBar.Strategy.CS (class _AV_07_ClimaxVolumeBar).
// Name: AV-07 climax-volume-bar AVWAP (selling climax at a session low -> long; buying climax at a session high -> short)
// Header version: 2
// Rules version: specs/strategies/44-av-07-climax-volume-bar-avwap.md Rev 1.2 (locked 2026-12-28). Full-spec rebuild in place of the 2026-11-15 sandbox port.
// Study class: _AV_07_ClimaxVolumeBar
// File: sandbox/_AV_07_ClimaxVolumeBar.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/44-av-07-climax-volume-bar-avwap.md Rev 1.2 (catalogue AV-07 with merged A2-17, sections 2.1-2.3; programme overview rev 1.65).
// Taken from the source: the same-clock 5-minute slot volume z >= ClimaxZ (3.0) against the last 20 full RTH sessions, the session-extreme test on the 5-minute bar,
// the tier-1 news-climax exclusion, the host AVWAP on Data1 1-minute typical price x volume from the climax bucket, the first 5-minute close strictly beyond
// AVWAP +/- delta against the climax, the first HL (short: LH) after the cross, the buy-stop 1 tick above the HL bar high, the stop at the climax low - 1 tick
// widened to the cost floor, the single 1.5 R target, one attempt per trading day, flat by 15:55 ET.
// Research assumption: none beyond the locked spec. The port (z against the prior 20 five-minute bars, the 1-minute extreme, a market order on the cross,
// Gate / ExitMode / sandboxBook) is replaced by this rebuild; the file and class name are kept (spec 44 section 14 item 13). The merged A2-17 daily arm is not
// built (locked section 14 item 11: offline event study only).
//
// ## 3. Hypothesis
// Mechanism: a volume climax (volume z >= 3 for its clock slot) at a session extreme is where the largest single cohort transacted; if price later trades through
// that cohort's AVWAP, a big block of positions flips from profit to loss (catalogue AV-07, a hypothesis).
// Link: specs/strategies/44-av-07-climax-volume-bar-avwap.md section 1. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: on a new complete RTH 5-minute bar (built from closed Data1 bars) whose same-slot volume z >= ClimaxZ and whose low is strictly below every earlier
// complete RTH 5-minute low of the session (selling climax, long; short: high strictly above every earlier high), not overlapping a tier-1 blackout, the bar
// anchors the AVWAP. A later complete RTH 5-minute close strictly above AVWAP + delta (short: below AVWAP - delta), delta = max(2 ticks, 0.10 x ATR5), is the cross.
// After the cross, the first later complete RTH 5-minute bar whose low is strictly above the previous bar's low and strictly above the AVWAP is the HL (short: LH);
// it arms a buy-stop AV07LE 1 tick above its high (short: sell-stop AV07SE 1 tick below its low) from 09:45 ET.
// Management: a pending stop is cancelled by a 5-minute low below the HL (hl-broken), a 5-minute close at or below the AVWAP (back-through-avwap), a roll-window
// day or rollResetOn(1), or the entry cut-off (entry-expired); it pauses in a tier-1 blackout or the NewsExitMinutes window. No break-even, no trail, no adds.
// Exit: GX stop AV07LS / AV07SS, target AV07LT / AV07ST at trigger +/- TargetR x R, market exits AV07LX / AV07SX (flat by 15:55 ET, news exit when NewsExitMinutes > 0).
// The host sends no exit order of its own; exitPlan is called in the same CalcBar as the first stop Send.
//
// ## 5. Timing
// Signal evaluated: closed bars only. CalcBar returns unless Bars.Status is EBarState.Close. RTH and 24-hour 5-minute bars are built from closed Data1 bars and
// evaluated once, on the Data1 bar that ends the bucket.
// Order sent: stop AV07LE / AV07SE on the Data1 bar that completes the HL (LH) bar (or the first closed Data1 bar at or after 09:45 ET for an earlier HL), re-sent on
// every closed RTH Data1 bar at or after 09:45 ET while pending, until filled, cancelled or the entry cut-off.
// Can fill: a later Data1 bar for the resting stop. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: one attempt per trading day, both sides together. The attempt is used when the stop is first armed, or by a size-0 / stop-beyond-entry / no-target /
// trigger-passed / side-off skip at the arm. An event-blackout, news, entry-cutoff, roll-window or pre-09:45 block at the arm does not use it.
// Same session after a stop: no. A cancelled or expired stop does not give the attempt back; a stop that fills and is closed on the same bar also uses it.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; NQ, CL and GC as replication with their own RTH clocks from the M-INSTR row (catalogue AV-07). Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 1-day (ADV20, AdvDataStream).
// Data1: @ES 1-minute, dxFeed continuous unadjusted, 24h Globex template. The RTH 5-minute bars (OHLC + volume), the 24-hour 5-minute bars (ATR5) and the AVWAP are
// built from closed Data1 bars. Tests use data through 2024-12-31 only.
// Data2: @ES 1-day, read by the ThreeCap sizer through AdvDataStream (the research chart sets AdvDataStream = 2). Not required by the signal.
// Further series: Not applicable
// Warmup: 10 full RTH sessions of slot volumes (ClimaxMinSessions) before a slot z exists; 15 closed 24-hour 5-minute bars for ATR5 (NaN until then: warmup).
//
// ## 9. Entry and filters
// All of these must be true: a live anchor, the cross, the first HL (short: LH), the Side input allows the side, the ET close at or after 09:45, not a roll-window day
// (IsRollWindow(day) || rollOn(1)), no EventBlackout, not inside the NewsExitMinutes window, the entry cutoff open, no open position, the day's attempt unused,
// Bars.Close[0] not already through the trigger, the widened stop at least 1 tick beyond the trigger, the target beyond the trigger and a sizer q of at least 1.
// Skip when: warmup, ambiguous-climax, news-climax, climax-ignored, back-through-avwap, hl-broken, lh-broken, trigger-passed, stop-beyond-entry, no-target, size-0,
// side-off, entry-expired, roll-window, event-blackout, news, before-0945, entry-cutoff, position-open, attempt-used (rate-limited Info lines through logSkip,
// each naming the condition).
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it
// (catalogue 2.1, early closes included); a pending stop is cancelled there (entry-expired).
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, trigger, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview section 7.8.1), or FixedContracts in the
// mechanics mode, on the arming bar and every pending bar.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a
// rate-limited size-0 line, never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: AV07LE / AV07SE (stop, Contracts.UserSpecified with q in Send), sent through (entryOpen() ? m_le : null)?.Send( / (entryOpen() ? m_se : null)?.Send(.
// Exit orders: GX only (prefix AV07): AV07LS / AV07SS stop, AV07LT / AV07ST target, AV07LX / AV07SX market exits, AV07LF / AV07SF protective stops. The host creates no exit orders.
// Fill assumption: a stop rests until filled, cancelled or expired. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: GxMinutesToNews = minutesToNews() and exitBar on every closed Data1 bar. A newer climax while in a position is logged climax-ignored (Verbose) and not taken.
// No break-even, no trail, no partial, no adds.
//
// ## 13. Exits
// Hard stop: climax bar low - 1 tick (short: climax bar high + 1 tick), widened to m_floorTicks ticks from the trigger when closer; GX EntryProvided.
// Target: GX SingleTarget, FinalTargetUnit Points, FinalTargetValue = TargetRLong x R (short: TargetRShort), R = trigger - widened stop. The catalogue's trail target is not built.
// Time exit: flat by 15:55 ET (GxConfig.SessionExit = FlatBy, FlatByHHMM = -1 = RTH close - 5 min, early-close aware; TimeStopBars / TimeStopMinutes / MaxHoldDays 0). No overnight hold.
// Invalidation: before the fill, hl-broken / lh-broken, back-through-avwap, roll-window, entry-expired, trigger-passed after a pause and size-0 cancel the pending stop (exitDisarm).
//
// ## 14. Regimes
// Suitable: sessions with a genuine volume climax at an extreme followed by a reversal through the climax cohort's AVWAP.
// Unsuitable: tier-1 news spikes (excluded), roll-window days, half days (not in the slot pools).
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "AV").
// Engines enabled: F-SESS (sessionClock, tradingDayKey, IsRthValueBarEt, RthValueEndEt, todHalfDay, roll helpers), M-EVENT (T1 -2/+10), M-INSTR (cost floor, margin rows), embedded GX.
// Not used for signals: PRICEACTION, _TodNormaliser (its 5-minute buckets are one minute off the clock 5-minute bars), _AvwapManager (VolumeClimax anchors on 1-minute bars), profiles, M-DAILY.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10 (no flatten). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; a 5-minute bar is read only once its last Data1 bar closed.
// Repaint: Not applicable (closed bars only).
// Survivorship: Not applicable
// Rolls: no entry on a roll-window day (IsRollWindow(day) || rollOn(1)); rollResetOn(1) clears the anchor, AVWAP, cross and HL and cancels a pending stop; the slot pools are kept across rolls.
// Data quality: the slot pools, the AVWAP sums and the setup state live in member variables, never deep Bars[k] reads; a zero-volume Data1 bar adds nothing to the AVWAP.
// Other: the current session never enters its own slot pool; half days are not committed.
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core is fixed; the registered sweep is ClimaxZ {2.5, 3.5} (2 cells).
//
// Input: Side
// Purpose: direction filter (spec 44 section 4 step 9; locked section 14 item 10).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: a signal on a blocked side is skipped side-off at the arm and uses the shared daily attempt.
// Interactions: the one attempt per day is shared by both sides.
// Fixed or research-tuned: fixed
//
// Input: ClimaxZ
// Purpose: the minimum same-slot volume z of a climax bar (spec 44 section 4 step 2; locked section 14 item 1).
// Default: 3.0
// Units: same-slot volume z-score (population sigma)
// Range: greater than 0 (otherwise invalid: an Error line and ArgumentException)
// Effect: a complete RTH 5-minute bar with z >= ClimaxZ at a session extreme is a climax; z == ClimaxZ qualifies.
// Interactions: the slot pools (20 sessions, at least 10).
// Fixed or research-tuned: research-tuned (catalogue sweep {2.5, 3.5})
//
// Input: DeltaMinTicksLong / DeltaMinTicksShort
// Purpose: the tick part of delta for the cross (spec 44 section 4 step 5; locked section 14 item 6).
// Default: 2 / 2
// Units: ticks
// Range: 0 or more (otherwise invalid: an Error line and ArgumentException)
// Effect: delta = max(DeltaMinTicks x tick, DeltaAtr x ATR5).
// Interactions: DeltaAtrLong / DeltaAtrShort.
// Fixed or research-tuned: fixed (catalogue 2.1)
//
// Input: DeltaAtrLong / DeltaAtrShort
// Purpose: the ATR part of delta for the cross (spec 44 section 4 step 5; locked section 14 item 6).
// Default: 0.10 / 0.10
// Units: multiple of ATR5
// Range: 0 or more (otherwise invalid: an Error line and ArgumentException)
// Effect: delta = max(DeltaMinTicks x tick, DeltaAtr x ATR5).
// Interactions: DeltaMinTicksLong / DeltaMinTicksShort.
// Fixed or research-tuned: fixed (catalogue 2.1)
//
// Input: TargetRLong / TargetRShort
// Purpose: the single target distance (spec 44 section 5; locked section 14 item 9).
// Default: 1.5 / 1.5
// Units: R (R = trigger - widened stop, short widened stop - trigger)
// Range: greater than 0 (otherwise invalid: an Error line and ArgumentException)
// Effect: target = trigger + TargetRLong x R (short: trigger - TargetRShort x R).
// Interactions: the cost floor widens R.
// Fixed or research-tuned: fixed (catalogue AV-07)
//
// Input: NewsExitMinutes
// Purpose: pre-release exit and entry window before a tier-1 event (spec 44 section 7).
// Default: 0 (off)
// Units: minutes
// Range: 0 to 120 (otherwise invalid: an Error line and ArgumentException)
// Effect: when above 0, GX exits before a tier-1 release (GxMinutesToNews = minutesToNews() before every exitBar) and 0 < MinutesTo(T1) < NewsExitMinutes + Data1 bar minutes blocks an arm (news) and pauses a pending stop.
// Interactions: EventBlackout -2/+10 (always on) blocks entries separately (event-blackout).
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: no new entry in the last N minutes before the date-aware flat-by cutoff (catalogue 2.1: no new entries after 15:30; flat by 15:55).
// Default: 25 minutes (owner 2026-11-22 22:50 CT).
// Units: minutes
// Range: 0 or more (a negative value is invalid: an Error line and ArgumentException). 0 disables the window (the flat-by cutoff itself still blocks).
// Effect: an entry order is not sent when its fill bar (the next bar) would end at or after the cutoff minus N minutes (entry-cutoff at the arm; a pending stop is cancelled, entry-expired).
// Interactions: the flat-by cutoff (GX FlatBy, early-close aware).
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview section 7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset.
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1; AdvDataStream 0 or a Data index.
// Effect: sets the entry size through proposeSize(side, trigger, structuralStop, widenedStop). ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT); q < 1 skips (size-0), never a forced 1.
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-12-28. No result for this file has been read.
// catalogue-default: judge this file by its catalogue kill (K-FL-anchor: no better than the same rule anchored at a random non-climax 5-minute bar at the same session extreme), catalogue section 2.3. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/Av07Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified.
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
// journalArm name: AV07LE / AV07SE.
// logSignal tag: AV-07
// Skip / flatten lines: AV-07 CFG / CLIMAX / CROSS / HL / ARM / EXIT, and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the skip lines). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together, also rename the internal _Av07Rules and _Av07Setup.
// The pure rules (_Av07Rules) and the setup state machine (_Av07Setup) compile off-MC under AV07_OFFMC for tests/Av07Tests; the strategy class is behind #if !AV07_OFFMC.
// No sandbox file derives from this class.
// IOG is disabled.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>AV-07 rules that do not touch MultiCharts (spec 44 sections 3, 4, 5, 5a, 8). tests/Av07Tests compiles this file with AV07_OFFMC.</summary>
	internal static class _Av07Rules
	{
		public const int ClimaxSessions = 20;      // slot pool length (constant, spec 44 section 8.1)
		public const int ClimaxMinSessions = 10;   // fewer pool values -> warmup
		public const int AtrLength = 14;
		public static readonly TimeSpan FiveMinutes = TimeSpan.FromMinutes(5);
		public static readonly TimeSpan ArmFrom = new TimeSpan(9, 45, 0);

		/// <summary>Section 3: the ET close minute of the clock 5-minute bucket that holds a Data1 bar with ET close minute m (bars ending :x1-:x5 -> :x5).</summary>
		public static int BucketEndMinute(int minuteOfDay)
		{
			int r = minuteOfDay % 5;
			return r == 0 ? minuteOfDay : minuteOfDay + (5 - r);
		}

		/// <summary>Section 3: the slot key of a 5-minute bar, its ET close time as HHmm.</summary>
		public static int SlotKey(int endMinute) { int m = ((endMinute % 1440) + 1440) % 1440; return (m / 60) * 100 + m % 60; }

		/// <summary>Section 2: a built 5-minute bar counts as an RTH bar only when its ET start is at or after 09:30 and its ET close is at or before the RTH value end.</summary>
		public static bool RthFiveBar(int endMinute, int rthStartMinute, int valueEndMinute) { return endMinute - 5 >= rthStartMinute && endMinute <= valueEndMinute; }

		/// <summary>Section 3: z = (v - mean) / sigma with population sigma; NaN when fewer than ClimaxMinSessions values; NaN when sigma = 0 (no climax).</summary>
		public static double Z(double v, IList<double> pool)
		{
			if (pool == null || pool.Count < ClimaxMinSessions) return double.NaN;
			double mean = 0;
			for (int i = 0; i < pool.Count; i++) mean += pool[i];
			mean /= pool.Count;
			double ss = 0;
			for (int i = 0; i < pool.Count; i++) ss += (pool[i] - mean) * (pool[i] - mean);
			double sd = Math.Sqrt(ss / pool.Count);
			if (!(sd > 0)) return double.NaN;
			return (v - mean) / sd;
		}

		/// <summary>Section 4 step 2: z >= ClimaxZ (equal qualifies); NaN z never qualifies.</summary>
		public static bool ClimaxZ(double z, double climaxZ) { return !double.IsNaN(z) && z >= climaxZ; }

		/// <summary>Section 4 step 5: delta = max(minTicks x tick, atrMult x ATR5); NaN while ATR5 is NaN (warmup).</summary>
		public static double Delta(int minTicks, double tick, double atrMult, double atr5)
		{
			if (double.IsNaN(atr5)) return double.NaN;
			return Math.Max(minTicks * tick, atrMult * atr5);
		}

		/// <summary>Section 3 (spec 26 I14): two 5-minute bars are contiguous when exactly 5 minutes apart.</summary>
		public static bool Contiguous(DateTime t, DateTime previous) { return t - previous == FiveMinutes; }

		/// <summary>Section 3: the true range of a bar; high - low when the previous bar is not contiguous or unknown.</summary>
		public static double TrueRange(double high, double low, double previousClose, bool contiguous)
		{
			if (!contiguous || double.IsNaN(previousClose)) return high - low;
			return Math.Max(high, previousClose) - Math.Min(low, previousClose);
		}

		/// <summary>Section 3: ATR5, the simple mean of the last n closed 24-hour 5-minute true ranges (index 0 = newest; n + 1 bars needed), NaN in warm-up.</summary>
		public static double MeanTrueRange(IList<DateTime> time, IList<double> high, IList<double> low, IList<double> close, int n)
		{
			if (n < 1 || time == null || time.Count < n + 1 || high.Count < n + 1 || low.Count < n + 1 || close.Count < n + 1) return double.NaN;
			double sum = 0;
			for (int k = 0; k < n; k++)
			{
				double tr = TrueRange(high[k], low[k], close[k + 1], Contiguous(time[k], time[k + 1]));
				if (double.IsNaN(tr)) return double.NaN;
				sum += tr;
			}
			return sum / n;
		}

		/// <summary>Section 3: the Data1 typical price (H + L + C) / 3.</summary>
		public static double Typical(double high, double low, double close) { return (high + low + close) / 3.0; }

		/// <summary>Section 4 step 5: the cross. Long: close strictly above AVWAP + delta; short: close strictly below AVWAP - delta.</summary>
		public static bool Cross(int side, double close, double avwap, double delta)
		{
			if (double.IsNaN(close) || double.IsNaN(avwap) || double.IsNaN(delta)) return false;
			return side > 0 ? close > avwap + delta : side < 0 && close < avwap - delta;
		}

		/// <summary>Section 4 step 5: a close back through the AVWAP loses the cross. Long: close <= AVWAP; short: close >= AVWAP.</summary>
		public static bool BackThrough(int side, double close, double avwap)
		{
			if (double.IsNaN(close) || double.IsNaN(avwap)) return false;
			return side > 0 ? close <= avwap : side < 0 && close >= avwap;
		}

		/// <summary>Section 4 step 6: the HL (short: LH). Long: low strictly above the previous low and strictly above the AVWAP; short: high strictly below the previous high and the AVWAP.</summary>
		public static bool Pivot(int side, double high, double low, double prevHigh, double prevLow, double avwap)
		{
			if (double.IsNaN(avwap)) return false;
			return side > 0 ? low > prevLow && low > avwap : side < 0 && high < prevHigh && high < avwap;
		}

		/// <summary>Section 5: a later 5-minute bar breaks the HL (low strictly below the HL low; short: high strictly above the LH high).</summary>
		public static bool PivotBroken(int side, double high, double low, double hlHigh, double hlLow)
		{
			return side > 0 ? low < hlLow : side < 0 && high > hlHigh;
		}

		/// <summary>Section 4 step 6: buy-stop 1 tick above the HL bar high (short: sell-stop 1 tick below the LH bar low).</summary>
		public static double Trigger(int side, double high, double low, double tick) { return side > 0 ? high + tick : low - tick; }

		/// <summary>Section 4 step 6: Bars.Close[0] already through the trigger (long >=, short <=).</summary>
		public static bool TriggerPassed(int side, double close, double trigger) { return side > 0 ? close >= trigger : side < 0 && close <= trigger; }

		/// <summary>Section 5: the structural stop, climax low - 1 tick (short: climax high + 1 tick).</summary>
		public static double Stop(int side, double climaxHigh, double climaxLow, double tick) { return side > 0 ? climaxLow - tick : climaxHigh + tick; }

		/// <summary>The cost floor: the stop at least floorDist from the trigger (long min, short max); 0 leaves the stop unchanged.</summary>
		public static double Widen(int side, double entry, double stop, double floorDist)
		{
			if (!(floorDist > 0)) return stop;
			return side > 0 ? Math.Min(stop, entry - floorDist) : Math.Max(stop, entry + floorDist);
		}

		/// <summary>Section 5: the widened stop at least 1 tick beyond the trigger, else stop-beyond-entry.</summary>
		public static bool StopBeyond(int side, double trigger, double widened, double tick)
		{
			if (double.IsNaN(trigger) || double.IsNaN(widened)) return false;
			double eps = tick * 1e-6;
			return side > 0 ? widened <= trigger - tick + eps : side < 0 && widened >= trigger + tick - eps;
		}

		/// <summary>Section 5: target = trigger + targetR x R (short: trigger - targetR x R), R on the widened stop.</summary>
		public static double Target(int side, double trigger, double widened, double targetR)
		{
			double r = Math.Abs(trigger - widened);
			return side > 0 ? trigger + targetR * r : trigger - targetR * r;
		}

		/// <summary>Section 5: the target beyond the trigger, else no-target.</summary>
		public static bool TargetOk(int side, double target, double trigger)
		{
			if (double.IsNaN(target) || double.IsNaN(trigger)) return false;
			return side > 0 ? target > trigger : side < 0 && target < trigger;
		}

		/// <summary>Section 5: the pending stop is resent only on an RTH bar at or after 09:45 ET.</summary>
		public static bool ResendBar(bool rthValueBar, TimeSpan closeEt) { return rthValueBar && closeEt >= ArmFrom; }

		public static string Clock(TimeSpan t) { return t.ToString(@"hh\:mm", CultureInfo.InvariantCulture); }

		/// <summary>StartCalc validation (spec 44 section 8.1). Empty when every input is valid.</summary>
		public static List<string> InputProblems(double climaxZ, int dtL, int dtS, double daL, double daS, double trL, double trS, int newsExit, int noEntry)
		{
			var bad = new List<string>();
			if (double.IsNaN(climaxZ) || !(climaxZ > 0)) bad.Add("ClimaxZ(" + Num(climaxZ) + ") must be > 0");
			if (dtL < 0) bad.Add("DeltaMinTicksLong(" + dtL + ") must be >= 0");
			if (dtS < 0) bad.Add("DeltaMinTicksShort(" + dtS + ") must be >= 0");
			if (double.IsNaN(daL) || daL < 0) bad.Add("DeltaAtrLong(" + Num(daL) + ") must be >= 0");
			if (double.IsNaN(daS) || daS < 0) bad.Add("DeltaAtrShort(" + Num(daS) + ") must be >= 0");
			if (double.IsNaN(trL) || !(trL > 0)) bad.Add("TargetRLong(" + Num(trL) + ") must be > 0");
			if (double.IsNaN(trS) || !(trS > 0)) bad.Add("TargetRShort(" + Num(trS) + ") must be > 0");
			if (newsExit < 0 || newsExit > 120) bad.Add("NewsExitMinutes(" + newsExit + ") must be 0 to 120");
			if (noEntry < 0) bad.Add("NoEntryMinutesBeforeFlat(" + noEntry + ") must be >= 0");
			return bad;
		}

		public static string Num(double v)
		{
			if (double.IsNaN(v)) return "NaN";
			if (double.IsInfinity(v)) return v > 0 ? "+inf" : "-inf";
			return Math.Round(v, 6).ToString("0.######", CultureInfo.InvariantCulture);
		}
	}

	/// <summary>One event the setup reports to the host for logging (spec 44 section 9).</summary>
	internal sealed class _Av07Event
	{
		public string Key;
		public int Side;
		public string Detail;
		public _Av07Event(string key, int side, string detail) { Key = key; Side = side; Detail = detail; }
	}

	/// <summary>The AV-07 day state (spec 44 sections 3 and 4): the slot pools, the RTH and 24-hour 5-minute bars built from closed Data1 bars, the live anchor
	/// and its AVWAP, the cross, the HL / LH and the one daily attempt. The host runs the gates, the arm and the pending-stop lifecycle.</summary>
	internal sealed class _Av07Setup
	{
		private struct M1 { public double H, L, C, V; public bool Rth; }

		// Slot pools (multi-session; cleared only by ResetRun).
		private readonly Dictionary<int, List<double>> m_pools = new Dictionary<int, List<double>>();
		private readonly Dictionary<int, double> m_sessSlots = new Dictionary<int, double>();
		private bool m_sessHalf;
		public int SessionsCommitted { get; private set; }

		// Day.
		public DateTime Day { get; private set; }
		public bool AttemptUsed { get; set; }

		// Forming buckets.
		private int m_bucket = int.MinValue;
		private bool m_bAny, m_bBlackout, m_bOpen = true;
		private double m_bH, m_bL, m_bC, m_bV;
		private readonly List<M1> m_bBars = new List<M1>();
		private int m_gBucket = int.MinValue;
		private bool m_gAny, m_gOpen = true;
		private double m_gH, m_gL, m_gC;

		// 24-hour 5-minute bars, newest first.
		private readonly List<DateTime> m_t24 = new List<DateTime>();
		private readonly List<double> m_h24 = new List<double>(), m_l24 = new List<double>(), m_c24 = new List<double>();

		// Session RTH 5-minute extremes before the current bar, and the previous complete RTH 5-minute bar.
		public int RthBars { get; private set; }
		public double Hi5 { get; private set; }
		public double Lo5 { get; private set; }
		private double m_prevHigh = double.NaN, m_prevLow = double.NaN;
		private bool m_prevAny;

		// The last completed RTH 5-minute bar (for the host).
		public bool FiveDone { get; private set; }
		public double FHigh, FLow, FClose, FVol;
		public int FEndMinute;
		public TimeSpan FCloseEt;

		// Anchor.
		public int Side { get; private set; }
		public bool Anchored { get { return Side != 0; } }
		public double ClimaxHigh { get; private set; }
		public double ClimaxLow { get; private set; }
		public int AnchorEndMinute { get; private set; }
		private double m_spv, m_sv;
		private bool m_anchorBar;   // the anchor was set on this Data1 bar (its bucket bars are already in the AVWAP)
		public double Avwap { get { return m_sv > 0 ? m_spv / m_sv : double.NaN; } }

		// Cross and HL.
		public bool Crossed { get; private set; }
		public bool HlFound { get; private set; }
		public double HlHigh { get; private set; }
		public double HlLow { get; private set; }
		public bool HlBefore0945 { get; private set; }

		public readonly List<_Av07Event> Events = new List<_Av07Event>();

		public _Av07Setup() { ResetRun(); }

		public void ResetRun()
		{
			m_pools.Clear(); SessionsCommitted = 0;
			Day = DateTime.MinValue;
			ResetDay();
			m_t24.Clear(); m_h24.Clear(); m_l24.Clear(); m_c24.Clear();
			m_gBucket = int.MinValue; m_gAny = false;
		}

		private void ResetDay()
		{
			m_sessSlots.Clear(); m_sessHalf = false;
			AttemptUsed = false;
			RthBars = 0; Hi5 = double.NegativeInfinity; Lo5 = double.PositiveInfinity;
			m_prevAny = false; m_prevHigh = m_prevLow = double.NaN;
			m_bucket = int.MinValue; m_bAny = false; m_bBars.Clear();
			FiveDone = false;
			ClearAnchor();
		}

		public void ClearAnchor()
		{
			Side = 0; ClimaxHigh = ClimaxLow = double.NaN; AnchorEndMinute = -1;
			m_spv = m_sv = 0;
			Crossed = false; ClearHl();
		}

		public void ClearHl() { HlFound = false; HlHigh = HlLow = double.NaN; HlBefore0945 = false; }

		/// <summary>Section 4 step 1: a new trading day commits the finished session's slot volumes (full sessions only) and clears the day state. Returns true when the day changed.</summary>
		public bool BeginDay(DateTime day, bool halfDay)
		{
			if (day == Day) return false;
			if (Day != DateTime.MinValue) Commit();
			Day = day;
			ResetDay();
			m_sessHalf = halfDay;
			return true;
		}

		private void Commit()
		{
			if (m_sessHalf || m_sessSlots.Count == 0) return;
			SessionsCommitted++;
			foreach (var kv in m_sessSlots)
			{
				List<double> p;
				if (!m_pools.TryGetValue(kv.Key, out p)) { p = new List<double>(); m_pools[kv.Key] = p; }
				p.Add(kv.Value);
				while (p.Count > _Av07Rules.ClimaxSessions) p.RemoveAt(0);
			}
		}

		public int PoolCount(int slot) { List<double> p; return m_pools.TryGetValue(slot, out p) ? p.Count : 0; }
		public IList<double> Pool(int slot) { List<double> p; return m_pools.TryGetValue(slot, out p) ? p : new List<double>(); }

		public double Atr5 { get { return _Av07Rules.MeanTrueRange(m_t24, m_h24, m_l24, m_c24, _Av07Rules.AtrLength); } }

		/// <summary>Section 4 intra-bar step (3): one closed Data1 bar. Builds the buckets, updates the AVWAP and records the blackout flag of the forming bucket.
		/// complete: the bar is a full bar of its resolution (a bar cut short ends its bucket early). Returns nothing; FiveDone says whether an RTH 5-minute bar completed.</summary>
		public void OnBar(DateTime et, double open, double high, double low, double close, double volume, bool rthValue, bool blackout, int rthStartMinute, int valueEndMinute, bool fullBar)
		{
			Events.Clear();
			FiveDone = false;
			int minute = (int)et.TimeOfDay.TotalMinutes;
			int bucket = _Av07Rules.BucketEndMinute(minute);
			bool ends = minute == bucket && fullBar;

			// 24-hour buckets (ATR5).
			if (m_gAny && bucket != m_gBucket) m_gAny = false;   // the previous bucket never saw its end bar: not a bar
			if (!m_gAny) { m_gBucket = bucket; m_gH = high; m_gL = low; m_gAny = true; m_gOpen = fullBar; }
			else { m_gH = Math.Max(m_gH, high); m_gL = Math.Min(m_gL, low); }
			m_gC = close;
			if (ends && m_gAny && m_gBucket == bucket)
			{
				if (m_gOpen)
				{
					m_t24.Insert(0, et.Date.AddMinutes(bucket)); m_h24.Insert(0, m_gH); m_l24.Insert(0, m_gL); m_c24.Insert(0, m_gC);
					if (m_t24.Count > 64) { m_t24.RemoveAt(64); m_h24.RemoveAt(64); m_l24.RemoveAt(64); m_c24.RemoveAt(64); }
				}
				m_gAny = false;
			}

			// AVWAP of a live anchor: this Data1 bar, when it is an RTH value bar (the anchor bar's bucket is added when the anchor is set).
			if (Anchored && !m_anchorBar && rthValue) AddAvwap(high, low, close, volume);
			if (Anchored && minute > valueEndMinute) ClearAnchor();   // the anchor ends at the session's RTH value end

			// RTH buckets.
			if (m_bAny && bucket != m_bucket) { m_bAny = false; m_bBars.Clear(); }
			if (!m_bAny) { m_bucket = bucket; m_bH = high; m_bL = low; m_bV = 0; m_bAny = true; m_bBlackout = false; m_bOpen = fullBar; }
			else { m_bH = Math.Max(m_bH, high); m_bL = Math.Min(m_bL, low); }
			m_bC = close; m_bV += double.IsNaN(volume) ? 0 : volume;
			if (blackout) m_bBlackout = true;
			M1 b; b.H = high; b.L = low; b.C = close; b.V = volume; b.Rth = rthValue;
			m_bBars.Add(b);
			if (ends && m_bAny && m_bucket == bucket)
			{
				if (m_bOpen && _Av07Rules.RthFiveBar(bucket, rthStartMinute, valueEndMinute))
				{
					FiveDone = true; FHigh = m_bH; FLow = m_bL; FClose = m_bC; FVol = m_bV; FEndMinute = bucket; FCloseEt = TimeSpan.FromMinutes(bucket % 1440);
				}
				m_bAny = false;
			}
		}

		private void AddAvwap(double high, double low, double close, double volume)
		{
			if (double.IsNaN(volume) || !(volume > 0)) return;   // v = 0 adds nothing
			m_spv += _Av07Rules.Typical(high, low, close) * volume;
			m_sv += volume;
		}

		/// <summary>Section 4 steps 2-6 on the completed RTH 5-minute bar (FiveDone). busy: a stop is armed or a position is open. delta computed by the host.</summary>
		private double RecordFive()
		{
			int slot = _Av07Rules.SlotKey(FEndMinute);
			m_sessSlots[slot] = FVol;
			return _Av07Rules.Z(FVol, Pool(slot));
		}

		private void FinishFive()
		{
			if (RthBars == 0) { Hi5 = FHigh; Lo5 = FLow; }
			else { Hi5 = Math.Max(Hi5, FHigh); Lo5 = Math.Min(Lo5, FLow); }
			RthBars++;
			m_prevHigh = FHigh; m_prevLow = FLow; m_prevAny = true;
			m_bBars.Clear();
			m_anchorBar = false;
		}

		/// <summary>While a stop is pending or a position is open: record the slot volume and the extremes, log a climax as climax-ignored, and leave the anchor alone.</summary>
		public void ObserveFive(double climaxZ)
		{
			if (!FiveDone) return;
			double z = RecordFive();
			bool first = RthBars == 0;
			bool ext = !first && (FLow < Lo5 || FHigh > Hi5);
			if (ext && _Av07Rules.ClimaxZ(z, climaxZ)) Events.Add(new _Av07Event("climax-ignored", FLow < Lo5 ? +1 : -1, "a climax while a stop is armed or a position is open"));
			FinishFive();
		}

		public void EvaluateFive(double climaxZ, double deltaLong, double deltaShort, double tick)
		{
			if (!FiveDone) return;
			int slot = _Av07Rules.SlotKey(FEndMinute);
			double z = RecordFive();
			bool warm = PoolCount(slot) >= _Av07Rules.ClimaxMinSessions;
			bool first = RthBars == 0;
			bool newLow = !first && FLow < Lo5;
			bool newHigh = !first && FHigh > Hi5;
			bool climax = false;
			int cside = 0;
			if (!warm)
			{
				if (!first && (newLow || newHigh)) Events.Add(new _Av07Event("warmup", 0, "slot " + slot + " has " + PoolCount(slot) + " pool values"));
			}
			else if (_Av07Rules.ClimaxZ(z, climaxZ) && (newLow || newHigh))
			{
				if (newLow && newHigh) Events.Add(new _Av07Event("ambiguous-climax", 0, "the 5-minute bar makes both a new session high and a new session low"));
				else if (m_bBlackout) Events.Add(new _Av07Event("news-climax", newLow ? +1 : -1, "the climax bucket overlaps a tier-1 blackout"));
				else { climax = true; cside = newLow ? +1 : -1; }
			}

			if (climax)
			{
				{
					Side = cside; ClimaxHigh = FHigh; ClimaxLow = FLow; AnchorEndMinute = FEndMinute;
					m_spv = m_sv = 0; Crossed = false; ClearHl();
					for (int i = 0; i < m_bBars.Count; i++) if (m_bBars[i].Rth) AddAvwap(m_bBars[i].H, m_bBars[i].L, m_bBars[i].C, m_bBars[i].V);
					m_anchorBar = true;
					Events.Add(new _Av07Event("climax", cside, "vol(" + _Av07Rules.Num(FVol) + ") z(" + _Av07Rules.Num(z) + ") pool(" + PoolCount(slot) + ") extreme(" + _Av07Rules.Num(cside > 0 ? FLow : FHigh) + ")"));
				}
			}
			else if (Anchored)
			{
				Signal(deltaLong, deltaShort, tick);
			}

			FinishFive();
		}

		private void Signal(double deltaLong, double deltaShort, double tick)
		{
			int side = Side;
			double av = Avwap;
			if (!Crossed)
			{
				double d = side > 0 ? deltaLong : deltaShort;
				if (double.IsNaN(d)) { Events.Add(new _Av07Event("warmup", side, "ATR5 is not warm (14 closed 24-hour 5-minute true ranges needed)")); return; }
				if (_Av07Rules.Cross(side, FClose, av, d))
				{
					Crossed = true;
					Events.Add(new _Av07Event("cross", side, "close(" + _Av07Rules.Num(FClose) + ") avwap(" + _Av07Rules.Num(av) + ") delta(" + _Av07Rules.Num(d) + ")"));
				}
				return;
			}
			if (_Av07Rules.BackThrough(side, FClose, av))
			{
				Crossed = false; ClearHl();
				Events.Add(new _Av07Event("back-through-avwap", side, "close(" + _Av07Rules.Num(FClose) + ") back through avwap(" + _Av07Rules.Num(av) + ")"));
				return;
			}
			if (HlFound)
			{
				if (_Av07Rules.PivotBroken(side, FHigh, FLow, HlHigh, HlLow))
				{
					ClearHl();
					Events.Add(new _Av07Event(side > 0 ? "hl-broken" : "lh-broken", side, "before the arm: the HL is discarded, a new HL may form"));
				}
				return;
			}
			if (m_prevAny && _Av07Rules.Pivot(side, FHigh, FLow, m_prevHigh, m_prevLow, av))
			{
				HlFound = true; HlHigh = FHigh; HlLow = FLow;
				HlBefore0945 = FCloseEt < _Av07Rules.ArmFrom;
				Events.Add(new _Av07Event("hl", side, "low(" + _Av07Rules.Num(FLow) + ") high(" + _Av07Rules.Num(FHigh) + ") trigger(" + _Av07Rules.Num(_Av07Rules.Trigger(side, FHigh, FLow, tick)) + ")"));
			}
		}

		/// <summary>Section 5 (b): while a stop is pending, a completed RTH 5-minute bar that breaks the HL or closes back through the AVWAP cancels it. Returns the reason or null.</summary>
		public string PendingCancelFive()
		{
			if (!FiveDone || !Anchored) return null;
			int side = Side;
			if (HlFound && _Av07Rules.PivotBroken(side, FHigh, FLow, HlHigh, HlLow)) return side > 0 ? "hl-broken" : "lh-broken";
			if (Crossed && _Av07Rules.BackThrough(side, FClose, Avwap)) return "back-through-avwap";
			return null;
		}
	}
}

#if !AV07_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _AV_07_ClimaxVolumeBar : _VolumeProfileFuturesBase
	{
		// Spec 44 section 8.1: typed nested enum.
		public enum ESide { Both, LongOnly, ShortOnly }          // default Both

		private const string ID = "AV-07";
		private const string RulesVersion = "spec44-rev1.2";

		[Input] public ESide Side { get; set; }
		[Input] public double ClimaxZ { get; set; }
		[Input] public int DeltaMinTicksLong { get; set; }
		[Input] public int DeltaMinTicksShort { get; set; }
		[Input] public double DeltaAtrLong { get; set; }
		[Input] public double DeltaAtrShort { get; set; }
		[Input] public double TargetRLong { get; set; }
		[Input] public double TargetRShort { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		public _AV_07_ClimaxVolumeBar(object _ctx) : base(_ctx)
		{
			Side = ESide.Both; ClimaxZ = 3.0;
			DeltaMinTicksLong = 2; DeltaMinTicksShort = 2;
			DeltaAtrLong = 0.10; DeltaAtrShort = 0.10;
			TargetRLong = 1.5; TargetRShort = 1.5;
			NewsExitMinutes = 0; NoEntryMinutesBeforeFlat = 25;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "AV"; } }

		private IOrderPriced m_le, m_se;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_cfgLogged, m_floorResolved;
		private int m_floorTicks;
		private readonly _Av07Setup m_st = new _Av07Setup();

		// Pending stop entry (spec 44 section 5).
		private bool m_armed, m_paused;
		private int m_restQty, m_pSide;
		private double m_pTrigger = double.NaN, m_pStructural = double.NaN, m_pWidened = double.NaN, m_pTarget = double.NaN;

		// Trade state.
		private bool m_inTrade;
		private int m_side, m_tradeQty;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR;

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			GxOrderPrefix = "AV07"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650)
			m_le = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "AV07LE", EOrderAction.Buy));
			m_se = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "AV07SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _Av07Rules.InputProblems(ClimaxZ, DeltaMinTicksLong, DeltaMinTicksShort, DeltaAtrLong, DeltaAtrShort, TargetRLong, TargetRShort, NewsExitMinutes, NoEntryMinutesBeforeFlat);
			if (bad.Count > 0)
			{
				trace(ETraceLevel.Error, ID + " Error: invalid inputs: " + string.Join("; ", bad.ToArray()));
				throw new ArgumentException("_AV_07_ClimaxVolumeBar: invalid inputs: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false;
			m_st.ResetRun();
			clearPending();
			resetTrade();
		}

		private void clearPending()
		{
			m_armed = false; m_paused = false; m_restQty = 0; m_pSide = 0;
			m_pTrigger = m_pStructural = m_pWidened = m_pTarget = double.NaN;
		}

		private void resetTrade()
		{
			m_inTrade = false; m_side = 0; m_tradeQty = 0;
			m_fill = 0; m_mfe = 0; m_mae = 0; m_oneR = 0;
		}

		private void ensureFloor()
		{
			if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }
		}

		// Coder 2026-11-22 (Analyst native retest of #152: entries filled after the flat-by cutoff): no entry order is sent on or after
		// the cutoff bar (session end minus 5 minutes, early-close aware) until 18:00 ET; an order sent on that bar would fill after the cutoff.
		// Coder 2026-11-22 (owner 22:50 CT): catalogue 2.1 "no new entries after 15:30" as the NoEntryMinutesBeforeFlat input (default 25; 0 = off).
		private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }   // #146 date-aware cutoff

		/// <summary>Spec 44 section 4 intra-bar order: (00) roll reset on every closed Data1 bar; (0) day reset before exitBar; (1) GxMinutesToNews, exitBar;
		/// (2) pending-stop lifecycle after exitBar with the same-bar fill-and-exit check; (3) AVWAP update and new completed 5-minute bars; (4) climax, cross, HL, arm.</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();
			DateTime day = tradingDayKey(Bars.Time[0]);
			int pos = StrategyInfo.MarketPosition;

			// (00) roll reset, before any early return
			if (rollResetOn(1))
			{
				if (m_armed && pos == 0 && GxArmed) exitDisarm();
				bool had = m_armed || m_st.Anchored;
				clearPending();
				m_st.ClearAnchor();
				if (had) logSkip("roll-window", "rollResetOn(1): pending stop cancelled, anchor, AVWAP, cross and HL cleared");
			}

			// (0) day reset
			if (day != m_st.Day)
			{
				if (m_armed && pos == 0 && GxArmed) exitDisarm();
				clearPending();
				m_st.BeginDay(day, todHalfDay(day));
			}

			if (pos != 0 && !m_inTrade) onFill(pos);
			if (pos != 0) track();
			else if (GxInvalidate) GxInvalidate = false;

			// (1)
			GxMinutesToNews = minutesToNews();
			exitBar();
			if (pos != 0)
			{
				afterExitBar();
				buildBars();   // slot volumes, extremes and ATR5 keep building while in a position
				if (m_st.FiveDone) { m_st.ObserveFive(ClimaxZ); logEvents(); }
				return;
			}
			if (m_inTrade) onFlat();

			// (2) same-bar fill and exit: while flat, m_armed && !GxArmed = the resting stop filled and GX closed the trade on the same bar.
			if (m_armed && !GxArmed)
			{
				buildBars();
				if (m_st.FiveDone) m_st.ObserveFive(ClimaxZ);
				clearPending();
				m_st.ClearAnchor();
				m_st.AttemptUsed = true;
				return;   // completed trade: never resend or re-arm
			}

			DateTime et = ToEastern(Bars.Time[0]);
			TimeSpan closeEt = et.TimeOfDay;
			bool rth = IsRthValueBarEt(et);

			// (3) built bars and AVWAP
			buildBars();

			// (2 continued) pending-stop lifecycle, after the new 5-minute bar is known so a 5-minute cancel is not resent first
			if (m_armed)
			{
				string cancel = m_st.FiveDone ? m_st.PendingCancelFive() : null;
				if (m_st.FiveDone) { m_st.ObserveFive(ClimaxZ); logEvents(); }
				pendingBar(day, rth, closeEt, cancel);
				return;
			}

			// (4)
			if (m_st.FiveDone)
			{
				double tick = orderTick(), atr = m_st.Atr5;
				double dL = _Av07Rules.Delta(DeltaMinTicksLong, tick, DeltaAtrLong, atr);
				double dS = _Av07Rules.Delta(DeltaMinTicksShort, tick, DeltaAtrShort, atr);
				m_st.EvaluateFive(ClimaxZ, dL, dS, tick);
				logEvents();
			}
			tryArm(day, closeEt);
		}

		private void buildBars()
		{
			DateTime et = ToEastern(Bars.Time[0]);
			bool rth = IsRthValueBarEt(et);
			int valueEnd = (int)RthValueEndEt(GlobexDate(Bars.Time[0])).TotalMinutes;
			m_st.OnBar(et, Bars.Open[0], Bars.High[0], Bars.Low[0], Bars.Close[0], Bars.Volume[0], rth, EventBlackout, (int)DefaultRthStart.TotalMinutes, valueEnd, true);
		}

		private void logEvents()
		{
			foreach (_Av07Event e in m_st.Events)
			{
				string t = _Av07Rules.Clock(m_st.FCloseEt);
				if (e.Key == "climax")
				{
					if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, ID + " CLIMAX side(" + e.Side + ") time(" + t + ") " + e.Detail);
					if (m_st.AttemptUsed) logSkip("attempt-used", "side(" + e.Side + ") newer climax at " + t + " ET replaces the anchor after the day's attempt: it cannot arm");
				}
				else if (e.Key == "cross")
				{
					if (journalOn()) trace(ETraceLevel.Journal, ID + " CROSS side(" + e.Side + ") time(" + t + ") " + e.Detail);
					if (m_st.AttemptUsed) logSkip("attempt-used", "side(" + e.Side + ") cross at " + t + " ET after the day's attempt: no arm");
				}
				else if (e.Key == "hl")
				{
					if (journalOn()) trace(ETraceLevel.Journal, ID + " HL time(" + t + ") " + e.Detail);
				}
				else if (e.Key == "climax-ignored")
				{
					if (traceOn(ETraceLevel.Verbose)) trace(ETraceLevel.Verbose, ID + " climax-ignored side(" + e.Side + ") time(" + t + "): " + e.Detail);
				}
				else if (e.Key == "hl-broken" || e.Key == "lh-broken")
				{
					if (traceOn(ETraceLevel.Verbose)) trace(ETraceLevel.Verbose, ID + " " + e.Key + " side(" + e.Side + ") time(" + t + "): " + e.Detail);
				}
				else logSkip(e.Key, "side(" + e.Side + ") time(" + t + ") " + e.Detail);
			}
		}

		private bool sideOff(int side) { return Side == ESide.LongOnly && side < 0 || Side == ESide.ShortOnly && side > 0; }
		private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }

		/// <summary>Section 4 steps 6-8: an HL (LH) that is found and not yet armed. Kept blocks (before-0945, roll-window, blackout, news, cut-off, position) leave it
		/// live; attempt-using skips consume the day's attempt and drop the HL.</summary>
		private void tryArm(DateTime day, TimeSpan closeEt)
		{
			if (!m_st.Anchored || !m_st.Crossed || !m_st.HlFound) return;
			int side = m_st.Side;
			double tick = orderTick();
			double trigger = roundPx(EPriceRole.StopEntry, side > 0, _Av07Rules.Trigger(side, m_st.HlHigh, m_st.HlLow, tick));   // GX spec rev 1.4 §4.14.4 step 1: the stop entry the harder way
			if (m_st.AttemptUsed) { m_st.ClearHl(); logSkip("attempt-used", "side(" + side + ") HL trigger(" + _Av07Rules.Num(trigger) + ") after the day's attempt: no arm"); return; }
			if (closeEt < _Av07Rules.ArmFrom || !IsRthValueBarEt(ToEastern(Bars.Time[0])))
			{
				if (m_st.HlBefore0945 && closeEt < _Av07Rules.ArmFrom) logSkip("before-0945", "side(" + side + ") HL completed before 09:45 ET: stays live and arms on the first closed Data1 bar at or after 09:45 if still valid");
				return;
			}
			if (StrategyInfo.MarketPosition != 0) { logSkip("position-open", "side(" + side + ") a position is open: no arm, attempt kept"); return; }
			if (rollDay(day)) { logSkip("roll-window", "side(" + side + ") roll-window day: no arm, attempt kept"); return; }
			if (EventBlackout) { logSkip("event-blackout", "side(" + side + ") tier-1 blackout at the arm: attempt kept"); return; }
			if (newsWindow()) { logSkip("news", "side(" + side + ") NewsExitMinutes window at the arm: attempt kept"); return; }
			if (!entryOpen()) { logSkip("entry-cutoff", "side(" + side + ") entry cut-off at the arm: attempt kept"); return; }
			if (sideOff(side)) { m_st.AttemptUsed = true; m_st.ClearHl(); logSkip("side-off", "side(" + side + ") blocked by Side(" + Side + "): attempt used"); return; }
			if (_Av07Rules.TriggerPassed(side, Bars.Close[0], trigger)) { m_st.AttemptUsed = true; m_st.ClearHl(); logSkip("trigger-passed", "side(" + side + ") close(" + _Av07Rules.Num(Bars.Close[0]) + ") already through trigger(" + _Av07Rules.Num(trigger) + "): attempt used"); return; }

			ensureFloor();
			double structural = roundPx(EPriceRole.Stop, side > 0, _Av07Rules.Stop(side, m_st.ClimaxHigh, m_st.ClimaxLow, tick));   // GX spec rev 1.4 §4.14.4 step 2: the structural stop away from the entry
			double widened = roundPx(EPriceRole.Stop, side > 0, _Av07Rules.Widen(side, trigger, structural, m_floorTicks * tick));   // GX spec rev 1.4 §4.14.4 step 3: the widened stop re-rounded
			if (!_Av07Rules.StopBeyond(side, trigger, structural, tick) || !_Av07Rules.StopBeyond(side, trigger, widened, tick)) { m_st.AttemptUsed = true; m_st.ClearHl(); logSkip("stop-beyond-entry", "side(" + side + ") structural(" + _Av07Rules.Num(structural) + ") or widened stop(" + _Av07Rules.Num(widened) + ") not at least 1 tick beyond trigger(" + _Av07Rules.Num(trigger) + ")" + ((!(double.IsNaN(widened) || double.IsInfinity(widened)) && side * (trigger - widened) > 0) ? " risk$/ct(" + _Av07Rules.Num(Math.Abs(trigger - widened) * bpv()) + ")" : (!(double.IsNaN(structural) || double.IsInfinity(structural)) && side * (trigger - structural) > 0) ? " risk$/ct(" + _Av07Rules.Num(Math.Abs(trigger - structural) * bpv()) + ")" : (double.IsNaN(widened) || double.IsInfinity(widened)) && (double.IsNaN(structural) || double.IsInfinity(structural)) ? " risk$/ct(n/a: no stop)" : " risk$/ct(n/a: stop on the wrong side of the entry)") + ": attempt used"); return; }
			double target = roundPx(EPriceRole.Target, side > 0, _Av07Rules.Target(side, trigger, widened, side > 0 ? TargetRLong : TargetRShort));   // GX spec rev 1.4 §4.14.4 step 5: the target away from the entry
			if (!_Av07Rules.TargetOk(side, target, trigger)) { m_st.AttemptUsed = true; m_st.ClearHl(); logSkip("no-target", "side(" + side + ") target(" + _Av07Rules.Num(target) + ") not beyond trigger(" + _Av07Rules.Num(trigger) + "): attempt used"); return; }
			int q = proposeSize(side, trigger, structural, widened);
			m_st.AttemptUsed = true;   // the attempt is used when the stop is first armed (or by size-0 here)
			if (q < 1) { m_st.ClearHl(); logSkip("size-0", "side(" + side + ") trigger(" + _Av07Rules.Num(trigger) + ") widenedStop(" + _Av07Rules.Num(widened) + ") risk$/ct(" + _Av07Rules.Num(Math.Abs(trigger - widened) * bpv()) + ") sizer q 0 (see the SIZE line for the binding cap): attempt used"); return; }
			m_pSide = side; m_pTrigger = trigger; m_pStructural = structural; m_pWidened = widened; m_pTarget = target; m_restQty = 0; m_paused = false;
			if (!sendStop(q)) return;
			if (traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, ID + " ARM side(" + side + ") trigger(" + _Av07Rules.Num(trigger) + ") stop(" + _Av07Rules.Num(m_pWidened) + ") target(" + _Av07Rules.Num(target)
					+ ") R(" + _Av07Rules.Num(Math.Abs(trigger - m_pWidened)) + ") q(" + q + ")");
		}

		/// <summary>Section 5 pending-stop lifecycle on a closed Data1 bar while flat and armed.</summary>
		private void pendingBar(DateTime day, bool rth, TimeSpan closeEt, string why)
		{
			int side = m_pSide;
			if (why != null) { cancelPending(why, "side(" + side + ") " + why + " on the 5-minute bar " + _Av07Rules.Clock(m_st.FCloseEt) + " ET: pending stop cancelled, attempt used"); return; }
			if (rollDay(day)) { cancelPending("roll-window", "side(" + side + ") roll-window day: pending stop cancelled, attempt used"); return; }
			if (!entryOpen()) { cancelPending("entry-expired", "side(" + side + ") pending stop cancelled at the entry cut-off (" + _Av07Rules.Clock(closeEt) + " ET), attempt used"); return; }
			if (EventBlackout || newsWindow()) { m_paused = true; return; }   // paused: not resent
			if (!_Av07Rules.ResendBar(rth, closeEt)) return;                  // resent only on an RTH bar at or after 09:45 ET, never overnight
			if (m_paused)
			{
				m_paused = false;
				if (_Av07Rules.TriggerPassed(side, Bars.Close[0], m_pTrigger)) { cancelPending("trigger-passed", "side(" + side + ") close(" + _Av07Rules.Num(Bars.Close[0]) + ") already through trigger(" + _Av07Rules.Num(m_pTrigger) + ") on the first resend after a pause: cancelled, attempt used"); return; }
			}
			int q = proposeSize(side, m_pTrigger, m_pStructural, m_pWidened);
			if (q < 1) { cancelPending("size-0", "side(" + side + ") pending stop: sizer q 0 (see the SIZE line for the binding cap): cancelled, attempt used"); return; }
			sendStop(q);
		}

		/// <summary>exitPlan when the quantity changed or GX is not armed, then the stop Send through the entry cut-off.</summary>
		private bool sendStop(int q)
		{
			int side = m_pSide;
			string name = side > 0 ? "AV07LE" : "AV07SE";
			if (q != m_restQty || !GxArmed)
			{
				configureGx(m_pTrigger, m_pTarget);
				double gxStop = exitPlan(side > 0, m_pTrigger, m_pStructural, q, market(), name);
				if (double.IsNaN(gxStop)) { cancelPending("plan-rejected", "side(" + side + ") GX exitPlan rejected the plan"); return false; }
				m_pWidened = gxStop; m_restQty = q;
			}
			m_armed = true;
			if (side > 0) (entryOpen() ? m_le : null)?.Send(m_pTrigger, q);
			else (entryOpen() ? m_se : null)?.Send(m_pTrigger, q);
			return true;
		}

		/// <summary>Cancels the resting stop, disarms GX while flat and logs the reason. The attempt stays used.</summary>
		private void cancelPending(string key, string detail)
		{
			clearPending();
			m_st.ClearAnchor();
			if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
			logSkip(key, detail);
		}

		private void configureGx(double plannedEntry, double target)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = ETargetMode.SingleTarget; GxConfig.T1Value = 0;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = -1;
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
			mkt.EntryStop = m_pStructural; mkt.SignalLow = m_st.HlLow; mkt.SignalHigh = m_st.HlHigh;
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);
			return mkt;
		}

		private void onFill(int pos)
		{
			m_inTrade = true;
			m_side = pos > 0 ? +1 : -1;
			clearPending();
			m_st.AttemptUsed = true;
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
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Av07Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ")");
			resetTrade();
			m_st.ClearAnchor();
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

		private void logCfg()
		{
			m_cfgLogged = true;
			ensureFloor();
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " ClimaxZ(" + _Av07Rules.Num(ClimaxZ) + ") Side(" + Side + ") deltaTicks(" + DeltaMinTicksLong + "/" + DeltaMinTicksShort
				+ ") deltaAtr(" + _Av07Rules.Num(DeltaAtrLong) + "/" + _Av07Rules.Num(DeltaAtrShort) + ") targetR(" + _Av07Rules.Num(TargetRLong) + "/" + _Av07Rules.Num(TargetRShort)
				+ ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ") newsExitMin(" + NewsExitMinutes + ") cut-off(" + NoEntryMinutesBeforeFlat + " min) sizing(" + SizingMode + ") family(" + PortfolioFamily + ")");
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
