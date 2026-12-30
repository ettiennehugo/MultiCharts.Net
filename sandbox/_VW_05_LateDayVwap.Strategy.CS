// ## 1. Identity
// Catalogue ID: VW-05
// ID mapping: VW-05 → _VW_05_LateDayVwap.Strategy.CS (class _VW_05_LateDayVwap). LateDayVwap names the late-day VWAP continuation.
// Name: Late-day VWAP
// Header version: 1
// Rules version: catalogue v2.7 v1 15:00 arm, as implemented by docs/engines-manual.md §3.7 (example 14)
// Study class: _VW_05_LateDayVwap
// File: sandbox/_VW_05_LateDayVwap.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/trading-idea-catalogue.md, heading "VW-05 · Late-day continuation". The code is engines-manual example 14.
// Taken from the source: at 15:00, if the sign of price minus the prior RTH close equals the sign of price minus session VWAP, enter that way. Exit at 15:55. Stop 1 × ATR of the 30-minute stream.
// Research assumption: this is the 15:00 arm. The catalogue sweep also names 14:30 and 15:30, and the merged A2-06 rule is the A206At1529 input. ATR length defaults to 14. Owner 2026-11-15 made that length an input. A roll day does not trade, because the prior close is the old contract.
//
// ## 3. Hypothesis
// Mechanism: the rest of the day and the VWAP side agree when late rebalancing and VWAP-benchmarked flow are pushing the same way into the close. Published intraday-momentum results were fragile out of sample. This file does not claim they survived.
// Link: specs/trading-idea-catalogue.md, heading "VW-05 · Late-day continuation: VWAP side × rest-of-day return"
//
// ## 4. Trade walkthrough
// Trigger: the 1-minute bar that closes at 15:00 ET, when the close is on the same side of the prior RTH close and of the session VWAP.
// Management: the stop stays one ATR(14) of the 30-minute bars away from the signal close, floored at 14 ticks.
// Exit: the stop, or a market flatten at 15:55 ET (or five minutes before an early close when that is earlier).
//
// ## 5. Timing
// Signal evaluated: closed bar only, after base.CalcBar. ATR uses closed Data2 bars. Session VWAP is the closed-bar slot.
// Order sent: MarketNextBar VW05LE or VW05SE. Stop VW05LS or VW05SS is sent while the position is open. Flat is MarketNextBar VW05LX or VW05SX.
// Can fill: the next bar. The stop starts after the fill bar.
//
// ## 6. Position and re-entry
// Position: flat or one. No scale-in.
// Re-entry: one decision per Globex day. The day is marked done even when the signs disagree.
// Same session after a stop: no. The entry clock has passed.
//
// ## 7. Instruments
// Typical: ES, NQ and ZN. This file is written for @ES.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute. Data2 = 30-minute.
// Data1: @ES 1-minute, 24h Globex, dxFeed continuous unadjusted. Session VWAP is slot 1 on Data1.
// Data2: @ES 30-minute, same symbol and session. HtfStreams is { 2 }.
// Further series: Not applicable
// Warmup: a prior RTH close on the session object, an active session VWAP, and 16 closed 30-minute bars for ATR.
// Tests use data through 2024-12-31 only.
//
// ## 9. Entry and filters
// All of these must be true: flat; the bar closes at 15:00 and before the flat; the day has not been decided; not a roll day; the prior RTH close and the session VWAP are available; the two signs are equal and not zero; ATR is available; the widened stop fits the 1% budget.
// Skip when: the signs disagree or one is zero (logSignal false); the budget fails; a roll day (no line, the day is marked done).
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = min(qA, qR, qV) (programme overview §7.8.1), or FixedContracts in the mechanics mode (section 17). Every entry order sends q; GX plans q lots.
// Risk limit: qR keeps q x the stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a rate-limited "size 0 (<cap>)" line, never a forced 1.
// Size is never shrunk to fit a stop: yes.
//
// ## 11. Orders, execution, and costs
// Entry order: MarketNextBar VW05LE or VW05SE.
// Exit orders: Stop VW05LS / VW05SS; MarketNextBar VW05LX / VW05SX.
// Fill assumption: next bar's open. The stop starts on the bar after the fill.
// Costs: the example assumes the ES research round trip of $17.00 ($2.25 commission and $6.25 slippage per side) set in MultiCharts, not in this file. Not yet verified
//
// ## 12. Trade management
// While open: the stop is re-sent at the price stored at the signal.
//
// ## 13. Exits
// Hard stop: signal close ± max(ATR(14) of the 30-minute bars, 14 ticks).
// Target: Not applicable
// Time exit: 15:55 ET, earlier on a CME early close.
// Invalidation: a roll day does not enter. A zero sign does not enter.
//
// ## 14. Regimes
// Suitable: a day whose 15:00 price agrees with both the rest-of-day move and the session VWAP.
// Unsuitable: a mixed sign, a flat comparison, and a roll day. The A2-06 slope filter is not applied.
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase
// Engines enabled: M-MTF on Data2. The session VWAP slot is on the base.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, contract years 2000-2035, RollTableFromProfile; Off on a non-futures symbol). Vwap1Type = Session and Vwap1DataStream = 1, set in code. StartCalc throws if Vwap1Type is not Session. HtfStreams = { 2 }.
//
// ## 16. Pitfalls
// Lookahead: the prior close is the session object's prior RTH close, VWAP is the closed slot, and ATR uses HtfClosedBar.
// Repaint: Not applicable
// Survivorship: Not applicable
// Rolls: Table (CME roll-date table). The splice day is marked done and does not trade.
// Data quality: the entry test is an exact 15:00 clock match. A missing bar skips the day. Not yet verified on a chart.
// Other: the v1 kill in the catalogue applies to this 15:00 arm. A2-06 is a different rule and is not this file.
//
// ## 17. Parameters
// Input: Entry
// Purpose: which late-day entry to run
// Default: At1500 — the v1 sign rule at 15:00, exit 15:55, stop ATR(14) of the 30-minute stream. This is the previous trade list.
// Units: Not applicable
// Range: At1500, At1430, At1530, A206At1529. Any other value throws in StartCalc.
// Effect: At1430 and At1530 use the same sign rule and the same 15:55 exit. A206At1529 signals on the 15:29 bar (fill at the 15:30 open), needs rest-of-day sign, VWAP sign and a positive 60-minute VWAP slope to agree, skips when |rest-of-day| is under 0.5 × ATR20d, exits at 15:59, and stops at ATR(14) of 5-minute buckets built from Data1.
// Interactions: A206At1529 turns M-DAILY on. σ_daily is ATR20d. That substitution is an assumption.
// Fixed or research-tuned: fixed default. The other members are the catalogue clocks and the A2-06 rule.
// Input: AtrLength
// Purpose: true-range length for the 30-minute stop, and for the 5-minute buckets on the A2-06 arm
// Default: 14 — the previous value. Owner 2026-11-15. This is the previous trade list.
// Units: bars
// Range: an integer of at least 1. StartCalc throws otherwise.
// Effect: a longer length smooths the stop. The ROD-only and EMA-side controls are not inputs.
// Interactions: Entry. A206At1529 uses the same length on 5-minute buckets built from Data1.
// Fixed or research-tuned: fixed default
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
// Uncertainty: no run yet; the 15:00 arm only; ATR length 14 on the 30-minute stream; the fill bar is unprotected; the holdout still sealed.
// No automatic retune. No autonomous live trading. A later parameter change is a new set, written offline.
//
// ## 21. Log diagnostics
// journalArm name: VW05LE or VW05SE
// logSignal tag: VW-05
// Skip / flatten lines: logSignal false when the signs disagree; "VW-05" plus "skip: stop" when the budget fails.
// How to turn logging on: engines manual §1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: the study's code identifiers are the public class, its constructor, and the ArgumentException text that names the class. A _TestNN slot renames those to _TestNN. Order names and journal tags stay.
// Convention: fixed example settings stay in the protected config class, the same shape as the engines-manual example. A multi-value choice this file exposes is a nested public enum on its own [Input]. Catalogue arms the example does not code are not added here.
// Entry defaults to At1500 and AtrLength defaults to 14, the previous trade list. A206 uses ATR20d as σ_daily and a 5-minute ATR of AtrLength built from Data1, because Data2 is 30-minute. The ROD-only and EMA-side controls are not coded.
using System;
using System.Collections.Generic;
using PowerLanguage.Function;

namespace PowerLanguage.Strategy
{
	public class _VW_05_LateDayVwap : _VolumeProfileFuturesBase
	{
		/// <summary>Entry clock. At1500 is the current v1 arm. At1430 and At1530 use that same sign rule. A206At1529 is the merged A2-06 rule (signal on the 15:29 bar, fill at the 15:30 open).</summary>
		public enum EEntry { At1500, At1430, At1530, A206At1529 }

		[Input] public EEntry Entry { get; set; }
		/// <summary>ATR length. Default 14 is the previous trade list. Owner 2026-11-15. Used by the 30-minute stop and by the A2-06 5-minute buckets.</summary>
		[Input] public int AtrLength { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		protected sealed class Vw05Config
		{
			public TimeSpan entryAt = new TimeSpan(15, 0, 0), flat = new TimeSpan(15, 55, 0);
			public TimeSpan halfDayExitBefore = new TimeSpan(0, 5, 0);
			// AtrLength is the ATR length. It is an input, default 14.
		}
		protected Vw05Config Cfg { get; } = new Vw05Config();

		private IOrderMarket m_le, m_se, m_lx, m_sx;
		private IOrderPriced m_lxStp, m_sxStp;
		private double m_stop = double.NaN;
		private DateTime m_tradedDay = DateTime.MinValue;
		private readonly List<double> m_vwap = new List<double>();

		public _VW_05_LateDayVwap(object _ctx) : base(_ctx) { SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault; Entry = EEntry.At1500; AtrLength = 14; }

		private TimeSpan entryAt()
		{
			if (Entry == EEntry.At1430) return new TimeSpan(14, 30, 0);
			if (Entry == EEntry.At1530) return new TimeSpan(15, 30, 0);
			if (Entry == EEntry.A206At1529) return new TimeSpan(15, 29, 0);
			return Cfg.entryAt;
		}

		private TimeSpan exitBase() { return Entry == EEntry.A206At1529 ? new TimeSpan(15, 59, 0) : Cfg.flat; }

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			// VWAP slot 1 = session VWAP on Data1. These VP-base settings are [Input]s on main: set them in code AND do not edit them in
			// the Format Signal dialog (see the F-VWAP pitfalls).
			Vwap1Type = EVwapType.Session; Vwap1DataStream = 1;
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "VW05LE", EOrderAction.Buy));
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "VW05SE", EOrderAction.SellShort));
			m_lx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "VW05LX", EOrderAction.Sell));
			m_sx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "VW05SX", EOrderAction.BuyToCover));
			m_lxStp = OrderCreator.Stop(new SOrderParameters(Contracts.Default, "VW05LS", EOrderAction.Sell, OrderExit.FromAll));
			m_sxStp = OrderCreator.Stop(new SOrderParameters(Contracts.Default, "VW05SS", EOrderAction.BuyToCover, OrderExit.FromAll));
		}

		/// <summary>Owner 2026-11-16: the 5-minute ATR reads AtrLength * 5 + 5 Data1 bars back (75 at 14), past MaxBarsBack 49, so it reads the engine ring (see ringAgo).</summary>
		private RingBar lbBar(int ago) { return ringAgo(1, ago); }

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			if (!Enum.IsDefined(typeof(EEntry), Entry)) throw new ArgumentException("_VW_05_LateDayVwap: Entry is not a defined EEntry");
			if (AtrLength < 1) throw new ArgumentException("_VW_05_LateDayVwap: AtrLength must be at least 1");
			HtfStreams = new[] { 2 };
			if (Entry == EEntry.A206At1529) NeedsDaily = true;   // σ_daily is ATR20d; see the header assumption
			DailyConfig.atrRestartOnRoll = false;   // owner 2026-11-16: carry the 20-day ATR over the roll (PR #46); used only when NeedsDaily is on
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc(); requireRing(1, AtrLength * 5 + 6, "VW-05 lookback");   // MaxBarsBack 49: deep Data1 lookback from the ring
			if (Vwap1Type != EVwapType.Session) throw new ArgumentException("_VW_05_LateDayVwap: Vwap1Type must be Session");
			m_stop = double.NaN; m_tradedDay = DateTime.MinValue;
		}

		// Coder 2026-11-22 (Analyst native retest of #152: entries filled after the flat-by cutoff): no entry order is sent on or after
		// the cutoff bar (session end minus 5 minutes, early-close aware) until 18:00 ET; an order sent on that bar would fill after the cutoff.
		private bool entryOpen() { return !gxPastFlatCutoff(-1); }   // #146 date-aware cutoff
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			DateTime day = GlobexDate(Bars.Time[0]);
			TimeSpan tod = ToEastern(Bars.Time[0]).TimeOfDay, flat = flatAt(day, exitBase());
			if (Vwap1Active && CurrentVwap1 > 0) { m_vwap.Add(CurrentVwap1); if (m_vwap.Count > 80) m_vwap.RemoveAt(0); }
			int pos = StrategyInfo.MarketPosition;
			if (pos != 0)
			{
				if (tod >= flat && tod < new TimeSpan(17, 0, 0)) { if (pos > 0) m_lx.Send(); else m_sx.Send(); return; }
				if (pos > 0) m_lxStp.Send(m_stop); else m_sxStp.Send(m_stop);
				return;
			}
			if (rollOn(1)) { m_tradedDay = day; return; }                         // prior close is the old contract on the splice day
			if (tod != entryAt() || m_tradedDay == day || tod >= flat) return;
			SessionStats s = Session;
			if (s == null || s.priorRthClose <= 0 || !Vwap1Active) return;
			double px = Bars.Close[0], vwap = CurrentVwap1;
			if (vwap <= 0) return;
			int a, b = Math.Sign(px - vwap);
			double tick = orderTick(), atr;
			if (Entry == EEntry.A206At1529)
			{
				double rod = px - s.priorRthClose;
				double sigma = DailyContext != null && DailyContext.Valid ? DailyContext.Atr20d : double.NaN;
				double slope = m_vwap.Count >= 61 ? vwap - m_vwap[m_vwap.Count - 61] : double.NaN;
				a = Math.Sign(rod);
				m_tradedDay = day;
				if (!(sigma > 0) || Math.Abs(rod) < 0.5 * sigma || double.IsNaN(slope) || a == 0 || a != b || a != Math.Sign(slope))
				{
					if (journalOn()) logSignal("VW-05", a, px, double.NaN, new Dictionary<string, string> { { "arm", "A206" }, { "vwapSide", b.ToString() } }, false);
					return;
				}
				atr = atr14Of5Minute();
			}
			else
			{
				a = Math.Sign(px - s.priorRthClose);
				m_tradedDay = day;
				if (a == 0 || a != b) { if (journalOn()) logSignal("VW-05", a, px, double.NaN, new Dictionary<string, string> { { "vwapSide", b.ToString() } }, false); return; }
				atr = atr30();
			}
			if (double.IsNaN(atr)) return;
			double stop = widen(a > 0, px, px - a * atr);   // floor rule; GX spec rev 1.4 §4.14.4 steps 2-4 (market entry at the close); NaN when refused
			if (double.IsNaN(stop)) return;
			double r = Math.Abs(px - stop);
			int q = entryOpen() ? proposeSize(a, px, m_structural, stop) : 0;   // #159 / T-SR2: the shared sizer (arms M-PORT); 0 logs "size 0 (<cap>)"; step 6: the rounded stops
			if (entryOpen() && q < 1) { if (journalOn()) trace(ETraceLevel.Journal, $"VW-05 {Bars.Time[0]:yyyy-MM-dd} skip: stop {r / tick:F0} ticks, sizer q 0"); return; }
			m_stop = stop;
			if (a > 0) { (entryOpen() ? m_le : null)?.Send(q); m_lxStp.Send(m_stop); } else { (entryOpen() ? m_se : null)?.Send(q); m_sxStp.Send(m_stop); }
			if (journalOn())
			{
				var ctx = new Dictionary<string, string> { { "vwap", vwap.ToString("F2") }, { "priorClose", s.priorRthClose.ToString("F2") }, { "atr30", atr.ToString("F2") } };
				journalArm(a > 0 ? "VW05LE" : "VW05SE", px, m_stop, double.NaN, ctx);
				logSignal("VW-05", a, px, m_stop, ctx, true);
			}
		}

		private double atr30()
		{
			if (!IsExist(2)) { logMissingData("Data2"); return double.NaN; }
			int n = AtrLength;
			if (BarsOfData(2).CurrentBar < n + 2) return double.NaN;
			double sum = 0;
			for (int k = 0; k < n; k++)
			{
				DateTime t; double o, h, l, c, v, o1, h1, l1, pc, v1;
				HtfClosedBar(2, k, out t, out o, out h, out l, out c, out v);
				HtfClosedBar(2, k + 1, out t, out o1, out h1, out l1, out pc, out v1);
				sum += Math.Max(h, pc) - Math.Min(l, pc);
			}
			return sum / n;
		}

		/// <summary>ATR(14) of 5-minute buckets built from Data1. Used by the A2-06 arm because Data2 is 30-minute. ASSUMPTION: σ_daily for that arm is ATR20d, and these buckets stand in for a 5-minute stream.</summary>
		private double atr14Of5Minute()
		{
			int n = AtrLength; const int w = 5;
			if (Bars.CurrentBar <= n * w) return double.NaN;
			double sum = 0, prevClose = double.NaN;
			for (int k = n - 1; k >= 0; k--)
			{
				int begin = k * w;
				double h = double.MinValue, l = double.MaxValue, c = lbBar(begin).c;
				for (int j = 0; j < w; j++)
				{
					h = Math.Max(h, lbBar(begin + j).h);
					l = Math.Min(l, lbBar(begin + j).l);
				}
				double pc = k == n - 1 ? lbBar(begin + w).c : prevClose;
				sum += Math.Max(h - l, Math.Max(Math.Abs(h - pc), Math.Abs(l - pc)));
				prevClose = c;
			}
			return sum / n;
		}


		private TimeSpan flatAt(DateTime day, TimeSpan exitAt)
		{
			_CmeHolidays.Rules.Day cme = _CmeHolidays.Rules.Get(day);
			TimeSpan f = exitAt;
			if (cme.RthCloseEt.HasValue && cme.RthCloseEt.Value - Cfg.halfDayExitBefore < f) f = cme.RthCloseEt.Value - Cfg.halfDayExitBefore;
			return f;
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
