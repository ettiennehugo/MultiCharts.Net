﻿using ATCenterProxy.interop;
using PowerLanguage.Function;
using PriceAction;
using System;
using System.Drawing;
using System.Linq;

namespace PowerLanguage.Strategy {
	/// <summary>
	/// Requires an exchange-time RTH session on the primary/daily feeds (RequestTimeZone.Exchange). A local-time or extended-hours chart disables entries (RB-24).
	/// Parabolic Short SE - this strategy is used to enter a short position when a bearish bar or lower high is formed after a parabolic bullish move up.
	/// The strategy uses the price action analysis to determine the entry point and the exit point.
	/// Timeframes used:
	///		Primary: 1/5 minute chart for the entry
	///		Secondary: 5-/15-/30-minutes/hourly - used for price action analysis
	///		Daily timeframe
	///	Entry:
	///	 * If EntryStrategy is set to FirstBearishBar the entry is made on the primary timeframe bearish bar
	///	 * If EntryStrategy is set to FirstLowerHigh the entry is made on the secondary timeframe when a lower high forms.
	///	 
	/// Exit:
	///  * Initial stop loss is at the high of the day.
	///  * Trailing stop is placed at every lower high that forms on the 15-minute timeframe.
	///	 * First exit is when the retracement percentage from the high of the day is reached. 
	///	 * Complete exit is on the trailing stop - break of the most recent lower high.
	/// </summary>
	public class _ParabolicShortSESX : _CustomSignal
	{
		//types
		public enum EEntryStrategy
		{
			FirstBearishBar,    //enter on the close of the first bearish bar, this will be an early entry with higher risk to be stopped out with a larger trade size since it would be a tight entry from the day high
			FirstLowerHigh,     //enter on the first lower high that formed, this will be a later entry with lower risk to be stopped out but smaller trade size
		}

		public enum EExitDaysCountStrategy
		{
			CalendarDays,       //exit based on a number of calendar days, used as the default as this is the less risky trade management strategy
			TradingDays         //exit based on a number of trading days, note that this could increase your risk since the strategy might hold positions over weekends
		};

		public enum EReentryStrategy
		{
			Always,							//just reenter always when an entry is signalled and entries are left 
			LossOnly,						//reenter only if the current day has not had a winning trade
			WinsOnly,						//reenter only if the current day had not had a losing trade
			PLPositive,					//reenter only if the daily P/L is positive
			PLNegative,					//reenter only if the daily P/L is negative
		};

		//constants
		public const string DEFAULT_START_TIME = "09:30"; //stock market regular open time
		public const string DEFAULT_END_TIME = "16:00";   //stock market regular close time
		public const int DEFAULT_PARABOLIC_GROWTH_LENGTH = 5;	//price growth length on the daily timeframe to use to measure whether this is a parabolic move
		public const double DEFAULT_PARABOLIC_GROWTH_FACTOR = 3.0;	//price growth on the daily timeframe, price needs to grow by this factor to be considered a parabolic move over the given price growth length above 
		public const int DEFAULT_FRACTAL_LAYERS = 3; //number of fractal layers to use for the price action analysis
		public const double DEFAULT_FACTOR_CLOSE = 0.05; //factor close - user a more finely tuned factor close to determine lower highs, this uses 5% of the ATR as parabolic shorts can have huge bar moves
		public const int DEFAULT_ABSOLUTE_SIZE = 0; //default absolute size to control the entry size exactly
		public const double DEFAULT_MAXIMUM_EQUITY_PER_POS_PERCENT = 0.15; //per default don't enter positions larger than 15% of available equity
		public const double DEFAULT_RISK_BASED_ENTRY_PERCENT = 0.0075; //use 0.75% of equity for risk based entry
		public const bool DEFAULT_USE_ROUND_LOTS = false; // per default don't use round lot
		public const double DEFAULT_CLOSE_PERCENTILE = 0.5; //required close percentile - this is used to determine the entry size based on the average trading volume 
		public const double DEFAULT_VOLUME_PERCENTILE = 0.5; //required volume percentile - this is used to determine the entry size based on the average trading volume
		public const int DEFAULT_REENTRY_COUNT = 1; //reentry count to use if the strategy get stopped out
		public const EReentryStrategy DEFAULT_REENTRY_STRATEGY = EReentryStrategy.Always;	//always reenter per default
		public const int DEFAULT_VOLUME_LENGTH = 20; //length of the volume period to use for the volume based entry size
		public const double DEFAULT_MAXIMUM_VOLUME_BASED_PERCENT = 0.2; //maximum volume based percentage - this is used to determine the entry size based on the average trading volume
		public const double DEFAULT_RETRACEMENT_EXIT_PERCENT = 0.5; //exit percentage - this is used to determine the exit percentage based on the entry date
		public const int DEFAULT_EXIT_DAYS_COUNT = 3; //number of days to exit the full position
		public const string DEFAULT_EXIT_TIME = "15:35"; //exit time for the full position

		//properties
		[Input] public string StartTime { get; set; } //start time for the entry
		[Input] public string EndTime { get; set; } //end time for the entry
		[Input] public int ParabolicGrowthLength { get; set; }	//period length on the daily timeframe to detect the parabolic move
		[Input] public double ParabolicGrowthFactor { get; set; }	//growth factor on the daily timeframe to be considered a parabolic move, can be considered a percentage, e.g. 3.0 would mean the price needs to tripe before considered a parabolic move
		[Input] public EEntryStrategy EntryStrategy { get; set; } //entry strategy to use for the short entry
		[Input] public int AbsoluteSize { get; set; } // [alternate A] Overrides the below position sizing parameters to take an absolute position size irrespective or risk/equity, this is the BIG HAMMER for position sizing use with caution, default 0 to disable, greater than 0 to enable.
		[Input] public double MaximumEquityPerPosPercent { get; set; } // [alternate B] maximum equity per position as a percentage of the available equity - this is used to determine the maximum position size for the entry
		[Input] public double RiskBasedEntryPercent { get; set; } // [alternate B] risk based entry percentage - this is used to base the position size as a percentage of the euity based on the risk taken, set to zero to disable risk based entries
		[Input] public double MaximumVolumeBasedPercent { get; set; } // [alternate B] maximum volume based percentage - this is used to determine the entry size based on the average trading volume
		[Input] public double ClosePercentile { get; set; } //required close percentile - this is used to determine the entry size based on the average trading volume
		[Input] public double VolumePercentile { get; set; } //required volume percentile - this is used to determine the entry size based on the average trading volume
		[Input] public bool UseRoundLots { get; set; } //use round lots for the entry size - this is used to determine the entry size based on the average trading volume
		[Input] public int ReentryCount { get; set; }	//reentry count if the strategy gets stopped out 
		[Input] public EReentryStrategy ReentryStrategy { get; set; } //reentry strategy if a signal is given and reentry are left
		[Input] public double RetracementExitPercent { get; set; } //exit percentage - this is used to determine the exit percentage based on the entry date
		[Input] public EExitDaysCountStrategy ExitDaysCountStrategy { get; set; } //exit days count strategy - this is used to determine the exit days count based on the entry date
		[Input] public int ExitDaysCount { get; set; } //full exit days count - this is used to determine the full exit days count based on the entry date
		[Input] public bool ExitFriday { get; set; } //exit on Fridays - this will exit the position on Fridays if required
		[Input] public string ExitTime { get; set; } //exit time - this will exit the position at the specified time

		//attribute
		private PriceActionAnalysis m_priceAction;
		private PowerLanguage.Function._VolumePercentile m_volumePercentile;
		private DateTime m_startTime;
		private DateTime m_endTime;
		private IOrderPriced m_se;
		private IInstrument m_primaryTimeFrame;
		private IInstrument m_secondaryTimeFrame;
		private IInstrument m_dailyTimeFrame;
		private DateTime m_exitTime;
		private DateTime m_entryDate;
		private double m_stopLoss;
		private double m_entryDayHigh;   //RB-10: running max of the Data1 highs on the entry date, frozen once that session ends
		private IOrderMarket m_sxPartial;
		private IOrderMarket m_sxAll;
		private IOrderPriced m_sxStopLoss;
		private bool m_retracementExitFilled;
		private bool m_retracementExitSent;    //RB-31: SxP was sent; the flag is set once |position| drops
		private int m_sizeAtRetracementSend;
		private bool m_exchangeTimeZone;       //RB-24
		private bool m_priceActionChanged;
		private bool m_lowerHighDetected;
		private int m_entryCount;
		private DateTime m_previousDateTime;
		private int m_previousPositionSide;
		private int m_previousDayCount;
		private int m_startWinTrades;
		private int m_startLosTrades;
		private int m_startTotalTrades;
		private int m_todayWins;
		private int m_todayLosses;
		private int m_todayTrades;
		private double m_todayPL;
		private DateTime m_lastDate;
		private bool m_initializedToday;
		private bool m_onlyWinningTrades;
		private bool m_onlyLosingTrades;
		private double m_startNetProfit;
		private bool m_todayPositivePL;
		private bool m_todayNegativePL;

		//interface methods
		public _ParabolicShortSESX(object _ctx) : base(_ctx) { }

		protected override void Create()
		{
			base.Create();
			StartTime = DEFAULT_START_TIME;
			m_startTime = DateTime.ParseExact(StartTime, "HH:mm", null);
			EndTime = DEFAULT_END_TIME;
			m_endTime = DateTime.ParseExact(EndTime, "HH:mm", null);
			ParabolicGrowthLength = DEFAULT_PARABOLIC_GROWTH_LENGTH;
			ParabolicGrowthFactor = DEFAULT_PARABOLIC_GROWTH_FACTOR;
			EntryStrategy = EEntryStrategy.FirstLowerHigh;
			AbsoluteSize = DEFAULT_ABSOLUTE_SIZE;
			MaximumEquityPerPosPercent = DEFAULT_MAXIMUM_EQUITY_PER_POS_PERCENT;
			RiskBasedEntryPercent = DEFAULT_RISK_BASED_ENTRY_PERCENT;
			MaximumVolumeBasedPercent = DEFAULT_MAXIMUM_VOLUME_BASED_PERCENT;
			ClosePercentile = DEFAULT_CLOSE_PERCENTILE;
			VolumePercentile = DEFAULT_VOLUME_PERCENTILE;
			UseRoundLots = DEFAULT_USE_ROUND_LOTS; ;
			ReentryCount = DEFAULT_REENTRY_COUNT;
			m_volumePercentile = new PowerLanguage.Function._VolumePercentile(this);
			m_se = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "Se", EOrderAction.SellShort));

			RetracementExitPercent = DEFAULT_RETRACEMENT_EXIT_PERCENT;
			ExitDaysCountStrategy = EExitDaysCountStrategy.CalendarDays;
			ExitDaysCount = DEFAULT_EXIT_DAYS_COUNT;
			ExitTime = DEFAULT_EXIT_TIME;
			m_exitTime = DateTime.ParseExact(DEFAULT_EXIT_TIME, "HH:mm", null);
			ExitFriday = true;
			m_entryCount = 0;
			m_previousPositionSide = 0;
			m_sxPartial = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "SxP", EOrderAction.BuyToCover));
			m_sxAll = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "SxA", EOrderAction.BuyToCover));
			m_sxStopLoss = OrderCreator.Stop(new SOrderParameters(Contracts.Default, "SxSL", EOrderAction.BuyToCover));
			m_previousDateTime = DateTime.MinValue;
		}

		protected override void StartCalc()
		{
			base.StartCalc();
			m_startTime = DateTime.ParseExact(StartTime, "HH:mm", null);
			m_endTime = DateTime.ParseExact(EndTime, "HH:mm", null);
			if (ParabolicGrowthLength <= 0) throw new Exception("ParabolicGrowthLength needs to be a positive number.");
			if (ParabolicGrowthFactor <= 0) throw new Exception("ParabolicGrowthFactor needs to be a positive number.");
			if (MaximumEquityPerPosPercent <= 0 || MaximumEquityPerPosPercent > 1) throw new Exception("MaximumEquityPerPosPercent must be larger than zero and less then one.");
			if (RiskBasedEntryPercent < 0 || RiskBasedEntryPercent > 1) throw new Exception("RiskBasedEntryPercent must be larger than or equal to zero and less than one.");
			if (MaximumVolumeBasedPercent <= 0 || MaximumVolumeBasedPercent > 1) throw new Exception("MaximumVolumeBasedPercent must be larger than zero and less than one.");
			if (ClosePercentile < 0 || ClosePercentile > 1) throw new Exception("RequiredClosePercentile must be larger than or equal to zero and less than one.");
			if (RetracementExitPercent <= 0 || RetracementExitPercent > 1) throw new Exception("RetracementExitPercent must be larger than zero and less/equal to one.");
			if (ExitDaysCount <= 0) throw new Exception("ExitDaysCount must be larger than zero.");
			m_exitTime = DateTime.ParseExact(ExitTime, "HH:mm", null);

			m_priceAction = new PriceActionAnalysis(DEFAULT_FRACTAL_LAYERS);
			m_priceAction.FactorClose = DEFAULT_FACTOR_CLOSE;
			m_primaryTimeFrame = BarsOfData(1);
			m_secondaryTimeFrame = BarsOfData(2);
			m_dailyTimeFrame = BarsOfData(3);
			m_exchangeTimeZone = Bars.Info.TimeZone == RequestTimeZone.Exchange
				&& m_primaryTimeFrame.Info.TimeZone == RequestTimeZone.Exchange
				&& m_dailyTimeFrame.Info.TimeZone == RequestTimeZone.Exchange;
			if (!m_exchangeTimeZone)
				trace(ETraceLevel.Error, "StartCalc - TimeZone is not Exchange; entries are disabled. Use an exchange-time RTH session (RB-24).");
			m_retracementExitSent = false;
			m_sizeAtRetracementSend = 0;
			m_volumePercentile.Instrument = m_primaryTimeFrame;
			m_entryDate = DateTime.MinValue;
			m_stopLoss = -1;
			m_entryDayHigh = -1;
			m_previousDayCount = -1;

			m_lastDate = DateTime.MinValue;
			m_initializedToday = false;
			m_onlyWinningTrades = false;
			m_onlyLosingTrades = false;
			m_todayPositivePL = false;
			m_todayNegativePL = false;

			m_retracementExitFilled = false; m_retracementExitSent = false; m_sizeAtRetracementSend = 0;
			m_priceActionChanged = false;
			m_lowerHighDetected = false;
		}

		protected override void CalcBar()
		{
			base.CalcBar();

			//setup state to measure daily winners/losers and P/L for reentries
			DateTime barDate = Bars.Time[0].Date;
			if (barDate > m_lastDate)
			{
				m_startWinTrades = NumWinTrades;
				m_startLosTrades = NumLosTrades;
				m_startTotalTrades = TotalTrades;
				m_lastDate = barDate;
				m_initializedToday = true;
				m_startNetProfit = NetProfit;
				trace(ETraceLevel.Debug, $"State for new day - InitializedToday({m_initializedToday}) StartWinTrades({m_startWinTrades}) StartLosTrades({m_startLosTrades}) StartTotalTrades({m_startTotalTrades}) StartNetProfit({m_startNetProfit})");
			}
			//first calculation after enabling the strategy mid-day
			else if (!m_initializedToday && Environment.IsRealTimeCalc)
			{
				//snapshot now (best we can do without scanning history)
				m_startWinTrades = NumWinTrades;
				m_startLosTrades = NumLosTrades;
				m_startTotalTrades = TotalTrades;
				m_initializedToday = true;
				m_startNetProfit = NetProfit;
				trace(ETraceLevel.Debug, $"State for new day (real-time calculation) - InitializedToday({m_initializedToday}) StartWinTrades({m_startWinTrades}) StartLosTrades({m_startLosTrades}) StartTotalTrades({m_startTotalTrades}) StartNetProfit({m_startNetProfit})");
			}

			m_todayWins = NumWinTrades - m_startWinTrades;
			m_todayLosses = NumLosTrades - m_startLosTrades;
			m_todayTrades = TotalTrades - m_startTotalTrades;
			m_todayPL = NetProfit - m_startNetProfit;
			m_onlyWinningTrades = (m_todayTrades == 0) || (m_todayLosses == 0);		//NOTE: When we have not had any trades we need to at least enter one trade to determine win only state.
			m_onlyLosingTrades = (m_todayTrades == 0) || (m_todayWins == 0); //NOTE: When we have not had any trades we need to at least enter one trade to determine lose only state.
			m_todayPositivePL = m_todayPL >= 0;	//NOTE: We allow entry on flat P/L otherwise you can never get an entry.
			m_todayNegativePL = m_todayPL <= 0; //NOTE: We allow entry on flat P/L otherwise you can never get an entry.

			if (m_secondaryTimeFrame.Status == EBarState.Close)
			{
				m_priceActionChanged = m_priceAction.Analyse(m_secondaryTimeFrame.Time[0], m_secondaryTimeFrame.Open[0], m_secondaryTimeFrame.High[0], m_secondaryTimeFrame.Low[0], m_secondaryTimeFrame.Close[0], m_secondaryTimeFrame.Volume[0]);
				m_lowerHighDetected = m_priceAction.AnalysisState.lowerHigh;
			}

			if (PositionSide == 0)
			{
				m_retracementExitFilled = false; m_retracementExitSent = false; m_sizeAtRetracementSend = 0;
				m_entryDate = DateTime.MinValue;
				m_stopLoss = -1;
				m_entryDayHigh = -1;
				m_previousDayCount = -1;
				if (EntryStrategy == EEntryStrategy.FirstBearishBar)
					entryFirstBearishBar();
				else
					entryFirstLowerHigh();
			}
			else
				exit();

			if (PositionSide != 0 && m_previousPositionSide == 0) m_entryCount++;
			m_previousPositionSide = PositionSide;
			if (m_primaryTimeFrame.Time[0].Date != m_previousDateTime.Date) m_entryCount = 0;
			m_previousDateTime = m_primaryTimeFrame.Time[0].Date;
		}

		//methods
		protected void entryFirstBearishBar() {
			if (!entriesLeft("entryFirstBearishBar")) return;

			if (m_primaryTimeFrame.Status != EBarState.Close || m_primaryTimeFrame.CurrentBar < 2) return;

			if (barsAvailable(m_dailyTimeFrame) < 10) { logSkip("not enough daily bars", "daily bars " + barsAvailable(m_dailyTimeFrame) + " < 10"); return; } //ensure we have enough daily bars to evaluate rest of the entry criteria
			if (!hasBarsBack(m_dailyTimeFrame, 1, ParabolicGrowthLength, "parabolic growth Close[ParabolicGrowthLength]")) { logSkip("parabolic growth unreadable", "Close[ParabolicGrowthLength] does not fit history/MaxBarsBack"); return; }

			//ensure that the daily timeframe has a significant move up, this is used to filter out stocks that are not moving enough
			if (m_primaryTimeFrame.Close[0] / m_dailyTimeFrame.Close[ParabolicGrowthLength] < ParabolicGrowthFactor)
			{
				trace(ETraceLevel.Debug, $"entryFirstBearishBar skipped - parabolic move of factor {ParabolicGrowthFactor} not detected over {ParabolicGrowthLength} days ({m_primaryTimeFrame.Close[1] / m_dailyTimeFrame.Close[ParabolicGrowthLength]} < {ParabolicGrowthFactor})");
				logSkip("parabolic growth", "close / close[ParabolicGrowthLength] is below ParabolicGrowthFactor(" + ParabolicGrowthFactor.ToString("0.##") + ")");
				return;
			}
			trace(ETraceLevel.Debug, $"entryFirstBearishBar - parabolic move of factor {ParabolicGrowthFactor} detected over {ParabolicGrowthLength} days ({m_primaryTimeFrame.Close[0] / m_dailyTimeFrame.Close[ParabolicGrowthLength]} >= {ParabolicGrowthFactor})");

			// only enter if the time filter is met
			if (!m_exchangeTimeZone) { logSkip("not exchange time", "chart TimeZone is not Exchange (RB-24): entries are disabled"); return; }
			if (m_primaryTimeFrame.Time[0].TimeOfDay < m_startTime.TimeOfDay || m_primaryTimeFrame.Time[0].TimeOfDay > m_endTime.TimeOfDay) { logSkip("entry window", "time " + m_primaryTimeFrame.Time[0].ToString("HH:mm") + " is outside " + m_startTime.ToString("HH:mm") + "-" + m_endTime.ToString("HH:mm")); return; }
			if (ExitFriday && m_primaryTimeFrame.Time[0].DayOfWeek == DayOfWeek.Friday && m_primaryTimeFrame.Time[0].TimeOfDay >= m_exitTime.TimeOfDay) { logSkip("Friday exit window", "Friday at/after " + m_exitTime.ToString("HH:mm") + " (RB-32)"); return; }

			// we only enter on the first bearish bar
			if (m_primaryTimeFrame.Open[0] < m_primaryTimeFrame.Close[0]) { logSkip("bar not bearish", "open(" + m_primaryTimeFrame.Open[0].ToString("0.##") + ") < close(" + m_primaryTimeFrame.Close[0].ToString("0.##") + ")"); return; }

			trace(ETraceLevel.Debug, $"entryFirstBearishBar - bearish bar detected");

			//determine the risk based on the entry bar close and the day high
			double risk = IntradayHigh - m_primaryTimeFrame.Close[0];

			//determine the entry size based on the available equity, risk and volume
			int size = entryPositionSize(risk);
			if (size == 0)
			{
				trace(ETraceLevel.Error, $"entryFirstBearishBarShort - entry on bearish bar at {m_primaryTimeFrame.Close[0]} failed due to zero size. Risk {risk} IntradayHigh {IntradayHigh} EntryBarClose {m_primaryTimeFrame.Close[0]}");
				return;
			}

			trace(ETraceLevel.Info, $"entryFirstBearishBar - Short entry {m_se.Info.Name} on bearish bar at {m_primaryTimeFrame.Close[0]} Size {size} Risk {risk} IntradayHigh {IntradayHigh} EntryBarClose {m_primaryTimeFrame.Close[0]}");
			m_se.Send(m_primaryTimeFrame.Close[0], size);
		}

		protected void entryFirstLowerHigh() {
			if (!entriesLeft("entryFirstLowerHigh")) return;

			if (m_primaryTimeFrame.Status != EBarState.Close || m_primaryTimeFrame.CurrentBar < 2) return;

			// only enter if the time filter is met
			if (barsAvailable(m_dailyTimeFrame) < ParabolicGrowthLength) { logSkip("not enough daily bars", "daily bars " + barsAvailable(m_dailyTimeFrame) + " < ParabolicGrowthLength(" + ParabolicGrowthLength + ")"); return; } //ensure we have enough daily bars to evaluate rest of the entry criteria
			if (!hasBarsBack(m_dailyTimeFrame, 1, ParabolicGrowthLength, "parabolic growth Close[ParabolicGrowthLength]")) { logSkip("parabolic growth unreadable", "Close[ParabolicGrowthLength] does not fit history/MaxBarsBack"); return; }   //RB-43/MBB

			//ensure that the daily timeframe has a significant move up, this is used to filter out stocks that are not moving enough
			if (m_primaryTimeFrame.Close[0] / m_dailyTimeFrame.Close[ParabolicGrowthLength] < ParabolicGrowthFactor)
			{
				trace(ETraceLevel.Debug, $"entryFirstLowerHigh - skipped parabolic move of factor {ParabolicGrowthFactor} not detected over {ParabolicGrowthLength} days ({m_primaryTimeFrame.Close[0] / m_dailyTimeFrame.Close[ParabolicGrowthLength]} < {ParabolicGrowthFactor})");
				logSkip("parabolic growth", "close / close[ParabolicGrowthLength] is below ParabolicGrowthFactor(" + ParabolicGrowthFactor.ToString("0.##") + ")");
				return;
			}
			trace(ETraceLevel.Debug, $"entryFirstLowerHigh - parabolic move of factor {ParabolicGrowthFactor} detected over {ParabolicGrowthLength} days ({m_primaryTimeFrame.Close[0] / m_dailyTimeFrame.Close[ParabolicGrowthLength]} >= {ParabolicGrowthFactor})");

			if (!m_exchangeTimeZone) { logSkip("not exchange time", "chart TimeZone is not Exchange (RB-24): entries are disabled"); return; }
			if (m_primaryTimeFrame.Time[0].TimeOfDay < m_startTime.TimeOfDay || m_primaryTimeFrame.Time[0].TimeOfDay > m_endTime.TimeOfDay) { logSkip("entry window", "time " + m_primaryTimeFrame.Time[0].ToString("HH:mm") + " is outside " + m_startTime.ToString("HH:mm") + "-" + m_endTime.ToString("HH:mm")); return; }
			if (ExitFriday && m_primaryTimeFrame.Time[0].DayOfWeek == DayOfWeek.Friday && m_primaryTimeFrame.Time[0].TimeOfDay >= m_exitTime.TimeOfDay) { logSkip("Friday exit window", "Friday at/after " + m_exitTime.ToString("HH:mm") + " (RB-32)"); return; }

			//perform price action analysis on secondary timeframe close 
			if (!m_lowerHighDetected) { logSkip("no lower high", "a lower high has not formed on the secondary timeframe"); return; }

			trace(ETraceLevel.Debug, $"entryFirstLowerHigh - lower high detected");

			//find the lower high bar - we need to reverse iterate to find the most recent lower high for analysis
			PriceActionBar lowerHighBar = null;
			foreach (var bar in m_priceAction.ChangedBars.Reverse())
				if (bar.Value.state.lowerHigh)
				{
					lowerHighBar = bar.Value;
					break;
				}

			if (lowerHighBar == null)
			{
				trace(ETraceLevel.Error, $"entryFirstLowerHigh - PriceAction analysis returned that a lower high was found but could find the lower high bar");
				logSkip("lower high bar missing", "PriceAction reported a lower high but the bar was not found");
				return; //do not enter if a lower high did not form yet
			}

			//exit if bar does not have significant volume
			if (VolumePercentile > 0 && m_volumePercentile[0] < VolumePercentile)
			{
				trace(ETraceLevel.Verbose, $"entryFirstLowerHigh - Volume percentile {m_volumePercentile[0]} is below the required volume percentile {VolumePercentile} not entering.");
				logSkip("volume percentile", "volumePercentile(" + m_volumePercentile[0].ToString("0.##") + ") < VolumePercentile(" + VolumePercentile.ToString("0.##") + ")");
				return;
			}

			//compare the current entry timeframe bar against the secondary timeframe used for price action analysis
			if (m_primaryTimeFrame.High[0] > lowerHighBar.high)
			{
				trace(ETraceLevel.Verbose, $"entryFirstLowerHigh - Entry timeframe high {m_primaryTimeFrame.High[0]} breaking above lower high {lowerHighBar.high} at {m_primaryTimeFrame.Time[0].ToString("yyyyMMdd-HHmmss.fff")} skipping short entry");
				logSkip("high above lower high", "high(" + m_primaryTimeFrame.High[0].ToString("0.##") + ") > lowerHigh(" + lowerHighBar.high.ToString("0.##") + ")");
				return;
			}

			//determine the close percentile of the entry bar
			double range = m_primaryTimeFrame.High[0] - m_primaryTimeFrame.Low[0];
			if (range == 0) { logSkip("zero bar range", "high-low range is 0: cannot compute close percentile"); return; }
			double closeHighDelta = m_primaryTimeFrame.High[0] - m_primaryTimeFrame.Close[0]; //we need bearish bars to close "far" from the high to get a solid closing percentile
			double closePercentile = closeHighDelta / range;
			if (closePercentile < ClosePercentile) { logSkip("close percentile", "closePercentile(" + closePercentile.ToString("0.####") + ") < ClosePercentile(" + ClosePercentile.ToString("0.####") + ")"); return; }

			//determine the risk based on the entry bar close and the day high
			double risk = IntradayHigh - m_primaryTimeFrame.Close[0];

			//determine the entry size based on the available equity, risk and volume
			int size = entryPositionSize(risk);
			if (size == 0)
			{
				trace(ETraceLevel.Error, $"entryFirstLowerHigh - Short entry on lower high at {m_primaryTimeFrame.Close[0]} failed due to zero size. Risk {risk} IntradayHigh {IntradayHigh} EntryBarClose {m_primaryTimeFrame.Close[0]}");
				return;
			}

			trace(ETraceLevel.Info, $"entryFirstLowerHigh - Short entry {m_se.Info.Name} on lower high at {m_primaryTimeFrame.Close[0]} Size {size} Risk {risk} IntradayHigh {IntradayHigh} EntryBarClose {m_primaryTimeFrame.Close[0]}");
			m_se.Send(m_primaryTimeFrame.Close[0], size);
		}

		protected int entryPositionSize(double risk) {
			//default entry size to absolute size since it's the override
			int equityBasedSize = 0;
			int riskBasedSize = 0;
			int volumeBasedSize = 0;

			int size = AbsoluteSize;
			if (size <= 0)
			{
				//determine the entry size based on the available equity, risk and volume
				equityBasedSize = equityBasedPositionSize(m_primaryTimeFrame.Close[0], MaximumEquityPerPosPercent, UseRoundLots);
				riskBasedSize = riskBasedPositionSize(risk, RiskBasedEntryPercent, UseRoundLots);
				volumeBasedSize = volumeBasedPositionSize(m_dailyTimeFrame, DEFAULT_VOLUME_LENGTH, 0, MaximumVolumeBasedPercent, UseRoundLots);

				//determine final entry size - the final size must be smallest of the entry size non-zero values 
				size = (int)Math.Min(equityBasedSize, Math.Min(riskBasedSize, volumeBasedSize));
			}

			//log position size parameters and calculations
			if (size == 0)
			{
				noteSkip("size 0 (entryPositionSize)");
				trace(ETraceLevel.Warning, $"positionSize - entry size is zero so no entry would be taken - AbsoluteSize({AbsoluteSize}) EquityBasedSize({equityBasedSize}) RiskBasedSize({riskBasedSize}) VolumeBasedSize({volumeBasedSize})");
			}
			else
				trace(ETraceLevel.Debug, $"positionSize - entry size {size} computed using these size calculations - AbsoluteSize({AbsoluteSize}) EquityBasedSize({equityBasedSize}) RiskBasedSize({riskBasedSize}) VolumeBasedSize({volumeBasedSize})");

			return size;
		}

		protected void exit() {
			//exit on Fridays if required
			if (ExitFriday && m_primaryTimeFrame.Time[0].DayOfWeek == DayOfWeek.Friday && m_primaryTimeFrame.Time[0].TimeOfDay >= m_exitTime.TimeOfDay)
			{
				trace(ETraceLevel.Info, $"exit - Exit Friday {m_sxAll.Info.Name} at time {m_exitTime.ToString("HH:mm")}");
				m_sxAll.Send();
				return;
			}

			//determine the entry date of the trade
			if (m_entryDate == DateTime.MinValue) m_entryDate = orderEntryTime(m_se.Info.Name);
			int daysCount = ExitDaysCountStrategy == EExitDaysCountStrategy.CalendarDays ? calendarDayCount(m_entryDate, m_primaryTimeFrame.Time[0]) : tradingDayCount(m_entryDate, m_primaryTimeFrame.Time[0]);
			if (daysCount != m_previousDayCount) trace(ETraceLevel.Debug, $"exit - Entry date {m_entryDate.ToString("yyyy-MM-dd")} DaysCount {daysCount}");
			m_previousDayCount = daysCount;

			//exit after a specific number of days
			if (ExitDaysCount > 0 && m_primaryTimeFrame.Time[0].TimeOfDay >= m_exitTime.TimeOfDay && daysCount >= ExitDaysCount)
			{
				trace(ETraceLevel.Info, $"exit - Exit {m_sxAll.Info.Name} after {ExitDaysCount} days");
				m_sxAll.Send();
				return;
			}

			//maintain stop-loss based on the entry day and the formation of new lower highs
			//NOTE: These daily time frame computations could be off depending on the quality of data you receive. The minute timeframe data tends to be more exact,
			//      hence on the entry day we use the IntradayHigh computed off the minute data.
			//RB-10: the day count is a calendar/trading-day count, not a Data3 bar offset, so High[daysCount] read the wrong bar
			//        (calendar days over weekends, or any missing daily bar); keep the entry day's high explicitly instead.
			double entryDayHigh = entryDayHighToDate();
			if (m_stopLoss == -1) m_stopLoss = entryDayHigh;
			if (m_priceActionChanged)
				foreach (var bar in m_priceAction.ChangedBars.Reverse())  //we need to reverse iterate the changed bars to find the most recent higher low
				{
					if (bar.Value.state.lowerHigh)
					{
						m_stopLoss = Math.Min(m_stopLoss, bar.Value.high);
						break;
					}
				}

			trace(ETraceLevel.Debug, $"exit - Stop loss {m_sxStopLoss.Info.Name} at price {m_stopLoss}");
			m_sxStopLoss.Send(m_stopLoss);

			//RB-31: set the filled flag once |MarketPosition| has dropped after SxP was sent (MC may block a second fill)
			int openSize = Math.Abs(StrategyInfo.MarketPosition);
			if (m_retracementExitSent && !m_retracementExitFilled && openSize < m_sizeAtRetracementSend)
			{
				m_retracementExitFilled = true;
				trace(ETraceLevel.Debug, $"exit - retracement partial {m_sxPartial.Info.Name} filled, size {m_sizeAtRetracementSend} -> {openSize}");
			}

			//exit partial position if we reach the specific retracement of the spike
			if (!m_retracementExitFilled && !m_retracementExitSent && entryDayHigh * RetracementExitPercent > m_primaryTimeFrame.Close[0])
			{
				trace(ETraceLevel.Debug, $"exit - sending partial exit {m_sxPartial.Info.Name} at price {m_primaryTimeFrame.Close[0]} EntryDayHigh({entryDayHigh}) RetracementExitPercent({RetracementExitPercent})");
				m_sizeAtRetracementSend = openSize;
				m_retracementExitSent = true;
				m_sxPartial.Send((int)Math.Ceiling(openSize / (double)2));
				return;
			}
		}

		/// <summary>RB-10: entry-day high = running max of Data1 highs while the bar date is the entry date (seeded with IntradayHigh,
		/// which includes the entry day's bars before the position existed); unchanged after that session ends.</summary>
		private double entryDayHighToDate()
		{
			if (m_primaryTimeFrame.Time[0].Date == m_entryDate.Date)
			{
				double before = m_entryDayHigh;
				m_entryDayHigh = Math.Max(m_entryDayHigh, Math.Max(IntradayHigh, m_primaryTimeFrame.High[0]));
				if (m_entryDayHigh != before) trace(ETraceLevel.Debug, $"exit - entry day high {m_entryDayHigh} on {m_entryDate:yyyy-MM-dd}");
			}
			else if (m_entryDayHigh < 0)
			{
				m_entryDayHigh = IntradayHigh;   //entry date unknown or first managed bar after the entry day: best available high
				trace(ETraceLevel.Debug, $"exit - entry day high unknown for entry date {m_entryDate:yyyy-MM-dd}, using intraday high {m_entryDayHigh}");
			}
			return m_entryDayHigh;
		}

		protected bool entriesLeft(string caller) {
			if (m_entryCount >= ReentryCount)
			{
				logSkip("reentry count", caller + " ReentryCount(" + ReentryCount + ") EntryCount(" + m_entryCount + ")");
				trace(ETraceLevel.Debug, $"{caller} skipped - Input ReentryCount({ReentryCount}) EntryCount({m_entryCount}) TodayWins({m_todayWins}) TodayLosses({m_todayLosses}) TodayPL({m_todayPL})");
				return false;
			}

			switch (ReentryStrategy)
			{
				case EReentryStrategy.Always:
					return true;
				case EReentryStrategy.LossOnly:
					if (!m_onlyLosingTrades)
					{
						logSkip("reentry LossOnly", caller + " strategy does not allow a new entry");
						trace(ETraceLevel.Debug, $"{caller} skipped - Only losing trades false. Input ReentryCount({ReentryCount}) EntryCount({m_entryCount}) TodayWins({m_todayWins}) TodayLosses({m_todayLosses}) TodayPL({m_todayPL})");
					}
					return m_onlyLosingTrades;
				case EReentryStrategy.WinsOnly:
					if (!m_onlyWinningTrades)
					{
						logSkip("reentry WinsOnly", caller + " strategy does not allow a new entry");
						trace(ETraceLevel.Debug, $"{caller} skipped - Only winning trades false. Input ReentryCount({ReentryCount}) EntryCount({m_entryCount}) TodayWins({m_todayWins}) TodayLosses({m_todayLosses}) TodayPL({m_todayPL})");
					}
					return m_onlyWinningTrades;
				case EReentryStrategy.PLPositive:
					if (!m_todayPositivePL)
					{
						logSkip("reentry PLPositive", caller + " strategy does not allow a new entry");
						trace(ETraceLevel.Debug, $"{caller} skipped - Daily P/L not positive. Input ReentryCount({ReentryCount}) EntryCount({m_entryCount}) TodayWins({m_todayWins}) TodayLosses({m_todayLosses}) TodayPL({m_todayPL})");
					}
					return m_todayPositivePL;
				case EReentryStrategy.PLNegative:
					if (!m_todayNegativePL)
					{
						logSkip("reentry PLNegative", caller + " strategy does not allow a new entry");
						trace(ETraceLevel.Debug, $"{caller} skipped - Daily P/L not negative. Input ReentryCount({ReentryCount}) EntryCount({m_entryCount}) TodayWins({m_todayWins}) TodayLosses({m_todayLosses}) TodayPL({m_todayPL})");
					}
					return m_todayNegativePL;
			}

			return true;
		}
	}
}