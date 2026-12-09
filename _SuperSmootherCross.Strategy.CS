using System;
using System.Drawing;
using System.Linq;
using PowerLanguage.Function;
using ATCenterProxy.interop;
using PriceAction;
using RiskManagement;

namespace PowerLanguage.Strategy
{
  /// <summary>
	/// Chart Type: Candle
  /// 
  /// Hypothesis: Trend following strategy using the super smoother to filter out price noise.
  /// 
  /// Ideal Instruments and Timeframes:
  /// Instruments that trend such as currencies, interest rates and certain commodities such as oil using the dialy timeframe.
  ///
  /// Indicators: 
  /// Super smoother 
  /// 
  /// Entry Rules - Long:
  /// 
  /// 
  /// Entry Rules - Short:
  /// 
  /// 
  /// Exit Rules - Long:
  /// 
  /// 
  /// Exit Rules - Short:
  /// 
  /// 
  /// 
  /// 
  /// 
  /// </summary>
  public class _SuperSmootherCross : _CustomSignal
  {
    //Constants:
    public const int DEFAULT_FAST_PERIOD = 40;
    public const int DEFAULT_SLOW_PERIOD = 120;
    private const int CROSS_LOOKBACK = 1;
		public const double DEFAULT_MAX_RISK_EQUITY_PER_POS_PERCENT = 0.01d;
		public const double DEFAULT_MIN_STOP_ATR_MULT = 1.0;   //RB-48 (Ettienne 2026-12-03), applied here for the overflow fix (SS-OVF)
		public const int MIN_STOP_ATR_LENGTH = 14;

		//Properties:
		[Input] public int FastPeriod { get; set; }
    [Input] public int SlowPeriod { get; set; }
		[Input] public bool RiskBasedPositionSizing { get; set; }
		[Input] public double MaxRiskEquityPerPosPercent { get; set; }
		[Input] public double MinStopAtrMult { get; set; }   //RB-48: floor on the stop distance, as a multiple of ATR(14); default 1.0
		[Input] public bool EnableLong { get; set; }
    [Input] public bool EnableShort { get; set; }

    //Attributes:
    private PowerLanguage.Function._SuperSmoother m_fastSuperSmoother;
    private PowerLanguage.Function._SuperSmoother m_slowSuperSmoother;
    private VariableSeries<double> m_fast;
    private VariableSeries<double> m_slow;
		private PowerLanguage.Function._ATR m_minStopAtr;   //RB-48: ATR(14) floor for risk sizing
    private IOrderMarket m_le;
    private IOrderMarket m_se;
    private IOrderMarket m_lx;
    private IOrderMarket m_sx;
		private double m_stopLossPercent;

		public _SuperSmootherCross(object _ctx) : base(_ctx)
    {
      //initialize additional inputs for strategy
      FastPeriod = DEFAULT_FAST_PERIOD;
      SlowPeriod = DEFAULT_SLOW_PERIOD;
			RiskBasedPositionSizing = false;
			MaxRiskEquityPerPosPercent = DEFAULT_MAX_RISK_EQUITY_PER_POS_PERCENT;
			MinStopAtrMult = DEFAULT_MIN_STOP_ATR_MULT;
			EnableLong = true;
      EnableShort = true;
    }

    protected override void Create()
    {		
      base.Create();   //RB-18: initialise _CustomSignal state (holidays, profiles, journal, intraday state)
      //create indicators used
      m_fastSuperSmoother = new PowerLanguage.Function._SuperSmoother(this);
      m_slowSuperSmoother = new PowerLanguage.Function._SuperSmoother(this);
      m_minStopAtr = new PowerLanguage.Function._ATR(this);
      m_fast = new VariableSeries<double>(this);
      m_slow = new VariableSeries<double>(this);

      //create the order types used
      m_le = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "LE", EOrderAction.Buy));
      m_se = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "SE", EOrderAction.SellShort));
      m_lx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "LX", EOrderAction.Sell));
      m_sx = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "SX", EOrderAction.BuyToCover));
    }

    protected override void StartCalc()
    {
      base.StartCalc();   //RB-18: initialise _CustomSignal state (holidays, profiles, journal, intraday state)
      //initialize indicators and objects used
      m_fastSuperSmoother.Length = FastPeriod;
      m_fastSuperSmoother.Instrument = Bars;
      m_slowSuperSmoother.Length = SlowPeriod;
      m_slowSuperSmoother.Instrument = Bars;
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

    private void CalcBarDefault()
    {
      //update series indicators if this is the bar close
      if (Bars.Status == EBarState.Close)
      {
        m_fast.Value = m_fastSuperSmoother[0];
        m_slow.Value = m_slowSuperSmoother[0];
      }

      //process the entry/exit logic
      calcBarEntry();
      calcBarExit();
    }

    private void calcBarEntry()
    {
			//determine whether we should send an entry order

			//SS-OVF / RB-48: risk sizing uses max(|close-fast MA|, MinStopAtrMult×ATR(14)); the fast-slow delta stop is ~0 on a cross and sized HUGE positions.
			//A zero size is skipped (the sizing helper writes the rate-limited skip line), not sent: an order for 0 contracts is invalid.

			if (EnableLong && m_fast.CrossesOver(m_slow, CROSS_LOOKBACK))
      {
				int size = RiskBasedPositionSizing ? riskSizeWithMinStop(m_fastSuperSmoother[0], true) : equityBasedPositionSize(Bars, MaxRiskEquityPerPosPercent, false);
				if (size > 0) m_le.Send(size);
			}
			else if (EnableShort && m_fast.CrossesUnder(m_slow, CROSS_LOOKBACK))
      {
				int size = RiskBasedPositionSizing ? riskSizeWithMinStop(m_fastSuperSmoother[0], false) : equityBasedPositionSize(Bars, MaxRiskEquityPerPosPercent, false);
				if (size > 0) m_se.Send(size);
			}
		}

    private void calcBarExit()
    {
		if (PositionSide > 0 && m_fast.CrossesUnder(m_slow, CROSS_LOOKBACK))
			m_lx.Send();
		if (PositionSide < 0 && m_fast.CrossesOver(m_slow, CROSS_LOOKBACK))
			m_sx.Send();
	}

		// ---- RB-48 min stop (SS-OVF: _SuperSmootherCross was the one root super smoother strategy left on the old stop) ----
		/// <summary>RB-48: risk size from max(|close-MA|, MinStopAtrMult×ATR(14)) and MaxRiskEquityPerPosPercent, MA = the fast SuperSmoother. The old stop was the fast-slow delta, which is ~0 on a
		/// cross, so the size exploded. No equity-notional cap (Ettienne 2026-12-03: size from the acceptable input risk only). Returns 0 (and one logSkip) when the ATR floor is not
		/// ready or the risk size is 0. stopLossBasedPositionSize is called with log: false so it does not also count a skip.</summary>
		private int riskSizeWithMinStop(double ma, bool isLong)
		{
			double close = Bars.Close[0];
			double atr = m_minStopAtr.Value;
			double dist = atrWarm(Bars.CurrentBar, MIN_STOP_ATR_LENGTH) ? minStopDistance(close, ma, atr, MinStopAtrMult) : 0;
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

		/// <summary>Skip-log fields: the unscaled equity base and the risk fraction, named separately.</summary>
		public static string skipEquityFields(double equityBase, double riskFraction)
		{
			return "equityBase(" + equityBase.ToString("0.00") + ") riskFraction(" + riskFraction.ToString("0.####") + ")";
		}
		// </rb-pure>
}
}
