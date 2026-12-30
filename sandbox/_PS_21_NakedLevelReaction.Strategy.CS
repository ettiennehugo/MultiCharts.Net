// ## 1. Identity
// Catalogue ID: PS-21
// ID mapping: PS-21 -> _PS_21_NakedLevelReaction.Strategy.CS (class _PS_21_NakedLevelReaction).
// Name: PS-21 first touch of the nearest naked POC, VAH or VAL, with a confirming 5-minute rejection
// Header version: 2
// Rules version: specs/strategies/32-ps-21-naked-level-first-touch.md Rev 1.3 (locked 2026-12-27). Full-spec rebuild in place of the 2026-11-15 sandbox port.
// Study class: _PS_21_NakedLevelReaction
// File: sandbox/_PS_21_NakedLevelReaction.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/32-ps-21-naked-level-first-touch.md Rev 1.3 (catalogue PS-21; Keller B1 card 3.4 nPOCs, Dale OF #5 unfinished business; catalogue sections 2.1-2.3).
// Taken from the source: the naked POC (or VAH / VAL) of the last MaxAgeSessions (20) completed non-partial Own RTH profiles, kept naked by host-side incremental tracking keyed by (sessionKey, levelKind) with a post-RTH bar buffer replayed at registration, the nearest naked level to the previous Data1 close (side from the approach), the first touch within delta = max(2 ticks, 0.10 x ATR5) on a Data1 bar with ET close from 09:45 to the entry cut-off, the first closed 5-minute bar at or after the touch closing strictly back on the approach side, a market entry next bar, the stop 1 tick beyond the level (cost-floored), a 1 R target, flat by 15:55 ET; a touched level is used up for good.
// Research assumption: none beyond the locked spec. The port's Ps21Config, MC session profiles (RecentCompletedProfiles, IsNakedPoc / IsNakedVah / IsNakedVal), the raw-price used set, the 1-tick touch, the 4-tick stop and the host exit orders are replaced by this rebuild; the file and class name are kept (spec 32 section 14 item 9).
//
// ## 3. Hypothesis
// Mechanism: Keller ranks naked POCs as targets only; this host tests whether the reaction at the first touch of a naked POC / VAH / VAL, confirmed by a 5-minute rejection close, has value. A hypothesis; the catalogue expects a null (kept as a control for EX-02).
// Link: specs/strategies/32-ps-21-naked-level-first-touch.md section 1. Kill: not better than distance-matched fake levels (K-FL, section 10). Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: flat, no pending touch and no pending entry, on a closed Data1 bar with ET close in [TouchStartHHMM (09:45), 16:00] and the entry cut-off open: the candidate levels are the naked, unused levels (Poc, or Vah and Val) of the tracked profiles that are in age and not roll-excluded; the nearest to Bars.Close[1] is chosen (ties: the newer profile, then Poc, Vah, Val). Long when Bars.Close[1] > lv: a touch is Bars.Low[0] <= lv + delta (short mirrors: Bars.High[0] >= lv - delta). The touch uses the level up and opens a pending touch. The first closed 5-minute Data2 bar with time >= the touch bar time (including the 5-minute bar the touch bar closes) confirms when its close is strictly beyond the level on the approach side (long c5 > lv); otherwise the touch is discarded (no-rejection).
// Management: none by the host. GX holds the stop, the single 1 R target and the flat-by exit; no break-even, no trail, no adds.
// Exit: GX stop PS21LS / PS21SS, target PS21LT / PS21ST at TargetR x R from the planned entry (R = planned entry - widened stop), flat by 15:55 ET (PS21LX / PS21SX); a news exit when NewsExitMinutes > 0.
// The host sends no exit order of its own; exitPlan is called in the same CalcBar as the entry Send, with Bars.Close[0] of the rejection bar as the planned entry.
//
// ## 5. Timing
// Signal evaluated: closed bars only. CalcBar returns unless Bars.Status is EBarState.Close. Touches are tested on closed Data1 bars; the rejection on closed 5-minute Data2 bars read through HtfClosedBar(2, ...).
// Order sent: market next bar PS21LE / PS21SE on the Data1 bar that sees the confirming 5-minute close.
// Can fill: the next Data1 bar. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: no daily cap; each level trades at most once (its first touch, confirmed or not). A level touched while a position is open, a market entry is pending or another touch is pending is also used up (touch-while-busy, spec 32 G10a). Several levels may trade on one day, one position at a time.
// Same session after a stop: yes, on another level's first touch.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; @NQ, @GC and @CL as replication (MiniPC dxFeed has no 2024 one-minute @CL / @GC history). Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 5-minute. Data3 = 1-day (AdvDataStream = 3).
// Data1: @ES 1-minute, dxFeed continuous unadjusted, 24h Globex template (the Own RTH profiles, the naked tracking, the touches). Tests use data through 2024-12-31 only.
// Data2: @ES 5-minute, same symbol and template (the rejection bar and ATR5). MultiCharts' own Volume Profile is not needed.
// Further series: Data3 = @ES 1-day for ThreeCap; the research chart sets AdvDataStream = 3 (the input default stays 0 = not set).
// Warmup: one completed non-partial Own RTH profile for a level; 15 closed 5-minute bars for ATR5.
//
// ## 9. Entry and filters
// All of these must be true: a tracked naked, unused level in age and not roll-excluded, the touch window (ET close >= TouchStartHHMM, <= 16:00, entry cut-off open), a valid ATR5, the touch, the first closed 5-minute bar at or after the touch closing strictly back on the approach side before the entry cut-off, the Side input allows the side, not a roll-window day (IsRollWindow(day) || rollOn(1)), no EventBlackout, not inside the NewsExitMinutes window, a stop at least 1 tick beyond the entry, and a sizer q of at least 1.
// Skip when: warmup, no-level, no-rejection, stop-beyond-entry, roll-window, news, event-blackout, side-off, size-0, unfilled, entry-cutoff (rate-limited Info lines through logSkip); touch-while-busy at Verbose.
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it (catalogue 2.1, early closes included).
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, entry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview section 7.8.1), or FixedContracts in the mechanics mode. Every entry order sends q; GX plans q lots.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a rate-limited size-0 line naming risk$ per contract, never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: PS21LE / PS21SE (market next bar), Contracts.UserSpecified with q in Send.
// Exit orders: GX only (prefix PS21): PS21LS / PS21SS stop, PS21LT / PS21ST target, PS21LX / PS21SX market exits (PS21LT1 / ST1 and PS21LF / SF are created by createGxOrders and unused with SingleTarget).
// Fill assumption: next bar for a market order. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: exitBar on every closed Data1 bar (GxMinutesToNews = minutesToNews() first). No break-even, no trail, no partial, no adds. The naked tracking and the passive touch use keep running.
//
// ## 13. Exits
// Hard stop: long lv - StopBufferTicksLong x tick (short lv + StopBufferTicksShort x tick), widened to the cost floor; GX EntryProvided.
// Target: GX SingleTarget, FinalTargetUnit Points, FinalTargetValue = TargetR x |planned entry - widened stop| (1 R).
// Time exit: flat by 15:55 ET (GxConfig.SessionExit = FlatBy, FlatByHHMM = -1, early close RTH close - 5 min). No overnight hold. TimeStopBars / TimeStopMinutes / MaxHoldDays 0.
// Invalidation: none after the fill (GxInvalidate unused). A market entry that did not fill (e.g. the Portfolio Trader MM refused it) drops the GX arm on the next bar (exitDisarm, unfilled).
//
// ## 14. Regimes
// Suitable: RTH sessions that revisit an untested prior POC / value edge and reject it.
// Unsuitable: profiles across a roll splice (excluded); roll-window days; tier-1 news windows.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "PS").
// Engines enabled: F-NPOC / F-PROF (DevelopingSource Own, OwnProfileWindow Rth, OwnCompletedProfiles, isPartial, profileCrossesRoll), F-SESS, M-MTF (HtfClosedBar on Data2; no HtfStreams), M-EVENT (T1 -2/+10), M-INSTR (cost floor), embedded GX.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10 (no flatten). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; 5-minute bars are read through HtfClosedBar only; only COMPLETED Own RTH profiles give levels and a bar counts for a level only when barNo > e.endBar.
// Repaint: Not applicable (closed bars only).
// Survivorship: Not applicable
// Rolls: no entry on a roll-window day (IsRollWindow(day) || rollOn(1)); a profile with e.crossesRoll || profileCrossesRoll(e) gives no level (Own profiles never stamp crossesRoll, so profileCrossesRoll is asked directly); continuous unadjusted data.
// Data quality: IsLevelNaked / IsNakedPoc are not used (barPrice returns 0 beyond MaxBarsBack; nakedTracked is never set on Own profiles). An Own RTH profile is completed only at the 18:00 ET Globex rollover, so the closed Data1 bars since the last registration are kept in a 400-bar buffer and replayed at registration. The traded-through test uses eps = tick x 1e-6.
// Other: RTH bars are tested by their ET close time, never IsRth(). A 5-minute true range across a gap (bar k and k + 1 not 5 minutes apart) uses high - low of bar k.
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core is fixed; the registered sweep is MaxAgeSessions {5, 20} x LevelSet {Poc, ValueEdges} (4 cells), per side. The sweep stays in the catalogue.
//
// Input: Side
// Purpose: direction filter (spec 32 section 4 step 9).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly skips a confirmed short signal and ShortOnly a long one, each with a rate-limited side-off Info line; the touch still uses the level up, so LongOnly trades exactly the long subset of Both.
// Interactions: one position at a time is shared by both sides.
// Fixed or research-tuned: fixed
//
// Input: LevelSet
// Purpose: which naked levels count (catalogue PS-21 sweep axis).
// Default: Poc
// Units: enum EPs21LevelSet { Poc, ValueEdges }
// Range: Poc, ValueEdges
// Effect: Poc uses each tracked profile's naked POC; ValueEdges uses its naked VAH and VAL.
// Interactions: all three levels are tracked either way (the naked state does not depend on LevelSet).
// Fixed or research-tuned: research-tuned (sweep axis Poc / ValueEdges)
//
// Input: MaxAgeSessions
// Purpose: the oldest completed Own RTH profile whose levels count (catalogue PS-21: naked levels at most 20 sessions old).
// Default: 20
// Units: sessions (completed non-partial Own RTH profiles)
// Range: 1 to 60; the catalogue sweep is 5, 20. An invalid value logs an Error and the run takes no trades.
// Effect: only the newest MaxAgeSessions registered profiles are kept; older ones are pruned with their used keys.
// Interactions: roll-excluded profiles still count toward the age but give no level.
// Fixed or research-tuned: research-tuned (sweep axis 5 / 20)
//
// Input: TouchStartHHMM
// Purpose: the first ET close time at which a touch is detected (locked, spec 32 section 14 item 5; Prog 7.6a 09:30-09:45 block).
// Default: 945 (09:45 ET)
// Units: ET HHMM
// Range: 930 to 1530 with minutes 0 to 59. An invalid value throws an ArgumentException at StartCalc.
// Effect: a Data1 bar is in the touch window when its ET close is at or after this time, at or before 16:00 and the entry cut-off is open; outside it no touch opens and no level is used up by proximity.
// Interactions: NoEntryMinutesBeforeFlat ends the window (15:30 ET by default).
// Fixed or research-tuned: fixed
//
// Input: DeltaAtrLong / DeltaAtrShort
// Purpose: the ATR part of the touch tolerance delta (catalogue section 2.1).
// Default: 0.10
// Units: x ATR5 (a multiple, not a percentage)
// Range: 0 or more. A negative or non-finite value logs an Error and the run takes no trades.
// Effect: delta = max(DeltaMinTicks x tick, DeltaAtr x ATR5); long touch Bars.Low[0] <= lv + delta, short Bars.High[0] >= lv - delta.
// Interactions: ATR5 (14 closed 5-minute bars, simple mean); an invalid ATR5 skips with warmup and does not use the level.
// Fixed or research-tuned: fixed
//
// Input: DeltaMinTicksLong / DeltaMinTicksShort
// Purpose: the minimum touch tolerance (catalogue section 2.1).
// Default: 2
// Units: ticks
// Range: 0 or more. A negative value logs an Error and the run takes no trades.
// Effect: delta is never below this many ticks.
// Interactions: DeltaAtrLong / DeltaAtrShort.
// Fixed or research-tuned: fixed
//
// Input: StopBufferTicksLong / StopBufferTicksShort
// Purpose: how far beyond the level the stop sits (locked, spec 32 section 14 item 4).
// Default: 1
// Units: ticks
// Range: 0 or more. A negative value logs an Error and the run takes no trades.
// Effect: long stop lv - StopBufferTicksLong x tick, short stop lv + StopBufferTicksShort x tick, then widened to the cost floor.
// Interactions: the cost floor; the target (1 R is measured from the widened stop); the sizer's risk cap.
// Fixed or research-tuned: fixed
//
// Input: TargetRLong / TargetRShort
// Purpose: the target distance as a multiple of R (catalogue PS-21: 1 R).
// Default: 1.0
// Units: x R (a multiple, not a percentage)
// Range: greater than 0. A zero, negative or non-finite value logs an Error and the run takes no trades.
// Effect: GX FinalTargetValue = TargetR x |planned entry - widened stop| points.
// Interactions: StopBufferTicks and the cost floor set R.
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
// Effect: an entry order is not sent when its fill bar (the next bar) would end at or after the cutoff minus N minutes (entry-cutoff skip); it also ends the touch window.
// Interactions: the flat-by cutoff (GX FlatBy, early-close aware); TouchStartHHMM.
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
// catalogue-default: judge this file by its catalogue kill (not better than distance-matched fake levels, K-FL with distance matching, spec 32 section 10; expected null, kept as a control for EX-02), catalogue section 2.3. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/Ps21Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified.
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
// journalArm name: PS21LE / PS21SE.
// logSignal tag: PS-21
// Skip / flatten lines: PS-21 CFG / TOUCH / SIGNAL / ARM / EXIT, and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the CFG, TOUCH and skip lines; Verbose for touch-while-busy). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together, also rename the internal _Ps21Rules, _Ps21Tracker, _Ps21Level, _Ps21Profile and EPs21Kind.
// The pure rules (_Ps21Rules, _Ps21Tracker) compile off-MC under PS21_OFFMC for tests/Ps21Tests; the strategy class is behind #if !PS21_OFFMC.
// No sandbox file derives from this class.
// IOG is disabled.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>PS-21 level kinds (spec 32 section 3, G10b): a tracked level is keyed by (sessionKey, kind), never by its price.</summary>
	internal enum EPs21Kind { Poc = 0, Vah = 1, Val = 2 }

	/// <summary>One tracked level of a registered profile: naked until a closed Data1 bar after the profile's end bar trades its price; used once touched.</summary>
	internal sealed class _Ps21Level
	{
		public int SessionKey;
		public EPs21Kind Kind;
		public double Price;
		public bool Naked = true;
		public bool Used;
	}

	/// <summary>One registered completed non-partial Own RTH profile: sessionKey = e.endBar (1-based Status Bar #), its levels (price &gt; 0 only).</summary>
	internal sealed class _Ps21Profile
	{
		public int SessionKey, StartBar;
		public bool Excluded;
		public readonly List<_Ps21Level> Levels = new List<_Ps21Level>(3);
	}

	/// <summary>PS-21 rules that do not touch MultiCharts (spec 32 sections 3, 4, 5, 5a, 7). tests/Ps21Tests compiles this file with PS21_OFFMC.</summary>
	internal static class _Ps21Rules
	{
		/// <summary>ATR5: simple mean of the last 14 closed 5-minute true ranges (PS-19 loop, spec 32 section 3).</summary>
		public const int AtrLength = 14;
		public static readonly TimeSpan RthOpen = new TimeSpan(9, 30, 0), RthClose = new TimeSpan(16, 0, 0);
		public static readonly TimeSpan FiveMinutes = TimeSpan.FromMinutes(5);

		/// <summary>Section 8.1: TouchStartHHMM is a valid HHMM in 0930..1530 (minutes 0..59).</summary>
		public static bool TouchStartValid(int hhmm)
		{
			int h = hhmm / 100, m = hhmm % 100;
			return hhmm >= 930 && hhmm <= 1530 && m >= 0 && m < 60 && h >= 9 && h <= 15;
		}
		public static TimeSpan HhmmToSpan(int hhmm) { return new TimeSpan(hhmm / 100, hhmm % 100, 0); }
		/// <summary>Section 4 step 2 / section 2 (Batch 6 B1): a Data1 bar is in the touch window when its ET close is strictly after 09:30, at or after
		/// TouchStartHHMM, at or before 16:00 and the entry cut-off is open (entryOpen()); RTH by ET close time, never IsRth().</summary>
		public static bool InTouchWindow(TimeSpan closeEt, TimeSpan touchStart, bool entryOpen)
		{
			return entryOpen && closeEt > RthOpen && closeEt >= touchStart && closeEt <= RthClose;
		}

		/// <summary>Section 3 (Rev 1.2, R1): the traded-through tolerance, tick x 1e-6.</summary>
		public static double Eps(double tick) { return tick * 1e-6; }
		/// <summary>Section 3: a bar traded a level when Low - eps &lt;= price &lt;= High + eps.</summary>
		public static bool Traded(double price, double high, double low, double eps) { return low - eps <= price && price <= high + eps; }

		/// <summary>Section 4 step 3: the approach side from the previous Data1 close: above the level = long (support), below = short, equal = 0 (skip).</summary>
		public static int SideOf(double close1, double level)
		{
			if (double.IsNaN(close1) || double.IsNaN(level)) return 0;
			return close1 > level ? +1 : close1 < level ? -1 : 0;
		}
		/// <summary>Section 4 step 4: delta = max(minTicks x tick, atrMult x ATR5); NaN while ATR5 is NaN (warmup).</summary>
		public static double Delta(int minTicks, double atrMult, double tick, double atr5)
		{
			if (double.IsNaN(atr5)) return double.NaN;
			return Math.Max(Math.Max(0, minTicks) * tick, atrMult * atr5);
		}
		/// <summary>Section 4 step 4 / 5a: long Low &lt;= lv + delta, short High &gt;= lv - delta (inclusive; eps absorbs floating-point rounding).</summary>
		public static bool Touched(int side, double level, double delta, double high, double low, double eps)
		{
			if (side == 0 || double.IsNaN(delta)) return false;
			return side > 0 ? low <= level + delta + eps : high >= level - delta - eps;
		}
		/// <summary>Section 4 step 5 / 5a: the 5-minute close is strictly back on the approach side (long c5 &gt; lv, short c5 &lt; lv); equal is not a rejection.</summary>
		public static bool Rejected(int side, double close5, double level) { return side > 0 ? close5 > level : side < 0 && close5 < level; }

		/// <summary>Section 5: long lv - buffer x tick, short lv + buffer x tick.</summary>
		public static double StopLevel(int side, double level, int bufferTicks, double tick) { return level - side * Math.Max(0, bufferTicks) * tick; }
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
		/// <summary>Section 5: R = |planned entry - widened stop|; the target is TargetR x R from the planned entry.</summary>
		public static double TargetDistance(double entry, double widenedStop, double targetR) { return targetR * Math.Abs(entry - widenedStop); }
		public static double Target(int side, double entry, double widenedStop, double targetR) { return entry + side * TargetDistance(entry, widenedStop, targetR); }
		/// <summary>Section 4 step 9: LongOnly blocks a short, ShortOnly a long.</summary>
		public static bool SideBlocked(bool longOnly, bool shortOnly, int side) { return longOnly && side < 0 || shortOnly && side > 0; }

		public static bool Contiguous(DateTime time, DateTime prevTime) { return time - prevTime == FiveMinutes; }
		/// <summary>Section 3 (G9, new PS-21 rule): the true range of bar k; across a gap or the halt (bar k and k + 1 not exactly 5 minutes apart) or
		/// without a previous close, high - low of bar k.</summary>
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

		/// <summary>The invalid-input list of StartCalc (an Error line and no trades when not empty). Pairs are (long, short).</summary>
		public static List<string> InputProblems(int maxAge, double deltaAtrL, double deltaAtrS, int deltaMinL, int deltaMinS, int bufL, int bufS, double targetRL, double targetRS, int newsExitMinutes)
		{
			var bad = new List<string>();
			if (maxAge < 1 || maxAge > 60) bad.Add("MaxAgeSessions(" + maxAge.ToString(CultureInfo.InvariantCulture) + ") must be 1..60");
			if (!(deltaAtrL >= 0) || !(deltaAtrS >= 0) || double.IsInfinity(deltaAtrL) || double.IsInfinity(deltaAtrS)) bad.Add("DeltaAtrLong / DeltaAtrShort must be >= 0");
			if (deltaMinL < 0 || deltaMinS < 0) bad.Add("DeltaMinTicksLong / DeltaMinTicksShort must be >= 0");
			if (bufL < 0 || bufS < 0) bad.Add("StopBufferTicksLong / StopBufferTicksShort must be >= 0");
			if (!(targetRL > 0) || !(targetRS > 0) || double.IsInfinity(targetRL) || double.IsInfinity(targetRS)) bad.Add("TargetRLong / TargetRShort must be > 0");
			if (newsExitMinutes < 0 || newsExitMinutes > 120) bad.Add("NewsExitMinutes(" + newsExitMinutes.ToString(CultureInfo.InvariantCulture) + ") must be 0..120");
			return bad;
		}

		public static string Num(double v) { return double.IsNaN(v) ? "NaN" : v.ToString("0.####", CultureInfo.InvariantCulture); }
		/// <summary>Invariant ET HH:mm (the colon escaped).</summary>
		public static string Hhmm(TimeSpan t) { return t.ToString(@"hh\:mm", CultureInfo.InvariantCulture); }
	}

	/// <summary>Spec 32 section 3 (Rev 1.1 B1, Rev 1.2 B2 / R1 / R2, G10b): host-side incremental naked tracking of the completed Own RTH profiles'
	/// POC, VAH and VAL, keyed by (sessionKey, kind), with the post-RTH bar buffer replayed at registration. Pure state; the strategy feeds it.</summary>
	internal sealed class _Ps21Tracker
	{
		/// <summary>Section 3 (B2): the post-RTH buffer holds at most 400 closed Data1 bars (above the longest 16:00-18:00 ET gap of a normal or early-close day).</summary>
		public const int BufferCapacity = 400;

		private readonly List<_Ps21Profile> m_profiles = new List<_Ps21Profile>();   // oldest first
		private readonly int[] m_bn = new int[BufferCapacity];
		private readonly double[] m_bh = new double[BufferCapacity], m_bl = new double[BufferCapacity];
		private int m_head, m_count;

		/// <summary>The latest registered sessionKey (e.endBar); 0 before the first registration.</summary>
		public int LastSessionKey { get; private set; }
		public int ProfileCount { get { return m_profiles.Count; } }
		public int BufferCount { get { return m_count; } }
		public int LevelCount { get { int n = 0; foreach (_Ps21Profile p in m_profiles) n += p.Levels.Count; return n; } }

		/// <summary>Section 3 (R2): StartCalc / resetRun clear the tracked levels, the naked flags, the used keys, the buffer and the last-registered marker.</summary>
		public void Clear() { m_profiles.Clear(); m_head = 0; m_count = 0; LastSessionKey = 0; }

		/// <summary>Section 4 intra-bar step 4: append this closed Data1 bar to the buffer (the oldest bar is lost when full).</summary>
		public void PushBar(int barNo, double high, double low)
		{
			int at = (m_head + m_count) % BufferCapacity;
			if (m_count == BufferCapacity) { m_head = (m_head + 1) % BufferCapacity; at = (m_head + m_count - 1) % BufferCapacity; }
			else m_count++;
			m_bn[at] = barNo; m_bh[at] = high; m_bl[at] = low;
		}

		/// <summary>Section 3: register a newly completed non-partial profile (sessionKey must be above the last one), its levels with price &gt; 0 naked
		/// and unused; replay every buffered bar with barNo &gt; sessionKey against them; then drop the buffered bars with barNo &lt;= sessionKey.</summary>
		public bool Register(int sessionKey, int startBar, double poc, double vah, double val, double eps)
		{
			if (sessionKey <= LastSessionKey) return false;
			var p = new _Ps21Profile { SessionKey = sessionKey, StartBar = startBar };
			add(p, EPs21Kind.Poc, poc); add(p, EPs21Kind.Vah, vah); add(p, EPs21Kind.Val, val);
			m_profiles.Add(p);
			LastSessionKey = sessionKey;
			for (int i = 0; i < m_count; i++)
			{
				int k = (m_head + i) % BufferCapacity;
				if (m_bn[k] <= sessionKey) continue;
				foreach (_Ps21Level lv in p.Levels) if (lv.Naked && _Ps21Rules.Traded(lv.Price, m_bh[k], m_bl[k], eps)) lv.Naked = false;
			}
			dropBufferThrough(sessionKey);
			return true;
		}

		private static void add(_Ps21Profile p, EPs21Kind kind, double price)
		{
			if (!(price > 0) || double.IsInfinity(price)) return;
			p.Levels.Add(new _Ps21Level { SessionKey = p.SessionKey, Kind = kind, Price = price });
		}

		private void dropBufferThrough(int barNo)
		{
			int keep = 0;
			for (int i = 0; i < m_count; i++)
			{
				int k = (m_head + i) % BufferCapacity;
				if (m_bn[k] <= barNo) continue;
				int to = (m_head + keep) % BufferCapacity;
				m_bn[to] = m_bn[k]; m_bh[to] = m_bh[k]; m_bl[to] = m_bl[k];
				keep++;
			}
			m_count = keep;
		}

		/// <summary>Section 3: keep only the newest maxAge registered profiles; the older ones are pruned with their used keys. Returns the pruned keys.</summary>
		public List<int> Prune(int maxAge)
		{
			var gone = new List<int>();
			while (m_profiles.Count > Math.Max(1, maxAge)) { gone.Add(m_profiles[0].SessionKey); m_profiles.RemoveAt(0); }
			return gone;
		}

		/// <summary>Section 3 / 7: a roll-excluded profile (e.crossesRoll || profileCrossesRoll(e)) gives no level; its levels and used keys are dropped
		/// for good; it still counts toward the age.</summary>
		public bool Exclude(int sessionKey)
		{
			_Ps21Profile p = profile(sessionKey);
			if (p == null || p.Excluded) return false;
			p.Excluded = true; p.Levels.Clear();
			return true;
		}

		/// <summary>The keys of the registered profiles not yet roll-excluded, newest first.</summary>
		public List<int> ActiveKeys()
		{
			var keys = new List<int>();
			for (int i = m_profiles.Count - 1; i >= 0; i--) if (!m_profiles[i].Excluded) keys.Add(m_profiles[i].SessionKey);
			return keys;
		}

		/// <summary>Section 3 update: on every closed Data1 bar (overnight, in a position, with a touch pending), a naked level this bar traded is no longer naked.</summary>
		public int UpdateNaked(double high, double low, double eps)
		{
			int n = 0;
			foreach (_Ps21Profile p in m_profiles)
				foreach (_Ps21Level lv in p.Levels)
					if (lv.Naked && _Ps21Rules.Traded(lv.Price, high, low, eps)) { lv.Naked = false; n++; }
			return n;
		}

		/// <summary>Section 4 step 3: the naked, unused levels of the in-age, not roll-excluded profiles in the LevelSet (Poc, or Vah and Val), newest
		/// profile first and Poc, Vah, Val within a profile (the tie order).</summary>
		public List<_Ps21Level> Candidates(bool valueEdges)
		{
			var c = new List<_Ps21Level>();
			for (int i = m_profiles.Count - 1; i >= 0; i--)
			{
				_Ps21Profile p = m_profiles[i];
				if (p.Excluded) continue;
				foreach (_Ps21Level lv in p.Levels)
				{
					if (!lv.Naked || lv.Used) continue;
					if (valueEdges ? lv.Kind == EPs21Kind.Poc : lv.Kind != EPs21Kind.Poc) continue;
					c.Add(lv);
				}
			}
			c.Sort((a, b) => a.SessionKey != b.SessionKey ? b.SessionKey.CompareTo(a.SessionKey) : ((int)a.Kind).CompareTo((int)b.Kind));
			return c;
		}

		/// <summary>Section 4 step 3: the candidate nearest to the previous Data1 close; a level equal to the close (no side) is skipped; ties go to the
		/// newer profile, then Poc before Vah before Val (the candidate order).</summary>
		public static _Ps21Level Nearest(List<_Ps21Level> candidates, double close1)
		{
			_Ps21Level best = null; double bestDist = double.MaxValue;
			if (candidates == null) return null;
			foreach (_Ps21Level lv in candidates)
			{
				if (_Ps21Rules.SideOf(close1, lv.Price) == 0) continue;
				double d = Math.Abs(close1 - lv.Price);
				if (d < bestDist) { best = lv; bestDist = d; }
			}
			return best;
		}

		/// <summary>Section 4 step 3a (Rev 1.1, G10a): while a new touch cannot open (in a position, a market entry pending or another touch pending),
		/// every candidate whose touch rule holds on this bar is marked used for good. NaN deltas (ATR5 warm-up) mark nothing.</summary>
		public int PassiveUse(bool valueEdges, double close1, double high, double low, double deltaLong, double deltaShort, double eps, List<_Ps21Level> used)
		{
			if (used != null) used.Clear();
			if (double.IsNaN(deltaLong) || double.IsNaN(deltaShort)) return 0;
			int n = 0;
			foreach (_Ps21Level lv in Candidates(valueEdges))
			{
				int side = _Ps21Rules.SideOf(close1, lv.Price);
				if (!_Ps21Rules.Touched(side, lv.Price, side > 0 ? deltaLong : deltaShort, high, low, eps)) continue;
				lv.Used = true; n++;
				if (used != null) used.Add(lv);
			}
			return n;
		}

		/// <summary>The tracked level (sessionKey, kind), or null.</summary>
		public _Ps21Level Find(int sessionKey, EPs21Kind kind)
		{
			_Ps21Profile p = profile(sessionKey);
			if (p == null) return null;
			foreach (_Ps21Level lv in p.Levels) if (lv.Kind == kind) return lv;
			return null;
		}

		/// <summary>The age of a registered profile in completed Own RTH sessions (1 = the newest), or 0 when not tracked.</summary>
		public int Age(int sessionKey)
		{
			for (int i = m_profiles.Count - 1; i >= 0; i--) if (m_profiles[i].SessionKey == sessionKey) return m_profiles.Count - i;
			return 0;
		}

		private _Ps21Profile profile(int sessionKey)
		{
			foreach (_Ps21Profile p in m_profiles) if (p.SessionKey == sessionKey) return p;
			return null;
		}
	}
}

#if !PS21_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _PS_21_NakedLevelReaction : _VolumeProfileFuturesBase
	{
		// Spec 32 section 8.1: typed nested enums.
		public enum ESide { Both, LongOnly, ShortOnly }              // default Both
		public enum EPs21LevelSet { Poc, ValueEdges }                // default Poc

		private const string ID = "PS-21";
		private const string RulesVersion = "spec32-rev1.3";

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public ESide Side { get; set; }
		[Input] public EPs21LevelSet LevelSet { get; set; }
		[Input] public int MaxAgeSessions { get; set; }
		[Input] public int TouchStartHHMM { get; set; }
		[Input] public double DeltaAtrLong { get; set; }
		[Input] public double DeltaAtrShort { get; set; }
		[Input] public int DeltaMinTicksLong { get; set; }
		[Input] public int DeltaMinTicksShort { get; set; }
		[Input] public int StopBufferTicksLong { get; set; }
		[Input] public int StopBufferTicksShort { get; set; }
		[Input] public double TargetRLong { get; set; }
		[Input] public double TargetRShort { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		public _PS_21_NakedLevelReaction(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Side = ESide.Both; LevelSet = EPs21LevelSet.Poc; MaxAgeSessions = 20; TouchStartHHMM = 945;
			DeltaAtrLong = 0.10; DeltaAtrShort = 0.10;
			DeltaMinTicksLong = 2; DeltaMinTicksShort = 2;
			StopBufferTicksLong = 1; StopBufferTicksShort = 1;
			TargetRLong = 1.0; TargetRShort = 1.0;
			NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "PS"; } }

		private IOrderMarket m_le, m_se;

		/// <summary>A touch waiting for its first closed 5-minute bar at or after the touch bar (section 4 step 5).</summary>
		private sealed class Touch
		{
			public int SessionKey, Side, Age;
			public EPs21Kind Kind;
			public double Level, Delta, Atr5, Close1;
			public DateTime Time;
		}

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_invalid, m_cfgLogged, m_floorResolved;
		private int m_floorTicks;
		private TimeSpan m_touchStart;
		private readonly _Ps21Tracker m_tr = new _Ps21Tracker();
		private readonly Dictionary<int, VpExtra> m_vp = new Dictionary<int, VpExtra>();   // sessionKey -> the Own profile, for the roll check
		private readonly List<_Ps21Level> m_busyUsed = new List<_Ps21Level>();
		private int m_lastSeenEnd;   // the newest e.endBar read from OwnCompletedProfiles (partial profiles included), so the list is read once per completion
		private DateTime m_day = DateTime.MinValue;
		private DateTime m_last5 = DateTime.MinValue, m_atrAt = DateTime.MinValue;
		private double m_c5, m_h5, m_l5, m_atr = double.NaN;
		private Touch m_pending;

		// A market entry was sent on the previous bar (the unfilled check drops the GX arm; section 4 intra-bar step 2).
		private bool m_sent;

		// Trade state.
		private bool m_inTrade;
		private int m_side, m_tradeQty;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR, m_target;

		protected override void Create()
		{
			base.Create();
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   // OwnCompletedProfiles = completed Own RTH profiles (spec 32 section 3)
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			GxOrderPrefix = "PS21"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650)
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "PS21LE", EOrderAction.Buy));
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "PS21SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   /* Analyst MC17 (A2-13): DevelopingSource and OwnProfileWindow are [Input]s; the chart's saved value replaces the Create() value, so re-apply them */ DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			if (!_Ps21Rules.TouchStartValid(TouchStartHHMM))
				throw new ArgumentException("_PS_21_NakedLevelReaction: TouchStartHHMM(" + TouchStartHHMM.ToString(CultureInfo.InvariantCulture) + ") must be an ET HHMM from 0930 to 1530 (spec 32 section 8.1)");
			m_touchStart = _Ps21Rules.HhmmToSpan(TouchStartHHMM);
			List<string> bad = _Ps21Rules.InputProblems(MaxAgeSessions, DeltaAtrLong, DeltaAtrShort, DeltaMinTicksLong, DeltaMinTicksShort, StopBufferTicksLong, StopBufferTicksShort, TargetRLong, TargetRShort, NewsExitMinutes);
			if (bad.Count > 0)
			{
				m_invalid = true;
				trace(ETraceLevel.Error, ID + " Error: invalid inputs, no trades this run: " + string.Join("; ", bad.ToArray()));
			}
		}

		/// <summary>Section 3 (Rev 1.2, R2): a recalculation starts clean: the tracked levels with their naked flags, the used keys, the post-RTH buffer and
		/// the last-registered marker are cleared, with the pending touch, the 5-minute cache and the trade state.</summary>
		private void resetRun()
		{
			m_invalid = false; m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false;
			m_tr.Clear(); m_vp.Clear(); m_busyUsed.Clear(); m_lastSeenEnd = 0;
			m_day = DateTime.MinValue; m_last5 = DateTime.MinValue; m_atrAt = DateTime.MinValue;
			m_c5 = m_h5 = m_l5 = double.NaN; m_atr = double.NaN;
			m_pending = null;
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

		/// <summary>Intra-bar order (spec 32 section 4): (0) the day reset; (1) GxMinutesToNews and exitBar; (2) the unfilled market-entry check; (3) the
		/// Data2 guard; (4) the buffer, registration, pruning, the roll exclusion and the naked update on every closed Data1 bar, then the passive touch use
		/// while busy; (5) the one new-5-minute-bar flag; (6) the pending-touch rejection check, then touch detection.</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();
			DateTime day = tradingDayKey(Bars.Time[0]);
			if (day != m_day) { m_day = day; newDay(); }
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
			stepLevels();
			bool fresh = newSignalBar();
			if (Bars.CurrentBar < 2) return;
			bool window = _Ps21Rules.InTouchWindow(ToEastern(Bars.Time[0]).TimeOfDay, m_touchStart, entryOpen());
			bool busy = pos != 0 || m_sent || m_pending != null;
			if (busy && window) passiveUse();
			if (fresh && m_pending != null) rejection(day);
			if (pos == 0 && !m_sent && m_pending == null && window) touch(day);
		}

		/// <summary>A market entry sent on the previous bar and still flat: filled and stopped on its fill bar (GX already dropped the arm), or not
		/// filled at all (e.g. the Portfolio Trader MM refused it). An unfilled entry must not leave GX armed while flat (section 4, PS-19:513-514).</summary>
		private void dropUnfilled()
		{
			if (!m_sent) return;
			m_sent = false;
			if (GxArmed) { exitDisarm(); logSkip("unfilled", "the market entry sent on the previous bar did not fill: GX arm dropped (the level stays used)"); }
		}

		/// <summary>Section 4 step 1: the first Data1 bar of a new trading day clears any pending touch (the level stays used); used levels persist.</summary>
		private void newDay()
		{
			m_pending = null;
			if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
			m_sent = false;
		}

		// ---- levels (spec 32 section 3) ----

		/// <summary>Section 3 / section 4 intra-bar step 4: buffer this closed Data1 bar, register the newly completed non-partial Own RTH profiles (oldest
		/// first) and replay the buffered bars with barNo &gt; e.endBar, prune past MaxAgeSessions, drop roll-excluded profiles, then the naked update.</summary>
		private void stepLevels()
		{
			int barNo = Bars.FullSymbolData.Current;   // 1-based Status Bar #: the unit of e.endBar (NOT Bars.CurrentBar)
			double eps = _Ps21Rules.Eps(orderTick());
			m_tr.PushBar(barNo, Bars.High[0], Bars.Low[0]);
			List<VpExtra> top = OwnCompletedProfiles(1);
			if (top.Count > 0 && top[0].endBar > m_lastSeenEnd)
			{
				List<VpExtra> done = OwnCompletedProfiles(MaxAgeSessions + 1);
				for (int i = done.Count - 1; i >= 0; i--)
				{
					VpExtra e = done[i];
					if (e == null || e.endBar <= m_lastSeenEnd) continue;
					if (!e.isPartial && m_tr.Register(e.endBar, e.startBar, e.poc, e.vah, e.val, eps)) m_vp[e.endBar] = e;
				}
				m_lastSeenEnd = top[0].endBar;
				foreach (int gone in m_tr.Prune(MaxAgeSessions)) m_vp.Remove(gone);
			}
			foreach (int key in m_tr.ActiveKeys())
			{
				VpExtra e;
				if (m_vp.TryGetValue(key, out e) && (e.crossesRoll || profileCrossesRoll(e))) m_tr.Exclude(key);   // Own profiles never stamp crossesRoll: ask profileCrossesRoll directly
			}
			m_tr.UpdateNaked(Bars.High[0], Bars.Low[0], eps);
		}

		/// <summary>Section 4 step 3a (Rev 1.1, G10a): while a new touch cannot open, a candidate whose touch rule holds on this bar is used for good.</summary>
		private void passiveUse()
		{
			double atr = atr5();
			if (double.IsNaN(atr)) return;
			double tick = orderTick(), c1 = Bars.Close[1];
			double dL = _Ps21Rules.Delta(DeltaMinTicksLong, DeltaAtrLong, tick, atr), dS = _Ps21Rules.Delta(DeltaMinTicksShort, DeltaAtrShort, tick, atr);
			int n = m_tr.PassiveUse(LevelSet == EPs21LevelSet.ValueEdges, c1, Bars.High[0], Bars.Low[0], dL, dS, _Ps21Rules.Eps(tick), m_busyUsed);
			if (n == 0 || !traceOn(ETraceLevel.Verbose)) return;
			foreach (_Ps21Level lv in m_busyUsed)
				logSkip(ETraceLevel.Verbose, "touch-while-busy", "level(" + _Ps21Rules.Num(lv.Price) + ") kind(" + lv.Kind + ") session(" + lv.SessionKey + ") time(" + _Ps21Rules.Hhmm(ToEastern(Bars.Time[0]).TimeOfDay)
					+ ") touched while " + (StrategyInfo.MarketPosition != 0 ? "in a position" : m_sent ? "a market entry is pending" : "another touch is pending") + ": the level is used up");
		}

		// ---- the signal stream ----

		/// <summary>True once per new closed 5-minute Data2 bar; caches its close, high and low (M-MTF closed-bar rule).</summary>
		private bool newSignalBar()
		{
			if (BarsOfData(2).CurrentBar < 2) return false;
			DateTime t5; double o5, h5, l5, c5, v5;
			HtfClosedBar(2, 0, out t5, out o5, out h5, out l5, out c5, out v5);
			if (t5 == m_last5) return false;
			m_last5 = t5; m_c5 = c5; m_h5 = h5; m_l5 = l5;
			return true;
		}

		/// <summary>Section 3: mean true range of the 14 latest CLOSED 5-minute bars, simple mean, NaN in warm-up; a true range whose bar k and bar k + 1
		/// are not exactly 5 minutes apart (a gap or the halt) uses high - low of bar k (G9, new PS-21 rule). Cached per closed 5-minute bar.</summary>
		private double atr5()
		{
			if (m_atrAt == m_last5 && m_last5 != DateTime.MinValue) return m_atr;
			m_atrAt = m_last5;
			int n = _Ps21Rules.AtrLength;
			if (BarsOfData(2).CurrentBar < n + 2) { m_atr = double.NaN; return m_atr; }
			double[] tr = new double[n];
			for (int k = 0; k < n; k++)
			{
				DateTime t, t1; double o, h, l, c, v, o1, h1, l1, pc, v1;
				HtfClosedBar(2, k, out t, out o, out h, out l, out c, out v);
				HtfClosedBar(2, k + 1, out t1, out o1, out h1, out l1, out pc, out v1);
				tr[k] = _Ps21Rules.TrueRange5(h, l, pc, _Ps21Rules.Contiguous(t, t1));
			}
			m_atr = _Ps21Rules.MeanAtr(tr);
			return m_atr;
		}

		// ---- touch, rejection and entry (spec 32 sections 4, 5, 5a) ----

		/// <summary>Section 4 steps 3-4: the nearest naked unused level to Bars.Close[1]; the touch uses it up for good and opens the pending touch. A touch
		/// bar that also closes the 5-minute bar is judged at once (that 5-minute bar is the first at or after the touch).</summary>
		private void touch(DateTime day)
		{
			double c1 = Bars.Close[1];
			_Ps21Level lv = _Ps21Tracker.Nearest(m_tr.Candidates(LevelSet == EPs21LevelSet.ValueEdges), c1);
			if (lv == null) { logSkip("no-level", "no naked unused " + (LevelSet == EPs21LevelSet.Poc ? "POC" : "VAH / VAL") + " in the newest " + MaxAgeSessions + " Own RTH profiles (tracked " + m_tr.ProfileCount + ", levels " + m_tr.LevelCount + ")"); return; }
			int side = _Ps21Rules.SideOf(c1, lv.Price);
			double tick = orderTick(), atr = atr5();
			double delta = side > 0 ? _Ps21Rules.Delta(DeltaMinTicksLong, DeltaAtrLong, tick, atr) : _Ps21Rules.Delta(DeltaMinTicksShort, DeltaAtrShort, tick, atr);
			if (double.IsNaN(delta)) { logSkip("warmup", "ATR5 (14 closed 5-minute bars) not valid: the touch of level(" + _Ps21Rules.Num(lv.Price) + ") cannot be judged (the level is not used up)"); return; }
			if (!_Ps21Rules.Touched(side, lv.Price, delta, Bars.High[0], Bars.Low[0], _Ps21Rules.Eps(tick))) return;
			lv.Used = true;   // locked, section 14 item 6: a touched level is used up for good, confirmed or not
			m_pending = new Touch { SessionKey = lv.SessionKey, Kind = lv.Kind, Level = lv.Price, Side = side, Age = m_tr.Age(lv.SessionKey), Delta = delta, Atr5 = atr, Close1 = c1, Time = Bars.Time[0] };
			if (traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, ID + " TOUCH time(" + _Ps21Rules.Hhmm(ToEastern(Bars.Time[0]).TimeOfDay) + ") level(" + _Ps21Rules.Num(lv.Price) + ") kind(" + lv.Kind + ") session(" + lv.SessionKey + ") side(" + side + ") age(" + m_pending.Age
					+ ") delta(" + _Ps21Rules.Num(delta) + ") atr5(" + _Ps21Rules.Num(atr) + ") close1(" + _Ps21Rules.Num(c1) + ") d(" + _Ps21Rules.Num(lv.Price - c1) + ")");
			if (m_last5 >= m_pending.Time) rejection(day);
		}

		/// <summary>Section 4 steps 5-6: the first closed 5-minute bar whose time is at or after the touch bar's: a close strictly back on the approach
		/// side confirms; otherwise the touch is discarded (no-rejection) and the level stays used. A rejection after the cut-off is discarded.</summary>
		private void rejection(DateTime day)
		{
			Touch t = m_pending;
			if (t == null || m_last5 < t.Time) return;
			m_pending = null;
			string what = "side(" + t.Side + ") level(" + _Ps21Rules.Num(t.Level) + ") kind(" + t.Kind + ") close5(" + _Ps21Rules.Num(m_c5) + ") at " + _Ps21Rules.Hhmm(ToEastern(m_last5).TimeOfDay) + " ET";
			if (!_Ps21Rules.Rejected(t.Side, m_c5, t.Level)) { logSkip("no-rejection", what + ": the first closed 5-minute bar at or after the touch did not close strictly " + (t.Side > 0 ? "above" : "below") + " the level (the level stays used)"); return; }
			if (!entryOpen()) { logSkip("entry-cutoff", what + ": the rejection came at or after the entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + ")"); return; }
			signalBar(t, day);
		}

		private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }   // spec 32 section 4 step 7 / section 7 (PS-02:893)

		/// <summary>The entry gates of spec 32 section 4 step 7 (roll window, EventBlackout, news window, cut-off): null when open, else the skip key.</summary>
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
			if (key == "event-blackout") return "tier-1 blackout -2/+10 at " + _Ps21Rules.Hhmm(et) + " ET";
			if (key == "news") return "minutesTo(" + _Ps21Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + ")";
			return "bar " + _Ps21Rules.Hhmm(et) + " ET at or after the entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + ")";
		}

		/// <summary>Section 4 steps 6-7, section 5: planned entry = Bars.Close[0] of the rejection bar; the stop 1 tick beyond the level widened to the
		/// cost floor; the target TargetR x R; then side-off, the gates and stop-beyond-entry, all before marketEntry / exitPlan.</summary>
		private void signalBar(Touch t, DateTime day)
		{
			int side = t.Side;
			double tick = orderTick();
			double entry = Bars.Close[0];
			bool lng = side > 0;   // GX spec rev 1.4 §4.14.4 steps 2, 3 and 5 (the market entry is the close, a bar price on the grid): stops and target away from it
			double structural = roundPx(EPriceRole.Stop, lng, _Ps21Rules.StopLevel(side, t.Level, side > 0 ? StopBufferTicksLong : StopBufferTicksShort, tick));
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, lng, _Ps21Rules.Widen(side, entry, structural, m_floorTicks * tick));
			double targetR = side > 0 ? TargetRLong : TargetRShort;
			double target = roundPx(EPriceRole.Target, lng, _Ps21Rules.Target(side, entry, widened, targetR));
			var ctx = new Dictionary<string, string> { { "level", _Ps21Rules.Num(t.Level) }, { "kind", t.Kind.ToString() }, { "session", t.SessionKey.ToString(CultureInfo.InvariantCulture) }, { "age", t.Age.ToString(CultureInfo.InvariantCulture) },
				{ "delta", _Ps21Rules.Num(t.Delta) }, { "atr5", _Ps21Rules.Num(t.Atr5) }, { "close5", _Ps21Rules.Num(m_c5) }, { "target", _Ps21Rules.Num(target) }, { "levelSet", LevelSet.ToString() } };
			if (journalOn()) trace(ETraceLevel.Journal, ID + " SIGNAL side(" + side + ") time(" + _Ps21Rules.Hhmm(ToEastern(Bars.Time[0]).TimeOfDay) + ") entry(" + _Ps21Rules.Num(entry) + ") stop(" + _Ps21Rules.Num(widened) + ") target(" + _Ps21Rules.Num(target)
				+ ") level(" + _Ps21Rules.Num(t.Level) + ") kind(" + t.Kind + ")");
			if (_Ps21Rules.SideBlocked(Side == ESide.LongOnly, Side == ESide.ShortOnly, side)) { logSkip("side-off", "Side(" + Side + ") blocks side(" + side + "): the level stays used"); signal(side, entry, widened, ctx, false); return; }
			string g = gateKey(day);
			if (g != null) { logSkip(g, "side(" + side + ") " + gateDetail(g, day) + ": the level stays used"); signal(side, entry, widened, ctx, false); return; }
			// GX spec rev 1.4 §4.14.4 step 4: StopOk on the rounded structural stop before the widened-stop check
			if (!_Ps21Rules.StopOk(side, entry, structural, tick))
			{
				double bpvS = 0; try { bpvS = Bars.Info.BigPointValue; } catch (Exception) { }
				logSkip("stop-beyond-entry", "side(" + side + ") entry(" + _Ps21Rules.Num(entry) + ") structuralStop(" + _Ps21Rules.Num(structural) + ") not at least 1 tick beyond the entry"
					+ (double.IsNaN(structural) || double.IsInfinity(structural) ? " risk$/ct(n/a: no stop)" : !(side * (entry - structural) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _Ps21Rules.Num(Math.Abs(entry - structural) * bpvS) + ")") + ": the level stays used");
				signal(side, entry, widened, ctx, false); return;
			}
			if (!_Ps21Rules.StopOk(side, entry, widened, tick)) { double bpvS = 0; try { bpvS = Bars.Info.BigPointValue; } catch (Exception) { } logSkip("stop-beyond-entry", "side(" + side + ") entry(" + _Ps21Rules.Num(entry) + ") stop(" + _Ps21Rules.Num(widened) + ") not at least 1 tick beyond the entry" + (double.IsNaN(widened) || double.IsInfinity(widened) ? " risk$/ct(n/a: no stop)" : !(side * (entry - widened) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _Ps21Rules.Num(Math.Abs(entry - widened) * bpvS) + ")") + ": the level stays used"); signal(side, entry, widened, ctx, false); return; }
			marketEntry(side, entry, structural, widened, target, targetR, ctx);
		}

		/// <summary>Section 4 step 6: the sizer (q &gt;= 1) and the cut-off are checked before exitPlan; exitPlan runs in the same CalcBar as the market Send
		/// with Bars.Close[0] as the planned entry; an entry not sent after exitPlan drops the GX arm; m_sent is set on send.</summary>
		private void marketEntry(int side, double entry, double structural, double widened, double target, double targetR, Dictionary<string, string> ctx)
		{
			int q = proposeSize(side, entry, structural, widened);
			if (q < 1) { sizeZero(side, entry, widened); signal(side, entry, widened, ctx, false); return; }
			IOrderMarket order = side > 0 ? m_le : m_se;
			if (order == null || !entryOpen()) { logSkip("entry-cutoff", "side(" + side + ") no entry order or the cut-off closed: the level stays used"); signal(side, entry, widened, ctx, false); return; }
			configureGx(entry, widened, targetR);
			ExitMarket mkt = market(structural);
			string name = side > 0 ? "PS21LE" : "PS21SE";
			double gxStop = exitPlan(side > 0, entry, structural, q, mkt, name);
			if (double.IsNaN(gxStop)) { if (GxArmed) exitDisarm(); logSkip("stop-beyond-entry", "side(" + side + ") GX exitPlan rejected the plan (entry " + _Ps21Rules.Num(entry) + ", stop " + _Ps21Rules.Num(structural) + "): the level stays used"); signal(side, entry, widened, ctx, false); return; }
			bool open = entryOpen();
			if (side > 0) (entryOpen() ? m_le : null)?.Send(q);
			else (entryOpen() ? m_se : null)?.Send(q);
			if (!open) { exitDisarm(); logSkip("entry-cutoff", "side(" + side + ") the entry was not sent after exitPlan: GX arm dropped (the level stays used)"); signal(side, entry, widened, ctx, false); return; }
			m_sent = true;
			m_target = target;
			armed(name, side, entry, structural, gxStop, target, q, ctx);
		}

		// ---- GX (spec 32 section 5) ----

		private void configureGx(double entry, double widened, double targetR)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = ETargetMode.SingleTarget; GxConfig.T1Value = 0;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			GxConfig.FinalTargetValue = _Ps21Rules.TargetDistance(entry, widened, targetR);   // TargetR x R, R = planned entry - widened stop (section 5)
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
			mkt.EntryStop = structural; mkt.SignalLow = m_l5; mkt.SignalHigh = m_h5;   // the confirming closed 5-minute rejection bar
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
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Ps21Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") target(" + _Ps21Rules.Num(m_target) + ") plannedR$(" + _Ps21Rules.Num(rDollars) + ") pnl$(" + _Ps21Rules.Num(pnl) + ")");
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

		private void armed(string name, int side, double entry, double structural, double widened, double target, int q, Dictionary<string, string> ctx)
		{
			ctx["target"] = _Ps21Rules.Num(target);
			signal(side, entry, widened, ctx, true);
			if (!journalOn()) return;
			journalArm(name, entry, widened, target, ctx);
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			trace(ETraceLevel.Journal, ID + " ARM " + name + " side(" + side + ") entry(" + _Ps21Rules.Num(entry) + ") stop(" + _Ps21Rules.Num(structural) + ") widenedStop(" + _Ps21Rules.Num(widened) + ") target(" + _Ps21Rules.Num(target)
				+ ") qty(" + q + ") R$(" + _Ps21Rules.Num(q * Math.Abs(entry - widened) * bpv) + ") floorTicks(" + m_floorTicks + ")");
		}

		private void sizeZero(int side, double entry, double widened)
		{
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			logSkip("size-0", "side(" + side + ") entry(" + _Ps21Rules.Num(entry) + ") widenedStop(" + _Ps21Rules.Num(widened) + ") risk$/ct(" + _Ps21Rules.Num(Math.Abs(entry - widened) * bpv) + ") RiskPct(" + _Ps21Rules.Num(RiskPct) + ") (see the SIZE line for the binding cap): the level stays used");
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
			ensureFloor();   // the CFG line reports the floor; an unknown floor throws here, on the first closed bar
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") levelSet(" + LevelSet + ") maxAgeSessions(" + MaxAgeSessions + ") touchStart(" + _Ps21Rules.Hhmm(m_touchStart) + " ET) deltaAtr(" + _Ps21Rules.Num(DeltaAtrLong) + "/" + _Ps21Rules.Num(DeltaAtrShort)
				+ ") deltaMinTicks(" + DeltaMinTicksLong + "/" + DeltaMinTicksShort + ") stopBufferTicks(" + StopBufferTicksLong + "/" + StopBufferTicksShort + ") targetR(" + _Ps21Rules.Num(TargetRLong) + "/" + _Ps21Rules.Num(TargetRShort)
				+ ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ") levels(Own RTH, host-side naked tracking, buffer " + _Ps21Tracker.BufferCapacity + ") session(flat-by 15:55 ET, cut-off " + NoEntryMinutesBeforeFlat
				+ " min) newsExitMin(" + (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off") + ") sizing(" + SizingMode + " risk " + _Ps21Rules.Num(RiskPct) + ") family(" + PortfolioFamily + ")");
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
