using System;
using System.Collections.Generic;
using System.Globalization;
using PowerLanguage.Function;

namespace PowerLanguage.Strategy
{
	// Research strategy header (sandbox/ResearchStrategyHeader.template.txt; standard docs/research-strategy-header.md).
	//
	// ## 1. Identity
	// Catalogue ID: none (owner variant of OF-05)
	// ID mapping: not applicable, root owner study (D-10 spec §2.1)
	// Name: Delta divergence reversal, long
	// Header version: 1
	// Rules version: D-10 spec rev 1.7 §12 (specs/d10-orderflow-strategies-spec.md §12, rev 1.8 text; decisions §10 D1-D13 and §12.10 P-1..P-11, Ettienne 2026-12-15)
	// Study class: _DeltaDivRevFuturesLELX
	// File: _DeltaDivRevFuturesLELX.Strategy.CS
	// Stage: root
	// Owner approval: rules accepted 2026-12-08 (D-10 §10) and 2026-12-15 (§12.10 P-1..P-11); results Not yet verified
	// Implementation: D10-4; this file trades
	// Long only: Buy entries only; the only exits are GX's long-side sell exits. It never sells short and never reverses (the short side is _DeltaDivRevFuturesSESX).
	//
	// ## 2. Provenance
	// Source: Volume Profile Book 1 ch. 6.1 (the stub)
	// Taken from the source: the stub's Planned rules (D-10 spec §6, mirrored for the long in §12)
	// Research assumption: CVD from the T-OF1 host CumDelta on Data1, not a Data2 delta chart (D-10 §10 D4, §12.4); self-calibrated divergence threshold (§10 D3, P-2); #159 sizer and embedded GX instead of raw orders (§12.3)
	//
	// ## 3. Hypothesis
	// Mechanism: price stalling at a low while cumulative delta rises shows aggressive buying into the low, which can precede a reversal
	// Link: specs/trading-idea-catalogue.md OF-05 (L1565)
	//
	// ## 4. Trade walkthrough
	// 1. On each closed 1-minute bar, GX first manages any open trade (stop, target, flat-by). The strategy then checks whether the bar three bars back is a swing low.
	// 2. When it is, the strategy compares it with the previous swing low in the same cumulative-delta period (the same Globex day by default). The new low must be equal or lower.
	//    Cumulative delta, which the strategy builds from Data1's own bars, must be higher at the new low than at the old one by at least one typical bar's delta, and must still be
	//    rising now. Price must be no more than 8 ticks above the low, and the bar must close up.
	// 3. Entry. In RTH only, and not in the last 25 minutes before the flat-by or on a roll day, it buys at the next bar's open. The size comes from the three-cap sizer.
	// 4. Exit. The stop is one tick below the swing low, widened to the instrument's cost floor. The target is 2 R. GX holds both, so there is no break-even, trail or partial exit.
	//    Anything still open is closed five minutes before the regular session ends (14:55 Chicago time for the CME index futures, earlier on early-close days).
	// 5. Next swing. Whatever happens, the new swing becomes the reference for the next one. The strategy never sells short.
	// Lifecycle: Create -> StartCalc (inputs, sizer, order flow) -> each closed bar (exitBar, CFG once, swing state, decision, calibrator feed) -> entry -> GX -> flat-by
	//
	// ## 5. Timing
	// Signal evaluated: closed Data1 bar t, swing confirmed at ago = PivotStrength
	// Order sent: buy market next bar (planned entry = the signal close)
	// Can fill: the next bar's open
	//
	// ## 6. Position and re-entry
	// Position: flat or one long; no scale-in, no reversal, never short
	// Re-entry: MaxEntriesPerSession per Globex trading day (default 0 = unlimited); every qualifying swing
	// Same session after a stop: yes
	//
	// ## 7. Instruments
	// Typical: CME index futures (@ES, @NQ, @MES, @MNQ)
	// Validated: Not yet verified
	//
	// ## 8. Data
	// Data1: same futures symbol, 1-minute (1-30 allowed), Build Volume On = Trade Volume (Tick Count stops at StartCalc)
	// Data2: daily, same symbol: ADV20 for the sizer (AdvDataStream = 2); no delta chart is needed (D-10 §12.4.5, P-4 / P-5)
	// Further series: optional Data3 HTF VWAP (not read in v1)
	// Warmup: 2 x PivotStrength bars; ceil(CalibSessions / 2) completed RTH sessions for the absDelta calibrator; two swings in one CVD period
	// Migration: a saved chart with a delta chart at Data2 and the daily at Data3 must drop the delta series and move the daily to Data2 (AdvDataStream = 3 is not enough)
	//
	// ## 9. Entry and filters
	// All of these must be true: flat; swing low confirmed; stall or lower low; same CVD period; CVD values available, not truncated, final, quality <= MinFlowQuality; calibrator ready;
	// bullish divergence and momentum; no chase; bullish close (when required); RTH; Data2 daily present; cost floor known; session entry limit; not a roll day; before the entry cutoff;
	// stop below the entry; point value known; a structural level (Structural only); no recalc pending; q >= 1
	// Skip when: any of the above fails (SKIP lines, section 21)
	//
	// ## 10. Position sizing and risk
	// Size: the #159 sizer, q = proposeSize(+1, entry, structural, widened) = min(qA allocation, qR risk on the widened stop, qV fraction of ADV20); FixedContracts in mechanics mode
	// Risk limit: RiskPct of equity on the cost-floor-widened stop (D-10 §10 D13); no other cap, no forced 1
	// Size is never shrunk to fit a stop: yes; q = 0 skips with the sizer's own 'size 0 (<bind>)' line
	//
	// ## 11. Orders, execution, and costs
	// Entry order: buy market next bar named DDRLE (P-7; LEDDR before D10-4)
	// Exit orders: embedded GX (GxOrderPrefix DDRLE: DDRLELS, DDRLELT1, DDRLELT, DDRLELX, DDRLELF): the built-in fill-bar stop from exitPlan, then GX's working stop, single target and flat-by from exitBar.
	//   The old LXStp, LXTgt and DdrFlat orders are gone; reports and saved charts that look for them must change.
	// Fill assumption: MultiCharts backtest fills on a later bar; no Bar Magnifier for the acceptance runs
	// Costs: the M-INSTR cost floor widens the stop (ES 14 / MES 20 / NQ 19 / MNQ 35 ticks); a symbol with no cost row logs one Warning at startup and no cost floor applies, so the stop distance is unchanged (Ettienne 2026-12-16); any other unknown floor logs an Error and throws unknown-field:cost (#216)
	//
	// ## 12. Trade management
	// While open: GX only (no break-even, no trail, no scale-out, P-6); the strategy sends no stop or target of its own
	//
	// ## 13. Exits
	// Hard stop: swing low - StopBufferTicks, widened to the cost floor (GX EntryProvided initial stop = the host's widened stop)
	// Target: TargetR (2.0) x R from the planned entry, or with TargetMode = Structural the nearest level above the entry at least TargetR x R away
	// Time exit: GX flat-by, regular session end minus 5 minutes in the exchange zone (14:55 CT for the CME index roots), earlier on early-close and holiday-halt days
	// Invalidation: Not applicable (market entry)
	//
	// ## 14. Regimes
	// Suitable: exhaustion lows in rotational sessions
	// Unsuitable: strong trend-down days
	//
	// ## 15. Dependencies
	// Base class: _VolumeProfileFuturesBase
	// Engines enabled: F-OF order flow (OrderFlowEnabled = true), #159 sizer, embedded GX; Own RTH profile only with TargetMode = Structural
	// Engine settings enabled: RollDetection = Table, RollTableFromProfile = true (P-11; Off on a non-futures chart); FlowTickSource = FlowSource; FlowCfg.ResetMode = CvdReset
	//
	// ## 16. Pitfalls
	// Lookahead: closed bars only (Bars.Status Close); thresholds use completed sessions only; the prior profile is the last completed Own RTH window
	// Repaint: Not applicable (no level is revised after its bar closed)
	// Survivorship: Not applicable (continuous futures)
	// Rolls: RollDetection = Table from the M-INSTR profile; no entry on a roll day ('roll day'); a prior profile that spans a roll is not used; GX RollExit = FlattenBeforeSplice
	// Data quality: futures on Build Volume On = Tick Count stop at StartCalc with the VolumeBasisError Error (base guard, not caught); BarUpDown CVD (FlowSource = None) is quality Low,
	//   zero-tick bars keep it available (D-10 §2.9), and the default MinFlowQuality = Medium refuses it with 'flow quality' (P-9)
	// Other: a recalculation restarts from StartCalc and every counter, calibrator and swing is rebuilt from empty (D-10 §2.2)
	//
	// ## 17. Parameters
	// Each exposed strategy parameter is its own [Input] property. No input class or protected config class for those parameters.
	// No description argument on [Input] was verified in this repo. This section is the description. Do not invent an attribute.
	// TraceLevel stays the base [Input] on _CustomSignal. The VP base inputs (Vwap1Type..Vwap3Type and the rest) are inherited, not redeclared.
	// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
	// Purpose: the #159 shared sizer (programme overview §7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
	// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 2
	// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
	// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1.
	// Effect: sets the entry size; qR sizes on the cost-floor-widened stop (D-10 §10 D13). ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
	// Required chart data: a separate DAILY series (1-day bars) of the traded instrument at Data2.
	// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT); the size is never shrunk to fit a stop and there is no other cap.
	// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
	// Input: NoEntryMinutesBeforeFlat
	// Purpose: no new entry order this many minutes before the GX flat-by cutoff
	// Default: 25 (P-3)
	// Units: minutes
	// Range: not checked (negative = 0; 0 = off)
	// Effect: a larger value stops entries earlier in the session; a blocked entry is counted as 'entry window (flat-by)' (noteSkip) and noted once per day at Journal
	// Interactions: the flat-by comes from the M-INSTR regular-session row (flatByExchangeHhmm(-1)), including early closes and holiday halts
	// Fixed or research-tuned: fixed
	// Input: MaxEntriesPerSession
	// Purpose: entries allowed per Globex trading day (fills counted by TradesToday)
	// Default: 0
	// Units: entries per Globex day
	// Range: >= 0 (0 = unlimited)
	// Effect: once reached, setups skip with 'session entry limit' until the next Globex day
	// Interactions: replaces OneTradePerGlobexDay (P-3)
	// Fixed or research-tuned: fixed (D-10 §10 D9)
	// Input: TargetR
	// Purpose: GX single target in R from the planned entry, R measured to the widened stop; also the Structural hurdle
	// Default: 2.0
	// Units: R
	// Range: > 0
	// Effect: a larger value puts the target further away
	// Interactions: replaces ProfitFactor; TargetMode = Structural uses a level target instead (Points)
	// Fixed or research-tuned: fixed (D-10 §10 D5)
	// Input: ExitControl
	// Purpose: entry-only control arm: None, or GX FixedBars / RandomBars exits
	// Default: None
	// Units: n/a
	// Range: EExitControl
	// Effect: FixedBars closes the trade after the mapped ControlExitBars count; the stop stays active (GX journals CONTROL-BARS)
	// Interactions: ControlExitBarsM1..D1
	// Fixed or research-tuned: fixed (D-10 §2.7 / §2.11)
	// Input: ControlExitBarsM1 / ControlExitBarsM5 / ControlExitBarsM15 / ControlExitBarsH1 / ControlExitBarsD1
	// Purpose: bar counts for the control arm, picked by the nearest listed timeframe at or below Data1
	// Default: 30 / 12 / 8 / 6 / 5 (owner 2026-11-11, GX spec §4.9)
	// Units: bars
	// Range: not range-checked (<= 0 = off for that timeframe)
	// Effect: read only when ExitControl is not None; on 1-minute Data1 M1 = 30 applies
	// Interactions: ExitControl
	// Fixed or research-tuned: fixed
	// Input: FlowSource
	// Purpose: order-flow tick source, copied to FlowTickSource in StartCalc
	// Default: DataLoader
	// Units: n/a
	// Range: EFlowTickSource (DataLoader, Iog, None)
	// Effect: None = BarUpDown only, no tick requests (the native acceptance runs; §10 D2: no dxFeed tick download)
	// Interactions: MinFlowQuality: BarUpDown is Low
	// Fixed or research-tuned: fixed
	// Input: MinFlowQuality
	// Purpose: worst order-flow quality a signal may use (lower is better)
	// Default: Medium
	// Units: n/a
	// Range: _OrderFlow.FlowQuality
	// Effect: a CVD value worse than this, Unavailable, Truncated or Developing skips with 'flow quality'
	// Interactions: TickRule or better; BarUpDown only when set to Low for research (mechanics only)
	// Fixed or research-tuned: fixed (D-10 §10 D3, P-9)
	// Input: CvdReset
	// Purpose: cumulative delta reset, copied to FlowCfg.ResetMode
	// Default: Session
	// Units: n/a
	// Range: _OrderFlow.ResetMode (Session, Rth)
	// Effect: Session = Globex date (18:00 ET boundary); Rth = RTH bars and the other bars of a Globex date are separate periods
	// Interactions: the same-period rule (Footprint ResetKey, D-10 §12.4.2); unequal keys skip 'cvd across reset'
	// Fixed or research-tuned: fixed
	// Input: CalibSessions
	// Purpose: window of the absDelta calibrator, in completed RTH sessions
	// Default: 20
	// Units: completed RTH sessions
	// Range: >= 5
	// Effect: warm-up lasts ceil(CalibSessions / 2) completed sessions; the current session is never in the window
	// Interactions: D-10 §2.5 SessionPercentile; DeltaRiseMult
	// Fixed or research-tuned: fixed (D-10 §10 D7)
	// Input: PivotStrength
	// Purpose: bars on each side of a swing low
	// Default: 3
	// Units: bars
	// Range: >= 1
	// Effect: a larger value confirms swings later
	// Interactions: mirror of SESX PivotStrength
	// Fixed or research-tuned: fixed
	// Input: EqualLowTicks
	// Purpose: a new swing low this far above the previous one still counts as a stall
	// Default: 1
	// Units: ticks
	// Range: >= 0
	// Effect: a larger value accepts higher lows
	// Interactions: mirror of SESX EqualHighTicks
	// Fixed or research-tuned: fixed
	// Input: DeltaRiseMult
	// Purpose: CVD rise needed between the swings, as a multiple of the median |bar delta|
	// Default: 1.0
	// Units: x median |bar delta|
	// Range: >= 0 (0 = cS >= cP)
	// Effect: a larger value needs a stronger divergence
	// Interactions: replaces MinDeltaRise (P-2); absDelta calibrator, CalibSessions
	// Fixed or research-tuned: fixed (D-10 §10 D3)
	// Input: MaxEntryDistanceTicks
	// Purpose: largest rise of the close above the swing low (no chase)
	// Default: 8
	// Units: ticks
	// Range: >= 1
	// Effect: a larger value allows later entries
	// Interactions: mirror of SESX MaxEntryDistanceTicks
	// Fixed or research-tuned: fixed
	// Input: StopBufferTicks
	// Purpose: stop distance below the swing low
	// Default: 1
	// Units: ticks
	// Range: >= 0
	// Effect: a larger buffer moves the stop away
	// Interactions: then widened to the cost floor
	// Fixed or research-tuned: fixed
	// Input: RequireBullishClose
	// Purpose: the signal bar must close above its open
	// Default: true
	// Units: n/a
	// Range: bool
	// Effect: false allows any close
	// Interactions: mirror of SESX RequireBearishClose
	// Fixed or research-tuned: fixed
	// Input: TargetMode
	// Purpose: R target or nearest structural level above the entry
	// Default: RMultiple
	// Units: n/a
	// Range: EDdrTarget (RMultiple, Structural)
	// Effect: Structural needs a level >= TargetR x R away (prior RTH POC / VAH / HVN peaks, today's RTH POC / VAH), else 'no target clears hurdle'
	// Interactions: Structural switches on the Own RTH profile setup and needs DevProfileDataStream = 1 (P-1, P-10)
	// Fixed or research-tuned: fixed (D-10 §10 D5 / D8)
	//
	// ## 18. Acceptance policy
	// Policy: catalogue-default
	// Predeclared before any result was read: yes, D-10 spec rev 1.8 §12 and Ettienne's decisions D1-D13 (2026-12-08) and P-1..P-11 (2026-12-15)
	// catalogue-default: judge this file by its catalogue kill, catalogue §2.3, and the A2 generic kill when the idea is A2-origin. The stricter stated rule decides. This header does not change the catalogue.
	// big-winner-trend: Not applied
	// big-winner-trend applies only when Policy is set to that name before any result is read, and only because the written premise is a few large winners. Then a hard gate of "largest winning trade <= 10% of profits" is not applied to this file. Other gates still apply. Cost-adjusted expectancy must stay positive after the largest 1% of winning trades are removed. Report original expectancy and trimmed expectancy. Write here, before the run, how many winning trades are removed when 1% is not a whole number.
	// Expectancy = win_rate * avg_win - loss_rate * avg_loss, on cost-adjusted trades. avg_win and avg_loss are both positive magnitudes. Define scratches before the run if any trade is neither a win nor a loss.
	//
	// ## 19. Validation
	// Status: Not yet verified
	// Evidence: Not yet verified. D-10 §12.8 K-L1..K-L12: mechanics-only 2024 check with FlowSource = None (decided §10 D2)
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
	// journalArm name: DDRLE (exitPlan, then one journalArm with the planned target, K7)
	// logSignal tag: Not applicable
	// Skip / flatten lines: 'CFG DDRLE ...' at the first closed bar; SKIP keys (D-10 §12.5): higher low not stall, flow quality, cvd across reset, warm-up, no divergence, cvd not rising,
	//   close below swing, chase, close not bullish, not RTH, data series missing (Data2 daily), session entry limit, roll day, stop wrong side, point value missing,
	//   no target clears hurdle (Structural only), profile stream not data1 (Structural only), size 0 (<bind>) (the sizer's own SIZE line); noteSkip only (daily summary, no line):
	//   entry window (flat-by), flow recalc pending. Every host skip detail ends with risk$/ct(..) rule(..)
	// How to turn logging on: engines manual §1.5 (TraceLevel Journal). Do not paste that section.
	//
	// ## 22. Notes
	// Superseded by D-10 spec rev 1.7 §12 (D10-4): the old design read a Data2 delta chart (Info.Resolution.DeltaType, 'delta unavailable'), sized with the #159 sizer but sent its own
	//   LXStp / LXTgt / DdrFlat orders with an intra-bar protective resend, took its target from the confluence scanner (ProfitFactor hurdle, TargetScanCount, ProfileLookback,
	//   HvnStrengthFloor, TargetAtTouch; 'no target clears hurdle' skipped setups the 2 R default now takes, P-10), and flattened FlatMinutesBeforeClose before the 16:00 ET value close.
	//   Removed inputs: ProfitFactor, MinDeltaRise, AllowOutsideRth, AllowAsia, OneTradePerGlobexDay, FlatMinutesBeforeClose, TargetScanCount, ProfileLookback, HvnStrengthFloor, TargetAtTouch.
	// Historical stub text (superseded by D-10 spec rev 1.7 §12):
	//   Delta divergence reversal long for futures. Volume Profile Book 1 chapter 6.1. Scalp.
	//   Keep the shorter-timeframe bias. Long only. No short entry, no scale-out, no breakeven.
	//   Data1 price; Data2 a delta chart (same bar type and interval as Data1); Data3 daily for ADV20.
	// <lelx-rules>
	/// <summary>MC-free LELX rules (unit tested in tests/VpHelperTests).</summary>
	public static class LelxRules
	{
		/// <summary>Safety net for the profile fallback walk (bars without a profile before it stops).</summary>
		public const int WalkMissCap = 20000;

		/// <summary>Loop condition of the profile walk: down to bar 1 (no floor, so closed profiles older than anything
		/// stored are still built on demand, as on main), until lookback completed profiles or WalkMissCap misses.</summary>
		public static bool WalkContinue(int barIndex, int completed, int lookback, int misses)
		{
			return barIndex >= 1 && completed < lookback && misses < WalkMissCap;
		}

		/// <summary>Backward profile walk (main's algorithm plus the miss cap). lookup(bar) returns the profile covering bar or
		/// null; developing profiles are skipped and do not consume lookback; each distinct completed profile is passed to
		/// onCompleted(profile, ordinal) once. Returns the number of completed profiles.</summary>
		public static int WalkProfiles<T>(int asOf, int lookback, Func<int, T> lookup, Func<T, int> startOf, Func<T, bool> isComplete,
			Action<T, int> onCompleted, Action<T> onDeveloping, out int misses, out int stoppedAt) where T : class
		{
			return WalkProfiles<T>(asOf, null, lookback, lookup, startOf, isComplete, onCompleted, onDeveloping, out misses, out stoppedAt);
		}

		/// <summary>As above, but when <paramref name="starts"/> (ascending profile start bars) is non-empty only those bars are
		/// looked up, newest first (one lookup per profile instead of one per bar). Null/empty starts: bar-by-bar walk.</summary>
		public static int WalkProfiles<T>(int asOf, int[] starts, int lookback, Func<int, T> lookup, Func<T, int> startOf, Func<T, bool> isComplete,
			Action<T, int> onCompleted, Action<T> onDeveloping, out int misses, out int stoppedAt) where T : class
		{
			int completed = 0;
			misses = 0;
			HashSet<int> seen = null;   // lazy
			if (starts != null && starts.Length > 0)
			{
				stoppedAt = asOf;
				int last = int.MaxValue;
				for (int i = starts.Length - 1; i >= 0 && completed < lookback && misses < WalkMissCap; i--)
				{
					int bar = starts[i];
					if (bar < 1) continue;   // unreadable start: the bar walk below reaches it
					if (bar > asOf || bar == last) continue;
					last = bar;
					stoppedAt = bar;
					T e = lookup(bar);
					if (e == null) { misses++; continue; }
					int st = startOf(e);
					if (st > 0)
					{
						if (seen == null) seen = new HashSet<int>();
						if (!seen.Add(st)) continue;
					}
					if (!isComplete(e)) { if (onDeveloping != null) onDeveloping(e); continue; }
					completed++;
					onCompleted(e, completed);
				}
				// F1: profiles stored but not in MC's list, or listed with an unreadable start, are only reachable bar by bar.
				// Fall through to the capped bar walk (sharing seen + misses) when the starts pass came up short.
				if (completed >= lookback || misses >= WalkMissCap) return completed;
			}
			int barIndex = asOf;
			while (WalkContinue(barIndex, completed, lookback, misses))
			{
				T extra = lookup(barIndex);
				if (extra == null)
				{
					misses++;
					barIndex--;
					continue;
				}
				int start = startOf(extra);
				if (start > 0)
				{
					if (seen == null) seen = new HashSet<int>();
					if (!seen.Add(start))
					{
						barIndex = start < barIndex ? start - 1 : barIndex - 1;
						continue;
					}
				}
				int next = start > 0 && start <= barIndex ? start - 1 : barIndex - 1;
				if (!isComplete(extra))
				{
					if (onDeveloping != null) onDeveloping(extra);
					barIndex = next;
					continue;
				}
				completed++;
				onCompleted(extra, completed);
				barIndex = next;
			}
			stoppedAt = barIndex;
			return completed;
		}

		/// <summary>Dollar risk actually taken: per-contract risk x final qty (after every cap).</summary>
		public static double RiskDollars(double dollarRiskPerContract, int qty)
		{
			return qty > 0 && dollarRiskPerContract > 0 ? dollarRiskPerContract * qty : 0.0;
		}

		/// <summary>Minimum target profit $: ProfitFactor x actual dollar risk (not a percent-of-equity budget).</summary>
		public static double MinProfit(double profitFactor, double dollarRiskPerContract, int qty)
		{
			return profitFactor * RiskDollars(dollarRiskPerContract, qty);
		}

		// <rb-pure> RB-39/40/41
		/// <summary>RB-41: two swings (or two adjacent bars) belong to the same Globex session when their Globex dates match.</summary>
		public static bool sameGlobexSession(DateTime globexDateA, DateTime globexDateB)
		{
			return globexDateA.Date == globexDateB.Date;
		}

		/// <summary>RB-39: 0 (or less) means unlimited; otherwise block once count reaches the cap.</summary>
		public static bool sessionEntryAllowed(int entriesThisSession, int entriesPerSession)
		{
			return entriesPerSession <= 0 || entriesThisSession < entriesPerSession;
		}

		/// <summary>RB-39: the counter resets at the open of a new Globex session.</summary>
		public static int resetSessionEntries(int entriesThisSession, bool isNewGlobexDay)
		{
			return isNewGlobexDay ? 0 : entriesThisSession;
		}

		/// <summary>RB-40: minutes until the RTH value close (16:00 ET, or an earlier RTH close) from an ET time of day.
		/// The value window is (rthStart, rthValueEnd]; returns -1 when the time is outside that window.</summary>
		public static int minutesUntilRthValueEndEt(TimeSpan timeOfDay, TimeSpan rthStart, TimeSpan rthValueEnd)
		{
			if (timeOfDay <= rthStart || timeOfDay > rthValueEnd)
				return -1;
			return (int)(rthValueEnd - timeOfDay).TotalMinutes;
		}

		/// <summary>RB-40: flatten only when AllowOutsideRth is false. The close is the RTH value end (16:00 ET).
		/// Flatten FlatMinutesBeforeClose minutes before that close, or at once if already outside the RTH value window.
		/// When AllowOutsideRth is true, never flatten here (positions may be held overnight). flatMinutes &lt; 0 disables.</summary>
		public static bool shouldFlatBeforeClose(int flatMinutes, bool allowOutsideRth, bool inRthValue, int minutesUntilRthValueEnd)
		{
			if (flatMinutes < 0)
				return false;
			if (allowOutsideRth)
				return false;
			if (!inRthValue)
				return true;
			return minutesUntilRthValueEnd >= 0 && minutesUntilRthValueEnd <= flatMinutes;
		}
		// D10-4 (D-10 spec §12.8 item 1): MC-free LE rules of the DeltaDiv long, the mirror of the SESX DdrSeRules (samePeriod, cvdUsable and
		// minDeltaFall are reused from _DeltaDivRevFuturesSESX; they are side-neutral).

		/// <summary>D-10 §12.4.3 / §6.2 item 1 mirror: Low[k] is a swing low when it is a valid price and &lt;= every Low[i], i = 0..2k (lows[i] = Low[i]).</summary>
		public static bool swingLowAt(double[] lows, int k)
		{
			if (lows == null || k < 1 || lows.Length < 2 * k + 1) return false;
			double l = lows[k];
			if (!(l > 0) || double.IsNaN(l) || double.IsInfinity(l)) return false;
			for (int i = 0; i <= 2 * k; i++) if (lows[i] < l) return false;
			return true;
		}

		/// <summary>D-10 §12.4.3 step 1: stall or lower low, swingLow &lt;= prevLow + EqualLowTicks x tick (a clearly higher low is no setup).</summary>
		public static bool stallOrLowerLow(double swingLow, double prevLow, int equalLowTicks, double tick)
		{
			return swingLow <= prevLow + equalLowTicks * tick;
		}

		/// <summary>D-10 §12.4.3 step 5: bullish divergence, c_s &gt;= c_p + minRise (equal or lower low, higher CVD; inclusive).</summary>
		public static bool bullishDivergence(double cvdSwing, double cvdPrev, double minRise)
		{
			return cvdSwing >= cvdPrev + minRise;
		}

		/// <summary>D-10 §12.4.3 step 6: momentum, c_0 &gt; c_s (CVD still rising after the swing).</summary>
		public static bool cvdRising(double cvdNow, double cvdSwing)
		{
			return cvdNow > cvdSwing;
		}

		/// <summary>D-10 §12.4.3 step 7: no chase for the long. 0 = pass; 1 = close below the swing low ("close below swing");
		/// 2 = close more than MaxEntryDistanceTicks above it ("chase").</summary>
		public static int noChaseLong(double close, double swingLow, int maxEntryDistanceTicks, double tick)
		{
			if (close < swingLow) return 1;
			if (close - swingLow > maxEntryDistanceTicks * tick) return 2;
			return 0;
		}

		/// <summary>D-10 §12.4.3 step 8: bullish close, Close[0] &gt; Open[0].</summary>
		public static bool bullishClose(double close, double open)
		{
			return close > open;
		}

		/// <summary>D-10 §12.3 step 2: structural stop Low[k] - StopBufferTicks x tick (below the swing low).</summary>
		public static double ddrLeStructuralStop(double swingLow, int stopBufferTicks, double tick)
		{
			return swingLow - stopBufferTicks * tick;
		}

		/// <summary>D-10 §12.3.1 Structural: the nearest level above the entry whose distance is &gt;= TargetR x R (R = the widened stop distance).
		/// Non-positive or non-finite levels are left out. NaN when none qualifies ("no target clears hurdle").</summary>
		public static double structuralTargetLong(double entry, double riskDistance, double targetR, System.Collections.Generic.IList<double> levels)
		{
			double best = double.NaN;
			if (levels == null || !(riskDistance > 0)) return best;
			double need = targetR * riskDistance;
			foreach (double l in levels)
			{
				if (!(l > 0) || double.IsInfinity(l) || !(l > entry)) continue;
				if (l - entry < need - 1e-9) continue;
				if (double.IsNaN(best) || l < best) best = l;
			}
			return best;
		}

		/// <summary>D-10 §2.11 / §12.6: input range problems of the DeltaDiv long (null when every input is in range), the mirror of SESX ddrInputProblem.
		/// NoEntryMinutesBeforeFlat and ControlExitBars* are not checked.</summary>
		public static string ddrLeInputProblem(int pivotStrength, int equalLowTicks, double deltaRiseMult, int maxEntryDistanceTicks, int stopBufferTicks, double targetR, int maxEntriesPerSession, int calibSessions)
		{
			System.Globalization.CultureInfo ci = System.Globalization.CultureInfo.InvariantCulture;
			if (pivotStrength < 1) return "PivotStrength(" + pivotStrength.ToString(ci) + ") must be >= 1";
			if (equalLowTicks < 0) return "EqualLowTicks(" + equalLowTicks.ToString(ci) + ") must be >= 0";
			if (!(deltaRiseMult >= 0) || double.IsInfinity(deltaRiseMult)) return "DeltaRiseMult(" + deltaRiseMult.ToString("0.########", ci) + ") must be >= 0";
			if (maxEntryDistanceTicks < 1) return "MaxEntryDistanceTicks(" + maxEntryDistanceTicks.ToString(ci) + ") must be >= 1";
			if (stopBufferTicks < 0) return "StopBufferTicks(" + stopBufferTicks.ToString(ci) + ") must be >= 0";
			if (!(targetR > 0) || double.IsInfinity(targetR)) return "TargetR(" + targetR.ToString("0.########", ci) + ") must be > 0";
			if (maxEntriesPerSession < 0) return "MaxEntriesPerSession(" + maxEntriesPerSession.ToString(ci) + ") must be >= 0";
			if (calibSessions < 5) return "CalibSessions(" + calibSessions.ToString(ci) + ") must be >= 5";
			return null;
		}
		// </rb-pure>
	}
	// </lelx-rules>

	[IOGMode(IOGMode.Disabled)]
	public class _DeltaDivRevFuturesLELX : _VolumeProfileFuturesBase
	{
		public const int DEFAULT_ADV_DATA_STREAM = 2;   // D-10 §12.4.5 (P-4), as §10 D11: Data2 is the required daily stream (no delta chart any more)
		private const string ID = "DDRLE";   // entry order name and GX prefix (P-7)
		private const bool BUY = true;   // long only: Buy entry, GX long-side sell exits; never short

		private IOrderMarket m_le;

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
		// D-10 §2.11 order-flow inputs (§12.4.1)
		[Input] public EFlowTickSource FlowSource { get; set; }
		[Input] public _OrderFlow.FlowQuality MinFlowQuality { get; set; }
		[Input] public _OrderFlow.ResetMode CvdReset { get; set; }
		[Input] public int CalibSessions { get; set; }
		// D-10 §12.6
		[Input] public int PivotStrength { get; set; }
		[Input] public int EqualLowTicks { get; set; }
		[Input] public double DeltaRiseMult { get; set; }
		[Input] public int MaxEntryDistanceTicks { get; set; }
		[Input] public int StopBufferTicks { get; set; }
		[Input] public bool RequireBullishClose { get; set; }
		[Input] public EDdrTarget TargetMode { get; set; }

		// per-run state (all reset in StartCalc, D-10 §2.2 step 7; no static mutable state)
		private int m_lastBar;
		private bool m_cfgDone;
		private int m_floorTicks;   // D4: M-INSTR cost floor in ticks (ensureFloor); 0 until known
		private bool m_floorResolved;   // Ettienne 2026-12-16: the floor is resolved once at startup (optionalCostFloor)
		private bool m_streamBad, m_streamErrDone;
		private DateTime m_cutoffLogDay;
		private _OrderFlow.SessionPercentile m_absDelta;   // D-10 §12.4.3 calibrator, rebuilt in StartCalc
		private bool m_hasPrevSwing;
		private int m_prevSwingBar, m_lastSwingBar;   // 1-based Status Bar # of the prior swing and the last swing consumed
		private double m_prevSwingLow;
		private int m_candBar, m_candSwingBar, m_candPrevBar, m_candPrevAgo;
		private double m_candSwingLow, m_candPrevLow;
		private int m_prevPosition;
		private bool m_armed;

		public _DeltaDivRevFuturesLELX(object _ctx) : base(_ctx)
		{
			SizingMode = ESizingMode.ThreeCap;
			AllocationPct = _PortSize.AllocationPctClassDefault;
			RiskPct = _PortSize.RiskPctDefault;
			MaxAdvPct = _PortSize.MaxAdvPctDefault;
			FixedContracts = _PortSize.FixedContractsDefault;
			AdvDataStream = DEFAULT_ADV_DATA_STREAM;
			NoEntryMinutesBeforeFlat = 25;   // P-3
			MaxEntriesPerSession = 0;   // D-10 §10 D9: 0 = unlimited
			TargetR = 2.0;   // D-10 §10 D5
			ExitControl = EExitControl.None;
			ControlExitBarsM1 = 30; ControlExitBarsM5 = 12; ControlExitBarsM15 = 8; ControlExitBarsH1 = 6; ControlExitBarsD1 = 5;
			FlowSource = EFlowTickSource.DataLoader;
			MinFlowQuality = _OrderFlow.FlowQuality.Medium;   // D-10 §10 D3: TickRule or better (P-9)
			CvdReset = _OrderFlow.ResetMode.Session;
			CalibSessions = 20;   // D-10 §10 D7
			PivotStrength = 3; EqualLowTicks = 1; DeltaRiseMult = 1.0; MaxEntryDistanceTicks = 8; StopBufferTicks = 1;   // D-10 §12.6 (P-2)
			RequireBullishClose = true;
			TargetMode = EDdrTarget.RMultiple;   // P-1, D-10 §10 D5 / D8: structural targets opt-in only
		}

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table;   // P-11: new for LELX (roll-day skips, GX flatten before each splice)
			RollTableFromProfile = true;
			GxOrderPrefix = ID;
			createGxOrders();
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, ID, EOrderAction.Buy));
			OrderFlowEnabled = true;   // D-10 §12.4.1: the T-OF1 host CVD on Data1 (§10 D4)
		}

		protected override void StartCalc()
		{
			string bad = LelxRules.ddrLeInputProblem(PivotStrength, EqualLowTicks, DeltaRiseMult, MaxEntryDistanceTicks, StopBufferTicks, TargetR, MaxEntriesPerSession, CalibSessions);
			if (bad != null)
			{
				string msg = ID + " Error: input out of range - " + bad + " (D-10 spec §12.6); no trades";
				traceAlways(ETraceLevel.Error, null, msg);
				throw new ArgumentException(msg);
			}
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // before base.StartCalc (D-10 §2.2 step 1)
			FlowTickSource = FlowSource;   // D-10 §2.2 step 2
			FlowCfg.ResetMode = CvdReset;
			if (TargetMode == EDdrTarget.Structural)
			{
				DevelopingSource = EDevelopingSource.Own;   // D-10 §2.2 step 3 / §12.3.1: Structural reads PriorRthProfile / RthProfile
				OwnProfileWindow = EOwnProfileWindow.Rth;
			}
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			base.StartCalc();   // Tick Count guard and INSTR build: loud, not caught
			m_lastBar = -1;
			m_cfgDone = false;
			m_floorTicks = 0; m_floorResolved = false;
			ensureFloor();   // Ettienne 2026-12-16: resolve the cost floor at startup, so a symbol with no cost row logs its one Warning there
			m_streamBad = TargetMode == EDdrTarget.Structural && DevProfileDataStream != 1; m_streamErrDone = false;
			m_cutoffLogDay = DateTime.MinValue;
			m_absDelta = new _OrderFlow.SessionPercentile(CalibSessions);
			m_hasPrevSwing = false; m_prevSwingBar = 0; m_lastSwingBar = 0; m_prevSwingLow = double.NaN;
			m_candBar = -1; m_candSwingBar = 0; m_candPrevBar = 0; m_candPrevAgo = 0; m_candSwingLow = double.NaN; m_candPrevLow = double.NaN;
			m_prevPosition = 0; m_armed = false;
		}

		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			if (Bars.CurrentBar == m_lastBar) return;
			m_lastBar = Bars.CurrentBar;
			exitBar();   // GX working stop / target / flat-by after a fill, on every closed bar
			if (!m_cfgDone) { m_cfgDone = true; writeCfg(); }
			// state phase (every closed bar, never sends an order): fill tracking, swing state
			int pos = StrategyInfo.MarketPosition;
			if (m_armed && pos == 0 && m_prevPosition == 0) { exitDisarm(); m_armed = false; }   // the market entry did not fill: drop the still-flat GX arm
			if (pos != 0) m_armed = false;
			m_prevPosition = pos;
			advanceSwing();
			// decision phase (flat only)
			if (pos == 0 && m_candBar == Bars.CurrentBar) decide();
			feedCalibrator();   // after this bar's signal has been evaluated (D-10 §2.5)
		}

		/// <summary>Embedded GX uses the same non-throwing floor as the strategy (Ettienne 2026-12-16): 0 = no cost row, no widening.</summary>
		protected override int gxFloorTicks() { return optionalCostFloor(1); }

		protected override void StopCalc() { base.StopCalc(); }

		// ---- state phase ----

		/// <summary>D-10 §12.2 / §12.4.3: confirm a swing low at ago = PivotStrength, keep a candidate when a previous swing exists, and remember
		/// every swing whether or not it trades (mirror of SESX advanceSwing).</summary>
		private void advanceSwing()
		{
			int k = PivotStrength;
			int span = 2 * k;
			if (Bars.CurrentBar < span) return;
			double[] lows = new double[span + 1];
			for (int i = 0; i <= span; i++) lows[i] = Bars.Low[i];
			if (!LelxRules.swingLowAt(lows, k)) return;
			double swingLow = lows[k];
			int swingBar = Bars.FullSymbolData.Current - k;
			if (swingBar < 1 || swingBar == m_lastSwingBar) { if (traceOn(ETraceLevel.Debug)) trace(ETraceLevel.Debug, "pivot duplicate swingBar(" + swingBar + ") lastSwingBar(" + m_lastSwingBar + ")"); return; }
			if (m_hasPrevSwing && swingBar <= m_prevSwingBar) { if (traceOn(ETraceLevel.Debug)) trace(ETraceLevel.Debug, "pivot not after previous swingBar(" + swingBar + ") prevSwingBar(" + m_prevSwingBar + ")"); return; }
			if (!m_hasPrevSwing)
			{
				if (traceOn(ETraceLevel.Debug)) trace(ETraceLevel.Debug, "pivot first swing bar(" + swingBar + ") low(" + _POCPullbackLELX.px(swingLow) + ") no previous, chain armed");
				rememberSwing(swingBar, swingLow);
				return;
			}
			int prevAgo = Bars.FullSymbolData.Current - m_prevSwingBar;
			if (prevAgo >= 0)
			{
				m_candBar = Bars.CurrentBar; m_candSwingBar = swingBar; m_candPrevBar = m_prevSwingBar; m_candPrevAgo = prevAgo;
				m_candSwingLow = swingLow; m_candPrevLow = m_prevSwingLow;
				if (traceOn(ETraceLevel.Debug)) trace(ETraceLevel.Debug, "swing confirm bar(" + swingBar + ") low(" + _POCPullbackLELX.px(swingLow) + ") prevBar(" + m_prevSwingBar + ") prevLow(" + _POCPullbackLELX.px(m_prevSwingLow) + ") pos(" + StrategyInfo.MarketPosition + ")");
			}
			rememberSwing(swingBar, swingLow);
		}

		private void rememberSwing(int swingBar, double swingLow)
		{
			m_prevSwingBar = swingBar;
			m_prevSwingLow = swingLow;
			m_hasPrevSwing = true;
			m_lastSwingBar = swingBar;
		}

		/// <summary>D-10 §2.5 / §12.4.3: |BarDelta(0)| of a closed RTH Data1 bar with Quality &lt;= MinFlowQuality, never on a roll bar.</summary>
		private void feedCalibrator()
		{
			if (!IsRth() || rollOn(1)) return;
			_OrderFlow.FlowValue d = BarDelta(0);
			if (!d.IsAvailable || d.Developing || d.Quality > MinFlowQuality) return;
			m_absDelta.Add(tradingDayKey(Bars.Time[0]), Math.Abs(d.Value));
		}

		// ---- decision phase (flat only) ----

		/// <summary>D-10 §12.4.3 steps 1-10 and §12.3 on the bar that confirmed a swing low with a previous swing (mirror of SESX decide).</summary>
		private void decide()
		{
			CultureInfo ci = CultureInfo.InvariantCulture;
			int k = PivotStrength, prevAgo = m_candPrevAgo;
			double tick = orderTick();   // GX spec rev 1.4 §4.14.2 item 1: the MinMove / PriceScale order-price tick (never the profile tick)
			double swingLow = m_candSwingLow, prevLow = m_candPrevLow;
			// 1. stall or lower low
			if (!LelxRules.stallOrLowerLow(swingLow, prevLow, EqualLowTicks, tick))
			{
				logSkip("higher low not stall", _POCPullbackLELX.skipDetail("low(" + _POCPullbackLELX.px(swingLow) + ") prevLow(" + _POCPullbackLELX.px(prevLow) + ") stallLimit(" + _POCPullbackLELX.px(prevLow + EqualLowTicks * tick) + ")", double.NaN, "EqualLowTicks=" + EqualLowTicks.ToString(ci)));
				return;
			}
			// 2. same CVD period (Footprint ResetKey; replaces the Globex-date comparison of RB-41)
			_OrderFlow.FootprintBar fpS = Footprint(k), fpP = Footprint(prevAgo);
			int period = _DeltaDivRevFuturesSESX.samePeriod(fpS == null, fpP == null, fpS != null ? fpS.ResetKey : DateTime.MinValue, fpP != null ? fpP.ResetKey : DateTime.MinValue);
			if (period == 1 || period == 2)
			{
				logSkip("flow quality", _POCPullbackLELX.skipDetail("footprint(" + (period == 1 ? k : prevAgo).ToString(ci) + ") null", double.NaN, "MinFlowQuality=" + MinFlowQuality.ToString()));
				return;
			}
			if (period == 3)
			{
				logSkip("cvd across reset", _POCPullbackLELX.skipDetail("swingKey(" + fpS.ResetKey.ToString("yyyy-MM-dd HH:mm:ss.fffffff", ci) + ") prevKey(" + fpP.ResetKey.ToString("yyyy-MM-dd HH:mm:ss.fffffff", ci) + ")", double.NaN, "CvdReset=" + CvdReset.ToString()));
				return;
			}
			// 3. CVD values
			_OrderFlow.FlowValue cS = CumDelta(k), cP = CumDelta(prevAgo), c0 = CumDelta(0);
			if (!cvdOk(cS, "swing") || !cvdOk(cP, "prev") || !cvdOk(c0, "now")) return;
			// 4. calibrator ready
			if (!m_absDelta.Ready)
			{
				logSkip("warm-up", _POCPullbackLELX.skipDetail("calibrator(absDelta) sessions(" + m_absDelta.CompletedSessions.ToString(ci) + "/" + m_absDelta.NeededSessions.ToString(ci) + ")", double.NaN, "CalibSessions=" + CalibSessions.ToString(ci)));
				return;
			}
			// 5. bullish divergence (P-2: DeltaRiseMult x median |bar delta|; minDeltaFall is side-neutral)
			double minRise = _DeltaDivRevFuturesSESX.minDeltaFall(DeltaRiseMult, m_absDelta.Percentile(0.5));
			if (!LelxRules.bullishDivergence(cS.Value, cP.Value, minRise))
			{
				logSkip("no divergence", _POCPullbackLELX.skipDetail("cS(" + _POCPullbackLELX.px(cS.Value) + ") cP(" + _POCPullbackLELX.px(cP.Value) + ") need(" + _POCPullbackLELX.px(cP.Value + minRise) + ")", double.NaN, "DeltaRiseMult=" + _POCPullbackLELX.px(DeltaRiseMult)));
				return;
			}
			// 6. momentum
			if (!LelxRules.cvdRising(c0.Value, cS.Value))
			{
				logSkip("cvd not rising", _POCPullbackLELX.skipDetail("c0(" + _POCPullbackLELX.px(c0.Value) + ") cS(" + _POCPullbackLELX.px(cS.Value) + ")", double.NaN, "c0>cS"));
				return;
			}
			// 7. no chase
			double close = Bars.Close[0];
			int chase = LelxRules.noChaseLong(close, swingLow, MaxEntryDistanceTicks, tick);
			if (chase == 1)
			{
				logSkip("close below swing", _POCPullbackLELX.skipDetail("close(" + _POCPullbackLELX.px(close) + ") low(" + _POCPullbackLELX.px(swingLow) + ")", double.NaN, "close >= swing low"));
				return;
			}
			if (chase == 2)
			{
				logSkip("chase", _POCPullbackLELX.skipDetail("close(" + _POCPullbackLELX.px(close) + ") low(" + _POCPullbackLELX.px(swingLow) + ")", double.NaN, "MaxEntryDistanceTicks=" + MaxEntryDistanceTicks.ToString(ci)));
				return;
			}
			// 8. bullish close
			if (RequireBullishClose && !LelxRules.bullishClose(close, Bars.Open[0]))
			{
				logSkip("close not bullish", _POCPullbackLELX.skipDetail("close(" + _POCPullbackLELX.px(close) + ") open(" + _POCPullbackLELX.px(Bars.Open[0]) + ")", double.NaN, "RequireBullishClose=true"));
				return;
			}
			if (traceOn(ETraceLevel.Debug)) trace(ETraceLevel.Debug, "div pass swingBar(" + m_candSwingBar + ") prevBar(" + m_candPrevBar + ") cS(" + _POCPullbackLELX.px(cS.Value) + ") cP(" + _POCPullbackLELX.px(cP.Value) + ") c0(" + _POCPullbackLELX.px(c0.Value) + ") need(" + _POCPullbackLELX.px(cP.Value + minRise) + ")");
			// 9. gates, after the signal
			if (!IsRth()) { logSkip("not RTH", _POCPullbackLELX.skipDetail("time(" + Bars.Time[0].ToString("yyyy-MM-dd HH:mm", ci) + ")", double.NaN, "RTH only")); return; }
			if (!IsExist(2)) { logMissingData("Data2 daily"); return; }
			ensureFloor();
			int entries = TradesToday;
			if (!_POCPullbackLELX.sessionEntryAllowed(entries, MaxEntriesPerSession))
			{
				logSkip("session entry limit", _POCPullbackLELX.skipDetail("entries(" + entries.ToString(ci) + ")", double.NaN, "MaxEntriesPerSession=" + MaxEntriesPerSession.ToString(ci)));
				return;
			}
			if (rollOn(1)) { logSkip("roll day", _POCPullbackLELX.skipDetail("Data1 is on a roll: no entry", double.NaN, "RollDetection=" + RollDetectionText(RollDetection))); return; }   // P-11
			if (entryCutoff()) return;
			// 10. stop, floor, size, target and GX
			double entry = close;   // GX spec rev 1.4 §4.14.3: a market entry carries no order price; its planned entry is the bar close, already on the grid
			double structural = roundPx(EPriceRole.Stop, BUY, LelxRules.ddrLeStructuralStop(swingLow, StopBufferTicks, tick));   // GX spec rev 1.4 §4.14.4 step 2: Stop role, away from the entry
			// GX spec rev 1.4 §4.14.4 step 4: StopOk (at least 1 tick beyond the planned entry, tolerance 1e-6 x tick) on the rounded structural stop
			if (!_POCPullbackLELX.stopOk(BUY, entry, structural, tick)) { logSkip("stop wrong side", _POCPullbackLELX.skipDetail(BUY, entry, structural, "structural", Bars.Info.BigPointValue, "StopBufferTicks=" + StopBufferTicks.ToString(ci))); return; }
			double pointValue = Bars.Info.BigPointValue;
			if (double.IsNaN(pointValue) || double.IsInfinity(pointValue) || pointValue <= 0)
			{
				trace(ETraceLevel.Error, ID + " Error: BigPointValue is missing or not positive. No trade.");
				logSkip("point value missing", _POCPullbackLELX.skipDetail("pointValue(" + _POCPullbackLELX.px(pointValue) + ")", double.NaN, "BigPointValue>0"));
				return;
			}
			ensureFloor();
			double widened = roundPx(EPriceRole.Stop, BUY, _POCPullbackLELX.widenStop(BUY, entry, structural, m_floorTicks, tick));   // GX spec rev 1.4 §4.14.4 step 3: widen, then re-round (Stop role)
			if (!_POCPullbackLELX.stopOk(BUY, entry, widened, tick)) { logSkip("stop wrong side", _POCPullbackLELX.skipDetail(BUY, entry, widened, "widened", pointValue, "CostFloorTicks=" + m_floorTicks.ToString(CultureInfo.InvariantCulture))); return; }
			double risk = _POCPullbackLELX.riskPerContract(entry, widened, pointValue);
			double targetPts = double.NaN;
			if (TargetMode == EDdrTarget.Structural)
			{
				double level;
				if (!structuralLevel(entry, entry - widened, risk, out level)) return;
				level = roundPx(EPriceRole.Target, BUY, level);   // GX spec rev 1.4 §4.14.4 step 5: Target role, away from the entry (only moves it further past the hurdle)
				targetPts = level - entry;
			}
			if (RecalcPending) { noteSkip("flow recalc pending"); return; }
			int q = proposeSize(+1, entry, structural, widened);   // q < 1: the sizer logged "size 0 (<bind>)" itself
			if (q < 1) return;
			m_le.Send(q);
			armExit(entry, structural, widened, q, targetPts);
			m_armed = true;
		}

		private bool cvdOk(_OrderFlow.FlowValue v, string which)
		{
			if (_DeltaDivRevFuturesSESX.cvdUsable(v.IsAvailable, v.Truncated, v.Developing, (int)v.Quality, (int)MinFlowQuality)) return true;
			logSkip("flow quality", _POCPullbackLELX.skipDetail("cvd(" + which + ") src(" + v.Source.ToString() + ") q(" + v.Quality.ToString() + ") min(" + MinFlowQuality.ToString() + ")" + (v.Truncated ? " truncated" : "") + (v.Developing ? " developing" : ""), double.NaN, "MinFlowQuality=" + MinFlowQuality.ToString()));
			return false;
		}

		/// <summary>D-10 §12.3.1 Structural: the nearest prior-RTH POC / VAH / HVN peak (prior profile usable only) or today's RTH POC / VAH above
		/// the entry, at least TargetR x R away. False after a skip.</summary>
		private bool structuralLevel(double entry, double riskDistance, double risk, out double level)
		{
			CultureInfo ci = CultureInfo.InvariantCulture;
			level = double.NaN;
			if (m_streamBad)
			{
				logSkip(m_streamErrDone ? ETraceLevel.Info : ETraceLevel.Error, "profile stream not data1", _POCPullbackLELX.skipDetail("DevProfileDataStream(" + DevProfileDataStream.ToString(ci) + ") must be 1", risk, "DevProfileDataStream=1"));
				m_streamErrDone = true;
				return false;
			}
			List<double> levels = new List<double>();
			VpExtra prior = PriorRthProfile();
			bool crosses = prior != null && profileCrossesRoll(prior);   // not prior.crossesRoll: buildOwnExtra never sets it (D-10 §2.3b item 4)
			if (_POCPullbackLELX.priorProfileProblem(prior == null, prior != null && prior.pocComplete, prior != null && prior.isPartial, crosses) == null)
			{
				levels.Add(prior.poc); levels.Add(prior.vah);
				foreach (Node n in prior.hvns) levels.Add(n.peak);
			}
			VpExtra dev = RthProfile();
			if (dev != null) { levels.Add(dev.poc); levels.Add(dev.vah); }
			level = LelxRules.structuralTargetLong(entry, riskDistance, TargetR, levels);
			if (double.IsNaN(level))
			{
				logSkip("no target clears hurdle", _POCPullbackLELX.skipDetail("levels(" + levels.Count.ToString(ci) + ") needTicks(" + _POCPullbackLELX.ticksOf(TargetR * riskDistance, orderTick()).ToString(ci) + ")", risk, "TargetR=" + _POCPullbackLELX.px(TargetR)));
				return false;
			}
			return true;
		}

		/// <summary>D-10 §2.6 item 2 (rev 1.10, Ettienne 2026-12-16): the M-INSTR cost floor through the shared optionalCostFloor(1). A symbol with no
		/// cost row at all logs one startup Warning and gets no floor (stop unchanged); a known floor is used as before; a symbol that has a cost row but
		/// an unknown floor, or no profile, still goes through requireCostFloor (Error + throw unknown-field:cost, #216). No fallback floor.</summary>
		private void ensureFloor()
		{
			if (!m_floorResolved) { m_floorTicks = optionalCostFloor(1); m_floorResolved = true; }
		}

		/// <summary>D-10 §12.3 entry cutoff: no entry order on or after the GX flat-by cutoff minus NoEntryMinutesBeforeFlat (as SESX entryCutoff);
		/// counted with noteSkip and noted once per trading day at Journal.</summary>
		private bool entryCutoff()
		{
			if (!gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat)) return false;
			DateTime day = tradingDayKey(Bars.Time[0]);
			if (day != m_cutoffLogDay) { m_cutoffLogDay = day; if (journalOn()) trace(ETraceLevel.Journal, "entry blocked: " + gxEntryCutoffNote(-1, NoEntryMinutesBeforeFlat)); }
			noteSkip("entry window (flat-by)");
			return true;
		}

		/// <summary>D-10 §12.3: arm embedded GX on the signal bar (RMultiple: TargetR R; Structural: the level distance in Points), then the K7
		/// journal arm for the entry name with the widened stop and the planned target (exitPlan arms it with no target, §12.2).</summary>
		private void armExit(double entry, double structural, double widened, int q, double targetPts)
		{
			GxConfig.InitialStop = EInitialStop.EntryProvided;
			GxConfig.TargetMode = ETargetMode.SingleTarget;
			if (TargetMode == EDdrTarget.Structural) { GxConfig.FinalTargetUnit = ETriggerUnit.Points; GxConfig.FinalTargetValue = targetPts; }
			else { GxConfig.FinalTargetUnit = ETriggerUnit.RMultiple; GxConfig.FinalTargetValue = TargetR; }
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
			// K7: planned target = entry + TargetR x (entry - widened), rounded away from the entry on the absolute tick grid (GX §4.2, GX spec rev 1.4 §4.14.3), or the rounded Structural level
			double plannedTarget = TargetMode == EDdrTarget.Structural ? entry + targetPts : roundPx(EPriceRole.Target, BUY, entry + TargetR * (entry - widened));
			if (journalOn()) journalArm(ID, entry, widened, plannedTarget);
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

		/// <summary>D-10 §2.10 / §12.5: one CFG line at the first closed bar (typed values print through ToString; output only).</summary>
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
			bool own = TargetMode == EDdrTarget.Structural;
			trace(ETraceLevel.Info, "CFG " + ID + " _DeltaDivRevFuturesLELX side(" + (BUY ? "long" : "short") + ") tf(" + mkt.ResolutionLabel + ")" + tickCfgFields()
				+ " data2(" + (IsExist(2) ? "daily" : "missing") + ") data3(optional " + (IsExist(3) ? BarsOfData(3).Info.Name : "none") + ")"
				+ " profile(" + (own ? "own-rth" : "default") + " src=" + DevelopingSource.ToString() + " window=" + OwnProfileWindow.ToString() + " ds=" + DevProfileDataStream.ToString(ci) + ")"
				+ " htfVwap(" + htf + ") flow(on src=" + FlowSource.ToString() + " minQ=" + MinFlowQuality.ToString() + " reset=" + CvdReset.ToString() + ") floor(" + floor + ")"
				+ " sizer(" + SizingMode.ToString() + " alloc=" + _POCPullbackLELX.px(AllocationPct) + " risk=" + _POCPullbackLELX.px(RiskPct) + " adv=" + _POCPullbackLELX.px(MaxAdvPct) + " advDs=" + AdvDataStream.ToString(ci) + ")"
				+ " gx(target=" + (own ? "level" : _POCPullbackLELX.px(TargetR) + "R") + " control=" + ExitControl.ToString() + "/" + n.ToString(ci) + " " + mapped + ")"
				+ " NoEntryMinutesBeforeFlat=" + NoEntryMinutesBeforeFlat.ToString(ci) + " MaxEntriesPerSession=" + MaxEntriesPerSession.ToString(ci) + " FixedContracts=" + FixedContracts.ToString(ci)
				+ " ControlExitBars=" + ControlExitBarsM1.ToString(ci) + "/" + ControlExitBarsM5.ToString(ci) + "/" + ControlExitBarsM15.ToString(ci) + "/" + ControlExitBarsH1.ToString(ci) + "/" + ControlExitBarsD1.ToString(ci)
				+ " CalibSessions=" + CalibSessions.ToString(ci) + " PivotStrength=" + PivotStrength.ToString(ci) + " EqualLowTicks=" + EqualLowTicks.ToString(ci) + " DeltaRiseMult=" + _POCPullbackLELX.px(DeltaRiseMult)
				+ " MaxEntryDistanceTicks=" + MaxEntryDistanceTicks.ToString(ci) + " StopBufferTicks=" + StopBufferTicks.ToString(ci) + " RequireBullishClose=" + (RequireBullishClose ? "true" : "false")
				+ " TargetMode=" + TargetMode.ToString() + " TargetR=" + _POCPullbackLELX.px(TargetR));
		}
	}
}
