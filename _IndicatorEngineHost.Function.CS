// _IndicatorEngineHost — read-only engine host of the chart indicators IND-01 .. IND-03 (specs/indicators/00-custom-draw-foundation.md §7).
// Wires the existing engines (InstrumentStreams / InstrumentProfile, _CmeSessionClock, _RollDetector, _BarRing) the way _CustomSignal and
// _VolumeProfileFuturesBase feed them, through the _IndicatorHostHelper replicas; it never duplicates engine math and never edits an engine.
// Two-step profile lifecycle (§7.1 B1): Start in StartCalc (InstrumentStreams.Start), FirstBar on the first CalcBar (InstrumentStreams.FirstBar
// → WithSessions); session-dependent fields (exchangeRth, rthSplit, hasOvernight) are read only after FirstBar. MC-free apart from the typed
// inputs the indicator reads, so it is driven off MultiCharts in tests/IndicatorDrawTests. Nothing here trades.
// DVP / PriceAction adapters (StepDvp, DvpLattice, pivot engines, §7.4 / §7.6 rows F-T17) arrive with IND-02 (implementation PR #2).
using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerLanguage.Function
{
	/// <summary>IND-00 §7.6 roll mode of an indicator chart. Auto = Table on futures (RollTableFromProfile, gap 8 ticks), Off otherwise.</summary>
	public enum EIndRollDetection { Auto = 0, Off = 1, Series = 2, Table = 3, SeriesOrTable = 4 }

	/// <summary>Roll outcome of one closed Data1 bar: Event = rollOn(1); Reset = rollResetOn(1) (event or late splice); Mixed = rollMixedOn(1).</summary>
	internal struct HostRoll
	{
		public bool Event, Reset, Mixed;
	}

	/// <summary>IND-00 §7.6: the host's own Data1 roll detector, reproducing _CustomSignal.stepRollDetector / configureRollDetector /
	/// rollOn / rollResetOn / rollMixedOn for Data1 (journaling and the Data n pending flags left out; RollGapCalibrator only feeds the
	/// splice locator's ATR, applyRollGapCalibration stays off as in every study).</summary>
	internal sealed class IndicatorRollHost
	{
		public readonly _RollDetector Det = new _RollDetector();
		public readonly RollGapCalibrator GapCal = new RollGapCalibrator();
		public readonly RollSpliceLocator Splice = new RollSpliceLocator();
		public readonly HashSet<DateTime> Dates = new HashSet<DateTime>();
		public bool Enabled { get; private set; }
		public double SpliceMinAtr = RollSpliceLocator.DefaultMinAtr;
		public bool BodyCheck;
		int m_spliceBar = -1, m_spliceStepBar = -1, m_lastBar = -1;
		bool m_spliceLate, m_spliceBody;
		HostRoll m_last;

		/// <summary>configureRollDetector + startRollDetector: series / table flags from the mode, gapTicks (8), the date set.</summary>
		public void Configure(bool series, bool table, int gapTicks)
		{
			Det.Reset(); GapCal.Reset(); Splice.Reset();
			Det.series = series; Det.table = table; Det.gapTicks = gapTicks; Det.dates = Dates; Det.seriesWindow = null;
			Enabled = series || table;
			m_spliceBar = m_spliceStepBar = m_lastBar = -1; m_spliceLate = m_spliceBody = false; m_last = new HostRoll();
		}

		/// <summary>stepRollDetector on a closed Data1 bar (idempotent per bar). day = the roll key (Globex trade date on futures).</summary>
		public HostRoll Step(int bar, DateTime day, DateTime time, double open, double prevClose, double close, double high, double low, string name, double tick)
		{
			if (!Enabled) return new HostRoll();
			if (bar == m_lastBar) return m_last;
			m_lastBar = bar;
			GapCal.AddBar(day, high, low, close);   // T-R1: Series and Table feed the Globex-day ATR(20)
			bool stepped = Det.Step(bar, day, open, prevClose, name, tick);
			if (bar != m_spliceStepBar)
			{
				m_spliceStepBar = bar;
				if (Det.table && !Det.series)
				{
					if (stepped && Det.DayInTable) Splice.Arm(Det.DayStartDay, time);
					else if (stepped) setSplice(bar, false);
					Splice.minAtr = SpliceMinAtr;
					Splice.bodyCheck = BodyCheck;
					if (Splice.Step(bar, day, time, open, prevClose, GapCal.Atr, Det.DayStart, Splice.bodyCheck ? close : double.NaN))
					{
						bool body = Splice.Via == RollSpliceLocator.EVia.IntrabarBody;
						setSplice(bar, body);
						if (Splice.ResetsAgain && bar != Det.LastRollBar) m_spliceLate = true;
					}
				}
				else if (stepped) setSplice(bar, false);
			}
			bool ev = Det.LastRollBar == bar;
			bool late = m_spliceLate && m_spliceBar == bar;
			m_last = new HostRoll { Event = ev, Reset = ev || late, Mixed = m_spliceBody && m_spliceBar == bar };
			return m_last;
		}

		void setSplice(int bar, bool body) { m_spliceBar = bar; m_spliceLate = false; m_spliceBody = body; }
	}

	/// <summary>IND-00 §7: instrument profile, session clock, RTH in ET, trading-day keys, roll host and (optional) bar ring for one indicator.</summary>
	internal sealed class IndicatorEngineHost
	{
		public InstrumentConfig Config = new InstrumentConfig();
		public InstrumentProfile Profile { get; private set; }
		public EAssetClass AssetClass { get; private set; }
		public double Tick { get; private set; }
		/// <summary>True after FirstBar: exchangeRth / rthSplit / hasOvernight and the clock RTH are set.</summary>
		public bool Ready { get; private set; }
		public bool Started { get; private set; }
		public _CmeSessionClock Clock { get; private set; }
		/// <summary>RTH window in ET from profile.exchangeRth (EquityIndexLegacy is already ET; other sources converted from the exchange zone).</summary>
		public bool HasRth { get; private set; }
		public TimeSpan RthStartEt { get; private set; }
		public TimeSpan RthValueEndEt { get; private set; }
		public TimeSpan RthEndEt { get; private set; }
		/// <summary>"rth(&lt;source&gt;)" or "SESSION" when the instrument has no RTH row (the window is the chart session).</summary>
		public string RthLabel { get; private set; }
		public string InstrLine { get; private set; }
		public readonly IndicatorRollHost Roll = new IndicatorRollHost();
		public _BarRing Ring { get; private set; }
		public bool AutoTradingDayRoll;
		public string SymbolName = "";
		readonly InstrumentStreams m_streams = new InstrumentStreams(1);
		TimeZoneInfo m_et;

		public bool IsFuture { get { return AssetClass == EAssetClass.Future; } }

		/// <summary>§7.1 step 1 (StartCalc): InstrumentStreams.Start(1, ...). A refusal writes its Error line and throws. ringCapacity 0 = no ring.</summary>
		public void Start(InstrumentProfile.Inputs inputs, _MtfMath.Session[] startCalcSessions, Action<string> errorSink, Action<string> warnSink, int ringCapacity)
		{
			Ready = false; Started = false; Profile = null; HasRth = false; RthLabel = "SESSION"; InstrLine = null;
			m_streams.Start(1, inputs, startCalcSessions, Config, errorSink, warnSink);
			Profile = m_streams.Profile(1);
			AssetClass = Profile.assetClass;
			Tick = Profile.tick;
			SymbolName = Profile.name ?? "";
			m_et = RthRows.EasternZone();
			Clock = new _CmeSessionClock(Profile.barZone);
			Ring = ringCapacity > 0 ? new _BarRing(ringCapacity) : null;
			Started = true;
		}

		/// <summary>§7.6 roll setup after Start: mode Auto → Table on futures, Off otherwise. Table fills Dates from the profile
		/// (InstrumentRules.CollectCoveredRollDates, contract years 2000-2035, as RollTableFromProfile); Table on a futures stream with no
		/// date throws unknown-field:roll after its Error line (requireRollTable). Series binds the profile's roll window (bindRollWindow).</summary>
		public void StartRoll(EIndRollDetection mode, int gapTicks, Action<string> errorSink)
		{
			EIndRollDetection m = mode == EIndRollDetection.Auto ? (IsFuture ? EIndRollDetection.Table : EIndRollDetection.Off) : mode;
			bool series = m == EIndRollDetection.Series || m == EIndRollDetection.SeriesOrTable;
			bool table = m == EIndRollDetection.Table || m == EIndRollDetection.SeriesOrTable;
			Roll.Dates.Clear();
			Roll.Configure(series, table, gapTicks);
			if (table) InstrumentRules.CollectCoveredRollDates(Profile, 2000, 2035, "ROLL", errorSink, Roll.Dates);
			if (series)
			{
				InstrumentRules.RequireRollFacts(Profile, "ROLL", errorSink);
				InstrumentPresetRow row = InstrumentRules.RollRow(Profile);
				Func<DateTime, bool> bd = Profile.isBusinessDay;
				InstrumentSubject sub = Profile.Subject("ROLL");
				Roll.Det.seriesWindow = (DateTime day, out DateTime expiry) => InstrumentRules.SeriesWindow(row, day, bd, sub, errorSink, out expiry);
			}
			if (table && Roll.Dates.Count == 0 && IsFuture)
			{
				string detail = "RollDetection " + m.ToString() + " with an empty RollDates set: no Table roll can fire";
				string action = "use a futures symbol with roll facts in its instrument profile, or RollDetection Off";
				InstrumentError.Fail(errorSink, Profile.Subject("ROLL"), InstrumentReason.UnknownField("roll"), detail, action);
			}
			RollMode = m;
		}

		public EIndRollDetection RollMode { get; private set; }

		/// <summary>§7.1 step 2 (first CalcBar): InstrumentStreams.FirstBar → WithSessions (sessions:none / sessions:changed: Error, then throw);
		/// then the session-dependent setup (clock RTH in ET). Returns the INSTR line (logged at Info by the caller).</summary>
		public string FirstBar(_MtfMath.Session[] firstBarSessions, DateTime firstBarTime, string catLabel, string tzLabel, string bvoLabel, Action<string> errorSink, Action<string> warnSink)
		{
			if (!Started) throw new InvalidOperationException("IndicatorEngineHost.FirstBar before Start");
			string line = m_streams.FirstBar(1, firstBarSessions, firstBarTime, catLabel, tzLabel, bvoLabel, errorSink);
			Profile = m_streams.Profile(1);
			setupRth(warnSink);
			Ready = true;
			InstrLine = line;
			return line;
		}

		void setupRth(Action<string> warnSink)
		{
			RthSplit r = Profile.exchangeRth;
			HasRth = false; RthLabel = "SESSION";
			if (r == null) return;
			TimeSpan s = r.start, v = r.valueEnd, e = r.end;
			if (r.source != ERthSource.EquityIndexLegacy)
			{
				string why;
				TimeSpan s1, v1, e1;
				if (!(RthRows.TryConvert(r.start, Profile.exchangeZone, m_et, out s1, out why) && RthRows.TryConvert(r.valueEnd, Profile.exchangeZone, m_et, out v1, out why)
					&& RthRows.TryConvert(r.end, Profile.exchangeZone, m_et, out e1, out why)))
				{
					if (warnSink != null) warnSink("SESSIONS rth(" + r.Text() + ") not converted to ET (" + why + "): the chart session is used (SESSION)");
					return;
				}
				s = s1; v = v1; e = e1;
			}
			RthStartEt = s; RthValueEndEt = v; RthEndEt = e;
			Clock.RthStart = s; Clock.RthValueEnd = v; Clock.RthEnd = e; Clock.Invalidate();
			HasRth = true;
			RthLabel = "rth(" + InstrumentText.Hm(s) + "-" + InstrumentText.Hm(v) + " ET)";
		}

		// ---- bar-time helpers (replicas, §7.6) ----
		public DateTime ToEt(DateTime barTime) { return Clock.ToEastern(barTime); }
		public DateTime TradingDayKey(DateTime barTime) { return _IndicatorHostHelper.TradingDayKey(barTime, AssetClass, Clock, AutoTradingDayRoll, toZone); }
		public bool IsRthBar(DateTime barTime) { return _IndicatorHostHelper.IsRthBar(barTime, AssetClass, Clock); }
		public bool TodHalfDay(DateTime sessionDate) { return _IndicatorHostHelper.TodHalfDay(sessionDate, AssetClass, Clock); }
		public int TodMinuteOfSession(DateTime barTime) { return _IndicatorHostHelper.TodMinuteOfSession(barTime, AssetClass, Clock); }
		public bool RthKnown { get { return _IndicatorHostHelper.RthKnown(AssetClass); } }

		DateTime toZone(DateTime barTime, string tzId)
		{
			TimeZoneInfo dst = _IndicatorHostHelper.FindTzStrict(tzId);
			if (dst == null || Profile == null || Profile.barZone == null) return barTime;
			return TimeZoneInfo.ConvertTime(DateTime.SpecifyKind(barTime, DateTimeKind.Unspecified), Profile.barZone, dst);
		}

		/// <summary>One closed Data1 bar: roll step (key = trading-day key; Globex date on futures), then the ring record (ringBarOf replica).</summary>
		public RingBar Step(HostBar b, out HostRoll roll)
		{
			DateTime day = TradingDayKey(b.time);
			roll = Roll.Step(b.bar, day, b.time, b.o, b.prevClose, b.c, b.h, b.l, SymbolName, Tick);
			RingBar rb = _IndicatorHostHelper.RingBarOf(b, day, IsRthBar(b.time), roll.Reset, roll.Mixed);
			if (Ring != null) Ring.Add(rb);
			return rb;
		}

		/// <summary>Startup text: class, tick and the detected session clock (IND-00 §8 rule 5).</summary>
		public string Describe()
		{
			if (Profile == null) return "profile(none)";
			return "class(" + AssetClass.ToString() + ") root(" + (Profile.root ?? "") + ") tick(" + Tick.ToString("R", CultureInfo.InvariantCulture) + ") clock("
				+ (IsFuture ? "CME Globex 18:00 ET" : "calendar day") + ") " + RthLabel + " roll(" + RollMode.ToString() + " dates " + Roll.Dates.Count.ToString(CultureInfo.InvariantCulture) + ")";
		}
	}
}
