// ## 1. Identity
// Catalogue ID: PS-16
// ID mapping: PS-16 -> _PS_16_LVNSlowApproach.Strategy.CS (class _PS_16_LVNSlowApproach).
// Name: PS-16 LVN slow-approach bounce
// Header version: 2
// Rules version: specs/strategies/28-ps-16-lvn-slow-approach-bounce.md Rev 1.2 (locked 2026-12-27). Full-spec rebuild in place of the 2026-11-15 sandbox port.
// Study class: _PS_16_LVNSlowApproach
// File: sandbox/_PS_16_LVNSlowApproach.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/28-ps-16-lvn-slow-approach-bounce.md Rev 1.2 (catalogue PS-16, Levy "LVN: bounce if approached slowly"; sections 2.1-2.3).
// Taken from the source: every LVN of the 5-session composite of completed RTH Own profiles (sampled at 09:31 ET), the ApproachBars (6) closed RTH 5-minute approach bars all closing on the near side, their mean range below 0.7 x ATR5 and their mean 1-minute TOD Volume z below 0, the first 5-minute rejection close of each LVN (wick into the LVN, not through it, close back out), the market entry, the stop beyond the LVN's far edge +/- 1 tick (cost-floored), the developing RTH POC as the target, flat by 15:55 ET, one attempt per day.
// Research assumption: none beyond the locked spec. The port's 1-minute approximations (lbBar ranges, Bars.Volume[0] < Bars.Volume[5], widest LVN, RangeProfileAfter target, Gate / ExitMode presets, sandboxBook) are replaced by this rebuild; the file and class name are kept (spec 28 section 14 item 8).
//
// ## 3. Hypothesis
// Mechanism: a slow, low-momentum approach to an LVN shows no initiative behind the move, so the LVN edge acts as a rejection zone and price bounces back to the HVN behind it (Levy, catalogue PS-16). A hypothesis.
// Link: specs/strategies/28-ps-16-lvn-slow-approach-bounce.md section 1. Kill: no difference by speed against PS-15 at the same levels. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: a new closed RTH 5-minute bar b0 (ET close in (09:30, 16:00]) whose ApproachBars previous closed 5-minute bars b1..bN are RTH bars of the same trading day, all closing strictly on the near side of a candidate LVN z; long: c1 > z.high, z.low < l0 < z.high, c0 > z.high (short mirrors at z.low). That is a touch; only the first touch of each LVN per day is judged: mean(h - l, b1..bN) < SlowRangeAtrLong x ATR5 (as of b1) and the mean of the ApproachBars x 5 one-minute TOD Volume z values < VolZMaxLong. A fast, loud or unjudgeable first touch retires that LVN for the day. Several qualifying LVNs: the rejected edge nearest c0, then the wider LVN.
// Management: none by the host. GX holds the stop, the single target and the flat-by exit; no break-even, no trail, no adds.
// Exit: GX stop PS16LS / PS16SS, target PS16LT / PS16ST at the developing RTH POC (points from the planned entry), flat by 15:55 ET (PS16LX / PS16SX); a news exit when NewsExitMinutes > 0.
// The host sends no exit order of its own; exitPlan is called in the same CalcBar as the entry Send, with c0 as the planned entry.
//
// ## 5. Timing
// Signal evaluated: closed bars only. CalcBar returns unless Bars.Status is EBarState.Close; the signal logic runs once per new closed 5-minute Data2 bar (HtfClosedBar(2, ...)).
// Order sent: market next bar PS16LE / PS16SE on the Data1 bar that sees the qualifying 5-minute close. First possible signal bar 10:05 ET at ApproachBars 6.
// Can fill: the next Data1 bar. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: one attempt per trading day, both sides together. The day's first qualifying signal uses the day whether it is traded or blocked by a gate, Side (side-off), no-target, stop-beyond-entry or the sizer (locked, section 14 item 6; I6).
// Same session after a stop: no.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; @NQ and @GC as replication, each with its own RTH clock. Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 5-minute. Data3 = 1-day (AdvDataStream = 3).
// Data1: @ES 1-minute, dxFeed continuous unadjusted, 24h Globex template (the Own RTH profiles, the composite, the developing RTH POC and the M-TOD Volume z). Tests use data through 2024-12-31 only.
// Data2: @ES 5-minute, same symbol and template (the signal bars, the approach ranges and ATR5).
// Further series: Data3 = @ES 1-day for ThreeCap; the research chart sets AdvDataStream = 3 (the input default stays 0 = not set).
// Warmup: CompositeSessions (default 5) completed, non-partial RTH Own profiles; 15 closed 5-minute bars for ATR5; TodMinSessions (10) full sessions for the Volume z.
//
// ## 9. Entry and filters
// All of these must be true: the day's levels (CompositeSessions completed non-partial RTH Own profiles, a composite that does not cross a roll splice, and a valid ATR5 when a width input is above 0), a new closed RTH 5-minute bar at or after 09:45 ET, ApproachBars RTH approach bars of the same day all closing on the near side, the rejection geometry, the LVN's first touch, the slowness and volume-z filters, the day's attempt unused, the Side input allows the side, not a roll-window day (IsRollWindow(day) || rollOn(1)), no EventBlackout, not inside the NewsExitMinutes window, the entry cut-off open, a developing RTH POC at least 1 tick beyond the entry, a stop at least 1 tick beyond the entry, and a sizer q of at least 1.
// Skip when: warmup, no-composite, composite-crosses-roll, approach-short, approach-not-outside, lvn-retired, fast-approach, high-volume, tod-warmup, attempt-used, side-off, roll-window, event-blackout, news, entry-cutoff, no-target, stop-beyond-entry, size-0, unfilled (rate-limited Info lines through logSkip).
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it (catalogue 2.1, early closes included).
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, entry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview section 7.8.1), or FixedContracts in the mechanics mode. Every entry order sends q; GX plans q lots.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a rate-limited size-0 line naming risk$ per contract, never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: PS16LE / PS16SE (market next bar), Contracts.UserSpecified with q in Send.
// Exit orders: GX only (prefix PS16): PS16LS / PS16SS stop, PS16LT / PS16ST target, PS16LX / PS16SX market exits (PS16LT1 / ST1 and PS16LF / SF are created by createGxOrders and unused with SingleTarget).
// Fill assumption: next bar for a market order. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: exitBar on every closed Data1 bar (GxMinutesToNews = minutesToNews() first). No break-even, no trail, no partial, no adds.
//
// ## 13. Exits
// Hard stop: long z.low - StopBufferTicksLong x tick (short z.high + StopBufferTicksShort x tick), beyond the LVN's far edge, widened to the cost floor; GX EntryProvided.
// Target: GX SingleTarget at the developing RTH POC read on the signal bar and frozen: FinalTargetUnit Points, FinalTargetValue = |POC - planned entry|.
// Time exit: flat by 15:55 ET (GxConfig.SessionExit = FlatBy, FlatByHHMM = -1, early close RTH close - 5 min). No overnight hold. TimeStopBars / TimeStopMinutes / MaxHoldDays 0.
// Invalidation: none after the fill (GxInvalidate unused). A market entry that did not fill (e.g. the Portfolio Trader MM refused it) drops the GX arm on the next bar (exitDisarm, unfilled).
//
// ## 14. Regimes
// Suitable: RTH sessions that drift slowly and quietly onto a composite LVN edge and reject it.
// Unsuitable: lunchtime slowness that is thin liquidity, not exhaustion (report 11:30-13:30 ET separately); composites across a roll splice; roll-window days; tier-1 news windows.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "PS").
// Engines enabled: F-COMP / F-HVN (DevelopingSource Own, OwnProfileWindow Rth, Composite(1, CompositeSessions).lvns, crossesRoll), F-DEV (RthProfile().poc), M-TOD (Volume, 20 sessions, min 10, 1-minute buckets), F-SESS, M-MTF (HtfStreams = Data2), M-EVENT (T1 -2/+10), embedded GX.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10 (no flatten), TodMetrics = Volume, TodSessions 20, TodMinSessions 10, TodBucketMinutes 0 (= 1 minute on Data1). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; 5-minute bars are read through HtfClosedBar only; the composite holds COMPLETED RTH profiles only; the developing POC is read as of the signal bar.
// Repaint: Not applicable (closed bars only).
// Survivorship: Not applicable
// Rolls: no entry on a roll-window day (IsRollWindow(day) || rollOn(1)); a composite across a roll splice gives no level until CompositeSessions post-roll sessions exist; continuous unadjusted data. The M-TOD volume norm is not reset at rolls.
// Data quality: LVN nodes come from the Own profiles' rows (ProfileMath.PercentileNodes, PR #267); Not yet verified on a chart. A 5-minute true range across a gap (bar k and k + 1 not 5 minutes apart) uses high - low of bar k.
// Other: RTH bars are tested by their ET close time in (09:30, 16:00], never IsRth(); Composite() merges whatever completed profiles exist, so the warm-up check counts them first.
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core is fixed; the registered sweep is SlowRangeAtr {0.6, 0.8} per side (2 cells). The sweep stays in the catalogue.
//
// Input: Side
// Purpose: direction filter (spec 28 section 4 step 11).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly skips a short qualifying signal and ShortOnly a long one, each with a rate-limited side-off Info line; that signal still uses the day (I6), so LongOnly trades exactly the long subset of Both.
// Interactions: the one attempt per day is shared by both sides.
// Fixed or research-tuned: fixed
//
// Input: CompositeSessions
// Purpose: the number of completed RTH Own profiles merged into the composite (catalogue PS-16; locked, section 14 item 1).
// Default: 5
// Units: sessions
// Range: 2 to 60. An invalid value logs an Error and the run takes no trades.
// Effect: the candidate LVNs come from the composite of the last CompositeSessions completed, non-partial RTH profiles; fewer completed profiles give no level that day (warmup).
// Interactions: a longer composite crosses a roll splice more often (composite-crosses-roll).
// Fixed or research-tuned: fixed
//
// Input: LvnWidthAtrLong / LvnWidthAtrShort
// Purpose: the minimum LVN width for the long / short candidates, as a multiple of ATR5 (spec 28 section 4 step 1; 0.5 = the PS-15 pairing arm).
// Default: 0 (every LVN)
// Units: x ATR5 (a multiple, not a percentage)
// Range: 0 or more (0 = off). A negative value logs an Error and the run takes no trades.
// Effect: an LVN is a long (short) candidate when z.high - z.low >= LvnWidthAtrLong (LvnWidthAtrShort) x ATR5 at the 09:31 sampling bar; above 0 an invalid ATR5 gives no level that day (warmup).
// Interactions: ATR5 (Data2); the PS-15 pairing run uses 0.5 on both sides.
// Fixed or research-tuned: fixed
//
// Input: ApproachBars
// Purpose: the number of closed RTH 5-minute bars before the rejection bar that form the approach (locked, section 14 item 2).
// Default: 6
// Units: 5-minute bars
// Range: 2 to 12. An invalid value logs an Error and the run takes no trades.
// Effect: sets the slowness window (b1..bN), the near-side window and the volume-z window (ApproachBars x 5 one-minute bars); the first possible signal bar is 09:30 + (ApproachBars + 1) x 5 minutes ET (10:05 at 6).
// Interactions: the volume-z ring holds ApproachBars x 5 + 6 Data1 values.
// Fixed or research-tuned: fixed
//
// Input: SlowRangeAtrLong / SlowRangeAtrShort
// Purpose: the slowness threshold: the approach bars' mean high - low must be below this multiple of ATR5 as of b1 (locked, section 14 item 2).
// Default: 0.7
// Units: x ATR5 (a multiple, not a percentage)
// Range: greater than 0; the catalogue sweep is 0.6, 0.8. An invalid value logs an Error and the run takes no trades.
// Effect: a first touch whose approach mean range is at or above the threshold is fast-approach and retires the LVN for the day (strict: exactly at the threshold fails).
// Interactions: ApproachBars; ATR5 (14 closed 5-minute bars, simple mean).
// Fixed or research-tuned: research-tuned (sweep axis 0.6 / 0.8)
//
// Input: VolZMaxLong / VolZMaxShort
// Purpose: the approach volume ceiling: the mean of the ApproachBars x 5 one-minute TOD Volume z values must be below this (locked, section 14 item 3).
// Default: 0
// Units: z-score (not a percentage)
// Range: any finite value (negative is stricter). A non-finite value logs an Error and the run takes no trades.
// Effect: a first touch with zApp at or above the value is high-volume and retires the LVN; a window without exactly ApproachBars x 5 valid z values is tod-warmup and also retires it.
// Interactions: M-TOD (20 sessions, 10 minimum, half-days excluded from the norms).
// Fixed or research-tuned: fixed
//
// Input: StopBufferTicksLong / StopBufferTicksShort
// Purpose: how far beyond the LVN's far edge the stop sits (catalogue PS-16 "beyond the LVN's far edge").
// Default: 1
// Units: ticks
// Range: 0 or more. A negative value logs an Error and the run takes no trades.
// Effect: long stop z.low - StopBufferTicksLong x tick; short stop z.high + StopBufferTicksShort x tick; then widened to the cost floor.
// Interactions: the cost floor; the sizer's risk cap (a wide LVN often binds RiskPct: size-0).
// Fixed or research-tuned: fixed
//
// Input: NewsExitMinutes
// Purpose: the pre-release exit and entry window before a tier-1 release (programme overview section 7.6).
// Default: 0 (off)
// Units: minutes
// Range: 0 to 120. An invalid value logs an Error and the run takes no trades.
// Effect: above 0, GX exits an open position inside the window and no entry is sent when 0 < minutes to the release < NewsExitMinutes + bar minutes (news skip).
// Interactions: the EventBlackout -2/+10 block applies regardless.
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: no new entry in the last N minutes before the date-aware flat-by cutoff (catalogue 2.1: no new entries after 15:30; flat by 15:55).
// Default: 25 minutes (owner 2026-11-22 22:50 CT).
// Units: minutes
// Range: 0 or more. 0 disables the window (the flat-by cutoff itself still blocks). A negative value acts as 0.
// Effect: an entry order is not sent when its fill bar (the next bar) would end at or after the cutoff minus N minutes (entry-cutoff skip).
// Interactions: the flat-by cutoff (GX FlatBy, early-close aware).
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview section 7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset.
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1; AdvDataStream 0 or a Data index (3 on the research chart).
// Effect: sets the entry size through proposeSize(side, entry, structuralStop, widenedStop). ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT, family PS).
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-11-15 (kept for the 2026-12-28 rebuild). No result for this file has been read.
// catalogue-default: judge this file by its catalogue kill (no difference by speed: PS-16 bounce-to-target vs PS-15 traverse-to-target at the same composite LVNs, LvnWidthAtr 0.5 pairing arm), catalogue section 2.3. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/Ps16Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified.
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
// journalArm name: PS16LE / PS16SE.
// logSignal tag: PS-16
// Skip / flatten lines: PS-16 CFG / LEVEL / TOUCH (Verbose) / SIGNAL / ARM / EXIT, and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the CFG, LEVEL and skip lines; Verbose for the TOUCH lines). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together, also rename the internal _Ps16Rules, _Ps16ZRing and _Ps16Day.
// The pure rules (_Ps16Rules, _Ps16ZRing, _Ps16Day) compile off-MC under PS16_OFFMC for tests/Ps16Tests; the strategy class is behind #if !PS16_OFFMC.
// No sandbox file derives from this class.
// IOG is disabled.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>PS-16 rules that do not touch MultiCharts (spec 28 sections 3, 4, 5, 5a, 7). tests/Ps16Tests compiles this file with PS16_OFFMC.</summary>
	internal static class _Ps16Rules
	{
		/// <summary>ATR5: simple mean of the last 14 closed 5-minute true ranges (PS-19 loop, spec 28 section 3).</summary>
		public const int AtrLength = 14;
		public static readonly TimeSpan RthOpen = new TimeSpan(9, 30, 0), RthClose = new TimeSpan(16, 0, 0), OpeningBlock = new TimeSpan(9, 45, 0);
		public static readonly TimeSpan FiveMinutes = TimeSpan.FromMinutes(5);

		/// <summary>Section 2 (Batch 6 B1): a bar is an RTH bar when its ET close time is in (09:30, 16:00]; IsRth() is never used.</summary>
		public static bool IsRthClose(TimeSpan closeEt) { return closeEt > RthOpen && closeEt <= RthClose; }
		/// <summary>Section 4 step 1 (spec 26 I2): the levels are sampled on the first closed Data1 bar with ET close strictly after 09:30.</summary>
		public static bool IsSampleBar(TimeSpan closeEt) { return closeEt > RthOpen; }
		/// <summary>Section 4 step 7 (Prog 7.6a): no entry before 09:45 ET.</summary>
		public static bool PastOpeningBlock(TimeSpan closeEt) { return closeEt >= OpeningBlock; }

		/// <summary>Section 4 step 1: null when the day has composite levels, else the skip key. completed = the completed non-partial RTH Own profiles
		/// found (asked for up to sessions); Composite() is read only when completed &gt;= sessions (hasComposite is ignored before that).</summary>
		public static string LevelSkip(int completed, int sessions, bool hasComposite, bool crossesRoll)
		{
			if (completed < sessions) return "warmup";
			if (!hasComposite) return "no-composite";
			if (crossesRoll) return "composite-crosses-roll";
			return null;
		}

		/// <summary>Section 4 step 1: true when a width input above 0 needs ATR5 at the sampling bar.</summary>
		public static bool WidthNeedsAtr(double widthLong, double widthShort) { return widthLong > 0 || widthShort > 0; }
		/// <summary>Section 4 step 1: an LVN is a candidate when z.high - z.low &gt;= widthAtr x ATR5 (0 = every LVN; an invalid ATR5 fails a width above 0).</summary>
		public static bool WidthOk(double low, double high, double widthAtr, double atr5)
		{
			if (!(widthAtr > 0)) return true;
			if (double.IsNaN(atr5) || !(atr5 > 0)) return false;
			return high - low >= widthAtr * atr5;
		}

		/// <summary>Section 3 (spec 26 I14): two closed 5-minute bars are contiguous when bar k ends exactly 5 minutes after bar k + 1.</summary>
		public static bool Contiguous(DateTime time, DateTime prevTime) { return time - prevTime == FiveMinutes; }
		/// <summary>Section 3: the true range of bar k; across a gap or the halt (not contiguous) or without a previous close, high - low of bar k.</summary>
		public static double TrueRange5(double high, double low, double prevClose, bool contiguous)
		{
			if (!contiguous || double.IsNaN(prevClose)) return high - low;
			return Math.Max(high, prevClose) - Math.Min(low, prevClose);
		}
		/// <summary>Section 3: the simple mean of AtrLength true ranges; NaN in warm-up (fewer values or a NaN value).</summary>
		public static double MeanAtr(double[] trueRanges)
		{
			if (trueRanges == null || trueRanges.Length < AtrLength) return double.NaN;
			double sum = 0;
			for (int i = 0; i < AtrLength; i++) { if (double.IsNaN(trueRanges[i])) return double.NaN; sum += trueRanges[i]; }
			return sum / AtrLength;
		}

		/// <summary>Section 4 step 2: all N approach bars b1..bN are RTH bars (ET close in (09:30, 16:00]) of the rejection bar's trading day.</summary>
		public static bool ApproachFull(TimeSpan[] closeEt, DateTime[] days, DateTime day0, int n)
		{
			if (n < 1 || closeEt == null || days == null || closeEt.Length < n || days.Length < n) return false;
			for (int k = 0; k < n; k++) if (!IsRthClose(closeEt[k]) || days[k] != day0) return false;
			return true;
		}
		/// <summary>Section 4 step 2 (locked, section 14 item 10): every approach close c1..cN strictly on the near side: long above z.high, short below z.low.</summary>
		public static bool NearSide(int side, double[] closes, int n, double zLow, double zHigh)
		{
			if (closes == null || closes.Length < n || n < 1) return false;
			for (int k = 0; k < n; k++)
			{
				double c = closes[k];
				if (double.IsNaN(c)) return false;
				if (side > 0 ? !(c > zHigh) : !(c < zLow)) return false;
			}
			return true;
		}
		/// <summary>Section 4 step 3 (long; locked, section 14 item 4): c1 &gt; z.high, z.low &lt; l0 &lt; z.high, c0 &gt; z.high (strict, no delta).</summary>
		public static bool GeometryLong(double c1, double l0, double c0, double zLow, double zHigh)
		{
			if (double.IsNaN(c1) || double.IsNaN(l0) || double.IsNaN(c0)) return false;
			return c1 > zHigh && l0 < zHigh && l0 > zLow && c0 > zHigh;
		}
		/// <summary>Section 5a (short): c1 &lt; z.low, z.low &lt; h0 &lt; z.high, c0 &lt; z.low (strict).</summary>
		public static bool GeometryShort(double c1, double h0, double c0, double zLow, double zHigh)
		{
			if (double.IsNaN(c1) || double.IsNaN(h0) || double.IsNaN(c0)) return false;
			return c1 < zLow && h0 > zLow && h0 < zHigh && c0 < zLow;
		}

		/// <summary>Section 4 step 4: mean(h_k - l_k, k = 1..N); NaN when a value is missing.</summary>
		public static double MeanRange(double[] highs, double[] lows, int n)
		{
			if (highs == null || lows == null || n < 1 || highs.Length < n || lows.Length < n) return double.NaN;
			double sum = 0;
			for (int k = 0; k < n; k++) { double r = highs[k] - lows[k]; if (double.IsNaN(r)) return double.NaN; sum += r; }
			return sum / n;
		}
		/// <summary>Section 4 step 4 (strict): meanRange &lt; mult x ATR5 as of b1.</summary>
		public static bool Slow(double meanRange, double atr5, double mult) { return !double.IsNaN(meanRange) && !double.IsNaN(atr5) && meanRange < mult * atr5; }
		/// <summary>Section 4 step 5 (strict): zApp &lt; zMax.</summary>
		public static bool Quiet(double zApp, double zMax) { return !double.IsNaN(zApp) && zApp < zMax; }
		/// <summary>Section 3 (I3): the volume-z ring holds at least ApproachBars x 5 + 6 Data1 values.</summary>
		public static int RingCapacity(int approachBars) { return Math.Max(2, approachBars) * 5 + 6; }
		/// <summary>Section 4 step 5: the Data1 bars covered by the approach, ApproachBars x 5.</summary>
		public static int ZWindowBars(int approachBars) { return approachBars * 5; }

		/// <summary>Section 4 steps 4-5 and 3a: the first-touch judgement. null = passes; "warmup" = ATR5 not valid (cannot be judged); "fast-approach";
		/// "tod-warmup" = not exactly need valid z values; "high-volume". Any non-null result retires the LVN for the day.</summary>
		public static string Judge(double meanRange, double atr5, double slowMult, int zValid, int zNeed, double zApp, double zMax)
		{
			if (double.IsNaN(atr5) || !(atr5 > 0) || double.IsNaN(meanRange)) return "warmup";
			if (!Slow(meanRange, atr5, slowMult)) return "fast-approach";
			if (zValid != zNeed || double.IsNaN(zApp)) return "tod-warmup";
			if (!Quiet(zApp, zMax)) return "high-volume";
			return null;
		}

		/// <summary>Section 4 step 6 (PS-22 locked rule): of the qualifying candidates, the rejected edge nearest c0; if still tied, the wider LVN; an exact
		/// tie on both keeps the earlier one. -1 when none.</summary>
		public static int Pick(double[] edges, double[] widths, double c0)
		{
			int best = -1; double bestDist = double.MaxValue, bestWidth = double.MinValue;
			int n = edges == null || widths == null ? 0 : Math.Min(edges.Length, widths.Length);
			for (int i = 0; i < n; i++)
			{
				double d = Math.Abs(c0 - edges[i]);
				if (d < bestDist || d == bestDist && widths[i] > bestWidth) { best = i; bestDist = d; bestWidth = widths[i]; }
			}
			return best;
		}

		/// <summary>Section 5: the structural stop beyond the LVN's far edge: long z.low - buffer x tick, short z.high + buffer x tick.</summary>
		public static double FarStop(int side, double zLow, double zHigh, int bufferTicks, double tick) { return side > 0 ? zLow - Math.Max(0, bufferTicks) * tick : zHigh + Math.Max(0, bufferTicks) * tick; }
		/// <summary>Cost floor: a stop closer than floorDistance to the entry moves out to it; 0 (no cost row) leaves it unchanged.</summary>
		public static double Widen(int side, double entry, double stop, double floorDistance)
		{
			if (floorDistance > 0 && side * (entry - stop) < floorDistance) return entry - side * floorDistance;
			return stop;
		}
		/// <summary>Section 5: the stop must be at least 1 tick beyond the planned entry (else stop-beyond-entry).</summary>
		public static bool StopOk(int side, double entry, double stop, double tick)
		{
			if (double.IsNaN(entry) || double.IsNaN(stop)) return false;
			return side * (entry - stop) >= tick - 1e-6 * tick;   // GX spec rev 1.4 §4.14.4 item 4: tick-relative tolerance
		}
		/// <summary>Section 5 (locked, section 14 item 5): the developing POC must be at least 1 tick beyond the planned entry (long above, short below), else no-target.</summary>
		public static bool TargetOk(int side, double entry, double poc, double tick)
		{
			if (double.IsNaN(entry) || double.IsNaN(poc) || !(poc > 0)) return false;
			return side * (poc - entry) >= tick - 1e-9;
		}
		/// <summary>Section 4 step 11: LongOnly blocks a short, ShortOnly a long.</summary>
		public static bool SideBlocked(bool longOnly, bool shortOnly, int side) { return longOnly && side < 0 || shortOnly && side > 0; }

		/// <summary>The invalid-input list of StartCalc (an Error line and no trades when not empty). Pairs are (long, short).</summary>
		public static List<string> InputProblems(int sessions, int approachBars, double widthL, double widthS, double slowL, double slowS, double zMaxL, double zMaxS, int bufL, int bufS, int newsExitMinutes)
		{
			var bad = new List<string>();
			if (sessions < 2 || sessions > 60) bad.Add("CompositeSessions(" + sessions.ToString(CultureInfo.InvariantCulture) + ") must be 2..60");
			if (approachBars < 2 || approachBars > 12) bad.Add("ApproachBars(" + approachBars.ToString(CultureInfo.InvariantCulture) + ") must be 2..12");
			if (!(widthL >= 0) || !(widthS >= 0) || double.IsInfinity(widthL) || double.IsInfinity(widthS)) bad.Add("LvnWidthAtrLong / LvnWidthAtrShort must be >= 0");
			if (!(slowL > 0) || !(slowS > 0) || double.IsInfinity(slowL) || double.IsInfinity(slowS)) bad.Add("SlowRangeAtrLong / SlowRangeAtrShort must be > 0");
			if (double.IsNaN(zMaxL) || double.IsNaN(zMaxS) || double.IsInfinity(zMaxL) || double.IsInfinity(zMaxS)) bad.Add("VolZMaxLong / VolZMaxShort must be finite");
			if (bufL < 0 || bufS < 0) bad.Add("StopBufferTicksLong / StopBufferTicksShort must be >= 0");
			if (newsExitMinutes < 0 || newsExitMinutes > 120) bad.Add("NewsExitMinutes(" + newsExitMinutes.ToString(CultureInfo.InvariantCulture) + ") must be 0..120");
			return bad;
		}

		public static string Num(double v) { return double.IsNaN(v) ? "NaN" : v.ToString("0.####", CultureInfo.InvariantCulture); }
		/// <summary>Invariant ET HH:mm (the colon escaped).</summary>
		public static string Hhmm(TimeSpan t) { return t.ToString(@"hh\:mm", CultureInfo.InvariantCulture); }
	}

	/// <summary>Section 3 (I3): a fixed-capacity ring of (Data1 bar close time, TOD Volume z) pairs, capacity &gt;= ApproachBars x 5 + 6. Pure state.</summary>
	internal sealed class _Ps16ZRing
	{
		private readonly DateTime[] m_t;
		private readonly double[] m_z;
		private int m_next, m_count;

		public _Ps16ZRing(int capacity) { int c = Math.Max(1, capacity); m_t = new DateTime[c]; m_z = new double[c]; }

		public int Capacity { get { return m_t.Length; } }
		public int Count { get { return m_count; } }
		public void Clear() { m_next = 0; m_count = 0; }

		public void Push(DateTime time, double z)
		{
			m_t[m_next] = time; m_z[m_next] = z;
			m_next = (m_next + 1) % m_t.Length;
			if (m_count < m_t.Length) m_count++;
		}

		/// <summary>The oldest stored close time (DateTime.MinValue when empty).</summary>
		public DateTime Oldest { get { return m_count == 0 ? DateTime.MinValue : m_t[(m_next - m_count + m_t.Length) % m_t.Length]; } }

		/// <summary>Section 4 step 5: the mean of the valid z values with close time in (fromExclusive, toInclusive]; bars = entries in the window,
		/// valid = non-NaN entries. NaN when none is valid.</summary>
		public double Window(DateTime fromExclusive, DateTime toInclusive, out int bars, out int valid)
		{
			bars = 0; valid = 0; double sum = 0;
			for (int i = 0; i < m_count; i++)
			{
				int k = (m_next - 1 - i + m_t.Length) % m_t.Length;
				DateTime t = m_t[k];
				if (t > fromExclusive && t <= toInclusive)
				{
					bars++;
					if (!double.IsNaN(m_z[k])) { valid++; sum += m_z[k]; }
				}
			}
			return valid > 0 ? sum / valid : double.NaN;
		}
	}

	/// <summary>One closed 5-minute rejection candidate bar b0 and its approach b1..bN (spec 28 section 4 steps 2-5), as read from Data2 and the z ring.</summary>
	internal sealed class _Ps16Bar
	{
		public double C1, L0, H0, C0;
		/// <summary>c1..cN (index 0 = c1).</summary>
		public double[] Closes;
		public int N;
		/// <summary>Step 2: all N approach bars are RTH bars of b0's trading day.</summary>
		public bool ApproachFull;
		public double MeanRange, Atr5, ZApp;
		public int ZValid, ZNeed;
	}

	/// <summary>A touch (or a rejection-geometry bar that fails step 2) of one LVN on one bar, and its outcome (null = passes all filters).</summary>
	internal sealed class _Ps16Touch
	{
		public int Lvn, Side;
		public string Outcome;
		/// <summary>True when this was the LVN's first touch (judged against the filters).</summary>
		public bool First;
	}

	/// <summary>The PS-16 day record (spec 28 section 4 steps 1, 3a, 10): the day's composite LVNs and per-side candidates, the per-LVN touched /
	/// retired marks, and the one attempt per day (both sides together). Pure state.</summary>
	internal sealed class _Ps16Day
	{
		public DateTime Day { get; private set; }
		/// <summary>The day's one attempt was used by a qualifying signal (traded or blocked by a gate, side-off, no-target, stop-beyond-entry or size-0).</summary>
		public bool Used { get; private set; }
		/// <summary>The 09:31 sampling ran (with or without a level).</summary>
		public bool Sampled { get; private set; }
		public bool HasLevels { get; private set; }
		public double[] LvnLow { get; private set; }
		public double[] LvnHigh { get; private set; }
		public bool[] CandLong { get; private set; }
		public bool[] CandShort { get; private set; }
		public bool[] Touched { get; private set; }
		public bool[] Retired { get; private set; }

		private static readonly double[] NoD = new double[0];
		private static readonly bool[] NoB = new bool[0];

		public _Ps16Day() { Reset(); }

		public void Reset()
		{
			Day = DateTime.MinValue; Used = false; Sampled = false; HasLevels = false;
			LvnLow = LvnHigh = NoD; CandLong = CandShort = Touched = Retired = NoB;
		}

		/// <summary>Step 1: a new trading day clears the attempt, the levels and the touched / retired marks; returns true on the change.</summary>
		public bool Roll(DateTime day)
		{
			if (day == Day) return false;
			Reset(); Day = day;
			return true;
		}

		/// <summary>Step 1: the sampling ran but gave no level today (warmup, no-composite, composite-crosses-roll).</summary>
		public void NoLevels() { Sampled = true; HasLevels = false; LvnLow = LvnHigh = NoD; CandLong = CandShort = Touched = Retired = NoB; }

		/// <summary>Step 1: the day's frozen LVNs and per-side candidate sets (width filters), sampled once at 09:31 ET.</summary>
		public void SetLevels(double[] lvnLow, double[] lvnHigh, double widthAtrLong, double widthAtrShort, double atr5)
		{
			Sampled = true; HasLevels = true;
			int n = lvnLow == null || lvnHigh == null ? 0 : Math.Min(lvnLow.Length, lvnHigh.Length);
			LvnLow = new double[n]; LvnHigh = new double[n]; CandLong = new bool[n]; CandShort = new bool[n]; Touched = new bool[n]; Retired = new bool[n];
			for (int i = 0; i < n; i++)
			{
				LvnLow[i] = lvnLow[i]; LvnHigh[i] = lvnHigh[i];
				CandLong[i] = _Ps16Rules.WidthOk(lvnLow[i], lvnHigh[i], widthAtrLong, atr5);
				CandShort[i] = _Ps16Rules.WidthOk(lvnLow[i], lvnHigh[i], widthAtrShort, atr5);
			}
		}

		public int Count(bool[] marks) { int c = 0; if (marks != null) foreach (bool b in marks) if (b) c++; return c; }

		/// <summary>Steps 2, 3, 3a, 4, 5 and 6 on one closed 5-minute bar. Every rejection-geometry bar of a candidate LVN is added to touches with its
		/// outcome: approach-short / approach-not-outside (step 2 fails: not a touch, the LVN stays eligible), lvn-retired (not the first touch), or the
		/// first-touch judgement (null passes; warmup / fast-approach / tod-warmup / high-volume retire the LVN). Returns the index into touches of the
		/// picked qualifying signal (nearest rejected edge to c0, then the wider LVN), or -1. Does not use the day; the caller calls Spend.</summary>
		public int Evaluate(_Ps16Bar b, double slowLong, double slowShort, double zMaxLong, double zMaxShort, List<_Ps16Touch> touches)
		{
			touches.Clear();
			if (!HasLevels || b == null) return -1;
			for (int i = 0; i < LvnLow.Length; i++)
			{
				for (int s = 0; s < 2; s++)
				{
					int side = s == 0 ? +1 : -1;
					if (side > 0 ? !CandLong[i] : !CandShort[i]) continue;
					bool geo = side > 0 ? _Ps16Rules.GeometryLong(b.C1, b.L0, b.C0, LvnLow[i], LvnHigh[i]) : _Ps16Rules.GeometryShort(b.C1, b.H0, b.C0, LvnLow[i], LvnHigh[i]);
					if (!geo) continue;
					var t = new _Ps16Touch { Lvn = i, Side = side };
					touches.Add(t);
					if (!b.ApproachFull) { t.Outcome = "approach-short"; continue; }
					if (!_Ps16Rules.NearSide(side, b.Closes, b.N, LvnLow[i], LvnHigh[i])) { t.Outcome = "approach-not-outside"; continue; }
					if (Touched[i]) { t.Outcome = "lvn-retired"; continue; }
					Touched[i] = true; t.First = true;
					t.Outcome = _Ps16Rules.Judge(b.MeanRange, b.Atr5, side > 0 ? slowLong : slowShort, b.ZValid, b.ZNeed, b.ZApp, side > 0 ? zMaxLong : zMaxShort);
					if (t.Outcome != null) Retired[i] = true;
				}
			}
			var idx = new List<int>(); var edges = new List<double>(); var widths = new List<double>();
			for (int k = 0; k < touches.Count; k++)
			{
				_Ps16Touch t = touches[k];
				if (t.Outcome != null) continue;
				idx.Add(k); edges.Add(t.Side > 0 ? LvnHigh[t.Lvn] : LvnLow[t.Lvn]); widths.Add(LvnHigh[t.Lvn] - LvnLow[t.Lvn]);
			}
			int p = _Ps16Rules.Pick(edges.ToArray(), widths.ToArray(), b.C0);
			return p < 0 ? -1 : idx[p];
		}

		/// <summary>Step 10: uses the day (a qualifying signal, traded or blocked).</summary>
		public void Spend() { Used = true; }
	}
}

#if !PS16_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _PS_16_LVNSlowApproach : _VolumeProfileFuturesBase
	{
		// Spec 28 section 8.1: typed nested enum.
		public enum ESide { Both, LongOnly, ShortOnly }   // default Both

		private const string ID = "PS-16";
		private const string RulesVersion = "spec28-rev1.2";

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public ESide Side { get; set; }
		[Input] public int CompositeSessions { get; set; }
		[Input] public double LvnWidthAtrLong { get; set; }
		[Input] public double LvnWidthAtrShort { get; set; }
		[Input] public int ApproachBars { get; set; }
		[Input] public double SlowRangeAtrLong { get; set; }
		[Input] public double SlowRangeAtrShort { get; set; }
		[Input] public double VolZMaxLong { get; set; }
		[Input] public double VolZMaxShort { get; set; }
		[Input] public int StopBufferTicksLong { get; set; }
		[Input] public int StopBufferTicksShort { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		public _PS_16_LVNSlowApproach(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Side = ESide.Both; CompositeSessions = 5;
			LvnWidthAtrLong = 0; LvnWidthAtrShort = 0;
			ApproachBars = 6;
			SlowRangeAtrLong = 0.7; SlowRangeAtrShort = 0.7;
			VolZMaxLong = 0; VolZMaxShort = 0;
			StopBufferTicksLong = 1; StopBufferTicksShort = 1;
			NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "PS"; } }

		private IOrderMarket m_le, m_se;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_invalid, m_cfgLogged, m_floorResolved, m_levelLogged;
		private int m_floorTicks;
		private readonly _Ps16Day m_st = new _Ps16Day();
		private _Ps16ZRing m_ring = new _Ps16ZRing(_Ps16Rules.RingCapacity(6));
		private readonly List<_Ps16Touch> m_touches = new List<_Ps16Touch>();
		private DateTime m_last5 = DateTime.MinValue;
		private double m_h5, m_l5, m_c5, m_prev5;

		// The day's composite facts, for the LEVEL line and the level skip key.
		private int m_completed;
		private bool m_hasComp, m_crossesRoll;
		private string m_levelSkip;

		// A market entry was sent on the previous bar (the unfilled check drops the GX arm; section 4 step 9, I1).
		private bool m_sent;

		// Trade state.
		private bool m_inTrade;
		private int m_side, m_tradeQty;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR, m_target;

		protected override void Create()
		{
			base.Create();
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   // Composite(1, n) merges completed Own RTH profiles; RthProfile() is the developing RTH profile
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			TodMetrics = ETodMetric.Volume; TodBucketMinutes = 0; TodSessions = 20; TodMinSessions = 10;   // spec 28 section 3: M-TOD Volume, one bucket per Data1 minute (A2-51:193)
			GxOrderPrefix = "PS16"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650)
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "PS16LE", EOrderAction.Buy));
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "PS16SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			HtfStreams = new[] { 2 };
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   /* Analyst MC17 (A2-13): DevelopingSource is an [Input]; the chart's saved value replaces the Create() value, so re-apply it */ DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _Ps16Rules.InputProblems(CompositeSessions, ApproachBars, LvnWidthAtrLong, LvnWidthAtrShort, SlowRangeAtrLong, SlowRangeAtrShort, VolZMaxLong, VolZMaxShort,
				StopBufferTicksLong, StopBufferTicksShort, NewsExitMinutes);
			if (bad.Count > 0)
			{
				m_invalid = true;
				trace(ETraceLevel.Error, ID + " Error: invalid inputs, no trades this run: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_invalid = false; m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false; m_levelLogged = false;
			m_st.Reset(); m_last5 = DateTime.MinValue; m_h5 = m_l5 = m_c5 = m_prev5 = double.NaN;
			m_ring = new _Ps16ZRing(_Ps16Rules.RingCapacity(Math.Min(12, Math.Max(2, ApproachBars))));   // I3: >= ApproachBars x 5 + 6
			m_touches.Clear();
			m_completed = 0; m_hasComp = m_crossesRoll = false; m_levelSkip = null;
			m_sent = false;
			resetTrade();
		}

		private void resetTrade()
		{
			m_inTrade = false; m_side = 0; m_tradeQty = 0;
			m_fill = 0; m_mfe = 0; m_mae = 0; m_oneR = 0; m_target = double.NaN;
		}

		// Coder 2026-11-22 (Analyst native retest of #152: entries filled after the flat-by cutoff): no entry order is sent on or after
		// the cutoff bar (session end minus 5 minutes, early-close aware) until 18:00 ET; an order sent on that bar would fill after the cutoff.
		// Coder 2026-11-22 (owner 22:50 CT): catalogue 2.1 "no new entries after 15:30" as the NoEntryMinutesBeforeFlat input (default 25; 0 = off).
		private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }   // #146 date-aware cutoff

		/// <summary>Intra-bar order (spec 28 section 4, PS-19:505-517): (1) GxMinutesToNews and exitBar; (2) the Data2 guard before any HtfClosedBar(2, ...);
		/// (3) this Data1 bar's TOD Volume z into the ring and the one new-5-minute-bar flag; (4) the 09:31 levels, then the setup and the entry.</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();
			DateTime day = tradingDayKey(Bars.Time[0]);
			if (m_st.Roll(day)) newDay();
			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos);
			if (pos != 0) track();
			GxMinutesToNews = minutesToNews();
			exitBar();
			if (pos != 0) afterExitBar();
			else
			{
				if (m_inTrade) onFlat();
				dropUnfilled();
			}
			if (m_invalid) return;
			if (!IsExist(2)) { logMissingData("Data2"); return; }
			pushZ();
			bool fresh = newSignalBar();
			sampleLevels(day);
			if (pos != 0) return;   // section 4 step 8: no entry while a position is open
			if (fresh) signalBar(day);
		}

		/// <summary>A market entry sent on the previous bar and still flat: filled and stopped on its fill bar (GX already dropped the arm), or not
		/// filled at all (e.g. the Portfolio Trader MM refused it). An unfilled entry must not leave GX armed while flat (section 4 step 9, I1; PS-19:514).</summary>
		private void dropUnfilled()
		{
			if (!m_sent) return;
			m_sent = false;
			if (GxArmed) { exitDisarm(); logSkip("unfilled", "the market entry sent on the previous bar did not fill: GX arm dropped (the day stays used)"); }
		}

		/// <summary>Section 4 step 1: the first Data1 bar of a new trading day clears the attempt, the touched / retired marks (m_st.Roll), m_sent and
		/// the levels (sampled again at 09:31 ET).</summary>
		private void newDay()
		{
			m_levelLogged = false;
			if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
			m_sent = false;
			m_completed = 0; m_hasComp = false; m_crossesRoll = false; m_levelSkip = null;
		}

		/// <summary>Section 4 step 1 (spec 26 I2): the levels are sampled once per trading day on the first closed Data1 bar with ET close strictly after
		/// 09:30, and only when CompositeSessions completed non-partial RTH Own profiles exist (Composite() would otherwise merge fewer sessions).</summary>
		private void sampleLevels(DateTime day)
		{
			if (m_st.Sampled) return;
			if (!_Ps16Rules.IsSampleBar(ToEastern(Bars.Time[0]).TimeOfDay)) return;
			m_completed = 0; m_hasComp = false; m_crossesRoll = false;
			try { m_completed = migrationProfiles(1, CompositeSessions).Count; } catch (Exception) { m_completed = 0; }   // OwnCompletedProfiles(n), partial sessions removed
			VpExtra comp = null;
			if (m_completed >= CompositeSessions) { try { comp = Composite(1, CompositeSessions); } catch (Exception) { comp = null; } }
			m_hasComp = comp != null;
			m_crossesRoll = m_hasComp && comp.crossesRoll;
			m_levelSkip = _Ps16Rules.LevelSkip(m_completed, CompositeSessions, m_hasComp, m_crossesRoll);
			double atr = double.NaN;
			if (m_levelSkip == null && _Ps16Rules.WidthNeedsAtr(LvnWidthAtrLong, LvnWidthAtrShort))
			{
				atr = atr5(0);
				if (double.IsNaN(atr)) m_levelSkip = "warmup";   // a width input above 0 needs a valid ATR5 at the sampling bar
			}
			if (m_levelSkip != null) { m_st.NoLevels(); logLevel(day, atr); return; }
			int n = comp.lvns.Count;
			double[] lo = new double[n], hi = new double[n];
			for (int i = 0; i < n; i++) { lo[i] = comp.lvns[i].low; hi[i] = comp.lvns[i].high; }
			m_st.SetLevels(lo, hi, LvnWidthAtrLong, LvnWidthAtrShort, atr);
			logLevel(day, atr);
		}

		// ---- the signal stream ----

		/// <summary>Section 3: this closed Data1 bar's TOD Volume z (NaN until TodMinSessions full sessions) with its close time, every closed bar.</summary>
		private void pushZ()
		{
			_TodNormaliser tod = TodNormaliser;
			m_ring.Push(Bars.Time[0], tod != null ? tod.Z(ETodMetric.Volume) : double.NaN);
		}

		/// <summary>True once per new closed 5-minute Data2 bar; caches its high, low, close and the previous closed close (M-MTF closed-bar rule).</summary>
		private bool newSignalBar()
		{
			if (BarsOfData(2).CurrentBar < 3) return false;
			DateTime t5, tp; double o5, h5, l5, c5, v5, op, hp, lp, cp, vp;
			HtfClosedBar(2, 0, out t5, out o5, out h5, out l5, out c5, out v5);
			if (t5 == m_last5) return false;
			HtfClosedBar(2, 1, out tp, out op, out hp, out lp, out cp, out vp);
			m_last5 = t5; m_h5 = h5; m_l5 = l5; m_c5 = c5; m_prev5 = cp;
			return true;
		}

		/// <summary>Section 3: mean true range of the 14 CLOSED 5-minute bars from closed bar start (0 = the latest; 1 = as of b1), simple mean, NaN in
		/// warm-up. A true range whose bar k and bar k + 1 are not exactly 5 minutes apart (a gap or the halt) uses high - low of bar k (spec 26 I14).</summary>
		private double atr5(int start)
		{
			int n = _Ps16Rules.AtrLength;
			if (BarsOfData(2).CurrentBar < start + n + 2) return double.NaN;
			double[] tr = new double[n];
			for (int k = 0; k < n; k++)
			{
				DateTime t, t1; double o, h, l, c, v, o1, h1, l1, pc, v1;
				HtfClosedBar(2, start + k, out t, out o, out h, out l, out c, out v);
				HtfClosedBar(2, start + k + 1, out t1, out o1, out h1, out l1, out pc, out v1);
				tr[k] = _Ps16Rules.TrueRange5(h, l, pc, _Ps16Rules.Contiguous(t, t1));
			}
			return _Ps16Rules.MeanAtr(tr);
		}

		/// <summary>Section 4 steps 2-5: b0 (the new closed 5-minute bar) and its approach b1..bN read through HtfClosedBar(2, ...); the volume z window
		/// is the Data1 bars with close time in (close(bN) - 5 minutes, close(b1)].</summary>
		private _Ps16Bar readBar(DateTime day0)
		{
			int n = ApproachBars;
			var b = new _Ps16Bar { C1 = m_prev5, L0 = m_l5, H0 = m_h5, C0 = m_c5, N = n, Closes = new double[n], ZNeed = _Ps16Rules.ZWindowBars(n) };
			double[] hs = new double[n], ls = new double[n];
			TimeSpan[] et = new TimeSpan[n]; DateTime[] days = new DateTime[n];
			DateTime tFirst = DateTime.MinValue, tLast = DateTime.MinValue;
			bool enough = BarsOfData(2).CurrentBar >= n + 2;
			for (int k = 0; k < n; k++)
			{
				if (!enough) { b.Closes[k] = double.NaN; hs[k] = ls[k] = double.NaN; days[k] = DateTime.MinValue; continue; }
				DateTime t; double o, h, l, c, v;
				HtfClosedBar(2, k + 1, out t, out o, out h, out l, out c, out v);
				b.Closes[k] = c; hs[k] = h; ls[k] = l; et[k] = ToEastern(t).TimeOfDay; days[k] = tradingDayKey(t);
				if (k == 0) tFirst = t;
				tLast = t;
			}
			b.ApproachFull = enough && _Ps16Rules.ApproachFull(et, days, day0, n);
			b.MeanRange = _Ps16Rules.MeanRange(hs, ls, n);
			b.Atr5 = atr5(1);   // ATR5 as of b1: the rejection bar's own range is outside both the approach mean and the ATR
			int bars = 0, valid = 0;
			b.ZApp = enough ? m_ring.Window(tLast - _Ps16Rules.FiveMinutes, tFirst, out bars, out valid) : double.NaN;
			if (!enough) valid = 0;
			b.ZValid = valid;
			return b;
		}

		private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }   // spec 28 section 4 step 8 / section 7 (PS-02:893)

		/// <summary>The entry gates of spec 28 section 4 step 8 (roll window, EventBlackout, news window, cut-off): null when open, else the skip key.</summary>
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
			if (key == "event-blackout") return "tier-1 blackout -2/+10 at " + _Ps16Rules.Hhmm(et) + " ET";
			if (key == "news") return "minutesTo(" + _Ps16Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + ")";
			return "bar " + _Ps16Rules.Hhmm(et) + " ET at or after the entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + ")";
		}

		// ---- signal and entry (spec 28 sections 4, 5, 5a) ----

		private void signalBar(DateTime day)
		{
			TimeSpan et5 = ToEastern(m_last5).TimeOfDay;
			if (!_Ps16Rules.IsRthClose(et5) || tradingDayKey(m_last5) != day) return;   // b0 is a closed RTH 5-minute bar of today (ET close in (09:30, 16:00])
			if (!m_st.Sampled) return;
			if (!m_st.HasLevels) return;   // no level today (the level skip line was written once at sampling)
			_Ps16Bar b = readBar(day);
			int pick = m_st.Evaluate(b, SlowRangeAtrLong, SlowRangeAtrShort, VolZMaxLong, VolZMaxShort, m_touches);
			for (int k = 0; k < m_touches.Count; k++) touchLine(m_touches[k], b, et5);
			if (pick < 0) return;
			if (!_Ps16Rules.PastOpeningBlock(et5)) return;   // section 4 step 7: always met (the first b0 closes at 10:05 with ApproachBars 6)
			_Ps16Touch t = m_touches[pick];
			int side = t.Side;
			double zLow = m_st.LvnLow[t.Lvn], zHigh = m_st.LvnHigh[t.Lvn], edge = side > 0 ? zHigh : zLow;
			if (m_st.Used) { logSkip("attempt-used", "side(" + side + ") close(" + _Ps16Rules.Num(m_c5) + ") rejects LVN edge(" + _Ps16Rules.Num(edge) + ") at " + _Ps16Rules.Hhmm(et5) + " ET: the day's attempt was already used (one attempt per day, both sides together)"); return; }
			m_st.Spend();   // locked, section 14 item 6 / step 10: a qualifying signal uses the day, traded or blocked
			double tick = orderTick();
			double entry = m_c5;
			bool lng = side > 0;   // GX spec rev 1.4 §4.14.4 steps 2, 3 and 5 (the market entry is the 5-minute close, a bar price on the grid): stops and target away from it
			double structural = roundPx(EPriceRole.Stop, lng, _Ps16Rules.FarStop(side, zLow, zHigh, side > 0 ? StopBufferTicksLong : StopBufferTicksShort, tick));
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, lng, _Ps16Rules.Widen(side, entry, structural, m_floorTicks * tick));
			double poc = double.NaN;
			try { VpExtra dev = RthProfile(); if (dev != null) poc = dev.poc; } catch (Exception) { poc = double.NaN; }
			poc = roundPx(EPriceRole.Target, lng, poc);   // the developing-POC target away from the entry (NaN stays NaN)
			var ctx = new Dictionary<string, string> { { "lvnLow", _Ps16Rules.Num(zLow) }, { "lvnHigh", _Ps16Rules.Num(zHigh) }, { "compositeSessions", CompositeSessions.ToString(CultureInfo.InvariantCulture) },
				{ "rangeMean", _Ps16Rules.Num(b.MeanRange) }, { "atr5", _Ps16Rules.Num(b.Atr5) }, { "zApp", _Ps16Rules.Num(b.ZApp) }, { "target", _Ps16Rules.Num(poc) }, { "close5", _Ps16Rules.Hhmm(et5) } };
			if (journalOn()) trace(ETraceLevel.Journal, ID + " SIGNAL side(" + side + ") time(" + _Ps16Rules.Hhmm(et5) + ") close(" + _Ps16Rules.Num(m_c5) + ") stop(" + _Ps16Rules.Num(widened) + ") target(" + _Ps16Rules.Num(poc)
				+ ") lvnLow(" + _Ps16Rules.Num(zLow) + ") lvnHigh(" + _Ps16Rules.Num(zHigh) + ")");
			if (_Ps16Rules.SideBlocked(Side == ESide.LongOnly, Side == ESide.ShortOnly, side)) { logSkip("side-off", "Side(" + Side + ") blocks side(" + side + "): the day is used (I6)"); signal(side, entry, widened, ctx, false); return; }
			string g = gateKey(day);
			if (g != null) { logSkip(g, "side(" + side + ") " + gateDetail(g, day) + ": the day is used"); signal(side, entry, widened, ctx, false); return; }
			if (!_Ps16Rules.TargetOk(side, entry, poc, tick)) { logSkip("no-target", "side(" + side + ") entry(" + _Ps16Rules.Num(entry) + ") developing RTH POC(" + _Ps16Rules.Num(poc) + ") not at least 1 tick " + (side > 0 ? "above" : "below") + " the entry: the day is used"); signal(side, entry, widened, ctx, false); return; }
			// GX spec rev 1.4 §4.14.4 step 4: StopOk on the rounded structural stop before the widened-stop check
			if (!_Ps16Rules.StopOk(side, entry, structural, tick))
			{
				double bpvS = 0; try { bpvS = Bars.Info.BigPointValue; } catch (Exception) { }
				logSkip("stop-beyond-entry", "side(" + side + ") entry(" + _Ps16Rules.Num(entry) + ") structuralStop(" + _Ps16Rules.Num(structural) + ") not at least 1 tick beyond the entry"
					+ (double.IsNaN(structural) || double.IsInfinity(structural) ? " risk$/ct(n/a: no stop)" : !(side * (entry - structural) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _Ps16Rules.Num(Math.Abs(entry - structural) * bpvS) + ")") + ": the day is used");
				signal(side, entry, widened, ctx, false); return;
			}
			if (!_Ps16Rules.StopOk(side, entry, widened, tick)) { double bpvS = 0; try { bpvS = Bars.Info.BigPointValue; } catch (Exception) { } logSkip("stop-beyond-entry", "side(" + side + ") entry(" + _Ps16Rules.Num(entry) + ") stop(" + _Ps16Rules.Num(widened) + ") not at least 1 tick beyond the entry" + (double.IsNaN(widened) || double.IsInfinity(widened) ? " risk$/ct(n/a: no stop)" : !(side * (entry - widened) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _Ps16Rules.Num(Math.Abs(entry - widened) * bpvS) + ")") + ": the day is used"); signal(side, entry, widened, ctx, false); return; }
			marketEntry(side, entry, structural, widened, poc, ctx);
		}

		/// <summary>Section 4 step 9: every gate, no-target, stop-beyond-entry and the sizer (q &gt;= 1) are checked before exitPlan; exitPlan runs in the
		/// same CalcBar as the market Send with c0 as the planned entry; an entry not sent after exitPlan drops the GX arm; m_sent is set on send.</summary>
		private void marketEntry(int side, double entry, double structural, double widened, double target, Dictionary<string, string> ctx)
		{
			int q = proposeSize(side, entry, structural, widened);
			if (q < 1) { sizeZero(side, entry, widened); signal(side, entry, widened, ctx, false); return; }
			IOrderMarket order = side > 0 ? m_le : m_se;
			if (order == null || !entryOpen()) { logSkip("entry-cutoff", "side(" + side + ") no entry order or the cut-off closed: the day is used"); signal(side, entry, widened, ctx, false); return; }
			configureGx(entry, target);
			ExitMarket mkt = market(structural);
			string name = side > 0 ? "PS16LE" : "PS16SE";
			double gxStop = exitPlan(side > 0, entry, structural, q, mkt, name);
			if (double.IsNaN(gxStop)) { if (GxArmed) exitDisarm(); logSkip("stop-beyond-entry", "side(" + side + ") GX exitPlan rejected the plan (entry " + _Ps16Rules.Num(entry) + ", stop " + _Ps16Rules.Num(structural) + "): the day is used"); signal(side, entry, widened, ctx, false); return; }
			bool open = entryOpen();
			if (side > 0) (entryOpen() ? m_le : null)?.Send(q);
			else (entryOpen() ? m_se : null)?.Send(q);
			if (!open) { exitDisarm(); logSkip("entry-cutoff", "side(" + side + ") the entry was not sent after exitPlan: GX arm dropped (the day is used)"); signal(side, entry, widened, ctx, false); return; }
			m_sent = true;
			m_target = target;
			armed(name, side, entry, structural, gxStop, target, q, ctx);
		}

		// ---- GX (spec 28 section 5) ----

		private void configureGx(double entry, double target)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = ETargetMode.SingleTarget; GxConfig.T1Value = 0;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			GxConfig.FinalTargetValue = Math.Abs(target - entry);   // the developing RTH POC read on the signal bar, frozen (locked, section 14 item 5)
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = -1;   // the default flat-by (GX resolves -1 from the regular session: 15:55 ET, early-close aware); no overnight hold
			GxConfig.MaxHoldDays = 0;
			GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;
			GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;   // a no-op under SingleTarget, set for consistency (section 5)
			GxConfig.NewsExitMinutes = NewsExitMinutes;
			GxConfig.ExitControl = EExitControl.None;
		}

		private ExitMarket market(double structural)
		{
			ExitMarket mkt = new ExitMarket();
			mkt.Tick = orderTick(); mkt.FloorTicks = m_floorTicks;
			try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			mkt.EntryStop = structural; mkt.SignalLow = m_l5; mkt.SignalHigh = m_h5;   // the qualifying closed 5-minute rejection bar
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);   // Data1 minutes: GX steps on every closed Data1 bar (flat-by cutoff, news window)
			return mkt;
		}

		// ---- position ----

		private void onFill(int pos)
		{
			m_inTrade = true;
			m_sent = false;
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
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			double rDollars = m_oneR * bpv * Math.Max(1, m_tradeQty);
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Ps16Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") target(" + _Ps16Rules.Num(m_target) + ") plannedR$(" + _Ps16Rules.Num(rDollars) + ") pnl$(" + _Ps16Rules.Num(pnl) + ")");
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

		// ---- logging ----

		/// <summary>Section 9: the TOUCH line (Verbose) for every rejection-geometry bar, whether or not the filters pass, and the rate-limited skip
		/// line for a touch that is not a signal (approach-short, approach-not-outside, lvn-retired, warmup, fast-approach, tod-warmup, high-volume).</summary>
		private void touchLine(_Ps16Touch t, _Ps16Bar b, TimeSpan et5)
		{
			double zLow = m_st.LvnLow[t.Lvn], zHigh = m_st.LvnHigh[t.Lvn];
			string detail = "side(" + t.Side + ") time(" + _Ps16Rules.Hhmm(et5) + ") lvnLow(" + _Ps16Rules.Num(zLow) + ") lvnHigh(" + _Ps16Rules.Num(zHigh) + ") c1(" + _Ps16Rules.Num(b.C1) + ") "
				+ (t.Side > 0 ? "l0(" + _Ps16Rules.Num(b.L0) + ")" : "h0(" + _Ps16Rules.Num(b.H0) + ")") + " c0(" + _Ps16Rules.Num(b.C0) + ") rangeMean(" + _Ps16Rules.Num(b.MeanRange) + ") atr5(" + _Ps16Rules.Num(b.Atr5)
				+ ") slowMax(" + _Ps16Rules.Num((t.Side > 0 ? SlowRangeAtrLong : SlowRangeAtrShort) * b.Atr5) + ") zApp(" + _Ps16Rules.Num(b.ZApp) + ") zValid(" + b.ZValid + "/" + b.ZNeed + ") zMax(" + _Ps16Rules.Num(t.Side > 0 ? VolZMaxLong : VolZMaxShort) + ")";
			if (traceOn(ETraceLevel.Verbose)) trace(ETraceLevel.Verbose, ID + " TOUCH " + detail + " first(" + t.First + ") outcome(" + (t.Outcome ?? "signal") + ")");
			if (t.Outcome == null) return;
			string why;
			if (t.Outcome == "approach-short") why = "not all " + b.N + " approach bars are RTH 5-minute bars of today: not a touch, the LVN stays eligible";
			else if (t.Outcome == "approach-not-outside") why = "an approach close is not strictly on the near side of the LVN: not a touch, the LVN stays eligible";
			else if (t.Outcome == "lvn-retired") why = "not the LVN's first touch today (first touch only, section 14 item 9)";
			else if (t.Outcome == "warmup") why = "ATR5 as of b1 not valid: the first touch cannot be judged, the LVN is retired for the day";
			else if (t.Outcome == "fast-approach") why = "mean approach range not below SlowRangeAtr x ATR5: the LVN is retired for the day";
			else if (t.Outcome == "tod-warmup") why = "not exactly " + b.ZNeed + " valid TOD Volume z values: the LVN is retired for the day";
			else why = "approach volume z not below VolZMax: the LVN is retired for the day";
			logSkip(t.Outcome, detail + " " + why);
		}

		private void armed(string name, int side, double entry, double structural, double widened, double target, int q, Dictionary<string, string> ctx)
		{
			ctx["target"] = _Ps16Rules.Num(target);
			signal(side, entry, widened, ctx, true);
			if (!journalOn()) return;
			journalArm(name, entry, widened, target, ctx);
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			trace(ETraceLevel.Journal, ID + " ARM " + name + " side(" + side + ") entry(" + _Ps16Rules.Num(entry) + ") stop(" + _Ps16Rules.Num(structural) + ") widenedStop(" + _Ps16Rules.Num(widened) + ") target(" + _Ps16Rules.Num(target)
				+ ") qty(" + q + ") R$(" + _Ps16Rules.Num(q * Math.Abs(entry - widened) * bpv) + ") floorTicks(" + m_floorTicks + ")");
		}

		private void sizeZero(int side, double entry, double widened)
		{
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			logSkip("size-0", "side(" + side + ") entry(" + _Ps16Rules.Num(entry) + ") widenedStop(" + _Ps16Rules.Num(widened) + ") risk$/ct(" + _Ps16Rules.Num(Math.Abs(entry - widened) * bpv) + ") RiskPct(" + _Ps16Rules.Num(RiskPct) + ") (see the SIZE line for the binding cap): the day is used");
		}

		private void signal(int side, double price, double stop, Dictionary<string, string> ctx, bool taken)
		{
			logSignal(ID, side, price, double.IsNaN(stop) ? price : stop, ctx, taken);
		}

		/// <summary>Once per session, at the 09:31 sampling: the LEVEL line and the level skip key when the day has no level.</summary>
		private void logLevel(DateTime day, double atr)
		{
			if (m_levelLogged) return;
			m_levelLogged = true;
			if (m_levelSkip != null) logSkip(m_levelSkip, "no level today: completed(" + m_completed + ") compositeSessions(" + CompositeSessions + ") composite(" + (m_hasComp ? "yes" : "none") + ") crossesRoll(" + m_crossesRoll + ") atr5(" + _Ps16Rules.Num(atr) + ")");
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " LEVEL day(" + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ") compositeSessions(" + CompositeSessions + ") completed(" + m_completed + ") lvns(" + m_st.LvnLow.Length
				+ ") candidatesLong(" + m_st.Count(m_st.CandLong) + ") candidatesShort(" + m_st.Count(m_st.CandShort) + ") crossesRoll(" + m_crossesRoll + ") atr5(" + _Ps16Rules.Num(atr) + ") level(" + (m_levelSkip ?? "ok") + ")");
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
			ensureFloor();   // the CFG line reports the floor; an unknown floor throws here, on the first closed bar
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") compositeSessions(" + CompositeSessions + ") approachBars(" + ApproachBars + ") slowRangeAtr(" + _Ps16Rules.Num(SlowRangeAtrLong) + "/" + _Ps16Rules.Num(SlowRangeAtrShort)
				+ ") volZMax(" + _Ps16Rules.Num(VolZMaxLong) + "/" + _Ps16Rules.Num(VolZMaxShort) + ") lvnWidthAtr(" + _Ps16Rules.Num(LvnWidthAtrLong) + "/" + _Ps16Rules.Num(LvnWidthAtrShort) + ") stopBufferTicks(" + StopBufferTicksLong + "/" + StopBufferTicksShort
				+ ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ") tod(Volume, sessions " + TodSessions + ", min " + TodMinSessions + ", bucket 1) ring(" + m_ring.Capacity + ") session(flat-by 15:55 ET, cut-off " + NoEntryMinutesBeforeFlat
				+ " min) newsExitMin(" + (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off") + ") sizing(" + SizingMode + " risk " + _Ps16Rules.Num(RiskPct) + ") family(" + PortfolioFamily + ")");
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
