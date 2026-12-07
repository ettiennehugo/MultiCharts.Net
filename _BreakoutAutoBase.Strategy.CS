using System;
using System.Drawing;

namespace PowerLanguage.Strategy
{
	/// <summary>
	/// Requires an exchange-time RTH session on Data1 and Data2 (Bars.Info.TimeZone == RequestTimeZone.Exchange). A local-time or extended-hours chart disables entries (RB-24).
	/// Common base for auto-trading breakout tests: trade management lives in _BreakoutBase (RB-44). This class only adds the optional Data3 market-mode filter
	/// (fast/slow MA 11/21 must be bullish). Leave Data3 off to trade without a market filter.
	/// </summary>
	public abstract class _BreakoutAutoBase : _BreakoutBase
	{
		//types
		public enum EMarketMode
		{
			Unknown,          //market mode is unknown (data feed not set)
			Consolidating,    //market is consolidating
			Bullish,          //market is bullish
			Bearish,          //market is bearish
		};

		//constants
		public const int DEFAULT_MARKET_MA_FAST = 11;
		public const int DEFAULT_MARKET_MA_SLOW = 21;

		//non-input properties
		public EMarketMode MarketMode
		{
			get
			{
				//need market daily timeframe set (data feed 3) to get market mode calculation
				if (m_marketDailyTimeframe != null)
				{
					int trend = marketTrend(m_marketFast0, m_marketFast1, m_marketSlow0, m_marketSlow1);
					if (trend > 0) return EMarketMode.Bullish;
					if (trend < 0) return EMarketMode.Bearish;

					//market is neither bullish not bearish
					return EMarketMode.Consolidating;
				}

				return EMarketMode.Unknown;
			}
		}

		//attributes
		protected IInstrument m_marketDailyTimeframe;
		private Function._SuperSmoother m_marketFastMA;
		//RB-43: market MA values of the current (index 0) and previous (index 1) Data3 bar. Tracked by hand instead of VariableSeries(this, 0, 3):
		//a series bound to data stream 3 makes MultiCharts demand Data3 before StartCalc ("Study is missing Data 3"), which the optional market filter must not.
		private double m_marketFast0, m_marketFast1, m_marketSlow0, m_marketSlow1;
		private int m_marketBar = -1;
		private Function._SuperSmoother m_marketSlowMA;
		private bool m_marketFilterLogPending;
		private string m_marketFilterLog;

		//interface methods
		public _BreakoutAutoBase(object _ctx, bool longPosition) : base(_ctx, longPosition) { }

		protected override void Create()
		{
			base.Create();
			m_marketFastMA = new Function._SuperSmoother(this);
			m_marketSlowMA = new Function._SuperSmoother(this);
		}

		protected override void StartCalc()
		{
			base.StartCalc();
			m_marketFastMA.Length = DEFAULT_MARKET_MA_FAST;
			m_marketFastMA.Instrument = m_dailyTimeframe;   //dummy feed to keep indicator working without market data
			m_marketSlowMA.Length = DEFAULT_MARKET_MA_SLOW;
			m_marketSlowMA.Instrument = m_dailyTimeframe;   //dummy feed to keep indicator working without market data

			//optional market data feed
			m_marketDailyTimeframe = null;
			m_marketFast0 = m_marketFast1 = m_marketSlow0 = m_marketSlow1 = 0.0;
			m_marketBar = -1;
			if (IsExist(3))
			{
				m_marketDailyTimeframe = BarsOfData(3);
				m_marketFastMA.Instrument = m_marketDailyTimeframe;
				m_marketSlowMA.Instrument = m_marketDailyTimeframe;
				m_marketFilterLog = $"StartCalc - market filter ON: Data3 {m_marketDailyTimeframe.Info.Name} fast/slow MA {DEFAULT_MARKET_MA_FAST}/{DEFAULT_MARKET_MA_SLOW}; entries need a bullish market.";
			}
			else
				m_marketFilterLog = "StartCalc - market filter OFF: no Data3 on the chart (market mode Unknown, entries are not market-filtered).";
			m_marketFilterLogPending = true;   // StartCalc has no bar yet: the Info line would be stamped 0001-01-01 with a blank symbol
		}

		/// <summary>RB-44: bar time is already stamped (BreakoutBase called CustomSignal.CalcBar first).</summary>
		protected override void onCalcBarReady()
		{
			if (m_marketFilterLogPending)
			{
				if (!traceStampReady()) return;   // #176: keep pending until a real bar stamp exists
				m_marketFilterLogPending = false;
				if (m_marketFilterLog != null) trace(ETraceLevel.Info, m_marketFilterLog);
			}
		}

		/// <summary>RB-44: refresh Data3 MAs before sendEntry so MarketMode is current.</summary>
		protected override void updateExtraIndicators()
		{
			updateMarketIndicators();
		}

		//methods
		private void updateMarketIndicators()
		{
			if (m_marketDailyTimeframe != null)
			{
				int bar = m_marketDailyTimeframe.CurrentBar;
				if (bar != m_marketBar)   //a new Data3 bar: what was the current value becomes the previous one
				{
					m_marketFast1 = m_marketFast0;
					m_marketSlow1 = m_marketSlow0;
					m_marketBar = bar;
				}
				m_marketFast0 = m_marketFastMA.Value;
				m_marketSlow0 = m_marketSlowMA.Value;
			}

			//if (this.Environment.CalcReason == CalculationReason.Default)
			//{
			//	m_marketFastMASeries.Value = 0;
			//	m_marketSlowMASeries.Value = 0;

			//	if (m_marketDailyTimeframe != null &&
			//	    m_marketDailyTimeframe.Status == EBarState.Close &&
			//			m_marketDailyTimeframe.CurrentBar > DEFAULT_MARKET_MA_SLOW)
			//	{
			//		m_marketFastMASeries.Value = m_marketFastMA.Value;
			//		m_marketSlowMASeries.Value = m_marketSlowMA.Value;
			//	}
			//}
		}

		// <rb-pure> RB-43 marketTrend
		/// <summary>RB-43: +1 when the fast MA is above the slow MA and both are rising from the previous Data3 bar, -1 when below and both falling, else 0 (consolidating).</summary>
		public static int marketTrend(double fast0, double fast1, double slow0, double slow1)
		{
			if (fast0 > slow0 && fast0 - fast1 > 0.0 && slow0 - slow1 > 0.0) return 1;
			if (fast0 < slow0 && fast0 - fast1 < 0.0 && slow0 - slow1 < 0.0) return -1;
			return 0;
		}
		// </rb-pure>
	}
}
