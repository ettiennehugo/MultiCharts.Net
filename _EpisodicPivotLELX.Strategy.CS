using System;
using System.Drawing;
using System.Linq;
using PowerLanguage.Function;
using ATCenterProxy.interop;

namespace PowerLanguage.Strategy
{
	///<summary>
	/// Episodic Pivot entry for instruments that have gapped up on earnings or some other catalyst.
	/// Data Feeds:
	///		1 Something like the 5-minute chart for the entry
	///		2 Daily chart for determining the moving averages used
	///	Entry Rules
	///	• Larger cap stocks(>10B) tend to move sideways to up, so you might need different trade management for them.
	///		○ 84% of large cap stocks tend to move sideways to upward for at least 5 days - this strategy just works on the inputs, any partitioning on fundamental factors need to be made in the portfolio manager
	///		○ Maybe user a slightly less percentage since these stocks do not necessarily move as quickly as smaller cap stocks.
	///
	///		1. Scan - stocks with upcoming earnings and stocks that are up pre-market (around 8am) 8%
	///			a.Check 8 to 10% gap up (defined as previous day's close vs current day open).
	///		2. Big volume on open and bar closes in the upper 10% to 25% - this is if you enter around the opening bars
	///		3. If earnings gap preferable high double and triple digit returns
	///		4. Best if stock comes out of base without being overextended to the up side
	///		5. Initial risk
	///			a.If you're trading the opening range then it would be the day low + 0.01 buffer price
	///			b.If you're entering on the premarket initial risk is the entry bar low.
	///		Notes
	///		○ IMPORTANT: Make sure that you have enough lookback bars to allow entries to be made, that includes any exit strategies paired with this entry strategy otherwise MC will not evaluate this strategy
	///		             for entry.
	///</summary>
	public class _EpisodicPivotLELX : _EpisodicPivotBase
	{
		//constants
		public const int DEFAULT_ENTRIES_PER_TIME_FILTER = 1; //number of entries per time filter - this is used to determine the number of entries per time filter
		public const double DEFAULT_MINIMUM_PERCENTAGE_CHANGE = 0.1;      //ignore stocks that fall below this minimum percentage change
		public const double DEFAULT_MAXIMUM_PERCENTAGE_CHANGE = 0.3;      //ignore stocks that have massive gap ups as to avoid parabolic moves that will just reverse
		public const double DEFAULT_MAXIMUM_EQUITY_PER_POS_PERCENT = 0.3; //per default don't enter positions larger than 30% of available equity
		public const double DEFAULT_RISK_BASED_ENTRY_PERCENT = 0.01;    //use 1% of equity for risk based entry
		public const double DEFAULT_REQUIRED_CLOSE_PERCENTILE = 0.5; //required close percentile - this is used to determine the entry size based on the average trading volume 
		public const int DEFAULT_VOLUME_LENGTH = 20;        //length of the volume for the entry size
		public const double DEFAULT_MAXIMUM_VOLUME_BASED_PERCENT = 0.2; //do not exceed 20% of the average trading volume for the entry size

		//types


		//properties
		[Input] public string StartTime { get; set; } //start time for the entry - this needs to be in the Exchange time zone
		[Input] public string EndTime { get; set; } //end time for the entry - this needs to be in the Exchange time zone
		[Input] public int EntriesPerTimeFilter { get; set; } //number of entries per time filter - this is used to determine the number of entries per time filter
		[Input] public double MinimumPercentageChange { get; set; } //gap up/down must be at least this minimum - this must always be a positive value, algoritm will flip it around if required
		[Input] public double MaximumPercentageChange { get; set; } //gap up/down clipped to this maximum to avoid pump-and-dump stocks - this must always be a positive value, algorithm will flip it around if required
		[Input] public int AbsoluteSize { get; set; } // [alternate A] Overrides the below position sizing parameters to take an absolute position size irrespective or risk/equity, this is the BIG HAMMER for position sizing use with caution, default 0 to disable, greater than 0 to enable.
		[Input] public double MaximumEquityPerPosPercent { get; set; } // [alternate B] maximum equity per position as a percentage of the available equity - this is used to determine the maximum position size for the entry
		[Input] public double RiskBasedEntryPercent { get; set; } // [alternate B] risk based entry percentage - this is used to base the position size as a percentage of the euity based on the risk taken, set to zero to disable risk based entries
		[Input] public double MaximumVolumeBasedPercent { get; set; } // [alternate B] maximum volume based percentage - this is used to determine the entry size based on the average trading volume\
		[Input] public double RequiredClosePercentile { get; set; } //required close percentile - this is used to determine the entry size based on the average trading volume
		[Input] public bool UseRoundLots { get; set; } //use round lots for the entry size - this is used to determine the entry size based on the average trading volume

		//attribute
		private IOrderPriced m_stpLE;
		private IOrderPriced m_lmtLE;
		private DateTime m_startTime;
		private DateTime m_endTime;
		private DateTime m_previousDayFilter;
		private int m_entriesPerTimeFilter;
		private int m_previousPositionSide;

		//interface methods
		public _EpisodicPivotLELX(object _ctx) : base(_ctx) { }

		protected override void Create()
		{
			base.Create();
			StartTime = DEFAULT_START_TIME;
			m_startTime = DateTime.ParseExact(StartTime, "HH:mm", null);
			EndTime = DEFAULT_END_TIME;
			m_endTime = DateTime.ParseExact(EndTime, "HH:mm", null);
			EntriesPerTimeFilter = DEFAULT_ENTRIES_PER_TIME_FILTER;
			m_previousDayFilter = DateTime.MinValue;
			MinimumPercentageChange = DEFAULT_MINIMUM_PERCENTAGE_CHANGE;
			MaximumPercentageChange = DEFAULT_MAXIMUM_PERCENTAGE_CHANGE;
			AbsoluteSize = 0;
			MaximumEquityPerPosPercent = DEFAULT_MAXIMUM_EQUITY_PER_POS_PERCENT;
			RiskBasedEntryPercent = DEFAULT_RISK_BASED_ENTRY_PERCENT;
			MaximumVolumeBasedPercent = DEFAULT_MAXIMUM_VOLUME_BASED_PERCENT;
			RequiredClosePercentile = DEFAULT_REQUIRED_CLOSE_PERCENTILE;
			UseRoundLots = false;
			StopLossBuffer = DEFAULT_STOP_LOSS_BUFFER;
			m_stpEntryOrderName = "EPStpLE";
			m_lmtEntryOrderName = "EPLmtLE";
			m_stpLE = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, m_stpEntryOrderName, EOrderAction.Buy));
			m_lmtLE = OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, m_lmtEntryOrderName, EOrderAction.Buy));
		}

		protected override void StartCalc()
		{
			base.StartCalc();
			m_startTime = DateTime.ParseExact(StartTime, "HH:mm", null);
			m_endTime = DateTime.ParseExact(EndTime, "HH:mm", null);
			m_entriesPerTimeFilter = 0;
			m_previousPositionSide = 0;
			if (MinimumPercentageChange <= 0) throw new Exception("MinimumPercentageChange must be larger than zero.");
			if (MaximumPercentageChange <= 0) throw new Exception("MaximumPercentageChange must be larger than zero.");
			if (MaximumEquityPerPosPercent <= 0 || MaximumEquityPerPosPercent > 1) throw new Exception("MaximumEquityPerPosPercent must be larger than zero and less then one.");
			if (RiskBasedEntryPercent < 0 || RiskBasedEntryPercent > 1) throw new Exception("RiskBasedEntryPercent must be larger than or equal to zero and less than one.");
			if (MaximumVolumeBasedPercent <= 0 || MaximumVolumeBasedPercent > 1) throw new Exception("MaximumVolumeBasedPercent must be larger than zero and less than one.");
			if (RequiredClosePercentile < 0 || RequiredClosePercentile > 1) throw new Exception("RequiredClosePercentile must be larger than or equal to zero and less than one.");
			if (StopLossBuffer < 0) throw new Exception("StopLossBuffer must be larger than or equal to zero.");
		}

		//static DateTime s_testDate = DateTime.Parse("04/29/2026");

		protected override void CalcBar()
		{
			base.CalcBar();
			if (!m_exchangeTimeZone) logSkip("not exchange time", "chart TimeZone is not Exchange (RB-24): entries are disabled");
			if (!m_exchangeTimeZone) return;   //RB-24: entries disabled unless the chart is in Exchange time

      //if (Bars.Time[0].Date == s_testDate.Date)
			//	Output.WriteLine("TestPoint");

			if (Environment.CalcReason == CalculationReason.OrderFilled || (StrategyInfo.MarketPosition != 0 && m_previousPositionSide == 0)) m_entriesPerTimeFilter++;  //backtester do not send order filled messages to we need to compare position sizes between bars
			m_previousPositionSide = StrategyInfo.MarketPosition;
			if (Environment.CalcReason != CalculationReason.Default || m_minuteTimeFrame.Status != EBarState.Close) return;

			//check for enough data and implement time filter
			if (m_minuteTimeFrame.Time[0].TimeOfDay < m_startTime.TimeOfDay || m_minuteTimeFrame.Time[0].TimeOfDay > m_endTime.TimeOfDay)
			{
				m_entriesPerTimeFilter = 0;
				logSkip("entry window", "time " + m_minuteTimeFrame.Time[0].ToString("HH:mm") + " is outside " + m_startTime.ToString("HH:mm") + "-" + m_endTime.ToString("HH:mm"));
				return;
			}
			if (m_previousDayFilter.Date != m_minuteTimeFrame.Time[0].Date) m_entriesPerTimeFilter = 0;
			m_previousDayFilter = m_minuteTimeFrame.Time[0].Date;
			if (StrategyInfo.MarketPosition != 0) return; //do not enter if there is already a position
			if (barsAvailable(m_dailyTimeFrame) < 2) { logSkip("not enough daily bars", "daily bars " + barsAvailable(m_dailyTimeFrame) + " < 2"); return; }
			if (m_entriesPerTimeFilter >= EntriesPerTimeFilter)
			{
				trace(ETraceLevel.Debug, $"CalcBar - entries per time filter reached - returning");
				return; //do not enter if the number of entries per time filter is reached
			}

			//check if the stock has gapped up
			if (m_dailyTimeFrame.Close[0] == 0)
			{
				trace(ETraceLevel.Debug, $"CalcBar - previous daily timeframe close is zero - returning");
				return; //avoid division by zero
			}

			double percentageChange = (IntradayOpen - m_dailyTimeFrame.Close[0]) / m_dailyTimeFrame.Close[0]; //NOTE: We're using the close instead of the high as the close is considered the previous days sentiment (not the high).
			if (percentageChange < MinimumPercentageChange || percentageChange > MaximumPercentageChange)
			{
				trace(ETraceLevel.Debug, $"CalcBar - percentage change {percentageChange} not in range of {MinimumPercentageChange} to {MaximumPercentageChange} - returning");
				logSkip("percentage change not in range", "see the trace line above");
				return; //ignore stocks that do not meet the gap up criteria
			}

			//current bar low must be above the open, we don't want to enter on a down day as the stock is moving lower
			if (m_minuteTimeFrame.Close[0] < IntradayOpen)
			{
				trace(ETraceLevel.Debug, $"CalcBar - current bar close ({m_minuteTimeFrame.Close[0]}) is below intraday open ({IntradayOpen}) - don't take entry on a down day.");
				return;
			}

			//required close percentile
			double range = m_minuteTimeFrame.High[0] - m_minuteTimeFrame.Low[0];
			if (range == 0)
			{
				trace(ETraceLevel.Debug, "CalcBar - unable to compute close percentile due to zero bar range.");
				logSkip("close percentile", "see the trace line above");
				return; //avoid division by zero
			}

			double closeLowDelta = m_minuteTimeFrame.Close[0] - m_minuteTimeFrame.Low[0];
			double closePercentile = closeLowDelta / range;
			if (closePercentile < RequiredClosePercentile)
			{
				trace(ETraceLevel.Debug, $"CalcBar - close percentile {closePercentile} < {RequiredClosePercentile} returning");
				return; //ignore stocks that do not meet the close percentile criteria
			}

			//determine projected entry price and risk based on time of entry
			double entryPrice = 0.0;
			double risk = 0.0;
			if (m_minuteTimeFrame.Time[0].TimeOfDay >= m_marketOpenTime.TimeOfDay && m_minuteTimeFrame.Time[0].TimeOfDay <= m_marketCloseTime.TimeOfDay)
			{
				entryPrice = m_minuteTimeFrame.Close[0];
				risk = rthRisk(entryPrice, IntradayLow, StopLossBuffer);    //RB-11: distance to the stop IntradayLow - StopLossBuffer. NOTE: Here we use the LOW and not the open as this might be a reentry.
				if (risk <= 0)
				{
					trace(ETraceLevel.Debug, $"CalcBar - entry skipped: risk {risk} <= 0 (entry {entryPrice}, intraday low {IntradayLow}, buffer {StopLossBuffer})");
					logSkip("risk not positive", "entry risk is not positive");
					return;
				}
			}
			else
			{
				entryPrice = m_minuteTimeFrame.StatusLine.Ask;

				//adjust entry price for backtesting purposes since StatusLine.Ask is not set during backtesting only during real-time trading
				if (!Environment.IsRealTimeCalc || entryPrice <= 0)
				{
					//fallback for backtesting – use a small premium above the bar close
					entryPrice = m_minuteTimeFrame.Close[0] * 1.001;
					trace(ETraceLevel.Warning, $"CalcBar - backtest fallback using close price {entryPrice} instead of Ask");
				}

				risk = preMarketEntryRisk(StopLossBuffer);   //RB-05: the pre-/post-market stop is entry - StopLossBuffer, so the risk is the buffer (was entry - buffer, a price)
			}

			//default entry size to absolute size since it's the override
			int equityBasedSize = 0;
			int riskBasedSize = 0;
			int volumeBasedSize = 0;

			int size = AbsoluteSize;
			if (size <= 0)
			{
				//determine the entry size based on the available equity, risk and volume
				equityBasedSize = equityBasedPositionSize(entryPrice + StopLossBuffer, MaximumEquityPerPosPercent, UseRoundLots);  //+ StopLoss buffer to ensure sizing takes into account that actual exit is sent at SL - StopLossBuffer
				riskBasedSize = riskBasedPositionSize(risk, RiskBasedEntryPercent, UseRoundLots);
				volumeBasedSize = volumeBasedPositionSize(m_dailyTimeFrame, DEFAULT_VOLUME_LENGTH, 0, MaximumVolumeBasedPercent, UseRoundLots);

				//determine final entry size - the final size must be smallest of the entry size non-zero values 
				size = pickSize(equityBasedSize, riskBasedSize, volumeBasedSize, RiskBasedEntryPercent > 0);   //RB-26: percent 0 leaves risk out of the min
			}

			//log position size parameters and calculations
			if (size == 0)
			{
				trace(ETraceLevel.Warning, $"CalcBar - entry size is zero so no entry would be taken - AbsoluteSize({AbsoluteSize}) EquityBasedSize({equityBasedSize}) RiskBasedSize({riskBasedSize}) VolumeBasedSize({volumeBasedSize})");
				noteSkip("size 0");
				return; //do not enter if the size is zero
			}
			else
				trace(ETraceLevel.Debug, $"CalcBar - entry size {size} computed using these size calculations - AbsoluteSize({AbsoluteSize}) EquityBasedSize({equityBasedSize}) RiskBasedSize({riskBasedSize}) VolumeBasedSize({volumeBasedSize})");

			//check whether we are trading in market hours or pre-/post-market hours
			if (m_minuteTimeFrame.Time[0].TimeOfDay >= m_marketOpenTime.TimeOfDay && m_minuteTimeFrame.Time[0].TimeOfDay <= m_marketCloseTime.TimeOfDay)
			{
				trace(ETraceLevel.Info, $"CalcBar - {m_minuteTimeFrame.Time[0]} - market hours entry order {m_stpLE.Info.Name} - Price({entryPrice}) Size({size}) PctChange({percentageChange}) ClosePercentile({closePercentile})");
				m_stpLE.Send(entryPrice, size);
			}
			else
			{
				trace(ETraceLevel.Info, $"CalcBar - {m_minuteTimeFrame.Time[0]} - pre-/post-market hours entry order {m_lmtLE.Info.Name} - Price({entryPrice}) Size({size}) PctChange({percentageChange}) ClosePercentile({closePercentile})");
				m_lmtLE.Send(entryPrice, size);
			}
		}
		//methods


	}
}