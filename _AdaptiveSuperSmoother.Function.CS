using System;
using System.Drawing;
using System.Linq;


namespace PowerLanguage
{
	namespace Function
	{
		/// <summary>
		/// Adptive based on the SuperSmoother filter as discussed by Dr John F. Ehlers in Cycle Analytics for Traders p. 31 (https://mesasoftware.com/).
		/// The filter is adaptive based on the efficiency ratio of the price data so as more noise enters the market the filter length is made
		/// longer to allow the price some room to move.
		/// </summary>
		public sealed class _AdaptiveSuperSmoother : FunctionSeries<System.Double>
		{
			//constants
			public const double SQRT_2 = 1.414213562373095d;
			public const int DEFAULT_FAST_PERIOD = 20;
			public const int DEFAULT_SLOW_PERIOD = 50;
			public const int DEFAULT_EFFICIENCY_RATIO_PERIOD = 10;

			//inputs
			public int FastPeriod { get; set; }
			public int SlowPeriod { get; set; }
			public int EfficiencyRatioPeriod { get; set; }
			public IInstrument Instrument { get; set; }

			//properties
			public double A1 { get { return m_a1; } }
			public double B1 { get { return m_b1; } }
			public double C1 { get { return m_c1; } }
			public double C2 { get { return m_c2; } }
			public double C3 { get { return m_c3; } }
			public double EfficiencyRatio { get; private set; }
			public double SmoothingPeriod { get; private set; }

			//attributes
			private double m_result;
			private double m_a1;
			private double m_b1;
			private double m_c1;
			private double m_c2;
			private double m_c3;

			//interface methods
			public _AdaptiveSuperSmoother(CStudyControl _master) : base(_master) { }
			public _AdaptiveSuperSmoother(CStudyControl _master, int _ds) : base(_master, _ds) { }

			protected override void Create()
			{
				FastPeriod = DEFAULT_FAST_PERIOD;
				SlowPeriod = DEFAULT_SLOW_PERIOD;
				EfficiencyRatioPeriod = DEFAULT_EFFICIENCY_RATIO_PERIOD;
			}

			protected override void StartCalc()
			{
				if (FastPeriod <= 0)
					throw new Exception("AdaptiveSuperSmoother requires a positive integer for FastPeriod.");
				if (SlowPeriod <= 0 || SlowPeriod <= FastPeriod)
					throw new Exception("AdaptiveSuperSmoother requires a positive integer for SlowPeriod and it needs to be larger than FastPeriod.");
				if (EfficiencyRatioPeriod <= 0)
					throw new Exception("AdaptiveSuperSmoother efficiency ratio period must be a positive integer.");
			}

			protected override double CalcBar()
			{
				if (Instrument.Status == EBarState.Close)
				{
					//warm-up: the efficiency ratio reads Close[EfficiencyRatioPeriod] and the filter Close[1], so more than EfficiencyRatioPeriod bars are needed (SS-OVF: was >= and read one bar too deep)
					if (Instrument.CurrentBar < SlowPeriod || Instrument.CurrentBar <= EfficiencyRatioPeriod || Instrument.CurrentBar < 4) // 4 bars needed at least for supersmoother
						return Instrument.Close[0];
					else
					{
						//compute efficiency ratio to determine noise level (SS-OVF: flat closes gave 0/0 = NaN; net spans Close[0]..Close[ERP] like the path, Ettienne 2026-12-08)
						EfficiencyRatio = efficiencyRatioWindow(i => Instrument.Close[i], EfficiencyRatioPeriod);

						//compute the smoothing constant
						SmoothingPeriod = smoothingPeriod(EfficiencyRatio, FastPeriod, SlowPeriod);

						//compute the coefficients of the SuperSmoother based on the current smoothing length
						if (!coefficients(SmoothingPeriod, out m_a1, out m_b1, out m_c1, out m_c2, out m_c3))
							throw new InvalidOperationException("AdaptiveSuperSmoother smoothing period(" + SmoothingPeriod + ") is not a positive finite number: FastPeriod(" + FastPeriod + ") SlowPeriod(" + SlowPeriod + ") EfficiencyRatio(" + EfficiencyRatio + ")");

						//the recursion feeds on its own output, so one NaN or Infinity would poison every later bar: reseed from the close
						double prev1 = seedIfInvalid(this[1], Instrument.Close[0]);
						double prev2 = seedIfInvalid(this[2], Instrument.Close[0]);
						m_result = filterStep(m_c1, m_c2, m_c3, Instrument.Close[0], Instrument.Close[1], prev1, prev2);
					}
				}

				return m_result;
			}

			//methods

			// <rb-pure> SS-OVF
			/// <summary>Window-aligned efficiency ratio over the closes of one bar (ago[0] = current close, ago[k] = close k bars back): path = sum |ago[i] - ago[i+1]| for i in 0..period-1
			/// (covers ago(0)..ago(period)), net = |ago(0) - ago(period)| (Ettienne 2026-12-08: align both windows). 0 on a flat window, in [0, 1].</summary>
			public static double efficiencyRatioWindow(Func<int, double> ago, int period)
			{
				if (ago == null || period <= 0) throw new ArgumentException("efficiencyRatioWindow needs a close reader and period > 0 (period " + period + ")");
				double path = 0;
				for (int i = 0; i < period; i++)
					path += Math.Abs(ago(i) - ago(i + 1));
				return efficiencyRatio(Math.Abs(ago(0) - ago(period)), path);
			}
			/// <summary>SS-OVF: Kaufman efficiency ratio net / path, kept in [0, 1]. 0 (the noisiest, FastPeriod) when the path is zero (flat closes) or an input is NaN or Infinity,
			/// instead of 0/0 = NaN, which made every coefficient and then every later filter value NaN.</summary>
			public static double efficiencyRatio(double net, double path)
			{
				if (double.IsNaN(net) || double.IsInfinity(net) || double.IsNaN(path) || double.IsInfinity(path) || path <= 0) return 0;
				double er = net / path;
				return er < 0 ? 0 : (er > 1 ? 1 : er);
			}

			/// <summary>SS-OVF: adaptive period = fast + er x (slow - fast); the ratio is clamped to [0, 1] so the period stays inside [fast, slow].</summary>
			public static double smoothingPeriod(double er, int fast, int slow)
			{
				double r = double.IsNaN(er) ? 0 : (er < 0 ? 0 : (er > 1 ? 1 : er));
				return fast + r * ((double)slow - fast);
			}

			/// <summary>SS-OVF: Ehlers two-pole coefficients for a period. False (outputs 0) when the period is not a positive finite number, where exp(-sqrt2 pi / period) and the cosine are undefined.</summary>
			public static bool coefficients(double period, out double a1, out double b1, out double c1, out double c2, out double c3)
			{
				a1 = b1 = c1 = c2 = c3 = 0;
				if (double.IsNaN(period) || double.IsInfinity(period) || period <= 0) return false;
				a1 = Math.Exp(-SQRT_2 * Math.PI / period);
				b1 = 2.0d * a1 * Math.Cos(SQRT_2 * Math.PI / period);
				c2 = b1;
				c3 = -a1 * a1;
				c1 = 1.0d - c2 - c3;
				return true;
			}

			/// <summary>SS-OVF: the previous filter value, or the close when it is NaN or Infinity (poisoned recursion).</summary>
			public static double seedIfInvalid(double previous, double close)
			{
				return double.IsNaN(previous) || double.IsInfinity(previous) ? close : previous;
			}

			/// <summary>SS-OVF: one filter step c1 x (close0 + close1) / 2 + c2 x prev1 + c3 x prev2.</summary>
			public static double filterStep(double c1, double c2, double c3, double close0, double close1, double prev1, double prev2)
			{
				return c1 * (close0 + close1) / 2.0d + c2 * prev1 + c3 * prev2;
			}
			// </rb-pure>


		}
	}
}