// ## 1. Identity
// Catalogue ID: PS-12
// ID mapping: PS-12 -> _PS_12_TrendClusterPullback.Strategy.CS (class _PS_12_TrendClusterPullback).
// Name: PS-12 trend-cluster pullback (first touch of an in-trend volume cluster)
// Header version: 2
// Rules version: specs/strategies/38-ps-12-trend-cluster-pullback.md Rev 1.2 (locked 2026-12-28). Full-spec rebuild in place of the 2026-11-15 sandbox port.
// Study class: _PS_12_TrendClusterPullback
// File: sandbox/_PS_12_TrendClusterPullback.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/38-ps-12-trend-cluster-pullback.md Rev 1.2 (catalogue PS-12 with merged DV-04; Keller B1 card 3.1; Dale VP trend cluster, Dale OF setup #1/#2; catalogue sections 2.1-2.3).
// Taken from the source: the 60-minute PRICEACTION trend filter, the closed RTH 30-minute cluster (largest total row volume >= ClusterMult x the median traded row volume, bar range <= PauseAtr x ATR14(30m)), 2 later RTH 30-minute closes beyond the cluster +/- DeltaTicks ticks without a touch, the Dale limit at the cluster on the first touch (sweep: a 5-minute HL / LH after the touch), the stop beyond the next composite LVN (cost-floored), the last confirmed 60-minute pivot as the target, flat by 15:55 ET, the short mirror.
// Research assumption: none beyond the locked spec. The port's Ps12Config, the bid/ask-only cluster test (HasBidAsk), the Data2 30-minute LastHigh target, the primary Data2 PRICEACTION engine, the long-only side, RestingEntry / sandboxBook() and the host exit orders are replaced by this rebuild; the file and class name are kept (spec 38 section 14 item 10).
//
// ## 3. Hypothesis
// Mechanism: a cluster formed during a pause in a trend is where the trend's participants added; the first revisit is defended by those participants, so trapped counter-trend traders give up.
// Link: specs/strategies/38-ps-12-trend-cluster-pullback.md section 1. Question: does the first touch of a validated in-trend 30-minute volume cluster beat a plain 50% retracement entry of the same swing, and does the confirmed 5-minute HL entry beat the blind limit (K-LM)? Kill: not better than a plain 50% retracement entry of the same swing. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: flat, no cluster tracked, 60-minute structure Up: a new closed RTH 30-minute Data2 bar (full 30 minutes, starting at or after the RTH start) whose ladder has rows, does not cross a roll, whose range is <= PauseAtrLong x ATR14(30m) (closed bars) and whose largest total row is >= ClusterMultLong x the median of its traded rows, with that row strictly below the bar's close, becomes the cluster. On later closed RTH 30-minute bars, closes strictly above cluster + DeltaTicksLong ticks are counted (a close not beyond resets the count); a Data1 trade at or below the cluster before validation clears it (touched-early). After ValidCloses (2) the cluster is valid: the stop and target are computed and the buy limit PS12LE is armed at the cluster (HL variant: no limit, wait for the touch).
// Entry: primary, the limit is re-sent on every closed Data1 bar while pending, only on an RTH bar with ET close at or after 09:45 ET, entryOpen() true, no EventBlackout and outside the NewsExitMinutes window; otherwise it pauses and resumes on the next such bar (never overnight). The first touch (Low <= cluster) consumes the cluster whether or not the limit filled. Variant HlConfirm: after the first touch, the first completed RTH 5-minute bar (built from Data1) whose low is strictly above the touch bar's low and whose close is above the cluster sends market PS12HLE; a lower low cancels (hl-lower-low); no HL by the touch session's entry cut-off expires (hl-expired).
// Management: none by the host. GX holds the stop, the single target and the flat-by exit; no break-even, no trail, no adds.
// Exit: GX stop PS12LS / PS12SS, target PS12LT / PS12ST at the frozen 60-minute swing, flat by 15:55 ET (PS12LX / PS12SX); a news exit when NewsExitMinutes > 0.
// The host sends no exit order of its own; exitPlan is called in the same CalcBar as the first entry Send and again on a resend whenever q changed or GX is not armed.
//
// ## 5. Timing
// Signal evaluated: closed bars only. CalcBar returns unless Bars.Status is EBarState.Close. Clusters and validity on closed 30-minute Data2 bars (HtfLadder / HtfClosedIndex), the trend on the 60-minute Data3 engine, touches, the 5-minute HL / LH and fills on Data1.
// Order sent: buy / sell limit PS12LE / PS12SE at the cluster; HL variant market next bar PS12HLE / PS12HSE on the HL / LH bar's close.
// Can fill: the next Data1 bar or a later bar while the limit rests. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: one attempt per trading day, both sides together. The attempt is used when an entry fills, or by a size-0 / no-target / stop-beyond-entry / side-off skip at the arm (HL variant: also at the HL send). A touch while paused, trend-lost, touched-early and roll clears do not use it; an event-blackout or news block pauses the limit without using it.
// Same session after a stop: no (the day's attempt is used).
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; @NQ, @CL and @GC as replication (MiniPC dxFeed has no 2024 one-minute @CL / @GC history). Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 30-minute. Data3 = 60-minute. Data4 = 1-day.
// Data1: @ES 1-minute, dxFeed continuous unadjusted, 24h Globex template (the ladders, touches, the 5-minute HL / LH built from closed Data1 bars, fills). Tests use data through 2024-12-31 only.
// Data2: @ES 30-minute, same symbol and template: the cluster bars, their ladders (BarLadders.htfStreams = { 2 }), the validity closes and ATR14(30m).
// Further series: Data3 = 60-minute. Data4 = 1-day (AdvDataStream). Data3 carries the 60-minute PRICEACTION engine (trend60: structure and the swing target); Data4 is the daily series for ThreeCap; the research chart sets AdvDataStream = 4 (the input default stays 0 = not set).
// Warmup: the 60-minute PRICEACTION engine warm; 15 closed Data2 bars for ATR14(30m); a completed 20-session composite for the LVN stop (otherwise the floor stop).
//
// ## 9. Entry and filters
// All of these must be true: the 60-minute structure Up (short: Down), a validated cluster, the entry window (RTH bar, ET close at or after 09:45 ET, entryOpen() true), not a roll-window day (IsRollWindow(day) || rollOn(1)), no EventBlackout, not inside the NewsExitMinutes window, the day's attempt unused, Side allows the side, a target strictly beyond the planned entry, a stop at least 1 tick beyond the planned entry, and a sizer q of at least 1.
// Skip when: warmup, touched-early, touch-unfilled, touch-while-paused, trigger-passed, trend-lost, hl-lower-low, lh-higher-high, hl-expired, touch-while-size-0, no-target, stop-beyond-entry, roll-window, news, event-blackout, side-off, size-0, attempt-used, position-open, entry-cutoff (rate-limited Info lines through logSkip).
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it (catalogue 2.1, early closes included). A paused limit resumes only on an RTH bar with ET close at or after 09:45 ET.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, plannedEntry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview section 7.8.1), or FixedContracts in the mechanics mode. Planned entry = cluster (HL variant: the HL / LH bar's close). Every entry order sends q; GX plans q lots.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a rate-limited size-0 line naming risk$ per contract, never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: PS12LE / PS12SE (limit at the cluster) and PS12HLE / PS12HSE (HL variant, market next bar), Contracts.UserSpecified with q in Send.
// Exit orders: GX only (prefix PS12): PS12LS / PS12SS stop, PS12LT / PS12ST target, PS12LX / PS12SX market exits (PS12LT1 / ST1 and PS12LF / SF are created by createGxOrders and unused with SingleTarget).
// Fill assumption: next bar for a market order. A limit rests until filled and needs a trade-through. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: exitBar on every closed Data1 bar (GxMinutesToNews = minutesToNews() first). No break-even, no trail, no partial, no adds. The cluster is cleared after the fill and again when the trade exits.
//
// ## 13. Exits
// Hard stop: long, the highest composite (CompositeSessions) LVN whose high is below the cluster: LVN low - 1 tick; no LVN below or a composite across a roll: cluster - floor ticks; widened to the cost floor from the cluster. Short: the lowest LVN whose low is above the cluster: LVN high + 1 tick, mirrored. GX EntryProvided.
// Target: the last confirmed 60-minute pivot high (short: pivot low), frozen at the arm. GX SingleTarget, FinalTargetUnit Points, FinalTargetValue = |target - planned entry|.
// Time exit: flat by 15:55 ET (GxConfig.SessionExit = FlatBy, FlatByHHMM = -1, early close RTH close - 5 min). No overnight hold. TimeStopBars / TimeStopMinutes / MaxHoldDays 0.
// Invalidation: none after the fill (GxInvalidate cleared whenever flat). Before the fill: trend-lost, roll-window, roll reset, trigger-passed on the first resend after a pause, the first touch.
//
// ## 14. Regimes
// Suitable: trending 60-minute sessions with pauses that build a volume cluster.
// Unsuitable: ranges, roll-window days, tier-1 news windows, ladders or composites across a roll splice.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "PS").
// Engines enabled: F-LADDER (BarLadders, htfStreams = { 2 }), M-PA (ExtraPriceAction trend60 on Data3; no primary PRICEACTION engine), F-COMP (DevelopingSource Own, OwnProfileWindow Rth, Composite(1, CompositeSessions), lvns, crossesRoll), F-SESS, M-EVENT (T1 -2/+10), M-INSTR (cost floor), embedded GX.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10 (no flatten). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; 30-minute ladders, closes, ranges and ATR14(30m) are read only from the closed Data2 bar (HtfClosedIndex); 5-minute HL / LH bars are completed Data1 aggregates.
// Repaint: Not applicable (closed bars only).
// Survivorship: Not applicable
// Rolls: rollResetOn(1) clears the cluster and any pending limit; no entry on a roll-window day (IsRollWindow(day) || rollOn(1)); a ladder with crossesRoll is not a cluster; a composite with crossesRoll gives the floor stop.
// Data quality: the cluster uses total row volume, so it works with Build Volume On = Trade Volume or Tick Count. A 30-minute bar cut short by an early close is not a cluster or validity bar.
// Other: RTH bars are tested by their ET close time, never IsRth(). entryOpen() is true again from 18:00 ET, so resends also require an RTH bar with ET close at or after 09:45 ET.
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core is fixed; the registered sweep is ClusterMultLong {Two, Three} x EntryMode {Limit, HlConfirm} (4 cells), per side. The sweep stays in the catalogue.
//
// Input: Side
// Purpose: direction filter (spec 38 section 4 step 9).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly skips a short arm and ShortOnly a long arm, each with a rate-limited side-off Info line; the skip uses the day's attempt.
// Interactions: one attempt per trading day is shared by both sides.
// Fixed or research-tuned: fixed
//
// Input: EntryMode
// Purpose: Dale limit at the cluster on the first touch, or the confirmed 5-minute HL / LH after the touch (spec 38 section 4 steps 5-6).
// Default: Limit
// Units: enum EEntryMode { Limit, HlConfirm }
// Range: Limit, HlConfirm
// Effect: Limit rests PS12LE / PS12SE at the cluster; HlConfirm sends no limit and enters market PS12HLE / PS12HSE on the HL / LH bar's close, planned entry = that close.
// Interactions: ClusterMultLong / ClusterMultShort (the registered sweep is the product of the two axes).
// Fixed or research-tuned: research-tuned (sweep axis Limit / HlConfirm)
//
// Input: ClusterMultLong / ClusterMultShort
// Purpose: the cluster row threshold (spec 38 section 4 step 3).
// Default: Two / Two
// Units: multiple of the bar's median traded row volume
// Range: Two, Three
// Effect: a closed RTH 30-minute bar is a cluster when its largest total row volume is at least this multiple of the median of its traded rows (total > 0; upper middle for an even count).
// Interactions: PauseAtrLong / PauseAtrShort (the bar must also be a pause).
// Fixed or research-tuned: research-tuned (sweep axis Two / Three)
//
// Input: PauseAtrLong / PauseAtrShort
// Purpose: the maximum bar range for a pause (spec 38 section 4 step 3).
// Default: 0.7 / 0.7
// Units: multiple of ATR14(30m) (simple mean of the 14 closed 30-minute true ranges)
// Range: greater than 0. An invalid value logs an Error and the run takes no trades.
// Effect: a 30-minute bar whose closed range is greater than this multiple of ATR14(30m) is not a cluster; equality is accepted.
// Interactions: ClusterMultLong / ClusterMultShort.
// Fixed or research-tuned: fixed
//
// Input: DeltaTicksLong / DeltaTicksShort
// Purpose: the distance beyond the cluster for validity closes (spec 38 section 4 step 4).
// Default: 2 / 2
// Units: ticks
// Range: 0 or more. An invalid value logs an Error and the run takes no trades.
// Effect: a later RTH 30-minute close counts only when strictly above cluster + DeltaTicksLong x tick (short: strictly below cluster - DeltaTicksShort x tick); a close not beyond resets the count.
// Interactions: ValidCloses.
// Fixed or research-tuned: fixed
//
// Input: ValidCloses
// Purpose: the number of validity closes (spec 38 section 4 step 4).
// Default: 2
// Units: 30-minute bars
// Range: 1 or more. An invalid value logs an Error and the run takes no trades.
// Effect: the cluster becomes valid when this many consecutive later RTH 30-minute closes are beyond the cluster +/- delta.
// Interactions: DeltaTicksLong / DeltaTicksShort.
// Fixed or research-tuned: fixed
//
// Input: CompositeSessions
// Purpose: the composite profile whose LVNs give the stop (spec 38 section 5).
// Default: 20
// Units: sessions
// Range: 1 or more. An invalid value logs an Error and the run takes no trades.
// Effect: Composite(1, CompositeSessions) is read at the arm; the stop is 1 tick beyond the next LVN beyond the cluster, or the floor stop when there is none or the composite crosses a roll.
// Interactions: the cost floor (optionalCostFloor).
// Fixed or research-tuned: fixed
//
// Input: NewsExitMinutes
// Purpose: pre-release exit and entry window (Prog 7.6).
// Default: 0 (off)
// Units: minutes
// Range: 0 to 120. An invalid value logs an Error and the run takes no trades.
// Effect: when > 0, a pending limit pauses (news) while 0 < minutes to the next tier-1 release < NewsExitMinutes + Data1 bar minutes, and GX exits NewsExitMinutes before the release.
// Interactions: the tier-1 EventBlackout (-2/+10 minutes).
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: no new entry in the last N minutes before the date-aware flat-by cutoff (catalogue 2.1: no new entries after 15:30; flat by 15:55).
// Default: 25 minutes (owner 2026-11-22 22:50 CT).
// Units: minutes
// Range: 0 or more. 0 disables the window (the flat-by cutoff itself still blocks). A negative value acts as 0.
// Effect: an entry order is not sent when its fill bar (the next bar) would end at or after the cutoff minus N minutes. An early close moves it (ES 13:10 ET flat: none from 12:45 ET). A pending limit pauses at the cut-off and resumes on the next RTH bar with ET close at or after 09:45 ET; an HL / LH setup expires there.
// Interactions: the flat-by cutoff (FlatBy, early-close aware).
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview section 7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset.
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1.
// Effect: sets the entry size. ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT); a 1-lot q with a scale exit follows SingleLotMode.
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-12-28. No result for this file has been read.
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
// Uncertainty: no run yet; the holdout still sealed.
// No automatic retune. No autonomous live trading. A later parameter change is a new set, written offline.
//
// ## 21. Log diagnostics
// journalArm name: PS12LE / PS12SE / PS12HLE / PS12HSE, when the entry is first sent.
// logSignal tag: PS-12
// Skip / flatten lines: PS-12 SKIP reason(...) lines at Info, rate-limited per reason per trading day; PS-12 CLUSTER, PS-12 VALID, PS-12 ARM and PS-12 EXIT at Journal.
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the skip lines). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together, also rename the internal _PS12Rules and _PS12Book.
// The pure rules (_PS12Rules) and the setup state machine (_PS12Book) compile off-MC under PS12_OFFMC for tests/Ps12Tests; the strategy class is behind #if !PS12_OFFMC.
// The worked example class was _Ex34TrendClusterPullback. No sandbox file derives from this class.
// IOG is disabled.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>PS-12 rules that do not touch MultiCharts (spec 38 sections 3, 4, 5, 5a, 7). tests/Ps12Tests compiles this file with PS12_OFFMC.</summary>
	internal static class _PS12Rules
	{
		public const int AtrLength = 14;
		public const int HlTouchTicks = 0;   // Rev 1.1 G2: the HL / LH variant touch tolerance is delta = 0 ticks (a constant, not an input)
		public static readonly TimeSpan EntryStart = new TimeSpan(9, 45, 0);
		public static readonly TimeSpan ThirtyMinutes = TimeSpan.FromMinutes(30);

		public static string Num(double v) { return double.IsNaN(v) ? "NaN" : v.ToString("0.00##", CultureInfo.InvariantCulture); }
		public static string Clock(TimeSpan t) { return t.ToString(@"hh\:mm", CultureInfo.InvariantCulture); }

		public static double ClusterMult(bool three) { return three ? 3.0 : 2.0; }

		/// <summary>Section 4 step 3 (Rev 1.1 G5): the median of the traded rows only (total > 0), sorted ascending; an even count takes the upper middle (index count / 2).</summary>
		public static double MedianTraded(double[] total)
		{
			if (total == null) return double.NaN;
			var t = new List<double>();
			for (int i = 0; i < total.Length; i++) if (total[i] > 0) t.Add(total[i]);
			if (t.Count == 0) return double.NaN;
			t.Sort();
			return t[t.Count / 2];
		}

		/// <summary>The row with the largest total (the first on a tie); -1 when there are no rows.</summary>
		public static int BestRow(double[] total)
		{
			if (total == null || total.Length == 0) return -1;
			int best = 0;
			for (int i = 1; i < total.Length; i++) if (total[i] > total[best]) best = i;
			return best;
		}

		/// <summary>One true range: max(high - low, |high - prevClose|, |low - prevClose|).</summary>
		public static double TrueRange(double high, double low, double prevClose)
		{
			return Math.Max(high - low, Math.Max(Math.Abs(high - prevClose), Math.Abs(low - prevClose)));
		}

		/// <summary>Section 2 (locked item 9): a 30-minute Data2 bar is an RTH cluster / validity bar when its ET close is an RTH value bar, it starts at or
		/// after the RTH start (close - 30 min >= RTH start) and it is a full 30 minutes (a bar cut short by an early close is not, section 7).</summary>
		public static bool RthThirtyBar(bool rthValueBar, TimeSpan closeEt, TimeSpan rthStart, TimeSpan span)
		{
			return rthValueBar && closeEt - ThirtyMinutes >= rthStart && span == ThirtyMinutes;
		}

		/// <summary>Section 4 step 3: the pause test, bar range <= PauseAtr x ATR14(30m) (equality accepted); ATR must be > 0.</summary>
		public static bool PauseOk(double range, double atr, double pauseAtr)
		{
			return atr > 0 && !double.IsNaN(range) && range <= pauseAtr * atr;
		}

		/// <summary>Section 4 step 3: the cluster row test, best total >= ClusterMult x median (equality accepted), median > 0.</summary>
		public static bool ClusterRowOk(double bestTotal, double median, double mult)
		{
			return median > 0 && bestTotal >= mult * median;
		}

		/// <summary>Section 4 step 3: the cluster is strictly below the bar's close (long) / strictly above it (short).</summary>
		public static bool ClusterSideOk(int side, double cluster, double barClose)
		{
			return side > 0 ? cluster < barClose : side < 0 && cluster > barClose;
		}

		/// <summary>Section 4 step 4: a later RTH 30-minute close strictly beyond cluster +/- delta ticks.</summary>
		public static bool ValidityClose(int side, double close, double cluster, double delta)
		{
			return side > 0 ? close > cluster + delta : side < 0 && close < cluster - delta;
		}

		/// <summary>A Data1 trade at or through the cluster: long Low <= cluster, short High >= cluster (the HL variant uses the same test, delta 0).</summary>
		public static bool Touched(int side, double high, double low, double cluster)
		{
			return side > 0 ? low <= cluster : side < 0 && high >= cluster;
		}

		/// <summary>Section 5: the first resend after a pause with the close at or through the cluster (long Close <= cluster, short Close >= cluster).</summary>
		public static bool TriggerPassed(int side, double close, double cluster)
		{
			return side > 0 ? close <= cluster : side < 0 && close >= cluster;
		}

		/// <summary>Section 5 stop: long, the highest composite LVN whose high is below the cluster, stop = its low - 1 tick; short, the lowest LVN whose low is
		/// above the cluster, stop = its high + 1 tick. No such LVN, or the composite crosses a roll: cluster -/+ floorTicks x tick.</summary>
		public static double StructuralStop(int side, double cluster, double tick, double[] lvnLow, double[] lvnHigh, bool hasComp, bool crossesRoll, int floorTicks)
		{
			double floorStop = cluster - side * Math.Max(0, floorTicks) * tick;
			if (!hasComp || crossesRoll || lvnLow == null || lvnHigh == null) return floorStop;
			double best = double.NaN;
			for (int i = 0; i < lvnLow.Length && i < lvnHigh.Length; i++)
			{
				if (side > 0 && lvnHigh[i] < cluster && (double.IsNaN(best) || lvnLow[i] > best)) best = lvnLow[i];
				if (side < 0 && lvnLow[i] > cluster && (double.IsNaN(best) || lvnHigh[i] < best)) best = lvnHigh[i];
			}
			if (double.IsNaN(best)) return floorStop;
			return best - side * tick;
		}

		/// <summary>Section 5: widened to floorDist from the cluster when shorter.</summary>
		public static double Widen(int side, double cluster, double stop, double floorDist)
		{
			double lim = cluster - side * Math.Max(0, floorDist);
			return side > 0 ? Math.Min(stop, lim) : Math.Max(stop, lim);
		}

		/// <summary>The stop is at least 1 tick beyond the planned entry.</summary>
		public static bool StopBeyondEntry(int side, double stop, double plannedEntry, double tick)
		{
			double tol = 1e-6 * tick;   // GX spec rev 1.4 §4.14.4 item 4: tick-relative, exact on grid prices for any tick size
			return side > 0 ? stop <= plannedEntry - tick + tol : side < 0 && stop >= plannedEntry + tick - tol;
		}

		/// <summary>The target is strictly beyond the planned entry (no target = NaN).</summary>
		public static bool TargetOk(int side, double target, double plannedEntry)
		{
			if (double.IsNaN(target)) return false;
			return side > 0 ? target > plannedEntry : side < 0 && target < plannedEntry;
		}

		/// <summary>Rev 1.1 G1: a limit is sent / resumed only on an RTH bar with ET close at or after 09:45 ET and entryOpen() true.</summary>
		public static bool SendWindow(bool rthValueBar, TimeSpan closeEt, bool entryOpen)
		{
			return rthValueBar && closeEt >= EntryStart && entryOpen;
		}

		/// <summary>Section 4 step 6: the HL (short: LH) is a completed RTH 5-minute bar whose low is strictly above the touch bar's low (short: high strictly
		/// below the touch bar's high) and whose close is beyond the cluster.</summary>
		public static bool HlConfirm(int side, double fiveHigh, double fiveLow, double fiveClose, double touchHigh, double touchLow, double cluster)
		{
			if (side > 0) return fiveLow > touchLow && fiveClose > cluster;
			return side < 0 && fiveHigh < touchHigh && fiveClose < cluster;
		}

		/// <summary>Section 4 step 6 (d): a completed RTH 5-minute bar after the touch with a low strictly below the touch bar's low (short: high strictly above).</summary>
		public static bool HlBroken(int side, double fiveHigh, double fiveLow, double touchHigh, double touchLow)
		{
			return side > 0 ? fiveLow < touchLow : side < 0 && fiveHigh > touchHigh;
		}

		/// <summary>Input ranges (header section 17). Returns the problems, empty when valid.</summary>
		public static List<string> InputProblems(double pauseL, double pauseS, int deltaL, int deltaS, int validCloses, int compositeSessions, int newsExit, int noEntry)
		{
			var bad = new List<string>();
			if (!(pauseL > 0) || double.IsInfinity(pauseL)) bad.Add("PauseAtrLong " + Num(pauseL) + " must be > 0");
			if (!(pauseS > 0) || double.IsInfinity(pauseS)) bad.Add("PauseAtrShort " + Num(pauseS) + " must be > 0");
			if (deltaL < 0) bad.Add("DeltaTicksLong " + deltaL + " must be >= 0");
			if (deltaS < 0) bad.Add("DeltaTicksShort " + deltaS + " must be >= 0");
			if (validCloses < 1) bad.Add("ValidCloses " + validCloses + " must be >= 1");
			if (compositeSessions < 1) bad.Add("CompositeSessions " + compositeSessions + " must be >= 1");
			if (newsExit < 0 || newsExit > 120) bad.Add("NewsExitMinutes " + newsExit + " must be 0 to 120");
			if (noEntry < 0) bad.Add("NoEntryMinutesBeforeFlat " + noEntry + " must be >= 0");
			return bad;
		}
	}

	/// <summary>One closed Data1 bar as the PS-12 setup sees it.</summary>
	internal sealed class _PS12Bar
	{
		public DateTime Day;
		public TimeSpan CloseEt;
		public double High, Low, Close;
		public bool Rth;            // Data1 RTH value bar
		public bool EntryOpen;      // entryOpen()
		public bool Blackout;       // EventBlackout
		public bool News;           // newsWindow()
		public bool RollWindow;     // IsRollWindow(day) || rollOn(1)
		public int Trend;           // +1 60m Up, -1 60m Down, 0 otherwise
		public bool TrendWarm;
		public bool New30;          // a new closed 30-minute Data2 bar on this Data1 bar
		public bool Rth30;          // that bar is an RTH cluster / validity bar
		public bool LadderOk;       // ladder present, HasRows, not crossesRoll
		public double[] Total;      // ladder total per row
		public double[] RowPrice;   // ladder row price
		public double Range30;      // lb.High - lb.Low
		public double Atr30;        // closed-bar ATR14(30m)
		public double Close30;      // closed Data2 close
		public bool FiveDone;       // a completed RTH 5-minute bar (built from Data1) closes on this bar
		public double FiveHigh, FiveLow, FiveClose;
	}

	/// <summary>What the strategy must do after one bar of the setup.</summary>
	[Flags]
	internal enum _PS12Act { None = 0, SendLimit = 1, SendMarket = 2, Plan = 4, Disarm = 8, Validated = 16 }

	/// <summary>The arm plan supplied by the host: structural stop, widened stop, target.</summary>
	internal delegate void _PS12PlanFn(int side, double cluster, out double structural, out double widened, out double target);

	/// <summary>PS-12 setup state machine (spec 38 sections 4, 5, 5a): cluster, validity, the pending-limit lifecycle with pause / resume, the HL / LH
	/// variant and attempts. The strategy feeds it bars and executes its actions; tests/Ps12Tests drives it directly.</summary>
	internal sealed class _PS12Book
	{
		public const int None = 0, Tracking = 1, Valid = 2, Pending = 3, WaitTouch = 4, HlWait = 5, InTrade = 6;

		public int State = None;
		public int Side;
		public double Cluster = double.NaN;
		public int Count;
		public double Structural = double.NaN, Stop = double.NaN, Target = double.NaN;   // frozen at the arm
		public bool Paused;          // the pending limit was not resting after the last pending bar
		public bool SizeZero;        // the last pending bar left the limit unsent because the recomputed q was 0
		public bool Working;         // the limit was sent on the previous bar (resting during this bar)
		public bool AttemptUsed;
		public bool LongAllowed = true, ShortAllowed = true;
		public bool HlMode;
		public int ValidCloses = 2;
		public double DeltaLong, DeltaShort;          // price distances
		public double MultLong = 2, MultShort = 2, PauseLong = 0.7, PauseShort = 0.7;
		public double Tick = 0.25, Bpv = 0;   // Bpv: BigPointValue, for risk$/ct on the skip lines
		public DateTime Day = DateTime.MinValue;
		public double TouchHigh = double.NaN, TouchLow = double.NaN;
		public DateTime TouchDay;
		public bool MarketSent;
		public void MarketUnfilled() { MarketSent = false; }
		public int Q;
		public int OrderSide;   // side of the HL / LH market order (Side is cleared with the cluster)
		public double PlannedEntry = double.NaN;

		public readonly List<string> Events = new List<string>();   // "key|detail"
		public _PS12Act Act;
		public bool ClusterFound;
		public double FoundRowVol, FoundMedian, FoundRange, FoundAtr;

		public void ResetRun()
		{
			ClearCluster(); AttemptUsed = false; Day = DateTime.MinValue; MarketSent = false; Events.Clear(); Act = _PS12Act.None;
		}

		public void ClearCluster()
		{
			State = None; Side = 0; Cluster = double.NaN; Count = 0; Structural = Stop = Target = double.NaN;
			Paused = false; Working = false; SizeZero = false; TouchHigh = TouchLow = double.NaN;
		}

		private void ev(string key, string detail) { Events.Add(key + "|" + detail); }
		private string px() { return "side(" + Side + ") cluster(" + _PS12Rules.Num(Cluster) + ")"; }
		private bool sideOff(int side) { return side > 0 ? !LongAllowed : !ShortAllowed; }
		private bool trendOk(_PS12Bar b) { return b.TrendWarm && b.Trend == Side; }

		/// <summary>Step (0): day reset (the attempt flag only; a paused limit is kept) and the roll clear.</summary>
		public void Begin(DateTime day, bool rollReset)
		{
			Events.Clear(); Act = _PS12Act.None; ClusterFound = false;
			if (day != Day) { Day = day; AttemptUsed = false; }
			if (rollReset && State != None && State != InTrade)
			{
				if (State == Pending || State == Valid) Act |= _PS12Act.Disarm;
				ClearCluster();
			}
		}

		/// <summary>A fill: the attempt is used and the cluster is cleared.</summary>
		public void Filled() { AttemptUsed = true; MarketSent = false; ClearCluster(); State = InTrade; }

		/// <summary>The trade exited: the cluster stays cleared.</summary>
		public void Exited() { if (State == InTrade) ClearCluster(); MarketSent = false; }

		private void clear(string key, string detail, bool disarm)
		{
			ev(key, detail);
			if (disarm) Act |= _PS12Act.Disarm;
			ClearCluster();
		}

		/// <summary>Steps (1) and (5) on a flat bar.</summary>
		public void Step(_PS12Bar b, Func<int, double, double, int> size, _PS12PlanFn plan)
		{
			if (State == Tracking || State == Valid || State == Pending || State == WaitTouch || State == HlWait)
			{
				if (!trendOk(b)) { clear("trend-lost", px() + ": the 60-minute trend is lost", State == Pending || State == Valid); return; }
			}
			if (State == Pending) { pendingLimit(b, size); return; }
			if (State == WaitTouch) { waitTouch(b); return; }
			if (State == HlWait) { hlWait(b, size); return; }

			if (State == Tracking)
			{
				if (_PS12Rules.Touched(Side, b.High, b.Low, Cluster)) { clear("touched-early", px() + ": touched before validation", false); return; }
				if (b.New30 && b.Rth30)
				{
					double delta = Side > 0 ? DeltaLong : DeltaShort;
					Count = _PS12Rules.ValidityClose(Side, b.Close30, Cluster, delta) ? Count + 1 : 0;
					if (Count >= ValidCloses) { State = Valid; Act |= _PS12Act.Validated; }
				}
				if (State != Valid) return;
			}
			if (State == Valid) { arm(b, size, plan); return; }
			if (State == None && b.New30 && b.Rth30) find(b);
		}

		private void find(_PS12Bar b)
		{
			if (!b.TrendWarm) { ev("warmup", "the 60-minute trend engine is not warm"); return; }
			int side = b.Trend;
			if (side == 0) return;
			if (!b.LadderOk) return;
			if (!(b.Atr30 > 0)) { ev("warmup", "ATR14(30m) not available (fewer than 15 closed Data2 bars)"); return; }
			if (!_PS12Rules.PauseOk(b.Range30, b.Atr30, side > 0 ? PauseLong : PauseShort)) return;
			double med = _PS12Rules.MedianTraded(b.Total);
			int best = _PS12Rules.BestRow(b.Total);
			if (best < 0 || b.RowPrice == null || best >= b.RowPrice.Length) return;
			if (!_PS12Rules.ClusterRowOk(b.Total[best], med, side > 0 ? MultLong : MultShort)) return;
			double p = TickGrid.Round(EPriceRole.LimitEntry, side > 0, b.RowPrice[best], Tick);   // GX spec rev 1.4 §4.14.4 step 1: the cluster limit, the harder way
			if (!_PS12Rules.ClusterSideOk(side, p, b.Close30)) return;
			Side = side; Cluster = p; Count = 0; State = Tracking;
			ClusterFound = true; FoundRowVol = b.Total[best]; FoundMedian = med; FoundRange = b.Range30; FoundAtr = b.Atr30;
		}

		/// <summary>Validation reached: plan (stop, target), gates, size, arm.</summary>
		private void arm(_PS12Bar b, Func<int, double, double, int> size, _PS12PlanFn plan)
		{
			int side = Side;
			if (b.RollWindow) { clear("roll-window", px() + " validated on a roll-window day: cluster cleared", false); return; }
			if (AttemptUsed) { clear("attempt-used", px() + " validated after the day's attempt was used", false); return; }
			if (sideOff(side)) { AttemptUsed = true; clear("side-off", px() + " blocked by Side: attempt used", false); return; }
			double st, wd, tg;
			plan(side, Cluster, out st, out wd, out tg);
			Structural = st; Stop = wd; Target = tg;
			if (!_PS12Rules.TargetOk(side, Target, Cluster)) { AttemptUsed = true; clear("no-target", px() + " target(" + _PS12Rules.Num(Target) + ") not beyond the cluster: attempt used", false); return; }
			// GX spec rev 1.4 §4.14.4 step 4: the rounded structural stop as well as the rounded widened stop
			if (!_PS12Rules.StopBeyondEntry(side, Structural, Cluster, Tick)) { AttemptUsed = true; clear("stop-beyond-entry", px() + " structuralStop(" + _PS12Rules.Num(Structural) + ") not 1 tick beyond the cluster(" + _PS12Rules.Num(Cluster) + ")" + (double.IsNaN(Structural) || double.IsInfinity(Structural) ? " risk$/ct(n/a: no stop)" : !(side * (Cluster - Structural) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : !(Bpv > 0) ? " risk$/ct(n/a: no big point value)" : " risk$/ct(" + _PS12Rules.Num(Math.Abs(Cluster - Structural) * Bpv) + ")") + ": attempt used", false); return; }
			if (!_PS12Rules.StopBeyondEntry(side, Stop, Cluster, Tick)) { AttemptUsed = true; clear("stop-beyond-entry", px() + " stop(" + _PS12Rules.Num(Stop) + ") not 1 tick beyond the cluster(" + _PS12Rules.Num(Cluster) + ")" + (double.IsNaN(Stop) || double.IsInfinity(Stop) ? " risk$/ct(n/a: no stop)" : !(side * (Cluster - Stop) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : !(Bpv > 0) ? " risk$/ct(n/a: no big point value)" : " risk$/ct(" + _PS12Rules.Num(Math.Abs(Cluster - Stop) * Bpv) + ")") + ": attempt used", false); return; }
			if (HlMode) { State = WaitTouch; Working = false; return; }
			int q = size(side, Cluster, Stop);
			if (q < 1) { AttemptUsed = true; clear("size-0", px() + " sizer q 0 at the arm: attempt used", false); return; }
			Q = q; PlannedEntry = Cluster;
			State = Pending; Working = false;
			bool window = _PS12Rules.SendWindow(b.Rth, b.CloseEt, b.EntryOpen) && !b.Blackout && !b.News;
			if (window) { Paused = false; Working = true; Act |= _PS12Act.Plan | _PS12Act.SendLimit; }
			else { Paused = true; pauseLog(b, "at the arm"); }
		}

		private void pauseLog(_PS12Bar b, string when)
		{
			if (b.Blackout) ev("event-blackout", px() + " limit paused " + when);
			else if (b.News) ev("news", px() + " limit paused " + when);
			else ev("entry-cutoff", px() + " limit paused " + when + " outside the RTH entry window (09:45 ET to the cut-off)");
		}

		private void pendingLimit(_PS12Bar b, Func<int, double, double, int> size)
		{
			int side = Side;
			bool touched = _PS12Rules.Touched(side, b.High, b.Low, Cluster);
			bool wasWorking = Working;
			Working = false;
			if (b.RollWindow) { clear("roll-window", px() + " pending limit on a roll-window day: cancelled", true); return; }
			if (sideOff(side)) { clear("side-off", px() + " blocked by Side: pending limit cancelled", true); return; }
			bool window = _PS12Rules.SendWindow(b.Rth, b.CloseEt, b.EntryOpen) && !b.Blackout && !b.News;
			if (!window)
			{
				if (touched)
				{
					if (wasWorking) clear("touch-unfilled", px() + " first touch while the limit was working, not filled", true);
					else clear(SizeZero ? "touch-while-size-0" : "touch-while-paused", px() + " touched while the limit was " + (SizeZero ? "unsent (recomputed q 0)" : "paused"), true);
					return;
				}
				if (!Paused) pauseLog(b, "");
				Paused = true;
				return;
			}
			if (Paused)
			{
				Paused = false;
				if (_PS12Rules.TriggerPassed(side, b.Close, Cluster)) { clear("trigger-passed", px() + " close(" + _PS12Rules.Num(b.Close) + ") at or through the cluster on the first resend after a pause", true); return; }
				if (touched) { clear(SizeZero ? "touch-while-size-0" : "touch-while-paused", px() + " touched while paused", true); return; }
			}
			int q = size(side, Cluster, Stop);
			if (q < 1)
			{
				if (touched) { clear("touch-while-size-0", px() + " touched on a bar where the recomputed q is 0 left the limit unsent", true); return; }
				ev("size-0", px() + " pending limit not sent: recomputed q 0; stays pending");
				Paused = true; SizeZero = true;
				return;
			}
			Q = q; SizeZero = false;
			Act |= _PS12Act.SendLimit;
			Working = true;
			if (touched) clear("touch-unfilled", px() + " first touch without a fill: cluster consumed", true);
		}

		private void waitTouch(_PS12Bar b)
		{
			if (b.RollWindow) { clear("roll-window", px() + " HL / LH setup on a roll-window day", false); return; }
			if (sideOff(Side)) { clear("side-off", px() + " blocked by Side", false); return; }
			if (!_PS12Rules.Touched(Side, b.High, b.Low, Cluster)) return;
			bool window = _PS12Rules.SendWindow(b.Rth, b.CloseEt, b.EntryOpen);
			if (!window) { clear("touch-while-paused", px() + " touched outside the entry window (HL variant)", false); return; }
			State = HlWait; TouchHigh = b.High; TouchLow = b.Low; TouchDay = b.Day;
		}

		private void hlWait(_PS12Bar b, Func<int, double, double, int> size)
		{
			int side = Side;
			if (b.RollWindow) { clear("roll-window", px() + " HL / LH setup on a roll-window day", false); return; }
			if (b.Day != TouchDay || (b.Rth && !b.EntryOpen && b.CloseEt >= _PS12Rules.EntryStart))
			{
				clear("hl-expired", px() + " no HL / LH by the entry cut-off of the touch session", false);
				return;
			}
			if (!b.FiveDone) return;
			if (_PS12Rules.HlBroken(side, b.FiveHigh, b.FiveLow, TouchHigh, TouchLow))
			{
				clear(side > 0 ? "hl-lower-low" : "lh-higher-high", px() + " 5-minute bar beyond the touch bar's extreme", false);
				return;
			}
			if (!_PS12Rules.HlConfirm(side, b.FiveHigh, b.FiveLow, b.FiveClose, TouchHigh, TouchLow, Cluster)) return;
			double entry = b.FiveClose;
			if (b.Blackout) { clear("event-blackout", px() + " HL / LH during the tier-1 blackout", false); return; }
			if (b.News) { clear("news", px() + " HL / LH inside the news window", false); return; }
			if (!_PS12Rules.TargetOk(side, Target, entry)) { AttemptUsed = true; clear("no-target", px() + " target(" + _PS12Rules.Num(Target) + ") not beyond the HL / LH close(" + _PS12Rules.Num(entry) + "): attempt used", false); return; }
			// GX spec rev 1.4 §4.14.4 step 4: the rounded structural stop as well as the rounded widened stop
			if (!_PS12Rules.StopBeyondEntry(side, Structural, entry, Tick)) { AttemptUsed = true; clear("stop-beyond-entry", px() + " structuralStop(" + _PS12Rules.Num(Structural) + ") not 1 tick beyond the HL / LH close(" + _PS12Rules.Num(entry) + ")" + (double.IsNaN(Structural) || double.IsInfinity(Structural) ? " risk$/ct(n/a: no stop)" : !(side * (entry - Structural) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : !(Bpv > 0) ? " risk$/ct(n/a: no big point value)" : " risk$/ct(" + _PS12Rules.Num(Math.Abs(entry - Structural) * Bpv) + ")") + ": attempt used", false); return; }
			if (!_PS12Rules.StopBeyondEntry(side, Stop, entry, Tick)) { AttemptUsed = true; clear("stop-beyond-entry", px() + " stop(" + _PS12Rules.Num(Stop) + ") not 1 tick beyond the HL / LH close(" + _PS12Rules.Num(entry) + ")" + (double.IsNaN(Stop) || double.IsInfinity(Stop) ? " risk$/ct(n/a: no stop)" : !(side * (entry - Stop) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : !(Bpv > 0) ? " risk$/ct(n/a: no big point value)" : " risk$/ct(" + _PS12Rules.Num(Math.Abs(entry - Stop) * Bpv) + ")") + ": attempt used", false); return; }
			int q = size(side, entry, Stop);
			if (q < 1) { AttemptUsed = true; clear("size-0", px() + " HL / LH entry sizer q 0: attempt used", false); return; }
			Q = q; PlannedEntry = entry;
			Act |= _PS12Act.Plan | _PS12Act.SendMarket;
			MarketSent = true; OrderSide = side;
			ClearCluster();
		}
	}
}

#if !PS12_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _PS_12_TrendClusterPullback : _VolumeProfileFuturesBase
	{
		// Spec 38 section 8.1: typed nested enums.
		public enum ESide { Both, LongOnly, ShortOnly }          // default Both
		public enum EEntryMode { Limit, HlConfirm }              // default Limit (Dale variant)
		public enum EClusterMult { Two, Three }                  // default Two

		private const string ID = "PS-12";
		private const string RulesVersion = "spec38-rev1.2";
		private const int Ds30 = 2, Ds60 = 3;

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public ESide Side { get; set; }
		[Input] public EEntryMode EntryMode { get; set; }
		[Input] public EClusterMult ClusterMultLong { get; set; }
		[Input] public EClusterMult ClusterMultShort { get; set; }
		[Input] public double PauseAtrLong { get; set; }
		[Input] public double PauseAtrShort { get; set; }
		[Input] public int DeltaTicksLong { get; set; }
		[Input] public int DeltaTicksShort { get; set; }
		[Input] public int ValidCloses { get; set; }
		[Input] public int CompositeSessions { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview section 7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		public _PS_12_TrendClusterPullback(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Side = ESide.Both; EntryMode = EEntryMode.Limit;
			ClusterMultLong = EClusterMult.Two; ClusterMultShort = EClusterMult.Two;
			PauseAtrLong = 0.7; PauseAtrShort = 0.7;
			DeltaTicksLong = 2; DeltaTicksShort = 2;
			ValidCloses = 2; CompositeSessions = 20; NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "PS"; } }

		private IOrderPriced m_leLmt, m_seLmt;
		private IOrderMarket m_hle, m_hse;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private readonly _PS12Book m_bk = new _PS12Book();
		private bool m_invalid, m_cfgLogged, m_floorResolved;
		private int m_floorTicks;
		private DateTime m_seen30 = DateTime.MinValue;
		private bool m_deferTouch;   // a working limit's touch deferred until after exitBar() (same-bar fill and stop-out)
		private bool m_inTrade;
		private int m_side, m_tradeQty;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR;

		// 5-minute bars built from closed Data1 bars (RTH value bars only).
		private double m_fHigh = double.NaN, m_fLow = double.NaN;
		private bool m_fAny;

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;
			BarLadders.enabled = true; BarLadders.keepBars = 500; BarLadders.htfStreams = new[] { Ds30 };
			ExtraPriceAction.Add(new PriceActionConfig { enabled = true, dataStream = Ds60, role = "trend60" });   // Rev 1.1 G6: no primary PRICEACTION engine on Data2
			GxOrderPrefix = "PS12"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650)
			m_leLmt = OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, "PS12LE", EOrderAction.Buy));
			m_seLmt = OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, "PS12SE", EOrderAction.SellShort));
			m_hle = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "PS12HLE", EOrderAction.Buy));
			m_hse = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "PS12HSE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   /* Analyst MC17 (A2-13): DevelopingSource is an [Input]; the chart's saved value replaces the Create() value, so re-apply it */ DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _PS12Rules.InputProblems(PauseAtrLong, PauseAtrShort, DeltaTicksLong, DeltaTicksShort, ValidCloses, CompositeSessions, NewsExitMinutes, NoEntryMinutesBeforeFlat);
			if (bad.Count > 0)
			{
				m_invalid = true;
				trace(ETraceLevel.Error, ID + " Error: invalid inputs, no trades this run: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_invalid = false; m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false;
			m_bk.ResetRun();
			m_seen30 = DateTime.MinValue;
			m_fHigh = m_fLow = double.NaN; m_fAny = false;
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

		/// <summary>Spec 38 section 4 intra-bar order: (0) day reset and roll clear; (1) pending-limit lifecycle; (2) GxMinutesToNews, GxInvalidate cleared when
		/// flat, exitBar; (3) the Data2 / Data3 guard; (4) new closed 30-minute bar detection; (5) setup.</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();
			DateTime day = tradingDayKey(Bars.Time[0]);
			DateTime et = ToEastern(Bars.Time[0]);
			TimeSpan closeEt = et.TimeOfDay;
			bool rth = IsRthValueBarEt(et);
			int pos = StrategyInfo.MarketPosition;

			// (0) day reset and roll clear
			bool rollReset = rollResetOn(1);
			bool wasPending = m_bk.State == _PS12Book.Pending;
			m_bk.Begin(day, rollReset);
			m_deferTouch = false;
			if (rollReset && wasPending && pos == 0 && GxArmed) exitDisarm();
			syncBook();

			// fills
			if (pos != 0 && !m_inTrade) onFill(pos);

			// (1) pending-limit lifecycle and (5) setup run before exitBar only for the lifecycle? Spec: lifecycle before exitBar.
			_PS12Bar b = null;
			bool dataOk = IsExist(Ds30) && IsExist(Ds60);
			if (!m_invalid && dataOk && pos == 0 && !m_inTrade)
			{
				b = readBar(day, et, closeEt, rth);
				bool pend = m_bk.State == _PS12Book.Pending || m_bk.State == _PS12Book.WaitTouch || m_bk.State == _PS12Book.HlWait;
				// A working limit whose bar trades at or through the cluster may have filled and been stopped out on this bar: GX only drops the arm inside
				// exitBar(), so that touch is judged after exitBar() (Analyst audit of #295), not here as touch-unfilled.
				m_deferTouch = m_bk.State == _PS12Book.Pending && m_bk.Working && _PS12Rules.Touched(m_bk.Side, b.High, b.Low, m_bk.Cluster);
				if (pend && !m_deferTouch) { m_bk.Step(b, sizeFor, planFor); act(b); }
			}

			// (2)
			if (pos != 0) track();
			else if (GxInvalidate) GxInvalidate = false;
			GxMinutesToNews = minutesToNews();
			exitBar();
			if (pos != 0) { afterExitBar(); return; }
			if (m_inTrade) onFlat();
			// Same-bar fill and stop-out (Analyst audit of #295): checked after exitBar(), where GX has dropped the arm (gxNoteEmbeddedFillStop).
			bool limitRoundTrip = false;
			if (m_deferTouch)
			{
				m_deferTouch = false;
				if (pos == 0 && !m_inTrade && m_bk.State == _PS12Book.Pending)
				{
					if (!GxArmed)
					{
						limitRoundTrip = true;
						m_bk.Filled(); m_bk.Exited();   // the attempt is used and the cluster cleared; the limit is not re-sent
						logSkip("touch-unfilled", "the limit filled and the trade closed on the same bar: attempt used, cluster cleared, no resend");
					}
					else { m_bk.Step(b, sizeFor, planFor); act(b); }   // not filled: the deferred touch is judged now (touch-unfilled, or the lifecycle)
				}
			}
			if (m_bk.MarketSent && pos == 0)
			{
				m_bk.MarketUnfilled();
				if (!GxArmed)
				{
					m_bk.AttemptUsed = true; m_bk.ClearCluster();   // the HL / LH market entry filled and was stopped out on its fill bar
					logSkip("touch-unfilled", "the HL / LH market entry filled and the trade closed on the same bar: attempt used, setup cleared");
				}
				else { exitDisarm(); logSkip("touch-unfilled", "the HL / LH market entry sent on the previous bar did not fill: GX arm dropped"); }
			}
			if (m_invalid) return;
			// (3)
			if (!dataOk) { logMissingData("Data2 or Data3"); return; }
			if (limitRoundTrip) return;
			// (4) new closed 30-minute detection is inside readBar (once per Data1 bar)
			// (5)
			if (b == null) b = readBar(day, et, closeEt, rth);
			if (m_bk.State == _PS12Book.None || m_bk.State == _PS12Book.Tracking || m_bk.State == _PS12Book.Valid)
			{
				m_bk.Step(b, sizeFor, planFor);
				act(b);
			}
		}

		private void syncBook()
		{
			double tick = orderTick();   // rev 1.4 §4.14.2 item 1: MinMove / PriceScale (the book builds the cluster limit from it)
			m_bk.Tick = tick;
			try { m_bk.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			m_bk.HlMode = EntryMode == EEntryMode.HlConfirm;
			m_bk.LongAllowed = Side != ESide.ShortOnly; m_bk.ShortAllowed = Side != ESide.LongOnly;
			m_bk.ValidCloses = ValidCloses;
			m_bk.DeltaLong = DeltaTicksLong * tick; m_bk.DeltaShort = DeltaTicksShort * tick;
			m_bk.MultLong = _PS12Rules.ClusterMult(ClusterMultLong == EClusterMult.Three); m_bk.MultShort = _PS12Rules.ClusterMult(ClusterMultShort == EClusterMult.Three);
			m_bk.PauseLong = PauseAtrLong; m_bk.PauseShort = PauseAtrShort;
		}

		private _PS12Bar readBar(DateTime day, DateTime et, TimeSpan closeEt, bool rth)
		{
			var b = new _PS12Bar();
			b.Day = day; b.CloseEt = closeEt; b.High = Bars.High[0]; b.Low = Bars.Low[0]; b.Close = Bars.Close[0];
			b.Rth = rth; b.EntryOpen = entryOpen(); b.Blackout = EventBlackout; b.News = newsWindow();
			b.RollWindow = IsRollWindow(day) || rollOn(1);
			_PriceActionEngine pa = null;
			try { pa = PriceActionFor(Ds60, "trend60"); } catch (Exception) { pa = null; }
			b.TrendWarm = pa != null && pa.IsWarm;
			b.Trend = !b.TrendWarm ? 0 : pa.Structure(0) == EStructure.Up ? +1 : pa.Structure(0) == EStructure.Down ? -1 : 0;

			// (4) new closed 30-minute Data2 bar, once per Data1 bar
			IInstrument d2 = BarsOfData(Ds30);
			int i0 = HtfClosedIndex(Ds30, 0);
			if (i0 >= 0 && d2.CurrentBar > i0 + 1)
			{
				DateTime t30 = d2.Time[i0];
				if (t30 != m_seen30)
				{
					m_seen30 = t30;
					b.New30 = true;
					DateTime et30 = ToEastern(t30);
					b.Rth30 = _PS12Rules.RthThirtyBar(IsRthValueBarEt(et30), et30.TimeOfDay, SessionClock.RthStart, t30 - d2.Time[i0 + 1]);
					b.Close30 = d2.Close[i0];
					if (b.Rth30)
					{
						LadderBar lb = null;
						try { lb = HtfLadder(Ds30, 0); } catch (Exception) { lb = null; }
						b.LadderOk = lb != null && lb.HasRows && !lb.crossesRoll;   // total row volume: HasBidAsk is not required
						if (b.LadderOk)
						{
							b.Total = lb.total;
							b.RowPrice = new double[lb.rows.Length];
							double lt = lb.tick > 0 ? lb.tick : tickSize();
							for (int i = 0; i < lb.rows.Length; i++) b.RowPrice[i] = lb.rows[i] * lt;
							b.Range30 = lb.High - lb.Low;
						}
						b.Atr30 = atr30(d2, i0);
					}
				}
			}

			// 5-minute bars from closed Data1 bars, RTH value bars only
			b.FiveDone = false;
			if (rth)
			{
				m_fHigh = m_fAny ? Math.Max(m_fHigh, b.High) : b.High;
				m_fLow = m_fAny ? Math.Min(m_fLow, b.Low) : b.Low;
				m_fAny = true;
				if (((int)closeEt.TotalMinutes) % 5 == 0)
				{
					b.FiveDone = true; b.FiveHigh = m_fHigh; b.FiveLow = m_fLow; b.FiveClose = b.Close;
					m_fAny = false;
				}
			}
			else m_fAny = false;
			return b;
		}

		/// <summary>ATR14(30m): simple mean of the true ranges of the 14 closed Data2 bars ending at i0 (prior close at the next older bar, up to i0 + 14); 0 when fewer than 15 closed bars.</summary>
		private double atr30(IInstrument d2, int i0)
		{
			if (d2.CurrentBar <= i0 + _PS12Rules.AtrLength) return 0;
			double s = 0;
			for (int k = i0; k < i0 + _PS12Rules.AtrLength; k++) s += _PS12Rules.TrueRange(d2.High[k], d2.Low[k], d2.Close[k + 1]);
			return s / _PS12Rules.AtrLength;
		}

		private int sizeFor(int side, double entry, double stop) { return proposeSize(side, entry, m_bk.Structural, stop); }

		private void planFor(int side, double cluster, out double structural, out double widened, out double target)
		{
			ensureFloor();
			double tick = orderTick();
			bool lng = side > 0;
			VpExtra comp = null;
			try { comp = Composite(1, CompositeSessions); } catch (Exception) { comp = null; }
			double[] lo = null, hi = null;
			if (comp != null)
			{
				lo = new double[comp.lvns.Count]; hi = new double[comp.lvns.Count];
				for (int i = 0; i < comp.lvns.Count; i++) { lo[i] = comp.lvns[i].low; hi[i] = comp.lvns[i].high; }
			}
			// GX spec rev 1.4 §4.14.4 steps 2-3: the structural and the widened stop away from the cluster, the widened stop re-rounded
			structural = roundPx(EPriceRole.Stop, lng, _PS12Rules.StructuralStop(side, cluster, tick, lo, hi, comp != null, comp != null && comp.crossesRoll, m_floorTicks));
			widened = roundPx(EPriceRole.Stop, lng, _PS12Rules.Widen(side, cluster, structural, m_floorTicks * tick));
			target = double.NaN;
			_PriceActionEngine pa = null;
			try { pa = PriceActionFor(Ds60, "trend60"); } catch (Exception) { pa = null; }
			if (pa != null)
			{
				_Pivot p = side > 0 ? pa.LastHigh(0) : pa.LastLow(0);
				if (p != null) target = roundPx(EPriceRole.Target, lng, p.price);   // step 5: the 60-minute pivot target away from the entry
			}
		}

		private void act(_PS12Bar b)
		{
			foreach (string e in m_bk.Events)
			{
				int k = e.IndexOf('|');
				string key = e.Substring(0, k), detail = e.Substring(k + 1) + " at " + _PS12Rules.Clock(b.CloseEt) + " ET";
				if (key == "touch-unfilled" && m_bk.State == _PS12Book.InTrade) continue;
				logSkip(key, detail);
			}
			m_bk.Events.Clear();
			if (m_bk.ClusterFound && journalOn())
				trace(ETraceLevel.Journal, ID + " CLUSTER time(" + _PS12Rules.Clock(b.CloseEt) + ") px(" + _PS12Rules.Num(m_bk.Cluster) + ") rowVol(" + _PS12Rules.Num(m_bk.FoundRowVol) + ") median(" + _PS12Rules.Num(m_bk.FoundMedian)
					+ ") range(" + _PS12Rules.Num(m_bk.FoundRange) + ") atr30(" + _PS12Rules.Num(m_bk.FoundAtr) + ") side(" + m_bk.Side + ")");
			if ((m_bk.Act & _PS12Act.Validated) != 0 && journalOn())
				trace(ETraceLevel.Journal, ID + " VALID time(" + _PS12Rules.Clock(b.CloseEt) + ") px(" + _PS12Rules.Num(m_bk.Cluster) + ") side(" + m_bk.Side + ")");
			if ((m_bk.Act & _PS12Act.Disarm) != 0 && GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
			bool limit = (m_bk.Act & _PS12Act.SendLimit) != 0, market = (m_bk.Act & _PS12Act.SendMarket) != 0;
			if (!limit && !market) return;
			int side = market ? m_bk.OrderSide : m_bk.Side;
			double entry = m_bk.PlannedEntry;
			string name = market ? (side > 0 ? "PS12HLE" : "PS12HSE") : (side > 0 ? "PS12LE" : "PS12SE");
			if ((m_bk.Act & _PS12Act.Plan) != 0 || m_bk.Q != m_plannedQty || !GxArmed)
			{
				configureGx(entry, m_bk.Target);
				double gxStop = exitPlan(side > 0, entry, m_bk.Structural, m_bk.Q, market_(m_bk.Structural), name);
				if (double.IsNaN(gxStop))
				{
					logSkip("stop-beyond-entry", "side(" + side + ") GX exitPlan rejected the plan");
					m_bk.ClearCluster(); m_bk.MarketSent = false;
					if (GxArmed) exitDisarm();
					return;
				}
				m_plannedQty = m_bk.Q;
			}
			if (limit)
			{
				if (side > 0) (entryOpen() ? m_leLmt : null)?.Send(m_bk.Cluster, m_bk.Q);
				else (entryOpen() ? m_seLmt : null)?.Send(m_bk.Cluster, m_bk.Q);
			}
			else
			{
				if (side > 0) (entryOpen() ? m_hle : null)?.Send(m_bk.Q);
				else (entryOpen() ? m_hse : null)?.Send(m_bk.Q);
			}
			if ((m_bk.Act & _PS12Act.Plan) != 0 && journalOn())
			{
				journalArm(name, entry, m_bk.Stop, m_bk.Target, null);
				trace(ETraceLevel.Journal, ID + " ARM " + name + " side(" + side + ") entry(" + _PS12Rules.Num(entry) + ") stop(" + _PS12Rules.Num(m_bk.Structural) + ") widenedStop(" + _PS12Rules.Num(m_bk.Stop) + ") target(" + _PS12Rules.Num(m_bk.Target) + ") qty(" + m_bk.Q + ")");
			}
		}
		private int m_plannedQty;

		private void configureGx(double plannedEntry, double target)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = ETargetMode.SingleTarget;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = -1;
			GxConfig.MaxHoldDays = 0;
			GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;
			GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;
			GxConfig.NewsExitMinutes = NewsExitMinutes;
		}

		private ExitMarket market_(double structural)
		{
			ExitMarket mkt = new ExitMarket();
			mkt.Tick = orderTick(); mkt.FloorTicks = m_floorTicks;
			try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			mkt.EntryStop = structural;
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);
			return mkt;
		}

		private void onFill(int pos)
		{
			m_inTrade = true;
			m_side = pos > 0 ? +1 : -1;
			m_bk.Filled();   // the attempt is used; the cluster is cleared after a fill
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
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _PS12Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ")");
			resetTrade();
			m_bk.Exited();   // cleared again when the trade exits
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

		/// <summary>optionalCostFloor(1) (Ettienne 2026-12-20, all signals): a symbol with no cost row logs one startup Warning and gets no floor (0: the stop
		/// is not widened); resolved once per run (reset in resetRun).</summary>
		private void ensureFloor()
		{
			if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }
		}

		private void logCfg()
		{
			m_cfgLogged = true;
			ensureFloor();
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") EntryMode(" + EntryMode + ") ClusterMultLong(" + ClusterMultLong + ") ClusterMultShort(" + ClusterMultShort
				+ ") pauseAtr(" + _PS12Rules.Num(PauseAtrLong) + "/" + _PS12Rules.Num(PauseAtrShort) + ") deltaTicks(" + DeltaTicksLong + "/" + DeltaTicksShort + ") validCloses(" + ValidCloses + ") compositeSessions(" + CompositeSessions
				+ ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ") newsExitMin(" + (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off") + ") cutOffMin(" + NoEntryMinutesBeforeFlat
				+ ") sizing(" + SizingMode + " risk " + _PS12Rules.Num(RiskPct) + ") family(" + PortfolioFamily + ")");
		}

		private double minutesToNews()
		{
			if (NewsExitMinutes <= 0) return double.NaN;
			try { var e = EventCalendar; return e != null ? e.MinutesTo(EEventTier.T1) : double.NaN; } catch (Exception) { return double.NaN; }
		}

		/// <summary>Prog 7.6: 0 < MinutesTo(T1) < NewsExitMinutes + bar minutes blocks new entries (PS-25:1069).</summary>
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
