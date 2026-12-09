using System;

namespace PowerLanguage.Strategy
{
	/// <summary>
	/// Requires an exchange-time RTH session on Data1 and Data2. A local-time or extended-hours chart disables entries (RB-24).
	/// Enter a long position and manage it around a range expansion breakout (e.g. %change of today > %change of last X days).
	/// Strategy exit is controlled to look for a specific 
	/// 
	/// Timeframes:
	///		1 - Minute timeframe - you'd like to keep this to short timeframes as breakouts occur quickly and early entry is imperative.
	///		2 - Daily - Daily timeframe used to measure %change of previous days to decide entry for current day.
	///		3 - Optional market daily series (e.g. SPY Daily) for the market-mode filter (fast/slow MA 11/21 must be bullish). Leave it out to trade without a market
	///		    filter. MultiCharts does not mix chart time zones, and RB-24 requires every series on Exchange time, so on a futures chart Data3 must itself be an
	///		    exchange-time series of the same exchange (e.g. @ES Daily on an @ES chart) or be left out; SPY cannot be added to an @ES Exchange-time chart.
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
	///		Stop loss placement determines where to place the stop-loss, ideally for a breakout the current day low is the ideal stop-loss but other options are given. An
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
	public class _BreakoutAutoLELX : _BreakoutAutoBase
	{
		//types


		//constants
		public const string DEFAULT_START_TIME = "09:30";
		public const string DEFAULT_END_TIME = "10:00";
		public const double DEFAULT_AVG_VOLUME_FILTER = 150000.0;

		//properties
		[Input] public string StartTime { get; set; }           // Start time for the entries to be taken, default to 09:30 (assuming stock exchange local time)
		[Input] public string EndTime { get; set; }             // End time for entries to be taken, defaul to 10:00 (assuming stock exchange local time)
		[Input] public double AvgVolumeFilter { get; set; }			// Required average volume over the last three days, this is to make sure we stay out of low float stocks that can be all over the place on low volume. 

		//attribute
		private DateTime m_startTime;
		private DateTime m_endTime;

		//interface methods
		public _BreakoutAutoLELX(object _ctx) : base(_ctx, true) { }

		protected override void Create()
		{
			base.Create();
			StartTime = DEFAULT_START_TIME;
			EndTime = DEFAULT_END_TIME;
			AvgVolumeFilter = DEFAULT_AVG_VOLUME_FILTER;
		}

		protected override void StartCalc()
		{
			base.StartCalc();
			if (!DateTime.TryParse(StartTime, out m_startTime)) throw new ArgumentException($"Failed to parse start time {StartTime}.");
			if (!DateTime.TryParse(EndTime, out m_endTime)) throw new ArgumentException($"Failed to parse end time {EndTime}.");
			if (AvgVolumeFilter < 0.0) throw new ArgumentException("Average volume filter value must be greater or equal to zero.");
			if (m_startTime.TimeOfDay > m_endTime.TimeOfDay) throw new ArgumentException($"Start time {StartTime} must be less than end time {EndTime}.");
		}


		//methods
		protected override void sendEntry()
		{
			//entry window first (cheap; the filters below are only evaluated, and counted, on the bars that could enter)
			if (m_tradingTimeframe.Time[0].TimeOfDay < m_startTime.TimeOfDay || m_tradingTimeframe.Time[0].TimeOfDay > m_endTime.TimeOfDay) return;

			EMarketMode mode = MarketMode;
			if (mode != EMarketMode.Unknown && mode != EMarketMode.Bullish)
			{
				filterTally("marketMode=" + mode, "MarketMode(" + mode + ") is not bullish");
				trace(ETraceLevel.Debug, $"sendEntry - market mode {mode} is not bullish");
				return;
			}

			//pre - existing momentum check
			//RB-16: "yesterday" is the daily bar dailyBarForDate finds for the previous trading date (RB-15 rule), not a fixed [1]:
			//        Data2[0] may already be yesterday (real-time history matching), in which case [1] skipped yesterday.
			int y;
			DateTime yesterday = previousTradingDate(m_dailyTimeframe, m_tradingTimeframe.Time[0]);
			if (yesterday == DateTime.MinValue || !dailyBarForDate(m_dailyTimeframe, yesterday, out y))
			{
				filterTally("noPreviousDailyBar", "no previous trading day bar on the daily feed before " + m_tradingTimeframe.Time[0].ToString("yyyy-MM-dd"));
				trace(ETraceLevel.Debug, $"sendEntry - no previous trading day bar on the daily feed before {m_tradingTimeframe.Time[0]:yyyy-MM-dd}");
				return;
			}
			//RB-43/MBB: Lowest(63/126, y) reads 63/126 + y - 1 daily bars back; evaluating it unguarded threw "Tried to reference back more bars
			//(MaxBarsBack + 1) than allowed by MaxBarsBack" on every bar when MaxBarsBack < 126 + y - 1 (the CurrentBar tests only guarded the
			//result, not the read). A lookback that does not fit yields 0.0 = "clause not available" (see momentumClauses).
			if (!hasBarsBack(m_dailyTimeframe, 3, y, "sendEntry avgVolume(3)"))
			{
				filterTally("avgVolumeUnreadable (history/MaxBarsBack)", "3-bar volume lookback at yesterday ago " + y + " does not fit history/MaxBarsBack");
				return;
			}
			double avgVolume = m_dailyTimeframe.Volume.Average(3, y);
			if (!(avgVolume > AvgVolumeFilter))
			{
				filterTally("avgVolume<=AvgVolumeFilter", "avgVolume(" + avgVolume.ToString("0.##") + ") <= AvgVolumeFilter(" + AvgVolumeFilter.ToString("0.##") + ")");
				return;
			}
			double low21 = hasBarsBack(m_dailyTimeframe, 21, y, "sendEntry low21") ? m_dailyTimeframe.Close.Lowest(21, y) : 0.0;
			double low63 = hasBarsBack(m_dailyTimeframe, 63, y, "sendEntry low63") ? m_dailyTimeframe.Close.Lowest(63, y) : 0.0;
			double low126 = hasBarsBack(m_dailyTimeframe, 126, y, "sendEntry low126") ? m_dailyTimeframe.Close.Lowest(126, y) : 0.0;
			double closeY = m_dailyTimeframe.Close[y];
			int unavailable;
			int clauses = momentumClauses(closeY, low21, low63, low126, MOMENTUM_RATIO, out unavailable);
			trace(ETraceLevel.Debug, $"sendEntry - momentum filter yesterday({yesterday:yyyy-MM-dd}) ago({y}) close({closeY}) avgVolume({avgVolume}) low21({low21}) low63({low63}) low126({low126}) clauses({clauses}) unavailable({unavailable})");
			if (clauses == 0)
			{
				//#170 native check (c): with an unreadable lookback (history/MaxBarsBack) a failed clause set proves nothing about momentum, so the
				//reject is tallied under its own key (momentumRejectKey) and not as "momentum: no 21/63/126-day low ..."
				filterTally(momentumRejectKey(unavailable), "yesterday close(" + closeY.ToString("0.##") + ") low21(" + low21.ToString("0.##") + ") low63(" + low63.ToString("0.##") + ") low126(" + low126.ToString("0.##") + ") clauses(" + clauses + ") unavailable(" + unavailable + ")");
				return;
			}

			double range = IntradayClose - IntradayOpen;  //bar must be bullish to yield a positive range expansion
			double rangePct = (IntradayOpen != 0.0) ? range / IntradayOpen : 0.0;
			if (m_averageRange.Value == double.MaxValue)
			{
				filterTally("averageRangeUnavailable (LookBack needs history/MaxBarsBack)", "m_averageRange is not ready (LookBack needs history/MaxBarsBack)");
				return;
			}

			trace(ETraceLevel.Debug, $"sendEntry - testing for bullish range - Range({range}) RangePct({rangePct}) AvgRange({m_averageRange.Value}) DailyRange({IntradayClose - IntradayOpen}) IC({IntradayClose}) IO({IntradayOpen}) DC({m_dailyTimeframe.Close[0]}) DO({m_dailyTimeframe.Open[0]})");
			if (!(range > 0.0))
			{
				filterTally("dayNotBullish", "intraday range " + range.ToString("0.####") + " is not bullish");
				return;
			}
			if (!(m_averageRange.Value < rangePct))
			{
				filterTally("noRangeExpansion", "rangePct(" + rangePct.ToString("0.####") + ") <= AvgRange(" + m_averageRange.Value.ToString("0.####") + ")");
				return;
			}

			int size = positionSize();
			if (size > 0)
			{
				trace(ETraceLevel.Info, $"sendEntry - bullish range expansion detected - Range({range}) RangePct({rangePct}) AvgRange({m_averageRange.Value}) size({size})");
				m_entry.Send(size); filterTally("ENTRY");
			}
			else filterTally("positionSize=0", "positionSize() returned 0 after a bullish range expansion (#159 ThreeCap sizer: see its SIZE skip line)");
		}

		// <rb-pure> RB-43/diag
		/// <summary>yesterday's close must be this many times the 21/63/126-day closing low for the momentum filter (hard-coded, not an input).</summary>
		public const double MOMENTUM_RATIO = 1.3;

		/// <summary>
		/// Which of the 21/63/126-day momentum clauses pass (bit 1 / 2 / 4): closeY / lowN &gt; ratio. A low of 0.0 means the lookback was not
		/// readable (history or MaxBarsBack, see hasBarsBack) and the clause is false; <paramref name="unavailable"/> holds those bits.
		/// </summary>
		public static int momentumClauses(double closeY, double low21, double low63, double low126, double ratio, out int unavailable)
		{
			unavailable = (low21 == 0.0 ? 1 : 0) | (low63 == 0.0 ? 2 : 0) | (low126 == 0.0 ? 4 : 0);
			int mask = 0;
			if (low21 != 0.0 && closeY / low21 > ratio) mask |= 1;
			if (low63 != 0.0 && closeY / low63 > ratio) mask |= 2;
			if (low126 != 0.0 && closeY / low126 > ratio) mask |= 4;
			return mask;
		}

		/// <summary>The filter-tally key of a momentum reject (no clause passed): "momentum: ..." when all three lookbacks were readable, otherwise
		/// "lookbacksUnreadable: 63,126-day (history/MaxBarsBack)", because the unreadable clauses could not pass.</summary>
		public static string momentumRejectKey(int unavailable)
		{
			if (unavailable == 0)
				return "momentum: no 21/63/126-day low is " + MOMENTUM_RATIO.ToString("0.0#", System.Globalization.CultureInfo.InvariantCulture) + "x below yesterday's close";
			return "lookbacksUnreadable: " + momentumNames(unavailable) + " (history/MaxBarsBack)";
		}

		public static string momentumNames(int mask)
		{
			string s = "";
			if ((mask & 1) != 0) s += "21";
			if ((mask & 2) != 0) s += (s.Length > 0 ? "," : "") + "63";
			if ((mask & 4) != 0) s += (s.Length > 0 ? "," : "") + "126";
			return s + "-day";
		}
		// </rb-pure>
	}
}
