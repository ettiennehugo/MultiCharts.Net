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
	///		  Data2 (daily) is also the ADV20 series of the #159 sizer (AdvDataStream default 2, pr191-sizing-followup §3.3)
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
		public const double DEFAULT_REQUIRED_CLOSE_PERCENTILE = 0.5; //required close percentile - this is used to determine the entry size based on the average trading volume 
		public const int DEFAULT_ADV_DATA_STREAM = 2;   //pr191-sizing-followup §3.3 (Ettienne 2026-12-08 Q2): Data2 is already the daily timeframe (_EpisodicPivotBase BarsOfData(2)), so ADV20 reads it

		//types


		//properties
		[Input] public string StartTime { get; set; } //start time for the entry - this needs to be in the Exchange time zone
		[Input] public string EndTime { get; set; } //end time for the entry - this needs to be in the Exchange time zone
		[Input] public int EntriesPerTimeFilter { get; set; } //number of entries per time filter - this is used to determine the number of entries per time filter
		[Input] public double MinimumPercentageChange { get; set; } //gap up/down must be at least this minimum - this must always be a positive value, algoritm will flip it around if required
		[Input] public double MaximumPercentageChange { get; set; } //gap up/down clipped to this maximum to avoid pump-and-dump stocks - this must always be a positive value, algorithm will flip it around if required
		[Input] public int AbsoluteSize { get; set; } // fixed-contract opt-in; 0 = #159 ThreeCap default (pr191-sizing-followup §3.5)
		[Input] public double RequiredClosePercentile { get; set; } //required close percentile - this is used to determine the entry size based on the average trading volume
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
		// Input: AbsoluteSize
		// Purpose: fixed-contract opt-in; 0 = #159 ThreeCap default. Default 0. Greater than 0 sends AbsoluteSize contracts or shares and bypasses the sizer.
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }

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
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = DEFAULT_ADV_DATA_STREAM;   //#159 ThreeCap defaults (pr191-sizing-followup §3.1); AdvDataStream per §3.3 (Ettienne 2026-12-08 Q2)
			RequiredClosePercentile = DEFAULT_REQUIRED_CLOSE_PERCENTILE;
			StopLossBuffer = DEFAULT_STOP_LOSS_BUFFER;
			m_stpEntryOrderName = "EPStpLE";
			m_lmtEntryOrderName = "EPLmtLE";
			m_stpLE = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, m_stpEntryOrderName, EOrderAction.Buy));
			m_lmtLE = OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, m_lmtEntryOrderName, EOrderAction.Buy));
		}

		protected override void StartCalc()
		{
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   //#159: before base.StartCalc (validation and the loud failures run there)
			base.StartCalc();
			m_startTime = DateTime.ParseExact(StartTime, "HH:mm", null);
			m_endTime = DateTime.ParseExact(EndTime, "HH:mm", null);
			m_entriesPerTimeFilter = 0;
			m_previousPositionSide = 0;
			if (MinimumPercentageChange <= 0) throw new Exception("MinimumPercentageChange must be larger than zero.");
			if (MaximumPercentageChange <= 0) throw new Exception("MaximumPercentageChange must be larger than zero.");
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

			//pr191-sizing-followup §4.4: AbsoluteSize > 0 is the fixed opt-in; otherwise the #159 ThreeCap proposal at entryPrice with the
			//stop entryPrice - risk (RTH: IntradayLow - StopLossBuffer, RB-11; pre-/post-market: entryPrice - StopLossBuffer, RB-05).
			int size = AbsoluteSize;
			if (size <= 0)
			{
				if (!(risk > 0))
				{   //pre-/post-market with StopLossBuffer 0: no stop distance, so the sizer has no loss-side stop
					logSkip("risk not positive", "entry risk is not positive (StopLossBuffer " + StopLossBuffer.ToString("0.####") + ")");
					return;
				}
				size = proposeSize(+1, entryPrice, entryPrice - risk);
			}

			//log position size parameters and calculations
			if (size < 1)
			{
				trace(ETraceLevel.Debug, $"CalcBar - entry size is zero so no entry would be taken - AbsoluteSize({AbsoluteSize}) (#159 ThreeCap: see the SIZE skip line)");
				return; //do not enter if the size is zero
			}
			else
				trace(ETraceLevel.Debug, $"CalcBar - entry size {size} - AbsoluteSize({AbsoluteSize}) (#159 ThreeCap unless AbsoluteSize > 0)");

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