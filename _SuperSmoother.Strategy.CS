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
		public const double DEFAULT_MAX_RISK_EQUITY_PER_POS_PERCENT = 0.01d;
		public const double DEFAULT_MIN_STOP_ATR_MULT = 1.0;   //RB-48 (Ettienne 2026-12-03)
		public const int MIN_STOP_ATR_LENGTH = 14;

		//properties:
		[Input] public int Period { get; set; }
		[Input] public bool RiskBasedPositionSizing { get; set; }
		[Input] public double MaxRiskEquityPerPosPercent { get; set; }
		[Input] public double MinStopAtrMult { get; set; }   //RB-48: floor on the stop distance, as a multiple of ATR(14); default 1.0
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
			RiskBasedPositionSizing = false;
			MaxRiskEquityPerPosPercent = DEFAULT_MAX_RISK_EQUITY_PER_POS_PERCENT;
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

			//RB-48: risk sizing uses max(|close-MA|, MinStopAtrMult×ATR(14)) against MaxRiskEquityPerPosPercent (no equity cap; Ettienne 2026-12-03).

			if (EnableLong && Bars.Close.CrossesOver(m_superSmoother[0], 1))
			{
				int size = RiskBasedPositionSizing ? riskSizeWithMinStop(m_superSmoother[0], true) : equityBasedPositionSize(Bars, MaxRiskEquityPerPosPercent, false);
				if (size > 0) m_le.Send(size);
			}
			else if (EnableShort && Bars.Close.CrossesUnder(m_superSmoother[0], 1))
			{
				int size = RiskBasedPositionSizing ? riskSizeWithMinStop(m_superSmoother[0], false) : equityBasedPositionSize(Bars, MaxRiskEquityPerPosPercent, false);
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

		/// <summary>RB-48: risk size from max(|close-MA|, MinStopAtrMult×ATR(14)) and MaxRiskEquityPerPosPercent. No equity-notional cap
		/// (Ettienne 2026-12-03: size from the acceptable input risk only). Returns 0 (and one logSkip) when the ATR floor is not
		/// ready or the risk size is 0. stopLossBasedPositionSize is called with log: false so it does not also count a skip.</summary>
		private int riskSizeWithMinStop(double ma, bool isLong)
		{
			double close = Bars.Close[0];
			double atr = m_minStopAtr.Value;
			double dist = atrWarm(Bars.CurrentBar, MIN_STOP_ATR_LENGTH) ? minStopDistance(close, ma, atr, MinStopAtrMult) : 0;   //SS-OVF: ATR(14) is a seed-in-progress below bar 14 (too small, so the size explodes)
			if (dist <= 0)
			{
				logSkip("min stop ATR not ready", "close(" + close.ToString("0.####") + ") ma(" + ma.ToString("0.####") + ") atr(" + atr.ToString("0.####") + ") MinStopAtrMult(" + MinStopAtrMult.ToString("0.####") + ") CurrentBar(" + Bars.CurrentBar + ")");
				return 0;
			}
			double stop = isLong ? close - dist : close + dist;
			int size = stopLossBasedPositionSize(Bars, close, stop, MaxRiskEquityPerPosPercent, false, log: false);
			if (size <= 0)
			{
				double riskPerContract = dist * Bars.Info.BigPointValue;
				double equity = 0;
				try { equity = equityBase(); } catch (Exception) { }
				logSkip("size 0 (risk too small for min stop)", "close(" + close.ToString("0.####") + ") ma(" + ma.ToString("0.####") + ") atr(" + atr.ToString("0.####") + ") dist(" + dist.ToString("0.####") + ") riskPerContract(" + riskPerContract.ToString("0.##") + ") " + skipEquityFields(equity, MaxRiskEquityPerPosPercent));
			}
			else if (traceOn(ETraceLevel.Debug) && dist > Math.Abs(close - ma))
				trace(ETraceLevel.Debug, $"riskSizeWithMinStop - ATR floor applied close({close}) ma({ma}) atr({atr}) dist({dist}) size({size})");
			return size;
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

		public const string SIZE_ZERO_SKIP_REASON = "size 0 (risk too small for min stop)";

		/// <summary>Skip-log fields: the unscaled equity base and the risk fraction, named separately so a Portfolio skip is not
		/// mistaken for equityAvailable() (which scales the base by Portfolio.MaxRiskEquityPerPosPercent/100).</summary>
		public static string skipEquityFields(double equityBase, double riskFraction)
		{
			return "equityBase(" + equityBase.ToString("0.00") + ") riskFraction(" + riskFraction.ToString("0.####") + ")";
		}

		/// <summary>What equityAvailable() with no argument would return in Portfolio for a given base and Portfolio.MaxRiskEquityPerPosPercent (a percent, e.g. 10 = 10%).</summary>
		public static double portfolioScaledEquity(double equityBase, double portfolioMaxRiskPercent)
		{
			return equityBase * (portfolioMaxRiskPercent / 100.0);
		}

		/// <summary>RB-48: contracts from equity × risk fraction and dollar risk per contract (stop distance × BigPointValue).
		/// No equity-notional cap (Ettienne 2026-12-03: size from the acceptable input risk only).</summary>
		public static int riskSizeForMinStop(double equity, double riskFraction, double stopDistance, double bigPointValue)
		{
			if (equity <= 0 || riskFraction <= 0 || stopDistance <= 0 || bigPointValue <= 0) return 0;
			if (double.IsNaN(equity) || double.IsInfinity(equity) || double.IsNaN(riskFraction) || double.IsInfinity(riskFraction)) return 0;
			if (double.IsNaN(stopDistance) || double.IsInfinity(stopDistance) || double.IsNaN(bigPointValue) || double.IsInfinity(bigPointValue)) return 0;
			double shares = (equity * riskFraction) / (stopDistance * bigPointValue);
			if (double.IsNaN(shares) || double.IsInfinity(shares) || shares > int.MaxValue || shares < 0) return 0;
			return (int)Math.Floor(shares);
		}
		// </rb-pure>
	}
}