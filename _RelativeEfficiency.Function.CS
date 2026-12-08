using System;
using System.Drawing;
using System.Linq;

namespace PowerLanguage
{
	namespace Function
	{
		public sealed class _RelativeEfficiency : FunctionSeries<System.Double>
		{
			//constants
			public const int LENGTH = 20;

			//properties
			public int Length { get; set; }
			public int SmoothingLength { get; set; }
			public IInstrument Instrument1 { get; set; }
			public IInstrument Instrument2 { get; set; }

			//attributes
			private VariableSeries<double> m_relativeEfficiency;   //relative efficiency without smoothing		

			//interface methods
			public _RelativeEfficiency(CStudyControl _master) : base(_master) { }
			public _RelativeEfficiency(CStudyControl _master, int _ds) : base(_master, _ds) { }

			protected override void Create()
			{
				Length = LENGTH;
				SmoothingLength = 0;
				m_relativeEfficiency = new VariableSeries<double>(this);
			}

			protected override void StartCalc()
			{
				if (Length <= 0) throw new Exception("Length must be positive.");
			}

			protected override System.Double CalcBar()
			{
				//with two input data streams we need to only compute the relative efficiency once
				//the current bar for the two data streams align (the CalcBar can be run at with different
				//indices for the current bar which would result in incorrect computations).
				//ER-ALIGN: warm-up, each efficiency ratio reads Close[Length], so more than Length bars are needed on both streams
				if (Instrument1.CurrentBar == Instrument2.CurrentBar && Instrument1.CurrentBar > Length && Instrument2.CurrentBar > Length)
				{
					m_relativeEfficiency.Value = 0.0d;
					//ER-ALIGN (Ettienne 2026-12-08): each leg is the Kaufman ER of _AdaptiveSuperSmoother.efficiencyRatioWindow (net and path over the same
					//Length close-to-close steps ending at the current bar, in [0, 1], 0 on a flat window). The tuple lists kept Length-1 steps, took the net
					//from the oldest stored Open to the newest stored close (Close[1] on the first computed bar) and started the path at -1.0.
					double efficiencyRatio1 = _AdaptiveSuperSmoother.efficiencyRatioWindow(i => Instrument1.Close[i], Length);
					double efficiencyRatio2 = _AdaptiveSuperSmoother.efficiencyRatioWindow(i => Instrument2.Close[i], Length);

					if (efficiencyRatio2 != 0.0d)
						m_relativeEfficiency.Value = efficiencyRatio1 / efficiencyRatio2;
				}

				return SmoothingLength > 0 ? m_relativeEfficiency.Average(SmoothingLength, 0) : m_relativeEfficiency[0];
			}
		}
	}
}
