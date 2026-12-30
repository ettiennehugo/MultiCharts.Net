// ## 1. Identity
// Catalogue ID: AV-08
// ID mapping: AV-08 → _AV_08_PeriodAvwapLayer.Strategy.CS (class _AV_08_PeriodAvwapLayer). PeriodAvwapLayer names the week and month VWAP layer.
// Name: Period AVWAP layer
// Header version: 1
// Rules version: catalogue v2.7 long WTD+MTD layer, as implemented by docs/engines-manual.md §3.6 (example 3)
// Study class: _AV_08_PeriodAvwapLayer
// File: sandbox/_AV_08_PeriodAvwapLayer.Strategy.CS
// Stage: sandbox
// Owner approval: Not yet verified
//
// ## 2. Provenance
// Source: specs/trading-idea-catalogue.md, heading "AV-08 · Week-open / month-open / quarter-open AVWAP as regime layer". The code is engines-manual example 3.
// Taken from the source: above the week VWAP and above the month VWAP allows a long. The layer is the filter. The host is not a catalogue rule.
// Research assumption: the host is a close above the prior 20-bar high between 09:45 and 15:00, with a 16-tick stop, so the layer has events to filter. The short side, the WTD-only arm and the MTD+QTD arm are not coded. A week or month that contains a roll turns the layer off until the next period, because the Week and Month VWAP slots do not reset at a roll.
//
// ## 3. Hypothesis
// Mechanism: week and month VWAP say which side has been paying up this period. The catalogue uses that only as a filter on other hosts. A result on the illustrative host is not a test of AV-08.
// Link: specs/trading-idea-catalogue.md, heading "AV-08 · Week-open / month-open / quarter-open AVWAP as regime layer"
//
// ## 4. Trade walkthrough
// Trigger: a 1-minute bar closes above the prior 20-bar high, inside 09:45–15:00 ET, and the close is above both the week VWAP and the month VWAP, and neither period contains a roll.
// Management: the stop stays 16 ticks under the signal close. Nothing else moves it.
// Exit: the stop, or a market flatten at 15:55 ET (or five minutes before an early close when that is earlier).
//
// ## 5. Timing
// Signal evaluated: closed bar only, after base.CalcBar. The VWAP slots include that closed bar.
// Order sent: MarketNextBar AV08LE. The stop is sent with it (AV08LS). The flat is MarketNextBar AV08LX.
// Can fill: the next bar. The stop is working on the fill bar because it is sent with the entry.
//
// ## 6. Position and re-entry
// Position: flat or one long. No scale-in and no short.
// Re-entry: a later host bar can enter again after the position is flat. There is no one-trade-per-day cap.
// Same session after a stop: yes, if a new host bar passes the layer.
//
// ## 7. Instruments
// Typical: a layer on any host. This file is written for @ES so the layer can be journaled.
// Validated: Not yet verified
//
// ## 8. Data
// Chart: Data1 = 1-minute.
// Data1: @ES 1-minute, 24h Globex, dxFeed continuous unadjusted.
// Data2: Not applicable
// Further series: Not applicable. Week and month VWAP are slots on Data1.
// Warmup: 20 bars for the host high, plus a week and a month of VWAP before those slots are active.
// Tests use data through 2024-12-31 only.
//
// ## 9. Entry and filters
// All of these must be true: flat; clock inside 09:45–15:00 and before the flat; close above the prior 20 highs; both VWAP slots active; close above both; the week and the month have not contained a roll; the 16-tick stop fits the 1% budget.
// Skip when: the layer is false (journaled with logSignal false); the budget fails.
// Entry cutoff: no entry order is sent when its fill bar would end within NoEntryMinutesBeforeFlat (default 25) minutes of the date-aware flat-by cutoff, or after it (catalogue 2.1, early closes included); evening-session entries are allowed.
//
// ## 10. Position sizing and risk
// Size: the #159 shared sizer q = min(qA, qR, qV) (programme overview §7.8.1), or FixedContracts in the mechanics mode (section 17). Every entry order sends q; GX plans q lots.
// Risk limit: qR keeps q x the stop distance x BigPointValue at or below RiskPct (default 0.01 = 1%) of equity (pm.book in Portfolio Trader); q < 1 skips with a rate-limited "size 0 (<cap>)" line, never a forced 1.
// Size is never shrunk to fit a stop: yes.
//
// ## 11. Orders, execution, and costs
// Entry order: MarketNextBar AV08LE.
// Exit orders: Stop AV08LS; MarketNextBar AV08LX.
// Fill assumption: next bar's open. The stop is sent on the signal bar.
// Costs: the example assumes the ES research round trip of $17.00 ($2.25 commission and $6.25 slippage per side) set in MultiCharts, not in this file. Not yet verified
//
// ## 12. Trade management
// While open: the stop is re-sent. The layer is not re-checked.
//
// ## 13. Exits
// Hard stop: signal close minus 16 ticks.
// Target: Not applicable
// Time exit: 15:55 ET, earlier on a CME early close.
// Invalidation: a roll makes the current week and month unclean, so later host bars do not enter.
//
// ## 14. Regimes
// Suitable: a week and month with price above both period VWAPs and no roll inside either period.
// Unsuitable: below either VWAP, a roll still inside the week or month, and the short side (not coded).
//
// ## 15. Dependencies
// Base class: _VolumeProfileFuturesBase
// Engines enabled: the base VWAP slots. No separate engine is switched on.
// Engine settings enabled: RollDetection = Table (the CME roll-date table from the Data1 profile, contract years 2000-2035, RollTableFromProfile; Off on a non-futures symbol). Vwap1Type = Week and Vwap2Type = Month on Data1, set in code. Vwap3Type = Disabled. Table is the roll source for resetPeriodSlotsOnRoll.
//
// ## 16. Pitfalls
// Lookahead: the host high excludes the current bar (High[1] through High[20]). VWAP is the closed-bar slot.
// Repaint: Not applicable
// Survivorship: Not applicable
// Rolls: RollDetection is Table. Owner 2026-11-15. With Reanchor false, a Table roll turns the layer off for the rest of that week or month. With Reanchor true, the Week and Month slots reset at that roll.
// Data quality: the week slot starts at the week's first bar. On a Globex chart that is Sunday 18:00, the same bar as the A2-07 anchor. Not yet verified on a chart.
// Other: the host is illustrative. Do not read its trades as an AV-08 result. G0-d still applies to an AVWAP level when this layer is later put on a real host.
//
// ## 17. Parameters
// Input: Layer
// Purpose: which period VWAPs must agree
// Default: WtdMtd — week and month. This is the previous trade list.
// Units: Not applicable
// Range: WtdMtd, WtdOnly, MtdQtd. StartCalc sets the VWAP slots from this value. Any other value throws.
// Effect: WtdOnly uses the week slot. MtdQtd uses month and quarter.
// Interactions: Side and Reanchor
// Fixed or research-tuned: fixed default. The other two are the catalogue sweep.
// Input: Side
// Purpose: which side of the layer the illustrative host may trade
// Default: LongOnly — close above the prior 20-bar high and above the layer. This is the previous trade list.
// Units: Not applicable
// Range: LongOnly, ShortOnly, Both. Any other value throws in StartCalc.
// Effect: a short is a close below the prior 20-bar low and below every selected VWAP
// Interactions: Layer
// Fixed or research-tuned: fixed default
// Input: Reanchor
// Purpose: reset Week, Month and Quarter VWAP slots at a roll instead of turning the layer off for the rest of that period
// Default: false — a roll makes that week or month unclean. This is the previous trade list.
// Units: Not applicable
// Range: false, true. True sets VwapConfig.resetPeriodSlotsOnRoll before StartCalc. Roll detection is Table.
// Effect: after a roll the slot starts again and the layer can trade
// Interactions: Layer
// Fixed or research-tuned: fixed default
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
// Uncertainty: no run yet; the host is illustrative; one layer arm; the roll-off choice; the holdout still sealed.
// No automatic retune. No autonomous live trading. A later parameter change is a new set, written offline.
//
// ## 21. Log diagnostics
// journalArm name: AV08LE
// logSignal tag: AV-08
// Skip / flatten lines: logSignal with the signal flag false when the layer blocks a host bar; "AV-08" plus "skip: risk budget" when the 16-tick stop is too wide for equity.
// How to turn logging on: engines manual §1.5 (TraceLevel Journal). Do not paste that section.
//
// ## 22. Notes
// Slot copy: the study's code identifiers are the public class, its constructor, and the ArgumentException text that names the class. A _TestNN slot renames those to _TestNN. Order names and journal tags stay.
// Convention: fixed example settings stay in the protected config class, the same shape as the engines-manual example. A multi-value choice this file exposes is a nested public enum on its own [Input]. Catalogue arms the example does not code are not added here.
// Layer, Side and Reanchor are inputs. Defaults are WtdMtd, LongOnly and false. Owner 2026-11-15: roll detection is Table, which can change which periods stay clean.
using System;
using System.Collections.Generic;
using PowerLanguage.Function;

namespace PowerLanguage.Strategy
{
	public class _AV_08_PeriodAvwapLayer : _VolumeProfileFuturesBase
	{
		/// <summary>Which period VWAPs the layer uses. WtdMtd is the current arm.</summary>
		public enum ELayer { WtdMtd, WtdOnly, MtdQtd }
		/// <summary>Which side of the layer may trade. LongOnly is the current arm. The host is the illustrative 20-bar extreme on that side.</summary>
		public enum ESide { LongOnly, ShortOnly, Both }

		[Input] public ELayer Layer { get; set; }
		[Input] public ESide Side { get; set; }
		/// <summary>When true, Week/Month/Quarter slots reset at a Table roll (VwapConfig.resetPeriodSlotsOnRoll) and the layer stays on. When false, a Table roll turns the layer off for the rest of that period.</summary>
		[Input] public bool Reanchor { get; set; }
		// #159 / T-SR2: the shared sizer's per-strategy Inputs (programme overview §7.8.1 item 9), passed to sizerNeeds in StartCalc.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

		protected sealed class Av08Config
		{
			public int hostLookback = 20;                       // illustrative host: close above the prior 20-bar high
			public TimeSpan from = new TimeSpan(9, 45, 0), to = new TimeSpan(15, 0, 0), flat = new TimeSpan(15, 55, 0);
			public TimeSpan halfDayExitBefore = new TimeSpan(0, 5, 0);   // early-close days: flat at RthCloseEt - 5 min
			public double stopTicks = 16;                       // illustrative host stop (>= the ES cost floor of 14 ticks)
		}
		protected Av08Config Cfg { get; } = new Av08Config();

		private IOrderMarket m_le, m_se, m_lx, m_sx;
		private IOrderPriced m_lxStp, m_sxStp;
		private DateTime m_lastRollDay = DateTime.MinValue;
		private double m_stop = double.NaN;

		// Owner 2026-11-22 22:50 CT: minutes before the flat-by cutoff with no new entries (header section 17). Default 25; 0 = off.
		[Input] public int NoEntryMinutesBeforeFlat { get; set; }
		public _AV_08_PeriodAvwapLayer(object _ctx) : base(_ctx) { NoEntryMinutesBeforeFlat = 25; SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = _PortSize.AdvDataStreamDefault; Layer = ELayer.WtdMtd; Side = ESide.LongOnly; Reanchor = false; }

		protected override void Create()
		{
			base.Create();
			RollDetection = ERollDetection.Table; RollTableFromProfile = true;
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "AV08LE", EOrderAction.Buy));
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "AV08SE", EOrderAction.SellShort));
			m_lx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "AV08LX", EOrderAction.Sell));
			m_sx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "AV08SX", EOrderAction.BuyToCover));
			m_lxStp = OrderCreator.Stop(new SOrderParameters(Contracts.Default, "AV08LS", EOrderAction.Sell, OrderExit.FromAll));
			m_sxStp = OrderCreator.Stop(new SOrderParameters(Contracts.Default, "AV08SS", EOrderAction.BuyToCover, OrderExit.FromAll));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   // #159: before base.StartCalc (validation and the loud failures run there)
			if (!isFuturesCategory(Bars.Info.Category)) RollDetection = ERollDetection.Off;
			if (!Enum.IsDefined(typeof(ELayer), Layer)) throw new ArgumentException("_AV_08_PeriodAvwapLayer: Layer is not a defined ELayer");
			if (!Enum.IsDefined(typeof(ESide), Side)) throw new ArgumentException("_AV_08_PeriodAvwapLayer: Side is not a defined ESide");
			VwapConfig.resetPeriodSlotsOnRoll = Reanchor;
			Vwap1DataStream = 1; Vwap2DataStream = 1; Vwap3DataStream = 1;
			if (Layer == ELayer.WtdOnly) { Vwap1Type = EVwapType.Week; Vwap2Type = EVwapType.Disabled; Vwap3Type = EVwapType.Disabled; }
			else if (Layer == ELayer.MtdQtd) { Vwap1Type = EVwapType.Disabled; Vwap2Type = EVwapType.Month; Vwap3Type = EVwapType.Quarter; }
			else { Vwap1Type = EVwapType.Week; Vwap2Type = EVwapType.Month; Vwap3Type = EVwapType.Disabled; }
			DvpConfig.journalFits = DvpConfig.journalRails = traceOn(ETraceLevel.Verbose);   /* Coder 2026-11-22 (Analyst #152 retest: MT-07 wrote 1.42M DVP FIT/RAIL lines): the per-bar DVP journals are Verbose, not Journal */ base.StartCalc();
			m_lastRollDay = DateTime.MinValue; m_stop = double.NaN;
		}

		// Coder 2026-11-22 (Analyst native retest of #152: entries filled after the flat-by cutoff): no entry order is sent on or after
		// the cutoff bar (session end minus 5 minutes, early-close aware) until 18:00 ET; an order sent on that bar would fill after the cutoff.
		// Coder 2026-11-22 (owner 22:50 CT): catalogue 2.1 "no new entries after 15:30" as the NoEntryMinutesBeforeFlat input (default 25; 0 = off).
		private bool entryOpen() { return !gxPastFlatCutoff(-1, NoEntryMinutesBeforeFlat); }   // #146 date-aware cutoff
		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close) return;
			DateTime t = Bars.Time[0], day = GlobexDate(t);
			TimeSpan tod = ToEastern(t).TimeOfDay;
			if (rollOn(1)) m_lastRollDay = day;
			int pos = StrategyInfo.MarketPosition;
			TimeSpan flat = flatAt(day);

			if (pos > 0)
			{
				if (tod >= flat && tod < new TimeSpan(17, 0, 0)) m_lx.Send();
				else if (!double.IsNaN(m_stop)) m_lxStp.Send(m_stop);
				return;
			}
			if (pos < 0)
			{
				if (tod >= flat && tod < new TimeSpan(17, 0, 0)) m_sx.Send();
				else if (!double.IsNaN(m_stop)) m_sxStp.Send(m_stop);
				return;
			}
			if (tod < Cfg.from || tod >= Cfg.to || tod >= flat || Bars.CurrentBar <= Cfg.hostLookback + 1) return;

			double wtd = CurrentVwap1, mtd = CurrentVwap2, qtd = CurrentVwap3, c = Bars.Close[0];
			DateTime weekStart = day.AddDays(-(((int)day.DayOfWeek + 6) % 7));
			DateTime monthStart = new DateTime(day.Year, day.Month, 1);
			int qm = ((day.Month - 1) / 3) * 3 + 1;
			DateTime quarterStart = new DateTime(day.Year, qm, 1);
			bool wtdOn = Layer != ELayer.MtdQtd, mtdOn = Layer != ELayer.WtdOnly, qtdOn = Layer == ELayer.MtdQtd;
			bool wtdClean = Reanchor || m_lastRollDay < weekStart;
			bool mtdClean = Reanchor || m_lastRollDay < monthStart;
			bool qtdClean = Reanchor || m_lastRollDay < quarterStart;
			bool active = (!wtdOn || (Vwap1Active && wtdClean)) && (!mtdOn || (Vwap2Active && mtdClean)) && (!qtdOn || (Vwap3Active && qtdClean));
			bool above = (!wtdOn || c > wtd) && (!mtdOn || c > mtd) && (!qtdOn || c > qtd);
			bool below = (!wtdOn || c < wtd) && (!mtdOn || c < mtd) && (!qtdOn || c < qtd);
			int side = 0;
			if (active && above && Side != ESide.ShortOnly) side = +1;
			else if (active && below && Side != ESide.LongOnly) side = -1;

			double hh = double.MinValue, ll = double.MaxValue;
			for (int i = 1; i <= Cfg.hostLookback; i++) { hh = Math.Max(hh, Bars.High[i]); ll = Math.Min(ll, Bars.Low[i]); }
			bool hostLong = c > hh, hostShort = c < ll;
			if (side > 0 && !hostLong) side = 0;
			if (side < 0 && !hostShort) side = 0;
			if (!hostLong && !(hostShort && Side != ESide.LongOnly)) return;

			var ctx = new Dictionary<string, string> { { "layer", Layer.ToString() }, { "wtd", wtd.ToString("F2") }, { "mtd", mtd.ToString("F2") }, { "qtd", qtd.ToString("F2") },
				{ "wtdClean", wtdClean.ToString() }, { "mtdClean", mtdClean.ToString() }, { "reanchor", Reanchor.ToString() } };
			if (side == 0) { if (journalOn()) logSignal("AV-08", hostShort ? -1 : +1, c, double.NaN, ctx, false); return; }
			double structural = roundPx(EPriceRole.Stop, side > 0, c - side * Cfg.stopTicks * orderTick());   // GX spec rev 1.4 §4.14.4 step 2: StopTicks from the close, rounded away from it (no cost floor, unchanged; market entry at the close)
			if (!stopsOk(side > 0, c, structural, structural)) return;   // step 4 (stop-beyond-entry line with the rule and risk$/ct)
			m_stop = structural;
			int q = entryOpen() ? proposeSize(side, c, m_structural, m_stop) : 0;   // #159 / T-SR2: the shared sizer (arms M-PORT); 0 logs "size 0 (<cap>)"; step 6: the rounded stops
			if (entryOpen() && q < 1)
			{
				if (journalOn()) { trace(ETraceLevel.Journal, $"AV-08 {t:yyyy-MM-dd HH:mm} skip: sizer q 0"); logSignal("AV-08", side, c, m_stop, ctx, false); }
				m_stop = double.NaN; return;
			}
			if (journalOn()) { journalArm(side > 0 ? "AV08LE" : "AV08SE", c, m_stop, double.NaN, ctx); logSignal("AV-08", side, c, m_stop, ctx, true); }
			if (side > 0) { (entryOpen() ? m_le : null)?.Send(q); m_lxStp.Send(m_stop); }
			else { (entryOpen() ? m_se : null)?.Send(q); m_sxStp.Send(m_stop); }
		}

		/// <summary>Flat time for a Globex day: Cfg.flat, or on a CME early-close day RthCloseEt - halfDayExitBefore if earlier
		/// (_CmeHolidays.Rules.Get(day).RthCloseEt; same rule as A263Config.halfDayExitBefore).</summary>
		private TimeSpan flatAt(DateTime day)
		{
			_CmeHolidays.Rules.Day cme = _CmeHolidays.Rules.Get(day);
			TimeSpan f = Cfg.flat;
			if (cme.RthCloseEt.HasValue && cme.RthCloseEt.Value - Cfg.halfDayExitBefore < f) f = cme.RthCloseEt.Value - Cfg.halfDayExitBefore;
			return f;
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
