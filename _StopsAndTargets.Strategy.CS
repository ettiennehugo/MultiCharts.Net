// SUPERSEDED by GX (_ExitEngine / _GenericExit, specs/generic-exit-manager-spec.md); kept for reproducibility, not deleted
using System;
using System.Drawing;
using System.Linq;
using PowerLanguage.Function;
using ATCenterProxy.interop;

namespace PowerLanguage.Strategy
{
	/// <summary>
	/// STOCKS ONLY (RB-59): the stop / break-even / trailing / target amounts are entry price x percent with no point value (BigPointValue),
	/// so on futures they are wrong. Superseded by GX; do not use on futures.
	/// The five percentage Inputs are fractions, 0 to 1 with 1 = 100% (0.02 = 2%; Ettienne 2026-12-09); 0 turns that part off.
	/// </summary>
	public class _StopsAndTargets : SignalObject
	{
		//Inputs:
		[Input] public ESpecOrdersMode OrderMode { get; set; }    //order mode for stops/targets
		[Input] public double StopLossPct { get; set; }           //stop-loss, fraction of the entry price (0.02 = 2%)
		[Input] public double BreakEvenPct { get; set; }          //break even stop, fraction of the entry price
		[Input] public double TrailingStopActivationPct { get; set; } //profit as a fraction of the entry price at which the trailing stop is activated
		[Input] public double TrailingStopPct { get; set; }       //trailing stop, fraction (0.02 = 2%)
		[Input] public double TargetPct { get; set; }             //exit target, fraction of the entry price

		//Attributes:

		public _StopsAndTargets(object _ctx) : base(_ctx) { }

		//protected override void Create() { }

		protected override void StartCalc()
		{
			if ((TrailingStopActivationPct == 0 && TrailingStopPct != 0) ||
					(TrailingStopActivationPct != 0 && TrailingStopPct == 0))
				throw new Exception("Trailing stop activation and trailing stop percentage should be used used together.");
		}

		protected override void CalcBar()
		{
			//TODO: Add breakeven stop and trail at price extreme high/low based on position direction.
			//  NOTE: The Convert.ToDouble( ) is required otherwise the doubles become intergers!!!
			CurSpecOrdersMode = OrderMode;

			if (this.PositionSide == 0)
				return;

			if (StopLossPct != 0)
			{
				double amount = 0.0;
				if (CurSpecOrdersMode == ESpecOrdersMode.PerContract)
					amount = this.EntryPrice() * StopLossPct;
				else
					amount = this.EntryPrice() * Math.Abs(this.PositionSide) * StopLossPct;
				GenerateStopLoss(amount);
			}

			if (BreakEvenPct != 0)
			{
				double amount = 0.0;
				if (CurSpecOrdersMode == ESpecOrdersMode.PerContract)
					amount = this.EntryPrice() * BreakEvenPct;
				else
					amount = this.EntryPrice() * Math.Abs(this.PositionSide) * BreakEvenPct;
				GenerateBreakEven(amount);
			}

			if (TrailingStopActivationPct != 0 && TrailingStopPct != 0)
			{
				double amount = 0.0;
				if (CurSpecOrdersMode == ESpecOrdersMode.PerContract)
					amount = this.EntryPrice() * TrailingStopActivationPct;
				else
					amount = this.EntryPrice() * Math.Abs(this.PositionSide) * TrailingStopActivationPct;
				GeneratePercentTrailing(amount, TrailingStopPct * 100);   // the MultiCharts API takes a percent (2 = 2%); the Input is a fraction
			}

			if (TargetPct != 0)
			{
				double amount = 0.0;
				if (CurSpecOrdersMode == ESpecOrdersMode.PerContract)
					amount = this.EntryPrice() * TargetPct;
				else
					amount = this.EntryPrice() * Math.Abs(this.PositionSide) * TargetPct;

				GenerateProfitTarget(amount);
			}
		}
	}
}
