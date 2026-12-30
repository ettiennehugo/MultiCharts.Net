// ## 1. Identity
// Catalogue ID: DV-15
// ID mapping: DV-15 → _DV_15_EmaVwapPullback.Strategy.CS (class _DV_15_EmaVwapPullback). EmaVwapPullback names the EMA20 pullback gated by VWAP slope.
// Name: EMA VWAP pullback
// Header version: 1
// Rules version: catalogue v2.7 session-VWAP arm, as implemented by docs/engines-manual.md §3.9 (example 20)
// Study class: _DV_15_EmaVwapPullback
// File: sandbox/_DV_15_EmaVwapPullback.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/trading-idea-catalogue.md, heading "DV-15 · EMA20 pullback gated by VWAP slope". The code is engines-manual example 20.
// Taken from the source: side is the sign of close minus EMA20 held for at least three closed bars; a bar that trades through the EMA, with VWAP slope of the same sign, sends a limit at the EMA. Bracket 1:1.
// Research assumption: the VWAP is the session slot, s = 0.05 and f = 0.15. Those two numbers are on the catalogue grid. The weekly VWAP and the other grid points are not coded. Slope is compared with ATR(14) of the 30-minute bars. The stop and target are sent on the bar after the fill, so the fill bar is unprotected.
//
// ## 3. Hypothesis
// Mechanism: a pullback to a rising or falling EMA20 is a trend entry, and the VWAP slope keeps the trade on the side where the session's average participant is being paid. Dale's quoted test is a tiny in-sample FX sample. This file is the ES port of the coding rules.
// Link: specs/trading-idea-catalogue.md, heading "DV-15 · EMA20 pullback gated by VWAP slope"
//
// ## 4. Trade walkthrough
// Trigger: during RTH from 10:00 through 15:00 ET, after the side has held for three bars before this one, a 30-minute bar trades through the EMA20, the eight-bar session-VWAP slope has that sign and is at least 0.05 × ATR(14), and the close is on the same side of VWAP. Send a limit at the EMA.
// Management: after the fill, a 1:1 bracket of f × ATR20d, floored at 14 ticks, is sent from the next closed bar.
// Exit: the stop, the target, or a market flatten at 15:55 ET.
//
// ## 5. Timing
// Signal evaluated: closed bar only, after base.CalcBar. The side used is the side before this bar.
// Order sent: Limit DV15LE or DV15SE at the rounded EMA. Stop DV15LS / DV15SS and target Limit DV15LT / DV15ST are sent once the position is open. Flat is MarketNextBar DV15LX / DV15SX.
// Can fill: the limit can fill on a later bar. The bracket is not working on the fill bar.
//
// ## 6. Position and re-entry
// Position: flat or one. No scale-in.
// Re-entry: a later touch can enter after the position is flat. There is no one-trade-per-day cap.
// Same session after a stop: yes, if a new touch passes the filters.
//
// ## 7. Instruments
// Typical: 6E first, then ES and NQ. The pullback is the 30-minute bar on Data2. This file is the ES port.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 30-minute.
// Data1: @ES 1-minute, 24h Globex, dxFeed continuous unadjusted. Session VWAP is slot 1 on Data1.
// Data2: @ES 30-minute, same symbol and session. The EMA, the side count, and the pullback are that bar.
// Further series: Not applicable. ATR20d is M-DAILY aggregated from Data1.
// Warmup: 20 closes for the EMA seed path (the code waits emaLength bars) and a valid daily ATR20d. The slope needs eight stored VWAP values.
// Tests use data through 2024-12-31 only.
//
// ## 9. Entry and filters
// All of these must be true: flat; RTH; clock from 10:00 through 15:00; EMA warmed up; not a roll bar; at least eight VWAP samples; daily context valid; prior side held for three bars; this bar's range contains the EMA; slope sign matches; absolute slope at least 0.05 × ATR(14); close on the same side of VWAP; the bracket fits the 1% budget.
// Skip when: the bracket is not positive or breaks the budget.
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it (catalogue 2.1, early closes included); evening-session entries are allowed.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = min(qA, qR, qV) (programme overview §7.8.1), or FixedContracts in the mechanics mode (section 17). Every entry order sends q; GX plans q lots.
// Risk limit: qR keeps q x the stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a rate-limited "size 0 (<cap>)" line, never a forced 1.
// Size is never shrunk to fit a stop: yes.
//
// ## 11. Orders, execution, and costs
// Entry order: Limit DV15LE or DV15SE.
// Exit orders: Stop DV15LS / DV15SS; Limit DV15LT / DV15ST; MarketNextBar DV15LX / DV15SX.
// Fill assumption: limit on a later bar. The fill bar is unprotected.
// Costs: the example assumes the ES research round trip of $17.00 ($2.25 commission and $6.25 slippage per side) set in MultiCharts, not in this file. Not yet verified
//
// ## 12. Trade management
// While open: the stop and the target are re-sent at the prices stored when the limit was sent. They are not moved.
//
// ## 13. Exits
// Hard stop: entry ± max(0.15 × ATR20d, 14 ticks).
// Target: the same distance the other way. The bracket is 1:1.
// Time exit: FlatBy 15:55 ET. This arm does not move FlatBy on an early close.
// Invalidation: a roll bar does not send a new limit.
//
// ## 14. Regimes
// Suitable: a 30-minute trend whose EMA side and session-VWAP slope agree.
// Unsuitable: a flat VWAP (slope under the threshold) and a roll bar.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase
// Engines enabled: M-DAILY (NeedsDaily).
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, contract years 2000-2035, RollTableFromProfile; Off on a non-futures symbol). Vwap1Type = Session and Vwap1DataStream = 1, set in code. FlatBy = 15:55.
//
// ## 16. Pitfalls
// Lookahead: the side is the prior run, the slope uses VWAP values already stored, and the limit works forward.
// Repaint: the EMA is a running value updated on the closed bar. It is not recomputed from the future.
// Survivorship: Not applicable
// Rolls: Table (CME roll-date table). A roll bar does not enter. ATR20d reseeds after a roll.
// Data quality: which VWAP Dale meant is not stated in the extract. This arm uses the session slot. Not yet verified on a chart.
// Other: the fill bar is unprotected.
//
// ## 17. Parameters
// Input: VwapSlot
// Purpose: which VWAP the slope and the side test use
// Default: Session — the previous trade list
// Units: Not applicable
// Range: Session, Week. StartCalc sets Vwap1Type from this. Any other value throws.
// Effect: Week keeps the slope samples across the Globex day and clears them on a new Monday
// Interactions: SlopeMin
// Fixed or research-tuned: fixed default. Week is the other catalogue cell.
// Input: SlopeMin
// Purpose: minimum |8-bar VWAP change| as a fraction of ATR(14) on the 30-minute bars
// Default: S005 — 0.05. This is the previous trade list.
// Units: ATR(14) of Data1
// Range: S005 = 0.05, S015 = 0.15. Any other value throws in StartCalc.
// Effect: a higher floor skips flatter VWAP
// Interactions: VwapSlot
// Fixed or research-tuned: research-tuned. The two members are the catalogue grid. The default is the previous cell.
// Input: Bracket
// Purpose: 1:1 stop and target as a fraction of ATR20d, then the cost floor
// Default: F015 — 0.15. This is the previous distance.
// Units: ATR20d
// Range: F010 = 0.10, F015 = 0.15. Any other value throws in StartCalc.
// Effect: a smaller fraction tightens the bracket
// Interactions: the stop is sent with the limit, so the fill bar is protected. That send is not optional.
// Fixed or research-tuned: research-tuned. The two members are the catalogue grid. The default is the previous cell.
//
// Input: NoEntryMinutesBeforeFlat
// Purpose: no new entry in the last N minutes before the date-aware flat-by cutoff (catalogue 2.1: no new entries after 15:30; flat by 15:55).
// Default: 25 minutes (owner 2026-11-22 22:50 CT).
// Units: minutes
// Range: 0 or more. 0 disables the window (the flat-by cutoff itself still blocks). A negative value acts as 0.
// Effect: an entry order is not sent when its fill bar (the next bar) would end at or after the cutoff minus N minutes. An early close moves it (ES 13:10 ET flat: none from 12:45 ET). Evening-session entries are not affected.
// Interactions: the flat-by cutoff (FlatBy, early-close aware).
// Fixed or research-tuned: fixed
//
// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
// Purpose: the #159 shared sizer (programme overview §7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 0 = unset.
// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 1, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1.
// Effect: sets the entry size. ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT); a 1-lot q with a scale exit follows SingleLotMode.
// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
//
// ## 18. Acceptance policy
// Policy: catalogue-default
// Predeclared before any result was read: yes, 2026-11-12. No result for this file has been read. The coded arm is the engines-manual example, not a fitted set.
// catalogue-default: judge this file by its catalogue kill, catalogue §2.3, and the A2 generic kill when the idea is A2-origin. The stricter stated rule decides. This header does not change the catalogue.
// big-winner-trend: Not applied
// When 1% of winning trades is not a whole number, remove K = max(1, ceil(0.01 × the number of winning trades)). If there are no winning trades, remove none. This is the programme overview's proposed rounding, adopted here before any run.
//
// ## 19. Validation
// Status: Not yet verified
// Evidence: Not yet verified
// Window used: a run, when one exists, uses data through 2024-12-31 only.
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
// Uncertainty: no run yet; session VWAP and one grid cell only; the fill bar is unprotected; the holdout still sealed.
// No automatic retune. No autonomous live trading. A later parameter change is a new set, written offline.
//
// ## 21. Log diagnostics
// journalArm name: Not applicable. This arm does not call journalArm.
// logSignal tag: DV-15
// Skip / flatten lines: "DV-15" plus "skip: bracket" when the budget fails.
// How to turn logging on: engines manual §1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: the study's code identifiers are the public class and its constructor. A _TestNN slot is this file with those two tokens renamed to _TestNN. Order names and journal tags stay.
// Convention: fixed example settings stay in the protected config class, the same shape as the engines-manual example. A multi-value choice this file exposes is a nested public enum on its own [Input]. Catalogue arms the example does not code are not added here.
// VwapSlot, SlopeMin and Bracket are inputs. Defaults are Session, 0.05 and 0.15. The protective stop is now sent with the limit, so the fill bar is protected. That changes fills that would have run through the stop on the entry bar.
using System;
using System.Collections.Generic;
using PowerLanguage.Function;

namespace PowerLanguage.Strategy
{
	public class _DV_15_EmaVwapPullback : _VolumeProfileFuturesBase
	{
		/// <summary>Which VWAP slot feeds the slope. Session is the current arm. Week is the catalogue's other cell.</summary>
		public enum EVwapSlot { Session, Week }
		/// <summary>Minimum |VWAP slope| as a fraction of ATR(14) on the 30-minute bars. Catalogue grid {0.05, 0.15}.</summary>
		public enum ESlopeMin { S005, S015 }
		/// <summary>1:1 bracket as a fraction of ATR20d. Catalogue grid {0.10, 0.15}.</summary>
		public enum EBracketFrac { F010, F015 }

		[Input] public EVwapSlot VwapSlot { get; set; }
		[Input] public ESlopeMin SlopeMin { get; set; }
		[Input] public EBracketFrac Bracket { get; set; }

		protected sealed class Dv15Config
		{
			public int emaLength = 20, sideBars = 3, slopeBars = 8, atrLength = 14;
			public TimeSpan firstEntry = new TimeSpan(10, 0, 0), lastEntry = new TimeSpan(15, 0, 0), flat = new TimeSpan(15, 55, 0);
		}
		protected Dv15Config Cfg { get; } = new Dv15Config();

		private IOrderPriced m_leLmt, m_seLmt, m_lxStp, m_sxStp, m_lxLmt, m_sxLmt;
		private IOrderMarket m_lx, m_sx;
		private double m_ema = double.NaN, m_stop, m_target;
		private int m_sideRun, m_side, m_emaBars;
		private readonly List<double> m_vwap = new List<double>();   // closed-bar VWAP values, newest last (session-reset aware)
		private DateTime m_vwapDay = DateTime.MinValue;

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }
		public _DV_15_EmaVwapPullback(object _ctx) : base(_ctx)
		{ m_resting = new RestingEntry(this); NoEntryMinutesBeforeFlat = 25; SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault;
			VwapSlot = EVwapSlot.Session;
			SlopeMin = ESlopeMin.S005;
			Bracket = EBracketFrac.F015;
		}

		private double slopeMin() { return SlopeMin == ESlopeMin.S015 ? 0.15 : 0.05; }
		private double bracketFrac() { return Bracket == EBracketFrac.F010 ? 0.10 : 0.15; }

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			Vwap1DataStream = 1;
			FlatBy = Cfg.flat;
			m_leLmt = OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, "DV15LE", EOrderAction.Buy));
			m_seLmt = OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, "DV15SE", EOrderAction.SellShort));
			m_lx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "DV15LX", EOrderAction.Sell));
			m_sx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "DV15SX", EOrderAction.BuyToCover));
			m_lxStp = OrderCreator.Stop(new SOrderParameters(Contracts.Default, "DV15LS", EOrderAction.Sell, OrderExit.FromAll));
			m_sxStp = OrderCreator.Stop(new SOrderParameters(Contracts.Default, "DV15SS", EOrderAction.BuyToCover, OrderExit.FromAll));
			m_lxLmt = OrderCreator.Limit(new SOrderParameters(Contracts.Default, "DV15LT", EOrderAction.Sell, OrderExit.FromAll));
			m_sxLmt = OrderCreator.Limit(new SOrderParameters(Contracts.Default, "DV15ST", EOrderAction.BuyToCover, OrderExit.FromAll));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;

			if (!Enum.IsDefined(typeof(EVwapSlot), VwapSlot)) throw new ArgumentException("_DV_15_EmaVwapPullback: VwapSlot is not a defined EVwapSlot");
			if (!Enum.IsDefined(typeof(ESlopeMin), SlopeMin)) throw new ArgumentException("_DV_15_EmaVwapPullback: SlopeMin is not a defined ESlopeMin");
			if (!Enum.IsDefined(typeof(EBracketFrac), Bracket)) throw new ArgumentException("_DV_15_EmaVwapPullback: Bracket is not a defined EBracketFrac");
			Vwap1Type = VwapSlot == EVwapSlot.Week ? EVwapType.Week : EVwapType.Session;
			Vwap1DataStream = 1;
			NeedsDaily = true; DailyConfig.atrRestartOnRoll = false;   /* owner 2026-11-16: carry the 20-day ATR over the roll (PR #46) */                                      // before base.StartCalc (M-DAILY is built there)
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			m_ema = double.NaN; m_emaBars = 0; m_sideRun = 0; m_side = 0; m_vwap.Clear(); m_vwapDay = DateTime.MinValue;
		}

		private double m_restPx;
		private readonly RestingEntry m_resting; private bool m_restBuy;
		private int m_restAnchor, m_restQty = 1;
		private DateTime m_orderDay = DateTime.MinValue;
		private int m_nativeSeen = -1;
		private bool takeNative()
		{
			if (!IsExist(2)) { logMissingData("Data2"); return false; }
			if (BarsOfData(2).Status != EBarState.Close) return false;
			int bar = BarsOfData(2).CurrentBar;
			if (bar == m_nativeSeen) return false;
			m_nativeSeen = bar;
			return true;
		}

		// Coder 2026-11-22 (Analyst native retest of #152: entries filled after the flat-by cutoff): no entry order is sent on or after
		// the cutoff bar (session end minus 5 minutes, early-close aware) until 18:00 ET; an order sent on that bar would fill after the cutoff.
		// Coder 2026-11-22 (owner 22:50 CT): catalogue 2.1 "no new entries after 15:30" as the NoEntryMinutesBeforeFlat input (default 25; 0 = off).
		private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }   // #146 date-aware cutoff
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			double tick = orderTick();
			int pos = StrategyInfo.MarketPosition;
			DateTime dayNow = GlobexDate(Bars.Time[0]);
			if (dayNow != m_orderDay) { m_orderDay = dayNow; m_resting.Filled = false; m_resting.On = false; m_resting.PrevPosition = m_resting.FillAnchor = m_restAnchor = m_resting.SeenEntries = 0; }
			TimeSpan todNow = ToEastern(Bars.Time[0]).TimeOfDay;
			bool window = IsRth() && todNow >= Cfg.firstEntry && todNow <= Cfg.lastEntry && !gxPastFlatCutoff(-1);
			ERestStep step = m_resting.Step(m_restAnchor, window);
			if (pos != 0)
			{
				if ((mustFlatten() || flatByEarlyCloseDue(-1))) { if (pos > 0) m_lx.Send(); else m_sx.Send(); return; }
				if (pos > 0) { m_lxStp.Send(m_stop); m_lxLmt.Send(m_target); } else { m_sxStp.Send(m_stop); m_sxLmt.Send(m_target); }
				return;
			}
			if (step == ERestStep.Resend)
			{
				if (m_restBuy) { (entryOpen() ? m_leLmt : null)?.Send(m_restPx, m_restQty); m_lxStp.Send(m_stop); }
				else { (entryOpen() ? m_seLmt : null)?.Send(m_restPx, m_restQty); m_sxStp.Send(m_stop); }
			}
			if (!takeNative()) return;
			double c = BarsOfData(2).Close[0];
			double k = 2.0 / (Cfg.emaLength + 1);
			m_ema = double.IsNaN(m_ema) ? c : m_ema + k * (c - m_ema); m_emaBars++;
			int prevSide = m_side, prevRun = m_sideRun;              // side state up to the previous 30-minute bar
			int s = Math.Sign(c - m_ema);
			m_sideRun = s != 0 && s == m_side ? m_sideRun + 1 : 1; m_side = s;
			DateTime day = GlobexDate(Bars.Time[0]);
			bool resetVwap = VwapSlot == EVwapSlot.Week
				? day.AddDays(-(((int)day.DayOfWeek + 6) % 7)) != m_vwapDay
				: day != m_vwapDay;
			if (resetVwap) { m_vwapDay = VwapSlot == EVwapSlot.Week ? day.AddDays(-(((int)day.DayOfWeek + 6) % 7)) : day; m_vwap.Clear(); }
			if (Vwap1Active) m_vwap.Add(CurrentVwap1);
			TimeSpan tod = ToEastern(Bars.Time[0]).TimeOfDay;
			if (!IsRth() || tod < Cfg.firstEntry || tod > Cfg.lastEntry || m_emaBars < Cfg.emaLength || rollOn(1)) return;
			if (m_vwap.Count <= Cfg.slopeBars || DailyContext == null || !DailyContext.Valid) return;
			int side = prevRun >= Cfg.sideBars ? prevSide : 0;                                      // side established BEFORE this bar
			if (side == 0 || !(BarsOfData(2).Low[0] <= m_ema && BarsOfData(2).High[0] >= m_ema)) return;   // touch
			double vw = m_vwap[m_vwap.Count - 1], slope = vw - m_vwap[m_vwap.Count - 1 - Cfg.slopeBars];
			double atr = averageTrueRange(Bars, Cfg.atrLength);
			if (!(atr > 0) || Math.Sign(slope) != side || Math.Abs(slope) < slopeMin() * atr || Math.Sign(c - vw) != side) return;
			double entry = roundPx(EPriceRole.LimitEntry, side > 0, m_ema);   // GX spec rev 1.4 §4.14.4 step 1: the EMA limit the harder way (buy down, sell up; was the nearest tick)
			int anchor = (int)Math.Round(entry / tick);
			if (m_resting.Filled && m_resting.FillAnchor == anchor) return;          // one fill of this limit per day
			double stop = widen(side > 0, entry, entry - side * bracketFrac() * DailyContext.Atr20d);   // steps 2-4: the bracket d = max(bracketFrac x ATR20d, cost floor), rounded; NaN when refused (was the 'bracket 0 ticks' skip)
			if (double.IsNaN(stop)) return;
			double d = Math.Abs(entry - stop);
			int q = proposeSize(side, entry, m_structural, stop);   // #159 / T-SR2: the shared sizer (arms M-PORT); 0 logs "size 0 (<cap>)". Also sizes a limit the cutoff holds back, so its later resend carries q; step 6: the rounded stops
			if (q < 1) { if (journalOn()) trace(ETraceLevel.Journal, $"DV-15 {Bars.Time[0]:yyyy-MM-dd HH:mm} skip: bracket {d / tick:F0} ticks, sizer q 0"); return; }
			m_stop = stop; m_target = roundPx(EPriceRole.Target, side > 0, entry + side * d);      // 1:1 bracket; step 5: away from the entry
			m_restPx = entry; m_restBuy = side > 0; m_resting.On = true; m_restQty = q; m_restAnchor = anchor;
			if (side > 0) { (entryOpen() ? m_leLmt : null)?.Send(entry, q); m_lxStp.Send(m_stop); }
			else { (entryOpen() ? m_seLmt : null)?.Send(entry, q); m_sxStp.Send(m_stop); }
			if (journalOn()) logSignal("DV-15", side, entry, m_stop, new Dictionary<string, string> { { "vwap", vw.ToString("F2") }, { "slope", slope.ToString("F2") } }, true);
		}

		private int floorTicks()
		{
			return optionalCostFloor(1);   // T-C2/T-C3: Ettienne 2026-12-20 (all signals): no cost row = one Warning, floor 0, stop unchanged; any other unknown floor: Error + throw unknown-field:cost (no return-1 fallback)
		}
		/// <summary>GX spec rev 1.4 §4.14.4 steps 2-4 (§4.14.8 item 4, own-send study): the structural stop rounded away from the entry (Stop role, orderTick()),
		/// widened to the cost floor and re-rounded, then stopsOk on both. A failing plan returns NaN, which is never sized or sent.</summary>
		private double widen(bool buy, double entry, double stop)
		{
			int ticks = floorTicks();
			double tick = orderTick();
			double structural = roundPx(EPriceRole.Stop, buy, stop);   // step 2
			double floor = ticks * tick, widened = structural;
			if (buy && entry - structural < floor) widened = entry - floor;
			if (!buy && structural - entry < floor) widened = entry + floor;
			widened = roundPx(EPriceRole.Stop, buy, widened);   // step 3: the widened stop re-rounded
			return stopsOk(buy, entry, structural, widened) ? widened : double.NaN;   // step 4
		}
		// GX spec rev 1.4 §4.14.4 step 2: the rounded structural stop of the last plan; the sizing call passes it to proposeSize with the rounded widened stop.
		private double m_structural = double.NaN;
		/// <summary>GX spec rev 1.4 §4.14.4 step 4: StopOk on the rounded structural stop and the rounded widened stop, before proposeSize. A failure is the
		/// stop-beyond-entry skip (rate-limited Info line with the rule and risk$/ct). Records the structural stop for the sizing call.</summary>
		private bool stopsOk(bool buy, double entry, double structural, double widened)
		{
			double tick = orderTick();
			m_structural = structural;
			if (stopOk(buy, entry, structural, tick) && stopOk(buy, entry, widened, tick)) return true;
			double bpvS = double.NaN; try { bpvS = Bars.Info.BigPointValue; } catch (Exception) { }
			string rule = !stopOk(buy, entry, structural, tick) ? "structural" : "widened";   // the check that failed (the structural one is checked first)
			logSkip("stop-beyond-entry", "side(" + (buy ? 1 : -1) + ") entry(" + pxText(entry) + ") structuralStop(" + pxText(structural) + ") widenedStop(" + pxText(widened) + ") tick(" + pxText(tick)
				+ ") rule(StopOk on the rounded " + rule + " stop: at least 1 tick beyond the entry, tolerance 1e-6 x tick) risk$/ct(" + riskCt(buy, entry, widened, bpvS) + ") structuralRisk$/ct(" + riskCt(buy, entry, structural, bpvS) + ")");
			return false;
		}
		/// <summary>GX spec rev 1.4 §4.14.4 step 4: the stop is at least 1 tick beyond the planned entry; tick-relative tolerance 1e-6 x tick, exact on grid prices for any tick size.</summary>
		private static bool stopOk(bool buy, double entry, double stop, double tick)
		{
			if (double.IsNaN(entry) || double.IsNaN(stop)) return false;
			double tol = 1e-6 * tick;
			return buy ? stop <= entry - tick + tol : stop >= entry + tick - tol;
		}
		/// <summary>Skip-log rule (Ettienne): risk$/ct at a rounded stop, or n/a with the reason when it cannot be computed.</summary>
		private static string riskCt(bool buy, double entry, double stop, double bpv)
		{
			if (double.IsNaN(entry) || double.IsInfinity(entry)) return "n/a: no entry price";
			if (double.IsNaN(stop) || double.IsInfinity(stop)) return "n/a: no stop";
			if (!(buy ? entry - stop > 0 : stop - entry > 0)) return "n/a: stop on or across the entry";
			if (!(bpv > 0)) return "n/a: no big point value";
			return pxText(Math.Abs(entry - stop) * bpv);
		}
		private static string pxText(double v) { return v.ToString("0.##########", System.Globalization.CultureInfo.InvariantCulture); }
	}
}
