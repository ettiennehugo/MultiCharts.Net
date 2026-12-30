// ## 1. Identity
// Catalogue ID: A2-12
// ID mapping: A2-12 -> _A2_12_VwapTwapDivergence.Strategy.CS (class _A2_12_VwapTwapDivergence).
// Name: A2-12 VWAP minus TWAP divergence as an inventory signal
// Header version: 2
// Rules version: specs/strategies/12-a2-12-vwap-twap-divergence.md Rev 1.4 (locked 2026-12-27). Full-spec rebuild in place of the 2026-11-15 sandbox port.
// Study class: _A2_12_VwapTwapDivergence
// File: sandbox/_A2_12_VwapTwapDivergence.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/12-a2-12-vwap-twap-divergence.md Rev 1.4 (catalogue A2-12, sections 2.1-2.3; A2 original from the Telonics placebo design).
// Taken from the source: D = (sVWAP - sTWAP) / ATR30 on the first closed Data1 bar at or after 11:00 ET; long when D > 0.25 and the close is above sVWAP (short mirror); market entry next bar; stop 1 x ATR30 from the decision close, cost-floored; exit on a 30-minute close across sVWAP or flat by 15:55 ET; one decision per session.
// Research assumption: none beyond the locked spec. sVWAP is a local RTH accumulator from 09:30 ET (Ticks weight when Volume <= 0); sTWAP is the equal-weight mean of the 1-minute closes from 09:30 ET through the decision bar; ATR30 is the port's Wilder ATR(14) of 30-minute true ranges built from RTH-only Data1 bars (locked items 2, 3 and 8). The event study is offline post-processing of the A2-12 DECIDE lines, not a switch in this file (locked item 1).
//
// ## 3. Hypothesis
// Mechanism: if VWAP ~ TWAP, volume carried no price information; a large gap means volume concentrated away from the time-centre, i.e. one-sided participation that may continue into the afternoon (catalogue A2-12, a hypothesis).
// Link: specs/strategies/12-a2-12-vwap-twap-divergence.md section 1. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: on the first closed Data1 bar at or after DecisionHHMM (11:00 ET) the host computes D = (sVWAP - sTWAP) / ATR30. Long when D > DeltaMinLong and the decision close > sVWAP; short (SHORT SIDE UNCONFIRMED - testing must confirm short-side trades) when D < -DeltaMinShort and the decision close < sVWAP.
// Management: on every Data1 bar that ends a 30-minute bucket (ET close time :00 or :30) while in position, a close across the live sVWAP (long below, short above) sets GxInvalidate = true; GX exits at market next bar. No target, no break-even, no trail, no adds.
// Exit: GX stop A212LS / A212SS, market exits A212LX / A212SX (VWAP-cross through GxInvalidate, flat by 15:55 ET, news exit when NewsExitMinutes > 0).
// The host sends no exit order of its own; exitPlan is called in the same CalcBar as the entry Send.
//
// ## 5. Timing
// Signal evaluated: closed bars only. CalcBar returns unless Bars.Status is EBarState.Close. sVWAP, sTWAP and the ATR30 buckets update on closed Data1 bars with ET close time in (09:30, 16:00] (explicit ET test, not IsRth(), which also counts the bar stamped 09:30).
// Order sent: market next bar A212LE / A212SE on the decision bar.
// Can fill: the next Data1 bar. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: none. One decision per session: the day is marked decided on the decision bar whether or not a trade follows.
// Same session after a stop: no new entry that session.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; @NQ as correlated replication. Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute.
// Data1: @ES 1-minute (24h Globex template), dxFeed continuous unadjusted. Tests use data through 2024-12-31 only.
// Data2: Not applicable. 30-minute buckets are built from Data1.
// Further series: a 1-day series named by AdvDataStream for ThreeCap.
// Warmup: AtrLength (14) completed RTH 30-minute buckets, carried across sessions (about 2 sessions on a fresh chart), plus at least one bar in today's sVWAP / sTWAP window.
//
// ## 9. Entry and filters
// All of these must be true: the decision bar (first closed Data1 bar at or after DecisionHHMM, not after 16:00 ET), ATR30 warm (AtrLength completed buckets, ATR30 > 0), at least one bar in the sVWAP / sTWAP window and sVWAP known, the D rule and the close-vs-sVWAP rule, the Side input allows the side, not a roll-window day (IsRollWindow(day) || rollOn(1)), no EventBlackout, not inside the NewsExitMinutes window, the entry cutoff is open, flat, and a sizer q of at least 1.
// Skip when: warmup, setup-not-met, side-off, roll-window, event-blackout, news, cutoff, position-open, size-0, plan-rejected, not-filled (rate-limited Info lines through logSkip, each naming the condition and its values).
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it (catalogue 2.1, early closes included).
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, entry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview §7.8.1), or FixedContracts in the mechanics mode. Every entry order sends q; GX plans q lots.
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a rate-limited size-0 line, never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: A212LE / A212SE (market next bar, Contracts.UserSpecified with q in Send).
// Exit orders: GX only (prefix A212): A212LS / A212SS stop, A212LX / A212SX market exits. The host creates no exit orders and sends no A212LX / A212SX / A212LS.
// Fill assumption: next bar for the market entry. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: GxMinutesToNews = minutesToNews() then exitBar on every closed Data1 bar. On a bucket-ending bar (ET :00 / :30) a close across the live sVWAP sets GxInvalidate = true (VwapCrossExit). No break-even, no trail, no partial, no adds.
//
// ## 13. Exits
// Hard stop: decision close - StopAtrLong x ATR30 (short: + StopAtrShort x ATR30), widened to the cost floor; GX EntryProvided.
// Target: none (GX TargetMode None).
// Time exit: flat by 15:55 ET (GxConfig.SessionExit = FlatBy, FlatByHHMM left at its default -1 = RTH close - 5 min, early-close aware). No overnight hold.
// Invalidation: the 30-minute close across sVWAP (GxInvalidate, GX reason INVALIDATE, logged as VWAP-CROSS); a market entry that did not fill drops the GX arm (exitDisarm).
//
// ## 14. Regimes
// Suitable: sessions where the morning's volume concentrates on one side of the time-weighted price.
// Unsuitable: balanced, two-sided mornings (small |D|); roll-window days; tier-1 news windows.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "VW").
// Engines enabled: F-SESS (ToEastern, tradingDayKey), M-EVENT (T1 -2/+10), M-INSTR (cost floor, margin rows), embedded GX. F-VWAP Session slot only for the ChartSession comparison cell.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10 (no flatten), Vwap1Type = Session on Data1 only when VwapAnchor = ChartSession. They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; sVWAP, sTWAP and the buckets use closed bars only.
// Repaint: Not applicable (closed bars only).
// Survivorship: Not applicable
// Rolls: no entry on a roll-window day (IsRollWindow(day) || rollOn(1)); continuous unadjusted data; the ATR30 buckets keep running through roll days.
// Data quality: Data1 reads past MaxBarsBack 49 fail, so sVWAP, sTWAP and the 30-minute buckets live in member variables, never deep Bars[k] reads. A zero-volume bar weighs by its Ticks (F-VWAP fallback).
// Other: the buckets are keyed on the bar's ET close time minus 1 minute, so a bucket holds the bars stamped (:00, :30] or (:30, :00] and ends on the bar stamped :30 or :00, the bars on which the VWAP-cross exit is checked. Only sVWAP and sTWAP reset daily; the buckets and Wilder ATR30 are carried across sessions.
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core is fixed; the registered sweep is DeltaMinLong / DeltaMinShort {0.25, 0.5} (2 cells). The sweep stays in the catalogue.
//
// Input: Side
// Purpose: direction filter (spec 12 section 4 step 8; locked item 4).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly skips short decisions and ShortOnly skips long ones, each with a rate-limited side-off Info line; the day stays decided.
// Interactions: the one decision per session is shared by both sides; the side itself comes from the sign of D and the close vs sVWAP.
// Fixed or research-tuned: fixed
//
// Input: DecisionHHMM
// Purpose: the decision time (spec 12 section 4 step 2).
// Default: 1100
// Units: ET clock, HHMM
// Range: a valid HHMM with 0930 < value < 1530 (otherwise invalid: an Error line, no trades this run)
// Effect: the first closed Data1 bar whose ET close time is at or after this time (and not after 16:00 ET) is the decision bar; sTWAP stops there and D is computed there.
// Interactions: NoEntryMinutesBeforeFlat (a decision inside the cut-off window skips with cutoff).
// Fixed or research-tuned: fixed (catalogue A2-12)
//
// Input: DeltaMinLong
// Purpose: the long D threshold (spec 12 section 4 step 5).
// Default: 0.25
// Units: multiple of ATR30
// Range: greater than 0 (0 or less is invalid: an Error line, no trades this run)
// Effect: a long needs D > DeltaMinLong (strict) and the decision close > sVWAP; otherwise setup-not-met.
// Interactions: ATR30 must be warm; StopAtrLong sets the stop.
// Fixed or research-tuned: research-tuned (sweep axis {0.25, 0.5})
//
// Input: DeltaMinShort
// Purpose: the short D threshold (spec 12 section 5a).
// Default: 0.25
// Units: multiple of ATR30
// Range: greater than 0 (0 or less is invalid: an Error line, no trades this run)
// Effect: a short needs D < -DeltaMinShort (strict) and the decision close < sVWAP; otherwise setup-not-met.
// Interactions: ATR30 must be warm; StopAtrShort sets the stop.
// Fixed or research-tuned: research-tuned (sweep axis {0.25, 0.5})
//
// Input: StopAtrLong
// Purpose: the long stop distance (spec 12 section 5).
// Default: 1.0
// Units: multiple of ATR30
// Range: greater than 0 (0 or less is invalid: an Error line, no trades this run)
// Effect: the long stop sits StopAtrLong x ATR30 below the decision close, widened to the cost floor when shorter.
// Interactions: the sizer risk (qR) follows the widened stop distance.
// Fixed or research-tuned: fixed (catalogue A2-12)
//
// Input: StopAtrShort
// Purpose: the short stop distance (spec 12 section 5a).
// Default: 1.0
// Units: multiple of ATR30
// Range: greater than 0 (0 or less is invalid: an Error line, no trades this run)
// Effect: the short stop sits StopAtrShort x ATR30 above the decision close, widened to the cost floor when shorter.
// Interactions: the sizer risk (qR) follows the widened stop distance.
// Fixed or research-tuned: fixed (catalogue A2-12)
//
// Input: AtrLength
// Purpose: the Wilder length of ATR30 (spec 12 section 3; locked item 3).
// Default: 14
// Units: completed RTH 30-minute buckets
// Range: 1 or more (less is invalid: an Error line, no trades this run)
// Effect: ATR30 = Wilder (ATR x (AtrLength - 1) + TR) / AtrLength; warmup until AtrLength buckets have completed (carried across sessions).
// Interactions: shared by both sides; D and both stops divide or multiply by ATR30.
// Fixed or research-tuned: fixed
//
// Input: VwapAnchor
// Purpose: the sVWAP anchor (spec 12 section 3; locked item 2).
// Default: RthLocal
// Units: enum EA212VwapAnchor { RthLocal, ChartSession }
// Range: RthLocal, ChartSession
// Effect: RthLocal: the local RTH accumulator from 09:30 ET (primary). ChartSession: F-VWAP CurrentVwap1 with the chart-session reset (18:00 ET on Globex), a comparison cell.
// Interactions: the same anchor is used for D, the close-vs-sVWAP rule and the VWAP-cross exit.
// Fixed or research-tuned: research-tuned (comparison cell)
//
// Input: VwapCrossExit
// Purpose: the 30-minute close across sVWAP exit (spec 12 section 5; locked item 5).
// Default: true
// Units: bool
// Range: true, false
// Effect: true: a bucket-ending bar (ET :00 / :30) whose close is across the live sVWAP while in position sets GxInvalidate (GX exits at market next bar). false: only the stop, flat-by and news exits remain.
// Interactions: VwapAnchor chooses the sVWAP that is compared.
// Fixed or research-tuned: fixed (catalogue A2-12)
//
// Input: NewsExitMinutes
// Purpose: pre-release exit and entry gate before a tier-1 event (spec 12 section 7).
// Default: 0 (off)
// Units: minutes
// Range: 0 to 120 (outside is invalid: an Error line, no trades this run)
// Effect: when above 0, GX exits before a tier-1 release (GxMinutesToNews = minutesToNews() before every exitBar) and 0 < MinutesTo(T1) < NewsExitMinutes + Data1 bar minutes blocks the entry (news).
// Interactions: EventBlackout -2/+10 (always on) blocks entries separately (event-blackout).
// Fixed or research-tuned: fixed
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: no new entry in the last N minutes before the date-aware flat-by cutoff (catalogue 2.1: no new entries after 15:30; flat by 15:55).
// Default: 25 minutes (owner 2026-11-22 22:50 CT).
// Units: minutes
// Range: 0 or more (a negative value is invalid: an Error line, no trades this run). 0 disables the window (the flat-by cutoff itself still blocks).
// Effect: an entry order is not sent when its fill bar (the next bar) would end at or after the cutoff minus N minutes (cutoff skip). An early close moves it (ES 13:10 ET flat: none from 12:45 ET).
// Interactions: the flat-by cutoff (GX FlatBy, early-close aware).
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview §7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset.
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1; AdvDataStream 0 or a Data index.
// Effect: sets the entry size through proposeSize(side, entry, structuralStop, widenedStop). ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT); q < 1 skips (size-0), never a forced 1.
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-11-15 (kept for the 2026-12-27 rebuild). No result for this file has been read.
// catalogue-default: judge this file only after the offline event study passes (top-vs-bottom D quintile afternoon spread > 0.15 ATR with a session-bootstrap CI excluding 0; otherwise killed), then by catalogue section 2.3 and the A2 generic kill. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/A212Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified.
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
// Uncertainty: no run yet; the event study has not run; the short side is unconfirmed until the 20-trade short review; the holdout is still sealed.
// No automatic retune. No autonomous live trading. A later parameter change is a new set, written offline.
//
// ## 21. Log diagnostics
// journalArm name: A212LE / A212SE.
// logSignal tag: A2-12
// Skip / flatten lines: A2-12 CFG / DECIDE / ARM / VWAP-CROSS / EXIT, and logSkip reasons (section 9). The DECIDE line (Info, once per session, traded or not) is the event-study record.
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the CFG, DECIDE and skip lines). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together, also rename the internal _A212Rules, A212RthVwapAccumulator, A212Atr30 and _A212Day.
// The pure rules (_A212Rules, A212RthVwapAccumulator, A212Atr30, _A212Day) compile off-MC under A212_OFFMC for tests/A212Tests; the strategy class is behind #if !A212_OFFMC.
// No sandbox file derives from this class. A2-12 does not reference VW-01's Vw01RthVwapAccumulator.
// IOG is disabled.


using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>A2-12 rules that do not touch MultiCharts (spec 12 sections 3, 4, 5, 5a, 8). tests/A212Tests compiles this file with A212_OFFMC.</summary>
	internal static class _A212Rules
	{
		/// <summary>Spec 12 section 3 (I2): the RTH window is the Data1 bars with ET close time in (09:30, 16:00].</summary>
		public static readonly TimeSpan RthFrom = new TimeSpan(9, 30, 0), RthEnd = new TimeSpan(16, 0, 0);
		/// <summary>Section 2 (I1): 30-minute buckets keyed on the ET close time minus 1 minute.</summary>
		public const int BucketMinutes = 30;
		private static readonly long BucketTicks = TimeSpan.FromMinutes(BucketMinutes).Ticks;

		/// <summary>sVWAP and the ATR30 buckets take this bar (ET close time in (09:30, 16:00]; the bar stamped 09:30 closes before the open).</summary>
		public static bool InRth(TimeSpan closeEt) { return closeEt > RthFrom && closeEt <= RthEnd; }
		/// <summary>sTWAP takes this bar: in the RTH window and the day not yet decided (the decision bar itself is included, R1 / R2).</summary>
		public static bool InTwap(TimeSpan closeEt, bool decided) { return !decided && InRth(closeEt); }
		/// <summary>Section 4 step 2 (N5): the first closed Data1 bar at or after DecisionHHMM, and not after 16:00 ET, decides the day.</summary>
		public static bool DecideNow(TimeSpan closeEt, int decisionHhmm) { return closeEt >= Hhmm(decisionHhmm) && closeEt <= RthEnd; }

		/// <summary>Section 2 (I1): the bucket a bar belongs to = its ET close time minus 1 minute, floored to 30 minutes (the bucket start).</summary>
		public static DateTime BucketKey(DateTime closeEt)
		{
			DateTime t = closeEt.AddMinutes(-1);
			return new DateTime(t.Ticks - t.Ticks % BucketTicks, t.Kind);
		}
		/// <summary>The bar ends a 30-minute bucket: its ET close time is on :00 or :30 (the VWAP-cross exit bars, et.Minute % 30 == 0).</summary>
		public static bool BucketEnd(DateTime closeEt) { return closeEt.Ticks % BucketTicks == 0; }

		/// <summary>True range of a bucket with the previous bucket close (NaN before the first completed bucket: high - low).</summary>
		public static double TrueRange(double high, double low, double prevClose)
		{
			double tr = high - low;
			if (!double.IsNaN(prevClose)) tr = Math.Max(tr, Math.Max(Math.Abs(high - prevClose), Math.Abs(low - prevClose)));
			return tr;
		}
		/// <summary>Section 3 (locked item 3): the port's Wilder update; the first bucket seeds ATR30 with its TR.</summary>
		public static double Wilder(double prevAtr, int count, double tr, int length)
		{
			if (count <= 1 || double.IsNaN(prevAtr)) return tr;
			return (prevAtr * (length - 1) + tr) / length;
		}

		/// <summary>Section 4 step 3 (N5): warm when AtrLength buckets completed, ATR30 &gt; 0, at least one bar in the window and sVWAP known.</summary>
		public static bool Warm(int atrCount, int atrLength, double atr, int windowBars, double svwap, out string detail)
		{
			detail = null;
			if (atrCount >= atrLength && atr > 0 && windowBars >= 1 && !double.IsNaN(svwap) && svwap > 0) return true;
			detail = "atrCount(" + atrCount.ToString(CultureInfo.InvariantCulture) + ") of AtrLength(" + atrLength.ToString(CultureInfo.InvariantCulture) + ") atr30(" + Num(atr) + ") windowBars(" + windowBars.ToString(CultureInfo.InvariantCulture) + ") svwap(" + Num(svwap) + ")";
			return false;
		}

		/// <summary>Section 3: D = (sVWAP - sTWAP) / ATR30; NaN when any input is unknown or ATR30 is not positive.</summary>
		public static double Divergence(double svwap, double stwap, double atr30)
		{
			if (double.IsNaN(svwap) || double.IsNaN(stwap) || !(atr30 > 0)) return double.NaN;
			return (svwap - stwap) / atr30;
		}

		/// <summary>Sections 4 step 5 and 5a: +1 when D &gt; DeltaMinLong and close &gt; sVWAP, -1 when D &lt; -DeltaMinShort and close &lt; sVWAP, else 0 (strict).</summary>
		public static int SideOf(double d, double close, double svwap, double deltaMinLong, double deltaMinShort)
		{
			if (double.IsNaN(d) || double.IsNaN(svwap)) return 0;
			if (d > deltaMinLong && close > svwap) return +1;
			if (d < -deltaMinShort && close < svwap) return -1;
			return 0;
		}

		/// <summary>Section 5: the structural stop StopAtr x ATR30 from the decision close (long below, short above).</summary>
		public static double AtrStop(int side, double close, double atr30, double stopAtr) { return close - side * stopAtr * atr30; }
		/// <summary>Cost floor: a stop closer than floorDistance to the entry moves out to it; 0 (no cost row) leaves it unchanged.</summary>
		public static double Widen(int side, double entry, double stop, double floorDistance)
		{
			if (floorDistance > 0 && side * (entry - stop) < floorDistance) return entry - side * floorDistance;
			return stop;
		}
		/// <summary>True when the stop sits on the loss side of the entry (a plan exitPlan and the sizer can use).</summary>

		/// <summary>GX spec rev 1.4 §4.14.4 step 4: the stop is at least 1 tick beyond the planned entry; tick-relative tolerance 1e-6 x tick, exact on grid prices for any tick size.</summary>
		public static bool StopOk(int side, double entry, double stop, double tick)
		{
			if (double.IsNaN(entry) || double.IsNaN(stop)) return false;
			double tol = 1e-6 * tick;
			return side > 0 ? stop <= entry - tick + tol : side < 0 && stop >= entry + tick - tol;
		}
		public static bool StopValid(int side, double entry, double stop) { return !double.IsNaN(entry) && !double.IsNaN(stop) && side * (entry - stop) > 0; }

		/// <summary>Section 5 / 5a: on a bucket-ending bar in position, a close across the live sVWAP (long below, short above) invalidates the trade.</summary>
		public static bool VwapCrossDue(int side, double close, double svwap, bool bucketEnd)
		{
			if (!bucketEnd || side == 0 || double.IsNaN(svwap)) return false;
			return side > 0 ? close < svwap : close > svwap;
		}
		/// <summary>Section 9: GX's INVALIDATE close is the VWAP-cross exit; every other reason is kept.</summary>
		public static string ExitLabel(string gxReason) { return gxReason == "INVALIDATE" ? "VWAP-CROSS" : gxReason; }

		/// <summary>An ET clock HHMM as a TimeSpan (no validation).</summary>
		public static TimeSpan Hhmm(int hhmm) { return new TimeSpan(hhmm / 100, hhmm % 100, 0); }
		public static bool ValidHhmm(int hhmm) { return hhmm >= 0 && hhmm <= 2359 && hhmm % 100 <= 59; }

		/// <summary>The invalid-input list of StartCalc (an Error line and no trades when not empty). Pairs are (long, short).</summary>
		public static List<string> InputProblems(int decisionHhmm, double deltaL, double deltaS, double stopL, double stopS, int atrLength, int newsExitMinutes, int noEntryMinutesBeforeFlat)
		{
			var bad = new List<string>();
			if (!ValidHhmm(decisionHhmm) || decisionHhmm <= 930 || decisionHhmm >= 1530) bad.Add("DecisionHHMM(" + decisionHhmm.ToString(CultureInfo.InvariantCulture) + ") must be a valid HHMM in (0930, 1530)");
			if (!(deltaL > 0) || !(deltaS > 0)) bad.Add("DeltaMinLong / DeltaMinShort must be > 0");
			if (!(stopL > 0) || !(stopS > 0)) bad.Add("StopAtrLong / StopAtrShort must be > 0");
			if (atrLength < 1) bad.Add("AtrLength(" + atrLength.ToString(CultureInfo.InvariantCulture) + ") must be >= 1");
			if (newsExitMinutes < 0 || newsExitMinutes > 120) bad.Add("NewsExitMinutes(" + newsExitMinutes.ToString(CultureInfo.InvariantCulture) + ") must be 0..120");
			if (noEntryMinutesBeforeFlat < 0) bad.Add("NoEntryMinutesBeforeFlat(" + noEntryMinutesBeforeFlat.ToString(CultureInfo.InvariantCulture) + ") must be >= 0");
			return bad;
		}

		/// <summary>Section 4 step 1: one closed Data1 bar by its ET close time. Bars outside (09:30, 16:00] ET are ignored; inside, today's sVWAP
		/// (through 16:00 ET) and sTWAP (through the decision bar) update, and the carried-over ATR30 buckets take the bar (RTH-only, locked item 8).</summary>
		public static void Accumulate(_A212Day day, A212Atr30 atr30, DateTime closeEt, double high, double low, double close, double volume, double ticks)
		{
			TimeSpan et = closeEt.TimeOfDay;
			if (!InRth(et)) return;
			day.Bar(et, high, low, close, volume, ticks);
			atr30.Add(closeEt, high, low, close);
		}

		public static string Num(double v) { return double.IsNaN(v) ? "NaN" : v.ToString("0.####", CultureInfo.InvariantCulture); }
	}

	/// <summary>Spec 12 section 3 (locked item 2, I3, I4): A2-12's own RTH VWAP accumulator, sum(typical x weight) / sum(weight), typical = (H + L + C) / 3
	/// (the close when H or L is not positive, as F-VWAP), weight = Volume or Ticks when Volume &lt;= 0 (F-VWAP fallback). Not VW-01's accumulator.</summary>
	internal sealed class A212RthVwapAccumulator
	{
		private double m_sumW, m_sumPW;
		public int Count { get; private set; }
		public double Vwap { get { return m_sumW > 0 ? m_sumPW / m_sumW : double.NaN; } }

		public void Reset() { m_sumW = 0; m_sumPW = 0; Count = 0; }

		/// <summary>Adds one closed bar; a bar with no volume and no ticks counts as a bar but adds no weight.</summary>
		public void Add(double high, double low, double close, double volume, double ticks)
		{
			double tp = high > 0 && low > 0 ? (high + low + close) / 3.0 : close;
			double w = volume > 0 ? volume : ticks > 0 ? ticks : 0;
			m_sumW += w; m_sumPW += tp * w;
			Count++;
		}
	}

	/// <summary>Spec 12 section 3 (locked items 3 and 8, I1, B2): Wilder ATR(AtrLength) of 30-minute true ranges from RTH-only Data1 bars. A bucket holds the
	/// bars whose ET close time minus 1 minute falls in it and completes on its bar stamped :00 / :30 (or when a later bucket's first bar arrives).
	/// Carried across sessions: only Clear (StartCalc) resets it.</summary>
	internal sealed class A212Atr30
	{
		private DateTime m_key = DateTime.MinValue;
		private double m_high, m_low, m_close;
		private bool m_open;
		public int Length { get; private set; }
		public int Count { get; private set; }
		public double Atr { get; private set; }
		public double PrevClose { get; private set; }
		public double LastTr { get; private set; }

		public A212Atr30(int length) { Clear(length); }

		public void Clear(int length)
		{
			Length = Math.Max(1, length); Count = 0; Atr = double.NaN; PrevClose = double.NaN; LastTr = double.NaN;
			m_key = DateTime.MinValue; m_open = false; m_high = m_low = m_close = double.NaN;
		}

		/// <summary>One closed RTH Data1 bar by its ET close time; true when a bucket completed on this call.</summary>
		public bool Add(DateTime closeEt, double high, double low, double close)
		{
			bool done = false;
			DateTime key = _A212Rules.BucketKey(closeEt);
			if (m_open && key != m_key) done = complete();
			if (!m_open) { m_open = true; m_key = key; m_high = high; m_low = low; m_close = close; }
			else { m_high = Math.Max(m_high, high); m_low = Math.Min(m_low, low); m_close = close; }
			if (_A212Rules.BucketEnd(closeEt)) done |= complete();
			return done;
		}

		private bool complete()
		{
			if (!m_open) return false;
			double tr = _A212Rules.TrueRange(m_high, m_low, PrevClose);
			Count++;
			Atr = _A212Rules.Wilder(Atr, Count, tr, Length);
			LastTr = tr; PrevClose = m_close; m_open = false;
			return true;
		}
	}

	/// <summary>The A2-12 trading-day record (spec 12 section 4): today's sVWAP and sTWAP (reset daily), the one decision and the pending market entry.</summary>
	internal sealed class _A212Day
	{
		public readonly A212RthVwapAccumulator Vwap = new A212RthVwapAccumulator();
		public DateTime Day { get; private set; }
		public double TwapSum { get; private set; }
		public int TwapN { get; private set; }
		public bool Decided { get; private set; }
		public double Twap { get { return TwapN > 0 ? TwapSum / TwapN : double.NaN; } }

		public _A212Day() { Reset(); }

		public void Reset() { Day = DateTime.MinValue; Vwap.Reset(); TwapSum = 0; TwapN = 0; Decided = false; }

		/// <summary>A new trading day resets only sVWAP, sTWAP and the decision (B2: never the ATR30 buckets); returns true on the change.</summary>
		public bool Roll(DateTime day)
		{
			if (day == Day) return false;
			Reset(); Day = day;
			return true;
		}

		/// <summary>One closed Data1 bar by its ET close time: sVWAP through 16:00 ET (R1), sTWAP through the decision bar (R1 / R2).</summary>
		public void Bar(TimeSpan closeEt, double high, double low, double close, double volume, double ticks)
		{
			if (!_A212Rules.InRth(closeEt)) return;
			Vwap.Add(high, low, close, volume, ticks);
			if (_A212Rules.InTwap(closeEt, Decided)) { TwapSum += close; TwapN++; }
		}

		/// <summary>Marks the day decided (traded or not): sTWAP stops here.</summary>
		public void Decide() { Decided = true; }
	}
}

#if !A212_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _A2_12_VwapTwapDivergence : _VolumeProfileFuturesBase
	{
		// Spec 12 section 8.1: typed nested enums.
		public enum ESide { Both, LongOnly, ShortOnly }                 // default Both (locked)
		public enum EA212VwapAnchor { RthLocal, ChartSession }         // default RthLocal (locked)

		private const string ID = "A2-12";
		private const string RulesVersion = "spec12-rev1.4";

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public ESide Side { get; set; }
		[Input] public int DecisionHHMM { get; set; }
		[Input] public double DeltaMinLong { get; set; }
		[Input] public double DeltaMinShort { get; set; }
		[Input] public double StopAtrLong { get; set; }
		[Input] public double StopAtrShort { get; set; }
		[Input] public int AtrLength { get; set; }
		[Input] public EA212VwapAnchor VwapAnchor { get; set; }
		[Input] public bool VwapCrossExit { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		public _A2_12_VwapTwapDivergence(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Side = ESide.Both; VwapAnchor = EA212VwapAnchor.RthLocal; VwapCrossExit = true;
			DecisionHHMM = 1100; AtrLength = 14;
			DeltaMinLong = 0.25; DeltaMinShort = 0.25;
			StopAtrLong = 1.0; StopAtrShort = 1.0;
			NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "VW"; } }

		private IOrderMarket m_le, m_se;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_invalid, m_cfgLogged, m_floorResolved;
		private int m_floorTicks;
		private readonly _A212Day m_st = new _A212Day();
		private readonly A212Atr30 m_atr30 = new A212Atr30(14);
		private bool m_mktSent;

		// Trade state.
		private bool m_inTrade, m_crossed;
		private int m_side, m_tradeQty;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR;

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			GxOrderPrefix = "A212"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A212LE", EOrderAction.Buy));
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A212SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			if (VwapAnchor == EA212VwapAnchor.ChartSession) { Vwap1Type = EVwapType.Session; Vwap1DataStream = 1; }   // the comparison cell only (section 3)
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _A212Rules.InputProblems(DecisionHHMM, DeltaMinLong, DeltaMinShort, StopAtrLong, StopAtrShort, AtrLength, NewsExitMinutes, NoEntryMinutesBeforeFlat);
			if (!Enum.IsDefined(typeof(ESide), Side)) bad.Add("Side is not a defined ESide");
			if (!Enum.IsDefined(typeof(EA212VwapAnchor), VwapAnchor)) bad.Add("VwapAnchor is not a defined EA212VwapAnchor");
			if (bad.Count > 0)
			{
				m_invalid = true;
				trace(ETraceLevel.Error, ID + " Error: invalid inputs, no trades this run: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_invalid = false; m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false;
			m_st.Reset(); m_atr30.Clear(AtrLength); m_mktSent = false;
			resetTrade();
		}

		private void resetTrade()
		{
			m_inTrade = false; m_crossed = false; m_side = 0; m_tradeQty = 0;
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
			DateTime etClose = ToEastern(Bars.Time[0]);
			TimeSpan et = etClose.TimeOfDay;
			DateTime day = tradingDayKey(Bars.Time[0]);
			m_st.Roll(day);
			accumulate(etClose);   // sVWAP, sTWAP and the ATR30 buckets run on every closed bar, in or out of a position
			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos);
			if (pos != 0) { track(); manage(etClose, day); }
			else if (GxInvalidate) GxInvalidate = false;   // cleared when flat (section 5 signal-exit row, PS-02:823)
			GxMinutesToNews = minutesToNews();
			exitBar();
			if (pos != 0) { afterExitBar(); return; }
			if (m_inTrade) onFlat();
			if (m_mktSent) { m_mktSent = false; if (GxArmed) notFilled(); }
			if (m_invalid || m_st.Decided || !_A212Rules.DecideNow(et, DecisionHHMM)) return;
			decide(day);
		}

		// ---- accumulators (spec 12 sections 3, 4 step 1) ----

		private void accumulate(DateTime etClose)
		{
			// RTH-only (ET close time in (09:30, 16:00]): sVWAP, sTWAP until the decision, and the ATR30 buckets carried across sessions (B2, item 8)
			_A212Rules.Accumulate(m_st, m_atr30, etClose, Bars.High[0], Bars.Low[0], Bars.Close[0], Bars.VolumeValue, Bars.TicksValue);
		}

		private double svwap() { return VwapAnchor == EA212VwapAnchor.ChartSession ? chartVwap() : m_st.Vwap.Vwap; }

		private double chartVwap()
		{
			double v = double.NaN;
			try { v = CurrentVwap1; } catch (Exception) { }
			return v > 0 ? v : double.NaN;
		}

		// ---- the decision (spec 12 section 4 steps 2-8, section 5a) ----

		private void decide(DateTime day)
		{
			m_st.Decide();   // one decision per session, traded or not; sTWAP stops at this bar
			double close = Bars.Close[0], vw = svwap(), tw = m_st.Twap, atr = m_atr30.Atr;
			string wd;
			bool warm = _A212Rules.Warm(m_atr30.Count, AtrLength, atr, m_st.TwapN, vw, out wd);
			double d = warm ? _A212Rules.Divergence(vw, tw, atr) : double.NaN;
			int side = warm ? _A212Rules.SideOf(d, close, vw, DeltaMinLong, DeltaMinShort) : 0;
			logDecide(day, vw, tw, atr, d, close, side);
			if (!warm) { logSkip("warmup", wd); return; }
			if (side == 0) { logSkip("setup-not-met", "D(" + _A212Rules.Num(d) + ") thrLong(" + _A212Rules.Num(DeltaMinLong) + ") thrShort(" + _A212Rules.Num(DeltaMinShort) + ") close(" + _A212Rules.Num(close) + ") svwap(" + _A212Rules.Num(vw) + ")"); return; }
			var ctx = new Dictionary<string, string> { { "D", _A212Rules.Num(d) }, { "svwap", _A212Rules.Num(vw) }, { "stwap", _A212Rules.Num(tw) }, { "atr30", _A212Rules.Num(atr) }, { "anchor", VwapAnchor.ToString() } };
			if ((Side == ESide.LongOnly && side < 0) || (Side == ESide.ShortOnly && side > 0)) { logSkip("side-off", "side(" + side + ") D(" + _A212Rules.Num(d) + ") blocked by Side(" + Side + ")"); signal(side, close, double.NaN, ctx, false); return; }
			string g = gateKey(day);
			if (g != null) { logSkip(g, "side(" + side + ") " + gateDetail(g, day)); signal(side, close, double.NaN, ctx, false); return; }
			double structural = roundPx(EPriceRole.Stop, side > 0, _A212Rules.AtrStop(side, close, atr, side > 0 ? StopAtrLong : StopAtrShort));   // GX spec rev 1.4 §4.14.4 step 2: the structural stop away from the entry
			if (!_A212Rules.StopOk(side, close, structural, orderTick())) { double bpvS = 0; try { bpvS = Bars.Info.BigPointValue; } catch (Exception) { } logSkip("plan-rejected", "side(" + side + ") entry(" + _A212Rules.Num(close) + ") stop(" + _A212Rules.Num(structural) + ") not at least 1 tick beyond the entry" + (double.IsNaN(structural) || double.IsInfinity(structural) ? " risk$/ct(n/a: no stop)" : !(side * (close - structural) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _A212Rules.Num(Math.Abs(close - structural) * bpvS) + ")")); return; }   // GX spec rev 1.4 §4.14.4 step 4: StopOk on the rounded structural and the rounded widened stop before proposeSize
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, side > 0, _A212Rules.Widen(side, close, structural, m_floorTicks * orderTick()));   // GX spec rev 1.4 §4.14.4 step 3: the widened stop re-rounded
			if (!_A212Rules.StopOk(side, close, widened, orderTick())) { double bpvS = 0; try { bpvS = Bars.Info.BigPointValue; } catch (Exception) { } logSkip("plan-rejected", "side(" + side + ") entry(" + _A212Rules.Num(close) + ") widenedStop(" + _A212Rules.Num(widened) + ") not at least 1 tick beyond the entry" + (double.IsNaN(widened) || double.IsInfinity(widened) ? " risk$/ct(n/a: no stop)" : !(side * (close - widened) > 0) ? " risk$/ct(n/a: stop on the wrong side of the entry)" : " risk$/ct(" + _A212Rules.Num(Math.Abs(close - widened) * bpvS) + ")")); return; }
			int q = proposeSize(side, close, structural, widened);
			if (q < 1) { sizeZero(side, close, widened); signal(side, close, widened, ctx, false); return; }
			configureGx();
			GxInvalidate = false;
			string name = side > 0 ? "A212LE" : "A212SE";
			double gxStop = exitPlan(side > 0, close, structural, q, market(structural), name);
			if (double.IsNaN(gxStop)) { logSkip("plan-rejected", "side(" + side + ") GX exitPlan rejected the plan"); return; }
			if (side > 0) (entryOpen() ? m_le : null)?.Send(q);
			else (entryOpen() ? m_se : null)?.Send(q);
			m_mktSent = true;
			armed(name, side, close, structural, gxStop, q, ctx);
		}

		private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }   // spec 12 section 4 step 6 / section 7 (PS-02:893)

		/// <summary>The entry gates of spec 12 section 4 step 6 (roll window, EventBlackout, news window, cut-off): null when open, else the skip key.</summary>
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
			if (key == "news") return "minutesTo(" + _A212Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + ")";
			return "bar " + et.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET at or after the entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + ")";
		}

		/// <summary>The market entry sent on the decision bar did not fill (flat on the next bar, GX still armed, e.g. an MM denial): drop the arm.</summary>
		private void notFilled()
		{
			exitDisarm();
			logSkip("not-filled", "the market entry sent on the decision bar did not fill; GX arm dropped (exitDisarm), the day stays decided");
		}

		// ---- GX (spec 12 section 5) ----

		private void configureGx()
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = ETargetMode.None; GxConfig.T1Value = 0; GxConfig.FinalTargetValue = 0;
			GxConfig.FinalTargetUnit = ETriggerUnit.RMultiple;   // not read with TargetMode None; set so no default is relied on
			GxConfig.BreakEven = EBreakEven.Off;   // B3: the default AfterT1 with no T1 would fall back to AtTrigger at +1 R
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.FlatBy;   // flat by 15:55 ET; FlatByHHMM stays at its default (-1 = RTH close - 5 min, early-close aware)
			GxConfig.MaxHoldDays = 0;
			GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;
			GxConfig.NewsExitMinutes = NewsExitMinutes;
			GxConfig.ExitControl = EExitControl.None;
		}

		private ExitMarket market(double structural)
		{
			ExitMarket mkt = new ExitMarket();
			mkt.Tick = orderTick(); mkt.FloorTicks = m_floorTicks;
			try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			mkt.EntryStop = structural; mkt.SignalLow = Bars.Low[0]; mkt.SignalHigh = Bars.High[0];   // the decision bar
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);   // Data1 minutes: GX steps on every closed Data1 bar (flat-by cutoff, news window)
			return mkt;
		}

		// ---- position ----

		private void onFill(int pos)
		{
			m_inTrade = true; m_mktSent = false; m_crossed = false;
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

		/// <summary>While in position, before exitBar: the VWAP-cross exit on bucket-ending RTH bars (GxInvalidate, section 5); a decision bar
		/// reached in position (not possible with the 15:55 flat-by) still marks the day decided.</summary>
		private void manage(DateTime etClose, DateTime day)
		{
			TimeSpan et = etClose.TimeOfDay;
			if (!m_st.Decided && _A212Rules.DecideNow(et, DecisionHHMM)) { m_st.Decide(); logSkip("position-open", "decision bar " + et.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET reached in position: no decision for " + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)); }
			if (!VwapCrossExit || GxInvalidate) return;
			double vw = svwap(), close = Bars.Close[0];
			if (!_A212Rules.VwapCrossDue(m_side, close, vw, _A212Rules.InRth(et) && _A212Rules.BucketEnd(etClose))) return;
			GxInvalidate = true; m_crossed = true;
			if (journalOn()) trace(ETraceLevel.Journal, ID + " VWAP-CROSS side(" + m_side + ") bar(" + et.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET) close(" + _A212Rules.Num(close) + ") svwap(" + _A212Rules.Num(vw) + "): GxInvalidate, GX exits at market next bar");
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
			r = _A212Rules.ExitLabel(r);
			double pnl = NetProfit - m_netAtEntry;
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			double rDollars = m_oneR * bpv * Math.Max(1, m_tradeQty);
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _A212Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") crossed(" + (m_crossed ? "yes" : "no") + ") plannedR$(" + _A212Rules.Num(rDollars) + ") pnl$(" + _A212Rules.Num(pnl) + ")");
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

		// ---- logging ----

		private void armed(string name, int side, double entry, double structural, double widened, int q, Dictionary<string, string> ctx)
		{
			signal(side, entry, widened, ctx, true);
			if (!journalOn()) return;
			journalArm(name, entry, widened, double.NaN, ctx);
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			trace(ETraceLevel.Journal, ID + " ARM " + name + " side(" + side + ") entry(" + _A212Rules.Num(entry) + ") stop(" + _A212Rules.Num(structural) + ") widenedStop(" + _A212Rules.Num(widened) + ") target(none) qty(" + q
				+ ") R$(" + _A212Rules.Num(q * Math.Abs(entry - widened) * bpv) + ") floorTicks(" + m_floorTicks + ")");
		}

		private void sizeZero(int side, double entry, double widened)
		{
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			logSkip("size-0", "side(" + side + ") market entry(" + _A212Rules.Num(entry) + ") widenedStop(" + _A212Rules.Num(widened) + ") risk$/ct(" + _A212Rules.Num(Math.Abs(entry - widened) * bpv) + ") (see the SIZE line for the binding cap)");
		}

		private void signal(int side, double price, double stop, Dictionary<string, string> ctx, bool taken)
		{
			logSignal(ID, side, price, double.IsNaN(stop) ? price : stop, ctx, taken);
		}

		/// <summary>Section 9 / 10: the once-per-session DECIDE line, traded or not (the event-study record).</summary>
		private void logDecide(DateTime day, double vw, double tw, double atr, double d, double close, int side)
		{
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " DECIDE day(" + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ") bar(" + ToEastern(Bars.Time[0]).TimeOfDay.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET) svwap(" + _A212Rules.Num(vw) + ") stwap(" + _A212Rules.Num(tw)
				+ ") atr30(" + _A212Rules.Num(atr) + ") D(" + _A212Rules.Num(d) + ") close(" + _A212Rules.Num(close) + ") thr(" + _A212Rules.Num(DeltaMinLong) + "/" + _A212Rules.Num(DeltaMinShort) + ") side(" + side + ") atrCount(" + m_atr30.Count
				+ ") twapN(" + m_st.TwapN + ") vwapN(" + m_st.Vwap.Count + ") anchor(" + VwapAnchor + ")");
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
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") decision(" + DecisionHHMM + " ET) DeltaMinLong(" + _A212Rules.Num(DeltaMinLong) + ") DeltaMinShort(" + _A212Rules.Num(DeltaMinShort)
				+ ") stopAtr(" + _A212Rules.Num(StopAtrLong) + "/" + _A212Rules.Num(StopAtrShort) + ") AtrLength(" + AtrLength + " RTH 30m buckets) VwapAnchor(" + VwapAnchor + ") vwapCrossExit(" + (VwapCrossExit ? "on" : "off")
				+ ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ") session(flat-by 15:55 ET, cut-off " + NoEntryMinutesBeforeFlat + " min) newsExitMin("
				+ (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off") + ") sizing(" + SizingMode + " risk " + _A212Rules.Num(RiskPct) + ") family(" + PortfolioFamily + ")");
		}

		private double minutesToNews()
		{
			if (NewsExitMinutes <= 0) return double.NaN;
			try { var e = EventCalendar; return e != null ? e.MinutesTo(EEventTier.T1) : double.NaN; } catch (Exception) { return double.NaN; }
		}

		/// <summary>Prog 7.6: 0 &lt; MinutesTo(T1) &lt; NewsExitMinutes + bar minutes blocks new entries.</summary>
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
