using System;
using System.Drawing;
using System.Linq;
using PowerLanguage.Function;
using ATCenterProxy.interop;
using PowerLanguage.Indicator;

namespace PowerLanguage.Strategy
{
	public class _AdaptiveSuperSmootherCross : _CustomSignal
	{
		//constants
		public const double DEFAULT_MAX_RISK_EQUITY_PER_POS_PERCENT = 0.01d;

		//inputs
		[Input] public int FastMinPeriod { get; set; }
		[Input] public int FastMaxPeriod { get; set; }
		[Input] public int SlowMinPeriod { get; set; }
		[Input] public int SlowMaxPeriod { get; set; }
		[Input] public int EfficiencyRatioPeriod { get; set; }
		[Input] public bool RiskBasedPositionSizing { get; set; }
		[Input] public double MaxRiskEquityPerPosPercent { get; set; }
		[Input] public bool EnableLong { get; set; }
		[Input] public bool EnableShort { get; set; }
		[Input] public bool EnableExit { get; set; }

		//properties
		private PowerLanguage.Function._AdaptiveSuperSmoother m_fastAdaptiveSuperSmoother;
		private PowerLanguage.Function._AdaptiveSuperSmoother m_slowAdaptiveSuperSmoother;
		private IOrderMarket m_le;
		private IOrderMarket m_lx;
		private IOrderMarket m_se;
		private IOrderMarket m_sx;

		//attributes


		//interface methods
		public _AdaptiveSuperSmootherCross(object _ctx) : base(_ctx) { }

		protected override void Create()
		{
			base.Create();   //RB-18: initialise _CustomSignal state (holidays, profiles, journal, intraday state)
			FastMinPeriod = PowerLanguage.Function._AdaptiveSuperSmoother.DEFAULT_FAST_PERIOD;
			FastMaxPeriod = PowerLanguage.Function._AdaptiveSuperSmoother.DEFAULT_SLOW_PERIOD;
			SlowMinPeriod = FastMaxPeriod + 1;
			SlowMaxPeriod = PowerLanguage.Function._AdaptiveSuperSmoother.DEFAULT_SLOW_PERIOD * 2;
			EfficiencyRatioPeriod = PowerLanguage.Function._AdaptiveSuperSmoother.DEFAULT_EFFICIENCY_RATIO_PERIOD;
			RiskBasedPositionSizing = false;
			MaxRiskEquityPerPosPercent = DEFAULT_MAX_RISK_EQUITY_PER_POS_PERCENT;
			EnableLong = true;
			EnableShort = true;
			EnableExit = true;
			m_fastAdaptiveSuperSmoother = new PowerLanguage.Function._AdaptiveSuperSmoother(this);
			m_slowAdaptiveSuperSmoother = new PowerLanguage.Function._AdaptiveSuperSmoother(this);
			m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "AssLE", EOrderAction.Buy));
			m_lx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "AssLX", EOrderAction.Sell));
			//RB-47: the short orders reused "AssLE"/"AssLX", so MC refused to load the signal (order name already used)
			m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "AssSE", EOrderAction.SellShort));
			m_sx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "AssSX", EOrderAction.BuyToCover));
		}

		protected override void StartCalc()
		{
			base.StartCalc();   //RB-18: initialise _CustomSignal state (holidays, profiles, journal, intraday state)
			m_fastAdaptiveSuperSmoother.Instrument = Bars;
			m_fastAdaptiveSuperSmoother.FastPeriod = FastMinPeriod;
			m_fastAdaptiveSuperSmoother.SlowPeriod = FastMaxPeriod;
			m_fastAdaptiveSuperSmoother.EfficiencyRatioPeriod = EfficiencyRatioPeriod;
			m_slowAdaptiveSuperSmoother.Instrument = Bars;
			m_slowAdaptiveSuperSmoother.FastPeriod = SlowMinPeriod;
			m_slowAdaptiveSuperSmoother.SlowPeriod = SlowMaxPeriod;
			m_slowAdaptiveSuperSmoother.EfficiencyRatioPeriod = EfficiencyRatioPeriod;
		}

		protected override void CalcBar()
		{
			base.CalcBar();   //RB-18: initialise _CustomSignal state (holidays, profiles, journal, intraday state)
			switch (Environment.CalcReason)
			{
				case CalculationReason.Default:
					//higher efficiency ratio means the price moves more smoothly
					if (Environment.ApplicationCode == EApplicationCode.Portfolio) MyPortfolioData["RotationalValue"] = m_fastAdaptiveSuperSmoother.EfficiencyRatio;

					// Stop-and-reverse (IOG disabled): sending the opposite entry while in a position is the reversal — one
					// flip, no extra AssLX/AssSX fill. Explicit exits stay only when that other side is not enabled.
					bool crossOver = m_fastAdaptiveSuperSmoother.CrossesOver(m_slowAdaptiveSuperSmoother, 1);
					bool crossUnder = m_fastAdaptiveSuperSmoother.CrossesUnder(m_slowAdaptiveSuperSmoother, 1);
					switch (crossAction(PositionSide, crossOver, crossUnder, EnableLong, EnableShort, EnableExit))
					{
						case ECrossAction.EnterLong:
							{
								int size = RiskBasedPositionSizing ? stopLossBasedPositionSize(Bars, m_fastAdaptiveSuperSmoother[0], MaxRiskEquityPerPosPercent) : equityBasedPositionSize(Bars, MaxRiskEquityPerPosPercent, false);
								trace(ETraceLevel.Debug, $"CalcBar - {(PositionSide < 0 ? "reverse short to long" : "enter long")} {m_le.Info.Name} size({size})");
								m_le.Send(size);
								break;
							}
						case ECrossAction.EnterShort:
							{
								int size = RiskBasedPositionSizing ? stopLossBasedPositionSize(Bars, m_fastAdaptiveSuperSmoother[0], MaxRiskEquityPerPosPercent) : equityBasedPositionSize(Bars, MaxRiskEquityPerPosPercent, false);
								trace(ETraceLevel.Debug, $"CalcBar - {(PositionSide > 0 ? "reverse long to short" : "enter short")} {m_se.Info.Name} size({size})");
								m_se.Send(size);
								break;
							}
						case ECrossAction.ExitLong:
							trace(ETraceLevel.Debug, $"CalcBar - flatten long {m_lx.Info.Name} (short side disabled)");
							m_lx.Send();
							break;
						case ECrossAction.ExitShort:
							trace(ETraceLevel.Debug, $"CalcBar - flatten short {m_sx.Info.Name} (long side disabled)");
							m_sx.Send();
							break;
					}
					break;
				case CalculationReason.OrderFilled:
					// Entries are not re-sent here: Default already sent the reversal or flatten on the signal bar.
					// enableLong/Short are false so a fill cannot place a second entry.
					bool filledOver = m_fastAdaptiveSuperSmoother.CrossesOver(m_slowAdaptiveSuperSmoother, 1);
					bool filledUnder = m_fastAdaptiveSuperSmoother.CrossesUnder(m_slowAdaptiveSuperSmoother, 1);
					ECrossAction filled = crossAction(PositionSide, filledOver, filledUnder, false, false, EnableExit);
					if (filled == ECrossAction.ExitLong) m_lx.Send();
					else if (filled == ECrossAction.ExitShort) m_sx.Send();
					break;
			}

		}

		//methods

		// <rb-pure> stop-and-reverse (tests/RootStrategyTests extracts this region)
		public enum ECrossAction { None = 0, EnterLong, EnterShort, ExitLong, ExitShort }

		/// <summary>On a cross, an opposite entry while in a position is the reversal (one fill). Explicit exits are used only
		/// when the other side is not enabled, so a reversal never also sends AssLX/AssSX.</summary>
		public static ECrossAction crossAction(int positionSide, bool crossOver, bool crossUnder, bool enableLong, bool enableShort, bool enableExit)
		{
			if (crossOver && enableLong && positionSide <= 0) return ECrossAction.EnterLong;
			if (crossUnder && enableShort && positionSide >= 0) return ECrossAction.EnterShort;
			if (enableExit)
			{
				if (positionSide > 0 && crossUnder) return ECrossAction.ExitLong;
				if (positionSide < 0 && crossOver) return ECrossAction.ExitShort;
			}
			return ECrossAction.None;
		}

		/// <summary>Apply one MarketNextBar fill: an opposite entry reverses the side; a flatten exit goes flat.</summary>
		public static int applyFill(int positionSide, ECrossAction action)
		{
			switch (action)
			{
				case ECrossAction.EnterLong: return 1;
				case ECrossAction.EnterShort: return -1;
				case ECrossAction.ExitLong:
				case ECrossAction.ExitShort: return 0;
				default: return positionSide;
			}
		}
		// </rb-pure>
	}
}