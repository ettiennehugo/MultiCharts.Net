using System;
using System.Drawing;
using System.Linq;
using PowerLanguage.Function;
using ATCenterProxy.interop;

namespace PowerLanguage.Strategy {
	/// <summary>
	/// STOCKS ONLY (RB-59): the size is InitialCapital / Close with no point value (BigPointValue), which is wrong on futures.
	/// Buys on the second bar and sells on the last bar.
	/// </summary>
	public class _BuyAndHold : SignalObject {
		public _BuyAndHold(object _ctx):base(_ctx){}
		private IOrderMarket _LE;
		private IOrderMarket _LX;

		protected override void Create() {
			_LE = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, EOrderAction.Buy));
			_LX = OrderCreator.MarketThisBar(new SOrderParameters(Contracts.Default, EOrderAction.Sell));
		}
		protected override void StartCalc() {

		}
		protected override void CalcBar(){
			if (Bars.CurrentBar == 1) _LE.Send((int)Math.Floor(InitialCapital / Bars.Close[0]));
			if (Bars.LastBarOnChart) _LX.Send();
		}
	}
}