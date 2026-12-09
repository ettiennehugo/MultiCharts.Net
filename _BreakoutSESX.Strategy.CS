using System;

namespace PowerLanguage.Strategy
{
	/// <summary>
	/// Requires an exchange-time RTH session on Data1 and Data2. A local-time or extended-hours chart disables entries (RB-24).
	/// Enter a short position and manage it around a range expansion breakout (e.g. %change of today > %change of last X days).
	/// Strategy exit is controlled to look for a specific 
	/// 
	/// Timeframes:
	///		1 - Minute timeframe - you'd like to keep this to short timeframes as breakouts occur quickly and early entry is imperative.
	///		2 - Daily - Daily timeframe used to measure %change of previous days to decide entry for current day.
	///	
	/// Entry:
	///		Measures the average percentage change over the last X days to determine average % change.
	///		Current day % change is larger than last X-days average % change with an additional factor to control detection sensitivity (defaults to 1.0).
	///		Uses an entry time filter to control when entries can be taken.
	///		
	///	Risk Management:
	///		Can enter an absolute size to trade really small or large positions irrespective of account/risk size, overrides all other risk controls so use with caution.
	///		Maximum percentage equity to allocate to position taken.
	///		Maximum risk based percentage to allocate position taken, works with max percentage equity to use and stop-loss placement.
	///		Stop loss placement determines where to place the stop-loss, ideally for a breakout the current day high is the ideal stop-loss but other options are given. An
	///		additional buffer price is added to the predetermined stop-loss to offset the stop-loss by (could be both positive or negative). 
	///		
	///	Exit:
	///		First and second exits are supported with a max profit exit for whole postiion.
	///		Break even stop can be sent after a specific profit target is reached.
	///		Full exit if the position does not move beyond the entry day high/low after a specific number of days.
	///		Complete flattening of position if not profitable after a specific number of days.
	/// 
	/// Notes:
	///		Entries and exits use market orders so while risk is computed there might be slippage that play into position sizing leading to excess risk taken.
	///		Note does not cater for pre-/post-market entries/exits would need to add limit orders for those.
	///		
	/// </summary>
	public class _BreakoutSESX : _BreakoutBase
	{
		//types


		//constants
		public const string DEFAULT_START_TIME = "09:30";
		public const string DEFAULT_END_TIME = "10:00";

		//properties
		[Input] public string StartTime { get; set; }           // Start time for the entries to be taken, default to 09:30 (assuming stock exchange local time)
		[Input] public string EndTime { get; set; }             // End time for entries to be taken, default to 10:00 (assuming stock exchange local time)

		//attribute
		private DateTime m_startTime;
		private DateTime m_endTime;

		//interface methods
		public _BreakoutSESX(object _ctx) : base(_ctx, false) { }

		protected override void Create()
		{
			base.Create();
			StartTime = DEFAULT_START_TIME;
			EndTime = DEFAULT_END_TIME;
		}

		protected override void StartCalc()
		{
			base.StartCalc();
			if (!DateTime.TryParse(StartTime, out m_startTime)) throw new ArgumentException($"Failed to parse start time {StartTime}.");
			if (!DateTime.TryParse(EndTime, out m_endTime)) throw new ArgumentException($"Failed to parse end time {EndTime}.");
			if (m_startTime.TimeOfDay > m_endTime.TimeOfDay) throw new ArgumentException($"Start time {StartTime} must be less than end time {EndTime}.");
		}

		//methods
		protected override void sendEntry()
		{
			if (m_tradingTimeframe.Time[0].TimeOfDay >= m_startTime.TimeOfDay &&
					m_tradingTimeframe.Time[0].TimeOfDay <= m_endTime.TimeOfDay)
			{
				double range = IntradayOpen - IntradayClose;	//bar must be bearish to yield a positive range range expansion
				double rangePct = bearishRangePct(IntradayOpen, IntradayClose);   //RB-01: relative to the open, like _BreakoutLELX

				if (m_averageRange.Value != double.MaxValue) // trace test if we have a valid average range
					trace(ETraceLevel.Debug, $"sendEntry - testing for bearish range expansion - Range({range}) RangePct({rangePct}) AvgRange({m_averageRange.Value})");

				if (m_averageRange.Value == double.MaxValue)
					filterTally("averageRangeUnavailable (LookBack needs history/MaxBarsBack)", "m_averageRange is not ready (LookBack needs history/MaxBarsBack)");
				else if (!bearishExpansion(IntradayOpen, IntradayClose, m_averageRange.Value))   //RB-01: was range < 0.0, which can never pass with a positive average
					filterTally("noBearishRangeExpansion", "rangePct(" + rangePct.ToString("0.####") + ") vs AvgRange(" + m_averageRange.Value.ToString("0.####") + ")");
				else
				{
					int size = positionSize();
					if (size > 0)
					{
						trace(ETraceLevel.Info, $"sendEntry - bearish range expansion detected - Range({range}) RangePct({rangePct}) AvgRange({m_averageRange.Value}) size({size})");
						m_entry.Send(size); filterTally("ENTRY");
					}
					else filterTally("positionSize=0", "positionSize() returned 0 after a bearish range expansion (#159 ThreeCap sizer: see its SIZE skip line)");
				}
			}
		}

		// <rb-pure> RB-01
		/// <summary>RB-01: (open - close) / open, 0 when open is 0.</summary>
		public static double bearishRangePct(double open, double close)
		{
			return open != 0.0 ? (open - close) / open : 0.0;
		}

		/// <summary>RB-01: a bearish range expansion is a down move (open &gt; close) whose range percent exceeds the average range.</summary>
		public static bool bearishExpansion(double open, double close, double averageRange)
		{
			return open - close > 0.0 && averageRange < bearishRangePct(open, close);
		}
		// </rb-pure>
	}
}