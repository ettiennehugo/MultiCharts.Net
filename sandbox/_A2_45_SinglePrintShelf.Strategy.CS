// ## 1. Identity
// Catalogue ID: A2-45
// ID mapping: A2-45 -> _A2_45_SinglePrintShelf.Strategy.CS (class _A2_45_SinglePrintShelf).
// Name: A2-45 single-print shelf as a destination (near-edge target, runner to the far edge)
// Header version: 2
// Rules version: specs/strategies/24-a2-45-single-print-shelf-destination.md Rev 1.2 (locked 2026-12-27). Full-spec rebuild in place of the 2026-11-15 sandbox port.
// Study class: _A2_45_SinglePrintShelf
// File: sandbox/_A2_45_SinglePrintShelf.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/strategies/24-a2-45-single-print-shelf-destination.md Rev 1.2 (catalogue A2-45, Analyst 2 Rev 6 from Keller B4 Ch 6.5; A2-41 to A2-48 conventions, sections 2.1-2.3).
// Taken from the source: an unfilled single-print shelf (at least 4 rows) from the last 1-5 completed RTH sessions as the destination, its near edge 0.5-2.5 x ATR30 from price, after 10:00 ET a 15-minute close above the prior 15-minute high and above sVWAP (short: below the prior low and below sVWAP), the VA-midpoint migration and composite HVN filters, market next bar, stop min(2-bar low, entry - 1.0 x ATR15) - 1 tick, T1 60% at the near edge - 1 tick, runner to the far edge - 1 tick, stop to entry after T1, skip when T1 < 1.0 R, flat by 15:55 ET, one trade per shelf.
// Research assumption: none beyond the locked spec (section 14 items 1-10). The port (Data1 15-minute blocks, Session VWAP slot, one attempt per day, Gate / ExitMode presets, hostGate / sandboxBook) is replaced by this rebuild; the file and class name are kept (section 14 item 9).
//
// ## 3. Hypothesis
// Mechanism: a single-print shelf is a run of thin rows left by a fast initiative move; it is a destination, not a barrier: take the near edge, leave a runner for the far edge (Keller B4 Ch 6.5, catalogue A2-45, a hypothesis).
// Link: specs/strategies/24-a2-45-single-print-shelf-destination.md section 1. Do not paste the entry.
//
// ## 4. Trade walkthrough
// Trigger: on a closed 15-minute Data2 bar with ET close time in [DecisionStartHHMM, DecisionEndHHMM] (10:00-14:30, inclusive): an unused, unfilled shelf above the close (long) whose near edge E_n is MinDistAtrLong-MaxDistAtrLong x ATR30 away (nearest wins), the close above the prior 15-minute high and above sVWAP (strict). Short mirror for shelves below.
// Management: none by the host. GX holds the stop, T1 (T1ScalePct of q) at E_n - 1 tick, the runner at E_f - 1 tick, break-even after T1 and the flat-by exit; no trail, no adds.
// Exit: GX stop A245LS / A245SS, T1 A245LT1 / A245ST1, runner A245LT / A245ST, market exits A245LX / A245SX (flat by 15:55 ET; a news exit when NewsExitMinutes > 0).
// The host sends no exit order of its own; exitPlan is called in the same CalcBar as the entry Send, with the 15-minute decision close as the planned entry.
//
// ## 5. Timing
// Signal evaluated: closed bars only. CalcBar returns unless Bars.Status is EBarState.Close; the decision runs once per new closed 15-minute Data2 bar (HtfClosedBar(2, ...)).
// Order sent: market next bar A245LE / A245SE on the Data1 bar that sees the 15-minute close.
// Can fill: the next Data1 bar. IOG is disabled.
//
// ## 6. Position and re-entry
// Position: flat or one position; no adds.
// Re-entry: one trade per shelf (identity = profile startBar + lo + hi). A shelf is used only when its entry order is sent; a skipped signal does not use it. Other shelves may trade later the same day once flat (locked, section 14 item 6).
// Same session after a stop: yes on another unused shelf; never on the same shelf.
//
// ## 7. Instruments
// Market tag: futures-only
// Typical: @ES first; @NQ as the correlated replication. Other roots are Not yet verified.
// Validated: Not yet verified
//
// ## 8. Data
// Data1: @ES 1-minute, dxFeed continuous unadjusted, 24h Globex template. Tests use data through 2024-12-31 only.
// Data2: @ES 15-minute, same symbol and template (decision bars, prior 15-minute high / low, the 2-bar stop extreme, ATR15 and ATR30).
// Further series: Data3 = @ES 1-day for ThreeCap (set AdvDataStream = 3 on the research chart; the input default stays 0 = not set).
// Warmup: ATR15 needs 15 closed 15-minute bars and ATR30 15 clock-aligned 30-minute bars seen by the strategy; shelves need at least one completed Own RTH profile.
//
// ## 9. Entry and filters
// All of these must be true: a decision bar in the window, ATR15 / ATR30 / sVWAP known, a candidate shelf for the side (unused, unfilled, not across a roll splice, rows >= ShelfMinRows for the side, distance in band), the trigger, the migration and HVN filters not against, the Side input allows the side, not a roll-window day (IsRollWindow(day) || rollOn(1)), no EventBlackout, not inside the NewsExitMinutes window, the entry cutoff open, a stop at least 1 tick beyond the entry, T1 at least MinT1R x R, and a sizer q of at least 1.
// Skip when: warmup, no-shelf, inside-shelf, migration-against, hvn-between, no-trigger, t1-under-r, stop-beyond-entry, roll-window, news, event-blackout, side-off, size-0, entry-cutoff (rate-limited Info lines through logSkip); plan-rejected and unfilled for the GX plan.
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it (catalogue 2.1, early closes included). The 14:30 ET decision end comes first on a normal day.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = proposeSize(side, entry, structuralStop, widenedStop) = min(qA, qR, qV) (programme overview §7.8.1), or FixedContracts in the mechanics mode. Every entry order sends q; GX plans q lots, T1 = T1ScalePct of q (a 1-lot q exits at T1, SingleLotMode ExitAtT1).
// Risk limit: qR keeps q x the widened stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a rate-limited size-0 line, never a forced 1.
// Size is never shrunk to fit a stop: yes. The floor is optionalCostFloor(1) ticks (resolved once per run; no cost row = one startup Warning and the stop unchanged).
//
// ## 11. Orders, execution, and costs
// Entry order: A245LE / A245SE (market next bar), Contracts.UserSpecified with q in Send.
// Exit orders: GX only (prefix A245): A245LS / A245SS stop, A245LT1 / A245ST1 T1, A245LT / A245ST runner, A245LX / A245SX and A245LF / A245SF market exits.
// Fill assumption: next bar for a market order. IOG is off; Bar Magnifier off by default.
// Costs: MultiCharts commission and slippage per the IBKR cost assumptions (ES 17 USD round trip); the cost floor widens a short stop. Not yet verified on this file.
//
// ## 12. Trade management
// While open: exitBar on every closed Data1 bar (GxMinutesToNews = minutesToNews() first). Break-even after T1 (stop to entry, no offset); no trail, no adds.
//
// ## 13. Exits
// Hard stop: long min(lowest low of the last 2 closed 15-minute bars, close - StopAtrLong x ATR15) - StopBufferTicksLong ticks (short mirror), widened to the cost floor; GX EntryProvided.
// Target: GX ScaleOutThenRunner in Points: T1 = |E_n -/+ TargetOffsetTicks - entry| for T1ScalePct of q, the runner = |E_f -/+ TargetOffsetTicks - entry|; BreakEven AfterT1.
// Time exit: flat by 15:55 ET (GxConfig.SessionExit = FlatBy, FlatByHHMM = -1, early close RTH close - 5 min). No overnight hold; no time stop.
// Invalidation: none after the fill. A market entry that did not fill (e.g. the Portfolio Trader MM refused it) drops the GX arm on the next bar (exitDisarm).
//
// ## 14. Regimes
// Suitable: RTH sessions that move toward a recent unfilled shelf with initiative (close beyond the prior 15-minute extreme and sVWAP).
// Unsuitable: value migrating against the trade, congested HVNs between price and the shelf, roll-window days and the sessions after a roll, tier-1 news windows.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase (PortfolioFamily = "PS").
// Engines enabled: F-PROF (DevelopingSource Own, OwnProfileWindow Rth, migrationProfiles, SinglePrints, profileCrossesRoll), F-COMP / F-HVN (Composite(1, 5).hvns), F-SESS (Session.rthHigh / rthLow, IsRthValueBarEt), M-MTF (HtfStreams = Data2), M-EVENT (T1 -2/+10), embedded GX. F-VWAP Session slot only for the ChartSession comparison cell.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, RollTableFromProfile; Off on a non-futures symbol), EventConfig T1 blackout -2/+10 (no flatten), Vwap1Type = Session on Data1 only when VwapAnchor = ChartSession. They are not strategy inputs. NeedsDaily stays false.
//
// ## 16. Pitfalls
// Lookahead: orders are sent from a closed Data1 bar for a later bar; 15-minute bars are read through HtfClosedBar only; shelves come from COMPLETED RTH profiles; sVWAP and today's RTH range are snapshotted on the Data1 bar at the 15-minute close time.
// Repaint: Not applicable (closed bars only).
// Survivorship: Not applicable
// Rolls: no entry on a roll-window day (IsRollWindow(day) || rollOn(1)); a shelf whose profile starts before a splice up to today is excluded (profileCrossesRoll(e), not e.crossesRoll, which migrationProfiles never sets), so no shelf qualifies for up to ShelfAgeSessions sessions after a roll; continuous unadjusted data.
// Data quality: SinglePrints needs the Own profile's rows; Not yet verified on a chart.
// Other: ATR15 and ATR30 are simple means of 14 closed true ranges (not Wilder); a pair or true range across a missing bar or the 17:00-18:00 ET halt uses high - low.
//
// ## 17. Parameters
// Strategy inputs besides the inherited TraceLevel are listed below.
// Fixed or research-tuned: the catalogue core is fixed; the registered sweep is ShelfAgeSessions {1, 5} x T1ScalePct {0.50, 0.60} (4 cells). The sweep stays in the catalogue.
//
// Input: Side
// Purpose: direction filter (spec 24 section 4 step 11; locked, section 14 item 7).
// Default: Both
// Units: enum ESide { Both, LongOnly, ShortOnly }
// Range: Both, LongOnly, ShortOnly
// Effect: LongOnly skips a short signal and ShortOnly a long one, each with a rate-limited side-off Info line; the shelf is not used.
// Interactions: none; the shelf list is shared by both sides.
// Fixed or research-tuned: fixed
//
// Input: VwapAnchor
// Purpose: the sVWAP source of the trigger (spec 24 section 3; locked, section 14 item 5).
// Default: RthLocal
// Units: enum EA245VwapAnchor { RthLocal, ChartSession }
// Range: RthLocal, ChartSession
// Effect: RthLocal: the local RTH accumulator from the first bar closing after 09:30 ET, snapshotted at the 15-minute close time (primary). ChartSession: F-VWAP CurrentVwap1 with the chart-session reset (18:00 ET on Globex), a comparison cell.
// Interactions: ChartSession sets Vwap1Type = Session and Vwap1DataStream = 1 in StartCalc before base.StartCalc.
// Fixed or research-tuned: comparison cell (locked default RthLocal)
//
// Input: ShelfAgeSessions
// Purpose: how many completed RTH sessions back shelves are taken (catalogue A2-45; locked, section 14 item 2).
// Default: 5
// Units: completed RTH sessions
// Range: 1 to 5; an invalid value logs an Error and the run takes no trades.
// Effect: shelves from older sessions are ignored; used shelves drop out of the used set once their session leaves this window.
// Interactions: rolls (a pre-roll session gives no shelf); holidays do not age shelves.
// Fixed or research-tuned: research-tuned (sweep axis {1, 5})
//
// Input: ShelfMinRowsLong / ShelfMinRowsShort
// Purpose: the minimum shelf height per side (catalogue conventions; spec 24 section 4 step 2, I1).
// Default: 4
// Units: profile rows (ticks)
// Range: 2 to 40; an invalid value logs an Error and the run takes no trades.
// Effect: the list is built with SinglePrints(e, min(long, short)); a shelf is a long candidate only with rows >= ShelfMinRowsLong and a short candidate only with rows >= ShelfMinRowsShort.
// Interactions: the default 0.2 row cut of SinglePrints (not an input).
// Fixed or research-tuned: fixed
//
// Input: MinDistAtrLong / MinDistAtrShort
// Purpose: the nearest allowed near edge (catalogue A2-45).
// Default: 0.5
// Units: multiple of ATR30
// Range: 0 or more, and below MaxDistAtr for the side; an invalid value logs an Error and the run takes no trades.
// Effect: a shelf whose near edge is closer than this to the decision close is not a candidate (inclusive bound).
// Interactions: MaxDistAtrLong / MaxDistAtrShort; ATR30.
// Fixed or research-tuned: fixed
//
// Input: MaxDistAtrLong / MaxDistAtrShort
// Purpose: the farthest allowed near edge (catalogue A2-45).
// Default: 2.5
// Units: multiple of ATR30
// Range: greater than MinDistAtr for the side; an invalid value logs an Error and the run takes no trades.
// Effect: a shelf whose near edge is farther than this from the decision close is not a candidate (inclusive bound).
// Interactions: MinDistAtrLong / MinDistAtrShort; ATR30.
// Fixed or research-tuned: fixed
//
// Input: StopAtrLong / StopAtrShort
// Purpose: the ATR part of the stop (catalogue A2-45).
// Default: 1.0
// Units: multiple of ATR15
// Range: greater than 0; an invalid value logs an Error and the run takes no trades.
// Effect: long stop = min(2-bar low, close - StopAtrLong x ATR15) - buffer; short stop = max(2-bar high, close + StopAtrShort x ATR15) + buffer.
// Interactions: StopBufferTicks; the cost floor; R, the T1 R test and the sizer's qR.
// Fixed or research-tuned: fixed
//
// Input: StopBufferTicksLong / StopBufferTicksShort
// Purpose: the stop beyond the structural / ATR level (catalogue A2-45).
// Default: 1
// Units: ticks
// Range: 0 or more; an invalid value logs an Error and the run takes no trades.
// Effect: moves the stop this many ticks further from the entry.
// Interactions: StopAtrLong / StopAtrShort; the cost floor.
// Fixed or research-tuned: fixed
//
// Input: TargetOffsetTicksLong / TargetOffsetTicksShort
// Purpose: T1 and the runner inside the shelf edges (catalogue A2-45).
// Default: 1
// Units: ticks
// Range: 0 or more; an invalid value logs an Error and the run takes no trades.
// Effect: long T1 = E_n - offset, runner = E_f - offset; short T1 = E_n + offset, runner = E_f + offset.
// Interactions: MinT1RLong / MinT1RShort (T1 distance).
// Fixed or research-tuned: fixed
//
// Input: T1ScalePct
// Purpose: the share of q closed at T1 (catalogue A2-45 "T1 = 60%").
// Default: 0.60
// Units: fraction of the position, 0 to 1 with 1 = 100%
// Range: greater than 0 and at most 1; an invalid value logs an Error and the run takes no trades.
// Effect: GxConfig.T1ScalePct; the rest of q runs to the far edge (a 1-lot q exits at T1).
// Interactions: the sizer's q.
// Fixed or research-tuned: research-tuned (sweep axis {0.50, 0.60})
//
// Input: MinT1RLong / MinT1RShort
// Purpose: skip when T1 is closer than this many R (catalogue A2-45 "Skip if T1 < 1.0R").
// Default: 1.0
// Units: multiple of R (R = planned entry - widened stop)
// Range: 0 or more; an invalid value logs an Error and the run takes no trades.
// Effect: |T1 - entry| < MinT1R x R skips t1-under-r (exactly MinT1R x R is allowed); the shelf is not used.
// Interactions: the stop and the cost floor (R follows the widened stop, I10); TargetOffsetTicks.
// Fixed or research-tuned: fixed
//
// Input: HvnBlockCount
// Purpose: the composite HVN filter (locked proxy for A2-43, section 14 item 4).
// Default: 2
// Units: HVNs of the 5-session composite
// Range: 1 or more; an invalid value logs an Error and the run takes no trades.
// Effect: at least this many composite HVN peaks strictly between the close and E_n skip hvn-between.
// Interactions: the filter does not block with fewer than 5 completed profiles or a composite across a roll splice.
// Fixed or research-tuned: fixed
//
// Input: DecisionStartHHMM
// Purpose: the first decision bar close (catalogue A2-45 "after 10:00").
// Default: 1000 (10:00 ET)
// Units: ET clock HHMM
// Range: a valid HHMM after 0930 and before DecisionEndHHMM; otherwise StartCalc throws ArgumentException.
// Effect: 15-minute bars closing before it are not evaluated; one closing exactly at it is.
// Interactions: DecisionEndHHMM.
// Fixed or research-tuned: fixed
//
// Input: DecisionEndHHMM
// Purpose: the last decision bar close, inclusive (locked, section 14 item 10; not in the catalogue).
// Default: 1430 (14:30 ET)
// Units: ET clock HHMM
// Range: a valid HHMM after DecisionStartHHMM; otherwise StartCalc throws ArgumentException.
// Effect: 15-minute bars closing after it are not evaluated.
// Interactions: DecisionStartHHMM; NoEntryMinutesBeforeFlat (an early close can shut entries first).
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
// Effect: an entry order is not sent when its fill bar (the next bar) would end at or after the cutoff minus N minutes (entry-cutoff skip). The 14:30 ET decision end already precedes it on a normal day.
// Interactions: the flat-by cutoff (GX FlatBy, early-close aware).
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview §7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset.
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1; AdvDataStream 0 or a Data index.
// Effect: sets the entry size through proposeSize(side, entry, structuralStop, widenedStop). ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT, family PS).
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-11-15 (kept for the 2026-12-28 rebuild). No result for this file has been read.
// catalogue-default: judge this file by its catalogue kill (shelf fill curve inside the matched-control CI, or lift over K-FL < 0.05 R, or a non-monotonic width gradient), catalogue section 2.3. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1 percent of winning trades is not a whole number, remove K = max(1, ceil(0.01 times the number of winning trades)). If there are no winning trades, remove none.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: off-MC tests (tests/A245Tests) and tests/SandboxCompile only; native MultiCharts .NET64 compile and smoke run Not yet verified.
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
// journalArm name: A245LE / A245SE.
// logSignal tag: A2-45
// Skip / flatten lines: A2-45 CFG / SHELVES / SIGNAL / ARM / EXIT, and logSkip reasons (section 9).
// How to turn logging on: engines manual section 1.5 (TraceLevel Journal; Info for the CFG, SHELVES and skip lines). Do not paste that section.
//
// ## 22. Notes
// Slot copy: rename the public class, its constructor, and any ArgumentException text that names the class, to _TestNN. Order names stay. If slot copies are compiled together, also rename the internal _A245Rules and the A245* helper classes.
// The pure rules (_A245Rules and the A245* helpers) compile off-MC under A245_OFFMC for tests/A245Tests; the strategy class is behind #if !A245_OFFMC.
// No sandbox file derives from this class.
// IOG is disabled.


using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>A closed 15-minute (or built 30-minute) bar: end time (bar stamp), high, low, close.</summary>
	internal sealed class A245Bar
	{
		public DateTime End;
		public double High, Low, Close;
		public A245Bar(DateTime end, double high, double low, double close) { End = end; High = high; Low = low; Close = close; }
	}

	/// <summary>One completed RTH profile as the shelf builder needs it (newest first in the list): startBar, high, low, the roll test and its single-print runs.</summary>
	internal sealed class A245Profile
	{
		public int StartBar;
		public double High, Low, Vah, Val;
		public bool CrossesRoll;
		public List<double[]> Runs = new List<double[]>();
	}

	/// <summary>A single-print shelf [Lo, Hi] (spec 24 section 4 step 2). Identity across days = profile startBar + lo + hi (I8).</summary>
	internal sealed class A245Shelf
	{
		public int StartBar;
		public double Lo, Hi;
		public int Rows;
		public int Age;            // 0 = the newest completed RTH profile
		public bool Filled;
		public bool CrossesRoll;
		public string Key;
	}

	/// <summary>Spec 24 section 3 (locked, section 14 item 5): A2-45's own RTH VWAP accumulator, sum(p x v) / sum(v), p = (H + L + C) / 3, v = max(1, Volume).</summary>
	internal sealed class A245RthVwap
	{
		private double m_sumV, m_sumPV;
		public int Count { get; private set; }
		public double Vwap { get { return m_sumV > 0 ? m_sumPV / m_sumV : double.NaN; } }
		public void Reset() { m_sumV = 0; m_sumPV = 0; Count = 0; }
		public void Add(double high, double low, double close, double volume)
		{
			double p = (high + low + close) / 3.0, v = Math.Max(1.0, volume);
			m_sumV += v; m_sumPV += p * v; Count++;
		}
	}

	/// <summary>A Data1 bar snapshot (sVWAP, Session.rthHigh / rthLow) stored with the bar time (spec 24 section 3 sample alignment, I5).</summary>
	internal sealed class A245Snap
	{
		public DateTime Time;
		public double Vwap, RthHigh, RthLow;
		public A245Snap(DateTime time, double vwap, double rthHigh, double rthLow) { Time = time; Vwap = vwap; RthHigh = rthHigh; RthLow = rthLow; }
	}

	/// <summary>The day's small ring of Data1 snapshots. Find returns the snapshot whose time equals t (the Data2 close time), else the latest one before it.</summary>
	internal sealed class A245SnapRing
	{
		public const int Capacity = 64;
		private readonly List<A245Snap> m_items = new List<A245Snap>();
		public int Count { get { return m_items.Count; } }
		public void Clear() { m_items.Clear(); }
		public void Add(A245Snap s)
		{
			if (m_items.Count > 0 && s.Time <= m_items[m_items.Count - 1].Time) return;
			m_items.Add(s);
			if (m_items.Count > Capacity) m_items.RemoveAt(0);
		}
		public A245Snap Find(DateTime t)
		{
			for (int i = m_items.Count - 1; i >= 0; i--) if (m_items[i].Time <= t) return m_items[i];
			return null;
		}
	}

	/// <summary>The closed 15-minute Data2 bars seen by HtfClosedBar(2, ...), newest first (bounded, so the ATR loops never read Data2 past MaxBarsBack).</summary>
	internal sealed class A245BarRing
	{
		public const int Capacity = 64;
		private readonly List<A245Bar> m_items = new List<A245Bar>();
		public IList<A245Bar> Items { get { return m_items; } }
		public void Clear() { m_items.Clear(); }
		/// <summary>Adds a closed bar newer than the newest one; returns false (and ignores it) otherwise.</summary>
		public bool Push(A245Bar b)
		{
			if (m_items.Count > 0 && b.End <= m_items[0].End) return false;
			m_items.Insert(0, b);
			if (m_items.Count > Capacity) m_items.RemoveAt(m_items.Count - 1);
			return true;
		}
	}

	/// <summary>The per-shelf used set (locked, section 14 item 6; I8): a shelf is used only when its entry is sent; a key stays while its session is inside the age window.</summary>
	internal sealed class A245UsedSet
	{
		private readonly Dictionary<string, int> m_keys = new Dictionary<string, int>(StringComparer.Ordinal);
		public int Count { get { return m_keys.Count; } }
		public void Clear() { m_keys.Clear(); }
		public bool Contains(string key) { return key != null && m_keys.ContainsKey(key); }
		public void Use(A245Shelf s) { if (s != null && s.Key != null) m_keys[s.Key] = s.StartBar; }
		/// <summary>Drops the keys whose profile startBar is not among the live (age-window) profiles.</summary>
		public void Prune(ICollection<int> liveStartBars)
		{
			var drop = new List<string>();
			foreach (KeyValuePair<string, int> kv in m_keys) if (!liveStartBars.Contains(kv.Value)) drop.Add(kv.Key);
			foreach (string k in drop) m_keys.Remove(k);
		}
	}

	/// <summary>A2-45 rules that do not touch MultiCharts (spec 24 sections 3, 4, 5, 5a, 7). tests/A245Tests compiles this file with A245_OFFMC.</summary>
	internal static class _A245Rules
	{
		/// <summary>ATR15 and ATR30: simple means of the last 14 closed true ranges (section 3).</summary>
		public const int AtrLength = 14;
		/// <summary>The most completed RTH profiles read (ShelfAgeSessions max, the HVN composite and the migration pair).</summary>
		public const int MaxSessions = 5;
		private const double Eps = 1e-9;

		/// <summary>A valid HHMM clock: 0000-2359 with minutes 00-59.</summary>
		public static bool ValidHhmm(int hhmm) { return hhmm >= 0 && hhmm / 100 <= 23 && hhmm % 100 <= 59; }
		public static TimeSpan Clock(int hhmm) { return new TimeSpan(hhmm / 100, hhmm % 100, 0); }
		/// <summary>Section 8.1: null when DecisionStartHHMM / DecisionEndHHMM are valid, else the ArgumentException text.</summary>
		public static string DecisionWindowProblem(int startHhmm, int endHhmm)
		{
			if (!ValidHhmm(startHhmm) || startHhmm <= 930) return "DecisionStartHHMM(" + startHhmm.ToString(CultureInfo.InvariantCulture) + ") must be a valid HHMM after 0930";
			if (!ValidHhmm(endHhmm)) return "DecisionEndHHMM(" + endHhmm.ToString(CultureInfo.InvariantCulture) + ") must be a valid HHMM";
			if (endHhmm <= startHhmm) return "DecisionEndHHMM(" + endHhmm.ToString(CultureInfo.InvariantCulture) + ") must be after DecisionStartHHMM(" + startHhmm.ToString(CultureInfo.InvariantCulture) + ")";
			return null;
		}
		/// <summary>Section 4 step 5: the 15-minute bar's ET close time is in [start, end], both inclusive.</summary>
		public static bool InDecisionWindow(TimeSpan closeEt, int startHhmm, int endHhmm) { return closeEt >= Clock(startHhmm) && closeEt <= Clock(endHhmm); }

		/// <summary>Rows from lo to hi inclusive.</summary>
		public static int Rows(double lo, double hi, double tick) { return tick > 0 ? (int)Math.Round((hi - lo) / tick) + 1 : 0; }
		/// <summary>Shelf identity across days (I8): profile startBar + lo + hi (in ticks).</summary>
		public static string Key(int startBar, double lo, double hi, double tick)
		{
			double t = tick > 0 ? tick : 1;
			return startBar.ToString(CultureInfo.InvariantCulture) + ":" + Math.Round(lo / t).ToString("0", CultureInfo.InvariantCulture) + ":" + Math.Round(hi / t).ToString("0", CultureInfo.InvariantCulture);
		}
		/// <summary>Today's RTH range up to the decision overlaps [lo, hi] (I5, N6: only once both rthHigh and rthLow are set).</summary>
		public static bool FilledToday(double lo, double hi, double rthHigh, double rthLow) { return rthLow > 0 && rthLow <= hi && rthHigh > 0 && rthHigh >= lo; }
		/// <summary>A later completed profile (index below idx; newest first) traded inside [lo, hi].</summary>
		public static bool FilledByLater(double lo, double hi, IList<A245Profile> profs, int idx)
		{
			for (int j = 0; j < idx && j < profs.Count; j++) if (profs[j].Low <= hi && profs[j].High >= lo) return true;
			return false;
		}

		/// <summary>Section 4 step 2: every run of the first ageSessions profiles (extreme tails included, I9), with Filled and CrossesRoll set. A profile across a
		/// roll splice keeps its shelves in the list (for the SHELVES counts) flagged CrossesRoll; they are never candidates.</summary>
		public static List<A245Shelf> BuildShelves(IList<A245Profile> profs, int ageSessions, double tick, double rthHigh, double rthLow)
		{
			var res = new List<A245Shelf>();
			int n = Math.Min(Math.Max(0, ageSessions), profs.Count);
			for (int i = 0; i < n; i++)
			{
				A245Profile p = profs[i];
				foreach (double[] r in p.Runs)
				{
					if (r == null || r.Length < 2) continue;
					double lo = Math.Min(r[0], r[1]), hi = Math.Max(r[0], r[1]);
					res.Add(new A245Shelf { StartBar = p.StartBar, Lo = lo, Hi = hi, Rows = Rows(lo, hi, tick), Age = i, CrossesRoll = p.CrossesRoll,
						Filled = FilledByLater(lo, hi, profs, i) || FilledToday(lo, hi, rthHigh, rthLow), Key = Key(p.StartBar, lo, hi, tick) });
				}
			}
			return res;
		}

		/// <summary>+1 when the shelf is above the close (a long destination), -1 when below (a short one), 0 when the close is inside [lo, hi].</summary>
		public static int Placement(double lo, double hi, double close) { return lo > close ? +1 : hi < close ? -1 : 0; }
		/// <summary>The near edge E_n (closer to the close) and the far edge E_f for the side.</summary>
		public static double Near(int side, double lo, double hi) { return side > 0 ? lo : hi; }
		public static double Far(int side, double lo, double hi) { return side > 0 ? hi : lo; }
		/// <summary>Section 4 step 3: minM x ATR30 &lt;= |E_n - close| &lt;= maxM x ATR30, inclusive; ATR30 NaN or not positive fails.</summary>
		public static bool DistanceOk(double near, double close, double atr30, double minM, double maxM)
		{
			if (double.IsNaN(atr30) || !(atr30 > 0) || double.IsNaN(near) || double.IsNaN(close)) return false;
			double d = Math.Abs(near - close);
			return d >= minM * atr30 - Eps && d <= maxM * atr30 + Eps;
		}

		/// <summary>Section 4 steps 2-4: the side's candidate, the unused, unfilled, not-across-a-roll shelf on that side with rows &gt;= minRows and the distance in band
		/// whose E_n is nearest to the close (ties: the older shelf). Null when none; why is then "inside-shelf" when an unfilled usable shelf holds the close, else "no-shelf".</summary>
		public static A245Shelf Pick(int side, IList<A245Shelf> shelves, double close, double atr30, int minRows, double minM, double maxM, A245UsedSet used, out string why)
		{
			A245Shelf best = null; double bestD = double.MaxValue; bool inside = false;
			foreach (A245Shelf s in shelves)
			{
				if (s.Filled || s.CrossesRoll || (used != null && used.Contains(s.Key))) continue;
				int place = Placement(s.Lo, s.Hi, close);
				if (place == 0) { inside = true; continue; }
				if (place != side || s.Rows < minRows) continue;
				double near = Near(side, s.Lo, s.Hi);
				if (!DistanceOk(near, close, atr30, minM, maxM)) continue;
				double d = Math.Abs(near - close);
				if (best == null || d < bestD - Eps || (Math.Abs(d - bestD) <= Eps && s.Age > best.Age)) { best = s; bestD = d; }
			}
			why = best != null ? null : inside ? "inside-shelf" : "no-shelf";
			return best;
		}

		/// <summary>Section 4 step 6 (a), I7: against for a long when mid0 &lt; mid1 (short: mid0 &gt; mid1); never blocks with fewer than 2 profiles or when the older crosses a roll.</summary>
		public static bool MigrationAgainst(int side, int profileCount, bool olderCrossesRoll, double mid0, double mid1)
		{
			if (profileCount < 2 || olderCrossesRoll || double.IsNaN(mid0) || double.IsNaN(mid1)) return false;
			return side > 0 ? mid0 < mid1 : mid0 > mid1;
		}
		/// <summary>VA midpoint (vah + val) / 2, NaN when the VA is not set.</summary>
		public static double Mid(double vah, double val) { return vah > 0 && val > 0 ? (vah + val) / 2.0 : double.NaN; }
		/// <summary>Section 4 step 6 (b): composite HVN peaks strictly between the close and E_n.</summary>
		public static int HvnBetween(IList<double> peaks, double close, double near)
		{
			double lo = Math.Min(close, near), hi = Math.Max(close, near);
			int n = 0;
			foreach (double p in peaks) if (p > lo && p < hi) n++;
			return n;
		}

		/// <summary>Section 4 step 7 / 5a: long close &gt; prior 15m high and &gt; sVWAP; short close &lt; prior 15m low and &lt; sVWAP (strict; NaN never triggers).</summary>
		public static bool Trigger(int side, double close, double priorHigh, double priorLow, double svwap)
		{
			if (double.IsNaN(close) || double.IsNaN(svwap)) return false;
			return side > 0 ? !double.IsNaN(priorHigh) && close > priorHigh && close > svwap : !double.IsNaN(priorLow) && close < priorLow && close < svwap;
		}

		/// <summary>Section 5: long min(2-bar low, close - stopAtr x ATR15) - buffer ticks; short max(2-bar high, close + stopAtr x ATR15) + buffer ticks.</summary>
		public static double StructuralStop(int side, double extreme2, double close, double stopAtr, double atr15, int bufferTicks, double tick)
		{
			return side > 0 ? Math.Min(extreme2, close - stopAtr * atr15) - Math.Max(0, bufferTicks) * tick
				: Math.Max(extreme2, close + stopAtr * atr15) + Math.Max(0, bufferTicks) * tick;
		}
		/// <summary>Section 5: the stop is at least 1 tick beyond the planned entry (else stop-beyond-entry).</summary>
		public static bool StopValid(int side, double entry, double stop, double tick)
		{
			return !double.IsNaN(entry) && !double.IsNaN(stop) && side * (entry - stop) >= tick - 1e-6 * tick;   // GX spec rev 1.4 §4.14.4 item 4: tick-relative tolerance
		}
		/// <summary>Cost floor: a stop closer than floorDistance to the entry moves out to it; 0 (no cost row) leaves it unchanged.</summary>
		public static double Widen(int side, double entry, double stop, double floorDistance)
		{
			if (floorDistance > 0 && side * (entry - stop) < floorDistance) return entry - side * floorDistance;
			return stop;
		}
		/// <summary>Section 5: T1 / runner = edge -/+ offset ticks (inside the shelf edge).</summary>
		public static double Target(int side, double edge, int offsetTicks, double tick) { return edge - side * Math.Max(0, offsetTicks) * tick; }
		/// <summary>Section 5 (I10): T1 under MinT1R x R, R = |entry - widened stop|; exactly MinT1R x R is allowed; a T1 not beyond the entry is under.</summary>
		public static bool T1UnderR(int side, double entry, double t1, double widenedStop, double minR)
		{
			double reward = side * (t1 - entry), risk = Math.Abs(entry - widenedStop);
			if (!(reward > 0)) return true;
			return reward + Eps < minR * risk;
		}

		/// <summary>One true range: max(high, prevClose) - min(low, prevClose).</summary>
		public static double TrueRange(double high, double low, double prevClose) { return Math.Max(high, prevClose) - Math.Min(low, prevClose); }
		/// <summary>A bar's true range: with the previous bar's close only when that bar ends exactly minutes earlier (I14), else high - low.</summary>
		public static double TrueRange(A245Bar bar, A245Bar prev, int minutes)
		{
			if (prev != null && prev.End == bar.End.AddMinutes(-minutes)) return TrueRange(bar.High, bar.Low, prev.Close);
			return bar.High - bar.Low;
		}
		/// <summary>ATR15 (section 3): mean of the last 14 closed 15-minute true ranges (newest first), NaN with fewer than 15 bars.</summary>
		public static double Atr15(IList<A245Bar> bars15)
		{
			if (bars15 == null || bars15.Count < AtrLength + 1) return double.NaN;
			double sum = 0;
			for (int k = 0; k < AtrLength; k++) sum += TrueRange(bars15[k], bars15[k + 1], 15);
			return sum / AtrLength;
		}
		/// <summary>Section 3 (B2, I14): clock-aligned 30-minute bars, newest first, each from two consecutive closed 15-minute bars ending (HH:15, HH:30) or
		/// (HH:45, HH+1:00); a pair with a missing bar is skipped and the walk continues to older bars.</summary>
		public static List<A245Bar> ThirtyMinuteBars(IList<A245Bar> bars15, int needed)
		{
			var res = new List<A245Bar>();
			if (bars15 == null) return res;
			int k = 0;
			while (k < bars15.Count && res.Count < needed)
			{
				A245Bar b = bars15[k];
				if (b.End.Minute % 30 == 0 && b.End.Second == 0 && k + 1 < bars15.Count && bars15[k + 1].End == b.End.AddMinutes(-15))
				{
					A245Bar a = bars15[k + 1];
					res.Add(new A245Bar(b.End, Math.Max(a.High, b.High), Math.Min(a.Low, b.Low), b.Close));
					k += 2;
				}
				else k++;
			}
			return res;
		}
		/// <summary>ATR30 (section 3): mean of the last 14 true ranges of the clock-aligned 30-minute bars, NaN until 15 of them exist.</summary>
		public static double Atr30(IList<A245Bar> bars15)
		{
			List<A245Bar> t = ThirtyMinuteBars(bars15, AtrLength + 1);
			if (t.Count < AtrLength + 1) return double.NaN;
			double sum = 0;
			for (int k = 0; k < AtrLength; k++) sum += TrueRange(t[k], t[k + 1], 30);
			return sum / AtrLength;
		}

		/// <summary>The invalid-input list of StartCalc (an Error line and no trades when not empty). Pairs are (long, short).</summary>
		public static List<string> InputProblems(int age, int rowsL, int rowsS, double minDL, double minDS, double maxDL, double maxDS, double stopL, double stopS,
			int bufL, int bufS, int offL, int offS, double t1Pct, double minRL, double minRS, int hvnBlock, int newsExitMinutes)
		{
			var bad = new List<string>();
			if (age < 1 || age > MaxSessions) bad.Add("ShelfAgeSessions(" + age.ToString(CultureInfo.InvariantCulture) + ") must be 1..5");
			if (rowsL < 2 || rowsL > 40 || rowsS < 2 || rowsS > 40) bad.Add("ShelfMinRowsLong / ShelfMinRowsShort must be 2..40");
			if (!(minDL >= 0) || !(minDS >= 0)) bad.Add("MinDistAtrLong / MinDistAtrShort must be >= 0");
			if (!(maxDL > minDL) || !(maxDS > minDS)) bad.Add("MaxDistAtrLong / MaxDistAtrShort must be > MinDistAtrLong / MinDistAtrShort");
			if (!(stopL > 0) || !(stopS > 0)) bad.Add("StopAtrLong / StopAtrShort must be > 0");
			if (bufL < 0 || bufS < 0) bad.Add("StopBufferTicksLong / StopBufferTicksShort must be >= 0");
			if (offL < 0 || offS < 0) bad.Add("TargetOffsetTicksLong / TargetOffsetTicksShort must be >= 0");
			if (!(t1Pct > 0 && t1Pct <= 1)) bad.Add("T1ScalePct(" + Num(t1Pct) + ") must be in (0, 1]");
			if (!(minRL >= 0) || !(minRS >= 0)) bad.Add("MinT1RLong / MinT1RShort must be >= 0");
			if (hvnBlock < 1) bad.Add("HvnBlockCount must be >= 1");
			if (newsExitMinutes < 0 || newsExitMinutes > 120) bad.Add("NewsExitMinutes(" + newsExitMinutes.ToString(CultureInfo.InvariantCulture) + ") must be 0..120");
			return bad;
		}

		public static string Num(double v) { return double.IsNaN(v) ? "NaN" : v.ToString("0.####", CultureInfo.InvariantCulture); }
	}
}

#if !A245_OFFMC
namespace PowerLanguage.Strategy
{
	using PowerLanguage.Function;

	[IOGMode(IOGMode.Disabled)]
	public class _A2_45_SinglePrintShelf : _VolumeProfileFuturesBase
	{
		// Spec 24 section 8.1: typed nested enums.
		public enum ESide { Both, LongOnly, ShortOnly }                 // default Both
		public enum EA245VwapAnchor { RthLocal, ChartSession }          // default RthLocal (locked)

		private const string ID = "A2-45";
		private const string RulesVersion = "spec24-rev1.2";

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		[Input] public ESide Side { get; set; }
		[Input] public EA245VwapAnchor VwapAnchor { get; set; }
		[Input] public int ShelfAgeSessions { get; set; }
		[Input] public int ShelfMinRowsLong { get; set; }
		[Input] public int ShelfMinRowsShort { get; set; }
		[Input] public double MinDistAtrLong { get; set; }
		[Input] public double MinDistAtrShort { get; set; }
		[Input] public double MaxDistAtrLong { get; set; }
		[Input] public double MaxDistAtrShort { get; set; }
		[Input] public double StopAtrLong { get; set; }
		[Input] public double StopAtrShort { get; set; }
		[Input] public int StopBufferTicksLong { get; set; }
		[Input] public int StopBufferTicksShort { get; set; }
		[Input] public int TargetOffsetTicksLong { get; set; }
		[Input] public int TargetOffsetTicksShort { get; set; }
		[Input] public double T1ScalePct { get; set; }
		[Input] public double MinT1RLong { get; set; }
		[Input] public double MinT1RShort { get; set; }
		[Input] public int HvnBlockCount { get; set; }
		[Input] public int DecisionStartHHMM { get; set; }
		[Input] public int DecisionEndHHMM { get; set; }
		[Input] public int NewsExitMinutes { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		public _A2_45_SinglePrintShelf(object _ctx) : base(_ctx)
		{
			NoEntryMinutesBeforeFlat = 25;
			Side = ESide.Both; VwapAnchor = EA245VwapAnchor.RthLocal;
			ShelfAgeSessions = 5;
			ShelfMinRowsLong = 4; ShelfMinRowsShort = 4;
			MinDistAtrLong = 0.5; MinDistAtrShort = 0.5;
			MaxDistAtrLong = 2.5; MaxDistAtrShort = 2.5;
			StopAtrLong = 1.0; StopAtrShort = 1.0;
			StopBufferTicksLong = 1; StopBufferTicksShort = 1;
			TargetOffsetTicksLong = 1; TargetOffsetTicksShort = 1;
			T1ScalePct = 0.60;
			MinT1RLong = 1.0; MinT1RShort = 1.0;
			HvnBlockCount = 2;
			DecisionStartHHMM = 1000; DecisionEndHHMM = 1430;
			NewsExitMinutes = 0;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
		}

		protected override string PortfolioFamily { get { return "PS"; } }

		private IOrderMarket m_le, m_se;

		// Run state (reset in StartCalc: MultiCharts reuses the instance).
		private bool m_invalid, m_cfgLogged, m_floorResolved;
		private int m_floorTicks;
		private DateTime m_day = DateTime.MinValue;
		private readonly A245RthVwap m_vwap = new A245RthVwap();
		private readonly A245SnapRing m_snaps = new A245SnapRing();
		private readonly A245BarRing m_bars = new A245BarRing();
		private readonly A245UsedSet m_used = new A245UsedSet();
		private DateTime m_last15 = DateTime.MinValue;
		private double m_h15, m_l15, m_c15, m_ph15, m_pl15;

		// Once-per-day log latches (SHELVES line, the migration / HVN not-blocking Verbose notes).
		private bool m_shelvesLogged, m_migNoted, m_hvnNoted;

		// A market entry was sent on the previous bar (the unfilled check drops the GX arm).
		private bool m_sent;

		// Trade state.
		private bool m_inTrade;
		private int m_side, m_tradeQty;
		private double m_fill, m_mfe, m_mae, m_netAtEntry, m_oneR;

		protected override void Create()
		{
			base.Create();
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   // shelves come from completed Own RTH profiles (migrationProfiles)
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			GxOrderPrefix = "A245"; createGxOrders();
			EventConfig.enabled = true; EventConfig.allowPartialCoverage = true; EventConfig.blackoutTier = EEventTier.T1; EventConfig.blackoutPreMin = 2; EventConfig.blackoutPostMin = 10; EventConfig.blackoutFlatten = false;   // Prog 7.6
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A245LE", EOrderAction.Buy));
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "A245SE", EOrderAction.SellShort));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			string window = _A245Rules.DecisionWindowProblem(DecisionStartHHMM, DecisionEndHHMM);
			if (window != null) throw new ArgumentException("_A2_45_SinglePrintShelf: " + window);   // spec 24 section 8.1
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			HtfStreams = new[] { 2 };
			if (VwapAnchor == EA245VwapAnchor.ChartSession) { Vwap1Type = EVwapType.Session; Vwap1DataStream = 1; }   // the comparison cell only (section 3)
			DevelopingSource = EDevelopingSource.Own; OwnProfileWindow = EOwnProfileWindow.Rth;   /* Analyst MC17 (A2-13): DevelopingSource is an [Input]; the chart's saved value replaces the Create() value, so re-apply it */ DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			resetRun();
			ensureFloor();   // Ettienne 2026-12-20: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			List<string> bad = _A245Rules.InputProblems(ShelfAgeSessions, ShelfMinRowsLong, ShelfMinRowsShort, MinDistAtrLong, MinDistAtrShort, MaxDistAtrLong, MaxDistAtrShort, StopAtrLong, StopAtrShort,
				StopBufferTicksLong, StopBufferTicksShort, TargetOffsetTicksLong, TargetOffsetTicksShort, T1ScalePct, MinT1RLong, MinT1RShort, HvnBlockCount, NewsExitMinutes);
			if (!Enum.IsDefined(typeof(ESide), Side)) bad.Add("Side is not a defined ESide");
			if (!Enum.IsDefined(typeof(EA245VwapAnchor), VwapAnchor)) bad.Add("VwapAnchor is not a defined EA245VwapAnchor");
			if (bad.Count > 0)
			{
				m_invalid = true;
				trace(ETraceLevel.Error, ID + " Error: invalid inputs, no trades this run: " + string.Join("; ", bad.ToArray()));
			}
		}

		private void resetRun()
		{
			m_invalid = false; m_cfgLogged = false; m_floorTicks = 0; m_floorResolved = false;
			m_day = DateTime.MinValue; m_vwap.Reset(); m_snaps.Clear(); m_bars.Clear(); m_used.Clear();
			m_last15 = DateTime.MinValue; m_h15 = m_l15 = m_c15 = m_ph15 = m_pl15 = double.NaN;
			m_shelvesLogged = m_migNoted = m_hvnNoted = false;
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
			if (day != m_day) newDay(day);
			accumulate();   // intra-bar order (1): the RTH VWAP accumulator and the sVWAP / RTH-range snapshot, in or out of a position
			int pos = StrategyInfo.MarketPosition;
			if (pos != 0 && !m_inTrade) onFill(pos);
			if (pos != 0) track();
			GxMinutesToNews = minutesToNews();   // intra-bar order (2)
			exitBar();
			if (pos != 0) afterExitBar();
			else
			{
				if (m_inTrade) onFlat();
				// A market entry sent on the previous bar and still flat: filled and stopped on its fill bar (GX already dropped the arm), or not
				// filled at all (e.g. the Portfolio Trader MM refused it). An unfilled entry must not leave GX armed while flat.
				if (m_sent) { m_sent = false; if (GxArmed) { exitDisarm(); logSkip("unfilled", "the market entry sent on the previous bar did not fill: GX arm dropped (the shelf stays used)"); } }
			}
			if (!IsExist(2)) { logMissingData("Data2"); return; }   // intra-bar order (3): before any HtfClosedBar(2, ...) call
			bool fresh = newSignalBar();   // intra-bar order (4): one new-bar flag
			if (pos != 0 || m_invalid || !fresh) return;
			decide(day);   // intra-bar order (5)
		}

		/// <summary>Section 4 step 1: the day reset (sVWAP accumulator, snapshots, the once-per-day log latches).</summary>
		private void newDay(DateTime day)
		{
			m_day = day;
			m_vwap.Reset(); m_snaps.Clear();
			m_shelvesLogged = m_migNoted = m_hvnNoted = false;
			if (GxArmed && StrategyInfo.MarketPosition == 0) exitDisarm();
			m_sent = false;
		}

		/// <summary>Section 3 F-VWAP / section 4 intra-bar order (1): RTH value bars (ET close in (09:30, RTH value end], early-close aware, never IsRth()) feed the
		/// accumulator; every closed Data1 bar stores its sVWAP and Session.rthHigh / rthLow with its time.</summary>
		private void accumulate()
		{
			DateTime etClose = ToEastern(Bars.Time[0]);
			if (IsRthValueBarEt(etClose)) m_vwap.Add(Bars.High[0], Bars.Low[0], Bars.Close[0], Bars.VolumeValue);
			SessionStats s = Session;
			m_snaps.Add(new A245Snap(Bars.Time[0], m_vwap.Vwap, s != null ? s.rthHigh : 0, s != null ? s.rthLow : 0));
		}

		// ---- the signal stream ----

		/// <summary>True once per new closed 15-minute Data2 bar; caches it and the prior closed bar, and feeds the closed-bar ring the ATR loops read (M-MTF closed-bar rule).</summary>
		private bool newSignalBar()
		{
			if (BarsOfData(2).CurrentBar < 3) return false;
			DateTime t0, t1; double o0, h0, l0, c0, v0, o1, h1, l1, c1, v1;
			HtfClosedBar(2, 0, out t0, out o0, out h0, out l0, out c0, out v0);
			if (t0 == m_last15) return false;
			HtfClosedBar(2, 1, out t1, out o1, out h1, out l1, out c1, out v1);
			m_bars.Push(new A245Bar(t1, h1, l1, c1));   // ignored unless newer than the ring (a bar the detection skipped)
			m_bars.Push(new A245Bar(t0, h0, l0, c0));
			m_last15 = t0; m_h15 = h0; m_l15 = l0; m_c15 = c0; m_ph15 = h1; m_pl15 = l1;
			return true;
		}

		private bool rollDay(DateTime day) { return IsRollWindow(day) || rollOn(1); }   // spec 24 section 4 step 9 / section 7

		/// <summary>The entry gates of spec 24 section 4 step 9 (roll window, EventBlackout, news window, cut-off): null when open, else the skip key.</summary>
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
			if (key == "news") return "minutesTo(" + _A245Rules.Num(minutesToNews()) + ") NewsExitMinutes(" + NewsExitMinutes + ")";
			return "bar " + et.ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " ET at or after the entry cut-off (NoEntryMinutesBeforeFlat " + NoEntryMinutesBeforeFlat + ")";
		}

		// ---- shelves (spec 24 sections 3, 4 step 2) ----

		/// <summary>The last MaxSessions completed Own RTH profiles, newest first (partial sessions removed by the futures base).</summary>
		private List<VpExtra> readProfiles()
		{
			try { List<VpExtra> p = migrationProfiles(1, _A245Rules.MaxSessions); return p ?? new List<VpExtra>(); }
			catch (Exception) { return new List<VpExtra>(); }
		}

		/// <summary>Builder input: each profile's high / low / VA, the roll test through profileCrossesRoll(e) (B1: migrationProfiles never sets e.crossesRoll), and its
		/// single-print runs at the smaller side minimum (I1) for the age window.</summary>
		private List<A245Profile> toProfiles(List<VpExtra> profs)
		{
			var res = new List<A245Profile>();
			int minRows = Math.Min(ShelfMinRowsLong, ShelfMinRowsShort);
			for (int i = 0; i < profs.Count; i++)
			{
				VpExtra e = profs[i];
				var p = new A245Profile { StartBar = e.startBar, High = e.high, Low = e.low, Vah = e.vah, Val = e.val, CrossesRoll = profileCrossesRoll(e) };
				if (i < ShelfAgeSessions && !p.CrossesRoll)
				{
					try { p.Runs = SinglePrints(e, minRows) ?? new List<double[]>(); } catch (Exception) { p.Runs = new List<double[]>(); }
				}
				res.Add(p);
			}
			return res;
		}

		// ---- the decision (spec 24 sections 4, 5, 5a) ----

		private void decide(DateTime day)
		{
			DateTime et15 = ToEastern(m_last15);
			if (!IsRthValueBarEt(et15) || !_A245Rules.InDecisionWindow(et15.TimeOfDay, DecisionStartHHMM, DecisionEndHHMM)) return;   // section 4 step 5 (RTH 15m closes, 10:00-14:30 ET)
			double c = m_c15, tick = tickSize();
			A245Snap snap = m_snaps.Find(m_last15);   // the Data1 bar whose time equals the Data2 close time (section 3 sample alignment, I5)
			double rthHigh = snap != null ? snap.RthHigh : 0, rthLow = snap != null ? snap.RthLow : 0;
			double svw = VwapAnchor == EA245VwapAnchor.ChartSession ? chartVwap() : (snap != null ? snap.Vwap : double.NaN);
			double atr15 = _A245Rules.Atr15(m_bars.Items), atr30 = _A245Rules.Atr30(m_bars.Items);

			List<VpExtra> raw = readProfiles();
			List<A245Profile> profs = toProfiles(raw);
			var live = new HashSet<int>();
			for (int i = 0; i < profs.Count && i < ShelfAgeSessions; i++) live.Add(profs[i].StartBar);
			m_used.Prune(live);   // used shelves stay only while their session is inside the age window
			List<A245Shelf> shelves = _A245Rules.BuildShelves(profs, ShelfAgeSessions, tick, rthHigh, rthLow);
			logShelves(day, shelves);

			string time = et15.ToString("HH:mm", CultureInfo.InvariantCulture);
			if (profs.Count == 0) { logSkip("warmup", "no completed RTH profile yet (no shelf today)"); return; }
			if (double.IsNaN(atr15) || double.IsNaN(atr30)) { logSkip("warmup", "ATR15(" + _A245Rules.Num(atr15) + ") / ATR30(" + _A245Rules.Num(atr30) + ") need 15 closed 15-minute bars / 15 clock-aligned 30-minute bars"); return; }
			if (double.IsNaN(svw)) { logSkip("warmup", "sVWAP(" + VwapAnchor + ") not known at " + time + " ET"); return; }

			string whyL, whyS;
			A245Shelf sl = _A245Rules.Pick(+1, shelves, c, atr30, ShelfMinRowsLong, MinDistAtrLong, MaxDistAtrLong, m_used, out whyL);
			A245Shelf ss = _A245Rules.Pick(-1, shelves, c, atr30, ShelfMinRowsShort, MinDistAtrShort, MaxDistAtrShort, m_used, out whyS);
			if (sl == null && ss == null)
			{
				string k = whyL == "inside-shelf" || whyS == "inside-shelf" ? "inside-shelf" : "no-shelf";
				logSkip(k, "close(" + _A245Rules.Num(c) + ") at " + time + " ET: shelves(" + shelves.Count + ") atr30(" + _A245Rules.Num(atr30) + ") band(" + _A245Rules.Num(MinDistAtrLong) + "-" + _A245Rules.Num(MaxDistAtrLong) + " x ATR30)");
				return;
			}
			int side = sl != null && _A245Rules.Trigger(+1, c, m_ph15, m_pl15, svw) ? +1 : ss != null && _A245Rules.Trigger(-1, c, m_ph15, m_pl15, svw) ? -1 : 0;
			if (side == 0)
			{
				logSkip("no-trigger", "close(" + _A245Rules.Num(c) + ") prior15(" + _A245Rules.Num(m_ph15) + "/" + _A245Rules.Num(m_pl15) + ") sVWAP(" + _A245Rules.Num(svw) + ") at " + time + " ET: shelf above(" + (sl != null) + ") below(" + (ss != null) + ")");
				return;
			}
			A245Shelf shelf = side > 0 ? sl : ss;
			double near = _A245Rules.Near(side, shelf.Lo, shelf.Hi), far = _A245Rules.Far(side, shelf.Lo, shelf.Hi);

			// Section 4 step 6: the filters skip this decision bar only.
			double mid0 = profs.Count > 0 ? _A245Rules.Mid(profs[0].Vah, profs[0].Val) : double.NaN, mid1 = profs.Count > 1 ? _A245Rules.Mid(profs[1].Vah, profs[1].Val) : double.NaN;
			bool olderRoll = profs.Count > 1 && profs[1].CrossesRoll;
			if ((profs.Count < 2 || olderRoll) && !m_migNoted) { m_migNoted = true; logSkip(ETraceLevel.Verbose, "migration-undefined", "profiles(" + profs.Count + ") olderCrossesRoll(" + olderRoll + "): the migration filter does not block today (I7)"); }
			if (_A245Rules.MigrationAgainst(side, profs.Count, olderRoll, mid0, mid1)) { logSkip("migration-against", "side(" + side + ") mid0(" + _A245Rules.Num(mid0) + ") mid1(" + _A245Rules.Num(mid1) + ") at " + time + " ET"); return; }
			int hvns = hvnCount(raw.Count, c, near);
			if (hvns >= HvnBlockCount) { logSkip("hvn-between", "side(" + side + ") composite HVNs(" + hvns + ") >= HvnBlockCount(" + HvnBlockCount + ") between close(" + _A245Rules.Num(c) + ") and near(" + _A245Rules.Num(near) + ")"); return; }

			// Section 5: stop, T1, runner (planned entry = the 15-minute decision close).
			double ext2 = side > 0 ? Math.Min(m_l15, m_pl15) : Math.Max(m_h15, m_ph15);
			double otick = orderTick();   // rev 1.4 §4.14.2 item 1: order prices use MinMove / PriceScale (the shelves above stay on the profile tick)
			double structural = roundPx(EPriceRole.Stop, side > 0, _A245Rules.StructuralStop(side, ext2, c, side > 0 ? StopAtrLong : StopAtrShort, atr15, side > 0 ? StopBufferTicksLong : StopBufferTicksShort, otick));   // GX spec rev 1.4 §4.14.4 step 2: the structural stop away from the entry
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, side > 0, _A245Rules.Widen(side, c, structural, m_floorTicks * otick));   // GX spec rev 1.4 §4.14.4 step 3: the widened stop re-rounded
			int off = side > 0 ? TargetOffsetTicksLong : TargetOffsetTicksShort;
			double t1 = roundPx(EPriceRole.Target, side > 0, _A245Rules.Target(side, near, off, otick)), runner = roundPx(EPriceRole.Target, side > 0, _A245Rules.Target(side, far, off, otick));   // GX spec rev 1.4 §4.14.4 step 5: both targets away from the entry
			var ctx = new Dictionary<string, string> { { "shelfLo", _A245Rules.Num(shelf.Lo) }, { "shelfHi", _A245Rules.Num(shelf.Hi) }, { "near", _A245Rules.Num(near) }, { "far", _A245Rules.Num(far) },
				{ "age", shelf.Age.ToString(CultureInfo.InvariantCulture) }, { "rows", shelf.Rows.ToString(CultureInfo.InvariantCulture) }, { "svwap", _A245Rules.Num(svw) }, { "atr15", _A245Rules.Num(atr15) }, { "atr30", _A245Rules.Num(atr30) },
				{ "t1", _A245Rules.Num(t1) }, { "runner", _A245Rules.Num(runner) }, { "close15", time } };
			if (journalOn()) trace(ETraceLevel.Journal, ID + " SIGNAL side(" + side + ") time(" + time + ") close(" + _A245Rules.Num(c) + ") shelfLo(" + _A245Rules.Num(shelf.Lo) + ") shelfHi(" + _A245Rules.Num(shelf.Hi) + ") near(" + _A245Rules.Num(near) + ") far(" + _A245Rules.Num(far)
				+ ") age(" + shelf.Age + ") svwap(" + _A245Rules.Num(svw) + ") atr15(" + _A245Rules.Num(atr15) + ") atr30(" + _A245Rules.Num(atr30) + ") stop(" + _A245Rules.Num(widened) + ") t1(" + _A245Rules.Num(t1) + ") runner(" + _A245Rules.Num(runner) + ")");

			// Section 4 steps 9-10: gates; a skipped signal does not use the shelf.
			if (Side == ESide.LongOnly && side < 0 || Side == ESide.ShortOnly && side > 0) { logSkip("side-off", "Side(" + Side + ") blocks side(" + side + "): the shelf is not used"); signal(side, c, widened, ctx, false); return; }
			string g = gateKey(day);
			if (g != null) { logSkip(g, "side(" + side + ") " + gateDetail(g, day) + ": the shelf is not used"); signal(side, c, widened, ctx, false); return; }
			double bpvS = 0; try { bpvS = Bars.Info.BigPointValue; } catch (Exception) { }   // GX spec rev 1.4 §4.14.4 step 4: StopOk on the rounded structural and the rounded widened stop before proposeSize; bpvS is for risk$/ct on the skip line
			if (!_A245Rules.StopValid(side, c, structural, otick) || !_A245Rules.StopValid(side, c, widened, otick)) { logSkip("stop-beyond-entry", "side(" + side + ") entry(" + _A245Rules.Num(c) + ") stop(" + _A245Rules.Num(structural) + ") widenedStop(" + _A245Rules.Num(widened) + ") is not at least 1 tick beyond the entry" + ((!(double.IsNaN(widened) || double.IsInfinity(widened)) && side * (c - widened) > 0) ? " risk$/ct(" + _A245Rules.Num(Math.Abs(c - widened) * bpvS) + ")" : (!(double.IsNaN(structural) || double.IsInfinity(structural)) && side * (c - structural) > 0) ? " risk$/ct(" + _A245Rules.Num(Math.Abs(c - structural) * bpvS) + ")" : (double.IsNaN(widened) || double.IsInfinity(widened)) && (double.IsNaN(structural) || double.IsInfinity(structural)) ? " risk$/ct(n/a: no stop)" : " risk$/ct(n/a: stop on the wrong side of the entry)")); signal(side, c, widened, ctx, false); return; }
			double minR = side > 0 ? MinT1RLong : MinT1RShort;
			if (_A245Rules.T1UnderR(side, c, t1, widened, minR)) { logSkip("t1-under-r", "side(" + side + ") T1(" + _A245Rules.Num(t1) + ") reward(" + _A245Rules.Num(side * (t1 - c)) + ") < MinT1R(" + _A245Rules.Num(minR) + ") x R(" + _A245Rules.Num(Math.Abs(c - widened)) + "): the shelf is not used"); signal(side, c, widened, ctx, false); return; }
			marketEntry(side, c, structural, widened, t1, runner, shelf, ctx);
		}

		/// <summary>Section 4 step 6 (b): composite HVN peaks strictly between the close and E_n; 0 (no block, noted once per day) without 5 profiles or across a roll.</summary>
		private int hvnCount(int profiles, double close, double near)
		{
			VpExtra comp = null;
			if (profiles >= _A245Rules.MaxSessions) { try { comp = Composite(1, _A245Rules.MaxSessions); } catch (Exception) { comp = null; } }
			if (comp == null || comp.crossesRoll)
			{
				if (!m_hvnNoted) { m_hvnNoted = true; logSkip(ETraceLevel.Verbose, "hvn-undefined", "profiles(" + profiles + ") composite(" + (comp != null ? "crossesRoll" : "none") + "): the HVN filter does not block today"); }
				return 0;
			}
			var peaks = new List<double>();
			foreach (Node n in comp.hvns) peaks.Add(n.peak);
			return _A245Rules.HvnBetween(peaks, close, near);
		}

		/// <summary>Section 4 step 8: market next bar, exitPlan in the same CalcBar with the decision close as the planned entry; the shelf is used once the entry is sent.</summary>
		private void marketEntry(int side, double entry, double structural, double widened, double t1, double runner, A245Shelf shelf, Dictionary<string, string> ctx)
		{
			int q = proposeSize(side, entry, structural, widened);
			if (q < 1) { sizeZero(side, entry, widened); signal(side, entry, widened, ctx, false); return; }
			configureGx(Math.Abs(t1 - entry), Math.Abs(runner - entry));
			ExitMarket mkt = market(structural);
			string name = side > 0 ? "A245LE" : "A245SE";
			double gxStop = exitPlan(side > 0, entry, structural, q, mkt, name);
			if (double.IsNaN(gxStop)) { logSkip("plan-rejected", "side(" + side + ") GX exitPlan rejected the plan: the shelf is not used"); return; }
			if (side > 0) (entryOpen() ? m_le : null)?.Send(q);
			else (entryOpen() ? m_se : null)?.Send(q);
			m_sent = true;
			m_used.Use(shelf);   // locked, section 14 item 6: only a sent entry uses the shelf
			armed(name, side, entry, structural, gxStop, t1, runner, q, ctx);
		}

		// ---- GX (spec 24 section 5) ----

		private void configureGx(double t1Points, double runnerPoints)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = ETargetMode.ScaleOutThenRunner;
			GxConfig.T1Mode = ET1Mode.Trigger;
			GxConfig.T1Unit = ETriggerUnit.Points; GxConfig.T1Value = t1Points;
			GxConfig.T1ScalePct = T1ScalePct;
			GxConfig.FinalTargetUnit = ETriggerUnit.Points; GxConfig.FinalTargetValue = runnerPoints;
			GxConfig.SingleLotMode = ESingleLotMode.ExitAtT1;
			GxConfig.BreakEven = EBreakEven.AfterT1; GxConfig.BreakEvenOffsetTicks = 0;   // stop to entry after T1
			GxConfig.TrailMode = ETrailMode.None;
			GxConfig.SessionExit = ESessionExit.FlatBy;
			GxConfig.FlatByHHMM = -1;   // the default flat-by (GX resolves -1 from the regular session: 15:55 ET, early-close aware); no overnight hold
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
			mkt.EntryStop = structural; mkt.SignalLow = m_l15; mkt.SignalHigh = m_h15;   // the 15-minute decision bar
			mkt.BarKind = EGxBarKind.Minute; mkt.BarMinutes = barMinutes(1);   // Data1 minutes: GX steps on every closed Data1 bar (flat-by cutoff, news window)
			return mkt;
		}

		private double chartVwap()
		{
			double v = double.NaN;
			try { v = CurrentVwap1; } catch (Exception) { }
			return v > 0 ? v : double.NaN;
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
			if (p.Qty > m_tradeQty) m_tradeQty = p.Qty;
		}

		private void onFlat()
		{
			string r = GxLastCloseReason ?? "";
			if (string.IsNullOrEmpty(r)) r = Environment.ApplicationCode == EApplicationCode.Portfolio ? "MM" : "UNKNOWN";
			double pnl = NetProfit - m_netAtEntry;
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			double rDollars = m_oneR * bpv * Math.Max(1, m_tradeQty);
			if (journalOn())
				trace(ETraceLevel.Journal, ID + " EXIT side(" + m_side + ") reason(" + r + ") px(" + _A245Rules.Num(lastExitPrice()) + ") R(" + (rDollars > 0 ? (pnl / rDollars).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") mfe(" + (m_oneR > 0 ? (m_mfe / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN") + ") mae(" + (m_oneR > 0 ? (m_mae / m_oneR).ToString("0.00", CultureInfo.InvariantCulture) : "NaN")
					+ ") plannedR$(" + _A245Rules.Num(rDollars) + ") pnl$(" + _A245Rules.Num(pnl) + ")");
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

		private void armed(string name, int side, double entry, double structural, double widened, double t1, double runner, int q, Dictionary<string, string> ctx)
		{
			signal(side, entry, widened, ctx, true);
			if (!journalOn()) return;
			journalArm(name, entry, widened, t1, ctx);
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			trace(ETraceLevel.Journal, ID + " ARM " + name + " side(" + side + ") entry(" + _A245Rules.Num(entry) + ") stop(" + _A245Rules.Num(structural) + ") widenedStop(" + _A245Rules.Num(widened) + ") t1(" + _A245Rules.Num(t1) + " x " + _A245Rules.Num(T1ScalePct)
				+ ") runner(" + _A245Rules.Num(runner) + ") qty(" + q + ") R$(" + _A245Rules.Num(q * Math.Abs(entry - widened) * bpv) + ") floorTicks(" + m_floorTicks + ") usedShelves(" + m_used.Count + ")");
		}

		private void sizeZero(int side, double entry, double widened)
		{
			double bpv = 0; try { bpv = Bars.Info.BigPointValue; } catch (Exception) { }
			logSkip("size-0", "side(" + side + ") entry(" + _A245Rules.Num(entry) + ") widenedStop(" + _A245Rules.Num(widened) + ") risk$/ct(" + _A245Rules.Num(Math.Abs(entry - widened) * bpv) + ") (see the SIZE line for the binding cap): the shelf is not used");
		}

		private void signal(int side, double price, double stop, Dictionary<string, string> ctx, bool taken)
		{
			logSignal(ID, side, price, double.IsNaN(stop) ? price : stop, ctx, taken);
		}

		/// <summary>Once per trading day, on the first decision bar: the SHELVES line (count, filled, across a roll, used).</summary>
		private void logShelves(DateTime day, List<A245Shelf> shelves)
		{
			if (m_shelvesLogged) return;
			m_shelvesLogged = true;
			if (!traceOn(ETraceLevel.Info)) return;
			int filled = 0, roll = 0, used = 0;
			foreach (A245Shelf s in shelves) { if (s.Filled) filled++; if (s.CrossesRoll) roll++; if (m_used.Contains(s.Key)) used++; }
			trace(ETraceLevel.Info, ID + " SHELVES day(" + day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ") count(" + shelves.Count + ") filled(" + filled + ") crossesRoll(" + roll + ") used(" + used + ") ageSessions(" + ShelfAgeSessions + ")");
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
			trace(ETraceLevel.Info, ID + " CFG v(" + RulesVersion + ")" + tickCfgFields() + " side(" + Side + ") vwapAnchor(" + VwapAnchor + ") shelfAgeSessions(" + ShelfAgeSessions + ") shelfMinRows(" + ShelfMinRowsLong + "/" + ShelfMinRowsShort
				+ ") distAtr30(" + _A245Rules.Num(MinDistAtrLong) + "-" + _A245Rules.Num(MaxDistAtrLong) + "/" + _A245Rules.Num(MinDistAtrShort) + "-" + _A245Rules.Num(MaxDistAtrShort) + ") stopAtr15(" + _A245Rules.Num(StopAtrLong) + "/" + _A245Rules.Num(StopAtrShort)
				+ ") stopBufTicks(" + StopBufferTicksLong + "/" + StopBufferTicksShort + ") targetOffTicks(" + TargetOffsetTicksLong + "/" + TargetOffsetTicksShort + ") t1ScalePct(" + _A245Rules.Num(T1ScalePct) + ") minT1R(" + _A245Rules.Num(MinT1RLong) + "/" + _A245Rules.Num(MinT1RShort)
				+ ") hvnBlock(" + HvnBlockCount + ") floorTicks(" + m_floorTicks + ") roll(" + RollDetection + ") window(" + DecisionStartHHMM.ToString("0000", CultureInfo.InvariantCulture) + "-" + DecisionEndHHMM.ToString("0000", CultureInfo.InvariantCulture)
				+ " ET on the 15m close, inclusive) session(flat-by 15:55 ET, cut-off " + NoEntryMinutesBeforeFlat + " min) newsExitMin(" + (NewsExitMinutes > 0 ? NewsExitMinutes.ToString(CultureInfo.InvariantCulture) : "off") + ") sizing(" + SizingMode + " risk " + _A245Rules.Num(RiskPct) + ") family(" + PortfolioFamily + ")");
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
