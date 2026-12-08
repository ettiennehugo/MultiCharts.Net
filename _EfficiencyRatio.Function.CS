using System;
using System.Drawing;
using System.Linq;

namespace PowerLanguage
{
	namespace Function
	{
		/// <summary>
		/// Computes Perry Kaufman's efficiency ratio for the price movement over a period of time: the net close-to-close change over Length bars divided
		/// by the sum of the absolute close-to-close changes over the same Length bars (ER-ALIGN, Ettienne 2026-12-08).
		/// </summary>
		public sealed class _EfficiencyRatio : FunctionSimple<System.Double>
		{
			//constants
			public const int LENGTH = 20;

			//inputs
			public int Length { get; set; }
			public IInstrument Instrument { get; set; }

			public _EfficiencyRatio(CStudyControl _master) : base(_master) { }
			public _EfficiencyRatio(CStudyControl _master, int _ds) : base(_master, _ds) { }

			protected override void Create()
			{
				Length = LENGTH;
			}

			protected override void StartCalc()
			{
				if (Length <= 0) throw new Exception("Length must be positive.");
			}

			protected override System.Double CalcBar()
			{
				Double result = 0.0;

				//warm-up: the window reads Close[Length], so more than Length bars are needed (ER-ALIGN)
				if (Instrument.Status == EBarState.Close && Instrument.CurrentBar > Length)
				{
					//ER-ALIGN (Ettienne 2026-12-08): Kaufman ER net = |Close[0] - Close[Length]| over the same Length close-to-close steps as the path,
					//ending at the current bar (the shared _AdaptiveSuperSmoother.efficiencyRatioWindow helper). The tuple list kept Length-1 steps and took
					//the net from the oldest stored Open to the newest stored close (Close[1] on the first computed bar).
					result = _AdaptiveSuperSmoother.efficiencyRatioWindow(i => Instrument.Close[i], Length);
				}

				return result;
			}

			//methods

			// <rb-pure> SS-OVF
			/// <summary>SS-OVF: net / path in [0, 1]; 0 when the path is zero or an input is NaN or Infinity.</summary>
			public static double efficiencyRatio(double net, double path)
			{
				if (double.IsNaN(net) || double.IsInfinity(net) || double.IsNaN(path) || double.IsInfinity(path) || path <= 0) return 0;
				double er = net / path;
				return er < 0 ? 0 : (er > 1 ? 1 : er);
			}
			// </rb-pure>


		}
	}
}