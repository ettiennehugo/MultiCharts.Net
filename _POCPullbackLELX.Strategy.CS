using System;
using System.Globalization;
using PowerLanguage.Function;

namespace PowerLanguage.Strategy
{
	// Research strategy header (sandbox/ResearchStrategyHeader.template.txt; standard docs/research-strategy-header.md).
	//
	// ## 1. Identity
	// Catalogue ID: none (owner variant of DV-01)
	// ID mapping: not applicable, root owner study (D-10 spec §2.1)
	// Name: POC pullback, long
	// Header version: 1
	// Rules version: D-10 spec rev 1.5 (specs/d10-orderflow-strategies-spec.md §5; decisions §10 D1-D13, Ettienne 2026-12-08)
	// Study class: _POCPullbackLELX
	// File: _POCPullbackLELX.Strategy.CS
	// Stage: root
	// Owner approval: rules accepted 2026-12-08 (D-10 §10); results Not yet verified
	// Implementation: D10-1; this file trades
	//
	// ## 2. Provenance
	// Source: https://www.youtube.com/watch?v=uDvT4uDWgB4 (the same video as catalogue DV-01)
	// Taken from the source: the stub's Planned rules (D-10 spec §5)
	// Research assumption: today's developing RTH POC built AwayAdrFrac x Atr20d above the prior POC stands in for the stub's 'HVN built above' (proxy accepted, D-10 §10 D6); the profile is the prior RTH profile
	//
	// ## 3. Hypothesis
	// Mechanism: a fully formed prior-day POC is accepted value; the first return to it after value has migrated away tends to hold once
	// Link: specs/trading-idea-catalogue.md DV-01 (L3828)
	//
	// ## 4. Trade walkthrough
	// Trigger: during RTH, once yesterday's RTH POC is usable, today's POC has built at least 0.15 daily ATRs above it, and price has not touched it today, a buy limit rests at the prior POC
	// Management: the limit is resent each bar until it fills, the entry cutoff arrives, or price touches the POC without a fill (first test used); GX holds the stop and target once filled
	// Exit: GX stop (0.15 Atr20d beyond the POC, widened to the cost floor), a 1 R target, or the RTH flat-by
	// Lifecycle: Create (GX orders, the limit entry, roll table) -> StartCalc (sizer, Own RTH profile, M-DAILY on Data2) -> each closed bar (exitBar, CFG once, day reset, setup) -> arm (limit + exitPlan) -> fill -> GX manages -> flat by the RTH flat-by -> next Globex day resets the anchor
	//
	// ## 5. Timing
	// Signal evaluated: closed Data1 bars of the RTH session (Bars.Status Close, once per bar)
	// Order sent: buy limit at the prior RTH POC (+/- FrontRunTicks), resent each closed bar while the setup holds
	// Can fill: the bar after it is sent, or any later bar it is resent for
	//
	// ## 6. Position and re-entry
	// Position: flat or one; no scale-in, no reversal; this class trades one side
	// Re-entry: MaxEntriesPerSession per Globex trading day (default 1); one fill per Globex day: the RestingEntry anchor is the Globex date (D-10 §2.8 item 9)
	// Same session after a stop: no (first test only)
	//
	// ## 7. Instruments
	// Typical: CME index futures (@ES, @NQ, @MES, @MNQ)
	// Validated: Not yet verified
	//
	// ## 8. Data
	// Data1: same futures symbol, 10-minute (1-15 minutes allowed), Build Volume On = Trade Volume, exchange time
	// Data2: daily, same symbol: ADV20 for the sizer (AdvDataStream = 2) and M-DAILY Atr20d (DailyConfig.dataStream = 2)
	// Further series: none
	// Warmup: one completed, non-partial RTH session for the prior profile, and 20 daily bars for Atr20d
	//
	// ## 9. Entry and filters
	// All of these must be true: flat; RTH; prior RTH profile usable (non-null, POC complete, not partial, not across a roll); developing RTH profile and Atr20d ready; no RTH bar has touched the prior POC today; developing POC above the prior POC by AwayAdrFrac x Atr20d; widened stop <= MaxStopAdrFrac x Atr20d; before the entry cutoff; not a roll day; q >= 1
	// Skip when: any of the above fails (SKIP lines, section 21)
	//
	// ## 10. Position sizing and risk
	// Size: the #159 sizer, q = proposeSize(side, entry, structural, widened) = min(qA allocation, qR risk on the widened stop, qV fraction of ADV20); FixedContracts in mechanics mode
	// Risk limit: RiskPct of equity on the cost-floor-widened stop (D-10 §10 D13); no other cap, no forced 1
	// Size is never shrunk to fit a stop: yes; q = 0 skips with the sizer's own 'size 0 (<bind>)' line
	//
	// ## 11. Orders, execution, and costs
	// Entry order: buy limit named PPBLE
	// Exit orders: embedded GX (GxOrderPrefix PPBLE): the built-in fill-bar stop from exitPlan, then GX's working stop, single target and flat-by from exitBar
	// Fill assumption: MultiCharts backtest fills on a later bar; no Bar Magnifier for the acceptance runs
	// Costs: the M-INSTR cost floor widens the stop (ES 14 / MES 20 / NQ 19 / MNQ 35 ticks); a symbol with no cost row logs one Warning at startup and no cost floor applies, so the stop distance is unchanged (Ettienne 2026-12-16); any other unknown floor logs an Error and throws unknown-field:cost (#216)
	//
	// ## 12. Trade management
	// While open: GX only (no break-even, no trail in v1, D-10 §2.7); the strategy sends no stop or target of its own
	//
	// ## 13. Exits
	// Hard stop: prior POC - StopAdrFrac x Atr20d, rounded away from the entry to a tick, widened to the cost floor (GX EntryProvided)
	// Target: TargetR (1.0) x R from the planned entry, R to the widened stop
	// Time exit: RTH flat-by (GX FlatBy, flatByExchangeHhmm(-1))
	// Invalidation: a touch of the prior POC with no fill ends the day (first test used)
	//
	// ## 14. Regimes
	// Suitable: days that migrate value away from the prior POC and return once
	// Unsuitable: days that chop around the prior POC (the first touch ends the day)
	//
	// ## 15. Dependencies
	// Base class: _VolumeProfileFuturesBase
	// Engines enabled: Own RTH profile (DevelopingSource = Own, OwnProfileWindow = Rth), M-DAILY (NeedsDaily, Data2), #159 sizer, embedded GX; no order flow (OrderFlowEnabled stays false)
	// Engine settings enabled: RollDetection = Table, RollTableFromProfile = true (Off on a non-future); DailyConfig.dataStream = 2
	//
	// ## 16. Pitfalls
	// Lookahead: closed bars only (Bars.Status Close); thresholds use completed sessions only; the prior profile is the last completed Own RTH window
	// Repaint: Not applicable (no level is revised after its bar closed)
	// Survivorship: Not applicable (continuous futures)
	// Rolls: RollDetection = Table from the M-INSTR profile; no entry on a roll day ('roll day'); a prior profile that spans a roll is not used; GX RollExit = FlattenBeforeSplice
	// Data quality: futures on Build Volume On = Tick Count stop at StartCalc with the VolumeBasisError Error (base guard, not caught)
	// Other: a recalculation restarts from StartCalc and every counter, calibrator and zone is rebuilt from empty (D-10 §2.2)
	//
	// ## 17. Parameters
	// Each exposed strategy parameter is its own [Input] property. No input class or protected config class for those parameters.
	// No description argument on [Input] was verified in this repo. This section is the description. Do not invent an attribute.
	// TraceLevel stays the base [Input] on _CustomSignal. The VP base inputs (Vwap1Type..Vwap3Type and the rest) are inherited, not redeclared.
	// Input: SizingMode / AllocationPct / RiskPct / MaxAdvPct / FixedContracts / AdvDataStream
	// Purpose: the #159 three-cap sizer inputs (q = min(qA, qR, qV)), passed to sizerNeeds before base.StartCalc
	// Default: ThreeCap / class default (0 = 0.5 on futures) / 0.01 / 0.2 of ADV20 / _PortSize.FixedContractsDefault / 2 (D-10 §10 D11: Data2 is the required daily stream)
	// Units: mode / fraction of equity (0 to 1, 1 = 100 %) / fraction of equity (0 to 1) / fraction of ADV20 (0 to 1) / contracts / Data index
	// Range: AllocationPct 0 < x <= 1; RiskPct 0 < x <= 1; MaxAdvPct 0 < x <= 1; FixedContracts >= 1; AdvDataStream a daily series, not Data1. Invalid values: the sizer's own Warning and default (#159)
	// Effect: q is the smallest of the allocation, risk and ADV caps; qR sizes on the cost-floor-widened stop with no separate 1 % skip (D-10 §10 D13). FixedContracts is a mechanics-only mode
	// Interactions: the size is never shrunk to fit a stop and there is no other cap; in Portfolio Trader M-PORT applies its own book rules
	// Fixed or research-tuned: fixed (programme overview §7.8.1)
	// Input: NoEntryMinutesBeforeFlat
	// Purpose: no new entry order this many minutes before the GX flat-by cutoff
	// Default: 25 (owner 2026-11-22)
	// Units: minutes
	// Range: >= 0 (negative = 0; 0 = off)
	// Effect: a larger value stops entries earlier in the session
	// Interactions: the flat-by comes from the M-INSTR regular-session row (flatByExchangeHhmm(-1))
	// Fixed or research-tuned: fixed
	// Input: MaxEntriesPerSession
	// Purpose: entries allowed per Globex trading day (fills counted by TradesToday)
	// Default: 1
	// Units: entries
	// Range: 0-1 (0 = unlimited, but the day anchor allows one fill per day)
	// Effect: once reached, setups skip with 'session entry limit' until the next Globex day
	// Interactions: a fill also ends its own setup (RestingEntry anchor)
	// Fixed or research-tuned: fixed (D-10 §10 D9)
	// Input: TargetR
	// Purpose: GX single target in R from the planned entry, R measured to the widened stop
	// Default: 1.0
	// Units: R
	// Range: > 0
	// Effect: a larger value puts the target further away
	// Interactions: stub: take profit equal to the stop loss
	// Fixed or research-tuned: fixed (D-10 §10 D5)
	// Input: ExitControl
	// Purpose: entry-only control arm: None, or GX FixedBars / RandomBars exits
	// Default: None
	// Units: n/a
	// Range: EExitControl
	// Effect: FixedBars closes the trade after the mapped ControlExitBars count; the stop stays active (GX journals CONTROL-BARS)
	// Interactions: ControlExitBarsM1..D1
	// Fixed or research-tuned: fixed
	// Input: ControlExitBarsM1 / ControlExitBarsM5 / ControlExitBarsM15 / ControlExitBarsH1 / ControlExitBarsD1
	// Purpose: bar counts for the control arm, picked by the nearest listed timeframe at or below Data1
	// Default: 30 / 12 / 8 / 6 / 5 (owner 2026-11-11, GX spec §4.9)
	// Units: bars
	// Range: >= 0 (0 = off for that timeframe)
	// Effect: read only when ExitControl is not None
	// Interactions: ExitControl
	// Fixed or research-tuned: fixed
	// Input: AwayAdrFrac
	// Purpose: how far today's developing RTH POC must sit above the prior RTH POC before the limit is placed (a proxy, D-10 §5.2)
	// Default: 0.15
	// Units: x Atr20d
	// Range: > 0
	// Effect: a larger value waits for a bigger move away
	// Interactions: StopAdrFrac uses the same Atr20d scale
	// Fixed or research-tuned: fixed (D-10 §10 D6)
	// Input: StopAdrFrac
	// Purpose: structural stop distance below the prior POC
	// Default: 0.15
	// Units: x Atr20d
	// Range: 0.10-0.20
	// Effect: a larger value puts the stop further away and lowers qR
	// Interactions: then widened to the cost floor; MaxStopAdrFrac bounds the widened stop
	// Fixed or research-tuned: fixed (D-10 §10 D6)
	// Input: MaxStopAdrFrac
	// Purpose: largest widened stop allowed (stub: TP/SL <= 10-20 % of ADR)
	// Default: 0.20
	// Units: x Atr20d
	// Range: >= StopAdrFrac
	// Effect: a widened stop beyond it skips with 'stop too wide'; size is never shrunk
	// Interactions: binds on MES / MNQ quiet days when the floor is wide
	// Fixed or research-tuned: fixed (D-10 §10 D6)
	// Input: FrontRunTicks
	// Purpose: ticks the limit sits above the prior POC
	// Default: 0
	// Units: ticks
	// Range: >= 0
	// Effect: 0 = limit exactly at the POC (stub: when price hits POC)
	// Interactions: the first-test rule still reads the POC itself
	// Fixed or research-tuned: fixed (D-10 §10 D6)
	//
	// ## 18. Acceptance policy
	// Policy: catalogue-default
	// Predeclared before any result was read: yes, D-10 spec rev 1.5 and Ettienne's decisions D1-D13 (2026-12-08)
	// catalogue-default: judge this file by its catalogue kill, catalogue §2.3, and the A2 generic kill when the idea is A2-origin. The stricter stated rule decides. This header does not change the catalogue.
	// big-winner-trend: Not applied
	// big-winner-trend applies only when Policy is set to that name before any result is read, and only because the written premise is a few large winners. Then a hard gate of "largest winning trade <= 10% of profits" is not applied to this file. Other gates still apply. Cost-adjusted expectancy must stay positive after the largest 1% of winning trades are removed. Report original expectancy and trimmed expectancy. Write here, before the run, how many winning trades are removed when 1% is not a whole number.
	// Expectancy = win_rate * avg_win - loss_rate * avg_loss, on cost-adjusted trades. avg_win and avg_loss are both positive magnitudes. Define scratches before the run if any trade is neither a win nor a loss.
	//
	// ## 19. Validation
	// Status: Not yet verified
	// Evidence: Not yet verified. D-10 §7.2 Tier A A-1, A-5, A-6, A-7, A-8 on 2024 minute history
	// Window used: 2024 data only (D-10 §7.2)
	// Holdout (W-M and W-D Jan 2025–Oct 2026; W-T last 125 sessions) stays unviewed. Do not put those results here.
	//
	// ## 20. Edge monitoring
	// A person reads this section. It does not place orders and it does not change parameters.
	// Expectancy: Not yet verified
	//   Formula: win_rate * avg_win - loss_rate * avg_loss, same cost model as section 11.
	// Observations: Not yet verified
	//   Catalogue M19 discusses sample error. A minimum count for this strategy is written here before incubation, or it stays Not yet verified.
	// Drift: Not yet verified
	//   Compare regime mix, fill versus system price, and costs with the tested profile. Numbers come from this strategy's own test, written down before incubation.
	// Warning: Not yet verified
	//   Warning means look. It is not an order.
	// Pause: Not yet verified
	//   Pause means stop new entries. Open positions keep the exits in section 13.
	// Review: Not yet verified
	//   Review means the owner looks before new entries resume.
	// Uncertainty: 2024-only data, mechanics checks first; the holdout stays sealed
	// No automatic retune. No autonomous live trading. A later parameter change is a new set, written offline.
	//
	// ## 21. Log diagnostics
	// journalArm name: PPBLE (exitPlan)
	// logSignal tag: Not applicable
	// Skip / flatten lines: 'CFG PPBLE ...' at the first closed bar; SKIP keys: warm-up, data series missing, profile stream not data1, session entry limit, roll day, stop wrong side, stop too wide, entry window (flat-by), flow recalc pending, order pending, size 0 (<bind>) (the sizer's own SIZE line); every host skip detail ends with risk$/ct(..) rule(..); own keys: touched before arm, first test used, no away move, prior profile crosses roll
	// How to turn logging on: engines manual §1.5 (TraceLevel Journal). Do not paste that section.
	//
	// ## 22. Notes
	// D-10 §5.2: the developing-POC away test is a labelled proxy for the stub's HVN rule (decided, §10 D6).
	// The touch of the prior POC before the arm is logged as 'touched before arm'; a touch while the limit rests unfilled is 'first test used'. Both end the day.
	// Historical stub text (superseded by D-10 spec rev 1.0):
	//   https://www.youtube.com/watch?v=uDvT4uDWgB4
	//   Timeframes:
	//     * 10-minute bars with VP over daily sessions (span = 138 bars for full futures day)
	//     * [Optional] Additional datastreams for confluence for things like VWAP, Price Action, Fibonacci
	//   Planned:
	//   Rules:
	//     1. Daily profile is fully formed (entry will be next day so this day is described as previous day)
	//     2. Price moves away from POC - builds an HVN next day ABOVE the previous day POC
	//     3. Pullback to the previous day POC
	//     4. When price hits POC from above go long
	//     5. Trade only the first test of the previous day POC
	//   Extensions/Improvements:
	//     6. Look for confluence with other factors like VWAP/price action/Fibonacci levels
	//
	//   Exit:
	//     1. Initially just exit with same take profit as stop-loss
	//     2. Take profit/stop loss must not be more than 10-20% of average daily range.
	[IOGMode(IOGMode.Disabled)]
	public class _POCPullbackLELX : _VolumeProfileFuturesBase
	{
		// <rb-pure> D-10 §5 / §2.3b / §2.6 / §2.8 / §2.9: MC-free rules shared by the POC pair (PpbRules in tests/RootStrategyTests) and reused by the other D-10 files
		/// <summary>D-10 §2.3b: why the prior RTH profile cannot be used, or null when it can. Order: null, incomplete, partial, roll.
		/// "roll" maps to the skip key "prior profile crosses roll"; the others to "warm-up" with detail "prior profile(&lt;reason&gt;)".</summary>
		public static string priorProfileProblem(bool isNull, bool pocComplete, bool isPartial, bool crossesRoll)
		{
			if (isNull) return "null";
			if (!pocComplete) return "incomplete";
			if (isPartial) return "partial";
			if (crossesRoll) return "roll";
			return null;
		}

		/// <summary>D-10 §2.6 item 2: the cost-floor-widened stop. Long: min(structural, entry - floor x tick); short: max(structural, entry + floor x tick).</summary>
		public static double widenStop(bool buy, double entry, double structural, int floorTicks, double tick)
		{
			double f = floorTicks * tick;
			return buy ? Math.Min(structural, entry - f) : Math.Max(structural, entry + f);
		}

		/// <summary>D-10 §2.9 "stop wrong side" and GX spec rev 1.4 §4.14.4 step 4: the stop is at least 1 tick beyond the planned entry (below for a
		/// long, above for a short), with the tick-relative tolerance 1e-6 x tick so grid prices compare exactly for any tick size. NaN fails.</summary>
		public static bool stopOk(bool buy, double entry, double stop, double tick)
		{
			if (double.IsNaN(entry) || double.IsNaN(stop) || !(tick > 0)) return false;
			double tol = 1e-6 * tick;
			return buy ? stop <= entry - tick + tol : stop >= entry + tick - tol;
		}

		/// <summary>Skip-log rule (Ettienne): risk$/ct at a rounded stop, |entry - stop| x BigPointValue, or n/a with the reason when it cannot be computed.</summary>
		public static string riskCtText(bool buy, double entry, double stop, double bigPointValue)
		{
			if (double.IsNaN(entry) || double.IsInfinity(entry)) return "n/a: no entry price";
			if (double.IsNaN(stop) || double.IsInfinity(stop)) return "n/a: no stop";
			if (!(buy ? entry - stop > 0 : stop - entry > 0)) return "n/a: stop on or across the entry";
			if (!(bigPointValue > 0) || double.IsInfinity(bigPointValue)) return "n/a: no big point value";
			return (Math.Abs(entry - stop) * bigPointValue).ToString("0.00", CultureInfo.InvariantCulture);
		}

		/// <summary>D-10 §2.9 "stop wrong side" detail for a rounded stop (which = structural or widened) that fails <see cref="stopOk"/>: the entry, the
		/// stop, then " risk$/ct(..) rule(..)" with risk$/ct from <see cref="riskCtText"/>.</summary>
		public static string skipDetail(bool buy, double entry, double stop, string which, double bigPointValue, string rule)
		{
			return "entry(" + px(entry) + ") " + which + "(" + px(stop) + ") not 1 tick " + (buy ? "below" : "above") + " the entry risk$/ct(" + riskCtText(buy, entry, stop, bigPointValue) + ") rule(" + rule + ")";
		}

		/// <summary>D-10 §2.6 item 6: risk per contract in dollars, |entry - widened| x BigPointValue (diagnostic only).</summary>
		public static double riskPerContract(double entry, double widened, double bigPointValue)
		{
			return Math.Abs(entry - widened) * bigPointValue;
		}

		/// <summary>Whole ticks in a price distance (rounded to the nearest tick).</summary>
		public static int ticksOf(double distance, double tick)
		{
			return tick > 0 ? (int)Math.Round(Math.Abs(distance) / tick, MidpointRounding.AwayFromZero) : 0;
		}

		/// <summary>Price text for logs (invariant culture).</summary>
		public static string px(double v)
		{
			return double.IsNaN(v) ? "NaN" : v.ToString("0.########", CultureInfo.InvariantCulture);
		}

		/// <summary>D-10 §2.9: every host skip detail ends with " risk$/ct(&lt;x|NA&gt;) rule(&lt;rule&gt;)"; NA when no stop exists yet.</summary>
		public static string skipDetail(string body, double riskPerCt, string rule)
		{
			string r = double.IsNaN(riskPerCt) || double.IsInfinity(riskPerCt) ? "NA" : riskPerCt.ToString("0.00", CultureInfo.InvariantCulture);
			return (string.IsNullOrEmpty(body) ? "" : body + " ") + "risk$/ct(" + r + ") rule(" + rule + ")";
		}

		/// <summary>D-10 §2.8: MaxEntriesPerSession, 0 (or less) = unlimited.</summary>
		public static bool sessionEntryAllowed(int entriesToday, int maxEntriesPerSession)
		{
			return maxEntriesPerSession <= 0 || entriesToday < maxEntriesPerSession;
		}

		/// <summary>D-10 §2.8 item 9: the POC anchor, yyyymmdd of the Globex trading date (tradingDayKey of the bar).</summary>
		public static int pocAnchor(DateTime globexDate)
		{
			return globexDate.Year * 10000 + globexDate.Month * 100 + globexDate.Day;
		}

		/// <summary>D-10 §5.3: structural stop StopAdrFrac x Atr20d beyond the prior POC, unrounded. The host rounds it away from the entry to a whole
		/// tick with the shared TickGrid (roundPx(EPriceRole.Stop, ..), GX spec rev 1.4 §4.14.8 item 3), replacing the local floor / ceiling.</summary>
		public static double pocStructuralStop(bool buy, double poc, double stopAdrFrac, double atr20d)
		{
			return buy ? poc - stopAdrFrac * atr20d : poc + stopAdrFrac * atr20d;
		}

		/// <summary>D-10 §5.2 item 4: the limit at the prior POC, FrontRunTicks above it (long) or below it (short).</summary>
		public static double pocLimitPrice(bool buy, double poc, int frontRunTicks, double tick)
		{
			return buy ? poc + frontRunTicks * tick : poc - frontRunTicks * tick;
		}

		/// <summary>D-10 §5.2 item 2: a bar touched the prior POC (long: Low &lt;= P; short: High &gt;= P).</summary>
		public static bool pocTouched(bool buy, double low, double high, double poc)
		{
			return buy ? low <= poc : high >= poc;
		}

		/// <summary>D-10 §5.2 items 2-3: no RTH bar of today has touched P (long: Session.rthLow &gt; P; short: Session.rthHigh &lt; P). An unset (0) extreme is not untouched.</summary>
		public static bool pocUntouchedToday(bool buy, double rthLow, double rthHigh, double poc)
		{
			return buy ? rthLow > 0 && rthLow > poc : rthHigh > 0 && rthHigh < poc;
		}

		/// <summary>D-10 §5.2 item 3 (proxy, §10 D6): today's developing POC D sits AwayAdrFrac x Atr20d beyond P (long: D &gt;= P + f x A; short: D &lt;= P - f x A).</summary>
		public static bool pocAwayBuilt(bool buy, double priorPoc, double devPoc, double awayAdrFrac, double atr20d)
		{
			double need = awayAdrFrac * atr20d;
			return buy ? devPoc >= priorPoc + need : devPoc <= priorPoc - need;
		}

		/// <summary>D-10 §5.3 band: the widened stop distance must not exceed MaxStopAdrFrac x Atr20d.</summary>
		public static bool pocBandOk(double widenedDistance, double maxStopAdrFrac, double atr20d)
		{
			return Math.Abs(widenedDistance) <= maxStopAdrFrac * atr20d + 1e-9;
		}

		/// <summary>D-10 §2.8 item 7: why a resting POC limit ended unfilled. Cutoff wins (it ends every order); otherwise a touch of P.</summary>
		public static string pocRestEndKey(bool pastCutoff, bool touchedUnfilled)
		{
			if (pastCutoff) return "entry window (flat-by)";
			if (touchedUnfilled) return "first test used";
			return null;
		}

		/// <summary>D-10 §2.11 / §5.5: input range problems of the POC pair (null when every input is in range).
		/// NoEntryMinutesBeforeFlat is not checked: negative = 0 (§2.11; gxPastFlatCutoff clamps it).</summary>
		public static string pocInputProblem(double awayAdrFrac, double stopAdrFrac, double maxStopAdrFrac, int frontRunTicks, double targetR, int maxEntriesPerSession)
		{
			if (!(awayAdrFrac > 0)) return "AwayAdrFrac(" + px(awayAdrFrac) + ") must be > 0";
			if (!(stopAdrFrac >= 0.10 - 1e-12 && stopAdrFrac <= 0.20 + 1e-12)) return "StopAdrFrac(" + px(stopAdrFrac) + ") must be 0.10-0.20";
			if (!(maxStopAdrFrac >= stopAdrFrac)) return "MaxStopAdrFrac(" + px(maxStopAdrFrac) + ") must be >= StopAdrFrac(" + px(stopAdrFrac) + ")";
			if (frontRunTicks < 0) return "FrontRunTicks(" + frontRunTicks.ToString(CultureInfo.InvariantCulture) + ") must be >= 0";
			if (!(targetR > 0)) return "TargetR(" + px(targetR) + ") must be > 0";
			if (maxEntriesPerSession < 0 || maxEntriesPerSession > 1) return "MaxEntriesPerSession(" + maxEntriesPerSession.ToString(CultureInfo.InvariantCulture) + ") must be 0-1";
			return null;
		}
		// </rb-pure>

		private const string ID = "PPBLE";
		private const bool BUY = true;
		private IOrderPriced m_entry;
		private readonly RestingEntry m_resting;

		// D-10 §2.11 shared inputs (each strategy declares its own copy)
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public int MaxEntriesPerSession { get; set; }
		[Input] public double TargetR { get; set; }
		[Input] public EExitControl ExitControl { get; set; }
		[Input] public int ControlExitBarsM1 { get; set; }
		[Input] public int ControlExitBarsM5 { get; set; }
		[Input] public int ControlExitBarsM15 { get; set; }
		[Input] public int ControlExitBarsH1 { get; set; }
		[Input] public int ControlExitBarsD1 { get; set; }
		// D-10 §5.5
		[Input] public double AwayAdrFrac { get; set; }
		[Input] public double StopAdrFrac { get; set; }
		[Input] public double MaxStopAdrFrac { get; set; }
		[Input] public int FrontRunTicks { get; set; }

		// per-run state (all reset in StartCalc, D-10 §2.2 step 7; no static mutable state)
		private int m_lastBar;
		private bool m_cfgDone;
		private int m_floorTicks;
		private bool m_floorResolved;   // Ettienne 2026-12-16: the floor is resolved once at startup (optionalCostFloor)
		private bool m_streamBad, m_streamErrDone;
		private DateTime m_day, m_cutoffLogDay;
		private bool m_dayDone;
		private double m_restPx, m_restStop, m_restPoc;
		private int m_restQty;

		public _POCPullbackLELX(object _ctx) : base(_ctx)
		{
			m_resting = new RestingEntry(this);
			SizingMode = ESizingMode.ThreeCap;
			AllocationPct = _PortSize.AllocationPctClassDefault;
			RiskPct = _PortSize.RiskPctDefault;
			MaxAdvPct = _PortSize.MaxAdvPctDefault;
			FixedContracts = _PortSize.FixedContractsDefault;
			AdvDataStream = 2;   // D-10 §10 D11: Data2 is the required daily stream
			NoEntryMinutesBeforeFlat = 25;
			MaxEntriesPerSession = 1;   // D-10 §10 D9
			TargetR = 1.0;   // D-10 §10 D5: TP = SL
			ExitControl = EExitControl.None;
			ControlExitBarsM1 = 30; ControlExitBarsM5 = 12; ControlExitBarsM15 = 8; ControlExitBarsH1 = 6; ControlExitBarsD1 = 5;
			AwayAdrFrac = 0.15; StopAdrFrac = 0.15; MaxStopAdrFrac = 0.20; FrontRunTicks = 0;   // D-10 §10 D6
		}

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table;
			RollTableFromProfile = true;
			GxOrderPrefix = ID;
			createGxOrders();
			m_entry = OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, ID, EOrderAction.Buy));
		}

		protected override void StartCalc()
		{
			string bad = pocInputProblem(AwayAdrFrac, StopAdrFrac, MaxStopAdrFrac, FrontRunTicks, TargetR, MaxEntriesPerSession);
			if (bad != null)
			{
				string msg = ID + " Error: input out of range - " + bad + " (D-10 spec §5.5); no trades";
				traceAlways(ETraceLevel.Error, null, msg);
				throw new ArgumentException(msg);
			}
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // before base.StartCalc (D-10 §2.2 step 1)
			DevelopingSource = EDevelopingSource.Own;   // D-10 §2.2 step 3: Own RTH profile (PriorRthProfile / RthProfile)
			OwnProfileWindow = EOwnProfileWindow.Rth;
			NeedsDaily = true;   // D-10 §2.2 step 4: Atr20d (this pair only)
			DailyConfig.dataStream = 2;
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			base.StartCalc();   // Tick Count guard and INSTR build: loud, not caught
			m_lastBar = -1;
			m_cfgDone = false;
			m_floorTicks = 0; m_floorResolved = false;
			ensureFloor();   // Ettienne 2026-12-16: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			m_streamBad = DevProfileDataStream != 1; m_streamErrDone = false;
			m_day = DateTime.MinValue; m_cutoffLogDay = DateTime.MinValue;
			m_dayDone = false;
			m_restPx = m_restStop = m_restPoc = double.NaN; m_restQty = 0;
			m_resting.On = false; m_resting.Filled = false; m_resting.FillAnchor = 0; m_resting.SeenEntries = 0; m_resting.PrevPosition = 0;
		}

		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (Bars.CurrentBar == m_lastBar) return;
			m_lastBar = Bars.CurrentBar;
			exitBar();   // GX working stop / target / flat-by after a fill, on every closed bar
			if (!m_cfgDone) { m_cfgDone = true; writeCfg(); }
			// state phase: the Globex day reset (D-10 §2.8 item 6)
			DateTime day = tradingDayKey(Bars.Time[0]);
			if (day != m_day)
			{
				if (m_resting.On && StrategyInfo.MarketPosition == 0) exitDisarm();
				m_day = day; m_dayDone = false;
				m_resting.Filled = false; m_resting.SeenEntries = 0; m_resting.On = false;
			}
			if (StrategyInfo.MarketPosition != 0) return;
			decide();
		}

		/// <summary>Embedded GX uses the same non-throwing floor as the strategy (Ettienne 2026-12-16): 0 = no cost row, no widening.</summary>
		protected override int gxFloorTicks() { return optionalCostFloor(1); }

		protected override void StopCalc() { base.StopCalc(); }

		// ---- decision phase (flat only) ----
		private void decide()
		{
			int anchor = pocAnchor(m_day);
			bool wasOn = m_resting.On;
			bool cutoff = gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat);
			bool touched = wasOn && !double.IsNaN(m_restPoc) && pocTouched(BUY, Bars.Low[0], Bars.High[0], m_restPoc);
			ERestStep step = m_resting.Step(anchor, !cutoff && !touched);
			if (step == ERestStep.InPosition) return;
			if (step == ERestStep.Done)
			{
				m_dayDone = true;   // filled on today's anchor, or the resting limit ended: only the first test is traded
				if (!wasOn || (m_resting.Filled && m_resting.FillAnchor == anchor)) return;
				exitDisarm();
				string key = pocRestEndKey(cutoff, touched) ?? "first test used";
				if (key == "entry window (flat-by)") entryCutoff();
				else logSkip(key, skipDetail("poc(" + px(m_restPoc) + ") touched without a fill", riskNow(m_restPx, m_restStop), "first test only"));
				return;
			}
			if (step == ERestStep.Resend)
			{
				if (RecalcPending) { noteSkip("flow recalc pending"); return; }   // pause, keep On (D-10 §2.8 item 8)
				m_entry.Send(m_restPx, m_restQty);
				armExit(m_restPx, m_restStop, m_restQty);
				return;
			}
			if (m_dayDone || !IsRth()) return;
			lookForSetup();
		}

		private void lookForSetup()
		{
			if (!IsExist(2)) { logMissingData("Data2 daily"); return; }
			if (m_streamBad)
			{
				logSkip(m_streamErrDone ? ETraceLevel.Info : ETraceLevel.Error, "profile stream not data1",
					skipDetail("DevProfileDataStream(" + DevProfileDataStream.ToString(CultureInfo.InvariantCulture) + ") must be 1", double.NaN, "DevProfileDataStream=1"));
				m_streamErrDone = true;
				return;
			}
			ensureFloor();
			int entries = TradesToday;
			if (!sessionEntryAllowed(entries, MaxEntriesPerSession))
			{
				logSkip("session entry limit", skipDetail("entries(" + entries.ToString(CultureInfo.InvariantCulture) + ")", double.NaN, "MaxEntriesPerSession=" + MaxEntriesPerSession.ToString(CultureInfo.InvariantCulture)));
				return;
			}
			if (rollSkip()) return;
			VpExtra prior = PriorRthProfile();
			bool crosses = prior != null && profileCrossesRoll(prior);   // not prior.crossesRoll: buildOwnExtra never sets it (D-10 §2.3b item 4)
			string problem = priorProfileProblem(prior == null, prior != null && prior.pocComplete, prior != null && prior.isPartial, crosses);
			if (problem == "roll")
			{
				logSkip("prior profile crosses roll", skipDetail("priorStart(" + prior.startBar.ToString(CultureInfo.InvariantCulture) + ") bar(" + Bars.FullSymbolData.Current.ToString(CultureInfo.InvariantCulture) + ")", double.NaN, "priorProfileUsable"));
				return;
			}
			if (problem != null) { logSkip("warm-up", skipDetail("prior profile(" + problem + ")", double.NaN, "priorProfileUsable")); return; }
			VpExtra dev = RthProfile();
			if (dev == null || !(dev.poc > 0)) { logSkip("warm-up", skipDetail("developing profile(null)", double.NaN, "RthProfile")); return; }
			_DailyContext daily = DailyContext;
			double atr = daily != null ? daily.Atr20d : double.NaN;
			if (!(atr > 0)) { logSkip("warm-up", skipDetail("atr20d(0)", double.NaN, "Atr20d>0")); return; }
			double tick = orderTick();   // GX spec rev 1.4 §4.14.2 item 1: the MinMove / PriceScale order-price tick (never the profile tick)
			double p = prior.poc, d = dev.poc;
			SessionStats s = Session;
			if (s == null || !pocUntouchedToday(BUY, s.rthLow, s.rthHigh, p))
			{
				m_dayDone = true;   // the first test happened before the arm: the day is done (D-10 §5.2 item 2)
				logSkip("touched before arm", skipDetail("poc(" + px(p) + ") rth" + (BUY ? "Low(" + px(s == null ? 0 : s.rthLow) : "High(" + px(s == null ? 0 : s.rthHigh)) + ")", double.NaN, "first test only"));
				return;
			}
			if (!pocAwayBuilt(BUY, p, d, AwayAdrFrac, atr))
			{
				logSkip("no away move", skipDetail("dTicks(" + ((d - p) / tick).ToString("0.#", CultureInfo.InvariantCulture) + ") needTicks(" + ticksOf(AwayAdrFrac * atr, tick).ToString(CultureInfo.InvariantCulture) + ")",
					double.NaN, "AwayAdrFrac=" + px(AwayAdrFrac)));
				return;
			}
			double entry = roundPx(EPriceRole.LimitEntry, BUY, pocLimitPrice(BUY, p, FrontRunTicks, tick));   // GX spec rev 1.4 §4.14.4 step 1: LimitEntry role, the harder way (buy down, sell up)
			double structural = roundPx(EPriceRole.Stop, BUY, pocStructuralStop(BUY, p, StopAdrFrac, atr));   // GX spec rev 1.4 §4.14.4 step 2: Stop role, away from the entry
			// GX spec rev 1.4 §4.14.4 step 4: StopOk (at least 1 tick beyond the planned entry, tolerance 1e-6 x tick) on the rounded structural stop
			if (!stopOk(BUY, entry, structural, tick)) { logSkip("stop wrong side", skipDetail(BUY, entry, structural, "structural", Bars.Info.BigPointValue, "StopAdrFrac=" + px(StopAdrFrac))); return; }
			double widened = roundPx(EPriceRole.Stop, BUY, widenStop(BUY, entry, structural, m_floorTicks, tick));   // GX spec rev 1.4 §4.14.4 step 3: widen, then re-round (Stop role)
			if (!stopOk(BUY, entry, widened, tick)) { logSkip("stop wrong side", skipDetail(BUY, entry, widened, "widened", Bars.Info.BigPointValue, "CostFloorTicks=" + m_floorTicks.ToString(CultureInfo.InvariantCulture))); return; }
			double risk = riskPerContract(entry, widened, Bars.Info.BigPointValue);
			if (!pocBandOk(entry - widened, MaxStopAdrFrac, atr))
			{
				logSkip("stop too wide", skipDetail("stopTicks(" + ticksOf(entry - widened, tick).ToString(CultureInfo.InvariantCulture) + ") maxTicks(" + ((int)Math.Floor(MaxStopAdrFrac * atr / tick + 1e-9)).ToString(CultureInfo.InvariantCulture)
					+ ") atr20d(" + px(atr) + ")", risk, "MaxStopAdrFrac=" + px(MaxStopAdrFrac)));
				return;
			}
			if (entryCutoff()) return;
			if (RecalcPending) { noteSkip("flow recalc pending"); return; }
			int q = proposeSize(BUY ? 1 : -1, entry, structural, widened);   // q < 1: the sizer logged "size 0 (<bind>)" itself
			if (q < 1) return;
			m_restPx = entry; m_restStop = structural; m_restPoc = p; m_restQty = q;
			m_entry.Send(entry, q);
			m_resting.On = true;   // only the host sets On (D-10 §2.8 item 4)
			armExit(entry, structural, q);
		}

		/// <summary>D-10 §2.6 item 2 (rev 1.10, Ettienne 2026-12-16): the M-INSTR cost floor through the shared optionalCostFloor(1). A symbol with no
		/// cost row at all logs one startup Warning and gets no floor (stop unchanged); a known floor is used as before; a symbol that has a cost row but
		/// an unknown floor, or no profile, still goes through requireCostFloor (Error + throw unknown-field:cost, #216). No fallback floor.</summary>
		private void ensureFloor()
		{
			if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }
		}

		/// <summary>No entry order on or after the flat-by cutoff minus NoEntryMinutesBeforeFlat (as _PS_10 entryCutoff).</summary>
		private bool entryCutoff()
		{
			if (!gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat)) return false;
			DateTime day = tradingDayKey(Bars.Time[0]);
			if (day != m_cutoffLogDay) { m_cutoffLogDay = day; if (journalOn()) trace(ETraceLevel.Journal, "entry blocked: " + gxEntryCutoffNote(-1, NoEntryMinutesBeforeFlat)); }
			noteSkip("entry window (flat-by)");
			return true;
		}

		private double riskNow(double entry, double structural)
		{
			if (double.IsNaN(entry) || double.IsNaN(structural) || !m_floorResolved) return double.NaN;
			return riskPerContract(entry, roundPx(EPriceRole.Stop, BUY, widenStop(BUY, entry, structural, m_floorTicks, orderTick())), Bars.Info.BigPointValue);   // GX spec rev 1.4 §4.14.4: risk$/ct at the rounded widened stop
		}

		/// <summary>D-10 §2.6 item 5 / §2.7: arm embedded GX on every bar the entry is live. GX widens to the same floor, sends the fill-bar stop.</summary>
		private void armExit(double entry, double structural, int q)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = ETargetMode.SingleTarget;
			GxConfig.FinalTargetUnit = ETriggerUnit.RMultiple;
			GxConfig.FinalTargetValue = TargetR;
			GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = flatByExchangeHhmm(-1);
			GxConfig.MaxHoldDays = 0;
			GxConfig.RollExit = ERollExit.FlattenBeforeSplice;
			GxConfig.ExitControl = ExitControl;
			GxConfig.ControlExitBarsM1 = ControlExitBarsM1; GxConfig.ControlExitBarsM5 = ControlExitBarsM5; GxConfig.ControlExitBarsM15 = ControlExitBarsM15;
			GxConfig.ControlExitBarsH1 = ControlExitBarsH1; GxConfig.ControlExitBarsD1 = ControlExitBarsD1;
			exitPlan(BUY, entry, structural, q, market(structural), ID);
		}

		private ExitMarket market(double structural)
		{
			ExitMarket mkt = new ExitMarket();
			mkt.Tick = orderTick();
			try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			mkt.EntryStop = structural;
			mkt.SignalLow = Bars.Low[0]; mkt.SignalHigh = Bars.High[0];
			Resolution r = Bars.Info.Resolution;
			int size = (int)r.Size;
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = size; mkt.ResolutionLabel = size.ToString(CultureInfo.InvariantCulture) + " min";
			if (r.Type == EResolution.Hour) { mkt.BarMinutes = size * 60; mkt.ResolutionLabel = size.ToString(CultureInfo.InvariantCulture) + " hour"; }
			else if (r.Type == EResolution.Second) { mkt.BarKind = EGxBarKind.Second; mkt.ResolutionLabel = size.ToString(CultureInfo.InvariantCulture) + " sec"; }
			else if (r.Type == EResolution.Tick) { mkt.BarKind = EGxBarKind.Tick; mkt.ResolutionLabel = size.ToString(CultureInfo.InvariantCulture) + " tick"; }
			else if (r.Type != EResolution.Minute) { mkt.BarKind = EGxBarKind.Range; mkt.ResolutionLabel = size.ToString(CultureInfo.InvariantCulture) + " bars"; }
			return mkt;
		}

		/// <summary>D-10 §2.10: one CFG line at the first closed bar (typed values print through ToString; output only).</summary>
		private void writeCfg()
		{
			if (!traceOn(ETraceLevel.Info)) return;
			InstrumentProfile p = null;
			try { p = InstrumentProfileOf(1); } catch (Exception) { p = null; }
			string floor = p != null && p.cost.known && p.costFloorTicks > 0 ? p.costFloorTicks.ToString(CultureInfo.InvariantCulture) : "unknown";
			string htf = "off";
			if (Vwap2Active) htf = CurrentVwap2Stream == 3 ? "data3" : "ignored stream " + CurrentVwap2Stream.ToString(CultureInfo.InvariantCulture);
			ExitMarket mkt = market(double.NaN);
			string mapped; bool warn;
			GxConfig.ControlExitBarsM1 = ControlExitBarsM1; GxConfig.ControlExitBarsM5 = ControlExitBarsM5; GxConfig.ControlExitBarsM15 = ControlExitBarsM15;
			GxConfig.ControlExitBarsH1 = ControlExitBarsH1; GxConfig.ControlExitBarsD1 = ControlExitBarsD1;
			int n = ExitSession.ControlBars(GxConfig, mkt, out mapped, out warn);
			CultureInfo ci = CultureInfo.InvariantCulture;
			trace(ETraceLevel.Info, "CFG " + ID + " _POCPullbackLELX side(" + (BUY ? "long" : "short") + ") tf(" + mkt.ResolutionLabel + ")" + tickCfgFields()
				+ " data2(" + (IsExist(2) ? "daily" : "missing") + ") data3(" + (IsExist(3) ? BarsOfData(3).Info.Name : "none") + ")"
				+ " profile(own-rth src=" + DevelopingSource.ToString() + " window=" + OwnProfileWindow.ToString() + " ds=" + DevProfileDataStream.ToString(ci) + ")"
				+ " htfVwap(" + htf + ") flow(off) floor(" + floor + ")"
				+ " sizer(" + SizingMode.ToString() + " alloc=" + px(AllocationPct) + " risk=" + px(RiskPct) + " adv=" + px(MaxAdvPct) + " advDs=" + AdvDataStream.ToString(ci) + ")"
				+ " gx(target=" + px(TargetR) + "R control=" + ExitControl.ToString() + "/" + n.ToString(ci) + " " + mapped + ")"
				+ " NoEntryMinutesBeforeFlat=" + NoEntryMinutesBeforeFlat.ToString(ci) + " MaxEntriesPerSession=" + MaxEntriesPerSession.ToString(ci) + " FixedContracts=" + FixedContracts.ToString(ci)
				+ " ControlExitBars=" + ControlExitBarsM1.ToString(ci) + "/" + ControlExitBarsM5.ToString(ci) + "/" + ControlExitBarsM15.ToString(ci) + "/" + ControlExitBarsH1.ToString(ci) + "/" + ControlExitBarsD1.ToString(ci)
				+ " AwayAdrFrac=" + px(AwayAdrFrac) + " StopAdrFrac=" + px(StopAdrFrac) + " MaxStopAdrFrac=" + px(MaxStopAdrFrac) + " FrontRunTicks=" + FrontRunTicks.ToString(ci));
		}
	}
}
