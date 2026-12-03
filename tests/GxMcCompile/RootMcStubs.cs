using System;
using System.Collections.Generic;

// Extra MC-shaped types needed to compile the #168-touched root studies against the Sandbox McStubs.
// Real MultiCharts reference assemblies are not in this environment (see tests/SandboxCompile/run.sh).
// These names and signatures follow calls in the studies themselves.

namespace PowerLanguage
{
	public interface ISeries<T>
	{
		T this[int barsAgo] { get; }
	}

	public class VariableSeries<T> : ISeries<T>
	{
		public VariableSeries(object master) { }
		public VariableSeries(object master, T seed) { }
		public VariableSeries(object master, T seed, int dataStream) { }
		public T Value { get { return this[0]; } set { } }
		public T this[int barsAgo] { get { return default(T); } set { } }
		public bool CrossesOver(T level, int length) { return false; }
		public bool CrossesUnder(T level, int length) { return false; }
		public bool CrossesOver(ISeries<T> other, int length) { return false; }
		public bool CrossesUnder(ISeries<T> other, int length) { return false; }
		public double Momentum(int length) { return 0; }
	}
}

namespace PowerLanguage.Function
{
	public class FunctionSeries<T> : FunctionSimple<T>
	{
		public FunctionSeries(CStudyControl master) : base(master) { }
		public FunctionSeries(CStudyControl master, int dataStream) : base(master, dataStream) { }
		public new T this[int barsAgo] { get { return default(T); } }
	}
}

namespace PriceAction
{
	public class PriceActionPivotState
	{
		public bool pivotLow;
		public bool pivotHigh;
		public int lowCounter;
		public int highCounter;
	}

	public class PriceActionBarState
	{
		public bool lowerHigh;
		public bool lowerLow;
		public bool higherHigh;
		public bool outside;
		public bool pivotLow;
		public bool pivotHigh;
		public PriceActionPivotState[] pivotState = new PriceActionPivotState[] { new PriceActionPivotState() };
	}

	public class PriceActionBar
	{
		public double high;
		public double low;
		public PriceActionBarState state = new PriceActionBarState();
	}

	public class PriceActionAnalysis
	{
		public const int DefaultAtrLength = 14;
		public PriceActionAnalysis(int fractalLayers) { }
		public double FactorClose { get; set; }
		public int AtrLength { get; set; }
		public PriceActionBarState AnalysisState { get { return new PriceActionBarState(); } }
		public PriceActionBar CurrentMin1 { get { return new PriceActionBar(); } }
		public Dictionary<DateTime, PriceActionBar> ChangedBars { get { return new Dictionary<DateTime, PriceActionBar>(); } }
		public bool Analyse(DateTime time, double open, double high, double low, double close, double volume) { return false; }
		public void Clear() { }
	}
}
