// ## 1. Identity
// Catalogue ID: PS-15
// ID mapping: PS-15 -> _PS_15_LVNTraverseAfter.Strategy.CS (class _PS_15_LVNTraverseAfter).
// Name: PS-15 LVN traverse after acceptance into the void
// Header version: 2
// Rules version: specs/strategies/26-ps-15-lvn-traverse-after-acceptance.md Rev 1.2 (locked 2026-12-27). Full-spec rebuild in place of the 2026-11-15 sandbox port.
// Study class: _PS_15_LVNTraverseAfter
// File: sandbox/_PS_15_LVNTraverseAfter.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/26-ps-15-lvn-traverse-after-acceptance.md Rev 1.2 (catalogue PS-15 with merged A2-44, sections 2.1-2.3; Keller B1 LVN = air pocket; Levy "black hole").
// Taken from the source: every LVN of the 5-session composite of completed RTH Own profiles with width >= 0.5 x ATR5 (sampled at 09:31 ET), a closed RTH 5-minute close that crosses the LVN's near edge from outside, then a later closed RTH 5-minute close beyond the LVN midpoint (still inside the far edge) within 3 bars, the market entry next bar, the stop back across the near edge - 1 tick (cost-floored), the target at the far edge - 2 ticks, flat by 15:55 ET, one attempt per trading day, the short mirror.
// Research assumption: none beyond the locked spec. The 2026-11-15 port (widest LVN only, Data1 bars treated as 5-minute bars, ATR on Data1, IsRth(), Gate / ExitMode presets, sandboxBook, far-edge target) is replaced by this rebuild; the file and class name are kept (spec 26 section 14 item 8). A2-44 (post-crossing fast-LVN continuation) is not built here (section 14 item 9).
//
// ## 3. Hypothesis
// Mechanism: little volume traded inside an LVN means few participants hold positions there to defend, so price that is accepted into the void should travel through it quickly to the next HVN. A hypothesis (catalogue PS-15, evidence C; K4 finds little thin-vs-thick traverse difference).
// Link: specs/strategies/26-ps-15-lvn-traverse-after-acceptance.md section 1. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger (long): on a closed RTH 5-minute Data2 bar (ET close in the RTH value window, (09:30, 16:00] on ES, early-close aware), for a long candidate LVN z not in a traverse: previous RTH 5-minute close < z.low and this close > z.low starts step 1 (count 0). Each later RTH 5-minute bar adds 1 to the count: count > MidBarsLong ends it (traverse-expired), close < z.low ends it (traverse-failed), close >= z.high ends it (through-far-edge), close > (z.low + z.high) / 2 and < z.high is the signal. The short side mirrors (section 5a).
// Several LVNs: each candidate is tracked separately; on a same-bar tie the midpoint nearest the signal close wins, then the wider LVN, then the lower z.low; the others end their traverse. An ended traverse may start step 1 again later while the day's attempt is unused.
// Management: none by the host. GX holds the stop, the single target and the flat-by exit; no break-even, no trail, no adds.
// Exit: GX stop PS15LS / PS15SS, target PS15LT / PS15ST at the far edge -/+ TargetOffsetTicks, flat by 15:55 ET (PS15LX / PS15SX); a news exit when NewsExitMinutes > 0.
// The host sends no exit order of its own; exitPlan is called in the same CalcBar as the entry Send, with the 5-minute signal close as the planned entry.
//
// ## 5. Timing
// Signal evaluated: closed bars only. CalcBar returns unless Bars.Status is EBarState.Close; the traverse logic runs once per new closed 5-minute Data2 bar (HtfClosedBar(2, ...)). Intra-bar order: GxMinutesToNews = minutesToNews(), exitBar(), the IsExist(2) guard, the new 5-minute bar flag, then the level sampling, the setup and the entry.
// Order sent: market next bar PS15LE / PS15SE on the Data1 bar that sees the signal close.
// Can fill: the next Data1 bar. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: one attempt per trading day, both sides together (locked, section 14 item 5). The attempt is used when the entry is sent or by a no-target / stop-beyond-entry / side-off / gate / size-0 skip at the signal; an opening-block signal (Data1 bar before 09:45 ET) ends that traverse without using the attempt.
// Same session after a stop: no.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; @NQ and @CL as replications, each with its own RTH clock from the M-INSTR row. MiniPC dxFeed has no 2024 1-minute @CL history. Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 5-minute. Data3 = 1-day (AdvDataStream).
// Data1: @ES 1-minute, dxFeed continuous unadjusted, 24h Globex template (the Own RTH profiles and the composite). Tests use data through 2024-12-31 only.
// Data2: @ES 5-minute, same symbol and template (the signal closes and ATR5, read only through HtfClosedBar).
// Further series: a 1-day series as Data3 for ThreeCap (the research chart sets AdvDataStream = 3; the input default stays 0 = not set). M-DAILY is not used (NeedsDaily stays false).
// Warmup: CompositeSessions (default 5) completed, non-partial RTH Own profiles, and 16 closed Data2 bars for ATR5 (14 true ranges); otherwise no level that day (warmup skip).
//
// ## 9. Entry and filters
// All of these must be true: the day's levels sampled with at least CompositeSessions completed profiles, a composite that does not cross a roll splice and ATR5 > 0, a candidate LVN wide enough for the side, the step 1 / step 2 traverse, the Data1 bar at or after 09:45 ET, the day's attempt unused, a target at least 1 tick beyond the entry, a stop at least 1 tick behind it, Side allows the side, not a roll-window day (IsRollWindow(day) || rollOn(1)), no EventBlackout, not inside the NewsExitMinutes window, the entry cut-off open, and a sizer q of at least 1.
// Skip when: warmup, no-composite, composite-crosses-roll, traverse-expired, traverse-failed, through-far-edge, opening-block, no-target, stop-beyond-entry, roll-window, news, event-blackout, side-off, size-0, attempt-used, entry-cutoff, tie-lost, plan-rejected, unfilled (rate-limited Info lines through logSkip).
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it (catalogue 2.1, early closes included). Only RTH 5-minute closes update the traverse, so no Globex entry is possible.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, entry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview §7.8.1), or FixedContracts in the mechanics mode. Every entry order sends q; GX plans q lots.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a rate-limited size-0 line, never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: PS15LE / PS15SE (market next bar), Contracts.UserSpecified with q in Send.
// Exit orders: GX only (prefix PS15): PS15LS / PS15SS stop, PS15LT / PS15ST target, PS15LX / PS15SX market exits (PS15LT1 / ST1 and PS15LF / SF are created by createGxOrders and unused with SingleTarget).
// Fill assumption: next bar for a market order. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: exitBar on every closed Data1 bar (GxMinutesToNews = minutesToNews() first). No break-even, no trail, no partial, no adds.
//
// ## 13. Exits
// Hard stop: long z.low - StopBufferTicksLong x tick (short z.high + StopBufferTicksShort x tick), back across the near edge, widened to the cost floor; GX EntryProvided.
// Target: GX SingleTarget, FinalTargetUnit Points, FinalTargetValue = |target - planned entry| with the target at long z.high - TargetOffsetTicksLong x tick (short z.low + TargetOffsetTicksShort x tick).
// Time exit: flat by 15:55 ET (GxConfig.SessionExit = FlatBy, FlatByHHMM = -1, early close RTH close - 5 min). TimeStopBars / TimeStopMinutes / MaxHoldDays 0. No overnight hold.
// Invalidation: none after the fill (GxInvalidate unused). A market entry that did not fill (e.g. the Portfolio Trader MM refused it) drops the GX arm on the next bar (exitDisarm).
//
// ## 14. Regimes
// Suitable: RTH sessions that accept into a fresh composite LVN and travel through it.
// Unsuitable: K4 null (no thin-row effect), news spikes, composites across a roll splice, roll-window days.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "PS").
// Engines enabled: F-COMP / F-HVN (DevelopingSource Own, OwnProfileWindow Rth, Composite(1, CompositeSessions) lvns, crossesRoll), F-SESS (sessionClock, tradingDayKey, IsRthValueBarEt, IsRollWindow), M-MTF (HtfStreams = Data2), M-EVENT (T1 -2/+10), embedded GX.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10 (no flatten). They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; 5-minute bars are read through HtfClosedBar only; the composite holds COMPLETED RTH profiles only and is sampled once at the first RTH Data1 bar (09:31 ET).
// Repaint: Not applicable (closed bars only).
// Survivorship: Not applicable
// Rolls: no entry on a roll-window day (IsRollWindow(day) || rollOn(1)); a composite across a roll splice gives no level until CompositeSessions post-roll sessions exist; traverse state is cleared at every trading-day reset; continuous unadjusted data.
// Data quality: LVN nodes come from the Own profiles' rows; ATR5 uses the high - low of a bar whose predecessor is not exactly 5 minutes earlier (a missing bar or the 17:00-18:00 ET halt). Not yet verified on a chart.
// Other: Composite() merges whatever completed profiles exist, so the warmup check counts them first; IsRth() is not used for the RTH test (it is already true on the 09:30 bar).
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core is fixed; the registered sweep is LvnWidthAtrLong / LvnWidthAtrShort {0.5, 1.0} (2 cells). The sweep stays in the catalogue.
//
// Input: Side
// Purpose: direction filter (spec 26 section 4 step 8; locked, section 14 item 6).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly skips a short signal and ShortOnly a long one, each with a rate-limited side-off Info line; the skipped signal uses the day's attempt (a gate skip, section 4 step 7).
// Interactions: the one attempt per day is shared by both sides.
// Fixed or research-tuned: fixed
//
// Input: CompositeSessions
// Purpose: the number of completed RTH Own profiles merged into the composite (catalogue PS-15; locked, section 14 item 1).
// Default: 5
// Units: sessions
// Range: 2 to 60; an invalid value logs an Error and the run takes no trades.
// Effect: the LVNs come from the composite of the last CompositeSessions completed, non-partial RTH profiles; fewer completed profiles give no level that day (warmup).
// Interactions: a longer composite crosses a roll splice more often (composite-crosses-roll) and stays blocked longer after a roll.
// Fixed or research-tuned: fixed
//
// Input: LvnWidthAtrLong / LvnWidthAtrShort
// Purpose: the minimum LVN width as a multiple of ATR5 for a long / short candidate (catalogue PS-15; locked, section 14 item 1; I1).
// Default: 0.5
// Units: multiple of ATR5 (the simple mean of 14 closed 5-minute true ranges at the 09:31 ET sampling bar); not a percentage
// Range: greater than 0; the catalogue sweep is 0.5, 1.0. An invalid value logs an Error and the run takes no trades.
// Effect: an LVN is a long candidate when z.high - z.low >= LvnWidthAtrLong x ATR5 (exact equality accepted) and a short candidate when it is >= LvnWidthAtrShort x ATR5.
// Interactions: ATR5 warm-up (no level while ATR5 is NaN); CompositeSessions (the LVN set).
// Fixed or research-tuned: research-tuned (sweep axis 0.5 / 1.0)
//
// Input: MidBarsLong / MidBarsShort
// Purpose: the closed RTH 5-minute bars after step 1 allowed for the midpoint close (catalogue PS-15; locked, section 14 item 2).
// Default: 3
// Units: 5-minute bars
// Range: 1 to 12; an invalid value logs an Error and the run takes no trades.
// Effect: the count starts at 0 on the step 1 bar and adds 1 on each later RTH 5-minute bar; a count above MidBars ends the traverse (traverse-expired). The crossing bar itself never signals.
// Interactions: the opening block (a signal before 09:45 ET ends the traverse without using the attempt).
// Fixed or research-tuned: fixed
//
// Input: StopBufferTicksLong / StopBufferTicksShort
// Purpose: the stop beyond the near edge ("back across the near edge"; locked, section 14 item 7).
// Default: 1
// Units: ticks
// Range: 0 or more; an invalid value logs an Error and the run takes no trades.
// Effect: long stop = z.low - StopBufferTicksLong x tick, short stop = z.high + StopBufferTicksShort x tick, widened to the cost floor when closer to the planned entry; a stop not at least 1 tick behind the entry skips (stop-beyond-entry).
// Interactions: the sizer's qR (risk per contract); the cost floor.
// Fixed or research-tuned: fixed
//
// Input: TargetOffsetTicksLong / TargetOffsetTicksShort
// Purpose: the target inside the far edge (catalogue "next HVN edge - 2 ticks"; locked, section 14 item 3).
// Default: 2
// Units: ticks
// Range: 0 or more; an invalid value logs an Error and the run takes no trades.
// Effect: long target = z.high - TargetOffsetTicksLong x tick, short target = z.low + TargetOffsetTicksShort x tick; a target not at least 1 tick beyond the planned entry skips (no-target).
// Interactions: the signal close (a close near the far edge can leave no target room).
// Fixed or research-tuned: fixed
//
// Input: NewsExitMinutes
// Purpose: pre-release exit and entry block before a tier-1 event (Prog 7.6).
// Default: 0 (off)
// Units: minutes
// Range: 0 to 120; an invalid value logs an Error and the run takes no trades.
// Effect: GX closes an open position this many minutes before a tier-1 release; no new entry while 0 < MinutesTo(T1) < NewsExitMinutes + the Data1 bar minutes (news skip).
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
// Purpose: the #159 shared sizer (programme overview §7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset (the research chart sets 3).
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1; AdvDataStream 0 or a Data index.
// Effect: sets the entry size through proposeSize(side, entry, structuralStop, widenedStop). ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT, family PS).
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-11-15 (kept for the 2026-12-28 rebuild). No result for this file has been read.
// catalogue-default: judge this file by its catalogue kill (traverse-to-target rate no higher than the same entry rule in HVN zones, the K4 null control run offline), catalogue section 2.3. Per-side reporting. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/Ps15Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified.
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
// journalArm name: PS15LE / PS15SE.
// logSignal tag: PS-15
// Skip / flatten lines: PS-15 CFG / LEVEL / STEP1 (Verbose) / SIGNAL / ARM / EXIT, and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the CFG, LEVEL and skip lines; Verbose for STEP1). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together, also rename the internal _Ps15Rules, _Ps15Lvn and _Ps15Day.
// The pure rules (_Ps15Rules, _Ps15Lvn, _Ps15Day) compile off-MC under PS15_OFFMC for tests/Ps15Tests; the strategy class is behind #if !PS15_OFFMC.
// No sandbox file derives from this class.
// IOG is disabled.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>PS-15 rules that do not touch MultiCharts (spec 26 sections 3, 4, 5, 5a). tests/Ps15Tests compiles this file with PS15_OFFMC.</summary>
	internal static class _Ps15Rules
	{
		/// <summary>ATR5 length: the simple mean of the last 14 closed 5-minute true ranges (spec 26 section 3; locked, section 14 item 1).</summary>
		public const int AtrLength = 14;
		/// <summary>The Data2 bar size the traverse and the ATR5 halt guard assume (spec 26 section 2).</summary>
		public const int SignalMinutes = 5;
		/// <summary>The shared 09:30-09:45 opening block (Prog 7.6a): no entry on a Data1 bar with ET close before 09:45.</summary>
		public static readonly TimeSpan EntryStartEt = new TimeSpan(9, 45, 0);

		/// <summary>Section 4 step 1 (I2): null when the day has composite levels, else the skip key. completed = the completed non-partial RTH Own
		/// profiles found (asked for up to sessions); Composite() is read only when completed >= sessions; atr5 must be a number &gt; 0.</summary>
		public static string LevelSkip(int completed, int sessions, bool hasComposite, bool crossesRoll, double atr5)
		{
			if (completed < sessions) return "warmup";
			if (!hasComposite) return "no-composite";
			if (crossesRoll) return "composite-crosses-roll";
			if (double.IsNaN(atr5) || !(atr5 > 0)) return "warmup";
			return null;
		}

		/// <summary>Section 3 (I14): the true range of bar k given bar k + 1 (the previous bar). When the two bars are not exactly minutes apart
		/// (a missing bar, or the 18:00 ET bar after the 17:00-18:00 ET halt) the previous close is not used: high - low of bar k.</summary>
		public static double TrueRange(double high, double low, double prevClose, DateTime time, DateTime prevTime, int minutes)
		{
			if (double.IsNaN(prevClose) || (time - prevTime) != TimeSpan.FromMinutes(minutes)) return high - low;
			return Math.Max(high, prevClose) - Math.Min(low, prevClose);
		}

		/// <summary>Section 3: ATR5 = the simple mean of the last n closed 5-minute true ranges. Arrays are indexed by closed bars ago (0 = the newest
		/// closed bar) and need n + 1 entries; fewer gives NaN (warm-up).</summary>
		public static double Atr(DateTime[] time, double[] high, double[] low, double[] close, int n, int minutes)
		{
			if (n < 1 || time == null || high == null || low == null || close == null) return double.NaN;
			if (time.Length < n + 1 || high.Length < n + 1 || low.Length < n + 1 || close.Length < n + 1) return double.NaN;
			double sum = 0;
			for (int k = 0; k < n; k++) sum += TrueRange(high[k], low[k], close[k + 1], time[k], time[k + 1], minutes);
			return sum / n;
		}

		/// <summary>Section 4 step 1 (I1): the LVN is a candidate for a side when its width is at least mult x ATR5 (exact equality accepted).</summary>
		public static bool Wide(double low, double high, double mult, double atr5)
		{
			if (double.IsNaN(low) || double.IsNaN(high) || double.IsNaN(atr5) || !(atr5 > 0)) return false;
			return high - low >= mult * atr5;
		}

		public static double Mid(double low, double high) { return (low + high) / 2.0; }

		/// <summary>Section 4 step 4: a signal on a Data1 bar with ET close before 09:45 is not entered (opening-block).</summary>
		public static bool OpeningBlocked(TimeSpan data1CloseEt) { return data1CloseEt < EntryStartEt; }

		/// <summary>Section 5 / 5a: the structural stop back across the near edge: long z.low - buffer x tick, short z.high + buffer x tick.</summary>
		public static double EdgeStop(int side, double low, double high, int bufferTicks, double tick) { return side > 0 ? low - Math.Max(0, bufferTicks) * tick : high + Math.Max(0, bufferTicks) * tick; }
		/// <summary>Section 5 (locked, section 14 item 3): the target inside the far edge: long z.high - offset x tick, short z.low + offset x tick.</summary>
		public static double FarTarget(int side, double low, double high, int offsetTicks, double tick) { return side > 0 ? high - Math.Max(0, offsetTicks) * tick : low + Math.Max(0, offsetTicks) * tick; }
		/// <summary>Cost floor: a stop closer than floorDistance to the entry moves out to it; 0 (no cost row) leaves it unchanged.</summary>
		public static double Widen(int side, double entry, double stop, double floorDistance)
		{
			if (floorDistance > 0 && side * (entry - stop) < floorDistance) return entry - side * floorDistance;
			return stop;
		}
		/// <summary>Section 5: the target is at least 1 tick beyond the planned entry (else no-target).</summary>
		public static bool TargetOk(int side, double entry, double target, double tick) { return !double.IsNaN(target) && side * (target - entry) >= tick - 1e-9; }
		/// <summary>Section 5: the stop is at least 1 tick behind the planned entry (else stop-beyond-entry).</summary>
		public static bool StopOk(int side, double entry, double stop, double tick) { return !double.IsNaN(stop) && side * (entry - stop) >= tick - 1e-6 * tick; }   // GX spec rev 1.4 §4.14.4 item 4: tick-relative tolerance

		/// <summary>The invalid-input list of StartCalc (an Error line and no trades when not empty). Pairs are (long, short).</summary>
		public static List<string> InputProblems(int sessions, double widthL, double widthS, int midL, int midS, int bufL, int bufS, int offL, int offS, int newsExitMinutes)
		{
			var bad = new List<string>();
			if (sessions < 2 || sessions > 60) bad.Add("CompositeSessions(" + sessions.ToString(CultureInfo.InvariantCulture) + ") must be 2..60");
			if (!(widthL > 0) || !(widthS > 0) || double.IsInfinity(widthL) || double.IsInfinity(widthS)) bad.Add("LvnWidthAtrLong / LvnWidthAtrShort must be > 0");
			if (midL < 1 || midL > 12 || midS < 1 || midS > 12) bad.Add("MidBarsLong / MidBarsShort must be 1..12");
			if (bufL < 0 || bufS < 0) bad.Add("StopBufferTicksLong / StopBufferTicksShort must be >= 0");
			if (offL < 0 || offS < 0) bad.Add("TargetOffsetTicksLong / TargetOffsetTicksShort must be >= 0");
			if (newsExitMinutes < 0 || newsExitMinutes > 120) bad.Add("NewsExitMinutes(" + newsExitMinutes.ToString(CultureInfo.InvariantCulture) + ") must be 0..120");
			return bad;
		}

		public static string Num(double v) { return double.IsNaN(v) ? "NaN" : v.ToString("0.####", CultureInfo.InvariantCulture); }
	}

	/// <summary>One composite LVN of the day and its traverse state (spec 26 section 4 steps 1-3). Side 0 = not in step 1.</summary>
	internal sealed class _Ps15Lvn
	{
		public double Low { get; private set; }
		public double High { get; private set; }
		/// <summary>Wide enough for a long (LvnWidthAtrLong) / short (LvnWidthAtrShort) traverse (I1).</summary>
		public bool LongOk { get; private set; }
		public bool ShortOk { get; private set; }
		/// <summary>+1 = a long traverse (upward) is in progress, -1 = a short traverse (downward), 0 = not in step 1.</summary>
		public int Side { get; internal set; }
		/// <summary>Closed RTH 5-minute bars counted since step 1 (0 on the step 1 bar).</summary>
		public int Count { get; internal set; }
		public double Mid { get { return _Ps15Rules.Mid(Low, High); } }
		public double Width { get { return High - Low; } }

		public _Ps15Lvn(double low, double high, bool longOk, bool shortOk) { Low = low; High = high; LongOk = longOk; ShortOk = shortOk; }

		public void End() { Side = 0; Count = 0; }
	}

	/// <summary>A traverse event on one 5-minute bar, for the log: Kind is step1, traverse-expired, traverse-failed, through-far-edge, signal or tie-lost.</summary>
	internal struct _Ps15Event
	{
		public int Index;
		public int Side;
		public string Kind;
		public _Ps15Event(int index, int side, string kind) { Index = index; Side = side; Kind = kind; }
	}

	/// <summary>The PS-15 day (spec 26 section 4): the levels sampled once per trading day, every candidate LVN's traverse, and the one attempt per
	/// trading day (both sides together). Pure state.</summary>
	internal sealed class _Ps15Day
	{
		public DateTime Day { get; private set; }
		/// <summary>The day's attempt is used (an entry sent, or a no-target / stop-beyond-entry / side-off / gate / size-0 skip at the signal).</summary>
		public bool Used { get; private set; }
		/// <summary>The levels were sampled today (the first RTH Data1 bar, ET close strictly after 09:30), with or without a level.</summary>
		public bool Sampled { get; private set; }
		/// <summary>Null when the day has levels, else the level skip key (warmup, no-composite, composite-crosses-roll).</summary>
		public string LevelSkip { get; private set; }
		public double Atr5 { get; private set; }
		public List<_Ps15Lvn> Lvns { get; private set; }
		public bool HasLevels { get { return Sampled && LevelSkip == null; } }

		public _Ps15Day() { Reset(); }

		public void Reset() { Day = DateTime.MinValue; Used = false; Sampled = false; LevelSkip = null; Atr5 = double.NaN; Lvns = new List<_Ps15Lvn>(); }

		/// <summary>Section 4 step 1: a new trading day clears the attempt, every traverse and the levels; returns true on the change.</summary>
		public bool Roll(DateTime day)
		{
			if (day == Day) return false;
			Reset(); Day = day;
			return true;
		}

		/// <summary>Section 4 step 1 (I1, I2): the day's levels, frozen for the day. levelSkip non-null = no level today. Long candidates are the LVNs at
		/// least widthLong x ATR5 wide, short candidates at least widthShort x ATR5.</summary>
		public void Sample(string levelSkip, double[] lvnLow, double[] lvnHigh, double atr5, double widthLong, double widthShort)
		{
			Sampled = true; LevelSkip = levelSkip; Atr5 = atr5; Lvns = new List<_Ps15Lvn>();
			if (levelSkip != null) return;
			int n = lvnLow == null || lvnHigh == null ? 0 : Math.Min(lvnLow.Length, lvnHigh.Length);
			for (int i = 0; i < n; i++)
			{
				bool l = _Ps15Rules.Wide(lvnLow[i], lvnHigh[i], widthLong, atr5), s = _Ps15Rules.Wide(lvnLow[i], lvnHigh[i], widthShort, atr5);
				if (l || s) Lvns.Add(new _Ps15Lvn(lvnLow[i], lvnHigh[i], l, s));
			}
		}

		public int LongCandidates { get { int n = 0; foreach (_Ps15Lvn z in Lvns) if (z.LongOk) n++; return n; } }
		public int ShortCandidates { get { int n = 0; foreach (_Ps15Lvn z in Lvns) if (z.ShortOk) n++; return n; } }

		/// <summary>Section 4 steps 2-3 / 5a on one new closed RTH 5-minute close. prevClose = the previous closed RTH 5-minute close (the previous
		/// trading day's last on the first RTH bar; NaN when none). Returns the signal side (0 = none) and its LVN index; the signalling LVN and every
		/// tie loser have their traverse ended. Events (may be null) collects what happened, for the log.</summary>
		public int Step(double close, double prevClose, int midBarsLong, int midBarsShort, List<_Ps15Event> events, out int lvn)
		{
			lvn = -1;
			if (!HasLevels || double.IsNaN(close)) return 0;
			var signals = new List<int>();
			var ended = new bool[Lvns.Count];
			for (int i = 0; i < Lvns.Count; i++)
			{
				_Ps15Lvn z = Lvns[i];
				if (z.Side == 0) continue;
				z.Count++;
				string end = null;
				if (z.Side > 0)
				{
					if (z.Count > midBarsLong) end = "traverse-expired";
					else if (close < z.Low) end = "traverse-failed";
					else if (close > z.Mid && close < z.High) signals.Add(i);
					else if (close >= z.High) end = "through-far-edge";
				}
				else
				{
					if (z.Count > midBarsShort) end = "traverse-expired";
					else if (close > z.High) end = "traverse-failed";
					else if (close < z.Mid && close > z.Low) signals.Add(i);
					else if (close <= z.Low) end = "through-far-edge";
				}
				if (end != null) { if (events != null) events.Add(new _Ps15Event(i, z.Side, end)); z.End(); ended[i] = true; }
			}
			// Step 1 (I11c): an LVN not in a traverse (and not ended on this bar) may start one while the day's attempt is unused.
			if (!Used && !double.IsNaN(prevClose))
			{
				for (int i = 0; i < Lvns.Count; i++)
				{
					_Ps15Lvn z = Lvns[i];
					if (z.Side != 0 || ended[i] || signals.Contains(i)) continue;
					if (z.LongOk && prevClose < z.Low && close > z.Low) { z.Side = +1; z.Count = 0; if (events != null) events.Add(new _Ps15Event(i, +1, "step1")); }
					else if (z.ShortOk && prevClose > z.High && close < z.High) { z.Side = -1; z.Count = 0; if (events != null) events.Add(new _Ps15Event(i, -1, "step1")); }
				}
			}
			if (signals.Count == 0) return 0;
			int best = signals[0];
			for (int k = 1; k < signals.Count; k++) if (Better(signals[k], best, close)) best = signals[k];
			int side = Lvns[best].Side;
			foreach (int i in signals)
			{
				if (i == best) continue;
				if (events != null) events.Add(new _Ps15Event(i, Lvns[i].Side, "tie-lost"));
				Lvns[i].End();
			}
			if (events != null) events.Add(new _Ps15Event(best, side, "signal"));
			Lvns[best].End();
			lvn = best;
			return side;
		}

		/// <summary>Section 4 step 3 (I11b): the same-bar tie-break: the midpoint nearest the signal close, then the wider LVN, then the lower z.low.</summary>
		private bool Better(int a, int b, double close)
		{
			_Ps15Lvn x = Lvns[a], y = Lvns[b];
			double dx = Math.Abs(x.Mid - close), dy = Math.Abs(y.Mid - close);
			if (dx != dy) return dx < dy;
			if (x.Width != y.Width) return x.Width > y.Width;
			return x.Low < y.Low;
		}

		/// <summary>Uses the day's attempt.</summary>
		public void Spend() { Used = true; }
	}
}

#if !PS15_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _PS_15_LVNTraverseAfter : _VolumeProfileFuturesBase
	{
		// Spec 26 section 8.1: typed nested enum.
		public enum ESide { Both, LongOnly, ShortOnly }   // default Both

		private const string ID = "PS-15";
		private const string RulesVersion = "spec26-rev1.2";

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public ESide Side { get; set; }
		[Input] public int CompositeSessions { get; set; }
		[Input] public double LvnWidthAtrLong { get; set; }
		[Input] public double LvnWidthAtrShort { get; set; }
		[Input] public int MidBarsLong { get; set; }
		[Input] public int MidBarsShort { get; set; }
		[Input] public int StopBufferTicksLong { get; set; }
		[Input] public int StopBufferTicksShort { get; set; }
		[Input] public int TargetOffsetTicksLong { get; set; }
		[Input] public int TargetOffsetTicksShort { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		public _PS_15_LVNTraverseAfter(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Side = ESide.Both; CompositeSessions = 5;
			LvnWidthAtrLong = 0.5; LvnWidthAtrShort = 0.5;
			MidBarsLong = 3; MidBarsShort = 3;
			StopBufferTicksLong = 1; StopBufferTicksShort = 1;
			TargetOffsetTicksLong = 2; TargetOffsetTicksShort = 2;
			NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "PS"; } }

		private IOrderMarket m_le, m_se;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_invalid, m_cfgLogged, m_floorResolved;
		private int m_floorTicks;
		private readonly _Ps15Day m_st = new _Ps15Day();
		private readonly List<_Ps15Event> m_events = new List<_Ps15Event>();
		private DateTime m_last5 = DateTime.MinValue;
		private bool m_rth5;
		private double m_c5, m_lastRth, m_prevRth;

		// The day's composite facts, for the LEVEL line.
		private int m_completed;
		private bool m_hasComp, m_crossesRoll;

		// A market entry was sent on the previous bar (the unfilled check drops the GX arm).
		private bool m_sent;

		// Trade state.
		private bool m_inTrade;
		private int m_side, m_tradeQty;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR;

		protected override void Create()
		{
			base.Create();
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   // Composite(1, n) merges completed Own RTH profiles
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			GxOrderPrefix = "PS15"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650)
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "PS15LE", EOrderAction.Buy));
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "PS15SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			HtfStreams = new[] { 2 };
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   /* Analyst MC17 (A2-13): DevelopingSource is an [Input]; the chart's saved value replaces the Create() value, so re-apply it */ DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _Ps15Rules.InputProblems(CompositeSessions, LvnWidthAtrLong, LvnWidthAtrShort, MidBarsLong, MidBarsShort, StopBufferTicksLong, StopBufferTicksShort,
				TargetOffsetTicksLong, TargetOffsetTicksShort, NewsExitMinutes);
			if (bad.Count > 0)
			{
				m_invalid = true;
				trace(ETraceLevel.Error, ID + " Error: invalid inputs, no trades this run: " + string.Join("; ", bad.ToArray()));
			}
			int d2 = barMinutes(2);
			if (d2 != _Ps15Rules.SignalMinutes && traceOn(ETraceLevel.Warning)) trace(ETraceLevel.Warning, ID + " Warning: Data2 is " + d2 + "-minute; spec 26 section 2 expects a 5-minute Data2 (the traverse counts and the ATR5 halt guard assume 5 minutes)");
		}

		private void resetRun()
		{
			m_invalid = false; m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false;
			m_st.Reset(); m_events.Clear(); m_last5 = DateTime.MinValue; m_rth5 = false; m_c5 = m_lastRth = m_prevRth = double.NaN;
			m_completed = 0; m_hasComp = m_crossesRoll = false;
			m_sent = false;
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
			else { if (m_inTrade) onFlat(); dropUnfilled(); }
			if (!IsExist(2)) { logMissingData("Data2"); return; }   // spec 26 section 4 intra-bar order (2): after exitBar, before any HtfClosedBar(2, ...)
			bool newBar = newSignalBar();   // (3): one new-bar flag; also carries the previous RTH 5-minute close while in a position
			if (pos != 0 || m_invalid) return;
			if (!m_st.Sampled && IsRthValueBarEt(ToEastern(Bars.Time[0]))) sampleLevels(day);   // I2: the first Data1 bar with ET close strictly after 09:30
			if (newBar) signalBar(day);   // (4)
		}

		/// <summary>A market entry sent on the previous bar and still flat: filled and stopped on its fill bar (GX already dropped the arm), or not
		/// filled at all (e.g. the Portfolio Trader MM refused it). An unfilled entry must not leave GX armed while flat.</summary>
		private void dropUnfilled()
		{
			if (!m_sent) return;
			m_sent = false;
			if (GxArmed) { exitDisarm(); logSkip("unfilled", "the market entry sent on the previous bar did not fill: GX arm dropped (the day stays used)"); }
		}

		/// <summary>Section 4 step 1: the first Data1 bar of a trading day (18:00 ET) clears the attempt, every traverse and the levels (m_st.Roll) and
		/// does not read the composite or ATR5 (they are sampled at 09:31 ET). The previous RTH 5-minute close is carried (I11a).</summary>
		private void newDay()
		{
			if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
			m_sent = false;
			m_completed = 0; m_hasComp = false; m_crossesRoll = false;
		}

		/// <summary>Section 4 step 1 (I1, I2): once per trading day on the first RTH Data1 bar (ET close strictly after 09:30): the composite only when
		/// CompositeSessions completed non-partial RTH Own profiles exist and it does not cross a roll splice, ATR5 at this bar, per-side candidates.</summary>
		private void sampleLevels(DateTime day)
		{
			m_completed = 0; m_hasComp = false; m_crossesRoll = false;
			try { m_completed = migrationProfiles(1, CompositeSessions).Count; } catch (Exception) { m_completed = 0; }   // OwnCompletedProfiles(n), partial sessions removed
			VpExtra comp = null;
			if (m_completed >= CompositeSessions) { try { comp = Composite(1, CompositeSessions); } catch (Exception) { comp = null; } }
			m_hasComp = comp != null;
			m_crossesRoll = m_hasComp && comp.crossesRoll;
			double atr = atr5();
			string skip = _Ps15Rules.LevelSkip(m_completed, CompositeSessions, m_hasComp, m_crossesRoll, atr);
			double[] lvnLow = null, lvnHigh = null;
			if (skip == null && comp.lvns != null)
			{
				int nl = comp.lvns.Count;
				lvnLow = new double[nl]; lvnHigh = new double[nl];
				for (int i = 0; i < nl; i++) { lvnLow[i] = comp.lvns[i].low; lvnHigh[i] = comp.lvns[i].high; }
			}
			m_st.Sample(skip, lvnLow, lvnHigh, atr, LvnWidthAtrLong, LvnWidthAtrShort);
			logLevel(day, comp != null && comp.lvns != null ? comp.lvns.Count : 0);
		}

		// ---- the signal stream ----

		/// <summary>True once per new closed 5-minute Data2 bar (M-MTF closed-bar rule). An RTH 5-minute bar (ET close in the RTH value window,
		/// IsRthValueBarEt, not IsRth()) moves the last RTH close into the previous one (I11a: carried across the overnight session).</summary>
		private bool newSignalBar()
		{
			if (BarsOfData(2).CurrentBar < 2) return false;
			DateTime t5; double o5, h5, l5, c5, v5;
			HtfClosedBar(2, 0, out t5, out o5, out h5, out l5, out c5, out v5);
			if (t5 == m_last5) return false;
			m_last5 = t5;
			m_rth5 = IsRthValueBarEt(ToEastern(t5));
			if (m_rth5) { m_prevRth = m_lastRth; m_lastRth = c5; m_c5 = c5; }
			return true;
		}

		/// <summary>Section 3 (I14): the simple mean of the last 14 CLOSED 5-minute true ranges over the 24-hour Data2 bars (PS-19:558-572), NaN in
		/// warm-up; a bar whose predecessor is not exactly 5 minutes earlier (a missing bar or the 17:00-18:00 ET halt) uses its high - low.</summary>
		private double atr5()
		{
			int n = _Ps15Rules.AtrLength;
			if (BarsOfData(2).CurrentBar < n + 2) return double.NaN;
			var t = new DateTime[n + 1]; var h = new double[n + 1]; var l = new double[n + 1]; var c = new double[n + 1];
			for (int k = 0; k <= n; k++)
			{
				double o, v;
				HtfClosedBar(2, k, out t[k], out o, out h[k], out l[k], out c[k], out v);
			}
			return _Ps15Rules.Atr(t, h, l, c, n, _Ps15Rules.SignalMinutes);
		}

		private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }   // spec 26 section 4 step 6 / section 7 (PS-02:893)

		/// <summary>The entry gates of spec 26 section 4 step 6 (roll window, EventBlackout, news window, cut-off): null when open, else the skip key.</summary>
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
			if (key == "event-blackout") return "tier-1 blackout -2/+10 at " + et.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET";
			if (key == "news") return "minutesTo(" + _Ps15Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + ")";
			return "bar " + et.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET at or after the entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + ")";
		}

		// ---- traverse, signal and entry (spec 26 sections 4, 5, 5a) ----

		private void signalBar(DateTime day)
		{
			if (!m_rth5 || !m_st.HasLevels) return;   // only RTH 5-minute closes update the traverse; no level today (logged once at sampling)
			m_events.Clear();
			int lvn;
			int side = m_st.Step(m_c5, m_prevRth, MidBarsLong, MidBarsShort, m_events, out lvn);
			string at = ToEastern(m_last5).TimeOfDay.ToString(@"hh\:mm", CultureInfo.InvariantCulture);
			foreach (_Ps15Event ev in m_events) logEvent(ev, at);
			if (side == 0) return;
			_Ps15Lvn z = m_st.Lvns[lvn];
			double tick = orderTick();
			double entry = m_c5, mid = z.Mid;
			bool lng = side > 0;   // GX spec rev 1.4 §4.14.4 steps 2, 3 and 5 (the market entry is the 5-minute close, a bar price on the grid): stops and target away from it
			double structural = roundPx(EPriceRole.Stop, lng, _Ps15Rules.EdgeStop(side, z.Low, z.High, side > 0 ? StopBufferTicksLong : StopBufferTicksShort, tick));
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, lng, _Ps15Rules.Widen(side, entry, structural, m_floorTicks * tick));
			double target = roundPx(EPriceRole.Target, lng, _Ps15Rules.FarTarget(side, z.Low, z.High, side > 0 ? TargetOffsetTicksLong : TargetOffsetTicksShort, tick));
			int bars = side > 0 ? MidBarsLong : MidBarsShort;
			var ctx = new Dictionary<string, string> { { "lvnLow", _Ps15Rules.Num(z.Low) }, { "lvnHigh", _Ps15Rules.Num(z.High) }, { "mid", _Ps15Rules.Num(mid) }, { "atr5", _Ps15Rules.Num(m_st.Atr5) },
				{ "compositeSessions", CompositeSessions.ToString(CultureInfo.InvariantCulture) }, { "target", _Ps15Rules.Num(target) }, { "close5", at } };
			if (journalOn()) trace(ETraceLevel.Journal, ID + " SIGNAL side(" + side + ") time(" + at + ") close(" + _Ps15Rules.Num(m_c5) + ") mid(" + _Ps15Rules.Num(mid) + ") stop(" + _Ps15Rules.Num(widened)
				+ ") target(" + _Ps15Rules.Num(target) + ") bars(" + bars + ") lvnLow(" + _Ps15Rules.Num(z.Low) + ") lvnHigh(" + _Ps15Rules.Num(z.High) + ")");
			if (m_st.Used) { logSkip("attempt-used", "side(" + side + ") close(" + _Ps15Rules.Num(m_c5) + ") beyond mid(" + _Ps15Rules.Num(mid) + "): the day's attempt was already used (one attempt per day, both sides together)"); signal(side, entry, widened, ctx, false); return; }
			TimeSpan d1Et = ToEastern(Bars.Time[0]).TimeOfDay;
			if (_Ps15Rules.OpeningBlocked(d1Et)) { logSkip("opening-block", "side(" + side + ") signal on the " + d1Et.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET bar before 09:45 ET: the traverse ends, the day's attempt is not used"); signal(side, entry, widened, ctx, false); return; }
			m_st.Spend();   // locked, section 14 item 5: the attempt is used by the entry or by a no-target / stop-beyond-entry / gate / size-0 skip at the signal
			if (!_Ps15Rules.TargetOk(side, entry, target, tick)) { logSkip("no-target", "side(" + side + ") entry(" + _Ps15Rules.Num(entry) + ") target(" + _Ps15Rules.Num(target) + ") not at least 1 tick beyond the entry: the day is used"); signal(side, entry, widened, ctx, false); return; }
			// GX spec rev 1.4 §4.14.4 step 4: StopOk on the rounded structural stop before the widened-stop check
			if (!_Ps15Rules.StopOk(side, entry, structural, tick))
			{
				double bpvS = 0; try { bpvS = Bars.Info.BigPointValue; } catch (Exception) { }
				logSkip("stop-beyond-entry", "side(" + side + ") entry(" + _Ps15Rules.Num(entry) + ") structuralStop(" + _Ps15Rules.Num(structural) + ") not at least 1 tick behind the entry"
					+ (double.IsNaN(structural) || double.IsInfinity(structural) ? " risk$/ct(n/a: no stop)" : !(side * (entry - structural) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _Ps15Rules.Num(Math.Abs(entry - structural) * bpvS) + ")") + ": the day is used");
				signal(side, entry, widened, ctx, false); return;
			}
			if (!_Ps15Rules.StopOk(side, entry, widened, tick)) { double bpvS = 0; try { bpvS = Bars.Info.BigPointValue; } catch (Exception) { } logSkip("stop-beyond-entry", "side(" + side + ") entry(" + _Ps15Rules.Num(entry) + ") stop(" + _Ps15Rules.Num(widened) + ") not at least 1 tick behind the entry" + (double.IsNaN(widened) || double.IsInfinity(widened) ? " risk$/ct(n/a: no stop)" : !(side * (entry - widened) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _Ps15Rules.Num(Math.Abs(entry - widened) * bpvS) + ")") + ": the day is used"); signal(side, entry, widened, ctx, false); return; }
			if (Side == ESide.LongOnly && side < 0 || Side == ESide.ShortOnly && side > 0) { logSkip("side-off", "Side(" + Side + ") blocks side(" + side + "): the day is used"); signal(side, entry, widened, ctx, false); return; }
			string g = gateKey(day);
			if (g != null) { logSkip(g, "side(" + side + ") " + gateDetail(g, day) + ": the day is used"); signal(side, entry, widened, ctx, false); return; }
			marketEntry(side, entry, structural, widened, target, ctx);
		}

		/// <summary>Section 5: every gate, the sizer (q &gt; 0) and the order are checked before exitPlan; exitPlan runs in the same CalcBar as the
		/// market Send with the 5-minute signal close as the planned entry; an entry not sent after exitPlan drops the GX arm.</summary>
		private void marketEntry(int side, double entry, double structural, double widened, double target, Dictionary<string, string> ctx)
		{
			int q = proposeSize(side, entry, structural, widened);
			if (q < 1) { sizeZero(side, entry, widened); signal(side, entry, widened, ctx, false); return; }
			IOrderMarket order = side > 0 ? m_le : m_se;
			if (order == null || !entryOpen()) { logSkip("plan-rejected", "side(" + side + ") no entry order or the cut-off closed: the day is used"); signal(side, entry, widened, ctx, false); return; }
			configureGx(entry, target);
			ExitMarket mkt = market(structural);
			string name = side > 0 ? "PS15LE" : "PS15SE";
			double gxStop = exitPlan(side > 0, entry, structural, q, mkt, name);
			if (double.IsNaN(gxStop)) { if (GxArmed) exitDisarm(); logSkip("plan-rejected", "side(" + side + ") GX exitPlan rejected the plan: the day is used"); signal(side, entry, widened, ctx, false); return; }
			bool open = entryOpen();
			if (side > 0) (entryOpen() ? m_le : null)?.Send(q);
			else (entryOpen() ? m_se : null)?.Send(q);
			if (!open) { exitDisarm(); logSkip("entry-cutoff", "side(" + side + ") the entry was not sent after exitPlan: GX arm dropped (the day is used)"); signal(side, entry, widened, ctx, false); return; }
			m_sent = true;
			armed(name, side, entry, structural, gxStop, target, q, ctx);
		}

		// ---- GX (spec 26 section 5) ----

		private void configureGx(double plannedEntry, double target)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = ETargetMode.SingleTarget; GxConfig.T1Value = 0;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points;
			GxConfig.FinalTargetValue = Math.Abs(target - plannedEntry);   // the far edge -/+ TargetOffsetTicks from the planned entry (locked, section 14 item 3)
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = -1;   // the default flat-by (GX resolves -1 from the regular session: 15:55 ET, early-close aware; = flatByExchangeHhmm(-1)); no overnight hold
			GxConfig.MaxHoldDays = 0;
			GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;
			GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;   // a no-op under SingleTarget, set explicitly (spec 26 N2)
			GxConfig.NewsExitMinutes = NewsExitMinutes;
			GxConfig.ExitControl = EExitControl.None;
		}

		private ExitMarket market(double structural)
		{
			ExitMarket mkt = new ExitMarket();
			mkt.Tick = orderTick(); mkt.FloorTicks = m_floorTicks;
			try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			mkt.EntryStop = structural;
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
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _Ps15Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") plannedR$(" + _Ps15Rules.Num(rDollars) + ") pnl$(" + _Ps15Rules.Num(pnl) + ")");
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

		/// <summary>Section 9: STEP1 at Verbose; an ended traverse through logSkip with its reason (Info, rate-limited per reason per trading day).</summary>
		private void logEvent(_Ps15Event ev, string at)
		{
			_Ps15Lvn z = m_st.Lvns[ev.Index];
			if (ev.Kind == "signal") return;   // the SIGNAL line follows
			if (ev.Kind == "step1")
			{
				if (traceOn(ETraceLevel.Verbose)) trace(ETraceLevel.Verbose, ID + " STEP1 side(" + ev.Side + ") time(" + at + ") lvnLow(" + _Ps15Rules.Num(z.Low) + ") lvnHigh(" + _Ps15Rules.Num(z.High) + ") close(" + _Ps15Rules.Num(m_c5) + ")");
				return;
			}
			logSkip(ev.Kind, "side(" + ev.Side + ") lvn(" + _Ps15Rules.Num(z.Low) + "-" + _Ps15Rules.Num(z.High) + ") close(" + _Ps15Rules.Num(m_c5) + ") at(" + at + " ET)"
				+ (ev.Kind == "tie-lost" ? ": another LVN completed step 2 on the same bar (nearest midpoint, wider, lower low wins)" : ": the traverse ends (it may restart step 1 later)"));
		}

		private void armed(string name, int side, double entry, double structural, double widened, double target, int q, Dictionary<string, string> ctx)
		{
			signal(side, entry, widened, ctx, true);
			if (!journalOn()) return;
			journalArm(name, entry, widened, target, ctx);
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			trace(ETraceLevel.Journal, ID + " ARM " + name + " side(" + side + ") entry(" + _Ps15Rules.Num(entry) + ") stop(" + _Ps15Rules.Num(structural) + ") widenedStop(" + _Ps15Rules.Num(widened) + ") target(" + _Ps15Rules.Num(target)
				+ ") qty(" + q + ") R$(" + _Ps15Rules.Num(q * Math.Abs(entry - widened) * bpv) + ") floorTicks(" + m_floorTicks + ")");
		}

		private void sizeZero(int side, double entry, double widened)
		{
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			logSkip("size-0", "side(" + side + ") entry(" + _Ps15Rules.Num(entry) + ") widenedStop(" + _Ps15Rules.Num(widened) + ") risk$/ct(" + _Ps15Rules.Num(Math.Abs(entry - widened) * bpv) + ") (see the SIZE line for the binding cap): the day is used");
		}

		private void signal(int side, double price, double stop, Dictionary<string, string> ctx, bool taken)
		{
			logSignal(ID, side, price, double.IsNaN(stop) ? price : stop, ctx, taken);
		}

		/// <summary>Once per trading day, at the level sampling: the LEVEL line and the level skip key when the day has no level.</summary>
		private void logLevel(DateTime day, int lvns)
		{
			if (m_st.LevelSkip != null) logSkip(m_st.LevelSkip, "no level today: completed(" + m_completed + ") compositeSessions(" + CompositeSessions + ") composite(" + (m_hasComp ? "yes" : "none") + ") crossesRoll(" + m_crossesRoll + ") atr5(" + _Ps15Rules.Num(m_st.Atr5) + ")");
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " LEVEL day(" + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ") compositeSessions(" + CompositeSessions + ") completed(" + m_completed + ") lvns(" + lvns + ") candidates(long " + m_st.LongCandidates
				+ " short " + m_st.ShortCandidates + ") atr5(" + _Ps15Rules.Num(m_st.Atr5) + ") crossesRoll(" + m_crossesRoll + ") level(" + (m_st.LevelSkip ?? "ok") + ")");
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
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") compositeSessions(" + CompositeSessions + ") lvnWidthAtr(" + _Ps15Rules.Num(LvnWidthAtrLong) + "/" + _Ps15Rules.Num(LvnWidthAtrShort)
				+ ") midBars(" + MidBarsLong + "/" + MidBarsShort + ") stopBufferTicks(" + StopBufferTicksLong + "/" + StopBufferTicksShort + ") targetOffsetTicks(" + TargetOffsetTicksLong + "/" + TargetOffsetTicksShort
				+ ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ") atr5(" + _Ps15Rules.AtrLength + " closed 5m TR) session(entries 09:45 ET to the cut-off, flat-by 15:55 ET, cut-off " + NoEntryMinutesBeforeFlat + " min) newsExitMin("
				+ (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off") + ") sizing(" + SizingMode + " risk " + _Ps15Rules.Num(RiskPct) + ") family(" + PortfolioFamily + ")");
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
