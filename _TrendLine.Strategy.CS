using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using PowerLanguage.Function;
using PowerLanguage.TradeManager;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Linq;

namespace PowerLanguage.Strategy
{
	/// <summary>
	/// Manages entry/exit instructions based on trend lines on the chart and allows trade management through various exit instructions.
	/// 
	/// Supports the following:
	/// - Takes a set of instructions defined in JSON tied to the trend lines defined on the chart to trade against the price levels defined by the trend lines.
	/// - Allows trade management via various exit instructions - stop loss, profit taking, trailing stops, breakeven exits, overextension exits, etc.
	/// 
	/// Notes:
	/// - To make multiple entries (e.g. scaling in) you need to set it up in the strategy properties otherwise only the first entry would be taken which is the default.
	/// 
	/// Instructions:
	/// EntryLine
	/// • Instruction - "EntryLine" 
	///	• [alternate] Line start/end
	///			LineStartTime - start date/time of the line
	///			LineStartPrice - start price of the line
	///			LineEndTime - end date/time of the line
	///			LineEndPrice - end price of the line
	///	• [alternate] LineId - trend line id 
	///	• Direction - enum of long, short, default long
	///	• EquityPercent - percent of the account equity available to enter into the position, value between 0.0 and 1.0, e.g. 0.3 would mean that at most 30% of the account equity can be used for the position
	/// • [optional] Id - identifier for the instruction to reference it in other instructions	
	/// • [optional] Stategy - enum of Breakout, Fade, BreakoutOrFade - determines the strategy to use for the entry, defaults to Breakout
	///	• [optional] OrderType - enum of Market, Stop, Limit, MarketLimit, StopLimit, MarketStopLimit - whether to use a market order, stop order, limit order or stop-limit order for the entry, defaults to Market.
	///	• [optional] RequireDailyDirection - boolean, if true, require daily price move to be in the direction of the trade, e.g. need bullish day for long entry, default true.
	///	• [optional] RequireDailyClosePercentile - double value between 0.0 and 1.0, e.g. 0.25 for a long entry would require a close above the 25th percentile before entry, default is 0.0 (enter at eny time).
	///	• [optional] VolumeDataFeed - integer for the data feed to use to compute the volume, default is 1
	///	• [optional] VolumeLength - length of the volume moving average, default is 20	
	///	• [optional] Criteria - enum of Close, LowHigh - count the criteria met only if the bar closes over the trend line vs price just moving over the trend line, defaults to Close.
	///	• [optional] ClosePercentile - (only used when Criteria == Close) double value between 0.0 and 1.0, e.g. 0.05 would mean that for a long trade the close price must be within 5% of the high of the bar
	///	                               while for short trades it would mean the close price must be within 5% of the low of the bar - default value is 0.5 (50%) meaning for long trades the close price must be
	///	                               in the top half of the bar and for short trades the close price must be in the bottom half of the bar
	///	• [optional] VolumePercentile - double value between 0.0 and 1.0, only enter when a bar's volume is above the specified percentile among the bars on the chart, e.g. 0.75 would mean that the bar's volume must be in the top 25% of the bars' volume
	///	• [optional] TimeFilters - Set of start time/end time/entry count filters on which the entry should be checked, e.g. 9:30 AM start to 10:00 AM end would look for a single entry (when EntryCount is 1 the default value) the first half hour of the regular stock trading day
	///	• [optional] ValidUntil - date/time until which the entry should hold, defaults to DateTime.Max (if this field is specified with the EndDate/EndTime fields the entry would become disabled which ever date/time comes first)
	///	• [optional] AddToPosition - if the trend line is crossed and we are already in a position add to the position
	///	• [optional] StopLossExitId - Creates a risk based entry in conjunction with the given exit stop loss Id (blank to disable risk based entry), e.g. when EquityPercent is 0.01 (1%) the position size would risk 1%
	///	                              of the account equity based on the entry price and the stop-loss price.
	///	• [optional] AbsoluteSize - Overrides size computations (MaxRiskBasedEquityPercent, MaxVolumeBasedPercent, EquityPercent) to enter with the absolute size, only enabled when value is > 0.	                              
	///	• [optional] MaxRiskBasedEquityPercent - When a risk based entry is used (see StopLossExitId) the maximum percent of the account equity to use for the position as risk based position entries can become really big,
	///	                                         the output value is clipped by the EquityPercent and MaxVolumeBasedPercent output values.
	///	• [optional] MaxVolumeBasedPercent - percent of the average volume (see VolumeDataFeed/VolumeLength) to use as the maximum position size to ensure liquidity on exit, default 0.2 (20%), set to 0.0 to disable.
	/// • [optional] UseRoundLots - use round lot orders (multiples of 100) to facilitate better market fills for larger accounts, default false
	/// • [optional/alternate] LimitOrderOffset - when using a stop-limit order use the given price offset for the limit price - NOTE: Value is used as-is so for SHORT positions specify a negative value if the limit entry should be BELOW the stop price specified by the line.
	/// • [optional/alternate] LimitOrderLineId - when using a stop-limit order use the given line as the limit price
	/// • [optional] TraceLevel - trace level for instruction, default is None 
	/// 
	/// ExitLine
	/// • Instruction - "ExitLine" 
	///	• [alternate] Line start/end
	///			LineStartTime - start date/time of the line
	///			LineStartPrice - start price of the line
	///			LineEndTime - end date/time of the line
	///			LineEndPrice - end price of the line
	///	• [alternate] LineId - trend line id on the chart 
	/// • [optional] Id - identifier for the instruction to reference it in other instructions	
	///	• [optional] TimeFilters - Set of start time/end time/entry count filters on which the exit should be checked, e.g. 9:30 AM start to 10:00 AM end would look for a single entry (when EntryCount is 1 the default value) the first half hour of the regular stock trading day
	/// • [optional] ExitPercent - percent of current position to close or the position established by the EntryId entry, default 1.0 (100%)
	///	• [optional] OrderType - enum Limit, MarketLimit, Stop, StopLimit, MarketStopLimit - whether to use a stop order or a stop-limit order for the exit, defaults to Stop
	///	• [optional] Criteria - enum of Close, LowHigh - count the criteria met only if the bar closes over the trend line vs price just moving over the trend line, defaults to Close.
	///	• [optional] ValidUntil - date/time until which the exit should hold, defaults to DateTime.Max
	///	• [optional] EntryId - associate the exit with a specific entry instruction, when specified ExitPercent applies to the position established by the entry instruction
	/// • [optional] TraceLevel - trace level for instruction, default is None 
	/// 
	/// ExitMovingAverage
	/// • Instruction - "ExitMovingAverage" 
	/// • Length - length of the moving average.
	/// • [optional] Id - identifier for the instruction to reference it in other instructions	
	///	• [optional] TimeFilters - Set of start time/end time/entry count filters on which the exit should be checked, e.g. 9:30 AM start to 10:00 AM end would look for a single entry (when EntryCount is 1 the default value) the first half hour of the regular stock trading day
	/// • [optional] MovingAverageType - enum Simple, Exponential, SuperSmoother, default is Simple
	/// • [optional] DataFeed - integer for the data feed to use to compute the moving average, default is 1 
	/// • [optional] Criteria - enum of Close, LowHigh - count the criteria met only if the bar closes over the trend line vs price just moving over the trend line, defaults to Close.
	/// • [optional] ExitPercent - percent of current position to close or the position established by the EntryId entry, default 1.0 (100%)
	///	• [optional] EntryId - associate the exit with a specific entry instruction, when specified ExitPercent applies to the position established by the entry instruction
	/// • [optional] OrderType - enum Stop, StopLimit - whether to use a stop order or a stop-limit order for the exit, defaults to Stop (TBD this could cause slippage)
	/// • [optional] ValidUntil - date/time until which the exit should hold, defaults to DateTime.Max
	/// • [optional] TraceLevel - trace level for instruction, default is None 
	/// 
	/// ExitBreakeven
	/// • Instruction - "ExitBreakeven", always exits the whole position.
	/// • [optional] Id - identifier for the instruction to reference it in other instructions	
	/// • [alternate] ProfitPercent - profit percentage of the entry price (times BigPointValue) to arm the breakeven stop
	/// • [alternate] ProfitAmount - profit in dollars per contract to arm the breakeven stop (qty × ProfitAmount; not price points)
	///	• [optional] TimeFilters - Set of start time/end time/entry count filters on which the exit should be checked, e.g. 9:30 AM start to 10:00 AM end would look for a single entry (when EntryCount is 1 the default value) the first half hour of the regular stock trading day
	/// • [optional] TraceLevel - trace level for instruction, default is None 
	///
	/// ExitOverextension
	/// • Instruction - "ExitOverextension"
	/// • Length - length of the moving average
	/// • Percent - percent above/below the moving average to consider the price overextended, e.g. 0.05 for 5% above the moving average
	/// • DisableDays - number of days to disable the exit after the entry, e.g. 1 would disable the exit for the first day after the entry since on breakouts your entry could occur when the price is already overextended, default is 0 (no days disabled) 
	/// • [optional] UseFill - enum First, Last - if there are multiple entry fills which entry fill needs to be used to count days, default is Last 
	/// • [optional] Id - identifier for the instruction to reference it in other instructions	
	///	• [optional] TimeFilters - Set of start time/end time/entry count filters on which the exit should be checked, e.g. 9:30 AM start to 10:00 AM end would look for a single entry (when EntryCount is 1 the default value) the first half hour of the regular stock trading day
	/// • [optional] MovingAverageType - enum Simple, Exponential, SuperSmoother, default is Simple
	/// • [optional] DataFeed - integer for the data feed to use to compute the moving average and ATR, default is 1 
	/// • [optional] Criteria - enum of Close, LowHigh - count the criteria met only if the bar closes over the trend line vs price just moving over the trend line, defaults to Close.
	/// • [optional] ExitPercent - percent of current position to close or the position established by the EntryId entry, default 1.0 (100%)
	///	• [optional] EntryId - associate the exit with a specific entry instruction, when specified ExitPercent applies to the position established by the entry instruction
	/// • [optional] OrderType - enum Stop, StopLimit - whether to use a stop order or a stop-limit order for the exit, defaults to Stop(TBD this could cause slippage)
	/// • [optional] ValidUntil - date/time until which the exit should hold, defaults to DateTime.Max 
	/// • [optional] TraceLevel - trace level for instruction, default is None
	///
	/// ExitStopLoss
	/// • Instruction - "ExitStopLoss" 
	/// • [optional] Id - identifier for the instruction to reference it in other instructions	
	///	• [optional] TimeFilters - Set of start time/end time/entry count filters on which the exit should be checked, e.g. 9:30 AM start to 10:00 AM end would look for a single entry (when EntryCount is 1 the default value) the first half hour of the regular stock trading day
	///	• [alternate] LossPercent - exit the position if the price moves against you by the specified percentage.
	///	• [alternate] LossPrice - exit the position if the price moves against you by a specified amount. 
	///	• [alternate] Price - exit the position at the specific price value.
	/// • [optional] ExitPercent - percent of current position to close or the position established by the EntryId entry, default 1.0 (100%)
	///	• [optional] EntryId - associate the exit with a specific entry instruction, when specified ExitPercent applies to the position established by the entry instruction
	///	• [optional] OrderType - enum Stop, StopLimit - whether to use a stop order or a stop-limit order for the exit, defaults to Stop (TBD this could cause slippage)
	/// • [optional] TraceLevel - trace level for instruction, default is None 
	/// 
	/// ExitProfit
	/// • Instruction - "ExitProfit" 
	/// • [optional] Id - identifier for the instruction to reference it in other instructions	
	///	• [optional] TimeFilters - Set of start time/end time/entry count filters on which the exit should be checked, e.g. 9:30 AM start to 10:00 AM end would look for a single entry (when EntryCount is 1 the default value) the first half hour of the regular stock trading day
	///	• [alternate] ProfitPercent - exit the position one the price moved in your favor by this percentage
	///	• [alternate] ProfitPrice - exit the position one the price moved in your favor by this amount
	///	• [alternate] Price - exit the position at the specific price value.
	/// • [optional] ExitPercent - percent of current position to close or the position established by the EntryId entry, default 1.0 (100%)
	///	• [optional] EntryId - associate the exit with a specific entry instruction, when specified ExitPercent applies to the position established by the entry instruction
	///	• [optional] OrderType - enum Stop, StopLimit - whether to use a stop order or a stop-limit order for the exit, defaults to Stop (TBD this could cause slippage)
	/// • [optional] TraceLevel - trace level for instruction, default is None 
	/// 
	/// ExitDays
	/// • Instruction - "ExitDays" 
	/// • Count - number of days after which the position should be closed
	/// • [optional] Id - identifier for the instruction to reference it in other instructions	
	///	• [optional] TimeFilters - Set of start time/end time/entry count filters on which the exit should be checked, e.g. 9:30 AM start to 10:00 AM end would look for a single entry (when EntryCount is 1 the default value) the first half hour of the regular stock trading day
	/// • [optional] UseFill - enum First, Last - if there are multiple entry fills which entry fill needs to be used to count days, default is Last 
	/// • [optional] ExitPercent - percent of current position to close or the position established by the EntryId entry, default 1.0 (100%)
	///	• [optional] EntryId - associate the exit with a specific entry instruction, when specified ExitPercent applies to the position established by the entry instruction
	///	• [optional] OrderType - enum Stop, StopLimit - whether to use a stop order or a stop-limit order for the exit, defaults to Stop (TBD this could cause slippage)
	/// • [optional] DayCountStrategy - enum CalendarDays, TradingDays - whether to count calendar days or trading days, defaults to TradingDays
	/// • [optional] UseFill - enum First, Last - which entry fill is used to determine the days for DisableDays, default Last 
	/// • [optional] TraceLevel - trace level for instruction, default is None 
	/// 
	/// ExitLowHigh
	/// • Instruction - "ExitLowHigh"
	/// • Length - number of days to look back to find the low/high price, -1 would use entry bar low, 0 would use current day low/high, > 0 would use the number of days specified
	/// • [optional] Id - identifier for the instruction to reference it in other instructions	
	///	• [optional] TimeFilters - Set of start time/end time/entry count filters on which the exit should be checked, e.g. 9:30 AM start to 10:00 AM end would look for a single entry (when EntryCount is 1 the default value) the first half hour of the regular stock trading day
	///	• [optional] BufferPrice - buffer price to add/subtract from entry bar extreme
	///	• [optional] OrderType - enum Stop, StopLimit - whether to use a stop order or a stop-limit order for the exit, defaults to Stop (TBD this could cause slippage)
	/// • [optional] ExitPercent - percent of current position to close or the position established by the EntryId entry, default 1.0 (100%)
	///	• [optional] EntryId - associate the exit with a specific entry instruction, when specified ExitPercent applies to the position established by the entry instruction
	/// • [optional] TraceLevel - trace level for instruction, default is None 
	/// 
	/// ExitTrailingStop
	/// • Instruction - "ExitTrailingStop"
	/// • TrailingType - enum of FixedAmount, Percentage, ATR - determines the type of trailing stop to use, default FixedAmount
	/// • [optional] Id - identifier for the instruction to reference it in other instructions	
	///	• [optional] TimeFilters - Set of start time/end time/entry count filters on which the exit should be checked, e.g. 9:30 AM start to 10:00 AM end would look for a single entry (when EntryCount is 1 the default value) the first half hour of the regular stock trading day
	/// • [alternate] ActivationProfitPercent - profit percentage to activate the trailing stop
	/// • [alternate] ActivationProfitPrice - profit price to activate the trailing stop 
	/// • [optional] Criteria - enum of Close, LowHigh - activate trailing stop based on bar close or bar low/high, defaults to Close.
	/// • [alternate on TrailingType] TrailingValue - for FixedAmount type this is a dollar amount and for Percentage this is a percent value, e.g. 0.15 for 15%
	/// • [alternate on TrailingType] AtrLength - for ATR type this is the length of the ATR to use with TrailingType is set to ATR
	/// • [optional] ExitPercent - percent of current position to close or the position established by the EntryId entry, default 1.0 (100%)
	///	• [optional] EntryId - associate the exit with a specific entry instruction, when specified ExitPercent applies to the position established by the entry instruction
	/// • [optional] TraceLevel - trace level for instruction, default is None
	/// 
	/// Example Instructions:
	///		Enter long on a breakout of trend line with id 1 using at most 30% of account equity with a position size computed on the lesser of 1% account equity at risk based off
	///		stop-loss exit with id SL1 and 20% of the average volume computed off data feed 2. Only enter on a bar with volume in the 80%+ percentiles that closes in the top 70%+
	///		percentiles, only a single entry can be taken between 9:30AM and 4:00PM:
	///   {
	///			"Instruction":"EntryLine",
	///			"Id":"EL1",
	///			"LineId":1,
	///			"Direction":"Long",
	///			"Strategy":"Breakout",
	///			"EquityPercent":0.3,
	///			"MaxRiskBasedEquityPercent":0.01,
	///			"MaxVolumeBasedPercent":0.2,
	///			"VolumeDataFeed":2,
	///			"Criteria": "Close",
	///			"ClosePercentile":0.7,
	///			"VolumePercentile":0.8,
	///			"AddToPosition": "false",
	///			"StopLossExitId":"SL1",
	///			"TimeFilters":[{"StartTime":"09:30:00","EndTime":"16:00:00","EntryCount":1}]
	///		}
	///
	///		Exit on trend line with id 4, only exit the position established by entry line with id EL1:
	///		{
	///			"Instruction":"ExitLine",
	///			"Id":"SL1",
	///			"LineId":4,
	///			"EntryId":"EL1"
	///		}
	///
	///		Exit on length 20 exponential moving average computed form the 2nd data feed:
	///		{
	///			"Instruction":"ExitMovingAverage",
	///			"Id":"MASL",
	///			"DataFeed":2,
	///			"MovingAverageType":"Exponential",
	///			"Length":20,
	///			"Criteria":"Close"
	///		}
	///		
	///		Insert a breakeven stop exit once the position is up 5%:
	///		{
	///			"Instruction":"ExitBreakeven",
	///			"Id":"BE",
	///			"ProfitPercent":0.05
	///		}
	///		
	///		Insert a trailing stop exit by 3% once the position is up 10%:
	///		{
	///			"Instruction":"ExitTrailingStop",
	///			"Id":"ETS",
	///			"TrailingType":"Percentage",
	///			"ActivationProfitPercent":0.1,
	///			"TrailingValue":0.03
	///		}
	///		
	///		Exit the full position if the price becomes overextended by 10% above the 10 exponential moving average computed from the 2nd data feed,
	///		disable this exit for the first 5 trading days after entry since a breakout entry could occur when the price is already overextended (allowing
	///		price normalization after breakout entries):
	///		{
	///			"Instruction":"ExitOverextension",
	///			"Id":"OEPT",
	///			"ExitPercent":1.0,
	///			"DisableDays":5,
	///			"DayCountStrategy":"TradingDays",
	///			"DataFeed":2,
	///			"MovingAverageType":"Exponential",
	///			"Length":10,
	///			"Percent":0.1
	///		}
	///		
	/// </summary>
	public class _TrendLine : _CustomSignal
	{
		//constants
		/// <summary>
		/// Maximum number of long, short type entries/exit supported, number of moving averages supported and default volume length period.
		/// </summary>
		public const int MAX_ORDERS_BY_TYPE = 10;
		public const int MAX_MOVINGAVERAGES = 5;
		public const int MAX_ATR = 5;
		public const int MAX_VOLUME_PERCENTILE = 5;
		public const int DEFAULT_VOLUME_PERIOD = 20;
		public const string DEFAULT_COMMENT_DELIMITER = "//";

		/// <summary>
		/// Default values for entry/exit parameters used commonly for phased entry/exit.
		/// </summary>
		public const string DEFAULT_ENTRY1 = "{\"Instruction\":\"EntryLine\",\"Id\":\"EL1\",\"LineId\":1,\"Direction\":\"Long\",\"Strategy\":\"Breakout\",\"EquityPercent\":0.03,\"MaxRiskBasedEquityPercent\":0.003,\"MaxVolumeBasedPercent\":0.2,\"VolumeDataFeed\":2,\"Criteria\": \"Close\",\"ClosePercentile\":0.7,\"VolumePercentile\":0.8,\"AddToPosition\": \"Reentry\",\"StopLossExitId\":\"SL1\",\"RequireDailyDirection\":\"true\",\"RequireDailyClosePercentile\":0.25,\"TimeFilters\":[{\"StartTime\": \"09:30:00\",\"EndTime\": \"16:00:00\",\"Count\":2}]}";
		public const string DEFAULT_ENTRY2 = "{\"Instruction\":\"EntryLine\",\"Id\":\"EL2\",\"LineId\":2,\"Direction\":\"Long\",\"Strategy\":\"Breakout\",\"EquityPercent\":0.03,\"MaxRiskBasedEquityPercent\":0.006,\"MaxVolumeBasedPercent\":0.2,\"VolumeDataFeed\":2,\"Criteria\": \"Close\",\"ClosePercentile\":0.7,\"VolumePercentile\":0.8,\"AddToPosition\": \"Reentry\",\"StopLossExitId\":\"SL2\",\"RequireDailyDirection\":\"true\",\"RequireDailyClosePercentile\":0.25,\"TimeFilters\":[{\"StartTime\": \"09:30:00\",\"EndTime\": \"16:00:00\",\"Count\":2}]}";
		public const string DEFAULT_ENTRY3 = "{\"Instruction\":\"EntryLine\",\"Id\":\"EL3\",\"LineId\":3,\"Direction\":\"Long\",\"Strategy\":\"Breakout\",\"EquityPercent\":0.03,\"MaxRiskBasedEquityPercent\":0.009,\"MaxVolumeBasedPercent\":0.2,\"VolumeDataFeed\":2,\"Criteria\": \"Close\",\"ClosePercentile\":0.7,\"VolumePercentile\":0.8,\"AddToPosition\": \"Reentry\",\"StopLossExitId\":\"SL3\",\"RequireDailyDirection\":\"true\",\"RequireDailyClosePercentile\":0.25,\"TimeFilters\":[{\"StartTime\": \"09:30:00\",\"EndTime\": \"16:00:00\",\"Count\":2}]}";
		public const string DEFAULT_ENTRY4 = "";
		public const string DEFAULT_ENTRY5 = "";
		public const string DEFAULT_ENTRY6 = "";
		public const string DEFAULT_ENTRY7 = "";
		public const string DEFAULT_ENTRY8 = "";
		public const string DEFAULT_ENTRY9 =  "";
		public const string DEFAULT_ENTRY10 = "";
		public const string DEFAULT_ENTRY11 = "//{\"Instruction\":\"EntryLine\",\"Id\":\"EL1\",\"LineId\":1,\"Direction\":\"Long\",\"Strategy\":\"Breakout\",\"EquityPercent\":0.03,\"MaxRiskBasedEquityPercent\":0.005,\"MaxVolumeBasedPercent\":0.2,\"VolumeDataFeed\":2,\"Criteria\": \"Close\",\"ClosePercentile\":0.7,\"VolumePercentile\":0.8,\"AddToPosition\": \"Reentry\",\"StopLossExitId\":\"SL1\",\"RequireDailyDirection\":\"true\",\"RequireDailyClosePercentile\":0.25,\"TimeFilters\":[{\"StartTime\": \"09:30:00\",\"EndTime\": \"16:00:00\",\"Count\":2}]}";
		public const string DEFAULT_ENTRY12 = "//{\"Instruction\":\"EntryLine\",\"Id\":\"EL2\",\"LineId\":2,\"Direction\":\"Long\",\"Strategy\":\"Breakout\",\"EquityPercent\":0.03,\"MaxRiskBasedEquityPercent\":0.005,\"MaxVolumeBasedPercent\":0.2,\"VolumeDataFeed\":2,\"Criteria\": \"Close\",\"ClosePercentile\":0.7,\"VolumePercentile\":0.8,\"AddToPosition\": \"Reentry\",\"StopLossExitId\":\"SL2\",\"RequireDailyDirection\":\"true\",\"RequireDailyClosePercentile\":0.25,\"TimeFilters\":[{\"StartTime\": \"09:30:00\",\"EndTime\": \"16:00:00\",\"Count\":2}]}";
		public const string DEFAULT_ENTRY13 = "//{\"Instruction\":\"EntryLine\",\"Id\":\"EL3\",\"LineId\":3,\"Direction\":\"Long\",\"Strategy\":\"Breakout\",\"EquityPercent\":0.03,\"MaxRiskBasedEquityPercent\":0.005,\"MaxVolumeBasedPercent\":0.2,\"VolumeDataFeed\":2,\"Criteria\": \"Close\",\"ClosePercentile\":0.7,\"VolumePercentile\":0.8,\"AddToPosition\": \"Reentry\",\"StopLossExitId\":\"SL3\",\"RequireDailyDirection\":\"true\",\"RequireDailyClosePercentile\":0.25,\"TimeFilters\":[{\"StartTime\": \"09:30:00\",\"EndTime\": \"16:00:00\",\"Count\":2}]}";
		public const string DEFAULT_ENTRY14 = "";
		public const string DEFAULT_ENTRY15 = "";
		public const string DEFAULT_ENTRY16 = "";
		public const string DEFAULT_ENTRY17 = "";
		public const string DEFAULT_ENTRY18 = "";
		public const string DEFAULT_ENTRY19 = "";
		public const string DEFAULT_ENTRY20 = "";
		public const string DEFAULT_EXIT1 = "//{\"Instruction\":\"ExitLowHigh\",\"Id\":\"SL1\",\"Length\":0,\"EntryId\":\"EL1\"}";	//using day low/high as default stop loss exit
		public const string DEFAULT_EXIT2 = "//{\"Instruction\":\"ExitLowHigh\",\"Id\":\"SL2\",\"Length\":0,\"EntryId\":\"EL2\"}";
		public const string DEFAULT_EXIT3 = "//{\"Instruction\":\"ExitLowHigh\",\"Id\":\"SL3\",\"Length\":0,\"EntryId\":\"EL3\"}";
		public const string DEFAULT_EXIT4 = "{\"Instruction\":\"ExitLine\",\"Id\":\"SL1\",\"LineId\":4,\"EntryId\":\"EL1\"}";
		public const string DEFAULT_EXIT5 = "{\"Instruction\":\"ExitLine\",\"Id\":\"SL2\",\"LineId\":4,\"EntryId\":\"EL2\"}";
		public const string DEFAULT_EXIT6 = "{\"Instruction\":\"ExitLine\",\"Id\":\"SL3\",\"LineId\":4,\"EntryId\":\"EL3\"}";
		public const string DEFAULT_EXIT7 = "//{\"Instruction\":\"ExitLine\",\"Id\":\"PT1\",\"LineId\":5,\"ExitPercent\":0.5,\"OrderType\":\"Limit\"}";	//profit target exits
		public const string DEFAULT_EXIT8 = "//{\"Instruction\":\"ExitLine\",\"Id\":\"PT2\",\"LineId\":6,\"ExitPercent\":0.25,\"OrderType\":\"Limit\"}";
		public const string DEFAULT_EXIT9 = "//{\"Instruction\":\"ExitLine\",\"Id\":\"PT3\",\"LineId\":7,\"OrderType\":\"Limit\"}";
		public const string DEFAULT_EXIT10 = "//{\"Instruction\":\"ExitLine\",\"Id\":\"SL\",\"LineId\":4,\"OrderType\":\"Stop\"}";	//general trade management instructions
		public const string DEFAULT_EXIT11 = "//{\"Instruction\":\"ExitMovingAverage\",\"Id\":\"MASL\",\"DataFeed\":2,\"MovingAverageType\":\"Exponential\",\"Length\":20,\"Criteria\":\"Close\"}";
		public const string DEFAULT_EXIT12 = "//{\"Instruction\":\"ExitOverextension\",\"Id\":\"OEPT\",\"ActivationDateTime\":\"MM/DD/YYYY\",\"DataFeed\":2,\"MovingAverageType\":\"Exponential\",\"Length\":10,\"Percent\":0.20,\"HardPercent\":0.75,\"HardExitPercent\":1.0}";  //overextension geared toward SmallCap stocks that can move a lot
		public const string DEFAULT_EXIT13 = "//{\"Instruction\":\"ExitDateTime\",\"Id\":\"EDT\", \"DateTime\":\"MM/DD/YYYY\",\"ExitPercent\":0.5}";
		public const string DEFAULT_EXIT14 = "//{\"Instruction\":\"ExitBreakEven\",\"Id\":\"EBE\", \"ProfitPercent\":0.15}";
		public const string DEFAULT_EXIT15 = "";
		public const string DEFAULT_EXIT16 = "";
		public const string DEFAULT_EXIT17 = "";
		public const string DEFAULT_EXIT18 = "";
		public const string DEFAULT_EXIT19 = "";
		public const string DEFAULT_EXIT20 = "";
		public const string DEFAULT_OTHER = "";


		//types
		public class TimeFilter
		{
			public DateTime StartTime;
			public DateTime EndTime;
			public int Count; //how many times can the entry/exit occur during the time filter
		};

		public enum EEntryDirection
		{
			Long,
			Short,
		};

		public enum EEntryStrategy
		{
			Breakout,
			Fade,
			BreakoutOrFade
		};

		public enum EOrderType
		{
			Market,
			Stop,
			Limit,
			MarketLimit,			//use for after hours trading to latch onto bid/ask using a limit order
			StopLimit,
			MarketStopLimit,	//use for after hours trading to activate at a stop price with a limit price that latches onto the bid/ask 
		};

		/// <summary>
		/// Entry add to position specification to determine how entries will be handled if allowed by the time filter.
		/// </summary>
		public enum EAddToPosition {
			NoAdd,		//don't add to the position if already in a position
			Add,			//add if the time filter still allows another entry
			Reentry,	//add to position on the first entry on the second entry only enter when the position is flat
		};

		/// <summary>
		/// Determines when the entry/exit should execute based on the price crossing the trendline.
		/// </summary>
		public enum EEntryExitCriteria
		{
			Close,
			LowHigh
		};

		public enum EMovingAverageType
		{
			Simple,
			Exponential,
			SuperSmoother,
		};

		internal abstract class Instruction
		{
			public _TrendLine m_studyControl;

			public string Name { get; private set; }
			public string Code { get; private set; }  //snippet of code that created the instruction (mainly for debugging purposes)
			public string Id { get; private set; }
			public ETraceLevel TraceLevel { get; private set; }
			public int Index { get; }
			public string Symbol { get { return m_studyControl.Bars.Info.Name; } }
			public string InstructionTypeName { get { return this.GetType().Name; } }
			public abstract string OrderName { get; }
			public List<TimeFilter> TimeFilters { get; set; }
			/// <summary>#176: a missing or removed trendline makes this instruction inert (no entry/exit); other instructions still run.</summary>
			public bool Inert { get { return m_inert; } }
			private bool m_inert;

			public Instruction(_TrendLine control)
			{
				m_studyControl = control;
				Name = string.Empty;
				Index = m_studyControl.Instructions.Count + 1;
				Id = Index.ToString();
				TimeFilters = new List<TimeFilter>();
				Code = string.Empty;
				TraceLevel = ETraceLevel.None;
				m_inert = false;
			}

			public virtual bool Parse(JProperty property)
			{
				string name = property.Name.ToLower();
				if (name == "instruction") { Name = property.Value.ToString().ToLower(); return true; }
				if (name == "id") { Id = property.Value.ToString().ToLower(); return true; }
				if (name == "tracelevel") { TraceLevel = property.Value.ToObject<ETraceLevel>(); return true; }

				if (name == "timefilters")
				{
					TimeFilters = JsonConvert.DeserializeObject<List<TimeFilter>>(property.Value.ToString(), new JsonSerializerSettings { MissingMemberHandling = MissingMemberHandling.Error });
					for (int i = 0; i < TimeFilters.Count; i++)
						if (TimeFilters[i].Count == 0) TimeFilters[i].Count = 1; //default to 1 entry if not specified
					return true;
				}

				return false;
			}

			public virtual void Parse(JToken token)
			{
				Code = token.ToString();
				foreach (var child in token.Children())
				{
					if (child.Type != JTokenType.Property) continue;
					//this exception is added to perform strict parsing of the input JSON since classes to catch typo's that would not
					//be caught due to parameter defaults provided, e.g. an entry has parameter EquityPercent that defaults to 1.0, if the
					//user has a typo on the entry property EqutyPercent set to 0.05 without strict validation the entry would enter at 1.0 (100%)
					//and not the intended 0.05 (5%)
					if (!Parse((JProperty)child)) throw new ArgumentException($"Failed to process property - {child.Path}");
				}
			}

			public virtual Tuple<bool, string> IsValid()
			{
				if (Name == string.Empty) throw new ArgumentException($"{InstructionTypeName} - Instrument name not specified");

				for (int i = 0; i < TimeFilters.Count; i++)
				{
					if (TimeFilters[i].StartTime == TimeFilters[i].EndTime)
						return Tuple.Create(false, $"{InstructionTypeName} - TimeFilter[{i}] StartTime and EndTime can not be the same");
					if (TimeFilters[i].StartTime > TimeFilters[i].EndTime)
						return Tuple.Create(false, $"{InstructionTypeName} - TimeFilter[{i}] StartTime must be before EndTime");
					if (TimeFilters[i].Count < 1)
						return Tuple.Create(false, $"{InstructionTypeName} - TimeFilter[{i}] Count must be greater than 0");
				}

				for (int i = 0; i < TimeFilters.Count; i++)
				{
					for (int j = i + 1; j < TimeFilters.Count; j++)
					{
						if (TimeFilters[i].StartTime < TimeFilters[j].EndTime && TimeFilters[j].StartTime < TimeFilters[i].EndTime)
							return Tuple.Create(false, $"{InstructionTypeName} - TimeFilter[{i}] and TimeFilter[{j}] overlap");
					}
				}

				return Tuple.Create(true, string.Empty);
			}

			public abstract bool Active { get; }
			public virtual void StartCalc()
			{
				m_inert = false;
				if (Id == string.Empty) Id = "Instruction" + Index.ToString();
			}
			public virtual void StopCalc() { }
			public virtual void CalcBar() { }

			protected ITrendLineObject getTrendLine(int id)
			{
				try
				{
					if (m_studyControl == null || m_studyControl.DrwTrendLine == null) return null;
					var drawn = m_studyControl.DrwTrendLine.GetTrendLineObjects(EDrawingSource.AnyTechOrManual);
					if (drawn == null) return null;
					foreach (ITrendLineObject line in drawn)
						if (line != null && line.ID == id) return line;
				}
				catch (Exception) { }
				return null;
			}

			/// <summary>#176: rate-limited Warning when a chart trendline is missing or was removed. Named so logs show the instruction and LineId.
			/// Marks the instruction inert so validateInstructions does not abort the study. The Warning is deferred until a stamped bar exists.</summary>
			protected void warnMissingTrendLine(int lineId)
			{
				m_inert = true;
				if (!m_studyControl.warnMbbOnce("missingTrendLine:" + InstructionTypeName + ":" + (Id ?? "") + ":" + lineId))
					return;
				// Always go through the study (not Instruction.trace, whose TraceLevel defaults to None) and defer if StartCalc has no stamp.
				m_studyControl.noteInstructionTrace(ETraceLevel.Warning, InstructionTypeName + ", " + missingTrendLineWarning(InstructionTypeName, Id, lineId));
			}

			/// <summary>#176: read the line price; on a null or removed trendline, warn once and return false instead of throwing NullReferenceException.</summary>
			protected bool tryLinePrice(ITrendLineObject line, int lineId, out double price)
			{
				price = 0.0;
				if (line == null)
				{
					warnMissingTrendLine(lineId);
					return false;
				}
				try
				{
					price = line.PriceValue(m_studyControl.Bars.Time[0]);
					return true;
				}
				catch (Exception)
				{
					warnMissingTrendLine(lineId);
					return false;
				}
			}

			// <rb-pure> #176 missing trendline
			/// <summary>#176: Warning text when a chart trendline is missing or was removed.</summary>
			public static string missingTrendLineWarning(string instructionType, string id, int lineId)
			{
				return "trendline missing - " + instructionType + " id(" + (id ?? "") + ") lineId(" + lineId + ")";
			}

			/// <summary>#176: a missing LineId does not fail StartCalc validation; that instruction is inert and the others still run.</summary>
			public static bool validationContinues(bool inert)
			{
				return inert;
			}
			// </rb-pure>

			/// <summary>
			/// Determine the current open position size.
			/// Note: Market position is negative for short positions so we need to use the absolute value.
			/// </summary>
			protected int currentOpenPositionSize()
			{
				return Math.Abs(m_studyControl.StrategyInfo.MarketPosition);
			}

			/// <summary>
			/// Determine the current open cost basis of the position.
			/// </summary>
			protected double currentOpenCostBasis()
			{
				if (m_studyControl.StrategyInfo.MarketPosition == 0) return 0.0;
				double costBasis = 0.0;
				foreach (ITrade trade in m_studyControl.Positions[0].OpenTrades)
					costBasis += trade.EntryOrder.Price * trade.EntryOrder.Contracts;
				return costBasis;
			}

			/// <summary>
			/// Determine the current total position size based on both the open and closed trades of the position.
			/// Note: Market position is negative for short positions so we need to use the absolute value.
			/// </summary>
			protected int currentTotalPositionSize()
			{
				if (m_studyControl.StrategyInfo.MarketPosition == 0) return 0;
				int size = 0;
				foreach (ITrade trade in m_studyControl.Positions[0].ClosedTrades)
					size += trade.ExitOrder.Contracts;
				foreach (ITrade trade in m_studyControl.Positions[0].OpenTrades)
					size += trade.EntryOrder.Contracts;
				return Math.Abs(size);
			}

			/// <summary>
			/// Determines the cost basis of the current position.
			/// </summary>
			protected double currentPositionCostBasis()
			{
				if (m_studyControl.StrategyInfo.MarketPosition == 0) return 0.0;
				double costBasis = 0.0;
				foreach (ITrade trade in m_studyControl.Positions[0].ClosedTrades)
					costBasis += trade.EntryOrder.Price * trade.EntryOrder.Contracts;
				foreach (ITrade trade in m_studyControl.Positions[0].OpenTrades)
					costBasis += trade.EntryOrder.Price * trade.EntryOrder.Contracts;
				return costBasis;
			}

			/// <summary>
			/// Determine the average entry price of the current position.
			/// </summary>
			protected double currentPositionAverageEntryPrice()
			{
				return m_studyControl.StrategyInfo.AvgEntryPrice;
			}

			protected double currentPositionPL()
			{
				if (m_studyControl.StrategyInfo.MarketPosition == 0) return 0.0;
				return m_studyControl.Positions[0].Profit;
			}

			protected double currentPositionPLPercent()
			{
				if (m_studyControl.StrategyInfo.MarketPosition == 0) return 0.0;
				double costBasis = currentPositionCostBasis();
				double pl = currentPositionPL();
				if (costBasis == 0.0) trace(ETraceLevel.Warning, $"currentPositionPLPercent: Cost basis is 0, returning 0% profit/loss");
				return costBasis != 0 ? pl / costBasis : 0;
			}

			/// <summary>
			/// Scans back from the current bar the given number of days back and returns the lowest low found.
			/// E.g. 1 day back would be the previous trading day, if days back is set to 0 it will return the current day low.
			/// </summary>
			protected Tuple<DateTime, double> recentLow(int daysBack, DateTime? earliestDateTime = null)
			{
				if (daysBack == 0) return new Tuple<DateTime, double>(m_studyControl.IntradayLowTime, m_studyControl.IntradayLow);
				double low = m_studyControl.IntradayLow;
				DateTime lowBarTime = m_studyControl.IntradayLowTime;
				DateTime lowDate = m_studyControl.IntradayLowTime;
				int daysProcessed = 0;
				DateTime startDate = m_studyControl.Bars.Time[0].Date;
				DateTime lastDate = startDate;

				for (int i = 0; i < m_studyControl.Bars.CurrentBar; i++)
				{
					if (m_studyControl.Bars.Time[i].Date != lastDate)
					{
						daysProcessed++;
						lastDate = m_studyControl.Bars.Time[i].Date;
					}

					if (daysProcessed > daysBack || earliestDateTime?.CompareTo(m_studyControl.Bars.Time[i]) > 0)
						break;

					if (m_studyControl.Bars.Time[i].Date != startDate && low > m_studyControl.Bars.Low[i])
					{
						low = m_studyControl.Bars.Low[i];
						lowBarTime = m_studyControl.Bars.Time[i];
					}

					if (i == m_studyControl.ExecInfo.MaxBarsBack - 1)
					{
						if (m_studyControl.warnMbbOnce("recentLow"))
							trace(ETraceLevel.Warning, $"recentLow: Reached MaxBarsBack looking {daysBack} days back at index {i} with low {low} that might be incorrect.");
						break;
					}
				}

				return new Tuple<DateTime, double>(lowBarTime, low);
			}

			/// <summary>
			/// Scans back from the current bar the given number of days back and returns the highest high found.
			/// E.g. 1 day back would be the previous trading day, if days back is set to 0 it will return the current day high.
			/// </summary>
			protected Tuple<DateTime, double> recentHigh(int daysBack, DateTime? earliestDateTime = null)
			{
				if (daysBack == 0) return new Tuple<DateTime, double>(m_studyControl.IntradayHighTime, m_studyControl.IntradayHigh);
				double high = m_studyControl.IntradayHigh;
				DateTime highBarTime = m_studyControl.IntradayHighTime;
				int daysProcessed = 0;
				DateTime startDate = m_studyControl.Bars.Time[0].Date;
				DateTime lastDate = startDate;

				for (int i = 0; i < m_studyControl.Bars.CurrentBar; i++)
				{
					if (m_studyControl.Bars.Time[i].Date != lastDate)
					{
						daysProcessed++;
						lastDate = m_studyControl.Bars.Time[i].Date;
					}

					if (daysProcessed > daysBack || earliestDateTime?.CompareTo(m_studyControl.Bars.Time[i]) > 0)
						break;

					if (m_studyControl.Bars.Time[i].Date != startDate && high < m_studyControl.Bars.High[i])
					{
						high = m_studyControl.Bars.High[i];
						highBarTime = m_studyControl.Bars.Time[i];
					}

					if (i == m_studyControl.ExecInfo.MaxBarsBack - 1)
					{
						if (m_studyControl.warnMbbOnce("recentHigh"))
							trace(ETraceLevel.Warning, $"recentHigh: Reached MaxBarsBack looking {daysBack} days back at index {i} with high {high} that might be incorrect.");
						break;
					}
				}

				return new Tuple<DateTime, double>(highBarTime, high);
			}

			protected void trace(_CustomSignal.ETraceLevel traceLevel, string message)
			{
				//_TrendLine class sets the _CustomSignal TraceLevel to Verbose to log everything but this method filters based on the instruction TraceLevel parameter
				if (TraceLevel >= traceLevel) m_studyControl.trace(traceLevel, $"{InstructionTypeName}, {message}");
			}

			protected abstract void sendOrder(double price = 0.0);
			protected abstract void cancelOrder();
		}

		internal abstract class Entry : Instruction
		{
			public override string OrderName { get { return m_orderName; } }
			public EEntryDirection Direction { get; set; }
			public EEntryStrategy Strategy { get; set; }
			public EOrderType OrderType { get; set; }
			public EEntryExitCriteria Criteria { get; set; }
			public double EquityPercent { get; set; }
			public int VolumeDataFeed { get; set; }
			public int VolumeLength { get; set; }
			public int AbsoluteSize { get; set; }
			public double MaxVolumeBasedPercent { get; set; }
			public double ClosePercentile { get; set; }
			public double VolumePercentile { get; set; }

			public EAddToPosition AddToPosition { get; set; }
			public DateTime ValidUntil { get; set; }
			public string StopLossExitId { get; set; }
			public double MaxRiskBasedEquityPercent { get; set; }
			public bool UseRoundLots { get; set; }
			public double LimitOrderOffset { get; set; }
			public bool IsLastPositionOpen { get; protected set; }
			public int LastPositionSize { get; protected set; }

			protected IOrderMarket m_orderLeMkt;
			protected IOrderMarket m_orderSeMkt;
			protected IOrderPriced m_orderLePriced;     //use for stop and limit orders
			protected IOrderPriced m_orderSePriced;     //use for stop and limit orders
			protected IOrderStopLimit m_orderLeStpLmt;
			protected IOrderStopLimit m_orderSeStpLmt;
			protected EEntryDirection m_autoTradeDirection;   //direction to take when the entry direction is set to auto, subclasses need to fill this in and it should never be auto since it will result in a noop
			protected Exit m_stopLossExit;
			protected IInstrument m_volumeInstrument;
			private PowerLanguage.Function._VolumePercentile m_volumePercentile;
			private int m_entryCount;
			private int m_previousOpenLots;
			private DateTime m_previousCloseDateTime;
			private HashSet<int> m_entryBars;
			private HashSet<int> m_exitBars;
			private string m_orderName;
			private string m_orderPostfix;
			private bool m_idSupplied;

			public Entry(_TrendLine control, string orderPostfix) : base(control)
			{
				m_orderPostfix = orderPostfix;
				m_idSupplied = false;
				Direction = EEntryDirection.Long;
				Strategy = EEntryStrategy.Breakout;
				m_autoTradeDirection = EEntryDirection.Long;
				OrderType = EOrderType.Market;
				EquityPercent = 1.0;
				VolumeDataFeed = 1;
				VolumeLength = DEFAULT_VOLUME_PERIOD;
				AbsoluteSize = 0;
				MaxVolumeBasedPercent = 0.2;
				Criteria = EEntryExitCriteria.Close;
				AddToPosition = EAddToPosition.NoAdd;
				ValidUntil = DateTime.MaxValue;
				StopLossExitId = string.Empty;
				m_stopLossExit = null;
				MaxRiskBasedEquityPercent = 1.0;
				UseRoundLots = false;
				VolumeDataFeed = 1;
				VolumeLength = 20;
				ClosePercentile = 0.5;
				VolumePercentile = 0;
				IsLastPositionOpen = false;
				LastPositionSize = 0;
				m_volumePercentile = null;
				m_entryCount = 0;
				m_previousOpenLots = 0;
				m_previousCloseDateTime = DateTime.MinValue;
				m_entryBars = new HashSet<int>();
				m_exitBars = new HashSet<int>();
				LimitOrderOffset = double.PositiveInfinity;
			}

			public override bool Parse(JProperty property)
			{
				string name = property.Name.ToLower();
				if (name == "id") m_idSupplied = true;
				if (name == "direction") { Direction = property.Value.ToObject<EEntryDirection>(); return true; }
				if (name == "strategy") { Strategy = property.Value.ToObject<EEntryStrategy>(); return true; }
				if (name == "ordertype") { OrderType = property.Value.ToObject<EOrderType>(); return true; }
				if (name == "equitypercent") { EquityPercent = property.Value.ToObject<double>(); return true; }
				if (name == "volumedatafeed") { VolumeDataFeed = property.Value.ToObject<int>(); return true; }
				if (name == "volumelength") { VolumeLength = property.Value.ToObject<int>(); return true; }
				if (name == "absolutesize") { AbsoluteSize = property.Value.ToObject<int>(); return true; } 
				if (name == "maxvolumebasedpercent") { MaxVolumeBasedPercent = property.Value.ToObject<double>(); return true; }
				if (name == "maxriskbasedequitypercent") { MaxRiskBasedEquityPercent = property.Value.ToObject<double>(); return true; }
				if (name == "closepercentile") { ClosePercentile = property.Value.ToObject<double>(); return true; }
				if (name == "volumepercentile") { VolumePercentile = property.Value.ToObject<double>(); return true; }
				if (name == "criteria") { Criteria = property.Value.ToObject<EEntryExitCriteria>(); return true; }
				if (name == "addtoposition") { AddToPosition = property.Value.ToObject<EAddToPosition>(); return true; }
				if (name == "validuntil") { ValidUntil = property.Value.ToObject<DateTime>(); return true; }
				if (name == "stoplossexitid") { StopLossExitId = property.Value.ToString().ToLower(); return true; }
				if (name == "limitorderoffset") { LimitOrderOffset = property.Value.ToObject<double>(); return true; }
				if (name == "useroundlots") { UseRoundLots = property.Value.ToObject<bool>(); return true; }
				return base.Parse(property);
			}

			public override Tuple<bool, string> IsValid()
			{
				if (EquityPercent <= 0 || EquityPercent > 1.0) return Tuple.Create(false, $"{InstructionTypeName} - EquityPercent must be between 0 and 1");
				if (MaxVolumeBasedPercent < 0 || MaxVolumeBasedPercent > 1.0) return Tuple.Create(false, $"{InstructionTypeName} - MaxVolumeBasedPercent must be between 0 and 1");
				if (StopLossExitId != string.Empty && m_stopLossExit == null) return Tuple.Create(false, $"{InstructionTypeName} - ExitStopLossId priced exit not found");
				if (VolumeDataFeed < 1 || VolumeDataFeed > m_studyControl.MaxDataStream)
					return Tuple.Create(false, $"{InstructionTypeName} - VolumeDataFeed must be between 1 and {m_studyControl.MaxDataStream}");
				if (VolumeLength < 1) return Tuple.Create(false, $"{InstructionTypeName} - VolumeLength must be greater than 0");
				if (MaxRiskBasedEquityPercent <= 0 || MaxRiskBasedEquityPercent > 1.0) return Tuple.Create(false, $"{InstructionTypeName} - MaxRiskBasedEquityPercent must be between 0 and 1");
				if (ClosePercentile < 0 || ClosePercentile > 1.0) return Tuple.Create(false, $"{InstructionTypeName} - ClosePercentile must be between 0 and 1");
				if (VolumePercentile < 0 || VolumePercentile > 1.0) return Tuple.Create(false, $"{InstructionTypeName} - VolumePercentile must be between 0 and 1");
				return base.IsValid();
			}

			public override bool Active
			{
				get
				{
					//trivial case when we are not flat and AddToPosition should only allow adding to the position when flat
					if (m_studyControl.PositionSide != 0 && AddToPosition == EAddToPosition.NoAdd) return false;

					//check whether we have an entry time filter that matches
					bool timeFilterMatch = false;
					bool timeFilterFound = false;
					foreach (TimeFilter timeFilter in TimeFilters)
						if (m_studyControl.Bars.Time[0].TimeOfDay >= timeFilter.StartTime.TimeOfDay && m_studyControl.Bars.Time[0].TimeOfDay <= timeFilter.EndTime.TimeOfDay)
						{
							timeFilterFound = true;

							if (AddToPosition == EAddToPosition.Reentry)
								//time filter entries left and our last position is no longer open
								timeFilterMatch = m_entryCount < timeFilter.Count && !IsLastPositionOpen;
							else //AddToPostion == EAddToPosition.Add
								//time filter is only valid if the number of entries for the time filter is not exceeded and will add more to the position
								timeFilterMatch = m_entryCount < timeFilter.Count;
							break;
						}

					if (!timeFilterFound)
					{
						m_entryCount = 0;
						m_entryBars.Clear();
					}
					return TimeFilters.Count == 0 || timeFilterMatch;
				}
			}

			public override void CalcBar()
			{
				base.CalcBar();

				if (m_studyControl.Environment.CalcReason == CalculationReason.Default && m_studyControl.Bars.Status == EBarState.Close)
				{
					//since time filters work over days we reset the entry count once we're in a new day
					if (m_studyControl.Bars.Time[0].Date != m_previousCloseDateTime.Date)
					{
						m_entryCount = 0;
						m_entryBars.Clear();
					}
				}

				if (m_studyControl.CurrentPosition.Value != 0 && m_studyControl.CurrentPosition.Value != m_previousOpenLots)
				{
					//get deep copy of the open trades to avoid crash if collection is modified when new open trades are filled
					foreach (var trade in m_studyControl.CurrentPosition.OpenTrades.ToList())
					{
						if (trade.EntryOrder.Name != OrderName) continue;
						if (m_entryBars.Contains(trade.EntryOrder.BarNumber)) continue;
						m_entryBars.Add(trade.EntryOrder.BarNumber);
						m_entryCount++;
						IsLastPositionOpen = true;
						LastPositionSize = trade.EntryOrder.Contracts;
						trace(ETraceLevel.Verbose, $"EntryCount change EntryCount {m_entryCount} OrderName {OrderName} Time {trade.EntryOrder.Time} PreviousOpenLots {m_previousOpenLots} OpenLots {m_studyControl.CurrentPosition.OpenLots}");
					}
				}

				//update last position open state if set
				if (IsLastPositionOpen)
				{
					if (m_studyControl.PositionSide == 0)
						IsLastPositionOpen = false;   //if we're totally flat our last position can be open
					else
						//we might be partially open and this specific entry line has been stopped out (that is when phased entries are used)
						//get deep copy of the closed trades to avoid crash if collection is modified when trades are closed
						foreach (var trade in m_studyControl.CurrentPosition.ClosedTrades.ToList())
						{
							if (trade.EntryOrder.Name != OrderName) continue;
							if (m_exitBars.Contains(trade.ExitOrder.BarNumber)) continue;
							m_exitBars.Add(trade.ExitOrder.BarNumber);
							IsLastPositionOpen = false;
							LastPositionSize = trade.EntryOrder.Contracts;
							trace(ETraceLevel.Verbose, $"EntryOrder was closed OrderName {OrderName} Time {trade.EntryOrder.Time} PreviousOpenLots {m_previousOpenLots} OpenLots {m_studyControl.CurrentPosition.OpenLots}");
						}
				}

				if (m_studyControl.PositionSide == 0 && m_exitBars.Count > 0) m_exitBars.Clear();

				m_previousOpenLots = m_studyControl.CurrentPosition.OpenLots;
				m_previousCloseDateTime = m_studyControl.Bars.Time[0];
			}

			public override void StartCalc()
			{
				base.StartCalc();
				m_orderLeMkt = null;
				m_orderSeMkt = null;
				m_orderLePriced = null;
				m_orderSePriced = null;
				m_orderLeStpLmt = null;
				m_orderSeStpLmt = null;
				m_stopLossExit = null;
				m_volumeInstrument = m_studyControl.BarsOfData(VolumeDataFeed);

				if (VolumePercentile > 0)
				{
					m_volumePercentile = m_studyControl.AllocateVolumePercentile();
					//NOTE: Below is correct since the entry volume is we always want to use the volume of the instrument being traded.
					m_volumePercentile.Instrument = m_studyControl.Bars;
				}

				//if user gave a unique Id set the order postfix so user can see which instructions raised which orders
				if (m_idSupplied) m_orderPostfix = Id.ToUpper();

				//allocate orders
				switch (OrderType)
				{
					case EOrderType.Market:
						switch (Direction)
						{
							case EEntryDirection.Long:
								m_orderLeMkt = m_studyControl.AllocateLeMrk();
								m_orderName = m_orderLeMkt.Info.Name + m_orderPostfix;
								break;
							case EEntryDirection.Short:
								m_orderSeMkt = m_studyControl.AllocateSeMrk();
								m_orderName = m_orderSeMkt.Info.Name + m_orderPostfix;
								break;
						}
						break;
					case EOrderType.Stop:
						switch (Direction)
						{
							case EEntryDirection.Long:
								m_orderLePriced = m_studyControl.AllocateLeStp();
								m_orderName = m_orderLePriced.Info.Name + m_orderPostfix;
								break;
							case EEntryDirection.Short:
								m_orderSePriced = m_studyControl.AllocateSeStp();
								m_orderName = m_orderSePriced.Info.Name + m_orderPostfix;
								break;
						}
						break;
					case EOrderType.Limit:
					case EOrderType.MarketLimit:
						switch (Direction)
						{
							case EEntryDirection.Long:
								m_orderLePriced = m_studyControl.AllocateLeLmt();
								m_orderName = m_orderLePriced.Info.Name + m_orderPostfix;
								break;
							case EEntryDirection.Short:
								m_orderSePriced = m_studyControl.AllocateSeLmt();
								m_orderName = m_orderSePriced.Info.Name + m_orderPostfix;
								break;
						}
						break;
					case EOrderType.StopLimit:
					case EOrderType.MarketStopLimit:
						switch (Direction)
						{
							case EEntryDirection.Long:
								m_orderLeStpLmt = m_studyControl.AllocateLeStpLmt();
								m_orderName = m_orderLeStpLmt.Info.Name + m_orderPostfix;
								break;
							case EEntryDirection.Short:
								m_orderSeStpLmt = m_studyControl.AllocateSeStpLmt();
								m_orderName = m_orderSeStpLmt.Info.Name + m_orderPostfix;
								break;
						}
						break;
				}

				//try to find the exit stop loss exit
				if (StopLossExitId != string.Empty)
				{
					foreach (Instruction instruction in m_studyControl.Instructions)
						if (instruction is Exit && instruction.Id == StopLossExitId)
						{
							m_stopLossExit = (Exit)instruction;
							break;
						}
				}
			}

			/// <summary>
			/// Computes the size of the position based on the equity available, equity percent per position, entry price and exit stop-loss price (if specified).
			/// Note that AbsoluteSize overrides any size computations and enter with whichever size is specified.
			/// </summary>
			protected virtual int entrySize(double price = 0.0)
			{
				if (AbsoluteSize > 0)
				{
					trace(ETraceLevel.Info, $"Using absolute size {AbsoluteSize}.");
					return AbsoluteSize;
				}

				double equityAvailable = m_studyControl.equityAvailable();
				double positionSizeByEquityPercent = equityAvailable * EquityPercent;
				double entryPrice = price == 0.0 ? m_studyControl.Bars.Close[0] : price;
				int equityPercentSize = (int)Math.Truncate(positionSizeByEquityPercent / entryPrice);
				int size = equityPercentSize;
				double stopLossPrice = 0.0;

				if (price != 0.0 && m_stopLossExit != null)
				{
					stopLossPrice = m_stopLossExit.EstimateExitPrice(Direction, Criteria);
					if (stopLossPrice != 0.0)
					{
						if (positionSizeByEquityPercent > 0)
						{
							double risk;
							try
							{
								risk = checked(Math.Round(Math.Abs(entryPrice - stopLossPrice), 2));
								int riskAdjustedSize = equityPercentSize;
								if (risk != 0.0d) riskAdjustedSize = checked((int)Math.Truncate(positionSizeByEquityPercent / risk));

								//clip the available equity based on the maximum allowable risk based equity percent if required
								if (MaxRiskBasedEquityPercent < 1.0)
								{
									double maxRiskBasedEquityAvailable = equityAvailable * MaxRiskBasedEquityPercent;
									equityAvailable = equityAvailable > maxRiskBasedEquityAvailable ? maxRiskBasedEquityAvailable : equityAvailable;
								}

								//clip position size to the account equity available since risk based entries can
								//result in very large position sizes, we pick the lowest number between the
								//equityPercentSize, riskAdjustedSize and maxPositionSize
								int maxPositionSize = (int)Math.Truncate(equityAvailable / risk);
								size = equityPercentSize > riskAdjustedSize ? (maxPositionSize > riskAdjustedSize ? riskAdjustedSize : maxPositionSize) : (maxPositionSize > equityPercentSize ? equityPercentSize : maxPositionSize);
							}
							catch (OverflowException)
							{
								trace(ETraceLevel.Error, $"entrySize positionSize based on stop-loss raised an overflow exception: EntryPrice {entryPrice}");
							}
						}
					}
					else trace(ETraceLevel.Error, "StopLossPrice is zero, using equity based position size");
				}

				//clip position size to the available volume of the insturment being traded if required
				if (MaxVolumeBasedPercent != 0.0)
				{
					double averageVolume = m_volumeInstrument.Volume.Average(VolumeLength);
					int maximumPositionBasedOnVolume = (int)Math.Truncate(averageVolume * MaxVolumeBasedPercent) - currentOpenPositionSize();
					trace(ETraceLevel.Verbose, $"Using VolumeDataFeed {VolumeDataFeed} for sizing - AvgVolume {averageVolume} - MaxPositionBasedVolume {maximumPositionBasedOnVolume}");
					size = maximumPositionBasedOnVolume < size ? maximumPositionBasedOnVolume : size;
				}

				if (UseRoundLots) size = (int)(Math.Round(size / 100.0) * 100.0);
				if (size == 0) trace(ETraceLevel.Warning, $"entrySize: computed position size is zero EquityAvailable {equityAvailable} EquityPercent {EquityPercent} MaxVolumeBasedPercent {MaxVolumeBasedPercent} UseRoundLots {UseRoundLots} EntryPrice {entryPrice} StopLossPrice {stopLossPrice}");

				return size;
			}

			/// <summary>
			/// Sends an entry order at an optional price and specific size based on the entry type and direction.
			/// For market orders the order is sent immediately so subclasses needs to make sure they send market
			/// orders only when required.
			/// </summary>
			protected override void sendOrder(double price = 0.0)
			{
				if (!Active) return;

				int size = entrySize(price);
				switch (Direction)
				{
					case EEntryDirection.Long:
						switch (OrderType)
						{
							case EOrderType.Market:
								trace(ETraceLevel.Verbose, $"Sending {OrderName} of size {size}");
								m_orderLeMkt.Send(OrderName, size);
								break;
							case EOrderType.Stop:
							case EOrderType.Limit:
								trace(ETraceLevel.Verbose, $"Sending {OrderName} of size {size} at price {price}");
								m_orderLePriced.Send(OrderName, price, size);
								break;
							case EOrderType.MarketLimit:
								double marketLimitPrice = m_studyControl.Bars.StatusLine.Ask;
								if (marketLimitPrice == 0.0)
								{
									trace(ETraceLevel.Error, $"Ask price is zero for long market limit order entry, reverting to closing price");
									marketLimitPrice = m_studyControl.Bars.Close[0];
								}
								trace(ETraceLevel.Verbose, $"Sending {OrderName} (market limit) of size {size} at price {marketLimitPrice}");
								m_orderLePriced.Send(OrderName, marketLimitPrice, size);
								break;
							case EOrderType.StopLimit:
								trace(ETraceLevel.Verbose, $"Sending {OrderName} of size {size} at stop price {price} and limit price {price}");
								m_orderLeStpLmt.Send(OrderName, price, price, size);
								break;
							case EOrderType.MarketStopLimit:
								if (price == 0.0)
								{
									trace(ETraceLevel.Error, $"Price is zero for long market stop-limit order entry");
									return;
								}
								marketLimitPrice = m_studyControl.Bars.StatusLine.Ask;
								if (marketLimitPrice == 0.0)
								{
									trace(ETraceLevel.Error, $"Ask price is zero for long market stop-limit order entry, reverting to closing price");
									marketLimitPrice = m_studyControl.Bars.Close[0];
								}
								trace(ETraceLevel.Verbose, $"Sending {OrderName} (market stop-limit) of size {size} with stop price {price} and limit price {marketLimitPrice}");
								m_orderLeStpLmt.Send(OrderName, price, marketLimitPrice, size);
								break;
						}
						break;
					case EEntryDirection.Short:
						switch (OrderType)
						{
							case EOrderType.Market:
								trace(ETraceLevel.Verbose, $"Sending {OrderName} of size {size}");
								m_orderSeMkt.Send(OrderName, size);
								break;
							case EOrderType.Stop:
							case EOrderType.Limit:
								trace(ETraceLevel.Verbose, $"Sending {OrderName} of size {size} at price {price}");
								m_orderSePriced.Send(OrderName, price, size);
								break;
							case EOrderType.MarketLimit:
								double marketLimitPrice = m_studyControl.Bars.StatusLine.Bid;
								if (marketLimitPrice == 0.0)
								{
									trace(ETraceLevel.Error, $"Bid price is zero for short market stop-limit order entry, reverting to closing price");
									marketLimitPrice = m_studyControl.Bars.Close[0];
								}
								trace(ETraceLevel.Verbose, $"Sending {OrderName} (market limit) of size {size} at price {marketLimitPrice}");
								m_orderSePriced.Send(OrderName, marketLimitPrice, size);
								break;
							case EOrderType.StopLimit:
								trace(ETraceLevel.Verbose, $"Sending {OrderName} of size {size} at stop price {price} and limit price {price}");
								m_orderSeStpLmt.Send(OrderName, price, price, size);
								break;
							case EOrderType.MarketStopLimit:
								if (price == 0.0)
								{
									trace(ETraceLevel.Error, $"Price is zero for short market stop-limit order entry");
									return;
								}
								marketLimitPrice = m_studyControl.Bars.StatusLine.Bid;
								if (marketLimitPrice == 0.0)
								{
									trace(ETraceLevel.Error, $"Bid price is zero for long market stop-limit order entry, reverting to closing price");
									marketLimitPrice = m_studyControl.Bars.Close[0];
								}
								trace(ETraceLevel.Verbose, $"Sending {OrderName} (market stop-limit) of size {size} with stop price {price} and limit price {marketLimitPrice}");
								m_orderSeStpLmt.Send(OrderName, price, marketLimitPrice, size);
								break;
						}
						break;
				}
			}

			protected override void cancelOrder()
			{
				ITradingProfile profile = m_studyControl.TradeManager.TradingProfiles.First(item => item.Name == m_studyControl.Profile);

				if (profile == null)
				{
					trace(ETraceLevel.Error, $"Failed to find trading profile {m_studyControl.Profile} for strategy");
					return;
				}

				if (m_orderLeMkt != null)
				{
					trace(ETraceLevel.Verbose, $"Cancelling order {m_orderLeMkt.ID} on trading profile {m_studyControl.Profile}");
					profile.CancelOrder(m_orderLeMkt.ID);
				}

				if (m_orderSeMkt != null)
				{
					trace(ETraceLevel.Verbose, $"Cancelling order {m_orderSeMkt.ID} on trading profile {m_studyControl.Profile}");
					profile.CancelOrder(m_orderSeMkt.ID);
				}

				if (m_orderLePriced != null)
				{
					trace(ETraceLevel.Verbose, $"Cancelling order {m_orderLePriced.ID} on trading profile {m_studyControl.Profile}");
					profile.CancelOrder(m_orderLePriced.ID);
				}

				if (m_orderSePriced != null)
				{
					trace(ETraceLevel.Verbose, $"Cancelling order {m_orderSePriced.ID} on trading profile {m_studyControl.Profile}");
					profile.CancelOrder(m_orderSePriced.ID);
				}

				if (m_orderLeStpLmt != null)
				{
					trace(ETraceLevel.Verbose, $"Cancelling order {m_orderLeStpLmt.ID} on trading profile {m_studyControl.Profile}");
					profile.CancelOrder(m_orderLeStpLmt.ID);
				}

				if (m_orderSeStpLmt != null)
				{
					trace(ETraceLevel.Verbose, $"Cancelling order {m_orderSeStpLmt.ID} on trading profile {m_studyControl.Profile}");
					profile.CancelOrder(m_orderSeStpLmt.ID);
				}
			}

			protected bool volumePercentileValid()
			{
				if (VolumePercentile > 0)
				{
					bool volumePercentileValid = m_volumePercentile[0] >= VolumePercentile;
					trace(ETraceLevel.Verbose, $"VolumePercentile {m_volumePercentile[0]} >= {VolumePercentile} " + (volumePercentileValid ? "valid" : "not valid"));
					return volumePercentileValid;
				}

				return true;  //no volume percentile specified, always valid
			}

			protected bool closePercentileValid()
			{
				double closePercentile = 0.0;
				if (Direction == EEntryDirection.Long)
				{
					double low = m_studyControl.Bars.Low[0];
					double close = m_studyControl.Bars.Close[0];
					double range = m_studyControl.Bars.High[0] - low;
					closePercentile = range != 0 ? (close - low) / range : 0;    //this will skip trades for bars with no range
				}
				else
				{
					double high = m_studyControl.Bars.High[0];
					double close = m_studyControl.Bars.Close[0];
					double range = high - m_studyControl.Bars.Low[0];
					//for short trades, invert the percentile so a close near the low = high percentile (e.g., bottom 25% close -> 0.75 or higher percentile)
					closePercentile = range != 0 ? (high - close) / range : 0;
				}

				bool closePercentileValid = closePercentile >= ClosePercentile;
				trace(ETraceLevel.Verbose, $"ClosePercentile {closePercentile} >= {ClosePercentile} " + (closePercentileValid ? "valid" : "not valid"));
				return closePercentileValid;
			}

			/// <summary>
			/// Given the set of defined exits, check if the current entry price for the given market direction will be stopped out immediately.
			/// </summary>
			protected bool willBeStoppedOut(EEntryDirection direction, double price)
			{
				bool willBeStoppedOut = false;
				double exitPrice = 0.0;
				EOrderType exitOrderType = EOrderType.Market;
				string exitId = string.Empty;
				string instructionName = string.Empty;
				foreach (var instruction in m_studyControl.Instructions)
				{
					if (instruction is ExitPriced)
					{
						ExitPriced exitPriced = (ExitPriced)instruction;
						exitPrice = exitPriced.EstimateExitPrice(direction, Criteria);
						exitOrderType = exitPriced.OrderType;

						//profit exit instructions should always be above the entry price for long entries and below the entry price for short entries
						//and stop loss instructions should always be below the entry price for long entries and above the entry price for short entries
						if (instruction is ExitProfit)
						{
							switch (direction)
							{
								case EEntryDirection.Long:
									willBeStoppedOut = exitPrice <= price;
									break;
								case EEntryDirection.Short:
									willBeStoppedOut = exitPrice >= price;
									break;
							}
						}
						else
						{
							switch (direction)
							{
								case EEntryDirection.Long:
									willBeStoppedOut = exitPrice >= price && exitOrderType == EOrderType.Market;
									break;
								case EEntryDirection.Short:
									willBeStoppedOut = exitPrice <= price && exitOrderType == EOrderType.Market;
									break;
							}
						}

						if (willBeStoppedOut)
						{
							exitId = exitPriced.Id;
							instructionName = exitPriced.InstructionTypeName;
							break;
						}
					}
				}

				if (willBeStoppedOut) trace(ETraceLevel.Verbose, $"Entry will be stopped out at {price} due to exit price {exitPrice} with order type {exitOrderType} by {instructionName} id {exitId}");
				return willBeStoppedOut;
			}
		}

		internal abstract class Exit : Instruction
		{
			public override string OrderName
			{
				get
				{
					if (m_studyControl.PositionSide > 0)
					{
						if (m_orderLxMkt != null) return m_orderLxMkt.Info.Name + m_orderPostfix;
						if (m_orderLxPriced != null) return m_orderLxPriced.Info.Name + m_orderPostfix;
						if (m_orderLxStpLmt != null) return m_orderLxStpLmt.Info.Name + m_orderPostfix;
					}

					if (m_studyControl.PositionSide < 0)
					{
						if (m_orderSxMkt != null) return m_orderSxMkt.Info.Name + m_orderPostfix;
						if (m_orderSxPriced != null) return m_orderSxPriced.Info.Name + m_orderPostfix;
						if (m_orderSxStpLmt != null) return m_orderSxStpLmt.Info.Name + m_orderPostfix;
					}

					trace(ETraceLevel.Error, $"Failed to determine exit order name for exit id {Id}");
					return string.Empty;
				}
			}

			public EOrderType OrderType { get; set; }
			public double ExitPercent { get; set; }
			public DateTime ValidUntil { get; set; }
			public string EntryId { get; set; }

			protected IOrderMarket m_orderLxMkt;
			protected IOrderMarket m_orderSxMkt;
			protected IOrderPriced m_orderLxPriced;
			protected IOrderPriced m_orderSxPriced;
			protected IOrderStopLimit m_orderLxStpLmt;
			protected IOrderStopLimit m_orderSxStpLmt;
			private int m_exitCount;
			private bool m_previousBarPositionWasLongShort;
			private DateTime m_previousCloseDateTime;
			protected Entry m_entry;
			protected string m_orderPostfix;
			private bool m_idSupplied;

			public Exit(_TrendLine control, string orderPostfix) : base(control)
			{
				OrderType = EOrderType.Stop;
				ExitPercent = 1.0;
				ValidUntil = DateTime.MaxValue;
				EntryId = string.Empty;
				m_exitCount = 0;
				m_previousBarPositionWasLongShort = false;
				m_previousCloseDateTime = DateTime.MinValue;
				m_entry = null;
				m_orderPostfix = orderPostfix;
				m_idSupplied = false;
			}

			public override bool Parse(JProperty property)
			{
				string name = property.Name.ToLower();
				if (name == "id") m_idSupplied = true;
				if (name == "ordertype") { OrderType = property.Value.ToObject<EOrderType>(); return true; }
				if (name == "exitpercent") { ExitPercent = property.Value.ToObject<double>(); return true; }
				if (name == "validuntil") { ValidUntil = property.Value.ToObject<DateTime>(); return true; }
				if (name == "entryid") { EntryId = property.Value.ToString().ToLower(); return true; }
				return base.Parse(property);
			}

			public override Tuple<bool, string> IsValid()
			{
				if (ExitPercent <= 0 || ExitPercent > 1.0) return Tuple.Create(false, $"{InstructionTypeName} - ExitPercent must be between 0 and 1");
				return base.IsValid();
			}

			public override bool Active
			{
				get
				{
					if (m_studyControl.PositionSide == 0) return false; //exits are not active when the strategy is flat
					if (m_entry != null && !m_entry.IsLastPositionOpen)
					{
						trace(ETraceLevel.Verbose, $"Exit id {Id} is not active since associated entry id {m_entry.Id} does not have an open position");
						return false; //if we have an associated entry and the last position is not open we're not active
					}

					bool timeFilterMatch = false;
					bool timeFilterFound = false;
					foreach (TimeFilter timeFilter in TimeFilters)
						if (m_studyControl.Bars.Time[0].TimeOfDay >= timeFilter.StartTime.TimeOfDay && m_studyControl.Bars.Time[0].TimeOfDay <= timeFilter.EndTime.TimeOfDay)
						{
							timeFilterFound = true;
							timeFilterMatch = m_exitCount < timeFilter.Count; //time filter is only valid if the number of exits for the time filter is not exceeded
							break;
						}

					if (!timeFilterFound) m_exitCount = 0;
					return TimeFilters.Count == 0 || timeFilterMatch;
				}
			}

			public override void StartCalc()
			{
				base.StartCalc();
				m_orderLxMkt = null;
				m_orderSxMkt = null;
				m_orderLxPriced = null;
				m_orderSxPriced = null;
				m_orderLxStpLmt = null;
				m_orderSxStpLmt = null;

				//if user gave a unique Id set the order postfix so user can see which instructions raised which orders
				if (m_idSupplied) m_orderPostfix = Id.ToUpper();

				//try to find the associated entry instruction and allocate the order required
				if (EntryId != string.Empty)
				{
					foreach (Instruction instruction in m_studyControl.Instructions)
						if (instruction is Entry && instruction.Id == EntryId)
						{
							m_entry = (Entry)instruction;
							break;
						}

					if (m_entry == null) throw new ArgumentException($"Exit id {Id} associated entry id {EntryId} not found");

					switch (OrderType)
					{
						case EOrderType.Market:
							m_orderLxMkt = m_studyControl.AllocateLxMrkFE();
							m_orderSxMkt = m_studyControl.AllocateSxMrkFE();
							break;
						case EOrderType.Stop:
							m_orderLxPriced = m_studyControl.AllocateLxStpFE();
							m_orderSxPriced = m_studyControl.AllocateSxStpFE();
							break;
						case EOrderType.Limit:
						case EOrderType.MarketLimit:
							m_orderLxPriced = m_studyControl.AllocateLxLmtFE();
							m_orderSxPriced = m_studyControl.AllocateSxLmtFE();
							break;
						case EOrderType.StopLimit:
						case EOrderType.MarketStopLimit:
							m_orderLxStpLmt = m_studyControl.AllocateLxStpLmtFE();
							m_orderSxStpLmt = m_studyControl.AllocateSxStpLmtFE();
							break;
					}
				}
				else
				{
					switch (OrderType)
					{
						case EOrderType.Market:
							m_orderLxMkt = m_studyControl.AllocateLxMrk();
							m_orderSxMkt = m_studyControl.AllocateSxMrk();
							break;
						case EOrderType.Stop:
							m_orderLxPriced = m_studyControl.AllocateLxStp();
							m_orderSxPriced = m_studyControl.AllocateSxStp();
							break;
						case EOrderType.Limit:
						case EOrderType.MarketLimit:
							m_orderLxPriced = m_studyControl.AllocateLxLmt();
							m_orderSxPriced = m_studyControl.AllocateSxLmt();
							break;
						case EOrderType.StopLimit:
						case EOrderType.MarketStopLimit:
							m_orderLxStpLmt = m_studyControl.AllocateLxStpLmt();
							m_orderSxStpLmt = m_studyControl.AllocateSxStpLmt();
							break;
					}
				}
			}

			public override void CalcBar()
			{
				base.CalcBar();
				if (m_studyControl.Environment.CalcReason == CalculationReason.Default && m_studyControl.Bars.Status == EBarState.Close)
				{
					if (m_studyControl.Bars.Time[0].Date != m_previousCloseDateTime.Date) m_exitCount = 0;
					if (m_studyControl.PositionSide == 0 && m_previousBarPositionWasLongShort) m_exitCount++;
					m_previousBarPositionWasLongShort = m_studyControl.PositionSide != 0;
					m_previousCloseDateTime = m_studyControl.Bars.Time[0];
				}
			}

			/// <summary>
			/// Estimate the exit price per contract for the exit if an entry is made based on direction and strategy.
			/// </summary>
			public abstract double EstimateExitPrice(EEntryDirection direction, EEntryExitCriteria criteria);

			protected int exitSize()
			{
				int size = 0;
				if (m_entry != null && m_entry.IsLastPositionOpen)
				{
					size = (int)Math.Ceiling(m_entry.LastPositionSize * ExitPercent);
					trace(ETraceLevel.Verbose, $"Exit id {Id} exiting {ExitPercent} percent of entry id {m_entry.Id} that entered size {m_entry.LastPositionSize} resulting in {size} exit size");
				}

				if (m_entry == null)
				{
					int positionSize = currentOpenPositionSize();
					if (ExitPercent == 1.0)
						size = positionSize;
					else
						//NOTE: Since MC does not support partial order filling we need to round up to the nearest larger integer otherwise
						//      partial positions remain that are stopped out etc.
						size = (int)Math.Ceiling(positionSize * ExitPercent);

					trace(ETraceLevel.Verbose, $"Exit id {Id} exiting {ExitPercent} percent of position size {positionSize} resulting in {size} exit size");
				}

				if (size == 0) trace(ETraceLevel.Warning, $"exitSize: computed exit size is zero ExitPercent {ExitPercent} CurrentOpenPositionSize {currentOpenPositionSize()}");
				return size;
			}

			protected override void sendOrder(double price = 0.0)
			{
				if (!Active) return;

				int size = exitSize();
				if (m_studyControl.PositionSide > 0)
				{
					switch (OrderType)
					{
						case EOrderType.Market:
							trace(ETraceLevel.Verbose, $"Sending exit order {OrderName} for {size} contracts");
							if (m_entry != null)
								m_orderLxMkt.SendFromEntry(OrderName, size, m_entry.OrderName);
							else
								m_orderLxMkt.Send(OrderName, size);
							break;
						case EOrderType.Stop:
						case EOrderType.Limit:
							if (price == 0.0)
							{
								trace(ETraceLevel.Error, $"Price is zero for long stop/limit order exiting");
								return;
							}
							trace(ETraceLevel.Verbose, $"Sending exit order {OrderName} for {size} contracts at {price}");
							if (m_entry != null)
								m_orderLxPriced.SendFromEntry(OrderName, price, size, m_entry.OrderName);
							else
								m_orderLxPriced.Send(OrderName, price, size);
							break;
						case EOrderType.MarketLimit:
							double limitPrice = m_studyControl.Bars.StatusLine.Bid;
							if (limitPrice == 0.0)
							{
								trace(ETraceLevel.Error, $"Bid price is zero for long market limit order exiting, reverting to closing price");
								limitPrice = m_studyControl.Bars.Close[0];
							}
							trace(ETraceLevel.Verbose, $"Sending exit order {OrderName} for {size} contracts at {limitPrice}");
							if (m_entry != null)
								m_orderLxPriced.SendFromEntry(OrderName, limitPrice, size, m_entry.OrderName);
							else
								m_orderLxPriced.Send(OrderName, limitPrice, size);
							break;
						case EOrderType.StopLimit:
							if (price == 0.0)
							{
								trace(ETraceLevel.Error, $"Price is zero for long stop-limit order exiting");
								return;
							}
							trace(ETraceLevel.Verbose, $"Sending exit order {OrderName} for {size} contracts at {price}");
							if (m_entry != null)
								m_orderLxStpLmt.SendFromEntry(OrderName, price, price, size, m_entry.OrderName);
							else
								m_orderLxStpLmt.Send(OrderName, price, price, size);
							break;
						case EOrderType.MarketStopLimit:
							if (price == 0.0)
							{
								trace(ETraceLevel.Error, $"Price is zero for long stop-limit order exiting");
								return;
							}
							limitPrice = m_studyControl.Bars.StatusLine.Bid;
							if (limitPrice == 0.0)
							{
								trace(ETraceLevel.Error, $"Bid price is zero for long market stop-limit order exiting, reverting to closing price");
								limitPrice = m_studyControl.Bars.Close[0];
							}
							trace(ETraceLevel.Verbose, $"Sending exit order {OrderName} for {size} contracts with stop price {price} and limit price {limitPrice}");
							if (m_entry != null)
								m_orderLxStpLmt.SendFromEntry(OrderName, price, limitPrice, size, m_entry.OrderName);
							else
								m_orderLxStpLmt.Send(OrderName, price, limitPrice, size);
							break;
					}
				}
				else if (m_studyControl.PositionSide < 0)
				{
					switch (OrderType)
					{
						case EOrderType.Market:
							trace(ETraceLevel.Verbose, $"Sending exit order {OrderName} for {size} contracts");
							if (m_entry != null)
								m_orderSxMkt.SendFromEntry(OrderName, size, m_entry.OrderName);
							else
								m_orderSxMkt.Send(OrderName, size);
							break;
						case EOrderType.Stop:
						case EOrderType.Limit:
							if (price == 0.0)
							{
								trace(ETraceLevel.Error, $"Price is zero for short stop/limit order exiting");
								return;
							}
							trace(ETraceLevel.Verbose, $"Sending exit order {OrderName} for {size} contracts at {price}");
							if (m_entry != null)
								m_orderSxPriced.SendFromEntry(OrderName, price, size, m_entry.OrderName);
							else
								m_orderSxPriced.Send(OrderName, price, size);
							break;
						case EOrderType.MarketLimit:
							double limitPrice = m_studyControl.Bars.StatusLine.Ask;
							if (limitPrice == 0.0)
							{
								trace(ETraceLevel.Error, $"Ask price is zero for short market limit order exiting, reverting to closing price");
								limitPrice = m_studyControl.Bars.Close[0];
							}
							trace(ETraceLevel.Verbose, $"Sending exit order {OrderName} for {size} contracts at {limitPrice}");
							if (m_entry != null)
								m_orderSxPriced.SendFromEntry(OrderName, limitPrice, size, m_entry.OrderName);
							else
								m_orderSxPriced.Send(OrderName, limitPrice, size);
							break;
						case EOrderType.StopLimit:
							if (price == 0.0)
							{
								trace(ETraceLevel.Error, $"short - price is zero for stop-limit order exiting");
								return;
							}
							trace(ETraceLevel.Verbose, $"Sending exit order {OrderName} for {size} contracts at {price}");
							if (m_entry != null)
								m_orderSxStpLmt.SendFromEntry(OrderName, price, price, size, m_entry.OrderName);
							else
								m_orderSxStpLmt.Send(OrderName, price, price, size);
							break;
						case EOrderType.MarketStopLimit:
							if (price == 0.0)
							{
								trace(ETraceLevel.Error, $"Price is zero for short market stop-limit order exiting");
								return;
							}
							limitPrice = m_studyControl.Bars.StatusLine.Ask;
							if (limitPrice == 0.0)
							{
								trace(ETraceLevel.Error, $"Ask price is zero for short market stop-limit order exiting, reverting to close");
								limitPrice = m_studyControl.Bars.StatusLine.Ask;
							}
							trace(ETraceLevel.Verbose, $"Sending exit order {OrderName} for {size} contracts with stop price {price} and limit price {limitPrice}");
							if (m_entry != null)
								m_orderSxStpLmt.SendFromEntry(OrderName, price, limitPrice, size, m_entry.OrderName);
							else
								m_orderSxStpLmt.Send(OrderName, price, limitPrice, size);
							break;
					}
				}
			}

			protected override void cancelOrder()
			{
				ITradingProfile profile = m_studyControl.TradeManager.TradingProfiles.First(item => item.Name == m_studyControl.Profile);

				if (profile == null)
				{
					trace(ETraceLevel.Error, $"Failed to find trading profile {m_studyControl.Profile} for strategy");
					return;
				}

				if (m_orderLxMkt != null)
				{
					trace(ETraceLevel.Verbose, $"Cancelling order {m_orderLxMkt.Info.Name}/{m_orderLxMkt.ID} on trading profile {m_studyControl.Profile}");
					profile.CancelOrder(m_orderLxMkt.ID);
				}

				if (m_orderSxMkt != null)
				{
					trace(ETraceLevel.Verbose, $"Cancelling order {m_orderSxMkt.Info.Name}/{m_orderSxMkt.ID} on trading profile {m_studyControl.Profile}");
					profile.CancelOrder(m_orderSxMkt.ID);
				}

				if (m_orderLxPriced != null)
				{
					trace(ETraceLevel.Verbose, $"Cancelling order {m_orderLxPriced.Info.Name}/{m_orderLxPriced.ID} on trading profile {m_studyControl.Profile}");
					profile.CancelOrder(m_orderLxPriced.ID);
				}

				if (m_orderSxPriced != null)
				{
					trace(ETraceLevel.Verbose, $"Cancelling order {m_orderSxPriced.Info.Name}/{m_orderSxPriced.ID} on trading profile {m_studyControl.Profile}");
					profile.CancelOrder(m_orderSxPriced.ID);
				}

				if (m_orderLxStpLmt != null)
				{
					trace(ETraceLevel.Verbose, $"Cancelling order {m_orderLxStpLmt.Info.Name}/{m_orderLxStpLmt.ID} on trading profile {m_studyControl.Profile}");
					profile.CancelOrder(m_orderLxStpLmt.ID);
				}

				if (m_orderSxStpLmt != null)
				{
					trace(ETraceLevel.Verbose, $"Cancelling order {m_orderSxStpLmt.Info.Name}/{m_orderSxStpLmt.ID} on trading profile {m_studyControl.Profile}");
					profile.CancelOrder(m_orderSxStpLmt.ID);
				}
			}

			protected int calendarDayCount(DateTime entryDate, DateTime currentDate)
			{
				return m_studyControl.calendarDayCount(entryDate, currentDate);
			}

			protected int tradingDayCount(DateTime entryDate, DateTime currentDate)
			{
				return m_studyControl.tradingDayCount(entryDate, currentDate);
			}
		}

		/// <summary>
		/// Base class for priced exits used for stop/stop-limit orders at a determined price.
		/// </summary>
		internal abstract class ExitPriced : Exit
		{
			public ExitPriced(_TrendLine control, string orderPostfix) : base(control, orderPostfix) { }

			public override Tuple<bool, string> IsValid()
			{
				if (OrderType == EOrderType.Market) return Tuple.Create(false, $"{InstructionTypeName} - Market exit not supported");
				return base.IsValid();
			}

			public override void CalcBar()
			{
				base.CalcBar();
				if (m_studyControl.Bars.Time[0] > ValidUntil) return;
				sendOrder(exitPrice());
			}

			/// <summary>
			/// Subclasses need to calculate the exit price per contract to exit the position.
			/// </summary>
			protected abstract double exitPrice();
		}

		internal class EntryLine : Entry
		{
			public int LineId { get; set; }
			public DateTime LineStartTime { get; set; }
			public double LineStartPrice { get; set; }
			public DateTime LineEndTime { get; set; }
			public double LineEndPrice { get; set; }
			public bool RequireDailyDirection { get; set; }
			public double RequireDailyClosePercentile { get; set; }
			public int LimitOrderLineId { get; set; }
			private ITrendLineObject m_line;
			private ITrendLineObject m_limitOrderLine;

			public EntryLine(_TrendLine control) : base(control, "EnL")
			{
				LineId = -1;
				LineStartTime = DateTime.MinValue;
				LineStartPrice = 0.0;
				LineEndTime = DateTime.MinValue;
				LineEndPrice = 0.0;
				LimitOrderLineId = -1;
				RequireDailyDirection = true;
				RequireDailyClosePercentile = 0.0;
				m_line = null;
				m_limitOrderLine = null;
				m_volumeInstrument = null;
			}

			public override bool Parse(JProperty property)
			{
				string name = property.Name.ToLower();
				if (name == "lineid") { LineId = property.Value.ToObject<int>(); return true; }
				if (name == "linestarttime") { LineStartTime = DateTime.ParseExact(property.Value.ToString(), "yyyy/MM/dd HH:mm:ss", CultureInfo.InvariantCulture); return true; }
				if (name == "linestartprice") { LineStartPrice = property.Value.ToObject<double>(); return true; }
				if (name == "lineendtime") { LineEndTime = DateTime.ParseExact(property.Value.ToString(), "yyyy/MM/dd HH:mm:ss", CultureInfo.InvariantCulture); return true; }
				if (name == "lineendprice") { LineEndPrice = property.Value.ToObject<double>(); return true; }
				if (name == "requiredailydirection") { RequireDailyDirection = property.Value.ToObject<bool>(); return true; }
				if (name == "requiredailyclosepercentile") { RequireDailyClosePercentile = property.Value.ToObject<double>(); return true; }
				if (name == "limitorderlineid") { LimitOrderLineId = property.Value.ToObject<int>(); return true; }

				return base.Parse(property);
			}

			public override Tuple<bool, string> IsValid()
			{
				if (Inert) return Tuple.Create(true, string.Empty);   // #176: missing/removed trendline — instruction is inert, do not abort the study
				if (LineId != 0 && m_line == null)
					return Tuple.Create(true, string.Empty);
				if (LineStartTime == DateTime.MinValue || LineEndTime == DateTime.MinValue || LineStartPrice == 0.0 || LineEndPrice == 0.0)
					return Tuple.Create(false, $"{InstructionTypeName} - LineId is not specified and LineStartTime/LineStartPrice and LineEndTime/LineEndPrice is not specified");
				if (LineStartTime != DateTime.MinValue && LineEndTime != DateTime.MinValue && LineStartTime == LineEndTime)
					return Tuple.Create(false, $"{InstructionTypeName} - LineStartTime and LineEndTime can not be the same");
				if (LineStartTime > LineEndTime) return Tuple.Create(false, $"{InstructionTypeName} - LineStartTime must be before LineEndTime");
				if (EquityPercent <= 0 || EquityPercent > 1.0) return Tuple.Create(false, $"{InstructionTypeName} - EntryPercent must be between 0 and 1");
				if (RequireDailyClosePercentile < 0 || RequireDailyClosePercentile > 1.0) return Tuple.Create(false, $"{InstructionTypeName} - RequireDailyClosePercentile must be between 0 and 1");
				if (LimitOrderLineId > 0 && m_limitOrderLine == null)
					return Tuple.Create(true, string.Empty);
				return base.IsValid();
			}

			public override void StartCalc()
			{
				base.StartCalc();

				if (LineId > 0)
				{
					m_line = getTrendLine(LineId);
					if (m_line == null)
						warnMissingTrendLine(LineId);
					else
					{
						try
						{
							LineStartTime = m_line.Begin.Time;
							LineStartPrice = m_line.Begin.Price;
							LineEndTime = m_line.End.Time;
							LineEndPrice = m_line.End.Price;
						}
						catch (Exception)
						{
							m_line = null;
							warnMissingTrendLine(LineId);
						}
					}
				}
				else
				{
					m_line = null;
					try
					{
						if (m_studyControl.DrwTrendLine != null)
							m_line = m_studyControl.DrwTrendLine.Create(new ChartPoint(LineStartTime, LineStartPrice), new ChartPoint(LineEndTime, LineEndPrice), 1);
					}
					catch (Exception) { m_line = null; }
					if (m_line == null) warnMissingTrendLine(LineId);
				}

				if (LimitOrderLineId > 0)
				{
					m_limitOrderLine = getTrendLine(LimitOrderLineId);
					if (m_limitOrderLine == null) warnMissingTrendLine(LimitOrderLineId);
				}

				if ((LimitOrderLineId > 0 || !double.IsInfinity(LimitOrderOffset)) && OrderType != EOrderType.StopLimit)
					trace(ETraceLevel.Warning, "LimitOrderOffset/LimitOrderLineId only apply to StopLimit orders");
			}

			public override void CalcBar()
			{
				base.CalcBar();
				if (m_studyControl.Bars.CurrentBar < 2) return;
				if (m_studyControl.PositionSide != 0 && AddToPosition == EAddToPosition.NoAdd) return;
				if (Criteria == EEntryExitCriteria.Close && m_studyControl.Bars.Status != EBarState.Close) return;
				if (m_studyControl.Bars.Time[0] < LineStartTime || m_studyControl.Bars.Time[0] > LineEndTime) return;
				if (m_studyControl.Bars.Time[0] > ValidUntil) return;
				if (!volumePercentileValid()) return;
				if (!requiredDailyClosePercentile()) return;

				switch (Direction)
				{
					case EEntryDirection.Long:
						if (RequireDailyDirection && m_studyControl.IntradayClose <= m_studyControl.IntradayOpen) return;
						longEntry();
						break;
					case EEntryDirection.Short:
						if (RequireDailyDirection && m_studyControl.IntradayClose >= m_studyControl.IntradayOpen) return;
						shortEntry();
						break;
				}
			}

			private void longEntry()
			{
				double linePrice;
				if (!tryLinePrice(m_line, LineId, out linePrice)) return;
				switch (Criteria)
				{
					case EEntryExitCriteria.Close:
						//need to consider both breakout and fade entries
						//NOTE: We use the previous day low for breakout and fade entries since gap ups can cause all bars for the current day to be above the line.
						bool entryCriteriaMet = false;

						switch (Strategy)
						{
							case EEntryStrategy.Breakout:
								var (recentLowTime, recentLow) = this.recentLow(1, LineStartTime);
								entryCriteriaMet = !willBeStoppedOut(EEntryDirection.Long, m_studyControl.Bars.Close[0]) && recentLow < linePrice && m_studyControl.Bars.Close[0] > linePrice;
								break;
							case EEntryStrategy.Fade:
								var (recentHighTime, recentHigh) = this.recentHigh(1, LineStartTime);
								entryCriteriaMet = !willBeStoppedOut(EEntryDirection.Long, m_studyControl.Bars.Close[0]) && recentHigh > linePrice && m_studyControl.Bars.Close[0] < linePrice;
								break;
							case EEntryStrategy.BreakoutOrFade:
								//check for breakout
								(recentLowTime, recentLow) = this.recentLow(1, LineStartTime);
								entryCriteriaMet = !willBeStoppedOut(EEntryDirection.Long, m_studyControl.Bars.Close[0]) && recentLow < linePrice && m_studyControl.Bars.Close[0] > linePrice;

								//check for fade if breakout did not occur
								if (!entryCriteriaMet)
								{
									(recentHighTime, recentHigh) = this.recentHigh(1, LineStartTime);
									entryCriteriaMet = !willBeStoppedOut(EEntryDirection.Long, m_studyControl.Bars.Close[0]) && recentHigh > linePrice && m_studyControl.Bars.Close[0] < linePrice;
								}
								break;
						}

						if (entryCriteriaMet && closePercentileValid())
						{
							if (OrderType == EOrderType.StopLimit &&
									(!double.IsInfinity(LimitOrderOffset) || m_limitOrderLine != null))
							{
								double stopPrice = m_studyControl.Bars.Close[0];
								double limitPrice;
								if (m_limitOrderLine != null)
								{
									if (!tryLinePrice(m_limitOrderLine, LimitOrderLineId, out limitPrice)) return;
								}
								else
									limitPrice = stopPrice + LimitOrderOffset;
								int size = entrySize(limitPrice);
								trace(ETraceLevel.Verbose, $"Sending {OrderName} of size {size} at stop price {stopPrice} and limit price {limitPrice}");
								m_orderLeStpLmt.Send(OrderName, stopPrice, limitPrice, size);
							}
							else
								sendOrder(m_studyControl.Bars.Close[0]);
						}
						break;
					case EEntryExitCriteria.LowHigh:
						if (!willBeStoppedOut(EEntryDirection.Long, linePrice)) sendOrder(linePrice);
						break;
				}
			}

			/// <summary>
			/// Enter a short entry based on the trendline and most recent high, if the last position was held after the most recent high a new
			/// high needs to be made before a new entry is allowed.
			/// </summary>
			private void shortEntry()
			{
				double linePrice;
				if (!tryLinePrice(m_line, LineId, out linePrice)) return;
				switch (Criteria)
				{
					case EEntryExitCriteria.Close:
						bool entryCriteriaMet = false;

						switch (Strategy)
						{
							case EEntryStrategy.Breakout:
								var (recentHighTime, recentHigh) = this.recentHigh(1, LineStartTime);
								entryCriteriaMet = !willBeStoppedOut(EEntryDirection.Short, m_studyControl.Bars.Close[0]) && recentHigh > linePrice && m_studyControl.Bars.Close[0] < linePrice;
								break;
							case EEntryStrategy.Fade:
								var (recentLowTime, recentLow) = this.recentLow(1, LineStartTime);
								entryCriteriaMet = !willBeStoppedOut(EEntryDirection.Short, m_studyControl.Bars.Close[0]) && recentLow < linePrice && m_studyControl.Bars.Close[0] > linePrice;
								break;
							case EEntryStrategy.BreakoutOrFade:
								//check for breakout
								(recentHighTime, recentHigh) = this.recentHigh(1, LineStartTime);
								entryCriteriaMet = !willBeStoppedOut(EEntryDirection.Short, m_studyControl.Bars.Close[0]) && recentHigh > linePrice && m_studyControl.Bars.Close[0] < linePrice;

								//check for fade if breakout did not occur
								if (!entryCriteriaMet)
								{
									(recentLowTime, recentLow) = this.recentLow(1, LineStartTime);
									entryCriteriaMet = !willBeStoppedOut(EEntryDirection.Short, m_studyControl.Bars.Close[0]) && recentLow < linePrice && m_studyControl.Bars.Close[0] > linePrice;
								}
								break;
						}

						if (entryCriteriaMet && closePercentileValid())
						{
							if (OrderType == EOrderType.StopLimit &&
									(!double.IsInfinity(LimitOrderOffset) || m_limitOrderLine != null))
							{
								double stopPrice = m_studyControl.Bars.Close[0];
								double limitPrice;
								if (m_limitOrderLine != null)
								{
									if (!tryLinePrice(m_limitOrderLine, LimitOrderLineId, out limitPrice)) return;
								}
								else
									limitPrice = stopPrice + LimitOrderOffset;
								int size = entrySize(limitPrice);
								trace(ETraceLevel.Verbose, $"Sending {OrderName} of size {size} at stop price {stopPrice} and limit price {limitPrice}");
								m_orderSeStpLmt.Send(OrderName, stopPrice, limitPrice, size);
							}
							else
								sendOrder(m_studyControl.Bars.Close[0]);
						}
						break;
					case EEntryExitCriteria.LowHigh:
						if (!willBeStoppedOut(EEntryDirection.Short, linePrice)) sendOrder(linePrice);
						break;
				}
			}

			private bool requiredDailyClosePercentile() {
				bool result = true;	

				if (RequireDailyClosePercentile != 0.0)
				{
					double intradayRange = m_studyControl.IntradayHigh - m_studyControl.IntradayLow;
					double closePercentile = 0.0;
					if (intradayRange != 0.0)
					{
						if (Direction == EEntryDirection.Long)
						{
							double closeRange = m_studyControl.Bars.Close[0] - m_studyControl.IntradayLow;
							closePercentile = closeRange / intradayRange;
						}
						else
						{
							double closeRange = m_studyControl.IntradayHigh - m_studyControl.Bars.Close[0];
							closePercentile = closeRange / intradayRange;
						}

						result = closePercentile > RequireDailyClosePercentile;
					}
				}

				return result;
			}
		};

		internal class ExitLine : ExitPriced
		{
			public int LineId { get; set; }
			public EEntryExitCriteria Criteria { get; set; }
			public DateTime LineStartTime { get; set; }
			public double LineStartPrice { get; set; }
			public DateTime LineEndTime { get; set; }
			public double LineEndPrice { get; set; }
			private ITrendLineObject m_line;

			public ExitLine(_TrendLine control) : base(control, "ExL")
			{
				Criteria = EEntryExitCriteria.Close;
				LineStartTime = DateTime.MinValue;
				LineStartPrice = 0.0;
				LineEndTime = DateTime.MinValue;
				LineEndPrice = 0.0;
				m_line = null;
			}

			public override bool Parse(JProperty property)
			{
				string name = property.Name.ToLower();
				if (name == "lineid") { LineId = property.Value.ToObject<int>(); return true; }
				if (name == "criteria") { Criteria = property.Value.ToObject<EEntryExitCriteria>(); return true; }
				if (name == "linestarttime") { LineStartTime = DateTime.ParseExact(property.Value.ToString(), "yyyy/MM/dd HH:mm:ss", CultureInfo.InvariantCulture); return true; }
				if (name == "linestartprice") { LineStartPrice = property.Value.ToObject<double>(); return true; }
				if (name == "lineendtime") { LineEndTime = DateTime.ParseExact(property.Value.ToString(), "yyyy/MM/dd HH:mm:ss", CultureInfo.InvariantCulture); return true; }
				if (name == "lineendprice") { LineEndPrice = property.Value.ToObject<double>(); return true; }

				return base.Parse(property);
			}

			public override Tuple<bool, string> IsValid()
			{
				if (Inert) return Tuple.Create(true, string.Empty);   // #176: missing/removed trendline — instruction is inert, do not abort the study
				if (LineId != 0 && m_line == null)
					return Tuple.Create(true, string.Empty);
				if (LineStartTime == DateTime.MinValue || LineEndTime == DateTime.MinValue || LineStartPrice == 0.0 || LineEndPrice == 0.0)
					return Tuple.Create(false, $"{InstructionTypeName} - LineId is not specified and LineStartTime/LineStartPrice and LineEndTime/LineEndPrice is not specified");
				if (LineStartTime != DateTime.MinValue && LineEndTime != DateTime.MinValue && LineStartTime == LineEndTime)
					return Tuple.Create(false, $"{InstructionTypeName} - LineStartTime and LineEndTime can not be the same");
				return base.IsValid();
			}

			public override void StartCalc()
			{
				base.StartCalc();
				if (LineId > 0)
				{
					m_line = getTrendLine(LineId);
					if (m_line == null)
						warnMissingTrendLine(LineId);
					else
					{
						try
						{
							LineStartTime = m_line.Begin.Time;
							LineStartPrice = m_line.Begin.Price;
							LineEndTime = m_line.End.Time;
							LineEndPrice = m_line.End.Price;
						}
						catch (Exception)
						{
							m_line = null;
							warnMissingTrendLine(LineId);
						}
					}
				}
				else
				{
					m_line = null;
					try
					{
						if (m_studyControl.DrwTrendLine != null)
							m_line = m_studyControl.DrwTrendLine.Create(new ChartPoint(LineStartTime, LineStartPrice), new ChartPoint(LineEndTime, LineEndPrice), 1);
					}
					catch (Exception) { m_line = null; }
					if (m_line == null) warnMissingTrendLine(LineId);
				}
			}

			public override void CalcBar()
			{
				base.CalcBar();

				if (m_studyControl.PositionSide == 0) return;
				if (m_studyControl.Bars.CurrentBar < 2) return;
				if (m_studyControl.Environment.CalcReason != CalculationReason.Default) return;
				if (m_studyControl.Bars.Time[0] < LineStartTime || m_studyControl.Bars.Time[0] > LineEndTime) return;
				if (m_studyControl.Bars.Time[0] > ValidUntil) return;
				if (Criteria == EEntryExitCriteria.Close && m_studyControl.Bars.Status != EBarState.Close) return;

				if (m_studyControl.PositionSide > 0)
					longExit();
				else
					shortExit();
			}

			public override double EstimateExitPrice(EEntryDirection direction, EEntryExitCriteria criteria)
			{
				double price;
				return tryLinePrice(m_line, LineId, out price) ? price : 0.0;
			}

			protected override double exitPrice()
			{
				double price;
				return tryLinePrice(m_line, LineId, out price) ? price : 0.0;
			}

			protected void longExit()
			{
				double linePrice;
				if (!tryLinePrice(m_line, LineId, out linePrice)) return;

				switch (OrderType)
				{
					case EOrderType.Market:
					case EOrderType.MarketLimit:
						//detect cross over of the exit line before sending market exit orders
						var (recentHighTime, recentHigh) = this.recentHigh(1, LineStartTime);
						bool exitCriteriaMet = false;
						if (Criteria == EEntryExitCriteria.Close)
							exitCriteriaMet = recentHigh > linePrice && m_studyControl.Bars.Close[0] < linePrice;
						else
							exitCriteriaMet = recentHigh > linePrice && m_studyControl.Bars.Low[0] < linePrice;
						if (exitCriteriaMet) sendOrder(linePrice);
						break;
					default:
						sendOrder(linePrice);
						break;
				}
			}

			protected void shortExit()
			{
				double linePrice;
				if (!tryLinePrice(m_line, LineId, out linePrice)) return;

				switch (OrderType)
				{
					case EOrderType.Market:
					case EOrderType.MarketLimit:
						//detect cross over of the exit line before sending market exit orders
						var (recentLowTime, recentLow) = this.recentLow(1, LineStartTime);
						bool exitCriteriaMet = false;
						if (Criteria == EEntryExitCriteria.Close)
							exitCriteriaMet = recentLow < linePrice && m_studyControl.Bars.Close[0] > linePrice;
						else
							exitCriteriaMet = recentLow < linePrice && m_studyControl.Bars.High[0] > linePrice;
						if (exitCriteriaMet) sendOrder(linePrice);
						break;
					default:
						sendOrder(linePrice);
						break;
				}
			}
		}

		internal class ExitMovingAverage : ExitPriced
		{
			public int Length { get; set; }
			public EMovingAverageType MovingAverageType { get; set; }
			public EEntryExitCriteria Criteria { get; set; }
			public int DataFeed { get; set; }

			protected PowerLanguage.Function._AverageSimple m_averageSimple;
			protected PowerLanguage.Function._AverageExponential m_averageExponential;
			protected PowerLanguage.Function._SuperSmoother m_averageSuperSmoother;
			protected IInstrument m_instrument;

			public ExitMovingAverage(_TrendLine control, string orderPostfix = "EMA") : base(control, orderPostfix)
			{
				MovingAverageType = EMovingAverageType.Simple;
				Criteria = EEntryExitCriteria.Close;
				OrderType = EOrderType.Stop;
				DataFeed = 1;
			}

			public override bool Parse(JProperty property)
			{
				string name = property.Name.ToLower();
				if (name == "length") { Length = property.Value.ToObject<int>(); return true; }
				if (name == "movingaveragetype") { MovingAverageType = property.Value.ToObject<EMovingAverageType>(); return true; }
				if (name == "criteria") { Criteria = property.Value.ToObject<EEntryExitCriteria>(); return true; }
				if (name == "datafeed") { DataFeed = property.Value.ToObject<int>(); return true; }
				return base.Parse(property);
			}

			public override Tuple<bool, string> IsValid()
			{
				if (Length <= 0) return Tuple.Create(false, $"{InstructionTypeName} - Length must be greater than 0");
				if (DataFeed <= 0) return Tuple.Create(false, $"{InstructionTypeName} - DataFeed must be greater than 0");
				if (DataFeed > m_studyControl.MaxDataStream) return Tuple.Create(false, $"{InstructionTypeName} - DataFeed must be less or equal to {m_studyControl.MaxDataStream}");
				return base.IsValid();
			}

			public override void StartCalc()
			{
				base.StartCalc();
				m_averageSimple = null;
				m_averageExponential = null;
				m_averageSuperSmoother = null;
				m_instrument = m_studyControl.BarsOfData(DataFeed);

				switch (MovingAverageType)
				{
					case EMovingAverageType.Simple:
						m_averageSimple = m_studyControl.AllocateSimpleAverage();
						m_averageSimple.Instrument = m_instrument;
						m_averageSimple.Length = Length;
						break;
					case EMovingAverageType.Exponential:
						m_averageExponential = m_studyControl.AllocateExponentialAverage();
						m_averageExponential.Instrument = m_instrument;
						m_averageExponential.Length = Length;
						break;
					case EMovingAverageType.SuperSmoother:
						m_averageSuperSmoother = m_studyControl.AllocateSuperSmoother();
						m_averageSuperSmoother.Instrument = m_instrument;
						m_averageSuperSmoother.Length = Length;
						break;
				}
			}

			public override void CalcBar()
			{
				if (m_instrument.CurrentBar < Length) return;

				if (Criteria == EEntryExitCriteria.Close)
				{
					if (m_studyControl.Bars.Status != EBarState.Close) return;
					if (m_studyControl.PositionSide > 0 && m_studyControl.Bars.Close[0] > exitPrice()) return;
					if (m_studyControl.PositionSide < 0 && m_studyControl.Bars.Close[0] < exitPrice()) return;
				}

				base.CalcBar();
			}

			public override double EstimateExitPrice(EEntryDirection direction, EEntryExitCriteria criteria)
			{
				return exitPrice();
			}

			protected override double exitPrice()
			{
				switch (MovingAverageType)
				{
					case EMovingAverageType.Simple:
						return m_averageSimple[0];
					case EMovingAverageType.Exponential:
						return m_averageExponential[0];
					case EMovingAverageType.SuperSmoother:
						return m_averageSuperSmoother[0];
				}

				//should never be reached
				trace(ETraceLevel.Error, $"exitPrice - could not determine exit price for moving averge of type {MovingAverageType}");
				return 0.0;
			}
		}

		internal class ExitOverextension : ExitMovingAverage
		{
			public double Percent { get; set; }
			public DateTime ActivationDateTime { get; set; }
			public double HardPercent { get; set; }
			public double HardExitPercent { get; set; }

			public virtual string HardOrderName
			{
				get
				{
					if (m_studyControl.PositionSide > 0)
					{
						if (m_orderHardLxPriced != null) return m_orderHardLxPriced.Info.Name + "Hrd" + m_orderPostfix;
						if (m_orderHardLxStpLmt != null) return m_orderHardLxStpLmt.Info.Name + "Hrd" + m_orderPostfix;
					}

					if (m_studyControl.PositionSide < 0)
					{
						if (m_orderHardSxPriced != null) return m_orderHardSxPriced.Info.Name + "Hrd" + m_orderPostfix;
						if (m_orderHardSxStpLmt != null) return m_orderHardSxStpLmt.Info.Name + "Hrd" + m_orderPostfix;
					}

					return string.Empty;
				}
			}

			protected IOrderPriced m_orderHardLxPriced;
			protected IOrderPriced m_orderHardSxPriced;
			protected IOrderStopLimit m_orderHardLxStpLmt;
			protected IOrderStopLimit m_orderHardSxStpLmt;

			public ExitOverextension(_TrendLine control) : base(control, "EOE")
			{
				Percent = 0.0;
				OrderType = EOrderType.Limit;
				ActivationDateTime = DateTime.MaxValue;
				HardPercent = 0.0;
				HardExitPercent = 1.0;
			}

			public override bool Parse(JProperty property)
			{
				string name = property.Name.ToLower();
				if (name == "percent") { Percent = property.Value.ToObject<double>(); return true; }
				if (name == "activationdatetime") { ActivationDateTime = property.Value.ToObject<DateTime>(); return true; }
				if (name == "hardpercent") { HardPercent = property.Value.ToObject<double>(); return true; }
				if (name == "hardexitpercent") { HardExitPercent = property.Value.ToObject<double>(); return true; }
				return base.Parse(property);
			}

			public override Tuple<bool, string> IsValid()
			{
				if (OrderType == EOrderType.Market || OrderType == EOrderType.Stop) return Tuple.Create(false, $"{InstructionTypeName} - Market/stop exit not supported, requires limit type orders");
				if (Percent <= 0.0 || Percent > 1.0) return Tuple.Create(false, $"{InstructionTypeName} - Percent must be between 0 and 1");
				if (HardPercent < 0.0) return Tuple.Create(false, $"{InstructionTypeName} - HardPercent must be 0 or positive");
				if (HardExitPercent <= 0.0 || HardExitPercent > 1.0) return Tuple.Create(false,$"{InstructionTypeName} - HardExitPercent must be greater than 0 and less or equal to 1.0");
				if (HardPercent != 0.0 && HardPercent <= Percent) return Tuple.Create(false, $"{InstructionTypeName} - HardPercent must be greater than Percent");
				return base.IsValid();
			}

			public override bool Active
			{
				get
				{
					if (!base.Active) return false;
					if (m_studyControl.Bars.Time[0] < ActivationDateTime) return false;
					return true;
				}
			}

			public override void StartCalc()
			{
				base.StartCalc();
				m_orderHardLxPriced = null;
				m_orderHardLxStpLmt = null;
				m_orderHardSxPriced = null;
				m_orderHardSxStpLmt = null;

				if (HardPercent != 0.0)
				{
					if (m_entry != null)
					{
						switch (OrderType)
						{
							case EOrderType.Stop:
								m_orderHardLxPriced = m_studyControl.AllocateLxStpFE();
								m_orderHardSxPriced = m_studyControl.AllocateSxStpFE();
								break;
							case EOrderType.Limit:
							case EOrderType.MarketLimit:
								m_orderHardLxPriced = m_studyControl.AllocateLxLmtFE();
								m_orderHardSxPriced = m_studyControl.AllocateSxLmtFE();
								break;
							case EOrderType.StopLimit:
							case EOrderType.MarketStopLimit:
								m_orderHardLxStpLmt = m_studyControl.AllocateLxStpLmtFE();
								m_orderHardSxStpLmt = m_studyControl.AllocateSxStpLmtFE();
								break;
						}
					}
					else
					{
						switch (OrderType)
						{
							case EOrderType.Stop:
								m_orderHardLxPriced = m_studyControl.AllocateLxStp();
								m_orderHardSxPriced = m_studyControl.AllocateSxStp();
								break;
							case EOrderType.Limit:
							case EOrderType.MarketLimit:
								m_orderHardLxPriced = m_studyControl.AllocateLxLmt();
								m_orderHardSxPriced = m_studyControl.AllocateSxLmt();
								break;
							case EOrderType.StopLimit:
							case EOrderType.MarketStopLimit:
								m_orderHardLxStpLmt = m_studyControl.AllocateLxStpLmt();
								m_orderHardSxStpLmt = m_studyControl.AllocateSxStpLmt();
								break;
						}
					}
				}
			}

			public override void CalcBar()
			{
				base.CalcBar();

				if (m_studyControl.PositionSide == 0) return;
				if (HardPercent == 0.0) return;
				if (m_studyControl.Bars.Time[0] > ValidUntil) return;

				double ma = base.exitPrice();
				if (ma == 0.0) return;

				bool trigger = false;
				double hardExitPrice = 0.0;

				if (HardPercent > 0)
				{
					if (m_studyControl.PositionSide > 0)
					{
						double longThreshold = ma * (1.0 + HardPercent);
						if (Criteria == EEntryExitCriteria.Close)
						{
							if (m_studyControl.Bars.Status == EBarState.Close && m_studyControl.Bars.Close[0] > longThreshold) trigger = true;
						}
						else
						{
							if (m_studyControl.Bars.High[0] > longThreshold) trigger = true;
						}
						hardExitPrice = longThreshold;
					}
					else
					{
						double shortThreshold = ma * (1.0 - HardPercent);
						if (Criteria == EEntryExitCriteria.Close)
						{
							if (m_studyControl.Bars.Status == EBarState.Close && m_studyControl.Bars.Close[0] < shortThreshold) trigger = true;
						}
						else
						{
							if (m_studyControl.Bars.Low[0] < shortThreshold) trigger = true;
						}
						hardExitPrice = shortThreshold;
					}
				}

				if (!trigger) return;
				if (hardExitPrice <= 0.0) { trace(ETraceLevel.Error, $"Hard exit price {hardExitPrice} is not valid"); return; }

				// Compute exit size using HardExitPercent
				int size = 0;
				if (m_entry != null && m_entry.IsLastPositionOpen)
				{
					size = HardExitPercent == 1.0 ? m_entry.LastPositionSize : (int)Math.Ceiling(m_entry.LastPositionSize * HardExitPercent);
					trace(ETraceLevel.Verbose, $"Hard exit id {Id} exiting {HardExitPercent} percent of entry id {m_entry.Id} that entered size {m_entry.LastPositionSize} resulting in {size} exit size");
				}
				else
				{
					int positionSize = currentOpenPositionSize();
					size = HardExitPercent == 1.0 ? positionSize : (int)Math.Ceiling(positionSize * HardExitPercent);
					trace(ETraceLevel.Verbose, $"Hard exit id {Id} exiting {HardExitPercent} percent of position size {positionSize} resulting in {size} exit size");
				}

				if (size == 0) { trace(ETraceLevel.Warning, $"Computed exit size is zero HardExitPercent {HardExitPercent} CurrentOpenPositionSize {currentOpenPositionSize()}"); return; }

				// Send hard orders using the dedicated m_orderHard* handles and HardOrderName
				if (m_studyControl.PositionSide > 0)
				{
					switch (OrderType)
					{
						case EOrderType.Limit:
							if (m_entry != null) m_orderHardLxPriced.SendFromEntry(HardOrderName, hardExitPrice, size, m_entry.OrderName);
							else m_orderHardLxPriced.Send(HardOrderName, hardExitPrice, size);
							break;
						case EOrderType.MarketLimit:
							double limitBid = m_studyControl.Bars.StatusLine.Bid;
							if (limitBid == 0.0) { trace(ETraceLevel.Error, $"Bid price is zero for long hard market limit order exiting, reverting to closing price"); limitBid = m_studyControl.Bars.Close[0]; }
							if (m_entry != null) m_orderHardLxPriced.SendFromEntry(HardOrderName, limitBid, size, m_entry.OrderName);
							else m_orderHardLxPriced.Send(HardOrderName, limitBid, size);
							break;
						case EOrderType.StopLimit:
							if (m_entry != null) m_orderHardLxStpLmt.SendFromEntry(HardOrderName, hardExitPrice, hardExitPrice, size, m_entry.OrderName);
							else m_orderHardLxStpLmt.Send(HardOrderName, hardExitPrice, hardExitPrice, size);
							break;
						case EOrderType.MarketStopLimit:
							double mlLimitBid = m_studyControl.Bars.StatusLine.Bid;
							if (mlLimitBid == 0.0) { trace(ETraceLevel.Error, $"Bid price is zero for long hard market stop-limit order exiting, reverting to closing price"); mlLimitBid = m_studyControl.Bars.Close[0]; }
							if (m_entry != null) m_orderHardLxStpLmt.SendFromEntry(HardOrderName, hardExitPrice, mlLimitBid, size, m_entry.OrderName);
							else m_orderHardLxStpLmt.Send(HardOrderName, hardExitPrice, mlLimitBid, size);
							break;
						default:
							trace(ETraceLevel.Error, $"Hard exit does not support order type {OrderType}");
							break;
					}
				}
				else
				{
					switch (OrderType)
					{
						case EOrderType.Limit:
							if (m_entry != null) m_orderHardSxPriced.SendFromEntry(HardOrderName, hardExitPrice, size, m_entry.OrderName);
							else m_orderHardSxPriced.Send(HardOrderName, hardExitPrice, size);
							break;
						case EOrderType.MarketLimit:
							double limitAsk = m_studyControl.Bars.StatusLine.Ask;
							if (limitAsk == 0.0) { trace(ETraceLevel.Error, $"Ask price is zero for short hard market limit order exiting, reverting to closing price"); limitAsk = m_studyControl.Bars.Close[0]; }
							if (m_entry != null) m_orderHardSxPriced.SendFromEntry(HardOrderName, limitAsk, size, m_entry.OrderName);
							else m_orderHardSxPriced.Send(HardOrderName, limitAsk, size);
							break;
						case EOrderType.StopLimit:
							if (m_entry != null) m_orderHardSxStpLmt.SendFromEntry(HardOrderName, hardExitPrice, hardExitPrice, size, m_entry.OrderName);
							else m_orderHardSxStpLmt.Send(HardOrderName, hardExitPrice, hardExitPrice, size);
							break;
						case EOrderType.MarketStopLimit:
							double mlLimitAsk = m_studyControl.Bars.StatusLine.Ask;
							if (mlLimitAsk == 0.0) { trace(ETraceLevel.Error, $"Ask price is zero for short hard market stop-limit order exiting, reverting to close"); mlLimitAsk = m_studyControl.Bars.Close[0]; }
							if (m_entry != null) m_orderHardSxStpLmt.SendFromEntry(HardOrderName, hardExitPrice, mlLimitAsk, size, m_entry.OrderName);
							else m_orderHardSxStpLmt.Send(HardOrderName, hardExitPrice, mlLimitAsk, size);
							break;
						default:
							trace(ETraceLevel.Error, $"Hard exit does not support order type {OrderType}");
							break;
					}
				}
			}

			protected override double exitPrice()
			{
				double ma = base.exitPrice();
				double percent = m_studyControl.PositionSide > 0 ? 1.0 + Percent : 1.0 - Percent;
				double result = ma * percent;
				if (result <= 0.0) trace(ETraceLevel.Error, $"Exit price {result} is not valid");
				return result;
			}
		}

		internal class ExitStopLoss : ExitPriced
		{
			public double LossPercent { get; set; }   //percentage of the entry price to exit
			public double LossPrice { get; set; }     //loss price above/below the entry price to exit
			public double Price { get; set; }         //explicit price to exit at (does not take into account entry price)

			public ExitStopLoss(_TrendLine control) : base(control, "ESL")
			{
				LossPercent = -1.0;
				LossPrice = -1.0;
				Price = -1.0;
			}

			public override bool Parse(JProperty property)
			{
				string name = property.Name.ToLower();
				if (name == "losspercent") { LossPercent = property.Value.ToObject<double>(); return true; }
				if (name == "lossprice") { LossPrice = property.Value.ToObject<double>(); return true; }
				if (name == "price") { Price = property.Value.ToObject<double>(); return true; }
				return base.Parse(property);
			}

			public override Tuple<bool, string> IsValid()
			{
				if (LossPercent == -1.0 && LossPrice == -1.0 && Price == -1.0) return Tuple.Create(false, $"{InstructionTypeName} - LossPercent, LossPrice or Price must be specified");
				if (LossPercent != -1.0 && (LossPercent <= 0.0 || LossPercent > 1.0)) return Tuple.Create(false, $"{InstructionTypeName} - LossPercent must be between 0 and 1");
				if (LossPrice != -1.0 && LossPrice <= 0) return Tuple.Create(false, $"{InstructionTypeName} - LossPrice must be a positive number (will be negated by strategy)");
				if (Price != -1.0 && Price <= 0) return Tuple.Create(false, $"{InstructionTypeName} - Price must be a positive number (will be negated by strategy)");
				return base.IsValid();
			}

			public override double EstimateExitPrice(EEntryDirection direction, EEntryExitCriteria criteria)
			{
				if (LossPercent != -1)
				{
					switch (direction)
					{
						case EEntryDirection.Long:
							switch (criteria)
							{
								case EEntryExitCriteria.Close:
									return m_studyControl.Bars.Close[0] * (1 - LossPercent);
								case EEntryExitCriteria.LowHigh:
									return m_studyControl.Bars.High[0] * (1 - LossPercent);
							}
							break;
						case EEntryDirection.Short:
							switch (criteria)
							{
								case EEntryExitCriteria.Close:
									return m_studyControl.Bars.Close[0] * (1 + LossPercent);
								case EEntryExitCriteria.LowHigh:
									return m_studyControl.Bars.Low[0] * (1 + LossPercent);
							}
							break;
					}
				}

				if (LossPrice != -1)
				{
					switch (direction)
					{
						case EEntryDirection.Long:
							switch (criteria)
							{
								case EEntryExitCriteria.Close:
									return m_studyControl.Bars.Close[0] - LossPrice;
								case EEntryExitCriteria.LowHigh:
									return m_studyControl.Bars.High[0] - LossPrice;
							}
							break;
						case EEntryDirection.Short:
							switch (criteria)
							{
								case EEntryExitCriteria.Close:
									return m_studyControl.Bars.Close[0] + LossPrice;
								case EEntryExitCriteria.LowHigh:
									return m_studyControl.Bars.Low[0] + LossPrice;
							}
							break;
					}
				}

				if (Price != -1) return Price;

				//should never be reached
				trace(ETraceLevel.Error, "Could not determine exit price");
				return 0.0;
			}

			protected override double exitPrice()
			{
				double averageEntryPrice = currentPositionAverageEntryPrice();
				if (LossPercent != -1.0) return m_studyControl.PositionSide > 0 ? averageEntryPrice - averageEntryPrice * LossPercent : averageEntryPrice + averageEntryPrice * LossPercent;
				if (LossPrice != -1.0) return m_studyControl.PositionSide > 0 ? averageEntryPrice - LossPrice : averageEntryPrice + LossPrice;
				return Price;
			}
		}

		internal class ExitProfit : ExitPriced
		{
			public double ProfitPercent { get; set; }   //percentage of the entry price to exit
			public double ProfitPrice { get; set; }     //profit price above/below the entry price to exit
			public double Price { get; set; }         //explicit price to exit at (does not take into account entry price)

			protected bool m_exitOrderFilled;

			public ExitProfit(_TrendLine control) : base(control, "EPT")
			{
				ProfitPercent = -1.0;
				ProfitPrice = -1.0;
				Price = -1.0;
				OrderType = EOrderType.Limit;
				m_exitOrderFilled = false;
			}

			public override bool Parse(JProperty property)
			{
				string name = property.Name.ToLower();
				if (name == "profitpercent") { ProfitPercent = property.Value.ToObject<double>(); return true; }
				if (name == "profitprice") { ProfitPrice = property.Value.ToObject<double>(); return true; }
				if (name == "price") { Price = property.Value.ToObject<double>(); return true; }
				return base.Parse(property);
			}

			public override Tuple<bool, string> IsValid()
			{
				if (OrderType == EOrderType.Stop) return Tuple.Create(false, $"{InstructionTypeName} - Stop exit not supported");
				if (ProfitPercent == -1.0 && ProfitPrice == -1.0 && Price == -1.0) return Tuple.Create(false, $"{InstructionTypeName} - ProfitPercent or ProfitPrice or Price must be specified");
				if (ProfitPercent != -1.0 && ProfitPercent <= 0.0) return Tuple.Create(false, $"{InstructionTypeName} - ProfitPercent must be a positive integer, e.g. 1.2 would mean 120% profit");
				return base.IsValid();
			}

			public override double EstimateExitPrice(EEntryDirection direction, EEntryExitCriteria criteria)
			{
				if (ProfitPrice != -1.0)
				{
					switch (direction)
					{
						case EEntryDirection.Long:
							switch (criteria)
							{
								case EEntryExitCriteria.Close:
									return m_studyControl.Bars.Close[0] + ProfitPrice;
								case EEntryExitCriteria.LowHigh:
									return m_studyControl.Bars.High[0] + ProfitPrice;
							}
							break;
						case EEntryDirection.Short:
							switch (criteria)
							{
								case EEntryExitCriteria.Close:
									return m_studyControl.Bars.Close[0] - ProfitPrice;
								case EEntryExitCriteria.LowHigh:
									return m_studyControl.Bars.Low[0] - ProfitPrice;
							}
							break;
					}
				}
				else if (ProfitPercent != -1.0)
				{
					switch (direction)
					{
						case EEntryDirection.Long:
							switch (criteria)
							{
								case EEntryExitCriteria.Close:
									return m_studyControl.Bars.Close[0] * (1 + ProfitPercent);
								case EEntryExitCriteria.LowHigh:
									return m_studyControl.Bars.High[0] * (1 + ProfitPercent);
							}
							break;
						case EEntryDirection.Short:
							switch (criteria)
							{
								case EEntryExitCriteria.Close:
									return m_studyControl.Bars.Close[0] * (1 - ProfitPercent);
								case EEntryExitCriteria.LowHigh:
									return m_studyControl.Bars.Low[0] * (1 - ProfitPercent);
							}
							break;
					}
				}

				if (Price != -1) return Price;

				//should never be reached
				trace(ETraceLevel.Error, "Could not determine exit price");
				return 0.0;
			}

			protected override double exitPrice()
			{
				double averageEntryPrice = currentPositionAverageEntryPrice();
				if (ProfitPrice != -1.0)
				{
					double exitPrice = m_studyControl.PositionSide > 0 ? averageEntryPrice + ProfitPrice : averageEntryPrice - ProfitPrice;
					return exitPrice > 0 ? exitPrice : 0;
				}

				if (ProfitPercent != -1.0)
					return m_studyControl.PositionSide > 0 ? averageEntryPrice * (1 + ProfitPercent) : averageEntryPrice * (1 - ProfitPercent);

				return Price;
			}

			public override void CalcBar()
			{
				if (m_studyControl.Environment.CalcReason == CalculationReason.OrderFilled && !m_exitOrderFilled)
				{
					int orderId = -1;
					if (m_orderLxMkt != null) orderId = m_orderLxMkt.ID;
					else if (m_orderSxMkt != null) orderId = m_orderSxMkt.ID;
					else if (m_orderLxPriced != null) orderId = m_orderLxPriced.ID;
					else if (m_orderSxPriced != null) orderId = m_orderSxPriced.ID;
					else if (m_orderLxStpLmt != null) orderId = m_orderLxStpLmt.ID;
					else if (m_orderSxStpLmt != null) orderId = m_orderSxStpLmt.ID;

					if (orderId == -1)
					{
						trace(ETraceLevel.Error, "No exit order found for exit profit calculation");
						return;
					}

					foreach (var item in m_studyControl.TradeManager.TradingData.Orders.Items)
					{
						if (item.OrderID == orderId)
						{
							m_exitOrderFilled = item.LeftContracts == 0;
							trace(ETraceLevel.Verbose, $"exitOrderFilled - OrderId {item.OrderID} - LeftContracts {item.LeftContracts} - FilledContracts {item.FilledContracts}");
							break;
						}
					}
				}

				if (m_studyControl.PositionSide == 0)
				{
					m_exitOrderFilled = false;
					return;
				}

				if (m_exitOrderFilled) return;

				base.CalcBar();
			}
		}

		/// <summary>
		/// Exit at the market close after the given date/time.
		/// </summary>
		internal class ExitDateTime : Exit
		{
			public DateTime DateTime { get; set; }

			private bool m_exitOrderFilled;

			public ExitDateTime(_TrendLine control) : base(control, "ED")
			{
				OrderType = EOrderType.Market;
				DateTime = DateTime.MaxValue;
				m_exitOrderFilled = false;
			}

			public override bool Parse(JProperty property)
			{
				string name = property.Name.ToLower();
				if (name == "datetime") { DateTime = property.Value.ToObject<DateTime>(); return true; }
				return base.Parse(property);
			}

			public override Tuple<bool, string> IsValid()
			{
				if (OrderType != EOrderType.Market) return Tuple.Create(false, $"{InstructionTypeName} - Exit only supports market orders");
				return base.IsValid();
			}

			public override void StartCalc()
			{
				base.StartCalc();
				m_exitOrderFilled = false;
			}

			public override void CalcBar()
			{
				base.CalcBar();
				if (m_studyControl.PositionSide == 0)
				{
					//reset exit order state when position goes flat
					m_exitOrderFilled = false;
					return;
				}

				if (m_studyControl.Bars.Time[0] > ValidUntil) return;
				if (m_studyControl.Bars.Time[0].Date != DateTime.Date) return;

				foreach (var item in m_studyControl.TradeManager.TradingData.Orders.Items)
				{
					if (item.OrderID == getOrderId())
					{
						m_exitOrderFilled = item.LeftContracts == 0;
						trace(ETraceLevel.Verbose, $"exitOrderFilled - OrderId {item.OrderID} - LeftContracts {item.LeftContracts} - FilledContracts {item.FilledContracts}");
						break;
					}
				}

				if (m_studyControl.Bars.Status == EBarState.Close && !m_exitOrderFilled)
				{
					trace(ETraceLevel.Verbose, $"currentDateTime {m_studyControl.Bars.Time[0]} - DateTime {DateTime} - exitOrderFilled {m_exitOrderFilled}");
					sendOrder();
				}
			}

			private int getOrderId()
			{
				if (m_studyControl.PositionSide > 0)
					return m_orderLxMkt.ID;
				else if (m_studyControl.PositionSide < 0)
					return m_orderSxMkt.ID;
				return -1;
			}

			public override double EstimateExitPrice(EEntryDirection direction, EEntryExitCriteria criteria)
			{
				return m_studyControl.Bars.Close[0];
			}
		}

		//TBD - Check whether this should also support moving the stop-loss if new positions are added to an existing position. This will
		//      need to introduce a new boolean parameter, e.g. AdjustStopLossOnNewPosition, to recompute the stop-loss if a new position
		//      is added to the existing position.
		internal class ExitLowHigh : ExitPriced
		{
			public static TimeSpan DEFAULT_MARKET_OPEN_TIME = new TimeSpan(9, 30, 0);
			public static TimeSpan DEFAULT_MARKET_CLOSE_TIME = new TimeSpan(16, 0, 0);
			public double BufferPrice { get; set; }
			public int Length { get; set; }
			private double m_stopLossPrice;

			public ExitLowHigh(_TrendLine control) : base(control, "ELH")
			{
				BufferPrice = 0.0;
			}

			public override bool Parse(JProperty property)
			{
				string name = property.Name.ToLower();
				if (name == "bufferprice") { BufferPrice = property.Value.ToObject<double>(); return true; }
				if (name == "length") { Length = property.Value.ToObject<int>(); return true; }
				return base.Parse(property);
			}

			public override Tuple<bool, string> IsValid()
			{
				if (BufferPrice < 0) return Tuple.Create(false, $"{InstructionTypeName} - BufferPrice must be greater than or equal to 0 (instruction will invert the sign if required)");
				if (Length < -1) return Tuple.Create(false, $"{InstructionTypeName} - Length must be greater than or equal to -1 (-1 = entry bar low/high, 0 = current day low/high, > 0 = specified days lookback");
				if (OrderType == EOrderType.Market) return Tuple.Create(false, $"{InstructionTypeName} - Market exit not supported");
				return base.IsValid();
			}

			public override void StartCalc()
			{
				base.StartCalc();
				m_stopLossPrice = -1.0;
			}

			public override void CalcBar()
			{
				if (m_studyControl.PositionSide == 0)
					m_stopLossPrice = -1.0;     //reset stop-loss price when we position went flat
				else if (m_studyControl.Environment.CalcReason == CalculationReason.Default &&
								 m_studyControl.Bars.Status == EBarState.Close &&
								 m_stopLossPrice == -1.0)   //only calculate stop-loss price on close bars otherwise we could set the value incorrectly on internal bar price lows
				{
					if (Length == -1)
					{
						if (m_studyControl.PositionSide > 0)
							m_stopLossPrice = m_studyControl.Bars.Low[0] - BufferPrice;
						else if (m_studyControl.PositionSide < 0)
							m_stopLossPrice = m_studyControl.Bars.High[0] + BufferPrice;
					}
					else
					{
						if (m_studyControl.PositionSide > 0)
							m_stopLossPrice = recentLow(Length).Item2 - BufferPrice;
						else if (m_studyControl.PositionSide < 0)
							m_stopLossPrice = recentHigh(Length).Item2 + BufferPrice;
					}
				}

				base.CalcBar();
			}

			public override double EstimateExitPrice(EEntryDirection direction, EEntryExitCriteria criteria /* ignored, we always use the low/high */)
			{
				switch (direction)
				{
					case EEntryDirection.Long:
						return recentLow(Length).Item2 - BufferPrice;
					case EEntryDirection.Short:
						return recentHigh(Length).Item2 + BufferPrice;
				}

				//should not be reached
				trace(ETraceLevel.Error, "Could not determine exit price");
				return 0.0;
			}

			protected override double exitPrice()
			{
				return m_stopLossPrice;
			}

			/// <summary>
			/// For low/high entry associated with an EntryLine instruction only make the low/high work on the exact timeframe of the
			/// entry line, this will enable us to use low/high exits for the entry day in conjunction with other exits that would manage
			/// the trade over longer timeframes, e.g. days and weeks.
			/// </summary>
			public override bool Active
			{
				get
				{
					if (!base.Active) return false;

					if (m_entry != null && m_entry is EntryLine entryLine &&
							(m_studyControl.Bars.Time[0] < entryLine.LineStartTime || m_studyControl.Bars.Time[0] > entryLine.LineEndTime))
						return false; //price move is no longer in the range of the specific entry line, disable associated high-low exit

					return true;
				}
			}
		}

		internal class ExitTrailingStop : ExitPriced
		{
			public enum ETrailingType { FixedAmount, Percentage, ATR }
			public ETrailingType TrailingType { get; set; }
			public EEntryExitCriteria Criteria { get; set; }
			public double ActivationProfitPercent { get; set; }
			public double ActivationProfitAmount { get; set; }
			public double TrailingValue { get; set; }
			public int AtrLength { get; set; }
			private double m_trailPrice;
			private PowerLanguage.Function._ATR m_atr;
			private bool m_active;

			public ExitTrailingStop(_TrendLine control) : base(control, "ETS")
			{
				Criteria = EEntryExitCriteria.Close;
				ActivationProfitPercent = 0.0;
				ActivationProfitAmount = 0.0;
				TrailingType = ETrailingType.FixedAmount;
				TrailingValue = 1.0;
				AtrLength = 14;
				m_trailPrice = 0.0;
				m_active = false;
			}

			public override bool Parse(JProperty property)
			{
				string name = property.Name.ToLower();
				if (name == "activationprofitpercent") { ActivationProfitPercent = property.Value.ToObject<double>(); return true; }
				if (name == "activationprofitamount") { ActivationProfitAmount = property.Value.ToObject<double>(); return true; }
				if (name == "trailingtype") { TrailingType = property.Value.ToObject<ETrailingType>(); return true; }
				if (name == "trailingvalue") { TrailingValue = property.Value.ToObject<double>(); return true; }
				if (name == "atrlength") { AtrLength = property.Value.ToObject<int>(); return true; }
				return base.Parse(property);
			}

			public override Tuple<bool, string> IsValid()
			{
				if (ActivationProfitPercent <= 0 && ActivationProfitAmount <= 0) return Tuple.Create(false, $"{this.GetType().Name} - ActivationProfitPercent or ActivationProfitAmount must be set to zero or a positive number");
				if (TrailingValue <= 0) return Tuple.Create(false, $"{this.GetType().Name} - TrailingValue must be positive");
				if (TrailingType == ETrailingType.Percentage && TrailingValue > 1.0) return Tuple.Create(false, $"{this.GetType().Name} - TrailingValue must be between 0 and 1 for percentage trailing");
				if (TrailingType == ETrailingType.ATR && AtrLength <= 0) return Tuple.Create(false, $"{this.GetType().Name} - AtrLength must be positive");
				return base.IsValid();
			}

			public override void StartCalc()
			{
				base.StartCalc();
				m_trailPrice = 0.0;
				m_active = false;
				if (TrailingType == ETrailingType.ATR)
				{
					m_atr = m_studyControl.AllocateAtr();
					m_atr.Instrument = m_studyControl.Bars;
					m_atr.Length = AtrLength;
				}
			}

			public override void CalcBar()
			{
				if (m_studyControl.PositionSide == 0)
				{
					m_trailPrice = 0.0;
					m_active = false;
				}
				else
				{
					double trailValue = TrailingValue;
					if (TrailingType == ETrailingType.ATR) trailValue = m_atr[0] * TrailingValue;
					else
						if (TrailingType == ETrailingType.Percentage) trailValue = currentPositionAverageEntryPrice() * TrailingValue;

					if (m_studyControl.PositionSide > 0)
					{
						double newTrail = m_studyControl.Bars.High[0] - trailValue;
						m_trailPrice = Math.Max(m_trailPrice, newTrail);
					}
					else if (m_studyControl.PositionSide < 0)
					{
						double newTrail = m_studyControl.Bars.Low[0] + trailValue;
						m_trailPrice = m_trailPrice == 0.0 ? newTrail : Math.Min(m_trailPrice, newTrail);
					}
				}

				base.CalcBar();
			}

			public override double EstimateExitPrice(EEntryDirection direction, EEntryExitCriteria criteria)
			{
				double price;
				if (criteria == EEntryExitCriteria.Close)
					price = m_studyControl.Bars.Close[0];
				else
					price = direction == EEntryDirection.Long ? m_studyControl.Bars.High[0] : m_studyControl.Bars.Low[0];

				double trailValue = TrailingValue;
				if (TrailingType == ETrailingType.ATR)
					trailValue = m_atr[0] * TrailingValue;
				else if (TrailingType == ETrailingType.Percentage)
					trailValue = price * TrailingValue;

				return direction == EEntryDirection.Long ? price - trailValue : price + trailValue;
			}

			protected override double exitPrice()
			{
				return m_trailPrice;
			}

			public override bool Active
			{
				get
				{
					// Update activation state if it was not activated before
					if (!m_active)
					{
						double entryPrice = currentPositionAverageEntryPrice();
						double activationPrice = entryPrice;
						if (ActivationProfitAmount > 0)
							activationPrice = m_studyControl.PositionSide > 0 ? entryPrice + ActivationProfitAmount : entryPrice - ActivationProfitAmount;
						else
							activationPrice = m_studyControl.PositionSide > 0 ? entryPrice * (1.0 + ActivationProfitPercent) : entryPrice * (1.0 - ActivationProfitPercent);

						if (Criteria == EEntryExitCriteria.Close)
							m_active = m_studyControl.PositionSide > 0 ? m_studyControl.Bars.Close[0] >= activationPrice : m_studyControl.Bars.Close[0] <= activationPrice;
						else
							m_active = m_studyControl.PositionSide > 0 ? m_studyControl.Bars.High[0] >= activationPrice : m_studyControl.Bars.Low[0] <= activationPrice;
						trace(ETraceLevel.Verbose, $"Active state - entryPrice {entryPrice} - activationPrice {activationPrice} - active {m_active} - activationProfitAmount {ActivationProfitAmount} - activationProfitPercent {ActivationProfitPercent}");
					}

					return base.Active && m_active;
				}
			}
		}

		internal class ExitBreakeven : Instruction
		{
			public override string OrderName
			{
				get
				{
					if (m_studyControl.PositionSide > 0) return m_orderLxStp.Info.Name + m_orderPostfix;
					if (m_studyControl.PositionSide < 0) return m_orderSxStp.Info.Name + m_orderPostfix;
					trace(ETraceLevel.Error, "ExitBreakeven - No position found, cannot determine order name");
					return string.Empty; // No position, no order name
				}
			}

			public double ProfitPercent { get; set; }
			public double ProfitAmount { get; set; }
			protected IOrderPriced m_orderLxStp;
			protected IOrderPriced m_orderSxStp;
			protected bool m_breakEvenActive;
			private bool m_idSupplied;
			private string m_orderPostfix;

			public ExitBreakeven(_TrendLine control) : base(control)
			{
				ProfitPercent = 0.0;
				ProfitAmount = 0.0;
				m_breakEvenActive = false;
				m_idSupplied = false;
				m_orderPostfix = string.Empty;
			}

			public override bool Parse(JProperty property)
			{
				string name = property.Name.ToLower();
				if (name == "id") m_idSupplied = true;
				if (name == "profitpercent") { ProfitPercent = property.Value.ToObject<double>(); return true; }
				if (name == "profitamount") { ProfitAmount = property.Value.ToObject<double>(); return true; }
				return base.Parse(property);
			}

			public override Tuple<bool, string> IsValid()
			{
				if (ProfitPercent <= 0 && ProfitAmount <= 0) return Tuple.Create(false, $"{this.GetType().Name} - ProfitPercent or ProfitPrice must be set to zero or a positive number");
				if (ProfitPercent > 1) return Tuple.Create(false, $"{this.GetType().Name} - ProfitPercent must be between 0 and 1");
				return base.IsValid();
			}

			public override bool Active
			{
				get { return m_studyControl.PositionSide != 0; }
			}

			public override void StartCalc()
			{
				base.StartCalc();
				m_breakEvenActive = false;
				m_orderLxStp = m_studyControl.AllocateLxStp();
				m_orderSxStp = m_studyControl.AllocateSxStp();
				if (m_idSupplied) m_orderPostfix = Id.ToUpper();
			}

			public override void CalcBar()
			{
				base.CalcBar();
				if (m_studyControl.PositionSide == 0)
				{
					m_breakEvenActive = false;
					return;
				}

				//RB-57: the breakeven stop is re-sent on every calculation while in the position (it used to be sent only on CalcReason.Default, so an
				//       order-filled or intrabar recalculation did not re-send it and MultiCharts cancelled it).
				if (!m_breakEvenActive)
				{
					double profit = breakEvenTrigger((int)Math.Abs(m_studyControl.StrategyInfo.MarketPosition), m_studyControl.StrategyInfo.AvgEntryPrice, ProfitPercent, ProfitAmount, m_studyControl.Bars.Info.BigPointValue);

					if (m_studyControl.CurrentPosition.OpenProfit > profit)
					{
						trace(ETraceLevel.Verbose, $"Breakeven activated at avgEntryPrice {m_studyControl.StrategyInfo.AvgEntryPrice} with profit {profit}");
						m_breakEvenActive = true;
					}
				}

				if (m_breakEvenActive)
				{
					if (m_studyControl.PositionSide > 0)
						m_orderLxStp.Send(m_studyControl.StrategyInfo.AvgEntryPrice, m_studyControl.StrategyInfo.MarketPosition);
					else
						m_orderSxStp.Send(m_studyControl.StrategyInfo.AvgEntryPrice, (int)Math.Abs(m_studyControl.StrategyInfo.MarketPosition));
				}
			}

			protected override void sendOrder(double price = 0)
			{
				throw new NotImplementedException();
			}

			protected override void cancelOrder()
			{
				throw new NotImplementedException();
			}

			// <rb-pure> RB-58 (tests/RootStrategyTests extracts this region)
			/// <summary>Open profit (currency) the position needs before the breakeven stop is armed. A percent is a fraction of the entry price, so it is
			/// multiplied by the point value (BigPointValue): OpenProfit is currency and qty x price x percent was in price units (wrong on futures).
			/// ProfitAmount is dollars per contract (qty × ProfitAmount, no BigPointValue). The percent wins when both are set.</summary>
			public static double breakEvenTrigger(int qty, double avgEntryPrice, double profitPercent, double profitAmount, double bigPointValue)
			{
				if (profitPercent > 0) return qty * avgEntryPrice * profitPercent * bigPointValue;
				return qty * profitAmount;
			}
			// </rb-pure>
		}

		/// <summary>
		/// InstructionFactory used to create instructions based on some specific instruction name and associated type.
		/// </summary>
		internal static class InstructionFactory
		{
			private static readonly Dictionary<string, Func<_TrendLine, Instruction>> m_instructionCreators = new Dictionary<string, Func<_TrendLine, Instruction>>
			{
					{ "entryline", control => new _TrendLine.EntryLine(control) },
					{ "exitline", control => new _TrendLine.ExitLine(control) },
					{ "exitmovingaverage", control => new _TrendLine.ExitMovingAverage(control) },
					{ "exitoverextension", control => new _TrendLine.ExitOverextension(control) },
					{ "exitstoploss", control => new _TrendLine.ExitStopLoss(control) },
					{ "exitprofit", control => new _TrendLine.ExitProfit(control) },
					{ "exitdatetime", control => new _TrendLine.ExitDateTime(control) },
					{ "exitlowhigh", control => new _TrendLine.ExitLowHigh(control) },
					{ "exittrailingstop", control => new _TrendLine.ExitTrailingStop(control) },
					{ "exitbreakeven", control => new _TrendLine.ExitBreakeven(control) },
			};

			public static Instruction CreateInstruction(string type, _TrendLine control)
			{
				Func<_TrendLine, Instruction> creator;
				if (m_instructionCreators.TryGetValue(type.ToLower(), out creator))
					return creator(control);
				throw new ArgumentException($"Unsupported instruction type: {type}");
			}
		}

		//inputs
		[Input] public string Entry1 { get; set; }
		[Input] public string Entry2 { get; set; }
		[Input] public string Entry3 { get; set; }
		[Input] public string Entry4 { get; set; }
		[Input] public string Entry5 { get; set; }
		[Input] public string Entry6 { get; set; }
		[Input] public string Entry7 { get; set; }
		[Input] public string Entry8 { get; set; }
		[Input] public string Entry9 { get; set; }
		[Input] public string Entry10 { get; set; }
		[Input] public string Entry11 { get; set; }
		[Input] public string Entry12 { get; set; }
		[Input] public string Entry13 { get; set; }
		[Input] public string Entry14 { get; set; }
		[Input] public string Entry15 { get; set; }
		[Input] public string Entry16 { get; set; }
		[Input] public string Entry17 { get; set; }
		[Input] public string Entry18 { get; set; }
		[Input] public string Entry19 { get; set; }
		[Input] public string Entry20 { get; set; }
		[Input] public string Exit1 { get; set; }
		[Input] public string Exit2 { get; set; }
		[Input] public string Exit3 { get; set; }
		[Input] public string Exit4 { get; set; }
		[Input] public string Exit5 { get; set; }
		[Input] public string Exit6 { get; set; }
		[Input] public string Exit7 { get; set; }
		[Input] public string Exit8 { get; set; }
		[Input] public string Exit9 { get; set; }
		[Input] public string Exit10 { get; set; }
		[Input] public string Exit11 { get; set; }
		[Input] public string Exit12 { get; set; }
		[Input] public string Exit13 { get; set; }
		[Input] public string Exit14 { get; set; }
		[Input] public string Exit15 { get; set; }
		[Input] public string Exit16 { get; set; }
		[Input] public string Exit17 { get; set; }
		[Input] public string Exit18 { get; set; }
		[Input] public string Exit19 { get; set; }
		[Input] public string Exit20 { get; set; }
		[Input] public string Other { get; set; } //comma separated list of other instructions
		public override ETraceLevel TraceLevel { get; set; }    //hide base class TraceLevel so we can override it to verbose and control tracing on an instruction level

		//properties
		internal List<Instruction> Instructions { get; private set; }

		//attributes
		private List<IOrderMarket> m_leMrk;
		private int m_leMrkAllocated;
		private List<IOrderMarket> m_seMrk;
		private int m_seMrkAllocated;
		private List<IOrderPriced> m_leStp;
		private int m_leStpAllocated;
		private List<IOrderPriced> m_seStp;
		private int m_seStpAllocated;
		private List<IOrderPriced> m_leLmt;
		private int m_leLmtAllocated;
		private List<IOrderPriced> m_seLmt;
		private int m_seLmtAllocated;
		private List<IOrderStopLimit> m_leStpLmt;
		private int m_leStpLmtAllocated;
		private List<IOrderStopLimit> m_seStpLmt;
		private int m_seStpLmtAllocated;

		//total position orders
		private List<IOrderMarket> m_lxMrk;
		private int m_lxMrkAllocated;
		private List<IOrderMarket> m_sxMrk;
		private int m_sxMrkAllocated;
		private List<IOrderPriced> m_lxStp;
		private int m_lxStpAllocated;
		private List<IOrderPriced> m_sxStp;
		private int m_sxStpAllocated;
		private List<IOrderPriced> m_lxLmt;
		private int m_lxLmtAllocated;
		private List<IOrderPriced> m_sxLmt;
		private int m_sxLmtAllocated;
		private List<IOrderStopLimit> m_lxStpLmt;
		private int m_lxStpLmtAllocated;
		private List<IOrderStopLimit> m_sxStpLmt;
		private int m_sxStpLmtAllocated;

		//from-entry position orders
		private List<IOrderMarket> m_lxMrkFE;
		private int m_lxMrkAllocatedFE;
		private List<IOrderMarket> m_sxMrkFE;
		private int m_sxMrkAllocatedFE;
		private List<IOrderPriced> m_lxStpFE;
		private int m_lxStpAllocatedFE;
		private List<IOrderPriced> m_sxStpFE;
		private int m_sxStpAllocatedFE;
		private List<IOrderPriced> m_lxLmtFE;
		private int m_lxLmtAllocatedFE;
		private List<IOrderPriced> m_sxLmtFE;
		private int m_sxLmtAllocatedFE;
		private List<IOrderStopLimit> m_lxStpLmtFE;
		private int m_lxStpLmtAllocatedFE;
		private List<IOrderStopLimit> m_sxStpLmtFE;
		private int m_sxStpLmtAllocatedFE;

		private List<PowerLanguage.Function._AverageSimple> m_averageSimple;
		private int m_averageSimpleAllocated;
		private List<PowerLanguage.Function._AverageExponential> m_averageExponential;
		private int m_averageExponentialAllocated;
		private List<PowerLanguage.Function._SuperSmoother> m_averageSuperSmoothers;
		private int m_averageSuperSmoothersAllocated;
		private List<PowerLanguage.Function._ATR> m_atr;
		private int m_atrAllocated;
		private List<PowerLanguage.Function._VolumePercentile> m_volumePercentile;
		private int m_volumePercentileAllocated;
		private readonly List<KeyValuePair<ETraceLevel, string>> m_deferredTraces = new List<KeyValuePair<ETraceLevel, string>>();

		//interface methods
		public _TrendLine(object _ctx) : base(_ctx) { }

		protected override void Create()
		{
			base.Create();
			TraceLevel = ETraceLevel.None;
			createOrders();
			createIndicators();
			Instructions = new List<Instruction>();
			setInputDefaults();
		}

		protected override void StartCalc()
		{
			base.StartCalc();
			m_deferredTraces.Clear();
			base.TraceLevel = TraceLevel = ETraceLevel.Verbose;  // log everything when trace is called, tracing level is overridden in the Instruction base class above
			resetOrders();
			resetIndicators();
			parseInstructions();
			foreach (var instruction in Instructions) instruction.StartCalc();
			validateInstructions();
		}

		/// <summary>#176: always queue. StartCalc must not write: even when Bars.Time[0] is already set, off-thread trace()
		/// stamps 0001-01-01 and symbol '?'. flushDeferredTraces writes on the first stamped CalcBar, after RUN (base.CalcBar).</summary>
		internal void noteInstructionTrace(ETraceLevel level, string message)
		{
			m_deferredTraces.Add(new KeyValuePair<ETraceLevel, string>(level, message));
		}

		private void flushDeferredTraces()
		{
			if (m_deferredTraces.Count == 0) return;
			if (!traceStampReady()) return;
			foreach (KeyValuePair<ETraceLevel, string> line in m_deferredTraces)
				trace(line.Key, line.Value);
			m_deferredTraces.Clear();
		}

		protected override void StopCalc()
		{
			foreach (var instruction in Instructions) instruction.StopCalc();
			base.StopCalc();
		}

		protected override void CalcBar()
		{
			base.CalcBar();
			flushDeferredTraces();   // #176: missing-trendline Warning now has a real bar stamp and symbol
			evaluateIndicators();
			foreach (var instruction in Instructions)
				if (!instruction.Inert) instruction.CalcBar();
		}

		public IOrderMarket AllocateLeMrk()
		{
			if (m_leMrkAllocated >= m_leMrk.Count) throw new InvalidOperationException("No more Long Market entry orders available");
			IOrderMarket result = m_leMrk[m_leMrkAllocated];
			m_leMrkAllocated++;
			return result;
		}

		public IOrderMarket AllocateSeMrk()
		{
			if (m_seMrkAllocated >= m_seMrk.Count) throw new InvalidOperationException("No more Short Market entry orders available");
			IOrderMarket result = m_seMrk[m_seMrkAllocated];
			m_seMrkAllocated++;
			return result;
		}

		public IOrderPriced AllocateLeStp()
		{
			if (m_leStpAllocated >= m_leStp.Count) throw new InvalidOperationException("No more Long Stop orders available");
			IOrderPriced result = m_leStp[m_leStpAllocated];
			m_leStpAllocated++;
			return result;
		}

		public IOrderPriced AllocateSeStp()
		{
			if (m_seStpAllocated >= m_seStp.Count) throw new InvalidOperationException("No more Short Stop orders available");
			IOrderPriced result = m_seStp[m_seStpAllocated];
			m_seStpAllocated++;
			return result;
		}

		public IOrderPriced AllocateLeLmt()
		{
			if (m_leLmtAllocated >= m_leLmt.Count) throw new InvalidOperationException("No more Long Limit orders available");
			IOrderPriced result = m_leLmt[m_leLmtAllocated];
			m_leLmtAllocated++;
			return result;
		}

		public IOrderPriced AllocateSeLmt()
		{
			if (m_seLmtAllocated >= m_seLmt.Count) throw new InvalidOperationException("No more Short Limit orders available");
			IOrderPriced result = m_seLmt[m_seLmtAllocated];
			m_seLmtAllocated++;
			return result;
		}

		public IOrderStopLimit AllocateLeStpLmt()
		{
			if (m_leStpLmtAllocated >= m_leStpLmt.Count) throw new InvalidOperationException("No more Long Stop Limit orders available");
			IOrderStopLimit result = m_leStpLmt[m_leStpLmtAllocated];
			m_leStpLmtAllocated++;
			return result;
		}

		public IOrderStopLimit AllocateSeStpLmt()
		{
			if (m_seStpLmtAllocated >= m_seStpLmt.Count) throw new InvalidOperationException("No more Short Stop Limit orders available");
			IOrderStopLimit result = m_seStpLmt[m_seStpLmtAllocated];
			m_seStpLmtAllocated++;
			return result;
		}

		public IOrderMarket AllocateLxMrk()
		{
			if (m_lxMrkAllocated >= m_lxMrk.Count) throw new InvalidOperationException("No more Long Market exit orders available");
			IOrderMarket result = m_lxMrk[m_lxMrkAllocated];
			m_lxMrkAllocated++;
			return result;
		}

		public IOrderMarket AllocateSxMrk()
		{
			if (m_sxMrkAllocated >= m_sxMrk.Count) throw new InvalidOperationException("No more Short Market exit orders available");
			IOrderMarket result = m_sxMrk[m_sxMrkAllocated];
			m_sxMrkAllocated++;
			return result;
		}

		public IOrderPriced AllocateLxStp()
		{
			if (m_lxStpAllocated >= m_lxStp.Count) throw new InvalidOperationException("No more Long Exit Stop orders available");
			IOrderPriced result = m_lxStp[m_lxStpAllocated];
			m_lxStpAllocated++;
			return result;
		}

		public IOrderPriced AllocateSxStp()
		{
			if (m_sxStpAllocated >= m_sxStp.Count) throw new InvalidOperationException("No more Short Exit Stop orders available");
			IOrderPriced result = m_sxStp[m_sxStpAllocated];
			m_sxStpAllocated++;
			return result;
		}

		public IOrderPriced AllocateLxLmt()
		{
			if (m_lxLmtAllocated >= m_lxLmt.Count) throw new InvalidOperationException("No more Long Exit Limit orders available");
			IOrderPriced result = m_lxLmt[m_lxLmtAllocated];
			m_lxLmtAllocated++;
			return result;
		}

		public IOrderPriced AllocateSxLmt()
		{
			if (m_sxLmtAllocated >= m_sxLmt.Count) throw new InvalidOperationException("No more Short Exit Limit orders available");
			IOrderPriced result = m_sxLmt[m_sxLmtAllocated];
			m_sxLmtAllocated++;
			return result;
		}

		public IOrderStopLimit AllocateLxStpLmt()
		{
			if (m_lxStpLmtAllocated >= m_lxStpLmt.Count) throw new InvalidOperationException("No more Long Exit Stop Limit orders available");
			IOrderStopLimit result = m_lxStpLmt[m_lxStpLmtAllocated];
			m_lxStpLmtAllocated++;
			return result;
		}

		public IOrderStopLimit AllocateSxStpLmt()
		{
			if (m_sxStpLmtAllocated >= m_sxStpLmt.Count) throw new InvalidOperationException("No more Short Exit Stop Limit orders available");
			IOrderStopLimit result = m_sxStpLmt[m_sxStpLmtAllocated];
			m_sxStpLmtAllocated++;
			return result;
		}


		public IOrderMarket AllocateLxMrkFE()
		{
			if (m_lxMrkAllocatedFE >= m_lxMrkFE.Count) throw new InvalidOperationException("No more Long Market (from entry) exit orders available");
			IOrderMarket result = m_lxMrkFE[m_lxMrkAllocatedFE];
			m_lxMrkAllocatedFE++;
			return result;
		}

		public IOrderMarket AllocateSxMrkFE()
		{
			if (m_sxMrkAllocatedFE >= m_sxMrkFE.Count) throw new InvalidOperationException("No more Short Market (from entry) exit orders available");
			IOrderMarket result = m_sxMrkFE[m_sxMrkAllocatedFE];
			m_sxMrkAllocatedFE++;
			return result;
		}

		public IOrderPriced AllocateLxStpFE()
		{
			if (m_lxStpAllocatedFE >= m_lxStpFE.Count) throw new InvalidOperationException("No more Long Exit (from entry) Stop orders available");
			IOrderPriced result = m_lxStpFE[m_lxStpAllocatedFE];
			m_lxStpAllocatedFE++;
			return result;
		}

		public IOrderPriced AllocateSxStpFE()
		{
			if (m_sxStpAllocatedFE >= m_sxStpFE.Count) throw new InvalidOperationException("No more Short Exit (from entry) Stop orders available");
			IOrderPriced result = m_sxStpFE[m_sxStpAllocatedFE];
			m_sxStpAllocatedFE++;
			return result;
		}

		public IOrderPriced AllocateLxLmtFE()
		{
			if (m_lxLmtAllocatedFE >= m_lxLmtFE.Count) throw new InvalidOperationException("No more Long Exit (from entry) Limit orders available");
			IOrderPriced result = m_lxLmtFE[m_lxLmtAllocatedFE];
			m_lxLmtAllocatedFE++;
			return result;
		}

		public IOrderPriced AllocateSxLmtFE()
		{
			if (m_sxLmtAllocatedFE >= m_sxLmtFE.Count) throw new InvalidOperationException("No more Short Exit (from entry) Limit orders available");
			IOrderPriced result = m_sxLmtFE[m_sxLmtAllocatedFE];
			m_sxLmtAllocatedFE++;
			return result;
		}

		public IOrderStopLimit AllocateLxStpLmtFE()
		{
			if (m_lxStpLmtAllocatedFE >= m_lxStpLmtFE.Count) throw new InvalidOperationException("No more Long Exit (from entry) Stop Limit orders available");
			IOrderStopLimit result = m_lxStpLmtFE[m_lxStpLmtAllocatedFE];
			m_lxStpLmtAllocatedFE++;
			return result;
		}

		public IOrderStopLimit AllocateSxStpLmtFE()
		{
			if (m_sxStpLmtAllocatedFE >= m_sxStpLmtFE.Count) throw new InvalidOperationException("No more Short Exit (from entry) Stop Limit orders available");
			IOrderStopLimit result = m_sxStpLmtFE[m_sxStpLmtAllocatedFE];
			m_sxStpLmtAllocatedFE++;
			return result;
		}

		public PowerLanguage.Function._AverageSimple AllocateSimpleAverage()
		{
			if (m_averageSimpleAllocated >= m_averageSimple.Count) throw new InvalidOperationException("No more Simple Moving Averages available");
			PowerLanguage.Function._AverageSimple result = m_averageSimple[m_averageSimpleAllocated];
			m_averageSimpleAllocated++;
			return result;
		}

		public PowerLanguage.Function._AverageExponential AllocateExponentialAverage()
		{
			if (m_averageExponentialAllocated >= m_averageExponential.Count) throw new InvalidOperationException("No more Exponential Moving Averages available");
			PowerLanguage.Function._AverageExponential result = m_averageExponential[m_averageExponentialAllocated];
			m_averageExponentialAllocated++;
			return result;
		}

		public PowerLanguage.Function._SuperSmoother AllocateSuperSmoother()
		{
			if (m_averageSuperSmoothersAllocated >= m_averageSuperSmoothers.Count) throw new InvalidOperationException("No more Super Smoothers available");
			PowerLanguage.Function._SuperSmoother result = m_averageSuperSmoothers[m_averageSuperSmoothersAllocated];
			m_averageSuperSmoothersAllocated++;
			return result;
		}

		public PowerLanguage.Function._ATR AllocateAtr()
		{
			if (m_atrAllocated >= m_atr.Count) throw new InvalidOperationException("No more ATRs available");
			PowerLanguage.Function._ATR result = m_atr[m_atrAllocated];
			m_atrAllocated++;
			return result;
		}

		public PowerLanguage.Function._VolumePercentile AllocateVolumePercentile()
		{
			if (m_volumePercentileAllocated >= m_volumePercentile.Count) throw new InvalidOperationException("No more Volume with SDs available");
			PowerLanguage.Function._VolumePercentile result = m_volumePercentile[m_volumePercentileAllocated];
			m_volumePercentileAllocated++;
			return result;
		}

		//methods
		private void createOrders()
		{
			m_leMrk = new List<IOrderMarket>();
			m_seMrk = new List<IOrderMarket>();
			m_leStp = new List<IOrderPriced>();
			m_seStp = new List<IOrderPriced>();
			m_leLmt = new List<IOrderPriced>();
			m_seLmt = new List<IOrderPriced>();
			m_leStpLmt = new List<IOrderStopLimit>();
			m_seStpLmt = new List<IOrderStopLimit>();

			m_lxMrk = new List<IOrderMarket>();
			m_sxMrk = new List<IOrderMarket>();
			m_lxStp = new List<IOrderPriced>();
			m_sxStp = new List<IOrderPriced>();
			m_lxLmt = new List<IOrderPriced>();
			m_sxLmt = new List<IOrderPriced>();
			m_lxStpLmt = new List<IOrderStopLimit>();
			m_sxStpLmt = new List<IOrderStopLimit>();

			m_lxMrkFE = new List<IOrderMarket>();
			m_sxMrkFE = new List<IOrderMarket>();
			m_lxStpFE = new List<IOrderPriced>();
			m_sxStpFE = new List<IOrderPriced>();
			m_lxLmtFE = new List<IOrderPriced>();
			m_sxLmtFE = new List<IOrderPriced>();
			m_lxStpLmtFE = new List<IOrderStopLimit>();
			m_sxStpLmtFE = new List<IOrderStopLimit>();

			//NOTE: All orders require explicit position sizes to exit, so if you have orders not being filled at expected prices it's
			//      most likely because the position size is not set.
			for (int i = 0; i < MAX_ORDERS_BY_TYPE; i++)
			{
				m_leMrk.Add(OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "LEMrk" + i, EOrderAction.Buy)));
				m_seMrk.Add(OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "SEMrk" + i, EOrderAction.SellShort)));
				m_leStp.Add(OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "LEStp" + i, EOrderAction.Buy)));
				m_seStp.Add(OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "SEStp" + i, EOrderAction.SellShort)));
				m_leLmt.Add(OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, "LELmt" + i, EOrderAction.Buy)));
				m_seLmt.Add(OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, "SELmt" + i, EOrderAction.SellShort)));
				m_leStpLmt.Add(OrderCreator.StopLimit(new SOrderParameters(Contracts.UserSpecified, "LEStpLmt" + i, EOrderAction.Buy)));
				m_seStpLmt.Add(OrderCreator.StopLimit(new SOrderParameters(Contracts.UserSpecified, "SEStpLmt" + i, EOrderAction.SellShort)));

				m_lxMrk.Add(OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "LXMrk" + i, EOrderAction.Sell, OrderExit.Total)));
				m_sxMrk.Add(OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "SXMrk" + i, EOrderAction.BuyToCover, OrderExit.Total)));
				m_lxStp.Add(OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "LXStp" + i, EOrderAction.Sell, OrderExit.Total)));
				m_sxStp.Add(OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "SXStp" + i, EOrderAction.BuyToCover, OrderExit.Total)));
				m_lxLmt.Add(OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, "LXLmt" + i, EOrderAction.Sell, OrderExit.Total)));
				m_sxLmt.Add(OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, "SXLmt" + i, EOrderAction.BuyToCover, OrderExit.Total)));
				m_lxStpLmt.Add(OrderCreator.StopLimit(new SOrderParameters(Contracts.UserSpecified, "LXStpLmt" + i, EOrderAction.Sell, OrderExit.Total)));
				m_sxStpLmt.Add(OrderCreator.StopLimit(new SOrderParameters(Contracts.UserSpecified, "SXStpLmt" + i, EOrderAction.BuyToCover, OrderExit.Total)));

				m_lxMrkFE.Add(OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "LXMrkFE" + i, EOrderAction.Sell, OrderExit.FromEntry())));
				m_sxMrkFE.Add(OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, "SXMrkFE" + i, EOrderAction.BuyToCover, OrderExit.FromEntry())));
				m_lxStpFE.Add(OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "LXStpFE" + i, EOrderAction.Sell, OrderExit.FromEntry())));
				m_sxStpFE.Add(OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, "SXStpFE" + i, EOrderAction.BuyToCover, OrderExit.FromEntry())));
				m_lxLmtFE.Add(OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, "LXLmtFE" + i, EOrderAction.Sell, OrderExit.FromEntry())));
				m_sxLmtFE.Add(OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, "SXLmtFE" + i, EOrderAction.BuyToCover, OrderExit.FromEntry())));
				m_lxStpLmtFE.Add(OrderCreator.StopLimit(new SOrderParameters(Contracts.UserSpecified, "LXStpLmtFE" + i, EOrderAction.Sell, OrderExit.FromEntry())));
				m_sxStpLmtFE.Add(OrderCreator.StopLimit(new SOrderParameters(Contracts.UserSpecified, "SXStpLmtFE" + i, EOrderAction.BuyToCover, OrderExit.FromEntry())));
			}
		}

		private void createIndicators()
		{
			m_averageSimple = new List<PowerLanguage.Function._AverageSimple>();
			m_averageExponential = new List<PowerLanguage.Function._AverageExponential>();
			m_averageSuperSmoothers = new List<PowerLanguage.Function._SuperSmoother>();
			m_atr = new List<PowerLanguage.Function._ATR>();
			m_volumePercentile = new List<PowerLanguage.Function._VolumePercentile>();

			for (int i = 0; i < MAX_MOVINGAVERAGES; i++)
			{
				m_averageSimple.Add(new PowerLanguage.Function._AverageSimple(this));
				m_averageExponential.Add(new PowerLanguage.Function._AverageExponential(this));
				m_averageSuperSmoothers.Add(new PowerLanguage.Function._SuperSmoother(this));
			}

			for (int i = 0; i < MAX_ATR; i++)
				m_atr.Add(new PowerLanguage.Function._ATR(this));

			for (int i = 0; i < MAX_VOLUME_PERCENTILE; i++)
				m_volumePercentile.Add(new PowerLanguage.Function._VolumePercentile(this));
		}

		private void setInputDefaults() {
			Entry1 = DEFAULT_ENTRY1;			
			Entry2 = DEFAULT_ENTRY2;
			Entry3 = DEFAULT_ENTRY3;
			Entry4 = DEFAULT_ENTRY4;
			Entry5 = DEFAULT_ENTRY5;
			Entry6 = DEFAULT_ENTRY6;
			Entry7 = DEFAULT_ENTRY7;
			Entry8 = DEFAULT_ENTRY8;
			Entry9 = DEFAULT_ENTRY9;
			Entry10 = DEFAULT_ENTRY10;
			Entry11 = DEFAULT_ENTRY11;
			Entry12 = DEFAULT_ENTRY12;
			Entry13 = DEFAULT_ENTRY13;
			Entry14 = DEFAULT_ENTRY14;
			Entry15 = DEFAULT_ENTRY15;
			Entry16 = DEFAULT_ENTRY16;
			Entry17 = DEFAULT_ENTRY17;
			Entry18 = DEFAULT_ENTRY18;
			Entry19 = DEFAULT_ENTRY19;
			Entry20 = DEFAULT_ENTRY20;
			Exit1 = DEFAULT_EXIT1;
			Exit2 = DEFAULT_EXIT2;
			Exit3 = DEFAULT_EXIT3;
			Exit4 = DEFAULT_EXIT4;
			Exit5 = DEFAULT_EXIT5;
			Exit6 = DEFAULT_EXIT6;
			Exit7 = DEFAULT_EXIT7;
			Exit8 = DEFAULT_EXIT8;
			Exit9 = DEFAULT_EXIT9;
			Exit10 = DEFAULT_EXIT10;
			Exit11 = DEFAULT_EXIT11;
			Exit12 = DEFAULT_EXIT12;
			Exit13 = DEFAULT_EXIT13;
			Exit14 = DEFAULT_EXIT14;
			Exit15 = DEFAULT_EXIT15;
			Exit16 = DEFAULT_EXIT16;
			Exit17 = DEFAULT_EXIT17;
			Exit18 = DEFAULT_EXIT18;
			Exit19 = DEFAULT_EXIT19;
			Exit20 = DEFAULT_EXIT20;
			Other = DEFAULT_OTHER;
		}

		private void resetOrders()
		{
			m_leMrkAllocated = 0;
			m_seMrkAllocated = 0;
			m_leStpAllocated = 0;
			m_seStpAllocated = 0;
			m_leLmtAllocated = 0;
			m_seLmtAllocated = 0;
			m_leStpLmtAllocated = 0;
			m_seStpLmtAllocated = 0;

			m_lxMrkAllocated = 0;
			m_sxMrkAllocated = 0;
			m_lxStpAllocated = 0;
			m_sxStpAllocated = 0;
			m_lxLmtAllocated = 0;
			m_sxLmtAllocated = 0;
			m_lxStpLmtAllocated = 0;
			m_sxStpLmtAllocated = 0;

			m_lxMrkAllocatedFE = 0;
			m_sxMrkAllocatedFE = 0;
			m_lxStpAllocatedFE = 0;
			m_sxStpAllocatedFE = 0;
			m_lxLmtAllocatedFE = 0;
			m_sxLmtAllocatedFE = 0;
			m_lxStpLmtAllocatedFE = 0;
			m_sxStpLmtAllocatedFE = 0;
		}

		private void resetIndicators()
		{
			m_averageSimpleAllocated = 0;
			m_averageExponentialAllocated = 0;
			m_averageSuperSmoothersAllocated = 0;
			m_atrAllocated = 0;
			m_volumePercentileAllocated = 0;

			for (int i = 0; i < MAX_MOVINGAVERAGES; i++)
			{
				m_averageSimple[i].Instrument = Bars;
				m_averageSimple[i].Length = 10;
				m_averageExponential[i].Instrument = Bars;
				m_averageExponential[i].Length = 10;
				m_averageSuperSmoothers[i].Instrument = Bars;
				m_averageSuperSmoothers[i].Length = 10;
			}

			for (int i = 0; i < MAX_ATR; i++)
			{
				m_atr[i].Instrument = Bars;
				m_atr[i].Length = 14;
			}

			for (int i = 0; i < MAX_VOLUME_PERCENTILE; i++)
			{
				m_volumePercentile[i].Instrument = Bars;
			}
		}

		//NOTE: Not all instructions access the values of the indicators, so we need to evaluate them all to ensure that the CalcBar is called for all
		//      of them otherwise the initially computed values are incorrect.
		private void evaluateIndicators()
		{
			for (int i = 0; i < m_averageSimpleAllocated; i++)
				m_averageSimple[i].Call();

			for (int i = 0; i < m_averageExponentialAllocated; i++)
				m_averageExponential[i].Call();

			for (int i = 0; i < m_averageSuperSmoothersAllocated; i++)
				m_averageSuperSmoothers[i].Call();

			for (int i = 0; i < m_atrAllocated; i++)
				m_atr[i].Call();
		}

		private void concatenateInstruction(string instruction, ref string instructions)
		{
			if (instruction == null || instruction.Length == 0) return;
			string trimmedInstruction = instruction;
			int commentDelimiterIndex = trimmedInstruction.IndexOf(DEFAULT_COMMENT_DELIMITER);
			if (commentDelimiterIndex != -1) trimmedInstruction = trimmedInstruction.Substring(0, commentDelimiterIndex);
			trimmedInstruction = trimmedInstruction.Trim();
			if (trimmedInstruction.Length > 0) instructions += (instructions.Length > 0 ? "," : "") + trimmedInstruction;
		}

		private string concatenateInstructions()
		{
			string instructions = "";
			concatenateInstruction(Entry1, ref instructions);
			concatenateInstruction(Entry2, ref instructions);
			concatenateInstruction(Entry3, ref instructions);
			concatenateInstruction(Entry4, ref instructions);
			concatenateInstruction(Entry5, ref instructions);
			concatenateInstruction(Entry6, ref instructions);
			concatenateInstruction(Entry7, ref instructions);
			concatenateInstruction(Entry8, ref instructions);
			concatenateInstruction(Entry9, ref instructions);
			concatenateInstruction(Entry10, ref instructions);
			concatenateInstruction(Entry11, ref instructions);
			concatenateInstruction(Entry12, ref instructions);
			concatenateInstruction(Entry13, ref instructions);
			concatenateInstruction(Entry14, ref instructions);
			concatenateInstruction(Entry15, ref instructions);
			concatenateInstruction(Entry16, ref instructions);
			concatenateInstruction(Entry17, ref instructions);
			concatenateInstruction(Entry18, ref instructions);
			concatenateInstruction(Entry19, ref instructions);
			concatenateInstruction(Entry20, ref instructions);
			concatenateInstruction(Exit1, ref instructions);
			concatenateInstruction(Exit2, ref instructions);
			concatenateInstruction(Exit3, ref instructions);
			concatenateInstruction(Exit4, ref instructions);
			concatenateInstruction(Exit5, ref instructions);
			concatenateInstruction(Exit6, ref instructions);
			concatenateInstruction(Exit7, ref instructions);
			concatenateInstruction(Exit8, ref instructions);
			concatenateInstruction(Exit9, ref instructions);
			concatenateInstruction(Exit10, ref instructions);
			concatenateInstruction(Exit11, ref instructions);
			concatenateInstruction(Exit12, ref instructions);
			concatenateInstruction(Exit13, ref instructions);
			concatenateInstruction(Exit14, ref instructions);
			concatenateInstruction(Exit15, ref instructions);
			concatenateInstruction(Exit16, ref instructions);
			concatenateInstruction(Exit17, ref instructions);
			concatenateInstruction(Exit18, ref instructions);
			concatenateInstruction(Exit19, ref instructions);
			concatenateInstruction(Exit20, ref instructions);
			concatenateInstruction(Other, ref instructions);
			instructions = "[" + instructions + "]";
			return instructions;
		}

		private void parseInstructions()
		{
			Instructions.Clear();
			JArray instructions = (JArray)JToken.Parse(concatenateInstructions());

			foreach (var property in instructions)
			{
				var objectProperty = (JObject)property;
				string instructionStr = "";
				foreach (var prop in objectProperty.Properties())
				{
					if (prop.Name.ToLower() == "instruction")
					{
						instructionStr = prop.Value.ToString().ToLower();
						break;
					}
				}
				if (instructionStr == "") throw new ArgumentException($"Instruction type not found - {property.ToString()}");
				var instruction = InstructionFactory.CreateInstruction(instructionStr, this);
				instruction.Parse(property);
				Instructions.Add(instruction);
			}
		}

		private void validateInstructions()
		{
			HashSet<string> instructionIds = new HashSet<string>();
			foreach (var instruction in Instructions)
			{
				if (instructionIds.Contains(instruction.Id)) throw new ArgumentException($"Duplicate instruction Id found - {instruction.Id}");
				instructionIds.Add(instruction.Id);

				// #176: a missing LineId already warned and marked the instruction inert; do not abort the study
				if (instruction.Inert) continue;

				var result = instruction.IsValid();
				if (!result.Item1) throw new ArgumentException(result.Item2);
			}
		}
	}
}