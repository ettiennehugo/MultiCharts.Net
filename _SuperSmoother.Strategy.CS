using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using ATCenterProxy.interop;
using PowerLanguage.Function;
using PowerLanguage.Indicator;

namespace PowerLanguage.Strategy
{
	public class _SuperSmoother : _CustomSignal
	{
		//constants:
		public const int DEFAULT_PERIOD = 50;
		public const int DEFAULT_ADV_DATA_STREAM = 2;   //pr191-sizing-followup §3.3 (Ettienne 2026-12-08 Q2): no daily series today: the chart adds a daily Data2 of the traded instrument for ADV20
		public const double DEFAULT_MIN_STOP_ATR_MULT = 1.0;   //RB-48 (Ettienne 2026-12-03)
		public const int MIN_STOP_ATR_LENGTH = 14;

		//properties:
		[Input] public int Period { get; set; }
		[Input] public double MinStopAtrMult { get; set; }   //RB-48: floor on the stop distance, as a multiple of ATR(14); default 1.0
		// ## 17. Parameters (pr191-sizing-followup rev 2.1: the #159 shared sizer inputs)
		// Input: SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream
		// Purpose: the #159 shared sizer (programme overview §7.8.1): q = min(qA, qR, qV), or FixedContracts in the mechanics mode.
		// Default: ThreeCap; AllocationPct 0 = class default (0.5 future, 0.3 stock / ETF / spot FX / crypto); RiskPct 0.01; MaxAdvPct 0.2; FixedContracts 2; AdvDataStream 2
		// Units: fraction of equity, 0 to 1 with 1 = 100% (AllocationPct, RiskPct), fraction of ADV20, 0 to 1 (MaxAdvPct), contracts or shares (FixedContracts), a Data index (AdvDataStream).
		// Range: 0 < AllocationPct <= 1, 0 < RiskPct <= 0.01, 0 < MaxAdvPct <= 1 (an invalid value logs a Warning and uses the default); FixedContracts >= 1.
		// Effect: sets the entry size. ThreeCap stops at StartCalc with an Error when AdvDataStream is 0, not a 1-day series or Data1, or when a future has no margin row.
		// Required chart data: a separate DAILY series (1-day bars) of the traded instrument at Data2. ThreeCap needs it for ADV20; without it, or if it is not 1-day, the study stops at StartCalc with SIZE Error.
		// Interactions: in Portfolio Trader the caps use the book equity pm.book and the MM may lower or deny q (M-PORT); AbsoluteSize > 0 (where it exists) overrides the sizer.
		// Fixed or research-tuned: fixed (FixedContracts is for mechanics tests only)
		// Input: MinStopAtrMult
		// Purpose: floor on the sizing stop distance, × ATR(14) (RB-48). Default 1.0. The sizing stop is close ∓ max(|close-MA|, MinStopAtrMult×ATR(14)); no stop order is sent.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }
		[Input] public bool EnableLong { get; set; }
		[Input] public bool EnableShort { get; set; }

		//attributes:
		private PowerLanguage.Function._EfficiencyRatio m_efficiencyRatio;
		private PowerLanguage.Function._SuperSmoother m_superSmoother;
		private PowerLanguage.Function._ATR m_minStopAtr;   //RB-48: ATR(14) floor for risk sizing
		private IOrderMarket m_le;
		private IOrderMarket m_se;
		private IOrderMarket m_lx;
		private IOrderMarket m_sx;

		public _SuperSmoother(object _ctx) : base(_ctx) { }

		protected override void Create()
		{
			base.Create();   //RB-18: initialise _CustomSignal state (holidays, profiles, journal, intraday state)
			//initialize input parameters
			Period = DEFAULT_PERIOD;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = DEFAULT_ADV_DATA_STREAM;   //#159 ThreeCap defaults (pr191-sizing-followup §3.1); AdvDataStream per §3.3 (Ettienne 2026-12-08 Q2)
			MinStopAtrMult = DEFAULT_MIN_STOP_ATR_MULT;
			EnableLong = true;
			EnableShort = true;

			//create functions used
			m_superSmoother = new PowerLanguage.Function._SuperSmoother(this);
			m_efficiencyRatio = new PowerLanguage.Function._EfficiencyRatio(this);
			m_minStopAtr = new PowerLanguage.Function._ATR(this);

			//create order types
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "SSLE", EOrderAction.Buy));
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "SSSE", EOrderAction.SellShort));
			m_lx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "SSLX", EOrderAction.Sell));
			m_sx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "SSSX", EOrderAction.BuyToCover));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   //#159: before base.StartCalc (validation and the loud failures run there)
			base.StartCalc();   //RB-18: initialise _CustomSignal state (holidays, profiles, journal, intraday state)
			//initialize functions used
			m_superSmoother.Length = Period;
			m_superSmoother.Instrument = Bars;
			m_efficiencyRatio.Length = Period;
			m_efficiencyRatio.Instrument = Bars;
			m_minStopAtr.Instrument = Bars;
			m_minStopAtr.Length = MIN_STOP_ATR_LENGTH;
		}

		protected override void CalcBar()
		{
			base.CalcBar();   //RB-18: initialise _CustomSignal state (holidays, profiles, journal, intraday state)
			switch (Environment.CalcReason)
			{
				case CalculationReason.Default:
					CalcBarDefault();
					break;
			}
		}

		protected void CalcBarDefault()
		{
			//prioritize signals with a higher efficiency ratio in portfolio trading
			//higher efficiency ratio means the price moves more smoothly
			if (Environment.ApplicationCode == EApplicationCode.Portfolio) MyPortfolioData["RotationalValue"] = m_efficiencyRatio.Value;
			
			//process the entry/exit logic
			calcBarEntry();	
			calcBarExit();
		}

		protected void calcBarEntry()
		{
			//determine whether we should send an entry order

			//pr191-sizing-followup §4.2: the #159 ThreeCap sizer on the RB-48 sizing distance max(|close-MA|, MinStopAtrMult×ATR(14)); a q of 0 is skipped (the sizer logs it).

			if (EnableLong && Bars.Close.CrossesOver(m_superSmoother[0], 1))
			{
				int size = sizeFromMinStop(m_superSmoother[0], +1);   //pr191-sizing-followup §4.2: #159 ThreeCap on the RB-48 sizing distance
				if (size > 0) m_le.Send(size);
			}
			else if (EnableShort && Bars.Close.CrossesUnder(m_superSmoother[0], 1))
			{
				int size = sizeFromMinStop(m_superSmoother[0], -1);   //pr191-sizing-followup §4.2: #159 ThreeCap on the RB-48 sizing distance
				if (size > 0) m_se.Send(size);
			}
		}

		protected void calcBarExit()
		{
			if (this.PositionSide > 0 && Bars.Close.CrossesUnder(m_superSmoother[0], 1))
				m_lx.Send();
			else if (this.PositionSide < 0 && Bars.Close.CrossesOver(m_superSmoother[0], 1))
				m_sx.Send();
		}

		/// <summary>pr191-sizing-followup §3.2 / §4.2: the #159 ThreeCap proposal. This signal sends no stop order (it exits on the signal),
		/// so the sizer's structural stop is the RB-48 sizing distance: stop = close ∓ max(|close-MA|, MinStopAtrMult×ATR(14)). Before ATR(14)
		/// is warm (or when the distance is not a positive finite number) the entry is skipped with the rate-limited "min stop ATR not ready"
		/// line; a q of 0 from the sizer writes its own rate-limited "size 0 (<cap>)" line.</summary>
		private int sizeFromMinStop(double ma, int side)
		{
			double close = Bars.Close[0];
			double atr = m_minStopAtr.Value;
			double dist = atrWarm(Bars.CurrentBar, MIN_STOP_ATR_LENGTH) ? minStopDistance(close, ma, atr, MinStopAtrMult) : 0;   //SS-OVF: ATR(14) is a seed-in-progress below bar 14
			if (!(dist > 0) || double.IsInfinity(dist))   //NaN-safe: a NaN close or MA fails here, not inside the sizer
			{
				logSkip("min stop ATR not ready", "close(" + close.ToString("0.####") + ") ma(" + ma.ToString("0.####") + ") atr(" + atr.ToString("0.####") + ") MinStopAtrMult(" + MinStopAtrMult.ToString("0.####") + ") CurrentBar(" + Bars.CurrentBar + ")");
				return 0;
			}
			return proposeSize(side, close, sizingStop(close, dist, side));
		}

		// <rb-pure> RB-48 (tests/RootStrategyTests extracts this region)
		/// <summary>RB-48: the stop distance is at least minStopAtrMult × ATR, so a cross (close ≈ MA) does not size off a near-zero risk.
		/// Returns 0 when the floor cannot be applied (ATR not ready, or a negative multiplier).</summary>
		public static double minStopDistance(double close, double ma, double atr, double minStopAtrMult)
		{
			if (double.IsNaN(atr) || double.IsInfinity(atr) || atr <= 0) return 0;
			if (double.IsNaN(minStopAtrMult) || minStopAtrMult < 0) return 0;
			return Math.Max(Math.Abs(close - ma), minStopAtrMult * atr);
		}

		/// <summary>pr191-sizing-followup §3.2: the sizing stop for the #159 sizer, close - dist for a long (side +1) and close + dist for a
		/// short (side -1), so the structural stop is on the loss side of the entry and proposeSize does not mark it Invalid.</summary>
		public static double sizingStop(double close, double dist, int side)
		{
			return side > 0 ? close - dist : close + dist;
		}


		// </rb-pure>
	}
}