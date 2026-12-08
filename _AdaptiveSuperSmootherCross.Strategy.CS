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
		public const double DEFAULT_MIN_STOP_ATR_MULT = 1.0;   //RB-48 (Ettienne 2026-12-03)
		public const int MIN_STOP_ATR_LENGTH = 14;

		//inputs
		[Input] public int FastMinPeriod { get; set; }
		[Input] public int FastMaxPeriod { get; set; }
		[Input] public int SlowMinPeriod { get; set; }
		[Input] public int SlowMaxPeriod { get; set; }
		[Input] public int EfficiencyRatioPeriod { get; set; }
		[Input] public bool RiskBasedPositionSizing { get; set; }
		[Input] public double MaxRiskEquityPerPosPercent { get; set; }
		[Input] public double MinStopAtrMult { get; set; }   //RB-48: floor on the stop distance, as a multiple of ATR(14); default 1.0
		[Input] public bool EnableLong { get; set; }
		[Input] public bool EnableShort { get; set; }
		[Input] public bool EnableExit { get; set; }

		//properties
		private PowerLanguage.Function._AdaptiveSuperSmoother m_fastAdaptiveSuperSmoother;
		private PowerLanguage.Function._AdaptiveSuperSmoother m_slowAdaptiveSuperSmoother;
		private PowerLanguage.Function._ATR m_minStopAtr;   //RB-48: ATR(14) floor for risk sizing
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
			MinStopAtrMult = DEFAULT_MIN_STOP_ATR_MULT;
			EnableLong = true;
			EnableShort = true;
			EnableExit = true;
			m_fastAdaptiveSuperSmoother = new PowerLanguage.Function._AdaptiveSuperSmoother(this);
			m_slowAdaptiveSuperSmoother = new PowerLanguage.Function._AdaptiveSuperSmoother(this);
			m_minStopAtr = new PowerLanguage.Function._ATR(this);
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
			m_minStopAtr.Instrument = Bars;
			m_minStopAtr.Length = MIN_STOP_ATR_LENGTH;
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
								int size = RiskBasedPositionSizing ? riskSizeWithMinStop(m_fastAdaptiveSuperSmoother[0], true) : equityBasedPositionSize(Bars, MaxRiskEquityPerPosPercent, false);
								if (size > 0)
								{
									trace(ETraceLevel.Debug, $"CalcBar - {(PositionSide < 0 ? "reverse short to long" : "enter long")} {m_le.Info.Name} size({size})");
									m_le.Send(size);
								}
								break;
							}
						case ECrossAction.EnterShort:
							{
								int size = RiskBasedPositionSizing ? riskSizeWithMinStop(m_fastAdaptiveSuperSmoother[0], false) : equityBasedPositionSize(Bars, MaxRiskEquityPerPosPercent, false);
								if (size > 0)
								{
									trace(ETraceLevel.Debug, $"CalcBar - {(PositionSide > 0 ? "reverse long to short" : "enter short")} {m_se.Info.Name} size({size})");
									m_se.Send(size);
								}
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