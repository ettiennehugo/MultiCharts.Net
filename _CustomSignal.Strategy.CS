using ATCenterProxy.interop;
using PowerLanguage.Function;
using PowerLanguage.TradeManager;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace PowerLanguage.Strategy
{
	/// <summary>
	/// Implements common utility functions used by signals and calculation of intraday high, low, open and close
	/// if the signal uses minute bars in conjunction with daily/weekly/monthly bars.
	/// RB-15 daily-bar rule: never index a daily data stream by a day count (Data2[0] may be yesterday's completed day or today's
	/// forming day, depending on real-time history matching, and day counts skip weekends/holidays differently from bars). Find the
	/// daily bar by its date with dailyBarForDate(daily, date, out ago) - it walks daily.Time[i].Date back from index 0 and only
	/// considers bars whose Time is &lt;= Bars.Time[0] (no lookahead) - and the previous trading day with previousTradingDate().
	/// </summary>
	public abstract class _CustomSignal : PortfolioSignalObject
	{
		//constants
		// Spec CS-0: compile-time only reference (nameof emits a string literal, no run-time use) proving a study
		// resolves a plain helper class from a separate *.Function.CS file. Remove once CS-1 uses the helper for real.
		private const string HELPER_FILE_PROBE = nameof(_SignalJournal);
		public const double DEFAULT_ACCOUNT_RECALC_INTERVAL = 5;  //number of seconds after which account info would be recalculated if accounts are not yet loaded
		public const int DEFAULT_ENTRY_EXIT_LOOKBACK = 63;        //look back 3-months of trading orders to discover entry/exit orders
		private static readonly TimeSpan DEFAULT_TRADE_MANAGER_REFRESH_INTERVAL = TimeSpan.FromMinutes(1);  //Refresh time for the trade manager to process events.
		/// <summary>Spec CS-3: build tag written on the RUN line. Bump by hand (or paste a git hash) when the base classes change.</summary>
		public const string BUILD_TAG = "base-class-rev2";

		//types
		/// <summary>
		/// Trace level to use for debugging and logging.
		/// </summary>
		public enum ETraceLevel
		{
			None = 0,   //no trace
			Error,
			Warning,
			Info,
			Journal,    //spec CS-1: Info + per-trade journal (MCJournal_<runId>.csv); also on at Verbose/Debug
			Verbose,
			Debug,      //extensive logs for debugging purposes
		}

		/// <summary>
		///	Fill to use when querying the entry time for a position, this is especially important when
		///	scaling into and out of positions.
		/// </summary>
		public enum EUseFill
		{
			First,
			Last,
		}

		// Input parameters
		[Input] public virtual ETraceLevel TraceLevel { get; set; }

		/// <summary>
		/// Singleton log file manager for internal use only.
		/// </summary>
		private sealed class LogFileSingleton
		{
			private static LogFileSingleton s_instance;
			private static readonly object s_lock = new object();
			internal static readonly Encoding s_utf8NoBom = new UTF8Encoding(false);   // no BOM (CS-16's choice kept); shared with TradeJournal

			private string m_logFilePath;
			private IOutput m_output; //MC main output window

			private LogFileSingleton(IOutput output)
			{
				m_output = output;
				// CS-9: seconds + process id so two MultiCharts processes started in the same minute do not share a file. The run id
				// is per run, but this file is process-wide (every run of every signal), so it is a column, not part of the name.
				string logFilename = $"MCSignal{DateTime.Now:yyyyMMdd-HHmmss}-{System.Diagnostics.Process.GetCurrentProcess().Id}.csv";   //log files are csv's for analysis in Excel
				try
				{
					string dir = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData), "MCSignalLogs");
					Directory.CreateDirectory(dir);                       // no-op when it exists
					m_logFilePath = Path.Combine(dir, logFilename);
					File.AppendAllText(m_logFilePath, "", s_utf8NoBom);  // prove we can write here
					if (m_output != null) m_output.WriteLine($"Log file created {m_logFilePath}");   // null: created off the calc thread
				}
				catch (Exception ex)
				{
					//fallback to temp directory if AppData is not accessible
					m_logFilePath = Path.Combine(Path.GetTempPath(), logFilename);
					if (m_output != null) m_output.WriteLine($"Fallback log file created {m_logFilePath} - Exception: {ex.Message}");
				}
			}

			public static LogFileSingleton GetInstance(IOutput output)
			{
				lock (s_lock)
				{
					if (s_instance == null)
					{
						s_instance = new LogFileSingleton(output);
					}

					return s_instance;
				}
			}

			/// <summary>Full path of the process-wide trace CSV.</summary>
			public string FilePath { get { return m_logFilePath; } }

			/// <summary>
			/// One File.AppendAllText per line under s_lock (CS-16 reverted): no handle is held between lines, so a log file that was
			/// deleted, moved or locked while MultiCharts runs is simply recreated on the next line instead of every later line going
			/// into an unlinked handle. output = the calling signal's Output (the singleton's own m_output belongs to whichever signal
			/// created it first and may since have been removed from the chart).
			/// </summary>
			public void WriteTrace(IOutput output, ETraceLevel level, DateTime timestamp, string zoneLabel, string signalName, string symbol, string runId, string message)
			{
				lock (s_lock)
				{
					try
					{
						string csvMessage = escapeCsv(message);
						// CS-3: runId column after the symbol (parsers that search the message text, e.g. _VolumeProfileBaseLog, are unaffected)
						// CS-9: the bar time's zone (Bars.Info.TimeZone: Local / GMT / Exchange), not the PC offset that "zzz" printed
						string line = $"{level},{timestamp:yyyy-MM-dd HH:mm:ss} {zoneLabel},{signalName},{symbol},{runId},{csvMessage}";
						File.AppendAllText(m_logFilePath, line + System.Environment.NewLine, s_utf8NoBom);
					}
					catch (Exception ex)
					{
						// output null = called off the calc thread: no Output (not even the singleton's) is touched there
						if (output != null) try { output.WriteLine($"Error writing to log file {m_logFilePath}: {ex.Message}"); } catch { }
					}
				}
			}

			private static readonly char[] s_csvSpecial = { ',', '"', '\n', '\r' };
			private string escapeCsv(string input)
			{
				if (string.IsNullOrEmpty(input))
					return input;

				//check if escaping is needed
				bool needsQuotes = input.IndexOfAny(s_csvSpecial) >= 0;

				if (!needsQuotes)
					return input;

				//return escaped version
				return "\"" + input.Replace("\"", "\"\"") + "\"";
			}
		}

		/// <summary>
		/// Spec CS-1: per-trade journal of what MultiCharts does not record (initial stop, R, MFE/MAE in R/ticks, planned vs
		/// fill, tag, context). One CSV per run (MCJournal_&lt;runId&gt;.csv) next to the trace log. Everything else (P&amp;L,
		/// commission, exit order name, bar numbers, run-up/drawdown in $) is copied from MC's own trade objects.
		/// </summary>
		private sealed class TradeJournal
		{
			public const string HEADER = "runId,strategy,symbol,tag,side,qty,entryTime,entryPrice,exitTime,exitPrice,exitOrder,barsHeld," +
				"profit,commission,armed,plannedEntry,entrySlipTicks,initialStop,target,riskPerUnit,riskTicks,riskDollars,rMultiple," +
				"mfeDollars,maeDollars,mfeTicks,maeTicks,mfeR,maeR,excursionScope,context";
			private readonly object m_lock = new object();
			private readonly string m_path;
			private readonly string m_header;
			private readonly IOutput m_output;   // the owning signal's Output, for write errors
			public TradeJournal(string runId, IOutput output) : this(runId, "MCJournal_", HEADER, output) { }

			/// <summary>CS-8 reuses the writer for MCEvents_&lt;runId&gt;.csv with its own header.</summary>
			public TradeJournal(string runId, string prefix, string header, IOutput output)
			{
				m_output = output;
				m_header = header;
				string name = prefix + runId + ".csv";
				try
				{
					string dir = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData), "MCSignalLogs");
					Directory.CreateDirectory(dir);
					m_path = Path.Combine(dir, name);
				}
				catch
				{
					m_path = Path.Combine(Path.GetTempPath(), name);
				}
				// Run-id collision: an 8-hex id can repeat an earlier run's, whose file is still here. Keep that file aside so this
				// run starts a fresh file with its own header instead of appending to the old run's rows.
				try
				{
					string aside = setAsideExistingJournal(m_path, DateTime.Now);
					if (aside != null)
						try { if (m_output != null) m_output.WriteLine($"Journal file {m_path} already existed (run id reused by an earlier run); moved it to {aside}"); } catch { }
				}
				catch (Exception ex)
				{
					try { if (m_output != null) m_output.WriteLine($"Journal file {m_path} already exists and could not be moved aside: {ex.Message}; this run appends to it"); } catch { }
				}
			}

			public string Path_ { get { return m_path; } }

			public void Write(string csvLine)
			{
				// One File.AppendAllText per line under the lock, no held-open handle (same reason as LogFileSingleton.WriteTrace).
				// The header goes in front of the first line whenever the file does not exist (new run, or deleted mid-run).
				// IO errors (e.g. the file open in Excel) are reported to output and the line is dropped; they never reach the strategy.
				lock (m_lock)
				{
					try
					{
						string text = csvLine + System.Environment.NewLine;
						if (!File.Exists(m_path)) text = m_header + System.Environment.NewLine + text;
						File.AppendAllText(m_path, text, LogFileSingleton.s_utf8NoBom);
					}
					catch (Exception ex)
					{
						try { if (m_output != null) m_output.WriteLine($"Error writing to {m_path}: {ex.Message}"); } catch { }
					}
				}
			}
		}

		/// <summary>CS-1: what the strategy knew at order send, keyed by entry order name.</summary>
		private sealed class JournalArm
		{
			public string tag;
			public double plannedEntry;
			public double initialStop;
			public double target;
			public string context;
		}

		//inputs

		//properties
		public int IntradayBarCount
		{
			get { return m_intradayBarCount; }
		}

		public double IntradayLow
		{
			get { return m_intradayLow; }
		}

		public DateTime IntradayLowTime
		{
			get { return m_intradayLowTime; }
		}

		public double IntradayHigh
		{
			get { return m_intradayHigh; }
		}

		public DateTime IntradayHighTime
		{
			get { return m_intradayHighTime; }
		}

		/// <summary>CS-9: close of the trading day's last closed bar; the forming bar is not included, except on the day's first bar, which seeds it as it forms.</summary>
		public double IntradayClose
		{
			get { return m_intradayClose; }
		}

		public DateTime IntradayCloseTime
		{
			get { return m_intradayCloseTime; }
		}

		public double IntradayOpen
		{
			get { return m_intradayOpen; }
		}

		public DateTime IntradayOpenTime
		{
			get { return m_intradayOpenTime; }
		}

		/// <summary>CS-9: volume of the trading day's closed bars; the forming bar is never included.</summary>
		public double IntradayVolume
		{
			get { return m_intradayVolume; }
		}

		public Function._Holidays Holidays { get { return m_holidays; } }

		/// <summary>CS-9: zone label of the bar timestamps for the trace file (Bars.Info.TimeZone).</summary>
		private string barZoneLabel()
		{
			try { return Bars.Info.TimeZone.ToString(); } catch { return "?"; }
		}

		/// <summary>
		/// Spec CS-3: short id of this calculation run (new in every StartCalc, so every optimisation pass / recalculation
		/// gets its own id). Written as a column on every trace line and on the RUN line.
		/// </summary>
		public string RunId { get { return m_runId ?? ""; } }

		/// <summary>Spec CS-3: build tag on the RUN line; override in a derived strategy to tag its own version.</summary>
		protected virtual string BuildTag { get { return BUILD_TAG; } }

		protected ITradingData tradingData
		{
			get
			{
				refreshTradeManagerIfNeeded();
				return s_tradingData;
			}
		}

		//static attributes
		private static ITradingData s_tradingData;
		private static long s_lastTradeManagerRefreshTicks = DateTime.MinValue.Ticks;   // Interlocked access only
		private static readonly object s_tradingDataLock = new object();

		//attributes
		private double m_intradayLow;
		private double m_intradayHigh;
		private double m_intradayClose;
		private double m_intradayOpen;
		private DateTime m_intradayLowTime;
		private DateTime m_intradayHighTime;
		private DateTime m_intradayCloseTime;
		private DateTime m_intradayOpenTime;
		private double m_intradayVolume;
		private DateTime m_currentDay;
		private int m_intradayBarCount;
		private bool m_loadAccounts;
		private bool m_unknownAppWarned;
		private bool m_fractionWarned;          // CS-4
		private bool m_widenedCloserWarned;   // M-PORT rev 2: closer widened stop warned once per instance
		private bool m_lastEquityFromAccount;   // CS-4: last equityAvailable came from the broker account
		private bool m_volumeMbbWarned;
		private readonly RejectTally m_filterTally = new RejectTally();   // RB-43/diag: per-day filter-rejection counts, one Info line per day
		private readonly HashSet<string> m_mbbWarnedTags = new HashSet<string>();   // RB-43/MBB: warn-once per read site, reset in StartCalc
		private bool m_tradingDayWarned;
		private int m_entryCacheBar;
		private bool m_entryCacheClosed;
		private string m_entryCacheKey;
		private DateTime m_entryCacheValue;
		private long m_entryCacheSnapshot;
		private PowerLanguage.Function._NyseHolidays m_holidays;
		private LogFileSingleton m_logger;
		private string m_runId;          // CS-3
		private bool m_runLogged;        // CS-3: RUN line written for this run
		private bool m_runIdIssued;      // issueRunId() made this StartCalc's id already; StartCalc keeps it and clears the flag
		private bool m_runEndLogged;     // CS-3: RUN-END line written for this run
		private double m_tick;           // tickSize() cache, reset in StartCalc (VPB-20, moved here by CS-1)
		private double m_orderTick;      // orderTick() cache (GX spec rev 1.3 §4.14.2: MinMove / PriceScale), reset in StartCalc
		private bool m_orderTickProfileChecked;   // the one profile-vs-MinMove tick Warning was considered this StartCalc
		private TradeJournal m_journal;  // CS-1, created lazily when ETraceLevel.Journal is on
		private Dictionary<string, JournalArm> m_journalArms;   // CS-1: by entry order name
		private HashSet<string> m_journalWritten;              // CS-1: trades already written (identity key)

		//interface methods
		// Input defaults belong in the constructor: an assignment in Create() would overwrite the user's Format Study value if the
		// host applies inputs before Create() (e.g. on a reload/recompile while applied), silently turning tracing off.
		public _CustomSignal(object _ctx) : base(_ctx) { TraceLevel = ETraceLevel.None; }


		//methods
		/// <summary>
		/// Checks whether tracing is enabled, use to guard expensive string formatting etc since the $"..." on traces
		/// would be evaluated before any tracing checks are actually done.
		/// Hot-path guard: if (traceOn(ETraceLevel.Debug)) trace(ETraceLevel.Debug, $"...");
		/// </summary>
		protected bool traceOn(ETraceLevel level) 
		{ 
			return TraceLevel >= level;
		}

		/// <summary>
		/// Traces the given message string to the log file if the trace level is set higher or equal than the given trace level.
		/// </summary>
		/// <param name="traceLevel">Trace level under which to log the message</param>
		/// <param name="message">Message to log to the file (use above trace guard if this message if complicated to format and it's in a hot path)</param>
		public void trace(ETraceLevel traceLevel, string message)
		{
			if (TraceLevel >= traceLevel)
			{
				// StopCalc runs on the UI thread (probe 2026-11-01), where Bars/Output are calc-thread only: off the calc thread the
				// line is stamped with the values cached by noteCalcThread() and Output is not touched.
				bool onCalc = onCalcThread();
				if (m_logger == null)
				{
					m_logger = LogFileSingleton.GetInstance(onCalc ? Output : null);
				}
				if (onCalc && !m_tracePathShown)
				{
					// The singleton is process-wide, so its "Log file created" line is printed once per MultiCharts process, into the
					// Output of whichever signal traced first. Tell THIS signal's Output where its lines go, once per instance, on the
					// first on-thread trace (a flag, not m_logger == null: a first trace off the calc thread must not use it up).
					m_tracePathShown = true;
					try { Output.WriteLine($"{GetType().Name} {Bars.Info.Name}: trace log {m_logger.FilePath}"); } catch { }
				}
				if (onCalc) m_logger.WriteTrace(Output, traceLevel, Bars.Time[0], barZoneLabel(), this.GetType().Name, this.Bars.Info.Name, RunId, message);
				else m_logger.WriteTrace(null, traceLevel, LastCalcBarTime, m_traceZone ?? "?", this.GetType().Name, m_traceSymbol ?? "", RunId, message);
			}
		}

		/// <summary>
		/// Writes one line to the trace CSV whatever TraceLevel is (TraceLevel defaults to None, where trace() writes nothing). For a line
		/// that must be on disk before the study refuses to start, e.g. the Build Volume On Error in _VolumeProfileBase.StartCalc. Output is
		/// not touched (may run off the calc thread); one File.AppendAllText per line (LogFileSingleton.WriteTrace). symbol = the caller's
		/// Bars.Info.Name (readable at StartCalc, where the cached m_traceSymbol is not set yet); the time is the last calc bar seen
		/// (MinValue before the first CalcBar of this instance).
		/// </summary>
		protected void traceAlways(ETraceLevel traceLevel, string symbol, string message)
		{
			if (m_logger == null) m_logger = LogFileSingleton.GetInstance(null);
			m_logger.WriteTrace(null, traceLevel, LastCalcBarTime, m_traceZone ?? barZoneLabel(), this.GetType().Name, symbol ?? m_traceSymbol ?? "", RunId, message);
		}

		/// <summary>
		/// M-INSTR §4.4.1 (N6): directory of the trace CSV this process actually writes (MCSignalLogs under LocalApplicationData, or
		/// the %TEMP% fallback when that failed), for files that must sit next to it (e.g. _InstrDump). Same lazy pattern as
		/// traceAlways(); no new path and no behaviour change (the singleton is the one trace() and traceAlways() use).
		/// </summary>
		protected string LogDirectory()
		{
			if (m_logger == null) m_logger = LogFileSingleton.GetInstance(null);
			return Path.GetDirectoryName(m_logger.FilePath);
		}

		/// <summary>
		/// CS-3: makes this run's id before base.StartCalc(), for a line written there (e.g. the Build Volume On Error in
		/// _VolumeProfileBase.StartCalc), so it does not carry the previous run's id. _CustomSignal.StartCalc then keeps this id instead
		/// of making a second one (one id per StartCalc, as before). Without a call StartCalc makes the id as before.
		/// </summary>
		protected void issueRunId()
		{
			m_runId = Guid.NewGuid().ToString("N").Substring(0, 8);
			m_runIdIssued = true;
		}

		// Calc-thread snapshot for trace() off the calc thread (StopCalc on the UI thread). Set by CalcBar (and by derived calc-thread
		// entry points before they trace, e.g. OnRecalcLastBarAfterEvent). Written on the calc thread, read on the UI thread (StopCalc): volatile id; the bar time as long ticks via Volatile.Write/Read
		// (a DateTime field is not atomic on 32-bit). Both are reset in StartCalc; the id also at the end of StopCalc.
		private volatile int m_calcThreadId;   // managed id of the thread that last ran CalcBar; 0 = none yet
		private long m_lastCalcBarTicks;       // DateTime.MinValue.Ticks (0) = none yet
		private string m_traceSymbol, m_traceZone;
		private bool m_tracePathShown;         // 'trace log <path>' printed to this instance's Output (once per instance)

		/// <summary>Calc thread only: records the calc thread and the current bar time, symbol and zone used by trace() when it is
		/// called from another thread (StopCalc runs on the UI thread).</summary>
		protected void noteCalcThread()
		{
			m_calcThreadId = System.Threading.Thread.CurrentThread.ManagedThreadId;
			System.Threading.Volatile.Write(ref m_lastCalcBarTicks, Bars.Time[0].Ticks);
			if (m_traceSymbol == null) { m_traceSymbol = Bars.Info.Name; m_traceZone = barZoneLabel(); }
		}

		/// <summary>Last bar time seen on the calc thread (MinValue before the first CalcBar).</summary>
		protected DateTime LastCalcBarTime { get { return new DateTime(System.Threading.Volatile.Read(ref m_lastCalcBarTicks)); } }

		/// <summary>#176 / #170-b recheck: true once trace() would stamp a real bar time and a symbol.
		/// StartCalc is never on the calc thread (m_calcThreadId is 0 until noteCalcThread). Bars.Time[0] and Bars.Info.Name may already
		/// be set on a live chart, but off-thread trace() still writes LastCalcBarTime (0001-01-01), zone '?', and an empty symbol.
		/// Only the cached last-calc stamp, or Bars on the calc thread after noteCalcThread, counts as ready.</summary>
		protected bool traceStampReady()
		{
			DateTime barsTime = DateTime.MinValue;
			string barsName = null;
			bool onCalc = onCalcThread();
			if (onCalc)
			{
				try { if (Bars != null) barsTime = Bars.Time[0]; } catch { }
				try { if (Bars != null && Bars.Info != null) barsName = Bars.Info.Name; } catch { }
			}
			return isTraceStampReadyForWrite(onCalc, barsTime, barsName, LastCalcBarTime, m_traceSymbol);
		}

		private bool onCalcThread()
		{
			return m_calcThreadId != 0 && System.Threading.Thread.CurrentThread.ManagedThreadId == m_calcThreadId;
		}

		// ---- Missing-functionality engines (spec missing-functionality-specs.md rev 4, §0.1). ----
		// Every engine is a plain internal sealed class, created in StartCalc only when a derived strategy enabled it through a
		// protected configuration property (never an [Input], D7), and null otherwise. Defaults keep the current behaviour.

		/// <summary>PRICEACTION (§1): price-action engine configuration. enabled = false (engine not created). A derived strategy sets
		/// PriceActionConfig.enabled = true (plus any per-field override) in its Create() or ctor; futures bases apply the Futures preset.</summary>
		protected PriceActionConfig PriceActionConfig { get; } = new PriceActionConfig();
		private _PriceActionEngine m_pa;
		private bool m_paQueryWarned;

		/// <summary>PRICEACTION engine on PriceActionConfig.dataStream, or null when not enabled (and not required by a lazy dependent).</summary>
		internal _PriceActionEngine PriceActionEngine
		{
			get
			{
				if (m_pa == null && !m_paQueryWarned) { m_paQueryWarned = true; if (traceOn(ETraceLevel.Warning)) trace(ETraceLevel.Warning, "PriceActionEngine queried but PriceActionConfig.enabled is false (engine not created)"); }
				return m_pa;
			}
		}

		/// <summary>M-DVP (spec DV-0.1): detrended volume-profile engine configuration. enabled = false (engine not created, no ring,
		/// one null check per CalcBar). A derived strategy sets DvpConfig.enabled = true (plus any per-field override) in its Create()
		/// or ctor. Never an [Input] (D7). PR-D6 hosts Data2/3 HTF streams (same root as Data1, DV-9).</summary>
		protected DvpConfig DvpConfig { get; } = new DvpConfig();
		private _DvpEngine m_dvp;
		private bool m_dvpQueryWarned;
		private List<LevelRef> m_dvpRails, m_dvpRailPool;   // DV-13.1: allocated in startDvp only when DvpConfig.enabled
		private List<LevelRef> m_dvpConf, m_dvpConfPool;    // DV-6.3 DvpConf levels (startDvp, enabled only)
		private _PriceActionEngine[][] m_dvpPa;   // DV-5.1: [stream][range] pivot engines, only when useFib (DV-13.3)

		/// <summary>M-DVP engine, or null (one Warning on the first query) when DvpConfig.enabled is false.</summary>
		internal _DvpEngine Dvp
		{
			get
			{
				if (m_dvp == null && !m_dvpQueryWarned) { m_dvpQueryWarned = true; if (traceOn(ETraceLevel.Warning)) trace(ETraceLevel.Warning, "Dvp queried but DvpConfig.enabled is false (engine not created)"); }
				return m_dvp;
			}
		}

		/// <summary>DV-7.7: true when isRthBar is a real RTH test (futures base). On the generic base isRthBar is always true, so rthShare is NaN.</summary>
		protected virtual bool rthKnown() { return false; }

		/// <summary>DVP window end for a query on stream ds: 1 when the ring's newest bar is the current closed bar (the as-of t-1 fit for bar t), else 0.</summary>
		private int dvpEndAgo(int ds, _BarRing ring)
		{
			IInstrument b = BarsOfData(ds);   // DV-9.2: ring[0] is the last CLOSED bar of ds; a forming HTF bar is never read
			return ring == null ? 0 : DvpHtf.EndAgo(b.Status == EBarState.Close, ring.Count, ring.Count > 0 ? ring[0].bar : -1, b.FullSymbolData.Current);
		}

		/// <summary>DV-10 Snapshot(ds): the as-of t-1 fit for bar t, or null (engine off, warm-up, or a window that crosses a roll).</summary>
		protected DvpSnapshot dvpSnapshot(int ds)
		{
			_DvpEngine e = Dvp; if (e == null) return null;
			_BarRing r = Ring(ds);
			return e.Snapshot(ds, r, dvpEndAgo(ds, r));
		}

		/// <summary>DV-10 Rails(ds): LevelRefs of the current rails (tag DV-10.2, isRollWindow from the t-1 trading day). Empty when no fit.
		/// The list and its LevelRef objects are reused by the next call.</summary>
		protected IReadOnlyList<LevelRef> dvpRails(int ds)
		{
			_DvpEngine e = Dvp; if (e == null) return Array.Empty<LevelRef>();
			m_dvpRails.Clear();
			_BarRing r = Ring(ds); int ago = dvpEndAgo(ds, r);
			DvpSnapshot s = e.Snapshot(ds, r, ago);
			DvpRails rails = s != null ? e.RailsOf(ds, r, ago) : null;
			if (rails == null) return m_dvpRails;
			DvpLattice lat; DvpConfluence cf = dvpConfOf(e, ds, r, ago, s, rails, out lat);
			bool rw = IsRollWindow(r[ago].tradingDay);
			rails.Publish(m_dvpRails, m_dvpRailPool, ds, s.tPrev, s.t0, rw);
			if (lat != null) lat.Publish(m_dvpRails, m_dvpRailPool, ds, s.tPrev, s.t0, rails.Deg, rw);
			for (int i = 0; i < m_dvpRails.Count; i++) m_dvpRails[i].quality = cf != null ? cf.CandFamilies(i) : double.NaN;   // DV-6.5 quality = families
			return m_dvpRails;
		}

		/// <summary>DV-6 clustering of snapshot s (rails, then the lattice, in the dvpRails publish order) at ATR(t-1) and C(t-1).</summary>
		private DvpConfluence dvpConfOf(_DvpEngine e, int ds, _BarRing r, int ago, DvpSnapshot s, DvpRails rails, out DvpLattice lat)
		{
			lat = rails != null && m_dvpPa != null ? dvpLattice(e, ds, r, ago, s) : null;
			return rails != null ? e.ConfluenceOf(ds, s, rails, lat, r[ago].c) : null;
		}

		private DateTime m_dvpLsDay = DateTime.MinValue;
		private int m_dvpLsBar = -1;
		private Func<string, double, int, double, string, bool> m_dvpLsAdd;   // lazily bound to levelStudyAdd (no per-call delegate)

		/// <summary>DV-12 A2-33 hook (LevelStudyConfig.enabled and DVP enabled): on the first closed Data1 bar of each new tradingDayKey
		/// (half-days included), every Rails(1) and Confluence(1) G0-d level of that bar's t-1 snapshot goes to levelStudyAdd(StudyType,
		/// price, 1, quality, tag); crossesRoll / isRollWindow levels are not added (DV-12.2). Data1 only. One "DVP A2-33" Journal line
		/// per session carries the halfDay flag (DV-7.7) and the counts, keyed by tradingDayKey(yyyy-MM-dd) = the LevelStudy CSV day column
		/// (join on day, not key: the tag carries the t-1 bar time). Written only when m_dvp.journal != null (Journal trace level):
		/// the A2-33 halfDay split needs Journal on. Runs after stepLevelStudy, so levels are first evaluated on the next bar.</summary>
		private void dvpLevelStudyStep()
		{
			if (Bars.Status != EBarState.Close || Bars.CurrentBar == m_dvpLsBar) return;
			m_dvpLsBar = Bars.CurrentBar;
			if (m_levelStudyLastBar != Bars.CurrentBar) return;   // creation bar already fed to _LevelStudy.Bar: never evaluated on it
			DateTime day = tradingDayKey(Bars.Time[0]);
			if (day == m_dvpLsDay) return;
			m_dvpLsDay = day;
			if (Array.IndexOf(DvpConfig.streams, 1) < 0) return;
			if (m_dvpLsAdd == null) m_dvpLsAdd = levelStudyAdd;
			int roll = 0, fib = 0;
			int nr = DvpA233.Sample(dvpRails(1), m_dvpLsAdd, ref roll, ref fib);
			int nc = DvpA233.Sample(dvpConfluence(1), m_dvpLsAdd, ref roll, ref fib);
			if (m_dvp.journal != null)
				m_dvp.journal(DvpA233.Line(m_dvp.RunId, day, todHalfDay(day), nr, nc, roll, fib));
		}

		/// <summary>DV-10 Confluence(ds): qualifying clusters (families == 3) as DvpConf LevelRefs, quality = families. Reused list.</summary>
		protected IReadOnlyList<LevelRef> dvpConfluence(int ds)
		{
			_DvpEngine e = Dvp; if (e == null) return Array.Empty<LevelRef>();
			m_dvpConf.Clear();
			_BarRing r = Ring(ds); int ago = dvpEndAgo(ds, r);
			DvpSnapshot s = e.Snapshot(ds, r, ago);
			DvpRails rails = s != null ? e.RailsOf(ds, r, ago) : null;
			if (rails == null) return m_dvpConf;
			DvpLattice lat; DvpConfluence cf = dvpConfOf(e, ds, r, ago, s, rails, out lat);
			if (cf != null) cf.Publish(m_dvpConf, m_dvpConfPool, ds, s.tPrev, s.t0, rails, IsRollWindow(r[ago].tradingDay));
			return m_dvpConf;
		}

		/// <summary>DV-6.4 FamiliesAt(ds, price, tolAtr): distinct families and lattice ranges within tolAtr*ATR(t-1) of price (no clustering).</summary>
		protected void dvpFamiliesAt(int ds, double price, double tolAtr, out int families, out int nRanges)
		{
			families = 0; nRanges = 0;
			_DvpEngine e = Dvp; if (e == null) return;
			_BarRing r = Ring(ds); int ago = dvpEndAgo(ds, r);
			DvpSnapshot s = e.Snapshot(ds, r, ago);
			DvpRails rails = s != null ? e.RailsOf(ds, r, ago) : null;
			if (rails == null) return;
			DvpLattice lat; DvpConfluence cf = dvpConfOf(e, ds, r, ago, s, rails, out lat);
			if (cf != null) cf.FamiliesAt(price, tolAtr, out families, out nRanges);
		}
		protected void dvpFamiliesAt(int ds, double price, out int families, out int nRanges) { dvpFamiliesAt(ds, price, DvpConfig.confTol, out families, out nRanges); }

		/// <summary>DV-8.1: rail history of r (a LevelRef from the current dvpRails call: kind + its z on the current snapshot),
		/// newest closed bar first. Null for lattice/conf levels, no fit, or engine off.</summary>
		private DvpRailHistory dvpHist(int ds, LevelRef rl)
		{
			_DvpEngine e = Dvp; if (e == null || rl == null) return null;
			if (DvpConfluence.Family(rl.kind) < 0 || rl.kind == ELevelKind.DvpFib) return null;
			_BarRing r = Ring(ds); int ago = dvpEndAgo(ds, r);
			DvpRails rails = e.Snapshot(ds, r, ago) != null ? e.RailsOf(ds, r, ago) : null;
			if (rails == null) return null;
			DvpRailHistory h = e.HistoryOf(ds, r, rl.kind, rails.Z(rl.price));
			return h != null && h.Len > 0 ? h : null;
		}

		/// <summary>DV-8.2 Triggered: the newest closed bar closed beyond its own rail + 0.10 ATR and the bar before it did not (no delta).</summary>
		/// rev 6 DV-8.2: false on a degree-change bar (its own snapshot's degree differs from the t-1 snapshot's); logs "skip degChange"
		/// at Info when that suppresses a trigger.
		protected bool dvpTriggered(int ds, LevelRef rl, int dir)
		{
			DvpRailHistory h = dvpHist(ds, rl);
			if (h == null) return false;
			if (DvpAccept.DegChange(h.G, 0) && DvpAccept.Triggered(h.C, h.P, h.A, h.Len, 0, dir))
			{
				if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, "DVP skip degChange stream(Data" + ds + ") deg(" + h.D[1] + "->" + h.D[0] + ") rail(" + rl.kind + ")");
				return false;
			}
			return DvpAccept.Triggered(h.C, h.P, h.A, h.G, h.Len, 0, dir);
		}
		/// <summary>DV-8.3 RunBeyond: consecutive closed bars ending at the newest, each beyond its own rail + deltaAtr*ATR (max 8).</summary>
		protected int dvpRunBeyond(int ds, LevelRef rl, int dir, double deltaAtr) { DvpRailHistory h = dvpHist(ds, rl); return h != null ? DvpAccept.RunBeyond(h.C, h.P, h.A, h.Len, dir, deltaAtr) : 0; }
		/// <summary>DV-8.3 BackInside: a close back inside by more than 0.10 ATR since the most recent trigger in the 8-bar history.</summary>
		protected bool dvpBackInside(int ds, LevelRef rl, int dir) { DvpRailHistory h = dvpHist(ds, rl); return h != null && DvpAccept.BackInside(h.C, h.P, h.A, h.G, h.Len, dir); }
		/// <summary>DV-8.3 Accepted(N, countTrigger, deltaAtr), true on the completing bar; no default convention (PS-25: N = 2, true, 0).
		/// Throws for N outside 1..6.</summary>
		protected bool dvpAccepted(int ds, LevelRef rl, int dir, int N, bool countTrigger, double deltaAtr)
		{
			if (N < 1 || N > DvpAccept.MaxN) throw new ArgumentOutOfRangeException("N", "DV-8.1: N must be 1.." + DvpAccept.MaxN);
			DvpRailHistory h = dvpHist(ds, rl); return h != null && DvpAccept.Accepted(h.C, h.P, h.A, h.G, h.Len, dir, N, countTrigger, deltaAtr);
		}
		/// <summary>RG-10 primitive: z of the close k closed bars back (k = 0 newest, &lt; 8) against that bar's own snapshot; NaN without a fit.</summary>
		protected double dvpZClose(int ds, int k)
		{
			_DvpEngine e = Dvp; if (e == null) return double.NaN;
			DvpStream st = e.Stream(ds);
			return st != null ? st.History.ZClose(Ring(ds), k) : double.NaN;
		}

		/// <summary>
		/// DV-11.2 DVP RAIL step, after the main PA step and stepExtraPa (so the lattice reads this bar's pivots), only when
		/// journalRails and the Journal sink are on (the journal is then a consumer). Each interaction also goes to logSignal
		/// (taken: false; stop = rail -/+ 0.10 ATR).
		/// </summary>
		private void dvpRailStep()
		{
			if (!DvpConfig.journalRails || m_dvp.journal == null) return;
			for (int si = 0; si < DvpConfig.streams.Length; si++)
			{
				int ds = DvpConfig.streams[si];
				IInstrument b = BarsOfData(ds);
				_BarRing r = Ring(ds);
				if (b.Status != EBarState.Close || r == null || r.Count == 0 || r[0].bar != b.FullSymbolData.Current) continue;
				DvpStream st = m_dvp.Stream(ds); if (st == null || st.RailJournal == null) continue;
				DvpSnapshot s = m_dvp.Snapshot(ds, r, 1);
				DvpRails rails = s != null ? m_dvp.RailsOf(ds, r, 1) : null;
				DvpLattice lat; DvpConfluence cf = rails != null ? dvpConfOf(m_dvp, ds, r, 1, s, rails, out lat) : null;
				int n = st.RailJournal.Step(st, r, s, rails, cf, IsRollWindow(r[0].tradingDay), st.SessionHalfDay, m_dvp.journal, m_dvp.RunId);
				for (int i = 0; i < n; i++)
				{
					DvpRailEvent ev = st.RailJournal.Events[i];
					var ctx = new Dictionary<string, string>
					{
						{ "railKind", ev.kind.ToString() }, { "z", ev.z.ToString("R", CultureInfo.InvariantCulture) }, { "families", ev.families.ToString(CultureInfo.InvariantCulture) },
						{ "nRanges", ev.nRanges.ToString(CultureInfo.InvariantCulture) }, { "score", ev.families.ToString(CultureInfo.InvariantCulture) },
						{ "deg", ev.deg.ToString(CultureInfo.InvariantCulture) }, { "sigmaAtr", ev.sigmaAtr.ToString("R", CultureInfo.InvariantCulture) }
					};
					logSignal(DvpRails.Tag(ds, ev.tPrev, ev.deg, ev.kind, ev.z) + (ev.trigger ? ":trigger" : ":accept"), ev.dir, ev.close,
						ev.price - ev.dir * DvpAccept.Delta * ev.atr, ctx, false);
				}
			}
		}

		/// <summary>DV-9.3 / DV-10 Tradeable(ds): false when the engine is off or ds is not a DVP stream; Data2/3 false (one Warning) until
		/// DvpConst.P2_PASSED (true since PR-D10, Probe P2 passed 2026-11-02). MT-07 trades the 60m stream only; 240m is diagnostic (DV-7.5) by consumer rule.</summary>
		protected bool dvpTradeable(int ds) { _DvpEngine e = Dvp; return e != null && e.Tradeable(ds); }

		/// <summary>DV-9.4 HtfAccepted(ds, R, dir, N >= 2): DV-8.3 Accepted on stream ds's CLOSED bars as seen from the current Data1 bar
		/// (the newest closed HTF bar first; DV-9.2). rl is a LevelRef from the current dvpRails(ds) call. countTrigger and deltaAtr are
		/// passed by the consumer: DV-8.3 "the engine has no default convention" (Analyst 2 ruling E4 on PR #41: no counting default,
		/// both stay explicit).</summary>
		protected bool dvpHtfAccepted(int ds, LevelRef rl, int dir, int N, bool countTrigger, double deltaAtr)
		{
			if (ds < 2) throw new ArgumentOutOfRangeException("ds", "DV-9.4: HtfAccepted needs an HTF stream (ds >= 2)");
			if (N < 2 || N > DvpAccept.MaxN) throw new ArgumentOutOfRangeException("N", "DV-9.4: N must be 2.." + DvpAccept.MaxN);
			return dvpAccepted(ds, rl, dir, N, countTrigger, deltaAtr);
		}

		/// <summary>DV-9.4 HtfNextRailDistAtr(ds, dir): distance from Data1 C(t-1) to the nearest HTF rail (model rails + lattice, DV-4.9)
		/// strictly beyond it in dir, in the HTF snapshot's ATR(t-1). NaN when off, no HTF fit, or no rail that way.</summary>
		protected double dvpHtfNextRailDistAtr(int ds, int dir)
		{
			_DvpEngine e = Dvp; if (e == null || ds < 2 || Bars.FullSymbolData.Current < 2) return double.NaN;
			_BarRing r = Ring(ds); if (r == null || r.Count == 0) return double.NaN;
			int ago = dvpEndAgo(ds, r);
			DvpSnapshot s = e.Snapshot(ds, r, ago);
			DvpRails rails = s != null ? e.RailsOf(ds, r, ago) : null;
			if (rails == null) return double.NaN;
			DvpLattice lat; dvpConfOf(e, ds, r, ago, s, rails, out lat);   // lattice only through the confluence builder (N2)
			return DvpHtf.NextRailDistAtr(rails, lat, Bars.Close[1], dir, s.atr);   // C(t-1) on Data1: Close[1] closed or intrabar
		}

		/// <summary>DV-10 RailPrice(ds, kind, z): P_t(z); NaN if the rail is absent or there is no fit.</summary>
		protected double dvpRailPrice(int ds, ELevelKind kind, double z)
		{
			_DvpEngine e = Dvp; if (e == null) return double.NaN;
			_BarRing r = Ring(ds); int ago = dvpEndAgo(ds, r);
			DvpRails rails = e.Snapshot(ds, r, ago) != null ? e.RailsOf(ds, r, ago) : null;
			return rails != null ? rails.RailPrice(kind, z) : double.NaN;
		}

		/// <summary>DV-10 Z(ds, price): (price - yhat(u_t)) / sigma; NaN when there is no fit.</summary>
		protected double dvpZ(int ds, double price)
		{
			_DvpEngine e = Dvp; if (e == null) return double.NaN;
			_BarRing r = Ring(ds); int ago = dvpEndAgo(ds, r);
			DvpRails rails = e.Snapshot(ds, r, ago) != null ? e.RailsOf(ds, r, ago) : null;
			return rails != null ? rails.Z(price) : double.NaN;
		}

		/// <summary>DV-5: fills each range's pivots from its PA engine (ring bar numbering) and builds the lattice of snapshot s.
		/// Query time ONLY (dvpConfOf, from the query APIs and the post-PA dvpRailStep): never build the lattice in stepDvp. stepDvp runs before the main PA step and stepExtraPa,
		/// so a shared (hosted) PA engine has not yet stepped the closed bar there and its pivots would be one bar stale.</summary>
		private DvpLattice dvpLattice(_DvpEngine e, int ds, _BarRing r, int ago, DvpSnapshot s)
		{
			int si = Array.IndexOf(DvpConfig.streams, ds);
			DvpStream st = e.Stream(ds);
			if (si < 0 || st == null || st.Pivots == null || s == null || !s.valid) return null;
			IInstrument b = BarsOfData(ds);
			int off = b.FullSymbolData.Current - b.CurrentBar;   // PA numbers bars by CurrentBar, the ring by FullSymbolData.Current
			for (int j = 0; j < st.Pivots.Length; j++) DvpPaBridge.Fill(m_dvpPa[si][j], off, s.endBar, st.Pivots[j]);
			return e.LatticeOf(ds, r, ago);
		}

		/// <summary>DV-5.1: range j's pivot engine on stream ds, strength fibPivot*2^(j-1) (j 1-based), shared with an equal hosted
		/// ExtraPriceAction instance (same pattern as the XMKT leader swing; startExtraPa runs first). Returns the CREATED pa() label.</summary>
		private string startDvpPa(int si, int ds, int j)
		{
			int str = DvpLattice.Strength(DvpConfig, j);
			var c = new PriceActionConfig { enabled = true, dataStream = ds, layers = 1, strength = str, pivotMode = EPivotMode.Fractal,
				minBreakoutLayer = 0, role = "DVP-S" + str };   // layers = 1 needs minBreakoutLayer 0 (Validate: 0..layers-1); breakouts are not read
			presetExtraPriceAction(c);   // futures bases: ApplyPresetDefaults(Futures), as for ExtraPriceAction entries
			string verr = c.Validate();
			if (verr != null) throw new ArgumentException("DvpConfig fib range R" + (j + 1) + ": " + verr);
			var pa = findSharedPa(c, false);
			bool shared = pa != null;
			if (pa == null)
			{
				pa = new _PriceActionEngine { config = c, label = "PA" + ds + "-DVP-S" + str, journal = engineSink(ETraceLevel.Verbose),   /* Coder 2026-11-22 (Analyst #152 recheck: 99% of the MT-07/PS-25 log): the DVP lattice pivot / BOS facts are Verbose */ warnOnce = engineSink(ETraceLevel.Warning) };
				string perr = pa.Configure();
				if (perr != null) throw new ArgumentException(perr);
			}
			m_dvpPa[si][j] = pa;
			return pa.label + (shared ? "(shared)" : "");
		}

		/// <summary>M-DVP start (DV-0.1): after startVpHelpers, which clears the ring requests. Disabled: returns before any
		/// allocation (no ring, no engine). The engine (and every DVP buffer) is constructed here and nowhere else.</summary>
		private void startDvp()
		{
			m_dvp = null; m_dvpQueryWarned = false; m_dvpPa = null; m_dvpLsDay = DateTime.MinValue; m_dvpLsBar = -1;
			if (m_dvpRails != null) { m_dvpRails.Clear(); m_dvpRailPool.Clear(); m_dvpConf.Clear(); m_dvpConfPool.Clear(); }
			if (!DvpConfig.enabled) return;
			if (m_dvpRails == null) { m_dvpRails = new List<LevelRef>(); m_dvpRailPool = new List<LevelRef>(); m_dvpConf = new List<LevelRef>(); m_dvpConfPool = new List<LevelRef>(); }
			List<string> errs = DvpConfig.Validate();   // null when valid
			if (errs != null && errs.Count > 0) throw new ArgumentException("DvpConfig: " + string.Join("; ", errs));
			foreach (int ds in DvpConfig.streams)   // PR-D6 (DV-9.1, DV-7.0): Data2/3 HTF streams, same root as Data1 only
			{
				requireDataStream("DvpConfig.streams", ds);
				string rerr = DvpHtf.RootError(ds, Bars.Info.Name, _MtfMath.SymbolRoot(Bars.Info.Name), BarsOfData(ds).Info.Name, _MtfMath.SymbolRoot(BarsOfData(ds).Info.Name));
				if (rerr != null) throw new ArgumentException(rerr);
			}
			int need = DvpStream.RingNeed(DvpConfig);
			foreach (int ds in DvpConfig.streams) requireRing(ds, need, "DVP");
			string paLabels = null;
			if (DvpConfig.useFib)   // DV-13.3: PA instances only with useFib
			{
				var labels = new List<string>();
				m_dvpPa = new _PriceActionEngine[DvpConfig.streams.Length][];
				for (int si = 0; si < DvpConfig.streams.Length; si++)
				{
					m_dvpPa[si] = new _PriceActionEngine[DvpConfig.fibRanges];
					for (int j = 0; j < DvpConfig.fibRanges; j++) labels.Add(startDvpPa(si, DvpConfig.streams[si], j));
				}
				paLabels = string.Join(",", labels);
			}
			m_dvp = new _DvpEngine(DvpConfig, RunId, _MtfMath.SymbolRoot(Bars.Info.Name).ToUpperInvariant(), tickSize(),
				RollDetection != ERollDetection.Off, rthKnown(), engineSink(ETraceLevel.Journal), engineSink(ETraceLevel.Warning), paLabels);
			m_dvp.info = engineSink(ETraceLevel.Info);   // rev 6 DV-3.10.7: DVP DEGREE change
		}

		/// <summary>M-DVP closed-bar step, after stepVpHelpers filled the rings (O(1) per stream unless the journal is a consumer).</summary>
		private void stepDvp()
		{
			for (int si = 0; si < DvpConfig.streams.Length; si++)
			{
				int ds = DvpConfig.streams[si];
				IInstrument b = BarsOfData(ds);
				if (b.Status != EBarState.Close) continue;
				if (!dvpFeed(ds, b.Time[0])) continue;   // D9: a host may withhold a closed bar from the DVP stream (and its PA engines)
				if (m_dvpPa != null)   // DV-5.1: DVP-owned pivot engines on closed bars; shared (hosted) ones are stepped by stepExtraPa
					for (int j = 0; j < m_dvpPa[si].Length; j++)
					{
						_PriceActionEngine pa = m_dvpPa[si][j];
						if (pa == null || paHosted(pa) || b.CurrentBar == pa.LastBar) continue;
						if (rollResetOn(ds)) pa.OnRoll(b.Time[0]);
						pa.Step(b);
					}
				_BarRing r = Ring(ds);
				if (r == null || r.Count == 0 || r[0].bar != b.FullSymbolData.Current) continue;
				m_dvp.OnBar(ds, r, todHalfDay(r[0].tradingDay));
			}
		}

		/// <summary>PR-D9: true = feed this closed bar of stream ds (bar time in the chart zone) to the DVP stream and its DVP-owned PA
		/// engines. Default: every closed bar. _DvpEngineTest overrides it so no bar on/after the 2025-01-01 holdout is ever fed. Not an [Input].</summary>
		protected virtual bool dvpFeed(int ds, DateTime barTime) { return true; }

		/// <summary>PR-D9: end-of-run DVP lines (DVP RUN, then the DVP CAL table; idempotent), called once at RUN-END. A host overrides it to
		/// write its own summary first (_DvpEngineTest); call base.dvpFinish() to write the engine lines.</summary>
		protected virtual void dvpFinish() { if (m_dvp != null) m_dvp.Finish(); }

		// ---- G0-F PR-F3 (specs/g0-fib-mtf-spec.md §3.2, §5.1.2, §5.2, §6, §7.2, §8, §10.2, §10.3): Fib levels and MTF confluence host ----

		/// <summary>G0-F (§7.2, §10.2): Fib / confluence engine configuration. enabled = false (nothing allocated, one null check per CalcBar).
		/// A derived strategy copies its individual native [Input]s (FibStream1..3, FibPivot, ..., FibWitnessDvp) into it in code and sets
		/// enabled = true. Never an [Input]. Validate runs in StartCalc (one Error line, then FibConfigException; no clamping).</summary>
		protected FibConfig FibConfig { get; } = new FibConfig();

		/// <summary>G0-F §2.3 (B-R51-1): true only when tradingDayKey is the Globex trading day; then a daily Fib bar is also released when a
		/// Data1 bar of a later trading day arrives. False (the safe default) releases daily k only when daily k+1 exists. A derived strategy that
		/// overrides tradingDayKey must not return true unless its key is the Globex trading day.</summary>
		protected virtual bool FibGlobexDayKeyed { get { return false; } }

		/// <summary>G0-F §5.1.2: non-Fib witness groups for the confluence, called on each Data1 closed bar only when Fib is enabled and FibConfMode
		/// is not MtfOnly. Overrides call base first, then add their groups when the matching FibWitness* setting is on. Default body: the M-DVP
		/// rails of every DVP stream (FibWitnessDvp, only when the DVP engine is enabled). NaN, &lt;= 0 and 0 ("not seen yet") are skipped by w.</summary>
		protected virtual void fibWitnesses(FibWitnessList w)
		{
			if (!FibConfig.witnessDvp || m_dvp == null) return;
			foreach (int ds in DvpConfig.streams)
			{
				IReadOnlyList<LevelRef> rails = dvpRails(ds);
				for (int i = 0; i < rails.Count; i++) w.Add(EFibWitness.Dvp, rails[i].price);
			}
		}

		/// <summary>G0-F §5.1.2 / §10.2: bits over EFibWitness of the non-Fib groups this base can add AND whose FibWitness* setting is on (read by
		/// FibConfig.Validate: FibPlusFamily needs one). Overrides OR their groups into base's mask, matching their fibWitnesses override.</summary>
		protected virtual int fibWitnessGroups() { return FibConfig.witnessDvp && DvpConfig.enabled ? 1 << (int)EFibWitness.Dvp : 0; }

		private FibCore m_fib;                       // null unless FibConfig.enabled (§7: engines run only when used)
		private FibHtfFeed m_fibFeed;
		private FibAtr5 m_fibAtr5;
		private FibClusterer m_fibClu;
		private FibWitnessList m_fibWit, m_fibWitPrev;
		private int[] m_fibDs;                       // per slot (0..2): data stream, 0 = off (direct FibStreamN -> FibTfN mapping, rev 1.5.4)
		private bool[] m_fibDaily;
		private string[] m_fibLabels;
		private bool[] m_fibH60;                     // per slot: a 60-minute stream (Minute 60 or Hour 1), for the h60Align label
		private bool m_fibRollReset;
		private string m_fibConfigLine, m_fibWarnLine;
		private int m_fibCallBar = -1;
		private EFibConfSkip m_fibSkip;
		private double m_fibTol = double.NaN;
		private TimeZoneInfo m_fibEt;
		private long m_fibRevision;
		private bool m_fibPubDirty;
		private List<FibLevel>[] m_fibPub;          // published levels per slot (deferred one Data1 bar, T-F22)
		private FibSwingInfo[][] m_fibPubRange;      // published anchor pairs per slot and range (FibSwingInfo is never edited after creation)
		private bool[][] m_fibNear;                  // near-filter membership of m_fibPub (FibNearAtr, strategies only)
		private List<LevelRef>[] m_fibLevelRefs; private List<LevelRef> m_fibLevelPool;
		private List<LevelRef> m_fibConf, m_fibConfPool; private List<FibCluster> m_fibConfClusters;
		private DateTime m_fibLsDay = DateTime.MinValue;
		private int m_fibLsBar = -1;

		/// <summary>G0-F §10.3: current (published, near-filtered) Fib levels of timeframe slot 1..3 (FibStreamN), all ranges. Kind FibRet /
		/// FibExt, quality = the ratio value, tag FIB:&lt;tf&gt;:S&lt;strength&gt;:&lt;ratio&gt;:&lt;rangeId&gt;, createdTime = the τ-bar time on which the set was
		/// created, sourceT0/T1 = the A/B extreme times. Empty when Fib is off, the slot is off, or the 5m ATR is not usable. Reused list.</summary>
		protected IReadOnlyList<LevelRef> FibLevels(int slot)
		{
			if (m_fib == null || slot < 1 || slot > FibConst.StrategySlots) return Array.Empty<LevelRef>();
			return m_fibLevelRefs[slot - 1];
		}

		/// <summary>G0-F §10.3: qualifying confluence clusters (§5.5 with FibConfMode / FibConfMinScore) as FibConf zone LevelRefs, quality = score.</summary>
		protected IReadOnlyList<LevelRef> FibConfluence() { return m_fib == null ? (IReadOnlyList<LevelRef>)Array.Empty<LevelRef>() : m_fibConf; }

		/// <summary>G0-F §10.3: cluster i of FibConfluence() (tfCount, famCount, score, nRanges, WitnessMask); null when out of range.</summary>
		protected FibCluster FibClusterAt(int i) { return m_fib == null || i < 0 || i >= m_fibConfClusters.Count ? null : m_fibConfClusters[i]; }

		/// <summary>G0-F §10.3: number of witness groups within tol of price over the last clustering's candidates, without clustering (0 when not ready).</summary>
		protected int FibScoreAt(double price) { return m_fib == null || !(m_fibTol > 0) ? 0 : m_fibClu.ScoreAt(price, m_fibTol); }

		/// <summary>G0-F §10.3: published anchor pair of doubling range 1..FibRanges in slot 1..3; false when that range is empty.</summary>
		protected bool FibRange(int slot, int range, out FibSwingInfo s)
		{
			s = null;
			if (m_fib == null || slot < 1 || slot > FibConst.StrategySlots || range < 1 || range > m_fib.Ranges) return false;
			s = m_fibPubRange[slot - 1][range - 1];
			return s != null;
		}

		/// <summary>G0-F §10.3: increments whenever a published set (levels, their near filter, or the confluence) changes.</summary>
		protected long FibRevision { get { return m_fibRevision; } }
		/// <summary>G0-F PR-F4 (read-only, for _FibLevelsTest): the strategy 5m Wilder ATR14 the tolerance uses (§5.2), as of the last closed
		/// RTH 5m bucket before the current Data1 bar; NaN while the engine is off or fewer than 14 buckets closed.</summary>
		protected double FibAtr5Value { get { return m_fibAtr5 == null ? double.NaN : m_fibAtr5.Value; } }

		private static EGate0BarUnit fibData1Unit(EResolution t)
		{
			switch (t)
			{
				case EResolution.Tick: return EGate0BarUnit.Tick;
				case EResolution.Second: return EGate0BarUnit.Second;
				case EResolution.Minute: return EGate0BarUnit.Minute;
				default: return EGate0BarUnit.Other;
			}
		}

		private static EFibTfUnit fibTfUnit(EResolution t)
		{
			switch (t)
			{
				case EResolution.Minute: return EFibTfUnit.Minute;
				case EResolution.Hour: return EFibTfUnit.Hour;
				case EResolution.Day: return EFibTfUnit.Day;
				default: return EFibTfUnit.Other;
			}
		}

		/// <summary>Output only (FIB CONFIG tfs=..., tags): 15m, 30m, 1h, D.</summary>
		internal static string FibTfLabel(EFibTfUnit unit, long size)
		{
			string n = size.ToString(CultureInfo.InvariantCulture);
			switch (unit)
			{
				case EFibTfUnit.Minute: return n + "m";
				case EFibTfUnit.Hour: return n + "h";
				case EFibTfUnit.Day: return size == 1 ? "D" : n + "D";
				default: return "?";
			}
		}

		/// <summary>The " dailySession=... h60Align=..." suffix of FIB CONFIG, read on the first calculated bar, after profilesFirstBar has
		/// filled the session fields (at StartCalc the profiles have no sessions yet, so every label read Unknown).</summary>
		private string fibSessionLabels()
		{
			string h60Align = "None", dailySession = "None";
			for (int sl = 0; sl < m_fibDs.Length; sl++)
			{
				int ds = m_fibDs[sl];
				if (ds == 0) continue;
				if (m_fibDaily[sl] && dailySession == "None") dailySession = fibSessionLabel(ds);
				if (m_fibH60[sl] && h60Align == "None") h60Align = fibSessionLabel(ds);
			}
			return " dailySession=" + dailySession + " h60Align=" + h60Align;
		}

		/// <summary>G0-F §3.2 (P-4, P-27): RTH when every session of stream ds (exchange time, M-INSTR profile) spans exactly the profile's RTH
		/// window, Other when sessions exist but differ, Unknown when the profile or its sessions are not available. Label only.</summary>
		private string fibSessionLabel(int ds)
		{
			return FibInstrumentRules.SessionLabel(InstrumentProfileOf(ds));
		}

		/// <summary>G0-F start (§6, §7.2, §10.2): after startDvp (fibWitnessGroups reads DvpConfig.enabled) and buildProfiles (M-INSTR class and
		/// tick). Disabled: returns before any allocation. Every refusal writes one Error line, then throws.</summary>
		private void startFib()
		{
			m_fib = null; m_fibFeed = null; m_fibAtr5 = null; m_fibClu = null; m_fibWit = m_fibWitPrev = null;
			m_fibConfigLine = m_fibWarnLine = null; m_fibCallBar = -1; m_fibSkip = EFibConfSkip.None; m_fibTol = double.NaN;
			m_fibRevision = 0; m_fibPubDirty = false; m_fibLsDay = DateTime.MinValue; m_fibLsBar = -1;
			if (!FibConfig.enabled) return;
			string sym = Bars.Info.Name;
			Action<string> err = msg => traceAlways(ETraceLevel.Error, sym, msg);
			InstrumentProfile p = InstrumentProfileOf(1);
			if (p == null) { err(FibInstrumentRules.NullProfileError); throw new InvalidOperationException(FibInstrumentRules.NullProfileError); }
			string refuse = FibInstrumentRules.RefusalReason(p.assetClass);
			if (refuse != null)
				throw InstrumentError.Fail(err, p.Subject(FibInstrumentRules.Engine), refuse, "class=" + InstrumentText.ClassName(p.assetClass), FibInstrumentRules.Action);

			var f = new FibHostFacts();
			var r1 = Bars.Info.Resolution;
			f.data1Regular = r1.ChartType == ChartType.Regular;
			f.data1Unit = fibData1Unit(r1.Type);
			f.data1Size = (long)r1.Size;
			f.data1Label = (f.data1Regular ? "Regular " : "non-Regular ") + f.data1Unit.ToString() + " " + f.data1Size.ToString(CultureInfo.InvariantCulture);
			f.htfStreams = HtfStreams ?? new int[0];
			var facts = new List<FibStreamFacts>();
			for (int ds = 2; ds <= MaxDataStream; ds++)
			{
				if (!IsExist(ds)) continue;
				var r = BarsOfData(ds).Info.Resolution;
				facts.Add(new FibStreamFacts(ds, r.ChartType == ChartType.Regular, fibTfUnit(r.Type), (long)r.Size));
			}
			f.streams = facts.ToArray();
			f.nonFibGroups = fibWitnessGroups();
			FibConfig.Check(f, err, w => m_fibWarnLine = w);   // Error + FibConfigException on any violation; the MtfOnly Warning is written on the first bar

			int slots = FibConst.StrategySlots;
			m_fibDs = new int[slots]; m_fibDaily = new bool[slots]; m_fibLabels = new string[slots]; m_fibH60 = new bool[slots];
			for (int sl = 0; sl < slots; sl++)
			{
				int ds = FibConfig.Stream(sl);
				m_fibDs[sl] = ds;
				if (ds == 0) { m_fibLabels[sl] = "off"; continue; }
				FibStreamFacts sf = facts.Find(q => q.ds == ds);
				m_fibLabels[sl] = FibTfLabel(sf.unit, sf.size);
				m_fibDaily[sl] = sf.unit == EFibTfUnit.Day;
				m_fibH60[sl] = sf.DurationKey == 60;
			}
			EPivotTieRule tie = FibInstrumentRules.TieRule(p.assetClass);
			m_fibRollReset = FibInstrumentRules.RollReset(p.assetClass);
			double tick = p.tick > 0 ? p.tick : tickSize();
			FibCoreSettings cs = FibConfig.CoreSettings(tick, tie, m_fibLabels);
			m_fib = new FibCore(cs) { journal = engineSink(ETraceLevel.Journal), info = engineSink(ETraceLevel.Info), debug = engineSink(ETraceLevel.Debug) };
			m_fibFeed = new FibHtfFeed(slots);
			m_fibAtr5 = new FibAtr5(m_fibRollReset);
			m_fibClu = new FibClusterer();
			m_fibWit = new FibWitnessList { tick = tick }; m_fibWitPrev = new FibWitnessList { tick = tick };
			m_fibEt = findTz("Eastern Standard Time");   // the 5m ATR's RTH buckets are Eastern (§5.2, Gate0Bucket / IsRthTime)
			if (m_fibPub == null)
			{
				m_fibPub = new List<FibLevel>[slots]; m_fibLevelRefs = new List<LevelRef>[slots]; m_fibNear = new bool[slots][];
				for (int sl = 0; sl < slots; sl++) { m_fibPub[sl] = new List<FibLevel>(); m_fibLevelRefs[sl] = new List<LevelRef>(); m_fibNear[sl] = new bool[0]; }
				m_fibLevelPool = new List<LevelRef>(); m_fibConf = new List<LevelRef>(); m_fibConfPool = new List<LevelRef>(); m_fibConfClusters = new List<FibCluster>();
			}
			m_fibPubRange = new FibSwingInfo[slots][];
			for (int sl = 0; sl < slots; sl++)
			{
				m_fibPub[sl].Clear(); m_fibLevelPool.AddRange(m_fibLevelRefs[sl]); m_fibLevelRefs[sl].Clear(); m_fibNear[sl] = new bool[0];
				m_fibPubRange[sl] = new FibSwingInfo[cs.ranges];
			}
			m_fibConfPool.AddRange(m_fibConf); m_fibConf.Clear(); m_fibConfClusters.Clear();

			var strengths = new List<string>(); for (int j = 1; j <= cs.ranges; j++) strengths.Add(cs.Strength(j).ToString(CultureInfo.InvariantCulture));
			int groups = 0; for (int sl = 0; sl < slots; sl++) if (m_fibDs[sl] != 0) groups |= 1 << sl;
			if (FibConfig.mode != EFibConfMode.MtfOnly) groups |= f.nonFibGroups & ~FibConst.FibGroupMask;
			var wn = new List<string>(); for (int g = 0; g <= (int)EFibWitness.Dvp; g++) if ((groups & (1 << g)) != 0) wn.Add(((EFibWitness)g).ToString());
			m_fibConfigLine = "FIB CONFIG class=" + InstrumentText.ClassName(p.assetClass) + " root=" + p.root + " tick=" + FibConst.Num(tick) + " tie=" + tie.ToString()
				+ " tfs=" + string.Join("|", m_fibLabels) + " pivot=" + cs.pivot + " ranges=" + cs.ranges + " strengths=" + string.Join("|", strengths)
				+ " look=" + cs.lookMult + " minLegAtr=" + FibConst.Num(cs.minLegAtr) + " legPctl=" + FibConst.Num(cs.minLegPctl) + " legCalibN=" + cs.legCalibN
				+ " ratios=" + FibRatios.MaskText(cs.ratioMask) + " mode=" + FibConfig.mode.ToString() + " tolAtr=" + FibConst.Num(FibConfig.tolAtr)
				+ " atr5=Wilder" + FibAtr5.Length + "x" + FibAtr5.Minutes + "mRTH minScore=" + FibConfig.minScore + " nearAtr=" + FibConst.Num(FibConfig.nearAtr)
				+ " witnesses=" + string.Join("|", wn);   // dailySession / h60Align are appended on the first bar (fibSessionLabels): sessions exist only then
		}

		/// <summary>G0-F closed-bar step (§3.2, §5.2, §7.3), once per closed Data1 bar, after the DVP and PA steps (DVP rails current):
		/// 1) publish the revision held from the previous call (usable strictly after createdTime, T-F22); 2) the 5m ATR as of the last closed
		/// 5m bucket before this bar, and the FIB CONF skip transition; 3) roll reset (futures, rollOn(1)); 4) witnesses and clustering on the
		/// published set; 5) feed every active slot's closed (intraday) or released (daily) bars through FibHtfFeed; 6) hold the new revision.</summary>
		private void stepFib()
		{
			if (Bars.Status != EBarState.Close || Bars.CurrentBar == m_fibCallBar) return;
			m_fibCallBar = Bars.CurrentBar;
			if (m_fibConfigLine != null) { if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, m_fibConfigLine + fibSessionLabels()); m_fibConfigLine = null; }
			if (m_fibWarnLine != null) { if (traceOn(ETraceLevel.Warning)) trace(ETraceLevel.Warning, m_fibWarnLine); m_fibWarnLine = null; }
			DateTime t1 = Bars.Time[0];
			if (m_fibFeed.BeginCall()) fibPublish();
			double atr5 = m_fibAtr5.Value;
			EFibConfSkip skip;
			double tol = Function.FibConfluence.Tolerance(FibConfig.tolAtr, atr5, out skip);
			string skipLine = Function.FibConfluence.SkipTransition(ref m_fibSkip, skip, atr5);
			if (skipLine != null && traceOn(ETraceLevel.Debug)) trace(ETraceLevel.Debug, skipLine);
			bool roll = m_fibRollReset && rollOn(1);
			if (roll) m_fib.OnRoll(t1);
			m_fibAtr5.Bar(ToZone(t1, m_fibEt), Bars.Open[0], Bars.High[0], Bars.Low[0], Bars.Close[0], Bars.Volume[0], roll);
			fibConfluenceStep(tol, atr5, Bars.Close[0], t1);
			for (int sl = 0; sl < m_fibDs.Length; sl++) if (m_fibDs[sl] != 0) fibFeedSlot(sl, t1);
			m_fibFeed.Hold(m_fib.Revision);
		}

		/// <summary>§3.2 feed of one slot: intraday n = CurrentBar - HtfClosedIndex (M-MTF closed rule); daily n = the §2.3 release rule, each
		/// daily bar stamped with this call's Data1 time (FIB DAILYSTAMP). Missed bars are replayed oldest first; bars older than MaxBarsBack
		/// allows are counted as dropped (Info on the first feed, Warning on later gaps).</summary>
		private void fibFeedSlot(int sl, DateTime t1)
		{
			int ds = m_fibDs[sl];
			IInstrument b = BarsOfData(ds);
			int cur = b.CurrentBar, n;
			if (m_fibDaily[sl]) n = FibHtfFeed.DailyReleased(cur, FibGlobexDayKeyed, tradingDayKey(t1), tradingDayKey(b.Time[0]));
			else { EBarState st = b.Status; n = FibHtfFeed.ClosedBarNumber(cur, st == EBarState.Close, st == EBarState.None, b.Time[0], t1); }
			int maxBack = Math.Max(0, ExecInfo.MaxBarsBack - (cur - n));
			FibFeedPlan plan = m_fibFeed.Plan(sl, n, maxBack);
			if (plan.action == EFibFeedAction.Skip) return;
			if (plan.dropped > 0)
			{
				bool first = m_fibFeed.LastFed(sl) == 0;
				ETraceLevel lvl = first ? ETraceLevel.Info : ETraceLevel.Warning;
				if (traceOn(lvl)) trace(lvl, "FIB FEED dropped tf=" + m_fibLabels[sl] + " ds=" + ds + " n=" + n + " dropped=" + plan.dropped + " maxBack=" + maxBack
					+ (first ? " (history before MaxBarsBack is not read)" : " (closed bars missed beyond MaxBarsBack)"));
			}
			bool dbg = m_fibDaily[sl] && traceOn(ETraceLevel.Debug);
			for (int k = plan.first; k <= plan.last; k++)
			{
				int ago = cur - k;
				DateTime t = m_fibDaily[sl] ? t1 : b.Time[ago];
				if (dbg) trace(ETraceLevel.Debug, "FIB DAILYSTAMP ds=" + ds + " n=" + k + " stamp=" + FibConst.Time(b.Time[ago]) + " seenClosedAt=" + FibConst.Time(t1));
				m_fib.Add(sl, k, t, b.Open[ago], b.High[ago], b.Low[ago], b.Close[ago], b.Volume[ago]);
				m_fibFeed.Fed(sl, k);
			}
		}

		/// <summary>Deferred publish (T-F22): copies the core's sets as they were after the previous call's feed.</summary>
		private void fibPublish()
		{
			for (int sl = 0; sl < m_fibPub.Length; sl++)
			{
				m_fibPub[sl].Clear();
				m_fib.CollectLevels(sl, m_fibPub[sl]);
				for (int j = 1; j <= m_fib.Ranges; j++) { FibSwingInfo s; m_fib.Range(sl, j, out s); m_fibPubRange[sl][j - 1] = s; }
			}
			m_fibPubDirty = true;
			m_fibRevision++;
		}

		/// <summary>§5.2–§5.5 on the published set: near filter (FibNearAtr · ATR5 around the last close; nothing is near while ATR5 is NaN or 0),
		/// witnesses (not in MtfOnly), clustering (seed ref = the last Data1 close) and the qualifying clusters. Re-clusters only when the
		/// published set, its near membership, the rounded witness set or the tolerance changed (§7.3).</summary>
		private void fibConfluenceStep(double tol, double atr5, double close, DateTime t1)
		{
			bool nearChanged = false;
			for (int sl = 0; sl < m_fibPub.Length; sl++)
			{
				List<FibLevel> pub = m_fibPub[sl];
				if (m_fibNear[sl].Length != pub.Count) { m_fibNear[sl] = new bool[pub.Count]; nearChanged = true; }
				for (int i = 0; i < pub.Count; i++)
				{
					bool near = Function.FibConfluence.Near(pub[i].price, close, FibConfig.nearAtr, atr5);
					if (near != m_fibNear[sl][i]) { m_fibNear[sl][i] = near; nearChanged = true; }
				}
			}
			bool witChanged = false;
			if (FibConfig.mode != EFibConfMode.MtfOnly)
			{
				m_fibWit.Clear();
				fibWitnesses(m_fibWit);
				if (!m_fibWit.SameAs(m_fibWitPrev)) { m_fibWitPrev.CopyFrom(m_fibWit); witChanged = true; }
			}
			bool tolChanged = !(tol == m_fibTol || (double.IsNaN(tol) && double.IsNaN(m_fibTol)));
			if (!m_fibPubDirty && !nearChanged && !witChanged && !tolChanged) return;
			bool levelsChanged = m_fibPubDirty || nearChanged;
			m_fibPubDirty = false; m_fibTol = tol;
			if (levelsChanged) fibBuildLevelRefs();

			m_fibClu.Clear();
			int prevConf = m_fibConf.Count; double prevSig = fibConfSignature();
			m_fibConfPool.AddRange(m_fibConf); m_fibConf.Clear(); m_fibConfClusters.Clear();
			if (tol > 0)
			{
				for (int sl = 0; sl < m_fibPub.Length; sl++)
					for (int i = 0; i < m_fibPub[sl].Count; i++)
						if (m_fibNear[sl][i]) m_fibClu.Add(m_fibPub[sl][i].price, (EFibWitness)sl, m_fibPub[sl][i].rangeId);
				if (FibConfig.mode != EFibConfMode.MtfOnly)
					for (int i = 0; i < m_fibWitPrev.Count; i++) m_fibClu.Add(m_fibWitPrev.Price(i), m_fibWitPrev.Group(i), -1);
				int n = m_fibClu.Cluster(tol, close);
				FibCluster top = null;
				for (int c = 0; c < n; c++)
				{
					FibCluster cl = m_fibClu.At(c);
					if (!Function.FibConfluence.Qualifies(cl, FibConfig.mode, FibConfig.minScore)) continue;
					var copy = new FibCluster { price = cl.price, lo = cl.lo, hi = cl.hi, tfMask = cl.tfMask, famMask = cl.famMask, tfCount = cl.tfCount, famCount = cl.famCount,
						score = cl.score, nRanges = cl.nRanges, size = cl.size, hasFib = cl.hasFib };
					m_fibConfClusters.Add(copy);
					LevelRef z = fibTakeRef(m_fibConfPool);
					z.kind = ELevelKind.FibConf; z.price = cl.price; z.lo = cl.lo; z.hi = cl.hi; z.createdTime = t1; z.sourceT0 = t1; z.sourceT1 = t1; z.dataStream = 1;
					z.tag = "FIBCONF:S" + cl.score + ":T" + cl.tfCount + ":F" + cl.famCount + ":R" + cl.nRanges; z.quality = cl.score;
					z.crossesRoll = false; z.isRollWindow = IsRollWindow(tradingDayKey(t1));
					m_fibConf.Add(z);
					if (top == null || cl.score > top.score) top = cl;
				}
				if (traceOn(ETraceLevel.Debug))
					trace(ETraceLevel.Debug, "FIB CONF n=" + m_fibConf.Count + " clusters=" + n + " candidates=" + m_fibClu.CandidateCount + " tol=" + FibConst.Num(tol)
						+ (top == null ? " top: none" : " top: score=" + top.score + " tf=" + top.tfCount + " fam=" + top.famCount + " nRanges=" + top.nRanges + " px=" + FibConst.Num(top.price)));
			}
			if (levelsChanged || m_fibConf.Count != prevConf || fibConfSignature() != prevSig) m_fibRevision++;
		}

		private double fibConfSignature()
		{
			double s = 0;
			for (int i = 0; i < m_fibConf.Count; i++) s = s * 31 + m_fibConf[i].price * 7 + m_fibConf[i].quality;
			return s;
		}

		private static LevelRef fibTakeRef(List<LevelRef> pool)
		{
			if (pool.Count == 0) return new LevelRef();
			LevelRef r = pool[pool.Count - 1]; pool.RemoveAt(pool.Count - 1); return r;
		}

		/// <summary>FibLevels(slot) LevelRefs from the published, near-filtered levels (pooled LevelRef objects).</summary>
		private void fibBuildLevelRefs()
		{
			for (int sl = 0; sl < m_fibPub.Length; sl++)
			{
				List<LevelRef> outp = m_fibLevelRefs[sl];
				m_fibLevelPool.AddRange(outp); outp.Clear();
				List<FibLevel> pub = m_fibPub[sl];
				for (int i = 0; i < pub.Count; i++)
				{
					if (!m_fibNear[sl][i]) continue;
					FibLevel lv = pub[i];
					LevelRef r = fibTakeRef(m_fibLevelPool);
					r.kind = lv.kind == EFibRatioKind.Extension ? ELevelKind.FibExt : ELevelKind.FibRet;
					r.price = r.lo = r.hi = lv.price; r.createdTime = lv.createdTime; r.sourceT0 = lv.aTime; r.sourceT1 = lv.bTime; r.dataStream = m_fibDs[sl];
					r.tag = "FIB:" + m_fibLabels[sl] + ":S" + lv.strength.ToString(CultureInfo.InvariantCulture) + ":" + lv.ratio.ToString() + ":" + lv.rangeId.ToString(CultureInfo.InvariantCulture);
					r.quality = FibRatios.Value(lv.ratio);
					r.crossesRoll = false;   // §2.5: the core resets at every roll, so no swing spans a splice
					r.isRollWindow = IsRollWindow(tradingDayKey(lv.createdTime));
					outp.Add(r);
				}
			}
		}

		/// <summary>G0-F §10.3 A2-33 hook (LevelStudyConfig.enabled and Fib enabled): on the first closed Data1 bar of each new tradingDayKey, every
		/// published FibRet / FibExt / FibConf level goes to levelStudyAdd(StudyType, price, 1, quality, tag), as M-DVP DV-12.1 does; roll-window
		/// levels are not added (DV-12.2). Runs after stepLevelStudy, so levels are first evaluated on the next bar.</summary>
		private void fibLevelStudyStep()
		{
			if (Bars.Status != EBarState.Close || Bars.CurrentBar == m_fibLsBar) return;
			m_fibLsBar = Bars.CurrentBar;
			if (m_levelStudyLastBar != Bars.CurrentBar) return;
			DateTime day = tradingDayKey(Bars.Time[0]);
			if (day == m_fibLsDay) return;
			m_fibLsDay = day;
			for (int sl = 1; sl <= FibConst.StrategySlots; sl++) fibLevelStudyAdd(FibLevels(sl));
			fibLevelStudyAdd(FibConfluence());
		}

		private void fibLevelStudyAdd(IReadOnlyList<LevelRef> src)
		{
			for (int i = 0; i < src.Count; i++)
			{
				LevelRef r = src[i];
				if (r == null || double.IsNaN(r.price) || double.IsInfinity(r.price) || r.crossesRoll || r.isRollWindow) continue;
				levelStudyAdd(r.StudyType, r.price, 1, r.quality, r.tag);
			}
		}

		/// <summary>Phase 3 S5: extra PRICEACTION instances (e.g. a Data2 swing structure), empty by default. Each entry needs enabled = true,
		/// a dataStream and a non-empty unique role; label PA{ds}-{role}. Futures bases apply the Futures preset PER FIELD (ruling 1): each
		/// preset-owned field (tieRule, volumeIncludesCurrent) the entry left at its Library default takes the Futures value, a field the entry
		/// changed stays its own; an explicit ApplyPreset(...) on the entry means it took over completely and the base preset is skipped. Entries equal in (dataStream, Canon()) to the main, the AVWAP or
		/// another entry share one instance. Steps on its own stream's closed bars; OnRoll when rollOn(dataStream).</summary>
		protected List<PriceActionConfig> ExtraPriceAction { get; } = new List<PriceActionConfig>();
		private List<KeyValuePair<string, _PriceActionEngine>> m_paExtra;   // role -> engine (may be m_pa or another entry's engine)
		private List<_PriceActionEngine> m_paHosted;                         // distinct engines stepped by stepExtraPa (never m_pa)
		private List<string> m_paCreatedLog;                                 // journalled on the first CalcBar (no trace in StartCalc)
		private bool m_paForWarned;

		/// <summary>Futures bases override to apply their preset to ExtraPriceAction entries.</summary>
		protected virtual void presetExtraPriceAction(PriceActionConfig c) { }

		/// <summary>PRICEACTION instance by stream and role: role null/empty = the main engine when on that stream; else the ExtraPriceAction
		/// entry with that role on that stream. Null (one-time warning) when none.</summary>
		internal _PriceActionEngine PriceActionFor(int dataStream, string role = null)
		{
			if (string.IsNullOrEmpty(role)) { if (m_pa != null && PriceActionConfig.dataStream == dataStream) return m_pa; }
			else if (m_paExtra != null) foreach (var kv in m_paExtra) if (kv.Key == role && kv.Value.config.dataStream == dataStream) return kv.Value;
			if (!m_paForWarned) { m_paForWarned = true; if (traceOn(ETraceLevel.Warning)) trace(ETraceLevel.Warning, $"PriceActionFor(Data{dataStream}, {(string.IsNullOrEmpty(role) ? "main" : role)}) queried but no such instance exists"); }
			return null;
		}

		/// <summary>Shared lookup over the main engine and the hosted extras by (dataStream, Canon()).</summary>
		private _PriceActionEngine findSharedPa(PriceActionConfig c, bool includeMain)
		{
			string canon = c.Canon();
			if (includeMain && m_pa != null && m_pa.config.dataStream == c.dataStream && m_pa.config.Canon() == canon) return m_pa;
			if (m_paHosted != null) foreach (var e in m_paHosted) if (e.config.dataStream == c.dataStream && e.config.Canon() == canon) return e;
			return null;
		}

		private void startExtraPa()
		{
			m_paExtra = null; m_paHosted = null; m_paCreatedLog = null; m_paForWarned = false;
			if (ExtraPriceAction.Count == 0) return;
			m_paExtra = new List<KeyValuePair<string, _PriceActionEngine>>(); m_paHosted = new List<_PriceActionEngine>(); m_paCreatedLog = new List<string>();
			var roles = new HashSet<string>();
			foreach (var c in ExtraPriceAction)
			{
				if (c == null) throw new ArgumentException("ExtraPriceAction: null entry");
				if (!c.enabled) throw new ArgumentException($"ExtraPriceAction({c.role}): enabled=false");
				if (string.IsNullOrEmpty(c.role)) throw new ArgumentException("ExtraPriceAction: role is required");
				if (!roles.Add(c.role)) throw new ArgumentException($"ExtraPriceAction: duplicate role {c.role}");
				requireDataStream("ExtraPriceAction(" + c.role + ").dataStream", c.dataStream);
				if (!c.presetApplied) presetExtraPriceAction(c);   // per field (ruling 1)
				string verr = c.Validate();
				if (verr != null) throw new ArgumentException($"ExtraPriceAction({c.role}): {verr}");
				var pa = findSharedPa(c, true);
				bool shared = pa != null;
				if (pa == null)
				{
					pa = new _PriceActionEngine { config = c, label = "PA" + c.dataStream + "-" + c.role,
						trace = engineSink(ETraceLevel.Debug), journal = engineSink(ETraceLevel.Journal), warnOnce = engineSink(ETraceLevel.Warning) };
					string err = pa.Configure();
					if (err != null) throw new ArgumentException(err);
					m_paHosted.Add(pa);
				}
				m_paExtra.Add(new KeyValuePair<string, _PriceActionEngine>(c.role, pa));
				m_paCreatedLog.Add($"PA{c.dataStream}-{c.role} created strength({c.strength}) layers({c.layers}) shared({(shared ? 1 : 0)})" + (shared ? $" with({pa.label})" : ""));
			}
		}

		private void stepExtraPa()
		{
			if (m_paCreatedLog != null)
			{
				Action<string> j = engineSink(ETraceLevel.Journal);
				if (j != null) foreach (var l in m_paCreatedLog) j(l);
				m_paCreatedLog = null;
			}
			foreach (var pa in m_paHosted)
			{
				IInstrument b = BarsOfData(pa.config.dataStream);
				if (b.Status == EBarState.Close && b.CurrentBar != pa.LastBar && rollResetOn(pa.config.dataStream))
				{
					pa.OnRoll(b.Time[0]);   // engine journals "{label} roll reset at ..."
					Action<string> j = engineSink(ETraceLevel.Journal);   // ruling 2: name every consumer of the shared instance
					if (j != null) j($"{pa.label} roll reset Data{pa.config.dataStream} at {b.Time[0]:yyyy-MM-dd HH:mm:ss} consumers({paConsumers(pa)})");
				}
				pa.Step(b);
			}
		}

		private string paConsumers(_PriceActionEngine pa)
		{
			var l = new List<string>();
			foreach (var kv in m_paExtra) if (kv.Value == pa) l.Add(kv.Key);
			if (pa == m_avwapPa) l.Add("AVWAP");
			if (m_xmkt != null) for (int i = 0; i < m_xmkt.Length; i++) if (m_xmktPa[i] == pa) l.Add("XMKT-" + m_xmkt[i].config.role);
			if (m_dvpPa != null && Array.Exists(m_dvpPa, row => Array.IndexOf(row, pa) >= 0)) l.Add("DVP");
			return string.Join(",", l);
		}

		private bool paHosted(_PriceActionEngine e) { return m_paHosted != null && m_paHosted.Contains(e); }

		/// <summary>§0.1 rule 3: lazy dependents (M-AVWAP swing/breakout anchors, M-XMKT leader swing) force the engine on.</summary>
		protected virtual bool priceActionRequired() { return false; }

		/// <summary>M-AVWAP (§2): event anchors to maintain. None (default) = manager not created. Set in a derived Create()/ctor.</summary>
		protected EAvwapAnchor AvwapEvents { get; set; } = EAvwapAnchor.None;
		/// <summary>M-AVWAP limits (maxAnchors, maxAgeSessions, bands, slope, stream, gap/climax thresholds).</summary>
		protected AvwapLimits AvwapLimits { get; } = new AvwapLimits();
		private _AvwapManager m_avwap;
		private _PriceActionEngine m_avwapPa;   // PRICEACTION instance feeding the anchors (shared with m_pa when on the same stream)
		private bool m_avwapQueryWarned;

		/// <summary>M-AVWAP manager, or null when AvwapEvents == None.</summary>
		internal _AvwapManager AvwapManager
		{
			get
			{
				if (m_avwap == null && !m_avwapQueryWarned) { m_avwapQueryWarned = true; if (traceOn(ETraceLevel.Warning)) trace(ETraceLevel.Warning, "AvwapManager queried but AvwapEvents is None (manager not created)"); }
				return m_avwap;
			}
		}

		/// <summary>M-AVWAP GapOpen: is the bar in regular trading hours? Default true (every bar); the futures base uses the CME RTH window.</summary>
		protected virtual bool isRthBar(DateTime barTime) { return true; }

		// ---- M-TOD (§4): time-of-day normalisers on Data1 closed bars. ----

		/// <summary>M-TOD metrics to normalise (None = engine not created, unless an M-AVWAP VolumeClimax anchor needs Volume).</summary>
		protected ETodMetric TodMetrics { get; set; } = ETodMetric.None;
		/// <summary>M-TOD: completed sessions kept per bucket (20).</summary>
		protected int TodSessions { get; set; } = 20;
		/// <summary>M-TOD: sessions needed before a bucket norm is valid (10).</summary>
		protected int TodMinSessions { get; set; } = 10;
		/// <summary>M-TOD bucket size in minutes; 0 (default) = the Data1 bar size for minute charts, else 1 (clock minute).</summary>
		protected int TodBucketMinutes { get; set; } = 0;
		private _TodNormaliser m_tod;
		private bool m_todQueryWarned;
		private double m_todPrevClose = double.NaN;

		/// <summary>M-TOD normaliser, or null when not enabled.</summary>
		internal _TodNormaliser TodNormaliser
		{
			get
			{
				if (m_tod == null && !m_todQueryWarned) { m_todQueryWarned = true; if (traceOn(ETraceLevel.Warning)) trace(ETraceLevel.Warning, "TodNormaliser queried but TodMetrics is None (engine not created)"); }
				return m_tod;
			}
		}

		/// <summary>M-TOD: minutes since the exchange session open for a bar (end) time. Default: the sessionClock() time of day;
		/// the futures base counts from the 18:00 ET Globex open.</summary>
		protected virtual int todMinuteOfSession(DateTime barTime) { return (int)sessionClock(barTime).TotalMinutes; }
		/// <summary>M-TOD: session excluded from the norms (half-day / holiday session). Default false; the futures base uses the CME table.</summary>
		protected virtual bool todHalfDay(DateTime sessionDate) { return false; }
		/// <summary>M-TOD delta (Q1): the VPF-5 footprint of this closed Data1 bar and its FlowQuality tier (lower = better); NaN when
		/// unavailable (order flow off: OrderFlowEnabled = false). Brings the flow engine up to date first (it is idempotent per tick and per
		/// closed bar). BarUpDown / Unavailable are never used for signals: NaN. T-OF1: moved from the futures base (F-OF host region).</summary>
		protected virtual double todDelta(out int tier)
		{
			tier = -1;
			if (m_flow == null) return double.NaN;
			updateOrderFlow();
			_OrderFlow.FootprintBar fb;
			lock (m_of.Lock) fb = m_flow.Closed(0);
			if (fb == null || fb.BarNumber != Bars.FullSymbolData.Current) return double.NaN;
			if (fb.Source == _OrderFlow.FlowSource.BarUpDown || fb.Source == _OrderFlow.FlowSource.Unavailable) return double.NaN;
			tier = (int)fb.Quality;
			return fb.Delta;
		}

		private void startTod()
		{
			m_todQueryWarned = false;
			m_tod = null;
			m_todPrevClose = double.NaN;
			ETodMetric metrics = TodMetrics;
			if ((AvwapEvents & EAvwapAnchor.VolumeClimax) != 0 && AvwapLimits.dataStream == 1) metrics |= ETodMetric.Volume;   // §0.1 rule 3
			if ((AvwapEvents != EAvwapAnchor.None) && (AvwapLimits.placebos & EAvwapPlacebo.P2) != 0 && AvwapLimits.dataStream == 1) metrics |= ETodMetric.Volume;   // S3: P2 slot pools
			if (metrics == ETodMetric.None) return;
			int bucket = TodBucketMinutes;
			if (bucket <= 0) { Resolution r = Bars.Info.Resolution; bucket = r.Type == EResolution.Minute && r.Size > 0 ? (int)r.Size : 1; }   // Resolution.Size is uint
			var t = new _TodNormaliser { metrics = metrics, sessions = TodSessions, minSessions = TodMinSessions, bucketMinutes = bucket, label = "TOD",
				journal = engineSink(ETraceLevel.Journal), warnOnce = engineSink(ETraceLevel.Warning) };
			string err = t.Configure();
			if (err != null) throw new ArgumentException(err);
			m_tod = t;
		}

		private void stepTod()
		{
			if (Bars.Status != EBarState.Close) return;
			DateTime time = Bars.Time[0], day = tradingDayKey(time);
			double h = Bars.High[0], l = Bars.Low[0], c = Bars.Close[0];
			bool splice = rollSpliceOn();   // the bar that carries the contract jump (owner ruling 2026-11-23); = rollOn(1) outside Table
			double tr = double.IsNaN(m_todPrevClose) ? h - l : Math.Max(h, m_todPrevClose) - Math.Min(l, m_todPrevClose);
			int tier = -1;
			double delta = (TodMetrics & ETodMetric.Delta) != 0 ? todDelta(out tier) : double.NaN;
			if (m_tod.Add(Bars.CurrentBar, new TodSample { sessionDate = day, minuteOfSession = todMinuteOfSession(time), halfDay = todHalfDay(day), splice = splice,
				volume = Bars.Volume[0], delta = delta, range = h - l, trueRange = tr, deltaTier = tier }))
				m_todPrevClose = c;
		}

		// ---- M-DAILY (§5): daily / weekly context. ----

		/// <summary>M-DAILY: set true by a consumer (derived strategy) to create the daily context. Default false = engine not created.</summary>
		protected bool NeedsDaily { get; set; } = false;
		/// <summary>M-DAILY configuration (dataStream 0 = aggregate Data1 per trading day; weeklyStream; ATR/SMA/RSI/TSMOM lengths).</summary>
		protected DailyConfig DailyConfig { get; } = new DailyConfig();
		private _DailyContext m_daily;
		private bool m_dailyQueryWarned;
		private int m_dailyLastStreamBar, m_dailyLastWeekBar;
		private DateTime m_dailyAggDay; private double m_dailyAggO, m_dailyAggH, m_dailyAggL, m_dailyAggC;
		private double m_dailyTodayOpen = double.NaN; private DateTime m_dailyTodayKey = DateTime.MinValue;
		private readonly _RthCloseSelector m_dailyRth = new _RthCloseSelector();   // S2: RTH close of the aggregated day
		private bool m_dailyBasisLogged, m_rollKeyWarned;

		/// <summary>M-DAILY context, or null when NeedsDaily is false.</summary>
		internal _DailyContext DailyContext
		{
			get
			{
				if (m_daily == null && !m_dailyQueryWarned) { m_dailyQueryWarned = true; if (traceOn(ETraceLevel.Warning)) trace(ETraceLevel.Warning, "DailyContext queried but NeedsDaily is false (engine not created)"); }
				return m_daily;
			}
		}

		/// <summary>M-DAILY: today's gap vs the (roll-adjusted) previous daily close; NaN when not available.</summary>
		protected double DailyGapPct { get { return m_daily == null ? double.NaN : m_daily.GapPct(m_dailyTodayOpen); } }

		/// <summary>M6c. Futures and stocks are 252, so an ES/MES profile does not change the defaults. Crypto is 365, spot FX is 260.</summary>
		void applyYearLength()
		{
			InstrumentProfile p = InstrumentProfileOf(1);
			if (p == null || p.sessionsPerYear < 1) return;
			DailyConfig.ApplySessionsPerYear(p.sessionsPerYear);
			RegimeConfig.sessionsPerYear = p.sessionsPerYear;
		}

		private void startDaily()
		{
			m_dailyQueryWarned = false;
			m_daily = null;
			m_dailyLastStreamBar = m_dailyLastWeekBar = int.MinValue;
			m_dailyAggDay = DateTime.MinValue; m_dailyTodayOpen = double.NaN; m_dailyTodayKey = DateTime.MinValue;
			m_dailyRth.Observe(DateTime.MinValue, false, double.NaN); m_dailyBasisLogged = false; m_rollKeyWarned = false;
			if (!NeedsDaily) return;
			applyYearLength();
			if (DailyConfig.dataStream > 0) requireDataStream("DailyConfig.dataStream", DailyConfig.dataStream);
			if (DailyConfig.weeklyStream > 0) requireDataStream("DailyConfig.weeklyStream", DailyConfig.weeklyStream);
			var d = new _DailyContext { config = DailyConfig, label = "DAILY", journal = engineSink(ETraceLevel.Journal), warnOnce = engineSink(ETraceLevel.Warning) };
			string err = d.Configure();
			if (err != null) throw new ArgumentException(err);
			m_daily = d;
		}

		/// <summary>Data1 closed bar: today's open, roll flag, and (fallback) the per-trading-day aggregate; or the daily stream's closed bar.</summary>
		private void stepDaily()
		{
			if (Bars.Status != EBarState.Close) return;
			DateTime t = Bars.Time[0], key = tradingDayKey(t);
			bool roll = rollOn(1);
			// Owner ruling 2026-11-23 11:30 CT: the price offset goes on the splice bar, not on the table reopen (rollSpliceOn). An
			// in-session splice: today's bars so far are old-contract, so today's open and the running O/H/L move by the same offset
			// BEFORE this (new-contract) bar is merged; the completed history moves below. One offset per roll, so nothing is counted twice.
			bool splice = rollSpliceOn();
			double spliceOff = RollSpliceOffset;
			// ruling 2026-11-23 18:46 CT: an intrabar-body splice bar mixes both contracts. Its open is old-contract (moved by the offset)
			// and its high / low cannot be split, so the day merges only {open + offset, close} from it (the range of that one bar is lost).
			double bo = Bars.Open[0], bh = Bars.High[0], bl = Bars.Low[0];
			if (splice && m_spliceBody && !double.IsNaN(spliceOff)) { bo += spliceOff; bh = Math.Max(bo, Bars.Close[0]); bl = Math.Min(bo, Bars.Close[0]); }
			if (splice && RollSpliceIntrabar && !double.IsNaN(spliceOff) && key == m_dailyTodayKey)
			{
				m_dailyTodayOpen += spliceOff;
				if (DailyConfig.dataStream <= 0 && key == m_dailyAggDay) { m_dailyAggO += spliceOff; m_dailyAggH += spliceOff; m_dailyAggL += spliceOff; }
			}
			if (key != m_dailyTodayKey) { m_dailyTodayKey = key; m_dailyTodayOpen = bo; }
			if (!m_dailyBasisLogged)
			{
				m_dailyBasisLogged = true;
				if (DailyConfig.dataStream > 0 && DailyConfig.closeBasis == EDailyClose.RthValue && (DailyConfig.HvOn || DailyConfig.lbrRsiLength > 0))
					engineSink(ETraceLevel.Journal)?.Invoke($"DAILY closeBasis=Bar (P3 unverified): Data{DailyConfig.dataStream} daily close used for HV / ROC1 / LBR");
			}
			if (DailyConfig.dataStream <= 0)
			{
				double rthDone = m_dailyRth.Observe(key, isRthBar(t), Bars.Close[0]);   // S2: RTH close (half days via the session clock)
				if (key != m_dailyAggDay)
				{
					if (m_dailyAggDay != DateTime.MinValue) m_daily.AddDay(m_dailyAggDay, m_dailyAggO, m_dailyAggH, m_dailyAggL, m_dailyAggC, rthClose: rthDone);
					m_dailyAggDay = key; m_dailyAggO = bo; m_dailyAggH = bh; m_dailyAggL = bl;
				}
				else { m_dailyAggH = Math.Max(m_dailyAggH, bh); m_dailyAggL = Math.Min(m_dailyAggL, bl); }
				m_dailyAggC = Bars.Close[0];
			}
			else
			{
				// a daily bar completed before this Data1 bar is added first, so the roll adjusts the last old-contract day
				IInstrument pb = BarsOfData(DailyConfig.dataStream);
				int pi = HtfClosedIndex(DailyConfig.dataStream), pno = pb.CurrentBar - pi;
				if (pno > m_dailyLastStreamBar && tradingDayKey(pb.Time[pi]) < key) { m_dailyLastStreamBar = pno; m_daily.AddDay(tradingDayKey(pb.Time[pi]), pb.Open[pi], pb.High[pi], pb.Low[pi], pb.Close[pi]); }
			}
			// §0.3: roll-gap removal on the splice bar (rollSpliceOn: the roll bar outside Table; owner ruling 2026-11-23 for Table).
			// A day-start splice keeps offset = open - previous day close; an in-session or fallback splice uses RollSpliceOffset.
			// PR #46 review Q3: this is the real spread only if the roll bar is the first new-contract bar, i.e. the trading-day key
			// starts where the vendor splices. On an ETH futures chart keyed by calendar date a Globex-open (18:00 ET) splice puts
			// new-contract bars in the evening stub BEFORE the flagged 00:00 bar, so PrevClose is already new-contract and the
			// offset is ~0 (the spread stays in history and in ATR). Futures hosts must key days by the Globex trading day
			// (_CmeSessionClock.GlobexTradingDayEt; _VolumeProfileFuturesBase and _A2_63_RegimeGate do). Warned once below.
			if (roll && m_daily.Days > 0 && !m_rollKeyWarned && tradingDayKey(t.Date.AddHours(1)) == tradingDayKey(t.Date.AddHours(20))
				&& Bars.Info.Resolution.Type != EResolution.Day && isFuturesCategory(Bars.Info.Category))
			{
				m_rollKeyWarned = true;
				engineSink(ETraceLevel.Warning)?.Invoke("DAILY roll offset on a calendar-keyed intraday futures chart: if the vendor splices at the 18:00 ET Globex open the offset is ~0; key days by the Globex trading day (_CmeSessionClock.GlobexTradingDayEt)");
			}
			if (splice && m_daily.Days > 0) m_daily.OnRoll(key, double.IsNaN(spliceOff) ? Bars.Open[0] - m_daily.PrevClose : spliceOff);
			if (DailyConfig.dataStream > 0)
			{
				IInstrument db = BarsOfData(DailyConfig.dataStream);
				int idx = HtfClosedIndex(DailyConfig.dataStream), barNo = db.CurrentBar - idx;
				if (barNo > m_dailyLastStreamBar)
				{
					if (m_dailyLastStreamBar != int.MinValue && barNo > m_dailyLastStreamBar + 1 && traceOn(ETraceLevel.Warning))
						trace(ETraceLevel.Warning, $"DAILY Data{DailyConfig.dataStream} advanced {barNo - m_dailyLastStreamBar} bars between Data1 bars; only the latest is used");
					m_dailyLastStreamBar = barNo;
					// already roll-adjusted history; a daily bar of the roll day itself is in the new contract
					m_daily.AddDay(tradingDayKey(db.Time[idx]), db.Open[idx], db.High[idx], db.Low[idx], db.Close[idx]);
				}
			}
			if (DailyConfig.weeklyStream > 0)
			{
				IInstrument wb = BarsOfData(DailyConfig.weeklyStream);
				int wi = HtfClosedIndex(DailyConfig.weeklyStream), wno = wb.CurrentBar - wi;
				if (wno != m_dailyLastWeekBar) { m_dailyLastWeekBar = wno; m_daily.SetPrevWeek(wb.High[wi], wb.Low[wi]); }
			}
		}

		// ---- G-R (phase3-specs §3.3): market regime engine, _RegimeEngine.Function.CS. Off by default (RegimeConfig.enabled = false). ----
		// USE RULE: Regime is a PRIOR / BUCKET for a consumer, never a direct entry trigger. No strategy may consume Regime (or pm.regime)
		// until that consumer is pre-registered with a kill rule against the AtrTercile (RG-03) baseline (a causal regime variable ranks
		// above a fitted HMM label, Keller). The value is computed at day t's close and is usable from the next session only.

		/// <summary>G-R configuration (no [Input]); set fields in a derived Create()/ctor. enabled = false: nothing is created.</summary>
		protected RegimeConfig RegimeConfig { get; } = new RegimeConfig();
		private _RegimeEngine m_regime;
		private bool m_regimeQueryWarned;
		private DateTime m_regimeLastDay = DateTime.MinValue, m_regimeRollDay = DateTime.MinValue;

		/// <summary>G-R state (a copy). Disabled: a neutral state (Valid = false, Label = -1) and a one-time warning.</summary>
		protected RegimeState Regime
		{
			get
			{
				if (m_regime != null) return m_regime.State;
				if (!m_regimeQueryWarned) { m_regimeQueryWarned = true; if (traceOn(ETraceLevel.Warning)) trace(ETraceLevel.Warning, "Regime queried but RegimeConfig.enabled is false (engine not created): neutral state"); }
				return RegimeState.Neutral(RegimeConfig.K);
			}
		}

		/// <summary>G-R lazily enables M-DAILY with S2's HV lengths {20, 63} (merged into DailyConfig.hvLengths). No-op when disabled.</summary>
		private void prepareRegime()
		{
			if (!RegimeConfig.enabled) return;
			NeedsDaily = true;
			var hv = new List<int>(DailyConfig.hvLengths ?? new int[0]);
			foreach (int n in new[] { 20, 63 }) if (!hv.Contains(n)) hv.Add(n);
			DailyConfig.hvLengths = hv.ToArray();
		}

		private void startRegime()
		{
			m_regime = null; m_regimeQueryWarned = false;
			m_regimeLastDay = m_regimeRollDay = DateTime.MinValue;
			if (!RegimeConfig.enabled || m_daily == null) return;
			applyYearLength();
			var r = new _RegimeEngine { config = RegimeConfig, label = "REGIME", journal = engineSink(ETraceLevel.Journal), warnOnce = engineSink(ETraceLevel.Warning) };
			string err = r.Configure();
			if (err != null) throw new ArgumentException(err);
			m_regime = r;
		}

		/// <summary>After stepDaily: feed each newly completed M-DAILY day once (roll-adjusted RTH close, HV20/HV63, H/L, ATR20d, roll flag).</summary>
		private void stepRegime()
		{
			if (Bars.Status != EBarState.Close) return;
			if (rollOn(1)) m_regimeRollDay = tradingDayKey(Bars.Time[0]);
			DateTime d = m_daily.PrevDate;
			if (d == DateTime.MinValue || d == m_regimeLastDay) return;
			m_regimeLastDay = d;
			m_regime.AddDay(d, m_daily.RthCloseAdj, m_daily.Hv(20), m_daily.Hv(63), m_daily.PrevHigh, m_daily.PrevLow, m_daily.Atr20d, d == m_regimeRollDay);
		}

		// ---- M-EVENT (specs/m-event-spec.md rev 2): scheduled-event calendar, _EventCalendar.Function.CS. Off by default
		// (EventConfig.enabled = false, no [Input]). Exposes EventBlackout / EventFlattenNow only: the base never blocks orders.

		/// <summary>M-EVENT configuration (no [Input]); set fields in a derived Create()/ctor. enabled = false: nothing is created.</summary>
		protected EventConfig EventConfig { get; } = new EventConfig();
		private _EventCalendar m_event;
		private bool m_eventQueryWarned;
		private int m_eventLastBar = -1;
		private DateTime m_eventPrevCloseUtc = DateTime.MinValue, m_eventPubDay = DateTime.MinValue;

		/// <summary>The M-EVENT engine, or null when EventConfig.enabled is false (one-time warning on the first null query).</summary>
		internal _EventCalendar EventCalendar
		{
			get
			{
				if (m_event == null && !m_eventQueryWarned) { m_eventQueryWarned = true; if (traceOn(ETraceLevel.Warning)) trace(ETraceLevel.Warning, "EventCalendar queried but EventConfig.enabled is false (engine not created): null"); }
				return m_event;
			}
		}
		/// <summary>The current bar overlaps a blackout window (EventConfig.blackoutPreMin/PostMin/blackoutTier). False when disabled.</summary>
		protected bool EventBlackout { get { var e = EventCalendar; return e != null && e.EventBlackout; } }
		/// <summary>First bar of a blackout with EventConfig.blackoutFlatten. The base never acts on it.</summary>
		protected bool EventFlattenNow { get { var e = EventCalendar; return e != null && e.EventFlattenNow; } }

		/// <summary>Bar CLOSE instant in UTC (EV-3.3): Bars.Time in the bar time zone, a DST-gap stamp moved forward.</summary>
		private DateTime eventUtc(DateTime barTime)
		{
			TimeZoneInfo tz = BarTimeZone;
			DateTime t = DateTime.SpecifyKind(barTime, DateTimeKind.Unspecified);
			// A stamp inside the spring-forward gap does not exist in the bar zone (ConvertTimeToUtc would throw); the feed means
			// the instant one hour later (the wall clock skipped ahead), so shift +1h. Same guard as ToZone.
			if (tz.IsInvalidTime(t)) t = t.AddHours(1);
			return TimeZoneInfo.ConvertTimeToUtc(t, tz);
		}

		/// <summary>EV-4.6/4.7 (R2.1-h): first bar of the data series in UTC for the engine's coverage check; a table kind starting
		/// after it disables the engine with an Error line on the first Step (never a throw). MinValue when unavailable (the
		/// engine then checks against the first Step's bar). PROBE: FullSymbolData.Time in StartCalc.</summary>
		private DateTime eventFirstBarUtc()
		{
			try { return eventUtc(Bars.FullSymbolData.Time[Bars.FullSymbolData.Current - 1]); }
			catch (Exception) { try { return eventUtc(Bars.Time[0]); } catch (Exception) { return DateTime.MinValue; } }
		}

		private void startEvent()
		{
			m_event = null; m_eventQueryWarned = false; m_eventLastBar = -1;
			m_eventPrevCloseUtc = m_eventPubDay = DateTime.MinValue;
			if (!EventConfig.enabled) return;
			TimeSpan dur = TimeSpan.Zero;
			try { if (Bars.Info.Resolution.Type != EResolution.Tick) dur = Bars.Info.Resolution.Duration(); } catch (Exception) { dur = TimeSpan.Zero; }   // PROBE: Duration() on non-time bars
			if (dur < TimeSpan.Zero) dur = TimeSpan.Zero;
			var e = new _EventCalendar { config = EventConfig, label = "EVENT", journal = engineSink(ETraceLevel.Journal), warnOnce = engineSink(ETraceLevel.Warning), barDuration = dur, error = engineSink(ETraceLevel.Error), firstBarUtc = eventFirstBarUtc() };
			string err = e.Configure();
			if (err != null) throw new ArgumentException(err);
			bindEventContract(e);   // M5: after Configure (the shared macro table stays equity-index); before the engine is published
			m_event = e;
		}

		/// <summary>M5 §7 EVENT (Ettienne 2026-11-06 12:13 ET). Equity-index profiles and the off switch stay on EventRules.
		/// Any other known profile with roll facts is bound. No roll facts → Unavailable: Step/Classify keep running and do not
		/// inherit the equity-index quarter; an explicit own-expiry query throws unknown-field:roll. sharedCalendar and ownContract
		/// are independent. NyseStandIn SessionsToExpiry still refuses calendar (S4).</summary>
		private void bindEventContract(_EventCalendar e)
		{
			e.contract = null;
			e.contractCalendarVerified = true;
			e.contractRefuse = null;
			InstrumentProfile p = m_instr == null ? null : InstrumentProfileOf(1);
			e.ownSource = InstrumentRules.OwnSource(m_instr != null, p);
			InstrumentSubject sub = p != null ? p.Subject("EVENT") : new InstrumentSubject("EVENT", "", EAssetClass.Unsupported, "?", "");
			Action<string> err = msg => traceAlways(ETraceLevel.Error, p == null ? null : p.name, msg);
			string root = p == null || string.IsNullOrEmpty(p.root) ? "?" : p.root;
			e.ownQueryRefuse = delegate
			{
				bool missing = e.OwnStatus() == EOwnContractStatus.Unavailable;
				InstrumentError.Fail(err, sub, InstrumentReason.UnknownField("roll"),
					missing ? "no preset expiry, roll rule, contract months, or business-day calendar" : "own-contract expiry is not selected",
					missing ? "add a preset row / cost for " + root : "set EventConfig.ownContract and include Calendar in EventConfig.classes");
			};
			if (e.ownSource != EOwnContractSource.Profile || p == null) return;
			InstrumentPresetRow row = InstrumentRules.RollRow(p);
			Func<DateTime, bool> bd = p.isBusinessDay;
			e.contract = delegate (DateTime day, out DateTime expiry, out DateTime roll)
			{
				int y, m;
				InstrumentRules.ContractFor(row, day, bd, sub, err, out y, out m);
				expiry = InstrumentRules.Expiry(row.expiry.Value, y, m, bd, sub, err);
				DateTime? r = InstrumentRules.Roll(row, y, m, bd, sub, err);
				roll = r ?? expiry;
				return r.HasValue;
			};
			bool product = InstrumentCalendars.IsProduct(p.calendar);
			e.contractCalendarVerified = p.calendar == ECalendar.CmeEquityIndex || product;
			if (product)
			{
				var g = InstrumentCalendars.ProductGroup(p.calendar);
				e.countsAsSession = delegate (DateTime d)
				{
					if (!_CmeHolidays.Rules.Product.Covers(d))
						InstrumentError.Fail(err, sub, InstrumentReason.Calendar,
							"date " + d.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) + " is outside the verified CME product calendar 2016-2026",
							"the table covers 2016-01-01 through 2026-12-31");
					return !_CmeHolidays.Rules.Product.Of(d, g).Closed;
				};
			}
			else if (!e.contractCalendarVerified)
			{
				e.contractRefuse = delegate (string _)
				{
					InstrumentError.Fail(err, sub, InstrumentReason.Calendar,
						"session count needs a verified holiday calendar; " + InstrumentText.CalendarName(p.calendar) + " serves expiry/roll business days only (CME calendar pending M8)",
						"add a verified calendar for " + root + " (PR-M8)");
				};
			}
		}

		/// <summary>After stepRegime, before portfolioBar: one Step per closed bar with [open, close) in UTC and the roll splice flag.</summary>
		private void stepEvent()
		{
			if (Bars.Status != EBarState.Close || Bars.CurrentBar == m_eventLastBar) return;
			m_eventLastBar = Bars.CurrentBar;
			DateTime close = eventUtc(Bars.Time[0]);
			DateTime open = m_event.barDuration > TimeSpan.Zero ? close - m_event.barDuration : (m_eventPrevCloseUtc != DateTime.MinValue ? m_eventPrevCloseUtc : close);
			m_eventPrevCloseUtc = close;
			m_event.Step(Bars.Time[0], open, close, rollOn(1));
		}

		/// <summary>EV-7.1 optional keys (PortfolioPublish &amp;&amp; EventConfig.publish &amp;&amp; m_event != null): pm.evtTier / pm.evtMask once per
		/// trading day, pm.evtWin / pm.evtNext every closed bar.</summary>
		private void publishEvent(IPortfolioData pd)
		{
			if (m_event == null || !EventConfig.publish || m_event.TradingDay == DateTime.MinValue) return;
			if (m_event.TradingDay != m_eventPubDay)
			{
				m_eventPubDay = m_event.TradingDay;
				EventDay d = m_event.Classify(m_eventPubDay);
				pd[_PortKeys.EvtTier] = (double)(int)d.maxTier;
				pd[_PortKeys.EvtMask] = (double)(d.kindsMask & ((1UL << 53) - 1));   // bits < 53 only: a double holds integers exactly up to 2^53, so higher bits would round. Custom (kind 62, CSV-defined
				// names) is dropped on purpose: its bit has no stable meaning across runs; consumers read EventsOn for Custom rows.
			}
			if (Bars.Status == EBarState.Close)
			{
				pd[_PortKeys.EvtWin] = m_event.EventBlackout ? 1.0 : 0.0;
				pd[_PortKeys.EvtNext] = m_event.MinutesTo(EventConfig.blackoutTier);
			}
		}

		// ---- M-XMKT (§6): cross-market legs on extra chart streams (bar resolutions). Orders stay on Data1. ----

		/// <summary>M-XMKT legs (role -> stream, staleness, windows, leader swing). Empty (default) = no legs created.
		/// Add in a derived Create()/ctor, e.g. XmktLegs.Add(new XmktLegConfig { role = "NQ", dataStream = 2 }).</summary>
		protected List<XmktLegConfig> XmktLegs { get; } = new List<XmktLegConfig>();
		private _XmktLeg[] m_xmkt;
		private _PriceActionEngine[] m_xmktPa;
		private bool m_xmktQueryWarned;

		/// <summary>M-XMKT leg by role, or null (not configured). Check Available before using a signal from it.</summary>
		internal _XmktLeg XmktLeg(string role)
		{
			if (m_xmkt != null) foreach (var l in m_xmkt) if (l.config.role == role) return l;
			if (!m_xmktQueryWarned) { m_xmktQueryWarned = true; if (traceOn(ETraceLevel.Warning)) trace(ETraceLevel.Warning, $"XmktLeg({role}) queried but no such leg is configured"); }
			return null;
		}

		/// <summary>M-XMKT leader swing engine of a leg (XmktLegConfig.leaderSwing), or null.</summary>
		internal _PriceActionEngine XmktLeaderSwing(string role)
		{
			if (m_xmkt != null) for (int i = 0; i < m_xmkt.Length; i++) if (m_xmkt[i].config.role == role) return m_xmktPa[i];
			return null;
		}

		/// <summary>2 x the bar size of a time-based resolution; zero (staleness off) for tick/volume-based bars. Typed switch on
		/// EResolution (members confirmed by Ettienne's EResolution dump, 2026-11-01); Size x unit via _OrderFlow.ExactBarLength
		/// (zero = staleness off on overflow). Week keeps its nominal 7 d unit (a staleness bound only); Month/Quarter/Year and every
		/// non-time member stay off, as before.</summary>
		private static TimeSpan twoBars(Resolution r)
		{
			TimeSpan unit;
			switch (r.Type)
			{
				case EResolution.Second: unit = TimeSpan.FromSeconds(1); break;
				case EResolution.Minute: unit = TimeSpan.FromMinutes(1); break;
				case EResolution.Hour: unit = TimeSpan.FromHours(1); break;
				case EResolution.Day: unit = TimeSpan.FromDays(1); break;
				case EResolution.Week: unit = TimeSpan.FromDays(7); break;
				default: return TimeSpan.Zero;
			}
			return _OrderFlow.ExactBarLength(_OrderFlow.ExactBarLength(unit, r.Size), 2);
		}

		private void startXmkt()
		{
			m_xmktQueryWarned = false;
			m_xmkt = null; m_xmktPa = null;
			if (XmktLegs.Count == 0) return;
			m_xmkt = new _XmktLeg[XmktLegs.Count]; m_xmktPa = new _PriceActionEngine[XmktLegs.Count];
			for (int i = 0; i < XmktLegs.Count; i++)
			{
				XmktLegConfig c = XmktLegs[i];
				requireDataStream("XmktLegs[" + c.role + "].dataStream", c.dataStream);
				IInstrumentSettings info = BarsOfData(c.dataStream).Info;
				var leg = new _XmktLeg { config = c, journal = engineSink(ETraceLevel.Journal),
					maxStale = c.maxStaleSec > 0 ? TimeSpan.FromSeconds(c.maxStaleSec) : twoBars(info.Resolution) };
				string err = leg.Configure();
				if (err != null) throw new ArgumentException(err);
				if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, $"XMKT leg {c.role} Data{c.dataStream} symbol({info.Name}) resolution({info.Resolution.Type} {info.Resolution.Size}) dataFeed({info.DataFeed}) maxStale({leg.maxStale})");
				if (leg.maxStale == TimeSpan.Zero && traceOn(ETraceLevel.Warning)) trace(ETraceLevel.Warning, $"XMKT leg {c.role}: non-time bars, staleness check off (set maxStaleSec)");
				if (c.leaderSwing)
				{
					var pc = new PriceActionConfig { enabled = true, dataStream = c.dataStream, tieRule = PriceActionConfig.tieRule, volumeIncludesCurrent = PriceActionConfig.volumeIncludesCurrent,
						strength = PriceActionConfig.strength, layers = PriceActionConfig.layers, candles = false };
					var pa = findSharedPa(pc, false);   // S5: share a hosted ExtraPriceAction twin (none by default)
					if (pa == null)
					{
						pa = new _PriceActionEngine { config = pc, label = "PA" + c.dataStream + "-" + c.role, journal = engineSink(ETraceLevel.Journal), warnOnce = engineSink(ETraceLevel.Warning) };
						string perr = pa.Configure();
						if (perr != null) throw new ArgumentException(perr);
					}
					m_xmktPa[i] = pa;
				}
				m_xmkt[i] = leg;
			}
		}

		private void stepXmkt()
		{
			for (int i = 0; i < m_xmkt.Length; i++)
			{
				int ds = m_xmkt[i].config.dataStream;
				IInstrument b = BarsOfData(ds);
				if (m_xmktPa[i] != null && !paHosted(m_xmktPa[i])) m_xmktPa[i].Step(b);   // leader swing: the leg's own closed bars
				if (Bars.Status != EBarState.Close) continue;
				int idx = htfMapped(ds);
				if (idx >= 0) m_xmkt[i].Step(Bars.Time[0], Bars.Close[0], b.CurrentBar - idx, b.Time[idx], b.Close[idx]);
				else m_xmkt[i].Step(Bars.Time[0], Bars.Close[0], -1, DateTime.MinValue, double.NaN);
			}
		}

		// ---- M-TICK (§7): lazy DataLoader 1-tick Trade stream for the Data1 symbol; no tick chart stream (§6). ----
		// History follows the tick-chunk pattern of _VolumeProfileFuturesBase (specs/mcbidask-recalc-chunking-spec.md §4.5, §5):
		// the request is planned on the first CalcBar (FullSymbolData is read there, not in StartCalc), a FromTo chart gets one FromTo
		// request per trading session of Data1 bars from the first bar - 1 day to the last bar (never past it), and CalcBar waits
		// (bounded, TickConfig.chunkWaitMs, historical calc only) for the day covering the bar: callbacks arrive while it sleeps (P-RC7).
		// No recalc: the wait gives each bar its day's ticks in the same pass, and only the days in flight are held in memory.

		/// <summary>M-TICK configuration; enabled=false (default) = no DataLoader request, TickStats null.</summary>
		protected TickConfig TickConfig { get; } = new TickConfig();
		private _TickStream m_tickStream;
		private IDataLoaderResult m_tickReq;                       // the single BarsBack request (non-FromTo chart)
		private TickChunkFeed m_tickFeed;                          // the chunked FromTo history (null: single request)
		private readonly Dictionary<int, IDataLoaderResult> m_tickLoads = new Dictionary<int, IDataLoaderResult>();   // calc thread
		private int m_tickIdSeed = 1000;                           // chunk ids increase across passes: stale callbacks find no chunk
		private int m_tickLastBar = -1, m_tickWaitedId;
		private int m_tickCallbacks;                                // any DataLoader callback this pass (Interlocked; loader thread)
		private bool m_tickPlanned, m_tickLive, m_tickSummaryLogged, m_tickLegacyWaited, m_tickWaitOff;
		private DateTime m_tickFirstIssueUtc;                       // first request of the pass (fail-fast clock)
		private string m_tickSym; private DateTime m_tickPlanFrom, m_tickPlanTo;   // for the missing-history Warning
		private int m_tickStalledWaits;                             // waits that ran the full chunkWaitMs without their session finishing
		private int m_tickEmptyWarned;                          // per-session empty Warnings issued this pass
		private int m_tickEmptySeen;                            // empty sessions already warned (or skipped past the cap)
		private bool m_tickEmptySummaryWarned;
		private readonly System.Diagnostics.Stopwatch m_tickPumpClock = new System.Diagnostics.Stopwatch();
		// T-OF2: M-TICK runs off the F-OF Trade chunks (one request, two consumers). m_tickShared is set before the F-OF loader starts, so no
		// chunk released by a callback can miss the forward; m_tickShare is read by the F-OF callbacks (set before m_tickShared).
		private volatile bool m_tickShared;
		private SharedTradeFeed m_tickShare;
		private TradeRequestLedger m_tradeLedger;                  // Trade requests per owner this pass (null: M-TICK off)

		/// <summary>M-TICK aggregate of the last closed Data1 bar, or null when M-TICK is off. Check valid; size fields stay
		/// parked (NaN / null) until TickConfig.sizeOutputsVerified (rev 2.7 §E6).</summary>
		internal TickBarStats TickStats { get { return m_tickStream != null ? m_tickStream.Last : null; } }

		/// <summary>Calc thread: a live chart (real-time calc, or the last bar within a day of now) subscribes RT. Shared with
		/// _VolumeProfileFuturesBase (tick chunks, McBidAsk).</summary>
		protected bool chartIsLive(DateTime lastBar) { return Environment.IsRealTimeCalc || lastBar >= DateTime.Now.AddDays(-1); }

		/// <summary>Recalc spec §4.5: the request window. API dump (P-RC5/P-RC8): InstrumentDataRequest.Range is a DataRequest struct
		/// field (CreateFromTo sets RequestType FromTo); From/To are properties. Both carry the same window; TimeZone stays as copied
		/// from Bars.Request (the zone the chart bars use).
		/// Native smoke of #142 (768db48): every chunk logged range(.. toAlwaysIsNow(True)) after CreateFromTo + From/To, i.e. an
		/// open-ended request "from .. to now" (holdout data, and so slow that no callback came within 120 s). ToAlwaysIsNow is now
		/// cleared explicitly, and Range is assigned last so the outdated From/To properties cannot reopen it.</summary>
		protected static void setRequestWindow(ref InstrumentDataRequest req, DateTime from, DateTime to)
		{
			req.From = from;   // outdated properties (PG §4.7.4: use Range); set first, Range last
			req.To = to;
			DataRequest rg = DataRequest.CreateFromTo(from, to);
			rg.RequestType = DataRequestType.FromTo;
			rg.From = from;
			rg.To = to;
			rg.ToAlwaysIsNow = false;   // a historical window: never "to now"
			req.Range = rg;
		}

		/// <summary>Journal text of a request window: the typed Range fields and the From/To properties.</summary>
		protected static string requestWindowText(InstrumentDataRequest req)
		{
			DataRequest rg = req.Range;
			return $"range(type({rg.RequestType}) from({rg.From:yyyy-MM-dd HH:mm}) to({rg.To:yyyy-MM-dd HH:mm}) toAlwaysIsNow({rg.ToAlwaysIsNow})) " +
				$"from({req.From:yyyy-MM-dd HH:mm}) to({req.To:yyyy-MM-dd HH:mm}) zone({req.TimeZone})";
		}

		private void startTick()
		{
			stopTickLoads();
			m_tickStream = null; m_tickReq = null; m_tickFeed = null; m_tickLastBar = -1; m_tickWaitedId = 0;
			m_tickPlanned = m_tickLive = m_tickSummaryLogged = m_tickLegacyWaited = m_tickWaitOff = false;
			m_tickCallbacks = 0; m_tickFirstIssueUtc = DateTime.MinValue;
			m_tickSym = null; m_tickPlanFrom = m_tickPlanTo = DateTime.MinValue; m_tickStalledWaits = 0;
			m_tickEmptyWarned = 0; m_tickEmptySeen = 0; m_tickEmptySummaryWarned = false;
			m_tickShared = false; m_tickShare = null; m_tradeLedger = null;
			if (!TickConfig.enabled) return;
			m_tradeLedger = new TradeRequestLedger();
			// Info, not Journal: Journal (4) is above Info (3), so at TraceLevel Info every TICK diagnostic was filtered out (native
			// smoke of 768db48). All trace lines go to the MCSignal CSV; MCJournal_<runId>.csv holds closed trades only.
			var t = new _TickStream { config = TickConfig, journal = engineSink(ETraceLevel.Info) };
			string err = t.Configure();
			if (err != null) throw new ArgumentException(err);
			m_tickStream = t;   // the request is planned on the first CalcBar (planTick): FullSymbolData is not valid in StartCalc
		}

		// First CalcBar of the pass (calc thread). Same first/last bar reads as _VolumeProfileFuturesBase.startFlowLoader (P-RC6).
		private void planTick()
		{
			m_tickPlanned = true;
			int cur = Bars.FullSymbolData.Current, count = Bars.FullSymbolData.Count;
			DateTime firstBar = Bars.FullSymbolData.Time[cur - 1];       // bar 1
			DateTime lastBar = Bars.FullSymbolData.Time[cur - count];    // the last bar on the chart (Time[k]: k bars back from Current)
			m_tickLive = chartIsLive(lastBar);
			bool rt = TickConfig.realTime && m_tickLive;              // a historical backtest never subscribes
			DataRequest cr = Bars.Request.Range;
			string name = Bars.Info.Name;
			m_tickSym = name; m_tickPlanFrom = firstBar; m_tickPlanTo = lastBar;
			if (tryShareTradeTicks(name, firstBar, lastBar, cr)) return;
			if (TickConfig.chunkByDay && cr.RequestType == DataRequestType.FromTo)
			{
				List<_OrderFlow.DayChunk> days = TickChunkFeed.PlanSessions(barCloses(cur, count), firstBar.AddDays(-1), TimeSpan.FromMinutes(TickConfig.sessionGapMinutes));
				m_tickFeed = new TickChunkFeed(m_tickStream, days, TickConfig.chunkMaxInFlightDays, TickConfig.chunkSplitOnFail, m_tickIdSeed, 0, m_tickLive);   // callback lines: onTickData; rt only on a live chart
				if (m_tickFeed.Days > 0) { m_tickPlanFrom = m_tickFeed.From; m_tickPlanTo = m_tickFeed.To; }
				if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info,
					$"TICK DataLoader 1-tick Trade request for {name}, chunked sessions({m_tickFeed.Days}) gapMin({TickConfig.sessionGapMinutes}) from({m_tickFeed.From:yyyy-MM-dd HH:mm}) to({m_tickFeed.To:yyyy-MM-dd HH:mm}) " +
					$"firstBar({firstBar:yyyy-MM-dd HH:mm}) lastBar({lastBar:yyyy-MM-dd HH:mm}) waitMs({TickConfig.chunkWaitMs}) maxInFlightDays({TickConfig.chunkMaxInFlightDays}) " +
					$"timeoutSec({TickConfig.chunkTimeoutSec}) live({m_tickLive}) RT={rt}");
				pumpTick(true);
				return;
			}
			InstrumentDataRequest req = Bars.Request;   // same symbol / feed / session / zone as Data1 (PG p72-73)
			req.Resolution = new Resolution(EResolution.Tick, 1);
			req.QuoteField = RequestQuoteField.Trade;
			req.Subscribe2RT = rt;
			// historyTicks back from the chart's last bar, never from 'now' (a BarsBack request without To throws on MC17, and one
			// anchored at now would read past a backtest's end into holdout data).
			req.To = lastBar;
			req.Range = new DataRequest { RequestType = DataRequestType.BarsBack, Count = TickConfig.historyTicks, To = lastBar, ToAlwaysIsNow = false };
			m_tickReq = DataLoader.BeginLoadData(req, onTickData, null);
			m_tradeLedger?.AddTick();
			if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info,
				$"TICK DataLoader 1-tick Trade request for {name}, {TickConfig.historyTicks} ticks back to {lastBar:yyyy-MM-dd HH:mm} ({cr.RequestType} chart), live({m_tickLive}) RT={rt} " +
				$"toAlwaysIsNow({req.Range.ToAlwaysIsNow}) zone({req.TimeZone})");
			m_tickFirstIssueUtc = DateTime.UtcNow;
		}

		// T-OF2 (calc thread, first CalcBar): M-TICK takes its Trade ticks from the F-OF Trade chunks instead of issuing its own request. The F-OF
		// loader is started here (the same ensureFlowLoader that updateOrderFlow calls, just earlier in this CalcBar: stepTick runs before the F-OF
		// update, and M-TICK needs the chunk plan for its first bar). Returns true when shared: no M-TICK request is issued. A declined share
		// (an F-OF host exists but a condition would change an output) logs one line naming the condition and M-TICK requests as before.
		private bool tryShareTradeTicks(string name, DateTime firstBar, DateTime lastBar, DataRequest cr)
		{
			if (!TickConfig.enabled || !OrderFlowEnabled || m_of == null || m_flow == null) return false;   // no F-OF host: nothing to share, nothing to log
			var inp = new TradeShareInputs
			{
				TickEnabled = TickConfig.enabled, FlowEnabled = true, OptIn = FlowCfg.ShareTradeTicksWithTick,
				FlowUsesDataLoader = FlowTickSource == EFlowTickSource.DataLoader, FlowChunked = FlowCfg.TickChunkByDay, TickChunked = TickConfig.chunkByDay,
				FromToChart = cr.RequestType == DataRequestType.FromTo,
				FlowSkipsLateDays = FlowCfg.TickChunkLate == _OrderFlow.ETickChunkLate.Skip && FlowCfg.TickChunkWaitMs <= 0,
				FlowLoaderStarted = m_of.LoaderStarted
			};
			string why = TradeTickShare.Decline(inp);
			if (why != null)
			{
				if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, $"TICK Trade request not shared with F-OF (T-OF2) for {name}: {why}; M-TICK issues its own request");
				return false;
			}
			m_tickShare = new SharedTradeFeed(m_tickStream, TickConfig.realTime, lastBar);
			// T-OF2: the shared-path empty-session Warning names M-TICK's own session windows (the plan the opted-out path requests)
			{
				int curS = Bars.FullSymbolData.Current, countS = Bars.FullSymbolData.Count;
				m_tickShare.SetReferenceSessions(TickChunkFeed.PlanSessions(barCloses(curS, countS), firstBar.AddDays(-1), TimeSpan.FromMinutes(TickConfig.sessionGapMinutes)));
			}
			m_tickShared = true;
			ensureFlowLoader();
			bool chunked; int days;
			lock (m_of.Lock) { chunked = m_of.Chunks != null; days = chunked ? m_of.Chunks.Days : 0; }
			if (!chunked)
			{
				m_tickShared = false; m_tickShare = null;
				if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, $"TICK Trade request not shared with F-OF (T-OF2) for {name}: F-OF made no tick-chunk plan (no session in the chart range); M-TICK issues its own request");
				return false;
			}
			if (m_tradeLedger != null) m_tradeLedger.Shared = true;
			m_tickFirstIssueUtc = DateTime.MinValue;   // no M-TICK request: the no-callback fail-fast does not apply
			if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info,
				$"TICK shares the F-OF 1-tick Trade request for {name} (T-OF2): no M-TICK request is issued; F-OF chunk days({days}) firstBar({firstBar:yyyy-MM-dd HH:mm}) lastBar({lastBar:yyyy-MM-dd HH:mm}) " +
				$"waitMs({TickConfig.chunkWaitMs}) realTime({TickConfig.realTime && m_tickLive}) live({m_tickLive}); Bid and Ask stay F-OF only");
			return true;
		}

		// T-OF2, calc thread: the F-OF Trade chunk covering the bar closing at barEnd, as M-TICK's TickChunkFeed.Ready answers for its own days.
		// The F-OF chunks are pumped first (the same pump updateOrderFlow runs once per bar).
		private bool? tickSharedReady(DateTime barEnd, out int waitId)
		{
			pumpTickChunks();
			lock (m_of.Lock)
			{
				if (m_of.Chunks == null) { waitId = 0; return false; }
				return m_of.Chunks.TradeReady(flowPlanTime(barEnd), out waitId);
			}
		}

		// Data1 bar closes, oldest first (bar b = FullSymbolData.Time[Current - b]).
		private IEnumerable<DateTime> barCloses(int cur, int count)
		{
			for (int b = 1; b <= count; b++) yield return Bars.FullSymbolData.Time[cur - b];
		}

		// Calc thread: end finished day requests, fail silent ones, issue the next days. Runs when a callback changed something,
		// at most once a second otherwise (timeouts), and in the wait loop.
		private void pumpTick(bool force)
		{
			TickChunkFeed f = m_tickFeed;
			if (f == null) return;
			bool wake = f.TakeWake();
			if (!force && !wake && m_tickPumpClock.IsRunning && m_tickPumpClock.ElapsedMilliseconds < 1000) return;
			m_tickPumpClock.Restart();
			DateTime now = DateTime.UtcNow;
			foreach (string l in f.Timeouts(now, TickConfig.chunkTimeoutSec)) m_tickStream.Note(l);
			List<int> ended = null;
			foreach (KeyValuePair<int, IDataLoaderResult> kv in m_tickLoads)
				if (f.ShouldEnd(kv.Key, m_tickLive)) (ended ?? (ended = new List<int>())).Add(kv.Key);
			if (ended != null)
				foreach (int id in ended)
				{
					IDataLoaderResult r = m_tickLoads[id];
					m_tickLoads.Remove(id);
					if (r != null) { try { DataLoader.EndLoadData(r); } catch (Exception ex) { m_tickStream.Note($"TICK endLoadData exception({ex.GetType().FullName}) message({ex.Message})"); } }
				}
			bool info = traceOn(ETraceLevel.Info);
			foreach (_OrderFlow.TickChunk c in f.Next(now))
			{
				InstrumentDataRequest req = Bars.Request;   // TimeZone kept as copied: the chart's zone, the zone of the windows
				req.Resolution = new Resolution(EResolution.Tick, 1);
				req.QuoteField = RequestQuoteField.Trade;
				setRequestWindow(ref req, c.ReqFrom, c.ReqTo);
				req.Subscribe2RT = c.Rt && m_tickLive && TickConfig.realTime;   // only the last day of a live chart
				if (info) trace(ETraceLevel.Info, $"TICK chunk start day({c.Day:yyyy-MM-dd}) id({c.Id}) sub({c.Sub}) attempt({c.Attempt}) rt({c.Rt}) subscribe2RT({req.Subscribe2RT}) {requestWindowText(req)}");
				if (m_tickFirstIssueUtc == DateTime.MinValue) m_tickFirstIssueUtc = DateTime.UtcNow;
				m_tickLoads[c.Id] = DataLoader.BeginLoadData(req, onTickData, c.Id);   // state: the chunk id (boxed int)
				m_tradeLedger?.AddTick();
			}
		}

		/// <summary>DataLoader callback (separate thread, PG p72): buffer only; lines are queued (no trace off the calc thread).</summary>
		private void onTickData(IDataLoaderResult r)
		{
			_TickStream t = m_tickStream;
			if (t == null || r == null) return;
			TickChunkFeed f = m_tickFeed;
			int id = f != null && r.State is int ? (int)r.State : 0;
			int k = System.Threading.Interlocked.Increment(ref m_tickCallbacks);
			try
			{
				List<TickPrint> batch = r.Event == DataLoadedEvent.History ? ticksOf(r.Data) : null;
				// one line per callback (typed IDataLoaderResult members only): the first batchLines and every completed one, so an
				// empty or failing result still leaves a trace in the CSV
				if (k <= TickConfig.batchLines || r.IsCompleted)
					t.Note($"TICK callback #{k} state({(r.State == null ? "null" : r.State.ToString())}) event({r.Event}) isCompleted({r.IsCompleted}) " +
						$"data({(batch == null ? "n/a" : batch.Count.ToString())}) first({(batch != null && batch.Count > 0 ? batch[0].t.ToString("yyyy-MM-dd HH:mm:ss.fff") : "-")}) " +
						$"last({(batch != null && batch.Count > 0 ? batch[batch.Count - 1].t.ToString("yyyy-MM-dd HH:mm:ss.fff") : "-")}) rtData({r.RTData.HasValue})");
				else if (k == TickConfig.batchLines + 1)
					t.Note($"TICK callback lines capped at {TickConfig.batchLines}; completed callbacks and 'TICK chunk done' lines continue");
				switch (r.Event)
				{
					case DataLoadedEvent.History:
						if (f != null) { if (id != 0) f.OnHistory(id, batch, r.IsCompleted); break; }
						t.EnqueueRange(batch);
						if (r.IsCompleted) { t.MarkHistoryComplete(); t.Note($"TICK history complete (single request) callbacks({k})"); }
						break;
					case DataLoadedEvent.RTNewBar:
						if (!r.RTData.HasValue) break;
						Bar b = r.RTData.Value;
						var p = new TickPrint { t = b.Time, p = b.Close, s = (double)b.TotalVolume };
						if (f != null) { if (id != 0) f.OnRealtime(id, p); }
						else t.Enqueue(p.t, p.p, p.s);
						break;
				}
			}
			catch (Exception ex)
			{
				if (f != null && id != 0) f.OnFail(id, ex.GetType().FullName + ": " + ex.Message);
				else t.Note($"TICK loader callback exception({ex.GetType().FullName}) message({ex.Message})");
			}
		}

		// Typed Bar fields (Ettienne's _McApiDump: Bar is a struct with fields Time, Close, float TotalVolume; the same members
		// _VolumeProfileFuturesBase.flowTick reads on main).
		private static List<TickPrint> ticksOf(IEnumerable<Bar> data)
		{
			var l = new List<TickPrint>();
			if (data != null) foreach (Bar b in data) l.Add(new TickPrint { t = b.Time, p = b.Close, s = (double)b.TotalVolume });   // float -> double
			return l;
		}

		private void stepTick()
		{
			if (!m_tickPlanned) planTick();
			pumpTick(false);
			if (Bars.Status != EBarState.Close || Bars.CurrentBar == m_tickLastBar) return;
			m_tickLastBar = Bars.CurrentBar;
			DateTime end = Bars.Time[0];
			DateTime start = Bars.CurrentBar > 1 ? Bars.Time[1] : end - Bars.Info.Resolution.Duration();
			bool? ready = null;
			bool historical = !Environment.IsRealTimeCalc;
			if (m_tickShared)
			{
				int waitId;
				ready = tickSharedReady(end, out waitId);
				if (ready == false && waitId != 0 && waitId != m_tickWaitedId && historical && TickConfig.chunkWaitMs > 0 && !m_tickWaitOff)
				{
					m_tickWaitedId = waitId;   // one bounded wait per F-OF chunk (a chunk that times out leaves its bars invalid)
					ready = tickWait(end, waitId);
				}
			}
			else if (m_tickFeed != null)
			{
				int waitId;
				ready = m_tickFeed.Ready(end, out waitId);
				if (ready == false && waitId != 0 && waitId != m_tickWaitedId && historical && TickConfig.chunkWaitMs > 0 && !m_tickWaitOff)
				{
					m_tickWaitedId = waitId;   // one bounded wait per day (a day that times out leaves its bars invalid)
					ready = tickWait(end, waitId);
				}
			}
			else if (historical && !m_tickLegacyWaited && TickConfig.chunkWaitMs > 0 && m_tickReq != null)
			{
				m_tickLegacyWaited = true;   // single request: wait once, at the first closed bar, for the whole history
				var sw = System.Diagnostics.Stopwatch.StartNew();
				while (!m_tickStream.HistoryComplete && sw.ElapsedMilliseconds < TickConfig.chunkWaitMs && !tickNoCallbackGiveUp()) System.Threading.Thread.Sleep(50);
				if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, $"TICK wait history ms({sw.ElapsedMilliseconds}) complete({m_tickStream.HistoryComplete})");
			}
			m_tickStream.Aggregate(start, end, ready);
			tickEmptyWarning();
			if (m_tickFeed != null && !m_tickSummaryLogged && m_tickFeed.AllFinished)
			{
				m_tickSummaryLogged = true;
				m_tickStream.DrainNotes();
				if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, m_tickFeed.SummaryLine("complete"));
			}
		}

		// Calc thread, outside every lock: bounded wait for the day covering barEnd (P-RC7: callbacks arrive while CalcBar sleeps).
		private bool? tickWait(DateTime barEnd, int waitId)
		{
			var sw = System.Diagnostics.Stopwatch.StartNew();
			bool? ready = false; int id = waitId;
			while (ready == false && id != 0 && sw.ElapsedMilliseconds < TickConfig.chunkWaitMs)
			{
				if (tickNoCallbackGiveUp()) break;
				System.Threading.Thread.Sleep(50);
				if (m_tickShared) ready = tickSharedReady(barEnd, out id);   // T-OF2: pumps the F-OF chunks, answers from their scheduler
				else { pumpTick(false); ready = m_tickFeed.Ready(barEnd, out id); }
			}
			if (ready == false && id != 0 && sw.ElapsedMilliseconds >= TickConfig.chunkWaitMs && ++m_tickStalledWaits >= 2 && !m_tickWaitOff)
			{
				// callbacks came, but sessions keep not finishing (e.g. a range with no local data that never completes): stop
				// waiting after two full waits so the run cannot hang; requests stay open and fill bars if they ever finish
				m_tickWaitOff = true;
				m_tickStream.DrainNotes();
				if (traceOn(ETraceLevel.Warning)) trace(ETraceLevel.Warning, $"TICK {m_tickStalledWaits} waits of {TickConfig.chunkWaitMs} ms ended without their session finishing: waits off for this run; " +
					TickChunkFeed.MissingHistoryText(m_tickSym, m_tickPlanFrom, m_tickPlanTo));
			}
			m_tickStream.DrainNotes();
			if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, $"TICK wait bar({barEnd:yyyy-MM-dd HH:mm}) ms({sw.ElapsedMilliseconds}) ready({(ready.HasValue ? ready.Value.ToString() : "n/a")})");
			return ready;
		}

		// Calc thread: fail fast. No DataLoader callback at all within TickConfig.firstCallbackSec of the first request means the
		// feed is not answering: one Warning, then no more waits this pass (bars stay invalid until ticks arrive, if ever).
		private bool tickNoCallbackGiveUp()
		{
			if (m_tickWaitOff) return true;
			int cb = System.Threading.Interlocked.CompareExchange(ref m_tickCallbacks, 0, 0);
			if (!TickChunkFeed.NoCallbackTimeout(cb, m_tickFirstIssueUtc, DateTime.UtcNow, TickConfig.firstCallbackSec)) return false;
			m_tickWaitOff = true;
			m_tickStream.DrainNotes();
			if (traceOn(ETraceLevel.Warning)) trace(ETraceLevel.Warning, $"TICK no DataLoader callback within {TickConfig.firstCallbackSec} s of the first request: " +
				TickChunkFeed.MissingHistoryText(m_tickSym, m_tickPlanFrom, m_tickPlanTo) +
				$". Waits off for this run, tick outputs invalid until ticks arrive (requests({m_tickLoads.Count + (m_tickReq != null ? 1 : 0)}) open)");
			return true;
		}

		// Calc thread: one Warning per session that completed with no tick in its window (local 1-tick history missing),
		// naming that session's own window. After EmptySessionWarningCap lines, one summary Warning (at AllFinished or stop).
		private void tickEmptyWarning(bool ending = false)
		{
			List<TickChunkFeed.EmptySessionWindow> all;
			bool allFinished;
			if (m_tickFeed != null)
			{
				all = m_tickFeed.EmptySessions();
				allFinished = m_tickFeed.AllFinished;
			}
			else if (m_tickShared && m_tickShare != null && m_of != null)
			{
				// T-OF2: shared path, no M-TICK feed: the F-OF Trade chunks say which sessions completed empty
				SharedTradeFeed sh = m_tickShare;
				lock (m_of.Lock) { if (m_of.Chunks != null) sh.ObserveTradeChunks(m_of.Chunks); }
				all = sh.EmptySessions();
				allFinished = sh.TradeChunksFinished;
			}
			else return;
			if (all.Count == 0) return;
			bool drained = false;
			while (m_tickEmptySeen < all.Count)
			{
				TickChunkFeed.EmptySessionWindow e = all[m_tickEmptySeen];
				m_tickEmptySeen++;
				if (m_tickEmptyWarned >= TickChunkFeed.EmptySessionWarningCap) continue;
				m_tickEmptyWarned++;
				if (!drained) { if (m_tickStream != null) m_tickStream.DrainNotes(); drained = true; }
				if (traceOn(ETraceLevel.Warning)) trace(ETraceLevel.Warning, TickChunkFeed.EmptySessionWarning(m_tickSym, e.From, e.To, m_tickEmptySeen));
			}
			if (!m_tickEmptySummaryWarned && all.Count > TickChunkFeed.EmptySessionWarningCap && (allFinished || ending))
			{
				m_tickEmptySummaryWarned = true;
				if (!drained) m_tickStream.DrainNotes();
				if (traceOn(ETraceLevel.Warning)) trace(ETraceLevel.Warning, TickChunkFeed.EmptySessionsCappedWarning(all.Count));
			}
		}

		private void stopTickLoads()
		{
			if (m_tickReq != null) { try { DataLoader.EndLoadData(m_tickReq); } catch (Exception) { } }
			foreach (IDataLoaderResult r in m_tickLoads.Values) if (r != null) { try { DataLoader.EndLoadData(r); } catch (Exception) { } }
			m_tickLoads.Clear();
			m_tickReq = null;
			if (m_tickFeed != null) m_tickIdSeed = m_tickFeed.NextId + 1000;
		}

		private void stopTick()
		{
			TickChunkFeed f = m_tickFeed;
			if (f != null || (m_tickShared && m_tickShare != null)) tickEmptyWarning(true);   // T-OF2: also the shared path
			stopTickLoads();
			if (m_tickStream != null)
			{
				m_tickStream.DrainNotes();
				if (f != null && !m_tickSummaryLogged) engineSink(ETraceLevel.Info)?.Invoke(f.SummaryLine("at stop"));   // StopCalc runs on the UI thread: engine sink, as the VPF summary
				// T-OF2: the pass's Trade-request count (the native check reads shared = of(N) tick(0), opted out = of(N) tick(N)) and the shared feed's tally
				TradeRequestLedger led = m_tradeLedger; SharedTradeFeed sh = m_tickShare;
				if (led != null && m_tickPlanned && (led.Of > 0 || led.Tick > 0)) engineSink(ETraceLevel.Info)?.Invoke(led.Line());
				if (sh != null) engineSink(ETraceLevel.Info)?.Invoke(sh.Line("at stop"));
			}
			m_tickSummaryLogged = true;
			m_tickFeed = null; m_tickStream = null; m_tickShared = false; m_tickShare = null; m_tradeLedger = null;
		}

		// ---- F-OF host ----
		// T-OF1 (specs/toolkit-orderflow-sandboxrules-spec.md rev 1.1 §A.2, decision E2): VPF-5 order flow on every _CustomSignal, moved
		// unchanged from _VolumeProfileFuturesBase. The MC calls (DataLoader requests, ExecControl, Bars.*) live in this region; the MC-free
		// state is _OrderFlow.OrderFlowHostState (m_of) and the engine _OrderFlow.FlowEngine (m_flow). Lazy: while OrderFlowEnabled is false
		// nothing is allocated or requested and every helper returns Unavailable / empty / null. The session hooks below default to the
		// generic clock (calendar trading day, isRthBar, session-gap chunks, bar-zone plan clock); _VolumeProfileFuturesBase overrides them
		// with its CME clock (Globex date, RTH value window, one chunk per Globex day, US Eastern), so futures behaviour is unchanged.

		/// <summary>T-OF1 §A.2 item 5: true (default) = _CustomSignal runs the order-flow steps itself: startOrderFlow at the end of its
		/// StartCalc, flowPreBar first and flowPostBar as the last statement of its CalcBar, flowStopCalc first in its StopCalc.
		/// _VolumeProfileFuturesBase returns false and calls the same steps at its own (pre-T-OF1) positions, so its order is unchanged.</summary>
		protected virtual bool flowStepsInCustomSignal { get { return true; } }

		/// <summary>T-OF1: bar time -> the clock of the tick-chunk plan and the session hooks ("plan clock"). Default: the bar time itself
		/// (chart zone). The futures base: US Eastern (ToEastern).</summary>
		protected virtual DateTime flowPlanTime(DateTime barTime) { return barTime; }
		/// <summary>T-OF1: plan clock -> bar / request zone (inverse of flowPlanTime). Default: unchanged. The futures base: FromEastern.</summary>
		protected virtual DateTime flowBarTime(DateTime planTime) { return planTime; }
		/// <summary>T-OF1 (decision E4): session key of a closed bar (CumDelta Session reset, T9 / source tallies, chunk wait), from its
		/// plan-clock time. Default: tradingDayKey (the calendar trading day). The futures base: the Globex date.</summary>
		protected virtual DateTime flowSessionKey(DateTime planTime) { return tradingDayKey(flowBarTime(planTime)); }
		/// <summary>T-OF1: RTH test of a closed bar for FlowCfg.ResetMode = Rth. Default: isRthBar. The futures base: the CME RTH value window.</summary>
		protected virtual bool flowIsRthBar(DateTime planTime) { return isRthBar(flowBarTime(planTime)); }
		/// <summary>T-OF1: tick-chunk plan (plan clock) for the Data1 bars firstBar..lastBar (bar times). firstKey / lastKey are journaled
		/// with an empty plan; closedOut receives the closed days skipped. Default: TickChunkFeed.PlanSessions, one window per trading
		/// session (bar-close gaps longer than TickConfig.sessionGapMinutes, as M-TICK). The futures base: one chunk per Globex day.</summary>
		protected virtual List<_OrderFlow.DayChunk> flowPlanChunks(DateTime firstBar, DateTime lastBar, List<DateTime> closedOut, out DateTime firstKey, out DateTime lastKey)
		{
			firstKey = flowSessionKey(flowPlanTime(firstBar)); lastKey = flowSessionKey(flowPlanTime(lastBar));
			int cur = Bars.FullSymbolData.Current, count = Bars.FullSymbolData.Count;
			return TickChunkFeed.PlanSessions(barCloses(cur, count), firstBar.AddDays(-1), TimeSpan.FromMinutes(TickConfig.sessionGapMinutes));
		}

		/// <summary>T-OF1 §A.2 item 5: CalcBar start step (DataLoader-thread messages -> journal on the calc thread).</summary>
		protected void flowPreBar() { drainFlowQueue(); }

		/// <summary>T-OF1 §A.2 item 5: CalcBar end step: update the engine, the McBidAsk recalc check, then the idle arm. Must be the LAST
		/// statement of the CalcBar that hosts it (ExecControl.Recalculate() unwinds: Recalc spec §4.3, P-RC4).</summary>
		protected void flowPostBar()
		{
			updateOrderFlow();      // VPF-5 (no-op when OrderFlowEnabled = false)
			if (m_flow == null) return;
			if (mcRecalcCheck("bar")) return;   // Recalc spec §4.3: ExecControl.Recalculate() was the last statement (it unwinds: P-RC4)
			flowIdleArm();                       // Recalc spec §4.3 step 5
		}

		/// <summary>The chart's Build Volume On, read from the typed Bars.Info.BVO (readChartVolumeBasis: _VolumeProfileBase.StartCalc and
		/// startOrderFlow). Moved from _VolumeProfileBase (T-OF1).</summary>
		protected _OrderFlow.VolumeBasis ChartVolumeBasis { get; private set; } = _OrderFlow.VolumeBasis.Unknown;

		/// <summary>T-OF1: ChartVolumeBasis = volumeBasisOf(Bars.Info.BVO).</summary>
		protected void readChartVolumeBasis() { ChartVolumeBasis = volumeBasisOf(Bars.Info.BVO); }

		/// <summary>Typed map of MC's BuildVolumeOn (Format Instrument > Settings > Build Volume On; _McApiDump4 on @ES 2026-11-01:
		/// Trade Volume = BuildVolumeOn.Volume (249), Tick Count = BuildVolumeOn.TickCount (324)). Any other value is Unknown.</summary>
		protected static _OrderFlow.VolumeBasis volumeBasisOf(BuildVolumeOn bvo)
		{
			switch (bvo)
			{
				case BuildVolumeOn.Volume: return _OrderFlow.VolumeBasis.TradeVolume;
				case BuildVolumeOn.TickCount: return _OrderFlow.VolumeBasis.TickCount;
				default: return _OrderFlow.VolumeBasis.Unknown;
			}
		}

		/// <summary>Phase 3 VP-3: footprint of Data1 bar `barNumber` (1-based) from the flow engine, or null (_VolumeProfileBase.footprintForLadder).</summary>
		protected _OrderFlow.FootprintBar flowByNumber(int barNumber)
		{
			if (m_flow == null) return null;
			lock (m_of.Lock) return m_flow.ByNumber(barNumber);
		}

		// ---- VPF-5 (spec Rev 2.5): order-flow helpers, ranked per-bar fallback chain, quality-tagged (off by default) ----

		/// <summary>VPF-5: where trade ticks come from. DataLoader (default): 1-tick Trade (+ Bid/Ask) streams, same path in history
		/// and real time. Iog: Data1 IOG tick calls (trades only, real time; history only with IogMagnifierOneTick). None: BarUpDown only.</summary>
		public enum EFlowTickSource { DataLoader = 0, Iog = 1, None = 2 }

		/// <summary>
		/// VPF-5 (Rev 2.5). Off by default; set true in a derived strategy's Create/StartCalc. Not an [Input].
		/// MultiCharts .NET exposes no trade aggressor side, so the buy/sell split is an APPROXIMATION: Quote (Lee-Ready on 1-tick
		/// Trade/Bid/Ask DataLoader streams, quote age &lt;= FlowCfg.MaxQuoteAgeMs) → TickRule → BarUpDown (Bars.UpTicks/DownTicks,
		/// FlowCfg.BuildVolumeOn = TradeVolume and Up + Down == Bars.Ticks, the bar total) → Unavailable. Every value carries a FlowQuality tag;
		/// cumulative values take the worst tag of their bars. Closed bars only. Bars.StatusLine bid/ask is never used.
		/// IOG history without a 1-tick Bar Magnifier is Unavailable. See _OrderFlow.Function.CS.
		/// </summary>
		protected bool OrderFlowEnabled { get; set; } = false;
		/// <summary>VPF-5: MaxQuoteAgeMs (1000), ResetMode (Session|Rth), AllowMixed (false), BuildVolumeOn (set every StartCalc from
		/// the typed Bars.Info.BVO: Volume = TradeVolume, TickCount = TickCount, else Unknown; futures + Tick Count throws in
		/// _VolumeProfileBase.StartCalc; non-futures TickCount makes McBidAsk Unavailable reason(volumeBasis) with a one-time Info
		/// line), QuotesExpected (true), ExcludeExtremesTickRule (true).</summary>
		protected _OrderFlow.FlowConfig FlowCfg { get; } = new _OrderFlow.FlowConfig();
		protected EFlowTickSource FlowTickSource { get; set; } = EFlowTickSource.DataLoader;
		/// <summary>VPF-5: the chart runs IOG with Bar Magnifier = 1 tick (cannot be read from code; stated by the strategy). Default false.</summary>
		protected bool IogMagnifierOneTick { get; set; } = false;

		private _OrderFlow.FlowEngine m_flow;
		// T-OF1: the MC-free state (formerly the m_flow* / m_mc* / m_chunk* / m_idle* fields here) is _OrderFlow.OrderFlowHostState, created
		// by the first StartCalc with OrderFlowEnabled = true and kept for the object's life (null: order flow never enabled).
		private _OrderFlow.OrderFlowHostState m_of;
		private int m_flowPasses;   // StartCalc passes counted while m_of was null (keeps McRecalcGate.Pass numbering: every StartCalc is a pass)
		private List<IDataLoaderResult> m_flowLoads;   // under m_of.Lock; created with m_of
		/// <summary>Spec S1: the MultiCharts chart type (Bars.Request.Resolution.ChartType) of the McBidAsk level request.
		/// Live Check 9a: the enum has no VolumeDelta member; FootPrint is the per-level Ask/Bid-traded chart type.</summary>
		protected ChartType McBidAskChartType { get; set; } = ChartType.FootPrint;
		// Review B1: process-wide loop guard keyed by the request signature (a new strategy object starts with a fresh m_of.McGate).
		// Lock order: m_of.Lock, then s_mcRecalcGuardLock (which takes no other lock).
		private static readonly object s_mcRecalcGuardLock = new object();
		private static readonly _OrderFlow.McRecalcLoopGuard s_mcRecalcGuard = new _OrderFlow.McRecalcLoopGuard();
		// Tick-chunk spec §5: one DataLoader request per session and stream (m_of.Chunks; null: legacy single request).
		private Dictionary<int, IDataLoaderResult> m_chunkLoads;        // under m_of.Lock (lazy): chunk id -> its request, ended when finished
		private List<Bar>[] m_chunkRtBuf;                                // under m_of.Lock (lazy): RT ticks before the RT chunk's history is released
		private RequestQuoteField[] m_chunkFields;                       // stream -> quote field

		/// <summary>VPF-5: the engine (null when OrderFlowEnabled is false). Lock-free reads are safe from CalcBar.</summary>
		protected _OrderFlow.FlowEngine Flow { get { return m_flow; } }

		/// <summary>Review nit: true while this pass may still be thrown away by ExecControl.Recalculate() (McBidAsk history not yet
		/// decided and a recalc still allowed, or a recalc already triggered). Derived strategies can skip order logic meanwhile.
		/// Calc thread.</summary>
		protected bool RecalcPending
		{
			get { return m_of != null && m_of.RecalcPending(FlowCfg, s_mcRecalcGuardLock, s_mcRecalcGuard); }
		}

		// McRecalcGuardWindowSec <= 0 does not disable the guard: the window is at least 1 second (OrderFlowHostState.GuardWindow).

		/// <summary>VPF-5 pass start (StartCalc; T-OF1: protected so _VolumeProfileFuturesBase calls it at its own position).</summary>
		protected void startOrderFlow()
		{
			if (m_of == null)
			{
				m_flowPasses++;
				if (!OrderFlowEnabled) return;   // T-OF1 lazy: never enabled = nothing allocated, nothing requested
				m_of = new _OrderFlow.OrderFlowHostState();
				m_of.McGate.Pass = m_flowPasses - 1;   // BeginPass below makes it this pass's number, as before the move
				m_flowLoads = new List<IDataLoaderResult>();
			}
			stopOrderFlowLoads();
			// Recalc spec §4.2: new pass. m_of.McCache and the gate's recalc count are deliberately NOT reset here or in StopCalc.
			lock (m_of.Lock) m_of.McGate.BeginPass();
			m_of.McSig = m_of.McGuardKey = null; m_of.McCacheHit = m_of.McCacheStoredLogged = m_of.McRecalcDecided = m_of.McRecalcTriggered = false;
			m_of.IdleArmed = m_of.IdleTimeoutLogged = m_of.IdleDoneLogged = false;
			lock (m_of.Lock)
			{
				if (m_of.Chunks != null) m_of.ChunkIdSeed = m_of.Chunks.NextId + 1000;
				m_of.Chunks = null; m_chunkLoads = null; m_chunkRtBuf = null; m_of.LastClosedEt = DateTime.MinValue;
				m_of.McReqId = 0; m_mcResult = null; m_of.StateBase = 0;
				m_of.SrcTally = null;
			}
			m_of.WaitKey = DateTime.MinValue; m_of.ChunkSummaryLogged = false;
			m_flow = null; m_of.LoaderStarted = false; m_of.Logged = false;
			m_of.McLoaded = 0; m_of.McFirst = DateTime.MaxValue; m_of.McLast = DateTime.MinValue; m_of.McHistoryDone = m_of.McLoadedLogged = false; m_of.McDiagLogged = null; m_of.McCallbacks = 0; m_mcResult = null; m_of.McStarted = false; m_of.McHistBatches = m_of.McHistNullBatches = m_of.McHistBars = 0; m_of.McHistLevels = 0;
			m_of.McSession = DateTime.MinValue; m_of.McSessBars = m_of.McSessAgree = m_of.McSessCover = m_of.McSessCmp = 0; m_of.McSessFellLogged = false;
			m_of.VolDiag = null;   // diag counters per pass
			m_of.ClosedBar = -1; m_of.IogBar = -1; m_of.IogLastVol = 0;
			for (int i = 0; i < m_of.HistoryDone.Length; i++) m_of.HistoryDone[i] = false;
			if (!OrderFlowEnabled) return;
			if (FlowTickSource != EFlowTickSource.DataLoader) FlowCfg.QuotesExpected = false;
			readChartVolumeBasis();   // T-OF1: same typed Bars.Info.BVO read as _VolumeProfileBase.StartCalc (needed on every host)
			FlowCfg.BuildVolumeOn = ChartVolumeBasis;   // typed Bars.Info.BVO, read by _VolumeProfileBase.StartCalc (futures + Tick Count threw there)
			m_flow = new _OrderFlow.FlowEngine(tickSize(), FlowCfg) { journal = queueSink(ETraceLevel.Journal), warnOnce = queueSink(ETraceLevel.Warning), infoOnce = queueSink(ETraceLevel.Info) };
		}

		// Probe: StopCalc runs on the UI thread, not the calc thread. Nothing here reads Bars/Output; the drained lines go through
		// trace(), which off the calc thread stamps the cached last bar time (_CustomSignal.noteCalcThread).
		/// <summary>VPF-5 pass stop (T-OF1: first step of _CustomSignal.StopCalc, or of _VolumeProfileFuturesBase.StopCalc as before).</summary>
		protected void flowStopCalc()
		{
			if (m_of == null) return;   // never enabled: nothing to flush or end
			if (m_of.McStarted)
			{
				IDataLoaderResult mr = m_mcResult;
				// PG §4.7.4: IsCompleted is the only documented status member of IDataLoaderResult.
				drainFlowQueue();
				engineSink(ETraceLevel.Journal)?.Invoke(mcStopLine(mr, "stopCalc"));
			}
			drainFlowQueue();
			tickChunkSummary();
			string srcLine; lock (m_of.Lock) srcLine = m_of.SrcTally != null ? m_of.SrcTally.Flush() : null;
			if (srcLine != null) engineSink(ETraceLevel.Info)?.Invoke(srcLine);   // the open (last) session of the pass
			stopOrderFlowLoads();
			drainFlowQueue();
		}

		// Review S4: copy the list under the lock, end the requests outside it (a callback may be waiting on m_of.Lock) and queue
		// any failure (StartCalc calls this: no trace there; the queue is drained on the calc thread).
		private void stopOrderFlowLoads()
		{
			List<IDataLoaderResult> loads;
			lock (m_of.Lock)
			{
				if (m_flowLoads.Count == 0) { m_chunkLoads = null; return; }   // review 2 item 4
				loads = new List<IDataLoaderResult>(m_flowLoads);
				m_flowLoads.Clear();
				m_chunkLoads = null;
			}
			endLoads(loads, "stop");
		}

		// Calc thread, outside m_of.Lock.
		private void endLoads(List<IDataLoaderResult> loads, string when)
		{
			if (loads == null) return;
			foreach (IDataLoaderResult r in loads)
			{
				if (r == null) continue;
				try { DataLoader.EndLoadData(r); }
				catch (Exception ex) { enqueueFlowMsg(ETraceLevel.Journal, $"OF loader endLoadData exception({ex.GetType().FullName}) message({ex.Message}) when({when})"); }
			}
		}

		// Calc thread only.
		private string mcStopLine(IDataLoaderResult mr, string when)
		{
			// PG §4.7.4: IsCompleted is the only documented status member of IDataLoaderResult.
			return $"OF McBidAsk diag stop callbacks({System.Threading.Interlocked.CompareExchange(ref m_of.McCallbacks, 0, 0)}) result({(mr == null ? "null" : "set")}) pending({(mr != null && !mr.IsCompleted ? 1 : 0)}) historyDone({m_of.McHistoryDone}) when({when})";
		}

		// The F-OF loader start (and its McBidAsk gate diag), once per pass. updateOrderFlow calls it each bar; with T-OF2 the first CalcBar's
		// M-TICK step calls it first (tryShareTradeTicks), so the F-OF chunk plan exists when M-TICK asks for its first bar.
		private void ensureFlowLoader()
		{
			if (!m_of.LoaderStarted && FlowCfg.McBidAsk != _OrderFlow.EMcBidAsk.Off)
				lock (m_of.Lock) mcDiag("gate", $"OF McBidAsk diag gate tickSource({FlowTickSource}) mcBidAsk({FlowCfg.McBidAsk}) startsLoader({FlowTickSource == EFlowTickSource.DataLoader})");
			if (FlowTickSource == EFlowTickSource.DataLoader && !m_of.LoaderStarted) startFlowLoader();
		}

		private void startFlowLoader()
		{
			m_of.LoaderStarted = true;
			int first = Bars.FullSymbolData.Current - 1;
			DateTime firstBar = Bars.FullSymbolData.Time[first];
			// The last bar of the chart (PG: FullSymbolData.Count = bars on the chart; Time[k] is k bars back from Current; P-RC6 confirmed).
			DateTime lastBar = Bars.FullSymbolData.Time[Bars.FullSymbolData.Current - Bars.FullSymbolData.Count];
			DateTime from = firstBar.AddDays(-1);   // covers the first bar's opening ticks
			DateTime to = lastBar.AddDays(1);       // Recalc spec §4.5: clamp to the chart (was DateTime.Now + 1 day)
			var fields = FlowCfg.QuotesExpected
				? new[] { RequestQuoteField.Trade, RequestQuoteField.Bid, RequestQuoteField.Ask } : new[] { RequestQuoteField.Trade };
			if (FlowCfg.TickChunkByDay && planTickChunks(firstBar, lastBar, to, fields)) pumpTickChunks();
			else
			{
				// Review B2: pass-unique states (taken from the chunk id space, so no chunk or earlier-pass callback matches),
				// set before BeginLoadData so even a first batch delivered before it returns is accepted.
				int stateBase;
				lock (m_of.Lock) { stateBase = m_of.StateBase = m_of.ChunkIdSeed; m_of.ChunkIdSeed += 1000; }
				for (int i = 0; i < fields.Length; i++)
				{
					InstrumentDataRequest req = Bars.Request;
					req.Resolution = new Resolution(EResolution.Tick, 1);
					req.QuoteField = fields[i];
					setRequestWindow(ref req, from, to);
					req.Subscribe2RT = true;
					IDataLoaderResult r = DataLoader.BeginLoadData(req, onFlowData, stateBase + i);
					if (fields[i] == RequestQuoteField.Trade) m_tradeLedger?.AddOf();
					lock (m_of.Lock) m_flowLoads.Add(r);
				}
			}
			if (FlowCfg.McBidAsk != _OrderFlow.EMcBidAsk.Off)
			{
				try { mcStartOrReplay(firstBar, lastBar, from, to); }
				catch (Exception ex) { engineSink(ETraceLevel.Journal)?.Invoke($"OF McBidAsk diag start exception({ex.GetType().FullName}) message({ex.Message})"); }
			}
		}

		// Recalc spec §4.5: the request window (setRequestWindow) and its journal text (requestWindowText) live in _CustomSignal,
		// shared with M-TICK.

		// Recalc spec §4.2: replay the cache when it holds this request's completed history (no new request; a tail request on a
		// live chart), otherwise clear it and request the full window. Calc thread only.
		private void mcStartOrReplay(DateTime firstBar, DateTime lastBar, DateTime from, DateTime to)
		{
			Resolution cr = Bars.Request.Resolution;
			string sig = $"{Bars.Info.Name}|{Bars.Info.DataFeed}|{cr.Type}|{cr.Size}|{McBidAskChartType}|{FlowCfg.McBidAsk}|{firstBar:yyyy-MM-dd HH:mm:ss}";
			m_of.McSig = sig;
			m_of.McGuardKey = _OrderFlow.GuardKey(GetType().FullName, sig);
			bool live = chartIsLive(lastBar);
			_OrderFlow.McCacheMiss miss; int sets; long levels; DateTime cFirst, cLast; int pass, recalcs; bool forgot = false;
			lock (m_of.Lock)
			{
				miss = m_of.McCache.Miss(sig, firstBar, lastBar);
				if (miss == _OrderFlow.McCacheMiss.None)
				{
					m_of.McCache.ReplayInto(m_flow);
					m_of.McLoaded = m_of.McCache.Sets; m_of.McFirst = m_of.McCache.First; m_of.McLast = m_of.McCache.Last;
					m_of.McHistoryDone = true;
					m_mcResult = null; m_of.McReqId = 0;   // review B2b: no request of this pass yet; earlier callbacks are stale
				}
				else
				{
					// Gate-ABA (Live Check 9a rerun): a different request (A -> B -> A) is fresh data, so the per-object recalc history
					// is dropped; a real loop returns with the same signature and never gets here (process guard = backstop).
					if (miss == _OrderFlow.McCacheMiss.Signature && m_of.McGate.RecalcSignature != null) { m_of.McGate.Forget(); forgot = true; }
					m_of.McCache.Clear();
					m_of.McCache.Signature = sig; m_of.McCache.RequestFrom = from; m_of.McCache.RequestTo = to;
				}
				sets = m_of.McCache.Sets; levels = m_of.McCache.Levels; cFirst = m_of.McCache.First; cLast = m_of.McCache.Last;
				pass = m_of.McGate.Pass; recalcs = m_of.McGate.CountFor(sig);
			}
			if (miss != _OrderFlow.McCacheMiss.None)
			{
				engineSink(ETraceLevel.Journal)?.Invoke($"OF McBidAsk cache miss reason({_OrderFlow.McLevelCache.MissName(miss)}) sig({sig})" + (forgot ? " recalcGate(reset)" : ""));
				startMcLevelLoader(from, to, "full");
				return;
			}
			m_of.McCacheHit = true;
			m_of.McRecalcDecided = true;   // levels are present from the first bar: nothing to recalculate in this pass
			DateTime tailFrom = sets > 0 ? cLast : from;
			engineSink(ETraceLevel.Journal)?.Invoke($"OF McBidAsk cache hit sets({sets}) levels({levels}) first({cFirst:yyyy-MM-dd HH:mm}) last({cLast:yyyy-MM-dd HH:mm}) pass({pass}) " +
				(live ? $"request(tail from({tailFrom:yyyy-MM-dd HH:mm}))" : "request(none)"));
			if (recalcs > 0) engineSink(ETraceLevel.Journal)?.Invoke($"OF McBidAsk recalc pass using cache pass({pass}) recalcCount({recalcs})");
			if (live) startMcLevelLoader(tailFrom, DateTime.Now.AddDays(1), "tail");
		}

		// chartIsLive(lastBar): _CustomSignal (shared with M-TICK).

		// Spec S1 ingestion: one more request, a copy of Bars.Request with ChartType McBidAskChartType (FootPrint). PROBES P-BA2..P-BA4 open;
		// Data2 / RTData2 / BarPriceLevels / PriceLevel are read through the typed API.
		private void startMcLevelLoader(DateTime from, DateTime to, string kind)
		{
			InstrumentDataRequest req = Bars.Request;
			Resolution res = req.Resolution;
			// MC forum t=52737 (MC support): Data2 stays null unless the FootPrint resolution is built with CreateFootPrint
			// (delta + footprint modes). Other chart types: set the enum directly.
			CumulativeDeltaChartType deltaType = CumulativeDeltaChartType.ASK_TRADE_BID_TRADE;
			FootPrintChartType fpType = FootPrintChartType.BID_ASK_VOL;
			bool fpPct = false;
			bool footPrint = McBidAskChartType == ChartType.FootPrint;
			if (footPrint)
				res = Resolution.CreateFootPrint(res.Type, res.Size, deltaType, fpType, fpPct);
			else
				res.ChartType = McBidAskChartType;
			req.Resolution = res;
			setRequestWindow(ref req, from, to);   // Recalc spec §4.5: last chart bar + 1 day (tail requests on a live chart: now + 1 day)
			req.Subscribe2RT = true;
			m_of.McStarted = true;
			int id;
			// Review B2b: the request id is set before BeginLoadData (a callback may arrive before it returns); onMcLevels drops
			// any callback whose state is not this id (a different result object is only logged: review 2 deviation 1).
			lock (m_of.Lock) { id = m_of.McReqId = ++m_of.McReqSeq; m_mcResult = null; }
			IDataLoaderResult r = DataLoader.BeginLoadData(req, onMcLevels, id);
			lock (m_of.Lock)
			{
				if (m_of.McReqId == id) m_mcResult = r;   // kept alive here and in m_flowLoads until EndLoadData
				m_flowLoads.Add(r);
			}
			// Recalc spec §7.1: log what was built (the CreateFootPrint arguments are typed locals). API dump (P-RC9): after
			// CreateFootPrint the resolution reads ChartType=Regular, DeltaType=None, HaveDelta=True, so Regular is expected.
			string builder = footPrint
				? $"builder(CreateFootPrint delta({deltaType}) footprint({fpType}) pct({fpPct})) resChartType({res.ChartType}) haveDelta({res.HaveDelta})"
				: $"builder(ChartType) resChartType({res.ChartType}) haveDelta({res.HaveDelta})";
			// IsCompleted is the only documented status member (PG §4.7.4); no error/status field is documented, so none is logged.
			engineSink(ETraceLevel.Journal)?.Invoke($"OF McBidAsk diag request kind({kind}) resType({res.Type}) resSize({res.Size}) {builder} {requestWindowText(req)} " +
				$"subscribe2RT({req.Subscribe2RT}) quoteField({req.QuoteField}) beginLoadData({(r == null ? "null" : "result")}) isCompleted({(r == null ? "n/a" : r.IsCompleted.ToString())})");
		}

		// Recalc spec §4.3: the gate decision. Caller holds m_of.Lock. Reads no MC member (the callback fallback calls it).
		private _OrderFlow.RecalcDecision mcRecalcDecision()
		{
			// Review B1: the process-wide guard is recorded inside (both callers act on Recalc immediately)
			return m_of.DecideRecalc(FlowCfg, s_mcRecalcGuardLock, s_mcRecalcGuard);
		}

		// Caller holds m_of.Lock. Reads no MC member.
		private string mcTriggeredLine(string from)
		{
			return m_of.TriggeredLine(from, FlowCfg);
		}

		// Recalc spec §4.3 steps 3-4. Calc thread only (end of CalcBar, OnRecalcLastBarAfterEvent). Returns true when
		// ExecControl.Recalculate() was called and returned. Probe P-RC4: it does not return; MC unwinds with _ELAPI_exception_Wrap_
		// (StopCalc, then StartCalc of the next pass), which must propagate: no try/catch on this path.
		private bool mcRecalcCheck(string from)
		{
			if (m_of.McSig == null) return false;
			bool done; _OrderFlow.RecalcDecision d = _OrderFlow.RecalcDecision.Wait;
			int sets = 0; long levels = 0; DateTime cFirst = DateTime.MinValue, cLast = DateTime.MinValue; string line = null, skipLine = null;
			lock (m_of.Lock)
			{
				done = m_of.McHistoryDone;
				if (done && !m_of.McCacheStoredLogged) { sets = m_of.McCache.Sets; levels = m_of.McCache.Levels; cFirst = m_of.McCache.First; cLast = m_of.McCache.Last; }
				if (done && !m_of.McRecalcDecided)
				{
					d = mcRecalcDecision();
					m_of.McRecalcDecided = true;
					if (d == _OrderFlow.RecalcDecision.Recalc) { line = mcTriggeredLine(from); m_of.McGate.NoteRecalc(m_of.McSig); }
					else if (d != _OrderFlow.RecalcDecision.Wait && d != _OrderFlow.RecalcDecision.SkipProcessGuard) skipLine = m_of.McGate.SkipLine(d, m_of.McSig, FlowCfg.McRecalcMax);
				}
			}
			if (!done) return false;
			if (!m_of.McCacheStoredLogged)
			{
				m_of.McCacheStoredLogged = true;
				if (!m_of.McCacheHit)
					engineSink(ETraceLevel.Journal)?.Invoke($"OF McBidAsk cache stored sets({sets}) levels({levels}) first({cFirst:yyyy-MM-dd HH:mm}) last({cLast:yyyy-MM-dd HH:mm}) sig({m_of.McSig})");
			}
			if (line == null)
			{
				if (d == _OrderFlow.RecalcDecision.SkipProcessGuard)
					engineSink(ETraceLevel.Journal)?.Invoke($"OF McBidAsk recalc skipped reason({_OrderFlow.McRecalcGate.SkipReason(d)}) maxPerKey({FlowCfg.McRecalcGuardMaxPerKey}) windowSec({FlowCfg.McRecalcGuardWindowSec}) key({m_of.McGuardKey})");
				else if (skipLine != null)
					engineSink(ETraceLevel.Journal)?.Invoke(skipLine);   // reason + recalcCount(n/McRecalcMax) recalcSig(..)
				return false;
			}
			engineSink(ETraceLevel.Journal)?.Invoke(line);
			drainFlowQueue();
			ExecControl.Recalculate();   // Recalc spec §2: restarts from StartCalc; last statement, never inside a try/catch
			return true;
		}

		// Recalc spec §4.3 step 5: on the last chart bar, while loader work is pending, ask MC for OnRecalcLastBarAfterEvent.
		private void flowIdleArm()
		{
			if (m_of.IdleArmed || !Bars.LastBarOnChart || Bars.Status != EBarState.Close || !idleWorkPending()) return;
			m_of.IdleArmed = true;
			m_of.IdleSince = DateTime.Now;
			engineSink(ETraceLevel.Journal)?.Invoke($"OF McBidAsk idle poll armed ms({FlowCfg.McIdlePollMs})");
			ExecControl.RecalcLastBarAfter(TimeSpan.FromMilliseconds(Math.Max(100, FlowCfg.McIdlePollMs)));
		}

		// Calc thread only.
		private bool idleWorkPending()
		{
			bool queued = m_of.QueueCount > 0;
			bool mc = m_of.McWorkPending();
			return queued || mc || tickChunksPending() > 0;
		}

		// Tick-chunk spec §5.1: plan one chunk per session (flowPlanChunks; futures: per Globex day) (calc thread). false: nothing to chunk (legacy single request).
		private bool planTickChunks(DateTime firstBar, DateTime lastBar, DateTime rtTo, RequestQuoteField[] fields)
		{
			var closed = new List<DateTime>();
			DateTime gx0, gx1;
			List<_OrderFlow.DayChunk> days = flowPlanChunks(firstBar, lastBar, closed, out gx0, out gx1);   // T-OF1 hook (futures: Globex days, as before)
			if (days.Count == 0)
			{
				engineSink(ETraceLevel.Journal)?.Invoke($"OF tick chunk plan days(0) first({gx0:yyyy-MM-dd}) last({gx1:yyyy-MM-dd}) -> single request");
				return false;
			}
			var streams = new int[fields.Length];
			for (int i = 0; i < streams.Length; i++) streams[i] = i;
			m_chunkFields = fields;
			m_of.ChunkRtTo = rtTo;
			m_of.ChunkLive = chartIsLive(lastBar);   // review S2: only a live chart's RT chunk subscribes
			lock (m_of.Lock)
				m_of.Chunks = new _OrderFlow.TickChunkScheduler(days, streams, FlowCfg.TickChunkMaxInFlightDays, FlowCfg.TickChunkSplitOnFail, m_of.ChunkIdSeed);
			bool skipLate = FlowCfg.TickChunkLate == _OrderFlow.ETickChunkLate.Skip && FlowCfg.TickChunkWaitMs <= 0;
			engineSink(ETraceLevel.Journal)?.Invoke($"OF tick chunk plan days({days.Count}) first({days[0].GlobexDate:yyyy-MM-dd}) last({days[days.Count - 1].GlobexDate:yyyy-MM-dd}) " +
				$"streams({streams.Length}) maxInFlightDays({m_of.Chunks.MaxInFlightDays}) splitOnFail({m_of.Chunks.SplitOnFail}) late({(skipLate ? "Skip" : "Load")}) " +
				$"waitMs({FlowCfg.TickChunkWaitMs}) timeoutSec({FlowCfg.TickChunkTimeoutSec}) boundaryEt({FlowCfg.TickChunkBoundaryEt:hh\\:mm}) closedDays({closed.Count}) live({m_of.ChunkLive})");
			if (traceOn(ETraceLevel.Info))
				foreach (DateTime d in closed) trace(ETraceLevel.Info, $"OF tick chunk skipped day({d:yyyy-MM-dd}) reason(closedDay)");
			return true;
		}

		// Tick-chunk spec §5.2: issue the next chunks, end finished requests (calc thread: CalcBar, idle event, wait loop).
		private void pumpTickChunks()
		{
			if (m_of.Chunks == null || m_flow == null) return;
			var skipped = new List<_OrderFlow.TickChunk>();
			List<_OrderFlow.TickChunk> issue;
			bool skipLate = FlowCfg.TickChunkLate == _OrderFlow.ETickChunkLate.Skip && FlowCfg.TickChunkWaitMs <= 0;   // a wait loads late days
			List<IDataLoaderResult> toEnd = null;
			List<string> timeoutLines = null;
			lock (m_of.Lock)
			{
				// Review S3: a chunk silent for TickChunkTimeoutSec is failed (a first failure splits; sub-chunks then log attempt(2)).
				if (FlowCfg.TickChunkTimeoutSec > 0)
				{
					DateTime now = DateTime.UtcNow;   // review 2 item 2: IssuedAt/LastActivity are UTC (no DST jump)
					foreach (_OrderFlow.TickChunk c in m_of.Chunks.TimedOut(now, TimeSpan.FromSeconds(FlowCfg.TickChunkTimeoutSec)))
					{
						string outcome = m_of.Chunks.Complete(c, false, 0, null);
						(timeoutLines ?? (timeoutLines = new List<string>())).Add($"OF tick chunk timeout day({c.Day:yyyy-MM-dd}) stream({c.Stream}) sub({c.Sub}) attempt({c.Attempt}) id({c.Id}) " +
							$"sec({(now - c.IssuedAt).TotalSeconds:0}) timeoutSec({FlowCfg.TickChunkTimeoutSec}) next({outcome})");
					}
					if (timeoutLines != null) releaseChunks();
				}
				// Review S4: finished requests are removed under the lock and ended outside it. The RT chunk's request stays open
				// only while it is Done on a live chart (its subscription feeds RT ticks); a failed or replaced RT chunk is ended.
				if (m_chunkLoads != null)
				{
					List<int> ended = null;
					foreach (KeyValuePair<int, IDataLoaderResult> kv in m_chunkLoads)
					{
						_OrderFlow.TickChunk c = m_of.Chunks.Find(kv.Key);
						if (c == null || !c.Finished) continue;
						if (c.Rt && !c.Replaced && c.State == _OrderFlow.ChunkState.Done && m_of.ChunkLive) continue;
						(toEnd ?? (toEnd = new List<IDataLoaderResult>())).Add(kv.Value);
						m_flowLoads.Remove(kv.Value);
						(ended ?? (ended = new List<int>())).Add(kv.Key);
					}
					if (ended != null) foreach (int id in ended) m_chunkLoads.Remove(id);
				}
				issue = m_of.Chunks.Next(m_of.LastClosedEt, skipLate, skipped);
				foreach (_OrderFlow.TickChunk c in issue)
				{
					c.ReqFrom = flowBarTime(c.FromEt);
					c.ReqTo = c.Rt ? (m_of.ChunkRtTo > flowBarTime(c.ToEt) ? m_of.ChunkRtTo : flowBarTime(c.ToEt)) : flowBarTime(c.ToEt);
					c.IssuedAt = DateTime.UtcNow;
				}
			}
			endLoads(toEnd, "chunk");
			if (timeoutLines != null) foreach (string l in timeoutLines) enqueueFlowMsg(ETraceLevel.Journal, l);
			bool info = traceOn(ETraceLevel.Info);
			if (info)
				foreach (_OrderFlow.TickChunk c in skipped)
					trace(ETraceLevel.Info, $"OF tick chunk skipped day({c.Day:yyyy-MM-dd}) stream({c.Stream}) sub({c.Sub}) reason({c.SkipReason}) calcEt({m_of.LastClosedEt:yyyy-MM-dd HH:mm})");
			foreach (_OrderFlow.TickChunk c in issue)
			{
				InstrumentDataRequest req = Bars.Request;   // TimeZone (RequestTimeZone) kept as copied: the chart's zone, same as the clock's bar zone
				req.Resolution = new Resolution(EResolution.Tick, 1);
				req.QuoteField = m_chunkFields[c.Stream];
				setRequestWindow(ref req, c.ReqFrom, c.ReqTo);
				req.Subscribe2RT = c.Rt && m_of.ChunkLive;   // review S2: a historical chart never subscribes
				if (info) trace(ETraceLevel.Info, $"OF tick chunk start day({c.Day:yyyy-MM-dd}) stream({c.Stream}) sub({c.Sub}) attempt({c.Attempt}) id({c.Id}) rt({c.Rt}) " +
					$"subscribe2RT({req.Subscribe2RT}) et({c.FromEt:yyyy-MM-dd HH:mm}..{c.ToEt:yyyy-MM-dd HH:mm}) {requestWindowText(req)}");
				IDataLoaderResult r = DataLoader.BeginLoadData(req, onFlowData, c.Id);   // state: the chunk id (boxed int)
				if (m_chunkFields[c.Stream] == RequestQuoteField.Trade) m_tradeLedger?.AddOf();
				lock (m_of.Lock)
				{
					m_flowLoads.Add(r);
					(m_chunkLoads ?? (m_chunkLoads = new Dictionary<int, IDataLoaderResult>()))[c.Id] = r;
				}
			}
		}

		private int tickChunksPending() { return m_of.ChunksPending(); }

		// Calc thread; once per pass (idle done or StopCalc).
		private void tickChunkSummary()
		{
			if (m_of.ChunkSummaryLogged) return;
			int days, done, failed, skipped, pending; long ticks, late, backlog;
			lock (m_of.Lock)
			{
				if (m_of.Chunks == null) return;
				days = m_of.Chunks.Days;
				m_of.Chunks.Summary(out done, out failed, out skipped, out ticks, out late);
				pending = m_of.Chunks.Pending();
				backlog = m_flow != null ? m_flow.BacklogDropped : 0;
			}
			m_of.ChunkSummaryLogged = true;
			engineSink(ETraceLevel.Journal)?.Invoke($"OF tick chunk summary days({days}) done({done}) failed({failed}) skipped({skipped}) pending({pending}) ticks({ticks}) lateDropped({late}) backlogDropped({backlog})");
		}

		// Recalc spec §4.3: MC calls this after ExecControl.RecalcLastBarAfter (forum t=43339: it does not recalculate by itself).
		// Probe (historical chart, no RT, no auto-trading): it fires ~1 s after RecalcLastBarAfter(1 s) (P-RC2), on the calc thread
		// with Bars.Time[0] readable (P-RC3); Recalculate() here unwinds with _ELAPI_exception_Wrap_ (P-RC4).
		protected override void OnRecalcLastBarAfterEvent()
		{
			base.OnRecalcLastBarAfterEvent();
			if (m_of == null && flowStepsInCustomSignal) return;   // T-OF1: order flow never enabled on a generic host: as before the move, nothing here
			noteCalcThread();
			if (m_flow == null || !m_of.IdleArmed) return;
			m_of.AutoTradingSnap = Environment.IsAutoTradingMode;
			drainFlowQueue();
			pumpTickChunks();
			if (mcRecalcCheck("idle")) return;
			if (idleWorkPending())
			{
				if ((DateTime.Now - m_of.IdleSince).TotalSeconds < FlowCfg.McIdleTimeoutSec)
					ExecControl.RecalcLastBarAfter(TimeSpan.FromMilliseconds(Math.Max(100, FlowCfg.McIdlePollMs)));
				else if (!m_of.IdleTimeoutLogged)
				{
					m_of.IdleTimeoutLogged = true;
					bool hd; lock (m_of.Lock) hd = m_of.McHistoryDone;
					engineSink(ETraceLevel.Journal)?.Invoke($"OF McBidAsk idle poll timeout sec({FlowCfg.McIdleTimeoutSec}) historyDone({hd}) chunksPending({tickChunksPending()})");
				}
				return;
			}
			if (m_of.IdleDoneLogged) return;
			m_of.IdleDoneLogged = true;
			if (m_of.McStarted) engineSink(ETraceLevel.Journal)?.Invoke(mcStopLine(m_mcResult, "idle"));
			tickChunkSummary();
		}

		private volatile IDataLoaderResult m_mcResult;   // loader diagnostics (the counters are in m_of)

		// Queue one diagnostic line once per key (any thread, under m_of.Lock). Drained to the journal on the calc thread.
		private void mcDiag(string key, string line)
		{
			m_of.McDiagOnce(key, line, (int)ETraceLevel.Journal);
		}

		// DataLoader callbacks run on another thread (PG §4.7.4) and must not touch Bars, Output, trace() or engineSink
		// (MC: "Unaccessible property(method): Bars. Calculation thread only."). They queue plain strings; the calc thread drains.
		// T-OF1: the queue (and its own lock) is OrderFlowHostState.Enqueue / TakeQueue; levels cross as the typed enum's int value.

		private void enqueueFlowMsg(ETraceLevel level, string msg)
		{
			m_of.Enqueue((int)level, msg);
		}

		// Thread-safe sink for engine delegates: the level filter is evaluated here (calc thread); the returned delegate only queues.
		private Action<string> queueSink(ETraceLevel level)
		{
			if (!traceOn(level)) return null;
			return s => enqueueFlowMsg(level, s);
		}

		// Calc thread only (CalcBar start, StopCalc).
		private void drainFlowQueue()
		{
			if (m_of == null) return;   // never enabled: nothing queued
			List<KeyValuePair<int, string>> q = m_of.TakeQueue();
			if (q == null) return;
			foreach (KeyValuePair<int, string> m in q) engineSink((ETraceLevel)m.Key)?.Invoke(m.Value);
		}

		// Typed PG §4.7.4 API: IDataLoaderResult.Data2 (BarPriceLevels[]) / RTData2 (BarPriceLevels?); BarPriceLevels.Levels
		// (PriceLevel[]) and .Time; PriceLevel.Price / UpVolume / DownVolume (MC forum t=52737). No string lookups.
		private void onMcLevels(IDataLoaderResult result)
		{
			bool recalcNow = false;
			try
			{
				System.Threading.Interlocked.Increment(ref m_of.McCallbacks);
				lock (m_of.Lock)
				{
					// Entry diagnostic before any null/m_flow check: typed members only (Event, IsCompleted, Data2, RTData2; PG §4.7.4 + API dump).
					// No error/status field is documented on IDataLoaderResult, so none is logged.
					try
					{
						if (result == null) mcDiag("entry:null", "OF McBidAsk diag entry result(null)");
						else
						{
							BarPriceLevels[] d2 = result.Data2; BarPriceLevels? rt2 = result.RTData2;
							mcDiag("entry:" + result.Event + ":" + result.IsCompleted + ":" + (d2 == null) + ":" + rt2.HasValue,
								$"OF McBidAsk diag entry event({result.Event}) isCompleted({result.IsCompleted}) data2({(d2 == null ? "null" : d2.Length.ToString())}) rtData2HasValue({rt2.HasValue}) flow({(m_flow == null ? "null" : "set")})");
						}
					}
					catch (Exception ex) { mcDiag("entryex:" + ex.GetType().Name, $"OF McBidAsk diag entry exception({ex.GetType().FullName}) message({ex.Message})"); }
					if (m_flow == null || result == null) return;
					// Review B2b: a callback of an earlier request (previous pass, or before a cache hit) waiting on m_of.Lock is dropped.
					if (!_OrderFlow.IsCurrentRequest(result.State, m_of.McReqId))
					{
						mcDiag("stale", $"OF McBidAsk diag stale callback dropped event({result.Event}) state({result.State}) current({m_of.McReqId})");
						return;
					}
					// Review 2 deviation 1: accepted on the state id alone; a different result object is logged once, not rejected
					// (not verified that MC passes the BeginLoadData object to every callback; revisit after the probe).
					if (!_OrderFlow.SameResult(result, m_mcResult))
						mcDiag("resultMismatch", $"OF McBidAsk diag result object differs from BeginLoadData result, accepted event({result.Event}) state({result.State})");
					bool completed = false;
					try
					{
						completed = result.IsCompleted;
						mcDiag("event:" + result.Event + ":" + completed, $"OF McBidAsk diag event({result.Event}) isCompleted({completed})");
						if (result.Event == DataLoadedEvent.History)
						{
							BarPriceLevels[] data = result.Data2;
							if (data == null) m_of.McHistNullBatches++;
							else foreach (BarPriceLevels bpl in data) { m_of.McHistBars++; m_of.McHistLevels += bpl.Levels == null ? 0 : bpl.Levels.Length; mcSet(bpl); }
							m_of.McHistBatches++;
							// Cumulative over all history batches, logged once at completion.
							if (completed) mcDiag("hist:done", $"OF McBidAsk diag history done batches({m_of.McHistBatches}) nullData2Batches({m_of.McHistNullBatches}) data2Bars({m_of.McHistBars}) levels({m_of.McHistLevels})");
						}
						else if (result.Event == DataLoadedEvent.RTNewBar)
						{
							BarPriceLevels? rt = result.RTData2;
							mcDiag("rt:" + rt.HasValue, $"OF McBidAsk diag rt rtData2({(rt.HasValue ? "bar levels(" + (rt.Value.Levels == null ? 0 : rt.Value.Levels.Length) + ")" : "none")})");
							if (rt.HasValue) mcSet(rt.Value);
						}
					}
					catch (Exception ex)
					{
						mcDiag("ex:" + ex.GetType().Name, $"OF McBidAsk diag exception({ex.GetType().FullName}) message({ex.Message})");
					}
					// History completion stands even when parsing failed: the loaded line then reports bars(0).
					if (completed && result.Event == DataLoadedEvent.History)
					{
						m_of.McHistoryDone = true;
						m_of.McCache.HistoryDone = true;   // Recalc spec §4.2: the cache now holds the request's complete history
						// Recalc spec §4.3 step 6 fallback (McRecalcFromCallback, off; not needed per P-RC2/P-RC3). Lines are queued; the
						// stored/triggered lines are written by the next calc-thread drain.
						if (FlowCfg.McRecalcFromCallback && m_of.McSig != null && !m_of.McRecalcDecided)
						{
							_OrderFlow.RecalcDecision d = mcRecalcDecision();
							if (d == _OrderFlow.RecalcDecision.Recalc)
							{
								m_of.McRecalcDecided = true;
								enqueueFlowMsg(ETraceLevel.Journal, mcTriggeredLine("callback"));
								m_of.McGate.NoteRecalc(m_of.McSig);
								recalcNow = true;
							}
							else if (d == _OrderFlow.RecalcDecision.SkipProcessGuard)
							{
								m_of.McRecalcDecided = true;
								enqueueFlowMsg(ETraceLevel.Journal, $"OF McBidAsk recalc skipped reason({_OrderFlow.McRecalcGate.SkipReason(d)}) from(callback) maxPerKey({FlowCfg.McRecalcGuardMaxPerKey}) key({m_of.McGuardKey})");
							}
						}
					}
				}
			}
			catch (Exception ex) { enqueueFlowMsg(ETraceLevel.Journal, $"OF McBidAsk callback exception({ex.GetType().FullName}) message({ex.Message})"); }
			if (recalcNow) ExecControl.Recalculate();   // fallback only (off by default); last statement, outside the try (spec §6)
		}

		private void mcSet(BarPriceLevels bpl)
		{
			PriceLevel[] levels = bpl.Levels;
			if (levels == null || levels.Length == 0) return;
			DateTime t = bpl.Time;   // PROBE P-BA3: equals the Data1 bar stamp (unverified)
			var px = new double[levels.Length]; var ask = new double[levels.Length]; var bid = new double[levels.Length];
			for (int k = 0; k < levels.Length; k++)
			{
				// CumulativeDeltaChartType.ASK_TRADE_BID_TRADE: Up = Ask traded, Down = Bid traded (P-BA2, unverified mapping)
				px[k] = levels[k].Price;
				ask[k] = levels[k].UpVolume;
				bid[k] = levels[k].DownVolume;
			}
			m_flow.AddMcLevels(t, px, ask, bid);
			m_of.McCache.Add(t, px, ask, bid);   // Recalc spec §4.2 (caller holds m_of.Lock)
			m_of.McLoaded++;
			if (t < m_of.McFirst) m_of.McFirst = t;
			if (t > m_of.McLast) m_of.McLast = t;
		}

		// S1 journal: loaded line once, T9 per session, tier fall-through once per session
		private void mcJournal(_OrderFlow.FootprintBar fp)
		{
			if (FlowCfg.McBidAsk == _OrderFlow.EMcBidAsk.Off || fp == null) return;
			// Recalc spec §4.3: a bar that closed with no level set before the history completed (caller holds m_of.Lock)
			if (fp.McMiss == "missing" && !m_of.McHistoryDone) m_of.McGate.NoteMissed(fp.CloseTime);
			if (!m_of.McLoadedLogged && m_of.McHistoryDone)
			{
				m_of.McLoadedLogged = true;
				engineSink(ETraceLevel.Journal)?.Invoke($"OF McBidAsk loaded bars({m_of.McLoaded}) first({m_of.McFirst:yyyy-MM-dd HH:mm}) last({m_of.McLast:yyyy-MM-dd HH:mm}) source({(m_of.McCacheHit ? "cache" : "request")}) configChartType({McBidAskChartType}) method({_OrderFlow.McBidAskMethod}) mapping(UpVolume=AskTraded DownVolume=BidTraded UNVERIFIED)");
			}
			if (fp.SessionKey != m_of.McSession)
			{
				if (m_of.McSessBars > 0)
					engineSink(ETraceLevel.Journal)?.Invoke($"OF T9 session({m_of.McSession:yyyy-MM-dd}) signAgree({(m_of.McSessCmp > 0 ? 100.0 * m_of.McSessAgree / m_of.McSessCmp : double.NaN):F1}) bars({m_of.McSessBars}) mcCover({100.0 * m_of.McSessCover / m_of.McSessBars:F1})");
				m_of.McSession = fp.SessionKey; m_of.McSessBars = m_of.McSessAgree = m_of.McSessCover = m_of.McSessCmp = 0; m_of.McSessFellLogged = false;
			}
			m_of.McSessBars++;
			if (!double.IsNaN(fp.McDelta))
			{
				m_of.McSessCover++;
				if (!double.IsNaN(fp.ChainDelta)) { m_of.McSessCmp++; if (Math.Sign(fp.McDelta) == Math.Sign(fp.ChainDelta)) m_of.McSessAgree++; }
			}
			else if (fp.McMiss != null && !m_of.McSessFellLogged && FlowCfg.McBidAsk == _OrderFlow.EMcBidAsk.Prefer)
			{
				m_of.McSessFellLogged = true;
				engineSink(ETraceLevel.Journal)?.Invoke($"OF tier McBidAsk->{fp.Source} reason({fp.McMiss})");
			}
		}

		// DataLoader callback: another thread (PG §4.7.4).
		private void onFlowData(IDataLoaderResult result)
		{
			try
			{
				lock (m_of.Lock)
				{
					if (m_flow == null) return;
					if (m_of.Chunks != null) { if (result.State is int) onChunkData((int)result.State, result); return; }
					// Review B2a: only this pass's legacy requests (a chunk or earlier-pass callback finds no stream)
					int stream = _OrderFlow.LegacyStream(result.State, m_of.StateBase, m_of.HistoryDone.Length);
					if (stream < 0) return;
					if (result.Event == DataLoadedEvent.History)
					{
						if (result.Data != null) foreach (Bar b in result.Data) flowTick(stream, b);
						if (result.IsCompleted) m_of.HistoryDone[stream] = true;
					}
					else if (result.Event == DataLoadedEvent.RTNewBar && result.RTData.HasValue)
					{
						m_of.HistoryDone[stream] = true;
						flowTick(stream, result.RTData.Value);
					}
				}
			}
			catch (Exception ex) { enqueueFlowMsg(ETraceLevel.Journal, $"OF tick loader callback exception({ex.GetType().FullName}) message({ex.Message})"); }
		}

		// DataLoader callback (another thread), under m_of.Lock: one chunk's ticks. Touches only m_of.Chunks, m_flow (via flowTick),
		// the chunk buffers and m_of.HistoryDone; lines are queued.
		private void onChunkData(int id, IDataLoaderResult result)
		{
			_OrderFlow.TickChunk c = m_of.Chunks.Find(id);
			if (c == null || c.Replaced) return;   // an earlier pass, or a chunk replaced by its sub-windows
			c.LastActivity = DateTime.UtcNow;       // review S3: the timeout counts silence (UTC, review 2 item 2)
			if (result.Event == DataLoadedEvent.History)
			{
				if (c.State != _OrderFlow.ChunkState.InFlight) return;
				var buf = c.Payload as List<Bar>;
				if (buf == null) c.Payload = buf = new List<Bar>();
				// memory guard (spec §5.2): a Skip-mode day that ended before the last closed bar can no longer be used
				bool late = !c.Rt && c.ToEt <= m_of.LastClosedEt && FlowCfg.TickChunkLate == _OrderFlow.ETickChunkLate.Skip && FlowCfg.TickChunkWaitMs <= 0;
				try
				{
					if (result.Data != null)
						foreach (Bar b in result.Data)
						{
							DateTime t = b.Time;
							if (t <= c.ReqFrom || (!c.Rt && t > c.ReqTo)) continue;   // (ReqFrom, ReqTo]: bars are close-stamped
							if (late) { c.LateDropped++; continue; }
							buf.Add(b);
						}
				}
				catch (Exception ex)
				{
					string outcome = m_of.Chunks.Complete(c, false, 0, null);
					enqueueFlowMsg(ETraceLevel.Info, $"OF tick chunk failed day({c.Day:yyyy-MM-dd}) stream({c.Stream}) sub({c.Sub}) attempt({c.Attempt}) next({outcome}) exception({ex.GetType().FullName}) message({ex.Message})");
					releaseChunks();
					return;
				}
				if (!result.IsCompleted) return;
				m_of.Chunks.Complete(c, true, buf.Count, buf);
				// Review S3: a weekday chunk with no tick at all is journaled (Info otherwise)
				bool empty = buf.Count == 0 && c.LateDropped == 0 && c.Day.DayOfWeek != DayOfWeek.Saturday && c.Day.DayOfWeek != DayOfWeek.Sunday;
				enqueueFlowMsg(empty ? ETraceLevel.Journal : ETraceLevel.Info, $"OF tick chunk done day({c.Day:yyyy-MM-dd}) stream({c.Stream}) sub({c.Sub}) ticks({buf.Count}) lateDropped({c.LateDropped}) " +
					$"sec({(DateTime.UtcNow - c.IssuedAt).TotalSeconds:0.0})");
				releaseChunks();
			}
			else if (result.Event == DataLoadedEvent.RTNewBar && result.RTData.HasValue && c.Rt && c.State != _OrderFlow.ChunkState.Failed)
			{
				m_of.HistoryDone[c.Stream] = true;
				if (c.Released) { flowTick(c.Stream, result.RTData.Value); if (c.Stream == 0) tickShareRealtime(result.RTData.Value); return; }
				if (m_chunkRtBuf == null) m_chunkRtBuf = new List<Bar>[3];
				(m_chunkRtBuf[c.Stream] ?? (m_chunkRtBuf[c.Stream] = new List<Bar>())).Add(result.RTData.Value);
			}
		}

		// Under m_of.Lock (callback or calc thread): hand finished chunks to the engine in time order per stream (its queues are
		// time-ordered as delivered), then any RT ticks that waited for the RT chunk's history.
		private void releaseChunks()
		{
			foreach (_OrderFlow.TickChunk c in m_of.Chunks.ReleasableInOrder())
			{
				var buf = c.Payload as List<Bar>;
				c.Payload = null;
				if (buf != null) foreach (Bar b in buf) flowTick(c.Stream, b);
				if (c.Stream == 0 && buf != null) tickShareHistory(buf, c.ReqFrom);   // T-OF2: M-TICK gets the same released Trade ticks
				if (c.Rt)
				{
					m_of.HistoryDone[c.Stream] = true;
					List<Bar> rt = m_chunkRtBuf != null ? m_chunkRtBuf[c.Stream] : null;
					if (rt != null)
					{
						foreach (Bar b in rt) { flowTick(c.Stream, b); if (c.Stream == 0) tickShareRealtime(b); }
						m_chunkRtBuf[c.Stream] = null;
					}
				}
			}
		}

		// T-OF2 (under m_of.Lock, DataLoader or calc thread): forward the Trade ticks the F-OF engine just received to M-TICK. Same typed Bar
		// members as ticksOf (Time, Close, float TotalVolume). No-ops unless tryShareTradeTicks shared this pass's request.
		private void tickShareHistory(List<Bar> buf, DateTime reqFrom)
		{
			SharedTradeFeed sh = m_tickShare;
			if (!m_tickShared || sh == null) return;
			sh.History(ticksOf(buf), reqFrom);
		}

		private void tickShareRealtime(Bar b)
		{
			SharedTradeFeed sh = m_tickShare;
			if (!m_tickShared || sh == null) return;
			sh.Realtime(new TickPrint { t = b.Time, p = b.Close, s = (double)b.TotalVolume });
		}

		// Typed PowerLanguage Bar members (no reflection), confirmed by the API dump of the MC install:
		// struct Bar { DateTime Time; double Open/High/Low/Close; float UpVolume/DownVolume/UnchangedVolume/TotalVolume; ... }.
		private void flowTick(int stream, Bar b)
		{
			DateTime t = b.Time;
			double close = b.Close;
			if (stream == 0) m_flow.AddTrade(t, close, (double)b.TotalVolume);   // Bar.TotalVolume is float: explicit widening to double
			else m_flow.AddQuote(t, stream == 1, close);
		}

		private void updateOrderFlow()
		{
			if (m_flow == null) return;
			if (!m_of.Logged)
			{
				m_of.Logged = true;
				if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, $"VPF-5 order flow (APPROXIMATED aggressor side, Rev 2.5 chain) tickSource({FlowTickSource}) quotes({FlowCfg.QuotesExpected}) " +
					$"iog({Environment.IOGEnabled}) magnifier1Tick({IogMagnifierOneTick}) buildVolumeOn({FlowCfg.BuildVolumeOn}) maxQuoteAgeMs({FlowCfg.MaxQuoteAgeMs})");
			}
			ensureFlowLoader();

			m_of.AutoTradingSnap = Environment.IsAutoTradingMode;   // Recalc spec §4.3: read here for the callback fallback
			bool realTime = Environment.IsRealTimeCalc;
			_OrderFlow.Regime regime;
			if (FlowTickSource == EFlowTickSource.DataLoader) regime = _OrderFlow.Regime.TickStream;
			else if (FlowTickSource == EFlowTickSource.Iog && Environment.IOGEnabled)
				regime = realTime ? _OrderFlow.Regime.IogRealTime : (IogMagnifierOneTick ? _OrderFlow.Regime.IogMagnifierOneTick : _OrderFlow.Regime.IogHistoryNoMagnifier);
			else regime = _OrderFlow.Regime.BarsOnly;

			int bar = Bars.FullSymbolData.Current;
			if (m_of.Chunks != null)
			{
				pumpTickChunks();
				if (FlowCfg.TickChunkWaitMs > 0 && regime == _OrderFlow.Regime.TickStream && Bars.Status == EBarState.Close) tickChunkWait();
			}
			string srcLine = null, volDiagLine = null;   // built under m_of.Lock, logged after it (as the StopCalc flush)
			lock (m_of.Lock)
			{
				if (regime == _OrderFlow.Regime.IogRealTime || regime == _OrderFlow.Regime.IogMagnifierOneTick)
				{
					if (bar != m_of.IogBar) { m_of.IogBar = bar; m_of.IogLastVol = 0; }
					double vol = Bars.VolumeValue;
					if (bar != m_of.ClosedBar && vol > m_of.IogLastVol) m_flow.AddTrade(Bars.Time[0], Bars.CloseValue, vol - m_of.IogLastVol);
					m_of.IogLastVol = vol;
				}
				if (Bars.Status != EBarState.Close || bar == m_of.ClosedBar) return;
				m_of.ClosedBar = bar;
				DateTime et = flowPlanTime(Bars.Time[0]);
				// DataLoader history not delivered yet: the bar cannot be built from ticks (gap → BarUpDown or Unavailable).
				// Tick-chunk spec §5.3: chunked, the bar's day (every stream) must be loaded and released.
				if (regime == _OrderFlow.Regime.TickStream && (m_of.Chunks != null ? !m_of.Chunks.ReadyAt(et) : !m_of.HistoryDone[0])) regime = _OrderFlow.Regime.BarsOnly;
				m_of.LastClosedEt = et;
				DateTime gx = flowSessionKey(et);
				DateTime reset = FlowCfg.ResetMode == _OrderFlow.ResetMode.Rth ? (flowIsRthBar(et) ? gx : gx.AddTicks(1)) : gx;
				// Bar total = Bars.Ticks[0]: on intraday charts Bars.Volume is the UP volume only (MC wiki / PG Volume vs Ticks), so applyMc's
				// ask+bid vs total check failed on nearly every bar (volMismatch). Under Build Volume On = Tick Count all three are tick counts.
				double barTicks = Bars.Ticks[0], barUp = Bars.UpTicks[0], barDown = Bars.DownTicks[0];
				_OrderFlow.FootprintBar closedFp = m_flow.CloseBar(new _OrderFlow.BarInput
				{
					BarNumber = bar, CloseTime = Bars.Time[0], OpenTime = barOpenTime(), TimeBased = timeBasedResolution(), SessionKey = gx, ResetKey = reset, Regime = regime,
					High = Bars.High[0], Low = Bars.Low[0], Close = Bars.Close[0], Volume = barTicks, UpTicks = barUp, DownTicks = barDown
				});
				mcJournal(closedFp);
				// volMismatch diag (calc thread): the first 10 closed bars and the first 10 volMismatch bars of this pass
				if (closedFp != null && FlowCfg.McBidAsk != _OrderFlow.EMcBidAsk.Off)
				{
					if (m_of.VolDiag == null) m_of.VolDiag = new _OrderFlow.McVolDiag();
					if (m_of.VolDiag.Take(closedFp.McMiss))
						volDiagLine = _OrderFlow.McVolDiag.Line(bar, Bars.Time[0], Bars.Volume[0], barTicks, barUp, barDown,
							Bars.CurrentBar > 1 ? Bars.Ticks[1] : double.NaN, closedFp.McAsk, closedFp.McBid, closedFp.McMiss);
				}
				if (closedFp != null && m_of.Chunks != null && FlowCfg.TickChunkWaitMs > 0)
				{
					if (m_of.SrcTally == null) m_of.SrcTally = new _OrderFlow.SessionSourceTally();
					srcLine = m_of.SrcTally.Add(closedFp.SessionKey, closedFp.Source);   // the finished session's line, once
				}
			}
			if (volDiagLine != null) trace(ETraceLevel.Info, volDiagLine);   // calc thread, per-line append
			if (srcLine != null) engineSink(ETraceLevel.Info)?.Invoke(srcLine);
		}

		// Spec §7.3: the bar's open = the previous bar's close stamp; the first bar: close − Size x unit, else no bound.
		// Only exact time-based charts (timeBasedResolution) get the OpenTime cut; others get no bound.
		private DateTime barOpenTime()
		{
			if (!timeBasedResolution()) return DateTime.MinValue;
			if (Bars.CurrentBar > 1) return Bars.Time[1];
			Resolution r = Bars.Request.Resolution;
			TimeSpan unit;
			if (resolutionKind(r, out unit) != _OrderFlow.ResolutionKind.Exact) return DateTime.MinValue;
			TimeSpan len = _OrderFlow.ExactBarLength(unit, r.Size);
			DateTime close = Bars.Time[0];
			return len > TimeSpan.Zero && close - DateTime.MinValue > len ? close - len : DateTime.MinValue;
		}

		// P-RC-EResolution (Ettienne's EResolution dump, 2026-11-01). Typed switch, no Duration(): Duration() is non-zero only for
		// Second/Minute/Hour/Day/Week/Month/Quarter/Year, and Week..Year are calendar-aligned (7d/30d/91d/365d are nominal).
		private _OrderFlow.ResolutionKind resolutionKind(Resolution r, out TimeSpan unit)
		{
			unit = TimeSpan.Zero;
			if (r == null || r.ChartType != ChartType.Regular) return _OrderFlow.ResolutionKind.NonTime;
			switch (r.Type)
			{
				case EResolution.Second: unit = TimeSpan.FromSeconds(1); return _OrderFlow.ResolutionKind.Exact;
				case EResolution.Minute: unit = TimeSpan.FromMinutes(1); return _OrderFlow.ResolutionKind.Exact;
				case EResolution.Hour: unit = TimeSpan.FromHours(1); return _OrderFlow.ResolutionKind.Exact;
				case EResolution.Day: unit = TimeSpan.FromDays(1); return _OrderFlow.ResolutionKind.Exact;
				case EResolution.Week:
				case EResolution.Month:
				case EResolution.Quarter:
				case EResolution.Year: return _OrderFlow.ResolutionKind.Calendar;
				default: return _OrderFlow.ResolutionKind.NonTime;   // Tick, Volume, Points, Change, Renko, Kagi, PnF, ..., Custom*
			}
		}

		// Exact time-based (Regular Second/Minute/Hour/Day). Calendar resolutions (Week/Month/Quarter/Year) take the non-time
		// path (previous-close cut only), logged once per object at Info.
		private bool timeBasedResolution()
		{
			Resolution r = Bars.Request.Resolution;
			TimeSpan unit;
			_OrderFlow.ResolutionKind k = resolutionKind(r, out unit);
			if (k == _OrderFlow.ResolutionKind.Calendar && !m_of.CalendarResLogged)
			{
				m_of.CalendarResLogged = true;
				engineSink(ETraceLevel.Info)?.Invoke($"OF tick backlog calendar resolution type({r.Type}) size({r.Size}) -> no OpenTime cut (previous-close cut only)");
			}
			return k == _OrderFlow.ResolutionKind.Exact;
		}

		// Tick-chunk spec §5.4 (TickChunkWaitMs > 0): at the first bar of each planned Globex day, wait (bounded) for that day's
		// chunks. Calc thread, outside m_of.Lock. Probe P-RC7: callbacks are delivered (DataLoader thread) while the calc thread sleeps.
		private void tickChunkWait()
		{
			DateTime et = flowPlanTime(Bars.Time[0]);
			DateTime gx = flowSessionKey(et);
			if (gx == m_of.WaitKey) return;
			m_of.WaitKey = gx;
			bool ready;
			lock (m_of.Lock) ready = m_of.Chunks.ReadyAt(et);
			if (ready || gx < m_of.Chunks.FirstDay || gx > m_of.Chunks.LastDay) return;
			var sw = System.Diagnostics.Stopwatch.StartNew();
			while (!ready && sw.ElapsedMilliseconds < FlowCfg.TickChunkWaitMs)
			{
				System.Threading.Thread.Sleep(50);
				pumpTickChunks();
				lock (m_of.Lock) ready = m_of.Chunks.ReadyAt(et);
			}
			if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, $"OF tick chunk wait day({gx:yyyy-MM-dd}) ms({sw.ElapsedMilliseconds}) ready({ready})");
		}

		/// <summary>VPF-5: closed bars only. barsAgo 0 = the current bar once it has closed; an open bar returns Unavailable (Developing).</summary>
		private int flowAgo(int barsAgo)
		{
			if (m_flow == null || barsAgo < 0) return -1;
			int cur = Bars.FullSymbolData.Current;
			if (barsAgo == 0 && m_of.ClosedBar != cur) return -1;
			return m_of.ClosedBar == cur ? barsAgo : barsAgo - 1;
		}


		/// <summary>VPF-5: footprint of a closed bar (null when unavailable). Check Source / Quality / HasLadder.</summary>
		public _OrderFlow.FootprintBar Footprint(int barsAgo)
		{
			int a = flowAgo(barsAgo);
			if (a < 0) return null;
			lock (m_of.Lock) { _OrderFlow.FootprintBar fp = m_flow.Closed(a); return fp != null && fp.BarNumber == Bars.FullSymbolData.Current - barsAgo ? fp : null; }
		}

		/// <summary>VPF-5: approximated bar delta (Ask - Bid volume) with its source and quality.</summary>
		public _OrderFlow.FlowValue BarDelta(int barsAgo)
		{
			int a = flowAgo(barsAgo);
			if (a < 0) return _OrderFlow.FlowValue.Unavailable(barsAgo == 0);
			lock (m_of.Lock) return m_flow.BarDelta(a);
		}

		/// <summary>VPF-5: cumulative delta since the session open (or RTH open, FlowCfg.ResetMode); worst quality of its bars.</summary>
		public _OrderFlow.FlowValue CumDelta(int barsAgo)
		{
			int a = flowAgo(barsAgo);
			if (a < 0) return _OrderFlow.FlowValue.Unavailable(barsAgo == 0);
			lock (m_of.Lock) return m_flow.CumDelta(a);
		}

		/// <summary>VPF-5: diagonal imbalances (ratio floored at 3.0, minVol, TickRule: quality Low and extremes excluded).</summary>
		public IList<_OrderFlow.Imbalance> DiagonalImbalances(int barsAgo, double ratio = 3.0, double minVol = 10)
		{
			int a = flowAgo(barsAgo);
			if (a < 0) return new List<_OrderFlow.Imbalance>();
			lock (m_of.Lock) return m_flow.DiagonalImbalances(a, ratio, minVol);
		}

		/// <summary>VPF-5: stacked imbalances (>= 3 consecutive same-side prices).</summary>
		public _OrderFlow.StackedResult StackedImbalances(int barsAgo, double ratio = 3.0, double minVol = 10, int minStack = 3)
		{
			int a = flowAgo(barsAgo);
			if (a < 0) return new _OrderFlow.StackedResult();
			lock (m_of.Lock) return m_flow.StackedImbalances(a, ratio, minVol, minStack);
		}

		/// <summary>VPF-5: absorption (Quote quality or better only; Developing until the next bar closes). Value 1 / 0.</summary>
		public _OrderFlow.FlowValue Absorption(int barsAgo, _OrderFlow.Side side, int edgeTicks = 2, double volMult = 2.0, int holdTicks = 1)
		{
			int a = flowAgo(barsAgo);
			if (a < 0) return _OrderFlow.FlowValue.Unavailable(barsAgo == 0);
			lock (m_of.Lock) return m_flow.Absorption(a, side, edgeTicks, volMult, holdTicks);
		}

		// ---- end F-OF host ----

		// ---- A2-33 (catalogue §3.0, Gate 0 G0-d): level persistence vs matched controls ----

		/// <summary>A2-33 harness configuration; enabled=false (default) = not created. Set in a derived strategy (e.g. _Test1).</summary>
		protected LevelStudyConfig LevelStudyConfig { get; } = new LevelStudyConfig();
		private _LevelStudy m_levelStudy;
		private DateTime m_levelStudyDay = DateTime.MinValue;
		private int m_levelStudyLastBar = -1;
		private bool m_levelStudyQueryWarned;

		private void startLevelStudy()
		{
			m_levelStudy = null; m_levelStudyDay = DateTime.MinValue; m_levelStudyLastBar = -1; m_levelStudyQueryWarned = false;
			if (!LevelStudyConfig.enabled) return;
			var ls = new _LevelStudy { config = LevelStudyConfig, tickSize = tickSize(), journal = engineSink(ETraceLevel.Journal) };
			string err = ls.Configure();
			if (err != null) throw new ArgumentException(err);
			m_levelStudy = ls;
		}

		private void stepLevelStudy()
		{
			if (Bars.Status != EBarState.Close || Bars.CurrentBar == m_levelStudyLastBar) return;
			m_levelStudyLastBar = Bars.CurrentBar;
			DateTime day = tradingDayKey(Bars.Time[0]);
			if (day != m_levelStudyDay) { m_levelStudyDay = day; m_levelStudy.BeginSession(day); }
			m_levelStudy.Bar(Bars.Open[0], Bars.High[0], Bars.Low[0], Bars.Close[0], Bars.Volume[0]);
		}

		/// <summary>
		/// A2-33: register a prior-session level for today's session (call from the derived CalcBar on the first bar of the session,
		/// after base.CalcBar()). type = level type (POC, VAH, VAL, HVN, LVN, nPOC, ONH, ONL, IBH, IBL, ...), ageSessions 1..maxAge,
		/// quality for terciles (NaN = none), key = stable identity across sessions for the Kaplan-Meier level death (default type@price).
		/// The reference price is the close of the bar it is called on. No-op when the harness is off.
		/// </summary>
		protected bool levelStudyAdd(string type, double price, int ageSessions, double quality = double.NaN, string key = null)
		{
			if (m_levelStudy == null)
			{
				if (!m_levelStudyQueryWarned) { m_levelStudyQueryWarned = true; if (traceOn(ETraceLevel.Warning)) trace(ETraceLevel.Warning, "levelStudyAdd called but LevelStudyConfig.enabled is false"); }
				return false;
			}
			return m_levelStudy.AddLevel(type, price, ageSessions, quality, key);
		}

		private void finishLevelStudy()
		{
			if (m_levelStudy == null) return;
			List<LevelTypeResult> res = m_levelStudy.Finish();
			if (traceOn(ETraceLevel.Info))
			{
				trace(ETraceLevel.Info, $"A2-33 RESULT events({m_levelStudy.Events.Count}) types({res.Count}) window({LevelStudyConfig.from:yyyy-MM-dd}..{LevelStudyConfig.to:yyyy-MM-dd})");
				foreach (LevelTypeResult r in res) trace(ETraceLevel.Info, _LevelStudy.Summary(r));
			}
			if (!string.IsNullOrEmpty(LevelStudyConfig.csvPath))
			{
				try { using (var w = new StreamWriter(LevelStudyConfig.csvPath, false)) m_levelStudy.WriteCsv(w); }
				catch (Exception ex) { trace(ETraceLevel.Warning, $"A2-33 CSV write failed ({LevelStudyConfig.csvPath}): {ex.Message}"); }
			}
		}

		// ---- Phase 3 §0.2 / §0.6 / VP-5: closed-bar rings, roll-session window, FVG detector (all off by default) ----

		/// <summary>Phase 3 §0.2: ring capacity (0 = auto: the sum of the consumers' needs, capped at 40,000 bars).</summary>
		protected BarRingConfig BarRings { get; } = new BarRingConfig();
		/// <summary>Phase 3 VP-5: FVG detector configuration; enabled=false (default) = not created.</summary>
		protected FvgConfig Fvgs { get; } = new FvgConfig();
		private readonly Dictionary<int, int> m_ringNeed = new Dictionary<int, int>();
		private readonly Dictionary<int, List<string>> m_ringConsumers = new Dictionary<int, List<string>>();
		private readonly Dictionary<int, _BarRing> m_rings = new Dictionary<int, _BarRing>();
		private readonly Dictionary<int, int> m_ringLastBar = new Dictionary<int, int>();
		private bool m_ringsLogged;
		private _RollWindow m_rollWindow;
		private int m_rollWindowLastBar = -1;
		private _FvgDetector m_fvg;
		private int m_fvgLastBar = -1;
		private bool m_fvgQueryWarned;

		/// <summary>
		/// Phase 3 §0.2: ask the host to keep a closed-bar ring of at least `bars` bars on stream ds (call from StartCalc after
		/// base.StartCalc()). Rings are created only for streams some enabled helper asks for, and filled once per closed bar.
		/// </summary>
		protected void requireRing(int ds, int bars, string consumer)
		{
			requireDataStream("ring Data" + ds, ds);
			int cur; m_ringNeed.TryGetValue(ds, out cur);
			m_ringNeed[ds] = cur + Math.Max(1, bars);
			List<string> l;
			if (!m_ringConsumers.TryGetValue(ds, out l)) { l = new List<string>(); m_ringConsumers[ds] = l; }
			l.Add(consumer);
			m_rings.Remove(ds);   // (re)sized on the next step
			if (m_rollWindow == null) m_rollWindow = new _RollWindow();
		}

		/// <summary>Phase 3 §0.2: the closed-bar ring of stream ds, or null when no helper asked for it.</summary>
		protected _BarRing Ring(int ds)
		{
			_BarRing r;
			if (m_rings.TryGetValue(ds, out r)) return r;
			int need;
			if (!m_ringNeed.TryGetValue(ds, out need)) return null;
			int cap = BarRings.capacityBars > 0 ? BarRings.capacityBars : Math.Min(BarRingConfig.MaxAutoBars, need);
			r = new _BarRing(cap);
			m_rings[ds] = r;
			return r;
		}

		/// <summary>Review M2 (A2-39c): true when the trading day is a roll session or the session just before / after one.
		/// False when no Phase 3 helper is enabled (the roll window is tracked only alongside rings / FVGs).</summary>
		protected bool IsRollWindow(DateTime tradingDay) { return m_rollWindow != null && m_rollWindow.IsRollWindow(tradingDay); }

		/// <summary>Phase 3: the closed bar `ago` of stream ds as a ring record (ago 0 = this bar; call on a closed bar).</summary>
		protected RingBar ringBarOf(int ds, int ago = 0)
		{
			IInstrument b = BarsOfData(ds);
			DateTime t = b.Time[ago];
			return new RingBar { bar = b.FullSymbolData.Current - ago, time = t, tradingDay = tradingDayKey(t), o = b.Open[ago], h = b.High[ago], l = b.Low[ago], c = b.Close[ago],
				v = b.Volume[ago], up = b.UpTicks[ago], down = b.DownTicks[ago], rth = isRthBar(t), rollBar = ago == 0 && rollResetOn(ds),
				rollMixed = ago == 0 && rollResetOn(ds) && rollMixedOn(ds) };
		}

		/// <summary>T-SR1 SR-6: the closed bar `ago` of stream ds from the engine ring (0 = the latest), or NaNBar when the ring is
		/// missing or still shorter than ago. Never throws, unlike Bars.X[ago] past MaxBarsBack. Call requireRing in StartCalc first.</summary>
		protected RingBar ringAgo(int ds, int ago)
		{
			_BarRing r = Ring(ds);
			if (r != null && ago >= 0 && ago < r.Count) return r.AgoOrNaN(ago);
			if (traceOn(ETraceLevel.Info)) logSkip("lookback unreadable", "Data" + ds + " ring ago(" + ago + ") but " + (r == null ? "no ring was required (requireRing)" : "the ring holds " + r.Count + " closed bars"));   // skip log (warm-up)
			return _BarRing.NaNBar;
		}

		/// <summary>T-SR1 SR-1: true when the side lets this entry through (Both allows either; Long only buys; Short only sells).</summary>
		protected bool sideAllows(ETradeSide s, bool buy)
		{
			if (_EntryGates.SideAllows(s, buy)) return true;
			if (traceOn(ETraceLevel.Info)) logSkip("side not allowed (" + (buy ? "buy" : "sell") + ")", "Side(" + s + ") does not allow a " + (buy ? "buy" : "sell"));   // skip log
			return false;
		}

		/// <summary>
		/// T-SR1 SR-2: one resting entry, one instance per setup. Step(anchor, windowOpen) reads StrategyInfo.MarketPosition and
		/// TradesToday itself (the fill-bar re-entry fix: a rise in today's entry count is a fill even if the position opened and
		/// closed inside one bar). Set On when the host sends the resting order. A new trading day: clear Filled and SeenEntries
		/// (the same reset sandbox hosts do today).
		/// </summary>
		protected sealed class RestingEntry
		{
			readonly _CustomSignal m_host;
			readonly RestingEntryState m_st = new RestingEntryState();
			public RestingEntry(_CustomSignal host)
			{
				if (host == null) throw new ArgumentNullException("host");
				m_host = host;
			}
			public int PrevPosition { get { return m_st.PrevPosition; } set { m_st.PrevPosition = value; } }
			public int SeenEntries { get { return m_st.SeenEntries; } set { m_st.SeenEntries = value; } }
			public bool Filled { get { return m_st.Filled; } set { m_st.Filled = value; } }
			public int FillAnchor { get { return m_st.FillAnchor; } set { m_st.FillAnchor = value; } }
			public bool On { get { return m_st.On; } set { m_st.On = value; } }

			/// <summary>One step. windowOpen is typically !gxPastFlatCutoff(...).</summary>
			public ERestStep Step(int anchor, bool windowOpen)
			{
				int pos = 0, entries = 0;
				try { pos = m_host.StrategyInfo.MarketPosition; } catch (Exception) { }
				try { entries = m_host.TradesToday; } catch (Exception) { }
				return m_st.Step(pos, entries, anchor, windowOpen);
			}
		}

		// T-SR1 SR-3: entryGateNeeds / entryGateAllows. The gate is passed in (it is a per-strategy Input, not a base Input).
		// Own RTH (DevelopingSource / OwnProfileWindow) lives on the futures base, so force/restore is a virtual hook.
		private bool m_gateOwnForced, m_gateDailyForced, m_gateDvpForced;
		private DateTime m_gateWarnDay = DateTime.MinValue, m_gateLogDay = DateTime.MinValue;
		private int m_gateLogState;

		/// <summary>True when Own RTH profiles are already on. The futures base reports DevelopingSource == Own and OwnProfileWindow == Rth.
		/// A direct _CustomSignal host has no Own profile engine and returns false.</summary>
		protected virtual bool entryGateHasOwnRth() { return false; }
		/// <summary>Turn Own RTH profiles on, remembering the previous setting. No-op on a direct _CustomSignal host.</summary>
		protected virtual void entryGateForceOwnRth() { }
		/// <summary>Restore the Own RTH setting entryGateForceOwnRth saved. No-op on a direct _CustomSignal host.</summary>
		protected virtual void entryGateRestoreOwnRth() { }

		/// <summary>T-SR1 SR-3: turn on Own RTH / daily / DVP before base.StartCalc when the gate reads them (Off changes nothing).
		/// Call at the top of StartCalc. Switching the gate back to Off restores what this method forced.</summary>
		protected void entryGateNeeds(EEntryGate g, bool compressionUsesDaily)
		{
			if (m_gateOwnForced) { entryGateRestoreOwnRth(); m_gateOwnForced = false; }
			if (m_gateDailyForced) { NeedsDaily = false; m_gateDailyForced = false; }
			if (m_gateDvpForced) { DvpConfig.enabled = false; m_gateDvpForced = false; }
			m_gateWarnDay = m_gateLogDay = DateTime.MinValue; m_gateLogState = 0;
			bool own, daily, dvp;
			_EntryGates.GateNeeds(g, compressionUsesDaily, out own, out daily, out dvp);
			if (own && !entryGateHasOwnRth()) { entryGateForceOwnRth(); m_gateOwnForced = true; }
			if (daily && !NeedsDaily) { NeedsDaily = true; m_gateDailyForced = true; }
			if (dvp && !DvpConfig.enabled) { DvpConfig.enabled = true; m_gateDvpForced = true; }
			if (g != EEntryGate.Off && traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, "gate " + g + " needs ownRth(" + own + ") daily(" + daily + ") dvp(" + dvp + ") forced(" + m_gateOwnForced + "," + m_gateDailyForced + "," + m_gateDvpForced + ")");
		}

		/// <summary>
		/// T-SR1 SR-3: true when the gate lets this entry through. Gathers prior RTH POC, ATR(14), daily SMA200, prior close, session
		/// high / low and DVP families (entryGateLevels, overridable; the futures base fills them from Session and PriorRthProfile).
		/// Journals allowed / blocked when the decision changes within a trading day, and not-ready as a Warning once per day.
		/// Off always allows and does not journal. Does not apply the flat-by entry cutoff (hosts still call that themselves).
		/// </summary>
		protected bool entryGateAllows(EEntryGate g, bool buy)
		{
			if (g == EEntryGate.Off) return true;
			double poc = double.NaN, sma = double.NaN, prev = double.NaN, atr = double.NaN, hi = double.NaN, lo = double.NaN;
			int fam = 0;
			string notReady;
			try
			{
				entryGateLevels(out hi, out lo, out prev, out poc);
				atr = averageTrueRange(Bars, 14);
				if (_EntryGates.GateReadsDaily(g) && NeedsDaily)
				{
					_DailyContext d = DailyContext;
					if (d != null) sma = d.Sma200;
				}
				int ranges;
				if (g == EEntryGate.ThreeFamily && DvpConfig.enabled) dvpFamiliesAt(1, Bars.Close[0], 0.3, out fam, out ranges);
				notReady = _EntryGates.GateNotReady(g, poc, sma, prev, atr, DvpConfig.enabled);
			}
			catch (Exception ex) { notReady = ex.GetType().Name; }
			if (notReady != null) { entryGateWarn(g, notReady); logGateSkip(g, buy, notReady, poc, hi, lo, atr, sma, prev, fam); return false; }
			bool ok = _EntryGates.GateAllows(g, buy, Bars.Close[0], poc, hi, lo, atr, sma, prev, fam);
			entryGateLog(g, ok, buy);
			if (!ok) logGateSkip(g, buy, null, poc, hi, lo, atr, sma, prev, fam);
			return ok;
		}

		/// <summary>Session high, low, prior close and prior RTH POC for entryGateAllows. Default: this bar's high / low, unknown priors.
		/// The futures base fills them from Session and PriorRthProfile, the same sources sandbox hostGate uses today.</summary>
		protected virtual void entryGateLevels(out double sessionHigh, out double sessionLow, out double priorClose, out double priorPoc)
		{
			sessionHigh = Bars.High[0]; sessionLow = Bars.Low[0]; priorClose = double.NaN; priorPoc = double.NaN;
		}

		void entryGateLog(EEntryGate g, bool ok, bool buy)
		{
			int st = (ok ? 1 : 2) + (buy ? 0 : 2);
			DateTime day = entryGateJournalDay();
			if (day == m_gateLogDay && st == m_gateLogState) return;
			m_gateLogDay = day; m_gateLogState = st;
			if (journalOn()) trace(ETraceLevel.Journal, "gate " + g + (ok ? " allowed " : " blocked ") + (buy ? "buy" : "sell"));
		}

		void entryGateWarn(EEntryGate g, string why)
		{
			DateTime day = entryGateJournalDay();
			if (day == m_gateWarnDay) return;
			m_gateWarnDay = day;
			if (traceOn(ETraceLevel.Warning)) trace(ETraceLevel.Warning, "gate " + g + " not ready (" + why + "): blocked");
		}

		DateTime entryGateJournalDay()
		{
			try { return tradingDayKey(Bars.Time[0]); }
			catch (Exception) { return DateTime.MinValue; }
		}

		private void startVpHelpers()
		{
			m_ringNeed.Clear(); m_ringConsumers.Clear(); m_rings.Clear(); m_ringLastBar.Clear(); m_ringsLogged = false;
			m_rollWindow = null; m_rollWindowLastBar = -1;
			m_fvg = null; m_fvgLastBar = -1; m_fvgQueryWarned = false;
			if (!Fvgs.enabled) return;
			string err = Fvgs.Validate();
			if (err != null) throw new ArgumentException(err);
			requireDataStream("Fvgs.dataStream", Fvgs.dataStream);
			m_rollWindow = new _RollWindow();
			m_fvg = new _FvgDetector(Fvgs, tickSize(), BarsOfData(Fvgs.dataStream).Info.Resolution.Duration()) { journal = engineSink(ETraceLevel.Journal) };
		}

		private void stepVpHelpers()
		{
			if (m_rollWindow == null && RollDetection != ERollDetection.Off) m_rollWindow = new _RollWindow();   // S4 + review M2: roll session +-1 on any base
			if (m_rollWindow == null) return;
			if (Bars.Status == EBarState.Close && Bars.CurrentBar != m_rollWindowLastBar)
			{
				m_rollWindowLastBar = Bars.CurrentBar;
				m_rollWindow.Observe(tradingDayKey(Bars.Time[0]), rollOn(1));
			}
			if (!m_ringsLogged && m_ringNeed.Count > 0)
			{
				m_ringsLogged = true;
				Action<string> j = engineSink(ETraceLevel.Journal);
				if (j != null) foreach (var kv in m_ringNeed) j($"RING Data{kv.Key} capacity({Ring(kv.Key).Capacity}) consumers({string.Join(",", m_ringConsumers[kv.Key])})");
			}
			foreach (int ds in m_ringNeed.Keys)
			{
				IInstrument b = BarsOfData(ds);
				int last;
				if (b.Status != EBarState.Close || (m_ringLastBar.TryGetValue(ds, out last) && last == b.CurrentBar)) continue;
				m_ringLastBar[ds] = b.CurrentBar;
				Ring(ds).Add(ringBarOf(ds));
			}
			if (m_fvg != null)
			{
				IInstrument fb = BarsOfData(Fvgs.dataStream);
				if (fb.Status == EBarState.Close && fb.CurrentBar != m_fvgLastBar)
				{
					m_fvgLastBar = fb.CurrentBar;
					m_fvg.Add(ringBarOf(Fvgs.dataStream));
				}
			}
		}

		/// <summary>Phase 3 VP-5: the FVG detector, or null when Fvgs.enabled is false (one Warning).</summary>
		internal _FvgDetector FvgDetector
		{
			get
			{
				if (m_fvg == null && !m_fvgQueryWarned) { m_fvgQueryWarned = true; if (traceOn(ETraceLevel.Warning)) trace(ETraceLevel.Warning, "FvgDetector queried but Fvgs.enabled is false (detector not created)"); }
				return m_fvg;
			}
		}

		/// <summary>Phase 3 VP-5 / §0.6: a gap as a LevelRef, stamped with the roll-session window flag (review M2).</summary>
		protected LevelRef fvgLevel(Fvg f, bool startEdge)
		{
			if (m_fvg == null || f == null) return null;
			LevelRef r = m_fvg.ToLevel(f, startEdge, Fvgs.dataStream);
			r.isRollWindow = IsRollWindow(f.createdDay);
			return r;
		}

		// ---- M-PORT (specs/m-port-spec.md §3): publish pm.* keys into MyPortfolioData for _PortfolioRiskManager ----

		/// <summary>M-PORT: publish portfolio keys. True only in Portfolio Trader (no [Input]); chart runs publish nothing.</summary>
		protected virtual bool PortfolioPublish { get { return Environment.ApplicationCode == EApplicationCode.Portfolio; } }
		/// <summary>M-PORT: catalogue family (PS, VW, PF ...); empty = unknown.</summary>
		protected virtual string PortfolioFamily { get { return ""; } }
		/// <summary>M-PORT: regime tag published at session close (0 = unknown). Default: G-R Label + 1 (1..K) only when
		/// RegimeConfig.enabled &amp;&amp; publish and the state is valid, else 0 (unchanged behaviour for every strategy by default).</summary>
		protected virtual int PortfolioRegime
		{
			get
			{
				if (m_regime == null || !RegimeConfig.publish) return 0;
				RegimeState s = m_regime.State;
				return s.Valid && s.Label >= 0 ? s.Label + 1 : 0;
			}
		}
		/// <summary>M-PORT: rank/priority for the MM (NaN = PT table order).</summary>
		protected virtual double PortfolioScore { get { return double.NaN; } }
		/// <summary>M-PORT: the strategy's own kill rule fired (pm.state = Halted; the MM flattens and pauses it).</summary>
		protected virtual bool PortfolioHalted { get { return false; } }
		/// <summary>M-PORT cluster seed. M6f: the Data1 profile cluster when it has one (6E is FX_EUR). Otherwise the root groups (YM stays EQIDX; a stock stays its root). Not an [Input].</summary>
		protected virtual string PortfolioCluster
		{
			get
			{
				InstrumentProfile p = InstrumentProfileOf(1);
				return PortfolioClusters.Seed(p == null ? null : p.cluster, _MtfMath.SymbolRoot(Bars.Info.Name));
			}
		}

		private bool m_portOn;
		private readonly HashSet<string> m_lotWarned = new HashSet<string>();   // rev 2.7: roundLots conflict Warnings already traced
		private _PortReturns m_portRet, m_portURet;
		private DateTime m_portDay = DateTime.MinValue;
		private double m_portDayStartPnl = double.NaN, m_portLastPnl = double.NaN, m_portDayClose = double.NaN, m_portPrevDayClose = double.NaN;
		private bool m_portRollToday;
		private double m_portRDollar = double.NaN, m_portStop = double.NaN, m_portMult = double.NaN;
		private int m_portArmBar = -1;
		// GX-2. Untouched until a strategy calls exitPlan or gxPublishPlan, so a study that never does is unchanged.
		private bool m_gxUsed;
		private bool m_gxStarted;
		private bool m_gxOrders;
		private bool m_gxArmed;
		private bool m_gxPlanLive;
		private bool m_gxLong;
		private bool m_journalGx;
		private int m_gxQty;
		private string m_gxEntryOrder = "";
		private string m_gxPrefix = "GX";
		private double m_gxPlanEntry = double.NaN;
		private double m_gxPlanStop = double.NaN;
		private string m_gxPlanSource = "";
		private string m_gxExitReason = "";
		private bool m_gxPlacesT1;
		private bool m_gxWroteR;
		private bool m_gxT1Sent;
		private bool m_gxFullSpent;
		private bool m_gxCloseLogged;
		private bool m_gxHaveArmNet;
		private bool m_gxFillStopLogged;
		private bool m_gxZoneWarned;
		private bool m_gxFlatWarned;
		private bool m_gxFlatByCaptured;
		private bool m_gxFlatResolved;
		private bool m_gxFlatCalLogged;
		private ExitSession.FlatByResolvedLog m_gxFlatLog;
		private Dictionary<DateTime, ExitSession.FlatDay> m_gxFlatDays;
		private int m_gxFlatHhmm;
		private int m_gxFlatByRequest = -1;
		private double m_gxStopDist;
		private double m_gxFillStopDl;
		private double m_gxArmNet;
		private int m_gxArmTrades;
		private bool m_gxHaveArmTrades;
		private bool m_gxUnarmedLogged;
		private bool m_gxEmergencyFlat;
		private readonly ExitOpenGate m_gxGate = new ExitOpenGate();
		private ExitConfig m_gxCfg = new ExitConfig { Embedded = true, InitialStop = EInitialStop.EntryProvided };
		private ExitSession m_gx;
		private ExitPosition m_gxPos;
		private ExitMarket m_gxMkt;
		protected IOrderPriced m_gxLS, m_gxSS, m_gxLT1, m_gxST1, m_gxLT, m_gxST, m_gxLF, m_gxSF;
		protected IOrderMarket m_gxLX, m_gxSX;

		private void startPortfolio()
		{
			m_portOn = false; m_portOnLogPending = false;
			try { m_portOn = PortfolioPublish; } catch (Exception) { m_portOn = false; }
			m_portRet = new _PortReturns(); m_portURet = new _PortReturns();
			m_portDay = DateTime.MinValue; m_portDayStartPnl = m_portLastPnl = m_portDayClose = m_portPrevDayClose = double.NaN; m_portRollToday = false;
			m_portRDollar = m_portStop = m_portMult = double.NaN; m_portArmBar = -1;
			if (!m_portOn) return;
			MyPortfolioData[_PortKeys.Ver] = _PortKeys.Version;
			MyPortfolioData[_PortKeys.Id] = Name + "@" + Bars.Info.Name;
			MyPortfolioData[_PortKeys.Family] = PortfolioFamily ?? "";
			MyPortfolioData[_PortKeys.Cluster] = PortfolioCluster ?? "";
			MyPortfolioData[_PortKeys.Ret] = m_portRet;
			MyPortfolioData[_PortKeys.URet] = m_portURet;
			MyPortfolioData[_PortKeys.RiskNew] = 0.0;
			_PortArm.Init((k, v) => MyPortfolioData[k] = v);   // rev 2: pm.R$w = NaN until armed
			MyPortfolioData[_PortKeys.Add] = 0; MyPortfolioData[_PortKeys.AddStop] = double.NaN; MyPortfolioData[_PortKeys.AddEntry] = double.NaN;   // add legs (rev 2.10)
			MyPortfolioData[_PortKeys.Bpv] = Bars.Info.BigPointValue;
			MyPortfolioData[_PortKeys.AvgPx] = double.NaN; MyPortfolioData[_PortKeys.Px] = double.NaN; MyPortfolioData[_PortKeys.ArmStamp] = DateTime.MinValue;
			m_portAddWarned = false; m_portAddPos = 0; m_portAddPend = false;
			MyPortfolioData[_PortKeys.State] = (int)EPortState.Flat;
			m_portOnLogPending = true;   // PR-M4: "PORT publish on" is written on the first CalcBar (calc thread: bar date + zone known)
		}

		/// <summary>PR-M4: the "PORT publish on" Info line, deferred from StartCalc to the first CalcBar. At StartCalc no bar has been
		/// calculated, so the line was stamped 0001-01-01 with zone '?' (the off-calc-thread trace path).</summary>
		private bool m_portOnLogPending;
		private void portOnLine()
		{
			m_portOnLogPending = false;
			if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, $"PORT publish on: id({Name}@{Bars.Info.Name}) family({PortfolioFamily}) cluster({PortfolioCluster})");
		}

		/// <summary>
		/// M-PORT: declare the pending entry of this bar (call next to the entry Send; sizeForRisk calls it for Data1 automatically).
		/// side +1/-1, qtyCode = contracts the code would trade (sized on the structural stop). No-op outside Portfolio Trader.
		/// widenedStop (rev 2, optional) = the stop the order carries after a cost floor; publishes pm.R$w (NaN when not given,
		/// not finite or closer than stop). pm.R$ stays the structural $/contract. rev 2.7 (PR-E): a valid widenedStop is also the
		/// active stop (pm.riskOpen right after the fill); otherwise the structural stop is.
		/// unitCost (rev 2.9, M-PORT §5.3b, optional) = capital one contract or share commits for the book allocation under sizing
		/// MinOfProposed: the maintenance margin per contract for a future (#159, Ettienne 2026-12-07 item 7), the entry price per share for a stock. Published as pm.unitCost
		/// (NaN when not given, not finite or &lt;= 0; the MM then denies "no unitCost" under MinOfProposed only).
		/// allocPct (rev 2.9, §5.3b item 1, optional) = the strategy's AllocationPct as a fraction (0, 1] (0.5 = 50%), published as pm.allocPct. When not
		/// given, the overview §7.8.1 default for Data1's class is published: 0.5 for a future, 0.3 for a stock or ETF, NaN otherwise.
		/// </summary>
		protected void portfolioArm(int side, double entry, double stop, int qtyCode, double widenedStop = double.NaN, double unitCost = double.NaN, double allocPct = double.NaN)
		{
			if (!m_portOn) return;
			warnWidenedCloser(entry, stop, widenedStop);
			double bpv = Bars.Info.BigPointValue;
			double rd = Math.Abs(entry - stop) * bpv;
			if (!(rd > 0) || double.IsNaN(rd) || double.IsInfinity(rd)) return;
			m_portRDollar = rd; m_portStop = _PortArm.ActiveStop(entry, stop, widenedStop, bpv); m_portArmBar = Bars.CurrentBar;
			_PortArm.Write((k, v) => MyPortfolioData[k] = v, rd, _PortArm.RDollarW(entry, stop, widenedStop, bpv), qtyCode, unitCost, double.IsNaN(allocPct) ? portDefaultAllocPct() : allocPct);
			MyPortfolioData[_PortKeys.Side] = side > 0 ? 1 : -1;
			MyPortfolioData[_PortKeys.ArmStamp] = Bars.Time[0];
			if (StrategyInfo.MarketPosition == 0) MyPortfolioData[_PortKeys.State] = (int)EPortState.Armed;
			else if ((side > 0 ? 1 : -1) == Math.Sign(StrategyInfo.MarketPosition) && !m_portAddWarned)
			{   // add legs rev 2.10: a same-direction arm in a position is not an add (the MM refuses it as today)
				m_portAddWarned = true;
				if (traceOn(ETraceLevel.Journal)) trace(ETraceLevel.Journal, $"PORT Warning: {Name}@{Bars.Info.Name} same-direction arm without portfolioArmAdd - treated as not an add");
			}
		}

		/// <summary>§3a publisher side: on an add fill (position grew in the same sign after portfolioArmAdd) pm.openR's unit becomes
		/// R1 / |posNew|, R1 = max(0, side x (close - addStop)) x BPV x |posNew|. Skipped (unit kept) when R1 is not positive.</summary>
		private void portAddFillStep(IPortfolioData pd, int pos, double bpv)
		{
			int prev = m_portAddPos;
			m_portAddPos = pos;
			if (!m_portAddPend || prev == 0 || pos == 0 || Math.Sign(prev) != Math.Sign(pos) || Math.Abs(pos) <= Math.Abs(prev)) return;
			m_portAddPend = false;
			double r1 = _PortAdd.RebasedR(pos, Bars.Close[0], m_portAddStopEffPend, bpv);   // widened add stop when one was passed
			if (!(r1 > 0) || double.IsInfinity(r1)) return;
			m_portRDollar = r1 / Math.Abs((double)pos);
			pd[_PortKeys.RDollar] = m_portRDollar;
		}

		private bool m_portAddWarned;
		private int m_portAddPos;                 // publisher position at the previous portfolioBar
		private bool m_portAddPend;               // an add was armed (portfolioArmAdd) since the previous portfolioBar
		private double m_portAddStopPend = double.NaN;
		private double m_portAddStopEffPend = double.NaN;   // the add stop used for the re-base: widenedAddStop when valid, else addStop

		/// <summary>
		/// M-PORT add legs (specs/m-port-add-legs-spec.md rev 2.10): declare a pending same-direction add of the open position
		/// (call next to the add entry Send, and re-arm it every bar while the add order rests). side +1/-1, entry = the resting add
		/// entry price (a buy-stop / sell-stop; for a market add, the last close), addStop = the whole-position stop after the add fills,
		/// qtyAdd = the proposed add contracts, addIndex = the add ordinal (1 = first add). widenedAddStop (optional) = the add stop after a
		/// cost floor, published as the add leg's pm.R$w. unitCost / allocPct as for portfolioArm; when omitted the current values are kept.
		/// Publishes pm.side, pm.add, pm.addStop, pm.addEntry, pm.armStamp and the add leg's pm.R$ / pm.R$w / pm.qtyCode / pm.riskNew.
		/// Does NOT touch the open position's pm.R$ unit (m_portRDollar) or its active stop (m_portStop). No-op outside Portfolio Trader.
		/// </summary>
		protected void portfolioArmAdd(int side, double entry, double addStop, int qtyAdd, int addIndex, double widenedAddStop = double.NaN, double unitCost = double.NaN, double allocPct = double.NaN)
		{
			if (!m_portOn) return;
			double bpv = Bars.Info.BigPointValue;
			double rd = Math.Abs(entry - addStop) * bpv;
			if (addIndex < 1) return;
			warnWidenedCloser(entry, addStop, widenedAddStop);
			IPortfolioData pd = MyPortfolioData;
			double uc = _PortArm.UnitCostOrNaN(unitCost);
			if (double.IsNaN(uc)) { object cur = pd.ContainsKey(_PortKeys.UnitCost) ? pd[_PortKeys.UnitCost] : null; uc = cur is double ? (double)cur : m_sizerArmUnit; }
			double ap = _PortArm.AllocPctOrNaN(allocPct);
			if (double.IsNaN(ap))
			{
				object cur = pd.ContainsKey(_PortKeys.AllocPct) ? pd[_PortKeys.AllocPct] : null;
				if (cur is double && !double.IsNaN((double)cur)) ap = (double)cur;
				else if (m_sizerOn && !double.IsNaN(m_sizerAllocPct)) ap = m_sizerAllocPct;   // #159 sizer active: keep its AllocationPct
				else ap = portDefaultAllocPct();
			}
			_PortArm.Write((k, v) => pd[k] = v, rd, _PortArm.RDollarW(entry, addStop, widenedAddStop, bpv), qtyAdd, uc, ap);
			pd[_PortKeys.Side] = side > 0 ? 1 : -1;
			pd[_PortKeys.Add] = addIndex;
			pd[_PortKeys.AddStop] = addStop;   // the structural whole-position stop; a widened stop travels as the add leg's pm.R$w
			pd[_PortKeys.AddEntry] = entry;
			pd[_PortKeys.ArmStamp] = Bars.Time[0];
			m_portArmBar = Bars.CurrentBar;
			m_portAddPend = true; m_portAddStopPend = addStop;
			m_portAddStopEffPend = _PortArm.ActiveStop(entry, addStop, widenedAddStop, bpv);
		}

		/// <summary>M-PORT rev 2.9: the default AllocationPct for Data1 (typed Bars.Info.Category; a failing read gives NaN, never throws).</summary>
		private double portDefaultAllocPct()
		{
			ESymbolCategory cat;
			try { cat = Bars.Info.Category; } catch (Exception) { return double.NaN; }
			return _PortArm.DefaultAllocPct(isFuturesCategory(cat), cat == ESymbolCategory.Stock);
		}

		/// <summary>M-PORT: the active protective stop of the open position (for pm.riskOpen). Defaults to the armed active stop (the widened stop when portfolioArm got a valid one, else the structural stop; rev 2.7); call it to trail or move to breakeven.</summary>
		protected void portfolioStop(double stop)
		{
			if (!m_portOn || double.IsNaN(stop)) return;
			double old = m_portStop;
			if (old == stop) return;
			m_portStop = stop;
			int pos = StrategyInfo.MarketPosition;
			double bpv = 0;
			double px = 0;
			double mark = 0;
			try { bpv = Bars.Info.BigPointValue; px = StrategyInfo.AvgEntryPrice; mark = Bars.Close[0]; } catch (Exception) { }
			double risk = _PortArm.RiskOpen(pos, px, mark, stop, bpv);
			if (traceOn(ETraceLevel.Journal)) trace(ETraceLevel.Journal, "EXIT Journal: GX STOP-MOVE " + m_gxPrefix + " " + old.ToString("0.########", CultureInfo.InvariantCulture) + " -> " + stop.ToString("0.########", CultureInfo.InvariantCulture) + " pm.riskOpen $" + risk.ToString("0.00", CultureInfo.InvariantCulture));
		}

		private void portfolioBar()
		{
			IPortfolioData pd = MyPortfolioData;
			int pos = StrategyInfo.MarketPosition;
			double open = 0; try { open = CurrentPosition.OpenProfit; } catch (Exception) { }
			double pnl = this.NetProfit + open;
			double bpv = Bars.Info.BigPointValue;
			DateTime day = tradingDayKey(Bars.Time[0]);

			// session close = first bar of a new trading day: daily returns of strategy equity and of the underlying
			if (day != m_portDay)
			{
				if (m_portDay != DateTime.MinValue)
				{
					double eq0 = this.InitialCapital + m_portDayStartPnl;
					if (eq0 > 0 && !double.IsNaN(m_portLastPnl)) { m_portRet = m_portRet.Append(m_portDay, (m_portLastPnl - m_portDayStartPnl) / eq0); pd[_PortKeys.Ret] = m_portRet; }
					if (m_portPrevDayClose > 0 && m_portDayClose > 0 && !m_portRollToday) { m_portURet = m_portURet.Append(m_portDay, Math.Log(m_portDayClose / m_portPrevDayClose)); pd[_PortKeys.URet] = m_portURet; }
					m_portPrevDayClose = m_portDayClose;
					pd[_PortKeys.Vol] = m_daily != null ? m_daily.Atr20d * bpv : double.NaN;
					pd[_PortKeys.Regime] = PortfolioRegime;
					if (m_regime != null && RegimeConfig.publish) { RegimeState rs = m_regime.State; pd[_PortKeys.RegimeP] = rs.Valid ? rs.Probs : new double[0]; }   // optional key, a fresh array each close (copy-on-write)
				}
				m_portDay = day; m_portDayStartPnl = double.IsNaN(m_portLastPnl) ? pnl : m_portLastPnl; m_portRollToday = false;
			}
			if (Bars.Status == EBarState.Close) { m_portDayClose = Bars.Close[0]; if (rollOn(1)) m_portRollToday = true; }
			m_portLastPnl = pnl;
			if (m_event != null && EventConfig.publish) publishEvent(pd);   // M-EVENT optional keys (EV-7.1)

			EPortState st = PortfolioHalted ? EPortState.Halted : pos > 0 ? EPortState.Long : pos < 0 ? EPortState.Short : EPortState.Flat;
			portAddFillStep(pd, pos, bpv);   // §3a: re-base the 1R unit before pm.openR is computed on the fill bar
			double riskOpen = 0, openR = double.NaN;
			if (pos != 0 && !double.IsNaN(m_portStop) && bpv > 0)
				riskOpen = _PortArm.RiskOpen(pos, StrategyInfo.AvgEntryPrice, Bars.Close[0], m_portStop, bpv);
			if (pos != 0 && m_portRDollar > 0) openR = open / (m_portRDollar * Math.Abs(pos));
			pd[_PortKeys.Eq] = this.InitialCapital + pnl;
			pd[_PortKeys.Pnl] = pnl;
			pd[_PortKeys.Pos] = pos;
			pd[_PortKeys.State] = (int)st;
			pd[_PortKeys.RiskOpen] = riskOpen;
			pd[_PortKeys.OpenR] = openR;
			pd[_PortKeys.Score] = PortfolioScore;
			pd[_PortKeys.Stamp] = Bars.Time[0];
			pd[_PortKeys.Day] = day;
			if (m_portArmBar != Bars.CurrentBar) { pd[_PortKeys.RiskNew] = 0.0; pd[_PortKeys.Side] = 0; pd[_PortKeys.Add] = 0; pd[_PortKeys.AddEntry] = double.NaN; m_portAddPend = false; }   // re-armed below by the strategy this bar
			pd[_PortKeys.AvgPx] = pos != 0 ? StrategyInfo.AvgEntryPrice : double.NaN;
			pd[_PortKeys.Px] = Bars.Close[0];
			pd[_PortKeys.Bpv] = bpv;
			if (pos == 0 && m_portArmBar != Bars.CurrentBar) m_portStop = double.NaN;
			if (m_gxPlanLive && pos == 0 && m_portArmBar != Bars.CurrentBar) gxClearPlan();

			// book multiplier from the MM: journal only (sizing is applied by the MM through EntryContracts)
			object m = CommonPortfolioData.ContainsKey(_PortKeys.Mult) ? CommonPortfolioData[_PortKeys.Mult] : null;
			if (m is double && (double)m != m_portMult)
			{
				m_portMult = (double)m;
				if (traceOn(ETraceLevel.Journal)) trace(ETraceLevel.Journal, $"PORT book multiplier {m_portMult:0.00} at {Bars.Time[0]:yyyy-MM-dd HH:mm:ss}");
			}
		}

		// ---- M-MTF (§3): higher timeframes from extra chart series. Default for every HTF rule: closed bars only (VPB-8). ----

		/// <summary>M-MTF: HTF streams this strategy reads (e.g. { 2 } for Data2 = ES 60-min). Empty (default) = no checks.
		/// StartCalc fails loudly if a stream is missing or carries another instrument root (§3 rule 6).</summary>
		protected int[] HtfStreams { get; set; } = new int[0];
		private DateTime[] m_htfMappedSession;
		private bool m_htfFormingWarned;

		/// <summary>M-MTF rule 1 (Probe P2 closed rule, _MtfMath header): bar 0 of an HTF stream is closed iff its Status is Close, or its
		/// Status is None and its Time is not after the Data1 time; Open/Inside is forming. Typed EBarState compares only. Requires
		/// Realtime-History Matching on (not readable from code).</summary>
		private bool htfBarZeroClosed(IInstrument b)
		{
			EBarState st = b.Status;
			return _MtfMath.BarZeroClosed(st == EBarState.Close, st == EBarState.None, b.Time[0], Bars.Time[0]);
		}

		/// <summary>M-MTF rule 1: the bar of stream ds that is the ago-th CLOSED bar (bar 0 when it is closed under the P2 rule, else bar 1),
		/// as a bars-ago index. Monotonic over calls except the live IOG-off k=1 call at a shared end time (d1 Close, d2 Inside), which
		/// may map one bar back for that call (conservative).</summary>
		protected int HtfClosedIndex(int ds, int ago = 0) { return _MtfMath.ClosedIndex(htfBarZeroClosed(BarsOfData(ds)), ago); }
		/// <summary>M-MTF: close of the ago-th closed bar of stream ds.</summary>
		protected double HtfClosed(int ds, int ago = 0) { return BarsOfData(ds).Close[HtfClosedIndex(ds, ago)]; }
		/// <summary>M-MTF: the ago-th closed bar of stream ds (time, OHLCV).</summary>
		protected void HtfClosedBar(int ds, int ago, out DateTime time, out double open, out double high, out double low, out double close, out double volume)
		{
			IInstrument b = BarsOfData(ds); int i = _MtfMath.ClosedIndex(htfBarZeroClosed(b), ago);
			time = b.Time[i]; open = b.Open[i]; high = b.High[i]; low = b.Low[i]; close = b.Close[i]; volume = b.Volume[i];
		}

		/// <summary>M-MTF: explicit access to the FORMING bar 0 of stream ds (values change intrabar). Journaled once per run.</summary>
		protected double HtfForming(int ds)
		{
			if (!m_htfFormingWarned) { m_htfFormingWarned = true; if (traceOn(ETraceLevel.Journal)) trace(ETraceLevel.Journal, $"MTF forming-bar access on Data{ds} (not closedBarsOnly)"); }
			return BarsOfData(ds).Close[0];
		}

		/// <summary>
		/// M-MTF rule 3: bars-ago index of the latest closed bar of stream ds with Time &lt;= Data1 time, or -1 if none within maxBack.
		/// The first mapping per session is a Journal fact. Whether MC stamps HTF bars with their end time is Probe P2.
		/// </summary>
		protected int htfMapped(int ds, int maxBack = 2)
		{
			IInstrument b = BarsOfData(ds); DateTime t = Bars.Time[0];
			int i = _MtfMath.MapIndex(k => b.Time[k], _MtfMath.ClosedIndex(htfBarZeroClosed(b), 0), t, maxBack);
			if (m_htfMappedSession != null && ds < m_htfMappedSession.Length && Bars.Status == EBarState.Close)
			{
				DateTime day = tradingDayKey(t);
				if (m_htfMappedSession[ds] != day)
				{
					m_htfMappedSession[ds] = day;
					if (traceOn(ETraceLevel.Journal)) trace(ETraceLevel.Journal, i < 0 ? $"MTF Data{ds} first mapping {t:yyyy-MM-dd HH:mm:ss}: no closed bar <= Data1 time"
						: $"MTF Data{ds} first mapping {t:yyyy-MM-dd HH:mm:ss} -> {b.Time[i]:yyyy-MM-dd HH:mm:ss} (ago {i}, status {b.Status})");
				}
			}
			return i;
		}

		private void startMtf()
		{
			m_htfFormingWarned = false;
			m_htfMappedSession = new DateTime[MaxDataStream + 1];
			if (HtfStreams == null) return;
			string root = _MtfMath.SymbolRoot(Bars.Info.Name);
			foreach (int ds in HtfStreams)
			{
				requireDataStream("HtfStreams", ds);
				IInstrumentSettings info = BarsOfData(ds).Info;
				if (!_MtfMath.SameRoot(_MtfMath.SymbolRoot(info.Name), root))   // M-INSTR F1: an empty root never matches
					throw new ArgumentException($"HtfStreams: Data{ds} is {info.Name}, Data1 is {Bars.Info.Name}; an HTF stream must carry the Data1 instrument (use XmktLegs for other markets)");
				checkHtfSessions(ds);
			}
			if (HtfStreams.Length > 0 && traceOn(ETraceLevel.Info))
				trace(ETraceLevel.Info, "MTF closed rule: Close, or None with Time <= Data1 time (Probe P2); requires Realtime-History Matching ON (Format Signals > Properties > Backtesting), not readable from code");
		}

		/// <summary>M-MTF setup check (MC-1439): Warning when stream ds's session template differs from Data1's (count, or any session's
		/// start/end day and time). With RHM on and different session ends the strategy stalls until Data2 prints. Typed
		/// IInstrument.Sessions / SessionObject members only. Warning "session check unavailable" (and no mismatch report) when either
		/// list is null or empty, or reading it throws (VERIFY: whether Sessions is populated at StartCalc).</summary>
		private void checkHtfSessions(int ds)
		{
			string diff, why;
			try
			{
				_MtfMath.Session[] s1 = mtfSessions(Bars), s2 = mtfSessions(BarsOfData(ds));
				why = _MtfMath.SessionUnavailable(s1, s2, ds);
				diff = why == null ? _MtfMath.SessionMismatch(s1, s2) : null;
			}
			catch (Exception e) { why = e.GetType().Name; diff = null; }
			if (why != null)
			{
				if (traceOn(ETraceLevel.Warning)) trace(ETraceLevel.Warning, $"MTF Data{ds} session check unavailable ({why}); confirm Data1 and Data{ds} use the same session template (MC-1439)");
				return;
			}
			if (diff != null && traceOn(ETraceLevel.Warning))
				trace(ETraceLevel.Warning, $"MTF Data{ds} session template differs from Data1: {diff}. With Realtime-History Matching on and different session ends the strategy stalls until Data{ds} prints (MC-1439); use the same template");
		}

		private static _MtfMath.Session[] mtfSessions(IInstrument b)
		{
			return SessionReader.Read(b);   // M-INSTR PR-M3: the same typed read, now shared with buildProfiles()
		}

		// ---- Phase 3 S4: roll detection on any base (moved from _VolumeProfileFuturesBase VPF-4; off by default) ----

		/// <summary>VPF-4 / S4: how rolls are found. Off (default) = never flag.</summary>
		public enum ERollDetection { Off = 0, Series = 1, Table = 2, SeriesOrTable = 3 }

		/// <summary>M6h. Hash spelling of the roll mode. Same words as the enum names. An unknown value returns null; the host logs Error, then throws.</summary>
		public static string RollDetectionText(ERollDetection mode)
		{
			switch (mode)
			{
				case ERollDetection.Off: return "Off";
				case ERollDetection.Series: return "Series";
				case ERollDetection.Table: return "Table";
				case ERollDetection.SeriesOrTable: return "SeriesOrTable";
				default: return null;
			}
		}

		/// <summary>VPF-4 / S4: roll detection mode. Not an [Input].</summary>
		protected ERollDetection RollDetection { get; set; } = ERollDetection.Off;
		/// <summary>
		/// VPF-4 Series: a trading-day open gapping >= RollGapTicks from the prior close inside the contract's roll window
		/// (_RollDetector.SeriesWindow: Monday of the customary roll date's week through the third Friday), at most once per
		/// contract, or a change of Bars.Info.Name. On an intraday futures chart whose tradingDayKey is the calendar date the
		/// detector is keyed by the Globex trading day instead (fix-i), so the Sunday/18:00 ET open is the first bar of its day.
		/// </summary>
		protected int RollGapTicks { get; set; } = 8;
		/// <summary>M9. Default false (not an [Input]). Off, Series keeps <see cref="RollGapTicks"/> for every root.
		/// The calibrated tick count is logged once at Info and is not applied. No study sets this.</summary>
		protected bool applyRollGapCalibration = false;
		/// <summary>VPF-4 Table: trading dates (tradingDayKey) on which the continuous series switched contract (set by the strategy).</summary>
		protected HashSet<DateTime> RollDates { get; } = new HashSet<DateTime>();
		/// <summary>T-R1 (m-instr §7.1 item 4, k = 1.0 Confirmed by Ettienne 2026-11-22): factor on the detector's Globex-day
		/// ATR(20) (RollGapCalibrator.Atr) for the Table confirmation flag and the off-table Warning. Not an [Input].</summary>
		protected double RollGapAtrK = 1.0;
		/// <summary>Owner ruling 2026-11-23 11:30 CT: in Table mode the roll price offset is applied on the first bar from the table-date
		/// reopen whose |open - prior close| >= RollSpliceMinAtr x A (A = the carried Globex-day ATR(20), RollGapCalibrator.Atr); with
		/// no such bar by the end of the next session, on the first bar after it (fallback: the largest gap of the window). See
		/// RollSpliceLocator and rollSpliceOn(). Not an [Input].</summary>
		protected double RollSpliceMinAtr = RollSpliceLocator.DefaultMinAtr;
		/// <summary>T-R2 (m-instr §7.1 item 10): when true and RollDetection is Table / SeriesOrTable, the base StartCalc clears
		/// RollDates and fills it from the Data1 profile (fillProfileRollDates(RollTableFromYear, RollTableToYear, "ROLL")).
		/// An explicit per-study switch (the sandbox studies set it in Create), not an auto-fill: a Table host that leaves it
		/// false and RollDates empty still throws (T-R1b). Not an [Input].</summary>
		protected bool RollTableFromProfile = false;
		/// <summary>T-R2: fixed contract years for RollTableFromProfile (as RegimeGate HostConfig.rollFromYear / rollToYear,
		/// 2000-2035; ES digest fdd63bd8f179a8d4). Fixed years work for every request type and keep the digest stable. Not [Input]s.</summary>
		protected int RollTableFromYear = 2000, RollTableToYear = 2035;
		/// <summary>T-R4 evidence (owner ruling 2026-11-23, before #155 merges): when true and Table / SeriesOrTable is on, every closed
		/// Data1 bar feeds a <see cref="RollEvidence"/> and each Table date's +-5-session window is printed at Info ("ROLL T-R4 ..." lines,
		/// a verdict per date and a summary on the last bar). Diagnostic only: detection, rolls and orders are unchanged. Default false;
		/// only _RollEvidenceProbe sets it. Not an [Input].</summary>
		protected bool RollEvidenceJournal = false;
		private readonly RollEvidence m_rollEv = new RollEvidence();
		private readonly RollSpliceLocator m_spliceLoc = new RollSpliceLocator();
		private int m_spliceBar = -1, m_spliceStepBar = -1;
		private double m_spliceOffset = double.NaN;
		private bool m_spliceIntrabar, m_spliceLate;
		// owner ruling 2026-11-23 18:46 CT: the splice bar mixes both contracts (RollSpliceLocator.EVia.IntrabarBody); its Data1 close time
		private bool m_spliceBody; private DateTime m_spliceTime = DateTime.MinValue;
		private readonly List<int> m_resetBars = new List<int>();   // Data1 roll bars plus late-splice bars (ruling 2026-11-23 13:31 CT)
		private _RollPending[] m_splicePending;                      // Data n (same root): pending late-splice reset
		private readonly List<string> m_rollEvOut = new List<string>();
		private int m_rollEvBar = -1;
		private bool m_rollEvDone;

		private readonly _RollDetector m_rollDet = new _RollDetector();
		private readonly RollGapCalibrator m_gapCal = new RollGapCalibrator();
		private bool m_gapLogged;
		private bool m_rollSeriesBound;            // M5: profile Series window bound for this StartCalc
		private _RollPending[] m_rollPending;      // S4: Data n (same root as Data1) -> pending Data1 roll
		private bool m_rollWarned;
		// fix-i: detector keyed by _CmeSessionClock.GlobexTradingDayEt. Decided ONCE, on the first closed bar the detector steps
		// (PR #51 review): a derived class that turns detection on only after that bar stays on tradingDayKey (pre-existing edge).
		// Check 7 L9 (2026-11-10): Table uses the same key as Series. On a calendar-keyed intraday futures chart a Monday
		// RollDates entry fires on the Sunday 18:00 ET open, not the first bar after Monday midnight. A host that already
		// overrides tradingDayKey with the Globex date (VPFUT, _A2_63_RegimeGate) has calendarKeyed false, so this flag stays off.
		private bool m_rollGlobexKey;
		private TimeZoneInfo m_rollEtTz;           // PR #51 N2: cached ET zone for the Globex key (lazy)

		/// <summary>PR #51 review: diagnostics of the last detected Data1 roll: "gapPts(..) gapX(..) barTime(..) prevClose(..) open(..)"
		/// (gap / prev / open are NaN when the roll came from a Table date or a name change). Null before the first roll.</summary>
		protected string RollSpliceDiag { get; private set; }

		/// <summary>VPF-4: Data1 bars (1-based, Bars.FullSymbolData.Current) on which a roll was detected so far.</summary>
		public IList<int> RollBars { get { return m_rollDet.RollBars; } }

		private void startRollDetector()
		{
			m_rollDet.Reset();
			m_gapCal.Reset();
			m_gapLogged = false;
			m_rollDet.seriesWindow = null;
			m_rollSeriesBound = false;
			m_rollPending = null;
			m_rollWarned = false;
			m_rollGlobexKey = false;
			RollSpliceDiag = null;
			m_rollTableChecked = false;
			m_rollGapBar = -1;
			m_rollEv.Reset(); m_rollEvOut.Clear(); m_rollEvBar = -1; m_rollEvDone = false;
			m_spliceLoc.Reset(); m_spliceBar = m_spliceStepBar = -1; m_spliceOffset = double.NaN; m_spliceIntrabar = m_spliceLate = m_spliceBody = false; m_spliceTime = DateTime.MinValue;
			m_resetBars.Clear(); m_splicePending = null;
			bindRollWindow();   // M5: Series on a profile without roll facts throws here (StartCalc), after buildProfiles
			if (RollTableFromProfile && (RollDetection == ERollDetection.Table || RollDetection == ERollDetection.SeriesOrTable))
			{
				RollDates.Clear();
				int skipped = 0;
				if (m_instr == null) fillProfileRollDates(RollTableFromYear, RollTableToYear, "ROLL");   // no profile: the ES quarterly EventRules table
				else
				{
					// a profile without roll facts throws unknown-field:roll (S5). Product calendars (CL / GC / ZN / 6E) are verified
					// 2016-2026 only, so their contract months outside it are skipped rather than refused (CollectCoveredRollDates).
					InstrumentProfile rp = InstrumentProfileOf(1);
					Action<string> rerr = msg => traceAlways(ETraceLevel.Error, rp == null ? null : rp.name, msg);
					skipped = InstrumentRules.CollectCoveredRollDates(rp, RollTableFromYear, RollTableToYear, "ROLL", rerr, RollDates);
				}
				if (traceOn(ETraceLevel.Info))
				{
					DateTime lo = DateTime.MaxValue, hi = DateTime.MinValue;
					foreach (DateTime d in RollDates) { if (d < lo) lo = d; if (d > hi) hi = d; }
					trace(ETraceLevel.Info, string.Format(System.Globalization.CultureInfo.InvariantCulture,
						"CFG ROLL table({0} dates {1:yyyy-MM-dd}..{2:yyyy-MM-dd}, contract years {3}-{4}, {5} months outside the product calendar skipped, digest {6}) k({7:0.0##}) mode({8}) spliceMinAtr({9:0.0##})",
						RollDates.Count, lo, hi, RollTableFromYear, RollTableToYear, skipped, _RollDetector.DatesDigest(RollDates), RollGapAtrK, RollDetection, RollSpliceMinAtr));
				}
			}
		}

		private bool m_rollTableChecked;
		private int m_rollGapBar = -1;
		/// <summary>T-R1b (m-instr §7.1 item 5, Confirmed by Ettienne 2026-11-22): Table / SeriesOrTable on a futures stream with an
		/// empty RollDates set logs an Error and throws unknown-field:roll at the first closed bar. No auto-fill.</summary>
		private void requireRollTable()
		{
			if (m_rollTableChecked) return;
			m_rollTableChecked = true;
			if (!m_rollDet.table || RollDates.Count > 0 || !isFuturesCategory(Bars.Info.Category)) return;
			string detail = "RollDetection " + RollDetection + " with an empty RollDates set: no Table roll can fire";
			string action = "fill RollDates in StartCalc (RollTableFromProfile = true, or fillProfileRollDates); there is no auto-fill";
			InstrumentProfile p = InstrumentProfileOf(1);
			Action<string> err = msg => traceAlways(ETraceLevel.Error, Bars.Info.Name, msg);
			if (p != null) InstrumentError.Fail(err, p.Subject("ROLL"), InstrumentReason.UnknownField("roll"), detail, action);
			string text = InstrumentReason.UnknownField("roll") + ": " + detail + "; " + action;
			err(text);
			throw new InvalidOperationException(text);
		}

		// settings are read live (derived StartCalc may set them after base.StartCalc, as VPF-4 allowed)
		private void configureRollDetector()
		{
			m_rollDet.series = RollDetection == ERollDetection.Series || RollDetection == ERollDetection.SeriesOrTable;
			m_rollDet.table = RollDetection == ERollDetection.Table || RollDetection == ERollDetection.SeriesOrTable;
			m_rollDet.gapTicks = RollGapTicks;
			m_rollDet.dates = RollDates;
			// M9: the switch defaults off and no study sets it, so every root keeps the literal 8. The on-path exists
			// for a later reproduction against a filled splice list; it is not used here.
			if (applyRollGapCalibration && m_rollDet.series)
			{
				int calTicks = RollGapCalibrator.Ticks(m_gapCal.Atr, tickSize());
				if (calTicks > 0) m_rollDet.gapTicks = calTicks;
			}
			bindRollWindow();   // a derived StartCalc that turns Series on after base.StartCalc still binds
			if (m_rollPending != null) return;
			m_rollPending = new _RollPending[MaxDataStream + 1];
			m_splicePending = new _RollPending[MaxDataStream + 1];
			string root = _MtfMath.SymbolRoot(Bars.Info.Name);
			for (int ds = 2; ds <= MaxDataStream; ds++)
				if (IsExist(ds) && _MtfMath.SameRoot(_MtfMath.SymbolRoot(BarsOfData(ds).Info.Name), root)) { m_rollPending[ds] = new _RollPending(); m_splicePending[ds] = new _RollPending(); }   // a different (or empty, M-INSTR F1) root never inherits (S4.3)
		}

		/// <summary>M5: Series / SeriesOrTable uses the Data1 profile's contract months, expiry and roll. No profile
		/// (InstrumentConfig.enabled false) keeps the static ES quarterly window. A profile without roll facts throws
		/// unknown-field:roll (S5). gapTicks stays RollGapTicks (8) unless applyRollGapCalibration is set, which no study does.
		/// The 18:00 ET Globex re-key below is unchanged:
		/// RollTests source-pins that assignment, and on the ES Globex template it matches the session day (MI-T7).</summary>
		private void bindRollWindow()
		{
			bool series = RollDetection == ERollDetection.Series || RollDetection == ERollDetection.SeriesOrTable;
			if (!series)
			{
				m_rollDet.seriesWindow = null;
				m_rollSeriesBound = false;
				return;
			}
			if (m_rollSeriesBound) return;
			if (m_instr == null)
			{
				m_rollDet.seriesWindow = null;
				m_rollSeriesBound = true;
				return;
			}
			InstrumentProfile p = InstrumentProfileOf(1);
			Action<string> err = msg => traceAlways(ETraceLevel.Error, p == null ? null : p.name, msg);
			InstrumentRules.RequireRollFacts(p, "ROLL", err);
			InstrumentPresetRow row = InstrumentRules.RollRow(p);
			Func<DateTime, bool> bd = p.isBusinessDay;
			InstrumentSubject sub = p.Subject("ROLL");
			m_rollDet.seriesWindow = (DateTime day, out DateTime expiry) => InstrumentRules.SeriesWindow(row, day, bd, sub, err, out expiry);
			m_rollSeriesBound = true;
		}

		/// <summary>M5: fill RollDates with contract-year roll dates (InstrumentRules.CollectRollDates), not every roll whose calendar
		/// date falls in the range. No profile (M-INSTR off) keeps the equity-index quarterly EventRules.RollDate table — the off
		/// switch. A built profile without roll facts throws unknown-field:roll (S5). ES dates equal EventRules.RollDate (digest
		/// fdd63bd8f179a8d4 for 2000-2035). Leaving a symbol with no roll facts on that equity-index event path is a pending owner
		/// decision, not an approved fallback.</summary>
		protected void fillProfileRollDates(int yearFrom, int yearTo, string engine)
		{
			if (m_instr == null)
			{
				for (int y = yearFrom; y <= yearTo; y++)
					for (int m = 3; m <= 12; m += 3) RollDates.Add(EventRules.RollDate(y, m));
				return;
			}
			InstrumentProfile p = InstrumentProfileOf(1);
			Action<string> err = msg => traceAlways(ETraceLevel.Error, p == null ? null : p.name, msg);
			InstrumentRules.CollectRollDates(p, yearFrom, yearTo, engine, err, RollDates);
		}

		/// <summary>PR #51 N3 (typed): false for the daily-and-longer resolutions Day/Week/Month/Quarter/Year, true otherwise
		/// (members confirmed by Ettienne's EResolution dump, 2026-11-01).</summary>
		protected static bool isIntradayResolution(EResolution t)
		{
			switch (t)
			{
				case EResolution.Day:
				case EResolution.Week:
				case EResolution.Month:
				case EResolution.Quarter:
				case EResolution.Year: return false;
				default: return true;
			}
		}

		/// <summary>S4: run the Data1 detector on this closed bar (idempotent per bar); arms the Data n pending flags on a roll.</summary>
		protected void stepRollDetector()
		{
			if (RollDetection == ERollDetection.Off)
			{
				// S4.4 / probe P-R1, M-INSTR F2: typed futures test (Future or FutureRolover; the RUN line on Ettienne's @ES runs prints category(Future))
				if (!m_rollWarned) { m_rollWarned = true; if (isFuturesCategory(Bars.Info.Category)) { Action<string> w = engineSink(ETraceLevel.Warning); if (w != null) w("RollDetection is Off on a futures symbol: rolls are not detected (AVWAP / PRICEACTION / roll-window flags never fire)"); } }
				return;
			}
			if (Bars.Status != EBarState.Close) return;
			configureRollDetector();
			requireRollTable();
			if (!m_rollWarned)
			{
				// educator review R1: Series is blind on intraday calendar-keyed charts. calendarKeyed probe: 01:00 and 20:00 of the
				// same date share a key only when tradingDayKey is the calendar date (a Globex / Forex key rolls in the evening).
				// fix-i: on a futures chart Series is re-keyed by the Globex trading day (no warning); other categories still warn.
				m_rollWarned = true;
				DateTime d0 = Bars.Time[0].Date;
				EResolution res = Bars.Info.Resolution.Type;
				bool intraday = isIntradayResolution(res);
				bool calendarKeyed = tradingDayKey(d0.AddHours(1)) == tradingDayKey(d0.AddHours(20));
				m_rollGlobexKey = (m_rollDet.series || m_rollDet.table) && calendarKeyed && intraday && isFuturesCategory(Bars.Info.Category);
				string warn = _RollDetector.SeriesKeyWarning(m_rollDet.series, intraday, res.ToString(), calendarKeyed && !m_rollGlobexKey);
				if (warn != null) { Action<string> w = engineSink(ETraceLevel.Warning); if (w != null) w(warn); }
			}
			int bar = Bars.FullSymbolData.Current;
			string name = Bars.Info.Name;
			if (m_rollGlobexKey && m_rollEtTz == null) m_rollEtTz = findTz("Eastern Standard Time");
			DateTime day = m_rollGlobexKey ? _CmeSessionClock.GlobexTradingDayEt(ToZone(Bars.Time[0], m_rollEtTz)) : tradingDayKey(Bars.Time[0]);
			if (m_rollDet.series || m_rollDet.table)   // T-R1: Table feeds the Globex-day ATR(20) too (confirmation / off-table Warning)
			{
				m_gapCal.AddBar(day, Bars.High[0], Bars.Low[0], Bars.Close[0]);
				if (m_rollDet.series && !m_gapLogged)
				{
					double tkLog = tickSize();
					int calTicks = RollGapCalibrator.Ticks(m_gapCal.Atr, tkLog);
					if (calTicks > 0)
					{
						m_gapLogged = true;
						if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, string.Format(System.Globalization.CultureInfo.InvariantCulture,
							"CFG ROLL gap calibrated({0}) inUse({1}) c({2:R}) atr({3:R}) tick({4:R}) apply({5})",
							calTicks, RollGapTicks, RollGapCalibrator.C, m_gapCal.Atr, tkLog, applyRollGapCalibration ? 1 : 0));
					}
				}
			}
			double prev = bar > 1 ? Bars.Close[1] : double.NaN;
			DateTime missedBefore = m_rollDet.MissedExpiry;
			bool stepped = m_rollDet.Step(bar, day, Bars.Open[0], prev, name, tickSize());
			if (m_rollDet.MissedExpiry != missedBefore && traceOn(ETraceLevel.Warning))
				trace(ETraceLevel.Warning, string.Format(System.Globalization.CultureInfo.InvariantCulture,
					"ROLL no Series splice for the {0:yyyy-MM-dd} contract: no trading-day first-bar gap >= {1} ticks in its roll window (largest of the last ten day starts {2:0.00} pts on {3:yyyy-MM-dd}); roll consumers did not reset. Check the continuous series splice for {4}.",
					m_rollDet.MissedExpiry, RollGapTicks, m_rollDet.MissedGap, m_rollDet.MissedGapDay, name));
			// Owner ruling 2026-11-23 11:30 CT: where the roll PRICE OFFSET goes (rollSpliceOn). The roll EVENT (rollOn) stays on the
			// table-date reopen. Table only: a located splice (first |g| >= RollSpliceMinAtr x A from the reopen on) or the fallback at the
			// end of the next session. Series / SeriesOrTable and a name-change roll: the offset is on the roll bar, as before.
			string spliceLine = null;
			if (bar != m_spliceStepBar)
			{
				m_spliceStepBar = bar;
				if (m_rollDet.table && !m_rollDet.series)
				{
					if (stepped && m_rollDet.DayInTable) m_spliceLoc.Arm(m_rollDet.DayStartDay, Bars.Time[0]);
					else if (stepped) setSplice(bar, double.NaN, false);   // name-change roll: offset at once
					m_spliceLoc.minAtr = RollSpliceMinAtr;
					// ruling 2026-11-23 18:46 CT: the mid-bar jump test only on intraday Data1 slower than 1 minute (1m and faster unchanged)
					m_spliceLoc.bodyCheck = spliceBodyCheck(Bars.Info.Resolution.Type, (long)Bars.Info.Resolution.Size);
					if (m_spliceLoc.Step(bar, day, Bars.Time[0], Bars.Open[0], prev, m_gapCal.Atr, m_rollDet.DayStart, m_spliceLoc.bodyCheck ? Bars.Close[0] : double.NaN))
					{
						// a reopen splice keeps the old offset formula (open - M-DAILY previous close), so aligned dates are unchanged;
						// an intrabar-body splice uses close - prevClose and is a mixed bar (both contracts)
						bool body = m_spliceLoc.Via == RollSpliceLocator.EVia.IntrabarBody;
						setSplice(bar, m_spliceLoc.Via == RollSpliceLocator.EVia.Reopen ? double.NaN : m_spliceLoc.Gap, m_spliceLoc.Via == RollSpliceLocator.EVia.Intrabar || body, body);
						spliceLine = _RollDetector.SpliceLine(m_spliceLoc, tickSize()) + " name(" + name + ")";
						// ruling 2026-11-23 13:31 CT: a late splice fires the AVWAP / VWAP / PRICEACTION / profile resets again (rollResetOn)
						if (m_spliceLoc.ResetsAgain && bar != m_rollDet.LastRollBar)
						{
							m_spliceLate = true;
							m_resetBars.Add(bar);
							if (m_splicePending != null) foreach (_RollPending p in m_splicePending) if (p != null) p.Arm(Bars.Time[0]);
							spliceLine += "\n" + _RollDetector.ResetAtSpliceLine(m_spliceLoc) + " name(" + name + ")";   // two Journal lines
						}
					}
				}
				else if (stepped) setSplice(bar, double.NaN, false);
			}
			if (m_rollDet.table && m_rollDet.DayStart && bar != m_rollGapBar)
			{
				m_rollGapBar = bar;   // stepRollDetector runs more than once per bar (Step is idempotent; the journal must be too)
				// T-R1: A = ATR(20) of the completed Globex days before this one (AddBar above commits the prior day on this bar)
				double atrA = m_gapCal.Atr;
				if (m_rollDet.DayInTable)
				{
					if (traceOn(ETraceLevel.Journal)) trace(ETraceLevel.Journal, _RollDetector.TableRollLine(m_rollDet.DayStartDay, m_rollDet.DayGap, atrA, RollSpliceMinAtr));
				}
				else if (traceOn(ETraceLevel.Warning) && m_spliceBar != bar)   // a located splice on the next reopen is journaled, not warned
				{
					string off = _RollDetector.OffTableWarning(m_rollDet.DayStartDay, m_rollDet.DayGap, atrA, RollGapAtrK);
					if (off != null) trace(ETraceLevel.Warning, off + " name(" + name + "): not a roll; check the continuous series splice");
				}
			}
			if (spliceLine != null && traceOn(ETraceLevel.Journal)) foreach (string sl in spliceLine.Split('\n')) trace(ETraceLevel.Journal, sl);
			if (RollEvidenceJournal && m_rollDet.table && bar != m_rollEvBar && !m_rollEvDone) stepRollEvidence(bar, day, prev);
			if (stepped)
			{
				double tk = tickSize(), g = m_rollDet.LastGap;
				RollSpliceDiag = string.Format(System.Globalization.CultureInfo.InvariantCulture, "gapPts({0:0.00}) gapX({1:0.00}) barTime({2:yyyy-MM-dd HH:mm}) prevClose({3:0.00}) open({4:0.00})",
					g, RollGapTicks > 0 && tk > 0 ? g / (RollGapTicks * tk) : double.NaN, Bars.Time[0], m_rollDet.LastPrevClose, m_rollDet.LastOpen);
				if (traceOn(ETraceLevel.Journal)) trace(ETraceLevel.Journal, $"VPF-4 roll splice detected tradingDay({day:yyyy-MM-dd}) bar({bar}) name({name}) {RollSpliceDiag}");
				if (m_rollPending != null) foreach (_RollPending p in m_rollPending) if (p != null) p.Arm(Bars.Time[0]);
				m_resetBars.Add(bar);
			}
		}

		private void setSplice(int bar, double offset, bool intrabar, bool body = false)
		{
			m_spliceBar = bar; m_spliceOffset = offset; m_spliceIntrabar = intrabar; m_spliceLate = false;
			m_spliceBody = body; m_spliceTime = Bars.Time[0];
		}

		/// <summary>Owner ruling 2026-11-23 18:46 CT: the mid-bar jump test (close - prevClose) applies to intraday Data1 slower than one
		/// minute only: Minute with size &gt; 1, or Hour. Tick / Second / 1-Minute, volume / range bars and Day or slower: false.</summary>
		protected static bool spliceBodyCheck(EResolution type, long size)
		{
			switch (type)
			{
				case EResolution.Minute: return size > 1;
				case EResolution.Hour: return true;
				default: return false;
			}
		}

		/// <summary>Owner ruling 2026-11-23 18:46 CT: true on the closed bar of stream ds that holds an IntrabarBody splice (both contracts in
		/// one bar): Data1 = the splice bar; Data n = its bar whose interval contains the splice bar's close time. Ring consumers (DVP)
		/// keep this bar out of post-roll windows. Always false for every other splice kind, so 1-minute Data1 is unchanged.</summary>
		protected bool rollMixedOn(int ds)
		{
			if (!m_spliceBody || m_spliceBar < 0 || m_spliceTime == DateTime.MinValue) return false;
			if (ds == 1) return m_spliceBar == Bars.FullSymbolData.Current;
			IInstrument b = BarsOfData(ds);
			if (b.Status != EBarState.Close || b.Time[0] < m_spliceTime) return false;
			return b.CurrentBar <= 1 || b.Time[1] < m_spliceTime;
		}

		/// <summary>Owner ruling 2026-11-23 13:31 CT: the reset trigger for the AVWAP, VWAP, PRICEACTION and profile engines (ring roll
		/// flag, weekly profiles, profileCrossesRoll): rollOn(ds), and again on a LATE splice bar (the offset bar is not the table reopen:
		/// intrabar, a later session, or the fallback), so these engines rebuild from new-contract bars. An aligned reopen splice is the
		/// roll bar itself: one reset. Both sides are evaluated every call, so a Data n bar that holds both fires once. The roll event
		/// (rollOn), roll-day skips, the roll window and the regime / event / portfolio flags do not use this.</summary>
		protected bool rollResetOn(int ds)
		{
			bool ev = rollOn(ds), late = rollSpliceResetOn(ds);
			return ev || late;
		}

		private bool rollSpliceResetOn(int ds)
		{
			if (RollDetection == ERollDetection.Off) return false;
			stepRollDetector();
			if (ds == 1) return m_spliceLate && m_spliceBar == Bars.FullSymbolData.Current;
			if (m_splicePending == null || ds < 2 || ds >= m_splicePending.Length || m_splicePending[ds] == null) return false;
			IInstrument b = BarsOfData(ds);
			if (b.Status != EBarState.Close) return false;
			return m_splicePending[ds].Fire(b.FullSymbolData.Current, b.Time[0]);
		}

		/// <summary>Data1 bars where the profile engines reset: every roll bar plus every late-splice bar, oldest first.</summary>
		public IList<int> ResetBars { get { return m_resetBars.AsReadOnly(); } }

		/// <summary>Owner ruling 2026-11-23 11:30 CT: true on the Data1 bar where the roll PRICE OFFSET applies. Table mode: the first bar
		/// from the table-date reopen with |open - prior close| >= RollSpliceMinAtr x A, or the fallback bar (the first bar after the
		/// next session). Series / SeriesOrTable / a name-change roll: the roll bar (= rollOn(1)). M-DAILY shifts its history here and the
		/// TOD normaliser drops this bar's range; rollOn(ds) (the roll event: roll-day skips, roll window, engine resets) is unchanged.</summary>
		protected bool rollSpliceOn()
		{
			if (RollDetection == ERollDetection.Off) return false;
			stepRollDetector();
			return m_spliceBar == Bars.FullSymbolData.Current;
		}
		/// <summary>The offset to apply on the rollSpliceOn() bar: NaN = open - M-DAILY previous close (a day-start splice, as before),
		/// else the located in-session bar gap (open - prior close) or the fallback's largest gap.</summary>
		protected double RollSpliceOffset { get { return m_spliceOffset; } }
		/// <summary>True when the rollSpliceOn() bar is inside a session (not its first bar): the day's bars before it are old-contract.</summary>
		protected bool RollSpliceIntrabar { get { return m_spliceIntrabar; } }

		/// <summary>T-R4: feed the evidence collector once per closed Data1 bar (same day key and A as the T-R1 journal) and print its
		/// lines at Info; on the last bar of the chart the open windows and the summary are printed.</summary>
		private void stepRollEvidence(int bar, DateTime day, double prev)
		{
			if (m_rollEvBar < 0)
			{
				m_rollEv.dates = RollDates; m_rollEv.tick = tickSize(); m_rollEv.k = RollGapAtrK;
				if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, string.Format(System.Globalization.CultureInfo.InvariantCulture,
					"CFG ROLL T-R4 evidence on: dates({0}) digest({1}) sessions(+-{2}) standout({3:0.0#}) k({4:0.0##}) tick({5:R}) name({6})",
					RollDates.Count, _RollDetector.DatesDigest(RollDates), RollEvidence.Sessions, RollEvidence.StandoutRatio, RollGapAtrK, m_rollEv.tick, Bars.Info.Name));
			}
			m_rollEvBar = bar;
			m_rollEvOut.Clear();
			m_rollEv.AddBar(day, Bars.Time[0], Bars.Open[0], prev, m_gapCal.Atr, m_rollEvOut);
			if (Bars.LastBarOnChart) { m_rollEv.Finish(m_rollEvOut); m_rollEvDone = true; }
			if (traceOn(ETraceLevel.Info)) foreach (string line in m_rollEvOut) trace(ETraceLevel.Info, line);
		}

		/// <summary>§0.3 / S4: true on the first bar of a new contract on stream ds (unadjusted continuous futures). Data1: the
		/// detector (idempotent per bar). Data n with the Data1 root: the first closed bar with Time >= the Data1 roll bar time.
		/// Other roots: never (a cross-market leg needs its own detector). Always false when RollDetection is Off.</summary>
		protected virtual bool rollOn(int ds)
		{
			if (RollDetection == ERollDetection.Off) return false;
			stepRollDetector();
			if (ds == 1) return m_rollDet.LastRollBar == Bars.FullSymbolData.Current;
			if (m_rollPending == null || ds < 2 || ds >= m_rollPending.Length || m_rollPending[ds] == null) return false;
			IInstrument b = BarsOfData(ds);
			if (b.Status != EBarState.Close) return false;
			return m_rollPending[ds].Fire(b.FullSymbolData.Current, b.Time[0]);
		}

		/// <summary>Sink for engine Journal facts: null when the level is filtered, so the engine formats no strings (§0.2).</summary>
		protected Action<string> engineSink(ETraceLevel level)
		{
			if (!traceOn(level)) return null;
			return s => trace(level, s);
		}

		private void startEngines()
		{
			startRollDetector();   // S4 (Off by default: nothing is detected)
			m_paQueryWarned = false;
			m_pa = null;
			m_avwapQueryWarned = false;
			m_avwap = null;
			m_avwapPa = null;
			bool avwapPa = (AvwapEvents & (EAvwapAnchor.Swing | EAvwapAnchor.Breakout)) != 0;
			if (PriceActionConfig.enabled || priceActionRequired() || (avwapPa && AvwapLimits.dataStream == PriceActionConfig.dataStream))
			{
				if (!PriceActionConfig.enabled) PriceActionConfig.enabled = true;   // lazy dependent: candles/settings as configured
				requireDataStream("PriceActionConfig.dataStream", PriceActionConfig.dataStream);
				var pa = new _PriceActionEngine { config = PriceActionConfig, label = "PA" + PriceActionConfig.dataStream,
					trace = engineSink(ETraceLevel.Debug), journal = engineSink(ETraceLevel.Journal), warnOnce = engineSink(ETraceLevel.Warning) };
				string err = pa.Configure();   // validate once; report, never clamp
				if (err != null) throw new ArgumentException(err);
				m_pa = pa;
			}
			startExtraPa();   // S5: before XMKT/AVWAP so they can share a hosted twin (empty by default)
			startTod();
			prepareRegime();   // G-R: lazy M-DAILY + HV {20, 63}, only when RegimeConfig.enabled
			startDaily();
			startRegime();
			startEvent();      // M-EVENT (EV-6.2): right after startRegime
			startXmkt();
			startTick();
			if (AvwapEvents != EAvwapAnchor.None) startAvwap(avwapPa);
			startMtf();
			startVpHelpers();   // Phase 3 rings / roll window / FVG (off by default)
			startDvp();         // M-DVP (DV-0.1): after startVpHelpers, which clears ring requests; off by default
			startFib();         // G0-F PR-F3: after startDvp (DVP witness group) and buildProfiles (class, tick); off by default
		}

		private void startAvwap(bool needsPa)
		{
			requireDataStream("AvwapLimits.dataStream", AvwapLimits.dataStream);
			if (needsPa)
			{
				if (m_pa != null && PriceActionConfig.dataStream == AvwapLimits.dataStream) m_avwapPa = m_pa;
				else
				{
					// §0.1 rule 3: lazy dependency on the manager's stream; candles off unless the strategy enabled them on that stream
					var cfg = new PriceActionConfig { enabled = true, dataStream = AvwapLimits.dataStream, tieRule = PriceActionConfig.tieRule,
						volumeIncludesCurrent = PriceActionConfig.volumeIncludesCurrent, strength = PriceActionConfig.strength, candles = (AvwapEvents & EAvwapAnchor.Breakout) != 0 };
					m_avwapPa = findSharedPa(cfg, false);   // S5: a hosted ExtraPriceAction twin (none by default)
					if (m_avwapPa == null)
					{
					m_avwapPa = new _PriceActionEngine { config = cfg, label = "PA" + cfg.dataStream + "-AV", journal = engineSink(ETraceLevel.Journal), warnOnce = engineSink(ETraceLevel.Warning) };
					string perr = m_avwapPa.Configure();
					if (perr != null) throw new ArgumentException(perr);
					}
				}
				if (m_avwapPa.config.pivotMode == EPivotMode.Fractal) AvwapLimits.backfillBars = Math.Max(AvwapLimits.backfillBars, m_avwapPa.config.strength + 1);
			}
			var m = new _AvwapManager { limits = AvwapLimits, events = AvwapEvents, tickSize = tickSize(), label = "AV" + AvwapLimits.dataStream,
				journal = engineSink(ETraceLevel.Journal), trace = engineSink(ETraceLevel.Debug), warnOnce = engineSink(ETraceLevel.Warning) };
			if (m_tod != null && AvwapLimits.dataStream == 1) { _TodNormaliser tod = m_tod; m.volumeZ = () => tod.Z(ETodMetric.Volume); }   // NaN while not valid -> 20-bar fallback
			string p2err = _AvwapManager.P2PoolError(AvwapLimits.placebos, AvwapLimits.dataStream, m_tod != null);
			if (p2err != null) throw new ArgumentException(p2err);   // S3 ruling 3: refuse to start
			if ((AvwapLimits.placebos & EAvwapPlacebo.P2) != 0) { _TodNormaliser tod = m_tod; m.volumePool = slot => tod.VolumePool(slot); }
			if (m_daily != null) { _DailyContext daily = m_daily; m.dailyAtr = () => daily.Atr20d; }   // GapOpen: 0.5 x ATR20d when valid, else the SMA-TR fallback
			string err = m.Configure();
			if (err != null) throw new ArgumentException(err);
			m_avwap = m;
		}

		private void stepAvwap()
		{
			IInstrument bars = BarsOfData(AvwapLimits.dataStream);
			if (bars.Status != EBarState.Close || bars.CurrentBar == m_avwap.LastBar) return;
			bool roll = rollResetOn(AvwapLimits.dataStream);   // ruling 2026-11-23 13:31 CT: again on a late splice
			var ev = new AvwapPaEvents();
			if (m_avwapPa != null)
			{
				if (m_avwapPa != m_pa && !paHosted(m_avwapPa)) { if (roll) m_avwapPa.OnRoll(bars.Time[0]); m_avwapPa.Step(bars); }
				if (m_avwapPa.LastBarTime == bars.Time[0])
				{
					_Pivot ph = m_avwapPa.NewPivotHigh ? m_avwapPa.LastHigh(0) : null, pl = m_avwapPa.NewPivotLow ? m_avwapPa.LastLow(0) : null;
					if (ph != null) { ev.swingHigh = true; ev.swingHighBar = ph.extremeBar; ev.swingHighTime = ph.extremeTime; }
					if (pl != null) { ev.swingLow = true; ev.swingLowBar = pl.extremeBar; ev.swingLowTime = pl.extremeTime; }
					ev.breakoutUp = m_avwapPa.BosUp || m_avwapPa.Has(ECandle.BreakoutUp);
					ev.breakoutDown = m_avwapPa.BosDown || m_avwapPa.Has(ECandle.BreakoutDown);
				}
			}
			if (roll) m_avwap.OnRoll(bars.Time[0]);
			m_avwap.Add(new AvwapBar { bar = bars.CurrentBar, time = bars.Time[0], o = bars.Open[0], h = bars.High[0], l = bars.Low[0], c = bars.Close[0], v = bars.Volume[0],
				sessionDate = tradingDayKey(bars.Time[0]), rth = isRthBar(bars.Time[0]), slot = m_avwap.volumePool != null ? todMinuteOfSession(bars.Time[0]) : -1 }, ev);
		}

		/// <summary>Steps the enabled engines once per CalcBar; each engine commits on its own stream's closed bar only.</summary>
		private void stepEngines()
		{
			stepRollDetector();   // S4: Data1 roll first (no-op when RollDetection is Off), so every rollOn(ds) below sees it
			stepVpHelpers();   // Phase 3: rings first, so every engine below reads this bar (no-op unless a helper is enabled)
			if (m_dvp != null) stepDvp();   // M-DVP: after the rings (one null check when disabled)
			if (m_pa != null)
			{
				IInstrument bars = BarsOfData(PriceActionConfig.dataStream);
				if (bars.Status == EBarState.Close && rollResetOn(PriceActionConfig.dataStream)) m_pa.OnRoll(bars.Time[0]);
				m_pa.Step(bars);
			}
			if (m_paHosted != null) stepExtraPa();   // S5: after the main PA, before XMKT/AVWAP readers
			if (m_dvp != null) dvpRailStep();   // M-DVP DV-11.2: after every PA step (lattice pivots current); no-op unless journalRails + Journal
			if (m_fib != null) stepFib();   // G0-F PR-F3: after the DVP step (DVP rails current); closed Data1 bars only
			if (m_tickStream != null) stepTick();
			if (m_xmkt != null) stepXmkt();
			if (m_daily != null) stepDaily();   // before AVWAP: GapOpen reads the previous day's ATR
			if (m_adv != null) stepSizerAdv();   // #159: ADV20 from the separate daily series (closed daily bars only)
			if (m_regime != null) stepRegime();   // G-R: after M-DAILY, before portfolioBar publishes pm.regime
			if (m_event != null) stepEvent();     // M-EVENT (EV-6.2): right after stepRegime, before portfolioBar
			if (m_tod != null) stepTod();       // before AVWAP: VolumeClimax reads this bar's clock-minute z
			if (m_avwap != null) stepAvwap();   // after PRICEACTION so the shared instance has this bar's pivots
		}

		private void stopEngines()
		{
			m_pa = null;
			m_fib = null; m_fibFeed = null; m_fibAtr5 = null; m_fibClu = null;   // G0-F
			m_dvp = null; m_dvpPa = null;
			m_avwap = null;
			m_avwapPa = null;
			m_tod = null;
			m_daily = null;
			m_regime = null;
			m_event = null;
			m_xmkt = null;
			m_xmktPa = null;
			m_paExtra = null; m_paHosted = null; m_paCreatedLog = null;
			stopTick();
		}

		protected override void StopCalc()
		{
			if (traceStampReady()) flushFilterTally();   // RB-43/diag: last day + run totals. #176: a stub/design-time instance never calculated, so do not stamp 0001-01-01.
			if (flowStepsInCustomSignal) flowStopCalc();   // T-OF1: F-OF flush / end loads first (the futures base calls it in its own StopCalc)
			stopEngines();   // §0.1 rule 6: re-calc starts clean
			// skip log: the RUN-END flush already wrote the day and run lines. A derived class that skips after base.CalcBar() on the last bar (the
			// DeltaDiv LELX Data2 check) re-dirties the tally, and a second flush here printed "skip summary (run)" twice. Flush only when the run
			// never reached RUN-END (stopped early). #176: also require a real bar stamp (stub instances have none).
			if (!m_runEndLogged && traceStampReady()) flushSkipLog();
			m_levelStudy = null;
			m_portOn = false;
			m_instr = null;   // M-INSTR PR-M4: no stale Data1 profile tick before the next pass builds profiles
			m_instrPending = false;
			base.StopCalc();
			m_calcThreadId = 0;   // set again by the next pass's first CalcBar; until then trace lines are stamped off-thread
		}

		protected override void Create()
		{
			base.Create();
			m_holidays = new PowerLanguage.Function._NyseHolidays(this);
		}

		/// <summary>
		/// Static state (log file, TradeManager snapshot) is process-wide and shared by every signal instance.
		/// No log file handle is held (each line is one File.AppendAllText), so there is nothing to close.
		/// </summary>
		protected override void Destroy()
		{
			m_journal = null;
			m_eventFile = null;   // CS-8
			m_logger = null;
			m_tracePathShown = false;
			base.Destroy();
		}

		protected override void StartCalc()
		{
			base.StartCalc();
			m_currentDay = DateTime.MinValue; // make sure that current day is always set on the first CalcBar iteration
			m_intradayLowTime = DateTime.MinValue;    // CS-9: no PC-clock seed; MinValue = not set yet
			m_intradayHighTime = DateTime.MinValue;
			m_intradayCloseTime = DateTime.MinValue;
			m_intradayOpenTime = DateTime.MinValue;
			m_intradayBarCount = 0;
			m_intradayLow = double.MaxValue;
			m_intradayHigh = double.MinValue;
			m_intradayClose = 0.0d;
			m_intradayOpen = 0.0d;
			m_intradayVolume = 0.0d;
			m_loadAccounts = true;
			m_unknownAppWarned = false;
			m_fractionWarned = false;
			m_barTz = null;   // CS-6
			m_tmDay = DateTime.MinValue; m_tmEntrySeen.Clear(); m_tmExitSeen.Clear(); m_tmEntries = m_tmLosers = 0; m_tmNet = 0;   // CS-7
			m_entryBlockedLog.Reset();
			m_skip.Reset();
			m_volumeMbbWarned = false;
			m_mbbWarnedTags.Clear();
			m_filterTally.Reset();
			m_tradingDayWarned = false;
			m_entryCacheBar = -1;
			m_entryCacheSnapshot = 0;
			if (!m_runIdIssued) m_runId = Guid.NewGuid().ToString("N").Substring(0, 8);   // CS-3 (kept when issueRunId() made it for this StartCalc)
			m_runIdIssued = false;
			m_runLogged = false;
			m_runEndLogged = false;
			m_traceSymbol = m_traceZone = null;   // re-read on the first CalcBar (chart settings may have changed)
			m_calcThreadId = 0;                   // set by the first CalcBar of this pass (noteCalcThread)
			System.Threading.Volatile.Write(ref m_lastCalcBarTicks, 0L);   // MinValue until the first CalcBar
			m_tick = 0;   // tickSize() re-resolved on first use
			m_orderTick = 0; m_orderTickProfileChecked = false;   // orderTick() re-resolved on first use (rev 1.3 §4.14.2)
			m_instr = null;   // PR-M4: the Data1 profile tick comes from this pass's buildProfiles() only
			m_journal = null;                                   // CS-1: one file per run
			m_journalArms = new Dictionary<string, JournalArm>(StringComparer.Ordinal);
			m_journalWritten = new HashSet<string>(StringComparer.Ordinal);
			m_journalLastBarEntries.Clear();
			// CS-8: one events file per run
			m_eventFile = null;
			m_events.Clear();
			m_eventsSteppedBar = -1;
			//NOTE: Based on real-time history matching the zero index in the bars can change. When real-time history matching is
			//      enabled 0-index is the previous fully formed day and when it is disabled 0-index is the current forming day.

			//force load the data streams up front so we don't get into exception breaks somewhere down the line
			for (int i = 1; i <= MaxDataStream; ++i)
			{
				if (IsExist(i))
				{
					_ = BarsOfData(i);
				}
			}
			buildProfiles();   // M-INSTR PR-M4: enforced (every refusal: Error line, then throw); before the engines (tickSize() reads the Data1 profile tick)
			startEngines();   // lazy engines (§0.1); null unless enabled
			startLevelStudy();   // A2-33 harness (off by default)
			startPortfolio();   // M-PORT publisher (Portfolio Trader only)
			startSizer();   // #159 shared sizer: validation + loud failures (margin row, daily ADV series); nothing unless sizerNeeds was called
			gxResetRun();
			if (flowStepsInCustomSignal) startOrderFlow();   // T-OF1: F-OF (OrderFlowEnabled = false by default: nothing allocated or requested)
		}

		/// <summary>Drop GX-2/GX-3 run state. MC reuses this instance on recalculation. Orders and GxConfig stay; they are created once.</summary>
		private void gxResetRun()
		{
			m_gxUsed = false;
			m_gxStarted = false;
			m_gxArmed = false;
			m_gxPlanLive = false;
			m_gxLong = false;
			m_journalGx = false;
			m_gxQty = 0;
			m_gxEntryOrder = "";
			m_gxPlanEntry = double.NaN;
			m_gxPlanStop = double.NaN;
			m_gxPlanSource = "";
			m_gxExitReason = "";
			m_gxPlacesT1 = false;
			m_gxWroteR = false;
			m_gxT1Sent = false;
			m_gxFullSpent = false;
			m_gxCloseLogged = false;
			m_gxHaveArmNet = false;
			m_gxFillStopLogged = false;
			m_gxZoneWarned = false;
			m_gxFlatWarned = false;
			m_gxFlatByCaptured = false;
			m_gxFlatResolved = false;
			m_gxFlatCalLogged = false;
			m_gxFlatLog = default(ExitSession.FlatByResolvedLog);
			m_gxFlatDays = null;
			m_gxFlatHhmm = 0;
			m_gxFlatByRequest = -1;
			m_gxStopDist = 0;
			m_gxFillStopDl = 0;
			m_gxArmNet = 0;
			m_gxArmTrades = 0;
			m_gxHaveArmTrades = false;
			m_gxUnarmedLogged = false;
			m_gxEmergencyFlat = false;
			m_gxGate.OnFlat();
			m_gx = null;
			m_gxPos = null;
			m_gxMkt = default(ExitMarket);
			GxMinutesToNews = double.NaN;
			if (m_portOn)
			{
				MyPortfolioData[_PortKeys.GxPlanEntry] = double.NaN;
				MyPortfolioData[_PortKeys.GxPlanStop] = double.NaN;
			}
		}

		/// <summary>
		/// Assumes that Bars is a minute bar and that the first bar of the day is the open. The first bar of the day is used to set the
		/// </summary>
		protected override void CalcBar()
		{
			noteCalcThread();   // cached for trace() off the calc thread (StopCalc runs on the UI thread)
			if (flowStepsInCustomSignal) flowPreBar();   // T-OF1: DataLoader-thread messages -> journal on the calc thread
			if (m_instrPending) profilesFirstBar();   // M-INSTR PR-M3/M4: S1 re-check (enforced) + INSTR lines, before the RUN line (profileHash)
			if (m_rowNote != null) emitRegularRowNote();   // SR-7: the regular-session row this run applied (or why it did not), once per run
			if (m_gx != null) gxApplyFlatBy();   // sessions exist on this bar; StartCalc must not resolve flat-by
			// CS-3: one RUN line per run on the first calculated bar (Info level and above)
			if (!m_runLogged)
			{
				m_runLogged = true;
				if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, runLine());
			}
			if (m_portOnLogPending) portOnLine();   // PR-M4: after the RUN line, on the calc thread (real bar date + zone)
			if (m_sizerLinePending != null) { if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, m_sizerLinePending); m_sizerLinePending = null; }   // #159

			//ensure latest account equity is available, this method seems to kick off async internal processes
			//to update interface elements like the Accounts etc, this can be deduced from how the interface looks
			//with callbacks like OnRefreshComplete etc. If you call it right before accessing the account data
			//those accounts would not be set and your results would be incorrect so initially we keep on calling
			//the CalcBar method until we have accounts loaded
			if (Environment.IsAutoTradingMode)
			{
				refreshTradeManagerIfNeeded();

				//force recalculation after a specific interval if account information is not yet loaded from the above ProcessEvents call
				if (m_loadAccounts)
				{
					if (tradingData.Accounts.Items.Length == 0)
					{
						trace(ETraceLevel.Warning, "CalcBar - ProcessEvents failed to load account queuing recalculation.");
						ExecControl.RecalcLastBarAfter(TimeSpan.FromSeconds(DEFAULT_ACCOUNT_RECALC_INTERVAL));
					}
					else
					{
						trace(ETraceLevel.Info, $"CalcBar - Loaded {tradingData.Accounts.Items.Length} accounts from broker.");
						m_loadAccounts = false;
					}
				}
			}

			// FunctionSimple.Value executes _NyseHolidays.CalcBar for this bar; it rebuilds the holiday list on a year change.
			// Must run every bar before isHoliday() is used.
			int _ = m_holidays.Value;

			if (Environment.CalcReason == CalculationReason.Default)
			{
				DateTime dayKey = tradingDayKey(Bars.Time[0]);
				if (dayKey != m_currentDay.Date)
				{
					m_intradayBarCount = 0;
					m_intradayOpen = Bars.Open[0];
					m_intradayClose = Bars.Close[0];
					m_intradayLow = Bars.Low[0];
					m_intradayHigh = Bars.High[0];
					m_intradayVolume = 0.0; // accumulated only on bar close below
					m_currentDay = dayKey;
					m_intradayLowTime = Bars.Time[0];
					m_intradayHighTime = Bars.Time[0];
					m_intradayCloseTime = Bars.Time[0];
					m_intradayOpenTime = Bars.Time[0];
				}
				else
				{
					if (m_intradayLow > Bars.Low[0])
					{
						m_intradayLow = Bars.Low[0];
						m_intradayLowTime = Bars.Time[0];
					}

					if (m_intradayHigh < Bars.High[0])
					{
						m_intradayHighTime = Bars.Time[0];
						m_intradayHigh = Bars.High[0];
					}
				}

				if (Bars.Status == EBarState.Close)
				{
					m_intradayBarCount++;
					m_intradayClose = Bars.Close[0];
					m_intradayCloseTime = Bars.Time[0];
					m_intradayVolume += Bars.Volume[0];
				}
			}

			stepEngines();   // lazy engines (§0.1): no-op unless enabled
			if (m_levelStudy != null) stepLevelStudy();
			if (m_levelStudy != null && m_dvp != null) dvpLevelStudyStep();   // M-DVP DV-12 A2-33 hook: after BeginSession of the new session
			if (m_levelStudy != null && m_fib != null) fibLevelStudyStep();   // G0-F §10.3 A2-33 hook (same rule as DV-12.1)
			if (m_portOn) portfolioBar();   // M-PORT: position/equity keys; the derived strategy arms after base.CalcBar()

			// skip log: write yesterday's skip summary on the first bar of a new trading day, not only when the next skip or RUN-END arrives
			if (Bars.Status == EBarState.Close && traceOn(ETraceLevel.Info)) { flushSkipDay(); flushFilterDay(); }
			// RB-29: a derived last-bar flatten (EP LBOC) must run before journalScan and RUN-END, otherwise MCJournal omits the trade
			if (Bars.Status == EBarState.Close && Bars.LastBarOnChart && !Environment.IsRealTimeCalc)
				onLastHistoricalClose();
			// CS-1: journal closed trades once per closed bar (only at ETraceLevel.Journal and above)
			if (Bars.Status == EBarState.Close && traceOn(ETraceLevel.Journal))
				journalScan();
			signalEventsStep();   // CS-8 (no pending events unless logSignal was called at Journal level)

			// CS-3: RUN-END once, on the last historical bar (end of the backtest data range)
			if (!m_runEndLogged && Bars.LastBarOnChart && Bars.Status == EBarState.Close)
			{
				m_runEndLogged = true;
				flushSkipLog();   // skip log: the last day and the run total, before RUN-END
				finishLevelStudy();
				dvpFinish();   // DV-11.3 DVP RUN lines (PR-D9: virtual, a host may write its summary first)
				flushFilterTally();   // RB-43/diag: the filter summary of the last day and the run total, just before RUN-END (StopCalc is not reached at the end of a backtest)
				if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, $"RUN-END id({RunId}) lastBar({Bars.Time[0]:yyyy-MM-dd HH:mm:ss}) barNumber({Bars.FullSymbolData.Current}) realTime({Environment.IsRealTimeCalc})");
			}
			if (flowStepsInCustomSignal) flowPostBar();   // T-OF1 §A.2 item 5: LAST statement (the McBidAsk recalc unwinds: P-RC4)
		}

		/// <summary>
		/// CS-3: RUN line - run id, build tag, strategy type, symbol, resolution, first calculated bar and every [Input] value
		/// (reflection over public instance properties carrying the typed [Input] attribute, InputAttribute, sorted by name).
		/// </summary>
		private const string EVENT_JOURNAL_COLS = "evtDayTier,evtMinSince";   // M-EVENT CS-1 extra columns (enabled only)
		private const string GX_JOURNAL_COLS = "equityAtEntry,plannedRiskDollars,plannedRiskPct,plannedRiskPctPeak,maeTradeDollars,maeOpenDollars,actualRiskPct,actualToPlanned,realizedPnlPct,maeScope,addCount,gxExitReason,rOrig,gxPackage,riskFlag,t1Skipped,t1PlanSource";

		protected string runLine()
		{
			IInstrumentSettings info = Bars.Info;
			return $"RUN id({RunId}) build({BuildTag}) strategy({this.GetType().Name}) symbol({info.Name}) category({info.Category}) " +
				$"resolution({info.Resolution.ChartType} {info.Resolution.Type} {info.Resolution.Size}) timeZone({info.TimeZone}) " +
				$"firstBar({Bars.Time[0]:yyyy-MM-dd HH:mm:ss}) barNumber({Bars.FullSymbolData.Current}) app({Environment.ApplicationCode}) " +
				$"inputs[{inputSnapshot()}]" + (m_event != null ? $" event[{EventConfig.Canon()}] journalSchema(CS-1+{EVENT_JOURNAL_COLS})" : "") +
				(m_instr != null ? m_instr.RunSuffix() : "");   // M-INSTR PR-M3: profileHash per stream, outside every configHash (rev-3 Q7)
		}

		/// <summary>CS-3: "Name=value; ..." for every [Input] property of the concrete strategy, invariant culture.</summary>
		protected string inputSnapshot()
		{
			var sb = new StringBuilder();
			System.Reflection.PropertyInfo[] props = this.GetType().GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
			Array.Sort(props, (a, b) => string.CompareOrdinal(a.Name, b.Name));
			string last = null;
			foreach (System.Reflection.PropertyInfo p in props)
			{
				if (p.Name == last || !p.CanRead || p.GetIndexParameters().Length != 0 || !isInputProperty(p)) continue;
				last = p.Name;
				object value;
				try { value = p.GetValue(this, null); }
				catch (Exception e) { value = "<" + e.GetType().Name + ">"; }
				if (sb.Length > 0) sb.Append("; ");
				sb.Append(p.Name).Append('=').Append(Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture));
			}
			return sb.ToString();
		}

		// Typed: InputAttribute is the class behind [Input] (this file uses [Input]; the RUN line's inputs[...] on Ettienne's runs
		// showed the old name match found it). Attribute.IsDefined honours inherit for properties (PropertyInfo.IsDefined ignores
		// it), so overridden inputs are still found.
		private static bool isInputProperty(System.Reflection.PropertyInfo p)
		{
			return Attribute.IsDefined(p, typeof(InputAttribute), true);
		}

		/// <summary>
		/// Minimum price move of Data1 (VPB-20, moved from _VolumeProfileBase by CS-1). Resolved once per StartCalc, lazily.
		/// </summary>
		protected double tickSize()
		{
			if (m_tick <= 0) m_tick = resolveTick();
			return m_tick;
		}

		/// <summary>
		/// GX spec rev 1.3 §4.14.2 item 1: the tick for order prices, always Bars.Info.MinMove / PriceScale (tickFromMinMove), never the profile tick.
		/// Resolved once per StartCalc, lazily: an unusable tick is the Error line and a throw (as resolveTick); TickGrid.Validate caches the decimal
		/// places and logs the one non-decimal-tick Warning; when buildProfiles() built a Data1 profile whose tick differs, one Warning names both.
		/// The same code for every asset class: no symbol category or tick table is read here (BigPointValue only converts to dollars).
		/// </summary>
		protected double orderTick()
		{
			if (!(m_orderTick > 0))
			{
				double t = minMoveTick();
				var lines = new List<string>();
				try { TickGrid.Validate(t, lines); }
				catch (InvalidOperationException)
				{
					foreach (string l in lines) traceAlways(ETraceLevel.Error, null, l);
					throw;
				}
				foreach (string l in lines) if (traceOn(ETraceLevel.Warning)) traceAlways(ETraceLevel.Warning, null, l);
				m_orderTick = t;
			}
			if (!m_orderTickProfileChecked && m_instr != null)
			{
				m_orderTickProfileChecked = true;
				InstrumentProfile p1 = InstrumentProfileOf(1);
				if (p1 != null && p1.tick > 0 && p1.tick != m_orderTick && traceOn(ETraceLevel.Warning))
					traceAlways(ETraceLevel.Warning, null, TickGrid.ProfileTickText(p1.tick, m_orderTick));
			}
			return m_orderTick;
		}

		/// <summary>GX spec rev 1.3 §4.14.3: px on the order-price tick grid (orderTick()) in the role's direction. A |q| &gt; 1e13 price writes its
		/// Error line (traceAlways) before the throw.</summary>
		protected double roundPx(EPriceRole role, bool longSide, double px)
		{
			double t = orderTick();
			try { return TickGrid.Round(role, longSide, px, t); }
			catch (InvalidOperationException ex) { traceAlways(ETraceLevel.Error, null, ex.Message); throw; }
		}

		/// <summary>The §4.14.7 startup CFG fields " tick(t) tickDp(d)" for the order-price tick.</summary>
		protected string tickCfgFields() { return TickGrid.CfgFields(orderTick()); }

		/// <summary>
		/// M-INSTR F4 (spec R6) + PR-M4 (§11.1 item 4): the Data1 profile tick when buildProfiles() built one (the preset's exact tick
		/// after the cross-check, else the detected MinMove / PriceScale), so engines and the profile use the same tick. Without a
		/// profile (InstrumentConfig.enabled false, or before buildProfiles ran in this StartCalc): Bars.Info.MinMove / PriceScale, strict
		/// (tickFromMinMove). No silent fallback: a tick that cannot be resolved (or a Bars.Info that cannot be read) is written as an
		/// Error line (traceAlways: one File.AppendAllText, whatever TraceLevel is) and then thrown.
		/// </summary>
		private double resolveTick()
		{
			InstrumentProfile p1 = InstrumentProfileOf(1);
			if (p1 != null && p1.tick > 0 && !double.IsInfinity(p1.tick)) return p1.tick;   // Build refuses any other tick ('tick' / mismatch:tick)
			return minMoveTick();
		}

		/// <summary>Bars.Info.MinMove / PriceScale (tickFromMinMove), strict: an unresolved tick or a failing Bars.Info read is the Error line, then a throw.</summary>
		private double minMoveTick()
		{
			double mm = double.NaN, ps = double.NaN;
			string name = null;
			try
			{
				mm = Bars.Info.MinMove;
				ps = Bars.Info.PriceScale;
				name = Bars.Info.Name;   // inside the try: a failing read still gets the Error line below before the throw
			}
			catch (Exception ex)
			{
				string readError = tickError(name, mm, ps) + " Reading Bars.Info failed: " + ex.GetType().Name + ": " + ex.Message;
				traceAlways(ETraceLevel.Error, name, readError);
				throw new InvalidOperationException(readError, ex);
			}
			double t = tickFromMinMove(mm, ps);
			if (t > 0) return t;
			string error = tickError(name, mm, ps);
			traceAlways(ETraceLevel.Error, name, error);
			throw new InvalidOperationException(error);
		}

		// ---- M-INSTR PR-M3 (spec §4.2, §4.5, §6.1, §6.2, §11 row 7): buildProfiles() + SessionReader + INSTR line ----

		/// <summary>M-INSTR §5.3: instrument profile settings (protected, no [Input]s). enabled = false is the off switch since refusals are
		/// enforced (PR-M4): it skips buildProfiles() (no INSTR lines, no refusals, no profileHash on RUN; tickSize() then reads
		/// MinMove / PriceScale strictly). profileHash is outside every configHash (rev-3 Q7).</summary>
		protected InstrumentConfig InstrumentConfig { get; } = new InstrumentConfig();

		private InstrumentStreams m_instr;   // null until buildProfiles() ran in this StartCalc, or when InstrumentConfig.enabled is false
		private bool m_instrPending;         // first-CalcBar session re-check still to do

		/// <summary>Profile of data stream ds built by buildProfiles() (null = absent stream or InstrumentConfig.enabled false; a refusal
		/// throws, PR-M4). tickSize() reads the Data1 tick from it (PR-M4); no other engine reads it yet (engines move to profiles from PR-M4 on; they never read Bars.Info / Bars.Sessions for these facts).</summary>
		protected InstrumentProfile InstrumentProfileOf(int ds) { return m_instr == null ? null : m_instr.Profile(ds); }

		/// <summary>
		/// §6.2 StartCalc part: for every existing stream, typed reads (ClassOf(Info.Category), InstrumentMcFields.Read) and the
		/// SessionReader StartCalc read, then InstrumentProfile.Build. ENFORCED (PR-M4, §11.1 item 1): every refusal, an unmapped
		/// ESymbolCategory ('class', item 2) and a failing typed or session read write the Error line (traceAlways) and throw.
		/// </summary>
		private void buildProfiles()
		{
			m_instr = null;
			m_instrPending = false;
			if (!InstrumentConfig.enabled)
			{
				if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, "INSTR off (InstrumentConfig.enabled = false): no profiles, no cross-checks");
				return;
			}
			var streams = new InstrumentStreams(MaxDataStream);
			Action<string> warn = engineSink(ETraceLevel.Warning);
			for (int ds = 1; ds <= MaxDataStream && ds < streams.Length; ds++)
			{
				if (!IsExist(ds)) continue;
				IInstrument b = BarsOfData(ds);
				string name = null, sessionName = null;
				Action<string> err = msg => traceAlways(ETraceLevel.Error, name, msg);
				IInstrumentSettings info;
				ESymbolCategory category;
				try { info = b.Info; name = info.Name; sessionName = info.SessionName; category = info.Category; }
				catch (Exception ex) { throw instrReadFailed(ds, name, "Bars.Info", ex); }
				EAssetClass cls;
				try { cls = ClassOf(category); }
				catch (InvalidOperationException ex)
				{
					// PR-M4 (§11.1 item 2): an unmapped ESymbolCategory is the 'class' refusal: Error line, then throw (as classOfData1)
					throw InstrumentError.Fail(err, new InstrumentSubject("INSTR", name, EAssetClass.Unsupported, "", sessionName), InstrumentReason.Class, ex.Message,
						"use a Future, Stock, SpotFx, Crypto or Index symbol");
				}
				InstrumentProfile.Inputs inputs;
				try { inputs = InstrumentMcFields.Read(info, cls); }
				catch (Exception ex) { throw instrReadFailed(ds, name, "Bars.Info.ASymbolInfo2", ex); }
				// PR-M4 (D2, §6.1): strict zones for the exchange-time profileHash (null = unresolved: Build refuses tz:bar / tz:exchange)
				try
				{
					inputs.barZoneSetting = $"{info.TimeZone}";   // refusal detail only (log)
					inputs.exchangeZoneId = exchangeTimeZoneId(info.Exchange);
					inputs.exchangeZone = inputs.exchangeZoneId == null ? null : findTzStrict(inputs.exchangeZoneId);
					inputs.barZone = strictBarTimeZone(info);
				}
				catch (Exception ex) { throw instrReadFailed(ds, name, "Bars.Info.TimeZone / Exchange", ex); }
				_MtfMath.Session[] startCalc;
				try { startCalc = SessionReader.Read(b); }
				catch (Exception ex) { throw instrReadFailed(ds, name, "sessions at StartCalc", ex); }
				streams.Start(ds, inputs, startCalc, InstrumentConfig, err, warn);   // a refusal writes its Error line and throws
			}
			m_instr = streams;
			m_instrPending = true;
		}

		/// <summary>§4.5 / §6.1 first CalcBar: SessionReader re-read of every started stream (all streams are loaded when the strategy
		/// calculates its first bar, as the PR-M0 dump runs showed), S1 re-check (sessions:none / sessions:changed throw after their Error
		/// line) and one INSTR line per stream at Info.</summary>
		private void profilesFirstBar()
		{
			m_instrPending = false;
			if (m_instr == null) return;
			Action<string> info = engineSink(ETraceLevel.Info);
			for (int ds = 1; ds < m_instr.Length && ds <= MaxDataStream; ds++)
			{
				if (!m_instr.Pending(ds)) continue;
				IInstrument b = BarsOfData(ds);
				_MtfMath.Session[] firstBar;
				try { firstBar = SessionReader.Read(b); }
				catch (Exception ex) { throw instrReadFailed(ds, null, "sessions on the first bar", ex); }
				DateTime firstBarTime;   // PR-M4 (D2): week of the bar zone → exchange zone session conversion
				try { firstBarTime = b.Time[0]; }
				catch (Exception ex) { throw instrReadFailed(ds, null, "the first bar time", ex); }
				// log labels only (R1); each read on its own so one failure does not blank the others
				IInstrumentSettings si = null; string symbol = null, cat, bvo, tz, infoErr = "unavailable(null)";
				try { si = b.Info; } catch (Exception ex) { si = null; infoErr = unavailable(ex); }
				if (si == null) cat = bvo = tz = infoErr;
				else
				{
					try { symbol = si.Name; } catch (Exception) { symbol = null; }
					try { cat = $"{si.Category}"; } catch (Exception ex) { cat = unavailable(ex); }
					try { bvo = $"{si.BVO}"; } catch (Exception ex) { bvo = unavailable(ex); }
					tz = instrZoneLabel(si);
				}
				string line = m_instr.FirstBar(ds, firstBar, firstBarTime, cat, tz, bvo, msg => traceAlways(ETraceLevel.Error, symbol, msg));
				if (line != null && info != null) info(line);
			}
		}

		/// <summary>PR-M4: a failing typed / session read in buildProfiles() or the first-bar re-check (was a log-only Warning in M3):
		/// Error line (traceAlways), then the returned exception is thrown by the caller.</summary>
		private InvalidOperationException instrReadFailed(int ds, string name, string what, Exception ex)
		{
			string ds_ = ds.ToString(CultureInfo.InvariantCulture);
			string msg = "M-INSTR: INSTR ds(" + ds_ + ") reading Data" + ds_ + " " + what + (name == null ? "" : " of " + name) + " failed (" + ex.GetType().Name + ": " + ex.Message + ").";
			traceAlways(ETraceLevel.Error, name, msg);
			return new InvalidOperationException(msg, ex);
		}

		/// <summary>INSTR tz(...) label: the chart setting and the zone it resolves to, e.g. "Exchange→Central Standard Time" (log only).</summary>
		private string instrZoneLabel(IInstrumentSettings info)
		{
			string setting, zone;
			try { setting = $"{info.TimeZone}"; } catch (Exception ex) { setting = unavailable(ex); }
			// "unresolved" stays on purpose: this is a second, log-only read on the first bar. Build already refused tz:bar for a null
			// zone at StartCalc, so it is not expected; it keeps the label from throwing if MC answers differently the second time.
			try { TimeZoneInfo z = strictBarTimeZone(info); zone = z != null ? z.Id : "unresolved"; } catch (Exception ex) { zone = unavailable(ex); }
			return setting + "→" + zone;
		}

		/// <summary>INSTR label for a read that threw: "unavailable(&lt;ExceptionType&gt;)" (log only).</summary>
		private static string unavailable(Exception ex) { return "unavailable(" + (ex == null ? "?" : ex.GetType().Name) + ")"; }

		// <instr-host-core> M-INSTR PR-M1b. MC-free apart from the typed ESymbolCategory: tests/OrderFlowTests/gen.sh compiles this
		// region against a mirror of ESymbolCategory (spec §4.1 values). EAssetClass is the top-level PowerLanguage.Function.EAssetClass of
		// _InstrumentProfile.Function.CS since PR-M2 (gen.sh extracts its <instr-asset-class> region next to this one). ClassOf stays here
		// (the host switch, MI-T1) and is wired by buildProfiles() in PR-M3.

		/// <summary>M-INSTR F2: futures = ESymbolCategory.Future or ESymbolCategory.FutureRolover (typed; _McApiDump3 lists FutureRolover = 18).
		/// Used by the DAILY roll-offset warning, the RollDetection Off warning, the roll Globex key and _VolumeProfileBase's Build Volume On check.</summary>
		protected static bool isFuturesCategory(ESymbolCategory category)
		{
			return category == ESymbolCategory.Future || category == ESymbolCategory.FutureRolover;
		}

		/// <summary>
		/// M-INSTR §4.2: exhaustive typed classification. Every ESymbolCategory member is listed by name; a value added in a later MC build
		/// throws (formatting the int is a log, not a parse).
		/// </summary>
		protected static EAssetClass ClassOf(ESymbolCategory c)
		{
			switch (c)
			{
				case ESymbolCategory.Future: case ESymbolCategory.FutureRolover: return EAssetClass.Future;
				case ESymbolCategory.Stock: return EAssetClass.Stock;      // ETF = Stock (rev-3 Q1)
				case ESymbolCategory.Forex: return EAssetClass.SpotFx;
				case ESymbolCategory.Crypto: return EAssetClass.Crypto;
				case ESymbolCategory.Index: return EAssetClass.Index;
				case ESymbolCategory.FutureOption: case ESymbolCategory.StockOption: case ESymbolCategory.CurrOption:
				case ESymbolCategory.IndexOption: case ESymbolCategory.MutualFund: case ESymbolCategory.MoneyMarketFund:
				case ESymbolCategory.Cash: case ESymbolCategory.Bond: case ESymbolCategory.Spread: case ESymbolCategory.CPCSymbol:
				case ESymbolCategory.Composites: case ESymbolCategory.FutureRoot: case ESymbolCategory.FutureOptionRoot:
				case ESymbolCategory.StockOptionRoot: case ESymbolCategory.Commodity: case ESymbolCategory.Warrant:
				case ESymbolCategory.None: return EAssetClass.Unsupported;
				default: throw new InvalidOperationException("M-INSTR: unmapped ESymbolCategory " + ((int)c).ToString(CultureInfo.InvariantCulture)
					+ " (not in spec §4.1); update ClassOf (§4.2) for this MC build.");
			}
		}

		/// <summary>
		/// CS-6 under ETradingDayRoll.Auto, by asset class: SpotFx = date of (New York time + 7h), i.e. the 17:00 NY roll; Crypto = UTC date;
		/// anything else = bar date. toZone = the host's ToZone(barTime, tzId). Same result as main's Category-name test for every category.
		/// </summary>
		protected static DateTime autoTradingDayOf(EAssetClass assetClass, DateTime barTime, Func<DateTime, string, DateTime> toZone)
		{
			switch (assetClass)
			{
				case EAssetClass.SpotFx: return toZone(barTime, "Eastern Standard Time").AddHours(7).Date;
				case EAssetClass.Crypto: return toZone(barTime, "UTC").Date;
				default: return barTime.Date;
			}
		}

		/// <summary>M-INSTR F4 + PR-M4 (§11.1 item 4): tick = MinMove / PriceScale when PriceScale &gt; 0 and the ratio is finite and &gt; 0;
		/// anything else is NaN = unresolved (resolveTick: Error line, then throw). Same rule as the profile's 'tick' refusal
		/// (InstrumentChecks.Tick): the PriceScale == 0 → MinMove path and Math.Abs of a negative ratio (silent fallbacks) are gone.</summary>
		protected static double tickFromMinMove(double minMove, double priceScale)
		{
			if (!(priceScale > 0) || double.IsInfinity(priceScale)) return double.NaN;
			double t = minMove / priceScale;   // NaN / 0 / negative / Infinity (bad MinMove, underflow) = unresolved
			return t > 0 && !double.IsInfinity(t) ? t : double.NaN;
		}

		/// <summary>M-INSTR F4: the Error / exception text for an unresolved tick (doubles formatted invariant, R10).</summary>
		protected static string tickError(string symbol, double minMove, double priceScale)
		{
			return "M-INSTR F4: no usable tick size for " + (string.IsNullOrEmpty(symbol) ? "Data1" : symbol)
				+ " (Bars.Info.MinMove = " + minMove.ToString("R", CultureInfo.InvariantCulture)
				+ ", PriceScale = " + priceScale.ToString("R", CultureInfo.InvariantCulture)
				+ "). There is no 0.01 fallback: set Min Movement / Price Scale for the symbol in QuoteManager.";
		}

		/// <summary>PR-M4 (review nit 5): Windows zone id of an exchange's Exchange-time bars, or null when unknown. The exchange name as
		/// the feed reports it is split into tokens (letters/digits; any other character separates) and a token must equal one of the
		/// names below exactly (case-insensitive); the first matching token wins. No substring match: "NYSEARCA" or "CMEX" are unknown
		/// (tz:exchange / the resolveBarTimeZone exception) until they are added here or in an exchangeTimeZoneId override.</summary>
		protected static string exchangeZoneIdOf(string exchange)
		{
			if (string.IsNullOrWhiteSpace(exchange)) return null;
			var tok = new System.Text.StringBuilder();
			string e = exchange.ToUpperInvariant();
			for (int i = 0; i <= e.Length; i++)
			{
				if (i < e.Length && char.IsLetterOrDigit(e[i])) { tok.Append(e[i]); continue; }
				if (tok.Length == 0) continue;
				string id = exchangeTokenZoneId(tok.ToString());
				if (id != null) return id;
				tok.Clear();
			}
			return null;
		}
		private static string exchangeTokenZoneId(string token)
		{
			switch (token)
			{
				// Chicago clock: CME Group lists CME, CBOT, NYMEX and COMEX hours in Central Time
				// (cmegroup.com/trading-hours.html, "U.S. Central Time unless otherwise stated").
				case "CME": case "XCME": case "GLOBEX": case "CBOT": case "ECBOT": case "CBT": case "XCBT": case "CBOE":
				case "NYMEX": case "COMEX": case "XNYM": case "XCEC":
					return "Central Standard Time";
				// New York cash equities
				case "NYSE": case "NASDAQ": case "ARCA":
					return "Eastern Standard Time";
				default:
					return null;
			}
		}
		// </instr-host-core>

		// ---- CS-1: per-trade journal (gap-only) ----

		/// <summary>True when the per-trade journal is on (TraceLevel Journal, Verbose or Debug).</summary>
		protected bool journalOn() { return traceOn(ETraceLevel.Journal); }

		/// <summary>
		/// CS-1: record what the strategy knows at order send for the entry order named <paramref name="entryOrderName"/>
		/// (exact name match when the trade is written). Call it next to Send(); a later call for the same name replaces it.
		/// Cheap no-op when the journal is off. Context values are written as key=value pairs separated by '|'.
		/// </summary>
		protected void journalArm(string entryOrderName, double plannedEntry, double initialStop, double target, IDictionary<string, string> context = null)
		{
			if (!journalOn() || string.IsNullOrEmpty(entryOrderName) || m_journalArms == null) return;
			string ctx = "";
			if (context != null && context.Count > 0)
			{
				var sb = new StringBuilder();
				foreach (KeyValuePair<string, string> kv in context)
				{
					if (sb.Length > 0) sb.Append('|');
					sb.Append(kv.Key).Append('=').Append(kv.Value);
				}
				ctx = sb.ToString();
			}
			m_journalArms[entryOrderName] = new JournalArm { tag = entryOrderName, plannedEntry = plannedEntry, initialStop = initialStop, target = target, context = ctx };
		}

		/// <summary>
		/// Called on the last historical close, before journalScan and RUN-END, so a last-bar flatten can be sent and
		/// journaled (EP RB-29 LBOC used to run after base.CalcBar's RUN-END, and MCJournal omitted that trade).
		/// StopCalc is not reached at the end of a backtest, so this is the last chance to write the row.
		/// </summary>
		protected virtual void onLastHistoricalClose() { }

		// Entry identities already written as a last-bar flatten (synthetic, when MarketThisBar has not yet appeared in ClosedTrades).
		private readonly System.Collections.Generic.HashSet<string> m_journalLastBarEntries = new System.Collections.Generic.HashSet<string>();

		/// <summary>
		/// After a last-bar flatten Send, write the still-open trades to MCJournal at this close. MarketThisBar fills are
		/// often not in Positions.ClosedTrades until after CalcBar returns, and there is no later bar or StopCalc to scan.
		/// A later journalScan of the same entry (if StopCalc does run) is de-duplicated.
		/// </summary>
		protected void journalLastBarExit(string exitName)
		{
			if (!traceOn(ETraceLevel.Journal) || m_journalWritten == null) return;
			journalScan();
			IMarketPosition pos = CurrentPosition;
			if (pos == null || pos.OpenTrades == null || pos.OpenTrades.Count == 0) return;
			int tradeCount = (pos.ClosedTrades == null ? 0 : pos.ClosedTrades.Count) + pos.OpenTrades.Count;
			double bpv = Bars.Info.BigPointValue;
			DateTime exitTime = Bars.Time[0];
			double exitPrice = Bars.Close[0];
			int exitBar = Bars.FullSymbolData.Current;
			foreach (var t in pos.OpenTrades)
			{
				if (t == null || t.EntryOrder == null) continue;
				string entryKey = t.EntryOrder.Name + "\u001f" + t.EntryOrder.BarNumber + "\u001f" + t.EntryOrder.Time.Ticks + "\u001f" + t.EntryOrder.Contracts;
				if (!m_journalLastBarEntries.Add(entryKey)) continue;
				int qty = t.EntryOrder.Contracts;
				double profit = t.Profit;
				if (profit == 0.0 && bpv > 0 && qty != 0)
					profit = (t.IsLong ? exitPrice - t.EntryOrder.Price : t.EntryOrder.Price - exitPrice) * bpv * qty;
				journalWriteTrade(pos, t.IsLong, t.EntryOrder.Name, t.EntryOrder.Time, t.EntryOrder.Price, t.EntryOrder.BarNumber,
					exitName, exitTime, exitPrice, exitBar, qty, profit, t.CommissionValue, tradeCount);
				m_journalWritten.Add(t.EntryOrder.Name + "\u001f" + t.EntryOrder.BarNumber + "\u001f" + t.EntryOrder.Time.Ticks + "\u001f" +
					exitName + "\u001f" + exitBar + "\u001f" + exitTime.Ticks + "\u001f" + qty);
			}
		}

		// Positions[0] is the current position; [1].. are earlier ones. Scanning the newest three on every closed bar and
		// de-duplicating by trade identity does not depend on whether a flat CurrentPosition is the closed one or a new empty one.
		private void journalScan()
		{
			if (m_journalWritten == null) return;
			int n = Math.Min(Positions.Count, 3);
			for (int i = n - 1; i >= 0; i--)
			{
				IMarketPosition pos = Positions[i];
				if (pos == null || pos.ClosedTrades == null || pos.ClosedTrades.Count == 0) continue;
				if (pos.OpenTrades != null && pos.OpenTrades.Count > 0) continue;   // write a position once it is flat (scale-outs included)
				int tradeCount = pos.ClosedTrades.Count;
				foreach (var t in pos.ClosedTrades)
				{
					if (t == null || t.EntryOrder == null || t.ExitOrder == null) continue;
					string key = t.EntryOrder.Name + "\u001f" + t.EntryOrder.BarNumber + "\u001f" + t.EntryOrder.Time.Ticks + "\u001f" +
						t.ExitOrder.Name + "\u001f" + t.ExitOrder.BarNumber + "\u001f" + t.ExitOrder.Time.Ticks + "\u001f" + t.ExitOrder.Contracts;
					if (!m_journalWritten.Add(key)) continue;
					string entryKey = t.EntryOrder.Name + "\u001f" + t.EntryOrder.BarNumber + "\u001f" + t.EntryOrder.Time.Ticks + "\u001f" + t.ExitOrder.Contracts;
					if (m_journalLastBarEntries.Contains(entryKey)) continue;
					journalWriteTrade(pos, t.IsLong, t.EntryOrder.Name, t.EntryOrder.Time, t.EntryOrder.Price, t.EntryOrder.BarNumber,
						t.ExitOrder.Name, t.ExitOrder.Time, t.ExitOrder.Price, t.ExitOrder.BarNumber, t.ExitOrder.Contracts,
						t.Profit, t.CommissionValue, tradeCount);
				}
			}
		}

		private void journalWriteTrade(IMarketPosition pos, bool isLong, string entryName, DateTime entryTime, double entryPrice, int entryBar,
			string exitName, DateTime exitTime, double exitPrice, int exitBar, int qty, double profit, double commission, int tradesInPosition)
		{
			System.Globalization.CultureInfo ic = System.Globalization.CultureInfo.InvariantCulture;
			double bpv = Bars.Info.BigPointValue;
			double tick = tickSize();
			if (m_journalGx && m_journalArms != null && m_gxPos != null && !double.IsNaN(m_gxPlanEntry) && !m_journalArms.ContainsKey(entryName ?? ""))
				m_journalArms[entryName ?? ""] = new JournalArm { tag = entryName ?? "", plannedEntry = m_gxPlanEntry, initialStop = m_gxPlanStop, target = double.NaN, context = "" };
			JournalArm arm;
			bool armed = m_journalArms.TryGetValue(entryName ?? "", out arm);

			// What MC lacks: initial risk from the armed stop, R, excursions in ticks/R, planned-vs-fill.
			double riskPerUnit = armed ? Math.Abs(entryPrice - arm.initialStop) : double.NaN;
			double riskDollars = armed && bpv > 0 ? riskPerUnit * bpv * qty : double.NaN;
			double rMultiple = riskDollars > 0 ? profit / riskDollars : double.NaN;
			double slipTicks = armed && tick > 0 ? (isLong ? entryPrice - arm.plannedEntry : arm.plannedEntry - entryPrice) / tick : double.NaN;   // > 0 = adverse

			// MC exposes run-up/drawdown per position, not per trade: with several trades in one position the excursion is the position's.
			double mfeDollars = Math.Abs(pos.MaxRunUp);
			double maeDollars = -Math.Abs(pos.MaxDrawDown);
			double perTick = bpv > 0 && tick > 0 && qty > 0 ? bpv * tick * qty : double.NaN;
			double mfeTicks = mfeDollars / perTick, maeTicks = maeDollars / perTick;
			double mfeR = riskDollars > 0 ? mfeDollars / riskDollars : double.NaN;
			double maeR = riskDollars > 0 ? maeDollars / riskDollars : double.NaN;
			string scope = tradesInPosition > 1 ? "position(" + tradesInPosition + " trades)" : "trade";

			var sb = new StringBuilder();
			Action<string> col = s => { if (sb.Length > 0) sb.Append(','); sb.Append(csvField(s)); };
			Func<double, string> num = v => double.IsNaN(v) || double.IsInfinity(v) ? "" : v.ToString("0.########", ic);
			col(RunId); col(this.GetType().Name); col(Bars.Info.Name); col(armed ? arm.tag : entryName); col(isLong ? "Long" : "Short");
			col(qty.ToString(ic));
			col(entryTime.ToString("yyyy-MM-dd HH:mm:ss", ic)); col(num(entryPrice));
			col(exitTime.ToString("yyyy-MM-dd HH:mm:ss", ic)); col(num(exitPrice)); col(exitName);
			col((exitBar - entryBar).ToString(ic));
			col(num(profit)); col(num(commission)); col(armed ? "1" : "0");
			col(armed ? num(arm.plannedEntry) : ""); col(num(slipTicks)); col(armed ? num(arm.initialStop) : ""); col(armed ? num(arm.target) : "");
			col(num(riskPerUnit)); col(num(tick > 0 ? riskPerUnit / tick : double.NaN)); col(num(riskDollars)); col(num(rMultiple));
			col(num(mfeDollars)); col(num(maeDollars)); col(num(mfeTicks)); col(num(maeTicks)); col(num(mfeR)); col(num(maeR));
			col(scope); col(armed ? arm.context : "");
			if (m_event != null)
			{
				// M-EVENT CS-1 extra columns (only when enabled): the entry trading day's tier (as-of its session open) and the
				// minutes since the last macro event (EventConfig.minTier) at entry.
				DateTime entryUtc = eventUtc(entryTime);
				col(((int)m_event.Classify(m_event.TradingDayOf(entryUtc)).maxTier).ToString(ic));
				col(num(m_event.MinutesSinceAt(entryUtc, EventConfig.minTier)));
			}

			try
			{
				if (m_journal == null)
				{
					m_journalGx = m_gxUsed || m_gxPlanLive;
					string header = TradeJournal.HEADER;
					if (m_event != null) header += "," + EVENT_JOURNAL_COLS;
					if (m_journalGx) header += "," + GX_JOURNAL_COLS;
					m_journal = new TradeJournal(RunId, "MCJournal_", header, Output);
					trace(ETraceLevel.Journal, $"JOURNAL file({m_journal.Path_})");
				}
				if (m_journalGx) gxAppendJournal(sb, exitPrice, bpv, profit, exitName);
				m_journal.Write(sb.ToString());
			}
			catch (Exception e)
			{
				trace(ETraceLevel.Warning, $"JOURNAL write failed - {e.Message}");
			}
		}

		private static string csvField(string s)
		{
			if (string.IsNullOrEmpty(s)) return "";
			if (s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0) return s;
			return "\"" + s.Replace("\"", "\"\"") + "\"";
		}

		// ---- CS-3: input validation helpers (moved from _VolumeProfileBase; generic parameter hygiene) ----
		protected static void requireUnitInterval(string name, double value)
		{
			if (value < 0.0 || value > 1.0)
				throw new ArgumentException(name + " must be between 0.0 and 1.0.");
		}

		protected static void requireAtLeast(string name, int value, int min)
		{
			if (value < min)
				throw new ArgumentException(name + " must be " + min + " or greater.");
		}

		protected static void requireNonNegative(string name, double value)
		{
			if (value < 0.0)
				throw new ArgumentException(name + " must be 0.0 or greater.");
		}

		protected static void requireNonNegative(string name, int value)
		{
			if (value < 0)
				throw new ArgumentException(name + " must be 0 or greater.");
		}

		protected void requireDataStream(string name, int stream)
		{
			if (stream < 1)
				throw new ArgumentException(name + " must be a chart data stream index >= 1 (1 = Data1, 2 = Data2, …).");
			if (MaxDataStream >= 1 && stream > MaxDataStream)
				throw new ArgumentException(name + " = " + stream + " is not on this chart (MaxDataStream = " + MaxDataStream + ").");
		}

		/// <summary>
		/// Trading-day key for a bar. Equities: calendar date. Futures override with GlobexDate.
		/// </summary>
		protected virtual DateTime tradingDayKey(DateTime barTime)
		{
			if (TradingDayRoll == ETradingDayRoll.Auto) return autoTradingDay(barTime, classOfData1());   // CS-6, M-INSTR L2462: typed
			return barTime.Date;
		}

		/// <summary>M-INSTR §4.2: ClassOf(Bars.Info.Category); a category ClassOf does not map, or a failing Bars.Info.Category read, writes an
		/// Error line (traceAlways), then throws.</summary>
		private EAssetClass classOfData1()
		{
			ESymbolCategory category;
			try { category = Bars.Info.Category; }   // M-INSTR #91 review: the MC read is inside a try too, so its failure also gets the Error line
			catch (Exception ex)
			{
				string readError = "M-INSTR: reading Bars.Info.Category failed (" + ex.GetType().Name + ": " + ex.Message + "); the trading day under TradingDayRoll Auto needs the Data1 symbol category.";
				traceAlways(ETraceLevel.Error, null, readError);
				throw new InvalidOperationException(readError, ex);
			}
			try { return ClassOf(category); }
			catch (InvalidOperationException ex)
			{
				traceAlways(ETraceLevel.Error, null, ex.Message);
				throw;
			}
		}

		/// <summary>Unscaled equity base for logs only (account equity in auto-trade, otherwise InitialCapital + net profit).
		/// Do not use for sizing. In Portfolio Trader, equityAvailable() with no argument multiplies this base by
		/// Portfolio.MaxRiskEquityPerPosPercent/100, so a skip log of that value is not the real equity base.</summary>
		protected double equityBase()
		{
			double equity = 0.0d;
			if (Environment.IsAutoTradingMode)
			{
				foreach (var account in tradingData.Accounts.Items)
				{
					if (account.Name == this.Account)
					{
						equity = account.Equity ?? 0;
						break;
					}
				}
			}
			if (equity != 0.0d) return equity;
			if (Environment.ApplicationCode == EApplicationCode.Portfolio)
				return this.InitialCapital + this.Portfolio.NetProfit;
			return this.InitialCapital + this.NetProfit;
		}

		/// <summary>
		/// Determines the equity available for trading a position based on some custom risk equity per position percentage. If
		/// the strategy is run on a chart the whole equity is used if no custom equity percentage is given. If the strategy is
		/// is run in the portfolio manager the portfolio percentage per position is used if no custom equity percentage is given.
		/// </summary>
		protected double equityAvailable(double maxCustomRiskEquityPerPosPercent = 0.0d)
		{
			double equityAvailable = 0.0d;
			m_lastEquityFromAccount = false;
			// CS-4: the *Percent parameters are fractions (0.01 = 1%). Warn once on a value that looks like a percentage; no behaviour change.
			if (maxCustomRiskEquityPerPosPercent > 1.0 && !m_fractionWarned)
			{
				m_fractionWarned = true;
				trace(ETraceLevel.Warning, $"equityAvailable - fraction {maxCustomRiskEquityPerPosPercent} > 1: the *Percent sizing parameters are fractions (0.01 = 1%)");
			}

			//get equity available from account for trading if we are auto trading
			if (Environment.IsAutoTradingMode)
			{
				if (traceOn(ETraceLevel.Verbose)) trace(ETraceLevel.Verbose, $"equityAvailable - Checking {tradingData.Accounts.Items.Length} accounts to find available equity on signal account {this.Account}.");
				foreach (var account in tradingData.Accounts.Items)
				{
					if (traceOn(ETraceLevel.Verbose)) trace(ETraceLevel.Verbose, $"equityAvailable - Found account {account.Name} with equity {account.Equity ?? 0}.");
					if (account.Name == this.Account)
					{
						equityAvailable = account.Equity ?? 0;
						m_lastEquityFromAccount = equityAvailable != 0.0d;
						break;
					}
				}
			}

			//NOTE: This only works for single entries, need to see how this will work for multiple entries.
			switch (Environment.ApplicationCode)
			{
				case EApplicationCode.Charting:
					if (equityAvailable != 0.0d)
					{
						trace(ETraceLevel.Verbose, $"equityAvailable - Equity determined from account - {equityAvailable}");
						equityAvailable = maxCustomRiskEquityPerPosPercent > 0.0d ? equityAvailable * maxCustomRiskEquityPerPosPercent : equityAvailable;
					}
					else
					{
						equityAvailable = this.InitialCapital + this.NetProfit;
						equityAvailable = maxCustomRiskEquityPerPosPercent > 0.0d ? equityAvailable * maxCustomRiskEquityPerPosPercent : equityAvailable;
					}
					break;
				case EApplicationCode.Portfolio:
					double percentEquity = maxCustomRiskEquityPerPosPercent > 0.0d ? maxCustomRiskEquityPerPosPercent : this.Portfolio.MaxRiskEquityPerPosPercent / 100.0d;
					if (equityAvailable != 0.0d)
					{
						trace(ETraceLevel.Verbose, $"equityAvailable - Equity determined from account - {equityAvailable}");
						equityAvailable *= percentEquity;
					}
					else
					{
						equityAvailable = this.InitialCapital + this.Portfolio.NetProfit;
						equityAvailable *= percentEquity;
					}
					break;
				default:
					if (equityAvailable == 0.0d) equityAvailable = this.InitialCapital + this.NetProfit;
					equityAvailable = maxCustomRiskEquityPerPosPercent > 0.0d ? equityAvailable * maxCustomRiskEquityPerPosPercent : equityAvailable;
					if (!m_unknownAppWarned)
					{
						m_unknownAppWarned = true;
						trace(ETraceLevel.Warning, $"equityAvailable - unhandled ApplicationCode {Environment.ApplicationCode}, using chart equity");
					}
					break;
			}

			return equityAvailable;
		}

		// ---- CS-6: trading-day roll by asset class and generic time-zone helpers ----

		/// <summary>CS-6: how tradingDayKey rolls the day. Calendar (default) = bar date, today's behaviour. Auto = by Bars.Info.Category.</summary>
		public enum ETradingDayRoll { Calendar = 0, Auto = 1 }

		/// <summary>
		/// CS-6: Calendar (default, no change) or Auto: Forex = date of (New York time + 7h), i.e. the 17:00 NY roll; Crypto = UTC
		/// date; anything else (Stock, ...) = bar date. Futures bases override tradingDayKey (Globex date). Not an [Input].
		/// </summary>
		protected ETradingDayRoll TradingDayRoll { get; set; } = ETradingDayRoll.Calendar;

		private TimeZoneInfo m_barTz;

		/// <summary>CS-6: zone of this chart's bar times (resolved once per run from Bars.Info.TimeZone).</summary>
		protected TimeZoneInfo BarTimeZone
		{
			get { if (m_barTz == null) m_barTz = resolveBarTimeZone(Bars.Info); return m_barTz; }
		}

		/// <summary>CS-6: bar time (chart zone) converted to the zone with Windows or IANA id <paramref name="tzId"/>. DST-aware.</summary>
		protected DateTime ToZone(DateTime barTime, string tzId) { return ToZone(barTime, findTz(tzId)); }

		/// <summary>PR #51 N2: ToZone with an already-resolved destination zone (callers on every bar cache the lookup).</summary>
		protected DateTime ToZone(DateTime barTime, TimeZoneInfo dst)
		{
			if (barTime.Kind == DateTimeKind.Utc) return TimeZoneInfo.ConvertTimeFromUtc(barTime, dst);
			DateTime t = DateTime.SpecifyKind(barTime, DateTimeKind.Unspecified);
			TimeZoneInfo src = BarTimeZone ?? TimeZoneInfo.Local;
			if (src.Id == dst.Id) return t;
			if (src.IsInvalidTime(t)) t = t.AddHours(1);   // spring-forward gap
			return TimeZoneInfo.ConvertTime(t, src, dst);
		}

		/// <summary>CS-6: current bar time in <paramref name="tzId"/> inside [start, end); a window with end &lt;= start wraps midnight.</summary>
		protected bool inTimeWindow(TimeSpan start, TimeSpan end, string tzId)
		{
			TimeSpan t = ToZone(Bars.Time[0], tzId).TimeOfDay;
			return end > start ? t >= start && t < end : t >= start || t < end;
		}

		/// <summary>CS-6: tradingDayKey under ETradingDayRoll.Auto for an asset class (M-INSTR: typed ClassOf, no Category name test).</summary>
		protected DateTime autoTradingDay(DateTime barTime, EAssetClass assetClass)
		{
			return autoTradingDayOf(assetClass, barTime, ToZone);
		}

		/// <summary>
		/// VPF-01 / CS-6 (moved from _VolumeProfileFuturesBase). Zone of the bar timestamps from the instrument settings (PR #1 review: no input parameter).
		/// </summary>
		protected TimeZoneInfo resolveBarTimeZone(IInstrumentSettings info)
		{
			switch (info.TimeZone)
			{
				case RequestTimeZone.Local:
					return TimeZoneInfo.Local;
				case RequestTimeZone.GMT:
					return TimeZoneInfo.Utc;
				case RequestTimeZone.Exchange:
					string id = exchangeTimeZoneId(info.Exchange);
					if (id == null)
						throw new Exception("Exchange '" + info.Exchange + "' has no known time zone: set the chart to Local time or override exchangeTimeZoneId.");
					return findTz(id);
				default:
					return TimeZoneInfo.Local;
			}
		}

		/// <summary>
		/// Windows time zone id of an exchange's Exchange-time bars, or null when unknown. Matching is on the exchange name as
		/// the data feed reports it: exact, case-insensitive token match (exchangeZoneIdOf; PR-M4 replaced the substring match).
		/// Override to add feeds/exchanges.
		/// </summary>
		protected virtual string exchangeTimeZoneId(string exchange)
		{
			return exchangeZoneIdOf(exchange);
		}

		/// <summary>SR-7 (Ettienne 2026-12-06): Data1's regular-session row (RthRows), as the Eastern-time clock that _CmeSessionClock and the
		/// futures base use. The row is stored in the instrument's EXCHANGE zone; the zone comes from exchangeTimeZoneId(Bars.Info.Exchange)
		/// (no hard-coded offset) and the conversion from the zones themselves. Replaces _SandboxRules.PitWindows / ApplyPit / RegularCloseEt /
		/// DaytimeEnd. The futures base's configureSessions() calls it, and a host that owns a _CmeSessionClock calls it from its own
		/// configureSessions. Returns false, leaving the caller's windows alone, when Bars.Info cannot be read yet (Create), the root has no
		/// row, or the row cannot be converted; the last case is logged once per run as a Warning naming the condition. The four
		/// equity-index roots return the legacy constants (_CmeSessionClock defaults), so ES / NQ / MES / MNQ cannot move (NES / NNQ use the same legacy constants).</summary>
		protected bool regularSessionRowEt(out TimeSpan start, out TimeSpan valueEnd, out TimeSpan end)
		{
			start = valueEnd = end = TimeSpan.Zero;
			RthRow row = null; string root = null, exchange = null, zoneId = null, reason = null;
			TimeZoneInfo zone = null;
			try
			{
				IInstrumentSettings info = Bars.Info;
				EAssetClass cls = ClassOf(info.Category);
				InstrumentProfile.Inputs i = InstrumentMcFields.Read(info, cls);
				root = InstrumentRoot.Pick(i.name, cls, i.mcRoot, i.mcRootUnsupported).Root;
				row = RthRows.Find(cls, root);
				exchange = info.Exchange;
				if (row != null && row.source != ERthSource.EquityIndexLegacy)
				{
					zoneId = exchangeTimeZoneId(exchange);
					if (zoneId == null) reason = "exchange '" + exchange + "' is not in exchangeTimeZoneId";
					else
					{
						zone = findTzStrict(zoneId);
						if (zone == null) reason = "zone id '" + zoneId + "' does not resolve";
					}
				}
			}
			catch (Exception) { return false; }   // Bars.Info is not readable in Create; StartCalc calls again
			if (row == null) { m_rowNote = null; return false; }
			if (row.source == ERthSource.EquityIndexLegacy)
			{
				start = _CmeSessionClock.DefaultRthStart; valueEnd = _CmeSessionClock.DefaultRthValueEnd; end = _CmeSessionClock.DefaultRthEnd;
				setRowNote(ETraceLevel.Info, "SESSIONS regular row root(" + root + ") src(EquityIndexLegacy) et(" + InstrumentText.Hm(start) + "-" + InstrumentText.Hm(end) + " valueEnd " + InstrumentText.Hm(valueEnd) + ") unchanged");
				return true;
			}
			string why = reason;
			if (why == null && !RthRows.TryToEastern(row, zone, out start, out valueEnd, out end, out why)) { }
			if (why != null)
			{
				start = valueEnd = end = TimeSpan.Zero;
				setRowNote(ETraceLevel.Warning, "SESSIONS regular row skipped root(" + root + ") exch(" + exchange + "): " + why + "; the base session defaults stay");
				return false;
			}
			setRowNote(ETraceLevel.Info, "SESSIONS regular row root(" + root + ") src(RootTable) exchange(" + row.Text() + " zone " + zone.Id + ") et(" + InstrumentText.Hm(start) + "-" + InstrumentText.Hm(end) + " valueEnd " + InstrumentText.Hm(valueEnd) + ")");
			return true;
		}
		private string m_rowNote; private ETraceLevel m_rowNoteLevel;
		private void setRowNote(ETraceLevel level, string note) { m_rowNote = note; m_rowNoteLevel = level; }
		private void emitRegularRowNote()
		{
			if (!traceStampReady()) return;   // #176: keep the note until a real bar stamp exists
			string note = m_rowNote; m_rowNote = null;
			if (note != null && traceOn(m_rowNoteLevel)) trace(m_rowNoteLevel, note);
		}

		/// <summary>T-SR1 SR-8: an Eastern catalogue clock (HHMM) expressed in the exchange zone, via exchangeTimeZoneId.
		/// Replaces the sandbox hard-coded 60-minute ET→CT lag. An unknown exchange, or a clock that does not resolve, is returned unchanged.
		/// Cached per (clock, Eastern date): the answer only changes with the date through DST rules.</summary>
		protected int etToExchangeHhmm(int etHhmm)
		{
			string exchange = null;
			try { exchange = Bars.Info.Exchange; } catch (Exception) { return etHhmm; }
			DateTime etDate = new DateTime(2024, 6, 3);
			try
			{
				DateTime bar = Bars.Time[0];
				if (bar != DateTime.MinValue)
				{
					TimeZoneInfo eastern = findTz("Eastern Standard Time");
					TimeZoneInfo barZone = null;
					try { barZone = resolveBarTimeZone(Bars.Info); } catch (Exception) { }
					if (barZone != null && eastern != null) etDate = TimeZoneInfo.ConvertTime(bar, barZone, eastern).Date;
					else etDate = bar.Date;
				}
			}
			catch (Exception) { }
			string zoneId = exchangeTimeZoneId(exchange);
			if (m_etToExchangeCache == null || m_etToExchangeCacheZone != zoneId)
			{
				m_etToExchangeCache = new Dictionary<long, int>();
				m_etToExchangeCacheZone = zoneId;
			}
			long key = etDate.Date.Ticks ^ ((long)etHhmm << 48);
			int cached;
			if (m_etToExchangeCache.TryGetValue(key, out cached)) return cached;
			int r = EtToZoneHhmm(etHhmm, zoneId, etDate);
			m_etToExchangeCache[key] = r;
			return r;
		}
		private Dictionary<long, int> m_etToExchangeCache;
		private string m_etToExchangeCacheZone;

		/// <summary>SR-8: the flat-by clock a host hands to GxConfig.FlatByHHMM, flatByDue and gxPastFlatCutoff. A positive etOverrideHhmm is an
		/// explicit Eastern catalogue clock, returned in the exchange zone (etToExchangeHhmm). Zero or less is -1: GX resolves the flat-by
		/// from the regular-session row (SR-7 RthRows, via the profile's exchangeRth) in the exchange zone, five minutes before its value end.
		/// Replaces _SandboxRules.FlatByEtHhmm, which handed back an Eastern clock the host then shifted with etToExchangeHhmm.</summary>
		protected int flatByExchangeHhmm(int etOverrideHhmm)
		{
			return etOverrideHhmm > 0 ? etToExchangeHhmm(etOverrideHhmm) : -1;
		}

		/// <summary>SR-8: the regular-session flat-by clock GX resolves for -1 (exchange zone), or -1 until the first bar has its sessions. Read only.
		/// For a host that must tell whether an explicit clock differs from the regular one (PS-02).</summary>
		protected int gxRegularFlatByHhmm()
		{
			if (!gxFlatByReady()) return -1;
			string kind;
			int end = gxRegularEndHhmm(out kind);
			return ExitSession.ChooseFlatBy(-1, true, kind, end).Hhmm;   // no state change: the resolved GX clock and GxConfig stay as the host set them
		}

		/// <summary>SR-7: the TimeZoneInfo of the named exchange from the built-in exchange table (exchangeZoneIdOf, the same table
		/// exchangeTimeZoneId uses), or null when the exchange is unknown or the id does not resolve. Used by tests.</summary>
		public static TimeZoneInfo ExchangeZoneFor(string exchange)
		{
			string id = exchangeZoneIdOf(exchange);
			return id == null ? null : findTzStrict(id);
		}

		/// <summary>ET HHMM in the named exchange's zone on etDate (the date is only used for DST rules), for the built-in exchange
		/// table (exchangeZoneIdOf). Used by tests. Unknown or unresolved exchanges leave the clock unchanged.</summary>
		public static int EtToExchangeHhmm(int etHhmm, string exchange, DateTime etDate)
		{
			return EtToZoneHhmm(etHhmm, exchangeZoneIdOf(exchange), etDate);
		}

		/// <summary>ET HHMM in the Windows zone id on etDate. A null or unresolved zone, or the Eastern zone itself, leaves the clock unchanged.</summary>
		private static int EtToZoneHhmm(int etHhmm, string zoneId, DateTime etDate)
		{
			if (zoneId == null) return etHhmm;
			TimeZoneInfo eastern = findTz("Eastern Standard Time");
			TimeZoneInfo ex = findTzStrict(zoneId);
			if (eastern == null || ex == null || eastern.Id == ex.Id) return etHhmm;
			DateTime day = etDate == DateTime.MinValue ? new DateTime(2024, 6, 3) : etDate.Date;
			return ExitSession.ExchangeHhmm(day, etHhmm, eastern, ex);
		}

		/// <summary>PR-M4 (D2, §6.1): the profile's bar zone, strict: Local → Local, GMT → UTC, Exchange → the exchange zone; null when
		/// unresolved (an exchange outside exchangeTimeZoneId, an id that does not resolve, or an unknown RequestTimeZone). No Local /
		/// New York fallback (resolveBarTimeZone / findTz keep theirs for the existing ET-anchored callers).</summary>
		protected TimeZoneInfo strictBarTimeZone(IInstrumentSettings info)
		{
			switch (info.TimeZone)
			{
				case RequestTimeZone.Local:
					return TimeZoneInfo.Local;
				case RequestTimeZone.GMT:
					return TimeZoneInfo.Utc;
				case RequestTimeZone.Exchange:
					string id = exchangeTimeZoneId(info.Exchange);
					return id == null ? null : findTzStrict(id);
				default:
					return null;
			}
		}

		/// <summary>PR-M4 (D2): TimeZoneInfo for an id, or null when it does not resolve (no fallback zone).</summary>
		protected static TimeZoneInfo findTzStrict(string id)
		{
			try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
			catch (TimeZoneNotFoundException) { return null; }
			catch (InvalidTimeZoneException) { return null; }
		}

		protected static TimeZoneInfo findTz(string windowsId)
		{
			try { return TimeZoneInfo.FindSystemTimeZoneById(windowsId); }
			catch (TimeZoneNotFoundException) { }
			if (windowsId == "Central Standard Time") return TimeZoneInfo.FindSystemTimeZoneById("America/Chicago");
			return TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
		}

		// ---- CS-8: signal-event logging and controls (event study / placebo layer). Off unless TraceLevel >= Journal. ----

		/// <summary>CS-8 control modes. None (default) leaves every helper a no-op.</summary>
		public enum EControlMode { None = 0, RandomEntry = 1, ShiftLevels = 2, DelayEntryBars = 3 }

		/// <summary>CS-8: forward horizons in bars for logSignal MFE/MAE. Default 5/15/30/60. Not an [Input].</summary>
		protected int[] SignalHorizons { get; set; } = { 5, 15, 30, 60 };
		/// <summary>CS-8 control layer (protected properties, D7-d). Default None.</summary>
		protected EControlMode ControlMode { get; set; } = EControlMode.None;
		protected int ControlSeed { get; set; } = 12345;
		/// <summary>CS-8 RandomEntry: probability that controlRandomEntry() returns true on a bar.</summary>
		protected double ControlRandomProbability { get; set; } = 0.5;
		/// <summary>CS-8 ShiftLevels: ticks added to a level (negative shifts down).</summary>
		protected int ControlShiftTicks { get; set; }
		/// <summary>CS-8 DelayEntryBars: bars to delay an entry (the strategy applies it).</summary>
		protected int ControlDelayBars { get; set; }

		private sealed class SignalEvent
		{
			public string tag, context;
			public int direction, bar, next;
			public double price, stop, best, worst;
			public DateTime time, day;
			public bool taken;
			public double[] mfeR, maeR;
		}

		private const string EVENTS_HEADER_BASE = "runId,strategy,symbol,tag,direction,time,bar,price,stop,riskPerUnit,taken,controlMode";
		private readonly List<SignalEvent> m_events = new List<SignalEvent>();
		private TradeJournal m_eventFile;
		private int m_eventsSteppedBar = -1;

		/// <summary>
		/// CS-8: record a signal (taken or not). The base tracks forward MFE/MAE in R (R = |price - stop|) over the bars after
		/// the signal bar at SignalHorizons and writes one MCEvents_&lt;runId&gt;.csv row when the last horizon completes, the
		/// trading day ends, or the run ends. direction: +1 long, -1 short. No-op unless TraceLevel >= Journal.
		/// </summary>
		protected void logSignal(string tag, int direction, double price, double stop, IDictionary<string, string> context, bool taken)
		{
			if (!journalOn() || direction == 0 || price <= 0) return;
			int[] h = SignalHorizons ?? new int[0];
			var ev = new SignalEvent
			{
				tag = tag ?? "", direction = direction > 0 ? 1 : -1, bar = Bars.FullSymbolData.Current, price = price, stop = stop,
				time = Bars.Time[0], day = tradingDayKey(Bars.Time[0]), taken = taken, best = 0, worst = 0,
				mfeR = new double[h.Length], maeR = new double[h.Length]
			};
			for (int i = 0; i < h.Length; i++) ev.mfeR[i] = ev.maeR[i] = double.NaN;
			if (context != null)
			{
				var sb = new StringBuilder();
				foreach (var kv in context) sb.Append(kv.Key).Append('=').Append(kv.Value).Append(';');
				ev.context = sb.ToString();
			}
			m_events.Add(ev);
		}

		/// <summary>CS-8: step pending events on each closed bar (called from CalcBar).</summary>
		private void signalEventsStep()
		{
			if (m_events.Count == 0 || Bars.Status != EBarState.Close) return;
			int cur = Bars.FullSymbolData.Current;
			if (cur == m_eventsSteppedBar) return;
			m_eventsSteppedBar = cur;
			int[] h = SignalHorizons ?? new int[0];
			DateTime day = tradingDayKey(Bars.Time[0]);
			bool runEnd = Bars.LastBarOnChart;
			for (int i = m_events.Count - 1; i >= 0; i--)
			{
				SignalEvent ev = m_events[i];
				int elapsed = cur - ev.bar;
				if (day != ev.day) { writeEvent(ev, "session"); m_events.RemoveAt(i); continue; }
				if (elapsed >= 1)
				{
					double fav = ev.direction > 0 ? Bars.High[0] - ev.price : ev.price - Bars.Low[0];
					double adv = ev.direction > 0 ? Bars.Low[0] - ev.price : ev.price - Bars.High[0];
					if (fav > ev.best) ev.best = fav;
					if (adv < ev.worst) ev.worst = adv;
					double r = Math.Abs(ev.price - ev.stop);
					while (ev.next < h.Length && elapsed >= h[ev.next])
					{
						ev.mfeR[ev.next] = r > 0 ? ev.best / r : double.NaN;
						ev.maeR[ev.next] = r > 0 ? ev.worst / r : double.NaN;
						ev.next++;
					}
				}
				if (ev.next >= h.Length) { writeEvent(ev, "horizon"); m_events.RemoveAt(i); }
				else if (runEnd) { writeEvent(ev, "runEnd"); m_events.RemoveAt(i); }
			}
		}

		private void writeEvent(SignalEvent ev, string completedBy)
		{
			System.Globalization.CultureInfo ic = System.Globalization.CultureInfo.InvariantCulture;
			int[] h = SignalHorizons ?? new int[0];
			if (m_eventFile == null)
			{
				var hdr = new StringBuilder(EVENTS_HEADER_BASE);
				for (int i = 0; i < h.Length; i++) hdr.Append(",mfeR_").Append(h[i]).Append(",maeR_").Append(h[i]);
				hdr.Append(",completedBy,context");
				m_eventFile = new TradeJournal(RunId, "MCEvents_", hdr.ToString(), Output);
				trace(ETraceLevel.Journal, $"EVENTS file({m_eventFile.Path_})");
			}
			var sb = new StringBuilder();
			sb.Append(RunId).Append(',').Append(csvField(this.GetType().Name)).Append(',').Append(csvField(Bars.Info.Name)).Append(',').Append(csvField(ev.tag)).Append(',')
				.Append(ev.direction).Append(',').Append(ev.time.ToString("yyyy-MM-dd HH:mm:ss", ic)).Append(',').Append(ev.bar).Append(',')
				.Append(ev.price.ToString(ic)).Append(',').Append(ev.stop.ToString(ic)).Append(',').Append(Math.Abs(ev.price - ev.stop).ToString(ic)).Append(',')
				.Append(ev.taken ? "1" : "0").Append(',').Append(ControlMode);
			for (int i = 0; i < h.Length; i++) sb.Append(',').Append(ev.mfeR[i].ToString("0.####", ic)).Append(',').Append(ev.maeR[i].ToString("0.####", ic));
			sb.Append(',').Append(completedBy).Append(',').Append(csvField(ev.context ?? ""));
			m_eventFile.Write(sb.ToString());
		}

		/// <summary>CS-8: deterministic uniform [0,1) from (ControlSeed, bar) — reproducible for a fixed seed, independent of call count.</summary>
		protected double controlRandom(int bar)
		{
			unchecked
			{
				ulong z = (ulong)(uint)ControlSeed * 0x9E3779B97F4A7C15UL + (ulong)(uint)bar;
				z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
				z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
				z ^= z >> 31;
				return (z >> 11) * (1.0 / 9007199254740992.0);
			}
		}

		/// <summary>CS-8 RandomEntry: true with ControlRandomProbability on this bar (always false in other modes).</summary>
		protected bool controlRandomEntry()
		{
			return ControlMode == EControlMode.RandomEntry && controlRandom(Bars.FullSymbolData.Current) < ControlRandomProbability;
		}

		/// <summary>CS-8 ShiftLevels: level + ControlShiftTicks ticks; unchanged in other modes.</summary>
		protected double controlAdjustLevel(double level)
		{
			return ControlMode == EControlMode.ShiftLevels ? level + ControlShiftTicks * tickSize() : level;
		}

		/// <summary>CS-8 DelayEntryBars: bars to delay an entry; 0 in other modes.</summary>
		protected int controlAdjustDelayBars()
		{
			return ControlMode == EControlMode.DelayEntryBars ? ControlDelayBars : 0;
		}

		// ---- CS-7: trade-management primitives (protected properties, not [Input]s - D7-c). The base sends no orders. ----

		/// <summary>CS-7: no new entries before this session-clock time (null = off).</summary>
		protected TimeSpan? NoEntryBefore { get; set; }
		/// <summary>CS-7: no new entries at or after this session-clock time (null = off).</summary>
		protected TimeSpan? NoEntryAfter { get; set; }
		/// <summary>CS-7: mustFlatten() from this intra-session time (null = off). For the session end use ExitOnClose.</summary>
		protected TimeSpan? FlatBy { get; set; }
		/// <summary>CS-7: max entries per trading day (tradingDayKey). 0 = off.</summary>
		protected int MaxTradesPerDay { get; set; }
		/// <summary>CS-7: block entries after this many losing closed trades in the trading day. 0 = off.</summary>
		protected int DailyLossStopCount { get; set; }
		/// <summary>CS-7: block entries once the day's closed net loss reaches this many R (RiskUnitDollars). 0 = off.</summary>
		protected double DailyLossStopR { get; set; }
		/// <summary>CS-7: $ value of 1 R for DailyLossStopR.</summary>
		protected double RiskUnitDollars { get; set; }
		/// <summary>CS-7: mustFlatten() once the open position is this many bars old. 0 = off.</summary>
		protected int TimeStopBars { get; set; }

		private DateTime m_tmDay = DateTime.MinValue;
		private readonly HashSet<string> m_tmEntrySeen = new HashSet<string>();
		private readonly HashSet<string> m_tmExitSeen = new HashSet<string>();
		private int m_tmEntries, m_tmLosers;
		private double m_tmNet;

		/// <summary>CS-7: time of day the entry window / FlatBy compare against. Default the bar time; the futures base uses ET.</summary>
		protected virtual TimeSpan sessionClock(DateTime barTime) { return barTime.TimeOfDay; }

		/// <summary>CS-7: entries, losing trades and closed net P&amp;L of the current trading day.</summary>
		protected int TradesToday { get { tmRefresh(); return m_tmEntries; } }
		protected int LosersToday { get { tmRefresh(); return m_tmLosers; } }
		protected double NetProfitToday { get { tmRefresh(); return m_tmNet; } }

		private void tmRefresh()
		{
			// No cache: fills can arrive on any tick, and the scan is cheap (newest 10 positions, de-duplicated by key).
			DateTime day = tradingDayKey(Bars.Time[0]);
			if (day != m_tmDay)
			{
				m_tmDay = day; m_tmEntries = m_tmLosers = 0; m_tmNet = 0;
				m_tmEntrySeen.Clear(); m_tmExitSeen.Clear();
			}
			int n = Math.Min(Positions.Count, 10);
			for (int i = n - 1; i >= 0; i--)
			{
				IMarketPosition pos = Positions[i];
				if (pos == null) continue;
				if (pos.ClosedTrades != null)
					foreach (var t in pos.ClosedTrades)
					{
						if (t == null || t.EntryOrder == null) continue;
						tmEntry(t.EntryOrder.Name, t.EntryOrder.BarNumber, t.EntryOrder.Time);
						if (t.ExitOrder == null || tradingDayKey(t.ExitOrder.Time) != m_tmDay) continue;
						string k = t.EntryOrder.Name + "\u001f" + t.EntryOrder.Time.Ticks + "\u001f" + t.ExitOrder.Name + "\u001f" + t.ExitOrder.Time.Ticks + "\u001f" + t.ExitOrder.Contracts;
						if (!m_tmExitSeen.Add(k)) continue;
						m_tmNet += t.Profit;
						if (t.Profit < 0) m_tmLosers++;
					}
				if (pos.OpenTrades != null)
					foreach (var t in pos.OpenTrades)
						if (t != null && t.EntryOrder != null) tmEntry(t.EntryOrder.Name, t.EntryOrder.BarNumber, t.EntryOrder.Time);
			}
		}

		private void tmEntry(string name, int bar, DateTime time)
		{
			if (tradingDayKey(time) != m_tmDay) return;
			if (m_tmEntrySeen.Add(name + "\u001f" + bar + "\u001f" + time.Ticks)) m_tmEntries++;
		}

		private readonly DailyOnceLog m_entryBlockedLog = new DailyOnceLog();
		private readonly SkipTally m_skip = new SkipTally();   // skip log: per-day and per-run counts of skipped entries (logSkip / noteSkip)

		/// <summary>CS-7: may the strategy enter now? reason names the first rule that blocks (traced at Info once per trading day and rule).</summary>
		protected bool entryAllowed(out string reason)
		{
			reason = null;
			TimeSpan clock = sessionClock(Bars.Time[0]);
			if (NoEntryBefore.HasValue && clock < NoEntryBefore.Value) reason = $"before NoEntryBefore({NoEntryBefore.Value})";
			else if (NoEntryAfter.HasValue && clock >= NoEntryAfter.Value) reason = $"at/after NoEntryAfter({NoEntryAfter.Value})";
			else if (FlatBy.HasValue && clock >= FlatBy.Value) reason = $"at/after FlatBy({FlatBy.Value})";
			else
			{
				tmRefresh();
				if (MaxTradesPerDay > 0 && m_tmEntries >= MaxTradesPerDay) reason = $"MaxTradesPerDay({MaxTradesPerDay}) reached";
				else if (DailyLossStopCount > 0 && m_tmLosers >= DailyLossStopCount) reason = $"DailyLossStopCount({DailyLossStopCount}) reached: {m_tmLosers} losers";
				else if (DailyLossStopR > 0 && RiskUnitDollars > 0 && -m_tmNet / RiskUnitDollars >= DailyLossStopR) reason = $"DailyLossStopR({DailyLossStopR}) reached: {m_tmNet / RiskUnitDollars:0.00} R";
			}
			// once per trading day and rule (a strategy that asks every bar wrote one Info line per bar: A2-78, 218k lines)
			if (reason != null && traceOn(ETraceLevel.Info) && m_entryBlockedLog.ShouldLog(tradingDayKey(Bars.Time[0]), reason))
				trace(ETraceLevel.Info, "entry blocked: " + reason + " (repeats suppressed until the next trading day)");
			if (reason != null) noteSkip("entry blocked: " + DailyOnceLog.RuleOf(reason));   // skip log: counted in the summaries, the line above is its first-of-day line
			return reason == null;
		}

		// ---- Skip log (Ettienne 2026-12-02: "add log lines when trades are skipped due to some condition not being met") ----
		// A strategy that decides not to take an entry for a condition that is not met calls logSkip(reason, detail): reason is a fixed key naming
		// the condition ("risk budget", "side not allowed (sell)", "gate ValueMigration blocked", "data series missing" ...), detail the values
		// involved. Level Info, so it shows at TraceLevel Info, Journal, Verbose and Debug, like "entry blocked:" and "gate ... not ready".
		// Rate limit: one "SKIP <reason>: <detail>" line per reason per trading day (the first occurrence), every occurrence counted, one
		// "skip summary yyyy-MM-dd: reason=n, ..." line when the day changes, and a "skip summary (run): ..., total=N" line at RUN-END and
		// at StopCalc (written only when something was counted since the last one). Nothing is written per bar.
		// noteSkip(reason) counts a skip whose own line already exists (entryAllowed, sizeForRisk, gxArmEntry, host cutoff lines).

		private DateTime skipDay()
		{
			try { return tradingDayKey(Bars.Time[0]); }
			catch (Exception) { return Bars.Time[0].Date; }
		}

		private void skipCount(ETraceLevel level, string reason, string detail)
		{
			string dayLine;
			bool first = m_skip.Add(skipDay(), reason, out dayLine);
			if (dayLine != null) trace(ETraceLevel.Info, dayLine);
			if (first && detail != null) trace(level, "SKIP " + reason + ": " + detail);
		}

		/// <summary>Skip log: an entry was not taken because a condition is not met. reason: fixed key, no changing numbers; detail: the values.</summary>
		protected void logSkip(string reason, string detail) { logSkip(ETraceLevel.Info, reason, detail); }

		/// <summary>Skip log with a level (Error for a missing data series, so it shows at TraceLevel Error). The summaries are Info.</summary>
		protected void logSkip(ETraceLevel level, string reason, string detail)
		{
			if (!traceOn(level)) return;
			skipCount(level, reason, detail);
		}

		/// <summary>Skip log: count a skip whose line is written elsewhere (it appears in the summaries only).</summary>
		protected void noteSkip(string reason)
		{
			if (!traceOn(ETraceLevel.Info)) return;
			skipCount(ETraceLevel.Info, reason, null);
		}

		/// <summary>Skip log: the shared 1 percent risk budget of the sandbox hosts (was a private budget() copy in each). True when qty x |entry - stop| x
		/// BigPointValue fits within equityAvailable(fraction); when not, logs "risk budget" (or "stop distance zero") with the values and returns false.
		/// requirePositiveRisk false keeps the one host copy that let a zero stop distance through.</summary>
		protected bool riskBudgetOk(double entry, double stop, int qty = 1, double fraction = 0.01, bool requirePositiveRisk = true)
		{
			string reason, detail;
			if (_EntryGates.RiskBudgetOk(entry, stop, qty, Bars.Info.BigPointValue, fraction, f => equityAvailable(f), requirePositiveRisk, out reason, out detail)) return true;
			logSkip(reason, detail);
			return false;
		}

		/// <summary>Skip log: the over-budget test of the hosts that size by Cfg.contracts (was a private overRiskBudget in each): true, with a
		/// "risk budget" line naming the values, when contracts x stopDist x BigPointValue is above equityAvailable(fraction).</summary>
		protected bool riskOverBudget(int contracts, double stopDist, double fraction)
		{
			string detail;
			if (!_EntryGates.RiskOver(stopDist, contracts, Bars.Info.BigPointValue, fraction, f => equityAvailable(f), out detail)) return false;
			logSkip("risk budget", detail);
			return true;
		}

		/// <summary>Skip log: a host's own multi-contract risk skip (risk = widened stop distance in points). Logs "risk budget (multi-contract)".</summary>
		protected void logRiskSkip(double risk, int qty, double fraction = 0.01)
		{
			if (!traceOn(ETraceLevel.Info)) return;
			double limit = 0; try { limit = equityAvailable(fraction); } catch (Exception) { }
			logSkip("risk budget (multi-contract)", _EntryGates.RiskBudgetDetail(risk, qty, Bars.Info.BigPointValue, limit, fraction));
		}

		/// <summary>Skip log: a gate that did not let the entry through (not ready, when notReady is set, or blocked), with the values it read.</summary>
		protected void logGateSkip(EEntryGate g, bool buy, string notReady, double poc, double hi, double lo, double atr, double sma, double prior, int families)
		{
			if (!traceOn(ETraceLevel.Info)) return;
			string values = _EntryGates.GateDetail(g, buy, Bars.Close[0], poc, hi, lo, atr, sma, prior, families);
			logSkip(notReady != null ? "gate " + g + " not ready" : "gate " + g + " blocked", notReady != null ? notReady + "; " + values : values);
		}

		/// <summary>Skip log: logGateSkip for a host whose gate reads its own values (PS-01): the side and this bar's close only, plus its own text.</summary>
		protected void logGateSkip(EEntryGate g, bool buy, string notReady)
		{
			if (!traceOn(ETraceLevel.Info)) return;
			string values = (buy ? "buy" : "sell") + " close(" + Bars.Close[0].ToString("0.########", CultureInfo.InvariantCulture) + ")";
			logSkip(notReady != null ? "gate " + g + " not ready" : "gate " + g + " blocked", notReady != null ? notReady + "; " + values : values);
		}

		/// <summary>Skip log: rollOn(1) for an entry gate. True, with a "roll day" line, when Data1 is on a roll (no entry), so a host's "flat, not done, RTH, not a roll" test says why it stopped.</summary>
		protected bool rollSkip()
		{
			if (!rollOn(1)) return false;
			if (traceOn(ETraceLevel.Info)) logSkip("roll day", "Data1 is on a roll: no entry");
			return true;
		}

		/// <summary>Skip log: a required data series is not on the chart. Error level (the entry cannot be evaluated at all), once per trading day.</summary>
		protected void logMissingData(string what)
		{
			logSkip(ETraceLevel.Error, "data series missing", what + " is not on the chart: no entries");
		}

		/// <summary>Skip log: a sizing function returned 0, so the caller sends no entry. fn names the function; detail the values.</summary>
		private void logSizeZero(string fn, string detail)
		{
			if (traceOn(ETraceLevel.Info)) logSkip("size 0 (" + fn + ")", detail);
		}

		private void flushSkipDay()
		{
			string line = m_skip.OnDay(skipDay());
			if (line != null) trace(ETraceLevel.Info, line);
		}

		private void flushSkipLog()
		{
			foreach (string line in m_skip.Flush()) trace(ETraceLevel.Info, line);
		}

		/// <summary>CS-7: should the open position be closed now (FlatBy reached or TimeStopBars elapsed)?</summary>
		protected bool mustFlatten()
		{
			if (StrategyInfo.MarketPosition == 0) return false;
			if (FlatBy.HasValue && sessionClock(Bars.Time[0]) >= FlatBy.Value) return true;
			if (TimeStopBars > 0)
			{
				try
				{
					if (CurrentPosition.OpenTrades != null)
						foreach (var t in CurrentPosition.OpenTrades)
						{
							// oldest open entry decides; BarNumber is on the CurrentBar scale
							if (t != null && t.EntryOrder != null) return Bars.CurrentBar - t.EntryOrder.BarNumber >= TimeStopBars;
						}
				}
				catch { }
			}
			return false;
		}

		// ---- CS-4: sizing API consolidation ----

		/// <summary>
		/// CS-4 limits for sizeForRisk. All optional (0 / false = no limit).
		/// maxQty: hard cap. maxNotionalFraction: qty x unitNotional <= equityAvailable(maxNotionalFraction).
		/// unitNotional: $ per unit for the notional cap; 0 = full contract value entry x BigPointValue (D1: ES by full
		/// contract value; a stock is its price). minStopTicks: refuse stops closer than this. roundLots: floor to 100s, except that it
		/// never overrides a binding maxQty / notional cap (the capped qty is kept and a Warning is traced; M-PORT rev 2.7).
		/// </summary>
		public struct SizingLimits
		{
			public int maxQty;
			public double maxNotionalFraction;
			public double unitNotional;
			public double minStopTicks;
			public bool roundLots;
		}

		/// <summary>M-PORT rev 2: one Warning per strategy instance when a widened stop is closer than the structural stop (ignored, structural used).</summary>
		private void warnWidenedCloser(double entry, double stop, double widenedStop)
		{
			if (_PortArm.WarnCloserOnce(ref m_widenedCloserWarned, entry, stop, widenedStop))
				trace(ETraceLevel.Warning, $"widened stop({widenedStop}) is closer to entry({entry}) than the structural stop({stop}): ignored, using the structural stop (pm.R$w = NaN); warned once per instance");
		}

		/// <summary>
		/// CS-4: units so that |entry - stop| x BigPointValue x units ≈ equity x riskFraction, then the limits. riskFraction is a
		/// fraction in (0, 1] (0.01 = 1%). Returns 0 with a traced reason (bad BPV, stop too close, zero equity, notional cap).
		/// With default(SizingLimits) it equals stopLossBasedPositionSize(bars, entry, stop, riskFraction).
		/// widenedStop (M-PORT rev 2, optional): the cost-floored stop the order will carry. Size stays on the structural stop; when this
		/// call does not arm (chart run or Data2) and qty x |entry - widenedStop| x BPV > 1% of equity, returns 0 (never a smaller qty).
		/// When it arms (portfolio Data1), a valid widenedStop is the active stop for pm.riskOpen (M-PORT rev 2.7).
		/// roundLots never overrides a binding maxQty / notional cap: the capped qty is kept and a Warning is traced (M-PORT rev 2.7).
		/// </summary>
		protected int sizeForRisk(IInstrument bars, double entry, double stop, double riskFraction, SizingLimits limits, double widenedStop = double.NaN)
		{
			if (bars == null || entry <= 0 || riskFraction <= 0 || riskFraction > 1)
			{
				noteSkip("size 0 (sizeForRisk)"); trace(ETraceLevel.Info, $"sizeForRisk - 0: entry({entry}) riskFraction({riskFraction}) must be > 0 and riskFraction <= 1");
				return 0;
			}
			double bpv = bars.Info.BigPointValue;
			if (double.IsNaN(bpv) || double.IsInfinity(bpv) || bpv <= 0)
			{
				noteSkip("size 0 (sizeForRisk)"); trace(ETraceLevel.Warning, $"sizeForRisk - 0: BigPointValue({bpv}) invalid");
				return 0;
			}
			double distance = Math.Abs(entry - stop);
			if (InstrumentConfig.applyCostFloor && double.IsNaN(widenedStop))
				widenedStop = CostModel.WidenedStop(entry, stop, costFloorDistance(bars));
			if (limits.minStopTicks > 0 && distance < limits.minStopTicks * tickSize() - tickSize() * 1e-6)
			{
				noteSkip("size 0 (sizeForRisk)"); trace(ETraceLevel.Info, $"sizeForRisk - 0: stop distance {distance / tickSize():0.##} ticks < minStopTicks({limits.minStopTicks})");
				return 0;
			}
			int qty = stopLossBasedPositionSize(bars, entry, stop, riskFraction, false);
			if (qty <= 0) { trace(ETraceLevel.Info, "sizeForRisk - 0: risk sizing returned 0 (zero equity or zero risk)"); return 0; }
			int riskQty = qty;
			if (limits.maxQty > 0 && qty > limits.maxQty) { trace(ETraceLevel.Debug, $"sizeForRisk - qty({qty}) capped to maxQty({limits.maxQty})"); qty = limits.maxQty; }
			int maxQtyCapped = qty;
			if (limits.maxNotionalFraction > 0)
			{
				double unit = limits.unitNotional > 0 ? limits.unitNotional : entry * notionalBpv(bars, bpv);
				qty = capByNotional(qty, unit, limits.maxNotionalFraction);
				if (qty <= 0) { noteSkip("size 0 (sizeForRisk)"); trace(ETraceLevel.Info, $"sizeForRisk - 0: notional cap unit({unit}) fraction({limits.maxNotionalFraction})"); return 0; }
			}
			// rev 2.7 (PR-E): roundLots never overrides the maxQty / notional caps; on a conflict the capped qty is kept and a Warning names both
			int rounded; bool lotConflict;
			string capWon = _PortLots.CapWon(riskQty, maxQtyCapped, qty);
			int capped = qty;
			qty = _PortLots.Apply(capped, limits.roundLots, capWon, out rounded, out lotConflict);
			if (lotConflict && _PortLots.FirstConflict(m_lotWarned, capWon, capped, rounded)) trace(ETraceLevel.Warning, _PortLots.ConflictWarning(bars.Info.Name, capWon, capped, rounded));   // once per instance per (cap, capped, rounded)
			bool willArm = m_portOn && bars == Bars;
			if (qty > 0 && !willArm && !double.IsNaN(widenedStop))
			{
				warnWidenedCloser(entry, stop, widenedStop);
				double budget = equityAvailable(_PortArm.TradeBudgetFraction);   // only when a skip is possible
				if (_PortArm.SkipForBudget(willArm, qty, entry, stop, widenedStop, bpv, budget))
				{
					double risk = qty * _PortArm.RDollarW(entry, stop, widenedStop, bpv);
					noteSkip("size 0 (sizeForRisk)"); trace(ETraceLevel.Info, $"sizeForRisk - 0: trade skipped, qty({qty}) x widened stop {Math.Abs(entry - widenedStop) / tickSize():0.##} ticks = risk ${risk:0.00} > budget ${budget:0.00} ({_PortArm.TradeBudgetFraction:P0} of equity)");
					return 0;
				}
			}
			if (qty > 0 && willArm) portfolioArm(entry > stop ? 1 : -1, entry, stop, qty, widenedStop);   // M-PORT: the code size of the pending entry
			return qty;
		}

		// ---------------- #159 shared sizer (programme overview rev 1.12 §7.8.1; M-INSTR §9.3; Ettienne 2026-12-07) ----------------
		// Hosts call sizerNeeds / proposeSize as the T-SR2 migration batches reach them (batch 1: the VWAP / AVWAP family and the S7
		// rebuilds); the rest keep their coded size until their batch.

		/// <summary>#159: the per-strategy sizing inputs (§7.8.1 item 9: each strategy declares AllocationPct, RiskPct, MaxAdvPct, SizingMode,
		/// FixedContracts and AdvDataStream as its own [Input]s and passes them to sizerNeeds in StartCalc).</summary>
		public struct SizerInputs
		{
			public ESizingMode mode;
			/// <summary>Fraction of equity per position, 0 to 1 (1 = 100%); 0 = the asset-class default (Confirmed by Ettienne 2026-12-07 item 5).</summary>
			public double allocationPct;
			/// <summary>Fraction of equity at risk per trade, (0, 1] (default 0.01 = 1%; 1 = 100%; the upper bound is _PortSize.RiskPctMax).</summary>
			public double riskPct;
			/// <summary>Fraction of ADV20, (0, 1] (0.2 = 20%).</summary>
			public double maxAdvPct;
			/// <summary>FixedContracts mode size (Confirmed by Ettienne 2026-12-07 item 4: default 2).</summary>
			public int fixedContracts;
			/// <summary>The separate DAILY data series ADV20 is read from (Confirmed by Ettienne 2026-12-07 item 1). ThreeCap only.</summary>
			public int advDataStream;

			public static SizerInputs Defaults()
			{
				return new SizerInputs
				{
					mode = ESizingMode.ThreeCap,
					allocationPct = _PortSize.AllocationPctClassDefault,
					riskPct = _PortSize.RiskPctDefault,
					maxAdvPct = _PortSize.MaxAdvPctDefault,
					fixedContracts = _PortSize.FixedContractsDefault,
					advDataStream = _PortSize.AdvDataStreamDefault,
				};
			}

			/// <summary>T-SR2: the six per-strategy [Input]s in one call (a migrated host passes its own Inputs, in this order).</summary>
			public static SizerInputs Of(ESizingMode mode, double allocationPct, double riskPct, double maxAdvPct, int fixedContracts, int advDataStream)
			{
				return new SizerInputs { mode = mode, allocationPct = allocationPct, riskPct = riskPct, maxAdvPct = maxAdvPct, fixedContracts = fixedContracts, advDataStream = advDataStream };
			}
		}

		private bool m_sizerOn;
		private SizerInputs m_sizerIn;
		private double m_sizerAllocPct = double.NaN;
		private long m_sizerMarginLongCents = -1, m_sizerMarginShortCents = -1;
		private bool m_sizerMarginBased, m_sizerIsStock, m_sizerBookWarned;
		private _DailyAdv m_adv;
		private int m_advLastBar;
		private string m_sizerLinePending, m_sizerLastKey;
		// T-SR2: the unit cost of the last sized proposal and its bar, so a GX exitPlan on the same bar re-arms with the sizer's unit cost
		// and AllocationPct instead of overwriting them with NaN (MinOfProposed denies "no unitCost").
		private int m_sizerArmBar = int.MinValue;
		private double m_sizerArmUnit = double.NaN;

		/// <summary>#159: a host that sizes with proposeSize calls this at the top of StartCalc, BEFORE base.StartCalc() (validation and the
		/// loud failures run there).</summary>
		protected void sizerNeeds(SizerInputs inputs) { m_sizerOn = true; m_sizerIn = inputs; }

		/// <summary>#159: validation (Warning + default, §7.8.1 item 5) and the loud failures (every one names the strategy and instrument):
		/// ThreeCap on a future, spot FX or crypto with no margin row for a direction (M-INSTR §9.3: Error, then unknown-field:margin), a
		/// stock / ETF needs none; AdvDataStream unset, missing, not daily or Data1 (Ettienne 2026-12-07 item 1, P5); a class ThreeCap
		/// cannot size (index and others). AllocationPct 0 uses the class default (0.5 future, 0.3 stock / ETF / spot FX / crypto; P16).
		/// FixedContracts reads neither the margin rows nor ADV.</summary>
		private void startSizer()
		{
			m_adv = null; m_sizerLinePending = null; m_sizerLastKey = null; m_sizerBookWarned = false;
			m_sizerArmBar = int.MinValue; m_sizerArmUnit = double.NaN;
			m_sizerAllocPct = double.NaN; m_sizerMarginLongCents = m_sizerMarginShortCents = -1;
			if (!m_sizerOn) return;
			SizerInputs s = m_sizerIn;
			string warn = _PortSize.Validate(ref s.allocationPct, ref s.riskPct, ref s.maxAdvPct, ref s.fixedContracts);
			m_sizerIn = s;
			if (warn != null) traceAlways(ETraceLevel.Warning, null, "SIZE Warning: " + sizerId() + ": " + warn);
			EAssetClass cls = ClassOf(Bars.Info.Category);
			m_sizerMarginBased = InstrumentConfig.MarginClass(cls);
			m_sizerIsStock = cls == EAssetClass.Stock;
			m_sizerAllocPct = _PortSize.ResolveAllocationPct(s.allocationPct, cls == EAssetClass.Future, m_sizerIsStock, cls == EAssetClass.SpotFx, cls == EAssetClass.Crypto);
			InstrumentProfile p = InstrumentProfileOf(1);
			string src = null;
			if (s.mode == ESizingMode.ThreeCap)
			{
				// Confirmed by Ettienne 2026-12-07 (P10): ThreeCap accepts spot FX and crypto when a margin row exists, and refuses them
				// (clear error) when none does. Stocks / ETFs size on price, futures / FX / crypto on the margin rows. Index and the rest cannot.
				if (!m_sizerMarginBased && !m_sizerIsStock)
					sizerFail(sizerId() + ": Data1 class " + InstrumentText.ClassName(cls) + " has no ThreeCap unit cost (futures, spot FX, crypto and stocks / ETFs only); use FixedContracts");
				if (m_sizerMarginBased)
				{
					m_sizerMarginLongCents = p != null ? p.maintenanceMarginLongCents : -1;
					m_sizerMarginShortCents = p != null ? p.maintenanceMarginShortCents : -1;
					if (m_sizerMarginLongCents <= 0 || m_sizerMarginShortCents <= 0)
					{
						string root = p != null && !string.IsNullOrEmpty(p.root) ? p.root : "?";
						string key = InstrumentConfig.CostKey(cls, root);
						string missing = m_sizerMarginLongCents <= 0 && m_sizerMarginShortCents <= 0 ? "long and short" : m_sizerMarginLongCents <= 0 ? "long" : "short";
						InstrumentError.Fail(msg => traceAlways(ETraceLevel.Error, p == null ? null : p.name, msg),
							p != null ? p.Subject("SIZE") : new InstrumentSubject("SIZE", Bars.Info.Name, cls, root, ""),
							InstrumentReason.UnknownField("margin"),
							sizerId() + ": ThreeCap needs the maintenance margin row (" + missing + ") " + key + (p == null ? " (no instrument profile)" : ""),
							"add InstrumentConfig.marginsLong[" + key + "] and marginsShort[" + key + "] with a source, or use FixedContracts");
					}
					src = p.marginSource;
				}
				int ds = s.advDataStream;
				if (ds == _PortSize.AdvDataStreamDefault)
					sizerFail(sizerId() + ": AdvDataStream is not set (0). ThreeCap reads ADV20 from a separate daily data series; set AdvDataStream to its Data index");
				if (ds < 1 || ds > MaxDataStream || !IsExist(ds))
					sizerFail(sizerId() + ": AdvDataStream(" + ds.ToString(CultureInfo.InvariantCulture) + ") is not a data series on the chart: ThreeCap reads ADV20 from a separate daily series");
				Resolution r = BarsOfData(ds).Info.Resolution;
				if (r.Type != EResolution.Day || r.Size != 1)
					sizerFail(sizerId() + ": AdvDataStream(Data" + ds.ToString(CultureInfo.InvariantCulture) + ") is not a 1-day series: ADV20 is never built from intraday bars");
				if (ds == 1)
					sizerFail(sizerId() + ": AdvDataStream(Data1) is the traded series: ADV20 needs a separate daily series");
				m_adv = new _DailyAdv(_PortSize.AdvDays);
				m_advLastBar = int.MinValue;
			}
			m_sizerLinePending = "SIZE Info: config " + sizerId() + " mode(" + (s.mode == ESizingMode.FixedContracts ? "Fixed" : "ThreeCap") + ")"
				+ " AllocationPct(" + s.allocationPct.ToString("0.####", CultureInfo.InvariantCulture) + (s.allocationPct == _PortSize.AllocationPctClassDefault ? " class default" : "")
				+ " -> " + (double.IsNaN(m_sizerAllocPct) ? "NaN" : m_sizerAllocPct.ToString("0.####", CultureInfo.InvariantCulture)) + ")"
				+ " RiskPct(" + s.riskPct.ToString("0.#####", CultureInfo.InvariantCulture) + ") MaxAdvPct(" + s.maxAdvPct.ToString("0.####", CultureInfo.InvariantCulture) + ")"
				+ " FixedContracts(" + s.fixedContracts.ToString(CultureInfo.InvariantCulture) + ")"
				+ (m_adv != null ? " adv(Data" + s.advDataStream.ToString(CultureInfo.InvariantCulture) + " daily, " + _PortSize.AdvDays.ToString(CultureInfo.InvariantCulture) + " days)" : "")
				+ (m_sizerMarginLongCents > 0 ? " margin(long " + (m_sizerMarginLongCents / 100.0).ToString("0.00", CultureInfo.InvariantCulture) + " short " + (m_sizerMarginShortCents / 100.0).ToString("0.00", CultureInfo.InvariantCulture) + " maintenance src=" + (src ?? "?") + ")" : "")
				+ " equity(" + (Environment.ApplicationCode == EApplicationCode.Portfolio ? "pm.book" : "chart") + ")";
		}

		/// <summary>#159: "strategy@instrument", named in every sizer message.</summary>
		private string sizerId() { return Name + "@" + Bars.Info.Name; }

		private void sizerFail(string detail)
		{
			string msg = "SIZE Error: " + detail;
			traceAlways(ETraceLevel.Error, null, msg);
			throw new ArgumentException(msg);
		}

		/// <summary>#159: feed each closed daily bar of the ADV series once (the forming day is never added).</summary>
		private void stepSizerAdv()
		{
			IInstrument d = BarsOfData(m_sizerIn.advDataStream);
			int idx = HtfClosedIndex(m_sizerIn.advDataStream);
			int barNo = d.CurrentBar - idx;
			if (barNo < 1 || barNo <= m_advLastBar) return;
			m_advLastBar = barNo;
			m_adv.Add(d.Time[idx], d.Volume[idx]);
		}

		/// <summary>#159: ADV20 in contracts or shares, NaN in warm-up or when the sizer is off.</summary>
		protected double SizerAdv { get { return m_adv != null ? m_adv.Adv : double.NaN; } }

		/// <summary>#159: E for the caps. Chart and auto-trade: equityBase(). Portfolio Trader: the shared book equity pm.book (Confirmed by
		/// Ettienne 2026-12-07 item 8), written by _PortfolioRiskManager after each step.</summary>
		private double sizerEquity(out string source)
		{
			if (Environment.ApplicationCode == EApplicationCode.Portfolio)
			{
				double book = _PortSize.BookEquity(CommonPortfolioData.ContainsKey(_PortKeys.Book) ? CommonPortfolioData[_PortKeys.Book] : null);
				if (!double.IsNaN(book)) { source = "pm.book"; return book; }
				if (!m_sizerBookWarned)
				{   // Confirmed by Ettienne 2026-12-07 (P6): one warning per run, not per bar
					m_sizerBookWarned = true;
					traceAlways(ETraceLevel.Warning, null, "SIZE Warning: " + sizerId() + ": no pm.book yet (no _PortfolioRiskManager step): sizing from InitialCapital + Portfolio.NetProfit");
				}
				source = _PortSize.EquityFallbackPortfolio;
				return InitialCapital + Portfolio.NetProfit;
			}
			source = Environment.IsAutoTradingMode ? "account" : "chart";
			return equityBase();
		}

		/// <summary>
		/// #159 shared sizer: q = min(qA, qR, qV) (ThreeCap) or FixedContracts, for an entry at `entry` with the structural stop and an
		/// optional widened stop (the cost-floor stop when InstrumentConfig.applyCostFloor and none is given). Returns 0 to skip: the
		/// rate-limited skip line names the binding cap (AdvWarmup in warm-up; Invalid as an Error). A sized proposal writes one SIZE Info
		/// line when its numbers change. In Portfolio Trader it arms the M-PORT publish (portfolioArm with the margin / price unit cost and
		/// the resolved AllocationPct) so the MM's MinOfProposed takes min(q, nBook, nAlloc).
		/// </summary>
		protected int proposeSize(int side, double entry, double structuralStop, double widenedStop = double.NaN)
		{
			if (!m_sizerOn) throw new InvalidOperationException("proposeSize: call sizerNeeds(SizerInputs) at the top of StartCalc first");
			if (InstrumentConfig.applyCostFloor && double.IsNaN(widenedStop) && !double.IsNaN(structuralStop))
				widenedStop = CostModel.WidenedStop(entry, structuralStop, costFloorDistance(Bars));
			double bpv = Bars.Info.BigPointValue;
			string eqSrc;
			double e = sizerEquity(out eqSrc);
			double unit = _PortSize.UnitCost(m_sizerMarginBased, m_sizerIsStock, side > 0 ? m_sizerMarginLongCents : m_sizerMarginShortCents, entry, bpv);   // P2: the row for the trade direction
			double adv = m_adv != null ? m_adv.Adv : double.NaN;
			SizeProposal pr = _PortSize.Propose(m_sizerIn.mode, m_sizerIn.fixedContracts, e, m_sizerAllocPct, m_sizerIn.riskPct, m_sizerIn.maxAdvPct,
				side, entry, structuralStop, widenedStop, bpv, unit, adv);
			string id = sizerId();
			if (pr.Skipped)
			{
				logSkip(pr.bind == ESizeBind.Invalid ? ETraceLevel.Error : ETraceLevel.Info, _PortSize.SkipReason(pr.bind),
					_PortSize.Line(id, side, pr, m_sizerIn.mode, e, eqSrc, unit, adv, m_adv != null ? m_adv.Days : 0));
				return 0;
			}
			string key = side.ToString(CultureInfo.InvariantCulture) + "|" + pr.qA.ToString(CultureInfo.InvariantCulture) + "|" + pr.qR.ToString(CultureInfo.InvariantCulture)
				+ "|" + pr.qV.ToString(CultureInfo.InvariantCulture) + "|" + pr.q.ToString(CultureInfo.InvariantCulture) + "|" + _PortSize.BindName(pr.bind);
			// PROPOSED (#159 §7.8): confirm with Ettienne. The sized line is written when (side, qA, qR, qV, q, bind) changes, not on every call.
			if (key != m_sizerLastKey && traceOn(ETraceLevel.Info))
			{
				m_sizerLastKey = key;
				trace(ETraceLevel.Info, _PortSize.Line(id, side, pr, m_sizerIn.mode, e, eqSrc, unit, adv, m_adv != null ? m_adv.Days : 0));
			}
			portfolioArm(side, entry, structuralStop, pr.q, widenedStop, unit, m_sizerAllocPct);   // no-op off Portfolio Trader
			m_sizerArmBar = Bars.CurrentBar; m_sizerArmUnit = unit;
			return pr.q;
		}

		/// <summary>M7. Default notional uses the profile big point value. No profile, or a non-positive value, keeps Bars.Info.BigPointValue. An explicit SizingLimits.unitNotional still wins.</summary>
		double notionalBpv(IInstrument bars, double infoBpv)
		{
			InstrumentProfile p = profileFor(bars);
			return p != null && p.bigPointValue > 0 && !double.IsInfinity(p.bigPointValue) ? p.bigPointValue : infoBpv;
		}

		/// <summary>M7. Opt-in only. Unknown floor: Error line, then S5. ES is 14 ticks, MES is 20.</summary>
		double costFloorDistance(IInstrument bars)
		{
			InstrumentProfile p = profileFor(bars);
			string root = p != null && !string.IsNullOrEmpty(p.root) ? p.root : "?";
			if (p == null || !p.cost.known || p.costFloorTicks < 1)
				InstrumentError.Fail(msg => traceAlways(ETraceLevel.Error, p == null ? null : p.name, msg),
					p == null ? new InstrumentSubject("COST", bars == null ? "" : bars.Info.Name, EAssetClass.Future, root, "") : p.Subject("COST"),
					InstrumentReason.UnknownField("cost"), "applyCostFloor", "add a preset row / cost for " + root);
			return p.costFloorTicks * tickSize();
		}

		InstrumentProfile profileFor(IInstrument bars)
		{
			if (bars == null) return null;
			for (int ds = 1; ds <= MaxDataStream; ds++)
			{
				if (!IsExist(ds)) continue;
				IInstrument b;
				try { b = BarsOfData(ds); } catch { continue; }
				if (b != bars) continue;
				return InstrumentProfileOf(ds);
			}
			return null;
		}

		/// <summary>
		/// CS-4: equityAvailable plus, when includeOpenPnl, the current position's open P&amp;L (scaled by the same fraction) for
		/// non-account equity (chart / portfolio backtest). Account equity already includes open P&amp;L.
		/// </summary>
		protected double equityAvailable(double fraction, bool includeOpenPnl)
		{
			double e = equityAvailable(fraction);
			if (!includeOpenPnl || (Environment.IsAutoTradingMode && m_lastEquityFromAccount)) return e;
			double open = 0;
			try { open = CurrentPosition.OpenProfit; } catch { }
			double scale = fraction > 0 ? fraction
				: Environment.ApplicationCode == EApplicationCode.Portfolio ? this.Portfolio.MaxRiskEquityPerPosPercent / 100.0d : 1.0;
			return e + open * scale;
		}

		// ---- Q1: optional pre-trade cost filter (off by default) ----

		/// <summary>
		/// Q1: skip a trade when MultiCharts Commission + Slippage for the round trip exceeds this fraction of the planned risk
		/// (R, $ per contract). 0 = off (default). Not an [Input]; set it in the derived strategy.
		/// </summary>
		protected double CostFilterMaxFractionOfR { get; set; } = 0.0;

		/// <summary>
		/// Q1: MultiCharts Strategy Properties commission and slippage for one contract round trip, in $: 2 x (Commission +
		/// Slippage), both read as $ per contract per side [PG p17, p45]. Override if the commission rule is per trade.
		/// </summary>
		protected virtual double roundTripCostPerContract()
		{
			return 2.0 * (this.Commission + this.Slippage);
		}

		/// <summary>Q1: true when the filter is off or the cost is within CostFilterMaxFractionOfR of R. Reason set when false.</summary>
		protected bool costFilterPasses(IInstrument bars, double entry, double stop, out string reason)
		{
			reason = null;
			if (CostFilterMaxFractionOfR <= 0 || bars == null) return true;
			double r = Math.Abs(entry - stop) * bars.Info.BigPointValue;
			double cost = roundTripCostPerContract();
			if (r <= 0) { reason = "cost filter: zero risk"; return false; }
			if (cost / r > CostFilterMaxFractionOfR)
			{
				reason = $"cost filter: round-trip cost {cost:0.00} = {cost / r:0.000} R > {CostFilterMaxFractionOfR:0.000} R";
				if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, reason);
				return false;
			}
			return true;
		}

		/// <summary>
		/// Round-lot policy: floor to a multiple of 100 when qty >= 100; below 100 keep the odd lot.
		/// </summary>
		protected static int applyRoundLots(int qty, bool useRoundLots)
		{
			return useRoundLots ? _PortLots.Floor(qty) : qty;
		}

		// <rb-pure> journal run-id collision
		/// <summary>Moves an existing journal/events file <paramref name="path"/> aside to &lt;name&gt;.prev-&lt;yyyyMMdd-HHmmss&gt;.csv (invariant
		/// culture; -1, -2, ... appended before .csv when that name is taken) and returns the aside path; returns null when the file does not
		/// exist. The 8-hex run id is random, so a new run can repeat an earlier run's id and would otherwise append to its file.</summary>
		public static string setAsideExistingJournal(string path, DateTime now)
		{
			if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path)) return null;
			string stem = path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase) ? path.Substring(0, path.Length - 4) : path;
			string baseName = stem + ".prev-" + now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
			string aside = baseName + ".csv";
			for (int n = 1; System.IO.File.Exists(aside); n++) aside = baseName + "-" + n.ToString(CultureInfo.InvariantCulture) + ".csv";
			System.IO.File.Move(path, aside);
			return aside;
		}
		// </rb-pure>

		// <rb-pure> SS-OVF
		/// <summary>SS-OVF: whole units that cash buys at a price, truncated toward zero. Returns 0 and the reason in <paramref name="problem"/> when the quotient cannot be a valid
		/// order size: NaN or Infinity inputs, a price or cash that is not above 0, or a result beyond the int range. MultiCharts compiles checked, so the bare (int) cast of such a
		/// double threw "Arithmetic operation resulted in an overflow" (a near-zero price or a cash balance that is NaN or huge). No cap is applied below the int range.</summary>
		public static int unitsFromCash(double cash, double price, out string problem)
		{
			problem = null;
			if (double.IsNaN(cash) || double.IsInfinity(cash) || double.IsNaN(price) || double.IsInfinity(price)) { problem = "cash(" + cash + ") or price(" + price + ") is not a finite number"; return 0; }
			if (price <= 0) { problem = "price(" + price + ") is not above 0"; return 0; }
			if (cash <= 0) { problem = "cash(" + cash + ") is not above 0"; return 0; }
			double units = Math.Truncate(cash / price);
			if (double.IsNaN(units) || double.IsInfinity(units) || units > int.MaxValue) { problem = "cash(" + cash + ") / price(" + price + ") = " + units + " units is beyond the int range"; return 0; }
			return (int)units;
		}

		/// <summary>SS-OVF: the ATR(length) read behind a minimum stop is only valid from bar <paramref name="length"/> on: _ATR seeds with a simple average at CurrentBar == length and
		/// before that returns true range / length (far too small, so a stop floored on it sizes huge).</summary>
		public static bool atrWarm(int currentBar, int length)
		{
			return length > 0 && currentBar >= length;
		}
		// </rb-pure>

		/// <summary>
		/// Takes a desired qty and reduces it if that quantity would consume more than maxEquityFraction of available equity at the given unitNotional.
		/// Caps qty so qty * unitNotional <= equityAvailable(maxEquityFraction). Stocks: unitNotional = price; futures: margin per contract.
		/// Example: equity available for this trade = $50,000, unit notional = $150 → max qty = floor(50,000 / 150) = 333. If your signal or
		///          risk model wanted 500 shares, this method forces it down to 333.
		/// Place in call chain or position entry:
		/// → signal / entry condition
		/// → risk-based qty(e.g.risk $ / stop distance)
		/// → volatility or ATR adjustment
		/// → capByNotional(...)          ← this method
		/// → min lot size / rounding / broker constraints
		/// → send order
		/// </summary>
		protected int capByNotional(int qty, double unitNotional, double maxEquityFraction)
		{
			if (qty <= 0 || unitNotional <= 0 || maxEquityFraction <= 0) return qty;
			double equity = equityAvailable(maxEquityFraction);
			int cap = Math.Max(0, (int)Math.Floor(equity / unitNotional));
			if (cap < qty) trace(ETraceLevel.Debug, $"capByNotional - qty({qty}) capped to {cap} unitNotional({unitNotional}) equity({equity})");
			return Math.Min(qty, cap);
		}

		/// <summary>
		/// Determine the position size based on a given entry price and a maximum equity per position as a percentage of the available equity.
		/// </summary>
		protected int equityBasedPositionSize(double entryPrice, double maxEquityPerPosPercent = 0.0d, bool useRoundLots = false, bool log = true)
		{
			int result = 0;
			if (entryPrice == 0.0d)
			{
				if (log)
				{
					trace(ETraceLevel.Debug, $"equityBasedPositionSize - entryPrice is zero returning result {result}");
					logSizeZero("equityBasedPositionSize", "entryPrice is zero");
				}
				return result;
			}

			double positionCash = equityAvailable(maxEquityPerPosPercent);
			string sizeProblem;
			result = unitsFromCash(positionCash, entryPrice, out sizeProblem);   //SS-OVF: no bare (int) cast
			if (sizeProblem != null && log) logSizeZero("equityBasedPositionSize", sizeProblem);
			int positionBeforeRoundLots = result;
			result = applyRoundLots(result, useRoundLots);
			if (log && result <= 0 && sizeProblem == null) logSizeZero("equityBasedPositionSize", $"equity({positionCash:0.00}) at fraction({maxEquityPerPosPercent}) / entryPrice({entryPrice}) = {positionBeforeRoundLots} units, roundLots({useRoundLots})");
			if (log && traceOn(ETraceLevel.Debug)) trace(ETraceLevel.Debug, $"equityBasedPositionSize - Equity({positionCash}) EntryPrice({entryPrice}) MaxEquityPercent({maxEquityPerPosPercent}) BeforeRoundLots({positionBeforeRoundLots}) Result/AfterRoundLots({result})");
			return result;
		}

		/// <summary>
		/// Position size based on the maximum risk equity per position as a percentage of equity,
		/// if given maxRiskEquityPerPosPercent is zero the risk based entry is ignored (default) and
		/// the full equity is used to compute the position size.
		/// ROUND LOT ORDERS - In order to facilitate good market fills for larger accounts you should use round lot orders
		///                    (multiples of 100) to align with the instritutional traders and market makers. Odd lot orders
		///                    can create slippage and poor fills.
		/// </summary>
		protected int equityBasedPositionSize(IInstrument bars, double maxEquityPerPosPercent = 0.0d, bool useRoundLots = false, bool log = true)
		{
			int result = 0;
			if (bars.Close[0] == 0.0d)
			{
				if (log)
				{
					trace(ETraceLevel.Debug, $"equityBasedPositionSize - bars close value is zero at time {bars.Time[0]:MM/dd/yyyy HH:mm:ss} returning result {result}");
					logSizeZero("equityBasedPositionSize", "bars close is zero");
				}
				return result;
			}

			double positionCash = equityAvailable(maxEquityPerPosPercent);
			string sizeProblem;
			result = unitsFromCash(positionCash, bars.Close[0], out sizeProblem);   //SS-OVF: no bare (int) cast
			if (sizeProblem != null && log) logSizeZero("equityBasedPositionSize", sizeProblem);
			int positionBeforeRoundLots = result;
			result = applyRoundLots(result, useRoundLots);
			if (log && result <= 0 && sizeProblem == null) logSizeZero("equityBasedPositionSize", $"equity({positionCash:0.00}) at fraction({maxEquityPerPosPercent}) / close({bars.Close[0]}) = {positionBeforeRoundLots} units, roundLots({useRoundLots})");
			if (log && traceOn(ETraceLevel.Debug)) trace(ETraceLevel.Debug, $"equityBasedPositionSize - Equity({positionCash}) BarsClose({bars.Close[0]}) MaxEquityPercent({maxEquityPerPosPercent}) BeforeRoundLots({positionBeforeRoundLots}) Result/AfterRoundLots({result})");
			return result;
		}

		/// <summary>
		/// Position size based on the maximum risk equity per position as a percentage of available equity.
		/// <paramref name="risk"/> is DOLLAR risk per unit (price distance × BigPointValue), not a price distance.
		/// </summary>
		protected int riskBasedPositionSize(double risk, double maxRiskEquityPerPosPercent, bool useRoundLots = false, bool log = true)
		{
			if (risk <= 0 || maxRiskEquityPerPosPercent <= 0)
			{
				if (log)
				{
					trace(ETraceLevel.Debug, $"riskBasedPositionSize risk or maxRiskEquityPerPosPercent not correct - Risk({risk}) MaxRiskEquityPerPosPercent({maxRiskEquityPerPosPercent})");
					logSizeZero("riskBasedPositionSize", $"risk per unit({risk}) and risk fraction({maxRiskEquityPerPosPercent}) must both be above 0");
				}
				return 0;
			}

			double positionCash = equityAvailable(maxRiskEquityPerPosPercent);
			if (positionCash <= 0.0)
			{
				if (log)
				{
					trace(ETraceLevel.Debug, $"riskBasedPositionSize zero equity available returning zero size");
					logSizeZero("riskBasedPositionSize", $"equity available at fraction({maxRiskEquityPerPosPercent}) is {positionCash:0.00}");
				}
				return 0;
			}

			double shares = positionCash / risk;
			if (double.IsInfinity(shares) || double.IsNaN(shares) || shares > int.MaxValue || shares < 0)
			{
				if (log)
				{
					trace(ETraceLevel.Warning, $"riskBasedPositionSize would result in overflow (possible data issue or very small risk) or negative shares returning zero - Risk({risk}) PositionCash({positionCash}) Shares({shares})");
					logSizeZero("riskBasedPositionSize", $"overflow or negative: risk per unit({risk}) positionCash({positionCash:0.00}) shares({shares})");
				}
				return 0;
			}

			int result = (int)Math.Floor(shares);
			result = applyRoundLots(result, useRoundLots);
			if (log && result <= 0) logSizeZero("riskBasedPositionSize", $"positionCash({positionCash:0.00}) at fraction({maxRiskEquityPerPosPercent}) / risk per unit({risk:0.00}) = {shares:0.###} units, roundLots({useRoundLots})");
			if (log && traceOn(ETraceLevel.Debug)) trace(ETraceLevel.Debug, $"riskBasedPositionSize - Risk({risk}) PositionCash({positionCash}) SharesBeforeRoundLots({(int)Math.Floor(shares)}) FinalSize({result})");
			return result;
		}

		/// <summary>
		/// Position size based on the maximum risk equity per position as a percentage of equity and a given stop loss price,
		/// using the instrument's last close (bars.Close[0]) as the entry price.
		/// </summary>
		protected int stopLossBasedPositionSize(IInstrument bars, double stopLossPrice, double maxRiskEquityPerPosPercent = 0.0d, bool useRoundLots = false, bool log = true)
		{
			return stopLossBasedPositionSize(bars, bars.Close[0], stopLossPrice, maxRiskEquityPerPosPercent, useRoundLots, log);
		}

		/// <summary>Units such that |entry - stop| * BigPointValue * units ≈ equity * riskFraction. BPV = 1 for stocks.</summary>
		protected int stopLossBasedPositionSize(IInstrument bars, double entryPrice, double stopLossPrice, double maxRiskEquityPerPosPercent, bool useRoundLots = false, bool log = true)
		{
			double bpv = bars.Info.BigPointValue;
			if (double.IsNaN(bpv) || double.IsInfinity(bpv) || bpv <= 0)
			{
				if (log)
				{
					trace(ETraceLevel.Warning, $"stopLossBasedPositionSize - BigPointValue({bpv}) invalid, returning 0");
					logSizeZero("stopLossBasedPositionSize", $"BigPointValue({bpv}) invalid");
				}
				return 0;
			}
			double dollarRiskPerUnit = Math.Abs(entryPrice - stopLossPrice) * bpv;
			return riskBasedPositionSize(dollarRiskPerUnit, maxRiskEquityPerPosPercent, useRoundLots, log);
		}

		/// <summary>
		/// Position size based on a specific percentage of the average volume traded over a given period and offset on the given instrument. The useRoundLots
		/// can be used if larger position sizes are expected and entries need to be taken in round lots with floor to the nearest lower 100 shares
		/// (round-lot friendly).
		/// </summary>
		protected int volumeBasedPositionSize(IInstrument bars, int volumePeriod, int volumePeriodOffset, double maxAvgVolumePercent, bool useRoundLots = false)
		{
			int result = 0; //do not enter a position if we do not have enough data to compute the average volume
			
			// CurrentBar is 1-based and MaxBarsBack-relative; the real limit is MaxBarsBack >= period + offset - 1.
			int deepest = volumePeriod + volumePeriodOffset - 1;
			if (deepest > ExecInfo.MaxBarsBack && !m_volumeMbbWarned)
			{
				m_volumeMbbWarned = true;   // field, reset in StartCalc
				trace(ETraceLevel.Warning, $"volumeBasedPositionSize - needs {deepest} bars back but MaxBarsBack is {ExecInfo.MaxBarsBack}");
			}

			double volumeAverage = 0.0;
			if (maxAvgVolumePercent > 0.0d && bars.CurrentBar >= 1 && deepest <= ExecInfo.MaxBarsBack)
			{
				volumeAverage = bars.Volume.Average(volumePeriod, volumePeriodOffset);
				result = (int)checked(Math.Round(volumeAverage * maxAvgVolumePercent, 0));
			}

			int beforeRoundLots = result;
			result = applyRoundLots(result, useRoundLots);
			if (result <= 0) logSizeZero("volumeBasedPositionSize", $"average volume({volumeAverage:0.##}) x maxAvgVolumePercent({maxAvgVolumePercent}) = {beforeRoundLots} units, roundLots({useRoundLots}); lookback needs {deepest} bars back (MaxBarsBack {ExecInfo.MaxBarsBack}, CurrentBar {bars.CurrentBar})");
			if (traceOn(ETraceLevel.Debug)) trace(ETraceLevel.Debug, $"volumeBasedPositionSize - CurrentBar({bars.CurrentBar}) VolumeLength({volumePeriod}) VolumePeriodOffset({volumePeriodOffset}) Average({volumeAverage}) AvgVolumeWithMaxPercentage({volumeAverage * maxAvgVolumePercent}) SizeBeforeRoundLots({beforeRoundLots}) RoundedSize({result})");
			return result;
		}

		/// <summary>
		/// Computes the average true range of the instrument over a given length.
		/// NOTE: This function is not optimized for performance and should be used cautiosly.
		/// </summary>
		/// <remarks>CS-9: reads Close[length], so it needs CurrentBar > length and MaxBarsBack >= length + 1.</remarks>
		protected double averageTrueRange(IInstrument bars, int length)
		{
			if (bars.CurrentBar <= length) return 0.0d;

			double sum = 0.0;
			for (int i = 0; i < length; i++)
			{
				double tr = Math.Max(bars.High[i] - bars.Low[i], Math.Max(Math.Abs(bars.High[i] - bars.Close[i + 1]), Math.Abs(bars.Low[i] - bars.Close[i + 1])));
				sum += tr;
			}

			return sum / length;
		}

		/// <summary>
		/// Checks whether a price is within range from the moving average of given length and a specific factor of ATR's.
		/// </summary>
		protected bool isWithinAverageRange(IInstrument bars, int maLength, int atrLength, double atrFactor)
		{
			if (bars.CurrentBar < maLength || bars.CurrentBar < atrLength) return false;
			return Math.Abs(bars.Close[0] - bars.Close.Average(maLength)) < averageTrueRange(bars, atrLength) * atrFactor;
		}

		/// <summary>
		/// Calculates the number of calendar days between two dates.
		/// </summary>
		protected int calendarDayCount(DateTime entryDate, DateTime currentDateTime)
		{
			if (entryDate.Date > currentDateTime.Date) throw new ArgumentException("entryDate must always be smaller than currentDateTime");
			//NOTE: We use only the dates and not times as TimeSpan will count complete 24-hour periods when time is involved leading to off-by-1 errors,
			//      we are only interested in the days without too much consideration for the time. E.g. 2024-05-01 14:00 to 2024-05-02 10:00 would
			//      return 0 instead of 1 when time is involved since there has not elapsed a 24-hour period between the two while 2024-05-01 to 2024-05-02
			//      would return 1 as we expect irrespective of time.
			return (currentDateTime.Date - entryDate.Date).Days;
		}

		/// <summary>
		/// RB-15: finds the bar of <paramref name="daily"/> whose Time.Date equals <paramref name="date"/>.Date, among the bars whose Time is
		/// &lt;= Bars.Time[0] (no lookahead), and returns its bars-ago index. False (ago = -1) when that date has no such bar in the lookback.
		/// </summary>
		protected bool dailyBarForDate(IInstrument daily, DateTime date, out int ago)
		{
			DateTime now = Bars.Time[0];
			ago = findDailyBarAgo(i => daily.Time[i], dailyLookback(daily), now, date);
			trace(ETraceLevel.Debug, $"dailyBarForDate - date({date:yyyy-MM-dd}) now({now:yyyy-MM-dd HH:mm}) daily[0]({daily.Time[0]:yyyy-MM-dd HH:mm}) ago({ago})");
			return ago >= 0;
		}

		/// <summary>
		/// RB-15/16: the date of the most recent <paramref name="daily"/> bar dated before <paramref name="date"/>.Date (no lookahead), i.e. the
		/// previous trading date as the daily data stream sees it; DateTime.MinValue when there is none in the lookback.
		/// </summary>
		protected DateTime previousTradingDate(IInstrument daily, DateTime date)
		{
			int ago = findPreviousDailyBarAgo(i => daily.Time[i], dailyLookback(daily), Bars.Time[0], date);
			return ago >= 0 ? daily.Time[ago].Date : DateTime.MinValue;
		}

		private int dailyLookback(IInstrument daily)
		{
			return Math.Max(0, Math.Min(barsAvailable(daily), ExecInfo.MaxBarsBack));   //never index past the first bar or MaxBarsBack
		}

		/// <summary>
		/// RB-43/MBB: true when <paramref name="bars"/> can be read <paramref name="length"/> bars deep starting <paramref name="offset"/> bars back
		/// (Lowest/Highest/Average(length, offset) touch indexes offset .. offset+length-1) without going past the first bar or MaxBarsBack.
		/// Guard every deep multi-bar read with this (or clampedBarsBack): MC disables the study with "Tried to reference back more bars (N) than
		/// allowed by MaxBarsBack" (N = MaxBarsBack + 1) otherwise, and a CurrentBar guard on the result does not stop the read itself.
		/// Warns once per <paramref name="tag"/> when MaxBarsBack (not a short history) is what blocks the read.
		/// </summary>
		protected bool hasBarsBack(IInstrument bars, int length, int offset, string tag)
		{
			bool ok = canReadBack(barsAvailable(bars), ExecInfo.MaxBarsBack, length, offset);
			if (!ok) warnMbbLimited(bars, length, offset, tag);
			return ok;
		}

		/// <summary>
		/// RB-43/MBB: how many bars of <paramref name="bars"/> exist up to the current one. NOT CurrentBar: CurrentBar is relative to the first calculated
		/// bar of that stream (MultiCharts starts the study MaxBarsBack bars into every stream), so on a secondary daily stream it is 1, 2, 3 ... at the
		/// first calculated 5m bar although MaxBarsBack daily bars already exist and can be read. MultiCharts staff: FullSymbolData.Current = CurrentBar +
		/// ExecInfo.MaxBarsBack; take the larger of that and the reported FullSymbolData.Current. Use this, not CurrentBar, for "do enough bars exist".
		/// </summary>
		protected int barsAvailable(IInstrument bars)
		{
			return availableBars(bars.CurrentBar, bars.FullSymbolData.Current, ExecInfo.MaxBarsBack);
		}

		/// <summary>RB-43/MBB: the longest length (0 when none) that can be read from <paramref name="bars"/> at <paramref name="offset"/>; at most <paramref name="length"/>.</summary>
		protected int clampedBarsBack(IInstrument bars, int length, int offset, string tag)
		{
			int available = maxReadLength(barsAvailable(bars), ExecInfo.MaxBarsBack, offset);
			if (available < length) warnMbbLimited(bars, length, offset, tag);
			return Math.Max(0, Math.Min(length, available));
		}

		/// <summary>One MaxBarsBack Warning per tag per run (the set is cleared in StartCalc). True when the caller should write the line.</summary>
		protected bool warnMbbOnce(string tag)
		{
			return m_mbbWarnedTags.Add(tag ?? "");
		}

		private void warnMbbLimited(IInstrument bars, int length, int offset, string tag)
		{
			int needed = length + Math.Max(0, offset) - 1;
			if (needed <= ExecInfo.MaxBarsBack || !warnMbbOnce(tag)) return;   //short history: normal during warm-up, no warning
			trace(ETraceLevel.Warning, $"{tag} - needs {needed} bars back (length {length}, offset {offset}) but MaxBarsBack is {ExecInfo.MaxBarsBack}; the read is skipped. Raise MaxBarsBack to at least {needed} to use it.");
		}

		/// <summary>
		/// RB-43/diag: counts that an entry filter rejected (or that an entry was sent) on this bar, keyed by <paramref name="key"/> (e.g.
		/// "marketMode=Consolidating", "momentum", "ENTRY"). Nothing is written per bar: one Info line "filter summary yyyy-MM-dd: key=n, ..." is
		/// traced when the trading day changes, and one run total from StopCalc, so a 0-trade run says which filter stopped the entries.
		/// </summary>
		protected void filterTally(string key) { filterTally(key, null); }

		/// <summary>
		/// RB-43/diag plus skip-log detail: counts the filter key (including ENTRY) in the filter summary, and when
		/// <paramref name="detail"/> is set and this is the first time today that key was counted, writes one
		/// "SKIP key: detail" line. ENTRY is never a skip. Filter rejects are not also counted in SkipTally (that would
		/// duplicate the filter summary).
		/// </summary>
		protected void filterTally(string key, string detail)
		{
			if (!traceOn(ETraceLevel.Info)) return;
			string line = m_filterTally.Add(tradingDayKey(Bars.Time[0]), key);
			if (line != null) trace(ETraceLevel.Info, line);
			if (detail != null && key != "ENTRY" && m_filterTally.LastWasFirst)
				trace(ETraceLevel.Info, "SKIP " + key + ": " + detail);
		}

		private void flushFilterDay()
		{
			if (!traceOn(ETraceLevel.Info)) return;
			string line = m_filterTally.OnDay(tradingDayKey(Bars.Time[0]));
			if (line != null) trace(ETraceLevel.Info, line);
		}

		private void flushFilterTally()
		{
			if (!traceOn(ETraceLevel.Info)) return;
			string line = m_filterTally.FlushDay();
			if (line != null) trace(ETraceLevel.Info, line);
			string run = m_filterTally.RunLine();
			if (run != null) trace(ETraceLevel.Info, run);
		}

		// <rb-pure> RB-43/MBB
		/// <summary>RB-43/MBB: bars that exist up to the current one = max(FullSymbolData.Current, CurrentBar + MaxBarsBack); CurrentBar alone is relative to the first calculated bar.</summary>
		public static int availableBars(int currentBar, int fullSymbolCurrent, int maxBarsBack)
		{
			return Math.Max(fullSymbolCurrent, currentBar + maxBarsBack);
		}

		/// <summary>RB-43/diag: per-trading-day and per-run counters of entry-filter outcomes. Add returns the previous day's summary line when the day changes.</summary>
		public sealed class RejectTally
		{
			private DateTime m_day = DateTime.MinValue;
			private bool m_runDirty;
			private readonly System.Collections.Generic.SortedDictionary<string, int> m_dayCounts = new System.Collections.Generic.SortedDictionary<string, int>(StringComparer.Ordinal);
			private readonly System.Collections.Generic.SortedDictionary<string, int> m_runCounts = new System.Collections.Generic.SortedDictionary<string, int>(StringComparer.Ordinal);

			public bool LastWasFirst { get; private set; }

			public void Reset() { m_day = DateTime.MinValue; m_dayCounts.Clear(); m_runCounts.Clear(); m_runDirty = false; LastWasFirst = false; }

			/// <summary>Call on each bar: when the trading day has moved on, returns the finished day's summary (null if nothing was counted).</summary>
			public string OnDay(DateTime day)
			{
				if (day == m_day) return null;
				string line = FlushDay();
				m_day = day;
				return line;
			}

			public string Add(DateTime day, string key)
			{
				string line = null;
				if (day != m_day) { line = FlushDay(); m_day = day; }
				Bump(m_dayCounts, key); Bump(m_runCounts, key); m_runDirty = true;
				LastWasFirst = m_dayCounts[key] == 1;
				return line;
			}

			/// <summary>The current day's summary line (null when nothing was counted); clears the day.</summary>
			public string FlushDay()
			{
				string line = m_dayCounts.Count == 0 ? null : "filter summary " + m_day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) + ": " + Join(m_dayCounts);
				m_dayCounts.Clear();
				return line;
			}

			/// <summary>The run total line, once: null when nothing was counted since the last RunLine (RUN-END and StopCalc both ask).</summary>
			public string RunLine()
			{
				if (m_runCounts.Count == 0 || !m_runDirty) return null;
				m_runDirty = false;
				return "filter summary (run): " + Join(m_runCounts);
			}

			private static void Bump(System.Collections.Generic.SortedDictionary<string, int> d, string key) { int n; d.TryGetValue(key, out n); d[key] = n + 1; }
			private static string Join(System.Collections.Generic.SortedDictionary<string, int> d)
			{
				var sb = new System.Text.StringBuilder();
				foreach (var kv in d) { if (sb.Length > 0) sb.Append(", "); sb.Append(kv.Key).Append('=').Append(kv.Value); }
				return sb.ToString();
			}
		}

		/// <summary>
		/// RB-43/MBB: the longest read (number of bars) allowed starting <paramref name="offset"/> bars back. Indexes offset .. offset+len-1 must be
		/// &lt;= availableBars-1 (availableBars: see availableBars(); not the stream-relative CurrentBar) and &lt;= maxBarsBack (MC allows index maxBarsBack, errors on maxBarsBack+1).
		/// </summary>
		public static int maxReadLength(int availableBars, int maxBarsBack, int offset)
		{
			if (offset < 0) offset = 0;
			return Math.Max(0, Math.Min(availableBars - offset, maxBarsBack - offset + 1));
		}

		/// <summary>RB-43/MBB: whether a length-bar read starting <paramref name="offset"/> bars back stays inside the available bars and MaxBarsBack.</summary>
		public static bool canReadBack(int availableBars, int maxBarsBack, int length, int offset)
		{
			return length >= 1 && length <= maxReadLength(availableBars, maxBarsBack, offset);
		}

		/// <summary>RB-43/MBB: lowest of at(offset .. offset+length-1), or 0.0 (the "not available" value the entry filters already test for) when not readable.</summary>
		public static double lowestWithin(Func<int, double> at, int availableBars, int maxBarsBack, int length, int offset)
		{
			if (!canReadBack(availableBars, maxBarsBack, length, offset)) return 0.0;
			double low = double.MaxValue;
			for (int i = offset; i < offset + length; ++i) low = Math.Min(low, at(i));
			return low;
		}
		// </rb-pure>

		// <rb-pure> RB-15
		/// <summary>RB-15: bars-ago of the first bar (index 0 = newest) with Time &lt;= now and Time.Date == date.Date; -1 if none.</summary>
		public static int findDailyBarAgo(Func<int, DateTime> timeAt, int count, DateTime now, DateTime date)
		{
			for (int i = 0; i < count; ++i)
			{
				DateTime t = timeAt(i);
				if (t > now) continue;                 //no lookahead: a bar stamped after the current bar is not visible yet
				if (t.Date == date.Date) return i;
				if (t.Date < date.Date) return -1;     //walked past the date: no bar for it (holiday, gap)
			}
			return -1;
		}

		/// <summary>RB-15/16: bars-ago of the newest bar with Time &lt;= now and Time.Date &lt; date.Date; -1 if none.</summary>
		public static int findPreviousDailyBarAgo(Func<int, DateTime> timeAt, int count, DateTime now, DateTime date)
		{
			for (int i = 0; i < count; ++i)
			{
				DateTime t = timeAt(i);
				if (t <= now && t.Date < date.Date) return i;
			}
			return -1;
		}
		// </rb-pure>

		// <rb-pure> #176 stub-instance stamp
		/// <summary>#176: a default DateTime (0001-01-01 / MinValue) is not a chart bar stamp.</summary>
		public static bool isTraceStampTime(DateTime t)
		{
			return t != DateTime.MinValue && t.Year > 1;
		}

		/// <summary>#176: a trace may be written only when the bar time is real and the symbol is non-empty. Stub or design-time instances fail this.</summary>
		public static bool isTraceStampReady(DateTime barTime, string symbol)
		{
			return isTraceStampTime(barTime) && !string.IsNullOrEmpty(symbol);
		}

		/// <summary>#176: the values trace() will actually stamp. StartCalc is never on the calc thread; Bars.Time[0] and
		/// Bars.Info.Name may already be set, but off-thread trace() still writes LastCalcBarTime (0001-01-01) and a blank symbol.</summary>
		public static bool isTraceStampReadyForWrite(bool onCalcThread, DateTime barsTime, string barsName, DateTime lastCalcBarTime, string cachedSymbol)
		{
			DateTime t = DateTime.MinValue;
			string symbol = null;
			if (onCalcThread)
			{
				t = barsTime;
				symbol = barsName;
			}
			if (!isTraceStampTime(t)) t = lastCalcBarTime;
			if (string.IsNullOrEmpty(symbol)) symbol = cachedSymbol;
			return isTraceStampReady(t, symbol);
		}
		// </rb-pure>

		/// <summary>
		/// Calculates the number of trading days between two dates using the US stock market calendar.
		/// NOTE: This will not work correctly for non-US markets and non-equities that trade over the weekends, e.g. Forex.
		/// </summary>
		protected int tradingDayCount(DateTime entryDate, DateTime currentDateTime)
		{
			if (entryDate.Date > currentDateTime.Date) throw new ArgumentException("entryDate must always be smaller than currentDateTime");
			DateTime date = currentDateTime.Date; //IMPORTANT: Holidays below ignore the Time component so we must use DateOnly component.
			int count = 0;

			if (!m_tradingDayWarned && Bars.Info.Category != ESymbolCategory.Stock)
			{
				m_tradingDayWarned = true;
				trace(ETraceLevel.Warning, "tradingDayCount - WARNING - ExitDays used with non-stock object using TradingDays specification calculated around stock market calendar.");
			}

			while (date.Date > entryDate.Date)
			{
				if (!isTradingHoliday(date) && date.DayOfWeek != DayOfWeek.Saturday && date.DayOfWeek != DayOfWeek.Sunday) count++;
				date = date.AddDays(-1);
			}

			return count;
		}

		/// <summary>
		/// Spec VPF-6 (Rev 2.1, calendar by asset class): non-trading weekday for tradingDayCount. Default: the NYSE calendar
		/// (unchanged). _VolumeProfileFuturesBase overrides it with the CME Globex closures.
		/// </summary>
		protected virtual bool isTradingHoliday(DateTime date)
		{
			return m_holidays.isHoliday(date);
		}

		/// <summary>
		/// Lowest low of today plus the previous <paramref name="daysBack"/> trading days (tradingDayKey, i.e. Globex days for futures).
		/// daysBack = 0 → today's low; daysBack = 1 → min(today, previous day). includeToday = false excludes today.
		/// E.g. 1 day back would be the previous trading day, if days back is set to 0 it will return the current day low.
		/// </summary>
		protected Tuple<DateTime, double> recentLow(int daysBack, DateTime? earliestDateTime = null, bool includeToday = true)
		{
			if (daysBack == 0) return new Tuple<DateTime, double>(IntradayLowTime, IntradayLow);
			double low = includeToday ? IntradayLow : double.MaxValue;
			DateTime lowBarTime = includeToday ? IntradayLowTime : DateTime.MinValue;
			int daysProcessed = 0;
			DateTime startDate = tradingDayKey(Bars.Time[0]);
			DateTime lastDate = startDate;

			for (int i = 0; i < Bars.CurrentBar; i++)
			{
				DateTime day = tradingDayKey(Bars.Time[i]);
				if (day != lastDate)
				{
					daysProcessed++;
					lastDate = day;
				}

				if (daysProcessed > daysBack || earliestDateTime?.CompareTo(Bars.Time[i]) > 0)
					break;

				if (day != startDate && low > Bars.Low[i])
				{
					low = Bars.Low[i];
					lowBarTime = Bars.Time[i];
				}

				if (i == ExecInfo.MaxBarsBack - 1)
				{
					if (warnMbbOnce("recentLow") && traceOn(ETraceLevel.Warning)) trace(ETraceLevel.Warning, $"recentLow - Reached MaxBarsBack looking {daysBack} days back at index {i} with low {low} that might be incorrect.");
					break;
				}
			}

			return new Tuple<DateTime, double>(lowBarTime, low);
		}

		/// <summary>
		/// Highest high of today plus the previous <paramref name="daysBack"/> trading days (tradingDayKey, i.e. Globex days for futures).
		/// daysBack = 0 → today's high; daysBack = 1 → max(today, previous day). includeToday = false excludes today.
		/// E.g. 1 day back would be the previous trading day, if days back is set to 0 it will return the current day high.
		/// </summary>
		protected Tuple<DateTime, double> recentHigh(int daysBack, DateTime? earliestDateTime = null, bool includeToday = true)
		{
			if (daysBack == 0) return new Tuple<DateTime, double>(IntradayHighTime, IntradayHigh);
			double high = includeToday ? IntradayHigh : double.MinValue;
			DateTime highBarTime = includeToday ? IntradayHighTime : DateTime.MinValue;
			int daysProcessed = 0;
			DateTime startDate = tradingDayKey(Bars.Time[0]);
			DateTime lastDate = startDate;

			for (int i = 0; i < Bars.CurrentBar; i++)
			{
				DateTime day = tradingDayKey(Bars.Time[i]);
				if (day != lastDate)
				{
					daysProcessed++;
					lastDate = day;
				}

				if (daysProcessed > daysBack || earliestDateTime?.CompareTo(Bars.Time[i]) > 0)
					break;

				if (day != startDate && high < Bars.High[i])
				{
					high = Bars.High[i];
					highBarTime = Bars.Time[i];
				}

				if (i == ExecInfo.MaxBarsBack - 1)
				{
					if (warnMbbOnce("recentHigh") && traceOn(ETraceLevel.Warning)) trace(ETraceLevel.Warning, $"recentHigh - Reached MaxBarsBack looking {daysBack} days back at index {i} with high {high} that might be incorrect.");
					break;
				}
			}

			return new Tuple<DateTime, double>(highBarTime, high);
		}

		/// <summary>
		/// Finds the most recent entry order that completed the entry for the given name, so if there are multiple fills
		/// this would return the time of the last order the completed the entry.
		/// NOTE: This method performs a cached read, so if you run into issues try the non-cached version below.
		/// </summary>
		/// <param name="entryOrderNames">List of entry orders to determine the entry time for</param>
		/// <returns></returns>
		public DateTime orderEntryTime(params String[] entryOrderNames)
		{
			int bar = Bars.FullSymbolData.Current;
			bool closed = Bars.Status == EBarState.Close;
			string key = entryOrderNames == null ? "" : string.Join("\u001f", entryOrderNames);
			//real-time: the result comes from the shared TradeManager snapshot, so it can only change when the snapshot is
			//refreshed; key the cache on the refresh stamp (CS-19). Backtest: Positions only change per bar/state.
			long snapshot = 0;
			if (Environment.IsRealTimeCalc)
			{
				refreshTradeManagerIfNeeded();
				snapshot = System.Threading.Interlocked.Read(ref s_lastTradeManagerRefreshTicks);
			}
			if (bar == m_entryCacheBar && closed == m_entryCacheClosed && key == m_entryCacheKey && snapshot == m_entryCacheSnapshot)
				return m_entryCacheValue;
			DateTime result = orderEntryTimeUncached(entryOrderNames);
			m_entryCacheBar = bar; m_entryCacheClosed = closed; m_entryCacheKey = key; m_entryCacheValue = result; m_entryCacheSnapshot = snapshot;
			return result;
		}

		/// <summary>
		/// Finds the most recent entry order that completed the entry for the given name, so if there are multiple fills
		/// this would return the time of the last order the completed the entry.
		/// NOTE: This method does a hard by-pass of the above caching mechnism and always reads from the TradeManager.
		/// </summary>
		/// <param name="entryOrderNames">List of entry orders to determine the entry time for</param>
		/// <returns></returns>
		public DateTime orderEntryTimeUncached(params String[] entryOrderNames)
		{
			return entryTimeCore(EOrderNameMatch.Contains, entryOrderNames);
		}

		/// <summary>CS-5: how order names are matched. Contains is today's behaviour ("LE" also matches "LE2").</summary>
		public enum EOrderNameMatch { Contains = 0, Exact = 1, Prefix = 2 }

		/// <summary>CS-5: order-name match under <paramref name="mode"/> (ordinal, case-sensitive like the existing Contains).</summary>
		protected static bool orderNameMatches(string orderName, string wanted, EOrderNameMatch mode)
		{
			if (string.IsNullOrEmpty(wanted) || orderName == null) return false;
			switch (mode)
			{
				case EOrderNameMatch.Exact: return string.Equals(orderName, wanted, StringComparison.Ordinal);
				case EOrderNameMatch.Prefix: return orderName.StartsWith(wanted, StringComparison.Ordinal);
				default: return orderName.Contains(wanted);
			}
		}

		/// <summary>CS-5: orderEntryTime with an explicit name match mode (not cached).</summary>
		public DateTime orderEntryTime(EOrderNameMatch matchMode, params String[] entryOrderNames)
		{
			return entryTimeCore(matchMode, entryOrderNames);
		}

		private DateTime entryTimeCore(EOrderNameMatch matchMode, String[] entryOrderNames)
		{
			if (entryOrderNames == null) entryOrderNames = new string[0];
			//add special handling for backtesting just returning entry order time of last open trade
			if (!Environment.IsRealTimeCalc)
			{
				var position = Positions[0];
				if (position.OpenTrades.Count > 0)
				{
					var lastOpenTrade = position.OpenTrades
							.Where(t => t.EntryOrder != null &&
													entryOrderNames.Any(name => orderNameMatches(t.EntryOrder.Name, name, matchMode)))
							.OrderByDescending(t => t.EntryOrder?.Time ?? DateTime.MinValue)
							.FirstOrDefault();

					if (lastOpenTrade?.EntryOrder != null)
					{
						DateTime btEntryTime = lastOpenTrade.EntryOrder.Time;
						if (traceOn(ETraceLevel.Debug)) trace(ETraceLevel.Debug, $"EntryTime backtest {btEntryTime:yyyy-MM-dd HH:mm:ss} (matched order(s): {string.Join("; ", entryOrderNames)})");
						return btEntryTime;
					}
				}
				return DateTime.MinValue;
			}

			//refresh orders based on symbol and timeframe
			refreshTradeManagerIfNeeded();
			DateTime? entryLastFill;
			string window;
			lock (s_tradingDataLock)
			{
				ITradingData td = tradingData;   // refreshes if needed (re-entrant lock)
				if (td == null) return DateTime.MinValue;   // TradeManager not loaded (e.g. real-time without auto trading)
				td.Orders.IntervalFltr.Set(DateTime.Now.AddDays(-DEFAULT_ENTRY_EXIT_LOOKBACK), DateTime.Now.AddHours(1)); // negative value is correct, we want to look backward
				td.Orders.SymbolFltr.CurrentValue = this.Bars.Info.Name;
				entryLastFill = td.Orders.Items
														.Where(o => o.SymbolStr == Bars.Info.Name
																		 && entryOrderNames.Any(name => orderNameMatches(o.Name, name, matchMode))
																		 && o.State == ETM_OrderState.eTM_OS_Filled
																		 && o.LeftContracts == 0)
														.Select(o => o.FinalDT ?? o.GeneratedDT)
														.Where(dt => dt > DateTime.MinValue)
														.OrderByDescending(dt => dt)
														.FirstOrDefault();             // materialized inside the lock
				window = $"{td.Orders.IntervalFltr.From},{td.Orders.IntervalFltr.To}";
			}

			if (entryLastFill == null || entryLastFill.Value == DateTime.MinValue)
			{
				if (traceOn(ETraceLevel.Debug)) trace(ETraceLevel.Debug, $"EntryTime - no fills found for order names: [{String.Join("; ", entryOrderNames)}] DateInterval({window}).");
				return DateTime.MinValue;
			}

			return entryLastFill.Value;
		}

		public DateTime orderExitTime(EMarketPositionSide side, EUseFill useFill = EUseFill.Last)
		{
			return exitTimeCore(side, useFill, DateTime.MinValue, null);
		}

		/// <summary>
		/// CS-5: exit time of the current round trip only. Exits before <paramref name="notBefore"/> are ignored (DateTime.MinValue
		/// = the entry time of the position the exits belong to); when names are given only exits whose name contains one of
		/// them count. Use this so a real-time query does not return a previous trade's exit.
		/// Real time: the default notBefore is the position's entry time in bar time; TradeManager fill times (FinalDT) are PC
		/// local time. On a chart whose time zone is not the PC zone pass notBefore in PC local time.
		/// </summary>
		public DateTime orderExitTime(EMarketPositionSide side, EUseFill useFill, DateTime notBefore, params string[] exitOrderNames)
		{
			if (notBefore == DateTime.MinValue) notBefore = exitPositionEntryTime();
			return exitTimeCore(side, useFill, notBefore, exitOrderNames != null && exitOrderNames.Length > 0 ? exitOrderNames : null);
		}

		/// <summary>CS-5: entry time of the position whose exits orderExitTime reads (open position with partial exits, else the last closed one).</summary>
		private DateTime exitPositionEntryTime()
		{
			IMarketPosition pos = null;
			try
			{
				if (CurrentPosition.ClosedTrades.Count > 0 || CurrentPosition.OpenTrades.Count > 0) pos = CurrentPosition;
				if ((pos == null || pos.ClosedTrades.Count == 0) && Positions.Count > 1 && CurrentPosition.OpenTrades.Count == 0) pos = Positions[1];
			}
			catch { }
			if (pos == null) return DateTime.MinValue;
			DateTime first = DateTime.MaxValue;
			if (pos.OpenTrades != null) foreach (var t in pos.OpenTrades) if (t.EntryOrder != null && t.EntryOrder.Time < first) first = t.EntryOrder.Time;
			if (pos.ClosedTrades != null) foreach (var t in pos.ClosedTrades) if (t.EntryOrder != null && t.EntryOrder.Time < first) first = t.EntryOrder.Time;
			return first == DateTime.MaxValue ? DateTime.MinValue : first;
		}

		private DateTime exitTimeCore(EMarketPositionSide side, EUseFill useFill, DateTime notBefore, string[] exitOrderNames)
		{
			//add special handling for backtesting just returning entry order time of last open trade
			if (!Environment.IsRealTimeCalc)
			{
				IMarketPosition pos = null;
				if (CurrentPosition.ClosedTrades.Count > 0) pos = CurrentPosition;   // partial exits of the open position
				else if (Positions.Count > 1) pos = Positions[1];                    // last closed position (Positions[0] == CurrentPosition)

				if (pos == null || pos.ClosedTrades.Count == 0) return DateTime.MinValue;
				if (side != EMarketPositionSide.Flat && pos.Side != side) return DateTime.MinValue;

				DateTime first = DateTime.MaxValue, last = DateTime.MinValue;

				foreach (var t in pos.ClosedTrades)
				{
					if (t.ExitOrder == null) continue;
					DateTime x = t.ExitOrder.Time;
					if (x < notBefore) continue;   // CS-5
					if (exitOrderNames != null && !exitOrderNames.Any(n => orderNameMatches(t.ExitOrder.Name, n, EOrderNameMatch.Contains))) continue;
					if (x < first) first = x;
					if (x > last) last = x;
				}

				if (last == DateTime.MinValue && (notBefore != DateTime.MinValue || exitOrderNames != null)) return DateTime.MinValue;   // CS-5: every exit filtered out
				return useFill == EUseFill.First ? first : last;
			}

			//nothing to do for flat side, needs to be long or short
			if (side == EMarketPositionSide.Flat)
			{
				if (traceOn(ETraceLevel.Warning)) trace(ETraceLevel.Warning, $"ExitTime - position side set to flat, nothing to do.");
				return DateTime.MinValue;
			}

			//determine exit order type (opposite of entry action)
			ETM_OrderAction orderAction = side == EMarketPositionSide.Long ? ETM_OrderAction.eTM_OA_Sell : ETM_OrderAction.eTM_OA_Buy;

			//refresh orders based on symbol and timeframe (same pattern as EntryTime): the filters live on the shared static
			//TradeManager snapshot so set them and materialize the query under the same lock (CS-06)
			refreshTradeManagerIfNeeded();
			List<DateTime> exitFillTimes;
			string window;
			lock (s_tradingDataLock)
			{
				ITradingData td = tradingData;   // refreshes if needed (re-entrant lock)
				if (td == null) return DateTime.MinValue;   // TradeManager not loaded (e.g. real-time without auto trading)
				td.Orders.IntervalFltr.Set(DateTime.Now.AddDays(-DEFAULT_ENTRY_EXIT_LOOKBACK), DateTime.Now); // negative value is correct, we want to look backward
				td.Orders.SymbolFltr.CurrentValue = this.Bars.Info.Name;

				//get all filled exit orders for this instrument
				exitFillTimes = td.Orders.Items
						.Where(o =>
								(o.SymbolStr == Bars.Info.Name)
								&& o.State == ETM_OrderState.eTM_OS_Filled
								&& o.Action == orderAction
								&& o.LeftContracts == 0
								&& (exitOrderNames == null || exitOrderNames.Any(n => orderNameMatches(o.Name, n, EOrderNameMatch.Contains)))   // CS-5
						)
						.Select(o => o.FinalDT ?? o.GeneratedDT)  //FinalDT = actual broker fill time
						.Where(dt => dt > DateTime.MinValue && dt >= notBefore)
						.OrderBy(dt => dt)                        //sort chronological to find first/last exit
						.ToList();                                // materialized inside the lock
				window = $"{td.Orders.IntervalFltr.From},{td.Orders.IntervalFltr.To}";
			}

			//make sure we found filled orders
			if (exitFillTimes.Count == 0)
			{
				if (traceOn(ETraceLevel.Warning)) trace(ETraceLevel.Warning, $"ExitTime - no fills found: OrderAction({orderAction}) DateInterval({window}).");
				return DateTime.MinValue;
			}

			return useFill == EUseFill.First ? exitFillTimes.First() : exitFillTimes.Last();
		}

		protected void refreshTradeManagerIfNeeded()
		{
			if (!Environment.IsAutoTradingMode)
				return;

			//avoid lock contention if refresh not required
			long last = System.Threading.Interlocked.Read(ref s_lastTradeManagerRefreshTicks);
			if (s_tradingData != null && DateTime.Now.Ticks - last <= DEFAULT_TRADE_MANAGER_REFRESH_INTERVAL.Ticks)
				return;

			lock (s_tradingDataLock)
			{
				if (s_tradingData == null || DateTime.Now.Ticks - System.Threading.Interlocked.Read(ref s_lastTradeManagerRefreshTicks) > DEFAULT_TRADE_MANAGER_REFRESH_INTERVAL.Ticks)
				{
					if (traceOn(ETraceLevel.Debug)) trace(ETraceLevel.Debug, $"refreshTradeManagerIfNeeded - refreshing trade manager LastRefresh({new DateTime(System.Threading.Interlocked.Read(ref s_lastTradeManagerRefreshTicks))}) CurrentTime({DateTime.Now})");
					TradeManager.ProcessEvents();
					s_tradingData = TradeManager.TradingData;
					System.Threading.Interlocked.Exchange(ref s_lastTradeManagerRefreshTicks, DateTime.Now.Ticks);
				}
			}
		}

		// ---- GX-2 (specs/generic-exit-manager-spec.md rev 1.1 §8.1). Opt-in. A strategy that never calls these is unchanged. ----

		/// <summary>Embedded GX settings. Default is EntryProvided. Set fields in Create before exitPlan. Not an [Input].</summary>
		protected ExitConfig GxConfig { get { return m_gxCfg; } }

		/// <summary>Order-name prefix for the GX orders (&lt;prefix&gt;LS / SS / LT1 / ST1 / LT / ST / LX / SX). Set before createGxOrders.</summary>
		protected string GxOrderPrefix { get { return m_gxPrefix; } set { m_gxPrefix = string.IsNullOrEmpty(value) ? "GX" : value; } }

		/// <summary>Minutes to the next news event. NaN = no news exit. The host sets it before exitBar. Not read unless GX is on.</summary>
		protected double GxMinutesToNews { get; set; } = double.NaN;

		/// <summary>PS-02 (spec 01 section 5 FailedBreakExit / EX-10): when true, exitBar passes ExitBar.Invalidate to GX, which exits at
		/// market with reason INVALIDATE in its precedence order (after stop and target). The host sets it before exitBar and clears it when flat.</summary>
		protected bool GxInvalidate { get; set; }

		/// <summary>PS-02 (EX-05 structural trail): with TrailMode = BarExtreme, a host level that replaces Bars.Low[0] (long) / Bars.High[0]
		/// (short) as the trail extreme. GX still moves it one tick, caps it one tick inside the close and only tightens.
		/// NaN (default) = the bar extreme; -Infinity / +Infinity = no trail move this bar.</summary>
		protected double GxTrailLow { get; set; } = double.NaN;
		protected double GxTrailHigh { get; set; } = double.NaN;

		/// <summary>Read-only view of the embedded GX position (T1Filled, T1Skipped, TrailOn, BeDone, Stop, Qty...) while GX manages one; null otherwise.</summary>
		protected ExitPosition GxPosition { get { return m_gxGate.EngineOpen ? m_gxPos : null; } }

		/// <summary>The reason GX logged for the last embedded close (STOP, T1, FLATBY, INVALIDATE, NEWS...), captured before exitBar clears it.</summary>
		protected string GxLastCloseReason { get; private set; }

		/// <summary>True after exitPlan until a normal close, a fill-bar stop, or exitDisarm. Derived strategies check this after exitBar before resending a resting entry.</summary>
		protected bool GxArmed { get { return m_gxArmed; } }

		/// <summary>True after exitBar has seen a fill-bar stop for the current arm. Cleared by the next exitPlan.</summary>
		protected bool GxFillBarStopped { get { return m_gxFillStopLogged; } }

		/// <summary>Create the GX exit orders. Call from the derived Create when the strategy will call exitPlan. The base Create does not call this.</summary>
		protected void createGxOrders()
		{
			if (m_gxOrders) return;
			string id = m_gxPrefix;
			m_gxLS = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, id + "LS", EOrderAction.Sell, OrderExit.Total));
			m_gxSS = OrderCreator.Stop(new SOrderParameters(Contracts.UserSpecified, id + "SS", EOrderAction.BuyToCover, OrderExit.Total));
			m_gxLT1 = OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, id + "LT1", EOrderAction.Sell, OrderExit.Total));
			m_gxST1 = OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, id + "ST1", EOrderAction.BuyToCover, OrderExit.Total));
			m_gxLT = OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, id + "LT", EOrderAction.Sell, OrderExit.Total));
			m_gxST = OrderCreator.Limit(new SOrderParameters(Contracts.UserSpecified, id + "ST", EOrderAction.BuyToCover, OrderExit.Total));
			m_gxLX = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, id + "LX", EOrderAction.Sell, OrderExit.Total));
			m_gxSX = OrderCreator.MarketNextBar(new SOrderParameters(Contracts.UserSpecified, id + "SX", EOrderAction.BuyToCover, OrderExit.Total));
			m_gxLF = OrderCreator.Stop(new SOrderParameters(Contracts.Default, id + "LF", EOrderAction.Sell, OrderExit.FromAll));
			m_gxSF = OrderCreator.Stop(new SOrderParameters(Contracts.Default, id + "SF", EOrderAction.BuyToCover, OrderExit.FromAll));
			m_gxOrders = true;
		}

		/// <summary>
		/// Wrapper-mode arm. Publishes the plan, and in Portfolio Trader calls sizeForRisk so pm.state is Armed
		/// with pm.side and pm.R$ before the entry. On a chart it does not size and does not skip the entry.
		/// Returns false only when Portfolio Trader sizing produced no contracts.
		/// </summary>
		protected bool gxArmEntry(bool longSide, double entry, double structuralStop, double plannedStop)
		{
			gxPublishPlan(entry, plannedStop);
			if (!m_portOn) return true;
			int qty = sizeForRisk(Bars, entry, structuralStop, _PortArm.TradeBudgetFraction, new SizingLimits(), plannedStop);
			if (qty > 0)
			{
				if (traceOn(ETraceLevel.Journal)) trace(ETraceLevel.Journal, "EXIT Journal: GX ARM side=" + (longSide ? "long" : "short") + " qty=" + qty.ToString(CultureInfo.InvariantCulture) + " entry=" + entry.ToString("0.########", CultureInfo.InvariantCulture) + " stop=" + plannedStop.ToString("0.########", CultureInfo.InvariantCulture));
				return true;
			}
			noteSkip("size 0 (GX ARM-SKIP)");   // skip log: counted, the ARM-SKIP line below carries the values
			if (traceOn(ETraceLevel.Journal)) trace(ETraceLevel.Journal, "EXIT Journal: GX ARM-SKIP side=" + (longSide ? "long" : "short") + " entry=" + entry.ToString("0.########", CultureInfo.InvariantCulture) + " stop=" + structuralStop.ToString("0.########", CultureInfo.InvariantCulture) + " sizeForRisk 0");
			return false;
		}

		/// <summary>Publish the planned entry and planned widened stop for the wrapper. Cleared by portfolioBar when flat and not armed.</summary>
		protected void gxPublishPlan(double plannedEntry, double plannedStop)
		{
			m_gxPlanEntry = plannedEntry;
			m_gxPlanStop = plannedStop;
			m_gxPlanLive = true;
			if (!m_gxPlacesT1) m_gxPlanSource = "";
			if (!m_portOn) return;
			MyPortfolioData[_PortKeys.GxPlanEntry] = plannedEntry;
			MyPortfolioData[_PortKeys.GxPlanStop] = plannedStop;
		}

		private void gxClearPlan()
		{
			m_gxPlanLive = false;
			if (!m_portOn) return;
			MyPortfolioData[_PortKeys.GxPlanEntry] = double.NaN;
			MyPortfolioData[_PortKeys.GxPlanStop] = double.NaN;
		}

		/// <summary>Replace the embedded engine config before the first exitPlan. The default is EntryProvided so a production host keeps its own stop.</summary>
		protected void gxConfigure(ExitConfig cfg)
		{
			if (cfg == null) return;
			cfg.Embedded = true;
			m_gxCfg = cfg;
			m_gxFlatByCaptured = true;
			m_gxFlatByRequest = cfg.FlatByHHMM;
			m_gxFlatResolved = false;
			if (m_gx != null) m_gx.Config = cfg;
		}

		private void ensureGx(ExitMarket mkt)
		{
			if (m_gx == null) m_gx = new ExitSession { Config = m_gxCfg };
			m_gx.Config.Embedded = true;
			m_gx.Config.Id = m_gxPrefix;
			if (!m_gxStarted)
			{
				if (mkt.FloorTicks == 0) mkt.FloorTicks = gxFloorTicks();
				m_gxMkt = mkt;
				m_gx.Start(mkt);
				m_gxStarted = true;
				gxEmitLog();
			}
		}

		/// <summary>T-C2: the GX floor when the host left ExitMarket.FloorTicks at 0. Ettienne 2026-12-20 (all signals): goes through
		/// optionalCostFloor, so a symbol with no cost row logs one Warning and GX runs with no floor (0 = no widening); a symbol with a
		/// cost row gets its floor, and any other unknown floor still fails loudly through requireCostFloor (Error + throw
		/// unknown-field:cost) instead of running GX with no floor.</summary>
		protected virtual int gxFloorTicks() { return optionalCostFloor(1); }

		private bool m_noCostRowWarned;

		/// <summary>Ettienne 2026-12-16 (voice call; D-10 spec rev 1.10), extended to all signals by Ettienne 2026-12-20: a symbol with no M-INSTR cost row
		/// at all (floor(Unknown src=no-cost), e.g. PLTR) gets no cost floor: one Warning per run, return 0, and the stop distance stays
		/// unchanged (no widening). A known floor is returned unchanged. Every other unknown floor, including a symbol that has a cost row
		/// but no known floor (no-preset, cost-class-mismatch) and no profile or an invalid config, still goes through requireCostFloor
		/// (Error + throw unknown-field:cost). requireCostFloor itself is unchanged.</summary>
		protected int optionalCostFloor(int ds)
		{
			InstrumentProfile p = InstrumentProfileOf(ds);
			if (p != null && p.cost.known && p.costFloorTicks > 0) return p.costFloorTicks;
			// no-cost only: an invalid config also leaves cost unknown with no mismatch key, but its floorSource is config-invalid
			if (p != null && p.floorSource == FloorSource.NoCost)
			{
				if (!m_noCostRowWarned)
				{
					m_noCostRowWarned = true;
					string sym = !string.IsNullOrEmpty(p.name) ? p.name : Bars.Info.Name;
					traceAlways(ETraceLevel.Warning, sym, GetType().Name + " Warning: " + sym + " has no cost row; no cost floor applies, the stop distance is unchanged");
				}
				return 0;
			}
			return requireCostFloor(ds);
		}

		/// <summary>T-C2 (sandbox-roll-floor-migration §2, m-instr §9.1 rule 5): the one host check for every floor-using study. Returns
		/// the M-INSTR cost floor of stream ds in ticks; with no known floor it logs an Error and throws unknown-field:cost
		/// (InstrumentProfile.RequireCostFloor). With no profile (InstrumentConfig.enabled = false, or no such stream) the floor cannot be
		/// known either: Error line, then throw. No fallback floor: the sandbox 14-tick and 1-tick fallbacks were removed by T-C3.</summary>
		protected int requireCostFloor(int ds)
		{
			InstrumentProfile p = InstrumentProfileOf(ds);
			Action<string> err = msg => traceAlways(ETraceLevel.Error, p != null && !string.IsNullOrEmpty(p.name) ? p.name : Bars.Info.Name, msg);
			if (p != null) return p.RequireCostFloor("COST", err);
			string text = InstrumentReason.UnknownField("cost") + ": no instrument profile for Data" + ds + " (InstrumentConfig.enabled = false, or no such stream);"
				+ " a floor-using study needs the M-INSTR cost floor and there is no fallback floor";
			err(text);
			throw new InvalidOperationException(text);
		}

		/// <summary>
		/// Arm an embedded GX trade and send the protective stop in this CalcBar, beside the entry order.
		/// Returns the widened stop. Does not send an entry and does not reverse a position.
		/// </summary>
		protected double exitPlan(bool longSide, double plannedEntry, double structuralStop, int qty, ExitMarket mkt, string entryOrderName)
		{
			if (qty < 1 || double.IsNaN(plannedEntry) || double.IsInfinity(plannedEntry) || double.IsNaN(structuralStop) || double.IsInfinity(structuralStop))
			{
				trace(ETraceLevel.Error, m_gxPrefix + " Error: GX exitPlan rejected qty(" + qty.ToString(CultureInfo.InvariantCulture) + ") entry(" + plannedEntry.ToString(CultureInfo.InvariantCulture) + ") stop(" + structuralStop.ToString(CultureInfo.InvariantCulture) + ")");
				return double.NaN;
			}
			m_gxUsed = true;
			m_gxPlacesT1 = true;
			if (StrategyInfo.MarketPosition == 0)
			{
				m_gxGate.OnFlat();
				m_gxExitReason = "";
				GxLastCloseReason = null;
			}
			mkt.Tick = orderTick();   // rev 1.3 §4.14.2 item 1: MinMove / PriceScale whatever the host passed
			structuralStop = roundPx(EPriceRole.Stop, longSide, structuralStop);   // rev 1.3 §4.14.4: idempotent for a host that already rounded
			if (mkt.Bpv <= 0) { try { mkt.Bpv = Bars.Info.BigPointValue; } catch (Exception) { } }
			if (mkt.FloorTicks == 0) mkt.FloorTicks = gxFloorTicks();
			mkt.EntryStop = structuralStop;
			ensureGx(mkt);
			gxApplyFlatBy();
			// Coder 2026-11-22 (Analyst #152 recheck: A2-28 0 T1 fills): a host that changes GxConfig between trades gets those modes
			// on this trade, not the modes the engine resolved at its first exitPlan.
			if (StrategyInfo.MarketPosition == 0 && m_gx.Reconfigure()) gxEmitLog();
			createGxOrders();
			double stop;
			try { stop = m_gx.InitialStop(longSide, plannedEntry, mkt); }
			catch (InvalidOperationException ex) { traceAlways(ETraceLevel.Error, null, ex.Message); throw; }   // rev 1.3 §4.14.3 item 5: the q limit
			m_gxMkt = mkt;
			m_gxLong = longSide;
			m_gxQty = qty;
			m_gxEntryOrder = entryOrderName ?? "";
			m_gxArmed = true;
			gxPublishPlan(plannedEntry, stop);
			m_gxPlanSource = "plan";
			if (m_portOn)
			{
				bool sized = m_sizerOn && m_sizerArmBar == Bars.CurrentBar;   // T-SR2: keep the sizer's unit cost and AllocationPct on the re-arm
				portfolioArm(longSide ? 1 : -1, plannedEntry, structuralStop, qty, stop, sized ? m_sizerArmUnit : double.NaN, sized ? m_sizerAllocPct : double.NaN);
				if (traceOn(ETraceLevel.Journal)) trace(ETraceLevel.Journal, "EXIT Journal: GX ARM side=" + (longSide ? "long" : "short") + " qty=" + qty.ToString(CultureInfo.InvariantCulture) + " entry=" + plannedEntry.ToString("0.########", CultureInfo.InvariantCulture) + " stop=" + stop.ToString("0.########", CultureInfo.InvariantCulture));
			}
			if (journalOn()) journalArm(m_gxEntryOrder, plannedEntry, stop, double.NaN);
			// The price above is the plan (T1, arm). The fill-bar stop is that distance in dollars, measured from the fill.
			m_gxStopDist = Math.Abs(plannedEntry - stop);
			double bpv = mkt.Bpv > 0 ? mkt.Bpv : 0;
			m_gxFillStopDl = m_gxStopDist * bpv;
			m_gxFillStopLogged = false;
			gxSnapArmMark();
			gxSendFillBarStop();
			return stop;
		}

		/// <summary>Chart bar time in the instrument's exchange zone. Identity when the chart is already on Exchange time. barZone and exchangeZone come from the instrument profile (Bars.Info.TimeZone and Bars.Info.Exchange).</summary>
		protected DateTime gxExchangeTime(DateTime barTime)
		{
			InstrumentProfile p = null;
			try { p = InstrumentProfileOf(1); }
			catch (Exception ex)
			{
				trace(ETraceLevel.Error, "EXIT Error: GX exchange clock failed - " + ex.Message);
				throw;
			}
			if (p == null || p.barZone == null || p.exchangeZone == null)
			{
				if (!m_gxZoneWarned)
				{
					m_gxZoneWarned = true;
					trace(ETraceLevel.Error, "EXIT Error: GX exchange clock has no instrument time zone - using the chart bar time");
				}
				return barTime;
			}
			return ExitSession.ToExchangeClock(barTime, p.barZone, p.exchangeZone);
		}

		/// <summary>False until this CalcBar has a bar time and the first-bar session read has finished. StartCalc is not ready.</summary>
		bool gxFlatByReady()
		{
			if (m_instrPending) return false;
			try
			{
				if (Bars == null || Bars.Time[0] == DateTime.MinValue) return false;
			}
			catch (Exception) { return false; }
			return true;
		}

		/// <summary>Regular-session end in the exchange zone, before the 5-minute lead. kind is rth (the profile's RthRows row, the legacy equity-index split or a day-only chart session) or sessions. SR-7: the CL / GC / ZN / 6E "pit" table is one of the RthRows now.</summary>
		int gxRegularEndHhmm(out string kind)
		{
			kind = "";
			InstrumentProfile p = null;
			try { p = InstrumentProfileOf(1); }
			catch (Exception ex)
			{
				trace(ETraceLevel.Error, "EXIT Error: GX flat-by session read failed - " + ex.Message);
				throw;
			}
			return RegularEndOf(p, out kind);
		}

		/// <summary>The pure core of gxRegularEndHhmm: the profile's regular-session end in its exchange zone (HHMM), -1 with no profile or no
		/// session. kind "rth": the RthRows value end (an EquityIndexLegacy split is Eastern and is converted to the exchange zone); "sessions":
		/// the latest weekday session end. Public so tests drive the same code the hosts' FlatByHHMM = -1 runs.</summary>
		public static int RegularEndOf(InstrumentProfile p, out string kind)
		{
			kind = "";
			if (p == null) return -1;
			if (p.exchangeRth != null)
			{
				int end = p.exchangeRth.valueEnd.Hours * 100 + p.exchangeRth.valueEnd.Minutes;
				if (p.exchangeRth.source == ERthSource.EquityIndexLegacy && p.exchangeZone != null)
					end = ExitSession.ExchangeHhmm(new DateTime(2024, 6, 3), end, findTz("Eastern Standard Time"), p.exchangeZone);
				kind = "rth";
				return end;
			}
			if (p.exchangeSessions == null || p.exchangeSessions.Length == 0) return -1;
			TimeSpan latest = TimeSpan.MinValue;
			bool any = false;
			for (int i = 0; i < p.exchangeSessions.Length; i++)
			{
				_MtfMath.Session s = p.exchangeSessions[i];
				if (s.EndDay == DayOfWeek.Saturday || s.EndDay == DayOfWeek.Sunday) continue;
				if (!any || s.EndTime > latest) { latest = s.EndTime; any = true; }
			}
			if (!any)
			{
				for (int i = 0; i < p.exchangeSessions.Length; i++)
					if (!any || p.exchangeSessions[i].EndTime > latest) { latest = p.exchangeSessions[i].EndTime; any = true; }
			}
			if (!any) return -1;
			kind = "sessions";
			return latest.Hours * 100 + latest.Minutes;
		}

		/// <summary>Resolve once, on a real bar. A call before that leaves FlatByHHMM untouched and logs nothing.</summary>
		protected void gxResolveFlatBy(ExitConfig cfg, int requested)
		{
			if (m_gxFlatResolved)
			{
				if (cfg != null) cfg.FlatByHHMM = m_gxFlatHhmm;
				return;
			}
			bool ready = gxFlatByReady();
			string kind = "";
			int end = -1;
			if (ready && (requested < 0 || requested > 2359)) end = gxRegularEndHhmm(out kind);
			ExitSession.FlatByChoice choice = ExitSession.ChooseFlatBy(requested, ready, kind, end);
			if (!choice.Resolved) return;
			m_gxFlatResolved = true;
			m_gxFlatHhmm = choice.Hhmm;
			if (cfg != null) cfg.FlatByHHMM = choice.Hhmm;
			string tz = "?";
			try
			{
				InstrumentProfile p = InstrumentProfileOf(1);
				if (p != null && p.exchangeZone != null) tz = p.exchangeZone.Id;
			}
			catch (Exception) { }
			if (choice.Source == "fallback" && !m_gxFlatWarned)
			{
				m_gxFlatWarned = true;
				if (traceStampReady()) trace(ETraceLevel.Error, "EXIT Error: GX flat-by has no regular session - using 15:55 exchange time");
			}
			if (traceStampReady() && traceOn(ETraceLevel.Info) && m_gxFlatLog.ShouldLog(choice.Hhmm, tz, choice.Source)) trace(ETraceLevel.Info, "GX FLATBY resolved(" + choice.Hhmm.ToString("0000", CultureInfo.InvariantCulture) + ") tz(" + tz + ") source(" + choice.Source + ")");
		}

		void gxApplyFlatBy()
		{
			if (m_gx == null) return;
			if (!m_gxFlatByCaptured)
			{
				m_gxFlatByCaptured = true;
				m_gxFlatByRequest = m_gx.Config.FlatByHHMM;
			}
			gxResolveFlatBy(m_gx.Config, m_gxFlatByRequest);
			gxAttachFlatCalendar(m_gx);
		}

		/// <summary>Owner 2026-11-22 ("Yes, fix GX for early closes"): once flat-by is resolved, the engine reads each trading date's
		/// early close / holiday halt from the instrument's calendar, so the cutoff is the earliest of FlatByHHMM and that day's end minus 5.</summary>
		protected void gxAttachFlatCalendar(ExitSession s)
		{
			if (s == null || !m_gxFlatResolved) return;
			if (s.FlatCalendar == null) s.FlatCalendar = gxFlatDay;
			if (s.TradingDate == null) s.TradingDate = gxTradingDate;
			if (m_gxFlatCalLogged) return;
			m_gxFlatCalLogged = true;
			string cal = "?";
			try
			{
				InstrumentProfile p = InstrumentProfileOf(1);
				if (p != null) cal = InstrumentText.CalendarName(p.calendar);
			}
			catch (Exception) { }
			if (traceStampReady() && traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, "GX FLATBY calendar(" + cal + ") - early closes and holiday halts move that day's cutoff to its session end minus 5");
		}

		/// <summary>ExitSession.TradingDate (owner 2026-11-22 11:53 CT, MaxHoldDays counts sessions). CME calendars open the next Globex
		/// trading date at 17:00 CT (18:00 ET in the exchange zone), so an evening bar belongs to the next date. Other calendars
		/// (NYSE stocks, no evening session) use the exchange calendar date.</summary>
		DateTime gxTradingDate(DateTime exchangeTime)
		{
			InstrumentProfile p = null;
			try { p = InstrumentProfileOf(1); } catch (Exception) { p = null; }
			if (p == null) return ExitSession.RolloverTradingDate(exchangeTime, -1);
			return TradingDateFor(p.calendar, p.exchangeZone, exchangeTime);
		}

		/// <summary>The trading date of an exchange-zone time on a calendar (the pure core of gxTradingDate).</summary>
		public static DateTime TradingDateFor(ECalendar calendar, TimeZoneInfo exchangeZone, DateTime exchangeTime)
		{
			int roll = -1;
			if (calendar == ECalendar.CmeEquityIndex || InstrumentCalendars.IsProduct(calendar))
				roll = exchangeZone != null ? ExitSession.ExchangeHhmm(exchangeTime.Date, 1800, findTz("Eastern Standard Time"), exchangeZone) : 1800;
			return ExitSession.RolloverTradingDate(exchangeTime, roll);
		}

		/// <summary>One exchange-zone trading date for ExitSession.FlatCalendar: the InstrumentFlatCalendar day, its ET end moved into the
		/// exchange zone. Cached per date.</summary>
		/// <summary>Coder 2026-11-22 (stack rebased onto #146/#151): the entry side of the GX date-aware flat-by. True from that trading
		/// date's cutoff (ExitSession.CutoffFor: the earlier of flatByHHMM and the date's early close / holiday halt minus 5 minutes,
		/// from the instrument calendar) until the next trading date opens (gxTradingDate rollover, 17:00 CT on CME). Closed dates have
		/// no cutoff. The sandbox entry guards (hostGate entryCutoff, entryOpen) use this, so an entry is never sent on a bar whose
		/// NEXT bar (where it fills) is at or after the cutoff GX itself flattens at (Coder 2026-11-22, Analyst Set3). flatByHHMM is in the exchange zone.</summary>
		/// <summary>T-SR1 SR-8: a FlatByHHMM of -1 (or any value outside 0..2359) is resolved from the regular session, the same
		/// path gxResolveFlatBy uses. A concrete clock is returned unchanged, so every existing host call keeps its behaviour.</summary>
		int gxResolvedFlatByHhmm(int flatByHHMM)
		{
			if (flatByHHMM >= 0 && flatByHHMM <= 2359) return flatByHHMM;
			if (!m_gxFlatResolved)
			{
				ExitConfig cfg = m_gx != null ? m_gx.Config : m_gxCfg;
				gxResolveFlatBy(cfg, flatByHHMM);
			}
			return m_gxFlatResolved ? m_gxFlatHhmm : flatByHHMM;
		}

		protected bool gxPastFlatCutoff(int flatByHHMM)
		{
			flatByHHMM = gxResolvedFlatByHhmm(flatByHHMM);
			DateTime ex;
			try { ex = gxExchangeTime(Bars.Time[0]); } catch (Exception) { return false; }
			if (gxTradingDate(ex) != ex.Date) return false;   // the evening session belongs to the next trading date
			ExitSession.FlatDay f = gxFlatDay(ex.Date);
			if (f.Closed) return false;
			return ExitSession.EntryBlocked(ex, gxBarInterval(), ExitSession.CutoffFor(ex.Date, flatByHHMM, f).At);   // the NEXT bar (the fill bar) must end before the cutoff
		}

		/// <summary>Coder 2026-11-22 (catalogue §2.1 "no new entries after 15:30; flat by 15:55"): true from minutesBefore minutes
		/// ahead of the date-aware flat-by cutoff (early closes included) until 18:00 ET. minutesBefore 0 is gxPastFlatCutoff.</summary>
		protected bool gxPastFlatCutoff(int flatByHHMM, int minutesBefore)
		{
			flatByHHMM = gxResolvedFlatByHhmm(flatByHHMM);
			DateTime ex;
			try { ex = gxExchangeTime(Bars.Time[0]); } catch (Exception) { return false; }
			if (gxTradingDate(ex) != ex.Date) return false;   // the evening session belongs to the next trading date
			ExitSession.FlatDay f = gxFlatDay(ex.Date);
			if (f.Closed) return false;
			return ExitSession.EntryBlocked(ex, gxBarInterval(), ExitSession.CutoffFor(ex.Date, flatByHHMM, f).At.AddMinutes(-Math.Max(0, minutesBefore)));
		}

		/// <summary>Coder 2026-11-22 (owner 22:50 CT, NoEntryMinutesBeforeFlat): the journal text for a blocked entry, with the actual
		/// times for this bar's trading date: "no new entries from HH:mm exchange time (flat-by cutoff HH:mm[, early close] minus N min)".</summary>
		protected string gxEntryCutoffNote(int flatByHHMM, int minutesBefore)
		{
			flatByHHMM = gxResolvedFlatByHhmm(flatByHHMM);
			DateTime ex;
			try { ex = gxExchangeTime(Bars.Time[0]); } catch (Exception) { return "at or after the flat-by cutoff"; }
			DateTime d = gxTradingDate(ex);
			ExitSession.FlatCutoff c = ExitSession.CutoffFor(d, flatByHHMM, gxFlatDay(d));
			int m = Math.Max(0, minutesBefore);
			return "no new entries from " + c.At.AddMinutes(-m).ToString("HH:mm", CultureInfo.InvariantCulture) + " exchange time (flat-by cutoff "
				+ c.At.ToString("HH:mm", CultureInfo.InvariantCulture) + (string.IsNullOrEmpty(c.EarlyReason) ? "" : ", " + c.EarlyReason) + " minus " + m
				+ " min; an order fills on the next bar, so the last sending bar is one bar earlier)";
		}

		/// <summary>
		/// T-SR1 SR-9: true when an own-exit host should flatten on this bar, on the same gxFlatDay calendar and cutoff GX uses
		/// (the first bar at or after CutoffFor, not the entry-side next-bar block). The evening session (after the trading-date
		/// rollover) is not due. reason matches GX's EXIT CLOSE wording: "FLATBY" on a regular cutoff, or "flat-by early close: "
		/// plus the FlatNote (EarlyReason) when that day's early close or holiday halt moved the cutoff. false and a null reason
		/// when the clock is not ready, the date is closed, or the cutoff has not arrived.
		/// A FlatByHHMM of -1 resolves from the regular session (SR-8); a concrete GxConfig.FlatByHHMM is used as-is.
		/// </summary>
		protected bool flatByDue(out string reason)
		{
			return flatByDue(m_gxFlatResolved ? m_gxFlatHhmm : m_gxCfg.FlatByHHMM, out reason);
		}

		/// <summary>flatByDue for a host that flattens with its own orders and has no GxConfig.FlatByHHMM: flatByHHMM is the host's own
		/// concrete flat-by clock in the exchange zone (or -1 for the regular-session clock, SR-8).</summary>
		protected bool flatByDue(int flatByHHMM, out string reason)
		{
			bool early;
			return flatByDueCore(flatByHHMM, out reason, out early);
		}

		/// <summary>True only when that day's early close or holiday halt, not the regular flat-by clock, has put the bar at or after the
		/// cutoff. For own-exit hosts that already flatten on their own regular clock and only need the early-close day added.</summary>
		protected bool flatByEarlyCloseDue(int flatByHHMM)
		{
			string reason; bool early;
			return flatByDueCore(flatByHHMM, out reason, out early) && early;
		}

		private bool flatByDueCore(int flatByHHMM, out string reason, out bool early)
		{
			reason = null; early = false;
			DateTime ex;
			try { ex = gxExchangeTime(Bars.Time[0]); } catch (Exception) { return false; }
			DateTime d = gxTradingDate(ex);
			if (d != ex.Date) return false;   // the evening session belongs to the next trading date
			int hhmm = gxResolvedFlatByHhmm(flatByHHMM);
			ExitSession.FlatDay f = gxFlatDay(d);
			if (f.Closed) return false;
			ExitSession.FlatCutoff c = ExitSession.CutoffFor(d, hhmm, f);
			if (c.At == DateTime.MaxValue || ex < c.At) return false;
			reason = ExitSession.FlatByDueReason(c);
			early = !string.IsNullOrEmpty(c.EarlyReason);
			return true;
		}

		/// <summary>Data1 bar size for the entry cutoff: intraday time bars only (zero for tick, volume, daily and longer bars).</summary>
		private TimeSpan gxBarInterval()
		{
			TimeSpan d = TimeSpan.Zero;
			try
			{
				EResolution t = Bars.Info.Resolution.Type;
				if (t == EResolution.Second || t == EResolution.Minute || t == EResolution.Hour) d = Bars.Info.Resolution.Duration();   // daily and longer, tick, volume: zero
			}
			catch (Exception) { d = TimeSpan.Zero; }
			return d;
		}

		ExitSession.FlatDay gxFlatDay(DateTime day)
		{
			day = day.Date;
			ExitSession.FlatDay f;
			if (m_gxFlatDays == null) m_gxFlatDays = new Dictionary<DateTime, ExitSession.FlatDay>();
			if (m_gxFlatDays.TryGetValue(day, out f)) return f;
			f = ExitSession.FlatDay.Regular;
			InstrumentProfile p = null;
			try { p = InstrumentProfileOf(1); } catch (Exception) { p = null; }
			if (p != null) f = FlatDayFor(p.calendar, p.exchangeZone, day);
			m_gxFlatDays[day] = f;
			return f;
		}

		/// <summary>One exchange-zone trading date from the instrument calendar (the pure core of gxFlatDay): its early close or
		/// holiday halt moved into the exchange zone, or Closed.</summary>
		public static ExitSession.FlatDay FlatDayFor(ECalendar calendar, TimeZoneInfo exchangeZone, DateTime day)
		{
			day = day.Date;
			ExitSession.FlatDay f = ExitSession.FlatDay.Regular;
			InstrumentFlatCalendar.Day r = InstrumentFlatCalendar.Of(calendar, day);
			if (r.Closed) f = new ExitSession.FlatDay { Closed = true, EndHhmm = -1, Reason = r.Name };
			else if (r.EndEt.HasValue)
			{
				int et = r.EndEt.Value.Hours * 100 + r.EndEt.Value.Minutes;
				int x = exchangeZone != null ? ExitSession.ExchangeHhmm(day, et, findTz("Eastern Standard Time"), exchangeZone) : et;
				f = new ExitSession.FlatDay { EndHhmm = x, Reason = (r.Name ?? "early close") + ", session ends " + (x / 100).ToString("00", CultureInfo.InvariantCulture) + ":" + (x % 100).ToString("00", CultureInfo.InvariantCulture) + " " + ExitSession.ZoneLabel(exchangeZone) };
			}
			return f;
		}

		/// <summary>The pure core of flatByDue: whether an exchange-zone bar time is at or after its trading date's flat-by cutoff on
		/// a calendar. early is true when that day's early close or holiday halt (not flatByHHMM) set the cutoff.</summary>
		public static bool FlatByDueAt(ECalendar calendar, TimeZoneInfo exchangeZone, int flatByHHMM, DateTime exchangeTime, out string reason, out bool early)
		{
			reason = null; early = false;
			DateTime d = TradingDateFor(calendar, exchangeZone, exchangeTime);
			if (d != exchangeTime.Date) return false;   // the evening session belongs to the next trading date
			ExitSession.FlatDay f = FlatDayFor(calendar, exchangeZone, d);
			if (f.Closed) return false;
			ExitSession.FlatCutoff c = ExitSession.CutoffFor(d, flatByHHMM, f);
			if (c.At == DateTime.MaxValue || exchangeTime < c.At) return false;
			reason = ExitSession.FlatByDueReason(c);
			early = !string.IsNullOrEmpty(c.EarlyReason);
			return true;
		}

		/// <summary>Built-in stop, dollars per contract, so the fill bar is protected at the fill ± the planned distance for the whole position.</summary>
		private void gxSendFillBarStop()
		{
			if (!(m_gxFillStopDl > 0) || double.IsInfinity(m_gxFillStopDl)) return;
			try
			{
				CurSpecOrdersMode = ESpecOrdersMode.PerContract;
				GenerateStopLoss(m_gxFillStopDl);
			}
			catch (Exception ex)
			{
				trace(ETraceLevel.Error, "EXIT Error: GX fill-bar stop failed - " + ex.Message);
			}
		}

		/// <summary>Snapshot NetProfit and TotalTrades at exitPlan so a 0-dollar fill-bar stop is still visible (NetProfit alone would miss it).</summary>
		private void gxSnapArmMark()
		{
			try { m_gxArmNet = this.NetProfit; m_gxHaveArmNet = true; } catch (Exception) { m_gxHaveArmNet = false; }
			try { m_gxArmTrades = this.TotalTrades; m_gxHaveArmTrades = true; } catch (Exception) { m_gxHaveArmTrades = false; }
		}

		/// <summary>True when a trade closed since exitPlan: NetProfit moved, or TotalTrades increased (covers a fill-bar stop that nets to 0).</summary>
		private bool gxArmTradeClosed()
		{
			if (m_gxHaveArmNet)
			{
				try { if (this.NetProfit != m_gxArmNet) return true; } catch (Exception) { }
			}
			if (m_gxHaveArmTrades)
			{
				try { if (this.TotalTrades != m_gxArmTrades) return true; } catch (Exception) { }
			}
			return false;
		}

		/// <summary>The built-in stop closed the trade before the first in-position bar. Log it once and drop the arm.</summary>
		private void gxNoteEmbeddedFillStop()
		{
			if (m_gxFillStopLogged || !m_gxArmed) return;
			if (!gxArmTradeClosed()) return;
			m_gxFillStopLogged = true;
			m_gxArmed = false;
			m_gxFillStopDl = 0;
			if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, "EXIT Info: GX FILLBAR-STOP " + m_gxPrefix + " - closed on its fill bar by the built-in stop measured from the fill");
		}

		/// <summary>Drop a still-flat embedded arm so GenerateStopLoss is not kept after a resting entry expires unfilled. No-op when a position is open or GX was never used.</summary>
		protected void exitDisarm()
		{
			if (!m_gxUsed || StrategyInfo.MarketPosition != 0) return;
			m_gxArmed = false;
			m_gxFillStopDl = 0;
			m_gxHaveArmNet = false;
			m_gxHaveArmTrades = false;
		}

		/// <summary>One closed bar of an embedded GX trade, including the flat bar after the exit. No-op until exitPlan has been called. Sends only exits that reduce the open side. EXIT CLOSE is written once, on the flat bar.</summary>
		protected void exitBar()
		{
			if (!m_gxUsed || m_gx == null) return;
			int pos = StrategyInfo.MarketPosition;
			if (pos == 0)
			{
				if (m_gxEmergencyFlat)
				{
					if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, "EXIT Info: GX UNARMED-FLAT " + m_gxPrefix + " - emergency close filled, position is flat");
					m_gxEmergencyFlat = false;
					m_gxUnarmedLogged = false;
				}
				bool wasOpen = m_gxGate.EngineOpen;
				gxLogFlatClose();
				if (wasOpen)
				{
					m_gxGate.OnFlat();
					m_gxExitReason = "";
					m_gxT1Sent = false;
					m_gxFullSpent = false;
					m_gxStopDist = 0;
					m_gxFillStopDl = 0;
					m_gxHaveArmNet = false;
					m_gxHaveArmTrades = false;
					if (m_gxPos != null) m_gxPos.Open = false;
					m_gxArmed = false;
				}
				else gxNoteEmbeddedFillStop();
				if (m_gxArmed) gxSendFillBarStop();
				return;
			}
			// Embedded GX only (createGxOrders / exitPlan). Wrapper journal via gxAttachSession does not take this path.
			if (m_gxOrders && !m_gxArmed && !m_gxGate.EngineOpen)
			{
				gxFlattenUnarmed(pos);
				return;
			}
			if (!m_gxArmed && !m_gxGate.EngineOpen) return;
			bool longSide = pos > 0;
			if (m_gxPos == null) m_gxPos = new ExitPosition();
			int lots = gxOpenLots(pos);
			if (m_gxGate.BeginPosition(gxPositionEntryTime()))
			{
				m_gxExitReason = "";
				m_gxT1Sent = false;
				m_gxCloseLogged = false;
				m_gxFullSpent = false;
				if (gxPrimaryStopFilled()) gxMarkFullSpent(lots);
				double fill = StrategyInfo.AvgEntryPrice;
				double equity = this.InitialCapital + this.NetProfit;
				double live = m_gxStopDist > 0 ? ExitSession.HandoverStop(longSide, fill, m_gxStopDist, m_gxMkt.Tick) : m_gxPlanStop;
				m_gx.Open(m_gxPos, longSide, m_gxPlanEntry, m_gxPlanStop, fill, live, lots, m_gxMkt.Tick, m_gxMkt.Bpv, equity, m_gxEntryOrder, gxExchangeTime(Bars.Time[0]), 0);
				m_gxQty = lots;
				m_gxPos.T1PlanSource = m_gxPlanSource;
				double plannedR = Math.Abs(m_gxPlanEntry - m_gxPlanStop) * m_gxMkt.Bpv * lots;
				double fillR = m_gxPos.InitialRDollars;
				if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, "EXIT Info: R fill " + m_gxPrefix + " planned $" + plannedR.ToString("0.00", CultureInfo.InvariantCulture) + " actual $" + fillR.ToString("0.00", CultureInfo.InvariantCulture) + " qty=" + lots.ToString(CultureInfo.InvariantCulture) + " planEntry=" + ExitSession.Px(m_gxPlanEntry) + " fill=" + ExitSession.Px(fill) + " stop=" + ExitSession.Px(live));
				gxPublishFillR();
				gxEmitLog();
			}
			else if (lots > 0 && m_gxPos.Qty > 0)
			{
				if (m_gxT1Sent && lots < m_gxPos.OpenQty)
				{
					int closed = m_gx.ConfirmReduced(m_gxPos, lots, m_gxMkt.Bpv);
					if (closed > 0)
					{
						m_gxT1Sent = false;
						if (traceOn(ETraceLevel.Journal)) trace(ETraceLevel.Journal, m_gx.PartialLine(m_gxPos, closed, m_gxPos.OpenQty));
					}
				}
				else if (m_gxPos.OpenQty > lots)
					gxMarkFullSpent(lots);
				if (gxPrimaryStopFilled()) gxMarkFullSpent(lots);
				m_gx.ReopenRemainder(m_gxPos, lots, m_gxPos.Stop, m_gxMkt.Bpv);
			}
			var bar = new ExitBar();
			bar.High = Bars.High[0]; bar.Low = Bars.Low[0]; bar.Close = Bars.Close[0];
			bar.Tick = m_gxMkt.Tick; bar.Bpv = m_gxMkt.Bpv; bar.AtrTrail = m_gxMkt.AtrTrail; bar.Ema = m_gxMkt.Ema;
			bar.TimeEt = gxExchangeTime(Bars.Time[0]); bar.BarMinutes = m_gxMkt.BarMinutes; bar.MinutesToNews = GxMinutesToNews;
			bar.TrailLow = double.IsNaN(GxTrailLow) ? Bars.Low[0] : GxTrailLow; bar.TrailHigh = double.IsNaN(GxTrailHigh) ? Bars.High[0] : GxTrailHigh;   // host trail levels (PS-02 EX-05)
			bar.Invalidate = GxInvalidate;
			bar.DeferPartial = true;
			gxApplyFlatBy();
			ExitDecision d = m_gx.Manage(m_gxPos, bar);
			if (m_portOn) portfolioStop(m_gxPos.Stop);
			gxPublishFillR();
			if (lots > 0 && !m_gxPos.Open) m_gxPos.Open = true;
			ExitSession.RemainderBook guard = ExitSession.Protection(lots, m_gxCloseLogged, m_gxExitReason);
			if (d.Reason != null)
			{
				if (!string.IsNullOrEmpty(d.Reason)) m_gxExitReason = d.Reason;
				if ((d.Reason == "STOP" || d.Reason == "TRAIL-THROUGH") && !m_gxPos.GapThroughStop)
					gxSendWorkingStop(longSide, guard);
				else
					gxSendExit(d.Reason, m_gxPos.GapThroughStop, m_gxPos, longSide, lots);
				return;
			}
			if (d.PartialQty > 0 && traceOn(ETraceLevel.Journal)) trace(ETraceLevel.Journal, m_gx.PartialLine(m_gxPos, d.PartialQty, m_gxPos.OpenQty));
			WorkingExit work = ExitSession.OrdersAfter(d, m_gxPos, lots);
			if (work.Stop) gxSendWorkingStop(longSide, guard);
			if (work.T1)
			{
				m_gxT1Sent = true;
				if (longSide) m_gxLT1.Send(m_gxPos.T1Level, work.T1Qty); else m_gxST1.Send(m_gxPos.T1Level, work.T1Qty);
			}
			if (m_gx.FinalOn && !m_gxPos.FinalSkipped && !double.IsNaN(m_gxPos.FinalLevel))
			{
				int qf = lots - (m_gxPos.T1Filled ? 0 : m_gxPos.T1Qty);
				if (qf < 1) qf = lots;
				if (qf > lots) qf = lots;
				if (longSide) m_gxLT.Send(m_gxPos.FinalLevel, qf); else m_gxST.Send(m_gxPos.FinalLevel, qf);
			}
		}

		/// <summary>Close-only market exit for an open position after GX was disarmed (a leaked unarmed entry). Logs Error once; resends the flatten each bar until flat. Does not reverse a side.</summary>
		private void gxFlattenUnarmed(int pos)
		{
			if (!m_gxUnarmedLogged)
			{
				m_gxUnarmedLogged = true;
				string when = "";
				try { when = Bars.Time[0].ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture); } catch (Exception) { }
				string line = "EXIT Error: GX UNARMED-POSITION " + m_gxPrefix
					+ " pos(" + pos.ToString(CultureInfo.InvariantCulture) + ")"
					+ (when.Length > 0 ? " at(" + when + ")" : "")
					+ " - open position with GX disarmed; sending a close-only market exit";
				string symbol = "";
				try { symbol = Bars.Info.Name; } catch (Exception) { }
				try { traceAlways(ETraceLevel.Error, symbol, line); } catch (Exception) { }
				try { Output.WriteLine(line); } catch (Exception) { }
				if (traceOn(ETraceLevel.Error)) trace(ETraceLevel.Error, line);
			}
			createGxOrders();
			int qty = gxOpenLots(pos);
			if (pos > 0)
			{
				if (m_gxLX != null) m_gxLX.Send(qty);
			}
			else if (pos < 0)
			{
				if (m_gxSX != null) m_gxSX.Send(qty);
			}
			m_gxEmergencyFlat = true;
			m_gxExitReason = "UNARMED";
		}

		/// <summary>FromAll stop, no quantity. It covers the position the MM fills, on the fill bar and after.</summary>
		private void gxSendFullStop(bool longSide, double stop)
		{
			if (m_gxLF == null || m_gxSF == null) return;
			if (longSide) m_gxLF.Send(stop); else m_gxSF.Send(stop);
		}

		/// <summary>FromAll covers the fill the MM sized. The Total stop is the same count MC still holds, and it is a different order, so a partial fill of the first stop does not leave the rest unprotected.</summary>
		private void gxSendWorkingStop(bool longSide, ExitSession.RemainderBook guard)
		{
			if (m_gxPos == null) return;
			if (guard.SendFull) gxSendFullStop(longSide, m_gxPos.Stop);
			if (guard.SendSized && guard.StopQty > 0)
			{
				if (longSide) m_gxLS.Send(m_gxPos.Stop, guard.StopQty); else m_gxSS.Send(m_gxPos.Stop, guard.StopQty);
			}
		}

		private void gxMarkFullSpent(int lots)
		{
			if (m_gxFullSpent) return;
			m_gxFullSpent = true;
			if (traceOn(ETraceLevel.Info)) trace(ETraceLevel.Info, "EXIT Info: GX STOP-REMAINDER " + m_gxPrefix + " qty=" + lots.ToString(CultureInfo.InvariantCulture) + " - the fill-bar stop left contracts open");
		}

		/// <summary>Refresh ATR, EMA and the bar size the trail and the control-bar map read. Call before exitBar when they change.</summary>
		protected void gxSetMarket(ExitMarket mkt) { m_gxMkt = mkt; }

		/// <summary>Send the one decided exit and keep it alive. A T1 or target limit is sent, not dropped.</summary>
		protected void gxSendExit(string reason, bool gapThrough, ExitPosition p, bool longSide, int lots)
		{
			ExitOrder o = ExitSession.OrderFor(reason, gapThrough, p, lots);
			if (o.Kind == "market") { if (longSide) m_gxLX.Send(o.Qty); else m_gxSX.Send(o.Qty); }
			else if (o.Kind == "stop") { if (longSide) m_gxLS.Send(o.Price, o.Qty); else m_gxSS.Send(o.Price, o.Qty); }
			else if (o.Kind == "t1") { if (longSide) m_gxLT1.Send(o.Price, o.Qty); else m_gxST1.Send(o.Price, o.Qty); }
			else if (o.Kind == "target") { if (longSide) m_gxLT.Send(o.Price, o.Qty); else m_gxST.Send(o.Price, o.Qty); }
		}

		protected int gxOpenLots(int pos)
		{
			int fromPos = Math.Abs(pos);
			int fromLots = 0;
			try { fromLots = this.CurrentPosition.OpenLots; } catch (Exception) { }
			int n = fromLots > fromPos ? fromLots : fromPos;
			return n > 0 ? n : 1;
		}

		/// <summary>MC is flat. Log EXIT CLOSE once. A stop touch while contracts remain is not a close.</summary>
		private void gxLogFlatClose()
		{
			if (m_gxCloseLogged || m_gx == null || m_gxPos == null || !m_gxGate.EngineOpen) return;
			string name = "";
			double px = 0;
			try { px = Bars.Close[0]; } catch (Exception) { }
			try
			{
				IMarketPosition held = null;
				if (CurrentPosition != null && CurrentPosition.ClosedTrades != null && CurrentPosition.ClosedTrades.Count > 0
					&& (CurrentPosition.OpenTrades == null || CurrentPosition.OpenTrades.Count == 0))
					held = CurrentPosition;
				else if (Positions != null && Positions.Count > 1) held = Positions[1];
				if (held != null && held.ClosedTrades != null && held.ClosedTrades.Count > 0)
				{
					ITrade t = held.ClosedTrades[held.ClosedTrades.Count - 1];
					if (t != null && t.ExitOrder != null) { name = t.ExitOrder.Name ?? ""; px = t.ExitOrder.Price; }
				}
			}
			catch (Exception) { }
			string reason = ExitSession.ReconcileFillReason(m_gxExitReason, name);   // the closing order's name wins over a stale TARGET / T1 decision
			m_gxCloseLogged = true;
			if (string.IsNullOrEmpty(reason)) return;
			m_gxExitReason = reason;
			GxLastCloseReason = reason;
			if (!traceOn(ETraceLevel.Journal)) return;
			double bpv = m_gxMkt.Bpv > 0 ? m_gxMkt.Bpv : 0;
			trace(ETraceLevel.Journal, m_gx.CloseLine(m_gxPos, reason, px, bpv, 0, "bar"));
		}

		/// <summary>A stop order from this position already filled while MC still holds contracts. That order will not fill again.</summary>
		private bool gxPrimaryStopFilled()
		{
			try
			{
				IMarketPosition held = CurrentPosition;
				if (held == null || held.OpenTrades == null || held.OpenTrades.Count == 0) return false;
				if (held.ClosedTrades == null || held.ClosedTrades.Count == 0) return false;
				DateTime entry = gxPositionEntryTime();
				string lf = m_gxPrefix + "LF", sf = m_gxPrefix + "SF", ls = m_gxPrefix + "LS", ss = m_gxPrefix + "SS";
				for (int i = 0; i < held.ClosedTrades.Count; i++)
				{
					ITrade t = held.ClosedTrades[i];
					if (t == null || t.ExitOrder == null) continue;
					string n = t.ExitOrder.Name ?? "";
					if (n != lf && n != sf && n != ls && n != ss) continue;
					if (entry != DateTime.MinValue && t.ExitOrder.Time < entry) continue;
					return true;
				}
			}
			catch (Exception) { }
			return false;
		}

		/// <summary>Once, on the fill: pm.R$ and pm.R$w become the actual per-contract dollars. The kill's riskAtOpen is that times |position|, which is the position's 1R.</summary>
		private void gxPublishFillR()
		{
			if (!m_portOn || m_gxPos == null || !(m_gxPos.InitialRPrice > 0) || !(m_gxMkt.Bpv > 0)) return;
			double per = m_gxPos.InitialRPrice * m_gxMkt.Bpv;
			if (!(per > 0) || double.IsInfinity(per)) return;
			m_gxWroteR = true;
			m_portRDollar = per;
			try
			{
				MyPortfolioData[_PortKeys.RDollar] = per;
				MyPortfolioData[_PortKeys.RDollarW] = per;
			}
			catch (Exception ex)
			{
				trace(ETraceLevel.Error, "EXIT Error: GX fill R write failed - " + ex.Message);
			}
		}

		private void gxEmitLog()
		{
			if (m_gx == null) return;
			foreach (string line in m_gx.DrainLog())
			{
				ETraceLevel lv = ETraceLevel.Info;
				if (line.IndexOf(" Error:", StringComparison.Ordinal) >= 0) lv = ETraceLevel.Error;
				else if (line.IndexOf(" Warning:", StringComparison.Ordinal) >= 0) lv = ETraceLevel.Warning;
				if (traceOn(lv)) trace(lv, line);
			}
		}

		/// <summary>Point the CS-1 GX columns at a session. The wrapper calls this before base.CalcBar so the journal sees the trade that just closed.</summary>
		protected void gxAttachSession(ExitSession session, ExitPosition pos)
		{
			m_gxUsed = true;
			if (session != null) m_gx = session;
			if (pos != null) m_gxPos = pos;
		}

		/// <summary>Record the plan the exit actually used. source is plan or fill.</summary>
		protected void gxSetPlan(double entry, double stop, string source)
		{
			m_gxPlacesT1 = true;
			m_gxPlanEntry = entry;
			m_gxPlanStop = stop;
			m_gxPlanSource = source ?? "";
			if (m_gxPos != null) m_gxPos.T1PlanSource = m_gxPlanSource;
		}

		private DateTime gxPositionEntryTime()
		{
			try
			{
				IMarketPosition p = Positions[0];
				if (p == null || p.OpenTrades == null) return DateTime.MinValue;
				DateTime t = DateTime.MinValue;
				foreach (ITrade tr in p.OpenTrades)
				{
					if (tr == null || tr.EntryOrder == null) continue;
					DateTime et = tr.EntryOrder.Time;
					if (t == DateTime.MinValue || et < t) t = et;
				}
				return t;
			}
			catch (Exception) { return DateTime.MinValue; }
		}

		protected void gxNoteExit(string reason)
		{
			m_gxExitReason = reason ?? "";
		}

		private void gxAppendJournal(StringBuilder sb, double exitPrice, double bpv, double profit, string exitName)
		{
			Action<string> col = s => { sb.Append(','); sb.Append(csvField(s)); };
			if (m_gxPos == null)
			{
				for (int i = 0; i < 17; i++) col("");
				return;
			}
			if (m_gx != null) m_gx.MarkMae(m_gxPos, exitPrice, bpv, true, exitPrice);
			double eq = m_gxPos.EquityAtEntry;
			double planned = m_gxPos.InitialRDollars;
			double plannedPct = ExitSession.PlannedRiskPct(planned, eq);
			double peakPct = ExitSession.PlannedRiskPct(m_gxPos.PeakRiskDollars, eq);
			bool eqOk = eq > 0;
			double actualPct = eqOk ? m_gxPos.MaeTradeDollars / eq * 100.0 : double.NaN;
			double ratio = planned > 0 ? m_gxPos.MaeTradeDollars / planned : double.NaN;
			double realPct = eqOk ? profit / eq * 100.0 : double.NaN;
			string flag = m_gxPos.RiskFlag ?? "";
			if (!(planned > 0)) flag = flag.Length == 0 ? "NO-PLANNED-RISK" : flag;
			col(eqOk ? ExitSession.Money(eq) : "");
			col(planned > 0 ? ExitSession.Money(planned) : "");
			col(double.IsNaN(plannedPct) ? "" : ExitSession.Pct3(plannedPct));
			col(double.IsNaN(peakPct) ? "" : ExitSession.Pct3(peakPct));
			col(ExitSession.Money(m_gxPos.MaeTradeDollars));
			col(ExitSession.Money(m_gxPos.MaeOpenDollars));
			col(!eqOk || double.IsNaN(actualPct) ? "" : ExitSession.Pct3(actualPct));
			col(double.IsNaN(ratio) ? "" : ExitSession.Ratio2(ratio));
			col(!eqOk || double.IsNaN(realPct) ? "" : ExitSession.Pct3(realPct));
			col("bar");
			col(m_gxPos.AddCount.ToString(CultureInfo.InvariantCulture));
			string source = "";
			string why = "";
			if (m_gxPlacesT1)
			{
				source = string.IsNullOrEmpty(m_gxPlanSource) ? (m_gxPos.T1PlanSource ?? "") : m_gxPlanSource;
				why = ExitSession.ReasonFromExitOrder(exitName, m_gxExitReason);
			}
			col(why);
			double ro = m_gx == null ? double.NaN : m_gx.ROrig(m_gxPos, profit);
			col(double.IsNaN(ro) ? "" : ExitSession.Ratio2(ro));
			col(m_gx == null ? "" : m_gx.Package ?? "");
			col(flag);
			col(m_gxPos.T1Skipped ? "1" : "0");
			col(source);
		}
	}
}