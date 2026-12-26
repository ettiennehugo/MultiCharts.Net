// _IndicatorEngineHost — read-only engine host of the chart indicators IND-01 .. IND-03 (specs/indicators/00-custom-draw-foundation.md §7).
// Wires the existing engines (InstrumentStreams / InstrumentProfile, _CmeSessionClock, _RollDetector, _BarRing) the way _CustomSignal and
// _VolumeProfileFuturesBase feed them, through the _IndicatorHostHelper replicas; it never duplicates engine math and never edits an engine.
// Two-step profile lifecycle (§7.1 B1): Start in StartCalc (InstrumentStreams.Start), FirstBar on the first CalcBar (InstrumentStreams.FirstBar
// → WithSessions); session-dependent fields (exchangeRth, rthSplit, hasOvernight) are read only after FirstBar. MC-free apart from the typed
// inputs the indicator reads, so it is driven off MultiCharts in tests/IndicatorDrawTests. Nothing here trades.
// DVP / PriceAction adapter (IndicatorDvpHost: stepDvp order, DVP-owned pivot engines, lattice fill, manifold display copy; §7.4 / §7.6
// rows F-T17) and the HTF roll inheritance (IndicatorHtfRoll) serve IND-02 and IND-03.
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
	/// <summary>IND-00 §7.4 / §7.6 (F-T17): the indicator's DVP adapter, reproducing the _CustomSignal DVP host glue that an IndicatorObject
	/// cannot call (startDvp / startDvpPa / stepDvp / dvpLattice / dvpEndAgo, all private): one _DvpEngine on one stream, its closed-bar
	/// _BarRing, and (useFib) one DVP-owned _PriceActionEngine per lattice range. Step order = stepDvp: ring record first (stepVpHelpers),
	/// then each pivot engine (pa.OnRoll on a roll-reset bar, then the bar), then _DvpEngine.OnBar with todHalfDay of the ring's newest
	/// trading day. Queries read SnapshotRaw, then RailsFor / FitFor of the same cached slot, then the lattice (pivots filled at query time
	/// with DvpPaBridge.Fill, offset = FullSymbolData.Current - CurrentBar). Engines are used, never edited. MC-free.</summary>
	internal sealed class IndicatorDvpHost
	{
		public DvpConfig Config { get; private set; }
		public int Ds { get; private set; }
		public _DvpEngine Engine { get; private set; }
		public DvpStream Stream { get; private set; }
		public _BarRing Ring { get; private set; }
		/// <summary>One pivot engine per lattice range (null when useFib is off).</summary>
		public _PriceActionEngine[] Pa { get; private set; }
		public string PaLabels { get; private set; }
		int m_lastStepped = int.MinValue, m_paOffset;

		/// <summary>DV-5.1 / startDvpPa: range j's pivot config (strength fibPivot &lt;&lt; j, one layer, Fractal, minBreakoutLayer 0), then
		/// presetExtraPriceAction (futures: ApplyPresetDefaults(Futures)) before Validate.</summary>
		public static PriceActionConfig PivotConfig(DvpConfig cfg, int ds, int j, EAssetClass cls)
		{
			int str = DvpLattice.Strength(cfg, j);
			var c = new PriceActionConfig { enabled = true, dataStream = ds, layers = 1, strength = str, pivotMode = EPivotMode.Fractal, minBreakoutLayer = 0, role = "DVP-S" + str.ToString(CultureInfo.InvariantCulture) };
			_IndicatorHostHelper.PresetExtraPriceAction(c, cls);
			return c;
		}

		/// <summary>startDvp: Validate (the caller logs each problem as Error and throws), pivot engines when useFib, ring of RingNeed bars,
		/// then the engine (rollDetect = host roll mode not Off, rthKnown from the host replica). journal is always null here (no DVP journal).</summary>
		public void Start(DvpConfig cfg, EAssetClass cls, string root, double tick, bool rollDetect, bool rthKnown, Action<string> warn)
		{
			List<string> errs = cfg.Validate();
			if (errs != null && errs.Count > 0) throw new ArgumentException("DvpConfig: " + string.Join("; ", errs));
			Config = cfg; Ds = cfg.streams[0]; m_lastStepped = int.MinValue;
			Ring = new _BarRing(Math.Min(BarRingConfig.MaxAutoBars, DvpStream.RingNeed(cfg)));
			Pa = null; PaLabels = null;
			if (cfg.useFib)
			{
				Pa = new _PriceActionEngine[cfg.fibRanges];
				var labels = new List<string>();
				for (int j = 0; j < cfg.fibRanges; j++)
				{
					PriceActionConfig c = PivotConfig(cfg, Ds, j, cls);
					string verr = c.Validate();
					if (verr != null) throw new ArgumentException("DvpConfig fib range R" + (j + 1).ToString(CultureInfo.InvariantCulture) + ": " + verr);
					var pa = new _PriceActionEngine { config = c, label = "PA" + Ds.ToString(CultureInfo.InvariantCulture) + "-DVP-S" + c.strength.ToString(CultureInfo.InvariantCulture), journal = null, warnOnce = warn };
					string perr = pa.Configure();
					if (perr != null) throw new ArgumentException(perr);
					Pa[j] = pa;
					labels.Add(pa.label);
				}
				PaLabels = string.Join(",", labels);
			}
			Engine = new _DvpEngine(cfg, "IND", (root ?? "").ToUpperInvariant(), tick, rollDetect, rthKnown, null, warn, PaLabels);
			Stream = Engine.Stream(Ds);
		}

		/// <summary>stepDvp for one closed bar of the stream (idempotent per bar): ring record, pivot engines (OnRoll first on a reset bar),
		/// OnBar(halfDay). paBar = the stream's CurrentBar (PriceAction numbering; ring numbering is rb.bar = FullSymbolData.Current).</summary>
		public bool Step(RingBar rb, int paBar, bool halfDay)
		{
			if (Engine == null || rb.bar == m_lastStepped) return false;
			m_lastStepped = rb.bar;
			Ring.Add(rb);
			m_paOffset = rb.bar - paBar;
			if (Pa != null)
				for (int j = 0; j < Pa.Length; j++)
				{
					_PriceActionEngine pa = Pa[j];
					if (pa == null || paBar == pa.LastBar) continue;
					if (rb.rollBar) pa.OnRoll(rb.time);
					pa.Add(paBar, rb.time, rb.o, rb.h, rb.l, rb.c, rb.v);
				}
			Engine.OnBar(Ds, Ring, halfDay);
			return true;
		}

		/// <summary>dvpEndAgo: DvpHtf.EndAgo(stream bar 0 closed, ring count, ring newest bar, stream FullSymbolData.Current).</summary>
		public int EndAgo(bool barZeroClosed, int currentBar)
		{
			return _IndicatorHostHelper.DvpEndAgo(barZeroClosed, Ring.Count, Ring.Count > 0 ? Ring[0].bar : -1, currentBar);
		}

		/// <summary>SnapshotRaw of the window ending endAgo (valid = false for warm-up, skipped and crossesRoll windows).</summary>
		public DvpSnapshot SnapshotRaw(int endAgo) { return Engine.SnapshotRaw(Ds, Ring, endAgo); }

		/// <summary>Rails of the cached slot just queried (null unless snap.valid).</summary>
		public DvpRails RailsFor(DvpSnapshot snap) { return Stream.RailsFor(snap); }

		/// <summary>Fit of the cached slot just queried (null unless snap.valid).</summary>
		public DvpFit FitFor(DvpSnapshot snap) { return Stream.FitFor(snap); }

		/// <summary>dvpLattice: fill each range's pivots (ring numbering, confirmed by snap.endBar) at query time, then LatticeOf. Null when
		/// useFib is off or the snapshot is not valid.</summary>
		public DvpLattice Lattice(DvpSnapshot snap, int endAgo)
		{
			if (Pa == null || Stream == null || Stream.Pivots == null || snap == null || !snap.valid) return null;
			for (int j = 0; j < Stream.Pivots.Length && j < Pa.Length; j++) DvpPaBridge.Fill(Pa[j], m_paOffset, snap.endBar, Stream.Pivots[j]);
			return Engine.LatticeOf(Ds, Ring, endAgo);
		}

		/// <summary>DV-6 confluence of snapshot snap (rails then lattice) at ATR(t-1) and C(t-1) = ring[endAgo].c.</summary>
		public DvpConfluence Confluence(DvpSnapshot snap, DvpRails rails, DvpLattice lat, int endAgo)
		{
			if (rails == null || snap == null) return null;
			return Engine.ConfluenceOf(Ds, snap, rails, lat, Ring[endAgo].c);
		}

		/// <summary>IND-00 §7.4 manifold display copy: DvpManifold.Build on the last fit.n ring bars ending at the window anchor (oldest first),
		/// the same arrays the stream loads (h, l, v; up / down only with splitFlow). False when the fit is missing or Build fails.</summary>
		public static bool BuildManifold(DvpManifold into, DvpFit fit, _BarRing ring, int anchorAgo, DvpConfig cfg, double tick)
		{
			if (into == null || fit == null || !fit.Valid || ring == null) return false;
			int n = fit.n;
			if (n <= 0 || anchorAgo < 0 || anchorAgo + n - 1 >= ring.Count) return false;
			var h = new double[n]; var l = new double[n]; var v = new double[n];
			double[] up = cfg.splitFlow ? new double[n] : null, dn = cfg.splitFlow ? new double[n] : null;
			int baseAgo = anchorAgo + n - 1;
			for (int i = 0; i < n; i++)
			{
				RingBar x = ring[baseAgo - i];
				h[i] = x.h; l[i] = x.l; v[i] = x.v;
				if (up != null) { up[i] = x.up; dn[i] = x.down; }
			}
			return into.Build(fit, h, l, v, up, dn, cfg.manSpan, tick, cfg.vaPct, cfg.nodeProm, cfg.maxNodes);
		}
	}

	/// <summary>IND-00 §7.6: roll flags of a higher-timeframe stream on an indicator chart. The Data1 roll reset (event or late splice) is held
	/// and fires on the first closed bar of the same-root Data n stream stamped at or after it (the _RollPending inheritance), once.</summary>
	internal sealed class IndicatorHtfRoll
	{
		DateTime m_pending = DateTime.MaxValue; bool m_mixed;
		public void Data1(HostRoll r, DateTime data1Time) { if (r.Reset && m_pending == DateTime.MaxValue) { m_pending = data1Time; m_mixed = r.Mixed; } }
		public bool Fire(DateTime htfTime, out bool mixed)
		{
			mixed = false;
			if (m_pending == DateTime.MaxValue || htfTime < m_pending) return false;
			mixed = m_mixed; m_pending = DateTime.MaxValue; m_mixed = false;
			return true;
		}
	}
}
