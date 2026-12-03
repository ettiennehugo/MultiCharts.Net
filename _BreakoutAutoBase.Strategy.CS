using PowerLanguage.TradeManager;
using System;
using System.Drawing;

namespace PowerLanguage.Strategy
{
	/// <summary>
	/// Requires an exchange-time RTH session on Data1 and Data2 (Bars.Info.TimeZone == RequestTimeZone.Exchange). A local-time or extended-hours chart disables entries (RB-24).
	/// Common base class for breakout classes for auto trading testing. Mainly encapsulates the trade management and exit logic.
	/// </summary>
	public abstract class _BreakoutAutoBase : _CustomSignal
	{
		//types
		public enum EStopLossPlacement
		{
			EntryDay,     //take the entry day low/high as the stop-loss, default
			EntryDayMid,  //take the entry day middle as the stop-loss, useful for trade entries toward the end of the day
			PreEntryDay,  //take the day before the entry day low/high as stop-loss
			XDay,         //take the X/lookback-day lowest/highest as the stop-loss
		};

		public enum EMarketMode
		{
			Unknown,          //market mode is unknown (data feed not set)
			Consolidating,    //market is consolidating
			Bullish,          //market is bullish
			Bearish,          //market is bearish
		};

		//constants
		public const int DEFAULT_LOOKBACK = 5;
		public const double DEFAULT_EXPANSION_FACTOR = 1.0;
		public const int DEFAULT_ENTRY_COUNT = 2;
		public const int DEFAULT_ABSOLUTE_SIZE = 0;
		public const double DEFAULT_MAX_EQUITY_PERCENT = 0.1;
		public const double DEFAULT_MAX_VOLUME_PERCENT = 0.2;
		public const double DEFAULT_MAX_RISK_BASED_PERCENT = 0.01;
		public const int DEFAULT_VOLUME_LENGTH = 20;
		public const EStopLossPlacement DEFAULT_STOP_LOSS_PLACEMENT = EStopLossPlacement.EntryDay;
		public const double DEFAULT_STOP_LOSS_BUFFER = 0.0;
		public const double DEFAULT_FIRST_PROFIT_EXIT = 0.08;
		public const double DEFAULT_FIRST_PROFIT_POSITION = 0.5;
		public const double DEFAULT_SECOND_PROFIT_EXIT = 0.15;
		public const double DEFAULT_SECOND_PROFIT_POSITION = 0.25;
		public const double DEFAULT_MAX_PROFIT_PERCENT = 0.2;
		public const int DEFAULT_MAX_HOLD_PERIOD = 6;
		public const double DEFAULT_BREAK_EVEN_PROFIT = 0.0;
		public const int DEFAULT_ENTRY_DAY_EXTREME_CHECK = 2;
		public const int DEFAULT_FLATTEN_IF_NOT_PROFITABLE = 2;
		public const bool DEFAULT_USE_ROUND_LOTS = false;
		public const int DEFAULT_MARKET_MA_FAST = 11;
		public const int DEFAULT_MARKET_MA_SLOW = 21;

		//properties
		//Entry parameters
		[Input] public int LookBack { get; set; }               // look back number of days for % change to detect expansion
		[Input] public double ExpansionFactor { get; set; }     // additional expansion factor to use to control expansion detection sensitivity, default 1.0 (e.g. 1.25 would require a 25% additional move above average last LookBack days % change)
		[Input] public int EntryCount { get; set; }             // entry count per day of trading, default is 2 meaning a second re-entry would be taken if a first entry on the day resulted in a hit of the stop-loss

		//Position size (risk control) parameters
		[Input] public int AbsoluteSize { get; set; }           // [alternate A] Overrides the below position sizing parameters to take an absolute position size irrespective or risk/equity, this is the BIG HAMMER for position sizing use with caution, default 0 to disable, greater than 0 to enable.
		[Input] public double MaxEquityPercent { get; set; }    // [alternate B] Maximum account size that can be allocated to the positions, default 0.3 for 30% allocation.
		[Input] public double MaxRiskBasedPercent { get; set; } // [alternate B] Maximum risk percentage based on stop-loss placement and entry price (current price), default 0.01 for 1%.
		[Input] public double MaxVolumePercent { get; set; }    // [alternate B] Maximum average volume to trade, default 0.2 for 20%.
		[Input] public EStopLossPlacement StopLossPlacement { get; set; } // [alternate B] Price location to take as the stop-loss price, default is entry day low.
		[Input] public double StopLossBuffer { get; set; }      // [alternate B] Stop loss buffer to add/subtract to/from stop-loss price, default 0, e.g. 0.01 would place stop-loss 1 cent below stop loss for long position (1 cent above for short position).
		[Input] public bool UseRoundLots { get; set; }          // [alternate B] Use round lots for position size.

		//Exit parameters
		[Input] public double FirstProfitExit { get; set; }         // Percentage profit to exit first partial position, 0.08 for 8% profit, 0 to disable (let it run).
		[Input] public double FirstProfitPosition { get; set; }     // Percentage for first exit of initial position size to exit when first profit target is hit, 0.5 for 50%/half position.
		[Input] public double SecondProfitExit { get; set; }        // Percentage profit to exit second partial position, 0.15 for 15% profit, 0 to disable (let it run).
		[Input] public double SecondProfitPosition { get; set; }    // Percentage of initial position size to exit when second profit target is hit, 0.25 for 25%/quarter position.
		[Input] public double MaxProfitPercent { get; set; }        // Maximum profit to take if reached, default 0.2 for 20%, 0 to disable (let it run), will exit full position.
		[Input] public int MaxHoldPeriod { get; set; }              // Maximum holding period based off Data2 timeframe, default 6 bars.
		[Input] public double BreakEvenProfit { get; set; }         // Move stop-loss to breakeven once a certain profit percentage is hit, default is 0 to disable it, e.g. 0.05 would move the stop-loss to breakeven once a 5% profit is shown
		[Input] public int EntryDayExtremeCheck { get; set; }       // Require move beyond entry day extreme (low/high) if not moved beyond that position will be flattened, default 2 will check each subsequent after entry day to remain above the entry day close.
		[Input] public int FlattenIfNotProfitable { get; set; }     // Flatten position on this trade day if not profitable, default 2 meaning will flatten position two days after entry if not profitable.

		//non-input properties
		public EMarketMode MarketMode
		{
			get
			{
				//need market daily timeframe set (data feed 3) to get market mode calculation
				if (m_marketDailyTimeframe != null)
				{
					int trend = marketTrend(m_marketFast0, m_marketFast1, m_marketSlow0, m_marketSlow1);
					if (trend > 0) return EMarketMode.Bullish;
					if (trend < 0) return EMarketMode.Bearish;

					//market is neither bullish not bearish
					return EMarketMode.Consolidating;
				}

				return EMarketMode.Unknown;
			}
		}

		//attribute
		private double m_stopLossPrice;
		private int m_originalSize;   //RB-20: size when the position opened; EntryOrder.Contracts can double-count after a partial
		private bool m_exchangeTimeZone;  //RB-24
		private double m_projectedStopLossPrice;
		private bool m_longPosition;
		protected IInstrument m_tradingTimeframe;
		protected IInstrument m_dailyTimeframe;
		protected IInstrument m_marketDailyTimeframe;
		protected VariableSeries<double> m_averageRange;
		protected IOrderMarket m_entry;
		private IOrderPriced m_stopLossExit;
		private IOrderPriced m_firstExit;
		private IOrderPriced m_secondExit;
		private IOrderPriced m_exitMax;
		private IOrderMarket m_exitAll;
		private String m_entryOrderName;
		private String m_entryDayExtremeOrderName;
		private String m_flattenIfNotProfitableOrderName;
		private String m_maxHoldPeriodOrderName;
		private int m_entryCountForDay;
		private DateTime m_previousBarDateTime;
		private int m_previousMarketPosition;
		private Function._SuperSmoother m_marketFastMA;
		//RB-43: market MA values of the current (index 0) and previous (index 1) Data3 bar. Tracked by hand instead of VariableSeries(this, 0, 3):
		//a series bound to data stream 3 makes MultiCharts demand Data3 before StartCalc ("Study is missing Data 3"), which the optional market filter must not.
		private double m_marketFast0, m_marketFast1, m_marketSlow0, m_marketSlow1;
		private int m_marketBar = -1;
		private Function._SuperSmoother m_marketSlowMA;

		private readonly System.Collections.Generic.Dictionary<string, string> m_processExitLogKeys = new System.Collections.Generic.Dictionary<string, string>();
		private bool m_marketFilterLogPending;
		private string m_marketFilterLog;

		//interface methods
		public _BreakoutAutoBase(object _ctx, bool longPosition) : base(_ctx) { m_longPosition = longPosition; }

		protected override void Create()
		{
			base.Create();
			m_averageRange = new VariableSeries<double>(this);

			m_stopLossPrice = 0.0;
			m_previousBarDateTime = DateTime.MinValue;
			m_previousMarketPosition = 0;

			LookBack = DEFAULT_LOOKBACK;
			ExpansionFactor = DEFAULT_EXPANSION_FACTOR;
			EntryCount = DEFAULT_ENTRY_COUNT;
			AbsoluteSize = DEFAULT_ABSOLUTE_SIZE;
			MaxEquityPercent = DEFAULT_MAX_EQUITY_PERCENT;
			MaxVolumePercent = DEFAULT_MAX_VOLUME_PERCENT;
			MaxRiskBasedPercent = DEFAULT_MAX_RISK_BASED_PERCENT;
			StopLossPlacement = DEFAULT_STOP_LOSS_PLACEMENT;
			StopLossBuffer = DEFAULT_STOP_LOSS_BUFFER;

			FirstProfitExit = DEFAULT_FIRST_PROFIT_EXIT;
			FirstProfitPosition = DEFAULT_FIRST_PROFIT_POSITION;
			SecondProfitExit = DEFAULT_SECOND_PROFIT_EXIT;
			SecondProfitPosition = DEFAULT_SECOND_PROFIT_POSITION;
			MaxProfitPercent = DEFAULT_MAX_PROFIT_PERCENT;
			MaxHoldPeriod = DEFAULT_MAX_HOLD_PERIOD;
			BreakEvenProfit = DEFAULT_BREAK_EVEN_PROFIT;
			EntryDayExtremeCheck = DEFAULT_ENTRY_DAY_EXTREME_CHECK;
			FlattenIfNotProfitable = DEFAULT_FLATTEN_IF_NOT_PROFITABLE;
			UseRoundLots = DEFAULT_USE_ROUND_LOTS;

			m_marketFastMA = new Function._SuperSmoother(this);
			m_marketSlowMA = new Function._SuperSmoother(this);

			if (m_longPosition)
			{
				m_entryOrderName = "LEBo";
				m_entry = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, m_entryOrderName, EOrderAction.Buy));
				m_stopLossExit = OrderCreator.Stop(new SOrderParameters(Contracts.Default, "LXSL", EOrderAction.Sell, OrderExit.FromAll));
				m_firstExit = OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, "LXBo1", EOrderAction.Sell, OrderExit.FromAll));
				m_secondExit = OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, "LXBo2", EOrderAction.Sell, OrderExit.FromAll));
				m_exitMax = OrderCreator.Limit(new SOrderParameters(Contracts.Default, "LXBoMax", EOrderAction.Sell, OrderExit.FromAll));
				m_exitAll = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "LXBoAll", EOrderAction.Sell, OrderExit.FromAll));
				m_entryDayExtremeOrderName = "LXBoNoExtrBrk";
				m_flattenIfNotProfitableOrderName = "LXBoNoPrft";
				m_maxHoldPeriodOrderName = "LXBoMxHld";
			}
			else
			{
				m_entryOrderName = "SEBo";
				m_entry = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, m_entryOrderName, EOrderAction.SellShort));
				m_stopLossExit = OrderCreator.Stop(new SOrderParameters(Contracts.Default, "SXSL", EOrderAction.BuyToCover, OrderExit.FromAll));
				m_firstExit = OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, "SXBo1", EOrderAction.BuyToCover, OrderExit.FromAll));
				m_secondExit = OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, "SXBo2", EOrderAction.BuyToCover, OrderExit.FromAll));
				m_exitMax = OrderCreator.Limit(new SOrderParameters(Contracts.Default, "SXBoMax", EOrderAction.BuyToCover, OrderExit.FromAll));
				m_exitAll = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "SXBoAll", EOrderAction.BuyToCover, OrderExit.FromAll));
				m_entryDayExtremeOrderName = "SXBoNoExtrBrk";
				m_flattenIfNotProfitableOrderName = "SXBoNoPrft";
				m_maxHoldPeriodOrderName = "SXBoMxHld";
			}
		}

		protected override void StartCalc()
		{
			base.StartCalc();

			//validate inputs
			if (LookBack <= 0) throw new ArgumentException("LookBack should be larger than zero.");
			if (ExpansionFactor <= 0) throw new ArgumentException("ExpansionFactor should be larger than zero.");
			if (EntryCount < 1) throw new ArgumentException("EntryCount should be 1 or more to get a entry");
			if (AbsoluteSize < 0) throw new ArgumentException("AbsoluteSize should be larger or equal to zero.");
			if (MaxEquityPercent <= 0 || MaxEquityPercent > 1.0) throw new ArgumentException("MaxEquityPercent must be larger than 0.0 and less equal to 1.0.");
			if (MaxVolumePercent <= 0 || MaxVolumePercent > 1.0) throw new ArgumentException("MaxVolumePercent must be larger than 0.0 and less equal to 1.0.");
			if (MaxRiskBasedPercent <= 0 || MaxRiskBasedPercent > 1.0) throw new ArgumentException("MaxRiskBasedPercent must be larger than 0.0 and less equal to 1.0.");
			if (StopLossBuffer < 0) throw new ArgumentException("StopLossBuffer must be larger or equal to zero.");

			if (FirstProfitExit < 0 || FirstProfitExit > 1.0) throw new ArgumentException("First profit exit must be between 0.0 and 1.0 (0.0 to disable).");
			if (FirstProfitPosition < 0 || FirstProfitPosition > 1.0) throw new ArgumentException("First profit position size must be between 0.0 and 1.0 (0.0 to disable).");
			if (SecondProfitExit < 0 || SecondProfitExit > 1.0) throw new ArgumentException("Second profit exit must be between 0.0 and 1.0 (0.0 to disable)");
			if (SecondProfitPosition < 0 || SecondProfitPosition > 1.0) throw new ArgumentException("Second profit position size must be between 0.0 and 1.0 (0.0 to disable).");
			if (MaxProfitPercent < 0 || MaxProfitPercent > 1.0) throw new ArgumentException("MaxProfitPercent exit must be between 0.0 and 1.0 (0.0 to disable).");
			if (BreakEvenProfit < 0) throw new ArgumentException("BreakEvenProfit must be larger equal to zero (zero to disable).");

			if (EntryDayExtremeCheck < 0) throw new ArgumentException("Entry day extreme check must be greater or equal to zero.");
			if (FlattenIfNotProfitable < 0) throw new ArgumentException("Flatten if not profitable must be greater or equal to zero.");

			if (MaxProfitPercent == 0 && (FirstProfitPosition + SecondProfitPosition) < 1.0) throw new ArgumentException("If max profit percent is not set first and second exit positions must be equal to 1.0 to exit full position.");

			//initialize rest of the instance
			m_projectedStopLossPrice = 0.0;
			m_previousMarketPosition = StrategyInfo.MarketPosition;
			m_entryCountForDay = 0;
			m_tradingTimeframe = Bars;
			m_dailyTimeframe = BarsOfData(2);
			m_marketFastMA.Length = DEFAULT_MARKET_MA_FAST;
			m_marketFastMA.Instrument = m_dailyTimeframe;   //dummy feed to keep indicator working without market data
			m_marketSlowMA.Length = DEFAULT_MARKET_MA_SLOW;
			m_marketSlowMA.Instrument = m_dailyTimeframe;   //dummy feed to keep indicator working without market data

			//optional market data feed
			m_marketDailyTimeframe = null;
			m_marketFast0 = m_marketFast1 = m_marketSlow0 = m_marketSlow1 = 0.0;
			m_marketBar = -1;
			if (IsExist(3))
			{
				m_marketDailyTimeframe = BarsOfData(3);
				m_marketFastMA.Instrument = m_marketDailyTimeframe;
				m_marketSlowMA.Instrument = m_marketDailyTimeframe;
				m_marketFilterLog = $"StartCalc - market filter ON: Data3 {m_marketDailyTimeframe.Info.Name} fast/slow MA {DEFAULT_MARKET_MA_FAST}/{DEFAULT_MARKET_MA_SLOW}; entries need a bullish market.";
			}
			else
				m_marketFilterLog = "StartCalc - market filter OFF: no Data3 on the chart (market mode Unknown, entries are not market-filtered).";
			m_marketFilterLogPending = true;   // StartCalc has no bar yet: the Info line would be stamped 0001-01-01 with a blank symbol

			//ensure trading timeframe is higher resolution (shorter) than the daily timeframe
			if (m_tradingTimeframe.Info.Resolution.Duration() >= m_dailyTimeframe.Info.Resolution.Duration())
			{
				throw new ArgumentException(
						$"Trading timeframe ({m_tradingTimeframe.Info.Resolution.Duration()}) " +
						$"must be strictly shorter than daily timeframe ({m_dailyTimeframe.Info.Resolution.Duration()}). " +
						"The primary chart, Data1, must use a lower timeframe than Data2.");
			}

			m_originalSize = 0;
			m_exchangeTimeZone = m_tradingTimeframe.Info.TimeZone == RequestTimeZone.Exchange
				&& m_dailyTimeframe.Info.TimeZone == RequestTimeZone.Exchange;
			if (!m_exchangeTimeZone)
				trace(ETraceLevel.Error, "StartCalc - Bars.Info.TimeZone is not Exchange; entries are disabled. Use an exchange-time RTH session (RB-24).");
		}

		//static DateTime testDateTime = DateTime.Parse("04/23/2026");

		protected override void CalcBar()
		{
			base.CalcBar();
			if (m_marketFilterLogPending)
			{
				m_marketFilterLogPending = false;
				if (m_marketFilterLog != null) trace(ETraceLevel.Info, m_marketFilterLog);
			}

			//if (testDateTime.Date == m_tradingTimeframe.Time[0].Date)
			//	Output.WriteLine("Test output");

			//update general indicators
			updatePercentChange();
			updateMarketIndicators();

			//update actions when a new day if detected
			if (m_previousBarDateTime.Date != m_tradingTimeframe.Time[0].Date)
			{
				m_entryCountForDay = 0; //reset our entry count and retry entries for the new day
			}

			//perform trade actions based on whether we're holding a position or not
			if (StrategyInfo.MarketPosition == 0)
			{
				//reset the stop-loss price
				m_stopLossPrice = 0.0;
				m_processExitLogKeys.Clear();
				m_originalSize = 0;

				//update the projected stop-loss while no position
				updateProjectedStopLoss();

				//check whether we need to request and entry based on the entry count
				//for the day
				if (m_exchangeTimeZone && m_entryCountForDay < EntryCount)
					sendEntry();
				else if (!m_exchangeTimeZone)
				{
					filterTally("notExchangeTime", "chart TimeZone is not Exchange (RB-24): entries are disabled");
					trace(ETraceLevel.Debug, "CalcBar - entries disabled: chart is not in Exchange time (RB-24)");
				}
				else
					filterTally("entryCountReached", "entryCountForDay(" + m_entryCountForDay + ") >= EntryCount(" + EntryCount + ")");
			}
			else
			{
				//setup state when this is the first bar of a new position
				if (m_previousMarketPosition == 0)
				{
					++m_entryCountForDay;
					m_stopLossPrice = m_projectedStopLossPrice;
					m_originalSize = Math.Abs(CurrentPosition.OpenLots);   //RB-20
					trace(ETraceLevel.Verbose, $"CalcBar - new entry detected: EntryCountForDay({m_entryCountForDay}) OriginalSize({m_originalSize})");
				}

				//manage open trades
				sendStopLoss();
				sendBreakEvenStop();
				processExit(FirstProfitExit, FirstProfitPosition, m_firstExit);
				processExit(SecondProfitExit, SecondProfitPosition, m_secondExit);
				processExit(MaxProfitPercent, 1.0, m_exitMax);
				processEntryDayExtremeExit();
				flattenIfNotProfitable();
				flattenIfMaxPeriodReached();
			}

			m_previousMarketPosition = StrategyInfo.MarketPosition;
			m_previousBarDateTime = m_tradingTimeframe.Time[0];
		}

		//methods
		/// <summary>
		/// Subclasses need to implement this to get the entry logic going for long/short positions.
		/// </summary>
		protected abstract void sendEntry();

		private void updatePercentChange()
		{
			if (!hasBarsBack(m_dailyTimeframe, LookBack, 0, "updatePercentChange LookBack (no average range, so no range-expansion entries)"))   //RB-43/MBB
			{
				m_averageRange.Value = double.MaxValue; // neutral / no-entry
				return;
			}

			//only update the daily average ranges when we have a new trading day
			if (m_tradingTimeframe.Time[0].Date != m_tradingTimeframe.Time[1].Date)
			{
				double sum = 0.0;
				//NOTE: We need to offset the daily average range calculations by daily offset number of days depending on whether we're backtesting or whether
				//      we're doing real-time trading.
				for (int i = 0; i < LookBack; i++)
				{
					//averages are always computed as positive numbers using the lowest of the daily open/close and then computing the percentage change from
					//that using the absolute value of the difference between the open and close to yield a positive percentage change for the day
					double baseRange = m_dailyTimeframe.Open[i] < m_dailyTimeframe.Close[i] ? m_dailyTimeframe.Open[i] : m_dailyTimeframe.Close[i];
					double rangePct = (baseRange != 0.0) ? Math.Abs(m_dailyTimeframe.Open[i] - m_dailyTimeframe.Close[i]) / baseRange : 0.0;
					sum += rangePct;
					trace(ETraceLevel.Debug, $"updatePercentChange - Time({m_dailyTimeframe.Time[i]:yyyy-MM-dd}) Open({m_dailyTimeframe.Open[i]}) Close({m_dailyTimeframe.Close[i]}) BaseRange({baseRange}) RangePct({rangePct}) Sum({sum})");
				}

				m_averageRange.Value = (sum / LookBack) * ExpansionFactor;
				trace(ETraceLevel.Debug, $"updatePercentChange - AvgRange({m_averageRange.Value}) Sum({sum}) Lookback({LookBack}) ExpansionFactor({ExpansionFactor})");
			}
		}

		private void updateMarketIndicators()
		{
			if (m_marketDailyTimeframe != null)
			{
				int bar = m_marketDailyTimeframe.CurrentBar;
				if (bar != m_marketBar)   //a new Data3 bar: what was the current value becomes the previous one
				{
					m_marketFast1 = m_marketFast0;
					m_marketSlow1 = m_marketSlow0;
					m_marketBar = bar;
				}
				m_marketFast0 = m_marketFastMA.Value;
				m_marketSlow0 = m_marketSlowMA.Value;
			}

			//if (this.Environment.CalcReason == CalculationReason.Default)
			//{
			//	m_marketFastMASeries.Value = 0;
			//	m_marketSlowMASeries.Value = 0;

			//	if (m_marketDailyTimeframe != null &&
			//	    m_marketDailyTimeframe.Status == EBarState.Close &&
			//			m_marketDailyTimeframe.CurrentBar > DEFAULT_MARKET_MA_SLOW)
			//	{
			//		m_marketFastMASeries.Value = m_marketFastMA.Value;
			//		m_marketSlowMASeries.Value = m_marketSlowMA.Value;
			//	}
			//}
		}

		private void updateProjectedStopLoss()
		{
			double projectedStopLossPrice = 0.0;
			if (m_longPosition)
			{
				//determine stop-loss price with buffer
				projectedStopLossPrice = IntradayLow;

				switch (StopLossPlacement)
				{
					case EStopLossPlacement.EntryDayMid:
						projectedStopLossPrice = (IntradayOpen + IntradayClose) / 2;
						break;
					case EStopLossPlacement.PreEntryDay:
						projectedStopLossPrice = m_dailyTimeframe.Low[0];
						break;
					case EStopLossPlacement.XDay:
						{
							int n = clampedBarsBack(m_dailyTimeframe, LookBack, 0, "XDay stop LookBack");   //RB-43/MBB: never read past the first bar or MaxBarsBack
							if (n > 0) projectedStopLossPrice = m_dailyTimeframe.Low.Lowest(n, 0);
						}
						break;
				}

				projectedStopLossPrice -= StopLossBuffer;
			}
			else
			{
				//determine stop-loss price with buffer
				projectedStopLossPrice = IntradayHigh;

				switch (StopLossPlacement)
				{
					case EStopLossPlacement.EntryDayMid:
						projectedStopLossPrice = (IntradayOpen + IntradayClose) / 2;
						break;
					case EStopLossPlacement.PreEntryDay:
						projectedStopLossPrice = m_dailyTimeframe.High[0];
						break;
					case EStopLossPlacement.XDay:
						{
							int n = clampedBarsBack(m_dailyTimeframe, LookBack, 0, "XDay stop LookBack");   //RB-43/MBB
							if (n > 0) projectedStopLossPrice = m_dailyTimeframe.High.Highest(n, 0);
						}
						break;
				}

				projectedStopLossPrice += StopLossBuffer;
			}

			if (m_projectedStopLossPrice != projectedStopLossPrice)
			{
				m_projectedStopLossPrice = projectedStopLossPrice;
				trace(ETraceLevel.Verbose, $"updateProjectedStopLoss - Price({m_projectedStopLossPrice})");
			}
		}

		protected int positionSize()
		{
			if (AbsoluteSize > 0)
			{
				trace(ETraceLevel.Verbose, $"positionSize - AbsoluteSize({AbsoluteSize})");
				return AbsoluteSize;
			}

			double risk = Math.Abs(IntradayClose - m_projectedStopLossPrice);
			double dollarRisk = dollarRiskPerUnit(risk, m_tradingTimeframe.Info.BigPointValue);   //RB-21: riskBasedPositionSize takes dollar risk per unit
			double equity = equityAvailable();
			int equitySize = m_tradingTimeframe.CloseValue != 0 ? (int)Math.Truncate((equity * MaxEquityPercent) / m_tradingTimeframe.CloseValue) : 0;
			int riskSize = riskBasedPositionSize(dollarRisk, MaxRiskBasedPercent, UseRoundLots);
			int volumeSize = volumeBasedPositionSize(m_dailyTimeframe, DEFAULT_VOLUME_LENGTH, 0, MaxVolumePercent, UseRoundLots);

			//determine final entry size - the final size must be smallest of the entry size non-zero values 
			int size = (int)Math.Min(equitySize, Math.Min(riskSize, volumeSize));
			if (size == 0)
				trace(ETraceLevel.Warning, $"positionSize - Size({size}) IntradayClose({IntradayClose}) StopLoss({m_projectedStopLossPrice}) Equity({equity}) EquityBasedSize({equitySize}) RiskBasedSize({riskSize}) VolumeBasedSize({volumeSize})");
			else
				trace(ETraceLevel.Verbose, $"positionSize - Size({size}) IntradayClose({IntradayClose}) StopLoss({m_projectedStopLossPrice}) Equity({equity}) EquityBasedSize({equitySize}) RiskBasedSize({riskSize}) VolumeBasedSize({volumeSize})");

			return size;
		}

		private void sendStopLoss()
		{
			if (StrategyInfo.MarketPosition != 0)
			{
				if (m_stopLossPrice > 0)   //RB-23: a short stop at 0 would fill at once
				{
					trace(ETraceLevel.Debug, $"sendStopLoss - sending {m_stopLossExit.Info.Name} at price StopLossPrice({m_stopLossPrice})");
					m_stopLossExit.Send(m_stopLossPrice);
				}
				else
					trace(ETraceLevel.Warning, $"sendStopLoss position is being held without a stop-loss price - StopLossPrice({m_stopLossPrice})");
			}
		}

		private void sendBreakEvenStop()
		{
			if (BreakEvenProfit > 0.0)
			{
				this.CurSpecOrdersMode = ESpecOrdersMode.PerContract;
				IMarketPosition position = Positions[0];
				double profit = StrategyInfo.AvgEntryPrice * BreakEvenProfit * Bars.Info.BigPointValue;   //RB-22: GenerateBreakEven takes currency, not a price
				trace(ETraceLevel.Debug, $"sendBreakEvenStop - sending breakeven stop ProfitPerPos({profit}) OpenProfit({position.OpenProfit}) RealizedProfit({position.Profit}) NetProfit({position.Profit + position.OpenProfit})");
				GenerateBreakEven(profit);
			}
		}

		private void processExit(double profitPercent, double positionSize, IOrderPriced order)
		{
			if (profitPercent == 0.0 || positionSize == 0.0)
			{
				trace(ETraceLevel.Debug, $"processExit - early exit OrderId({order.Info.Name}) ProfitPercent({profitPercent}) PositionSize({positionSize})");
				return;
			}

			if (CurrentPosition.Value == 0)
			{
				trace(ETraceLevel.Debug, $"processExit - early exit OrderId({order.Info.Name}) Position.Value({CurrentPosition.Value})");
				return;
			}

			double entryPrice = StrategyInfo.AvgEntryPrice;
			if (entryPrice <= 0.0)
			{
				trace(ETraceLevel.Debug, $"processExit - early exit EntryPrice({entryPrice})");
				return;
			}

			//RB-19: send the target limit every bar while in the position (waiting for a close beyond the target filled a bar late and past it)
			double targetPrice = (CurrentPosition.Value > 0) ? entryPrice * (1 + profitPercent) : entryPrice * (1 - profitPercent);
			int originalSize = m_originalSize > 0 ? m_originalSize : (int)Math.Abs(CurrentPosition.OpenLots);   //RB-20
			int qtyToExit = targetExitQty(originalSize, positionSize, (int)Math.Abs(CurrentPosition.OpenLots));
			trace(ETraceLevel.Debug, $"processExit - ProfitTarget({targetPrice}) OrderName({order.Info.Name}) OriginalSize({originalSize}) CurrentOpen({CurrentPosition.OpenLots}) QuantityToExit({qtyToExit}) OpenProfit({CurrentPosition.OpenProfit}) RealizedProfit({CurrentPosition.Profit}) NetProfit({CurrentPosition.Profit + CurrentPosition.OpenProfit})");

			if (qtyToExit > 0)
			{
				// RB-19 still sends the target every bar; the Info line is only on a change of order/target/qty (was 3 Info lines per bar in the position).
				string exitKey = order.Info.Name + "\u001f" + targetPrice.ToString("0.########", System.Globalization.CultureInfo.InvariantCulture) + "\u001f" + qtyToExit.ToString();
				string prev;
				if (!m_processExitLogKeys.TryGetValue(order.Info.Name, out prev) || prev != exitKey)
				{
					m_processExitLogKeys[order.Info.Name] = exitKey;
					trace(ETraceLevel.Info, $"processExit - sending exit order {order.Info.Name} ProfitTarget({profitPercent}%) ExitOrder({order.ID}) TargetPrice({targetPrice}) QuantityToExit({qtyToExit}) OpenProfit({CurrentPosition.OpenProfit}) RealizedProfit({CurrentPosition.Profit}) NetProfit({CurrentPosition.Profit + CurrentPosition.OpenProfit})");
				}
				else
					trace(ETraceLevel.Debug, $"processExit - sending exit order {order.Info.Name} ProfitTarget({profitPercent}%) ExitOrder({order.ID}) TargetPrice({targetPrice}) QuantityToExit({qtyToExit}) OpenProfit({CurrentPosition.OpenProfit}) RealizedProfit({CurrentPosition.Profit}) NetProfit({CurrentPosition.Profit + CurrentPosition.OpenProfit})");
				order.Send(targetPrice, qtyToExit);
			}
		}

		//static DateTime s_testDate = DateTime.Parse("12/04/2025");
		private void processEntryDayExtremeExit()
		{
			//if (m_tradingTimeframe.Time[0].Date == s_testDate.Date)
			//	Output.WriteLine("Test");

			if (CurrentPosition.Side == EMarketPositionSide.Flat || EntryDayExtremeCheck <= 0)
			{
				trace(ETraceLevel.Debug, $"processEntryDayExtremeExit - early exit Position.Value({CurrentPosition.Value}) EntryDayExtremeCheck({EntryDayExtremeCheck})");
				return;
			}

			DateTime entryDate = orderEntryTime(m_entryOrderName);
			if (entryDate == DateTime.MinValue)
			{
				trace(ETraceLevel.Error, $"processEntryDayExtremeExit - no entry date found, returning");
				return;
			}

			int daysCount = tradingDayCount(entryDate, m_tradingTimeframe.Time[0]);
			trace(ETraceLevel.Debug, $"processEntryDayExtremeExit - Entry date({entryDate.ToString("yyyy-MM-dd HH:mm:ss")}) DaysCount({daysCount})");
			if (daysCount >= ExecInfo.MaxBarsBack)
				trace(ETraceLevel.Error, $"processEntryDayExtremeExit - daysCount {daysCount} larger than MaxBarsBack {ExecInfo.MaxBarsBack}");

			if (daysCount >= EntryDayExtremeCheck)
			{
				//same Data2 daysCount shift as RB-15 on _BreakoutBase: find the entry day's bar by date
				int entryDayAgo;
				if (!dailyBarForDate(m_dailyTimeframe, entryDate, out entryDayAgo))
				{
					trace(ETraceLevel.Warning, $"processEntryDayExtremeExit - no daily bar for entry date {entryDate:yyyy-MM-dd} in the lookback, skipping the check");
					return;
				}
				double entryDayExtreme = CurrentPosition.Side == EMarketPositionSide.Long ? m_dailyTimeframe.High[entryDayAgo] : m_dailyTimeframe.Low[entryDayAgo];
				bool exitPosition = CurrentPosition.Side == EMarketPositionSide.Long ? m_tradingTimeframe.CloseValue <= entryDayExtreme : m_tradingTimeframe.Close[0] >= entryDayExtreme;
				trace(ETraceLevel.Debug, $"processEntryDayExtremeExit - EntryDayExtreme({entryDayExtreme}) Close({m_tradingTimeframe.CloseValue}) ExitPosition({exitPosition})");

				if (exitPosition)
				{
					trace(ETraceLevel.Info, $"processEntryDayExtremeExit - closing position with order {m_exitAll.Info.Name} Size({CurrentPosition.OpenLots})");
					m_exitAll.Send(m_entryDayExtremeOrderName);
				}
			}
		}

		private void flattenIfNotProfitable()
		{
			if (CurrentPosition.Side == EMarketPositionSide.Flat || FlattenIfNotProfitable <= 0)
			{
				trace(ETraceLevel.Debug, $"flattenIfNotProfitable - early exit Position.Value({CurrentPosition.Value}) FlattenIfNotProfitable({FlattenIfNotProfitable})");
				return;
			}

			DateTime entryDate = orderEntryTime(m_entryOrderName);
			if (entryDate == DateTime.MinValue)
			{
				trace(ETraceLevel.Error, $"flattenIfNotProfitable - no entry date found, returning");
				return;
			}

			int daysCount = tradingDayCount(entryDate, m_tradingTimeframe.Time[0]);
			trace(ETraceLevel.Debug, $"flattenIfNotProfitable - EntryDate({entryDate.ToString("yyyy-MM-dd HH:mm:ss")}) DaysCount({daysCount}) OpenProfit({CurrentPosition.OpenProfit}) RealizedProfit({CurrentPosition.Profit}) NetProfit({CurrentPosition.Profit + CurrentPosition.OpenProfit})");
			if (daysCount >= ExecInfo.MaxBarsBack)
				trace(ETraceLevel.Error, $"flattenIfNotProfitable - daysCount {daysCount} larger than MaxBarsBack {ExecInfo.MaxBarsBack}");

			//NOTE: We take into account both realized profit (Profit) and open profit into account to determine position profitability 
			if (daysCount >= FlattenIfNotProfitable && (CurrentPosition.Profit + CurrentPosition.OpenProfit) < 0.0)
			{
				trace(ETraceLevel.Info, $"flattenIfNotProfitable - closing position with order {m_exitAll.Info.Name} Size({CurrentPosition.Value}) OpenProfit({CurrentPosition.OpenProfit}) RealizedProfit({CurrentPosition.Profit}) NetProfit({CurrentPosition.Profit + CurrentPosition.OpenProfit})");
				m_exitAll.Send(m_flattenIfNotProfitableOrderName);
			}
		}

		private void flattenIfMaxPeriodReached()
		{
			if (CurrentPosition.Value == 0 || MaxHoldPeriod <= 0)
			{
				trace(ETraceLevel.Debug, $"flattenIfMaxPeriodReached - early exit Position.Value({CurrentPosition.Value}) MaxHoldPeriod({MaxHoldPeriod})");
				return;
			}

			DateTime entryDate = orderEntryTime(m_entryOrderName);
			if (entryDate == DateTime.MinValue)
			{
				trace(ETraceLevel.Error, $"flattenIfMaxPeriodReached - no entry date found, returning");
				return;
			}

			int daysCount = tradingDayCount(entryDate, m_tradingTimeframe.Time[0]);
			trace(ETraceLevel.Debug, $"flattenIfMaxPeriodReached - EntryDate({entryDate.ToString("yyyy-MM-dd HH:mm:ss")}) DaysCount({daysCount})");
			if (daysCount >= ExecInfo.MaxBarsBack)
				trace(ETraceLevel.Error, $"flattenIfMaxPeriodReached - daysCount {daysCount} larger than MaxBarsBack {ExecInfo.MaxBarsBack}");

			if (daysCount >= MaxHoldPeriod)
			{
				trace(ETraceLevel.Info, $"flattenIfMaxPeriodReached - closing position with order {m_exitAll.Info.Name} Size({CurrentPosition.Value}) OpenProfit({CurrentPosition.OpenProfit}) RealizedProfit({CurrentPosition.Profit}) NetProfit({CurrentPosition.Profit + CurrentPosition.OpenProfit})");
				m_exitAll.Send(m_maxHoldPeriodOrderName);
			}
		}
		// <rb-pure> RB-19/20/21
		/// <summary>RB-43: +1 when the fast MA is above the slow MA and both are rising from the previous Data3 bar, -1 when below and both falling, else 0 (consolidating).</summary>
		public static int marketTrend(double fast0, double fast1, double slow0, double slow1)
		{
			if (fast0 > slow0 && fast0 - fast1 > 0.0 && slow0 - slow1 > 0.0) return 1;
			if (fast0 < slow0 && fast0 - fast1 < 0.0 && slow0 - slow1 < 0.0) return -1;
			return 0;
		}

		/// <summary>RB-21: dollar risk per unit is the price distance times BigPointValue (1 for stocks).</summary>
		public static double dollarRiskPerUnit(double priceDistance, double bigPointValue)
		{
			return priceDistance * bigPointValue;
		}

		/// <summary>RB-19/20: exit qty is a percentage of the original size, never more than the current open size.</summary>
		public static int targetExitQty(int originalSize, double positionPercent, int currentOpen)
		{
			if (originalSize <= 0 || positionPercent <= 0 || currentOpen <= 0) return 0;
			int qty = (int)Math.Round(originalSize * positionPercent);
			return Math.Max(0, Math.Min(qty, currentOpen));
		}
		// </rb-pure>

	}
}