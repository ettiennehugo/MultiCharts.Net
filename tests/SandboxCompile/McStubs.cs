using System;

// Minimal MultiCharts shapes for the GX MC half. Names and signatures follow calls that already compile
// in _CustomSignal and the legacy exit studies. This is not the MultiCharts API.

namespace PowerLanguage.TradeManager
{
	public class Account
	{
		public string Name { get; set; }
		public double? Equity { get; set; }
		public object ID { get; set; }
		public double? AvailableToTrade { get; set; }
	}

	public class Order
	{
		public string SymbolStr, Name, BrokerSymbol;
		public PowerLanguage.ETM_OrderState State;
		public PowerLanguage.ETM_OrderAction Action;
		public int LeftContracts, Contracts, FilledContracts;
		public int OrderID;
		public double ExecPrice;
		public DateTime? FinalDT;
		public DateTime GeneratedDT;
	}
}

namespace PowerLanguage
{
	[AttributeUsage(AttributeTargets.Property)]
	public class InputAttribute : Attribute { }

	public enum IOGMode { Inherited, Enabled, Disabled }

	[AttributeUsage(AttributeTargets.Class)]
	public class IOGModeAttribute : Attribute
	{
		public IOGModeAttribute(IOGMode mode) { }
	}

	public enum EBarState { None, Open, Inside, Close }
	public enum EApplicationCode { Charting, Portfolio, Scanner }
	public enum EResolution { Tick, Second, Minute, Hour, Day, Week, Month, Quarter, Year, Point, Volume }
	public enum EOrderAction { Buy, Sell, SellShort, BuyToCover }
	public enum Contracts { Default, UserSpecified }
	/// <summary>MC OrderExit is a factory (FromAll / Total / FromEntry()), not an enum. Static properties keep existing OrderExit.FromAll / Total call sites compiling.</summary>
	public class OrderExit
	{
		public static OrderExit FromAll { get { return new OrderExit(); } }
		public static OrderExit Total { get { return new OrderExit(); } }
		public static OrderExit FromEntry() { return new OrderExit(); }
	}
	public enum ESpecOrdersMode { PerPosition, PerContract }

	public class Resolution
	{
		public EResolution Type;
		public uint Size;
		public ChartType ChartType;
		public bool HaveDelta;
		public Resolution(EResolution type, int size) { Type = type; Size = (uint)size; ChartType = ChartType.Regular; HaveDelta = false; }
		public TimeSpan Duration() { return TimeSpan.FromMinutes(Size); }
		// MC forum t=52737: FootPrint Data2 is filled only when the resolution is built with CreateFootPrint.
		public static Resolution CreateFootPrint(EResolution type, uint size, CumulativeDeltaChartType delta, FootPrintChartType footprint, bool percent)
		{
			Resolution r = new Resolution(type, (int)size);
			r.HaveDelta = true;
			return r;
		}
		public DeltaType DeltaType;
	}

	public enum DeltaType { None, Cumulative, BidAsk }

	// Bars.Request.Resolution.ChartType. Live Check 9a: no VolumeDelta member; FootPrint is the per-level chart type.
	public enum ChartType { Regular, FootPrint }
	// MC forum t=52737. Only the member the studies pass to CreateFootPrint.
	public enum CumulativeDeltaChartType { ASK_TRADE_BID_TRADE }
	public enum FootPrintChartType { BID_ASK_VOL }
	// Format Instrument > Settings. _McApiDump4 on @ES 2026-11-01: Trade Volume = 249, Tick Count = 324.
	public enum BuildVolumeOn { Volume = 249, TickCount = 324 }

	// PG 4.7.4 / MC forum t=52737. Data2 is the per-level series for a FootPrint request.
	public struct PriceLevel
	{
		public double Price;
		public double UpVolume;
		public double DownVolume;
	}
	public struct BarPriceLevels
	{
		public PriceLevel[] Levels;
		public DateTime Time;
	}

	public class SOrderParameters
	{
		public SOrderParameters(Contracts contracts, EOrderAction action) { }
		public SOrderParameters(Contracts contracts, string name, EOrderAction action) { }
		public SOrderParameters(Contracts contracts, string name, EOrderAction action, OrderExit exit) { }
	}

	public interface IOrderInfo
	{
		string Name { get; }
	}

	public interface IOrderPriced
	{
		void Send(double price);
		void Send(double price, int contracts);
		void Send(string name, double price, int contracts);
		void SendFromEntry(string name, double price, int contracts, string entry);
		IOrderInfo Info { get; }
		int ID { get; }
	}

	public interface IOrderMarket
	{
		void Send();
		void Send(int contracts);
		void Send(string name);
		void Send(string name, int contracts);
		void SendFromEntry(string name, int contracts, string entry);
		IOrderInfo Info { get; }
		int ID { get; }
	}

	public interface IOrderStopLimit
	{
		void Send(string name, double stop, double limit, int contracts);
		void SendFromEntry(string name, double stop, double limit, int contracts, string entry);
		IOrderInfo Info { get; }
		int ID { get; }
	}

	public class OrderCreatorStub
	{
		public IOrderPriced Stop(SOrderParameters p) { return null; }
		public IOrderPriced Limit(SOrderParameters p) { return null; }
		public IOrderMarket MarketNextBar(SOrderParameters p) { return null; }
		public IOrderMarket MarketThisBar(SOrderParameters p) { return null; }
		public IOrderStopLimit StopLimit(SOrderParameters p) { return null; }
	}

	public class Series
	{
		/// <summary>Test drive (IND-00 harness): oldest first; this[ago] reads Data[Count - 1 - ago] when present, else 0 (the old stub value).</summary>
		public System.Collections.Generic.List<double> Data = new System.Collections.Generic.List<double>();
		public double this[int barsAgo] { get { int i = Data.Count - 1 - barsAgo; return barsAgo >= 0 && i >= 0 && i < Data.Count ? Data[i] : 0; } }
		public bool CrossesOver(double level, int length) { return false; }
		public bool CrossesUnder(double level, int length) { return false; }
		public double Average(int length) { return 0; }
		public double Average(int length, int offset) { return 0; }
		public double AverageCustom(int length, int offset) { return 0; }
		public double Lowest(int length) { return 0; }
		public double Lowest(int length, int offset) { return 0; }
		public double Highest(int length) { return 0; }
		public double Highest(int length, int offset) { return 0; }
	}

	public class TimeSeries
	{
		/// <summary>Test drive (IND-00 harness): oldest first; this[ago] reads Data[Count - 1 - ago] when present, else DateTime.MinValue (the old stub value).</summary>
		public System.Collections.Generic.List<DateTime> Data = new System.Collections.Generic.List<DateTime>();
		public DateTime this[int barsAgo] { get { int i = Data.Count - 1 - barsAgo; return barsAgo >= 0 && i >= 0 && i < Data.Count ? Data[i] : DateTime.MinValue; } }
		public DateTime Value { get { return this[0]; } }
	}

	public class InstrumentSettings : IInstrumentSettings
	{
		public string Name { get; set; }
		public string Exchange { get; set; }
		public string SessionName { get; set; }
		public double BigPointValue { get; set; }
		public double PointValue { get; set; }
		public double MinMove { get; set; }
		public double PriceScale { get; set; }
		public Resolution Resolution { get; set; }
		public ESymbolCategory Category { get; set; }
		public RequestTimeZone TimeZone { get; set; }
		public string DataFeed { get; set; }
		public BuildVolumeOn BVO { get; set; }
		public ASymbolInfo2 ASymbolInfo2 { get; set; }
		public InstrumentSettings() { ASymbolInfo2 = new ASymbolInfo2(); Resolution = new Resolution(EResolution.Minute, 1); }
	}

	public class BarsStub : IInstrument
	{
		public EBarState Status { get; set; }
		public int CurrentBar { get; set; }
		public bool LastBarOnChart { get; set; }
		public Series High { get; set; }
		public Series Low { get; set; }
		public Series Close { get; set; }
		public Series Open { get; set; }
		public Series Volume { get; set; }
		public Series UpTicks { get; set; }
		public Series DownTicks { get; set; }
		public Series Ticks { get; set; }
		public TimeSeries Time { get; set; }
		public double OpenValue { get; set; }
		public double HighValue { get; set; }
		public double LowValue { get; set; }
		public double CloseValue { get; set; }
		public double VolumeValue { get; set; }
		public double TicksValue { get; set; }
		public DateTime TimeValue { get; set; }
		public bool LastBarInSession { get; set; }
		public InstrumentSettings Info { get; set; }
		public FullSymbolData FullSymbolData { get; set; }
		public InstrumentDataRequest Request { get; set; }
		public IROList<SessionObject> Sessions { get; set; }
		IInstrumentSettings IInstrument.Info { get { return Info; } }
		public BarsStub()
		{
			High = new Series(); Low = new Series(); Close = new Series(); Open = new Series(); Volume = new Series();
			UpTicks = new Series(); DownTicks = new Series(); Ticks = new Series();
			Time = new TimeSeries(); Info = new InstrumentSettings(); FullSymbolData = new FullSymbolData();
			Request = new InstrumentDataRequest(); Sessions = new IROList<SessionObject>();
			StatusLine = new StatusLine();
		}
		public StatusLine StatusLine { get; set; }
	}

	public class StrategyInfoStub
	{
		public int MarketPosition;
		public double AvgEntryPrice;
		public double AvgEntryPriceAtBroker;
	}

	public class PositionStub : IMarketPosition
	{
		public int OpenLots { get; set; }
		public int Value { get { return OpenLots; } set { OpenLots = value; } }
		public double OpenProfit { get; set; }
		public double Profit { get; set; }
		public bool IsLong { get; set; }
		public int OpenTradesCount { get; set; }
		public System.Collections.Generic.IList<ITrade> OpenTrades { get; set; }
		public System.Collections.Generic.IList<ITrade> ClosedTrades { get; set; }
		public double MaxRunUp { get; set; }
		public double MaxDrawDown { get; set; }
		public EMarketPositionSide Side { get; set; }
		public PositionStub()
		{
			OpenTrades = new System.Collections.Generic.List<ITrade>();
			ClosedTrades = new System.Collections.Generic.List<ITrade>();
		}
	}

	public class AppEnv
	{
		public EApplicationCode ApplicationCode;
		public bool IsRealTimeCalc;
		public bool IsAutoTradingMode;
		public bool IOGEnabled;
		public CalculationReason CalcReason;
	}

	public enum CalculationReason { Default, MarketPositionChange, OrderFilled }
	public enum RequestTimeZone { Local, GMT, Exchange }
	public enum ETM_OrderState { eTM_OS_Filled }
	public enum ETM_OrderAction { eTM_OA_Buy, eTM_OA_Sell }
	public enum DataLoadedEvent { History, RTNewBar }
	public enum RequestQuoteField { Trade, Bid, Ask }
	public enum DataRequestType { BarsBack, FromTo }

	public class DataRequest
	{
		public DataRequestType RequestType;
		public int Count;
		public DateTime From;
		public DateTime To;
		public bool ToAlwaysIsNow;
		// API dump P-RC5/P-RC8: CreateFromTo sets RequestType FromTo.
		public static DataRequest CreateFromTo(DateTime from, DateTime to)
		{
			return new DataRequest { RequestType = DataRequestType.FromTo, From = from, To = to };
		}
	}

	public class InstrumentDataRequest
	{
		public Resolution Resolution;
		public RequestQuoteField QuoteField;
		public bool Subscribe2RT;
		public DataRequest Range;
		public DateTime From;
		public DateTime To;
		public RequestTimeZone TimeZone;
	}

	public class SessionObject
	{
		public DayOfWeek StartDay, EndDay;
		public TimeSpan StartTime, EndTime;
	}


	public class TradeManagerAccess
	{
		public static readonly TradeManagerAccess Instance = new TradeManagerAccess();
		public void ProcessEvents() { }
		public ITradingData TradingData { get { return new TradingData(); } }
		public ITradingProfile[] TradingProfiles { get { return new ITradingProfile[0]; } }
	}

	public interface ITradingProfile
	{
		string Name { get; }
		void CancelOrder(int id);
	}

	public class IROList<T> : System.Collections.Generic.List<T> { }

	public class TmOrder : PowerLanguage.TradeManager.Order
	{
	}

	public class SymbolFilter { public string CurrentValue; }
	public class IntervalFilter
	{
		public DateTime From, To;
		public void Set(DateTime from, DateTime to) { From = from; To = to; }
	}
	public class TmOrders
	{
		public SymbolFilter SymbolFltr = new SymbolFilter();
		public IntervalFilter IntervalFltr = new IntervalFilter();
		public System.Collections.Generic.List<TmOrder> Items = new System.Collections.Generic.List<TmOrder>();
	}

	public class TradingData : ITradingData
	{
		public TmOrders Orders { get; set; }
		public AccountBook Accounts { get; set; }
		public TradingData() { Orders = new TmOrders(); Accounts = new AccountBook(); }
	}

	public class OutputStub : IOutput { public System.Collections.Generic.List<string> Lines = new System.Collections.Generic.List<string>(); public void WriteLine(string s) { Lines.Add(s); } public void WriteLine(string format, params object[] args) { Lines.Add(string.Format(format, args)); } public void Clear() { Lines.Clear(); } }
	public class ExecInfoStub { public int MaxBarsBack { get; set; } }
	public class ExecControlStub
	{
		public void RecalcLastBarAfter(TimeSpan delay) { }
		public void Recalculate() { }
	}
	public class PortfolioStub { public double MaxRiskEquityPerPosPercent { get; set; } public double NetProfit { get; set; } }
	public class AccountItem : PowerLanguage.TradeManager.Account { }
	public class AccountBook { public AccountItem[] Items { get; set; } public AccountBook() { Items = new AccountItem[0]; } }

	public class PortfolioDataStub : IPortfolioData
	{
		public bool ContainsKey(string key) { return false; }
		public object this[string key] { get { return null; } set { } }
	}

	public interface IPortfolioData
	{
		bool ContainsKey(string key);
		object this[string key] { get; set; }
	}

	public interface IOutput
	{
		void WriteLine(string s);
		void WriteLine(string format, params object[] args);
		void Clear();
	}

	public interface ITradingData
	{
		TmOrders Orders { get; }
		AccountBook Accounts { get; }
	}

	public struct Bar
	{
		public DateTime Time;
		public double Open, High, Low, Close;
		public float TotalVolume;
		public int UpTicks, DownTicks;
	}

	public interface IDataLoaderResult
	{
		System.Collections.Generic.IEnumerable<Bar> Data { get; }
		DataLoadedEvent Event { get; }
		bool IsCompleted { get; }
		Bar? RTData { get; }
		object State { get; }
		BarPriceLevels[] Data2 { get; }
		BarPriceLevels? RTData2 { get; }
	}

	public enum ESymbolCategory
	{
		None, Future, FutureRolover, Stock, Forex, Crypto, Index, FutureOption, StockOption, CurrOption,
		IndexOption, MutualFund, MoneyMarketFund, Cash, Bond, Spread, CPCSymbol, Composites, FutureRoot,
		FutureOptionRoot, StockOptionRoot, Commodity, Warrant, Unknown
	}
	public enum EMarketPositionSide { Flat, Long, Short }

	public interface IMarketPosition
	{
		bool IsLong { get; }
		int OpenTradesCount { get; }
		System.Collections.Generic.IList<ITrade> OpenTrades { get; }
		System.Collections.Generic.IList<ITrade> ClosedTrades { get; }
		double MaxRunUp { get; }
		double MaxDrawDown { get; }
		EMarketPositionSide Side { get; }
		double OpenProfit { get; }
		double Profit { get; }
	}

	public interface ITrade
	{
		IOrder EntryOrder { get; }
		IOrder ExitOrder { get; }
		bool IsLong { get; }
		double Profit { get; }
		double CommissionValue { get; }
	}

	public interface IOrder
	{
		string Name { get; }
		int BarNumber { get; }
		DateTime Time { get; }
		double Price { get; }
		int Contracts { get; }
	}

	public class CStudyControl { }

	public class FunctionSimple<T>
	{
		public FunctionSimple(CStudyControl master) { Bars = new BarsStub(); }
		public FunctionSimple(CStudyControl master, int dataStream) { Bars = new BarsStub(); }
		protected virtual void Create() { }
		protected virtual void StartCalc() { }
		protected virtual T CalcBar() { return default(T); }
		public T Value { get { return CalcBar(); } }
		public T Call() { return Value; }
		public T this[int barsAgo] { get { return default(T); } }
		public bool CrossesOver(FunctionSimple<T> other, int length) { return false; }
		public bool CrossesUnder(FunctionSimple<T> other, int length) { return false; }
		public bool CrossesOver(double level, int length) { return false; }
		public bool CrossesUnder(double level, int length) { return false; }
		protected IInstrument Bars { get; set; }
		protected AppEnv Environment { get { return new AppEnv(); } }
	}

	public interface IInstrumentSettings
	{
		string Name { get; }
		string Exchange { get; }
		string SessionName { get; }
		Resolution Resolution { get; }
		ESymbolCategory Category { get; }
		double BigPointValue { get; }
		double PointValue { get; }
		double MinMove { get; }
		double PriceScale { get; }
		RequestTimeZone TimeZone { get; }
		string DataFeed { get; }
		BuildVolumeOn BVO { get; }
		ASymbolInfo2 ASymbolInfo2 { get; }
	}

	public class ASymbolInfo2
	{
		public ATCenterProxy.interop.MTPA_MCSymbolCurrency SymbolCurrency;
		public object SymbolCategory;
		public ATCenterProxy.interop.MTPA_SymbolFields UnsupportedFields;
		public string SymbolRoot;
		public double PriceScale;
		public double BigPointValue;
		public DateTime SymbolExpiry;
	}

	public interface IInstrument
	{
		EBarState Status { get; }
		int CurrentBar { get; }
		IInstrumentSettings Info { get; }
		Series High { get; }
		Series Low { get; }
		Series Close { get; }
		Series Open { get; }
		Series Volume { get; }
		Series UpTicks { get; }
		Series DownTicks { get; }
		Series Ticks { get; }
		TimeSeries Time { get; }
		double OpenValue { get; }
		double HighValue { get; }
		double LowValue { get; }
		double CloseValue { get; }
		double VolumeValue { get; }
		double TicksValue { get; }
		DateTime TimeValue { get; }
		bool LastBarInSession { get; }
		FullSymbolData FullSymbolData { get; }
		IROList<SessionObject> Sessions { get; }
		StatusLine StatusLine { get; }
	}

	public class StatusLine
	{
		public double Ask { get; set; }
		public double Bid { get; set; }
	}

	public class FullSymbolData
	{
		public int Current;
		// PG: FullSymbolData.Count is the number of bars on the chart.
		public int Count;
		public TimeSeries Time = new TimeSeries();
	}
}

namespace ATCenterProxy.interop
{
	[System.Flags]
	public enum MTPA_SymbolFields { None = 0, eMTPA_SF_Root = 1 }
	public enum MTPA_MCSymbolCurrency { None = 0, eMTPA_MCSC_USD = 1 }
}

public static class McTradeManager
{
	public static void ProcessEvents() { }
	public static PowerLanguage.ITradingData TradingData { get { return null; } }
}

namespace PowerLanguage
{
	public class DataLoader
	{
		public static void EndLoadData(IDataLoaderResult r) { }
		public static IDataLoaderResult BeginLoadData(InstrumentDataRequest req, Action<IDataLoaderResult> cb, object state) { return null; }
	}
}


namespace PowerLanguage.Strategy
{
	public class PortfolioSignalObject : CStudyControl
	{
		public PortfolioSignalObject(object ctx) { }
		public double InitialCapital;
		public double NetProfit;
		public int TotalTrades;
		public double Commission;
		public double Slippage;
		protected PowerLanguage.BarsStub Bars = new PowerLanguage.BarsStub();
		protected PowerLanguage.StrategyInfoStub StrategyInfo = new PowerLanguage.StrategyInfoStub();
		protected PowerLanguage.PositionStub CurrentPosition = new PowerLanguage.PositionStub();
		protected PowerLanguage.AppEnv Environment = new PowerLanguage.AppEnv();
		protected PowerLanguage.PortfolioDataStub MyPortfolioData = new PowerLanguage.PortfolioDataStub();
		protected PowerLanguage.OrderCreatorStub OrderCreator = new PowerLanguage.OrderCreatorStub();
		protected ESpecOrdersMode CurSpecOrdersMode;
		public string Name { get; set; }
		protected IOutput Output { get; set; }
		protected ExecInfoStub ExecInfo { get; set; }
		protected ExecControlStub ExecControl { get; set; }
		protected PortfolioStub Portfolio { get; set; }
		protected object Account { get; set; }
		protected int MaxDataStream { get { return 4; } }
		protected IPortfolioData CommonPortfolioData { get { return MyPortfolioData; } }
		protected System.Collections.Generic.IList<IMarketPosition> Positions { get; set; }
		protected IInstrument BarsOfData(int ds) { return Bars; }
		protected bool IsExist(int ds) { return true; }
		protected VolumeProfile.IProfilesCollection VolumeProfile { get; set; }
		protected VolumeProfile.IProfilesCollection VolumeProfileByDataStream(int dataStream) { return VolumeProfile; }
		protected string Profile { get; set; }
		protected TrendLineDrawer DrwTrendLine { get { return new TrendLineDrawer(); } }
		public PortfolioSignalObject()
		{
			Positions = new System.Collections.Generic.List<IMarketPosition>();
			Name = ""; Output = new OutputStub(); ExecInfo = new ExecInfoStub(); ExecControl = new ExecControlStub(); Portfolio = new PortfolioStub();
		}
		protected virtual void Create() { }
		protected virtual void StartCalc() { }
		protected virtual void CalcBar() { }
		protected virtual void StopCalc() { }
		protected virtual void Destroy() { }
		// Forum t=43339: MC calls this after ExecControl.RecalcLastBarAfter. It does not recalculate by itself.
		protected virtual void OnRecalcLastBarAfterEvent() { }
		public void trace(_CustomSignal.ETraceLevel level, string message) { }
		protected bool traceOn(_CustomSignal.ETraceLevel level) { return false; }
		protected double tickSize() { return 0.25; }
		protected void GenerateStopLoss(double amount) { }
		protected void GenerateBreakEven(double amount) { }
		protected void GenerateProfitTarget(double amount) { }
		protected void GeneratePercentTrailing(double amount, double percent) { }
		protected IOGMode GetIOGMode() { return IOGMode.Disabled; }
		protected double EntryPrice() { return 0; }
		protected virtual void OnBrokerStategyOrderFilled(bool is_buy, int quantity, double avg_fill_price) { }
		// MC SignalObject exposes TradeManager as a property; studies without `using PowerLanguage.TradeManager` bind this name to the property.
		protected TradeManagerAccess TradeManager { get { return TradeManagerAccess.Instance; } }
		protected int PositionSide { get { return 0; } }
		protected int NumWinTrades { get { return 0; } }
		protected int NumLosTrades { get { return 0; } }
	}

	/// <summary>MC SignalObject: the base of the legacy root studies that do not derive from _CustomSignal / PortfolioSignalObject directly in name, but share the same host APIs.</summary>
	public class SignalObject : PortfolioSignalObject
	{
		public SignalObject(object ctx) : base(ctx) { }
		public SignalObject() { }
	}
}

namespace PowerLanguage
{
	// MultiCharts price object. Dbl is the double form used by ILevel.Price and IProfile.*ForBar.
	public class Price
	{
		public double Dbl { get; set; }
	}

	// MultiCharts Pair. IProfile.BarsInterval is documented as Pair with First and Second bar numbers.
	public struct Pair
	{
		public int First { get; set; }
		public int Second { get; set; }
	}
}

namespace PowerLanguage.VolumeProfile
{
	// https://www.multicharts.com/trading-software/index.php?title=Volume_Profile_.NET
	public delegate void TProfilesChanged(bool full);

	public interface IProfilesCollection : IDisposable
	{
		System.Collections.Generic.ICollection<IProfile> Items { get; }
		bool Visible { get; }
		event TProfilesChanged EChanged;
		IProfile ItemForBar(int bar);
	}

	public interface IProfile
	{
		decimal AboveVAValue { get; }
		PowerLanguage.Pair BarsInterval { get; }
		decimal BelowVAValue { get; }
		PowerLanguage.Price Close { get; }
		bool Empty { get; }
		ILevel MaxDelta { get; }
		ILevel MinDelta { get; }
		PowerLanguage.Price Open { get; }
		ILevel POC { get; }
		decimal TotalValue { get; }
		System.Collections.Generic.ICollection<ILevel> VA { get; }
		System.Collections.Generic.ICollection<ILevel> Values { get; }
		decimal VAValue { get; }
		PowerLanguage.Price HighVAForBar(int bar);
		PowerLanguage.Price LowVAForBar(int bar);
		PowerLanguage.Price POCForBar(int bar);
	}

	public interface ILevel : IEquatable<ILevel>
	{
		decimal AskTradedValue { get; }
		decimal BidTradedValue { get; }
		PowerLanguage.Price Price { get; }
		decimal TotalValue { get; }
	}
}

namespace PowerLanguage
{
	public enum EDrawingSource { AnyTechOrManual }

	public struct ChartPoint
	{
		public DateTime Time;
		public double Price;
		public ChartPoint(DateTime time, double price) { Time = time; Price = price; }
	}

	public interface ITrendLineObject
	{
		int ID { get; }
		ChartPoint Begin { get; }
		ChartPoint End { get; }
		double PriceValue(DateTime time);
	}

	public class TrendLineDrawer
	{
		public System.Collections.Generic.IEnumerable<ITrendLineObject> GetTrendLineObjects(EDrawingSource source) { yield break; }
		public ITrendLineObject Create(ChartPoint begin, ChartPoint end, int dataStream) { return null; }
	}
}


// MC_CUSTOM_DRAW: only the projects that compile the custom-draw indicators define it (the staged SandboxLib with System.Drawing.Common,
// tests/IndicatorDrawTests with GdiShim.cs), so other suites that link this file need no GDI+ reference.
#if MC_CUSTOM_DRAW
// IND-00 custom-draw harness (specs/indicators/00-custom-draw-foundation.md §2, §10.1). The member names and shapes are the ones verified
// in PLTypes.dll 3.0.30203.400 / PLStudiesProxy.dll 1.0.30203.400 on EttienneMiniPC (spec §2 table). This is not the MultiCharts API;
// the drawer and registrator stubs record calls so tests can drive an indicator off MultiCharts. System.Drawing.Graphics / Font come from
// System.Drawing.Common in the staged SandboxLib compile and from tests/IndicatorDrawTests/GdiShim.cs in the off-MC test run.
namespace PowerLanguage
{
	[AttributeUsage(AttributeTargets.Class)]
	public class SameAsSymbolAttribute : Attribute { public SameAsSymbolAttribute(bool value) { } }

	[AttributeUsage(AttributeTargets.Class)]
	public class UpdateOnEveryTickAttribute : Attribute { public UpdateOnEveryTickAttribute(bool value) { } }

	public enum EDrawPhases { AfterBGFill = 0, BeforeBGShapes = 1, BeforeSeries = 2, BeforeFGShapes = 3, Final = 4 }

	public interface IChartCustomDrawer
	{
		void Draw(DrawContext context, EDrawPhases phase);
	}

	public interface IChartCustomDrawRegistrator
	{
		void Register(IChartCustomDrawer drawer);
		void Unregister(IChartCustomDrawer drawer);
		void ReDraw();
	}

	/// <summary>Recording registrator for tests (counts calls).</summary>
	public class ChartCustomDrawStub : IChartCustomDrawRegistrator
	{
		public int Registers, Unregisters, ReDraws;
		public IChartCustomDrawer Current;
		public void Register(IChartCustomDrawer drawer) { Registers++; Current = drawer; }
		public void Unregister(IChartCustomDrawer drawer) { Unregisters++; if (Current == drawer) Current = null; }
		public void ReDraw() { ReDraws++; }
	}

	public interface IDrawDataEnviroment
	{
		ChartPoint Point2ChartPoint(System.Drawing.PointF point);
		System.Drawing.PointF ChartPoint2Point(ChartPoint point);
		int Price2Y(double price);
		int BarIndex2PointX(uint barIndex);
		uint PointX2BarIndex(int x);
		bool IsAxisSemilog();
		bool IsAxisInvert();
		int ChartBarCloseDistance { get; }
	}

	public class DrawContext
	{
		public System.Drawing.Graphics graphics;
		public System.Drawing.RectangleF FullRect, DrawRect, DirtyRect;
		public bool ReDraw, FinalDraw;
		public IDrawDataEnviroment Environment;
		public System.Drawing.Color BackGround;
		public System.Drawing.Font StatusLineFont;
		public void Free() { }
	}
}

namespace PowerLanguage.Indicator
{
	/// <summary>MC IndicatorObject: the members the IND-00 .. IND-03 indicators use (spec §2 table, §4.1 lifecycle).</summary>
	public class IndicatorObject : CStudyControl
	{
		public IndicatorObject(object ctx) { }
		protected PowerLanguage.BarsStub Bars = new PowerLanguage.BarsStub();
		protected PowerLanguage.AppEnv Environment = new PowerLanguage.AppEnv();
		protected IOutput Output { get; set; } = new OutputStub();
		protected IChartCustomDrawRegistrator ChartCustomDraw { get; set; } = new ChartCustomDrawStub();
		/// <summary>Test hook (IND-02 / IND-03 harness): Data2..DataN bars; MaxDataStream = the highest key (1 when empty).</summary>
		public System.Collections.Generic.Dictionary<int, PowerLanguage.BarsStub> TestStreams = new System.Collections.Generic.Dictionary<int, PowerLanguage.BarsStub>();
		protected int MaxDataStream { get { int m = 1; foreach (int k in TestStreams.Keys) if (k > m) m = k; return m; } }
		protected IInstrument BarsOfData(int ds) { PowerLanguage.BarsStub b; return ds > 1 && TestStreams.TryGetValue(ds, out b) ? b : Bars; }
		protected virtual void Create() { }
		protected virtual void StartCalc() { }
		protected virtual void CalcBar() { }
		protected virtual void StopCalc() { }
		protected virtual void Destroy() { }
	}
}
#endif
