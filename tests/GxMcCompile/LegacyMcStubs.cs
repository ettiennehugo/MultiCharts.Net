using System;
using System.Collections.Generic;

// Extra stubs so the #171-touched legacy root studies (SineWave, ExitStatic, KAMA, EhlersFilter,
// PriceActionPullback, PriceActionPivots, TrendLine, TradeManagerTest, StopsAndTargets, BuyAndHold)
// compile against the documented MC-shaped types. Real MultiCharts / RiskManagement / PriceAction
// assemblies are not in this environment. Property types follow the studies' own assignments
// (FixedRatioSizing.StartNetProfit is int, because assigning MMStartPosSize compiled and assigning
// a double did not).

namespace PowerLanguage.Function
{
	public class XAverage
	{
		public XAverage(CStudyControl master) { }
		public Series Price { get; set; }
		public int Length { get; set; }
		public double this[int barsAgo] { get { return 0; } }
	}

	public class _SineWave : FunctionSimple<double>
	{
		public _SineWave(CStudyControl master) : base(master) { }
		public int Duration { get; set; }
	}

	public class _KAMA : FunctionSimple<double>
	{
		public _KAMA(CStudyControl master) : base(master) { }
		public int FastLength { get; set; }
		public int SlowLength { get; set; }
		public int EfficiencyRatioLength { get; set; }
		public Series Price { get; set; }
		public double Momentum { get { return 0; } }
	}

	public class EhlersFilter : FunctionSimple<double>
	{
		public EhlersFilter(CStudyControl master) : base(master) { }
		public IInstrument Instrument { get; set; }
		public int Length { get; set; }
	}
}

namespace RiskManagement
{
	public class RiskAnalysis
	{
		public bool Allowed;
		public int Size;
	}

	public class RiskManager
	{
		public RiskManager(object study) { }
		public double RiskPercentage { get; set; }
		public object PositionSizing { get; set; }
		public RiskAnalysis Analyze() { return new RiskAnalysis(); }
	}

	public class FixedRatioSizing
	{
		public FixedRatioSizing(object study) { }
		// Native MC: StartNetProfit is int (assigning a double fails with "cannot implicitly convert double to int").
		public int StartNetProfit { get; set; }
		public int BasePositionSize { get; set; }
		public double ProfitDelta { get; set; }
	}

	public class StaticSizing
	{
		public StaticSizing(object study) { }
		public int PositionSize { get; set; }
	}
}

namespace PowerLanguage.Indicator
{
}
