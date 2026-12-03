using System;
using System.Drawing;
using System.Linq;
using PowerLanguage.Function;
using ATCenterProxy.interop;

namespace PowerLanguage.Strategy
{
	public class _TradeManagerTest : _CustomSignal
	{
		//constants
		public const string DEFAULT_SYMBOL = "SXC";
		public const int DEFAULT_DAYS_BACK = 21;

		//types


		//properties
		[Input] public string OrderSymbol { get; set; }     //RB-60: broker symbol filter for the order query (was hardcoded "SXC")
		[Input] public int DaysBack { get; set; }      //RB-60: number of days of order history to query (was hardcoded 21)
		[Input] public string EndDate { get; set; }    //RB-60: last day of the query, yyyy-MM-dd; empty = now (was hardcoded DateTime.Now)


		//attribute


		//interface methods
		public _TradeManagerTest(object _ctx) : base(_ctx) { }

		protected override void Create()
		{
			base.Create();
			OrderSymbol = DEFAULT_SYMBOL;
			DaysBack = DEFAULT_DAYS_BACK;
			EndDate = "";
		}

		protected override void StartCalc()
		{
			base.StartCalc();
			DateTime end = DateTime.Now;
			if (!string.IsNullOrEmpty(EndDate) && !DateTime.TryParse(EndDate, out end))
			{
				trace(ETraceLevel.Error, $"StartCalc - EndDate({EndDate}) is not a date: using now");
				end = DateTime.Now;
			}
			TradeManager.TradingData.Orders.IntervalFltr.Set(end.AddDays(-DaysBack), end);
			TradeManager.TradingData.Orders.SymbolFltr.CurrentValue = OrderSymbol;
			TradeManager.ProcessEvents();
			foreach (PowerLanguage.TradeManager.Order order in TradeManager.TradingData.Orders.Items)
				Output.WriteLine($"Symbol: {order.BrokerSymbol} | Order: {order.Name} | ID: {order.OrderID} | State: {order.State} | Qty: {order.Contracts} | Filled Qty: {order.FilledContracts} | Price: {order.ExecPrice} | GeneratedDT: {order.GeneratedDT} | FinalDT: {order.FinalDT ?? DateTime.MinValue}");
		}

		//methods


	}
}