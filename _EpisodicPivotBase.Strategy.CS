using System;
using System.Drawing;
using System.Linq;
using PowerLanguage.Function;
using ATCenterProxy.interop;

namespace PowerLanguage.Strategy
{
	///<summary>
	///Episodic pivot base class to add common trade management and exit code shared by episodic pivot signals.    
	///Data feeds:
	/// 1 1/5/15-minute chart for the exit calculations
	///	2 Daily chart for the exit
	///Exit Rules
	///The first 5 days are crucial for a successful trade, chickens can turn against you while ducks can turn down after 5-days.EP's also tend to fizzle out over time so most of the profit is made in the first 5 days - if the stock is not moving or stalling out exit the trade.
	///	• Don't worry about the ADR here
	///	• Larger cap stocks(>10B) tend to move sideways to up, so you might need different trade management for them.
	///		○ 84% of large cap stocks tend to move sideways to upward for at least 5 days - this strategy just works on the inputs, any partitioning on fundamental factors need to be made in the portfolio manager
	///		○ Maybe user a slightly less percentage since these stocks do not necessarily move as quickly as smaller cap stocks.
	///	1. Exit half the position if it's up and move SL to breakeven on 5-days
	///		a. Roll the rest of the position to exit on an overextension or a close under the 10MA, 20MA or even the 50MA - if you've made a good risk to reward ratio (e.g. 10x or more then start following on the 10MA as to not allow the market to turn against you).
	///	2. Exit full position
	///		a.If the stock did not break the high of the EP entry day after 5-days (EP day is day 0, next day 1 etc.)
	///		b.If the stock is in a bullish overextension - use an ATR factor above the 10MA
	///		c.If the stock shoot up on the EP day tend to reverse course, e.g. 20%+ exit full position on EP day
	///		d.Once the position is up 10x/20x of the risk tighten the trailing stop to the 10MA to avoid the market turn against you
	///If the stock shoot up on the EP day tend to reverse course, e.g. 20%+ exit full position on EP day
	///Requires an exchange-time RTH session on the minute and daily feeds (RequestTimeZone.Exchange). A local-time or extended-hours chart disables entries (RB-24).
	///</summary>
	public class _EpisodicPivotBase : _CustomSignal
	{
		//constants
		public const string DEFAULT_MARKET_OPEN = "09:30";  //default time used for stock market open
		public const string DEFAULT_MARKET_CLOSE = "16:00"; //default time used for stock market close
		public const string DEFAULT_START_TIME = "09:30";		//stock market regular open time
		public const string DEFAULT_END_TIME = "16:00";			//stock market regular close time
		public const int DEFAULT_FAST_MA = 10;
		public const double DEFAULT_STOP_LOSS_BUFFER = 0.01; //stop-loss buffer as an absolute price below the stop reference, e.g. 0.01 = $0.01 (D-4 / RB-25)
		public const double DEFAULT_OVEREXTENSION_PERCENT = 0.1;  //exit position if the stock is overextended above the fast MA
		public const double DEFAULT_TRAILING_PERCENT_ACTIVATION = 0.2; //activate trailing stop at this percentage
		public const double DEFAULT_TRAILING_PERCENT = 0.05; //trailing stop at this percentage - this is used to determine the trailing stop based on the entry date
		public const int DEFAULT_FIRST_EXIT_DAYS_COUNT = 5; //first exit days count - this is used to determine the first exit days count based on the entry date
		public const double DEFAULT_EP_DAY_PERCENT_LIMIT = 0.3; //exit full position on EP day if the stock is up more than this percentage - this is used to determine the exit days count based on the entry date
		public const double DEFAULT_TIGHT_STOP_RISK_REWARD = 10.0; //activate tight stop at Fast MA once the risk reward ratio exceeds this ratio
		public const double DEFAULT_PROFIT_PERCENT_BREAKEVEN = 0.05; //move stop-loss to breakeven after this percentage of profit - this is used to determine the first exit days count based on the entry date

		//types
		public enum EExitDaysCountStrategy
		{
			CalendarDays,
			TradingDays
		};

		//properties
		[Input] public double StopLossBuffer { get; set; } //absolute price below the stop reference, e.g. 0.01 = $0.01 (D-4 / RB-25)
		[Input] public double OverextensionPercent { get; set; }  //overextension percent above the fast MA that would trigger an exit
		[Input] public double TrailingPercentActivation { get; set; } //activate trailing stop at this percentage - this is used to determine the trailing stop based on the entry date
		[Input] public double TrailingPercent { get; set; } //trailing stop at this percentage - this is used to determine the trailing stop based on the entry date
		[Input] public EExitDaysCountStrategy ExitDaysCountStrategy { get; set; } //exit days count strategy - this is used to determine the exit days count based on the entry date
		[Input] public int FirstExitDaysCount { get; set; } //first exit days count - this is used to determine the first exit days count based on the entry date
		[Input] public double EPDayPercentLimit { get; set; } //exit full position on EP day if the stock is up more than this percentage - this is used to determine the exit days count based on the entry date
		[Input] public double TightStopRiskReward { get; set; } //activate tight stop loss once the risk reward ratio exceeds this ratio
		[Input] public double ProfitPercentBreakeven { get; set; } //move stop-loss to breakeven after this percentage of profit - this is used to determine the first exit days count based on the entry date

		//attribute
		private IOrderMarket m_lxPartial;
		private IOrderMarket m_lxAll;
		private IOrderMarket m_lxLastBar;   //RB-29: MarketThisBar so the last-bar exit fills at this bar's close
		private IOrderPriced m_lxStopLoss;
		private IOrderPriced m_lxTightStopAll;
		private PowerLanguage.Function._SuperSmoother m_fastMA;
		private double m_stopLoss;
		private double m_overextensionPercent;
		protected String m_stpEntryOrderName;
		protected String m_lmtEntryOrderName;
		protected DateTime m_marketOpenTime;
		protected DateTime m_marketCloseTime;
		protected IInstrument m_minuteTimeFrame;
		protected IInstrument m_dailyTimeFrame;
		private double m_epDayPercentLimit;
		private double m_tightStopPrice;
		private bool m_noEntryLogged;          //RB-02: the "no entry order found" Error is traced once per position
		private DateTime m_entryDayDate;       //RB-12: the entry date the stored lows belong to
		private double m_entryDayLow;          //RB-12: the low of the entry day (running IntradayLow while on the entry date)
		private DateTime m_laterDayDate;       //RB-12: the later (post-entry) day being accumulated
		private double m_laterDayLow;          //RB-12: running low of that later day
		private double m_laterDaysLow;         //RB-12: min low of the COMPLETED later days
		protected bool m_exchangeTimeZone;     //RB-24: Exchange time zone on Data1 and Data2

		//interface methods
		public _EpisodicPivotBase(object _ctx) : base(_ctx) { }

		protected override void Create()
		{
			base.Create();
			m_fastMA = new PowerLanguage.Function._SuperSmoother(this);
			StopLossBuffer = DEFAULT_STOP_LOSS_BUFFER;
			OverextensionPercent = DEFAULT_OVEREXTENSION_PERCENT;
			TrailingPercentActivation = DEFAULT_TRAILING_PERCENT_ACTIVATION;
			TrailingPercent = DEFAULT_TRAILING_PERCENT;

			ExitDaysCountStrategy = EExitDaysCountStrategy.TradingDays;
			FirstExitDaysCount = DEFAULT_FIRST_EXIT_DAYS_COUNT;
			EPDayPercentLimit = DEFAULT_EP_DAY_PERCENT_LIMIT;
			TightStopRiskReward = DEFAULT_TIGHT_STOP_RISK_REWARD;
			ProfitPercentBreakeven = DEFAULT_PROFIT_PERCENT_BREAKEVEN;
			m_lxPartial = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "EPLXP", EOrderAction.Sell, OrderExit.Total));
			m_lxAll = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.Default, "EPLXA", EOrderAction.Sell));
			m_lxLastBar = OrderCreator.MarketThisBar(new SOrderParameters(Contracts.Default, "EPLXLB", EOrderAction.Sell));   //RB-29
			m_lxStopLoss = OrderCreator.Stop(new SOrderParameters(Contracts.Default, "EPLXSL", EOrderAction.Sell));
			m_lxTightStopAll = OrderCreator.Stop(new SOrderParameters(Contracts.Default, "EPLXTSL", EOrderAction.Sell));

			m_marketOpenTime = DateTime.ParseExact(DEFAULT_MARKET_OPEN, "HH:mm", null);
			m_marketCloseTime = DateTime.ParseExact(DEFAULT_MARKET_CLOSE, "HH:mm", null);
		}

		protected override void StartCalc()
		{
			base.StartCalc();
			if (StopLossBuffer < 0) throw new Exception("StopLossBuffer must be larger than or equal to zero, e.g. 0.01 = $0.01 below the stop reference (absolute price, D-4 / RB-25).");
			if (OverextensionPercent < 0) throw new Exception("Overextension percent must be larger than zero, e.g. 0.08 would imply 8% above the fast MA");
			if (TrailingPercentActivation < 0 || TrailingPercentActivation > 1) throw new Exception("TrailingPercentActivation must be larger than zero and less than or equal to one, e.g. 0.1 would imply 10% above the entry price.");
			if (TrailingPercent < 0 || TrailingPercent > 1) throw new Exception("TrailingPercent must be larger than zero and less than or equal to one, e.g. 0.02 would imply 2% below the entry price.");
			if (FirstExitDaysCount <= 0) throw new Exception("FirstExitDaysCount must be larger than zero.");
			if (EPDayPercentLimit <= 0) throw new Exception("EPDayPercentLimit must be larger than zero.");
			if (TightStopRiskReward <= 1) throw new Exception("FastMATightStopRiskReward must be larger than one.");
			m_minuteTimeFrame = BarsOfData(1);
			m_dailyTimeFrame = BarsOfData(2);
			m_exchangeTimeZone = m_minuteTimeFrame.Info.TimeZone == RequestTimeZone.Exchange
				&& m_dailyTimeFrame.Info.TimeZone == RequestTimeZone.Exchange;
			if (!m_exchangeTimeZone)
				trace(ETraceLevel.Error, "StartCalc - minute or daily TimeZone is not Exchange; entries are disabled. Use an exchange-time RTH session (RB-24).");
			m_fastMA.Instrument = m_dailyTimeFrame;
			m_fastMA.Length = DEFAULT_FAST_MA;
			m_overextensionPercent = OverextensionPercent + 1.0;
			m_epDayPercentLimit = 1 + EPDayPercentLimit;
			m_tightStopPrice = 0.0;
		}

		protected override void CalcBar()
		{
			CurSpecOrdersMode = ESpecOrdersMode.PerContract;
			base.CalcBar();
			if (StrategyInfo.MarketPosition == 0)
			{
				//reset stop-loss prices for next position computation
				m_stopLoss = double.MinValue;
				m_tightStopPrice = double.MinValue;
				m_noEntryLogged = false;
				m_entryDayDate = DateTime.MinValue;
				return;
			}

			//determine the entry date of the trade  
			DateTime entryDate = orderEntryTime(m_stpEntryOrderName, m_lmtEntryOrderName);
			int daysCount = 0;
			if (entryDate == DateTime.MinValue)
			{
				//RB-02: an unmatched entry name makes every day the entry day; say so once per position
				if (!m_noEntryLogged)
				{
					m_noEntryLogged = true;
					trace(ETraceLevel.Error, $"CalcBar - no entry order found for position with entry names ({m_stpEntryOrderName}, {m_lmtEntryOrderName}), can not determine daysCount since entry.");
				}
			}
			else
			{
				daysCount = ExitDaysCountStrategy == EExitDaysCountStrategy.CalendarDays ? calendarDayCount(entryDate, Bars.Time[0]) : tradingDayCount(entryDate, Bars.Time[0]);
				trace(ETraceLevel.Debug, $"CalcBar - entry date({entryDate.ToString("yyyy-MM-dd HH:mm:ss")}) DaysCount({daysCount})");
			}

			if (daysCount >= ExecInfo.MaxBarsBack)
				trace(ETraceLevel.Error, $"CalcBar - daysCount {daysCount} larger than MaxBarsBack {ExecInfo.MaxBarsBack}");

			//determine the entry day risk that was taken
			double entryRisk = 0.0;
			if (m_marketOpenTime.TimeOfDay <= entryDate.TimeOfDay && m_marketCloseTime.TimeOfDay >= entryDate.TimeOfDay)   //NOTE: This assumes entry times are based on the Exchange times since the market open/close times would be based on exchange times.
			{
				//Entry was taken during market hours. Use the same date-keyed window as the RB-12 stop (Analyst #164):
				//Low.Lowest(daysCount, 0) drops the entry day on the session's last bar (Data2[0] becomes today), entryRisk
				//can go near-zero or negative, and the tight-stop check (gated on Status==Close) only runs on that wrong bar.
				double windowLow = entryWindowLow(entryDate);
				entryRisk = rthEntryRisk(StrategyInfo.AvgEntryPrice, windowLow);
				trace(ETraceLevel.Debug, $"CalcBar - RTH entry risk {entryRisk} = AvgEntry({StrategyInfo.AvgEntryPrice}) - entryWindowLow({windowLow})");
			}
			else
			{
				//Entry was taken pre-post-market hours: the stop is entry - StopLossBuffer (below), so the risk distance is the buffer (RB-04)
				entryRisk = preMarketEntryRisk(StopLossBuffer);
				trace(ETraceLevel.Debug, $"CalcBar - pre-/post-market entry risk {entryRisk} = StopLossBuffer");
			}

			//exit half position on first exit days after the entry and we have not exited anything out of the current position
			//RB-13: only "if it's up" (exit rule 1) and never a zero-size order (1 share has no half)
			if (daysCount >= FirstExitDaysCount && CurrentPosition.ClosedTrades.Count == 0)
			{
				int size = halfExitSize(StrategyInfo.MarketPosition);
				bool up = CurrentPosition.OpenProfit > 0;
				trace(ETraceLevel.Debug, $"CalcBar - half exit check {m_lxPartial.Info.Name} ExitSize({size}) FullPositionSize({CurrentPosition.OpenLots}) OpenProfit({CurrentPosition.OpenProfit}) Up({up})");
				if (up && size >= 1) m_lxPartial.Send(size);
			}

			//generate entry day stop-loss

			//NOTE: A few things to keep in mind determining the entry day low and the stop-loss:
			// * Depending on the entry time whether it was a during market hours entry or a pre-/post-market, based on that we will determine the stop-loss price.
			// * Market hours stop-loss:
			//		* If we are still in a position on the entry day is would mean that the IntradayLow would reflect low of the day when the entry was taken.
			//		* If we are still in a position after a few days it would also mean that a lookback on the low of the n-days since entry would also reflect the
			//		  entry day low since we always want to enforce an exit that is right at the low of the entry day at least.
			//		* Given the above two invariants we will keep our stop-loss based on those calculations with the stop-loss buffer.
			//		* We NEVER allow the stop-loss to go lower since that would increase our risk, it can only go up.
			// * Pre-/post-market hours stop-loss:
			//		* Average entry price minus the stop-loss buffer price.
			if (m_marketOpenTime.TimeOfDay <= entryDate.TimeOfDay && m_marketCloseTime.TimeOfDay >= entryDate.TimeOfDay)		//NOTE: This assumes entry times are based on the Exchange times since the market open/close times would be based on exchange times.
			{
				//RB-12: the entry-day low is stored by date (the Data2 Lowest(daysCount, 0) window dropped the entry day on the session's last bar)
				double dayLow = entryWindowLow(entryDate);
				double stopLoss = dayLow - StopLossBuffer;
				m_stopLoss = m_stopLoss == double.MinValue || m_stopLoss < stopLoss ? stopLoss : m_stopLoss;  //stop-loss can only be initialized or move up (it can never move down)
				trace(ETraceLevel.Debug, $"CalcBar - generating entry day ({entryDate.ToString("yyyy-MM-dd HH:mm::ss")}) stop-loss {m_lxStopLoss.Info.Name} at {m_stopLoss} based on market hours trading entry (computed stop-loss based on day low {stopLoss}).");
			}
			else
			{
				m_stopLoss = this.StrategyInfo.AvgEntryPriceAtBroker != 0.0 ? StrategyInfo.AvgEntryPriceAtBroker : StrategyInfo.AvgEntryPrice;
				m_stopLoss -= StopLossBuffer;
				trace(ETraceLevel.Debug, $"CalcBar - generating entry day {entryDate.ToString("yyyy-MM-dd HH:mm::ss")} stop-loss {m_lxStopLoss.Info.Name} at {m_stopLoss} based on pre-/post-market hours trading entry. AverageEntryPrice({StrategyInfo.AvgEntryPrice}) AverageEntryPriceAtBroker({StrategyInfo.AvgEntryPriceAtBroker})");
			}

			m_lxStopLoss.Send(m_stopLoss);

			//generate the breakeven stop-loss if the position is up by a certain percentage
			if (ProfitPercentBreakeven != 0)
			{
				double breakEvenStopAmount = this.StrategyInfo.AvgEntryPrice * ProfitPercentBreakeven;
				trace(ETraceLevel.Debug, $"CalcBar - generating breakeven stop-loss if profit is up by {breakEvenStopAmount} based on {ProfitPercentBreakeven} percentage breakeven.");
				GenerateBreakEven(breakEvenStopAmount);
			}

			//generate trailing stop-loss
			if (TrailingPercentActivation != 0 && TrailingPercent != 0)
			{
				double trailingActivationAmount = this.StrategyInfo.AvgEntryPrice * TrailingPercentActivation;
				trace(ETraceLevel.Debug, $"CalcBar - generating trailing stop-loss at {trailingActivationAmount} based on TrailingPercentActivation({TrailingPercentActivation}) and AvgEntryPrice({this.StrategyInfo.AvgEntryPrice}).");
				GeneratePercentTrailing(trailingActivationAmount, TrailingPercent);
			}

			//exit the rest of the position based on general exit rules
			///	2. Exit full position
			///		a.If the stock did not break the HIGH of the EP entry day after 5-days (EP day is day 0, next day 1 etc.)
			///		b.If the stock is in a bullish overextension - use a specific percentage above the 10MA as overextension measure
			///		c.If the stock shoot up on the EP day they tend to reverse course, e.g. 20%+ exit full position on EP day
			///		d.Once the position is up 10x/20x of the risk tighten the trailing stop to the most recent bar low.
			//a. same Data2 shift as the old Lowest(daysCount, 0) window: High[daysCount] on the session's last bar (the only bar
			//   this check runs on) is the day before the entry, not the EP day's high. Find that high by date.
			if (daysCount == FirstExitDaysCount && m_dailyTimeFrame.Status == EBarState.Close)
			{
				int entryDayAgo;
				if (!dailyBarForDate(m_dailyTimeFrame, entryDate, out entryDayAgo))
					trace(ETraceLevel.Warning, $"CalcBar - no daily bar for entry date {entryDate:yyyy-MM-dd} in the lookback, skipping the no-break-high check");
				else if (m_dailyTimeFrame.High[entryDayAgo] > IntradayClose)
				{
					trace(ETraceLevel.Info, $"CalcBar - exiting position with {m_lxAll.Info.Name + "NBH"} since close after {FirstExitDaysCount} days did not break the high of the EP day (entry day high {m_dailyTimeFrame.High[entryDayAgo]}, close {IntradayClose}).");
					m_lxAll.Send(m_lxAll.Info.Name + "NBH"); // NBH = no break high
				}
			}

			//NOTE: We need to disable the bullish overextension initially since on an episodic pivot the stock will almost certainly be overextended for the first
			//      few days of the trade.
			if (m_fastMA[0] != 0.0 && daysCount >= DEFAULT_FAST_MA / 2 && m_minuteTimeFrame.Close[0] > (m_fastMA[0] * m_overextensionPercent) && m_minuteTimeFrame.Status == EBarState.Close)  //b.
			{
				trace(ETraceLevel.Info, $"CalcBar - exiting position with {m_lxAll.Info.Name + "OE"} based on bullish overextension.");
				m_lxAll.Send(m_lxAll.Info.Name + "OE"); // OE = overextension
			}

			if (daysCount == 0 && m_minuteTimeFrame.Status == EBarState.Close && IntradayOpen != 0 && (m_minuteTimeFrame.Close[0] / IntradayOpen) > m_epDayPercentLimit) //c.
			{
				trace(ETraceLevel.Info, $"CalcBar - exiting position with {m_lxAll.Info.Name + "EPL"} based on EP day percentage limit.");
				m_lxAll.Send(m_lxAll.Info.Name + "EPL"); // EPL = EP day percent limit
			}

			//RB-03: open R in price units per share (was realised position dollars / per-share risk)
			double r = openR(Bars.Close[0], StrategyInfo.AvgEntryPrice, entryRisk);
			trace(ETraceLevel.Debug, $"CalcBar - tight stop check openR({r}) threshold({TightStopRiskReward}) entryRisk({entryRisk})");
			if (tightStopFires(r, TightStopRiskReward) && m_dailyTimeFrame.Status == EBarState.Close) //d.
			{
				//start trailing under the low of the most recent bar with stop-loss just moving upward
				if (m_tightStopPrice == double.MinValue)
					m_tightStopPrice = m_minuteTimeFrame.Low[0];
				else
					m_tightStopPrice = m_tightStopPrice > m_minuteTimeFrame.Low[0] ? m_tightStopPrice : m_minuteTimeFrame.Low[0];

				trace(ETraceLevel.Info, $"CalcBar - trailing tight stop-loss {m_lxTightStopAll.Info.Name} at {m_tightStopPrice} due to open R {r} > {TightStopRiskReward}.");
				m_lxTightStopAll.Send(m_tightStopPrice);
			}

		}

		// RB-29: run before journalScan and RUN-END (those happen at the end of base.CalcBar, which this class calls first).
		// MarketThisBar often does not appear in ClosedTrades until after CalcBar, so journalLastBarExit writes the row now.
		protected override void onLastHistoricalClose()
		{
			trace(ETraceLevel.Info, $"CalcBar - exiting position with {m_lxLastBar.Info.Name + "LBOC"} on last bar during back testing (this bar's close)");
			m_lxLastBar.Send(m_lxLastBar.Info.Name + "LBOC"); // LBOC = last bar on chart; MarketThisBar fills at this close
			journalLastBarExit(m_lxLastBar.Info.Name + "LBOC");
		}

		//methods

		/// <summary>RB-12: min(entry-day low, lows of the later COMPLETED days) on Data1, stored by date (no Data2 index). On the entry
		/// date it is the running IntradayLow. The caller ratchets the stop (it never moves down), so the stop stays at the entry-day low
		/// minus the buffer unless a later stop is higher.</summary>
		private double entryWindowLow(DateTime entryDate)
		{
			if (entryDate == DateTime.MinValue) return IntradayLow;   //no entry found (RB-02 Error traced): daysCount is 0, today's low as before
			DateTime today = m_minuteTimeFrame.Time[0].Date;
			if (m_entryDayDate != entryDate.Date)
			{
				m_entryDayDate = entryDate.Date; m_entryDayLow = double.MaxValue;
				m_laterDayDate = DateTime.MinValue; m_laterDayLow = double.MaxValue; m_laterDaysLow = double.MaxValue;
			}
			if (today == m_entryDayDate) m_entryDayLow = Math.Min(m_entryDayLow, IntradayLow);
			else if (today > m_entryDayDate)
			{
				if (today != m_laterDayDate)
				{
					if (m_laterDayDate != DateTime.MinValue) m_laterDaysLow = Math.Min(m_laterDaysLow, m_laterDayLow);   //that later day is complete
					m_laterDayDate = today; m_laterDayLow = double.MaxValue;
				}
				m_laterDayLow = Math.Min(m_laterDayLow, m_minuteTimeFrame.Low[0]);
			}
			if (m_entryDayLow == double.MaxValue) m_entryDayLow = IntradayLow;   //loaded after the entry day: best available
			double low = Math.Min(m_entryDayLow, m_laterDaysLow);
			trace(ETraceLevel.Debug, $"entryWindowLow - entryDay({m_entryDayDate:yyyy-MM-dd}) entryDayLow({m_entryDayLow}) laterCompletedLow({(m_laterDaysLow == double.MaxValue ? double.NaN : m_laterDaysLow)}) low({low})");
			return low;
		}

		// <rb-pure> RB-03/04/05/11/13 plus the RB-03 entryRisk-window follow-up (tests/RootStrategyTests extracts this region)
		/// <summary>RB-03: open R in price units: (close - avgEntry) / risk; NaN when the risk is not positive.</summary>
		public static double openR(double close, double avgEntry, double risk)
		{
			return risk > 0 ? (close - avgEntry) / risk : double.NaN;
		}

		/// <summary>RB-03: the tight stop fires only when open R is known and above the threshold.</summary>
		public static bool tightStopFires(double openR, double threshold)
		{
			return !double.IsNaN(openR) && openR > threshold;
		}

		/// <summary>RB-04 / RB-05: pre-/post-market stop = entry - buffer, so the risk distance is the buffer itself (absolute, D-4).</summary>
		public static double preMarketEntryRisk(double stopLossBuffer)
		{
			return stopLossBuffer;
		}

		/// <summary>RB-11: regular-hours risk = close - (intraday low - buffer), the distance to the stop that is actually sent.</summary>
		public static double rthRisk(double close, double intradayLow, double stopLossBuffer)
		{
			return close - (intradayLow - stopLossBuffer);
		}

		/// <summary>RB-03 follow-up: RTH entry risk in price units, AvgEntry minus the date-keyed entry-window low (same low the RB-12 stop uses).</summary>
		public static double rthEntryRisk(double avgEntry, double windowLow)
		{
			return avgEntry - windowLow;
		}

		/// <summary>Min of the lows of visible daily bars (Time &lt;= now) dated on or after the entry date. A session-last bar
		/// that newly exposes today does not drop the entry day. NaN if no such bar is visible.</summary>
		public static double entryWindowLowFromDaily(Func<int, DateTime> timeAt, Func<int, double> lowAt, int count, DateTime now, DateTime entryDate)
		{
			double min = double.MaxValue;
			bool any = false;
			for (int i = 0; i < count; ++i)
			{
				DateTime t = timeAt(i);
				if (t > now) continue;                 //no lookahead
				if (t.Date < entryDate.Date) break;    //walked past the entry date
				min = Math.Min(min, lowAt(i));
				any = true;
			}
			return any ? min : double.NaN;
		}

		/// <summary>The old Lowest(daysCount, 0) over bars visible at now (Time &lt;= now). NaN if fewer than daysCount bars are visible.</summary>
		public static double lowestDaysCountWindow(Func<int, DateTime> timeAt, Func<int, double> lowAt, int count, DateTime now, int daysCount)
		{
			if (daysCount <= 0) return double.NaN;
			double min = double.MaxValue;
			int seen = 0;
			for (int i = 0; i < count && seen < daysCount; ++i)
			{
				DateTime t = timeAt(i);
				if (t > now) continue;
				min = Math.Min(min, lowAt(i));
				seen++;
			}
			return seen >= daysCount ? min : double.NaN;
		}

		/// <summary>RB-26: the final size is the min of the positive components; a disabled leg (percent 0 / size 0) is left out of the min so it does not force a zero entry.</summary>
		public static int pickSize(int equitySize, int riskSize, int volumeSize, bool riskEnabled)
		{
			int size = 0;
			if (equitySize > 0) size = equitySize;
			if (riskEnabled && riskSize > 0) size = size == 0 ? riskSize : Math.Min(size, riskSize);
			if (volumeSize > 0) size = size == 0 ? volumeSize : Math.Min(size, volumeSize);
			return size;
		}

		/// <summary>RB-27: move from the prior close: Close[ep] / Close[ep+1] - 1. NaN if the prior close is 0.</summary>
		public static double moveFromPriorClose(double epClose, double priorClose)
		{
			return priorClose != 0.0 ? epClose / priorClose - 1.0 : double.NaN;
		}

		/// <summary>RB-13: half of the position, 0 when there is no whole half (1 share).</summary>
		public static int halfExitSize(int marketPosition)
		{
			return Math.Abs(marketPosition) / 2;
		}
		// </rb-pure>
	}
}