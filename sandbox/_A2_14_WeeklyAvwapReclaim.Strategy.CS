// ## 1. Identity
// Catalogue ID: A2-14
// ID mapping: A2-14 -> _A2_14_WeeklyAvwapReclaim.Strategy.CS (class _A2_14_WeeklyAvwapReclaim).
// Name: A2-14 weekly AVWAP reclaim swing
// Header version: 2
// Rules version: specs/strategies/41-a2-14-weekly-avwap-reclaim-swing.md Rev 1.1 (locked 2026-12-28). Full-spec rebuild in place of the 2026-11-15 sandbox port;
// the file and class name are kept and the exits move from the host orders to the embedded GX (spec 41 section 14 item 10).
// Study class: _A2_14_WeeklyAvwapReclaim
// File: sandbox/_A2_14_WeeklyAvwapReclaim.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/trading-idea-catalogue.md heading for A2-14; specs/strategies/41-a2-14-weekly-avwap-reclaim-swing.md Rev 1.1.
// Taken from the source: the Rules line of the catalogue heading and the locked section 14 decisions of spec 41.
// Research assumption: the rules are daily; Data1 is 1-minute, so each Globex trading date is aggregated into one daily bar (low = the day low, close = the last 1m close) and
// the daily rules run once, on the first bar of the next trading date. The week-open AVWAP is CurrentVwap1 with Vwap1Type Week, reset at a Table roll
// (VwapConfig.resetPeriodSlotsOnRoll = true). ATR20d is DailyContext.Atr20d from the Data2 daily series (DailyConfig.dataStream = 2). The 20-day SMA and its slope are computed
// here from stored daily closes. A close back above after DaysBelow closes below buys at the next RTH open: the market order is sent on the bar stamped 09:30 ET of the next
// trading date and fills on the first RTH bar.
//
// ## 3. Hypothesis
// Mechanism: after >= DaysBelow daily closes below the week's AVWAP, a close back above it puts the week's average buyer back in profit while the 20-day trend is up.
// Link: specs/trading-idea-catalogue.md, the A2-14 heading. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: >= DaysBelow (2) consecutive daily closes strictly below the week-open AVWAP, then a daily close strictly above it, with the 20-day SMA of daily closes strictly
// above the previous day's SMA. A close equal to the AVWAP is neither below nor a reclaim and resets the count.
// Management: no break-even, no trail, no adds. GX holds the trade overnight.
// Exit: GX stop A214LS, GX target A214LT at 2 R, market exit A214LX on a daily close strictly back below the weekly AVWAP (GxInvalidate, INVALIDATE), the GX hold deadline
// (7 sessions counting the entry session), or the pre-splice roll flatten (GxInvalidate at the 15:45 ET bar of the last session before the Table roll date).
//
// ## 5. Timing
// Signal evaluated: closed Data1 bars only. CalcBar returns unless Bars.Status is EBarState.Close. Intra-bar order (spec 41 section 4): (0) trading-date change: dailyClose of
// the completed date, then the new daily bar; (1) running daily low, close and week AVWAP, rollResetOn(1) latched for the day; (2) GxMinutesToNews = minutesToNews(),
// GxInvalidate cleared when flat, GxInvalidate set for a pending back-below exit or a roll flatten, exitBar; (3) the unfilled-entry disarm (exitDisarm when GxArmed while flat);
// (4) the pending RTH-open entry (openEntry).
// Order sent: market A214LE on the bar stamped 09:30 ET of the trading date after the signal; it fills at the next bar's open (the first RTH bar).
// Can fill: the next bar after the order bar. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: long only (spec 41 section 14 item 7); the size q comes from the shared sizer.
// Re-entry: one pending entry at a time; a new signal while a trade is open is ignored; a skipped RTH-open entry ends that signal.
// Same session after a stop: no rule beyond the daily setup.
//
// ## 7. Instruments
// Market tag: futures
// Typical: MES first, MNQ as replication; GC / ZN as drift controls (catalogue A2-14).
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute (owner rule). The daily swing builds its daily bars from Data1 by Globex trading date. Data2 = 1-day.
// Data1: @MES 1-minute, 24h Globex template, dxFeed continuous unadjusted. Tests use data through 2024-12-31 only.
// Data2: 1-day, the same symbol: M-DAILY (DailyConfig.dataStream = 2, ATR20d) and the ThreeCap ADV20 (the research chart sets AdvDataStream = 2).
// Further series: Not applicable
// Warmup: 21 stored daily closes for the SMA slope and DailyContext.Atr20d > 0 (else warmup).
//
// ## 9. Entry and filters
// All of these must be true: the reclaim setup, the rising 20-day SMA, a planned entry above the widened stop at the RTH open, not a roll-window day or the roll lead, no tier-1
// EventBlackout, and a sizer q >= 1.
// Skip when (logSkip, Info, rate-limited per reason per trading day): warmup, trend-down, stop-beyond-entry, no-rth-open, roll-window, roll-flatten, setup-crosses-roll,
// event-blackout, size-0, position-open, unfilled.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(1, plannedEntry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview section 7.8.1), or FixedContracts in the
// mechanics mode (section 17). The entry order sends q; GX plans q lots.
// Risk limit: qR keeps q x the stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity; q < 1 skips (size-0), never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: market A214LE (Contracts.UserSpecified), sent on the bar stamped 09:30 ET.
// Exit orders: GX only (prefix A214): A214LS stop, A214LT target, A214LX market exits, A214LF protective stop. The host creates no exit orders. Hold up to 7 sessions (MaxHoldDays is 6 sessions after the entry session).
// Fill assumption: next bar open for the market entry. IOG is off.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions; the catalogue section 2.1 2-tick opening slippage applies to the 09:31 fill in the offline evaluation.
//
// ## 12. Trade management
// While open: GxMinutesToNews = minutesToNews() and exitBar on every closed Data1 bar. A completed daily close strictly below the weekly AVWAP sets GxInvalidate before the
// exitBar of the first bar of the next trading date (exit at the 18:00 ET Globex reopen). The pre-splice roll flatten sets GxInvalidate at or after the 15:45 ET bar of the last
// session before the Table roll date. GxInvalidate is cleared whenever flat.
//
// ## 13. Exits
// Hard stop: lowest low of the below days - StopAtrBuffer (0.1) x ATR20d, widened to m_floorTicks ticks from the planned entry at the RTH open when shorter; GX EntryProvided.
// Target: TargetR (2.0) x R above the planned entry, R = planned entry - widened stop (SingleTarget, Points).
// Time exit: GX HoldOvernight; MaxHoldDays = MaxHoldSessions (6) exits at the flat-by cutoff of the 6th open trading date after the entry session (the 7th session counting the
// entry day). GX HoldDeadline counts a CME holiday-halt session as a held session (accepted, spec 41 Rev 1.1 G6).
// Invalidation: a daily close strictly below the weekly AVWAP while in the trade (GxInvalidate, INVALIDATE).
// Roll: pre-splice flatten through _A214Rules.SessionsToRoll / RollFlattenDue (AV-01 rule) and GxInvalidate; rollResetOn(1) only as a fallback on the splice bar.
//
// ## 14. Regimes
// Suitable: an uptrend (rising 20-day SMA) with a failed dip below the weekly AVWAP.
// Unsuitable: a falling 20-day SMA; roll weeks.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "AV").
// Engines enabled: F-VWAP (Vwap1Type Week, Vwap1DataStream 1, VwapConfig.resetPeriodSlotsOnRoll true), M-DAILY (NeedsDaily, DailyConfig.dataStream 2, atrLength 20,
// atrRestartOnRoll false), F-SESS, M-EVENT (T1 -2/+10), M-INSTR (cost floor, margin), embedded GX. PriceAction, _DvpEngine and _TodNormaliser are not used.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, contract years 2000-2035, RollTableFromProfile; Off on a non-futures symbol), with the other protected settings set in code. They are not strategy inputs.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed bar for a later bar; the daily rules use only the completed trading date.
// Repaint: Not applicable. Closed bars only.
// Survivorship: Not applicable
// Rolls: RollDetection Table; a completed date with a roll gives no signal; a setup whose below days span a splice is skipped (setup-crosses-roll); no entry on a roll-window day
// or from the last session before the roll date through the roll date; a held trade is flattened before the splice.
// Data quality: Not yet verified on a chart.
// Other: DailyConfig.dataStream = 2 (Data2 daily series) replaces the port's aggregate-from-Data1 ATR, so results can differ from the PR #155 native baseline.
//
// ## 17. Parameters
// Each [Input] below is one of this strategy's own parameters. TraceLevel stays on the base.
//
// Input: DaysBelow
// Purpose: the minimum number of consecutive daily closes strictly below the week-open AVWAP before a reclaim (spec 41 section 4 step 1; locked section 14 item 2).
// Default: Two
// Units: daily closes
// Range: Two, Three (sweep {2, 3})
// Effect: Two needs 2 closes below, Three needs 3; a close equal to the AVWAP resets the count.
// Interactions: the reclaim close must be strictly above the AVWAP and the 20-day SMA must be rising.
// Fixed or research-tuned: sweep axis (catalogue A2-14)
//
// Input: StopAtrBuffer
// Purpose: the stop buffer below the lowest low of the below days (spec 41 section 5; locked section 14 item 5).
// Default: 0.1
// Units: multiples of ATR(20, daily) (not a percentage)
// Range: >= 0
// Effect: structural stop = lowest low of the below days - StopAtrBuffer x ATR20d, then widened to the cost floor from the planned entry at the RTH open.
// Interactions: the target is TargetR x (planned entry - widened stop).
// Fixed or research-tuned: fixed (catalogue A2-14)
//
// Input: TargetR
// Purpose: the profit target distance (spec 41 section 5; locked section 14 item 5).
// Default: 2.0
// Units: multiples of R, R = planned entry - widened stop
// Range: > 0
// Effect: GxConfig.FinalTargetValue = TargetR x R (Points) above the planned entry.
// Interactions: the back-below exit, the hold deadline and the roll flatten can close the trade before the target.
// Fixed or research-tuned: fixed (catalogue A2-14)
//
// Input: MaxHoldSessions
// Purpose: the time stop (spec 41 section 5; locked section 14 item 6).
// Default: 6
// Units: GX MaxHoldDays, trading sessions after the entry session
// Range: >= 1
// Effect: GxConfig.MaxHoldDays = MaxHoldSessions: GX exits at the flat-by cutoff of the MaxHoldSessions-th open trading date after the entry session (6 = 7 sessions counting the entry day).
// Interactions: the stop, the target, the back-below exit and the roll flatten can close the trade earlier.
// Fixed or research-tuned: fixed (spec 41 section 14 item 6)
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview section 7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset (the research chart sets 2).
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1; AdvDataStream 0 or a Data index.
// Effect: sets the entry size through proposeSize(side, entry, structuralStop, widenedStop). ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT); q < 1 skips (size-0), never a forced 1.
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-11-15 (kept for the 2026-12-28 rebuild). No result for this file has been read.
// catalogue-default: judge this file by its catalogue kill (generic criteria plus no lift over the controls: an unweighted weekly-average reclaim and a 5-day-SMA reclaim),
// catalogue section 2.3 and the A2 generic kill. The stricter stated rule decides. This header does not change the catalogue.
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
// Uncertainty: no run yet; the ASSUMPTION in section 16; the holdout still sealed.
// No automatic retune. No autonomous live trading. A later parameter change is a new set, written offline.
//
// ## 21. Log diagnostics
// journalArm name: A214LE.
// logSignal tag: A2-14
// Skip / flatten lines: A2-14 CFG / DAILY / SIGNAL / ENTRY / EXIT, and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay.
// The daily-swing RTH-open entry is exempt from the programme section 7.6a 09:30-09:45 intraday entry block (spec 41 Rev 1.1 G9).
// IOG is disabled. The exits are the embedded GX (exitPlan / exitBar).


using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>A2-14 rules that do not touch MultiCharts (spec 41 sections 3-5, 7, 8). tests/A214Tests compiles this file with A214_OFFMC.</summary>
	internal static class _A214Rules
	{
		public const int RollFlattenSessions = 1;          // AV-01 RollFlattenSessions default: the last session before the Table roll date
		public const int RollFlattenEtHHMM = 1545;         // the 15:45 ET bar (spec 41 section 5, Rev 1.1 B3)

		public static string Num(double v)
		{
			if (double.IsNaN(v)) return "NaN";
			if (double.IsInfinity(v)) return v > 0 ? "Inf" : "-Inf";
			return v.ToString("0.########", CultureInfo.InvariantCulture);
		}

		public static int DaysBelowCount(bool three) { return three ? 3 : 2; }

		/// <summary>Trading sessions from day (exclusive) to the next roll date on or after it (inclusive), weekends skipped: 0 on the
		/// roll date, 1 on the last session before it. int.MaxValue when no roll date is ahead (no Table, or a non-futures symbol).</summary>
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

		/// <summary>Roll lead: no new entries from RollFlattenSessions sessions before the roll date through the roll date.</summary>
		public static bool RollLead(int sessionsToRoll, int rollFlattenSessions) { return sessionsToRoll <= rollFlattenSessions; }

		/// <summary>Roll flatten: at or after the 15:45 ET bar of the session RollFlattenSessions before the roll, or any later session up to the roll date.</summary>
		public static bool RollFlattenDue(int sessionsToRoll, int rollFlattenSessions, int etMinutes, int flatEtHHMM)
		{
			if (sessionsToRoll < rollFlattenSessions) return true;
			return sessionsToRoll == rollFlattenSessions && etMinutes >= Minutes(flatEtHHMM);
		}

		public static int Minutes(int hhmm) { return (hhmm / 100) * 60 + (hhmm % 100); }

		/// <summary>Section 7: some ResetBars entry r with firstBelowBar &lt; r &lt;= current (the below days and the reclaim day span a roll splice).</summary>
		public static bool CrossesRoll(int firstBelowBar, int current, IList<int> resetBars)
		{
			if (resetBars == null || firstBelowBar < 0) return false;
			for (int i = 0; i < resetBars.Count; i++) { int r = resetBars[i]; if (firstBelowBar < r && r <= current) return true; }
			return false;
		}

		/// <summary>Section 4 step 2: the 20-day SMA of the latest 20 closes strictly above the SMA of the 20 closes ending one day earlier.
		/// closes is newest first. 0 = up, 1 = not up (trend-down), -1 = fewer than 21 closes (warmup).</summary>
		public static int Slope(IList<double> closes)
		{
			if (closes == null || closes.Count < 21) return -1;
			double a = 0, b = 0;
			for (int i = 0; i < 20; i++) { a += closes[i]; b += closes[i + 1]; }
			return a / 20.0 > b / 20.0 ? 0 : 1;
		}

		/// <summary>Section 5: lowest low of the below days - StopAtrBuffer x ATR20d.</summary>
		public static double StructuralStop(double lowBelow, double buffer, double atr) { return lowBelow - buffer * atr; }

		/// <summary>Section 5 (Rev 1.1 G8): widen the long structural stop to floorTicks ticks below the planned entry when it is shorter.</summary>
		public static double Widen(double plannedEntry, double structural, double floorDistance)
		{
			if (!(floorDistance > 0)) return structural;
			double floored = plannedEntry - floorDistance;
			return structural > floored ? floored : structural;
		}

		/// <summary>Section 4 step 4: the planned entry must be strictly above the widened stop.</summary>
		/// <summary>GX spec rev 1.4 §4.14.4 step 4: the stop is at least 1 tick beyond the planned entry; tick-relative tolerance 1e-6 x tick, exact on grid prices for any tick size.</summary>
		public static bool StopOk(int side, double entry, double stop, double tick)
		{
			if (double.IsNaN(entry) || double.IsNaN(stop)) return false;
			double tol = 1e-6 * tick;
			return side > 0 ? stop <= entry - tick + tol : side < 0 && stop >= entry + tick - tol;
		}
		public static bool StopBeyondEntryOk(double plannedEntry, double widenedStop) { return plannedEntry > widenedStop; }

		/// <summary>Section 5: target = planned entry + TargetR x (planned entry - widened stop).</summary>
		public static double Target(double plannedEntry, double widenedStop, double targetR) { return plannedEntry + targetR * (plannedEntry - widenedStop); }

		/// <summary>Section 4 step 4: the pending entry waits while the bar is in the evening or overnight session (port openEntry).</summary>
		public static bool BeforeRthOpen(DateTime et, DateTime day, TimeSpan rthStart) { return et.Date != day.Date || et.TimeOfDay < rthStart; }

		public static List<string> InputProblems(bool daysBelowDefined, double stopAtrBuffer, double targetR, int maxHoldSessions)
		{
			var bad = new List<string>();
			if (!daysBelowDefined) bad.Add("DaysBelow is not a defined EDaysBelow");
			if (double.IsNaN(stopAtrBuffer) || stopAtrBuffer < 0) bad.Add("StopAtrBuffer " + Num(stopAtrBuffer) + " is not >= 0");
			if (double.IsNaN(targetR) || !(targetR > 0)) bad.Add("TargetR " + Num(targetR) + " is not > 0");
			if (maxHoldSessions < 1) bad.Add("MaxHoldSessions " + maxHoldSessions + " is not >= 1");
			return bad;
		}
	}

	/// <summary>The A2-14 daily setup state (spec 41 section 4 steps 1-3): the below count, the lowest low of the below days and the first
	/// below day's first Data1 bar. Driven once per completed trading date by dailyClose.</summary>
	internal sealed class _A214Setup
	{
		public int Below;
		public double LowBelow = double.NaN;
		public int FirstBelowBar = -1;

		public void Reset() { Below = 0; LowBelow = double.NaN; FirstBelowBar = -1; }

		public bool Ready(int daysBelow) { return Below >= daysBelow; }

		/// <summary>A daily close strictly below the AVWAP: count it and track the lowest low of the below days.</summary>
		public void OnBelow(double dayLow, int dayFirstBar)
		{
			if (Below == 0) { LowBelow = dayLow; FirstBelowBar = dayFirstBar; }
			else LowBelow = Math.Min(LowBelow, dayLow);
			Below++;
		}
	}
}

#if !A214_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _A2_14_WeeklyAvwapReclaim : _VolumeProfileFuturesBase
	{
		// Spec 41 section 8.1: typed nested enum (port kept).
		public enum EDaysBelow { Two, Three }
		[Input] public EDaysBelow DaysBelow { get; set; }
		[Input] public double StopAtrBuffer { get; set; }
		[Input] public double TargetR { get; set; }
		[Input] public int MaxHoldSessions { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview section 7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		private const string ID = "A2-14";
		private const string RulesVersion = "spec41-rev1.1";
		private const int NewsExitMinutes = 0;   // spec 41 section 5: GxConfig.NewsExitMinutes = 0

		protected override string PortfolioFamily { get { return "AV"; } }

		private IOrderMarket m_le;
		private readonly List<double> m_closes = new List<double>();   // completed daily closes, newest first (at most 21)
		private readonly _A214Setup m_setup = new _A214Setup();
		private int m_held;
		private double m_structural;
		private bool m_hasDay, m_dRoll, m_pending, m_backBelow, m_sent, m_invalid, m_cfgLogged, m_floorResolved;
		private int m_floorTicks, m_dayFirstBar;
		private DateTime m_pendingDay = DateTime.MinValue;
		private DateTime m_day = DateTime.MinValue;
		private double m_dLow, m_dClose, m_dVwap = double.NaN;

		// Trade state.
		private bool m_inTrade;
		private int m_tradeQty;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR;

		public _A2_14_WeeklyAvwapReclaim(object _ctx) : base(_ctx)
		{
			DaysBelow = EDaysBelow.Two; StopAtrBuffer = 0.1; TargetR = 2.0; MaxHoldSessions = 6;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			NeedsDaily = true; DailyConfig.dataStream = 2; DailyConfig.atrLength = 20; DailyConfig.atrRestartOnRoll = false;   // Rev 1.1 G15: ATR20d from the Data2 daily series
			Vwap1Type = EVwapType.Week; Vwap1DataStream = 1;
			VwapConfig.resetPeriodSlotsOnRoll = true;   // Rev 1.1 G7: the week VWAP restarts on the new contract at a Table roll
			GxOrderPrefix = "A214"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6 (PS-24:650)
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A214LE", EOrderAction.Buy));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			NeedsDaily = true; DailyConfig.dataStream = 2; DailyConfig.atrLength = 20; DailyConfig.atrRestartOnRoll = false;   /* _CustomSignal reads NeedsDaily / DailyConfig.dataStream inside base.StartCalc, so they are re-applied first */
			Vwap1Type = EVwapType.Week; Vwap1DataStream = 1; VwapConfig.resetPeriodSlotsOnRoll = true;   // read once by configureVwap during base.StartCalc
			/* Coder 2026-11-22: a recalc reuses this object, so the history from the previous pass is cleared (no lookahead from a reused list) */ m_closes.Clear();
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22: the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _A214Rules.InputProblems(DaysBelow == EDaysBelow.Two || DaysBelow == EDaysBelow.Three, StopAtrBuffer, TargetR, MaxHoldSessions);
			if (bad.Count > 0)
			{
				m_invalid = true;
				trace(ETraceLevel.Error, ID + " Error: invalid inputs, no trades this run: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_setup.Reset(); m_held = 0; m_structural = 0;
			m_hasDay = m_dRoll = m_pending = m_backBelow = m_sent = m_invalid = m_cfgLogged = false;
			m_floorTicks = 0; m_floorResolved = false; m_dayFirstBar = -1;
			m_pendingDay = DateTime.MinValue; m_day = DateTime.MinValue;
			m_dLow = 0; m_dClose = 0; m_dVwap = double.NaN;
			resetTrade();
		}

		private void resetTrade()
		{
			m_inTrade = false; m_tradeQty = 0;
			m_fill = 0; m_mfe = 0; m_mae = 0; m_oneR = 0;
		}

		/// <summary>Spec 41 section 4 intra-bar order: (0) trading-date change and dailyClose; (1) the running daily bar; (2) GxMinutesToNews,
		/// GxInvalidate, exitBar; (3) the unfilled-entry disarm; (4) the pending RTH-open entry.</summary>
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (!m_cfgLogged) logCfg();
			int pos = StrategyInfo.MarketPosition;
			DateTime day = GlobexDate(Bars.Time[0]);
			if (day != m_day)
			{
				if (m_hasDay) dailyClose(pos);   // (0) the completed trading date
				m_day = day; m_hasDay = true; m_dLow = Bars.Low[0]; m_dRoll = false;
				m_dayFirstBar = Bars.FullSymbolData.Current;
			}
			else m_dLow = Math.Min(m_dLow, Bars.Low[0]);
			m_dClose = Bars.Close[0]; m_dVwap = CurrentVwap1;   // (1) latched at the daily close: the value at the last Data1 bar of the trading date
			if (rollResetOn(1)) m_dRoll = true;

			pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos);
			DateTime et = ToEastern(Bars.Time[0]);
			if (pos != 0)
			{
				track();
				rollFlatten(day, et, pos);   // (2) the pre-splice roll flatten, with rollResetOn(1) as the fallback
			}
			else if (GxInvalidate) GxInvalidate = false;   // cleared whenever flat
			if (pos == 0) m_backBelow = false;
			else if (m_backBelow) GxInvalidate = true;   // the back-below exit found by dailyClose on this bar
			GxMinutesToNews = minutesToNews();
			exitBar();

			pos = StrategyInfo.MarketPosition;
			if (pos != 0) { afterExitBar(); if (m_pending) { m_pending = false; logSkip("position-open", "day " + dayText(day) + ": a position is still held, the pending RTH-open entry is dropped"); } return; }
			if (m_inTrade) onFlat();
			// (3) a market entry sent on the previous bar that did not fill must not leave GX armed while flat
			if (m_sent) { m_sent = false; if (GxArmed) { exitDisarm(); logSkip("unfilled", "the market entry A214LE sent on the previous bar did not fill: GX arm dropped"); } }
			if (m_invalid) return;
			if (m_pending) openEntry(day);   // (4)
		}

		private static string dayText(DateTime day) { return day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }

		private int daysBelow() { return _A214Rules.DaysBelowCount(DaysBelow == EDaysBelow.Three); }

		/// <summary>Spec 41 section 4 steps 1-3, once per completed trading date (the first Data1 bar of the next trading date).</summary>
		private void dailyClose(int pos)
		{
			// Analyst MC17 (2024-01-15 MLK): a CME holiday session halts at 12:00 CT and its trades carry the next day's trade date, so
			// its daily bar is not a settled daily close. It is not counted as a close, a held day or an entry signal.
			if (IsNoRthDay(m_day))
			{
				if (journalOn()) trace(ETraceLevel.Journal, ID + " DAILY date(" + dayText(m_day) + ") holiday session, not a daily close");
				return;
			}
			double vwap = m_dVwap, close = m_dClose;
			double atr;
			try { atr = DailyContext != null ? DailyContext.Atr20d : double.NaN; } catch (Exception) { atr = double.NaN; }
			bool held = pos > 0 || m_inTrade;
			if (held)
			{
				m_held++;   // one per completed trading day
				if (!double.IsNaN(vwap) && close < vwap)
				{
					m_backBelow = true;   // GxInvalidate before the exitBar of this bar: market exit at the next trading date's first bar
					if (journalOn()) trace(ETraceLevel.Journal, ID + " BACK-BELOW date(" + dayText(m_day) + ") close(" + _A214Rules.Num(close) + ") wvwap(" + _A214Rules.Num(vwap) + "): GxInvalidate before exitBar");
				}
			}
			m_closes.Insert(0, close); if (m_closes.Count > 21) m_closes.RemoveAt(21);
			int slope = _A214Rules.Slope(m_closes);
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " DAILY date(" + dayText(m_day) + ") close(" + _A214Rules.Num(close) + ") wvwap(" + _A214Rules.Num(vwap) + ") below(" + m_setup.Below + ") smaSlope(" + (slope < 0 ? "warmup" : slope == 0 ? "up" : "down") + ")");
			if (held) return;   // a new signal while a trade is open is ignored
			if (m_dRoll) { m_setup.Reset(); return; }   // a completed date with a roll gives no signal
			if (double.IsNaN(vwap)) return;
			if (close < vwap) { m_setup.OnBelow(m_dLow, m_dayFirstBar); return; }
			if (!(close > vwap) || !m_setup.Ready(daysBelow())) { m_setup.Reset(); return; }   // equal to the AVWAP: neither below nor a reclaim
			// reclaim candidate
			if (slope < 0 || !(atr > 0)) { logSkip("warmup", "date " + dayText(m_day) + ": " + (slope < 0 ? m_closes.Count + " of 21 daily closes for the SMA slope" : "ATR20d(" + _A214Rules.Num(atr) + ") not ready")); m_setup.Reset(); return; }
			if (slope != 0) { logSkip("trend-down", "date " + dayText(m_day) + ": the 20-day SMA of daily closes is not strictly above the previous day's SMA"); m_setup.Reset(); return; }
			if (_A214Rules.CrossesRoll(m_setup.FirstBelowBar, Bars.FullSymbolData.Current, ResetBars))
			{
				logSkip("setup-crosses-roll", "date " + dayText(m_day) + ": the below days and the reclaim day span a roll splice (first below bar " + m_setup.FirstBelowBar + ", bar " + Bars.FullSymbolData.Current + ")");
				m_setup.Reset(); return;
			}
			m_structural = roundPx(EPriceRole.Stop, true, _A214Rules.StructuralStop(m_setup.LowBelow, StopAtrBuffer, atr));   // GX spec rev 1.4 §4.14.4 step 2: the structural stop down (long only)   // Rev 1.1 G8: no cost-floor widening at the signal close
			m_setup.Reset();
			m_pending = true; m_pendingDay = DateTime.MinValue;   // the new trading date is set by openEntry
			if (journalOn()) trace(ETraceLevel.Journal, ID + " SIGNAL date(" + dayText(m_day) + ") close(" + _A214Rules.Num(close) + ") stop(" + _A214Rules.Num(m_structural) + ") pendingNextOpen");
		}

		/// <summary>Spec 41 section 4 step 4: the market entry on the bar stamped 09:30 ET of the next trading date (port openEntry).</summary>
		private void openEntry(DateTime day)
		{
			if (m_pendingDay == DateTime.MinValue) m_pendingDay = day;
			if (StrategyInfo.MarketPosition != 0) { m_pending = false; logSkip("position-open", "day " + dayText(day) + ": a position is open, the pending RTH-open entry is dropped"); return; }
			if (day != m_pendingDay || IsNoRthDay(day))
			{   // the entry date is a no-RTH date or passed without an RTH open: drop it
				m_pending = false;
				logSkip("no-rth-open", "entry date " + dayText(m_pendingDay) + " is a no-RTH date or passed without an RTH open: the pending entry is dropped");
				return;
			}
			DateTime et = ToEastern(Bars.Time[0]);
			if (et.Date != day.Date || et.TimeOfDay < m_rthStart) return;   // still the evening or the overnight session
			m_pending = false;
			string time = et.TimeOfDay.ToString(@"hh\:mm", CultureInfo.InvariantCulture);
			double px = Bars.Close[0], tick = orderTick();   // the pre-open price
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, true, _A214Rules.Widen(px, m_structural, m_floorTicks * tick));   // GX spec rev 1.4 §4.14.4 step 3: the widened stop re-rounded   // Rev 1.1 G8: widened once, from the planned entry at the open
			if (!_A214Rules.StopOk(1, px, m_structural, tick) || !_A214Rules.StopOk(1, px, widened, tick))   // GX spec rev 1.4 §4.14.4 step 4: StopOk on the rounded structural and the rounded widened stop before proposeSize
			{
				logSkip("stop-beyond-entry", "day " + dayText(day) + " " + time + " ET: the pre-open price " + _A214Rules.Num(px) + " is not at least 1 tick above the structural stop " + _A214Rules.Num(m_structural) + " or the widened stop " + _A214Rules.Num(widened) + ((!(double.IsNaN(widened) || double.IsInfinity(widened)) && 1 * (px - widened) > 0) ? " risk$/ct(" + _A214Rules.Num(Math.Abs(px - widened) * bpv()) + ")" : (!(double.IsNaN(m_structural) || double.IsInfinity(m_structural)) && 1 * (px - m_structural) > 0) ? " risk$/ct(" + _A214Rules.Num(Math.Abs(px - m_structural) * bpv()) + ")" : (double.IsNaN(widened) || double.IsInfinity(widened)) && (double.IsNaN(m_structural) || double.IsInfinity(m_structural)) ? " risk$/ct(n/a: no stop)" : " risk$/ct(n/a: stop on the wrong side of the entry)"));
				return;
			}
			int sessionsToRoll = RollDetection == ERollDetection.Off ? int.MaxValue : _A214Rules.SessionsToRoll(tradingDayKey(Bars.Time[0]), RollDates);
			if (IsRollWindow(day) || rollOn(1) || (RollDetection != ERollDetection.Off && _A214Rules.RollLead(sessionsToRoll, _A214Rules.RollFlattenSessions)))
			{
				logSkip("roll-window", "day " + dayText(day) + " " + time + " ET: roll-window day or roll lead (sessionsToRoll " + sessionsToRoll + "): no entry from the last session before the roll date through the roll date");
				return;
			}
			if (EventBlackout)
			{
				logSkip("event-blackout", "day " + dayText(day) + " " + time + " ET: tier-1 blackout -2/+10 at the RTH-open entry");
				return;
			}
			int q = proposeSize(1, px, m_structural, widened);
			if (q < 1)
			{
				logSkip("size-0", "day " + dayText(day) + " " + time + " ET: entry(" + _A214Rules.Num(px) + ") widenedStop(" + _A214Rules.Num(widened) + ") risk$/ct(" + _A214Rules.Num((px - widened) * bpv()) + ") (see the SIZE line for the binding cap)");
				return;
			}
			double target = roundPx(EPriceRole.Target, true, _A214Rules.Target(px, widened, TargetR));   // GX spec rev 1.4 §4.14.4 step 5: the target up
			configureGx(target - px);
			double gxStop = exitPlan(true, px, widened, q, market(widened), "A214LE");
			if (double.IsNaN(gxStop)) { logSkip("plan-rejected", "day " + dayText(day) + " " + time + " ET: GX exitPlan rejected the plan"); return; }
			m_le.Send(q);
			m_sent = true;
			if (journalOn())
			{
				journalArm("A214LE", px, gxStop, target, null);
				trace(ETraceLevel.Journal, ID + " ENTRY time(" + time + " ET) px(" + _A214Rules.Num(px) + ") stop(" + _A214Rules.Num(gxStop) + ") target(" + _A214Rules.Num(target) + ") q(" + q + ")");
			}
		}

		// ---- GX (spec 41 section 5) ----

		private void configureGx(double targetPoints)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = ETargetMode.SingleTarget;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points; GxConfig.FinalTargetValue = targetPoints;
			GxConfig.BreakEven = EBreakEven.Off;
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.HoldOvernight;
			GxConfig.FlatByHHMM = -1;
			GxConfig.MaxHoldDays = MaxHoldSessions;   // 6: the flat-by cutoff of the 6th open trading date after the entry session
			GxConfig.TimeStopBars = 0; GxConfig.TimeStopMinutes = 0;
			GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;
			GxConfig.NewsExitMinutes = NewsExitMinutes;
		}

		private ExitMarket market(double widened)
		{
			ExitMarket mkt = new ExitMarket();
			mkt.Tick = orderTick(); mkt.FloorTicks = m_floorTicks;
			try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			mkt.EntryStop = widened; mkt.SignalLow = Bars.Low[0]; mkt.SignalHigh = Bars.High[0];
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);   // Data1 minutes
			return mkt;
		}

		/// <summary>Section 5 roll flatten (Rev 1.1 B3): GxInvalidate at or after the 15:45 ET bar of the last session before the Table roll date;
		/// rollResetOn(1) only as a fallback if a position is still open on the splice bar.</summary>
		private void rollFlatten(DateTime day, DateTime et, int pos)
		{
			if (GxInvalidate || pos == 0 || RollDetection == ERollDetection.Off) return;
			int sessionsToRoll = _A214Rules.SessionsToRoll(tradingDayKey(Bars.Time[0]), RollDates);
			int etMin = (int)et.TimeOfDay.TotalMinutes;
			bool due = _A214Rules.RollFlattenDue(sessionsToRoll, _A214Rules.RollFlattenSessions, etMin, _A214Rules.RollFlattenEtHHMM);
			bool fallback = rollResetOn(1);
			if (!due && !fallback) return;
			GxInvalidate = true;
			logSkip("roll-flatten", "day " + dayText(day) + " " + et.TimeOfDay.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET: " + (due ? "pre-splice flatten, sessionsToRoll " + sessionsToRoll : "fallback flatten on the splice bar (rollResetOn)") + ": GxInvalidate before exitBar");
		}

		// ---- position ----

		private void onFill(int pos)
		{
			m_inTrade = true; m_sent = false; m_held = 0;
			m_fill = StrategyInfo.AvgEntryPrice;
			m_mfe = 0; m_mae = 0; m_netAtEntry = NetProfit;
		}

		private void track()
		{
			m_mfe = Math.Max(m_mfe, Bars.High[0] - m_fill);
			m_mae = Math.Max(m_mae, m_fill - Bars.Low[0]);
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
				trace(ETraceLevel.Journal, ID + " EXIT reason(" + r + ") px(" + _A214Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") sessionsHeld(" + m_held + ")");
			resetTrade();
			m_backBelow = false;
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
		/// is not widened); a known floor is used; a symbol with a cost row but an unknown floor, or no profile, still goes through requireCostFloor
		/// (Error + throw unknown-field:cost). Resolved once per run (reset in resetRun).</summary>
		private void ensureFloor()
		{
			if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }
		}

		private void logCfg()
		{
			m_cfgLogged = true;
			ensureFloor();
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, ID + " CFG rules(" + RulesVersion + ")" + tickCfgFields() + " DaysBelow(" + daysBelow() + ") stopAtrBuffer(" + _A214Rules.Num(StopAtrBuffer) + ") targetR(" + _A214Rules.Num(TargetR)
				+ ") MaxHoldSessions(" + MaxHoldSessions + ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ") daily(Data2) session(HoldOvernight) side(long only) family(" + PortfolioFamily + ")");
		}

		private double minutesToNews()
		{
			// PS-19:783 returns NaN when NewsExitMinutes <= 0; here NewsExitMinutes is fixed at 0, so that guard would make the read unreachable (CS0162).
			try { var e = EventCalendar; return e != null ? e.MinutesTo(EEventTier.T1) : double.NaN; } catch (Exception) { return double.NaN; }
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
