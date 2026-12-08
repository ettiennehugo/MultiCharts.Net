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
		public sealed class EfficiencyRatio : FunctionSimple<System.Double>
		{
			//constants
			public const int LENGTH = 20;

			//inputs
			[Input] public int Length { get; set; }

			public EfficiencyRatio(CStudyControl _master) : base(_master) { }
			public EfficiencyRatio(CStudyControl _master, int _ds) : base(_master, _ds) { }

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
				if (Bars.Status == EBarState.Close && Bars.CurrentBar > Length)
				{
					//ER-ALIGN (Ettienne 2026-12-08): Kaufman ER net = |Close[0] - Close[Length]| over the same Length close-to-close steps as the path,
					//ending at the current bar, in [0, 1], 0 on a flat window. The tuple list kept Length-1 steps, took the net from the oldest stored Open
					//to the newest stored close (Close[1] on the first computed bar) and started the path at -1.0.
					result = _AdaptiveSuperSmoother.efficiencyRatioWindow(i => Bars.Close[i], Length);
				}

				return result;
			}
		}
	}
}