using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using PowerLanguage.Function;
using ATCenterProxy.interop;

namespace PowerLanguage.Strategy
{
	// ================================================================================================================
	// _FibLevelsTest - G0-F test strategy for the Fib levels and multi-timeframe confluence host (specs/g0-fib-mtf-spec.md, PR-F4)
	// ================================================================================================================
	//
	// WHAT IT IS
	//   A measurement strategy, not a trading idea: it never sends an order. It turns the _CustomSignal Fib host on (FibConfig),
	//   copies its own [Input]s into FibConfig, and journals what the host publishes, so Analyst can check the host natively
	//   (N-F5..N-F8): the Fib levels of each stream, the doubling-range anchors, the confluence clusters, and the 5m Wilder ATR14
	//   the host uses for the tolerance. It derives from _VolumeProfileFuturesBase, so the witness groups of §5.1.2 are available
	//   (VolumeProfile, Vwap, PriorDay, plus Dvp when the DVP engine is on) and the daily release uses the Globex trading day
	//   (FibGlobexDayKeyed = true).
	//   HOLDOUT: chart data must end on or before 2024-12-31 (dev window).
	//
	// HELPER FILES TO IMPORT (PowerLanguage .NET Editor -> File -> Import, in this order, then compile all)
	//   _PriceActionEngine.Function.CS, _InstrumentProfile.Function.CS (already in the chain)
	//   _FibLevels.Function.CS          (the Fib core, FibHtfFeed, FibInstrumentRules, FibWitnessList)
	//   _CustomSignal.Strategy.CS, _VolumeProfileBase.Strategy.CS, _VolumeProfileFuturesBase.Strategy.CS (the Fib host)
	//   _FibLevelsTest.Strategy.CS      (this file)
	//   Or build via PLStudies.csproj (this file is listed there).
	//
	// CHART AND DATA SETUP (N-F5; N-F6 = the same on @NQ)
	//   Data1 : @ES, Regular 1 Minute, session template "CME Globex", dev window only (to 2024-12-31).
	//   Data2 : @ES 15 Minute (default template)             FibStream1 = 2
	//   Data3 : @ES 30 Minute (default template)             FibStream2 = 3
	//   Data4 : @ES Daily on an RTH day-session template     FibStream3 = 4   (P-29 layout, P-4)
	//   P-27 check: set one stream to 60 Minute on an RTH day-session template (e.g. Data3 = 60m) and compare the logged closed
	//   60m bars with Gate 0's RTH-anchored 60m buckets (09:30-10:30 ... 15:30-16:00). FIB CONFIG then shows h60Align.
	//   Insert the signal fresh after a compile (a signal already on the chart keeps the old build), then set TraceLevel.
	//
	// LOG LINES (trace log; TraceLevel)
	//   FIB CONFIG ...  dailySession=RTH|Other|Unknown h60Align=RTH|Other|Unknown|None     (host, Info, once; None = no 60m stream)
	//   FIB RANGE tf=.. r=.. id=.. dir=.. aT=.. bT=.. confT=.. legAtr=.. lagBars=..        (core, Journal, every new swing set)
	//   FIB DAILYSTAMP ds=.. n=.. stamp=.. seenClosedAt=..                                 (host, Debug, each daily bar fed)
	//   FIB FEED dropped tf=.. ds=.. n=.. dropped=.. maxBack=..                           (host, Info first feed / Warning later gaps)
	//   FIBT SETUP streams=.. data1=.. data2=.. data3=.. data4=.. barZone=..               (this file, Info, first bar)
	//   FIBT STATE t=.. et=.. rev=.. close=.. atr5=.. ranges=[s1r1:id/dir/a/b s1r2:.. ...]  (this file, Journal, when FibRevision changed)
	//   FIBT LVL s=.. kind=FibRet|FibExt px=.. ratio=.. created=.. aT=.. bT=.. ds=.. tag=..   (this file, Journal, same bars)
	//   FIBT CONF i=.. px=.. lo=.. hi=.. score=.. tf=.. fam=.. nRanges=.. mask=..          (this file, Journal, same bars)
	//   FIBT TIMING fib=on|off elapsedMs=.. bars=..                                        (this file, Info, last bar; N-F8)
	//   Times: t = the Data1 bar time as the chart stamps it; et = the same time converted to US Eastern (ToZone), the time the
	//   host's 5m ATR uses for its RTH buckets. atr5 = the host's strategy 5m Wilder ATR14 (NaN until 14 RTH 5m buckets closed).
	//
	// 17. INPUTS (specs/g0-fib-mtf-spec.md §10.2; copied into FibConfig in StartCalc)
	//   FibStream1        int            2            data stream    >= 2, in HtfStreams                 Fib stream 1 (15m, P-29)
	//   FibStream2        int            3            data stream    0 = off, else >= 2, distinct        Fib stream 2 (30m, P-29)
	//   FibStream3        int            4            data stream    0 = off, else >= 2, distinct        Fib stream 3 (daily RTH, P-29)
	//   FibPivot          int            20           tau-bars       2..100                              base pivot strength; range j = FibPivot * 2^(j-1)
	//   FibRanges         int            3            ranges         1..4                                doubling ranges per timeframe (20/40/80)
	//   FibLookMult       int            8            x strength     2..20                               max age of both anchors
	//   FibMinLegAtr      double         1.5          ATR_tau        >= 0                                minimum swing size
	//   FibMinLegPctl     double         0            fraction       0 <= x < 1                          self-calibrated minimum; 0 = off
	//   FibRatioSet       EFibRatioSet   StandardExt  -              enum                                ratios emitted
	//   FibRatioMask      int            0            EFibRatio bits read only when Custom               custom selection
	//   FibConfMode       EFibConfMode   Any          -              enum                                strictness: which clusters qualify
	//   FibConfTolAtr     double         0.30         ATR 5m         0 < x <= 1                          tolerance (fraction-like multiple of ATR)
	//   FibConfMinScore   int            2            groups         2..8                                strictness: minimum published score
	//   FibNearAtr        double         6.0          ATR 5m         > 0                                 strictness: near filter around the last close
	//   FibWitnessVp      bool           true         -              -                                   count VP levels
	//   FibWitnessVwap    bool           true         -              -                                   count VWAP slots +- sigma
	//   FibWitnessPriorDay bool          true         -              -                                   count prior RTH H/L/C, IB, overnight
	//   FibWitnessDvp     bool           false        -              -                                   count M-DVP rails (DVP enabled only)
	//   Inherited: TraceLevel (set Journal for the FIBT STATE lines, Debug for FIB DAILYSTAMP), and the base inputs.
	// ================================================================================================================
	public class _FibLevelsTest : _VolumeProfileFuturesBase
	{
		/// <summary>N-F8 baseline build only: true = the Fib engine is not created (timing run "fib(off)"). Default false.</summary>
		static readonly bool BaselineFibOff = false;

		[Input] public int FibStream1 { get; set; }
		[Input] public int FibStream2 { get; set; }
		[Input] public int FibStream3 { get; set; }
		[Input] public int FibPivot { get; set; }
		[Input] public int FibRanges { get; set; }
		[Input] public int FibLookMult { get; set; }
		[Input] public double FibMinLegAtr { get; set; }
		[Input] public double FibMinLegPctl { get; set; }
		[Input] public EFibRatioSet FibRatioSet { get; set; }
		[Input] public int FibRatioMask { get; set; }
		[Input] public EFibConfMode FibConfMode { get; set; }
		[Input] public double FibConfTolAtr { get; set; }
		[Input] public int FibConfMinScore { get; set; }
		[Input] public double FibNearAtr { get; set; }
		[Input] public bool FibWitnessVp { get; set; }
		[Input] public bool FibWitnessVwap { get; set; }
		[Input] public bool FibWitnessPriorDay { get; set; }
		[Input] public bool FibWitnessDvp { get; set; }

		private TimeZoneInfo m_ftEt;
		private Stopwatch m_ftWatch;
		private long m_ftBars, m_ftRev = -1;
		private int m_ftBar = -1;
		private bool m_ftSetup, m_ftDone;

		public _FibLevelsTest(object _ctx) : base(_ctx)
		{
			FibStream1 = 2; FibStream2 = 3; FibStream3 = 4;
			FibPivot = 20; FibRanges = 3; FibLookMult = 8;
			FibMinLegAtr = 1.5; FibMinLegPctl = 0;
			FibRatioSet = EFibRatioSet.StandardExt; FibRatioMask = 0;
			FibConfMode = EFibConfMode.Any; FibConfTolAtr = 0.30; FibConfMinScore = 2; FibNearAtr = 6.0;
			FibWitnessVp = true; FibWitnessVwap = true; FibWitnessPriorDay = true; FibWitnessDvp = false;
		}

		/// <summary>§10.2: the individual inputs copied into the host config (pure; the HtfStreams list follows the active streams).</summary>
		private void applyInputs()
		{
			FibConfig c = FibConfig;
			c.enabled = !BaselineFibOff;
			c.stream1 = FibStream1; c.stream2 = FibStream2; c.stream3 = FibStream3;
			c.pivot = FibPivot; c.ranges = FibRanges; c.lookMult = FibLookMult;
			c.minLegAtr = FibMinLegAtr; c.minLegPctl = FibMinLegPctl;
			c.ratioSet = FibRatioSet; c.ratioMask = FibRatioMask;
			c.mode = FibConfMode; c.tolAtr = FibConfTolAtr; c.minScore = FibConfMinScore; c.nearAtr = FibNearAtr;
			c.witnessVp = FibWitnessVp; c.witnessVwap = FibWitnessVwap; c.witnessPriorDay = FibWitnessPriorDay; c.witnessDvp = FibWitnessDvp;
			var htf = new List<int>();
			for (int sl = 0; sl < FibConst.StrategySlots; sl++) { int ds = c.Stream(sl); if (ds >= 2 && !htf.Contains(ds)) htf.Add(ds); }
			HtfStreams = htf.ToArray();
		}

		protected override void StartCalc()
		{
			applyInputs();   // before base.StartCalc: the host starts the Fib engine there
			base.StartCalc();
			m_ftEt = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
			m_ftWatch = Stopwatch.StartNew();
			m_ftBars = 0; m_ftRev = -1; m_ftBar = -1; m_ftSetup = false; m_ftDone = false;
		}

		protected override void CalcBar()
		{
			base.CalcBar();
			if (Bars.Status != EBarState.Close || Bars.CurrentBar == m_ftBar) return;
			m_ftBar = Bars.CurrentBar;
			m_ftBars++;
			if (!m_ftSetup) { m_ftSetup = true; logSetup(); }
			if (FibConfig.enabled && FibRevision != m_ftRev) { m_ftRev = FibRevision; logState(); }
			if (!m_ftDone && Bars.LastBarOnChart) { m_ftDone = true; logTiming(); }
		}

		protected override void StopCalc()
		{
			if (!m_ftDone && m_ftWatch != null) { m_ftDone = true; logTiming(); }
			base.StopCalc();
		}

		private string streamText(int ds)
		{
			if (ds < 1 || !IsExist(ds)) return "missing";
			Resolution r = BarsOfData(ds).Info.Resolution;
			return r.ChartType + " " + r.Type + " " + r.Size;
		}

		private void logSetup()
		{
			if (!traceOn(ETraceLevel.Info)) return;
			trace(ETraceLevel.Info, "FIBT SETUP streams=" + FibStream1 + "/" + FibStream2 + "/" + FibStream3 + " data1=" + streamText(1)
				+ " data2=" + streamText(2) + " data3=" + streamText(3) + " data4=" + streamText(4) + " data5=" + streamText(5)
				+ " barZone=" + (BarTimeZone != null ? BarTimeZone.Id : "?") + " fib=" + (FibConfig.enabled ? "on" : "off"));
		}

		private void logTiming()
		{
			if (!traceOn(ETraceLevel.Info) || m_ftWatch == null) return;
			trace(ETraceLevel.Info, "FIBT TIMING fib=" + (FibConfig.enabled ? "on" : "off") + " elapsedMs=" + m_ftWatch.ElapsedMilliseconds + " bars=" + m_ftBars);
		}

		private static string dirText(FibSwingInfo s) { return s.up ? "Up" : "Down"; }

		/// <summary>Journal snapshot of the published host outputs (only when FibRevision changed).</summary>
		private void logState()
		{
			if (!traceOn(ETraceLevel.Journal)) return;
			DateTime t = Bars.Time[0], et = ToZone(t, m_ftEt);
			var sb = new System.Text.StringBuilder();
			sb.Append("FIBT STATE t=").Append(FibConst.Time(t)).Append(" et=").Append(FibConst.Time(et)).Append(" rev=").Append(m_ftRev)
				.Append(" close=").Append(FibConst.Num(Bars.Close[0])).Append(" atr5=").Append(FibConst.Num(FibAtr5Value)).Append(" ranges=[");
			for (int sl = 1; sl <= FibConst.StrategySlots; sl++)
				for (int j = 1; j <= FibRanges; j++)
				{
					FibSwingInfo s;
					if (sb[sb.Length - 1] != '[') sb.Append(' ');
					sb.Append('s').Append(sl).Append('r').Append(j).Append(':');
					if (FibRange(sl, j, out s) && s != null)
						sb.Append(s.rangeId).Append('/').Append(dirText(s)).Append('/').Append(FibConst.Num(s.aPrice)).Append('/').Append(FibConst.Num(s.bPrice))
							.Append('/').Append(FibConst.Time(s.createdTime));
					else sb.Append("empty");
				}
			sb.Append(']');
			trace(ETraceLevel.Journal, sb.ToString());
			for (int sl = 1; sl <= FibConst.StrategySlots; sl++)
			{
				IReadOnlyList<LevelRef> lv = FibLevels(sl);
				for (int i = 0; i < lv.Count; i++)
				{
					LevelRef z = lv[i];
					trace(ETraceLevel.Journal, "FIBT LVL s=" + sl + " kind=" + z.kind.ToString() + " px=" + FibConst.Num(z.price) + " ratio=" + FibConst.Num(z.quality)
						+ " created=" + FibConst.Time(z.createdTime) + " aT=" + FibConst.Time(z.sourceT0) + " bT=" + FibConst.Time(z.sourceT1) + " ds=" + z.dataStream + " tag=" + z.tag);
				}
			}
			IReadOnlyList<LevelRef> cf = FibConfluence();
			for (int i = 0; i < cf.Count; i++)
			{
				LevelRef z = cf[i]; FibCluster cl = FibClusterAt(i);
				trace(ETraceLevel.Journal, "FIBT CONF i=" + i + " px=" + FibConst.Num(z.price) + " lo=" + FibConst.Num(z.lo) + " hi=" + FibConst.Num(z.hi) + " score=" + FibConst.Num(z.quality)
					+ (cl == null ? "" : " tf=" + cl.tfCount + " fam=" + cl.famCount + " nRanges=" + cl.nRanges + " mask=" + cl.WitnessMask) + " tag=" + z.tag);
			}
		}
	}
}
