using System;

using PowerLanguage.Function;
namespace PowerLanguage.Strategy
{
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
	public class _EpisodicPivotLE : _CustomSignal
	{
		//constants
		public const string DEFAULT_START_TIME = "09:30"; //stock market regular open time
		public const string DEFAULT_END_TIME = "16:00";   //stock market regular close time
		public const int DEFAULT_ENTRIES_PER_TIME_FILTER = 1; //number of entries per time filter - this is used to determine the number of entries per time filter
		public const double DEFAULT_STOP_LOSS_BUFFER = 0.01; //absolute price below the stop reference, e.g. 0.01 = $0.01 (D-4 / RB-25)
		public const double DEFAULT_MINIMUM_PERCENTAGE_CHANGE = 0.1;      //ignore stocks that fall below this minimum percentage change
		public const double DEFAULT_MAXIMUM_PERCENTAGE_CHANGE = 0.3;			//ignore stocks that have massive gap ups as to avoid parabolic moves that will just reverse
		public const double DEFAULT_REQUIRED_CLOSE_PERCENTILE = 0.5; //required close percentile - this is used to determine the entry size based on the average trading volume 
		public const int DEFAULT_ADV_DATA_STREAM = 2;   //pr191-sizing-followup §3.3 (Ettienne 2026-12-08 Q2): Data2 is already the daily timeframe (BarsOfData(2)), so ADV20 reads it

		//types


		//properties
		[Input] public string StartTime { get; set; } //start time for the entry
		[Input] public string EndTime { get; set; } //end time for the entry
		[Input] public int EntriesPerTimeFilter { get; set; } //number of entries per time filter - this is used to determine the number of entries per time filter
		[Input] public double MinimumPercentageChange { get; set; } //gap up/down must be at least this minimum - this must always be a positive value, algoritm will flip it around if required
		[Input] public double MaximumPercentageChange { get; set; } //gap up/down clipped to this maximum to avoid pump-and-dump stocks - this must always be a positive value, algorithm will flip it around if required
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

		//interface methods
		public _EpisodicPivotLE(object _ctx) : base(_ctx) { }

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
			SizingMode = ESizingMode.ThreeCap; AllocationPct = _PortSize.AllocationPctClassDefault; RiskPct = _PortSize.RiskPctDefault; MaxAdvPct = _PortSize.MaxAdvPctDefault; FixedContracts = _PortSize.FixedContractsDefault; AdvDataStream = DEFAULT_ADV_DATA_STREAM;   //#159 ThreeCap defaults (pr191-sizing-followup §3.1); AdvDataStream per §3.3 (Ettienne 2026-12-08 Q2)
			RequiredClosePercentile = DEFAULT_REQUIRED_CLOSE_PERCENTILE;
			StopLossBuffer = DEFAULT_STOP_LOSS_BUFFER;
			m_le = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "Le", EOrderAction.Buy));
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
			m_minuteTimeFrame = BarsOfData(1); //get the minute time frame for the stock
			m_dailyTimeFrame = BarsOfData(2); //get the daily time frame for the stock
			m_exchangeTimeZone = m_minuteTimeFrame.Info.TimeZone == RequestTimeZone.Exchange
				&& m_dailyTimeFrame.Info.TimeZone == RequestTimeZone.Exchange;
			if (!m_exchangeTimeZone)
				trace(ETraceLevel.Error, "StartCalc - minute or daily TimeZone is not Exchange; entries are disabled. Use an exchange-time RTH session (RB-24).");
		}

		protected override void CalcBar()
		{
			base.CalcBar();
			if (!m_exchangeTimeZone) logSkip("not exchange time", "chart TimeZone is not Exchange (RB-24): entries are disabled");
			if (!m_exchangeTimeZone) return;   //RB-24: entries disabled unless the chart is in Exchange time
			if (Environment.CalcReason == CalculationReason.OrderFilled || (PositionSide != 0 && m_previousPositionSide == 0)) m_entriesPerTimeFilter++;  //backtester do not send order filled messages to we need to compare position sizes between bars
			m_previousPositionSide = PositionSide;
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
			if (PositionSide != 0) return; //do not enter if there is already a position
			if (barsAvailable(m_dailyTimeFrame) < 2) { logSkip("not enough daily bars", "daily bars " + barsAvailable(m_dailyTimeFrame) + " < 2"); return; }
			if (m_entriesPerTimeFilter >= EntriesPerTimeFilter)
            {
				trace(ETraceLevel.Verbose, $"Entries per time filter reached, not taking entry.");                
                return; //do not enter if the number of entries per time filter is reached
            }

			//check if the stock has gapped up
			if (m_dailyTimeFrame.Close[0] == 0) { logSkip("daily close 0", "previous daily close is 0: cannot compute the gap"); return; }
			double gap = (IntradayOpen - m_dailyTimeFrame.Close[0]) / m_dailyTimeFrame.Close[0]; //NOTE: We're using the close instead of the high as the close is considered the previous days sentiment (not the high).
			if (gap < MinimumPercentageChange || gap > MaximumPercentageChange) { logSkip("gap not in range", "gap(" + gap.ToString("0.####") + ") not in " + MinimumPercentageChange.ToString("0.####") + ".." + MaximumPercentageChange.ToString("0.####")); return; }

            //current bar low must be above the open, we don't want to enter on a down day as the stock is moving lower
            if (m_minuteTimeFrame.Close[0] < IntradayOpen)
            {
				trace(ETraceLevel.Verbose, $"Current bar close ({m_minuteTimeFrame.Close[0]}) is below intraday open ({IntradayOpen}), don't take entry on a down day.");
				return;
            }
                        
			//required close percentile
			double range = m_minuteTimeFrame.High[0] - m_minuteTimeFrame.Low[0];
			if (range == 0)
			{
				trace(ETraceLevel.Verbose, "Unable to compute close percentile due to zero bar range.");
				logSkip("close percentile", "see the trace line above");
				return; //avoid division by zero
			}

			double closeLowDelta = m_minuteTimeFrame.Close[0] - m_minuteTimeFrame.Low[0];
			double closePercentile = closeLowDelta / range; 
			if (closePercentile < RequiredClosePercentile)
			{
				trace(ETraceLevel.Info, $"Entry close percentile {closePercentile} is less than required percentile {RequiredClosePercentile}, skipping entry.");
				return; //ignore stocks that do not meet the close percentile criteria
			}

			//determine the risk based on the entry day low
			double risk = _EpisodicPivotBase.rthRisk(m_minuteTimeFrame.Close[0], IntradayLow, StopLossBuffer);    //RB-11: distance to the stop IntradayLow - StopLossBuffer. NOTE: Here we use the LOW and not the open as this might be a reentry.
			if (risk <= 0)
			{
				trace(ETraceLevel.Debug, $"Entry skipped: risk {risk} <= 0 (close {m_minuteTimeFrame.Close[0]}, intraday low {IntradayLow}, buffer {StopLossBuffer})");
				logSkip("risk not positive", "entry risk is not positive");
				return;
			}
			
			//pr191-sizing-followup §4.4: the #159 ThreeCap proposal at the close with the RB-11 stop IntradayLow - StopLossBuffer (the stop that is
			//actually sent). A q of 0 is skipped; the sizer writes the rate-limited "size 0 (<cap>)" line.
			int size = proposeSize(+1, m_minuteTimeFrame.Close[0], IntradayLow - StopLossBuffer);
			if (size < 1) return; //do not enter if the size is zero

			m_le.Send(m_minuteTimeFrame.Close[0], size);
		}

		//methods


	}
}