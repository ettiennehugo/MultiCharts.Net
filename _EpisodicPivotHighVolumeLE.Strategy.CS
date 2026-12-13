using System;

using PowerLanguage.Function;
namespace PowerLanguage.Strategy {
	/// <summary>
	/// High volume episodic pivot long entry, use this with stocks that are already in a strong uptrend it will wait for a high volume bullish DAILY bar to enter a long position. Pradeep Bond
	/// calls this a 9mil+EP since he uses 9 million as the above average volume to determine whether he'll enter a long position or not.
	/// Use the EpisodicPivotLX strategy to exit the long position.
	/// Data Feeds:
	///		1 Something like the 5-minute chart for the entry
	///		2 Daily chart for determining episodic pivot and the moving averages used
	///		  Data2 (daily) is also the ADV20 series of the #159 sizer (AdvDataStream default 2, pr191-sizing-followup §3.3)
	///	Entry Rules:
	///	• Larger cap stocks(>10B) tend to move sideways to up and can have a delayed reaction, so you might need different trade management for them.
	///		○ 84% of large cap stocks tend to move sideways to upward for at least 5 days - this strategy just works on the inputs, any partitioning on fundamental factors need to be made in the portfolio manager
	///		○ Maybe user a slightly less percentage since these stocks do not necessarily move as quickly as smaller cap stocks.
	///
	///		1. Scan - stocks that are up 30%+ over the last 1 to 3 months.
	///		2. Big volume move on the daily timeframe at least a specific minimum move on very high volume - this is considered an episodic pivot move with volume catalyst, this could be an earnings call or some other catalyst.
	///			2.1 Stocks under 10 Billion (nano, micro, small, meduim cap) market cap use an 8% move as the minimum move.
	///			2.2 Stocks above 10 billion (large and mega) market cap use a 3-5% move as the minimum move.
	///		3. Best if stock comes out of base without being overextended to the up side
	///		4. Wait for solid volume bullish bar on the minute time frame that is above the previous day high, this is the entry bar.
	///			4.1 IMPORTANT - ensure the market is bullish (e.g. above the 50EMA) as well since an episodic pivot would most likely fade quicker under bearish market conditions.
	///		5. Initial risk is the entry day low.
	/// Notes:
	///	• Can use the standard EpisodicPivotLX with this strategy. 
	/// </summary>
	public class _EpisodicPivotHighVolumeLE : _CustomSignal {
		//constants
		public const string DEFAULT_START_TIME = "09:30"; //stock market regular open time
		public const string DEFAULT_END_TIME = "16:00";   //stock market regular close time
		public const int DEFAULT_ENTRIES_PER_TIME_FILTER = 1; //number of entries per time filter - this is used to determine the number of entries per time filter
		public const double DEFAULT_STOP_LOSS_BUFFER = 0.01; //absolute price below the stop reference, e.g. 0.01 = $0.01 (D-4 / RB-25)
		public const double DEFAULT_MINIMUM_PERCENTAGE_CHANGE = 0.1;      //ignore stocks that fall below this minimum percentage change
		public const double DEFAULT_MAXIMUM_PERCENTAGE_CHANGE = 0.3;      //ignore stocks that have massive overextended moves as to avoid parabolic moves that will just reverse
		public const double DEFAULT_MINIMUM_DAILY_VOLUME_PERCENTILE = -1; //[disable == -1] minimum above average DAILY volume percentage for the entry - this is used for volume confirmation, e.g. 0.1 means 10% of the daily volume needs to be traded on the entry bar \
		public const int DEFAULT_ABSOLUTE_ABOVE_AVERAGE_VOLUME = 9000000; //[disable == -1] absolute above average volume for the entry - this is used for volume confirmation of the number of shares traded above the volume average
		public const double DEFAULT_REQUIRED_CLOSE_PERCENTILE = 0.75;
		public const double DEFAULT_REQUIRED_VOLUME_PERCENTILE = 0.8;
		public const int DEFAULT_VOLUME_LENGTH = 20;        //length of the volume for the entry size
		public const int DEFAULT_ADV_DATA_STREAM = 2;   //pr191-sizing-followup §3.3 (Ettienne 2026-12-08 Q2): Data2 is already the daily timeframe (BarsOfData(2)), so ADV20 reads it

		//types


		//properties
		[Input] public string StartTime { get; set; } //start time for the entry
		[Input] public string EndTime { get; set; } //end time for the entry
		[Input] public int EntriesPerTimeFilter { get; set; } //number of entries per time filter - this is used to determine the number of entries per time filter
		[Input] public double MinimumPercentageChange { get; set; } //gap up/down must be at least this minimum - this must always be a positive value, algoritm will flip it around if required
		[Input] public double MaximumPercentageChange { get; set; } //gap up/down clipped to this maximum to avoid overextended stocks - this must always be a positive value, algorithm will flip it around if required
		[Input] public double MinimumDailyVolumePercentile { get; set; } //[alternate] minimum volume percentile before considering an entry - this is used for volume confirmation
		[Input] public int AbsoluteAboveAverageVolume { get; set; } //[alternate] absolute above average volume for the entry - this is used for volume confirmation of the number of shares traded above the volume average
		[Input] public int VolumeLength { get; set; } //length of the volume for the entry size - this is used to determine the entry size based on the average trading volume
		[Input] public double RequiredClosePercentile { get; set; } //required close percentile on the minute timeframe for entry - bar needs to close above this percentile for an entry to be considered, set to zero (0) to disable close percentile filter
		[Input] public double RequiredVolumePercentile { get; set; } //required volume percentile on the minute timeframe for entry - volume on bar need to be above this percentile for an entry to be considered, set to zero (0) to disable volume percentile filter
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
		[Input] public ESizingMode SizingMode { get; set; }
		[Input] public double AllocationPct { get; set; }
		[Input] public double RiskPct { get; set; }
		[Input] public double MaxAdvPct { get; set; }
		[Input] public int FixedContracts { get; set; }
		[Input] public int AdvDataStream { get; set; }
		[Input] public double StopLossBuffer { get; set; } //absolute price below the stop reference, e.g. 0.01 = $0.01 (D-4 / RB-25)

		//attribute
		private IOrderPriced m_le;
		private DateTime m_startTime;
		private DateTime m_endTime;
		private DateTime m_previousDayFilter;
		private IInstrument m_minuteTimeFrame;
		private IInstrument m_dailyTimeFrame;
		private bool m_exchangeTimeZone;     //RB-24: Exchange time zone on Data1 and Data2
		private int m_entriesPerTimeFilter;
		private int m_previousPositionSide;
		private PowerLanguage.Function._VolumePercentile m_dailyVolumePercentile;
		private PowerLanguage.Function._VolumePercentile m_minuteVolumePercentile;

		//interface methods
		public _EpisodicPivotHighVolumeLE(object _ctx):base(_ctx){}

		protected override void Create() {
			base.Create();
			StartTime = DEFAULT_START_TIME;
			m_startTime = DateTime.ParseExact(StartTime, "HH:mm", null);
			EndTime = DEFAULT_END_TIME;
			m_endTime = DateTime.ParseExact(EndTime, "HH:mm", null);
			EntriesPerTimeFilter = DEFAULT_ENTRIES_PER_TIME_FILTER;
			m_previousDayFilter = DateTime.MinValue;
			MinimumPercentageChange = DEFAULT_MINIMUM_PERCENTAGE_CHANGE;
			MaximumPercentageChange = DEFAULT_MAXIMUM_PERCENTAGE_CHANGE;
			MinimumDailyVolumePercentile = DEFAULT_MINIMUM_DAILY_VOLUME_PERCENTILE;
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = DEFAULT_ADV_DATA_STREAM;   //#159 ThreeCap defaults (pr191-sizing-followup §3.1); AdvDataStream per §3.3 (Ettienne 2026-12-08 Q2)
			AbsoluteAboveAverageVolume = DEFAULT_ABSOLUTE_ABOVE_AVERAGE_VOLUME;
			VolumeLength = DEFAULT_VOLUME_LENGTH;
			RequiredClosePercentile = DEFAULT_REQUIRED_CLOSE_PERCENTILE;
			RequiredVolumePercentile = DEFAULT_REQUIRED_VOLUME_PERCENTILE;
			StopLossBuffer = DEFAULT_STOP_LOSS_BUFFER;
			m_le = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "Le", EOrderAction.Buy));
			m_dailyVolumePercentile = new PowerLanguage.Function._VolumePercentile(this);
			m_minuteVolumePercentile = new PowerLanguage.Function._VolumePercentile(this);
		}

		protected override void StartCalc() {
			sizerNeeds(SizerInputs.Of(SizingMode, AllocationPct, RiskPct, MaxAdvPct, FixedContracts, AdvDataStream));   //#159: before base.StartCalc (validation and the loud failures run there)
			base.StartCalc();
			m_startTime = DateTime.ParseExact(StartTime, "HH:mm", null);
			m_endTime = DateTime.ParseExact(EndTime, "HH:mm", null);
			m_entriesPerTimeFilter = 0;
			m_previousPositionSide = 0;
			if (EntriesPerTimeFilter < 1) throw new Exception("EntriesPerTimeFilter must be at least 1");
			if (MinimumPercentageChange <= 0) throw new Exception("MinimumPercentageChange must be larger than zero.");
			if (MaximumPercentageChange <= 0) throw new Exception("MaximumPercentageChange must be larger than zero.");
			if (MinimumDailyVolumePercentile < 0 && AbsoluteAboveAverageVolume < 0) throw new Exception("MinimumVolumePercentile or AbsoluteAboveAverageVolume must be specified.");
			if (VolumeLength < 1) throw new Exception("VolumeLength must be at least 1.");
			if (RequiredClosePercentile < 0 || RequiredClosePercentile > 1) throw new Exception("RequiredClosePercentile must be larger than or equal to zero and less than one.");
			if (RequiredVolumePercentile < 0 || RequiredVolumePercentile > 1) throw new Exception("RequiredVolumePercentile must be larger than or equal to zero and less than one.");
			if (StopLossBuffer < 0) throw new Exception("StopLossBuffer must be larger than or equal to zero.");
			m_minuteTimeFrame = BarsOfData(1); //get the minute time frame for the stock
			m_dailyTimeFrame = BarsOfData(2); //get the daily time frame for the stock
			m_dailyVolumePercentile.Instrument = m_dailyTimeFrame;
			m_minuteVolumePercentile.Instrument = m_minuteTimeFrame;
			m_exchangeTimeZone = m_minuteTimeFrame.Info.TimeZone == RequestTimeZone.Exchange
				&& m_dailyTimeFrame.Info.TimeZone == RequestTimeZone.Exchange;
			if (!m_exchangeTimeZone)
				trace(ETraceLevel.Error, "StartCalc - minute or daily TimeZone is not Exchange; entries are disabled. Use an exchange-time RTH session (RB-24).");
		}

		static DateTime testDate = DateTime.Parse("11/29/2023");

		protected override void CalcBar()
		{
			base.CalcBar();
			if (!m_exchangeTimeZone) logSkip("not exchange time", "chart TimeZone is not Exchange (RB-24): entries are disabled");
			if (!m_exchangeTimeZone) return;   //RB-24: entries disabled unless the chart is in Exchange time

			if (Bars.Time[0].Date == testDate.Date)
				Output.WriteLine("Test");

			if (Environment.CalcReason == CalculationReason.OrderFilled || (PositionSide > 0 && m_previousPositionSide == 0)) m_entriesPerTimeFilter++;	//backtester do not send order filled messages so we need to compare position sizes between bars
			m_previousPositionSide = PositionSide;
			if (Environment.CalcReason != CalculationReason.Default || m_minuteTimeFrame.Status != EBarState.Close) return;

			//check for enough data and implement strategy rules
			if (m_minuteTimeFrame.Time[0].TimeOfDay < m_startTime.TimeOfDay || m_minuteTimeFrame.Time[0].TimeOfDay > m_endTime.TimeOfDay)
			{
				m_entriesPerTimeFilter = 0;
				logSkip("entry window", "time " + m_minuteTimeFrame.Time[0].ToString("HH:mm") + " is outside " + m_startTime.ToString("HH:mm") + "-" + m_endTime.ToString("HH:mm"));
				return;
			}
			if (m_previousDayFilter.Date != m_minuteTimeFrame.Time[0].Date)
			{
				m_entriesPerTimeFilter = 0;
				m_previousDayFilter = m_minuteTimeFrame.Time[0].Date;
			}
			if (PositionSide != 0) return;
			if (barsAvailable(m_dailyTimeFrame) < Math.Max(2, VolumeLength)) { logSkip("not enough daily bars", "daily bars " + barsAvailable(m_dailyTimeFrame) + " < " + Math.Max(2, VolumeLength)); return; }   //RB-43/MBB
			if (m_entriesPerTimeFilter >= EntriesPerTimeFilter) { logSkip("entries per time filter", "entriesPerTimeFilter(" + m_entriesPerTimeFilter + ") >= EntriesPerTimeFilter(" + EntriesPerTimeFilter + ")"); return; }
			if (m_minuteTimeFrame.Close[0] < m_dailyTimeFrame.High[0]) { logSkip("no momentum vs prior high", "close(" + m_minuteTimeFrame.Close[0].ToString("0.##") + ") < prior daily high(" + m_dailyTimeFrame.High[0].ToString("0.##") + ")"); return; }

			//check if PREVIOUS DAILY bar met the specific percentage change to be considered an episodic pivot
			if (m_dailyTimeFrame.Low[1] == 0) { logSkip("daily low 0", "prior daily low is 0: cannot compute the percentage change"); return; }
			double percentageChange = (m_dailyTimeFrame.Close[0] / m_dailyTimeFrame.Low[0]) - 1.0;  //on daily index 0 is the previous day's values, we also need to ensure the previous day was a bullish day
			if (m_dailyTimeFrame.Open[0] > m_dailyTimeFrame.Close[0]) { logSkip("prior day not bullish", "daily open(" + m_dailyTimeFrame.Open[0].ToString("0.##") + ") > close(" + m_dailyTimeFrame.Close[0].ToString("0.##") + ")"); return; }
			if (percentageChange < MinimumPercentageChange || percentageChange > MaximumPercentageChange) { logSkip("percentage change not in range", "percentageChange(" + percentageChange.ToString("0.####") + ") not in " + MinimumPercentageChange.ToString("0.####") + ".." + MaximumPercentageChange.ToString("0.####")); return; }

			//check required volume traded on the PREVIOUS DAILY bar to be considered an episodic pivot
			if (MinimumDailyVolumePercentile > 0 && m_dailyVolumePercentile[0] < MinimumDailyVolumePercentile) { logSkip("daily volume percentile", "dailyVolumePercentile(" + m_dailyVolumePercentile[0].ToString("0.##") + ") < MinimumDailyVolumePercentile(" + MinimumDailyVolumePercentile.ToString("0.##") + ")"); return; }
			if (AbsoluteAboveAverageVolume > 0 && (!hasBarsBack(m_dailyTimeFrame, VolumeLength, 0, "volume average") || m_dailyTimeFrame.Volume[0] < (m_dailyTimeFrame.Volume.Average(VolumeLength) + AbsoluteAboveAverageVolume))) { logSkip("above-average volume", "volume does not exceed average + AbsoluteAboveAverageVolume(" + AbsoluteAboveAverageVolume + "), or the lookback is not readable"); return; }   //RB-43/MBB

			//required volume percentile on minute time frame
			if (RequiredVolumePercentile > 0 && m_minuteVolumePercentile[0] < RequiredVolumePercentile) { logSkip("minute volume percentile", "minuteVolumePercentile(" + m_minuteVolumePercentile[0].ToString("0.##") + ") < RequiredVolumePercentile(" + RequiredVolumePercentile.ToString("0.##") + ")"); return; }

			//required close percentile on minute time frame
			double range = m_minuteTimeFrame.High[0] - m_minuteTimeFrame.Low[0];
			double closeLowDelta = m_minuteTimeFrame.Close[0] - m_minuteTimeFrame.Low[0];
			if (range == 0)
			{
				trace(ETraceLevel.Warning, $"{m_minuteTimeFrame.Time[0]} - Range is zero, cannot calculate close percentile - Close {m_minuteTimeFrame.Close[0]} - Low {m_minuteTimeFrame.Low[0]} - High {m_minuteTimeFrame.High[0]}");
				return;
			}
			double closePercentile = closeLowDelta / range;
			if (closePercentile < RequiredClosePercentile) { logSkip("close percentile", "closePercentile(" + closePercentile.ToString("0.####") + ") < RequiredClosePercentile(" + RequiredClosePercentile.ToString("0.####") + ")"); return; }

			//determine the risk based on the entry day low
			double risk = _EpisodicPivotBase.rthRisk(m_minuteTimeFrame.Close[0], IntradayLow, StopLossBuffer);   //RB-11: distance to the stop IntradayLow - StopLossBuffer
			if (risk <= 0)
			{
				trace(ETraceLevel.Debug, $"Entry skipped: risk {risk} <= 0 (close {m_minuteTimeFrame.Close[0]}, intraday low {IntradayLow}, buffer {StopLossBuffer})");
				return;
			}

			//pr191-sizing-followup §4.4: the #159 ThreeCap proposal at the close with the RB-11 stop IntradayLow - StopLossBuffer. A q of 0 is
			//skipped; the sizer writes the rate-limited "size 0 (<cap>)" line.
			int size = proposeSize(+1, m_minuteTimeFrame.Close[0], IntradayLow - StopLossBuffer);
			if (size < 1) return;

			trace(ETraceLevel.Info, $"{m_minuteTimeFrame.Time[0]} - Entry order at Price {m_minuteTimeFrame.Close[0]} - Size {size} - PctChange {percentageChange} - ClosePercentile {closePercentile}");
			m_le.Send(m_minuteTimeFrame.Close[0], size);
		}
	}
}